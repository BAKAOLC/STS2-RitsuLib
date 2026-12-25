using System.Collections.Concurrent;
using System.Text.Json;
using Godot;
using MegaCrit.Sts2.Core.Localization;

namespace STS2RitsuLib.Ui.Shell.Theme
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Manages the active global shell-theme snapshot, theme application and reloads, change notifications,
    ///         mod token registrations, and module theme scopes. Public state transitions are synchronized and
    ///         published atomically.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         管理当前活动的全局 Shell 主题快照、主题应用与重载、变更通知、模组令牌注册及模块主题作用域。
    ///         公开的状态转换均经过同步并原子发布。
    ///     </para>
    /// </summary>
    public static class RitsuShellThemeRuntime
    {
        private const string DefaultThemeId = "default";

        private static readonly Lock Gate = new();

        private static readonly Dictionary<string, RitsuShellThemeModRegistration> ModRegistrations =
            new(StringComparer.OrdinalIgnoreCase);

        private static readonly ConcurrentDictionary<string, RitsuShellThemeScope> ModuleScopes =
            new(StringComparer.OrdinalIgnoreCase);

        private static PublishedThemeState? _published;
        private static string? _requestedThemeId;
        private static long _nextSnapshotVersion;
        private static bool _localeHooked;
        private static int _uiLanguageHooked;
        private static int _fontRefreshQueued;
        private static int _catalogHooked;

        [ThreadStatic] private static bool _recoveringFonts;

        private static void EnsureCatalogHooked()
        {
            if (Interlocked.Exchange(ref _catalogHooked, 1) != 0)
                return;

            RitsuShellThemeCatalog.InternalCatalogChanged += OnCatalogChanged;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets or creates an independent <see cref="RitsuShellThemeScope" /> for <paramref name="moduleId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <paramref name="moduleId" /> 获取或创建一个独立的 <see cref="RitsuShellThemeScope" />。
        ///     </para>
        /// </summary>
        /// <param name="moduleId">
        ///     <para xml:lang="en">Case-insensitive module identifier.</para>
        ///     <para xml:lang="zh-CN">不区分大小写的模块标识符。</para>
        /// </param>
        /// <param name="defaultThemeId">
        ///     <para xml:lang="en">
        ///         Optional initial theme identifier used when creating the scope for the first time.
        ///         Defaults to <see cref="RitsuShellThemeScope.FollowShellThemeId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         首次创建作用域时使用的可选初始主题标识符；默认值为 <see cref="RitsuShellThemeScope.FollowShellThemeId" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The existing or newly created <see cref="RitsuShellThemeScope" /> associated with
        ///         <paramref name="moduleId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         与 <paramref name="moduleId" /> 关联的已有或新建 <see cref="RitsuShellThemeScope" />。
        ///     </para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en"><paramref name="moduleId" /> is <see langword="null" /> or whitespace.</para>
        ///     <para xml:lang="zh-CN"><paramref name="moduleId" /> 为 <see langword="null" /> 或空白。</para>
        /// </exception>
        public static RitsuShellThemeScope GetOrCreateModuleScope(string moduleId, string? defaultThemeId = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(moduleId);
            EnsureCatalogHooked();
            EnsureBaseline();
            var normalized = moduleId.Trim();
            return ModuleScopes.GetOrAdd(normalized, key => new(key, defaultThemeId));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the normalized identifier of the active global snapshot. The initial value is <c>default</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取当前活动全局主题快照的规范化标识符；初始值为 <c>default</c>。
        ///     </para>
        /// </summary>
        public static string ActiveThemeId => Volatile.Read(ref _published)?.ThemeId ?? DefaultThemeId;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the current global theme snapshot via a lock-free atomic read. The first access builds
        ///         <c>default</c> when necessary.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         通过无锁原子读取获取当前全局主题快照；首次访问会在需要时构建 <c>default</c>。
        ///     </para>
        /// </summary>
        public static RitsuShellTheme Current
        {
            get
            {
                var published = Volatile.Read(ref _published);
                if (published != null)
                {
                    if (RitsuShellThemeValueCoerce.AreFontInstancesValid(published.Theme.Font))
                        return published.Theme;

                    return RecoverDisposedFonts(published);
                }

                EnsureBaseline();
                return Volatile.Read(ref _published)!.Theme;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Occurs after a new global theme snapshot is published, including theme switches, reloads,
        ///         catalog or mod-token updates, and font refreshes.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在发布新的全局主题快照后发生，包括主题切换、重新加载、目录或模组令牌更新以及字体刷新。
        ///     </para>
        /// </summary>
        public static event Action? ThemeChanged;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Builds and publishes the <c>default</c> baseline snapshot if no snapshot exists.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若尚无主题快照，则构建并发布 <c>default</c> 基线快照。
        ///     </para>
        /// </summary>
        public static void EnsureBaseline()
        {
            EnsureCatalogHooked();
            if (Volatile.Read(ref _published) != null)
                return;

            lock (Gate)
            {
                if (_published != null)
                    return;
                if (!TryBuildSnapshotLocked(DefaultThemeId, strictDisk: false, out var resolvedId, out var theme) ||
                    theme == null)
                    return;

                PublishLocked(resolvedId, theme);
            }

            TryHookLocaleChange();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Applies a global theme by identifier. A <see langword="null" /> or blank value selects
        ///         <c>default</c>. If the requested theme cannot be built, the method tries <c>default</c>;
        ///         if that also fails, the current snapshot is preserved.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         按标识符应用全局主题。传入 <see langword="null" /> 或空白值会选择 <c>default</c>；若请求的主题无法构建，
        ///         则会回退尝试 <c>default</c>，若仍失败则保留当前快照。
        ///     </para>
        /// </summary>
        /// <param name="themeId">
        ///     <para xml:lang="en">The case-insensitive theme identifier to apply.</para>
        ///     <para xml:lang="zh-CN">要应用的不区分大小写主题标识符。</para>
        /// </param>
        public static void ApplyThemeId(string? themeId)
        {
            EnsureCatalogHooked();
            RitsuShellTheme? snapshot;
            var normalizedRequested = string.IsNullOrWhiteSpace(themeId)
                ? DefaultThemeId
                : themeId.Trim().ToLowerInvariant();
            lock (Gate)
            {
                _requestedThemeId = normalizedRequested;
                if (!TryBuildSnapshotLocked(normalizedRequested, strictDisk: false, out var resolvedId,
                        out snapshot) || snapshot == null)
                    if (!TryBuildSnapshotLocked(DefaultThemeId, strictDisk: false, out resolvedId, out snapshot) ||
                        snapshot == null)
                        return;

                PublishLocked(resolvedId, snapshot);
            }

            TryHookLocaleChange();
            NotifyChanged(snapshot);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Clears cached fonts and reapplies <see cref="ActiveThemeId" />, optionally reloading on-disk theme
        ///         catalogs first.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         清除已缓存的字体并重新应用 <see cref="ActiveThemeId" />；可选择先从磁盘重新加载主题目录。
        ///     </para>
        /// </summary>
        /// <param name="forceReloadCatalog">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, reloads on-disk theme catalogs before reapplying the active theme.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时，在重新应用当前主题前先从磁盘重新加载主题目录。
        ///     </para>
        /// </param>
        public static void ReapplyActiveTheme(bool forceReloadCatalog)
        {
            if (forceReloadCatalog)
                RitsuShellThemeCatalog.ReloadDiskCatalog(notify: false);
            RitsuShellThemeValueCoerce.InvalidateFontCache();
            ApplyThemeId(ActiveThemeId);
        }

        internal static bool TryReloadActiveThemePreservingLastValid(bool forceReloadCatalog)
        {
            EnsureCatalogHooked();
            if (forceReloadCatalog)
                RitsuShellThemeCatalog.ReloadDiskCatalog(notify: false);
            RitsuShellThemeValueCoerce.InvalidateFontCache();

            RitsuShellTheme? snapshot;
            lock (Gate)
            {
                var targetId = _requestedThemeId ?? _published?.ThemeId ?? DefaultThemeId;
                if (!TryBuildSnapshotLocked(targetId, strictDisk: true, out var resolvedId, out snapshot) ||
                    snapshot == null)
                    return false;

                PublishLocked(resolvedId, snapshot);
            }

            TryHookLocaleChange();
            NotifyChanged(snapshot);
            return true;
        }

        internal static bool TryReloadAllModuleScopesPreservingLastValid()
        {
            var allSucceeded = true;
            foreach (var scope in ModuleScopes.Values)
                if (!scope.TryReloadFromCurrentCatalog(strictDisk: true, invalidateFonts: false))
                    allSucceeded = false;

            return allSucceeded;
        }

        internal static long AllocateSnapshotVersion()
        {
            return Interlocked.Increment(ref _nextSnapshotVersion);
        }

        internal static RitsuShellThemeModRegistration[] GetModRegistrationsSnapshot()
        {
            lock (Gate)
            {
                return [.. ModRegistrations.Values];
            }
        }

        internal static void ValidateRuntimeFontsIfNeeded()
        {
            TryHookLocaleChange();
            var published = Volatile.Read(ref _published);
            if (published == null)
                return;

            var currentLang = RitsuShellThemeValueCoerce.GetCurrentLanguage();
            if (string.Equals(published.Language, currentLang, StringComparison.Ordinal) &&
                RitsuShellThemeValueCoerce.AreFontTokensCurrent(published.Theme.Font,
                    published.FontSubstitution))
            {
                foreach (var scope in ModuleScopes.Values)
                    scope.ValidateFontsIfNeeded();
                return;
            }

            RefreshActiveFontsPreservingTheme(forceRebuild: false);
        }

        private static RitsuShellTheme RecoverDisposedFonts(PublishedThemeState stale)
        {
            if (_recoveringFonts)
                return stale.Theme;

            _recoveringFonts = true;
            try
            {
                RefreshActiveFontsPreservingTheme(forceRebuild: true);
                return Volatile.Read(ref _published)?.Theme ?? stale.Theme;
            }
            finally
            {
                _recoveringFonts = false;
            }
        }

        private static void RefreshActiveFontsPreservingTheme(bool forceRebuild)
        {
            RitsuShellTheme? rebuilt;
            lock (Gate)
            {
                var latest = _published;
                if (latest == null)
                    return;

                if (!forceRebuild)
                {
                    var latestLang = RitsuShellThemeValueCoerce.GetCurrentLanguage();
                    if (string.Equals(latest.Language, latestLang, StringComparison.Ordinal) &&
                        RitsuShellThemeValueCoerce.AreFontTokensCurrent(latest.Theme.Font,
                            latest.FontSubstitution))
                        return;
                }

                RitsuShellThemeValueCoerce.InvalidateFontCache();
                rebuilt = RitsuShellThemeBuilder.RebuildFonts(latest.Theme);
                PublishLocked(latest.ThemeId, rebuilt);
            }

            NotifyChanged(rebuilt);
            foreach (var scope in ModuleScopes.Values)
                scope.OnFontsRefreshed();
        }

        internal static void NotifyExternalFontCacheCleared()
        {
            RitsuShellThemeValueCoerce.InvalidateFontCache();
            QueueDeferredFontRefresh();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers or replaces a mod's default token contribution and optional apply callback, then
        ///         reapplies the active theme and refreshes module scopes. Registered defaults are merged before
        ///         the selected theme's inheritance chain.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册或替换模组的默认令牌贡献及可选应用回调，然后重新应用当前主题并刷新模块作用域。
        ///         已注册的默认令牌会在所选主题的继承链之前合并。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">
        ///         The case-insensitive mod identifier. Surrounding whitespace is removed; a blank value is ignored.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         不区分大小写的模组标识符。首尾空白会被移除；空白值会被忽略。
        ///     </para>
        /// </param>
        /// <param name="defaults">
        ///     <para xml:lang="en">
        ///         The optional token object to clone and merge before theme documents.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的令牌对象；注册时会克隆，并在主题文档之前合并。
        ///     </para>
        /// </param>
        /// <param name="onApply">
        ///     <para xml:lang="en">
        ///         The optional callback invoked after a successful theme application publishes a snapshot.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         成功应用主题并发布快照后调用的可选回调。
        ///     </para>
        /// </param>
        public static void RegisterModTokens(string modId, JsonElement? defaults,
            Action<RitsuShellTheme>? onApply = null)
        {
            if (string.IsNullOrWhiteSpace(modId))
                return;

            var normalizedModId = modId.Trim();
            var ownedDefaults = defaults?.Clone();
            lock (Gate)
            {
                ModRegistrations[normalizedModId] = new(normalizedModId, ownedDefaults, onApply);
            }

            ReapplyActiveTheme(false);
            foreach (var scope in ModuleScopes.Values)
                scope.OnCatalogOrModTokensChanged();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Removes a mod token registration and reapplies the active theme and module scopes when an entry
        ///         was present.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         移除模组令牌注册；若原条目存在，则重新应用当前主题并刷新模块作用域。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">
        ///         The case-insensitive mod identifier. Surrounding whitespace is removed; a blank value is ignored.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         不区分大小写的模组标识符。首尾空白会被移除；空白值会被忽略。
        ///     </para>
        /// </param>
        public static void UnregisterModTokens(string modId)
        {
            if (string.IsNullOrWhiteSpace(modId))
                return;

            var normalizedModId = modId.Trim();
            lock (Gate)
            {
                if (!ModRegistrations.Remove(normalizedModId))
                    return;
            }

            ReapplyActiveTheme(false);
            foreach (var scope in ModuleScopes.Values)
                scope.OnCatalogOrModTokensChanged();
        }

        private static void PublishLocked(string resolvedId, RitsuShellTheme snapshot)
        {
            var version = AllocateSnapshotVersion();
            snapshot.SnapshotVersion = version;
            var published = new PublishedThemeState(
                resolvedId,
                snapshot,
                version,
                RitsuShellThemeValueCoerce.GetCurrentLanguage(),
                RitsuShellThemeValueCoerce.CaptureFontSubstitutionState());
            Volatile.Write(ref _published, published);
        }

        private static void OnCatalogChanged(bool isDiskReload)
        {
            if (isDiskReload)
                return;

            RitsuShellTheme? updatedSnapshot = null;
            lock (Gate)
            {
                var targetId = _requestedThemeId ?? _published?.ThemeId;
                if (!string.IsNullOrWhiteSpace(targetId))
                {
                    var built = TryBuildSnapshotLocked(targetId, strictDisk: false, out var resolvedId,
                                    out var snapshot) &&
                                snapshot != null;
                    if (!built && !string.Equals(targetId, DefaultThemeId, StringComparison.Ordinal))
                        built = TryBuildSnapshotLocked(DefaultThemeId, strictDisk: false, out resolvedId,
                                    out snapshot) &&
                                snapshot != null;

                    if (built && snapshot != null)
                    {
                        PublishLocked(resolvedId, snapshot);
                        updatedSnapshot = snapshot;
                    }
                }
            }

            if (updatedSnapshot != null)
            {
                TryHookLocaleChange();
                NotifyChanged(updatedSnapshot);
            }

            foreach (var scope in ModuleScopes.Values)
                scope.OnCatalogOrModTokensChanged();
        }

        private static bool TryBuildSnapshotLocked(
            string themeId,
            bool strictDisk,
            out string resolvedId,
            out RitsuShellTheme? theme)
        {
            var snapshot = ModRegistrations.Values.ToArray();
            return strictDisk
                ? RitsuShellThemeCatalog.TryBuildSnapshotStrict(themeId, snapshot, out resolvedId, out theme)
                : RitsuShellThemeCatalog.TryBuildSnapshot(themeId, snapshot, out resolvedId, out theme);
        }

        private static void TryHookLocaleChange()
        {
            if (Interlocked.Exchange(ref _uiLanguageHooked, 1) == 0)
                RitsuModuleLocalization.LanguageChanged += OnLocaleChanged;

            if (Volatile.Read(ref _localeHooked))
                return;

            var locManager = LocManager.Instance;
            if (locManager == null)
                return;

            lock (Gate)
            {
                if (_localeHooked)
                    return;

                try
                {
                    locManager.SubscribeToLocaleChange(OnLocaleChanged);
                    _localeHooked = true;
                }
                catch (Exception ex)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[ShellTheme] Could not subscribe to locale changes: {ex}");
                }
            }
        }

        private static void OnLocaleChanged()
        {
            RitsuShellThemeValueCoerce.InvalidateFontCache();
            QueueDeferredFontRefresh();
        }

        private static void QueueDeferredFontRefresh()
        {
            if (Interlocked.Exchange(ref _fontRefreshQueued, 1) != 0)
                return;

            try
            {
                Callable.From(FlushDeferredFontRefresh).CallDeferred();
            }
            catch (Exception ex)
            {
                Interlocked.Exchange(ref _fontRefreshQueued, 0);
                RitsuLibFramework.Logger.Warn(
                    $"[ShellTheme] Could not defer the shell-theme font refresh: {ex}");
            }
        }

        private static void FlushDeferredFontRefresh()
        {
            Interlocked.Exchange(ref _fontRefreshQueued, 0);
            RefreshActiveFontsPreservingTheme(forceRebuild: true);
        }

        private static void NotifyChanged(RitsuShellTheme snapshot)
        {
            RitsuShellThemeModRegistration[] modSnapshot;
            lock (Gate)
            {
                modSnapshot = [.. ModRegistrations.Values];
            }

            var handlers = ThemeChanged?.GetInvocationList();
            if (handlers != null)
                foreach (var handler in handlers)
                    try
                    {
                        ((Action)handler).Invoke();
                    }
                    catch (Exception ex)
                    {
                        RitsuLibFramework.Logger.Warn(
                            $"[ShellTheme] ThemeChanged callback failed: {ex}");
                    }

            foreach (var reg in modSnapshot)
                try
                {
                    reg.OnApply?.Invoke(snapshot);
                }
                catch (Exception ex)
                {
                    RitsuLibFramework.CreateLogger(reg.ModId)
                        .Warn($"[ShellTheme] Theme apply callback failed: {ex}");
                }

            foreach (var scope in ModuleScopes.Values)
                scope.OnGlobalThemeChanged();
        }

        private sealed record PublishedThemeState(
            string ThemeId,
            RitsuShellTheme Theme,
            long Version,
            string? Language,
            FontSubstitutionState FontSubstitution);
    }
}

namespace STS2RitsuLib.Ui.Shell.Theme
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Manages an independent theme selection scope for a specific module or mod UI. A scope may either
    ///         follow the global RitsuLib shell theme (<see cref="FollowShellThemeId" />) or select any
    ///         module-scoped or global theme independently.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为特定模块或模组界面管理独立的主题选择作用域。作用域既可跟随全局 RitsuLib Shell 主题
    ///         （<see cref="FollowShellThemeId" />），也可独立选择任意模块主题或全局主题。
    ///     </para>
    /// </summary>
    public sealed class RitsuShellThemeScope
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Special theme identifier (<c>follow-shell</c>) indicating that this scope follows
        ///         <see cref="RitsuShellThemeRuntime.Current" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         表示当前作用域跟随 <see cref="RitsuShellThemeRuntime.Current" /> 的特殊主题标识符（<c>follow-shell</c>）。
        ///     </para>
        /// </summary>
        public const string FollowShellThemeId = "follow-shell";

        private readonly Lock _gate = new();
        private string? _fallbackThemeId;
        private PublishedScopeState? _published;
        private string _requestedThemeId;

        [ThreadStatic] private static bool _recoveringFonts;

        internal RitsuShellThemeScope(string moduleId, string? defaultThemeId = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(moduleId);
            ModuleId = moduleId.Trim();
            _requestedThemeId = NormalizeRequestedThemeId(defaultThemeId);
            _fallbackThemeId = string.Equals(_requestedThemeId, FollowShellThemeId, StringComparison.Ordinal)
                ? null
                : _requestedThemeId;
            RefreshInitialState();
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the normalized module identifier owning this scope.</para>
        ///     <para xml:lang="zh-CN">获取拥有此作用域的规范化模块标识符。</para>
        /// </summary>
        public string ModuleId { get; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the last requested theme identifier for this scope (including <see cref="FollowShellThemeId" />).
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取此作用域最后请求的主题标识符（包括 <see cref="FollowShellThemeId" />）。
        ///     </para>
        /// </summary>
        public string RequestedThemeId
        {
            get
            {
                lock (_gate)
                {
                    return _requestedThemeId;
                }
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets whether this scope currently resolves its snapshot by following the global shell theme.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取此作用域当前是否通过跟随全局 Shell 主题来解析快照。
        ///     </para>
        /// </summary>
        public bool IsFollowingShell => Volatile.Read(ref _published)?.IsFollowingShell ?? true;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the normalized identifier of the currently active theme snapshot, or
        ///         <see cref="RitsuShellThemeRuntime.ActiveThemeId" /> while following the global shell theme.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取当前活动主题快照的规范化标识符；处于跟随全局 Shell 主题模式时返回
        ///         <see cref="RitsuShellThemeRuntime.ActiveThemeId" />。
        ///     </para>
        /// </summary>
        public string ActiveThemeId
        {
            get
            {
                var published = Volatile.Read(ref _published);
                return published is { IsFollowingShell: false }
                    ? published.ThemeId
                    : RitsuShellThemeRuntime.ActiveThemeId;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the current resolved theme snapshot for this scope via a lock-free atomic read, or
        ///         <see cref="RitsuShellThemeRuntime.Current" /> while following the global shell theme.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         通过无锁原子读取获取此作用域当前解析的主题快照；处于跟随全局 Shell 主题模式时返回
        ///         <see cref="RitsuShellThemeRuntime.Current" />。
        ///     </para>
        /// </summary>
        public RitsuShellTheme Current
        {
            get
            {
                var published = Volatile.Read(ref _published);
                if (published is not { IsFollowingShell: false, Theme: { } theme })
                    return RitsuShellThemeRuntime.Current;

                if (RitsuShellThemeValueCoerce.AreFontInstancesValid(theme.Font))
                    return theme;

                return RecoverDisposedFonts(published);
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Occurs whenever this scope's resolved theme snapshot changes (including global theme updates
        ///         while following the shell theme).
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         每当此作用域解析出的主题快照变化时发生（包括在跟随全局主题模式下的全局主题变更）。
        ///     </para>
        /// </summary>
        public event Action? ThemeChanged;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Applies a theme identifier to this scope. Pass <see langword="null" />, blank, or
        ///         <see cref="FollowShellThemeId" /> to follow the global shell theme. If neither the requested theme
        ///         nor the configured fallback can be built, the scope falls back to following the global shell theme.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为此作用域应用指定主题标识符。传入 <see langword="null" />、空白值或
        ///         <see cref="FollowShellThemeId" /> 可切换为跟随全局 Shell 主题；若请求的主题及回退主题均无法构建，
        ///         则会回退为跟随全局 Shell 主题。
        ///     </para>
        /// </summary>
        /// <param name="themeId">
        ///     <para xml:lang="en">
        ///         Requested theme identifier (optionally qualified with <c>module:</c> or <c>global:</c>), or
        ///         <see cref="FollowShellThemeId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         请求的主题标识符（可选附带 <c>module:</c> 或 <c>global:</c> 前缀），或 <see cref="FollowShellThemeId" />。
        ///     </para>
        /// </param>
        /// <param name="fallbackThemeId">
        ///     <para xml:lang="en">
        ///         Optional fallback theme identifier used when <paramref name="themeId" /> cannot be resolved; when
        ///         nonblank, also updates this scope's remembered fallback.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="themeId" /> 无法解析时的可选回退主题标识符；非空白时也会更新此作用域记录的回退主题。
        ///     </para>
        /// </param>
        public void ApplyThemeId(string? themeId, string? fallbackThemeId = null)
        {
            var normalizedRequest = NormalizeRequestedThemeId(themeId);
            var normalizedFallback = NormalizeOptionalThemeId(fallbackThemeId);

            lock (_gate)
            {
                _requestedThemeId = normalizedRequest;
                if (normalizedFallback != null)
                    _fallbackThemeId = normalizedFallback;

                if (string.Equals(normalizedRequest, FollowShellThemeId, StringComparison.Ordinal))
                {
                    Volatile.Write(ref _published, PublishedScopeState.FollowingShell);
                }
                else if (TryBuildAndPublishLocked(normalizedRequest, strictDisk: false))
                {
                    // Published requested theme.
                }
                else if (!string.IsNullOrWhiteSpace(_fallbackThemeId) &&
                         !string.Equals(_fallbackThemeId, normalizedRequest, StringComparison.Ordinal) &&
                         TryBuildAndPublishLocked(_fallbackThemeId, strictDisk: false))
                {
                    // Published fallback theme.
                }
                else
                {
                    Volatile.Write(ref _published, PublishedScopeState.FollowingShell);
                }
            }

            NotifyChanged();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Rebuilds this scope's active theme while preserving the last valid snapshot if disk files are
        ///         temporarily invalid.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         重新构建此作用域的活动主题；若磁盘主题文件暂时无效，则保留上一个有效快照。
        ///     </para>
        /// </summary>
        /// <param name="forceReloadCatalog">
        ///     <para xml:lang="en">When <see langword="true" />, reloads disk theme catalogs before rebuilding.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时在重建前重新加载磁盘主题目录。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if the reload succeeded; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">重载成功时为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public bool TryReloadPreservingLastValid(bool forceReloadCatalog = true)
        {
            if (forceReloadCatalog)
                RitsuShellThemeCatalog.ReloadDiskCatalog(notify: false);

            return TryReloadFromCurrentCatalog(strictDisk: true, invalidateFonts: true);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns descriptors for themes available to this module scope.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回此模块作用域可用的主题描述符列表。
        ///     </para>
        /// </summary>
        /// <param name="includeGlobalThemes">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, appends global shell themes (including any sharing an identifier
        ///         with a module theme, distinguishable via <see cref="RitsuShellThemeDescriptor.QualifiedId" />).
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时附加全局 Shell 主题（即使与模块主题同名也会一并返回，可通过
        ///         <see cref="RitsuShellThemeDescriptor.QualifiedId" /> 区分）。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A read-only list of available theme descriptors with module-scoped themes listed first.
        ///     </para>
        ///     <para xml:lang="zh-CN">可用主题描述符的只读列表，其中模块作用域主题排在前面。</para>
        /// </returns>
        public IReadOnlyList<RitsuShellThemeDescriptor> GetAvailableThemes(bool includeGlobalThemes = true)
        {
            return RitsuShellThemeCatalog.GetModuleThemes(ModuleId, includeGlobalThemes);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Tries to resolve the human-readable display name for <paramref name="themeId" /> within this scope.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尝试在此作用域内解析 <paramref name="themeId" /> 的显示名称。
        ///     </para>
        /// </summary>
        /// <param name="themeId">
        ///     <para xml:lang="en">
        ///         The case-insensitive theme identifier, optionally qualified with <c>module:</c> or <c>global:</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         不区分大小写的主题标识符，可选附带 <c>module:</c> 或 <c>global:</c> 作用域前缀。
        ///     </para>
        /// </param>
        /// <param name="displayName">
        ///     <para xml:lang="en">
        ///         Receives the trimmed display name on success, or an empty string if the theme does not exist or
        ///         defines no display name.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         成功时接收去除首尾空白后的显示名称；主题不存在或未定义显示名称时为空字符串。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a nonblank display name was resolved; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若解析出非空白显示名称，则为 <see langword="true" />；否则为 <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool TryGetThemeDisplayName(string themeId, out string displayName)
        {
            displayName = "";
            if (!RitsuShellThemeCatalog.TryGetModuleThemeDescriptor(ModuleId, themeId, out var descriptor) ||
                string.IsNullOrWhiteSpace(descriptor.DisplayName))
                return false;

            displayName = descriptor.DisplayName.Trim();
            return true;
        }

        internal void OnGlobalThemeChanged()
        {
            if (IsFollowingShell)
                NotifyChanged();
        }

        internal void OnCatalogOrModTokensChanged()
        {
            bool changed;
            lock (_gate)
            {
                if (string.Equals(_requestedThemeId, FollowShellThemeId, StringComparison.Ordinal))
                    return;

                changed = TryBuildAndPublishLocked(_requestedThemeId, strictDisk: false) ||
                          (!string.IsNullOrWhiteSpace(_fallbackThemeId) &&
                           !string.Equals(_fallbackThemeId, _requestedThemeId, StringComparison.Ordinal) &&
                           TryBuildAndPublishLocked(_fallbackThemeId, strictDisk: false));
            }

            if (changed)
                NotifyChanged();
        }

        internal void OnFontsRefreshed()
        {
            lock (_gate)
            {
                var current = _published;
                if (current is not { IsFollowingShell: false, Theme: { } theme })
                    return;

                var rebuilt = RitsuShellThemeBuilder.RebuildFonts(theme);
                rebuilt.SnapshotVersion = RitsuShellThemeRuntime.AllocateSnapshotVersion();
                Volatile.Write(ref _published, new(current.ThemeId, rebuilt, false));
            }

            NotifyChanged();
        }

        internal void ValidateFontsIfNeeded()
        {
            var published = Volatile.Read(ref _published);
            if (published is not { IsFollowingShell: false, Theme: { } theme })
                return;

            if (!RitsuShellThemeValueCoerce.AreFontInstancesValid(theme.Font))
                RecoverDisposedFonts(published);
        }

        private RitsuShellTheme RecoverDisposedFonts(PublishedScopeState stale)
        {
            if (_recoveringFonts)
                return stale.Theme!;

            _recoveringFonts = true;
            try
            {
                RitsuShellThemeValueCoerce.InvalidateFontCache();
                RitsuShellTheme rebuilt;
                lock (_gate)
                {
                    var current = _published;
                    if (current is not { IsFollowingShell: false, Theme: { } theme })
                        return RitsuShellThemeRuntime.Current;

                    if (RitsuShellThemeValueCoerce.AreFontInstancesValid(theme.Font))
                        return theme;

                    rebuilt = RitsuShellThemeBuilder.RebuildFonts(theme);
                    rebuilt.SnapshotVersion = RitsuShellThemeRuntime.AllocateSnapshotVersion();
                    Volatile.Write(ref _published, new(current.ThemeId, rebuilt, false));
                }

                NotifyChanged();
                return rebuilt;
            }
            finally
            {
                _recoveringFonts = false;
            }
        }

        internal bool TryReloadFromCurrentCatalog(bool strictDisk, bool invalidateFonts)
        {
            if (invalidateFonts)
                RitsuShellThemeValueCoerce.InvalidateFontCache();

            lock (_gate)
            {
                if (string.Equals(_requestedThemeId, FollowShellThemeId, StringComparison.Ordinal))
                {
                    Volatile.Write(ref _published, PublishedScopeState.FollowingShell);
                    return true;
                }

                if (!TryBuildAndPublishLocked(_requestedThemeId, strictDisk))
                    return false;
            }

            NotifyChanged();
            return true;
        }

        private void RefreshInitialState()
        {
            lock (_gate)
            {
                if (string.Equals(_requestedThemeId, FollowShellThemeId, StringComparison.Ordinal))
                {
                    Volatile.Write(ref _published, PublishedScopeState.FollowingShell);
                    return;
                }

                if (!TryBuildAndPublishLocked(_requestedThemeId, strictDisk: false))
                    Volatile.Write(ref _published, PublishedScopeState.FollowingShell);
            }
        }

        private bool TryBuildAndPublishLocked(string themeId, bool strictDisk)
        {
            var modRegistrations = RitsuShellThemeRuntime.GetModRegistrationsSnapshot();
            var ok = strictDisk
                ? RitsuShellThemeCatalog.TryBuildModuleSnapshotStrict(
                    ModuleId, themeId, modRegistrations, out var resolvedId, out var theme)
                : RitsuShellThemeCatalog.TryBuildModuleSnapshot(
                    ModuleId, themeId, modRegistrations, out resolvedId, out theme);
            if (!ok || theme == null)
                return false;

            theme.SnapshotVersion = RitsuShellThemeRuntime.AllocateSnapshotVersion();
            Volatile.Write(ref _published, new(resolvedId, theme, false));
            return true;
        }

        private void NotifyChanged()
        {
            var handlers = ThemeChanged?.GetInvocationList();
            if (handlers == null)
                return;

            foreach (var handler in handlers)
                try
                {
                    ((Action)handler).Invoke();
                }
                catch (Exception ex)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[ShellTheme:{ModuleId}] Scope ThemeChanged callback failed: {ex}");
                }
        }

        private static string NormalizeRequestedThemeId(string? themeId)
        {
            if (string.IsNullOrWhiteSpace(themeId))
                return FollowShellThemeId;

            var normalized = themeId.Trim().ToLowerInvariant();
            return normalized.Length == 0 ? FollowShellThemeId : normalized;
        }

        private static string? NormalizeOptionalThemeId(string? themeId)
        {
            if (string.IsNullOrWhiteSpace(themeId))
                return null;

            var normalized = themeId.Trim().ToLowerInvariant();
            return normalized.Length == 0 ? null : normalized;
        }

        private sealed record PublishedScopeState(
            string ThemeId,
            RitsuShellTheme? Theme,
            bool IsFollowingShell)
        {
            public static readonly PublishedScopeState FollowingShell = new(FollowShellThemeId, null, true);
        }
    }
}

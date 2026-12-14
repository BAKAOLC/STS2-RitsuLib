using System.Reflection;
using System.Text.Json;

namespace STS2RitsuLib.Ui.Shell.Theme
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Manages bundled, on-disk, and runtime-registered <c>.theme.json</c> documents across global and
    ///         module scopes, and resolves inheritance, scope overlays, and token references when building theme
    ///         snapshots.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         管理全局及模块作用域中的内置、磁盘和运行时注册的 <c>.theme.json</c> 文档，并在构建主题快照时解析继承关系、
    ///         作用域覆盖及令牌引用。
    ///     </para>
    /// </summary>
    public static class RitsuShellThemeCatalog
    {
        private const string DefaultThemeId = "default";
        private const string ThemeFileSuffix = ".theme.json";
        private const string GlobalInheritPrefix = "global:";
        private const string ModuleInheritPrefix = "module:";

        private static readonly Lock Gate = new();

        private static readonly Lazy<EmbeddedThemeEntry[]> EmbeddedThemes = new(LoadEmbeddedThemes);

        private static readonly Dictionary<string, RegisteredThemeEntry> RegisteredGlobalThemes =
            new(StringComparer.Ordinal);

        private static readonly Dictionary<string, Dictionary<string, RegisteredThemeEntry>> RegisteredModuleThemes =
            new(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, ModuleCatalogSnapshot> ModuleCatalogs =
            new(StringComparer.OrdinalIgnoreCase);

        private static CatalogSnapshot? _snapshot;
        private static bool _initialBundledExtractionDone;
        private static long _nextRegistrationGeneration;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Occurs after themes are registered, unregistered, or reloaded from disk.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在主题注册、注销或从磁盘重新加载之后发生。
        ///     </para>
        /// </summary>
        public static event Action? CatalogChanged;

        internal static event Action<bool>? InternalCatalogChanged;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets a new ordinally sorted list of normalized global theme identifiers in the current catalog.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取当前目录中所有规范化全局主题标识符的新列表（按序数排序）。
        ///     </para>
        /// </summary>
        public static IReadOnlyList<string> RegisteredThemeIds
        {
            get
            {
                var catalog = GetLoadedCatalogSnapshot();
                var keys = catalog.ById.Keys.ToArray();
                Array.Sort(keys, StringComparer.Ordinal);
                return keys;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Invalidates the cached global and module catalogs so subsequent accesses reload themes from disk
        ///         and active registrations.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使已缓存的全局及模块主题目录失效，以便后续访问时从磁盘与活动注册重新加载主题。
        ///     </para>
        /// </summary>
        public static void InvalidateCache()
        {
            lock (Gate)
            {
                _snapshot = null;
                ModuleCatalogs.Clear();
            }
        }

        internal static bool TryGetDisplayName(string themeId, out string displayName)
        {
            displayName = "";
            if (string.IsNullOrWhiteSpace(themeId))
                return false;

            var normalized = themeId.Trim().ToLowerInvariant();
            var catalog = GetLoadedCatalogSnapshot();
            if (!catalog.ById.TryGetValue(normalized, out var doc) || string.IsNullOrWhiteSpace(doc.DisplayName))
                return false;

            displayName = doc.DisplayName.Trim();
            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Loads bundled, registered, and on-disk global theme files into the catalog if not already loaded.
        ///         On initial load, missing bundled files are extracted beside user-authored themes, and newer
        ///         bundled revisions replace verified older disk copies after a best-effort backup.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若全局主题目录尚未加载，则加载内置、已注册及磁盘上的全局主题文件。首次加载时会将缺失的内置主题提取到用户主题目录；
        ///         若确认磁盘副本修订版本较旧，则会在尽力备份后使用较新的内置修订版本替换。
        ///     </para>
        /// </summary>
        public static void EnsureLoaded()
        {
            lock (Gate)
            {
                if (_snapshot != null)
                    return;

                var allowExtract = !_initialBundledExtractionDone;
                _snapshot = LoadCatalogLocked(allowExtract);
                _initialBundledExtractionDone = true;
            }
        }

        internal static void ReloadDiskCatalog(bool notify = true)
        {
            lock (Gate)
            {
                _snapshot = LoadCatalogLocked(extractMissingOrUpgradeBundled: false);
                ModuleCatalogs.Clear();
                _initialBundledExtractionDone = true;
            }

            if (notify)
                NotifyCatalogChanged(isDiskReload: true);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a global shell theme contributed by a mod. Disposing the returned handle removes only
        ///         this exact registration generation.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册一个由模组提供的全局 Shell 主题。释放返回的句柄只会移除此次注册对应的精确代际。
        ///     </para>
        /// </summary>
        /// <param name="ownerModId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <param name="document">
        ///     <para xml:lang="en">Theme document to register; its JSON elements are cloned on registration.</para>
        ///     <para xml:lang="zh-CN">要注册的主题文档；注册时会克隆其 JSON 元素。</para>
        /// </param>
        /// <param name="replaceExisting">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, replaces an existing global registration owned by the same mod.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时，允许替换同一模组此前注册的相同标识符全局主题。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A lease handle whose disposal unregisters this theme registration.</para>
        ///     <para xml:lang="zh-CN">释放后会注销此次主题注册的租约句柄。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <paramref name="ownerModId" /> is <see langword="null" /> or whitespace, or
        ///         <paramref name="document" /> defines a blank or reserved (<see cref="RitsuShellThemeScope.FollowShellThemeId" />)
        ///         identifier.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="ownerModId" /> 为 <see langword="null" /> 或空白，或者 <paramref name="document" />
        ///         定义了空白或保留的主题标识符（<see cref="RitsuShellThemeScope.FollowShellThemeId" />）。
        ///     </para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="document" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="document" /> 为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         The theme identifier collides with a built-in shell theme, or is already registered without a
        ///         permitted same-owner replacement.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         主题标识符与内置 Shell 主题冲突，或者已被注册且不允许由同一所属模组替换。
        ///     </para>
        /// </exception>
        public static IDisposable RegisterGlobalTheme(
            string ownerModId,
            RitsuShellThemeDocument document,
            bool replaceExisting = false)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(ownerModId);
            ArgumentNullException.ThrowIfNull(document);

            var normalizedOwner = ownerModId.Trim();
            var normalizedId = ValidateRegistrableThemeId(document.Id);
            if (TryGetEmbeddedEntry(normalizedId, out _))
                throw new InvalidOperationException(
                    $"Cannot register global theme '{normalizedId}' because it collides with a built-in shell theme.");

            var cloned = document.CloneDetached();
            cloned.Id = normalizedId;
            long generation;

            lock (Gate)
            {
                if (RegisteredGlobalThemes.TryGetValue(normalizedId, out var existing))
                {
                    if (!replaceExisting ||
                        !string.Equals(existing.OwnerModId, normalizedOwner, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException(
                            $"Global theme '{normalizedId}' is already registered by '{existing.OwnerModId}'.");
                }

                generation = ++_nextRegistrationGeneration;
                RegisteredGlobalThemes[normalizedId] = new(
                    normalizedId,
                    normalizedOwner,
                    null,
                    cloned,
                    generation);
                _snapshot = null;
            }

            NotifyCatalogChanged();
            return new ThemeRegistrationLease(() => UnregisterGlobalTheme(normalizedId, generation));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Deserializes and registers a global shell theme from JSON text.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         从 JSON 文本反序列化并注册一个全局 Shell 主题。
        ///     </para>
        /// </summary>
        /// <param name="ownerModId">
        ///     <para xml:lang="en">Owning mod identifier.</para>
        ///     <para xml:lang="zh-CN">所属模组标识符。</para>
        /// </param>
        /// <param name="json">
        ///     <para xml:lang="en">The <c>.theme.json</c> document content.</para>
        ///     <para xml:lang="zh-CN"><c>.theme.json</c> 文档内容。</para>
        /// </param>
        /// <param name="replaceExisting">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, replaces an existing global registration owned by the same mod.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时，允许替换同一模组此前注册的相同标识符全局主题。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A lease handle whose disposal unregisters this theme registration.</para>
        ///     <para xml:lang="zh-CN">释放后会注销此次主题注册的租约句柄。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <paramref name="ownerModId" /> or <paramref name="json" /> is <see langword="null" /> or
        ///         whitespace, or the deserialized theme identifier is blank or reserved.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="ownerModId" /> 或 <paramref name="json" /> 为 <see langword="null" /> 或空白，或者反序列化得到的主题标识符为空白或保留值。
        ///     </para>
        /// </exception>
        /// <exception cref="InvalidDataException">
        ///     <para xml:lang="en"><paramref name="json" /> deserialized to <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="json" /> 反序列化结果为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="JsonException">
        ///     <para xml:lang="en"><paramref name="json" /> is invalid or cannot be parsed as a theme document.</para>
        ///     <para xml:lang="zh-CN"><paramref name="json" /> 无效或无法解析为主题文档。</para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         The theme identifier collides with a built-in shell theme, or is already registered without a
        ///         permitted same-owner replacement.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         主题标识符与内置 Shell 主题冲突，或者已被注册且不允许由同一所属模组替换。
        ///     </para>
        /// </exception>
        public static IDisposable RegisterGlobalThemeJson(
            string ownerModId,
            string json,
            bool replaceExisting = false)
        {
            var document = RitsuShellThemeDocument.Deserialize(json)
                           ?? throw new InvalidDataException("Theme JSON deserialized to null.");
            return RegisterGlobalTheme(ownerModId, document, replaceExisting);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a module-scoped theme without adding it to the global shell theme selector.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册一个模块作用域主题，不会将其加入全局 Shell 主题选择器。
        ///     </para>
        /// </summary>
        /// <param name="moduleId">
        ///     <para xml:lang="en">Target module identifier.</para>
        ///     <para xml:lang="zh-CN">目标模块标识符。</para>
        /// </param>
        /// <param name="document">
        ///     <para xml:lang="en">Theme document to register; its JSON elements are cloned on registration.</para>
        ///     <para xml:lang="zh-CN">要注册的主题文档；注册时会克隆其 JSON 元素。</para>
        /// </param>
        /// <param name="ownerModId">
        ///     <para xml:lang="en">Optional registering mod identifier; defaults to <paramref name="moduleId" />.</para>
        ///     <para xml:lang="zh-CN">可选的注册模组标识符；默认使用 <paramref name="moduleId" />。</para>
        /// </param>
        /// <param name="replaceExisting">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, replaces an existing registration owned by the same mod in this module.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时，允许替换同一模组此前在该模块中注册的相同标识符主题。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A lease handle whose disposal unregisters this module theme registration.</para>
        ///     <para xml:lang="zh-CN">释放后会注销此次模块主题注册的租约句柄。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <paramref name="moduleId" /> is <see langword="null" /> or whitespace, or
        ///         <paramref name="document" /> defines a blank or reserved (<see cref="RitsuShellThemeScope.FollowShellThemeId" />)
        ///         identifier.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="moduleId" /> 为 <see langword="null" /> 或空白，或者 <paramref name="document" />
        ///         定义了空白或保留的主题标识符（<see cref="RitsuShellThemeScope.FollowShellThemeId" />）。
        ///     </para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="document" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="document" /> 为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         A theme with the same identifier is already registered in <paramref name="moduleId" /> without a
        ///         permitted same-owner replacement.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="moduleId" /> 中已注册相同标识符的主题，且不允许由同一所属模组替换。
        ///     </para>
        /// </exception>
        public static IDisposable RegisterModuleTheme(
            string moduleId,
            RitsuShellThemeDocument document,
            string? ownerModId = null,
            bool replaceExisting = false)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(moduleId);
            ArgumentNullException.ThrowIfNull(document);

            var normalizedModuleId = moduleId.Trim();
            var normalizedOwner = string.IsNullOrWhiteSpace(ownerModId) ? normalizedModuleId : ownerModId.Trim();
            var normalizedId = ValidateRegistrableThemeId(document.Id);
            var cloned = document.CloneDetached();
            cloned.Id = normalizedId;
            long generation;

            lock (Gate)
            {
                if (!RegisteredModuleThemes.TryGetValue(normalizedModuleId, out var byId))
                {
                    byId = new(StringComparer.Ordinal);
                    RegisteredModuleThemes[normalizedModuleId] = byId;
                }

                if (byId.TryGetValue(normalizedId, out var existing))
                {
                    if (!replaceExisting ||
                        !string.Equals(existing.OwnerModId, normalizedOwner, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException(
                            $"Module theme '{normalizedId}' in module '{normalizedModuleId}' is already registered by '{existing.OwnerModId}'.");
                }

                generation = ++_nextRegistrationGeneration;
                byId[normalizedId] = new(
                    normalizedId,
                    normalizedOwner,
                    normalizedModuleId,
                    cloned,
                    generation);
                ModuleCatalogs.Remove(normalizedModuleId);
            }

            NotifyCatalogChanged();
            return new ThemeRegistrationLease(() =>
                UnregisterModuleTheme(normalizedModuleId, normalizedId, generation));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Deserializes and registers a module-scoped theme from JSON text.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         从 JSON 文本反序列化并注册一个模块作用域主题。
        ///     </para>
        /// </summary>
        /// <param name="moduleId">
        ///     <para xml:lang="en">Target module identifier.</para>
        ///     <para xml:lang="zh-CN">目标模块标识符。</para>
        /// </param>
        /// <param name="json">
        ///     <para xml:lang="en">The <c>.theme.json</c> document content.</para>
        ///     <para xml:lang="zh-CN"><c>.theme.json</c> 文档内容。</para>
        /// </param>
        /// <param name="ownerModId">
        ///     <para xml:lang="en">Optional registering mod identifier; defaults to <paramref name="moduleId" />.</para>
        ///     <para xml:lang="zh-CN">可选的注册模组标识符；默认使用 <paramref name="moduleId" />。</para>
        /// </param>
        /// <param name="replaceExisting">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, replaces an existing registration owned by the same mod in this module.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时，允许替换同一模组此前在该模块中注册的相同标识符主题。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A lease handle whose disposal unregisters this module theme registration.</para>
        ///     <para xml:lang="zh-CN">释放后会注销此次模块主题注册的租约句柄。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <paramref name="moduleId" /> or <paramref name="json" /> is <see langword="null" /> or
        ///         whitespace, or the deserialized theme identifier is blank or reserved.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="moduleId" /> 或 <paramref name="json" /> 为 <see langword="null" /> 或空白，或者反序列化得到的主题标识符为空白或保留值。
        ///     </para>
        /// </exception>
        /// <exception cref="InvalidDataException">
        ///     <para xml:lang="en"><paramref name="json" /> deserialized to <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="json" /> 反序列化结果为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="JsonException">
        ///     <para xml:lang="en"><paramref name="json" /> is invalid or cannot be parsed as a theme document.</para>
        ///     <para xml:lang="zh-CN"><paramref name="json" /> 无效或无法解析为主题文档。</para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         A theme with the same identifier is already registered in <paramref name="moduleId" /> without a
        ///         permitted same-owner replacement.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="moduleId" /> 中已注册相同标识符的主题，且不允许由同一所属模组替换。
        ///     </para>
        /// </exception>
        public static IDisposable RegisterModuleThemeJson(
            string moduleId,
            string json,
            string? ownerModId = null,
            bool replaceExisting = false)
        {
            var document = RitsuShellThemeDocument.Deserialize(json)
                           ?? throw new InvalidDataException("Theme JSON deserialized to null.");
            return RegisterModuleTheme(moduleId, document, ownerModId, replaceExisting);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Deserializes and registers a module-scoped theme from UTF-8 JSON bytes.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         从 UTF-8 JSON 字节序列反序列化并注册一个模块作用域主题。
        ///     </para>
        /// </summary>
        /// <param name="moduleId">
        ///     <para xml:lang="en">Target module identifier.</para>
        ///     <para xml:lang="zh-CN">目标模块标识符。</para>
        /// </param>
        /// <param name="utf8Json">
        ///     <para xml:lang="en">The UTF-8 encoded <c>.theme.json</c> bytes.</para>
        ///     <para xml:lang="zh-CN">UTF-8 编码的 <c>.theme.json</c> 字节内容。</para>
        /// </param>
        /// <param name="ownerModId">
        ///     <para xml:lang="en">Optional registering mod identifier; defaults to <paramref name="moduleId" />.</para>
        ///     <para xml:lang="zh-CN">可选的注册模组标识符；默认使用 <paramref name="moduleId" />。</para>
        /// </param>
        /// <param name="replaceExisting">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, replaces an existing registration owned by the same mod in this module.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时，允许替换同一模组此前在该模块中注册的相同标识符主题。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A lease handle whose disposal unregisters this module theme registration.</para>
        ///     <para xml:lang="zh-CN">释放后会注销此次模块主题注册的租约句柄。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <paramref name="moduleId" /> is <see langword="null" /> or whitespace, or the deserialized theme
        ///         identifier is blank or reserved.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="moduleId" /> 为 <see langword="null" /> 或空白，或者反序列化得到的主题标识符为空白或保留值。
        ///     </para>
        /// </exception>
        /// <exception cref="InvalidDataException">
        ///     <para xml:lang="en"><paramref name="utf8Json" /> deserialized to <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="utf8Json" /> 反序列化结果为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="JsonException">
        ///     <para xml:lang="en">
        ///         <paramref name="utf8Json" /> is invalid or cannot be parsed as a theme document.
        ///     </para>
        ///     <para xml:lang="zh-CN"><paramref name="utf8Json" /> 无效或无法解析为主题文档。</para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         A theme with the same identifier is already registered in <paramref name="moduleId" /> without a
        ///         permitted same-owner replacement.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="moduleId" /> 中已注册相同标识符的主题，且不允许由同一所属模组替换。
        ///     </para>
        /// </exception>
        public static IDisposable RegisterModuleThemeJson(
            string moduleId,
            ReadOnlySpan<byte> utf8Json,
            string? ownerModId = null,
            bool replaceExisting = false)
        {
            var document = RitsuShellThemeDocument.Deserialize(utf8Json)
                           ?? throw new InvalidDataException("Theme JSON deserialized to null.");
            return RegisterModuleTheme(moduleId, document, ownerModId, replaceExisting);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Scans an assembly's embedded manifest resources matching <paramref name="resourcePrefix" /> and
        ///         ending with <c>.theme.json</c>, registering all valid non-conflicting documents under
        ///         <paramref name="moduleId" />. Invalid resources are logged and skipped.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         扫描程序集中匹配 <paramref name="resourcePrefix" /> 且以 <c>.theme.json</c> 结尾的嵌入资源，
        ///         并将所有有效且不冲突的主题文档注册到 <paramref name="moduleId" /> 模块下；无效资源会记录警告并跳过。
        ///     </para>
        /// </summary>
        /// <param name="moduleId">
        ///     <para xml:lang="en">Target module identifier.</para>
        ///     <para xml:lang="zh-CN">目标模块标识符。</para>
        /// </param>
        /// <param name="assembly">
        ///     <para xml:lang="en">Assembly containing the embedded <c>.theme.json</c> resources.</para>
        ///     <para xml:lang="zh-CN">包含嵌入 <c>.theme.json</c> 资源的程序集。</para>
        /// </param>
        /// <param name="resourcePrefix">
        ///     <para xml:lang="en">Manifest resource name prefix used to filter embedded theme files.</para>
        ///     <para xml:lang="zh-CN">用于筛选嵌入主题文件的清单资源名称前缀。</para>
        /// </param>
        /// <param name="ownerModId">
        ///     <para xml:lang="en">Optional registering mod identifier; defaults to <paramref name="moduleId" />.</para>
        ///     <para xml:lang="zh-CN">可选的注册模组标识符；默认使用 <paramref name="moduleId" />。</para>
        /// </param>
        /// <param name="replaceExisting">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, replaces existing registrations owned by the same mod in this module.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时，允许替换同一模组此前在该模块中注册的相同标识符主题。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A composite lease handle whose disposal unregisters all loaded themes.</para>
        ///     <para xml:lang="zh-CN">释放后会注销全部已加载主题的组合租约句柄。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <paramref name="moduleId" /> or <paramref name="resourcePrefix" /> is <see langword="null" /> or
        ///         whitespace.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="moduleId" /> 或 <paramref name="resourcePrefix" /> 为 <see langword="null" /> 或空白。
        ///     </para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="assembly" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="assembly" /> 为 <see langword="null" />。</para>
        /// </exception>
        public static IDisposable RegisterModuleEmbeddedThemes(
            string moduleId,
            Assembly assembly,
            string resourcePrefix,
            string? ownerModId = null,
            bool replaceExisting = false)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(moduleId);
            ArgumentNullException.ThrowIfNull(assembly);
            ArgumentException.ThrowIfNullOrWhiteSpace(resourcePrefix);

            var normalizedModuleId = moduleId.Trim();
            var normalizedOwner = string.IsNullOrWhiteSpace(ownerModId) ? normalizedModuleId : ownerModId.Trim();
            var resourceNames = assembly.GetManifestResourceNames()
                .Where(name => name.StartsWith(resourcePrefix, StringComparison.Ordinal) &&
                               name.EndsWith(ThemeFileSuffix, StringComparison.OrdinalIgnoreCase))
                .OrderBy(static name => name, StringComparer.Ordinal)
                .ToArray();

            var registeredEntries = new List<(string ThemeId, long Generation)>(resourceNames.Length);
            foreach (var resourceName in resourceNames)
                try
                {
                    using var stream = assembly.GetManifestResourceStream(resourceName);
                    if (stream == null)
                        continue;

                    var doc = RitsuShellThemeDocument.Deserialize(stream);
                    if (doc == null || string.IsNullOrWhiteSpace(doc.Id))
                        continue;

                    var normalizedId = ValidateRegistrableThemeId(doc.Id);
                    var cloned = doc.CloneDetached();
                    cloned.Id = normalizedId;

                    lock (Gate)
                    {
                        if (!RegisteredModuleThemes.TryGetValue(normalizedModuleId, out var byId))
                        {
                            byId = new(StringComparer.Ordinal);
                            RegisteredModuleThemes[normalizedModuleId] = byId;
                        }

                        if (byId.TryGetValue(normalizedId, out var existing))
                        {
                            if (!replaceExisting ||
                                !string.Equals(existing.OwnerModId, normalizedOwner,
                                    StringComparison.OrdinalIgnoreCase))
                                continue;
                        }

                        var generation = ++_nextRegistrationGeneration;
                        byId[normalizedId] = new(
                            normalizedId,
                            normalizedOwner,
                            normalizedModuleId,
                            cloned,
                            generation);
                        registeredEntries.Add((normalizedId, generation));
                        ModuleCatalogs.Remove(normalizedModuleId);
                    }
                }
                catch (Exception ex)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[ShellTheme] Could not load embedded module theme '{resourceName}' for '{normalizedModuleId}': {ex}");
                }

            if (registeredEntries.Count > 0)
                NotifyCatalogChanged();

            return new ThemeRegistrationLease(() =>
            {
                var removedAny = false;
                lock (Gate)
                {
                    if (RegisteredModuleThemes.TryGetValue(normalizedModuleId, out var byId))
                    {
                        foreach (var (themeId, generation) in registeredEntries)
                            if (byId.TryGetValue(themeId, out var current) && current.Generation == generation)
                            {
                                byId.Remove(themeId);
                                removedAny = true;
                            }

                        if (byId.Count == 0)
                            RegisteredModuleThemes.Remove(normalizedModuleId);
                    }

                    if (removedAny)
                        ModuleCatalogs.Remove(normalizedModuleId);
                }

                if (removedAny)
                    NotifyCatalogChanged();
            });
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns descriptors for all currently available global shell themes.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回当前所有可用全局 Shell 主题的描述符列表。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A read-only list of global theme descriptors, with <c>default</c> first followed by remaining
        ///         themes in ordinal identifier order.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         全局主题描述符的只读列表，其中 <c>default</c> 排在首位，其余主题按标识符序数顺序排列。
        ///     </para>
        /// </returns>
        public static IReadOnlyList<RitsuShellThemeDescriptor> GetGlobalThemes()
        {
            var catalog = GetLoadedCatalogSnapshot();
            return
            [
                .. catalog.DescriptorsById.Values
                    .OrderBy(static d => string.Equals(d.Id, DefaultThemeId, StringComparison.Ordinal) ? 0 : 1)
                    .ThenBy(static d => d.Id, StringComparer.Ordinal),
            ];
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns descriptors for themes available to <paramref name="moduleId" />, listing module-scoped
        ///         themes first and optionally appending global shell themes. When a global theme shares an
        ///         identifier with a module theme, both descriptors are returned and can be disambiguated via
        ///         <see cref="RitsuShellThemeDescriptor.QualifiedId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回指定模块 <paramref name="moduleId" /> 可用的主题描述符，优先列出模块主题，
        ///         并可选择附加全局 Shell 主题。当全局主题与模块主题同名时，两者均会返回，
        ///         可通过 <see cref="RitsuShellThemeDescriptor.QualifiedId" /> 无歧义区分。
        ///     </para>
        /// </summary>
        /// <param name="moduleId">
        ///     <para xml:lang="en">Target module identifier.</para>
        ///     <para xml:lang="zh-CN">目标模块标识符。</para>
        /// </param>
        /// <param name="includeGlobalThemes">
        ///     <para xml:lang="en">When <see langword="true" />, appends global shell themes.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时附加全局 Shell 主题。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A read-only list of theme descriptors ordered with module themes first, optionally followed by
        ///         global shell themes.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         按模块主题优先、可选附加全局 Shell 主题的顺序排列的主题描述符只读列表。
        ///     </para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en"><paramref name="moduleId" /> is <see langword="null" /> or whitespace.</para>
        ///     <para xml:lang="zh-CN"><paramref name="moduleId" /> 为 <see langword="null" /> 或空白。</para>
        /// </exception>
        public static IReadOnlyList<RitsuShellThemeDescriptor> GetModuleThemes(
            string moduleId,
            bool includeGlobalThemes = true)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(moduleId);

            var normalizedModuleId = moduleId.Trim();
            var moduleCatalog = GetLoadedModuleCatalogSnapshot(normalizedModuleId);
            var results = new List<RitsuShellThemeDescriptor>(moduleCatalog.DescriptorsById.Count + 24);
            results.AddRange(moduleCatalog.DescriptorsById.Values.OrderBy(static d => d.Id, StringComparer.Ordinal));

            if (!includeGlobalThemes)
                return results;

            var globalCatalog = GetLoadedCatalogSnapshot();
            foreach (var descriptor in globalCatalog.DescriptorsById.Values
                         .OrderBy(static d => string.Equals(d.Id, DefaultThemeId, StringComparison.Ordinal) ? 0 : 1)
                         .ThenBy(static d => d.Id, StringComparer.Ordinal))
                results.Add(descriptor);

            return results;
        }

        /// <summary>
        ///     <para xml:lang="en">Tries to look up the descriptor for a global theme.</para>
        ///     <para xml:lang="zh-CN">尝试查找全局主题的描述符。</para>
        /// </summary>
        /// <param name="themeId">
        ///     <para xml:lang="en">The case-insensitive global theme identifier to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的不区分大小写全局主题标识符。</para>
        /// </param>
        /// <param name="descriptor">
        ///     <para xml:lang="en">
        ///         Receives the matching descriptor on success; otherwise, <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">成功时接收匹配的主题描述符；否则为 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a global theme with <paramref name="themeId" /> exists; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若存在对应 <paramref name="themeId" /> 的全局主题，则为 <see langword="true" />；否则为
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TryGetGlobalThemeDescriptor(string themeId, out RitsuShellThemeDescriptor descriptor)
        {
            descriptor = null!;
            if (string.IsNullOrWhiteSpace(themeId))
                return false;

            var normalized = themeId.Trim().ToLowerInvariant();
            var catalog = GetLoadedCatalogSnapshot();
            return catalog.DescriptorsById.TryGetValue(normalized, out descriptor!);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Tries to look up the descriptor for a theme visible to <paramref name="moduleId" />, preferring
        ///         module-scoped definitions over global definitions unless qualified with a <c>module:</c> or
        ///         <c>global:</c> scope prefix.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尝试查找模块 <paramref name="moduleId" /> 可见的主题描述符；未带作用域前缀时优先匹配模块主题定义，
        ///         也可使用 <c>module:</c> 或 <c>global:</c> 前缀显式限定作用域。
        ///     </para>
        /// </summary>
        /// <param name="moduleId">
        ///     <para xml:lang="en">Target module identifier.</para>
        ///     <para xml:lang="zh-CN">目标模块标识符。</para>
        /// </param>
        /// <param name="themeId">
        ///     <para xml:lang="en">
        ///         The case-insensitive theme identifier, optionally qualified with <c>module:</c> or <c>global:</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         不区分大小写的主题标识符，可选附带 <c>module:</c> 或 <c>global:</c> 作用域前缀。
        ///     </para>
        /// </param>
        /// <param name="descriptor">
        ///     <para xml:lang="en">
        ///         Receives the matching descriptor on success; otherwise, <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">成功时接收匹配的主题描述符；否则为 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a matching theme descriptor is found; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若找到匹配的主题描述符，则为 <see langword="true" />；否则为 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TryGetModuleThemeDescriptor(
            string moduleId,
            string themeId,
            out RitsuShellThemeDescriptor descriptor)
        {
            descriptor = null!;
            if (string.IsNullOrWhiteSpace(moduleId) || string.IsNullOrWhiteSpace(themeId))
                return false;

            var (scopePreference, bareId) = ParseQualifiedThemeReference(themeId);
            if (bareId.Length == 0)
                return false;

            if (scopePreference != ThemeScopePreference.GlobalOnly)
            {
                var moduleCatalog = GetLoadedModuleCatalogSnapshot(moduleId.Trim());
                if (moduleCatalog.DescriptorsById.TryGetValue(bareId, out descriptor!))
                    return true;
                if (scopePreference == ThemeScopePreference.ModuleOnly)
                    return false;
            }

            var globalCatalog = GetLoadedCatalogSnapshot();
            return globalCatalog.DescriptorsById.TryGetValue(bareId, out descriptor!);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Tries to build a merged, reference-resolved <see cref="RitsuShellTheme" /> snapshot for
        ///         <paramref name="themeId" />, including registered mod defaults.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尝试为 <paramref name="themeId" /> 构建已合并并完成引用解析的
        ///         <see cref="RitsuShellTheme" /> 快照，其中包含已注册的模组默认令牌。
        ///     </para>
        /// </summary>
        /// <param name="themeId">
        ///     <para xml:lang="en">
        ///         The case-insensitive theme identifier. A blank value selects <c>default</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         不区分大小写的主题标识符；空白值选择 <c>default</c>。
        ///     </para>
        /// </param>
        /// <param name="modRegistrations">
        ///     <para xml:lang="en">The registered mod token contributions to merge before theme documents.</para>
        ///     <para xml:lang="zh-CN">在主题文档之前合并的已注册模组令牌贡献。</para>
        /// </param>
        /// <param name="resolvedId">
        ///     <para xml:lang="en">
        ///         Receives the normalized requested identifier, including when the build fails.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         接收规范化后的请求标识符，包括构建失败时。
        ///     </para>
        /// </param>
        /// <param name="theme">
        ///     <para xml:lang="en">
        ///         Receives the completed snapshot on success, or <see langword="null" /> on failure.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         成功时接收构建完成的快照；失败时为 <see langword="null" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the target exists, its inheritance chain is valid, and all token
        ///         references resolve; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若目标存在、继承链有效且所有令牌引用均可解析，则为 <see langword="true" />；否则为
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TryBuildSnapshot(
            string themeId,
            IReadOnlyList<RitsuShellThemeModRegistration> modRegistrations,
            out string resolvedId,
            out RitsuShellTheme? theme)
        {
            return TryBuildSnapshotCore(themeId, modRegistrations, rejectFailedDiskOverrides: false,
                out resolvedId, out theme);
        }

        internal static bool TryBuildSnapshotStrict(
            string themeId,
            IReadOnlyList<RitsuShellThemeModRegistration> modRegistrations,
            out string resolvedId,
            out RitsuShellTheme? theme)
        {
            return TryBuildSnapshotCore(themeId, modRegistrations, rejectFailedDiskOverrides: true,
                out resolvedId, out theme);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Tries to build a merged, reference-resolved <see cref="RitsuShellTheme" /> snapshot for a module,
        ///         resolving module-scoped themes first and falling back to global shell themes.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尝试为指定模块构建已合并并完成引用解析的 <see cref="RitsuShellTheme" /> 快照，
        ///         优先解析模块作用域主题并回退到全局 Shell 主题。
        ///     </para>
        /// </summary>
        /// <param name="moduleId">
        ///     <para xml:lang="en">Target module identifier.</para>
        ///     <para xml:lang="zh-CN">目标模块标识符。</para>
        /// </param>
        /// <param name="themeId">
        ///     <para xml:lang="en">
        ///         The case-insensitive theme identifier to build, optionally qualified with <c>module:</c> or
        ///         <c>global:</c>. A blank bare identifier selects <c>default</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         要构建的不区分大小写主题标识符，可选附带 <c>module:</c> 或 <c>global:</c> 前缀；空白的基础标识符选择 <c>default</c>。
        ///     </para>
        /// </param>
        /// <param name="modRegistrations">
        ///     <para xml:lang="en">Registered mod default token contributions.</para>
        ///     <para xml:lang="zh-CN">已注册的模组默认令牌贡献。</para>
        /// </param>
        /// <param name="resolvedId">
        ///     <para xml:lang="en">
        ///         Receives the normalized theme identifier (preserving any explicit scope prefix), including when
        ///         the build fails.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         接收规范化后的主题标识符（保留显式作用域前缀），包括构建失败时。
        ///     </para>
        /// </param>
        /// <param name="theme">
        ///     <para xml:lang="en">Receives the resolved snapshot on success, or <see langword="null" /> on failure.</para>
        ///     <para xml:lang="zh-CN">成功时接收解析后的主题快照；失败时为 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the target exists, its inheritance chain is valid, and all token
        ///         references resolve; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若目标存在、继承链有效且所有令牌引用均可解析，则为 <see langword="true" />；否则为
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en"><paramref name="moduleId" /> is <see langword="null" /> or whitespace.</para>
        ///     <para xml:lang="zh-CN"><paramref name="moduleId" /> 为 <see langword="null" /> 或空白。</para>
        /// </exception>
        public static bool TryBuildModuleSnapshot(
            string moduleId,
            string themeId,
            IReadOnlyList<RitsuShellThemeModRegistration> modRegistrations,
            out string resolvedId,
            out RitsuShellTheme? theme)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(moduleId);
            return TryBuildModuleSnapshotCore(moduleId.Trim(), themeId, modRegistrations,
                rejectFailedDiskOverrides: false, out resolvedId, out theme);
        }

        internal static bool TryBuildModuleSnapshotStrict(
            string moduleId,
            string themeId,
            IReadOnlyList<RitsuShellThemeModRegistration> modRegistrations,
            out string resolvedId,
            out RitsuShellTheme? theme)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(moduleId);
            return TryBuildModuleSnapshotCore(moduleId.Trim(), themeId, modRegistrations,
                rejectFailedDiskOverrides: true, out resolvedId, out theme);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Tries to replace one disk theme file with its bundled counterpart.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尝试使用对应的内置主题替换一个磁盘主题文件。
        ///     </para>
        /// </summary>
        /// <param name="themeId">
        ///     <para xml:lang="en">
        ///         The case-insensitive theme identifier to restore. A blank value selects <c>default</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         要恢复的不区分大小写主题标识符；空白值选择 <c>default</c>。
        ///     </para>
        /// </param>
        /// <param name="restoredPath">
        ///     <para xml:lang="en">
        ///         Receives the absolute path of the restored file on success, or an empty string on failure.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         成功时接收已恢复文件的绝对路径；失败时为空字符串。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a bundled counterpart exists and is written successfully;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若存在内置对应项且成功写入，则为 <see langword="true" />；否则为
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TryRestoreDiskThemeFromEmbedded(string themeId, out string restoredPath)
        {
            restoredPath = "";
            var requestedId = string.IsNullOrWhiteSpace(themeId)
                ? DefaultThemeId
                : themeId.Trim().ToLowerInvariant();
            if (!TryGetEmbeddedEntry(requestedId, out var entry))
                return false;
            if (!RitsuShellThemePaths.TryEnsureShellThemesDirectory(out var themesAbs))
                return false;
            try
            {
                using var _ = RitsuShellThemeFileWatcher.SuppressInternalWrites();
                restoredPath = Path.Combine(themesAbs, $"{requestedId}{ThemeFileSuffix}");
                File.WriteAllBytes(restoredPath, entry.Bytes);
                InvalidateCache();
                return true;
            }
            catch (Exception ex)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[ShellTheme] Could not restore bundled theme '{requestedId}': {ex}");
                restoredPath = "";
                return false;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Tries to replace every existing disk theme that has a bundled counterpart.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尝试替换所有存在内置对应项的现有磁盘主题。
        ///     </para>
        /// </summary>
        /// <param name="restoredCount">
        ///     <para xml:lang="en">
        ///         Receives the number of files replaced before the method completes or fails.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         接收方法完成或失败前已替换的文件数。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if enumeration and all required writes complete; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若枚举及所有必要写入均完成，则为 <see langword="true" />；否则为
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TryRestoreAllExistingDiskThemesFromEmbedded(out int restoredCount)
        {
            restoredCount = 0;
            if (!RitsuShellThemePaths.TryEnsureShellThemesDirectory(out var themesAbs))
                return false;

            try
            {
                using var _ = RitsuShellThemeFileWatcher.SuppressInternalWrites();
                foreach (var entry in EmbeddedThemes.Value)
                {
                    var targetFile = Path.Combine(themesAbs, $"{entry.Id}{ThemeFileSuffix}");
                    if (!File.Exists(targetFile))
                        continue;

                    File.WriteAllBytes(targetFile, entry.Bytes);
                    restoredCount++;
                }

                InvalidateCache();
                return true;
            }
            catch (Exception ex)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[ShellTheme] Could not restore existing disk themes in '{themesAbs}': {ex}");
                return false;
            }
        }

        private static bool TryBuildSnapshotCore(
            string themeId,
            IReadOnlyList<RitsuShellThemeModRegistration> modRegistrations,
            bool rejectFailedDiskOverrides,
            out string resolvedId,
            out RitsuShellTheme? theme)
        {
            resolvedId = string.IsNullOrWhiteSpace(themeId)
                ? DefaultThemeId
                : themeId.Trim().ToLowerInvariant();
            theme = null;
            var catalog = GetLoadedCatalogSnapshot();

            if (rejectFailedDiskOverrides &&
                (catalog.DiskEnumerationFailed || catalog.FailedDiskThemeIds.Contains(resolvedId)))
                return false;

            if (!catalog.ById.TryGetValue(resolvedId, out var leaf))
                return false;

            if (!TryResolveInheritanceChain(catalog.ById, null, leaf, leafIsModule: false, out var chain))
                return false;

            if (rejectFailedDiskOverrides &&
                chain.Any(node => catalog.FailedDiskThemeIds.Contains(node.Document.Id.Trim().ToLowerInvariant())))
                return false;

            return TryMaterializeSnapshot(resolvedId, leaf, chain, modRegistrations, activeModuleId: null, out theme);
        }

        private static bool TryBuildModuleSnapshotCore(
            string moduleId,
            string themeId,
            IReadOnlyList<RitsuShellThemeModRegistration> modRegistrations,
            bool rejectFailedDiskOverrides,
            out string resolvedId,
            out RitsuShellTheme? theme)
        {
            var (scopePreference, bareId) = ParseQualifiedThemeReference(themeId);
            var effectiveBareId = bareId.Length == 0 ? DefaultThemeId : bareId;
            resolvedId = scopePreference switch
            {
                ThemeScopePreference.GlobalOnly => $"global:{effectiveBareId}",
                ThemeScopePreference.ModuleOnly => $"module:{effectiveBareId}",
                _ => effectiveBareId,
            };
            theme = null;

            var globalCatalog = GetLoadedCatalogSnapshot();
            var moduleCatalog = GetLoadedModuleCatalogSnapshot(moduleId);

            if (rejectFailedDiskOverrides &&
                (globalCatalog.DiskEnumerationFailed || moduleCatalog.DiskEnumerationFailed))
                return false;

            var leafIsModule = false;
            if (scopePreference != ThemeScopePreference.GlobalOnly &&
                moduleCatalog.ById.TryGetValue(effectiveBareId, out var leaf))
            {
                leafIsModule = true;
            }
            else if (scopePreference == ThemeScopePreference.ModuleOnly ||
                     !globalCatalog.ById.TryGetValue(effectiveBareId, out leaf))
            {
                return false;
            }

            if (rejectFailedDiskOverrides &&
                (leafIsModule
                    ? moduleCatalog.FailedDiskThemeIds.Contains(effectiveBareId)
                    : globalCatalog.FailedDiskThemeIds.Contains(effectiveBareId)))
                return false;

            if (!TryResolveInheritanceChain(globalCatalog.ById, moduleCatalog.ById, leaf, leafIsModule, out var chain))
                return false;

            if (rejectFailedDiskOverrides &&
                chain.Any(node =>
                {
                    var id = node.Document.Id.Trim().ToLowerInvariant();
                    return node.IsModule
                        ? moduleCatalog.FailedDiskThemeIds.Contains(id)
                        : globalCatalog.FailedDiskThemeIds.Contains(id);
                }))
                return false;

            return TryMaterializeSnapshot(resolvedId, leaf, chain, modRegistrations, moduleId, out theme);
        }

        private static bool TryMaterializeSnapshot(
            string resolvedId,
            RitsuShellThemeDocument leaf,
            List<InheritanceNode> chain,
            IReadOnlyList<RitsuShellThemeModRegistration> modRegistrations,
            string? activeModuleId,
            out RitsuShellTheme? theme)
        {
            theme = null;
            var tokens = new Dictionary<string, object?>(192, StringComparer.Ordinal);
            var ancestorPrefixes = new HashSet<string>(192, StringComparer.Ordinal);
            var extensions = new Dictionary<string, JsonElement>(StringComparer.Ordinal);

            if (modRegistrations.Count > 0)
            {
                var orderedRegs = modRegistrations.ToArray();
                Array.Sort(orderedRegs, static (a, b) =>
                    StringComparer.OrdinalIgnoreCase.Compare(a.ModId, b.ModId));
                foreach (var reg in orderedRegs)
                    if (reg.Defaults.HasValue)
                        RitsuShellThemeMerger.FlattenInto(tokens, ancestorPrefixes, "", reg.Defaults.Value);
            }

            var activeModuleScopeKey = string.IsNullOrWhiteSpace(activeModuleId)
                ? null
                : $"mod:{activeModuleId}";

            foreach (var node in chain)
            {
                var doc = node.Document;
                MergeDocumentBranches(tokens, ancestorPrefixes, doc);

                if (doc.Extensions != null)
                    foreach (var pair in doc.Extensions)
                        extensions[pair.Key] = pair.Value.Clone();

                MergeScopeIfPresent(tokens, ancestorPrefixes, doc, "global");
                MergeScopeIfPresent(tokens, ancestorPrefixes, doc, "shell");
                MergeScopeIfPresent(tokens, ancestorPrefixes, doc, "modSettings");
                if (doc.Scopes == null)
                    continue;

                var modScopeKeys = doc.Scopes.Keys
                    .Where(static k => k.StartsWith("mod:", StringComparison.Ordinal))
                    .ToArray();
                if (modScopeKeys.Length == 0)
                    continue;

                Array.Sort(modScopeKeys, StringComparer.Ordinal);
                if (activeModuleScopeKey != null)
                {
                    foreach (var scopeKey in modScopeKeys)
                        if (string.Equals(scopeKey, activeModuleScopeKey, StringComparison.OrdinalIgnoreCase))
                            MergeScopeBlock(tokens, ancestorPrefixes, doc.Scopes[scopeKey], extensions);
                }
                else
                {
                    foreach (var scopeKey in modScopeKeys)
                        MergeScopeBlock(tokens, ancestorPrefixes, doc.Scopes[scopeKey], extensions);
                }
            }

            var explicitKeys = new HashSet<string>(tokens.Keys, StringComparer.Ordinal);
            var explicitRefs = RitsuShellThemeReferenceResolver.CollectReferenceEntries(tokens);
            RitsuShellThemeBuilder.SeedFixedConstants(tokens);
            if (explicitRefs.Count > 0)
            {
                RitsuShellThemeReferenceResolver.ResolveAvailable(tokens);
                RitsuShellThemeBuilder.MaterializeBaseDerivedDefaults(tokens);
                RitsuShellThemeReferenceResolver.ResolveAvailable(tokens);
            }

            RitsuShellThemeBuilder.MaterializeDerivedDefaults(tokens);

            var errors = new List<string>();
            RitsuShellThemeReferenceResolver.ResolveAll(tokens, errors);
            if (errors.Count > 0)
            {
                foreach (var error in errors)
                    RitsuLibFramework.Logger.Warn($"[ShellTheme:{resolvedId}] {error}");
                return false;
            }

            if (explicitRefs.Count > 0 &&
                !TryConvergeDerivedReferences(resolvedId, tokens, explicitKeys, explicitRefs))
                return false;

            var presentPrefixes = RitsuShellThemeMerger.BuildPrefixIndex(tokens);
            theme = RitsuShellThemeBuilder.Build(resolvedId, leaf.DisplayName, tokens, presentPrefixes, extensions);
            return true;
        }

        private static bool TryConvergeDerivedReferences(
            string resolvedId,
            Dictionary<string, object?> tokens,
            HashSet<string> explicitKeys,
            List<(string Key, string RawRef)> explicitRefs)
        {
            var maxIterations = explicitRefs.Count + 2;
            var nextTokens = new Dictionary<string, object?>(tokens.Count, StringComparer.Ordinal);
            var errors = new List<string>();

            for (var iteration = 0; iteration < maxIterations; iteration++)
            {
                foreach (var key in tokens.Keys.ToArray())
                    if (!explicitKeys.Contains(key))
                        tokens.Remove(key);

                RitsuShellThemeBuilder.MaterializeDerivedDefaults(tokens);

                nextTokens.Clear();
                foreach (var pair in tokens)
                    nextTokens[pair.Key] = pair.Value;

                foreach (var (key, rawRef) in explicitRefs)
                    nextTokens[key] = rawRef;

                errors.Clear();
                RitsuShellThemeReferenceResolver.ResolveAll(nextTokens, errors);
                if (errors.Count > 0)
                {
                    foreach (var error in errors)
                        RitsuLibFramework.Logger.Warn($"[ShellTheme:{resolvedId}] {error}");
                    return false;
                }

                var changed = false;
                foreach (var (key, _) in explicitRefs)
                {
                    var prev = tokens.GetValueOrDefault(key);
                    var next = nextTokens.GetValueOrDefault(key);
                    if (Equals(prev, next))
                        continue;

                    tokens[key] = next;
                    changed = true;
                }

                if (!changed)
                    return true;
            }

            RitsuLibFramework.Logger.Warn(
                $"[ShellTheme:{resolvedId}] Theme reference resolution did not converge (possible indirect cycle through derived tokens).");
            return false;
        }

        private static CatalogSnapshot LoadCatalogLocked(bool extractMissingOrUpgradeBundled)
        {
            var embedded = EmbeddedThemes.Value;
            var map = new Dictionary<string, RitsuShellThemeDocument>(embedded.Length, StringComparer.Ordinal);
            var descriptors =
                new Dictionary<string, RitsuShellThemeDescriptor>(embedded.Length, StringComparer.Ordinal);
            var failedDiskIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in embedded)
            {
                map[entry.Id] = entry.Document;
                descriptors[entry.Id] = new(
                    entry.Id,
                    entry.Document.DisplayName,
                    null,
                    null,
                    RitsuShellThemeSourceKind.Bundled,
                    entry.Document.Inherits);
            }

            foreach (var registered in RegisteredGlobalThemes.Values)
            {
                map[registered.ThemeId] = registered.Document;
                descriptors[registered.ThemeId] = new(
                    registered.ThemeId,
                    registered.Document.DisplayName,
                    registered.OwnerModId,
                    null,
                    RitsuShellThemeSourceKind.ModGlobal,
                    registered.Document.Inherits);
            }

            if (!RitsuShellThemePaths.TryEnsureShellThemesDirectory(out var themesAbs))
                return new(map, descriptors, failedDiskIds, true);

            if (extractMissingOrUpgradeBundled)
                using (RitsuShellThemeFileWatcher.SuppressInternalWrites())
                {
                    foreach (var entry in embedded)
                        try
                        {
                            var targetFile = Path.Combine(themesAbs, $"{entry.Id}{ThemeFileSuffix}");
                            if (!File.Exists(targetFile))
                            {
                                File.WriteAllBytes(targetFile, entry.Bytes);
                                continue;
                            }

                            if (!ShouldOverwriteDiskTheme(targetFile, entry.Version))
                                continue;

                            TryBackupThemeFile(targetFile);
                            File.WriteAllBytes(targetFile, entry.Bytes);
                        }
                        catch (Exception ex)
                        {
                            RitsuLibFramework.Logger.Warn(
                                $"[ShellTheme] Could not extract bundled theme '{entry.Id}' to '{themesAbs}': {ex}");
                        }
                }

            var diskEnumerationFailed = false;
            try
            {
                var diskPaths = Directory.GetFiles(themesAbs, "*" + ThemeFileSuffix, SearchOption.TopDirectoryOnly);
                Array.Sort(diskPaths, StringComparer.OrdinalIgnoreCase);
                foreach (var path in diskPaths)
                    try
                    {
                        using var fs = File.OpenRead(path);
                        var diskDoc = RitsuShellThemeDocument.Deserialize(fs);
                        if (diskDoc == null || string.IsNullOrWhiteSpace(diskDoc.Id))
                        {
                            if (TryExtractThemeIdFromFileName(path, out var emptyId))
                                failedDiskIds.Add(emptyId);
                            continue;
                        }

                        var did = diskDoc.Id.Trim().ToLowerInvariant();
                        map[did] = diskDoc;
                        descriptors[did] = new(
                            did,
                            diskDoc.DisplayName,
                            descriptors.TryGetValue(did, out var prevDescriptor) ? prevDescriptor.OwnerModId : null,
                            null,
                            RitsuShellThemeSourceKind.Disk,
                            diskDoc.Inherits);
                        failedDiskIds.Remove(did);
                    }
                    catch (Exception ex)
                    {
                        if (TryExtractThemeIdFromFileName(path, out var failedId))
                            failedDiskIds.Add(failedId);
                        RitsuLibFramework.Logger.Warn(
                            $"[ShellTheme] Could not load disk theme '{path}': {ex}");
                    }
            }
            catch (Exception ex)
            {
                diskEnumerationFailed = true;
                RitsuLibFramework.Logger.Warn(
                    $"[ShellTheme] Could not enumerate disk themes in '{themesAbs}': {ex}");
            }

            return new(map, descriptors, failedDiskIds, diskEnumerationFailed);
        }

        private static ModuleCatalogSnapshot LoadModuleCatalogLocked(string moduleId)
        {
            var map = new Dictionary<string, RitsuShellThemeDocument>(StringComparer.Ordinal);
            var descriptors = new Dictionary<string, RitsuShellThemeDescriptor>(StringComparer.Ordinal);
            var failedDiskIds = new HashSet<string>(StringComparer.Ordinal);

            if (RegisteredModuleThemes.TryGetValue(moduleId, out var registeredById))
                foreach (var registered in registeredById.Values)
                {
                    map[registered.ThemeId] = registered.Document;
                    descriptors[registered.ThemeId] = new(
                        registered.ThemeId,
                        registered.Document.DisplayName,
                        registered.OwnerModId,
                        moduleId,
                        RitsuShellThemeSourceKind.ModuleEmbedded,
                        registered.Document.Inherits);
                }

            if (!RitsuShellThemePaths.TryResolveModuleThemesDirectory(moduleId, out var moduleThemesAbs))
                return new(map, descriptors, failedDiskIds, true);

            if (!Directory.Exists(moduleThemesAbs))
                return new(map, descriptors, failedDiskIds, false);

            var diskEnumerationFailed = false;
            try
            {
                var diskPaths =
                    Directory.GetFiles(moduleThemesAbs, "*" + ThemeFileSuffix, SearchOption.TopDirectoryOnly);
                Array.Sort(diskPaths, StringComparer.OrdinalIgnoreCase);
                foreach (var path in diskPaths)
                    try
                    {
                        using var fs = File.OpenRead(path);
                        var diskDoc = RitsuShellThemeDocument.Deserialize(fs);
                        if (diskDoc == null || string.IsNullOrWhiteSpace(diskDoc.Id))
                        {
                            if (TryExtractThemeIdFromFileName(path, out var emptyId))
                                failedDiskIds.Add(emptyId);
                            continue;
                        }

                        var did = diskDoc.Id.Trim().ToLowerInvariant();
                        map[did] = diskDoc;
                        descriptors[did] = new(
                            did,
                            diskDoc.DisplayName,
                            descriptors.TryGetValue(did, out var prevDescriptor) ? prevDescriptor.OwnerModId : null,
                            moduleId,
                            RitsuShellThemeSourceKind.ModuleDisk,
                            diskDoc.Inherits);
                        failedDiskIds.Remove(did);
                    }
                    catch (Exception ex)
                    {
                        if (TryExtractThemeIdFromFileName(path, out var failedId))
                            failedDiskIds.Add(failedId);
                        RitsuLibFramework.Logger.Warn(
                            $"[ShellTheme:{moduleId}] Could not load module disk theme '{path}': {ex}");
                    }
            }
            catch (Exception ex)
            {
                diskEnumerationFailed = true;
                RitsuLibFramework.Logger.Warn(
                    $"[ShellTheme:{moduleId}] Could not enumerate module disk themes in '{moduleThemesAbs}': {ex}");
            }

            return new(map, descriptors, failedDiskIds, diskEnumerationFailed);
        }

        private static ModuleCatalogSnapshot GetLoadedModuleCatalogSnapshot(string moduleId)
        {
            lock (Gate)
            {
                if (ModuleCatalogs.TryGetValue(moduleId, out var existing))
                    return existing;

                var loaded = LoadModuleCatalogLocked(moduleId);
                ModuleCatalogs[moduleId] = loaded;
                return loaded;
            }
        }

        private static bool TryExtractThemeIdFromFileName(string path, out string themeId)
        {
            themeId = "";
            var fileName = Path.GetFileName(path);
            if (string.IsNullOrWhiteSpace(fileName) ||
                !fileName.EndsWith(ThemeFileSuffix, StringComparison.OrdinalIgnoreCase))
                return false;

            var stem = fileName[..^ThemeFileSuffix.Length].Trim();
            if (stem.Length == 0)
                return false;

            themeId = stem.ToLowerInvariant();
            return true;
        }

        private static void MergeDocumentBranches(
            Dictionary<string, object?> tokens,
            HashSet<string> ancestorPrefixes,
            RitsuShellThemeDocument doc)
        {
            if (doc.Core.HasValue)
                RitsuShellThemeMerger.FlattenInto(tokens, ancestorPrefixes, "core", doc.Core.Value);
            if (doc.Semantic.HasValue)
                RitsuShellThemeMerger.FlattenInto(tokens, ancestorPrefixes, "semantic", doc.Semantic.Value);
            if (doc.Palette.HasValue)
                RitsuShellThemeMerger.FlattenInto(tokens, ancestorPrefixes, "palette", doc.Palette.Value);
            if (doc.Text.HasValue)
                RitsuShellThemeMerger.FlattenInto(tokens, ancestorPrefixes, "text", doc.Text.Value);
            if (doc.Surface.HasValue)
                RitsuShellThemeMerger.FlattenInto(tokens, ancestorPrefixes, "surface", doc.Surface.Value);
            if (doc.State.HasValue)
                RitsuShellThemeMerger.FlattenInto(tokens, ancestorPrefixes, "state", doc.State.Value);
            if (doc.Metrics.HasValue)
                RitsuShellThemeMerger.FlattenInto(tokens, ancestorPrefixes, "metrics", doc.Metrics.Value);
            if (doc.FontSize.HasValue)
                RitsuShellThemeMerger.FlattenInto(tokens, ancestorPrefixes, "fontSize", doc.FontSize.Value);
            if (doc.FontFamily.HasValue)
                RitsuShellThemeMerger.FlattenInto(tokens, ancestorPrefixes, "fontFamily", doc.FontFamily.Value);
            if (doc.Components.HasValue)
                RitsuShellThemeMerger.FlattenInto(tokens, ancestorPrefixes, "components", doc.Components.Value);
        }

        private static void MergeScopeIfPresent(
            Dictionary<string, object?> tokens,
            HashSet<string> ancestorPrefixes,
            RitsuShellThemeDocument doc,
            string scopeId)
        {
            if (doc.Scopes == null || !doc.Scopes.TryGetValue(scopeId, out var scope))
                return;
            MergeScopeBlock(tokens, ancestorPrefixes, scope, null);
        }

        private static void MergeScopeBlock(
            Dictionary<string, object?> tokens,
            HashSet<string> ancestorPrefixes,
            JsonElement scope,
            Dictionary<string, JsonElement>? extensions)
        {
            if (scope.ValueKind != JsonValueKind.Object)
                return;

            foreach (var prop in scope.EnumerateObject())
                switch (prop.Name)
                {
                    case "core":
                    case "semantic":
                    case "palette":
                    case "text":
                    case "surface":
                    case "state":
                    case "metrics":
                    case "fontSize":
                    case "fontFamily":
                    case "components":
                        RitsuShellThemeMerger.FlattenInto(tokens, ancestorPrefixes, prop.Name, prop.Value);
                        break;
                    case "extensions":
                        if (extensions != null && prop.Value.ValueKind == JsonValueKind.Object)
                            foreach (var ext in prop.Value.EnumerateObject())
                                extensions[ext.Name] = ext.Value.Clone();
                        break;
                }
        }

        private static bool TryResolveInheritanceChain(
            IReadOnlyDictionary<string, RitsuShellThemeDocument> globalCatalog,
            IReadOnlyDictionary<string, RitsuShellThemeDocument>? moduleCatalog,
            RitsuShellThemeDocument leaf,
            bool leafIsModule,
            out List<InheritanceNode> chain)
        {
            chain = [];
            var visiting = new HashSet<(bool IsModule, string Id)>();
            var stack = new Stack<InheritanceNode>();
            var cur = leaf;
            var curIsModule = leafIsModule;
            while (true)
            {
                var id = cur.Id.Trim().ToLowerInvariant();
                if (!visiting.Add((curIsModule, id)))
                    return false;

                stack.Push(new(cur, curIsModule));
                if (string.IsNullOrWhiteSpace(cur.Inherits))
                    break;

                if (!TryResolveParentDocument(
                        cur.Inherits.Trim().ToLowerInvariant(),
                        globalCatalog,
                        moduleCatalog,
                        out var parent,
                        out var parentIsModule))
                    return false;

                cur = parent!;
                curIsModule = parentIsModule;
            }

            while (stack.Count > 0)
                chain.Add(stack.Pop());

            return true;
        }

        private static bool TryResolveParentDocument(
            string inheritsRef,
            IReadOnlyDictionary<string, RitsuShellThemeDocument> globalCatalog,
            IReadOnlyDictionary<string, RitsuShellThemeDocument>? moduleCatalog,
            out RitsuShellThemeDocument? parent,
            out bool parentIsModule)
        {
            parent = null;
            parentIsModule = false;

            if (inheritsRef.StartsWith(GlobalInheritPrefix, StringComparison.Ordinal))
            {
                var globalId = inheritsRef[GlobalInheritPrefix.Length..].Trim();
                return globalId.Length > 0 && globalCatalog.TryGetValue(globalId, out parent);
            }

            if (inheritsRef.StartsWith(ModuleInheritPrefix, StringComparison.Ordinal))
            {
                if (moduleCatalog == null)
                    return false;

                var moduleId = inheritsRef[ModuleInheritPrefix.Length..].Trim();
                if (moduleId.Length == 0 || !moduleCatalog.TryGetValue(moduleId, out parent))
                    return false;

                parentIsModule = true;
                return true;
            }

            if (moduleCatalog != null && moduleCatalog.TryGetValue(inheritsRef, out parent))
            {
                parentIsModule = true;
                return true;
            }

            return globalCatalog.TryGetValue(inheritsRef, out parent);
        }

        private static string ValidateRegistrableThemeId(string? rawId)
        {
            if (string.IsNullOrWhiteSpace(rawId))
                throw new ArgumentException("Theme document must define a non-empty 'id'.", nameof(rawId));

            var normalized = rawId.Trim().ToLowerInvariant();
            if (string.Equals(normalized, RitsuShellThemeScope.FollowShellThemeId, StringComparison.Ordinal))
                throw new ArgumentException(
                    $"Theme identifier '{normalized}' is reserved for following the global shell theme.",
                    nameof(rawId));

            return normalized;
        }

        private static void UnregisterGlobalTheme(string normalizedId, long generation)
        {
            var removed = false;
            lock (Gate)
            {
                if (RegisteredGlobalThemes.TryGetValue(normalizedId, out var current) &&
                    current.Generation == generation)
                {
                    RegisteredGlobalThemes.Remove(normalizedId);
                    _snapshot = null;
                    removed = true;
                }
            }

            if (removed)
                NotifyCatalogChanged();
        }

        private static void UnregisterModuleTheme(string normalizedModuleId, string normalizedId, long generation)
        {
            var removed = false;
            lock (Gate)
            {
                if (RegisteredModuleThemes.TryGetValue(normalizedModuleId, out var byId) &&
                    byId.TryGetValue(normalizedId, out var current) &&
                    current.Generation == generation)
                {
                    byId.Remove(normalizedId);
                    if (byId.Count == 0)
                        RegisteredModuleThemes.Remove(normalizedModuleId);
                    ModuleCatalogs.Remove(normalizedModuleId);
                    removed = true;
                }
            }

            if (removed)
                NotifyCatalogChanged();
        }

        private static (ThemeScopePreference Scope, string BareId) ParseQualifiedThemeReference(string? themeId)
        {
            if (string.IsNullOrWhiteSpace(themeId))
                return (ThemeScopePreference.Auto, "");

            var normalized = themeId.Trim().ToLowerInvariant();
            if (normalized.StartsWith("global:", StringComparison.Ordinal))
                return (ThemeScopePreference.GlobalOnly, normalized["global:".Length..].Trim());
            if (normalized.StartsWith("module:", StringComparison.Ordinal))
                return (ThemeScopePreference.ModuleOnly, normalized["module:".Length..].Trim());

            return (ThemeScopePreference.Auto, normalized);
        }

        private static void NotifyCatalogChanged(bool isDiskReload = false)
        {
            var internalHandlers = InternalCatalogChanged?.GetInvocationList();
            if (internalHandlers != null)
                foreach (var handler in internalHandlers)
                    try
                    {
                        ((Action<bool>)handler).Invoke(isDiskReload);
                    }
                    catch (Exception ex)
                    {
                        RitsuLibFramework.Logger.Warn($"[ShellTheme] InternalCatalogChanged callback failed: {ex}");
                    }

            var handlers = CatalogChanged?.GetInvocationList();
            if (handlers == null)
                return;

            foreach (var handler in handlers)
                try
                {
                    ((Action)handler).Invoke();
                }
                catch (Exception ex)
                {
                    RitsuLibFramework.Logger.Warn($"[ShellTheme] CatalogChanged callback failed: {ex}");
                }
        }

        private enum ThemeScopePreference
        {
            Auto,
            GlobalOnly,
            ModuleOnly,
        }

        private static CatalogSnapshot GetLoadedCatalogSnapshot()
        {
            while (true)
            {
                EnsureLoaded();
                lock (Gate)
                {
                    if (_snapshot != null)
                        return _snapshot;
                }
            }
        }

        private static EmbeddedThemeEntry[] LoadEmbeddedThemes()
        {
            var list = new List<EmbeddedThemeEntry>();
            var manifestNames = RitsuAssetStore.EnumerateFiles("themes", ThemeFileSuffix).ToArray();
            Array.Sort(manifestNames, StringComparer.Ordinal);

            foreach (var manifestName in manifestNames)
                try
                {
                    var bytes = RitsuAssetStore.ReadBytes(manifestName);
                    var doc = RitsuShellThemeDocument.Deserialize(bytes);
                    if (doc == null || string.IsNullOrWhiteSpace(doc.Id))
                        continue;

                    var id = doc.Id.Trim().ToLowerInvariant();
                    list.Add(new(id, doc, bytes, NormalizeThemeVersion(doc)));
                }
                catch (Exception ex)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[ShellTheme] Could not load bundled theme resource '{manifestName}': {ex}");
                }

            return [.. list];
        }

        private static bool TryGetEmbeddedEntry(string normalizedThemeId, out EmbeddedThemeEntry entry)
        {
            foreach (var item in EmbeddedThemes.Value)
                if (string.Equals(item.Id, normalizedThemeId, StringComparison.Ordinal))
                {
                    entry = item;
                    return true;
                }

            entry = default;
            return false;
        }

        private static int NormalizeThemeVersion(RitsuShellThemeDocument? doc)
        {
            if (doc?.ThemeVersion is > 0 and var explicitVersion)
                return explicitVersion;
            return doc?.ThemeFormatVersion is > 0 and var formatVersion ? formatVersion : 0;
        }

        private static bool ShouldOverwriteDiskTheme(string path, int embeddedVersion)
        {
            if (embeddedVersion <= 0)
                return false;
            try
            {
                using var fs = File.OpenRead(path);
                var diskDoc = RitsuShellThemeDocument.Deserialize(fs);
                if (diskDoc == null)
                    return false;

                var diskVersion = NormalizeThemeVersion(diskDoc);
                return embeddedVersion > diskVersion;
            }
            catch (Exception ex)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[ShellTheme] Could not read disk theme version from '{path}'; keeping disk copy intact: {ex}");
                return false;
            }
        }

        private static void TryBackupThemeFile(string path)
        {
            try
            {
                if (!File.Exists(path))
                    return;

                var backupPath = BuildTimestampedBackupPath(path);
                File.Copy(path, backupPath, false);
            }
            catch (Exception ex)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[ShellTheme] Could not back up disk theme '{path}' before replacement: {ex}");
            }
        }

        private static string BuildTimestampedBackupPath(string originalPath)
        {
            var attempt = 0;
            while (attempt <= 100)
            {
                var candidate = attempt == 0
                    ? $"{originalPath}.backup.{DateTime.UtcNow:yyyyMMddHHmmssfff}"
                    : $"{originalPath}.backup.{DateTime.UtcNow:yyyyMMddHHmmssfff}.{attempt}";
                if (!File.Exists(candidate))
                    return candidate;

                attempt++;
            }

            return $"{originalPath}.backup.{DateTime.UtcNow:yyyyMMddHHmmssfff}.fallback";
        }

        private sealed record CatalogSnapshot(
            Dictionary<string, RitsuShellThemeDocument> ById,
            Dictionary<string, RitsuShellThemeDescriptor> DescriptorsById,
            HashSet<string> FailedDiskThemeIds,
            bool DiskEnumerationFailed);

        private sealed record ModuleCatalogSnapshot(
            Dictionary<string, RitsuShellThemeDocument> ById,
            Dictionary<string, RitsuShellThemeDescriptor> DescriptorsById,
            HashSet<string> FailedDiskThemeIds,
            bool DiskEnumerationFailed);

        private readonly record struct EmbeddedThemeEntry(
            string Id,
            RitsuShellThemeDocument Document,
            byte[] Bytes,
            int Version);

        private readonly record struct InheritanceNode(RitsuShellThemeDocument Document, bool IsModule);

        private sealed record RegisteredThemeEntry(
            string ThemeId,
            string OwnerModId,
            string? ModuleId,
            RitsuShellThemeDocument Document,
            long Generation);

        private sealed class ThemeRegistrationLease(Action unregister) : IDisposable
        {
            private int _disposed;

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _disposed, 1) == 0)
                    unregister();
            }
        }
    }
}

using System.Text.Json;

namespace STS2RitsuLib.Ui.Shell.Theme
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Loads bundled and on-disk <c>.theme.json</c> documents into a catalog, then resolves inheritance,
    ///         scope overlays, and token references when building a snapshot.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         将内置及磁盘上的 <c>.theme.json</c> 文档加载到主题目录，并在构建快照时解析继承关系、
    ///         作用域覆盖及令牌引用。
    ///     </para>
    /// </summary>
    public static class RitsuShellThemeCatalog
    {
        private const string DefaultThemeId = "default";
        private const string ThemeFileSuffix = ".theme.json";

        private static readonly Lock Gate = new();

        private static readonly Lazy<EmbeddedThemeEntry[]> EmbeddedThemes = new(LoadEmbeddedThemes);

        private static CatalogSnapshot? _snapshot;
        private static bool _initialBundledExtractionDone;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets a new ordinally sorted list of the normalized theme identifiers in the current catalog.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取当前目录中规范化主题标识符的新列表，并按序数顺序排列。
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
        ///     <para xml:lang="en">Invalidates the in-memory catalog so the next access reloads all themes.</para>
        ///     <para xml:lang="zh-CN">使内存中的主题目录失效，以便下次访问时重新加载全部主题。</para>
        /// </summary>
        public static void InvalidateCache()
        {
            lock (Gate)
            {
                _snapshot = null;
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
        ///         Loads bundled themes and theme files from disk. On initial load, missing bundled files are
        ///         extracted beside user-authored themes, and newer bundled revisions replace verified older
        ///         disk copies after a best-effort backup.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         加载内置主题及磁盘主题文件。首次加载时会将缺失的内置主题提取到用户主题所在目录；若确认磁盘副本
        ///         修订较旧，则会在尽力备份后使用较新的内置修订替换。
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

        internal static void ReloadDiskCatalog()
        {
            lock (Gate)
            {
                _snapshot = LoadCatalogLocked(extractMissingOrUpgradeBundled: false);
                _initialBundledExtractionDone = true;
            }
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

            if (!TryResolveInheritanceChain(catalog.ById, leaf, out var chain))
                return false;

            if (rejectFailedDiskOverrides &&
                chain.Any(doc => catalog.FailedDiskThemeIds.Contains(doc.Id.Trim().ToLowerInvariant())))
                return false;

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

            foreach (var doc in chain)
            {
                MergeDocumentBranches(tokens, ancestorPrefixes, doc);

                if (doc.Extensions != null)
                    foreach (var pair in doc.Extensions)
                        extensions[pair.Key] = pair.Value;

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
                foreach (var scopeKey in modScopeKeys)
                    MergeScopeBlock(tokens, ancestorPrefixes, doc.Scopes[scopeKey], extensions);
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
            var failedDiskIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in embedded)
                map[entry.Id] = entry.Document;

            if (!RitsuShellThemePaths.TryEnsureShellThemesDirectory(out var themesAbs))
                return new(map, failedDiskIds, true);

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

            return new(map, failedDiskIds, diskEnumerationFailed);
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
                                extensions[ext.Name] = ext.Value;
                        break;
                }
        }

        private static bool TryResolveInheritanceChain(
            IReadOnlyDictionary<string, RitsuShellThemeDocument> catalog,
            RitsuShellThemeDocument leaf,
            out List<RitsuShellThemeDocument> chain)
        {
            chain = [];
            var visiting = new HashSet<string>(StringComparer.Ordinal);
            var stack = new Stack<RitsuShellThemeDocument>();
            var cur = leaf;
            while (true)
            {
                var id = cur.Id.Trim().ToLowerInvariant();
                if (!visiting.Add(id))
                    return false;

                stack.Push(cur);
                if (string.IsNullOrWhiteSpace(cur.Inherits))
                    break;

                var p = cur.Inherits.Trim().ToLowerInvariant();
                if (!catalog.TryGetValue(p, out var parent))
                    return false;
                cur = parent;
            }

            while (stack.Count > 0)
                chain.Add(stack.Pop());

            return true;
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
            HashSet<string> FailedDiskThemeIds,
            bool DiskEnumerationFailed);

        private readonly record struct EmbeddedThemeEntry(
            string Id,
            RitsuShellThemeDocument Document,
            byte[] Bytes,
            int Version);
    }
}

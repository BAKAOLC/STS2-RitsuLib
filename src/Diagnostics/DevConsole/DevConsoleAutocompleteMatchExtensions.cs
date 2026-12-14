using MegaCrit.Sts2.Core.DevConsole;
using STS2RitsuLib.Search;

namespace STS2RitsuLib.Diagnostics.DevConsole
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides low-level helpers for developer-console autocomplete predicates and display formatting.
    ///         Prefer <see cref="DevConsoleAutocomplete" /> for registration and argument-slot resolution.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供开发者控制台自动补全谓词和显示格式的底层辅助方法。注册和解析参数位置时应优先使用
    ///         <see cref="DevConsoleAutocomplete" />。
    ///     </para>
    /// </summary>
    public static class DevConsoleAutocompleteMatchExtensions
    {
        private const int MaximumPreparedLocalizedTexts = 8192;
        private static readonly Lock PreparedTextLock = new();

        private static readonly Dictionary<string, RitsuSearchPreparedText> PreparedLocalizedTexts =
            new(StringComparer.Ordinal);

        /// <summary>
        ///     <para xml:lang="en">
        ///         Extends <paramref name="inner" /> with localized-title and enabled search-expansion matching for
        ///         model entry IDs.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在 <paramref name="inner" /> 基础上添加模型条目 ID 的本地化标题和已启用搜索扩展匹配。
        ///     </para>
        /// </summary>
        /// <param name="inner">
        ///     <para xml:lang="en">
        ///         An optional base matcher receiving <c>(candidate, partial)</c>, or <see langword="null" /> to use
        ///         case-insensitive prefix matching.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的基础匹配器（接收候选项与已输入前缀）；传入 <see langword="null" /> 时使用忽略大小写的前缀匹配。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A predicate that accepts a candidate when <paramref name="inner" /> matches or its localized model
        ///         title matches the partial input.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="inner" /> 匹配或候选项的本地化模型标题匹配已输入前缀时返回
        ///         <see langword="true" /> 的匹配谓词。
        ///     </para>
        /// </returns>
        public static Func<string, string, bool> WithLocalizedModelTitleMatch(
            Func<string, string, bool>? inner = null)
        {
            var baseMatch = inner ?? DefaultPrefixMatch;
            var titles = DevConsoleModelIdAutocompleteCatalog.GetTitlesSnapshot();
            return (candidate, partial) =>
            {
                if (baseMatch(candidate, partial))
                    return true;

                var entryId = DevConsoleAutocompleteDisplay.StripLocalizedSuffix(candidate);
                return titles.TryGetValue(entryId, out var title) && MatchesLocalizedText(title, partial);
            };
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Decorates completion candidates with localized suffix labels and recomputes
        ///         <see cref="CompletionResult.CommonPrefix" /> from undecorated IDs.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为补全候选项添加本地化后缀标签，并根据未装饰的 ID 重新计算
        ///         <see cref="CompletionResult.CommonPrefix" />。
        ///     </para>
        /// </summary>
        /// <param name="result">
        ///     <para xml:lang="en">The completion result whose candidates and common prefix are updated in place.</para>
        ///     <para xml:lang="zh-CN">将就地更新候选项与公共前缀的补全结果。</para>
        /// </param>
        public static void ApplyLocalizedDisplayLabels(
            ref CompletionResult result)
        {
            if (result.Candidates.Count == 0)
                return;

            var titles = DevConsoleModelIdAutocompleteCatalog.GetTitlesSnapshot();
            var entryIds = result.Candidates
                .Select(DevConsoleAutocompleteDisplay.StripLocalizedSuffix)
                .ToList();

            result.Candidates =
            [
                .. entryIds
                    .Select(entryId => DevConsoleAutocompleteDisplay.FormatCandidate(
                        entryId,
                        titles.GetValueOrDefault(entryId))),
            ];

            result.CommonPrefix = DevConsoleAutocompleteDisplay.ComputeCommonPrefix(entryIds, result.CommandPrefix);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Extends <paramref name="inner" /> with localized pile-title and enabled search-expansion matching.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在 <paramref name="inner" /> 基础上添加本地化牌堆标题和已启用搜索扩展匹配。
        ///     </para>
        /// </summary>
        /// <param name="inner">
        ///     <para xml:lang="en">
        ///         An optional base matcher receiving <c>(candidate, partial)</c>, or <see langword="null" /> to use
        ///         case-insensitive prefix matching.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的基础匹配器（接收候选项与已输入前缀）；传入 <see langword="null" /> 时使用忽略大小写的前缀匹配。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A predicate that accepts a candidate when <paramref name="inner" /> matches or its localized pile
        ///         title matches the partial input.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="inner" /> 匹配或候选项的本地化牌堆标题匹配已输入前缀时返回
        ///         <see langword="true" /> 的匹配谓词。
        ///     </para>
        /// </returns>
        public static Func<string, string, bool> WithLocalizedPileTitleMatch(
            Func<string, string, bool>? inner = null)
        {
            var baseMatch = inner ?? DefaultPrefixMatch;
            var titles = DevConsolePileNameAutocompleteCatalog.GetTitlesSnapshot();
            return (candidate, partial) =>
            {
                if (baseMatch(candidate, partial))
                    return true;

                var token = DevConsoleAutocompleteDisplay.StripLocalizedSuffix(candidate);
                return titles.TryGetValue(token, out var title) && MatchesLocalizedText(title, partial);
            };
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Extends <paramref name="inner" /> with localized secondary-resource title matching, enabled
        ///         search-expansion matching, and unambiguous local-ID matching.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在 <paramref name="inner" /> 基础上添加次级资源的本地化标题、已启用搜索扩展和无歧义本地 ID 匹配。
        ///     </para>
        /// </summary>
        /// <param name="inner">
        ///     <para xml:lang="en">
        ///         An optional base matcher receiving <c>(candidate, partial)</c>, or <see langword="null" /> to use
        ///         case-insensitive prefix matching.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的基础匹配器（接收候选项与已输入前缀）；传入 <see langword="null" /> 时使用忽略大小写的前缀匹配。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A predicate that accepts a candidate when <paramref name="inner" /> matches or the candidate matches a
        ///         registered secondary resource's localized title or unambiguous local ID.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="inner" /> 匹配或候选项匹配已注册次级资源的本地化标题或无歧义本地 ID 时返回
        ///         <see langword="true" /> 的匹配谓词。
        ///     </para>
        /// </returns>
        public static Func<string, string, bool> WithSecondaryResourceLocalizedTitleMatch(
            Func<string, string, bool>? inner = null)
        {
            var baseMatch = inner ?? DefaultPrefixMatch;
            return (candidate, partial) =>
            {
                if (baseMatch(candidate, partial))
                    return true;

                var resourceId = DevConsoleAutocompleteDisplay.StripLocalizedSuffix(candidate);
                return DevConsoleSecondaryResourceAutocompleteCatalog.MatchesResourceIdOrTitle(resourceId, partial);
            };
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Extends <paramref name="inner" /> with localized ancient-event option and enabled search-expansion
        ///         matching for a resolved ancient-event ID.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在 <paramref name="inner" /> 基础上，为已解析的先古之民事件 ID 添加本地化选项和已启用搜索扩展匹配。
        ///     </para>
        /// </summary>
        /// <param name="inner">
        ///     <para xml:lang="en">
        ///         An optional base matcher receiving <c>(candidate, partial)</c>, or <see langword="null" /> to use
        ///         case-insensitive prefix matching.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的基础匹配器（接收候选项与已输入前缀）；传入 <see langword="null" /> 时使用忽略大小写的前缀匹配。
        ///     </para>
        /// </param>
        /// <param name="ancientEntryId">
        ///     <para xml:lang="en">
        ///         The entry ID of the ancient event whose choices are being completed; when <see langword="null" /> or
        ///         whitespace, localized choice matching is skipped.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         正在补全选项的先古之民事件条目 ID；为 <see langword="null" /> 或空白时跳过本地化选项匹配。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A predicate that accepts a candidate when <paramref name="inner" /> matches or the choice's localized
        ///         option or relic title matches the partial input.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="inner" /> 匹配或该选项的本地化选项或遗物标题匹配已输入前缀时返回
        ///         <see langword="true" /> 的匹配谓词。
        ///     </para>
        /// </returns>
        public static Func<string, string, bool> WithAncientChoiceLocalizedMatch(
            Func<string, string, bool>? inner,
            string? ancientEntryId)
        {
            var baseMatch = inner ?? DefaultPrefixMatch;
            return (candidate, partial) =>
            {
                if (baseMatch(candidate, partial))
                    return true;

                if (string.IsNullOrWhiteSpace(ancientEntryId))
                    return false;

                var token = DevConsoleAutocompleteDisplay.StripLocalizedSuffix(candidate);
                return DevConsoleAncientChoiceAutocompleteCatalog.MatchesLocalizedTitle(
                    ancientEntryId,
                    token,
                    partial);
            };
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Decorates <c>ancient</c> choice candidates with localized option or relic titles.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <c>ancient</c> 的选项候选项添加本地化选项或遗物标题。
        ///     </para>
        /// </summary>
        /// <param name="result">
        ///     <para xml:lang="en">The completion result whose candidates and common prefix are updated in place.</para>
        ///     <para xml:lang="zh-CN">将就地更新候选项与公共前缀的补全结果。</para>
        /// </param>
        /// <param name="ancientEntryId">
        ///     <para xml:lang="en">The entry ID of the ancient event owning the choices.</para>
        ///     <para xml:lang="zh-CN">这些选项所属先古之民事件的条目 ID。</para>
        /// </param>
        public static void ApplyAncientChoiceDisplayLabels(
            ref CompletionResult result,
            string ancientEntryId)
        {
            if (result.Candidates.Count == 0)
                return;

            var tokens = result.Candidates
                .Select(DevConsoleAutocompleteDisplay.StripLocalizedSuffix)
                .ToList();

            result.Candidates =
            [
                .. tokens
                    .Select(token => DevConsoleAutocompleteDisplay.FormatAncientChoiceCandidate(ancientEntryId, token)),
            ];

            result.CommonPrefix = DevConsoleAutocompleteDisplay.ComputeCommonPrefix(tokens, result.CommandPrefix);
        }

        /// <summary>
        ///     <para xml:lang="en">Decorates pile-argument candidates with localized suffix labels.</para>
        ///     <para xml:lang="zh-CN">为牌堆参数候选项添加本地化后缀标签。</para>
        /// </summary>
        /// <param name="result">
        ///     <para xml:lang="en">The completion result whose candidates and common prefix are updated in place.</para>
        ///     <para xml:lang="zh-CN">将就地更新候选项与公共前缀的补全结果。</para>
        /// </param>
        public static void ApplyPileDisplayLabels(ref CompletionResult result)
        {
            if (result.Candidates.Count == 0)
                return;

            var titles = DevConsolePileNameAutocompleteCatalog.GetTitlesSnapshot();
            var tokens = result.Candidates
                .Select(DevConsoleAutocompleteDisplay.StripLocalizedSuffix)
                .ToList();

            result.Candidates =
            [
                .. tokens
                    .Select(token => DevConsoleAutocompleteDisplay.FormatCandidate(
                        token,
                        titles.GetValueOrDefault(token))),
            ];

            result.CommonPrefix = DevConsoleAutocompleteDisplay.ComputeCommonPrefix(tokens, result.CommandPrefix);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Decorates secondary-resource ID candidates with localized suffix labels.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为次级资源 ID 候选项添加本地化后缀标签。
        ///     </para>
        /// </summary>
        /// <param name="result">
        ///     <para xml:lang="en">The completion result whose candidates and common prefix are updated in place.</para>
        ///     <para xml:lang="zh-CN">将就地更新候选项与公共前缀的补全结果。</para>
        /// </param>
        public static void ApplySecondaryResourceDisplayLabels(ref CompletionResult result)
        {
            if (result.Candidates.Count == 0)
                return;

            var resourceIds = result.Candidates
                .Select(DevConsoleAutocompleteDisplay.StripLocalizedSuffix)
                .ToList();

            result.Candidates =
            [
                .. resourceIds
                    .Select(resourceId => DevConsoleAutocompleteDisplay.FormatCandidate(
                        resourceId,
                        DevConsoleSecondaryResourceAutocompleteCatalog.TryGetLocalizedTitle(resourceId))),
            ];

            result.CommonPrefix = DevConsoleAutocompleteDisplay.ComputeCommonPrefix(resourceIds, result.CommandPrefix);
        }

        private static bool DefaultPrefixMatch(string candidate, string partial)
        {
            return candidate.StartsWith(partial, StringComparison.OrdinalIgnoreCase);
        }

        internal static bool MatchesLocalizedText(string? text, string partial)
        {
            if (string.IsNullOrWhiteSpace(text))
                return false;

            var term = partial.Trim();
            if (term.Length == 0)
                return true;

            RitsuSearchPreparedText prepared;
            lock (PreparedTextLock)
            {
                if (!PreparedLocalizedTexts.TryGetValue(text, out prepared!))
                {
                    if (PreparedLocalizedTexts.Count >= MaximumPreparedLocalizedTexts)
                        PreparedLocalizedTexts.Clear();
                    prepared = new(text);
                    PreparedLocalizedTexts.Add(text, prepared);
                }
            }

            return RitsuSearchMatcher.Contains(text, term, prepared);
        }
    }
}

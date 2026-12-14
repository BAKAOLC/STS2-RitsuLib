using MegaCrit.Sts2.Core.DevConsole;

namespace STS2RitsuLib.Diagnostics.DevConsole
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Applies registered developer-console autocomplete enhancements to match predicates and results.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         将已注册的开发者控制台自动补全增强应用于匹配谓词和结果。
    ///     </para>
    /// </summary>
    public static class DevConsoleAutocompleteEnhancer
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Builds a match-predicate chain for <paramref name="enhancements" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <paramref name="enhancements" /> 构建匹配谓词链。
        ///     </para>
        /// </summary>
        /// <param name="enhancements">
        ///     <para xml:lang="en">The enhancement flags that determine which matchers are layered into the chain.</para>
        ///     <para xml:lang="zh-CN">用于决定要叠加哪些匹配器的增强标志。</para>
        /// </param>
        /// <param name="inner">
        ///     <para xml:lang="en">
        ///         An optional base matcher receiving <c>(candidate, partial)</c>, or <see langword="null" /> to fall
        ///         back to the default prefix or owned-ID matcher.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的基础匹配器（接收候选项与已输入前缀）；传入 <see langword="null" /> 时回退到默认前缀或所属 ID
        ///         匹配器。
        ///     </para>
        /// </param>
        /// <param name="completedArgs">
        ///     <para xml:lang="en">
        ///         Optional preceding arguments required by context-dependent matchers such as
        ///         <see cref="DevConsoleAutocompleteEnhancements.AncientChoiceLocalizedTitleMatch" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         依赖上下文的匹配器（例如
        ///         <see cref="DevConsoleAutocompleteEnhancements.AncientChoiceLocalizedTitleMatch" />）所需的可选前置参数。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The composed match predicate, or <paramref name="inner" /> unchanged when
        ///         <paramref name="enhancements" /> has no match-side flags enabled.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         组合后的匹配谓词；当 <paramref name="enhancements" /> 未启用任何匹配侧标志时原样返回
        ///         <paramref name="inner" />。
        ///     </para>
        /// </returns>
        public static Func<string, string, bool>? BuildMatchPredicate(
            DevConsoleAutocompleteEnhancements enhancements,
            Func<string, string, bool>? inner = null,
            IReadOnlyList<string>? completedArgs = null)
        {
            if (enhancements == DevConsoleAutocompleteEnhancements.None)
                return inner;

            var predicate = inner;

            if (enhancements.HasFlag(DevConsoleAutocompleteEnhancements.RitsuLibOwnedIdShorthandMatch) &&
                predicate == null)
                predicate = DevConsoleAutocompleteOwnedIdMatch.Match;

            if (enhancements.HasFlag(DevConsoleAutocompleteEnhancements.LocalizedTitleMatch))
                predicate = DevConsoleAutocompleteMatchExtensions.WithLocalizedModelTitleMatch(predicate);

            if (enhancements.HasFlag(DevConsoleAutocompleteEnhancements.PileNameLocalizedTitleMatch))
                predicate = DevConsoleAutocompleteMatchExtensions.WithLocalizedPileTitleMatch(predicate);

            if (enhancements.HasFlag(DevConsoleAutocompleteEnhancements.SecondaryResourceLocalizedTitleMatch))
                predicate = DevConsoleAutocompleteMatchExtensions.WithSecondaryResourceLocalizedTitleMatch(predicate);

            if (!enhancements.HasFlag(DevConsoleAutocompleteEnhancements.AncientChoiceLocalizedTitleMatch))
                return predicate;
            var ancientEntryId = completedArgs is { Count: > 0 } ? completedArgs[0] : null;
            predicate = DevConsoleAutocompleteMatchExtensions.WithAncientChoiceLocalizedMatch(
                predicate,
                ancientEntryId);

            return predicate;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Applies result-side enhancements such as injected candidates, localized labels, and duplicate removal.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         应用附加候选项、本地化标签、移除重复项等结果侧增强。
        ///     </para>
        /// </summary>
        /// <param name="result">
        ///     <para xml:lang="en">The completion result modified in place.</para>
        ///     <para xml:lang="zh-CN">将就地修改的补全结果。</para>
        /// </param>
        /// <param name="enhancements">
        ///     <para xml:lang="en">The enhancement flags to apply to <paramref name="result" />.</para>
        ///     <para xml:lang="zh-CN">要应用到 <paramref name="result" /> 的增强标志。</para>
        /// </param>
        /// <param name="completedArgs">
        ///     <para xml:lang="en">
        ///         Optional preceding arguments required by context-dependent label formatters such as
        ///         <see cref="DevConsoleAutocompleteEnhancements.AncientChoiceDisplayLabels" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         依赖上下文的标签格式化器（例如
        ///         <see cref="DevConsoleAutocompleteEnhancements.AncientChoiceDisplayLabels" />）所需的可选前置参数。
        ///     </para>
        /// </param>
        public static void ApplyToResult(
            ref CompletionResult result,
            DevConsoleAutocompleteEnhancements enhancements,
            IReadOnlyList<string>? completedArgs = null)
        {
            if (enhancements == DevConsoleAutocompleteEnhancements.None)
                return;

            if (enhancements.HasFlag(DevConsoleAutocompleteEnhancements.IncludeModPileCandidates))
                DevConsolePileNameAutocompleteCatalog.AppendModPileCandidates(result.Candidates);

            if (enhancements.HasFlag(DevConsoleAutocompleteEnhancements.IncludeSecondaryResourceCandidates))
                DevConsoleSecondaryResourceAutocompleteCatalog.AppendResourceIdCandidates(result.Candidates);

            if (result.Candidates.Count == 0)
                return;

            if (enhancements.HasFlag(DevConsoleAutocompleteEnhancements.LocalizedDisplayLabels))
                DevConsoleAutocompleteMatchExtensions.ApplyLocalizedDisplayLabels(ref result);

            if (enhancements.HasFlag(DevConsoleAutocompleteEnhancements.AncientChoiceDisplayLabels) &&
                completedArgs is { Count: > 0 })
                DevConsoleAutocompleteMatchExtensions.ApplyAncientChoiceDisplayLabels(ref result, completedArgs[0]);

            if (enhancements.HasFlag(DevConsoleAutocompleteEnhancements.PileNameDisplayLabels))
                DevConsoleAutocompleteMatchExtensions.ApplyPileDisplayLabels(ref result);

            if (enhancements.HasFlag(DevConsoleAutocompleteEnhancements.SecondaryResourceDisplayLabels))
                DevConsoleAutocompleteMatchExtensions.ApplySecondaryResourceDisplayLabels(ref result);

            if (enhancements.HasFlag(DevConsoleAutocompleteEnhancements.DeduplicateCandidates))
                result.Candidates =
                [
                    .. result.Candidates
                        .Distinct(StringComparer.OrdinalIgnoreCase),
                ];
        }
    }
}

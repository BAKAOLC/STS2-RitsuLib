using STS2RitsuLib.Combat.SecondaryResources;

namespace STS2RitsuLib.Diagnostics.DevConsole
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides autocomplete candidates and localized labels for registered secondary-resource IDs.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为已注册的次级资源 ID 提供自动补全候选项和本地化标签。
    ///     </para>
    /// </summary>
    public static class DevConsoleSecondaryResourceAutocompleteCatalog
    {
        /// <summary>
        ///     <para xml:lang="en">Returns registered secondary-resource IDs in deterministic order.</para>
        ///     <para xml:lang="zh-CN">按确定顺序返回已注册的次级资源 ID。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">
        ///         An array of registered secondary-resource IDs sorted case-insensitively in ordinal order.
        ///     </para>
        ///     <para xml:lang="zh-CN">按忽略大小写的序号顺序排列的已注册次级资源 ID 数组。</para>
        /// </returns>
        public static string[] GetResourceIds()
        {
            return
            [
                .. ModSecondaryResourceRegistry.GetDefinitionsSnapshot()
                    .Select(static definition => definition.Id)
                    .Order(StringComparer.OrdinalIgnoreCase),
            ];
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Appends registered secondary-resource IDs to <paramref name="candidates" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将已注册的次级资源 ID 追加到 <paramref name="candidates" />。
        ///     </para>
        /// </summary>
        /// <param name="candidates">
        ///     <para xml:lang="en">The target collection to receive registered secondary-resource IDs.</para>
        ///     <para xml:lang="zh-CN">用于接收已注册次级资源 ID 的目标集合。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="candidates" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="candidates" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public static void AppendResourceIdCandidates(ICollection<string> candidates)
        {
            ArgumentNullException.ThrowIfNull(candidates);

            foreach (var resourceId in GetResourceIds())
                candidates.Add(resourceId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Resolves a full resource ID or an unambiguous resource-local ID.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         解析完整的次级资源 ID 或无歧义的资源本地 ID。
        ///     </para>
        /// </summary>
        /// <param name="input">
        ///     <para xml:lang="en">The raw or suffix-decorated resource ID or local ID token to resolve.</para>
        ///     <para xml:lang="zh-CN">要解析的原始或带后缀标签的资源 ID 或本地 ID 令牌。</para>
        /// </param>
        /// <param name="definition">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the resolved
        ///         <see cref="SecondaryResourceDefinition" />; otherwise, <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当方法返回 <see langword="true" /> 时接收解析得到的 <see cref="SecondaryResourceDefinition" />；否则为
        ///         <see langword="null" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="input" /> matches a unique registered secondary resource;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="input" /> 唯一匹配到一个已注册次级资源时返回 <see langword="true" />；否则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TryResolveResource(
            string input,
            out SecondaryResourceDefinition definition)
        {
            definition = null!;
            var token = DevConsoleAutocompleteDisplay.StripLocalizedSuffix(input).Trim();
            if (string.IsNullOrWhiteSpace(token))
                return false;

            if (ModSecondaryResourceRegistry.TryGet(token, out definition))
                return true;

            var localMatches = ModSecondaryResourceRegistry.GetDefinitionsSnapshot()
                .Where(candidate => string.Equals(candidate.LocalId, token, StringComparison.OrdinalIgnoreCase))
                .Take(2)
                .ToArray();
            if (localMatches.Length != 1)
                return false;

            definition = localMatches[0];
            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the localized title for a registered resource ID, or <see langword="null" /> when
        ///         unavailable.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回已注册次级资源 ID 的本地化标题；无法取得时返回 <see langword="null" />。
        ///     </para>
        /// </summary>
        /// <param name="resourceId">
        ///     <para xml:lang="en">The full resource ID or unambiguous local ID to look up.</para>
        ///     <para xml:lang="zh-CN">要查询的完整资源 ID 或无歧义本地 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The trimmed localized resource title, or <see langword="null" /> if the resource cannot be resolved or
        ///         has no available title.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         去除首尾空白后的本地化资源标题；资源无法解析或无可用标题时返回 <see langword="null" />。
        ///     </para>
        /// </returns>
        public static string? TryGetLocalizedTitle(string resourceId)
        {
            return TryResolveResource(resourceId, out var definition)
                ? TryGetLocalizedTitle(definition)
                : null;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the localized title for a registered resource, or <see langword="null" /> when unavailable.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回已注册次级资源的本地化标题；无法取得时返回 <see langword="null" />。
        ///     </para>
        /// </summary>
        /// <param name="definition">
        ///     <para xml:lang="en">The secondary-resource definition whose localized title is retrieved.</para>
        ///     <para xml:lang="zh-CN">要获取其本地化标题的次级资源定义。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The trimmed localized resource title, or <see langword="null" /> when localization is unavailable.
        ///     </para>
        ///     <para xml:lang="zh-CN">去除首尾空白后的本地化资源标题；本地化不可用时返回 <see langword="null" />。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="definition" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="definition" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public static string? TryGetLocalizedTitle(SecondaryResourceDefinition definition)
        {
            ArgumentNullException.ThrowIfNull(definition);

            try
            {
                return SecondaryResourceText.GetTitle(definition)?.GetFormattedText()?.Trim();
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns whether <paramref name="partial" /> matches a resource ID, an unambiguous local ID, or a
        ///         localized title or one of its enabled search expansions.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="partial" /> 是否匹配次级资源 ID、无歧义本地 ID、本地化标题或已启用搜索扩展。
        ///     </para>
        /// </summary>
        /// <param name="resourceId">
        ///     <para xml:lang="en">The candidate resource ID to test.</para>
        ///     <para xml:lang="zh-CN">要测试的候选资源 ID。</para>
        /// </param>
        /// <param name="partial">
        ///     <para xml:lang="en">The partial input entered by the user; blank input matches any resolved resource.</para>
        ///     <para xml:lang="zh-CN">用户输入的部分输入；空白输入匹配任意可解析的次级资源。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="resourceId" /> resolves and matches
        ///         <paramref name="partial" />; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="resourceId" /> 可解析且与 <paramref name="partial" /> 匹配时返回
        ///         <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool MatchesResourceIdOrTitle(string resourceId, string partial)
        {
            if (!TryResolveResource(resourceId, out var definition))
                return false;

            var normalizedPartial = DevConsoleAutocompleteDisplay.StripLocalizedSuffix(partial).Trim();
            if (string.IsNullOrWhiteSpace(normalizedPartial))
                return true;

            var title = TryGetLocalizedTitle(definition);
            return definition.Id.StartsWith(normalizedPartial, StringComparison.OrdinalIgnoreCase) ||
                   definition.LocalId.StartsWith(normalizedPartial, StringComparison.OrdinalIgnoreCase) ||
                   DevConsoleAutocompleteMatchExtensions.MatchesLocalizedText(title, normalizedPartial);
        }
    }
}

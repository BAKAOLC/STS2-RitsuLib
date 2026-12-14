namespace STS2RitsuLib.Diagnostics.DevConsole
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Formats developer-console autocomplete candidates with optional localized suffix labels.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为开发者控制台的自动补全候选项附加可选的本地化后缀标签。
    ///     </para>
    /// </summary>
    public static class DevConsoleAutocompleteDisplay
    {
        internal const string SuffixOpener = " (";

        /// <summary>
        ///     <para xml:lang="en">
        ///         Appends <c> (localized-title)</c> to <paramref name="entryId" /> when its localized title is
        ///         available.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若 <paramref name="entryId" /> 有本地化标题，则为其附加 <c> (localized-title)</c>。
        ///     </para>
        /// </summary>
        /// <param name="entryId">
        ///     <para xml:lang="en">The model entry ID to format.</para>
        ///     <para xml:lang="zh-CN">要格式化的模型条目 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The decorated candidate string when a localized title is found; otherwise, <paramref name="entryId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         找到本地化标题时返回带后缀标签的候选项字符串；否则原样返回 <paramref name="entryId" />。
        ///     </para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">Thrown when <paramref name="entryId" /> is <see langword="null" /> or whitespace.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="entryId" /> 为 <see langword="null" /> 或空白时抛出。</para>
        /// </exception>
        public static string FormatCandidate(string entryId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(entryId);

            var title = DevConsoleModelIdAutocompleteCatalog.TryGetLocalizedTitle(entryId);
            return FormatWithTitle(entryId, title);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Appends <c> (localized-title)</c> to <paramref name="entryId" /> when
        ///         <paramref name="localizedTitle" /> is provided.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若提供了 <paramref name="localizedTitle" />，则为 <paramref name="entryId" /> 附加
        ///         <c> (localized-title)</c>。
        ///     </para>
        /// </summary>
        /// <param name="entryId">
        ///     <para xml:lang="en">The candidate token or entry ID to format.</para>
        ///     <para xml:lang="zh-CN">要格式化的候选项令牌或条目 ID。</para>
        /// </param>
        /// <param name="localizedTitle">
        ///     <para xml:lang="en">
        ///         The localized title to append in parentheses, or <see langword="null" />/whitespace to omit the suffix.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         要以括号附加的本地化标题；为 <see langword="null" /> 或空白时省略后缀。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The decorated candidate string when <paramref name="localizedTitle" /> is non-empty; otherwise,
        ///         <paramref name="entryId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="localizedTitle" /> 非空时返回带后缀标签的候选项字符串；否则原样返回
        ///         <paramref name="entryId" />。
        ///     </para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">Thrown when <paramref name="entryId" /> is <see langword="null" /> or whitespace.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="entryId" /> 为 <see langword="null" /> 或空白时抛出。</para>
        /// </exception>
        public static string FormatCandidate(string entryId, string? localizedTitle)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(entryId);
            return FormatWithTitle(entryId, localizedTitle);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Appends <c> (localized-title)</c> to an ancient-event option token when a display title is available.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若先古之民事件选项令牌有显示标题，则为其附加 <c> (localized-title)</c>。
        ///     </para>
        /// </summary>
        /// <param name="ancientEntryId">
        ///     <para xml:lang="en">The entry ID of the ancient event owning the choice.</para>
        ///     <para xml:lang="zh-CN">该选项所属先古之民事件的条目 ID。</para>
        /// </param>
        /// <param name="choiceToken">
        ///     <para xml:lang="en">The option token to format.</para>
        ///     <para xml:lang="zh-CN">要格式化的选项令牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The decorated choice token when a display title is found; otherwise, <paramref name="choiceToken" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         找到显示标题时返回带后缀标签的选项令牌；否则原样返回 <paramref name="choiceToken" />。
        ///     </para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="ancientEntryId" /> or <paramref name="choiceToken" /> is
        ///         <see langword="null" /> or whitespace.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="ancientEntryId" /> 或 <paramref name="choiceToken" /> 为 <see langword="null" />
        ///         或空白时抛出。
        ///     </para>
        /// </exception>
        public static string FormatAncientChoiceCandidate(string ancientEntryId, string choiceToken)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(ancientEntryId);
            ArgumentException.ThrowIfNullOrWhiteSpace(choiceToken);

            var title = DevConsoleAncientChoiceAutocompleteCatalog.TryGetDisplayTitle(ancientEntryId, choiceToken);
            return FormatWithTitle(choiceToken, title);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Appends <c> (localized-title)</c> to a pile token when its localized title is available.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若牌堆令牌有本地化标题，则为其附加 <c> (localized-title)</c>。
        ///     </para>
        /// </summary>
        /// <param name="token">
        ///     <para xml:lang="en">The pile-argument token to format.</para>
        ///     <para xml:lang="zh-CN">要格式化的牌堆参数令牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The decorated pile token when a localized title is found; otherwise, <paramref name="token" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         找到本地化标题时返回带后缀标签的牌堆令牌；否则原样返回 <paramref name="token" />。
        ///     </para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">Thrown when <paramref name="token" /> is <see langword="null" /> or whitespace.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="token" /> 为 <see langword="null" /> 或空白时抛出。</para>
        /// </exception>
        public static string FormatPileCandidate(string token)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(token);

            var title = DevConsolePileNameAutocompleteCatalog.TryGetLocalizedTitle(token);
            return FormatWithTitle(token, title);
        }

        private static string FormatWithTitle(string token, string? title)
        {
            return string.IsNullOrWhiteSpace(title)
                ? token
                : $"{token}{SuffixOpener}{SanitizeSuffix(title)})";
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Removes a trailing localized suffix from a decorated autocomplete candidate.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         移除已装饰自动补全候选项末尾的本地化后缀。
        ///     </para>
        /// </summary>
        /// <param name="candidate">
        ///     <para xml:lang="en">The raw or decorated autocomplete candidate string.</para>
        ///     <para xml:lang="zh-CN">原始或已附加后缀的自动补全候选项字符串。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The undecorated candidate token when a trailing <c> (...)</c> suffix is present; otherwise,
        ///         <paramref name="candidate" /> unchanged.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         存在末尾 <c> (...)</c> 后缀时返回移除后缀后的候选项令牌；否则原样返回 <paramref name="candidate" />。
        ///     </para>
        /// </returns>
        public static string StripLocalizedSuffix(string candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate))
                return candidate;

            var suffixStart = candidate.LastIndexOf(SuffixOpener, StringComparison.Ordinal);
            if (suffixStart < 0 || !candidate.EndsWith(')'))
                return candidate;

            return candidate[..suffixStart];
        }

        internal static string SanitizeSuffix(string title)
        {
            return title.Replace(')', '\uFF09').Trim();
        }

        internal static string ComputeCommonPrefix(IReadOnlyList<string> entryIds, string commandPrefix)
        {
            switch (entryIds.Count)
            {
                case 0:
                    return string.Empty;
                case 1:
                    return commandPrefix + entryIds[0] + " ";
            }

            var minLength = entryIds.Min(static id => id.Length);
            var first = entryIds[0];
            var sharedLength = 0;

            for (var i = 0; i < minLength; i++)
            {
                var ch = first[i];
                if (entryIds.Any(id => char.ToLowerInvariant(id[i]) != char.ToLowerInvariant(ch)))
                    break;

                sharedLength = i + 1;
            }

            return sharedLength > 0
                ? commandPrefix + first[..sharedLength]
                : string.Empty;
        }
    }
}

namespace STS2RitsuLib.Utils.HarmonyIl
{
    /// <summary>
    ///     <para xml:lang="en">Result metadata for an IL rewrite operation.</para>
    ///     <para xml:lang="zh-CN">IL 改写操作的结果元数据。</para>
    /// </summary>
    /// <param name="Operation">
    ///     <para xml:lang="en">Human-readable name of the rewrite operation.</para>
    ///     <para xml:lang="zh-CN">改写操作的可读名称。</para>
    /// </param>
    /// <param name="Matches">
    ///     <para xml:lang="en">Number of candidate target sites matched before applying edits.</para>
    ///     <para xml:lang="zh-CN">应用编辑前匹配到的候选目标站点数量。</para>
    /// </param>
    /// <param name="Applied">
    ///     <para xml:lang="en">Number of sites where an edit was actually applied.</para>
    ///     <para xml:lang="zh-CN">实际应用编辑的站点数量。</para>
    /// </param>
    /// <param name="BeforeCount">
    ///     <para xml:lang="en">Instruction count before the operation ran.</para>
    ///     <para xml:lang="zh-CN">操作执行前的指令数量。</para>
    /// </param>
    /// <param name="AfterCount">
    ///     <para xml:lang="en">Instruction count after the operation finished.</para>
    ///     <para xml:lang="zh-CN">操作完成后的指令数量。</para>
    /// </param>
    /// <param name="AlreadySatisfied">
    ///     <para xml:lang="en">
    ///         <see langword="true" /> when no rewrite was needed because equivalent IL was already present.
    ///     </para>
    ///     <para xml:lang="zh-CN">因已存在等价 IL 而无需改写时为 <see langword="true" />。</para>
    /// </param>
    /// <param name="MatchedIndexes">
    ///     <para xml:lang="en">Instruction indexes of matched candidate sites, or <see langword="null" /> when not recorded.</para>
    ///     <para xml:lang="zh-CN">匹配候选站点的指令索引；未记录时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="AppliedIndexes">
    ///     <para xml:lang="en">Instruction indexes of sites where edits were applied, or <see langword="null" /> when not recorded.</para>
    ///     <para xml:lang="zh-CN">实际应用编辑的站点指令索引；未记录时为 <see langword="null" />。</para>
    /// </param>
    public readonly record struct HarmonyIlRewriteReport(
        string Operation,
        int Matches,
        int Applied,
        int BeforeCount,
        int AfterCount,
        bool AlreadySatisfied = false,
        IReadOnlyList<int>? MatchedIndexes = null,
        IReadOnlyList<int>? AppliedIndexes = null)
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when this operation emitted a changed instruction list; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">当此操作实际改写了指令列表时为 <see langword="true" />，否则为 <see langword="false" />。</para>
        /// </summary>
        public bool Changed => Applied > 0;

        /// <summary>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when this operation either changed IL or detected that the requested IL is
        ///         already present; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">当此操作实际改写了 IL，或检测到目标 IL 已存在时为 <see langword="true" />，否则为 <see langword="false" />。</para>
        /// </summary>
        public bool Succeeded => Changed || AlreadySatisfied;

        /// <summary>
        ///     <para xml:lang="en">Throws when the operation did not change IL and did not detect equivalent existing IL.</para>
        ///     <para xml:lang="zh-CN">当操作既未改写 IL，也未检测到等价已有 IL 时抛出异常。</para>
        /// </summary>
        public void RequireSucceeded()
        {
            if (Succeeded)
                return;

            throw new InvalidOperationException(
                $"{Operation} did not match the target IL. before={BeforeCount}, after={AfterCount}, " +
                $"matchedIndexes={FormatIndexes(MatchedIndexes)}.");
        }

        /// <summary>
        ///     <para xml:lang="en">Throws when the number of applied rewrites is outside the expected range.</para>
        ///     <para xml:lang="zh-CN">当实际改写次数不在预期范围内时抛出异常。</para>
        /// </summary>
        /// <param name="min">
        ///     <para xml:lang="en">Inclusive minimum number of applied rewrites required.</para>
        ///     <para xml:lang="zh-CN">要求的包含式最小实际改写次数。</para>
        /// </param>
        /// <param name="max">
        ///     <para xml:lang="en">Inclusive maximum number of applied rewrites allowed, or <see langword="null" /> for no upper bound.</para>
        ///     <para xml:lang="zh-CN">允许的包含式最大实际改写次数；为 <see langword="null" /> 时不设上限。</para>
        /// </param>
        public void RequireApplied(int min = 1, int? max = null)
        {
            if (Applied >= min && (max == null || Applied <= max.Value))
                return;

            var maxText = max?.ToString() ?? "unbounded";
            throw new InvalidOperationException(
                $"{Operation} applied {Applied} rewrite(s), expected range [{min}, {maxText}]. " +
                $"matches={Matches}, alreadySatisfied={AlreadySatisfied}, before={BeforeCount}, after={AfterCount}, " +
                $"matchedIndexes={FormatIndexes(MatchedIndexes)}, appliedIndexes={FormatIndexes(AppliedIndexes)}.");
        }

        /// <summary>
        ///     <para xml:lang="en">Throws when the number of applied rewrites is not exactly <paramref name="count" />.</para>
        ///     <para xml:lang="zh-CN">当实际改写次数不等于 <paramref name="count" /> 时抛出异常。</para>
        /// </summary>
        /// <param name="count">
        ///     <para xml:lang="en">Exact number of applied rewrites required.</para>
        ///     <para xml:lang="zh-CN">要求的精确实际改写次数。</para>
        /// </param>
        public void RequireExactly(int count)
        {
            RequireApplied(count, count);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Requires an exact target-site and rewrite count, or accepts an equivalent rewrite that was
        ///         already present.
        ///     </para>
        ///     <para xml:lang="zh-CN">要求精确的目标点与改写次数，或接受已经存在的等价改写。</para>
        /// </summary>
        /// <param name="count">
        ///     <para xml:lang="en">Exact number of matched and applied target sites required when not already satisfied.</para>
        ///     <para xml:lang="zh-CN">未处于已满足状态时要求的精确匹配与应用目标站点数。</para>
        /// </param>
        public void RequireExactSitesOrAlreadySatisfied(int count = 1)
        {
            if (AlreadySatisfied)
                return;

            if (Matches != count)
                throw new InvalidOperationException(
                    $"{Operation} matched {Matches} target site(s), expected exactly {count}. {Describe()}");

            RequireExactly(count);
        }

        /// <summary>
        ///     <para xml:lang="en">Returns a compact diagnostic string.</para>
        ///     <para xml:lang="zh-CN">返回紧凑诊断字符串。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A formatted summary of the operation name, counts, satisfaction state, and recorded indexes.</para>
        ///     <para xml:lang="zh-CN">包含操作名称、各类计数、满足状态及已记录索引的格式化摘要字符串。</para>
        /// </returns>
        public string Describe()
        {
            return
                $"{Operation}: matches={Matches}, applied={Applied}, alreadySatisfied={AlreadySatisfied}, " +
                $"before={BeforeCount}, after={AfterCount}, matchedIndexes={FormatIndexes(MatchedIndexes)}, " +
                $"appliedIndexes={FormatIndexes(AppliedIndexes)}";
        }

        private static string FormatIndexes(IReadOnlyList<int>? indexes)
        {
            return indexes == null ? "[]" : $"[{string.Join(", ", indexes)}]";
        }
    }
}

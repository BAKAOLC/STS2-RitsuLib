namespace STS2RitsuLib.Content
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Specifies how eligible act candidates are selected when no forced candidate wins.
    ///     </para>
    ///     <para xml:lang="zh-CN">指定没有强制候选阶段胜出时，如何从符合条件的阶段候选中进行选择。</para>
    /// </summary>
    public enum ActEnterPoolModeKind
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Contributes weight 1 for eligible candidates. The act already occupying the slot always has weight 1.
        ///         Other mods may contribute weighted candidates to the same slot.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为符合条件的候选贡献权重 1。槽位中原有阶段始终具有固定权重 1；其他模组仍可向同一槽位贡献加权候选。
        ///     </para>
        /// </summary>
        Uniform = 0,

        /// <summary>
        ///     <para xml:lang="en">
        ///         Selects by weight among eligible candidates and the existing act, whose weight is fixed at 1.
        ///         Candidates with non-finite or non-positive weights are excluded.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在符合条件的候选与原有阶段之间按权重抽选，其中原有阶段的权重固定为 1。
        ///         权重非有限值或非正数的候选会被排除。
        ///     </para>
        /// </summary>
        Weighted = 1,
    }
}

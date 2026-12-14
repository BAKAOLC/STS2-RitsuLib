using MegaCrit.Sts2.Core.Entities.Cards;

namespace STS2RitsuLib.Interactions.RightClick
{
    /// <summary>
    ///     <para xml:lang="en">Carries input metadata for a model right-click request.</para>
    ///     <para xml:lang="zh-CN">携带模型右键请求的输入元数据。</para>
    /// </summary>
    /// <param name="IsController">
    ///     <para xml:lang="en">
    ///         Whether the request came from the controller's cancel input while a control had focus.
    ///         Defaults to <see langword="false" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">请求是否来自控件获得焦点时的手柄取消输入。默认为 <see langword="false" />。</para>
    /// </param>
    /// <param name="Metadata">
    ///     <para xml:lang="en">Optional mod-defined metadata for custom handlers, or <see langword="null" />.</para>
    ///     <para xml:lang="zh-CN">供自定义处理器使用的可选模组元数据；无附加信息时为 <see langword="null" />。</para>
    /// </param>
    public readonly record struct ModRightClickTrigger(bool IsController = false, string? Metadata = null)
    {
        /// <summary>
        ///     <para xml:lang="en">Creates a trigger that records its source UI.</para>
        ///     <para xml:lang="zh-CN">创建记录来源界面的触发信息。</para>
        /// </summary>
        /// <param name="isController">
        ///     <para xml:lang="en">
        ///         Whether the request came from the controller's cancel input while a control had focus.
        ///     </para>
        ///     <para xml:lang="zh-CN">请求是否来自控件获得焦点时的手柄取消输入。</para>
        /// </param>
        /// <param name="metadata">
        ///     <para xml:lang="en">Optional mod-defined metadata for custom handlers, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">供自定义处理器使用的可选模组元数据；无附加信息时为 <see langword="null" />。</para>
        /// </param>
        /// <param name="source">
        ///     <para xml:lang="en">The UI from which the request originated.</para>
        ///     <para xml:lang="zh-CN">请求的来源界面。</para>
        /// </param>
        /// <param name="expectedCardPile">
        ///     <para xml:lang="en">
        ///         Card pile captured from a <see cref="ModRightClickSource.CombatPileCard" /> request, or
        ///         <see langword="null" /> for other sources.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         从 <see cref="ModRightClickSource.CombatPileCard" /> 请求中记录的牌堆；其他来源时为 <see langword="null" />。
        ///     </para>
        /// </param>
        public ModRightClickTrigger(
            bool isController,
            string? metadata,
            ModRightClickSource source,
            PileType? expectedCardPile = null)
            : this(isController, metadata)
        {
            Source = source;
            ExpectedCardPile = expectedCardPile;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         UI from which the request originated. Defaults to <see cref="ModRightClickSource.Unknown" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         请求的来源界面。默认为 <see cref="ModRightClickSource.Unknown" />。
        ///     </para>
        /// </summary>
        public ModRightClickSource Source { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Card pile captured from a <see cref="ModRightClickSource.CombatPileCard" /> request, or
        ///         <see langword="null" /> for other sources.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         从 <see cref="ModRightClickSource.CombatPileCard" /> 请求中记录的牌堆；其他来源时为 <see langword="null" />。
        ///     </para>
        /// </summary>
        public PileType? ExpectedCardPile { get; init; }
    }
}

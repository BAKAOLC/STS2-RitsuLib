using MegaCrit.Sts2.Core.Entities.Cards;

namespace STS2RitsuLib.Combat.SecondaryResources
{
    /// <summary>
    ///     <para xml:lang="en">Specifies the display color state of a card's secondary-resource cost.</para>
    ///     <para xml:lang="zh-CN">指定卡牌次级资源费用的显示颜色状态。</para>
    /// </summary>
    public enum SecondaryResourceCardCostColor
    {
        /// <summary>
        ///     <para xml:lang="en">Uses the default cost color.</para>
        ///     <para xml:lang="zh-CN">使用默认的费用颜色。</para>
        /// </summary>
        Unmodified,

        /// <summary>
        ///     <para xml:lang="en">Indicates that the cost is higher than its current base value.</para>
        ///     <para xml:lang="zh-CN">表示费用高于当前基础值。</para>
        /// </summary>
        Increased,

        /// <summary>
        ///     <para xml:lang="en">
        ///         Indicates that the cost is below its current base value, or that the upgrade preview lowers the
        ///         base value.
        ///     </para>
        ///     <para xml:lang="zh-CN">表示费用低于当前基础值，或升级预览降低了基础值。</para>
        /// </summary>
        Decreased,

        /// <summary>
        ///     <para xml:lang="en">Indicates that a required cost cannot be paid.</para>
        ///     <para xml:lang="zh-CN">表示一项必需费用无法支付。</para>
        /// </summary>
        InsufficientResources,

        /// <summary>
        ///     <para xml:lang="en">
        ///         Indicates that a required cost has a shortfall, but its payment policy still permits the card to
        ///         be played.
        ///     </para>
        ///     <para xml:lang="zh-CN">表示一项必需费用存在缺口，但其支付策略仍允许打出卡牌。</para>
        /// </summary>
        ShortfallPlayable,

        /// <summary>
        ///     <para xml:lang="en">Indicates that an optional payment is unavailable without blocking card play.</para>
        ///     <para xml:lang="zh-CN">表示一项可选支付不可用，但不会阻止打出卡牌。</para>
        /// </summary>
        OptionalUnavailable,
    }

    /// <summary>
    ///     <para xml:lang="en">Applies the game's card-cost color rules to secondary-resource costs.</para>
    ///     <para xml:lang="zh-CN">将游戏的卡牌费用颜色规则应用于次级资源费用。</para>
    /// </summary>
    public static class SecondaryResourceCardCostHelper
    {
        /// <summary>
        ///     <para xml:lang="en">Gets the display color state for a resolved payment entry.</para>
        ///     <para xml:lang="zh-CN">获取已解析支付条目的显示颜色状态。</para>
        /// </summary>
        /// <param name="line">
        ///     <para xml:lang="en">The resolved secondary-resource payment entry to classify.</para>
        ///     <para xml:lang="zh-CN">要判定显示颜色的已解析次级资源支付条目。</para>
        /// </param>
        /// <param name="pileType">
        ///     <para xml:lang="en">The card pile currently containing the card.</para>
        ///     <para xml:lang="zh-CN">卡牌当前所在的牌堆类型。</para>
        /// </param>
        /// <param name="previewMode">
        ///     <para xml:lang="en">The active card preview mode, such as normal or upgrade preview.</para>
        ///     <para xml:lang="zh-CN">当前的卡牌预览模式，例如常规显示或升级预览。</para>
        /// </param>
        /// <param name="pretendCardCanBePlayed">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, suppresses the insufficient-resources color for unplayable required
        ///         costs. Defaults to <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时，对无法支付的必需费用不显示资源不足颜色；默认为
        ///         <see langword="false" />。
        ///     </para>
        /// </param>
        /// <param name="includeOptionalUnavailable">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, classifies inactive optional payments as
        ///         <see cref="SecondaryResourceCardCostColor.OptionalUnavailable" />. Defaults to
        ///         <see langword="true" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时，将未激活的可选支付归类为
        ///         <see cref="SecondaryResourceCardCostColor.OptionalUnavailable" />；默认为 <see langword="true" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The display color state for <paramref name="line" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="line" /> 对应的显示颜色状态。</para>
        /// </returns>
        public static SecondaryResourceCardCostColor GetCostColor(
            SecondaryResourcePaymentLine line,
            PileType pileType,
            CardPreviewMode previewMode,
            bool pretendCardCanBePlayed = false,
            bool includeOptionalUnavailable = true)
        {
            ArgumentNullException.ThrowIfNull(line);

            if (line.CostsX)
                return SecondaryResourceCardCostColor.Unmodified;

            if (previewMode == CardPreviewMode.Upgrade &&
                line.UpgradePreviewBaseCost is { } upgradePreviewBaseCost &&
                line.BaseCost < upgradePreviewBaseCost)
                return SecondaryResourceCardCostColor.Decreased;

            if (pileType != PileType.Hand)
                return SecondaryResourceCardCostColor.Unmodified;

            if (line is { CanPlay: false, BlocksPlay: true })
                return pretendCardCanBePlayed
                    ? SecondaryResourceCardCostColor.Unmodified
                    : SecondaryResourceCardCostColor.InsufficientResources;

            if (line.IsShortfallPlayable)
                return SecondaryResourceCardCostColor.ShortfallPlayable;

            if (includeOptionalUnavailable && line is { IsOptional: true, Activated: false })
                return SecondaryResourceCardCostColor.OptionalUnavailable;

            if (!line.HasRuntimeCostModifier)
                return SecondaryResourceCardCostColor.Unmodified;

            if (line.Cost > line.BaseCost)
                return SecondaryResourceCardCostColor.Increased;

            // ReSharper disable once ConvertIfStatementToReturnStatement
            if (line.Cost < line.BaseCost)
                return SecondaryResourceCardCostColor.Decreased;

            return SecondaryResourceCardCostColor.Unmodified;
        }
    }
}

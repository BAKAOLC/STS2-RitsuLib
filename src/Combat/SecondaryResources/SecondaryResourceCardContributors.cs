using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.Combat.SecondaryResources
{
    /// <summary>
    ///     <para xml:lang="en">Provides card-specific secondary-resource payment uses.</para>
    ///     <para xml:lang="zh-CN">提供卡牌专属的次级资源支付条款。</para>
    /// </summary>
    public interface ICardSecondaryResourceUseContributor
    {
        /// <summary>
        ///     <para xml:lang="en">Returns the additional payment uses contributed to <paramref name="card" />.</para>
        ///     <para xml:lang="zh-CN">返回为 <paramref name="card" /> 提供的额外支付条款。</para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">The card whose secondary-resource payment uses are being gathered.</para>
        ///     <para xml:lang="zh-CN">正在收集次级资源支付条款的卡牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The additional payment uses contributed to <paramref name="card" />. Defaults to an empty sequence.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <paramref name="card" /> 提供的额外支付条款；默认为空序列。</para>
        /// </returns>
        IEnumerable<SecondaryResourcePlayUse> GetSecondaryResourceUses(CardModel card)
        {
            return [];
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Modifies secondary-resource costs for a specific card.</para>
    ///     <para xml:lang="zh-CN">修正特定卡牌的次级资源费用。</para>
    /// </summary>
    public interface ICardSecondaryResourceCostContributor
    {
        /// <summary>
        ///     <para xml:lang="en">Modifies a fixed cost before the combat-wide cost hooks run.</para>
        ///     <para xml:lang="zh-CN">在战斗范围的费用钩子运行前修正固定费用。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The card-specific cost calculation context.</para>
        ///     <para xml:lang="zh-CN">特定卡牌的费用计算上下文。</para>
        /// </param>
        /// <param name="cost">
        ///     <para xml:lang="en">The current fixed cost value before combat-wide cost hooks run.</para>
        ///     <para xml:lang="zh-CN">战斗范围费用钩子运行前的当前固定费用数值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The modified cost value. Defaults to <paramref name="cost" />.</para>
        ///     <para xml:lang="zh-CN">修正后的费用数值；默认返回 <paramref name="cost" />。</para>
        /// </returns>
        decimal ModifySecondaryResourceCost(SecondaryResourceCardCostContext context, decimal cost)
        {
            return cost;
        }
    }
}

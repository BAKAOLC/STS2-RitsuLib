namespace STS2RitsuLib.Combat.Healing
{
    /// <summary>
    ///     <para xml:lang="en">Defines optional hooks for modifying creature healing.</para>
    ///     <para xml:lang="zh-CN">定义修正生物治疗量的可选钩子。</para>
    /// </summary>
    public interface IHealHookListener
    {
        /// <summary>
        ///     <para xml:lang="en">Returns an amount to add during the additive modifier pass.</para>
        ///     <para xml:lang="zh-CN">返回在加法修正阶段要增加的数值。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The context describing the pending heal.</para>
        ///     <para xml:lang="zh-CN">描述待结算治疗的上下文。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">The base healing amount entering the additive pass.</para>
        ///     <para xml:lang="zh-CN">进入加法修正阶段的基础治疗量。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The additive delta to sum into the healing amount. Defaults to <c>0</c>.</para>
        ///     <para xml:lang="zh-CN">要累加到治疗量中的增量；默认为 <c>0</c>。</para>
        /// </returns>
        decimal ModifyHealAdditive(HealContext context, decimal amount)
        {
            return 0m;
        }

        /// <summary>
        ///     <para xml:lang="en">Returns a multiplier for the multiplicative modifier pass.</para>
        ///     <para xml:lang="zh-CN">返回乘法修正阶段使用的倍率。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The context describing the pending heal.</para>
        ///     <para xml:lang="zh-CN">描述待结算治疗的上下文。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">The healing amount after the additive pass.</para>
        ///     <para xml:lang="zh-CN">加法修正阶段结束后的治疗量。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The multiplicative factor to apply. Defaults to <c>1</c>.</para>
        ///     <para xml:lang="zh-CN">要应用的乘法倍率；默认为 <c>1</c>。</para>
        /// </returns>
        decimal ModifyHealMultiplicative(HealContext context, decimal amount)
        {
            return 1m;
        }

        /// <summary>
        ///     <para xml:lang="en">Modifies the healing amount after the additive and multiplicative passes.</para>
        ///     <para xml:lang="zh-CN">在加法和乘法修正阶段结束后修正治疗量。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The context describing the pending heal.</para>
        ///     <para xml:lang="zh-CN">描述待结算治疗的上下文。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">The running healing amount entering this late modifier.</para>
        ///     <para xml:lang="zh-CN">进入此后置修正时的当前治疗量。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The modified healing amount. Defaults to <paramref name="amount" />.</para>
        ///     <para xml:lang="zh-CN">修正后的治疗量；默认为 <paramref name="amount" />。</para>
        /// </returns>
        decimal ModifyHealAmount(HealContext context, decimal amount)
        {
            return amount;
        }
    }
}

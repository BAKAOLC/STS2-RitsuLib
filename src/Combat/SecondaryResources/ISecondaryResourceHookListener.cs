namespace STS2RitsuLib.Combat.SecondaryResources
{
    /// <summary>
    ///     <para xml:lang="en">Participates in secondary-resource calculations and state changes.</para>
    ///     <para xml:lang="zh-CN">参与次级资源计算和状态变化。</para>
    /// </summary>
    public interface ISecondaryResourceHookListener
    {
        /// <summary>
        ///     <para xml:lang="en">Modifies a proposed resource gain.</para>
        ///     <para xml:lang="zh-CN">修正拟增加的资源数量。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The player and resource context for the gain.</para>
        ///     <para xml:lang="zh-CN">本次资源增加对应的玩家与资源上下文。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">The current proposed gain amount.</para>
        ///     <para xml:lang="zh-CN">当前拟增加的资源数量。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The modified gain amount. Defaults to <paramref name="amount" />.</para>
        ///     <para xml:lang="zh-CN">修正后的增加数量；默认返回 <paramref name="amount" />。</para>
        /// </returns>
        decimal ModifySecondaryResourceGain(SecondaryResourceContext context, decimal amount)
        {
            return amount;
        }

        /// <summary>
        ///     <para xml:lang="en">Modifies the calculated maximum for a capped resource.</para>
        ///     <para xml:lang="zh-CN">修正有上限资源计算出的最大数量。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The context describing the player, resource, and base maximum.</para>
        ///     <para xml:lang="zh-CN">描述玩家、资源及基础上限的上下文。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">The current calculated maximum amount.</para>
        ///     <para xml:lang="zh-CN">当前计算出的最大数量。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The modified maximum amount. Defaults to <paramref name="amount" />.</para>
        ///     <para xml:lang="zh-CN">修正后的最大数量；默认返回 <paramref name="amount" />。</para>
        /// </returns>
        decimal ModifyMaxSecondaryResource(SecondaryResourceMaxContext context, decimal amount)
        {
            return amount;
        }

        /// <summary>
        ///     <para xml:lang="en">Modifies a card's secondary-resource cost.</para>
        ///     <para xml:lang="zh-CN">修正卡牌的次级资源费用。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The card and payment-use context for the cost calculation.</para>
        ///     <para xml:lang="zh-CN">费用计算对应的卡牌与支付条款上下文。</para>
        /// </param>
        /// <param name="cost">
        ///     <para xml:lang="en">The current cost value.</para>
        ///     <para xml:lang="zh-CN">当前的费用数值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The modified cost value. Defaults to <paramref name="cost" />.</para>
        ///     <para xml:lang="zh-CN">修正后的费用数值；默认返回 <paramref name="cost" />。</para>
        /// </returns>
        decimal ModifySecondaryResourceCost(SecondaryResourceCostContext context, decimal cost)
        {
            return cost;
        }

        /// <summary>
        ///     <para xml:lang="en">Modifies a card's secondary-resource cost after the normal cost-modification pass.</para>
        ///     <para xml:lang="zh-CN">在常规费用修正阶段之后修正卡牌的次级资源费用。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The card and payment-use context for the cost calculation.</para>
        ///     <para xml:lang="zh-CN">费用计算对应的卡牌与支付条款上下文。</para>
        /// </param>
        /// <param name="cost">
        ///     <para xml:lang="en">The cost value produced by earlier cost modifiers.</para>
        ///     <para xml:lang="zh-CN">经前期费用修正后的费用数值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The final modified cost value. Defaults to <paramref name="cost" />.</para>
        ///     <para xml:lang="zh-CN">最终修正后的费用数值；默认返回 <paramref name="cost" />。</para>
        /// </returns>
        decimal ModifySecondaryResourceCostLate(SecondaryResourceCostContext context, decimal cost)
        {
            return cost;
        }

        /// <summary>
        ///     <para xml:lang="en">Modifies the secondary X value captured for a card play.</para>
        ///     <para xml:lang="zh-CN">修正一次出牌所捕获的次级 X 值。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The card-play context for the X-cost evaluation.</para>
        ///     <para xml:lang="zh-CN">计算 X 费用时的出牌上下文。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">The current X value.</para>
        ///     <para xml:lang="zh-CN">当前的 X 值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The modified X value. Defaults to <paramref name="value" />.</para>
        ///     <para xml:lang="zh-CN">修正后的 X 值；默认返回 <paramref name="value" />。</para>
        /// </returns>
        int ModifySecondaryResourceXValue(SecondaryResourceXContext context, int value)
        {
            return value;
        }

        /// <summary>
        ///     <para xml:lang="en">Determines whether a proposed secondary-resource gain is allowed.</para>
        ///     <para xml:lang="zh-CN">判断一次拟进行的次级资源增加是否被允许。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The player and resource context for the gain.</para>
        ///     <para xml:lang="zh-CN">本次资源增加对应的玩家与资源上下文。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">The proposed gain amount.</para>
        ///     <para xml:lang="zh-CN">拟增加的资源数量。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="false" /> to prevent the resource gain; otherwise, <see langword="true" />. Defaults
        ///         to <see langword="true" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <see langword="false" /> 可阻止本次资源增加；否则返回 <see langword="true" />。默认为
        ///         <see langword="true" />。
        ///     </para>
        /// </returns>
        bool ShouldGainSecondaryResource(SecondaryResourceContext context, decimal amount)
        {
            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">Determines whether a secondary-resource payment is allowed.</para>
        ///     <para xml:lang="zh-CN">判断一次次级资源支付是否被允许。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">
        ///         The payment context describing the player, resource, amount, and optional card source.
        ///     </para>
        ///     <para xml:lang="zh-CN">描述玩家、资源、数量及可选卡牌来源的支付上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="false" /> to prevent the resource payment; otherwise, <see langword="true" />.
        ///         Defaults to <see langword="true" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <see langword="false" /> 可阻止本次资源支付；否则返回 <see langword="true" />。默认为
        ///         <see langword="true" />。
        ///     </para>
        /// </returns>
        bool ShouldSpendSecondaryResource(SecondaryResourceSpendContext context)
        {
            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">Modifies the insufficient-payment policy for a required card payment.</para>
        ///     <para xml:lang="zh-CN">修正卡牌必需支付的资源不足策略。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The context describing the shortfall on a required card payment.</para>
        ///     <para xml:lang="zh-CN">描述卡牌必需支付缺口的上下文。</para>
        /// </param>
        /// <param name="payment">
        ///     <para xml:lang="en">The current insufficient-payment policy.</para>
        ///     <para xml:lang="zh-CN">当前的资源不足支付策略。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The modified insufficient-payment policy. Defaults to <paramref name="payment" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">修正后的资源不足支付策略；默认返回 <paramref name="payment" />。</para>
        /// </returns>
        SecondaryResourceInsufficientPayment ModifySecondaryResourceInsufficientPayment(
            SecondaryResourceInsufficientPaymentContext context,
            SecondaryResourceInsufficientPayment payment)
        {
            return payment;
        }

        /// <summary>
        ///     <para xml:lang="en">Plans replacement payment for some or all of a required-payment shortfall.</para>
        ///     <para xml:lang="zh-CN">为必需支付的部分或全部缺口规划替代支付。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The context describing the required payment and remaining shortfall.</para>
        ///     <para xml:lang="zh-CN">描述必需支付及剩余缺口的上下文。</para>
        /// </param>
        /// <param name="current">
        ///     <para xml:lang="en">The shortfall resolution accumulated by earlier listeners.</para>
        ///     <para xml:lang="zh-CN">先前监听器累积的缺口替代支付方案。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The updated shortfall resolution. Defaults to <paramref name="current" />.</para>
        ///     <para xml:lang="zh-CN">更新后的缺口替代支付方案；默认返回 <paramref name="current" />。</para>
        /// </returns>
        SecondaryResourceShortfallResolution ResolveSecondaryResourceShortfall(
            SecondaryResourceShortfallResolutionContext context,
            SecondaryResourceShortfallResolution current)
        {
            return current;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Determines whether a reset performed through <see cref="SecondaryResourceCmd.Reset" /> or a
        ///         turn-start policy is allowed.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         判断是否允许通过 <see cref="SecondaryResourceCmd.Reset" /> 或回合开始策略执行重置。
        ///     </para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The player and resource context for the reset.</para>
        ///     <para xml:lang="zh-CN">本次重置对应的玩家与资源上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="false" /> to prevent the reset; otherwise, <see langword="true" />. Defaults to
        ///         <see langword="true" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <see langword="false" /> 可阻止本次重置；否则返回 <see langword="true" />。默认为
        ///         <see langword="true" />。
        ///     </para>
        /// </returns>
        bool ShouldResetSecondaryResource(SecondaryResourceContext context)
        {
            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">Runs after a secondary-resource amount changes.</para>
        ///     <para xml:lang="zh-CN">在次级资源数量变化后运行。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The change context containing old and new amounts.</para>
        ///     <para xml:lang="zh-CN">包含变化前后数量的变更上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task representing the asynchronous hook work.</para>
        ///     <para xml:lang="zh-CN">表示异步钩子逻辑的任务。</para>
        /// </returns>
        Task AfterSecondaryResourceChanged(SecondaryResourceChangeContext context)
        {
            return Task.CompletedTask;
        }

        /// <summary>
        ///     <para xml:lang="en">Runs after a secondary-resource payment is committed.</para>
        ///     <para xml:lang="zh-CN">在次级资源支付提交后运行。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The committed payment context.</para>
        ///     <para xml:lang="zh-CN">已提交支付的上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task representing the asynchronous hook work.</para>
        ///     <para xml:lang="zh-CN">表示异步钩子逻辑的任务。</para>
        /// </returns>
        Task AfterSecondaryResourceSpent(SecondaryResourceSpendContext context)
        {
            return Task.CompletedTask;
        }

        /// <summary>
        ///     <para xml:lang="en">Runs after a required card payment with a remaining shortfall is committed.</para>
        ///     <para xml:lang="zh-CN">在仍有缺口的卡牌必需支付提交后运行。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">
        ///         The shortfall-payment context describing the required cost, paid amount, and shortfall.
        ///     </para>
        ///     <para xml:lang="zh-CN">描述必需费用、实付数量与缺口的缺口支付上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task representing the asynchronous hook work.</para>
        ///     <para xml:lang="zh-CN">表示异步钩子逻辑的任务。</para>
        /// </returns>
        Task AfterSecondaryResourceShortfallPayment(SecondaryResourceShortfallContext context)
        {
            return Task.CompletedTask;
        }

        /// <summary>
        ///     <para xml:lang="en">Runs after a reset changes the secondary-resource amount.</para>
        ///     <para xml:lang="zh-CN">在重置改变次级资源数量后运行。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The change context describing the pre-reset and post-reset amounts.</para>
        ///     <para xml:lang="zh-CN">描述重置前后数量的变更上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task representing the asynchronous hook work.</para>
        ///     <para xml:lang="zh-CN">表示异步钩子逻辑的任务。</para>
        /// </returns>
        Task AfterSecondaryResourceReset(SecondaryResourceChangeContext context)
        {
            return Task.CompletedTask;
        }
    }
}

using CombatStateLike = MegaCrit.Sts2.Core.Combat.ICombatState;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Models.Capabilities;

namespace STS2RitsuLib.Combat.SecondaryResources
{
    /// <summary>
    ///     <para xml:lang="en">Dispatches secondary-resource hooks to model, capability, and global listeners.</para>
    ///     <para xml:lang="zh-CN">将次级资源钩子分发给模型、能力和全局监听器。</para>
    /// </summary>
    public static class SecondaryResourceHook
    {
        private static readonly ModelHookListenerRegistry<ISecondaryResourceHookListener> GlobalListeners = new();

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a process-wide listener. Model-owned effects should normally implement
        ///         <see cref="ISecondaryResourceHookListener" /> on that model instead.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册进程级监听器。由模型承载的效果通常应让该模型直接实现
        ///         <see cref="ISecondaryResourceHookListener" />。
        ///     </para>
        /// </summary>
        /// <param name="listener">
        ///     <para xml:lang="en">The process-wide hook listener to register.</para>
        ///     <para xml:lang="zh-CN">要注册的进程级钩子监听器。</para>
        /// </param>
        public static void RegisterGlobalListener(ISecondaryResourceHookListener listener)
        {
            GlobalListeners.Register(listener);
        }

        /// <summary>
        ///     <para xml:lang="en">Applies maximum-amount modifiers.</para>
        ///     <para xml:lang="zh-CN">应用最大数量修正。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The context describing the player, resource, and base maximum.</para>
        ///     <para xml:lang="zh-CN">描述玩家、资源及基础上限的上下文。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">The initial maximum amount before listener modifiers run.</para>
        ///     <para xml:lang="zh-CN">监听器修正执行前的初始最大数量。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The final maximum amount after all listeners run.</para>
        ///     <para xml:lang="zh-CN">所有监听器执行后的最终最大数量。</para>
        /// </returns>
        public static decimal ModifyMaxAmount(SecondaryResourceMaxContext context, decimal amount)
        {
            return IterateListeners(context.CombatState).Aggregate(amount,
                (current, listener) => listener.ModifyMaxSecondaryResource(context, current));
        }

        /// <summary>
        ///     <para xml:lang="en">Applies gain-amount modifiers.</para>
        ///     <para xml:lang="zh-CN">应用增加量修正。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The player and resource context for the gain.</para>
        ///     <para xml:lang="zh-CN">本次资源增加对应的玩家与资源上下文。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">The proposed gain amount before listener modifiers run.</para>
        ///     <para xml:lang="zh-CN">监听器修正执行前拟增加的数量。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The modified gain amount after all listeners run.</para>
        ///     <para xml:lang="zh-CN">所有监听器执行后的修正增加数量。</para>
        /// </returns>
        public static decimal ModifyGain(SecondaryResourceContext context, decimal amount)
        {
            return IterateListeners(context.CombatState, context.Source).Aggregate(amount,
                (current, listener) => listener.ModifySecondaryResourceGain(context, current));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Applies normal and late cost modifiers, including adapters registered via
        ///         <see cref="SecondaryResourceModelHookRegistry" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">应用常规与后置费用修正，包括通过 <see cref="SecondaryResourceModelHookRegistry" /> 注册的适配器。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The card and resource context for the cost calculation.</para>
        ///     <para xml:lang="zh-CN">费用计算对应的卡牌与资源上下文。</para>
        /// </param>
        /// <param name="cost">
        ///     <para xml:lang="en">The starting cost before listener modifiers run.</para>
        ///     <para xml:lang="zh-CN">监听器修正执行前的初始费用。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The final modified cost after both normal and late passes finish.</para>
        ///     <para xml:lang="zh-CN">常规与后置两个阶段全部完成后的最终修正费用。</para>
        /// </returns>
        public static decimal ModifyCost(SecondaryResourceCostContext context, decimal cost)
        {
            var modifiedCost = IterateCostListeners(context.CombatState, context.Card).Aggregate(cost,
                (current, listener) => listener.ModifySecondaryResourceCost(context, current));

            return IterateCostListeners(context.CombatState, context.Card).Aggregate(modifiedCost,
                (current, listener) => listener.ModifySecondaryResourceCostLate(context, current));
        }

        /// <summary>
        ///     <para xml:lang="en">Applies secondary X-value modifiers.</para>
        ///     <para xml:lang="zh-CN">应用次级 X 值修正。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The card-play context for evaluating the X cost.</para>
        ///     <para xml:lang="zh-CN">计算 X 费用时的出牌上下文。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">The starting X value before listener modifiers run.</para>
        ///     <para xml:lang="zh-CN">监听器修正执行前的初始 X 值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The modified X value after all listeners run.</para>
        ///     <para xml:lang="zh-CN">所有监听器执行后的修正 X 值。</para>
        /// </returns>
        public static int ModifyXValue(SecondaryResourceXContext context, int value)
        {
            return IterateListeners(context.CombatState, context.Card).Aggregate(value,
                (current, listener) => listener.ModifySecondaryResourceXValue(context, current));
        }

        /// <summary>
        ///     <para xml:lang="en">Determines whether every listener permits a resource gain.</para>
        ///     <para xml:lang="zh-CN">判断所有监听器是否都允许增加资源。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The player and resource context for the proposed gain.</para>
        ///     <para xml:lang="zh-CN">拟进行资源增加对应的玩家与资源上下文。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">The proposed gain amount.</para>
        ///     <para xml:lang="zh-CN">拟增加的资源数量。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if all listeners permit the gain; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         如果所有监听器都允许此次增加，则返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool ShouldGain(SecondaryResourceContext context, decimal amount)
        {
            return IterateListeners(context.CombatState, context.Source)
                .All(listener => listener.ShouldGainSecondaryResource(context, amount));
        }

        /// <summary>
        ///     <para xml:lang="en">Determines whether every listener permits a resource payment.</para>
        ///     <para xml:lang="zh-CN">判断所有监听器是否都允许支付资源。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The payment context describing the player, resource, amount, and optional card.</para>
        ///     <para xml:lang="zh-CN">描述玩家、资源、数量及可选卡牌的支付上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if all listeners permit the payment; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         如果所有监听器都允许此次支付，则返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool ShouldSpend(SecondaryResourceSpendContext context)
        {
            return IterateListeners(context.CombatState, context.Card, context.Source)
                .All(listener => listener.ShouldSpendSecondaryResource(context));
        }

        /// <summary>
        ///     <para xml:lang="en">Applies insufficient-payment policy modifiers.</para>
        ///     <para xml:lang="zh-CN">应用资源不足支付策略修正。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The context describing the underfunded required payment.</para>
        ///     <para xml:lang="zh-CN">描述资源不足的必需支付的上下文。</para>
        /// </param>
        /// <param name="payment">
        ///     <para xml:lang="en">The starting insufficient-payment policy before listener modifiers run.</para>
        ///     <para xml:lang="zh-CN">监听器修正执行前的初始资源不足支付策略。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The final <see cref="SecondaryResourceInsufficientPayment" /> policy.</para>
        ///     <para xml:lang="zh-CN">最终的 <see cref="SecondaryResourceInsufficientPayment" /> 策略。</para>
        /// </returns>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">A hook listener returned <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">某个钩子监听器返回了 <see langword="null" />。</para>
        /// </exception>
        public static SecondaryResourceInsufficientPayment ModifyInsufficientPayment(
            SecondaryResourceInsufficientPaymentContext context,
            SecondaryResourceInsufficientPayment payment)
        {
            return IterateListeners(context.CombatState, context.Card, context.Source).Aggregate(payment,
                (current, listener) =>
                    listener.ModifySecondaryResourceInsufficientPayment(context, current) ??
                    throw new InvalidOperationException(
                        $"Secondary-resource hook listener '{listener.GetType().FullName}' returned a null " +
                        "insufficient-payment policy."));
        }

        /// <summary>
        ///     <para xml:lang="en">Applies replacement-payment planners for a shortfall.</para>
        ///     <para xml:lang="zh-CN">应用缺口替代支付规划器。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The context describing the required payment and original shortfall.</para>
        ///     <para xml:lang="zh-CN">描述必需支付及原始缺口的上下文。</para>
        /// </param>
        /// <param name="resolution">
        ///     <para xml:lang="en">The starting shortfall resolution before listener planners run.</para>
        ///     <para xml:lang="zh-CN">监听器规划器执行前的初始缺口替代支付方案。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The final <see cref="SecondaryResourceShortfallResolution" />.</para>
        ///     <para xml:lang="zh-CN">最终的 <see cref="SecondaryResourceShortfallResolution" />。</para>
        /// </returns>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">A hook listener returned <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">某个钩子监听器返回了 <see langword="null" />。</para>
        /// </exception>
        public static SecondaryResourceShortfallResolution ResolveShortfall(
            SecondaryResourceShortfallResolutionContext context,
            SecondaryResourceShortfallResolution resolution)
        {
            return IterateListeners(context.CombatState, context.Card, context.Source).Aggregate(resolution,
                (current, listener) =>
                    listener.ResolveSecondaryResourceShortfall(context, current) ??
                    throw new InvalidOperationException(
                        $"Secondary-resource hook listener '{listener.GetType().FullName}' returned a null " +
                        "shortfall resolution."));
        }

        /// <summary>
        ///     <para xml:lang="en">Determines whether every listener permits a reset.</para>
        ///     <para xml:lang="zh-CN">判断所有监听器是否都允许重置资源。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The player and resource context for the reset.</para>
        ///     <para xml:lang="zh-CN">本次重置对应的玩家与资源上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if all listeners permit the reset; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         如果所有监听器都允许此次重置，则返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool ShouldReset(SecondaryResourceContext context)
        {
            return IterateListeners(context.CombatState, context.Source)
                .All(listener => listener.ShouldResetSecondaryResource(context));
        }

        /// <summary>
        ///     <para xml:lang="en">Runs listeners after an amount changes.</para>
        ///     <para xml:lang="zh-CN">在数量变化后运行监听器。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The change context containing old and new amounts.</para>
        ///     <para xml:lang="zh-CN">包含变化前后数量的变更上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task that completes after all listeners finish handling the change.</para>
        ///     <para xml:lang="zh-CN">在所有监听器处理完本次变化后完成的异步任务。</para>
        /// </returns>
        public static async Task AfterChanged(SecondaryResourceChangeContext context)
        {
            foreach (var listener in IterateListeners(context.CombatState, context.Source))
                await listener.AfterSecondaryResourceChanged(context);
        }

        /// <summary>
        ///     <para xml:lang="en">Runs listeners after a resource payment.</para>
        ///     <para xml:lang="zh-CN">在资源支付后运行监听器。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The committed payment context.</para>
        ///     <para xml:lang="zh-CN">已提交支付的上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task that completes after all listeners finish handling the payment.</para>
        ///     <para xml:lang="zh-CN">在所有监听器处理完本次支付后完成的异步任务。</para>
        /// </returns>
        public static async Task AfterSpent(SecondaryResourceSpendContext context)
        {
            foreach (var listener in IterateListeners(context.CombatState, context.Card, context.Source))
                await listener.AfterSecondaryResourceSpent(context);
        }

        /// <summary>
        ///     <para xml:lang="en">Runs listeners after a payment with a remaining shortfall.</para>
        ///     <para xml:lang="zh-CN">在仍有缺口的支付提交后运行监听器。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The shortfall-payment context describing the required cost, paid amount, and shortfall.</para>
        ///     <para xml:lang="zh-CN">描述必需费用、实付数量与缺口的缺口支付上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task that completes after all listeners finish handling the shortfall payment.</para>
        ///     <para xml:lang="zh-CN">在所有监听器处理完本次缺口支付后完成的异步任务。</para>
        /// </returns>
        public static async Task AfterShortfallPayment(SecondaryResourceShortfallContext context)
        {
            foreach (var listener in IterateListeners(context.CombatState, context.Card, context.Source))
                await listener.AfterSecondaryResourceShortfallPayment(context);
        }

        /// <summary>
        ///     <para xml:lang="en">Runs listeners after a reset.</para>
        ///     <para xml:lang="zh-CN">在资源重置后运行监听器。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The change context describing the pre-reset and post-reset amounts.</para>
        ///     <para xml:lang="zh-CN">描述重置前后数量的变更上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task that completes after all listeners finish handling the reset.</para>
        ///     <para xml:lang="zh-CN">在所有监听器处理完本次重置后完成的异步任务。</para>
        /// </returns>
        public static async Task AfterReset(SecondaryResourceChangeContext context)
        {
            foreach (var listener in IterateListeners(context.CombatState, context.Source))
                await listener.AfterSecondaryResourceReset(context);
        }

        private static IEnumerable<ISecondaryResourceHookListener> IterateListeners(
            CombatStateLike combatState,
            params AbstractModel?[] extraModels)
        {
            if (!ModSecondaryResourceRegistry.HasAny)
                yield break;

            var combatExtraModels = GetCombatExtraModels(extraModels);
            foreach (var entry in ModelHookListenerDispatcher.FromCombat(
                         combatState,
                         GlobalListeners,
                         combatExtraModels))
                yield return entry.Listener;
        }

        private static IEnumerable<ISecondaryResourceHookListener> IterateCostListeners(
            CombatStateLike combatState,
            params AbstractModel?[] extraModels)
        {
            if (!ModSecondaryResourceRegistry.HasAny)
                yield break;

            var combatExtraModels = GetCombatExtraModels(extraModels);
            foreach (var entry in ModelHookListenerDispatcher.FromCombatWithAdapters(
                         combatState,
                         GlobalListeners,
                         SecondaryResourceModelHookRegistry.Bind,
                         combatExtraModels))
                yield return entry.Listener;
        }

        private static AbstractModel?[] GetCombatExtraModels(AbstractModel?[] models)
        {
            var validCount = models.Count(model => model?.ShouldReceiveCombatHooks == true);

            if (validCount == models.Length)
                return models;
            if (validCount == 0)
                return [];

            var result = new AbstractModel?[validCount];
            var resultIndex = 0;
            foreach (var model in models)
                if (model?.ShouldReceiveCombatHooks == true)
                    result[resultIndex++] = model;

            return result;
        }
    }
}

using CombatStateLike = MegaCrit.Sts2.Core.Combat.ICombatState;
using System.Reflection;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Models.Capabilities;

namespace STS2RitsuLib.Cards
{
    /// <summary>
    ///     <para xml:lang="en">Context for hooks that run before a card's own <c>OnPlay</c> method.</para>
    ///     <para xml:lang="zh-CN">卡牌自身的 <c>OnPlay</c> 方法执行前，钩子所使用的上下文。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state in which the card is being played.</para>
    ///     <para xml:lang="zh-CN">打出卡牌时所处的当前战斗状态。</para>
    /// </param>
    /// <param name="ChoiceContext">
    ///     <para xml:lang="en">Player choice context used for multiplayer synchronization and prompts.</para>
    ///     <para xml:lang="zh-CN">用于多人同步与玩家选择交互的上下文。</para>
    /// </param>
    /// <param name="CardPlay">
    ///     <para xml:lang="en">Card-play metadata describing the card, target, and play parameters.</para>
    ///     <para xml:lang="zh-CN">描述所打卡牌、目标与出牌参数的出牌信息。</para>
    /// </param>
    public readonly record struct BeforeCardOnPlayContext(
        CombatStateLike CombatState,
        PlayerChoiceContext ChoiceContext,
        CardPlay CardPlay);

    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides after-play context, including whether the card's own <c>OnPlay</c> method ran.
    ///     </para>
    ///     <para xml:lang="zh-CN">提供卡牌打出后的上下文，其中包括其自身的 <c>OnPlay</c> 方法是否已执行。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state after the card's <c>OnPlay</c> phase.</para>
    ///     <para xml:lang="zh-CN">卡牌 <c>OnPlay</c> 阶段结束后的当前战斗状态。</para>
    /// </param>
    /// <param name="ChoiceContext">
    ///     <para xml:lang="en">Player choice context used for multiplayer synchronization and prompts.</para>
    ///     <para xml:lang="zh-CN">用于多人同步与玩家选择交互的上下文。</para>
    /// </param>
    /// <param name="CardPlay">
    ///     <para xml:lang="en">Card-play metadata describing the card, target, and play parameters.</para>
    ///     <para xml:lang="zh-CN">描述所打卡牌、目标与出牌参数的出牌信息。</para>
    /// </param>
    /// <param name="OriginalOnPlayRan">
    ///     <para xml:lang="en">
    ///         <see langword="true" /> if the card's own <c>OnPlay</c> method executed; <see langword="false" /> if a
    ///         before-play hook suppressed it.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         若卡牌自身的 <c>OnPlay</c> 方法已执行则为 <see langword="true" />；若被前置钩子跳过则为
    ///         <see langword="false" />。
    ///     </para>
    /// </param>
    public readonly record struct AfterCardOnPlayContext(
        CombatStateLike CombatState,
        PlayerChoiceContext ChoiceContext,
        CardPlay CardPlay,
        bool OriginalOnPlayRan);

    /// <summary>
    ///     <para xml:lang="en">Receives hooks immediately before and after a card's own <c>OnPlay</c> method.</para>
    ///     <para xml:lang="zh-CN">接收紧邻卡牌自身 <c>OnPlay</c> 方法前后的钩子。</para>
    /// </summary>
    public interface ICardOnPlayHookListener
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Runs before the card's own <c>OnPlay</c> method. Return <see langword="true" /> to skip that method
        ///         without skipping the remaining <c>CardModel.OnPlayWrapper</c> flow.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在卡牌自身的 <c>OnPlay</c> 方法前运行。返回 <see langword="true" /> 可跳过该方法，但不会跳过
        ///         <c>CardModel.OnPlayWrapper</c> 的其余流程。
        ///     </para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">Before-play combat, choice, and card-play context.</para>
        ///     <para xml:lang="zh-CN">打出前置阶段所使用的战斗、选择与出牌上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A task whose result is <see langword="true" /> to suppress the card's own <c>OnPlay</c> method, or
        ///         <see langword="false" /> to let it run normally.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         异步任务，结果为 <see langword="true" /> 时跳过卡牌自身的 <c>OnPlay</c> 方法，为
        ///         <see langword="false" /> 时允许其正常执行。
        ///     </para>
        /// </returns>
        Task<bool> BeforeCardOnPlay(BeforeCardOnPlayContext context)
        {
            return Task.FromResult(false);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Runs after the card's own <c>OnPlay</c> point and before enchantments, afflictions, and
        ///         <c>Hook.AfterCardPlayed</c> are processed.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在卡牌自身的 <c>OnPlay</c> 执行点之后，以及附魔、侵蚀和 <c>Hook.AfterCardPlayed</c> 处理之前运行。
        ///     </para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">After-play combat, choice, card-play, and execution-status context.</para>
        ///     <para xml:lang="zh-CN">打出后置阶段所使用的战斗、选择、出牌与原方法执行状态上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task representing the asynchronous after-play hook operation.</para>
        ///     <para xml:lang="zh-CN">表示异步后置钩子操作的任务。</para>
        /// </returns>
        Task AfterCardOnPlay(AfterCardOnPlayContext context)
        {
            return Task.CompletedTask;
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Dispatches card-play hooks to listeners implemented by models or capabilities and to registered global
    ///         listeners.
    ///     </para>
    ///     <para xml:lang="zh-CN">向模型、模型能力及已注册的全局监听器分发卡牌打出钩子。</para>
    /// </summary>
    public static class CardOnPlayHook
    {
        private static readonly ModelHookListenerRegistry<ICardOnPlayHookListener> GlobalListeners = new();
        private static readonly CardOnPlayDelegate CardOnPlay = CreateCardOnPlayDelegate();

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a process-wide listener. Effects owned by a model should normally implement
        ///         <see cref="ICardOnPlayHookListener" /> directly.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册一个进程级监听器。由模型持有的效果通常应直接实现 <see cref="ICardOnPlayHookListener" />。
        ///     </para>
        /// </summary>
        /// <param name="listener">
        ///     <para xml:lang="en">Global listener instance to register.</para>
        ///     <para xml:lang="zh-CN">要注册的全局监听器实例。</para>
        /// </param>
        public static void RegisterGlobalListener(ICardOnPlayHookListener listener)
        {
            GlobalListeners.Register(listener);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Runs the before hooks, the card's own <c>OnPlay</c> method unless skipped, and then the after hooks.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         依次运行前置钩子、未被跳过时卡牌自身的 <c>OnPlay</c> 方法，以及后置钩子。
        ///     </para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">Card whose play lifecycle is being executed.</para>
        ///     <para xml:lang="zh-CN">正在执行打出流程的卡牌。</para>
        /// </param>
        /// <param name="choiceContext">
        ///     <para xml:lang="en">Player choice context for the card play.</para>
        ///     <para xml:lang="zh-CN">本次出牌的玩家选择上下文。</para>
        /// </param>
        /// <param name="cardPlay">
        ///     <para xml:lang="en">Card-play metadata describing the play.</para>
        ///     <para xml:lang="zh-CN">描述本次出牌的出牌信息。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task that completes when all hooks and any non-suppressed <c>OnPlay</c> finish.</para>
        ///     <para xml:lang="zh-CN">在所有钩子及未被跳过的 <c>OnPlay</c> 方法全部执行完成后结束的任务。</para>
        /// </returns>
        public static async Task RunCardOnPlayHooks(
            CardModel card,
            PlayerChoiceContext choiceContext,
            CardPlay cardPlay)
        {
            ArgumentNullException.ThrowIfNull(card);
            ArgumentNullException.ThrowIfNull(choiceContext);
            ArgumentNullException.ThrowIfNull(cardPlay);

            var combatState = card.CombatState;
            var suppressOriginal = combatState != null &&
                                   await BeforeCardOnPlay(new(combatState, choiceContext, cardPlay));
            var originalOnPlayRan = false;
            if (!suppressOriginal)
            {
                await CardOnPlay(card, choiceContext, cardPlay);
                originalOnPlayRan = true;
            }

            combatState = card.CombatState;
            if (combatState == null)
                return;

            await AfterCardOnPlay(new(combatState, choiceContext, cardPlay, originalOnPlayRan));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Runs the before-play hooks and returns whether the card's own <c>OnPlay</c> method should be skipped.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         运行打出前置钩子，并返回是否应跳过卡牌自身的 <c>OnPlay</c> 方法。
        ///     </para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">Before-play context passed to each active listener.</para>
        ///     <para xml:lang="zh-CN">传递给每个活动监听器的打出前置上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A task whose result is <see langword="true" /> if any listener requested suppressing the card's own
        ///         <c>OnPlay</c> method; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         异步任务，若有任一监听器请求跳过卡牌自身的 <c>OnPlay</c> 方法则结果为 <see langword="true" />，
        ///         否则为 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static async Task<bool> BeforeCardOnPlay(BeforeCardOnPlayContext context)
        {
            var suppressOriginal = false;
            // ReSharper disable once LoopCanBeConvertedToQuery
            foreach (var entry in IterateListeners(context.CombatState))
                suppressOriginal |= await BeforeCardOnPlay(context, entry);

            return suppressOriginal;
        }

        private static async Task<bool> BeforeCardOnPlay(BeforeCardOnPlayContext context, ListenerEntry entry)
        {
            if (entry.Model == null)
                return await entry.Listener.BeforeCardOnPlay(context);

            context.ChoiceContext.PushModel(entry.Model);
            try
            {
                var suppressOriginal = await entry.Listener.BeforeCardOnPlay(context);
                entry.Model.InvokeExecutionFinished();
                return suppressOriginal;
            }
            finally
            {
                context.ChoiceContext.PopModel(entry.Model);
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Runs the after-play hooks.</para>
        ///     <para xml:lang="zh-CN">运行打出后置钩子。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">After-play context passed to each active listener.</para>
        ///     <para xml:lang="zh-CN">传递给每个活动监听器的打出后置上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task that completes after every active listener finishes.</para>
        ///     <para xml:lang="zh-CN">在所有活动监听器执行完成后结束的任务。</para>
        /// </returns>
        public static async Task AfterCardOnPlay(AfterCardOnPlayContext context)
        {
            foreach (var entry in IterateListeners(context.CombatState))
            {
                if (entry.Model == null)
                {
                    await entry.Listener.AfterCardOnPlay(context);
                    continue;
                }

                context.ChoiceContext.PushModel(entry.Model);
                try
                {
                    await entry.Listener.AfterCardOnPlay(context);
                    entry.Model.InvokeExecutionFinished();
                }
                finally
                {
                    context.ChoiceContext.PopModel(entry.Model);
                }
            }
        }

        private static IEnumerable<ListenerEntry> IterateListeners(CombatStateLike combatState)
        {
            return ModelHookListenerDispatcher.FromCombat(
                combatState,
                GlobalListeners).Select(entry => new ListenerEntry(entry.Listener, entry.Model));
        }

        private static CardOnPlayDelegate CreateCardOnPlayDelegate()
        {
            var method = typeof(CardModel).GetMethod(
                "OnPlay",
                BindingFlags.Instance | BindingFlags.NonPublic,
                null,
                [typeof(PlayerChoiceContext), typeof(CardPlay)],
                null);
            return method?.CreateDelegate<CardOnPlayDelegate>() ??
                   throw new MissingMethodException(typeof(CardModel).FullName, "OnPlay");
        }

        private delegate Task CardOnPlayDelegate(
            CardModel card,
            PlayerChoiceContext choiceContext,
            CardPlay cardPlay);

        private readonly record struct ListenerEntry(ICardOnPlayHookListener Listener, AbstractModel? Model);
    }
}

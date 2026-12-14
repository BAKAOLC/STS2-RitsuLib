using CombatStateLike = MegaCrit.Sts2.Core.Combat.ICombatState;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
#if STS2_AT_LEAST_0_113_0
using MegaCrit.Sts2.Core.Hooks;
#endif
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Models.Capabilities;

namespace STS2RitsuLib.Combat.AttackHits
{
    /// <summary>
    ///     <para xml:lang="en">Dispatches per-hit attack hooks to game hook listeners and attached model capabilities.</para>
    ///     <para xml:lang="zh-CN">将每次攻击命中钩子分发给游戏钩子监听器和附加的模型能力。</para>
    /// </summary>
    public static class AttackHitHook
    {
#if STS2_AT_LEAST_0_108_0
        /// <summary>
        ///     <para xml:lang="en">
        ///         Executes damage for a single hit of an <see cref="AttackCommand" /> while dispatching before-hit
        ///         and after-hit hooks.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         执行 <see cref="AttackCommand" /> 单次命中的伤害结算，并在前后分发前置与后置命中钩子。
        ///     </para>
        /// </summary>
        /// <param name="choiceContext">
        ///     <para xml:lang="en">The player choice context used while executing the damage command and hooks.</para>
        ///     <para xml:lang="zh-CN">执行伤害命令与命中钩子时使用的玩家选择上下文。</para>
        /// </param>
        /// <param name="targets">
        ///     <para xml:lang="en">The creatures targeted by this hit.</para>
        ///     <para xml:lang="zh-CN">此次命中的目标生物列表。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">The base damage amount for this hit.</para>
        ///     <para xml:lang="zh-CN">此次命中的基础伤害值。</para>
        /// </param>
        /// <param name="props">
        ///     <para xml:lang="en">The damage value properties applied to this hit.</para>
        ///     <para xml:lang="zh-CN">应用于此次命中的伤害值属性。</para>
        /// </param>
        /// <param name="dealer">
        ///     <para xml:lang="en">The creature dealing the damage, or <see langword="null" /> if none.</para>
        ///     <para xml:lang="zh-CN">造成伤害的生物；若无则为 <see langword="null" />。</para>
        /// </param>
        /// <param name="cardSource">
        ///     <para xml:lang="en">The card that originated the attack, or <see langword="null" /> if not card-sourced.</para>
        ///     <para xml:lang="zh-CN">发起此次攻击的卡牌；若非卡牌来源则为 <see langword="null" />。</para>
        /// </param>
        /// <param name="cardPlay">
        ///     <para xml:lang="en">The active card play associated with the attack, or <see langword="null" /> if unavailable.</para>
        ///     <para xml:lang="zh-CN">与此次攻击关联的卡牌打出上下文；若不可用则为 <see langword="null" />。</para>
        /// </param>
        /// <param name="attack">
        ///     <para xml:lang="en">The owning <see cref="AttackCommand" /> currently executing.</para>
        ///     <para xml:lang="zh-CN">当前正在执行的所属 <see cref="AttackCommand" />。</para>
        /// </param>
        /// <param name="hitIndex">
        ///     <para xml:lang="en">The zero-based index of this hit within the attack.</para>
        ///     <para xml:lang="zh-CN">此次命中在攻击中从零开始的索引。</para>
        /// </param>
        /// <param name="totalHitCount">
        ///     <para xml:lang="en">The total hit count used by the attack loop.</para>
        ///     <para xml:lang="zh-CN">攻击循环使用的总命中次数。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A task that resolves to the resulting <see cref="DamageResult" /> sequence for this hit.
        ///     </para>
        ///     <para xml:lang="zh-CN">解析为此次命中产生的 <see cref="DamageResult" /> 序列的任务。</para>
        /// </returns>
#else
        /// <summary>
        ///     <para xml:lang="en">
        ///         Executes damage for a single hit of an <see cref="AttackCommand" /> while dispatching before-hit
        ///         and after-hit hooks.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         执行 <see cref="AttackCommand" /> 单次命中的伤害结算，并在前后分发前置与后置命中钩子。
        ///     </para>
        /// </summary>
        /// <param name="choiceContext">
        ///     <para xml:lang="en">The player choice context used while executing the damage command and hooks.</para>
        ///     <para xml:lang="zh-CN">执行伤害命令与命中钩子时使用的玩家选择上下文。</para>
        /// </param>
        /// <param name="targets">
        ///     <para xml:lang="en">The creatures targeted by this hit.</para>
        ///     <para xml:lang="zh-CN">此次命中的目标生物列表。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">The base damage amount for this hit.</para>
        ///     <para xml:lang="zh-CN">此次命中的基础伤害值。</para>
        /// </param>
        /// <param name="props">
        ///     <para xml:lang="en">The damage value properties applied to this hit.</para>
        ///     <para xml:lang="zh-CN">应用于此次命中的伤害值属性。</para>
        /// </param>
        /// <param name="dealer">
        ///     <para xml:lang="en">The creature dealing the damage, or <see langword="null" /> if none.</para>
        ///     <para xml:lang="zh-CN">造成伤害的生物；若无则为 <see langword="null" />。</para>
        /// </param>
        /// <param name="cardSource">
        ///     <para xml:lang="en">The card that originated the attack, or <see langword="null" /> if not card-sourced.</para>
        ///     <para xml:lang="zh-CN">发起此次攻击的卡牌；若非卡牌来源则为 <see langword="null" />。</para>
        /// </param>
        /// <param name="attack">
        ///     <para xml:lang="en">The owning <see cref="AttackCommand" /> currently executing.</para>
        ///     <para xml:lang="zh-CN">当前正在执行的所属 <see cref="AttackCommand" />。</para>
        /// </param>
        /// <param name="hitIndex">
        ///     <para xml:lang="en">The zero-based index of this hit within the attack.</para>
        ///     <para xml:lang="zh-CN">此次命中在攻击中从零开始的索引。</para>
        /// </param>
        /// <param name="totalHitCount">
        ///     <para xml:lang="en">The total hit count used by the attack loop.</para>
        ///     <para xml:lang="zh-CN">攻击循环使用的总命中次数。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A task that resolves to the resulting <see cref="DamageResult" /> sequence for this hit.
        ///     </para>
        ///     <para xml:lang="zh-CN">解析为此次命中产生的 <see cref="DamageResult" /> 序列的任务。</para>
        /// </returns>
#endif
        public static Task<IEnumerable<DamageResult>> DamageWithAttackHitHooks(
            PlayerChoiceContext choiceContext,
            IEnumerable<Creature> targets,
            decimal amount,
            ValueProp props,
            Creature? dealer,
            CardModel? cardSource,
#if STS2_AT_LEAST_0_108_0
            CardPlay? cardPlay,
#endif
            AttackCommand attack,
            int hitIndex,
            decimal totalHitCount)
        {
#if STS2_AT_LEAST_0_113_0
            return DamageWithAttackHitHooks(
                choiceContext, targets.Select(static target => new DamageTargetData(target)), amount, props, dealer,
                cardSource, cardPlay,
                ModifyDamageHookType.All, attack, hitIndex, totalHitCount);
        }

        internal static Task<IEnumerable<DamageResult>> DamageWithAttackHitHooks(
            PlayerChoiceContext choiceContext,
            IEnumerable<DamageTargetData> targets,
            decimal amount,
            ValueProp props,
            Creature? dealer,
            CardModel? cardSource,
            CardPlay? cardPlay,
            ModifyDamageHookType modifyDamageHookType,
            AttackCommand attack,
            int hitIndex,
            decimal totalHitCount)
        {
#endif
#if STS2_AT_LEAST_0_113_0
            var targetData = targets as IReadOnlyList<DamageTargetData> ?? [.. targets];
            IReadOnlyList<Creature> targetList = [.. targetData.Select(static data => data.target)];
#else
            var targetList = targets as IReadOnlyList<Creature> ?? [.. targets];
#endif
            var context = TryCreateContext(
                choiceContext,
                targetList,
                amount,
                props,
                dealer,
                cardSource,
#if STS2_AT_LEAST_0_108_0
                cardPlay,
#endif
                attack,
                hitIndex,
                totalHitCount);
            return context == null
#if STS2_AT_LEAST_0_113_0
                ? CreatureCmd.Damage(choiceContext, targetData, amount, props, dealer, cardSource, cardPlay,
                    modifyDamageHookType)
                : DamageAndAfterAttackHit(context, modifyDamageHookType, targetData);
#elif STS2_AT_LEAST_0_108_0
                ? CreatureCmd.Damage(choiceContext, targetList, amount, props, dealer, cardSource, cardPlay)
                : DamageAndAfterAttackHit(context);
#else
                ? CreatureCmd.Damage(choiceContext, targetList, amount, props, dealer, cardSource)
                : DamageAndAfterAttackHit(context);
#endif
        }

#if STS2_AT_LEAST_0_113_0
        private static IEnumerable<DamageTargetData> RetargetDamage(
            IReadOnlyList<Creature> targets,
            IReadOnlyList<DamageTargetData> originalTargets)
        {
            for (var index = 0; index < targets.Count; index++)
            {
                var target = targets[index];
                var data = originalTargets.Count == 0
                    ? new(target)
                    : originalTargets[Math.Min(index, originalTargets.Count - 1)];
                if (!ReferenceEquals(data.target, target))
                    foreach (var original in originalTargets)
                        if (ReferenceEquals(original.target, target))
                        {
                            data = original;
                            break;
                        }

                yield return data with { target = target };
            }
        }
#endif

        private static async Task<IEnumerable<DamageResult>> DamageAndAfterAttackHit(
            AttackHitContext context
#if STS2_AT_LEAST_0_113_0
            , ModifyDamageHookType modifyDamageHookType, IReadOnlyList<DamageTargetData> targetData
#endif
        )
        {
            await BeforeAttackHit(context);

#if STS2_AT_LEAST_0_108_0
            var results = (await CreatureCmd.Damage(
                context.ChoiceContext,
#if STS2_AT_LEAST_0_113_0
                RetargetDamage(context.Targets, targetData),
#else
                context.Targets,
#endif
                context.Damage,
                context.DamageProps,
                context.Dealer,
                context.CardSource,
                context.CardPlay
#if STS2_AT_LEAST_0_113_0
                , modifyDamageHookType
#endif
            )).ToArray();
#else
            var results = (await CreatureCmd.Damage(
                context.ChoiceContext,
                context.Targets,
                context.Damage,
                context.DamageProps,
                context.Dealer,
                context.CardSource)).ToArray();
#endif

            context.SetResults(results);
            await AfterAttackHit(context);
            return results;
        }

        /// <summary>
        ///     <para xml:lang="en">Dispatches before-hit hooks for the specified attack hit context.</para>
        ///     <para xml:lang="zh-CN">为指定的攻击命中上下文分发前置命中钩子。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The mutable context describing the pending attack hit.</para>
        ///     <para xml:lang="zh-CN">描述待结算攻击命中的可变上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task that completes when all before-hit listeners finish.</para>
        ///     <para xml:lang="zh-CN">在所有前置命中监听器执行完成时完成的任务。</para>
        /// </returns>
        public static async Task BeforeAttackHit(AttackHitContext context)
        {
            foreach (var entry in IterateListeners(context.CombatState, context.Attack.ModelSource, context.CardSource))
                await Invoke(context, entry, static (listener, ctx) => listener.BeforeAttackHit(ctx));
        }

        /// <summary>
        ///     <para xml:lang="en">Dispatches after-hit hooks for the specified attack hit context.</para>
        ///     <para xml:lang="zh-CN">为指定的攻击命中上下文分发后置命中钩子。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The context describing the resolved attack hit and its damage results.</para>
        ///     <para xml:lang="zh-CN">描述已结算攻击命中及其伤害结果的上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task that completes when all after-hit listeners finish.</para>
        ///     <para xml:lang="zh-CN">在所有后置命中监听器执行完成时完成的任务。</para>
        /// </returns>
        public static async Task AfterAttackHit(AttackHitContext context)
        {
            foreach (var entry in IterateListeners(context.CombatState, context.Attack.ModelSource, context.CardSource))
                await Invoke(context, entry, static (listener, ctx) => listener.AfterAttackHit(ctx));
        }

        private static async Task Invoke(
            AttackHitContext context,
            ModelHookListener<IAttackHitHookListener> entry,
            Func<IAttackHitHookListener, AttackHitContext, Task> callback)
        {
            if (entry.Model == null)
            {
                await callback(entry.Listener, context);
                return;
            }

            context.ChoiceContext.PushModel(entry.Model);
            try
            {
                await callback(entry.Listener, context);
                entry.Model.InvokeExecutionFinished();
            }
            finally
            {
                context.ChoiceContext.PopModel(entry.Model);
            }
        }

        private static IEnumerable<ModelHookListener<IAttackHitHookListener>> IterateListeners(
            CombatStateLike combatState,
            params AbstractModel?[] extraModels)
        {
            return ModelHookListenerDispatcher.FromCombat<IAttackHitHookListener>(combatState, extraModels);
        }

        private static AttackHitContext? TryCreateContext(
            PlayerChoiceContext choiceContext,
            IReadOnlyList<Creature> targets,
            decimal amount,
            ValueProp props,
            Creature? dealer,
            CardModel? cardSource,
#if STS2_AT_LEAST_0_108_0
            CardPlay? cardPlay,
#endif
            AttackCommand attack,
            int hitIndex,
            decimal totalHitCount)
        {
            var combatState = attack?.Attacker?.CombatState;
            if (attack == null || combatState == null)
                return null;

            return new(
                combatState,
                choiceContext,
                attack,
                targets,
                hitIndex,
                totalHitCount,
                amount,
                props,
                dealer,
                cardSource
#if STS2_AT_LEAST_0_108_0
                ,
                cardPlay
#endif
            );
        }
    }
}

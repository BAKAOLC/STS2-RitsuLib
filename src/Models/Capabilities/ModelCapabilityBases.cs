using System.Text.Json.Nodes;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using STS2RitsuLib.Cards;

namespace STS2RitsuLib.Models.Capabilities
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Typed model capability base that opts into the owning model's vanilla hook listener stream when that owner
    ///         participates in vanilla hooks.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         当所属模型参与游戏原版钩子时，自动加入所属模型原版钩子监听器流的类型化模型能力基类。
    ///     </para>
    /// </summary>
    /// <typeparam name="TModel">
    ///     <para xml:lang="en">The model type this capability can attach to.</para>
    ///     <para xml:lang="zh-CN">此能力可附加的模型类型。</para>
    /// </typeparam>
    public abstract class OwnerHookCapability<TModel> : ModelCapability<TModel>, IModelCapabilityHookListener
        where TModel : AbstractModel
    {
        /// <inheritdoc />
        public virtual bool ShouldReceiveOwnerHooks => true;

        /// <inheritdoc />
        public virtual int OwnerHookOrder => 0;
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Capability base for card-owned behavior, lifecycle callbacks, and capability-owned card dynamic
    ///         variables.
    ///     </para>
    ///     <para xml:lang="zh-CN">用于所属卡牌行为、生命周期回调及能力自有卡牌动态变量的能力基类。</para>
    /// </summary>
    public abstract class CardCapability : OwnerHookCapability<CardModel>
    {
        /// <summary>
        ///     <para xml:lang="en">Called after the owning card's vanilla upgrade body has run.</para>
        ///     <para xml:lang="zh-CN">所属卡牌的原版升级主体执行后调用。</para>
        /// </summary>
        /// <remarks>
        ///     <para xml:lang="en">Also runs for each silent upgrade replayed during a downgrade on STS2 0.114 or later.</para>
        ///     <para xml:lang="zh-CN">在 STS2 0.114 及之后版本的降级过程中，每次静默重放升级时也会调用。</para>
        /// </remarks>
        /// <param name="card">
        ///     <para xml:lang="en">The owning card that was upgraded.</para>
        ///     <para xml:lang="zh-CN">已升级的所属卡牌。</para>
        /// </param>
        protected virtual void OnOwnerCardUpgraded(CardModel card)
        {
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Called after the owning card finalizes upgrade highlights and capability dynamic variables finish
        ///         upgrade finalization.
        ///     </para>
        ///     <para xml:lang="zh-CN">所属卡牌完成升级高亮收尾且能力动态变量完成升级定稿后调用。</para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">The owning card whose upgrade was finalized.</para>
        ///     <para xml:lang="zh-CN">已完成升级收尾的所属卡牌。</para>
        /// </param>
        protected virtual void OnOwnerCardUpgradeFinalized(CardModel card)
        {
        }

        /// <summary>
        ///     <para xml:lang="en">Called after the owning card's vanilla downgrade hook has run.</para>
        ///     <para xml:lang="zh-CN">所属卡牌的原版降级钩子执行后调用。</para>
        /// </summary>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         On STS2 0.114 or later, capability dynamic variables reset to their canonical definitions before the
        ///         remaining upgrades are replayed. This callback observes the final upgrade level and rebuilt variables.
        ///         Other capability state is not reset automatically.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在 STS2 0.114 及之后版本中，能力动态变量会先重置为规范定义，再重放保留的升级。
        ///         此回调观察到最终升级等级和重建后的变量；能力的其他状态不会自动重置。
        ///     </para>
        /// </remarks>
        /// <param name="card">
        ///     <para xml:lang="en">The owning card that was downgraded.</para>
        ///     <para xml:lang="zh-CN">已降级的所属卡牌。</para>
        /// </param>
        protected virtual void OnOwnerCardDowngraded(CardModel card)
        {
        }

        /// <summary>
        ///     <para xml:lang="en">Called after the owning card has been transformed away into another card.</para>
        ///     <para xml:lang="zh-CN">所属卡牌被转化为其他卡牌后调用。</para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">The owning card that was transformed from.</para>
        ///     <para xml:lang="zh-CN">被转化替换的所属卡牌。</para>
        /// </param>
        protected virtual void OnOwnerCardTransformedFrom(CardModel card)
        {
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Called after the owning card has been created or adopted as the result of a transformation.
        ///     </para>
        ///     <para xml:lang="zh-CN">所属卡牌作为转化结果生成并接入后调用。</para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">The owning card produced by the transformation.</para>
        ///     <para xml:lang="zh-CN">转化产生的所属卡牌。</para>
        /// </param>
        protected virtual void OnOwnerCardTransformedTo(CardModel card)
        {
        }

        internal void NotifyOwnerCardUpgraded(CardModel card)
        {
            OnOwnerCardUpgraded(card);
        }

        internal void NotifyOwnerCardUpgradeFinalized(CardModel card)
        {
            OnOwnerCardUpgradeFinalized(card);
        }

        internal void NotifyOwnerCardDowngraded(CardModel card)
        {
            OnOwnerCardDowngraded(card);
        }

        internal void NotifyOwnerCardTransformedFrom(CardModel card)
        {
            OnOwnerCardTransformedFrom(card);
        }

        internal void NotifyOwnerCardTransformedTo(CardModel card)
        {
            OnOwnerCardTransformedTo(card);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Card model base class with a protected <see cref="BuildDefaultCapabilities" /> hook for seeding default
    ///         capabilities.
    ///     </para>
    ///     <para xml:lang="zh-CN">带有受保护 <see cref="BuildDefaultCapabilities" /> 钩子以声明默认能力的卡牌基类。</para>
    /// </summary>
    public abstract class CapabilityCardModel : CardModel, IModelCapabilitySource
    {
        /// <summary>
        ///     <para xml:lang="en">Initializes a card model with default-capability support.</para>
        ///     <para xml:lang="zh-CN">初始化支持默认能力的卡牌模型。</para>
        /// </summary>
        /// <param name="canonicalEnergyCost">
        ///     <para xml:lang="en">Base energy cost of the card.</para>
        ///     <para xml:lang="zh-CN">卡牌的基础能量费用。</para>
        /// </param>
        /// <param name="type">
        ///     <para xml:lang="en">Card type classification.</para>
        ///     <para xml:lang="zh-CN">卡牌类型。</para>
        /// </param>
        /// <param name="rarity">
        ///     <para xml:lang="en">Card rarity tier.</para>
        ///     <para xml:lang="zh-CN">卡牌稀有度。</para>
        /// </param>
        /// <param name="targetType">
        ///     <para xml:lang="en">Targeting behavior when the card is played.</para>
        ///     <para xml:lang="zh-CN">打出卡牌时的目标选择方式。</para>
        /// </param>
        /// <param name="shouldShowInCardLibrary">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to list the card in the card library; otherwise <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时将此卡牌显示在卡牌库中；否则为 <see langword="false" />。
        ///     </para>
        /// </param>
        protected CapabilityCardModel(
            int canonicalEnergyCost,
            CardType type,
            CardRarity rarity,
            TargetType targetType,
            bool shouldShowInCardLibrary = true)
            : base(canonicalEnergyCost, type, rarity, targetType, shouldShowInCardLibrary)
        {
        }

        void IModelCapabilitySource.BuildDefaultCapabilities(ModelCapabilityList capabilities)
        {
            BuildDefaultCapabilities(capabilities);
        }

        /// <summary>
        ///     <para xml:lang="en">Adds this card's own default capabilities to <paramref name="capabilities" />.</para>
        ///     <para xml:lang="zh-CN">将此卡牌自身的默认能力添加到 <paramref name="capabilities" />。</para>
        /// </summary>
        /// <param name="capabilities">
        ///     <para xml:lang="en">Mutable default-capability list for this card instance.</para>
        ///     <para xml:lang="zh-CN">此卡牌实例的可变默认能力列表。</para>
        /// </param>
        protected virtual void BuildDefaultCapabilities(ModelCapabilityList capabilities)
        {
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Capability base for relic-owned behavior.</para>
    ///     <para xml:lang="zh-CN">用于所属遗物行为的能力基类。</para>
    /// </summary>
    public abstract class RelicCapability : OwnerHookCapability<RelicModel>;

    /// <summary>
    ///     <para xml:lang="en">Capability base for potion-owned behavior.</para>
    ///     <para xml:lang="zh-CN">用于所属药水行为的能力基类。</para>
    /// </summary>
    public abstract class PotionCapability : OwnerHookCapability<PotionModel>;

    /// <summary>
    ///     <para xml:lang="en">Capability base for power-owned behavior.</para>
    ///     <para xml:lang="zh-CN">用于所属能力（<see cref="PowerModel" />）行为的能力基类。</para>
    /// </summary>
    public abstract class PowerCapability : OwnerHookCapability<PowerModel>;

    /// <summary>
    ///     <para xml:lang="en">Context passed after the owning orb's passive effect has triggered.</para>
    ///     <para xml:lang="zh-CN">所属充能球被动效果触发后传入的上下文。</para>
    /// </summary>
    /// <param name="Orb">
    ///     <para xml:lang="en">The orb whose passive effect triggered.</para>
    ///     <para xml:lang="zh-CN">触发被动效果的充能球。</para>
    /// </param>
    /// <param name="ChoiceContext">
    ///     <para xml:lang="en">Active player choice context for the triggering action.</para>
    ///     <para xml:lang="zh-CN">此次触发动作对应的玩家选择上下文。</para>
    /// </param>
    /// <param name="Target">
    ///     <para xml:lang="en">
    ///         Target creature of the passive effect, or <see langword="null" /> if none was targeted.
    ///     </para>
    ///     <para xml:lang="zh-CN">被动效果的目标生物；无特定目标时为 <see langword="null" />。</para>
    /// </param>
    public readonly record struct OrbPassiveTriggerContext(
        OrbModel Orb,
        PlayerChoiceContext ChoiceContext,
        Creature? Target);

    /// <summary>
    ///     <para xml:lang="en">Context passed after the owning orb's before-turn-end trigger method has run.</para>
    ///     <para xml:lang="zh-CN">所属充能球的回合结束前触发方法运行后传入的上下文。</para>
    /// </summary>
    /// <param name="Orb">
    ///     <para xml:lang="en">The orb whose before-turn-end trigger ran.</para>
    ///     <para xml:lang="zh-CN">执行回合结束前触发方法的充能球。</para>
    /// </param>
    /// <param name="ChoiceContext">
    ///     <para xml:lang="en">Active player choice context for the turn-end sequence.</para>
    ///     <para xml:lang="zh-CN">回合结束流程对应的玩家选择上下文。</para>
    /// </param>
    public readonly record struct OrbBeforeTurnEndTriggerContext(
        OrbModel Orb,
        PlayerChoiceContext ChoiceContext);

    /// <summary>
    ///     <para xml:lang="en">Context passed after the owning orb's after-turn-start trigger method has run.</para>
    ///     <para xml:lang="zh-CN">所属充能球的回合开始后触发方法运行后传入的上下文。</para>
    /// </summary>
    /// <param name="Orb">
    ///     <para xml:lang="en">The orb whose after-turn-start trigger ran.</para>
    ///     <para xml:lang="zh-CN">执行回合开始后触发方法的充能球。</para>
    /// </param>
    /// <param name="ChoiceContext">
    ///     <para xml:lang="en">Active player choice context for the turn-start sequence.</para>
    ///     <para xml:lang="zh-CN">回合开始流程对应的玩家选择上下文。</para>
    /// </param>
    public readonly record struct OrbAfterTurnStartTriggerContext(
        OrbModel Orb,
        PlayerChoiceContext ChoiceContext);

    /// <summary>
    ///     <para xml:lang="en">Context passed after the owning orb has been evoked.</para>
    ///     <para xml:lang="zh-CN">所属充能球被激发后传入的上下文。</para>
    /// </summary>
    /// <param name="Orb">
    ///     <para xml:lang="en">The orb that was evoked.</para>
    ///     <para xml:lang="zh-CN">被激发的充能球。</para>
    /// </param>
    /// <param name="ChoiceContext">
    ///     <para xml:lang="en">Active player choice context for the evoke action.</para>
    ///     <para xml:lang="zh-CN">激发动作对应的玩家选择上下文。</para>
    /// </param>
    /// <param name="Targets">
    ///     <para xml:lang="en">Creatures targeted by the orb's evoke effect.</para>
    ///     <para xml:lang="zh-CN">充能球激发效果锁定的目标生物列表。</para>
    /// </param>
    public readonly record struct OrbEvokeContext(
        OrbModel Orb,
        PlayerChoiceContext ChoiceContext,
        IReadOnlyList<Creature> Targets);

    /// <summary>
    ///     <para xml:lang="en">Capability base for orb-owned behavior and orb trigger lifecycle callbacks.</para>
    ///     <para xml:lang="zh-CN">用于所属充能球行为及充能球触发回调的能力基类。</para>
    /// </summary>
    public abstract class OrbCapability : OwnerHookCapability<OrbModel>
    {
        internal Task NotifyOwnerOrbPassiveTriggered(OrbPassiveTriggerContext context)
        {
            return OnOwnerOrbPassiveTriggered(context);
        }

        internal Task NotifyOwnerOrbEvoked(OrbEvokeContext context)
        {
            return OnOwnerOrbEvoked(context);
        }

        internal Task NotifyOwnerOrbBeforeTurnEndTriggered(OrbBeforeTurnEndTriggerContext context)
        {
            return OnOwnerOrbBeforeTurnEndTriggered(context);
        }

        internal Task NotifyOwnerOrbAfterTurnStartTriggered(OrbAfterTurnStartTriggerContext context)
        {
            return OnOwnerOrbAfterTurnStartTriggered(context);
        }

        /// <summary>
        ///     <para xml:lang="en">Called after this capability's owning orb passive effect has triggered.</para>
        ///     <para xml:lang="zh-CN">此能力所属充能球被动效果触发后调用。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">Context describing the orb, choice context, and optional target.</para>
        ///     <para xml:lang="zh-CN">描述充能球、选择上下文及可选目标的上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task representing the asynchronous callback operation.</para>
        ///     <para xml:lang="zh-CN">表示异步回调操作的任务。</para>
        /// </returns>
        protected virtual Task OnOwnerOrbPassiveTriggered(OrbPassiveTriggerContext context)
        {
            return Task.CompletedTask;
        }

        /// <summary>
        ///     <para xml:lang="en">Called after this capability's owning orb has been evoked.</para>
        ///     <para xml:lang="zh-CN">此能力所属充能球被激发后调用。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">Context describing the evoked orb, choice context, and targets.</para>
        ///     <para xml:lang="zh-CN">描述被激发充能球、选择上下文及目标的上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task representing the asynchronous callback operation.</para>
        ///     <para xml:lang="zh-CN">表示异步回调操作的任务。</para>
        /// </returns>
        protected virtual Task OnOwnerOrbEvoked(OrbEvokeContext context)
        {
            return Task.CompletedTask;
        }

        /// <summary>
        ///     <para xml:lang="en">Called after this capability's owning orb before-turn-end trigger method has run.</para>
        ///     <para xml:lang="zh-CN">此能力所属充能球的回合结束前触发方法运行后调用。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">Context describing the orb and active choice context.</para>
        ///     <para xml:lang="zh-CN">描述充能球与当前选择上下文的上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task representing the asynchronous callback operation.</para>
        ///     <para xml:lang="zh-CN">表示异步回调操作的任务。</para>
        /// </returns>
        protected virtual Task OnOwnerOrbBeforeTurnEndTriggered(OrbBeforeTurnEndTriggerContext context)
        {
            return Task.CompletedTask;
        }

        /// <summary>
        ///     <para xml:lang="en">Called after this capability's owning orb after-turn-start trigger method has run.</para>
        ///     <para xml:lang="zh-CN">此能力所属充能球的回合开始后触发方法运行后调用。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">Context describing the orb and active choice context.</para>
        ///     <para xml:lang="zh-CN">描述充能球与当前选择上下文的上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task representing the asynchronous callback operation.</para>
        ///     <para xml:lang="zh-CN">表示异步回调操作的任务。</para>
        /// </returns>
        protected virtual Task OnOwnerOrbAfterTurnStartTriggered(OrbAfterTurnStartTriggerContext context)
        {
            return Task.CompletedTask;
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Capability base for enchantment-owned behavior.</para>
    ///     <para xml:lang="zh-CN">用于所属附魔行为的能力基类。</para>
    /// </summary>
    public abstract class EnchantmentCapability : OwnerHookCapability<EnchantmentModel>;

    /// <summary>
    ///     <para xml:lang="en">Capability base for affliction-owned behavior.</para>
    ///     <para xml:lang="zh-CN">用于所属苦痛行为的能力基类。</para>
    /// </summary>
    public abstract class AfflictionCapability : OwnerHookCapability<AfflictionModel>;

    /// <summary>
    ///     <para xml:lang="en">Capability base for monster-owned behavior.</para>
    ///     <para xml:lang="zh-CN">用于所属怪物行为的能力基类。</para>
    /// </summary>
    public abstract class MonsterCapability : OwnerHookCapability<MonsterModel>;

    /// <summary>
    ///     <para xml:lang="en">Capability base for character-owned state and display capabilities.</para>
    ///     <para xml:lang="zh-CN">用于所属角色状态与显示行为的能力基类。</para>
    /// </summary>
    public abstract class CharacterCapability : ModelCapability<CharacterModel>;

    /// <summary>
    ///     <para xml:lang="en">Card capability base that intercepts and responds to plays of its owning card.</para>
    ///     <para xml:lang="zh-CN">拦截并响应所属卡牌打出事件的卡牌能力基类。</para>
    /// </summary>
    public abstract class CardPlayCapability : CardCapability, ICardOnPlayHookListener
    {
        /// <inheritdoc />
        public Task<bool> BeforeCardOnPlay(BeforeCardOnPlayContext context)
        {
            return ShouldHandleCardPlay(context.CardPlay)
                ? BeforeOwnerCardOnPlay(context.ChoiceContext, context.CardPlay)
                : Task.FromResult(false);
        }

        /// <inheritdoc />
        public Task AfterCardOnPlay(AfterCardOnPlayContext context)
        {
            return NotifyOwnerCardPlayed(context.ChoiceContext, context.CardPlay, context.OriginalOnPlayRan);
        }

        internal Task NotifyOwnerCardPlayed(
            PlayerChoiceContext choiceContext,
            CardPlay cardPlay,
            bool originalOnPlayRan = true)
        {
            return ShouldHandleCardPlay(cardPlay)
                ? OnOwnerCardPlayed(choiceContext, cardPlay, originalOnPlayRan)
                : Task.CompletedTask;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Determines whether this capability should handle <paramref name="cardPlay" />. Defaults to checking
        ///         whether <paramref name="cardPlay" /> is for <see cref="ModelCapability{TModel}.Owner" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         判定此能力是否应处理 <paramref name="cardPlay" />。默认检查 <paramref name="cardPlay" /> 对应的卡牌是否为
        ///         <see cref="ModelCapability{TModel}.Owner" />。
        ///     </para>
        /// </summary>
        /// <param name="cardPlay">
        ///     <para xml:lang="en">The card play event currently being evaluated.</para>
        ///     <para xml:lang="zh-CN">当前正在评估的出牌事件。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if this capability should run its play hooks for <paramref name="cardPlay" />;
        ///         otherwise <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若此能力应对 <paramref name="cardPlay" /> 执行出牌钩子则返回 <see langword="true" />；否则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        protected virtual bool ShouldHandleCardPlay(CardPlay cardPlay)
        {
            return Owner != null && ReferenceEquals(cardPlay.Card, Owner);
        }

        /// <summary>
        ///     <para xml:lang="en">Called after the owning card's <c>OnPlay</c> body completes.</para>
        ///     <para xml:lang="zh-CN">所属卡牌的 <c>OnPlay</c> 主体完成后调用。</para>
        /// </summary>
        /// <param name="choiceContext">
        ///     <para xml:lang="en">Active player choice context for the card play.</para>
        ///     <para xml:lang="zh-CN">此次出牌对应的玩家选择上下文。</para>
        /// </param>
        /// <param name="cardPlay">
        ///     <para xml:lang="en">Details of the completed card play.</para>
        ///     <para xml:lang="zh-CN">已完成出牌事件的详细信息。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task representing the asynchronous post-play effect.</para>
        ///     <para xml:lang="zh-CN">表示异步出牌后效果的任务。</para>
        /// </returns>
        protected abstract Task OnOwnerCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay);

        /// <summary>
        ///     <para xml:lang="en">
        ///         Called after the point where the owning card's <c>OnPlay</c> body would run. By default, delegates to
        ///         <see cref="OnOwnerCardPlayed(PlayerChoiceContext, CardPlay)" /> only when
        ///         <paramref name="originalOnPlayRan" /> is <see langword="true" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在所属卡牌的 <c>OnPlay</c> 主体原本应运行的位置之后调用。默认仅当
        ///         <paramref name="originalOnPlayRan" /> 为 <see langword="true" /> 时委托给
        ///         <see cref="OnOwnerCardPlayed(PlayerChoiceContext, CardPlay)" />。
        ///     </para>
        /// </summary>
        /// <param name="choiceContext">
        ///     <para xml:lang="en">Active player choice context for the card play.</para>
        ///     <para xml:lang="zh-CN">此次出牌对应的玩家选择上下文。</para>
        /// </param>
        /// <param name="cardPlay">
        ///     <para xml:lang="en">Details of the card play.</para>
        ///     <para xml:lang="zh-CN">出牌事件的详细信息。</para>
        /// </param>
        /// <param name="originalOnPlayRan">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the card's original <c>OnPlay</c> body executed; <see langword="false" />
        ///         if it was suppressed.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若卡牌原始 <c>OnPlay</c> 主体已执行则为 <see langword="true" />；若被阻止执行则为
        ///         <see langword="false" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task representing the asynchronous post-play effect.</para>
        ///     <para xml:lang="zh-CN">表示异步出牌后效果的任务。</para>
        /// </returns>
        protected virtual Task OnOwnerCardPlayed(
            PlayerChoiceContext choiceContext,
            CardPlay cardPlay,
            bool originalOnPlayRan)
        {
            return originalOnPlayRan
                ? OnOwnerCardPlayed(choiceContext, cardPlay)
                : Task.CompletedTask;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Runs before the owning card's <c>OnPlay</c> body. Return <see langword="true" /> to suppress the
        ///         original body.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在所属卡牌的 <c>OnPlay</c> 主体之前运行。返回 <see langword="true" /> 可阻止原始主体执行。
        ///     </para>
        /// </summary>
        /// <param name="choiceContext">
        ///     <para xml:lang="en">Active player choice context for the card play.</para>
        ///     <para xml:lang="zh-CN">此次出牌对应的玩家选择上下文。</para>
        /// </param>
        /// <param name="cardPlay">
        ///     <para xml:lang="en">Details of the card play about to execute.</para>
        ///     <para xml:lang="zh-CN">即将执行的出牌事件详细信息。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A task yielding <see langword="true" /> to suppress the card's original <c>OnPlay</c> body, or
        ///         <see langword="false" /> to allow it to run.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回表示异步结果的任务：结果为 <see langword="true" /> 表示阻止原始 <c>OnPlay</c> 主体执行，为
        ///         <see langword="false" /> 表示允许其执行。
        ///     </para>
        /// </returns>
        protected virtual Task<bool> BeforeOwnerCardOnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
        {
            return Task.FromResult(false);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Card capability that removes itself from its owner after the owning card is played once.
    ///     </para>
    ///     <para xml:lang="zh-CN">所属卡牌打出一次后自动从所属模型移除自身的卡牌能力。</para>
    /// </summary>
    public abstract class OneShotCardPlayCapability : CardPlayCapability
    {
        /// <inheritdoc />
        protected sealed override async Task OnOwnerCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
        {
            try
            {
                await OnOwnerCardPlayedOnce(choiceContext, cardPlay);
            }
            finally
            {
                RemoveFromOwner();
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Called once after the owning card's <c>OnPlay</c> body completes, immediately before this capability
        ///         removes itself.
        ///     </para>
        ///     <para xml:lang="zh-CN">所属卡牌的 <c>OnPlay</c> 主体完成后调用一次，随后此能力会自动移除自身。</para>
        /// </summary>
        /// <param name="choiceContext">
        ///     <para xml:lang="en">Active player choice context for the card play.</para>
        ///     <para xml:lang="zh-CN">此次出牌对应的玩家选择上下文。</para>
        /// </param>
        /// <param name="cardPlay">
        ///     <para xml:lang="en">Details of the completed card play.</para>
        ///     <para xml:lang="zh-CN">已完成出牌事件的详细信息。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task representing the asynchronous one-shot play effect.</para>
        ///     <para xml:lang="zh-CN">表示异步一次性出牌效果的任务。</para>
        /// </returns>
        protected abstract Task OnOwnerCardPlayedOnce(PlayerChoiceContext choiceContext, CardPlay cardPlay);
    }

    /// <summary>
    ///     <para xml:lang="en">Owner-hook capability that removes itself from its owner after combat ends.</para>
    ///     <para xml:lang="zh-CN">战斗结束后自动从所属模型移除自身的所属模型钩子能力。</para>
    /// </summary>
    /// <typeparam name="TModel">
    ///     <para xml:lang="en">The model type this capability can attach to.</para>
    ///     <para xml:lang="zh-CN">此能力可附加的模型类型。</para>
    /// </typeparam>
    public abstract class UntilCombatEndCapability<TModel> : OwnerHookCapability<TModel>
        where TModel : AbstractModel
    {
        /// <inheritdoc />
        public override async Task AfterCombatEnd(CombatRoom room)
        {
            try
            {
                await OnCombatEnded(room);
            }
            finally
            {
                RemoveFromOwner();
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Called when combat ends, immediately before this capability removes itself.</para>
        ///     <para xml:lang="zh-CN">战斗结束时调用，随后此能力会自动移除自身。</para>
        /// </summary>
        /// <param name="room">
        ///     <para xml:lang="en">The combat room that just finished.</para>
        ///     <para xml:lang="zh-CN">刚刚结束战斗的战斗房间。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task representing the asynchronous end-of-combat callback.</para>
        ///     <para xml:lang="zh-CN">表示异步战斗结束回调的任务。</para>
        /// </returns>
        protected virtual Task OnCombatEnded(CombatRoom room)
        {
            return Task.CompletedTask;
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Owner-hook capability with a persisted turn counter that removes itself when the counter reaches zero.
    ///     </para>
    ///     <para xml:lang="zh-CN">带有持久化回合计数并在计数归零后自动移除自身的所属模型钩子能力。</para>
    /// </summary>
    /// <typeparam name="TModel">
    ///     <para xml:lang="en">The model type this capability can attach to.</para>
    ///     <para xml:lang="zh-CN">此能力可附加的模型类型。</para>
    /// </typeparam>
    public abstract class TurnLimitedCapability<TModel> : OwnerHookCapability<TModel>
        where TModel : AbstractModel
    {
        private const string RemainingTurnsKey = "remainingTurns";

        /// <summary>
        ///     <para xml:lang="en">Initializes a turn-limited capability with one remaining turn.</para>
        ///     <para xml:lang="zh-CN">初始化剩余一回合的限时能力。</para>
        /// </summary>
        protected TurnLimitedCapability()
        {
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Initializes a turn-limited capability with <paramref name="remainingTurns" /> remaining turns.
        ///     </para>
        ///     <para xml:lang="zh-CN">初始化剩余 <paramref name="remainingTurns" /> 回合的限时能力。</para>
        /// </summary>
        /// <param name="remainingTurns">
        ///     <para xml:lang="en">Initial non-negative turn count before expiration.</para>
        ///     <para xml:lang="zh-CN">到期前的初始非负回合数。</para>
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en">Thrown when <paramref name="remainingTurns" /> is negative.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="remainingTurns" /> 为负数时抛出。</para>
        /// </exception>
        protected TurnLimitedCapability(int remainingTurns)
        {
            SetRemainingTurns(remainingTurns);
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the remaining turn ticks before this capability expires and removes itself.</para>
        ///     <para xml:lang="zh-CN">获取此能力到期并移除自身前剩余的回合计数。</para>
        /// </summary>
        public int RemainingTurns { get; private set; } = 1;

        /// <inheritdoc />
        protected override JsonNode SaveAdditionalState()
        {
            return new JsonObject
            {
                [RemainingTurnsKey] = RemainingTurns,
            };
        }

        /// <inheritdoc />
        protected override void LoadAdditionalState(JsonNode? state, int schemaVersion)
        {
            RemainingTurns = ReadRemainingTurns(state);
        }

        /// <inheritdoc />
        public override Task AfterSideTurnEnd(
            PlayerChoiceContext choiceContext,
            CombatSide side,
            IEnumerable<Creature> participants)
        {
            return AfterTurnLimitTurnEnded(choiceContext, side);
        }

        private async Task AfterTurnLimitTurnEnded(PlayerChoiceContext choiceContext, CombatSide side)
        {
            if (RemainingTurns <= 0 || !ShouldTickTurnLimit(choiceContext, side))
                return;

            RemainingTurns--;
            MarkDirty();

            try
            {
                await OnTurnLimitTicked(choiceContext, side, RemainingTurns);
            }
            finally
            {
                if (RemainingTurns <= 0)
                    try
                    {
                        await OnTurnLimitExpired(choiceContext, side);
                    }
                    finally
                    {
                        RemoveFromOwner();
                    }
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Sets <see cref="RemainingTurns" /> and marks the owning capability set dirty when attached.
        ///     </para>
        ///     <para xml:lang="zh-CN">设置 <see cref="RemainingTurns" />，并在已附加时将所属能力集合标记为脏。</para>
        /// </summary>
        /// <param name="remainingTurns">
        ///     <para xml:lang="en">New non-negative remaining turn count.</para>
        ///     <para xml:lang="zh-CN">新的非负剩余回合数。</para>
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en">Thrown when <paramref name="remainingTurns" /> is negative.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="remainingTurns" /> 为负数时抛出。</para>
        /// </exception>
        protected void SetRemainingTurns(int remainingTurns)
        {
            if (remainingTurns < 0)
                throw new ArgumentOutOfRangeException(nameof(remainingTurns), remainingTurns,
                    "Remaining turns cannot be negative.");

            RemainingTurns = remainingTurns;
            MarkDirty();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Determines whether the turn-end hook for <paramref name="side" /> should decrement
        ///         <see cref="RemainingTurns" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         判定 <paramref name="side" /> 的回合结束钩子是否应递减 <see cref="RemainingTurns" />。
        ///     </para>
        /// </summary>
        /// <param name="choiceContext">
        ///     <para xml:lang="en">Active player choice context for the turn-end event.</para>
        ///     <para xml:lang="zh-CN">回合结束事件对应的玩家选择上下文。</para>
        /// </param>
        /// <param name="side">
        ///     <para xml:lang="en">Combat side whose turn just ended.</para>
        ///     <para xml:lang="zh-CN">刚刚结束回合的战斗阵营。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to decrement <see cref="RemainingTurns" />; otherwise <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <see langword="true" /> 表示递减 <see cref="RemainingTurns" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        protected virtual bool ShouldTickTurnLimit(PlayerChoiceContext choiceContext, CombatSide side)
        {
            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">Called after a turn tick decrements <see cref="RemainingTurns" />.</para>
        ///     <para xml:lang="zh-CN">每次回合计数递减后调用。</para>
        /// </summary>
        /// <param name="choiceContext">
        ///     <para xml:lang="en">Active player choice context for the turn-end event.</para>
        ///     <para xml:lang="zh-CN">回合结束事件对应的玩家选择上下文。</para>
        /// </param>
        /// <param name="side">
        ///     <para xml:lang="en">Combat side whose turn just ended.</para>
        ///     <para xml:lang="zh-CN">刚刚结束回合的战斗阵营。</para>
        /// </param>
        /// <param name="remainingTurns">
        ///     <para xml:lang="en">Updated remaining turn count after decrementing.</para>
        ///     <para xml:lang="zh-CN">递减后的剩余回合数。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task representing the asynchronous tick callback.</para>
        ///     <para xml:lang="zh-CN">表示异步计数回调的任务。</para>
        /// </returns>
        protected virtual Task OnTurnLimitTicked(
            PlayerChoiceContext choiceContext,
            CombatSide side,
            int remainingTurns)
        {
            return Task.CompletedTask;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Called when <see cref="RemainingTurns" /> reaches zero, immediately before this capability removes
        ///         itself.
        ///     </para>
        ///     <para xml:lang="zh-CN">当 <see cref="RemainingTurns" /> 归零时调用，随后此能力会自动移除自身。</para>
        /// </summary>
        /// <param name="choiceContext">
        ///     <para xml:lang="en">Active player choice context for the turn-end event.</para>
        ///     <para xml:lang="zh-CN">回合结束事件对应的玩家选择上下文。</para>
        /// </param>
        /// <param name="side">
        ///     <para xml:lang="en">Combat side whose turn caused the counter to expire.</para>
        ///     <para xml:lang="zh-CN">导致计数归零的回合所属战斗阵营。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task representing the asynchronous expiration callback.</para>
        ///     <para xml:lang="zh-CN">表示异步到期回调的任务。</para>
        /// </returns>
        protected virtual Task OnTurnLimitExpired(PlayerChoiceContext choiceContext, CombatSide side)
        {
            return Task.CompletedTask;
        }

        private static int ReadRemainingTurns(JsonNode? state)
        {
            if (state is not JsonObject obj ||
                !obj.TryGetPropertyValue(RemainingTurnsKey, out var remainingTurnsNode) ||
                remainingTurnsNode == null)
                return 1;

            var remainingTurns = remainingTurnsNode.GetValue<int>();
            return Math.Max(remainingTurns, 0);
        }
    }
}

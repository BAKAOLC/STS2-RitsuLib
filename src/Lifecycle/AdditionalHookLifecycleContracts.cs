using CombatStateCompat = MegaCrit.Sts2.Core.Combat.ICombatState;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace STS2RitsuLib
{
    /// <summary>
    ///     <para xml:lang="en">An attack is about to resolve.</para>
    ///     <para xml:lang="zh-CN">一次攻击即将结算。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前战斗状态。</para>
    /// </param>
    /// <param name="Attack">
    ///     <para xml:lang="en">Attack command about to resolve.</para>
    ///     <para xml:lang="zh-CN">即将结算的攻击命令。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct AttackStartingEvent(
        CombatStateCompat CombatState,
        AttackCommand Attack,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">An attack has finished resolving.</para>
    ///     <para xml:lang="zh-CN">一次攻击已完成结算。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前战斗状态。</para>
    /// </param>
    /// <param name="ChoiceContext">
    ///     <para xml:lang="en">
    ///         Player choice context associated with the attack, or <see langword="null" /> when not provided.
    ///     </para>
    ///     <para xml:lang="zh-CN">与该攻击关联的玩家选择上下文；未提供时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="Attack">
    ///     <para xml:lang="en">Attack command that finished resolving.</para>
    ///     <para xml:lang="zh-CN">已完成结算的攻击命令。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct AttackEndedEvent(
        CombatStateCompat CombatState,
        PlayerChoiceContext? ChoiceContext,
        AttackCommand Attack,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A creature is about to gain Block.</para>
    ///     <para xml:lang="zh-CN">一名生物即将获得格挡。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前战斗状态。</para>
    /// </param>
    /// <param name="Creature">
    ///     <para xml:lang="en">Creature about to gain Block.</para>
    ///     <para xml:lang="zh-CN">即将获得格挡的生物。</para>
    /// </param>
    /// <param name="Amount">
    ///     <para xml:lang="en">Amount of Block to be gained.</para>
    ///     <para xml:lang="zh-CN">即将获得的格挡数值。</para>
    /// </param>
    /// <param name="Props">
    ///     <para xml:lang="en">Value property flags describing the Block source.</para>
    ///     <para xml:lang="zh-CN">描述格挡来源属性的标记。</para>
    /// </param>
    /// <param name="CardSource">
    ///     <para xml:lang="en">Card granting the Block, or <see langword="null" /> if not granted by a card.</para>
    ///     <para xml:lang="zh-CN">提供格挡的卡牌；非卡牌来源时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct BlockGainingEvent(
        CombatStateCompat CombatState,
        Creature Creature,
        decimal Amount,
        ValueProp Props,
        CardModel? CardSource,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A creature has gained Block.</para>
    ///     <para xml:lang="zh-CN">一名生物已获得格挡。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前战斗状态。</para>
    /// </param>
    /// <param name="Creature">
    ///     <para xml:lang="en">Creature that gained Block.</para>
    ///     <para xml:lang="zh-CN">获得格挡的生物。</para>
    /// </param>
    /// <param name="Amount">
    ///     <para xml:lang="en">Amount of Block gained.</para>
    ///     <para xml:lang="zh-CN">获得的格挡数值。</para>
    /// </param>
    /// <param name="Props">
    ///     <para xml:lang="en">Value property flags describing the Block source.</para>
    ///     <para xml:lang="zh-CN">描述格挡来源属性的标记。</para>
    /// </param>
    /// <param name="CardSource">
    ///     <para xml:lang="en">Card that granted the Block, or <see langword="null" /> if not granted by a card.</para>
    ///     <para xml:lang="zh-CN">提供格挡的卡牌；非卡牌来源时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct BlockGainedEvent(
        CombatStateCompat CombatState,
        Creature Creature,
        decimal Amount,
        ValueProp Props,
        CardModel? CardSource,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A creature's Block has been broken.</para>
    ///     <para xml:lang="zh-CN">一名生物的格挡已被击破。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前战斗状态。</para>
    /// </param>
    /// <param name="Creature">
    ///     <para xml:lang="en">Creature whose Block was broken.</para>
    ///     <para xml:lang="zh-CN">格挡被击破的生物。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct BlockBrokenEvent(
        CombatStateCompat CombatState,
        Creature Creature,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A creature's Block has been cleared.</para>
    ///     <para xml:lang="zh-CN">一名生物的格挡已被清除。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前战斗状态。</para>
    /// </param>
    /// <param name="Creature">
    ///     <para xml:lang="en">Creature whose Block was cleared.</para>
    ///     <para xml:lang="zh-CN">格挡被清除的生物。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct BlockClearedEvent(
        CombatStateCompat CombatState,
        Creature Creature,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A card is about to be played automatically.</para>
    ///     <para xml:lang="zh-CN">一张卡牌即将被自动打出。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前战斗状态。</para>
    /// </param>
    /// <param name="Card">
    ///     <para xml:lang="en">Card about to be played automatically.</para>
    ///     <para xml:lang="zh-CN">即将被自动打出的卡牌。</para>
    /// </param>
    /// <param name="Target">
    ///     <para xml:lang="en">Target creature for the card, or <see langword="null" /> when untargeted.</para>
    ///     <para xml:lang="zh-CN">卡牌的目标生物；无需指定目标时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="AutoPlayType">
    ///     <para xml:lang="en">Category describing how the automatic play was triggered.</para>
    ///     <para xml:lang="zh-CN">描述此次自动打出触发方式的类别。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct CardAutoPlayingEvent(
        CombatStateCompat CombatState,
        CardModel Card,
        Creature? Target,
        AutoPlayType AutoPlayType,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A card has entered combat.</para>
    ///     <para xml:lang="zh-CN">一张卡牌已进入战斗。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前战斗状态。</para>
    /// </param>
    /// <param name="Card">
    ///     <para xml:lang="en">Card that entered combat.</para>
    ///     <para xml:lang="zh-CN">进入战斗的卡牌。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct CardEnteredCombatEvent(
        CombatStateCompat CombatState,
        CardModel Card,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A card has been generated during combat.</para>
    ///     <para xml:lang="zh-CN">一张卡牌已在战斗中生成。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前战斗状态。</para>
    /// </param>
    /// <param name="Card">
    ///     <para xml:lang="en">Card generated for combat.</para>
    ///     <para xml:lang="zh-CN">在战斗中生成的卡牌。</para>
    /// </param>
    /// <param name="Creator">
    ///     <para xml:lang="en">Player who created the card, or <see langword="null" /> when not reported.</para>
    ///     <para xml:lang="zh-CN">创建该卡牌的玩家；未提供时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="AddedByPlayer">
    ///     <para xml:lang="en">
    ///         Whether the card was added by a player, or <see langword="null" /> when not reported by the hook.
    ///     </para>
    ///     <para xml:lang="zh-CN">该卡牌是否由玩家添加；钩子未提供此信息时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct CardGeneratedForCombatEvent(
        CombatStateCompat CombatState,
        CardModel Card,
        Player? Creator,
        bool? AddedByPlayer,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A card is about to be removed from the run.</para>
    ///     <para xml:lang="zh-CN">一张卡牌即将从本局游戏中移除。</para>
    /// </summary>
    /// <param name="RunState">
    ///     <para xml:lang="en">Current run state.</para>
    ///     <para xml:lang="zh-CN">当前单局状态。</para>
    /// </param>
    /// <param name="Card">
    ///     <para xml:lang="en">Card about to be removed from the run.</para>
    ///     <para xml:lang="zh-CN">即将从本局移除的卡牌。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct CardRemovingEvent(
        IRunState RunState,
        CardModel Card,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A creature has been added to combat.</para>
    ///     <para xml:lang="zh-CN">一名生物已加入战斗。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前战斗状态。</para>
    /// </param>
    /// <param name="Creature">
    ///     <para xml:lang="en">Creature that joined combat.</para>
    ///     <para xml:lang="zh-CN">加入战斗的生物。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct CreatureAddedToCombatEvent(
        CombatStateCompat CombatState,
        Creature Creature,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A creature's current HP has changed.</para>
    ///     <para xml:lang="zh-CN">一名生物的当前生命值已发生变化。</para>
    /// </summary>
    /// <param name="RunState">
    ///     <para xml:lang="en">Current run state.</para>
    ///     <para xml:lang="zh-CN">当前单局状态。</para>
    /// </param>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state, or <see langword="null" /> outside combat.</para>
    ///     <para xml:lang="zh-CN">处于战斗中时的战斗状态；非战斗场景下为 <see langword="null" />。</para>
    /// </param>
    /// <param name="Creature">
    ///     <para xml:lang="en">Creature whose current HP changed.</para>
    ///     <para xml:lang="zh-CN">当前生命值发生变化的生物。</para>
    /// </param>
    /// <param name="Delta">
    ///     <para xml:lang="en">Signed change applied to current HP.</para>
    ///     <para xml:lang="zh-CN">当前生命值的带符号变化量。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct CurrentHpChangedEvent(
        IRunState RunState,
        CombatStateCompat? CombatState,
        Creature Creature,
        decimal Delta,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A player has gained Energy.</para>
    ///     <para xml:lang="zh-CN">一名玩家已获得能量。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前战斗状态。</para>
    /// </param>
    /// <param name="Amount">
    ///     <para xml:lang="en">Amount of Energy gained.</para>
    ///     <para xml:lang="zh-CN">获得的能量数量。</para>
    /// </param>
    /// <param name="Gainer">
    ///     <para xml:lang="en">Player that gained Energy.</para>
    ///     <para xml:lang="zh-CN">获得能量的玩家。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct EnergyGainedEvent(
        CombatStateCompat CombatState,
        int Amount,
        Player Gainer,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A player's Energy has been reset.</para>
    ///     <para xml:lang="zh-CN">一名玩家的能量已被重置。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前战斗状态。</para>
    /// </param>
    /// <param name="Player">
    ///     <para xml:lang="en">Player whose Energy was reset.</para>
    ///     <para xml:lang="zh-CN">能量被重置的玩家。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct EnergyResetEvent(
        CombatStateCompat CombatState,
        Player Player,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">Energy has been spent to play a card.</para>
    ///     <para xml:lang="zh-CN">打出一张卡牌所需的能量已被消耗。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前战斗状态。</para>
    /// </param>
    /// <param name="Card">
    ///     <para xml:lang="en">Card for which Energy was spent.</para>
    ///     <para xml:lang="zh-CN">消耗能量所打出的卡牌。</para>
    /// </param>
    /// <param name="Amount">
    ///     <para xml:lang="en">Amount of Energy spent.</para>
    ///     <para xml:lang="zh-CN">消耗的能量数量。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct EnergySpentEvent(
        CombatStateCompat CombatState,
        CardModel Card,
        int Amount,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A player's hand draw is about to begin.</para>
    ///     <para xml:lang="zh-CN">一名玩家的手牌抽取即将开始。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前战斗状态。</para>
    /// </param>
    /// <param name="Player">
    ///     <para xml:lang="en">Player about to draw their hand.</para>
    ///     <para xml:lang="zh-CN">即将抽取手牌的玩家。</para>
    /// </param>
    /// <param name="ChoiceContext">
    ///     <para xml:lang="en">Player choice context for the draw.</para>
    ///     <para xml:lang="zh-CN">本次抽牌的玩家选择上下文。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct HandDrawingEvent(
        CombatStateCompat CombatState,
        Player Player,
        PlayerChoiceContext ChoiceContext,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A player's hand has become empty.</para>
    ///     <para xml:lang="zh-CN">一名玩家的手牌已变为空。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前战斗状态。</para>
    /// </param>
    /// <param name="ChoiceContext">
    ///     <para xml:lang="en">Player choice context in which the hand became empty.</para>
    ///     <para xml:lang="zh-CN">手牌变为空时所在的玩家选择上下文。</para>
    /// </param>
    /// <param name="Player">
    ///     <para xml:lang="en">Player whose hand became empty.</para>
    ///     <para xml:lang="zh-CN">手牌变为空的玩家。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct HandEmptiedEvent(
        CombatStateCompat CombatState,
        PlayerChoiceContext ChoiceContext,
        Player Player,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A player's turn has started.</para>
    ///     <para xml:lang="zh-CN">一名玩家的回合已开始。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前战斗状态。</para>
    /// </param>
    /// <param name="ChoiceContext">
    ///     <para xml:lang="en">Player choice context for turn start.</para>
    ///     <para xml:lang="zh-CN">回合开始时的玩家选择上下文。</para>
    /// </param>
    /// <param name="Player">
    ///     <para xml:lang="en">Player whose turn started.</para>
    ///     <para xml:lang="zh-CN">回合开始的玩家。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct PlayerTurnStartedEvent(
        CombatStateCompat CombatState,
        PlayerChoiceContext ChoiceContext,
        Player Player,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A potion is about to be used.</para>
    ///     <para xml:lang="zh-CN">一瓶药水即将被使用。</para>
    /// </summary>
    /// <param name="RunState">
    ///     <para xml:lang="en">Current run state.</para>
    ///     <para xml:lang="zh-CN">当前单局状态。</para>
    /// </param>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state, or <see langword="null" /> outside combat.</para>
    ///     <para xml:lang="zh-CN">处于战斗中时的战斗状态；非战斗场景下为 <see langword="null" />。</para>
    /// </param>
    /// <param name="Potion">
    ///     <para xml:lang="en">Potion about to be used.</para>
    ///     <para xml:lang="zh-CN">即将被使用的药水。</para>
    /// </param>
    /// <param name="Target">
    ///     <para xml:lang="en">Target creature for the potion, or <see langword="null" /> when untargeted.</para>
    ///     <para xml:lang="zh-CN">药水的目标生物；无需指定目标时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct PotionUsingEvent(
        IRunState RunState,
        CombatStateCompat? CombatState,
        PotionModel Potion,
        Creature? Target,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A potion has been used.</para>
    ///     <para xml:lang="zh-CN">一瓶药水已被使用。</para>
    /// </summary>
    /// <param name="RunState">
    ///     <para xml:lang="en">Current run state.</para>
    ///     <para xml:lang="zh-CN">当前单局状态。</para>
    /// </param>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state, or <see langword="null" /> outside combat.</para>
    ///     <para xml:lang="zh-CN">处于战斗中时的战斗状态；非战斗场景下为 <see langword="null" />。</para>
    /// </param>
    /// <param name="Potion">
    ///     <para xml:lang="en">Potion that was used.</para>
    ///     <para xml:lang="zh-CN">已使用的药水。</para>
    /// </param>
    /// <param name="Target">
    ///     <para xml:lang="en">Target creature for the potion, or <see langword="null" /> when untargeted.</para>
    ///     <para xml:lang="zh-CN">药水的目标生物；无需指定目标时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct PotionUsedEvent(
        IRunState RunState,
        CombatStateCompat? CombatState,
        PotionModel Potion,
        Creature? Target,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A player's draw pile has been shuffled.</para>
    ///     <para xml:lang="zh-CN">一名玩家的抽牌堆已被洗牌。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前战斗状态。</para>
    /// </param>
    /// <param name="ChoiceContext">
    ///     <para xml:lang="en">Player choice context for the shuffle.</para>
    ///     <para xml:lang="zh-CN">洗牌时的玩家选择上下文。</para>
    /// </param>
    /// <param name="Shuffler">
    ///     <para xml:lang="en">Player whose draw pile was shuffled.</para>
    ///     <para xml:lang="zh-CN">抽牌堆被洗牌的玩家。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct ShuffledEvent(
        CombatStateCompat CombatState,
        PlayerChoiceContext ChoiceContext,
        Player Shuffler,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A player has gained Stars.</para>
    ///     <para xml:lang="zh-CN">一名玩家已获得辉星。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前战斗状态。</para>
    /// </param>
    /// <param name="Amount">
    ///     <para xml:lang="en">Amount of Stars gained.</para>
    ///     <para xml:lang="zh-CN">获得的辉星数量。</para>
    /// </param>
    /// <param name="Gainer">
    ///     <para xml:lang="en">Player that gained Stars.</para>
    ///     <para xml:lang="zh-CN">获得辉星的玩家。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct StarsGainedEvent(
        CombatStateCompat CombatState,
        int Amount,
        Player Gainer,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A player has spent Stars.</para>
    ///     <para xml:lang="zh-CN">一名玩家已消耗辉星。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前战斗状态。</para>
    /// </param>
    /// <param name="Amount">
    ///     <para xml:lang="en">Amount of Stars spent.</para>
    ///     <para xml:lang="zh-CN">消耗的辉星数量。</para>
    /// </param>
    /// <param name="Spender">
    ///     <para xml:lang="en">Player that spent Stars.</para>
    ///     <para xml:lang="zh-CN">消耗辉星的玩家。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct StarsSpentEvent(
        CombatStateCompat CombatState,
        int Amount,
        Player Spender,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A summon has finished resolving.</para>
    ///     <para xml:lang="zh-CN">一次召唤已完成结算。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前战斗状态。</para>
    /// </param>
    /// <param name="ChoiceContext">
    ///     <para xml:lang="en">Player choice context for the summon.</para>
    ///     <para xml:lang="zh-CN">此次召唤的玩家选择上下文。</para>
    /// </param>
    /// <param name="Summoner">
    ///     <para xml:lang="en">Player who performed the summon.</para>
    ///     <para xml:lang="zh-CN">执行召唤的玩家。</para>
    /// </param>
    /// <param name="Amount">
    ///     <para xml:lang="en">Summon amount resolved.</para>
    ///     <para xml:lang="zh-CN">已结算的召唤数值。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct SummonedEvent(
        CombatStateCompat CombatState,
        PlayerChoiceContext ChoiceContext,
        Player Summoner,
        decimal Amount,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A player has taken an extra turn.</para>
    ///     <para xml:lang="zh-CN">一名玩家已进行一个额外回合。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前战斗状态。</para>
    /// </param>
    /// <param name="Player">
    ///     <para xml:lang="en">Player who took the extra turn.</para>
    ///     <para xml:lang="zh-CN">进行额外回合的玩家。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct ExtraTurnTakenEvent(
        CombatStateCompat CombatState,
        Player Player,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A combat side's turn is about to end.</para>
    ///     <para xml:lang="zh-CN">战斗中一方的回合即将结束。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前战斗状态。</para>
    /// </param>
    /// <param name="Side">
    ///     <para xml:lang="en">Combat side whose turn is ending.</para>
    ///     <para xml:lang="zh-CN">回合即将结束的战斗一方。</para>
    /// </param>
    /// <param name="Participants">
    ///     <para xml:lang="en">
    ///         Snapshot of creatures participating in the turn end, or <see langword="null" /> when none were provided.
    ///     </para>
    ///     <para xml:lang="zh-CN">参与此次回合结束结算的生物快照；未提供时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct SideTurnEndingEvent(
        CombatStateCompat CombatState,
        CombatSide Side,
        IReadOnlyCollection<Creature>? Participants,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A combat side's turn has ended.</para>
    ///     <para xml:lang="zh-CN">战斗中一方的回合已结束。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前战斗状态。</para>
    /// </param>
    /// <param name="Side">
    ///     <para xml:lang="en">Combat side whose turn ended.</para>
    ///     <para xml:lang="zh-CN">回合已结束的战斗一方。</para>
    /// </param>
    /// <param name="Participants">
    ///     <para xml:lang="en">
    ///         Snapshot of creatures participating in the turn end, or <see langword="null" /> when none were provided.
    ///     </para>
    ///     <para xml:lang="zh-CN">参与此次回合结束结算的生物快照；未提供时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct SideTurnEndedEvent(
        CombatStateCompat CombatState,
        CombatSide Side,
        IReadOnlyCollection<Creature>? Participants,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A player has purchased a merchant item.</para>
    ///     <para xml:lang="zh-CN">一名玩家已购买一件商人物品。</para>
    /// </summary>
    /// <param name="RunState">
    ///     <para xml:lang="en">Current run state.</para>
    ///     <para xml:lang="zh-CN">当前单局状态。</para>
    /// </param>
    /// <param name="Player">
    ///     <para xml:lang="en">Player who made the purchase.</para>
    ///     <para xml:lang="zh-CN">完成购买的玩家。</para>
    /// </param>
    /// <param name="ItemPurchased">
    ///     <para xml:lang="en">Merchant entry that was purchased.</para>
    ///     <para xml:lang="zh-CN">被购买的商人商品条目。</para>
    /// </param>
    /// <param name="GoldSpent">
    ///     <para xml:lang="en">Amount of Gold spent on the purchase.</para>
    ///     <para xml:lang="zh-CN">此次购买消耗的金币数量。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct ItemPurchasedEvent(
        IRunState RunState,
        Player Player,
        MerchantEntry ItemPurchased,
        int GoldSpent,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">An Act map has been generated.</para>
    ///     <para xml:lang="zh-CN">一张阶段地图已生成。</para>
    /// </summary>
    /// <param name="RunState">
    ///     <para xml:lang="en">Current run state.</para>
    ///     <para xml:lang="zh-CN">当前单局状态。</para>
    /// </param>
    /// <param name="Map">
    ///     <para xml:lang="en">Generated Act map instance.</para>
    ///     <para xml:lang="zh-CN">生成的阶段地图实例。</para>
    /// </param>
    /// <param name="ActIndex">
    ///     <para xml:lang="en">Zero-based index of the Act whose map was generated.</para>
    ///     <para xml:lang="zh-CN">所生成地图对应阶段的从零开始索引。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct MapGeneratedEvent(
        IRunState RunState,
        ActMap Map,
        int ActIndex,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A Rest Site healing action has finished resolving.</para>
    ///     <para xml:lang="zh-CN">休息处的治疗操作已完成结算。</para>
    /// </summary>
    /// <param name="RunState">
    ///     <para xml:lang="en">Current run state.</para>
    ///     <para xml:lang="zh-CN">当前单局状态。</para>
    /// </param>
    /// <param name="Player">
    ///     <para xml:lang="en">Player who received Rest Site healing.</para>
    ///     <para xml:lang="zh-CN">在休息处接受治疗的玩家。</para>
    /// </param>
    /// <param name="IsMimicked">
    ///     <para xml:lang="en">
    ///         <see langword="true" /> if the heal was triggered as a mimicked rest action; otherwise,
    ///         <see langword="false" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         若该治疗是作为模拟休息动作触发的则为 <see langword="true" />；否则为 <see langword="false" />。
    ///     </para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct RestSiteHealedEvent(
        IRunState RunState,
        Player Player,
        bool IsMimicked,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A Rest Site Smith action has finished resolving.</para>
    ///     <para xml:lang="zh-CN">休息处的锻造操作已完成结算。</para>
    /// </summary>
    /// <param name="RunState">
    ///     <para xml:lang="en">Current run state.</para>
    ///     <para xml:lang="zh-CN">当前单局状态。</para>
    /// </param>
    /// <param name="Player">
    ///     <para xml:lang="en">Player who performed the Smith action.</para>
    ///     <para xml:lang="zh-CN">执行锻造操作的玩家。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct RestSiteSmithedEvent(
        IRunState RunState,
        Player Player,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;
}

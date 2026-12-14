using CombatStateCompat = MegaCrit.Sts2.Core.Combat.ICombatState;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace STS2RitsuLib
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Raised after <c>CombatManager.SetUpCombat</c> binds a combat state (after <c>RunModel.OnCombatEntered</c>
    ///         and player combat-state reset), and before room-entry relic hooks (<c>Hook.AfterRoomEntered</c>) and
    ///         <see cref="CombatStartingEvent" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在 <c>CombatManager.SetUpCombat</c> 绑定战斗状态之后（晚于 <c>RunModel.OnCombatEntered</c> 与玩家战斗状态重置）、
    ///         进房遗物钩子（<c>Hook.AfterRoomEntered</c>）与 <see cref="CombatStartingEvent" /> 之前引发。
    ///     </para>
    /// </summary>
    /// <param name="RunState">
    ///     <para xml:lang="en">Current run state.</para>
    ///     <para xml:lang="zh-CN">当前单局状态。</para>
    /// </param>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Combat state that was just set up.</para>
    ///     <para xml:lang="zh-CN">刚刚建立的战斗状态。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct CombatSetUpEvent(
        IRunState RunState,
        CombatStateCompat CombatState,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A combat encounter is about to start or resume.</para>
    ///     <para xml:lang="zh-CN">一场战斗即将开始或恢复。</para>
    /// </summary>
    /// <param name="RunState">
    ///     <para xml:lang="en">Current run state.</para>
    ///     <para xml:lang="zh-CN">当前单局状态。</para>
    /// </param>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state, or <see langword="null" /> when unavailable.</para>
    ///     <para xml:lang="zh-CN">当前战斗状态；不可用时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct CombatStartingEvent(
        IRunState RunState,
        CombatStateCompat? CombatState,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A combat encounter has ended, regardless of its outcome.</para>
    ///     <para xml:lang="zh-CN">一场战斗已经结束，不限战斗结果。</para>
    /// </summary>
    /// <param name="RunState">
    ///     <para xml:lang="en">Current run state.</para>
    ///     <para xml:lang="zh-CN">当前单局状态。</para>
    /// </param>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Combat state for the ended encounter, or <see langword="null" /> when unavailable.</para>
    ///     <para xml:lang="zh-CN">已结束战斗的战斗状态；不可用时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="Room">
    ///     <para xml:lang="en">Room that hosted the combat.</para>
    ///     <para xml:lang="zh-CN">承载该战斗的房间。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct CombatEndedEvent(
        IRunState RunState,
        CombatStateCompat? CombatState,
        CombatRoom Room,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">The players have won a combat encounter.</para>
    ///     <para xml:lang="zh-CN">玩家已赢得一场战斗。</para>
    /// </summary>
    /// <param name="RunState">
    ///     <para xml:lang="en">Current run state.</para>
    ///     <para xml:lang="zh-CN">当前单局状态。</para>
    /// </param>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Combat state for the won encounter, or <see langword="null" /> when unavailable.</para>
    ///     <para xml:lang="zh-CN">获胜战斗的战斗状态；不可用时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="Room">
    ///     <para xml:lang="en">Room that hosted the combat.</para>
    ///     <para xml:lang="zh-CN">承载该战斗的房间。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct CombatVictoryEvent(
        IRunState RunState,
        CombatStateCompat? CombatState,
        CombatRoom Room,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A combat side's turn is about to begin.</para>
    ///     <para xml:lang="zh-CN">战斗中一方的回合即将开始。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前活动战斗状态。</para>
    /// </param>
    /// <param name="Side">
    ///     <para xml:lang="en">Side whose turn is starting.</para>
    ///     <para xml:lang="zh-CN">即将开始回合的一方。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct SideTurnStartingEvent(
        CombatStateCompat CombatState,
        CombatSide Side,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A combat side's turn has started.</para>
    ///     <para xml:lang="zh-CN">战斗中一方的回合已经开始。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前活动战斗状态。</para>
    /// </param>
    /// <param name="Side">
    ///     <para xml:lang="en">Side that is now active.</para>
    ///     <para xml:lang="zh-CN">当前处于活动状态的一方。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct SideTurnStartedEvent(
        CombatStateCompat CombatState,
        CombatSide Side,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A card is being played, before its full resolution completes.</para>
    ///     <para xml:lang="zh-CN">一张卡牌正在被打出，此时其完整结算尚未完成。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前活动战斗状态。</para>
    /// </param>
    /// <param name="CardPlay">
    ///     <para xml:lang="en">Play context.</para>
    ///     <para xml:lang="zh-CN">出牌上下文。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct CardPlayingEvent(
        CombatStateCompat CombatState,
        CardPlay CardPlay,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A played card has finished resolving.</para>
    ///     <para xml:lang="zh-CN">一张已打出的卡牌已完成结算。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前活动战斗状态。</para>
    /// </param>
    /// <param name="CardPlay">
    ///     <para xml:lang="en">Play context.</para>
    ///     <para xml:lang="zh-CN">出牌上下文。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct CardPlayedEvent(
        CombatStateCompat CombatState,
        CardPlay CardPlay,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A card has moved from one pile to another.</para>
    ///     <para xml:lang="zh-CN">一张卡牌已从一个牌堆移动到另一个牌堆。</para>
    /// </summary>
    /// <param name="RunState">
    ///     <para xml:lang="en">Current run state.</para>
    ///     <para xml:lang="zh-CN">当前单局状态。</para>
    /// </param>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state, or <see langword="null" /> outside combat.</para>
    ///     <para xml:lang="zh-CN">处于战斗中时的战斗状态；非战斗场景下为 <see langword="null" />。</para>
    /// </param>
    /// <param name="Card">
    ///     <para xml:lang="en">Card that moved.</para>
    ///     <para xml:lang="zh-CN">发生移动的卡牌。</para>
    /// </param>
    /// <param name="PreviousPile">
    ///     <para xml:lang="en">Source pile classification.</para>
    ///     <para xml:lang="zh-CN">来源牌堆分类。</para>
    /// </param>
    /// <param name="Source">
    ///     <para xml:lang="en">Model that caused the move, or <see langword="null" /> when not specified.</para>
    ///     <para xml:lang="zh-CN">导致移动的模型；未指定时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct CardMovedBetweenPilesEvent(
        IRunState RunState,
        CombatStateCompat? CombatState,
        CardModel Card,
        PileType PreviousPile,
        AbstractModel? Source,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A card has been drawn.</para>
    ///     <para xml:lang="zh-CN">一张卡牌已被抽取。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前活动战斗状态。</para>
    /// </param>
    /// <param name="Card">
    ///     <para xml:lang="en">Drawn card.</para>
    ///     <para xml:lang="zh-CN">被抽取的卡牌。</para>
    /// </param>
    /// <param name="FromHandDraw">
    ///     <para xml:lang="en">
    ///         <see langword="true" /> when drawn via normal hand-draw rules; otherwise, <see langword="false" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         若通过常规手牌抽牌规则抽取则为 <see langword="true" />；否则为 <see langword="false" />。
    ///     </para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct CardDrawnEvent(
        CombatStateCompat CombatState,
        CardModel Card,
        bool FromHandDraw,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A card has been discarded.</para>
    ///     <para xml:lang="zh-CN">一张卡牌已被弃置。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前活动战斗状态。</para>
    /// </param>
    /// <param name="Card">
    ///     <para xml:lang="en">Discarded card.</para>
    ///     <para xml:lang="zh-CN">被弃置的卡牌。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct CardDiscardedEvent(
        CombatStateCompat CombatState,
        CardModel Card,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A card has been Exhausted.</para>
    ///     <para xml:lang="zh-CN">一张卡牌已被消耗。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前活动战斗状态。</para>
    /// </param>
    /// <param name="Card">
    ///     <para xml:lang="en">Exhausted card.</para>
    ///     <para xml:lang="zh-CN">被消耗的卡牌。</para>
    /// </param>
    /// <param name="CausedByEthereal">
    ///     <para xml:lang="en">
    ///         <see langword="true" /> when Ethereal timing caused the exhaust; otherwise, <see langword="false" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         若因虚无效果在回合结束时触发消耗则为 <see langword="true" />；否则为 <see langword="false" />。
    ///     </para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct CardExhaustedEvent(
        CombatStateCompat CombatState,
        CardModel Card,
        bool CausedByEthereal,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A player's hand is about to be flushed.</para>
    ///     <para xml:lang="zh-CN">一名玩家的手牌即将被清理。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前活动战斗状态。</para>
    /// </param>
    /// <param name="Player">
    ///     <para xml:lang="en">Player whose hand is about to be flushed.</para>
    ///     <para xml:lang="zh-CN">手牌即将被清空的玩家。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct BeforeFlushEvent(
        CombatStateCompat CombatState,
        Player Player,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A player's hand has finished being flushed.</para>
    ///     <para xml:lang="zh-CN">一名玩家的手牌已完成清理。</para>
    /// </summary>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         Raised from <c>Hook.AfterFlush</c> when a player hand flush completes.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         玩家手牌清理完成后由 <c>Hook.AfterFlush</c> 触发。
    ///     </para>
    /// </remarks>
    /// <param name="CombatState">
    ///     <para xml:lang="en">Active combat state.</para>
    ///     <para xml:lang="zh-CN">当前活动战斗状态。</para>
    /// </param>
    /// <param name="Player">
    ///     <para xml:lang="en">Player whose hand was flushed.</para>
    ///     <para xml:lang="zh-CN">手牌已被清空的玩家。</para>
    /// </param>
    /// <param name="FlushedCards">
    ///     <para xml:lang="en">Non-retained cards that left the hand during the flush.</para>
    ///     <para xml:lang="zh-CN">清空期间离开手牌且未被保留的卡牌。</para>
    /// </param>
    /// <param name="RetainedCards">
    ///     <para xml:lang="en">Cards that remained in the hand due to Retain effects.</para>
    ///     <para xml:lang="zh-CN">因保留效果留在手牌中的卡牌。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct CardsFlushedEvent(
        CombatStateCompat CombatState,
        Player Player,
        IReadOnlyCollection<CardModel> FlushedCards,
        IReadOnlyCollection<CardModel> RetainedCards,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A creature is beginning its death resolution.</para>
    ///     <para xml:lang="zh-CN">一名生物即将开始死亡结算。</para>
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
    ///     <para xml:lang="en">Creature that is dying.</para>
    ///     <para xml:lang="zh-CN">正在死亡的生物。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct CreatureDyingEvent(
        IRunState RunState,
        CombatStateCompat? CombatState,
        Creature Creature,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;

    /// <summary>
    ///     <para xml:lang="en">A creature has finished death resolution and may remain alive if removal was prevented.</para>
    ///     <para xml:lang="zh-CN">一名生物已完成死亡结算；若移除被阻止，其仍可能存活。</para>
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
    ///     <para xml:lang="en">Creature that died or was spared.</para>
    ///     <para xml:lang="zh-CN">死亡或被豁免的生物。</para>
    /// </param>
    /// <param name="WasRemovalPrevented">
    ///     <para xml:lang="en">
    ///         <see langword="true" /> if death removal was prevented by an effect; otherwise, <see langword="false" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         若死亡移除被效果阻止则为 <see langword="true" />；否则为 <see langword="false" />。
    ///     </para>
    /// </param>
    /// <param name="DeathAnimationDurationSeconds">
    ///     <para xml:lang="en">Suggested death animation duration in seconds.</para>
    ///     <para xml:lang="zh-CN">建议的死亡动画持续时间（秒）。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp when the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件触发时的 UTC 时间。</para>
    /// </param>
    public readonly record struct CreatureDiedEvent(
        IRunState RunState,
        CombatStateCompat? CombatState,
        Creature Creature,
        bool WasRemovalPrevented,
        float DeathAnimationDurationSeconds,
        DateTimeOffset OccurredAtUtc
    ) : IFrameworkLifecycleEvent;
}

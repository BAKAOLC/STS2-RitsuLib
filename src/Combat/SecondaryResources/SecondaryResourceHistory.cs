using CombatStateLike = MegaCrit.Sts2.Core.Combat.ICombatState;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Utils;

namespace STS2RitsuLib.Combat.SecondaryResources
{
    /// <summary>
    ///     <para xml:lang="en">Attaches secondary-resource events to the game's combat history.</para>
    ///     <para xml:lang="zh-CN">将次级资源事件附加到游戏的战斗历史。</para>
    /// </summary>
    public static class SecondaryResourceHistory
    {
        private static readonly AttachedState<CombatHistory, SecondaryResourceHistoryBag> Bags = new(() => new());

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns all attached secondary-resource entries without allocating storage when none exist. Entries
        ///         are cleared together with the game's combat history.
        ///     </para>
        ///     <para xml:lang="zh-CN">返回所有附加的次级资源条目；不存在条目时不会分配存储。条目会随游戏战斗历史同步清空。</para>
        /// </summary>
        /// <param name="history">
        ///     <para xml:lang="en">The combat history to query.</para>
        ///     <para xml:lang="zh-CN">要查询的战斗历史。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The read-only list of attached <see cref="SecondaryResourceHistoryEntry" /> records.</para>
        ///     <para xml:lang="zh-CN">附加的 <see cref="SecondaryResourceHistoryEntry" /> 只读列表。</para>
        /// </returns>
        public static IReadOnlyList<SecondaryResourceHistoryEntry> Entries(CombatHistory history)
        {
            ArgumentNullException.ThrowIfNull(history);
            return Bags.TryGetValue(history, out var bag) ? bag.Entries : [];
        }

        /// <summary>
        ///     <para xml:lang="en">Returns all recorded amount-change entries in <paramref name="history" />.</para>
        ///     <para xml:lang="zh-CN">返回 <paramref name="history" /> 中所有已记录的数量变化条目。</para>
        /// </summary>
        /// <param name="history">
        ///     <para xml:lang="en">The combat history to query.</para>
        ///     <para xml:lang="zh-CN">要查询的战斗历史。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A sequence of <see cref="SecondaryResourceChangedEntry" /> records.</para>
        ///     <para xml:lang="zh-CN"><see cref="SecondaryResourceChangedEntry" /> 记录序列。</para>
        /// </returns>
        public static IEnumerable<SecondaryResourceChangedEntry> Changes(CombatHistory history)
        {
            return Entries(history).OfType<SecondaryResourceChangedEntry>();
        }

        /// <summary>
        ///     <para xml:lang="en">Returns all recorded payment entries in <paramref name="history" />.</para>
        ///     <para xml:lang="zh-CN">返回 <paramref name="history" /> 中所有已记录的支付条目。</para>
        /// </summary>
        /// <param name="history">
        ///     <para xml:lang="en">The combat history to query.</para>
        ///     <para xml:lang="zh-CN">要查询的战斗历史。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A sequence of <see cref="SecondaryResourceSpentEntry" /> records.</para>
        ///     <para xml:lang="zh-CN"><see cref="SecondaryResourceSpentEntry" /> 记录序列。</para>
        /// </returns>
        public static IEnumerable<SecondaryResourceSpentEntry> Spends(CombatHistory history)
        {
            return Entries(history).OfType<SecondaryResourceSpentEntry>();
        }

        /// <summary>
        ///     <para xml:lang="en">Returns all recorded reset entries in <paramref name="history" />.</para>
        ///     <para xml:lang="zh-CN">返回 <paramref name="history" /> 中所有已记录的重置条目。</para>
        /// </summary>
        /// <param name="history">
        ///     <para xml:lang="en">The combat history to query.</para>
        ///     <para xml:lang="zh-CN">要查询的战斗历史。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A sequence of <see cref="SecondaryResourceResetEntry" /> records.</para>
        ///     <para xml:lang="zh-CN"><see cref="SecondaryResourceResetEntry" /> 记录序列。</para>
        /// </returns>
        public static IEnumerable<SecondaryResourceResetEntry> Resets(CombatHistory history)
        {
            return Entries(history).OfType<SecondaryResourceResetEntry>();
        }

        internal static void Changed(CombatStateLike combatState, SecondaryResourceChangeContext context)
        {
            if (!ModSecondaryResourceRegistry.HasAny || context.OldAmount == context.NewAmount)
                return;

            Add(combatState, new SecondaryResourceChangedEntry(combatState, context));
        }

        internal static void Spent(CombatStateLike combatState, SecondaryResourceSpendContext context)
        {
            if (!ModSecondaryResourceRegistry.HasAny || context.Amount <= 0)
                return;

            Add(combatState, new SecondaryResourceSpentEntry(combatState, context));
        }

        internal static void Reset(CombatStateLike combatState, SecondaryResourceChangeContext context)
        {
            if (!ModSecondaryResourceRegistry.HasAny)
                return;

            Add(combatState, new SecondaryResourceResetEntry(combatState, context));
        }

        internal static void Clear(CombatHistory history)
        {
            if (Bags.TryGetValue(history, out var bag))
                bag.Clear();
        }

        private static void Add(CombatStateLike combatState, SecondaryResourceHistoryEntry entry)
        {
            if (!combatState.IsLiveCombat())
                return;

            var history = CombatManager.Instance?.History;
            if (history == null)
                return;

            Bags.GetOrCreate(history).Add(entry);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Provides shared metadata for an attached secondary-resource history entry.</para>
    ///     <para xml:lang="zh-CN">提供附加次级资源历史条目的共享元数据。</para>
    /// </summary>
    public abstract class SecondaryResourceHistoryEntry
    {
        private readonly CombatStateLike _combatState;
        private readonly Dictionary<ulong, int> _playerTurnNumbers = [];

        /// <summary>
        ///     <para xml:lang="en">Initializes an attached history entry capturing the current combat timing.</para>
        ///     <para xml:lang="zh-CN">初始化附加历史条目并记录当前战斗时机。</para>
        /// </summary>
        /// <param name="combatState">
        ///     <para xml:lang="en">The active combat state in which the event occurred.</para>
        ///     <para xml:lang="zh-CN">事件发生时所处的当前战斗状态。</para>
        /// </param>
        /// <param name="player">
        ///     <para xml:lang="en">The player whose secondary resource was involved.</para>
        ///     <para xml:lang="zh-CN">涉及该次级资源事件的玩家。</para>
        /// </param>
        /// <param name="definition">
        ///     <para xml:lang="en">The definition of the affected secondary resource.</para>
        ///     <para xml:lang="zh-CN">所涉及次级资源的定义。</para>
        /// </param>
        /// <param name="source">
        ///     <para xml:lang="en">The optional model that caused the event.</para>
        ///     <para xml:lang="zh-CN">引发该事件的可选模型。</para>
        /// </param>
        protected SecondaryResourceHistoryEntry(
            CombatStateLike combatState,
            Player player,
            SecondaryResourceDefinition definition,
            AbstractModel? source)
        {
            _combatState = combatState;
            Player = player;
            Definition = definition;
            Source = source;
            RoundNumber = combatState.RoundNumber;
            CurrentSide = combatState.CurrentSide;

            foreach (var p in combatState.Players)
                if (p.PlayerCombatState != null)
                    _playerTurnNumbers[p.NetId] = p.PlayerCombatState.TurnNumber;
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the player whose resource was involved.</para>
        ///     <para xml:lang="zh-CN">获取涉及该资源事件的玩家。</para>
        /// </summary>
        public Player Player { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the definition of the affected secondary resource.</para>
        ///     <para xml:lang="zh-CN">获取所涉及次级资源的定义。</para>
        /// </summary>
        public SecondaryResourceDefinition Definition { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the model that caused the event, or <see langword="null" /> if unknown.</para>
        ///     <para xml:lang="zh-CN">获取引发该事件的模型；未知时为 <see langword="null" />。</para>
        /// </summary>
        public AbstractModel? Source { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the combat round number recorded when this entry was created.</para>
        ///     <para xml:lang="zh-CN">获取创建该条目时记录的战斗轮数。</para>
        /// </summary>
        public int RoundNumber { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the active combat side recorded when this entry was created.</para>
        ///     <para xml:lang="zh-CN">获取创建该条目时记录的当前行动方。</para>
        /// </summary>
        public CombatSide CurrentSide { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets a human-readable diagnostic description of this entry.</para>
        ///     <para xml:lang="zh-CN">获取供诊断使用的可读条目说明。</para>
        /// </summary>
        public abstract string Description { get; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Determines whether this entry occurred during the current turn of the same combat state.
        ///     </para>
        ///     <para xml:lang="zh-CN">判断该条目是否发生在同一场战斗的当前回合。</para>
        /// </summary>
        /// <param name="state">
        ///     <para xml:lang="en">The combat state to compare against, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">要进行比对的战斗状态，或为 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="state" /> is the same combat instance on the same round,
        ///         side, and per-player turn numbers; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         如果 <paramref name="state" /> 属于同一场战斗实例且轮数、行动方及各玩家回合数均一致，则返回
        ///         <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool HappenedThisTurn(CombatStateLike? state)
        {
            if (state == null || !ReferenceEquals(_combatState, state) ||
                RoundNumber != state.RoundNumber || CurrentSide != state.CurrentSide)
                return false;

            foreach (var (playerId, turnNumber) in _playerTurnNumbers)
            {
                var player = state.GetPlayer(playerId);
                if (player?.PlayerCombatState?.TurnNumber != turnNumber)
                    return false;
            }

            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Determines whether this entry occurred during <paramref name="player" />'s previous turn in the same
        ///         combat.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         判断该条目是否发生在同一场战斗中 <paramref name="player" /> 的上一回合。
        ///     </para>
        /// </summary>
        /// <param name="player">
        ///     <para xml:lang="en">The player whose previous turn is checked.</para>
        ///     <para xml:lang="zh-CN">要检查其上一回合的玩家。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the entry belongs to <paramref name="player" />'s current combat and
        ///         immediately preceding turn number; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         如果该条目属于 <paramref name="player" /> 当前战斗且对应其紧邻的上一回合编号，则返回
        ///         <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool HappenedLastPlayerTurn(Player player)
        {
            ArgumentNullException.ThrowIfNull(player);
            return ReferenceEquals(_combatState, player.Creature.CombatState) &&
                   _playerTurnNumbers.TryGetValue(player.NetId, out var turnNumber) &&
                   player.PlayerCombatState?.TurnNumber - 1 == turnNumber;
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Records a change to a resource's current amount.</para>
    ///     <para xml:lang="zh-CN">记录资源当前数量的变化。</para>
    /// </summary>
    public sealed class SecondaryResourceChangedEntry : SecondaryResourceHistoryEntry
    {
        internal SecondaryResourceChangedEntry(CombatStateLike combatState, SecondaryResourceChangeContext context)
            : base(combatState, context.Player, context.Definition, context.Source)
        {
            OldAmount = context.OldAmount;
            NewAmount = context.NewAmount;
            Delta = context.Delta;
            Reason = context.Reason;
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the amount before the change.</para>
        ///     <para xml:lang="zh-CN">获取变化前的数量。</para>
        /// </summary>
        public int OldAmount { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the amount after the change.</para>
        ///     <para xml:lang="zh-CN">获取变化后的数量。</para>
        /// </summary>
        public int NewAmount { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the saturating signed amount delta.</para>
        ///     <para xml:lang="zh-CN">获取饱和带符号数量差值。</para>
        /// </summary>
        public int Delta { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the reason assigned to the change.</para>
        ///     <para xml:lang="zh-CN">获取为本次变化指定的原因。</para>
        /// </summary>
        public SecondaryResourceChangeReason Reason { get; }

        /// <inheritdoc />
        public override string Description =>
            $"{Player.Character.Id.Entry} changed {Definition.Id} by {Delta} ({OldAmount}->{NewAmount})";
    }

    /// <summary>
    ///     <para xml:lang="en">Records resource paid by a card or direct command.</para>
    ///     <para xml:lang="zh-CN">记录由卡牌或直接命令支付的资源。</para>
    /// </summary>
    public sealed class SecondaryResourceSpentEntry : SecondaryResourceHistoryEntry
    {
        internal SecondaryResourceSpentEntry(CombatStateLike combatState, SecondaryResourceSpendContext context)
            : base(combatState, context.Player, context.Definition, context.Source)
        {
            Card = context.Card;
            Amount = context.Amount;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the card associated with the payment, or <see langword="null" /> for a direct spend without a card.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取与本次支付关联的卡牌；不涉及卡牌的直接支付时为 <see langword="null" />。</para>
        /// </summary>
        public CardModel? Card { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the resource amount paid.</para>
        ///     <para xml:lang="zh-CN">获取支付的数量。</para>
        /// </summary>
        public int Amount { get; }

        /// <inheritdoc />
        public override string Description =>
            $"{Player.Character.Id.Entry} spent {Amount} {Definition.Id}";
    }

    /// <summary>
    ///     <para xml:lang="en">Records a resource reset performed by a policy or command.</para>
    ///     <para xml:lang="zh-CN">记录由策略或命令执行的资源重置。</para>
    /// </summary>
    public sealed class SecondaryResourceResetEntry : SecondaryResourceHistoryEntry
    {
        internal SecondaryResourceResetEntry(CombatStateLike combatState, SecondaryResourceChangeContext context)
            : base(combatState, context.Player, context.Definition, context.Source)
        {
            OldAmount = context.OldAmount;
            NewAmount = context.NewAmount;
            Reason = context.Reason;
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the amount before the reset.</para>
        ///     <para xml:lang="zh-CN">获取重置前的数量。</para>
        /// </summary>
        public int OldAmount { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the amount after the reset.</para>
        ///     <para xml:lang="zh-CN">获取重置后的数量。</para>
        /// </summary>
        public int NewAmount { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the reason assigned to the reset.</para>
        ///     <para xml:lang="zh-CN">获取为本次重置指定的原因。</para>
        /// </summary>
        public SecondaryResourceChangeReason Reason { get; }

        /// <inheritdoc />
        public override string Description =>
            $"{Player.Character.Id.Entry} reset {Definition.Id} ({OldAmount}->{NewAmount})";
    }

    internal sealed class SecondaryResourceHistoryBag
    {
        private readonly List<SecondaryResourceHistoryEntry> _entries = [];

        public IReadOnlyList<SecondaryResourceHistoryEntry> Entries => _entries;

        public void Add(SecondaryResourceHistoryEntry entry)
        {
            _entries.Add(entry);
        }

        public void Clear()
        {
            _entries.Clear();
        }
    }
}

using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.Performance.Patches;

namespace STS2RitsuLib.Performance
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides version-validated membership and side-index tracking for <see cref="CardPile" />,
    ///         <see cref="CombatState" />, and <see cref="RunState" /> card collections.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为 <see cref="CardPile" />、<see cref="CombatState" /> 和 <see cref="RunState" />
    ///         中的卡牌集合提供带版本校验的成员关系与辅助索引跟踪。
    ///     </para>
    /// </summary>
    internal static class CardContainerIndex
    {
        private static readonly AccessTools.FieldRef<CardPile, List<CardModel>> PileCardsRef =
            AccessTools.FieldRefAccess<CardPile, List<CardModel>>("_cards");

        private static readonly AccessTools.FieldRef<CombatState, List<CardModel>> CombatAllCardsRef =
            AccessTools.FieldRefAccess<CombatState, List<CardModel>>("_allCards");

        private static readonly AccessTools.FieldRef<RunState, List<CardModel>> RunAllCardsRef =
            AccessTools.FieldRefAccess<RunState, List<CardModel>>("_allCards");

        private static readonly AccessTools.FieldRef<CardModel, Player?> CardOwnerRef =
            AccessTools.FieldRefAccess<CardModel, Player?>("_owner");

        private static readonly ConditionalWeakTable<CardPile, PileState> PileStates = [];
        private static readonly ConditionalWeakTable<List<CardModel>, ScopeState> ScopeStates = [];

        private static readonly AccessTools.FieldRef<List<CardModel>, int> ListVersionRef =
            AccessTools.FieldRefAccess<List<CardModel>, int>("_version");

        internal static int GetListVersion(List<CardModel> list)
        {
            return ListVersionRef(list);
        }

        internal static List<CardModel> GetPileCards(CardPile pile)
        {
            return PileCardsRef(pile);
        }

        internal static List<CardModel> GetCombatAllCards(CombatState state)
        {
            return CombatAllCardsRef(state);
        }

        internal static List<CardModel> GetRunAllCards(RunState state)
        {
            return RunAllCardsRef(state);
        }

        internal static Player? GetCardOwner(CardModel card)
        {
            return CardOwnerRef(card);
        }

        internal static bool PileContains(CardPile pile, CardModel card)
        {
            var cards = PileCardsRef(pile);
            var state = PileStates.GetOrCreateValue(pile);
            return state.Contains(cards, card);
        }

        internal static CardPile? FindPileForCard(IEnumerable<CardPile> piles, CardModel card)
        {
            foreach (var pile in piles)
                if (PileContains(pile, card))
                    return pile;

            return null;
        }

        internal static void CommitPileAdd(CardPile pile, CardModel card)
        {
            var cards = PileCardsRef(pile);
            var version = ListVersionRef(cards);
            NetCombatCardDbIncrementalState.OnPileAdd(pile, version, card);

            if (PileStates.TryGetValue(pile, out var state))
                state.CommitAdd(cards, card);
        }

        internal static void CommitPileRemove(bool removed, CardPile pile, CardModel card)
        {
            var cards = PileCardsRef(pile);
            var version = ListVersionRef(cards);
            NetCombatCardDbIncrementalState.OnPileRemove(pile, removed, version, card);

            if (PileStates.TryGetValue(pile, out var state))
                state.CommitRemove(removed, cards, card);
        }

        internal static void CommitPileReorder(CardPile pile)
        {
            var cards = PileCardsRef(pile);
            var version = ListVersionRef(cards);
            NetCombatCardDbIncrementalState.OnPileReorder(pile, version);

            if (PileStates.TryGetValue(pile, out var state))
                state.CommitReorder(cards);
        }

        internal static void CommitPileCleared(CardPile pile)
        {
            var cards = PileCardsRef(pile);
            var version = ListVersionRef(cards);
            NetCombatCardDbIncrementalState.OnPileCleared(pile, version);

            if (PileStates.TryGetValue(pile, out var state))
                state.CommitCleared(cards);
        }

        internal static void InvalidatePile(CardPile pile)
        {
            if (PileStates.TryGetValue(pile, out var state))
                state.Invalidate();
        }

        internal static bool ScopeContains(List<CardModel> allCards, CardModel card)
        {
            if (allCards.Count == 0)
            {
                if (ScopeStates.TryGetValue(allCards, out var emptyState))
                    emptyState.Clear();
                return false;
            }

            var state = ScopeStates.GetOrCreateValue(allCards);
            return state.Contains(allCards, card);
        }

        internal static void CommitScopeAdd(List<CardModel> allCards, CardModel card)
        {
            if (!ScopeStates.TryGetValue(allCards, out var state))
                return;

            state.CommitAdd(allCards, card);
        }

        internal static void CommitScopeRemove(bool removed, List<CardModel> allCards, CardModel card)
        {
            if (!ScopeStates.TryGetValue(allCards, out var state))
                return;

            state.CommitRemove(removed, allCards, card);
        }

        internal static void InvalidateScope(List<CardModel> allCards)
        {
            if (ScopeStates.TryGetValue(allCards, out var state))
                state.Invalidate();
        }

        internal static void PreallocatePile(CardPile pile, int additionalCount)
        {
            if (additionalCount <= 0)
                return;

            var cards = PileCardsRef(pile);
            var targetCapacity = checked(cards.Count + additionalCount);
            if (cards.Capacity < targetCapacity)
                cards.EnsureCapacity(targetCapacity);

            var state = PileStates.GetOrCreateValue(pile);
            state.EnsureMembershipCapacity(targetCapacity);
        }

        internal static void PreallocateScope(List<CardModel> allCards, int additionalCount)
        {
            if (additionalCount <= 0)
                return;

            var targetCapacity = checked(allCards.Count + additionalCount);
            if (allCards.Capacity < targetCapacity)
                allCards.EnsureCapacity(targetCapacity);

            if (ScopeStates.TryGetValue(allCards, out var state))
                state.EnsureMembershipCapacity(targetCapacity);
        }

        internal static bool TryGetPileRecalculableEnchantedCards(CardPile pile,
            out IReadOnlyList<CardModel> enchantedCards)
        {
            var cards = PileCardsRef(pile);
            if (cards.Count == 0)
            {
                if (PileStates.TryGetValue(pile, out var emptyState))
                    emptyState.CommitCleared(cards);
                enchantedCards = [];
                return true;
            }

            var state = PileStates.GetOrCreateValue(pile);
            return state.TryGetRecalculableEnchantedCards(cards, out enchantedCards);
        }

        internal static IReadOnlyList<CardModel> GetFilteredCardsForHookQuery(CardPile pile, HookQueryFilter query)
        {
            var cards = PileCardsRef(pile);
            if (cards.Count == 0)
            {
                if (PileStates.TryGetValue(pile, out var emptyState))
                    emptyState.CommitCleared(cards);
                return [];
            }

            var state = PileStates.GetOrCreateValue(pile);
            return state.GetFilteredCardsForHookQuery(cards, query);
        }

        internal static void NotifyCardDerivedStateChanged(CardModel card)
        {
            var owner = CardOwnerRef(card);
            if (owner == null)
                return;

            foreach (var pile in owner.Piles)
            {
                if (!PileStates.TryGetValue(pile, out var state))
                    continue;

                if (state.Contains(PileCardsRef(pile), card))
                    state.MarkDerivedDirty();
            }
        }

        internal sealed class PileState
        {
            private const int SmallBucketDirectRemoveThreshold = 32;

            private readonly Lock _gate = new();
            private readonly Dictionary<int, SlotBucket> _cardsByHookSlot = [];
            private readonly SlotBucket _recalculableEnchantedBucket = new();
            private readonly SlotBucket _specialHookBucket = new();
            private readonly ulong[] _hookUnionWords = new ulong[ModelHookIndex.MaskWordCount];
            private readonly HashSet<Type> _presentModelTypes = [];
            private readonly HashSet<CardModel> _set = [];
            private bool _hasUnsafeRecalculableEnchantment;
            private int _derivedEpoch;
            private List<CardModel>? _derivedList;
            private bool _derivedSynced;
            private int _derivedVersion;
            private Dictionary<CardModel, int>? _duplicates;
            private bool _hasSpecialHookCards;
            private int _lastVersion;
            private List<CardModel>? _trackedList;

            internal void EnsureMembershipCapacity(int capacity)
            {
                if (capacity <= 0)
                    return;

                lock (_gate)
                {
                    _set.EnsureCapacity(capacity);
                }
            }

            internal bool Contains(List<CardModel> cards, CardModel card)
            {
                lock (_gate)
                {
                    EnsureSyncedLocked(cards);
                    return _set.Contains(card);
                }
            }

            internal void CommitAdd(List<CardModel> cards, CardModel card)
            {
                lock (_gate)
                {
                    var version = ListVersionRef(cards);
                    var expectedPrev = unchecked(version - 1);
                    if (ReferenceEquals(_trackedList, cards) && _lastVersion == expectedPrev)
                    {
                        AddToMembership(card);
                        _lastVersion = version;
                        if (_derivedSynced)
                        {
                            if (ReferenceEquals(_derivedList, cards) &&
                                _derivedVersion == expectedPrev &&
                                _derivedEpoch == ModelHookIndex.GlobalEpoch)
                            {
                                var appendedAtEnd = cards.Count > 0 && ReferenceEquals(cards[^1], card);
                                TrackCardModelTypes(card);

                                switch (ModelHookIndex.GetEnchantmentRecalculateValuesState(card.Enchantment))
                                {
                                    case ModelHookIndex.RecalculateValuesState.UnsafeActive:
                                        _hasUnsafeRecalculableEnchantment = true;
                                        break;
                                    case ModelHookIndex.RecalculateValuesState.SafeActive:
                                        AppendOrMarkBucket(_recalculableEnchantedBucket, card, appendedAtEnd);
                                        break;
                                }

                                if (ModelHookIndex.IsCardHookCandidate(card, out var effectiveMask, out var isSpecial))
                                {
                                    effectiveMask.OrInto(_hookUnionWords);
                                    foreach (var slot in effectiveMask.EnumerateSlots())
                                        AppendOrMarkBucket(GetOrCreateSlotBucket(slot), card, appendedAtEnd);

                                    if (isSpecial)
                                    {
                                        _hasSpecialHookCards = true;
                                        AppendOrMarkBucket(_specialHookBucket, card, appendedAtEnd);
                                    }
                                }

                                _derivedVersion = version;
                            }
                            else
                            {
                                InvalidateDerivedLocked();
                            }
                        }

                        return;
                    }

                    InvalidateLocked();
                }
            }

            internal void CommitRemove(bool removed, List<CardModel> cards, CardModel card)
            {
                if (!removed)
                    return;

                lock (_gate)
                {
                    var version = ListVersionRef(cards);
                    var expectedPrev = unchecked(version - 1);
                    if (ReferenceEquals(_trackedList, cards) && _lastVersion == expectedPrev)
                    {
                        var hadDuplicatesBeforeRemove = _duplicates is { Count: > 0 };
                        RemoveFromMembership(card);
                        _lastVersion = version;
                        if (_derivedSynced)
                        {
                            if (ReferenceEquals(_derivedList, cards) &&
                                _derivedVersion == expectedPrev &&
                                _derivedEpoch == ModelHookIndex.GlobalEpoch)
                            {
                                var recalcState = ModelHookIndex.GetEnchantmentRecalculateValuesState(card.Enchantment);
                                if (recalcState == ModelHookIndex.RecalculateValuesState.SafeActive)
                                    RemoveOrMarkBucket(_recalculableEnchantedBucket, card, hadDuplicatesBeforeRemove);

                                if (ModelHookIndex.IsCardHookCandidate(card, out var effectiveMask, out var isSpecial))
                                {
                                    foreach (var slot in effectiveMask.EnumerateSlots())
                                        if (_cardsByHookSlot.TryGetValue(slot, out var bucket))
                                            RemoveOrMarkBucket(bucket, card, hadDuplicatesBeforeRemove);

                                    if (isSpecial)
                                        RemoveOrMarkBucket(_specialHookBucket, card, hadDuplicatesBeforeRemove);
                                }

                                _derivedVersion = version;
                            }
                            else
                            {
                                InvalidateDerivedLocked();
                            }
                        }

                        return;
                    }

                    InvalidateLocked();
                }
            }

            internal void CommitReorder(List<CardModel> cards)
            {
                lock (_gate)
                {
                    var version = ListVersionRef(cards);
                    var expectedPrev = unchecked(version - 2);
                    if (ReferenceEquals(_trackedList, cards) && _lastVersion == expectedPrev)
                    {
                        _lastVersion = version;
                        if (_derivedSynced && ReferenceEquals(_derivedList, cards) &&
                            _derivedVersion == expectedPrev &&
                            _derivedEpoch == ModelHookIndex.GlobalEpoch &&
                            !_hasUnsafeRecalculableEnchantment &&
                            _recalculableEnchantedBucket.IsCleanAndEmpty &&
                            !_hasSpecialHookCards &&
                            _cardsByHookSlot.Count == 0)
                            _derivedVersion = version;
                        else
                            InvalidateDerivedLocked();
                        return;
                    }

                    InvalidateLocked();
                }
            }

            internal void CommitCleared(List<CardModel> cards)
            {
                lock (_gate)
                {
                    _set.Clear();
                    _duplicates?.Clear();
                    _trackedList = cards;
                    _lastVersion = ListVersionRef(cards);
                    ClearDerivedBuckets();
                    _presentModelTypes.Clear();
                    Array.Clear(_hookUnionWords);
                    _hasSpecialHookCards = false;
                    _hasUnsafeRecalculableEnchantment = false;
                    _derivedList = cards;
                    _derivedVersion = _lastVersion;
                    _derivedEpoch = ModelHookIndex.GlobalEpoch;
                    _derivedSynced = true;
                }
            }

            internal void Invalidate()
            {
                lock (_gate)
                {
                    InvalidateLocked();
                }
            }

            internal void MarkDerivedDirty()
            {
                lock (_gate)
                {
                    InvalidateDerivedLocked();
                }
            }

            internal bool TryGetRecalculableEnchantedCards(List<CardModel> cards,
                out IReadOnlyList<CardModel> enchantedCards)
            {
                lock (_gate)
                {
                    EnsureDerivedSyncedLocked(cards);
                    if (_hasUnsafeRecalculableEnchantment)
                    {
                        enchantedCards = [];
                        return false;
                    }

                    enchantedCards = GetMaterializedRecalculableEnchanted(cards).GetSnapshot();
                    return true;
                }
            }

            internal IReadOnlyList<CardModel> GetFilteredCardsForHookQuery(List<CardModel> cards, HookQueryFilter query)
            {
                lock (_gate)
                {
                    EnsureDerivedSyncedLocked(cards);

                    if (query.InterfaceType != null)
                    {
                        var interfaceType = query.InterfaceType;
                        var anyDirectTypeMatches = false;
                        // ReSharper disable once ForeachCanBeConvertedToQueryUsingAnotherGetEnumerator
                        foreach (var modelType in _presentModelTypes)
                            if (ModelHookIndex.ImplementsInterface(modelType, interfaceType))
                            {
                                anyDirectTypeMatches = true;
                                break;
                            }

                        if (!anyDirectTypeMatches)
                        {
                            if (!_hasSpecialHookCards)
                                return [];

                            return GetMaterializedSpecialHookCards(cards).GetSnapshot();
                        }

                        List<CardModel>? matched = null;
                        foreach (var card in cards)
                        {
                            if (!ModelHookIndex.MatchesInterfaceQuery(card, interfaceType))
                                continue;

                            matched ??= [];
                            matched.Add(card);
                        }

                        return matched ?? (IReadOnlyList<CardModel>)[];
                    }

                    if (!_hasSpecialHookCards && !query.HookMask.IntersectsWords(_hookUnionWords))
                        return [];

                    var specialBucket = _hasSpecialHookCards
                        ? GetMaterializedSpecialHookCards(cards)
                        : null;
                    var specialCards = specialBucket?.Cards;

                    if (query.HookMask.TryGetSingleSlot(out var singleSlot))
                    {
                        var slotBucket = _cardsByHookSlot.TryGetValue(singleSlot, out var singleBucket)
                            ? GetMaterializedSlotCards(cards, singleSlot, singleBucket)
                            : null;
                        var slotCards = slotBucket?.Cards;

                        if (specialCards == null || specialCards.Count == 0)
                            return slotBucket != null ? slotBucket.GetSnapshot() : [];

                        if (slotCards == null || slotCards.Count == 0)
                            return specialBucket!.GetSnapshot();

                        if (slotCards.Count >= cards.Count || specialCards.Count >= cards.Count)
                            return [.. cards];

                        return MergeInPileOrder(cards, slotCards, specialCards);
                    }

                    var singleResultBucket = specialCards is { Count: > 0 } ? specialBucket : null;
                    HashSet<CardModel>? mergedCandidates = null;

                    foreach (var slot in query.HookMask.EnumerateSlots())
                    {
                        if (!_cardsByHookSlot.TryGetValue(slot, out var bucket))
                            continue;

                        var materializedBucket = GetMaterializedSlotCards(cards, slot, bucket);
                        var slotCards = materializedBucket.Cards;
                        if (slotCards.Count == 0)
                            continue;

                        if (slotCards.Count >= cards.Count)
                            return [.. cards];

                        if (singleResultBucket == null)
                        {
                            singleResultBucket = materializedBucket;
                            continue;
                        }

                        if (mergedCandidates == null)
                        {
                            mergedCandidates = new(ReferenceEqualityComparer.Instance);
                            foreach (var existing in singleResultBucket.Cards)
                                mergedCandidates.Add(existing);
                        }

                        foreach (var candidate in slotCards)
                            mergedCandidates.Add(candidate);
                    }

                    if (mergedCandidates == null)
                        return singleResultBucket != null ? singleResultBucket.GetSnapshot() : [];

                    return CollectInPileOrder(cards, mergedCandidates);
                }
            }

            private void InvalidateLocked()
            {
                _trackedList = null;
                _set.Clear();
                _duplicates?.Clear();
                InvalidateDerivedLocked();
            }

            private void InvalidateDerivedLocked()
            {
                _derivedSynced = false;
                _derivedList = null;
                _hasSpecialHookCards = false;
                _hasUnsafeRecalculableEnchantment = false;
                ClearDerivedBuckets();
                _presentModelTypes.Clear();
                Array.Clear(_hookUnionWords);
            }

            private static IReadOnlyList<CardModel> MergeInPileOrder(
                List<CardModel> cards,
                IReadOnlyList<CardModel> first,
                IReadOnlyList<CardModel> second)
            {
                var candidates = new HashSet<CardModel>(first.Count + second.Count, ReferenceEqualityComparer.Instance);
                foreach (var card in first)
                    candidates.Add(card);
                foreach (var card in second)
                    candidates.Add(card);

                return CollectInPileOrder(cards, candidates);
            }

            private static IReadOnlyList<CardModel> CollectInPileOrder(
                List<CardModel> cards,
                HashSet<CardModel> candidates)
            {
                if (candidates.Count == 0)
                    return [];

                if (candidates.Count >= cards.Count)
                {
                    var allMatched = true;
                    // ReSharper disable once ForeachCanBeConvertedToQueryUsingAnotherGetEnumerator
                    foreach (var card in cards)
                        if (!candidates.Contains(card))
                        {
                            allMatched = false;
                            break;
                        }

                    if (allMatched)
                        return [.. cards];
                }

                var ordered = new List<CardModel>(Math.Min(cards.Count, candidates.Count));
                // ReSharper disable once ForeachCanBeConvertedToQueryUsingAnotherGetEnumerator
                foreach (var card in cards)
                    if (candidates.Contains(card))
                        ordered.Add(card);

                return ordered;
            }

            private SlotBucket GetOrCreateSlotBucket(int slot)
            {
                if (_cardsByHookSlot.TryGetValue(slot, out var bucket))
                    return bucket;

                bucket = new();
                _cardsByHookSlot[slot] = bucket;
                return bucket;
            }

            private static void AppendOrMarkBucket(SlotBucket bucket, CardModel card, bool appendedAtEnd)
            {
                if (!appendedAtEnd || bucket.NeedsFullRebuild || bucket.RemoveOnlyDirty)
                {
                    bucket.MarkFullRebuild();
                    return;
                }

                bucket.AddCard(card);
            }

            private static void RemoveOrMarkBucket(SlotBucket bucket, CardModel card, bool hasDuplicates)
            {
                if (bucket.NeedsFullRebuild)
                    return;

                if (hasDuplicates)
                {
                    bucket.MarkFullRebuild();
                    return;
                }

                if (bucket is { RemoveOnlyDirty: false, Cards.Count: <= SmallBucketDirectRemoveThreshold })
                {
                    bucket.RemoveCard(card);
                    return;
                }

                bucket.MarkRemoveOnlyDirty();
            }

            private SlotBucket GetMaterializedRecalculableEnchanted(List<CardModel> cards)
            {
                if (_recalculableEnchantedBucket.NeedsFullRebuild)
                {
                    _recalculableEnchantedBucket.Cards.Clear();
                    foreach (var card in cards)
                        if (ModelHookIndex.GetEnchantmentRecalculateValuesState(card.Enchantment) ==
                            ModelHookIndex.RecalculateValuesState.SafeActive)
                            _recalculableEnchantedBucket.Cards.Add(card);

                    _recalculableEnchantedBucket.FinishMutation();
                }
                else if (_recalculableEnchantedBucket.RemoveOnlyDirty)
                {
                    CompactBucketInPlace(_recalculableEnchantedBucket);
                }

                return _recalculableEnchantedBucket;
            }

            private SlotBucket GetMaterializedSpecialHookCards(List<CardModel> cards)
            {
                if (_specialHookBucket.NeedsFullRebuild)
                {
                    _specialHookBucket.Cards.Clear();
                    foreach (var card in cards)
                        if (ModelHookIndex.IsCardHookCandidate(card, out _, out var isSpecial) && isSpecial)
                            _specialHookBucket.Cards.Add(card);

                    _specialHookBucket.FinishMutation();
                }
                else if (_specialHookBucket.RemoveOnlyDirty)
                {
                    CompactBucketInPlace(_specialHookBucket);
                }

                if (_specialHookBucket.Cards.Count == 0)
                    _hasSpecialHookCards = false;

                return _specialHookBucket;
            }

            private SlotBucket GetMaterializedSlotCards(List<CardModel> cards, int slot,
                SlotBucket bucket)
            {
                if (bucket.NeedsFullRebuild)
                {
                    bucket.Cards.Clear();
                    foreach (var card in cards)
                        if (ModelHookIndex.IsCardHookCandidate(card, out var effectiveMask, out _) &&
                            effectiveMask.ContainsSlot(slot))
                            bucket.Cards.Add(card);

                    bucket.FinishMutation();
                }
                else if (bucket.RemoveOnlyDirty)
                {
                    CompactBucketInPlace(bucket);
                }

                if (bucket.Cards.Count == 0)
                    _hookUnionWords[slot >> 6] &= ~(1UL << (slot & 63));

                return bucket;
            }

            private void CompactBucketInPlace(SlotBucket bucket)
            {
                var list = bucket.Cards;
                var writeIndex = 0;
                for (var readIndex = 0; readIndex < list.Count; readIndex++)
                {
                    var card = list[readIndex];
                    if (_set.Contains(card))
                        list[writeIndex++] = card;
                }

                if (writeIndex < list.Count)
                    list.RemoveRange(writeIndex, list.Count - writeIndex);

                bucket.FinishMutation();
            }

            private void ClearDerivedBuckets()
            {
                _recalculableEnchantedBucket.Clear();
                _specialHookBucket.Clear();
                foreach (var bucket in _cardsByHookSlot.Values)
                    bucket.Clear();
                _cardsByHookSlot.Clear();
            }

            private sealed class SlotBucket
            {
                internal readonly List<CardModel> Cards = [];
                private CardModel[]? _cachedSnapshot;
                internal bool NeedsFullRebuild;
                internal bool RemoveOnlyDirty;

                internal bool IsCleanAndEmpty => !NeedsFullRebuild && !RemoveOnlyDirty && Cards.Count == 0;

                internal void AddCard(CardModel card)
                {
                    Cards.Add(card);
                    _cachedSnapshot = null;
                }

                internal void RemoveCard(CardModel card)
                {
                    if (Cards.Remove(card))
                        _cachedSnapshot = null;
                }

                internal void MarkFullRebuild()
                {
                    NeedsFullRebuild = true;
                    RemoveOnlyDirty = false;
                    _cachedSnapshot = null;
                }

                internal void MarkRemoveOnlyDirty()
                {
                    RemoveOnlyDirty = true;
                    _cachedSnapshot = null;
                }

                internal void FinishMutation()
                {
                    NeedsFullRebuild = false;
                    RemoveOnlyDirty = false;
                    _cachedSnapshot = null;
                }

                internal CardModel[] GetSnapshot()
                {
                    if (Cards.Count == 0)
                        return [];

                    return _cachedSnapshot ??= [.. Cards];
                }

                internal void Clear()
                {
                    Cards.Clear();
                    NeedsFullRebuild = false;
                    RemoveOnlyDirty = false;
                    _cachedSnapshot = null;
                }
            }

            private void TrackCardModelTypes(CardModel card)
            {
                _presentModelTypes.Add(card.GetType());
                if (card.Enchantment != null)
                    _presentModelTypes.Add(card.Enchantment.GetType());
                if (card.Affliction != null)
                    _presentModelTypes.Add(card.Affliction.GetType());
            }

            private void EnsureDerivedSyncedLocked(List<CardModel> cards)
            {
                EnsureSyncedLocked(cards);

                var version = ListVersionRef(cards);
                var epoch = ModelHookIndex.GlobalEpoch;
                if (_derivedSynced && ReferenceEquals(_derivedList, cards) &&
                    _derivedVersion == version && _derivedEpoch == epoch)
                    return;

                ClearDerivedBuckets();
                _presentModelTypes.Clear();
                Array.Clear(_hookUnionWords);
                _hasSpecialHookCards = false;
                _hasUnsafeRecalculableEnchantment = false;

                foreach (var card in cards)
                {
                    TrackCardModelTypes(card);
                    switch (ModelHookIndex.GetEnchantmentRecalculateValuesState(card.Enchantment))
                    {
                        case ModelHookIndex.RecalculateValuesState.UnsafeActive:
                            _hasUnsafeRecalculableEnchantment = true;
                            break;
                        case ModelHookIndex.RecalculateValuesState.SafeActive:
                            _recalculableEnchantedBucket.Cards.Add(card);
                            break;
                    }

                    if (ModelHookIndex.IsCardHookCandidate(card, out var effectiveMask, out var isSpecial))
                    {
                        effectiveMask.OrInto(_hookUnionWords);
                        foreach (var slot in effectiveMask.EnumerateSlots())
                            GetOrCreateSlotBucket(slot).Cards.Add(card);

                        if (isSpecial)
                        {
                            _hasSpecialHookCards = true;
                            _specialHookBucket.Cards.Add(card);
                        }
                    }
                }

                _derivedList = cards;
                _derivedVersion = version;
                _derivedEpoch = epoch;
                _derivedSynced = true;
            }

            private void EnsureSyncedLocked(List<CardModel> cards)
            {
                var version = ListVersionRef(cards);
                if (ReferenceEquals(_trackedList, cards) && _lastVersion == version)
                    return;

                InvalidateDerivedLocked();
                _set.Clear();
                _duplicates?.Clear();
                var count = cards.Count;
                if (count > 0)
                {
                    _set.EnsureCapacity(count);
                    for (var i = 0; i < count; i++)
                        AddToMembership(cards[i]);
                }

                _trackedList = cards;
                _lastVersion = version;
            }

            private void AddToMembership(CardModel card)
            {
                if (_set.Add(card))
                    return;

                _duplicates ??= [];
                _duplicates[card] = _duplicates.TryGetValue(card, out var count) ? count + 1 : 2;
            }

            private void RemoveFromMembership(CardModel card)
            {
                if (_duplicates != null && _duplicates.TryGetValue(card, out var count))
                {
                    if (count <= 2)
                        _duplicates.Remove(card);
                    else
                        _duplicates[card] = count - 1;
                    return;
                }

                _set.Remove(card);
            }
        }

        private sealed class ScopeState
        {
            private readonly Lock _gate = new();
            private readonly HashSet<CardModel> _set = [];
            private Dictionary<CardModel, int>? _duplicates;
            private int _lastVersion;
            private List<CardModel>? _trackedList;

            internal void EnsureMembershipCapacity(int capacity)
            {
                if (capacity <= 0)
                    return;

                lock (_gate)
                {
                    _set.EnsureCapacity(capacity);
                }
            }

            internal bool Contains(List<CardModel> cards, CardModel card)
            {
                lock (_gate)
                {
                    EnsureSyncedLocked(cards);
                    return _set.Contains(card);
                }
            }

            internal void CommitAdd(List<CardModel> cards, CardModel card)
            {
                lock (_gate)
                {
                    var version = ListVersionRef(cards);
                    if (ReferenceEquals(_trackedList, cards) && version == unchecked(_lastVersion + 1))
                    {
                        AddToMembership(card);
                        _lastVersion = version;
                        return;
                    }

                    InvalidateLocked();
                }
            }

            internal void CommitRemove(bool removed, List<CardModel> cards, CardModel card)
            {
                if (!removed)
                    return;

                lock (_gate)
                {
                    var version = ListVersionRef(cards);
                    if (ReferenceEquals(_trackedList, cards) && version == unchecked(_lastVersion + 1))
                    {
                        RemoveFromMembership(card);
                        _lastVersion = version;
                        return;
                    }

                    InvalidateLocked();
                }
            }

            internal void Invalidate()
            {
                lock (_gate)
                {
                    InvalidateLocked();
                }
            }

            internal void Clear()
            {
                lock (_gate)
                {
                    InvalidateLocked();
                }
            }

            private void InvalidateLocked()
            {
                _trackedList = null;
                _set.Clear();
                _duplicates?.Clear();
            }

            private void EnsureSyncedLocked(List<CardModel> cards)
            {
                var version = ListVersionRef(cards);
                if (ReferenceEquals(_trackedList, cards) && _lastVersion == version)
                    return;

                _set.Clear();
                _duplicates?.Clear();
                var count = cards.Count;
                if (count > 0)
                {
                    _set.EnsureCapacity(count);
                    for (var i = 0; i < count; i++)
                        AddToMembership(cards[i]);
                }

                _trackedList = cards;
                _lastVersion = version;
            }

            private void AddToMembership(CardModel card)
            {
                if (_set.Add(card))
                    return;

                _duplicates ??= [];
                _duplicates[card] = _duplicates.TryGetValue(card, out var count) ? count + 1 : 2;
            }

            private void RemoveFromMembership(CardModel card)
            {
                if (_duplicates != null && _duplicates.TryGetValue(card, out var count))
                {
                    if (count <= 2)
                        _duplicates.Remove(card);
                    else
                        _duplicates[card] = count - 1;
                    return;
                }

                _set.Remove(card);
            }
        }
    }
}

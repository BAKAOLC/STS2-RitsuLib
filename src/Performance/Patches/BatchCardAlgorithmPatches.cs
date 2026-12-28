using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2RitsuLib.Lifecycle.Patches;
using STS2RitsuLib.Patching.Models;
using STS2RitsuLib.Utils.HarmonyIl;

namespace STS2RitsuLib.Performance.Patches
{
    /// <summary>
    ///     <para xml:lang="en">Provides shared Harmony safety checks and fast field accessors for batch card algorithm transpilers.</para>
    ///     <para xml:lang="zh-CN">为批量卡牌算法指令转换器提供共享的 Harmony 安全性检查与快速字段访问器。</para>
    /// </summary>
    internal static class BatchCardPatchHelpers
    {
        private static readonly Assembly RitsuLibAssembly = typeof(BatchCardPatchHelpers).Assembly;

        internal static readonly AccessTools.FieldRef<CardPile, Action<CardModel>?> PileCardAddedRef =
            AccessTools.FieldRefAccess<CardPile, Action<CardModel>?>("CardAdded");

        internal static readonly AccessTools.FieldRef<CardPile, Action<CardModel>?> PileCardRemovedRef =
            AccessTools.FieldRefAccess<CardPile, Action<CardModel>?>("CardRemoved");

        internal static readonly AccessTools.FieldRef<CardPile, Action?> PileContentsChangedRef =
            AccessTools.FieldRefAccess<CardPile, Action?>("ContentsChanged");

        internal static readonly AccessTools.FieldRef<CardPile, Action?> PileCardAddFinishedRef =
            AccessTools.FieldRefAccess<CardPile, Action?>("CardAddFinished");

        internal static readonly AccessTools.FieldRef<CardPile, Action?> PileCardRemoveFinishedRef =
            AccessTools.FieldRefAccess<CardPile, Action?>("CardRemoveFinished");

        internal static readonly AccessTools.FieldRef<NCombatCardPile, int> CombatPileCurrentCountRef =
            AccessTools.FieldRefAccess<NCombatCardPile, int>("_currentCount");

        internal static bool HasForeignHarmonyPatches(MethodBase? method, bool allowRitsuLibTranspilers = false)
        {
            return HasForeignHarmonyPatchesCore(method, allowRitsuLibTranspilers, allowAnyRitsuLibPatchKind: false);
        }

        internal static bool HasForeignHarmonyPatchAnyKind(MethodBase? method)
        {
            return HasForeignHarmonyPatchesCore(method, allowRitsuLibTranspilers: true,
                allowAnyRitsuLibPatchKind: true);
        }

        private static bool HasForeignHarmonyPatchesCore(
            MethodBase? method,
            bool allowRitsuLibTranspilers,
            bool allowAnyRitsuLibPatchKind)
        {
            if (method == null)
                return !allowAnyRitsuLibPatchKind;

            var patchInfo = Harmony.GetPatchInfo(method);
            if (patchInfo == null)
                return false;

            if (allowAnyRitsuLibPatchKind)
            {
                foreach (var p in patchInfo.Prefixes)
                    if (p.PatchMethod?.DeclaringType?.Assembly != RitsuLibAssembly)
                        return true;

                foreach (var p in patchInfo.Postfixes)
                    if (p.PatchMethod?.DeclaringType?.Assembly != RitsuLibAssembly)
                        return true;

                foreach (var p in patchInfo.Finalizers)
                    if (p.PatchMethod?.DeclaringType?.Assembly != RitsuLibAssembly)
                        return true;

                foreach (var p in patchInfo.Transpilers)
                    if (p.PatchMethod?.DeclaringType?.Assembly != RitsuLibAssembly)
                        return true;

                return false;
            }

            if (patchInfo.Prefixes.Count > 0 || patchInfo.Postfixes.Count > 0 || patchInfo.Finalizers.Count > 0)
                return true;

            if (patchInfo.Transpilers.Count == 0)
                return false;

            if (!allowRitsuLibTranspilers)
                return true;

            foreach (var transpiler in patchInfo.Transpilers)
                if (transpiler.PatchMethod?.DeclaringType?.Assembly != RitsuLibAssembly)
                    return true;

            return false;
        }

        internal sealed class ForeignHarmonyPatchProbe(
            MethodBase? method,
            bool allowRitsuLibTranspilers = false,
            bool allowAnyRitsuLibPatchKind = false)
        {
            private long _cachedState = -1;

            internal bool HasForeignPatches()
            {
                if (method == null)
                    return !allowAnyRitsuLibPatchKind;

                if (!ModelHookIndex.CanTrustPatchInfoObserver)
                    return HasForeignHarmonyPatchesCore(method, allowRitsuLibTranspilers, allowAnyRitsuLibPatchKind);

                var version = ModelHookIndex.PatchInfoVersion;
                var cached = Volatile.Read(ref _cachedState);
                if (cached >= 0 && (int)(cached >> 1) == version)
                    return (cached & 1L) != 0L;

                var computed =
                    HasForeignHarmonyPatchesCore(method, allowRitsuLibTranspilers, allowAnyRitsuLibPatchKind);
                if (!ModelHookIndex.IsCurrentThreadHoldingHarmonyPatchLock() &&
                    ModelHookIndex.PatchInfoVersion == version)
                    Volatile.Write(ref _cachedState, ((long)(uint)version << 1) | (computed ? 1L : 0L));

                return computed;
            }
        }

        internal static bool AreAllContentsChangedSubscribersAudited(Action? contentsChanged)
        {
            if (contentsChanged == null)
                return true;

            foreach (var d in Delegate.EnumerateInvocationList(contentsChanged))
            {
                if (d is { Target: CombatStateTracker, Method.Name: "OnCardPileContentsChanged" })
                    continue;

                if (d.Target?.GetType().DeclaringType == typeof(NetCombatCardDb))
                    continue;

                return false;
            }

            return true;
        }

        internal static bool AreAllRemoveFinishedSubscribersCombatPiles(Action? cardRemoveFinished)
        {
            if (cardRemoveFinished == null)
                return true;

            foreach (var d in Delegate.EnumerateInvocationList(cardRemoveFinished))
                if (d.Target is not NCombatCardPile || d.Method.Name != "RemoveCard")
                    return false;

            return true;
        }

        internal static bool AreAllAddFinishedSubscribersCombatPiles(Action? cardAddFinished)
        {
            if (cardAddFinished == null)
                return true;

            foreach (var d in Delegate.EnumerateInvocationList(cardAddFinished))
                if (d.Target is not NCombatCardPile || d.Method.Name != "AddCard")
                    return false;

            return true;
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Tracks the active <see cref="PlayerCombatState.AfterCombatEnd" /> scope for audited bulk pile clearing
    ///         and trims idle hook listener snapshot buffers on combat exit without bypassing BaseLib postfixes.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         跟踪活动的 <see cref="PlayerCombatState.AfterCombatEnd" /> 作用域以支持受审计的批量清空牌堆，
    ///         并在战斗结束时修剪空闲的钩子监听者快照缓冲区，同时不绕过 BaseLib 后置补丁。
    ///     </para>
    /// </summary>
    internal sealed class PlayerCombatStateAfterCombatEndScopePatch : IPatchMethod
    {
        [ThreadStatic] private static int _afterCombatEndDepth;

        internal static bool IsInAfterCombatEnd => _afterCombatEndDepth > 0;

        public static string PatchId => "perf_player_combat_state_after_combat_end_scope";
        public static string Description => "Track PlayerCombatState.AfterCombatEnd scope for audited bulk pile clear";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(PlayerCombatState), nameof(PlayerCombatState.AfterCombatEnd), Type.EmptyTypes)];
        }

        [HarmonyPriority(Priority.First)]
        public static void Prefix()
        {
            _afterCombatEndDepth++;
        }

        [HarmonyPriority(Priority.Last)]
        public static void Finalizer()
        {
            if (_afterCombatEndDepth > 0)
                _afterCombatEndDepth--;

            if (_afterCombatEndDepth == 0)
                HookListenerSnapshotPatches.TrimIdlePool();
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Adds an <c>O(N)</c> entry-guard bulk clear path to <see cref="CardPile.Clear" /> via
    ///         <see cref="HarmonyIlRewriter.TryInsertEntryEarlyReturn" /> for empty, silent, unsubscribed,
    ///         and audited end-of-combat clears.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         通过 <see cref="HarmonyIlRewriter.TryInsertEntryEarlyReturn" /> 为 <see cref="CardPile.Clear" />
    ///         添加 <c>O(N)</c> 入口保护批量清空路径，适用于空牌堆、静默清空、无订阅者及受审计的战斗结束清空场景。
    ///     </para>
    /// </summary>
    internal sealed class CardPileClearBulkPatch : IPatchMethod
    {
        private static readonly MethodInfo? RemoveInternalMethod =
            AccessTools.Method(typeof(CardPile), nameof(CardPile.RemoveInternal), [typeof(CardModel), typeof(bool)]);

        private static readonly MethodInfo? StateTrackerUnsubscribeCardMethod =
            AccessTools.Method(typeof(CombatStateTracker), nameof(CombatStateTracker.Unsubscribe),
                [typeof(CardModel)]);

        private static readonly BatchCardPatchHelpers.ForeignHarmonyPatchProbe RemoveInternalProbe =
            new(RemoveInternalMethod, allowRitsuLibTranspilers: true);

        private static readonly BatchCardPatchHelpers.ForeignHarmonyPatchProbe StateTrackerUnsubscribeCardProbe =
            new(StateTrackerUnsubscribeCardMethod);

        private static readonly MethodInfo TryBulkClearMethod =
            AccessTools.DeclaredMethod(typeof(CardPileClearBulkPatch), nameof(TryBulkClear))!;

        public static string PatchId => "perf_card_pile_clear_bulk";
        public static string Description => "O(N) bulk CardPile.Clear entry guard via HarmonyIl transpiler";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(CardPile), nameof(CardPile.Clear), [typeof(bool)])];
        }

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
            ILGenerator generator)
        {
            var rewriter = HarmonyIlRewriter.From(instructions);
            rewriter.TryInsertEntryEarlyReturn(
                    "Fast-path CardPile.Clear when bulk clear is safe",
                    generator,
                    [HarmonyIl.Ldarg(0), HarmonyIl.Ldarg(1), HarmonyIl.Call(TryBulkClearMethod)])
                .RequireExactSitesOrAlreadySatisfied();
            return rewriter.InstructionsChecked();
        }

        private static bool TryBulkClear(CardPile pile, bool silent)
        {
            var cards = CardContainerIndex.GetPileCards(pile);
            if (cards.Count == 0)
                return true;

            if (RemoveInternalProbe.HasForeignPatches())
                return false;

            var isCombatPile = pile.IsCombatPile;
            if (isCombatPile && StateTrackerUnsubscribeCardProbe.HasForeignPatches())
                return false;

            if (silent)
            {
                BulkClearCards(pile, cards, isCombatPile);
                return true;
            }

            var cardRemoved = BatchCardPatchHelpers.PileCardRemovedRef(pile);
            var contentsChanged = BatchCardPatchHelpers.PileContentsChangedRef(pile);
            var cardRemoveFinished = BatchCardPatchHelpers.PileCardRemoveFinishedRef(pile);

            if (cardRemoved == null && contentsChanged == null && cardRemoveFinished == null)
            {
                BulkClearCards(pile, cards, isCombatPile);
                return true;
            }

            if (!PlayerCombatStateAfterCombatEndScopePatch.IsInAfterCombatEnd)
                return false;

            if (cardRemoved != null ||
                !BatchCardPatchHelpers.AreAllContentsChangedSubscribersAudited(contentsChanged) ||
                !BatchCardPatchHelpers.AreAllRemoveFinishedSubscribersCombatPiles(cardRemoveFinished))
                return false;

            BulkClearCards(pile, cards, isCombatPile);

            if (contentsChanged != null)
                foreach (var d in Delegate.EnumerateInvocationList(contentsChanged))
                    if (d.Target is CombatStateTracker)
                        d();

            if (cardRemoveFinished != null)
                foreach (var d in Delegate.EnumerateInvocationList(cardRemoveFinished))
                {
                    if (d.Target is NCombatCardPile uiPile)
                        BatchCardPatchHelpers.CombatPileCurrentCountRef(uiPile) = 0;

                    d();
                }

            return true;
        }

        private static void BulkClearCards(CardPile pile, List<CardModel> cards, bool isCombatPile)
        {
            if (isCombatPile)
            {
                var tracker = CombatManager.Instance.StateTracker;
                foreach (var card in cards)
                    tracker.Unsubscribe(card);
            }

            cards.Clear();
            CardContainerIndex.CommitPileCleared(pile);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Maintains per-pile version watermarks for <see cref="NetCombatCardDb" /> so pure removals, reorders,
    ///         and moves of already-ID'd cards skip <c>O(N)</c> full-pile scans in
    ///         <see cref="NetCombatCardDb.OnPileContentsChanged" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为 <see cref="NetCombatCardDb" /> 维护按牌堆划分的版本水位标记，使纯移除、重排以及已分配 ID 卡牌的移动可跳过
    ///         <see cref="NetCombatCardDb.OnPileContentsChanged" /> 中的 <c>O(N)</c> 全牌堆扫描。
    ///     </para>
    /// </summary>
    internal static class NetCombatCardDbIncrementalState
    {
        private static readonly AccessTools.FieldRef<NetCombatCardDb, Dictionary<uint, CardModel>> IdToCardRef =
            AccessTools.FieldRefAccess<NetCombatCardDb, Dictionary<uint, CardModel>>("_idToCard");

        private static readonly AccessTools.FieldRef<NetCombatCardDb, Dictionary<CardModel, uint>> CardToIdRef =
            AccessTools.FieldRefAccess<NetCombatCardDb, Dictionary<CardModel, uint>>("_cardToId");

        private static readonly Action<NetCombatCardDb, CardModel> IdCardIfNecessaryDelegate =
            AccessTools.MethodDelegate<Action<NetCombatCardDb, CardModel>>(
                AccessTools.Method(typeof(NetCombatCardDb), "IdCardIfNecessary", [typeof(CardModel)]));

        private static readonly ConditionalWeakTable<CardPile, PileWatermark> Watermarks = [];
        private static int _combatEpoch;
        private static int _hasActiveCombat;

        internal static void PreallocateForStartCombat(NetCombatCardDb db, IReadOnlyList<Player> players)
        {
            var totalCards = 0;
            foreach (var player in players)
            {
                var combatState = player.PlayerCombatState;
                if (combatState == null)
                    continue;

                foreach (var pile in combatState.AllPiles)
                    totalCards += pile.Cards.Count;
            }

            if (totalCards <= 16)
                return;

            IdToCardRef(db).EnsureCapacity(totalCards);
            CardToIdRef(db).EnsureCapacity(totalCards);
        }

        internal static void OnStartCombatCompleted(NetCombatCardDb db, IReadOnlyList<Player> players)
        {
            var epoch = Interlocked.Increment(ref _combatEpoch);
            var cardToId = CardToIdRef(db);

            foreach (var player in players)
            {
                var combatState = player.PlayerCombatState;
                if (combatState == null)
                    continue;

                foreach (var pile in combatState.AllPiles)
                {
                    var cards = CardContainerIndex.GetPileCards(pile);
                    var hasUnverified = false;
                    // ReSharper disable once ForeachCanBeConvertedToQueryUsingAnotherGetEnumerator
                    foreach (var card in cards)
                        if (!cardToId.ContainsKey(card))
                        {
                            hasUnverified = true;
                            break;
                        }

                    var wm = Watermarks.GetOrCreateValue(pile);
                    wm.Reset(epoch, CardContainerIndex.GetListVersion(cards), hasUnverified);
                }
            }

            Volatile.Write(ref _hasActiveCombat, 1);
        }

        internal static void InvalidateCombatSession()
        {
            Volatile.Write(ref _hasActiveCombat, 0);
            Interlocked.Increment(ref _combatEpoch);
        }

        internal static void OnPileAdd(CardPile pile, int versionAfterAdd, CardModel card)
        {
            if (Volatile.Read(ref _hasActiveCombat) == 0 || !Watermarks.TryGetValue(pile, out var wm))
                return;

            var epoch = Volatile.Read(ref _combatEpoch);
            if (wm.Epoch != epoch)
                return;

            if (wm.LastSyncedVersion != versionAfterAdd - 1)
            {
                wm.MarkDirty();
                return;
            }

            wm.LastSyncedVersion = versionAfterAdd;
            if (wm.HasUnverifiedCards)
                return;

            var cardToId = CardToIdRef(NetCombatCardDb.Instance);
            if (cardToId.ContainsKey(card))
                return;

            if (CardContainerIndex.GetCardOwner(card) == null)
            {
                wm.HasUnverifiedCards = true;
                wm.SinglePendingCard = null;
                return;
            }

            if (wm.SinglePendingCard == null)
            {
                wm.SinglePendingCard = card;
                return;
            }

            if (!ReferenceEquals(wm.SinglePendingCard, card))
            {
                wm.HasUnverifiedCards = true;
                wm.SinglePendingCard = null;
            }
        }

        internal static void OnPileRemove(CardPile pile, bool removed, int versionAfterRemove, CardModel card)
        {
            if (!removed || Volatile.Read(ref _hasActiveCombat) == 0 || !Watermarks.TryGetValue(pile, out var wm))
                return;

            var epoch = Volatile.Read(ref _combatEpoch);
            if (wm.Epoch != epoch)
                return;

            if (wm.LastSyncedVersion != versionAfterRemove - 1)
            {
                wm.MarkDirty();
                return;
            }

            wm.LastSyncedVersion = versionAfterRemove;
            if (ReferenceEquals(wm.SinglePendingCard, card))
                wm.SinglePendingCard = null;
        }

        internal static void OnPileReorder(CardPile pile, int versionAfterReorder)
        {
            if (Volatile.Read(ref _hasActiveCombat) == 0 || !Watermarks.TryGetValue(pile, out var wm))
                return;

            var epoch = Volatile.Read(ref _combatEpoch);
            if (wm.Epoch != epoch)
                return;

            if (wm.LastSyncedVersion != versionAfterReorder - 2)
            {
                wm.MarkDirty();
                return;
            }

            wm.LastSyncedVersion = versionAfterReorder;
        }

        internal static void OnPileCleared(CardPile pile, int versionAfterClear)
        {
            if (Volatile.Read(ref _hasActiveCombat) == 0 || !Watermarks.TryGetValue(pile, out var wm))
                return;

            var epoch = Volatile.Read(ref _combatEpoch);
            if (wm.Epoch != epoch)
                return;

            wm.Reset(epoch, versionAfterClear, hasUnverifiedCards: false);
        }

        internal static bool TryHandleContentsChanged(NetCombatCardDb db, CardPile pile)
        {
            if (Volatile.Read(ref _hasActiveCombat) == 0 || !ReferenceEquals(db, NetCombatCardDb.Instance))
                return false;

            if (!Watermarks.TryGetValue(pile, out var wm))
                return false;

            var epoch = Volatile.Read(ref _combatEpoch);
            var cards = CardContainerIndex.GetPileCards(pile);
            var currentVersion = CardContainerIndex.GetListVersion(cards);

            if (wm.Epoch != epoch || wm.LastSyncedVersion != currentVersion || wm.HasUnverifiedCards)
                return false;

            var pending = wm.SinglePendingCard;
            if (pending == null)
                return true;

            if (CardContainerIndex.GetCardOwner(pending) == null)
            {
                wm.HasUnverifiedCards = true;
                wm.SinglePendingCard = null;
                return false;
            }

            wm.SinglePendingCard = null;
            IdCardIfNecessaryDelegate(db, pending);
            return true;
        }

        internal static void AfterFullContentsScan(NetCombatCardDb db, CardPile pile)
        {
            if (Volatile.Read(ref _hasActiveCombat) == 0 || !ReferenceEquals(db, NetCombatCardDb.Instance))
                return;

            var epoch = Volatile.Read(ref _combatEpoch);
            var cards = CardContainerIndex.GetPileCards(pile);
            var cardToId = CardToIdRef(db);
            var anyUnverified = false;
            // ReSharper disable once ForeachCanBeConvertedToQueryUsingAnotherGetEnumerator
            foreach (var card in cards)
                if (!cardToId.ContainsKey(card))
                {
                    anyUnverified = true;
                    break;
                }

            var wm = Watermarks.GetOrCreateValue(pile);
            wm.Reset(epoch, CardContainerIndex.GetListVersion(cards), anyUnverified);
        }

        private sealed class PileWatermark
        {
            internal int Epoch;
            internal bool HasUnverifiedCards;
            internal int LastSyncedVersion;
            internal CardModel? SinglePendingCard;

            internal void Reset(int epoch, int version, bool hasUnverifiedCards)
            {
                Epoch = epoch;
                LastSyncedVersion = version;
                HasUnverifiedCards = hasUnverifiedCards;
                SinglePendingCard = null;
            }

            internal void MarkDirty()
            {
                HasUnverifiedCards = true;
                SinglePendingCard = null;
            }
        }
    }

    internal sealed class NetCombatCardDbStartCombatPatch : IPatchMethod
    {
        public static string PatchId => "perf_net_combat_card_db_start_combat";
        public static string Description => "Pre-size NetCombatCardDb dictionaries and initialize pile watermarks";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(NetCombatCardDb), nameof(NetCombatCardDb.StartCombat), [typeof(IReadOnlyList<Player>)])];
        }

        public static void Prefix(NetCombatCardDb __instance, IReadOnlyList<Player> players)
        {
            NetCombatCardDbIncrementalState.PreallocateForStartCombat(__instance, players);
        }

        public static void Postfix(NetCombatCardDb __instance, IReadOnlyList<Player> players)
        {
            NetCombatCardDbIncrementalState.OnStartCombatCompleted(__instance, players);
        }
    }

    internal sealed class NetCombatCardDbResetPatch : IPatchMethod
    {
        public static string PatchId => "perf_net_combat_card_db_reset";
        public static string Description => "Reset NetCombatCardDb incremental pile tracking on combat end or clear";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(NetCombatCardDb), "OnCombatEnded", [typeof(CombatRoom)]),
                new(typeof(NetCombatCardDb), nameof(NetCombatCardDb.ClearCardsForTesting), Type.EmptyTypes),
            ];
        }

        public static void Postfix()
        {
            NetCombatCardDbIncrementalState.InvalidateCombatSession();
        }
    }

    internal sealed class NetCombatCardDbOnPileContentsChangedPatch : IPatchMethod
    {
        private static readonly MethodInfo TryHandleContentsChangedMethod =
            AccessTools.DeclaredMethod(typeof(NetCombatCardDbIncrementalState),
                nameof(NetCombatCardDbIncrementalState.TryHandleContentsChanged))!;

        private static readonly MethodInfo AfterFullContentsScanMethod =
            AccessTools.DeclaredMethod(typeof(NetCombatCardDbIncrementalState),
                nameof(NetCombatCardDbIncrementalState.AfterFullContentsScan))!;

        public static string PatchId => "perf_net_combat_card_db_incremental_contents_changed";
        public static string Description => "Skip O(N) NetCombatCardDb pile scans via HarmonyIl transpiler";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(NetCombatCardDb), "OnPileContentsChanged", [typeof(CardPile)])];
        }

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
            ILGenerator generator)
        {
            var rewriter = HarmonyIlRewriter.From(instructions);
            rewriter.InsertBeforeEachRet(
                    "Sync NetCombatCardDb watermark after vanilla full scan",
                    [HarmonyIl.Ldarg(0), HarmonyIl.Ldarg(1), HarmonyIl.Call(AfterFullContentsScanMethod)])
                .RequireExactSitesOrAlreadySatisfied();

            rewriter.TryInsertEntryEarlyReturn(
                    "Fast-path NetCombatCardDb.OnPileContentsChanged when pile watermark is clean",
                    generator,
                    [HarmonyIl.Ldarg(0), HarmonyIl.Ldarg(1), HarmonyIl.Call(TryHandleContentsChangedMethod)])
                .RequireExactSitesOrAlreadySatisfied();

            return rewriter.InstructionsChecked();
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Eliminates per-card <see cref="HashSet{T}" /> allocations in <see cref="CardModel.GetKeywordsWithSources" />
    ///         via <see cref="HarmonyIlRewriter.TryInsertEntryEarlyReturn" /> when no active combat listener overrides
    ///         <see cref="AbstractModel.TryModifyKeywordsInCombat" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         当没有活动的战斗监听者重写 <see cref="AbstractModel.TryModifyKeywordsInCombat" /> 时，通过
    ///         <see cref="HarmonyIlRewriter.TryInsertEntryEarlyReturn" /> 消除 <see cref="CardModel.GetKeywordsWithSources" />
    ///         中按卡牌产生的 <see cref="HashSet{T}" /> 分配。
    ///     </para>
    /// </summary>
    internal sealed class CardModelKeywordsFastPathPatch : IPatchMethod
    {
        private static readonly MethodInfo? TryModifyKeywordsMethod =
            AccessTools.Method(typeof(AbstractModel), nameof(AbstractModel.TryModifyKeywordsInCombat),
                [typeof(CardModel), typeof(ISet<CardKeyword>)]);

        private static readonly MethodInfo? HookModifyKeywordsMethod =
            AccessTools.Method(typeof(Hook), nameof(Hook.ModifyKeywordsInCombat),
                [typeof(ICombatState), typeof(CardModel), typeof(ISet<CardKeyword>)]);

        private static readonly HookBitMask TryModifyKeywordsMask =
            TryModifyKeywordsMethod != null && ModelHookIndex.TryGetHookSlot(TryModifyKeywordsMethod, out var slot)
                ? HookBitMask.FromSlot(slot)
                : default;

        private static readonly HookQueryFilter TryModifyKeywordsQuery =
            TryModifyKeywordsMask.IsZero ? default : new(TryModifyKeywordsMask, null, false);

        private static readonly BatchCardPatchHelpers.ForeignHarmonyPatchProbe HookModifyKeywordsProbe =
            new(HookModifyKeywordsMethod, allowRitsuLibTranspilers: true);

        private static readonly MethodInfo TryGetFastKeywordsMethod =
            AccessTools.DeclaredMethod(typeof(CardModelKeywordsFastPathPatch), nameof(TryGetFastKeywords))!;

        private static readonly ConcurrentDictionary<ulong, ImmutableHashSet<CardKeyword>> KeywordBitmaskCache = [];
        private static readonly CardKeyword[] AllCardKeywords = Enum.GetValues<CardKeyword>();

        public static string PatchId => "perf_card_model_keywords_fast_path";

        public static string Description =>
            "Avoid HashSet allocation in CardModel.GetKeywordsWithSources via HarmonyIl entry guard";

        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(CardModel), nameof(CardModel.GetKeywordsWithSources), [typeof(KeywordSources)])];
        }

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
            ILGenerator generator)
        {
            var rewriter = HarmonyIlRewriter.From(instructions);
            var resultLocal = HarmonyIl.DeclareLocal(generator, typeof(IReadOnlySet<CardKeyword>));
            rewriter.TryInsertEntryEarlyReturn(
                    "Return LocalKeywords directly when no active combat keyword modifiers exist",
                    generator,
                    [
                        HarmonyIl.Ldarg(0),
                        HarmonyIl.Ldarg(1),
                        resultLocal.LoadAddress(),
                        HarmonyIl.Call(TryGetFastKeywordsMethod),
                    ],
                    [resultLocal.Load()])
                .RequireExactSitesOrAlreadySatisfied();
            return rewriter.InstructionsChecked();
        }

        internal static bool HasActiveKeywordModifiers(ICombatState? combatState)
        {
            if (combatState == null)
                return false;

            if (TryModifyKeywordsMask.IsZero ||
                !ModelHookIndex.CanFilterQuery(TryModifyKeywordsQuery) ||
                HookModifyKeywordsProbe.HasForeignPatches())
                return true;

            var listeners = combatState.IterateHookListeners();
            using var _ = new ModelHookIndex.QueryScope(TryModifyKeywordsQuery);
            foreach (var listener in listeners)
                if (ModelHookIndex.GetTypeInfo(listener.GetType()).OverriddenHooks.Intersects(TryModifyKeywordsMask))
                    return true;

            return false;
        }

        private static bool TryGetFastKeywords(CardModel card, KeywordSources sources,
            out IReadOnlySet<CardKeyword> result)
        {
            if (!sources.HasFlag(KeywordSources.Global) || card.IsCanonical || card.CombatState == null ||
                HasActiveKeywordModifiers(card.CombatState))
            {
                result = null!;
                return false;
            }

            result = sources.HasFlag(KeywordSources.Local)
                ? GetImmutableKeywordSnapshot(card.LocalKeywords)
                : ImmutableHashSet<CardKeyword>.Empty;
            return true;
        }

        private static IReadOnlySet<CardKeyword> GetImmutableKeywordSnapshot(HashSet<CardKeyword> localKeywords)
        {
            if (localKeywords.Count == 0)
                return ImmutableHashSet<CardKeyword>.Empty;

            var mask = 0UL;
            foreach (var keyword in localKeywords)
            {
                var bitIndex = (int)keyword;
                if ((uint)bitIndex >= 64U)
                    return new HashSet<CardKeyword>(localKeywords);

                mask |= 1UL << bitIndex;
            }

            return KeywordBitmaskCache.GetOrAdd(mask, BuildKeywordSnapshotFromMask);
        }

        private static ImmutableHashSet<CardKeyword> BuildKeywordSnapshotFromMask(ulong mask)
        {
            var builder = ImmutableHashSet.CreateBuilder<CardKeyword>();
            foreach (var keyword in AllCardKeywords)
            {
                var bitIndex = (int)keyword;
                if ((uint)bitIndex < 64U && (mask & (1UL << bitIndex)) != 0UL)
                    builder.Add(keyword);
            }

            return builder.ToImmutable();
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Replaces the <c>O(N^2)</c> Turn-1 Innate/Bottom draw-pile reorder loops inside
    ///         <see cref="CombatManager.SetupPlayerTurn" /> with an <c>O(N)</c> pass via
    ///         <see cref="HarmonyIlRewriter.TryReplaceControlFlowRegion" />, preserving exact two-pass bottom
    ///         exclusion, reversed Innate top order, stack balance around <c>handDraw</c>, and
    ///         <see cref="CardPile.MaxCardsInHand" /> (and BaseLib/Hextech patches on it).
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         通过 <see cref="HarmonyIlRewriter.TryReplaceControlFlowRegion" /> 将
    ///         <see cref="CombatManager.SetupPlayerTurn" /> 中首回合固有与沉底抽牌堆重排的 <c>O(N^2)</c> 循环替换为
    ///         <c>O(N)</c> 遍历，完整保留两阶段沉底排除语义、固有卡牌在牌堆顶的逆序排列、<c>handDraw</c> 前后的栈平衡，以及
    ///         <see cref="CardPile.MaxCardsInHand" />（及其上的 BaseLib 或 Hextech 补丁）。
    ///     </para>
    /// </summary>
    internal sealed class SetupPlayerTurnInnateBottomOrderPatch : IPatchMethod
    {
        private static readonly MethodInfo? GetPileMethod =
            AccessTools.Method(typeof(PileTypeExtensions), nameof(PileTypeExtensions.GetPile),
                [typeof(PileType), typeof(Player)]);

        private static readonly MethodInfo? MoveToBottomMethod =
            AccessTools.Method(typeof(CardPile), nameof(CardPile.MoveToBottomInternal), [typeof(CardModel)]);

        private static readonly MethodInfo? MoveToTopMethod =
            AccessTools.Method(typeof(CardPile), nameof(CardPile.MoveToTopInternal), [typeof(CardModel)]);

        private static readonly MethodInfo? ListCardCountGetter =
            AccessTools.PropertyGetter(typeof(List<CardModel>), nameof(List<CardModel>.Count));

        private static readonly MethodInfo? CardModelKeywordsGetter =
            AccessTools.PropertyGetter(typeof(CardModel), nameof(CardModel.Keywords));

        private static readonly MethodInfo? CardModelGetKeywordsWithSourcesMethod =
            AccessTools.Method(typeof(CardModel), nameof(CardModel.GetKeywordsWithSources), [typeof(KeywordSources)]);

        private static readonly BatchCardPatchHelpers.ForeignHarmonyPatchProbe MoveToBottomProbe =
            new(MoveToBottomMethod, allowRitsuLibTranspilers: true);

        private static readonly BatchCardPatchHelpers.ForeignHarmonyPatchProbe MoveToTopProbe =
            new(MoveToTopMethod, allowRitsuLibTranspilers: true);

        private static readonly BatchCardPatchHelpers.ForeignHarmonyPatchProbe CardModelKeywordsProbe =
            new(CardModelKeywordsGetter);

        private static readonly BatchCardPatchHelpers.ForeignHarmonyPatchProbe CardModelGetKeywordsWithSourcesProbe =
            new(CardModelGetKeywordsWithSourcesMethod, allowRitsuLibTranspilers: true);

        private static readonly MethodInfo? DecimalImplicitIntMethod =
            AccessTools.Method(typeof(decimal), "op_Implicit", [typeof(int)]);

        private static readonly MethodInfo ReorderHelperMethod =
            AccessTools.DeclaredMethod(typeof(SetupPlayerTurnInnateBottomOrderPatch),
                nameof(ReorderTurnOneDrawPileAndReturnInnateList))!;

        public static string PatchId => "perf_setup_player_turn_innate_bottom_order";

        public static string Description =>
            "O(N) Turn-1 draw pile Innate and Bottom reorder via HarmonyIl control-flow region replacement";

        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            var setupMethod = AccessTools.Method(typeof(CombatManager), "SetupPlayerTurn");
            var moveNext = setupMethod != null ? AccessTools.AsyncMoveNext(setupMethod) : null;
            return moveNext?.DeclaringType != null ? [new(moveNext.DeclaringType, moveNext.Name)] : [];
        }

        [HarmonyPriority(Priority.Last)]
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
            ILGenerator generator)
        {
            var rewriter = HarmonyIlRewriter.From(instructions);
            if (GetPileMethod == null || MoveToBottomMethod == null || MoveToTopMethod == null ||
                ListCardCountGetter == null || DecimalImplicitIntMethod == null ||
                !rewriter.TryFind(HarmonyIlPattern.Sequence(HarmonyIl.IsCall(GetPileMethod)), out var getPileMatch) ||
                !rewriter.TryFindAfter(getPileMatch, HarmonyIlPattern.Sequence(HarmonyIl.IsCall(MoveToBottomMethod)),
                    out var moveBottomMatch) ||
                !rewriter.TryFindAfter(moveBottomMatch, HarmonyIlPattern.Sequence(HarmonyIl.IsCall(MoveToTopMethod)),
                    out var moveTopMatch) ||
                !rewriter.TryFindAfter(moveTopMatch,
                    HarmonyIlPattern.Sequence(instruction => instruction.opcode == OpCodes.Endfinally),
                    out var endFinallyMatch) ||
                !rewriter.TryFindAfter(endFinallyMatch,
                    HarmonyIlPattern.Sequence(
                        HarmonyIl.IsCall(ListCardCountGetter),
                        HarmonyIl.IsCall(DecimalImplicitIntMethod)),
                    out var countMatch) ||
                countMatch.Index <= endFinallyMatch.Index)
                return rewriter.Instructions();

            var listLoadInstr = rewriter.Code[countMatch.Index - 1];
            CodeInstruction[] storeInnateList;
            if (HarmonyIl.TryGetLocalLoad(listLoadInstr, out var list2Local))
            {
                storeInnateList = [HarmonyIl.Call(ReorderHelperMethod), list2Local.Store()];
            }
            else if (listLoadInstr.opcode == OpCodes.Ldfld && listLoadInstr.operand is FieldInfo list2Field &&
                     list2Field.FieldType == typeof(List<CardModel>))
            {
                var tmpLocal = HarmonyIl.DeclareLocal(generator, typeof(List<CardModel>));
                storeInnateList =
                [
                    HarmonyIl.Call(ReorderHelperMethod),
                    tmpLocal.Store(),
                    HarmonyIl.Ldarg(0),
                    tmpLocal.Load(),
                    new(OpCodes.Stfld, list2Field),
                ];
            }
            else
            {
                return rewriter.Instructions();
            }

            var replaceStart = getPileMatch.EndExclusive;
            var region = new HarmonyIlMatch(replaceStart, endFinallyMatch.EndExclusive - replaceStart);
            rewriter.TryReplaceControlFlowRegion(
                    "Replace Turn-1 MoveToBottomInternal/MoveToTopInternal loops with O(N) bulk reorder",
                    region,
                    storeInnateList)
                .RequireExactSitesOrAlreadySatisfied();

            return rewriter.InstructionsChecked();
        }

        private static List<CardModel> ReorderTurnOneDrawPileAndReturnInnateList(CardPile pile)
        {
            var cards = CardContainerIndex.GetPileCards(pile);
            var count = cards.Count;
            if (count == 0)
                return [];

            var hasForeignMovePatch =
                MoveToBottomProbe.HasForeignPatches() ||
                MoveToTopProbe.HasForeignPatches();

            // Phase 1: move Bottom cards first, preserving vanilla's two-phase semantics before Innate evaluation.
            HashSet<CardModel>? bottomSet = null;
            List<CardModel>? bottomList = null;
            for (var i = 0; i < count; i++)
            {
                var card = cards[i];
                if (card.Enchantment?.ShouldStartAtBottomOfDrawPile ?? false)
                {
                    bottomList ??= [];
                    bottomSet ??= new(ReferenceEqualityComparer.Instance);
                    bottomList.Add(card);
                    bottomSet.Add(card);
                }
            }

            if (bottomList != null)
            {
                if (hasForeignMovePatch)
                {
                    foreach (var card in bottomList)
                        pile.MoveToBottomInternal(card);
                }
                else
                {
                    var afterBottom = new List<CardModel>(count);
                    for (var i = 0; i < count; i++)
                    {
                        var card = cards[i];
                        if (!bottomSet!.Contains(card))
                            afterBottom.Add(card);
                    }

                    afterBottom.AddRange(bottomList);
                    cards.Clear();
                    cards.AddRange(afterBottom);
                    CardContainerIndex.CommitPileReorder(pile);
                }
            }

            // Phase 2: evaluate Innate after Bottom reordering has completed.
            var combatState = cards[0].CombatState;
            var useDirectLocalKeywords = !CardModelKeywordsFastPathPatch.HasActiveKeywordModifiers(combatState) &&
                                         !CardModelKeywordsProbe.HasForeignPatches() &&
                                         !CardModelGetKeywordsWithSourcesProbe.HasForeignPatches();

            List<CardModel>? innateList = null;
            HashSet<CardModel>? innateSet = null;
            for (var i = 0; i < count; i++)
            {
                var card = cards[i];
                if (bottomSet != null && bottomSet.Contains(card))
                    continue;

                var isInnate = useDirectLocalKeywords
                    ? card.LocalKeywords.Contains(CardKeyword.Innate)
                    : card.Keywords.Contains(CardKeyword.Innate);

                if (!isInnate)
                    continue;

                innateSet ??= new(ReferenceEqualityComparer.Instance);
                if (!innateSet.Add(card))
                    continue;

                innateList ??= [];
                innateList.Add(card);
            }

            if (innateList == null || innateList.Count == 0)
                return [];

            if (hasForeignMovePatch)
            {
                foreach (var card in innateList)
                    pile.MoveToTopInternal(card);

                return innateList;
            }

            var reordered = new List<CardModel>(count);

            // Vanilla loops MoveToTopInternal(item) in order, inserting each at index 0,
            // which reverses the relative order of Innate cards at the top of the draw pile.
            for (var i = innateList.Count - 1; i >= 0; i--)
                reordered.Add(innateList[i]);

            for (var i = 0; i < count; i++)
            {
                var card = cards[i];
                if (innateSet != null && innateSet.Contains(card))
                    continue;

                reordered.Add(card);
            }

            cards.Clear();
            cards.AddRange(reordered);
            CardContainerIndex.CommitPileReorder(pile);
            return innateList;
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Stops
    ///         <see cref="CardCmd.PreviewCardPileAdd(IReadOnlyList{CardPileAddResult}, float, MegaCrit.Sts2.Core.Nodes.CommonUi.CardPreviewStyle)" />
    ///         from scanning tens of thousands of results and invoking Godot <c>GetChildCount()</c> after vanilla's
    ///         50-card visual preview cap has already been reached.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         当原版 50 张卡牌的视觉预览上限已满时，阻止
    ///         <see cref="CardCmd.PreviewCardPileAdd(IReadOnlyList{CardPileAddResult}, float, MegaCrit.Sts2.Core.Nodes.CommonUi.CardPreviewStyle)" />
    ///         继续扫描大量结果并反复调用 Godot 的 <c>GetChildCount()</c>。
    ///     </para>
    /// </summary>
    internal sealed class CardCmdPreviewCardPileAddCapPatch : IPatchMethod
    {
        private const int VanillaPreviewCap = 51;

        private static readonly Func<int> GetTotalCardsBeingPreviewedDelegate =
            AccessTools.MethodDelegate<Func<int>>(
                AccessTools.Method(typeof(CardCmd), "GetTotalCardsBeingPreviewed", Type.EmptyTypes)!);

        private static readonly MethodInfo EnumerableGetEnumeratorMethod =
            AccessTools.Method(typeof(IEnumerable<CardPileAddResult>),
                nameof(IEnumerable<CardPileAddResult>.GetEnumerator), Type.EmptyTypes)!;

        private static readonly MethodInfo CapPreviewResultsMethod =
            AccessTools.DeclaredMethod(typeof(CardCmdPreviewCardPileAddCapPatch), nameof(CapPreviewResults))!;

        public static string PatchId => "perf_card_cmd_preview_card_pile_add_cap";

        public static string Description =>
            "Stop CardCmd.PreviewCardPileAdd iteration once vanilla's 50-card visual preview cap is full";

        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(CardCmd), nameof(CardCmd.PreviewCardPileAdd),
                    [typeof(IReadOnlyList<CardPileAddResult>), typeof(float), typeof(CardPreviewStyle)]),
            ];
        }

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var rewriter = HarmonyIlRewriter.From(instructions);
            rewriter.TryInsertBeforeFirst(
                    "Cap PreviewCardPileAdd enumerable to remaining vanilla preview capacity",
                    HarmonyIlPattern.Sequence(HarmonyIl.IsCall(EnumerableGetEnumeratorMethod)),
                    [HarmonyIl.Call(CapPreviewResultsMethod)])
                .RequireExactSitesOrAlreadySatisfied();
            return rewriter.InstructionsChecked();
        }

        private static IReadOnlyList<CardPileAddResult> CapPreviewResults(IReadOnlyList<CardPileAddResult> results)
        {
            if (results.Count <= VanillaPreviewCap)
                return results;

            var remaining = VanillaPreviewCap - GetTotalCardsBeingPreviewedDelegate();
            if (remaining <= 0)
                return [];

            var capped = new List<CardPileAddResult>(Math.Min(results.Count, remaining));
            for (var i = 0; i < results.Count && capped.Count < remaining; i++)
            {
                var r = results[i];
                if (r.success && r.cardAdded.Pile != null && LocalContext.IsMine(r.cardAdded))
                    capped.Add(r);
            }

            return capped;
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Prevents superseded deck cards from leaking in <see cref="RunState._allCards" /> across repeated
    ///         <see cref="Player.SyncWithSerializedPlayer" /> calls without mutating detached card owners.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         防止在反复调用 <see cref="Player.SyncWithSerializedPlayer" /> 后，已被替换的牌组卡牌在
    ///         <see cref="RunState._allCards" /> 中持续泄漏，同时不修改已分离卡牌的所有者引用。
    ///     </para>
    /// </summary>
    internal sealed class PlayerSyncWithSerializedPlayerCleanupPatch : IPatchMethod
    {
        public static string PatchId => "perf_player_sync_serialized_allcards_cleanup";

        public static string Description =>
            "Compact superseded deck cards from RunState._allCards during Player.SyncWithSerializedPlayer";

        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(Player), nameof(Player.SyncWithSerializedPlayer), [typeof(SerializablePlayer)])];
        }

        public static void Prefix(Player __instance, out List<CardModel>? __state)
        {
            var deckCards = __instance.Deck.Cards;
            __state = deckCards.Count > 0 ? [.. deckCards] : null;
        }

        public static void Postfix(Player __instance, List<CardModel>? __state)
        {
            if (__state == null || __state.Count == 0 || __instance.RunState is not RunState runState)
                return;

            var removedSet = new HashSet<CardModel>(__state.Count, ReferenceEqualityComparer.Instance);
            foreach (var card in __state)
                removedSet.Add(card);

            var currentDeck = __instance.Deck.Cards;
            foreach (var card in currentDeck)
                removedSet.Remove(card);

            if (removedSet.Count == 0)
                return;

            var allCards = CardContainerIndex.GetRunAllCards(runState);
            var writeIndex = 0;
            for (var readIndex = 0; readIndex < allCards.Count; readIndex++)
            {
                var card = allCards[readIndex];
                if (removedSet.Contains(card))
                    continue;

                if (writeIndex != readIndex)
                    allCards[writeIndex] = card;

                writeIndex++;
            }

            if (writeIndex < allCards.Count)
            {
                allCards.RemoveRange(writeIndex, allCards.Count - writeIndex);
                CardContainerIndex.InvalidateScope(allCards);
            }
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Serializes forwarded broadcast messages once per packet instead of once per recipient peer
    ///         in <see cref="NetHostGameService.OnPacketReceived" />, using an isolated pooled buffer for multi-peer sends.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在 <see cref="NetHostGameService.OnPacketReceived" /> 中对转发的广播消息按数据包仅序列化一次，
    ///         而非按每个接收端重复序列化，并在向多个对等端发送时使用隔离的池化缓冲区。
    ///     </para>
    /// </summary>
    internal sealed class NetHostGameServiceBroadcastSingleSerializePatch : IPatchMethod
    {
        private static readonly AccessTools.FieldRef<NetHostGameService, NetHost?> NetHostRef =
            AccessTools.FieldRefAccess<NetHostGameService, NetHost?>("_netHost");

        private static readonly AccessTools.FieldRef<NetHostGameService, NetMessageBus> MessageBusRef =
            AccessTools.FieldRefAccess<NetHostGameService, NetMessageBus>("_messageBus");

        private static readonly AccessTools.FieldRef<NetHostGameService, List<NetClientData>> ConnectedPeersRef =
            AccessTools.FieldRefAccess<NetHostGameService, List<NetClientData>>("_connectedPeers");

        private static readonly MethodInfo? SendMessageToClientInternalOpenMethod =
            AccessTools.Method(typeof(NetHostGameService), "SendMessageToClientInternal");

        private static readonly BatchCardPatchHelpers.ForeignHarmonyPatchProbe SendMessageToClientInternalProbe =
            new(SendMessageToClientInternalOpenMethod);

        private static readonly MethodInfo BroadcastHelperMethod =
            AccessTools.DeclaredMethod(typeof(NetHostGameServiceBroadcastSingleSerializePatch),
                nameof(BroadcastMessageSingleSerialize))!;

        public static string PatchId => "perf_net_host_broadcast_single_serialize";
        public static string Description => "Serialize forwarded broadcast messages once in NetHostGameService";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(NetHostGameService), nameof(NetHostGameService.OnPacketReceived),
                    [typeof(ulong), typeof(byte[]), typeof(NetTransferMode), typeof(int)]),
            ];
        }

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var rewriter = HarmonyIlRewriter.From(instructions);
            rewriter.TryReplaceFirst(
                    "Redirect NetHostGameService.BroadcastMessage to single-serialization helper",
                    HarmonyIlPattern.Sequence(HarmonyIl.IsCallTo(typeof(NetHostGameService), "BroadcastMessage")),
                    [HarmonyIl.Call(BroadcastHelperMethod)])
                .RequireExactSitesOrAlreadySatisfied();
            return rewriter.InstructionsChecked();
        }

        private static void BroadcastMessageSingleSerialize(NetHostGameService service, INetMessage message,
            ulong excludePeerId, int channel, ulong overrideSenderId)
        {
            var peers = ConnectedPeersRef(service);
            var eligibleCount = 0;
            ulong singleTargetPeer = 0;

            foreach (var peer in peers)
            {
                if (!peer.readyForBroadcasting || peer.peerId == excludePeerId)
                    continue;

                eligibleCount++;
                singleTargetPeer = peer.peerId;
            }

            if (eligibleCount == 0)
                return;

            if (!service.IsConnected)
            {
                Log.Error($"Attempted to send message {message} while {service} is not connected!");
                return;
            }

            var netHost = NetHostRef(service);
            if (netHost == null)
                return;

            if (SendMessageToClientInternalOpenMethod != null &&
                SendMessageToClientInternalProbe.HasForeignPatches())
            {
                var closed = SendMessageToClientInternalOpenMethod.MakeGenericMethod(typeof(INetMessage));
                foreach (var peer in peers)
                    if (peer.readyForBroadcasting && peer.peerId != excludePeerId)
                        closed.Invoke(service, [message, peer.peerId, channel, (ulong?)overrideSenderId]);

                return;
            }

            var messageBus = MessageBusRef(service);
            var serialized = messageBus.SerializeMessage(overrideSenderId, message, out var length);
            var mode = message.Mode;

            if (eligibleCount == 1)
            {
                netHost.SendMessageToClient(singleTargetPeer, serialized, length, mode, channel);
                return;
            }

            var targets = ArrayPool<ulong>.Shared.Rent(eligibleCount);
            var payloadCopy = ArrayPool<byte>.Shared.Rent(length);
            try
            {
                var count = 0;
                foreach (var peer in peers)
                {
                    if (count >= eligibleCount)
                        break;
                    if (peer.readyForBroadcasting && peer.peerId != excludePeerId)
                        targets[count++] = peer.peerId;
                }

                Buffer.BlockCopy(serialized, 0, payloadCopy, 0, length);
                for (var i = 0; i < count; i++)
                    netHost.SendMessageToClient(targets[i], payloadCopy, length, mode, channel);
            }
            finally
            {
                ArrayPool<ulong>.Shared.Return(targets);
                ArrayPool<byte>.Shared.Return(payloadCopy);
            }
        }
    }
}

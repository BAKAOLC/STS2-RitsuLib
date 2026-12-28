using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Replay;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;
using STS2RitsuLib.Lifecycle.Patches;
using STS2RitsuLib.Patching.Models;
using STS2RitsuLib.Utils.HarmonyIl;

namespace STS2RitsuLib.Performance.Patches
{
#if STS2_AT_LEAST_0_111_0
    /// <summary>
    ///     <para xml:lang="en">
    ///         Accelerates <see cref="CardPileCmd.Shuffle" /> via <see cref="HarmonyAsyncIl" /> and
    ///         <see cref="HarmonyIlRewriter" /> without replacing the method: redirects only the awaited batch
    ///         <see cref="CardPileCmd.Add(IEnumerable{CardModel}, CardPile, CardPilePosition, AbstractModel, bool, bool)" />
    ///         call for large shuffles (&gt;= 64 cards) and caps visual shuffle fly-VFX results when moved discard count
    ///         exceeds 512 cards, while keeping vanilla shuffling RNG, hooks, BaseLib custom pile tweens, and
    ///         <see cref="NCombatCardPile" /> counter sync intact.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在不替换原方法的前提下，通过 <see cref="HarmonyAsyncIl" /> 与 <see cref="HarmonyIlRewriter" /> 加速
    ///         <see cref="CardPileCmd.Shuffle" />：仅在大规模洗牌（至少 64 张卡牌）时重定向所等待的批量
    ///         <see cref="CardPileCmd.Add(IEnumerable{CardModel}, CardPile, CardPilePosition, AbstractModel, bool, bool)" />
    ///         调用，并在移出弃牌堆的卡牌数超过 512 张时限制洗牌飞行特效数量，同时完整保留原版洗牌 RNG、钩子、BaseLib 自定义牌堆补间动画及
    ///         <see cref="NCombatCardPile" /> 计数同步。
    ///     </para>
    /// </summary>
    internal sealed class CardPileCmdShuffleBulkAndVfxGuardPatch : IPatchMethod
    {
        private const int BulkShuffleThreshold = 64;
        private const int MaxUncappedShuffleVfx = 512;
        private const int MaxCappedShuffleVfx = 48;

        private static readonly AccessTools.FieldRef<NCombatCardPile, MegaLabel?> CombatPileCountLabelRef =
            AccessTools.FieldRefAccess<NCombatCardPile, MegaLabel?>("_countLabel");

        private static readonly MethodInfo? CardPileAddInternalMethod =
            AccessTools.Method(typeof(CardPile), nameof(CardPile.AddInternal),
                [typeof(CardModel), typeof(int), typeof(bool)]);

        private static readonly MethodInfo? CardPileRemoveInternalMethod =
            AccessTools.Method(typeof(CardPile), nameof(CardPile.RemoveInternal),
                [typeof(CardModel), typeof(bool)]);

        private static readonly MethodInfo? CardModelRemoveFromCurrentPileMethod =
            AccessTools.Method(typeof(CardModel), nameof(CardModel.RemoveFromCurrentPile), [typeof(bool)]);

        private static readonly MethodInfo? StateTrackerSubscribeCardMethod =
            AccessTools.Method(typeof(CombatStateTracker), nameof(CombatStateTracker.Subscribe), [typeof(CardModel)]);

        private static readonly MethodInfo? StateTrackerUnsubscribeCardMethod =
            AccessTools.Method(typeof(CombatStateTracker), nameof(CombatStateTracker.Unsubscribe),
                [typeof(CardModel)]);

        private static readonly MethodInfo CardPileCmdBatchAddMethod =
            AccessTools.Method(typeof(CardPileCmd), nameof(CardPileCmd.Add),
            [
                typeof(IEnumerable<CardModel>),
                typeof(CardPile),
                typeof(CardPilePosition),
                typeof(AbstractModel),
                typeof(bool),
                typeof(bool),
            ])!;

        private static readonly MethodInfo? CardPileCmdBatchAddMoveNextMethod =
            AccessTools.AsyncMoveNext(CardPileCmdBatchAddMethod);

        private static readonly MethodInfo AddForBulkShuffleMethod =
            AccessTools.DeclaredMethod(typeof(CardPileCmdShuffleBulkAndVfxGuardPatch),
                nameof(AddForBulkShuffleAsync))!;

        private static readonly MethodInfo FilterShuffleVisualResultsMethod =
            AccessTools.DeclaredMethod(typeof(CardPileCmdShuffleBulkAndVfxGuardPatch),
                nameof(FilterShuffleVisualResults))!;

        private static readonly MethodInfo? HookAfterCardChangedPilesMethod =
            AccessTools.Method(typeof(Hook), nameof(Hook.AfterCardChangedPiles),
                [typeof(IRunState), typeof(ICombatState), typeof(CardModel), typeof(PileType), typeof(AbstractModel)]);

        private static readonly MethodInfo? HookAfterCardChangedPilesMoveNextMethod =
            HookAfterCardChangedPilesMethod != null
                ? AccessTools.AsyncMoveNext(HookAfterCardChangedPilesMethod)
                : null;

        private static readonly MethodInfo? ModelAfterCardChangedPilesMethod =
            AccessTools.Method(typeof(AbstractModel), nameof(AbstractModel.AfterCardChangedPiles),
                [typeof(CardModel), typeof(PileType), typeof(AbstractModel)]);

        private static readonly MethodInfo? ModelAfterCardChangedPilesLateMethod =
            AccessTools.Method(typeof(AbstractModel), nameof(AbstractModel.AfterCardChangedPilesLate),
                [typeof(CardModel), typeof(PileType), typeof(AbstractModel)]);

        private static readonly HookBitMask AfterCardChangedPilesMask = BuildAfterCardChangedPilesMask();

        private static readonly HookQueryFilter AfterCardChangedPilesQuery =
            AfterCardChangedPilesMask.IsZero ? default : new(AfterCardChangedPilesMask, null, true);

        private static readonly BatchCardPatchHelpers.ForeignHarmonyPatchProbe CardPileAddInternalProbe =
            new(CardPileAddInternalMethod, allowRitsuLibTranspilers: true);

        private static readonly BatchCardPatchHelpers.ForeignHarmonyPatchProbe CardPileRemoveInternalProbe =
            new(CardPileRemoveInternalMethod, allowRitsuLibTranspilers: true);

        private static readonly BatchCardPatchHelpers.ForeignHarmonyPatchProbe CardPileCmdBatchAddProbe =
            new(CardPileCmdBatchAddMethod, allowRitsuLibTranspilers: true);

        private static readonly BatchCardPatchHelpers.ForeignHarmonyPatchProbe CardPileCmdBatchAddMoveNextProbe =
            new(CardPileCmdBatchAddMoveNextMethod, allowRitsuLibTranspilers: true);

        private static readonly BatchCardPatchHelpers.ForeignHarmonyPatchProbe CardModelRemoveFromCurrentPileProbe =
            new(CardModelRemoveFromCurrentPileMethod, allowRitsuLibTranspilers: true);

        private static readonly BatchCardPatchHelpers.ForeignHarmonyPatchProbe StateTrackerSubscribeCardProbe =
            new(StateTrackerSubscribeCardMethod, allowRitsuLibTranspilers: true);

        private static readonly BatchCardPatchHelpers.ForeignHarmonyPatchProbe StateTrackerUnsubscribeCardProbe =
            new(StateTrackerUnsubscribeCardMethod, allowRitsuLibTranspilers: true);

        private static readonly BatchCardPatchHelpers.ForeignHarmonyPatchProbe HookAfterCardChangedPilesProbe =
            new(HookAfterCardChangedPilesMethod, allowRitsuLibTranspilers: true, allowAnyRitsuLibPatchKind: true);

        private static readonly BatchCardPatchHelpers.ForeignHarmonyPatchProbe HookAfterCardChangedPilesMoveNextProbe =
            new(HookAfterCardChangedPilesMoveNextMethod, allowRitsuLibTranspilers: true,
                allowAnyRitsuLibPatchKind: true);

        public static string PatchId => "perf_card_pile_cmd_shuffle_bulk_and_vfx_guard";

        public static string Description =>
            "O(N) bulk shuffle transition and high-scale shuffle VFX cap via HarmonyAsyncIl transpiler";

        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            var shuffleMethod = AccessTools.Method(typeof(CardPileCmd), nameof(CardPileCmd.Shuffle),
                [typeof(PlayerChoiceContext), typeof(Player)]);
            var moveNext = shuffleMethod != null ? AccessTools.AsyncMoveNext(shuffleMethod) : null;
            return moveNext?.DeclaringType != null ? [new(moveNext.DeclaringType, moveNext.Name)] : [];
        }

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var rewriter = HarmonyIlRewriter.From(instructions);
            HarmonyAsyncIl.RedirectAwaitedCalls(
                    rewriter,
                    "Redirect Shuffle awaited CardPileCmd.Add to O(N) bulk shuffle helper",
                    CardPileCmdBatchAddMethod,
                    AddForBulkShuffleMethod)
                .RequireExactSitesOrAlreadySatisfied();

            foreach (var site in HarmonyAsyncIl.FindAwaitSites(rewriter.Code))
            {
                if (site.AwaitableCall != AddForBulkShuffleMethod)
                    continue;

                rewriter.InsertAfter(new(site.GetResultIndex, 1),
                    [HarmonyIl.Call(FilterShuffleVisualResultsMethod)]);
                break;
            }

            return rewriter.InstructionsChecked();
        }

        private static HookBitMask BuildAfterCardChangedPilesMask()
        {
            HookBitMask mask = default;
            if (ModelAfterCardChangedPilesMethod != null &&
                ModelHookIndex.TryGetHookSlot(ModelAfterCardChangedPilesMethod, out var slot1))
                mask = mask.Union(HookBitMask.FromSlot(slot1));

            if (ModelAfterCardChangedPilesLateMethod != null &&
                ModelHookIndex.TryGetHookSlot(ModelAfterCardChangedPilesLateMethod, out var slot2))
                mask = mask.Union(HookBitMask.FromSlot(slot2));

            return mask;
        }

        private static bool CanUseBulkShuffle(CardPile drawPile, CardPile discardPile)
        {
            if (CardPileAddInternalProbe.HasForeignPatches() ||
                CardPileRemoveInternalProbe.HasForeignPatches() ||
                CardPileCmdBatchAddProbe.HasForeignPatches() ||
                CardPileCmdBatchAddMoveNextProbe.HasForeignPatches() ||
                CardModelRemoveFromCurrentPileProbe.HasForeignPatches() ||
                StateTrackerSubscribeCardProbe.HasForeignPatches() ||
                StateTrackerUnsubscribeCardProbe.HasForeignPatches())
                return false;

            if (BatchCardPatchHelpers.PileCardAddedRef(drawPile) != null ||
                BatchCardPatchHelpers.PileCardRemovedRef(discardPile) != null)
                return false;

            return BatchCardPatchHelpers.AreAllContentsChangedSubscribersAudited(
                       BatchCardPatchHelpers.PileContentsChangedRef(drawPile)) &&
                   BatchCardPatchHelpers.AreAllContentsChangedSubscribersAudited(
                       BatchCardPatchHelpers.PileContentsChangedRef(discardPile));
        }

        private static bool HasActiveAfterCardChangedPilesListeners(IRunState runState, ICombatState? combatState)
        {
            if (RitsuLibFramework.HasLifecycleListeners<CardMovedBetweenPilesEvent>())
                return true;

            if (AfterCardChangedPilesMask.IsZero || !ModelHookIndex.CanFilterQuery(AfterCardChangedPilesQuery))
                return true;

            if (HookAfterCardChangedPilesProbe.HasForeignPatches() ||
                HookAfterCardChangedPilesMoveNextProbe.HasForeignPatches())
                return true;

            var listeners = runState.IterateHookListeners(combatState);
            using var _ = new ModelHookIndex.QueryScope(AfterCardChangedPilesQuery);
            foreach (var model in listeners)
                if (ModelHookIndex.GetTypeInfo(model.GetType()).OverriddenHooks.Intersects(AfterCardChangedPilesMask))
                    return true;

            return false;
        }

        private static async Task<IReadOnlyList<CardPileAddResult>> AddForBulkShuffleAsync(
            IEnumerable<CardModel> cards,
            CardPile newPile,
            CardPilePosition position,
            AbstractModel? clonedBy,
            bool skipVisuals,
            bool isChangingOwners)
        {
            if (cards is not List<CardModel> list ||
                list.Count < BulkShuffleThreshold ||
                newPile.Type != PileType.Draw ||
                position != CardPilePosition.Bottom ||
                clonedBy != null ||
                !skipVisuals ||
                isChangingOwners ||
                !CombatManager.Instance.IsInProgress ||
                CombatManager.Instance.IsEnding)
                return await CardPileCmd.Add(cards, newPile, position, clonedBy, skipVisuals, isChangingOwners);

            var player = list[0].Owner;
            var discardPile = player != null ? PileType.Discard.GetPile(player) : null;
            if (player == null || discardPile == null || !CanUseBulkShuffle(newPile, discardPile) ||
                !TryBulkMoveShuffledCards(player, newPile, discardPile, list, out var bulkResults))
                return await CardPileCmd.Add(cards, newPile, position, clonedBy, skipVisuals, isChangingOwners);

            if (HasActiveAfterCardChangedPilesListeners(player.RunState, player.Creature.CombatState))
                foreach (var r in bulkResults)
                    if (r.success && (r.oldPile == null || r.oldPile.Type != r.cardAdded.Pile?.Type))
                        await Hook.AfterCardChangedPiles(r.cardAdded.Owner.RunState, r.cardAdded.CombatState,
                            r.cardAdded, r.oldPile?.Type ?? PileType.None, null);

            return bulkResults;
        }

        private static bool TryBulkMoveShuffledCards(
            Player player,
            CardPile drawPile,
            CardPile discardPile,
            List<CardModel> list,
            out CardPileAddResult[] results)
        {
            results = [];
            var combatState = player.Creature.CombatState;
            if (CombatManager.Instance.IsEnding || player.Creature.IsDead || combatState == null)
                return false;

            var combatAllCards = combatState is CombatState concreteCombat
                ? CardContainerIndex.GetCombatAllCards(concreteCombat)
                : null;
            var discardCards = CardContainerIndex.GetPileCards(discardPile);
            var drawCards = CardContainerIndex.GetPileCards(drawPile);
            var seenInList = new HashSet<CardModel>(list.Count, ReferenceEqualityComparer.Instance);
            var movedFromDiscardCount = 0;
            var movedFromDrawCount = 0;

            foreach (var card in list)
            {
                if (!card.IsMutable || card.Owner != player || card.HasBeenRemovedFromState ||
                    card.CombatState == null || !ReferenceEquals(card.CombatState, combatState) ||
                    card.UpgradePreviewType.IsPreview() || !seenInList.Add(card))
                    return false;

                if (combatAllCards != null
                        ? !CardContainerIndex.ScopeContains(combatAllCards, card)
                        : !combatState.ContainsCard(card))
                    return false;

                if (CardContainerIndex.PileContains(drawPile, card))
                    movedFromDrawCount++;
                else if (CardContainerIndex.PileContains(discardPile, card))
                    movedFromDiscardCount++;
                else
                    return false;
            }

            var builtResults = new CardPileAddResult[list.Count];
            for (var i = 0; i < list.Count; i++)
            {
                var card = list[i];
                var fromDraw = CardContainerIndex.PileContains(drawPile, card);
                builtResults[i] = new()
                {
                    success = true,
                    cardAdded = card,
                    oldPile = fromDraw ? drawPile : discardPile,
                    targetPile = PileType.Draw,
                    modifyingModels = null,
                };
            }

            if (movedFromDiscardCount == discardCards.Count)
            {
                discardCards.Clear();
                CardContainerIndex.CommitPileCleared(discardPile);
            }
            else if (movedFromDiscardCount > 0)
            {
                var writeIndex = 0;
                for (var readIndex = 0; readIndex < discardCards.Count; readIndex++)
                {
                    var card = discardCards[readIndex];
                    if (seenInList.Contains(card))
                        continue;

                    if (writeIndex != readIndex)
                        discardCards[writeIndex] = card;

                    writeIndex++;
                }

                if (writeIndex < discardCards.Count)
                {
                    discardCards.RemoveRange(writeIndex, discardCards.Count - writeIndex);
                    CardContainerIndex.InvalidatePile(discardPile);
                }
            }

            if (movedFromDrawCount == drawCards.Count)
            {
                drawCards.Clear();
                drawCards.AddRange(list);
            }
            else
            {
                var remainingDraw = new List<CardModel>(drawCards.Count - movedFromDrawCount + list.Count);
                // ReSharper disable once ForeachCanBeConvertedToQueryUsingAnotherGetEnumerator
                foreach (var card in drawCards)
                    if (!seenInList.Contains(card))
                        remainingDraw.Add(card);

                remainingDraw.AddRange(list);
                drawCards.Clear();
                drawCards.AddRange(remainingDraw);
            }

            CardContainerIndex.InvalidatePile(drawPile);

#if STS2_AT_LEAST_0_113_0
            if (player.Character.BaseArrowSlotCount == 0 && player.PlayerCombatState is { Arrows.Count: 0 })
                // ReSharper disable once ForeachCanBeConvertedToQueryUsingAnotherGetEnumerator
                foreach (var card in list)
                    if (card.Tags.Contains(CardTag.Shoot))
                    {
                        ArrowCmd.GainArrowSlot(player);
                        break;
                    }
#endif

            drawPile.InvokeContentsChanged();
            results = builtResults;
            return true;
        }

        private static IReadOnlyList<CardPileAddResult> FilterShuffleVisualResults(
            IReadOnlyList<CardPileAddResult> results)
        {
            if (TestMode.IsOn || results.Count <= MaxUncappedShuffleVfx)
                return results;

            CardPile? discardPile = null;
            CardPile? drawPile = null;
            Player? owner = null;
            var movedIndices = new List<int>();
            for (var i = 0; i < results.Count; i++)
            {
                var r = results[i];
                if (!r.success || r.oldPile == null || r.oldPile.Type == PileType.Draw)
                    continue;

                var currentPile = r.cardAdded.Pile;
                if (currentPile is not { Type: PileType.Draw })
                    return results;

                discardPile ??= r.oldPile;
                drawPile ??= currentPile;
                owner ??= r.cardAdded.Owner;
                if (!ReferenceEquals(r.oldPile, discardPile) || !ReferenceEquals(currentPile, drawPile) ||
                    !ReferenceEquals(r.cardAdded.Owner, owner))
                    return results;

                movedIndices.Add(i);
            }

            var movedCount = movedIndices.Count;
            if (movedCount <= MaxUncappedShuffleVfx || discardPile == null || drawPile == null ||
                BatchCardPatchHelpers.PileCardRemovedRef(discardPile) != null ||
                !BatchCardPatchHelpers.AreAllRemoveFinishedSubscribersCombatPiles(
                    BatchCardPatchHelpers.PileCardRemoveFinishedRef(discardPile)) ||
                !BatchCardPatchHelpers.AreAllAddFinishedSubscribersCombatPiles(
                    BatchCardPatchHelpers.PileCardAddFinishedRef(drawPile)) ||
                !BatchCardPatchHelpers.AreAllContentsChangedSubscribersAudited(
                    BatchCardPatchHelpers.PileContentsChangedRef(discardPile)))
                return results;

            var visualSubset = new List<CardPileAddResult>(MaxCappedShuffleVfx);
            for (var k = 0; k < MaxCappedShuffleVfx; k++)
            {
                var mapped = (int)((long)k * movedCount / MaxCappedShuffleVfx);
                visualSubset.Add(results[movedIndices[mapped]]);
            }

            var skippedCount = movedCount - visualSubset.Count;
            AdjustCombatPileCounters(discardPile, -skippedCount, isRemove: true);
            AdjustCombatPileCounters(drawPile, skippedCount, isRemove: false);
            discardPile.InvokeContentsChanged();
            return visualSubset;
        }

        private static void AdjustCombatPileCounters(CardPile pile, int delta, bool isRemove)
        {
            var handlers = isRemove
                ? BatchCardPatchHelpers.PileCardRemoveFinishedRef(pile)
                : BatchCardPatchHelpers.PileCardAddFinishedRef(pile);

            if (handlers == null)
                return;

            var pileCount = pile.Cards.Count;
            foreach (var d in Delegate.EnumerateInvocationList(handlers))
            {
                if (d.Target is not NCombatCardPile uiPile)
                    continue;

                ref var currentCount = ref BatchCardPatchHelpers.CombatPileCurrentCountRef(uiPile);
                currentCount = isRemove
                    ? Math.Max(currentCount + delta, pileCount)
                    : Math.Min(currentCount + delta, pileCount);

                var label = CombatPileCountLabelRef(uiPile);
                if (label == null)
                    continue;

                label.SetTextAutoSize(currentCount.ToString());
                label.PivotOffset = label.Size * 0.5f;
            }
        }
    }
#endif

    /// <summary>
    ///     <para xml:lang="en">
    ///         High-threshold singleplayer runtime protection preventing per-action full-state serialization and
    ///         unbounded replay-checksum memory growth when card counts reach extreme scales (&gt;= 2,000 cards).
    ///         Never affects multiplayer, replay playback, tests, normal runs, or
    ///         <see cref="MegaCrit.Sts2.Core.Saves.SaveManager.SaveRun" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         高阈值单人运行时保护机制：当卡牌总数达到极端规模（至少 2000 张卡牌）时，避免每次行动都执行全量状态序列化以及回放校验和内存无限增长。
    ///         绝不影响多人联机、回放播放、测试、正常单局游戏或 <see cref="MegaCrit.Sts2.Core.Saves.SaveManager.SaveRun" />。
    ///     </para>
    /// </summary>
    internal static class ExtremeScaleRuntimeGuardState
    {
        internal const int SingleplayerExtremeCardThreshold = 2000;

        private static readonly AccessTools.FieldRef<ChecksumTracker, INetGameService> TrackerNetServiceRef =
            AccessTools.FieldRefAccess<ChecksumTracker, INetGameService>("_netService");

        private static readonly AccessTools.FieldRef<ChecksumTracker, IRunState> TrackerRunStateRef =
            AccessTools.FieldRefAccess<ChecksumTracker, IRunState>("_runState");

        private static readonly FieldInfo? TrackerChecksumsField =
            AccessTools.Field(typeof(ChecksumTracker), "_checksums");

        private static readonly AccessTools.FieldRef<ChecksumTracker, List<ReplayChecksumData>?>
            TrackerReplayChecksumsRef =
                AccessTools.FieldRefAccess<ChecksumTracker, List<ReplayChecksumData>?>("_replayChecksums");

        private static readonly AccessTools.FieldRef<ChecksumTracker,
                Action<NetChecksumData, string, NetFullCombatState>?>
            TrackerChecksumGeneratedRef =
                AccessTools.FieldRefAccess<ChecksumTracker, Action<NetChecksumData, string, NetFullCombatState>?>(
                    "ChecksumGenerated");

        private static readonly AccessTools.FieldRef<CombatReplayWriter, CombatReplay?> ReplayWriterReplayRef =
            AccessTools.FieldRefAccess<CombatReplayWriter, CombatReplay?>("_replay");

        private static readonly AccessTools.FieldRef<CombatReplayWriter, ChecksumTracker> ReplayWriterTrackerRef =
            AccessTools.FieldRefAccess<CombatReplayWriter, ChecksumTracker>("_checksumTracker");

        private static readonly ConditionalWeakTable<CombatReplayWriter, ReplaySuppressionState> ReplayStates = [];

        internal static bool ShouldSuppressSingleplayerChecksum(ChecksumTracker tracker)
        {
            if (TestMode.IsOn)
                return false;

            var netService = TrackerNetServiceRef(tracker);
            if (netService.Type != NetGameType.Singleplayer)
                return false;

            if (TrackerReplayChecksumsRef(tracker) != null)
                return false;

            if (!HasOnlyExpectedChecksumSubscribers(tracker))
                return false;

            var runState = TrackerRunStateRef(tracker);
            if (!ExceedsExtremeCardThreshold(runState))
                return false;

            if (TrackerChecksumsField?.GetValue(tracker) is IList { Count: > 0 } checksums)
                checksums.Clear();

            var replayWriter = RunManager.Instance?.CombatReplayWriter;
            if (replayWriter != null && ReferenceEquals(ReplayWriterTrackerRef(replayWriter), tracker))
                SuppressReplayWriter(replayWriter);

            return true;
        }

        internal static bool ShouldSuppressReplayWriter(CombatReplayWriter writer)
        {
            if (TestMode.IsOn)
                return false;

            var state = ReplayStates.GetOrCreateValue(writer);
            if (state.Suppressed)
                return true;

            var tracker = ReplayWriterTrackerRef(writer);
            var netService = TrackerNetServiceRef(tracker);
            if (netService.Type != NetGameType.Singleplayer)
                return false;

            if (TrackerReplayChecksumsRef(tracker) != null || !HasOnlyExpectedChecksumSubscribers(tracker))
                return false;

            var runState = TrackerRunStateRef(tracker);
            if (!ExceedsExtremeCardThreshold(runState))
                return false;

            SuppressReplayWriter(writer);
            return true;
        }

        internal static void ResetReplaySuppression(CombatReplayWriter writer)
        {
            if (ReplayStates.TryGetValue(writer, out var state))
                state.Suppressed = false;
        }

        private static void SuppressReplayWriter(CombatReplayWriter writer)
        {
            var state = ReplayStates.GetOrCreateValue(writer);
            state.Suppressed = true;
            ReplayWriterReplayRef(writer) = null;
        }

        private static bool HasOnlyExpectedChecksumSubscribers(ChecksumTracker tracker)
        {
            var del = TrackerChecksumGeneratedRef(tracker);
            if (del == null)
                return true;

            foreach (var d in Delegate.EnumerateInvocationList(del))
                if (d.Target is not CombatReplayWriter || d.Method.Name != "RecordChecksum")
                    return false;

            return true;
        }

        private static bool ExceedsExtremeCardThreshold(IRunState? runState)
        {
            if (runState == null)
                return false;

            var totalCards = 0;
            var players = runState.Players;
            foreach (var player in players)
            {
                totalCards += player.Deck.Cards.Count;
                if (totalCards >= SingleplayerExtremeCardThreshold)
                    return true;

                var combatState = player.PlayerCombatState;
                if (combatState == null)
                    continue;

                foreach (var pile in combatState.AllPiles)
                {
                    totalCards += pile.Cards.Count;
                    if (totalCards >= SingleplayerExtremeCardThreshold)
                        return true;
                }
            }

            return false;
        }

        private sealed class ReplaySuppressionState
        {
            internal bool Suppressed;
        }
    }

    internal sealed class ChecksumTrackerExtremeScaleGuardPatch : IPatchMethod
    {
        public static string PatchId => "perf_checksum_tracker_singleplayer_extreme_guard";

        public static string Description =>
            "Disable per-action singleplayer checksum serialization at extreme card counts via IsEnabled postfix";

        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(ChecksumTracker), "get_IsEnabled", Type.EmptyTypes)];
        }

        public static void Postfix(ChecksumTracker __instance, ref bool __result)
        {
            if (__result && ExtremeScaleRuntimeGuardState.ShouldSuppressSingleplayerChecksum(__instance))
                __result = false;
        }
    }

    internal sealed class CombatReplayWriterExtremeScaleGuardPatch : IPatchMethod
    {
        public static string PatchId => "perf_combat_replay_writer_singleplayer_extreme_guard";

        public static string Description =>
            "Suppress singleplayer combat replay recording cleanly at extreme card counts";

        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(CombatReplayWriter), "get_IsEnabled", Type.EmptyTypes)];
        }

        public static void Postfix(CombatReplayWriter __instance, ref bool __result)
        {
            if (__result && ExtremeScaleRuntimeGuardState.ShouldSuppressReplayWriter(__instance))
                __result = false;
        }
    }

    internal sealed class CombatReplayWriterStopRecordingGuardPatch : IPatchMethod
    {
        public static string PatchId => "perf_combat_replay_writer_stop_recording_guard";
        public static string Description => "Reset singleplayer replay suppression state when replay recording stops";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(CombatReplayWriter), nameof(CombatReplayWriter.StopRecording), Type.EmptyTypes),
                new(typeof(CombatReplayWriter), nameof(CombatReplayWriter.RecordInitialState),
                    [typeof(SerializableRun)]),
                new(typeof(CombatReplayWriter), nameof(CombatReplayWriter.WriteReplay),
                    [typeof(string), typeof(bool)]),
            ];
        }

        public static void Prefix(CombatReplayWriter __instance, MethodBase __originalMethod)
        {
            if (__originalMethod.Name == nameof(CombatReplayWriter.RecordInitialState))
                ExtremeScaleRuntimeGuardState.ResetReplaySuppression(__instance);
        }

        public static void Postfix(CombatReplayWriter __instance, MethodBase __originalMethod, object[] __args)
        {
            if (__originalMethod.Name == nameof(CombatReplayWriter.StopRecording) ||
                (__originalMethod.Name == nameof(CombatReplayWriter.WriteReplay) && __args is [_, true, ..]))
                ExtremeScaleRuntimeGuardState.ResetReplaySuppression(__instance);
        }
    }

    internal sealed class RunManagerCleanUpPoolTrimPatch : IPatchMethod
    {
        public static string PatchId => "perf_run_manager_cleanup_pool_trim";
        public static string Description => "Trim idle hook listener snapshot buffers on RunManager.CleanUp";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(RunManager), nameof(RunManager.CleanUp), [typeof(bool)])];
        }

        [HarmonyPriority(Priority.Last)]
        public static void Finalizer()
        {
            HookListenerSnapshotPatches.TrimIdlePool();
        }
    }
}

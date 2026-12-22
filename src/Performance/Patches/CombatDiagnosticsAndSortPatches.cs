using System.Collections.Concurrent;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Screens.CardLibrary;
using MegaCrit.Sts2.Core.Random;
using STS2RitsuLib.Models.Identity;
using STS2RitsuLib.Patching.Models;
using STS2RitsuLib.Utils.HarmonyIl;
using Sts2Logger = MegaCrit.Sts2.Core.Logging.Logger;

namespace STS2RitsuLib.Performance.Patches
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Hot-path debug-log guard and card-grid sorting optimizations implemented via surgical
    ///         <see cref="HarmonyIlRewriter" /> transpilers and non-replacing observers.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         通过精准的 <see cref="HarmonyIlRewriter" /> 转译补丁与非替换式观察补丁实现的热路径调试日志守卫与卡牌网格排序优化。
    ///     </para>
    /// </summary>
    internal static class CombatDiagnosticsAndSortPatches
    {
        private const int GridIndexMapThreshold = 32;
        private const int MaxSingleKeyArrayCache = 256;

        private static readonly Sts2Logger SharedLogLogger =
            (Sts2Logger)AccessTools.Field(typeof(Log), "_logger")!.GetValue(null)!;

        private static readonly MethodInfo LogMessageMethod =
            AccessTools.Method(typeof(Log), nameof(Log.LogMessage),
                [typeof(LogLevel), typeof(LogType), typeof(string), typeof(int)])!;

        private static readonly MethodInfo ShouldSkipDebugLogMethod =
            AccessTools.DeclaredMethod(typeof(CombatDiagnosticsAndSortPatches), nameof(ShouldSkipDebugLog))!;

        private static readonly AccessTools.FieldRef<NCardGrid, List<CardModel>> GridCardsRef =
            AccessTools.FieldRefAccess<NCardGrid, List<CardModel>>("_cards");

        private static readonly MethodInfo TrackerOnCardValueChangedMethod =
            AccessTools.Method(typeof(CombatStateTracker), "OnCardValueChanged", Type.EmptyTypes)!;

        private static readonly ConstructorInfo ActionDelegateCtor =
            AccessTools.Constructor(typeof(Action), [typeof(object), typeof(nint)])!;

        private static readonly MethodInfo GetCachedOnCardValueChangedMethod =
            AccessTools.DeclaredMethod(typeof(CombatDiagnosticsAndSortPatches),
                nameof(GetCachedOnCardValueChanged))!;

        private static readonly ConditionalWeakTable<CombatStateTracker, Action> TrackerOnCardValueChangedCache = [];

        private static readonly MethodInfo? FromDeckGenericMethod =
            AccessTools.Method(typeof(CardSelectCmd), nameof(CardSelectCmd.FromDeckGeneric),
            [
                typeof(Player), typeof(CardSelectorPrefs), typeof(Func<CardModel, bool>),
                typeof(Func<CardModel, int>),
            ]);

        private static readonly ConstructorInfo? FuncCardIntCtor =
            AccessTools.Constructor(typeof(Func<CardModel, int>), [typeof(object), typeof(nint)]);

        private static readonly MethodInfo CreateDeckRemovalSortingOrderMethod =
            AccessTools.DeclaredMethod(typeof(CombatDiagnosticsAndSortPatches),
                nameof(CreateDeckRemovalSortingOrder))!;

        private static readonly MethodInfo? CardPileCardsGetter =
            AccessTools.PropertyGetter(typeof(CardPile), nameof(CardPile.Cards));

        private static readonly MethodInfo BuildDeckIndexMapMethod =
            AccessTools.DeclaredMethod(typeof(CombatDiagnosticsAndSortPatches), nameof(BuildDeckIndexMap))!;

        private static readonly ConcurrentDictionary<string, string[]> SingleKeyCache = new(StringComparer.Ordinal);
        private static readonly ConditionalWeakTable<object, CachedOrderedKeys> KeyCollectionOrderCache = [];
        private static readonly ConditionalWeakTable<NCardGrid, GridSortDelegates> GridSortDelegatesCache = [];

#if STS2_AT_LEAST_0_113_0
        private static readonly
            AccessTools.FieldRef<Dictionary<string, DynamicVar>.KeyCollection, Dictionary<string, DynamicVar>>
            KeyCollectionDictionaryRef =
                AccessTools.FieldRefAccess<Dictionary<string, DynamicVar>.KeyCollection,
                    Dictionary<string, DynamicVar>>("_dictionary");

        private static readonly AccessTools.FieldRef<Dictionary<string, DynamicVar>, int>
            DynamicVarDictVersionRef =
                AccessTools.FieldRefAccess<Dictionary<string, DynamicVar>, int>("_version");
#endif

        [ThreadStatic] private static NCardGrid? _activeSortGrid;
        [ThreadStatic] private static Dictionary<CardModel, int>? _activeSortOldIndices;

        private static bool ShouldSkipDebugLog()
        {
            return !SharedLogLogger.WillLog(LogLevel.Debug);
        }

#if STS2_AT_LEAST_0_113_0
        private static readonly MethodInfo EnumerableOrderStringComparer =
            typeof(Enumerable).GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Single(method => method is { Name: "Order", IsGenericMethodDefinition: true } &&
                                  method.GetParameters().Length == 2)
                .MakeGenericMethod(typeof(string));

        private static readonly MethodInfo GetOrderedVarKeysMethod =
            AccessTools.DeclaredMethod(typeof(CombatDiagnosticsAndSortPatches), nameof(GetOrderedVarKeys))!;

        private static IEnumerable<string> GetOrderedVarKeys(IEnumerable<string> keys, IComparer<string>? comparer)
        {
            if (!ReferenceEquals(comparer, StringComparer.Ordinal) || keys is not ICollection<string> collection)
                return keys.Order(comparer);

            var count = collection.Count;
            switch (count)
            {
                case 0:
                    return [];
                case 1:
                {
                    foreach (var onlyKey in collection)
                    {
                        if (SingleKeyCache.TryGetValue(onlyKey, out var cachedSingle))
                            return cachedSingle;

                        var created = new[] { onlyKey };
                        if (SingleKeyCache.Count < MaxSingleKeyArrayCache)
                            SingleKeyCache.TryAdd(onlyKey, created);
                        return created;
                    }

                    break;
                }
            }

            if (keys is Dictionary<string, DynamicVar>.KeyCollection keyCollection)
            {
                var dictVersion = DynamicVarDictVersionRef(KeyCollectionDictionaryRef(keyCollection));
                if (KeyCollectionOrderCache.TryGetValue(keys, out var cached) &&
                    cached.Version == dictVersion && cached.Keys.Length == count)
                    return cached.Keys;

                var ordered = new string[count];
                collection.CopyTo(ordered, 0);
                Array.Sort(ordered, StringComparer.Ordinal);
                KeyCollectionOrderCache.AddOrUpdate(keys, new(dictVersion, ordered));
                return ordered;
            }

            return keys.Order(comparer);
        }
#endif

        private static int LookupGridOldIndex(NCardGrid grid, CardModel card)
        {
            if (ReferenceEquals(_activeSortGrid, grid) && _activeSortOldIndices != null)
                return _activeSortOldIndices.GetValueOrDefault(card, -1);

            return GridCardsRef(grid).IndexOf(card);
        }

        private static Action GetCachedOnCardValueChanged(CombatStateTracker tracker)
        {
            return TrackerOnCardValueChangedCache.GetValue(tracker, CreateTrackerOnCardValueChangedDelegate);
        }

        private static Action CreateTrackerOnCardValueChangedDelegate(CombatStateTracker tracker)
        {
            return AccessTools.MethodDelegate<Action>(TrackerOnCardValueChangedMethod, tracker);
        }

        private static Func<CardModel, int> CreateDeckRemovalSortingOrder(List<CardModel> deck)
        {
            var indexByCard = new Dictionary<CardModel, int>(deck.Count);
            for (var i = 0; i < deck.Count; i++)
            {
                var card = deck[i];
                // ReSharper disable once ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
                if (card != null)
                    indexByCard.TryAdd(card, i);
            }

            return card => card.Type != CardType.Curse ? indexByCard.GetValueOrDefault(card, -1) : -999999999;
        }

        private static Dictionary<CardModel, int> BuildDeckIndexMap(IReadOnlyList<CardModel> deckCards)
        {
            var count = deckCards.Count;
            var indexMap = new Dictionary<CardModel, int>(count);
            for (var i = 0; i < count; i++)
                indexMap.Add(deckCards[i], i);

            return indexMap;
        }

        private static bool IsIndexedCardSelectCall(MethodInfo method)
        {
            return method.DeclaringType == typeof(Enumerable) &&
                   method is { Name: nameof(Enumerable.Select), IsGenericMethod: true } &&
                   method.GetParameters().Length == 2;
        }

        private static bool IsDeckIndexToDictionaryCall(MethodInfo method)
        {
            return method.DeclaringType == typeof(Enumerable) &&
                   method is { Name: nameof(Enumerable.ToDictionary), IsGenericMethod: true } &&
                   method.ReturnType == typeof(Dictionary<CardModel, int>) &&
                   method.GetParameters().Length == 3;
        }

        internal sealed class NetCombatCardDbLogGuardPatch : IPatchMethod
        {
            public static string PatchId => "ritsulib_perf_net_combat_card_db_log_guard";

            public static string Description =>
                "Guard debug log string formatting and Pile lookup in NetCombatCardDb.IdCardIfNecessary via transpiler";

            public static bool IsCritical => false;

            public static ModPatchTarget[] GetTargets()
            {
                return [new(typeof(NetCombatCardDb), "IdCardIfNecessary", [typeof(CardModel)])];
            }

            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
                ILGenerator generator)
            {
                var rewriter = HarmonyIlRewriter.From(instructions);
                var logArgsPattern = HarmonyIlPattern.Sequence(
                    instruction => HarmonyIl.TryGetInt32(instruction, out var level) && level == (int)LogLevel.Debug,
                    instruction => HarmonyIl.TryGetInt32(instruction, out var type) && type == (int)LogType.Network);

                if (!rewriter.TryFind(logArgsPattern, out var startMatch) ||
                    !rewriter.TryFindAfter(startMatch, HarmonyIlPattern.Sequence(HarmonyIl.IsCall(LogMessageMethod)),
                        out var endMatch))
                    return rewriter.Instructions();

                var span = new HarmonyIlMatch(startMatch.Index, endMatch.EndExclusive - startMatch.Index);
                rewriter.TryGuardSpan(
                        "Guard NetCombatCardDb.IdCardIfNecessary Debug log formatting",
                        span,
                        generator,
                        [HarmonyIl.Call(ShouldSkipDebugLogMethod)])
                    .RequireExactSitesOrAlreadySatisfied();

                return rewriter.InstructionsChecked();
            }
        }

#if STS2_AT_LEAST_0_113_0
        internal sealed class CardModelCompareToVarOrderPatch : IPatchMethod
        {
            public static string PatchId => "ritsulib_perf_card_model_compare_to_var_order";
            public static string Description => "Cache DynamicVars key ordering inside CardModel.CompareTo";
            public static bool IsCritical => false;

            public static ModPatchTarget[] GetTargets()
            {
                return [new(typeof(CardModel), nameof(CardModel.CompareTo), [typeof(AbstractModel)])];
            }

            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var rewriter = HarmonyIlRewriter.From(instructions);
                rewriter.ReplaceCall(
                        "Cache ordinal DynamicVars key ordering",
                        EnumerableOrderStringComparer,
                        GetOrderedVarKeysMethod)
                    .RequireExactSitesOrAlreadySatisfied();
                return rewriter.InstructionsChecked();
            }
        }
#endif

        internal sealed class NCardGridSortingAlgorithmsPatch : IPatchMethod
        {
            public static string PatchId => "ritsulib_perf_ncard_grid_sorting_algorithms";
            public static string Description => "Avoid O(N) _cards.IndexOf inside NCardGrid sorting tiebreakers";
            public static bool IsCritical => false;

            public static ModPatchTarget[] GetTargets()
            {
                return [new(typeof(NCardGrid), "get_SortingAlgorithms", Type.EmptyTypes)];
            }

            public static void Postfix(NCardGrid __instance,
                Dictionary<SortingOrders, Func<CardModel, CardModel, int>> __result)
            {
                var delegates = GridSortDelegatesCache.GetValue(__instance, CreateGridSortDelegates);
                __result[SortingOrders.Ascending] = delegates.Ascending;
                __result[SortingOrders.Descending] = delegates.Descending;
            }
        }

        internal sealed class NCardGridSetCardsIndexScopePatch : IPatchMethod
        {
            public static string PatchId => "ritsulib_perf_ncard_grid_set_cards_index_scope";
            public static string Description => "Precompute first-occurrence index map during NCardGrid.SetCards";
            public static bool IsCritical => false;

            public static ModPatchTarget[] GetTargets()
            {
                return
                [
                    new(typeof(NCardGrid), nameof(NCardGrid.SetCards),
                    [
                        typeof(IReadOnlyList<CardModel>), typeof(PileType), typeof(List<SortingOrders>), typeof(Task),
                    ]),
                ];
            }

            public static void Prefix(NCardGrid __instance, List<SortingOrders> sortingPriority,
                out SortIndexScope __state)
            {
                __state = default;
                if (sortingPriority.Count <= 1 ||
                    sortingPriority[0] is SortingOrders.Ascending or SortingOrders.Descending)
                    return;

                var needsIndexTiebreaker = false;
                for (var i = 1; i < sortingPriority.Count; i++)
                {
                    if (sortingPriority[i] is not (SortingOrders.Ascending or SortingOrders.Descending))
                        continue;
                    needsIndexTiebreaker = true;
                    break;
                }

                if (!needsIndexTiebreaker)
                    return;

                var oldCards = GridCardsRef(__instance);
                if (oldCards.Count <= GridIndexMapThreshold)
                    return;

                var map = new Dictionary<CardModel, int>(oldCards.Count);
                for (var i = 0; i < oldCards.Count; i++)
                    map.TryAdd(oldCards[i], i);

                __state = new(_activeSortGrid, _activeSortOldIndices, true);
                _activeSortGrid = __instance;
                _activeSortOldIndices = map;
            }

            public static Exception? Finalizer(Exception? __exception, SortIndexScope __state)
            {
                if (__state.Active)
                {
                    _activeSortGrid = __state.PreviousGrid;
                    _activeSortOldIndices = __state.PreviousIndices;
                }

                return __exception;
            }
        }

        internal sealed class CombatStateTrackerDelegateCachePatch : IPatchMethod
        {
            public static string PatchId => "ritsulib_perf_combat_state_tracker_delegate_cache";

            public static string Description =>
                "Reuse per-tracker OnCardValueChanged Action delegate in CombatStateTracker.Subscribe and Unsubscribe";

            public static bool IsCritical => false;

            public static ModPatchTarget[] GetTargets()
            {
                return
                [
                    new(typeof(CombatStateTracker), nameof(CombatStateTracker.Subscribe), [typeof(CardModel)]),
                    new(typeof(CombatStateTracker), nameof(CombatStateTracker.Unsubscribe), [typeof(CardModel)]),
                ];
            }

            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var rewriter = HarmonyIlRewriter.From(instructions);
                var delegatePattern = HarmonyIlPattern.Sequence(
                    HarmonyIl.IsLdarg(0),
                    instruction => instruction.opcode == OpCodes.Ldftn &&
                                   Equals(instruction.operand, TrackerOnCardValueChangedMethod),
                    HarmonyIl.IsNewobj(ActionDelegateCtor));

                var matches = rewriter.FindMatches(delegatePattern, "CombatStateTracker.OnCardValueChanged delegate");
                if (!matches.Any)
                    return rewriter.Instructions();

                for (var i = matches.Count - 1; i >= 0; i--)
                    rewriter.Replace(matches.Items[i],
                    [
                        HarmonyIl.Ldarg(0),
                        HarmonyIl.Call(GetCachedOnCardValueChangedMethod),
                    ]);

                return rewriter.InstructionsChecked("Cache CombatStateTracker.OnCardValueChanged delegate");
            }
        }

        internal sealed class CardSelectCmdFromDeckForRemovalIndexPatch : IPatchMethod
        {
            public static string PatchId => "ritsulib_perf_card_select_from_deck_for_removal_index";

            public static string Description =>
                "Avoid O(N^2) List.IndexOf in CardSelectCmd.FromDeckForRemoval via HarmonyIl transpiler";

            public static bool IsCritical => false;

            public static ModPatchTarget[] GetTargets()
            {
                return
                [
                    new(typeof(CardSelectCmd), nameof(CardSelectCmd.FromDeckForRemoval),
                    [
                        typeof(Player), typeof(CardSelectorPrefs), typeof(Func<CardModel, bool>),
                    ]),
                ];
            }

            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var rewriter = HarmonyIlRewriter.From(instructions);
                if (FromDeckGenericMethod == null || FuncCardIntCtor == null ||
                    !rewriter.TryFindFirst(
                        instruction => instruction.opcode == OpCodes.Stfld &&
                                       instruction.operand is FieldInfo field &&
                                       field.FieldType == typeof(List<CardModel>),
                        out var storeDeckMatch))
                    return rewriter.Instructions();

                var deckField = (FieldInfo)rewriter.Code[storeDeckMatch.Index].operand;
                var sortingLambdaPattern = HarmonyIlPattern.Sequence(
                    HarmonyIl.IsLdloc(),
                    instruction => instruction.opcode == OpCodes.Ldftn &&
                                   instruction.operand is MethodInfo lambda &&
                                   lambda.ReturnType == typeof(int) &&
                                   lambda.DeclaringType == deckField.DeclaringType,
                    HarmonyIl.IsNewobj(FuncCardIntCtor),
                    HarmonyIl.IsCall(FromDeckGenericMethod));

                if (!rewriter.TryFindAfter(storeDeckMatch, sortingLambdaPattern, out var callMatch))
                    return rewriter.Instructions();

                var displayClassLoad = rewriter.Code[callMatch.Index].Clone();
                var lambdaSpan = new HarmonyIlMatch(callMatch.Index, 3);
                rewriter.Replace(lambdaSpan,
                [
                    displayClassLoad,
                    HarmonyIl.Ldfld(deckField),
                    HarmonyIl.Call(CreateDeckRemovalSortingOrderMethod),
                ]);
                return rewriter.InstructionsChecked("Precompute deck index map for CardSelectCmd.FromDeckForRemoval");
            }
        }

        internal sealed class CardSelectCmdFromDeckForEnchantmentIndexMapPatch : IPatchMethod
        {
            public static string PatchId => "ritsulib_perf_card_select_from_deck_for_enchantment_index_map";

            public static string Description =>
                "Eliminate anonymous object allocations when indexing deck in CardSelectCmd.FromDeckForEnchantment";

            public static bool IsCritical => false;

            public static ModPatchTarget[] GetTargets()
            {
                var method = AccessTools.Method(typeof(CardSelectCmd), nameof(CardSelectCmd.FromDeckForEnchantment),
                [
                    typeof(IReadOnlyList<CardModel>), typeof(EnchantmentModel), typeof(int), typeof(CardSelectorPrefs),
                ]);
                var moveNext = method != null ? AccessTools.AsyncMoveNext(method) : null;
                return moveNext?.DeclaringType != null ? [new(moveNext.DeclaringType, moveNext.Name)] : [];
            }

            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var rewriter = HarmonyIlRewriter.From(instructions);
                if (CardPileCardsGetter == null ||
                    !rewriter.TryFindCall(CardPileCardsGetter, out var getCardsMatch) ||
                    !rewriter.TryFindAfter(getCardsMatch,
                        HarmonyIlPattern.Sequence(HarmonyIl.IsCall(IsDeckIndexToDictionaryCall)),
                        out var toDictionaryMatch) ||
                    !rewriter.TryFindAfter(getCardsMatch,
                        HarmonyIlPattern.Sequence(HarmonyIl.IsCall(IsIndexedCardSelectCall)),
                        out var selectMatch) ||
                    selectMatch.Index >= toDictionaryMatch.Index)
                    return rewriter.Instructions();

                var replaceStart = getCardsMatch.EndExclusive;
                var region = new HarmonyIlMatch(replaceStart, toDictionaryMatch.EndExclusive - replaceStart);
                rewriter.TryReplaceControlFlowRegion(
                        "Replace FromDeckForEnchantment Select/ToDictionary with pre-sized dictionary builder",
                        region,
                        [HarmonyIl.Call(BuildDeckIndexMapMethod)])
                    .RequireExactSitesOrAlreadySatisfied();

                return rewriter.InstructionsChecked();
            }
        }

        internal sealed class PlayerPopulateCombatStatePreallocPatch : IPatchMethod
        {
            public static string PatchId => "ritsulib_perf_player_populate_combat_state_prealloc";

            public static string Description =>
                "Pre-size combat draw pile, combat scope, and identity registry before Player.PopulateCombatState";

            public static bool IsCritical => false;

            public static ModPatchTarget[] GetTargets()
            {
#if STS2_AT_LEAST_0_113_0
                return [new(typeof(Player), nameof(Player.PopulateCombatState), [typeof(Rng), typeof(ICombatState)])];
#else
                return [new(typeof(Player), nameof(Player.PopulateCombatState), [typeof(Rng), typeof(CombatState)])];
#endif
            }

#if STS2_AT_LEAST_0_113_0
            public static void Prefix(Player __instance, ICombatState state)
#else
            public static void Prefix(Player __instance, CombatState state)
#endif
            {
                var deckCount = __instance.Deck.Cards.Count;
                if (deckCount <= 16)
                    return;

#if STS2_AT_LEAST_0_113_0
                if (state is CombatState combatState)
                    CardContainerIndex.PreallocateScope(CardContainerIndex.GetCombatAllCards(combatState), deckCount);
#else
                CardContainerIndex.PreallocateScope(CardContainerIndex.GetCombatAllCards(state), deckCount);
#endif

                var drawPile = __instance.PlayerCombatState?.DrawPile;
                if (drawPile != null)
                    CardContainerIndex.PreallocatePile(drawPile, deckCount);

                ModModelIdentityRegistry.EnsureCapacityForAdditional(deckCount, __instance.RunState);
            }
        }

        private static GridSortDelegates CreateGridSortDelegates(NCardGrid grid)
        {
            return new(
                (a, b) => LookupGridOldIndex(grid, a).CompareTo(LookupGridOldIndex(grid, b)),
                (a, b) => -LookupGridOldIndex(grid, a).CompareTo(LookupGridOldIndex(grid, b)));
        }

        private sealed class CachedOrderedKeys(int version, string[] keys)
        {
            public int Version { get; } = version;
            public string[] Keys { get; } = keys;
        }

        private sealed class GridSortDelegates(
            Func<CardModel, CardModel, int> ascending,
            Func<CardModel, CardModel, int> descending)
        {
            public Func<CardModel, CardModel, int> Ascending { get; } = ascending;
            public Func<CardModel, CardModel, int> Descending { get; } = descending;
        }

        internal readonly struct SortIndexScope(
            NCardGrid? previousGrid,
            Dictionary<CardModel, int>? previousIndices,
            bool active)
        {
            public NCardGrid? PreviousGrid { get; } = previousGrid;
            public Dictionary<CardModel, int>? PreviousIndices { get; } = previousIndices;
            public bool Active { get; } = active;
        }
    }
}

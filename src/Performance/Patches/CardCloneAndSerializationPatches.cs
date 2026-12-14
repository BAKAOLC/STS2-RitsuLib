using System.Collections.Concurrent;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2RitsuLib.Patching.Models;
using STS2RitsuLib.Utils.HarmonyIl;

namespace STS2RitsuLib.Performance.Patches
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Eliminates redundant allocations during card cloning, serialization, and network packet reading
    ///         using surgical <see cref="HarmonyIlRewriter" /> transpilers without full-method prefix replacements.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         通过精准的 <see cref="HarmonyIlRewriter" /> 指令转换器（而非整方法前置替换），消除卡牌克隆、
    ///         序列化和网络数据包读取期间的冗余内存分配。
    ///     </para>
    /// </summary>
    internal static class CardCloneAndSerializationPatches
    {
        private const int MaxSlugCacheEntries = 512;
        private const int MaxInitialListPrealloc = 131072;

        private static readonly AccessTools.FieldRef<DynamicVarSet, Dictionary<string, DynamicVar>>
            DynamicVarSetVarsRef =
                AccessTools.FieldRefAccess<DynamicVarSet, Dictionary<string, DynamicVar>>("_vars");

        private static readonly AccessTools.FieldRef<CardModel, CardEnergyCost?> CardEnergyCostFieldRef =
            AccessTools.FieldRefAccess<CardModel, CardEnergyCost?>("_energyCost");

        private static readonly ConcurrentDictionary<string, string> CategorySlugCache = new(StringComparer.Ordinal);
        private static readonly CardKeyword[] CachedCardKeywords = Enum.GetValues<CardKeyword>();

        private static readonly MethodInfo DynamicVarSetValuesGetter =
            AccessTools.PropertyGetter(typeof(DynamicVarSet), nameof(DynamicVarSet.Values))!;

        private static readonly ConstructorInfo DynamicVarSetCtor =
            AccessTools.Constructor(typeof(DynamicVarSet), [typeof(IEnumerable<DynamicVar>)])!;

        private static readonly FieldInfo EnergyCostLocalModifiersField =
            AccessTools.Field(typeof(CardEnergyCost), "_localModifiers")!;

        private static readonly MethodInfo EnumerableToListLocalCostModifier =
            typeof(Enumerable).GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Single(method => method.Name == nameof(Enumerable.ToList) && method.GetParameters().Length == 1)
                .MakeGenericMethod(typeof(LocalCostModifier));

        private static readonly MethodInfo CardEnergyCostGetter =
            AccessTools.PropertyGetter(typeof(CardModel), nameof(CardModel.EnergyCost));

        private static readonly MethodInfo CardEnergyCostEndOfTurnCleanup =
            AccessTools.Method(typeof(CardEnergyCost), nameof(CardEnergyCost.EndOfTurnCleanup), Type.EmptyTypes)!;

        private static readonly MethodInfo PacketReaderReadIntMethod =
            AccessTools.Method(typeof(PacketReader), nameof(PacketReader.ReadInt), [typeof(int)])!;

        private static readonly MethodInfo CreateClonedDynamicVarSetMethod =
            AccessTools.DeclaredMethod(typeof(CardCloneAndSerializationPatches), nameof(CreateClonedDynamicVarSet))!;

        private static readonly MethodInfo CloneLocalModifiersMethod =
            AccessTools.DeclaredMethod(typeof(CardCloneAndSerializationPatches), nameof(CloneLocalModifiers))!;

        private static readonly MethodInfo CleanupEnergyCostIfAllocatedMethod =
            AccessTools.DeclaredMethod(typeof(CardCloneAndSerializationPatches), nameof(CleanupEnergyCostIfAllocated))!;

        private static readonly MethodInfo HasNoVanillaSavedPropertiesMethod =
            AccessTools.DeclaredMethod(typeof(CardCloneAndSerializationPatches), nameof(HasNoVanillaSavedProperties))!;

        private static readonly MethodInfo TryGetCachedSlugMethod =
            AccessTools.DeclaredMethod(typeof(CardCloneAndSerializationPatches), nameof(TryGetCachedSlug))!;

        private static readonly MethodInfo EnsureSafeModelIdListCapacityMethod =
            AccessTools.DeclaredMethod(typeof(CardCloneAndSerializationPatches),
                nameof(EnsureSafeModelIdListCapacity))!;

        private static readonly MethodInfo EnumGetValuesCardKeyword =
            typeof(Enum).GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Single(method => method is { Name: nameof(Enum.GetValues), IsGenericMethodDefinition: true } &&
                                  method.GetParameters().Length == 0)
                .MakeGenericMethod(typeof(CardKeyword));

        private static readonly MethodInfo GetCachedCardKeywordsMethod =
            AccessTools.DeclaredMethod(typeof(CardCloneAndSerializationPatches), nameof(GetCachedCardKeywords))!;

        private static DynamicVarSet CreateClonedDynamicVarSet(DynamicVarSet source)
        {
            var sourceVars = DynamicVarSetVarsRef(source);
            var clone = new DynamicVarSet([]);
            if (sourceVars.Count > 0)
            {
                var targetVars = DynamicVarSetVarsRef(clone);
                targetVars.EnsureCapacity(sourceVars.Count);
                foreach (var (_, sourceVar) in sourceVars)
                {
                    var clonedVar = sourceVar.Clone();
                    if (!targetVars.TryAdd(clonedVar.Name, clonedVar))
                        throw new ArgumentException(StringHelper.CompactText(
                            "DynamicVarSet contains duplicate key '" + clonedVar.Name +
                            "'. If you're using two of the same variable\ntype (like 2 BlockVars for Halt), please specify a name for each one instead of using the default."));
                }
            }

            return clone;
        }

        private static List<LocalCostModifier> CloneLocalModifiers(List<LocalCostModifier> sourceModifiers)
        {
            if (sourceModifiers.Count == 0)
                return [];

            var targetModifiers = new List<LocalCostModifier>(sourceModifiers.Count);
            // ReSharper disable once ForeachCanBeConvertedToQueryUsingAnotherGetEnumerator
            foreach (var modifier in sourceModifiers)
                targetModifiers.Add(modifier.Clone());

            return targetModifiers;
        }

        private static bool CleanupEnergyCostIfAllocated(CardModel card)
        {
            return CardEnergyCostFieldRef(card)?.EndOfTurnCleanup() ?? false;
        }

        private static bool HasNoVanillaSavedProperties(object model)
        {
#if STS2_AT_LEAST_0_109_0
            var properties = ModelIdSerializationCache.GetJsonPropertiesForType(model.GetType());
#else
            var properties = SavedPropertiesTypeCache.GetJsonPropertiesForType(model.GetType());
#endif
            return properties == null || properties.Count == 0;
        }

        private static bool TryGetCachedSlug(string? category, out string cached)
        {
            if (category != null && CategorySlugCache.TryGetValue(category, out var found))
            {
                cached = found;
                return true;
            }

            cached = string.Empty;
            return false;
        }

        private static int EnsureSafeModelIdListCapacity(int count, List<ModelId> list, PacketReader reader)
        {
            if (count <= 0)
                return count;

            var minBits = Math.Max(1,
                ModelIdSerializationCache.CategoryIdBitSize + ModelIdSerializationCache.EntryIdBitSize);
            var capacity = ComputeSafePreallocCapacity(reader, count, minBits);
            if (capacity > list.Capacity)
                list.EnsureCapacity(capacity);

            return count;
        }

        private static CardKeyword[] GetCachedCardKeywords()
        {
            return CachedCardKeywords;
        }

        private static int ComputeSafePreallocCapacity(PacketReader reader, int count, int minBitsPerItem)
        {
            if (count <= 0)
                return 0;

            var capped = Math.Min(count, MaxInitialListPrealloc);
            if (minBitsPerItem <= 0 || reader.Buffer == null)
                return capped;

            var remainingBits = reader.Buffer.Length * 8L - reader.BitPosition;
            if (remainingBits <= 0)
                return 0;

            var maxByBits = remainingBits / minBitsPerItem;
            return maxByBits < capped ? (int)maxByBits : capped;
        }

        internal sealed class DynamicVarSetClonePatch : IPatchMethod
        {
            public static string PatchId => "ritsulib_perf_dynamic_var_set_clone";

            public static string Description =>
                "Avoid LINQ and dictionary growth in DynamicVarSet.Clone via transpiler";

            public static bool IsCritical => false;

            public static ModPatchTarget[] GetTargets()
            {
                return [new(typeof(DynamicVarSet), nameof(DynamicVarSet.Clone), [typeof(AbstractModel)])];
            }

            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var rewriter = HarmonyIlRewriter.From(instructions);
                if (!rewriter.TryFind(HarmonyIlPattern.Sequence(HarmonyIl.IsCall(DynamicVarSetValuesGetter)),
                        out var valuesMatch) ||
                    !rewriter.TryFindAfter(valuesMatch,
                        HarmonyIlPattern.Sequence(HarmonyIl.IsNewobj(DynamicVarSetCtor)),
                        out var ctorMatch))
                    return rewriter.Instructions();

                var region = new HarmonyIlMatch(valuesMatch.Index, ctorMatch.EndExclusive - valuesMatch.Index);
                rewriter.TryReplaceControlFlowRegion(
                        "Replace DynamicVarSet.Clone LINQ construction with direct preallocated clone",
                        region,
                        [HarmonyIl.Call(CreateClonedDynamicVarSetMethod)])
                    .RequireExactSitesOrAlreadySatisfied();

                return rewriter.InstructionsChecked();
            }
        }

        internal sealed class CardEnergyCostClonePatch : IPatchMethod
        {
            public static string PatchId => "ritsulib_perf_card_energy_cost_clone";
            public static string Description => "Avoid LINQ allocation in CardEnergyCost.Clone via transpiler";
            public static bool IsCritical => false;

            public static ModPatchTarget[] GetTargets()
            {
                return [new(typeof(CardEnergyCost), nameof(CardEnergyCost.Clone), [typeof(CardModel)])];
            }

            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var rewriter = HarmonyIlRewriter.From(instructions);
                if (!rewriter.TryFind(HarmonyIlPattern.Sequence(HarmonyIl.IsLdfld(EnergyCostLocalModifiersField)),
                        out var fieldMatch) ||
                    !rewriter.TryFindAfter(fieldMatch,
                        HarmonyIlPattern.Sequence(HarmonyIl.IsCall(EnumerableToListLocalCostModifier)),
                        out var toListMatch))
                    return rewriter.Instructions();

                var start = fieldMatch.EndExclusive;
                var region = new HarmonyIlMatch(start, toListMatch.EndExclusive - start);
                rewriter.TryReplaceControlFlowRegion(
                        "Replace CardEnergyCost.Clone LINQ Select+ToList with direct modifier clone",
                        region,
                        [HarmonyIl.Call(CloneLocalModifiersMethod)])
                    .RequireExactSitesOrAlreadySatisfied();

                return rewriter.InstructionsChecked();
            }
        }

        internal sealed class CardModelEndOfTurnCleanupPatch : IPatchMethod
        {
            public static string PatchId => "ritsulib_perf_card_model_end_of_turn_cleanup";

            public static string Description =>
                "Avoid lazy CardEnergyCost allocation inside CardModel.EndOfTurnCleanup";

            public static bool IsCritical => false;

            public static ModPatchTarget[] GetTargets()
            {
                return [new(typeof(CardModel), nameof(CardModel.EndOfTurnCleanup), Type.EmptyTypes)];
            }

            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var rewriter = HarmonyIlRewriter.From(instructions);
                rewriter.TryReplaceFirst(
                        "Guard CardModel.EndOfTurnCleanup EnergyCost call",
                        HarmonyIlPattern.Sequence(
                            HarmonyIl.IsCall(CardEnergyCostGetter),
                            HarmonyIl.IsCall(CardEnergyCostEndOfTurnCleanup)),
                        [HarmonyIl.Call(CleanupEnergyCostIfAllocatedMethod)])
                    .RequireExactSitesOrAlreadySatisfied();
                return rewriter.InstructionsChecked();
            }
        }

        internal sealed class SavedPropertiesFromInternalEmptyFastPathPatch : IPatchMethod
        {
            public static string PatchId => "ritsulib_perf_saved_properties_from_internal_empty";

            public static string Description =>
                "Skip throwaway SavedProperties allocation when vanilla metadata is empty";

            public static bool IsCritical => false;

            public static ModPatchTarget[] GetTargets()
            {
                return
                [
                    new(typeof(SavedProperties), nameof(SavedProperties.FromInternal),
                        [typeof(object), typeof(ModelId)]),
                ];
            }

            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
                ILGenerator generator)
            {
                var rewriter = HarmonyIlRewriter.From(instructions);
                rewriter.TryInsertEntryEarlyReturn(
                        "Return null early when vanilla SavedProperties metadata is empty",
                        generator,
                        [HarmonyIl.Ldarg(0), HarmonyIl.Call(HasNoVanillaSavedPropertiesMethod)],
                        [HarmonyIl.Ldnull()])
                    .RequireExactSitesOrAlreadySatisfied();
                return rewriter.InstructionsChecked();
            }
        }

        internal sealed class ModelIdSlugifyCategoryCachePatch : IPatchMethod
        {
            public static string PatchId => "ritsulib_perf_model_id_slugify_category_cache";
            public static string Description => "Cache ModelId.SlugifyCategory via HarmonyIl entry guard and postfix";
            public static bool IsCritical => false;

            public static ModPatchTarget[] GetTargets()
            {
                return [new(typeof(ModelId), nameof(ModelId.SlugifyCategory), [typeof(string)])];
            }

            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
                ILGenerator generator)
            {
                var rewriter = HarmonyIlRewriter.From(instructions);
                var cachedLocal = HarmonyIl.DeclareLocal(generator, typeof(string));
                rewriter.TryInsertEntryEarlyReturn(
                        "Return cached ModelId.SlugifyCategory value when present",
                        generator,
                        [
                            HarmonyIl.Ldarg(0),
                            cachedLocal.LoadAddress(),
                            HarmonyIl.Call(TryGetCachedSlugMethod),
                        ],
                        [cachedLocal.Load()])
                    .RequireExactSitesOrAlreadySatisfied();
                return rewriter.InstructionsChecked();
            }

            public static void Postfix(string category, string __result)
            {
                if (category != null && CategorySlugCache.Count < MaxSlugCacheEntries)
                    CategorySlugCache.TryAdd(category, __result);
            }
        }

        internal sealed class PacketReaderFullModelIdListPreallocPatch : IPatchMethod
        {
            public static string PatchId => "ritsulib_perf_packet_reader_full_model_id_list_prealloc";

            public static string Description =>
                "Pre-size list capacity safely in PacketReaderExtensions.ReadFullModelIdList via transpiler";

            public static bool IsCritical => false;

            public static ModPatchTarget[] GetTargets()
            {
                return
                [
                    new(typeof(PacketReaderExtensions), nameof(PacketReaderExtensions.ReadFullModelIdList),
                        [typeof(PacketReader)]),
                ];
            }

            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
                MethodBase original)
            {
                var rewriter = HarmonyIlRewriter.From(instructions, original);
                var listLocal = rewriter.Context?.Locals.FirstOrDefault(static local =>
                    local.LocalType == typeof(List<ModelId>));
                if (listLocal == null)
                    return rewriter.Instructions();

                rewriter.TryInsertAfterFirst(
                        "Pre-size list capacity safely after PacketReader.ReadInt",
                        HarmonyIlPattern.Sequence(HarmonyIl.IsCall(PacketReaderReadIntMethod)),
                        [
                            HarmonyIl.Ldloc(listLocal.LocalIndex),
                            HarmonyIl.Ldarg(0),
                            HarmonyIl.Call(EnsureSafeModelIdListCapacityMethod),
                        ])
                    .RequireExactSitesOrAlreadySatisfied();

                return rewriter.InstructionsChecked();
            }
        }

        internal sealed class NetFullCombatStateCardStateFromPatch : IPatchMethod
        {
            public static string PatchId => "ritsulib_perf_net_full_combat_state_card_keywords_cache";
            public static string Description => "Cache CardKeyword enum array in NetFullCombatState.CardState.From";
            public static bool IsCritical => false;

            public static ModPatchTarget[] GetTargets()
            {
                return
                [
                    new(typeof(NetFullCombatState.CardState), nameof(NetFullCombatState.CardState.From),
                        [typeof(CardModel)]),
                ];
            }

            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var rewriter = HarmonyIlRewriter.From(instructions);
                rewriter.TryReplaceFirst(
                        "Cache Enum.GetValues<CardKeyword>()",
                        HarmonyIlPattern.Sequence(HarmonyIl.IsCall(EnumGetValuesCardKeyword)),
                        [HarmonyIl.Call(GetCachedCardKeywordsMethod)])
                    .RequireExactSitesOrAlreadySatisfied();
                return rewriter.InstructionsChecked();
            }
        }
    }
}

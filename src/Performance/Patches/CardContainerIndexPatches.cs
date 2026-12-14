using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.Patching.Models;
using STS2RitsuLib.Utils.HarmonyIl;

namespace STS2RitsuLib.Performance.Patches
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Accelerates <see cref="CardPile" />, <see cref="CardModel.Pile" />, <see cref="CombatState.ContainsCard" />,
    ///         and <see cref="RunState.ContainsCard" /> with atomically maintained version-validated hash indices via
    ///         targeted <see cref="HarmonyIlRewriter" /> transpilers.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         通过精准的 <see cref="HarmonyIlRewriter" /> 指令转换器与原子维护、带版本校验的哈希索引，加速
    ///         <see cref="CardPile" />、<see cref="CardModel.Pile" />、<see cref="CombatState.ContainsCard" /> 及
    ///         <see cref="RunState.ContainsCard" /> 的查询。
    ///     </para>
    /// </summary>
    internal static class CardContainerIndexPatches
    {
        private static readonly MethodInfo CardsGetter =
            AccessTools.PropertyGetter(typeof(CardPile), nameof(CardPile.Cards));

        private static readonly MethodInfo EnumerableContainsCard =
            typeof(Enumerable).GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Single(method => method.Name == nameof(Enumerable.Contains) && method.GetParameters().Length == 2)
                .MakeGenericMethod(typeof(CardModel));

        private static readonly MethodInfo EnumerableFirstOrDefaultPile =
            typeof(Enumerable).GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Single(method => method.Name == nameof(Enumerable.FirstOrDefault) &&
                                  method.GetParameters().Length == 2 &&
                                  method.GetParameters()[1].ParameterType.IsGenericType &&
                                  method.GetParameters()[1].ParameterType.GetGenericTypeDefinition() ==
                                  typeof(Func<,>))
                .MakeGenericMethod(typeof(CardPile));

        private static readonly ConstructorInfo PilePredicateCtor =
            AccessTools.Constructor(typeof(Func<CardPile, bool>), [typeof(object), typeof(nint)])!;

        private static readonly MethodInfo ListContainsCard =
            AccessTools.Method(typeof(List<CardModel>), nameof(List<CardModel>.Contains), [typeof(CardModel)])!;

        private static readonly MethodInfo ListAddCard =
            AccessTools.Method(typeof(List<CardModel>), nameof(List<CardModel>.Add), [typeof(CardModel)])!;

        private static readonly MethodInfo ListInsertCard =
            AccessTools.Method(typeof(List<CardModel>), nameof(List<CardModel>.Insert),
                [typeof(int), typeof(CardModel)])!;

        private static readonly MethodInfo ListRemoveCard =
            AccessTools.Method(typeof(List<CardModel>), nameof(List<CardModel>.Remove), [typeof(CardModel)])!;

        private static readonly MethodInfo PileContainsMethod =
            AccessTools.DeclaredMethod(typeof(CardContainerIndex), nameof(CardContainerIndex.PileContains))!;

        private static readonly MethodInfo FindPileForCardMethod =
            AccessTools.DeclaredMethod(typeof(CardContainerIndex), nameof(CardContainerIndex.FindPileForCard))!;

        private static readonly MethodInfo ScopeContainsMethod =
            AccessTools.DeclaredMethod(typeof(CardContainerIndex), nameof(CardContainerIndex.ScopeContains))!;

        private static readonly MethodInfo CommitPileAddMethod =
            AccessTools.DeclaredMethod(typeof(CardContainerIndex), nameof(CardContainerIndex.CommitPileAdd))!;

        private static readonly MethodInfo CommitPileRemoveMethod =
            AccessTools.DeclaredMethod(typeof(CardContainerIndex), nameof(CardContainerIndex.CommitPileRemove))!;

        private static readonly MethodInfo CommitPileReorderMethod =
            AccessTools.DeclaredMethod(typeof(CardContainerIndex), nameof(CardContainerIndex.CommitPileReorder))!;

        private static readonly MethodInfo CommitScopeAddMethod =
            AccessTools.DeclaredMethod(typeof(CardContainerIndex), nameof(CardContainerIndex.CommitScopeAdd))!;

        private static readonly MethodInfo CommitScopeRemoveMethod =
            AccessTools.DeclaredMethod(typeof(CardContainerIndex), nameof(CardContainerIndex.CommitScopeRemove))!;

        private static readonly FieldInfo CombatAllCardsField =
            AccessTools.Field(typeof(CombatState), "_allCards")!;

        private static readonly FieldInfo RunAllCardsField =
            AccessTools.Field(typeof(RunState), "_allCards")!;

        private static readonly HarmonyIlPattern PileContainsPattern = HarmonyIlPattern.Sequence(
            HarmonyIl.IsLdarg(0),
            HarmonyIl.IsCall(CardsGetter),
            HarmonyIl.IsLdarg(1),
            HarmonyIl.IsCall(EnumerableContainsCard));

        internal sealed class CardPileAddInternalPatch : IPatchMethod
        {
            public static string PatchId => "ritsulib_perf_card_pile_add_internal_index";
            public static string Description => "Use atomic version-validated HashSet in CardPile.AddInternal";
            public static bool IsCritical => false;

            public static ModPatchTarget[] GetTargets()
            {
                return
                [
                    new(typeof(CardPile), nameof(CardPile.AddInternal),
                        [typeof(CardModel), typeof(int), typeof(bool)]),
                ];
            }

            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var rewriter = HarmonyIlRewriter.From(instructions);
                rewriter.TryReplaceFirst(
                        "Replace CardPile.AddInternal linear Contains",
                        PileContainsPattern,
                        [HarmonyIl.Ldarg(0), HarmonyIl.Ldarg(1), HarmonyIl.Call(PileContainsMethod)])
                    .RequireExactSitesOrAlreadySatisfied();

                rewriter.TryInsertAfterFirst(
                        "Commit CardPile.AddInternal list Insert",
                        HarmonyIlPattern.Sequence(HarmonyIl.IsCall(ListInsertCard)),
                        [HarmonyIl.Ldarg(0), HarmonyIl.Ldarg(1), HarmonyIl.Call(CommitPileAddMethod)])
                    .RequireExactSitesOrAlreadySatisfied();

                rewriter.TryInsertAfterFirst(
                        "Commit CardPile.AddInternal list Add",
                        HarmonyIlPattern.Sequence(HarmonyIl.IsCall(ListAddCard)),
                        [HarmonyIl.Ldarg(0), HarmonyIl.Ldarg(1), HarmonyIl.Call(CommitPileAddMethod)])
                    .RequireExactSitesOrAlreadySatisfied();

                return rewriter.InstructionsChecked();
            }
        }

        internal sealed class CardPileRemoveInternalPatch : IPatchMethod
        {
            public static string PatchId => "ritsulib_perf_card_pile_remove_internal_index";
            public static string Description => "Use atomic version-validated HashSet in CardPile.RemoveInternal";
            public static bool IsCritical => false;

            public static ModPatchTarget[] GetTargets()
            {
                return
                [
                    new(typeof(CardPile), nameof(CardPile.RemoveInternal), [typeof(CardModel), typeof(bool)]),
                ];
            }

            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var rewriter = HarmonyIlRewriter.From(instructions);
                rewriter.TryReplaceFirst(
                        "Replace CardPile.RemoveInternal linear Contains",
                        PileContainsPattern,
                        [HarmonyIl.Ldarg(0), HarmonyIl.Ldarg(1), HarmonyIl.Call(PileContainsMethod)])
                    .RequireExactSitesOrAlreadySatisfied();

                rewriter.TryReplaceFirst(
                        "Commit CardPile.RemoveInternal list Remove",
                        HarmonyIlPattern.Sequence(
                            HarmonyIl.IsCall(ListRemoveCard),
                            instruction => instruction.opcode == OpCodes.Pop),
                        [
                            HarmonyIl.Callvirt(ListRemoveCard),
                            HarmonyIl.Ldarg(0),
                            HarmonyIl.Ldarg(1),
                            HarmonyIl.Call(CommitPileRemoveMethod),
                        ])
                    .RequireExactSitesOrAlreadySatisfied();

                return rewriter.InstructionsChecked();
            }
        }

        internal sealed class CardPileMoveInternalPatch : IPatchMethod
        {
            public static string PatchId => "ritsulib_perf_card_pile_move_internal_index";
            public static string Description => "Use version-validated HashSet in CardPile move helpers";
            public static bool IsCritical => false;

            public static ModPatchTarget[] GetTargets()
            {
                return
                [
                    new(typeof(CardPile), nameof(CardPile.MoveToBottomInternal), [typeof(CardModel)]),
                    new(typeof(CardPile), nameof(CardPile.MoveToTopInternal), [typeof(CardModel)]),
                ];
            }

            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
                MethodBase original)
            {
                var rewriter = HarmonyIlRewriter.From(instructions);
                rewriter.TryReplaceFirst(
                        "Replace CardPile move linear Contains",
                        PileContainsPattern,
                        [HarmonyIl.Ldarg(0), HarmonyIl.Ldarg(1), HarmonyIl.Call(PileContainsMethod)])
                    .RequireExactSitesOrAlreadySatisfied();

                var terminalMutation = original.Name == nameof(CardPile.MoveToBottomInternal)
                    ? ListAddCard
                    : ListInsertCard;

                rewriter.TryInsertAfterFirst(
                        "Commit CardPile move reorder",
                        HarmonyIlPattern.Sequence(HarmonyIl.IsCall(terminalMutation)),
                        [HarmonyIl.Ldarg(0), HarmonyIl.Call(CommitPileReorderMethod)])
                    .RequireExactSitesOrAlreadySatisfied();

                return rewriter.InstructionsChecked();
            }
        }

        internal sealed class CardModelPileLookupPatch : IPatchMethod
        {
            public static string PatchId => "ritsulib_perf_card_model_pile_lookup";

            public static string Description =>
                "Accelerate CardModel.Pile via HarmonyIl transpiler while preserving Player.Piles order";

            public static bool IsCritical => false;

            public static ModPatchTarget[] GetTargets()
            {
                return [new(typeof(CardModel), "get_Pile", Type.EmptyTypes)];
            }

            [HarmonyPriority(Priority.Last)]
            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var rewriter = HarmonyIlRewriter.From(instructions);
                var pattern = HarmonyIlPattern.Sequence(
                    HarmonyIl.IsLdarg(0),
                    instruction => instruction.opcode == OpCodes.Ldftn,
                    HarmonyIl.IsNewobj(PilePredicateCtor),
                    HarmonyIl.IsCall(EnumerableFirstOrDefaultPile));

                rewriter.TryReplaceFirst(
                        "Route CardModel.Pile FirstOrDefault through CardContainerIndex.FindPileForCard",
                        pattern,
                        [HarmonyIl.Ldarg(0), HarmonyIl.Call(FindPileForCardMethod)])
                    .RequireExactSitesOrAlreadySatisfied();

                return rewriter.InstructionsChecked();
            }
        }

        internal sealed class CardScopeContainsCardPatch : IPatchMethod
        {
            public static string PatchId => "ritsulib_perf_card_scope_contains_card";

            public static string Description =>
                "Accelerate CombatState.ContainsCard and RunState.ContainsCard via HarmonyIl transpiler";

            public static bool IsCritical => false;

            public static ModPatchTarget[] GetTargets()
            {
                return
                [
                    new(typeof(CombatState), nameof(CombatState.ContainsCard), [typeof(CardModel)]),
                    new(typeof(RunState), nameof(RunState.ContainsCard), [typeof(CardModel)]),
                ];
            }

            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var rewriter = HarmonyIlRewriter.From(instructions);
                rewriter.ReplaceCall(
                        "Route ContainsCard list scan through CardContainerIndex.ScopeContains",
                        ListContainsCard,
                        ScopeContainsMethod)
                    .RequireExactSitesOrAlreadySatisfied();

                return rewriter.InstructionsChecked();
            }
        }

        internal sealed class CardScopeMutationIndexPatch : IPatchMethod
        {
            public static string PatchId => "ritsulib_perf_card_scope_mutation_index";
            public static string Description => "Atomically maintain CombatState and RunState card membership indices";
            public static bool IsCritical => false;

            public static ModPatchTarget[] GetTargets()
            {
                return
                [
                    new(typeof(CombatState), "AddCard", [typeof(CardModel)]),
                    new(typeof(CombatState), nameof(CombatState.RemoveCard), [typeof(CardModel)]),
                    new(typeof(RunState), "AddCard", [typeof(CardModel)]),
                    new(typeof(RunState), nameof(RunState.RemoveCard), [typeof(CardModel)]),
                ];
            }

            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
                MethodBase original)
            {
                var field = original.DeclaringType == typeof(CombatState) ? CombatAllCardsField : RunAllCardsField;
                var rewriter = HarmonyIlRewriter.From(instructions);
                if (original.Name == "AddCard")
                {
                    rewriter.TryInsertAfterFirst(
                            "Commit card scope Add",
                            HarmonyIlPattern.Sequence(HarmonyIl.IsCall(ListAddCard)),
                            [
                                HarmonyIl.Ldarg(0),
                                new(OpCodes.Ldfld, field),
                                HarmonyIl.Ldarg(1),
                                HarmonyIl.Call(CommitScopeAddMethod),
                            ])
                        .RequireExactSitesOrAlreadySatisfied();
                }
                else
                {
                    rewriter.TryReplaceFirst(
                            "Commit card scope Remove",
                            HarmonyIlPattern.Sequence(
                                HarmonyIl.IsCall(ListRemoveCard),
                                instruction => instruction.opcode == OpCodes.Pop),
                            [
                                HarmonyIl.Callvirt(ListRemoveCard),
                                HarmonyIl.Ldarg(0),
                                new(OpCodes.Ldfld, field),
                                HarmonyIl.Ldarg(1),
                                HarmonyIl.Call(CommitScopeRemoveMethod),
                            ])
                        .RequireExactSitesOrAlreadySatisfied();
                }

                return rewriter.InstructionsChecked();
            }
        }
    }
}

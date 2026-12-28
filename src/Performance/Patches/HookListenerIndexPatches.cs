using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers.Models;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.Patching.Models;
using STS2RitsuLib.Utils.HarmonyIl;

namespace STS2RitsuLib.Performance.Patches
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Scopes native <see cref="Hook" /> and <see cref="CardCostHelper" /> listener iterations through
    ///         incrementally maintained per-pile indices and accelerates
    ///         <see cref="PlayerCombatState.RecalculateCardValues" /> using surgical <see cref="HarmonyIlRewriter" />
    ///         transpilers.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         通过增量维护的逐牌堆索引缩小原生 <see cref="Hook" /> 与 <see cref="CardCostHelper" /> 监听器遍历范围，并借助精准的
    ///         <see cref="HarmonyIlRewriter" /> 转译补丁加速 <see cref="PlayerCombatState.RecalculateCardValues" />。
    ///     </para>
    /// </summary>
    internal static class HookListenerIndexPatches
    {
        private static readonly MethodInfo CardsGetter =
            AccessTools.PropertyGetter(typeof(CardPile), nameof(CardPile.Cards));

        private static readonly MethodInfo PlayerCombatStateAllCardsGetter =
            AccessTools.PropertyGetter(typeof(PlayerCombatState), nameof(PlayerCombatState.AllCards));

        private static readonly BatchCardPatchHelpers.ForeignHarmonyPatchProbe PlayerCombatStateAllCardsProbe =
            new(PlayerCombatStateAllCardsGetter);

        private static readonly MethodInfo GetCardsForHookIterationMethod =
            AccessTools.DeclaredMethod(typeof(ModelHookIndex), nameof(ModelHookIndex.GetCardsForHookIteration))!;

        private static readonly MethodInfo ScopeByQueryIdMethod =
            AccessTools.DeclaredMethod(typeof(ModelHookIndex), nameof(ModelHookIndex.ScopeByQueryId))!;

        private static readonly MethodInfo GetRecalculableCardsMethod =
            AccessTools.DeclaredMethod(typeof(HookListenerIndexPatches), nameof(GetRecalculableCards))!;

        private static readonly MethodInfo InvokeExecutionFinishedMethod =
            AccessTools.Method(typeof(AbstractModel), nameof(AbstractModel.InvokeExecutionFinished), Type.EmptyTypes)!;

        private static readonly MethodInfo EnumerableGetEnumeratorMethod =
            AccessTools.Method(typeof(IEnumerable<AbstractModel>),
                nameof(IEnumerable<AbstractModel>.GetEnumerator), Type.EmptyTypes)!;

        private static readonly MethodInfo EnumeratorCurrentGetter =
            AccessTools.PropertyGetter(typeof(IEnumerator<AbstractModel>),
                nameof(IEnumerator<AbstractModel>.Current))!;

        private static readonly MethodInfo EnumeratorMoveNextMethod =
            AccessTools.Method(typeof(System.Collections.IEnumerator),
                nameof(System.Collections.IEnumerator.MoveNext), Type.EmptyTypes)!;

        private static readonly MethodInfo DisposableDisposeMethod =
            AccessTools.Method(typeof(IDisposable), nameof(IDisposable.Dispose), Type.EmptyTypes)!;

        private static readonly Assembly Sts2CoreAssembly = typeof(AbstractModel).Assembly;
        private static readonly Assembly RitsuLibAssembly = typeof(HookListenerIndexPatches).Assembly;

        private static readonly HashSet<MethodInfo> IterateHookMethods = BuildIterateHookMethods();

        private static HashSet<MethodInfo> BuildIterateHookMethods()
        {
            var result = new HashSet<MethodInfo>();
            AddIfPresent(result,
                AccessTools.Method(typeof(CombatState), nameof(CombatState.IterateHookListeners), Type.EmptyTypes));
            AddIfPresent(result,
                AccessTools.Method(typeof(ICombatState), nameof(ICombatState.IterateHookListeners), Type.EmptyTypes));
            AddIfPresent(result, AccessTools.Method(typeof(RunState), nameof(RunState.IterateHookListeners)));
            AddIfPresent(result, AccessTools.Method(typeof(IRunState), nameof(IRunState.IterateHookListeners)));
            AddIfPresent(result, AccessTools.Method(typeof(Hook), "IterateCombatHookListeners"));
            return result;
        }

        private static void AddIfPresent(HashSet<MethodInfo> set, MethodInfo? method)
        {
            if (method != null)
                set.Add(method);
        }

        private static bool IsIterateHookCall(CodeInstruction instruction)
        {
            return (instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt) &&
                   instruction.operand is MethodInfo method &&
                   IterateHookMethods.Contains(method);
        }

        private static bool TryExtractHookQuery(IReadOnlyList<CodeInstruction> body, out HookBitMask mask,
            out bool requiresExecutionFinishedCheck)
        {
            mask = default;
            requiresExecutionFinishedCheck = false;
            var hasIterateCall = false;
            var hasHookCall = false;

            foreach (var instruction in body)
            {
                if (IsIterateHookCall(instruction))
                {
                    hasIterateCall = true;
                    continue;
                }

                if (HarmonyIl.IsCallTo(instruction, InvokeExecutionFinishedMethod))
                {
                    requiresExecutionFinishedCheck = true;
                    continue;
                }

                if ((instruction.opcode != OpCodes.Callvirt && instruction.opcode != OpCodes.Call) ||
                    instruction.operand is not MethodInfo method)
                    continue;

                if (!ModelHookIndex.TryGetHookSlot(method, out var slot))
                    continue;

                mask = mask.Union(HookBitMask.FromSlot(slot));
                hasHookCall = true;
            }

            return hasIterateCall && hasHookCall;
        }

        private static bool IsTrustedHookCall(MethodBase method)
        {
            var asm = method.DeclaringType?.Assembly;
            if (asm == null || asm == Sts2CoreAssembly || asm == RitsuLibAssembly)
                return true;

            var name = asm.GetName().Name;
            return name != null &&
                   (name.StartsWith("System.", StringComparison.Ordinal) ||
                    name is "System" or "mscorlib" or "netstandard");
        }

        private static bool HasUnsafeCalls(IReadOnlyList<CodeInstruction> body, int startIndex, int endExclusive)
        {
            for (var i = startIndex; i < endExclusive; i++)
            {
                var opcode = body[i].opcode;
                if (opcode == OpCodes.Calli)
                    return true;

                if ((opcode == OpCodes.Call || opcode == OpCodes.Callvirt || opcode == OpCodes.Newobj) &&
                    body[i].operand is MethodBase called)
                {
                    if (!IsTrustedHookCall(called))
                        return true;

                    if (called.DeclaringType != null &&
                        typeof(Delegate).IsAssignableFrom(called.DeclaringType) &&
                        called.Name == "Invoke")
                        return true;
                }
            }

            return false;
        }

        private static bool IsFieldEnumeratorStore(CodeInstruction instruction, out FieldInfo field)
        {
            if (instruction.opcode == OpCodes.Stfld &&
                instruction.operand is FieldInfo candidate &&
                candidate.FieldType == typeof(IEnumerator<AbstractModel>) &&
                candidate.DeclaringType != null &&
                typeof(IAsyncStateMachine).IsAssignableFrom(candidate.DeclaringType))
            {
                field = candidate;
                return true;
            }

            field = null!;
            return false;
        }

        private static bool IsNullStoreToField(IReadOnlyList<CodeInstruction> body, int index, FieldInfo field)
        {
            return body[index].opcode == OpCodes.Stfld &&
                   Equals(body[index].operand, field) &&
                   index > 0 &&
                   body[index - 1].opcode == OpCodes.Ldnull;
        }

        private static bool VerifyLocalEnumeratorConfinement(
            IReadOnlyList<CodeInstruction> body,
            int storeEnumIdx,
            int enumLocal,
            int tryStart,
            int finallyStart,
            int blockEnd)
        {
            var disposesEnumerator = false;
            for (var i = 0; i < body.Count; i++)
            {
                if (i == storeEnumIdx)
                    continue;

                if (!TryGetLocalIndex(body[i], out var localIdx, out var localIsStore) || localIdx != enumLocal)
                    continue;

                if (i < tryStart || i > blockEnd || localIsStore || i + 1 >= body.Count)
                    return false;

                var next = body[i + 1];
                if (i < finallyStart)
                {
                    if (!HarmonyIl.IsCallTo(next, EnumeratorMoveNextMethod) &&
                        !HarmonyIl.IsCallTo(next, EnumeratorCurrentGetter))
                        return false;
                }
                else
                {
                    if (HarmonyIl.IsCallTo(next, DisposableDisposeMethod))
                        disposesEnumerator = true;
                    else if (next.opcode != OpCodes.Brfalse && next.opcode != OpCodes.Brfalse_S &&
                             next.opcode != OpCodes.Brtrue && next.opcode != OpCodes.Brtrue_S)
                        return false;
                }
            }

            return disposesEnumerator;
        }

        private static bool VerifyFieldEnumeratorConfinement(
            IReadOnlyList<CodeInstruction> body,
            FieldInfo enumField)
        {
            var lifetimes = new List<(int StoreIdx, int TryStart, int FinallyStart, int BlockEnd, int ClearIdx)>();
            var usedIndexes = new HashSet<int>();

            for (var i = 0; i < body.Count; i++)
            {
                var instr = body[i];
                if (!Equals(instr.operand, enumField) || instr.opcode != OpCodes.Stfld)
                    continue;

                if (IsNullStoreToField(body, i, enumField))
                    continue;

                if (i <= 0 || !HarmonyIl.IsCallTo(body[i - 1], EnumerableGetEnumeratorMethod))
                    return false;

                if (!TryFindTryFinallyRange(body, i, out var tryStart, out var finallyStart, out var blockEnd))
                    return false;

                var clearIdx = FindPostFinallyNullClearIndex(body, blockEnd, enumField);
                var lifetimeEnd = clearIdx >= 0 ? clearIdx : blockEnd;
                if (lifetimes.Any(existing =>
                        i <= (existing.ClearIdx >= 0 ? existing.ClearIdx : existing.BlockEnd) &&
                        existing.StoreIdx <= lifetimeEnd))
                    return false;

                lifetimes.Add((i, tryStart, finallyStart, blockEnd, clearIdx));
                usedIndexes.Add(i);
                if (clearIdx >= 0)
                    usedIndexes.Add(clearIdx);
            }

            if (lifetimes.Count == 0)
                return false;

            var disposedByLifetime = new bool[lifetimes.Count];
            for (var i = 0; i < body.Count; i++)
            {
                var instr = body[i];
                if (!Equals(instr.operand, enumField) || usedIndexes.Contains(i))
                    continue;

                var ownerIndex = FindOwningLifetimeIndex(lifetimes, i);
                if (ownerIndex < 0)
                    return false;

                var lifetime = lifetimes[ownerIndex];
                if (instr.opcode == OpCodes.Stfld)
                {
                    if (i >= lifetime.FinallyStart && i <= lifetime.BlockEnd &&
                        IsNullStoreToField(body, i, enumField))
                        continue;

                    return false;
                }

                if (instr.opcode != OpCodes.Ldfld || i < lifetime.TryStart || i > lifetime.BlockEnd ||
                    i + 1 >= body.Count)
                    return false;

                var next = body[i + 1];
                if (i < lifetime.FinallyStart)
                {
                    if (!HarmonyIl.IsCallTo(next, EnumeratorMoveNextMethod) &&
                        !HarmonyIl.IsCallTo(next, EnumeratorCurrentGetter))
                        return false;
                }
                else
                {
                    if (HarmonyIl.IsCallTo(next, DisposableDisposeMethod))
                        disposedByLifetime[ownerIndex] = true;
                    else if (next.opcode != OpCodes.Brfalse && next.opcode != OpCodes.Brfalse_S &&
                             next.opcode != OpCodes.Brtrue && next.opcode != OpCodes.Brtrue_S)
                        return false;
                }
            }

            return disposedByLifetime.All(static disposed => disposed);
        }

        private static bool TryFindTryFinallyRange(
            IReadOnlyList<CodeInstruction> body,
            int storeEnumIdx,
            out int tryStart,
            out int finallyStart,
            out int blockEnd)
        {
            tryStart = storeEnumIdx + 1;
            finallyStart = -1;
            blockEnd = -1;

            if (tryStart < body.Count && body[tryStart].opcode == OpCodes.Nop &&
                !HasBlockType(body[tryStart], ExceptionBlockType.BeginExceptionBlock))
                tryStart++;

            if (tryStart >= body.Count || !HasBlockType(body[tryStart], ExceptionBlockType.BeginExceptionBlock))
                return false;

            var depth = 0;
            for (var i = tryStart; i < body.Count; i++)
            {
                foreach (var block in body[i].blocks)
                    switch (block.blockType)
                    {
                        case ExceptionBlockType.BeginExceptionBlock:
                            depth++;
                            break;
                        case ExceptionBlockType.BeginFinallyBlock when depth == 1 && finallyStart < 0:
                            finallyStart = i;
                            break;
                        case ExceptionBlockType.EndExceptionBlock:
                            depth--;
                            if (depth == 0)
                                blockEnd = i;
                            break;
                    }

                if (blockEnd >= 0)
                    break;
            }

            return finallyStart > tryStart && blockEnd >= finallyStart;
        }

        private static int FindPostFinallyNullClearIndex(
            IReadOnlyList<CodeInstruction> body,
            int blockEnd,
            FieldInfo enumField)
        {
            var limit = Math.Min(body.Count, blockEnd + 5);
            for (var i = blockEnd + 1; i < limit; i++)
            {
                var opcode = body[i].opcode;
                if (opcode == OpCodes.Nop || HarmonyIl.IsLdarg(0)(body[i]) || opcode == OpCodes.Ldnull)
                    continue;

                return IsNullStoreToField(body, i, enumField) ? i : -1;
            }

            return -1;
        }

        private static int FindOwningLifetimeIndex(
            List<(int StoreIdx, int TryStart, int FinallyStart, int BlockEnd, int ClearIdx)> lifetimes,
            int instructionIndex)
        {
            for (var i = 0; i < lifetimes.Count; i++)
            {
                var lifetime = lifetimes[i];
                if (instructionIndex >= lifetime.TryStart && instructionIndex <= lifetime.BlockEnd)
                    return i;
            }

            return -1;
        }

        private static bool TryGetLocalIndex(CodeInstruction instruction, out int localIndex, out bool isStore)
        {
            if (instruction.opcode == OpCodes.Stloc_0)
            {
                localIndex = 0;
                isStore = true;
                return true;
            }

            if (instruction.opcode == OpCodes.Stloc_1)
            {
                localIndex = 1;
                isStore = true;
                return true;
            }

            if (instruction.opcode == OpCodes.Stloc_2)
            {
                localIndex = 2;
                isStore = true;
                return true;
            }

            if (instruction.opcode == OpCodes.Stloc_3)
            {
                localIndex = 3;
                isStore = true;
                return true;
            }

            if (instruction.opcode == OpCodes.Stloc_S || instruction.opcode == OpCodes.Stloc)
            {
                localIndex = ExtractOperandLocalIndex(instruction.operand);
                isStore = true;
                return localIndex >= 0;
            }

            if (instruction.opcode == OpCodes.Ldloc_0)
            {
                localIndex = 0;
                isStore = false;
                return true;
            }

            if (instruction.opcode == OpCodes.Ldloc_1)
            {
                localIndex = 1;
                isStore = false;
                return true;
            }

            if (instruction.opcode == OpCodes.Ldloc_2)
            {
                localIndex = 2;
                isStore = false;
                return true;
            }

            if (instruction.opcode == OpCodes.Ldloc_3)
            {
                localIndex = 3;
                isStore = false;
                return true;
            }

            if (instruction.opcode == OpCodes.Ldloc_S || instruction.opcode == OpCodes.Ldloc ||
                instruction.opcode == OpCodes.Ldloca_S || instruction.opcode == OpCodes.Ldloca)
            {
                localIndex = ExtractOperandLocalIndex(instruction.operand);
                isStore = false;
                return localIndex >= 0;
            }

            localIndex = -1;
            isStore = false;
            return false;
        }

        private static int ExtractOperandLocalIndex(object? operand)
        {
            return operand switch
            {
                LocalBuilder lb => lb.LocalIndex,
                LocalVariableInfo lv => lv.LocalIndex,
                int i => i,
                byte b => b,
                short s => s,
                _ => -1,
            };
        }

        private static bool HasBlockType(CodeInstruction instruction, ExceptionBlockType blockType)
        {
            return instruction.blocks.Any(block => block.blockType == blockType);
        }

        private static bool TryExtractPerLoopQuery(
            IReadOnlyList<CodeInstruction> body,
            int iterateCallIndex,
            out HookBitMask mask,
            out bool requiresExecutionFinishedCheck)
        {
            mask = default;
            requiresExecutionFinishedCheck = false;

            var getEnumIdx = iterateCallIndex + 1;
            if (getEnumIdx + 2 >= body.Count ||
                !HarmonyIl.IsCallTo(body[getEnumIdx], EnumerableGetEnumeratorMethod))
                return false;

            var storeEnumIdx = getEnumIdx + 1;
            var isLocalEnum = TryGetLocalIndex(body[storeEnumIdx], out var enumLocal, out var isStore) && isStore;
            FieldInfo? enumField = null;
            if (!isLocalEnum && !IsFieldEnumeratorStore(body[storeEnumIdx], out enumField))
                return false;

            if (!TryFindTryFinallyRange(body, storeEnumIdx, out var tryStart, out var finallyStart, out var blockEnd))
                return false;

            var confined = isLocalEnum
                ? VerifyLocalEnumeratorConfinement(body, storeEnumIdx, enumLocal, tryStart, finallyStart, blockEnd)
                : VerifyFieldEnumeratorConfinement(body, enumField!);
            if (!confined)
                return false;

            // Verify no external branches jump into the loop interior, and no nested IterateHookListeners exist.
            var interiorLabels = new HashSet<Label>();
            for (var i = tryStart; i < finallyStart; i++)
            {
                if (IsIterateHookCall(body[i]))
                    return false;

                foreach (var label in body[i].labels)
                    interiorLabels.Add(label);
            }

            for (var i = 0; i < body.Count; i++)
            {
                if (i >= tryStart && i < finallyStart)
                    continue;

                if (body[i].operand is Label target && interiorLabels.Contains(target))
                    return false;

                if (body[i].operand is Label[] targets)
                    foreach (var switchTarget in targets)
                        if (interiorLabels.Contains(switchTarget))
                            return false;
            }

            if (HasUnsafeCalls(body, tryStart, finallyStart))
                return false;

            var hasHookCall = false;
            for (var i = tryStart; i < finallyStart; i++)
            {
                var instruction = body[i];
                if (HarmonyIl.IsCallTo(instruction, InvokeExecutionFinishedMethod))
                {
                    requiresExecutionFinishedCheck = true;
                    continue;
                }

                if ((instruction.opcode != OpCodes.Callvirt && instruction.opcode != OpCodes.Call) ||
                    instruction.operand is not MethodInfo method)
                    continue;

                if (!ModelHookIndex.TryGetHookSlot(method, out var slot))
                    continue;

                mask = mask.Union(HookBitMask.FromSlot(slot));
                hasHookCall = true;
            }

            return hasHookCall;
        }

        private static IEnumerable<CardModel> GetRecalculableCards(PlayerCombatState combatState)
        {
            if (!ModelHookIndex.CanUseFastRecalculateCardValues ||
                PlayerCombatStateAllCardsProbe.HasForeignPatches())
                return combatState.AllCards;

            List<CardModel>? snapshot = null;
            foreach (var pile in combatState.AllPiles)
            {
                if (!CardContainerIndex.TryGetPileRecalculableEnchantedCards(pile, out var enchanted))
                    return combatState.AllCards;

                if (enchanted.Count == 0)
                    continue;

                snapshot ??= [];
                snapshot.AddRange(enchanted);
            }

            return snapshot ?? (IEnumerable<CardModel>)[];
        }

        internal sealed class IterateHookListenersCardsPatch : IPatchMethod
        {
            public static string PatchId => "ritsulib_perf_iterate_hook_listeners_cards";
            public static string Description => "Route scoped hook iterations through per-pile active card indices";
            public static bool IsCritical => false;

            public static ModPatchTarget[] GetTargets()
            {
                return
                [
                    new(typeof(CombatState), nameof(CombatState.IterateHookListeners), Type.EmptyTypes,
                        MethodType.Enumerator),
                    new(typeof(RunState), nameof(RunState.IterateHookListeners), [typeof(ICombatState)],
                        MethodType.Enumerator),
                ];
            }

            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var rewriter = HarmonyIlRewriter.From(instructions);
                rewriter.TryReplaceFirst(
                        "Route CardPile.Cards through ModelHookIndex.GetCardsForHookIteration",
                        HarmonyIlPattern.Sequence(HarmonyIl.IsCall(CardsGetter)),
                        [HarmonyIl.Call(GetCardsForHookIterationMethod)])
                    .RequireExactSitesOrAlreadySatisfied();
                return rewriter.InstructionsChecked();
            }
        }

        internal sealed class HookMethodQueryScopePatch : IPatchMethod
        {
            public static string PatchId => "ritsulib_perf_hook_method_query_scope";

            public static string Description =>
                "Attach query-specific card filter scopes to Hook and CardCostHelper dispatches";

            public static bool IsCritical => false;

            public static ModPatchTarget[] GetTargets()
            {
                var targets = new List<ModPatchTarget>();
                CollectTargets(typeof(Hook), targets);
                CollectTargets(typeof(CardCostHelper), targets);
                return [.. targets];
            }

            private static void CollectTargets(Type hostType, List<ModPatchTarget> targets)
            {
                foreach (var method in hostType.GetMethods(
                             BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static |
                             BindingFlags.DeclaredOnly))
                {
                    if (method.IsGenericMethodDefinition || method.Name == "IterateCombatHookListeners")
                        continue;

                    if (method.GetCustomAttribute<AsyncStateMachineAttribute>() != null)
                    {
                        var moveNext = AccessTools.AsyncMoveNext(method);
                        if (moveNext == null)
                            continue;

                        var asyncBody = HarmonyIlMethodReader.Read(moveNext);
                        if (TryExtractHookQuery(asyncBody, out _, out _))
                            targets.Add(new(moveNext.DeclaringType!, moveNext.Name, Type.EmptyTypes));
                        continue;
                    }

                    var body = HarmonyIlMethodReader.Read(method);
                    if (!TryExtractHookQuery(body, out _, out _))
                        continue;

                    var paramTypes = method.GetParameters().Select(static p => p.ParameterType).ToArray();
                    targets.Add(new(hostType, method.Name, paramTypes));
                }
            }

            [HarmonyPriority(Priority.Last)]
            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var rewriter = HarmonyIlRewriter.From(instructions);
                var iterateMatches =
                    rewriter.FindMatches(HarmonyIlPattern.Sequence(IsIterateHookCall), "IterateHookListeners");
                if (iterateMatches.Count == 0)
                    return rewriter.Instructions();

                for (var i = iterateMatches.Count - 1; i >= 0; i--)
                {
                    var match = iterateMatches.Items[i];
                    if (!TryExtractPerLoopQuery(rewriter.Code, match.Index, out var loopMask,
                            out var loopRequiresExecFinished))
                        continue;

                    var queryId = ModelHookIndex.RegisterQuery(loopMask, loopRequiresExecFinished);
                    rewriter.InsertAfter(match, [HarmonyIl.LdcI4(queryId), HarmonyIl.Call(ScopeByQueryIdMethod)]);
                }

                return rewriter.InstructionsChecked();
            }
        }

        internal sealed class ExecutionFinishedAddPatch : IPatchMethod
        {
            public static string PatchId => "ritsulib_perf_execution_finished_add";
            public static string Description => "Track active ExecutionFinished event subscriptions";
            public static bool IsCritical => false;

            public static ModPatchTarget[] GetTargets()
            {
                return [new(typeof(AbstractModel), "add_ExecutionFinished", [typeof(Action<AbstractModel>)])];
            }

            public static void Postfix(AbstractModel __instance)
            {
                ModelHookIndex.SyncExecutionFinishedSubscription(__instance);
            }
        }

        internal sealed class ExecutionFinishedRemovePatch : IPatchMethod
        {
            public static string PatchId => "ritsulib_perf_execution_finished_remove";
            public static string Description => "Track active ExecutionFinished event unsubscriptions";
            public static bool IsCritical => false;

            public static ModPatchTarget[] GetTargets()
            {
                return [new(typeof(AbstractModel), "remove_ExecutionFinished", [typeof(Action<AbstractModel>)])];
            }

            public static void Postfix(AbstractModel __instance)
            {
                ModelHookIndex.SyncExecutionFinishedSubscription(__instance);
            }
        }

        internal sealed class CardDerivedStateInvalidationPatch : IPatchMethod
        {
            public static string PatchId => "ritsulib_perf_card_derived_state_invalidation";

            public static string Description =>
                "Invalidate pile derived hook indices on card enchantment/affliction changes";

            public static bool IsCritical => false;

            public static ModPatchTarget[] GetTargets()
            {
                return
                [
                    new(typeof(CardModel), nameof(CardModel.EnchantInternal),
                        [typeof(EnchantmentModel), typeof(decimal)]),
                    new(typeof(CardModel), nameof(CardModel.ClearEnchantmentInternal), Type.EmptyTypes),
                    new(typeof(CardModel), nameof(CardModel.AfflictInternal),
                        [typeof(AfflictionModel), typeof(decimal)]),
                    new(typeof(CardModel), nameof(CardModel.ClearAfflictionInternal), Type.EmptyTypes),
                ];
            }

            public static void Prefix(CardModel __instance)
            {
                CardContainerIndex.NotifyCardDerivedStateChanged(__instance);
            }

            public static void Postfix(CardModel __instance)
            {
                CardContainerIndex.NotifyCardDerivedStateChanged(__instance);
            }
        }

        internal sealed class PlayerCombatStateRecalculateCardValuesPatch : IPatchMethod
        {
            public static string PatchId => "ritsulib_perf_player_combat_state_recalculate_card_values";

            public static string Description =>
                "Iterate only enchanted cards during PlayerCombatState.RecalculateCardValues via transpiler";

            public static bool IsCritical => false;

            public static ModPatchTarget[] GetTargets()
            {
                return
                [
                    new(typeof(PlayerCombatState), nameof(PlayerCombatState.RecalculateCardValues), Type.EmptyTypes),
                ];
            }

            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var rewriter = HarmonyIlRewriter.From(instructions);
                rewriter.ReplaceCall(
                        "Iterate enchanted card snapshot in RecalculateCardValues",
                        PlayerCombatStateAllCardsGetter,
                        GetRecalculableCardsMethod)
                    .RequireExactSitesOrAlreadySatisfied();
                return rewriter.InstructionsChecked();
            }
        }
    }
}

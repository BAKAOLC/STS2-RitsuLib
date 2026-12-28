using System.Collections;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Patching.Models;
using STS2RitsuLib.Performance;
using STS2RitsuLib.Utils.HarmonyIl;

namespace STS2RitsuLib.Lifecycle.Patches
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Skips inherited empty Task hooks at verified dispatch sites while preserving enumeration and completion.
    ///     </para>
    ///     <para xml:lang="zh-CN">在已验证的调度位置跳过继承的空 Task 钩子，并保留枚举和完成通知。</para>
    /// </summary>
    internal sealed class EmptyModelHookDispatchPatch : IPatchMethod
    {
        private static readonly object Inherited = new();
        private static readonly object Overridden = new();

        private static readonly MethodInfo CompletedTaskGetter =
            AccessTools.PropertyGetter(typeof(Task), nameof(Task.CompletedTask));

        private static readonly MethodInfo ShouldSkipMethod =
            AccessTools.DeclaredMethod(typeof(EmptyModelHookDispatchPatch), nameof(ShouldSkip));

        private static readonly MethodInfo GetAwaiterMethod =
            AccessTools.DeclaredMethod(typeof(Task), nameof(Task.GetAwaiter));

        private static readonly MethodInfo GetResultMethod =
            AccessTools.DeclaredMethod(typeof(TaskAwaiter), nameof(TaskAwaiter.GetResult));

        private static readonly MethodInfo IsCompletedGetter =
            AccessTools.PropertyGetter(typeof(TaskAwaiter), nameof(TaskAwaiter.IsCompleted));

        private static readonly MethodInfo[] TaskMethods =
            [CompletedTaskGetter, GetAwaiterMethod, GetResultMethod, IsCompletedGetter];

        private static readonly HashSet<MethodInfo> EmptyHooks =
            [.. typeof(AbstractModel).GetMethods().Where(IsEmptyTaskHook)];

        private static readonly Assembly HarmonyAssembly = typeof(Harmony).Assembly;

        private static readonly IDictionary Detours =
            (IDictionary)HarmonyAssembly.GetType("HarmonyLib.PatchTools", true)!
                .GetField("detours", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;

        internal static readonly MethodInfo DetourMethod =
            AccessTools.DeclaredMethod(HarmonyAssembly.GetType("HarmonyLib.PatchTools", true)!, "DetourMethod",
                [typeof(MethodBase), typeof(MethodBase)]);

        private static readonly Type? PatchInfoType = HarmonyAssembly.GetType("HarmonyLib.PatchInfo", false);

        internal static readonly MethodInfo? UpdatePatchInfoMethod =
            PatchInfoType == null
                ? null
                : AccessTools.DeclaredMethod(
                    HarmonyAssembly.GetType("HarmonyLib.HarmonySharedState", false), "UpdatePatchInfo",
                    [typeof(MethodBase), typeof(MethodInfo), PatchInfoType]);

        private static readonly Dictionary<MethodInfo, HookPlan> Hooks =
            EmptyHooks.ToDictionary(hook => hook, hook => new HookPlan(hook));

        private static readonly Lock PlanGate = new();
        private static HookPlan[] _plans = [];
        private static readonly Dictionary<MethodInfo, int> PlanIndices = [];
        private static int _hasForeignHarmony;
        private static int _observerState;
        private static int _hasTaskDetours;

        internal static bool IsDetourObserverActive => Volatile.Read(ref _observerState) == 1;

        static EmptyModelHookDispatchPatch()
        {
            AppDomain.CurrentDomain.AssemblyLoad += (_, args) => CheckHarmonyAssembly(args.LoadedAssembly);
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                CheckHarmonyAssembly(assembly);
        }

        public static string PatchId => "empty_model_hook_dispatch";
        public static string Description => "Skip unpatched inherited empty hooks at compatible dispatch sites";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            List<ModPatchTarget> targets = [];
            foreach (var method in typeof(Hook).GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                if (method.GetCustomAttribute<AsyncStateMachineAttribute>() == null)
                    continue;
                var moveNext = AccessTools.AsyncMoveNext(method);
                if (moveNext != null && HarmonyIlMethodReader.Read(moveNext).Any(IsHookCall))
                    targets.Add(new(moveNext.DeclaringType!, moveNext.Name, Type.EmptyTypes));
            }

            return [.. targets];
        }

        [HarmonyPriority(Priority.Last)]
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
            ILGenerator generator)
        {
            var rewriter = HarmonyIlRewriter.From(instructions);
            foreach (var match in rewriter.FindAll(IsHookCall).Items.Reverse())
            {
                var hook = match.GetMethodOperand(rewriter.Code, 0);
                int index;
                lock (PlanGate)
                {
                    if (!PlanIndices.TryGetValue(hook, out index))
                    {
                        index = _plans.Length;
                        Volatile.Write(ref _plans, [.. _plans, Hooks[hook]]);
                        PlanIndices.Add(hook, index);
                    }
                }

                HarmonyAsyncIl.TryInsertCompletedTaskCallGuard(rewriter, match, generator, locals =>
                [
                    locals[0].Load(),
                    HarmonyIl.LdcI4(index),
                    HarmonyIl.Call(ShouldSkipMethod),
                ]);
            }

            return rewriter.Instructions();
        }

        private static bool IsHookCall(CodeInstruction instruction)
        {
            return instruction.opcode == OpCodes.Callvirt && instruction.operand is MethodInfo method &&
                   EmptyHooks.Contains(method);
        }

        private static bool IsEmptyTaskHook(MethodInfo method)
        {
            if (!method.IsVirtual || method.IsAbstract || method.ReturnType != typeof(Task) ||
                method.GetParameters().Any(parameter => parameter.ParameterType.IsByRef))
                return false;
            var body = HarmonyIlMethodReader.Read(method).Where(instruction => instruction.opcode != OpCodes.Nop)
                .ToArray();
            return body.Length == 2 && body[0].Calls(CompletedTaskGetter) && body[1].opcode == OpCodes.Ret;
        }

        private static bool ShouldSkip(AbstractModel model, int index)
        {
            return Volatile.Read(ref _plans)[index].CanSkip(model);
        }

        private static void CheckHarmonyAssembly(Assembly assembly)
        {
            if (assembly != HarmonyAssembly && assembly.GetType(typeof(Harmony).FullName!, false) != null)
                Volatile.Write(ref _hasForeignHarmony, 1);
        }

        internal static void ObserveDetour(MethodBase method)
        {
            ModelHookIndex.ObserveDetour(method);
            lock (Detours)
            {
                if (method == DetourMethod)
                {
                    Volatile.Write(ref _observerState, 2);
                    return;
                }

                if (_observerState == 0)
                {
                    foreach (var (hook, plan) in Hooks)
                        if (Detours.Contains(hook))
                            plan.MarkDetoured();
                    if (TaskMethods.Any(Detours.Contains))
                        Volatile.Write(ref _hasTaskDetours, 1);
                }

                if (method is MethodInfo info && Hooks.TryGetValue(info, out var changed))
                    changed.MarkDetoured();
                if (TaskMethods.Contains(method))
                    Volatile.Write(ref _hasTaskDetours, 1);
                if (_observerState == 0)
                    Volatile.Write(ref _observerState, 1);
            }
        }

        private sealed class HookPlan
        {
            private readonly MethodInfo _hook;
            private readonly Type[] _parameterTypes;
            private readonly ConditionalWeakTable<Type, object> _types = new();
            private readonly ConditionalWeakTable<Type, object>.CreateValueCallback _classify;
            private int _hasDetour;

            internal HookPlan(MethodInfo hook)
            {
                _hook = hook;
                _parameterTypes = [.. hook.GetParameters().Select(parameter => parameter.ParameterType)];
                _classify = Classify;
            }

            internal bool CanSkip(AbstractModel model)
            {
                return Volatile.Read(ref _observerState) == 1 &&
                       Volatile.Read(ref _hasForeignHarmony) == 0 &&
                       Volatile.Read(ref _hasTaskDetours) == 0 && Volatile.Read(ref _hasDetour) == 0 &&
                       ReferenceEquals(_types.GetValue(model.GetType(), _classify), Inherited);
            }

            internal void MarkDetoured()
            {
                Volatile.Write(ref _hasDetour, 1);
            }

            private object Classify(Type type)
            {
                for (var current = type;
                     current != typeof(AbstractModel) && current != null;
                     current = current.BaseType)
                    foreach (var method in current.GetMethods(BindingFlags.Public | BindingFlags.NonPublic |
                                                              BindingFlags.Instance | BindingFlags.DeclaredOnly))
                        if (method.IsVirtual &&
                            (method.GetBaseDefinition() == _hook ||
                             (method.Name == _hook.Name &&
                              method.IsDefined(typeof(PreserveBaseOverridesAttribute), false) &&
                              method.GetParameters().Select(parameter => parameter.ParameterType)
                                  .SequenceEqual(_parameterTypes))))
                            return Overridden;
                return Inherited;
            }
        }
    }

    internal sealed class EmptyModelHookDetourPatch : IPatchMethod
    {
        public static string PatchId => "empty_model_hook_detour_observer";
        public static string Description => "Invalidate empty hook decisions before Harmony installs detours";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            var target = EmptyModelHookDispatchPatch.DetourMethod;
            return [new(target.DeclaringType!, target.Name, [typeof(MethodBase), typeof(MethodBase)])];
        }

        [HarmonyPriority(Priority.First)]
        public static void Prefix(MethodBase method)
        {
            EmptyModelHookDispatchPatch.ObserveDetour(method);
        }
    }
}

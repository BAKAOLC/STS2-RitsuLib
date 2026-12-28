using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.Patching.Core;
using STS2RitsuLib.Patching.Models;
using STS2RitsuLib.Utils.HarmonyIl;

namespace STS2RitsuLib.Lifecycle.Patches
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Reuses native hook-listener snapshot buffers while retaining the game's enumeration and validity checks.
    ///     </para>
    ///     <para xml:lang="zh-CN">复用原版钩子监听器快照缓冲区，并保留游戏的枚举流程和有效性检查。</para>
    /// </summary>
    internal static class HookListenerSnapshotPatches
    {
        private const int MaxRetainedSnapshots = 8;
        private const int MaxRetainedCapacity = 32768;
        private const int MaxTotalRetainedCapacity = 65536;
        private const int MaxThreadSpareCapacity = 512;
        private static readonly Lock Gate = new();
        private static readonly Stack<List<AbstractModel>> Available = new(MaxRetainedSnapshots);
        private static readonly ConditionalWeakTable<object, List<AbstractModel>> Active = new();
        private static int _totalRetainedCapacity;

        [ThreadStatic] private static List<AbstractModel>? _threadSpare;

        private static readonly ConstructorInfo SnapshotConstructor =
            AccessTools.Constructor(typeof(List<AbstractModel>), [typeof(int)]);

        private static readonly MethodInfo RentMethod =
            AccessTools.DeclaredMethod(typeof(HookListenerSnapshotPatches), nameof(Rent));

        private static List<AbstractModel> Rent(int capacity, object iterator)
        {
            List<AbstractModel> snapshot;
            var spare = _threadSpare;
            if (spare != null)
            {
                _threadSpare = null;
                snapshot = spare;
            }
            else
            {
                lock (Gate)
                {
                    if (Available.Count > 0)
                    {
                        snapshot = Available.Pop();
                        _totalRetainedCapacity = Math.Max(0, _totalRetainedCapacity - snapshot.Capacity);
                    }
                    else
                    {
                        snapshot = new(capacity);
                    }
                }
            }

            snapshot.EnsureCapacity(capacity);
            Active.AddOrUpdate(iterator, snapshot);
            return snapshot;
        }

        private static void Release(object iterator)
        {
            if (!Active.TryGetValue(iterator, out var snapshot) || !Active.Remove(iterator))
                return;

            snapshot.Clear();
            if (_threadSpare == null && snapshot.Capacity <= MaxThreadSpareCapacity)
            {
                _threadSpare = snapshot;
                return;
            }

            if (snapshot.Capacity > MaxRetainedCapacity)
                return;

            lock (Gate)
            {
                if (Available.Count < MaxRetainedSnapshots &&
                    _totalRetainedCapacity + snapshot.Capacity <= MaxTotalRetainedCapacity)
                {
                    Available.Push(snapshot);
                    _totalRetainedCapacity += snapshot.Capacity;
                }
            }
        }

        internal static void TrimIdlePool()
        {
            _threadSpare = null;
            lock (Gate)
            {
                Available.Clear();
                _totalRetainedCapacity = 0;
            }
        }

        internal sealed class SnapshotPatch : IPatchMethod
        {
            public static string PatchId => "hook_listener_snapshot_buffers";
            public static string Description => "Reuse native hook listener snapshot buffers";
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
                        "Reuse native hook listener snapshot",
                        HarmonyIlPattern.Sequence(HarmonyIl.IsNewobj(SnapshotConstructor)),
                        [HarmonyIl.Ldarg(0), HarmonyIl.Call(RentMethod)])
                    .RequireExactSitesOrAlreadySatisfied();
                return rewriter.Instructions();
            }
        }

        internal sealed class DisposePatch : IPatchMethod
        {
            public static string PatchId => "hook_listener_snapshot_release";
            public static string Description => "Release hook listener snapshots after native iterator disposal";
            public static bool IsCritical => false;

            public static ModPatchTarget[] GetTargets()
            {
                return
                [
                    .. SnapshotPatch.GetTargets().Select(target =>
                    {
                        var iteratorType = PatchTargetMethodResolver.ResolveRequired(target).DeclaringType!;
                        var dispose = iteratorType.GetInterfaceMap(typeof(IDisposable)).TargetMethods[0];
                        return new ModPatchTarget(iteratorType, dispose.Name, Type.EmptyTypes);
                    }),
                ];
            }

            public static void Postfix(object __instance, bool __runOriginal)
            {
                if (__runOriginal)
                    Release(__instance);
            }
        }
    }
}

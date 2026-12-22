using System.Collections.ObjectModel;
using System.Reflection;
using HarmonyLib;
using STS2RitsuLib.Patching.Core;
using STS2RitsuLib.Patching.Inlining;
using STS2RitsuLib.Utils.HarmonyIl;

namespace STS2RitsuLib.Patching.Compat
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Avoids duplicate bulk targets and redundant unpatch rebuilds, and supports snapshots of unpatched methods.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         避免批量目标重复和无效卸载的重复构建，并支持对未打补丁的方法创建快照。
    ///     </para>
    /// </summary>
    internal static class HarmonyRuntimeCompat
    {
        private const string HarmonyId = Const.ModId + ".harmony-runtime-compat";
        private static readonly Lock InstallLock = new();
        private static readonly ReadOnlyCollection<Patch> EmptyTranspilers = Array.AsReadOnly<Patch>([]);
        private static object? _processorLock;
        private static bool _installed;

        internal static void Install(Action<string> warn)
        {
            lock (InstallLock)
            {
                if (_installed)
                    return;

                var harmony = new Harmony(HarmonyId);
                TryPatch(harmony, AccessTools.DeclaredMethod(typeof(AccessTools),
                        nameof(AccessTools.GetMethodByModuleAndToken), [typeof(string), typeof(int)]),
                    nameof(ResolvePatchMethod), null, null, warn);
                TryPatch(harmony, AccessTools.DeclaredMethod(typeof(Harmony), nameof(Harmony.UnpatchAll),
                        [typeof(string)]),
                    nameof(UnpatchAllByOwner), null, null, warn);
                TryPatch(harmony, AccessTools.DeclaredMethod(typeof(PatchClassProcessor), "GetBulkMethods"),
                    null, nameof(DeduplicateBulkTargets), null, warn);

                _processorLock = AccessTools.Field(typeof(PatchProcessor), "locker")?.GetValue(null);
                if (_processorLock != null)
                {
                    TryPatch(harmony, AccessTools.DeclaredMethod(typeof(PatchProcessor), nameof(PatchProcessor.Unpatch),
                            [typeof(HarmonyPatchType), typeof(string)]),
                        nameof(SkipUnmatchedUnpatch), null, null, warn);
                    TryPatch(harmony, AccessTools.DeclaredMethod(typeof(PatchProcessor), nameof(PatchProcessor.Unpatch),
                            [typeof(MethodInfo)]),
                        nameof(SkipUnmatchedMethodUnpatch), null, null, warn);
                }
                else
                    warn("[HarmonyRuntimeCompat] PatchProcessor lock unavailable; unpatch optimization not installed.");

                var serialization = typeof(Harmony).Assembly.GetType("HarmonyLib.PatchInfoSerialization");
                TryPatch(harmony, serialization == null
                        ? null
                        : AccessTools.DeclaredMethod(serialization, "PriorityComparer",
                            [typeof(object), typeof(int), typeof(int)]),
                    nameof(ComparePatchPriority), null, null, warn);

                var functions = typeof(Harmony).Assembly.GetType("HarmonyLib.PatchFunctions");
                TryPatch(harmony, functions == null
                        ? null
                        : AccessTools.DeclaredMethod(functions, "ReversePatch",
                            [typeof(HarmonyMethod), typeof(MethodBase), typeof(MethodInfo)]),
                    null, null, nameof(ReverseSnapshotTranspiler), warn);
                HarmonyInliningProtectionService.Install(harmony, warn);
                _installed = true;
            }
        }

        private static void TryPatch(
            Harmony harmony,
            MethodInfo? target,
            string? prefix,
            string? postfix,
            string? transpiler,
            Action<string> warn)
        {
            if (target == null)
            {
                warn($"[HarmonyRuntimeCompat] Target unavailable for {prefix ?? postfix ?? transpiler}.");
                return;
            }

            try
            {
                if (Harmony.GetPatchInfo(target)?.Owners.Contains(HarmonyId) == true)
                    return;

                PatchInliningGuard.Prepare(target);
                harmony.Patch(target, Resolve(prefix), Resolve(postfix), Resolve(transpiler));
            }
            catch (Exception exception) when (RitsuLibExceptionPolicy.IsRecoverable(exception))
            {
                warn($"[HarmonyRuntimeCompat] Could not patch {target.Name}: {exception}");
            }

            return;

            static HarmonyMethod? Resolve(string? name)
            {
                return name == null ? null : new(typeof(HarmonyRuntimeCompat), name);
            }
        }

        private static bool ResolvePatchMethod([HarmonyArgument("moduleGUID")] string moduleGuid, int token,
            ref MethodInfo? __result)
        {
            if (!HarmonyModuleLookupCache.TryResolve(moduleGuid, token, out var method))
                return true;
            __result = method;
            return false;
        }

        private static bool UnpatchAllByOwner(Harmony __instance,
            [HarmonyArgument("harmonyID")] string? harmonyId)
        {
            // UnpatchAll treats this as a literal owner; PatchProcessor treats it as a wildcard.
            if (harmonyId == "*")
                return true;

            foreach (var original in Harmony.GetAllPatchedMethods())
            {
                var info = Harmony.GetPatchInfo(original);
                if (info == null || (harmonyId != null && !info.Owners.Contains(harmonyId)))
                    continue;

                __instance.Unpatch(original,
                    original.HasMethodBody() ? HarmonyPatchType.All : HarmonyPatchType.Transpiler,
                    harmonyId ?? "*");
            }

            return false;
        }

        private static void DeduplicateBulkTargets(ref List<MethodBase> __result)
        {
            if (__result.Count > 1)
                __result = [.. __result.Distinct()];
        }

        private static bool SkipUnmatchedUnpatch(
            PatchProcessor __instance,
            MethodBase? ___original,
            HarmonyPatchType type,
            [HarmonyArgument("harmonyID")] string? harmonyId,
            ref PatchProcessor __result)
        {
            if (___original == null)
                return true;

            lock (_processorLock!)
            {
                var info = Harmony.GetPatchInfo(___original);
                if (type == HarmonyPatchType.All)
                {
                    if (info != null && (harmonyId == "*" ? info.Owners.Count > 0 : info.Owners.Contains(harmonyId!)))
                        return true;
                }
                else
                {
                    var patches = type switch
                    {
                        HarmonyPatchType.Prefix => info?.Prefixes,
                        HarmonyPatchType.Postfix => info?.Postfixes,
                        HarmonyPatchType.Transpiler => info?.Transpilers,
                        HarmonyPatchType.Finalizer => info?.Finalizers,
                        _ => null,
                    };
                    if (type is not (HarmonyPatchType.Prefix or HarmonyPatchType.Postfix or
                        HarmonyPatchType.Transpiler or HarmonyPatchType.Finalizer))
                        return true;
                    if (patches?.Any(patch => harmonyId == "*" || patch.owner == harmonyId) == true)
                        return true;
                }
            }

            __result = __instance;
            return false;
        }

        private static IEnumerable<CodeInstruction> ReverseSnapshotTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var field = AccessTools.Field(typeof(Patches), nameof(Patches.Transpilers));
            var replacement = AccessTools.DeclaredMethod(typeof(HarmonyRuntimeCompat), nameof(GetSnapshotTranspilers));
            var rewriter = HarmonyIlRewriter.From(instructions);
            rewriter.ReplaceEach(
                    "Preserve unpatched Harmony snapshots",
                    (code, index) => code[index].LoadsField(field),
                    (_, _) => [HarmonyIl.Call(replacement)])
                .RequireApplied();
            return rewriter.Instructions();
        }

        private static bool SkipUnmatchedMethodUnpatch(PatchProcessor __instance, MethodBase? ___original,
            MethodInfo patch, ref PatchProcessor __result)
        {
            if (___original == null)
                return true;

            lock (_processorLock!)
            {
                var info = Harmony.GetPatchInfo(___original);
                if (info != null &&
                    (ContainsPatchMethod(info.Prefixes, patch) || ContainsPatchMethod(info.Postfixes, patch) ||
                     ContainsPatchMethod(info.Transpilers, patch) || ContainsPatchMethod(info.Finalizers, patch) ||
                     ContainsPatchMethod(info.InnerPrefixes, patch) || ContainsPatchMethod(info.InnerPostfixes, patch)))
                    return true;
            }

            __result = __instance;
            return false;
        }

        private static bool ContainsPatchMethod(IReadOnlyList<Patch> patches, MethodInfo method)
        {
            // ReSharper disable once ForCanBeConvertedToForeach
            for (var i = 0; i < patches.Count; i++)
                if (patches[i].PatchMethod == method)
                    return true;
            return false;
        }

        private static bool ComparePatchPriority(object? obj, int index, int priority, ref int __result)
        {
            if (obj is not Patch patch)
                return true;

            __result = priority != patch.priority ? -priority.CompareTo(patch.priority) : index.CompareTo(patch.index);
            return false;
        }

        private static ReadOnlyCollection<Patch> GetSnapshotTranspilers(Patches? patches)
        {
            return patches?.Transpilers ?? EmptyTranspilers;
        }
    }
}

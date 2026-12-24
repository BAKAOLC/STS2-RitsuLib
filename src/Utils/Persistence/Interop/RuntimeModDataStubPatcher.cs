using System.Collections.Concurrent;
using System.Reflection;
using HarmonyLib;
using STS2RitsuLib.Data;
using STS2RitsuLib.Diagnostics;
using STS2RitsuLib.Patching.Core;
using STS2RitsuLib.Patching.Diagnostics;
using STS2RitsuLib.Patching.Inlining;

namespace STS2RitsuLib.Utils.Persistence.Interop
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Installs Harmony prefixes that route compatible provider stub methods through RitsuLib mod-data
    ///         storage.
    ///     </para>
    ///     <para xml:lang="zh-CN">安装 Harmony 前置补丁，将兼容提供程序的存根方法路由到 RitsuLib 模组数据存储。</para>
    /// </summary>
    internal static class RuntimeModDataStubPatcher
    {
        private const string HarmonyId = $"{Const.ModId}.mod-data-interop";

        private const BindingFlags StaticMethodFlags =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;

        private static readonly Lock Gate = new();
        private static readonly Harmony Harmony = new(HarmonyId);
        private static readonly HashSet<MethodBase> PatchedMethods = [];
        private static readonly HashSet<MethodBase> UncertainTargets = [];
        private static readonly HashSet<MethodBase> ReportedUncertainDiagnostics = [];
        private static readonly Dictionary<MethodBase, StubRoute> Routes = [];
        private static readonly ConcurrentDictionary<MethodBase, MethodInfo> PrefixImplementations = new();

        private static readonly MethodInfo PrefixFactoryMethod =
            typeof(RuntimeModDataStubPatcher).GetMethod(nameof(CreatePrefix), StaticMethodFlags)!;

        private static readonly MethodInfo GetPrefixOpen =
            typeof(RuntimeModDataStubPatcher).GetMethod(nameof(GetPrefix), StaticMethodFlags)!;

        private static readonly MethodInfo ModifyPrefixOpen =
            typeof(RuntimeModDataStubPatcher).GetMethod(nameof(ModifyPrefix), StaticMethodFlags)!;

        private static readonly MethodInfo SavePrefixMethod =
            typeof(RuntimeModDataStubPatcher).GetMethod(nameof(SavePrefix), StaticMethodFlags)!;

        public static bool TryPatchEntry(
            Type providerType,
            string modId,
            string key,
            Type dataType,
            string? getMethodName,
            string? modifyMethodName,
            string? saveMethodName,
            Action registerStorage,
            out int patched,
            out string? failureReason)
        {
            var suffix = ToPascalIdentifier(key);
            patched = 0;
            failureReason = null;
            var plans = new List<StubPatchPlan>();

            if (providerType.ContainsGenericParameters)
            {
                failureReason =
                    $"ModData stub provider type '{providerType.FullName}' is an open generic type and cannot be patched.";
                return false;
            }

            if (dataType.ContainsGenericParameters)
            {
                failureReason =
                    $"ModData stub data type '{dataType.FullName}' is an open generic type and cannot be patched.";
                return false;
            }

            if (TryResolveGetMethod(providerType, dataType, getMethodName ?? $"Get{suffix}",
                    out var getMethod, out var getError))
                plans.Add(new(getMethod, GetPrefixOpen.MakeGenericMethod(dataType, getMethod.ReturnType)));
            else if (getMethodName != null)
            {
                failureReason =
                    $"Invalid ModData getter stub '{getMethodName}' on {providerType.FullName}: {getError}";
                return false;
            }

            if (TryResolveModifyMethod(providerType, dataType, modifyMethodName ?? $"Modify{suffix}",
                    out var modifyMethod, out var modifyError))
                plans.Add(new(modifyMethod, ModifyPrefixOpen.MakeGenericMethod(dataType)));
            else if (modifyMethodName != null)
            {
                failureReason =
                    $"Invalid ModData modifier stub '{modifyMethodName}' on {providerType.FullName}: {modifyError}";
                return false;
            }

            if (TryResolveSaveMethod(providerType, saveMethodName ?? $"Save{suffix}",
                    out var saveMethod, out var saveError))
                plans.Add(new(saveMethod, SavePrefixMethod));
            else if (saveMethodName != null)
            {
                failureReason =
                    $"Invalid ModData save stub '{saveMethodName}' on {providerType.FullName}: {saveError}";
                return false;
            }

            var route = new StubRoute(modId, key, dataType);
            lock (Gate)
            {
                foreach (var plan in plans)
                {
                    if (UncertainTargets.Contains(plan.Original))
                    {
                        failureReason =
                            $"Refused to re-patch uncertain ModData stub target '{FormatMethod(plan.Original)}'.";
                        return false;
                    }

                    if (Routes.TryGetValue(plan.Original, out var existingRoute) && existingRoute != route)
                        throw new InvalidOperationException(
                            $"ModData stub method '{FormatMethod(plan.Original)}' already routes to another entry.");
                }

                var installed = new List<StubPatchPlan>();
                var committed = false;
                try
                {
                    HarmonyInliningProtectionService.RegisterInternalOwner(HarmonyId);
                    foreach (var plan in plans)
                        PatchInliningGuard.Prepare(plan.Original);

                    foreach (var plan in plans)
                    {
                        if (PatchedMethods.Contains(plan.Original))
                            continue;

                        if (UncertainTargets.Contains(plan.Original))
                            throw new InvalidOperationException(
                                $"ModData stub target '{FormatMethod(plan.Original)}' is in Uncertain state.");

                        var enteredHarmony = false;
                        try
                        {
                            var applyOutcome = HarmonyPatchBatch.TryExecutePatchLocked(
                                plan.Original,
                                HarmonyId,
                                () =>
                                {
                                    PrefixImplementations[plan.Original] = plan.Prefix;
                                    Harmony.Patch(plan.Original, new(PrefixFactoryMethod));
                                },
                                out enteredHarmony);
                            if (applyOutcome.Status is AtomicApplyStatus.BlockedExternalOpenGeneric
                                or AtomicApplyStatus.BlockedIncompleteSnapshot)
                                throw new InvalidOperationException(
                                    applyOutcome.Detail ??
                                    $"Blocked by open-generic patch safety pre-check on '{FormatMethod(plan.Original)}'.");
                        }
                        catch
                        {
                            if (enteredHarmony)
                                MarkTargetUncertainNoLock(
                                    plan.Original,
                                    "Apply",
                                    "Harmony.Patch failed after entering mutation; retaining PrefixImplementations mapping.");
                            else
                                PrefixImplementations.TryRemove(plan.Original, out _);
                            throw;
                        }

                        installed.Add(plan);
                    }

                    registerStorage();
                    foreach (var plan in installed)
                    {
                        Routes.Add(plan.Original, route);
                        PatchedMethods.Add(plan.Original);
                    }

                    committed = true;
                    patched = installed.Count;
                    return true;
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    failureReason = ex.Message;
                    return false;
                }
                finally
                {
                    if (!committed)
                        for (var index = installed.Count - 1; index >= 0; index--)
                        {
                            var plan = installed[index];
                            TryOwnershipSafeRollbackNoLock(plan.Original);
                            Routes.Remove(plan.Original);
                            PatchedMethods.Remove(plan.Original);
                        }
                }
            }
        }

        internal static bool IsTargetUncertain(MethodBase target)
        {
            lock (Gate)
            {
                return UncertainTargets.Contains(target);
            }
        }

        internal static bool HasPrefixImplementation(MethodBase target)
        {
            return PrefixImplementations.ContainsKey(target);
        }

        private static void TryOwnershipSafeRollbackNoLock(MethodBase original)
        {
            if (UncertainTargets.Contains(original))
                return;

            var expected = new Dictionary<ExpectedOwnedPatchKey, int>
            {
                [new(HarmonyPatchKind.Prefix, PrefixFactoryMethod)] = 1,
            };
            try
            {
                var rollback = HarmonyPatchBatch.TryRollbackOwnedPatches(
                    original,
                    HarmonyId,
                    HarmonyPatchType.Prefix,
                    expected,
                    requireExactCounts: true);
                switch (rollback.Status)
                {
                    case AtomicRollbackStatus.Removed:
                    case AtomicRollbackStatus.NotPresent:
                        PrefixImplementations.TryRemove(original, out _);
                        break;
                    case AtomicRollbackStatus.SkippedIncompleteSnapshot:
                    case AtomicRollbackStatus.Unavailable:
                        MarkTargetUncertainNoLock(
                            original,
                            "Rollback",
                            $"Harmony patch state could not be verified atomically ({rollback.Detail ?? "unknown error"}); retained PrefixImplementations.");
                        break;
                    case AtomicRollbackStatus.SkippedExternalOpenGeneric:
                        MarkTargetUncertainNoLock(
                            original,
                            "Rollback",
                            $"{rollback.Detail ?? "External open-generic patch present on target"}; skipped unpatch and retained PrefixImplementations.");
                        break;
                    case AtomicRollbackStatus.SkippedOwnerAmbiguous:
                        MarkTargetUncertainNoLock(
                            original,
                            "Rollback",
                            $"{rollback.Detail ?? "Owned Harmony patch entry could not be uniquely verified"}; skipped unpatch and retained PrefixImplementations.");
                        break;
                }
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                MarkTargetUncertainNoLock(
                    original,
                    "Rollback",
                    $"Atomic Harmony rollback failed ({ex.GetBaseException().Message}); retained PrefixImplementations.");
            }
        }

        private static void MarkTargetUncertainNoLock(MethodBase original, string stage, string reason)
        {
            UncertainTargets.Add(original);
            if (!ReportedUncertainDiagnostics.Add(original))
                return;

            var targetSignature = HarmonyPatchDiagnostics.FormatMethodSignature(original);
            RitsuLibFramework.Logger.Warn(
                $"[RuntimeModDataInteropSource] Target '{targetSignature}' marked Uncertain at {stage}: {reason}");
            RitsuDiagnosticStore.RecordIssue(new(
                RitsuDiagnosticSeverity.Warning,
                RitsuDiagnosticCategory.FrameworkDegradedFeature,
                RitsuDiagnosticConfidence.Medium,
                false,
                $"moddata_stub_uncertain|{targetSignature}",
                $"RuntimeModDataStubPatcher.{stage}",
                "ModData interop stub target left in uncertain state",
                $"{targetSignature}: {reason}",
                TargetSignature: targetSignature));
        }

        private static MethodInfo CreatePrefix(MethodBase original)
        {
            return PrefixImplementations.TryGetValue(original, out var prefix)
                ? prefix
                : throw new InvalidOperationException(
                    $"No ModData prefix was prepared for '{FormatMethod(original)}'.");
        }

        private static bool TryResolveGetMethod(
            Type providerType,
            Type dataType,
            string methodName,
            out MethodInfo method,
            out string? invalidDetail)
        {
            method = null!;
            invalidDetail = null;
            var candidate = providerType.GetMethod(methodName, StaticMethodFlags, []);
            if (candidate == null)
            {
                invalidDetail =
                    $"expected static {methodName}() returning {dataType.FullName} or one of its base types, but the method was not found.";
                return false;
            }

            if (candidate.IsGenericMethodDefinition || candidate.ContainsGenericParameters)
            {
                invalidDetail = "open generic stub methods are not supported.";
                return false;
            }

            if (candidate.ReturnType == typeof(void) || !candidate.ReturnType.IsAssignableFrom(dataType))
            {
                invalidDetail =
                    $"expected static {methodName}() returning {dataType.FullName} or one of its base types.";
                return false;
            }

            method = candidate;
            return true;
        }

        private static bool TryResolveModifyMethod(
            Type providerType,
            Type dataType,
            string methodName,
            out MethodInfo method,
            out string? invalidDetail)
        {
            method = null!;
            invalidDetail = null;
            var actionType = typeof(Action<>).MakeGenericType(dataType);
            var candidate = providerType.GetMethod(methodName, StaticMethodFlags, [actionType]);
            if (candidate == null)
            {
                invalidDetail =
                    $"expected static void {methodName}(Action<{dataType.FullName}>), but the method was not found.";
                return false;
            }

            if (candidate.IsGenericMethodDefinition || candidate.ContainsGenericParameters)
            {
                invalidDetail = "open generic stub methods are not supported.";
                return false;
            }

            if (candidate.ReturnType != typeof(void))
            {
                invalidDetail = $"expected static void {methodName}(Action<{dataType.FullName}>).";
                return false;
            }

            method = candidate;
            return true;
        }

        private static bool TryResolveSaveMethod(
            Type providerType,
            string methodName,
            out MethodInfo method,
            out string? invalidDetail)
        {
            method = null!;
            invalidDetail = null;
            var candidate = providerType.GetMethod(methodName, StaticMethodFlags, []);
            if (candidate == null)
            {
                invalidDetail = $"expected static void {methodName}(), but the method was not found.";
                return false;
            }

            if (candidate.IsGenericMethodDefinition || candidate.ContainsGenericParameters)
            {
                invalidDetail = "open generic stub methods are not supported.";
                return false;
            }

            if (candidate.ReturnType != typeof(void))
            {
                invalidDetail = $"expected static void {methodName}().";
                return false;
            }

            method = candidate;
            return true;
        }

        private static bool GetPrefix<TData, TResult>(MethodBase __originalMethod, ref TResult __result)
            where TData : class, new()
            where TResult : class
        {
            if (!TryGetRoute(__originalMethod, out var route))
                return true;

            __result = (TResult)(object)ModDataStore.For(route.ModId).Get<TData>(route.Key);
            return false;
        }

        private static bool ModifyPrefix<TData>(MethodBase __originalMethod, Action<TData> __0)
            where TData : class, new()
        {
            if (!TryGetRoute(__originalMethod, out var route))
                return true;

            ModDataStore.For(route.ModId).Modify(route.Key, __0);
            return false;
        }

        private static bool SavePrefix(MethodBase __originalMethod)
        {
            if (!TryGetRoute(__originalMethod, out var route))
                return true;

            ModDataStore.For(route.ModId).Save(route.Key);
            return false;
        }

        private static bool TryGetRoute(MethodBase originalMethod, out StubRoute route)
        {
            if (RitsuLibFramework.IsExecutionHalted)
            {
                route = default;
                return false;
            }

            lock (Gate)
            {
                return Routes.TryGetValue(originalMethod, out route);
            }
        }

        private static string ToPascalIdentifier(string key)
        {
            var chars = new List<char>(key.Length);
            var upperNext = true;
            foreach (var ch in key)
            {
                if (!char.IsLetterOrDigit(ch))
                {
                    upperNext = true;
                    continue;
                }

                chars.Add(upperNext ? char.ToUpperInvariant(ch) : ch);
                upperNext = false;
            }

            return chars.Count == 0 ? "Data" : new([.. chars]);
        }

        private static string FormatMethod(MethodBase method)
        {
            return $"{method.DeclaringType?.FullName ?? "<unknown>"}.{method.Name}";
        }

        private readonly record struct StubRoute(string ModId, string Key, Type DataType);

        private readonly record struct StubPatchPlan(MethodInfo Original, MethodInfo Prefix);
    }
}

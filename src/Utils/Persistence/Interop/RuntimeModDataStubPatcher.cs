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
            out int patched)
        {
            var suffix = ToPascalIdentifier(key);
            patched = 0;
            var plans = new List<StubPatchPlan>();

            if (TryResolveGetMethod(providerType, dataType, getMethodName ?? $"Get{suffix}", getMethodName != null,
                    out var getMethod))
                plans.Add(new(getMethod, GetPrefixOpen.MakeGenericMethod(dataType, getMethod.ReturnType)));
            else if (getMethodName != null)
                return false;

            if (TryResolveModifyMethod(providerType, dataType, modifyMethodName ?? $"Modify{suffix}",
                    modifyMethodName != null, out var modifyMethod))
                plans.Add(new(modifyMethod, ModifyPrefixOpen.MakeGenericMethod(dataType)));
            else if (modifyMethodName != null)
                return false;

            if (TryResolveSaveMethod(providerType, saveMethodName ?? $"Save{suffix}", saveMethodName != null,
                    out var saveMethod))
                plans.Add(new(saveMethod, SavePrefixMethod));
            else if (saveMethodName != null)
                return false;

            var route = new StubRoute(modId, key, dataType);
            lock (Gate)
            {
                foreach (var plan in plans)
                {
                    if (UncertainTargets.Contains(plan.Original))
                    {
                        RitsuLibFramework.Logger.Warn(
                            $"[RuntimeModDataInteropSource] Refused to re-patch uncertain ModData stub target '{FormatMethod(plan.Original)}'.");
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

                        var preCheck = HarmonyPatchDiagnostics.CheckExternalOpenGenericConflict(
                            plan.Original,
                            HarmonyId);
                        if (preCheck.IsBlocked)
                            throw new InvalidOperationException(
                                preCheck.Reason ??
                                $"Blocked by conservative pre-check on '{FormatMethod(plan.Original)}'.");

                        PrefixImplementations[plan.Original] = plan.Prefix;
                        var enteredHarmony = false;
                        try
                        {
                            enteredHarmony = true;
                            Harmony.Patch(plan.Original, new(PrefixFactoryMethod));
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
                    RitsuLibFramework.Logger.Warn(
                        $"[RuntimeModDataInteropSource] Failed to route ModData entry '{modId}'::{key} on {providerType.FullName}: {ex.Message}");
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

            var snapshot = HarmonyPatchDiagnostics.InspectTargetPatches(original);
            if (!snapshot.IsComplete)
            {
                MarkTargetUncertainNoLock(
                    original,
                    "Rollback",
                    $"Incomplete Harmony patch snapshot ({snapshot.ReadError ?? "unknown error"}); retained PrefixImplementations.");
                return;
            }

            var hasExternalOpenGeneric = snapshot.Entries.Any(static entry =>
                !string.Equals(entry.Owner, HarmonyId, StringComparison.Ordinal) &&
                (entry.IsOpenGeneric || entry.DeclaringTypeIsOpenGeneric));
            if (hasExternalOpenGeneric)
            {
                MarkTargetUncertainNoLock(
                    original,
                    "Rollback",
                    "External open-generic patch present on target; skipped unpatch and retained PrefixImplementations.");
                return;
            }

            var ownedEntries = snapshot.Entries
                .Where(static entry => string.Equals(entry.Owner, HarmonyId, StringComparison.Ordinal))
                .ToArray();
            if (ownedEntries.Length == 0)
            {
                PrefixImplementations.TryRemove(original, out _);
                return;
            }

            var isExactOwnedPrefix =
                ownedEntries is [{ Kind: HarmonyPatchKind.Prefix } ownedEntry] &&
                ownedEntry.PatchMethod == PrefixFactoryMethod;
            if (!isExactOwnedPrefix)
            {
                MarkTargetUncertainNoLock(
                    original,
                    "Rollback",
                    "Owned Harmony patch entry could not be uniquely verified; skipped unpatch and retained PrefixImplementations.");
                return;
            }

            try
            {
                Harmony.Unpatch(original, HarmonyPatchType.Prefix, HarmonyId);
                PrefixImplementations.TryRemove(original, out _);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                MarkTargetUncertainNoLock(
                    original,
                    "Rollback",
                    $"Owner-scoped Harmony.Unpatch failed ({ex.GetBaseException().Message}); retained PrefixImplementations.");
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
            bool warnIfInvalid,
            out MethodInfo method)
        {
            method = null!;
            var candidate = providerType.GetMethod(methodName, StaticMethodFlags, []);
            if (candidate == null)
            {
                if (warnIfInvalid)
                    WarnInvalid(providerType, methodName,
                        $"expected static {methodName}() returning {dataType.FullName} or one of its base types, but the method was not found.");
                return false;
            }

            if (candidate.ReturnType == typeof(void) || !candidate.ReturnType.IsAssignableFrom(dataType))
            {
                if (warnIfInvalid)
                    WarnInvalid(providerType, methodName,
                        $"expected static {methodName}() returning {dataType.FullName} or one of its base types.");
                return false;
            }

            method = candidate;
            return true;
        }

        private static bool TryResolveModifyMethod(
            Type providerType,
            Type dataType,
            string methodName,
            bool warnIfInvalid,
            out MethodInfo method)
        {
            method = null!;
            var actionType = typeof(Action<>).MakeGenericType(dataType);
            var candidate = providerType.GetMethod(methodName, StaticMethodFlags, [actionType]);
            if (candidate == null)
            {
                if (warnIfInvalid)
                    WarnInvalid(providerType, methodName,
                        $"expected static void {methodName}(Action<{dataType.FullName}>), but the method was not found.");
                return false;
            }

            if (candidate.ReturnType != typeof(void))
            {
                if (warnIfInvalid)
                    WarnInvalid(providerType, methodName,
                        $"expected static void {methodName}(Action<{dataType.FullName}>).");
                return false;
            }

            method = candidate;
            return true;
        }

        private static bool TryResolveSaveMethod(
            Type providerType,
            string methodName,
            bool warnIfInvalid,
            out MethodInfo method)
        {
            method = null!;
            var candidate = providerType.GetMethod(methodName, StaticMethodFlags, []);
            if (candidate == null)
            {
                if (warnIfInvalid)
                    WarnInvalid(providerType, methodName,
                        $"expected static void {methodName}(), but the method was not found.");
                return false;
            }

            if (candidate.ReturnType != typeof(void))
            {
                if (warnIfInvalid)
                    WarnInvalid(providerType, methodName, $"expected static void {methodName}().");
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

        private static void WarnInvalid(Type providerType, string methodName, string detail)
        {
            RitsuLibFramework.Logger.Warn(
                $"[RuntimeModDataInteropSource] Invalid ModData stub method on {providerType.FullName}: {detail}");
        }

        private static string FormatMethod(MethodBase method)
        {
            return $"{method.DeclaringType?.FullName ?? "<unknown>"}.{method.Name}";
        }

        private readonly record struct StubRoute(string ModId, string Key, Type DataType);

        private readonly record struct StubPatchPlan(MethodInfo Original, MethodInfo Prefix);
    }
}

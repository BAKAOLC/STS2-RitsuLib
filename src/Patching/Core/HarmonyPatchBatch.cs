using System.Reflection;
using HarmonyLib;
using STS2RitsuLib.Patching.Diagnostics;
using STS2RitsuLib.Patching.Inlining;

namespace STS2RitsuLib.Patching.Core
{
    internal readonly record struct ExpectedOwnedPatchKey(HarmonyPatchKind Kind, MethodInfo Method);

    internal enum AtomicApplyStatus
    {
        Applied = 0,
        FallbackToHarmonyPatch = 1,
        BlockedIncompleteSnapshot = 2,
        BlockedExternalOpenGeneric = 3,
    }

    internal readonly record struct AtomicApplyResult(
        AtomicApplyStatus Status,
        string? Detail);

    internal enum AtomicRollbackStatus
    {
        Removed = 0,
        NotPresent = 1,
        SkippedIncompleteSnapshot = 2,
        SkippedExternalOpenGeneric = 3,
        SkippedOwnerAmbiguous = 4,
        Unavailable = 5,
    }

    internal readonly record struct AtomicRollbackResult(
        AtomicRollbackStatus Status,
        int RemovedCount,
        string? Detail);

    /// <summary>
    ///     <para xml:lang="en">
    ///         Commits patch additions or selective removals through one native Harmony wrapper rebuild.
    ///     </para>
    ///     <para xml:lang="zh-CN">通过一次 Harmony 原生包装器重建，提交补丁添加或精确移除。</para>
    /// </summary>
    internal static class HarmonyPatchBatch
    {
        private static readonly Lazy<NativeAccess> Access = new(CreateAccess);
        private static readonly FieldInfo? InnerMethodField = AccessTools.Field(typeof(Patch), "innerMethod");

        private static readonly PropertyInfo? InnerMethodTargetProperty =
            InnerMethodField?.FieldType.GetProperty("Method",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        private static readonly MethodInfo[] PatchEntrypoints =
        [
            .. typeof(Harmony).GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(method => method.Name == nameof(Harmony.Patch)),
            AccessTools.DeclaredMethod(typeof(PatchProcessor), nameof(PatchProcessor.Patch), Type.EmptyTypes),
        ];

        private static bool HasInterceptedPatchEntrypoints()
        {
            return PatchEntrypoints.Any(static method => Harmony.GetPatchInfo(method)?.Owners.Count > 0);
        }

        internal static AtomicApplyResult TryApplyAtomic(
            Harmony harmony,
            MethodBase original,
            IReadOnlyList<Methods> patches,
            out bool enteredMutation)
        {
            enteredMutation = false;
            if (HasInterceptedPatchEntrypoints())
                return new(AtomicApplyStatus.FallbackToHarmonyPatch, null);

            if (!original.IsDeclaredMember())
                throw new ArgumentException("The patch target must be a declared implementation.", nameof(original));

            NativeAccess access;
            try
            {
                access = Access.Value;
            }
            catch (Exception ex) when (ex is MissingMethodException or MissingFieldException or TypeLoadException or
                                           InvalidOperationException or ArgumentException)
            {
                return new(AtomicApplyStatus.FallbackToHarmonyPatch, null);
            }

            lock (access.Gate)
            {
                PatchInfo? existingInfo;
                try
                {
                    existingInfo = access.GetPatchInfo(original);
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    return new(
                        AtomicApplyStatus.BlockedIncompleteSnapshot,
                        $"HarmonySharedState.GetPatchInfo failed: {HarmonyPatchDiagnostics.SafeFormatExceptionSummary(ex)}");
                }

                var (checkStatus, checkDetail) = InspectOpenGenericBlockerLocked(existingInfo, harmony.Id);
                if (checkStatus != AtomicApplyStatus.Applied)
                    return new(checkStatus, checkDetail);

                var info = existingInfo ?? new PatchInfo();
                enteredMutation = true;
                access.AddPrefixes(info, harmony.Id, [.. patches.Select(p => p.Prefix).OfType<HarmonyMethod>()]);
                access.AddPostfixes(info, harmony.Id, [.. patches.Select(p => p.Postfix).OfType<HarmonyMethod>()]);
                access.AddTranspilers(info, harmony.Id, [.. patches.Select(p => p.Transpiler).OfType<HarmonyMethod>()]);
                access.AddFinalizers(info, harmony.Id, [.. patches.Select(p => p.Finalizer).OfType<HarmonyMethod>()]);
                var replacement = access.UpdateWrapper(original, info);
                access.UpdatePatchInfo(original, replacement, info);
            }

            return new(AtomicApplyStatus.Applied, null);
        }

        internal static AtomicApplyResult TryExecutePatchLocked(
            MethodBase original,
            string owner,
            Action applyAction,
            out bool enteredMutation,
            bool rejectExternalFactories = false)
        {
            ArgumentNullException.ThrowIfNull(original);
            ArgumentException.ThrowIfNullOrWhiteSpace(owner);
            ArgumentNullException.ThrowIfNull(applyAction);

            enteredMutation = false;
            if (!HasInterceptedPatchEntrypoints())
            {
                NativeAccess? access = null;
                try
                {
                    access = Access.Value;
                }
                catch (Exception ex) when (ex is MissingMethodException or MissingFieldException or TypeLoadException or
                                               InvalidOperationException or ArgumentException)
                {
                    // Fall back to fresh pre-check outside internal lock when Harmony internals are unavailable.
                }

                if (access != null)
                    lock (access.Gate)
                    {
                        PatchInfo? existingInfo;
                        try
                        {
                            existingInfo = access.GetPatchInfo(original);
                        }
                        catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                        {
                            return new(
                                AtomicApplyStatus.BlockedIncompleteSnapshot,
                                $"HarmonySharedState.GetPatchInfo failed: {HarmonyPatchDiagnostics.SafeFormatExceptionSummary(ex)}");
                        }

                        var (checkStatus, checkDetail) =
                            InspectOpenGenericBlockerLocked(existingInfo, owner, rejectExternalFactories);
                        if (checkStatus != AtomicApplyStatus.Applied)
                            return new(checkStatus, checkDetail);

                        enteredMutation = true;
                        applyAction();
                        return new(AtomicApplyStatus.Applied, null);
                    }
            }

            // Fallback when Harmony.Patch / PatchProcessor.Patch is intercepted by a host mod or Harmony internals are
            // unavailable: avoid acquiring PatchProcessor.locker across unknown third-party entrypoints to prevent
            // lock-order inversion. This fallback preserves host interception compatibility with best-effort pre-check
            // isolation (unlike the unintercepted native lock path above, which checks and mutates atomically).
            var preCheck =
                HarmonyPatchDiagnostics.CheckExternalOpenGenericConflict(original, owner, rejectExternalFactories);
            if (preCheck.IsBlocked)
                return new(
                    preCheck.ConflictingPatch != null
                        ? AtomicApplyStatus.BlockedExternalOpenGeneric
                        : AtomicApplyStatus.BlockedIncompleteSnapshot,
                    preCheck.Reason);

            enteredMutation = true;
            applyAction();
            return new(AtomicApplyStatus.Applied, null);
        }

        internal static int Remove(MethodBase original, string owner, HarmonyPatchType patchType,
            IReadOnlySet<MethodInfo> patchMethods, out string? blockedReason)
        {
            blockedReason = null;
            var access = Access.Value;
            lock (access.Gate)
            {
                if (access.GetPatchInfo(original) is not { } info)
                    return 0;

                var removed = 0;
                var nextPrefixes = patchType is HarmonyPatchType.All or HarmonyPatchType.Prefix
                    ? RemoveMatching(info.prefixes)
                    : info.prefixes;
                var nextPostfixes = patchType is HarmonyPatchType.All or HarmonyPatchType.Postfix
                    ? RemoveMatching(info.postfixes)
                    : info.postfixes;
                var nextTranspilers = patchType is HarmonyPatchType.All or HarmonyPatchType.Transpiler
                    ? RemoveMatching(info.transpilers)
                    : info.transpilers;
                var nextFinalizers = patchType is HarmonyPatchType.All or HarmonyPatchType.Finalizer
                    ? RemoveMatching(info.finalizers)
                    : info.finalizers;
                var nextInnerPrefixes = patchType is HarmonyPatchType.All or HarmonyPatchType.InnerPrefix
                    ? RemoveMatching(info.innerprefixes)
                    : info.innerprefixes;
                var nextInnerPostfixes = patchType is HarmonyPatchType.All or HarmonyPatchType.InnerPostfix
                    ? RemoveMatching(info.innerpostfixes)
                    : info.innerpostfixes;
                if (removed == 0)
                    return 0;

                var (checkStatus, checkDetail) = InspectCollectionsForBlockerLocked(
                    nextPrefixes,
                    nextPostfixes,
                    nextTranspilers,
                    nextFinalizers,
                    nextInnerPrefixes,
                    nextInnerPostfixes,
                    null,
                    rejectExternalFactories: true);
                if (checkStatus != AtomicApplyStatus.Applied)
                {
                    blockedReason = checkDetail;
                    return 0;
                }

                info.prefixes = nextPrefixes;
                info.postfixes = nextPostfixes;
                info.transpilers = nextTranspilers;
                info.finalizers = nextFinalizers;
                info.innerprefixes = nextInnerPrefixes;
                info.innerpostfixes = nextInnerPostfixes;

                var replacement = access.UpdateWrapper(original, info);
                access.UpdatePatchInfo(original, replacement, info);
                return removed;

                Patch[] RemoveMatching(Patch[]? patches)
                {
                    if (patches == null || patches.Length == 0)
                        return [];

                    var remaining = patches.Where(patch =>
                        !string.Equals(patch.owner, owner, StringComparison.Ordinal) ||
                        !TryMatchesPatchMethod(patch, patchMethods)).ToArray();
                    removed += patches.Length - remaining.Length;
                    return remaining;
                }

                static bool TryMatchesPatchMethod(Patch patch, IReadOnlySet<MethodInfo> targets)
                {
                    try
                    {
                        return patch.PatchMethod is { } method && targets.Contains(method);
                    }
                    catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                    {
                        return false;
                    }
                }
            }
        }

        internal static AtomicRollbackResult TryRollbackOwnedPatches(
            MethodBase original,
            string owner,
            HarmonyPatchType patchType,
            IReadOnlyDictionary<ExpectedOwnedPatchKey, int> expectedOwnedPatches,
            bool requireExactCounts = false)
        {
            ArgumentNullException.ThrowIfNull(original);
            ArgumentException.ThrowIfNullOrWhiteSpace(owner);
            ArgumentNullException.ThrowIfNull(expectedOwnedPatches);

            NativeAccess access;
            try
            {
                access = Access.Value;
            }
            catch (Exception ex) when (ex is MissingMethodException or MissingFieldException or TypeLoadException or
                                           InvalidOperationException or ArgumentException)
            {
                return new(
                    AtomicRollbackStatus.Unavailable,
                    0,
                    $"Harmony internal lock/mutation API unavailable: {HarmonyPatchDiagnostics.SafeFormatExceptionSummary(ex)}");
            }

            lock (access.Gate)
            {
                PatchInfo? info;
                try
                {
                    info = access.GetPatchInfo(original);
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    return new(
                        AtomicRollbackStatus.SkippedIncompleteSnapshot,
                        0,
                        $"HarmonySharedState.GetPatchInfo failed: {HarmonyPatchDiagnostics.SafeFormatExceptionSummary(ex)}");
                }

                if (info == null)
                    return new(AtomicRollbackStatus.NotPresent, 0, null);

                var observedOwnedCounts = new Dictionary<ExpectedOwnedPatchKey, int>();
                string? firstIncompleteReason = null;
                string? ownerAmbiguousReason = null;
                var collections = new (HarmonyPatchKind Kind, bool AllowedToRemove, Patch[]? Patches)[]
                {
                    (HarmonyPatchKind.Prefix, patchType is HarmonyPatchType.All or HarmonyPatchType.Prefix,
                        info.prefixes),
                    (HarmonyPatchKind.Postfix, patchType is HarmonyPatchType.All or HarmonyPatchType.Postfix,
                        info.postfixes),
                    (HarmonyPatchKind.Transpiler, patchType is HarmonyPatchType.All or HarmonyPatchType.Transpiler,
                        info.transpilers),
                    (HarmonyPatchKind.Finalizer, patchType is HarmonyPatchType.All or HarmonyPatchType.Finalizer,
                        info.finalizers),
                    (HarmonyPatchKind.InnerPrefix, false, info.innerprefixes),
                    (HarmonyPatchKind.InnerPostfix, false, info.innerpostfixes),
                };

                foreach (var (kind, allowedToRemove, patches) in collections)
                {
                    if (patches == null || patches.Length == 0)
                        continue;

                    foreach (var patch in patches)
                    {
                        MethodInfo? patchMethod;
                        try
                        {
                            patchMethod = patch.PatchMethod;
                        }
                        catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                        {
                            firstIncompleteReason ??=
                                $"Failed to read {kind} PatchMethod: {HarmonyPatchDiagnostics.SafeFormatExceptionSummary(ex)}";
                            continue;
                        }

                        if (!string.Equals(patch.owner, owner, StringComparison.Ordinal))
                        {
                            if (IsIncompleteInnerPatch(kind, patch))
                            {
                                firstIncompleteReason ??=
                                    $"External {kind} patch (owner={patch.owner ?? "<unknown>"}) has incomplete innerMethod metadata.";
                                continue;
                            }

                            if (patchMethod == null)
                            {
                                firstIncompleteReason ??=
                                    $"External {kind} patch (owner={patch.owner ?? "<unknown>"}) has null PatchMethod.";
                                continue;
                            }

                            bool isOpenGeneric;
                            try
                            {
                                isOpenGeneric = patchMethod.ContainsGenericParameters ||
                                                patchMethod.DeclaringType?.ContainsGenericParameters == true;
                            }
                            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                            {
                                firstIncompleteReason ??=
                                    $"Failed to inspect external {kind} patch metadata: {HarmonyPatchDiagnostics.SafeFormatExceptionSummary(ex)}";
                                continue;
                            }

                            if (isOpenGeneric)
                                return new(
                                    AtomicRollbackStatus.SkippedExternalOpenGeneric,
                                    0,
                                    FormatOpenGenericBlockerReason(kind, patchMethod, patch.owner, owner));

                            if (HarmonyPatchDiagnostics.LooksLikeFactoryPatchMethod(patchMethod))
                                firstIncompleteReason ??=
                                    $"External {kind} factory patch '{patchMethod.DeclaringType?.FullName}.{patchMethod.Name}' (owner={patch.owner ?? "<unknown>"}) present on target; skipped rollback wrapper rebuild to avoid re-invoking third-party factory.";

                            continue;
                        }

                        if (!allowedToRemove || patchMethod == null)
                        {
                            ownerAmbiguousReason ??=
                                $"Detected unexpected {kind} patch entry sharing owner '{owner}' on target.";
                            continue;
                        }

                        var key = new ExpectedOwnedPatchKey(kind, patchMethod);
                        if (!expectedOwnedPatches.TryGetValue(key, out var maxAllowed))
                        {
                            ownerAmbiguousReason ??=
                                $"Detected unexpected {kind} patch entry '{patchMethod.DeclaringType?.FullName}.{patchMethod.Name}' sharing owner '{owner}' on target.";
                            continue;
                        }

                        var nextCount = observedOwnedCounts.GetValueOrDefault(key) + 1;
                        if (nextCount > maxAllowed)
                        {
                            ownerAmbiguousReason ??=
                                $"Detected {nextCount} {kind} patch entries for '{patchMethod.DeclaringType?.FullName}.{patchMethod.Name}' sharing owner '{owner}' (expected at most {maxAllowed}).";
                            continue;
                        }

                        observedOwnedCounts[key] = nextCount;
                    }
                }

                if (firstIncompleteReason != null)
                    return new(AtomicRollbackStatus.SkippedIncompleteSnapshot, 0, firstIncompleteReason);

                if (ownerAmbiguousReason != null)
                    return new(AtomicRollbackStatus.SkippedOwnerAmbiguous, 0, ownerAmbiguousReason);

                if (observedOwnedCounts.Count == 0)
                    return new(AtomicRollbackStatus.NotPresent, 0, null);

                if (requireExactCounts)
                    foreach (var (expectedKey, expectedCount) in expectedOwnedPatches)
                        if (observedOwnedCounts.GetValueOrDefault(expectedKey) != expectedCount)
                            return new(
                                AtomicRollbackStatus.SkippedOwnerAmbiguous,
                                0,
                                $"Expected {expectedCount} {expectedKey.Kind} patch entry for '{expectedKey.Method.DeclaringType?.FullName}.{expectedKey.Method.Name}' (owner='{owner}'), observed {observedOwnedCounts.GetValueOrDefault(expectedKey)}.");

                var removed = 0;
                if (patchType is HarmonyPatchType.All or HarmonyPatchType.Prefix && info.prefixes != null)
                    info.prefixes = RemoveMatching(HarmonyPatchKind.Prefix, info.prefixes);
                if (patchType is HarmonyPatchType.All or HarmonyPatchType.Postfix && info.postfixes != null)
                    info.postfixes = RemoveMatching(HarmonyPatchKind.Postfix, info.postfixes);
                if (patchType is HarmonyPatchType.All or HarmonyPatchType.Transpiler && info.transpilers != null)
                    info.transpilers = RemoveMatching(HarmonyPatchKind.Transpiler, info.transpilers);
                if (patchType is HarmonyPatchType.All or HarmonyPatchType.Finalizer && info.finalizers != null)
                    info.finalizers = RemoveMatching(HarmonyPatchKind.Finalizer, info.finalizers);

                if (removed == 0)
                    return new(AtomicRollbackStatus.NotPresent, 0, null);

                var replacement = access.UpdateWrapper(original, info);
                access.UpdatePatchInfo(original, replacement, info);
                return new(AtomicRollbackStatus.Removed, removed, null);

                Patch[] RemoveMatching(HarmonyPatchKind kind, Patch[] patches)
                {
                    var remaining = patches.Where(patch =>
                        !string.Equals(patch.owner, owner, StringComparison.Ordinal) ||
                        !expectedOwnedPatches.ContainsKey(new(kind, patch.PatchMethod))).ToArray();
                    removed += patches.Length - remaining.Length;
                    return remaining;
                }
            }
        }

        internal static (AtomicApplyStatus Status, string? Detail) InspectTargetForRebuildSafety(
            MethodBase original,
            string? owner,
            bool rejectExternalFactories)
        {
            ArgumentNullException.ThrowIfNull(original);

            NativeAccess? access = null;
            try
            {
                access = Access.Value;
            }
            catch (Exception ex) when (ex is MissingMethodException or MissingFieldException or TypeLoadException or
                                           InvalidOperationException or ArgumentException)
            {
                // Fall back to public snapshot inspection when native access is unavailable.
            }

            if (access != null)
                lock (access.Gate)
                {
                    PatchInfo? info;
                    try
                    {
                        info = access.GetPatchInfo(original);
                    }
                    catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                    {
                        return (
                            AtomicApplyStatus.BlockedIncompleteSnapshot,
                            $"HarmonySharedState.GetPatchInfo failed: {HarmonyPatchDiagnostics.SafeFormatExceptionSummary(ex)}");
                    }

                    return InspectOpenGenericBlockerLocked(info, owner, rejectExternalFactories);
                }

            var preCheck = HarmonyPatchDiagnostics.CheckExternalOpenGenericConflict(
                original,
                owner ?? string.Empty,
                rejectExternalFactories);
            if (!preCheck.IsBlocked)
                return (AtomicApplyStatus.Applied, null);

            return (
                preCheck.ConflictingPatch != null
                    ? AtomicApplyStatus.BlockedExternalOpenGeneric
                    : AtomicApplyStatus.BlockedIncompleteSnapshot,
                preCheck.Reason);
        }

        private static (AtomicApplyStatus Status, string? Detail) InspectOpenGenericBlockerLocked(
            PatchInfo? info,
            string? owner,
            bool rejectExternalFactories = false)
        {
            if (info == null)
                return (AtomicApplyStatus.Applied, null);

            return InspectCollectionsForBlockerLocked(
                info.prefixes,
                info.postfixes,
                info.transpilers,
                info.finalizers,
                info.innerprefixes,
                info.innerpostfixes,
                owner,
                rejectExternalFactories);
        }

        private static (AtomicApplyStatus Status, string? Detail) InspectCollectionsForBlockerLocked(
            Patch[]? prefixes,
            Patch[]? postfixes,
            Patch[]? transpilers,
            Patch[]? finalizers,
            Patch[]? innerPrefixes,
            Patch[]? innerPostfixes,
            string? skipOwner,
            bool rejectExternalFactories = false)
        {
            string? firstIncompleteReason = null;
            var collections = new (HarmonyPatchKind Kind, Patch[]? Patches)[]
            {
                (HarmonyPatchKind.Prefix, prefixes),
                (HarmonyPatchKind.Postfix, postfixes),
                (HarmonyPatchKind.Transpiler, transpilers),
                (HarmonyPatchKind.Finalizer, finalizers),
                (HarmonyPatchKind.InnerPrefix, innerPrefixes),
                (HarmonyPatchKind.InnerPostfix, innerPostfixes),
            };

            foreach (var (kind, patches) in collections)
            {
                if (patches == null || patches.Length == 0)
                    continue;

                foreach (var patch in patches)
                {
                    if (IsIncompleteInnerPatch(kind, patch))
                    {
                        firstIncompleteReason ??=
                            $"Patch {kind} (owner={patch.owner ?? "<unknown>"}) has incomplete innerMethod metadata.";
                        continue;
                    }

                    MethodInfo? patchMethod;
                    try
                    {
                        patchMethod = patch.PatchMethod;
                    }
                    catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                    {
                        firstIncompleteReason ??=
                            $"Failed to read {kind} PatchMethod: {HarmonyPatchDiagnostics.SafeFormatExceptionSummary(ex)}";
                        continue;
                    }

                    if (patchMethod == null)
                    {
                        firstIncompleteReason ??=
                            $"Patch {kind} (owner={patch.owner ?? "<unknown>"}) has null PatchMethod.";
                        continue;
                    }

                    bool isOpenGeneric;
                    try
                    {
                        isOpenGeneric = patchMethod.ContainsGenericParameters ||
                                        patchMethod.DeclaringType?.ContainsGenericParameters == true;
                    }
                    catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                    {
                        firstIncompleteReason ??=
                            $"Failed to inspect {kind} patch metadata: {HarmonyPatchDiagnostics.SafeFormatExceptionSummary(ex)}";
                        continue;
                    }

                    if (isOpenGeneric)
                        return (AtomicApplyStatus.BlockedExternalOpenGeneric,
                            FormatOpenGenericBlockerReason(kind, patchMethod, patch.owner, skipOwner));

                    if (rejectExternalFactories &&
                        HarmonyPatchDiagnostics.LooksLikeFactoryPatchMethod(patchMethod))
                        firstIncompleteReason ??=
                            $"Factory {kind} patch '{patchMethod.DeclaringType?.FullName}.{patchMethod.Name}' (owner={patch.owner ?? "<unknown>"}) present on target; skipped wrapper rebuild to avoid re-invoking factory method.";
                }
            }

            return firstIncompleteReason != null
                ? (AtomicApplyStatus.BlockedIncompleteSnapshot, firstIncompleteReason)
                : (AtomicApplyStatus.Applied, null);
        }

        internal static bool IsIncompleteInnerPatch(HarmonyPatchKind kind, Patch patch)
        {
            if (kind is not (HarmonyPatchKind.InnerPrefix or HarmonyPatchKind.InnerPostfix))
                return false;

            if (InnerMethodField == null || InnerMethodTargetProperty == null)
                return true;

            try
            {
                var inner = InnerMethodField.GetValue(patch);
                return inner == null || InnerMethodTargetProperty.GetValue(inner) == null;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return true;
            }
        }

        private static string FormatOpenGenericBlockerReason(
            HarmonyPatchKind kind,
            MethodInfo patchMethod,
            string? entryOwner,
            string? ownedHarmonyId)
        {
            var isInternalPeer = !string.IsNullOrWhiteSpace(ownedHarmonyId) &&
                                 HarmonyInliningProtectionService.IsRegisteredInternalOwner(ownedHarmonyId) &&
                                 HarmonyInliningProtectionService.IsRegisteredInternalOwner(entryOwner);
            var scopeLabel = isInternalPeer ? "Open-generic" : "External open-generic";
            var ownerLabel = isInternalPeer
                ? $"internal owner={entryOwner ?? "<unknown>"}"
                : $"owner={entryOwner ?? "<unknown>"}";
            return
                $"{scopeLabel} {kind} metadata '{patchMethod.DeclaringType?.FullName}.{patchMethod.Name}' ({ownerLabel}) present on target (often caused by Harmony serialization dropping generic type arguments).";
        }

        internal static bool TryRebuildWrapper(
            MethodBase original,
            Func<PatchInfo, bool> eligibilityCheck,
            out bool enteredMutation,
            out bool noActivePatches,
            out string? blockedDetail)
        {
            ArgumentNullException.ThrowIfNull(original);
            ArgumentNullException.ThrowIfNull(eligibilityCheck);
            enteredMutation = false;
            noActivePatches = false;
            blockedDetail = null;

            if (original.GetMethodBody() == null)
            {
                blockedDetail = "Caller has no managed IL method body.";
                return false;
            }

            NativeAccess access;
            try
            {
                access = Access.Value;
            }
            catch (Exception ex) when (ex is MissingMethodException or MissingFieldException or TypeLoadException or
                                           InvalidOperationException or ArgumentException)
            {
                blockedDetail =
                    $"Harmony internal rebuild API unavailable: {HarmonyPatchDiagnostics.SafeFormatExceptionSummary(ex)}";
                return false;
            }

            lock (access.Gate)
            {
                if (access.GetPatchInfo(original) is not { } info)
                {
                    noActivePatches = true;
                    blockedDetail = "Caller no longer has active Harmony patches.";
                    return false;
                }

                var hasAnyPatches =
                    (info.prefixes?.Length ?? 0) > 0 ||
                    (info.postfixes?.Length ?? 0) > 0 ||
                    (info.transpilers?.Length ?? 0) > 0 ||
                    (info.finalizers?.Length ?? 0) > 0 ||
                    (info.innerprefixes?.Length ?? 0) > 0 ||
                    (info.innerpostfixes?.Length ?? 0) > 0;
                if (!hasAnyPatches)
                {
                    noActivePatches = true;
                    blockedDetail = "Caller has no active patches.";
                    return false;
                }

                var (checkStatus, checkDetail) = InspectOpenGenericBlockerLocked(info, null,
                    rejectExternalFactories: true);
                if (checkStatus != AtomicApplyStatus.Applied)
                {
                    blockedDetail = checkDetail;
                    return false;
                }

                if (!eligibilityCheck(info))
                    return false;

                enteredMutation = true;
                var replacement = access.UpdateWrapper(original, info);
                access.UpdatePatchInfo(original, replacement, info);
                return true;
            }
        }

        private static NativeAccess CreateAccess()
        {
            var assembly = typeof(Harmony).Assembly;
            var state = assembly.GetType("HarmonyLib.HarmonySharedState", true)!;
            var functions = assembly.GetType("HarmonyLib.PatchFunctions", true)!;
            var gate = AccessTools.Field(typeof(PatchProcessor), "locker")?.GetValue(null)
                       ?? throw new MissingFieldException(typeof(PatchProcessor).FullName, "locker");
            return new(gate,
                Bind<Func<MethodBase, PatchInfo?>>(state, "GetPatchInfo", [typeof(MethodBase)]),
                Bind<Action<PatchInfo, string, HarmonyMethod[]>>(typeof(PatchInfo), "AddPrefixes",
                    [typeof(string), typeof(HarmonyMethod[])]),
                Bind<Action<PatchInfo, string, HarmonyMethod[]>>(typeof(PatchInfo), "AddPostfixes",
                    [typeof(string), typeof(HarmonyMethod[])]),
                Bind<Action<PatchInfo, string, HarmonyMethod[]>>(typeof(PatchInfo), "AddTranspilers",
                    [typeof(string), typeof(HarmonyMethod[])]),
                Bind<Action<PatchInfo, string, HarmonyMethod[]>>(typeof(PatchInfo), "AddFinalizers",
                    [typeof(string), typeof(HarmonyMethod[])]),
                Bind<Func<MethodBase, PatchInfo, MethodInfo>>(functions, "UpdateWrapper",
                    [typeof(MethodBase), typeof(PatchInfo)]),
                Bind<Action<MethodBase, MethodInfo, PatchInfo>>(state, "UpdatePatchInfo",
                    [typeof(MethodBase), typeof(MethodInfo), typeof(PatchInfo)]));
        }

        private static T Bind<T>(Type type, string name, Type[] parameters) where T : Delegate
        {
            var method = AccessTools.DeclaredMethod(type, name, parameters)
                         ?? throw new MissingMethodException(type.FullName, name);
            return method.CreateDelegate<T>();
        }

        internal sealed record Methods(
            HarmonyMethod? Prefix,
            HarmonyMethod? Postfix,
            HarmonyMethod? Transpiler,
            HarmonyMethod? Finalizer)
        {
            internal bool HasPatchMethods =>
                Prefix != null || Postfix != null || Transpiler != null || Finalizer != null;
        }

        private sealed record NativeAccess(
            object Gate,
            Func<MethodBase, PatchInfo?> GetPatchInfo,
            Action<PatchInfo, string, HarmonyMethod[]> AddPrefixes,
            Action<PatchInfo, string, HarmonyMethod[]> AddPostfixes,
            Action<PatchInfo, string, HarmonyMethod[]> AddTranspilers,
            Action<PatchInfo, string, HarmonyMethod[]> AddFinalizers,
            Func<MethodBase, PatchInfo, MethodInfo> UpdateWrapper,
            Action<MethodBase, MethodInfo, PatchInfo> UpdatePatchInfo);
    }
}

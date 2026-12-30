using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using HarmonyLib;
using STS2RitsuLib.Diagnostics;
using STS2RitsuLib.Patching.Diagnostics;

namespace STS2RitsuLib.Patching.Core
{
    internal enum InliningProtectionOrigin
    {
        Explicit = 0,
        AutomaticPreCompilation = 1,
        MetadataNoInlining = 2,
        ObservedHarmonyPatch = 3,
        NonJitRuntime = 4,
    }

    internal enum InliningBoundaryState
    {
        Unknown = 0,
        NoInliningMetadata = 1,
        DisabledBeforeCompilation = 2,
        DisabledAfterCompilation = 3,
        StructImplementationUnverified = 4,
        GuardedForwarder = 5,
        Unsupported = 6,
        NotRequired = 7,
    }

    internal sealed record InliningProtectionRecord(
        long Sequence,
        InliningProtectionOrigin Origin,
        InliningBoundaryState State,
        string? FailureDetail = null);

    internal static class PatchInliningGuard
    {
        private static readonly Lock Gate = new();
        private static readonly ConditionalWeakTable<MethodBase, InliningProtectionRecord> PreparedTargets = new();
        private static readonly Lazy<InliningDisablerProbe> Probe = new(TryProbeInliningDisabler);
        private static long _sequence;
        private static int _reportedGlobalDegradation;
        private static int _shimSucceededOnce;
        private static int _shimFailedOnce;
        private static string? _lastInvocationError;

        internal static bool IsProtectionRequired => RuntimeFeature.IsDynamicCodeCompiled;

        internal static bool IsDisablerBound => Probe.Value.Disabler != null;

        internal static bool IsRuntimeFeatureSupported => Probe.Value.RuntimeFeatureSupported;

        internal static bool IsShimRejected =>
            IsProtectionRequired &&
            Probe.Value is { Disabler: not null, RuntimeFeatureSupported: false } &&
            Volatile.Read(ref _shimSucceededOnce) == 0 &&
            Volatile.Read(ref _shimFailedOnce) != 0;

        internal static bool IsEffectiveProtectionAvailable =>
            IsProtectionRequired &&
            Probe.Value.Disabler != null &&
            !IsShimRejected;

        internal static bool IsSupported => !IsProtectionRequired || IsEffectiveProtectionAvailable;

        internal static bool IsGloballyUnavailable =>
            IsProtectionRequired && (Probe.Value.Disabler == null || IsShimRejected);

        internal static string? UnavailableReason => Probe.Value.FailureReason;

        internal static long NextSequence()
        {
            return Interlocked.Increment(ref _sequence);
        }

        internal static string FormatRuntimeSummary()
        {
            return
                $"os='{RuntimeInformation.OSDescription}', arch={RuntimeInformation.ProcessArchitecture}, " +
                $"framework='{RuntimeInformation.FrameworkDescription}', " +
                $"isDynamicCodeCompiled={RuntimeFeature.IsDynamicCodeCompiled}, " +
                $"isDynamicCodeSupported={RuntimeFeature.IsDynamicCodeSupported}";
        }

        internal static string GetDiagnosticSummary()
        {
            if (!IsProtectionRequired)
                return $"mode=NotRequired (non-JIT runtime; {FormatRuntimeSummary()})";

            var probe = Probe.Value;
            var mode = probe.Disabler == null
                ? "Unavailable"
                : probe.RuntimeFeatureSupported
                    ? "Active"
                    : Volatile.Read(ref _shimSucceededOnce) != 0
                        ? "ShimVerified"
                        : Volatile.Read(ref _shimFailedOnce) != 0
                            ? "ShimUnavailable"
                            : "ShimAttempt";
            var summary =
                $"mode={mode}, disablerBound={probe.Disabler != null}, featureAdvertised={probe.RuntimeFeatureSupported}, {FormatRuntimeSummary()}";
            var reason = probe.FailureReason ?? Volatile.Read(ref _lastInvocationError);
            return string.IsNullOrWhiteSpace(reason) ? summary : $"{summary}, note={reason}";
        }

        internal static void ReportGlobalDegradationIfNeeded(string context, string? detail = null)
        {
            if (!IsProtectionRequired)
                return;

            if (Interlocked.Exchange(ref _reportedGlobalDegradation, 1) != 0)
                return;

            var probeReason = Probe.Value.FailureReason ??
                              "TryDisableInlining unavailable or rejected by host runtime.";
            var combinedReason = string.IsNullOrWhiteSpace(detail)
                ? probeReason
                : $"{probeReason} ({detail})";
            var message =
                $"[PatchInliningGuard] Runtime-wide DisableInlining is unavailable at '{context}'; continuing initialization in degraded mode. " +
                $"Reason: {combinedReason} | Runtime: {FormatRuntimeSummary()}";
            RitsuLibFramework.Logger.Warn(message);
            RitsuDiagnosticStore.RecordIssue(new(
                RitsuDiagnosticSeverity.Warning,
                RitsuDiagnosticCategory.FrameworkDegradedFeature,
                RitsuDiagnosticConfidence.High,
                false,
                "patch_inlining_guard_unavailable",
                "PatchInliningGuard",
                "JIT inlining protection degraded on this runtime",
                $"Host runtime could not disable JIT inlining ({combinedReason}); RitsuLib continued startup without blocking initialization.",
                TargetSignature: context,
                TechnicalDetails: $"{message}{Environment.NewLine}Summary: {GetDiagnosticSummary()}"));
        }

        internal static void Prepare(MethodBase target)
        {
            ArgumentNullException.ThrowIfNull(target);
            if (TryPrepareCandidateCore(target, InliningProtectionOrigin.Explicit, out _, out var invocationError))
                return;

            var targetSignature = HarmonyPatchDiagnostics.FormatMethodSignature(target);
            var probe = Probe.Value;
            if (IsGloballyUnavailable)
            {
                ReportGlobalDegradationIfNeeded(targetSignature, invocationError);
                return;
            }

            if (!probe.RuntimeFeatureSupported)
            {
                var shimDetail = !string.IsNullOrWhiteSpace(invocationError)
                    ? invocationError
                    : "TryDisableInlining shim returned false for this target.";
                RitsuLibFramework.Logger.Warn(
                    $"[PatchInliningGuard] Shim DisableInlining failed for target {targetSignature}; continuing without inlining protection for this target. Reason: {shimDetail} | Runtime: {FormatRuntimeSummary()}");
                return;
            }

            var detail = !string.IsNullOrWhiteSpace(invocationError)
                ? invocationError
                : probe.FailureReason ?? "TryDisableInlining returned false on a runtime advertising DisableInlining.";
            var errorMessage =
                $"The Harmony runtime cannot preserve the patch boundary for {targetSignature}. " +
                $"Reason: {detail} | Probe: {probe.FailureReason ?? "ok"} | Runtime: {FormatRuntimeSummary()}";
            RitsuLibFramework.Logger.Warn($"[PatchInliningGuard] {errorMessage}");
            throw new PlatformNotSupportedException(errorMessage);
        }

        internal static bool TryPrepareCandidate(
            MethodBase target,
            InliningProtectionOrigin origin,
            out InliningProtectionRecord record)
        {
            return TryPrepareCandidateCore(target, origin, out record, out _);
        }

        private static bool TryPrepareCandidateCore(
            MethodBase target,
            InliningProtectionOrigin origin,
            out InliningProtectionRecord record,
            out string? invocationError)
        {
            ArgumentNullException.ThrowIfNull(target);
            invocationError = null;
            bool reportGlobalDegradation;
            bool disabled;

            lock (Gate)
            {
                if (PreparedTargets.TryGetValue(target, out var existing))
                {
                    record = existing;
                    invocationError = existing.FailureDetail;
                    return existing.State is InliningBoundaryState.NoInliningMetadata
                        or InliningBoundaryState.DisabledBeforeCompilation
                        or InliningBoundaryState.NotRequired;
                }

                if (!IsProtectionRequired)
                {
                    record = new(NextSequence(), InliningProtectionOrigin.NonJitRuntime,
                        InliningBoundaryState.NotRequired);
                    PreparedTargets.AddOrUpdate(target, record);
                    return true;
                }

                if (HasNoInliningMetadata(target))
                {
                    record = new(NextSequence(), InliningProtectionOrigin.MetadataNoInlining,
                        InliningBoundaryState.NoInliningMetadata);
                    PreparedTargets.AddOrUpdate(target, record);
                    return true;
                }

                var (disabler, runtimeFeatureSupported, _) = Probe.Value;
                if (disabler == null)
                {
                    record = new(NextSequence(), origin, InliningBoundaryState.Unsupported);
                    PreparedTargets.AddOrUpdate(target, record);
                    return false;
                }

                if (!runtimeFeatureSupported && IsShimRejected)
                {
                    invocationError = Volatile.Read(ref _lastInvocationError) ??
                                      "TryDisableInlining shim previously failed on this runtime.";
                    record = new(NextSequence(), origin, InliningBoundaryState.Unsupported, invocationError);
                    PreparedTargets.AddOrUpdate(target, record);
                    return false;
                }

                // Always attempt the bound TryDisableInlining delegate even when SupportedFeatures
                // reflection did not advertise DisableInlining (for example, mobile port shims).
                try
                {
                    disabled = disabler(target);
                    if (!disabled)
                        invocationError = "TryDisableInlining returned false.";
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    disabled = false;
                    invocationError =
                        $"TryDisableInlining threw {HarmonyPatchDiagnostics.SafeFormatExceptionSummary(ex)}";
                }

                if (!runtimeFeatureSupported)
                {
                    if (disabled)
                        Volatile.Write(ref _shimSucceededOnce, 1);
                    else
                        Volatile.Write(ref _shimFailedOnce, 1);
                }

                if (!disabled && !string.IsNullOrWhiteSpace(invocationError))
                    Volatile.Write(ref _lastInvocationError, invocationError);

                record = new(
                    NextSequence(),
                    origin,
                    disabled ? InliningBoundaryState.DisabledBeforeCompilation : InliningBoundaryState.Unsupported,
                    disabled ? null : invocationError);
                PreparedTargets.AddOrUpdate(target, record);
                reportGlobalDegradation = !disabled && IsGloballyUnavailable;
            }

            if (reportGlobalDegradation)
                ReportGlobalDegradationIfNeeded(HarmonyPatchDiagnostics.FormatMethodSignature(target), invocationError);

            return disabled;
        }

        internal static bool TryGetProtectionRecord(MethodBase target, out InliningProtectionRecord record)
        {
            ArgumentNullException.ThrowIfNull(target);
            lock (Gate)
            {
                if (PreparedTargets.TryGetValue(target, out var existing))
                {
                    record = existing;
                    return true;
                }

                if (!IsProtectionRequired)
                {
                    record = new(0, InliningProtectionOrigin.NonJitRuntime, InliningBoundaryState.NotRequired);
                    return true;
                }

                if (HasNoInliningMetadata(target))
                {
                    record = new(0, InliningProtectionOrigin.MetadataNoInlining,
                        InliningBoundaryState.NoInliningMetadata);
                    return true;
                }

                record = null!;
                return false;
            }
        }

        private static bool HasNoInliningMetadata(MethodBase target)
        {
            return ((int)target.MethodImplementationFlags & (int)MethodImplAttributes.NoInlining) != 0;
        }

        private static InliningDisablerProbe TryProbeInliningDisabler()
        {
            if (!IsProtectionRequired)
                return new(null, false, null);

            try
            {
                const string platformTypeName = "MonoMod.Core.Platforms.PlatformTriple";
                var harmonyAssembly = typeof(Harmony).Assembly;
                var platformType = harmonyAssembly.GetType(platformTypeName);
                if (platformType == null)
                {
                    var loadContext = AssemblyLoadContext.GetLoadContext(harmonyAssembly) ??
                                      AssemblyLoadContext.Default;
                    var monoModAssembly = loadContext.LoadFromAssemblyName(new("MonoMod.Core"));
                    platformType = monoModAssembly.GetType(platformTypeName, throwOnError: false);
                }

                if (platformType == null)
                    return new(null, false, "MonoMod PlatformTriple type was not found.");

                var platform = platformType.GetProperty("Current", BindingFlags.Public | BindingFlags.Static)?
                    .GetValue(null);
                var method = platformType.GetMethod("TryDisableInlining", [typeof(MethodBase)]);
                if (platform == null || method == null)
                    return new(null, false, "MonoMod PlatformTriple.Current or TryDisableInlining was unavailable.");

                var disabler = method.CreateDelegate<Func<MethodBase, bool>>(platform);
                var runtimeFeatureSupported = CheckRuntimeDisableInliningFeature(platformType, platform, out var note);
                return new(disabler, runtimeFeatureSupported, note);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return new(null, false, $"MonoMod PlatformTriple probe failed: {ex.GetBaseException().Message}");
            }
        }

        private static bool CheckRuntimeDisableInliningFeature(
            Type platformType,
            object platform,
            out string? unavailableReason)
        {
            try
            {
                var supportedFeatures = platformType
                    .GetProperty("SupportedFeatures", BindingFlags.Public | BindingFlags.Instance)
                    ?.GetValue(platform);
                var runtimeFeatureType = platformType.Assembly.GetType("MonoMod.Core.Platforms.RuntimeFeature");
                if (supportedFeatures == null || runtimeFeatureType == null)
                {
                    unavailableReason =
                        "MonoMod PlatformTriple.SupportedFeatures or RuntimeFeature could not be inspected.";
                    return false;
                }

                if (!Enum.TryParse(runtimeFeatureType, "DisableInlining", out var disableInliningFlag))
                {
                    unavailableReason = "MonoMod RuntimeFeature.DisableInlining flag was not found.";
                    return false;
                }

                var hasMethod = supportedFeatures.GetType().GetMethod("Has", [runtimeFeatureType]);
                if (hasMethod?.Invoke(supportedFeatures, [disableInliningFlag]) is true)
                {
                    unavailableReason = null;
                    return true;
                }

                unavailableReason =
                    "MonoMod TryDisableInlining is bound, but this runtime does not advertise RuntimeFeature.DisableInlining (will still attempt direct invocation for shim compatibility).";
                return false;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                unavailableReason =
                    $"Failed to query MonoMod RuntimeFeature.DisableInlining: {ex.GetBaseException().Message}";
                return false;
            }
        }

        private sealed record InliningDisablerProbe(
            Func<MethodBase, bool>? Disabler,
            bool RuntimeFeatureSupported,
            string? FailureReason);
    }
}

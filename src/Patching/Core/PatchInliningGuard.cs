using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using HarmonyLib;

namespace STS2RitsuLib.Patching.Core
{
    internal enum InliningProtectionOrigin
    {
        Explicit = 0,
        AutomaticPreCompilation = 1,
        MetadataNoInlining = 2,
        ObservedHarmonyPatch = 3,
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
    }

    internal sealed record InliningProtectionRecord(
        long Sequence,
        InliningProtectionOrigin Origin,
        InliningBoundaryState State);

    internal static class PatchInliningGuard
    {
        private static readonly Lock Gate = new();
        private static readonly ConditionalWeakTable<MethodBase, InliningProtectionRecord> PreparedTargets = new();
        private static readonly Lazy<InliningDisablerProbe> Probe = new(TryProbeInliningDisabler);
        private static long _sequence;

        internal static bool IsDisablerBound => Probe.Value.Disabler != null;

        internal static bool IsRuntimeFeatureSupported => Probe.Value.RuntimeFeatureSupported;

        internal static bool IsSupported => Probe.Value is { Disabler: not null, RuntimeFeatureSupported: true };

        internal static string? UnavailableReason => Probe.Value.FailureReason;

        internal static long NextSequence()
        {
            return Interlocked.Increment(ref _sequence);
        }

        internal static void Prepare(MethodBase target)
        {
            ArgumentNullException.ThrowIfNull(target);
            if (!TryPrepareCandidate(target, InliningProtectionOrigin.Explicit, out _))
                throw new PlatformNotSupportedException(
                    $"The Harmony runtime cannot preserve the patch boundary for {target.DeclaringType?.FullName}.{target.Name}.");
        }

        internal static bool TryPrepareCandidate(
            MethodBase target,
            InliningProtectionOrigin origin,
            out InliningProtectionRecord record)
        {
            ArgumentNullException.ThrowIfNull(target);

            lock (Gate)
            {
                if (PreparedTargets.TryGetValue(target, out var existing))
                {
                    record = existing;
                    return existing.State is InliningBoundaryState.NoInliningMetadata
                        or InliningBoundaryState.DisabledBeforeCompilation;
                }

                if (HasNoInliningMetadata(target))
                {
                    record = new(NextSequence(), InliningProtectionOrigin.MetadataNoInlining,
                        InliningBoundaryState.NoInliningMetadata);
                    PreparedTargets.AddOrUpdate(target, record);
                    return true;
                }

                var (disabler, runtimeFeatureSupported, _) = Probe.Value;
                if (disabler == null || !runtimeFeatureSupported)
                {
                    record = new(NextSequence(), origin, InliningBoundaryState.Unsupported);
                    PreparedTargets.AddOrUpdate(target, record);
                    return false;
                }

                bool disabled;
                try
                {
                    disabled = disabler(target);
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    disabled = false;
                }

                record = new(
                    NextSequence(),
                    origin,
                    disabled ? InliningBoundaryState.DisabledBeforeCompilation : InliningBoundaryState.Unsupported);
                PreparedTargets.AddOrUpdate(target, record);
                return disabled;
            }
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
                    "MonoMod TryDisableInlining is bound, but this runtime does not advertise RuntimeFeature.DisableInlining.";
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

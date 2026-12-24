using System.Reflection;
using STS2RitsuLib.Patching.Core;

namespace STS2RitsuLib.Patching.Inlining
{
    internal enum InlineDispatchKind
    {
        StaticCall = 0,
        NonVirtualInstanceCall = 1,
        VirtualOrInterfaceCall = 2,
        ConstrainedStructInterfaceCall = 3,
    }

    internal enum InliningEvidence
    {
        ObservedWrapperCall = 0,
        UnprotectedCompilation = 1,
        StructDispatchUnverified = 2,
        PreexistingWrapper = 3,
    }

    internal enum InliningResolution
    {
        Prevented = 0,
        Rebuilt = 1,
        Forwarded = 2,
        AuditOnly = 3,
        Unsupported = 4,
        Uncertain = 5,
        Superseded = 6,
    }

    internal sealed record HarmonyInliningCapabilities(
        bool JitCompiled,
        bool WrapperTrackingAvailable,
        bool FinalIlInspectionAvailable,
        bool DisablerBound,
        bool RuntimeDisableInliningSupported,
        bool EarlyProtectionAvailable,
        bool PatchCommitTrackingAvailable,
        bool StructAnalysisAvailable,
        bool ControlledRebuildAvailable,
        IReadOnlyList<string> DegradationNotes);

    internal sealed record InlineCallSite(
        MethodBase Caller,
        MethodBase Callee,
        MethodBase? InterfaceMethod,
        long WrapperGeneration,
        int InstructionIndex,
        InlineDispatchKind DispatchKind,
        int? CalleeIlSize,
        bool IsInsideLoop,
        InliningBoundaryState BoundaryState,
        long? ProtectionSequence);

    internal sealed record WrapperBuildSnapshot(
        MethodBase Caller,
        long Generation,
        long BuildSequence,
        bool IsPreexisting,
        IReadOnlyList<InlineCallSite> CallSites,
        IReadOnlyList<string> Owners);

    internal sealed record InliningAuditEntry(
        string Key,
        string DiagnosticDedupKey,
        MethodBase? Caller,
        MethodBase? Callee,
        MethodBase? InterfaceMethod,
        string CallerSignature,
        string CalleeSignature,
        string? InterfaceSignature,
        string CalleeShortName,
        InlineDispatchKind DispatchKind,
        long CallerGeneration,
        long CallerBuildSequence,
        long CalleePatchSequence,
        int? CalleeIlSize,
        bool IsInsideLoop,
        InliningEvidence Evidence,
        InliningResolution Resolution,
        InliningBoundaryState BoundaryState,
        string? RepairBlockedReason,
        IReadOnlyList<string> CallerOwners,
        IReadOnlyList<string> CalleeOwners);

    internal sealed record InliningAuditSummary(
        HarmonyInliningCapabilities Capabilities,
        int TrackedWrapperCount,
        int PreexistingWrapperCount,
        long TotalAutoProtectedCount,
        long BudgetSkippedCount,
        int RepairedWrapperCount,
        int UncertainWrapperCount,
        int ActiveRiskCount,
        int ResolvedRiskCount,
        int PendingRepairCount,
        long DroppedAuditEntryCount,
        long DroppedTrackedWrapperCount);
}

using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Nodes;
using STS2RitsuLib.Diagnostics;
using STS2RitsuLib.Networking.MessageExtensions;
using STS2RitsuLib.Patching.Core;
using STS2RitsuLib.Patching.Diagnostics;
using STS2RitsuLib.Performance;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Utils.HarmonyIl;

namespace STS2RitsuLib.Patching.Inlining
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Observes Harmony wrapper compilation and patch commits to automatically guard small game call targets
    ///         against early FullOpts DynamicMethod inlining, detect struct constrained interface dispatch risks,
    ///         perform strictly validated bounded self-healing on affected wrappers (including safe preexisting or
    ///         external wrappers), and visibly report all unresolved risks without silent degradation.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         观察 Harmony 包装器编译与补丁提交生命周期，在编译前自动保护小型原版调用目标以避免早期 FullOpts
    ///         DynamicMethod 内联，检测值类型受限接口分发风险，对通过安全校验的受影响包装器（含先加载或外部
    ///         包装器）执行严格受控的自愈重建，并将所有无法自动消除的风险显式上报给日志、诊断面板与自检系统。
    ///     </para>
    /// </summary>
    internal static class HarmonyInliningProtectionService
    {
        private const int AutoProtectMaxIlBytes = 100;
        private const int AutoProtectAsyncStubMaxIlBytes = 160;
        private const int AutoProtectLoopMaxIlBytes = 200;
        private const int MaxAutoProtectedPerWrapper = 256;
        private const int MaxTrackedWrappers = 4096;
        private const int MaxAuditEntries = 512;
        private const int MaxLoggedObserverFailures = 8;
        private const string QueuedForRebuildReason = "Queued for controlled wrapper rebuild.";

        private static readonly Assembly TargetGameAssembly = typeof(AbstractModel).Assembly;
        private static readonly Assembly HarmonyAssembly = typeof(Harmony).Assembly;
        private static readonly Lock InstallLock = new();
        private static readonly Lock DrainLock = new();
        private static readonly Lock StateGate = new();

        private static readonly ConcurrentDictionary<string, byte> RegisteredInternalOwners =
            new(StringComparer.Ordinal);

        private static readonly Dictionary<MethodBase, WrapperBuildSnapshot> ActiveWrappers = [];
        private static readonly Dictionary<MethodBase, HashSet<MethodBase>> ReverseCallersByCallee = [];
        private static readonly Dictionary<MethodBase, PatchedTargetState> PatchedTargets = [];
        private static readonly Dictionary<string, InliningAuditEntry> AuditEntries = new(StringComparer.Ordinal);
        private static readonly HashSet<MethodBase> PendingRepairs = [];
        private static readonly HashSet<MethodPairKey> AttemptedRepairs = [];
        private static readonly HashSet<MethodBase> UncertainCallers = [];
        private static readonly Dictionary<MethodBase, long> WrapperGenerations = [];
        private static readonly HashSet<string> RetiredDiagnosticDedupKeys = new(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> LoggedActiveRiskSignatures = new(StringComparer.Ordinal);
        private static readonly ConditionalWeakTable<MethodBase, object> IlSizeCache = new();
        private static readonly ConditionalWeakTable<MethodBase, object> AsyncStateMachineCache = new();
        private static readonly object MissingIlSizeMarker = new();
        private static readonly object AsyncStateMachineTrueMarker = new();
        private static readonly object AsyncStateMachineFalseMarker = new();
        private static HashSet<MethodBase>? _baselineObservedCommitTargets;

        private static readonly MethodInfo ObserveFinalInstructionsMethod =
            AccessTools.DeclaredMethod(typeof(HarmonyInliningProtectionService), nameof(ObserveFinalInstructions))
            ?? throw new MissingMethodException(typeof(HarmonyInliningProtectionService).FullName,
                nameof(ObserveFinalInstructions));

        private static readonly MethodInfo? EmitCodesMethod = ResolveEmitCodesMethod();

        private static readonly MethodInfo? PacketSerializeContractMethod =
            AccessTools.DeclaredMethod(typeof(IPacketSerializable), nameof(IPacketSerializable.Serialize),
                [typeof(PacketWriter)]);

        [ThreadStatic] private static Stack<WrapperBuildFrame>? _buildFrames;
        [ThreadStatic] private static WrapperBuildFrame? _lastCompletedFrame;
        [ThreadStatic] private static bool _rebuildingInService;

        private static volatile bool _installed;
        private static volatile bool _installingHooks;
        private static int _deferredDrainScheduled;
        private static long _totalAutoProtectedCount;
        private static long _budgetSkippedCount;
        private static long _droppedAuditEntryCount;
        private static long _droppedTrackedWrapperCount;
        private static int _repairedWrapperCount;
        private static int _reportedBudgetSkipDegradation;
        private static int _reportedAuditDropDegradation;
        private static int _reportedWrapperDropDegradation;
        private static int _reportedObserverFailureCount;

        internal static HarmonyInliningCapabilities Capabilities { get; private set; } = new(
            PatchInliningGuard.IsProtectionRequired, false, false, false, false, false, false, false, false,
            ["Not installed."]);

        internal static void RegisterInternalOwner(string ownerId)
        {
            if (!string.IsNullOrWhiteSpace(ownerId))
                RegisteredInternalOwners.TryAdd(ownerId, 0);
        }

        internal static bool IsRegisteredInternalOwner(string? ownerId)
        {
            return !string.IsNullOrWhiteSpace(ownerId) && RegisteredInternalOwners.ContainsKey(ownerId);
        }

        internal static void Install(Harmony harmony, Action<string> warn)
        {
            ArgumentNullException.ThrowIfNull(harmony);
            ArgumentNullException.ThrowIfNull(warn);
            RegisterInternalOwner(harmony.Id);

            lock (InstallLock)
            {
                if (_installed)
                    return;

                var notes = new List<string>();
                var hookFailureNotes = new List<string>();
                var jitCompiled = PatchInliningGuard.IsProtectionRequired;
                var disablerBound = PatchInliningGuard.IsDisablerBound;
                var runtimeDisableInliningSupported = PatchInliningGuard.IsRuntimeFeatureSupported;

                if (!jitCompiled)
                {
                    _installingHooks = true;
                    try
                    {
                        var sharedStateType = HarmonyAssembly.GetType("HarmonyLib.HarmonySharedState");
                        var updatePatchInfo = sharedStateType == null
                            ? null
                            : AccessTools.DeclaredMethod(sharedStateType, "UpdatePatchInfo",
                                [typeof(MethodBase), typeof(MethodInfo), typeof(PatchInfo)]);
                        if (updatePatchInfo != null)
                            TryInstallHook(
                                harmony,
                                updatePatchInfo,
                                null,
                                nameof(UpdatePatchInfoPostfix),
                                null,
                                null,
                                "HarmonySharedState.UpdatePatchInfo",
                                hookFailureNotes,
                                warn);
                    }
                    finally
                    {
                        _installingHooks = false;
                    }

                    Capabilities = new(
                        false,
                        false,
                        false,
                        disablerBound,
                        runtimeDisableInliningSupported,
                        false,
                        false,
                        false,
                        false,
                        notes);
                    _installed = true;
                    RitsuLibFramework.Logger.Debug(
                        $"[HarmonyInliningProtection] Skipped JIT inlining protection hooks on non-JIT runtime ({PatchInliningGuard.FormatRuntimeSummary()}).");
                    return;
                }

                var effectiveProtection = PatchInliningGuard.IsEffectiveProtectionAvailable;
                if (!effectiveProtection)
                {
                    PatchInliningGuard.ReportGlobalDegradationIfNeeded(
                        $"{nameof(HarmonyInliningProtectionService)}.{nameof(Install)}");
                    notes.Add(
                        $"{PatchInliningGuard.UnavailableReason ?? "MonoMod TryDisableInlining is unavailable; automatic pre-compilation protection disabled."} ({PatchInliningGuard.FormatRuntimeSummary()})");
                }

                var finalIlAvailable = false;
                var commitTrackingAvailable = false;
                var wrapperTrackingAvailable = false;

                _installingHooks = true;
                try
                {
                    var methodCreatorType = HarmonyAssembly.GetType("HarmonyLib.MethodCreator");
                    var createReplacement = methodCreatorType == null
                        ? null
                        : AccessTools.DeclaredMethod(methodCreatorType, "CreateReplacement", Type.EmptyTypes);
                    if (createReplacement != null && EmitCodesMethod != null)
                        finalIlAvailable = TryInstallHook(
                            harmony,
                            createReplacement,
                            null,
                            null,
                            null,
                            nameof(CreateReplacementTranspiler),
                            "MethodCreator.CreateReplacement",
                            hookFailureNotes,
                            warn);
                    else
                        hookFailureNotes.Add(
                            "Harmony MethodCreator.CreateReplacement or expected MethodCreatorTools.EmitCodes signature not found.");

                    var sharedStateType = HarmonyAssembly.GetType("HarmonyLib.HarmonySharedState");
                    var updatePatchInfo = sharedStateType == null
                        ? null
                        : AccessTools.DeclaredMethod(sharedStateType, "UpdatePatchInfo",
                            [typeof(MethodBase), typeof(MethodInfo), typeof(PatchInfo)]);
                    if (updatePatchInfo != null)
                        commitTrackingAvailable = TryInstallHook(
                            harmony,
                            updatePatchInfo,
                            null,
                            nameof(UpdatePatchInfoPostfix),
                            null,
                            null,
                            "HarmonySharedState.UpdatePatchInfo",
                            hookFailureNotes,
                            warn);
                    else
                        hookFailureNotes.Add("HarmonySharedState.UpdatePatchInfo not found.");

                    var patchFunctionsType = HarmonyAssembly.GetType("HarmonyLib.PatchFunctions");
                    var updateWrapper = patchFunctionsType == null
                        ? null
                        : AccessTools.DeclaredMethod(patchFunctionsType, "UpdateWrapper",
                            [typeof(MethodBase), typeof(PatchInfo)]);
                    if (updateWrapper != null)
                        wrapperTrackingAvailable = TryInstallHook(
                            harmony,
                            updateWrapper,
                            nameof(UpdateWrapperPrefix),
                            nameof(UpdateWrapperPostfix),
                            nameof(UpdateWrapperFinalizer),
                            null,
                            "PatchFunctions.UpdateWrapper",
                            hookFailureNotes,
                            warn);
                    else
                        hookFailureNotes.Add("PatchFunctions.UpdateWrapper not found.");
                }
                finally
                {
                    _installingHooks = false;
                }

                notes.AddRange(hookFailureNotes);
                effectiveProtection = PatchInliningGuard.IsEffectiveProtectionAvailable;
                var structAnalysisAvailable = finalIlAvailable && wrapperTrackingAvailable && commitTrackingAvailable;
                var controlledRebuildAvailable = wrapperTrackingAvailable && commitTrackingAvailable &&
                                                 effectiveProtection;

                Capabilities = new(
                    true,
                    wrapperTrackingAvailable,
                    finalIlAvailable,
                    disablerBound,
                    runtimeDisableInliningSupported,
                    effectiveProtection && finalIlAvailable && wrapperTrackingAvailable,
                    commitTrackingAvailable,
                    structAnalysisAvailable,
                    controlledRebuildAvailable,
                    notes);
                _installed = true;

                if (hookFailureNotes.Count > 0)
                    warn("[HarmonyInliningProtection] Installed with partial capabilities: " +
                         string.Join(" | ", hookFailureNotes));
            }

            if (Capabilities is { JitCompiled: true } &&
                (!Capabilities.WrapperTrackingAvailable ||
                 !Capabilities.FinalIlInspectionAvailable ||
                 !Capabilities.PatchCommitTrackingAvailable))
            {
                var hookSummary = string.Join(" | ", Capabilities.DegradationNotes);
                RitsuDiagnosticStore.RecordIssue(new(
                    RitsuDiagnosticSeverity.Warning,
                    RitsuDiagnosticCategory.FrameworkDegradedFeature,
                    RitsuDiagnosticConfidence.High,
                    false,
                    "harmony_inlining_protection_partial_hooks",
                    "HarmonyInliningProtection",
                    "Harmony inlining protection running with partial hooks",
                    "One or more Harmony lifecycle observer hooks could not be installed; automatic JIT inlining protection or self-healing is degraded.",
                    TechnicalDetails:
                    $"{hookSummary}{Environment.NewLine}{string.Join(Environment.NewLine, BuildSummaryLines())}"));
            }

            SeedPreexistingPatchedMethodsBaseline();
        }

        internal static InliningAuditSummary GetSummary()
        {
            var capabilities = GetEffectiveCapabilities();
            lock (StateGate)
            {
                var preexisting = ActiveWrappers.Values.Count(static wrapper => wrapper.IsPreexisting);

                var activeRisks = 0;
                var resolvedRisks = 0;
                foreach (var entry in AuditEntries.Values)
                    if (IsActiveRisk(entry))
                        activeRisks++;
                    else
                        resolvedRisks++;

                return new(
                    capabilities,
                    ActiveWrappers.Count,
                    preexisting,
                    Interlocked.Read(ref _totalAutoProtectedCount),
                    Interlocked.Read(ref _budgetSkippedCount),
                    Volatile.Read(ref _repairedWrapperCount),
                    UncertainCallers.Count,
                    activeRisks,
                    resolvedRisks,
                    PendingRepairs.Count,
                    Interlocked.Read(ref _droppedAuditEntryCount),
                    Interlocked.Read(ref _droppedTrackedWrapperCount));
            }
        }

        internal static IReadOnlyList<InliningAuditEntry> GetAuditEntriesSnapshot()
        {
            lock (StateGate)
            {
                return
                [
                    .. AuditEntries.Values
                        .OrderByDescending(static e => IsActiveRisk(e))
                        .ThenByDescending(static e =>
                            e.DispatchKind == InlineDispatchKind.ConstrainedStructInterfaceCall)
                        .ThenByDescending(static e => e.IsInsideLoop)
                        .ThenBy(static e => e.Key, StringComparer.Ordinal),
                ];
            }
        }

        internal static void DrainPendingRepairs(string stage)
        {
            if (!_installed)
                return;

            bool needsFollowUp;
            lock (DrainLock)
            {
                if (Capabilities.ControlledRebuildAvailable)
                    for (var pass = 0; pass < 4; pass++)
                    {
                        MethodBase[] queued;
                        lock (StateGate)
                        {
                            if (PendingRepairs.Count == 0)
                                break;

                            queued = [.. PendingRepairs];
                            PendingRepairs.Clear();
                        }

                        foreach (var caller in queued)
                            TryRepairSingleCaller(caller, stage);
                    }

                PublishActiveAuditDiagnosticsLockedByDrain();
                lock (StateGate)
                {
                    needsFollowUp = Capabilities.ControlledRebuildAvailable && PendingRepairs.Count > 0;
                }
            }

            if (needsFollowUp)
                ScheduleDeferredDrain();
        }

        internal static void PublishActiveAuditDiagnostics()
        {
            if (!_installed)
                return;

            lock (DrainLock)
            {
                PublishActiveAuditDiagnosticsLockedByDrain();
            }
        }

        private static void PublishActiveAuditDiagnosticsLockedByDrain()
        {
            InliningAuditEntry[] entries;
            string[] retiredKeys;
            HashSet<MethodBase> pendingRepairCallers;
            lock (StateGate)
            {
                entries =
                [
                    .. AuditEntries.Values
                        .OrderByDescending(static e => IsActiveRisk(e))
                        .ThenByDescending(static e =>
                            e.DispatchKind == InlineDispatchKind.ConstrainedStructInterfaceCall)
                        .ThenByDescending(static e => e.IsInsideLoop)
                        .ThenBy(static e => e.Key, StringComparer.Ordinal),
                ];
                pendingRepairCallers = PendingRepairs.Count == 0 ? [] : [.. PendingRepairs];
                if (RetiredDiagnosticDedupKeys.Count == 0)
                {
                    retiredKeys = [];
                }
                else
                {
                    retiredKeys = [.. RetiredDiagnosticDedupKeys];
                    RetiredDiagnosticDedupKeys.Clear();
                }
            }

            foreach (var retiredKey in retiredKeys)
                RitsuDiagnosticStore.RemoveIssue(retiredKey);

            ReportCapacityDegradationsIfNeeded();

            foreach (var entry in entries)
            {
                if (!IsActiveRisk(entry))
                {
                    LoggedActiveRiskSignatures.Remove(entry.Key);
                    RitsuDiagnosticStore.RemoveIssue(entry.DiagnosticDedupKey);
                    continue;
                }

                if (entry.Caller != null && pendingRepairCallers.Contains(entry.Caller))
                    continue;

                if (!ShouldSurfaceToDiagnosticStore(entry))
                {
                    LoggedActiveRiskSignatures.Remove(entry.Key);
                    RitsuDiagnosticStore.RemoveIssue(entry.DiagnosticDedupKey);
                    continue;
                }

                RitsuDiagnosticStore.UpsertLiveIssue(BuildDiagnosticRequest(entry));
                LogSurfacedActiveRiskOnce(entry);
            }
        }

        internal static string[] BuildSummaryLines()
        {
            var summary = GetSummary();
            var lines = new List<string>
            {
                "Harmony Inlining Protection & Audit:",
                $"- capabilities: jitCompiled={summary.Capabilities.JitCompiled}, wrapperTracking={summary.Capabilities.WrapperTrackingAvailable}, finalIl={summary.Capabilities.FinalIlInspectionAvailable}, disablerBound={summary.Capabilities.DisablerBound}, runtimeDisableInlining={summary.Capabilities.RuntimeDisableInliningSupported}, earlyProtect={summary.Capabilities.EarlyProtectionAvailable}, commitTracking={summary.Capabilities.PatchCommitTrackingAvailable}, structAnalysis={summary.Capabilities.StructAnalysisAvailable}, controlledRebuild={summary.Capabilities.ControlledRebuildAvailable}",
                $"- guard: {PatchInliningGuard.GetDiagnosticSummary()}",
                $"- stats: trackedWrappers={summary.TrackedWrapperCount}, preexisting={summary.PreexistingWrapperCount}, autoProtected={summary.TotalAutoProtectedCount}, budgetSkipped={summary.BudgetSkippedCount}, repaired={summary.RepairedWrapperCount}, uncertain={summary.UncertainWrapperCount}, activeRisks={summary.ActiveRiskCount}, resolvedRisks={summary.ResolvedRiskCount}, pendingRepairs={summary.PendingRepairCount}, droppedAudit={summary.DroppedAuditEntryCount}, droppedWrappers={summary.DroppedTrackedWrapperCount}",
            };
            if (!summary.Capabilities.JitCompiled)
                lines.Add(
                    "- mode: non-JIT runtime detected (RuntimeFeature.IsDynamicCodeCompiled=false); JIT inlining protection and wrapper auditing are not required.");

            foreach (var note in summary.Capabilities.DegradationNotes)
                lines.Add($"- degradation: {note}");

            var activeEntries = GetAuditEntriesSnapshot().Where(IsActiveRisk).Take(16).ToArray();
            if (activeEntries.Length == 0)
            {
                lines.Add("- active risks: none");
            }
            else
            {
                lines.Add($"- active risks (showing {activeEntries.Length} of {summary.ActiveRiskCount}):");
                foreach (var entry in activeEntries)
                    lines.Add(
                        $"  - [{entry.Resolution}] [{entry.DispatchKind}] caller={entry.CallerSignature} -> callee={entry.CalleeSignature} (il={entry.CalleeIlSize?.ToString(CultureInfo.InvariantCulture) ?? "?"}, loop={entry.IsInsideLoop}, boundary={entry.BoundaryState})");
            }

            var rebuiltEntries = GetAuditEntriesSnapshot()
                .Where(static e => e.Resolution == InliningResolution.Rebuilt)
                .Take(16)
                .ToArray();
            if (rebuiltEntries.Length > 0)
            {
                lines.Add(
                    $"- automatically rebuilt entries ({rebuiltEntries.Length} shown; total wrapper rebuilds={summary.RepairedWrapperCount}):");
                foreach (var entry in rebuiltEntries)
                    lines.Add(
                        $"  - [{entry.Resolution}] caller={entry.CallerSignature} -> callee={entry.CalleeSignature} (il={entry.CalleeIlSize?.ToString(CultureInfo.InvariantCulture) ?? "?"}, loop={entry.IsInsideLoop}, owners={FormatOwners(entry.CallerOwners)})");
            }

            return [.. lines];
        }

        internal static string GetDiagnosticSummary()
        {
            var summary = GetSummary();
            return
                $"trackedWrappers={summary.TrackedWrapperCount}, autoProtected={summary.TotalAutoProtectedCount}, " +
                $"budgetSkipped={summary.BudgetSkippedCount}, repaired={summary.RepairedWrapperCount}, " +
                $"resolvedRisks={summary.ResolvedRiskCount}, activeRisks={summary.ActiveRiskCount}, " +
                $"uncertain={summary.UncertainWrapperCount}";
        }

        internal static bool TryWriteAuditLog(string outputPath, out string? errorMessage)
        {
            errorMessage = null;
            try
            {
                var entries = GetAuditEntriesSnapshot();
                var sb = new StringBuilder(4096);
                sb.AppendLine("=== RitsuLib Harmony Inlining Audit Report ===");
                sb.AppendLine(
                    $"Generated (UTC): {DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture)}");
                sb.AppendLine($"RitsuLib Version: {Const.Version}");
                sb.AppendLine(
                    $"Runtime: {RuntimeInformation.FrameworkDescription} ({RuntimeInformation.OSDescription}, {RuntimeInformation.ProcessArchitecture}, isDynamicCodeCompiled={RuntimeFeature.IsDynamicCodeCompiled}, isDynamicCodeSupported={RuntimeFeature.IsDynamicCodeSupported})");
                sb.AppendLine(
                    $"Harmony Assembly: {HarmonyAssembly.FullName} (MVID={HarmonyAssembly.ManifestModule.ModuleVersionId})");
                sb.AppendLine(
                    $"Game Assembly: {TargetGameAssembly.FullName} (MVID={TargetGameAssembly.ManifestModule.ModuleVersionId})");
                sb.AppendLine();
                foreach (var line in BuildSummaryLines())
                    sb.AppendLine(line);
                sb.AppendLine();
                sb.AppendLine($"[Audit Entries: {entries.Count}]");
                if (entries.Count == 0)
                {
                    sb.AppendLine("- none");
                }
                else
                {
                    var index = 1;
                    foreach (var entry in entries)
                    {
                        sb.AppendLine($"[INLINE-{index:000}] {entry.DispatchKind} | {entry.Resolution}");
                        sb.AppendLine($"  Evidence:       {entry.Evidence}");
                        sb.AppendLine($"  BoundaryState:  {entry.BoundaryState}");
                        sb.AppendLine($"  Caller:         {entry.CallerSignature}");
                        sb.AppendLine($"  CallerOwners:   {FormatOwners(entry.CallerOwners)}");
                        sb.AppendLine(
                            $"  CallerGen/Seq:  gen={entry.CallerGeneration}, buildSeq={entry.CallerBuildSequence}");
                        sb.AppendLine($"  Callee:         {entry.CalleeSignature}");
                        if (!string.IsNullOrWhiteSpace(entry.InterfaceSignature))
                            sb.AppendLine($"  Interface:      {entry.InterfaceSignature}");
                        sb.AppendLine($"  CalleeOwners:   {FormatOwners(entry.CalleeOwners)}");
                        sb.AppendLine($"  CalleePatchSeq: {entry.CalleePatchSequence}");
                        sb.AppendLine(
                            $"  CalleeIlSize:   {entry.CalleeIlSize?.ToString(CultureInfo.InvariantCulture) ?? "unknown"}");
                        sb.AppendLine($"  InLoop:         {entry.IsInsideLoop}");
                        if (!string.IsNullOrWhiteSpace(entry.RepairBlockedReason))
                            sb.AppendLine($"  RepairNote:     {entry.RepairBlockedReason}");
                        sb.AppendLine();
                        index++;
                    }
                }

                File.WriteAllText(outputPath, sb.ToString(), new UTF8Encoding(false));
                return true;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                errorMessage = ex.Message;
                return false;
            }
        }

        private static bool TryInstallHook(
            Harmony harmony,
            MethodInfo target,
            string? prefix,
            string? postfix,
            string? finalizer,
            string? transpiler,
            string label,
            List<string> notes,
            Action<string> warn)
        {
            try
            {
                var prefixMethod = ResolveMethod(prefix);
                var postfixMethod = ResolveMethod(postfix);
                var finalizerMethod = ResolveMethod(finalizer);
                var transpilerMethod = ResolveMethod(transpiler);

                var existingInfo = Harmony.GetPatchInfo(target);
                var missingPrefix = prefixMethod != null &&
                                    !HasOwnedMethod(existingInfo?.Prefixes, harmony.Id, prefixMethod);
                var missingPostfix = postfixMethod != null &&
                                     !HasOwnedMethod(existingInfo?.Postfixes, harmony.Id, postfixMethod);
                var missingFinalizer = finalizerMethod != null &&
                                       !HasOwnedMethod(existingInfo?.Finalizers, harmony.Id, finalizerMethod);
                var missingTranspiler = transpilerMethod != null &&
                                        !HasOwnedMethod(existingInfo?.Transpilers, harmony.Id, transpilerMethod);
                if (!missingPrefix && !missingPostfix && !missingFinalizer && !missingTranspiler)
                    return true;

                // Best-effort prepare: observer hooks should still install in audit-only mode when
                // MonoMod cannot disable inlining on the current runtime.
                PatchInliningGuard.TryPrepareCandidate(target, InliningProtectionOrigin.Explicit, out _);
                var outcome = HarmonyPatchBatch.TryExecutePatchLocked(
                    target,
                    harmony.Id,
                    () => harmony.Patch(
                        target,
                        prefix: missingPrefix ? new(prefixMethod!) : null,
                        postfix: missingPostfix ? new(postfixMethod!) : null,
                        transpiler: missingTranspiler ? new(transpilerMethod!) : null,
                        finalizer: missingFinalizer ? new(finalizerMethod!) : null),
                    out _,
                    rejectExternalFactories: true);
                if (outcome.Status != AtomicApplyStatus.Applied)
                {
                    var note = $"Skipped hooking {label} for safety: {outcome.Detail ?? outcome.Status.ToString()}";
                    notes.Add(note);
                    warn($"[HarmonyInliningProtection] {note}");
                    return false;
                }

                var updatedInfo = Harmony.GetPatchInfo(target);
                var allActive =
                    (prefixMethod == null || HasOwnedMethod(updatedInfo?.Prefixes, harmony.Id, prefixMethod)) &&
                    (postfixMethod == null || HasOwnedMethod(updatedInfo?.Postfixes, harmony.Id, postfixMethod)) &&
                    (finalizerMethod == null || HasOwnedMethod(updatedInfo?.Finalizers, harmony.Id, finalizerMethod)) &&
                    (transpilerMethod == null ||
                     HasOwnedMethod(updatedInfo?.Transpilers, harmony.Id, transpilerMethod));
                if (!allActive)
                {
                    var note = $"Expected observer hook(s) on {label} did not remain active after patching.";
                    notes.Add(note);
                    warn($"[HarmonyInliningProtection] {note}");
                }

                return allActive;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                var note = $"Could not hook {label}: {ex.GetBaseException().Message}";
                notes.Add(note);
                warn($"[HarmonyInliningProtection] {note}");
                return false;
            }

            static MethodInfo? ResolveMethod(string? name)
            {
                return name == null
                    ? null
                    : AccessTools.DeclaredMethod(typeof(HarmonyInliningProtectionService), name)
                      ?? throw new MissingMethodException(typeof(HarmonyInliningProtectionService).FullName, name);
            }

            static bool HasOwnedMethod(IReadOnlyCollection<Patch>? patches, string ownerId, MethodInfo expected)
            {
                if (patches == null)
                    return false;

                foreach (var patch in patches)
                {
                    if (!string.Equals(patch.owner, ownerId, StringComparison.Ordinal))
                        continue;
                    try
                    {
                        if (Equals(patch.PatchMethod, expected))
                            return true;
                    }
                    catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                    {
                        _ = ex;
                    }
                }

                return false;
            }
        }

        private static IEnumerable<CodeInstruction> CreateReplacementTranspiler(
            IEnumerable<CodeInstruction> instructions)
        {
            var emitCodes = EmitCodesMethod
                            ?? throw new MissingMethodException("HarmonyLib.MethodCreatorTools", "EmitCodes");
            var rewriter = HarmonyIlRewriter.From(instructions);
            if (rewriter.Code.Count(instruction => instruction.Calls(emitCodes)) != 1)
                throw new InvalidOperationException(
                    "Expected exactly one MethodCreatorTools.EmitCodes call in MethodCreator.CreateReplacement.");

            rewriter.InsertBeforeCall(
                    "Observe final wrapper IL before EmitCodes",
                    emitCodes,
                    [
                        new(OpCodes.Dup),
                        HarmonyIl.Call(ObserveFinalInstructionsMethod),
                    ],
                    moveLabelsAndBlocksToInserted: true)
                .RequireApplied();
            return rewriter.Instructions();
        }

        private static void UpdateWrapperPrefix(MethodBase? original)
        {
            if (_installingHooks || original == null || IsIgnoredTarget(original))
                return;

            var frames = _buildFrames ??= new();
            frames.Push(new(original, PatchInliningGuard.NextSequence()));
        }

        private static void UpdateWrapperPostfix(MethodBase? original)
        {
            if (_installingHooks || original == null || _buildFrames is not { Count: > 0 } frames)
                return;

            var top = frames.Peek();
            if (!ReferenceEquals(top.Original, original))
                return;

            top.DetourSucceeded = true;
            _lastCompletedFrame = top;
        }

        private static void UpdateWrapperFinalizer(MethodBase? original, Exception? __exception)
        {
            if (_installingHooks || original == null || _buildFrames is not { Count: > 0 } frames)
                return;

            var top = frames.Peek();
            if (!ReferenceEquals(top.Original, original))
                return;

            frames.Pop();
            if (__exception == null)
                return;

            if (ReferenceEquals(_lastCompletedFrame, top))
                _lastCompletedFrame = null;
        }

        [HarmonyPriority(Priority.Last)]
        private static void UpdatePatchInfoPostfix(MethodBase? original, PatchInfo? patchInfo)
        {
            ModelHookIndex.ObservePatchInfoUpdated();

            if (!PatchInliningGuard.IsProtectionRequired || _installingHooks || original == null ||
                IsIgnoredTarget(original))
                return;

            try
            {
                var frame = _lastCompletedFrame;
                if (frame is { DetourSucceeded: true } && ReferenceEquals(frame.Original, original))
                    _lastCompletedFrame = null;
                else
                    frame = null;

                var commitSequence = PatchInliningGuard.NextSequence();
                var owners = ExtractOwners(patchInfo);
                var hasAnyPatches = HasAnyPatches(patchInfo);

                // Record MonoMod's DisableInlining boundary for newly patched non-struct/static callees
                // so future wrapper builds and controlled rebuilds observe the exact protection state.
                if (hasAnyPatches &&
                    (original.IsStatic || original.DeclaringType is { IsValueType: false }) &&
                    !PatchInliningGuard.TryGetProtectionRecord(original, out _))
                    PatchInliningGuard.TryPrepareCandidate(original, InliningProtectionOrigin.ObservedHarmonyPatch,
                        out _);

                var shouldScheduleDrain = false;
                lock (StateGate)
                {
                    _baselineObservedCommitTargets?.Add(original);
                    if (!hasAnyPatches)
                    {
                        PatchedTargets.Remove(original);
                        RemoveWrapperFromIndexLocked(original);
                        PendingRepairs.Remove(original);
                        UncertainCallers.Remove(original);
                        WrapperGenerations.Remove(original);
                        RemoveAttemptedRepairsForMethodLocked(original);
                        var retiredCallee = RetireEntriesForUnpatchedCalleeLocked(original);
                        var retiredCaller = RetireEntriesForCallerLocked(original, InliningResolution.Superseded);
                        shouldScheduleDrain = retiredCallee || retiredCaller;
                    }
                    else
                    {
                        PatchedTargets[original] = new(commitSequence, owners, patchInfo);

                        var nextGeneration = WrapperGenerations.TryGetValue(original, out var prevGen)
                            ? prevGen + 1
                            : 1;
                        WrapperGenerations[original] = nextGeneration;

                        var callSites = frame != null
                            ? frame.CallSites.Select(site => site with { WrapperGeneration = nextGeneration }).ToArray()
                            : [];

                        if (ActiveWrappers.Count < MaxTrackedWrappers || ActiveWrappers.ContainsKey(original))
                        {
                            var snapshot = new WrapperBuildSnapshot(
                                original,
                                nextGeneration,
                                frame?.BuildSequence ?? commitSequence,
                                false,
                                callSites,
                                owners);
                            PublishWrapperSnapshotLocked(snapshot);
                        }
                        else
                        {
                            Interlocked.Increment(ref _droppedTrackedWrapperCount);
                            shouldScheduleDrain = true;
                        }

                        // Direction 1: evaluate call sites in the caller that was just compiled.
                        if (ActiveWrappers.TryGetValue(original, out var currentCaller))
                            shouldScheduleDrain |= EvaluateCallerSnapshotLocked(currentCaller);

                        // Direction 2: evaluate existing active callers that invoke this newly patched callee.
                        shouldScheduleDrain |= EvaluatePatchedCalleeLocked(original, commitSequence, owners);
                    }
                }

                if (shouldScheduleDrain && !_rebuildingInService)
                    ScheduleDeferredDrain();
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                ReportObserverFailure("Commit observation", original, ex);
            }
        }

        private static void ObserveFinalInstructions(List<CodeInstruction>? instructions)
        {
            if (_installingHooks || instructions == null || _buildFrames is not { Count: > 0 } frames)
                return;

            var frame = frames.Peek();
            try
            {
                AnalyzeFinalInstructions(frame, instructions);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                ReportObserverFailure("Final IL inspection", frame.Original, ex);
            }
        }

        private static void AnalyzeFinalInstructions(WrapperBuildFrame frame, List<CodeInstruction> instructions)
        {
            var loopRanges = ComputeLoopRanges(instructions);
            var autoProtectedInWrapper = 0;

            for (var i = 0; i < instructions.Count; i++)
            {
                var instruction = instructions[i];

                // 1. Constrained struct interface dispatch: constrained. T; callvirt I::M
                if (instruction.opcode == OpCodes.Constrained &&
                    instruction.operand is Type rawConstrainedType &&
                    i + 1 < instructions.Count &&
                    instructions[i + 1].opcode == OpCodes.Callvirt &&
                    instructions[i + 1].operand is MethodInfo interfaceMethod)
                {
                    var resolvedType = ResolveGenericType(rawConstrainedType, frame.Original);
                    if (resolvedType is { IsValueType: true, ContainsGenericParameters: false } &&
                        interfaceMethod.DeclaringType is { IsInterface: true } interfaceType &&
                        TryResolveInterfaceImplementation(resolvedType, interfaceType, interfaceMethod,
                            out var implementation))
                    {
                        frame.CallSites.Add(new(
                            frame.Original,
                            implementation,
                            interfaceMethod,
                            0,
                            i,
                            InlineDispatchKind.ConstrainedStructInterfaceCall,
                            TryGetIlSize(implementation),
                            IsIndexInLoop(i, loopRanges),
                            PatchInliningGuard.IsProtectionRequired
                                ? InliningBoundaryState.StructImplementationUnverified
                                : InliningBoundaryState.NotRequired,
                            null));
                        i++;
                        continue;
                    }
                }

                if (instruction.opcode != OpCodes.Call && instruction.opcode != OpCodes.Callvirt)
                    continue;

                if (instruction.operand is not MethodInfo callee)
                    continue;

                // 2. Recognized guarded struct serialize forwarder (e.g. RitsuNetMessageBusTailPatches.InvokeSerialize)
                if (instruction.opcode == OpCodes.Call &&
                    RitsuNetMessageBusTailPatches.IsGuardedSerializeForwarder(callee) &&
                    TryResolveGuardedSerializeImplementation(callee, out var guardedImpl, out var guardedInterface))
                {
                    frame.CallSites.Add(new(
                        frame.Original,
                        guardedImpl,
                        guardedInterface,
                        0,
                        i,
                        InlineDispatchKind.ConstrainedStructInterfaceCall,
                        TryGetIlSize(guardedImpl),
                        IsIndexInLoop(i, loopRanges),
                        InliningBoundaryState.GuardedForwarder,
                        PatchInliningGuard.NextSequence()));
                    continue;
                }

                // 3. Direct sts2.dll call targets
                if (callee.DeclaringType?.Assembly != TargetGameAssembly)
                    continue;

                if (callee.ContainsGenericParameters || callee.IsAbstract ||
                    HasImplFlag(callee, MethodImplAttributes.InternalCall) ||
                    HasImplFlag(callee, MethodImplAttributes.Runtime) ||
                    (callee.Attributes & MethodAttributes.PinvokeImpl) != 0)
                    continue;

                var dispatchKind = instruction.opcode == OpCodes.Callvirt && callee.IsVirtual
                    ? InlineDispatchKind.VirtualOrInterfaceCall
                    : callee.IsStatic
                        ? InlineDispatchKind.StaticCall
                        : InlineDispatchKind.NonVirtualInstanceCall;

                var ilSize = TryGetIlSize(callee);
                var inLoop = IsIndexInLoop(i, loopRanges);
                var boundaryState = InliningBoundaryState.Unknown;
                long? protectionSequence = null;

                if (PatchInliningGuard.TryGetProtectionRecord(callee, out var existingRecord))
                {
                    boundaryState = existingRecord.State;
                    protectionSequence = existingRecord.Sequence;
                }
                else if (ShouldAutoProtectCandidate(callee, dispatchKind, ilSize, inLoop))
                {
                    if (autoProtectedInWrapper < MaxAutoProtectedPerWrapper)
                    {
                        PatchInliningGuard.TryPrepareCandidate(
                            callee,
                            InliningProtectionOrigin.AutomaticPreCompilation,
                            out var prepared);
                        boundaryState = prepared.State;
                        protectionSequence = prepared.Sequence;
                        if (prepared.State is InliningBoundaryState.DisabledBeforeCompilation
                            or InliningBoundaryState.NoInliningMetadata)
                        {
                            autoProtectedInWrapper++;
                            Interlocked.Increment(ref _totalAutoProtectedCount);
                        }
                    }
                    else
                    {
                        Interlocked.Increment(ref _budgetSkippedCount);
                        ReportCapacityDegradationOnce(
                            ref _reportedBudgetSkipDegradation,
                            "harmony_inlining_auto_protect_budget_exceeded",
                            "Harmony inlining pre-compilation budget exceeded",
                            $"Wrapper {HarmonyPatchDiagnostics.FormatMethodSignature(frame.Original)} exceeded the per-wrapper pre-compilation inlining protection budget ({MaxAutoProtectedPerWrapper}); remaining callees rely on post-commit audit and rebuild.");
                    }
                }

                frame.CallSites.Add(new(
                    frame.Original,
                    callee,
                    null,
                    0,
                    i,
                    dispatchKind,
                    ilSize,
                    inLoop,
                    boundaryState,
                    protectionSequence));
            }
        }

        private static bool ShouldAutoProtectCandidate(
            MethodInfo callee,
            InlineDispatchKind dispatchKind,
            int? ilSize,
            bool isInsideLoop)
        {
            if (!Capabilities.EarlyProtectionAvailable || !PatchInliningGuard.IsEffectiveProtectionAvailable)
                return false;

            if (dispatchKind is not (InlineDispatchKind.StaticCall or InlineDispatchKind.NonVirtualInstanceCall))
                return false;

            if (callee.ContainsGenericParameters || callee.DeclaringType is not { ContainsGenericParameters: false })
                return false;

            // Struct instance methods are subject to dual-MethodDesc semantics and are handled separately.
            if (!callee.IsStatic && callee.DeclaringType.IsValueType)
                return false;

            return ilSize.HasValue && IsInlineCandidateCallee(callee, ilSize, isInsideLoop);
        }

        private static bool IsInlineCandidateCallee(MethodBase callee, int? ilSize, bool isInsideLoop)
        {
            if (HasImplFlag(callee, MethodImplAttributes.AggressiveInlining))
                return true;

            if (ilSize is null or <= AutoProtectMaxIlBytes)
                return true;

            if (isInsideLoop && ilSize <= AutoProtectLoopMaxIlBytes)
                return true;

            return ilSize <= AutoProtectAsyncStubMaxIlBytes && IsAsyncStateMachineStub(callee);
        }

        private static void SeedPreexistingPatchedMethodsBaseline()
        {
            lock (StateGate)
            {
                _baselineObservedCommitTargets = [];
            }

            var seededTargets = new List<MethodBase>();
            try
            {
                var patchedMethods = Harmony.GetAllPatchedMethods().ToArray();
                var droppedWrapper = false;
                foreach (var original in patchedMethods)
                {
                    if (IsIgnoredTarget(original))
                        continue;

                    var info = Harmony.GetPatchInfo(original);
                    if (info == null || info.Owners.Count == 0)
                        continue;

                    var owners = info.Owners.ToArray();
                    var seq = PatchInliningGuard.NextSequence();
                    var staticSites = ExtractStaticOriginalCallSites(original);

                    if ((original.IsStatic || original.DeclaringType is { IsValueType: false }) &&
                        !PatchInliningGuard.TryGetProtectionRecord(original, out _))
                        PatchInliningGuard.TryPrepareCandidate(original, InliningProtectionOrigin.ObservedHarmonyPatch,
                            out _);

                    lock (StateGate)
                    {
                        if (_baselineObservedCommitTargets?.Contains(original) == true ||
                            PatchedTargets.ContainsKey(original) ||
                            ActiveWrappers.ContainsKey(original))
                            continue;

                        PatchedTargets[original] = new(seq, owners, null);
                        if (ActiveWrappers.Count >= MaxTrackedWrappers)
                        {
                            Interlocked.Increment(ref _droppedTrackedWrapperCount);
                            droppedWrapper = true;
                            continue;
                        }

                        WrapperGenerations[original] = 1;
                        var snapshot = new WrapperBuildSnapshot(original, 1, seq, true, staticSites, owners);
                        PublishWrapperSnapshotLocked(snapshot);
                        seededTargets.Add(original);
                    }
                }

                var shouldScheduleDrain = droppedWrapper;
                lock (StateGate)
                {
                    foreach (var target in seededTargets)
                    {
                        if (ActiveWrappers.TryGetValue(target, out var callerSnapshot))
                            shouldScheduleDrain |= EvaluateCallerSnapshotLocked(callerSnapshot);
                        if (PatchedTargets.TryGetValue(target, out var patched))
                            shouldScheduleDrain |= EvaluatePatchedCalleeLocked(target, patched.PatchSequence,
                                patched.Owners);
                    }
                }

                if (shouldScheduleDrain)
                    ScheduleDeferredDrain();
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                var detail = HarmonyPatchDiagnostics.SafeFormatExceptionSummary(ex);
                RitsuLibFramework.Logger.Warn(
                    $"[HarmonyInliningProtection] Failed to seed preexisting wrappers; earlier-loaded mod patches may not be audited or rebuilt: {detail}");
                RitsuDiagnosticStore.RecordIssue(new(
                    RitsuDiagnosticSeverity.Warning,
                    RitsuDiagnosticCategory.FrameworkDegradedFeature,
                    RitsuDiagnosticConfidence.High,
                    false,
                    "harmony_inlining_preexisting_seed_failed",
                    "HarmonyInliningProtection",
                    "Failed to inspect preexisting Harmony wrappers",
                    $"RitsuLib could not scan preexisting Harmony wrappers during startup ({detail}); mods loaded before RitsuLib may retain stale JIT-inlined calls.",
                    TechnicalDetails: HarmonyPatchDiagnostics.SafeFormatException(ex)));
            }
            finally
            {
                lock (StateGate)
                {
                    _baselineObservedCommitTargets = null;
                }
            }
        }

        private static InlineCallSite[] ExtractStaticOriginalCallSites(MethodBase original)
        {
            // Never call PatchProcessor.GetCurrentInstructions() here — that re-runs third-party transpilers.
            // Inspect only original metadata IL (including loop structure) to seed preexisting baseline edges.
            try
            {
                if (original.GetMethodBody() == null)
                    return [];

                var instructions = HarmonyIlMethodReader.Read(original);
                var loopRanges = ComputeLoopRanges(instructions);
                var sites = new List<InlineCallSite>();
                for (var i = 0; i < instructions.Count; i++)
                {
                    var instr = instructions[i];
                    if (instr.opcode == OpCodes.Constrained &&
                        instr.operand is Type rawType &&
                        i + 1 < instructions.Count &&
                        instructions[i + 1].opcode == OpCodes.Callvirt &&
                        instructions[i + 1].operand is MethodInfo ifaceMethod)
                    {
                        var resolvedType = ResolveGenericType(rawType, original);
                        if (resolvedType is { IsValueType: true, ContainsGenericParameters: false } &&
                            ifaceMethod.DeclaringType is { IsInterface: true } ifaceType &&
                            TryResolveInterfaceImplementation(resolvedType, ifaceType, ifaceMethod, out var impl))
                        {
                            sites.Add(new(
                                original,
                                impl,
                                ifaceMethod,
                                1,
                                i,
                                InlineDispatchKind.ConstrainedStructInterfaceCall,
                                TryGetIlSize(impl),
                                IsIndexInLoop(i, loopRanges),
                                PatchInliningGuard.IsProtectionRequired
                                    ? InliningBoundaryState.StructImplementationUnverified
                                    : InliningBoundaryState.NotRequired,
                                null));
                            i++;
                            continue;
                        }
                    }

                    if ((instr.opcode != OpCodes.Call && instr.opcode != OpCodes.Callvirt) ||
                        instr.operand is not MethodInfo callee ||
                        callee.DeclaringType?.Assembly != TargetGameAssembly)
                        continue;

                    if (callee.ContainsGenericParameters || callee.IsAbstract ||
                        HasImplFlag(callee, MethodImplAttributes.InternalCall) ||
                        HasImplFlag(callee, MethodImplAttributes.Runtime) ||
                        (callee.Attributes & MethodAttributes.PinvokeImpl) != 0)
                        continue;

                    var dispatchKind = instr.opcode == OpCodes.Callvirt && callee.IsVirtual
                        ? InlineDispatchKind.VirtualOrInterfaceCall
                        : callee.IsStatic
                            ? InlineDispatchKind.StaticCall
                            : InlineDispatchKind.NonVirtualInstanceCall;
                    var boundaryState = !PatchInliningGuard.IsProtectionRequired
                        ? InliningBoundaryState.NotRequired
                        : HasImplFlag(callee, MethodImplAttributes.NoInlining)
                            ? InliningBoundaryState.NoInliningMetadata
                            : InliningBoundaryState.Unknown;
                    sites.Add(new(
                        original,
                        callee,
                        null,
                        1,
                        i,
                        dispatchKind,
                        TryGetIlSize(callee),
                        IsIndexInLoop(i, loopRanges),
                        boundaryState,
                        null));
                }

                return [.. sites];
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return [];
            }
        }

        private static void PublishWrapperSnapshotLocked(WrapperBuildSnapshot snapshot)
        {
            RemoveWrapperFromIndexLocked(snapshot.Caller);
            ActiveWrappers[snapshot.Caller] = snapshot;

            foreach (var site in snapshot.CallSites)
            {
                if (!ReverseCallersByCallee.TryGetValue(site.Callee, out var callers))
                {
                    callers = [];
                    ReverseCallersByCallee[site.Callee] = callers;
                }

                callers.Add(snapshot.Caller);
            }
        }

        private static void RemoveWrapperFromIndexLocked(MethodBase caller)
        {
            if (!ActiveWrappers.Remove(caller, out var previous))
                return;

            foreach (var site in previous.CallSites)
                if (ReverseCallersByCallee.TryGetValue(site.Callee, out var callers))
                {
                    callers.Remove(caller);
                    if (callers.Count == 0)
                        ReverseCallersByCallee.Remove(site.Callee);
                }
        }

        private static bool EvaluateCallerSnapshotLocked(WrapperBuildSnapshot callerSnapshot)
        {
            var auditChanged = false;
            var currentCallees = new Dictionary<MethodBase, InlineCallSite>();
            foreach (var site in callerSnapshot.CallSites)
                if (!currentCallees.TryGetValue(site.Callee, out var existing) ||
                    IsRiskierCallSite(site, existing))
                    currentCallees[site.Callee] = site;

            var resolvedResolution = _rebuildingInService
                ? InliningResolution.Rebuilt
                : InliningResolution.Superseded;

            var keysToUpdate = new List<(string Key, InliningAuditEntry Updated)>();
            foreach (var (key, entry) in AuditEntries)
            {
                if (!ReferenceEquals(entry.Caller, callerSnapshot.Caller) ||
                    entry.Callee == null ||
                    !IsActiveRisk(entry))
                    continue;

                InlineCallSite? updatedSite = null;
                var resolved = Capabilities.FinalIlInspectionAvailable
                    ? !currentCallees.TryGetValue(entry.Callee, out updatedSite) ||
                      IsBoundarySafeForSite(updatedSite)
                    : entry.DispatchKind != InlineDispatchKind.ConstrainedStructInterfaceCall &&
                      HasVerifiedCalleeInliningBoundary(entry.Callee);
                if (resolved)
                    keysToUpdate.Add((key, entry with
                    {
                        Caller = null,
                        Callee = null,
                        InterfaceMethod = null,
                        CallerGeneration = callerSnapshot.Generation,
                        BoundaryState = updatedSite?.BoundaryState ?? InliningBoundaryState.Unknown,
                        Resolution = updatedSite?.BoundaryState == InliningBoundaryState.GuardedForwarder
                            ? InliningResolution.Forwarded
                            : resolvedResolution,
                    }));
            }

            foreach (var (key, updated) in keysToUpdate)
            {
                AuditEntries[key] = updated;
                RetiredDiagnosticDedupKeys.Add(updated.DiagnosticDedupKey);
                auditChanged = true;
            }

            // Direction 1 struct check: caller compiled with an unguarded constrained struct call whose
            // concrete implementation already has active Harmony patches (e.g. Issue #135 load order C -> M).
            foreach (var site in currentCallees.Values)
            {
                if (site.DispatchKind != InlineDispatchKind.ConstrainedStructInterfaceCall ||
                    IsBoundarySafeForSite(site))
                    continue;

                if (!PatchedTargets.TryGetValue(site.Callee, out var patchedCallee))
                    continue;

                UpsertAuditEntryLocked(
                    callerSnapshot,
                    site,
                    patchedCallee.PatchSequence,
                    patchedCallee.Owners,
                    InliningEvidence.StructDispatchUnverified,
                    InliningResolution.AuditOnly,
                    "Struct constrained interface dispatch requires a non-optimized call forwarder.");
                auditChanged = true;
            }

            return auditChanged;
        }

        private static bool EvaluatePatchedCalleeLocked(
            MethodBase callee,
            long calleePatchSequence,
            IReadOnlyList<string> calleeOwners)
        {
            if (!ReverseCallersByCallee.TryGetValue(callee, out var callers) || callers.Count == 0)
                return false;

            var auditChanged = false;
            foreach (var caller in callers)
            {
                if (!ActiveWrappers.TryGetValue(caller, out var callerSnapshot))
                    continue;

                InlineCallSite? matchingSite = null;
                foreach (var site in callerSnapshot.CallSites)
                {
                    if (!Equals(site.Callee, callee))
                        continue;

                    if (matchingSite == null || IsRiskierCallSite(site, matchingSite))
                        matchingSite = site;
                }

                if (matchingSite == null || IsBoundarySafeForSite(matchingSite))
                    continue;

                switch (matchingSite.DispatchKind)
                {
                    case InlineDispatchKind.ConstrainedStructInterfaceCall:
                        UpsertAuditEntryLocked(
                            callerSnapshot,
                            matchingSite,
                            calleePatchSequence,
                            calleeOwners,
                            InliningEvidence.StructDispatchUnverified,
                            InliningResolution.AuditOnly,
                            "Struct constrained interface dispatch requires a non-optimized call forwarder.");
                        auditChanged = true;
                        continue;
                    case InlineDispatchKind.VirtualOrInterfaceCall:
                        continue;
                }

                if (!IsInlineCandidateCallee(callee, matchingSite.CalleeIlSize, matchingSite.IsInsideLoop))
                    continue;

                var evidence = callerSnapshot.IsPreexisting
                    ? InliningEvidence.PreexistingWrapper
                    : InliningEvidence.UnprotectedCompilation;

                var pairKey = new MethodPairKey(caller, callee);
                if (TryEvaluateControlledRebuildEligibilityLocked(caller, callee, pairKey, out var blockedReason))
                {
                    PendingRepairs.Add(caller);
                    UpsertAuditEntryLocked(
                        callerSnapshot,
                        matchingSite,
                        calleePatchSequence,
                        calleeOwners,
                        evidence,
                        InliningResolution.AuditOnly,
                        QueuedForRebuildReason);
                    auditChanged = true;
                }
                else
                {
                    var calleeUnsupported =
                        matchingSite.BoundaryState == InliningBoundaryState.Unsupported ||
                        (PatchInliningGuard.TryGetProtectionRecord(callee, out var calleeRecord) &&
                         calleeRecord.State == InliningBoundaryState.Unsupported);
                    var resolution = calleeUnsupported
                        ? InliningResolution.Unsupported
                        : UncertainCallers.Contains(caller)
                            ? InliningResolution.Uncertain
                            : InliningResolution.AuditOnly;
                    UpsertAuditEntryLocked(
                        callerSnapshot,
                        matchingSite,
                        calleePatchSequence,
                        calleeOwners,
                        evidence,
                        resolution,
                        blockedReason);
                    auditChanged = true;
                }
            }

            return auditChanged;
        }

        private static bool TryEvaluateControlledRebuildEligibilityLocked(
            MethodBase caller,
            MethodBase callee,
            MethodPairKey pairKey,
            out string? blockedReason)
        {
            if (!Capabilities.ControlledRebuildAvailable || !PatchInliningGuard.IsEffectiveProtectionAvailable)
            {
                blockedReason = "Controlled wrapper rebuild is unavailable on this Harmony runtime.";
                return false;
            }

            if (!HasVerifiedCalleeInliningBoundary(callee))
            {
                blockedReason =
                    "Callee does not have a verified DisableInlining boundary on this runtime; skipped controlled rebuild.";
                return false;
            }

            if (UncertainCallers.Contains(caller))
            {
                blockedReason = "Caller wrapper is marked uncertain after an earlier rebuild failure.";
                return false;
            }

            if (AttemptedRepairs.Contains(pairKey))
            {
                blockedReason = "Controlled rebuild was already attempted for this caller/callee pair.";
                return false;
            }

            if (caller.GetMethodBody() == null)
            {
                blockedReason = "Caller has no managed IL method body.";
                return false;
            }

            if (!PatchedTargets.TryGetValue(caller, out var callerState))
            {
                blockedReason = "Caller has no tracked active Harmony patches.";
                return false;
            }

            // Preexisting wrappers do not retain an internal PatchInfo snapshot from before RitsuLib loaded.
            // Defer live PatchInfo validation to HarmonyPatchBatch.TryRebuildWrapper under PatchProcessor.locker
            // to preserve strict lock ordering (DrainLock -> PatchProcessor.locker -> StateGate).
            if (callerState.PatchInfo == null)
            {
                blockedReason = null;
                return true;
            }

            return CheckPatchInfoEligibleForControlledRebuild(callerState.PatchInfo, out blockedReason);
        }

        private static bool CheckPatchInfoEligibleForControlledRebuild(PatchInfo info, out string? blockedReason)
        {
            if (info.innerprefixes.Length > 0 || info.innerpostfixes.Length > 0)
            {
                blockedReason = "Caller wrapper contains Harmony inner patches.";
                return false;
            }

            var totalPatches = info.prefixes.Length + info.postfixes.Length +
                               info.transpilers.Length + info.finalizers.Length;
            if (totalPatches == 0)
            {
                blockedReason = "Caller has no active patches.";
                return false;
            }

            if (TryFindDisqualifiedPatch(info.transpilers, "transpiler", out blockedReason) ||
                TryFindDisqualifiedPatch(info.prefixes, "prefix", out blockedReason) ||
                TryFindDisqualifiedPatch(info.postfixes, "postfix", out blockedReason) ||
                TryFindDisqualifiedPatch(info.finalizers, "finalizer", out blockedReason))
                return false;

            blockedReason = null;
            return true;
        }

        private static bool TryFindDisqualifiedPatch(Patch[] patches, string patchKind, out string? reason)
        {
            foreach (var patch in patches)
            {
                var owner = patch.owner ?? "<unknown>";
                MethodInfo? patchMethod;
                try
                {
                    patchMethod = patch.PatchMethod;
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    reason =
                        $"Failed to inspect {patchKind} patch method (owner: '{owner}'): {HarmonyPatchDiagnostics.SafeFormatExceptionSummary(ex)}";
                    return true;
                }

                if (patchMethod == null)
                {
                    reason = $"Caller wrapper contains an unresolved {patchKind} patch method (owner: '{owner}').";
                    return true;
                }

                if (patchMethod.ContainsGenericParameters ||
                    patchMethod.DeclaringType?.ContainsGenericParameters == true)
                {
                    reason =
                        $"Caller wrapper contains an open-generic {patchKind} patch method '{patchMethod.DeclaringType?.FullName}.{patchMethod.Name}' (owner: '{owner}').";
                    return true;
                }

                if (patchMethod is DynamicMethod || patchMethod.DeclaringType == null)
                {
                    reason =
                        $"Caller wrapper contains a dynamic {patchKind} patch method '{patchMethod.Name}' (owner: '{owner}').";
                    return true;
                }

                if (HarmonyPatchDiagnostics.LooksLikeFactoryPatchMethod(patchMethod))
                {
                    reason = $"Caller wrapper contains a {patchKind} factory method (owner: '{owner}').";
                    return true;
                }
            }

            reason = null;
            return false;
        }

        private static void TryRepairSingleCaller(MethodBase caller, string stage)
        {
            List<(string Key, MethodPairKey Pair)> pairKeys;
            IReadOnlyList<string> callerOwners = [];
            string[] calleeNames;
            var hasVerifiedProtectedCallee = false;
            lock (StateGate)
            {
                if (UncertainCallers.Contains(caller))
                    return;

                pairKeys =
                [
                    .. AuditEntries.Values
                        .Where(e => ReferenceEquals(e.Caller, caller) &&
                                    e.Callee != null &&
                                    IsActiveRisk(e) &&
                                    e.DispatchKind != InlineDispatchKind.ConstrainedStructInterfaceCall)
                        .Select(static e => (e.Key, new MethodPairKey(e.Caller!, e.Callee!))),
                ];

                if (pairKeys.Count == 0)
                    return;

                if (ActiveWrappers.TryGetValue(caller, out var wrapperSnapshot))
                    callerOwners = wrapperSnapshot.Owners;
                else if (PatchedTargets.TryGetValue(caller, out var targetState))
                    callerOwners = targetState.Owners;

                calleeNames =
                [
                    .. pairKeys
                        .Select(static item => $"{item.Pair.Callee.DeclaringType?.Name}.{item.Pair.Callee.Name}")
                        .Distinct(StringComparer.Ordinal),
                ];

                foreach (var (_, pair) in pairKeys)
                {
                    AttemptedRepairs.Add(pair);
                    if (HasVerifiedCalleeInliningBoundary(pair.Callee))
                        hasVerifiedProtectedCallee = true;
                }
            }

            if (!PatchInliningGuard.IsEffectiveProtectionAvailable || !hasVerifiedProtectedCallee)
            {
                const string noBoundaryReason =
                    "Callee does not have a verified DisableInlining boundary on this runtime; skipped controlled rebuild.";
                lock (StateGate)
                {
                    foreach (var (key, _) in pairKeys)
                        if (AuditEntries.TryGetValue(key, out var entry) && IsActiveRisk(entry))
                            AuditEntries[key] = entry with
                            {
                                Resolution = InliningResolution.Unsupported,
                                RepairBlockedReason = noBoundaryReason,
                            };
                }

                return;
            }

            var enteredMutation = false;
            var previousRebuilding = _rebuildingInService;
            _rebuildingInService = true;
            try
            {
                string? blockedReason = null;
                var rebuilt = HarmonyPatchBatch.TryRebuildWrapper(
                    caller,
                    info => CheckPatchInfoEligibleForControlledRebuild(info, out blockedReason),
                    out enteredMutation,
                    out var noActivePatches,
                    out var batchBlockedReason);
                blockedReason ??= batchBlockedReason;

                if (rebuilt)
                {
                    Interlocked.Increment(ref _repairedWrapperCount);
                    lock (StateGate)
                    {
                        foreach (var (key, _) in pairKeys)
                            if (AuditEntries.TryGetValue(key, out var entry) &&
                                IsActiveRisk(entry) &&
                                string.Equals(entry.RepairBlockedReason, QueuedForRebuildReason,
                                    StringComparison.Ordinal))
                                AuditEntries[key] = entry with
                                {
                                    RepairBlockedReason =
                                    "Wrapper was rebuilt, but callee inlining boundary could not be verified in rebuilt IL.",
                                };
                    }

                    RitsuLibFramework.Logger.Info(
                        $"[HarmonyInliningProtection] Rebuilt wrapper {HarmonyPatchDiagnostics.FormatMethodSignature(caller)} (owners={FormatOwners(callerOwners)}) at stage '{stage}' to clear late callee inlining risk (callees={string.Join(", ", calleeNames)}).");
                }
                else if (noActivePatches)
                {
                    lock (StateGate)
                    {
                        RetireEntriesForCallerLocked(caller, InliningResolution.Superseded);
                    }
                }
                else
                {
                    var effectiveReason = !string.IsNullOrWhiteSpace(blockedReason)
                        ? blockedReason
                        : "Controlled wrapper rebuild was skipped or unavailable.";
                    var unsupported = !PatchInliningGuard.IsEffectiveProtectionAvailable;
                    lock (StateGate)
                    {
                        foreach (var (key, _) in pairKeys)
                            if (AuditEntries.TryGetValue(key, out var entry) && IsActiveRisk(entry))
                                AuditEntries[key] = entry with
                                {
                                    Resolution = unsupported ? InliningResolution.Unsupported : entry.Resolution,
                                    RepairBlockedReason = effectiveReason,
                                };
                    }
                }
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                var failureSummary = HarmonyPatchDiagnostics.SafeFormatExceptionSummary(ex);
                if (enteredMutation)
                    lock (StateGate)
                    {
                        UncertainCallers.Add(caller);
                        foreach (var (key, _) in pairKeys)
                            if (AuditEntries.TryGetValue(key, out var entry))
                                AuditEntries[key] = entry with
                                {
                                    Resolution = InliningResolution.Uncertain,
                                    RepairBlockedReason =
                                    $"Controlled rebuild failed after entering detour mutation: {failureSummary}",
                                };
                    }
                else
                    lock (StateGate)
                    {
                        foreach (var (key, _) in pairKeys)
                            if (AuditEntries.TryGetValue(key, out var entry) && IsActiveRisk(entry))
                                AuditEntries[key] = entry with
                                {
                                    RepairBlockedReason =
                                    $"Controlled rebuild failed before detour mutation: {failureSummary}",
                                };
                    }

                RitsuLibFramework.Logger.ErrorNoTrace(
                    $"[HarmonyInliningProtection] Failed to rebuild {HarmonyPatchDiagnostics.FormatMethodSignature(caller)} at stage '{stage}': {ex}");
            }
            finally
            {
                _rebuildingInService = previousRebuilding;
            }
        }

        private static bool RetireEntriesForUnpatchedCalleeLocked(MethodBase callee)
        {
            var keys = new List<string>();
            foreach (var (key, entry) in AuditEntries)
                if (Equals(entry.Callee, callee) && IsActiveRisk(entry))
                    keys.Add(key);

            foreach (var key in keys)
            {
                var updated = AuditEntries[key] with
                {
                    Caller = null,
                    Callee = null,
                    InterfaceMethod = null,
                    Resolution = InliningResolution.Superseded,
                };
                AuditEntries[key] = updated;
                RetiredDiagnosticDedupKeys.Add(updated.DiagnosticDedupKey);
            }

            return keys.Count > 0;
        }

        private static bool RetireEntriesForCallerLocked(MethodBase caller, InliningResolution resolution)
        {
            var keys = new List<string>();
            foreach (var (key, entry) in AuditEntries)
                if (Equals(entry.Caller, caller) && IsActiveRisk(entry))
                    keys.Add(key);

            foreach (var key in keys)
            {
                var updated = AuditEntries[key] with
                {
                    Caller = null,
                    Callee = null,
                    InterfaceMethod = null,
                    Resolution = resolution,
                };
                AuditEntries[key] = updated;
                RetiredDiagnosticDedupKeys.Add(updated.DiagnosticDedupKey);
            }

            return keys.Count > 0;
        }

        private static void UpsertAuditEntryLocked(
            WrapperBuildSnapshot callerSnapshot,
            InlineCallSite site,
            long calleePatchSequence,
            IReadOnlyList<string> calleeOwners,
            InliningEvidence evidence,
            InliningResolution resolution,
            string? repairBlockedReason)
        {
            var key = BuildAuditKey(callerSnapshot.Caller, site.Callee);
            if (!AuditEntries.ContainsKey(key) && AuditEntries.Count >= MaxAuditEntries)
                if (!TryEvictResolvedAuditEntryLocked())
                {
                    Interlocked.Increment(ref _droppedAuditEntryCount);
                    return;
                }

            var dedupKey = BuildDiagnosticDedupKey(key);
            RetiredDiagnosticDedupKeys.Remove(dedupKey);
            var callerSig = HarmonyPatchDiagnostics.FormatMethodSignature(callerSnapshot.Caller);
            var calleeSig = HarmonyPatchDiagnostics.FormatMethodSignature(site.Callee);
            var ifaceSig = site.InterfaceMethod != null
                ? HarmonyPatchDiagnostics.FormatMethodSignature(site.InterfaceMethod)
                : null;
            var calleeShortName = $"{site.Callee.DeclaringType?.Name}.{site.Callee.Name}";
            AuditEntries[key] = new(
                key,
                dedupKey,
                callerSnapshot.Caller,
                site.Callee,
                site.InterfaceMethod,
                callerSig,
                calleeSig,
                ifaceSig,
                calleeShortName,
                site.DispatchKind,
                callerSnapshot.Generation,
                callerSnapshot.BuildSequence,
                calleePatchSequence,
                site.CalleeIlSize,
                site.IsInsideLoop,
                evidence,
                resolution,
                site.BoundaryState,
                repairBlockedReason,
                callerSnapshot.Owners,
                calleeOwners);
        }

        private static bool TryEvictResolvedAuditEntryLocked()
        {
            string? victimKey = null;
            InliningAuditEntry? victimEntry = null;
            foreach (var (candidateKey, candidate) in AuditEntries)
            {
                if (IsActiveRisk(candidate))
                    continue;

                if (victimEntry == null ||
                    candidate.CallerBuildSequence < victimEntry.CallerBuildSequence ||
                    (candidate.CallerBuildSequence == victimEntry.CallerBuildSequence &&
                     candidate.CalleePatchSequence < victimEntry.CalleePatchSequence))
                {
                    victimKey = candidateKey;
                    victimEntry = candidate;
                }
            }

            if (victimKey == null || victimEntry == null)
                return false;

            AuditEntries.Remove(victimKey);
            RetiredDiagnosticDedupKeys.Add(victimEntry.DiagnosticDedupKey);
            return true;
        }

        private static void RemoveAttemptedRepairsForMethodLocked(MethodBase method)
        {
            if (AttemptedRepairs.Count == 0)
                return;

            AttemptedRepairs.RemoveWhere(pair => Equals(pair.Caller, method) || Equals(pair.Callee, method));
        }

        private static void ScheduleDeferredDrain()
        {
            if (Interlocked.CompareExchange(ref _deferredDrainScheduled, 1, 0) != 0)
                return;

            try
            {
                if (NGame.Instance != null)
                {
                    Godot.Callable.From(RunDeferredDrain).CallDeferred();
                    return;
                }
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                _ = ex;
            }

            ThreadPool.QueueUserWorkItem(static _ => RunDeferredDrain());
        }

        private static void RunDeferredDrain()
        {
            Interlocked.Exchange(ref _deferredDrainScheduled, 0);
            DrainPendingRepairs("deferred");
        }

        private static RitsuDiagnosticRecordRequest BuildDiagnosticRequest(InliningAuditEntry entry)
        {
            var callerSig = entry.CallerSignature;
            var calleeSig = entry.CalleeSignature;
            var callerShortName = FormatShortMethodName(entry.Caller, callerSig);
            var calleeShortName = entry.CalleeShortName;
            var callerOwners = FormatOwners(entry.CallerOwners);
            var calleeOwners = FormatOwners(entry.CalleeOwners);
            var calleeAllInternal = entry.CalleeOwners.Count > 0 &&
                                    entry.CalleeOwners.All(IsRegisteredInternalOwner);
            var hasExternalCallerOwner = entry.CallerOwners.Any(static owner => !IsRegisteredInternalOwner(owner));
            var blockedByCoexistingExternalCaller =
                calleeAllInternal &&
                hasExternalCallerOwner &&
                (entry.RepairBlockedReason?.Contains("external ", StringComparison.OrdinalIgnoreCase) == true ||
                 entry.RepairBlockedReason?.Contains("outside the RitsuLib assembly",
                     StringComparison.OrdinalIgnoreCase) == true);

            var isStructRisk = entry.DispatchKind == InlineDispatchKind.ConstrainedStructInterfaceCall;
            var severity = entry.Resolution == InliningResolution.Uncertain
                ? RitsuDiagnosticSeverity.Error
                : RitsuDiagnosticSeverity.Warning;
            var isLoopInlineCandidate = entry is
            {
                IsInsideLoop: true,
                CalleeIlSize: null or <= AutoProtectLoopMaxIlBytes,
            };
            var isHighConfidenceInlineCandidate = entry.Callee != null
                ? IsInlineCandidateCallee(entry.Callee, entry.CalleeIlSize, entry.IsInsideLoop)
                : isLoopInlineCandidate || entry.CalleeIlSize is <= AutoProtectMaxIlBytes;
            var confidence = isStructRisk ||
                             entry.Resolution == InliningResolution.Uncertain ||
                             isHighConfidenceInlineCandidate
                ? RitsuDiagnosticConfidence.High
                : RitsuDiagnosticConfidence.Medium;

            HarmonyPatchDiagnostics.ResolveModAttributionForTargets(
                entry.Callee,
                entry.CalleeOwners,
                entry.Caller,
                entry.CallerOwners,
                out var suspectedModId,
                out var suspectedModName,
                out var suspectedAssembly,
                out var resolvedOwner,
                out var attributionSummary);

            var title = isStructRisk
                ? SafeFormatLoc(
                    "ritsulib.diagnostics.inlining.structTitle",
                    "Struct interface patch may be bypassed ({0})",
                    calleeShortName)
                : SafeFormatLoc(
                    "ritsulib.diagnostics.inlining.jitTitle",
                    "Patch may be bypassed by JIT inlining ({0})",
                    calleeShortName);

            var coexistingModDisplay = !string.IsNullOrWhiteSpace(suspectedModName)
                ? suspectedModName
                : !string.IsNullOrWhiteSpace(suspectedModId)
                    ? suspectedModId
                    : resolvedOwner ?? callerOwners;
            var summary = isStructRisk
                ? SafeFormatLoc(
                    "ritsulib.diagnostics.inlining.structSummary",
                    "{0} invokes patched struct method {1} without a guarded forwarder. Share a self-check bundle with the involved mod authors.",
                    callerShortName,
                    calleeShortName)
                : blockedByCoexistingExternalCaller
                    ? SafeFormatLoc(
                        "ritsulib.diagnostics.inlining.jitSummaryShared",
                        "{0} was compiled before RitsuLib disabled inlining on {1}. Automatic wrapper rebuild was skipped because {2} also patches {0}.",
                        callerShortName,
                        calleeShortName,
                        coexistingModDisplay)
                    : SafeFormatLoc(
                        "ritsulib.diagnostics.inlining.jitSummaryExternal",
                        "{0} was compiled before {1} disabled inlining ({2}). Try loading the target mod earlier or share a self-check bundle with the mod authors.",
                        callerShortName,
                        calleeShortName,
                        entry.RepairBlockedReason ?? "not automatically rebuilt");

            var details = new StringBuilder(512)
                .Append(
                    $"Evidence: {entry.Evidence} | Resolution: {entry.Resolution} | Boundary: {entry.BoundaryState}\n")
                .Append(
                    $"Caller: {callerSig} (gen={entry.CallerGeneration}, seq={entry.CallerBuildSequence}, owners={callerOwners})\n")
                .Append(
                    $"Callee: {calleeSig} (seq={entry.CalleePatchSequence}, ilBytes={entry.CalleeIlSize?.ToString(CultureInfo.InvariantCulture) ?? "?"}, inLoop={entry.IsInsideLoop}, owners={calleeOwners})\n");
            if (!string.IsNullOrWhiteSpace(entry.InterfaceSignature))
                details.Append($"Interface: {entry.InterfaceSignature}\n");
            if (!string.IsNullOrWhiteSpace(entry.RepairBlockedReason))
                details.Append($"Repair: {entry.RepairBlockedReason}\n");
            if (!string.IsNullOrWhiteSpace(attributionSummary))
                details.Append($"Attribution: {attributionSummary}\n");

            // When the affected callee patch belongs exclusively to RitsuLib and an external mod merely
            // shares the caller wrapper (blocking automatic rebuild), do not attribute the issue as an
            // external-mod fault; keep full attribution details in TechnicalDetails instead.
            var reportSuspectedModId = calleeAllInternal && !isStructRisk ? null : suspectedModId;
            var reportSuspectedModName = calleeAllInternal && !isStructRisk ? null : suspectedModName;

            return new(
                severity,
                RitsuDiagnosticCategory.CompatibilityWarning,
                confidence,
                false,
                entry.DiagnosticDedupKey,
                "HarmonyInliningAudit",
                title,
                summary,
                reportSuspectedModId,
                reportSuspectedModName,
                suspectedAssembly,
                resolvedOwner ?? calleeOwners,
                TargetSignature: calleeSig,
                TechnicalDetails: details.ToString().TrimEnd('\n'),
                Ownership: calleeAllInternal && !isStructRisk
                    ? RitsuDiagnosticOwnership.Framework
                    : RitsuDiagnosticOwnership.Auto);

            static string FormatShortMethodName(MethodBase? method, string fallbackSignature)
            {
                if (method != null)
                    return method.DeclaringType != null
                        ? $"{method.DeclaringType.Name}.{method.Name}"
                        : method.Name;

                var openParen = fallbackSignature.IndexOf('(');
                var head = openParen >= 0 ? fallbackSignature[..openParen] : fallbackSignature;
                var lastSpace = FindLastTopLevelChar(head, ' ');
                var qualified = lastSpace >= 0 ? head[(lastSpace + 1)..] : head;
                var memberDot = FindLastTopLevelChar(qualified, '.');
                if (memberDot <= 0)
                    return CompactGenericSegments(qualified);

                var methodPart = CompactGenericSegments(qualified[(memberDot + 1)..]);
                var typePart = qualified[..memberDot];
                var typeDot = FindLastTopLevelChar(typePart, '.');
                var shortType = CompactGenericSegments(typeDot >= 0 ? typePart[(typeDot + 1)..] : typePart);
                return $"{shortType}.{methodPart}";

                static int FindLastTopLevelChar(string text, char target)
                {
                    var depth = 0;
                    var lastIndex = -1;
                    for (var i = 0; i < text.Length; i++)
                    {
                        var ch = text[i];
                        depth = ch switch
                        {
                            '<' => depth + 1,
                            '>' when depth > 0 => depth - 1,
                            _ => depth,
                        };
                        if (depth == 0 && ch == target)
                            lastIndex = i;
                    }

                    return lastIndex;
                }

                static string CompactGenericSegments(string segment)
                {
                    var genericStart = segment.IndexOf('<');
                    return genericStart >= 0 ? $"{segment[..genericStart]}<…>" : segment;
                }
            }

            static string SafeFormatLoc(string key, string fallbackFormat, params object[] args)
            {
                string template;
                try
                {
                    template = ModSettingsLocalization.GetPublishedOrFallback(key, fallbackFormat);
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    _ = ex;
                    template = fallbackFormat;
                }

                try
                {
                    return string.Format(CultureInfo.CurrentCulture, template, args);
                }
                catch (FormatException)
                {
                    return string.Format(CultureInfo.InvariantCulture, fallbackFormat, args);
                }
            }
        }

        private static bool ShouldSurfaceToDiagnosticStore(InliningAuditEntry entry)
        {
            return IsActiveRisk(entry);
        }

        private static void LogSurfacedActiveRiskOnce(InliningAuditEntry entry)
        {
            var signature = $"{entry.Resolution}|{entry.BoundaryState}|{entry.RepairBlockedReason}";
            if (LoggedActiveRiskSignatures.TryGetValue(entry.Key, out var existing) &&
                string.Equals(existing, signature, StringComparison.Ordinal))
                return;

            LoggedActiveRiskSignatures[entry.Key] = signature;
            var asyncLabel = entry.Callee != null && IsAsyncStateMachineStub(entry.Callee) ? ", asyncStub=true" : "";
            var message =
                $"[HarmonyInliningProtection] Unresolved JIT inlining risk [{entry.Resolution}/{entry.Evidence}/{entry.DispatchKind}]: " +
                $"caller={entry.CallerSignature} (owners={FormatOwners(entry.CallerOwners)}) -> " +
                $"callee={entry.CalleeSignature} (il={entry.CalleeIlSize?.ToString(CultureInfo.InvariantCulture) ?? "?"}, loop={entry.IsInsideLoop}{asyncLabel}, boundary={entry.BoundaryState}, owners={FormatOwners(entry.CalleeOwners)}) | " +
                $"detail={entry.RepairBlockedReason ?? "not automatically rebuilt"}";
            if (entry.Resolution == InliningResolution.Uncertain)
                RitsuLibFramework.Logger.ErrorNoTrace(message);
            else
                RitsuLibFramework.Logger.Warn(message);
        }

        private static void ReportObserverFailure(string operation, MethodBase target, Exception ex)
        {
            var failureNumber = Interlocked.Increment(ref _reportedObserverFailureCount);
            var targetSig = HarmonyPatchDiagnostics.FormatMethodSignature(target);
            var summary = HarmonyPatchDiagnostics.SafeFormatExceptionSummary(ex);
            if (failureNumber <= MaxLoggedObserverFailures)
                RitsuLibFramework.Logger.Warn(
                    $"[HarmonyInliningProtection] {operation} failed for {targetSig}: {summary}");

            if (failureNumber != 1)
                return;

            RitsuDiagnosticStore.RecordIssue(new(
                RitsuDiagnosticSeverity.Warning,
                RitsuDiagnosticCategory.FrameworkDegradedFeature,
                RitsuDiagnosticConfidence.High,
                false,
                "harmony_inlining_observer_runtime_error",
                "HarmonyInliningProtection",
                "Harmony inlining observer encountered a runtime error",
                $"{operation} failed for {targetSig} ({summary}); automatic JIT inlining protection or auditing may be incomplete.",
                TargetSignature: targetSig,
                TechnicalDetails: HarmonyPatchDiagnostics.SafeFormatException(ex)));
        }

        private static void ReportCapacityDegradationsIfNeeded()
        {
            var droppedAudits = Interlocked.Read(ref _droppedAuditEntryCount);
            if (droppedAudits > 0)
                ReportCapacityDegradationOnce(
                    ref _reportedAuditDropDegradation,
                    "harmony_inlining_audit_capacity_exceeded",
                    "Harmony inlining audit capacity exceeded",
                    $"Harmony inlining audit reached its maximum active entry limit ({MaxAuditEntries}) and dropped {droppedAudits} risk entry(s).");

            var droppedWrappers = Interlocked.Read(ref _droppedTrackedWrapperCount);
            if (droppedWrappers > 0)
                ReportCapacityDegradationOnce(
                    ref _reportedWrapperDropDegradation,
                    "harmony_inlining_wrapper_tracking_capacity_exceeded",
                    "Harmony wrapper tracking capacity exceeded",
                    $"Harmony inlining protection reached its maximum tracked wrapper limit ({MaxTrackedWrappers}) and dropped {droppedWrappers} wrapper(s).");
        }

        private static void ReportCapacityDegradationOnce(
            ref int reportedFlag,
            string dedupKey,
            string title,
            string summary)
        {
            if (Interlocked.Exchange(ref reportedFlag, 1) != 0)
                return;

            RitsuLibFramework.Logger.Warn($"[HarmonyInliningProtection] {summary}");
            RitsuDiagnosticStore.RecordIssue(new(
                RitsuDiagnosticSeverity.Warning,
                RitsuDiagnosticCategory.FrameworkDegradedFeature,
                RitsuDiagnosticConfidence.High,
                false,
                dedupKey,
                "HarmonyInliningProtection",
                title,
                summary,
                TechnicalDetails: string.Join(Environment.NewLine, BuildSummaryLines())));
        }

        private static bool IsActiveRisk(InliningAuditEntry entry)
        {
            return entry.Resolution is InliningResolution.AuditOnly
                or InliningResolution.Unsupported
                or InliningResolution.Uncertain;
        }

        private static bool IsBoundarySafeForSite(InlineCallSite site)
        {
            if (!Capabilities.JitCompiled || site.BoundaryState == InliningBoundaryState.NotRequired)
                return true;

            return site.DispatchKind == InlineDispatchKind.ConstrainedStructInterfaceCall
                ? site.BoundaryState == InliningBoundaryState.GuardedForwarder
                : site.BoundaryState is InliningBoundaryState.NoInliningMetadata
                    or InliningBoundaryState.DisabledBeforeCompilation
                    or InliningBoundaryState.GuardedForwarder;
        }

        private static bool HasVerifiedCalleeInliningBoundary(MethodBase callee)
        {
            return PatchInliningGuard.TryGetProtectionRecord(callee, out var record) &&
                   record.State is InliningBoundaryState.DisabledBeforeCompilation
                       or InliningBoundaryState.NoInliningMetadata;
        }

        private static HarmonyInliningCapabilities GetEffectiveCapabilities()
        {
            var cap = Capabilities;
            if (!cap.JitCompiled ||
                PatchInliningGuard.IsEffectiveProtectionAvailable ||
                cap is { EarlyProtectionAvailable: false, ControlledRebuildAvailable: false })
                return cap;

            var notes = new List<string>(cap.DegradationNotes);
            const string runtimeShimNote =
                "MonoMod TryDisableInlining shim rejected protection at runtime; automatic pre-compilation protection and controlled rebuild disabled.";
            if (!notes.Contains(runtimeShimNote, StringComparer.Ordinal))
                notes.Add(runtimeShimNote);
            return cap with
            {
                EarlyProtectionAvailable = false,
                ControlledRebuildAvailable = false,
                DegradationNotes = notes,
            };
        }

        private static bool IsRiskierCallSite(InlineCallSite candidate, InlineCallSite existing)
        {
            var boundaryDelta = RankBoundaryRisk(candidate.BoundaryState) - RankBoundaryRisk(existing.BoundaryState);
            if (boundaryDelta != 0)
                return boundaryDelta > 0;

            var dispatchDelta = RankDispatchRisk(candidate.DispatchKind) - RankDispatchRisk(existing.DispatchKind);
            if (dispatchDelta != 0)
                return dispatchDelta > 0;

            return candidate.IsInsideLoop && !existing.IsInsideLoop;

            static int RankDispatchRisk(InlineDispatchKind dispatchKind)
            {
                return dispatchKind switch
                {
                    InlineDispatchKind.ConstrainedStructInterfaceCall => 2,
                    InlineDispatchKind.VirtualOrInterfaceCall => 0,
                    _ => 1,
                };
            }

            static int RankBoundaryRisk(InliningBoundaryState state)
            {
                return state switch
                {
                    InliningBoundaryState.StructImplementationUnverified => 5,
                    InliningBoundaryState.Unsupported => 4,
                    InliningBoundaryState.DisabledAfterCompilation => 3,
                    InliningBoundaryState.Unknown => 2,
                    InliningBoundaryState.DisabledBeforeCompilation => 1,
                    InliningBoundaryState.NoInliningMetadata => 0,
                    InliningBoundaryState.GuardedForwarder => 0,
                    InliningBoundaryState.NotRequired => 0,
                    _ => 2,
                };
            }
        }

        private static bool IsIgnoredTarget(MethodBase target)
        {
            var assembly = target.DeclaringType?.Assembly;
            return assembly == HarmonyAssembly ||
                   target.DeclaringType == typeof(HarmonyInliningProtectionService);
        }

        private static bool HasAnyPatches(PatchInfo? info)
        {
            return info != null &&
                   (info.prefixes.Length > 0 ||
                    info.postfixes.Length > 0 ||
                    info.transpilers.Length > 0 ||
                    info.finalizers.Length > 0 ||
                    info.innerprefixes.Length > 0 ||
                    info.innerpostfixes.Length > 0);
        }

        private static string[] ExtractOwners(PatchInfo? info)
        {
            if (info == null)
                return [];

            var owners = new HashSet<string>(StringComparer.Ordinal);
            AddOwners(info.prefixes, owners);
            AddOwners(info.postfixes, owners);
            AddOwners(info.transpilers, owners);
            AddOwners(info.finalizers, owners);
            AddOwners(info.innerprefixes, owners);
            AddOwners(info.innerpostfixes, owners);
            return [.. owners.OrderBy(static o => o, StringComparer.Ordinal)];

            static void AddOwners(Patch[] patches, HashSet<string> set)
            {
                foreach (var patch in patches)
                    if (!string.IsNullOrWhiteSpace(patch.owner))
                        set.Add(patch.owner);
            }
        }

        private static string FormatOwners(IReadOnlyList<string> owners)
        {
            return owners.Count == 0 ? "<unknown>" : string.Join(", ", owners);
        }

        private static string BuildAuditKey(MethodBase caller, MethodBase callee)
        {
            return
                $"{HarmonyPatchDiagnostics.FormatMethodSignature(caller)}=>{HarmonyPatchDiagnostics.FormatMethodSignature(callee)}";
        }

        private static string BuildDiagnosticDedupKey(string pairKey)
        {
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(pairKey));
            return $"inlining_audit|{Convert.ToHexString(hash.AsSpan(0, 16))}";
        }

        private static MethodInfo? ResolveEmitCodesMethod()
        {
            var creatorType = HarmonyAssembly.GetType("HarmonyLib.MethodCreator");
            var emitterType = HarmonyAssembly.GetType("HarmonyLib.Emitter");
            var creatorToolsType = HarmonyAssembly.GetType("HarmonyLib.MethodCreatorTools");
            if (creatorType == null || emitterType == null || creatorToolsType == null)
                return null;

            var method = AccessTools.DeclaredMethod(
                creatorToolsType,
                "EmitCodes",
                [creatorType, emitterType, typeof(List<CodeInstruction>)]);
            if (method is not { IsStatic: true } || method.ReturnType != typeof(void))
                return null;

            var parameters = method.GetParameters();
            return parameters.Length == 3 &&
                   parameters[0].ParameterType == creatorType &&
                   parameters[1].ParameterType == emitterType &&
                   parameters[2].ParameterType == typeof(List<CodeInstruction>)
                ? method
                : null;
        }

        private static List<(int Start, int End)>? ComputeLoopRanges(IReadOnlyList<CodeInstruction> instructions)
        {
            Dictionary<Label, int>? labelToIndex = null;
            for (var i = 0; i < instructions.Count; i++)
            {
                var labels = instructions[i].labels;
                if (labels.Count == 0)
                    continue;

                labelToIndex ??= [];
                foreach (var label in labels)
                    labelToIndex[label] = i;
            }

            if (labelToIndex == null)
                return null;

            List<(int Start, int End)>? ranges = null;
            for (var i = 0; i < instructions.Count; i++)
                switch (instructions[i].operand)
                {
                    case Label target when labelToIndex.TryGetValue(target, out var targetIndex) && targetIndex <= i:
                        ranges ??= [];
                        ranges.Add((targetIndex, i));
                        break;
                    case Label[] targets:
                        foreach (var target in targets)
                            if (labelToIndex.TryGetValue(target, out var targetIndex) && targetIndex <= i)
                            {
                                ranges ??= [];
                                ranges.Add((targetIndex, i));
                            }

                        break;
                }

            return ranges;
        }

        private static bool IsIndexInLoop(int index, List<(int Start, int End)>? ranges)
        {
            if (ranges == null)
                return false;

            foreach (var (start, end) in ranges)
                if (index >= start && index <= end)
                    return true;

            return false;
        }

        private static Type? ResolveGenericType(Type type, MethodBase caller)
        {
            try
            {
                if (type.IsGenericMethodParameter)
                {
                    if (caller is MethodInfo { IsGenericMethod: true, ContainsGenericParameters: false } methodInfo)
                    {
                        var args = methodInfo.GetGenericArguments();
                        if (type.GenericParameterPosition < args.Length)
                            return args[type.GenericParameterPosition];
                    }

                    return null;
                }

                if (type.IsGenericTypeParameter)
                {
                    if (caller.DeclaringType is
                        {
                            IsGenericType: true, ContainsGenericParameters: false,
                        } declaringType)
                    {
                        var args = declaringType.GetGenericArguments();
                        if (type.GenericParameterPosition < args.Length)
                            return args[type.GenericParameterPosition];
                    }

                    return null;
                }

                return type;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return null;
            }
        }

        private static bool TryResolveInterfaceImplementation(
            Type structType,
            Type interfaceType,
            MethodInfo interfaceMethod,
            out MethodInfo implementation)
        {
            implementation = null!;
            try
            {
                if (!interfaceType.IsAssignableFrom(structType))
                    return false;

                var map = structType.GetInterfaceMap(interfaceType);
                for (var i = 0; i < map.InterfaceMethods.Length; i++)
                {
                    var candidate = map.InterfaceMethods[i];
                    if (candidate == interfaceMethod ||
                        (candidate.MetadataToken == interfaceMethod.MetadataToken &&
                         candidate.Module == interfaceMethod.Module))
                    {
                        implementation = map.TargetMethods[i];
                        return true;
                    }
                }
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return false;
            }

            return false;
        }

        private static bool TryResolveGuardedSerializeImplementation(
            MethodInfo forwarder,
            out MethodInfo implementation,
            out MethodInfo interfaceMethod)
        {
            implementation = null!;
            interfaceMethod = null!;
            if (PacketSerializeContractMethod == null ||
                forwarder.DeclaringType is not { IsGenericType: true } declaringType)
                return false;

            var args = declaringType.GetGenericArguments();
            if (args.Length != 1 || !args[0].IsValueType)
                return false;

            interfaceMethod = PacketSerializeContractMethod;
            return TryResolveInterfaceImplementation(
                args[0],
                typeof(IPacketSerializable),
                PacketSerializeContractMethod,
                out implementation);
        }

        private static bool HasImplFlag(MethodBase method, MethodImplAttributes flag)
        {
            return ((int)method.MethodImplementationFlags & (int)flag) != 0;
        }

        private static bool IsAsyncStateMachineStub(MethodBase method)
        {
            if (AsyncStateMachineCache.TryGetValue(method, out var cached))
                return ReferenceEquals(cached, AsyncStateMachineTrueMarker);

            bool isAsyncStub;
            try
            {
                isAsyncStub = method.IsDefined(typeof(AsyncStateMachineAttribute), false);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                isAsyncStub = false;
            }

            AsyncStateMachineCache.AddOrUpdate(
                method,
                isAsyncStub ? AsyncStateMachineTrueMarker : AsyncStateMachineFalseMarker);
            return isAsyncStub;
        }

        private static int? TryGetIlSize(MethodBase method)
        {
            if (IlSizeCache.TryGetValue(method, out var cached))
                return cached is int size ? size : null;

            int? computed;
            try
            {
                computed = method.GetMethodBody()?.GetILAsByteArray()?.Length;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                computed = null;
            }

            IlSizeCache.AddOrUpdate(method, (object?)computed ?? MissingIlSizeMarker);
            return computed;
        }

        private sealed class WrapperBuildFrame(MethodBase original, long buildSequence)
        {
            public MethodBase Original { get; } = original;
            public long BuildSequence { get; } = buildSequence;
            public List<InlineCallSite> CallSites { get; } = [];
            public bool DetourSucceeded { get; set; }
        }

        private sealed record PatchedTargetState(
            long PatchSequence,
            IReadOnlyList<string> Owners,
            PatchInfo? PatchInfo);

        private readonly record struct MethodPairKey(
            MethodBase Caller,
            MethodBase Callee);
    }
}

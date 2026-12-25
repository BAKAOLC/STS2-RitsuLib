using System.Text;
using STS2RitsuLib.Diagnostics;
using STS2RitsuLib.Patching.Core;
using STS2RitsuLib.Patching.Diagnostics;
using STS2RitsuLib.Patching.Models;

namespace STS2RitsuLib.Models.Capabilities.Patches
{
    internal enum CardPlayResultPatchMode
    {
        NotEvaluated = 0,
        PrimaryApplied = 1,
        FallbackApplied = 2,
        Uncertain = 3,
        Unavailable = 4,
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Audits optional model-capability patches after framework patching, activates safe conditional
    ///         fallbacks when a primary target was cleanly blocked before Harmony mutation, and records
    ///         structured degradation diagnostics with mod attribution.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在框架补丁应用完成后审计可选模型能力补丁，在主目标于进入 Harmony 变更前被安全拦截时启用条件式备用路径，
    ///         并记录带模组归因的结构化降级诊断。
    ///     </para>
    /// </summary>
    internal static class ModelCapabilityPatchAudit
    {
        private static readonly Lock ReportLock = new();
        private static readonly HashSet<string> ReportedKeys = new(StringComparer.Ordinal);
        private static AuditSnapshot _snapshot = AuditSnapshot.Initial();

        internal static CardPlayResultPatchMode CardPlayResultMode => Volatile.Read(ref _snapshot).Mode;

        internal static bool ShouldRunPrimaryCardPlayResultPatch()
        {
            return !RitsuLibFramework.IsExecutionHalted &&
                   CardPlayResultMode == CardPlayResultPatchMode.PrimaryApplied;
        }

        internal static bool ShouldRunFallbackCardPlayResultPatch()
        {
            return !RitsuLibFramework.IsExecutionHalted &&
                   CardPlayResultMode == CardPlayResultPatchMode.FallbackApplied;
        }

        internal static void RefreshAndApplyFallbacks(ModPatcher corePatcher)
        {
            ArgumentNullException.ThrowIfNull(corePatcher);

            var (resultMode, resultDetail) = EvaluateCardPlayResultCapability(corePatcher);
            var degradedOptional = EvaluateOptionalCapabilityPatches(corePatcher);

            Volatile.Write(ref _snapshot, new(resultMode, resultDetail, degradedOptional));
        }

        internal static void ClearOnHalt()
        {
            Volatile.Write(
                ref _snapshot,
                new(CardPlayResultPatchMode.Unavailable, "Framework execution is halted.", []));
        }

        internal static IReadOnlyList<string> BuildSummaryLines()
        {
            var snap = Volatile.Read(ref _snapshot);
            var lines = new List<string>
            {
                $"Model Capability Patch Audit: cardPlayResult={snap.Mode}, degradedOptionalCount={snap.DegradedOptionalCapabilities.Count}",
            };

            if (!string.IsNullOrWhiteSpace(snap.Detail))
                lines.Add($"- CardPlayResult: {snap.Detail}");

            foreach (var item in snap.DegradedOptionalCapabilities)
                lines.Add(
                    $"- Degraded [{item.PatchId}] ({item.State}): {item.Description}" +
                    (string.IsNullOrWhiteSpace(item.SuspectedLabel) ? string.Empty : $" | {item.SuspectedLabel}"));

            return lines;
        }

        private static (CardPlayResultPatchMode Mode, string? Detail) EvaluateCardPlayResultCapability(
            ModPatcher corePatcher)
        {
            var primaryKey = new PatchRegistrationKey(
                PatchRegistrationKind.Static,
                CardModelCapabilityPatches.ResultPileTypeForCardPlayPatch.PatchId);
            var primaryState = corePatcher.GetPatchApplyState(primaryKey);
            corePatcher.TryGetPatchFailureDiagnostic(primaryKey, out var primaryReport);

            if (primaryState == PatchApplyState.Uncertain || corePatcher.IsStaticPatchTargetUncertain(primaryKey))
            {
                const string detail =
                    "Primary card play result patch entered Harmony mutation and is Uncertain; skipped Hook fallback to avoid duplicate contributor execution.";
                ReportOnce(
                    "card_play_result_uncertain",
                    RitsuDiagnosticSeverity.Error,
                    RitsuDiagnosticCategory.FrameworkDegradedFeature,
                    primaryReport?.Confidence ?? RitsuDiagnosticConfidence.High,
                    "model_capability_degraded|card_play_result_uncertain",
                    "Card play result capability uncertain (ICardPlayResultContributor)",
                    BuildCapabilitySummary(detail, primaryReport),
                    primaryReport,
                    detail);
                RitsuLibFramework.Logger.ErrorNoTrace($"[ModelCapabilities] {detail}");
                return (CardPlayResultPatchMode.Uncertain, detail);
            }

            if (primaryState == PatchApplyState.Applied)
                return (CardPlayResultPatchMode.PrimaryApplied, null);

            if (primaryState != PatchApplyState.Failed)
                return (
                    CardPlayResultPatchMode.NotEvaluated,
                    $"Primary card play result patch has not cleanly failed (state={primaryState}); Hook fallback was not activated.");

            // Primary patch cleanly failed before Harmony mutation (for example OpenGenericPreCheck):
            // activate the isolated Hook Prefix fallback so ICardPlayResultContributor remains functional.
            var fallbackInfos =
                IPatchMethod.CreatePatchInfos<CardModelCapabilityPatches.ResultPileTypeForCardPlayHookFallbackPatch>();
            var fallbackKey = new PatchRegistrationKey(
                PatchRegistrationKind.Static,
                CardModelCapabilityPatches.ResultPileTypeForCardPlayHookFallbackPatch.PatchId);

            try
            {
                corePatcher.ApplyLateStaticPatches(fallbackInfos);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn(
                    $"[ModelCapabilities] Failed to apply card play result Hook fallback patch: {ex.Message}");
            }

            var fallbackState = corePatcher.GetPatchApplyState(fallbackKey);
            corePatcher.TryGetPatchFailureDiagnostic(fallbackKey, out var fallbackReport);
            var chosenReport = SelectPreferredFailureReport(primaryReport, fallbackReport);
            if (fallbackState == PatchApplyState.Uncertain || corePatcher.IsStaticPatchTargetUncertain(fallbackKey))
            {
                var fallbackUncertainDetail =
                    $"Card play result Hook fallback patch entered Harmony mutation and is Uncertain (primary state={primaryState}, fallback state={fallbackState}); contributor execution is disabled to avoid partial state.";
                var fallbackUncertainDetails = BuildCombinedTechnicalDetails(
                    "Fallback Mode: Uncertain",
                    fallbackUncertainDetail,
                    primaryReport,
                    fallbackReport);
                ReportOnce(
                    "card_play_result_fallback_uncertain",
                    RitsuDiagnosticSeverity.Error,
                    RitsuDiagnosticCategory.FrameworkDegradedFeature,
                    chosenReport?.Confidence ?? RitsuDiagnosticConfidence.High,
                    "model_capability_degraded|card_play_result_fallback_uncertain",
                    "Card play result Hook fallback uncertain (ICardPlayResultContributor)",
                    BuildCapabilitySummary(fallbackUncertainDetail, chosenReport),
                    chosenReport,
                    fallbackUncertainDetails);
                RitsuLibFramework.Logger.ErrorNoTrace($"[ModelCapabilities] {fallbackUncertainDetail}");
                return (CardPlayResultPatchMode.Uncertain, fallbackUncertainDetail);
            }

            if (fallbackState == PatchApplyState.Applied)
            {
                const string fallbackHookName =
#if STS2_AT_LEAST_0_109_0
                    "Hook.ModifyCardPlayResultLocation";
#else
                    "Hook.ModifyCardPlayResultPileTypeAndPosition";
#endif
                const string detail =
                    $"Primary patch on CardModel result pile method could not be applied safely; automatically switched ICardPlayResultContributor to {fallbackHookName} Prefix fallback. " +
                    "Note: in fallback mode, contributors run after vanilla CardModel subclass overrides (such as MourningBlow, ParticleWall, ShiningStrike, TheBall, and TrickShot) and before combat hook listeners.";
                var summary = BuildCapabilitySummary(detail, primaryReport);
                var details = BuildCombinedTechnicalDetails(
                    "Fallback Mode: Active",
                    detail,
                    primaryReport,
                    null);
                ReportOnce(
                    "card_play_result_fallback",
                    RitsuDiagnosticSeverity.Warning,
                    RitsuDiagnosticCategory.CompatibilityWarning,
                    primaryReport?.Confidence ?? RitsuDiagnosticConfidence.Medium,
                    "model_capability_fallback|card_play_result",
                    "Card play result capability using Hook fallback (ICardPlayResultContributor)",
                    summary,
                    primaryReport,
                    details);
                RitsuLibFramework.Logger.Warn($"[ModelCapabilities] {summary}");
                return (CardPlayResultPatchMode.FallbackApplied, detail);
            }

            var unavailableDetail =
                $"Card play result capability (ICardPlayResultContributor) is unavailable: primary patch state={primaryState}, fallback Hook patch state={fallbackState}.";
            var unavailableDetails = BuildCombinedTechnicalDetails(
                "Fallback Mode: Failed",
                unavailableDetail,
                primaryReport,
                fallbackReport);
            ReportOnce(
                "card_play_result_unavailable",
                RitsuDiagnosticSeverity.Error,
                RitsuDiagnosticCategory.FrameworkDegradedFeature,
                chosenReport?.Confidence ?? RitsuDiagnosticConfidence.Medium,
                "model_capability_degraded|card_play_result",
                "Card play result capability degraded (ICardPlayResultContributor unavailable)",
                BuildCapabilitySummary(unavailableDetail, chosenReport),
                chosenReport,
                unavailableDetails);
            RitsuLibFramework.Logger.ErrorNoTrace($"[ModelCapabilities] {unavailableDetail}");
            return (CardPlayResultPatchMode.Unavailable, unavailableDetail);
        }

        private static IReadOnlyList<DegradedOptionalCapability> EvaluateOptionalCapabilityPatches(
            ModPatcher corePatcher)
        {
            var capabilityNamespace = typeof(CardModelCapabilityPatches).Namespace;
            var degraded = new List<DegradedOptionalCapability>();

            foreach (var patchInfo in corePatcher.RegisteredPatches)
            {
                if (patchInfo.IsCritical)
                    continue;

                if (!string.Equals(patchInfo.PatchType.Namespace, capabilityNamespace, StringComparison.Ordinal))
                    continue;

                if (string.Equals(patchInfo.Id, CardModelCapabilityPatches.ResultPileTypeForCardPlayPatch.PatchId,
                        StringComparison.Ordinal) ||
                    string.Equals(patchInfo.Id,
                        CardModelCapabilityPatches.ResultPileTypeForCardPlayHookFallbackPatch.PatchId,
                        StringComparison.Ordinal))
                    continue;

                var key = new PatchRegistrationKey(PatchRegistrationKind.Static, patchInfo.Id);
                var state = corePatcher.GetPatchApplyState(key);
                var targetUncertain = corePatcher.IsStaticPatchTargetUncertain(key);
                if (state == PatchApplyState.Applied && !targetUncertain)
                    continue;

                var effectiveState = targetUncertain ? PatchApplyState.Uncertain : state;
                var hasDiagnostic = corePatcher.TryGetPatchFailureDiagnostic(key, out var failureReport);
                if (patchInfo.IgnoreIfTargetMissing && !hasDiagnostic && !targetUncertain)
                    continue;

                var suspectedLabel = FormatSuspectedLabel(failureReport);
                degraded.Add(new(patchInfo.Id, patchInfo.Description, effectiveState, suspectedLabel));

                var detail =
                    targetUncertain
                        ? $"Optional model capability patch '{patchInfo.Id}' ({patchInfo.Description}) targets a method in Uncertain state (patch state={state}); the corresponding optional capability may be degraded while the rest of RitsuLib remains active."
                        : $"Optional model capability patch '{patchInfo.Id}' ({patchInfo.Description}) did not apply (state={state}); the corresponding optional capability is degraded while the rest of RitsuLib remains active.";
                var summary = BuildCapabilitySummary(detail, failureReport);
                var technical = BuildCombinedTechnicalDetails(
                    $"Capability Patch: {patchInfo.Id} | State: {effectiveState}",
                    detail,
                    failureReport,
                    null);

                ReportOnce(
                    $"optional|{patchInfo.Id}",
                    RitsuDiagnosticSeverity.Warning,
                    RitsuDiagnosticCategory.FrameworkDegradedFeature,
                    failureReport?.Confidence ?? RitsuDiagnosticConfidence.Medium,
                    $"model_capability_degraded|{patchInfo.Id}",
                    $"Optional model capability degraded ({patchInfo.Id})",
                    summary,
                    failureReport,
                    technical);
            }

            return degraded;
        }

        private static void ReportOnce(
            string key,
            RitsuDiagnosticSeverity severity,
            RitsuDiagnosticCategory category,
            RitsuDiagnosticConfidence confidence,
            string dedupKey,
            string title,
            string summary,
            PatchFailureDiagnosticReport? attributionReport,
            string technicalDetails)
        {
            lock (ReportLock)
            {
                if (!ReportedKeys.Add(key))
                    return;
            }

            RitsuDiagnosticStore.RecordIssue(new(
                severity,
                category,
                confidence,
                false,
                dedupKey,
                "ModelCapabilityPatchAudit",
                title,
                summary,
                attributionReport?.SuspectedModId,
                attributionReport?.SuspectedModName,
                attributionReport?.AssemblyName,
                attributionReport?.HarmonyOwner,
                attributionReport?.TargetSignature,
                technicalDetails));
        }

        private static string BuildCapabilitySummary(string baseMessage, PatchFailureDiagnosticReport? report)
        {
            if (report == null)
                return baseMessage;

            var suspected = FormatSuspectedLabel(report);
            return string.IsNullOrWhiteSpace(suspected)
                ? $"{baseMessage} Cause: {report.Summary}"
                : $"{baseMessage} ({suspected})";
        }

        private static string BuildCombinedTechnicalDetails(
            string heading,
            string detail,
            PatchFailureDiagnosticReport? primaryReport,
            PatchFailureDiagnosticReport? secondaryReport)
        {
            var sb = new StringBuilder(512);
            sb.AppendLine(heading);
            sb.AppendLine(detail);
            if (primaryReport != null)
            {
                sb.AppendLine("--- Primary Patch Diagnostic ---");
                sb.AppendLine(primaryReport.FormattedLog);
            }

            if (secondaryReport != null)
            {
                sb.AppendLine("--- Fallback Patch Diagnostic ---");
                sb.AppendLine(secondaryReport.FormattedLog);
            }

            return sb.ToString().TrimEnd();
        }

        private static string? FormatSuspectedLabel(PatchFailureDiagnosticReport? report)
        {
            if (report == null)
                return null;

            if (!string.IsNullOrWhiteSpace(report.SuspectedModName) &&
                !string.IsNullOrWhiteSpace(report.SuspectedModId))
                return $"suspected mod={report.SuspectedModName} [{report.SuspectedModId}]";

            if (!string.IsNullOrWhiteSpace(report.SuspectedModId))
                return $"suspected mod={report.SuspectedModId}";

            if (!string.IsNullOrWhiteSpace(report.HarmonyOwner))
                return $"harmony owner={report.HarmonyOwner}";

            return null;
        }

        private static PatchFailureDiagnosticReport? SelectPreferredFailureReport(
            PatchFailureDiagnosticReport? primary,
            PatchFailureDiagnosticReport? fallback)
        {
            if (primary == null)
                return fallback;
            if (fallback == null)
                return primary;

            return ScoreFailureReport(fallback) > ScoreFailureReport(primary) ? fallback : primary;

            static int ScoreFailureReport(PatchFailureDiagnosticReport report)
            {
                var score = (int)report.Confidence;
                if (!string.IsNullOrWhiteSpace(report.SuspectedModId))
                    score += 8;
                if (!string.IsNullOrWhiteSpace(report.SuspectedModName))
                    score += 4;
                if (!string.IsNullOrWhiteSpace(report.AssemblyName))
                    score += 2;
                if (!string.IsNullOrWhiteSpace(report.HarmonyOwner))
                    score += 2;
                return score;
            }
        }

        private sealed record DegradedOptionalCapability(
            string PatchId,
            string Description,
            PatchApplyState State,
            string? SuspectedLabel);

        private sealed record AuditSnapshot(
            CardPlayResultPatchMode Mode,
            string? Detail,
            IReadOnlyList<DegradedOptionalCapability> DegradedOptionalCapabilities)
        {
            internal static AuditSnapshot Initial()
            {
                return new(CardPlayResultPatchMode.NotEvaluated, null, []);
            }
        }
    }
}

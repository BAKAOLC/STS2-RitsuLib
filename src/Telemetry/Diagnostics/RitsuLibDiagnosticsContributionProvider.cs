using System.Text.Json.Nodes;
using STS2RitsuLib.Diagnostics;

namespace STS2RitsuLib.Telemetry.Diagnostics
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Built-in shared telemetry contribution exposing bounded, path-sanitized RitsuLib diagnostic store
    ///         snapshots and exception attribution analysis to authorized diagnostics subscribers.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         内置共享遥测数据贡献，向已获授权的诊断订阅方提供有界且路径脱敏的 RitsuLib 诊断存储快照与异常归因分析。
    ///     </para>
    /// </summary>
    internal sealed class RitsuLibDiagnosticsContributionProvider : ITelemetryContributionProvider
    {
        private const string Schema = "ritsulib.diagnostics.v1";
        private const int MaxIssuesInPayload = 32;
        private const int MaxRollbackDetailsInPayload = 16;
        private const int MaxWrapperExpansionsPerRoot = 16;
        private const int MaxTechnicalDetailChars = 2048;
        private const int MaxWrapperExpansionChars = 1536;
        private const int MaxExceptionMessageChars = 512;

        public string ContributorModId => Const.ModId;
        public string ContributionId => TelemetryRequest.RitsuLibDiagnosticsContributionId;
        public TelemetryDataCategory Category => TelemetryDataCategory.Diagnostics;

        public TelemetryContributionVisibility Visibility =>
            TelemetryContributionVisibility.SharedToAuthorizedSubscribers;

        public JsonNode Build(TelemetryContributionContext context)
        {
            ArgumentNullException.ThrowIfNull(context);

            var snapshot = RitsuDiagnosticStore.GetSnapshot();
            var payload = new JsonObject
            {
                ["schema"] = Schema,
                ["diagnostic_store"] = BuildDiagnosticStoreNode(snapshot),
            };

            if (context.SourceData is Exception exception)
                payload["current_exception_attribution"] = BuildExceptionAttributionNode(exception);

            return payload;
        }

        private static JsonObject BuildDiagnosticStoreNode(RitsuDiagnosticSnapshot snapshot)
        {
            var issues = new JsonArray();
            var issueLimit = Math.Min(snapshot.Issues.Count, MaxIssuesInPayload);
            for (var i = 0; i < issueLimit; i++)
                issues.Add(BuildIssueNode(snapshot.Issues[i]));

            var node = new JsonObject
            {
                ["framework_halted"] = snapshot.IsFrameworkHalted,
                ["framework_failure_summary"] = snapshot.FrameworkFailureSummary,
                ["counts"] = new JsonObject
                {
                    ["total"] = snapshot.TotalIssueCount,
                    ["errors"] = snapshot.ErrorCount,
                    ["warnings"] = snapshot.WarningCount,
                    ["framework_errors"] = snapshot.FrameworkErrorCount,
                    ["framework_warnings"] = snapshot.FrameworkWarningCount,
                    ["external_notices"] = snapshot.ExternalNoticeCount,
                    ["dropped_issues"] = snapshot.DroppedIssueCount,
                    ["dropped_exception_events"] = snapshot.DroppedExceptionEvents,
                },
                ["issues"] = issues,
            };

            if (snapshot.Issues.Count > issueLimit)
                node["issues_omitted"] = snapshot.Issues.Count - issueLimit;

            if (snapshot.RollbackSummary is { } rollback)
                node["rollback_summary"] = BuildRollbackSummaryNode(rollback);

            return node;
        }

        private static JsonObject BuildRollbackSummaryNode(PatchRollbackSummary rollback)
        {
            var details = new JsonArray();
            var limit = Math.Min(rollback.Details.Count, MaxRollbackDetailsInPayload);
            for (var i = 0; i < limit; i++)
            {
                var detail = rollback.Details[i];
                details.Add(new JsonObject
                {
                    ["area"] = detail.Area,
                    ["owner"] = detail.Owner,
                    ["target_signature"] = detail.TargetSignature,
                    ["patch_id"] = detail.PatchId,
                    ["stage"] = detail.Stage,
                    ["rollback_outcome"] = detail.RollbackOutcome.ToString(),
                    ["error_summary"] = detail.ErrorSummary,
                });
            }

            var node = new JsonObject
            {
                ["removed_targets"] = rollback.RemovedTargets,
                ["failed_targets"] = rollback.FailedTargets,
                ["uncertain_targets"] = rollback.UncertainTargets,
                ["retained_dynamic_leases"] = rollback.RetainedDynamicLeases,
                ["has_incomplete_or_uncertain_rollback"] = rollback.HasIncompleteOrUncertainRollback,
                ["details"] = details,
            };

            if (rollback.Details.Count > limit)
                node["details_omitted"] = rollback.Details.Count - limit;

            return node;
        }

        private static JsonObject BuildIssueNode(RitsuDiagnosticIssue issue)
        {
            return new()
            {
                ["sequence"] = issue.Sequence,
                ["first_seen_utc"] = issue.FirstSeenUtc.UtcDateTime.ToString("O"),
                ["last_seen_utc"] = issue.LastSeenUtc.UtcDateTime.ToString("O"),
                ["count"] = issue.Count,
                ["severity"] = issue.Severity.ToString(),
                ["category"] = issue.Category.ToString(),
                ["confidence"] = issue.Confidence.ToString(),
                ["is_priority_root_error"] = issue.IsPriorityRootError,
                ["is_framework_owned"] = RitsuDiagnosticStore.IsFrameworkOwnedIssue(issue),
                ["source"] = issue.Source,
                ["title"] = issue.Title,
                ["summary"] = issue.Summary,
                ["suspected_mod_id"] = issue.SuspectedModId,
                ["suspected_mod_name"] = issue.SuspectedModName,
                ["assembly_name"] = issue.AssemblyName,
                ["harmony_owner"] = issue.HarmonyOwner,
                ["target_signature"] = issue.TargetSignature,
                ["technical_details"] = TruncateText(issue.TechnicalDetails, MaxTechnicalDetailChars),
            };
        }

        private static JsonArray BuildExceptionAttributionNode(Exception exception)
        {
            var reports = RuntimeExceptionDiagnostics.AnalyzeExceptionForContribution(exception);
            var array = new JsonArray();
            foreach (var report in reports)
            {
                var wrappers = new JsonArray();
                var wrapperLimit = Math.Min(report.WrapperExpansions.Count, MaxWrapperExpansionsPerRoot);
                for (var i = 0; i < wrapperLimit; i++)
                    wrappers.Add(SanitizeAndTruncate(report.WrapperExpansions[i], MaxWrapperExpansionChars));

                var entry = new JsonObject
                {
                    ["exception_type"] = report.ExceptionType,
                    ["message"] = SanitizeAndTruncate(report.Message, MaxExceptionMessageChars),
                    ["confidence"] = report.Confidence.ToString(),
                    ["is_priority_root_error"] = report.IsPriorityRootError,
                    ["suspected_mod_id"] = SanitizeOptional(report.SuspectedModId, 128),
                    ["suspected_mod_name"] = SanitizeOptional(report.SuspectedModName, 128),
                    ["assembly_name"] = SanitizeOptional(report.SuspectedAssemblyName, 160),
                    ["harmony_owner"] = SanitizeOptional(report.SuspectedHarmonyOwner, 160),
                    ["primary_target"] = SanitizeOptional(report.PrimaryTarget, 256),
                    ["wrapper_expansions"] = wrappers,
                };

                if (report.WrapperExpansions.Count > wrapperLimit)
                    entry["wrapper_expansions_omitted"] = report.WrapperExpansions.Count - wrapperLimit;

                array.Add(entry);
            }

            return array;
        }

        private static string? SanitizeOptional(string? value, int maxChars)
        {
            return string.IsNullOrWhiteSpace(value) ? null : SanitizeAndTruncate(value, maxChars);
        }

        private static string SanitizeAndTruncate(string value, int maxChars)
        {
            return TruncateText(RitsuDiagnosticStore.SanitizeText(value), maxChars) ?? string.Empty;
        }

        private static string? TruncateText(string? value, int maxChars)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= maxChars)
                return value;

            return value[..Math.Max(0, maxChars - 3)] + "...";
        }
    }
}

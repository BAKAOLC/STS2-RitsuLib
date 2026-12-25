using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using STS2RitsuLib.Compat;
using STS2RitsuLib.Models.Capabilities.Patches;
using STS2RitsuLib.Patching.Compat;
using STS2RitsuLib.Patching.Core;
using STS2RitsuLib.Patching.Inlining;

namespace STS2RitsuLib.Diagnostics
{
    internal enum RitsuDiagnosticSeverity
    {
        Info = 0,
        Warning = 1,
        Error = 2,
    }

    internal enum RitsuDiagnosticCategory
    {
        FrameworkLoadFailure = 0,
        FrameworkDegradedFeature = 1,
        PatchConflict = 2,
        RuntimeException = 3,
        ModLoadFailure = 4,
        CompatibilityWarning = 5,
    }

    internal enum RitsuDiagnosticConfidence
    {
        Low = 0,
        Medium = 1,
        High = 2,
    }

    internal enum RitsuDiagnosticOwnership
    {
        Auto = 0,
        Framework = 1,
        External = 2,
    }

    internal enum RitsuPatchRollbackOutcome
    {
        None = 0,
        Removed = 1,
        SkippedIncompleteSnapshot = 2,
        SkippedOwnerAmbiguous = 3,
        SkippedTargetUncertain = 4,
        SkippedOpenGeneric = 5,
        Failed = 6,
        RetainedLease = 7,
    }

    internal sealed record PatchFailureDetail(
        string Area,
        string Owner,
        string TargetSignature,
        string PatchId,
        string Stage,
        RitsuPatchRollbackOutcome RollbackOutcome,
        string ErrorSummary);

    internal sealed record PatchRollbackSummary(
        int RemovedTargets,
        int FailedTargets,
        int UncertainTargets,
        int RetainedDynamicLeases,
        IReadOnlyList<PatchFailureDetail> Details)
    {
        internal bool HasIncompleteOrUncertainRollback =>
            FailedTargets > 0 || UncertainTargets > 0 || RetainedDynamicLeases > 0;
    }

    internal sealed record RitsuDiagnosticIssue(
        long Sequence,
        DateTimeOffset FirstSeenUtc,
        DateTimeOffset LastSeenUtc,
        int Count,
        RitsuDiagnosticSeverity Severity,
        RitsuDiagnosticCategory Category,
        RitsuDiagnosticConfidence Confidence,
        bool IsPriorityRootError,
        string DedupKey,
        string Source,
        string Title,
        string Summary,
        string? SuspectedModId,
        string? SuspectedModName,
        string? AssemblyName,
        string? HarmonyOwner,
        string? TargetSignature,
        string? TechnicalDetails,
        RitsuDiagnosticOwnership Ownership = RitsuDiagnosticOwnership.Auto);

    internal sealed record RitsuDiagnosticRecordRequest(
        RitsuDiagnosticSeverity Severity,
        RitsuDiagnosticCategory Category,
        RitsuDiagnosticConfidence Confidence,
        bool IsPriorityRootError,
        string DedupKey,
        string Source,
        string Title,
        string Summary,
        string? SuspectedModId = null,
        string? SuspectedModName = null,
        string? AssemblyName = null,
        string? HarmonyOwner = null,
        string? TargetSignature = null,
        string? TechnicalDetails = null,
        string? ToastDedupKey = null,
        string? ToastTitle = null,
        string? ToastBody = null,
        RitsuDiagnosticOwnership Ownership = RitsuDiagnosticOwnership.Auto);

    internal sealed record RitsuPendingToastAlert(
        long Sequence,
        string DedupKey,
        RitsuDiagnosticSeverity Severity,
        string Title,
        string Body,
        bool AllowWhenHalted = false);

    internal sealed record RitsuDiagnosticSnapshot(
        long RegistryRevision,
        long ToastRevision,
        bool IsFrameworkHalted,
        string? FrameworkFailureSummary,
        PatchRollbackSummary? RollbackSummary,
        int TotalIssueCount,
        int ErrorCount,
        int WarningCount,
        int DroppedIssueCount,
        long DroppedExceptionEvents,
        IReadOnlyList<RitsuDiagnosticIssue> Issues)
    {
        internal int FrameworkErrorCount => Issues.Count(static issue =>
            issue.Severity == RitsuDiagnosticSeverity.Error &&
            RitsuDiagnosticStore.IsFrameworkOwnedIssue(issue));

        internal int FrameworkWarningCount => Issues.Count(static issue =>
            issue.Severity == RitsuDiagnosticSeverity.Warning &&
            RitsuDiagnosticStore.IsFrameworkOwnedIssue(issue));

        internal int ExternalNoticeCount => Issues.Count(static issue =>
            !RitsuDiagnosticStore.IsFrameworkOwnedIssue(issue));

        internal bool HasFrameworkIssues =>
            IsFrameworkHalted || FrameworkErrorCount > 0 || FrameworkWarningCount > 0;
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Stores bounded, Godot-independent pure-data diagnostic records, framework rollback summaries,
    ///         and high-confidence pending toast alerts for the current process.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         存储当前进程中有界、与 Godot 无关的纯数据诊断记录、框架回滚摘要及高置信度待发 Toast 提醒。
    ///     </para>
    /// </summary>
    internal static class RitsuDiagnosticStore
    {
        internal const int MaxIssues = 64;
        internal const int MaxRollbackDetails = 32;
        internal const int MaxPendingToasts = 8;
        internal const int MaxToastDedupHistory = 64;
        internal const int MaxSessionToasts = 5;
        internal const int DefaultReportMaxUtf8Bytes = 48 * 1024;
        private const int MaxTechnicalDetailsChars = 6144;
        private const int MaxSummaryChars = 1024;
        private const int MaxTitleChars = 256;
        private const int MaxTargetSignatureChars = 512;
        private const int MaxRollbackErrorChars = 1024;

        private static readonly Lock Sync = new();
        private static readonly List<RitsuDiagnosticIssue> Issues = [];
        private static readonly Dictionary<string, int> IssueIndexByDedupKey = new(StringComparer.Ordinal);
        private static readonly HashSet<string> DroppedLiveIssueKeys = new(StringComparer.Ordinal);
        private static readonly LinkedList<RitsuPendingToastAlert> PendingToasts = [];
        private static readonly Queue<string> ToastDedupOrder = [];
        private static readonly HashSet<string> ToastDedupSet = new(StringComparer.Ordinal);

        private static long _nextIssueSequence;
        private static long _nextToastSequence;
        private static long _registryRevision;
        private static long _toastRevision;
        private static bool _isFrameworkHalted;
        private static string? _frameworkFailureSummary;
        private static PatchRollbackSummary? _rollbackSummary;
        private static int _droppedIssueCount;
        private static long _droppedExceptionEvents;
        private static int _deliveredSessionToasts;

        internal static long RegistryRevision => Volatile.Read(ref _registryRevision);

        internal static long ToastRevision => Volatile.Read(ref _toastRevision);

        internal static bool IsFrameworkOwnedIssue(RitsuDiagnosticIssue issue)
        {
            ArgumentNullException.ThrowIfNull(issue);
            switch (issue.Ownership)
            {
                case RitsuDiagnosticOwnership.Framework:
                    return true;
                case RitsuDiagnosticOwnership.External:
                    return false;
                case RitsuDiagnosticOwnership.Auto:
                default:
                    break;
            }

            return issue.Category switch
            {
                RitsuDiagnosticCategory.FrameworkLoadFailure => true,
                RitsuDiagnosticCategory.FrameworkDegradedFeature => true,
                RitsuDiagnosticCategory.PatchConflict => string.IsNullOrWhiteSpace(issue.SuspectedModId) ||
                                                         IsRitsuLibModId(issue.SuspectedModId),
                RitsuDiagnosticCategory.RuntimeException => IsRitsuLibModId(issue.SuspectedModId) ||
                                                            IsRitsuLibAssemblyName(issue.AssemblyName),
                RitsuDiagnosticCategory.CompatibilityWarning => IsRitsuLibModId(issue.SuspectedModId) ||
                                                                IsRitsuLibAssemblyName(issue.AssemblyName),
                _ => false,
            };
        }

        internal static bool IsRitsuLibModId(string? modId)
        {
            return !string.IsNullOrWhiteSpace(modId) &&
                   (string.Equals(modId, Const.ModId, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(modId, "STS2-RitsuLib", StringComparison.OrdinalIgnoreCase));
        }

        internal static bool IsRitsuLibAssemblyName(string? assemblyName)
        {
            return !string.IsNullOrWhiteSpace(assemblyName) &&
                   (string.Equals(assemblyName, "STS2-RitsuLib", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(assemblyName, "STS2-RitsuLib.Shared", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(assemblyName, "STS2-RitsuLib.Ui", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(assemblyName, "STS2-RitsuLib.Settings", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(assemblyName, "STS2-RitsuLib.Runtime", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(assemblyName, "STS2-RitsuLib.Loader", StringComparison.OrdinalIgnoreCase));
        }

        internal static void RecordFrameworkLoadFailure(
            string summary,
            PatchRollbackSummary? rollbackSummary,
            string? technicalDetails = null,
            string? suspectedModId = null,
            string? suspectedModName = null,
            string? assemblyName = null,
            string? harmonyOwner = null,
            string? targetSignature = null)
        {
            var sanitizedSummary = TruncateChars(SanitizeText(summary), MaxSummaryChars);
            var boundedRollback = BoundRollbackSummary(rollbackSummary);
            var now = DateTimeOffset.UtcNow;

            lock (Sync)
            {
                _isFrameworkHalted = true;
                for (var node = PendingToasts.First; node != null;)
                {
                    var next = node.Next;
                    if (!node.Value.AllowWhenHalted)
                        PendingToasts.Remove(node);
                    node = next;
                }

                if (string.IsNullOrWhiteSpace(_frameworkFailureSummary))
                    _frameworkFailureSummary = sanitizedSummary;

                if (boundedRollback != null)
                    _rollbackSummary = MergeRollbackSummary(_rollbackSummary, boundedRollback);

                UpsertIssueNoLock(
                    new(
                        RitsuDiagnosticSeverity.Error,
                        RitsuDiagnosticCategory.FrameworkLoadFailure,
                        RitsuDiagnosticConfidence.High,
                        true,
                        "framework_load_failure|" + NormalizeKeyPart(targetSignature ?? sanitizedSummary),
                        "FrameworkInit",
                        "RitsuLib initialization failed",
                        sanitizedSummary,
                        SanitizeOptional(suspectedModId, 128),
                        SanitizeOptional(suspectedModName, 128),
                        SanitizeOptional(assemblyName, 160),
                        SanitizeOptional(harmonyOwner, 160),
                        SanitizeOptional(targetSignature, MaxTargetSignatureChars),
                        SanitizeOptional(technicalDetails, MaxTechnicalDetailsChars)),
                    now);

                Interlocked.Increment(ref _registryRevision);
            }
        }

        internal static void UpdateRollbackSummary(PatchRollbackSummary summary)
        {
            ArgumentNullException.ThrowIfNull(summary);
            var bounded = BoundRollbackSummary(summary);
            if (bounded == null)
                return;

            lock (Sync)
            {
                _rollbackSummary = MergeRollbackSummary(_rollbackSummary, bounded);
                Interlocked.Increment(ref _registryRevision);
            }
        }

        internal static bool RecordIssue(RitsuDiagnosticRecordRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);
            var now = DateTimeOffset.UtcNow;

            lock (Sync)
            {
                var stored = UpsertIssueNoLock(request, now);

                if (request.Confidence == RitsuDiagnosticConfidence.High &&
                    !_isFrameworkHalted &&
                    !string.IsNullOrWhiteSpace(request.ToastTitle) &&
                    !string.IsNullOrWhiteSpace(request.ToastBody))
                {
                    var toastKey = string.IsNullOrWhiteSpace(request.ToastDedupKey)
                        ? request.DedupKey
                        : request.ToastDedupKey;
                    TryEnqueueToastNoLock(
                        toastKey,
                        request.Severity,
                        TruncateChars(SanitizeText(request.ToastTitle), MaxTitleChars),
                        TruncateChars(SanitizeText(request.ToastBody), MaxSummaryChars));
                }

                Interlocked.Increment(ref _registryRevision);
                return stored;
            }
        }

        internal static void UpsertLiveIssue(RitsuDiagnosticRecordRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);
            var now = DateTimeOffset.UtcNow;

            lock (Sync)
            {
                if (UpsertLiveIssueNoLock(request, now))
                    Interlocked.Increment(ref _registryRevision);
            }
        }

        internal static bool RemoveIssue(string dedupKey)
        {
            if (string.IsNullOrWhiteSpace(dedupKey))
                return false;

            var normalized = NormalizeKeyPart(dedupKey);
            lock (Sync)
            {
                DroppedLiveIssueKeys.Remove(normalized);
                if (!IssueIndexByDedupKey.TryGetValue(normalized, out var index))
                    return false;

                Issues.RemoveAt(index);
                RebuildIssueIndexNoLock();
                Interlocked.Increment(ref _registryRevision);
                return true;
            }
        }

        internal static void TryEnqueueHighConfidenceToast(
            string dedupKey,
            RitsuDiagnosticSeverity severity,
            string title,
            string body)
        {
            if (string.IsNullOrWhiteSpace(dedupKey) ||
                string.IsNullOrWhiteSpace(title) ||
                string.IsNullOrWhiteSpace(body))
                return;

            lock (Sync)
            {
                if (_isFrameworkHalted)
                    return;

                TryEnqueueToastNoLock(
                    dedupKey,
                    severity,
                    TruncateChars(SanitizeText(title), MaxTitleChars),
                    TruncateChars(SanitizeText(body), MaxSummaryChars));
            }
        }

        internal static void TryEnqueueFrameworkFailureToastOnce(
            string dedupKey,
            string title,
            string body)
        {
            if (string.IsNullOrWhiteSpace(dedupKey) ||
                string.IsNullOrWhiteSpace(title) ||
                string.IsNullOrWhiteSpace(body))
                return;

            lock (Sync)
            {
                TryEnqueueToastNoLock(
                    dedupKey,
                    RitsuDiagnosticSeverity.Error,
                    TruncateChars(SanitizeText(title), MaxTitleChars),
                    TruncateChars(SanitizeText(body), MaxSummaryChars),
                    allowWhenHalted: true);
            }
        }

        internal static void IncrementDroppedExceptionEvents(long count = 1)
        {
            if (count <= 0)
                return;

            Interlocked.Add(ref _droppedExceptionEvents, count);
            Interlocked.Increment(ref _registryRevision);
        }

        internal static bool TryPeekPendingToast(out RitsuPendingToastAlert alert)
        {
            lock (Sync)
            {
                if (_deliveredSessionToasts >= MaxSessionToasts || PendingToasts.First == null)
                {
                    alert = null!;
                    return false;
                }

                if (!_isFrameworkHalted)
                {
                    alert = PendingToasts.First.Value;
                    return true;
                }

                for (var node = PendingToasts.First; node != null; node = node.Next)
                {
                    if (!node.Value.AllowWhenHalted)
                        continue;

                    alert = node.Value;
                    return true;
                }

                alert = null!;
                return false;
            }
        }

        internal static void CompletePendingToast(long sequence, bool consumedSessionQuota)
        {
            lock (Sync)
            {
                for (var node = PendingToasts.First; node != null; node = node.Next)
                {
                    if (node.Value.Sequence != sequence)
                        continue;

                    PendingToasts.Remove(node);
                    break;
                }

                if (consumedSessionQuota)
                {
                    _deliveredSessionToasts++;
                    if (_deliveredSessionToasts >= MaxSessionToasts)
                        PendingToasts.Clear();
                }

                Interlocked.Increment(ref _toastRevision);
            }
        }

        internal static RitsuDiagnosticSnapshot GetSnapshot()
        {
            lock (Sync)
            {
                var errorCount = 0;
                var warningCount = 0;
                foreach (var issue in Issues)
                    switch (issue.Severity)
                    {
                        case RitsuDiagnosticSeverity.Error:
                            errorCount++;
                            break;
                        case RitsuDiagnosticSeverity.Warning:
                            warningCount++;
                            break;
                        case RitsuDiagnosticSeverity.Info:
                        default:
                            break;
                    }

                var ordered = Issues
                    .OrderByDescending(static issue => issue.Category == RitsuDiagnosticCategory.FrameworkLoadFailure)
                    .ThenByDescending(static issue => issue.IsPriorityRootError)
                    .ThenByDescending(static issue => issue.Severity)
                    .ThenByDescending(static issue => issue.LastSeenUtc)
                    .ThenByDescending(static issue => issue.Sequence)
                    .ToArray();

                return new(
                    Volatile.Read(ref _registryRevision),
                    Volatile.Read(ref _toastRevision),
                    _isFrameworkHalted,
                    _frameworkFailureSummary,
                    _rollbackSummary,
                    Issues.Count,
                    errorCount,
                    warningCount,
                    _droppedIssueCount,
                    Interlocked.Read(ref _droppedExceptionEvents),
                    ordered);
            }
        }

        internal static string BuildSanitizedReport(int maxUtf8Bytes = DefaultReportMaxUtf8Bytes)
        {
            var snapshot = GetSnapshot();
            var sb = new StringBuilder(6144);
            var hostText = Sts2HostVersion.ReleaseLabel ?? Sts2HostVersion.Numeric?.ToString() ?? "unknown";

            sb.Append("=== RitsuLib Runtime Diagnostics Report ===\n");
            sb.Append($"Generated (UTC): {DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture)}\n");
            sb.Append($"RitsuLib: v{Const.Version}\n");
            sb.Append($"Game: {hostText} (API compat baseline: {RitsuLibFramework.GetCompatBaselineExplanation()})\n");
            sb.Append(
                $"Runtime: {RuntimeInformation.FrameworkDescription} | {RuntimeInformation.OSDescription} ({RuntimeInformation.ProcessArchitecture}) | JIT={RuntimeFeature.IsDynamicCodeCompiled}, DynamicCode={RuntimeFeature.IsDynamicCodeSupported}\n");
            sb.Append($"Framework State: {(snapshot.IsFrameworkHalted ? "FAILED (Halted)" : "ACTIVE")}\n");
            if (!string.IsNullOrWhiteSpace(snapshot.FrameworkFailureSummary))
                sb.Append($"Failure Summary: {snapshot.FrameworkFailureSummary}\n");

            sb.Append(
                $"Issues: total={snapshot.TotalIssueCount}, frameworkErrors={snapshot.FrameworkErrorCount}, frameworkWarnings={snapshot.FrameworkWarningCount}, externalNotices={snapshot.ExternalNoticeCount}, droppedIssues={snapshot.DroppedIssueCount}, droppedExceptionEvents={snapshot.DroppedExceptionEvents}\n");
            sb.Append("Subsystems:\n");
            sb.Append($"  InliningGuard: {PatchInliningGuard.GetDiagnosticSummary()}\n");
            sb.Append($"  InliningProtection: {HarmonyInliningProtectionService.GetDiagnosticSummary()}\n");
            sb.Append($"  GenericPatchCompat: {HarmonyGenericPatchCompat.GetDiagnosticSummary()}\n");
            var capabilityLines = ModelCapabilityPatchAudit.BuildSummaryLines();
            if (capabilityLines.Count > 0)
                sb.Append($"  ModelCapabilities: {capabilityLines[0]}\n");

            if (snapshot.RollbackSummary is { } rollback)
            {
                sb.Append('\n');
                sb.Append("[Rollback Summary]\n");
                sb.Append(
                    $"Removed={rollback.RemovedTargets}, Failed={rollback.FailedTargets}, Uncertain={rollback.UncertainTargets}, RetainedDynamicLeases={rollback.RetainedDynamicLeases}\n");
                if (rollback.HasIncompleteOrUncertainRollback)
                    sb.Append(
                        "Advice: Rollback was incomplete or uncertain; restart the game after resolving conflicting mods.\n");

                var rollbackDetailsBudget = Math.Min(12 * 1024, Math.Max(0, maxUtf8Bytes / 3));
                var rollbackDetailsBytes = 0;
                var omittedRollbackDetails = 0;
                var entryBuilder = new StringBuilder(512);
                for (var i = 0; i < rollback.Details.Count; i++)
                {
                    var detail = rollback.Details[i];
                    entryBuilder.Clear();
                    entryBuilder.Append(
                        $"- [{detail.Area}] patch={detail.PatchId} | stage={detail.Stage} | rollback={detail.RollbackOutcome}\n");
                    entryBuilder.Append($"  Owner: {detail.Owner}\n");
                    if (!string.IsNullOrWhiteSpace(detail.TargetSignature))
                        entryBuilder.Append($"  Target: {detail.TargetSignature}\n");
                    if (!string.IsNullOrWhiteSpace(detail.ErrorSummary))
                        AppendIndentedBlock(entryBuilder, "  Error:", detail.ErrorSummary, "    ");

                    var entryText = entryBuilder.ToString();
                    var entryBytes = Encoding.UTF8.GetByteCount(entryText);
                    if (rollbackDetailsBytes + entryBytes > rollbackDetailsBudget)
                    {
                        omittedRollbackDetails = rollback.Details.Count - i;
                        break;
                    }

                    sb.Append(entryText);
                    rollbackDetailsBytes += entryBytes;
                }

                if (omittedRollbackDetails > 0)
                    sb.Append(
                        $"- ... ({omittedRollbackDetails} more rollback detail(s) omitted to preserve recorded issues)\n");
            }

            if (snapshot.Issues.Count > 0)
            {
                sb.Append('\n');
                sb.Append("[Recorded Issues]\n");
                for (var i = 0; i < snapshot.Issues.Count; i++)
                {
                    if (i > 0)
                        sb.Append('\n');

                    var issue = snapshot.Issues[i];
                    sb.Append(
                        $"- #{issue.Sequence} [{issue.Severity}/{issue.Category}/{issue.Confidence}] x{issue.Count} ({issue.Source}) {issue.Title}\n");
                    if (!string.IsNullOrWhiteSpace(issue.Summary) &&
                        !string.Equals(issue.Summary.Trim(), issue.Title.Trim(), StringComparison.Ordinal))
                        sb.Append($"  Summary: {issue.Summary}\n");

                    if (!string.IsNullOrWhiteSpace(issue.SuspectedModName) ||
                        !string.IsNullOrWhiteSpace(issue.SuspectedModId))
                    {
                        var modName = issue.SuspectedModName ?? issue.SuspectedModId!;
                        var modIdPart = !string.IsNullOrWhiteSpace(issue.SuspectedModId) &&
                                        !string.Equals(issue.SuspectedModId, modName,
                                            StringComparison.OrdinalIgnoreCase)
                            ? $"id={issue.SuspectedModId}, "
                            : string.Empty;
                        sb.Append(
                            $"  Suspected Mod: {modName} ({modIdPart}assembly={issue.AssemblyName ?? "unknown"}, owner={issue.HarmonyOwner ?? "none"})\n");
                    }
                    else if (!string.IsNullOrWhiteSpace(issue.AssemblyName) ||
                             !string.IsNullOrWhiteSpace(issue.HarmonyOwner))
                    {
                        sb.Append(
                            $"  Origin Hint: assembly={issue.AssemblyName ?? "unknown"}, owner={issue.HarmonyOwner ?? "none"}\n");
                    }

                    if (!string.IsNullOrWhiteSpace(issue.TargetSignature))
                        sb.Append($"  Target: {issue.TargetSignature}\n");

                    if (!string.IsNullOrWhiteSpace(issue.TechnicalDetails) &&
                        !string.Equals(issue.TechnicalDetails.Trim(), issue.Summary.Trim(), StringComparison.Ordinal) &&
                        !string.Equals(issue.TechnicalDetails.Trim(), issue.TargetSignature?.Trim(),
                            StringComparison.Ordinal))
                        AppendIndentedBlock(sb, "  Details:", issue.TechnicalDetails, "    ");
                }
            }

            return TruncateUtf8ScalarSafe(SanitizeText(sb.ToString()), maxUtf8Bytes);

            static void AppendIndentedBlock(StringBuilder builder, string heading, string text, string indent)
            {
                var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Trim();
                if (!normalized.Contains('\n'))
                {
                    builder.Append($"{heading} {normalized}\n");
                    return;
                }

                builder.Append($"{heading}\n");
                foreach (var line in normalized.Split('\n'))
                    builder.Append(string.IsNullOrWhiteSpace(line) ? "\n" : $"{indent}{line}\n");
            }
        }

        internal static string SanitizeText(string? text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            var sanitized = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
            sanitized = ReplacePathPrefix(sanitized, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "<USER>");
            sanitized = ReplacePathPrefix(sanitized,
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "<APPDATA>");
            sanitized = ReplacePathPrefix(sanitized,
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "<LOCALAPPDATA>");

            var userName = Environment.UserName;
            if (!string.IsNullOrWhiteSpace(userName) && userName.Length >= 3)
            {
                sanitized = sanitized.Replace(@"\Users\" + userName + @"\", @"\Users\<USER>\",
                    StringComparison.OrdinalIgnoreCase);
                sanitized = sanitized.Replace("/Users/" + userName + "/", "/Users/<USER>/",
                    StringComparison.OrdinalIgnoreCase);
                sanitized = sanitized.Replace("/home/" + userName + "/", "/home/<USER>/",
                    StringComparison.OrdinalIgnoreCase);
            }

            return sanitized;
        }

        internal static string TruncateUtf8ScalarSafe(string text, int maxUtf8Bytes)
        {
            if (maxUtf8Bytes <= 0 || string.IsNullOrEmpty(text))
                return string.Empty;

            if (Encoding.UTF8.GetByteCount(text) <= maxUtf8Bytes)
                return text;

            const string suffix = "\n...[truncated]";
            var suffixBytes = Encoding.UTF8.GetByteCount(suffix);
            var budget = maxUtf8Bytes > suffixBytes ? maxUtf8Bytes - suffixBytes : maxUtf8Bytes;
            var appendSuffix = maxUtf8Bytes > suffixBytes;

            var charCount = 0;
            var byteCount = 0;
            while (charCount < text.Length)
            {
                var step = char.IsHighSurrogate(text[charCount]) &&
                           charCount + 1 < text.Length &&
                           char.IsLowSurrogate(text[charCount + 1])
                    ? 2
                    : 1;

                var runeBytes = Encoding.UTF8.GetByteCount(text.AsSpan(charCount, step));
                if (byteCount + runeBytes > budget)
                    break;

                byteCount += runeBytes;
                charCount += step;
            }

            var prefix = text[..charCount];
            return appendSuffix ? prefix + suffix : prefix;
        }

        internal static void ResetForTesting()
        {
            lock (Sync)
            {
                Issues.Clear();
                IssueIndexByDedupKey.Clear();
                DroppedLiveIssueKeys.Clear();
                PendingToasts.Clear();
                ToastDedupOrder.Clear();
                ToastDedupSet.Clear();
                _nextIssueSequence = 0;
                _nextToastSequence = 0;
                _isFrameworkHalted = false;
                _frameworkFailureSummary = null;
                _rollbackSummary = null;
                _droppedIssueCount = 0;
                Interlocked.Exchange(ref _droppedExceptionEvents, 0);
                _deliveredSessionToasts = 0;
                Interlocked.Increment(ref _registryRevision);
                Interlocked.Increment(ref _toastRevision);
            }
        }

        private static bool UpsertIssueNoLock(
            RitsuDiagnosticRecordRequest request,
            DateTimeOffset now,
            bool isLive = false)
        {
            var dedupKey = NormalizeKeyPart(request.DedupKey);
            var title = TruncateChars(SanitizeText(request.Title), MaxTitleChars);
            var summary = TruncateChars(SanitizeText(request.Summary), MaxSummaryChars);
            var suspectedModId = SanitizeOptional(request.SuspectedModId, 128);
            var suspectedModName = SanitizeOptional(request.SuspectedModName, 128);
            var assemblyName = SanitizeOptional(request.AssemblyName, 160);
            var harmonyOwner = SanitizeOptional(request.HarmonyOwner, 160);
            var targetSignature = SanitizeOptional(request.TargetSignature, MaxTargetSignatureChars);
            var technicalDetails = SanitizeOptional(request.TechnicalDetails, MaxTechnicalDetailsChars);

            if (IssueIndexByDedupKey.TryGetValue(dedupKey, out var existingIndex))
            {
                var existing = Issues[existingIndex];
                var incomingHasAttribution =
                    !string.IsNullOrWhiteSpace(suspectedModId) ||
                    !string.IsNullOrWhiteSpace(suspectedModName) ||
                    !string.IsNullOrWhiteSpace(assemblyName) ||
                    !string.IsNullOrWhiteSpace(harmonyOwner);
                var existingHasAttribution =
                    !string.IsNullOrWhiteSpace(existing.SuspectedModId) ||
                    !string.IsNullOrWhiteSpace(existing.SuspectedModName) ||
                    !string.IsNullOrWhiteSpace(existing.AssemblyName) ||
                    !string.IsNullOrWhiteSpace(existing.HarmonyOwner);
                var upgradeAttribution =
                    incomingHasAttribution &&
                    (request.Confidence > existing.Confidence ||
                     (!existingHasAttribution && request.Confidence >= existing.Confidence));
                var refreshFromLatest =
                    upgradeAttribution ||
                    (request.Category == RitsuDiagnosticCategory.ModLoadFailure &&
                     request.Confidence >= existing.Confidence);
                var updatedTitle =
                    (refreshFromLatest && !string.IsNullOrWhiteSpace(title)) ||
                    string.IsNullOrWhiteSpace(existing.Title)
                        ? title
                        : existing.Title;
                var updatedSummary =
                    (refreshFromLatest && !string.IsNullOrWhiteSpace(summary)) ||
                    string.IsNullOrWhiteSpace(existing.Summary)
                        ? summary
                        : existing.Summary;
                var updatedDetails =
                    refreshFromLatest && !string.IsNullOrWhiteSpace(technicalDetails)
                        ? technicalDetails
                        : request.Confidence >= existing.Confidence
                            ? ChooseRicherDetails(existing.TechnicalDetails, technicalDetails)
                            : existing.TechnicalDetails;

                Issues[existingIndex] = existing with
                {
                    LastSeenUtc = now,
                    Count = existing.Count < int.MaxValue ? existing.Count + 1 : int.MaxValue,
                    Severity = request.Severity > existing.Severity ? request.Severity : existing.Severity,
                    Confidence = request.Confidence > existing.Confidence ? request.Confidence : existing.Confidence,
                    IsPriorityRootError = existing.IsPriorityRootError || request.IsPriorityRootError,
                    Title = updatedTitle,
                    Summary = updatedSummary,
                    SuspectedModId = upgradeAttribution ? suspectedModId : existing.SuspectedModId,
                    SuspectedModName = upgradeAttribution ? suspectedModName : existing.SuspectedModName,
                    AssemblyName = upgradeAttribution ? assemblyName : existing.AssemblyName,
                    HarmonyOwner = upgradeAttribution ? harmonyOwner : existing.HarmonyOwner,
                    TargetSignature = upgradeAttribution
                        ? targetSignature ?? existing.TargetSignature
                        : existing.TargetSignature ?? targetSignature,
                    TechnicalDetails = updatedDetails,
                    Ownership = request.Ownership != RitsuDiagnosticOwnership.Auto
                        ? request.Ownership
                        : existing.Ownership,
                };
                return true;
            }

            if (Issues.Count >= MaxIssues && !TryEvictOneIssueNoLock(request, requireStrictlyHigherScore: isLive))
            {
                if (!isLive || DroppedLiveIssueKeys.Add(dedupKey))
                    _droppedIssueCount++;
                return false;
            }

            var sequence = ++_nextIssueSequence;
            var issue = new RitsuDiagnosticIssue(
                sequence,
                now,
                now,
                1,
                request.Severity,
                request.Category,
                request.Confidence,
                request.IsPriorityRootError,
                dedupKey,
                TruncateChars(request.Source, 64),
                title,
                summary,
                suspectedModId,
                suspectedModName,
                assemblyName,
                harmonyOwner,
                targetSignature,
                technicalDetails,
                request.Ownership);

            DroppedLiveIssueKeys.Remove(dedupKey);
            IssueIndexByDedupKey[dedupKey] = Issues.Count;
            Issues.Add(issue);
            return true;
        }

        private static bool UpsertLiveIssueNoLock(RitsuDiagnosticRecordRequest request, DateTimeOffset now)
        {
            var dedupKey = NormalizeKeyPart(request.DedupKey);
            var title = TruncateChars(SanitizeText(request.Title), MaxTitleChars);
            var summary = TruncateChars(SanitizeText(request.Summary), MaxSummaryChars);
            var suspectedModId = SanitizeOptional(request.SuspectedModId, 128);
            var suspectedModName = SanitizeOptional(request.SuspectedModName, 128);
            var assemblyName = SanitizeOptional(request.AssemblyName, 160);
            var harmonyOwner = SanitizeOptional(request.HarmonyOwner, 160);
            var targetSignature = SanitizeOptional(request.TargetSignature, MaxTargetSignatureChars);
            var technicalDetails = SanitizeOptional(request.TechnicalDetails, MaxTechnicalDetailsChars);

            if (IssueIndexByDedupKey.TryGetValue(dedupKey, out var existingIndex))
            {
                var existing = Issues[existingIndex];
                if (existing.Severity == request.Severity &&
                    existing.Category == request.Category &&
                    existing.Confidence == request.Confidence &&
                    existing.IsPriorityRootError == request.IsPriorityRootError &&
                    string.Equals(existing.Title, title, StringComparison.Ordinal) &&
                    string.Equals(existing.Summary, summary, StringComparison.Ordinal) &&
                    string.Equals(existing.SuspectedModId, suspectedModId, StringComparison.Ordinal) &&
                    string.Equals(existing.SuspectedModName, suspectedModName, StringComparison.Ordinal) &&
                    string.Equals(existing.AssemblyName, assemblyName, StringComparison.Ordinal) &&
                    string.Equals(existing.HarmonyOwner, harmonyOwner, StringComparison.Ordinal) &&
                    string.Equals(existing.TargetSignature, targetSignature, StringComparison.Ordinal) &&
                    string.Equals(existing.TechnicalDetails, technicalDetails, StringComparison.Ordinal) &&
                    existing.Ownership == request.Ownership)
                    return false;

                Issues[existingIndex] = existing with
                {
                    LastSeenUtc = now,
                    Severity = request.Severity,
                    Category = request.Category,
                    Confidence = request.Confidence,
                    IsPriorityRootError = request.IsPriorityRootError,
                    Title = title,
                    Summary = summary,
                    SuspectedModId = suspectedModId,
                    SuspectedModName = suspectedModName,
                    AssemblyName = assemblyName,
                    HarmonyOwner = harmonyOwner,
                    TargetSignature = targetSignature,
                    TechnicalDetails = technicalDetails,
                    Ownership = request.Ownership,
                };
                return true;
            }

            return UpsertIssueNoLock(request, now, isLive: true);
        }

        private static bool TryEvictOneIssueNoLock(
            RitsuDiagnosticRecordRequest incoming,
            bool requireStrictlyHigherScore = false)
        {
            var victimIndex = -1;
            var victimScore = int.MaxValue;

            for (var i = 0; i < Issues.Count; i++)
            {
                var candidate = Issues[i];
                if (IsProtectedIssue(candidate))
                    continue;

                var score = GetRetentionScore(candidate);
                if (score < victimScore)
                {
                    victimScore = score;
                    victimIndex = i;
                }
            }

            if (victimIndex < 0)
                return false;

            var incomingScore = incoming.Category == RitsuDiagnosticCategory.FrameworkLoadFailure ||
                                incoming.IsPriorityRootError
                ? int.MaxValue
                : (int)incoming.Severity * 10 + (int)incoming.Confidence;

            if (requireStrictlyHigherScore ? incomingScore <= victimScore : incomingScore < victimScore)
                return false;

            Issues.RemoveAt(victimIndex);
            RebuildIssueIndexNoLock();
            return true;
        }

        private static bool IsProtectedIssue(RitsuDiagnosticIssue issue)
        {
            return issue.Category == RitsuDiagnosticCategory.FrameworkLoadFailure ||
                   issue.IsPriorityRootError;
        }

        private static int GetRetentionScore(RitsuDiagnosticIssue issue)
        {
            return (int)issue.Severity * 10 + (int)issue.Confidence;
        }

        private static void RebuildIssueIndexNoLock()
        {
            IssueIndexByDedupKey.Clear();
            for (var i = 0; i < Issues.Count; i++)
                IssueIndexByDedupKey[Issues[i].DedupKey] = i;
        }

        private static void TryEnqueueToastNoLock(
            string dedupKey,
            RitsuDiagnosticSeverity severity,
            string title,
            string body,
            bool allowWhenHalted = false)
        {
            if (_deliveredSessionToasts >= MaxSessionToasts)
                return;

            var normalizedKey = NormalizeKeyPart(dedupKey);
            if (ToastDedupSet.Contains(normalizedKey))
                return;

            if (PendingToasts.Count >= MaxPendingToasts)
            {
                if (severity != RitsuDiagnosticSeverity.Error)
                    return;

                var dropped = false;
                for (var node = PendingToasts.Last; node != null; node = node.Previous)
                {
                    if (node.Value.Severity >= severity)
                        continue;

                    PendingToasts.Remove(node);
                    dropped = true;
                    break;
                }

                if (!dropped)
                    return;
            }

            if (ToastDedupOrder.Count >= MaxToastDedupHistory)
            {
                var evictedKey = ToastDedupOrder.Dequeue();
                ToastDedupSet.Remove(evictedKey);
            }

            ToastDedupOrder.Enqueue(normalizedKey);
            ToastDedupSet.Add(normalizedKey);

            var alert = new RitsuPendingToastAlert(++_nextToastSequence, normalizedKey, severity, title, body,
                allowWhenHalted);
            if (severity == RitsuDiagnosticSeverity.Error)
                PendingToasts.AddFirst(alert);
            else
                PendingToasts.AddLast(alert);

            Interlocked.Increment(ref _toastRevision);
        }

        private static PatchRollbackSummary? BoundRollbackSummary(PatchRollbackSummary? summary)
        {
            if (summary == null)
                return null;

            var details = new List<PatchFailureDetail>(Math.Min(summary.Details.Count, MaxRollbackDetails));
            for (var i = 0; i < summary.Details.Count && details.Count < MaxRollbackDetails; i++)
            {
                var detail = summary.Details[i];
                details.Add(new(
                    TruncateChars(SanitizeText(detail.Area), 80),
                    TruncateChars(SanitizeText(detail.Owner), 128),
                    TruncateChars(SanitizeText(detail.TargetSignature), MaxTargetSignatureChars),
                    TruncateChars(SanitizeText(detail.PatchId), 128),
                    TruncateChars(SanitizeText(detail.Stage), 64),
                    detail.RollbackOutcome,
                    TruncateChars(SanitizeText(detail.ErrorSummary), MaxRollbackErrorChars)));
            }

            return new(
                summary.RemovedTargets,
                summary.FailedTargets,
                summary.UncertainTargets,
                summary.RetainedDynamicLeases,
                details);
        }

        private static PatchRollbackSummary MergeRollbackSummary(
            PatchRollbackSummary? existing,
            PatchRollbackSummary incoming)
        {
            if (existing == null)
                return incoming;

            var mergedDetails = new List<PatchFailureDetail>(MaxRollbackDetails);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            AppendUnique(existing.Details);
            AppendUnique(incoming.Details);

            return new(
                existing.RemovedTargets + incoming.RemovedTargets,
                existing.FailedTargets + incoming.FailedTargets,
                existing.UncertainTargets + incoming.UncertainTargets,
                existing.RetainedDynamicLeases + incoming.RetainedDynamicLeases,
                mergedDetails);

            void AppendUnique(IReadOnlyList<PatchFailureDetail> source)
            {
                foreach (var detail in source)
                {
                    if (mergedDetails.Count >= MaxRollbackDetails)
                        break;

                    var key =
                        $"{detail.Area}|{detail.PatchId}|{detail.TargetSignature}|{detail.Stage}|{detail.RollbackOutcome}";
                    if (seen.Add(key))
                        mergedDetails.Add(detail);
                }
            }
        }

        private static string? ChooseRicherDetails(string? existing, string? incoming)
        {
            if (string.IsNullOrWhiteSpace(existing))
                return incoming;
            if (string.IsNullOrWhiteSpace(incoming))
                return existing;

            return incoming.Length > existing.Length ? incoming : existing;
        }

        private static string? SanitizeOptional(string? text, int maxChars)
        {
            if (string.IsNullOrWhiteSpace(text))
                return null;

            return TruncateChars(SanitizeText(text.Trim()), maxChars);
        }

        private static string NormalizeKeyPart(string? key)
        {
            if (string.IsNullOrWhiteSpace(key))
                return "unknown";

            var trimmed = key.Trim();
            if (trimmed.Length <= 256)
                return trimmed;

            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(trimmed)))[..16];
            var cut = 239;
            if (char.IsHighSurrogate(trimmed[cut - 1]))
                cut--;
            return $"{trimmed[..cut]}#{hash}";
        }

        private static string TruncateChars(string text, int maxChars)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= maxChars)
                return text;

            if (maxChars <= 3)
                return text[..maxChars];

            var cut = maxChars - 3;
            if (char.IsHighSurrogate(text[cut - 1]))
                cut--;

            return text[..cut] + "...";
        }

        private static string ReplacePathPrefix(string input, string? prefix, string replacement)
        {
            if (string.IsNullOrWhiteSpace(prefix) || prefix.Length < 3)
                return input;

            var normalized = prefix.TrimEnd('\\', '/');
            if (normalized.Length < 3)
                return input;

            var result = input.Replace(normalized, replacement, StringComparison.OrdinalIgnoreCase);
            var forward = normalized.Replace('\\', '/');
            if (!string.Equals(forward, normalized, StringComparison.Ordinal))
                result = result.Replace(forward, replacement, StringComparison.OrdinalIgnoreCase);

            return result;
        }
    }
}

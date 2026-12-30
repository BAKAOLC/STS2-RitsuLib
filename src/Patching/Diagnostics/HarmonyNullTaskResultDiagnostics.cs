using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Text;
using HarmonyLib;
using STS2RitsuLib.Compat;
using STS2RitsuLib.Diagnostics;
using STS2RitsuLib.Patching.Inlining;

namespace STS2RitsuLib.Patching.Diagnostics
{
    internal sealed class HarmonyNullTaskResultException(
        string paramName,
        string message,
        RuntimeExceptionAttributionReport attributionReport,
        bool alreadyRecordedInDiagnostics)
        : ArgumentNullException(paramName, message)
    {
        internal RuntimeExceptionAttributionReport AttributionReport { get; } = attributionReport;
        internal bool AlreadyRecordedInDiagnostics { get; } = alreadyRecordedInDiagnostics;
    }

    internal enum NullTaskSuspectTier
    {
        SkippingPrefixWithoutWritableResult = 1,
        ResultModifyingPatch = 2,
        SecondaryPatch = 3,
    }

    internal sealed record NullTaskSuspectEntry(
        NullTaskSuspectTier Tier,
        PatchEntrySnapshot Entry,
        string Reason);

    internal sealed record NullTaskAttributionAnalysis(
        string TargetSignature,
        string ShortTargetName,
        RitsuDiagnosticConfidence Confidence,
        RitsuDiagnosticOwnership Ownership,
        string? SuspectedModId,
        string? SuspectedModName,
        string? SuspectedAssemblyName,
        string? SuspectedHarmonyOwner,
        string Summary,
        string ExceptionMessage,
        string TechnicalDetails,
        string WrapperExpansionText);

    /// <summary>
    ///     <para xml:lang="en">
    ///         Detects null <see cref="Task" /> return values reaching async Harmony postfix wrappers, attributes
    ///         candidate external patches on the wrapped target method, records external diagnostics, and throws
    ///         without masking the failure.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         检测传入异步 Harmony 后置包装器的空 <see cref="Task" /> 返回值，对目标方法上的外部补丁执行归因分析，
    ///         记录外部诊断信息，并在不兜底掩盖故障的前提下抛出异常。
    ///     </para>
    /// </summary>
    internal static class HarmonyNullTaskResultDiagnostics
    {
        private const int MaxStackFramesToInspect = 24;
        private const int MaxLoggedKeys = 128;

        private static readonly ConcurrentDictionary<string, int> LoggedCounts = new(StringComparer.Ordinal);
        private static int _loggedKeyCount;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static void ThrowIfNull(
            [NotNull] Task? originalTask,
            [CallerArgumentExpression(nameof(originalTask))]
            string? paramName = null,
            MethodBase? originalMethod = null,
            MethodBase? callerPatchMethod = null)
        {
            if (originalTask == null)
                ThrowForNullTask(paramName ?? nameof(originalTask), originalMethod, callerPatchMethod);
        }

        internal static NullTaskAttributionAnalysis AnalyzeTargetSnapshot(
            MethodBase original,
            TargetPatchSnapshot snapshot,
            MethodBase? currentPostfixMethod = null)
        {
            ArgumentNullException.ThrowIfNull(original);
            ArgumentNullException.ThrowIfNull(snapshot);

            var targetSignature = snapshot.TargetSignature;
            var shortTargetName = FormatShortMethodName(original);
            var targetReturnType = original is MethodInfo mi ? mi.ReturnType : typeof(void);
            var currentPostfixEntry = FindMatchingEntry(snapshot.Entries, currentPostfixMethod);
            var currentPostfixSignature = currentPostfixEntry?.MethodSignature ??
                                          (currentPostfixMethod != null
                                              ? HarmonyPatchDiagnostics.FormatMethodSignature(currentPostfixMethod)
                                              : null);

            var tier1 = new List<NullTaskSuspectEntry>();
            var tier2 = new List<NullTaskSuspectEntry>();
            var tier3 = new List<NullTaskSuspectEntry>();

            foreach (var entry in snapshot.Entries)
            {
                if (IsSameEntry(entry, currentPostfixEntry) || IsRitsuLibOrInfrastructureEntry(entry))
                    continue;

                ClassifyExternalEntry(
                    entry,
                    currentPostfixEntry,
                    targetReturnType,
                    tier1,
                    tier2,
                    tier3);
            }

            var allSuspects = new List<NullTaskSuspectEntry>(tier1.Count + tier2.Count + tier3.Count);
            allSuspects.AddRange(tier1);
            allSuspects.AddRange(tier2);
            allSuspects.AddRange(tier3);

            var primarySuspects = tier1.Count > 0
                ? tier1
                : tier2.Count > 0
                    ? tier2
                    : tier3;

            ExtractAttribution(
                primarySuspects,
                out var suspectedModId,
                out var suspectedModName,
                out var suspectedAssemblyName,
                out var suspectedHarmonyOwner,
                out var hasSoleDistinctMod);

            var hasExternalSuspect = allSuspects.Count > 0;
            var ownership = hasExternalSuspect
                ? RitsuDiagnosticOwnership.External
                : RitsuDiagnosticOwnership.Auto;

            var confidence = DetermineConfidence(
                snapshot.IsComplete,
                tier1.Count,
                tier2.Count,
                tier3.Count,
                hasSoleDistinctMod);

            var modDisplay = FormatModDisplay(
                suspectedModId,
                suspectedModName,
                suspectedAssemblyName,
                suspectedHarmonyOwner);
            var primarySummaryText = FormatSuspectListShort(primarySuspects);
            var callerLabel = currentPostfixSignature ?? "RitsuLib async postfix wrapper";

            string summary;
            string exceptionMessage;
            if (primarySuspects.Count > 0)
            {
                var suspectLabel = string.IsNullOrWhiteSpace(modDisplay) ? primarySummaryText : modDisplay;
                summary =
                    $"Async Harmony target '{shortTargetName}' produced a null Task (suspected {suspectLabel}: {primarySummaryText}).";
                exceptionMessage =
                    $"Harmony-patched async method '{targetSignature}' returned a null Task before '{callerLabel}' could wrap it. " +
                    $"Suspected external patch(es): {primarySummaryText}.";
            }
            else
            {
                summary =
                    $"Async Harmony target '{shortTargetName}' produced a null Task (no external Harmony patch suspects found on this target).";
                exceptionMessage =
                    $"Harmony-patched async method '{targetSignature}' returned a null Task before '{callerLabel}' could wrap it " +
                    "(no external Harmony patch suspects were found on this target).";
            }

            var wrapperExpansion = BuildWrapperExpansionText(snapshot, currentPostfixSignature);
            var technicalDetails = BuildTechnicalDetails(
                targetSignature,
                currentPostfixSignature,
                allSuspects,
                snapshot);

            return new(
                targetSignature,
                shortTargetName,
                confidence,
                ownership,
                suspectedModId,
                suspectedModName,
                suspectedAssemblyName,
                suspectedHarmonyOwner,
                summary,
                exceptionMessage,
                technicalDetails,
                wrapperExpansion);
        }

        [DoesNotReturn]
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ThrowForNullTask(
            string paramName,
            MethodBase? explicitOriginalMethod,
            MethodBase? explicitCallerPatchMethod)
        {
            var originalMethod = explicitOriginalMethod;
            var currentPostfixMethod = explicitCallerPatchMethod;

            if (originalMethod == null)
                ResolveCallerContextFromStack(out originalMethod, ref currentPostfixMethod);

            if (originalMethod == null)
                throw new ArgumentNullException(paramName);

            HarmonyNullTaskResultException exception;
            try
            {
                var modSnapshot = ResolveModAttributionSnapshot();
                var patchSnapshot = HarmonyPatchDiagnostics.InspectTargetPatches(originalMethod, modSnapshot);
                var analysis = AnalyzeTargetSnapshot(originalMethod, patchSnapshot, currentPostfixMethod);
                var recorded = RecordDiagnosticAndLog(analysis);
                var attributionReport = new RuntimeExceptionAttributionReport(
                    typeof(HarmonyNullTaskResultException).FullName ?? nameof(HarmonyNullTaskResultException),
                    analysis.ExceptionMessage,
                    analysis.Confidence,
                    analysis.Confidence == RitsuDiagnosticConfidence.High,
                    analysis.SuspectedModId,
                    analysis.SuspectedModName,
                    analysis.SuspectedAssemblyName,
                    analysis.SuspectedHarmonyOwner,
                    analysis.TargetSignature,
                    [analysis.WrapperExpansionText]);

                exception = new(paramName, analysis.ExceptionMessage, attributionReport, recorded);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                var targetSig = HarmonyPatchDiagnostics.FormatMethodSignature(originalMethod);
                var fallbackMsg =
                    $"Harmony-patched async method '{targetSig}' returned a null Task " +
                    $"(diagnostic inspection failed: {ex.GetType().Name}: {ex.Message}).";
                var fallbackReport = new RuntimeExceptionAttributionReport(
                    typeof(HarmonyNullTaskResultException).FullName ?? nameof(HarmonyNullTaskResultException),
                    fallbackMsg,
                    RitsuDiagnosticConfidence.Low,
                    false,
                    null,
                    null,
                    null,
                    null,
                    targetSig,
                    []);
                exception = new(paramName, fallbackMsg, fallbackReport, false);
            }

            throw exception;
        }

        private static Sts2ModAttributionSnapshot ResolveModAttributionSnapshot()
        {
            var cached = RuntimeExceptionDiagnostics.GetModAttributionSnapshot();
            if (cached.CandidatesByAssemblyName.Count > 0 || cached.FailedMods.Count > 0)
                return cached;

            try
            {
                return Sts2ModManagerCompat.CaptureModAttributionSnapshot();
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                _ = ex;
                return cached;
            }
        }

        private static bool RecordDiagnosticAndLog(NullTaskAttributionAnalysis analysis)
        {
            var suspectKey = analysis.SuspectedModId ??
                             analysis.SuspectedAssemblyName ??
                             analysis.SuspectedHarmonyOwner ??
                             "unknown";
            var dedupKey = $"null_task_result|{analysis.TargetSignature}|{suspectKey}";
            var modDisplay = FormatModDisplay(
                analysis.SuspectedModId,
                analysis.SuspectedModName,
                analysis.SuspectedAssemblyName,
                analysis.SuspectedHarmonyOwner);

            var title = string.IsNullOrWhiteSpace(modDisplay)
                ? $"{analysis.ShortTargetName} returned null Task"
                : $"{analysis.ShortTargetName} returned null Task ({modDisplay})";

            string? toastDedupKey = null;
            string? toastTitle = null;
            string? toastBody = null;
            if (analysis is
                {
                    Confidence: RitsuDiagnosticConfidence.High,
                    Ownership: RitsuDiagnosticOwnership.External,
                } &&
                !string.IsNullOrWhiteSpace(modDisplay))
            {
                toastDedupKey = dedupKey;
                toastTitle = "Incompatible Mod Patch (Null Task)";
                toastBody =
                    $"{modDisplay} skipped or nulled async method {analysis.ShortTargetName} without returning a Task.";
            }

            RitsuDiagnosticStore.RecordIssue(new(
                RitsuDiagnosticSeverity.Error,
                RitsuDiagnosticCategory.PatchConflict,
                analysis.Confidence,
                false,
                dedupKey,
                "HarmonyNullTaskGuard",
                title,
                analysis.Summary,
                analysis.SuspectedModId,
                analysis.SuspectedModName,
                analysis.SuspectedAssemblyName,
                analysis.SuspectedHarmonyOwner,
                analysis.TargetSignature,
                analysis.TechnicalDetails,
                toastDedupKey,
                toastTitle,
                toastBody,
                analysis.Ownership));

            if (ShouldLogOccurrence(dedupKey, out var occurrenceCount))
                try
                {
                    var suffix = occurrenceCount > 1 ? $" (occurrence #{occurrenceCount})" : string.Empty;
                    RitsuLibFramework.Logger.Warn(
                        $"[Diagnostics] Null Task returned by patched async method '{analysis.ShortTargetName}'{suffix}:{Environment.NewLine}" +
                        analysis.TechnicalDetails);
                }
                catch
                {
                    // Never propagate logging failures from null-Task diagnostic reporting.
                }

            return true;
        }

        private static bool ShouldLogOccurrence(string dedupKey, out int occurrenceCount)
        {
            if (LoggedCounts.ContainsKey(dedupKey))
            {
                occurrenceCount = LoggedCounts.AddOrUpdate(
                    dedupKey,
                    1,
                    static (_, current) => current < int.MaxValue ? current + 1 : int.MaxValue);
                return occurrenceCount is 10 or 50 or 250;
            }

            if (Interlocked.Increment(ref _loggedKeyCount) > MaxLoggedKeys)
            {
                Interlocked.Decrement(ref _loggedKeyCount);
                occurrenceCount = 0;
                return false;
            }

            if (LoggedCounts.TryAdd(dedupKey, 1))
            {
                occurrenceCount = 1;
                return true;
            }

            Interlocked.Decrement(ref _loggedKeyCount);
            occurrenceCount = LoggedCounts.AddOrUpdate(
                dedupKey,
                1,
                static (_, current) => current < int.MaxValue ? current + 1 : int.MaxValue);
            return occurrenceCount is 10 or 50 or 250;
        }

        private static void ResolveCallerContextFromStack(
            out MethodBase? originalMethod,
            ref MethodBase? currentPostfixMethod)
        {
            originalMethod = null;
            StackFrame[] frames;
            try
            {
                frames = new StackTrace(1, false).GetFrames();
            }
            catch
            {
                return;
            }

            var seenNonWrapperMethods = new List<MethodBase>(8);
            var limit = Math.Min(frames.Length, MaxStackFramesToInspect);
            for (var i = 0; i < limit; i++)
            {
                var frame = frames[i];
                MethodBase? method;
                try
                {
                    method = frame.GetMethod();
                }
                catch
                {
                    continue;
                }

                if (method == null)
                    continue;

                var resolvedOriginal = TryResolveHarmonyWrapperOriginal(frame, method);
                if (resolvedOriginal != null)
                {
                    originalMethod = resolvedOriginal;
                    currentPostfixMethod ??= FindPostfixMethodInSeenFrames(resolvedOriginal, seenNonWrapperMethods);
                    return;
                }

                seenNonWrapperMethods.Add(method);
            }
        }

        private static MethodBase? FindPostfixMethodInSeenFrames(
            MethodBase original,
            List<MethodBase> seenNonWrapperMethods)
        {
            if (seenNonWrapperMethods.Count == 0)
                return null;

            Patches? patchInfo;
            try
            {
                patchInfo = Harmony.GetPatchInfo(original);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return null;
            }

            if (patchInfo?.Postfixes is not { Count: > 0 } postfixes)
                return null;

            for (var i = seenNonWrapperMethods.Count - 1; i >= 0; i--)
            {
                var seen = seenNonWrapperMethods[i];
                foreach (var patch in postfixes)
                {
                    MethodInfo? patchMethod;
                    try
                    {
                        patchMethod = patch.PatchMethod;
                    }
                    catch
                    {
                        continue;
                    }

                    if (patchMethod != null && IsSameMethod(patchMethod, seen))
                        return patchMethod;
                }
            }

            return null;
        }

        private static void ClassifyExternalEntry(
            PatchEntrySnapshot entry,
            PatchEntrySnapshot? currentPostfixEntry,
            Type targetReturnType,
            List<NullTaskSuspectEntry> tier1,
            List<NullTaskSuspectEntry> tier2,
            List<NullTaskSuspectEntry> tier3)
        {
            switch (entry.Kind)
            {
                case HarmonyPatchKind.Finalizer:
                case HarmonyPatchKind.InnerPrefix:
                case HarmonyPatchKind.InnerPostfix:
                    return;

                case HarmonyPatchKind.Transpiler:
                    tier3.Add(new(
                        NullTaskSuspectTier.SecondaryPatch,
                        entry,
                        "external Transpiler may have altered return paths to yield null"));
                    return;

                case HarmonyPatchKind.Prefix:
                case HarmonyPatchKind.Postfix:
                    if (entry.PatchMethod == null || entry.IsLikelyFactory)
                    {
                        tier3.Add(new(
                            NullTaskSuspectTier.SecondaryPatch,
                            entry,
                            $"external {entry.Kind} metadata is unreadable or factory-generated"));
                        return;
                    }

                    if (entry.Kind == HarmonyPatchKind.Prefix)
                    {
                        if (entry.PatchMethod.ReturnType != typeof(bool))
                            return;

                        if (!CanWriteResultParameter(entry))
                        {
                            var reason = entry.UsesResultParameter
                                ? "bool Prefix declares __result by value instead of ref __result (returning false leaves __result null)"
                                : "bool Prefix without ref __result (returning false skips the original async method and leaves __result null)";
                            tier1.Add(new(NullTaskSuspectTier.SkippingPrefixWithoutWritableResult, entry, reason));
                            return;
                        }

                        tier2.Add(new(
                            NullTaskSuspectTier.ResultModifyingPatch,
                            entry,
                            "bool Prefix with writable __result (may return false without assigning __result or set it to null)"));
                        return;
                    }

                    if (!CanModifyPostfixResult(entry, targetReturnType))
                        return;

                    if (currentPostfixEntry == null || MayRunBefore(entry, currentPostfixEntry))
                        tier2.Add(new(
                            NullTaskSuspectTier.ResultModifyingPatch,
                            entry,
                            "external Postfix with writable or pass-through __result that may execute before this wrapper"));
                    else
                        tier3.Add(new(
                            NullTaskSuspectTier.SecondaryPatch,
                            entry,
                            "external Postfix with writable or pass-through __result (registered after this wrapper unless reordered by HarmonyBefore/HarmonyAfter)"));
                    return;
            }
        }

        private static bool CanWriteResultParameter(PatchEntrySnapshot entry)
        {
            if (entry.UsesResultRefParameter)
                return true;

            if (!entry.UsesResultParameter || entry.PatchMethod == null)
                return false;

            try
            {
                foreach (var parameter in entry.PatchMethod.GetParameters())
                    if (string.Equals(parameter.Name, "__result", StringComparison.Ordinal) &&
                        parameter.ParameterType.IsByRef)
                        return true;
            }
            catch
            {
                return false;
            }

            return false;
        }

        private static bool CanModifyPostfixResult(PatchEntrySnapshot entry, Type targetReturnType)
        {
            if (CanWriteResultParameter(entry))
                return true;

            var patchMethod = entry.PatchMethod;
            if (patchMethod == null || patchMethod.ReturnType == typeof(void))
                return false;

            return targetReturnType == typeof(void) ||
                   patchMethod.ReturnType.ContainsGenericParameters ||
                   targetReturnType.ContainsGenericParameters ||
                   targetReturnType.IsAssignableFrom(patchMethod.ReturnType) ||
                   patchMethod.ReturnType.IsAssignableFrom(targetReturnType);
        }

        private static bool MayRunBefore(PatchEntrySnapshot candidate, PatchEntrySnapshot current)
        {
            if (candidate.Priority != current.Priority)
                return candidate.Priority > current.Priority;

            return candidate.Index < current.Index;
        }

        private static void ExtractAttribution(
            IReadOnlyList<NullTaskSuspectEntry> primarySuspects,
            out string? suspectedModId,
            out string? suspectedModName,
            out string? suspectedAssemblyName,
            out string? suspectedHarmonyOwner,
            out bool hasSoleDistinctMod)
        {
            suspectedModId = null;
            suspectedModName = null;
            suspectedAssemblyName = null;
            suspectedHarmonyOwner = null;
            hasSoleDistinctMod = false;

            if (primarySuspects.Count == 0)
                return;

            var assemblies = primarySuspects
                .Select(static s => s.Entry.AssemblyName)
                .Where(static a => !string.IsNullOrWhiteSpace(a))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(static a => a, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (assemblies.Length > 0)
                suspectedAssemblyName = string.Join(", ", assemblies);

            var owners = primarySuspects
                .Select(static s => s.Entry.Owner)
                .Where(static o => !string.IsNullOrWhiteSpace(o))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(static o => o, StringComparer.Ordinal)
                .ToArray();
            if (owners.Length > 0)
                suspectedHarmonyOwner = string.Join(", ", owners);

            var candidates = primarySuspects
                .SelectMany(static s => s.Entry.ModCandidates)
                .GroupBy(static c => c.ModId, StringComparer.OrdinalIgnoreCase)
                .Select(static g => g.First())
                .OrderBy(static c => c.ModId, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (candidates.Length > 0)
            {
                suspectedModId = string.Join(", ", candidates.Select(static c => c.ModId));
                suspectedModName = string.Join(", ", candidates.Select(static c => c.ModName));
                hasSoleDistinctMod = candidates.Length == 1 &&
                                     primarySuspects.All(static s => s.Entry.ModCandidates.Count == 1);
            }
        }

        private static RitsuDiagnosticConfidence DetermineConfidence(
            bool snapshotComplete,
            int tier1Count,
            int tier2Count,
            int tier3Count,
            bool hasSoleDistinctMod)
        {
            if (!snapshotComplete || !hasSoleDistinctMod)
                return RitsuDiagnosticConfidence.Low;

            if (tier1Count > 0 && tier2Count == 0 && tier3Count == 0)
                return RitsuDiagnosticConfidence.High;

            if (tier1Count > 0 || tier2Count > 0)
                return RitsuDiagnosticConfidence.Medium;

            return RitsuDiagnosticConfidence.Low;
        }

        private static string BuildWrapperExpansionText(
            TargetPatchSnapshot snapshot,
            string? currentPostfixSignature)
        {
            var sb = new StringBuilder(512);
            sb.AppendLine(
                $"Null Task intercepted for original '{snapshot.TargetSignature}'" +
                (string.IsNullOrWhiteSpace(currentPostfixSignature)
                    ? string.Empty
                    : $" in wrapper '{currentPostfixSignature}'") +
                ".");
            if (snapshot.Entries.Count > 0)
                HarmonyPatchDiagnostics.AppendSixCollectionDetails(sb, snapshot, "  ");
            else
                sb.AppendLine("  Registered Harmony patches on target: none.");

            return sb.ToString().TrimEnd();
        }

        private static string BuildTechnicalDetails(
            string targetSignature,
            string? currentPostfixSignature,
            IReadOnlyList<NullTaskSuspectEntry> allSuspects,
            TargetPatchSnapshot snapshot)
        {
            var sb = new StringBuilder(1024);
            sb.AppendLine($"Target: {targetSignature}");
            if (!string.IsNullOrWhiteSpace(currentPostfixSignature))
                sb.AppendLine($"Intercepting Postfix: {currentPostfixSignature}");

            if (!snapshot.IsComplete)
                sb.AppendLine(
                    $"Warning: Harmony patch snapshot was incomplete ({snapshot.ReadError ?? "read failure"}).");

            if (allSuspects.Count > 0)
            {
                sb.AppendLine("Suspected external patches:");
                foreach (var suspect in allSuspects)
                    sb.AppendLine(
                        $"  - [Tier {(int)suspect.Tier}] {HarmonyPatchDiagnostics.FormatPatchEntryLine(suspect.Entry)} -- {suspect.Reason}");
            }
            else
            {
                sb.AppendLine("Suspected external patches: none found on target.");
            }

            if (snapshot.Entries.Count > 0)
            {
                sb.AppendLine(
                    $"Registered Harmony patches on target ({snapshot.Entries.Count} total; priority-sorted registration order):");
                HarmonyPatchDiagnostics.AppendSixCollectionDetails(sb, snapshot, "  ");
            }

            return sb.ToString().TrimEnd();
        }

        private static string FormatSuspectListShort(IReadOnlyList<NullTaskSuspectEntry> suspects)
        {
            if (suspects.Count == 0)
                return string.Empty;

            var parts = new List<string>(Math.Min(suspects.Count, 3));
            var count = Math.Min(suspects.Count, 3);
            for (var i = 0; i < count; i++)
            {
                var suspect = suspects[i];
                var attribution = HarmonyPatchDiagnostics.FormatModAttributionShort(
                    suspect.Entry.ModCandidates,
                    suspect.Entry.AssemblyName,
                    suspect.Entry.Owner);
                var attrSuffix = string.IsNullOrWhiteSpace(attribution) ? string.Empty : $" [{attribution}]";
                parts.Add($"{suspect.Entry.Kind} {suspect.Entry.MethodSignature}{attrSuffix} ({suspect.Reason})");
            }

            if (suspects.Count > count)
                parts.Add($"+{suspects.Count - count} more");

            return string.Join("; ", parts);
        }

        private static string FormatModDisplay(
            string? modId,
            string? modName,
            string? assemblyName,
            string? harmonyOwner)
        {
            if (!string.IsNullOrWhiteSpace(modName) &&
                !string.IsNullOrWhiteSpace(modId) &&
                !string.Equals(modName, modId, StringComparison.OrdinalIgnoreCase))
                return $"{modName} [{modId}]";

            return modName ?? modId ?? assemblyName ?? harmonyOwner ?? string.Empty;
        }

        private static string FormatShortMethodName(MethodBase method)
        {
            var declaring = method.DeclaringType?.Name;
            return string.IsNullOrWhiteSpace(declaring) ? method.Name : $"{declaring}.{method.Name}";
        }

        private static PatchEntrySnapshot? FindMatchingEntry(
            IReadOnlyList<PatchEntrySnapshot> entries,
            MethodBase? method)
        {
            if (method == null)
                return null;

            foreach (var entry in entries)
                if (entry.PatchMethod != null && IsSameMethod(entry.PatchMethod, method))
                    return entry;

            return null;
        }

        private static bool IsSameEntry(PatchEntrySnapshot left, PatchEntrySnapshot? right)
        {
            if (right == null)
                return false;

            if (ReferenceEquals(left, right))
                return true;

            return left.Kind == right.Kind &&
                   left.Priority == right.Priority &&
                   left.Index == right.Index &&
                   string.Equals(left.Owner, right.Owner, StringComparison.Ordinal) &&
                   left.PatchMethod != null &&
                   right.PatchMethod != null &&
                   IsSameMethod(left.PatchMethod, right.PatchMethod);
        }

        private static bool IsRitsuLibOrInfrastructureEntry(PatchEntrySnapshot entry)
        {
            if (HarmonyInliningProtectionService.IsRegisteredInternalOwner(entry.Owner) &&
                (RitsuDiagnosticStore.IsRitsuLibAssemblyName(entry.AssemblyName) ||
                 (entry.ModCandidates.Count > 0 &&
                  entry.ModCandidates.All(static c => RitsuDiagnosticStore.IsRitsuLibModId(c.ModId)))))
                return true;

            if (RitsuDiagnosticStore.IsRitsuLibAssemblyName(entry.AssemblyName))
                return true;

            var assemblyName = entry.AssemblyName;
            if (string.IsNullOrWhiteSpace(assemblyName))
                return false;

            return assemblyName.Equals("sts2", StringComparison.OrdinalIgnoreCase) ||
                   assemblyName.Equals("0Harmony", StringComparison.OrdinalIgnoreCase) ||
                   assemblyName.Equals("GodotSharp", StringComparison.OrdinalIgnoreCase) ||
                   assemblyName.Equals("mscorlib", StringComparison.OrdinalIgnoreCase) ||
                   assemblyName.Equals("netstandard", StringComparison.OrdinalIgnoreCase) ||
                   assemblyName.StartsWith("System.", StringComparison.OrdinalIgnoreCase) ||
                   assemblyName.StartsWith("Microsoft.", StringComparison.OrdinalIgnoreCase) ||
                   assemblyName.StartsWith("MonoMod.", StringComparison.OrdinalIgnoreCase);
        }

        private static MethodBase? TryResolveHarmonyWrapperOriginal(StackFrame frame, MethodBase method)
        {
            try
            {
                MethodBase? original = null;
                if (method is MethodInfo mi)
                    original = Harmony.GetOriginalMethod(mi);

                original ??= Harmony.GetOriginalMethodFromStackframe(frame);
                if (original == null || IsSameMethod(original, method))
                    return null;

                return original;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return null;
            }
        }

        private static bool IsSameMethod(MethodBase left, MethodBase right)
        {
            if (ReferenceEquals(left, right) || left.Equals(right))
                return true;

            if (left is DynamicMethod || right is DynamicMethod ||
                left.DeclaringType == null || right.DeclaringType == null)
                return false;

            try
            {
                return left.HasSameMetadataDefinitionAs(right);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return false;
            }
        }
    }
}

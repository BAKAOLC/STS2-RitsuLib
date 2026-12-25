using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using HarmonyLib;
using STS2RitsuLib.Compat;
using STS2RitsuLib.Diagnostics;
using STS2RitsuLib.Patching.Compat;
using STS2RitsuLib.Patching.Core;
using STS2RitsuLib.Patching.Inlining;

namespace STS2RitsuLib.Patching.Diagnostics
{
    internal enum HarmonyPatchKind
    {
        Prefix,
        Postfix,
        Transpiler,
        Finalizer,
        InnerPrefix,
        InnerPostfix,
    }

    internal sealed record PatchEntrySnapshot(
        HarmonyPatchKind Kind,
        string Owner,
        int Priority,
        int Index,
        MethodInfo? PatchMethod,
        string MethodSignature,
        string? AssemblyName,
        string? ModuleName,
        IReadOnlyList<Sts2ModAssemblyCandidate> ModCandidates,
        bool IsOpenGeneric,
        bool DeclaringTypeIsOpenGeneric,
        bool IsLikelyFactory,
        bool UsesResultParameter,
        bool UsesResultRefParameter,
        string? ReadError);

    internal sealed record TargetPatchSnapshot(
        MethodBase Target,
        string TargetSignature,
        bool IsComplete,
        string? ReadError,
        IReadOnlyList<PatchEntrySnapshot> Entries)
    {
        internal int CountByKind(HarmonyPatchKind kind)
        {
            var count = 0;
            foreach (var entry in Entries)
                if (entry.Kind == kind)
                    count++;
            return count;
        }

        internal bool HasInnerPatches =>
            CountByKind(HarmonyPatchKind.InnerPrefix) > 0 || CountByKind(HarmonyPatchKind.InnerPostfix) > 0;
    }

    internal readonly record struct OpenGenericPreCheckResult(
        bool IsBlocked,
        bool SnapshotIncomplete,
        string? Reason,
        PatchEntrySnapshot? ConflictingPatch,
        TargetPatchSnapshot? Snapshot);

    internal sealed record PatchFailureDiagnosticReport(
        string FormattedLog,
        string Summary,
        string? SuspectedModId,
        string? SuspectedModName,
        string? AssemblyName,
        string? HarmonyOwner,
        string? TargetSignature,
        RitsuDiagnosticConfidence Confidence,
        bool IsSoleExternalConflict);

    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides fault-isolated, read-only 6-collection Harmony patch inspection, mod attribution,
    ///         conservative open-generic pre-checks, and safe <see cref="HarmonyException" /> IL diagnostics.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供故障隔离的只读 6 集合 Harmony 补丁检查、模组归因、保守的开放泛型预检查与安全的
    ///         <see cref="HarmonyException" /> IL 诊断能力。
    ///     </para>
    /// </summary>
    internal static class HarmonyPatchDiagnostics
    {
        private const int MaxIlContextLines = 16;
        private const int MaxIlContextChars = 2048;
        private const int IlWindowRadius = 6;
        private const int MaxFormattedEntriesPerKind = 24;

        internal static TargetPatchSnapshot InspectTargetPatches(
            MethodBase original,
            Sts2ModAttributionSnapshot? attributionSnapshot = null)
        {
            ArgumentNullException.ThrowIfNull(original);
            var targetSignature = FormatMethodSignature(original);

            Patches? patchInfo;
            try
            {
                patchInfo = Harmony.GetPatchInfo(original);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return new(
                    original,
                    targetSignature,
                    false,
                    $"Harmony.GetPatchInfo failed: {ex.GetBaseException().GetType().Name}: {ex.GetBaseException().Message}",
                    []);
            }

            if (patchInfo == null)
                return new(original, targetSignature, true, null, []);

            var attributionCaptureFailed = false;
            if (attributionSnapshot == null &&
                (patchInfo.Prefixes.Count > 0 ||
                 patchInfo.Postfixes.Count > 0 ||
                 patchInfo.Transpilers.Count > 0 ||
                 patchInfo.Finalizers.Count > 0 ||
                 patchInfo.InnerPrefixes.Count > 0 ||
                 patchInfo.InnerPostfixes.Count > 0))
                try
                {
                    attributionSnapshot = Sts2ModManagerCompat.CaptureModAttributionSnapshot();
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    attributionCaptureFailed = true;
                    _ = ex;
                }

            var entries = new List<PatchEntrySnapshot>();
            var isComplete = true;
            string? firstReadError = null;

            CollectCollection(HarmonyPatchKind.Prefix, () => patchInfo.Prefixes);
            CollectCollection(HarmonyPatchKind.Postfix, () => patchInfo.Postfixes);
            CollectCollection(HarmonyPatchKind.Transpiler, () => patchInfo.Transpilers);
            CollectCollection(HarmonyPatchKind.Finalizer, () => patchInfo.Finalizers);
            CollectCollection(HarmonyPatchKind.InnerPrefix, () => patchInfo.InnerPrefixes);
            CollectCollection(HarmonyPatchKind.InnerPostfix, () => patchInfo.InnerPostfixes);

            return new(original, targetSignature, isComplete, firstReadError, entries);

            void CollectCollection(HarmonyPatchKind kind, Func<IReadOnlyCollection<Patch>?> getter)
            {
                IReadOnlyCollection<Patch>? patches;
                try
                {
                    patches = getter();
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    isComplete = false;
                    firstReadError ??= $"Failed to read {kind} collection: {ex.GetBaseException().Message}";
                    return;
                }

                if (patches == null || patches.Count == 0)
                    return;

                var ordered = patches
                    .OrderByDescending(static patch => patch.priority)
                    .ThenBy(static patch => patch.index)
                    .ToArray();

                foreach (var patch in ordered)
                {
                    var snapshot = ReadSinglePatchEntry(kind, patch, attributionSnapshot, attributionCaptureFailed);
                    if (snapshot.ReadError != null)
                    {
                        isComplete = false;
                        firstReadError ??= snapshot.ReadError;
                    }

                    entries.Add(snapshot);
                }
            }
        }

        internal static OpenGenericPreCheckResult CheckExternalOpenGenericConflict(
            MethodBase original,
            string ownedHarmonyId,
            bool rejectExternalFactories = false)
        {
            ArgumentNullException.ThrowIfNull(original);
            var snapshot = InspectTargetPatches(original);

            foreach (var entry in snapshot.Entries)
            {
                if (entry is { IsOpenGeneric: false, DeclaringTypeIsOpenGeneric: false })
                    continue;

                var isSameOwner = string.Equals(entry.Owner, ownedHarmonyId, StringComparison.Ordinal);
                var isInternalPeer = IsSameLogicalOwner(entry, ownedHarmonyId);
                var attribution = FormatModAttributionShort(entry.ModCandidates, entry.AssemblyName, entry.Owner);
                var reason = isSameOwner || isInternalPeer
                    ? $"Open-generic {entry.Kind} patch metadata '{entry.MethodSignature}' (internal {attribution}) was detected on {snapshot.TargetSignature} " +
                      "(often caused by Harmony serialization dropping generic type arguments); " +
                      "rebuilding the Harmony wrapper would risk crashing in MonoMod/Harmony."
                    : $"External open-generic {entry.Kind} patch metadata '{entry.MethodSignature}' ({attribution}) was detected on {snapshot.TargetSignature} " +
                      "(often caused by Harmony serialization dropping generic type arguments); " +
                      "rebuilding the Harmony wrapper would risk crashing in MonoMod/Harmony without modifying third-party patches.";
                return new(true, !snapshot.IsComplete, reason, isSameOwner ? null : entry, snapshot);
            }

            if (rejectExternalFactories)
            {
                foreach (var entry in snapshot.Entries)
                {
                    if (!entry.IsLikelyFactory)
                        continue;

                    var attribution = FormatModAttributionShort(entry.ModCandidates, entry.AssemblyName, entry.Owner);
                    return new(
                        true,
                        !snapshot.IsComplete,
                        $"Factory {entry.Kind} patch '{entry.MethodSignature}' ({attribution}) is registered on {snapshot.TargetSignature}; skipped wrapper rebuild to avoid re-invoking factory method.",
                        null,
                        snapshot);
                }
            }

            if (!snapshot.IsComplete)
                return new(
                    true,
                    true,
                    $"Patch snapshot for {snapshot.TargetSignature} is incomplete ({snapshot.ReadError ?? "unknown read error"}); blocked to avoid unsafe wrapper rebuild.",
                    null,
                    snapshot);

            return new(false, false, null, null, snapshot);
        }

        internal static Exception? SafeGetBaseException(Exception? exception)
        {
            if (exception == null)
                return null;

            try
            {
                return exception.GetBaseException();
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return exception;
            }
        }

        internal static string SafeGetExceptionMessage(Exception? exception)
        {
            if (exception == null)
                return string.Empty;

            try
            {
                return string.IsNullOrWhiteSpace(exception.Message)
                    ? exception.GetType().Name
                    : exception.Message;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return $"{exception.GetType().Name} (<Message threw {ex.GetType().Name}>)";
            }
        }

        internal static string SafeFormatExceptionSummary(Exception? exception)
        {
            if (exception == null)
                return "Unknown exception";

            var root = SafeGetBaseException(exception) ?? exception;
            return $"{root.GetType().Name}: {SafeGetExceptionMessage(root)}";
        }

        internal static string SafeFormatException(Exception? exception)
        {
            if (exception == null)
                return string.Empty;

            try
            {
                return exception.ToString();
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return
                    $"{exception.GetType().FullName ?? exception.GetType().Name}: {SafeGetExceptionMessage(exception)} (<ToString() threw {ex.GetType().Name}>)";
            }
        }

        internal static PatchFailureDiagnosticReport BuildPatchFailureReport(
            MethodBase? original,
            string area,
            string owner,
            string patchId,
            string stage,
            Exception? exception,
            string? errorMessage,
            IReadOnlyList<MethodInfo>? candidateMethods = null,
            PatchEntrySnapshot? confirmedExternalBlocker = null)
        {
            var rootException = SafeGetBaseException(exception);
            var effectiveError = !string.IsNullOrWhiteSpace(errorMessage)
                ? errorMessage
                : rootException != null
                    ? SafeFormatExceptionSummary(rootException)
                    : "Unknown patch failure";

            try
            {
                var targetSignature = original != null ? FormatMethodSignature(original) : "<unresolved target>";
                var snapshot = original != null ? InspectTargetPatches(original) : null;

                var sb = new StringBuilder(1024);
                sb.AppendLine($"  Area: {area} | Owner: {owner} | PatchId: {patchId} | Stage: {stage}");
                sb.AppendLine($"  Target: {targetSignature}");
                sb.AppendLine($"  Error: {effectiveError}");

                if (candidateMethods is { Count: > 0 })
                {
                    sb.AppendLine("  Candidate patch method(s):");
                    foreach (var candidate in candidateMethods)
                        sb.AppendLine($"    - {FormatMethodSignature(candidate)}");
                }

                var suspectedEntry = AnalyzeExternalSuspect(
                    snapshot,
                    owner,
                    confirmedExternalBlocker,
                    out var isSoleExternalConflict,
                    out var hasHighConfidenceConflict);
                var initSetterClue = TryBuildInitSetterModReqClue(rootException);
                if (!string.IsNullOrWhiteSpace(initSetterClue))
                    sb.AppendLine($"  Init-Setter Compat Clue: {initSetterClue}");

                if (original != null && snapshot != null)
                {
                    var hasOpenGenericEntry = false;
                    foreach (var entry in snapshot.Entries)
                    {
                        if (entry is { IsOpenGeneric: false, DeclaringTypeIsOpenGeneric: false })
                            continue;

                        hasOpenGenericEntry = true;
                        if (HarmonyGenericPatchCompat.TryGetDiagnosticHint(original, entry.Kind, entry.PatchMethod,
                                out var genericHint))
                            sb.AppendLine(
                                $"  Generic Compat Clue ({entry.Owner} / {entry.MethodSignature}): {genericHint}");
                    }

                    if (hasOpenGenericEntry)
                        sb.AppendLine(
                            $"  HarmonyGenericPatchCompat: {HarmonyGenericPatchCompat.GetDiagnosticSummary()}");
                }

                if (original != null && snapshot != null)
                {
                    var resultClues = CollectResultParameterClues(original, snapshot, candidateMethods);
                    foreach (var clue in resultClues)
                        sb.AppendLine($"  __result Clue: {clue}");
                }

                if (snapshot != null)
                {
                    if (!snapshot.IsComplete)
                        sb.AppendLine(
                            $"  Warning: Harmony patch snapshot was incomplete ({snapshot.ReadError ?? "read failure"}).");

                    if (snapshot.Entries.Count > 0)
                    {
                        sb.AppendLine(
                            $"  Registered Harmony patches on target ({snapshot.Entries.Count} total; priority-sorted registration order, not guaranteed runtime execution order):");
                        AppendSixCollectionDetails(sb, snapshot, "    ");
                    }
                    else
                    {
                        sb.AppendLine("  Registered Harmony patches on target: none.");
                    }
                }

                if (exception != null && TryFormatHarmonyExceptionIlContext(exception, out var ilContext))
                {
                    sb.AppendLine("  HarmonyException IL context (bounded):");
                    sb.AppendLine(ilContext);
                }

                string? suspectedModId = null;
                string? suspectedModName = null;
                string? suspectedAssembly = null;
                string? suspectedOwner = null;
                var confidence = RitsuDiagnosticConfidence.Low;

                if (suspectedEntry != null)
                {
                    suspectedAssembly = suspectedEntry.AssemblyName;
                    suspectedOwner = suspectedEntry.Owner;
                    switch (suspectedEntry.ModCandidates.Count)
                    {
                        case 1:
                            suspectedModId = suspectedEntry.ModCandidates[0].ModId;
                            suspectedModName = suspectedEntry.ModCandidates[0].ModName;
                            break;
                        case > 1:
                            suspectedModId = string.Join(", ",
                                suspectedEntry.ModCandidates.Select(static c => c.ModId));
                            suspectedModName =
                                string.Join(", ", suspectedEntry.ModCandidates.Select(static c => c.ModName));
                            break;
                    }

                    confidence = hasHighConfidenceConflict
                        ? RitsuDiagnosticConfidence.High
                        : isSoleExternalConflict
                            ? RitsuDiagnosticConfidence.Medium
                            : RitsuDiagnosticConfidence.Low;
                }

                var summary = suspectedEntry != null
                    ? $"{patchId} failed at {stage} on {targetSignature}: {effectiveError} " +
                      $"(suspected external patch: {suspectedEntry.MethodSignature} [{FormatModAttributionShort(suspectedEntry.ModCandidates, suspectedEntry.AssemblyName, suspectedEntry.Owner)}])"
                    : $"{patchId} failed at {stage} on {targetSignature}: {effectiveError}";

                return new(
                    sb.ToString().TrimEnd(),
                    summary,
                    suspectedModId,
                    suspectedModName,
                    suspectedAssembly,
                    suspectedOwner,
                    targetSignature,
                    confidence,
                    isSoleExternalConflict);
            }
            catch (Exception diagEx) when (RitsuLibExceptionPolicy.IsRecoverable(diagEx))
            {
                var fallbackTarget = original?.Name ?? "<unresolved target>";
                var fallbackLog =
                    $"  Area: {area} | Owner: {owner} | PatchId: {patchId} | Stage: {stage}{Environment.NewLine}" +
                    $"  Target: {fallbackTarget}{Environment.NewLine}" +
                    $"  Error: {effectiveError}{Environment.NewLine}" +
                    $"  Diagnostics fallback: {SafeFormatExceptionSummary(diagEx)}";
                return new(
                    fallbackLog,
                    $"{patchId} failed at {stage} on {fallbackTarget}: {effectiveError}",
                    null,
                    null,
                    null,
                    null,
                    fallbackTarget,
                    RitsuDiagnosticConfidence.Low,
                    false);
            }
        }

        internal static void ResolveModAttributionForTargets(
            MethodBase? calleeTarget,
            IReadOnlyList<string> calleeOwners,
            MethodBase? callerTarget,
            IReadOnlyList<string> callerOwners,
            out string? suspectedModId,
            out string? suspectedModName,
            out string? assemblyName,
            out string? harmonyOwner,
            out string? attributionSummary)
        {
            suspectedModId = null;
            suspectedModName = null;
            assemblyName = null;
            harmonyOwner = null;
            attributionSummary = null;

            var externalCalleeOwners = FilterExternalOwners(calleeOwners);
            var externalCallerOwners = FilterExternalOwners(callerOwners);
            var allExternalOwners = new HashSet<string>(externalCalleeOwners, StringComparer.Ordinal);
            allExternalOwners.UnionWith(externalCallerOwners);

            if (allExternalOwners.Count == 0)
            {
                var fallbackOwners = calleeOwners.Count > 0 ? calleeOwners : callerOwners;
                harmonyOwner = fallbackOwners.Count == 0 ? null : string.Join(", ", fallbackOwners);
                return;
            }

            harmonyOwner = string.Join(", ", allExternalOwners.OrderBy(static o => o, StringComparer.Ordinal));

            Sts2ModAttributionSnapshot? attributionSnapshot = null;
            try
            {
                attributionSnapshot = Sts2ModManagerCompat.CaptureModAttributionSnapshot();
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                _ = ex;
            }

            var calleeMatched = new List<PatchEntrySnapshot>();
            var callerMatched = new List<PatchEntrySnapshot>();
            try
            {
                if (externalCalleeOwners.Count > 0)
                    CollectMatchingEntries(calleeTarget, externalCalleeOwners, attributionSnapshot, calleeMatched);
                if (externalCallerOwners.Count > 0)
                    CollectMatchingEntries(callerTarget, externalCallerOwners, attributionSnapshot, callerMatched);

                var allMatched = new List<PatchEntrySnapshot>(calleeMatched.Count + callerMatched.Count);
                allMatched.AddRange(calleeMatched);
                allMatched.AddRange(callerMatched);
                if (allMatched.Count == 0)
                    return;

                var assemblies = allMatched
                    .Select(static e => e.AssemblyName)
                    .Where(static a => !string.IsNullOrWhiteSpace(a))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(static a => a, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
                if (assemblies.Length > 0)
                    assemblyName = string.Join(", ", assemblies);

                var candidates = allMatched
                    .SelectMany(static e => e.ModCandidates)
                    .GroupBy(static c => c.ModId, StringComparer.OrdinalIgnoreCase)
                    .Select(static g => g.First())
                    .OrderBy(static c => c.ModId, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
                if (candidates.Length > 0)
                {
                    suspectedModId = string.Join(", ", candidates.Select(static c => c.ModId));
                    suspectedModName = string.Join(", ", candidates.Select(static c => c.ModName));
                }

                var roleParts = new List<string>(2);
                var calleePart = FormatRoleSummary("callee", calleeMatched, externalCalleeOwners);
                if (!string.IsNullOrWhiteSpace(calleePart))
                    roleParts.Add(calleePart);
                var callerPart = FormatRoleSummary("caller", callerMatched, externalCallerOwners);
                if (!string.IsNullOrWhiteSpace(callerPart))
                    roleParts.Add(callerPart);

                if (roleParts.Count > 0)
                    attributionSummary = string.Join("; ", roleParts);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                _ = ex;
            }

            return;

            static HashSet<string> FilterExternalOwners(IReadOnlyList<string> owners)
            {
                var set = new HashSet<string>(StringComparer.Ordinal);
                foreach (var owner in owners)
                    if (!string.IsNullOrWhiteSpace(owner) &&
                        !HarmonyInliningProtectionService.IsRegisteredInternalOwner(owner))
                        set.Add(owner);
                return set;
            }

            static void CollectMatchingEntries(
                MethodBase? target,
                HashSet<string> targetOwners,
                Sts2ModAttributionSnapshot? snapshot,
                List<PatchEntrySnapshot> destination)
            {
                if (target == null)
                    return;

                var targetSnapshot = InspectTargetPatches(target, snapshot);
                foreach (var entry in targetSnapshot.Entries)
                    if (targetOwners.Contains(entry.Owner))
                        destination.Add(entry);
            }

            static string? FormatRoleSummary(
                string role,
                List<PatchEntrySnapshot> entries,
                HashSet<string> roleOwners)
            {
                if (entries.Count == 0)
                    return null;

                var roleAssemblies = entries
                    .Select(static e => e.AssemblyName)
                    .Where(static a => !string.IsNullOrWhiteSpace(a))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(static a => a, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
                var roleAssemblyText = roleAssemblies.Length > 0 ? string.Join(", ", roleAssemblies) : null;
                var roleCandidates = entries
                    .SelectMany(static e => e.ModCandidates)
                    .GroupBy(static c => c.ModId, StringComparer.OrdinalIgnoreCase)
                    .Select(static g => g.First())
                    .OrderBy(static c => c.ModId, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
                var roleOwnerText = string.Join(", ", roleOwners.OrderBy(static o => o, StringComparer.Ordinal));
                var formatted = FormatModAttributionShort(roleCandidates, roleAssemblyText, roleOwnerText);
                return string.IsNullOrWhiteSpace(formatted) ? null : $"{role}=[{formatted}]";
            }
        }

        internal static void AppendSixCollectionDetails(
            StringBuilder sb,
            TargetPatchSnapshot snapshot,
            string indent)
        {
            AppendKindSection(sb, snapshot, HarmonyPatchKind.Prefix, "Prefixes", indent);
            AppendKindSection(sb, snapshot, HarmonyPatchKind.Postfix, "Postfixes", indent);
            AppendKindSection(sb, snapshot, HarmonyPatchKind.Transpiler, "Transpilers", indent);
            AppendKindSection(sb, snapshot, HarmonyPatchKind.Finalizer, "Finalizers", indent);
            AppendKindSection(sb, snapshot, HarmonyPatchKind.InnerPrefix, "InnerPrefixes", indent);
            AppendKindSection(sb, snapshot, HarmonyPatchKind.InnerPostfix, "InnerPostfixes", indent);
        }

        internal static string FormatPatchEntryLine(PatchEntrySnapshot entry)
        {
            var sb = new StringBuilder(256);
            sb.Append($"[Priority: {entry.Priority}, Index: {entry.Index}] ");
            sb.Append($"[owner={entry.Owner}] ");
            sb.Append(entry.MethodSignature);

            var attribution = FormatModAttributionShort(entry.ModCandidates, entry.AssemblyName, null);
            if (!string.IsNullOrWhiteSpace(attribution))
                sb.Append($" ({attribution})");
            else if (!string.IsNullOrWhiteSpace(entry.ModuleName))
                sb.Append($" (module={entry.ModuleName})");

            if (entry.IsOpenGeneric || entry.DeclaringTypeIsOpenGeneric)
                sb.Append(" [OPEN-GENERIC]");
            if (entry.IsLikelyFactory)
                sb.Append(" [FACTORY-CANDIDATE]");
            if (entry.UsesResultRefParameter)
                sb.Append(" [__resultRef]");
            else if (entry.UsesResultParameter)
                sb.Append(" [__result]");
            if (!string.IsNullOrWhiteSpace(entry.ReadError))
                sb.Append($" [READ-ERROR: {entry.ReadError}]");

            return sb.ToString();
        }

        internal static string FormatModAttributionShort(
            IReadOnlyList<Sts2ModAssemblyCandidate> candidates,
            string? assemblyName,
            string? harmonyOwner)
        {
            var parts = new List<string>(3);
            switch (candidates.Count)
            {
                case 1:
                {
                    var c = candidates[0];
                    var label = string.Equals(c.ModName, c.ModId, StringComparison.OrdinalIgnoreCase)
                        ? c.ModId
                        : $"{c.ModName} [{c.ModId}]";
                    var normalizedVersion = NormalizeVersionForDisplay(c.Version);
                    if (!string.IsNullOrWhiteSpace(normalizedVersion))
                        label += $" v{normalizedVersion}";
                    if (c.WorkshopItemId is > 0)
                        label += $" workshop={c.WorkshopItemId}";
                    parts.Add($"mod={label}");
                    break;
                }
                case > 1:
                {
                    var joined = string.Join(" / ", candidates.Select(static c => c.ModId));
                    parts.Add($"mods={joined}");
                    break;
                }
            }

            if (!string.IsNullOrWhiteSpace(assemblyName))
                parts.Add($"asm={assemblyName}");

            if (!string.IsNullOrWhiteSpace(harmonyOwner))
                parts.Add($"owner={harmonyOwner}");

            return string.Join(", ", parts);
        }

        private static string? NormalizeVersionForDisplay(string? version)
        {
            if (string.IsNullOrWhiteSpace(version))
                return null;

            var trimmed = version.Trim();
            while (trimmed.Length > 0 && trimmed[0] is 'v' or 'V')
                trimmed = trimmed[1..];

            return string.IsNullOrWhiteSpace(trimmed) ? null : trimmed;
        }

        internal static string FormatMethodSignature(MethodBase? method)
        {
            if (method == null)
                return "<null method>";

            try
            {
                var declaring = method.DeclaringType != null ? FormatTypeName(method.DeclaringType) : "<global>";
                var name = method.Name;
                if (method.IsGenericMethod)
                {
                    var genericArgs = SafeGetGenericArguments(method);
                    if (genericArgs.Length > 0)
                        name += $"<{string.Join(", ", genericArgs.Select(FormatTypeName))}>";
                }

                var parameters = SafeGetParameters(method);
                var paramText = string.Join(", ", parameters.Select(static p =>
                {
                    var typeName = FormatTypeName(p.ParameterType);
                    return string.IsNullOrWhiteSpace(p.Name) ? typeName : $"{typeName} {p.Name}";
                }));

                if (method is MethodInfo mi)
                    return $"{FormatTypeName(mi.ReturnType)} {declaring}.{name}({paramText})";

                return $"{declaring}.{name}({paramText})";
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return $"{method.DeclaringType?.Name ?? "<unknown>"}.{method.Name}(<unreadable: {ex.GetType().Name}>)";
            }
        }

        internal static string FormatTypeName(Type? type)
        {
            if (type == null)
                return "<null>";

            try
            {
                if (type.IsByRef)
                    return FormatTypeName(type.GetElementType()) + "&";

                if (type.IsPointer)
                    return FormatTypeName(type.GetElementType()) + "*";

                if (type.IsArray)
                {
                    var rank = type.GetArrayRank();
                    var commas = rank > 1 ? new(',', rank - 1) : string.Empty;
                    return $"{FormatTypeName(type.GetElementType())}[{commas}]";
                }

                if (type.IsGenericParameter)
                    return type.Name;

                var fullName = type.FullName ?? type.Name;
                if (!type.IsGenericType)
                    return fullName;

                var def = type.IsGenericTypeDefinition ? type : type.GetGenericTypeDefinition();
                var baseName = def.FullName ?? def.Name;
                var tickIndex = baseName.IndexOf('`');
                if (tickIndex >= 0)
                    baseName = baseName[..tickIndex];

                var args = type.GetGenericArguments();
                return $"{baseName}<{string.Join(", ", args.Select(FormatTypeName))}>";
            }
            catch
            {
                return type.Name;
            }
        }

        internal static bool TryFormatHarmonyExceptionIlContext(Exception exception, out string formatted)
        {
            formatted = string.Empty;
            var harmonyEx = FindHarmonyException(exception);
            if (harmonyEx == null)
                return false;

            try
            {
                var instructions = harmonyEx.GetInstructionsWithOffsets();
                if (instructions == null || instructions.Count == 0)
                    return false;

                var errorOffset = harmonyEx.GetErrorOffset();
                var errorIndex = -1;
                for (var i = 0; i < instructions.Count; i++)
                    if (instructions[i].Key == errorOffset)
                    {
                        errorIndex = i;
                        break;
                    }

                var start = errorIndex >= 0
                    ? Math.Max(0, errorIndex - IlWindowRadius)
                    : 0;
                var end = errorIndex >= 0
                    ? Math.Min(instructions.Count - 1, errorIndex + IlWindowRadius)
                    : Math.Min(instructions.Count - 1, MaxIlContextLines - 1);

                var sb = new StringBuilder(Math.Min(MaxIlContextChars, 1024));
                var linesWritten = 0;
                for (var i = start; i <= end && linesWritten < MaxIlContextLines; i++)
                {
                    var (offset, instruction) = instructions[i];
                    var marker = i == errorIndex ? ">>" : "  ";
                    var opcodeText = instruction?.opcode.ToString() ?? "<null>";
                    var operandText = FormatSafeOperand(instruction?.operand);
                    var line = string.IsNullOrEmpty(operandText)
                        ? $"    {marker} IL_{offset:X4}: {opcodeText}"
                        : $"    {marker} IL_{offset:X4}: {opcodeText} {operandText}";

                    if (sb.Length + line.Length + 2 > MaxIlContextChars)
                    {
                        sb.Append("    ...[IL context truncated]");
                        break;
                    }

                    if (linesWritten > 0)
                        sb.AppendLine();
                    sb.Append(line);
                    linesWritten++;
                }

                formatted = sb.ToString();
                return formatted.Length > 0;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                formatted = $"    <IL context unavailable: {ex.GetType().Name}: {ex.Message}>";
                return true;
            }
        }

        private static PatchEntrySnapshot ReadSinglePatchEntry(
            HarmonyPatchKind kind,
            Patch patch,
            Sts2ModAttributionSnapshot? attributionSnapshot,
            bool attributionCaptureFailed)
        {
            var owner = patch.owner ?? "<unknown>";
            var priority = patch.priority;
            var index = patch.index;

            var innerIncompleteError = HarmonyPatchBatch.IsIncompleteInnerPatch(kind, patch)
                ? $"Inner {kind} patch (owner={owner}) has incomplete innerMethod metadata."
                : null;

            MethodInfo? patchMethod;
            try
            {
                patchMethod = patch.PatchMethod;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return new(
                    kind,
                    owner,
                    priority,
                    index,
                    null,
                    "<unreadable PatchMethod>",
                    null,
                    null,
                    [],
                    false,
                    false,
                    false,
                    false,
                    false,
                    $"Patch.PatchMethod threw {ex.GetBaseException().GetType().Name}: {ex.GetBaseException().Message}");
            }

            if (patchMethod == null)
                return new(
                    kind,
                    owner,
                    priority,
                    index,
                    null,
                    "<null PatchMethod>",
                    null,
                    null,
                    [],
                    false,
                    false,
                    false,
                    false,
                    false,
                    "Patch.PatchMethod returned null");

            var readError = innerIncompleteError;
            var signature = FormatMethodSignature(patchMethod);
            var isOpenGeneric = false;
            var declaringTypeIsOpenGeneric = false;
            var isLikelyFactory = false;
            var usesResult = false;
            var usesResultRef = false;
            string? assemblyName = null;
            string? moduleName = null;
            IReadOnlyList<Sts2ModAssemblyCandidate> candidates = [];

            try
            {
                isOpenGeneric = patchMethod.ContainsGenericParameters;
                declaringTypeIsOpenGeneric = patchMethod.DeclaringType?.ContainsGenericParameters == true;
                isLikelyFactory = LooksLikeFactoryPatchMethod(patchMethod);

                foreach (var parameter in SafeGetParameters(patchMethod))
                    if (string.Equals(parameter.Name, "__result", StringComparison.Ordinal))
                        usesResult = true;
                    else if (string.Equals(parameter.Name, "__resultRef", StringComparison.Ordinal))
                        usesResultRef = true;

                var module = patchMethod.Module;
                moduleName = SafeGetModuleFileName(module);
                var assembly = module.Assembly;
                assemblyName = SafeGetAssemblySimpleName(assembly);

                if (!assembly.IsCollectible)
                    candidates = attributionSnapshot != null
                        ? attributionSnapshot.FindByAssemblyName(assemblyName)
                        : attributionCaptureFailed
                            ? []
                            : Sts2ModManagerCompat.FindModCandidatesForAssembly(assembly, assemblyName);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                readError ??=
                    $"Metadata inspection failed: {ex.GetBaseException().GetType().Name}: {ex.GetBaseException().Message}";
            }

            return new(
                kind,
                owner,
                priority,
                index,
                patchMethod,
                signature,
                assemblyName,
                moduleName,
                candidates,
                isOpenGeneric,
                declaringTypeIsOpenGeneric,
                isLikelyFactory,
                usesResult,
                usesResultRef,
                readError);
        }

        private static PatchEntrySnapshot? AnalyzeExternalSuspect(
            TargetPatchSnapshot? snapshot,
            string ownedHarmonyId,
            PatchEntrySnapshot? confirmedExternalBlocker,
            out bool isSoleExternalConflict,
            out bool hasHighConfidenceConflict)
        {
            isSoleExternalConflict = false;
            hasHighConfidenceConflict = false;

            var externalEntries = snapshot != null
                ? snapshot.Entries
                    .Where(entry => !IsSameLogicalOwner(entry, ownedHarmonyId))
                    .ToArray()
                : [];
            var openGenerics = externalEntries
                .Where(static entry => entry.IsOpenGeneric || entry.DeclaringTypeIsOpenGeneric)
                .ToArray();
            var distinctExternalOwners = externalEntries
                .Select(static e => e.Owner)
                .Distinct(StringComparer.Ordinal)
                .ToArray();

            if (confirmedExternalBlocker != null &&
                !IsSameLogicalOwner(confirmedExternalBlocker, ownedHarmonyId) &&
                (confirmedExternalBlocker.IsOpenGeneric || confirmedExternalBlocker.DeclaringTypeIsOpenGeneric))
            {
                var isComplete = snapshot is { IsComplete: true };
                isSoleExternalConflict = isComplete && openGenerics.Length == 1;
                hasHighConfidenceConflict = isComplete &&
                                            openGenerics.Length == 1 &&
                                            distinctExternalOwners.Length == 1 &&
                                            confirmedExternalBlocker.ModCandidates.Count == 1;
                return confirmedExternalBlocker;
            }

            if (snapshot is not { IsComplete: true } || openGenerics.Length == 0)
                return null;

            isSoleExternalConflict = openGenerics.Length == 1;
            hasHighConfidenceConflict = openGenerics.Length == 1 &&
                                        distinctExternalOwners.Length == 1 &&
                                        openGenerics[0].ModCandidates.Count == 1;
            return openGenerics[0];
        }

        private static bool IsSameLogicalOwner(PatchEntrySnapshot entry, string ownedHarmonyId)
        {
            if (string.Equals(entry.Owner, ownedHarmonyId, StringComparison.Ordinal))
                return true;

            if (!HarmonyInliningProtectionService.IsRegisteredInternalOwner(ownedHarmonyId) ||
                !HarmonyInliningProtectionService.IsRegisteredInternalOwner(entry.Owner))
                return false;

            if (entry.ModCandidates.Count > 0)
                return entry.ModCandidates.All(static candidate =>
                    RitsuDiagnosticStore.IsRitsuLibModId(candidate.ModId));

            return RitsuDiagnosticStore.IsRitsuLibAssemblyName(entry.AssemblyName);
        }

        private static List<string> CollectResultParameterClues(
            MethodBase original,
            TargetPatchSnapshot snapshot,
            IReadOnlyList<MethodInfo>? candidateMethods)
        {
            var clues = new List<string>();
            var returnType = original is MethodInfo mi ? mi.ReturnType : typeof(void);
            var isRefReturn = returnType.IsByRef;
            var loweredConfidenceReasons = new List<string>();

            if (snapshot.HasInnerPatches)
                loweredConfidenceReasons.Add("inner patches present");
            if (snapshot.Entries.Any(static e => e.IsLikelyFactory))
                loweredConfidenceReasons.Add("factory patch candidate present");
            if (snapshot.Entries.Any(static e => e.UsesResultRefParameter))
                loweredConfidenceReasons.Add("__resultRef used");
            if (candidateMethods is { Count: > 1 })
                loweredConfidenceReasons.Add("multiple candidate patch methods");

            var confidenceNote = loweredConfidenceReasons.Count > 0
                ? $" [lowered confidence: {string.Join(", ", loweredConfidenceReasons)}]"
                : string.Empty;

            if (candidateMethods != null)
                foreach (var method in candidateMethods)
                    InspectMethodForResultClue(method, "candidate");

            foreach (var entry in snapshot.Entries)
                if (entry.PatchMethod != null && !entry.IsLikelyFactory)
                    InspectMethodForResultClue(entry.PatchMethod, $"registered {entry.Kind} ({entry.Owner})");

            return clues;

            void InspectMethodForResultClue(MethodInfo method, string label)
            {
                foreach (var parameter in SafeGetParameters(method))
                {
                    if (!string.Equals(parameter.Name, "__result", StringComparison.Ordinal))
                        continue;

                    if (returnType == typeof(void))
                    {
                        clues.Add(
                            $"{label} '{FormatMethodSignature(method)}' declares __result on a void target{confidenceNote}.");
                        continue;
                    }

                    if (isRefReturn)
                        continue;

                    var paramType = parameter.ParameterType.IsByRef
                        ? parameter.ParameterType.GetElementType() ?? parameter.ParameterType
                        : parameter.ParameterType;
                    if (paramType.ContainsGenericParameters || returnType.ContainsGenericParameters)
                        continue;

                    var compatible = parameter.ParameterType.IsByRef
                        ? paramType == returnType ||
                          (returnType.IsValueType && paramType == typeof(object))
                        : paramType.IsAssignableFrom(returnType);
                    if (!compatible)
                        clues.Add(
                            $"{label} '{FormatMethodSignature(method)}' declares __result of type '{FormatTypeName(parameter.ParameterType)}' incompatible with target return type '{FormatTypeName(returnType)}'{confidenceNote}.");
                }
            }
        }

        private static string? TryBuildInitSetterModReqClue(Exception? rootException)
        {
            if (rootException is not MissingMethodException)
                return null;

            var message = SafeGetExceptionMessage(rootException);
            if (string.IsNullOrWhiteSpace(message))
                return null;

            var mentionsSetter = message.Contains(".set_", StringComparison.Ordinal);
            var initMethodHint = TryFindExistingModReqMethodFromMessage(message);
            if (!mentionsSetter && initMethodHint == null)
                return null;

            var compatSummary = HarmonyInitSetterCompat.GetDiagnosticSummary();
            return initMethodHint != null
                ? $"Resolved target method '{initMethodHint}' exists in loaded metadata with required custom modifiers (e.g. init-only setter modreq(IsExternalInit)); " +
                  $"this indicates a Cecil-emitted MemberRef lost its custom modifier. HarmonyInitSetterCompat: {compatSummary}."
                : $"MissingMethodException references a property setter ('{message}'); if this is an init-only property setter, " +
                  $"Cecil wrapper generation may have dropped modreq(IsExternalInit). HarmonyInitSetterCompat: {compatSummary}.";
        }

        private static string? TryFindExistingModReqMethodFromMessage(string message)
        {
            try
            {
                var firstQuote = message.IndexOf('\'');
                var lastQuote = message.LastIndexOf('\'');
                if (firstQuote < 0 || lastQuote <= firstQuote)
                    return null;

                var signature = message[(firstQuote + 1)..lastQuote];
                var parenIndex = signature.IndexOf('(');
                var closeParenIndex = signature.LastIndexOf(')');
                if (parenIndex <= 0 || closeParenIndex <= parenIndex)
                    return null;

                var beforeParen = signature[..parenIndex].Trim();
                var spaceIndex = beforeParen.LastIndexOf(' ');
                var qualifiedName = spaceIndex >= 0 ? beforeParen[(spaceIndex + 1)..] : beforeParen;
                var dotIndex = qualifiedName.LastIndexOf('.');
                if (dotIndex <= 0 || dotIndex >= qualifiedName.Length - 1)
                    return null;

                var typeName = qualifiedName[..dotIndex];
                var methodName = qualifiedName[(dotIndex + 1)..];
                var paramListText = signature[(parenIndex + 1)..closeParenIndex].Trim();
                var expectedParamTypes = SplitTopLevelParameterTypes(paramListText);
                var resolvedType = AccessTools.TypeByName(typeName);
                if (resolvedType == null)
                    return null;

                const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static |
                                           BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
                foreach (var candidate in resolvedType.GetMethods(flags))
                {
                    if (!string.Equals(candidate.Name, methodName, StringComparison.Ordinal))
                        continue;

                    var parameters = SafeGetParameters(candidate);
                    if (parameters.Length != expectedParamTypes.Length)
                        continue;

                    if (!ParametersMatchSignature(parameters, expectedParamTypes))
                        continue;

                    var hasReturnModReq = candidate.ReturnParameter.GetRequiredCustomModifiers().Length > 0;
                    var hasParamModReq = parameters
                        .Any(static p => p.GetRequiredCustomModifiers().Length > 0);
                    if (hasReturnModReq || hasParamModReq)
                        return FormatMethodSignature(candidate);
                }

                return null;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return null;
            }
        }

        private static bool ParametersMatchSignature(ParameterInfo[] parameters, string[] expectedTypeTokens)
        {
            for (var i = 0; i < parameters.Length; i++)
            {
                var expected = NormalizeTypeToken(expectedTypeTokens[i]);
                if (string.IsNullOrEmpty(expected))
                    continue;

                var actualType = parameters[i].ParameterType;
                var actualFormatted = NormalizeTypeToken(FormatTypeName(actualType));
                var actualFull = NormalizeTypeToken(actualType.FullName ?? actualType.Name);
                var actualSimple = NormalizeTypeToken(actualType.Name);
                if (!string.Equals(actualFormatted, expected, StringComparison.Ordinal) &&
                    !string.Equals(actualFull, expected, StringComparison.Ordinal) &&
                    !string.Equals(actualSimple, expected, StringComparison.Ordinal))
                    return false;
            }

            return true;
        }

        private static string[] SplitTopLevelParameterTypes(string paramListText)
        {
            if (string.IsNullOrWhiteSpace(paramListText))
                return [];

            var parts = new List<string>();
            var angleDepth = 0;
            var bracketDepth = 0;
            var parenDepth = 0;
            var start = 0;

            for (var i = 0; i < paramListText.Length; i++)
                switch (paramListText[i])
                {
                    case '<':
                        angleDepth++;
                        break;
                    case '>':
                        if (angleDepth > 0)
                            angleDepth--;
                        break;
                    case '[':
                        bracketDepth++;
                        break;
                    case ']':
                        if (bracketDepth > 0)
                            bracketDepth--;
                        break;
                    case '(':
                        parenDepth++;
                        break;
                    case ')':
                        if (parenDepth > 0)
                            parenDepth--;
                        break;
                    case ',' when angleDepth == 0 && bracketDepth == 0 && parenDepth == 0:
                        parts.Add(paramListText[start..i].Trim());
                        start = i + 1;
                        break;
                }

            parts.Add(paramListText[start..].Trim());
            return [.. parts];
        }

        private static string NormalizeTypeToken(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
                return string.Empty;

            var sb = new StringBuilder(token.Length);
            for (var i = 0; i < token.Length; i++)
            {
                var ch = token[i];
                if (char.IsWhiteSpace(ch))
                    continue;

                if (ch == '`')
                {
                    while (i + 1 < token.Length && char.IsDigit(token[i + 1]))
                        i++;
                    continue;
                }

                sb.Append(ch);
            }

            return sb.ToString();
        }

        private static void AppendKindSection(
            StringBuilder sb,
            TargetPatchSnapshot snapshot,
            HarmonyPatchKind kind,
            string title,
            string indent)
        {
            var matching = snapshot.Entries.Where(entry => entry.Kind == kind).ToArray();
            if (matching.Length == 0)
                return;

            sb.AppendLine($"{indent}{title} ({matching.Length}):");
            var count = Math.Min(matching.Length, MaxFormattedEntriesPerKind);
            for (var i = 0; i < count; i++)
                sb.AppendLine($"{indent}  - {FormatPatchEntryLine(matching[i])}");

            if (matching.Length > count)
                sb.AppendLine($"{indent}  - ... ({matching.Length - count} more omitted)");
        }

        internal static bool LooksLikeFactoryPatchMethod(MethodInfo? method)
        {
            if (method == null)
                return false;

            if (!typeof(MethodInfo).IsAssignableFrom(method.ReturnType))
                return false;

            var parameters = SafeGetParameters(method);
            return parameters.Length == 1 && typeof(MethodBase).IsAssignableFrom(parameters[0].ParameterType);
        }

        private static HarmonyException? FindHarmonyException(Exception exception)
        {
            for (var current = exception; current != null; current = current.InnerException)
                if (current is HarmonyException harmonyEx)
                    return harmonyEx;

            return null;
        }

        private static string FormatSafeOperand(object? operand)
        {
            return operand switch
            {
                null => string.Empty,
                MethodBase method => FormatMethodSignature(method),
                FieldInfo field => $"{FormatTypeName(field.DeclaringType)}.{field.Name}",
                Type type => FormatTypeName(type),
                string text => $"\"{EscapeAndBoundString(text, 64)}\"",
                LocalBuilder local => $"V_{local.LocalIndex} ({FormatTypeName(local.LocalType)})",
                Label label => $"Label#{label.GetHashCode()}",
                Label[] labels => $"Label[{labels.Length}]",
                bool b => b ? "true" : "false",
                byte or sbyte or short or ushort or int or uint or long or ulong =>
                    Convert.ToString(operand, CultureInfo.InvariantCulture) ?? string.Empty,
                float f => f.ToString("R", CultureInfo.InvariantCulture),
                double d => d.ToString("R", CultureInfo.InvariantCulture),
                char c => $"'{c}'",
                _ => $"<{operand.GetType().FullName ?? operand.GetType().Name}>",
            };
        }

        private static string EscapeAndBoundString(string text, int maxLength)
        {
            var sb = new StringBuilder(Math.Min(text.Length, maxLength));
            for (var i = 0; i < text.Length && sb.Length < maxLength; i++)
            {
                var ch = text[i];
                switch (ch)
                {
                    case '\r':
                        sb.Append("\\r");
                        break;
                    case '\n':
                        sb.Append("\\n");
                        break;
                    case '\t':
                        sb.Append("\\t");
                        break;
                    case '"':
                        sb.Append("\\\"");
                        break;
                    default:
                        sb.Append(char.IsControl(ch) ? '?' : ch);
                        break;
                }
            }

            if (text.Length > maxLength)
                sb.Append("...");
            return sb.ToString();
        }

        private static ParameterInfo[] SafeGetParameters(MethodBase method)
        {
            try
            {
                return method.GetParameters();
            }
            catch
            {
                return [];
            }
        }

        private static Type[] SafeGetGenericArguments(MethodBase method)
        {
            try
            {
                return method.GetGenericArguments();
            }
            catch
            {
                return [];
            }
        }

        private static string? SafeGetAssemblySimpleName(Assembly assembly)
        {
            try
            {
                return assembly.GetName().Name;
            }
            catch
            {
                return null;
            }
        }

        private static string? SafeGetModuleFileName(Module module)
        {
            try
            {
                var fileName = Path.GetFileName(module.FullyQualifiedName);
                return string.IsNullOrEmpty(fileName) || fileName == "<Unknown>" ? null : fileName;
            }
            catch
            {
                return null;
            }
        }
    }
}

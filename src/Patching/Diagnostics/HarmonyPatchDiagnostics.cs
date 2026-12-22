using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using HarmonyLib;
using STS2RitsuLib.Compat;
using STS2RitsuLib.Diagnostics;
using STS2RitsuLib.Patching.Compat;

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
        private const int MaxClosedGenericWarnings = 128;
        private const int MaxIlContextLines = 16;
        private const int MaxIlContextChars = 2048;
        private const int IlWindowRadius = 6;
        private const int MaxFormattedEntriesPerKind = 24;

        private static readonly ConcurrentDictionary<string, byte> ClosedGenericWarnings =
            new(StringComparer.Ordinal);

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
                    var snapshot = ReadSinglePatchEntry(kind, patch, attributionSnapshot);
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
            string ownedHarmonyId)
        {
            ArgumentNullException.ThrowIfNull(original);
            var snapshot = InspectTargetPatches(original);
            if (!snapshot.IsComplete)
                return new(
                    true,
                    true,
                    $"Patch snapshot for {snapshot.TargetSignature} is incomplete ({snapshot.ReadError ?? "unknown read error"}).",
                    null,
                    snapshot);

            foreach (var entry in snapshot.Entries)
            {
                if (string.Equals(entry.Owner, ownedHarmonyId, StringComparison.Ordinal))
                    continue;

                if (entry is { IsOpenGeneric: false, DeclaringTypeIsOpenGeneric: false })
                    continue;

                var attribution = FormatModAttributionShort(entry.ModCandidates, entry.AssemblyName, entry.Owner);
                var reason =
                    $"External open-generic {entry.Kind} patch '{entry.MethodSignature}' ({attribution}) is registered on {snapshot.TargetSignature}; " +
                    "rebuilding the Harmony wrapper would risk crashing in MonoMod/Harmony without modifying third-party patches.";
                return new(true, false, reason, entry, snapshot);
            }

            return new(false, false, null, null, snapshot);
        }

        internal static void WarnIfClosedGenericTarget(MethodBase target, string patchId, string owner)
        {
            ArgumentNullException.ThrowIfNull(target);
            var isClosedGenericMethod = target is { IsGenericMethod: true, IsGenericMethodDefinition: false };
            var isClosedGenericDeclaring =
                target.DeclaringType is { IsGenericType: true, IsGenericTypeDefinition: false };
            if (!isClosedGenericMethod && !isClosedGenericDeclaring)
                return;

            if (ClosedGenericWarnings.Count >= MaxClosedGenericWarnings)
                return;

            var signature = FormatMethodSignature(target);
            var key = $"{owner}|{patchId}|{signature}";
            if (!ClosedGenericWarnings.TryAdd(key, 0))
                return;

            RitsuLibFramework.Logger.Warn(
                $"[Patcher] Patch '{patchId}' (owner={owner}) targets closed-generic member '{signature}'. " +
                "Closed-generic patches can conflict with open-generic third-party patches on the same method; " +
                "prefer non-generic static Harmony Factory patch methods when patching generic targets.");
        }

        internal static PatchFailureDiagnosticReport BuildPatchFailureReport(
            MethodBase? original,
            string area,
            string owner,
            string patchId,
            string stage,
            Exception? exception,
            string? errorMessage,
            IReadOnlyList<MethodInfo>? candidateMethods = null)
        {
            var targetSignature = original != null ? FormatMethodSignature(original) : "<unresolved target>";
            var snapshot = original != null ? InspectTargetPatches(original) : null;
            var rootException = exception?.GetBaseException();
            var effectiveError = !string.IsNullOrWhiteSpace(errorMessage)
                ? errorMessage
                : rootException != null
                    ? $"{rootException.GetType().Name}: {rootException.Message}"
                    : "Unknown patch failure";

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

            var suspectedEntry = AnalyzeExternalSuspect(snapshot, owner, out var isSoleExternalConflict);
            var initSetterClue = TryBuildInitSetterModReqClue(rootException);
            if (!string.IsNullOrWhiteSpace(initSetterClue))
                sb.AppendLine($"  Init-Setter Compat Clue: {initSetterClue}");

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
                        suspectedModId = string.Join(", ", suspectedEntry.ModCandidates.Select(static c => c.ModId));
                        suspectedModName =
                            string.Join(", ", suspectedEntry.ModCandidates.Select(static c => c.ModName));
                        break;
                }

                confidence = isSoleExternalConflict &&
                             (suspectedEntry.IsOpenGeneric || suspectedEntry.DeclaringTypeIsOpenGeneric)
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
                confidence,
                isSoleExternalConflict);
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
                    if (!string.IsNullOrWhiteSpace(c.Version))
                        label += $" v{c.Version}";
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
            Sts2ModAttributionSnapshot? attributionSnapshot)
        {
            var owner = patch.owner ?? "<unknown>";
            var priority = patch.priority;
            var index = patch.index;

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

            string? readError = null;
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
                        : Sts2ModManagerCompat.FindModCandidatesForAssembly(assembly, assemblyName);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                readError =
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
            out bool isSoleExternalConflict)
        {
            isSoleExternalConflict = false;
            if (snapshot is not { IsComplete: true })
                return null;

            var externalEntries = snapshot.Entries
                .Where(entry => !string.Equals(entry.Owner, ownedHarmonyId, StringComparison.Ordinal))
                .ToArray();
            if (externalEntries.Length == 0)
                return null;

            var openGenerics = externalEntries
                .Where(static entry => entry.IsOpenGeneric || entry.DeclaringTypeIsOpenGeneric)
                .ToArray();
            if (openGenerics.Length > 0)
            {
                isSoleExternalConflict = openGenerics.Length == 1;
                return openGenerics[0];
            }

            var distinctExternalOwners = externalEntries
                .Select(static e => e.Owner)
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            isSoleExternalConflict = distinctExternalOwners.Length == 1;
            return externalEntries[0];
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

                    if (!paramType.IsAssignableFrom(returnType) && !returnType.IsAssignableFrom(paramType))
                        clues.Add(
                            $"{label} '{FormatMethodSignature(method)}' declares __result of type '{FormatTypeName(parameter.ParameterType)}' incompatible with target return type '{FormatTypeName(returnType)}'{confidenceNote}.");
                }
            }
        }

        private static string? TryBuildInitSetterModReqClue(Exception? rootException)
        {
            if (rootException is not MissingMethodException)
                return null;

            var message = rootException.Message;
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
            var firstQuote = message.IndexOf('\'');
            var lastQuote = message.LastIndexOf('\'');
            if (firstQuote < 0 || lastQuote <= firstQuote)
                return null;

            var signature = message[(firstQuote + 1)..lastQuote];
            var parenIndex = signature.IndexOf('(');
            if (parenIndex <= 0)
                return null;

            var beforeParen = signature[..parenIndex].Trim();
            var spaceIndex = beforeParen.LastIndexOf(' ');
            var qualifiedName = spaceIndex >= 0 ? beforeParen[(spaceIndex + 1)..] : beforeParen;
            var dotIndex = qualifiedName.LastIndexOf('.');
            if (dotIndex <= 0 || dotIndex >= qualifiedName.Length - 1)
                return null;

            var typeName = qualifiedName[..dotIndex];
            var methodName = qualifiedName[(dotIndex + 1)..];
            var resolvedType = AccessTools.TypeByName(typeName);
            if (resolvedType == null)
                return null;

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static |
                                       BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            foreach (var candidate in resolvedType.GetMethods(flags))
            {
                if (!string.Equals(candidate.Name, methodName, StringComparison.Ordinal))
                    continue;

                var hasReturnModReq = candidate.ReturnParameter.GetRequiredCustomModifiers().Length > 0;
                var hasParamModReq = candidate.GetParameters()
                    .Any(static p => p.GetRequiredCustomModifiers().Length > 0);
                if (hasReturnModReq || hasParamModReq)
                    return FormatMethodSignature(candidate);
            }

            return null;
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

        internal static bool LooksLikeFactoryPatchMethod(MethodInfo method)
        {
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

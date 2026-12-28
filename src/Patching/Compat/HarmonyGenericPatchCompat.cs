using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using STS2RitsuLib.Diagnostics;
using STS2RitsuLib.Patching.Core;
using STS2RitsuLib.Patching.Diagnostics;
using STS2RitsuLib.Patching.Inlining;
using STS2RitsuLib.Utils.HarmonyIl;

namespace STS2RitsuLib.Patching.Compat
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Preserves closed generic Harmony patch methods and closed generic declaring types across
    ///         <c>HarmonySharedState</c> serialization without altering Harmony's wire format, and performs
    ///         strictly provable recovery or high-confidence ambiguity reporting for pre-existing open-generic
    ///         patch metadata.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在不修改 Harmony 序列化格式的前提下，跨 <c>HarmonySharedState</c> 序列化边界无损保留已闭合的泛型补丁方法与
    ///         已闭合泛型声明类型，并对既有开放泛型元数据执行严格可证明恢复或高置信度歧义诊断。
    ///     </para>
    /// </summary>
    internal static class HarmonyGenericPatchCompat
    {
        internal const string HarmonyId = Const.ModId + ".harmony-generic-compat";
        private const int MaxDiagnosticHints = 256;
        private const int MaxRecoveredRecords = 128;

        private static readonly Lock InstallLock = new();
        private static readonly ConditionalWeakTable<byte[], GenericPatchSnapshot> Snapshots = new();
        private static readonly ConditionalWeakTable<byte[], object> CleanHistoricalBytes = new();
        private static readonly object CleanHistoricalMarker = new();

        private static readonly ConcurrentDictionary<DiagnosticHintKey, string> DiagnosticHints = new();

        private static readonly ConcurrentDictionary<DiagnosticHintKey, RecoveredHistoricalRecord>
            RecoveredHistoricalRecords = new();

        private static readonly ConcurrentDictionary<ExactRestoreKey, RestoredExactRecord>
            RestoredExactRecords = new();

        private static readonly FieldInfo? PatchMethodField = AccessTools.Field(typeof(Patch), "patchMethod");
        private static readonly FieldInfo? MethodTokenField = AccessTools.Field(typeof(Patch), "methodToken");
        private static readonly FieldInfo? ModuleGuidField = AccessTools.Field(typeof(Patch), "moduleGUID");

        private static readonly MethodInfo UpdatePatchInfoTranspilerMethod =
            AccessTools.DeclaredMethod(typeof(HarmonyGenericPatchCompat), nameof(UpdatePatchInfoTranspiler))
            ?? throw new MissingMethodException(typeof(HarmonyGenericPatchCompat).FullName,
                nameof(UpdatePatchInfoTranspiler));

        private static readonly MethodInfo GetPatchInfoTranspilerMethod =
            AccessTools.DeclaredMethod(typeof(HarmonyGenericPatchCompat), nameof(GetPatchInfoTranspiler))
            ?? throw new MissingMethodException(typeof(HarmonyGenericPatchCompat).FullName,
                nameof(GetPatchInfoTranspiler));

        [ThreadStatic] private static bool _inExactSnapshot;
        [ThreadStatic] private static bool _inHistoricalRecovery;

        private static Func<PatchInfo, byte[]>? _serializeDelegate;
        private static Func<byte[], PatchInfo?>? _deserializeDelegate;
        private static MethodInfo? _serializeMethod;
        private static MethodInfo? _deserializeMethod;
        private static MethodInfo? _updatePatchInfoMethod;
        private static MethodInfo? _getPatchInfoMethod;

        private static bool _installed;
        private static string? _lastInstallError;
        private static int _hasAnySnapshots;
        private static long _capturedSnapshotCount;
        private static long _restoredExactCount;
        private static long _recoveredHistoricalCount;
        private static long _ambiguousHistoricalCount;
        private static int _reportedRuntimeFailure;

        internal static bool IsInstalled
        {
            get
            {
                lock (InstallLock)
                {
                    return _installed;
                }
            }
        }

        internal static void Install()
        {
            EnsureInstalled(false);
        }

        internal static void EnsureInstalled(bool verifyExisting = true)
        {
            lock (InstallLock)
            {
                if (_installed && (!verifyExisting || AreHooksStillActiveNoLock()))
                    return;

                var wasInstalled = _installed;
                _lastInstallError = null;

                try
                {
                    HarmonyInliningProtectionService.RegisterInternalOwner(HarmonyId);

                    if (!TryBindHarmonyInternals(out var bindError))
                    {
                        _installed = false;
                        _lastInstallError = bindError;
                        RitsuLibFramework.Logger.Warn($"[HarmonyGenericPatchCompat] {bindError}");
                        RecordDegradedDiagnostic(bindError!);
                        return;
                    }

                    PatchInliningGuard.Prepare(_serializeMethod!);
                    PatchInliningGuard.Prepare(_deserializeMethod!);
                    PatchInliningGuard.Prepare(_updatePatchInfoMethod!);
                    PatchInliningGuard.Prepare(_getPatchInfoMethod!);

                    var harmony = new Harmony(HarmonyId);
                    var patched = 0;

                    if (!HasOwnTranspiler(_updatePatchInfoMethod!, UpdatePatchInfoTranspilerMethod))
                    {
                        var outcome = HarmonyPatchBatch.TryExecutePatchLocked(
                            _updatePatchInfoMethod!,
                            HarmonyId,
                            () => harmony.Patch(
                                _updatePatchInfoMethod!,
                                transpiler: new(UpdatePatchInfoTranspilerMethod)),
                            out _,
                            rejectExternalFactories: true);
                        if (outcome.Status != AtomicApplyStatus.Applied)
                        {
                            _installed = false;
                            _lastInstallError =
                                $"Skipped patching HarmonySharedState.UpdatePatchInfo for safety: {outcome.Detail}";
                            RitsuLibFramework.Logger.Warn($"[HarmonyGenericPatchCompat] {_lastInstallError}");
                            RecordDegradedDiagnostic(_lastInstallError);
                            return;
                        }

                        patched++;
                    }

                    if (!HasOwnTranspiler(_getPatchInfoMethod!, GetPatchInfoTranspilerMethod))
                    {
                        var outcome = HarmonyPatchBatch.TryExecutePatchLocked(
                            _getPatchInfoMethod!,
                            HarmonyId,
                            () => harmony.Patch(
                                _getPatchInfoMethod!,
                                transpiler: new(GetPatchInfoTranspilerMethod)),
                            out _,
                            rejectExternalFactories: true);
                        if (outcome.Status != AtomicApplyStatus.Applied)
                        {
                            _installed = false;
                            _lastInstallError =
                                $"Skipped patching HarmonySharedState.GetPatchInfo for safety: {outcome.Detail}";
                            RitsuLibFramework.Logger.Warn($"[HarmonyGenericPatchCompat] {_lastInstallError}");
                            RecordDegradedDiagnostic(_lastInstallError);
                            return;
                        }

                        patched++;
                    }

                    var active = AreHooksStillActiveNoLock();
                    _installed = active;
                    if (!active)
                    {
                        _lastInstallError =
                            "HarmonySharedState UpdatePatchInfo/GetPatchInfo transpilers did not remain active after patching.";
                        RitsuLibFramework.Logger.Warn($"[HarmonyGenericPatchCompat] {_lastInstallError}");
                        RecordDegradedDiagnostic(_lastInstallError);
                        return;
                    }

                    if (patched > 0)
                        RitsuLibFramework.Logger.Info(wasInstalled
                            ? $"[HarmonyGenericPatchCompat] Re-verified and restored {patched} HarmonySharedState serialization hook(s)."
                            : $"[HarmonyGenericPatchCompat] Installed closed-generic preservation on {patched} HarmonySharedState hook(s).");
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    _installed = AreHooksStillActiveNoLock();
                    _lastInstallError = ex.GetBaseException().Message;
                    RitsuLibFramework.Logger.Warn(
                        $"[HarmonyGenericPatchCompat] Install failed; continuing without closed-generic preservation: {_lastInstallError}");
                    RecordDegradedDiagnostic(_lastInstallError);
                }
            }
        }

        internal static bool TryGetDiagnosticHint(
            MethodBase? original,
            HarmonyPatchKind kind,
            MethodInfo? patchMethod,
            out string hint)
        {
            hint = string.Empty;
            if (original == null || patchMethod == null)
                return false;

            try
            {
                var key = new DiagnosticHintKey(
                    original,
                    kind,
                    patchMethod.Module.ModuleVersionId,
                    patchMethod.MetadataToken);
                if (DiagnosticHints.TryGetValue(key, out var existing) && !string.IsNullOrWhiteSpace(existing))
                {
                    hint = existing;
                    return true;
                }

                if (patchMethod.DeclaringType?.ContainsGenericParameters == true)
                {
                    hint =
                        "Declaring type is an open generic definition; Harmony 2.4.2 serialization omits generic type arguments and cannot reconstruct them without original registration metadata.";
                    return true;
                }

                if (kind is not (HarmonyPatchKind.Prefix or HarmonyPatchKind.Postfix))
                {
                    if (patchMethod.ContainsGenericParameters)
                    {
                        hint =
                            $"Open-generic {kind} metadata cannot be safely closed automatically after Harmony 2.4.2 serialization dropped its generic type arguments.";
                        return true;
                    }

                    return false;
                }

                if (patchMethod.IsGenericMethodDefinition && !original.ContainsGenericParameters)
                {
                    TryProveUniqueMethodClosure(original, kind, patchMethod, out _, out var analysis);
                    if (!string.IsNullOrWhiteSpace(analysis))
                    {
                        hint = analysis;
                        return true;
                    }
                }
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                _ = ex;
            }

            return false;
        }

        internal static string GetDiagnosticSummary()
        {
            bool installed;
            bool active;
            string? lastError;
            lock (InstallLock)
            {
                installed = _installed;
                active = AreHooksStillActiveNoLock();
                lastError = _lastInstallError;
            }

            var captured = Interlocked.Read(ref _capturedSnapshotCount);
            var restoredExact = Interlocked.Read(ref _restoredExactCount);
            var recoveredHistorical = Interlocked.Read(ref _recoveredHistoricalCount);
            var ambiguousHistorical = Interlocked.Read(ref _ambiguousHistoricalCount);

            var status = $"installed={installed}, hooksActive={active}, capturedSnapshots={captured}, " +
                         $"restoredExact={restoredExact}, recoveredHistorical={recoveredHistorical}, " +
                         $"ambiguousHistorical={ambiguousHistorical}";
            return string.IsNullOrWhiteSpace(lastError)
                ? status
                : $"{status}, lastError={lastError}";
        }

        internal static IReadOnlyList<string> BuildSummaryLines()
        {
            var lines = new List<string>
            {
                $"Harmony Generic Patch Compat: {GetDiagnosticSummary()}",
            };

            var exactRestored = RestoredExactRecords.Values
                .OrderBy(static r => r.TargetSignature, StringComparer.Ordinal)
                .ThenBy(static r => r.Owner, StringComparer.Ordinal)
                .ThenBy(static r => r.ClosedSignature, StringComparer.Ordinal)
                .Take(32)
                .ToArray();
            if (exactRestored.Length > 0)
            {
                lines.Add(
                    $"- Preserved closed-generic patches via snapshot ({exactRestored.Length} unique; total restores={Interlocked.Read(ref _restoredExactCount)}):");
                foreach (var item in exactRestored)
                    lines.Add(
                        $"  - [{item.Kind}] owner={item.Owner} target={item.TargetSignature} closed={item.ClosedSignature}");
            }

            var recovered = RecoveredHistoricalRecords.Values
                .OrderBy(static r => r.TargetSignature, StringComparer.Ordinal)
                .ThenBy(static r => r.Owner, StringComparer.Ordinal)
                .Take(32)
                .ToArray();
            if (recovered.Length > 0)
            {
                lines.Add($"- Strictly recovered historical generic patches ({recovered.Length}):");
                foreach (var item in recovered)
                    lines.Add(
                        $"  - [{item.Kind}] owner={item.Owner} target={item.TargetSignature} closed={item.ClosedSignature} ({item.ProofReason})");
            }

            return lines;
        }

        private static bool TryBindHarmonyInternals(out string? error)
        {
            error = null;
            if (PatchMethodField == null || MethodTokenField == null || ModuleGuidField == null)
            {
                error = "HarmonyLib.Patch private serialization fields (patchMethod/methodToken/moduleGUID) not found.";
                return false;
            }

            var harmonyAssembly = typeof(Harmony).Assembly;
            var sharedStateType = harmonyAssembly.GetType("HarmonyLib.HarmonySharedState");
            var serializationType = harmonyAssembly.GetType("HarmonyLib.PatchInfoSerialization");
            if (sharedStateType == null || serializationType == null)
            {
                error = "HarmonySharedState or PatchInfoSerialization type not found in Harmony assembly.";
                return false;
            }

            var updatePatchInfo = AccessTools.DeclaredMethod(
                sharedStateType,
                "UpdatePatchInfo",
                [typeof(MethodBase), typeof(MethodInfo), typeof(PatchInfo)]);
            var getPatchInfo = AccessTools.DeclaredMethod(
                sharedStateType,
                "GetPatchInfo",
                [typeof(MethodBase)]);
            var serialize = AccessTools.DeclaredMethod(
                serializationType,
                "Serialize",
                [typeof(PatchInfo)]);
            var deserialize = AccessTools.DeclaredMethod(
                serializationType,
                "Deserialize",
                [typeof(byte[])]);

            if (updatePatchInfo == null || getPatchInfo == null || serialize == null || deserialize == null)
            {
                error = "Expected HarmonySharedState/PatchInfoSerialization methods not found.";
                return false;
            }

            _updatePatchInfoMethod = updatePatchInfo;
            _getPatchInfoMethod = getPatchInfo;
            _serializeMethod = serialize;
            _deserializeMethod = deserialize;
            _serializeDelegate = serialize.CreateDelegate<Func<PatchInfo, byte[]>>();
            _deserializeDelegate = deserialize.CreateDelegate<Func<byte[], PatchInfo?>>();
            return true;
        }

        private static bool AreHooksStillActiveNoLock()
        {
            return _updatePatchInfoMethod != null &&
                   _getPatchInfoMethod != null &&
                   HasOwnTranspiler(_updatePatchInfoMethod, UpdatePatchInfoTranspilerMethod) &&
                   HasOwnTranspiler(_getPatchInfoMethod, GetPatchInfoTranspilerMethod);
        }

        private static bool HasOwnTranspiler(MethodBase target, MethodInfo expectedTranspiler)
        {
            try
            {
                var info = Harmony.GetPatchInfo(target);
                if (info?.Transpilers == null)
                    return false;

                foreach (var patch in info.Transpilers)
                    if (string.Equals(patch.owner, HarmonyId, StringComparison.Ordinal) &&
                        Equals(patch.PatchMethod, expectedTranspiler))
                        return true;

                return false;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return false;
            }
        }

        private static IEnumerable<CodeInstruction> UpdatePatchInfoTranspiler(
            IEnumerable<CodeInstruction> instructions)
        {
            const string operation = "[HarmonyGenericPatchCompat] HarmonySharedState.UpdatePatchInfo serialize capture";
            var originalSerialize = HarmonyIl.RequireMethod(_serializeMethod, operation);
            var replacement = HarmonyIl.RequireMethod(
                AccessTools.DeclaredMethod(typeof(HarmonyGenericPatchCompat), nameof(SerializeAndCapture)),
                operation);

            var rewriter = HarmonyIlRewriter.From(instructions);
            var report = rewriter.ReplaceInstructions(
                operation,
                instruction => instruction.Calls(originalSerialize),
                [HarmonyIl.Call(replacement)],
                code => code.Any(HarmonyIl.IsCall(replacement)));
            return rewriter.InstructionsChecked(report);
        }

        private static IEnumerable<CodeInstruction> GetPatchInfoTranspiler(
            IEnumerable<CodeInstruction> instructions)
        {
            const string operation = "[HarmonyGenericPatchCompat] HarmonySharedState.GetPatchInfo deserialize restore";
            var originalDeserialize = HarmonyIl.RequireMethod(_deserializeMethod, operation);
            var replacement = HarmonyIl.RequireMethod(
                AccessTools.DeclaredMethod(typeof(HarmonyGenericPatchCompat), nameof(DeserializeAndRestore)),
                operation);

            var rewriter = HarmonyIlRewriter.From(instructions);
            var report = rewriter.ReplaceInstructions(
                operation,
                instruction => instruction.Calls(originalDeserialize),
                [
                    new(OpCodes.Ldarg_0),
                    HarmonyIl.Call(replacement),
                ],
                code => code.Any(HarmonyIl.IsCall(replacement)));
            return rewriter.InstructionsChecked(report);
        }

        private static byte[] SerializeAndCapture(PatchInfo patchInfo)
        {
            var serialize = _serializeDelegate
                            ?? throw new InvalidOperationException("Harmony PatchInfoSerialization.Serialize unbound.");
            var bytes = serialize(patchInfo);

            if (_inExactSnapshot || bytes == null || patchInfo == null)
                return bytes!;

            _inExactSnapshot = true;
            try
            {
                var snapshot = CaptureSnapshot(patchInfo);
                if (snapshot != null)
                {
                    Snapshots.AddOrUpdate(bytes, snapshot);
                    Volatile.Write(ref _hasAnySnapshots, 1);
                    Interlocked.Increment(ref _capturedSnapshotCount);
                }
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                ReportRuntimeFailureOnce("SerializeAndCapture", ex);
            }
            finally
            {
                _inExactSnapshot = false;
            }

            return bytes;
        }

        private static PatchInfo? DeserializeAndRestore(byte[] bytes, MethodBase? original)
        {
            var deserialize = _deserializeDelegate
                              ?? throw new InvalidOperationException(
                                  "Harmony PatchInfoSerialization.Deserialize unbound.");
            var info = deserialize(bytes);

            if (info == null || bytes == null)
                return info;

            var restoredExact = false;
            if (!_inExactSnapshot && Volatile.Read(ref _hasAnySnapshots) != 0)
            {
                _inExactSnapshot = true;
                try
                {
                    if (Snapshots.TryGetValue(bytes, out var snapshot))
                        restoredExact = TryApplySnapshot(info, snapshot, original);
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    ReportRuntimeFailureOnce("DeserializeExactSnapshot", ex);
                }
                finally
                {
                    _inExactSnapshot = false;
                }
            }

            if (!_inHistoricalRecovery && original != null && !original.ContainsGenericParameters &&
                !CleanHistoricalBytes.TryGetValue(bytes, out _))
            {
                _inHistoricalRecovery = true;
                try
                {
                    if (TryRecoverHistoricalOpenGenerics(info, original, restoredExact))
                        CleanHistoricalBytes.AddOrUpdate(bytes, CleanHistoricalMarker);
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    ReportRuntimeFailureOnce("DeserializeHistoricalRecovery", ex);
                }
                finally
                {
                    _inHistoricalRecovery = false;
                }
            }

            return info;
        }

        private static GenericPatchSnapshot? CaptureSnapshot(PatchInfo info)
        {
            List<SavedGenericSlot>? slots = null;
            CollectClosedGenericSlots(HarmonyPatchKind.Prefix, info.prefixes, ref slots);
            CollectClosedGenericSlots(HarmonyPatchKind.Postfix, info.postfixes, ref slots);
            CollectClosedGenericSlots(HarmonyPatchKind.Transpiler, info.transpilers, ref slots);
            CollectClosedGenericSlots(HarmonyPatchKind.Finalizer, info.finalizers, ref slots);
            CollectClosedGenericSlots(HarmonyPatchKind.InnerPrefix, info.innerprefixes, ref slots);
            CollectClosedGenericSlots(HarmonyPatchKind.InnerPostfix, info.innerpostfixes, ref slots);

            if (slots is not { Count: > 0 })
                return null;

            return new(
                [.. slots],
                info.prefixes?.Length ?? 0,
                info.postfixes?.Length ?? 0,
                info.transpilers?.Length ?? 0,
                info.finalizers?.Length ?? 0,
                info.innerprefixes?.Length ?? 0,
                info.innerpostfixes?.Length ?? 0);
        }

        private static void CollectClosedGenericSlots(
            HarmonyPatchKind kind,
            Patch[]? patches,
            ref List<SavedGenericSlot>? slots)
        {
            if (patches == null || patches.Length == 0 || PatchMethodField == null || MethodTokenField == null ||
                ModuleGuidField == null)
                return;

            for (var i = 0; i < patches.Length; i++)
            {
                var patch = patches[i];
                if (patch == null)
                    continue;

                // Inspect only the already-materialized in-memory MethodInfo; never invoke factories or resolve tokens.
                if (PatchMethodField.GetValue(patch) is not MethodInfo rawMethod)
                    continue;

                if (rawMethod.ContainsGenericParameters)
                    continue;

                var hasClosedGenericContext =
                    rawMethod.IsGenericMethod || rawMethod.DeclaringType?.IsGenericType == true;
                if (!hasClosedGenericContext)
                    continue;

                var token = MethodTokenField.GetValue(patch) is int t ? t : rawMethod.MetadataToken;
                var guid = ModuleGuidField.GetValue(patch) as string ??
                           rawMethod.Module.ModuleVersionId.ToString();
                (slots ??= []).Add(new(kind, i, patch.owner, patch.index, token, guid, rawMethod));
            }
        }

        private static bool TryApplySnapshot(PatchInfo info, GenericPatchSnapshot snapshot, MethodBase? original)
        {
            if ((info.prefixes?.Length ?? 0) != snapshot.PrefixLen ||
                (info.postfixes?.Length ?? 0) != snapshot.PostfixLen ||
                (info.transpilers?.Length ?? 0) != snapshot.TranspilerLen ||
                (info.finalizers?.Length ?? 0) != snapshot.FinalizerLen ||
                (info.innerprefixes?.Length ?? 0) != snapshot.InnerPrefixLen ||
                (info.innerpostfixes?.Length ?? 0) != snapshot.InnerPostfixLen ||
                MethodTokenField == null ||
                ModuleGuidField == null)
                return false;

            var restoredAny = false;
            foreach (var slot in snapshot.Slots)
            {
                var patches = GetPatchArray(info, slot.Kind);
                if (patches == null || slot.ArrayIndex < 0 || slot.ArrayIndex >= patches.Length)
                    return false;

                var patch = patches[slot.ArrayIndex];
                if (patch == null ||
                    !string.Equals(patch.owner, slot.Owner, StringComparison.Ordinal) ||
                    patch.index != slot.PatchIndex)
                    return false;

                var token = MethodTokenField.GetValue(patch) is int t ? t : 0;
                var guid = ModuleGuidField.GetValue(patch) as string;
                if (token != slot.MethodToken || !string.Equals(guid, slot.ModuleGuid, StringComparison.Ordinal))
                    return false;

                patch.PatchMethod = slot.ClosedMethod;
                restoredAny = true;
            }

            if (restoredAny)
            {
                Interlocked.Increment(ref _restoredExactCount);
                if (RestoredExactRecords.Count < MaxRecoveredRecords)
                {
                    var targetSig = original != null
                        ? HarmonyPatchDiagnostics.FormatMethodSignature(original)
                        : "<unknown>";
                    foreach (var slot in snapshot.Slots)
                    {
                        if (RestoredExactRecords.Count >= MaxRecoveredRecords)
                            break;

                        var owner = slot.Owner ?? "<unknown>";
                        var closedSig = HarmonyPatchDiagnostics.FormatMethodSignature(slot.ClosedMethod);
                        var key = new ExactRestoreKey(targetSig, slot.Kind, owner, closedSig);
                        RestoredExactRecords.TryAdd(key, new(slot.Kind, owner, targetSig, closedSig));
                    }
                }
            }

            return restoredAny;
        }

        private static bool TryRecoverHistoricalOpenGenerics(
            PatchInfo info,
            MethodBase original,
            bool hadExactSnapshot)
        {
            if (PatchMethodField == null)
                return false;

            var prefixesClean =
                RecoverHistoricalCollection(HarmonyPatchKind.Prefix, info.prefixes, original, hadExactSnapshot);
            var postfixesClean =
                RecoverHistoricalCollection(HarmonyPatchKind.Postfix, info.postfixes, original, hadExactSnapshot);
            return prefixesClean && postfixesClean;
        }

        private static bool RecoverHistoricalCollection(
            HarmonyPatchKind kind,
            Patch[]? patches,
            MethodBase original,
            bool hadExactSnapshot)
        {
            if (patches == null || patches.Length == 0)
                return true;

            if (PatchMethodField == null)
                return false;

            var allClean = true;

            foreach (var patch in patches)
            {
                if (patch == null)
                    continue;

                // Skip slots already materialized (for example by exact Option 1A restoration).
                if (hadExactSnapshot &&
                    PatchMethodField.GetValue(patch) is MethodInfo
                    {
                        ContainsGenericParameters: false, DeclaringType.ContainsGenericParameters: not true,
                    })
                    continue;

                var resolved = patch.PatchMethod;
                if (resolved == null)
                {
                    allClean = false;
                    continue;
                }

                var declaringIsOpen = resolved.DeclaringType?.ContainsGenericParameters == true;
                if (!resolved.ContainsGenericParameters && !declaringIsOpen)
                    continue;

                allClean = false;
                var hintKey = new DiagnosticHintKey(
                    original,
                    kind,
                    resolved.Module.ModuleVersionId,
                    resolved.MetadataToken);

                if (declaringIsOpen)
                {
                    RecordDiagnosticHint(
                        hintKey,
                        "Declaring type is an open generic definition; Harmony 2.4.2 serialization omitted its type arguments before RitsuLib installed compat, so automatic closure is unsafe.");
                    continue;
                }

                if (!resolved.IsGenericMethodDefinition || IsLikelyFactory(resolved))
                    continue;

                if (TryProveUniqueMethodClosure(original, kind, resolved, out var closedMethod, out var detail))
                {
                    patch.PatchMethod = closedMethod;
                    Interlocked.Increment(ref _recoveredHistoricalCount);
                    if (RecoveredHistoricalRecords.Count < MaxRecoveredRecords)
                        RecoveredHistoricalRecords.TryAdd(
                            hintKey,
                            new(
                                kind,
                                patch.owner ?? "<unknown>",
                                HarmonyPatchDiagnostics.FormatMethodSignature(original),
                                HarmonyPatchDiagnostics.FormatMethodSignature(closedMethod),
                                detail ?? "strictly constrained generic parameter match"));
                }
                else if (!string.IsNullOrWhiteSpace(detail))
                {
                    if (RecordDiagnosticHint(hintKey, detail))
                        Interlocked.Increment(ref _ambiguousHistoricalCount);
                }
            }

            return allClean;
        }

        private static bool TryProveUniqueMethodClosure(
            MethodBase original,
            HarmonyPatchKind kind,
            MethodInfo openMethod,
            out MethodInfo closedMethod,
            out string? proofOrAmbiguityDetail)
        {
            closedMethod = null!;
            proofOrAmbiguityDetail = null;

            if (kind is not (HarmonyPatchKind.Prefix or HarmonyPatchKind.Postfix) ||
                !openMethod.IsStatic ||
                original.ContainsGenericParameters ||
                !openMethod.IsGenericMethodDefinition ||
                openMethod.DeclaringType?.ContainsGenericParameters == true)
                return false;

            switch (kind)
            {
                case HarmonyPatchKind.Prefix when
                    openMethod.ReturnType != typeof(void) &&
                    openMethod.ReturnType != typeof(bool):
                    proofOrAmbiguityDetail =
                        $"Prefix return type '{HarmonyPatchDiagnostics.FormatTypeName(openMethod.ReturnType)}' is not void/bool; skipped automatic closure.";
                    return false;
                case HarmonyPatchKind.Postfix when openMethod.ReturnType != typeof(void):
                    proofOrAmbiguityDetail =
                        $"Non-void Postfix return type '{HarmonyPatchDiagnostics.FormatTypeName(openMethod.ReturnType)}' uses pass-through semantics; skipped automatic closure.";
                    return false;
            }

            if (HasAnyHarmonyArgumentAttribute(openMethod))
            {
                proofOrAmbiguityDetail =
                    "Patch method, parameter, or declaring type uses [HarmonyArgument] remapping; skipped automatic closure to avoid parameter-binding ambiguity.";
                return false;
            }

            var genericParams = openMethod.GetGenericArguments();
            if (genericParams.Length == 0)
                return false;

            var provenArgs = new Type?[genericParams.Length];
            var proofReasons = new List<string>(genericParams.Length);
            var ambiguities = new List<string>();
            var conflict = false;

            var originalParams = original.GetParameters();
            var patchParams = openMethod.GetParameters();

            foreach (var param in patchParams)
            {
                var paramType = param.ParameterType;
                if (paramType.IsPointer || paramType.IsByRefLike)
                {
                    ambiguities.Add(
                        $"Parameter '{param.Name}' uses pointer/ref-struct type '{HarmonyPatchDiagnostics.FormatTypeName(paramType)}'; skipped automatic closure.");
                    continue;
                }

                var realName = param.Name ?? string.Empty;
                if (realName == "__exception")
                {
                    conflict = true;
                    break;
                }

                if (realName is "__originalMethod" or "__runOriginal" or "__args" or "__state")
                {
                    if (paramType.ContainsGenericParameters)
                    {
                        ambiguities.Add(
                            $"Generic parameter in Harmony special injection '{realName}' cannot uniquely prove original type arguments.");
                        continue;
                    }

                    if (!IsValidNonGenericSpecialInjection(original, realName, paramType))
                    {
                        conflict = true;
                        break;
                    }

                    continue;
                }

                if (realName == "__resultRef")
                {
                    if (original is not MethodInfo methodInfo || !methodInfo.ReturnType.IsByRef)
                    {
                        conflict = true;
                        break;
                    }

                    var exactRefResult = typeof(RefResult<>)
                        .MakeGenericType(methodInfo.ReturnType.GetElementType()!)
                        .MakeByRefType();
                    if (!paramType.ContainsGenericParameters)
                    {
                        if (paramType != exactRefResult)
                        {
                            conflict = true;
                            break;
                        }

                        continue;
                    }

                    if (!TryUnifyExact(paramType, exactRefResult, provenArgs, ref conflict))
                        ambiguities.Add($"Could not uniquely unify '__resultRef' parameter '{param.Name}'.");
                    else
                        proofReasons.Add("__resultRef exact match");
                    continue;
                }

                if (realName == "__result")
                {
                    if (original is not MethodInfo methodInfo || methodInfo.ReturnType == typeof(void) || param.IsOut)
                    {
                        conflict = true;
                        break;
                    }

                    var returnType = methodInfo.ReturnType;
                    if (!paramType.ContainsGenericParameters)
                    {
                        if (!IsValidNonGenericResultType(paramType, returnType))
                        {
                            conflict = true;
                            break;
                        }

                        continue;
                    }

                    if (returnType.IsByRef)
                    {
                        if (paramType.IsByRef && paramType.GetElementType() is { IsGenericMethodParameter: true } gp)
                        {
                            ambiguities.Add(
                                $"ByRef return type '{HarmonyPatchDiagnostics.FormatTypeName(returnType)}' with 'ref {gp.Name} __result' permits compatible byref-aliased closures in .NET/Harmony 2.4.2; skipped automatic closure.");
                        }
                        else
                        {
                            conflict = true;
                            break;
                        }

                        continue;
                    }

                    switch (paramType.IsByRef)
                    {
                        case true when paramType.GetElementType() is { IsGenericMethodParameter: true } gp:
                            if (returnType.IsValueType)
                            {
                                if (HasStrictNonNullableStructConstraint(gp) &&
                                    Nullable.GetUnderlyingType(returnType) == null &&
                                    !returnType.IsByRefLike)
                                {
                                    BindGenericParameter(gp, returnType, provenArgs, ref conflict);
                                    proofReasons.Add($"constrained ref __result ({gp.Name}={returnType.Name})");
                                }
                                else if (!IsTypeExcludedByConstraints(gp, returnType) &&
                                         !IsTypeExcludedByConstraints(gp, typeof(object)))
                                {
                                    ambiguities.Add(
                                        $"Unconstrained generic parameter '{gp.Name}' on 'ref {gp.Name} __result' for value-type return '{HarmonyPatchDiagnostics.FormatTypeName(returnType)}' permits both '{HarmonyPatchDiagnostics.FormatTypeName(returnType)}' and 'System.Object' (boxed ref __result) in Harmony 2.4.2; skipped automatic closure to preserve third-party semantics.");
                                }
                                else
                                {
                                    ambiguities.Add(
                                        $"Generic parameter '{gp.Name}' on 'ref {gp.Name} __result' for value-type return '{HarmonyPatchDiagnostics.FormatTypeName(returnType)}' cannot be proven uniquely bound (constraints may exclude the value type or allow boxed/interface closures); skipped automatic closure.");
                                }
                            }
                            else if (IsUniqueForSealedClass(gp, returnType))
                            {
                                BindGenericParameter(gp, returnType, provenArgs, ref conflict);
                                proofReasons.Add($"uniquely constrained ref __result ({gp.Name}={returnType.Name})");
                            }
                            else
                            {
                                ambiguities.Add(
                                    $"Generic parameter '{gp.Name}' on 'ref {gp.Name} __result' for return '{HarmonyPatchDiagnostics.FormatTypeName(returnType)}' cannot be proven uniquely bound; skipped automatic closure.");
                            }

                            break;
                        case false when paramType.IsGenericMethodParameter:
                            if (IsUniqueForType(paramType, returnType))
                            {
                                BindGenericParameter(paramType, returnType, provenArgs, ref conflict);
                                proofReasons.Add(
                                    $"uniquely constrained __result ({paramType.Name}={returnType.Name})");
                            }
                            else
                            {
                                ambiguities.Add(
                                    $"Generic parameter '{paramType.Name}' on value-passed '__result' cannot be proven uniquely bound; skipped automatic closure.");
                            }

                            break;
                        default:
                            ambiguities.Add(
                                $"Complex generic '__result' shape '{HarmonyPatchDiagnostics.FormatTypeName(paramType)}' cannot be proven unique.");
                            break;
                    }

                    continue;
                }

                if (realName == "__instance")
                {
                    if (original.IsStatic || original.DeclaringType == null || param.IsOut)
                    {
                        conflict = true;
                        break;
                    }

                    var declType = original.DeclaringType;
                    if (!paramType.ContainsGenericParameters)
                    {
                        if (!IsValidNonGenericInstanceType(paramType, declType))
                        {
                            conflict = true;
                            break;
                        }

                        continue;
                    }

                    ambiguities.Add(
                        $"Generic '__instance' parameter '{HarmonyPatchDiagnostics.FormatTypeName(paramType)}' cannot be uniquely proven from Harmony 2.4.2 metadata (Harmony does not enforce strict type equality on __instance); skipped automatic closure.");

                    continue;
                }

                if (realName.StartsWith("___", StringComparison.Ordinal))
                {
                    if (!TryResolveFieldInjection(original, realName, out var fieldInfo))
                    {
                        conflict = true;
                        break;
                    }

                    if (!paramType.ContainsGenericParameters)
                    {
                        if (!IsValidNonGenericFieldType(paramType, fieldInfo.FieldType))
                        {
                            conflict = true;
                            break;
                        }

                        continue;
                    }

                    ambiguities.Add(
                        $"Generic field injection '{realName}' cannot be uniquely proven without registration metadata.");
                    continue;
                }

                if (TryResolveOriginalParameter(realName, originalParams, out var origParam))
                {
                    var origType = origParam.ParameterType;
                    if (!paramType.ContainsGenericParameters)
                    {
                        if (!IsValidNonGenericOriginalParamType(paramType, origType))
                        {
                            conflict = true;
                            break;
                        }

                        continue;
                    }

                    ambiguities.Add(
                        $"Generic parameter in bound argument '{realName}' cannot be uniquely proven from Harmony 2.4.2 metadata (Harmony permits multiple compatible/byref-aliased closures); skipped automatic closure.");
                    continue;
                }

                conflict = true;
                break;
            }

            if (conflict)
            {
                proofOrAmbiguityDetail =
                    "Conflicting generic parameter bindings detected against target signature; skipped automatic closure.";
                return false;
            }

            if (ambiguities.Count > 0)
            {
                proofOrAmbiguityDetail = string.Join(" ", ambiguities.Distinct(StringComparer.Ordinal));
                return false;
            }

            for (var i = 0; i < provenArgs.Length; i++)
                if (provenArgs[i] == null)
                {
                    proofOrAmbiguityDetail =
                        $"Generic type parameter '{genericParams[i].Name}' is not uniquely constrained by any Harmony-bound parameter; skipped automatic closure.";
                    return false;
                }

            try
            {
                var candidate = openMethod.MakeGenericMethod(provenArgs!);
                if (candidate.ContainsGenericParameters || !ValidateClosedPatchSignature(original, kind, candidate))
                {
                    proofOrAmbiguityDetail =
                        "Constructed generic closure failed Harmony signature validation; skipped automatic closure.";
                    return false;
                }

                closedMethod = candidate;
                proofOrAmbiguityDetail = string.Join(", ", proofReasons.Distinct(StringComparer.Ordinal));
                return true;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                proofOrAmbiguityDetail =
                    $"Generic constraints rejected candidate closure: {HarmonyPatchDiagnostics.SafeFormatExceptionSummary(ex)}";
                return false;
            }
        }

        private static bool TryUnifyExact(
            Type pattern,
            Type concrete,
            Type?[] provenArgs,
            ref bool conflict)
        {
            if (pattern.IsGenericMethodParameter)
            {
                BindGenericParameter(pattern, concrete, provenArgs, ref conflict);
                return !conflict;
            }

            if (pattern.IsByRef)
                return concrete.IsByRef &&
                       TryUnifyExact(pattern.GetElementType()!, concrete.GetElementType()!, provenArgs, ref conflict);

            if (pattern.IsArray)
                return concrete.IsArray &&
                       pattern.GetArrayRank() == concrete.GetArrayRank() &&
                       TryUnifyExact(pattern.GetElementType()!, concrete.GetElementType()!, provenArgs, ref conflict);

            if (pattern.IsGenericType)
            {
                if (!concrete.IsGenericType ||
                    pattern.GetGenericTypeDefinition() != concrete.GetGenericTypeDefinition())
                    return false;

                var pArgs = pattern.GetGenericArguments();
                var cArgs = concrete.GetGenericArguments();
                if (pArgs.Length != cArgs.Length)
                    return false;

                for (var i = 0; i < pArgs.Length; i++)
                    if (!TryUnifyExact(pArgs[i], cArgs[i], provenArgs, ref conflict))
                        return false;

                return true;
            }

            return pattern == concrete;
        }

        private static void BindGenericParameter(
            Type genericParam,
            Type candidate,
            Type?[] provenArgs,
            ref bool conflict)
        {
            var pos = genericParam.GenericParameterPosition;
            if (pos < 0 || pos >= provenArgs.Length)
            {
                conflict = true;
                return;
            }

            if (provenArgs[pos] == null)
                provenArgs[pos] = candidate;
            else if (provenArgs[pos] != candidate)
                conflict = true;
        }

        private static bool IsTypeExcludedByConstraints(Type genericParam, Type candidate)
        {
            var attrs = genericParam.GenericParameterAttributes;
            if ((attrs & GenericParameterAttributes.NotNullableValueTypeConstraint) != 0)
                if (!candidate.IsValueType || Nullable.GetUnderlyingType(candidate) != null)
                    return true;

            if ((attrs & GenericParameterAttributes.ReferenceTypeConstraint) != 0 && candidate.IsValueType)
                return true;

            if ((attrs & GenericParameterAttributes.DefaultConstructorConstraint) != 0 &&
                !candidate.IsValueType &&
                (candidate.IsAbstract || candidate.GetConstructor(Type.EmptyTypes) == null))
                return true;

            foreach (var constraint in genericParam.GetGenericParameterConstraints())
            {
                if (constraint == typeof(object))
                    continue;
                if (constraint.ContainsGenericParameters)
                    continue;
                if (!constraint.IsAssignableFrom(candidate))
                    return true;
            }

            return false;
        }

        private static bool HasStrictNonNullableStructConstraint(Type genericParam)
        {
            return (genericParam.GenericParameterAttributes &
                    GenericParameterAttributes.NotNullableValueTypeConstraint) != 0;
        }

        private static bool HasConcreteClassConstraint(Type genericParam)
        {
            foreach (var constraint in genericParam.GetGenericParameterConstraints())
                if (constraint is { IsClass: true, ContainsGenericParameters: false } &&
                    constraint != typeof(object) &&
                    constraint != typeof(ValueType) &&
                    constraint != typeof(Enum) &&
                    constraint != typeof(Array))
                    return true;

            return false;
        }

        private static bool IsUniqueForSealedClass(Type genericParam, Type concrete)
        {
            if (concrete.IsValueType ||
                concrete.IsArray ||
                concrete.IsPointer ||
                concrete.IsByRefLike ||
                concrete.IsInterface ||
                concrete.IsAbstract ||
                !concrete.IsSealed ||
                typeof(Delegate).IsAssignableFrom(concrete))
                return false;

            // Require a concrete class constraint (excluding object/Array/ValueType/Enum) so no interface
            // (including covariant/contravariant generic interfaces) can ever satisfy genericParam.
            if (!HasConcreteClassConstraint(genericParam))
                return false;

            if (!IsTypeExcludedByConstraints(genericParam, typeof(object)))
                return false;

            for (var baseType = concrete.BaseType; baseType != null; baseType = baseType.BaseType)
                if (!IsTypeExcludedByConstraints(genericParam, baseType))
                    return false;

            return true;
        }

        private static bool IsUniqueForType(Type genericParam, Type concrete)
        {
            if (concrete.IsValueType)
                return Nullable.GetUnderlyingType(concrete) == null &&
                       !concrete.IsByRefLike &&
                       HasStrictNonNullableStructConstraint(genericParam);

            return IsUniqueForSealedClass(genericParam, concrete);
        }

        private static bool ValidateClosedPatchSignature(
            MethodBase original,
            HarmonyPatchKind kind,
            MethodInfo closedPatch)
        {
            if (!closedPatch.IsStatic || kind is not (HarmonyPatchKind.Prefix or HarmonyPatchKind.Postfix))
                return false;

            var returnType = original is MethodInfo mi ? mi.ReturnType : typeof(void);
            var validReturn = kind == HarmonyPatchKind.Prefix
                ? closedPatch.ReturnType == typeof(void) || closedPatch.ReturnType == typeof(bool)
                : closedPatch.ReturnType == typeof(void);
            if (!validReturn)
                return false;

            var originalParams = original.GetParameters();
            foreach (var param in closedPatch.GetParameters())
            {
                var realName = param.Name ?? string.Empty;
                switch (realName)
                {
                    case "__exception":
                        return false;
                    case "__originalMethod":
                    case "__runOriginal":
                    case "__args":
                    case "__state":
                        if (!IsValidNonGenericSpecialInjection(original, realName, param.ParameterType))
                            return false;
                        break;
                    case "__result":
                    {
                        if (returnType == typeof(void) || param.IsOut)
                            return false;

                        if (!IsValidNonGenericResultType(param.ParameterType, returnType))
                            return false;
                        break;
                    }
                    case "__resultRef":
                    {
                        if (!returnType.IsByRef)
                            return false;

                        var expected = typeof(RefResult<>)
                            .MakeGenericType(returnType.GetElementType()!)
                            .MakeByRefType();
                        if (param.ParameterType != expected)
                            return false;
                        break;
                    }
                    case "__instance":
                    {
                        if (original.IsStatic || original.DeclaringType == null || param.IsOut)
                            return false;

                        if (!IsValidNonGenericInstanceType(param.ParameterType, original.DeclaringType))
                            return false;
                        break;
                    }
                    default:
                    {
                        if (realName.StartsWith("___", StringComparison.Ordinal))
                        {
                            if (!TryResolveFieldInjection(original, realName, out var fieldInfo) ||
                                !IsValidNonGenericFieldType(param.ParameterType, fieldInfo.FieldType))
                                return false;
                            break;
                        }

                        if (!TryResolveOriginalParameter(realName, originalParams, out var origParam))
                            return false;

                        if (!IsValidNonGenericOriginalParamType(param.ParameterType, origParam.ParameterType))
                            return false;
                        break;
                    }
                }
            }

            return true;
        }

        private static bool HasAnyHarmonyArgumentAttribute(MethodInfo patchMethod)
        {
            try
            {
                if (HasHarmonyArgumentData(patchMethod.GetCustomAttributesData()))
                    return true;

                for (var type = patchMethod.DeclaringType; type != null; type = type.BaseType)
                    if (HasHarmonyArgumentData(type.GetCustomAttributesData()))
                        return true;

                foreach (var param in patchMethod.GetParameters())
                    if (HasHarmonyArgumentData(param.GetCustomAttributesData()))
                        return true;

                return false;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                _ = ex;
                // Fail closed if custom attribute metadata cannot be inspected cleanly.
                return true;
            }

            static bool HasHarmonyArgumentData(IList<CustomAttributeData> attributes)
            {
                foreach (var attr in attributes)
                    for (var attrType = attr.AttributeType; attrType != null; attrType = attrType.BaseType)
                        if (attrType == typeof(HarmonyArgument) ||
                            string.Equals(attrType.Name, "HarmonyArgument", StringComparison.Ordinal))
                            return true;

                return false;
            }
        }

        private static bool IsValidNonGenericSpecialInjection(MethodBase original, string realName, Type paramType)
        {
            return realName switch
            {
                "__originalMethod" => !paramType.IsByRef &&
                                      typeof(MethodBase).IsAssignableFrom(paramType) &&
                                      paramType.IsInstanceOfType(original),
                "__runOriginal" => paramType == typeof(bool),
                "__args" => paramType == typeof(object[]),
                "__state" => true,
                _ => false,
            };
        }

        private static bool IsValidNonGenericResultType(Type patchParamType, Type returnType)
        {
            if (returnType.IsByRef)
                return patchParamType == returnType;

            if (returnType.IsValueType)
                return patchParamType.IsByRef
                    ? patchParamType == returnType.MakeByRefType() || patchParamType == typeof(object).MakeByRefType()
                    : patchParamType == returnType || patchParamType == typeof(object);

            if (patchParamType.IsByRef)
                return patchParamType == returnType.MakeByRefType();

            return patchParamType.IsAssignableFrom(returnType);
        }

        private static bool IsValidNonGenericInstanceType(Type patchParamType, Type declaringType)
        {
            if (declaringType.IsValueType)
                return patchParamType == declaringType ||
                       patchParamType == typeof(object) ||
                       patchParamType == declaringType.MakeByRefType() ||
                       patchParamType == typeof(object).MakeByRefType();

            return patchParamType.IsByRef
                ? patchParamType == declaringType.MakeByRefType()
                : patchParamType.IsAssignableFrom(declaringType);
        }

        private static bool TryResolveFieldInjection(
            MethodBase original,
            string realName,
            out FieldInfo fieldInfo)
        {
            fieldInfo = null!;
            var fieldName = realName[3..];
            if (original.DeclaringType == null || string.IsNullOrEmpty(fieldName))
                return false;

            FieldInfo? resolved;
            if (fieldName.All(char.IsDigit))
            {
                if (!int.TryParse(fieldName, NumberStyles.None, CultureInfo.InvariantCulture, out var fieldIndex))
                    return false;
                resolved = AccessTools.DeclaredField(original.DeclaringType, fieldIndex);
            }
            else
            {
                resolved = AccessTools.Field(original.DeclaringType, fieldName);
            }

            if (resolved == null || (!resolved.IsStatic && original.IsStatic))
                return false;

            if (resolved.FieldType.IsPointer || resolved.FieldType.IsByRefLike)
                return false;

            fieldInfo = resolved;
            return true;
        }

        private static bool IsValidNonGenericFieldType(Type patchParamType, Type fieldType)
        {
            if (patchParamType.IsByRef)
                return patchParamType.GetElementType() == fieldType;

            return fieldType.IsValueType
                ? patchParamType == fieldType
                : patchParamType.IsAssignableFrom(fieldType);
        }

        private static bool IsValidNonGenericOriginalParamType(Type patchParamType, Type originalParamType)
        {
            var origElem = originalParamType.IsByRef ? originalParamType.GetElementType()! : originalParamType;
            var patchElem = patchParamType.IsByRef ? patchParamType.GetElementType()! : patchParamType;

            if (origElem.IsValueType)
                return patchElem.IsValueType
                    ? patchElem == origElem
                    : patchElem.IsAssignableFrom(origElem);

            if (patchParamType.IsByRef)
                return patchElem == origElem;

            return patchParamType.IsAssignableFrom(origElem);
        }

        private static bool TryResolveOriginalParameter(
            string realName,
            ParameterInfo[] originalParams,
            out ParameterInfo matched)
        {
            matched = null!;
            if (realName.StartsWith("__", StringComparison.Ordinal))
            {
                if (int.TryParse(realName.AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out var idx) &&
                    idx >= 0 && idx < originalParams.Length)
                {
                    matched = originalParams[idx];
                    return true;
                }

                return false;
            }

            foreach (var orig in originalParams)
                if (string.Equals(orig.Name, realName, StringComparison.Ordinal))
                {
                    matched = orig;
                    return true;
                }

            return false;
        }

        private static bool IsLikelyFactory(MethodInfo method)
        {
            if (!method.IsStatic)
                return false;

            if (method.ReturnType != typeof(MethodInfo) && method.ReturnType != typeof(DynamicMethod))
                return false;

            var parameters = method.GetParameters();
            return parameters.Length == 1 && parameters[0].ParameterType == typeof(MethodBase);
        }

        private static Patch[]? GetPatchArray(PatchInfo info, HarmonyPatchKind kind)
        {
            return kind switch
            {
                HarmonyPatchKind.Prefix => info.prefixes,
                HarmonyPatchKind.Postfix => info.postfixes,
                HarmonyPatchKind.Transpiler => info.transpilers,
                HarmonyPatchKind.Finalizer => info.finalizers,
                HarmonyPatchKind.InnerPrefix => info.innerprefixes,
                HarmonyPatchKind.InnerPostfix => info.innerpostfixes,
                _ => null,
            };
        }

        private static bool RecordDiagnosticHint(DiagnosticHintKey key, string hint)
        {
            if (DiagnosticHints.ContainsKey(key) || DiagnosticHints.Count >= MaxDiagnosticHints)
                return false;

            return DiagnosticHints.TryAdd(key, hint);
        }

        private static void ReportRuntimeFailureOnce(string stage, Exception ex)
        {
            if (Interlocked.Exchange(ref _reportedRuntimeFailure, 1) != 0)
                return;

            var detail = HarmonyPatchDiagnostics.SafeFormatExceptionSummary(ex);
            RitsuLibFramework.Logger.Warn(
                $"[HarmonyGenericPatchCompat] {stage} encountered a recoverable error; falling back to default Harmony behavior: {detail}");
        }

        private static void RecordDegradedDiagnostic(string reason)
        {
            RitsuDiagnosticStore.RecordIssue(new(
                RitsuDiagnosticSeverity.Warning,
                RitsuDiagnosticCategory.FrameworkDegradedFeature,
                RitsuDiagnosticConfidence.High,
                false,
                "harmony_generic_patch_compat_degraded",
                "HarmonyGenericPatchCompat",
                "Harmony closed-generic patch preservation degraded",
                $"HarmonyGenericPatchCompat could not fully activate ({reason}). Closed-generic third-party patches may lose generic type arguments during Harmony serialization.",
                TechnicalDetails: GetDiagnosticSummary()));
        }

        private readonly record struct DiagnosticHintKey(
            MethodBase Original,
            HarmonyPatchKind Kind,
            Guid ModuleVersionId,
            int MetadataToken);

        private sealed record SavedGenericSlot(
            HarmonyPatchKind Kind,
            int ArrayIndex,
            string? Owner,
            int PatchIndex,
            int MethodToken,
            string? ModuleGuid,
            MethodInfo ClosedMethod);

        private sealed record GenericPatchSnapshot(
            SavedGenericSlot[] Slots,
            int PrefixLen,
            int PostfixLen,
            int TranspilerLen,
            int FinalizerLen,
            int InnerPrefixLen,
            int InnerPostfixLen);

        private sealed record RecoveredHistoricalRecord(
            HarmonyPatchKind Kind,
            string Owner,
            string TargetSignature,
            string ClosedSignature,
            string ProofReason);

        private readonly record struct ExactRestoreKey(
            string TargetSignature,
            HarmonyPatchKind Kind,
            string Owner,
            string ClosedSignature);

        private sealed record RestoredExactRecord(
            HarmonyPatchKind Kind,
            string Owner,
            string TargetSignature,
            string ClosedSignature);
    }
}

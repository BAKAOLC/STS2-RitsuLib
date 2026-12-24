using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using STS2RitsuLib.Diagnostics;
using STS2RitsuLib.Patching.Diagnostics;
using STS2RitsuLib.Patching.Models;
using STS2RitsuLib.Utils.HarmonyIl;

namespace STS2RitsuLib.Patching.Core
{
    internal enum PatchRegistrationKind
    {
        Static = 0,
        Dynamic = 1,
    }

    internal readonly record struct PatchRegistrationKey(PatchRegistrationKind Kind, string Id);

    internal sealed record RecordedPatchFailureDiagnostic(
        PatchRegistrationKey Key,
        bool IsCritical,
        string Area,
        string PatchId,
        PatchFailureDiagnosticReport Report);

    internal enum PatchApplyState
    {
        NotAttempted = 0,
        Applied = 1,
        Failed = 2,
        Uncertain = 3,
        Applying = 4,
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Owns one Harmony instance and manages the registration, application, and removal of static and dynamic patches.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         持有一个 Harmony 实例，并管理静态和动态补丁的注册、应用与移除。
    ///     </para>
    /// </summary>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         Static patches merge class and method Harmony annotations using Harmony's native rules while keeping
    ///         their registered targets. Dynamic patches use the supplied <see cref="HarmonyMethod" /> instances directly.
    ///         Batch targets are protected from inlining before any wrapper in that batch is compiled.
    ///         Patches for the same original are committed together in registration order; when a combined batch
    ///         cannot be applied before mutating Harmony state, patches are retried individually to retain per-patch
    ///         failure reporting and critical rollback behavior.
    ///         Intercepted Harmony entrypoints remain in use so host-managed deferred patch queues are preserved.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         静态补丁按 Harmony 原生规则合并类级和方法级标注，并保留注册的目标。
    ///         动态补丁直接使用传入的 <see cref="HarmonyMethod" /> 实例。
    ///         批次中的目标会在编译任何补丁包装器前禁用内联。
    ///         同一原方法的补丁按注册顺序合并提交；若合并批次在修改 Harmony 状态前无法应用，则逐项重试以保留每个补丁的失败报告及严重失败回滚行为。
    ///         Harmony 入口被拦截时继续通过该入口应用，保留宿主管理的延迟补丁队列。
    ///     </para>
    /// </remarks>
    /// <param name="patcherId">
    ///     <para xml:lang="en">Harmony ID, which must be unique for each logical patcher.</para>
    ///     <para xml:lang="zh-CN">Harmony ID；每个逻辑补丁器必须使用唯一值。</para>
    /// </param>
    /// <param name="logger">
    ///     <para xml:lang="en">Logger used for patch diagnostics.</para>
    ///     <para xml:lang="zh-CN">用于记录补丁诊断信息的日志器。</para>
    /// </param>
    /// <param name="patcherName">
    ///     <para xml:lang="en">Optional display name included in the log prefix.</para>
    ///     <para xml:lang="zh-CN">包含在日志前缀中的可选显示名称。</para>
    /// </param>
    public class ModPatcher(string patcherId, Logger logger, string patcherName = "")
    {
        [ThreadStatic] private static HashSet<MethodBase>? _threadActiveMutatingTargets;

        private readonly Lock _operationGate = new();
        private readonly Dictionary<PatchRegistrationKey, object> _activeDynamicReservations = [];
        private readonly Dictionary<PatchRegistrationKey, object> _activeStaticReservations = [];
        private readonly Dictionary<string, IDisposable> _dynamicPatchLifetimeLeases = [];
        private readonly Harmony _harmony = new(patcherId);

        private readonly string _logPrefix =
            string.IsNullOrEmpty(patcherName) ? "[Patcher] " : $"[Patcher - {patcherName}] ";

        private readonly ConcurrentDictionary<PatchRegistrationKey, PatchApplyState> _patchStates = new();
        private readonly List<PatchFailureDetail> _recordedFailureDetails = [];

        private readonly Dictionary<PatchRegistrationKey, RecordedPatchFailureDiagnostic> _recordedFailureDiagnostics =
            [];

        private bool _applyingPatchAll;

        private readonly Dictionary<ModPatchInfo, MethodBase?> _resolvedStaticTargets = [];
        private readonly Dictionary<Type, HarmonyPatchBatch.Methods> _staticPatchMethods = [];
        private readonly List<DynamicPatchInfo> _registeredDynamicPatches = [];
        private readonly List<ModPatchInfo> _registeredPatches = [];
        private readonly Dictionary<PatchRegistrationKey, Exception> _targetPreparationFailures = [];
        private readonly HashSet<MethodBase> _uncertainTargets = [];

        /// <summary>
        ///     <para xml:lang="en">Gets the Harmony ID supplied to the constructor.</para>
        ///     <para xml:lang="zh-CN">获取传入构造函数的 Harmony ID。</para>
        /// </summary>
        public string PatcherId => patcherId;

        /// <summary>
        ///     <para xml:lang="en">Optional display name included in log prefixes, or an empty string when omitted.</para>
        ///     <para xml:lang="zh-CN">包含在日志前缀中的可选显示名称；未提供时为空字符串。</para>
        /// </summary>
        public string PatcherName => patcherName;

        /// <summary>
        ///     <para xml:lang="en">Gets the logger associated with this patcher.</para>
        ///     <para xml:lang="zh-CN">获取与此补丁器关联的日志器。</para>
        /// </summary>
        public Logger Logger => logger;

        /// <summary>
        ///     <para xml:lang="en">Gets the number of registered static patches.</para>
        ///     <para xml:lang="zh-CN">获取已注册静态补丁的数量。</para>
        /// </summary>
        public int RegisteredPatchCount
        {
            get
            {
                lock (_operationGate)
                {
                    return _registeredPatches.Count;
                }
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the number of registered dynamic patches.</para>
        ///     <para xml:lang="zh-CN">获取已注册动态补丁的数量。</para>
        /// </summary>
        public int RegisteredDynamicPatchCount
        {
            get
            {
                lock (_operationGate)
                {
                    return _registeredDynamicPatches.Count;
                }
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the number of patches currently marked as applied.</para>
        ///     <para xml:lang="zh-CN">获取当前标记为已应用的补丁数量。</para>
        /// </summary>
        public int AppliedPatchCount => _patchStates.Count(static kvp => kvp.Value == PatchApplyState.Applied);

        /// <summary>
        ///     <para xml:lang="en">Read-only view of all registered static patch definitions.</para>
        ///     <para xml:lang="zh-CN">所有已注册静态补丁定义的只读视图。</para>
        /// </summary>
        public IReadOnlyList<ModPatchInfo> RegisteredPatches
        {
            get
            {
                lock (_operationGate)
                {
                    return [.. _registeredPatches];
                }
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Gets whether <see cref="PatchAll" /> completed without a critical failure.</para>
        ///     <para xml:lang="zh-CN">获取 <see cref="PatchAll" /> 是否已完成且未发生严重失败。</para>
        /// </summary>
        public bool IsApplied { get; private set; }

        internal bool TryGetPatchApplyState(PatchRegistrationKey key, out PatchApplyState state)
        {
            return _patchStates.TryGetValue(key, out state);
        }

        internal PatchApplyState GetPatchApplyState(PatchRegistrationKey key)
        {
            return _patchStates.GetValueOrDefault(key, PatchApplyState.NotAttempted);
        }

        internal IReadOnlyList<PatchFailureDetail> GetRecordedFailureDetailsSnapshot()
        {
            lock (_operationGate)
            {
                return [.. _recordedFailureDetails];
            }
        }

        internal bool TryGetPatchFailureDiagnostic(
            PatchRegistrationKey key,
            out PatchFailureDiagnosticReport report)
        {
            lock (_operationGate)
            {
                if (_recordedFailureDiagnostics.TryGetValue(key, out var recorded))
                {
                    report = recorded.Report;
                    return true;
                }
            }

            report = null!;
            return false;
        }

        internal bool IsStaticPatchTargetUncertain(PatchRegistrationKey key)
        {
            if (key.Kind != PatchRegistrationKind.Static)
                return false;

            lock (_operationGate)
            {
                var patchInfo = _registeredPatches.FirstOrDefault(p =>
                    string.Equals(p.Id, key.Id, StringComparison.Ordinal));
                if (patchInfo == null)
                    return false;

                try
                {
                    var original = GetOriginalMethod(patchInfo);
                    return original != null && _uncertainTargets.Contains(original);
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    _ = ex;
                    return false;
                }
            }
        }

        internal IReadOnlyList<RecordedPatchFailureDiagnostic> GetRecordedFailureDiagnosticsSnapshot()
        {
            lock (_operationGate)
            {
                return [.. _recordedFailureDiagnostics.Values];
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a static patch. Duplicate IDs are skipped; registration after <see cref="PatchAll" />
        ///         succeeds throws <see cref="InvalidOperationException" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册静态补丁。重复的 ID 会被跳过；在 <see cref="PatchAll" /> 成功后注册会抛出
        ///         <see cref="InvalidOperationException" />。
        ///     </para>
        /// </summary>
        /// <param name="modPatchInfo">
        ///     <para xml:lang="en">Static patch definition to register.</para>
        ///     <para xml:lang="zh-CN">要注册的静态补丁定义。</para>
        /// </param>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en"><see cref="PatchAll" /> has already succeeded for this patcher.</para>
        ///     <para xml:lang="zh-CN">此补丁器已成功执行过 <see cref="PatchAll" />。</para>
        /// </exception>
        public void RegisterPatch(ModPatchInfo modPatchInfo)
        {
            lock (_operationGate)
            {
                if (IsApplied)
                {
                    logger.ErrorNoTrace(
                        $"{_logPrefix}Cannot register patch '{modPatchInfo.Id}': Patches have already been applied");
                    throw new InvalidOperationException("Cannot register patches after they have been applied");
                }

                if (_registeredPatches.Any(p => p.Id == modPatchInfo.Id))
                {
                    logger.Warn($"{_logPrefix}Patch '{modPatchInfo.Id}' already registered, skipping duplicate");
                    return;
                }

                PatchLog.Bind(modPatchInfo.PatchType, logger);

                _registeredPatches.Add(modPatchInfo);
            }

            logger.Debug($"{_logPrefix}Registered patch: {modPatchInfo.Id} - {modPatchInfo.Description}");
        }

        /// <summary>
        ///     <para xml:lang="en">Registers each patch in <paramref name="patches" />.</para>
        ///     <para xml:lang="zh-CN">注册 <paramref name="patches" /> 中的每个补丁。</para>
        /// </summary>
        /// <param name="patches">
        ///     <para xml:lang="en">Static patch definitions to register in order.</para>
        ///     <para xml:lang="zh-CN">按顺序注册的静态补丁定义集合。</para>
        /// </param>
        public void RegisterPatches(params ReadOnlySpan<ModPatchInfo> patches)
        {
            foreach (var patch in patches) RegisterPatch(patch);
        }

        /// <summary>
        ///     <para xml:lang="en">Registers a dynamic patch. Duplicate IDs are skipped.</para>
        ///     <para xml:lang="zh-CN">注册动态补丁。重复的 ID 会被跳过。</para>
        /// </summary>
        /// <param name="dynamicPatchInfo">
        ///     <para xml:lang="en">Dynamic patch definition to register.</para>
        ///     <para xml:lang="zh-CN">要注册的动态补丁定义。</para>
        /// </param>
        public void RegisterDynamicPatch(DynamicPatchInfo dynamicPatchInfo)
        {
            ArgumentNullException.ThrowIfNull(dynamicPatchInfo);

            lock (_operationGate)
            {
                if (_registeredDynamicPatches.Any(p => p.Id == dynamicPatchInfo.Id))
                {
                    logger.Warn(
                        $"{_logPrefix}Dynamic patch '{dynamicPatchInfo.Id}' already registered, skipping duplicate");
                    return;
                }

                _registeredDynamicPatches.Add(dynamicPatchInfo);
            }

            logger.Debug(
                $"{_logPrefix}Registered dynamic patch: {dynamicPatchInfo.Id} - {dynamicPatchInfo.Description}");
        }

        /// <summary>
        ///     <para xml:lang="en">Registers each patch in <paramref name="dynamicPatches" />.</para>
        ///     <para xml:lang="zh-CN">注册 <paramref name="dynamicPatches" /> 中的每个补丁。</para>
        /// </summary>
        /// <param name="dynamicPatches">
        ///     <para xml:lang="en">Dynamic patch definitions to register in order.</para>
        ///     <para xml:lang="zh-CN">按顺序注册的动态补丁定义集合。</para>
        /// </param>
        public void RegisterDynamicPatches(params ReadOnlySpan<DynamicPatchInfo> dynamicPatches)
        {
            foreach (var patch in dynamicPatches) RegisterDynamicPatch(patch);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers and immediately applies previously unregistered dynamic patch IDs, or applies/retries
        ///         previously registered equivalent definitions that are not yet applied. Already-applied IDs and
        ///         duplicate IDs with conflicting definitions are skipped. When a critical patch fails and
        ///         <paramref name="rollbackOnCriticalFailure" /> is <see langword="true" />, attempts to remove all
        ///         patches owned by this patcher.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册并立即应用此前未注册 ID 的动态补丁，或应用/重试已注册但尚未应用的等价定义；已应用的 ID 以及
        ///         定义冲突的重复 ID 会被跳过。严重补丁失败且 <paramref name="rollbackOnCriticalFailure" /> 为
        ///         <see langword="true" /> 时，尝试移除此补丁器拥有的所有补丁。
        ///     </para>
        /// </summary>
        /// <param name="dynamicPatches">
        ///     <para xml:lang="en">Dynamic patch definitions to register and apply.</para>
        ///     <para xml:lang="zh-CN">要注册并立即应用的动态补丁定义集合。</para>
        /// </param>
        /// <param name="rollbackOnCriticalFailure">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, calls <see cref="UnpatchAll" /> if any critical patch in the batch fails.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时，若批次中任一严重补丁失败则调用 <see cref="UnpatchAll" /> 回滚。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="false" /> when any critical patch fails; otherwise <see langword="true" />.</para>
        ///     <para xml:lang="zh-CN">任何严重补丁失败时为 <see langword="false" />；否则为 <see langword="true" />。</para>
        /// </returns>
        public bool ApplyDynamicPatches(IEnumerable<DynamicPatchInfo> dynamicPatches,
            bool rollbackOnCriticalFailure = false)
        {
            return ApplyDynamicPatchesInternal(dynamicPatches, rollbackOnCriticalFailure);
        }

        internal bool ApplyDynamicPatchesInternal(IEnumerable<DynamicPatchInfo> dynamicPatches,
            bool autoRollbackOnCriticalFailure)
        {
            ArgumentNullException.ThrowIfNull(dynamicPatches);

            var candidates = dynamicPatches.ToArray();
            if (candidates.Length == 0)
                return true;

            foreach (var candidate in candidates)
                ArgumentNullException.ThrowIfNull(candidate);

            lock (_operationGate)
            {
                return ApplyDynamicPatchesLocked(candidates, autoRollbackOnCriticalFailure);
            }
        }

        private bool ApplyDynamicPatchesLocked(DynamicPatchInfo[] candidates, bool autoRollbackOnCriticalFailure)
        {
            var patches = new List<DynamicPatchInfo>(candidates.Length);
            var reservedStates = new List<(PatchRegistrationKey Key, PatchApplyState PreviousState)>(candidates.Length);
            var reservationToken = new object();
            var seenBatchIds = new HashSet<string>(StringComparer.Ordinal);
            var uncertainCriticalFailures = 0;
            var uncertainOptionalFailures = 0;

            Dictionary<DynamicPatchInfo, DynamicApplyOutcome> patchResults;
            DynamicPatchInfo[] patchArray;
            try
            {
                foreach (var candidate in candidates)
                {
                    if (!seenBatchIds.Add(candidate.Id))
                        continue;

                    var existingIndex = _registeredDynamicPatches.FindIndex(p => p.Id == candidate.Id);
                    var effectivePatch = candidate;
                    if (existingIndex >= 0)
                    {
                        var existing = _registeredDynamicPatches[existingIndex];
                        if (!AreEquivalentDynamicPatchDefinitions(existing, candidate))
                        {
                            logger.Warn(
                                $"{_logPrefix}Dynamic patch '{candidate.Id}' is already registered with a different definition, skipping duplicate");
                            continue;
                        }

                        effectivePatch = existing;
                    }

                    var key = new PatchRegistrationKey(PatchRegistrationKind.Dynamic, effectivePatch.Id);
                    var existingState = GetPatchApplyState(key);
                    switch (existingState)
                    {
                        case PatchApplyState.Applied:
                            logger.Debug(
                                $"{_logPrefix}Dynamic patch '{effectivePatch.Id}' is already applied, skipping");
                            continue;
                        case PatchApplyState.Applying:
                            logger.Warn(
                                $"{_logPrefix}Dynamic patch '{effectivePatch.Id}' is already being applied, skipping re-entrant call");
                            continue;
                        case PatchApplyState.Uncertain:
                        {
                            var uncertainMsg =
                                $"Dynamic patch '{effectivePatch.Id}' is in Uncertain state and cannot be re-applied safely.";
                            if (!_recordedFailureDiagnostics.ContainsKey(key))
                            {
                                var uncertainReport = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                                    effectivePatch.OriginalMethod,
                                    patcherName,
                                    _harmony.Id,
                                    effectivePatch.Id,
                                    "PreCheckUncertainPatch",
                                    null,
                                    uncertainMsg,
                                    ExtractMethodInfos(effectivePatch));
                                RecordFailureDiagnosticLocked(key, effectivePatch.IsCritical, effectivePatch.Id,
                                    uncertainReport);
                            }

                            RecordDynamicFailureDetail(effectivePatch, "PreCheckUncertainPatch", uncertainMsg);
                            logger.ErrorNoTrace(
                                $"{_logPrefix}[{(effectivePatch.IsCritical ? "Critical" : "Optional")}] {effectivePatch.Id} - Failed ✗{Environment.NewLine}Error: {uncertainMsg}");
                            if (effectivePatch.IsCritical)
                                uncertainCriticalFailures++;
                            else
                                uncertainOptionalFailures++;
                            continue;
                        }
                        default:
                        {
                            if (existingIndex < 0)
                                _registeredDynamicPatches.Add(effectivePatch);
                            reservedStates.Add((key, existingState));
                            _activeDynamicReservations[key] = reservationToken;
                            _patchStates[key] = PatchApplyState.Applying;
                            patches.Add(effectivePatch);
                            break;
                        }
                    }
                }

                if (patches.Count == 0)
                {
                    if (uncertainCriticalFailures == 0)
                        return true;

                    if (autoRollbackOnCriticalFailure)
                        UnpatchAll();
                    return false;
                }

                patchArray = [.. patches];
                logger.Info($"{_logPrefix}Applying {patchArray.Length} dynamic patch(es)...");

                foreach (var patch in patchArray)
                    PreparePatchTarget(new(PatchRegistrationKind.Dynamic, patch.Id), () => patch.OriginalMethod);

                patchResults = ApplyDynamicPatchGroups(patchArray);
            }
            finally
            {
                foreach (var (key, previousState) in reservedStates)
                    if (_activeDynamicReservations.TryGetValue(key, out var owner) &&
                        ReferenceEquals(owner, reservationToken))
                    {
                        _activeDynamicReservations.Remove(key);
                        if (GetPatchApplyState(key) == PatchApplyState.Applying)
                            _patchStates[key] = previousState == PatchApplyState.NotAttempted
                                ? PatchApplyState.Failed
                                : previousState;
                    }
            }

            var successCount = 0;
            var failureCount = uncertainCriticalFailures + uncertainOptionalFailures;
            var criticalFailureCount = uncertainCriticalFailures;

            foreach (var patch in patchArray)
            {
                logger.Debug(
                    $"{_logPrefix}[{(patch.IsCritical ? "Critical" : "Optional")}] {patch.Id} - Begin");
                var (success, errorMessage, exception, diagnosticReport) = patchResults[patch];
                var patchKey = new PatchRegistrationKey(PatchRegistrationKind.Dynamic, patch.Id);

                if (success)
                {
                    _recordedFailureDiagnostics.Remove(patchKey);
                    successCount++;
                    logger.Debug(
                        $"{_logPrefix}[{(patch.IsCritical ? "Critical" : "Optional")}] {patch.Id} - Success ✓");
                    continue;
                }

                failureCount++;
                if (patch.IsCritical)
                    criticalFailureCount++;

                var effectiveReport = diagnosticReport ?? HarmonyPatchDiagnostics.BuildPatchFailureReport(
                    patch.OriginalMethod,
                    patcherName,
                    _harmony.Id,
                    patch.Id,
                    "ApplyDynamic",
                    exception,
                    errorMessage,
                    ExtractMethodInfos(patch));
                RecordFailureDiagnosticLocked(patchKey, patch.IsCritical, patch.Id, effectiveReport);

                var sb = new StringBuilder();
                sb.AppendLine($"{_logPrefix}[{(patch.IsCritical ? "Critical" : "Optional")}] {patch.Id} - Failed ✗");
                sb.AppendLine(effectiveReport.FormattedLog);
                if (exception != null)
                    sb.Append($"Exception: {HarmonyPatchDiagnostics.SafeFormatException(exception)}");
                else
                    sb.Append($"Error: {errorMessage}");
                logger.ErrorNoTrace(sb.ToString());
            }

            var totalAttempted = patchArray.Length + uncertainCriticalFailures + uncertainOptionalFailures;
            if (failureCount == 0)
                logger.Info(
                    $"{_logPrefix}Dynamic patch application complete: {successCount}/{totalAttempted} succeeded");
            else
                logger.ErrorNoTrace(
                    criticalFailureCount > 0
                        ? $"{_logPrefix}Dynamic patch application complete: {successCount}/{totalAttempted} succeeded, {failureCount} failed ({criticalFailureCount} critical)"
                        : $"{_logPrefix}Dynamic patch application complete: {successCount}/{totalAttempted} succeeded, {failureCount} optional failed");

            if (criticalFailureCount == 0)
                return true;

            if (autoRollbackOnCriticalFailure)
                UnpatchAll();

            return false;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Applies all registered static patches once. If a critical patch fails, calls <see cref="UnpatchAll" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         应用所有已注册的静态补丁一次。严重补丁失败时调用 <see cref="UnpatchAll" />。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> when no critical patch fails; otherwise <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">没有严重补丁失败时为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public bool PatchAll()
        {
            return PatchAllInternal(true);
        }

        internal bool PatchAllInternal(bool autoRollbackOnCriticalFailure)
        {
            lock (_operationGate)
            {
                if (IsApplied)
                {
                    logger.Warn($"{_logPrefix}Patches have already been applied, skipping");
                    return true;
                }

                if (_applyingPatchAll)
                {
                    logger.Warn(
                        $"{_logPrefix}PatchAll is already in progress on this thread; skipping re-entrant call");
                    return false;
                }

                var reservationToken = new object();
                var reservedStates = new List<(PatchRegistrationKey Key, PatchApplyState PreviousState)>();
                var pending = new List<ModPatchInfo>(_registeredPatches.Count);
                var preFailedResults = new List<ModPatchResult>();
                _applyingPatchAll = true;
                try
                {
                    ModPatchResult[] results;
                    try
                    {
                        foreach (var patch in _registeredPatches)
                        {
                            var key = new PatchRegistrationKey(PatchRegistrationKind.Static, patch.Id);
                            if (GetPatchApplyState(key) == PatchApplyState.Uncertain)
                            {
                                var uncertainMsg =
                                    $"Static patch '{patch.Id}' is in Uncertain state and cannot be re-applied safely.";
                                RecordStaticFailureDetail(patch, null, "PreCheckUncertainPatch", uncertainMsg);
                                preFailedResults.Add(ModPatchResult.CreateFailure(patch, uncertainMsg));
                                continue;
                            }

                            if (!TryReserveStaticPatchLocked(key, reservationToken, out var previousState))
                                continue;

                            reservedStates.Add((key, previousState));
                            pending.Add(patch);
                        }

                        PrepareRegisteredPatchTargets();
                        logger.Info($"{_logPrefix}Applying {pending.Count} patches...");
                        var appliedResults = ApplyStaticPatchGroups(pending, reservationToken);
                        results = preFailedResults.Count == 0
                            ? appliedResults
                            : [.. preFailedResults, .. appliedResults];
                    }
                    finally
                    {
                        ReleaseStaticReservationsLocked(reservedStates, reservationToken);
                    }

                    var success = ProcessPatchResults(results);
                    var ignoredCount = results.Count(result => result.Ignored);
                    var failedCount = results.Count(result => !result.Success);

                    if (success)
                    {
                        IsApplied = true;
                        if (ignoredCount == 0 && failedCount == 0)
                            logger.Info($"{_logPrefix}All patches applied successfully");
                        else if (failedCount == 0)
                            logger.Info(
                                $"{_logPrefix}All required patches applied; {ignoredCount} optional patch target(s) were ignored");
                    }
                    else
                    {
                        if (autoRollbackOnCriticalFailure)
                            UnpatchAll();
                        else
                            logger.Debug(
                                $"{_logPrefix}Critical patch(es) failed; deferring rollback to framework coordinator.");

                        IsApplied = false;
                    }

                    return success;
                }
                finally
                {
                    _applyingPatchAll = false;
                }
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Applies additional static patches after <see cref="PatchAll" />, such as patches that must wait for
        ///         <c>ModelDb.Init</c> on Android. Already-applied IDs are skipped; repeated IDs within a batch
        ///         use their first entry. Individual failures are logged and may be retried in a later call.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在 <see cref="PatchAll" /> 之后应用额外的静态补丁，例如 Android 上必须等待
        ///         <c>ModelDb.Init</c> 的补丁。已应用的 ID 会被跳过，同一批次中重复的 ID 使用第一项。
        ///         单个补丁的失败会记录到日志，可在之后的调用中重试。
        ///     </para>
        /// </summary>
        /// <param name="patches">
        ///     <para xml:lang="en">Additional static patch definitions to register if needed and apply.</para>
        ///     <para xml:lang="zh-CN">按需注册并立即应用的额外静态补丁定义集合。</para>
        /// </param>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en"><see cref="PatchAll" /> has not completed successfully yet.</para>
        ///     <para xml:lang="zh-CN"><see cref="PatchAll" /> 尚未成功完成。</para>
        /// </exception>
        public void ApplyLateStaticPatches(ReadOnlySpan<ModPatchInfo> patches)
        {
            lock (_operationGate)
            {
                if (!IsApplied)
                    throw new InvalidOperationException(
                        $"{nameof(PatchAll)} must complete before applying late static patches.");

                var registeredIds = _registeredPatches.Select(patch => patch.Id).ToHashSet(StringComparer.Ordinal);
                HashSet<string> pendingIds = new(StringComparer.Ordinal);
                var reservationToken = new object();
                var reservedStates = new List<(PatchRegistrationKey Key, PatchApplyState PreviousState)>();
                List<ModPatchInfo> pending = [];
                ModPatchResult[] results;
                try
                {
                    foreach (var modPatchInfo in patches)
                    {
                        var key = new PatchRegistrationKey(PatchRegistrationKind.Static, modPatchInfo.Id);
                        if (!pendingIds.Add(modPatchInfo.Id) ||
                            !TryReserveStaticPatchLocked(key, reservationToken, out var previousState))
                            continue;

                        reservedStates.Add((key, previousState));
                        if (registeredIds.Add(modPatchInfo.Id))
                        {
                            PatchLog.Bind(modPatchInfo.PatchType, logger);
                            _registeredPatches.Add(modPatchInfo);
                        }

                        PreparePatchTarget(key, () => GetOriginalMethod(modPatchInfo));
                        pending.Add(modPatchInfo);
                    }

                    results = ApplyStaticPatchGroups(pending, reservationToken);
                }
                finally
                {
                    ReleaseStaticReservationsLocked(reservedStates, reservationToken);
                }

                foreach (var result in results)
                {
                    var resultKey = new PatchRegistrationKey(PatchRegistrationKind.Static, result.ModPatchInfo.Id);
                    if (result.Success)
                    {
                        _recordedFailureDiagnostics.Remove(resultKey);
                        continue;
                    }

                    var lateDiagnostic = result.DiagnosticReport;
                    if (lateDiagnostic == null)
                    {
                        MethodBase? original = null;
                        try
                        {
                            original = GetOriginalMethod(result.ModPatchInfo);
                        }
                        catch
                        {
                            // Ignore target resolution errors while formatting diagnostics.
                        }

                        lateDiagnostic = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                            original,
                            patcherName,
                            _harmony.Id,
                            result.ModPatchInfo.Id,
                            "LateStatic",
                            result.Exception,
                            result.ErrorMessage,
                            TryGetStaticPatchMethodInfos(result.ModPatchInfo.PatchType));
                    }

                    RecordFailureDiagnosticLocked(
                        resultKey,
                        result.ModPatchInfo.IsCritical,
                        result.ModPatchInfo.Id,
                        lateDiagnostic);

                    var importance = result.ModPatchInfo.IsCritical ? "Critical" : "Optional";
                    logger.ErrorNoTrace(
                        $"{_logPrefix}[Late][{importance}] {result.ModPatchInfo.Id} failed: {result.ErrorMessage}");
                }
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Removes matching Harmony patches owned by another Harmony ID from
        ///         <paramref name="originalMethod" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         从 <paramref name="originalMethod" /> 移除由另一个 Harmony ID 拥有且符合条件的补丁。
        ///     </para>
        /// </summary>
        /// <param name="originalMethod">
        ///     <para xml:lang="en">Original method whose patch list is inspected.</para>
        ///     <para xml:lang="zh-CN">要检查补丁列表的原始方法。</para>
        /// </param>
        /// <param name="owner">
        ///     <para xml:lang="en">Harmony owner ID to remove.</para>
        ///     <para xml:lang="zh-CN">要移除的 Harmony 所有者 ID。</para>
        /// </param>
        /// <param name="patchDeclaringType">
        ///     <para xml:lang="en">Optional declaring-type filter for patch methods.</para>
        ///     <para xml:lang="zh-CN">可选的补丁方法声明类型筛选条件。</para>
        /// </param>
        /// <param name="patchMethodName">
        ///     <para xml:lang="en">Optional patch-method name filter.</para>
        ///     <para xml:lang="zh-CN">可选的补丁方法名称筛选条件。</para>
        /// </param>
        /// <param name="patchType">
        ///     <para xml:lang="en">Harmony patch kind to inspect; <see cref="HarmonyPatchType.All" /> inspects every kind.</para>
        ///     <para xml:lang="zh-CN">要检查的 Harmony 补丁类型；<see cref="HarmonyPatchType.All" /> 表示检查所有类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The number of patch methods removed.</para>
        ///     <para xml:lang="zh-CN">已移除的补丁方法数量。</para>
        /// </returns>
        public int UnpatchExternalPatches(
            MethodBase originalMethod,
            string owner,
            Type? patchDeclaringType = null,
            string? patchMethodName = null,
            HarmonyPatchType patchType = HarmonyPatchType.All)
        {
            ArgumentNullException.ThrowIfNull(originalMethod);
            ArgumentException.ThrowIfNullOrWhiteSpace(owner);

            var patchInfo = Harmony.GetPatchInfo(originalMethod);
            if (patchInfo == null)
            {
                logger.Info($"{_logPrefix}No Harmony patches found on {FormatMethod(originalMethod)}");
                return 0;
            }

            var patchMethods = EnumeratePatches(patchInfo, patchType)
                .Where(patch => MatchesPatch(patch, owner, patchDeclaringType, patchMethodName))
                .Select(static patch => patch.PatchMethod)
                .Where(static method => method != null)
                .ToHashSet();
            string? blockedReason = null;
            var removed = patchMethods.Count == 0
                ? 0
                : HarmonyPatchBatch.Remove(originalMethod, owner, patchType, patchMethods, out blockedReason);

            if (!string.IsNullOrWhiteSpace(blockedReason))
                logger.Warn(
                    $"{_logPrefix}Skipped removing external patch(es) from {FormatMethod(originalMethod)} owned by '{owner}': {blockedReason}");

            logger.Info(
                $"{_logPrefix}Removed {removed} external patch(es) from {FormatMethod(originalMethod)} owned by '{owner}'");
            return removed;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Resolves <paramref name="target" /> and removes matching external Harmony patches. A missing target
        ///         can be ignored.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         解析 <paramref name="target" /> 并移除符合条件的外部 Harmony 补丁。缺失的目标可被忽略。
        ///     </para>
        /// </summary>
        /// <param name="target">
        ///     <para xml:lang="en">Target specification resolved to locate the original method.</para>
        ///     <para xml:lang="zh-CN">用于解析原始方法的目标描述符。</para>
        /// </param>
        /// <param name="owner">
        ///     <para xml:lang="en">Harmony owner ID whose matching patches should be removed.</para>
        ///     <para xml:lang="zh-CN">要移除的 Harmony 所有者 ID。</para>
        /// </param>
        /// <param name="patchDeclaringType">
        ///     <para xml:lang="en">Optional declaring-type filter for patch methods.</para>
        ///     <para xml:lang="zh-CN">可选的补丁方法声明类型筛选条件。</para>
        /// </param>
        /// <param name="patchMethodName">
        ///     <para xml:lang="en">Optional patch-method name filter.</para>
        ///     <para xml:lang="zh-CN">可选的补丁方法名称筛选条件。</para>
        /// </param>
        /// <param name="patchType">
        ///     <para xml:lang="en">Harmony patch kind to inspect; <see cref="HarmonyPatchType.All" /> inspects every kind.</para>
        ///     <para xml:lang="zh-CN">要检查的 Harmony 补丁类型；<see cref="HarmonyPatchType.All" /> 表示检查所有类型。</para>
        /// </param>
        /// <param name="ignoreIfTargetMissing">
        ///     <para xml:lang="en">
        ///         When <see langword="true" /> (or when <see cref="ModPatchTarget.IgnoreIfMissing" /> is
        ///         <see langword="true" />), returns <c>0</c> if <paramref name="target" /> cannot be resolved instead of
        ///         throwing.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" />（或 <see cref="ModPatchTarget.IgnoreIfMissing" /> 为
        ///         <see langword="true" />）时，若无法解析 <paramref name="target" /> 则返回 <c>0</c> 而非抛出异常。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The number of external patch methods removed, or <c>0</c> if the target was ignored.</para>
        ///     <para xml:lang="zh-CN">已移除的外部补丁方法数量；目标缺失且被忽略时为 <c>0</c>。</para>
        /// </returns>
        /// <exception cref="MissingMethodException">
        ///     <para xml:lang="en">
        ///         <paramref name="target" /> could not be resolved and neither <paramref name="ignoreIfTargetMissing" />
        ///         nor <see cref="ModPatchTarget.IgnoreIfMissing" /> is <see langword="true" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         无法解析 <paramref name="target" />，且 <paramref name="ignoreIfTargetMissing" /> 与
        ///         <see cref="ModPatchTarget.IgnoreIfMissing" /> 均为 <see langword="false" />。
        ///     </para>
        /// </exception>
        public int UnpatchExternalPatches(
            ModPatchTarget target,
            string owner,
            Type? patchDeclaringType = null,
            string? patchMethodName = null,
            HarmonyPatchType patchType = HarmonyPatchType.All,
            bool ignoreIfTargetMissing = true)
        {
            ArgumentNullException.ThrowIfNull(target);

            var originalMethod = PatchTargetMethodResolver.Resolve(target);
            if (originalMethod != null)
                return UnpatchExternalPatches(
                    originalMethod,
                    owner,
                    patchDeclaringType,
                    patchMethodName,
                    patchType);

            var message = $"{_logPrefix}External unpatch target not found: {target}";
            if (!ignoreIfTargetMissing && !target.IgnoreIfMissing)
                throw new MissingMethodException(target.TargetType.FullName, target.MethodName);
            logger.Info(message);
            return 0;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Attempts to remove all tracked patches owned by this instance's Harmony ID. Targets that cannot be
        ///         safely unpatched are skipped or recorded in diagnostics, and <see cref="IsApplied" /> remains
        ///         <see langword="true" /> when removal is incomplete.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尝试移除此实例的 Harmony ID 所拥有的全部已跟踪补丁。无法安全移除的目标会被跳过或记录到诊断信息中；
        ///         若移除未完全成功，<see cref="IsApplied" /> 会保持为 <see langword="true" />。
        ///     </para>
        /// </summary>
        public void UnpatchAll()
        {
            RollbackOwnedPatches(patcherName);
        }

        internal PatchRollbackSummary RollbackOwnedPatches(string? areaName = null)
        {
            lock (_operationGate)
            {
                return RollbackOwnedPatchesLocked(areaName);
            }
        }

        private PatchRollbackSummary RollbackOwnedPatchesLocked(string? areaName)
        {
            var area = string.IsNullOrWhiteSpace(areaName) ? patcherId : areaName;
            var details = new List<PatchFailureDetail>();
            if (_registeredPatches.Count == 0 && _registeredDynamicPatches.Count == 0)
            {
                logger.Debug($"{_logPrefix}No patches registered, skipping unpatch");
                return new(0, 0, 0, 0, details);
            }

            var activeStatic = _registeredPatches
                .Where(patch => GetPatchApplyState(new(PatchRegistrationKind.Static, patch.Id)) is
                    PatchApplyState.Applied or PatchApplyState.Uncertain)
                .ToArray();
            var activeDynamic = _registeredDynamicPatches
                .Where(patch => GetPatchApplyState(new(PatchRegistrationKind.Dynamic, patch.Id)) is
                    PatchApplyState.Applied or PatchApplyState.Uncertain)
                .ToArray();

            if (activeStatic.Length == 0 && activeDynamic.Length == 0 && _dynamicPatchLifetimeLeases.Count == 0)
            {
                logger.Debug($"{_logPrefix}No patches applied, skipping unpatch");
                IsApplied = false;
                return new(0, 0, 0, 0, details);
            }

            logger.Info(
                $"{_logPrefix}Rolling back {activeStatic.Length} static and {activeDynamic.Length} dynamic patch registration(s)...");
            var preserveAppliedStateOnFailure = IsApplied;
            var removedTargets = 0;
            var failedTargets = 0;
            var uncertainTargets = 0;
            var retainedDynamicLeases = 0;

            var targetGroups = new Dictionary<MethodBase, RollbackTargetBucket>();
            foreach (var patchInfo in activeStatic)
            {
                MethodBase? original;
                try
                {
                    original = GetOriginalMethod(patchInfo);
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    failedTargets++;
                    var errorMessage = HarmonyPatchDiagnostics.SafeGetExceptionMessage(ex);
                    details.Add(new(
                        area,
                        _harmony.Id,
                        $"{patchInfo.TargetType.FullName}.{patchInfo.MethodName}",
                        patchInfo.Id,
                        "Rollback",
                        RitsuPatchRollbackOutcome.Failed,
                        $"Could not resolve target during rollback: {errorMessage}"));
                    logger.ErrorNoTrace(
                        $"{_logPrefix}✗ Failed to resolve patch target during rollback: {patchInfo.Id} - {errorMessage}");
                    continue;
                }

                if (original == null)
                {
                    failedTargets++;
                    details.Add(new(
                        area,
                        _harmony.Id,
                        $"{patchInfo.TargetType.FullName}.{patchInfo.MethodName}",
                        patchInfo.Id,
                        "Rollback",
                        RitsuPatchRollbackOutcome.Failed,
                        "Original method unavailable during rollback"));
                    logger.ErrorNoTrace(
                        $"{_logPrefix}✗ Failed to remove patch: {patchInfo.Id} - original method unavailable");
                    continue;
                }

                if (!targetGroups.TryGetValue(original, out var bucket))
                    targetGroups[original] = bucket = new();
                bucket.StaticPatches.Add(patchInfo);
            }

            foreach (var patchInfo in activeDynamic)
            {
                if (!targetGroups.TryGetValue(patchInfo.OriginalMethod, out var bucket))
                    targetGroups[patchInfo.OriginalMethod] = bucket = new();
                bucket.DynamicPatches.Add(patchInfo);
            }

            foreach (var (original, bucket) in targetGroups)
            {
                var targetSignature = HarmonyPatchDiagnostics.FormatMethodSignature(original);
                var representativePatchId = bucket.RepresentativePatchId;
                var hasUncertainRegistration =
                    _uncertainTargets.Contains(original) ||
                    bucket.StaticPatches.Any(p =>
                        GetPatchApplyState(new(PatchRegistrationKind.Static, p.Id)) == PatchApplyState.Uncertain) ||
                    bucket.DynamicPatches.Any(p =>
                        GetPatchApplyState(new(PatchRegistrationKind.Dynamic, p.Id)) == PatchApplyState.Uncertain);

                if (hasUncertainRegistration)
                {
                    _uncertainTargets.Add(original);
                    uncertainTargets++;
                    retainedDynamicLeases += RetainBucketLeases(bucket);
                    MarkBucketState(bucket, PatchApplyState.Uncertain);
                    details.Add(new(
                        area,
                        _harmony.Id,
                        targetSignature,
                        representativePatchId,
                        "Rollback",
                        RitsuPatchRollbackOutcome.SkippedTargetUncertain,
                        "Target state is Uncertain after prior Harmony mutation; skipped rollback to avoid compounding wrapper corruption."));
                    logger.Warn(
                        $"{_logPrefix}Skipped rollback on uncertain target {targetSignature} ({representativePatchId}); retained dynamic leases if any.");
                    continue;
                }

                Dictionary<ExpectedOwnedPatchKey, int> expectedOwnedPatches;
                try
                {
                    expectedOwnedPatches = CollectExpectedOwnedPatchCounts(bucket);
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    _uncertainTargets.Add(original);
                    uncertainTargets++;
                    retainedDynamicLeases += RetainBucketLeases(bucket);
                    MarkBucketState(bucket, PatchApplyState.Uncertain);
                    var reason =
                        $"Could not resolve expected owned patch methods: {HarmonyPatchDiagnostics.SafeFormatExceptionSummary(ex)}";
                    details.Add(new(
                        area,
                        _harmony.Id,
                        targetSignature,
                        representativePatchId,
                        "Rollback",
                        RitsuPatchRollbackOutcome.SkippedOwnerAmbiguous,
                        reason));
                    logger.Warn($"{_logPrefix}Skipped rollback on {targetSignature}: {reason}");
                    continue;
                }

                try
                {
                    var rollback = HarmonyPatchBatch.TryRollbackOwnedPatches(
                        original,
                        _harmony.Id,
                        HarmonyPatchType.All,
                        expectedOwnedPatches);
                    switch (rollback.Status)
                    {
                        case AtomicRollbackStatus.Removed:
                            ReleaseBucketLeases(bucket);
                            MarkBucketState(bucket, PatchApplyState.NotAttempted);
                            removedTargets++;
                            logger.Debug($"{_logPrefix}✓ Removed owned patches from {targetSignature}");
                            break;
                        case AtomicRollbackStatus.NotPresent:
                            ReleaseBucketLeases(bucket);
                            MarkBucketState(bucket, PatchApplyState.NotAttempted);
                            break;
                        case AtomicRollbackStatus.SkippedIncompleteSnapshot:
                        case AtomicRollbackStatus.Unavailable:
                        {
                            _uncertainTargets.Add(original);
                            uncertainTargets++;
                            retainedDynamicLeases += RetainBucketLeases(bucket);
                            MarkBucketState(bucket, PatchApplyState.Uncertain);
                            var reason = rollback.Detail ?? "Harmony patch snapshot incomplete";
                            details.Add(new(
                                area,
                                _harmony.Id,
                                targetSignature,
                                representativePatchId,
                                "Rollback",
                                RitsuPatchRollbackOutcome.SkippedIncompleteSnapshot,
                                reason));
                            logger.Warn(
                                $"{_logPrefix}Skipped rollback on {targetSignature} because patch state could not be verified atomically: {reason}");
                            break;
                        }
                        case AtomicRollbackStatus.SkippedExternalOpenGeneric:
                        {
                            _uncertainTargets.Add(original);
                            uncertainTargets++;
                            retainedDynamicLeases += RetainBucketLeases(bucket);
                            MarkBucketState(bucket, PatchApplyState.Uncertain);
                            var reason = rollback.Detail ?? "External open-generic patch present on target.";
                            details.Add(new(
                                area,
                                _harmony.Id,
                                targetSignature,
                                representativePatchId,
                                "Rollback",
                                RitsuPatchRollbackOutcome.SkippedOpenGeneric,
                                reason));
                            logger.Warn(
                                $"{_logPrefix}Skipped rollback on {targetSignature} due to external open-generic patch: {reason}");
                            break;
                        }
                        case AtomicRollbackStatus.SkippedOwnerAmbiguous:
                        {
                            _uncertainTargets.Add(original);
                            uncertainTargets++;
                            retainedDynamicLeases += RetainBucketLeases(bucket);
                            MarkBucketState(bucket, PatchApplyState.Uncertain);
                            var reason = rollback.Detail ??
                                         "Detected unexpected Harmony patch entry sharing the same owner ID on this target.";
                            details.Add(new(
                                area,
                                _harmony.Id,
                                targetSignature,
                                representativePatchId,
                                "Rollback",
                                RitsuPatchRollbackOutcome.SkippedOwnerAmbiguous,
                                reason));
                            logger.Warn($"{_logPrefix}Skipped rollback on {targetSignature}: {reason}");
                            break;
                        }
                    }
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    _uncertainTargets.Add(original);
                    failedTargets++;
                    retainedDynamicLeases += RetainBucketLeases(bucket);
                    MarkBucketState(bucket, PatchApplyState.Uncertain);
                    var errorMessage = HarmonyPatchDiagnostics.SafeGetExceptionMessage(ex);
                    var errorSummary = HarmonyPatchDiagnostics.SafeFormatExceptionSummary(ex);
                    var report = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                        original,
                        area,
                        _harmony.Id,
                        representativePatchId,
                        "Rollback",
                        ex,
                        errorMessage);
                    details.Add(new(
                        area,
                        _harmony.Id,
                        targetSignature,
                        representativePatchId,
                        "Rollback",
                        RitsuPatchRollbackOutcome.Failed,
                        errorSummary));
                    logger.ErrorNoTrace(
                        $"{_logPrefix}✗ Failed to remove patches from {targetSignature}:{Environment.NewLine}{report.FormattedLog}{Environment.NewLine}Exception: {HarmonyPatchDiagnostics.SafeFormatException(ex)}");
                }
            }

            foreach (var orphanedKey in _dynamicPatchLifetimeLeases.Keys.ToArray())
            {
                var state = GetPatchApplyState(new(PatchRegistrationKind.Dynamic, orphanedKey));
                if (state == PatchApplyState.Uncertain)
                {
                    if (RetainDynamicPatchLifetime(orphanedKey))
                        retainedDynamicLeases++;
                }
                else if (state is not (PatchApplyState.Applied or PatchApplyState.Applying))
                {
                    ReleaseDynamicPatchLifetime(orphanedKey);
                }
            }

            var incomplete = failedTargets > 0 || uncertainTargets > 0;
            IsApplied = incomplete && preserveAppliedStateOnFailure;
            if (!incomplete)
                logger.Info($"{_logPrefix}All owned patches removed ({removedTargets} target(s))");
            else
                logger.ErrorNoTrace(
                    $"{_logPrefix}Patch removal incomplete: removed={removedTargets}, failed={failedTargets}, uncertain={uncertainTargets}, retainedLeases={retainedDynamicLeases}");

            return new(removedTargets, failedTargets, uncertainTargets, retainedDynamicLeases, details);
        }

        internal void PrepareRegisteredPatchTargets()
        {
            lock (_operationGate)
            {
                foreach (var patch in _registeredPatches)
                    PreparePatchTarget(new(PatchRegistrationKind.Static, patch.Id), () => GetOriginalMethod(patch));

                foreach (var patch in _registeredDynamicPatches)
                    PreparePatchTarget(new(PatchRegistrationKind.Dynamic, patch.Id), () => patch.OriginalMethod);
            }
        }

        private void PreparePatchTarget(PatchRegistrationKey key, Func<MethodBase?> resolveTarget)
        {
            try
            {
                if (resolveTarget() is { } target)
                    PatchInliningGuard.Prepare(target);

                _targetPreparationFailures.Remove(key);
            }
            catch (Exception exception) when (RitsuLibExceptionPolicy.IsRecoverable(exception))
            {
                _targetPreparationFailures[key] = exception;
            }
        }

        private void ConsumeTargetPreparationFailure(PatchRegistrationKey key)
        {
            if (!_targetPreparationFailures.TryGetValue(key, out var exception))
                return;

            try
            {
                ExceptionDispatchInfo.Capture(exception).Throw();
            }
            finally
            {
                _targetPreparationFailures.Remove(key);
            }
        }

        private ModPatchResult ApplyPatch(ModPatchInfo modPatchInfo, object? reservationToken = null)
        {
            logger.Debug(
                $"{_logPrefix}[{(modPatchInfo.IsCritical ? "Critical" : "Optional")}] {modPatchInfo.Id} - Begin");
            var key = new PatchRegistrationKey(PatchRegistrationKind.Static, modPatchInfo.Id);
            MethodBase? originalMethod = null;
            HarmonyPatchBatch.Methods? methods = null;
            var enteredHarmony = false;
            try
            {
                ConsumeTargetPreparationFailure(key);
                originalMethod = GetOriginalMethod(modPatchInfo);
                if (originalMethod == null)
                {
                    SetStaticPatchFailedPreservingUncertain(key, reservationToken);
                    if (modPatchInfo.IgnoreIfTargetMissing)
                        return ModPatchResult.CreateIgnored(
                            modPatchInfo,
                            $"Target method not found but patch is marked ignorable: {modPatchInfo.TargetType.Name}.{modPatchInfo.MethodName}");

                    var missingMessage =
                        $"Target method not found: {modPatchInfo.TargetType.Name}.{modPatchInfo.MethodName}";
                    RecordStaticFailureDetail(modPatchInfo, null, "ResolveTarget", missingMessage);
                    return ModPatchResult.CreateFailure(modPatchInfo, missingMessage);
                }

                methods = GetStaticPatchMethods(modPatchInfo.PatchType);

                if (!methods.HasPatchMethods)
                {
                    SetStaticPatchFailedPreservingUncertain(key, reservationToken);
                    var noMethodMessage = $"No valid patch methods found in {modPatchInfo.PatchType.Name}";
                    RecordStaticFailureDetail(modPatchInfo, originalMethod, "ValidatePatchMethods", noMethodMessage);
                    return ModPatchResult.CreateFailure(modPatchInfo, noMethodMessage);
                }

                if (_uncertainTargets.Contains(originalMethod))
                {
                    SetStaticPatchFailedPreservingUncertain(key, reservationToken);
                    var uncertainMessage =
                        $"Skipped applying '{modPatchInfo.Id}' because target '{HarmonyPatchDiagnostics.FormatMethodSignature(originalMethod)}' is already in Uncertain state.";
                    RecordStaticFailureDetail(modPatchInfo, originalMethod, "PreCheckUncertainTarget",
                        uncertainMessage);
                    return ModPatchResult.CreateFailure(modPatchInfo, uncertainMessage);
                }

                if (IsTargetMutatingOnCurrentThread(originalMethod))
                {
                    SetStaticPatchFailedPreservingUncertain(key, reservationToken);
                    var reentrantMessage =
                        $"Target '{HarmonyPatchDiagnostics.FormatMethodSignature(originalMethod)}' is already being mutated by an outer patch operation on this thread; rejected nested same-target patch '{modPatchInfo.Id}'.";
                    var report = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                        originalMethod,
                        patcherName,
                        _harmony.Id,
                        modPatchInfo.Id,
                        "ReEntrantTargetMutation",
                        null,
                        reentrantMessage,
                        ExtractMethodInfos(methods));
                    RecordStaticFailureDetail(modPatchInfo, originalMethod, "ReEntrantTargetMutation",
                        reentrantMessage);
                    return ModPatchResult.CreateFailure(modPatchInfo, reentrantMessage, null, report);
                }

                var resolvedOriginal = originalMethod;
                var resolvedMethods = methods;
                AtomicApplyResult applyOutcome;
                BeginTargetMutationOnCurrentThread(resolvedOriginal);
                try
                {
                    applyOutcome = HarmonyPatchBatch.TryExecutePatchLocked(
                        resolvedOriginal,
                        _harmony.Id,
                        () => _harmony.Patch(
                            resolvedOriginal,
                            resolvedMethods.Prefix,
                            resolvedMethods.Postfix,
                            resolvedMethods.Transpiler,
                            resolvedMethods.Finalizer),
                        out enteredHarmony);
                }
                finally
                {
                    EndTargetMutationOnCurrentThread(resolvedOriginal);
                }

                if (applyOutcome.Status is AtomicApplyStatus.BlockedExternalOpenGeneric
                    or AtomicApplyStatus.BlockedIncompleteSnapshot)
                {
                    SetStaticPatchFailedPreservingUncertain(key, reservationToken);
                    var preCheck =
                        HarmonyPatchDiagnostics.CheckExternalOpenGenericConflict(resolvedOriginal, _harmony.Id);
                    var reason = preCheck.Reason ??
                                 applyOutcome.Detail ??
                                 "Blocked by open-generic patch safety pre-check.";
                    var report = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                        resolvedOriginal,
                        patcherName,
                        _harmony.Id,
                        modPatchInfo.Id,
                        "OpenGenericPreCheck",
                        null,
                        reason,
                        ExtractMethodInfos(resolvedMethods),
                        preCheck.ConflictingPatch);
                    RecordStaticFailureDetail(modPatchInfo, resolvedOriginal, "OpenGenericPreCheck", reason);
                    return ModPatchResult.CreateFailure(modPatchInfo, reason, null, report);
                }

                if (!TrySetStaticPatchAppliedPreservingUncertain(key, resolvedOriginal, reservationToken))
                {
                    var uncertainAfterApply =
                        $"Target '{HarmonyPatchDiagnostics.FormatMethodSignature(resolvedOriginal)}' became Uncertain during application of '{modPatchInfo.Id}'.";
                    RecordStaticFailureDetail(modPatchInfo, resolvedOriginal, "PostApplyUncertainTarget",
                        uncertainAfterApply);
                    return ModPatchResult.CreateFailure(modPatchInfo, uncertainAfterApply);
                }

                logger.Debug(
                    $"{_logPrefix}[{(modPatchInfo.IsCritical ? "Critical" : "Optional")}] {modPatchInfo.Id} - Success ✓");
                return ModPatchResult.CreateSuccess(modPatchInfo);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                if (enteredHarmony && originalMethod != null)
                {
                    _uncertainTargets.Add(originalMethod);
                    _patchStates[key] = PatchApplyState.Uncertain;
                    _activeStaticReservations.Remove(key);
                }
                else
                {
                    SetStaticPatchFailedPreservingUncertain(key, reservationToken);
                }

                var stage = enteredHarmony ? "HarmonyPatch" : "PrepareOrResolve";
                var errorMessage = HarmonyPatchDiagnostics.SafeGetExceptionMessage(ex);
                var errorSummary = HarmonyPatchDiagnostics.SafeFormatExceptionSummary(ex);
                var report = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                    originalMethod,
                    patcherName,
                    _harmony.Id,
                    modPatchInfo.Id,
                    stage,
                    ex,
                    errorMessage,
                    methods == null ? null : ExtractMethodInfos(methods));
                RecordStaticFailureDetail(modPatchInfo, originalMethod, stage, errorSummary);
                return ModPatchResult.CreateFailure(modPatchInfo, errorMessage, ex, report);
            }
        }

        private DynamicApplyOutcome ApplyDynamicPatch(DynamicPatchInfo dynamicPatchInfo)
        {
            var key = new PatchRegistrationKey(PatchRegistrationKind.Dynamic, dynamicPatchInfo.Id);
            var enteredHarmony = false;
            try
            {
                ConsumeTargetPreparationFailure(key);
                PatchInliningGuard.Prepare(dynamicPatchInfo.OriginalMethod);
                if (!dynamicPatchInfo.HasPatchMethods)
                {
                    ReleaseDynamicPatchLifetime(dynamicPatchInfo.Id);
                    SetDynamicPatchFailedPreservingUncertain(key);
                    var noMethods = $"No valid patch methods found for dynamic patch '{dynamicPatchInfo.Id}'";
                    var report = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                        dynamicPatchInfo.OriginalMethod,
                        patcherName,
                        _harmony.Id,
                        dynamicPatchInfo.Id,
                        "ValidatePatchMethods",
                        null,
                        noMethods,
                        ExtractMethodInfos(dynamicPatchInfo));
                    RecordDynamicFailureDetail(dynamicPatchInfo, "ValidatePatchMethods", noMethods);
                    return new(false, noMethods, null, report);
                }

                if (_uncertainTargets.Contains(dynamicPatchInfo.OriginalMethod))
                {
                    ReleaseDynamicPatchLifetime(dynamicPatchInfo.Id);
                    SetDynamicPatchFailedPreservingUncertain(key);
                    var uncertainMessage =
                        $"Skipped applying dynamic patch '{dynamicPatchInfo.Id}' because target '{HarmonyPatchDiagnostics.FormatMethodSignature(dynamicPatchInfo.OriginalMethod)}' is already in Uncertain state.";
                    var report = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                        dynamicPatchInfo.OriginalMethod,
                        patcherName,
                        _harmony.Id,
                        dynamicPatchInfo.Id,
                        "PreCheckUncertainTarget",
                        null,
                        uncertainMessage,
                        ExtractMethodInfos(dynamicPatchInfo));
                    RecordDynamicFailureDetail(dynamicPatchInfo, "PreCheckUncertainTarget", uncertainMessage);
                    return new(false, uncertainMessage, null, report);
                }

                if (IsTargetMutatingOnCurrentThread(dynamicPatchInfo.OriginalMethod))
                {
                    ReleaseDynamicPatchLifetime(dynamicPatchInfo.Id);
                    SetDynamicPatchFailedPreservingUncertain(key);
                    var reentrantMessage =
                        $"Target '{HarmonyPatchDiagnostics.FormatMethodSignature(dynamicPatchInfo.OriginalMethod)}' is already being mutated by an outer patch operation on this thread; rejected nested same-target dynamic patch '{dynamicPatchInfo.Id}'.";
                    var report = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                        dynamicPatchInfo.OriginalMethod,
                        patcherName,
                        _harmony.Id,
                        dynamicPatchInfo.Id,
                        "ReEntrantTargetMutation",
                        null,
                        reentrantMessage,
                        ExtractMethodInfos(dynamicPatchInfo));
                    RecordDynamicFailureDetail(dynamicPatchInfo, "ReEntrantTargetMutation", reentrantMessage);
                    return new(false, reentrantMessage, null, report);
                }

                AtomicApplyResult applyOutcome;
                BeginTargetMutationOnCurrentThread(dynamicPatchInfo.OriginalMethod);
                try
                {
                    applyOutcome = HarmonyPatchBatch.TryExecutePatchLocked(
                        dynamicPatchInfo.OriginalMethod,
                        _harmony.Id,
                        () => _harmony.Patch(
                            dynamicPatchInfo.OriginalMethod,
                            dynamicPatchInfo.Prefix,
                            dynamicPatchInfo.Postfix,
                            dynamicPatchInfo.Transpiler,
                            dynamicPatchInfo.Finalizer),
                        out enteredHarmony);
                }
                finally
                {
                    EndTargetMutationOnCurrentThread(dynamicPatchInfo.OriginalMethod);
                }

                if (applyOutcome.Status is AtomicApplyStatus.BlockedExternalOpenGeneric
                    or AtomicApplyStatus.BlockedIncompleteSnapshot)
                {
                    ReleaseDynamicPatchLifetime(dynamicPatchInfo.Id);
                    SetDynamicPatchState(key, PatchApplyState.Failed);
                    var preCheck = HarmonyPatchDiagnostics.CheckExternalOpenGenericConflict(
                        dynamicPatchInfo.OriginalMethod,
                        _harmony.Id);
                    var reason = preCheck.Reason ??
                                 applyOutcome.Detail ??
                                 "Blocked by open-generic patch safety pre-check.";
                    var report = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                        dynamicPatchInfo.OriginalMethod,
                        patcherName,
                        _harmony.Id,
                        dynamicPatchInfo.Id,
                        "OpenGenericPreCheck",
                        null,
                        reason,
                        ExtractMethodInfos(dynamicPatchInfo),
                        preCheck.ConflictingPatch);
                    RecordDynamicFailureDetail(dynamicPatchInfo, "OpenGenericPreCheck", reason);
                    return new(false, reason, null, report);
                }
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                if (enteredHarmony)
                {
                    _uncertainTargets.Add(dynamicPatchInfo.OriginalMethod);
                    SetDynamicPatchState(key, PatchApplyState.Uncertain);
                    RetainDynamicPatchLifetime(dynamicPatchInfo.Id);
                }
                else
                {
                    ReleaseDynamicPatchLifetime(dynamicPatchInfo.Id);
                    SetDynamicPatchState(key, PatchApplyState.Failed);
                }

                var stage = enteredHarmony ? "HarmonyPatch" : "Prepare";
                var errorMessage = HarmonyPatchDiagnostics.SafeGetExceptionMessage(ex);
                var errorSummary = HarmonyPatchDiagnostics.SafeFormatExceptionSummary(ex);
                var report = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                    dynamicPatchInfo.OriginalMethod,
                    patcherName,
                    _harmony.Id,
                    dynamicPatchInfo.Id,
                    stage,
                    ex,
                    errorMessage,
                    ExtractMethodInfos(dynamicPatchInfo));
                RecordDynamicFailureDetail(dynamicPatchInfo, stage, errorSummary);
                return new(false, errorMessage, ex, report);
            }

            SetDynamicPatchState(key, PatchApplyState.Applied);
            logger.Debug(
                $"{_logPrefix}[{(dynamicPatchInfo.IsCritical ? "Critical" : "Optional")}] {dynamicPatchInfo.Id} - Success ✓");
            return new(true, string.Empty, null, null);
        }

        private void SetDynamicPatchState(PatchRegistrationKey key, PatchApplyState state)
        {
            _patchStates[key] = state;
            _activeDynamicReservations.Remove(key);
        }

        private bool TryReserveStaticPatchLocked(
            PatchRegistrationKey key,
            object reservationToken,
            out PatchApplyState previousState)
        {
            previousState = GetPatchApplyState(key);
            if (previousState is PatchApplyState.Applied or PatchApplyState.Applying or PatchApplyState.Uncertain)
                return false;

            _activeStaticReservations[key] = reservationToken;
            _patchStates[key] = PatchApplyState.Applying;
            return true;
        }

        private void ReleaseStaticReservationsLocked(
            List<(PatchRegistrationKey Key, PatchApplyState PreviousState)> reservedStates,
            object reservationToken)
        {
            foreach (var (key, previousState) in reservedStates)
                if (_activeStaticReservations.TryGetValue(key, out var owner) &&
                    ReferenceEquals(owner, reservationToken))
                {
                    _activeStaticReservations.Remove(key);
                    if (GetPatchApplyState(key) == PatchApplyState.Applying)
                        _patchStates[key] = previousState == PatchApplyState.NotAttempted
                            ? PatchApplyState.Failed
                            : previousState;
                }
        }

        private bool OwnsStaticReservation(PatchRegistrationKey key, object? reservationToken)
        {
            if (reservationToken == null)
                return true;

            return _activeStaticReservations.TryGetValue(key, out var owner) &&
                   ReferenceEquals(owner, reservationToken);
        }

        private void SetStaticPatchFailedPreservingUncertain(
            PatchRegistrationKey key,
            object? reservationToken = null)
        {
            if (!OwnsStaticReservation(key, reservationToken))
                return;

            _activeStaticReservations.Remove(key);
            if (GetPatchApplyState(key) != PatchApplyState.Uncertain)
                _patchStates[key] = PatchApplyState.Failed;
        }

        private bool TrySetStaticPatchAppliedPreservingUncertain(
            PatchRegistrationKey key,
            MethodBase target,
            object? reservationToken = null)
        {
            if (!OwnsStaticReservation(key, reservationToken))
                return false;

            _activeStaticReservations.Remove(key);
            if (GetPatchApplyState(key) == PatchApplyState.Uncertain || _uncertainTargets.Contains(target))
            {
                _uncertainTargets.Add(target);
                _patchStates[key] = PatchApplyState.Uncertain;
                return false;
            }

            _patchStates[key] = PatchApplyState.Applied;
            return true;
        }

        private void SetDynamicPatchFailedPreservingUncertain(PatchRegistrationKey key)
        {
            _activeDynamicReservations.Remove(key);
            if (GetPatchApplyState(key) != PatchApplyState.Uncertain)
                _patchStates[key] = PatchApplyState.Failed;
        }

        private static bool IsTargetMutatingOnCurrentThread(MethodBase target)
        {
            return _threadActiveMutatingTargets?.Contains(target) == true;
        }

        private static void BeginTargetMutationOnCurrentThread(MethodBase target)
        {
            (_threadActiveMutatingTargets ??= []).Add(target);
        }

        private static void EndTargetMutationOnCurrentThread(MethodBase target)
        {
            _threadActiveMutatingTargets?.Remove(target);
        }

        private void ReleaseDynamicPatchLifetime(string patchId)
        {
            if (_dynamicPatchLifetimeLeases.Remove(patchId, out var lifetimeLease))
                lifetimeLease.Dispose();
        }

        private bool RetainDynamicPatchLifetime(string patchId)
        {
            if (!_dynamicPatchLifetimeLeases.Remove(patchId, out var lifetimeLease))
                return false;

            HarmonyIlPayloadTranspiler.RetainLeaseForProcessLifetime(lifetimeLease);
            return true;
        }

        private int RetainBucketLeases(RollbackTargetBucket bucket)
        {
            return bucket.DynamicPatches.Count(dynamicPatch => RetainDynamicPatchLifetime(dynamicPatch.Id));
        }

        private void ReleaseBucketLeases(RollbackTargetBucket bucket)
        {
            foreach (var dynamicPatch in bucket.DynamicPatches)
                ReleaseDynamicPatchLifetime(dynamicPatch.Id);
        }

        private void MarkBucketState(RollbackTargetBucket bucket, PatchApplyState state)
        {
            foreach (var staticPatch in bucket.StaticPatches)
                _patchStates[new(PatchRegistrationKind.Static, staticPatch.Id)] = state;
            foreach (var dynamicPatch in bucket.DynamicPatches)
                _patchStates[new(PatchRegistrationKind.Dynamic, dynamicPatch.Id)] = state;
        }

        private Dictionary<ExpectedOwnedPatchKey, int> CollectExpectedOwnedPatchCounts(RollbackTargetBucket bucket)
        {
            var expected = new Dictionary<ExpectedOwnedPatchKey, int>();
            foreach (var staticPatch in bucket.StaticPatches)
            {
                var methods = GetStaticPatchMethods(staticPatch.PatchType);
                AddExpected(HarmonyPatchKind.Prefix, methods.Prefix?.method);
                AddExpected(HarmonyPatchKind.Postfix, methods.Postfix?.method);
                AddExpected(HarmonyPatchKind.Transpiler, methods.Transpiler?.method);
                AddExpected(HarmonyPatchKind.Finalizer, methods.Finalizer?.method);
            }

            foreach (var dynamicPatch in bucket.DynamicPatches)
            {
                AddExpected(HarmonyPatchKind.Prefix, dynamicPatch.Prefix?.method);
                AddExpected(HarmonyPatchKind.Postfix, dynamicPatch.Postfix?.method);
                AddExpected(HarmonyPatchKind.Transpiler, dynamicPatch.Transpiler?.method);
                AddExpected(HarmonyPatchKind.Finalizer, dynamicPatch.Finalizer?.method);
            }

            return expected;

            void AddExpected(HarmonyPatchKind kind, MethodInfo? method)
            {
                if (method == null)
                    return;

                var key = new ExpectedOwnedPatchKey(kind, method);
                expected[key] = expected.GetValueOrDefault(key) + 1;
            }
        }

        private void RecordStaticFailureDetail(
            ModPatchInfo patch,
            MethodBase? original,
            string stage,
            string errorSummary)
        {
            var targetSig = original != null
                ? HarmonyPatchDiagnostics.FormatMethodSignature(original)
                : $"{patch.TargetType.FullName}.{patch.MethodName}";
            var area = string.IsNullOrWhiteSpace(patcherName) ? patcherId : patcherName;
            _recordedFailureDetails.Add(new(
                area,
                _harmony.Id,
                targetSig,
                patch.Id,
                stage,
                RitsuPatchRollbackOutcome.None,
                errorSummary));
        }

        private void RecordDynamicFailureDetail(
            DynamicPatchInfo patch,
            string stage,
            string errorSummary)
        {
            var targetSig = HarmonyPatchDiagnostics.FormatMethodSignature(patch.OriginalMethod);
            var area = string.IsNullOrWhiteSpace(patcherName) ? patcherId : patcherName;
            _recordedFailureDetails.Add(new(
                area,
                _harmony.Id,
                targetSig,
                patch.Id,
                stage,
                RitsuPatchRollbackOutcome.None,
                errorSummary));
        }

        private void RecordFailureDiagnosticLocked(
            PatchRegistrationKey key,
            bool isCritical,
            string patchId,
            PatchFailureDiagnosticReport report)
        {
            var area = string.IsNullOrWhiteSpace(patcherName) ? patcherId : patcherName;
            _recordedFailureDiagnostics[key] = new(key, isCritical, area, patchId, report);
        }

        private bool ProcessPatchResults(ReadOnlySpan<ModPatchResult> results)
        {
            var successCount = 0;
            var ignoredCount = 0;
            var failureCount = 0;
            var criticalFailureCount = 0;

            var sortedResults = results.ToArray()
                .OrderBy(r => r.Success)
                .ThenByDescending(r => r.ModPatchInfo.IsCritical)
                .ThenBy(r => r.ModPatchInfo.Id);

            foreach (var result in sortedResults)
            {
                var importance = result.ModPatchInfo.IsCritical ? "Critical" : "Optional";
                var resultKey = new PatchRegistrationKey(PatchRegistrationKind.Static, result.ModPatchInfo.Id);

                if (result.Success)
                {
                    _recordedFailureDiagnostics.Remove(resultKey);
                    successCount++;
                    if (result.Ignored)
                        ignoredCount++;

                    logger.Debug(result.Ignored
                        ? $"{_logPrefix}[{importance}] {result.ModPatchInfo.Id} - Ignored: {result.ErrorMessage}"
                        : $"{_logPrefix}[{importance}] {result.ModPatchInfo.Id} - Success ✓");
                }
                else
                {
                    failureCount++;
                    if (result.ModPatchInfo.IsCritical)
                        criticalFailureCount++;

                    var failureLog = new StringBuilder();
                    failureLog.AppendLine($"{_logPrefix}[{importance}] {result.ModPatchInfo.Id} - Failed ✗");
                    failureLog.AppendLine($"{_logPrefix}  Description: {result.ModPatchInfo.Description}");
                    failureLog.AppendLine($"{_logPrefix}  Error: {result.ErrorMessage}");
                    var diagnostic = result.DiagnosticReport;
                    if (diagnostic == null)
                    {
                        MethodBase? original = null;
                        try
                        {
                            original = GetOriginalMethod(result.ModPatchInfo);
                        }
                        catch
                        {
                            // Ignore target resolution errors while formatting diagnostics.
                        }

                        diagnostic = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                            original,
                            patcherName,
                            _harmony.Id,
                            result.ModPatchInfo.Id,
                            "Summary",
                            result.Exception,
                            result.ErrorMessage,
                            TryGetStaticPatchMethodInfos(result.ModPatchInfo.PatchType));
                    }

                    RecordFailureDiagnosticLocked(
                        resultKey,
                        result.ModPatchInfo.IsCritical,
                        result.ModPatchInfo.Id,
                        diagnostic);
                    failureLog.AppendLine(diagnostic.FormattedLog);
                    if (result.Exception != null)
                        failureLog.Append(
                            $"{_logPrefix}  Exception: {HarmonyPatchDiagnostics.SafeFormatException(result.Exception)}");

                    logger.ErrorNoTrace(failureLog.ToString());
                }
            }

            var summaryText =
                $"{_logPrefix}Patch application complete: {successCount - ignoredCount} applied, {ignoredCount} ignored, {failureCount} failed, {results.Length} total";
            if (failureCount == 0)
            {
                logger.Info(summaryText);
                return true;
            }

            if (criticalFailureCount == 0)
            {
                logger.Warn($"{summaryText} (no critical failures)");
                return true;
            }

            logger.ErrorNoTrace($"{summaryText} ({criticalFailureCount} critical failure(s); mod loading blocked)");
            return false;
        }

        private MethodBase? GetOriginalMethod(ModPatchInfo modPatchInfo)
        {
            if (_resolvedStaticTargets.TryGetValue(modPatchInfo, out var target) && target != null)
                return target;
            target = PatchTargetMethodResolver.Resolve(modPatchInfo);
            if (target != null)
                _resolvedStaticTargets[modPatchInfo] = target;
            return target;
        }

        private HarmonyPatchBatch.Methods GetStaticPatchMethods(Type patchType)
        {
            if (_staticPatchMethods.TryGetValue(patchType, out var methods))
                return methods;
            var attributes = HarmonyMethodExtensions.GetMergedFromType(patchType);
            methods = new(
                CreateHarmonyMethod(GetPatchMethod(patchType, "Prefix"), attributes),
                CreateHarmonyMethod(GetPatchMethod(patchType, "Postfix"), attributes),
                CreateHarmonyMethod(GetPatchMethod(patchType, "Transpiler"), attributes),
                CreateHarmonyMethod(GetPatchMethod(patchType, "Finalizer"), attributes));
            _staticPatchMethods.Add(patchType, methods);
            return methods;
        }

        private List<MethodInfo>? TryGetStaticPatchMethodInfos(Type patchType)
        {
            try
            {
                return ExtractMethodInfos(GetStaticPatchMethods(patchType));
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return null;
            }
        }

        private ModPatchResult[] ApplyStaticPatchGroups(
            IReadOnlyList<ModPatchInfo> patches,
            object? reservationToken = null)
        {
            var results = new ModPatchResult[patches.Count];
            var groups = new Dictionary<MethodBase, List<int>>();
            for (var i = 0; i < patches.Count; i++)
            {
                var patch = patches[i];
                var key = new PatchRegistrationKey(PatchRegistrationKind.Static, patch.Id);
                try
                {
                    ConsumeTargetPreparationFailure(key);
                    var original = GetOriginalMethod(patch);
                    if (original == null)
                    {
                        results[i] = ApplyPatch(patch, reservationToken);
                        continue;
                    }

                    if (!groups.TryGetValue(original, out var indices))
                        groups.Add(original, indices = []);
                    indices.Add(i);
                }
                catch (Exception exception) when (RitsuLibExceptionPolicy.IsRecoverable(exception))
                {
                    SetStaticPatchFailedPreservingUncertain(key, reservationToken);
                    var errorMessage = HarmonyPatchDiagnostics.SafeGetExceptionMessage(exception);
                    RecordStaticFailureDetail(patch, null, "PrepareOrResolve",
                        HarmonyPatchDiagnostics.SafeFormatExceptionSummary(exception));
                    results[i] = ModPatchResult.CreateFailure(patch, errorMessage, exception);
                }
            }

            var avoidedRebuilds = 0;
            foreach (var (original, indices) in groups)
            {
                if (_uncertainTargets.Contains(original))
                {
                    var uncertainMessage =
                        $"Target '{HarmonyPatchDiagnostics.FormatMethodSignature(original)}' is already in Uncertain state; skipped batch.";
                    foreach (var i in indices)
                    {
                        var patch = patches[i];
                        SetStaticPatchFailedPreservingUncertain(
                            new(PatchRegistrationKind.Static, patch.Id),
                            reservationToken);
                        RecordStaticFailureDetail(patch, original, "PreCheckUncertainTarget", uncertainMessage);
                        results[i] = ModPatchResult.CreateFailure(patch, uncertainMessage);
                    }

                    continue;
                }

                if (IsTargetMutatingOnCurrentThread(original))
                {
                    var reentrantMessage =
                        $"Target '{HarmonyPatchDiagnostics.FormatMethodSignature(original)}' is already being mutated by an outer patch operation on this thread; rejected nested same-target batch.";
                    foreach (var i in indices)
                    {
                        var patch = patches[i];
                        SetStaticPatchFailedPreservingUncertain(
                            new(PatchRegistrationKind.Static, patch.Id),
                            reservationToken);
                        var report = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                            original,
                            patcherName,
                            _harmony.Id,
                            patch.Id,
                            "ReEntrantTargetMutation",
                            null,
                            reentrantMessage,
                            TryGetStaticPatchMethodInfos(patch.PatchType));
                        RecordStaticFailureDetail(patch, original, "ReEntrantTargetMutation", reentrantMessage);
                        results[i] = ModPatchResult.CreateFailure(patch, reentrantMessage, null, report);
                    }

                    continue;
                }

                var applied = false;
                AtomicApplyResult? blockedBatch = null;
                var batchUncertain = false;
                Exception? batchUncertainException = null;
                if (indices.Count > 1)
                {
                    var enteredMutation = false;
                    try
                    {
                        var methods = indices.Select(i => GetStaticPatchMethods(patches[i].PatchType)).ToArray();
                        if (original.IsDeclaredMember() && methods.All(static method => method.HasPatchMethods))
                        {
                            AtomicApplyResult batchOutcome;
                            BeginTargetMutationOnCurrentThread(original);
                            try
                            {
                                batchOutcome = HarmonyPatchBatch.TryApplyAtomic(
                                    _harmony,
                                    original,
                                    methods,
                                    out enteredMutation);
                            }
                            finally
                            {
                                EndTargetMutationOnCurrentThread(original);
                            }

                            switch (batchOutcome.Status)
                            {
                                case AtomicApplyStatus.Applied:
                                    applied = true;
                                    avoidedRebuilds += indices.Count - 1;
                                    break;
                                case AtomicApplyStatus.BlockedExternalOpenGeneric:
                                case AtomicApplyStatus.BlockedIncompleteSnapshot:
                                    blockedBatch = batchOutcome;
                                    break;
                            }
                        }
                    }
                    catch (Exception exception) when (RitsuLibExceptionPolicy.IsRecoverable(exception))
                    {
                        if (enteredMutation)
                        {
                            batchUncertain = true;
                            batchUncertainException = exception;
                            _uncertainTargets.Add(original);
                            logger.Debug(
                                $"{_logPrefix}Batch for {HarmonyPatchDiagnostics.FormatMethodSignature(original)} failed after entering Harmony mutation; marking target Uncertain without item-by-item retry.");
                        }
                        else
                        {
                            logger.Warn(
                                $"{_logPrefix}Batch for {FormatMethod(original)} unavailable before Harmony mutation; isolating patches: {HarmonyPatchDiagnostics.SafeGetExceptionMessage(exception)}");
                        }
                    }
                }

                if (blockedBatch is { } blocked)
                {
                    var preCheck = HarmonyPatchDiagnostics.CheckExternalOpenGenericConflict(original, _harmony.Id);
                    var reason = preCheck.Reason ??
                                 blocked.Detail ??
                                 "Blocked by open-generic patch safety pre-check.";
                    foreach (var i in indices)
                    {
                        var patch = patches[i];
                        SetStaticPatchFailedPreservingUncertain(
                            new(PatchRegistrationKind.Static, patch.Id),
                            reservationToken);
                        var report = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                            original,
                            patcherName,
                            _harmony.Id,
                            patch.Id,
                            "OpenGenericPreCheck",
                            null,
                            reason,
                            TryGetStaticPatchMethodInfos(patch.PatchType),
                            preCheck.ConflictingPatch);
                        RecordStaticFailureDetail(patch, original, "OpenGenericPreCheck", reason);
                        results[i] = ModPatchResult.CreateFailure(patch, reason, null, report);
                    }

                    continue;
                }

                if (batchUncertain && batchUncertainException != null)
                {
                    var batchError =
                        $"Batch failed after entering Harmony mutation (target marked Uncertain): {HarmonyPatchDiagnostics.SafeGetExceptionMessage(batchUncertainException)}";
                    var batchSummary = HarmonyPatchDiagnostics.SafeFormatExceptionSummary(batchUncertainException);
                    foreach (var i in indices)
                    {
                        var patch = patches[i];
                        var key = new PatchRegistrationKey(PatchRegistrationKind.Static, patch.Id);
                        _patchStates[key] = PatchApplyState.Uncertain;
                        _activeStaticReservations.Remove(key);
                        var report = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                            original,
                            patcherName,
                            _harmony.Id,
                            patch.Id,
                            "HarmonyBatchUpdateWrapper",
                            batchUncertainException,
                            batchError,
                            TryGetStaticPatchMethodInfos(patch.PatchType));
                        RecordStaticFailureDetail(patch, original, "HarmonyBatchUpdateWrapper",
                            batchSummary);
                        results[i] = ModPatchResult.CreateFailure(patch, batchError,
                            batchUncertainException, report);
                    }

                    continue;
                }

                foreach (var i in indices)
                {
                    var patch = patches[i];
                    if (!applied)
                    {
                        results[i] = ApplyPatch(patch, reservationToken);
                        continue;
                    }

                    var key = new PatchRegistrationKey(PatchRegistrationKind.Static, patch.Id);
                    if (!TrySetStaticPatchAppliedPreservingUncertain(key, original, reservationToken))
                    {
                        var uncertainAfterApply =
                            $"Target '{HarmonyPatchDiagnostics.FormatMethodSignature(original)}' became Uncertain during batch application of '{patch.Id}'.";
                        RecordStaticFailureDetail(patch, original, "PostApplyUncertainTarget", uncertainAfterApply);
                        results[i] = ModPatchResult.CreateFailure(patch, uncertainAfterApply);
                    }
                    else
                    {
                        results[i] = ModPatchResult.CreateSuccess(patch);
                    }
                }
            }

            if (avoidedRebuilds > 0)
                logger.Info(
                    $"{_logPrefix}Batched {patches.Count} patch definitions across {groups.Count} targets; avoided {avoidedRebuilds} wrapper rebuilds.");
            return results;
        }

        private Dictionary<DynamicPatchInfo, DynamicApplyOutcome>
            ApplyDynamicPatchGroups(DynamicPatchInfo[] patches)
        {
            var results = new Dictionary<DynamicPatchInfo, DynamicApplyOutcome>();
            foreach (var patch in patches)
            {
                var key = new PatchRegistrationKey(PatchRegistrationKind.Dynamic, patch.Id);
                IDisposable? lease = null;
                try
                {
                    ConsumeTargetPreparationFailure(key);
                    if (!patch.HasPatchMethods)
                        throw new InvalidOperationException(
                            $"No valid patch methods found for dynamic patch '{patch.Id}'.");
                    lease = patch.AcquireLifetimeLease();
                    if (lease != null)
                        _dynamicPatchLifetimeLeases.Add(patch.Id, lease);
                }
                catch (Exception exception) when (RitsuLibExceptionPolicy.IsRecoverable(exception))
                {
                    lease?.Dispose();
                    SetDynamicPatchFailedPreservingUncertain(key);
                    var errorMessage = HarmonyPatchDiagnostics.SafeGetExceptionMessage(exception);
                    var report = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                        patch.OriginalMethod,
                        patcherName,
                        _harmony.Id,
                        patch.Id,
                        "Prepare",
                        exception,
                        errorMessage,
                        ExtractMethodInfos(patch));
                    RecordDynamicFailureDetail(patch, "Prepare",
                        HarmonyPatchDiagnostics.SafeFormatExceptionSummary(exception));
                    results.Add(patch, new(false, errorMessage, exception, report));
                }
            }

            foreach (var group in patches.Where(patch => !results.ContainsKey(patch))
                         .GroupBy(patch => patch.OriginalMethod))
            {
                var original = group.Key;
                var entries = group.ToArray();

                if (_uncertainTargets.Contains(original))
                {
                    var uncertainMessage =
                        $"Target '{HarmonyPatchDiagnostics.FormatMethodSignature(original)}' is already in Uncertain state; skipped dynamic batch.";
                    foreach (var patch in entries)
                    {
                        ReleaseDynamicPatchLifetime(patch.Id);
                        SetDynamicPatchFailedPreservingUncertain(new(PatchRegistrationKind.Dynamic, patch.Id));
                        var report = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                            original,
                            patcherName,
                            _harmony.Id,
                            patch.Id,
                            "PreCheckUncertainTarget",
                            null,
                            uncertainMessage,
                            ExtractMethodInfos(patch));
                        RecordDynamicFailureDetail(patch, "PreCheckUncertainTarget", uncertainMessage);
                        results.Add(patch, new(false, uncertainMessage, null, report));
                    }

                    continue;
                }

                if (IsTargetMutatingOnCurrentThread(original))
                {
                    var reentrantMessage =
                        $"Target '{HarmonyPatchDiagnostics.FormatMethodSignature(original)}' is already being mutated by an outer patch operation on this thread; rejected nested same-target dynamic batch.";
                    foreach (var patch in entries)
                    {
                        ReleaseDynamicPatchLifetime(patch.Id);
                        SetDynamicPatchFailedPreservingUncertain(new(PatchRegistrationKind.Dynamic, patch.Id));
                        var report = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                            original,
                            patcherName,
                            _harmony.Id,
                            patch.Id,
                            "ReEntrantTargetMutation",
                            null,
                            reentrantMessage,
                            ExtractMethodInfos(patch));
                        RecordDynamicFailureDetail(patch, "ReEntrantTargetMutation", reentrantMessage);
                        results.Add(patch, new(false, reentrantMessage, null, report));
                    }

                    continue;
                }

                var applied = false;
                AtomicApplyResult? blockedBatch = null;
                var batchUncertain = false;
                Exception? batchUncertainException = null;
                if (entries.Length > 1)
                {
                    var enteredMutation = false;
                    try
                    {
                        if (original.IsDeclaredMember())
                        {
                            AtomicApplyResult batchOutcome;
                            BeginTargetMutationOnCurrentThread(original);
                            try
                            {
                                batchOutcome = HarmonyPatchBatch.TryApplyAtomic(
                                    _harmony,
                                    original,
                                    [
                                        .. entries.Select(static patch => new HarmonyPatchBatch.Methods(patch.Prefix,
                                            patch.Postfix,
                                            patch.Transpiler, patch.Finalizer)),
                                    ],
                                    out enteredMutation);
                            }
                            finally
                            {
                                EndTargetMutationOnCurrentThread(original);
                            }

                            switch (batchOutcome.Status)
                            {
                                case AtomicApplyStatus.Applied:
                                    applied = true;
                                    break;
                                case AtomicApplyStatus.BlockedExternalOpenGeneric:
                                case AtomicApplyStatus.BlockedIncompleteSnapshot:
                                    blockedBatch = batchOutcome;
                                    break;
                            }
                        }
                    }
                    catch (Exception exception) when (RitsuLibExceptionPolicy.IsRecoverable(exception))
                    {
                        if (enteredMutation)
                        {
                            batchUncertain = true;
                            batchUncertainException = exception;
                            _uncertainTargets.Add(original);
                            logger.Debug(
                                $"{_logPrefix}Dynamic batch for {HarmonyPatchDiagnostics.FormatMethodSignature(original)} failed after entering Harmony mutation; marking target Uncertain without item-by-item retry.");
                        }
                        else
                        {
                            logger.Warn(
                                $"{_logPrefix}Dynamic batch for {FormatMethod(original)} unavailable before Harmony mutation; isolating patches: {HarmonyPatchDiagnostics.SafeGetExceptionMessage(exception)}");
                        }
                    }
                }

                if (blockedBatch is { } blocked)
                {
                    var preCheck = HarmonyPatchDiagnostics.CheckExternalOpenGenericConflict(original, _harmony.Id);
                    var reason = preCheck.Reason ??
                                 blocked.Detail ??
                                 "Blocked by open-generic patch safety pre-check.";
                    foreach (var patch in entries)
                    {
                        ReleaseDynamicPatchLifetime(patch.Id);
                        SetDynamicPatchState(new(PatchRegistrationKind.Dynamic, patch.Id), PatchApplyState.Failed);
                        var report = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                            original,
                            patcherName,
                            _harmony.Id,
                            patch.Id,
                            "OpenGenericPreCheck",
                            null,
                            reason,
                            ExtractMethodInfos(patch),
                            preCheck.ConflictingPatch);
                        RecordDynamicFailureDetail(patch, "OpenGenericPreCheck", reason);
                        results.Add(patch, new(false, reason, null, report));
                    }

                    continue;
                }

                if (batchUncertain && batchUncertainException != null)
                {
                    var batchError =
                        $"Dynamic batch failed after entering Harmony mutation (target marked Uncertain): {HarmonyPatchDiagnostics.SafeGetExceptionMessage(batchUncertainException)}";
                    var batchSummary = HarmonyPatchDiagnostics.SafeFormatExceptionSummary(batchUncertainException);
                    foreach (var patch in entries)
                    {
                        SetDynamicPatchState(new(PatchRegistrationKind.Dynamic, patch.Id), PatchApplyState.Uncertain);
                        RetainDynamicPatchLifetime(patch.Id);
                        var report = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                            original,
                            patcherName,
                            _harmony.Id,
                            patch.Id,
                            "HarmonyBatchUpdateWrapper",
                            batchUncertainException,
                            batchError,
                            ExtractMethodInfos(patch));
                        RecordDynamicFailureDetail(patch, "HarmonyBatchUpdateWrapper",
                            batchSummary);
                        results.Add(patch,
                            new(false, batchError, batchUncertainException, report));
                    }

                    continue;
                }

                foreach (var patch in entries)
                {
                    if (!applied)
                    {
                        results.Add(patch, ApplyDynamicPatch(patch));
                        continue;
                    }

                    SetDynamicPatchState(new(PatchRegistrationKind.Dynamic, patch.Id), PatchApplyState.Applied);
                    results.Add(patch, new(true, string.Empty, null, null));
                }
            }

            return results;
        }

        private static bool AreEquivalentDynamicPatchDefinitions(DynamicPatchInfo existing, DynamicPatchInfo candidate)
        {
            if (ReferenceEquals(existing, candidate))
                return true;

            return Equals(existing.OriginalMethod, candidate.OriginalMethod) &&
                   existing.IsCritical == candidate.IsCritical &&
                   AreEquivalentHarmonyMethods(existing.Prefix, candidate.Prefix) &&
                   AreEquivalentHarmonyMethods(existing.Postfix, candidate.Postfix) &&
                   AreEquivalentHarmonyMethods(existing.Transpiler, candidate.Transpiler) &&
                   AreEquivalentHarmonyMethods(existing.Finalizer, candidate.Finalizer);
        }

        private static bool AreEquivalentHarmonyMethods(HarmonyMethod? left, HarmonyMethod? right)
        {
            if (ReferenceEquals(left, right))
                return true;
            if (left == null || right == null)
                return false;

            return Equals(left.method, right.method) &&
                   left.priority == right.priority &&
                   left.methodType == right.methodType &&
                   AreEquivalentStringArrays(left.before, right.before) &&
                   AreEquivalentStringArrays(left.after, right.after);
        }

        private static bool AreEquivalentStringArrays(string[]? left, string[]? right)
        {
            if (left is null or { Length: 0 } && right is null or { Length: 0 })
                return true;
            if (left == null || right == null || left.Length != right.Length)
                return false;

            for (var i = 0; i < left.Length; i++)
                if (!string.Equals(left[i], right[i], StringComparison.Ordinal))
                    return false;

            return true;
        }

        private static List<MethodInfo> ExtractMethodInfos(HarmonyPatchBatch.Methods methods)
        {
            var list = new List<MethodInfo>(4);
            if (methods.Prefix?.method != null)
                list.Add(methods.Prefix.method);
            if (methods.Postfix?.method != null)
                list.Add(methods.Postfix.method);
            if (methods.Transpiler?.method != null)
                list.Add(methods.Transpiler.method);
            if (methods.Finalizer?.method != null)
                list.Add(methods.Finalizer.method);
            return list;
        }

        private static List<MethodInfo> ExtractMethodInfos(DynamicPatchInfo patch)
        {
            var list = new List<MethodInfo>(4);
            if (patch.Prefix?.method != null)
                list.Add(patch.Prefix.method);
            if (patch.Postfix?.method != null)
                list.Add(patch.Postfix.method);
            if (patch.Transpiler?.method != null)
                list.Add(patch.Transpiler.method);
            if (patch.Finalizer?.method != null)
                list.Add(patch.Finalizer.method);
            return list;
        }

        private sealed class RollbackTargetBucket
        {
            public List<ModPatchInfo> StaticPatches { get; } = [];
            public List<DynamicPatchInfo> DynamicPatches { get; } = [];

            public string RepresentativePatchId =>
                StaticPatches.Count > 0 ? StaticPatches[0].Id :
                DynamicPatches.Count > 0 ? DynamicPatches[0].Id : "<unknown>";
        }

        private readonly record struct DynamicApplyOutcome(
            bool Success,
            string ErrorMessage,
            Exception? Exception,
            PatchFailureDiagnosticReport? DiagnosticReport);

        private static MethodInfo? GetPatchMethod(Type patchType, string methodName)
        {
            return patchType.GetMethod(
                methodName,
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic
            );
        }

        private static HarmonyMethod? CreateHarmonyMethod(MethodInfo? patchMethod, HarmonyMethod classAttributes)
        {
            if (patchMethod == null)
                return null;

            var harmonyMethod = classAttributes.Merge(new(patchMethod));
            harmonyMethod.method = patchMethod;
            return harmonyMethod;
        }

        private static IEnumerable<Patch> EnumeratePatches(Patches patchInfo, HarmonyPatchType patchType)
        {
            if (patchType is HarmonyPatchType.All or HarmonyPatchType.Prefix)
                foreach (var patch in patchInfo.Prefixes)
                    yield return patch;

            if (patchType is HarmonyPatchType.All or HarmonyPatchType.Postfix)
                foreach (var patch in patchInfo.Postfixes)
                    yield return patch;

            if (patchType is HarmonyPatchType.All or HarmonyPatchType.Transpiler)
                foreach (var patch in patchInfo.Transpilers)
                    yield return patch;

            // ReSharper disable once InvertIf
            if (patchType is HarmonyPatchType.All or HarmonyPatchType.Finalizer)
                foreach (var patch in patchInfo.Finalizers)
                    yield return patch;

            if (patchType is HarmonyPatchType.All or HarmonyPatchType.InnerPrefix)
                foreach (var patch in patchInfo.InnerPrefixes)
                    yield return patch;

            // ReSharper disable once InvertIf
            if (patchType is HarmonyPatchType.All or HarmonyPatchType.InnerPostfix)
                foreach (var patch in patchInfo.InnerPostfixes)
                    yield return patch;
        }

        private static bool MatchesPatch(
            Patch patch,
            string owner,
            Type? patchDeclaringType,
            string? patchMethodName)
        {
            if (patch.owner != owner)
                return false;

            MethodInfo? patchMethod;
            try
            {
                patchMethod = patch.PatchMethod;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                _ = ex;
                return false;
            }

            if (patchMethod == null)
                return false;

            if (patchDeclaringType != null && patchMethod.DeclaringType != patchDeclaringType)
                return false;

            return string.IsNullOrEmpty(patchMethodName) || patchMethod.Name == patchMethodName;
        }

        private static string FormatMethod(MethodBase method)
        {
            return $"{method.DeclaringType?.FullName}.{method.Name}";
        }
    }
}

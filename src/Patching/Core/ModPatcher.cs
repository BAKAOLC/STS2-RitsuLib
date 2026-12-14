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

    internal enum PatchApplyState
    {
        NotAttempted = 0,
        Applied = 1,
        Failed = 2,
        Uncertain = 3,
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
        private readonly Dictionary<string, IDisposable> _dynamicPatchLifetimeLeases = [];
        private readonly Harmony _harmony = new(patcherId);

        private readonly string _logPrefix =
            string.IsNullOrEmpty(patcherName) ? "[Patcher] " : $"[Patcher - {patcherName}] ";

        private readonly Dictionary<PatchRegistrationKey, PatchApplyState> _patchStates = [];
        private readonly List<PatchFailureDetail> _recordedFailureDetails = [];
        private readonly Dictionary<ModPatchInfo, MethodBase?> _resolvedStaticTargets = [];
        private readonly Dictionary<Type, HarmonyPatchBatch.Methods> _staticPatchMethods = [];
        private readonly List<DynamicPatchInfo> _registeredDynamicPatches = [];
        private readonly List<ModPatchInfo> _registeredPatches = [];
        private readonly Dictionary<PatchRegistrationKey, Exception> _targetPreparationFailures = [];
        private readonly HashSet<MethodBase> _uncertainTargets = [];

        internal bool UseFrameworkPreCheckPolicy { get; set; }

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
        public int RegisteredPatchCount => _registeredPatches.Count;

        /// <summary>
        ///     <para xml:lang="en">Gets the number of registered dynamic patches.</para>
        ///     <para xml:lang="zh-CN">获取已注册动态补丁的数量。</para>
        /// </summary>
        public int RegisteredDynamicPatchCount => _registeredDynamicPatches.Count;

        /// <summary>
        ///     <para xml:lang="en">Gets the number of patches currently marked as applied.</para>
        ///     <para xml:lang="zh-CN">获取当前标记为已应用的补丁数量。</para>
        /// </summary>
        public int AppliedPatchCount => _patchStates.Count(static kvp => kvp.Value == PatchApplyState.Applied);

        /// <summary>
        ///     <para xml:lang="en">Read-only view of all registered static patch definitions.</para>
        ///     <para xml:lang="zh-CN">所有已注册静态补丁定义的只读视图。</para>
        /// </summary>
        public IReadOnlyList<ModPatchInfo> RegisteredPatches => _registeredPatches;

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
            return [.. _recordedFailureDetails];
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

            ValidatePatchType(modPatchInfo);
            PatchLog.Bind(modPatchInfo.PatchType, logger);

            _registeredPatches.Add(modPatchInfo);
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
            TryRegisterDynamicPatch(dynamicPatchInfo);
        }

        private bool TryRegisterDynamicPatch(DynamicPatchInfo dynamicPatchInfo)
        {
            ArgumentNullException.ThrowIfNull(dynamicPatchInfo);

            if (_registeredDynamicPatches.Any(p => p.Id == dynamicPatchInfo.Id))
            {
                logger.Warn(
                    $"{_logPrefix}Dynamic patch '{dynamicPatchInfo.Id}' already registered, skipping duplicate");
                return false;
            }

            _registeredDynamicPatches.Add(dynamicPatchInfo);
            logger.Debug(
                $"{_logPrefix}Registered dynamic patch: {dynamicPatchInfo.Id} - {dynamicPatchInfo.Description}");
            return true;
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
        ///         Registers and immediately applies previously unregistered dynamic patch IDs. Duplicate IDs are
        ///         skipped. When a critical patch fails and <paramref name="rollbackOnCriticalFailure" /> is
        ///         <see langword="true" />, attempts to remove all patches owned by this patcher.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册并立即应用此前未注册 ID 的动态补丁，重复 ID 会被跳过。严重补丁失败且
        ///         <paramref name="rollbackOnCriticalFailure" /> 为 <see langword="true" /> 时，尝试移除此
        ///         补丁器拥有的所有补丁。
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

            var patches = candidates.Where(TryRegisterDynamicPatch).ToArray();
            if (patches.Length == 0)
                return true;

            logger.Info($"{_logPrefix}Applying {patches.Length} dynamic patch(es)...");

            foreach (var patch in patches)
            {
                HarmonyPatchDiagnostics.WarnIfClosedGenericTarget(patch.OriginalMethod, patch.Id, _harmony.Id);
                PreparePatchTarget(new(PatchRegistrationKind.Dynamic, patch.Id), () => patch.OriginalMethod);
            }

            var successCount = 0;
            var failureCount = 0;
            var criticalFailureCount = 0;
            var patchResults = ApplyDynamicPatchGroups(patches);

            foreach (var patch in patches)
            {
                logger.Debug(
                    $"{_logPrefix}[{(patch.IsCritical ? "Critical" : "Optional")}] {patch.Id} - Begin");
                var (success, errorMessage, exception, diagnosticReport) = patchResults[patch];

                if (success)
                {
                    successCount++;
                    logger.Debug(
                        $"{_logPrefix}[{(patch.IsCritical ? "Critical" : "Optional")}] {patch.Id} - Success ✓");
                    continue;
                }

                failureCount++;
                if (patch.IsCritical)
                    criticalFailureCount++;

                var sb = new StringBuilder();
                sb.AppendLine($"{_logPrefix}[{(patch.IsCritical ? "Critical" : "Optional")}] {patch.Id} - Failed ✗");
                if (diagnosticReport != null)
                    sb.AppendLine(diagnosticReport.FormattedLog);
                if (exception != null)
                    sb.Append($"Exception: {exception}");
                else
                    sb.Append($"Error: {errorMessage}");
                logger.ErrorNoTrace(sb.ToString());
            }

            logger.Info(
                $"{_logPrefix}Dynamic patch application complete: {successCount}/{patches.Length} succeeded");

            if (failureCount > 0)
                logger.ErrorNoTrace(
                    criticalFailureCount > 0
                        ? $"{_logPrefix}{failureCount} dynamic patch(es) failed, including {criticalFailureCount} critical failure(s)"
                        : $"{_logPrefix}{failureCount} dynamic patch(es) failed, but no critical failures");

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
            if (IsApplied)
            {
                logger.Warn($"{_logPrefix}Patches have already been applied, skipping");
                return true;
            }

            PrepareRegisteredPatchTargets();
            logger.Info($"{_logPrefix}Applying {_registeredPatches.Count} patches...");
            var results = ApplyStaticPatchGroups(_registeredPatches);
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
                else
                    logger.ErrorNoTrace(
                        $"{_logPrefix}Critical patches succeeded, but some optional patches failed to apply");
            }
            else
            {
                if (autoRollbackOnCriticalFailure)
                {
                    logger.ErrorNoTrace($"{_logPrefix}Critical patch(es) failed, rolling back all patches...");
                    UnpatchAll();
                }
                else
                {
                    logger.ErrorNoTrace(
                        $"{_logPrefix}Critical patch(es) failed; deferring rollback to framework coordinator.");
                }

                IsApplied = false;
            }

            return success;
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
            if (!IsApplied)
                throw new InvalidOperationException(
                    $"{nameof(PatchAll)} must complete before applying late static patches.");

            var registeredIds = _registeredPatches.Select(patch => patch.Id).ToHashSet(StringComparer.Ordinal);
            HashSet<string> pendingIds = new(StringComparer.Ordinal);
            List<ModPatchInfo> pending = [];
            foreach (var modPatchInfo in patches)
            {
                var key = new PatchRegistrationKey(PatchRegistrationKind.Static, modPatchInfo.Id);
                if (GetPatchApplyState(key) == PatchApplyState.Applied || !pendingIds.Add(modPatchInfo.Id))
                    continue;

                if (registeredIds.Add(modPatchInfo.Id))
                {
                    ValidatePatchType(modPatchInfo);
                    PatchLog.Bind(modPatchInfo.PatchType, logger);
                    _registeredPatches.Add(modPatchInfo);
                }

                PreparePatchTarget(key, () => GetOriginalMethod(modPatchInfo));
                pending.Add(modPatchInfo);
            }

            foreach (var result in ApplyStaticPatchGroups(pending))
            {
                if (result.Success)
                    continue;

                var importance = result.ModPatchInfo.IsCritical ? "Critical" : "Optional";
                logger.ErrorNoTrace(
                    $"{_logPrefix}[Late][{importance}] {result.ModPatchInfo.Id} failed: {result.ErrorMessage}");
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
                .Select(patch => patch.PatchMethod).ToHashSet();
            var removed = patchMethods.Count == 0
                ? 0
                : HarmonyPatchBatch.Remove(originalMethod, owner, patchType, patchMethods);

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
            var area = string.IsNullOrWhiteSpace(areaName) ? patcherId : areaName;
            var details = new List<PatchFailureDetail>(_recordedFailureDetails);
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
                    details.Add(new(
                        area,
                        _harmony.Id,
                        $"{patchInfo.TargetType.FullName}.{patchInfo.MethodName}",
                        patchInfo.Id,
                        "Rollback",
                        RitsuPatchRollbackOutcome.Failed,
                        $"Could not resolve target during rollback: {ex.Message}"));
                    logger.ErrorNoTrace(
                        $"{_logPrefix}✗ Failed to resolve patch target during rollback: {patchInfo.Id} - {ex.Message}");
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

                var snapshot = HarmonyPatchDiagnostics.InspectTargetPatches(original);
                if (!snapshot.IsComplete)
                {
                    _uncertainTargets.Add(original);
                    uncertainTargets++;
                    retainedDynamicLeases += RetainBucketLeases(bucket);
                    MarkBucketState(bucket, PatchApplyState.Uncertain);
                    var reason = snapshot.ReadError ?? "Harmony patch snapshot incomplete";
                    details.Add(new(
                        area,
                        _harmony.Id,
                        targetSignature,
                        representativePatchId,
                        "Rollback",
                        RitsuPatchRollbackOutcome.SkippedIncompleteSnapshot,
                        reason));
                    logger.Warn(
                        $"{_logPrefix}Skipped rollback on {targetSignature} because patch snapshot was incomplete: {reason}");
                    continue;
                }

                var externalOpenGeneric = snapshot.Entries.FirstOrDefault(entry =>
                    !string.Equals(entry.Owner, _harmony.Id, StringComparison.Ordinal) &&
                    (entry.IsOpenGeneric || entry.DeclaringTypeIsOpenGeneric));
                if (externalOpenGeneric != null)
                {
                    _uncertainTargets.Add(original);
                    uncertainTargets++;
                    retainedDynamicLeases += RetainBucketLeases(bucket);
                    MarkBucketState(bucket, PatchApplyState.Uncertain);
                    var reason =
                        $"External open-generic {externalOpenGeneric.Kind} '{externalOpenGeneric.MethodSignature}' (owner={externalOpenGeneric.Owner}) present on target.";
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
                    continue;
                }

                var ownedEntries = snapshot.Entries
                    .Where(entry => string.Equals(entry.Owner, _harmony.Id, StringComparison.Ordinal))
                    .ToArray();
                if (ownedEntries.Length == 0)
                {
                    ReleaseBucketLeases(bucket);
                    MarkBucketState(bucket, PatchApplyState.NotAttempted);
                    continue;
                }

                var expectedPatchMethods = CollectExpectedOwnedMethods(bucket);
                var hasAmbiguousOwnedEntry = ownedEntries.Any(entry =>
                    entry.PatchMethod == null || !expectedPatchMethods.Contains(entry.PatchMethod));
                if (hasAmbiguousOwnedEntry)
                {
                    _uncertainTargets.Add(original);
                    uncertainTargets++;
                    retainedDynamicLeases += RetainBucketLeases(bucket);
                    MarkBucketState(bucket, PatchApplyState.Uncertain);
                    const string reason =
                        "Detected unexpected Harmony patch entry sharing the same owner ID on this target; skipped rollback to avoid removing unrelated owned patches.";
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
                    _harmony.Unpatch(original, HarmonyPatchType.All, _harmony.Id);
                    ReleaseBucketLeases(bucket);
                    MarkBucketState(bucket, PatchApplyState.NotAttempted);
                    removedTargets++;
                    logger.Debug($"{_logPrefix}✓ Removed owned patches from {targetSignature}");
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    _uncertainTargets.Add(original);
                    failedTargets++;
                    retainedDynamicLeases += RetainBucketLeases(bucket);
                    MarkBucketState(bucket, PatchApplyState.Uncertain);
                    var report = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                        original,
                        area,
                        _harmony.Id,
                        representativePatchId,
                        "Rollback",
                        ex,
                        ex.Message);
                    details.Add(new(
                        area,
                        _harmony.Id,
                        targetSignature,
                        representativePatchId,
                        "Rollback",
                        RitsuPatchRollbackOutcome.Failed,
                        ex.GetBaseException().Message));
                    logger.ErrorNoTrace(
                        $"{_logPrefix}✗ Failed to remove patches from {targetSignature}:{Environment.NewLine}{report.FormattedLog}{Environment.NewLine}Exception: {ex}");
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
                else if (state != PatchApplyState.Applied)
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
            foreach (var patch in _registeredPatches)
                PreparePatchTarget(new(PatchRegistrationKind.Static, patch.Id), () => GetOriginalMethod(patch));

            foreach (var patch in _registeredDynamicPatches)
            {
                HarmonyPatchDiagnostics.WarnIfClosedGenericTarget(patch.OriginalMethod, patch.Id, _harmony.Id);
                PreparePatchTarget(new(PatchRegistrationKind.Dynamic, patch.Id), () => patch.OriginalMethod);
            }
        }

        private void PreparePatchTarget(PatchRegistrationKey key, Func<MethodBase?> resolveTarget)
        {
            try
            {
                if (resolveTarget() is { } target)
                {
                    HarmonyPatchDiagnostics.WarnIfClosedGenericTarget(target, key.Id, _harmony.Id);
                    PatchInliningGuard.Prepare(target);
                }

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

        private ModPatchResult ApplyPatch(ModPatchInfo modPatchInfo)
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
                    _patchStates[key] = PatchApplyState.Failed;
                    if (modPatchInfo.IgnoreIfTargetMissing)
                        return ModPatchResult.CreateIgnored(
                            modPatchInfo,
                            $"Target method not found but patch is marked ignorable: {modPatchInfo.TargetType.Name}.{modPatchInfo.MethodName}");

                    var missingMessage =
                        $"Target method not found: {modPatchInfo.TargetType.Name}.{modPatchInfo.MethodName}";
                    RecordStaticFailureDetail(modPatchInfo, null, "ResolveTarget", missingMessage, null);
                    return ModPatchResult.CreateFailure(modPatchInfo, missingMessage);
                }

                HarmonyPatchDiagnostics.WarnIfClosedGenericTarget(originalMethod, modPatchInfo.Id, _harmony.Id);
                methods = GetStaticPatchMethods(modPatchInfo.PatchType);

                if (!methods.HasPatchMethods)
                {
                    _patchStates[key] = PatchApplyState.Failed;
                    var noMethodMessage = $"No valid patch methods found in {modPatchInfo.PatchType.Name}";
                    RecordStaticFailureDetail(modPatchInfo, originalMethod, "ValidatePatchMethods", noMethodMessage,
                        null);
                    return ModPatchResult.CreateFailure(modPatchInfo, noMethodMessage);
                }

                if (_uncertainTargets.Contains(originalMethod))
                {
                    _patchStates[key] = PatchApplyState.Failed;
                    var uncertainMessage =
                        $"Skipped applying '{modPatchInfo.Id}' because target '{HarmonyPatchDiagnostics.FormatMethodSignature(originalMethod)}' is already in Uncertain state.";
                    RecordStaticFailureDetail(modPatchInfo, originalMethod, "PreCheckUncertainTarget",
                        uncertainMessage, null);
                    return ModPatchResult.CreateFailure(modPatchInfo, uncertainMessage);
                }

                if (UseFrameworkPreCheckPolicy)
                {
                    var preCheck =
                        HarmonyPatchDiagnostics.CheckExternalOpenGenericConflict(originalMethod, _harmony.Id);
                    if (preCheck.IsBlocked)
                    {
                        _patchStates[key] = PatchApplyState.Failed;
                        var reason = preCheck.Reason ?? "Blocked by conservative framework pre-check.";
                        var report = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                            originalMethod,
                            patcherName,
                            _harmony.Id,
                            modPatchInfo.Id,
                            "FrameworkPreCheck",
                            null,
                            reason,
                            ExtractMethodInfos(methods));
                        RecordStaticFailureDetail(modPatchInfo, originalMethod, "FrameworkPreCheck", reason, report);
                        return ModPatchResult.CreateFailure(modPatchInfo,
                            $"{reason}{Environment.NewLine}{report.FormattedLog}");
                    }
                }

                enteredHarmony = true;
                _harmony.Patch(
                    originalMethod,
                    methods.Prefix,
                    methods.Postfix,
                    methods.Transpiler,
                    methods.Finalizer
                );

                _patchStates[key] = PatchApplyState.Applied;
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
                }
                else
                {
                    _patchStates[key] = PatchApplyState.Failed;
                }

                var stage = enteredHarmony ? "HarmonyPatch" : "PrepareOrResolve";
                var report = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                    originalMethod,
                    patcherName,
                    _harmony.Id,
                    modPatchInfo.Id,
                    stage,
                    ex,
                    ex.Message,
                    methods == null ? null : ExtractMethodInfos(methods));
                RecordStaticFailureDetail(modPatchInfo, originalMethod, stage, ex.GetBaseException().Message, report);
                return ModPatchResult.CreateFailure(modPatchInfo, ex.Message, ex);
            }
        }

        private DynamicApplyOutcome ApplyDynamicPatch(
            DynamicPatchInfo dynamicPatchInfo)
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
                    _patchStates[key] = PatchApplyState.Failed;
                    var noMethods = $"No valid patch methods found for dynamic patch '{dynamicPatchInfo.Id}'";
                    RecordDynamicFailureDetail(dynamicPatchInfo, "ValidatePatchMethods", noMethods, null);
                    return new(false, noMethods, null, null);
                }

                if (_uncertainTargets.Contains(dynamicPatchInfo.OriginalMethod))
                {
                    ReleaseDynamicPatchLifetime(dynamicPatchInfo.Id);
                    _patchStates[key] = PatchApplyState.Failed;
                    var uncertainMessage =
                        $"Skipped applying dynamic patch '{dynamicPatchInfo.Id}' because target '{HarmonyPatchDiagnostics.FormatMethodSignature(dynamicPatchInfo.OriginalMethod)}' is already in Uncertain state.";
                    RecordDynamicFailureDetail(dynamicPatchInfo, "PreCheckUncertainTarget", uncertainMessage, null);
                    return new(false, uncertainMessage, null, null);
                }

                if (UseFrameworkPreCheckPolicy)
                {
                    var preCheck = HarmonyPatchDiagnostics.CheckExternalOpenGenericConflict(
                        dynamicPatchInfo.OriginalMethod,
                        _harmony.Id);
                    if (preCheck.IsBlocked)
                    {
                        ReleaseDynamicPatchLifetime(dynamicPatchInfo.Id);
                        _patchStates[key] = PatchApplyState.Failed;
                        var reason = preCheck.Reason ?? "Blocked by conservative framework pre-check.";
                        var report = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                            dynamicPatchInfo.OriginalMethod,
                            patcherName,
                            _harmony.Id,
                            dynamicPatchInfo.Id,
                            "FrameworkPreCheck",
                            null,
                            reason,
                            ExtractMethodInfos(dynamicPatchInfo));
                        RecordDynamicFailureDetail(dynamicPatchInfo, "FrameworkPreCheck", reason, report);
                        return new(false, reason, null, report);
                    }
                }

                enteredHarmony = true;
                _harmony.Patch(
                    dynamicPatchInfo.OriginalMethod,
                    dynamicPatchInfo.Prefix,
                    dynamicPatchInfo.Postfix,
                    dynamicPatchInfo.Transpiler,
                    dynamicPatchInfo.Finalizer);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                if (enteredHarmony)
                {
                    _uncertainTargets.Add(dynamicPatchInfo.OriginalMethod);
                    _patchStates[key] = PatchApplyState.Uncertain;
                    RetainDynamicPatchLifetime(dynamicPatchInfo.Id);
                }
                else
                {
                    ReleaseDynamicPatchLifetime(dynamicPatchInfo.Id);
                    _patchStates[key] = PatchApplyState.Failed;
                }

                var stage = enteredHarmony ? "HarmonyPatch" : "Prepare";
                var report = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                    dynamicPatchInfo.OriginalMethod,
                    patcherName,
                    _harmony.Id,
                    dynamicPatchInfo.Id,
                    stage,
                    ex,
                    ex.Message,
                    ExtractMethodInfos(dynamicPatchInfo));
                RecordDynamicFailureDetail(dynamicPatchInfo, stage, ex.GetBaseException().Message, report);
                return new(false, ex.Message, ex, report);
            }

            _patchStates[key] = PatchApplyState.Applied;
            logger.Debug(
                $"{_logPrefix}[{(dynamicPatchInfo.IsCritical ? "Critical" : "Optional")}] {dynamicPatchInfo.Id} - Success ✓");
            return new(true, string.Empty, null, null);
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

        private HashSet<MethodInfo> CollectExpectedOwnedMethods(RollbackTargetBucket bucket)
        {
            var expected = new HashSet<MethodInfo>();
            foreach (var staticPatch in bucket.StaticPatches)
            {
                var methods = GetStaticPatchMethods(staticPatch.PatchType);
                foreach (var mi in ExtractMethodInfos(methods))
                    expected.Add(mi);
            }

            foreach (var dynamicPatch in bucket.DynamicPatches)
            foreach (var mi in ExtractMethodInfos(dynamicPatch))
                expected.Add(mi);

            return expected;
        }

        private void RecordStaticFailureDetail(
            ModPatchInfo patch,
            MethodBase? original,
            string stage,
            string errorSummary,
            PatchFailureDiagnosticReport? report)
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

            if (!UseFrameworkPreCheckPolicy)
                return;

            RecordFrameworkPatchDiagnostic(
                patch.Id,
                patch.IsCritical,
                targetSig,
                stage,
                errorSummary,
                report);
        }

        private void RecordDynamicFailureDetail(
            DynamicPatchInfo patch,
            string stage,
            string errorSummary,
            PatchFailureDiagnosticReport? report)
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

            if (!UseFrameworkPreCheckPolicy)
                return;

            RecordFrameworkPatchDiagnostic(
                patch.Id,
                patch.IsCritical,
                targetSig,
                stage,
                errorSummary,
                report);
        }

        private static void RecordFrameworkPatchDiagnostic(
            string patchId,
            bool isCritical,
            string targetSignature,
            string stage,
            string errorSummary,
            PatchFailureDiagnosticReport? report)
        {
            var isExternalConflict = report?.IsSoleExternalConflict == true;
            var category = isExternalConflict
                ? RitsuDiagnosticCategory.PatchConflict
                : isCritical
                    ? RitsuDiagnosticCategory.FrameworkLoadFailure
                    : RitsuDiagnosticCategory.FrameworkDegradedFeature;
            var severity = isCritical || isExternalConflict
                ? RitsuDiagnosticSeverity.Error
                : RitsuDiagnosticSeverity.Warning;
            var confidence = report?.Confidence ?? RitsuDiagnosticConfidence.Medium;

            string? toastTitle = null;
            string? toastBody = null;
            string? toastDedupKey = null;
            if (!isCritical && isExternalConflict && confidence == RitsuDiagnosticConfidence.High && report != null)
            {
                var modLabel = report.SuspectedModName ?? report.SuspectedModId ?? report.AssemblyName ??
                    report.HarmonyOwner ?? "an external mod";
                toastDedupKey =
                    $"patch_conflict|{report.SuspectedModId ?? report.HarmonyOwner ?? patchId}|{targetSignature}";
                toastTitle = "Mod Patch Conflict Detected";
                toastBody = $"Skipped optional RitsuLib patch '{patchId}' due to a conflicting patch from {modLabel}.";
            }

            RitsuDiagnosticStore.RecordIssue(new(
                severity,
                category,
                confidence,
                isCritical,
                $"framework_patch_failure|{patchId}|{targetSignature}",
                $"ModPatcher.{stage}",
                isCritical
                    ? $"Critical framework patch '{patchId}' failed"
                    : $"Optional framework patch '{patchId}' failed",
                report?.Summary ?? $"{patchId} failed at {stage} on {targetSignature}: {errorSummary}",
                report?.SuspectedModId,
                report?.SuspectedModName,
                report?.AssemblyName,
                report?.HarmonyOwner,
                targetSignature,
                report?.FormattedLog,
                toastDedupKey,
                toastTitle,
                toastBody));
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

                if (result.Success)
                {
                    successCount++;
                    if (result.Ignored)
                        ignoredCount++;

                    if (result.Ignored)
                        logger.Info(
                            $"{_logPrefix}[{importance}] {result.ModPatchInfo.Id} - Ignored: {result.ErrorMessage}");
                    else
                        logger.Debug($"{_logPrefix}[{importance}] {result.ModPatchInfo.Id} - Success ✓");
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
                    if (result.Exception != null)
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

                        var diagnostic = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                            original,
                            patcherName,
                            _harmony.Id,
                            result.ModPatchInfo.Id,
                            "Summary",
                            result.Exception,
                            result.ErrorMessage,
                            _staticPatchMethods.TryGetValue(result.ModPatchInfo.PatchType, out var staticMethods)
                                ? ExtractMethodInfos(staticMethods)
                                : null);
                        failureLog.AppendLine(diagnostic.FormattedLog);
                        failureLog.Append($"{_logPrefix}  Exception: {result.Exception}");
                    }

                    logger.ErrorNoTrace(failureLog.ToString());
                }
            }

            logger.Info(
                $"{_logPrefix}Patch application complete: {successCount - ignoredCount} applied, {ignoredCount} ignored, {failureCount} failed, {results.Length} total");

            if (failureCount > 0) logger.ErrorNoTrace($"{_logPrefix}{failureCount} patch(es) failed");

            if (criticalFailureCount == 0) return true;
            logger.ErrorNoTrace($"{_logPrefix}{criticalFailureCount} critical patch(es) failed, mod loading blocked");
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

        private ModPatchResult[] ApplyStaticPatchGroups(IReadOnlyList<ModPatchInfo> patches)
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
                        results[i] = ApplyPatch(patch);
                        continue;
                    }

                    if (!groups.TryGetValue(original, out var indices))
                        groups.Add(original, indices = []);
                    indices.Add(i);
                }
                catch (Exception exception) when (RitsuLibExceptionPolicy.IsRecoverable(exception))
                {
                    _patchStates[key] = PatchApplyState.Failed;
                    RecordStaticFailureDetail(patch, null, "PrepareOrResolve",
                        exception.GetBaseException().Message, null);
                    results[i] = ModPatchResult.CreateFailure(patch, exception.Message, exception);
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
                        _patchStates[new(PatchRegistrationKind.Static, patch.Id)] = PatchApplyState.Failed;
                        RecordStaticFailureDetail(patch, original, "PreCheckUncertainTarget", uncertainMessage, null);
                        results[i] = ModPatchResult.CreateFailure(patch, uncertainMessage);
                    }

                    continue;
                }

                if (UseFrameworkPreCheckPolicy)
                {
                    var preCheck = HarmonyPatchDiagnostics.CheckExternalOpenGenericConflict(original, _harmony.Id);
                    if (preCheck.IsBlocked)
                    {
                        var reason = preCheck.Reason ?? "Blocked by conservative framework pre-check.";
                        foreach (var i in indices)
                        {
                            var patch = patches[i];
                            _patchStates[new(PatchRegistrationKind.Static, patch.Id)] = PatchApplyState.Failed;
                            var methods = GetStaticPatchMethods(patch.PatchType);
                            var report = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                                original,
                                patcherName,
                                _harmony.Id,
                                patch.Id,
                                "FrameworkPreCheck",
                                null,
                                reason,
                                ExtractMethodInfos(methods));
                            RecordStaticFailureDetail(patch, original, "FrameworkPreCheck", reason, report);
                            results[i] = ModPatchResult.CreateFailure(patch,
                                $"{reason}{Environment.NewLine}{report.FormattedLog}");
                        }

                        continue;
                    }
                }

                var applied = false;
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
                            applied = HarmonyPatchBatch.Apply(_harmony, original, methods, out enteredMutation);
                            if (applied)
                                avoidedRebuilds += indices.Count - 1;
                        }
                    }
                    catch (Exception exception) when (RitsuLibExceptionPolicy.IsRecoverable(exception))
                    {
                        if (enteredMutation)
                        {
                            batchUncertain = true;
                            batchUncertainException = exception;
                            _uncertainTargets.Add(original);
                            logger.ErrorNoTrace(
                                $"{_logPrefix}Batch for {HarmonyPatchDiagnostics.FormatMethodSignature(original)} failed after entering Harmony mutation; marking target Uncertain without item-by-item retry: {exception.Message}");
                        }
                        else
                        {
                            logger.Warn(
                                $"{_logPrefix}Batch for {FormatMethod(original)} unavailable before Harmony mutation; isolating patches: {exception.Message}");
                        }
                    }
                }

                if (batchUncertain && batchUncertainException != null)
                {
                    foreach (var i in indices)
                    {
                        var patch = patches[i];
                        _patchStates[new(PatchRegistrationKind.Static, patch.Id)] = PatchApplyState.Uncertain;
                        var methods = GetStaticPatchMethods(patch.PatchType);
                        var report = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                            original,
                            patcherName,
                            _harmony.Id,
                            patch.Id,
                            "HarmonyBatchUpdateWrapper",
                            batchUncertainException,
                            batchUncertainException.Message,
                            ExtractMethodInfos(methods));
                        RecordStaticFailureDetail(patch, original, "HarmonyBatchUpdateWrapper",
                            batchUncertainException.GetBaseException().Message, report);
                        results[i] = ModPatchResult.CreateFailure(patch, batchUncertainException.Message,
                            batchUncertainException);
                    }

                    continue;
                }

                foreach (var i in indices)
                {
                    var patch = patches[i];
                    if (!applied)
                    {
                        results[i] = ApplyPatch(patch);
                        continue;
                    }

                    _patchStates[new(PatchRegistrationKind.Static, patch.Id)] = PatchApplyState.Applied;
                    results[i] = ModPatchResult.CreateSuccess(patch);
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
                    _patchStates[key] = PatchApplyState.Failed;
                    RecordDynamicFailureDetail(patch, "Prepare", exception.GetBaseException().Message, null);
                    results.Add(patch, new(false, exception.Message, exception, null));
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
                        _patchStates[new(PatchRegistrationKind.Dynamic, patch.Id)] = PatchApplyState.Failed;
                        RecordDynamicFailureDetail(patch, "PreCheckUncertainTarget", uncertainMessage, null);
                        results.Add(patch, new(false, uncertainMessage, null, null));
                    }

                    continue;
                }

                if (UseFrameworkPreCheckPolicy)
                {
                    var preCheck = HarmonyPatchDiagnostics.CheckExternalOpenGenericConflict(original, _harmony.Id);
                    if (preCheck.IsBlocked)
                    {
                        var reason = preCheck.Reason ?? "Blocked by conservative framework pre-check.";
                        foreach (var patch in entries)
                        {
                            ReleaseDynamicPatchLifetime(patch.Id);
                            _patchStates[new(PatchRegistrationKind.Dynamic, patch.Id)] = PatchApplyState.Failed;
                            var report = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                                original,
                                patcherName,
                                _harmony.Id,
                                patch.Id,
                                "FrameworkPreCheck",
                                null,
                                reason,
                                ExtractMethodInfos(patch));
                            RecordDynamicFailureDetail(patch, "FrameworkPreCheck", reason, report);
                            results.Add(patch, new(false, reason, null, report));
                        }

                        continue;
                    }
                }

                var applied = false;
                var batchUncertain = false;
                Exception? batchUncertainException = null;
                if (entries.Length > 1)
                {
                    var enteredMutation = false;
                    try
                    {
                        if (original.IsDeclaredMember())
                            applied = HarmonyPatchBatch.Apply(
                                _harmony,
                                original,
                                [
                                    .. entries.Select(static patch => new HarmonyPatchBatch.Methods(patch.Prefix,
                                        patch.Postfix,
                                        patch.Transpiler, patch.Finalizer)),
                                ],
                                out enteredMutation);
                    }
                    catch (Exception exception) when (RitsuLibExceptionPolicy.IsRecoverable(exception))
                    {
                        if (enteredMutation)
                        {
                            batchUncertain = true;
                            batchUncertainException = exception;
                            _uncertainTargets.Add(original);
                            logger.ErrorNoTrace(
                                $"{_logPrefix}Dynamic batch for {HarmonyPatchDiagnostics.FormatMethodSignature(original)} failed after entering Harmony mutation; marking target Uncertain without item-by-item retry: {exception.Message}");
                        }
                        else
                        {
                            logger.Warn(
                                $"{_logPrefix}Dynamic batch for {FormatMethod(original)} unavailable before Harmony mutation; isolating patches: {exception.Message}");
                        }
                    }
                }

                if (batchUncertain && batchUncertainException != null)
                {
                    foreach (var patch in entries)
                    {
                        _patchStates[new(PatchRegistrationKind.Dynamic, patch.Id)] = PatchApplyState.Uncertain;
                        RetainDynamicPatchLifetime(patch.Id);
                        var report = HarmonyPatchDiagnostics.BuildPatchFailureReport(
                            original,
                            patcherName,
                            _harmony.Id,
                            patch.Id,
                            "HarmonyBatchUpdateWrapper",
                            batchUncertainException,
                            batchUncertainException.Message,
                            ExtractMethodInfos(patch));
                        RecordDynamicFailureDetail(patch, "HarmonyBatchUpdateWrapper",
                            batchUncertainException.GetBaseException().Message, report);
                        results.Add(patch,
                            new(false, batchUncertainException.Message, batchUncertainException, report));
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

                    _patchStates[new(PatchRegistrationKind.Dynamic, patch.Id)] = PatchApplyState.Applied;
                    results.Add(patch, new(true, string.Empty, null, null));
                }
            }

            return results;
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
        }

        private static bool MatchesPatch(
            Patch patch,
            string owner,
            Type? patchDeclaringType,
            string? patchMethodName)
        {
            if (patch.owner != owner)
                return false;

            if (patchDeclaringType != null && patch.PatchMethod.DeclaringType != patchDeclaringType)
                return false;

            return string.IsNullOrEmpty(patchMethodName) || patch.PatchMethod.Name == patchMethodName;
        }

        private static string FormatMethod(MethodBase method)
        {
            return $"{method.DeclaringType?.FullName}.{method.Name}";
        }

        /// <summary>
        ///     <para xml:lang="en">Warns when a patch type does not implement <see cref="IPatchMethod" />.</para>
        ///     <para xml:lang="zh-CN">补丁类型未实现 <see cref="IPatchMethod" /> 时记录警告。</para>
        /// </summary>
        /// <param name="modPatchInfo">
        ///     <para xml:lang="en">Static patch definition whose patch type is validated.</para>
        ///     <para xml:lang="zh-CN">要验证其补丁类型的静态补丁定义。</para>
        /// </param>
        private void ValidatePatchType(ModPatchInfo modPatchInfo)
        {
            var patchType = modPatchInfo.PatchType;
            var implementsIPatchMethod = patchType.GetInterfaces()
                .Any(i => i.Name == nameof(IPatchMethod) ||
                          (i.IsGenericType && i.GetGenericTypeDefinition().GetInterfaces()
                              .Any(gi => gi.Name == nameof(IPatchMethod))));

            if (!implementsIPatchMethod)
                logger.Warn(
                    $"{_logPrefix}Patch type '{patchType.Name}' does not implement IPatchMethod interface. " +
                    "Consider implementing IPatchMethod interfaces for better type safety and IDE support.");
        }
    }
}

namespace STS2RitsuLib.Networking.Sidecar
{
    /// <summary>
    ///     <para xml:lang="en">Required capability validation policy.</para>
    ///     <para xml:lang="zh-CN">所需能力验证策略。</para>
    /// </summary>
    public enum RitsuLibSidecarRequiredCapabilityPolicy
    {
        /// <summary>
        ///     <para xml:lang="en">Emit warnings but allow starting the run to continue.</para>
        ///     <para xml:lang="zh-CN">发出警告，但允许继续开始一局游戏。</para>
        /// </summary>
        Warn = 0,

        /// <summary>
        ///     <para xml:lang="en">Block starting the run when validation fails.</para>
        ///     <para xml:lang="zh-CN">验证失败时阻止开始一局游戏。</para>
        /// </summary>
        Fail = 1,
    }

    /// <summary>
    ///     <para xml:lang="en">Event payload produced after required capability validation.</para>
    ///     <para xml:lang="zh-CN">所需能力验证后生成的事件载荷。</para>
    /// </summary>
    /// <param name="Passed">
    ///     <para xml:lang="en">
    ///         Whether validation passed under <paramref name="Policy" /> (always <see langword="true" /> when
    ///         <see cref="RitsuLibSidecarRequiredCapabilityPolicy.Warn" /> is active).
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在 <paramref name="Policy" /> 策略下验证是否通过（启用
    ///         <see cref="RitsuLibSidecarRequiredCapabilityPolicy.Warn" /> 时始终为 <see langword="true" />）。
    ///     </para>
    /// </param>
    /// <param name="Policy">
    ///     <para xml:lang="en">Validation policy that was active when the check ran.</para>
    ///     <para xml:lang="zh-CN">执行检查时生效的验证策略。</para>
    /// </param>
    /// <param name="MissingByPeer">
    ///     <para xml:lang="en">Per-peer list of missing required capabilities, empty when all peers satisfied every check.</para>
    ///     <para xml:lang="zh-CN">按对等端分组的缺失能力列表；所有对等端均满足检查时为空。</para>
    /// </param>
    public readonly record struct SidecarRequiredCapabilityCheckCompletedEvent(
        bool Passed,
        RitsuLibSidecarRequiredCapabilityPolicy Policy,
        IReadOnlyList<SidecarRequiredCapabilityMiss> MissingByPeer);

    /// <summary>
    ///     <para xml:lang="en">Missing required capabilities for one peer.</para>
    ///     <para xml:lang="zh-CN">某个对等端缺失的所需能力。</para>
    /// </summary>
    /// <param name="PeerNetId">
    ///     <para xml:lang="en">Network ID of the peer missing one or more required capabilities.</para>
    ///     <para xml:lang="zh-CN">缺失一项或多项所需能力的对等端网络 ID。</para>
    /// </param>
    /// <param name="MissingCapabilities">
    ///     <para xml:lang="en">Capability keys that evaluated to <see langword="false" /> for this peer.</para>
    ///     <para xml:lang="zh-CN">对该对等端判定为 <see langword="false" /> 的能力键列表。</para>
    /// </param>
    public readonly record struct SidecarRequiredCapabilityMiss(
        ulong PeerNetId,
        IReadOnlyList<string> MissingCapabilities);

    /// <summary>
    ///     <para xml:lang="en">Registry and validator for required sidecar capabilities.</para>
    ///     <para xml:lang="zh-CN">所需 Sidecar 能力的注册表与验证器。</para>
    /// </summary>
    public static class RitsuLibSidecarRequiredCapabilities
    {
        private static readonly Lock Gate = new();
        private static readonly Dictionary<string, Func<ulong, bool>> CapabilityChecks = [];

        /// <summary>
        ///     <para xml:lang="en">
        ///         Validation policy used before starting a run. Defaults to
        ///         <see cref="RitsuLibSidecarRequiredCapabilityPolicy.Warn" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         开始一局游戏前检查所使用的验证策略，默认为 <see cref="RitsuLibSidecarRequiredCapabilityPolicy.Warn" />。
        ///     </para>
        /// </summary>
        public static RitsuLibSidecarRequiredCapabilityPolicy Policy { get; set; } =
            RitsuLibSidecarRequiredCapabilityPolicy.Warn;

        /// <summary>
        ///     <para xml:lang="en">Raised after each validation run.</para>
        ///     <para xml:lang="zh-CN">每次验证运行后引发。</para>
        /// </summary>
        public static event Action<SidecarRequiredCapabilityCheckCompletedEvent>? CheckCompleted;

        /// <summary>
        ///     <para xml:lang="en">Registers or replaces an evaluator for one required capability.</para>
        ///     <para xml:lang="zh-CN">注册或替换一项所需能力的判定器。</para>
        /// </summary>
        /// <param name="capabilityKey">
        ///     <para xml:lang="en">Non-empty capability key reported when a peer fails the check.</para>
        ///     <para xml:lang="zh-CN">对等端未通过检查时报告的非空能力键。</para>
        /// </param>
        /// <param name="evaluator">
        ///     <para xml:lang="en">Predicate accepting a peer network ID and returning <see langword="true" /> when supported.</para>
        ///     <para xml:lang="zh-CN">接收对等端网络 ID、支持该能力时返回 <see langword="true" /> 的判定委托。</para>
        /// </param>
        public static void RegisterRequiredCapability(string capabilityKey, Func<ulong, bool> evaluator)
        {
            ArgumentException.ThrowIfNullOrEmpty(capabilityKey);
            ArgumentNullException.ThrowIfNull(evaluator);
            lock (Gate)
            {
                CapabilityChecks[capabilityKey] = evaluator;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Validates required capabilities for the specified peer set.</para>
        ///     <para xml:lang="zh-CN">验证指定对等端集合的所需能力。</para>
        /// </summary>
        /// <param name="peerNetIds">
        ///     <para xml:lang="en">Distinct peer network IDs to evaluate against all registered required capabilities.</para>
        ///     <para xml:lang="zh-CN">要针对全部已注册所需能力进行检查的对等端网络 ID 集合（自动去重）。</para>
        /// </param>
        /// <param name="misses">
        ///     <para xml:lang="en">Receives per-peer records for any peers missing one or more required capabilities.</para>
        ///     <para xml:lang="zh-CN">接收所有缺失至少一项所需能力的对等端记录数组。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if no capabilities are missing or <see cref="Policy" /> is
        ///         <see cref="RitsuLibSidecarRequiredCapabilityPolicy.Warn" />; otherwise <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         无缺失能力或 <see cref="Policy" /> 为 <see cref="RitsuLibSidecarRequiredCapabilityPolicy.Warn" /> 时返回
        ///         <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool ValidatePeers(IEnumerable<ulong> peerNetIds, out SidecarRequiredCapabilityMiss[] misses)
        {
            KeyValuePair<string, Func<ulong, bool>>[] checks;
            lock (Gate)
            {
                checks = [.. CapabilityChecks];
            }

            var missList = new List<SidecarRequiredCapabilityMiss>();
            foreach (var peerId in peerNetIds.Distinct())
            {
                var missing = new List<string>();
                for (var i = 0; i < checks.Length; i++)
                    if (!checks[i].Value(peerId))
                        missing.Add(checks[i].Key);

                if (missing.Count > 0)
                    missList.Add(new(peerId, missing));
            }

            misses = [.. missList];
            var passed = misses.Length == 0 || Policy == RitsuLibSidecarRequiredCapabilityPolicy.Warn;
            CheckCompleted?.Invoke(new(passed, Policy, misses));
            return passed;
        }
    }
}

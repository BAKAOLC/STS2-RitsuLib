using System.Reflection;
using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Modding;
using STS2RitsuLib.Compat;
using STS2RitsuLib.Diagnostics;
using STS2RitsuLib.Lifecycle.Patches;

namespace STS2RitsuLib.Networking.Checksums
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Unified registration entry point for gameplay-affecting mods to fold deterministic custom state into
    ///         vanilla multiplayer combat checksums, with strict peer negotiation, divergence diagnostics, and
    ///         optional replay verification.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         供影响玩法的模组将确定性自定义状态折叠进原版联机战斗校验和的统一注册入口，提供严格的对等端协商、分歧诊断与可选回放校验。
    ///     </para>
    /// </summary>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         When no third-party gameplay mod registers a contribution, RitsuLib adds zero extra bytes to handshake
    ///         requests or combat replays and leaves vanilla checksum calculation untouched. Only loaded mods with
    ///         <c>"affects_gameplay": true</c> may own active contributions, and callers must register from their own
    ///         mod assembly during mod initialization or <see cref="ModsLoadedEvent" /> before multiplayer or run
    ///         startup freezes the manifest.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         当没有第三方影响玩法的模组注册贡献项时，RitsuLib 不会向握手请求或战斗回放追加额外字节，原版校验和计算保持不变。
    ///         仅声明 <c>"affects_gameplay": true</c> 且已成功加载的模组可拥有生效的贡献项，且调用方必须在模组初始化或
    ///         <see cref="ModsLoadedEvent" /> 期间从自身模组程序集完成注册，直至联机握手或开局冻结清单。
    ///     </para>
    /// </remarks>
    public static class RitsuLibNetChecksums
    {
        private const string RitsuLibManifestId = "STS2-RitsuLib";

        internal static readonly NetChecksumRegistry DefaultRegistry = new(
            ValidateLoadedGameplayModOwnership,
            CanFreezeRuntimeRegistry);

        /// <summary>
        ///     <para xml:lang="en">Gets the current RitsuLib custom net-checksum protocol version.</para>
        ///     <para xml:lang="zh-CN">获取当前 RitsuLib 自定义网络校验和协议版本号。</para>
        /// </summary>
        public static int ProtocolVersion => 1;

        /// <summary>
        ///     <para xml:lang="en">Gets the maximum number of active checksum contributions permitted per session.</para>
        ///     <para xml:lang="zh-CN">获取每次会话允许生效的最大校验和贡献项数量。</para>
        /// </summary>
        public static int MaxContributions => 128;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the maximum UTF-8 byte length allowed for mod IDs, contribution IDs, and field keys.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取模组 ID、贡献项 ID 与字段键允许的最大 UTF-8 字节长度。</para>
        /// </summary>
        public static int MaxIdentifierBytes => 128;

        /// <summary>
        ///     <para xml:lang="en">Gets the maximum number of fields a single contribution may write per checksum.</para>
        ///     <para xml:lang="zh-CN">获取单个贡献项每次校验最多可写入的字段数量。</para>
        /// </summary>
        public static int MaxFieldsPerContribution => 128;

        /// <summary>
        ///     <para xml:lang="en">Gets the maximum UTF-8 byte length allowed for a single string field value.</para>
        ///     <para xml:lang="zh-CN">获取单个字符串字段值允许的最大 UTF-8 字节长度。</para>
        /// </summary>
        public static int MaxStringBytes => 1024;

        /// <summary>
        ///     <para xml:lang="en">Gets the maximum byte length allowed for a single byte-span field value.</para>
        ///     <para xml:lang="zh-CN">获取单个字节切片字段值允许的最大字节长度。</para>
        /// </summary>
        public static int MaxByteValueLength => 1024;

        /// <summary>
        ///     <para xml:lang="en">Gets the maximum canonical encoded byte budget per contribution per checksum.</para>
        ///     <para xml:lang="zh-CN">获取每次校验中单个贡献项的规范编码最大字节预算。</para>
        /// </summary>
        public static int MaxBytesPerContribution => 8192;

        /// <summary>
        ///     <para xml:lang="en">Gets the cumulative canonical encoded byte budget across all contributions per checksum.</para>
        ///     <para xml:lang="zh-CN">获取每次校验中所有贡献项累计的规范编码最大字节预算。</para>
        /// </summary>
        public static int MaxTotalBytesPerChecksum => 65536;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets whether at least one contribution is currently registered (or active after freeze). Querying this
        ///         property does not freeze the registry.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取当前是否至少已注册一个贡献项（冻结后表示至少有一个生效贡献项）。读取此属性不会触发冻结。
        ///     </para>
        /// </summary>
        public static bool HasRegisteredContributions => DefaultRegistry.HasRegisteredContributions;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets whether the contribution manifest has been frozen for the current process. Querying this property
        ///         does not freeze the registry.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取当前进程的贡献项清单是否已冻结。读取此属性不会触发冻结。
        ///     </para>
        /// </summary>
        public static bool IsFrozen => DefaultRegistry.IsFrozen;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns a snapshot of the registered (or active frozen) contribution descriptors without triggering
        ///         registry freeze.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回已注册（或冻结后已生效）的贡献项描述符快照，不会触发注册表冻结。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A read-only snapshot of contribution descriptors.</para>
        ///     <para xml:lang="zh-CN">贡献项描述符的只读快照。</para>
        /// </returns>
        public static IReadOnlyList<NetChecksumContributionDescriptor> GetRegisteredContributions()
        {
            return DefaultRegistry.GetRegisteredContributions();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a deterministic custom checksum contribution owned by a gameplay-affecting mod.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册一个由影响玩法的模组拥有的确定性自定义校验和贡献项。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">
        ///         Exact manifest ID of the owning gameplay-affecting mod (<c>"affects_gameplay": true</c>). Must match
        ///         the loaded mod that owns the calling assembly.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         所属影响玩法模组（<c>"affects_gameplay": true</c>）的准确清单 ID，且必须与调用程序集所属的已加载模组一致。
        ///     </para>
        /// </param>
        /// <param name="contributionId">
        ///     <para xml:lang="en">
        ///         Case-sensitive contribution identifier unique within <paramref name="modId" /> (up to 128 UTF-8 bytes,
        ///         no whitespace or control characters).
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在 <paramref name="modId" /> 下唯一且区分大小写的贡献项 ID（最多 128 字节 UTF-8，不可包含空白或控制字符）。
        ///     </para>
        /// </param>
        /// <param name="schemaVersion">
        ///     <para xml:lang="en">
        ///         Schema version negotiated strictly between peers. Bump whenever field definitions or semantics change.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在联机对等端之间严格协商的结构版本号。每当字段定义或语义变更时均应递增。
        ///     </para>
        /// </param>
        /// <param name="capture">
        ///     <para xml:lang="en">
        ///         Synchronous, side-effect-free callback that writes deterministic state into
        ///         <see cref="NetChecksumWriter" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         同步且无副作用的回调，用于将确定性状态写入 <see cref="NetChecksumWriter" />。
        ///     </para>
        /// </param>
        /// <param name="isReplaySafe">
        ///     <para xml:lang="en">
        ///         Set to <see langword="true" /> only if this contribution reproduces identically when replaying an
        ///         anonymized <c>.mcr</c> combat replay file (e.g. uses player slot indices instead of raw player
        ///         network IDs and avoids wall-clock or process-local state; RitsuLib propagates anonymized
        ///         <c>RunSavedData</c> into combat replays). Defaults to <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         仅当该贡献项在回放匿名化 <c>.mcr</c> 战斗回放文件时可完全一致复现（例如使用玩家槽位索引而非原始玩家网络 ID，且不依赖系统时间或进程本地状态；
        ///         RitsuLib 会将匿名化后的 <c>RunSavedData</c> 传播进战斗回放）时设为 <see langword="true" />。默认为 <see langword="false" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The registered contribution descriptor.</para>
        ///     <para xml:lang="zh-CN">已注册的贡献项描述符。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="modId" /> or <paramref name="contributionId" /> is empty, malformed, or
        ///         targets RitsuLib itself.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="modId" /> 或 <paramref name="contributionId" /> 为空、格式非法或指向 RitsuLib 自身时抛出。
        ///     </para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="capture" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="capture" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="modId" /> or <paramref name="contributionId" /> exceeds 128 UTF-8 bytes.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="modId" /> 或 <paramref name="contributionId" /> 超过 128 字节 UTF-8 时抛出。
        ///     </para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         Thrown when the registry is already frozen or the same caller already registered the same key.
        ///     </para>
        ///     <para xml:lang="zh-CN">当注册表已冻结或同一调用方重复注册相同键时抛出。</para>
        /// </exception>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static NetChecksumContributionDescriptor Register(
            string modId,
            string contributionId,
            ushort schemaVersion,
            Action<NetChecksumContext, NetChecksumWriter> capture,
            bool isReplaySafe = false)
        {
            var callingAssembly = Assembly.GetCallingAssembly();
            return DefaultRegistry.RegisterCandidate(
                modId,
                contributionId,
                schemaVersion,
                capture,
                isReplaySafe,
                callingAssembly);
        }

        internal static bool IsReservedRitsuLibId(string modId)
        {
            return string.Equals(modId, RitsuLibManifestId, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(modId, Const.ModId, StringComparison.OrdinalIgnoreCase);
        }

        private static bool CanFreezeRuntimeRegistry()
        {
            if (ModManager.State == ModManagerState.Initialized)
            {
                ModsLoadedLifecycleCoordinator.EnsurePublished();
                return ModsLoadedLifecycleCoordinator.IsDispatchCompleted;
            }

            return ModManager.State == ModManagerState.Skipped;
        }

        private static CandidateOwnershipResult ValidateLoadedGameplayModOwnership(
            string modId,
            Assembly? callingAssembly)
        {
            if (IsReservedRitsuLibId(modId))
                return CandidateOwnershipResult.Rejected(
                    modId,
                    $"Mod '{modId}' is reserved by RitsuLib and cannot own custom checksum contributions.");

            var loadedMods = Sts2ModManagerCompat.EnumerateLoadedModsWithAssembly().ToArray();
            var matchingById = new List<Mod>();
            var matchingByAssembly = new List<Mod>();
            foreach (var mod in loadedMods)
            {
                var manifestId = mod.manifest?.id;
                if (string.Equals(manifestId, modId, StringComparison.Ordinal))
                    matchingById.Add(mod);

                if (callingAssembly != null &&
                    Sts2ModManagerCompat.GetAssemblies(mod).Contains(callingAssembly))
                    matchingByAssembly.Add(mod);
            }

            if (matchingById.Count != 1)
                return CandidateOwnershipResult.Rejected(
                    modId,
                    matchingById.Count == 0
                        ? $"Checksum contribution owner '{modId}' is not a successfully loaded mod."
                        : $"Checksum contribution owner '{modId}' matched multiple loaded mods and is ambiguous.");

            var targetMod = matchingById[0];
            var affectsGameplay = targetMod.manifest?.affectsGameplay ?? true;
            if (!affectsGameplay)
                return CandidateOwnershipResult.Rejected(
                    modId,
                    $"Mod '{modId}' declares affects_gameplay=false and cannot register multiplayer checksum contributions.");

            if (callingAssembly == null)
                return CandidateOwnershipResult.Rejected(
                    modId,
                    $"Could not identify the calling assembly registering checksum contribution for '{modId}'.");

            if (matchingByAssembly.Count != 1)
                return CandidateOwnershipResult.Rejected(
                    modId,
                    matchingByAssembly.Count == 0
                        ? $"Calling assembly '{callingAssembly.GetName().Name}' does not belong to any loaded mod (claimed owner '{modId}')."
                        : $"Calling assembly '{callingAssembly.GetName().Name}' is associated with multiple loaded mods and cannot prove exclusive ownership of '{modId}'.");

            var ownerMod = matchingByAssembly[0];
            if (!ReferenceEquals(ownerMod, targetMod))
            {
                var actualModId = ownerMod.manifest?.id ?? callingAssembly.GetName().Name ?? "unknown";
                return CandidateOwnershipResult.Rejected(
                    actualModId,
                    $"Calling assembly '{callingAssembly.GetName().Name}' belongs to mod '{actualModId}', not claimed owner '{modId}'.");
            }

            return CandidateOwnershipResult.Accepted();
        }
    }

    internal readonly record struct CandidateOwnershipResult(
        bool IsValid,
        string? SuspectedModId,
        string? FailureReason)
    {
        internal static CandidateOwnershipResult Accepted()
        {
            return new(true, null, null);
        }

        internal static CandidateOwnershipResult Rejected(string? suspectedModId, string reason)
        {
            return new(false, suspectedModId, reason);
        }
    }

    internal sealed record RegisteredNetChecksumContribution(
        NetChecksumContributionDescriptor Descriptor,
        Action<NetChecksumContext, NetChecksumWriter> Capture);

    internal sealed class NetChecksumRegistrySnapshot
    {
        internal static readonly NetChecksumRegistrySnapshot Empty = new(
            NetChecksumManifest.Empty,
            [],
            null);

        internal NetChecksumRegistrySnapshot(
            NetChecksumManifest manifest,
            IReadOnlyList<RegisteredNetChecksumContribution> contributions,
            string? manifestEncodeError)
        {
            Manifest = manifest;
            Contributions = contributions;
            ManifestEncodeError = manifestEncodeError;
        }

        internal NetChecksumManifest Manifest { get; }

        internal IReadOnlyList<RegisteredNetChecksumContribution> Contributions { get; }

        internal string? ManifestEncodeError { get; }

        internal bool HasActiveContributions => Contributions.Count > 0;
    }

    internal sealed class NetChecksumRegistry(
        Func<string, Assembly?, CandidateOwnershipResult> ownershipValidator,
        Func<bool> canFreezeNow,
        Action<string?, string>? onCandidateRejected = null)
    {
        private readonly Lock _syncRoot = new();
        private readonly List<CandidateRegistration> _candidates = [];
        private NetChecksumRegistrySnapshot? _frozenSnapshot;

        internal bool IsFrozen => Volatile.Read(ref _frozenSnapshot) != null;

        internal bool HasRegisteredContributions
        {
            get
            {
                var frozen = Volatile.Read(ref _frozenSnapshot);
                if (frozen != null)
                    return frozen.HasActiveContributions;

                lock (_syncRoot)
                {
                    return _frozenSnapshot?.HasActiveContributions ?? _candidates.Count > 0;
                }
            }
        }

        internal IReadOnlyList<NetChecksumContributionDescriptor> GetRegisteredContributions()
        {
            var frozen = Volatile.Read(ref _frozenSnapshot);
            if (frozen != null)
                return frozen.Manifest.Contributions;

            lock (_syncRoot)
            {
                if (_frozenSnapshot != null)
                    return _frozenSnapshot.Manifest.Contributions;

                return [.. _candidates.Select(static candidate => candidate.Descriptor)];
            }
        }

        internal NetChecksumContributionDescriptor RegisterCandidate(
            string modId,
            string contributionId,
            ushort schemaVersion,
            Action<NetChecksumContext, NetChecksumWriter> capture,
            bool isReplaySafe,
            Assembly? callingAssembly)
        {
            NetChecksumManifestCodec.ValidateIdentifier(modId, nameof(modId));
            NetChecksumManifestCodec.ValidateIdentifier(contributionId, nameof(contributionId));
            ArgumentNullException.ThrowIfNull(capture);

            if (RitsuLibNetChecksums.IsReservedRitsuLibId(modId))
                throw new ArgumentException(
                    $"Mod ID '{modId}' is reserved by RitsuLib and cannot own custom checksum contributions.",
                    nameof(modId));

            var descriptor = new NetChecksumContributionDescriptor(modId, contributionId, schemaVersion, isReplaySafe);
            lock (_syncRoot)
            {
                if (_frozenSnapshot != null)
                    throw new InvalidOperationException(
                        $"Cannot register net checksum contribution '{modId}/{contributionId}' after the manifest has been frozen.");

                if (_candidates.Any(existing =>
                        ReferenceEquals(existing.CallingAssembly, callingAssembly) &&
                        string.Equals(existing.Descriptor.ModId, modId, StringComparison.Ordinal) &&
                        string.Equals(existing.Descriptor.ContributionId, contributionId, StringComparison.Ordinal)))
                    throw new InvalidOperationException(
                        $"Net checksum contribution '{modId}/{contributionId}' has already been registered by this assembly.");

                _candidates.Add(new(descriptor, capture, callingAssembly));
            }

            return descriptor;
        }

        internal NetChecksumRegistrySnapshot GetOrFreezeSnapshot()
        {
            var existing = Volatile.Read(ref _frozenSnapshot);
            if (existing != null)
                return existing;

            if (!canFreezeNow())
                return NetChecksumRegistrySnapshot.Empty;

            lock (_syncRoot)
            {
                if (_frozenSnapshot != null)
                    return _frozenSnapshot;

                if (!canFreezeNow())
                    return NetChecksumRegistrySnapshot.Empty;

                var built = BuildFrozenSnapshotLocked();
                Volatile.Write(ref _frozenSnapshot, built);
                return built;
            }
        }

        private NetChecksumRegistrySnapshot BuildFrozenSnapshotLocked()
        {
            if (_candidates.Count == 0)
                return NetChecksumRegistrySnapshot.Empty;

            var accepted = new List<RegisteredNetChecksumContribution>(_candidates.Count);
            var acceptedKeys = new HashSet<(string ModId, string ContributionId)>();
            foreach (var candidate in _candidates)
            {
                var ownership = ownershipValidator(candidate.Descriptor.ModId, candidate.CallingAssembly);
                if (!ownership.IsValid)
                {
                    ReportRejectedCandidate(
                        ownership.SuspectedModId ?? candidate.Descriptor.ModId,
                        ownership.FailureReason ??
                        $"Rejected invalid checksum contribution '{candidate.Descriptor.ModId}/{candidate.Descriptor.ContributionId}'.");
                    continue;
                }

                var key = (candidate.Descriptor.ModId, candidate.Descriptor.ContributionId);
                if (!acceptedKeys.Add(key))
                {
                    ReportRejectedCandidate(
                        candidate.Descriptor.ModId,
                        $"Duplicate net checksum contribution '{candidate.Descriptor.ModId}/{candidate.Descriptor.ContributionId}' ignored.");
                    continue;
                }

                if (accepted.Count >= RitsuLibNetChecksums.MaxContributions)
                {
                    ReportRejectedCandidate(
                        candidate.Descriptor.ModId,
                        $"Net checksum contribution '{candidate.Descriptor.ModId}/{candidate.Descriptor.ContributionId}' exceeded the maximum of {RitsuLibNetChecksums.MaxContributions} active contributions.");
                    continue;
                }

                accepted.Add(new(candidate.Descriptor, candidate.Capture));
            }

            if (accepted.Count == 0)
                return NetChecksumRegistrySnapshot.Empty;

            accepted.Sort(static (left, right) =>
                NetChecksumManifestCodec.CompareContributionKey(left.Descriptor, right.Descriptor));
            var descriptors = accepted.Select(static item => item.Descriptor).ToArray();
            var allReplaySafe = descriptors.All(static d => d.IsReplaySafe);
            var digest = NetChecksumManifestCodec.ComputeManifestDigest(
                RitsuLibNetChecksums.ProtocolVersion,
                descriptors);
            var preliminaryManifest = new NetChecksumManifest(
                RitsuLibNetChecksums.ProtocolVersion,
                digest,
                descriptors,
                allReplaySafe,
                null);

            if (!NetChecksumManifestCodec.TryEncode(preliminaryManifest, out var encodedBytes, out var encodeError) ||
                encodedBytes is not { Length: > 0 })
            {
                var reason = encodeError ?? "Failed to encode active net checksum manifest.";
                RitsuLibFramework.Logger.ErrorNoTrace($"[NetChecksums] {reason}");
                RitsuDiagnosticStore.RecordIssue(new(
                    RitsuDiagnosticSeverity.Error,
                    RitsuDiagnosticCategory.FrameworkDegradedFeature,
                    RitsuDiagnosticConfidence.High,
                    false,
                    "net_checksum_manifest_encode_failed",
                    "RitsuLibNetChecksums",
                    "Failed to encode active net checksum manifest",
                    reason));
                return new(preliminaryManifest, accepted, reason);
            }

            var finalManifest = new NetChecksumManifest(
                RitsuLibNetChecksums.ProtocolVersion,
                digest,
                descriptors,
                allReplaySafe,
                encodedBytes);
            return new(finalManifest, accepted, null);
        }

        private void ReportRejectedCandidate(string? suspectedModId, string reason)
        {
            if (onCandidateRejected != null)
            {
                onCandidateRejected(suspectedModId, reason);
                return;
            }

            RitsuLibFramework.Logger.ErrorNoTrace($"[NetChecksums] {reason}");
            RitsuDiagnosticStore.RecordIssue(new(
                RitsuDiagnosticSeverity.Error,
                RitsuDiagnosticCategory.ModLoadFailure,
                RitsuDiagnosticConfidence.High,
                false,
                $"net_checksum_registration_rejected|{suspectedModId ?? "unknown"}|{reason}",
                "RitsuLibNetChecksums",
                "Rejected invalid net checksum registration",
                reason,
                suspectedModId));
        }

        private sealed record CandidateRegistration(
            NetChecksumContributionDescriptor Descriptor,
            Action<NetChecksumContext, NetChecksumWriter> Capture,
            Assembly? CallingAssembly);
    }
}

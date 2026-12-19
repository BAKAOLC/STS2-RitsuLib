using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.Networking.MessageExtensions;

namespace STS2RitsuLib.Networking.Checksums
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Describes a registered custom multiplayer checksum contribution owned by a gameplay-affecting mod.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         描述由影响玩法的模组注册的自定义联机校验和贡献项。
    ///     </para>
    /// </summary>
    /// <param name="ModId">
    ///     <para xml:lang="en">Manifest ID of the owning gameplay-affecting mod.</para>
    ///     <para xml:lang="zh-CN">所属影响玩法模组的清单 ID。</para>
    /// </param>
    /// <param name="ContributionId">
    ///     <para xml:lang="en">Case-sensitive identifier unique within <paramref name="ModId" />.</para>
    ///     <para xml:lang="zh-CN">在 <paramref name="ModId" /> 下唯一且区分大小写的贡献项标识符。</para>
    /// </param>
    /// <param name="SchemaVersion">
    ///     <para xml:lang="en">
    ///         Version number of the contribution's deterministic schema. Increment this whenever the written fields or
    ///         their semantics change so peers negotiate an exact match before gameplay.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         该贡献项确定性结构的版本号。每当写入字段或其语义发生变化时都应递增此值，以便联机对等端在进入游戏前完成严格匹配协商。
    ///     </para>
    /// </param>
    /// <param name="IsReplaySafe">
    ///     <para xml:lang="en">
    ///         Whether this contribution can be deterministically reproduced when replaying an anonymized combat replay
    ///         file (<c>.mcr</c>). Defaults to <see langword="false" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         该贡献项在回放匿名化战斗回放文件（<c>.mcr</c>）时是否可确定性复现。默认为 <see langword="false" />。
    ///     </para>
    /// </param>
    public sealed record NetChecksumContributionDescriptor(
        string ModId,
        string ContributionId,
        ushort SchemaVersion,
        bool IsReplaySafe = false);

    /// <summary>
    ///     <para xml:lang="en">
    ///         Read-only context supplied to custom multiplayer checksum callbacks while capturing deterministic state.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在捕获确定性状态时提供给自定义联机校验和回调的只读上下文。
    ///     </para>
    /// </summary>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         Callbacks must remain synchronous, deterministic, and side-effect-free. Use
    ///         <see cref="FindPlayerIndex(Player?)" /> or <see cref="NetChecksumWriter.WritePlayerIndex" /> instead of
    ///         raw player network IDs so anonymized combat replays remain stable. Check
    ///         <c>if (context.ConcreteRunState is { } run)</c> before passing <see cref="ConcreteRunState" /> to APIs
    ///         that require a concrete <see cref="MegaCrit.Sts2.Core.Runs.RunState" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         回调必须保持同步、确定性且无副作用。请优先使用 <see cref="FindPlayerIndex(Player?)" /> 或
    ///         <see cref="NetChecksumWriter.WritePlayerIndex" />，避免写入原始玩家网络 ID 以保证匿名化战斗回放稳定。
    ///         在向需要具体 <see cref="MegaCrit.Sts2.Core.Runs.RunState" /> 的 API 传递 <see cref="ConcreteRunState" /> 前，
    ///         请先检查 <c>if (context.ConcreteRunState is { } run)</c>。
    ///     </para>
    /// </remarks>
    public readonly struct NetChecksumContext
    {
        internal NetChecksumContext(IRunState runState, GameAction? justFinishedAction, uint checksumId)
        {
            RunState = runState ?? throw new ArgumentNullException(nameof(runState));
            JustFinishedAction = justFinishedAction;
            ChecksumId = checksumId;
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the active run state being checksummed.</para>
        ///     <para xml:lang="zh-CN">获取当前正在计算校验和的局内状态。</para>
        /// </summary>
        public IRunState RunState { get; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets <see cref="RunState" /> cast to <see cref="MegaCrit.Sts2.Core.Runs.RunState" />, or
        ///         <see langword="null" /> when running against a non-concrete implementation.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取转换为具体 <see cref="MegaCrit.Sts2.Core.Runs.RunState" /> 的局内状态；若运行在非具体实现上则为
        ///         <see langword="null" />。
        ///     </para>
        /// </summary>
        public RunState? ConcreteRunState => RunState as RunState;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the action that just finished executing when this checksum was triggered, or
        ///         <see langword="null" /> outside action-driven checksum points.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取触发本次校验和时刚刚执行完成的动作；在非动作驱动的校验点上为 <see langword="null" />。
        ///     </para>
        /// </summary>
        public GameAction? JustFinishedAction { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the sequential checksum identifier assigned by <c>ChecksumTracker</c>.</para>
        ///     <para xml:lang="zh-CN">获取由 <c>ChecksumTracker</c> 分配的顺序校验和 ID。</para>
        /// </summary>
        public uint ChecksumId { get; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the zero-based slot index of <paramref name="player" /> in <see cref="IPlayerCollection.Players" />,
        ///         or <c>-1</c> if <paramref name="player" /> is <see langword="null" /> or not present.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="player" /> 在 <see cref="IPlayerCollection.Players" /> 中从 0 开始的槽位索引；若为
        ///         <see langword="null" /> 或不在列表中则返回 <c>-1</c>。
        ///     </para>
        /// </summary>
        /// <param name="player">
        ///     <para xml:lang="en">The player to locate.</para>
        ///     <para xml:lang="zh-CN">要查找的玩家。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The zero-based player index, or <c>-1</c> if not found.</para>
        ///     <para xml:lang="zh-CN">从 0 开始的玩家索引；未找到时返回 <c>-1</c>。</para>
        /// </returns>
        public int FindPlayerIndex(Player? player)
        {
            if (player == null)
                return -1;

            var players = RunState.Players;
            for (var i = 0; i < players.Count; i++)
                if (ReferenceEquals(players[i], player) || players[i].NetId == player.NetId)
                    return i;

            return -1;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the zero-based slot index of the player with network ID <paramref name="netId" /> in
        ///         <see cref="IPlayerCollection.Players" />, or <c>-1</c> if not present.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回具有网络 ID <paramref name="netId" /> 的玩家在 <see cref="IPlayerCollection.Players" /> 中从 0 开始的槽位索引；若不存在则返回 <c>-1</c>。
        ///     </para>
        /// </summary>
        /// <param name="netId">
        ///     <para xml:lang="en">Network ID of the player to locate.</para>
        ///     <para xml:lang="zh-CN">要查找的玩家网络 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The zero-based player index, or <c>-1</c> if not found.</para>
        ///     <para xml:lang="zh-CN">从 0 开始的玩家索引；未找到时返回 <c>-1</c>。</para>
        /// </returns>
        public int FindPlayerIndex(ulong netId)
        {
            var players = RunState.Players;
            for (var i = 0; i < players.Count; i++)
                if (players[i].NetId == netId)
                    return i;

            return -1;
        }
    }

    internal enum NetChecksumFaultKind : byte
    {
        None = 0,
        CallbackException = 1,
        DuplicateKey = 2,
        LimitExceeded = 3,
        InvalidArgument = 4,
        Reentrancy = 5,
    }

    internal sealed class NetChecksumManifest
    {
        internal static readonly NetChecksumManifest Empty = new(
            RitsuLibNetChecksums.ProtocolVersion,
            0UL,
            [],
            false,
            null);

        internal NetChecksumManifest(
            int protocolVersion,
            ulong manifestDigest,
            IReadOnlyList<NetChecksumContributionDescriptor> contributions,
            bool allContributionsReplaySafe,
            byte[]? encodedBytes)
        {
            ProtocolVersion = protocolVersion;
            ManifestDigest = manifestDigest;
            Contributions = contributions;
            AllContributionsReplaySafe = allContributionsReplaySafe;
            EncodedBytes = encodedBytes;
        }

        internal int ProtocolVersion { get; }

        internal ulong ManifestDigest { get; }

        internal IReadOnlyList<NetChecksumContributionDescriptor> Contributions { get; }

        internal bool AllContributionsReplaySafe { get; }

        internal byte[]? EncodedBytes { get; }

        internal bool IsEmpty => Contributions.Count == 0;

        internal bool Matches(NetChecksumManifest? other)
        {
            if (other == null)
                return false;
            if (ReferenceEquals(this, other))
                return true;
            if (ProtocolVersion != other.ProtocolVersion ||
                ManifestDigest != other.ManifestDigest ||
                Contributions.Count != other.Contributions.Count)
                return false;

            for (var i = 0; i < Contributions.Count; i++)
            {
                var left = Contributions[i];
                var right = other.Contributions[i];
                if (!string.Equals(left.ModId, right.ModId, StringComparison.Ordinal) ||
                    !string.Equals(left.ContributionId, right.ContributionId, StringComparison.Ordinal) ||
                    left.SchemaVersion != right.SchemaVersion)
                    return false;
            }

            return true;
        }
    }

    internal sealed record NetChecksumAttachedDigest(ulong ManifestDigest, ulong CombinedDigest);

    internal sealed record NetChecksumFieldDiagnostic(
        string Key,
        string Kind,
        string Value);

    internal sealed record NetChecksumContributionDiagnostic(
        string ModId,
        string ContributionId,
        ushort SchemaVersion,
        ulong Digest,
        bool Failed,
        string? FaultKind,
        string? FailureExceptionType,
        IReadOnlyList<NetChecksumFieldDiagnostic> Fields,
        bool FieldsTruncated = false);

    internal sealed record NetChecksumDiagnosticSnapshot(
        int ProtocolVersion,
        uint ChecksumId,
        uint VanillaChecksum,
        uint FoldedChecksum,
        ulong ManifestDigest,
        ulong CombinedDigest,
        IReadOnlyList<NetChecksumContributionDiagnostic> Contributions,
        bool FieldsTrimmed = false)
    {
        internal NetChecksumDiagnosticSnapshot WithoutFields()
        {
            if (FieldsTrimmed && Contributions.All(static c => c.Fields.Count == 0))
                return this;

            return this with
            {
                FieldsTrimmed = true,
                Contributions =
                [
                    .. Contributions.Select(static c => c with
                    {
                        Fields = [],
                        FieldsTruncated = c.FieldsTruncated || c.Fields.Count > 0,
                    }),
                ],
            };
        }
    }

    internal sealed record NetChecksumReplayMetadata(
        NetChecksumManifest Manifest,
        IReadOnlyDictionary<uint, ulong> DigestsByChecksumId,
        bool IsComplete);

    internal enum NetChecksumManifestReadStatus
    {
        Absent = 0,
        Valid = 1,
        Invalid = 2,
        UnsupportedProtocol = 3,
    }

    internal sealed record NetChecksumManifestReadOutcome(
        NetChecksumManifestReadStatus Status,
        NetChecksumManifest? Manifest = null,
        int? UnsupportedProtocolVersion = null,
        string? ErrorDetail = null)
    {
        internal static readonly NetChecksumManifestReadOutcome Absent = new(NetChecksumManifestReadStatus.Absent);

        internal static NetChecksumManifestReadOutcome Valid(NetChecksumManifest manifest)
        {
            return new(NetChecksumManifestReadStatus.Valid, manifest);
        }

        internal static NetChecksumManifestReadOutcome Invalid(string detail)
        {
            return new(NetChecksumManifestReadStatus.Invalid, ErrorDetail: detail);
        }

        internal static NetChecksumManifestReadOutcome UnsupportedProtocol(int version, string detail)
        {
            return new(NetChecksumManifestReadStatus.UnsupportedProtocol, UnsupportedProtocolVersion: version,
                ErrorDetail: detail);
        }
    }

    internal sealed record NetChecksumEnvelope(
        INetGameService? NetService,
        ulong? TransportSenderId,
        ulong? OverrideSenderId,
        long ConnectionGeneration,
        TailContainerReadStatus ContainerStatus,
        NetChecksumManifestReadOutcome ManifestOutcome);

    internal enum NetChecksumManifestMismatchKind
    {
        HostUnsupported = 0,
        LocalUnsupported = 1,
        ProtocolMismatch = 2,
        ManifestDiff = 3,
        InvalidHostPayload = 4,
        LocalCapabilityDegraded = 5,
    }

    internal sealed record NetChecksumManifestMismatch(
        NetChecksumManifestMismatchKind Kind,
        NetChecksumManifest? HostManifest,
        NetChecksumManifest? LocalManifest,
        int? HostProtocolVersion = null,
        string? Detail = null);
}

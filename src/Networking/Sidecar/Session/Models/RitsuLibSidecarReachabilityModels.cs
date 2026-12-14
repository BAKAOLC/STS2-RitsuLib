using MegaCrit.Sts2.Core.Multiplayer.Game;

namespace STS2RitsuLib.Networking.Sidecar
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Specifies whether a remote peer can receive sidecar traffic.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         指定远程对等端能否接收 sidecar 流量。
    ///     </para>
    /// </summary>
    public enum RitsuLibSidecarPeerReachability
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         No capability verdict is available yet.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尚无可用的功能判定。
        ///     </para>
        /// </summary>
        Unknown = 0,

        /// <summary>
        ///     <para xml:lang="en">
        ///         The peer is confirmed to support sidecar traffic.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         已确认该对等端支持 sidecar 流量。
        ///     </para>
        /// </summary>
        Supported = 1,

        /// <summary>
        ///     <para xml:lang="en">
        ///         The peer is confirmed incompatible and must not receive sidecar packets.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         已确认该对等端不兼容，不得向其发送 sidecar 数据包。
        ///     </para>
        /// </summary>
        Unsupported = 2,
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Describes a sidecar session binding to a multiplayer <see cref="INetGameService" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         描述 sidecar 会话与多人 <see cref="INetGameService" /> 的绑定。
    ///     </para>
    /// </summary>
    /// <param name="NetService">
    ///     <para xml:lang="en">Multiplayer network service bound to the active sidecar session.</para>
    ///     <para xml:lang="zh-CN">绑定到当前活动 sidecar 会话的多人网络服务。</para>
    /// </param>
    /// <param name="Epoch">
    ///     <para xml:lang="en">Session epoch assigned to this binding.</para>
    ///     <para xml:lang="zh-CN">分配给此次绑定的会话代次。</para>
    /// </param>
    public readonly record struct SidecarSessionBoundEvent(INetGameService NetService, long Epoch);

    /// <summary>
    ///     <para xml:lang="en">
    ///         Describes a sidecar session becoming unbound.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         描述 sidecar 会话解除绑定。
    ///     </para>
    /// </summary>
    /// <param name="Epoch">
    ///     <para xml:lang="en">Session epoch incremented when the session became unbound.</para>
    ///     <para xml:lang="zh-CN">会话解除绑定时递增后的会话代次。</para>
    /// </param>
    public readonly record struct SidecarSessionUnboundEvent(long Epoch);

    /// <summary>
    ///     <para xml:lang="en">
    ///         Describes a change in peer reachability.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         描述对等端可达性发生变化。
    ///     </para>
    /// </summary>
    /// <param name="PeerNetId">
    ///     <para xml:lang="en">Network ID of the peer whose reachability changed.</para>
    ///     <para xml:lang="zh-CN">可达性发生变化的对等端网络 ID。</para>
    /// </param>
    /// <param name="Previous">
    ///     <para xml:lang="en">Reachability state before the transition.</para>
    ///     <para xml:lang="zh-CN">状态切换前的可达性。</para>
    /// </param>
    /// <param name="Current">
    ///     <para xml:lang="en">Reachability state after the transition.</para>
    ///     <para xml:lang="zh-CN">状态切换后的可达性。</para>
    /// </param>
    /// <param name="Reason">
    ///     <para xml:lang="en">Diagnostic reason describing what triggered the change.</para>
    ///     <para xml:lang="zh-CN">说明触发此次状态变更的诊断原因。</para>
    /// </param>
    /// <param name="Epoch">
    ///     <para xml:lang="en">Session epoch during which the change occurred.</para>
    ///     <para xml:lang="zh-CN">此次变更发生时的会话代次。</para>
    /// </param>
    public readonly record struct SidecarPeerReachabilityChangedEvent(
        ulong PeerNetId,
        RitsuLibSidecarPeerReachability Previous,
        RitsuLibSidecarPeerReachability Current,
        string Reason,
        long Epoch);

    /// <summary>
    ///     <para xml:lang="en">
    ///         Describes an accepted sidecar handshake from a peer.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         描述已接受的对等端 sidecar 握手。
    ///     </para>
    /// </summary>
    /// <param name="PeerNetId">
    ///     <para xml:lang="en">Network ID of the peer that completed the handshake.</para>
    ///     <para xml:lang="zh-CN">完成握手的对等端网络 ID。</para>
    /// </param>
    /// <param name="Features">
    ///     <para xml:lang="en">Feature flags advertised by the peer.</para>
    ///     <para xml:lang="zh-CN">对等端宣告的功能标志。</para>
    /// </param>
    /// <param name="Epoch">
    ///     <para xml:lang="en">Session epoch during which the handshake completed.</para>
    ///     <para xml:lang="zh-CN">握手完成时的会话代次。</para>
    /// </param>
    public readonly record struct SidecarHandshakeCompletedEvent(
        ulong PeerNetId,
        RitsuLibSidecarPeerFeatures Features,
        long Epoch);
}

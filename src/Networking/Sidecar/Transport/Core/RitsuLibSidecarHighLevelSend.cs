using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;

namespace STS2RitsuLib.Networking.Sidecar
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Builds sidecar envelopes with delivery metadata and sends them using the corresponding transport mode
    ///         and channel.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         构建包含投递元数据的 sidecar 信封，并使用对应的传输模式和通道发送。
    ///     </para>
    /// </summary>
    public static class RitsuLibSidecarHighLevelSend
    {
        /// <summary>
        ///     <para xml:lang="en">Tries to send one sidecar message from a client to the host.</para>
        ///     <para xml:lang="zh-CN">尝试从客户端向主机发送一条 sidecar 消息。</para>
        /// </summary>
        /// <param name="runManager">
        ///     <para xml:lang="en">Current run manager whose network service must be a connected client service.</para>
        ///     <para xml:lang="zh-CN">当前单局管理器，其关联的网络服务必须是已连接的客户端服务。</para>
        /// </param>
        /// <param name="opcode">
        ///     <para xml:lang="en">The user or control opcode.</para>
        ///     <para xml:lang="zh-CN">用户或控制操作码。</para>
        /// </param>
        /// <param name="payload">
        ///     <para xml:lang="en">The logical payload.</para>
        ///     <para xml:lang="zh-CN">逻辑载荷。</para>
        /// </param>
        /// <param name="deliverySemantics">
        ///     <para xml:lang="en">The requested delivery semantics.</para>
        ///     <para xml:lang="zh-CN">请求的投递语义。</para>
        /// </param>
        /// <param name="extraFlags">
        ///     <para xml:lang="en">Additional wire flags.</para>
        ///     <para xml:lang="zh-CN">其他线路标志。</para>
        /// </param>
        /// <param name="gzip">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, forces gzip compression; when <see langword="false" />, selects
        ///         compression according to peer capabilities.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时强制使用 gzip 压缩；为 <see langword="false" /> 时根据对等端能力自动选择压缩方式。
        ///     </para>
        /// </param>
        /// <param name="additionalHeaderExtension">
        ///     <para xml:lang="en">Bytes appended after the delivery tag.</para>
        ///     <para xml:lang="zh-CN">追加到投递标签之后的字节。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the client transport accepted the envelope for sending; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         客户端传输层接受该信封并提交发送时为 <see langword="true" />；否则为 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TrySendAsClient(
            RunManager? runManager,
            ulong opcode,
            ReadOnlySpan<byte> payload,
            RitsuLibSidecarDeliverySemantics deliverySemantics,
            RitsuLibSidecarWireFlags extraFlags = RitsuLibSidecarWireFlags.None,
            bool gzip = false,
            ReadOnlySpan<byte> additionalHeaderExtension = default)
        {
            RitsuLibSidecarProtocol.EnsureDefaultHandlers();
            var netService = runManager?.NetService;
            var env = CreateEnvelopeForHost(
                netService,
                opcode,
                payload,
                deliverySemantics,
                extraFlags,
                gzip,
                additionalHeaderExtension);
            RitsuLibSidecarNetworkMapping.GetNetworkParameters(Resolve(deliverySemantics), out var mode, out var ch);
            return RitsuLibSidecarSend.TrySendToHost(netService, env, mode, ch);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Tries to send one sidecar message from a client to the host through a direct network-service reference,
        ///         including during a lobby before <see cref="RunManager.NetService" /> is assigned.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         通过直接网络服务引用从客户端向主机发送一条 sidecar 消息，包括尚未分配
        ///         <see cref="RunManager.NetService" /> 的大厅阶段。
        ///     </para>
        /// </summary>
        /// <param name="netService">
        ///     <para xml:lang="en">Connected client network service used to send the message.</para>
        ///     <para xml:lang="zh-CN">用于发送消息的已连接客户端网络服务。</para>
        /// </param>
        /// <param name="opcode">
        ///     <para xml:lang="en">The user or control opcode.</para>
        ///     <para xml:lang="zh-CN">用户或控制操作码。</para>
        /// </param>
        /// <param name="payload">
        ///     <para xml:lang="en">The logical payload.</para>
        ///     <para xml:lang="zh-CN">逻辑载荷。</para>
        /// </param>
        /// <param name="deliverySemantics">
        ///     <para xml:lang="en">The requested delivery semantics.</para>
        ///     <para xml:lang="zh-CN">请求的投递语义。</para>
        /// </param>
        /// <param name="extraFlags">
        ///     <para xml:lang="en">Additional wire flags.</para>
        ///     <para xml:lang="zh-CN">其他线路标志。</para>
        /// </param>
        /// <param name="gzip">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, forces gzip compression; when <see langword="false" />, selects
        ///         compression according to peer capabilities.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时强制使用 gzip 压缩；为 <see langword="false" /> 时根据对等端能力自动选择压缩方式。
        ///     </para>
        /// </param>
        /// <param name="additionalHeaderExtension">
        ///     <para xml:lang="en">Bytes appended after the delivery tag.</para>
        ///     <para xml:lang="zh-CN">追加到投递标签之后的字节。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the client transport accepted the envelope for sending; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         客户端传输层接受该信封并提交发送时为 <see langword="true" />；否则为 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TrySendAsClient(
            INetGameService? netService,
            ulong opcode,
            ReadOnlySpan<byte> payload,
            RitsuLibSidecarDeliverySemantics deliverySemantics,
            RitsuLibSidecarWireFlags extraFlags = RitsuLibSidecarWireFlags.None,
            bool gzip = false,
            ReadOnlySpan<byte> additionalHeaderExtension = default)
        {
            RitsuLibSidecarProtocol.EnsureDefaultHandlers();
            var env = CreateEnvelopeForHost(
                netService,
                opcode,
                payload,
                deliverySemantics,
                extraFlags,
                gzip,
                additionalHeaderExtension);
            RitsuLibSidecarNetworkMapping.GetNetworkParameters(Resolve(deliverySemantics), out var mode, out var ch);
            return RitsuLibSidecarSend.TrySendToHost(netService, env, mode, ch);
        }

        /// <summary>
        ///     <para xml:lang="en">Tries to send one sidecar message from the host to a peer.</para>
        ///     <para xml:lang="zh-CN">尝试从主机向一个对等端发送一条 sidecar 消息。</para>
        /// </summary>
        /// <param name="runManager">
        ///     <para xml:lang="en">Current run manager whose network service must be a connected host service.</para>
        ///     <para xml:lang="zh-CN">当前单局管理器，其关联的网络服务必须是已连接的主机服务。</para>
        /// </param>
        /// <param name="peerNetId">
        ///     <para xml:lang="en">The target peer's network ID.</para>
        ///     <para xml:lang="zh-CN">目标对等端的网络 ID。</para>
        /// </param>
        /// <param name="opcode">
        ///     <para xml:lang="en">The user or control opcode.</para>
        ///     <para xml:lang="zh-CN">用户或控制操作码。</para>
        /// </param>
        /// <param name="payload">
        ///     <para xml:lang="en">The logical payload.</para>
        ///     <para xml:lang="zh-CN">逻辑载荷。</para>
        /// </param>
        /// <param name="deliverySemantics">
        ///     <para xml:lang="en">The requested delivery semantics.</para>
        ///     <para xml:lang="zh-CN">请求的投递语义。</para>
        /// </param>
        /// <param name="extraFlags">
        ///     <para xml:lang="en">Additional wire flags.</para>
        ///     <para xml:lang="zh-CN">其他线路标志。</para>
        /// </param>
        /// <param name="gzip">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, forces gzip compression; when <see langword="false" />, selects
        ///         compression according to peer capabilities.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时强制使用 gzip 压缩；为 <see langword="false" /> 时根据对等端能力自动选择压缩方式。
        ///     </para>
        /// </param>
        /// <param name="additionalHeaderExtension">
        ///     <para xml:lang="en">Bytes appended after the delivery tag.</para>
        ///     <para xml:lang="zh-CN">追加到投递标签之后的字节。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the host transport accepted the envelope for sending to
        ///         <paramref name="peerNetId" />; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         主机传输层接受该信封并提交发送给 <paramref name="peerNetId" /> 时为 <see langword="true" />；否则为
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TrySendAsHostToPeer(
            RunManager? runManager,
            ulong peerNetId,
            ulong opcode,
            ReadOnlySpan<byte> payload,
            RitsuLibSidecarDeliverySemantics deliverySemantics,
            RitsuLibSidecarWireFlags extraFlags = RitsuLibSidecarWireFlags.None,
            bool gzip = false,
            ReadOnlySpan<byte> additionalHeaderExtension = default)
        {
            RitsuLibSidecarProtocol.EnsureDefaultHandlers();
            var env = CreateEnvelopeForPeer(
                peerNetId,
                opcode,
                payload,
                deliverySemantics,
                extraFlags,
                gzip,
                additionalHeaderExtension);
            RitsuLibSidecarNetworkMapping.GetNetworkParameters(Resolve(deliverySemantics), out var mode, out var ch);
            return RitsuLibSidecarSend.TrySendToPeer(runManager?.NetService, peerNetId, env, mode, ch);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Tries to send one sidecar message from the host to a peer through a direct network-service reference,
        ///         including during a lobby before <see cref="RunManager.NetService" /> is assigned.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         通过直接网络服务引用从主机向一个对等端发送一条 sidecar 消息，包括尚未分配
        ///         <see cref="RunManager.NetService" /> 的大厅阶段。
        ///     </para>
        /// </summary>
        /// <param name="netService">
        ///     <para xml:lang="en">Connected host network service used to send the message.</para>
        ///     <para xml:lang="zh-CN">用于发送消息的已连接主机网络服务。</para>
        /// </param>
        /// <param name="peerNetId">
        ///     <para xml:lang="en">The target peer's network ID.</para>
        ///     <para xml:lang="zh-CN">目标对等端的网络 ID。</para>
        /// </param>
        /// <param name="opcode">
        ///     <para xml:lang="en">The user or control opcode.</para>
        ///     <para xml:lang="zh-CN">用户或控制操作码。</para>
        /// </param>
        /// <param name="payload">
        ///     <para xml:lang="en">The logical payload.</para>
        ///     <para xml:lang="zh-CN">逻辑载荷。</para>
        /// </param>
        /// <param name="deliverySemantics">
        ///     <para xml:lang="en">The requested delivery semantics.</para>
        ///     <para xml:lang="zh-CN">请求的投递语义。</para>
        /// </param>
        /// <param name="extraFlags">
        ///     <para xml:lang="en">Additional wire flags.</para>
        ///     <para xml:lang="zh-CN">其他线路标志。</para>
        /// </param>
        /// <param name="gzip">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, forces gzip compression; when <see langword="false" />, selects
        ///         compression according to peer capabilities.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时强制使用 gzip 压缩；为 <see langword="false" /> 时根据对等端能力自动选择压缩方式。
        ///     </para>
        /// </param>
        /// <param name="additionalHeaderExtension">
        ///     <para xml:lang="en">Bytes appended after the delivery tag.</para>
        ///     <para xml:lang="zh-CN">追加到投递标签之后的字节。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the host transport accepted the envelope for sending to
        ///         <paramref name="peerNetId" />; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         主机传输层接受该信封并提交发送给 <paramref name="peerNetId" /> 时为 <see langword="true" />；否则为
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TrySendAsHostToPeer(
            INetGameService? netService,
            ulong peerNetId,
            ulong opcode,
            ReadOnlySpan<byte> payload,
            RitsuLibSidecarDeliverySemantics deliverySemantics,
            RitsuLibSidecarWireFlags extraFlags = RitsuLibSidecarWireFlags.None,
            bool gzip = false,
            ReadOnlySpan<byte> additionalHeaderExtension = default)
        {
            RitsuLibSidecarProtocol.EnsureDefaultHandlers();
            var env = CreateEnvelopeForPeer(
                peerNetId,
                opcode,
                payload,
                deliverySemantics,
                extraFlags,
                gzip,
                additionalHeaderExtension);
            RitsuLibSidecarNetworkMapping.GetNetworkParameters(Resolve(deliverySemantics), out var mode, out var ch);
            return RitsuLibSidecarSend.TrySendToPeer(netService, peerNetId, env, mode, ch);
        }

        /// <summary>
        ///     <para xml:lang="en">Tries to send one sidecar message to every peer ready for broadcast.</para>
        ///     <para xml:lang="zh-CN">尝试向所有已准备好接收广播的对等端发送一条 sidecar 消息。</para>
        /// </summary>
        /// <param name="runManager">
        ///     <para xml:lang="en">Current run manager whose network service must be a connected host service.</para>
        ///     <para xml:lang="zh-CN">当前单局管理器，其关联的网络服务必须是已连接的主机服务。</para>
        /// </param>
        /// <param name="opcode">
        ///     <para xml:lang="en">The user or control opcode.</para>
        ///     <para xml:lang="zh-CN">用户或控制操作码。</para>
        /// </param>
        /// <param name="payload">
        ///     <para xml:lang="en">The logical payload.</para>
        ///     <para xml:lang="zh-CN">逻辑载荷。</para>
        /// </param>
        /// <param name="deliverySemantics">
        ///     <para xml:lang="en">The requested delivery semantics.</para>
        ///     <para xml:lang="zh-CN">请求的投递语义。</para>
        /// </param>
        /// <param name="extraFlags">
        ///     <para xml:lang="en">Additional wire flags.</para>
        ///     <para xml:lang="zh-CN">其他线路标志。</para>
        /// </param>
        /// <param name="gzip">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, forces gzip compression; when <see langword="false" />, selects
        ///         compression compatible with all target peers.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时强制使用 gzip 压缩；为 <see langword="false" /> 时自动选择所有目标对等端均兼容的压缩方式。
        ///     </para>
        /// </param>
        /// <param name="additionalHeaderExtension">
        ///     <para xml:lang="en">Bytes appended after the delivery tag.</para>
        ///     <para xml:lang="zh-CN">追加到投递标签之后的字节。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when a connected host transport is available and broadcast was attempted,
        ///         even if zero eligible peers received the envelope; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         存在已连接的主机传输并已尝试广播时为 <see langword="true" />（即使没有符合条件的对等端收到该信封）；否则为
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TrySendAsHostBroadcast(
            RunManager? runManager,
            ulong opcode,
            ReadOnlySpan<byte> payload,
            RitsuLibSidecarDeliverySemantics deliverySemantics,
            RitsuLibSidecarWireFlags extraFlags = RitsuLibSidecarWireFlags.None,
            bool gzip = false,
            ReadOnlySpan<byte> additionalHeaderExtension = default)
        {
            RitsuLibSidecarProtocol.EnsureDefaultHandlers();
            var netService = runManager?.NetService;
            var env = CreateEnvelopeForBroadcast(
                netService,
                true,
                opcode,
                payload,
                deliverySemantics,
                extraFlags,
                gzip,
                additionalHeaderExtension);
            RitsuLibSidecarNetworkMapping.GetNetworkParameters(Resolve(deliverySemantics), out var mode, out var ch);
            return RitsuLibSidecarSend.TryBroadcastToReadyPeers(netService, env, mode, ch);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Tries to send one sidecar message to every peer ready for broadcast through a direct network-service
        ///         reference.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         通过直接网络服务引用，尝试向所有已准备好接收广播的对等端发送一条 sidecar 消息。
        ///     </para>
        /// </summary>
        /// <param name="netService">
        ///     <para xml:lang="en">Connected host network service used to broadcast the message.</para>
        ///     <para xml:lang="zh-CN">用于广播消息的已连接主机网络服务。</para>
        /// </param>
        /// <param name="opcode">
        ///     <para xml:lang="en">The user or control opcode.</para>
        ///     <para xml:lang="zh-CN">用户或控制操作码。</para>
        /// </param>
        /// <param name="payload">
        ///     <para xml:lang="en">The logical payload.</para>
        ///     <para xml:lang="zh-CN">逻辑载荷。</para>
        /// </param>
        /// <param name="deliverySemantics">
        ///     <para xml:lang="en">The requested delivery semantics.</para>
        ///     <para xml:lang="zh-CN">请求的投递语义。</para>
        /// </param>
        /// <param name="extraFlags">
        ///     <para xml:lang="en">Additional wire flags.</para>
        ///     <para xml:lang="zh-CN">其他线路标志。</para>
        /// </param>
        /// <param name="gzip">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, forces gzip compression; when <see langword="false" />, selects
        ///         compression compatible with all target peers.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时强制使用 gzip 压缩；为 <see langword="false" /> 时自动选择所有目标对等端均兼容的压缩方式。
        ///     </para>
        /// </param>
        /// <param name="additionalHeaderExtension">
        ///     <para xml:lang="en">Bytes appended after the delivery tag.</para>
        ///     <para xml:lang="zh-CN">追加到投递标签之后的字节。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when a connected host transport is available and broadcast was attempted,
        ///         even if zero eligible peers received the envelope; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         存在已连接的主机传输并已尝试广播时为 <see langword="true" />（即使没有符合条件的对等端收到该信封）；否则为
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TrySendAsHostBroadcast(
            INetGameService? netService,
            ulong opcode,
            ReadOnlySpan<byte> payload,
            RitsuLibSidecarDeliverySemantics deliverySemantics,
            RitsuLibSidecarWireFlags extraFlags = RitsuLibSidecarWireFlags.None,
            bool gzip = false,
            ReadOnlySpan<byte> additionalHeaderExtension = default)
        {
            RitsuLibSidecarProtocol.EnsureDefaultHandlers();
            var env = CreateEnvelopeForBroadcast(
                netService,
                true,
                opcode,
                payload,
                deliverySemantics,
                extraFlags,
                gzip,
                additionalHeaderExtension);
            RitsuLibSidecarNetworkMapping.GetNetworkParameters(Resolve(deliverySemantics), out var mode, out var ch);
            return RitsuLibSidecarSend.TryBroadcastToReadyPeers(netService, env, mode, ch);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Tries to send one sidecar message to every connected client, including clients not yet ready for
        ///         vanilla broadcast.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尝试向所有已连接客户端发送一条 sidecar 消息，包括尚未准备好接收原版广播的客户端。
        ///     </para>
        /// </summary>
        /// <param name="netService">
        ///     <para xml:lang="en">Connected host network service used to broadcast the message.</para>
        ///     <para xml:lang="zh-CN">用于广播消息的已连接主机网络服务。</para>
        /// </param>
        /// <param name="opcode">
        ///     <para xml:lang="en">The user or control opcode.</para>
        ///     <para xml:lang="zh-CN">用户或控制操作码。</para>
        /// </param>
        /// <param name="payload">
        ///     <para xml:lang="en">The logical payload.</para>
        ///     <para xml:lang="zh-CN">逻辑载荷。</para>
        /// </param>
        /// <param name="deliverySemantics">
        ///     <para xml:lang="en">The requested delivery semantics.</para>
        ///     <para xml:lang="zh-CN">请求的投递语义。</para>
        /// </param>
        /// <param name="extraFlags">
        ///     <para xml:lang="en">Additional wire flags.</para>
        ///     <para xml:lang="zh-CN">其他线路标志。</para>
        /// </param>
        /// <param name="gzip">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, forces gzip compression; when <see langword="false" />, selects
        ///         compression compatible with all connected peers.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时强制使用 gzip 压缩；为 <see langword="false" /> 时自动选择所有已连接对等端均兼容的压缩方式。
        ///     </para>
        /// </param>
        /// <param name="additionalHeaderExtension">
        ///     <para xml:lang="en">Bytes appended after the delivery tag.</para>
        ///     <para xml:lang="zh-CN">追加到投递标签之后的字节。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when a connected host transport is available and broadcast was attempted,
        ///         even if zero eligible peers received the envelope; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         存在已连接的主机传输并已尝试广播时为 <see langword="true" />（即使没有符合条件的对等端收到该信封）；否则为
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TrySendAsHostBroadcastToAllConnected(
            INetGameService? netService,
            ulong opcode,
            ReadOnlySpan<byte> payload,
            RitsuLibSidecarDeliverySemantics deliverySemantics,
            RitsuLibSidecarWireFlags extraFlags = RitsuLibSidecarWireFlags.None,
            bool gzip = false,
            ReadOnlySpan<byte> additionalHeaderExtension = default)
        {
            RitsuLibSidecarProtocol.EnsureDefaultHandlers();
            var env = CreateEnvelopeForBroadcast(
                netService,
                false,
                opcode,
                payload,
                deliverySemantics,
                extraFlags,
                gzip,
                additionalHeaderExtension);
            RitsuLibSidecarNetworkMapping.GetNetworkParameters(Resolve(deliverySemantics), out var mode, out var ch);
            return RitsuLibSidecarSend.TryBroadcastToAllConnectedClients(netService, env, mode, ch);
        }

        private static RitsuLibSidecarDeliverySemantics Resolve(RitsuLibSidecarDeliverySemantics s)
        {
            return s is RitsuLibSidecarDeliverySemantics.Unspecified
                ? RitsuLibSidecarDeliverySemantics.StableSync
                : s;
        }

        private static byte[] CreateEnvelopeForHost(
            INetGameService? netService,
            ulong opcode,
            ReadOnlySpan<byte> payload,
            RitsuLibSidecarDeliverySemantics deliverySemantics,
            RitsuLibSidecarWireFlags extraFlags,
            bool gzip,
            ReadOnlySpan<byte> additionalHeaderExtension)
        {
            var compression = gzip
                ? RitsuLibSidecarPayloadCompression.Gzip
                : netService is NetClientGameService client
                    ? RitsuLibSidecarPayloadCompressionSelector.ForPeer(opcode, payload, client.HostNetId)
                    : RitsuLibSidecarPayloadCompression.None;
            return RitsuLibSidecar.CreateEnvelopeWithDeliveryCompressed(
                opcode,
                payload,
                deliverySemantics,
                compression,
                extraFlags,
                additionalHeaderExtension);
        }

        private static byte[] CreateEnvelopeForPeer(
            ulong peerNetId,
            ulong opcode,
            ReadOnlySpan<byte> payload,
            RitsuLibSidecarDeliverySemantics deliverySemantics,
            RitsuLibSidecarWireFlags extraFlags,
            bool gzip,
            ReadOnlySpan<byte> additionalHeaderExtension)
        {
            var compression = gzip
                ? RitsuLibSidecarPayloadCompression.Gzip
                : RitsuLibSidecarPayloadCompressionSelector.ForPeer(opcode, payload, peerNetId);
            return RitsuLibSidecar.CreateEnvelopeWithDeliveryCompressed(
                opcode,
                payload,
                deliverySemantics,
                compression,
                extraFlags,
                additionalHeaderExtension);
        }

        private static byte[] CreateEnvelopeForBroadcast(
            INetGameService? netService,
            bool readyOnly,
            ulong opcode,
            ReadOnlySpan<byte> payload,
            RitsuLibSidecarDeliverySemantics deliverySemantics,
            RitsuLibSidecarWireFlags extraFlags,
            bool gzip,
            ReadOnlySpan<byte> additionalHeaderExtension)
        {
            var compression = gzip
                ? RitsuLibSidecarPayloadCompression.Gzip
                : RitsuLibSidecarPayloadCompressionSelector.ForPeers(
                    opcode,
                    payload,
                    BroadcastTargetPeerIds(netService, readyOnly));
            return RitsuLibSidecar.CreateEnvelopeWithDeliveryCompressed(
                opcode,
                payload,
                deliverySemantics,
                compression,
                extraFlags,
                additionalHeaderExtension);
        }

        private static IEnumerable<ulong> BroadcastTargetPeerIds(INetGameService? netService, bool readyOnly)
        {
            if (netService is not NetHostGameService host)
                yield break;

            foreach (var peer in host.ConnectedPeers)
            {
                if (readyOnly && !peer.readyForBroadcasting)
                    continue;

                yield return peer.peerId;
            }
        }
    }
}

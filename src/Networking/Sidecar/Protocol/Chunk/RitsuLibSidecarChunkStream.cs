using MegaCrit.Sts2.Core.Runs;

namespace STS2RitsuLib.Networking.Sidecar
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Splits large user payloads into CRC-protected chunk frames and retains them for selective retransmission.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         将大型用户载荷拆分为带 CRC 校验的分块帧，并保留这些帧以供选择性重传。
    ///     </para>
    /// </summary>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         This compatibility API is obsolete. New file, image, and large-snapshot transfers must use
    ///         <see cref="RitsuLibSidecarEndpoints.RegisterBulk" />, which adds negotiation, bounded streaming,
    ///         backpressure, cancellation, end-to-end integrity, and lifecycle handling.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         此兼容接口已过时。新的文件、图片和大型快照传输必须使用
    ///         <see cref="RitsuLibSidecarEndpoints.RegisterBulk" />；新接口提供协商、有界流式处理、背压、取消、
    ///         端到端完整性校验和生命周期处理。
    ///     </para>
    ///     <para xml:lang="en">
    ///         Frames are fully constructed and registered for retransmission before the first transport attempt. If the
    ///         first attempt fails, its outbound state is removed. A later failed attempt stops the remaining sends while
    ///         retaining the state for frames that may already have reached the peer.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         会在首次传输尝试前完整构造帧并注册重传状态。首次尝试失败时会移除其出站状态；之后的尝试失败时，
    ///         会停止发送剩余帧，但保留已可能到达对等方的帧的重传状态。
    ///     </para>
    /// </remarks>
    [Obsolete(
        "Use RitsuLibSidecarEndpoints.RegisterBulk for bounded streaming transfers. This compatibility API will be removed after the migration window.")]
    public static class RitsuLibSidecarChunkStream
    {
        private static long _streamIdMonotonic;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Allocates a process-local, monotonically increasing stream ID.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         分配进程内单调递增的流 ID。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A newly allocated nonzero stream identifier unique within the current process.</para>
        ///     <para xml:lang="zh-CN">在当前进程内唯一的新分配非零流标识符。</para>
        /// </returns>
        public static ulong AllocateStreamId()
        {
            return (ulong)Interlocked.Increment(ref _streamIdMonotonic);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Attempts to send <paramref name="full" /> to the host as a chunked stream.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尝试将 <paramref name="full" /> 作为分块流发送到主机。
        ///     </para>
        /// </summary>
        /// <param name="runManager">
        ///     <para xml:lang="en">
        ///         The active <see cref="RunManager" /> providing the network service, or <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">提供网络服务的当前 <see cref="RunManager" />；可为 <see langword="null" />。</para>
        /// </param>
        /// <param name="userOpcode">
        ///     <para xml:lang="en">Logical user opcode delivered to the receiver after reassembly completes.</para>
        ///     <para xml:lang="zh-CN">重组完成后投递给接收方的逻辑用户操作码。</para>
        /// </param>
        /// <param name="full">
        ///     <para xml:lang="en">Complete logical payload bytes to split and transmit; empty payloads are ignored.</para>
        ///     <para xml:lang="zh-CN">要拆分并发送的完整逻辑载荷字节；空载荷会被忽略。</para>
        /// </param>
        /// <param name="semantics">
        ///     <para xml:lang="en">Delivery semantics used when sending each chunk frame.</para>
        ///     <para xml:lang="zh-CN">发送每个分块帧时使用的投递语义。</para>
        /// </param>
        /// <param name="maxSegment">
        ///     <para xml:lang="en">
        ///         Maximum payload bytes per segment, between <c>1</c> and <see cref="ushort.MaxValue" /> inclusive.
        ///     </para>
        ///     <para xml:lang="zh-CN">每个分段的最大载荷字节数，范围为 <c>1</c> 至 <see cref="ushort.MaxValue" />（含）。</para>
        /// </param>
        /// <param name="progress">
        ///     <para xml:lang="en">Optional progress observer notified after each segment send succeeds.</para>
        ///     <para xml:lang="zh-CN">可选的进度观察器，在每个分段发送成功后收到通知。</para>
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en">
        ///         <paramref name="maxSegment" /> is less than <c>1</c> or greater than <see cref="ushort.MaxValue" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="maxSegment" /> 小于 <c>1</c> 或大于 <see cref="ushort.MaxValue" />。
        ///     </para>
        /// </exception>
        public static void TrySendToHost(
            RunManager? runManager,
            ulong userOpcode,
            ReadOnlyMemory<byte> full,
            RitsuLibSidecarDeliverySemantics semantics = RitsuLibSidecarDeliverySemantics.StableSync,
            int maxSegment = RitsuLibSidecarChunkBinary.DefaultMaxSegmentDataBytes,
            IProgress<RitsuLibSidecarChunkStreamSendProgress>? progress = null)
        {
            SendImpl(
                runManager,
                RitsuLibSidecarChunkSendKind.Client,
                null,
                userOpcode,
                full,
                semantics,
                maxSegment,
                progress);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Attempts to send a chunked stream from the host to one peer.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尝试从主机向一个对等端发送分块流。
        ///     </para>
        /// </summary>
        /// <param name="runManager">
        ///     <para xml:lang="en">
        ///         The active <see cref="RunManager" /> providing the host network service, or <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">提供主机网络服务的当前 <see cref="RunManager" />；可为 <see langword="null" />。</para>
        /// </param>
        /// <param name="peerNetId">
        ///     <para xml:lang="en">Network identifier of the target peer.</para>
        ///     <para xml:lang="zh-CN">目标对等端的网络标识符。</para>
        /// </param>
        /// <param name="userOpcode">
        ///     <para xml:lang="en">Logical user opcode delivered to the receiver after reassembly completes.</para>
        ///     <para xml:lang="zh-CN">重组完成后投递给接收方的逻辑用户操作码。</para>
        /// </param>
        /// <param name="full">
        ///     <para xml:lang="en">Complete logical payload bytes to split and transmit; empty payloads are ignored.</para>
        ///     <para xml:lang="zh-CN">要拆分并发送的完整逻辑载荷字节；空载荷会被忽略。</para>
        /// </param>
        /// <param name="semantics">
        ///     <para xml:lang="en">Delivery semantics used when sending each chunk frame.</para>
        ///     <para xml:lang="zh-CN">发送每个分块帧时使用的投递语义。</para>
        /// </param>
        /// <param name="maxSegment">
        ///     <para xml:lang="en">
        ///         Maximum payload bytes per segment, between <c>1</c> and <see cref="ushort.MaxValue" /> inclusive.
        ///     </para>
        ///     <para xml:lang="zh-CN">每个分段的最大载荷字节数，范围为 <c>1</c> 至 <see cref="ushort.MaxValue" />（含）。</para>
        /// </param>
        /// <param name="progress">
        ///     <para xml:lang="en">Optional progress observer notified after each segment send succeeds.</para>
        ///     <para xml:lang="zh-CN">可选的进度观察器，在每个分段发送成功后收到通知。</para>
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en">
        ///         <paramref name="maxSegment" /> is less than <c>1</c> or greater than <see cref="ushort.MaxValue" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="maxSegment" /> 小于 <c>1</c> 或大于 <see cref="ushort.MaxValue" />。
        ///     </para>
        /// </exception>
        public static void TrySendToPeer(
            RunManager? runManager,
            ulong peerNetId,
            ulong userOpcode,
            ReadOnlyMemory<byte> full,
            RitsuLibSidecarDeliverySemantics semantics = RitsuLibSidecarDeliverySemantics.StableSync,
            int maxSegment = RitsuLibSidecarChunkBinary.DefaultMaxSegmentDataBytes,
            IProgress<RitsuLibSidecarChunkStreamSendProgress>? progress = null)
        {
            SendImpl(
                runManager,
                RitsuLibSidecarChunkSendKind.HostToPeer,
                peerNetId,
                userOpcode,
                full,
                semantics,
                maxSegment,
                progress);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Attempts to broadcast a chunked stream from the host to every eligible peer.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尝试从主机向所有符合条件的对等端广播分块流。
        ///     </para>
        /// </summary>
        /// <param name="runManager">
        ///     <para xml:lang="en">
        ///         The active <see cref="RunManager" /> providing the host network service, or <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">提供主机网络服务的当前 <see cref="RunManager" />；可为 <see langword="null" />。</para>
        /// </param>
        /// <param name="userOpcode">
        ///     <para xml:lang="en">Logical user opcode delivered to each receiver after reassembly completes.</para>
        ///     <para xml:lang="zh-CN">重组完成后投递给各接收方的逻辑用户操作码。</para>
        /// </param>
        /// <param name="full">
        ///     <para xml:lang="en">Complete logical payload bytes to split and broadcast; empty payloads are ignored.</para>
        ///     <para xml:lang="zh-CN">要拆分并广播的完整逻辑载荷字节；空载荷会被忽略。</para>
        /// </param>
        /// <param name="semantics">
        ///     <para xml:lang="en">Delivery semantics used when sending each chunk frame.</para>
        ///     <para xml:lang="zh-CN">发送每个分块帧时使用的投递语义。</para>
        /// </param>
        /// <param name="maxSegment">
        ///     <para xml:lang="en">
        ///         Maximum payload bytes per segment, between <c>1</c> and <see cref="ushort.MaxValue" /> inclusive.
        ///     </para>
        ///     <para xml:lang="zh-CN">每个分段的最大载荷字节数，范围为 <c>1</c> 至 <see cref="ushort.MaxValue" />（含）。</para>
        /// </param>
        /// <param name="progress">
        ///     <para xml:lang="en">Optional progress observer notified after each segment broadcast succeeds.</para>
        ///     <para xml:lang="zh-CN">可选的进度观察器，在每个分段广播成功后收到通知。</para>
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en">
        ///         <paramref name="maxSegment" /> is less than <c>1</c> or greater than <see cref="ushort.MaxValue" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="maxSegment" /> 小于 <c>1</c> 或大于 <see cref="ushort.MaxValue" />。
        ///     </para>
        /// </exception>
        public static void TrySendBroadcast(
            RunManager? runManager,
            ulong userOpcode,
            ReadOnlyMemory<byte> full,
            RitsuLibSidecarDeliverySemantics semantics = RitsuLibSidecarDeliverySemantics.StableSync,
            int maxSegment = RitsuLibSidecarChunkBinary.DefaultMaxSegmentDataBytes,
            IProgress<RitsuLibSidecarChunkStreamSendProgress>? progress = null)
        {
            SendImpl(
                runManager,
                RitsuLibSidecarChunkSendKind.HostBroadcast,
                null,
                userOpcode,
                full,
                semantics,
                maxSegment,
                progress);
        }

        private static void SendImpl(
            RunManager? runManager,
            RitsuLibSidecarChunkSendKind kind,
            ulong? peerNetId,
            ulong userOpcode,
            ReadOnlyMemory<byte> full,
            RitsuLibSidecarDeliverySemantics semantics,
            int maxSegment,
            IProgress<RitsuLibSidecarChunkStreamSendProgress>? progress)
        {
            RitsuLibSidecarProtocol.EnsureDefaultHandlers();
            ArgumentOutOfRangeException.ThrowIfLessThan(maxSegment, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(maxSegment, ushort.MaxValue);

            var totalU = (uint)full.Length;
            if (totalU == 0)
            {
                RitsuLibSidecarRepeatedWarningLog.Warn(
                    $"chunk-send-empty:peer={peerNetId?.ToString() ?? "broadcast"}:op={userOpcode}",
                    "[Sidecar] Chunked send empty; ignored.");
                return;
            }

            var stream = AllocateStreamId();
            var span = full.Span;
            var count = (int)((totalU + (uint)maxSegment - 1) / (uint)maxSegment);
            var frames = new byte[count][];
            for (var i = 0; i < count; i++)
            {
                var off = i * maxSegment;
                var len = Math.Min(maxSegment, (int)totalU - off);
                var seg = span.Slice(off, len);
                var frame = new byte[RitsuLibSidecarChunkBinary.FixedHeaderSize + len];
                RitsuLibSidecarChunkBinary.WriteFrame(
                    frame.AsSpan(),
                    userOpcode,
                    stream,
                    (uint)i,
                    (uint)count,
                    totalU,
                    seg);
                frames[i] = frame;
            }

            RitsuLibSidecarChunkOutboundRegistry.Register(
                new()
                {
                    StreamId = stream,
                    UserOpcode = userOpcode,
                    Count = count,
                    Frames = frames,
                    Kind = kind,
                    Semantics = semantics,
                    UnicastClientNetId = kind == RitsuLibSidecarChunkSendKind.HostToPeer ? peerNetId : null,
                });

            var logicalSent = 0L;
            for (var i = 0; i < frames.Length; i++)
            {
                var frame = frames[i];
                var sent = kind switch
                {
                    RitsuLibSidecarChunkSendKind.Client => RitsuLibSidecarHighLevelSend.TrySendAsClient(
                        runManager,
                        RitsuLibSidecarControlOpcodes.ChunkedFrame,
                        frame,
                        semantics),
                    RitsuLibSidecarChunkSendKind.HostBroadcast => RitsuLibSidecarHighLevelSend.TrySendAsHostBroadcast(
                        runManager,
                        RitsuLibSidecarControlOpcodes.ChunkedFrame,
                        frame,
                        semantics),
                    _ => RitsuLibSidecarHighLevelSend.TrySendAsHostToPeer(
                        runManager,
                        peerNetId!.Value,
                        RitsuLibSidecarControlOpcodes.ChunkedFrame,
                        frame,
                        semantics),
                };

                if (!sent)
                {
                    if (i == 0)
                        RitsuLibSidecarChunkOutboundRegistry.TryRemove(stream);

                    RitsuLibSidecarRepeatedWarningLog.Warn(
                        $"chunk-send-failed:peer={peerNetId?.ToString() ?? "broadcast"}:op={userOpcode}",
                        "[Sidecar] Chunked send failed; remaining frames were not sent.");
                    return;
                }

                logicalSent += frame.Length - RitsuLibSidecarChunkBinary.FixedHeaderSize;
                progress?.Report(new(i + 1, count, logicalSent, totalU));
            }
        }
    }
}

using System.Buffers;
using MegaCrit.Sts2.Core.Runs;

namespace STS2RitsuLib.Networking.Sidecar
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Request-and-reply helpers built on <see cref="RitsuLibSidecarBus.WaitForNextAsync" />.
    ///         Continuations after <c>await</c> often run on the thread pool; use
    ///         <see
    ///             cref="RitsuLibSidecarGodotMainLoopScheduling.ContinueOnGodotMainLoopAsync{T}(System.Threading.Tasks.Task{T})" />
    ///         when the follow-up must touch Godot nodes or scene-tree-only APIs.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         基于 <see cref="RitsuLibSidecarBus.WaitForNextAsync" /> 的请求及等待回复辅助方法。
    ///         <c>await</c> 之后的延续通常在线程池运行；后续操作必须访问 Godot 节点或仅限场景树的 API 时，
    ///         请使用
    ///         <see
    ///             cref="RitsuLibSidecarGodotMainLoopScheduling.ContinueOnGodotMainLoopAsync{T}(System.Threading.Tasks.Task{T})" />
    ///         。
    ///     </para>
    /// </summary>
    public static class RitsuLibSidecarRequestReply
    {
        /// <summary>
        ///     <para xml:lang="en">Default timeout (5 seconds) used when callers omit or pass a non-positive timeout.</para>
        ///     <para xml:lang="zh-CN">调用方未指定或传入非正超时值时使用的默认超时时间（5 秒）。</para>
        /// </summary>
        public static readonly TimeSpan DefaultReplyTimeout = TimeSpan.FromSeconds(5);

        /// <summary>
        ///     <para xml:lang="en">Sends a request from the client to the host and awaits one matching reply opcode.</para>
        ///     <para xml:lang="zh-CN">客户端向主机发送请求，并等待一个操作码匹配的回复。</para>
        /// </summary>
        /// <param name="runManager">
        ///     <para xml:lang="en">
        ///         Active <see cref="RunManager" />, or <see langword="null" /> to use <see cref="RunManager.Instance" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当前 <see cref="RunManager" />；为 <see langword="null" /> 时使用 <see cref="RunManager.Instance" />。
        ///     </para>
        /// </param>
        /// <param name="requestOpcode">
        ///     <para xml:lang="en">64-bit Sidecar opcode sent in the request envelope.</para>
        ///     <para xml:lang="zh-CN">请求信封中发送的 64 位 Sidecar 操作码。</para>
        /// </param>
        /// <param name="requestPayload">
        ///     <para xml:lang="en">Logical payload bytes sent in the request.</para>
        ///     <para xml:lang="zh-CN">请求中发送的逻辑载荷字节。</para>
        /// </param>
        /// <param name="replyOpcode">
        ///     <para xml:lang="en">64-bit Sidecar opcode awaited for the reply.</para>
        ///     <para xml:lang="zh-CN">等待接收的回复 64 位 Sidecar 操作码。</para>
        /// </param>
        /// <param name="timeout">
        ///     <para xml:lang="en">
        ///         Maximum time to wait for a reply; non-positive values fall back to <see cref="DefaultReplyTimeout" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         等待回复的最长时间；非正值时回退为 <see cref="DefaultReplyTimeout" />。
        ///     </para>
        /// </param>
        /// <param name="replyPredicate">
        ///     <para xml:lang="en">Optional predicate filtering candidate reply packets, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">用于筛选候选回复数据包的可选谓词，或 <see langword="null" />。</para>
        /// </param>
        /// <param name="cancellationToken">
        ///     <para xml:lang="en">Optional token used to cancel waiting for the reply.</para>
        ///     <para xml:lang="zh-CN">用于取消等待回复的可选取消令牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Task resolving to the matched reply <see cref="RitsuLibSidecarDispatchContext" />.</para>
        ///     <para xml:lang="zh-CN">完成时返回匹配回复 <see cref="RitsuLibSidecarDispatchContext" /> 的任务。</para>
        /// </returns>
        public static async Task<RitsuLibSidecarDispatchContext> SendRequestToHostAndWaitReplyAsync(
            RunManager? runManager,
            ulong requestOpcode,
            ReadOnlyMemory<byte> requestPayload,
            ulong replyOpcode,
            TimeSpan timeout = default,
            Func<RitsuLibSidecarDispatchContext, bool>? replyPredicate = null,
            CancellationToken cancellationToken = default)
        {
            RitsuLibSidecarProtocol.EnsureDefaultHandlers();
            var effectiveTimeout = timeout <= TimeSpan.Zero ? DefaultReplyTimeout : timeout;
            var wait = RitsuLibSidecarBus.WaitForNextAsync(
                replyOpcode,
                effectiveTimeout,
                replyPredicate,
                true,
                cancellationToken);
            if (!RitsuLibSidecarHighLevelSend.TrySendAsClient(
                    runManager,
                    requestOpcode,
                    requestPayload.Span,
                    RitsuLibSidecarDeliverySemantics.StableSync))
                _ = RitsuLibSidecarBus.TryFailWaitIfStillPending(
                    wait,
                    new InvalidOperationException("Sidecar request send failed (client -> host)."));

            return await wait.ConfigureAwait(false);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Client → host request/reply with an 8-byte correlation in the header extension; reply must use the same
        ///         correlation after the delivery byte (see <see cref="RitsuLibSidecarRequestCorrelation" />).
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         客户端向主机发送请求并等待回复，在标头扩展中包含 8 字节关联值；
        ///         回复必须在投递字节后使用相同的关联值（参见 <see cref="RitsuLibSidecarRequestCorrelation" />）。
        ///     </para>
        /// </summary>
        /// <param name="runManager">
        ///     <para xml:lang="en">
        ///         Active <see cref="RunManager" />, or <see langword="null" /> to use <see cref="RunManager.Instance" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当前 <see cref="RunManager" />；为 <see langword="null" /> 时使用 <see cref="RunManager.Instance" />。
        ///     </para>
        /// </param>
        /// <param name="requestOpcode">
        ///     <para xml:lang="en">64-bit Sidecar opcode sent in the request envelope.</para>
        ///     <para xml:lang="zh-CN">请求信封中发送的 64 位 Sidecar 操作码。</para>
        /// </param>
        /// <param name="requestPayload">
        ///     <para xml:lang="en">Logical payload bytes sent in the request.</para>
        ///     <para xml:lang="zh-CN">请求中发送的逻辑载荷字节。</para>
        /// </param>
        /// <param name="replyOpcode">
        ///     <para xml:lang="en">64-bit Sidecar opcode awaited for the correlated reply.</para>
        ///     <para xml:lang="zh-CN">等待接收的关联回复 64 位 Sidecar 操作码。</para>
        /// </param>
        /// <param name="timeout">
        ///     <para xml:lang="en">
        ///         Maximum time to wait for a reply; non-positive values fall back to <see cref="DefaultReplyTimeout" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         等待回复的最长时间；非正值时回退为 <see cref="DefaultReplyTimeout" />。
        ///     </para>
        /// </param>
        /// <param name="replyPredicate">
        ///     <para xml:lang="en">Optional additional predicate applied after correlation matching, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">在关联值匹配之后附加执行的可选筛选谓词，或 <see langword="null" />。</para>
        /// </param>
        /// <param name="cancellationToken">
        ///     <para xml:lang="en">Optional token used to cancel waiting for the reply.</para>
        ///     <para xml:lang="zh-CN">用于取消等待回复的可选取消令牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Task resolving to the correlated reply <see cref="RitsuLibSidecarDispatchContext" />.</para>
        ///     <para xml:lang="zh-CN">完成时返回匹配关联回复 <see cref="RitsuLibSidecarDispatchContext" /> 的任务。</para>
        /// </returns>
        public static async Task<RitsuLibSidecarDispatchContext> SendCorrelatedRequestToHostAndWaitReplyAsync(
            RunManager? runManager,
            ulong requestOpcode,
            ReadOnlyMemory<byte> requestPayload,
            ulong replyOpcode,
            TimeSpan timeout = default,
            Func<RitsuLibSidecarDispatchContext, bool>? replyPredicate = null,
            CancellationToken cancellationToken = default)
        {
            RitsuLibSidecarProtocol.EnsureDefaultHandlers();
            var correlationId = RitsuLibSidecarRequestCorrelation.AllocateCorrelationId();
            var extra = RitsuLibSidecarRequestCorrelation.PackAdditional(correlationId);
            var effectiveTimeout = timeout <= TimeSpan.Zero ? DefaultReplyTimeout : timeout;
            var wait = RitsuLibSidecarBus.WaitForNextAsync(
                replyOpcode,
                effectiveTimeout,
                ctx =>
                    RitsuLibSidecarRequestCorrelation.HeaderExtensionCorrelationEquals(ctx.Envelope.HeaderExtension,
                        correlationId)
                    && (replyPredicate?.Invoke(ctx) ?? true),
                true,
                cancellationToken);
            if (!RitsuLibSidecarHighLevelSend.TrySendAsClient(
                    runManager,
                    requestOpcode,
                    requestPayload.Span,
                    RitsuLibSidecarDeliverySemantics.StableSync,
                    additionalHeaderExtension: extra))
                _ = RitsuLibSidecarBus.TryFailWaitIfStillPending(
                    wait,
                    new InvalidOperationException("Sidecar request send failed (client -> host)."));

            return await wait.ConfigureAwait(false);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Typed client → host request/reply: encodes <paramref name="request" />, adds correlation, waits for
        ///         <paramref name="responseCodec" /> opcode, decodes the reply payload.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         类型化的客户端到主机请求及回复：编码 <paramref name="request" />，添加关联值，
        ///         等待 <paramref name="responseCodec" /> 的操作码，并解码回复载荷。
        ///     </para>
        /// </summary>
        /// <typeparam name="TRequest">
        ///     <para xml:lang="en">Typed request payload encoded by <paramref name="requestCodec" />.</para>
        ///     <para xml:lang="zh-CN">由 <paramref name="requestCodec" /> 编码的强类型请求载荷。</para>
        /// </typeparam>
        /// <typeparam name="TResponse">
        ///     <para xml:lang="en">Typed response payload decoded by <paramref name="responseCodec" />.</para>
        ///     <para xml:lang="zh-CN">由 <paramref name="responseCodec" /> 解码的强类型回复载荷。</para>
        /// </typeparam>
        /// <param name="runManager">
        ///     <para xml:lang="en">
        ///         Active <see cref="RunManager" />, or <see langword="null" /> to use <see cref="RunManager.Instance" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当前 <see cref="RunManager" />；为 <see langword="null" /> 时使用 <see cref="RunManager.Instance" />。
        ///     </para>
        /// </param>
        /// <param name="requestCodec">
        ///     <para xml:lang="en">Codec supplying the request opcode and encoding <paramref name="request" />.</para>
        ///     <para xml:lang="zh-CN">提供请求操作码并编码 <paramref name="request" /> 的编解码器。</para>
        /// </param>
        /// <param name="responseCodec">
        ///     <para xml:lang="en">Codec supplying the awaited reply opcode and decoding the reply payload.</para>
        ///     <para xml:lang="zh-CN">提供等待回复操作码并解码回复载荷的编解码器。</para>
        /// </param>
        /// <param name="request">
        ///     <para xml:lang="en">Request message instance to encode and send to the host.</para>
        ///     <para xml:lang="zh-CN">要编码并发送至主机的请求消息实例。</para>
        /// </param>
        /// <param name="timeout">
        ///     <para xml:lang="en">
        ///         Maximum time to wait for a reply; non-positive values fall back to <see cref="DefaultReplyTimeout" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         等待回复的最长时间；非正值时回退为 <see cref="DefaultReplyTimeout" />。
        ///     </para>
        /// </param>
        /// <param name="replyPredicate">
        ///     <para xml:lang="en">Optional additional predicate applied after correlation matching, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">在关联值匹配之后附加执行的可选筛选谓词，或 <see langword="null" />。</para>
        /// </param>
        /// <param name="cancellationToken">
        ///     <para xml:lang="en">Optional token used to cancel waiting for the reply.</para>
        ///     <para xml:lang="zh-CN">用于取消等待回复的可选取消令牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Task resolving to the decoded <typeparamref name="TResponse" /> reply.</para>
        ///     <para xml:lang="zh-CN">完成时返回已解码 <typeparamref name="TResponse" /> 回复的任务。</para>
        /// </returns>
        public static async Task<TResponse> SendCorrelatedRequestToHostAsync<TRequest, TResponse>(
            RunManager? runManager,
            IRitsuLibSidecarMessageCodec<TRequest> requestCodec,
            IRitsuLibSidecarMessageCodec<TResponse> responseCodec,
            TRequest request,
            TimeSpan timeout = default,
            Func<RitsuLibSidecarDispatchContext, bool>? replyPredicate = null,
            CancellationToken cancellationToken = default)
            where TRequest : notnull
            where TResponse : notnull
        {
            RitsuLibSidecarProtocol.EnsureDefaultHandlers();
            var writer = new ArrayBufferWriter<byte>();
            requestCodec.Encode(writer, request);
            var correlationId = RitsuLibSidecarRequestCorrelation.AllocateCorrelationId();
            var extra = RitsuLibSidecarRequestCorrelation.PackAdditional(correlationId);
            var effectiveTimeout = timeout <= TimeSpan.Zero ? DefaultReplyTimeout : timeout;
            var wait = RitsuLibSidecarBus.WaitForNextAsync(
                responseCodec.Opcode,
                effectiveTimeout,
                ctx =>
                    RitsuLibSidecarRequestCorrelation.HeaderExtensionCorrelationEquals(ctx.Envelope.HeaderExtension,
                        correlationId)
                    && (replyPredicate?.Invoke(ctx) ?? true),
                true,
                cancellationToken);
            if (!RitsuLibSidecarHighLevelSend.TrySendAsClient(
                    runManager,
                    requestCodec.Opcode,
                    writer.WrittenSpan,
                    RitsuLibSidecarDeliverySemantics.StableSync,
                    additionalHeaderExtension: extra))
                _ = RitsuLibSidecarBus.TryFailWaitIfStillPending(
                    wait,
                    new InvalidOperationException("Sidecar request send failed (client -> host)."));

            var ctx = await wait.ConfigureAwait(false);
            if (!responseCodec.TryDecode(ctx.Payload.Span, out var message) || message is null)
                throw new InvalidOperationException("Sidecar reply decode failed.");

            return message;
        }

        /// <summary>
        ///     <para xml:lang="en">Sends a request from the host to one peer and awaits one matching reply opcode from that peer.</para>
        ///     <para xml:lang="zh-CN">主机向一个对等端发送请求，并等待一个操作码匹配的回复。</para>
        /// </summary>
        /// <param name="runManager">
        ///     <para xml:lang="en">
        ///         Active <see cref="RunManager" />, or <see langword="null" /> to use <see cref="RunManager.Instance" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当前 <see cref="RunManager" />；为 <see langword="null" /> 时使用 <see cref="RunManager.Instance" />。
        ///     </para>
        /// </param>
        /// <param name="peerNetId">
        ///     <para xml:lang="en">Network ID of the target peer receiving the request and sending the reply.</para>
        ///     <para xml:lang="zh-CN">接收请求并发送回复的目标对等端网络 ID。</para>
        /// </param>
        /// <param name="requestOpcode">
        ///     <para xml:lang="en">64-bit Sidecar opcode sent in the request envelope.</para>
        ///     <para xml:lang="zh-CN">请求信封中发送的 64 位 Sidecar 操作码。</para>
        /// </param>
        /// <param name="requestPayload">
        ///     <para xml:lang="en">Logical payload bytes sent in the request.</para>
        ///     <para xml:lang="zh-CN">请求中发送的逻辑载荷字节。</para>
        /// </param>
        /// <param name="replyOpcode">
        ///     <para xml:lang="en">64-bit Sidecar opcode awaited for the reply.</para>
        ///     <para xml:lang="zh-CN">等待接收的回复 64 位 Sidecar 操作码。</para>
        /// </param>
        /// <param name="timeout">
        ///     <para xml:lang="en">
        ///         Maximum time to wait for a reply; non-positive values fall back to <see cref="DefaultReplyTimeout" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         等待回复的最长时间；非正值时回退为 <see cref="DefaultReplyTimeout" />。
        ///     </para>
        /// </param>
        /// <param name="replyPredicate">
        ///     <para xml:lang="en">Optional additional predicate applied after sender matching, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">在发送方匹配之后附加执行的可选筛选谓词，或 <see langword="null" />。</para>
        /// </param>
        /// <param name="cancellationToken">
        ///     <para xml:lang="en">Optional token used to cancel waiting for the reply.</para>
        ///     <para xml:lang="zh-CN">用于取消等待回复的可选取消令牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Task resolving to the matched reply <see cref="RitsuLibSidecarDispatchContext" />.</para>
        ///     <para xml:lang="zh-CN">完成时返回匹配回复 <see cref="RitsuLibSidecarDispatchContext" /> 的任务。</para>
        /// </returns>
        public static async Task<RitsuLibSidecarDispatchContext> SendRequestToPeerAndWaitReplyAsync(
            RunManager? runManager,
            ulong peerNetId,
            ulong requestOpcode,
            ReadOnlyMemory<byte> requestPayload,
            ulong replyOpcode,
            TimeSpan timeout = default,
            Func<RitsuLibSidecarDispatchContext, bool>? replyPredicate = null,
            CancellationToken cancellationToken = default)
        {
            RitsuLibSidecarProtocol.EnsureDefaultHandlers();
            var effectiveTimeout = timeout <= TimeSpan.Zero ? DefaultReplyTimeout : timeout;
            var wait = RitsuLibSidecarBus.WaitForNextAsync(
                replyOpcode,
                effectiveTimeout,
                ctx => ctx.SenderNetId == peerNetId && (replyPredicate?.Invoke(ctx) ?? true),
                true,
                cancellationToken);
            if (!RitsuLibSidecarHighLevelSend.TrySendAsHostToPeer(
                    runManager,
                    peerNetId,
                    requestOpcode,
                    requestPayload.Span,
                    RitsuLibSidecarDeliverySemantics.StableSync))
                _ = RitsuLibSidecarBus.TryFailWaitIfStillPending(
                    wait,
                    new InvalidOperationException("Sidecar request send failed (host -> peer)."));

            return await wait.ConfigureAwait(false);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Host → peer request/reply with correlation in the header extension; reply must echo the same
        ///         correlation.
        ///     </para>
        ///     <para xml:lang="zh-CN">主机向对等端发送请求并等待回复，标头扩展中包含关联值；回复必须回显相同的关联值。</para>
        /// </summary>
        /// <param name="runManager">
        ///     <para xml:lang="en">
        ///         Active <see cref="RunManager" />, or <see langword="null" /> to use <see cref="RunManager.Instance" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当前 <see cref="RunManager" />；为 <see langword="null" /> 时使用 <see cref="RunManager.Instance" />。
        ///     </para>
        /// </param>
        /// <param name="peerNetId">
        ///     <para xml:lang="en">Network ID of the target peer receiving the request and sending the reply.</para>
        ///     <para xml:lang="zh-CN">接收请求并发送回复的目标对等端网络 ID。</para>
        /// </param>
        /// <param name="requestOpcode">
        ///     <para xml:lang="en">64-bit Sidecar opcode sent in the request envelope.</para>
        ///     <para xml:lang="zh-CN">请求信封中发送的 64 位 Sidecar 操作码。</para>
        /// </param>
        /// <param name="requestPayload">
        ///     <para xml:lang="en">Logical payload bytes sent in the request.</para>
        ///     <para xml:lang="zh-CN">请求中发送的逻辑载荷字节。</para>
        /// </param>
        /// <param name="replyOpcode">
        ///     <para xml:lang="en">64-bit Sidecar opcode awaited for the correlated reply.</para>
        ///     <para xml:lang="zh-CN">等待接收的关联回复 64 位 Sidecar 操作码。</para>
        /// </param>
        /// <param name="timeout">
        ///     <para xml:lang="en">
        ///         Maximum time to wait for a reply; non-positive values fall back to <see cref="DefaultReplyTimeout" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         等待回复的最长时间；非正值时回退为 <see cref="DefaultReplyTimeout" />。
        ///     </para>
        /// </param>
        /// <param name="replyPredicate">
        ///     <para xml:lang="en">
        ///         Optional additional predicate applied after sender and correlation matching, or <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在发送方与关联值匹配之后附加执行的可选筛选谓词，或 <see langword="null" />。
        ///     </para>
        /// </param>
        /// <param name="cancellationToken">
        ///     <para xml:lang="en">Optional token used to cancel waiting for the reply.</para>
        ///     <para xml:lang="zh-CN">用于取消等待回复的可选取消令牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Task resolving to the correlated reply <see cref="RitsuLibSidecarDispatchContext" />.</para>
        ///     <para xml:lang="zh-CN">完成时返回匹配关联回复 <see cref="RitsuLibSidecarDispatchContext" /> 的任务。</para>
        /// </returns>
        public static async Task<RitsuLibSidecarDispatchContext> SendCorrelatedRequestToPeerAndWaitReplyAsync(
            RunManager? runManager,
            ulong peerNetId,
            ulong requestOpcode,
            ReadOnlyMemory<byte> requestPayload,
            ulong replyOpcode,
            TimeSpan timeout = default,
            Func<RitsuLibSidecarDispatchContext, bool>? replyPredicate = null,
            CancellationToken cancellationToken = default)
        {
            RitsuLibSidecarProtocol.EnsureDefaultHandlers();
            var correlationId = RitsuLibSidecarRequestCorrelation.AllocateCorrelationId();
            var extra = RitsuLibSidecarRequestCorrelation.PackAdditional(correlationId);
            var effectiveTimeout = timeout <= TimeSpan.Zero ? DefaultReplyTimeout : timeout;
            var wait = RitsuLibSidecarBus.WaitForNextAsync(
                replyOpcode,
                effectiveTimeout,
                ctx =>
                    ctx.SenderNetId == peerNetId
                    && RitsuLibSidecarRequestCorrelation.HeaderExtensionCorrelationEquals(ctx.Envelope.HeaderExtension,
                        correlationId)
                    && (replyPredicate?.Invoke(ctx) ?? true),
                true,
                cancellationToken);
            if (!RitsuLibSidecarHighLevelSend.TrySendAsHostToPeer(
                    runManager,
                    peerNetId,
                    requestOpcode,
                    requestPayload.Span,
                    RitsuLibSidecarDeliverySemantics.StableSync,
                    additionalHeaderExtension: extra))
                _ = RitsuLibSidecarBus.TryFailWaitIfStillPending(
                    wait,
                    new InvalidOperationException("Sidecar request send failed (host -> peer)."));

            return await wait.ConfigureAwait(false);
        }

        /// <summary>
        ///     <para xml:lang="en">Typed host → peer request/reply with correlation.</para>
        ///     <para xml:lang="zh-CN">带关联值的类型化主机到对等端请求及回复。</para>
        /// </summary>
        /// <typeparam name="TRequest">
        ///     <para xml:lang="en">Typed request payload encoded by <paramref name="requestCodec" />.</para>
        ///     <para xml:lang="zh-CN">由 <paramref name="requestCodec" /> 编码的强类型请求载荷。</para>
        /// </typeparam>
        /// <typeparam name="TResponse">
        ///     <para xml:lang="en">Typed response payload decoded by <paramref name="responseCodec" />.</para>
        ///     <para xml:lang="zh-CN">由 <paramref name="responseCodec" /> 解码的强类型回复载荷。</para>
        /// </typeparam>
        /// <param name="runManager">
        ///     <para xml:lang="en">
        ///         Active <see cref="RunManager" />, or <see langword="null" /> to use <see cref="RunManager.Instance" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当前 <see cref="RunManager" />；为 <see langword="null" /> 时使用 <see cref="RunManager.Instance" />。
        ///     </para>
        /// </param>
        /// <param name="peerNetId">
        ///     <para xml:lang="en">Network ID of the target peer receiving the request and sending the reply.</para>
        ///     <para xml:lang="zh-CN">接收请求并发送回复的目标对等端网络 ID。</para>
        /// </param>
        /// <param name="requestCodec">
        ///     <para xml:lang="en">Codec supplying the request opcode and encoding <paramref name="request" />.</para>
        ///     <para xml:lang="zh-CN">提供请求操作码并编码 <paramref name="request" /> 的编解码器。</para>
        /// </param>
        /// <param name="responseCodec">
        ///     <para xml:lang="en">Codec supplying the awaited reply opcode and decoding the reply payload.</para>
        ///     <para xml:lang="zh-CN">提供等待回复操作码并解码回复载荷的编解码器。</para>
        /// </param>
        /// <param name="request">
        ///     <para xml:lang="en">Request message instance to encode and send to the peer.</para>
        ///     <para xml:lang="zh-CN">要编码并发送至目标对等端的请求消息实例。</para>
        /// </param>
        /// <param name="timeout">
        ///     <para xml:lang="en">
        ///         Maximum time to wait for a reply; non-positive values fall back to <see cref="DefaultReplyTimeout" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         等待回复的最长时间；非正值时回退为 <see cref="DefaultReplyTimeout" />。
        ///     </para>
        /// </param>
        /// <param name="replyPredicate">
        ///     <para xml:lang="en">
        ///         Optional additional predicate applied after sender and correlation matching, or <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在发送方与关联值匹配之后附加执行的可选筛选谓词，或 <see langword="null" />。
        ///     </para>
        /// </param>
        /// <param name="cancellationToken">
        ///     <para xml:lang="en">Optional token used to cancel waiting for the reply.</para>
        ///     <para xml:lang="zh-CN">用于取消等待回复的可选取消令牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Task resolving to the decoded <typeparamref name="TResponse" /> reply.</para>
        ///     <para xml:lang="zh-CN">完成时返回已解码 <typeparamref name="TResponse" /> 回复的任务。</para>
        /// </returns>
        public static async Task<TResponse> SendCorrelatedRequestToPeerAsync<TRequest, TResponse>(
            RunManager? runManager,
            ulong peerNetId,
            IRitsuLibSidecarMessageCodec<TRequest> requestCodec,
            IRitsuLibSidecarMessageCodec<TResponse> responseCodec,
            TRequest request,
            TimeSpan timeout = default,
            Func<RitsuLibSidecarDispatchContext, bool>? replyPredicate = null,
            CancellationToken cancellationToken = default)
            where TRequest : notnull
            where TResponse : notnull
        {
            RitsuLibSidecarProtocol.EnsureDefaultHandlers();
            var writer = new ArrayBufferWriter<byte>();
            requestCodec.Encode(writer, request);
            var correlationId = RitsuLibSidecarRequestCorrelation.AllocateCorrelationId();
            var extra = RitsuLibSidecarRequestCorrelation.PackAdditional(correlationId);
            var effectiveTimeout = timeout <= TimeSpan.Zero ? DefaultReplyTimeout : timeout;
            var wait = RitsuLibSidecarBus.WaitForNextAsync(
                responseCodec.Opcode,
                effectiveTimeout,
                ctx =>
                    ctx.SenderNetId == peerNetId
                    && RitsuLibSidecarRequestCorrelation.HeaderExtensionCorrelationEquals(ctx.Envelope.HeaderExtension,
                        correlationId)
                    && (replyPredicate?.Invoke(ctx) ?? true),
                true,
                cancellationToken);
            if (!RitsuLibSidecarHighLevelSend.TrySendAsHostToPeer(
                    runManager,
                    peerNetId,
                    requestCodec.Opcode,
                    writer.WrittenSpan,
                    RitsuLibSidecarDeliverySemantics.StableSync,
                    additionalHeaderExtension: extra))
                _ = RitsuLibSidecarBus.TryFailWaitIfStillPending(
                    wait,
                    new InvalidOperationException("Sidecar request send failed (host -> peer)."));

            var ctx = await wait.ConfigureAwait(false);
            if (!responseCodec.TryDecode(ctx.Payload.Span, out var message) || message is null)
                throw new InvalidOperationException("Sidecar reply decode failed.");

            return message;
        }
    }
}

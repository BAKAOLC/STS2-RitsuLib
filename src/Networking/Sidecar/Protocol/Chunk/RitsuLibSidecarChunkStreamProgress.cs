namespace STS2RitsuLib.Networking.Sidecar
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Describes progress after an attempted segment send in a chunked Sidecar stream.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         描述 Sidecar 分块流尝试发送一个分段后的进度。
    ///     </para>
    /// </summary>
    /// <param name="SegmentIndexZeroBased">
    ///     <para xml:lang="en">Segment index reported for the latest send progress update.</para>
    ///     <para xml:lang="zh-CN">此次发送进度更新对应的分段索引。</para>
    /// </param>
    /// <param name="TotalSegments">
    ///     <para xml:lang="en">Total number of segments in the chunked stream.</para>
    ///     <para xml:lang="zh-CN">该分块流的总分段数。</para>
    /// </param>
    /// <param name="BytesSentIncludingCurrentSegment">
    ///     <para xml:lang="en">Cumulative logical payload bytes sent, including the current segment.</para>
    ///     <para xml:lang="zh-CN">包含当前分段在内的已发送逻辑载荷累计字节数。</para>
    /// </param>
    /// <param name="TotalLogicalBytes">
    ///     <para xml:lang="en">Total logical payload length of the stream in bytes.</para>
    ///     <para xml:lang="zh-CN">该分块流的逻辑载荷总字节长度。</para>
    /// </param>
    public readonly record struct RitsuLibSidecarChunkStreamSendProgress(
        int SegmentIndexZeroBased,
        int TotalSegments,
        long BytesSentIncludingCurrentSegment,
        long TotalLogicalBytes);

    /// <summary>
    ///     <para xml:lang="en">
    ///         Describes the receive-side progress of a chunked stream being reassembled.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         描述接收端重组 Sidecar 分块流的进度。
    ///     </para>
    /// </summary>
    /// <param name="SenderNetId">
    ///     <para xml:lang="en">Network identifier of the peer sending the chunked stream.</para>
    ///     <para xml:lang="zh-CN">发送该分块流的对等端网络标识符。</para>
    /// </param>
    /// <param name="StreamId">
    ///     <para xml:lang="en">Sender-scoped identifier of the chunked stream.</para>
    ///     <para xml:lang="zh-CN">发送方作用域内的分块流标识符。</para>
    /// </param>
    /// <param name="UserOpcode">
    ///     <para xml:lang="en">Logical user opcode of the reassembled message.</para>
    ///     <para xml:lang="zh-CN">重组后消息的逻辑用户操作码。</para>
    /// </param>
    /// <param name="ReceivedSegmentCount">
    ///     <para xml:lang="en">Number of distinct valid segments received so far.</para>
    ///     <para xml:lang="zh-CN">目前已接收到的有效不同分段数量。</para>
    /// </param>
    /// <param name="TotalSegments">
    ///     <para xml:lang="en">Total number of segments declared for the stream.</para>
    ///     <para xml:lang="zh-CN">流声明的总分段数。</para>
    /// </param>
    /// <param name="AccumulatedLogicalBytes">
    ///     <para xml:lang="en">Cumulative logical payload bytes received so far.</para>
    ///     <para xml:lang="zh-CN">目前已接收的逻辑载荷累计字节数。</para>
    /// </param>
    /// <param name="TotalLogicalBytes">
    ///     <para xml:lang="en">Total declared logical payload length in bytes.</para>
    ///     <para xml:lang="zh-CN">声明的逻辑载荷总字节长度。</para>
    /// </param>
    /// <param name="ReassemblyCompleted">
    ///     <para xml:lang="en">
    ///         <see langword="true" /> when all segments have arrived and reassembly is complete; otherwise,
    ///         <see langword="false" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">若所有分段均已到达且重组完成则为 <see langword="true" />；否则为 <see langword="false" />。</para>
    /// </param>
    public readonly record struct RitsuLibSidecarChunkReceiveProgress(
        ulong SenderNetId,
        ulong StreamId,
        ulong UserOpcode,
        int ReceivedSegmentCount,
        int TotalSegments,
        int AccumulatedLogicalBytes,
        int TotalLogicalBytes,
        bool ReassemblyCompleted);
}

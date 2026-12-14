using System.Buffers.Binary;
using System.IO.Hashing;

namespace STS2RitsuLib.Networking.Sidecar
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Encodes and decodes <see cref="RitsuLibSidecarControlOpcodes.ChunkedFrame" /> payloads.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         编码和解码 <see cref="RitsuLibSidecarControlOpcodes.ChunkedFrame" /> 载荷。
    ///     </para>
    /// </summary>
    public static class RitsuLibSidecarChunkBinary
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         The byte size of the fixed, big-endian frame header.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         采用大端序的固定帧头的字节数。
        ///     </para>
        /// </summary>
        public const int FixedHeaderSize = RitsuLibSidecarChunkFrameLayout.FixedHeaderSize;

        /// <summary>
        ///     <para xml:lang="en">
        ///         The default maximum segment-data size, excluding the fixed header.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         默认的分段数据大小上限，不包含固定帧头。
        ///     </para>
        /// </summary>
        public const int DefaultMaxSegmentDataBytes = 16 * RitsuLibSidecarBinaryLayout.KiB;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Writes one chunk frame and returns the total number of bytes written. The segment may not exceed
        ///         <see cref="ushort.MaxValue" /> bytes, because its encoded length is 16-bit.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         写入一个分块帧，并返回写入的总字节数。由于编码后的长度为 16 位，分段不得超过
        ///         <see cref="ushort.MaxValue" /> 字节。
        ///     </para>
        /// </summary>
        /// <param name="destination">
        ///     <para xml:lang="en">
        ///         Destination buffer with at least <see cref="FixedHeaderSize" /> plus the segment length bytes
        ///         available.
        ///     </para>
        ///     <para xml:lang="zh-CN">可用长度至少为 <see cref="FixedHeaderSize" /> 加上分段长度的目标缓冲区。</para>
        /// </param>
        /// <param name="userOpcode">
        ///     <para xml:lang="en">Logical user opcode of the reassembled message.</para>
        ///     <para xml:lang="zh-CN">重组后消息的逻辑用户操作码。</para>
        /// </param>
        /// <param name="streamId">
        ///     <para xml:lang="en">Sender-scoped identifier of the chunked stream.</para>
        ///     <para xml:lang="zh-CN">发送方作用域内的分块流标识符。</para>
        /// </param>
        /// <param name="index">
        ///     <para xml:lang="en">Zero-based index of this segment within the stream.</para>
        ///     <para xml:lang="zh-CN">此分段在流中的零基索引。</para>
        /// </param>
        /// <param name="count">
        ///     <para xml:lang="en">Total number of segments in the stream.</para>
        ///     <para xml:lang="zh-CN">该分块流的总分段数。</para>
        /// </param>
        /// <param name="totalPayloadSize">
        ///     <para xml:lang="en">Total logical payload length in bytes across all segments.</para>
        ///     <para xml:lang="zh-CN">所有分段合并后的逻辑载荷总字节长度。</para>
        /// </param>
        /// <param name="segment">
        ///     <para xml:lang="en">Segment payload bytes to encode and protect with a CRC-32 checksum.</para>
        ///     <para xml:lang="zh-CN">要编码并附加 CRC-32 校验和的分段载荷字节。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Total number of bytes written to <paramref name="destination" />.</para>
        ///     <para xml:lang="zh-CN">写入 <paramref name="destination" /> 的总字节数。</para>
        /// </returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en"><paramref name="segment" /> exceeds <see cref="ushort.MaxValue" /> bytes.</para>
        ///     <para xml:lang="zh-CN"><paramref name="segment" /> 超过 <see cref="ushort.MaxValue" /> 字节。</para>
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en"><paramref name="destination" /> is too small to hold the header and segment.</para>
        ///     <para xml:lang="zh-CN"><paramref name="destination" /> 容量不足以容纳帧头和分段数据。</para>
        /// </exception>
        public static int WriteFrame(
            Span<byte> destination,
            ulong userOpcode,
            ulong streamId,
            uint index,
            uint count,
            uint totalPayloadSize,
            ReadOnlySpan<byte> segment)
        {
            if (segment.Length > ushort.MaxValue)
                throw new ArgumentOutOfRangeException(
                    nameof(segment),
                    segment.Length,
                    $"A chunk segment cannot exceed {ushort.MaxValue} bytes.");

            if (destination.Length < FixedHeaderSize + segment.Length)
                throw new ArgumentException("Buffer too small", nameof(destination));

            var crc = Crc32.HashToUInt32(segment);

            BinaryPrimitives.WriteUInt64BigEndian(
                destination.Slice(RitsuLibSidecarChunkFrameLayout.UserOpcodeOffset,
                    RitsuLibSidecarBinaryLayout.U64Size),
                userOpcode);
            BinaryPrimitives.WriteUInt64BigEndian(
                destination.Slice(RitsuLibSidecarChunkFrameLayout.StreamIdOffset, RitsuLibSidecarBinaryLayout.U64Size),
                streamId);
            BinaryPrimitives.WriteUInt32BigEndian(
                destination.Slice(RitsuLibSidecarChunkFrameLayout.SegmentIndexOffset,
                    RitsuLibSidecarBinaryLayout.U32Size),
                index);
            BinaryPrimitives.WriteUInt32BigEndian(
                destination.Slice(RitsuLibSidecarChunkFrameLayout.SegmentCountOffset,
                    RitsuLibSidecarBinaryLayout.U32Size),
                count);
            BinaryPrimitives.WriteUInt32BigEndian(
                destination.Slice(RitsuLibSidecarChunkFrameLayout.TotalPayloadSizeOffset,
                    RitsuLibSidecarBinaryLayout.U32Size),
                totalPayloadSize);
            BinaryPrimitives.WriteUInt16BigEndian(
                destination.Slice(RitsuLibSidecarChunkFrameLayout.SegmentLengthOffset,
                    RitsuLibSidecarBinaryLayout.U16Size),
                (ushort)segment.Length);
            BinaryPrimitives.WriteUInt32BigEndian(
                destination.Slice(RitsuLibSidecarChunkFrameLayout.SegmentCrc32Offset,
                    RitsuLibSidecarBinaryLayout.U32Size),
                crc);
            segment.CopyTo(destination[FixedHeaderSize..]);
            return FixedHeaderSize + segment.Length;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Reads one chunk frame from a complete <see cref="RitsuLibSidecarControlOpcodes.ChunkedFrame" />
        ///         message body.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         从完整的 <see cref="RitsuLibSidecarControlOpcodes.ChunkedFrame" /> 消息体中读取一个分块帧。
        ///     </para>
        /// </summary>
        /// <param name="source">
        ///     <para xml:lang="en">Encoded chunk-frame bytes to decode.</para>
        ///     <para xml:lang="zh-CN">要解码的分块帧字节数据。</para>
        /// </param>
        /// <param name="userOpcode">
        ///     <para xml:lang="en">When this method returns, receives the logical user opcode of the stream.</para>
        ///     <para xml:lang="zh-CN">此方法返回时，输出该分块流的逻辑用户操作码。</para>
        /// </param>
        /// <param name="streamId">
        ///     <para xml:lang="en">When this method returns, receives the sender-scoped stream identifier.</para>
        ///     <para xml:lang="zh-CN">此方法返回时，输出发送方作用域内的流标识符。</para>
        /// </param>
        /// <param name="index">
        ///     <para xml:lang="en">When this method returns, receives the zero-based segment index.</para>
        ///     <para xml:lang="zh-CN">此方法返回时，输出零基分段索引。</para>
        /// </param>
        /// <param name="count">
        ///     <para xml:lang="en">When this method returns, receives the total number of segments in the stream.</para>
        ///     <para xml:lang="zh-CN">此方法返回时，输出流中的总分段数。</para>
        /// </param>
        /// <param name="totalPayloadSize">
        ///     <para xml:lang="en">When this method returns, receives the declared total logical payload length in bytes.</para>
        ///     <para xml:lang="zh-CN">此方法返回时，输出声明的逻辑载荷总字节长度。</para>
        /// </param>
        /// <param name="segmentCrc32">
        ///     <para xml:lang="en">When this method returns, receives the CRC-32 checksum encoded for the segment.</para>
        ///     <para xml:lang="zh-CN">此方法返回时，输出帧头中记录的分段 CRC-32 校验和。</para>
        /// </param>
        /// <param name="segment">
        ///     <para xml:lang="en">When this method returns, receives a slice referencing the segment payload bytes.</para>
        ///     <para xml:lang="zh-CN">此方法返回时，输出指向分段载荷字节的切片。</para>
        /// </param>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en"><paramref name="source" /> is shorter than the fixed header or the declared segment length.</para>
        ///     <para xml:lang="zh-CN"><paramref name="source" /> 短于固定帧头长度或声明的分段长度。</para>
        /// </exception>
        public static void ReadFrame(
            ReadOnlySpan<byte> source,
            out ulong userOpcode,
            out ulong streamId,
            out uint index,
            out uint count,
            out uint totalPayloadSize,
            out uint segmentCrc32,
            out ReadOnlySpan<byte> segment)
        {
            if (source.Length < FixedHeaderSize)
                throw new ArgumentException("Buffer too small", nameof(source));

            userOpcode = BinaryPrimitives.ReadUInt64BigEndian(
                source.Slice(RitsuLibSidecarChunkFrameLayout.UserOpcodeOffset, RitsuLibSidecarBinaryLayout.U64Size));
            streamId = BinaryPrimitives.ReadUInt64BigEndian(
                source.Slice(RitsuLibSidecarChunkFrameLayout.StreamIdOffset, RitsuLibSidecarBinaryLayout.U64Size));
            index = BinaryPrimitives.ReadUInt32BigEndian(
                source.Slice(RitsuLibSidecarChunkFrameLayout.SegmentIndexOffset, RitsuLibSidecarBinaryLayout.U32Size));
            count = BinaryPrimitives.ReadUInt32BigEndian(
                source.Slice(RitsuLibSidecarChunkFrameLayout.SegmentCountOffset, RitsuLibSidecarBinaryLayout.U32Size));
            totalPayloadSize = BinaryPrimitives.ReadUInt32BigEndian(
                source.Slice(RitsuLibSidecarChunkFrameLayout.TotalPayloadSizeOffset,
                    RitsuLibSidecarBinaryLayout.U32Size));
            var len = BinaryPrimitives.ReadUInt16BigEndian(
                source.Slice(RitsuLibSidecarChunkFrameLayout.SegmentLengthOffset, RitsuLibSidecarBinaryLayout.U16Size));
            segmentCrc32 = BinaryPrimitives.ReadUInt32BigEndian(
                source.Slice(RitsuLibSidecarChunkFrameLayout.SegmentCrc32Offset, RitsuLibSidecarBinaryLayout.U32Size));
            if (source.Length < FixedHeaderSize + len)
                throw new ArgumentException("Truncated segment", nameof(source));

            segment = source.Slice(FixedHeaderSize, len);
        }
    }
}

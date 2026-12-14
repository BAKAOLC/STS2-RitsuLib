using System.Buffers;
using System.Buffers.Binary;

namespace STS2RitsuLib.Networking.Sidecar
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Encodes an optional 8-byte big-endian correlation ID immediately after the delivery tag in a header
    ///         extension. Optional trailing bytes follow the correlation ID.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在标头扩展的投递标签之后编解码可选的 8 字节大端序关联 ID；其他可选字节位于关联 ID 之后。
    ///     </para>
    /// </summary>
    public static class RitsuLibSidecarRequestCorrelation
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         The size of the correlation ID in the extension.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         扩展中关联 ID 的大小。
        ///     </para>
        /// </summary>
        public const int BigEndianU64Bytes = RitsuLibSidecarBinaryLayout.U64Size;

        /// <summary>
        ///     <para xml:lang="en">
        ///         The minimum complete header-extension length required to read a correlation ID.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         读取关联 ID 所需的完整标头扩展最小长度。
        ///     </para>
        /// </summary>
        public const int MinHeaderExtensionBytesWithCorrelation =
            RitsuLibSidecarBinaryLayout.ByteSize + BigEndianU64Bytes;

        private static long _nextCorrelation;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Allocates a process-local, monotonically increasing correlation ID for request/reply matching.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为请求与回复的匹配分配一个进程内单调递增的关联 ID。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A newly allocated nonzero correlation identifier unique within the current process.</para>
        ///     <para xml:lang="zh-CN">在当前进程内唯一的新分配非零关联标识符。</para>
        /// </returns>
        public static ulong AllocateCorrelationId()
        {
            return (ulong)Interlocked.Increment(ref _nextCorrelation);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Writes <paramref name="correlationId" /> in big-endian order to the first 8 bytes of
        ///         <paramref name="destination" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <paramref name="correlationId" /> 以大端序写入 <paramref name="destination" /> 的前 8 字节。
        ///     </para>
        /// </summary>
        /// <param name="destination">
        ///     <para xml:lang="en">
        ///         Destination buffer with at least <see cref="BigEndianU64Bytes" /> bytes available.
        ///     </para>
        ///     <para xml:lang="zh-CN">可用长度至少为 <see cref="BigEndianU64Bytes" /> 字节的目标缓冲区。</para>
        /// </param>
        /// <param name="correlationId">
        ///     <para xml:lang="en">The 64-bit correlation identifier to encode.</para>
        ///     <para xml:lang="zh-CN">要编码的 64 位关联标识符。</para>
        /// </param>
        public static void WriteCorrelationBigEndian(Span<byte> destination, ulong correlationId)
        {
            BinaryPrimitives.WriteUInt64BigEndian(destination, correlationId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Builds additional header-extension bytes for <see cref="RitsuLibSidecarHighLevelSend" />: an
        ///         8-byte big-endian correlation ID followed by <paramref name="tailAfterCorrelation" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see cref="RitsuLibSidecarHighLevelSend" /> 构建附加标头扩展：先写入 8 字节大端序关联 ID，
        ///         再写入 <paramref name="tailAfterCorrelation" />。
        ///     </para>
        /// </summary>
        /// <param name="correlationId">
        ///     <para xml:lang="en">The 64-bit correlation identifier to place at the start of the additional extension.</para>
        ///     <para xml:lang="zh-CN">写入附加标头扩展起始位置的 64 位关联标识符。</para>
        /// </param>
        /// <param name="tailAfterCorrelation">
        ///     <para xml:lang="en">Optional extra extension bytes to append immediately after the correlation ID.</para>
        ///     <para xml:lang="zh-CN">紧随关联 ID 之后追加的可选附加扩展字节。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A newly allocated byte array containing the big-endian correlation ID followed by
        ///         <paramref name="tailAfterCorrelation" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">包含大端序关联 ID 及 <paramref name="tailAfterCorrelation" /> 的新字节数组。</para>
        /// </returns>
        public static byte[] PackAdditional(ulong correlationId, ReadOnlySpan<byte> tailAfterCorrelation = default)
        {
            var buf = new byte[BigEndianU64Bytes + tailAfterCorrelation.Length];
            WriteCorrelationBigEndian(buf.AsSpan(0, BigEndianU64Bytes), correlationId);
            tailAfterCorrelation.CopyTo(buf.AsSpan(BigEndianU64Bytes));
            return buf;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Appends a big-endian correlation ID and trailing bytes to <paramref name="writer" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         向 <paramref name="writer" /> 追加大端序关联 ID 和尾随字节。
        ///     </para>
        /// </summary>
        /// <param name="correlationId">
        ///     <para xml:lang="en">The 64-bit correlation identifier to write.</para>
        ///     <para xml:lang="zh-CN">要写入的 64 位关联标识符。</para>
        /// </param>
        /// <param name="tailAfterCorrelation">
        ///     <para xml:lang="en">Optional trailing extension bytes to copy after the correlation ID.</para>
        ///     <para xml:lang="zh-CN">紧随关联 ID 之后复制的可选尾随扩展字节。</para>
        /// </param>
        /// <param name="writer">
        ///     <para xml:lang="en">The buffer writer receiving the encoded bytes.</para>
        ///     <para xml:lang="zh-CN">接收编码字节的缓冲区写入器。</para>
        /// </param>
        public static void PackAdditionalTo(ulong correlationId, ReadOnlySpan<byte> tailAfterCorrelation,
            IBufferWriter<byte> writer)
        {
            var span = writer.GetSpan(BigEndianU64Bytes + tailAfterCorrelation.Length);
            WriteCorrelationBigEndian(span, correlationId);
            tailAfterCorrelation.CopyTo(span[BigEndianU64Bytes..]);
            writer.Advance(BigEndianU64Bytes + tailAfterCorrelation.Length);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Reads the correlation ID from a complete header extension whose first byte is the delivery tag.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         从以投递标签为首字节的完整标头扩展中读取关联 ID。
        ///     </para>
        /// </summary>
        /// <param name="fullHeaderExtension">
        ///     <para xml:lang="en">The complete envelope header-extension buffer, starting with the delivery tag byte.</para>
        ///     <para xml:lang="zh-CN">以投递标签字节开头的完整信封标头扩展缓冲区。</para>
        /// </param>
        /// <param name="correlationId">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the decoded correlation ID; otherwise,
        ///         receives <c>0</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         此方法返回 <see langword="true" /> 时输出解码后的关联 ID；否则输出 <c>0</c>。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when <paramref name="fullHeaderExtension" /> is long enough to contain a
        ///         correlation ID; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="fullHeaderExtension" /> 长度足以包含关联 ID 时返回 <see langword="true" />；否则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TryReadCorrelation(ReadOnlyMemory<byte> fullHeaderExtension, out ulong correlationId)
        {
            correlationId = 0;
            if (fullHeaderExtension.Length < MinHeaderExtensionBytesWithCorrelation)
                return false;

            correlationId = BinaryPrimitives.ReadUInt64BigEndian(
                fullHeaderExtension.Span.Slice(
                    RitsuLibSidecarEnvelopeLayout.CorrelationOffsetInExtension,
                    BigEndianU64Bytes));
            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns <see langword="true" /> when the header extension contains
        ///         <paramref name="expected" /> as its correlation ID.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当标头扩展包含关联 ID <paramref name="expected" /> 时返回 <see langword="true" />。
        ///     </para>
        /// </summary>
        /// <param name="fullHeaderExtension">
        ///     <para xml:lang="en">The complete envelope header-extension buffer, starting with the delivery tag byte.</para>
        ///     <para xml:lang="zh-CN">以投递标签字节开头的完整信封标头扩展缓冲区。</para>
        /// </param>
        /// <param name="expected">
        ///     <para xml:lang="en">The expected 64-bit correlation identifier to match.</para>
        ///     <para xml:lang="zh-CN">要匹配的预期 64 位关联标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a correlation ID is present and equals <paramref name="expected" />;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若标头扩展包含关联 ID 且等于 <paramref name="expected" /> 则返回 <see langword="true" />；否则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool HeaderExtensionCorrelationEquals(ReadOnlyMemory<byte> fullHeaderExtension, ulong expected)
        {
            return TryReadCorrelation(fullHeaderExtension, out var c) && c == expected;
        }
    }
}

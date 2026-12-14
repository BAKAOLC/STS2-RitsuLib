using System.Buffers.Binary;

namespace STS2RitsuLib.Networking.Sidecar
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides the fixed wire-format constants for RitsuLib multiplayer sidecar envelopes.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供 RitsuLib 多人 sidecar 信封所使用的固定线路格式常量。
    ///     </para>
    /// </summary>
    public static class RitsuLibSidecarWire
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         The recommended ENet or Steam channel for reliable sidecar traffic.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可靠 sidecar 流量使用的推荐 ENet 或 Steam 通道。
        ///     </para>
        /// </summary>
        public const int RecommendedReliableChannel = 48;

        /// <summary>
        ///     <para xml:lang="en">
        ///         The recommended ENet or Steam channel for best-effort sidecar traffic.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尽力而为的 sidecar 流量使用的推荐 ENet 或 Steam 通道。
        ///     </para>
        /// </summary>
        public const int RecommendedUnreliableChannel = 49;

        /// <summary>
        ///     <para xml:lang="en">
        ///         The recommended ENet channel for reliable bulk Sidecar streams. Backends without independent channels
        ///         may map it to their reliable transport while retaining RitsuLib's bulk scheduling limits.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可靠 Sidecar 批量流使用的推荐 ENet 通道。不支持独立通道的后端可以映射到其可靠传输，同时保留
        ///         RitsuLib 的批量调度限制。
        ///     </para>
        /// </summary>
        public const int RecommendedBulkChannel = 50;

        /// <summary>
        ///     <para xml:lang="en">
        ///         The wire-format version written by the current library.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当前库写入的线路格式版本。
        ///     </para>
        /// </summary>
        public const ushort CurrentWireFormatVersion = 2;

        /// <summary>
        ///     <para xml:lang="en">
        ///         The highest wire-format version accepted by this library.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当前库接受的最高线路格式版本。
        ///     </para>
        /// </summary>
        public const ushort SupportedWireFormatVersionMax = 2;

        /// <summary>
        ///     <para xml:lang="en">
        ///         The maximum logical payload size, in bytes, after optional decompression.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选解压后的最大逻辑载荷字节数。
        ///     </para>
        /// </summary>
        public const uint MaxPayloadBytes = 4 * RitsuLibSidecarBinaryLayout.MiB;

        /// <summary>
        ///     <para xml:lang="en">
        ///         The maximum header-extension length, in bytes.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         标头扩展的最大字节长度。
        ///     </para>
        /// </summary>
        public const uint MaxHeaderExtensionBytes = 64 * RitsuLibSidecarBinaryLayout.KiB;

        /// <summary>
        ///     <para xml:lang="en">
        ///         The byte length of <see cref="Magic" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <see cref="Magic" /> 的字节长度。
        ///     </para>
        /// </summary>
        public static int MagicLength => Magic.Length;

        /// <summary>
        ///     <para xml:lang="en">
        ///         The minimum encoded envelope size, in bytes, excluding extension and payload bytes.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         不含标头扩展和载荷字节的最小信封编码字节数。
        ///     </para>
        /// </summary>
        public static int MinEnvelopeSize => MagicLength +
                                             RitsuLibSidecarBinaryLayout.U16Size +
                                             RitsuLibSidecarBinaryLayout.U32Size +
                                             RitsuLibSidecarBinaryLayout.U64Size +
                                             RitsuLibSidecarBinaryLayout.U32Size +
                                             RitsuLibSidecarBinaryLayout.U32Size;

        /// <summary>
        ///     <para xml:lang="en">
        ///         The <c>"STS2RitsuLib"u8</c> packet prefix identifying a sidecar envelope.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         用于标识 sidecar 信封的 <c>"STS2RitsuLib"u8</c> 数据包前缀。
        ///     </para>
        /// </summary>
        public static ReadOnlySpan<byte> Magic => "STS2RitsuLib"u8;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Determines whether <paramref name="packet" /> begins with <see cref="Magic" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         判断 <paramref name="packet" /> 是否以 <see cref="Magic" /> 开头。
        ///     </para>
        /// </summary>
        /// <param name="packet">
        ///     <para xml:lang="en">Raw packet bytes to inspect.</para>
        ///     <para xml:lang="zh-CN">要检查的原始数据包字节。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when <paramref name="packet" /> starts with <see cref="Magic" />; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="packet" /> 以 <see cref="Magic" /> 开头时为 <see langword="true" />；否则为
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool MatchesMagic(ReadOnlySpan<byte> packet)
        {
            return packet.Length >= MagicLength && packet[..MagicLength].SequenceEqual(Magic);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Tries to read the 64-bit opcode from a sufficiently long sidecar envelope prefix without validating
        ///         the complete envelope.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尝试从长度足够的 sidecar 信封前缀读取 64 位操作码，但不验证完整信封。
        ///     </para>
        /// </summary>
        /// <param name="packet">
        ///     <para xml:lang="en">Raw packet bytes starting at the envelope header.</para>
        ///     <para xml:lang="zh-CN">从信封标头开始的原始数据包字节。</para>
        /// </param>
        /// <param name="opcode">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, contains the big-endian 64-bit opcode read from the
        ///         header; otherwise, <c>0</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         此方法返回 <see langword="true" /> 时包含从标头读取的大端序 64 位操作码；否则为 <c>0</c>。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="packet" /> begins with <see cref="Magic" /> and contains
        ///         the opcode field; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         如果 <paramref name="packet" /> 以 <see cref="Magic" /> 开头且包含操作码字段，则为
        ///         <see langword="true" />；否则为 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TryPeekOpcode(ReadOnlySpan<byte> packet, out ulong opcode)
        {
            opcode = 0;
            if (packet.Length < MagicLength +
                RitsuLibSidecarBinaryLayout.U16Size +
                RitsuLibSidecarBinaryLayout.U32Size +
                RitsuLibSidecarBinaryLayout.U64Size || !MatchesMagic(packet))
                return false;

            opcode = BinaryPrimitives.ReadUInt64BigEndian(
                packet.Slice(RitsuLibSidecarEnvelopeLayout.OpcodeOffset, RitsuLibSidecarEnvelopeLayout.OpcodeSize));
            return true;
        }
    }
}

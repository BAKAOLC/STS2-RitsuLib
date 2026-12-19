using System.Buffers.Binary;
using System.Globalization;
using System.IO.Hashing;
using System.Text;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Networking.StateDivergence;

namespace STS2RitsuLib.Networking.Checksums
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Deterministic, bounded key-value writer for custom multiplayer checksum contributions.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         用于自定义联机校验和贡献项的确定性有界键值写入器。
    ///     </para>
    /// </summary>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         Keys are case-sensitive, unique per contribution, and sorted ordinally before hashing so write order
    ///         does not affect the resulting digest. Floating-point values are intentionally excluded. Do not retain or
    ///         use a writer instance after the callback returns or from another thread.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         键区分大小写、在同一贡献项内唯一，并在计算摘要前按序数排序，因此写入顺序不会影响最终摘要。
    ///         本写入器有意不提供浮点类型写入。回调返回后或跨线程时不得继续保留或使用写入器实例。
    ///     </para>
    /// </remarks>
    public sealed class NetChecksumWriter
    {
        internal const int MaxDiagnosticFieldsPerContribution = 64;
        internal const int MaxDiagnosticValueChars = 128;
        internal const int MaxDiagnosticPreviewChars = 96;
        internal const int MaxDiagnosticHexPreviewBytes = 24;
        internal const int MaxTotalDiagnosticChars = 16384;

        private const byte NormalContributionStatusTag = 0x00;
        private const byte FaultContributionStatusTag = 0x01;

        private static readonly Encoding StrictUtf8 = new UTF8Encoding(false, true);

        private readonly NetChecksumContext _context;
        private readonly int _ownerThreadId;
        private readonly List<StagedField> _fields = [];
        private readonly HashSet<string> _keys = new(StringComparer.Ordinal);
        private bool _isActive = true;
        private int _stagedPayloadBytes;

        internal NetChecksumWriter(NetChecksumContext context)
        {
            _context = context;
            _ownerThreadId = Environment.CurrentManagedThreadId;
        }

        internal NetChecksumFaultKind LastFaultKind { get; private set; } = NetChecksumFaultKind.None;

        internal void Deactivate()
        {
            _isActive = false;
        }

        /// <summary>
        ///     <para xml:lang="en">Writes a deterministic boolean field.</para>
        ///     <para xml:lang="zh-CN">写入一个确定性布尔字段。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Unique field key within this contribution (up to 128 UTF-8 bytes).</para>
        ///     <para xml:lang="zh-CN">此贡献项内唯一的字段键（最多 128 字节 UTF-8）。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">Boolean value to include in the checksum.</para>
        ///     <para xml:lang="zh-CN">要纳入校验和的布尔值。</para>
        /// </param>
        public void WriteBoolean(string key, bool value)
        {
            EnsureWritable();
            var keyBytes = ValidateAndReserveKey(key, sizeof(byte));
            _fields.Add(new(
                key,
                keyBytes,
                FieldKind.Boolean,
                [value ? (byte)1 : (byte)0],
                value ? "true" : "false",
                false,
                null));
        }

        /// <summary>
        ///     <para xml:lang="en">Writes a deterministic 32-bit signed integer field.</para>
        ///     <para xml:lang="zh-CN">写入一个确定性 32 位有符号整数字段。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Unique field key within this contribution (up to 128 UTF-8 bytes).</para>
        ///     <para xml:lang="zh-CN">此贡献项内唯一的字段键（最多 128 字节 UTF-8）。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">32-bit signed integer value to include in the checksum.</para>
        ///     <para xml:lang="zh-CN">要纳入校验和的 32 位有符号整数值。</para>
        /// </param>
        public void WriteInt32(string key, int value)
        {
            EnsureWritable();
            var keyBytes = ValidateAndReserveKey(key, sizeof(int));
            var bytes = new byte[sizeof(int)];
            BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
            _fields.Add(new(
                key,
                keyBytes,
                FieldKind.Int32,
                bytes,
                value.ToString(CultureInfo.InvariantCulture),
                false,
                null));
        }

        /// <summary>
        ///     <para xml:lang="en">Writes a deterministic 32-bit unsigned integer field.</para>
        ///     <para xml:lang="zh-CN">写入一个确定性 32 位无符号整数字段。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Unique field key within this contribution (up to 128 UTF-8 bytes).</para>
        ///     <para xml:lang="zh-CN">此贡献项内唯一的字段键（最多 128 字节 UTF-8）。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">32-bit unsigned integer value to include in the checksum.</para>
        ///     <para xml:lang="zh-CN">要纳入校验和的 32 位无符号整数值。</para>
        /// </param>
        public void WriteUInt32(string key, uint value)
        {
            EnsureWritable();
            var keyBytes = ValidateAndReserveKey(key, sizeof(uint));
            var bytes = new byte[sizeof(uint)];
            BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
            _fields.Add(new(
                key,
                keyBytes,
                FieldKind.UInt32,
                bytes,
                value.ToString(CultureInfo.InvariantCulture),
                false,
                null));
        }

        /// <summary>
        ///     <para xml:lang="en">Writes a deterministic 64-bit signed integer field.</para>
        ///     <para xml:lang="zh-CN">写入一个确定性 64 位有符号整数字段。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Unique field key within this contribution (up to 128 UTF-8 bytes).</para>
        ///     <para xml:lang="zh-CN">此贡献项内唯一的字段键（最多 128 字节 UTF-8）。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">64-bit signed integer value to include in the checksum.</para>
        ///     <para xml:lang="zh-CN">要纳入校验和的 64 位有符号整数值。</para>
        /// </param>
        public void WriteInt64(string key, long value)
        {
            EnsureWritable();
            var keyBytes = ValidateAndReserveKey(key, sizeof(long));
            var bytes = new byte[sizeof(long)];
            BinaryPrimitives.WriteInt64LittleEndian(bytes, value);
            _fields.Add(new(
                key,
                keyBytes,
                FieldKind.Int64,
                bytes,
                value.ToString(CultureInfo.InvariantCulture),
                false,
                null));
        }

        /// <summary>
        ///     <para xml:lang="en">Writes a deterministic 64-bit unsigned integer field.</para>
        ///     <para xml:lang="zh-CN">写入一个确定性 64 位无符号整数字段。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Unique field key within this contribution (up to 128 UTF-8 bytes).</para>
        ///     <para xml:lang="zh-CN">此贡献项内唯一的字段键（最多 128 字节 UTF-8）。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">64-bit unsigned integer value to include in the checksum.</para>
        ///     <para xml:lang="zh-CN">要纳入校验和的 64 位无符号整数值。</para>
        /// </param>
        public void WriteUInt64(string key, ulong value)
        {
            EnsureWritable();
            var keyBytes = ValidateAndReserveKey(key, sizeof(ulong));
            var bytes = new byte[sizeof(ulong)];
            BinaryPrimitives.WriteUInt64LittleEndian(bytes, value);
            _fields.Add(new(
                key,
                keyBytes,
                FieldKind.UInt64,
                bytes,
                null,
                false,
                value));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Writes a deterministic UTF-8 string field (distinguishing <see langword="null" /> from an empty
        ///         string).
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         写入一个确定性 UTF-8 字符串字段（区分 <see langword="null" /> 与空字符串）。
        ///     </para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Unique field key within this contribution (up to 128 UTF-8 bytes).</para>
        ///     <para xml:lang="zh-CN">此贡献项内唯一的字段键（最多 128 字节 UTF-8）。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">String value (up to 1024 UTF-8 bytes), or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">字符串值（最多 1024 字节 UTF-8），或 <see langword="null" />。</para>
        /// </param>
        /// <param name="includeValueInDiagnostics">
        ///     <para xml:lang="en">
        ///         When <see langword="false" /> (default), divergence diagnostics include only the byte length and
        ///         digest. When <see langword="true" />, a bounded, sanitized preview is also included.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="false" />（默认）时，分歧诊断仅记录字节长度与摘要；为 <see langword="true" /> 时，还会附带经过脱敏与长度限制的预览文本。
        ///     </para>
        /// </param>
        public void WriteString(string key, string? value, bool includeValueInDiagnostics = false)
        {
            EnsureWritable();
            if (value == null)
            {
                var nullKeyBytes = ValidateAndReserveKey(key, 0);
                _fields.Add(new(key, nullKeyBytes, FieldKind.NullString, [], "<null>", false, null));
                return;
            }

            byte[] utf8;
            try
            {
                utf8 = StrictUtf8.GetBytes(value);
            }
            catch (EncoderFallbackException ex)
            {
                LastFaultKind = NetChecksumFaultKind.InvalidArgument;
                throw new ArgumentException("String value must be valid UTF-16 text.", nameof(value), ex);
            }

            if (utf8.Length > RitsuLibNetChecksums.MaxStringBytes)
            {
                LastFaultKind = NetChecksumFaultKind.LimitExceeded;
                throw new ArgumentOutOfRangeException(
                    nameof(value),
                    utf8.Length,
                    $"String value exceeds {RitsuLibNetChecksums.MaxStringBytes} UTF-8 bytes.");
            }

            var keyBytes = ValidateAndReserveKey(key, sizeof(int) + utf8.Length);
            _fields.Add(new(
                key,
                keyBytes,
                FieldKind.String,
                utf8,
                includeValueInDiagnostics ? value : null,
                includeValueInDiagnostics,
                null));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Writes a deterministic <see cref="ModelId" /> field using its category and entry names.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用类别名与条目名写入一个确定性 <see cref="ModelId" /> 字段。
        ///     </para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Unique field key within this contribution (up to 128 UTF-8 bytes).</para>
        ///     <para xml:lang="zh-CN">此贡献项内唯一的字段键（最多 128 字节 UTF-8）。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">Model ID to include, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">要纳入的模型 ID，或 <see langword="null" />。</para>
        /// </param>
        public void WriteModelId(string key, ModelId? value)
        {
            EnsureWritable();
            if (value == null)
            {
                var nullKeyBytes = ValidateAndReserveKey(key, 0);
                _fields.Add(new(key, nullKeyBytes, FieldKind.NullModelId, [], "<null>", false, null));
                return;
            }

            byte[] categoryBytes;
            byte[] entryBytes;
            try
            {
                categoryBytes = StrictUtf8.GetBytes(value.Category ?? string.Empty);
                entryBytes = StrictUtf8.GetBytes(value.Entry ?? string.Empty);
            }
            catch (EncoderFallbackException ex)
            {
                LastFaultKind = NetChecksumFaultKind.InvalidArgument;
                throw new ArgumentException("ModelId must contain valid UTF-16 text.", nameof(value), ex);
            }

            if (categoryBytes.Length > RitsuLibNetChecksums.MaxIdentifierBytes ||
                entryBytes.Length > RitsuLibNetChecksums.MaxIdentifierBytes)
            {
                LastFaultKind = NetChecksumFaultKind.LimitExceeded;
                throw new ArgumentOutOfRangeException(
                    nameof(value),
                    $"ModelId category and entry must each not exceed {RitsuLibNetChecksums.MaxIdentifierBytes} UTF-8 bytes.");
            }

            var encoded = new byte[sizeof(int) + categoryBytes.Length + sizeof(int) + entryBytes.Length];
            var offset = 0;
            BinaryPrimitives.WriteInt32LittleEndian(encoded.AsSpan(offset, sizeof(int)), categoryBytes.Length);
            offset += sizeof(int);
            categoryBytes.CopyTo(encoded.AsSpan(offset));
            offset += categoryBytes.Length;
            BinaryPrimitives.WriteInt32LittleEndian(encoded.AsSpan(offset, sizeof(int)), entryBytes.Length);
            offset += sizeof(int);
            entryBytes.CopyTo(encoded.AsSpan(offset));

            var keyBytes = ValidateAndReserveKey(key, encoded.Length);
            var display = $"{value.Category}.{value.Entry}";
            _fields.Add(new(key, keyBytes, FieldKind.ModelId, encoded, display, true, null));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Writes a deterministic player slot index (<c>-1</c> when <paramref name="player" /> is
        ///         <see langword="null" />, otherwise the zero-based index in <see cref="NetChecksumContext.RunState" />).
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         写入确定性玩家槽位索引（<paramref name="player" /> 为 <see langword="null" /> 时写入 <c>-1</c>，
        ///         否则写入其在 <see cref="NetChecksumContext.RunState" /> 中从 0 开始的索引）。
        ///     </para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Unique field key within this contribution (up to 128 UTF-8 bytes).</para>
        ///     <para xml:lang="zh-CN">此贡献项内唯一的字段键（最多 128 字节 UTF-8）。</para>
        /// </param>
        /// <param name="player">
        ///     <para xml:lang="en">Player belonging to the active run, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">属于当前局游戏的玩家，或 <see langword="null" />。</para>
        /// </param>
        public void WritePlayerIndex(string key, Player? player)
        {
            EnsureWritable();
            int slotIndex;
            if (player == null)
            {
                slotIndex = -1;
            }
            else
            {
                slotIndex = _context.FindPlayerIndex(player);
                if (slotIndex < 0)
                {
                    LastFaultKind = NetChecksumFaultKind.InvalidArgument;
                    throw new ArgumentException("Player does not belong to the active RunState.", nameof(player));
                }
            }

            var keyBytes = ValidateAndReserveKey(key, sizeof(int));
            var bytes = new byte[sizeof(int)];
            BinaryPrimitives.WriteInt32LittleEndian(bytes, slotIndex);
            _fields.Add(new(
                key,
                keyBytes,
                FieldKind.PlayerIndex,
                bytes,
                slotIndex < 0 ? "<null>" : $"player[{slotIndex.ToString(CultureInfo.InvariantCulture)}]",
                false,
                null));
        }

        /// <summary>
        ///     <para xml:lang="en">Writes a deterministic bounded byte sequence field.</para>
        ///     <para xml:lang="zh-CN">写入一个确定性有界字节序列字段。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Unique field key within this contribution (up to 128 UTF-8 bytes).</para>
        ///     <para xml:lang="zh-CN">此贡献项内唯一的字段键（最多 128 字节 UTF-8）。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">Byte span (up to 1024 bytes) to include in the checksum.</para>
        ///     <para xml:lang="zh-CN">要纳入校验和的字节切片（最多 1024 字节）。</para>
        /// </param>
        /// <param name="includePreviewInDiagnostics">
        ///     <para xml:lang="en">
        ///         When <see langword="false" /> (default), divergence diagnostics include only the byte length and
        ///         digest. When <see langword="true" />, a bounded hexadecimal prefix is also included.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="false" />（默认）时，分歧诊断仅记录字节长度与摘要；为 <see langword="true" /> 时，还会附带有限长度的十六进制前缀。
        ///     </para>
        /// </param>
        public void WriteBytes(string key, ReadOnlySpan<byte> value, bool includePreviewInDiagnostics = false)
        {
            EnsureWritable();
            if (value.Length > RitsuLibNetChecksums.MaxByteValueLength)
            {
                LastFaultKind = NetChecksumFaultKind.LimitExceeded;
                throw new ArgumentOutOfRangeException(
                    nameof(value),
                    value.Length,
                    $"Byte value exceeds {RitsuLibNetChecksums.MaxByteValueLength} bytes.");
            }

            var keyBytes = ValidateAndReserveKey(key, sizeof(int) + value.Length);
            _fields.Add(new(
                key,
                keyBytes,
                FieldKind.Bytes,
                [.. value],
                null,
                includePreviewInDiagnostics,
                null));
        }

        internal NetChecksumContributionResult FinalizeContribution(
            NetChecksumContributionDescriptor descriptor,
            int remainingTotalBytes,
            StateDivergenceAnonymizationSession sanitizerSession,
            ref int remainingDiagnosticChars)
        {
            _fields.Sort(static (left, right) => StringComparer.Ordinal.Compare(left.Key, right.Key));

            var modIdBytes = StrictUtf8.GetBytes(descriptor.ModId);
            var contributionIdBytes = StrictUtf8.GetBytes(descriptor.ContributionId);
            var totalBytes = sizeof(byte) +
                             sizeof(int) + modIdBytes.Length +
                             sizeof(int) + contributionIdBytes.Length +
                             sizeof(ushort) +
                             sizeof(int);
            var fieldsEncodedBytes = _fields.Sum(ComputeFieldEncodedLength);

            if (fieldsEncodedBytes > RitsuLibNetChecksums.MaxBytesPerContribution)
            {
                LastFaultKind = NetChecksumFaultKind.LimitExceeded;
                throw new InvalidOperationException(
                    $"Contribution '{descriptor.ModId}/{descriptor.ContributionId}' encoded size ({fieldsEncodedBytes} bytes) exceeds {RitsuLibNetChecksums.MaxBytesPerContribution} bytes.");
            }

            if (fieldsEncodedBytes > remainingTotalBytes)
            {
                LastFaultKind = NetChecksumFaultKind.LimitExceeded;
                throw new InvalidOperationException(
                    $"Contribution '{descriptor.ModId}/{descriptor.ContributionId}' exceeds remaining checksum byte budget ({remainingTotalBytes} bytes).");
            }

            totalBytes += fieldsEncodedBytes;
            var buffer = new byte[totalBytes];
            var offset = 0;
            buffer[offset++] = NormalContributionStatusTag;
            WriteLengthPrefixedBytes(buffer, ref offset, modIdBytes);
            WriteLengthPrefixedBytes(buffer, ref offset, contributionIdBytes);
            BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(offset, sizeof(ushort)), descriptor.SchemaVersion);
            offset += sizeof(ushort);
            BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(offset, sizeof(int)), _fields.Count);
            offset += sizeof(int);

            foreach (var field in _fields)
            {
                WriteLengthPrefixedBytes(buffer, ref offset, field.KeyBytes);
                buffer[offset++] = (byte)field.Kind;
                switch (field.Kind)
                {
                    case FieldKind.NullString:
                    case FieldKind.NullModelId:
                        break;
                    case FieldKind.String:
                    case FieldKind.Bytes:
                        WriteLengthPrefixedBytes(buffer, ref offset, field.Data);
                        break;
                    default:
                        field.Data.CopyTo(buffer.AsSpan(offset));
                        offset += field.Data.Length;
                        break;
                }
            }

            var digest = XxHash64.HashToUInt64(buffer);
            var diagnostics = BuildFieldDiagnostics(sanitizerSession, ref remainingDiagnosticChars, out var truncated);
            return new(
                digest,
                fieldsEncodedBytes,
                new(
                    descriptor.ModId,
                    descriptor.ContributionId,
                    descriptor.SchemaVersion,
                    digest,
                    false,
                    null,
                    null,
                    diagnostics,
                    truncated));
        }

        internal static ulong ComputeFaultDigest(
            NetChecksumContributionDescriptor descriptor,
            NetChecksumFaultKind faultKind)
        {
            var modIdBytes = StrictUtf8.GetBytes(descriptor.ModId);
            var contributionIdBytes = StrictUtf8.GetBytes(descriptor.ContributionId);
            var buffer = new byte[sizeof(byte) +
                                  sizeof(int) + modIdBytes.Length +
                                  sizeof(int) + contributionIdBytes.Length +
                                  sizeof(ushort) +
                                  sizeof(byte)];
            var offset = 0;
            buffer[offset++] = FaultContributionStatusTag;
            WriteLengthPrefixedBytes(buffer, ref offset, modIdBytes);
            WriteLengthPrefixedBytes(buffer, ref offset, contributionIdBytes);
            BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(offset, sizeof(ushort)), descriptor.SchemaVersion);
            offset += sizeof(ushort);
            buffer[offset] = (byte)faultKind;
            return XxHash64.HashToUInt64(buffer);
        }

        private List<NetChecksumFieldDiagnostic> BuildFieldDiagnostics(
            StateDivergenceAnonymizationSession sanitizerSession,
            ref int remainingDiagnosticChars,
            out bool truncated)
        {
            truncated = false;
            var result = new List<NetChecksumFieldDiagnostic>(
                Math.Min(_fields.Count, MaxDiagnosticFieldsPerContribution));

            foreach (var field in _fields)
            {
                if (result.Count >= MaxDiagnosticFieldsPerContribution)
                {
                    truncated = true;
                    break;
                }

                var sanitizedKey = Truncate(
                    StateDivergenceSanitizer.SanitizeText(field.Key, sanitizerSession),
                    RitsuLibNetChecksums.MaxIdentifierBytes);
                var kindLabel = field.Kind.ToString();
                var displayValue = FormatDiagnosticValue(field, sanitizerSession);
                var cost = sanitizedKey.Length + kindLabel.Length + displayValue.Length;
                if (cost > remainingDiagnosticChars)
                {
                    truncated = true;
                    break;
                }

                remainingDiagnosticChars -= cost;
                result.Add(new(sanitizedKey, kindLabel, displayValue));
            }

            return result;
        }

        private static string FormatDiagnosticValue(
            StagedField field,
            StateDivergenceAnonymizationSession sanitizerSession)
        {
            switch (field.Kind)
            {
                case FieldKind.UInt64:
                {
                    var raw = field.UInt64Value.GetValueOrDefault();
                    return StateDivergenceAnonymizationSession.IsSteam64Id(raw)
                        ? $"A{sanitizerSession.AnonymizeId(raw).ToString(CultureInfo.InvariantCulture)}"
                        : raw.ToString(CultureInfo.InvariantCulture);
                }

                case FieldKind.String:
                {
                    var hash = XxHash64.HashToUInt64(field.Data);
                    var summary = $"string(len={field.Data.Length}, xx64=0x{hash:x16})";
                    if (!field.IncludeDiagnosticPreview || field.DiagnosticText == null)
                        return summary;

                    var sanitized = StateDivergenceSanitizer.SanitizeText(field.DiagnosticText, sanitizerSession);
                    sanitized = ReplaceControlChars(sanitized);
                    var preview = Truncate(sanitized, MaxDiagnosticPreviewChars);
                    return Truncate($"\"{preview}\" (len={field.Data.Length}, xx64=0x{hash:x16})",
                        MaxDiagnosticValueChars);
                }

                case FieldKind.Bytes:
                {
                    var hash = XxHash64.HashToUInt64(field.Data);
                    if (!field.IncludeDiagnosticPreview || field.Data.Length == 0)
                        return $"bytes(len={field.Data.Length}, xx64=0x{hash:x16})";

                    var previewLen = Math.Min(field.Data.Length, MaxDiagnosticHexPreviewBytes);
                    var hex = Convert.ToHexString(field.Data, 0, previewLen).ToLowerInvariant();
                    var ellipsis = field.Data.Length > previewLen ? "..." : string.Empty;
                    return Truncate($"bytes(len={field.Data.Length}, hex={hex}{ellipsis}, xx64=0x{hash:x16})",
                        MaxDiagnosticValueChars);
                }

                case FieldKind.ModelId:
                {
                    var sanitized = StateDivergenceSanitizer.SanitizeText(
                        field.DiagnosticText ?? string.Empty,
                        sanitizerSession);
                    return Truncate(ReplaceControlChars(sanitized), MaxDiagnosticValueChars);
                }

                default:
                    return Truncate(field.DiagnosticText ?? string.Empty, MaxDiagnosticValueChars);
            }
        }

        private static string ReplaceControlChars(string value)
        {
            if (!value.Any(char.IsControl))
                return value;

            var builder = new StringBuilder(value.Length);
            foreach (var ch in value)
                builder.Append(char.IsControl(ch) ? ' ' : ch);
            return builder.ToString();
        }

        private static string Truncate(string value, int maxChars)
        {
            if (value.Length <= maxChars)
                return value;

            return maxChars <= 3 ? value[..maxChars] : string.Concat(value.AsSpan(0, maxChars - 3), "...");
        }

        private void EnsureWritable()
        {
            if (!_isActive)
            {
                LastFaultKind = NetChecksumFaultKind.CallbackException;
                throw new ObjectDisposedException(nameof(NetChecksumWriter),
                    "NetChecksumWriter cannot be used after the checksum callback has returned.");
            }

            if (Environment.CurrentManagedThreadId != _ownerThreadId)
            {
                LastFaultKind = NetChecksumFaultKind.CallbackException;
                throw new InvalidOperationException(
                    "NetChecksumWriter must only be accessed synchronously on the thread invoking the checksum callback.");
            }
        }

        private byte[] ValidateAndReserveKey(string key, int payloadBytes)
        {
            if (string.IsNullOrEmpty(key))
            {
                LastFaultKind = NetChecksumFaultKind.InvalidArgument;
                throw new ArgumentException("Field key must not be null or empty.", nameof(key));
            }

            if (key.Any(char.IsControl))
            {
                LastFaultKind = NetChecksumFaultKind.InvalidArgument;
                throw new ArgumentException("Field key must not contain control characters.", nameof(key));
            }

            byte[] keyBytes;
            try
            {
                keyBytes = StrictUtf8.GetBytes(key);
            }
            catch (EncoderFallbackException ex)
            {
                LastFaultKind = NetChecksumFaultKind.InvalidArgument;
                throw new ArgumentException("Field key must be valid UTF-16 text.", nameof(key), ex);
            }

            if (keyBytes.Length > RitsuLibNetChecksums.MaxIdentifierBytes)
            {
                LastFaultKind = NetChecksumFaultKind.LimitExceeded;
                throw new ArgumentOutOfRangeException(
                    nameof(key),
                    keyBytes.Length,
                    $"Field key exceeds {RitsuLibNetChecksums.MaxIdentifierBytes} UTF-8 bytes.");
            }

            if (_fields.Count >= RitsuLibNetChecksums.MaxFieldsPerContribution)
            {
                LastFaultKind = NetChecksumFaultKind.LimitExceeded;
                throw new InvalidOperationException(
                    $"Contribution cannot write more than {RitsuLibNetChecksums.MaxFieldsPerContribution} fields.");
            }

            var fieldOverhead = sizeof(int) + keyBytes.Length + sizeof(byte) + payloadBytes;
            if (_stagedPayloadBytes + fieldOverhead > RitsuLibNetChecksums.MaxBytesPerContribution)
            {
                LastFaultKind = NetChecksumFaultKind.LimitExceeded;
                throw new InvalidOperationException(
                    $"Contribution exceeds the {RitsuLibNetChecksums.MaxBytesPerContribution}-byte encoded limit.");
            }

            if (!_keys.Add(key))
            {
                LastFaultKind = NetChecksumFaultKind.DuplicateKey;
                throw new ArgumentException($"Field key '{key}' has already been written for this contribution.",
                    nameof(key));
            }

            _stagedPayloadBytes += fieldOverhead;
            return keyBytes;
        }

        private static int ComputeFieldEncodedLength(StagedField field)
        {
            var valueLength = field.Kind switch
            {
                FieldKind.NullString or FieldKind.NullModelId => 0,
                FieldKind.String or FieldKind.Bytes => sizeof(int) + field.Data.Length,
                _ => field.Data.Length,
            };
            return sizeof(int) + field.KeyBytes.Length + sizeof(byte) + valueLength;
        }

        private static void WriteLengthPrefixedBytes(byte[] buffer, ref int offset, byte[] data)
        {
            BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(offset, sizeof(int)), data.Length);
            offset += sizeof(int);
            data.CopyTo(buffer.AsSpan(offset));
            offset += data.Length;
        }

        private enum FieldKind : byte
        {
            Boolean = 1,
            Int32 = 2,
            UInt32 = 3,
            Int64 = 4,
            UInt64 = 5,
            NullString = 6,
            String = 7,
            NullModelId = 8,
            ModelId = 9,
            PlayerIndex = 10,
            Bytes = 11,
        }

        private readonly record struct StagedField(
            string Key,
            byte[] KeyBytes,
            FieldKind Kind,
            byte[] Data,
            string? DiagnosticText,
            bool IncludeDiagnosticPreview,
            ulong? UInt64Value);

        internal readonly record struct NetChecksumContributionResult(
            ulong Digest,
            int ConsumedBytes,
            NetChecksumContributionDiagnostic Diagnostic);
    }
}

using System.Buffers.Binary;
using System.IO.Hashing;
using System.Text;

namespace STS2RitsuLib.Networking.Checksums
{
    internal static class NetChecksumManifestCodec
    {
        internal const int WirePayloadVersion = 1;
        internal const int MaxEncodedManifestBytes = 16 * 1024;

        private static readonly byte[] ManifestDigestDomain = [.. "ritsulib.net.checksum.manifest.v1"u8];
        private static readonly Encoding StrictUtf8 = new UTF8Encoding(false, true);

        internal static ulong ComputeManifestDigest(
            int protocolVersion,
            IReadOnlyList<NetChecksumContributionDescriptor> canonicalContributions)
        {
            ArgumentNullException.ThrowIfNull(canonicalContributions);
            if (canonicalContributions.Count == 0)
                return 0UL;

            using var stream = new MemoryStream(256);
            stream.Write(ManifestDigestDomain);
            stream.WriteByte((byte)protocolVersion);
            WriteInt32(stream, canonicalContributions.Count);
            foreach (var entry in canonicalContributions)
            {
                WriteLengthPrefixedUtf8(stream, entry.ModId);
                WriteLengthPrefixedUtf8(stream, entry.ContributionId);
                WriteUInt16(stream, entry.SchemaVersion);
            }

            return XxHash64.HashToUInt64(stream.GetBuffer().AsSpan(0, (int)stream.Length));
        }

        internal static bool TryEncode(
            NetChecksumManifest manifest,
            out byte[]? encodedBytes,
            out string? errorReason)
        {
            ArgumentNullException.ThrowIfNull(manifest);
            encodedBytes = null;
            errorReason = null;
            if (manifest.IsEmpty)
                return true;

            if (manifest.ProtocolVersion is < 1 or > 255)
            {
                errorReason = $"Unsupported checksum protocol version {manifest.ProtocolVersion}.";
                return false;
            }

            if (manifest.Contributions.Count > RitsuLibNetChecksums.MaxContributions)
            {
                errorReason =
                    $"Contribution count {manifest.Contributions.Count} exceeds maximum {RitsuLibNetChecksums.MaxContributions}.";
                return false;
            }

            using var stream = new MemoryStream(256);
            stream.WriteByte((byte)manifest.ProtocolVersion);
            WriteUInt64(stream, manifest.ManifestDigest);
            WriteInt32(stream, manifest.Contributions.Count);
            foreach (var entry in manifest.Contributions)
            {
                WriteLengthPrefixedUtf8(stream, entry.ModId);
                WriteLengthPrefixedUtf8(stream, entry.ContributionId);
                WriteUInt16(stream, entry.SchemaVersion);
                if (stream.Length <= MaxEncodedManifestBytes)
                    continue;

                errorReason =
                    $"Encoded checksum manifest exceeds {MaxEncodedManifestBytes}-byte handshake budget.";
                return false;
            }

            encodedBytes = stream.ToArray();
            return true;
        }

        internal static NetChecksumManifestReadOutcome Decode(int wirePayloadVersion, ReadOnlySpan<byte> payload)
        {
            if (wirePayloadVersion != WirePayloadVersion)
                return NetChecksumManifestReadOutcome.UnsupportedProtocol(
                    wirePayloadVersion,
                    $"Unsupported checksum manifest wire payload version {wirePayloadVersion}.");

            if (payload.Length is 0 or > MaxEncodedManifestBytes)
                return NetChecksumManifestReadOutcome.Invalid(
                    $"Checksum manifest payload length {payload.Length} is outside 1..{MaxEncodedManifestBytes}.");

            try
            {
                var offset = 0;
                var protocolVersion = ReadByte(payload, ref offset, "protocolVersion");
                if (protocolVersion != RitsuLibNetChecksums.ProtocolVersion)
                    return NetChecksumManifestReadOutcome.UnsupportedProtocol(
                        protocolVersion,
                        $"Unsupported checksum protocol version {protocolVersion}.");

                var declaredDigest = ReadUInt64(payload, ref offset, "manifestDigest");
                var count = ReadInt32(payload, ref offset, "contributionCount");
                if (count < 1 || count > RitsuLibNetChecksums.MaxContributions)
                    return NetChecksumManifestReadOutcome.Invalid(
                        $"Checksum manifest contribution count {count} is outside 1..{RitsuLibNetChecksums.MaxContributions}.");

                var entries = new List<NetChecksumContributionDescriptor>(count);
                NetChecksumContributionDescriptor? previous = null;
                for (var i = 0; i < count; i++)
                {
                    var modId = ReadValidatedIdentifier(payload, ref offset, "modId");
                    var contributionId = ReadValidatedIdentifier(payload, ref offset, "contributionId");
                    var schemaVersion = ReadUInt16(payload, ref offset, "schemaVersion");
                    var current = new NetChecksumContributionDescriptor(modId, contributionId, schemaVersion);

                    if (previous != null && CompareContributionKey(previous, current) >= 0)
                        return NetChecksumManifestReadOutcome.Invalid(
                            $"Checksum manifest entries are unsorted or duplicated at '{modId}/{contributionId}'.");

                    entries.Add(current);
                    previous = current;
                }

                if (offset != payload.Length)
                    return NetChecksumManifestReadOutcome.Invalid(
                        $"Checksum manifest contains {payload.Length - offset} unexpected trailing byte(s).");

                var expectedDigest = ComputeManifestDigest(protocolVersion, entries);
                if (declaredDigest != expectedDigest)
                    return NetChecksumManifestReadOutcome.Invalid(
                        $"Checksum manifest digest mismatch (declared 0x{declaredDigest:x16}, computed 0x{expectedDigest:x16}).");

                return NetChecksumManifestReadOutcome.Valid(new(
                    protocolVersion,
                    expectedDigest,
                    entries,
                    false,
                    null));
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return NetChecksumManifestReadOutcome.Invalid(ex.Message);
            }
        }

        internal static int CompareContributionKey(
            NetChecksumContributionDescriptor left,
            NetChecksumContributionDescriptor right)
        {
            var modCompare = StringComparer.Ordinal.Compare(left.ModId, right.ModId);
            return modCompare != 0
                ? modCompare
                : StringComparer.Ordinal.Compare(left.ContributionId, right.ContributionId);
        }

        internal static void ValidateIdentifier(string value, string parameterName)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
            if (value.Any(static ch => char.IsWhiteSpace(ch) || char.IsControl(ch)))
                throw new ArgumentException(
                    "Identifier must not contain whitespace or control characters.",
                    parameterName);

            int byteCount;
            try
            {
                byteCount = StrictUtf8.GetByteCount(value);
            }
            catch (EncoderFallbackException ex)
            {
                throw new ArgumentException("Identifier must be valid UTF-16 text.", parameterName, ex);
            }

            if (byteCount > RitsuLibNetChecksums.MaxIdentifierBytes)
                throw new ArgumentOutOfRangeException(
                    parameterName,
                    byteCount,
                    $"Identifier exceeds {RitsuLibNetChecksums.MaxIdentifierBytes} UTF-8 bytes.");
        }

        private static string ReadValidatedIdentifier(ReadOnlySpan<byte> payload, ref int offset, string fieldName)
        {
            var length = ReadInt32(payload, ref offset, fieldName + ".length");
            if (length < 1 || length > RitsuLibNetChecksums.MaxIdentifierBytes)
                throw new InvalidDataException(
                    $"{fieldName} length {length} is outside 1..{RitsuLibNetChecksums.MaxIdentifierBytes}.");
            if (payload.Length - offset < length)
                throw new InvalidDataException($"{fieldName} exceeds remaining manifest bytes.");

            var text = StrictUtf8.GetString(payload.Slice(offset, length));
            offset += length;
            ValidateIdentifier(text, fieldName);
            return text;
        }

        private static byte ReadByte(ReadOnlySpan<byte> payload, ref int offset, string fieldName)
        {
            if (payload.Length - offset < sizeof(byte))
                throw new InvalidDataException($"Missing {fieldName} in checksum manifest.");

            return payload[offset++];
        }

        private static ushort ReadUInt16(ReadOnlySpan<byte> payload, ref int offset, string fieldName)
        {
            if (payload.Length - offset < sizeof(ushort))
                throw new InvalidDataException($"Missing {fieldName} in checksum manifest.");

            var value = BinaryPrimitives.ReadUInt16LittleEndian(payload.Slice(offset, sizeof(ushort)));
            offset += sizeof(ushort);
            return value;
        }

        private static int ReadInt32(ReadOnlySpan<byte> payload, ref int offset, string fieldName)
        {
            if (payload.Length - offset < sizeof(int))
                throw new InvalidDataException($"Missing {fieldName} in checksum manifest.");

            var value = BinaryPrimitives.ReadInt32LittleEndian(payload.Slice(offset, sizeof(int)));
            offset += sizeof(int);
            return value;
        }

        private static ulong ReadUInt64(ReadOnlySpan<byte> payload, ref int offset, string fieldName)
        {
            if (payload.Length - offset < sizeof(ulong))
                throw new InvalidDataException($"Missing {fieldName} in checksum manifest.");

            var value = BinaryPrimitives.ReadUInt64LittleEndian(payload.Slice(offset, sizeof(ulong)));
            offset += sizeof(ulong);
            return value;
        }

        private static void WriteUInt16(Stream stream, ushort value)
        {
            Span<byte> buf = stackalloc byte[sizeof(ushort)];
            BinaryPrimitives.WriteUInt16LittleEndian(buf, value);
            stream.Write(buf);
        }

        private static void WriteInt32(Stream stream, int value)
        {
            Span<byte> buf = stackalloc byte[sizeof(int)];
            BinaryPrimitives.WriteInt32LittleEndian(buf, value);
            stream.Write(buf);
        }

        private static void WriteUInt64(Stream stream, ulong value)
        {
            Span<byte> buf = stackalloc byte[sizeof(ulong)];
            BinaryPrimitives.WriteUInt64LittleEndian(buf, value);
            stream.Write(buf);
        }

        private static void WriteLengthPrefixedUtf8(Stream stream, string value)
        {
            var bytes = StrictUtf8.GetBytes(value);
            WriteInt32(stream, bytes.Length);
            stream.Write(bytes);
        }
    }
}

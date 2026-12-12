using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Godot;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Saves.MapDrawing;

namespace STS2RitsuLib.Networking.StateDivergence
{
    internal sealed class StateDivergenceAnonymizationSession
    {
        private const ulong MinSteam64Id = 76561000000000000UL;
        private const ulong MaxSteam64Id = 76561999999999999UL;
        private const ulong FirstAnonymizedId = 100001UL;

        private readonly Lock _syncRoot = new();
        private readonly Dictionary<ulong, ulong> _anonymizedById = [];
        private ulong _nextId = FirstAnonymizedId;

        public static bool IsSteam64Id(ulong value)
        {
            return value is >= MinSteam64Id and <= MaxSteam64Id;
        }

        public ulong AnonymizeId(ulong value)
        {
            if (!IsSteam64Id(value))
                return value;

            lock (_syncRoot)
            {
                if (_anonymizedById.TryGetValue(value, out var existing))
                    return existing;

                var assigned = _nextId++;
                _anonymizedById[value] = assigned;
                return assigned;
            }
        }

        public string AnonymizeSteamIdString(string digits)
        {
            return ulong.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var id)
                ? AnonymizeId(id).ToString(CultureInfo.InvariantCulture)
                : digits;
        }

        public string AnonymizeSteamIdTextToken(string digits)
        {
            return "A" + AnonymizeSteamIdString(digits);
        }
    }

    internal static class StateDivergenceSanitizer
    {
        private const int MaxDecompressedMapDrawingsBytes = 2 * 1024 * 1024;
        private const int SteamId64Length = 17;
        private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);

        private static readonly JsonWriterOptions SanitizedJsonWriterOptions = new()
        {
            Indented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        public static string SanitizeText(string text, StateDivergenceAnonymizationSession session)
        {
            ArgumentNullException.ThrowIfNull(session);
            if (string.IsNullOrEmpty(text))
                return text;

            var result = RedactLocalPaths(text);
            return ReplaceSteamId64Words(result, session);
        }

        public static byte[] SanitizeTextBytes(Stream source, StateDivergenceAnonymizationSession session)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(session);

            using var reader = new StreamReader(source, Encoding.UTF8, true, 1024, true);
            var sanitized = SanitizeText(reader.ReadToEnd(), session);
            return Utf8NoBom.GetBytes(sanitized);
        }

        public static byte[] SanitizeJsonBytes(
            Stream source,
            StateDivergenceAnonymizationSession session,
            bool isSaveFile)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(session);

            using var document = JsonDocument.Parse(source);
            using var output = new MemoryStream();
            using (var writer = new Utf8JsonWriter(output, SanitizedJsonWriterOptions))
            {
                WriteSanitizedJsonElement(document.RootElement, writer, session, isSaveFile, 0);
            }

            return output.ToArray();
        }

        private static void WriteSanitizedJsonElement(
            JsonElement element,
            Utf8JsonWriter writer,
            StateDivergenceAnonymizationSession session,
            bool isSaveFile,
            int depth)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.Object:
                    writer.WriteStartObject();
                    foreach (var property in element.EnumerateObject())
                    {
                        var propertyName = IsSteamId64Token(property.Name)
                            ? session.AnonymizeSteamIdString(property.Name)
                            : SanitizeText(property.Name, session);
                        writer.WritePropertyName(propertyName);

                        if (isSaveFile &&
                            depth == 0 &&
                            string.Equals(property.Name, "map_drawings", StringComparison.Ordinal) &&
                            property.Value.ValueKind == JsonValueKind.String)
                        {
                            WriteSanitizedMapDrawingsProperty(property.Value.GetString(), writer, session);
                            continue;
                        }

                        WriteSanitizedJsonElement(property.Value, writer, session, isSaveFile, depth + 1);
                    }

                    writer.WriteEndObject();
                    break;
                case JsonValueKind.Array:
                    writer.WriteStartArray();
                    foreach (var item in element.EnumerateArray())
                        WriteSanitizedJsonElement(item, writer, session, isSaveFile, depth + 1);
                    writer.WriteEndArray();
                    break;
                case JsonValueKind.Number:
                    if (element.TryGetUInt64(out var numericValue) &&
                        StateDivergenceAnonymizationSession.IsSteam64Id(numericValue))
                        writer.WriteNumberValue(session.AnonymizeId(numericValue));
                    else
                        element.WriteTo(writer);
                    break;
                case JsonValueKind.String:
                    var raw = element.GetString() ?? "";
                    if (isSaveFile && IsSteamId64Token(raw))
                        writer.WriteStringValue(session.AnonymizeSteamIdString(raw));
                    else
                        writer.WriteStringValue(SanitizeText(raw, session));
                    break;
                default:
                    element.WriteTo(writer);
                    break;
            }
        }

        private static bool IsSteamId64Token(ReadOnlySpan<char> value)
        {
            if (value.Length != SteamId64Length || !value.StartsWith("76561", StringComparison.Ordinal))
                return false;

            for (var i = 5; i < SteamId64Length; i++)
                if (!char.IsAsciiDigit(value[i]))
                    return false;

            return true;
        }

        private static string ReplaceSteamId64Words(string text, StateDivergenceAnonymizationSession session)
        {
            var firstIndex = text.IndexOf("76561", StringComparison.Ordinal);
            if (firstIndex < 0)
                return text;

            StringBuilder? builder = null;
            var copiedUpTo = 0;
            var searchIndex = firstIndex;
            while (searchIndex >= 0 && searchIndex + SteamId64Length <= text.Length)
            {
                var candidate = text.AsSpan(searchIndex, SteamId64Length);
                var leftBoundary = searchIndex == 0 || !IsWordChar(text[searchIndex - 1]);
                var rightBoundary = searchIndex + SteamId64Length == text.Length ||
                                    !IsWordChar(text[searchIndex + SteamId64Length]);
                if (leftBoundary && rightBoundary && IsSteamId64Token(candidate))
                {
                    builder ??= new(text.Length);
                    builder.Append(text, copiedUpTo, searchIndex - copiedUpTo);
                    builder.Append(session.AnonymizeSteamIdTextToken(text.Substring(searchIndex, SteamId64Length)));
                    copiedUpTo = searchIndex + SteamId64Length;
                    searchIndex = text.IndexOf("76561", copiedUpTo, StringComparison.Ordinal);
                    continue;
                }

                searchIndex = text.IndexOf("76561", searchIndex + 1, StringComparison.Ordinal);
            }

            if (builder == null)
                return text;

            builder.Append(text, copiedUpTo, text.Length - copiedUpTo);
            return builder.ToString();
        }

        private static bool IsWordChar(char c)
        {
            return char.IsLetterOrDigit(c) || c == '_';
        }

        private static void WriteSanitizedMapDrawingsProperty(
            string? rawBase64,
            Utf8JsonWriter writer,
            StateDivergenceAnonymizationSession session)
        {
            if (string.IsNullOrWhiteSpace(rawBase64))
            {
                writer.WriteNullValue();
                return;
            }

            if (TrySanitizeMapDrawings(rawBase64, session, out var sanitizedBase64, out var failureReason))
            {
                writer.WriteStringValue(sanitizedBase64);
                return;
            }

            RitsuLibFramework.Logger.Warn(
                $"[State divergence diagnostics] Redacted map_drawings during sanitization: {failureReason}");
            writer.WriteNullValue();
        }

        private static bool TrySanitizeMapDrawings(
            string rawBase64,
            StateDivergenceAnonymizationSession session,
            out string sanitizedBase64,
            out string failureReason)
        {
            sanitizedBase64 = "";
            failureReason = "";
            try
            {
                var compressedBytes = Convert.FromBase64String(rawBase64);
                var decompressedBytes = DecompressBoundedGZip(compressedBytes, MaxDecompressedMapDrawingsBytes);
                if (decompressedBytes == null)
                {
                    failureReason = $"decompressed payload exceeded {MaxDecompressedMapDrawingsBytes} bytes";
                    return false;
                }

                var reader = new PacketReader();
                reader.Reset(decompressedBytes);
                var sourceDrawings = reader.Read<SerializableMapDrawings>();
                var sanitizedDrawings = new SerializableMapDrawings
                {
                    drawings =
                    [
                        .. sourceDrawings.drawings.Select(drawing => new SerializablePlayerMapDrawings
                        {
                            playerId = session.AnonymizeId(drawing.playerId),
                            lines = drawing.lines,
                        }),
                    ],
                };

                var packetWriter = new PacketWriter();
                packetWriter.Write(sanitizedDrawings);

                using var recompressed = new MemoryStream();
                using (var gzip = new GZipStream(recompressed, CompressionLevel.Fastest, true))
                {
                    gzip.Write(packetWriter.Buffer, 0, packetWriter.BytePosition);
                }

                sanitizedBase64 = Convert.ToBase64String(recompressed.ToArray());
                return true;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                failureReason = ex.Message;
                return false;
            }
        }

        private static byte[]? DecompressBoundedGZip(byte[] compressedBytes, int maxBytes)
        {
            using var input = new MemoryStream(compressedBytes);
            using var gzip = new GZipStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            var buffer = new byte[8192];
            var totalRead = 0;
            while (true)
            {
                var read = gzip.Read(buffer, 0, buffer.Length);
                if (read == 0)
                    return output.ToArray();

                totalRead += read;
                if (totalRead > maxBytes)
                    return null;

                output.Write(buffer, 0, read);
            }
        }

        private static string RedactLocalPaths(string text)
        {
            var comparison = OperatingSystem.IsWindows()
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
            var homeReplacement = OperatingSystem.IsWindows() ? "%USERPROFILE%" : "~";
            var replacements = BuildLocalPathReplacements(homeReplacement);
            var result = text;
            foreach (var (rootPath, replacement) in replacements)
                result = ReplacePathVariants(result, rootPath, replacement, comparison);

            return result;
        }

        private static List<(string RootPath, string Replacement)> BuildLocalPathReplacements(string homeReplacement)
        {
            var entries = new List<(string RootPath, string Replacement)>(3);
            TryAddPathRoot(entries, TryReadGodotUserDataDir(), "user:/");
            TryAddPathRoot(entries, TryReadGameDirectory(), "<game-dir>");
            TryAddPathRoot(
                entries,
                System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile),
                homeReplacement);
            entries.Sort(static (left, right) => right.RootPath.Length.CompareTo(left.RootPath.Length));
            return entries;
        }

        private static void TryAddPathRoot(
            List<(string RootPath, string Replacement)> entries,
            string? path,
            string replacement)
        {
            if (string.IsNullOrWhiteSpace(path))
                return;

            var trimmed = path.TrimEnd('/', '\\');
            if (string.IsNullOrWhiteSpace(trimmed))
                return;

            entries.Add((trimmed, replacement));
        }

        private static string? TryReadGodotUserDataDir()
        {
            try
            {
                return OS.GetUserDataDir();
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return null;
            }
        }

        private static string? TryReadGameDirectory()
        {
            try
            {
                var executablePath = OS.GetExecutablePath();
                return string.IsNullOrWhiteSpace(executablePath)
                    ? null
                    : Path.GetDirectoryName(executablePath);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return null;
            }
        }

        private static string ReplacePathVariants(
            string text,
            string rootPath,
            string replacement,
            StringComparison comparison)
        {
            var result = text;
            var backslashForm = rootPath.Replace('/', '\\');
            var escapedBackslashForm = backslashForm.Replace("\\", @"\\", StringComparison.Ordinal);
            var forwardSlashForm = rootPath.Replace('\\', '/');
            var escapedForwardSlashForm = forwardSlashForm.Replace("/", @"\/", StringComparison.Ordinal);

            if (escapedBackslashForm != backslashForm)
                result = result.Replace(escapedBackslashForm, replacement, comparison);

            if (escapedForwardSlashForm != forwardSlashForm)
                result = result.Replace(escapedForwardSlashForm, replacement, comparison);

            result = result.Replace(backslashForm, replacement, comparison);
            if (forwardSlashForm != backslashForm)
                result = result.Replace(forwardSlashForm, replacement, comparison);

            return result;
        }
    }
}

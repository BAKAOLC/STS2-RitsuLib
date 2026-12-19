using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using STS2RitsuLib.Networking.StateDivergence;

namespace STS2RitsuLib.RunData
{
    internal sealed class RunSavedDataDocument
    {
        public const int CurrentVersion = 1;
        public const string RootPropertyName = "_ritsulib";
        private const string VersionPropertyName = "version";
        private const string RunSavedDataPropertyName = "run_saved_data";
        private const string ModRunRngSaveKey = "mod_run_rng";
        private const int SteamId64Length = 17;
        private const int MaxAnonymizeDepth = 64;

        private readonly Dictionary<string, Dictionary<string, JsonObject>> _entries =
            new(StringComparer.OrdinalIgnoreCase);

        public bool IsEmpty => _entries.Values.All(entries => entries.Count == 0);

        public static RunSavedDataDocument? FromJson(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return null;

            try
            {
                if (JsonNode.Parse(json) is not JsonObject root ||
                    root[RootPropertyName] is not JsonObject ritsuRoot ||
                    ritsuRoot[RunSavedDataPropertyName] is not JsonObject dataRoot)
                    return null;

                var document = new RunSavedDataDocument();
                foreach (var modNode in dataRoot)
                {
                    if (modNode.Value is not JsonObject modObject)
                        continue;

                    foreach (var entryNode in modObject)
                        if (entryNode.Value is JsonObject entryObject)
                            document.SetRaw(modNode.Key, entryNode.Key, entryObject.DeepClone().AsObject());
                }

                return document.IsEmpty ? null : document;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn($"[RunSavedData] Failed to parse run extension data: {ex.Message}");
                return null;
            }
        }

        public JsonObject ToRootObject()
        {
            var dataRoot = new JsonObject();
            foreach (var (modId, entries) in _entries.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
            {
                if (entries.Count == 0)
                    continue;

                var modObject = new JsonObject();
                foreach (var (key, entry) in entries.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
                    modObject[key] = entry.DeepClone();

                dataRoot[modId] = modObject;
            }

            return new()
            {
                [RootPropertyName] = new JsonObject
                {
                    [VersionPropertyName] = CurrentVersion,
                    [RunSavedDataPropertyName] = dataRoot,
                },
            };
        }

        public RunSavedDataDocument Clone()
        {
            var clone = new RunSavedDataDocument();
            foreach (var (modId, entries) in _entries)
            foreach (var (key, entry) in entries)
                clone.SetRaw(modId, key, entry.DeepClone().AsObject());
            return clone;
        }

        internal RunSavedDataDocument AnonymizeForReplay(
            IReadOnlyDictionary<ulong, ulong> playerIdMap,
            Func<ulong, ulong> anonymizeFallback)
        {
            ArgumentNullException.ThrowIfNull(playerIdMap);
            ArgumentNullException.ThrowIfNull(anonymizeFallback);

            var result = new RunSavedDataDocument();
            foreach (var (modId, entries) in _entries)
            foreach (var (key, entry) in entries)
                result.SetRaw(modId, key, AnonymizeSlotEntry(modId, key, entry, playerIdMap, anonymizeFallback));

            return result;
        }

        public bool TryGetRaw(string modId, string key, out JsonObject entry)
        {
            if (_entries.TryGetValue(modId, out var entries) && entries.TryGetValue(key, out entry!))
                return true;

            entry = null!;
            return false;
        }

        public void SetRaw(string modId, string key, JsonObject entry)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            ArgumentNullException.ThrowIfNull(entry);

            if (!_entries.TryGetValue(modId, out var entries))
            {
                entries = new(StringComparer.OrdinalIgnoreCase);
                _entries[modId] = entries;
            }

            entries[key] = entry;
        }

        public void Remove(string modId, string key)
        {
            if (!_entries.TryGetValue(modId, out var entries))
                return;

            entries.Remove(key);
            if (entries.Count == 0)
                _entries.Remove(modId);
        }

        public IEnumerable<(string ModId, string Key, JsonObject Entry)> Entries()
        {
            foreach (var (modId, entries) in _entries)
            foreach (var (key, entry) in entries)
                yield return (modId, key, entry);
        }

        public static byte[] InjectIntoUtf8Json(byte[] json, RunSavedDataDocument? document)
        {
            if (document == null || document.IsEmpty)
                return json;

            try
            {
                if (!TryLocateRootProperty(
                        json,
                        out var insertionPoint,
                        out var hasRootProperties,
                        out var existingValueStart,
                        out var existingValueEnd))
                    return json;

                var value = document.ToRootObject()[RootPropertyName]!;
                var valueBytes = JsonSerializer.SerializeToUtf8Bytes(value);
                if (existingValueStart >= 0)
                    return ReplaceRange(json, existingValueStart, existingValueEnd, valueBytes);

                return InsertRootProperty(json, insertionPoint, hasRootProperties, valueBytes);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn($"[RunSavedData] Failed to inject run extension data: {ex.Message}");
                return json;
            }
        }

        private static bool TryLocateRootProperty(
            ReadOnlySpan<byte> json,
            out int insertionPoint,
            out bool hasRootProperties,
            out int existingValueStart,
            out int existingValueEnd)
        {
            insertionPoint = -1;
            hasRootProperties = false;
            existingValueStart = -1;
            existingValueEnd = -1;

            var reader = new Utf8JsonReader(json);
            if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
                return false;

            while (reader.Read())
                switch (reader.TokenType)
                {
                    case JsonTokenType.PropertyName when reader.CurrentDepth == 1:
                        hasRootProperties = true;
                        if (!reader.ValueTextEquals(RootPropertyName))
                            continue;

                        if (!reader.Read())
                            return false;

                        existingValueStart = checked((int)reader.TokenStartIndex);
                        reader.Skip();
                        existingValueEnd = checked((int)reader.BytesConsumed);
                        continue;

                    case JsonTokenType.EndObject when reader.CurrentDepth == 0:
                        insertionPoint = checked((int)reader.TokenStartIndex);
                        break;
                }

            if (insertionPoint < 0)
                return false;

            while (insertionPoint > 0 && IsJsonWhitespace(json[insertionPoint - 1]))
                insertionPoint--;
            return true;
        }

        private static byte[] InsertRootProperty(
            byte[] json,
            int insertionPoint,
            bool hasRootProperties,
            byte[] valueBytes)
        {
            var propertyPrefix = "\"_ritsulib\":"u8;
            var separatorLength = hasRootProperties ? 1 : 0;
            var result = GC.AllocateUninitializedArray<byte>(
                checked(json.Length + separatorLength + propertyPrefix.Length + valueBytes.Length));
            var offset = insertionPoint;

            json.AsSpan(0, insertionPoint).CopyTo(result);
            if (hasRootProperties)
                result[offset++] = (byte)',';
            propertyPrefix.CopyTo(result.AsSpan(offset));
            offset += propertyPrefix.Length;
            valueBytes.CopyTo(result.AsSpan(offset));
            offset += valueBytes.Length;
            json.AsSpan(insertionPoint).CopyTo(result.AsSpan(offset));
            return result;
        }

        private static byte[] ReplaceRange(byte[] json, int start, int end, byte[] replacement)
        {
            var result = GC.AllocateUninitializedArray<byte>(checked(json.Length - (end - start) + replacement.Length));
            json.AsSpan(0, start).CopyTo(result);
            replacement.CopyTo(result.AsSpan(start));
            json.AsSpan(end).CopyTo(result.AsSpan(start + replacement.Length));
            return result;
        }

        private static bool IsJsonWhitespace(byte value)
        {
            return value is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n';
        }

        private static JsonObject AnonymizeSlotEntry(
            string modId,
            string key,
            JsonObject entry,
            IReadOnlyDictionary<ulong, ulong> playerIdMap,
            Func<ulong, ulong> anonymizeFallback)
        {
            var kind = entry["kind"] is JsonValue kindValue && kindValue.TryGetValue<string>(out var kindText)
                ? kindText
                : null;
            var isModRunRngSlot = string.Equals(modId, Const.ModId, StringComparison.OrdinalIgnoreCase) &&
                                  string.Equals(key, ModRunRngSaveKey, StringComparison.OrdinalIgnoreCase);

            var result = new JsonObject();
            foreach (var (propertyName, propertyValue) in entry)
            {
                if (string.Equals(propertyName, "schema", StringComparison.Ordinal) ||
                    string.Equals(propertyName, "kind", StringComparison.Ordinal))
                {
                    result[propertyName] = propertyValue?.DeepClone();
                    continue;
                }

                if (string.Equals(kind, "player", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(propertyName, "players", StringComparison.Ordinal) &&
                    propertyValue is JsonObject playersObject)
                {
                    result[propertyName] = RemapPlayerKeyedObject(playersObject, playerIdMap, anonymizeFallback, 0);
                    continue;
                }

                if (isModRunRngSlot &&
                    string.Equals(propertyName, "data", StringComparison.Ordinal) &&
                    propertyValue is JsonObject rngData)
                {
                    result[propertyName] = AnonymizeModRunRngData(rngData, playerIdMap, anonymizeFallback);
                    continue;
                }

                result[propertyName] = AnonymizeJsonNode(propertyValue, playerIdMap, anonymizeFallback, 0);
            }

            return result;
        }

        private static JsonObject AnonymizeModRunRngData(
            JsonObject rngData,
            IReadOnlyDictionary<ulong, ulong> playerIdMap,
            Func<ulong, ulong> anonymizeFallback)
        {
            var result = new JsonObject();
            foreach (var (propertyName, propertyValue) in rngData)
                if ((string.Equals(propertyName, "PlayerCounters", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(propertyName, "PlayerRngStates", StringComparison.OrdinalIgnoreCase)) &&
                    propertyValue is JsonObject playerMap)
                    result[propertyName] = RemapPlayerKeyedObject(playerMap, playerIdMap, anonymizeFallback, 1);
                else
                    result[propertyName] = AnonymizeJsonNode(propertyValue, playerIdMap, anonymizeFallback, 1);

            return result;
        }

        private static JsonObject RemapPlayerKeyedObject(
            JsonObject source,
            IReadOnlyDictionary<ulong, ulong> playerIdMap,
            Func<ulong, ulong> anonymizeFallback,
            int depth)
        {
            var result = new JsonObject();
            foreach (var (rawKey, rawValue) in source)
            {
                var mappedKey = rawKey;
                if (ulong.TryParse(rawKey, NumberStyles.None, CultureInfo.InvariantCulture, out var parsedId))
                {
                    if (playerIdMap.TryGetValue(parsedId, out var mappedId))
                        mappedKey = mappedId.ToString(CultureInfo.InvariantCulture);
                    else if (StateDivergenceAnonymizationSession.IsSteam64Id(parsedId))
                        mappedKey = anonymizeFallback(parsedId).ToString(CultureInfo.InvariantCulture);
                }

                result[mappedKey] = AnonymizeJsonNode(rawValue, playerIdMap, anonymizeFallback, depth + 1);
            }

            return result;
        }

        private static JsonNode? AnonymizeJsonNode(
            JsonNode? node,
            IReadOnlyDictionary<ulong, ulong> playerIdMap,
            Func<ulong, ulong> anonymizeFallback,
            int depth)
        {
            if (node == null || depth >= MaxAnonymizeDepth)
                return node?.DeepClone();

            switch (node)
            {
                case JsonObject obj:
                {
                    var copy = new JsonObject();
                    foreach (var (propName, propValue) in obj)
                    {
                        var mappedName = TryParseSteam64Token(propName, out var propSteamId)
                            ? MapSteam64Id(propSteamId, playerIdMap, anonymizeFallback)
                                .ToString(CultureInfo.InvariantCulture)
                            : ReplaceSteam64Words(propName, playerIdMap, anonymizeFallback);
                        copy[mappedName] = AnonymizeJsonNode(propValue, playerIdMap, anonymizeFallback, depth + 1);
                    }

                    return copy;
                }

                case JsonArray array:
                {
                    var copy = new JsonArray();
                    foreach (var element in array)
                        copy.Add(AnonymizeJsonNode(element, playerIdMap, anonymizeFallback, depth + 1));
                    return copy;
                }

                case JsonValue value:
                {
                    switch (value.GetValueKind())
                    {
                        case JsonValueKind.Number when value.TryGetValue<ulong>(out var numericId) &&
                                                       StateDivergenceAnonymizationSession.IsSteam64Id(numericId):
                            return JsonValue.Create(MapSteam64Id(numericId, playerIdMap, anonymizeFallback));

                        case JsonValueKind.String when value.TryGetValue<string>(out var text) &&
                                                       !string.IsNullOrEmpty(text):
                            if (TryParseSteam64Token(text, out var exactSteamId))
                                return JsonValue.Create(
                                    MapSteam64Id(exactSteamId, playerIdMap, anonymizeFallback)
                                        .ToString(CultureInfo.InvariantCulture));

                            var replaced = ReplaceSteam64Words(text, playerIdMap, anonymizeFallback);
                            return ReferenceEquals(replaced, text) ? value.DeepClone() : JsonValue.Create(replaced);

                        default:
                            return value.DeepClone();
                    }
                }

                default:
                    return node.DeepClone();
            }
        }

        private static ulong MapSteam64Id(
            ulong steamId,
            IReadOnlyDictionary<ulong, ulong> playerIdMap,
            Func<ulong, ulong> anonymizeFallback)
        {
            return playerIdMap.TryGetValue(steamId, out var mapped) ? mapped : anonymizeFallback(steamId);
        }

        private static bool TryParseSteam64Token(ReadOnlySpan<char> value, out ulong steamId)
        {
            if (value.Length == SteamId64Length &&
                value.StartsWith("76561", StringComparison.Ordinal) &&
                ulong.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out steamId) &&
                StateDivergenceAnonymizationSession.IsSteam64Id(steamId))
                return true;

            steamId = 0;
            return false;
        }

        private static string ReplaceSteam64Words(
            string text,
            IReadOnlyDictionary<ulong, ulong> playerIdMap,
            Func<ulong, ulong> anonymizeFallback)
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
                if (leftBoundary && rightBoundary && TryParseSteam64Token(candidate, out var steamId))
                {
                    builder ??= new(text.Length);
                    builder.Append(text, copiedUpTo, searchIndex - copiedUpTo);
                    builder.Append(MapSteam64Id(steamId, playerIdMap, anonymizeFallback)
                        .ToString(CultureInfo.InvariantCulture));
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
    }
}

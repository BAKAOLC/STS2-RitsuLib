using System.Text;
using System.Text.Json.Nodes;

namespace STS2RitsuLib.Utils.Json
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Implements JSON Patch (RFC 6902) operations for <see cref="JsonNode" /> DOM values.
    ///         See <see href="https://www.rfc-editor.org/rfc/rfc6902" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为 <see cref="JsonNode" /> DOM 值实现 JSON 补丁（RFC 6902）操作。
    ///         参见 <see href="https://www.rfc-editor.org/rfc/rfc6902" />。
    ///     </para>
    /// </summary>
    public static class JsonPatch
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Applies a JSON Patch (RFC 6902) document to a deep clone of <paramref name="target" /> and returns
        ///         the patched result without mutating <paramref name="target" /> in place.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 JSON 补丁（RFC 6902）文档应用于 <paramref name="target" /> 的深拷贝并返回结果，不会原地修改
        ///         <paramref name="target" />。
        ///     </para>
        /// </summary>
        /// <param name="target">
        ///     <para xml:lang="en">The target JSON node to patch, or <see langword="null" /> to start from a JSON null root.</para>
        ///     <para xml:lang="zh-CN">要应用补丁的目标 JSON 节点；若从 JSON 空值根开始可为 <see langword="null" />。</para>
        /// </param>
        /// <param name="patchDocument">
        ///     <para xml:lang="en">A <see cref="JsonArray" /> containing RFC 6902 operation objects to apply in order.</para>
        ///     <para xml:lang="zh-CN">包含按顺序应用的 RFC 6902 操作对象的 <see cref="JsonArray" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The patched <see cref="JsonNode" />, or <see langword="null" /> when the resulting root value is JSON null.
        ///     </para>
        ///     <para xml:lang="zh-CN">应用补丁后的 <see cref="JsonNode" />；当结果根值为 JSON 空值时返回 <see langword="null" />。</para>
        /// </returns>
        /// <exception cref="JsonPatchException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="patchDocument" /> is <see langword="null" />, is not a
        ///         <see cref="JsonArray" />, contains malformed operations, or cannot be applied.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="patchDocument" /> 为 <see langword="null" />、不是 <see cref="JsonArray" />
        ///         、包含格式错误的操作或无法应用时引发。
        ///     </para>
        /// </exception>
        public static JsonNode? Apply(JsonNode? target, JsonNode? patchDocument)
        {
            if (patchDocument == null)
                throw new JsonPatchException("JSON Patch document must be an array.");

            return patchDocument is not JsonArray arr
                ? throw new JsonPatchException("JSON Patch document must be an array.")
                : Apply(target, ParseOperations(arr));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Applies an ordered sequence of JSON Patch (RFC 6902) operations to a deep clone of
        ///         <paramref name="target" /> and returns the patched result without mutating <paramref name="target" /> in place.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将按顺序排列的 JSON 补丁（RFC 6902）操作应用于 <paramref name="target" /> 的深拷贝并返回结果，
        ///         不会原地修改 <paramref name="target" />。
        ///     </para>
        /// </summary>
        /// <param name="target">
        ///     <para xml:lang="en">The target JSON node to patch, or <see langword="null" /> to start from a JSON null root.</para>
        ///     <para xml:lang="zh-CN">要应用补丁的目标 JSON 节点；若从 JSON 空值根开始可为 <see langword="null" />。</para>
        /// </param>
        /// <param name="operations">
        ///     <para xml:lang="en">The sequence of <see cref="JsonPatchOperation" /> entries to apply in order.</para>
        ///     <para xml:lang="zh-CN">要按顺序应用的 <see cref="JsonPatchOperation" /> 操作序列。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The patched <see cref="JsonNode" />, or <see langword="null" /> when the resulting root value is JSON null.
        ///     </para>
        ///     <para xml:lang="zh-CN">应用补丁后的 <see cref="JsonNode" />；当结果根值为 JSON 空值时返回 <see langword="null" />。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="operations" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="operations" /> 为 <see langword="null" /> 时引发。</para>
        /// </exception>
        /// <exception cref="JsonPatchException">
        ///     <para xml:lang="en">Thrown when an operation is invalid or cannot be applied.</para>
        ///     <para xml:lang="zh-CN">当某项操作无效或无法应用时引发。</para>
        /// </exception>
        public static JsonNode? Apply(JsonNode? target, IEnumerable<JsonPatchOperation> operations)
        {
            ArgumentNullException.ThrowIfNull(operations);

            var root = target?.DeepClone();
            return operations.Aggregate(root, ApplyOne);
        }

        private static JsonNode? ApplyOne(JsonNode? root, JsonPatchOperation op)
        {
            if (op == null)
                throw new JsonPatchException("JSON Patch operations cannot be null.");

            var operation = op.Op
                            ?? throw new JsonPatchException("Missing required member 'op'.");
            var path = op.Path
                       ?? throw new JsonPatchException("Missing required member 'path'.");
            var segments = ParsePointer(path, "path");

            switch (operation)
            {
                case "add":
                    return Add(root, path, segments, op.Value);
                case "remove":
                    return Remove(root, path, segments);
                case "replace":
                    return Replace(root, path, segments, op.Value);
                case "move":
                    return Move(root, path, segments, op.From);
                case "copy":
                    return Copy(root, path, segments, op.From);
                case "test":
                    Test(root, path, segments, op.Value);
                    return root;
                default:
                    throw new JsonPatchException($"Unsupported JSON Patch operation: '{op.Op}'.");
            }
        }

        private static JsonNode? Add(
            JsonNode? root,
            string path,
            IReadOnlyList<string> segments,
            JsonNode? value)
        {
            if (segments.Count == 0)
                return value?.DeepClone();

            var (parent, segment) = ResolveParent(root, path, segments);
            switch (parent)
            {
                case JsonObject obj:
                    obj[segment] = value?.DeepClone();
                    return root;
                case JsonArray arr when segment == "-":
                    arr.Add(value?.DeepClone());
                    return root;
                case JsonArray arr:
                {
                    if (!TryParseArrayIndex(segment, out var idx) || idx > arr.Count)
                        throw new JsonPatchException($"Invalid array index for add: '{segment}'.");

                    arr.Insert(idx, value?.DeepClone());
                    return root;
                }
                default:
                    throw new JsonPatchException($"Cannot add at path '{path}': parent is not a container.");
            }
        }

        private static JsonNode? Remove(JsonNode? root, string path, IReadOnlyList<string> segments)
        {
            if (segments.Count == 0)
                return null;

            var (parent, segment) = ResolveParent(root, path, segments);
            switch (parent)
            {
                case JsonObject obj when !obj.Remove(segment):
                    throw new JsonPatchException($"Path not found for remove: '{path}'.");
                case JsonObject:
                    return root;
                case JsonArray arr:
                {
                    if (!TryParseArrayIndex(segment, out var idx) || idx >= arr.Count)
                        throw new JsonPatchException($"Invalid array index for remove: '{segment}'.");

                    arr.RemoveAt(idx);
                    return root;
                }
                default:
                    throw new JsonPatchException($"Cannot remove at path '{path}': parent is not a container.");
            }
        }

        private static JsonNode? Replace(
            JsonNode? root,
            string path,
            IReadOnlyList<string> segments,
            JsonNode? value)
        {
            if (segments.Count == 0)
                return value?.DeepClone();

            var (parent, segment) = ResolveParent(root, path, segments);
            switch (parent)
            {
                case JsonObject obj when !obj.ContainsKey(segment):
                    throw new JsonPatchException($"Path not found for replace: '{path}'.");
                case JsonObject obj:
                    obj[segment] = value?.DeepClone();
                    return root;
                case JsonArray arr:
                {
                    if (!TryParseArrayIndex(segment, out var idx) || idx >= arr.Count)
                        throw new JsonPatchException($"Invalid array index for replace: '{segment}'.");

                    arr[idx] = value?.DeepClone();
                    return root;
                }
                default:
                    throw new JsonPatchException($"Cannot replace at path '{path}': parent is not a container.");
            }
        }

        private static JsonNode? Move(
            JsonNode? root,
            string path,
            IReadOnlyList<string> pathSegments,
            string? fromRaw)
        {
            if (fromRaw == null)
                throw new JsonPatchException("Missing 'from' for move operation.");

            var fromSegments = ParsePointer(fromRaw, "from");
            if (IsProperPrefix(fromSegments, pathSegments))
                throw new JsonPatchException("The 'path' of a move operation cannot be a child of its 'from' path.");

            var source = GetRequired(root, fromRaw, fromSegments)?.DeepClone();
            root = Remove(root, fromRaw, fromSegments);
            return Add(root, path, pathSegments, source);
        }

        private static JsonNode? Copy(
            JsonNode? root,
            string path,
            IReadOnlyList<string> pathSegments,
            string? fromRaw)
        {
            if (fromRaw == null)
                throw new JsonPatchException("Missing 'from' for copy operation.");

            var fromSegments = ParsePointer(fromRaw, "from");
            var source = GetRequired(root, fromRaw, fromSegments)?.DeepClone();
            return Add(root, path, pathSegments, source);
        }

        private static void Test(
            JsonNode? root,
            string path,
            IReadOnlyList<string> segments,
            JsonNode? expected)
        {
            if (!TryGetAtPath(root, segments, out var actual) || !JsonNode.DeepEquals(actual, expected))
                throw new JsonPatchException($"Test operation failed at '{path}'.");
        }

        private static JsonNode? GetRequired(
            JsonNode? root,
            string path,
            IReadOnlyList<string> segments)
        {
            return TryGetAtPath(root, segments, out var value)
                ? value
                : throw new JsonPatchException($"Path not found: '{path}'.");
        }

        private static (JsonNode parent, string segment) ResolveParent(
            JsonNode? root,
            string path,
            IReadOnlyList<string> segments)
        {
            if (segments.Count == 0)
                throw new JsonPatchException($"Invalid path: '{path}'.");

            var current = root
                          ?? throw new JsonPatchException(
                              $"Cannot traverse path '{path}': encountered a non-container node.");
            for (var i = 0; i < segments.Count - 1; i++)
            {
                var seg = segments[i];

                switch (current)
                {
                    case JsonObject obj when obj.TryGetPropertyValue(seg, out var child):
                    {
                        current = child
                                  ?? throw new JsonPatchException(
                                      $"Cannot traverse path '{path}': encountered a non-container node.");
                        break;
                    }
                    case JsonObject:
                        throw new JsonPatchException($"Path not found: '{path}'.");
                    case JsonArray arr:
                    {
                        if (!TryParseArrayIndex(seg, out var idx) || idx >= arr.Count)
                            throw new JsonPatchException($"Invalid array index: '{seg}'.");

                        current = arr[idx]
                                  ?? throw new JsonPatchException(
                                      $"Cannot traverse path '{path}': encountered a non-container node.");
                        break;
                    }
                    default:
                        throw new JsonPatchException(
                            $"Cannot traverse path '{path}': encountered a non-container node.");
                }
            }

            return (current, segments[^1]);
        }

        private static bool TryGetAtPath(
            JsonNode? root,
            IReadOnlyList<string> segments,
            out JsonNode? value)
        {
            value = root;
            foreach (var segment in segments)
                switch (value)
                {
                    case JsonObject obj when obj.TryGetPropertyValue(segment, out var child):
                        value = child;
                        break;
                    case JsonArray arr
                        when TryParseArrayIndex(segment, out var index) && index < arr.Count:
                        value = arr[index];
                        break;
                    default:
                        value = null;
                        return false;
                }

            return true;
        }

        private static string[] ParsePointer(string pointer, string memberName)
        {
            if (pointer.Length == 0)
                return [];
            if (pointer[0] != '/')
                throw new JsonPatchException(
                    $"Member '{memberName}' must be an RFC 6901 JSON Pointer.");

            return
            [
                .. pointer[1..]
                    .Split('/')
                    .Select(segment => DecodePointerSegment(segment, memberName)),
            ];
        }

        private static string DecodePointerSegment(string segment, string memberName)
        {
            if (!segment.Contains('~'))
                return segment;

            var decoded = new StringBuilder(segment.Length);
            for (var i = 0; i < segment.Length; i++)
            {
                var current = segment[i];
                if (current != '~')
                {
                    decoded.Append(current);
                    continue;
                }

                if (++i >= segment.Length)
                    throw new JsonPatchException(
                        $"Member '{memberName}' contains an invalid JSON Pointer escape.");

                decoded.Append(segment[i] switch
                {
                    '0' => '~',
                    '1' => '/',
                    _ => throw new JsonPatchException(
                        $"Member '{memberName}' contains an invalid JSON Pointer escape."),
                });
            }

            return decoded.ToString();
        }

        private static bool TryParseArrayIndex(string segment, out int index)
        {
            index = 0;
            if (segment.Length == 0 || (segment.Length > 1 && segment[0] == '0'))
                return false;

            foreach (var character in segment)
            {
                if (character is < '0' or > '9')
                    return false;

                var digit = character - '0';
                if (index > (int.MaxValue - digit) / 10)
                    return false;

                index = index * 10 + digit;
            }

            return true;
        }

        private static bool IsProperPrefix(
            IReadOnlyList<string> candidate,
            IReadOnlyList<string> path)
        {
            if (candidate.Count >= path.Count)
                return false;

            // Avoid iterator allocation on this validation hot path.
            // ReSharper disable once LoopCanBeConvertedToQuery
            for (var i = 0; i < candidate.Count; i++)
                if (!string.Equals(candidate[i], path[i], StringComparison.Ordinal))
                    return false;

            return true;
        }

        private static IEnumerable<JsonPatchOperation> ParseOperations(JsonArray arr)
        {
            foreach (var node in arr)
            {
                if (node is not JsonObject o)
                    throw new JsonPatchException("JSON Patch array elements must be objects.");

                var op = ReadRequiredString(o, "op");
                var path = ReadRequiredString(o, "path");
                string? from = null;
                JsonNode? value = null;
                switch (op)
                {
                    case "add":
                    case "replace":
                    case "test":
                        if (!o.TryGetPropertyValue("value", out value))
                            throw new JsonPatchException($"Missing required member 'value' for '{op}' operation.");
                        break;
                    case "move":
                    case "copy":
                        from = ReadRequiredString(o, "from");
                        break;
                }

                yield return new(op, path, from, value?.DeepClone());
            }
        }

        private static string ReadRequiredString(JsonObject obj, string key)
        {
            if (!obj.TryGetPropertyValue(key, out var n) || n is not JsonValue v)
                throw new JsonPatchException($"Missing required member '{key}'.");

            try
            {
                return v.GetValue<string>();
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                throw new JsonPatchException($"Member '{key}' must be a string.");
            }
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Represents a single RFC 6902 JSON Patch operation object.</para>
    ///     <para xml:lang="zh-CN">表示单个 RFC 6902 JSON 补丁操作对象。</para>
    /// </summary>
    /// <param name="Op">
    ///     <para xml:lang="en">
    ///         Operation verb (<c>add</c>, <c>remove</c>, <c>replace</c>, <c>move</c>, <c>copy</c>, or <c>test</c>).
    ///     </para>
    ///     <para xml:lang="zh-CN">操作类型（<c>add</c>、<c>remove</c>、<c>replace</c>、<c>move</c>、<c>copy</c> 或 <c>test</c>）。</para>
    /// </param>
    /// <param name="Path">
    ///     <para xml:lang="en">Target RFC 6901 JSON Pointer path to modify or test.</para>
    ///     <para xml:lang="zh-CN">要修改或校验的目标 RFC 6901 JSON 指针路径。</para>
    /// </param>
    /// <param name="From">
    ///     <para xml:lang="en">
    ///         Source RFC 6901 JSON Pointer path required by <c>move</c> and <c>copy</c> operations, or
    ///         <see langword="null" /> when not applicable.
    ///     </para>
    ///     <para xml:lang="zh-CN"><c>move</c> 和 <c>copy</c> 操作所需的源 RFC 6901 JSON 指针路径；不适用时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="Value">
    ///     <para xml:lang="en">
    ///         Value payload used by <c>add</c>, <c>replace</c>, and <c>test</c> operations, or <see langword="null" />
    ///         for a JSON null value or operations without a value payload.
    ///     </para>
    ///     <para xml:lang="zh-CN"><c>add</c>、<c>replace</c> 和 <c>test</c> 操作使用的值载荷；表示 JSON 空值或无需值载荷的操作时为 <see langword="null" />。</para>
    /// </param>
    public sealed record JsonPatchOperation(string Op, string Path, string? From = null, JsonNode? Value = null);

    /// <summary>
    ///     <para xml:lang="en">Represents an error raised when a JSON Patch cannot be applied.</para>
    ///     <para xml:lang="zh-CN">表示无法应用 JSON 补丁时引发的错误。</para>
    /// </summary>
    public sealed class JsonPatchException : Exception
    {
        /// <summary>
        ///     <para xml:lang="en">Initializes a new <see cref="JsonPatchException" /> with an error description.</para>
        ///     <para xml:lang="zh-CN">使用错误描述初始化新的 <see cref="JsonPatchException" />。</para>
        /// </summary>
        /// <param name="message">
        ///     <para xml:lang="en">Message describing why the JSON Patch operation could not be applied.</para>
        ///     <para xml:lang="zh-CN">描述 JSON 补丁操作无法应用原因的消息。</para>
        /// </param>
        public JsonPatchException(string message) : base(message)
        {
        }
    }
}

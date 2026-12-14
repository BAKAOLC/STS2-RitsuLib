using System.Text.Json.Nodes;

namespace STS2RitsuLib.Utils.Json
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides RFC 6901 JSON Pointer helpers for <see cref="JsonNode" /> DOM navigation and mutation.
    ///         The empty string selects the document root; <c>/</c> selects an object member whose key is empty.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为 <see cref="JsonNode" /> DOM 导航和修改提供 RFC 6901 JSON 指针辅助方法。空字符串选择文档根；
    ///         <c>/</c> 选择键为空字符串的对象成员。
    ///     </para>
    /// </summary>
    public static class JsonPointer
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Checks whether <paramref name="pointer" /> is <see langword="null" />, empty, or whitespace-only and
        ///         therefore selects the document root.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         检查 <paramref name="pointer" /> 是否为 <see langword="null" />、空字符串或仅包含空白字符，从而选择文档根。
        ///     </para>
        /// </summary>
        /// <param name="pointer">
        ///     <para xml:lang="en">Candidate JSON Pointer string to inspect.</para>
        ///     <para xml:lang="zh-CN">要检查的候选 JSON 指针字符串。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when <paramref name="pointer" /> selects the document root; otherwise
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">当 <paramref name="pointer" /> 选择文档根时返回 <see langword="true" />；否则返回 <see langword="false" />。</para>
        /// </returns>
        public static bool IsRoot(string? pointer)
        {
            if (string.IsNullOrEmpty(pointer))
                return true;

            var t = pointer.Trim();
            return t.Length == 0;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Normalizes a JSON Pointer fragment for DOM navigation. Empty input remains empty; authors may
        ///         omit the leading slash for non-root pointers.
        ///     </para>
        ///     <para xml:lang="zh-CN">规范化用于 DOM 导航的 JSON 指针片段。空输入保持为空；非根指针编写时可省略前导斜杠。</para>
        /// </summary>
        /// <param name="rawPointer">
        ///     <para xml:lang="en">Raw JSON Pointer string, optionally omitting the leading slash or having surrounding whitespace.</para>
        ///     <para xml:lang="zh-CN">原始 JSON 指针字符串，可省略前导斜杠或包含首尾空白字符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see cref="string.Empty" /> for root pointers, or a trimmed pointer guaranteed to start with <c>/</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">根指针返回 <see cref="string.Empty" />；非根指针返回去除首尾空白且以 <c>/</c> 开头的字符串。</para>
        /// </returns>
        public static string Normalize(string rawPointer)
        {
            var t = rawPointer.Trim();
            if (t.Length == 0)
                return string.Empty;

            return t.StartsWith('/') ? t : "/" + t;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Resolves a node under <paramref name="root" /> by JSON Pointer, or returns
        ///         <see langword="null" /> when no node exists at the pointer.
        ///     </para>
        ///     <para xml:lang="zh-CN">通过 JSON 指针解析 <paramref name="root" /> 下的节点；该指针位置不存在节点时返回 <see langword="null" />。</para>
        /// </summary>
        /// <param name="root">
        ///     <para xml:lang="en">Root JSON node to traverse from.</para>
        ///     <para xml:lang="zh-CN">开始遍历的根 JSON 节点。</para>
        /// </param>
        /// <param name="jsonPointer">
        ///     <para xml:lang="en">
        ///         RFC 6901 JSON Pointer selecting the target node; an empty or whitespace-only pointer selects
        ///         <paramref name="root" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">选择目标节点的 RFC 6901 JSON 指针；空字符串或仅包含空白字符时选择 <paramref name="root" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The resolved <see cref="JsonNode" />, or <see langword="null" /> when any segment along the path is
        ///         missing or cannot be traversed.
        ///     </para>
        ///     <para xml:lang="zh-CN">解析到的 <see cref="JsonNode" />；当路径上的任意段缺失或无法遍历时返回 <see langword="null" />。</para>
        /// </returns>
        public static JsonNode? Get(JsonNode root, string jsonPointer)
        {
            if (IsRoot(jsonPointer))
                return root;

            var current = root;
            foreach (var seg in EnumerateSegments(jsonPointer))
                switch (current)
                {
                    case JsonObject obj:
                    {
                        if (!obj.TryGetPropertyValue(seg, out current))
                            return null;
                        break;
                    }
                    case JsonArray arr when int.TryParse(seg, out var idx) && idx >= 0 && idx < arr.Count:
                        current = arr[idx];
                        break;
                    default:
                        return null;
                }

            return current;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Sets <paramref name="value" /> at <paramref name="jsonPointer" /> under an object root. A
        ///         <see langword="null" /> value removes a targeted object property; the empty pointer replaces or
        ///         clears the root object's members.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在对象根下的 <paramref name="jsonPointer" /> 位置设置 <paramref name="value" />。
        ///         <see langword="null" /> 值会移除目标对象属性；空指针会替换或清空根对象的成员。
        ///     </para>
        /// </summary>
        /// <param name="documentRoot">
        ///     <para xml:lang="en">Root <see cref="JsonObject" /> to mutate in place.</para>
        ///     <para xml:lang="zh-CN">要原地修改的根 <see cref="JsonObject" />。</para>
        /// </param>
        /// <param name="jsonPointer">
        ///     <para xml:lang="en">
        ///         Target RFC 6901 JSON Pointer; missing intermediate containers along the path are created as objects.
        ///     </para>
        ///     <para xml:lang="zh-CN">目标 RFC 6901 JSON 指针；路径上缺失的中间容器会自动创建为对象。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">
        ///         Node to deep-clone and assign at the target path, or <see langword="null" /> to remove a targeted
        ///         object property, clear <paramref name="documentRoot" />, or write a JSON null array element.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         要深拷贝并写入目标路径的节点；传入 <see langword="null" /> 时会移除目标对象属性、清空
        ///         <paramref name="documentRoot" /> 或将数组元素设为 JSON 空值。
        ///     </para>
        /// </param>
        public static void Set(JsonObject documentRoot, string jsonPointer, JsonNode? value)
        {
            if (IsRoot(jsonPointer))
            {
                switch (value)
                {
                    case JsonObject obj:
                    {
                        documentRoot.Clear();
                        foreach (var p in obj)
                            documentRoot[p.Key] = p.Value?.DeepClone();
                        break;
                    }
                    case null:
                        documentRoot.Clear();
                        break;
                }

                return;
            }

            var segments = EnumerateSegments(jsonPointer).ToArray();
            if (segments.Length == 0)
                return;

            JsonNode? parent = documentRoot;
            for (var i = 0; i < segments.Length - 1; i++)
            {
                var seg = segments[i];
                parent = EnsureWalk(parent, seg);
                if (parent == null)
                    return;
            }

            var last = segments[^1];
            switch (parent)
            {
                case JsonObject po when value == null:
                    po.Remove(last);
                    break;
                case JsonObject po:
                    po[last] = value.DeepClone();
                    break;
                case JsonArray pa when int.TryParse(last, out var ix):
                {
                    while (pa.Count <= ix)
                        pa.Add(null);

                    pa[ix] = value?.DeepClone();
                    break;
                }
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Enumerates decoded JSON Pointer segments. In particular, <c>/</c> yields one empty segment.</para>
        ///     <para xml:lang="zh-CN">枚举已解码的 JSON 指针段。特别地，<c>/</c> 会产生一个空段。</para>
        /// </summary>
        /// <param name="jsonPointer">
        ///     <para xml:lang="en">JSON Pointer string whose reference tokens should be split and decoded.</para>
        ///     <para xml:lang="zh-CN">要拆分并解码引用段的 JSON 指针字符串。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         Decoded reference tokens in traversal order, or an empty sequence when <paramref name="jsonPointer" />
        ///         selects the document root.
        ///     </para>
        ///     <para xml:lang="zh-CN">按遍历顺序排列的已解码引用段；当 <paramref name="jsonPointer" /> 选择文档根时返回空序列。</para>
        /// </returns>
        public static IEnumerable<string> EnumerateSegments(string jsonPointer)
        {
            var t = jsonPointer.TrimStart();
            if (t.Length == 0)
                yield break;

            if (t[0] == '/')
                t = t[1..];

            foreach (var seg in t.Split('/'))
                yield return DecodeSegment(seg);
        }

        /// <summary>
        ///     <para xml:lang="en">Decodes the RFC 6901 <c>~0</c> and <c>~1</c> segment escapes.</para>
        ///     <para xml:lang="zh-CN">解码 RFC 6901 的 <c>~0</c> 和 <c>~1</c> 段转义。</para>
        /// </summary>
        /// <param name="segment">
        ///     <para xml:lang="en">Escaped RFC 6901 JSON Pointer reference token.</para>
        ///     <para xml:lang="zh-CN">已转义的 RFC 6901 JSON 指针引用段。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         Unescaped token with <c>~1</c> replaced by <c>/</c> and <c>~0</c> replaced by <c>~</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">将 <c>~1</c> 替换为 <c>/</c>、将 <c>~0</c> 替换为 <c>~</c> 后的反转义段。</para>
        /// </returns>
        public static string DecodeSegment(string segment)
        {
            return segment.Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal);
        }

        private static JsonNode? EnsureWalk(JsonNode parent, string segment)
        {
            switch (parent)
            {
                case JsonObject o when o.TryGetPropertyValue(segment, out var child) && child != null:
                    return child;
                case JsonObject o:
                {
                    var created = new JsonObject();
                    o[segment] = created;
                    return created;
                }
                case JsonArray a when int.TryParse(segment, out var ix):
                {
                    while (a.Count <= ix)
                        a.Add(null);

                    if (a[ix] is JsonObject jo)
                        return jo;

                    var no = new JsonObject();
                    a[ix] = no;
                    return no;
                }
                default:
                    return null;
            }
        }
    }
}

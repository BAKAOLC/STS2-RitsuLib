using System.Text.Json;

namespace STS2RitsuLib.Ui.Shell.Theme
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Flattens both streamlined v2 and legacy W3C Design Tokens Format Module JSON objects into a
    ///         canonical flat dotted-path token table while preserving group/leaf replacement semantics.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         将精简 v2 格式与旧版 W3C 设计令牌格式模块 JSON 对象扁平化到规范点分路径令牌表中，
    ///         并保持组与叶之间的完整替换语义。
    ///     </para>
    /// </summary>
    internal static class RitsuShellThemeMerger
    {
        private static readonly (string LegacyPrefix, string CanonicalPrefix)[] PrefixAliases =
        [
            ("core.color.scheme.", "palette."),
            ("core.color.fixed.", "palette."),
            ("semantic.color.palette.", "semantic.palette."),
            ("semantic.color.shadow.", "semantic.shadow."),
            ("semantic.color.text.", "text."),
            ("semantic.color.surface.", "surface."),
            ("semantic.metrics.", "metrics."),
            ("semantic.fontSize.", "fontSize."),
            ("semantic.fontFamily.", "fontFamily."),
            ("semantic.state.", "state."),
        ];

        internal static void FlattenInto(
            Dictionary<string, object?> target,
            string rootPrefix,
            JsonElement element)
        {
            if (element.ValueKind != JsonValueKind.Object)
                return;

            var ancestorPrefixes = BuildStrictAncestorPrefixIndex(target);
            FlattenObject(target, ancestorPrefixes, rootPrefix, element);
        }

        internal static void FlattenInto(
            Dictionary<string, object?> target,
            HashSet<string> ancestorPrefixes,
            string rootPrefix,
            JsonElement element)
        {
            if (element.ValueKind != JsonValueKind.Object)
                return;

            FlattenObject(target, ancestorPrefixes, rootPrefix, element);
        }

        internal static HashSet<string> BuildPrefixIndex(Dictionary<string, object?> tokens)
        {
            var prefixes = new HashSet<string>(tokens.Count * 2, StringComparer.Ordinal);
            foreach (var key in tokens.Keys)
                AddPrefixes(prefixes, key);
            return prefixes;
        }

        internal static string CanonicalizePath(string path)
        {
            if (string.IsNullOrEmpty(path))
                return path;

            foreach (var (legacyPrefix, canonicalPrefix) in PrefixAliases)
                if (path.StartsWith(legacyPrefix, StringComparison.Ordinal))
                    return string.Concat(canonicalPrefix, path.AsSpan(legacyPrefix.Length));

            return path;
        }

        internal static bool TryCanonicalizeSpan(ReadOnlySpan<char> path, Span<char> destination, out int written)
        {
            foreach (var (legacyPrefix, canonicalPrefix) in PrefixAliases)
            {
                if (!path.StartsWith(legacyPrefix, StringComparison.Ordinal))
                    continue;

                var suffix = path[legacyPrefix.Length..];
                var total = canonicalPrefix.Length + suffix.Length;
                if (destination.Length < total)
                {
                    written = 0;
                    return false;
                }

                canonicalPrefix.AsSpan().CopyTo(destination);
                suffix.CopyTo(destination[canonicalPrefix.Length..]);
                written = total;
                return true;
            }

            if (destination.Length < path.Length)
            {
                written = 0;
                return false;
            }

            path.CopyTo(destination);
            written = path.Length;
            return true;
        }

        private static void FlattenObject(
            Dictionary<string, object?> target,
            HashSet<string> ancestorPrefixes,
            string prefix,
            JsonElement obj)
        {
            foreach (var pair in obj.EnumerateObject())
            {
                var name = pair.Name;
                if (name.Length > 0 && name[0] == '$')
                    continue;

                var value = pair.Value;
                var rawPath = prefix.Length == 0 ? name : string.Concat(prefix, ".", name);

                if (value.ValueKind == JsonValueKind.Object)
                {
                    if (value.TryGetProperty("$value", out var leafValue))
                    {
                        WriteLeaf(target, ancestorPrefixes, rawPath, ClonePrimitive(leafValue));
                        continue;
                    }

                    var canonicalGroup = CanonicalizePath(rawPath);
                    target.Remove(canonicalGroup);
                    FlattenObject(target, ancestorPrefixes, rawPath, value);
                    continue;
                }

                WriteLeaf(target, ancestorPrefixes, rawPath, ClonePrimitive(value));
            }
        }

        private static void WriteLeaf(
            Dictionary<string, object?> target,
            HashSet<string> ancestorPrefixes,
            string rawPath,
            object? value)
        {
            var canonical = CanonicalizePath(rawPath);
            RemoveConflictingAncestorsAndDescendants(target, ancestorPrefixes, canonical);
            target[canonical] = value;
            AddStrictAncestorPrefixes(ancestorPrefixes, canonical);
        }

        private static void RemoveConflictingAncestorsAndDescendants(
            Dictionary<string, object?> target,
            HashSet<string> ancestorPrefixes,
            string canonical)
        {
            var dot = canonical.LastIndexOf('.');
            while (dot > 0)
            {
                target.Remove(canonical[..dot]);
                dot = canonical.LastIndexOf('.', dot - 1);
            }

            if (!ancestorPrefixes.Contains(canonical))
                return;

            var prefixWithDot = canonical + ".";
            List<string>? toRemove = null;
            foreach (var existingKey in target.Keys)
            {
                if (!existingKey.StartsWith(prefixWithDot, StringComparison.Ordinal))
                    continue;

                toRemove ??= [];
                toRemove.Add(existingKey);
            }

            ancestorPrefixes.Remove(canonical);
            if (toRemove == null)
                return;

            foreach (var key in toRemove)
                target.Remove(key);
        }

        private static HashSet<string> BuildStrictAncestorPrefixIndex(Dictionary<string, object?> tokens)
        {
            var prefixes = new HashSet<string>(tokens.Count, StringComparer.Ordinal);
            foreach (var key in tokens.Keys)
                AddStrictAncestorPrefixes(prefixes, key);
            return prefixes;
        }

        private static void AddStrictAncestorPrefixes(HashSet<string> prefixes, string canonical)
        {
            var dot = canonical.LastIndexOf('.');
            while (dot > 0)
            {
                if (!prefixes.Add(canonical[..dot]))
                    break;

                dot = canonical.LastIndexOf('.', dot - 1);
            }
        }

        private static void AddPrefixes(HashSet<string> prefixes, string canonical)
        {
            prefixes.Add(canonical);
            var dot = canonical.LastIndexOf('.');
            while (dot > 0)
            {
                if (!prefixes.Add(canonical[..dot]))
                    break;

                dot = canonical.LastIndexOf('.', dot - 1);
            }
        }

        private static object? ClonePrimitive(JsonElement element)
        {
            return element.ValueKind switch
            {
                JsonValueKind.String => element.GetString(),
                JsonValueKind.Number => element.TryGetInt64(out var l) ? l : element.GetDouble(),
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                JsonValueKind.Null => null,
                _ => element.Clone(),
            };
        }
    }
}

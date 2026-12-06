namespace STS2RitsuLib.Ui.Shell.Theme
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Resolves whole-value token references such as <c>{palette.accent}</c> or
    ///         <c>{core.color.scheme.accent}</c> in a flat canonical token table without regex allocations.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在扁平规范令牌表中无正则分配地解析整值令牌引用（例如 <c>{palette.accent}</c> 或
    ///         <c>{core.color.scheme.accent}</c>）。
    ///     </para>
    /// </summary>
    internal static class RitsuShellThemeReferenceResolver
    {
        public static void ResolveAll(Dictionary<string, object?> tokens, IList<string> errors)
        {
            ResolvePass(tokens, errors, reportMissing: true);
        }

        internal static void ResolveAvailable(Dictionary<string, object?> tokens)
        {
            ResolvePass(tokens, null, reportMissing: false);
        }

        internal static List<(string Key, string RawRef)> CollectReferenceEntries(Dictionary<string, object?> tokens)
        {
            var refs = new List<(string Key, string RawRef)>();
            foreach (var pair in tokens)
                if (pair.Value is string s && TryParseReference(s, out _))
                    refs.Add((pair.Key, s));
            return refs;
        }

        internal static bool TryParseReference(string raw, out string canonicalRefPath)
        {
            canonicalRefPath = "";
            var trimmed = raw.AsSpan().Trim();
            if (trimmed.Length < 3 || trimmed[0] != '{' || trimmed[^1] != '}')
                return false;

            var inner = trimmed[1..^1].Trim();
            if (inner.IsEmpty || inner.IndexOfAny('{', '}') >= 0)
                return false;

            canonicalRefPath = RitsuShellThemeMerger.CanonicalizePath(inner.ToString());
            return true;
        }

        private static void ResolvePass(
            Dictionary<string, object?> tokens,
            IList<string>? errors,
            bool reportMissing)
        {
            if (tokens.Count == 0)
                return;

            var resolved = new HashSet<string>(tokens.Count, StringComparer.Ordinal);
            var visiting = new HashSet<string>(StringComparer.Ordinal);
            var keys = tokens.Keys.ToArray();

            foreach (var key in keys)
                ResolveKey(tokens, key, resolved, visiting, errors, reportMissing);
        }

        private static object? ResolveKey(
            Dictionary<string, object?> tokens,
            string key,
            HashSet<string> resolved,
            HashSet<string> visiting,
            IList<string>? errors,
            bool reportMissing)
        {
            if (!tokens.TryGetValue(key, out var value))
                return null;

            if (resolved.Contains(key))
                return value;

            if (value is not string s || !TryParseReference(s, out var refPath))
            {
                resolved.Add(key);
                return value;
            }

            if (!visiting.Add(key))
            {
                errors?.Add($"Theme reference cycle at '{key}'.");
                return value;
            }

            try
            {
                if (!tokens.ContainsKey(refPath))
                {
                    if (reportMissing)
                        errors?.Add($"Theme reference '{refPath}' (from '{key}') did not resolve to a token.");
                    return value;
                }

                var targetValue = ResolveKey(tokens, refPath, resolved, visiting, errors, reportMissing);
                if (!reportMissing && targetValue is string pending && TryParseReference(pending, out _))
                    return value;

                tokens[key] = targetValue;
                resolved.Add(key);
                return targetValue;
            }
            finally
            {
                visiting.Remove(key);
            }
        }
    }
}

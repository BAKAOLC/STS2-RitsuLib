using Godot;

namespace STS2RitsuLib.Ui.Shell.Theme
{
    /// <summary>
    ///     <para xml:lang="en">Stores resolved left, top, right, and bottom edge values.</para>
    ///     <para xml:lang="zh-CN">存储已解析的左、上、右、下边缘值。</para>
    /// </summary>
    /// <param name="Left">
    ///     <para xml:lang="en">The signed pixel value for the left edge.</para>
    ///     <para xml:lang="zh-CN">左边缘的有符号像素值。</para>
    /// </param>
    /// <param name="Top">
    ///     <para xml:lang="en">The signed pixel value for the top edge.</para>
    ///     <para xml:lang="zh-CN">上边缘的有符号像素值。</para>
    /// </param>
    /// <param name="Right">
    ///     <para xml:lang="en">The signed pixel value for the right edge.</para>
    ///     <para xml:lang="zh-CN">右边缘的有符号像素值。</para>
    /// </param>
    /// <param name="Bottom">
    ///     <para xml:lang="en">The signed pixel value for the bottom edge.</para>
    ///     <para xml:lang="zh-CN">下边缘的有符号像素值。</para>
    /// </param>
    public readonly record struct BoxEdges(int Left, int Top, int Right, int Bottom);

    /// <summary>
    ///     <para xml:lang="en">
    ///         Stores the resolved top-left, top-right, bottom-right, and bottom-left corner radii of a
    ///         <see cref="StyleBoxFlat" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         存储 <see cref="StyleBoxFlat" /> 已解析的左上、右上、右下及左下圆角半径。
    ///     </para>
    /// </summary>
    /// <param name="TopLeft">
    ///     <para xml:lang="en">The signed pixel radius for the top-left corner.</para>
    ///     <para xml:lang="zh-CN">左上角的有符号像素半径。</para>
    /// </param>
    /// <param name="TopRight">
    ///     <para xml:lang="en">The signed pixel radius for the top-right corner.</para>
    ///     <para xml:lang="zh-CN">右上角的有符号像素半径。</para>
    /// </param>
    /// <param name="BottomRight">
    ///     <para xml:lang="en">The signed pixel radius for the bottom-right corner.</para>
    ///     <para xml:lang="zh-CN">右下角的有符号像素半径。</para>
    /// </param>
    /// <param name="BottomLeft">
    ///     <para xml:lang="en">The signed pixel radius for the bottom-left corner.</para>
    ///     <para xml:lang="zh-CN">左下角的有符号像素半径。</para>
    /// </param>
    public readonly record struct BoxCorners(int TopLeft, int TopRight, int BottomRight, int BottomLeft);

    /// <summary>
    ///     <para xml:lang="en">
    ///         Resolves optional layout tokens against fallback values for the current shell theme.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         根据当前 Shell 主题解析可选布局令牌，并在令牌不可用时使用备用值。
    ///     </para>
    /// </summary>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         Queries do not change the selected theme. Each snapshot caches at most 4096 box results;
    ///         additional results are computed without caching. Paths must be nonblank and at most 512 characters.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         查询不会更改当前选中的主题。每个主题快照最多缓存 4096 组边缘和圆角结果，超出部分会直接计算而不缓存。
    ///         所有令牌路径均不得为空白，且长度不得超过 512 个字符。
    ///     </para>
    /// </remarks>
    public static class RitsuShellThemeLayoutResolver
    {
        private const int MaxPathLength = 512;
        private const int StackPathBufferLength = 544;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Resolves and rounds an integer token at <paramref name="path" /> using midpoint-to-even rounding;
        ///         missing or unrepresentable values fall back to <paramref name="fallback" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         解析 <paramref name="path" /> 处的整数令牌并按中点向偶数舍入；缺失或无法表示的值回退为
        ///         <paramref name="fallback" />。
        ///     </para>
        /// </summary>
        /// <param name="path">
        ///     <para xml:lang="en">Nonblank token path, at most 512 characters.</para>
        ///     <para xml:lang="zh-CN">非空白令牌路径，最多 512 个字符。</para>
        /// </param>
        /// <param name="fallback">
        ///     <para xml:lang="en">Signed fallback value.</para>
        ///     <para xml:lang="zh-CN">有符号备用值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Resolved integer or fallback.</para>
        ///     <para xml:lang="zh-CN">已解析的整数或备用值。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <paramref name="path" /> is <see langword="null" />, blank, or longer than 512 characters.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="path" /> 为 <see langword="null" />、空白或超过 512 个字符。
        ///     </para>
        /// </exception>
        public static int ResolveInt(string path, int fallback)
        {
            return ResolveInt(RitsuShellTheme.Current, path, fallback);
        }

        internal static int ResolveInt(RitsuShellTheme theme, string path, int fallback)
        {
            ValidatePath(path);
            return ReadInt(theme, path.AsSpan(), fallback);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Resolves a finite <see cref="float" /> token at <paramref name="path" />; missing or
        ///         unrepresentable values fall back to <paramref name="fallback" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         解析 <paramref name="path" /> 处的有限 <see cref="float" /> 令牌；缺失或无法表示的值回退为
        ///         <paramref name="fallback" />。
        ///     </para>
        /// </summary>
        /// <param name="path">
        ///     <para xml:lang="en">Nonblank token path, at most 512 characters.</para>
        ///     <para xml:lang="zh-CN">非空白令牌路径，最多 512 个字符。</para>
        /// </param>
        /// <param name="fallback">
        ///     <para xml:lang="en">Finite fallback value.</para>
        ///     <para xml:lang="zh-CN">有限备用值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Resolved float or fallback.</para>
        ///     <para xml:lang="zh-CN">已解析的浮点值或备用值。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <paramref name="path" /> is <see langword="null" />, blank, or longer than 512 characters.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="path" /> 为 <see langword="null" />、空白或超过 512 个字符。
        ///     </para>
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en"><paramref name="fallback" /> is not finite.</para>
        ///     <para xml:lang="zh-CN"><paramref name="fallback" /> 不是有限浮点数。</para>
        /// </exception>
        public static float ResolveFloat(string path, float fallback)
        {
            return ResolveFloat(RitsuShellTheme.Current, path, fallback);
        }

        internal static float ResolveFloat(RitsuShellTheme theme, string path, float fallback)
        {
            ValidatePath(path);
            if (!float.IsFinite(fallback))
                throw new ArgumentOutOfRangeException(nameof(fallback));
            return ReadFloat(theme, path.AsSpan(), fallback);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Resolves edge values beneath <paramref name="basePath" /> from one theme snapshot, applying the
        ///         base value, then <c>.all</c>, then individual <c>.left</c>, <c>.top</c>, <c>.right</c>, and
        ///         <c>.bottom</c> tokens.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         从同一主题快照解析 <paramref name="basePath" /> 下的边缘值，依次应用基础值、<c>.all</c> 值以及独立的
        ///         <c>.left</c>、<c>.top</c>、<c>.right</c> 和 <c>.bottom</c> 令牌。
        ///     </para>
        /// </summary>
        /// <param name="basePath">
        ///     <para xml:lang="en">Nonblank base path, at most 512 characters.</para>
        ///     <para xml:lang="zh-CN">非空白基础路径，最多 512 个字符。</para>
        /// </param>
        /// <param name="fallbackAll">
        ///     <para xml:lang="en">Signed fallback for all edges.</para>
        ///     <para xml:lang="zh-CN">全部边缘的有符号备用值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Resolved left, top, right, and bottom values.</para>
        ///     <para xml:lang="zh-CN">已解析的左、上、右、下值。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <paramref name="basePath" /> is <see langword="null" />, blank, or longer than 512 characters.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="basePath" /> 为 <see langword="null" />、空白或超过 512 个字符。
        ///     </para>
        /// </exception>
        public static BoxEdges ResolveEdges(string basePath, int fallbackAll)
        {
            return ResolveEdges(RitsuShellTheme.Current, basePath, fallbackAll);
        }

        internal static BoxEdges ResolveEdges(RitsuShellTheme theme, string basePath, int fallbackAll)
        {
            ValidatePath(basePath);
            if (!theme.HasTokenPrefix(basePath.AsSpan()))
                return new(fallbackAll, fallbackAll, fallbackAll, fallbackAll);

            var cache = theme.LayoutCache;
            var key = new LayoutBoxKey(basePath, fallbackAll);
            if (cache.Edges.TryGetValue(key, out var cached))
                return cached;

            var value = ComputeEdges(theme, basePath.AsSpan(), fallbackAll);
            if (cache.Edges.Count + cache.Corners.Count < RitsuShellThemeLayoutCache.MaximumCachedBoxes)
                cache.Edges.TryAdd(key, value);
            return value;
        }

        internal static BoxEdges ResolveEdges(
            RitsuShellTheme theme,
            string basePath,
            int fallbackHorizontal,
            int fallbackVertical)
        {
            ValidatePath(basePath);
            if (!theme.HasTokenPrefix(basePath.AsSpan()))
                return new(fallbackHorizontal, fallbackVertical, fallbackHorizontal, fallbackVertical);

            var span = basePath.AsSpan();
            var hasUniform = TryReadUniformInt(theme, span, out var uniformValue);
            var defaultHorizontal = hasUniform ? uniformValue : fallbackHorizontal;
            var defaultVertical = hasUniform ? uniformValue : fallbackVertical;
            return new(
                ReadIntWithSuffix(theme, span, ".left", defaultHorizontal),
                ReadIntWithSuffix(theme, span, ".top", defaultVertical),
                ReadIntWithSuffix(theme, span, ".right", defaultHorizontal),
                ReadIntWithSuffix(theme, span, ".bottom", defaultVertical));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Resolves corner radii beneath <paramref name="basePath" /> from one theme snapshot, applying the
        ///         base value, then <c>.all</c>, then individual <c>.topLeft</c>, <c>.topRight</c>,
        ///         <c>.bottomRight</c>, and <c>.bottomLeft</c> tokens.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         从同一主题快照解析 <paramref name="basePath" /> 下的圆角半径，依次应用基础值、<c>.all</c> 值以及独立的
        ///         <c>.topLeft</c>、<c>.topRight</c>、<c>.bottomRight</c> 和 <c>.bottomLeft</c> 令牌。
        ///     </para>
        /// </summary>
        /// <param name="basePath">
        ///     <para xml:lang="en">The nonblank base path of the corner-radius token group, at most 512 characters.</para>
        ///     <para xml:lang="zh-CN">圆角半径令牌组的非空白基础路径，最多 512 个字符。</para>
        /// </param>
        /// <param name="fallbackUniform">
        ///     <para xml:lang="en">The value used for all corners when no applicable token exists.</para>
        ///     <para xml:lang="zh-CN">没有适用令牌时用于全部圆角的值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The resolved radii for all four corners.</para>
        ///     <para xml:lang="zh-CN">四个角的已解析半径。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <paramref name="basePath" /> is <see langword="null" />, blank, or longer than 512 characters.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="basePath" /> 为 <see langword="null" />、空白或超过 512 个字符。
        ///     </para>
        /// </exception>
        public static BoxCorners ResolveCornerRadii(string basePath, int fallbackUniform)
        {
            return ResolveCornerRadii(RitsuShellTheme.Current, basePath, fallbackUniform);
        }

        internal static BoxCorners ResolveCornerRadii(RitsuShellTheme theme, string basePath, int fallbackUniform)
        {
            ValidatePath(basePath);
            if (!theme.HasTokenPrefix(basePath.AsSpan()))
                return new(fallbackUniform, fallbackUniform, fallbackUniform, fallbackUniform);

            var cache = theme.LayoutCache;
            var key = new LayoutBoxKey(basePath, fallbackUniform);
            if (cache.Corners.TryGetValue(key, out var cached))
                return cached;

            var value = ComputeCornerRadii(theme, basePath.AsSpan(), fallbackUniform);
            if (cache.Edges.Count + cache.Corners.Count < RitsuShellThemeLayoutCache.MaximumCachedBoxes)
                cache.Corners.TryAdd(key, value);
            return value;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Resolves <c>.width</c>/<c>.height</c> followed by <c>.minWidth</c>/<c>.minHeight</c> beneath
        ///         <paramref name="basePath" /> from one theme snapshot; negative results are clamped to zero.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         从同一主题快照先解析 <paramref name="basePath" /> 下的 <c>.width</c> / <c>.height</c>，再依次应用
        ///         <c>.minWidth</c> / <c>.minHeight</c>；负值结果会被钳制为零。
        ///     </para>
        /// </summary>
        /// <param name="basePath">
        ///     <para xml:lang="en">Nonblank base path, at most 512 characters.</para>
        ///     <para xml:lang="zh-CN">非空白基础路径，最多 512 个字符。</para>
        /// </param>
        /// <param name="fallback">
        ///     <para xml:lang="en">Finite nonnegative fallback dimensions.</para>
        ///     <para xml:lang="zh-CN">有限且非负的备用尺寸。</para>
        /// </param>
        /// <param name="allowOverride">
        ///     <para xml:lang="en">
        ///         When <see langword="false" />, returns the validated <paramref name="fallback" /> without
        ///         querying theme overrides.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="false" /> 时不查询主题覆盖，直接返回经校验的 <paramref name="fallback" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Finite nonnegative dimensions.</para>
        ///     <para xml:lang="zh-CN">有限且非负的尺寸。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <paramref name="basePath" /> is <see langword="null" />, blank, or longer than 512 characters.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="basePath" /> 为 <see langword="null" />、空白或超过 512 个字符。
        ///     </para>
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en"><paramref name="fallback" /> contains a non-finite or negative component.</para>
        ///     <para xml:lang="zh-CN"><paramref name="fallback" /> 包含非有限或负值分量。</para>
        /// </exception>
        public static Vector2 ResolveMinSize(string basePath, Vector2 fallback, bool allowOverride = true)
        {
            return ResolveMinSize(RitsuShellTheme.Current, basePath, fallback, allowOverride);
        }

        internal static Vector2 ResolveMinSize(
            RitsuShellTheme theme,
            string basePath,
            Vector2 fallback,
            bool allowOverride = true)
        {
            ValidatePath(basePath);
            if (!float.IsFinite(fallback.X) || !float.IsFinite(fallback.Y) || fallback.X < 0 || fallback.Y < 0)
                throw new ArgumentOutOfRangeException(nameof(fallback));
            if (!allowOverride || !theme.HasTokenPrefix(basePath.AsSpan()))
                return fallback;

            var span = basePath.AsSpan();
            var width = ReadFloatWithSuffix(theme, span, ".width", fallback.X);
            width = ReadFloatWithSuffix(theme, span, ".minWidth", width);
            var height = ReadFloatWithSuffix(theme, span, ".height", fallback.Y);
            height = ReadFloatWithSuffix(theme, span, ".minHeight", height);
            return new(Math.Max(0, width), Math.Max(0, height));
        }

        private static BoxEdges ComputeEdges(RitsuShellTheme theme, ReadOnlySpan<char> basePath, int fallbackAll)
        {
            var all = ReadInt(theme, basePath, fallbackAll);
            all = ReadIntWithSuffix(theme, basePath, ".all", all);
            var left = ReadIntWithSuffix(theme, basePath, ".left", all);
            var top = ReadIntWithSuffix(theme, basePath, ".top", all);
            var right = ReadIntWithSuffix(theme, basePath, ".right", all);
            var bottom = ReadIntWithSuffix(theme, basePath, ".bottom", all);
            return new(left, top, right, bottom);
        }

        private static BoxCorners ComputeCornerRadii(
            RitsuShellTheme theme,
            ReadOnlySpan<char> basePath,
            int fallbackUniform)
        {
            var all = ReadInt(theme, basePath, fallbackUniform);
            all = ReadIntWithSuffix(theme, basePath, ".all", all);
            var tl = ReadIntWithSuffix(theme, basePath, ".topLeft", all);
            var tr = ReadIntWithSuffix(theme, basePath, ".topRight", all);
            var br = ReadIntWithSuffix(theme, basePath, ".bottomRight", all);
            var bl = ReadIntWithSuffix(theme, basePath, ".bottomLeft", all);
            return new(tl, tr, br, bl);
        }

        private static int ReadInt(RitsuShellTheme theme, ReadOnlySpan<char> path, int fallback)
        {
            if (!theme.TryGetNumber(path, out var value))
                return fallback;

            var rounded = Math.Round(value);
            return rounded is >= int.MinValue and <= int.MaxValue ? (int)rounded : fallback;
        }

        private static int ReadIntWithSuffix(
            RitsuShellTheme theme,
            ReadOnlySpan<char> basePath,
            ReadOnlySpan<char> suffix,
            int fallback)
        {
            Span<char> buffer = stackalloc char[StackPathBufferLength];
            basePath.CopyTo(buffer);
            suffix.CopyTo(buffer[basePath.Length..]);
            return ReadInt(theme, buffer[..(basePath.Length + suffix.Length)], fallback);
        }

        private static bool TryReadUniformInt(
            RitsuShellTheme theme,
            ReadOnlySpan<char> basePath,
            out int value)
        {
            var found = false;
            value = 0;
            if (TryReadInt(theme, basePath, out var direct))
            {
                value = direct;
                found = true;
            }

            Span<char> buffer = stackalloc char[StackPathBufferLength];
            basePath.CopyTo(buffer);
            ".all".AsSpan().CopyTo(buffer[basePath.Length..]);
            if (TryReadInt(theme, buffer[..(basePath.Length + 4)], out var all))
            {
                value = all;
                found = true;
            }

            return found;
        }

        private static bool TryReadInt(RitsuShellTheme theme, ReadOnlySpan<char> path, out int value)
        {
            value = 0;
            if (!theme.TryGetNumber(path, out var raw))
                return false;

            var rounded = Math.Round(raw);
            if (rounded is < int.MinValue or > int.MaxValue)
                return false;

            value = (int)rounded;
            return true;
        }

        private static float ReadFloat(RitsuShellTheme theme, ReadOnlySpan<char> path, float fallback)
        {
            return theme.TryGetNumber(path, out var value) &&
                   value is >= -float.MaxValue and <= float.MaxValue
                ? (float)value
                : fallback;
        }

        private static float ReadFloatWithSuffix(
            RitsuShellTheme theme,
            ReadOnlySpan<char> basePath,
            ReadOnlySpan<char> suffix,
            float fallback)
        {
            Span<char> buffer = stackalloc char[StackPathBufferLength];
            basePath.CopyTo(buffer);
            suffix.CopyTo(buffer[basePath.Length..]);
            return ReadFloat(theme, buffer[..(basePath.Length + suffix.Length)], fallback);
        }

        private static void ValidatePath(string path)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            if (path.Length > MaxPathLength)
                throw new ArgumentException("A layout token path may contain at most 512 characters.", nameof(path));
        }
    }
}

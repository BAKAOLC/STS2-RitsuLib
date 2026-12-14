using System.Collections.Concurrent;
using System.Text.Json;
using Godot;

namespace STS2RitsuLib.Ui.Shell.Theme
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Represents an immutable snapshot of a resolved shell theme. It exposes typed color, text, surface,
    ///         component, metric, and font tokens, as well as path-based access and per-mod extension data.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         表示已解析 Shell 主题的不可变快照。该快照公开类型化的颜色、文本、表面、组件、度量及字体令牌，
    ///         同时提供基于路径的访问方式和各模组的扩展数据。
    ///     </para>
    /// </summary>
    public sealed class RitsuShellTheme
    {
        internal RitsuShellTheme(
            string id,
            string? displayName,
            Dictionary<string, object?> tokens,
            HashSet<string> presentPrefixes,
            ColorTokens color,
            TextTokens text,
            SurfaceTokens surface,
            ComponentTokens component,
            MetricTokens metric,
            FontTokens font,
            RitsuShellSemanticTokens state,
            Dictionary<string, JsonElement> extensions)
        {
            Id = id;
            DisplayName = displayName;
            Tokens = tokens;
            PresentPrefixes = presentPrefixes;
            Color = color;
            Text = text;
            Surface = surface;
            Component = component;
            Metric = metric;
            Font = font;
            State = state;
            Extensions = extensions;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the current global shell-theme snapshot published by <see cref="RitsuShellThemeRuntime" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取由 <see cref="RitsuShellThemeRuntime" /> 发布的当前全局 Shell 主题快照。
        ///     </para>
        /// </summary>
        public static RitsuShellTheme Current => RitsuShellThemeRuntime.Current;

        /// <summary>
        ///     <para xml:lang="en">Gets the normalized, lowercase identifier of the resolved theme.</para>
        ///     <para xml:lang="zh-CN">获取已解析主题的规范化小写标识符。</para>
        /// </summary>
        public string Id { get; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the optional human-readable display name of the resolved theme, or <see langword="null" />
        ///         if none is defined.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取已解析主题的可选显示名称；未定义时为 <see langword="null" />。</para>
        /// </summary>
        public string? DisplayName { get; }

        internal long SnapshotVersion { get; set; }

        internal RitsuShellSemanticTokens State { get; }

        internal Dictionary<string, object?> Tokens { get; }

        internal HashSet<string> PresentPrefixes { get; }

        internal Dictionary<string, JsonElement> Extensions { get; }

        internal RitsuShellThemeStyleStore StyleStore { get; } = new();

        internal RitsuShellThemeLayoutCache LayoutCache { get; } = new();

        /// <summary>
        ///     <para xml:lang="en">Gets the primitive global colors and shared shadow colors.</para>
        ///     <para xml:lang="zh-CN">获取基础全局颜色及共享阴影颜色。</para>
        /// </summary>
        public ColorTokens Color { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the colors used for rich text, labels, hints, and related control text.</para>
        ///     <para xml:lang="zh-CN">获取富文本、标签、提示及相关控件文本所用的颜色。</para>
        /// </summary>
        public TextTokens Text { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the colors used by panes, entries, and framed panels.</para>
        ///     <para xml:lang="zh-CN">获取窗格、条目及带框面板所用的颜色。</para>
        /// </summary>
        public SurfaceTokens Surface { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the visual tokens for shell UI components.</para>
        ///     <para xml:lang="zh-CN">获取 Shell 界面组件的视觉令牌。</para>
        /// </summary>
        public ComponentTokens Component { get; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets corner radii, border widths, dimensions, font sizes, and other layout metrics.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取圆角半径、边框宽度、尺寸、字号及其他布局度量。</para>
        /// </summary>
        public MetricTokens Metric { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the font resources resolved for the theme.</para>
        ///     <para xml:lang="zh-CN">获取为此主题解析的字体资源。</para>
        /// </summary>
        public FontTokens Font { get; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the color at <paramref name="path" />, such as <c>components.toggle.on.bg</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取 <paramref name="path" /> 处的颜色，例如 <c>components.toggle.on.bg</c>。
        ///     </para>
        /// </summary>
        /// <param name="path">
        ///     <para xml:lang="en">The dotted token path.</para>
        ///     <para xml:lang="zh-CN">点分令牌路径。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The resolved color, or <see cref="Colors.Magenta" /> if the token is missing or invalid.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         解析出的颜色；令牌缺失或无效时为 <see cref="Colors.Magenta" />。
        ///     </para>
        /// </returns>
        public Color GetColor(string path)
        {
            return TryGetColor(path, out var color) ? color : Colors.Magenta;
        }

        /// <summary>
        ///     <para xml:lang="en">Tries to get the color at <paramref name="path" />.</para>
        ///     <para xml:lang="zh-CN">尝试获取 <paramref name="path" /> 处的颜色。</para>
        /// </summary>
        /// <param name="path">
        ///     <para xml:lang="en">The dotted token path.</para>
        ///     <para xml:lang="zh-CN">点分令牌路径。</para>
        /// </param>
        /// <param name="color">
        ///     <para xml:lang="en">
        ///         Receives the resolved color, or <see cref="Colors.Transparent" /> on failure.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         接收解析出的颜色；解析失败时为 <see cref="Colors.Transparent" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a valid color was resolved; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若解析出有效颜色，则为 <see langword="true" />；否则为 <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool TryGetColor(string path, out Color color)
        {
            color = Colors.Transparent;
            return TryGetRawValue(path.AsSpan(), out var raw) &&
                   RitsuShellThemeValueCoerce.TryAsColor(raw, out color);
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the numeric token at <paramref name="path" /> as a <see cref="float" />.</para>
        ///     <para xml:lang="zh-CN">以 <see cref="float" /> 获取 <paramref name="path" /> 处的数值令牌。</para>
        /// </summary>
        /// <param name="path">
        ///     <para xml:lang="en">The dotted token path.</para>
        ///     <para xml:lang="zh-CN">点分令牌路径。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The resolved value, or <c>0</c> if the token is missing, invalid, or outside the
        ///         <see cref="float" /> range.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         解析出的值；令牌缺失、无效或超出 <see cref="float" /> 范围时为 <c>0</c>。
        ///     </para>
        /// </returns>
        public float GetDimension(string path)
        {
            var value = GetDimensionDouble(path);
            return value is >= -float.MaxValue and <= float.MaxValue
                ? (float)value
                : 0f;
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the numeric token at <paramref name="path" /> as a <see cref="double" />.</para>
        ///     <para xml:lang="zh-CN">以 <see cref="double" /> 获取 <paramref name="path" /> 处的数值令牌。</para>
        /// </summary>
        /// <param name="path">
        ///     <para xml:lang="en">The dotted token path.</para>
        ///     <para xml:lang="zh-CN">点分令牌路径。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The resolved finite value, or <c>0</c> if the token is missing or invalid.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         解析出的有限数值；令牌缺失或无效时为 <c>0</c>。
        ///     </para>
        /// </returns>
        public double GetDimensionDouble(string path)
        {
            return TryGetNumber(path, out var value) ? value : 0d;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Tries to get the numeric token at <paramref name="path" /> as a finite <see cref="double" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尝试以有限 <see cref="double" /> 获取 <paramref name="path" /> 处的数值令牌。
        ///     </para>
        /// </summary>
        /// <param name="path">
        ///     <para xml:lang="en">The dotted token path.</para>
        ///     <para xml:lang="zh-CN">点分令牌路径。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">Receives the resolved value, or <c>0</c> on failure.</para>
        ///     <para xml:lang="zh-CN">接收解析出的值；解析失败时为 <c>0</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a valid finite value was resolved; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若解析出有效的有限数值，则为 <see langword="true" />；否则为 <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool TryGetNumber(string path, out double value)
        {
            return TryGetNumber(path.AsSpan(), out value);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the numeric token at <paramref name="path" /> as an <see cref="int" />, rounding midpoint
        ///         values away from zero.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         以 <see cref="int" /> 获取 <paramref name="path" /> 处的数值令牌，中点值向远离零的方向舍入。
        ///     </para>
        /// </summary>
        /// <param name="path">
        ///     <para xml:lang="en">The dotted token path.</para>
        ///     <para xml:lang="zh-CN">点分令牌路径。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The rounded value, or <c>0</c> if the token is missing, invalid, or outside the
        ///         <see cref="int" /> range.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         舍入后的值；令牌缺失、无效或超出 <see cref="int" /> 范围时为 <c>0</c>。
        ///     </para>
        /// </returns>
        public int GetDimensionInt(string path)
        {
            var rounded = Math.Round(GetDimensionDouble(path), MidpointRounding.AwayFromZero);
            return rounded is >= int.MinValue and <= int.MaxValue
                ? (int)rounded
                : 0;
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the Boolean token at <paramref name="path" />.</para>
        ///     <para xml:lang="zh-CN">获取 <paramref name="path" /> 处的布尔令牌。</para>
        /// </summary>
        /// <param name="path">
        ///     <para xml:lang="en">The dotted token path.</para>
        ///     <para xml:lang="zh-CN">点分令牌路径。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The resolved value, or <see langword="false" /> if the token is missing or invalid.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         解析出的值；令牌缺失或无效时为 <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool GetBool(string path)
        {
            return TryGetRawValue(path.AsSpan(), out var raw) &&
                   RitsuShellThemeValueCoerce.TryAsBool(raw, out var value) &&
                   value;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the font family at <paramref name="path" />, using the configured fallback font when the
        ///         token cannot be loaded.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取 <paramref name="path" /> 处的字体族；令牌无法加载时使用配置的回退字体。
        ///     </para>
        /// </summary>
        /// <param name="path">
        ///     <para xml:lang="en">The dotted token path.</para>
        ///     <para xml:lang="zh-CN">点分令牌路径。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The resolved font or the configured fallback font.</para>
        ///     <para xml:lang="zh-CN">解析出的字体或配置的回退字体。</para>
        /// </returns>
        public Font GetFontFamily(string path)
        {
            TryGetRawValue(path.AsSpan(), out var raw);
            return RitsuShellThemeValueCoerce.AsFont(raw);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Tries to get the merged extension data contributed under <paramref name="modId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尝试获取以 <paramref name="modId" /> 名义贡献并合并后的扩展数据。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">The exact, case-sensitive mod identifier used by the extension entry.</para>
        ///     <para xml:lang="zh-CN">扩展条目使用的精确模组标识符（区分大小写）。</para>
        /// </param>
        /// <param name="json">
        ///     <para xml:lang="en">
        ///         Receives a detached clone of the extension JSON, or <see langword="default" /> if no entry
        ///         exists.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         接收扩展 JSON 的独立副本；条目不存在时为 <see langword="default" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if an extension entry exists for the identifier; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若该标识符存在扩展条目，则为 <see langword="true" />；否则为 <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool TryGetExtension(string modId, out JsonElement json)
        {
            if (Extensions.TryGetValue(modId, out var stored))
            {
                json = stored.Clone();
                return true;
            }

            json = default;
            return false;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Lists the mod identifiers that contributed <c>extensions.&lt;modId&gt;</c> data to this snapshot.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         列出向此快照贡献 <c>extensions.&lt;modId&gt;</c> 数据的模组标识符。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A new list sorted in ordinal identifier order.</para>
        ///     <para xml:lang="zh-CN">按序数排序的模组标识符新列表。</para>
        /// </returns>
        public IReadOnlyList<string> ListExtensionModIds()
        {
            var keys = Extensions.Keys.ToArray();
            Array.Sort(keys, StringComparer.Ordinal);
            return keys;
        }

        internal bool HasTokenPrefix(ReadOnlySpan<char> path)
        {
            if (path.IsEmpty)
                return false;

            var lookup = PresentPrefixes.GetAlternateLookup<ReadOnlySpan<char>>();
            if (lookup.Contains(path))
                return true;

            if (path.Length > 512)
                return PresentPrefixes.Contains(RitsuShellThemeMerger.CanonicalizePath(path.ToString()));

            Span<char> buffer = stackalloc char[512];
            return RitsuShellThemeMerger.TryCanonicalizeSpan(path, buffer, out var written) &&
                   lookup.Contains(buffer[..written]);
        }

        internal bool TryGetNumber(ReadOnlySpan<char> path, out double value)
        {
            value = 0d;
            return TryGetRawValue(path, out var raw) &&
                   RitsuShellThemeValueCoerce.TryAsDouble(raw, out value);
        }

        internal bool TryGetRawValue(ReadOnlySpan<char> path, out object? value)
        {
            value = null;
            if (path.IsEmpty)
                return false;

            var lookup = Tokens.GetAlternateLookup<ReadOnlySpan<char>>();
            if (lookup.TryGetValue(path, out value))
                return true;

            if (path.Length > 512)
                return Tokens.TryGetValue(RitsuShellThemeMerger.CanonicalizePath(path.ToString()), out value);

            Span<char> buffer = stackalloc char[512];
            return RitsuShellThemeMerger.TryCanonicalizeSpan(path, buffer, out var written) &&
                   lookup.TryGetValue(buffer[..written], out value);
        }
    }

    internal sealed record RitsuShellSemanticTokens(
        Color Accent,
        Color AccentHover,
        Color Success,
        Color SuccessBg,
        Color Warning,
        Color Danger,
        Color DangerBg,
        Color DangerHover,
        Color Info,
        Color FocusRing,
        float DisabledOpacity,
        Color DisabledTint,
        Color DisabledOverlay,
        Color DisabledBg,
        Color DisabledBorder,
        Color DisabledText,
        bool IsLightTheme,
        Color ToggleTrackOnBg,
        Color ToggleTrackOnBorder,
        Color ToggleTrackOffBg,
        Color ToggleTrackOffBorder,
        Color ToggleTrackDisabledBg,
        Color ToggleTrackDisabledBorder,
        Color ToggleThumbOnBg,
        Color ToggleThumbOnBorder,
        Color ToggleThumbOffBg,
        Color ToggleThumbOffBorder,
        Color ToggleThumbDisabledBg,
        Color ToggleThumbDisabledBorder,
        Color SliderTrackBg,
        Color SliderTrackBorder,
        Color SliderFillBg,
        Color SliderFillHoverBg,
        Color OverlayShadowColor,
        int OverlayShadowSize,
        Color PopupShadowColor,
        int PopupShadowSize,
        Color TooltipShadowColor,
        int TooltipShadowSize,
        int ControlRadius,
        int PillRadius,
        float SidebarModGroupHeight,
        float SidebarPageHeight,
        float SidebarSectionHeight,
        float SidebarUtilityHeight);

    internal sealed class RitsuShellThemeStyleStore
    {
        private readonly ConcurrentDictionary<string, StyleBoxFlat> _styles = new(StringComparer.Ordinal);

        internal StyleBoxFlat GetOrAdd(string key, RitsuShellTheme theme, Func<RitsuShellTheme, StyleBoxFlat> build)
        {
            return _styles.TryGetValue(key, out var cached)
                ? cached
                : _styles.GetOrAdd(key, static (_, state) => state.Build(state.Theme), (Theme: theme, Build: build));
        }

        internal StyleBoxFlat GetOrAdd(string key, Func<StyleBoxFlat> build)
        {
            return _styles.TryGetValue(key, out var cached)
                ? cached
                : _styles.GetOrAdd(key, static (_, factory) => factory(), build);
        }
    }

    internal sealed class RitsuShellThemeLayoutCache
    {
        internal const int MaximumCachedBoxes = 4096;
        internal readonly ConcurrentDictionary<LayoutBoxKey, BoxCorners> Corners = new();
        internal readonly ConcurrentDictionary<LayoutBoxKey, BoxEdges> Edges = new();
    }

    internal readonly record struct LayoutBoxKey(string BasePath, int Fallback);
}

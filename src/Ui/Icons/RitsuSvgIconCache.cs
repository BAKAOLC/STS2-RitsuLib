using System.Globalization;
using Godot;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Ui.Shell;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Ui.Icons
{
    /// <summary>
    ///     <para xml:lang="en">Built-in vector icon glyphs rendered on demand through <see cref="RitsuUiIcons" />.</para>
    ///     <para xml:lang="zh-CN">通过 <see cref="RitsuUiIcons" /> 按需渲染的内置矢量图标字形。</para>
    /// </summary>
    public enum RitsuUiGlyph
    {
        /// <summary><para xml:lang="en">Close mark.</para><para xml:lang="zh-CN">关闭图标。</para></summary>
        Close,

        /// <summary><para xml:lang="en">Plus mark.</para><para xml:lang="zh-CN">加号图标。</para></summary>
        Plus,

        /// <summary><para xml:lang="en">Minus mark.</para><para xml:lang="zh-CN">减号图标。</para></summary>
        Minus,

        /// <summary><para xml:lang="en">Magnifying glass search icon.</para><para xml:lang="zh-CN">搜索图标。</para></summary>
        Search,

        /// <summary><para xml:lang="en">Filter funnel icon.</para><para xml:lang="zh-CN">筛选图标。</para></summary>
        Filter,

        /// <summary><para xml:lang="en">Settings sliders icon.</para><para xml:lang="zh-CN">设置滑块图标。</para></summary>
        Sliders,

        /// <summary><para xml:lang="en">Refresh arrows icon.</para><para xml:lang="zh-CN">刷新图标。</para></summary>
        Refresh,

        /// <summary><para xml:lang="en">Left chevron.</para><para xml:lang="zh-CN">左箭头图标。</para></summary>
        ChevronLeft,

        /// <summary><para xml:lang="en">Right chevron.</para><para xml:lang="zh-CN">右箭头图标。</para></summary>
        ChevronRight,

        /// <summary><para xml:lang="en">Up chevron.</para><para xml:lang="zh-CN">上箭头图标。</para></summary>
        ChevronUp,

        /// <summary><para xml:lang="en">Down chevron.</para><para xml:lang="zh-CN">下箭头图标。</para></summary>
        ChevronDown,

        /// <summary><para xml:lang="en">Pin icon.</para><para xml:lang="zh-CN">固定图钉图标。</para></summary>
        Pin,

        /// <summary><para xml:lang="en">Locked padlock icon.</para><para xml:lang="zh-CN">锁定图标。</para></summary>
        Lock,

        /// <summary><para xml:lang="en">Unlocked padlock icon.</para><para xml:lang="zh-CN">解锁图标。</para></summary>
        Unlock,

        /// <summary><para xml:lang="en">Visible eye icon.</para><para xml:lang="zh-CN">显示图标。</para></summary>
        Eye,

        /// <summary><para xml:lang="en">Hidden eye icon.</para><para xml:lang="zh-CN">隐藏图标。</para></summary>
        EyeOff,

        /// <summary><para xml:lang="en">Copy icon.</para><para xml:lang="zh-CN">复制图标。</para></summary>
        Copy,

        /// <summary><para xml:lang="en">Trash delete icon.</para><para xml:lang="zh-CN">删除图标。</para></summary>
        Trash,

        /// <summary><para xml:lang="en">Checkmark icon.</para><para xml:lang="zh-CN">勾选图标。</para></summary>
        Check,

        /// <summary><para xml:lang="en">Expand outward icon.</para><para xml:lang="zh-CN">展开图标。</para></summary>
        Expand,

        /// <summary><para xml:lang="en">Collapse inward icon.</para><para xml:lang="zh-CN">收起图标。</para></summary>
        Collapse,

        /// <summary><para xml:lang="en">Bar chart icon.</para><para xml:lang="zh-CN">柱状图图标。</para></summary>
        ChartBar,

        /// <summary><para xml:lang="en">Sparkles icon.</para><para xml:lang="zh-CN">星光图标。</para></summary>
        Sparkles,
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Caches rasterized SVG <see cref="ImageTexture" /> icons with bounded entry-count and pixel-byte budgets.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         缓存光栅化后的 SVG <see cref="ImageTexture" /> 图标，并受条目数与像素字节上限双重约束。
    ///     </para>
    /// </summary>
    public static class RitsuSvgIconCache
    {
        private const int MaxEntries = 512;
        private const long MaxPixelBytes = 32L * 1024L * 1024L;
        private const int MaxSvgMarkupLength = 128 * 1024;
        private const int MinIconDimension = 8;
        private const int MaxIconDimension = 256;

        private static readonly Dictionary<CacheKey, CacheEntry> Cache = [];
        private static long _currentPixelBytes;
        private static long _clock;

        /// <summary>
        ///     <para xml:lang="en">Gets or rasterizes a square SVG icon texture for <paramref name="svgMarkup" />.</para>
        ///     <para xml:lang="zh-CN">获取或光栅化 <paramref name="svgMarkup" /> 对应的方形 SVG 图标纹理。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Stable cache key identifying the icon independent of size and tint.</para>
        ///     <para xml:lang="zh-CN">用于标识该图标的稳定缓存键（与尺寸和着色无关）。</para>
        /// </param>
        /// <param name="svgMarkup">
        ///     <para xml:lang="en">Raw SVG document markup, up to 128 KiB.</para>
        ///     <para xml:lang="zh-CN">原始 SVG 文档标记，长度不超过 128 KiB。</para>
        /// </param>
        /// <param name="size">
        ///     <para xml:lang="en">Target width and height in pixels, in the inclusive range 8 to 256.</para>
        ///     <para xml:lang="zh-CN">目标正方形边长（像素），有效范围为 8 到 256（含边界）。</para>
        /// </param>
        /// <param name="tint">
        ///     <para xml:lang="en">
        ///         Optional color substituting <c>currentColor</c> and <c>currentOpacity</c> placeholders in the SVG
        ///         markup.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选着色颜色，用于替换 SVG 标记中的 <c>currentColor</c> 与 <c>currentOpacity</c> 占位符。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The cached or newly rasterized <see cref="ImageTexture" />, or <see langword="null" /> if any
        ///         argument is invalid or SVG loading fails.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         缓存或新光栅化的 <see cref="ImageTexture" />；若参数无效或 SVG 加载失败则返回
        ///         <see langword="null" />。
        ///     </para>
        /// </returns>
        public static ImageTexture? GetOrRender(string key, string svgMarkup, int size, Color? tint = null)
        {
            return GetOrRender(key, svgMarkup, size, size, tint);
        }

        /// <summary>
        ///     <para xml:lang="en">Gets or rasterizes an SVG icon texture at the requested dimensions.</para>
        ///     <para xml:lang="zh-CN">按指定尺寸获取或光栅化 SVG 图标纹理。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Stable cache key identifying the icon independent of dimensions and tint.</para>
        ///     <para xml:lang="zh-CN">用于标识该图标的稳定缓存键（与尺寸和着色无关）。</para>
        /// </param>
        /// <param name="svgMarkup">
        ///     <para xml:lang="en">Raw SVG document markup, up to 128 KiB.</para>
        ///     <para xml:lang="zh-CN">原始 SVG 文档标记，长度不超过 128 KiB。</para>
        /// </param>
        /// <param name="width">
        ///     <para xml:lang="en">Target width in pixels, in the inclusive range 8 to 256.</para>
        ///     <para xml:lang="zh-CN">目标宽度（像素），有效范围为 8 到 256（含边界）。</para>
        /// </param>
        /// <param name="height">
        ///     <para xml:lang="en">Target height in pixels, in the inclusive range 8 to 256.</para>
        ///     <para xml:lang="zh-CN">目标高度（像素），有效范围为 8 到 256（含边界）。</para>
        /// </param>
        /// <param name="tint">
        ///     <para xml:lang="en">
        ///         Optional color substituting <c>currentColor</c> and <c>currentOpacity</c> placeholders in the SVG
        ///         markup; all channels must be finite.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选着色颜色，用于替换 SVG 标记中的 <c>currentColor</c> 与 <c>currentOpacity</c> 占位符；
        ///         各颜色通道均须为有限值。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The cached or newly rasterized <see cref="ImageTexture" />, or <see langword="null" /> if any
        ///         argument is invalid or SVG loading fails.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         缓存或新光栅化的 <see cref="ImageTexture" />；若参数无效或 SVG 加载失败则返回
        ///         <see langword="null" />。
        ///     </para>
        /// </returns>
        public static ImageTexture? GetOrRender(
            string key,
            string svgMarkup,
            int width,
            int height,
            Color? tint = null)
        {
            if (string.IsNullOrWhiteSpace(key) ||
                string.IsNullOrWhiteSpace(svgMarkup) ||
                svgMarkup.Length > MaxSvgMarkupLength ||
                width is < MinIconDimension or > MaxIconDimension ||
                height is < MinIconDimension or > MaxIconDimension)
                return null;

            var tintRgba = 0U;
            var hasTint = false;
            if (tint is { } color)
            {
                if (!float.IsFinite(color.R) || !float.IsFinite(color.G) ||
                    !float.IsFinite(color.B) || !float.IsFinite(color.A))
                    return null;
                tintRgba = color.ToRgba32();
                hasTint = true;
            }

            var cacheKey = new CacheKey(key, width, height, hasTint, tintRgba);
            if (Cache.TryGetValue(cacheKey, out var cached) && GodotObject.IsInstanceValid(cached.Texture))
            {
                Cache[cacheKey] = cached with { LastUsed = ++_clock };
                return cached.Texture;
            }

            var finalSvg = hasTint
                ? ApplyCurrentColorTint(svgMarkup, tint!.Value)
                : svgMarkup;
            var baseExtent = ResolveSvgBaseExtent(finalSvg);
            var targetExtent = MathF.Max(width, height);
            var maxSafeScale = MaxIconDimension * 2f / baseExtent;
            var scale = Math.Clamp(targetExtent / baseExtent, 0.05f, MathF.Min(8f, maxSafeScale));
            using var image = new Image();
            var error = image.LoadSvgFromString(finalSvg, scale);
            if (error != Error.Ok || image.GetWidth() < 1 || image.GetHeight() < 1)
                return null;

            if (image.GetWidth() != width || image.GetHeight() != height)
                image.Resize(width, height, Image.Interpolation.Cubic);

            var texture = ImageTexture.CreateFromImage(image);
            var estimatedBytes = (long)width * height * 4L;
            EvictToFit(estimatedBytes);
            Cache[cacheKey] = new(texture, estimatedBytes, ++_clock);
            _currentPixelBytes += estimatedBytes;
            return texture;
        }

        /// <summary>
        ///     <para xml:lang="en">Clears all cached icon textures.</para>
        ///     <para xml:lang="zh-CN">清空所有已缓存的图标纹理。</para>
        /// </summary>
        public static void Clear()
        {
            Cache.Clear();
            _currentPixelBytes = 0;
        }

        private static string ApplyCurrentColorTint(string svgMarkup, Color color)
        {
            var rgb = $"#{ToByte(color.R):X2}{ToByte(color.G):X2}{ToByte(color.B):X2}";
            var alpha = Mathf.Clamp(color.A, 0f, 1f).ToString(CultureInfo.InvariantCulture);
            return svgMarkup
                .Replace("currentColor", rgb, StringComparison.OrdinalIgnoreCase)
                .Replace("currentOpacity", alpha, StringComparison.OrdinalIgnoreCase);
        }

        private static float ResolveSvgBaseExtent(string svgMarkup)
        {
            var svgStart = svgMarkup.IndexOf("<svg", StringComparison.OrdinalIgnoreCase);
            if (svgStart < 0)
                return 24f;

            var tagEnd = svgMarkup.IndexOf('>', svgStart);
            if (tagEnd <= svgStart)
                return 24f;

            var tag = svgMarkup.AsSpan(svgStart, tagEnd - svgStart);
            if (TryReadSvgAttribute(tag, "viewBox", out var viewBox))
            {
                var parts = viewBox.Split([' ', ',', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 4 &&
                    float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var vbW) &&
                    float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var vbH) &&
                    float.IsFinite(vbW) && float.IsFinite(vbH) && vbW > 0f && vbH > 0f)
                    return MathF.Max(vbW, vbH);
            }

            var parsedWidth = 0f;
            var parsedHeight = 0f;
            var hasWidth = TryReadSvgAttribute(tag, "width", out var widthStr) &&
                           TryParseSvgLength(widthStr, out parsedWidth);
            var hasHeight = TryReadSvgAttribute(tag, "height", out var heightStr) &&
                            TryParseSvgLength(heightStr, out parsedHeight);
            return (hasWidth, hasHeight) switch
            {
                (true, true) => MathF.Max(parsedWidth, parsedHeight),
                (true, false) => parsedWidth,
                (false, true) => parsedHeight,
                _ => 24f,
            };
        }

        private static bool TryReadSvgAttribute(ReadOnlySpan<char> tag, string name, out string value)
        {
            value = "";
            var index = 0;
            while (index < tag.Length)
            {
                var found = tag[index..].IndexOf(name, StringComparison.OrdinalIgnoreCase);
                if (found < 0)
                    return false;

                var attrStart = index + found;
                var precededBySpace = attrStart > 0 && char.IsWhiteSpace(tag[attrStart - 1]);
                var afterName = attrStart + name.Length;
                while (afterName < tag.Length && char.IsWhiteSpace(tag[afterName]))
                    afterName++;

                if (precededBySpace && afterName < tag.Length && tag[afterName] == '=')
                {
                    afterName++;
                    while (afterName < tag.Length && char.IsWhiteSpace(tag[afterName]))
                        afterName++;
                    if (afterName >= tag.Length)
                        return false;

                    var quote = tag[afterName];
                    if (quote is '"' or '\'')
                    {
                        var contentStart = afterName + 1;
                        var closing = tag[contentStart..].IndexOf(quote);
                        if (closing < 0)
                            return false;
                        value = tag.Slice(contentStart, closing).ToString().Trim();
                        return value.Length > 0;
                    }
                }

                index = attrStart + name.Length;
            }

            return false;
        }

        private static bool TryParseSvgLength(string raw, out float length)
        {
            length = 0f;
            var span = raw.AsSpan().Trim();
            if (span.EndsWith("px", StringComparison.OrdinalIgnoreCase))
                span = span[..^2].Trim();
            return float.TryParse(span, NumberStyles.Float, CultureInfo.InvariantCulture, out length) &&
                   float.IsFinite(length) && length > 0f;
        }

        private static byte ToByte(float value)
        {
            return (byte)Mathf.Clamp(Mathf.RoundToInt(value * 255f), 0, 255);
        }

        private static void EvictToFit(long incomingBytes)
        {
            List<CacheKey>? invalid = null;
            foreach (var (key, entry) in Cache)
                if (!GodotObject.IsInstanceValid(entry.Texture))
                    (invalid ??= []).Add(key);

            if (invalid != null)
                foreach (var key in invalid)
                    RemoveKey(key);

            while ((Cache.Count >= MaxEntries || _currentPixelBytes + incomingBytes > MaxPixelBytes) &&
                   Cache.Count > 0)
            {
                var oldestKey = Cache.MinBy(static pair => pair.Value.LastUsed).Key;
                RemoveKey(oldestKey);
            }
        }

        private static void RemoveKey(CacheKey key)
        {
            if (!Cache.Remove(key, out var removed))
                return;
            _currentPixelBytes = Math.Max(0, _currentPixelBytes - removed.ByteCount);
        }

        private readonly record struct CacheKey(string Key, int Width, int Height, bool HasTint, uint TintRgba);

        private readonly record struct CacheEntry(ImageTexture Texture, long ByteCount, long LastUsed);
    }

    /// <summary>
    ///     <para xml:lang="en">Renders built-in <see cref="RitsuUiGlyph" /> vector icons through <see cref="RitsuSvgIconCache" />.</para>
    ///     <para xml:lang="zh-CN">通过 <see cref="RitsuSvgIconCache" /> 渲染内置 <see cref="RitsuUiGlyph" /> 矢量图标。</para>
    /// </summary>
    public static class RitsuUiIcons
    {
        /// <summary>
        ///     <para xml:lang="en">Gets a cached texture for <paramref name="glyph" /> rendered at <paramref name="size" /> pixels with <paramref name="color" />.</para>
        ///     <para xml:lang="zh-CN">获取按 <paramref name="size" /> 像素与 <paramref name="color" /> 颜色渲染的 <paramref name="glyph" /> 缓存纹理。</para>
        /// </summary>
        /// <param name="glyph">
        ///     <para xml:lang="en">Built-in vector icon glyph to render.</para>
        ///     <para xml:lang="zh-CN">要渲染的内置矢量图标字形。</para>
        /// </param>
        /// <param name="size">
        ///     <para xml:lang="en">Target square icon size in pixels, in the inclusive range 8 to 256.</para>
        ///     <para xml:lang="zh-CN">目标方形图标尺寸（像素），有效范围为 8 到 256（含边界）。</para>
        /// </param>
        /// <param name="color">
        ///     <para xml:lang="en">Stroke color and opacity applied to the rendered glyph.</para>
        ///     <para xml:lang="zh-CN">应用于渲染字形的描边颜色与不透明度。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The cached or newly rasterized <see cref="ImageTexture" />, or <see langword="null" /> if
        ///         <paramref name="size" /> or <paramref name="color" /> is invalid or rasterization fails.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         缓存或新光栅化的 <see cref="ImageTexture" />；若 <paramref name="size" /> 或
        ///         <paramref name="color" /> 无效，或光栅化失败，则返回 <see langword="null" />。
        ///     </para>
        /// </returns>
        public static ImageTexture? Get(RitsuUiGlyph glyph, int size, Color color)
        {
            var body = glyph switch
            {
                RitsuUiGlyph.Close => "<path d='M6 6l12 12M18 6L6 18'/>",
                RitsuUiGlyph.Plus => "<path d='M12 5v14M5 12h14'/>",
                RitsuUiGlyph.Minus => "<path d='M5 12h14'/>",
                RitsuUiGlyph.Search => "<circle cx='10.5' cy='10.5' r='6.5'/><path d='M15.5 15.5L21 21'/>",
                RitsuUiGlyph.Filter => "<path d='M4 5h16l-6.5 7.5V19l-3-1.5v-5z'/>",
                RitsuUiGlyph.Sliders =>
                    "<path d='M4 6h5M15 6h5M4 12h10M18 12h2M4 18h2M12 18h8'/><circle cx='12' cy='6' r='2'/><circle cx='16' cy='12' r='2'/><circle cx='9' cy='18' r='2'/>",
                RitsuUiGlyph.Refresh => "<path d='M20 11a8 8 0 1 0 2 5.3'/><path d='M20 4v7h-7'/>",
                RitsuUiGlyph.ChevronLeft => "<path d='M15 5l-7 7 7 7'/>",
                RitsuUiGlyph.ChevronRight => "<path d='M9 5l7 7-7 7'/>",
                RitsuUiGlyph.ChevronUp => "<path d='M5 15l7-7 7 7'/>",
                RitsuUiGlyph.ChevronDown => "<path d='M5 9l7 7 7-7'/>",
                RitsuUiGlyph.Pin => "<path d='M12 17v5'/><path d='M7 4h10l-1.5 5 2.5 3v1.5H6V12l2.5-3z'/>",
                RitsuUiGlyph.Lock =>
                    "<rect x='5' y='11' width='14' height='9' rx='2'/><path d='M8 11V8a4 4 0 0 1 8 0v3'/>",
                RitsuUiGlyph.Unlock =>
                    "<rect x='5' y='11' width='14' height='9' rx='2'/><path d='M8 11V8a4 4 0 0 1 7.4-2'/>",
                RitsuUiGlyph.Eye =>
                    "<path d='M2.5 12s3.5-6.5 9.5-6.5S21.5 12 21.5 12s-3.5 6.5-9.5 6.5S2.5 12 2.5 12z'/><circle cx='12' cy='12' r='2.8'/>",
                RitsuUiGlyph.EyeOff =>
                    "<path d='M3 3l18 18'/><path d='M10.6 6.2A9.8 9.8 0 0 1 12 5.5c6 0 9.5 6.5 9.5 6.5a17 17 0 0 1-3.3 4.2M6.4 6.6C4 8.4 2.5 12 2.5 12s3.5 6.5 9.5 6.5c1.5 0 2.8-.3 4-.9'/>",
                RitsuUiGlyph.Copy =>
                    "<rect x='9' y='9' width='11' height='11' rx='2'/><path d='M5 15H4a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2h9a2 2 0 0 1 2 2v1'/>",
                RitsuUiGlyph.Trash => "<path d='M4.5 7h15M9 3.5h6L16 7M7 7l.8 13.5h8.4L17 7M10 10.5v6.5M14 10.5v6.5'/>",
                RitsuUiGlyph.Check => "<path d='M5 12.5l4.5 4.5L19 7.5'/>",
                RitsuUiGlyph.Expand => "<path d='M14 4h6v6M10 20H4v-6M20 4l-7 7M4 20l7-7'/>",
                RitsuUiGlyph.Collapse => "<path d='M4 14h6v6M20 10h-6V4M14 10l6-6M10 14l-6 6'/>",
                RitsuUiGlyph.ChartBar => "<path d='M4 20h16M7 16v-5M12 16V7M17 16v-8'/>",
                RitsuUiGlyph.Sparkles => "<path d='M12 3l1.8 5.2L19 10l-5.2 1.8L12 17l-1.8-5.2L5 10l5.2-1.8z'/>",
                _ => "<circle cx='12' cy='12' r='6'/>",
            };
            var svg = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'>" +
                      "<g fill='none' stroke='currentColor' stroke-opacity='currentOpacity' " +
                      "stroke-width='1.9' stroke-linecap='round' stroke-linejoin='round'>" + body + "</g></svg>";
            return RitsuSvgIconCache.GetOrRender($"ritsu.glyph.{glyph}", svg, size, color);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         A themed square icon button supporting <see cref="RitsuUiGlyph" />, custom SVG/textures, live theme
    ///         binding (global or module scope), and distinct hover/pressed/focus/disabled states.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         带主题样式的方形图标按钮，支持内置 <see cref="RitsuUiGlyph" />、自定义 SVG 或纹理、
    ///         全局或模块作用域实时主题绑定，以及悬停、按下、聚焦与禁用视觉状态。
    ///     </para>
    /// </summary>
    public partial class RitsuIconButton : ModSettingsGamepadCompatibleButton
    {
        private readonly RitsuShellThemeScope? _themeScope;
        private RitsuUiGlyph? _glyph;
        private int _iconSize = 18;
        private RitsuShellThemeBinding? _themeBinding;
        private ModSettingsButtonTone _tone = ModSettingsButtonTone.Normal;

        /// <summary>
        ///     <para xml:lang="en">Creates a 34×34 icon button bound to the global shell theme.</para>
        ///     <para xml:lang="zh-CN">创建绑定到全局 Shell 主题的 34×34 图标按钮。</para>
        /// </summary>
        public RitsuIconButton()
            : this(34f, 34f)
        {
        }

        /// <summary>
        ///     <para xml:lang="en">Creates an icon button with explicit dimensions and optional module theme scope.</para>
        ///     <para xml:lang="zh-CN">创建指定尺寸并可选绑定模块主题作用域的图标按钮。</para>
        /// </summary>
        /// <param name="width">
        ///     <para xml:lang="en">Minimum button width in pixels; values below 20 are clamped to 20.</para>
        ///     <para xml:lang="zh-CN">按钮最小宽度（像素）；小于 20 时钳制为 20。</para>
        /// </param>
        /// <param name="height">
        ///     <para xml:lang="en">Minimum button height in pixels; values below 20 are clamped to 20.</para>
        ///     <para xml:lang="zh-CN">按钮最小高度（像素）；小于 20 时钳制为 20。</para>
        /// </param>
        /// <param name="themeScope">
        ///     <para xml:lang="en">
        ///         Optional module <see cref="RitsuShellThemeScope" />; <see langword="null" /> binds to the global shell
        ///         theme.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的模块 <see cref="RitsuShellThemeScope" />；为 <see langword="null" /> 时绑定到全局 Shell 主题。
        ///     </para>
        /// </param>
        public RitsuIconButton(float width, float height, RitsuShellThemeScope? themeScope = null)
        {
            _themeScope = themeScope;
            CustomMinimumSize = new(MathF.Max(20f, width), MathF.Max(20f, height));
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
            SizeFlagsVertical = SizeFlags.ShrinkCenter;
            FocusMode = FocusModeEnum.All;
            MouseFilter = MouseFilterEnum.Stop;
            MouseDefaultCursorShape = CursorShape.PointingHand;
            IconAlignment = HorizontalAlignment.Center;
            ExpandIcon = false;
            ClipText = true;
            Text = string.Empty;
        }

        /// <summary>
        ///     <para xml:lang="en">Configures this button with a built-in <see cref="RitsuUiGlyph" />.</para>
        ///     <para xml:lang="zh-CN">使用内置 <see cref="RitsuUiGlyph" /> 配置此按钮。</para>
        /// </summary>
        /// <param name="glyph">
        ///     <para xml:lang="en">Built-in vector glyph displayed on the button.</para>
        ///     <para xml:lang="zh-CN">显示在按钮上的内置矢量字形。</para>
        /// </param>
        /// <param name="tooltip">
        ///     <para xml:lang="en">Tooltip text assigned to <see cref="Control.TooltipText" />.</para>
        ///     <para xml:lang="zh-CN">赋给 <see cref="Control.TooltipText" /> 的提示文本。</para>
        /// </param>
        /// <param name="tone">
        ///     <para xml:lang="en">Visual button tone controlling foreground and background styling.</para>
        ///     <para xml:lang="zh-CN">控制按钮前景与背景配色的视觉色调。</para>
        /// </param>
        /// <param name="iconSize">
        ///     <para xml:lang="en">Glyph rasterization size in pixels, clamped to the inclusive range 10 to 64.</para>
        ///     <para xml:lang="zh-CN">字形光栅化尺寸（像素），将被钳制在 10 到 64 之间（含边界）。</para>
        /// </param>
        public void ConfigureGlyph(
            RitsuUiGlyph glyph,
            string tooltip = "",
            ModSettingsButtonTone tone = ModSettingsButtonTone.Normal,
            int iconSize = 16)
        {
            _glyph = glyph;
            _tone = tone;
            _iconSize = Math.Clamp(iconSize, 10, 64);
            TooltipText = tooltip;
            ApplyTheme(_themeScope?.Current ?? RitsuShellTheme.Current);
        }

        /// <summary>
        ///     <para xml:lang="en">Configures this button with a caller-supplied texture.</para>
        ///     <para xml:lang="zh-CN">使用调用方提供的纹理配置此按钮。</para>
        /// </summary>
        /// <param name="icon">
        ///     <para xml:lang="en">Icon texture to display, or <see langword="null" /> to clear the icon.</para>
        ///     <para xml:lang="zh-CN">要显示的图标纹理；传入 <see langword="null" /> 则清除图标。</para>
        /// </param>
        /// <param name="tooltip">
        ///     <para xml:lang="en">Tooltip text assigned to <see cref="Control.TooltipText" />.</para>
        ///     <para xml:lang="zh-CN">赋给 <see cref="Control.TooltipText" /> 的提示文本。</para>
        /// </param>
        /// <param name="tone">
        ///     <para xml:lang="en">Visual button tone controlling button styling.</para>
        ///     <para xml:lang="zh-CN">控制按钮外观配色的视觉色调。</para>
        /// </param>
        public void ConfigureIcon(
            Texture2D? icon,
            string tooltip = "",
            ModSettingsButtonTone tone = ModSettingsButtonTone.Normal)
        {
            _glyph = null;
            _tone = tone;
            Icon = icon;
            TooltipText = tooltip;
            ApplyTheme(_themeScope?.Current ?? RitsuShellTheme.Current);
        }

        /// <inheritdoc />
        public override void _Ready()
        {
            base._Ready();
            _themeBinding ??= _themeScope != null
                ? RitsuShellThemeBinding.Attach(this, _themeScope, ApplyTheme, applyImmediately: true)
                : RitsuShellThemeBinding.Attach(this, ApplyTheme, applyImmediately: true);
        }

        private void ApplyTheme(RitsuShellTheme theme)
        {
            if (!IsInstanceValid(this))
                return;

            var colors = _tone switch
            {
                ModSettingsButtonTone.Accent => theme.Component.TextButton.Accent,
                ModSettingsButtonTone.Danger => theme.Component.TextButton.Danger,
                _ => theme.Component.TextButton.Neutral,
            };

            if (_glyph is { } glyph)
                Icon = RitsuUiIcons.Get(glyph, _iconSize, colors.Fg);

            BeginBulkThemeOverride();
            try
            {
                AddThemeStyleboxOverride("normal", CreateStyle(theme, _tone, ButtonStyleState.Normal));
                AddThemeStyleboxOverride("hover", CreateStyle(theme, _tone, ButtonStyleState.Hover));
                AddThemeStyleboxOverride("pressed", CreateStyle(theme, _tone, ButtonStyleState.Pressed));
                AddThemeStyleboxOverride("focus", RitsuShellChromeStyles.CreateFocusRingOverlayStyle(
                    theme, theme.State.ControlRadius));
                AddThemeStyleboxOverride("disabled", CreateStyle(theme, _tone, ButtonStyleState.Disabled));
                AddThemeColorOverride("icon_normal_color", Colors.White);
                AddThemeColorOverride("icon_hover_color", Colors.White);
                AddThemeColorOverride("icon_pressed_color", Colors.White);
                AddThemeColorOverride("icon_disabled_color", new(1f, 1f, 1f, theme.State.DisabledOpacity));
            }
            finally
            {
                EndBulkThemeOverride();
            }
        }

        private static StyleBoxFlat CreateStyle(RitsuShellTheme theme, ModSettingsButtonTone tone,
            ButtonStyleState state)
        {
            var key = $"ritsu.iconBtn.{(int)tone}.{(int)state}";
            return RitsuShellStyleCache.GetOrBuild(theme, key, t =>
            {
                var colors = tone switch
                {
                    ModSettingsButtonTone.Accent => t.Component.TextButton.Accent,
                    ModSettingsButtonTone.Danger => t.Component.TextButton.Danger,
                    _ => t.Component.TextButton.Neutral,
                };
                var bg = state switch
                {
                    ButtonStyleState.Hover => colors.BgHover,
                    ButtonStyleState.Pressed => colors.BgHover.Lerp(t.Surface.Inset.Bg, 0.28f),
                    ButtonStyleState.Disabled => t.State.DisabledBg,
                    _ => colors.Bg,
                };
                var border = state switch
                {
                    ButtonStyleState.Disabled => t.State.DisabledBorder,
                    ButtonStyleState.Hover or ButtonStyleState.Pressed => colors.Fg,
                    _ => t.Surface.Entry.Border,
                };
                var radius = t.State.ControlRadius;
                return new()
                {
                    BgColor = bg,
                    BorderColor = border,
                    BorderWidthLeft = 1,
                    BorderWidthTop = 1,
                    BorderWidthRight = 1,
                    BorderWidthBottom = 1,
                    CornerRadiusTopLeft = radius,
                    CornerRadiusTopRight = radius,
                    CornerRadiusBottomRight = radius,
                    CornerRadiusBottomLeft = radius,
                    ContentMarginLeft = 4f,
                    ContentMarginTop = 4f,
                    ContentMarginRight = 4f,
                    ContentMarginBottom = 4f,
                };
            });
        }

        private enum ButtonStyleState
        {
            Normal,
            Hover,
            Pressed,
            Disabled,
        }
    }
}

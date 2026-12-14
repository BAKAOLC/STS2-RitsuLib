using System.Text.Json;
using System.Text.Json.Serialization;

namespace STS2RitsuLib.Ui.Shell.Theme
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Represents a shell-theme document supporting both the streamlined format (v2 direct values)
    ///         and the legacy W3C Design Tokens Format Module (<c>$value</c> / <c>$type</c> leaf objects).
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         表示 Shell 主题文档，同时兼容精简格式（v2 直接值）与旧版 W3C 设计令牌格式模块
    ///         （<c>$value</c> / <c>$type</c> 叶对象）。
    ///     </para>
    /// </summary>
    public sealed class RitsuShellThemeDocument
    {
        private static readonly Lazy<JsonSerializerOptions> DefaultJsonOptions = new(() => new()
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        });

        /// <summary>
        ///     <para xml:lang="en">Gets or sets the optional <c>$schema</c> URL used by editors.</para>
        ///     <para xml:lang="zh-CN">获取或设置供编辑器使用的可选 <c>$schema</c> URL。</para>
        /// </summary>
        [JsonPropertyName("$schema")]
        public string? SchemaReference { get; set; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets or sets the theme format version (<c>1</c> for legacy DTFM, <c>2</c> for the streamlined format).
        ///     </para>
        ///     <para xml:lang="zh-CN">获取或设置主题格式版本（<c>1</c> 表示旧版 DTFM，<c>2</c> 表示精简格式）。</para>
        /// </summary>
        [JsonPropertyName("themeFormatVersion")]
        public int? ThemeFormatVersion { get; set; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets or sets the content revision used to upgrade extracted theme files. A newer bundled
        ///         revision replaces an older disk copy.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取或设置用于升级已提取主题文件的内容修订号。内置主题的修订号较新时会替换磁盘上的旧副本。
        ///     </para>
        /// </summary>
        [JsonPropertyName("themeVersion")]
        public int? ThemeVersion { get; set; }

        /// <summary>
        ///     <para xml:lang="en">Gets or sets the theme's lowercase identifier.</para>
        ///     <para xml:lang="zh-CN">获取或设置主题的小写标识符。</para>
        /// </summary>
        [JsonPropertyName("id")]
        public string Id { get; set; } = "";

        /// <summary>
        ///     <para xml:lang="en">Gets or sets the human-readable name shown in theme selectors.</para>
        ///     <para xml:lang="zh-CN">获取或设置在主题选择器中显示的主题名称。</para>
        /// </summary>
        [JsonPropertyName("displayName")]
        public string? DisplayName { get; set; }

        /// <summary>
        ///     <para xml:lang="en">Gets or sets the optional parent theme identifier over which this theme is layered.</para>
        ///     <para xml:lang="zh-CN">获取或设置可选的父主题标识符；当前主题会叠加在该父主题之上。</para>
        /// </summary>
        [JsonPropertyName("inherits")]
        public string? Inherits { get; set; }

        /// <summary>
        ///     <para xml:lang="en">Gets or sets the v2 flat color palette map.</para>
        ///     <para xml:lang="zh-CN">获取或设置 v2 扁平调色板映射。</para>
        /// </summary>
        [JsonPropertyName("palette")]
        public JsonElement? Palette { get; set; }

        /// <summary>
        ///     <para xml:lang="en">Gets or sets optional v2 semantic text color overrides.</para>
        ///     <para xml:lang="zh-CN">获取或设置可选的 v2 语义文本颜色覆盖。</para>
        /// </summary>
        [JsonPropertyName("text")]
        public JsonElement? Text { get; set; }

        /// <summary>
        ///     <para xml:lang="en">Gets or sets optional v2 semantic surface color overrides.</para>
        ///     <para xml:lang="zh-CN">获取或设置可选的 v2 语义表面颜色覆盖。</para>
        /// </summary>
        [JsonPropertyName("surface")]
        public JsonElement? Surface { get; set; }

        /// <summary>
        ///     <para xml:lang="en">Gets or sets optional v2 semantic state overrides such as disabled opacity.</para>
        ///     <para xml:lang="zh-CN">获取或设置可选的 v2 语义状态覆盖（例如禁用不透明度）。</para>
        /// </summary>
        [JsonPropertyName("state")]
        public JsonElement? State { get; set; }

        /// <summary>
        ///     <para xml:lang="en">Gets or sets optional v2 radius, border-width, and shadow metrics.</para>
        ///     <para xml:lang="zh-CN">获取或设置可选的 v2 圆角、边框宽度与阴影度量。</para>
        /// </summary>
        [JsonPropertyName("metrics")]
        public JsonElement? Metrics { get; set; }

        /// <summary>
        ///     <para xml:lang="en">Gets or sets optional v2 font-size overrides.</para>
        ///     <para xml:lang="zh-CN">获取或设置可选的 v2 字号覆盖。</para>
        /// </summary>
        [JsonPropertyName("fontSize")]
        public JsonElement? FontSize { get; set; }

        /// <summary>
        ///     <para xml:lang="en">Gets or sets optional v2 font-family overrides.</para>
        ///     <para xml:lang="zh-CN">获取或设置可选的 v2 字体族覆盖。</para>
        /// </summary>
        [JsonPropertyName("fontFamily")]
        public JsonElement? FontFamily { get; set; }

        /// <summary>
        ///     <para xml:lang="en">Gets or sets the legacy primitive token group.</para>
        ///     <para xml:lang="zh-CN">获取或设置旧版基础令牌组。</para>
        /// </summary>
        [JsonPropertyName("core")]
        public JsonElement? Core { get; set; }

        /// <summary>
        ///     <para xml:lang="en">Gets or sets the legacy semantic and alias token group.</para>
        ///     <para xml:lang="zh-CN">获取或设置旧版语义令牌及别名令牌组。</para>
        /// </summary>
        [JsonPropertyName("semantic")]
        public JsonElement? Semantic { get; set; }

        /// <summary>
        ///     <para xml:lang="en">Gets or sets component tokens organized by component, variant, and state.</para>
        ///     <para xml:lang="zh-CN">获取或设置按组件、变体及状态组织的组件令牌。</para>
        /// </summary>
        [JsonPropertyName("components")]
        public JsonElement? Components { get; set; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets or sets overrides keyed by scope, including <c>global</c>, <c>shell</c>, <c>modSettings</c>, and
        ///         <c>mod:&lt;modId&gt;</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取或设置按作用域索引的覆盖，包括 <c>global</c>、<c>shell</c>、<c>modSettings</c> 和
        ///         <c>mod:&lt;modId&gt;</c>。
        ///     </para>
        /// </summary>
        [JsonPropertyName("scopes")]
        public Dictionary<string, JsonElement>? Scopes { get; set; }

        /// <summary>
        ///     <para xml:lang="en">Gets or sets free-form extension data keyed by mod identifier.</para>
        ///     <para xml:lang="zh-CN">获取或设置按模组标识符索引的自由格式扩展数据。</para>
        /// </summary>
        [JsonPropertyName("extensions")]
        public Dictionary<string, JsonElement>? Extensions { get; set; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Deserializes a <see cref="RitsuShellThemeDocument" /> from JSON, matching property names
        ///         case-insensitively and allowing comments and trailing commas.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         从 JSON 流反序列化 <see cref="RitsuShellThemeDocument" />，匹配属性名时不区分大小写，并允许注释与尾随逗号。
        ///     </para>
        /// </summary>
        /// <param name="stream">
        ///     <para xml:lang="en">The readable stream containing the JSON document.</para>
        ///     <para xml:lang="zh-CN">包含 JSON 文档的可读流。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The deserialized document, or <see langword="null" /> if the JSON root is <c>null</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         反序列化后的文档；JSON 根值为 <c>null</c> 时为 <see langword="null" />。
        ///     </para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="stream" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="stream" /> 为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="JsonException">
        ///     <para xml:lang="en">The JSON is invalid or cannot be converted to a theme document.</para>
        ///     <para xml:lang="zh-CN">JSON 无效或无法转换为主题文档。</para>
        /// </exception>
        public static RitsuShellThemeDocument? Deserialize(Stream stream)
        {
            return JsonSerializer.Deserialize<RitsuShellThemeDocument>(stream, DefaultJsonOptions.Value);
        }

        internal static RitsuShellThemeDocument? Deserialize(ReadOnlySpan<byte> utf8Json)
        {
            return JsonSerializer.Deserialize<RitsuShellThemeDocument>(utf8Json, DefaultJsonOptions.Value);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Deserializes a <see cref="RitsuShellThemeDocument" /> from a JSON string, matching property names
        ///         case-insensitively and allowing comments and trailing commas.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         从 JSON 字符串反序列化 <see cref="RitsuShellThemeDocument" />，匹配属性名时不区分大小写，并允许注释与尾随逗号。
        ///     </para>
        /// </summary>
        /// <param name="json">
        ///     <para xml:lang="en">The JSON text containing the theme document.</para>
        ///     <para xml:lang="zh-CN">包含主题文档的 JSON 文本。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The deserialized document, or <see langword="null" /> if the JSON root is <c>null</c>.</para>
        ///     <para xml:lang="zh-CN">反序列化后的文档；若 JSON 根值为 <c>null</c> 则为 <see langword="null" />。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en"><paramref name="json" /> is <see langword="null" /> or whitespace.</para>
        ///     <para xml:lang="zh-CN"><paramref name="json" /> 为 <see langword="null" /> 或空白。</para>
        /// </exception>
        /// <exception cref="JsonException">
        ///     <para xml:lang="en">The JSON is invalid or cannot be converted to a theme document.</para>
        ///     <para xml:lang="zh-CN">JSON 无效或无法转换为主题文档。</para>
        /// </exception>
        public static RitsuShellThemeDocument? Deserialize(string json)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(json);
            return JsonSerializer.Deserialize<RitsuShellThemeDocument>(json, DefaultJsonOptions.Value);
        }

        internal RitsuShellThemeDocument CloneDetached()
        {
            Dictionary<string, JsonElement>? clonedScopes = null;
            if (Scopes != null)
            {
                clonedScopes = new(Scopes.Count, StringComparer.Ordinal);
                foreach (var (key, value) in Scopes)
                    clonedScopes[key] = value.Clone();
            }

            Dictionary<string, JsonElement>? clonedExtensions = null;
            if (Extensions != null)
            {
                clonedExtensions = new(Extensions.Count, StringComparer.Ordinal);
                foreach (var (key, value) in Extensions)
                    clonedExtensions[key] = value.Clone();
            }

            return new()
            {
                SchemaReference = SchemaReference,
                ThemeFormatVersion = ThemeFormatVersion,
                ThemeVersion = ThemeVersion,
                Id = Id,
                DisplayName = DisplayName,
                Inherits = Inherits,
                Palette = Palette?.Clone(),
                Text = Text?.Clone(),
                Surface = Surface?.Clone(),
                State = State?.Clone(),
                Metrics = Metrics?.Clone(),
                FontSize = FontSize?.Clone(),
                FontFamily = FontFamily?.Clone(),
                Core = Core?.Clone(),
                Semantic = Semantic?.Clone(),
                Components = Components?.Clone(),
                Scopes = clonedScopes,
                Extensions = clonedExtensions,
            };
        }
    }
}

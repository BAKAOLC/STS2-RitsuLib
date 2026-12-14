using System.Text.Json.Serialization;

namespace STS2RitsuLib.Utils
{
    /// <summary>
    ///     <para xml:lang="en">Represents a styled text span for UI code that renders rich diagnostic text.</para>
    ///     <para xml:lang="zh-CN">表示供界面代码渲染富格式诊断文本的带样式文本片段。</para>
    /// </summary>
    public sealed record RitsuTextSegment
    {
        /// <summary>
        ///     <para xml:lang="en">Plain text carried by this segment; defaults to <see cref="string.Empty" />.</para>
        ///     <para xml:lang="zh-CN">此片段包含的纯文本；默认为 <see cref="string.Empty" />。</para>
        /// </summary>
        [JsonPropertyName("text")]
        public string Text { get; init; } = "";

        /// <summary>
        ///     <para xml:lang="en">
        ///         Optional CSS-compatible foreground color, such as <c>#ff4747</c> or <c>rgb(255, 71, 71)</c>,
        ///         or <see langword="null" /> to inherit the default text color.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的 CSS 兼容前景色，例如 <c>#ff4747</c> 或 <c>rgb(255, 71, 71)</c>；为 <see langword="null" />
        ///         时继承默认文本颜色。
        ///     </para>
        /// </summary>
        [JsonPropertyName("color")]
        public string? Color { get; init; }

        /// <summary>
        ///     <para xml:lang="en"><see langword="true" /> when the segment should be rendered with bold emphasis.</para>
        ///     <para xml:lang="zh-CN">该片段应以粗体强调渲染时为 <see langword="true" />。</para>
        /// </summary>
        [JsonPropertyName("bold")]
        public bool Bold { get; init; }

        /// <summary>
        ///     <para xml:lang="en"><see langword="true" /> when the segment should be rendered with dimmed, secondary styling.</para>
        ///     <para xml:lang="zh-CN">该片段应以暗淡的次要文本样式渲染时为 <see langword="true" />。</para>
        /// </summary>
        [JsonPropertyName("dim")]
        public bool Dim { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Optional semantic role label for callers that apply richer presentation, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">供需要更丰富呈现的调用方使用的可选语义角色标签；未指定时为 <see langword="null" />。</para>
        /// </summary>
        [JsonPropertyName("kind")]
        public string? Kind { get; init; }
    }
}

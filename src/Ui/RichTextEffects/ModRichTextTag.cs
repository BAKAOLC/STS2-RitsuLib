using System.Globalization;
using Godot;

namespace STS2RitsuLib.Ui.RichTextEffects
{
    /// <summary>
    ///     <para xml:lang="en">Builds BBCode tags for mod rich-text effects.</para>
    ///     <para xml:lang="zh-CN">为模组富文本特效构建 BBCode 标签。</para>
    /// </summary>
    public static class ModRichTextTag
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a rich-text tag parameter. Its name is validated when the tag is built.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建富文本标签参数。参数名会在构建标签时进行验证。
        ///     </para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Parameter name, such as <c>seed</c> in <c>[glitch seed=123]</c>.</para>
        ///     <para xml:lang="zh-CN">参数名，例如 <c>[glitch seed=123]</c> 中的 <c>seed</c>。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">Parameter value; <see langword="null" /> values are omitted when formatting.</para>
        ///     <para xml:lang="zh-CN">参数值；格式化时会省略值为 <see langword="null" /> 的参数。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="ModRichTextTagParameter" /> carrying <paramref name="name" /> and <paramref name="value" />.</para>
        ///     <para xml:lang="zh-CN">包含 <paramref name="name" /> 与 <paramref name="value" /> 的新 <see cref="ModRichTextTagParameter" />。</para>
        /// </returns>
        public static ModRichTextTagParameter Param(string name, object? value)
        {
            return new(name, value);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Wraps <paramref name="text" /> in a BBCode tag with the supplied parameters.
        ///         Parameter values are formatted with culture-invariant syntax; <see langword="null" /> values
        ///         are omitted.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用带有指定参数的 BBCode 标签包裹 <paramref name="text" />。
        ///         参数值使用与区域性无关的格式；值为 <see langword="null" /> 的参数会被省略。
        ///     </para>
        /// </summary>
        /// <param name="bbcode">
        ///     <para xml:lang="en">BBCode tag name containing only letters, digits, <c>_</c>, <c>-</c>, <c>:</c>, or <c>.</c>.</para>
        ///     <para xml:lang="zh-CN">BBCode 标签名，仅允许字母、数字以及 <c>_</c>、<c>-</c>、<c>:</c>、<c>.</c> 字符。</para>
        /// </param>
        /// <param name="text">
        ///     <para xml:lang="en">Inner text wrapped between the opening and closing tags.</para>
        ///     <para xml:lang="zh-CN">包裹在起止标签之间的文本内容。</para>
        /// </param>
        /// <param name="parameters">
        ///     <para xml:lang="en">Optional tag parameters formatted into the opening tag.</para>
        ///     <para xml:lang="zh-CN">可选的标签参数，将格式化并写入起始标签。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Formatted BBCode string wrapping <paramref name="text" />.</para>
        ///     <para xml:lang="zh-CN">包裹了 <paramref name="text" /> 的格式化 BBCode 字符串。</para>
        /// </returns>
        public static string Wrap(string bbcode, string text, params ModRichTextTagParameter[] parameters)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(bbcode);
            ArgumentNullException.ThrowIfNull(text);
            ArgumentNullException.ThrowIfNull(parameters);

            var tag = NormalizeName(bbcode, "BBCode tag");
            var opening = BuildOpeningTag(tag, parameters);
            return $"{opening}{text}[/{tag}]";
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Wraps <paramref name="text" /> in a BBCode tag with parameters from an enumerable sequence.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用带有可枚举参数序列的 BBCode 标签包裹 <paramref name="text" />。
        ///     </para>
        /// </summary>
        /// <param name="bbcode">
        ///     <para xml:lang="en">BBCode tag name containing only letters, digits, <c>_</c>, <c>-</c>, <c>:</c>, or <c>.</c>.</para>
        ///     <para xml:lang="zh-CN">BBCode 标签名，仅允许字母、数字以及 <c>_</c>、<c>-</c>、<c>:</c>、<c>.</c> 字符。</para>
        /// </param>
        /// <param name="text">
        ///     <para xml:lang="en">Inner text wrapped between the opening and closing tags.</para>
        ///     <para xml:lang="zh-CN">包裹在起止标签之间的文本内容。</para>
        /// </param>
        /// <param name="parameters">
        ///     <para xml:lang="en">Sequence of tag parameters; entries with <see langword="null" /> values are omitted.</para>
        ///     <para xml:lang="zh-CN">标签参数序列；值为 <see langword="null" /> 的参数会被省略。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Formatted BBCode string wrapping <paramref name="text" />.</para>
        ///     <para xml:lang="zh-CN">包裹了 <paramref name="text" /> 的格式化 BBCode 字符串。</para>
        /// </returns>
        public static string Wrap(string bbcode, string text, IEnumerable<ModRichTextTagParameter> parameters)
        {
            ArgumentNullException.ThrowIfNull(parameters);
            return Wrap(bbcode, text, [.. parameters]);
        }

        internal static string NormalizeName(string value, string label)
        {
            var trimmed = value.Trim();
            if (trimmed.Length == 0)
                throw new ArgumentException($"{label} must not be empty.", nameof(value));

            foreach (var ch in trimmed.Where(ch => !char.IsLetterOrDigit(ch) && ch is not ('_' or '-' or ':' or '.')))
                throw new ArgumentException(
                    $"{label} '{trimmed}' contains unsupported character '{ch}'.",
                    nameof(value));

            return trimmed;
        }

        private static string BuildOpeningTag(string tag, IReadOnlyList<ModRichTextTagParameter> parameters)
        {
            if (parameters.Count == 0)
                return $"[{tag}]";

            var parts = new List<string>(parameters.Count);
            foreach (var parameter in parameters)
            {
                if (parameter.Value == null)
                    continue;

                var name = NormalizeName(parameter.Name, "BBCode parameter");
                parts.Add($"{name}={FormatValue(parameter.Value)}");
            }

            return parts.Count == 0
                ? $"[{tag}]"
                : $"[{tag} {string.Join(' ', parts)}]";
        }

        private static string FormatValue(object value)
        {
            return value switch
            {
                bool b => b ? "true" : "false",
                byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal
                    => ((IFormattable)value).ToString(null, CultureInfo.InvariantCulture),
                Color color => FormatColor(color),
                _ => FormatString(value.ToString() ?? string.Empty),
            };
        }

        private static string FormatColor(Color color)
        {
            var r = ToByte(color.R);
            var g = ToByte(color.G);
            var b = ToByte(color.B);
            var a = ToByte(color.A);
            return a == 255
                ? $"#{r:X2}{g:X2}{b:X2}"
                : $"#{r:X2}{g:X2}{b:X2}{a:X2}";
        }

        private static int ToByte(float value)
        {
            return Mathf.Clamp(Mathf.RoundToInt(value * 255f), 0, 255);
        }

        private static string FormatString(string value)
        {
            if (value.Length > 0 && value.All(IsBareValueChar))
                return value;

            return "\"" + value
                            .Replace("\\", @"\\", StringComparison.Ordinal)
                            .Replace("\"", "\\\"", StringComparison.Ordinal)
                            .Replace("]", "\\]", StringComparison.Ordinal)
                        + "\"";
        }

        private static bool IsBareValueChar(char ch)
        {
            return char.IsLetterOrDigit(ch) || ch is '_' or '-' or ':' or '.' or '#' or '+';
        }
    }
}

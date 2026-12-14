using Godot;

namespace STS2RitsuLib.Combat.Ui.ExtraCornerAmountLabels
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Describes a plain-text or rich-text badge in the unified provider API.
    ///     </para>
    ///     <para xml:lang="zh-CN">描述统一提供接口中的纯文本或富文本角标。</para>
    /// </summary>
    /// <param name="Text">
    ///     <para xml:lang="en">The badge text. Whitespace-only entries are ignored.</para>
    ///     <para xml:lang="zh-CN">角标文本；仅含空白的条目会被忽略。</para>
    /// </param>
    /// <param name="Corner">
    ///     <para xml:lang="en">
    ///         The built-in corner to use, or <see cref="ExtraIconAmountLabelCorner.Custom" /> to use
    ///         <paramref name="CustomRect" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         要使用的内置角落；使用 <see cref="ExtraIconAmountLabelCorner.Custom" /> 时改用
    ///         <paramref name="CustomRect" />。
    ///     </para>
    /// </param>
    /// <param name="CustomRect">
    ///     <para xml:lang="en">
    ///         The host-local bounds used for <see cref="ExtraIconAmountLabelCorner.Custom" />. Preset corners ignore
    ///         this value; custom entries with non-positive width or height are ignored.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         <see cref="ExtraIconAmountLabelCorner.Custom" /> 使用的宿主局部边界。内置角落会忽略此值；
    ///         宽度或高度非正的自定义条目也会被忽略。
    ///     </para>
    /// </param>
    /// <param name="FontColor">
    ///     <para xml:lang="en">
    ///         The optional foreground-color override, or <see langword="null" /> to use the host's color.
    ///     </para>
    ///     <para xml:lang="zh-CN">可选的前景色覆盖；为 <see langword="null" /> 时使用宿主颜色。</para>
    /// </param>
    /// <param name="FontOutlineColor">
    ///     <para xml:lang="en">
    ///         The optional outline-color override, or <see langword="null" /> to use the host's color.
    ///     </para>
    ///     <para xml:lang="zh-CN">可选的描边颜色覆盖；为 <see langword="null" /> 时使用宿主颜色。</para>
    /// </param>
    /// <param name="TextMode">
    ///     <para xml:lang="en">How <paramref name="Text" /> is rendered (plain text or rich text).</para>
    ///     <para xml:lang="zh-CN"><paramref name="Text" /> 的渲染模式（纯文本或富文本）。</para>
    /// </param>
    public readonly record struct ExtraIconAmountLabelSpec(
        string Text,
        ExtraIconAmountLabelCorner Corner,
        Rect2 CustomRect,
        Color? FontColor,
        Color? FontOutlineColor,
        ExtraIconAmountLabelTextMode TextMode = ExtraIconAmountLabelTextMode.Plain)
    {
        /// <summary>
        ///     <para xml:lang="en">Creates a badge description from a plain-text entry.</para>
        ///     <para xml:lang="zh-CN">根据纯文本条目创建角标描述。</para>
        /// </summary>
        /// <param name="slot">
        ///     <para xml:lang="en">The plain-text slot providing text, placement, and color overrides.</para>
        ///     <para xml:lang="zh-CN">提供文本、位置和颜色覆盖的纯文本条目。</para>
        /// </param>
        /// <param name="textMode">
        ///     <para xml:lang="en">The text rendering mode to apply to the badge.</para>
        ///     <para xml:lang="zh-CN">应用于角标的文本渲染模式。</para>
        /// </param>
        public ExtraIconAmountLabelSpec(ExtraIconAmountLabelSlot slot,
            ExtraIconAmountLabelTextMode textMode = ExtraIconAmountLabelTextMode.Plain)
            : this(slot.Text, slot.Corner, slot.CustomRect, slot.FontColor, slot.FontOutlineColor, textMode)
        {
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a badge description from a rich-text entry.</para>
        ///     <para xml:lang="zh-CN">根据富文本条目创建角标描述。</para>
        /// </summary>
        /// <param name="slot">
        ///     <para xml:lang="en">The rich-text slot providing markup text, placement, and color overrides.</para>
        ///     <para xml:lang="zh-CN">提供富文本内容、位置和颜色覆盖的富文本条目。</para>
        /// </param>
        public ExtraIconAmountLabelSpec(ExtraIconRichTextLabelSlot slot)
            : this(slot.Text, slot.Corner, slot.CustomRect, slot.FontColor, slot.FontOutlineColor,
                ExtraIconAmountLabelTextMode.RichText)
        {
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a badge at a built-in corner without color overrides.</para>
        ///     <para xml:lang="zh-CN">在内置角落创建不带颜色覆盖的角标。</para>
        /// </summary>
        /// <param name="text">
        ///     <para xml:lang="en">The badge text. Whitespace-only entries are ignored.</para>
        ///     <para xml:lang="zh-CN">角标文本；仅含空白的条目会被忽略。</para>
        /// </param>
        /// <param name="corner">
        ///     <para xml:lang="en">The built-in corner where the badge is placed.</para>
        ///     <para xml:lang="zh-CN">放置角标的内置角落。</para>
        /// </param>
        /// <param name="textMode">
        ///     <para xml:lang="en">The text rendering mode to apply to the badge.</para>
        ///     <para xml:lang="zh-CN">应用于角标的文本渲染模式。</para>
        /// </param>
        public ExtraIconAmountLabelSpec(string text, ExtraIconAmountLabelCorner corner,
            ExtraIconAmountLabelTextMode textMode = ExtraIconAmountLabelTextMode.Plain)
            : this(text, corner, default, null, null, textMode)
        {
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a badge with explicit bounds and no color overrides.</para>
        ///     <para xml:lang="zh-CN">创建具有显式边界且不带颜色覆盖的角标。</para>
        /// </summary>
        /// <param name="text">
        ///     <para xml:lang="en">The badge text. Whitespace-only entries are ignored.</para>
        ///     <para xml:lang="zh-CN">角标文本；仅含空白的条目会被忽略。</para>
        /// </param>
        /// <param name="corner">
        ///     <para xml:lang="en">
        ///         The corner mode, typically <see cref="ExtraIconAmountLabelCorner.Custom" /> when supplying
        ///         <paramref name="customRect" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         角落定位模式；提供 <paramref name="customRect" /> 时通常使用
        ///         <see cref="ExtraIconAmountLabelCorner.Custom" />。
        ///     </para>
        /// </param>
        /// <param name="customRect">
        ///     <para xml:lang="en">The host-local bounds used when <paramref name="corner" /> is custom.</para>
        ///     <para xml:lang="zh-CN"><paramref name="corner" /> 为自定义模式时使用的宿主局部边界。</para>
        /// </param>
        /// <param name="textMode">
        ///     <para xml:lang="en">The text rendering mode to apply to the badge.</para>
        ///     <para xml:lang="zh-CN">应用于角标的文本渲染模式。</para>
        /// </param>
        public ExtraIconAmountLabelSpec(string text, ExtraIconAmountLabelCorner corner, Rect2 customRect,
            ExtraIconAmountLabelTextMode textMode = ExtraIconAmountLabelTextMode.Plain)
            : this(text, corner, customRect, null, null, textMode)
        {
        }

        /// <summary>
        ///     <para xml:lang="en">Converts a plain-text entry to a badge description.</para>
        ///     <para xml:lang="zh-CN">将纯文本条目转换为角标描述。</para>
        /// </summary>
        /// <param name="slot">
        ///     <para xml:lang="en">The plain-text slot to convert.</para>
        ///     <para xml:lang="zh-CN">要转换的纯文本条目。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         An <see cref="ExtraIconAmountLabelSpec" /> in <see cref="ExtraIconAmountLabelTextMode.Plain" /> mode.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         处于 <see cref="ExtraIconAmountLabelTextMode.Plain" /> 模式的 <see cref="ExtraIconAmountLabelSpec" />。
        ///     </para>
        /// </returns>
        public static implicit operator ExtraIconAmountLabelSpec(ExtraIconAmountLabelSlot slot)
        {
            return new(slot);
        }

        /// <summary>
        ///     <para xml:lang="en">Converts a rich-text entry to a badge description.</para>
        ///     <para xml:lang="zh-CN">将富文本条目转换为角标描述。</para>
        /// </summary>
        /// <param name="slot">
        ///     <para xml:lang="en">The rich-text slot to convert.</para>
        ///     <para xml:lang="zh-CN">要转换的富文本条目。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         An <see cref="ExtraIconAmountLabelSpec" /> in <see cref="ExtraIconAmountLabelTextMode.RichText" />
        ///         mode.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         处于 <see cref="ExtraIconAmountLabelTextMode.RichText" /> 模式的
        ///         <see cref="ExtraIconAmountLabelSpec" />。
        ///     </para>
        /// </returns>
        public static implicit operator ExtraIconAmountLabelSpec(ExtraIconRichTextLabelSlot slot)
        {
            return new(slot);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a plain-text badge at a built-in corner.</para>
        ///     <para xml:lang="zh-CN">在内置角落创建纯文本角标。</para>
        /// </summary>
        /// <param name="corner">
        ///     <para xml:lang="en">The built-in corner where the badge is placed.</para>
        ///     <para xml:lang="zh-CN">放置角标的内置角落。</para>
        /// </param>
        /// <param name="text">
        ///     <para xml:lang="en">The plain badge text.</para>
        ///     <para xml:lang="zh-CN">纯文本角标内容。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new plain-text <see cref="ExtraIconAmountLabelSpec" />.</para>
        ///     <para xml:lang="zh-CN">新创建的纯文本 <see cref="ExtraIconAmountLabelSpec" />。</para>
        /// </returns>
        public static ExtraIconAmountLabelSpec Plain(ExtraIconAmountLabelCorner corner, string text)
        {
            return new(new ExtraIconAmountLabelSlot(text, corner));
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a rich-text badge at a built-in corner.</para>
        ///     <para xml:lang="zh-CN">在内置角落创建富文本角标。</para>
        /// </summary>
        /// <param name="corner">
        ///     <para xml:lang="en">The built-in corner where the badge is placed.</para>
        ///     <para xml:lang="zh-CN">放置角标的内置角落。</para>
        /// </param>
        /// <param name="text">
        ///     <para xml:lang="en">The rich-text badge markup.</para>
        ///     <para xml:lang="zh-CN">富文本角标标记内容。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new rich-text <see cref="ExtraIconAmountLabelSpec" />.</para>
        ///     <para xml:lang="zh-CN">新创建的富文本 <see cref="ExtraIconAmountLabelSpec" />。</para>
        /// </returns>
        public static ExtraIconAmountLabelSpec RichText(ExtraIconAmountLabelCorner corner, string text)
        {
            return new(new(text, corner));
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a plain-text badge with custom bounds.</para>
        ///     <para xml:lang="zh-CN">创建使用自定义边界的纯文本角标。</para>
        /// </summary>
        /// <param name="text">
        ///     <para xml:lang="en">The plain badge text.</para>
        ///     <para xml:lang="zh-CN">纯文本角标内容。</para>
        /// </param>
        /// <param name="customRect">
        ///     <para xml:lang="en">The host-local rectangle defining the badge bounds.</para>
        ///     <para xml:lang="zh-CN">定义角标边界的宿主局部矩形。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new custom-positioned plain-text <see cref="ExtraIconAmountLabelSpec" />.</para>
        ///     <para xml:lang="zh-CN">新创建的自定义位置纯文本 <see cref="ExtraIconAmountLabelSpec" />。</para>
        /// </returns>
        public static ExtraIconAmountLabelSpec PlainCustom(string text, Rect2 customRect)
        {
            return new(ExtraIconAmountLabelSlot.WithCustom(text, customRect));
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a rich-text badge with custom bounds.</para>
        ///     <para xml:lang="zh-CN">创建使用自定义边界的富文本角标。</para>
        /// </summary>
        /// <param name="text">
        ///     <para xml:lang="en">The rich-text badge markup.</para>
        ///     <para xml:lang="zh-CN">富文本角标标记内容。</para>
        /// </param>
        /// <param name="customRect">
        ///     <para xml:lang="en">The host-local rectangle defining the badge bounds.</para>
        ///     <para xml:lang="zh-CN">定义角标边界的宿主局部矩形。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new custom-positioned rich-text <see cref="ExtraIconAmountLabelSpec" />.</para>
        ///     <para xml:lang="zh-CN">新创建的自定义位置富文本 <see cref="ExtraIconAmountLabelSpec" />。</para>
        /// </returns>
        public static ExtraIconAmountLabelSpec RichTextCustom(string text, Rect2 customRect)
        {
            return new(ExtraIconRichTextLabelSlot.WithCustom(text, customRect));
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a plain-text badge from host-local edge offsets.</para>
        ///     <para xml:lang="zh-CN">根据宿主局部边缘偏移创建纯文本角标。</para>
        /// </summary>
        /// <param name="text">
        ///     <para xml:lang="en">The plain badge text.</para>
        ///     <para xml:lang="zh-CN">纯文本角标内容。</para>
        /// </param>
        /// <param name="left">
        ///     <para xml:lang="en">The host-local left edge offset.</para>
        ///     <para xml:lang="zh-CN">宿主局部左边缘偏移。</para>
        /// </param>
        /// <param name="top">
        ///     <para xml:lang="en">The host-local top edge offset.</para>
        ///     <para xml:lang="zh-CN">宿主局部上边缘偏移。</para>
        /// </param>
        /// <param name="right">
        ///     <para xml:lang="en">The host-local right edge offset.</para>
        ///     <para xml:lang="zh-CN">宿主局部右边缘偏移。</para>
        /// </param>
        /// <param name="bottom">
        ///     <para xml:lang="en">The host-local bottom edge offset.</para>
        ///     <para xml:lang="zh-CN">宿主局部下边缘偏移。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new custom-positioned plain-text <see cref="ExtraIconAmountLabelSpec" />.</para>
        ///     <para xml:lang="zh-CN">新创建的自定义位置纯文本 <see cref="ExtraIconAmountLabelSpec" />。</para>
        /// </returns>
        public static ExtraIconAmountLabelSpec PlainCustom(string text, float left, float top, float right,
            float bottom)
        {
            return new(ExtraIconAmountLabelSlot.WithCustom(text, left, top, right, bottom));
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a rich-text badge from host-local edge offsets.</para>
        ///     <para xml:lang="zh-CN">根据宿主局部边缘偏移创建富文本角标。</para>
        /// </summary>
        /// <param name="text">
        ///     <para xml:lang="en">The rich-text badge markup.</para>
        ///     <para xml:lang="zh-CN">富文本角标标记内容。</para>
        /// </param>
        /// <param name="left">
        ///     <para xml:lang="en">The host-local left edge offset.</para>
        ///     <para xml:lang="zh-CN">宿主局部左边缘偏移。</para>
        /// </param>
        /// <param name="top">
        ///     <para xml:lang="en">The host-local top edge offset.</para>
        ///     <para xml:lang="zh-CN">宿主局部上边缘偏移。</para>
        /// </param>
        /// <param name="right">
        ///     <para xml:lang="en">The host-local right edge offset.</para>
        ///     <para xml:lang="zh-CN">宿主局部右边缘偏移。</para>
        /// </param>
        /// <param name="bottom">
        ///     <para xml:lang="en">The host-local bottom edge offset.</para>
        ///     <para xml:lang="zh-CN">宿主局部下边缘偏移。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new custom-positioned rich-text <see cref="ExtraIconAmountLabelSpec" />.</para>
        ///     <para xml:lang="zh-CN">新创建的自定义位置富文本 <see cref="ExtraIconAmountLabelSpec" />。</para>
        /// </returns>
        public static ExtraIconAmountLabelSpec RichTextCustom(string text, float left, float top, float right,
            float bottom)
        {
            return new(ExtraIconRichTextLabelSlot.WithCustom(text, left, top, right, bottom));
        }
    }
}

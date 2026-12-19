using Godot;
using MegaCrit.Sts2.addons.mega_text;

namespace STS2RitsuLib.Combat.Ui.ExtraCornerAmountLabels
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Copies an <see cref="MegaCrit.Sts2.Core.Nodes.Relics.NRelicInventoryHolder" /> amount label's typography
    ///         to its extra badges.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         将 <see cref="MegaCrit.Sts2.Core.Nodes.Relics.NRelicInventoryHolder" /> 数量标签的排版样式复制到
    ///         额外角标。
    ///     </para>
    /// </summary>
    internal static class ExtraCornerRelicAmountStyle
    {
        private static readonly StringName MegaLabelThemeType = new("MegaLabel");
        private static readonly StringName LabelThemeType = new("Label");
        private static readonly StringName ShadowOffsetX = new("shadow_offset_x");
        private static readonly StringName ShadowOffsetY = new("shadow_offset_y");
        private static readonly StringName ShadowOutlineSize = new("shadow_outline_size");

        internal static void Apply(Control target, MegaLabel? amountOnRelic)
        {
            switch (target)
            {
                case MegaLabel label:
                    Apply(label, amountOnRelic);
                    break;
                case MegaRichTextLabel rich:
                    Apply(rich, amountOnRelic);
                    break;
            }
        }

        internal static void Apply(MegaLabel target, MegaLabel? amountOnRelic)
        {
            if (amountOnRelic == null)
            {
                ExtraCornerCombatFallbackFonts.Apply(target);
                return;
            }

            var size = amountOnRelic.GetThemeFontSize(ThemeConstants.Label.FontSize, LabelThemeType);
            if (size <= 0)
                size = amountOnRelic.GetThemeFontSize(ThemeConstants.Label.FontSize, MegaLabelThemeType);

            var autoSize = amountOnRelic.AutoSizeEnabled;
            var maxFontSize = autoSize
                ? amountOnRelic.MaxFontSize
                : size > 0
                    ? size
                    : amountOnRelic.MaxFontSize;
            target.MaxFontSize = maxFontSize;
            target.MinFontSize = Math.Min(amountOnRelic.MinFontSize, maxFontSize);
            target.AutoSizeEnabled = autoSize;
            if (!string.IsNullOrEmpty(amountOnRelic.ThemeTypeVariation))
                target.ThemeTypeVariation = amountOnRelic.ThemeTypeVariation;

            var font = amountOnRelic.GetThemeFont(ThemeConstants.Label.Font, LabelThemeType)
                       ?? amountOnRelic.GetThemeFont(ThemeConstants.Label.Font, MegaLabelThemeType);
            if (font != null)
                target.AddThemeFontOverride(ThemeConstants.Label.Font, font);

            if (size > 0)
                target.AddThemeFontSizeOverride(ThemeConstants.Label.FontSize, size);

            var color = amountOnRelic.GetThemeColor(ThemeConstants.Label.FontColor, LabelThemeType);
            if (color.A <= 0f)
                color = amountOnRelic.GetThemeColor(ThemeConstants.Label.FontColor, MegaLabelThemeType);
            if (color.A > 0f)
                target.AddThemeColorOverride(ThemeConstants.Label.FontColor, color);

            CopyRelicAmountOutlineAndShadow(target, amountOnRelic);
        }

        internal static void Apply(MegaRichTextLabel target, MegaLabel? amountOnRelic)
        {
            if (amountOnRelic == null)
            {
                ExtraCornerCombatFallbackFonts.Apply(target);
                return;
            }

            var size = amountOnRelic.GetThemeFontSize(ThemeConstants.Label.FontSize, LabelThemeType);
            if (size <= 0)
                size = amountOnRelic.GetThemeFontSize(ThemeConstants.Label.FontSize, MegaLabelThemeType);

            var autoSize = amountOnRelic.AutoSizeEnabled;
            var maxFontSize = autoSize
                ? amountOnRelic.MaxFontSize
                : size > 0
                    ? size
                    : amountOnRelic.MaxFontSize;
            target.MaxFontSize = maxFontSize;
            target.MinFontSize = Math.Min(amountOnRelic.MinFontSize, maxFontSize);
            target.AutoSizeEnabled = autoSize;
            if (!string.IsNullOrEmpty(amountOnRelic.ThemeTypeVariation))
                target.ThemeTypeVariation = amountOnRelic.ThemeTypeVariation;

            var font = amountOnRelic.GetThemeFont(ThemeConstants.Label.Font, LabelThemeType)
                       ?? amountOnRelic.GetThemeFont(ThemeConstants.Label.Font, MegaLabelThemeType);
            if (font != null)
                target.AddThemeFontOverride(ThemeConstants.RichTextLabel.NormalFont, font);

            if (size > 0)
            {
                target.AddThemeFontSizeOverride(ThemeConstants.RichTextLabel.NormalFontSize, size);
                target.AddThemeFontSizeOverride(ThemeConstants.RichTextLabel.BoldFontSize, size);
                target.AddThemeFontSizeOverride(ThemeConstants.RichTextLabel.BoldItalicsFontSize, size);
                target.AddThemeFontSizeOverride(ThemeConstants.RichTextLabel.ItalicsFontSize, size);
                target.AddThemeFontSizeOverride(ThemeConstants.RichTextLabel.MonoFontSize, size);
            }

            var color = amountOnRelic.GetThemeColor(ThemeConstants.Label.FontColor, LabelThemeType);
            if (color.A <= 0f)
                color = amountOnRelic.GetThemeColor(ThemeConstants.Label.FontColor, MegaLabelThemeType);
            if (color.A > 0f)
                target.AddThemeColorOverride(ThemeConstants.RichTextLabel.DefaultColor, color);

            CopyRelicAmountOutlineAndShadow(target, amountOnRelic);
        }

        private static void CopyRelicAmountOutlineAndShadow(MegaLabel target, MegaLabel source)
        {
            var outlineColor = source.GetThemeColor(ThemeConstants.Label.FontOutlineColor, LabelThemeType);
            if (outlineColor.A > 0f)
                target.AddThemeColorOverride(ThemeConstants.Label.FontOutlineColor, outlineColor);

            var shadowColor = source.GetThemeColor(ThemeConstants.Label.FontShadowColor, LabelThemeType);
            if (shadowColor.A > 0f)
                target.AddThemeColorOverride(ThemeConstants.Label.FontShadowColor, shadowColor);

            var outlineSize = source.GetThemeConstant(ThemeConstants.Label.OutlineSize, LabelThemeType);
            if (outlineSize > 0)
                target.AddThemeConstantOverride(ThemeConstants.Label.OutlineSize, outlineSize);

            var sx = source.GetThemeConstant(ShadowOffsetX, LabelThemeType);
            if (sx != 0)
                target.AddThemeConstantOverride(ShadowOffsetX, sx);

            var sy = source.GetThemeConstant(ShadowOffsetY, LabelThemeType);
            if (sy != 0)
                target.AddThemeConstantOverride(ShadowOffsetY, sy);

            var sos = source.GetThemeConstant(ShadowOutlineSize, LabelThemeType);
            if (sos != 0)
                target.AddThemeConstantOverride(ShadowOutlineSize, sos);
        }

        private static void CopyRelicAmountOutlineAndShadow(MegaRichTextLabel target, MegaLabel source)
        {
            var outlineColor = source.GetThemeColor(ThemeConstants.Label.FontOutlineColor, LabelThemeType);
            if (outlineColor.A > 0f)
                target.AddThemeColorOverride(ThemeConstants.RichTextLabel.FontOutlineColor, outlineColor);

            var shadowColor = source.GetThemeColor(ThemeConstants.Label.FontShadowColor, LabelThemeType);
            if (shadowColor.A > 0f)
                target.AddThemeColorOverride(ThemeConstants.RichTextLabel.FontShadowColor, shadowColor);

            var outlineSize = source.GetThemeConstant(ThemeConstants.Label.OutlineSize, LabelThemeType);
            if (outlineSize > 0)
                target.AddThemeConstantOverride(ThemeConstants.Label.OutlineSize, outlineSize);
        }
    }
}

using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Combat.Ui.ExtraCornerAmountLabels
{
    /// <summary>
    ///     <para xml:lang="en">Applies a fallback font when the host's base-game reference label is unavailable.</para>
    ///     <para xml:lang="zh-CN">当宿主的游戏原有参考标签不可用时，应用回退字体。</para>
    /// </summary>
    internal static class ExtraCornerCombatFallbackFonts
    {
        private const int DefaultFallbackFontSize = 22;
        private static readonly StringName MegaLabelThemeType = new("MegaLabel");

        internal static void Apply(MegaLabel target)
        {
            var vanilla = NCombatRoom.Instance?.Ui?.DrawPile?.GetNodeOrNull<MegaLabel>("CountContainer/Count");
            var font = vanilla?.GetThemeFont(ThemeConstants.Label.Font, MegaLabelThemeType);
            if (font != null)
            {
                var fallbackSize = vanilla?.GetThemeFontSize(ThemeConstants.Label.FontSize, MegaLabelThemeType) ?? 0;
                if (fallbackSize <= 0)
                    fallbackSize = DefaultFallbackFontSize;

                var autoSize = vanilla?.AutoSizeEnabled ?? false;
                var maxFontSize = autoSize && vanilla != null ? vanilla.MaxFontSize : fallbackSize;
                target.MaxFontSize = maxFontSize;
                target.MinFontSize = Math.Min(vanilla?.MinFontSize ?? target.MinFontSize, maxFontSize);
                target.AutoSizeEnabled = autoSize;
                target.AddThemeFontOverride(ThemeConstants.Label.Font, font);
                target.AddThemeFontSizeOverride(ThemeConstants.Label.FontSize, fallbackSize);
                return;
            }

            target.MaxFontSize = DefaultFallbackFontSize;
            target.MinFontSize = Math.Min(target.MinFontSize, DefaultFallbackFontSize);
            target.AutoSizeEnabled = false;
            target.AddThemeFontOverride(ThemeConstants.Label.Font,
                RitsuShellThemeValueCoerce.AsFont(null));
            target.AddThemeFontSizeOverride(ThemeConstants.Label.FontSize, DefaultFallbackFontSize);
        }

        internal static void Apply(MegaRichTextLabel target)
        {
            var vanilla = NCombatRoom.Instance?.Ui?.DrawPile?.GetNodeOrNull<MegaLabel>("CountContainer/Count");
            var font = vanilla?.GetThemeFont(ThemeConstants.Label.Font, MegaLabelThemeType);
            if (font != null)
            {
                var fallbackSize = vanilla?.GetThemeFontSize(ThemeConstants.Label.FontSize, MegaLabelThemeType) ?? 0;
                if (fallbackSize <= 0)
                    fallbackSize = DefaultFallbackFontSize;

                var autoSize = vanilla?.AutoSizeEnabled ?? false;
                var maxFontSize = autoSize && vanilla != null ? vanilla.MaxFontSize : fallbackSize;
                target.MaxFontSize = maxFontSize;
                target.MinFontSize = Math.Min(vanilla?.MinFontSize ?? target.MinFontSize, maxFontSize);
                target.AutoSizeEnabled = autoSize;
                target.AddThemeFontOverride(ThemeConstants.RichTextLabel.NormalFont, font);
                ApplyRichTextFontSize(target, fallbackSize);
                return;
            }

            target.MaxFontSize = DefaultFallbackFontSize;
            target.MinFontSize = Math.Min(target.MinFontSize, DefaultFallbackFontSize);
            target.AutoSizeEnabled = false;
            target.AddThemeFontOverride(ThemeConstants.RichTextLabel.NormalFont,
                RitsuShellThemeValueCoerce.AsFont(null));
            ApplyRichTextFontSize(target, DefaultFallbackFontSize);
        }

        private static void ApplyRichTextFontSize(MegaRichTextLabel target, int size)
        {
            target.AddThemeFontSizeOverride(ThemeConstants.RichTextLabel.NormalFontSize, size);
            target.AddThemeFontSizeOverride(ThemeConstants.RichTextLabel.BoldFontSize, size);
            target.AddThemeFontSizeOverride(ThemeConstants.RichTextLabel.BoldItalicsFontSize, size);
            target.AddThemeFontSizeOverride(ThemeConstants.RichTextLabel.ItalicsFontSize, size);
            target.AddThemeFontSizeOverride(ThemeConstants.RichTextLabel.MonoFontSize, size);
        }
    }
}

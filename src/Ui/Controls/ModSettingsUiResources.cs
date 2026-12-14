using Godot;
using MegaCrit.Sts2.Core.Assets;
using STS2RitsuLib.Utils;

namespace STS2RitsuLib.Settings
{
    /// <summary>
    ///     <para xml:lang="en">Provides shared base-game assets and material factories used by the mod settings UI.</para>
    ///     <para xml:lang="zh-CN">提供模组设置界面使用的共享原版游戏资源与材质工厂。</para>
    /// </summary>
    public static class ModSettingsUiResources
    {
        private static readonly Lazy<Theme> SettingsLineThemeCache = new(CreateSettingsLineTheme);

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets a shared copy of the base game's settings-line theme with text shadows and outlines removed so
        ///         settings rows remain readable on both light and dark surfaces. Callers must not modify the returned
        ///         resource.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取移除文字阴影与描边的原版设置行主题共享副本，确保设置行在浅色与深色背景上均清晰可读。
        ///         调用方不得修改返回的共享资源。
        ///     </para>
        /// </summary>
        public static Theme SettingsLineTheme => SettingsLineThemeCache.Value;

        /// <summary>
        ///     <para xml:lang="en">Gets the regular Kreon font used for standard settings text.</para>
        ///     <para xml:lang="zh-CN">获取标准设置文本使用的常规 Kreon 字体。</para>
        /// </summary>
        public static Font KreonRegular =>
            PreloadManager.Cache.GetAsset<Font>("res://themes/kreon_regular_shared.tres");

        /// <summary>
        ///     <para xml:lang="en">Gets the bold Kreon font used for emphasized settings labels and buttons.</para>
        ///     <para xml:lang="zh-CN">获取用于强调标签与按钮的粗体 Kreon 字体。</para>
        /// </summary>
        public static Font KreonBold =>
            PreloadManager.Cache.GetAsset<Font>("res://themes/kreon_bold_shared.tres");

        /// <summary>
        ///     <para xml:lang="en">Gets the bold Kreon font variant used by standard settings buttons.</para>
        ///     <para xml:lang="zh-CN">获取标准设置按钮使用的粗体 Kreon 字体变体。</para>
        /// </summary>
        public static Font KreonButton =>
            PreloadManager.Cache.GetAsset<Font>("res://themes/kreon_bold_glyph_space_two.tres");

        /// <summary>
        ///     <para xml:lang="en">Gets the base game's textured background used by settings action buttons.</para>
        ///     <para xml:lang="zh-CN">获取设置操作按钮使用的原版纹理背景。</para>
        /// </summary>
        public static Texture2D SettingsButtonTexture =>
            PreloadManager.Cache.GetAsset<Texture2D>("res://images/ui/reward_screen/reward_skip_button.png");

        private static Theme CreateSettingsLineTheme()
        {
            var nativeTheme = PreloadManager.Cache.GetAsset<Theme>("res://themes/settings_screen_line_header.tres");
            var theme = (Theme)nativeTheme.Duplicate();
            theme.SetColor("font_shadow_color", "RichTextLabel", Colors.Transparent);
            theme.SetColor("font_outline_color", "RichTextLabel", Colors.Transparent);
            theme.SetConstant("shadow_offset_x", "RichTextLabel", 0);
            theme.SetConstant("shadow_offset_y", "RichTextLabel", 0);
            theme.SetConstant("shadow_outline_size", "RichTextLabel", 0);
            theme.SetConstant("outline_size", "RichTextLabel", 0);
            return theme;
        }

        /// <summary>
        ///     <para xml:lang="en">Creates an HSV-tinted <see cref="ShaderMaterial" /> for the requested button tone.</para>
        ///     <para xml:lang="zh-CN">为指定的按钮色调创建经过 HSV 着色的 <see cref="ShaderMaterial" />。</para>
        /// </summary>
        /// <param name="tone">
        ///     <para xml:lang="en">The semantic button tone to apply.</para>
        ///     <para xml:lang="zh-CN">要应用的按钮语义色调。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="ShaderMaterial" /> tinted for <paramref name="tone" />.</para>
        ///     <para xml:lang="zh-CN">按 <paramref name="tone" /> 着色的新 <see cref="ShaderMaterial" />。</para>
        /// </returns>
        public static ShaderMaterial CreateToneMaterial(ModSettingsButtonTone tone)
        {
            return tone switch
            {
                ModSettingsButtonTone.Accent => MaterialUtils.CreateHsvShaderMaterial(0.82f, 1.4f, 0.8f),
                ModSettingsButtonTone.Danger => MaterialUtils.CreateHsvShaderMaterial(0.45f, 1.5f, 0.8f),
                _ => MaterialUtils.CreateHsvShaderMaterial(0.61f, 1.6f, 1.3f),
            };
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the outline color associated with the requested button tone.</para>
        ///     <para xml:lang="zh-CN">获取与指定按钮色调关联的描边颜色。</para>
        /// </summary>
        /// <param name="tone">
        ///     <para xml:lang="en">The semantic button tone to resolve.</para>
        ///     <para xml:lang="zh-CN">要解析的按钮语义色调。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The outline <see cref="Color" /> for <paramref name="tone" />.</para>
        ///     <para xml:lang="zh-CN">对应 <paramref name="tone" /> 的描边 <see cref="Color" />。</para>
        /// </returns>
        public static Color GetToneOutlineColor(ModSettingsButtonTone tone)
        {
            return tone switch
            {
                ModSettingsButtonTone.Accent => new(0.1274f, 0.26f, 0.14066f),
                ModSettingsButtonTone.Danger => new(0.29f, 0.14703f, 0.1421f),
                _ => new(0.2f, 0.1575f, 0.098f),
            };
        }
    }
}

using Godot;

namespace STS2RitsuLib.Utils
{
    /// <summary>
    ///     <para xml:lang="en">Factory helpers for Godot materials based on game shaders and visual conventions.</para>
    ///     <para xml:lang="zh-CN">基于游戏着色器和视觉规范创建 Godot 材质的工厂辅助方法。</para>
    /// </summary>
    public static partial class MaterialUtils
    {
        private const string HsvShaderPath = "res://shaders/hsv.gdshader";
        private const string DoomBarShaderPath = "res://scenes/combat/doom_bar.gdshader";

        private static NoiseTexture2D? _vanillaDoomBarNoiseTexture;
        private static ShaderMaterial? _unmodulatedHsvMaterial;

        private static Shader? _replaceHueShader;

        private static Shader? GameHsvShader => (Shader?)GD.Load<Shader>(HsvShaderPath)?.Duplicate();

        private static Shader? GameDoomBarShader => (Shader?)GD.Load<Shader>(DoomBarShaderPath)?.Duplicate();

        private static Shader ReplaceHueShader => _replaceHueShader ??= new()
        {
            Code = ReplaceHueShaderSource,
        };

        private static NoiseTexture2D VanillaDoomBarNoiseTexture =>
            _vanillaDoomBarNoiseTexture ??= CreateVanillaDoomBarNoiseTexture();

        /// <summary>
        ///     <para xml:lang="en">
        ///         Builds a <see cref="ShaderMaterial" /> that recolors the input texture toward a supplied RGB color
        ///         while preserving its shading and using its original saturation as the blend strength.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         构建一个 <see cref="ShaderMaterial" />，使输入纹理趋向指定 RGB 颜色，同时保留原有明暗层次，并以原始饱和度作为混合强度。
        ///     </para>
        /// </summary>
        /// <param name="r">
        ///     <para xml:lang="en">Red channel of the target color in the range 0–1.</para>
        ///     <para xml:lang="zh-CN">目标颜色的红色分量，范围为 0–1。</para>
        /// </param>
        /// <param name="g">
        ///     <para xml:lang="en">Green channel of the target color in the range 0–1.</para>
        ///     <para xml:lang="zh-CN">目标颜色的绿色分量，范围为 0–1。</para>
        /// </param>
        /// <param name="b">
        ///     <para xml:lang="en">Blue channel of the target color in the range 0–1.</para>
        ///     <para xml:lang="zh-CN">目标颜色的蓝色分量，范围为 0–1。</para>
        /// </param>
        /// <param name="brightness">
        ///     <para xml:lang="en">Brightness multiplier applied to the output in the range 0–2; defaults to <c>1</c>.</para>
        ///     <para xml:lang="zh-CN">应用于输出颜色的亮度倍率，范围为 0–2；默认值为 <c>1</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="ShaderMaterial" /> configured with the replace-hue shader.</para>
        ///     <para xml:lang="zh-CN">配置了色相替换着色器的新 <see cref="ShaderMaterial" />。</para>
        /// </returns>
        public static ShaderMaterial CreateReplaceHueShaderMaterial(float r, float g, float b, float brightness = 1f)
        {
            var material = new ShaderMaterial { Shader = ReplaceHueShader };
            material.SetShaderParameter("target_color", new Vector3(r, g, b));
            material.SetShaderParameter("brightness", brightness);
            return material;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Builds a <see cref="ShaderMaterial" /> using the game's HSV shader by converting the supplied RGB
        ///         values to HSV parameters.
        ///     </para>
        ///     <para xml:lang="zh-CN">将给定的 RGB 值转换为 HSV 参数后，使用游戏的 HSV 着色器构建 <see cref="ShaderMaterial" />。</para>
        /// </summary>
        /// <param name="r">
        ///     <para xml:lang="en">Red component in the range 0–1.</para>
        ///     <para xml:lang="zh-CN">红色分量，范围为 0–1。</para>
        /// </param>
        /// <param name="g">
        ///     <para xml:lang="en">Green component in the range 0–1.</para>
        ///     <para xml:lang="zh-CN">绿色分量，范围为 0–1。</para>
        /// </param>
        /// <param name="b">
        ///     <para xml:lang="en">Blue component in the range 0–1.</para>
        ///     <para xml:lang="zh-CN">蓝色分量，范围为 0–1。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="ShaderMaterial" /> using the game's HSV shader.</para>
        ///     <para xml:lang="zh-CN">使用游戏 HSV 着色器的新 <see cref="ShaderMaterial" />。</para>
        /// </returns>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">Thrown when the game's HSV shader resource cannot be loaded.</para>
        ///     <para xml:lang="zh-CN">当无法加载游戏的 HSV 着色器资源时引发。</para>
        /// </exception>
        [Obsolete("Prefer MaterialUtils.CreateReplaceHueShaderMaterial instead.")]
        public static ShaderMaterial CreateRgbShaderMaterial(float r, float g, float b)
        {
            var max = Math.Max(r, Math.Max(g, b));
            var min = Math.Min(r, Math.Min(g, b));
            var delta = max - min;

            float h = 0;
            if (delta != 0)
            {
                if (Mathf.IsEqualApprox(max, r)) h = (g - b) / delta + (g < b ? 6 : 0);
                else if (Mathf.IsEqualApprox(max, g)) h = (b - r) / delta + 2;
                else h = (r - g) / delta + 4;
                h /= 6;
            }

            var s = max == 0 ? 0 : delta / max;
            return CreateHsvShaderMaterial(h, s, max);
        }

        /// <summary>
        ///     <para xml:lang="en">Builds a <see cref="ShaderMaterial" /> using the game's HSV shader with the given parameters.</para>
        ///     <para xml:lang="zh-CN">使用游戏的 HSV 着色器和给定参数构建 <see cref="ShaderMaterial" />。</para>
        /// </summary>
        /// <param name="h">
        ///     <para xml:lang="en">Hue parameter assigned to the shader's <c>h</c> uniform.</para>
        ///     <para xml:lang="zh-CN">分配给着色器 <c>h</c> uniform 的色相参数。</para>
        /// </param>
        /// <param name="s">
        ///     <para xml:lang="en">Saturation parameter assigned to the shader's <c>s</c> uniform.</para>
        ///     <para xml:lang="zh-CN">分配给着色器 <c>s</c> uniform 的饱和度参数。</para>
        /// </param>
        /// <param name="v">
        ///     <para xml:lang="en">Value (brightness) parameter assigned to the shader's <c>v</c> uniform.</para>
        ///     <para xml:lang="zh-CN">分配给着色器 <c>v</c> uniform 的明度参数。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="ShaderMaterial" /> configured with the duplicated game HSV shader.</para>
        ///     <para xml:lang="zh-CN">配置了游戏 HSV 着色器副本的新 <see cref="ShaderMaterial" />。</para>
        /// </returns>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">Thrown when the game's HSV shader resource cannot be loaded.</para>
        ///     <para xml:lang="zh-CN">当无法加载游戏的 HSV 着色器资源时引发。</para>
        /// </exception>
        public static ShaderMaterial CreateHsvShaderMaterial(float h, float s, float v)
        {
            var shader = GameHsvShader ??
                         throw new InvalidOperationException($"Failed to load HSV shader ({HsvShaderPath}).");

            var material = new ShaderMaterial
            {
                Shader = shader,
            };

            material.SetShaderParameter("h", h);
            material.SetShaderParameter("s", s);
            material.SetShaderParameter("v", v);

            return material;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns a <see cref="ShaderMaterial" /> built from the game's HSV shader configured to preserve
        ///         the original colors (identity modulation: <c>h=0</c>, <c>s=1</c>, <c>v=1</c>).
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回由游戏 HSV 着色器构建的 <see cref="ShaderMaterial" />，配置为保留原始颜色（恒等调制：<c>h=0</c>、<c>s=1</c>、
        ///         <c>v=1</c>）。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A duplicated <see cref="ShaderMaterial" /> configured with identity HSV modulation.</para>
        ///     <para xml:lang="zh-CN">配置了恒等 HSV 调制的 <see cref="ShaderMaterial" /> 副本。</para>
        /// </returns>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">Thrown on first initialization when the game's HSV shader resource cannot be loaded.</para>
        ///     <para xml:lang="zh-CN">当首次初始化无法加载游戏的 HSV 着色器资源时引发。</para>
        /// </exception>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         Use this to override a card frame's <c>FrameMaterial</c> without additional color modulation
        ///         while retaining the vanilla shader pipeline.
        ///     </para>
        ///     <para xml:lang="zh-CN">可在保留原版着色器管线的同时覆盖卡牌框的 <c>FrameMaterial</c>，而不引入额外颜色调制。</para>
        /// </remarks>
        public static ShaderMaterial CreateUnmodulatedHsvShaderMaterial()
        {
            _unmodulatedHsvMaterial ??= CreateHsvShaderMaterial(0f, 1f, 1f);
            return (ShaderMaterial)_unmodulatedHsvMaterial.Duplicate();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Builds a <see cref="ShaderMaterial" /> using the game's Doom health bar shader
        ///         (<c>doom_bar.gdshader</c>) with the same noise settings as <c>health_bar.tscn</c> and a
        ///         caller-supplied gradient.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用游戏的灾厄生命条着色器（<c>doom_bar.gdshader</c>）构建 <see cref="ShaderMaterial" />，并采用与
        ///         <c>health_bar.tscn</c> 相同的噪声设置以及调用方提供的渐变纹理。
        ///     </para>
        /// </summary>
        /// <param name="gradientTexture">
        ///     <para xml:lang="en">1D gradient texture assigned to the shader's <c>gradient_tex</c> uniform.</para>
        ///     <para xml:lang="zh-CN">分配给着色器 <c>gradient_tex</c> uniform 的一维渐变纹理。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="ShaderMaterial" /> configured with the Doom bar shader, noise, and gradient.</para>
        ///     <para xml:lang="zh-CN">配置了灾厄生命条着色器、噪声纹理和渐变纹理的新 <see cref="ShaderMaterial" />。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="gradientTexture" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="gradientTexture" /> 为 <see langword="null" /> 时引发。</para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">Thrown when the game's Doom bar shader resource cannot be loaded.</para>
        ///     <para xml:lang="zh-CN">当无法加载游戏的灾厄生命条着色器资源时引发。</para>
        /// </exception>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         Use it as <c>HealthBarForecastSegment.OverlayMaterial</c> on a custom forecast overlay to resemble
        ///         the vanilla Doom strip; see also <see cref="CreateVanillaDoomBarGradientTexture" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可将其用作自定义预测叠加层的 <c>HealthBarForecastSegment.OverlayMaterial</c>，以呈现原版灾厄条效果；另见
        ///         <see cref="CreateVanillaDoomBarGradientTexture" />。
        ///     </para>
        /// </remarks>
        public static ShaderMaterial CreateDoomBarShaderMaterial(GradientTexture1D gradientTexture)
        {
            ArgumentNullException.ThrowIfNull(gradientTexture);

            var shader = GameDoomBarShader;
            if (shader == null)
                throw new InvalidOperationException($"Failed to load doom bar shader ({DoomBarShaderPath}).");

            var material = new ShaderMaterial { Shader = shader };
            material.SetShaderParameter("noise_tex", VanillaDoomBarNoiseTexture);
            material.SetShaderParameter("gradient_tex", gradientTexture);
            return material;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a <see cref="GradientTexture1D" /> matching the vanilla Doom bar segment in
        ///         <c>health_bar.tscn</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">创建与 <c>health_bar.tscn</c> 中原版灾厄生命条片段匹配的 <see cref="GradientTexture1D" />。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="GradientTexture1D" /> populated with the vanilla Doom bar color stops.</para>
        ///     <para xml:lang="zh-CN">填充了原版灾厄生命条颜色停靠点的新 <see cref="GradientTexture1D" />。</para>
        /// </returns>
        public static GradientTexture1D CreateVanillaDoomBarGradientTexture()
        {
            var gradient = new Gradient();
            gradient.AddPoint(0f, new(0.300863f, 0.162626f, 0.528347f));
            gradient.AddPoint(0.514583f, new(0.513726f, 0.254902f, 0.505882f));
            gradient.AddPoint(1f, new(0.354657f, 0.0421873f, 0.437114f));
            return new() { Gradient = gradient };
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a <see cref="NoiseTexture2D" /> matching the Doom bar noise settings in
        ///         <c>health_bar.tscn</c> (Perlin noise, frequency <c>0.0383</c>).
        ///     </para>
        ///     <para xml:lang="zh-CN">创建与 <c>health_bar.tscn</c> 中灾厄生命条设置匹配的 <see cref="NoiseTexture2D" />（Perlin 噪声，频率 <c>0.0383</c>）。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="NoiseTexture2D" /> configured with Perlin noise at frequency <c>0.0383</c>.</para>
        ///     <para xml:lang="zh-CN">配置为频率 <c>0.0383</c> 的 Perlin 噪声的新 <see cref="NoiseTexture2D" />。</para>
        /// </returns>
        public static NoiseTexture2D CreateVanillaDoomBarNoiseTexture()
        {
            var noise = new FastNoiseLite
            {
                NoiseType = FastNoiseLite.NoiseTypeEnum.Perlin,
                Frequency = 0.0383f,
            };

            return new() { Noise = noise };
        }
    }
}

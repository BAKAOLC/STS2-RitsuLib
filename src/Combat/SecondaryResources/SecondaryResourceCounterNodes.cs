using System.Reflection;
using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using STS2RitsuLib.Compat;
using STS2RitsuLib.Scaffolding.Godot;
using STS2RitsuLib.Utils;

namespace STS2RitsuLib.Combat.SecondaryResources
{
    /// <summary>
    ///     <para xml:lang="en">Describes a hover-tip request for a secondary-resource display.</para>
    ///     <para xml:lang="zh-CN">描述次级资源显示节点的悬停提示请求。</para>
    /// </summary>
    /// <param name="Definition">
    ///     <para xml:lang="en">The secondary-resource definition to display.</para>
    ///     <para xml:lang="zh-CN">要显示的次级资源定义。</para>
    /// </param>
    /// <param name="Amount">
    ///     <para xml:lang="en">The current amount supplied to the hover tip's localization variables.</para>
    ///     <para xml:lang="zh-CN">提供给悬停提示本地化变量的当前数量。</para>
    /// </param>
    /// <param name="MaxAmount">
    ///     <para xml:lang="en">
    ///         The optional maximum amount supplied to the hover tip's localization variables, or
    ///         <see langword="null" /> when the resource has no maximum.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供给悬停提示本地化变量的可选最大数量；资源没有上限时为 <see langword="null" />。
    ///     </para>
    /// </param>
    public readonly record struct SecondaryResourceHoverTipRequest(
        SecondaryResourceDefinition Definition,
        int Amount = 1,
        int? MaxAmount = null);

    /// <summary>
    ///     <para xml:lang="en">Provides layout and resource context used to position a secondary-resource hover tip.</para>
    ///     <para xml:lang="zh-CN">提供用于定位次级资源悬停提示的布局与资源上下文。</para>
    /// </summary>
    /// <param name="Owner">
    ///     <para xml:lang="en">The display control that owns the hover tip.</para>
    ///     <para xml:lang="zh-CN">拥有该悬停提示的显示控件。</para>
    /// </param>
    /// <param name="TipSet">
    ///     <para xml:lang="en">The created hover-tip set node being positioned.</para>
    ///     <para xml:lang="zh-CN">正在定位的已创建悬停提示集合节点。</para>
    /// </param>
    /// <param name="Definition">
    ///     <para xml:lang="en">The secondary-resource definition represented by the hover tip.</para>
    ///     <para xml:lang="zh-CN">该悬停提示表示的次级资源定义。</para>
    /// </param>
    /// <param name="Amount">
    ///     <para xml:lang="en">The current resource amount shown in the hover tip.</para>
    ///     <para xml:lang="zh-CN">悬停提示中显示的当前资源数量。</para>
    /// </param>
    /// <param name="MaxAmount">
    ///     <para xml:lang="en">
    ///         The optional maximum resource amount shown in the hover tip, or <see langword="null" /> when the
    ///         resource has no maximum.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         悬停提示中显示的可选最大资源数量；资源没有上限时为 <see langword="null" />。
    ///     </para>
    /// </param>
    public readonly record struct SecondaryResourceHoverTipPlacementContext(
        Control Owner,
        NHoverTipSet TipSet,
        SecondaryResourceDefinition Definition,
        int Amount,
        int? MaxAmount);

    /// <summary>
    ///     <para xml:lang="en">Configures hover-tip behavior for secondary-resource displays.</para>
    ///     <para xml:lang="zh-CN">配置次级资源显示节点的悬停提示行为。</para>
    /// </summary>
    public sealed record SecondaryResourceHoverTipStyle
    {
        private const float DefaultGap = 20f;

        /// <summary>
        ///     <para xml:lang="en">Gets whether the display shows a hover tip on pointer hover.</para>
        ///     <para xml:lang="zh-CN">获取指针悬停在显示节点上时是否显示悬停提示。</para>
        /// </summary>
        public bool Enabled { get; init; } = true;

        /// <summary>
        ///     <para xml:lang="en">Gets the resolver that computes the hover tip's screen-space top-left position.</para>
        ///     <para xml:lang="zh-CN">获取用于计算悬停提示左上角屏幕空间位置的函数。</para>
        /// </summary>
        public Func<SecondaryResourceHoverTipPlacementContext, Vector2> ResolveGlobalPosition { get; init; } =
            ResolveAboveOwner;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the additional screen-space offset added after <see cref="ResolveGlobalPosition" /> runs.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取在 <see cref="ResolveGlobalPosition" /> 计算完成后额外叠加的屏幕空间偏移。</para>
        /// </summary>
        public Vector2 ScreenOffset { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Gets the shared default hover-tip style.</para>
        ///     <para xml:lang="zh-CN">获取共享的默认悬停提示样式。</para>
        /// </summary>
        public static SecondaryResourceHoverTipStyle Default { get; } = new();

        private static Vector2 ResolveAboveOwner(SecondaryResourceHoverTipPlacementContext context)
        {
            var ownerRect = context.Owner.GetGlobalRect();
            var tipSize = context.TipSet.Size;
            if (tipSize.X < 1f || tipSize.Y < 1f)
                tipSize = context.TipSet.GetCombinedMinimumSize();

            return new(
                ownerRect.Position.X + ownerRect.Size.X * 0.5f - tipSize.X * 0.5f,
                ownerRect.Position.Y - tipSize.Y - DefaultGap);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Configures the appearance and hover tip of a secondary-resource icon.</para>
    ///     <para xml:lang="zh-CN">配置次级资源图标的外观与悬停提示。</para>
    /// </summary>
    public sealed record SecondaryResourceIconStyle
    {
        /// <summary>
        ///     <para xml:lang="en">Gets the root control and icon rectangle size.</para>
        ///     <para xml:lang="zh-CN">获取根控件及图标矩形的尺寸。</para>
        /// </summary>
        public Vector2 Size { get; init; } = new(46f, 46f);

        /// <summary>
        ///     <para xml:lang="en">Gets the icon offset within the root control.</para>
        ///     <para xml:lang="zh-CN">获取图标在根控件内的偏移。</para>
        /// </summary>
        public Vector2 IconOffset { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Gets the icon texture's size-expansion mode.</para>
        ///     <para xml:lang="zh-CN">获取图标贴图的尺寸扩展模式。</para>
        /// </summary>
        public TextureRect.ExpandModeEnum ExpandMode { get; init; } = TextureRect.ExpandModeEnum.IgnoreSize;

        /// <summary>
        ///     <para xml:lang="en">Gets the icon texture's stretch mode.</para>
        ///     <para xml:lang="zh-CN">获取图标贴图的拉伸模式。</para>
        /// </summary>
        public TextureRect.StretchModeEnum StretchMode { get; init; } =
            TextureRect.StretchModeEnum.KeepAspectCentered;

        /// <summary>
        ///     <para xml:lang="en">Gets the optional hover-tip style; <see langword="null" /> disables hover tips.</para>
        ///     <para xml:lang="zh-CN">获取可选的悬停提示样式；为 <see langword="null" /> 时禁用悬停提示。</para>
        /// </summary>
        public SecondaryResourceHoverTipStyle? HoverTip { get; init; } =
            SecondaryResourceHoverTipStyle.Default;

        /// <summary>
        ///     <para xml:lang="en">Gets the shared default icon style.</para>
        ///     <para xml:lang="zh-CN">获取共享的默认图标样式。</para>
        /// </summary>
        public static SecondaryResourceIconStyle Default { get; } = new();
    }

    /// <summary>
    ///     <para xml:lang="en">Configures visual feedback when a secondary-resource counter increases.</para>
    ///     <para xml:lang="zh-CN">配置次级资源计数器增加时的视觉反馈。</para>
    /// </summary>
    public sealed record SecondaryResourceCounterGainFeedback
    {
        private const string IroncladEnergyBackVfxPath =
            "res://scenes/vfx/energy/ironclad/ironclad_energy_vfx_back.tscn";

        private const string IroncladEnergyFrontVfxPath =
            "res://scenes/vfx/energy/ironclad/ironclad_energy_vfx_front.tscn";

        /// <summary>
        ///     <para xml:lang="en">Gets the ordered effects played when the displayed amount increases.</para>
        ///     <para xml:lang="zh-CN">获取显示数量增加时按顺序播放的效果。</para>
        /// </summary>
        public IReadOnlyList<SecondaryResourceCounterGainEffect> Effects { get; init; } = [];

        /// <summary>
        ///     <para xml:lang="en">Gets a shared feedback configuration with no effects.</para>
        ///     <para xml:lang="zh-CN">获取不包含任何效果的共享反馈配置。</para>
        /// </summary>
        public static SecondaryResourceCounterGainFeedback None { get; } = new();

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets Stars-counter-style gain feedback scaled from the current icon's rendered size.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取根据当前图标实际渲染尺寸缩放的辉星计数器式增加反馈。</para>
        /// </summary>
        public static SecondaryResourceCounterGainFeedback StarCounterLike { get; } = From(
            SecondaryResourceCounterGainEffects.IconBrightnessFlash(),
            SecondaryResourceCounterGainEffects.StarCounterLikeBurst());

        /// <summary>
        ///     <para xml:lang="en">Gets Energy-counter-style gain feedback using the base game's energy particle scenes.</para>
        ///     <para xml:lang="zh-CN">获取使用原版能量粒子场景的能量计数器式增加反馈。</para>
        /// </summary>
        public static SecondaryResourceCounterGainFeedback EnergyCounterLike { get; } = From(
            SecondaryResourceCounterGainEffects.EnergyCounterLikeParticles(
                IroncladEnergyBackVfxPath,
                IroncladEnergyFrontVfxPath));

        /// <summary>
        ///     <para xml:lang="en">Creates gain feedback from the supplied non-null effects.</para>
        ///     <para xml:lang="zh-CN">根据提供的非空效果创建增加反馈。</para>
        /// </summary>
        /// <param name="effects">
        ///     <para xml:lang="en">The ordered effects to play on gain; <see langword="null" /> entries are ignored.</para>
        ///     <para xml:lang="zh-CN">数量增加时按顺序播放的效果；<see langword="null" /> 条目会被忽略。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="SecondaryResourceCounterGainFeedback" /> containing the non-null effects.</para>
        ///     <para xml:lang="zh-CN">包含所有非空效果的新 <see cref="SecondaryResourceCounterGainFeedback" /> 实例。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="effects" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="effects" /> 为 <see langword="null" />。</para>
        /// </exception>
        public static SecondaryResourceCounterGainFeedback From(params SecondaryResourceCounterGainEffect[] effects)
        {
            ArgumentNullException.ThrowIfNull(effects);
            return new()
            {
                Effects = [.. effects.Where(static effect => effect != null)],
            };
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Defines one visual effect played when a secondary-resource counter increases.</para>
    ///     <para xml:lang="zh-CN">定义次级资源计数器增加时播放的一项视觉效果。</para>
    /// </summary>
    public abstract record SecondaryResourceCounterGainEffect;

    /// <summary>
    ///     <para xml:lang="en">Flashes the resource icon using the game's HSV brightness shader.</para>
    ///     <para xml:lang="zh-CN">使用游戏的 HSV 亮度着色器使图标闪烁。</para>
    /// </summary>
    /// <param name="BrightnessFrom">
    ///     <para xml:lang="en">The initial HSV shader brightness value at the start of the flash.</para>
    ///     <para xml:lang="zh-CN">闪烁开始时的初始 HSV 着色器亮度值。</para>
    /// </param>
    /// <param name="BrightnessTo">
    ///     <para xml:lang="en">The target HSV shader brightness value at the end of the flash.</para>
    ///     <para xml:lang="zh-CN">闪烁结束时的目标 HSV 着色器亮度值。</para>
    /// </param>
    /// <param name="DurationSeconds">
    ///     <para xml:lang="en">The flash tween duration in seconds.</para>
    ///     <para xml:lang="zh-CN">闪烁补间动画的持续时间（秒）。</para>
    /// </param>
    public sealed record SecondaryResourceCounterIconBrightnessFlashEffect(
        float BrightnessFrom = 2f,
        float BrightnessTo = 1f,
        double DurationSeconds = 0.2) : SecondaryResourceCounterGainEffect;

    /// <summary>
    ///     <para xml:lang="en">Creates a one-shot Stars-counter-style burst from the current resource icon.</para>
    ///     <para xml:lang="zh-CN">根据当前资源图标创建一次性的辉星计数器式爆发效果。</para>
    /// </summary>
    /// <param name="Color">
    ///     <para xml:lang="en">The tint color applied to the burst particles.</para>
    ///     <para xml:lang="zh-CN">应用于爆发粒子的着色颜色。</para>
    /// </param>
    /// <param name="DurationSeconds">
    ///     <para xml:lang="en">The lifetime of the one-shot burst effect in seconds.</para>
    ///     <para xml:lang="zh-CN">一次性爆发效果的持续时间（秒）。</para>
    /// </param>
    public sealed record SecondaryResourceCounterStarCounterLikeBurstEffect(
        Color Color,
        double DurationSeconds = 1.0) : SecondaryResourceCounterGainEffect;

    /// <summary>
    ///     <para xml:lang="en">Uses the game's energy-effect scenes as Energy-counter-style particles.</para>
    ///     <para xml:lang="zh-CN">使用游戏的能量特效场景生成能量计数器式粒子效果。</para>
    /// </summary>
    /// <param name="BackScenePath">
    ///     <para xml:lang="en">The Godot resource path to the particle scene placed behind the counter icon.</para>
    ///     <para xml:lang="zh-CN">置于计数器图标后方的粒子场景 Godot 资源路径。</para>
    /// </param>
    /// <param name="FrontScenePath">
    ///     <para xml:lang="en">
    ///         The Godot resource path to the particle scene placed in front of the icon and behind the amount label.
    ///     </para>
    ///     <para xml:lang="zh-CN">置于计数器图标前方且位于数量标签后方的粒子场景 Godot 资源路径。</para>
    /// </param>
    /// <param name="Offset">
    ///     <para xml:lang="en">The position offset relative to the rendered icon center.</para>
    ///     <para xml:lang="zh-CN">相对于图标实际渲染中心的位置偏移。</para>
    /// </param>
    /// <param name="Scale">
    ///     <para xml:lang="en">
    ///         The optional explicit particle scale, or <see langword="null" /> to scale automatically from the
    ///         rendered icon size.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         可选的显式粒子缩放比例；为 <see langword="null" /> 时根据图标实际渲染尺寸自动缩放。
    ///     </para>
    /// </param>
    public sealed record SecondaryResourceCounterEnergyCounterLikeParticlesEffect(
        string BackScenePath,
        string FrontScenePath,
        Vector2 Offset = default,
        Vector2? Scale = null) : SecondaryResourceCounterGainEffect;

    /// <summary>
    ///     <para xml:lang="en">Instantiates a caller-supplied scene as a one-shot gain effect.</para>
    ///     <para xml:lang="zh-CN">将调用方提供的场景实例化为一次性的增加效果。</para>
    /// </summary>
    /// <param name="ScenePath">
    ///     <para xml:lang="en">The Godot resource path to the <see cref="Node2D" /> scene instantiated on each gain.</para>
    ///     <para xml:lang="zh-CN">每次数量增加时实例化的 <see cref="Node2D" /> 场景 Godot 资源路径。</para>
    /// </param>
    /// <param name="Offset">
    ///     <para xml:lang="en">The position offset relative to the rendered icon center.</para>
    ///     <para xml:lang="zh-CN">相对于图标实际渲染中心的位置偏移。</para>
    /// </param>
    /// <param name="Scale">
    ///     <para xml:lang="en">
    ///         The optional explicit scale applied to the instantiated node, or <see langword="null" /> to keep the
    ///         scene's authored scale.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         应用于实例化节点的可选显式缩放比例；为 <see langword="null" /> 时保留场景原始缩放。
    ///     </para>
    /// </param>
    /// <param name="BehindCounter">
    ///     <para xml:lang="en"><see langword="true" /> to place the burst behind the counter; <see langword="false" /> to place it in front.</para>
    ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时将爆发效果置于计数器后方；为 <see langword="false" /> 时置于前方。</para>
    /// </param>
    public sealed record SecondaryResourceCounterSceneBurstEffect(
        string ScenePath,
        Vector2 Offset = default,
        Vector2? Scale = null,
        bool BehindCounter = true) : SecondaryResourceCounterGainEffect;

    /// <summary>
    ///     <para xml:lang="en">Creates built-in secondary-resource counter gain effects.</para>
    ///     <para xml:lang="zh-CN">创建内置的次级资源计数器增加效果。</para>
    /// </summary>
    public static class SecondaryResourceCounterGainEffects
    {
        /// <summary>
        ///     <para xml:lang="en">Creates an icon-brightness flash effect.</para>
        ///     <para xml:lang="zh-CN">创建图标亮度闪烁效果。</para>
        /// </summary>
        /// <param name="brightnessFrom">
        ///     <para xml:lang="en">The initial HSV shader brightness value at the start of the flash.</para>
        ///     <para xml:lang="zh-CN">闪烁开始时的初始 HSV 着色器亮度值。</para>
        /// </param>
        /// <param name="brightnessTo">
        ///     <para xml:lang="en">The target HSV shader brightness value at the end of the flash.</para>
        ///     <para xml:lang="zh-CN">闪烁结束时的目标 HSV 着色器亮度值。</para>
        /// </param>
        /// <param name="durationSeconds">
        ///     <para xml:lang="en">The non-negative flash duration in seconds.</para>
        ///     <para xml:lang="zh-CN">非负的闪烁持续时间（秒）。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="SecondaryResourceCounterIconBrightnessFlashEffect" />.</para>
        ///     <para xml:lang="zh-CN">新的 <see cref="SecondaryResourceCounterIconBrightnessFlashEffect" /> 实例。</para>
        /// </returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en"><paramref name="durationSeconds" /> is negative.</para>
        ///     <para xml:lang="zh-CN"><paramref name="durationSeconds" /> 为负数。</para>
        /// </exception>
        public static SecondaryResourceCounterIconBrightnessFlashEffect IconBrightnessFlash(
            float brightnessFrom = 2f,
            float brightnessTo = 1f,
            double durationSeconds = 0.2)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(durationSeconds);
            return new(brightnessFrom, brightnessTo, durationSeconds);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a Stars-counter-style burst from the current resource icon.</para>
        ///     <para xml:lang="zh-CN">根据当前资源图标创建辉星计数器式爆发效果。</para>
        /// </summary>
        /// <param name="color">
        ///     <para xml:lang="en">
        ///         The optional burst tint color, or <see langword="null" /> to use the default pale-blue Stars tint.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的爆发着色颜色；为 <see langword="null" /> 时使用默认的淡蓝色辉星色调。</para>
        /// </param>
        /// <param name="durationSeconds">
        ///     <para xml:lang="en">The non-negative burst duration in seconds.</para>
        ///     <para xml:lang="zh-CN">非负的爆发持续时间（秒）。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="SecondaryResourceCounterStarCounterLikeBurstEffect" />.</para>
        ///     <para xml:lang="zh-CN">新的 <see cref="SecondaryResourceCounterStarCounterLikeBurstEffect" /> 实例。</para>
        /// </returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en"><paramref name="durationSeconds" /> is negative.</para>
        ///     <para xml:lang="zh-CN"><paramref name="durationSeconds" /> 为负数。</para>
        /// </exception>
        public static SecondaryResourceCounterStarCounterLikeBurstEffect StarCounterLikeBurst(
            Color? color = null,
            double durationSeconds = 1.0)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(durationSeconds);
            return new(color ?? new Color(0.77f, 0.93f, 1f),
                durationSeconds);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates an Energy-counter-style effect from the game's energy particle scenes.</para>
        ///     <para xml:lang="zh-CN">使用游戏的能量粒子场景创建能量计数器式效果。</para>
        /// </summary>
        /// <param name="backScenePath">
        ///     <para xml:lang="en">The Godot resource path to the particle scene placed behind the counter icon.</para>
        ///     <para xml:lang="zh-CN">置于计数器图标后方的粒子场景 Godot 资源路径。</para>
        /// </param>
        /// <param name="frontScenePath">
        ///     <para xml:lang="en">
        ///         The Godot resource path to the particle scene placed in front of the icon and behind the amount label.
        ///     </para>
        ///     <para xml:lang="zh-CN">置于计数器图标前方且位于数量标签后方的粒子场景 Godot 资源路径。</para>
        /// </param>
        /// <param name="offset">
        ///     <para xml:lang="en">The position offset relative to the rendered icon center.</para>
        ///     <para xml:lang="zh-CN">相对于图标实际渲染中心的位置偏移。</para>
        /// </param>
        /// <param name="scale">
        ///     <para xml:lang="en">
        ///         The optional explicit particle scale, or <see langword="null" /> to scale automatically from the
        ///         rendered icon size.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的显式粒子缩放比例；为 <see langword="null" /> 时根据图标实际渲染尺寸自动缩放。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="SecondaryResourceCounterEnergyCounterLikeParticlesEffect" />.</para>
        ///     <para xml:lang="zh-CN">新的 <see cref="SecondaryResourceCounterEnergyCounterLikeParticlesEffect" /> 实例。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en"><paramref name="backScenePath" /> or <paramref name="frontScenePath" /> is empty or whitespace.</para>
        ///     <para xml:lang="zh-CN"><paramref name="backScenePath" /> 或 <paramref name="frontScenePath" /> 为空或仅包含空白字符。</para>
        /// </exception>
        public static SecondaryResourceCounterEnergyCounterLikeParticlesEffect EnergyCounterLikeParticles(
            string backScenePath,
            string frontScenePath,
            Vector2 offset = default,
            Vector2? scale = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(backScenePath);
            ArgumentException.ThrowIfNullOrWhiteSpace(frontScenePath);
            return new(backScenePath, frontScenePath, offset,
                scale);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a burst effect from a caller-supplied scene.</para>
        ///     <para xml:lang="zh-CN">使用调用方提供的场景创建爆发效果。</para>
        /// </summary>
        /// <param name="scenePath">
        ///     <para xml:lang="en">The Godot resource path to the <see cref="Node2D" /> scene instantiated on each gain.</para>
        ///     <para xml:lang="zh-CN">每次数量增加时实例化的 <see cref="Node2D" /> 场景 Godot 资源路径。</para>
        /// </param>
        /// <param name="offset">
        ///     <para xml:lang="en">The position offset relative to the rendered icon center.</para>
        ///     <para xml:lang="zh-CN">相对于图标实际渲染中心的位置偏移。</para>
        /// </param>
        /// <param name="scale">
        ///     <para xml:lang="en">
        ///         The optional explicit scale applied to the instantiated node, or <see langword="null" /> to keep the
        ///         scene's authored scale.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         应用于实例化节点的可选显式缩放比例；为 <see langword="null" /> 时保留场景原始缩放。
        ///     </para>
        /// </param>
        /// <param name="behindCounter">
        ///     <para xml:lang="en"><see langword="true" /> to place the burst behind the counter; <see langword="false" /> to place it in front.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时将爆发效果置于计数器后方；为 <see langword="false" /> 时置于前方。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="SecondaryResourceCounterSceneBurstEffect" />.</para>
        ///     <para xml:lang="zh-CN">新的 <see cref="SecondaryResourceCounterSceneBurstEffect" /> 实例。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en"><paramref name="scenePath" /> is empty or whitespace.</para>
        ///     <para xml:lang="zh-CN"><paramref name="scenePath" /> 为空或仅包含空白字符。</para>
        /// </exception>
        public static SecondaryResourceCounterSceneBurstEffect SceneBurst(
            string scenePath,
            Vector2 offset = default,
            Vector2? scale = null,
            bool behindCounter = true)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(scenePath);
            return new(scenePath, offset, scale, behindCounter);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Configures the appearance and gain feedback of built-in resource counters.</para>
    ///     <para xml:lang="zh-CN">配置内置次级资源计数器的外观与增加反馈。</para>
    /// </summary>
    public sealed record SecondaryResourceCounterStyle
    {
        /// <summary>
        ///     <para xml:lang="en">Gets the root control size of one counter.</para>
        ///     <para xml:lang="zh-CN">获取一个计数器根控件的尺寸。</para>
        /// </summary>
        public Vector2 CounterSize { get; init; } = new(48f, 48f);

        /// <summary>
        ///     <para xml:lang="en">Gets the icon rectangle size within one counter.</para>
        ///     <para xml:lang="zh-CN">获取一个计数器内图标矩形的尺寸。</para>
        /// </summary>
        public Vector2 IconSize { get; init; } = new(46f, 46f);

        /// <summary>
        ///     <para xml:lang="en">Gets the amount-label font size.</para>
        ///     <para xml:lang="zh-CN">获取数量标签的字号。</para>
        /// </summary>
        public int FontSize { get; init; } = 28;

        /// <summary>
        ///     <para xml:lang="en">Gets the amount-label outline size.</para>
        ///     <para xml:lang="zh-CN">获取数量标签的描边尺寸。</para>
        /// </summary>
        public int OutlineSize { get; init; } = 7;

        /// <summary>
        ///     <para xml:lang="en">Gets the amount-label color for a positive resource amount.</para>
        ///     <para xml:lang="zh-CN">获取资源数量为正数时的数量标签颜色。</para>
        /// </summary>
        public Color PositiveColor { get; init; } = StsColors.cream;

        /// <summary>
        ///     <para xml:lang="en">Gets the amount-label color for a non-positive resource amount.</para>
        ///     <para xml:lang="zh-CN">获取资源数量小于或等于零时的数量标签颜色。</para>
        /// </summary>
        public Color ZeroColor { get; init; } = StsColors.red;

        /// <summary>
        ///     <para xml:lang="en">Gets the amount-label outline color.</para>
        ///     <para xml:lang="zh-CN">获取数量标签的描边颜色。</para>
        /// </summary>
        public Color OutlineColor { get; init; } = new(0.16f, 0.08f, 0.04f);

        /// <summary>
        ///     <para xml:lang="en">Gets the amount-label offset from the centered icon rectangle.</para>
        ///     <para xml:lang="zh-CN">获取数量标签相对于居中图标矩形的偏移。</para>
        /// </summary>
        public Vector2 AmountLabelOffset { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Gets whether increases use the game's Stars-counter-style smoothing.</para>
        ///     <para xml:lang="zh-CN">获取数量增加时是否使用游戏的辉星计数器式平滑动画。</para>
        /// </summary>
        public bool AnimateAmountGain { get; init; } = true;

        /// <summary>
        ///     <para xml:lang="en">Gets the smoothing time in seconds for an animated amount increase.</para>
        ///     <para xml:lang="zh-CN">获取数量增加动画的平滑时间（秒）。</para>
        /// </summary>
        public float AmountGainSmoothTime { get; init; } = 0.1f;

        /// <summary>
        ///     <para xml:lang="en">Gets the horizontal separation used by <see cref="NSecondaryResourceCounterRow" />.</para>
        ///     <para xml:lang="zh-CN">获取 <see cref="NSecondaryResourceCounterRow" /> 使用的水平间距。</para>
        /// </summary>
        public int RowSeparation { get; init; } = 8;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the optional icon style. When <see langword="null" />, the default icon style is used with
        ///         <see cref="IconSize" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取可选的图标样式；为 <see langword="null" /> 时，将默认图标样式与
        ///         <see cref="IconSize" /> 配合使用。
        ///     </para>
        /// </summary>
        public SecondaryResourceIconStyle? IconStyle { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the optional gain feedback; <see langword="null" /> disables gain effects.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取可选的增加反馈；为 <see langword="null" /> 时禁用增加效果。</para>
        /// </summary>
        public SecondaryResourceCounterGainFeedback? GainFeedback { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets an optional formatter that converts the current and maximum amounts to display text. When
        ///         <see langword="null" />, displays <c>amount/maxAmount</c> if capped or <c>amount</c> otherwise.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取将当前数量和最大数量转换为显示文本的可选格式化函数；为 <see langword="null" /> 时，有上限则显示
        ///         <c>amount/maxAmount</c>，无上限则仅显示 <c>amount</c>。
        ///     </para>
        /// </summary>
        public Func<int, int?, string>? FormatAmount { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Gets the shared default counter style.</para>
        ///     <para xml:lang="zh-CN">获取共享的默认计数器样式。</para>
        /// </summary>
        public static SecondaryResourceCounterStyle Default { get; } = new();

        internal string Format(int amount, int? maxAmount)
        {
            return FormatAmount?.Invoke(amount, maxAmount) ??
                   (maxAmount.HasValue ? $"{amount}/{maxAmount.Value}" : amount.ToString());
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Displays one secondary resource with an icon, amount label, and hover tip.</para>
    ///     <para xml:lang="zh-CN">使用图标、数量标签与悬停提示显示一种次级资源。</para>
    /// </summary>
    public partial class NSecondaryResourceCounter : Control
    {
        private const string DefaultLabelFontPath = "res://themes/kreon_bold_shared.tres";

        private readonly Dictionary<SecondaryResourceCounterEnergyCounterLikeParticlesEffect, EnergyCounterLikeVfxNodes>
            _energyCounterLikeVfxNodes = [];

        private int _amount;
        private float _amountDisplayVelocity;
        private MegaLabel _amountLabel = null!;
        private bool _autoRefresh;

        private Player? _boundPlayer;
        private SecondaryResourceState? _boundState;
        private SecondaryResourceDefinition? _definition;
        private int _displayedAmount;
        private bool _hasBeenMaterial;
        private bool _hasDisplayedAmount;
        private bool _hasLastAmountColor;
        private NSecondaryResourceIcon _icon = null!;
        private Tween? _iconBrightnessTween;
        private Color _lastAmountColor;
        private string? _lastAmountText;
        private int? _maxAmount;
        private float _smoothDisplayedAmount;
        private SecondaryResourceCounterStyle _style = SecondaryResourceCounterStyle.Default;
        private bool _suppressNextGainFeedback = true;

        internal SecondaryResourceDefinition Definition =>
            _definition ?? throw new InvalidOperationException("The secondary-resource counter is not configured.");

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets or sets whether the counter refreshes when the bound player's secondary-resource state changes.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取或设置已绑定玩家的次级资源状态变化时是否自动刷新计数器。</para>
        /// </summary>
        public bool AutoRefresh
        {
            get => _autoRefresh;
            set
            {
                if (_autoRefresh == value)
                    return;
                _autoRefresh = value;
                UpdateStateSubscription();
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Creates and configures a counter for <paramref name="definition" />.</para>
        ///     <para xml:lang="zh-CN">为 <paramref name="definition" /> 创建并配置计数器。</para>
        /// </summary>
        /// <param name="definition">
        ///     <para xml:lang="en">The secondary-resource definition displayed by the counter.</para>
        ///     <para xml:lang="zh-CN">计数器显示的次级资源定义。</para>
        /// </param>
        /// <param name="style">
        ///     <para xml:lang="en">The optional visual style, or <see langword="null" /> to use <see cref="SecondaryResourceCounterStyle.Default" />.</para>
        ///     <para xml:lang="zh-CN">可选的视觉样式；为 <see langword="null" /> 时使用 <see cref="SecondaryResourceCounterStyle.Default" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A newly configured <see cref="NSecondaryResourceCounter" /> instance.</para>
        ///     <para xml:lang="zh-CN">新配置好的 <see cref="NSecondaryResourceCounter" /> 实例。</para>
        /// </returns>
        public static NSecondaryResourceCounter Create(
            SecondaryResourceDefinition definition,
            SecondaryResourceCounterStyle? style = null)
        {
            var counter = new NSecondaryResourceCounter();
            counter.Configure(definition, style);
            return counter;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Configures the resource definition and style. Reusing the current definition preserves the
        ///         counter's displayed state.
        ///     </para>
        ///     <para xml:lang="zh-CN">配置资源定义及样式；继续使用当前定义时会保留计数器的显示状态。</para>
        /// </summary>
        /// <param name="definition">
        ///     <para xml:lang="en">The secondary-resource definition to display.</para>
        ///     <para xml:lang="zh-CN">要显示的次级资源定义。</para>
        /// </param>
        /// <param name="style">
        ///     <para xml:lang="en">The optional visual style, or <see langword="null" /> to use <see cref="SecondaryResourceCounterStyle.Default" />.</para>
        ///     <para xml:lang="zh-CN">可选的视觉样式；为 <see langword="null" /> 时使用 <see cref="SecondaryResourceCounterStyle.Default" />。</para>
        /// </param>
        public void Configure(SecondaryResourceDefinition definition, SecondaryResourceCounterStyle? style = null)
        {
            ArgumentNullException.ThrowIfNull(definition);
            var definitionChanged = !ReferenceEquals(_definition, definition);
            _definition = definition;
            _style = style ?? SecondaryResourceCounterStyle.Default;
            var resetIconBrightness = _iconBrightnessTween != null;
            _iconBrightnessTween?.Kill();
            _iconBrightnessTween = null;
            ClearEnergyCounterLikeVfxNodes();
            if (definitionChanged)
            {
                _amount = 0;
                _displayedAmount = 0;
                _smoothDisplayedAmount = 0f;
                _amountDisplayVelocity = 0f;
                _hasDisplayedAmount = false;
                _hasBeenMaterial = false;
                _lastAmountText = null;
                _hasLastAmountColor = false;
                _maxAmount = null;
                _suppressNextGainFeedback = true;
            }

            CustomMinimumSize = _style.CounterSize;
            Size = _style.CounterSize;

            if (!IsNodeReady())
                return;

            if (resetIconBrightness)
                _icon.SetShaderBrightness(1f);
            ApplyStyle();
            ApplyDefinition();
            Refresh(_boundPlayer);
        }

        /// <summary>
        ///     <para xml:lang="en">Binds the counter to a player for automatic or manual refresh.</para>
        ///     <para xml:lang="zh-CN">将计数器绑定到一名玩家，以便自动或手动刷新。</para>
        /// </summary>
        /// <param name="player">
        ///     <para xml:lang="en">The player to bind to, or <see langword="null" /> to unbind and hide the counter.</para>
        ///     <para xml:lang="zh-CN">要绑定的玩家；为 <see langword="null" /> 时解除绑定并隐藏计数器。</para>
        /// </param>
        /// <param name="autoRefresh">
        ///     <para xml:lang="en"><see langword="true" /> to refresh automatically when the player's resource state changes; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时在玩家资源状态变化后自动刷新；否则为 <see langword="false" />。</para>
        /// </param>
        public void Bind(Player? player, bool autoRefresh = true)
        {
            if (!ReferenceEquals(_boundPlayer, player))
            {
                _hasBeenMaterial = false;
                _amount = 0;
                _displayedAmount = 0;
                _smoothDisplayedAmount = 0f;
                _amountDisplayVelocity = 0f;
                _hasDisplayedAmount = false;
                _lastAmountText = null;
                _hasLastAmountColor = false;
                _maxAmount = null;
                _suppressNextGainFeedback = true;
                Visible = false;
            }

            _boundPlayer = player;
            AutoRefresh = autoRefresh;
            UpdateStateSubscription();
            Refresh(_boundPlayer);
        }

        /// <summary>
        ///     <para xml:lang="en">Refreshes the displayed amount and visibility from <paramref name="player" />.</para>
        ///     <para xml:lang="zh-CN">根据 <paramref name="player" /> 刷新显示数量及可见性。</para>
        /// </summary>
        /// <param name="player">
        ///     <para xml:lang="en">The player whose resource state is queried, or <see langword="null" /> to hide the counter.</para>
        ///     <para xml:lang="zh-CN">要查询资源状态的玩家；为 <see langword="null" /> 时隐藏计数器。</para>
        /// </param>
        public void Refresh(Player? player)
        {
            if (_definition == null || player == null)
            {
                Visible = false;
                return;
            }

            var amount = SecondaryResourceCmd.Get(player, _definition.Id);
            var maxAmount = SecondaryResourceCmd.GetMax(player, _definition.Id);
            _hasBeenMaterial = _hasBeenMaterial || amount > _definition.DefaultAmount;
            Visible = _hasBeenMaterial || _definition.IsVisibleInCombatUi(player);
            SetAmount(amount, maxAmount);
        }

        /// <summary>
        ///     <para xml:lang="en">Sets the displayed current and maximum amounts directly.</para>
        ///     <para xml:lang="zh-CN">直接设置显示的当前数量及最大数量。</para>
        /// </summary>
        /// <param name="amount">
        ///     <para xml:lang="en">The current resource amount to display.</para>
        ///     <para xml:lang="zh-CN">要显示的当前资源数量。</para>
        /// </param>
        /// <param name="maxAmount">
        ///     <para xml:lang="en">The optional maximum resource amount to display, or <see langword="null" /> when uncapped.</para>
        ///     <para xml:lang="zh-CN">要显示的可选最大资源数量；无上限时为 <see langword="null" />。</para>
        /// </param>
        public void SetAmount(int amount, int? maxAmount = null)
        {
            var oldAmount = _amount;
            _amount = amount;
            _maxAmount = maxAmount;
            if (!IsNodeReady())
                return;

            if (!_hasDisplayedAmount ||
                !_style.AnimateAmountGain ||
                amount <= oldAmount)
            {
                _smoothDisplayedAmount = amount;
                _amountDisplayVelocity = 0f;
                SetDisplayedAmount(amount);
            }
            else
            {
                UpdateAmountLabel(_displayedAmount);
            }

            _icon?.SetAmount(_amount, _maxAmount);

            if (!_suppressNextGainFeedback && amount > oldAmount)
                PlayGainFeedback();

            _suppressNextGainFeedback = false;
        }

        /// <inheritdoc />
        public override void _EnterTree()
        {
            UpdateStateSubscription();
        }

        /// <summary>
        ///     <para xml:lang="en">Initializes the child controls and applies the configured definition.</para>
        ///     <para xml:lang="zh-CN">初始化子控件并应用已配置的资源定义。</para>
        /// </summary>
        public override void _Ready()
        {
            MouseFilter = MouseFilterEnum.Stop;
            CustomMinimumSize = _style.CounterSize;
            Size = _style.CounterSize;

            _icon = new()
            {
                MouseFilter = MouseFilterEnum.Pass,
                Position = GetIconPosition(),
            };
            if (_definition != null)
                _icon.Configure(_definition, ResolveIconStyle());
            AddChild(_icon);

            _amountLabel = new()
            {
                MouseFilter = MouseFilterEnum.Ignore,
                CustomMinimumSize = _style.IconSize,
                Size = _style.IconSize,
                Position = GetIconPosition() + _style.AmountLabelOffset,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                AutoSizeEnabled = true,
                MinFontSize = Math.Max(8, _style.FontSize - 10),
                MaxFontSize = _style.FontSize,
            };
            ApplyAmountLabelTheme();
            AddChild(_amountLabel);

            ApplyDefinition();
            SetAmount(_amount, _maxAmount);
        }

        /// <inheritdoc />
        public override void _Process(double delta)
        {
            if (!_style.AnimateAmountGain ||
                !_hasDisplayedAmount ||
                _displayedAmount == _amount)
                return;

            _smoothDisplayedAmount = MathHelper.SmoothDamp(
                _smoothDisplayedAmount,
                _amount,
                ref _amountDisplayVelocity,
                Math.Max(0.001f, _style.AmountGainSmoothTime),
                (float)delta);

            if (Math.Abs(_smoothDisplayedAmount - _amount) < 0.01f)
            {
                _smoothDisplayedAmount = _amount;
                _amountDisplayVelocity = 0f;
            }

            SetDisplayedAmount(Mathf.RoundToInt(_smoothDisplayedAmount));
        }

        private void UpdateStateSubscription()
        {
            var state = _autoRefresh && ModSecondaryResourceRegistry.HasAny &&
                        _boundPlayer is { PlayerCombatState: not null } player
                ? SecondaryResourceStateStore.Get(player)
                : null;
            SetBoundState(state);
        }

        private void SetBoundState(SecondaryResourceState? state)
        {
            if (ReferenceEquals(_boundState, state))
                return;
            if (_boundState != null)
                _boundState.Changed -= OnSecondaryResourceChanged;
            _boundState = state;
            if (_boundState != null)
                _boundState.Changed += OnSecondaryResourceChanged;
        }

        private void OnSecondaryResourceChanged(SecondaryResourceChangedEvent change)
        {
            if (_boundPlayer == null || _definition == null ||
                !ReferenceEquals(change.Player, _boundPlayer) ||
                !string.Equals(change.Definition.Id, _definition.Id, StringComparison.OrdinalIgnoreCase))
                return;
            Refresh(_boundPlayer);
        }

        private Vector2 GetIconPosition()
        {
            return (_style.CounterSize - _style.IconSize) * 0.5f;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Releases state subscriptions, gain effects, and the active hover tip when leaving the scene tree.
        ///     </para>
        ///     <para xml:lang="zh-CN">离开场景树时释放状态订阅、增加效果及当前悬停提示。</para>
        /// </summary>
        public override void _ExitTree()
        {
            SetBoundState(null);
            if (_iconBrightnessTween != null && _icon != null)
                _icon.SetShaderBrightness(1f);
            _iconBrightnessTween?.Kill();
            _iconBrightnessTween = null;
            ClearEnergyCounterLikeVfxNodes();
            if (_icon != null)
                NHoverTipSet.Remove(_icon);
        }

        private void SetDisplayedAmount(int amount)
        {
            _displayedAmount = amount;
            _hasDisplayedAmount = true;
            UpdateAmountLabel(amount);
        }

        private void UpdateAmountLabel(int amount)
        {
            var text = _style.Format(amount, _maxAmount);
            if (!string.Equals(_lastAmountText, text, StringComparison.Ordinal))
            {
                _amountLabel.SetTextAutoSize(text);
                _lastAmountText = text;
            }

            var color = amount <= 0 ? _style.ZeroColor : _style.PositiveColor;
            if (_hasLastAmountColor && _lastAmountColor == color)
                return;
            _amountLabel.AddThemeColorOverride(ThemeConstants.Label.FontColor, color);
            _lastAmountColor = color;
            _hasLastAmountColor = true;
        }

        private void PlayGainFeedback()
        {
            if (_style.GainFeedback is not { Effects.Count: > 0 } feedback || _icon == null)
                return;

            foreach (var effect in feedback.Effects)
                switch (effect)
                {
                    case SecondaryResourceCounterIconBrightnessFlashEffect flash:
                        PlayIconBrightnessFlash(flash);
                        break;
                    case SecondaryResourceCounterStarCounterLikeBurstEffect burst:
                        PlayStarCounterLikeBurst(burst);
                        break;
                    case SecondaryResourceCounterEnergyCounterLikeParticlesEffect particles:
                        RestartEnergyCounterLikeParticles(particles);
                        break;
                    case SecondaryResourceCounterSceneBurstEffect scene:
                        PlaySceneBurst(scene);
                        break;
                }
        }

        private void PlayIconBrightnessFlash(SecondaryResourceCounterIconBrightnessFlashEffect effect)
        {
            _icon.EnsureHsvMaterial();
            _iconBrightnessTween?.Kill();
            _iconBrightnessTween = CreateTween();
            _iconBrightnessTween.TweenMethod(
                Callable.From<float>(_icon.SetShaderBrightness),
                effect.BrightnessFrom,
                effect.BrightnessTo,
                Math.Max(0.0, effect.DurationSeconds));
        }

        private void PlayStarCounterLikeBurst(SecondaryResourceCounterStarCounterLikeBurstEffect effect)
        {
            if (_icon.Texture == null)
                return;

            var rect = _icon.GetRenderedTextureRect();
            var vfx = new NSecondaryResourceStarCounterLikeBurstVfx(
                _icon.Texture,
                rect.Size,
                effect.Color,
                effect.DurationSeconds)
            {
                Position = _icon.Position + rect.Position + rect.Size * 0.5f,
            };
            RitsuGodotTreeCompat.AddChildSafely(this, vfx);
            RitsuGodotTreeCompat.MoveChildSafely(this, vfx, 0);
        }

        private void PlaySceneBurst(SecondaryResourceCounterSceneBurstEffect effect)
        {
            var rect = _icon.GetRenderedTextureRect();
            var scene = PreloadManager.Cache.GetAsset<PackedScene>(effect.ScenePath);
            var node = scene.Instantiate<Node2D>();
            node.Position = _icon.Position + rect.Position + rect.Size * 0.5f + effect.Offset;
            if (effect.Scale is { } scale)
                node.Scale = scale;

            RitsuGodotTreeCompat.AddChildSafely(this, node);
            if (effect.BehindCounter)
                RitsuGodotTreeCompat.MoveChildSafely(this, node, 0);
        }

        private void RestartEnergyCounterLikeParticles(SecondaryResourceCounterEnergyCounterLikeParticlesEffect effect)
        {
            var nodes = GetOrCreateEnergyCounterLikeVfxNodes(effect);
            nodes.Back.Restart();
            nodes.Front.Restart();
        }

        private EnergyCounterLikeVfxNodes GetOrCreateEnergyCounterLikeVfxNodes(
            SecondaryResourceCounterEnergyCounterLikeParticlesEffect effect)
        {
            if (_energyCounterLikeVfxNodes.TryGetValue(effect, out var existing) &&
                IsInstanceValid(existing.Back) &&
                IsInstanceValid(existing.Front))
                return existing;

            var rect = _icon.GetRenderedTextureRect();
            var center = _icon.Position + rect.Position + rect.Size * 0.5f + effect.Offset;
            var scale = effect.Scale ?? Vector2.One * (Math.Min(rect.Size.X, rect.Size.Y) / 128f);

            var back = PreloadManager.Cache.GetAsset<PackedScene>(effect.BackScenePath)
                .Instantiate<NParticlesContainer>();
            back.Position = center;
            back.Scale = scale;
            RitsuGodotTreeCompat.AddChildSafely(this, back);
            RitsuGodotTreeCompat.MoveChildSafely(this, back, 0);

            var front = PreloadManager.Cache.GetAsset<PackedScene>(effect.FrontScenePath)
                .Instantiate<NParticlesContainer>();
            front.Position = center;
            front.Scale = scale;
            RitsuGodotTreeCompat.AddChildSafely(this, front);
            RitsuGodotTreeCompat.MoveChildSafely(this, front, _amountLabel.GetIndex());

            var created = new EnergyCounterLikeVfxNodes(back, front);
            _energyCounterLikeVfxNodes[effect] = created;
            return created;
        }

        private void ClearEnergyCounterLikeVfxNodes()
        {
            foreach (var nodes in _energyCounterLikeVfxNodes.Values)
            {
                if (IsInstanceValid(nodes.Back))
                    nodes.Back.QueueFree();
                if (IsInstanceValid(nodes.Front))
                    nodes.Front.QueueFree();
            }

            _energyCounterLikeVfxNodes.Clear();
        }

        private void ApplyDefinition()
        {
            if (_definition == null || _icon == null)
                return;

            _icon.Configure(_definition, ResolveIconStyle());
            _icon.SetAmount(_amount, _maxAmount);
        }

        private void ApplyStyle()
        {
            CustomMinimumSize = _style.CounterSize;
            Size = _style.CounterSize;
            if (_icon != null)
            {
                _icon.Position = GetIconPosition();
                if (_definition != null)
                    _icon.Configure(_definition, ResolveIconStyle());
            }

            if (_amountLabel == null)
                return;

            _amountLabel.Position = GetIconPosition() + _style.AmountLabelOffset;
            _amountLabel.CustomMinimumSize = _style.IconSize;
            _amountLabel.Size = _style.IconSize;
            _amountLabel.MinFontSize = Math.Max(8, _style.FontSize - 10);
            _amountLabel.MaxFontSize = _style.FontSize;
            ApplyAmountLabelTheme();
            UpdateAmountLabel(_displayedAmount);
        }

        private void ApplyAmountLabelTheme()
        {
            var font = PreloadManager.Cache.GetAsset<Font>(DefaultLabelFontPath);
            _amountLabel.AddThemeFontOverride(ThemeConstants.Label.Font, font);
            _amountLabel.AddThemeFontSizeOverride(ThemeConstants.Label.FontSize, _style.FontSize);
            _amountLabel.AddThemeColorOverride(ThemeConstants.Label.FontColor, _style.PositiveColor);
            _amountLabel.AddThemeColorOverride(ThemeConstants.Label.FontOutlineColor, _style.OutlineColor);
            _amountLabel.AddThemeConstantOverride(ThemeConstants.Label.OutlineSize, _style.OutlineSize);
            _lastAmountColor = _style.PositiveColor;
            _hasLastAmountColor = true;
        }

        private SecondaryResourceIconStyle ResolveIconStyle()
        {
            return _style.IconStyle ?? SecondaryResourceIconStyle.Default with
            {
                Size = _style.IconSize,
            };
        }

        private readonly record struct EnergyCounterLikeVfxNodes(
            NParticlesContainer Back,
            NParticlesContainer Front);
    }

    /// <summary>
    ///     <para xml:lang="en">Displays a secondary-resource icon with optional built-in hover-tip behavior.</para>
    ///     <para xml:lang="zh-CN">显示次级资源图标，并可选启用内置悬停提示行为。</para>
    /// </summary>
    public partial class NSecondaryResourceIcon : Control
    {
        private int _amount = 1;
        private SecondaryResourceDefinition? _definition;
        private SecondaryResourceHoverTipBinder? _hoverTipBinder;
        private ShaderMaterial? _hsvMaterial;
        private int? _maxAmount;
        private SecondaryResourceIconStyle _style = SecondaryResourceIconStyle.Default;
        private TextureRect _texture = null!;

        /// <summary>
        ///     <para xml:lang="en">Gets the texture currently loaded for the icon, or <see langword="null" /> if none is loaded.</para>
        ///     <para xml:lang="zh-CN">获取图标当前加载的贴图；未加载贴图时为 <see langword="null" />。</para>
        /// </summary>
        public Texture2D? Texture => _texture?.Texture;

        /// <summary>
        ///     <para xml:lang="en">Creates and configures a secondary-resource icon.</para>
        ///     <para xml:lang="zh-CN">创建并配置次级资源图标。</para>
        /// </summary>
        /// <param name="definition">
        ///     <para xml:lang="en">The secondary-resource definition to display.</para>
        ///     <para xml:lang="zh-CN">要显示的次级资源定义。</para>
        /// </param>
        /// <param name="style">
        ///     <para xml:lang="en">The optional icon style, or <see langword="null" /> to use <see cref="SecondaryResourceIconStyle.Default" />.</para>
        ///     <para xml:lang="zh-CN">可选的图标样式；为 <see langword="null" /> 时使用 <see cref="SecondaryResourceIconStyle.Default" />。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">The initial current amount passed to the hover tip.</para>
        ///     <para xml:lang="zh-CN">传递给悬停提示的初始当前数量。</para>
        /// </param>
        /// <param name="maxAmount">
        ///     <para xml:lang="en">The optional initial maximum amount passed to the hover tip.</para>
        ///     <para xml:lang="zh-CN">传递给悬停提示的可选初始最大数量。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A newly configured <see cref="NSecondaryResourceIcon" /> instance.</para>
        ///     <para xml:lang="zh-CN">新配置好的 <see cref="NSecondaryResourceIcon" /> 实例。</para>
        /// </returns>
        public static NSecondaryResourceIcon Create(
            SecondaryResourceDefinition definition,
            SecondaryResourceIconStyle? style = null,
            int amount = 1,
            int? maxAmount = null)
        {
            var icon = new NSecondaryResourceIcon();
            icon.Configure(definition, style);
            icon.SetAmount(amount, maxAmount);
            return icon;
        }

        /// <summary>
        ///     <para xml:lang="en">Configures the resource definition, visual style, and hover-tip binding.</para>
        ///     <para xml:lang="zh-CN">配置资源定义、视觉样式及悬停提示绑定。</para>
        /// </summary>
        /// <param name="definition">
        ///     <para xml:lang="en">The secondary-resource definition to display.</para>
        ///     <para xml:lang="zh-CN">要显示的次级资源定义。</para>
        /// </param>
        /// <param name="style">
        ///     <para xml:lang="en">The optional icon style, or <see langword="null" /> to use <see cref="SecondaryResourceIconStyle.Default" />.</para>
        ///     <para xml:lang="zh-CN">可选的图标样式；为 <see langword="null" /> 时使用 <see cref="SecondaryResourceIconStyle.Default" />。</para>
        /// </param>
        public void Configure(SecondaryResourceDefinition definition, SecondaryResourceIconStyle? style = null)
        {
            ArgumentNullException.ThrowIfNull(definition);
            _definition = definition;
            _style = style ?? SecondaryResourceIconStyle.Default;
            CustomMinimumSize = _style.Size;
            Size = _style.Size;

            if (!IsNodeReady())
                return;

            ApplyStyleAndDefinition();
            RefreshHoverTipBinding();
        }

        /// <summary>
        ///     <para xml:lang="en">Updates the current and maximum amounts shown by this icon's hover tip.</para>
        ///     <para xml:lang="zh-CN">更新该图标悬停提示显示的当前数量及最大数量。</para>
        /// </summary>
        /// <param name="amount">
        ///     <para xml:lang="en">The current resource amount for the hover tip.</para>
        ///     <para xml:lang="zh-CN">供悬停提示使用的当前资源数量。</para>
        /// </param>
        /// <param name="maxAmount">
        ///     <para xml:lang="en">The optional maximum resource amount for the hover tip, or <see langword="null" /> when uncapped.</para>
        ///     <para xml:lang="zh-CN">供悬停提示使用的可选最大资源数量；无上限时为 <see langword="null" />。</para>
        /// </param>
        public void SetAmount(int amount, int? maxAmount = null)
        {
            _amount = amount;
            _maxAmount = maxAmount;
            _hoverTipBinder?.Refresh();
        }

        /// <summary>
        ///     <para xml:lang="en">Returns the texture's rendered rectangle relative to this icon node.</para>
        ///     <para xml:lang="zh-CN">返回贴图相对于该图标节点的实际渲染矩形。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A <see cref="Rect2" /> describing the icon texture's rendered position and size in local coordinates.</para>
        ///     <para xml:lang="zh-CN">描述图标贴图在本地坐标系中实际渲染位置和尺寸的 <see cref="Rect2" />。</para>
        /// </returns>
        public Rect2 GetRenderedTextureRect()
        {
            if (_texture?.Texture == null)
                return new(_style.IconOffset, _style.Size);

            var textureSize = _texture.Texture.GetSize();
            var boxSize = _style.Size;
            if (textureSize.X <= 0f || textureSize.Y <= 0f || boxSize.X <= 0f || boxSize.Y <= 0f)
                return new(_style.IconOffset, boxSize);

            var renderedSize = _style.StretchMode switch
            {
                TextureRect.StretchModeEnum.Keep => textureSize,
                TextureRect.StretchModeEnum.KeepCentered => textureSize,
                TextureRect.StretchModeEnum.KeepAspect => FitSize(textureSize, boxSize),
                TextureRect.StretchModeEnum.KeepAspectCentered => FitSize(textureSize, boxSize),
                TextureRect.StretchModeEnum.KeepAspectCovered => CoverSize(textureSize, boxSize),
                _ => boxSize,
            };

            var offset = _style.StretchMode switch
            {
                TextureRect.StretchModeEnum.KeepCentered => (boxSize - renderedSize) * 0.5f,
                TextureRect.StretchModeEnum.KeepAspectCentered => (boxSize - renderedSize) * 0.5f,
                TextureRect.StretchModeEnum.KeepAspectCovered => (boxSize - renderedSize) * 0.5f,
                _ => Vector2.Zero,
            };

            return new(_style.IconOffset + offset, renderedSize);
        }

        /// <summary>
        ///     <para xml:lang="en">Ensures that the icon texture uses the game's unmodulated HSV material.</para>
        ///     <para xml:lang="zh-CN">确保图标贴图使用游戏的未调制 HSV 材质。</para>
        /// </summary>
        public void EnsureHsvMaterial()
        {
            if (!IsNodeReady() || _texture == null)
                return;

            _hsvMaterial ??= MaterialUtils.CreateUnmodulatedHsvShaderMaterial();
            _texture.Material = _hsvMaterial;
        }

        /// <summary>
        ///     <para xml:lang="en">Sets the HSV brightness parameter used by gain feedback.</para>
        ///     <para xml:lang="zh-CN">设置增加反馈使用的 HSV 亮度参数。</para>
        /// </summary>
        /// <param name="value">
        ///     <para xml:lang="en">The shader brightness value (<c>v</c> parameter).</para>
        ///     <para xml:lang="zh-CN">着色器亮度值（<c>v</c> 参数）。</para>
        /// </param>
        public void SetShaderBrightness(float value)
        {
            if (!IsNodeReady())
                return;

            EnsureHsvMaterial();
            _hsvMaterial?.SetShaderParameter("v", value);
        }

        /// <inheritdoc />
        public override void _Ready()
        {
            MouseFilter = MouseFilterEnum.Stop;
            _texture = new()
            {
                MouseFilter = MouseFilterEnum.Ignore,
            };
            AddChild(_texture);

            ApplyStyleAndDefinition();
            RefreshHoverTipBinding();
        }

        /// <inheritdoc />
        public override void _ExitTree()
        {
            _hoverTipBinder?.Hide();
        }

        private void ApplyStyleAndDefinition()
        {
            if (_texture == null)
                return;

            CustomMinimumSize = _style.Size;
            Size = _style.Size;
            _texture.Position = _style.IconOffset;
            _texture.CustomMinimumSize = _style.Size;
            _texture.Size = _style.Size;
            _texture.ExpandMode = _style.ExpandMode;
            _texture.StretchMode = _style.StretchMode;
            if (_hsvMaterial != null)
                _texture.Material = _hsvMaterial;

            if (_definition == null)
            {
                _texture.Texture = null;
                return;
            }

            var path = _definition.LargeIconPath ?? _definition.SmallIconPath;
            _texture.Texture = string.IsNullOrWhiteSpace(path) ? null : ResourceLoader.Load<Texture2D>(path.Trim());
        }

        private void RefreshHoverTipBinding()
        {
            if (!IsNodeReady())
                return;

            if (_definition == null || _style.HoverTip is not { Enabled: true } hoverTipStyle)
            {
                _hoverTipBinder?.QueueFree();
                _hoverTipBinder = null;
                return;
            }

            if (_hoverTipBinder == null || !IsInstanceValid(_hoverTipBinder))
            {
                _hoverTipBinder = SecondaryResourceHoverTipBinder.Bind(
                    this,
                    CreateHoverTipRequest,
                    hoverTipStyle);
                return;
            }

            _hoverTipBinder.Configure(CreateHoverTipRequest, hoverTipStyle);
        }

        private SecondaryResourceHoverTipRequest? CreateHoverTipRequest()
        {
            return _definition == null ? null : new SecondaryResourceHoverTipRequest(_definition, _amount, _maxAmount);
        }

        private static Vector2 FitSize(Vector2 textureSize, Vector2 boxSize)
        {
            var scale = Math.Min(boxSize.X / textureSize.X, boxSize.Y / textureSize.Y);
            return textureSize * scale;
        }

        private static Vector2 CoverSize(Vector2 textureSize, Vector2 boxSize)
        {
            var scale = Math.Max(boxSize.X / textureSize.X, boxSize.Y / textureSize.Y);
            return textureSize * scale;
        }
    }

    internal sealed partial class NSecondaryResourceStarCounterLikeBurstVfx : Node2D
    {
        private const float IconStartSizeFactor = 0.7662625f;
        private const float IconEndSizeFactor = 1.25f;
        private const float GlowStartSizeFactor = 1.735392f;
        private const float GlowEndSizeFactor = 2.595368f;

        private readonly Color _color;
        private readonly double _durationSeconds;
        private readonly Vector2 _renderedIconSize;
        private readonly Texture2D? _texture;

        public NSecondaryResourceStarCounterLikeBurstVfx(
            Texture2D texture,
            Vector2 renderedIconSize,
            Color color,
            double durationSeconds)
        {
            _texture = texture;
            _renderedIconSize = renderedIconSize;
            _color = color;
            _durationSeconds = Math.Max(0.0, durationSeconds);
        }

        public NSecondaryResourceStarCounterLikeBurstVfx()
        {
        }

        public override void _Ready()
        {
            var glow = CreateParticle(CreateGlowMaterial());
            var icon = CreateParticle(CreateIconMaterial());
            AddChild(glow);
            AddChild(icon);
            glow.Emitting = true;
            icon.Emitting = true;

            var timer = GetTree().CreateTimer(_durationSeconds + 0.05);
            timer.Timeout += QueueFree;
        }

        private GpuParticles2D CreateParticle(ParticleProcessMaterial material)
        {
            return new()
            {
                Emitting = false,
                Amount = 1,
                Texture = _texture,
                OneShot = true,
                ProcessMaterial = material,
            };
        }

        private ParticleProcessMaterial CreateIconMaterial()
        {
            return new()
            {
                ParticleFlagDisableZ = true,
                AngularVelocityMin = 0.999984f,
                AngularVelocityMax = 0.999984f,
                AngularVelocityCurve = CreateCurveTexture(
                    new(0f, 326.461f),
                    new(1f, 303.241f),
                    minValue: 0f,
                    maxValue: 360f),
                Gravity = Vector3.Zero,
                ScaleCurve = CreateCurveTexture(
                    new(0f, ResolveParticleScale(IconStartSizeFactor)),
                    new(0.75f, ResolveParticleScale(IconEndSizeFactor)),
                    width: 128,
                    minValue: 0f,
                    maxValue: 4f),
                Color = _color,
                AlphaCurve = CreateCurveTexture(
                    new(0.151685f, 1f),
                    new(0.99999f, 0f),
                    new Vector2(1f, 0f)),
            };
        }

        private ParticleProcessMaterial CreateGlowMaterial()
        {
            return new()
            {
                ParticleFlagDisableZ = true,
                AngularVelocityMin = -1.60933e-05f,
                AngularVelocityMax = -1.60933e-05f,
                Gravity = Vector3.Zero,
                ScaleCurve = CreateCurveTexture(
                    new(0f, ResolveParticleScale(GlowStartSizeFactor)),
                    new(1f, ResolveParticleScale(GlowEndSizeFactor)),
                    width: 128),
                Color = _color with { A = 0.592157f },
                AlphaCurve = CreateCurveTexture(
                    new(0.202247f, 1f),
                    new(0.99999f, 0f),
                    new Vector2(1f, 0f)),
            };
        }

        private CurveTexture CreateCurveTexture(
            Vector2 firstPoint,
            Vector2 secondPoint,
            Vector2? thirdPoint = null,
            int width = 64,
            float minValue = 0f,
            float maxValue = 1f)
        {
            var curve = new Curve
            {
                MinValue = minValue,
                MaxValue = maxValue,
            };
            curve.AddPoint(firstPoint);
            curve.AddPoint(secondPoint);
            if (thirdPoint is { } point)
                curve.AddPoint(point);

            return new()
            {
                Width = width,
                Curve = curve,
            };
        }

        private float ResolveParticleScale(float displaySizeFactor)
        {
            if (_texture == null) return displaySizeFactor;
            var textureSize = _texture.GetSize();
            if (textureSize.X <= 0f || textureSize.Y <= 0f ||
                _renderedIconSize.X <= 0f || _renderedIconSize.Y <= 0f)
                return displaySizeFactor;

            var renderedScale = Math.Min(
                _renderedIconSize.X / textureSize.X,
                _renderedIconSize.Y / textureSize.Y);
            return renderedScale * displaySizeFactor;
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Gives a secondary-resource <see cref="Control" /> the same pointer hover behavior as the game's
    ///         resource counters.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         使次级资源 <see cref="Control" /> 具备与游戏资源计数器一致的指针悬停行为。
    ///     </para>
    /// </summary>
    public partial class SecondaryResourceHoverTipBinder : Node
    {
        private readonly Callable _hideCallable;
        private readonly Callable _showCallable;
        private Control _owner = null!;
        private Func<SecondaryResourceHoverTipRequest?> _requestFactory = null!;
        private bool _shown;
        private SecondaryResourceHoverTipStyle _style = SecondaryResourceHoverTipStyle.Default;

        /// <summary>
        ///     <para xml:lang="en">Creates a hover-tip binder.</para>
        ///     <para xml:lang="zh-CN">创建悬停提示绑定器。</para>
        /// </summary>
        public SecondaryResourceHoverTipBinder()
        {
            _showCallable = Callable.From(Show);
            _hideCallable = Callable.From(Hide);
        }

        /// <summary>
        ///     <para xml:lang="en">Binds a request-driven secondary-resource hover tip to a display control.</para>
        ///     <para xml:lang="zh-CN">将由请求驱动的次级资源悬停提示绑定到显示控件。</para>
        /// </summary>
        /// <param name="owner">
        ///     <para xml:lang="en">The control that receives pointer hover signals and owns the binder as a child node.</para>
        ///     <para xml:lang="zh-CN">接收指针悬停信号并将绑定器作为子节点持有的控件。</para>
        /// </param>
        /// <param name="requestFactory">
        ///     <para xml:lang="en">A delegate returning the hover-tip request to display, or <see langword="null" /> to suppress display.</para>
        ///     <para xml:lang="zh-CN">返回待显示悬停提示请求的委托；返回 <see langword="null" /> 时隐藏或跳过显示。</para>
        /// </param>
        /// <param name="style">
        ///     <para xml:lang="en">The optional hover-tip style, or <see langword="null" /> to use <see cref="SecondaryResourceHoverTipStyle.Default" />.</para>
        ///     <para xml:lang="zh-CN">可选的悬停提示样式；为 <see langword="null" /> 时使用 <see cref="SecondaryResourceHoverTipStyle.Default" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The newly attached <see cref="SecondaryResourceHoverTipBinder" /> node.</para>
        ///     <para xml:lang="zh-CN">新附加的 <see cref="SecondaryResourceHoverTipBinder" /> 节点。</para>
        /// </returns>
        public static SecondaryResourceHoverTipBinder Bind(
            Control owner,
            Func<SecondaryResourceHoverTipRequest?> requestFactory,
            SecondaryResourceHoverTipStyle? style = null)
        {
            ArgumentNullException.ThrowIfNull(owner);
            ArgumentNullException.ThrowIfNull(requestFactory);

            var binder = new SecondaryResourceHoverTipBinder
            {
                Name = "RitsuLibSecondaryResourceHoverTipBinder",
                _owner = owner,
            };
            binder.Configure(requestFactory, style);
            owner.AddChild(binder);
            return binder;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Binds a fixed resource definition with providers for its current and maximum amounts.
        ///     </para>
        ///     <para xml:lang="zh-CN">使用固定资源定义以及当前数量和最大数量提供函数绑定悬停提示。</para>
        /// </summary>
        /// <param name="owner">
        ///     <para xml:lang="en">The control that receives pointer hover signals and owns the binder as a child node.</para>
        ///     <para xml:lang="zh-CN">接收指针悬停信号并将绑定器作为子节点持有的控件。</para>
        /// </param>
        /// <param name="definition">
        ///     <para xml:lang="en">The secondary-resource definition to display.</para>
        ///     <para xml:lang="zh-CN">要显示的次级资源定义。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">A delegate providing the current resource amount.</para>
        ///     <para xml:lang="zh-CN">提供当前资源数量的委托。</para>
        /// </param>
        /// <param name="maxAmount">
        ///     <para xml:lang="en">An optional delegate providing the maximum resource amount.</para>
        ///     <para xml:lang="zh-CN">提供最大资源数量的可选委托。</para>
        /// </param>
        /// <param name="style">
        ///     <para xml:lang="en">The optional hover-tip style, or <see langword="null" /> to use <see cref="SecondaryResourceHoverTipStyle.Default" />.</para>
        ///     <para xml:lang="zh-CN">可选的悬停提示样式；为 <see langword="null" /> 时使用 <see cref="SecondaryResourceHoverTipStyle.Default" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The newly attached <see cref="SecondaryResourceHoverTipBinder" /> node.</para>
        ///     <para xml:lang="zh-CN">新附加的 <see cref="SecondaryResourceHoverTipBinder" /> 节点。</para>
        /// </returns>
        public static SecondaryResourceHoverTipBinder Bind(
            Control owner,
            SecondaryResourceDefinition definition,
            Func<int> amount,
            Func<int?>? maxAmount = null,
            SecondaryResourceHoverTipStyle? style = null)
        {
            ArgumentNullException.ThrowIfNull(definition);
            ArgumentNullException.ThrowIfNull(amount);

            return Bind(
                owner,
                () => new SecondaryResourceHoverTipRequest(definition, amount(), maxAmount?.Invoke()),
                style);
        }

        /// <summary>
        ///     <para xml:lang="en">Updates the request factory and style, refreshing a tip already shown.</para>
        ///     <para xml:lang="zh-CN">更新请求工厂及样式，并在悬停提示已显示时刷新它。</para>
        /// </summary>
        /// <param name="requestFactory">
        ///     <para xml:lang="en">A delegate returning the hover-tip request to display, or <see langword="null" /> to hide it.</para>
        ///     <para xml:lang="zh-CN">返回待显示悬停提示请求的委托；返回 <see langword="null" /> 时隐藏提示。</para>
        /// </param>
        /// <param name="style">
        ///     <para xml:lang="en">The optional hover-tip style, or <see langword="null" /> to use <see cref="SecondaryResourceHoverTipStyle.Default" />.</para>
        ///     <para xml:lang="zh-CN">可选的悬停提示样式；为 <see langword="null" /> 时使用 <see cref="SecondaryResourceHoverTipStyle.Default" />。</para>
        /// </param>
        public void Configure(
            Func<SecondaryResourceHoverTipRequest?> requestFactory,
            SecondaryResourceHoverTipStyle? style = null)
        {
            ArgumentNullException.ThrowIfNull(requestFactory);
            var refreshShownTip = _shown;
            _requestFactory = requestFactory;
            _style = style ?? SecondaryResourceHoverTipStyle.Default;
            if (refreshShownTip)
                Show();
        }

        /// <inheritdoc />
        public override void _EnterTree()
        {
            _owner ??= GetParent<Control>();
            ConnectOwnerSignals();
        }

        /// <inheritdoc />
        public override void _ExitTree()
        {
            Hide();
            DisconnectOwnerSignals();
        }

        /// <summary>
        ///     <para xml:lang="en">Shows the current hover tip when the request factory returns a request.</para>
        ///     <para xml:lang="zh-CN">在请求工厂返回有效请求时显示当前悬停提示。</para>
        /// </summary>
        public void Show()
        {
            if (_requestFactory == null || _owner == null || !IsInstanceValid(_owner))
                return;

            var request = _requestFactory();
            if (request == null)
            {
                Hide();
                return;
            }

            _shown = SecondaryResourceHoverTipFactory.Show(
                _owner,
                request.Value.Definition,
                request.Value.Amount,
                request.Value.MaxAmount,
                _style) != null;
        }

        /// <summary>
        ///     <para xml:lang="en">Removes the active hover tip owned by this binder's control.</para>
        ///     <para xml:lang="zh-CN">移除此绑定器所属控件当前拥有的悬停提示。</para>
        /// </summary>
        public void Hide()
        {
            _shown = false;
            if (_owner != null && IsInstanceValid(_owner))
                NHoverTipSet.Remove(_owner);
        }

        /// <summary>
        ///     <para xml:lang="en">Recreates the hover tip from current request data when it is already visible.</para>
        ///     <para xml:lang="zh-CN">悬停提示已显示时，根据当前请求数据重新创建该提示。</para>
        /// </summary>
        public void Refresh()
        {
            if (_shown)
                Show();
        }

        private void ConnectOwnerSignals()
        {
            if (_owner == null || !IsInstanceValid(_owner))
                return;

            if (!_owner.IsConnected(Control.SignalName.MouseEntered, _showCallable))
                _owner.Connect(Control.SignalName.MouseEntered, _showCallable);
            if (!_owner.IsConnected(Control.SignalName.MouseExited, _hideCallable))
                _owner.Connect(Control.SignalName.MouseExited, _hideCallable);
        }

        private void DisconnectOwnerSignals()
        {
            if (_owner == null || !IsInstanceValid(_owner))
                return;

            if (_owner.IsConnected(Control.SignalName.MouseEntered, _showCallable))
                _owner.Disconnect(Control.SignalName.MouseEntered, _showCallable);
            if (_owner.IsConnected(Control.SignalName.MouseExited, _hideCallable))
                _owner.Disconnect(Control.SignalName.MouseExited, _hideCallable);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Displays multiple secondary-resource counters in a built-in horizontal layout.</para>
    ///     <para xml:lang="zh-CN">使用内置横向布局显示多个次级资源计数器。</para>
    /// </summary>
    public partial class NSecondaryResourceCounterRow : Control
    {
        private readonly Dictionary<string, NSecondaryResourceCounter> _counters =
            new(StringComparer.OrdinalIgnoreCase);

        private bool _autoRefresh;

        private SecondaryResourceDefinition[]? _boundDefinitions;
        private Player? _boundPlayer;
        private SecondaryResourceState? _boundState;
        private SecondaryResourceDefinition[]? _pendingDefinitions;
        private Player? _pendingPlayer;

        private HBoxContainer _row = null!;
        private SecondaryResourceCounterStyle _style = SecondaryResourceCounterStyle.Default;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets or sets whether the layout refreshes when the bound player's secondary-resource state changes.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取或设置已绑定玩家的次级资源状态变化时是否自动刷新该布局。</para>
        /// </summary>
        public bool AutoRefresh
        {
            get => _autoRefresh;
            set
            {
                if (_autoRefresh == value)
                    return;
                _autoRefresh = value;
                UpdateStateSubscription();
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Applies the style to the layout and its existing counters.</para>
        ///     <para xml:lang="zh-CN">将样式应用于布局及已有计数器。</para>
        /// </summary>
        /// <param name="style">
        ///     <para xml:lang="en">The optional counter style, or <see langword="null" /> to use <see cref="SecondaryResourceCounterStyle.Default" />.</para>
        ///     <para xml:lang="zh-CN">可选的计数器样式；为 <see langword="null" /> 时使用 <see cref="SecondaryResourceCounterStyle.Default" />。</para>
        /// </param>
        public void Configure(SecondaryResourceCounterStyle? style = null)
        {
            _style = style ?? SecondaryResourceCounterStyle.Default;
            _row?.AddThemeConstantOverride("separation", _style.RowSeparation);
            foreach (var counter in _counters.Values)
                counter.Configure(counter.Definition, _style);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Binds the layout to a player and resource definitions for automatic or manual refresh.
        ///     </para>
        ///     <para xml:lang="zh-CN">将该布局绑定到一名玩家及一组资源定义，以便自动或手动刷新。</para>
        /// </summary>
        /// <param name="player">
        ///     <para xml:lang="en">The player to bind to, or <see langword="null" /> to unbind and hide the row.</para>
        ///     <para xml:lang="zh-CN">要绑定的玩家；为 <see langword="null" /> 时解除绑定并隐藏该行。</para>
        /// </param>
        /// <param name="definitions">
        ///     <para xml:lang="en">The ordered list of resource definitions tracked by this row.</para>
        ///     <para xml:lang="zh-CN">由该行跟踪的有序资源定义列表。</para>
        /// </param>
        /// <param name="autoRefresh">
        ///     <para xml:lang="en"><see langword="true" /> to refresh automatically when the player's resource state changes; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时在玩家资源状态变化后自动刷新；否则为 <see langword="false" />。</para>
        /// </param>
        public void Bind(
            Player? player,
            IReadOnlyList<SecondaryResourceDefinition> definitions,
            bool autoRefresh = true)
        {
            ArgumentNullException.ThrowIfNull(definitions);

            _boundPlayer = player;
            _boundDefinitions = [.. definitions];
            AutoRefresh = autoRefresh;
            UpdateStateSubscription();
            Refresh(_boundPlayer, _boundDefinitions);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Refreshes, deduplicates, and orders the visible counters for the supplied definitions.
        ///     </para>
        ///     <para xml:lang="zh-CN">根据提供的定义刷新可见计数器，并对其去重及排序。</para>
        /// </summary>
        /// <param name="player">
        ///     <para xml:lang="en">The player whose resource state is displayed, or <see langword="null" /> to hide all counters.</para>
        ///     <para xml:lang="zh-CN">要显示其资源状态的玩家；为 <see langword="null" /> 时隐藏所有计数器。</para>
        /// </param>
        /// <param name="visibleDefinitions">
        ///     <para xml:lang="en">The resource definitions to display in order; duplicate resource IDs are ignored.</para>
        ///     <para xml:lang="zh-CN">按顺序显示的资源定义列表；重复的资源 ID 会被忽略。</para>
        /// </param>
        public void Refresh(Player? player, IReadOnlyList<SecondaryResourceDefinition> visibleDefinitions)
        {
            ArgumentNullException.ThrowIfNull(visibleDefinitions);

            if (!IsNodeReady())
            {
                _pendingPlayer = player;
                _pendingDefinitions = [.. visibleDefinitions];
                return;
            }

            foreach (var counter in _counters.Values)
                counter.Visible = false;

            if (player == null)
            {
                Visible = false;
                return;
            }

            var anyVisible = false;
            var visibleIndex = 0;
            var seenDefinitions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var definition in visibleDefinitions)
            {
                if (!seenDefinitions.Add(definition.Id))
                    continue;

                var counter = GetOrCreateCounter(definition);
                _row.MoveChild(counter, visibleIndex++);
                counter.Bind(player, false);
                anyVisible |= counter.Visible;
            }

            Visible = anyVisible;
        }

        /// <inheritdoc />
        public override void _EnterTree()
        {
            UpdateStateSubscription();
        }

        /// <summary>
        ///     <para xml:lang="en">Initializes the horizontal container used by child counters.</para>
        ///     <para xml:lang="zh-CN">初始化子计数器使用的水平容器。</para>
        /// </summary>
        public override void _Ready()
        {
            MouseFilter = MouseFilterEnum.Ignore;
            _row = new()
            {
                MouseFilter = MouseFilterEnum.Ignore,
                AnchorRight = 1f,
                AnchorBottom = 1f,
            };
            _row.AddThemeConstantOverride("separation", _style.RowSeparation);
            AddChild(_row);

            if (_pendingDefinitions == null)
                return;

            var player = _pendingPlayer;
            var definitions = _pendingDefinitions;
            _pendingPlayer = null;
            _pendingDefinitions = null;
            Refresh(player, definitions);
        }

        /// <inheritdoc />
        public override void _ExitTree()
        {
            SetBoundState(null);
        }

        private NSecondaryResourceCounter GetOrCreateCounter(SecondaryResourceDefinition definition)
        {
            if (_counters.TryGetValue(definition.Id, out var existing))
                return existing;

            var created = NSecondaryResourceCounter.Create(definition, _style);
            _row.AddChild(created);
            _counters[definition.Id] = created;
            return created;
        }

        private void UpdateStateSubscription()
        {
            var state = _autoRefresh && ModSecondaryResourceRegistry.HasAny &&
                        _boundPlayer is { PlayerCombatState: not null } player
                ? SecondaryResourceStateStore.Get(player)
                : null;
            SetBoundState(state);
        }

        private void SetBoundState(SecondaryResourceState? state)
        {
            if (ReferenceEquals(_boundState, state))
                return;
            if (_boundState != null)
                _boundState.Changed -= OnSecondaryResourceChanged;
            _boundState = state;
            if (_boundState != null)
                _boundState.Changed += OnSecondaryResourceChanged;
        }

        private void OnSecondaryResourceChanged(SecondaryResourceChangedEvent change)
        {
            if (_boundPlayer == null || _boundDefinitions == null ||
                !ReferenceEquals(change.Player, _boundPlayer))
                return;
            Refresh(_boundPlayer, _boundDefinitions);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Creates and displays hover tips for secondary resources.</para>
    ///     <para xml:lang="zh-CN">创建并显示次级资源的悬停提示。</para>
    /// </summary>
    public static class SecondaryResourceHoverTipFactory
    {
        private static readonly PropertyInfo TitleProperty = typeof(HoverTip).GetProperty(nameof(HoverTip.Title))!;

        private static readonly PropertyInfo DescriptionProperty =
            typeof(HoverTip).GetProperty(nameof(HoverTip.Description))!;

        private static readonly PropertyInfo IconProperty = typeof(HoverTip).GetProperty(nameof(HoverTip.Icon))!;

        /// <summary>
        ///     <para xml:lang="en">Creates a hover tip for a secondary resource at the supplied amounts.</para>
        ///     <para xml:lang="zh-CN">根据提供的数量为次级资源创建悬停提示。</para>
        /// </summary>
        /// <param name="definition">
        ///     <para xml:lang="en">The secondary-resource definition to describe.</para>
        ///     <para xml:lang="zh-CN">要描述的次级资源定义。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">The current resource amount passed to localized title and description variables.</para>
        ///     <para xml:lang="zh-CN">传递给本地化标题和说明变量的当前资源数量。</para>
        /// </param>
        /// <param name="maxAmount">
        ///     <para xml:lang="en">The optional maximum resource amount passed to localization variables, or <see langword="null" /> when uncapped.</para>
        ///     <para xml:lang="zh-CN">传递给本地化变量的可选最大资源数量；无上限时为 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <see cref="HoverTip" /> tagged with the resource's full ID.</para>
        ///     <para xml:lang="zh-CN">带有该资源完整 ID 标记的 <see cref="HoverTip" />。</para>
        /// </returns>
        public static HoverTip Create(
            SecondaryResourceDefinition definition,
            int amount,
            int? maxAmount = null)
        {
            ArgumentNullException.ThrowIfNull(definition);

            var icon = LoadIcon(definition);
            var title = SecondaryResourceText.GetTitle(definition, amount, maxAmount);
            var description = SecondaryResourceText.GetDescription(definition, amount, maxAmount);
            var tip = (title, description) switch
            {
                ({ } titleLoc, { } descriptionLoc) => new(titleLoc, descriptionLoc, icon),
                ({ } titleLoc, null) => CreateRaw(definition.Id, titleLoc.GetFormattedText(),
                    ResolveDescription(definition), icon),
                (null, { } descriptionLoc) => CreateRaw(definition.Id, ResolveTitle(definition),
                    descriptionLoc.GetFormattedText(), icon),
                _ => CreateRaw(definition.Id, ResolveTitle(definition), ResolveDescription(definition), icon),
            };
            return HoverTipCompat.WithId(tip, definition.Id);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates, positions, and shows a secondary-resource hover tip for its owning control.</para>
        ///     <para xml:lang="zh-CN">为所属控件创建、定位并显示次级资源悬停提示。</para>
        /// </summary>
        /// <param name="owner">
        ///     <para xml:lang="en">The control that owns the displayed hover tip.</para>
        ///     <para xml:lang="zh-CN">拥有所显示悬停提示的控件。</para>
        /// </param>
        /// <param name="definition">
        ///     <para xml:lang="en">The secondary-resource definition to describe.</para>
        ///     <para xml:lang="zh-CN">要描述的次级资源定义。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">The current resource amount passed to localization variables.</para>
        ///     <para xml:lang="zh-CN">传递给本地化变量的当前资源数量。</para>
        /// </param>
        /// <param name="maxAmount">
        ///     <para xml:lang="en">The optional maximum resource amount passed to localization variables, or <see langword="null" /> when uncapped.</para>
        ///     <para xml:lang="zh-CN">传递给本地化变量的可选最大资源数量；无上限时为 <see langword="null" />。</para>
        /// </param>
        /// <param name="style">
        ///     <para xml:lang="en">The optional hover-tip style, or <see langword="null" /> to use <see cref="SecondaryResourceHoverTipStyle.Default" />.</para>
        ///     <para xml:lang="zh-CN">可选的悬停提示样式；为 <see langword="null" /> 时使用 <see cref="SecondaryResourceHoverTipStyle.Default" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The shown <see cref="NHoverTipSet" />, or <see langword="null" /> when hover tips are disabled or creation fails.</para>
        ///     <para xml:lang="zh-CN">已显示的 <see cref="NHoverTipSet" />；当悬停提示被禁用或创建失败时返回 <see langword="null" />。</para>
        /// </returns>
        public static NHoverTipSet? Show(
            Control owner,
            SecondaryResourceDefinition definition,
            int amount,
            int? maxAmount = null,
            SecondaryResourceHoverTipStyle? style = null)
        {
            ArgumentNullException.ThrowIfNull(owner);
            ArgumentNullException.ThrowIfNull(definition);

            var resolvedStyle = style ?? SecondaryResourceHoverTipStyle.Default;
            if (!resolvedStyle.Enabled)
            {
                NHoverTipSet.Remove(owner);
                return null;
            }

            var hoverTip = Create(definition, amount, maxAmount);
            NHoverTipSet.Remove(owner);
            var tipSet = NHoverTipSet.CreateAndShow(owner, hoverTip);
            if (tipSet == null)
                return null;

            var context = new SecondaryResourceHoverTipPlacementContext(
                owner,
                tipSet,
                definition,
                amount,
                maxAmount);
            tipSet.GlobalPosition = resolvedStyle.ResolveGlobalPosition(context) + resolvedStyle.ScreenOffset;

            return tipSet;
        }

        private static Texture2D? LoadIcon(SecondaryResourceDefinition definition)
        {
            var path = definition.LargeIconPath ?? definition.SmallIconPath;
            return string.IsNullOrWhiteSpace(path) ? null : ResourceLoader.Load<Texture2D>(path.Trim());
        }

        private static string ResolveTitle(SecondaryResourceDefinition definition)
        {
            return SecondaryResourceText.GetTitleText(definition);
        }

        private static string ResolveDescription(SecondaryResourceDefinition definition)
        {
            return SecondaryResourceText.GetDescriptionText(definition);
        }

        private static HoverTip CreateRaw(string id, string title, string description, Texture2D? icon)
        {
            object boxed = default(HoverTip);
            TitleProperty.SetValue(boxed, title);
            DescriptionProperty.SetValue(boxed, description);
            IconProperty.SetValue(boxed, icon);

            return HoverTipCompat.WithId((HoverTip)boxed, id);
        }
    }
}

using STS2RitsuLib.Scaffolding.Visuals.Definition;

namespace STS2RitsuLib.Scaffolding.Characters.Visuals.Definition
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides a fluent builder for <see cref="CharacterWorldProceduralVisualSet" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供 <see cref="CharacterWorldProceduralVisualSet" /> 的流式构建器。
    ///     </para>
    /// </summary>
    public sealed class CharacterWorldProceduralVisualSetBuilder
    {
        private CharacterMerchantWorldDefinition? _merchant;
        private CharacterRestSiteWorldDefinition? _restSite;

        private CharacterWorldProceduralVisualSetBuilder()
        {
        }

        /// <summary>
        ///     <para xml:lang="en">Creates an empty world-scene visual builder.</para>
        ///     <para xml:lang="zh-CN">创建空的世界场景形象构建器。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="CharacterWorldProceduralVisualSetBuilder" /> instance.</para>
        ///     <para xml:lang="zh-CN">新的 <see cref="CharacterWorldProceduralVisualSetBuilder" /> 实例。</para>
        /// </returns>
        public static CharacterWorldProceduralVisualSetBuilder Create()
        {
            return new();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Configures a procedural merchant-room character with the supplied cue set and no merchant
        ///         <c>tscn</c> scene.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用指定的形象提示集合配置程序化商人房间角色，无需商人 <c>tscn</c> 场景。
        ///     </para>
        /// </summary>
        /// <param name="cueSet">
        ///     <para xml:lang="en">Visual cues keyed by animation name for the merchant room.</para>
        ///     <para xml:lang="zh-CN">商人房间使用的以动画名称为键的形象提示集合。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public CharacterWorldProceduralVisualSetBuilder Merchant(VisualCueSet cueSet)
        {
            ArgumentNullException.ThrowIfNull(cueSet);
            _merchant = new(cueSet);
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Configures merchant-room cues through a <see cref="VisualCueSetBuilder" /> callback.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         通过 <see cref="VisualCueSetBuilder" /> 回调配置商人房间的形象提示。
        ///     </para>
        /// </summary>
        /// <param name="configure">
        ///     <para xml:lang="en">Callback populating the merchant-room <see cref="VisualCueSetBuilder" />.</para>
        ///     <para xml:lang="zh-CN">用于填充商人房间 <see cref="VisualCueSetBuilder" /> 的配置回调。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public CharacterWorldProceduralVisualSetBuilder Merchant(Action<VisualCueSetBuilder> configure)
        {
            ArgumentNullException.ThrowIfNull(configure);
            var inner = VisualCueSetBuilder.Create();
            configure(inner);
            return Merchant(inner.Build());
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Configures a procedural rest-site character with the supplied cue set and no rest-site character
        ///         <c>tscn</c> scene.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用指定的形象提示集合配置程序化休息处角色，无需休息处角色 <c>tscn</c> 场景。
        ///     </para>
        /// </summary>
        /// <param name="cueSet">
        ///     <para xml:lang="en">Visual cues keyed by animation name for the rest site.</para>
        ///     <para xml:lang="zh-CN">休息处使用的以动画名称为键的形象提示集合。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public CharacterWorldProceduralVisualSetBuilder RestSite(VisualCueSet cueSet)
        {
            ArgumentNullException.ThrowIfNull(cueSet);
            _restSite = new(cueSet);
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Configures rest-site cues through a <see cref="VisualCueSetBuilder" /> callback.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         通过 <see cref="VisualCueSetBuilder" /> 回调配置休息处的形象提示。
        ///     </para>
        /// </summary>
        /// <param name="configure">
        ///     <para xml:lang="en">Callback populating the rest-site <see cref="VisualCueSetBuilder" />.</para>
        ///     <para xml:lang="zh-CN">用于填充休息处 <see cref="VisualCueSetBuilder" /> 的配置回调。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public CharacterWorldProceduralVisualSetBuilder RestSite(Action<VisualCueSetBuilder> configure)
        {
            ArgumentNullException.ThrowIfNull(configure);
            var inner = VisualCueSetBuilder.Create();
            configure(inner);
            return RestSite(inner.Build());
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Builds the configured visual set. Unconfigured components remain <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建已配置的形象集合；未配置的组成部分保持为 <see langword="null" />。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">The constructed <see cref="CharacterWorldProceduralVisualSet" />.</para>
        ///     <para xml:lang="zh-CN">构建完成的 <see cref="CharacterWorldProceduralVisualSet" />。</para>
        /// </returns>
        public CharacterWorldProceduralVisualSet Build()
        {
            return new(_merchant, _restSite);
        }
    }
}

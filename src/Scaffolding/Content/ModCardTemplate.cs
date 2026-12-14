using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Scaffolding.Cards.HandGlow;
using STS2RitsuLib.Scaffolding.Cards.HandOutline;
using STS2RitsuLib.Scaffolding.Content.Patches;

namespace STS2RitsuLib.Scaffolding.Content
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides a base <see cref="CardModel" /> for mods with additional hover tips and optional card-asset
    ///         overrides. Gold and red hand glows can be supplied through <see cref="ModCardHandGlowRegistry" />;
    ///         arbitrary outline colors use <see cref="ModCardHandOutlineRegistry" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为模组提供基础 <see cref="CardModel" />，支持额外悬停提示和可选的卡牌资源替换。金色与红色手牌
    ///         发光可以通过 <see cref="ModCardHandGlowRegistry" /> 提供；任意描边颜色则使用
    ///         <see cref="ModCardHandOutlineRegistry" />。
    ///     </para>
    /// </summary>
    /// <param name="baseCost">
    ///     <para xml:lang="en">The card's canonical energy cost.</para>
    ///     <para xml:lang="zh-CN">卡牌的基础能量费用。</para>
    /// </param>
    /// <param name="type">
    ///     <para xml:lang="en">The card type (for example, Attack, Skill, or Power).</para>
    ///     <para xml:lang="zh-CN">卡牌类型（例如攻击、技能或能力）。</para>
    /// </param>
    /// <param name="rarity">
    ///     <para xml:lang="en">The card rarity tier.</para>
    ///     <para xml:lang="zh-CN">卡牌稀有度。</para>
    /// </param>
    /// <param name="target">
    ///     <para xml:lang="en">The targeting mode required when playing the card.</para>
    ///     <para xml:lang="zh-CN">打出此卡牌时的目标选择方式。</para>
    /// </param>
    /// <param name="showInCardLibrary">
    ///     <para xml:lang="en">
    ///         Whether this card appears in the card library. Defaults to <see langword="true" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         此卡牌是否显示在卡牌库中；默认为 <see langword="true" />。
    ///     </para>
    /// </param>
    public abstract class ModCardTemplate(
        int baseCost,
        CardType type,
        CardRarity rarity,
        TargetType target,
        bool showInCardLibrary = true)
        : CardModel(baseCost, type, rarity, target, showInCardLibrary), IModCardAssetOverrides,
            IModCardPortraitMaterialOverride, IModCardFrameMaterialOverride, IModCardBannerMaterialOverride,
            IModCardPortraitBorderMaterialOverride, IModCardEnergyIconMaterialOverride,
            IModCardAncientBorderMaterialOverride, IModCardAncientTextBgMaterialOverride,
            IModCardAncientBannerMaterialOverride
    {
        /// <summary>
        ///     <para xml:lang="en">Additional hover tips displayed alongside this card.</para>
        ///     <para xml:lang="zh-CN">随此卡牌一并显示的额外悬停提示。</para>
        /// </summary>
        protected virtual IEnumerable<IHoverTip> AdditionalHoverTips => [];

        /// <inheritdoc />
        protected sealed override IEnumerable<IHoverTip> ExtraHoverTips => [.. AdditionalHoverTips];

        /// <inheritdoc />
        public virtual Material? CustomAncientBannerMaterial => AssetProfile.AncientBannerMaterial;

        /// <inheritdoc />
        public virtual Material? CustomAncientBorderMaterial => AssetProfile.AncientBorderMaterial;

        /// <inheritdoc />
        public virtual Material? CustomAncientTextBgMaterial => AssetProfile.AncientTextBgMaterial;

        /// <inheritdoc />
        public virtual CardAssetProfile AssetProfile => CardAssetProfile.Empty;

        /// <summary>
        ///     <para xml:lang="en">
        ///         The configured main portrait resource path, or RitsuLib's embedded placeholder path when none is
        ///         configured.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         已配置的主卡图资源路径；未配置时回退为 RitsuLib 内嵌占位图路径。
        ///     </para>
        /// </summary>
        // ReSharper disable once ReturnTypeCanBeNotNullable
        public virtual string? CustomPortraitPath
        {
            get
            {
                var portraitPath = AssetProfile.PortraitPath;
                return string.IsNullOrWhiteSpace(portraitPath)
                    ? RitsuLibEmbeddedPngAssets.CardArtPlaceholder.ResourcePath
                    : portraitPath;
            }
        }

        /// <inheritdoc />
        public virtual string? CustomBetaPortraitPath => AssetProfile.BetaPortraitPath;

        /// <inheritdoc />
        public virtual string? CustomPortraitMaterialPath => AssetProfile.PortraitMaterialPath;

        /// <inheritdoc />
        public virtual string? CustomFramePath => AssetProfile.FramePath;

        /// <inheritdoc />
        public virtual string? CustomPortraitBorderPath => AssetProfile.PortraitBorderPath;

        /// <inheritdoc />
        public virtual string? CustomEnergyIconPath => AssetProfile.EnergyIconPath;

        /// <inheritdoc />
        public virtual string? CustomAncientBorderPath => AssetProfile.AncientBorderPath;

        /// <inheritdoc />
        public virtual string? CustomAncientTextBgPath => AssetProfile.AncientTextBgPath;

        /// <inheritdoc />
        public virtual string? CustomAncientBannerPath => AssetProfile.AncientBannerPath;

        /// <inheritdoc />
        public virtual CardVisualStyle CustomVisualStyle => AssetProfile.VisualStyle;

        /// <inheritdoc />
        public virtual string? CustomFrameMaterialPath => AssetProfile.FrameMaterialPath;

        /// <inheritdoc />
        public virtual string? CustomPortraitBorderMaterialPath => AssetProfile.PortraitBorderMaterialPath;

        /// <inheritdoc />
        public virtual string? CustomEnergyIconMaterialPath => AssetProfile.EnergyIconMaterialPath;

        /// <inheritdoc />
        public virtual string? CustomAncientBorderMaterialPath => AssetProfile.AncientBorderMaterialPath;

        /// <inheritdoc />
        public virtual string? CustomAncientTextBgMaterialPath => AssetProfile.AncientTextBgMaterialPath;

        /// <inheritdoc />
        public virtual string? CustomAncientBannerMaterialPath => AssetProfile.AncientBannerMaterialPath;

        /// <inheritdoc />
        public virtual string? CustomOverlayScenePath => AssetProfile.OverlayScenePath;

        /// <inheritdoc />
        public virtual string? CustomBannerTexturePath => AssetProfile.BannerTexturePath;

        /// <inheritdoc />
        public virtual string? CustomBannerMaterialPath => AssetProfile.BannerMaterialPath;

        /// <inheritdoc />
        public virtual Material? CustomBannerMaterial => AssetProfile.BannerMaterial;

        /// <inheritdoc />
        public virtual Material? CustomEnergyIconMaterial => AssetProfile.EnergyIconMaterial;

        /// <inheritdoc />
        public virtual Material? CustomFrameMaterial => AssetProfile.FrameMaterial;

        /// <inheritdoc />
        public virtual Material? CustomPortraitBorderMaterial => AssetProfile.PortraitBorderMaterial;

        /// <inheritdoc />
        public virtual Material? CustomPortraitMaterial => AssetProfile.PortraitMaterial;
    }
}

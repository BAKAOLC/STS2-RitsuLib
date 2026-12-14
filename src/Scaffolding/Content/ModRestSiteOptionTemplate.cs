using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Localization;

namespace STS2RitsuLib.Scaffolding.Content
{
    /// <summary>
    ///     <para xml:lang="en">Provides an optional icon override for a mod rest-site option.</para>
    ///     <para xml:lang="zh-CN">提供模组休息处选项的可选图标替换。</para>
    /// </summary>
    public interface IModRestSiteOptionAssetOverrides
    {
        /// <summary>
        ///     <para xml:lang="en">Gets the structured rest-site option asset profile.</para>
        ///     <para xml:lang="zh-CN">获取结构化休息处选项资源配置。</para>
        /// </summary>
        RestSiteOptionAssetProfile AssetProfile { get; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the replacement path for the rest-site option icon, or <see langword="null" /> to keep the default
        ///         icon.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取休息处选项图标的替换路径；为 <see langword="null" /> 时保留默认图标。</para>
        /// </summary>
        string? CustomIconPath { get; }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Marks a rest-site option whose non-virtual <see cref="RestSiteOption.Title" /> getter returns
    ///         <see cref="CustomTitle" /> when one is supplied.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         标记在提供 <see cref="CustomTitle" /> 时，由非虚属性 <see cref="RestSiteOption.Title" />
    ///         返回自定义标题的休息处选项。
    ///     </para>
    /// </summary>
    public interface IModRestSiteOptionCustomTitle
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the optional title returned in place of <see cref="RestSiteOption.Title" />, or
        ///         <see langword="null" /> to use the default localized title.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取用于替代 <see cref="RestSiteOption.Title" /> 的可选标题；为 <see langword="null" /> 时使用默认本地化标题。
        ///     </para>
        /// </summary>
        LocString? CustomTitle { get; }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides a base <see cref="RestSiteOption" /> for mods with optional icon and title overrides.
    ///         Add the option from an <see cref="MegaCrit.Sts2.Core.Models.AbstractModel.TryModifyRestSiteOptions" />
    ///         override.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为模组提供基础 <see cref="RestSiteOption" />，支持可选的图标和标题替换。请从
    ///         <see cref="MegaCrit.Sts2.Core.Models.AbstractModel.TryModifyRestSiteOptions" /> 重写中添加此选项。
    ///     </para>
    /// </summary>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         <see cref="RestSiteOption.IsEnabled" /> defaults to <see langword="true" />. Override it when the option
    ///         should be conditionally disabled, following the same pattern as vanilla
    ///         <see cref="SmithRestSiteOption" /> and <see cref="CookRestSiteOption" />.
    ///     </para>
    ///     <para xml:lang="en">
    ///         Because <see cref="RestSiteOption.Title" /> and <see cref="RestSiteOption.Icon" /> are non-virtual,
    ///         override <see cref="CustomTitle" /> and <see cref="CustomIconPath" /> (or <see cref="AssetProfile" />)
    ///         instead; RitsuLib applies them automatically at runtime.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         <see cref="RestSiteOption.IsEnabled" /> 默认为 <see langword="true" />。当选项需要按条件禁用并置灰时，
    ///         请重写该属性，方式与原版 <see cref="SmithRestSiteOption" /> 和 <see cref="CookRestSiteOption" /> 相同。
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         由于 <see cref="RestSiteOption.Title" /> 和 <see cref="RestSiteOption.Icon" /> 为非虚属性，请改为重写
    ///         <see cref="CustomTitle" /> 与 <see cref="CustomIconPath" />（或 <see cref="AssetProfile" />），
    ///         RitsuLib 会在运行时自动应用这些覆盖。
    ///     </para>
    /// </remarks>
    /// <param name="owner">
    ///     <para xml:lang="en">The player who owns this rest-site option.</para>
    ///     <para xml:lang="zh-CN">拥有此休息处选项的玩家。</para>
    /// </param>
    public abstract class ModRestSiteOptionTemplate(Player owner)
        : RestSiteOption(owner), IModRestSiteOptionAssetOverrides, IModRestSiteOptionCustomTitle
    {
#if STS2_AT_LEAST_0_113_0
        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the option description, falling back to the regular description when disabled if no
        ///         disabled-description localization entry exists.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取选项说明；禁用时若存在对应的禁用说明本地化条目则使用该条目，否则回退为普通说明。
        ///     </para>
        /// </summary>
        public override LocString Description =>
            !IsEnabled && !LocString.Exists("rest_site_ui", $"OPTION_{OptionId}.descriptionDisabled")
                ? new("rest_site_ui", $"OPTION_{OptionId}.description")
                : base.Description;
#endif

        /// <inheritdoc />
        public override IEnumerable<string> AssetPaths
        {
            get
            {
                var iconPath = CustomIconPath;
                return iconPath is not null ? [iconPath] : base.AssetPaths;
            }
        }

        /// <inheritdoc />
        public virtual RestSiteOptionAssetProfile AssetProfile => RestSiteOptionAssetProfile.Empty;

        /// <inheritdoc />
        public virtual string? CustomIconPath => AssetProfile.IconPath;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the optional title returned instead of the default
        ///         <c>LocString("rest_site_ui", "OPTION_{OptionId}.name")</c>, or <see langword="null" /> to keep the
        ///         default. Defaults to <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取用于替代默认 <c>LocString("rest_site_ui", "OPTION_{OptionId}.name")</c> 的可选标题；为
        ///         <see langword="null" /> 时保留默认标题，默认为 <see langword="null" />。
        ///     </para>
        /// </summary>
        public virtual LocString? CustomTitle => null;
    }
}

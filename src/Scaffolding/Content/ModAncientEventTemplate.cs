using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ancients;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Localization;
using STS2RitsuLib.Scaffolding.Content.Patches;

namespace STS2RitsuLib.Scaffolding.Content
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides a base <see cref="AncientEventModel" /> with namespaced option keys, relic options that can
    ///         complete the event, presentation-asset overrides, and dialogue loaded from the <c>ancients</c>
    ///         localization table through <see cref="AncientDialogueLocalization.BuildDialogueSetForModAncient" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供基础 <see cref="AncientEventModel" />，支持带命名空间的选项键、可完成事件的遗物选项、表现资源
    ///         替换，以及通过 <see cref="AncientDialogueLocalization.BuildDialogueSetForModAncient" /> 从
    ///         <c>ancients</c> 本地化表加载的对话。
    ///     </para>
    /// </summary>
    public abstract class ModAncientEventTemplate : AncientEventModel, IModAncientEventAssetOverrides,
        IModAncientActValidity
    {
        /// <inheritdoc />
        public virtual bool IsValidForAct(ActModel act)
        {
            return true;
        }

        /// <inheritdoc />
        public virtual EventAssetProfile AssetProfile => EventAssetProfile.Empty;

        /// <inheritdoc />
        public virtual string? CustomLayoutScenePath => AssetProfile.LayoutScenePath;

        /// <inheritdoc />
        public virtual string? CustomInitialPortraitPath => AssetProfile.InitialPortraitPath;

        /// <inheritdoc />
        public virtual string? CustomBackgroundScenePath => AssetProfile.BackgroundScenePath;

        /// <inheritdoc />
        public virtual string? CustomVfxScenePath => AssetProfile.VfxScenePath;

        /// <inheritdoc />
        public virtual AncientEventPresentationAssetProfile AncientPresentationAssetProfile =>
            AncientEventPresentationAssetProfile.Empty;

        /// <inheritdoc />
        public virtual string? CustomMapIconPath => AncientPresentationAssetProfile?.MapIconPath;

        /// <inheritdoc />
        public virtual string? CustomMapIconOutlinePath => AncientPresentationAssetProfile?.MapIconOutlinePath;

        /// <inheritdoc />
        public virtual string? CustomRunHistoryIconPath => AncientPresentationAssetProfile?.RunHistoryIconPath;

        /// <inheritdoc />
        public virtual string? CustomRunHistoryIconOutlinePath =>
            AncientPresentationAssetProfile?.RunHistoryIconOutlinePath;

        /// <inheritdoc />
        /// <remarks>
        ///     <para xml:lang="en">
        ///         The default implementation scans loaded localization data, including <c>ancients</c> JSON, for
        ///         this Ancient's <c>talk</c> keys. Override it for a non-localized or custom dialogue structure.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         默认实现会扫描已加载的本地化数据（包括 <c>ancients</c> JSON），查找此先古之民的
        ///         <c>talk</c> 键。如需使用非本地化或自定义对话结构，请重写此方法。
        ///     </para>
        /// </remarks>
        protected override AncientDialogueSet DefineDialogues()
        {
            return AncientDialogueLocalization.BuildDialogueSetForModAncient(Id.Entry);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Builds an option-localization key from this Ancient's ID, <paramref name="pageName" />, and
        ///         <paramref name="optionName" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用此先古之民的 ID、<paramref name="pageName" /> 和 <paramref name="optionName" />
        ///         创建选项本地化键。
        ///     </para>
        /// </summary>
        /// <param name="pageName">
        ///     <para xml:lang="en">The event page name segment, such as <c>INITIAL</c>.</para>
        ///     <para xml:lang="zh-CN">事件页面名称片段，例如 <c>INITIAL</c>。</para>
        /// </param>
        /// <param name="optionName">
        ///     <para xml:lang="en">The option identifier segment within <paramref name="pageName" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="pageName" /> 下的选项标识符片段。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The namespaced localization key in the form <c>&lt;id&gt;.pages.&lt;pageName&gt;.options.&lt;optionName&gt;</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         形如 <c>&lt;id&gt;.pages.&lt;pageName&gt;.options.&lt;optionName&gt;</c> 的带命名空间本地化键。
        ///     </para>
        /// </returns>
        protected string ModOptionKey(string pageName, string optionName)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(pageName);
            ArgumentException.ThrowIfNullOrWhiteSpace(optionName);
            return $"{Id.Entry}.pages.{pageName}.options.{optionName}";
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Builds an option-localization key for the <c>INITIAL</c> page.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建 <c>INITIAL</c> 页面的选项本地化键。
        ///     </para>
        /// </summary>
        /// <param name="optionName">
        ///     <para xml:lang="en">The option identifier segment under the <c>INITIAL</c> page.</para>
        ///     <para xml:lang="zh-CN"><c>INITIAL</c> 页面下的选项标识符片段。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The namespaced localization key in the form <c>&lt;id&gt;.pages.INITIAL.options.&lt;optionName&gt;</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         形如 <c>&lt;id&gt;.pages.INITIAL.options.&lt;optionName&gt;</c> 的带命名空间本地化键。
        ///     </para>
        /// </returns>
        protected new string InitialOptionKey(string optionName)
        {
            return ModOptionKey("INITIAL", optionName);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a relic option that grants a mutable copy of the specified relic type to the event owner
        ///         and then calls <see cref="AncientEventModel.Done" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建一个遗物选项，将指定遗物类型的可变副本授予事件拥有者，然后调用
        ///         <see cref="AncientEventModel.Done" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">The <see cref="RelicModel" /> type to instantiate and grant.</para>
        ///     <para xml:lang="zh-CN">要实例化并授予的 <see cref="RelicModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="pageName">
        ///     <para xml:lang="en">The page name used to build the option localization key. Defaults to <c>INITIAL</c>.</para>
        ///     <para xml:lang="zh-CN">用于生成选项本地化键的页面名称，默认为 <c>INITIAL</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An <see cref="EventOption" /> that grants the relic and finishes the event.</para>
        ///     <para xml:lang="zh-CN">授予该遗物并完成事件的 <see cref="EventOption" />。</para>
        /// </returns>
        protected EventOption CreateModRelicOption<T>(string pageName = "INITIAL") where T : RelicModel
        {
            return CreateModRelicOption(ModelDb.Relic<T>().ToMutable(), pageName);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a relic option that grants <paramref name="relic" /> to the event owner and completes the
        ///         Ancient event.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建一个遗物选项，将 <paramref name="relic" /> 授予事件拥有者并完成先古之民事件。
        ///     </para>
        /// </summary>
        /// <param name="relic">
        ///     <para xml:lang="en">The mutable relic instance to grant when the option is selected.</para>
        ///     <para xml:lang="zh-CN">选中此选项时要授予的可变遗物实例。</para>
        /// </param>
        /// <param name="pageName">
        ///     <para xml:lang="en">The page name used to build the option localization key. Defaults to <c>INITIAL</c>.</para>
        ///     <para xml:lang="zh-CN">用于生成选项本地化键的页面名称，默认为 <c>INITIAL</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An <see cref="EventOption" /> that grants <paramref name="relic" /> and finishes the event.</para>
        ///     <para xml:lang="zh-CN">授予 <paramref name="relic" /> 并完成事件的 <see cref="EventOption" />。</para>
        /// </returns>
        protected EventOption CreateModRelicOption(RelicModel relic, string pageName = "INITIAL")
        {
            return CreateModRelicOption(
                relic,
                async () =>
                {
                    var owner = Owner ?? throw new InvalidOperationException(
                        $"Ancient '{Id.Entry}' had no owner when a relic option was chosen.");
                    relic.Owner = owner;
                    await RelicCmd.Obtain(relic, owner);
                    Done();
                },
                pageName);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a relic option with an explicit post-selection callback and a localization key derived
        ///         from <paramref name="pageName" /> and the relic ID. If <see cref="EventModel.Owner" /> is not yet
        ///         assigned, the relic owner remains unset.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建带显式选择后回调的遗物选项，其本地化键由 <paramref name="pageName" /> 和遗物 ID 生成。如果
        ///         <see cref="EventModel.Owner" /> 尚未设置，则遗物拥有者保持未设置。
        ///     </para>
        /// </summary>
        /// <param name="relic">
        ///     <para xml:lang="en">The mutable relic instance displayed on the option.</para>
        ///     <para xml:lang="zh-CN">在选项上展示的可变遗物实例。</para>
        /// </param>
        /// <param name="onChosen">
        ///     <para xml:lang="en">
        ///         The asynchronous callback invoked when the player selects this option, or <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         玩家选择此选项时执行的异步回调，或为 <see langword="null" />。
        ///     </para>
        /// </param>
        /// <param name="pageName">
        ///     <para xml:lang="en">The page name used to build the option localization key. Defaults to <c>INITIAL</c>.</para>
        ///     <para xml:lang="zh-CN">用于生成选项本地化键的页面名称，默认为 <c>INITIAL</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The configured relic <see cref="EventOption" />.</para>
        ///     <para xml:lang="zh-CN">配置完成的遗物 <see cref="EventOption" />。</para>
        /// </returns>
        protected EventOption CreateModRelicOption(
            RelicModel relic,
            Func<Task>? onChosen,
            string pageName = "INITIAL")
        {
            relic.AssertMutable();
            if (Owner != null)
                relic.Owner = Owner;

            return EventOption.FromRelic(relic, this, onChosen, ModOptionKey(pageName, relic.Id.Entry));
        }
    }
}

using Godot;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Scaffolding.Content.Patches;

namespace STS2RitsuLib.Scaffolding.Content
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides a base <see cref="EventModel" /> for mods with localization helpers, relic options, asset
    ///         overrides, and optional runtime factories for the layout, background, and VFX.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为模组提供基础 <see cref="EventModel" />，支持本地化便捷方法、遗物选项、资源替换，以及布局、
    ///         背景和特效的可选运行时工厂。
    ///     </para>
    /// </summary>
    public abstract class ModEventTemplate : EventModel, IModEventAssetOverrides, IModEventLayoutPackedSceneFactory,
        IModEventBackgroundPackedSceneFactory, IModEventVfxFactory
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Whether <see cref="TryCreateEventVfx" /> is consulted before loading the configured VFX scene path.
        ///         Defaults to <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         是否在加载配置的特效场景路径前先调用 <see cref="TryCreateEventVfx" />；默认为 <see langword="false" />。
        ///     </para>
        /// </summary>
        protected virtual bool SuppliesCustomEventVfx => false;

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

        PackedScene? IModEventBackgroundPackedSceneFactory.TryCreateBackgroundPackedScene()
        {
            return TryCreateBackgroundPackedScene();
        }

        PackedScene? IModEventLayoutPackedSceneFactory.TryCreateLayoutPackedScene()
        {
            return TryCreateLayoutPackedScene();
        }

        bool IModEventVfxFactory.SuppliesCustomEventVfx => SuppliesCustomEventVfx;

        Node2D? IModEventVfxFactory.TryCreateEventVfx()
        {
            return TryCreateEventVfx();
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a runtime layout scene for this event.</para>
        ///     <para xml:lang="zh-CN">在运行时为此事件创建布局场景。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The runtime-provided layout <see cref="PackedScene" />, or <see langword="null" /> to resolve
        ///         <see cref="CustomLayoutScenePath" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         运行时提供的布局 <see cref="PackedScene" />；返回 <see langword="null" /> 时解析
        ///         <see cref="CustomLayoutScenePath" />。
        ///     </para>
        /// </returns>
        protected virtual PackedScene? TryCreateLayoutPackedScene()
        {
            return null;
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a runtime background scene for this event.</para>
        ///     <para xml:lang="zh-CN">在运行时为此事件创建背景场景。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The runtime-provided background <see cref="PackedScene" />, or <see langword="null" /> to resolve
        ///         <see cref="CustomBackgroundScenePath" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         运行时提供的背景 <see cref="PackedScene" />；返回 <see langword="null" /> 时解析
        ///         <see cref="CustomBackgroundScenePath" />。
        ///     </para>
        /// </returns>
        protected virtual PackedScene? TryCreateBackgroundPackedScene()
        {
            return null;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a runtime VFX root node for this event when <see cref="SuppliesCustomEventVfx" /> is
        ///         <see langword="true" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <see cref="SuppliesCustomEventVfx" /> 为 <see langword="true" /> 时，在运行时为此事件创建特效根节点。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The runtime-provided VFX root <see cref="Node2D" />, or <see langword="null" /> to continue with
        ///         scene-path loading.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         运行时提供的特效根节点 <see cref="Node2D" />；返回 <see langword="null" /> 时继续按路径加载。
        ///     </para>
        /// </returns>
        protected virtual Node2D? TryCreateEventVfx()
        {
            return null;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Builds an option-localization key from this event's ID, <paramref name="pageName" />, and
        ///         <paramref name="optionName" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用此事件的 ID、<paramref name="pageName" /> 和 <paramref name="optionName" />
        ///         构建选项本地化键。
        ///     </para>
        /// </summary>
        /// <param name="pageName">
        ///     <para xml:lang="en">The non-empty event page segment (for example, <c>INITIAL</c>).</para>
        ///     <para xml:lang="zh-CN">非空的事件页面分段名称（例如 <c>INITIAL</c>）。</para>
        /// </param>
        /// <param name="optionName">
        ///     <para xml:lang="en">The non-empty option identifier segment within the page.</para>
        ///     <para xml:lang="zh-CN">该页面内非空的选项标识分段名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The localization key in the form <c>{Id.Entry}.pages.{pageName}.options.{optionName}</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         格式为 <c>{Id.Entry}.pages.{pageName}.options.{optionName}</c> 的本地化键。
        ///     </para>
        /// </returns>
        protected string ModOptionKey(string pageName, string optionName)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(pageName);
            ArgumentException.ThrowIfNullOrWhiteSpace(optionName);
            return $"{Id.Entry}.pages.{pageName}.options.{optionName}";
        }

        /// <summary>
        ///     <para xml:lang="en">Builds an option-localization key for the <c>INITIAL</c> page.</para>
        ///     <para xml:lang="zh-CN">构建 <c>INITIAL</c> 页面的选项本地化键。</para>
        /// </summary>
        /// <param name="optionName">
        ///     <para xml:lang="en">The non-empty option identifier segment on the <c>INITIAL</c> page.</para>
        ///     <para xml:lang="zh-CN"><c>INITIAL</c> 页面中非空的选项标识分段名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The localization key in the form <c>{Id.Entry}.pages.INITIAL.options.{optionName}</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         格式为 <c>{Id.Entry}.pages.INITIAL.options.{optionName}</c> 的本地化键。
        ///     </para>
        /// </returns>
        protected new string InitialOptionKey(string optionName)
        {
            return ModOptionKey("INITIAL", optionName);
        }

        /// <summary>
        ///     <para xml:lang="en">Returns the localized description for <paramref name="pageName" />.</para>
        ///     <para xml:lang="zh-CN">返回 <paramref name="pageName" /> 对应的本地化描述。</para>
        /// </summary>
        /// <param name="pageName">
        ///     <para xml:lang="en">The event page segment whose description entry is looked up.</para>
        ///     <para xml:lang="zh-CN">要查找描述条目的事件页面分段名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The <see cref="LocString" /> resolved from <c>{Id.Entry}.pages.{pageName}.description</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         从 <c>{Id.Entry}.pages.{pageName}.description</c> 解析得到的 <see cref="LocString" />。
        ///     </para>
        /// </returns>
        protected LocString PageDescription(string pageName)
        {
            return L10NLookup($"{Id.Entry}.pages.{pageName}.description");
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a relic option from a mutable copy of <typeparamref name="T" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用 <typeparamref name="T" /> 的可变副本创建遗物选项。
        ///     </para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">The concrete <see cref="RelicModel" /> type offered by the option.</para>
        ///     <para xml:lang="zh-CN">该选项所提供遗物的具体 <see cref="RelicModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="onChosen">
        ///     <para xml:lang="en">
        ///         Optional asynchronous callback invoked when the player chooses this option.
        ///     </para>
        ///     <para xml:lang="zh-CN">玩家选择此选项时调用的可选异步回调。</para>
        /// </param>
        /// <param name="pageName">
        ///     <para xml:lang="en">
        ///         The event page segment used to derive the option localization key. Defaults to <c>INITIAL</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">用于生成选项本地化键的事件页面分段名称；默认为 <c>INITIAL</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The configured relic <see cref="EventOption" />.</para>
        ///     <para xml:lang="zh-CN">配置完成的遗物 <see cref="EventOption" />。</para>
        /// </returns>
        protected EventOption CreateModRelicOption<T>(Func<Task>? onChosen, string pageName = "INITIAL")
            where T : RelicModel
        {
            return CreateModRelicOption(ModelDb.Relic<T>().ToMutable(), onChosen, pageName);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a relic option with a custom <paramref name="onChosen" /> callback and a localization key
        ///         derived from the page and relic ID.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建带自定义 <paramref name="onChosen" /> 回调的遗物选项，其本地化键由页面和遗物 ID 生成。
        ///     </para>
        /// </summary>
        /// <param name="relic">
        ///     <para xml:lang="en">
        ///         A mutable <see cref="RelicModel" /> instance; its owner is assigned to this event's owner.
        ///     </para>
        ///     <para xml:lang="zh-CN">可变 <see cref="RelicModel" /> 实例；其所有者会被设为当前事件的所有者。</para>
        /// </param>
        /// <param name="onChosen">
        ///     <para xml:lang="en">
        ///         Optional asynchronous callback invoked when the player chooses this option.
        ///     </para>
        ///     <para xml:lang="zh-CN">玩家选择此选项时调用的可选异步回调。</para>
        /// </param>
        /// <param name="pageName">
        ///     <para xml:lang="en">
        ///         The event page segment used to derive the option localization key. Defaults to <c>INITIAL</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">用于生成选项本地化键的事件页面分段名称；默认为 <c>INITIAL</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The configured relic <see cref="EventOption" />.</para>
        ///     <para xml:lang="zh-CN">配置完成的遗物 <see cref="EventOption" />。</para>
        /// </returns>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">The event owner has not yet been assigned.</para>
        ///     <para xml:lang="zh-CN">尚未为此事件分配所有者。</para>
        /// </exception>
        protected EventOption CreateModRelicOption(RelicModel relic, Func<Task>? onChosen, string pageName = "INITIAL")
        {
            relic.AssertMutable();
            relic.Owner = Owner ?? throw new InvalidOperationException(
                $"Event '{Id.Entry}' tried to create a relic option before the event owner was assigned.");
            return EventOption.FromRelic(relic, this, onChosen, ModOptionKey(pageName, relic.Id.Entry));
        }
    }
}

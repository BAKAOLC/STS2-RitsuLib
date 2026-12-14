using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Relics;
using STS2RitsuLib.Relics.Visibility;

namespace STS2RitsuLib
{
    public static partial class RitsuLibFramework
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a relic visibility rule. Returning <see langword="false" /> hides the relic from
        ///         standard relic UI.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册一条遗物可见性规则。回调返回 <see langword="false" /> 时，该遗物将从常规遗物界面中隐藏。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Identifier of the mod registering the rule.</para>
        ///     <para xml:lang="zh-CN">注册该规则的模组标识符。</para>
        /// </param>
        /// <param name="isVisible">
        ///     <para xml:lang="en">
        ///         Predicate evaluated for each relic; return <see langword="false" /> to hide the relic.
        ///     </para>
        ///     <para xml:lang="zh-CN">用于判断每个遗物是否显示的谓词；返回 <see langword="false" /> 以隐藏该遗物。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A disposable handle that unregisters the rule when disposed.</para>
        ///     <para xml:lang="zh-CN">可释放的注册句柄；释放后将注销该规则。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">Thrown when <paramref name="modId" /> is <see langword="null" /> or whitespace.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="modId" /> 为 <see langword="null" /> 或空白字符串时抛出。</para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="isVisible" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="isVisible" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public static IDisposable RegisterRelicVisibilityRule(string modId, Func<RelicModel, bool> isVisible)
        {
            return ModRelicVisibilityRegistry.Register(modId, isVisible);
        }

        /// <summary>
        ///     <para xml:lang="en">Determines whether a relic should be shown in standard relic UI.</para>
        ///     <para xml:lang="zh-CN">判断指定遗物是否应显示在常规遗物界面中。</para>
        /// </summary>
        /// <param name="relic">
        ///     <para xml:lang="en">The relic to evaluate.</para>
        ///     <para xml:lang="zh-CN">要判断可见性的遗物。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the relic should be displayed; <see langword="false" /> if it is hidden by
        ///         the relic itself or a registered visibility rule.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若该遗物应显示则返回 <see langword="true" />；若被遗物自身或已注册的可见性规则隐藏则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="relic" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="relic" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public static bool IsRelicVisible(RelicModel relic)
        {
            return ModRelicVisibilityRegistry.IsVisible(relic);
        }

        /// <summary>
        ///     <para xml:lang="en">Refreshes the active run's relic inventory UI after relic visibility state changes.</para>
        ///     <para xml:lang="zh-CN">在遗物可见性状态变更后刷新当前一局游戏的遗物栏界面。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if an active relic inventory was found and its displayed entries changed;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若找到活动遗物栏且显示内容发生变更，则返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool RefreshRelicVisibility()
        {
            return ModRelicVisibilityUi.Refresh(NRun.Instance?.GlobalUi?.RelicInventory);
        }

        /// <summary>
        ///     <para xml:lang="en">Refreshes the specified relic inventory UI after relic visibility state changes.</para>
        ///     <para xml:lang="zh-CN">在遗物可见性状态变更后刷新指定的遗物栏界面。</para>
        /// </summary>
        /// <param name="inventory">
        ///     <para xml:lang="en">The relic inventory UI to refresh.</para>
        ///     <para xml:lang="zh-CN">要刷新的遗物栏界面。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the displayed relic entries changed; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若显示的遗物条目发生变更，则返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="inventory" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="inventory" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public static bool RefreshRelicVisibility(NRelicInventory inventory)
        {
            ArgumentNullException.ThrowIfNull(inventory);
            return ModRelicVisibilityUi.Refresh(inventory);
        }
    }
}

using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using STS2RitsuLib.Utils;

namespace STS2RitsuLib.Cards.DynamicVars
{
    /// <summary>
    ///     <para xml:lang="en">Stores weakly attached tooltip factories for <see cref="DynamicVar" /> instances.</para>
    ///     <para xml:lang="zh-CN">存储弱关联到 <see cref="DynamicVar" /> 实例的悬停提示工厂。</para>
    /// </summary>
    public static class DynamicVarTooltipRegistry
    {
        private static readonly AttachedState<DynamicVar, Func<DynamicVar, IHoverTip>?> TooltipFactories =
            new(() => null);

        /// <summary>
        ///     <para xml:lang="en">Associates <paramref name="dynamicVar" /> with <paramref name="tooltipFactory" />.</para>
        ///     <para xml:lang="zh-CN">将 <paramref name="dynamicVar" /> 与 <paramref name="tooltipFactory" /> 关联。</para>
        /// </summary>
        /// <param name="dynamicVar">
        ///     <para xml:lang="en">Dynamic variable receiving the hover-tip factory.</para>
        ///     <para xml:lang="zh-CN">要关联悬停提示工厂的动态变量。</para>
        /// </param>
        /// <param name="tooltipFactory">
        ///     <para xml:lang="en">Factory delegate that builds an <see cref="IHoverTip" /> for the variable.</para>
        ///     <para xml:lang="zh-CN">为该变量构建 <see cref="IHoverTip" /> 的工厂委托。</para>
        /// </param>
        public static void Set(DynamicVar dynamicVar, Func<DynamicVar, IHoverTip> tooltipFactory)
        {
            ArgumentNullException.ThrowIfNull(dynamicVar);
            ArgumentNullException.ThrowIfNull(tooltipFactory);
            TooltipFactories[dynamicVar] = tooltipFactory;
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the factory registered for <paramref name="dynamicVar" />, if any.</para>
        ///     <para xml:lang="zh-CN">获取为 <paramref name="dynamicVar" /> 注册的悬停提示工厂（若有）。</para>
        /// </summary>
        /// <param name="dynamicVar">
        ///     <para xml:lang="en">Dynamic variable whose registered factory should be retrieved.</para>
        ///     <para xml:lang="zh-CN">要查询已注册工厂的动态变量。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The registered hover-tip factory for <paramref name="dynamicVar" />, or <see langword="null" /> if
        ///         none is registered.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <paramref name="dynamicVar" /> 注册的悬停提示工厂；未注册时返回 <see langword="null" />。
        ///     </para>
        /// </returns>
        public static Func<DynamicVar, IHoverTip>? Get(DynamicVar dynamicVar)
        {
            ArgumentNullException.ThrowIfNull(dynamicVar);
            return TooltipFactories[dynamicVar];
        }

        /// <summary>
        ///     <para xml:lang="en">Invokes the factory registered for <paramref name="dynamicVar" />, if any.</para>
        ///     <para xml:lang="zh-CN">调用为 <paramref name="dynamicVar" /> 注册的悬停提示工厂（若有）。</para>
        /// </summary>
        /// <param name="dynamicVar">
        ///     <para xml:lang="en">Dynamic variable whose hover tip should be created.</para>
        ///     <para xml:lang="zh-CN">要创建悬停提示的动态变量。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The created <see cref="IHoverTip" />, or <see langword="null" /> if no factory is registered or the
        ///         factory throws an exception.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建的 <see cref="IHoverTip" />；若未注册工厂或工厂抛出异常则返回 <see langword="null" />。
        ///     </para>
        /// </returns>
        public static IHoverTip? Create(DynamicVar dynamicVar)
        {
            ArgumentNullException.ThrowIfNull(dynamicVar);
            var factory = Get(dynamicVar);
            if (factory is null)
                return null;

            try
            {
                return factory(dynamicVar);
            }
            catch (Exception ex)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[DynamicVarTooltipRegistry] Tooltip factory failed for '{dynamicVar.Name}': {ex}");
                return null;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Copies the tooltip factory from <paramref name="source" /> to <paramref name="destination" />,
        ///         if present.
        ///     </para>
        ///     <para xml:lang="zh-CN">将悬停提示工厂从 <paramref name="source" /> 复制到 <paramref name="destination" />（若有）。</para>
        /// </summary>
        /// <param name="source">
        ///     <para xml:lang="en">Source dynamic variable whose registered factory is copied if present.</para>
        ///     <para xml:lang="zh-CN">提供已注册工厂的源动态变量。</para>
        /// </param>
        /// <param name="destination">
        ///     <para xml:lang="en">Destination dynamic variable receiving the copied factory.</para>
        ///     <para xml:lang="zh-CN">接收复制工厂的目标动态变量。</para>
        /// </param>
        public static void CopyTo(DynamicVar source, DynamicVar destination)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(destination);

            var factory = Get(source);
            if (factory != null)
                TooltipFactories[destination] = factory;
        }
    }
}

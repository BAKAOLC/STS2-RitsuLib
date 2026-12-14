using System.Diagnostics.CodeAnalysis;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Localization;

namespace STS2RitsuLib.Cards.DynamicVars
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides extensions for attaching tooltips to <see cref="DynamicVar" /> instances and reading
    ///         <see cref="DynamicVarSet" /> values.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供为 <see cref="DynamicVar" /> 实例关联悬停提示以及读取 <see cref="DynamicVarSet" /> 值的扩展方法。
    ///     </para>
    /// </summary>
    public static class DynamicVarExtensions
    {
        /// <summary>
        ///     <para xml:lang="en">Registers a hover-tip factory for this variable.</para>
        ///     <para xml:lang="zh-CN">为此变量注册悬停提示工厂。</para>
        /// </summary>
        /// <param name="dynamicVar">
        ///     <para xml:lang="en">Dynamic variable to associate with <paramref name="tooltipFactory" />.</para>
        ///     <para xml:lang="zh-CN">要关联 <paramref name="tooltipFactory" /> 的动态变量。</para>
        /// </param>
        /// <param name="tooltipFactory">
        ///     <para xml:lang="en">Factory delegate that builds an <see cref="IHoverTip" /> from the variable.</para>
        ///     <para xml:lang="zh-CN">根据该变量构建 <see cref="IHoverTip" /> 的工厂委托。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The same <paramref name="dynamicVar" /> instance for fluent chaining.</para>
        ///     <para xml:lang="zh-CN">便于链式调用的同一个 <paramref name="dynamicVar" /> 实例。</para>
        /// </returns>
        public static DynamicVar WithTooltip(this DynamicVar dynamicVar, Func<DynamicVar, IHoverTip> tooltipFactory)
        {
            ArgumentNullException.ThrowIfNull(dynamicVar);
            ArgumentNullException.ThrowIfNull(tooltipFactory);
            DynamicVarTooltipRegistry.Set(dynamicVar, tooltipFactory);
            return dynamicVar;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a localized <see cref="HoverTip" /> from localization-table keys, with an optional icon.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         根据本地化表键注册 <see cref="HoverTip" />，并可指定图标。
        ///     </para>
        /// </summary>
        /// <param name="dynamicVar">
        ///     <para xml:lang="en">Dynamic variable to associate with the localized hover tip.</para>
        ///     <para xml:lang="zh-CN">要关联本地化悬停提示的动态变量。</para>
        /// </param>
        /// <param name="titleTable">
        ///     <para xml:lang="en">Localization table containing the hover-tip title entry.</para>
        ///     <para xml:lang="zh-CN">包含悬停提示标题条目的本地化表名。</para>
        /// </param>
        /// <param name="titleKey">
        ///     <para xml:lang="en">Localization key for the hover-tip title.</para>
        ///     <para xml:lang="zh-CN">悬停提示标题的本地化键。</para>
        /// </param>
        /// <param name="descriptionTable">
        ///     <para xml:lang="en">
        ///         Optional localization table for the description; defaults to <paramref name="titleTable" /> when
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的描述所在本地化表名；为 <see langword="null" /> 时默认使用 <paramref name="titleTable" />。
        ///     </para>
        /// </param>
        /// <param name="descriptionKey">
        ///     <para xml:lang="en">
        ///         Optional localization key for the description; when <see langword="null" />, derived by replacing
        ///         <c>.title</c> with <c>.description</c> in <paramref name="titleKey" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的描述本地化键；为 <see langword="null" /> 时将 <paramref name="titleKey" /> 中的
        ///         <c>.title</c> 替换为 <c>.description</c> 得出。
        ///     </para>
        /// </param>
        /// <param name="iconPath">
        ///     <para xml:lang="en">Optional Godot resource path for a <see cref="Texture2D" /> icon displayed in the hover tip.</para>
        ///     <para xml:lang="zh-CN">可选的 Godot 资源路径，用于加载悬停提示中显示的 <see cref="Texture2D" /> 图标。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The same <paramref name="dynamicVar" /> instance for fluent chaining.</para>
        ///     <para xml:lang="zh-CN">便于链式调用的同一个 <paramref name="dynamicVar" /> 实例。</para>
        /// </returns>
        public static DynamicVar WithTooltip(this DynamicVar dynamicVar, string titleTable,
            string titleKey,
            string? descriptionTable = null,
            string? descriptionKey = null,
            string? iconPath = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(titleTable);
            ArgumentException.ThrowIfNullOrWhiteSpace(titleKey);

            var resolvedDescriptionTable = descriptionTable ?? titleTable;
            var resolvedDescriptionKey =
                descriptionKey ?? titleKey.Replace(".title", ".description", StringComparison.Ordinal);

            return dynamicVar.WithTooltip(var =>
            {
                var title = new LocString(titleTable, titleKey);
                var description = new LocString(resolvedDescriptionTable, resolvedDescriptionKey);
                title.Add(var);
                description.Add(var);
                StandardLocStringTokens.AddStandardIconTokens(title);
                StandardLocStringTokens.AddStandardIconTokens(description);

                Texture2D? icon = null;
                if (!string.IsNullOrWhiteSpace(iconPath) && ResourceLoader.Exists(iconPath))
                    icon = ResourceLoader.Load<Texture2D>(iconPath);

                return new HoverTip(title, description, icon);
            });
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a tooltip from the <c>static_hover_tips</c> table using
        ///         <c>{entryPrefix}.title</c> and <c>{entryPrefix}.description</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用 <c>{entryPrefix}.title</c> 和 <c>{entryPrefix}.description</c> 键，从
        ///         <c>static_hover_tips</c> 表注册悬停提示。
        ///     </para>
        /// </summary>
        /// <param name="dynamicVar">
        ///     <para xml:lang="en">Dynamic variable to associate with the shared hover tip.</para>
        ///     <para xml:lang="zh-CN">要关联共享悬停提示的动态变量。</para>
        /// </param>
        /// <param name="entryPrefix">
        ///     <para xml:lang="en">Key prefix in <c>static_hover_tips</c> before <c>.title</c> and <c>.description</c>.</para>
        ///     <para xml:lang="zh-CN"><c>static_hover_tips</c> 表中位于 <c>.title</c> 和 <c>.description</c> 之前的键前缀。</para>
        /// </param>
        /// <param name="iconPath">
        ///     <para xml:lang="en">Optional Godot resource path for a <see cref="Texture2D" /> icon displayed in the hover tip.</para>
        ///     <para xml:lang="zh-CN">可选的 Godot 资源路径，用于加载悬停提示中显示的 <see cref="Texture2D" /> 图标。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The same <paramref name="dynamicVar" /> instance for fluent chaining.</para>
        ///     <para xml:lang="zh-CN">便于链式调用的同一个 <paramref name="dynamicVar" /> 实例。</para>
        /// </returns>
        public static DynamicVar WithSharedTooltip(this DynamicVar dynamicVar, string entryPrefix,
            string? iconPath = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(entryPrefix);
            return dynamicVar.WithTooltip("static_hover_tips", $"{entryPrefix}.title", "static_hover_tips",
                $"{entryPrefix}.description", iconPath);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a hover tip using this variable's registered factory, if any.</para>
        ///     <para xml:lang="zh-CN">使用为此变量注册的工厂创建悬停提示（如果有）。</para>
        /// </summary>
        /// <param name="dynamicVar">
        ///     <para xml:lang="en">Dynamic variable whose registered hover-tip factory should be invoked.</para>
        ///     <para xml:lang="zh-CN">要调用其已注册悬停提示工厂的动态变量。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The created <see cref="IHoverTip" />, or <see langword="null" /> if no factory is registered or the
        ///         factory fails.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建的 <see cref="IHoverTip" />；若未注册工厂或工厂抛出异常则返回 <see langword="null" />。
        ///     </para>
        /// </returns>
        public static IHoverTip? CreateHoverTip(this DynamicVar dynamicVar)
        {
            return DynamicVarTooltipRegistry.Create(dynamicVar);
        }

        /// <summary>
        ///     <para xml:lang="en">Attempts to get a dynamic variable of type <typeparamref name="TVar" />.</para>
        ///     <para xml:lang="zh-CN">尝试获取 <typeparamref name="TVar" /> 类型的动态变量。</para>
        /// </summary>
        /// <typeparam name="TVar">
        ///     <para xml:lang="en">Expected <see cref="DynamicVar" /> subtype.</para>
        ///     <para xml:lang="zh-CN">预期的 <see cref="DynamicVar" /> 子类型。</para>
        /// </typeparam>
        /// <param name="dynamicVars">
        ///     <para xml:lang="en">Dynamic variable set to search.</para>
        ///     <para xml:lang="zh-CN">要查找的动态变量集合。</para>
        /// </param>
        /// <param name="key">
        ///     <para xml:lang="en">Dynamic-variable key to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的动态变量键。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, contains the matching <typeparamref name="TVar" />;
        ///         otherwise, <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         此方法返回 <see langword="true" /> 时输出匹配的 <typeparamref name="TVar" />，否则为
        ///         <see langword="null" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="key" /> exists and has type <typeparamref name="TVar" />;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         存在 <paramref name="key" /> 且其类型为 <typeparamref name="TVar" /> 时为 <see langword="true" />，
        ///         否则为 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TryGet<TVar>(
            this DynamicVarSet dynamicVars,
            string key,
            [MaybeNullWhen(false)] out TVar value)
            where TVar : DynamicVar
        {
            ArgumentNullException.ThrowIfNull(dynamicVars);
            ArgumentException.ThrowIfNullOrWhiteSpace(key);

            if (dynamicVars.TryGetValue(key, out var dynamicVar) && dynamicVar is TVar typed)
            {
                value = typed;
                return true;
            }

            value = null;
            return false;
        }

        /// <summary>
        ///     <para xml:lang="en">Gets a required dynamic variable of type <typeparamref name="TVar" />.</para>
        ///     <para xml:lang="zh-CN">获取必需的 <typeparamref name="TVar" /> 类型动态变量。</para>
        /// </summary>
        /// <typeparam name="TVar">
        ///     <para xml:lang="en">Expected <see cref="DynamicVar" /> subtype.</para>
        ///     <para xml:lang="zh-CN">预期的 <see cref="DynamicVar" /> 子类型。</para>
        /// </typeparam>
        /// <param name="dynamicVars">
        ///     <para xml:lang="en">Dynamic variable set to search.</para>
        ///     <para xml:lang="zh-CN">要查找的动态变量集合。</para>
        /// </param>
        /// <param name="key">
        ///     <para xml:lang="en">Dynamic-variable key to retrieve.</para>
        ///     <para xml:lang="zh-CN">要获取的动态变量键。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The matching <typeparamref name="TVar" /> instance.</para>
        ///     <para xml:lang="zh-CN">匹配的 <typeparamref name="TVar" /> 实例。</para>
        /// </returns>
        /// <exception cref="KeyNotFoundException">
        ///     <para xml:lang="en">
        ///         <paramref name="key" /> is missing from <paramref name="dynamicVars" /> or is not of type
        ///         <typeparamref name="TVar" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="dynamicVars" /> 中不存在 <paramref name="key" />，或其类型不是
        ///         <typeparamref name="TVar" />。
        ///     </para>
        /// </exception>
        public static TVar GetRequired<TVar>(this DynamicVarSet dynamicVars, string key)
            where TVar : DynamicVar
        {
            if (dynamicVars.TryGet<TVar>(key, out var value))
                return value;

            throw new KeyNotFoundException(
                $"Dynamic var '{key}' was missing or was not a {typeof(TVar).Name}.");
        }

        /// <summary>
        ///     <para xml:lang="en">Gets a dynamic variable's integer value, or <paramref name="defaultValue" /> when absent.</para>
        ///     <para xml:lang="zh-CN">获取动态变量的整数值；变量不存在时返回 <paramref name="defaultValue" />。</para>
        /// </summary>
        /// <param name="dynamicVars">
        ///     <para xml:lang="en">Dynamic variable set to search.</para>
        ///     <para xml:lang="zh-CN">要查找的动态变量集合。</para>
        /// </param>
        /// <param name="key">
        ///     <para xml:lang="en">Dynamic-variable key to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的动态变量键。</para>
        /// </param>
        /// <param name="defaultValue">
        ///     <para xml:lang="en">Fallback integer returned when <paramref name="key" /> is absent.</para>
        ///     <para xml:lang="zh-CN">未找到 <paramref name="key" /> 时返回的默认整数值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The variable's <see cref="DynamicVar.IntValue" />, or <paramref name="defaultValue" />.</para>
        ///     <para xml:lang="zh-CN">变量的 <see cref="DynamicVar.IntValue" />，若变量不存在则为 <paramref name="defaultValue" />。</para>
        /// </returns>
        public static int GetIntOrDefault(this DynamicVarSet dynamicVars, string key, int defaultValue = 0)
        {
            ArgumentNullException.ThrowIfNull(dynamicVars);
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            return dynamicVars.TryGetValue(key, out var value) ? value.IntValue : defaultValue;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the base value for <paramref name="key" />, or <paramref name="defaultValue" /> when
        ///         absent.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取 <paramref name="key" /> 的基础值；变量不存在时返回 <paramref name="defaultValue" />。</para>
        /// </summary>
        /// <param name="dynamicVars">
        ///     <para xml:lang="en">Dynamic variable set to search.</para>
        ///     <para xml:lang="zh-CN">要查找的动态变量集合。</para>
        /// </param>
        /// <param name="key">
        ///     <para xml:lang="en">Dynamic-variable key to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的动态变量键。</para>
        /// </param>
        /// <param name="defaultValue">
        ///     <para xml:lang="en">Fallback value returned when <paramref name="key" /> is absent.</para>
        ///     <para xml:lang="zh-CN">未找到 <paramref name="key" /> 时返回的默认值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The variable's <see cref="DynamicVar.BaseValue" />, or <paramref name="defaultValue" />.</para>
        ///     <para xml:lang="zh-CN">变量的 <see cref="DynamicVar.BaseValue" />，若变量不存在则为 <paramref name="defaultValue" />。</para>
        /// </returns>
        public static decimal GetValueOrDefault(this DynamicVarSet dynamicVars, string key, decimal defaultValue = 0m)
        {
            ArgumentNullException.ThrowIfNull(dynamicVars);
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            return dynamicVars.TryGetValue(key, out var value) ? value.BaseValue : defaultValue;
        }

        /// <summary>
        ///     <para xml:lang="en">Returns whether the base value for <paramref name="key" /> is greater than zero.</para>
        ///     <para xml:lang="zh-CN">返回 <paramref name="key" /> 的基础值是否大于零。</para>
        /// </summary>
        /// <param name="dynamicVars">
        ///     <para xml:lang="en">Dynamic variable set to search.</para>
        ///     <para xml:lang="zh-CN">要查找的动态变量集合。</para>
        /// </param>
        /// <param name="key">
        ///     <para xml:lang="en">Dynamic-variable key to check.</para>
        ///     <para xml:lang="zh-CN">要检查的动态变量键。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="key" /> exists with a base value greater than zero;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         存在 <paramref name="key" /> 且其基础值大于零时为 <see langword="true" />，否则为
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool HasPositiveValue(this DynamicVarSet dynamicVars, string key)
        {
            return dynamicVars.GetValueOrDefault(key) > 0m;
        }

        /// <summary>
        ///     <para xml:lang="en">Attempts to compute a RitsuLib computed dynamic variable.</para>
        ///     <para xml:lang="zh-CN">尝试计算 RitsuLib 计算型动态变量。</para>
        /// </summary>
        /// <param name="dynamicVars">
        ///     <para xml:lang="en">Dynamic variable set to search.</para>
        ///     <para xml:lang="zh-CN">要查找的动态变量集合。</para>
        /// </param>
        /// <param name="key">
        ///     <para xml:lang="en">Dynamic-variable key to evaluate.</para>
        ///     <para xml:lang="zh-CN">要计算的动态变量键。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, contains the computed decimal value; otherwise,
        ///         <c>0m</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         此方法返回 <see langword="true" /> 时输出计算得到的小数值，否则为 <c>0m</c>。
        ///     </para>
        /// </param>
        /// <param name="target">
        ///     <para xml:lang="en">Optional target creature passed to <see cref="IComputedDynamicVar.Calculate" />.</para>
        ///     <para xml:lang="zh-CN">传递给 <see cref="IComputedDynamicVar.Calculate" /> 的可选目标生物。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="key" /> exists and implements
        ///         <see cref="IComputedDynamicVar" />; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         存在 <paramref name="key" /> 且其实现 <see cref="IComputedDynamicVar" /> 时为
        ///         <see langword="true" />，否则为 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TryComputeValue(
            this DynamicVarSet dynamicVars,
            string key,
            out decimal value,
            Creature? target = null)
        {
            ArgumentNullException.ThrowIfNull(dynamicVars);
            ArgumentException.ThrowIfNullOrWhiteSpace(key);

            if (dynamicVars.TryGetValue(key, out var dynamicVar) &&
                dynamicVar is IComputedDynamicVar computed)
            {
                value = computed.Calculate(target);
                return true;
            }

            value = 0m;
            return false;
        }

        /// <summary>
        ///     <para xml:lang="en">Computes a required RitsuLib computed dynamic variable.</para>
        ///     <para xml:lang="zh-CN">计算必需的 RitsuLib 计算型动态变量。</para>
        /// </summary>
        /// <param name="dynamicVars">
        ///     <para xml:lang="en">Dynamic variable set to search.</para>
        ///     <para xml:lang="zh-CN">要查找的动态变量集合。</para>
        /// </param>
        /// <param name="key">
        ///     <para xml:lang="en">Dynamic-variable key to evaluate.</para>
        ///     <para xml:lang="zh-CN">要计算的动态变量键。</para>
        /// </param>
        /// <param name="target">
        ///     <para xml:lang="en">Optional target creature passed to <see cref="IComputedDynamicVar.Calculate" />.</para>
        ///     <para xml:lang="zh-CN">传递给 <see cref="IComputedDynamicVar.Calculate" /> 的可选目标生物。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The computed decimal value.</para>
        ///     <para xml:lang="zh-CN">计算得到的小数值。</para>
        /// </returns>
        /// <exception cref="KeyNotFoundException">
        ///     <para xml:lang="en">
        ///         <paramref name="key" /> is missing from <paramref name="dynamicVars" /> or does not implement
        ///         <see cref="IComputedDynamicVar" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="dynamicVars" /> 中不存在 <paramref name="key" />，或其未实现
        ///         <see cref="IComputedDynamicVar" />。
        ///     </para>
        /// </exception>
        public static decimal GetComputedValue(
            this DynamicVarSet dynamicVars,
            string key,
            Creature? target = null)
        {
            if (dynamicVars.TryComputeValue(key, out var value, target))
                return value;

            throw new KeyNotFoundException(
                $"Dynamic var '{key}' was missing or did not implement {nameof(IComputedDynamicVar)}.");
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Computes a computed variable, or reads a regular variable's base value. Returns
        ///         <paramref name="defaultValue" /> when the variable is absent.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         计算计算型变量；对于普通变量则读取基础值。变量不存在时返回 <paramref name="defaultValue" />。
        ///     </para>
        /// </summary>
        /// <param name="dynamicVars">
        ///     <para xml:lang="en">Dynamic variable set to search.</para>
        ///     <para xml:lang="zh-CN">要查找的动态变量集合。</para>
        /// </param>
        /// <param name="key">
        ///     <para xml:lang="en">Dynamic-variable key to evaluate.</para>
        ///     <para xml:lang="zh-CN">要求值的动态变量键。</para>
        /// </param>
        /// <param name="defaultValue">
        ///     <para xml:lang="en">Fallback value returned when <paramref name="key" /> is absent.</para>
        ///     <para xml:lang="zh-CN">未找到 <paramref name="key" /> 时返回的默认值。</para>
        /// </param>
        /// <param name="target">
        ///     <para xml:lang="en">Optional target creature passed when evaluating an <see cref="IComputedDynamicVar" />.</para>
        ///     <para xml:lang="zh-CN">计算 <see cref="IComputedDynamicVar" /> 时传递的可选目标生物。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The computed value for an <see cref="IComputedDynamicVar" />, the <see cref="DynamicVar.BaseValue" />
        ///         for a regular variable, or <paramref name="defaultValue" /> when absent.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <see cref="IComputedDynamicVar" /> 的计算结果、普通变量的 <see cref="DynamicVar.BaseValue" />，或变量不存在时的
        ///         <paramref name="defaultValue" />。
        ///     </para>
        /// </returns>
        public static decimal EvaluateValueOrDefault(
            this DynamicVarSet dynamicVars,
            string key,
            decimal defaultValue = 0m,
            Creature? target = null)
        {
            ArgumentNullException.ThrowIfNull(dynamicVars);
            ArgumentException.ThrowIfNullOrWhiteSpace(key);

            if (!dynamicVars.TryGetValue(key, out var dynamicVar))
                return defaultValue;

            return dynamicVar is IComputedDynamicVar computed
                ? computed.Calculate(target)
                : dynamicVar.BaseValue;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Computes a <see cref="ComputedDynamicVar" /> for <paramref name="target" />. Returns
        ///         <paramref name="defaultValue" /> when the key is absent or the variable has another type.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <paramref name="target" /> 计算 <see cref="ComputedDynamicVar" />。键不存在或变量类型不匹配时
        ///         返回 <paramref name="defaultValue" />。
        ///     </para>
        /// </summary>
        /// <param name="dynamicVars">
        ///     <para xml:lang="en">Dynamic variable set to search.</para>
        ///     <para xml:lang="zh-CN">要查找的动态变量集合。</para>
        /// </param>
        /// <param name="key">
        ///     <para xml:lang="en">Dynamic-variable key to evaluate.</para>
        ///     <para xml:lang="zh-CN">要计算的动态变量键。</para>
        /// </param>
        /// <param name="defaultValue">
        ///     <para xml:lang="en">Fallback value returned when <paramref name="key" /> is missing or has another type.</para>
        ///     <para xml:lang="zh-CN">键不存在或变量类型不匹配时返回的默认值。</para>
        /// </param>
        /// <param name="target">
        ///     <para xml:lang="en">Optional target creature passed to <see cref="ComputedDynamicVar.Calculate(Creature)" />.</para>
        ///     <para xml:lang="zh-CN">传递给 <see cref="ComputedDynamicVar.Calculate(Creature)" /> 的可选目标生物。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The computed decimal value, or <paramref name="defaultValue" />.</para>
        ///     <para xml:lang="zh-CN">计算得到的小数值，或 <paramref name="defaultValue" />。</para>
        /// </returns>
        public static decimal ComputeDynamicValue(this DynamicVarSet dynamicVars, string key, decimal defaultValue = 0m,
            Creature? target = null)
        {
            ArgumentNullException.ThrowIfNull(dynamicVars);
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            return dynamicVars.TryGet<ComputedDynamicVar>(key, out var value)
                ? value.Calculate(target)
                : defaultValue;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Computes a <see cref="ComputedEnergyVar" /> for <paramref name="target" />. Returns
        ///         <paramref name="defaultValue" /> when the key is absent or the variable has another type.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <paramref name="target" /> 计算 <see cref="ComputedEnergyVar" />。键不存在或变量类型不匹配时
        ///         返回 <paramref name="defaultValue" />。
        ///     </para>
        /// </summary>
        /// <param name="dynamicVars">
        ///     <para xml:lang="en">Dynamic variable set to search.</para>
        ///     <para xml:lang="zh-CN">要查找的动态变量集合。</para>
        /// </param>
        /// <param name="key">
        ///     <para xml:lang="en">Dynamic-variable key to evaluate.</para>
        ///     <para xml:lang="zh-CN">要计算的动态变量键。</para>
        /// </param>
        /// <param name="defaultValue">
        ///     <para xml:lang="en">Fallback value returned when <paramref name="key" /> is missing or has another type.</para>
        ///     <para xml:lang="zh-CN">键不存在或变量类型不匹配时返回的默认值。</para>
        /// </param>
        /// <param name="target">
        ///     <para xml:lang="en">Optional target creature passed to <see cref="ComputedEnergyVar.Calculate(Creature)" />.</para>
        ///     <para xml:lang="zh-CN">传递给 <see cref="ComputedEnergyVar.Calculate(Creature)" /> 的可选目标生物。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The computed decimal energy value, or <paramref name="defaultValue" />.</para>
        ///     <para xml:lang="zh-CN">计算得到的能量小数值，或 <paramref name="defaultValue" />。</para>
        /// </returns>
        public static decimal ComputeEnergyValue(this DynamicVarSet dynamicVars, string key, decimal defaultValue = 0m,
            Creature? target = null)
        {
            ArgumentNullException.ThrowIfNull(dynamicVars);
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            return dynamicVars.TryGet<ComputedEnergyVar>(key, out var value)
                ? value.Calculate(target)
                : defaultValue;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Computes a <see cref="ComputedPowerVar{T}" /> for <paramref name="target" />. Returns
        ///         <paramref name="defaultValue" /> when the key is absent or the variable has another type.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <paramref name="target" /> 计算 <see cref="ComputedPowerVar{T}" />。键不存在或变量类型不匹配时
        ///         返回 <paramref name="defaultValue" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Power model type matched by the <see cref="ComputedPowerVar{T}" />.</para>
        ///     <para xml:lang="zh-CN"><see cref="ComputedPowerVar{T}" /> 对应的能力模型类型。</para>
        /// </typeparam>
        /// <param name="dynamicVars">
        ///     <para xml:lang="en">Dynamic variable set to search.</para>
        ///     <para xml:lang="zh-CN">要查找的动态变量集合。</para>
        /// </param>
        /// <param name="key">
        ///     <para xml:lang="en">Dynamic-variable key to evaluate.</para>
        ///     <para xml:lang="zh-CN">要计算的动态变量键。</para>
        /// </param>
        /// <param name="defaultValue">
        ///     <para xml:lang="en">Fallback value returned when <paramref name="key" /> is missing or has another type.</para>
        ///     <para xml:lang="zh-CN">键不存在或变量类型不匹配时返回的默认值。</para>
        /// </param>
        /// <param name="target">
        ///     <para xml:lang="en">Optional target creature passed to <see cref="ComputedPowerVar{T}.Calculate(Creature)" />.</para>
        ///     <para xml:lang="zh-CN">传递给 <see cref="ComputedPowerVar{T}.Calculate(Creature)" /> 的可选目标生物。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The computed decimal power amount, or <paramref name="defaultValue" />.</para>
        ///     <para xml:lang="zh-CN">计算得到的能力层数小数值，或 <paramref name="defaultValue" />。</para>
        /// </returns>
        public static decimal ComputePowerValue<T>(this DynamicVarSet dynamicVars, string key,
            decimal defaultValue = 0m, Creature? target = null) where T : PowerModel
        {
            ArgumentNullException.ThrowIfNull(dynamicVars);
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            return dynamicVars.TryGet<ComputedPowerVar<T>>(key, out var value)
                ? value.Calculate(target)
                : defaultValue;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Computes a <see cref="ComputedStarsVar" /> for <paramref name="target" />. Returns
        ///         <paramref name="defaultValue" /> when the key is absent or the variable has another type.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <paramref name="target" /> 计算 <see cref="ComputedStarsVar" />。键不存在或变量类型不匹配时
        ///         返回 <paramref name="defaultValue" />。
        ///     </para>
        /// </summary>
        /// <param name="dynamicVars">
        ///     <para xml:lang="en">Dynamic variable set to search.</para>
        ///     <para xml:lang="zh-CN">要查找的动态变量集合。</para>
        /// </param>
        /// <param name="key">
        ///     <para xml:lang="en">Dynamic-variable key to evaluate.</para>
        ///     <para xml:lang="zh-CN">要计算的动态变量键。</para>
        /// </param>
        /// <param name="defaultValue">
        ///     <para xml:lang="en">Fallback value returned when <paramref name="key" /> is missing or has another type.</para>
        ///     <para xml:lang="zh-CN">键不存在或变量类型不匹配时返回的默认值。</para>
        /// </param>
        /// <param name="target">
        ///     <para xml:lang="en">Optional target creature passed to <see cref="ComputedStarsVar.Calculate(Creature)" />.</para>
        ///     <para xml:lang="zh-CN">传递给 <see cref="ComputedStarsVar.Calculate(Creature)" /> 的可选目标生物。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The computed decimal star value, or <paramref name="defaultValue" />.</para>
        ///     <para xml:lang="zh-CN">计算得到的辉星小数值，或 <paramref name="defaultValue" />。</para>
        /// </returns>
        public static decimal ComputeStarsValue(this DynamicVarSet dynamicVars, string key, decimal defaultValue = 0m,
            Creature? target = null)
        {
            ArgumentNullException.ThrowIfNull(dynamicVars);
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            return dynamicVars.TryGet<ComputedStarsVar>(key, out var value)
                ? value.Calculate(target)
                : defaultValue;
        }
    }
}

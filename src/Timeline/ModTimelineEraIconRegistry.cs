using MegaCrit.Sts2.Core.Timeline;

namespace STS2RitsuLib.Timeline
{
    /// <summary>
    ///     <para xml:lang="en">Registers timeline-axis icon policies by era.</para>
    ///     <para xml:lang="zh-CN">按历史时期注册时间线坐标轴图标策略。</para>
    /// </summary>
    public static class ModTimelineEraIconRegistry
    {
        private static readonly Lock Sync = new();
        private static readonly Dictionary<long, EraIconRule> RulesByEra = [];

        /// <summary>
        ///     <para xml:lang="en">Configures the icon policy for an <see cref="EpochEra" /> value.</para>
        ///     <para xml:lang="zh-CN">为 <see cref="EpochEra" /> 值配置图标策略。</para>
        /// </summary>
        /// <param name="era">
        ///     <para xml:lang="en">Target <see cref="EpochEra" /> column whose axis icon policy is updated.</para>
        ///     <para xml:lang="zh-CN">要更新坐标轴图标策略的目标 <see cref="EpochEra" /> 列。</para>
        /// </param>
        /// <param name="enabled">
        ///     <para xml:lang="en">
        ///         <see langword="false" /> to force-hide the axis icon; <see langword="true" /> or
        ///         <see langword="null" /> to allow displaying the configured texture or base-game fallback icon.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         设为 <see langword="false" /> 时强制隐藏坐标轴图标；设为 <see langword="true" /> 或
        ///         <see langword="null" /> 时允许显示配置的自定义纹理或原版回退图标。
        ///     </para>
        /// </param>
        /// <param name="texturePath">
        ///     <para xml:lang="en">
        ///         Optional Godot resource path for a custom axis icon texture, or <see langword="null" /> / blank to
        ///         use the default icon resolution.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的自定义坐标轴图标纹理的 Godot 资源路径；为 <see langword="null" /> 或空白时使用默认图标解析。
        ///     </para>
        /// </param>
        public static void Configure(EpochEra era, bool? enabled = null, string? texturePath = null)
        {
            Configure((long)era, enabled, texturePath);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Configures the icon policy for an era's integer value, including custom values absent from the enum.
        ///     </para>
        ///     <para xml:lang="zh-CN">为历史时期的整数值配置图标策略，也支持未在枚举中定义的自定义值。</para>
        /// </summary>
        /// <param name="eraValue">
        ///     <para xml:lang="en">
        ///         Underlying 32-bit signed integer value of the era column, including custom values outside
        ///         <see cref="EpochEra" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         历史时期列对应的 32 位有符号整数值，可包含未在 <see cref="EpochEra" /> 中定义的自定义值。
        ///     </para>
        /// </param>
        /// <param name="enabled">
        ///     <para xml:lang="en">
        ///         <see langword="false" /> to force-hide the axis icon; <see langword="true" /> or
        ///         <see langword="null" /> to allow displaying the configured texture or base-game fallback icon.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         设为 <see langword="false" /> 时强制隐藏坐标轴图标；设为 <see langword="true" /> 或
        ///         <see langword="null" /> 时允许显示配置的自定义纹理或原版回退图标。
        ///     </para>
        /// </param>
        /// <param name="texturePath">
        ///     <para xml:lang="en">
        ///         Optional Godot resource path for a custom axis icon texture, or <see langword="null" /> / blank to
        ///         use the default icon resolution.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的自定义坐标轴图标纹理的 Godot 资源路径；为 <see langword="null" /> 或空白时使用默认图标解析。
        ///     </para>
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en">
        ///         <paramref name="eraValue" /> is outside the 32-bit signed integer range supported by
        ///         <see cref="EpochEra" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="eraValue" /> 超出了 <see cref="EpochEra" /> 支持的 32 位有符号整数范围。
        ///     </para>
        /// </exception>
        public static void Configure(long eraValue, bool? enabled = null, string? texturePath = null)
        {
            ValidateEraValue(eraValue);

            lock (Sync)
            {
                RulesByEra[eraValue] = new(enabled,
                    string.IsNullOrWhiteSpace(texturePath) ? null : texturePath.Trim());
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Clears the icon policy for an <see cref="EpochEra" /> value.</para>
        ///     <para xml:lang="zh-CN">清除 <see cref="EpochEra" /> 值的图标策略。</para>
        /// </summary>
        /// <param name="era">
        ///     <para xml:lang="en">Target <see cref="EpochEra" /> column whose custom icon policy is removed.</para>
        ///     <para xml:lang="zh-CN">要清除自定义图标策略的目标 <see cref="EpochEra" /> 列。</para>
        /// </param>
        public static void Clear(EpochEra era)
        {
            Clear((long)era);
        }

        /// <summary>
        ///     <para xml:lang="en">Clears the icon policy for an era's integer value.</para>
        ///     <para xml:lang="zh-CN">清除历史时期整数值的图标策略。</para>
        /// </summary>
        /// <param name="eraValue">
        ///     <para xml:lang="en">Underlying 32-bit signed integer value of the era column to clear.</para>
        ///     <para xml:lang="zh-CN">要清除策略的历史时期列对应的 32 位有符号整数值。</para>
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en">
        ///         <paramref name="eraValue" /> is outside the 32-bit signed integer range supported by
        ///         <see cref="EpochEra" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="eraValue" /> 超出了 <see cref="EpochEra" /> 支持的 32 位有符号整数范围。
        ///     </para>
        /// </exception>
        public static void Clear(long eraValue)
        {
            ValidateEraValue(eraValue);

            lock (Sync)
            {
                RulesByEra.Remove(eraValue);
            }
        }

        private static void ValidateEraValue(long eraValue)
        {
            if (eraValue is < int.MinValue or > int.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(eraValue),
                    eraValue,
                    $"{nameof(EpochEra)} uses 32-bit integer values.");
        }

        internal static bool TryResolve(EpochEra era, out bool? enabled, out string? texturePath)
        {
            lock (Sync)
            {
                if (!RulesByEra.TryGetValue((long)era, out var rule))
                {
                    enabled = null;
                    texturePath = null;
                    return false;
                }

                enabled = rule.Enabled;
                texturePath = rule.TexturePath;
                return true;
            }
        }

        private readonly record struct EraIconRule(bool? Enabled, string? TexturePath);
    }
}

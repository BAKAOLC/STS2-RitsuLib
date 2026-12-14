using System.Reflection;
using HarmonyLib;
using STS2RitsuLib.Patching.Core;

namespace STS2RitsuLib.Patching.Models
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Describes a patch target resolved at runtime and the Harmony patch methods to apply.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         描述在运行时解析的补丁目标，以及要应用的 Harmony 补丁方法。
    ///     </para>
    /// </summary>
    /// <param name="id">
    ///     <para xml:lang="en">Stable patch ID unique within the owning <see cref="ModPatcher" />, used for logging and unpatching.</para>
    ///     <para xml:lang="zh-CN">在所属 <see cref="ModPatcher" /> 内唯一的稳定补丁 ID，用于日志记录和移除补丁。</para>
    /// </param>
    /// <param name="originalMethod">
    ///     <para xml:lang="en">Target method resolved at runtime to patch.</para>
    ///     <para xml:lang="zh-CN">在运行时解析得到并要应用补丁的目标方法。</para>
    /// </param>
    /// <param name="prefix">
    ///     <para xml:lang="en">Optional Harmony prefix method, or <see langword="null" />.</para>
    ///     <para xml:lang="zh-CN">可选的 Harmony 前置补丁方法；不指定时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="postfix">
    ///     <para xml:lang="en">Optional Harmony postfix method, or <see langword="null" />.</para>
    ///     <para xml:lang="zh-CN">可选的 Harmony 后置补丁方法；不指定时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="transpiler">
    ///     <para xml:lang="en">Optional Harmony IL transpiler method, or <see langword="null" />.</para>
    ///     <para xml:lang="zh-CN">可选的 Harmony IL 指令转换器方法；不指定时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="finalizer">
    ///     <para xml:lang="en">Optional Harmony finalizer method, or <see langword="null" />.</para>
    ///     <para xml:lang="zh-CN">可选的 Harmony 终结器方法；不指定时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="isCritical">
    ///     <para xml:lang="en">Whether failure to apply this patch is treated as a critical failure. Defaults to <see langword="true" />.</para>
    ///     <para xml:lang="zh-CN">补丁应用失败是否视为严重错误。默认值为 <see langword="true" />。</para>
    /// </param>
    /// <param name="description">
    ///     <para xml:lang="en">Optional log-friendly description; defaults to <c>Patch Type.Method</c> when <see langword="null" /> or whitespace.</para>
    ///     <para xml:lang="zh-CN">可选的便于写入日志的描述；为 <see langword="null" /> 或空白时默认使用 <c>Patch Type.Method</c>。</para>
    /// </param>
    public sealed class DynamicPatchInfo(
        string id,
        MethodBase originalMethod,
        HarmonyMethod? prefix = null,
        HarmonyMethod? postfix = null,
        HarmonyMethod? transpiler = null,
        HarmonyMethod? finalizer = null,
        bool isCritical = true,
        string? description = null)
    {
        private Func<IDisposable>? _lifetimeLeaseFactory;

        /// <summary>
        ///     <para xml:lang="en">Gets the stable patch ID, unique within the owning <see cref="ModPatcher" />.</para>
        ///     <para xml:lang="zh-CN">获取在所属 <see cref="ModPatcher" /> 内唯一的稳定补丁 ID。</para>
        /// </summary>
        public string Id { get; } = id;

        /// <summary>
        ///     <para xml:lang="en">Gets the target <see cref="MethodBase" /> patched by this entry.</para>
        ///     <para xml:lang="zh-CN">获取此补丁条目所作用的目标 <see cref="MethodBase" />。</para>
        /// </summary>
        public MethodBase OriginalMethod { get; } = originalMethod;

        /// <summary>
        ///     <para xml:lang="en">Gets the Harmony prefix method, or <see langword="null" /> if none is configured.</para>
        ///     <para xml:lang="zh-CN">获取 Harmony 前置补丁方法；未配置时为 <see langword="null" />。</para>
        /// </summary>
        public HarmonyMethod? Prefix { get; } = prefix;

        /// <summary>
        ///     <para xml:lang="en">Gets the Harmony postfix method, or <see langword="null" /> if none is configured.</para>
        ///     <para xml:lang="zh-CN">获取 Harmony 后置补丁方法；未配置时为 <see langword="null" />。</para>
        /// </summary>
        public HarmonyMethod? Postfix { get; } = postfix;

        /// <summary>
        ///     <para xml:lang="en">Gets the Harmony IL transpiler method, or <see langword="null" /> if none is configured.</para>
        ///     <para xml:lang="zh-CN">获取 Harmony IL 指令转换器方法；未配置时为 <see langword="null" />。</para>
        /// </summary>
        public HarmonyMethod? Transpiler { get; } = transpiler;

        /// <summary>
        ///     <para xml:lang="en">Gets the Harmony finalizer method, or <see langword="null" /> if none is configured.</para>
        ///     <para xml:lang="zh-CN">获取 Harmony 终结器方法；未配置时为 <see langword="null" />。</para>
        /// </summary>
        public HarmonyMethod? Finalizer { get; } = finalizer;

        /// <summary>
        ///     <para xml:lang="en">Gets whether failure to apply this patch is critical.</para>
        ///     <para xml:lang="zh-CN">获取补丁应用失败是否属于严重错误。</para>
        /// </summary>
        public bool IsCritical { get; } = isCritical;

        /// <summary>
        ///     <para xml:lang="en">Gets a log-friendly description of the patch.</para>
        ///     <para xml:lang="zh-CN">获取适合写入日志的补丁描述。</para>
        /// </summary>
        public string Description { get; } = string.IsNullOrWhiteSpace(description)
            ? $"Patch {originalMethod.DeclaringType?.Name}.{originalMethod.Name}"
            : description;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets whether at least one Harmony patch method (<see cref="Prefix" />, <see cref="Postfix" />,
        ///         <see cref="Transpiler" />, or <see cref="Finalizer" />) is specified.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取是否至少指定了一个 Harmony 补丁方法（<see cref="Prefix" />、<see cref="Postfix" />、
        ///         <see cref="Transpiler" /> 或 <see cref="Finalizer" />）。
        ///     </para>
        /// </summary>
        public bool HasPatchMethods => Prefix != null || Postfix != null || Transpiler != null || Finalizer != null;

        internal IDisposable? AcquireLifetimeLease()
        {
            return _lifetimeLeaseFactory?.Invoke();
        }

        internal void SetLifetimeLeaseFactory(Func<IDisposable> lifetimeLeaseFactory)
        {
            ArgumentNullException.ThrowIfNull(lifetimeLeaseFactory);
            if (_lifetimeLeaseFactory != null)
                throw new InvalidOperationException("A dynamic patch lifetime is already attached.");

            _lifetimeLeaseFactory = lifetimeLeaseFactory;
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return $"{Id}: {OriginalMethod.DeclaringType?.Name}.{OriginalMethod.Name}";
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Resolves <paramref name="target" /> as <see cref="ModPatcher" /> resolves a
        ///         <see cref="ModPatchInfo" />, then creates a dynamic patch.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         按照 <see cref="ModPatcher" /> 解析 <see cref="ModPatchInfo" /> 的方式解析
        ///         <paramref name="target" />，然后创建动态补丁。
        ///     </para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">Stable patch ID unique within the owning <see cref="ModPatcher" />.</para>
        ///     <para xml:lang="zh-CN">在所属 <see cref="ModPatcher" /> 内唯一的稳定补丁 ID。</para>
        /// </param>
        /// <param name="target">
        ///     <para xml:lang="en">Target descriptor to resolve into a concrete <see cref="MethodBase" />.</para>
        ///     <para xml:lang="zh-CN">要解析为具体 <see cref="MethodBase" /> 的目标描述符。</para>
        /// </param>
        /// <param name="prefix">
        ///     <para xml:lang="en">Optional Harmony prefix method, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 前置补丁方法；不指定时为 <see langword="null" />。</para>
        /// </param>
        /// <param name="postfix">
        ///     <para xml:lang="en">Optional Harmony postfix method, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 后置补丁方法；不指定时为 <see langword="null" />。</para>
        /// </param>
        /// <param name="transpiler">
        ///     <para xml:lang="en">Optional Harmony IL transpiler method, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony IL 指令转换器方法；不指定时为 <see langword="null" />。</para>
        /// </param>
        /// <param name="finalizer">
        ///     <para xml:lang="en">Optional Harmony finalizer method, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 终结器方法；不指定时为 <see langword="null" />。</para>
        /// </param>
        /// <param name="isCritical">
        ///     <para xml:lang="en">Whether failure to apply this patch is treated as a critical failure. Defaults to <see langword="true" />.</para>
        ///     <para xml:lang="zh-CN">补丁应用失败是否视为严重错误。默认值为 <see langword="true" />。</para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">Optional log-friendly description; defaults to <c>Patch Type.Method</c> when <see langword="null" /> or whitespace.</para>
        ///     <para xml:lang="zh-CN">可选的便于写入日志的描述；为 <see langword="null" /> 或空白时默认使用 <c>Patch Type.Method</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <see cref="DynamicPatchInfo" /> targeting the resolved method.</para>
        ///     <para xml:lang="zh-CN">指向已解析方法的 <see cref="DynamicPatchInfo" />。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="target" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="target" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        /// <exception cref="MissingMethodException">
        ///     <para xml:lang="en">Thrown when <paramref name="target" /> cannot be resolved to a concrete method.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="target" /> 无法解析为具体方法时抛出。</para>
        /// </exception>
        public static DynamicPatchInfo FromModPatchTarget(
            string id,
            ModPatchTarget target,
            HarmonyMethod? prefix = null,
            HarmonyMethod? postfix = null,
            HarmonyMethod? transpiler = null,
            HarmonyMethod? finalizer = null,
            bool isCritical = true,
            string? description = null)
        {
            ArgumentNullException.ThrowIfNull(target);

            var originalMethod = PatchTargetMethodResolver.ResolveRequired(target);
            return new(
                id,
                originalMethod,
                prefix,
                postfix,
                transpiler,
                finalizer,
                isCritical,
                description);
        }
    }
}

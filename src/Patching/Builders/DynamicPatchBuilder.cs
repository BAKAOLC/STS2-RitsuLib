using System.Reflection;
using HarmonyLib;
using STS2RitsuLib.Patching.Core;
using STS2RitsuLib.Patching.Models;

namespace STS2RitsuLib.Patching.Builders
{
    /// <summary>
    ///     <para xml:lang="en">Provides a fluent builder for Harmony patches whose targets are resolved at runtime.</para>
    ///     <para xml:lang="zh-CN">提供流式构建器，用于创建在运行时解析目标的 Harmony 补丁。</para>
    /// </summary>
    /// <param name="idPrefix">
    ///     <para xml:lang="en">Prefix used for generated patch IDs when an overload receives no <c>patchId</c>.</para>
    ///     <para xml:lang="zh-CN">重载未收到 <c>patchId</c> 时，用于生成补丁 ID 的前缀。</para>
    /// </param>
    public sealed class DynamicPatchBuilder(string idPrefix)
    {
        private readonly List<DynamicPatchInfo> _patches = [];
        private int _counter;

        /// <summary>
        ///     <para xml:lang="en">Prefix used for auto-generated patch IDs when no explicit ID is supplied.</para>
        ///     <para xml:lang="zh-CN">未显式指定补丁 ID 时用于自动生成补丁 ID 的前缀。</para>
        /// </summary>
        public string IdPrefix { get; } = idPrefix;

        /// <summary>
        ///     <para xml:lang="en">Patches accumulated by this builder. They are not applied automatically.</para>
        ///     <para xml:lang="zh-CN">此构建器已收集的补丁定义；这些补丁不会自动应用。</para>
        /// </summary>
        public IReadOnlyList<DynamicPatchInfo> Patches => _patches;

        /// <summary>
        ///     <para xml:lang="en">Adds a patch for <paramref name="originalMethod" />.</para>
        ///     <para xml:lang="zh-CN">添加以 <paramref name="originalMethod" /> 为目标的补丁。</para>
        /// </summary>
        /// <param name="originalMethod">
        ///     <para xml:lang="en">Resolved target method or constructor to patch.</para>
        ///     <para xml:lang="zh-CN">已解析的目标方法或构造函数。</para>
        /// </param>
        /// <param name="prefix">
        ///     <para xml:lang="en">Optional Harmony prefix method.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 前置补丁方法。</para>
        /// </param>
        /// <param name="postfix">
        ///     <para xml:lang="en">Optional Harmony postfix method.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 后置补丁方法。</para>
        /// </param>
        /// <param name="transpiler">
        ///     <para xml:lang="en">Optional Harmony IL transpiler method.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 指令转换器方法。</para>
        /// </param>
        /// <param name="finalizer">
        ///     <para xml:lang="en">Optional Harmony finalizer method.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 终结器方法。</para>
        /// </param>
        /// <param name="isCritical">
        ///     <para xml:lang="en">Whether failure to apply this patch should be treated as critical.</para>
        ///     <para xml:lang="zh-CN">应用此补丁失败时是否视为严重错误。</para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">Optional human-readable description used in diagnostics and logs.</para>
        ///     <para xml:lang="zh-CN">可选的易读描述，用于诊断和日志输出。</para>
        /// </param>
        /// <param name="patchId">
        ///     <para xml:lang="en">
        ///         Explicit unique patch ID, or <see langword="null" /> to generate one from <see cref="IdPrefix" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         显式指定的唯一补丁 ID；为 <see langword="null" /> 时基于 <see cref="IdPrefix" /> 自动生成。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for fluent chaining.</para>
        ///     <para xml:lang="zh-CN">当前构建器实例，便于链式调用。</para>
        /// </returns>
        public DynamicPatchBuilder Add(
            MethodBase originalMethod,
            HarmonyMethod? prefix = null,
            HarmonyMethod? postfix = null,
            HarmonyMethod? transpiler = null,
            HarmonyMethod? finalizer = null,
            bool isCritical = true,
            string? description = null,
            string? patchId = null)
        {
            ArgumentNullException.ThrowIfNull(originalMethod);

            var resolvedPatchId = patchId ??
                                  $"{IdPrefix}_{++_counter:D3}_{originalMethod.DeclaringType?.Name}_{originalMethod.Name}";
            _patches.Add(new(
                resolvedPatchId,
                originalMethod,
                prefix,
                postfix,
                transpiler,
                finalizer,
                isCritical,
                description));

            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves <paramref name="target" /> and adds a patch for the resulting method.</para>
        ///     <para xml:lang="zh-CN">解析 <paramref name="target" />，并为解析得到的方法添加补丁。</para>
        /// </summary>
        /// <param name="target">
        ///     <para xml:lang="en">Required patch target specification to resolve.</para>
        ///     <para xml:lang="zh-CN">要解析的必需补丁目标描述符。</para>
        /// </param>
        /// <param name="prefix">
        ///     <para xml:lang="en">Optional Harmony prefix method.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 前置补丁方法。</para>
        /// </param>
        /// <param name="postfix">
        ///     <para xml:lang="en">Optional Harmony postfix method.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 后置补丁方法。</para>
        /// </param>
        /// <param name="transpiler">
        ///     <para xml:lang="en">Optional Harmony IL transpiler method.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 指令转换器方法。</para>
        /// </param>
        /// <param name="finalizer">
        ///     <para xml:lang="en">Optional Harmony finalizer method.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 终结器方法。</para>
        /// </param>
        /// <param name="isCritical">
        ///     <para xml:lang="en">Whether failure to apply this patch should be treated as critical.</para>
        ///     <para xml:lang="zh-CN">应用此补丁失败时是否视为严重错误。</para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">Optional human-readable description; defaults to a description of <paramref name="target" />.</para>
        ///     <para xml:lang="zh-CN">可选的易读描述；未提供时默认使用 <paramref name="target" /> 生成描述。</para>
        /// </param>
        /// <param name="patchId">
        ///     <para xml:lang="en">
        ///         Explicit unique patch ID, or <see langword="null" /> to generate one from <see cref="IdPrefix" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         显式指定的唯一补丁 ID；为 <see langword="null" /> 时基于 <see cref="IdPrefix" /> 自动生成。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for fluent chaining.</para>
        ///     <para xml:lang="zh-CN">当前构建器实例，便于链式调用。</para>
        /// </returns>
        public DynamicPatchBuilder Add(
            ModPatchTarget target,
            HarmonyMethod? prefix = null,
            HarmonyMethod? postfix = null,
            HarmonyMethod? transpiler = null,
            HarmonyMethod? finalizer = null,
            bool isCritical = true,
            string? description = null,
            string? patchId = null)
        {
            ArgumentNullException.ThrowIfNull(target);

            var originalMethod = PatchTargetMethodResolver.ResolveRequired(target);
            var resolvedPatchId = patchId ??
                                  $"{IdPrefix}_{++_counter:D3}_{target.TargetType.Name}_{target.MethodName}";
            _patches.Add(new(
                resolvedPatchId,
                originalMethod,
                prefix,
                postfix,
                transpiler,
                finalizer,
                isCritical,
                description ?? $"Patch {target}"));

            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves a property getter on <paramref name="targetType" /> and adds a patch for it.</para>
        ///     <para xml:lang="zh-CN">解析 <paramref name="targetType" /> 上的属性 getter，并为其添加补丁。</para>
        /// </summary>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type (or derived type) declaring the target property.</para>
        ///     <para xml:lang="zh-CN">声明目标属性的类型或其派生类型。</para>
        /// </param>
        /// <param name="propertyName">
        ///     <para xml:lang="en">Name of the property whose non-abstract getter is resolved.</para>
        ///     <para xml:lang="zh-CN">要解析其非抽象 getter 的属性名称。</para>
        /// </param>
        /// <param name="prefix">
        ///     <para xml:lang="en">Optional Harmony prefix method.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 前置补丁方法。</para>
        /// </param>
        /// <param name="postfix">
        ///     <para xml:lang="en">Optional Harmony postfix method.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 后置补丁方法。</para>
        /// </param>
        /// <param name="transpiler">
        ///     <para xml:lang="en">Optional Harmony IL transpiler method.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 指令转换器方法。</para>
        /// </param>
        /// <param name="finalizer">
        ///     <para xml:lang="en">Optional Harmony finalizer method.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 终结器方法。</para>
        /// </param>
        /// <param name="isCritical">
        ///     <para xml:lang="en">Whether failure to apply this patch should be treated as critical.</para>
        ///     <para xml:lang="zh-CN">应用此补丁失败时是否视为严重错误。</para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">Optional human-readable description; defaults to the property getter name.</para>
        ///     <para xml:lang="zh-CN">可选的易读描述；未提供时默认使用该属性 getter 名称。</para>
        /// </param>
        /// <param name="patchId">
        ///     <para xml:lang="en">
        ///         Explicit unique patch ID, or <see langword="null" /> to generate one from <see cref="IdPrefix" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         显式指定的唯一补丁 ID；为 <see langword="null" /> 时基于 <see cref="IdPrefix" /> 自动生成。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for fluent chaining.</para>
        ///     <para xml:lang="zh-CN">当前构建器实例，便于链式调用。</para>
        /// </returns>
        /// <exception cref="MissingMethodException">
        ///     <para xml:lang="en">
        ///         No non-abstract getter for <paramref name="propertyName" /> was found on
        ///         <paramref name="targetType" /> or its base types.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在 <paramref name="targetType" /> 及其基类中未找到 <paramref name="propertyName" /> 的非抽象 getter。
        ///     </para>
        /// </exception>
        public DynamicPatchBuilder AddPropertyGetter(
            Type targetType,
            string propertyName,
            HarmonyMethod? prefix = null,
            HarmonyMethod? postfix = null,
            HarmonyMethod? transpiler = null,
            HarmonyMethod? finalizer = null,
            bool isCritical = true,
            string? description = null,
            string? patchId = null)
        {
            ArgumentNullException.ThrowIfNull(targetType);
            ArgumentException.ThrowIfNullOrWhiteSpace(propertyName);

            var getter = FindDeclaredPropertyGetter(targetType, propertyName)
                         ?? throw new MissingMethodException(targetType.FullName, $"get_{propertyName}");

            return Add(
                getter,
                prefix,
                postfix,
                transpiler,
                finalizer,
                isCritical,
                description ?? $"Patch property getter {targetType.Name}.{propertyName}",
                patchId);
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves a normal method on <paramref name="targetType" /> and adds a patch for it.</para>
        ///     <para xml:lang="zh-CN">解析 <paramref name="targetType" /> 上的普通方法，并为其添加补丁。</para>
        /// </summary>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type declaring the target method.</para>
        ///     <para xml:lang="zh-CN">声明目标方法的类型。</para>
        /// </param>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the target method.</para>
        ///     <para xml:lang="zh-CN">目标方法的名称。</para>
        /// </param>
        /// <param name="parameterTypes">
        ///     <para xml:lang="en">Optional overload parameter types, or <see langword="null" /> for name-only lookup.</para>
        ///     <para xml:lang="zh-CN">可选的重载参数类型列表；为 <see langword="null" /> 时仅按名称查找。</para>
        /// </param>
        /// <param name="prefix">
        ///     <para xml:lang="en">Optional Harmony prefix method.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 前置补丁方法。</para>
        /// </param>
        /// <param name="postfix">
        ///     <para xml:lang="en">Optional Harmony postfix method.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 后置补丁方法。</para>
        /// </param>
        /// <param name="transpiler">
        ///     <para xml:lang="en">Optional Harmony IL transpiler method.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 指令转换器方法。</para>
        /// </param>
        /// <param name="finalizer">
        ///     <para xml:lang="en">Optional Harmony finalizer method.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 终结器方法。</para>
        /// </param>
        /// <param name="isCritical">
        ///     <para xml:lang="en">Whether failure to apply this patch should be treated as critical.</para>
        ///     <para xml:lang="zh-CN">应用此补丁失败时是否视为严重错误。</para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">Optional human-readable description; defaults to the target method name.</para>
        ///     <para xml:lang="zh-CN">可选的易读描述；未提供时默认使用目标方法名称。</para>
        /// </param>
        /// <param name="patchId">
        ///     <para xml:lang="en">
        ///         Explicit unique patch ID, or <see langword="null" /> to generate one from <see cref="IdPrefix" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         显式指定的唯一补丁 ID；为 <see langword="null" /> 时基于 <see cref="IdPrefix" /> 自动生成。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for fluent chaining.</para>
        ///     <para xml:lang="zh-CN">当前构建器实例，便于链式调用。</para>
        /// </returns>
        /// <exception cref="MissingMethodException">
        ///     <para xml:lang="en">The specified method could not be resolved on <paramref name="targetType" />.</para>
        ///     <para xml:lang="zh-CN">无法在 <paramref name="targetType" /> 上解析指定方法。</para>
        /// </exception>
        public DynamicPatchBuilder AddMethod(
            Type targetType,
            string methodName,
            Type[]? parameterTypes = null,
            HarmonyMethod? prefix = null,
            HarmonyMethod? postfix = null,
            HarmonyMethod? transpiler = null,
            HarmonyMethod? finalizer = null,
            bool isCritical = true,
            string? description = null,
            string? patchId = null)
        {
            return AddMethod(
                targetType,
                methodName,
                parameterTypes,
                prefix,
                postfix,
                transpiler,
                finalizer,
                isCritical,
                description,
                patchId,
                MethodType.Normal);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Resolves a method on <paramref name="targetType" /> using <paramref name="parameterTypes" /> and
        ///         <paramref name="harmonyMethodType" />, then adds a patch for it.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用 <paramref name="parameterTypes" /> 和 <paramref name="harmonyMethodType" /> 解析
        ///         <paramref name="targetType" /> 上的方法，并为其添加补丁。
        ///     </para>
        /// </summary>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type declaring the target method.</para>
        ///     <para xml:lang="zh-CN">声明目标方法的类型。</para>
        /// </param>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the target method or member.</para>
        ///     <para xml:lang="zh-CN">目标方法或成员的名称。</para>
        /// </param>
        /// <param name="parameterTypes">
        ///     <para xml:lang="en">Optional overload parameter types, or <see langword="null" /> for name-only lookup.</para>
        ///     <para xml:lang="zh-CN">可选的重载参数类型列表；为 <see langword="null" /> 时仅按名称查找。</para>
        /// </param>
        /// <param name="prefix">
        ///     <para xml:lang="en">Optional Harmony prefix method.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 前置补丁方法。</para>
        /// </param>
        /// <param name="postfix">
        ///     <para xml:lang="en">Optional Harmony postfix method.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 后置补丁方法。</para>
        /// </param>
        /// <param name="transpiler">
        ///     <para xml:lang="en">Optional Harmony IL transpiler method.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 指令转换器方法。</para>
        /// </param>
        /// <param name="finalizer">
        ///     <para xml:lang="en">Optional Harmony finalizer method.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 终结器方法。</para>
        /// </param>
        /// <param name="isCritical">
        ///     <para xml:lang="en">Whether failure to apply this patch should be treated as critical.</para>
        ///     <para xml:lang="zh-CN">应用此补丁失败时是否视为严重错误。</para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">Optional human-readable description; defaults to the target method name.</para>
        ///     <para xml:lang="zh-CN">可选的易读描述；未提供时默认使用目标方法名称。</para>
        /// </param>
        /// <param name="patchId">
        ///     <para xml:lang="en">
        ///         Explicit unique patch ID, or <see langword="null" /> to generate one from <see cref="IdPrefix" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         显式指定的唯一补丁 ID；为 <see langword="null" /> 时基于 <see cref="IdPrefix" /> 自动生成。
        ///     </para>
        /// </param>
        /// <param name="harmonyMethodType">
        ///     <para xml:lang="en">Harmony <see cref="MethodType" /> describing how <paramref name="methodName" /> is resolved.</para>
        ///     <para xml:lang="zh-CN">指示如何解析 <paramref name="methodName" /> 的 Harmony <see cref="MethodType" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for fluent chaining.</para>
        ///     <para xml:lang="zh-CN">当前构建器实例，便于链式调用。</para>
        /// </returns>
        /// <exception cref="MissingMethodException">
        ///     <para xml:lang="en">The specified method could not be resolved on <paramref name="targetType" />.</para>
        ///     <para xml:lang="zh-CN">无法在 <paramref name="targetType" /> 上解析指定方法。</para>
        /// </exception>
        public DynamicPatchBuilder AddMethod(
            Type targetType,
            string methodName,
            Type[]? parameterTypes,
            HarmonyMethod? prefix,
            HarmonyMethod? postfix,
            HarmonyMethod? transpiler,
            HarmonyMethod? finalizer,
            bool isCritical,
            string? description,
            string? patchId,
            MethodType harmonyMethodType)
        {
            ArgumentNullException.ThrowIfNull(targetType);
            ArgumentException.ThrowIfNullOrWhiteSpace(methodName);

            var method = PatchTargetMethodResolver.Resolve(targetType, methodName, parameterTypes, harmonyMethodType);
            if (method == null)
                throw new MissingMethodException(targetType.FullName, $"{methodName} ({harmonyMethodType})");

            return Add(
                method,
                prefix,
                postfix,
                transpiler,
                finalizer,
                isCritical,
                description ?? $"Patch method {targetType.Name}.{methodName}",
                patchId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Attempts to resolve and add a method patch. Returns <see langword="false" /> without modifying the builder
        ///         when the target type is <see langword="null" /> or the method cannot be resolved.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尝试解析并添加方法补丁。目标类型为 <see langword="null" /> 或无法解析方法时返回
        ///         <see langword="false" />，且不修改构建器。
        ///     </para>
        /// </summary>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type declaring the target method, or <see langword="null" /> if unavailable.</para>
        ///     <para xml:lang="zh-CN">声明目标方法的类型；类型不可用时可为 <see langword="null" />。</para>
        /// </param>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the target method or member.</para>
        ///     <para xml:lang="zh-CN">目标方法或成员的名称。</para>
        /// </param>
        /// <param name="parameterTypes">
        ///     <para xml:lang="en">Optional overload parameter types, or <see langword="null" /> for name-only lookup.</para>
        ///     <para xml:lang="zh-CN">可选的重载参数类型列表；为 <see langword="null" /> 时仅按名称查找。</para>
        /// </param>
        /// <param name="prefix">
        ///     <para xml:lang="en">Optional Harmony prefix method.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 前置补丁方法。</para>
        /// </param>
        /// <param name="postfix">
        ///     <para xml:lang="en">Optional Harmony postfix method.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 后置补丁方法。</para>
        /// </param>
        /// <param name="transpiler">
        ///     <para xml:lang="en">Optional Harmony IL transpiler method.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 指令转换器方法。</para>
        /// </param>
        /// <param name="finalizer">
        ///     <para xml:lang="en">Optional Harmony finalizer method.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 终结器方法。</para>
        /// </param>
        /// <param name="isCritical">
        ///     <para xml:lang="en">Whether failure to apply this patch should be treated as critical.</para>
        ///     <para xml:lang="zh-CN">应用此补丁失败时是否视为严重错误。</para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">Optional human-readable description; defaults to the target method name.</para>
        ///     <para xml:lang="zh-CN">可选的易读描述；未提供时默认使用目标方法名称。</para>
        /// </param>
        /// <param name="patchId">
        ///     <para xml:lang="en">
        ///         Explicit unique patch ID, or <see langword="null" /> to generate one from <see cref="IdPrefix" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         显式指定的唯一补丁 ID；为 <see langword="null" /> 时基于 <see cref="IdPrefix" /> 自动生成。
        ///     </para>
        /// </param>
        /// <param name="harmonyMethodType">
        ///     <para xml:lang="en">Harmony <see cref="MethodType" /> describing how <paramref name="methodName" /> is resolved.</para>
        ///     <para xml:lang="zh-CN">指示如何解析 <paramref name="methodName" /> 的 Harmony <see cref="MethodType" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the method was resolved and added to the builder; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         成功解析目标方法并添加到构建器时为 <see langword="true" />；否则为 <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool TryAddMethod(
            Type? targetType,
            string methodName,
            Type[]? parameterTypes = null,
            HarmonyMethod? prefix = null,
            HarmonyMethod? postfix = null,
            HarmonyMethod? transpiler = null,
            HarmonyMethod? finalizer = null,
            bool isCritical = false,
            string? description = null,
            string? patchId = null,
            MethodType harmonyMethodType = MethodType.Normal)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(methodName);

            if (targetType == null)
                return false;

            var method = PatchTargetMethodResolver.Resolve(targetType, methodName, parameterTypes, harmonyMethodType);
            if (method == null)
                return false;

            Add(
                method,
                prefix,
                postfix,
                transpiler,
                finalizer,
                isCritical,
                description ?? $"Patch method {targetType.Name}.{methodName}",
                patchId);
            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Resolves <paramref name="targetTypeName" /> with <see cref="AccessTools.TypeByName" /> and attempts to
        ///         add a method patch. Returns <see langword="false" /> when the type or method cannot be resolved.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用 <see cref="AccessTools.TypeByName" /> 解析 <paramref name="targetTypeName" /> 并尝试添加方法补丁。
        ///         无法解析类型或方法时返回 <see langword="false" />。
        ///     </para>
        /// </summary>
        /// <param name="targetTypeName">
        ///     <para xml:lang="en">Full or assembly-qualified name of the target type resolved via <see cref="AccessTools.TypeByName" />.</para>
        ///     <para xml:lang="zh-CN">通过 <see cref="AccessTools.TypeByName" /> 解析的目标类型全名或程序集限定名。</para>
        /// </param>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the target method or member.</para>
        ///     <para xml:lang="zh-CN">目标方法或成员的名称。</para>
        /// </param>
        /// <param name="parameterTypes">
        ///     <para xml:lang="en">Optional overload parameter types, or <see langword="null" /> for name-only lookup.</para>
        ///     <para xml:lang="zh-CN">可选的重载参数类型列表；为 <see langword="null" /> 时仅按名称查找。</para>
        /// </param>
        /// <param name="prefix">
        ///     <para xml:lang="en">Optional Harmony prefix method.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 前置补丁方法。</para>
        /// </param>
        /// <param name="postfix">
        ///     <para xml:lang="en">Optional Harmony postfix method.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 后置补丁方法。</para>
        /// </param>
        /// <param name="transpiler">
        ///     <para xml:lang="en">Optional Harmony IL transpiler method.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 指令转换器方法。</para>
        /// </param>
        /// <param name="finalizer">
        ///     <para xml:lang="en">Optional Harmony finalizer method.</para>
        ///     <para xml:lang="zh-CN">可选的 Harmony 终结器方法。</para>
        /// </param>
        /// <param name="isCritical">
        ///     <para xml:lang="en">Whether failure to apply this patch should be treated as critical.</para>
        ///     <para xml:lang="zh-CN">应用此补丁失败时是否视为严重错误。</para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">Optional human-readable description; defaults to the target method name.</para>
        ///     <para xml:lang="zh-CN">可选的易读描述；未提供时默认使用目标方法名称。</para>
        /// </param>
        /// <param name="patchId">
        ///     <para xml:lang="en">
        ///         Explicit unique patch ID, or <see langword="null" /> to generate one from <see cref="IdPrefix" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         显式指定的唯一补丁 ID；为 <see langword="null" /> 时基于 <see cref="IdPrefix" /> 自动生成。
        ///     </para>
        /// </param>
        /// <param name="harmonyMethodType">
        ///     <para xml:lang="en">Harmony <see cref="MethodType" /> describing how <paramref name="methodName" /> is resolved.</para>
        ///     <para xml:lang="zh-CN">指示如何解析 <paramref name="methodName" /> 的 Harmony <see cref="MethodType" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the type and method were resolved and added to the builder; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         成功解析目标类型及方法并添加到构建器时为 <see langword="true" />；否则为 <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool TryAddMethodByName(
            string targetTypeName,
            string methodName,
            Type[]? parameterTypes = null,
            HarmonyMethod? prefix = null,
            HarmonyMethod? postfix = null,
            HarmonyMethod? transpiler = null,
            HarmonyMethod? finalizer = null,
            bool isCritical = false,
            string? description = null,
            string? patchId = null,
            MethodType harmonyMethodType = MethodType.Normal)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(targetTypeName);

            return TryAddMethod(
                AccessTools.TypeByName(targetTypeName),
                methodName,
                parameterTypes,
                prefix,
                postfix,
                transpiler,
                finalizer,
                isCritical,
                description,
                patchId,
                harmonyMethodType);
        }

        /// <summary>
        ///     <para xml:lang="en">Wraps a static patch method on <paramref name="patchType" /> in a <see cref="HarmonyMethod" />.</para>
        ///     <para xml:lang="zh-CN">将 <paramref name="patchType" /> 上的静态补丁方法包装为 <see cref="HarmonyMethod" />。</para>
        /// </summary>
        /// <param name="patchType">
        ///     <para xml:lang="en">Type declaring the static Harmony patch method.</para>
        ///     <para xml:lang="zh-CN">声明静态 Harmony 补丁方法的类型。</para>
        /// </param>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the static public or non-public patch method.</para>
        ///     <para xml:lang="zh-CN">静态公开或非公开补丁方法的名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <see cref="HarmonyMethod" /> wrapping the resolved static method.</para>
        ///     <para xml:lang="zh-CN">包装已解析静态方法的 <see cref="HarmonyMethod" />。</para>
        /// </returns>
        /// <exception cref="MissingMethodException">
        ///     <para xml:lang="en">No static method named <paramref name="methodName" /> was found on <paramref name="patchType" />.</para>
        ///     <para xml:lang="zh-CN">在 <paramref name="patchType" /> 上未找到名为 <paramref name="methodName" /> 的静态方法。</para>
        /// </exception>
        public static HarmonyMethod FromMethod(Type patchType, string methodName)
        {
            ArgumentNullException.ThrowIfNull(patchType);
            ArgumentException.ThrowIfNullOrWhiteSpace(methodName);

            var method = patchType.GetMethod(
                             methodName,
                             BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                         ?? throw new MissingMethodException(patchType.FullName, methodName);

            return new(method);
        }

        private static MethodInfo? FindDeclaredPropertyGetter(Type targetType, string propertyName)
        {
            for (var walk = targetType; walk != null; walk = walk.BaseType)
            {
                var property = walk.GetProperty(
                    propertyName,
                    BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic |
                    BindingFlags.DeclaredOnly);
                if (property?.GetMethod is { IsAbstract: false } getter)
                    return getter;
            }

            return null;
        }
    }
}

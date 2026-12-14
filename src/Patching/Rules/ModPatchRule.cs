using System.Reflection;
using STS2RitsuLib.Patching.Models;

namespace STS2RitsuLib.Patching.Rules
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Defines a rule that selects methods from assemblies and creates <see cref="ModPatchInfo" /> instances for them.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         定义从程序集中选择方法并为其创建 <see cref="ModPatchInfo" /> 实例的规则。
    ///     </para>
    /// </summary>
    public class ModPatchRule
    {
        /// <summary>
        ///     <para xml:lang="en">Gets the prefix used for generated patch IDs. Defaults to an empty string.</para>
        ///     <para xml:lang="zh-CN">获取用于生成补丁 ID 的前缀。默认为空字符串。</para>
        /// </summary>
        public string Id { get; init; } = "";

        /// <summary>
        ///     <para xml:lang="en">Gets the predicate used to select declaring types from scanned assemblies. Defaults to matching no types.</para>
        ///     <para xml:lang="zh-CN">获取用于从扫描程序集中选择声明类型的谓词。默认不匹配任何类型。</para>
        /// </summary>
        public Func<Type, bool> TypeSelector { get; init; } = _ => false;

        /// <summary>
        ///     <para xml:lang="en">Gets the predicate used to select methods on matched types. Defaults to matching no methods.</para>
        ///     <para xml:lang="zh-CN">获取用于从匹配类型中选择方法的谓词。默认不匹配任何方法。</para>
        /// </summary>
        public Func<MethodInfo, bool> MethodSelector { get; init; } = _ => false;

        /// <summary>
        ///     <para xml:lang="en">Gets the static patch type applied to each selected method. Must be configured before generating patches.</para>
        ///     <para xml:lang="zh-CN">获取要应用到每个选中方法的静态补丁类型。在生成补丁前必须配置此项。</para>
        /// </summary>
        public Type? PatchType { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Gets whether failure to apply generated patches is treated as a critical failure. Defaults to <see langword="true" />.</para>
        ///     <para xml:lang="zh-CN">获取生成的补丁应用失败时是否视为严重错误。默认值为 <see langword="true" />。</para>
        /// </summary>
        public bool IsCritical { get; init; } = true;

        /// <summary>
        ///     <para xml:lang="en">Gets the description prefix used for generated patches. Defaults to an empty string.</para>
        ///     <para xml:lang="zh-CN">获取生成补丁所使用的描述前缀。默认为空字符串。</para>
        /// </summary>
        public string Description { get; init; } = "";

        /// <summary>
        ///     <para xml:lang="en">Scans <paramref name="assembly" /> and creates one patch for each selected method.</para>
        ///     <para xml:lang="zh-CN">扫描 <paramref name="assembly" />，并为每个选中的方法创建一个补丁。</para>
        /// </summary>
        /// <param name="assembly">
        ///     <para xml:lang="en">Assembly whose types and methods are scanned against <see cref="TypeSelector" /> and <see cref="MethodSelector" />.</para>
        ///     <para xml:lang="zh-CN">使用 <see cref="TypeSelector" /> 和 <see cref="MethodSelector" /> 扫描其类型与方法的程序集。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Deterministically ordered <see cref="ModPatchInfo" /> entries for every matched method.</para>
        ///     <para xml:lang="zh-CN">按确定顺序排列、与每个匹配方法对应的 <see cref="ModPatchInfo" /> 条目数组。</para>
        /// </returns>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">Thrown when <see cref="PatchType" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <see cref="PatchType" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public ModPatchInfo[] GeneratePatches(Assembly assembly)
        {
            if (PatchType == null)
                throw new InvalidOperationException("PatchType must be set before generating patches");

            var types = assembly.GetTypes()
                .Where(TypeSelector)
                .OrderBy(static t => t.FullName ?? t.Name, StringComparer.Ordinal);

            return
            [
                .. from type in types
                let methods = type
                    .GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public |
                                BindingFlags.NonPublic)
                    .Where(MethodSelector)
                    .OrderBy(static m => m.Name, StringComparer.Ordinal)
                    .ThenBy(static m => m.ToString(), StringComparer.Ordinal)
                from method in methods
                let parameterTypes = method.GetParameters().Select(static p => p.ParameterType).ToArray()
                select new ModPatchInfo(
                    $"{Id}_{type.Name}_{method.Name}_{FormatPatchIdSignature(parameterTypes)}",
                    type,
                    method.Name,
                    PatchType,
                    IsCritical,
                    $"{Description} -> {type.Name}.{FormatDescriptionSignature(method)}",
                    parameterTypes),
            ];
        }

        /// <summary>
        ///     <para xml:lang="en">Generates and combines patches from <paramref name="assemblies" />.</para>
        ///     <para xml:lang="zh-CN">从 <paramref name="assemblies" /> 生成并合并补丁。</para>
        /// </summary>
        /// <param name="assemblies">
        ///     <para xml:lang="en">Assemblies to scan in order.</para>
        ///     <para xml:lang="zh-CN">按顺序扫描的程序集。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Combined array of <see cref="ModPatchInfo" /> entries generated across all specified assemblies.</para>
        ///     <para xml:lang="zh-CN">从所有指定程序集生成并合并的 <see cref="ModPatchInfo" /> 条目数组。</para>
        /// </returns>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">Thrown when <see cref="PatchType" /> is <see langword="null" /> and at least one assembly is scanned.</para>
        ///     <para xml:lang="zh-CN">当 <see cref="PatchType" /> 为 <see langword="null" /> 且至少扫描一个程序集时抛出。</para>
        /// </exception>
        public ModPatchInfo[] GeneratePatches(params ReadOnlySpan<Assembly> assemblies)
        {
            var result = new List<ModPatchInfo>();
            foreach (var assembly in assemblies)
                result.AddRange(GeneratePatches(assembly));
            return [.. result];
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return $"Rule: {Id} - {Description}";
        }

        private static string FormatDescriptionSignature(MethodInfo method)
        {
            var parameters = method.GetParameters();
            if (parameters.Length == 0)
                return $"{method.Name}()";

            var signature = string.Join(", ", parameters.Select(static p => p.ParameterType.Name));
            return $"{method.Name}({signature})";
        }

        private static string FormatPatchIdSignature(IReadOnlyList<Type> parameterTypes)
        {
            if (parameterTypes.Count == 0)
                return "NoArgs";

            return string.Join("_", parameterTypes.Select(static type =>
                new string([
                    .. GetStableTypeName(type).Select(static ch =>
                        char.IsLetterOrDigit(ch) ? ch : '_'),
                ]).Trim('_')));
        }

        private static string GetStableTypeName(Type type)
        {
            if (!type.IsGenericType)
                return type.FullName ?? type.Name;

            var genericTypeName = type.GetGenericTypeDefinition().FullName ?? type.Name;
            var genericArguments = string.Join("_", type.GetGenericArguments().Select(GetStableTypeName));
            return $"{genericTypeName}_{genericArguments}";
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Provides a fluent builder for <see cref="ModPatchRule" />.</para>
    ///     <para xml:lang="zh-CN">提供 <see cref="ModPatchRule" /> 的流式构建器。</para>
    /// </summary>
    public class PatchRuleBuilder
    {
        private string _description = "";
        private string _id = "";
        private bool _isCritical = true;
        private Func<MethodInfo, bool> _methodSelector = _ => false;
        private Type? _patchType;
        private Func<Type, bool> _typeSelector = _ => false;

        /// <summary>
        ///     <para xml:lang="en">Starts a rule with the specified ID prefix.</para>
        ///     <para xml:lang="zh-CN">使用指定的 ID 前缀开始构建规则。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">Prefix applied to every patch ID generated by the rule.</para>
        ///     <para xml:lang="zh-CN">应用于该规则生成的所有补丁 ID 的前缀。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="PatchRuleBuilder" /> initialized with <paramref name="id" />.</para>
        ///     <para xml:lang="zh-CN">使用 <paramref name="id" /> 初始化的新 <see cref="PatchRuleBuilder" />。</para>
        /// </returns>
        public static PatchRuleBuilder Create(string id)
        {
            return new() { _id = id };
        }

        /// <summary>
        ///     <para xml:lang="en">Sets the type-selection predicate.</para>
        ///     <para xml:lang="zh-CN">设置类型选择谓词。</para>
        /// </summary>
        /// <param name="selector">
        ///     <para xml:lang="en">Predicate returning <see langword="true" /> for types to inspect.</para>
        ///     <para xml:lang="zh-CN">对需要检查的类型返回 <see langword="true" /> 的谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public PatchRuleBuilder ForTypes(Func<Type, bool> selector)
        {
            _typeSelector = selector;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Sets the method-selection predicate.</para>
        ///     <para xml:lang="zh-CN">设置方法选择谓词。</para>
        /// </summary>
        /// <param name="selector">
        ///     <para xml:lang="en">Predicate returning <see langword="true" /> for methods on matched types to patch.</para>
        ///     <para xml:lang="zh-CN">对匹配类型上需要应用补丁的方法返回 <see langword="true" /> 的谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public PatchRuleBuilder ForMethods(Func<MethodInfo, bool> selector)
        {
            _methodSelector = selector;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Sets the patch type applied to each selected method.</para>
        ///     <para xml:lang="zh-CN">设置要应用到每个选中方法的补丁类型。</para>
        /// </summary>
        /// <param name="patchType">
        ///     <para xml:lang="en">Static patch type containing Harmony patch methods.</para>
        ///     <para xml:lang="zh-CN">包含 Harmony 补丁方法的静态补丁类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public PatchRuleBuilder WithPatch(Type patchType)
        {
            _patchType = patchType;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Sets whether failure to apply generated patches is treated as critical.</para>
        ///     <para xml:lang="zh-CN">设置生成的补丁应用失败时是否视为严重错误。</para>
        /// </summary>
        /// <param name="isCritical">
        ///     <para xml:lang="en">Whether generated patches are critical. Defaults to <see langword="true" />.</para>
        ///     <para xml:lang="zh-CN">生成的补丁是否为严重补丁。默认值为 <see langword="true" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public PatchRuleBuilder Critical(bool isCritical = true)
        {
            _isCritical = isCritical;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Sets the description prefix used for generated patches.</para>
        ///     <para xml:lang="zh-CN">设置生成补丁所使用的描述前缀。</para>
        /// </summary>
        /// <param name="description">
        ///     <para xml:lang="en">Human-readable description prefix prepended to each generated patch description.</para>
        ///     <para xml:lang="zh-CN">附加到每个生成补丁描述前的便于阅读的前缀。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public PatchRuleBuilder WithDescription(string description)
        {
            _description = description;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Builds the configured rule.</para>
        ///     <para xml:lang="zh-CN">构建已配置的规则。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="ModPatchRule" /> configured with the builder's settings.</para>
        ///     <para xml:lang="zh-CN">按当前构建器配置创建的 <see cref="ModPatchRule" />。</para>
        /// </returns>
        public ModPatchRule Build()
        {
            return new()
            {
                Id = _id,
                TypeSelector = _typeSelector,
                MethodSelector = _methodSelector,
                PatchType = _patchType,
                IsCritical = _isCritical,
                Description = _description,
            };
        }
    }
}

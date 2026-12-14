using System.Reflection;
using HarmonyLib;
using STS2RitsuLib.Patching.Models;

namespace STS2RitsuLib.Patching.Core
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Resolves a vanilla <see cref="MethodBase" /> from patch-target metadata using the same semantics as
    ///         <see cref="ModPatcher" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         使用与 <see cref="ModPatcher" /> 相同的语义，从补丁目标元数据解析原版
    ///         <see cref="MethodBase" />。
    ///     </para>
    /// </summary>
    public static class PatchTargetMethodResolver
    {
        private const BindingFlags AnyDeclaredMethod =
            BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.DeclaredOnly;

        /// <summary>
        ///     <para xml:lang="en">Resolves the target method described by <paramref name="modPatchInfo" />.</para>
        ///     <para xml:lang="zh-CN">解析由 <paramref name="modPatchInfo" /> 描述的目标方法。</para>
        /// </summary>
        /// <param name="modPatchInfo">
        ///     <para xml:lang="en">Patch metadata specifying the target type, member name, optional overload signature, and Harmony method type.</para>
        ///     <para xml:lang="zh-CN">指定目标类型、成员名称、可选重载签名和 Harmony 方法类型的补丁元数据。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The resolved non-abstract <see cref="MethodBase" />, or <see langword="null" /> if no matching method exists.</para>
        ///     <para xml:lang="zh-CN">解析得到的非抽象 <see cref="MethodBase" />；若未找到匹配方法，则返回 <see langword="null" />。</para>
        /// </returns>
        public static MethodBase? Resolve(ModPatchInfo modPatchInfo)
        {
            return Resolve(
                modPatchInfo.TargetType,
                modPatchInfo.MethodName,
                modPatchInfo.ParameterTypes,
                modPatchInfo.HarmonyMethodType);
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves the target method described by <paramref name="target" />.</para>
        ///     <para xml:lang="zh-CN">解析由 <paramref name="target" /> 描述的目标方法。</para>
        /// </summary>
        /// <param name="target">
        ///     <para xml:lang="en">Target descriptor specifying the declaring type, member name, optional parameter types, and Harmony method type.</para>
        ///     <para xml:lang="zh-CN">指定声明类型、成员名称、可选参数类型和 Harmony 方法类型的目标描述符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The resolved non-abstract <see cref="MethodBase" />, or <see langword="null" /> if no matching method exists.</para>
        ///     <para xml:lang="zh-CN">解析得到的非抽象 <see cref="MethodBase" />；若未找到匹配方法，则返回 <see langword="null" />。</para>
        /// </returns>
        public static MethodBase? Resolve(ModPatchTarget target)
        {
            return Resolve(target.TargetType, target.MethodName, target.ParameterTypes, target.HarmonyMethodType);
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves the target method described by <paramref name="target" />, throwing if it cannot be found.</para>
        ///     <para xml:lang="zh-CN">解析由 <paramref name="target" /> 描述的目标方法；若无法找到则抛出异常。</para>
        /// </summary>
        /// <param name="target">
        ///     <para xml:lang="en">Target descriptor to resolve.</para>
        ///     <para xml:lang="zh-CN">要解析的目标描述符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The resolved non-abstract <see cref="MethodBase" />.</para>
        ///     <para xml:lang="zh-CN">解析得到的非抽象 <see cref="MethodBase" />。</para>
        /// </returns>
        /// <exception cref="MissingMethodException">
        ///     <para xml:lang="en">Thrown when <paramref name="target" /> cannot be resolved to a concrete method.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="target" /> 无法解析为具体方法时抛出。</para>
        /// </exception>
        public static MethodBase ResolveRequired(ModPatchTarget target)
        {
            return Resolve(target) ?? throw new MissingMethodException(
                target.TargetType.FullName,
                $"{target.MethodName} ({target.HarmonyMethodType})");
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves the specified target method, throwing if it cannot be found.</para>
        ///     <para xml:lang="zh-CN">解析指定的目标方法；若无法找到则抛出异常。</para>
        /// </summary>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type on which to resolve the target member.</para>
        ///     <para xml:lang="zh-CN">用于解析目标成员的类型。</para>
        /// </param>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the target method or property.</para>
        ///     <para xml:lang="zh-CN">目标方法或属性的名称。</para>
        /// </param>
        /// <param name="parameterTypes">
        ///     <para xml:lang="en">Exact parameter types used to disambiguate an overload, or <see langword="null" /> to match by name only.</para>
        ///     <para xml:lang="zh-CN">用于区分重载的精确参数类型；为 <see langword="null" /> 时仅按名称匹配。</para>
        /// </param>
        /// <param name="harmonyMethodType">
        ///     <para xml:lang="en">Harmony <see cref="MethodType" /> controlling how the member is resolved.</para>
        ///     <para xml:lang="zh-CN">控制成员解析方式的 Harmony <see cref="MethodType" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The resolved non-abstract <see cref="MethodBase" />.</para>
        ///     <para xml:lang="zh-CN">解析得到的非抽象 <see cref="MethodBase" />。</para>
        /// </returns>
        /// <exception cref="MissingMethodException">
        ///     <para xml:lang="en">Thrown when no matching concrete method can be resolved.</para>
        ///     <para xml:lang="zh-CN">当无法解析出匹配的具体方法时抛出。</para>
        /// </exception>
        public static MethodBase ResolveRequired(
            Type targetType,
            string methodName,
            Type[]? parameterTypes,
            MethodType harmonyMethodType)
        {
            return Resolve(targetType, methodName, parameterTypes, harmonyMethodType) ??
                   throw new MissingMethodException(targetType.FullName, $"{methodName} ({harmonyMethodType})");
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Resolves a concrete target method using <paramref name="harmonyMethodType" />.
        ///         <see cref="MethodType.Normal" /> performs reflection with inherited-member lookup and resolves to
        ///         the declaring implementation, while getters, setters, constructors, async state machines, and
        ///         iterators delegate to Harmony <see cref="AccessTools" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         按 <paramref name="harmonyMethodType" /> 解析具体的目标方法。<see cref="MethodType.Normal" />
        ///         使用包含继承成员的反射查找并定位到声明该实现的方法，而属性访问器、构造函数、异步状态机和迭代器则委托给 Harmony
        ///         <see cref="AccessTools" /> 解析。
        ///     </para>
        /// </summary>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type on which to resolve the target member.</para>
        ///     <para xml:lang="zh-CN">用于解析目标成员的类型。</para>
        /// </param>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the target method or property.</para>
        ///     <para xml:lang="zh-CN">目标方法或属性的名称。</para>
        /// </param>
        /// <param name="parameterTypes">
        ///     <para xml:lang="en">Exact parameter types used to disambiguate an overload, or <see langword="null" /> to match by name only.</para>
        ///     <para xml:lang="zh-CN">用于区分重载的精确参数类型；为 <see langword="null" /> 时仅按名称匹配。</para>
        /// </param>
        /// <param name="harmonyMethodType">
        ///     <para xml:lang="en">Harmony <see cref="MethodType" /> controlling how the member is resolved.</para>
        ///     <para xml:lang="zh-CN">控制成员解析方式的 Harmony <see cref="MethodType" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The resolved non-abstract <see cref="MethodBase" />, or <see langword="null" /> if no matching method exists.</para>
        ///     <para xml:lang="zh-CN">解析得到的非抽象 <see cref="MethodBase" />；若未找到匹配方法，则返回 <see langword="null" />。</para>
        /// </returns>
        public static MethodBase? Resolve(
            Type targetType,
            string methodName,
            Type[]? parameterTypes,
            MethodType harmonyMethodType)
        {
            return harmonyMethodType switch
            {
                MethodType.Normal => ResolveNormal(targetType, methodName, parameterTypes),
                MethodType.Async => GetAsyncStateMachineMoveNext(targetType, methodName, parameterTypes),
                MethodType.Getter => GetDeclaredImplementation(
                    AccessTools.DeclaredProperty(targetType, methodName)?.GetGetMethod(true)),
                MethodType.Setter => GetDeclaredImplementation(
                    AccessTools.DeclaredProperty(targetType, methodName)?.GetSetMethod(true)),
                MethodType.Constructor => AccessTools.DeclaredConstructor(targetType, parameterTypes),
                MethodType.Enumerator => GetEnumeratorMoveNext(targetType, methodName, parameterTypes),
                _ => ResolveNormal(targetType, methodName, parameterTypes),
            };
        }

        private static MethodInfo? ResolveNormal(Type targetType, string methodName, Type[]? parameterTypes)
        {
            MethodInfo? method;
            if (parameterTypes != null)
                method = targetType.GetMethod(
                    methodName,
                    BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                    null,
                    parameterTypes,
                    null);
            else
                method = targetType.GetMethod(
                    methodName,
                    BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

            return GetDeclaredImplementation(method);
        }

        private static MethodInfo? GetAsyncStateMachineMoveNext(Type targetType, string methodName,
            Type[]? parameterTypes)
        {
            var outer = ResolveNormal(targetType, methodName, parameterTypes);
            return outer is null ? null : AccessTools.AsyncMoveNext(outer);
        }

        private static MethodInfo? GetEnumeratorMoveNext(Type targetType, string methodName, Type[]? parameterTypes)
        {
            var outer = ResolveNormal(targetType, methodName, parameterTypes);
            return outer is null ? null : AccessTools.EnumeratorMoveNext(outer);
        }

        private static MethodInfo? GetDeclaredImplementation(MethodInfo? method)
        {
            if (method is not { IsAbstract: false })
                return null;

            var declaringType = method.DeclaringType;
            if (declaringType == null || method.ReflectedType == declaringType)
                return method;

            var parameterTypes = method.GetParameters()
                .Select(static parameter => parameter.ParameterType)
                .ToArray();
            return declaringType.GetMethod(method.Name, AnyDeclaredMethod, null, parameterTypes, null) ?? method;
        }
    }
}

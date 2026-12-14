using System.Reflection;
using HarmonyLib;

namespace STS2RitsuLib.Patching
{
    /// <summary>
    ///     <para xml:lang="en">Provides helpers for resolving non-public game members used by Harmony patches, throwing when a requested member is missing.</para>
    ///     <para xml:lang="zh-CN">提供用于解析 Harmony 补丁所需非公开游戏成员的辅助方法；当请求的成员缺失时会抛出异常。</para>
    /// </summary>
    public static class PrivateAccess
    {
        /// <summary>
        ///     <para xml:lang="en">Resolves a field, including inherited fields.</para>
        ///     <para xml:lang="zh-CN">解析字段，包括继承的字段。</para>
        /// </summary>
        /// <typeparam name="TTarget">
        ///     <para xml:lang="en">Type on which to look up the field.</para>
        ///     <para xml:lang="zh-CN">用于查找字段的类型。</para>
        /// </typeparam>
        /// <param name="fieldName">
        ///     <para xml:lang="en">Name of the field to resolve.</para>
        ///     <para xml:lang="zh-CN">要解析的字段名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The resolved <see cref="FieldInfo" />.</para>
        ///     <para xml:lang="zh-CN">解析得到的 <see cref="FieldInfo" />。</para>
        /// </returns>
        /// <exception cref="MissingFieldException">
        ///     <para xml:lang="en">Thrown when no matching field exists on <typeparamref name="TTarget" /> or its base types.</para>
        ///     <para xml:lang="zh-CN">当 <typeparamref name="TTarget" /> 及其基类中不存在匹配字段时抛出。</para>
        /// </exception>
        public static FieldInfo Field<TTarget>(string fieldName)
        {
            return Field(typeof(TTarget), fieldName);
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves a field, including inherited fields.</para>
        ///     <para xml:lang="zh-CN">解析字段，包括继承的字段。</para>
        /// </summary>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type on which to look up the field.</para>
        ///     <para xml:lang="zh-CN">用于查找字段的类型。</para>
        /// </param>
        /// <param name="fieldName">
        ///     <para xml:lang="en">Name of the field to resolve.</para>
        ///     <para xml:lang="zh-CN">要解析的字段名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The resolved <see cref="FieldInfo" />.</para>
        ///     <para xml:lang="zh-CN">解析得到的 <see cref="FieldInfo" />。</para>
        /// </returns>
        /// <exception cref="MissingFieldException">
        ///     <para xml:lang="en">Thrown when no matching field exists on <paramref name="targetType" /> or its base types.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="targetType" /> 及其基类中不存在匹配字段时抛出。</para>
        /// </exception>
        public static FieldInfo Field(Type targetType, string fieldName)
        {
            ArgumentNullException.ThrowIfNull(targetType);
            ArgumentException.ThrowIfNullOrWhiteSpace(fieldName);

            return AccessTools.Field(targetType, fieldName)
                   ?? throw new MissingFieldException(targetType.FullName, fieldName);
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves a field declared directly on the target type.</para>
        ///     <para xml:lang="zh-CN">解析直接声明在目标类型上的字段。</para>
        /// </summary>
        /// <typeparam name="TTarget">
        ///     <para xml:lang="en">Type that directly declares the field.</para>
        ///     <para xml:lang="zh-CN">直接声明该字段的类型。</para>
        /// </typeparam>
        /// <param name="fieldName">
        ///     <para xml:lang="en">Name of the declared field to resolve.</para>
        ///     <para xml:lang="zh-CN">要解析的直接声明字段名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The resolved <see cref="FieldInfo" />.</para>
        ///     <para xml:lang="zh-CN">解析得到的 <see cref="FieldInfo" />。</para>
        /// </returns>
        /// <exception cref="MissingFieldException">
        ///     <para xml:lang="en">Thrown when no matching field is declared directly on <typeparamref name="TTarget" />.</para>
        ///     <para xml:lang="zh-CN">当 <typeparamref name="TTarget" /> 上未直接声明匹配字段时抛出。</para>
        /// </exception>
        public static FieldInfo DeclaredField<TTarget>(string fieldName)
        {
            return DeclaredField(typeof(TTarget), fieldName);
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves a field declared directly on the target type.</para>
        ///     <para xml:lang="zh-CN">解析直接声明在目标类型上的字段。</para>
        /// </summary>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type that directly declares the field.</para>
        ///     <para xml:lang="zh-CN">直接声明该字段的类型。</para>
        /// </param>
        /// <param name="fieldName">
        ///     <para xml:lang="en">Name of the declared field to resolve.</para>
        ///     <para xml:lang="zh-CN">要解析的直接声明字段名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The resolved <see cref="FieldInfo" />.</para>
        ///     <para xml:lang="zh-CN">解析得到的 <see cref="FieldInfo" />。</para>
        /// </returns>
        /// <exception cref="MissingFieldException">
        ///     <para xml:lang="en">Thrown when no matching field is declared directly on <paramref name="targetType" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="targetType" /> 上未直接声明匹配字段时抛出。</para>
        /// </exception>
        public static FieldInfo DeclaredField(Type targetType, string fieldName)
        {
            ArgumentNullException.ThrowIfNull(targetType);
            ArgumentException.ThrowIfNullOrWhiteSpace(fieldName);

            return AccessTools.DeclaredField(targetType, fieldName)
                   ?? throw new MissingFieldException(targetType.FullName, fieldName);
        }

        /// <summary>
        ///     <para xml:lang="en">Validates that a field exists on <typeparamref name="TTarget" /> and creates a by-reference accessor for it.</para>
        ///     <para xml:lang="zh-CN">校验 <typeparamref name="TTarget" /> 上存在指定字段，并为其创建按引用访问器。</para>
        /// </summary>
        /// <typeparam name="TTarget">
        ///     <para xml:lang="en">Type containing the target field.</para>
        ///     <para xml:lang="zh-CN">包含目标字段的类型。</para>
        /// </typeparam>
        /// <typeparam name="TField">
        ///     <para xml:lang="en">Declared type of the target field.</para>
        ///     <para xml:lang="zh-CN">目标字段的声明类型。</para>
        /// </typeparam>
        /// <param name="fieldName">
        ///     <para xml:lang="en">Name of the field to access.</para>
        ///     <para xml:lang="zh-CN">要访问的字段名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A Harmony <see cref="AccessTools.FieldRef{TTarget, TField}" /> delegate for reading and writing the field by reference.</para>
        ///     <para xml:lang="zh-CN">用于按引用读写该字段的 Harmony <see cref="AccessTools.FieldRef{TTarget, TField}" /> 委托。</para>
        /// </returns>
        /// <exception cref="MissingFieldException">
        ///     <para xml:lang="en">Thrown when no matching field exists on <typeparamref name="TTarget" /> or its base types.</para>
        ///     <para xml:lang="zh-CN">当 <typeparamref name="TTarget" /> 及其基类中不存在匹配字段时抛出。</para>
        /// </exception>
        public static AccessTools.FieldRef<TTarget, TField> FieldRef<TTarget, TField>(string fieldName)
        {
            _ = Field<TTarget>(fieldName);
            return AccessTools.FieldRefAccess<TTarget, TField>(fieldName);
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves a method, including inherited methods.</para>
        ///     <para xml:lang="zh-CN">解析方法，包括继承的方法。</para>
        /// </summary>
        /// <typeparam name="TTarget">
        ///     <para xml:lang="en">Type on which to look up the method.</para>
        ///     <para xml:lang="zh-CN">用于查找方法的类型。</para>
        /// </typeparam>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the method to resolve.</para>
        ///     <para xml:lang="zh-CN">要解析的方法名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The resolved <see cref="MethodInfo" />.</para>
        ///     <para xml:lang="zh-CN">解析得到的 <see cref="MethodInfo" />。</para>
        /// </returns>
        /// <exception cref="MissingMethodException">
        ///     <para xml:lang="en">Thrown when no matching method exists on <typeparamref name="TTarget" /> or its base types.</para>
        ///     <para xml:lang="zh-CN">当 <typeparamref name="TTarget" /> 及其基类中不存在匹配方法时抛出。</para>
        /// </exception>
        public static MethodInfo Method<TTarget>(string methodName)
        {
            return Method(typeof(TTarget), methodName);
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves a method, including inherited methods.</para>
        ///     <para xml:lang="zh-CN">解析方法，包括继承的方法。</para>
        /// </summary>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type on which to look up the method.</para>
        ///     <para xml:lang="zh-CN">用于查找方法的类型。</para>
        /// </param>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the method to resolve.</para>
        ///     <para xml:lang="zh-CN">要解析的方法名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The resolved <see cref="MethodInfo" />.</para>
        ///     <para xml:lang="zh-CN">解析得到的 <see cref="MethodInfo" />。</para>
        /// </returns>
        /// <exception cref="MissingMethodException">
        ///     <para xml:lang="en">Thrown when no matching method exists on <paramref name="targetType" /> or its base types.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="targetType" /> 及其基类中不存在匹配方法时抛出。</para>
        /// </exception>
        public static MethodInfo Method(Type targetType, string methodName)
        {
            ArgumentNullException.ThrowIfNull(targetType);
            ArgumentException.ThrowIfNullOrWhiteSpace(methodName);

            return AccessTools.Method(targetType, methodName)
                   ?? throw new MissingMethodException(targetType.FullName, methodName);
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves a method by exact parameter signature, including inherited methods.</para>
        ///     <para xml:lang="zh-CN">按精确参数签名解析方法，包括继承的方法。</para>
        /// </summary>
        /// <typeparam name="TTarget">
        ///     <para xml:lang="en">Type on which to look up the method.</para>
        ///     <para xml:lang="zh-CN">用于查找方法的类型。</para>
        /// </typeparam>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the method to resolve.</para>
        ///     <para xml:lang="zh-CN">要解析的方法名称。</para>
        /// </param>
        /// <param name="parameterTypes">
        ///     <para xml:lang="en">Exact parameter types identifying the overload.</para>
        ///     <para xml:lang="zh-CN">用于定位重载的精确参数类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The resolved <see cref="MethodInfo" />.</para>
        ///     <para xml:lang="zh-CN">解析得到的 <see cref="MethodInfo" />。</para>
        /// </returns>
        /// <exception cref="MissingMethodException">
        ///     <para xml:lang="en">Thrown when no matching overload exists on <typeparamref name="TTarget" /> or its base types.</para>
        ///     <para xml:lang="zh-CN">当 <typeparamref name="TTarget" /> 及其基类中不存在匹配重载时抛出。</para>
        /// </exception>
        public static MethodInfo Method<TTarget>(string methodName, params Type[] parameterTypes)
        {
            return Method(typeof(TTarget), methodName, parameterTypes);
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves a method by exact parameter signature, including inherited methods.</para>
        ///     <para xml:lang="zh-CN">按精确参数签名解析方法，包括继承的方法。</para>
        /// </summary>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type on which to look up the method.</para>
        ///     <para xml:lang="zh-CN">用于查找方法的类型。</para>
        /// </param>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the method to resolve.</para>
        ///     <para xml:lang="zh-CN">要解析的方法名称。</para>
        /// </param>
        /// <param name="parameterTypes">
        ///     <para xml:lang="en">Exact parameter types identifying the overload.</para>
        ///     <para xml:lang="zh-CN">用于定位重载的精确参数类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The resolved <see cref="MethodInfo" />.</para>
        ///     <para xml:lang="zh-CN">解析得到的 <see cref="MethodInfo" />。</para>
        /// </returns>
        /// <exception cref="MissingMethodException">
        ///     <para xml:lang="en">Thrown when no matching overload exists on <paramref name="targetType" /> or its base types.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="targetType" /> 及其基类中不存在匹配重载时抛出。</para>
        /// </exception>
        public static MethodInfo Method(Type targetType, string methodName, params Type[] parameterTypes)
        {
            ArgumentNullException.ThrowIfNull(targetType);
            ArgumentException.ThrowIfNullOrWhiteSpace(methodName);
            ArgumentNullException.ThrowIfNull(parameterTypes);

            return AccessTools.Method(targetType, methodName, parameterTypes)
                   ?? throw new MissingMethodException(targetType.FullName,
                       FormatSignature(methodName, parameterTypes));
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves a method declared directly on the target type.</para>
        ///     <para xml:lang="zh-CN">解析直接声明在目标类型上的方法。</para>
        /// </summary>
        /// <typeparam name="TTarget">
        ///     <para xml:lang="en">Type that directly declares the method.</para>
        ///     <para xml:lang="zh-CN">直接声明该方法的类型。</para>
        /// </typeparam>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the declared method to resolve.</para>
        ///     <para xml:lang="zh-CN">要解析的直接声明方法名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The resolved <see cref="MethodInfo" />.</para>
        ///     <para xml:lang="zh-CN">解析得到的 <see cref="MethodInfo" />。</para>
        /// </returns>
        /// <exception cref="MissingMethodException">
        ///     <para xml:lang="en">Thrown when no matching method is declared directly on <typeparamref name="TTarget" />.</para>
        ///     <para xml:lang="zh-CN">当 <typeparamref name="TTarget" /> 上未直接声明匹配方法时抛出。</para>
        /// </exception>
        public static MethodInfo DeclaredMethod<TTarget>(string methodName)
        {
            return DeclaredMethod(typeof(TTarget), methodName);
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves a method declared directly on the target type.</para>
        ///     <para xml:lang="zh-CN">解析直接声明在目标类型上的方法。</para>
        /// </summary>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type that directly declares the method.</para>
        ///     <para xml:lang="zh-CN">直接声明该方法的类型。</para>
        /// </param>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the declared method to resolve.</para>
        ///     <para xml:lang="zh-CN">要解析的直接声明方法名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The resolved <see cref="MethodInfo" />.</para>
        ///     <para xml:lang="zh-CN">解析得到的 <see cref="MethodInfo" />。</para>
        /// </returns>
        /// <exception cref="MissingMethodException">
        ///     <para xml:lang="en">Thrown when no matching method is declared directly on <paramref name="targetType" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="targetType" /> 上未直接声明匹配方法时抛出。</para>
        /// </exception>
        public static MethodInfo DeclaredMethod(Type targetType, string methodName)
        {
            ArgumentNullException.ThrowIfNull(targetType);
            ArgumentException.ThrowIfNullOrWhiteSpace(methodName);

            return AccessTools.DeclaredMethod(targetType, methodName)
                   ?? throw new MissingMethodException(targetType.FullName, methodName);
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves a directly declared method by exact parameter signature.</para>
        ///     <para xml:lang="zh-CN">按精确参数签名解析直接声明在目标类型上的方法。</para>
        /// </summary>
        /// <typeparam name="TTarget">
        ///     <para xml:lang="en">Type that directly declares the method.</para>
        ///     <para xml:lang="zh-CN">直接声明该方法的类型。</para>
        /// </typeparam>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the declared method to resolve.</para>
        ///     <para xml:lang="zh-CN">要解析的直接声明方法名称。</para>
        /// </param>
        /// <param name="parameterTypes">
        ///     <para xml:lang="en">Exact parameter types identifying the overload.</para>
        ///     <para xml:lang="zh-CN">用于定位重载的精确参数类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The resolved <see cref="MethodInfo" />.</para>
        ///     <para xml:lang="zh-CN">解析得到的 <see cref="MethodInfo" />。</para>
        /// </returns>
        /// <exception cref="MissingMethodException">
        ///     <para xml:lang="en">Thrown when no matching overload is declared directly on <typeparamref name="TTarget" />.</para>
        ///     <para xml:lang="zh-CN">当 <typeparamref name="TTarget" /> 上未直接声明匹配重载时抛出。</para>
        /// </exception>
        public static MethodInfo DeclaredMethod<TTarget>(string methodName, params Type[] parameterTypes)
        {
            return DeclaredMethod(typeof(TTarget), methodName, parameterTypes);
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves a directly declared method by exact parameter signature.</para>
        ///     <para xml:lang="zh-CN">按精确参数签名解析直接声明在目标类型上的方法。</para>
        /// </summary>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type that directly declares the method.</para>
        ///     <para xml:lang="zh-CN">直接声明该方法的类型。</para>
        /// </param>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the declared method to resolve.</para>
        ///     <para xml:lang="zh-CN">要解析的直接声明方法名称。</para>
        /// </param>
        /// <param name="parameterTypes">
        ///     <para xml:lang="en">Exact parameter types identifying the overload.</para>
        ///     <para xml:lang="zh-CN">用于定位重载的精确参数类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The resolved <see cref="MethodInfo" />.</para>
        ///     <para xml:lang="zh-CN">解析得到的 <see cref="MethodInfo" />。</para>
        /// </returns>
        /// <exception cref="MissingMethodException">
        ///     <para xml:lang="en">Thrown when no matching overload is declared directly on <paramref name="targetType" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="targetType" /> 上未直接声明匹配重载时抛出。</para>
        /// </exception>
        public static MethodInfo DeclaredMethod(Type targetType, string methodName, params Type[] parameterTypes)
        {
            ArgumentNullException.ThrowIfNull(targetType);
            ArgumentException.ThrowIfNullOrWhiteSpace(methodName);
            ArgumentNullException.ThrowIfNull(parameterTypes);

            return AccessTools.DeclaredMethod(targetType, methodName, parameterTypes)
                   ?? throw new MissingMethodException(targetType.FullName,
                       FormatSignature(methodName, parameterTypes));
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a delegate for a resolved method.</para>
        ///     <para xml:lang="zh-CN">为已解析的方法创建委托。</para>
        /// </summary>
        /// <typeparam name="TDelegate">
        ///     <para xml:lang="en">Delegate type whose signature matches <paramref name="method" />.</para>
        ///     <para xml:lang="zh-CN">签名与 <paramref name="method" /> 匹配的委托类型。</para>
        /// </typeparam>
        /// <param name="method">
        ///     <para xml:lang="en">Method metadata to bind to a delegate.</para>
        ///     <para xml:lang="zh-CN">要绑定到委托的方法元数据。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <typeparamref name="TDelegate" /> invoking <paramref name="method" />.</para>
        ///     <para xml:lang="zh-CN">调用 <paramref name="method" /> 的 <typeparamref name="TDelegate" /> 委托。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="method" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="method" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public static TDelegate MethodDelegate<TDelegate>(MethodInfo method) where TDelegate : Delegate
        {
            ArgumentNullException.ThrowIfNull(method);
            return AccessTools.MethodDelegate<TDelegate>(method);
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves a method and creates a delegate for it.</para>
        ///     <para xml:lang="zh-CN">解析方法并为其创建委托。</para>
        /// </summary>
        /// <typeparam name="TTarget">
        ///     <para xml:lang="en">Type on which to look up the method.</para>
        ///     <para xml:lang="zh-CN">用于查找方法的类型。</para>
        /// </typeparam>
        /// <typeparam name="TDelegate">
        ///     <para xml:lang="en">Delegate type matching the target method signature.</para>
        ///     <para xml:lang="zh-CN">与目标方法签名匹配的委托类型。</para>
        /// </typeparam>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the method to resolve.</para>
        ///     <para xml:lang="zh-CN">要解析的方法名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <typeparamref name="TDelegate" /> bound to the resolved method.</para>
        ///     <para xml:lang="zh-CN">绑定到已解析方法的 <typeparamref name="TDelegate" /> 委托。</para>
        /// </returns>
        /// <exception cref="MissingMethodException">
        ///     <para xml:lang="en">Thrown when no matching method exists on <typeparamref name="TTarget" /> or its base types.</para>
        ///     <para xml:lang="zh-CN">当 <typeparamref name="TTarget" /> 及其基类中不存在匹配方法时抛出。</para>
        /// </exception>
        public static TDelegate MethodDelegate<TTarget, TDelegate>(string methodName) where TDelegate : Delegate
        {
            return MethodDelegate<TDelegate>(Method<TTarget>(methodName));
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves a method and creates a delegate for it.</para>
        ///     <para xml:lang="zh-CN">解析方法并为其创建委托。</para>
        /// </summary>
        /// <typeparam name="TDelegate">
        ///     <para xml:lang="en">Delegate type matching the target method signature.</para>
        ///     <para xml:lang="zh-CN">与目标方法签名匹配的委托类型。</para>
        /// </typeparam>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type on which to look up the method.</para>
        ///     <para xml:lang="zh-CN">用于查找方法的类型。</para>
        /// </param>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the method to resolve.</para>
        ///     <para xml:lang="zh-CN">要解析的方法名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <typeparamref name="TDelegate" /> bound to the resolved method.</para>
        ///     <para xml:lang="zh-CN">绑定到已解析方法的 <typeparamref name="TDelegate" /> 委托。</para>
        /// </returns>
        /// <exception cref="MissingMethodException">
        ///     <para xml:lang="en">Thrown when no matching method exists on <paramref name="targetType" /> or its base types.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="targetType" /> 及其基类中不存在匹配方法时抛出。</para>
        /// </exception>
        public static TDelegate MethodDelegate<TDelegate>(Type targetType, string methodName)
            where TDelegate : Delegate
        {
            return MethodDelegate<TDelegate>(Method(targetType, methodName));
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves a method by exact parameter signature and creates a delegate for it.</para>
        ///     <para xml:lang="zh-CN">按精确参数签名解析方法并为其创建委托。</para>
        /// </summary>
        /// <typeparam name="TTarget">
        ///     <para xml:lang="en">Type on which to look up the method.</para>
        ///     <para xml:lang="zh-CN">用于查找方法的类型。</para>
        /// </typeparam>
        /// <typeparam name="TDelegate">
        ///     <para xml:lang="en">Delegate type matching the target overload signature.</para>
        ///     <para xml:lang="zh-CN">与目标重载签名匹配的委托类型。</para>
        /// </typeparam>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the method to resolve.</para>
        ///     <para xml:lang="zh-CN">要解析的方法名称。</para>
        /// </param>
        /// <param name="parameterTypes">
        ///     <para xml:lang="en">Exact parameter types identifying the overload.</para>
        ///     <para xml:lang="zh-CN">用于定位重载的精确参数类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <typeparamref name="TDelegate" /> bound to the resolved overload.</para>
        ///     <para xml:lang="zh-CN">绑定到已解析重载的 <typeparamref name="TDelegate" /> 委托。</para>
        /// </returns>
        /// <exception cref="MissingMethodException">
        ///     <para xml:lang="en">Thrown when no matching overload exists on <typeparamref name="TTarget" /> or its base types.</para>
        ///     <para xml:lang="zh-CN">当 <typeparamref name="TTarget" /> 及其基类中不存在匹配重载时抛出。</para>
        /// </exception>
        public static TDelegate MethodDelegate<TTarget, TDelegate>(string methodName, params Type[] parameterTypes)
            where TDelegate : Delegate
        {
            return MethodDelegate<TDelegate>(Method<TTarget>(methodName, parameterTypes));
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves a method by exact parameter signature and creates a delegate for it.</para>
        ///     <para xml:lang="zh-CN">按精确参数签名解析方法并为其创建委托。</para>
        /// </summary>
        /// <typeparam name="TDelegate">
        ///     <para xml:lang="en">Delegate type matching the target overload signature.</para>
        ///     <para xml:lang="zh-CN">与目标重载签名匹配的委托类型。</para>
        /// </typeparam>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type on which to look up the method.</para>
        ///     <para xml:lang="zh-CN">用于查找方法的类型。</para>
        /// </param>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the method to resolve.</para>
        ///     <para xml:lang="zh-CN">要解析的方法名称。</para>
        /// </param>
        /// <param name="parameterTypes">
        ///     <para xml:lang="en">Exact parameter types identifying the overload.</para>
        ///     <para xml:lang="zh-CN">用于定位重载的精确参数类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <typeparamref name="TDelegate" /> bound to the resolved overload.</para>
        ///     <para xml:lang="zh-CN">绑定到已解析重载的 <typeparamref name="TDelegate" /> 委托。</para>
        /// </returns>
        /// <exception cref="MissingMethodException">
        ///     <para xml:lang="en">Thrown when no matching overload exists on <paramref name="targetType" /> or its base types.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="targetType" /> 及其基类中不存在匹配重载时抛出。</para>
        /// </exception>
        public static TDelegate MethodDelegate<TDelegate>(
            Type targetType,
            string methodName,
            params Type[] parameterTypes)
            where TDelegate : Delegate
        {
            return MethodDelegate<TDelegate>(Method(targetType, methodName, parameterTypes));
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves a directly declared method and creates a delegate for it.</para>
        ///     <para xml:lang="zh-CN">解析直接声明的方法并为其创建委托。</para>
        /// </summary>
        /// <typeparam name="TTarget">
        ///     <para xml:lang="en">Type that directly declares the method.</para>
        ///     <para xml:lang="zh-CN">直接声明该方法的类型。</para>
        /// </typeparam>
        /// <typeparam name="TDelegate">
        ///     <para xml:lang="en">Delegate type matching the target method signature.</para>
        ///     <para xml:lang="zh-CN">与目标方法签名匹配的委托类型。</para>
        /// </typeparam>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the declared method to resolve.</para>
        ///     <para xml:lang="zh-CN">要解析的直接声明方法名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <typeparamref name="TDelegate" /> bound to the resolved method.</para>
        ///     <para xml:lang="zh-CN">绑定到已解析方法的 <typeparamref name="TDelegate" /> 委托。</para>
        /// </returns>
        /// <exception cref="MissingMethodException">
        ///     <para xml:lang="en">Thrown when no matching method is declared directly on <typeparamref name="TTarget" />.</para>
        ///     <para xml:lang="zh-CN">当 <typeparamref name="TTarget" /> 上未直接声明匹配方法时抛出。</para>
        /// </exception>
        public static TDelegate DeclaredMethodDelegate<TTarget, TDelegate>(string methodName)
            where TDelegate : Delegate
        {
            return MethodDelegate<TDelegate>(DeclaredMethod<TTarget>(methodName));
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves a directly declared method and creates a delegate for it.</para>
        ///     <para xml:lang="zh-CN">解析直接声明的方法并为其创建委托。</para>
        /// </summary>
        /// <typeparam name="TDelegate">
        ///     <para xml:lang="en">Delegate type matching the target method signature.</para>
        ///     <para xml:lang="zh-CN">与目标方法签名匹配的委托类型。</para>
        /// </typeparam>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type that directly declares the method.</para>
        ///     <para xml:lang="zh-CN">直接声明该方法的类型。</para>
        /// </param>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the declared method to resolve.</para>
        ///     <para xml:lang="zh-CN">要解析的直接声明方法名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <typeparamref name="TDelegate" /> bound to the resolved method.</para>
        ///     <para xml:lang="zh-CN">绑定到已解析方法的 <typeparamref name="TDelegate" /> 委托。</para>
        /// </returns>
        /// <exception cref="MissingMethodException">
        ///     <para xml:lang="en">Thrown when no matching method is declared directly on <paramref name="targetType" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="targetType" /> 上未直接声明匹配方法时抛出。</para>
        /// </exception>
        public static TDelegate DeclaredMethodDelegate<TDelegate>(Type targetType, string methodName)
            where TDelegate : Delegate
        {
            return MethodDelegate<TDelegate>(DeclaredMethod(targetType, methodName));
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves a directly declared method by exact parameter signature and creates a delegate.</para>
        ///     <para xml:lang="zh-CN">按精确参数签名解析直接声明的方法并创建委托。</para>
        /// </summary>
        /// <typeparam name="TTarget">
        ///     <para xml:lang="en">Type that directly declares the method.</para>
        ///     <para xml:lang="zh-CN">直接声明该方法的类型。</para>
        /// </typeparam>
        /// <typeparam name="TDelegate">
        ///     <para xml:lang="en">Delegate type matching the target overload signature.</para>
        ///     <para xml:lang="zh-CN">与目标重载签名匹配的委托类型。</para>
        /// </typeparam>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the declared method to resolve.</para>
        ///     <para xml:lang="zh-CN">要解析的直接声明方法名称。</para>
        /// </param>
        /// <param name="parameterTypes">
        ///     <para xml:lang="en">Exact parameter types identifying the overload.</para>
        ///     <para xml:lang="zh-CN">用于定位重载的精确参数类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <typeparamref name="TDelegate" /> bound to the resolved overload.</para>
        ///     <para xml:lang="zh-CN">绑定到已解析重载的 <typeparamref name="TDelegate" /> 委托。</para>
        /// </returns>
        /// <exception cref="MissingMethodException">
        ///     <para xml:lang="en">Thrown when no matching overload is declared directly on <typeparamref name="TTarget" />.</para>
        ///     <para xml:lang="zh-CN">当 <typeparamref name="TTarget" /> 上未直接声明匹配重载时抛出。</para>
        /// </exception>
        public static TDelegate DeclaredMethodDelegate<TTarget, TDelegate>(
            string methodName,
            params Type[] parameterTypes)
            where TDelegate : Delegate
        {
            return MethodDelegate<TDelegate>(DeclaredMethod<TTarget>(methodName, parameterTypes));
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves a directly declared method by exact parameter signature and creates a delegate.</para>
        ///     <para xml:lang="zh-CN">按精确参数签名解析直接声明的方法并创建委托。</para>
        /// </summary>
        /// <typeparam name="TDelegate">
        ///     <para xml:lang="en">Delegate type matching the target overload signature.</para>
        ///     <para xml:lang="zh-CN">与目标重载签名匹配的委托类型。</para>
        /// </typeparam>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type that directly declares the method.</para>
        ///     <para xml:lang="zh-CN">直接声明该方法的类型。</para>
        /// </param>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the declared method to resolve.</para>
        ///     <para xml:lang="zh-CN">要解析的直接声明方法名称。</para>
        /// </param>
        /// <param name="parameterTypes">
        ///     <para xml:lang="en">Exact parameter types identifying the overload.</para>
        ///     <para xml:lang="zh-CN">用于定位重载的精确参数类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <typeparamref name="TDelegate" /> bound to the resolved overload.</para>
        ///     <para xml:lang="zh-CN">绑定到已解析重载的 <typeparamref name="TDelegate" /> 委托。</para>
        /// </returns>
        /// <exception cref="MissingMethodException">
        ///     <para xml:lang="en">Thrown when no matching overload is declared directly on <paramref name="targetType" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="targetType" /> 上未直接声明匹配重载时抛出。</para>
        /// </exception>
        public static TDelegate DeclaredMethodDelegate<TDelegate>(
            Type targetType,
            string methodName,
            params Type[] parameterTypes)
            where TDelegate : Delegate
        {
            return MethodDelegate<TDelegate>(DeclaredMethod(targetType, methodName, parameterTypes));
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves a directly declared property getter and creates a delegate for it.</para>
        ///     <para xml:lang="zh-CN">解析直接声明的属性 getter 并为其创建委托。</para>
        /// </summary>
        /// <typeparam name="TTarget">
        ///     <para xml:lang="en">Type that directly declares the property.</para>
        ///     <para xml:lang="zh-CN">直接声明该属性的类型。</para>
        /// </typeparam>
        /// <typeparam name="TDelegate">
        ///     <para xml:lang="en">Delegate type matching the property getter signature.</para>
        ///     <para xml:lang="zh-CN">与属性 getter 签名匹配的委托类型。</para>
        /// </typeparam>
        /// <param name="propertyName">
        ///     <para xml:lang="en">Name of the declared property.</para>
        ///     <para xml:lang="zh-CN">直接声明的属性名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <typeparamref name="TDelegate" /> bound to the property getter.</para>
        ///     <para xml:lang="zh-CN">绑定到属性 getter 的 <typeparamref name="TDelegate" /> 委托。</para>
        /// </returns>
        /// <exception cref="MissingMethodException">
        ///     <para xml:lang="en">Thrown when no matching property getter is declared directly on <typeparamref name="TTarget" />.</para>
        ///     <para xml:lang="zh-CN">当 <typeparamref name="TTarget" /> 上未直接声明匹配的属性 getter 时抛出。</para>
        /// </exception>
        public static TDelegate DeclaredGetterDelegate<TTarget, TDelegate>(string propertyName)
            where TDelegate : Delegate
        {
            return DeclaredGetterDelegate<TDelegate>(typeof(TTarget), propertyName);
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves a directly declared property getter and creates a delegate for it.</para>
        ///     <para xml:lang="zh-CN">解析直接声明的属性 getter 并为其创建委托。</para>
        /// </summary>
        /// <typeparam name="TDelegate">
        ///     <para xml:lang="en">Delegate type matching the property getter signature.</para>
        ///     <para xml:lang="zh-CN">与属性 getter 签名匹配的委托类型。</para>
        /// </typeparam>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type that directly declares the property.</para>
        ///     <para xml:lang="zh-CN">直接声明该属性的类型。</para>
        /// </param>
        /// <param name="propertyName">
        ///     <para xml:lang="en">Name of the declared property.</para>
        ///     <para xml:lang="zh-CN">直接声明的属性名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <typeparamref name="TDelegate" /> bound to the property getter.</para>
        ///     <para xml:lang="zh-CN">绑定到属性 getter 的 <typeparamref name="TDelegate" /> 委托。</para>
        /// </returns>
        /// <exception cref="MissingMethodException">
        ///     <para xml:lang="en">Thrown when no matching property getter is declared directly on <paramref name="targetType" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="targetType" /> 上未直接声明匹配的属性 getter 时抛出。</para>
        /// </exception>
        public static TDelegate DeclaredGetterDelegate<TDelegate>(Type targetType, string propertyName)
            where TDelegate : Delegate
        {
            ArgumentNullException.ThrowIfNull(targetType);
            ArgumentException.ThrowIfNullOrWhiteSpace(propertyName);

            var getter = AccessTools.DeclaredPropertyGetter(targetType, propertyName)
                         ?? throw new MissingMethodException(targetType.FullName, $"get_{propertyName}");
            return MethodDelegate<TDelegate>(getter);
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves a directly declared property setter and creates a delegate for it.</para>
        ///     <para xml:lang="zh-CN">解析直接声明的属性 setter 并为其创建委托。</para>
        /// </summary>
        /// <typeparam name="TTarget">
        ///     <para xml:lang="en">Type that directly declares the property.</para>
        ///     <para xml:lang="zh-CN">直接声明该属性的类型。</para>
        /// </typeparam>
        /// <typeparam name="TDelegate">
        ///     <para xml:lang="en">Delegate type matching the property setter signature.</para>
        ///     <para xml:lang="zh-CN">与属性 setter 签名匹配的委托类型。</para>
        /// </typeparam>
        /// <param name="propertyName">
        ///     <para xml:lang="en">Name of the declared property.</para>
        ///     <para xml:lang="zh-CN">直接声明的属性名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <typeparamref name="TDelegate" /> bound to the property setter.</para>
        ///     <para xml:lang="zh-CN">绑定到属性 setter 的 <typeparamref name="TDelegate" /> 委托。</para>
        /// </returns>
        /// <exception cref="MissingMethodException">
        ///     <para xml:lang="en">Thrown when no matching property setter is declared directly on <typeparamref name="TTarget" />.</para>
        ///     <para xml:lang="zh-CN">当 <typeparamref name="TTarget" /> 上未直接声明匹配的属性 setter 时抛出。</para>
        /// </exception>
        public static TDelegate DeclaredSetterDelegate<TTarget, TDelegate>(string propertyName)
            where TDelegate : Delegate
        {
            return DeclaredSetterDelegate<TDelegate>(typeof(TTarget), propertyName);
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves a directly declared property setter and creates a delegate for it.</para>
        ///     <para xml:lang="zh-CN">解析直接声明的属性 setter 并为其创建委托。</para>
        /// </summary>
        /// <typeparam name="TDelegate">
        ///     <para xml:lang="en">Delegate type matching the property setter signature.</para>
        ///     <para xml:lang="zh-CN">与属性 setter 签名匹配的委托类型。</para>
        /// </typeparam>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type that directly declares the property.</para>
        ///     <para xml:lang="zh-CN">直接声明该属性的类型。</para>
        /// </param>
        /// <param name="propertyName">
        ///     <para xml:lang="en">Name of the declared property.</para>
        ///     <para xml:lang="zh-CN">直接声明的属性名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A <typeparamref name="TDelegate" /> bound to the property setter.</para>
        ///     <para xml:lang="zh-CN">绑定到属性 setter 的 <typeparamref name="TDelegate" /> 委托。</para>
        /// </returns>
        /// <exception cref="MissingMethodException">
        ///     <para xml:lang="en">Thrown when no matching property setter is declared directly on <paramref name="targetType" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="targetType" /> 上未直接声明匹配的属性 setter 时抛出。</para>
        /// </exception>
        public static TDelegate DeclaredSetterDelegate<TDelegate>(Type targetType, string propertyName)
            where TDelegate : Delegate
        {
            ArgumentNullException.ThrowIfNull(targetType);
            ArgumentException.ThrowIfNullOrWhiteSpace(propertyName);

            var setter = AccessTools.DeclaredPropertySetter(targetType, propertyName)
                         ?? throw new MissingMethodException(targetType.FullName, $"set_{propertyName}");
            return MethodDelegate<TDelegate>(setter);
        }

        private static string FormatSignature(string methodName, IReadOnlyList<Type> parameterTypes)
        {
            var parameters = parameterTypes.Count == 0
                ? "no parameters"
                : string.Join(", ", parameterTypes.Select(static type => type.Name));
            return $"{methodName}({parameters})";
        }
    }
}

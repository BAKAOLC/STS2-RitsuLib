using HarmonyLib;

namespace STS2RitsuLib.Patching.Models
{
    /// <summary>
    ///     <para xml:lang="en">Provides factory methods for common <see cref="ModPatchTarget" /> declarations.</para>
    ///     <para xml:lang="zh-CN">提供用于声明常见 <see cref="ModPatchTarget" /> 的工厂方法。</para>
    /// </summary>
    public static class PatchTarget
    {
        /// <summary>
        ///     <para xml:lang="en">Creates a target for a required method resolved by name.</para>
        ///     <para xml:lang="zh-CN">创建按名称解析的必需方法目标。</para>
        /// </summary>
        /// <typeparam name="TTarget">
        ///     <para xml:lang="en">Type that declares or inherits the target method.</para>
        ///     <para xml:lang="zh-CN">声明或继承目标方法的类型。</para>
        /// </typeparam>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the target method.</para>
        ///     <para xml:lang="zh-CN">目标方法的名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A required <see cref="ModPatchTarget" /> resolved by name.</para>
        ///     <para xml:lang="zh-CN">按名称解析的必需 <see cref="ModPatchTarget" />。</para>
        /// </returns>
        public static ModPatchTarget Method<TTarget>(string methodName)
        {
            return Method(typeof(TTarget), methodName);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a target for a required method resolved by name.</para>
        ///     <para xml:lang="zh-CN">创建按名称解析的必需方法目标。</para>
        /// </summary>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type that declares or inherits the target method.</para>
        ///     <para xml:lang="zh-CN">声明或继承目标方法的类型。</para>
        /// </param>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the target method.</para>
        ///     <para xml:lang="zh-CN">目标方法的名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A required <see cref="ModPatchTarget" /> resolved by name.</para>
        ///     <para xml:lang="zh-CN">按名称解析的必需 <see cref="ModPatchTarget" />。</para>
        /// </returns>
        public static ModPatchTarget Method(Type targetType, string methodName)
        {
            return new(targetType, methodName);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a target for a required method with an exact parameter signature.</para>
        ///     <para xml:lang="zh-CN">创建按精确参数签名解析的必需方法目标。</para>
        /// </summary>
        /// <typeparam name="TTarget">
        ///     <para xml:lang="en">Type that declares or inherits the target method.</para>
        ///     <para xml:lang="zh-CN">声明或继承目标方法的类型。</para>
        /// </typeparam>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the target method.</para>
        ///     <para xml:lang="zh-CN">目标方法的名称。</para>
        /// </param>
        /// <param name="parameterTypes">
        ///     <para xml:lang="en">Exact parameter types identifying the overload.</para>
        ///     <para xml:lang="zh-CN">用于定位重载的精确参数类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A required <see cref="ModPatchTarget" /> matching the specified overload.</para>
        ///     <para xml:lang="zh-CN">匹配指定重载的必需 <see cref="ModPatchTarget" />。</para>
        /// </returns>
        public static ModPatchTarget Method<TTarget>(string methodName, params Type[] parameterTypes)
        {
            return Method(typeof(TTarget), methodName, parameterTypes);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a target for a required method with an exact parameter signature.</para>
        ///     <para xml:lang="zh-CN">创建按精确参数签名解析的必需方法目标。</para>
        /// </summary>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type that declares or inherits the target method.</para>
        ///     <para xml:lang="zh-CN">声明或继承目标方法的类型。</para>
        /// </param>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the target method.</para>
        ///     <para xml:lang="zh-CN">目标方法的名称。</para>
        /// </param>
        /// <param name="parameterTypes">
        ///     <para xml:lang="en">Exact parameter types identifying the overload.</para>
        ///     <para xml:lang="zh-CN">用于定位重载的精确参数类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A required <see cref="ModPatchTarget" /> matching the specified overload.</para>
        ///     <para xml:lang="zh-CN">匹配指定重载的必需 <see cref="ModPatchTarget" />。</para>
        /// </returns>
        public static ModPatchTarget Method(Type targetType, string methodName, params Type[] parameterTypes)
        {
            return new(targetType, methodName, parameterTypes);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates an optional method target resolved by name that is ignored if missing.</para>
        ///     <para xml:lang="zh-CN">创建按名称解析且目标缺失时会被忽略的可选方法目标。</para>
        /// </summary>
        /// <typeparam name="TTarget">
        ///     <para xml:lang="en">Type that declares or inherits the target method.</para>
        ///     <para xml:lang="zh-CN">声明或继承目标方法的类型。</para>
        /// </typeparam>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the target method.</para>
        ///     <para xml:lang="zh-CN">目标方法的名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An optional <see cref="ModPatchTarget" /> with <see cref="ModPatchTarget.IgnoreIfMissing" /> set to <see langword="true" />.</para>
        ///     <para xml:lang="zh-CN"><see cref="ModPatchTarget.IgnoreIfMissing" /> 为 <see langword="true" /> 的可选 <see cref="ModPatchTarget" />。</para>
        /// </returns>
        public static ModPatchTarget OptionalMethod<TTarget>(string methodName)
        {
            return OptionalMethod(typeof(TTarget), methodName);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates an optional method target resolved by name that is ignored if missing.</para>
        ///     <para xml:lang="zh-CN">创建按名称解析且目标缺失时会被忽略的可选方法目标。</para>
        /// </summary>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type that declares or inherits the target method.</para>
        ///     <para xml:lang="zh-CN">声明或继承目标方法的类型。</para>
        /// </param>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the target method.</para>
        ///     <para xml:lang="zh-CN">目标方法的名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An optional <see cref="ModPatchTarget" /> with <see cref="ModPatchTarget.IgnoreIfMissing" /> set to <see langword="true" />.</para>
        ///     <para xml:lang="zh-CN"><see cref="ModPatchTarget.IgnoreIfMissing" /> 为 <see langword="true" /> 的可选 <see cref="ModPatchTarget" />。</para>
        /// </returns>
        public static ModPatchTarget OptionalMethod(Type targetType, string methodName)
        {
            return new(targetType, methodName, true);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates an optional method target with an exact parameter signature that is ignored if missing.</para>
        ///     <para xml:lang="zh-CN">创建按精确参数签名解析且目标缺失时会被忽略的可选方法目标。</para>
        /// </summary>
        /// <typeparam name="TTarget">
        ///     <para xml:lang="en">Type that declares or inherits the target method.</para>
        ///     <para xml:lang="zh-CN">声明或继承目标方法的类型。</para>
        /// </typeparam>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the target method.</para>
        ///     <para xml:lang="zh-CN">目标方法的名称。</para>
        /// </param>
        /// <param name="parameterTypes">
        ///     <para xml:lang="en">Exact parameter types identifying the overload.</para>
        ///     <para xml:lang="zh-CN">用于定位重载的精确参数类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An optional <see cref="ModPatchTarget" /> matching the specified overload.</para>
        ///     <para xml:lang="zh-CN">匹配指定重载的可选 <see cref="ModPatchTarget" />。</para>
        /// </returns>
        public static ModPatchTarget OptionalMethod<TTarget>(string methodName, params Type[] parameterTypes)
        {
            return OptionalMethod(typeof(TTarget), methodName, parameterTypes);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates an optional method target with an exact parameter signature that is ignored if missing.</para>
        ///     <para xml:lang="zh-CN">创建按精确参数签名解析且目标缺失时会被忽略的可选方法目标。</para>
        /// </summary>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type that declares or inherits the target method.</para>
        ///     <para xml:lang="zh-CN">声明或继承目标方法的类型。</para>
        /// </param>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the target method.</para>
        ///     <para xml:lang="zh-CN">目标方法的名称。</para>
        /// </param>
        /// <param name="parameterTypes">
        ///     <para xml:lang="en">Exact parameter types identifying the overload.</para>
        ///     <para xml:lang="zh-CN">用于定位重载的精确参数类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An optional <see cref="ModPatchTarget" /> matching the specified overload.</para>
        ///     <para xml:lang="zh-CN">匹配指定重载的可选 <see cref="ModPatchTarget" />。</para>
        /// </returns>
        public static ModPatchTarget OptionalMethod(Type targetType, string methodName, params Type[] parameterTypes)
        {
            return new(targetType, methodName, parameterTypes, true);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a target for a required property getter.</para>
        ///     <para xml:lang="zh-CN">创建必需属性 getter 的目标。</para>
        /// </summary>
        /// <typeparam name="TTarget">
        ///     <para xml:lang="en">Type that declares the target property.</para>
        ///     <para xml:lang="zh-CN">声明目标属性的类型。</para>
        /// </typeparam>
        /// <param name="propertyName">
        ///     <para xml:lang="en">Name of the target property.</para>
        ///     <para xml:lang="zh-CN">目标属性的名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A required <see cref="ModPatchTarget" /> using <see cref="MethodType.Getter" />.</para>
        ///     <para xml:lang="zh-CN">使用 <see cref="MethodType.Getter" /> 的必需 <see cref="ModPatchTarget" />。</para>
        /// </returns>
        public static ModPatchTarget Getter<TTarget>(string propertyName)
        {
            return Getter(typeof(TTarget), propertyName);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a target for a required property getter.</para>
        ///     <para xml:lang="zh-CN">创建必需属性 getter 的目标。</para>
        /// </summary>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type that declares the target property.</para>
        ///     <para xml:lang="zh-CN">声明目标属性的类型。</para>
        /// </param>
        /// <param name="propertyName">
        ///     <para xml:lang="en">Name of the target property.</para>
        ///     <para xml:lang="zh-CN">目标属性的名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A required <see cref="ModPatchTarget" /> using <see cref="MethodType.Getter" />.</para>
        ///     <para xml:lang="zh-CN">使用 <see cref="MethodType.Getter" /> 的必需 <see cref="ModPatchTarget" />。</para>
        /// </returns>
        public static ModPatchTarget Getter(Type targetType, string propertyName)
        {
            return new(targetType, propertyName, MethodType.Getter);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a target for an optional property getter that is ignored if missing.</para>
        ///     <para xml:lang="zh-CN">创建缺失时会被忽略的可选属性 getter 目标。</para>
        /// </summary>
        /// <typeparam name="TTarget">
        ///     <para xml:lang="en">Type that declares the target property.</para>
        ///     <para xml:lang="zh-CN">声明目标属性的类型。</para>
        /// </typeparam>
        /// <param name="propertyName">
        ///     <para xml:lang="en">Name of the target property.</para>
        ///     <para xml:lang="zh-CN">目标属性的名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An optional <see cref="ModPatchTarget" /> using <see cref="MethodType.Getter" />.</para>
        ///     <para xml:lang="zh-CN">使用 <see cref="MethodType.Getter" /> 的可选 <see cref="ModPatchTarget" />。</para>
        /// </returns>
        public static ModPatchTarget OptionalGetter<TTarget>(string propertyName)
        {
            return OptionalGetter(typeof(TTarget), propertyName);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a target for an optional property getter that is ignored if missing.</para>
        ///     <para xml:lang="zh-CN">创建缺失时会被忽略的可选属性 getter 目标。</para>
        /// </summary>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type that declares the target property.</para>
        ///     <para xml:lang="zh-CN">声明目标属性的类型。</para>
        /// </param>
        /// <param name="propertyName">
        ///     <para xml:lang="en">Name of the target property.</para>
        ///     <para xml:lang="zh-CN">目标属性的名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An optional <see cref="ModPatchTarget" /> using <see cref="MethodType.Getter" />.</para>
        ///     <para xml:lang="zh-CN">使用 <see cref="MethodType.Getter" /> 的可选 <see cref="ModPatchTarget" />。</para>
        /// </returns>
        public static ModPatchTarget OptionalGetter(Type targetType, string propertyName)
        {
            return new(targetType, propertyName, null, true, MethodType.Getter);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a target for a required property setter.</para>
        ///     <para xml:lang="zh-CN">创建必需属性 setter 的目标。</para>
        /// </summary>
        /// <typeparam name="TTarget">
        ///     <para xml:lang="en">Type that declares the target property.</para>
        ///     <para xml:lang="zh-CN">声明目标属性的类型。</para>
        /// </typeparam>
        /// <param name="propertyName">
        ///     <para xml:lang="en">Name of the target property.</para>
        ///     <para xml:lang="zh-CN">目标属性的名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A required <see cref="ModPatchTarget" /> using <see cref="MethodType.Setter" />.</para>
        ///     <para xml:lang="zh-CN">使用 <see cref="MethodType.Setter" /> 的必需 <see cref="ModPatchTarget" />。</para>
        /// </returns>
        public static ModPatchTarget Setter<TTarget>(string propertyName)
        {
            return Setter(typeof(TTarget), propertyName);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a target for a required property setter.</para>
        ///     <para xml:lang="zh-CN">创建必需属性 setter 的目标。</para>
        /// </summary>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type that declares the target property.</para>
        ///     <para xml:lang="zh-CN">声明目标属性的类型。</para>
        /// </param>
        /// <param name="propertyName">
        ///     <para xml:lang="en">Name of the target property.</para>
        ///     <para xml:lang="zh-CN">目标属性的名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A required <see cref="ModPatchTarget" /> using <see cref="MethodType.Setter" />.</para>
        ///     <para xml:lang="zh-CN">使用 <see cref="MethodType.Setter" /> 的必需 <see cref="ModPatchTarget" />。</para>
        /// </returns>
        public static ModPatchTarget Setter(Type targetType, string propertyName)
        {
            return new(targetType, propertyName, MethodType.Setter);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a target for an optional property setter that is ignored if missing.</para>
        ///     <para xml:lang="zh-CN">创建缺失时会被忽略的可选属性 setter 目标。</para>
        /// </summary>
        /// <typeparam name="TTarget">
        ///     <para xml:lang="en">Type that declares the target property.</para>
        ///     <para xml:lang="zh-CN">声明目标属性的类型。</para>
        /// </typeparam>
        /// <param name="propertyName">
        ///     <para xml:lang="en">Name of the target property.</para>
        ///     <para xml:lang="zh-CN">目标属性的名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An optional <see cref="ModPatchTarget" /> using <see cref="MethodType.Setter" />.</para>
        ///     <para xml:lang="zh-CN">使用 <see cref="MethodType.Setter" /> 的可选 <see cref="ModPatchTarget" />。</para>
        /// </returns>
        public static ModPatchTarget OptionalSetter<TTarget>(string propertyName)
        {
            return OptionalSetter(typeof(TTarget), propertyName);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a target for an optional property setter that is ignored if missing.</para>
        ///     <para xml:lang="zh-CN">创建缺失时会被忽略的可选属性 setter 目标。</para>
        /// </summary>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type that declares the target property.</para>
        ///     <para xml:lang="zh-CN">声明目标属性的类型。</para>
        /// </param>
        /// <param name="propertyName">
        ///     <para xml:lang="en">Name of the target property.</para>
        ///     <para xml:lang="zh-CN">目标属性的名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An optional <see cref="ModPatchTarget" /> using <see cref="MethodType.Setter" />.</para>
        ///     <para xml:lang="zh-CN">使用 <see cref="MethodType.Setter" /> 的可选 <see cref="ModPatchTarget" />。</para>
        /// </returns>
        public static ModPatchTarget OptionalSetter(Type targetType, string propertyName)
        {
            return new(targetType, propertyName, null, true, MethodType.Setter);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a target for a required constructor with an exact parameter signature.</para>
        ///     <para xml:lang="zh-CN">创建按精确参数签名解析的必需构造函数目标。</para>
        /// </summary>
        /// <typeparam name="TTarget">
        ///     <para xml:lang="en">Type that declares the target constructor.</para>
        ///     <para xml:lang="zh-CN">声明目标构造函数的类型。</para>
        /// </typeparam>
        /// <param name="parameterTypes">
        ///     <para xml:lang="en">Exact parameter types identifying the constructor overload.</para>
        ///     <para xml:lang="zh-CN">用于定位构造函数重载的精确参数类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A required <see cref="ModPatchTarget" /> using <see cref="MethodType.Constructor" />.</para>
        ///     <para xml:lang="zh-CN">使用 <see cref="MethodType.Constructor" /> 的必需 <see cref="ModPatchTarget" />。</para>
        /// </returns>
        public static ModPatchTarget Constructor<TTarget>(params Type[] parameterTypes)
        {
            return Constructor(typeof(TTarget), parameterTypes);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a target for a required constructor with an exact parameter signature.</para>
        ///     <para xml:lang="zh-CN">创建按精确参数签名解析的必需构造函数目标。</para>
        /// </summary>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type that declares the target constructor.</para>
        ///     <para xml:lang="zh-CN">声明目标构造函数的类型。</para>
        /// </param>
        /// <param name="parameterTypes">
        ///     <para xml:lang="en">Exact parameter types identifying the constructor overload.</para>
        ///     <para xml:lang="zh-CN">用于定位构造函数重载的精确参数类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A required <see cref="ModPatchTarget" /> using <see cref="MethodType.Constructor" />.</para>
        ///     <para xml:lang="zh-CN">使用 <see cref="MethodType.Constructor" /> 的必需 <see cref="ModPatchTarget" />。</para>
        /// </returns>
        public static ModPatchTarget Constructor(Type targetType, params Type[] parameterTypes)
        {
            return new(targetType, ".ctor", parameterTypes, false, MethodType.Constructor);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a target for an optional constructor with an exact parameter signature that is ignored if missing.</para>
        ///     <para xml:lang="zh-CN">创建按精确参数签名解析且缺失时会被忽略的可选构造函数目标。</para>
        /// </summary>
        /// <typeparam name="TTarget">
        ///     <para xml:lang="en">Type that declares the target constructor.</para>
        ///     <para xml:lang="zh-CN">声明目标构造函数的类型。</para>
        /// </typeparam>
        /// <param name="parameterTypes">
        ///     <para xml:lang="en">Exact parameter types identifying the constructor overload.</para>
        ///     <para xml:lang="zh-CN">用于定位构造函数重载的精确参数类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An optional <see cref="ModPatchTarget" /> using <see cref="MethodType.Constructor" />.</para>
        ///     <para xml:lang="zh-CN">使用 <see cref="MethodType.Constructor" /> 的可选 <see cref="ModPatchTarget" />。</para>
        /// </returns>
        public static ModPatchTarget OptionalConstructor<TTarget>(params Type[] parameterTypes)
        {
            return OptionalConstructor(typeof(TTarget), parameterTypes);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a target for an optional constructor with an exact parameter signature that is ignored if missing.</para>
        ///     <para xml:lang="zh-CN">创建按精确参数签名解析且缺失时会被忽略的可选构造函数目标。</para>
        /// </summary>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type that declares the target constructor.</para>
        ///     <para xml:lang="zh-CN">声明目标构造函数的类型。</para>
        /// </param>
        /// <param name="parameterTypes">
        ///     <para xml:lang="en">Exact parameter types identifying the constructor overload.</para>
        ///     <para xml:lang="zh-CN">用于定位构造函数重载的精确参数类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An optional <see cref="ModPatchTarget" /> using <see cref="MethodType.Constructor" />.</para>
        ///     <para xml:lang="zh-CN">使用 <see cref="MethodType.Constructor" /> 的可选 <see cref="ModPatchTarget" />。</para>
        /// </returns>
        public static ModPatchTarget OptionalConstructor(Type targetType, params Type[] parameterTypes)
        {
            return new(targetType, ".ctor", parameterTypes, true, MethodType.Constructor);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a target for the compiler-generated <c>MoveNext</c> method of an async method.</para>
        ///     <para xml:lang="zh-CN">创建异步方法中由编译器生成的 <c>MoveNext</c> 方法目标。</para>
        /// </summary>
        /// <typeparam name="TTarget">
        ///     <para xml:lang="en">Type that declares or inherits the outer async method.</para>
        ///     <para xml:lang="zh-CN">声明或继承外层异步方法的类型。</para>
        /// </typeparam>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the outer async method.</para>
        ///     <para xml:lang="zh-CN">外层异步方法的名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A required <see cref="ModPatchTarget" /> using <see cref="MethodType.Async" />.</para>
        ///     <para xml:lang="zh-CN">使用 <see cref="MethodType.Async" /> 的必需 <see cref="ModPatchTarget" />。</para>
        /// </returns>
        public static ModPatchTarget AsyncMethod<TTarget>(string methodName)
        {
            return AsyncMethod(typeof(TTarget), methodName);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a target for the compiler-generated <c>MoveNext</c> method of an async method.</para>
        ///     <para xml:lang="zh-CN">创建异步方法中由编译器生成的 <c>MoveNext</c> 方法目标。</para>
        /// </summary>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type that declares or inherits the outer async method.</para>
        ///     <para xml:lang="zh-CN">声明或继承外层异步方法的类型。</para>
        /// </param>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the outer async method.</para>
        ///     <para xml:lang="zh-CN">外层异步方法的名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A required <see cref="ModPatchTarget" /> using <see cref="MethodType.Async" />.</para>
        ///     <para xml:lang="zh-CN">使用 <see cref="MethodType.Async" /> 的必需 <see cref="ModPatchTarget" />。</para>
        /// </returns>
        public static ModPatchTarget AsyncMethod(Type targetType, string methodName)
        {
            return new(targetType, methodName, MethodType.Async);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a target for the compiler-generated <c>MoveNext</c> method of an async overload with an exact parameter signature.</para>
        ///     <para xml:lang="zh-CN">创建按精确参数签名定位的异步重载中由编译器生成的 <c>MoveNext</c> 方法目标。</para>
        /// </summary>
        /// <typeparam name="TTarget">
        ///     <para xml:lang="en">Type that declares or inherits the outer async method.</para>
        ///     <para xml:lang="zh-CN">声明或继承外层异步方法的类型。</para>
        /// </typeparam>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the outer async method.</para>
        ///     <para xml:lang="zh-CN">外层异步方法的名称。</para>
        /// </param>
        /// <param name="parameterTypes">
        ///     <para xml:lang="en">Exact parameter types identifying the outer async overload.</para>
        ///     <para xml:lang="zh-CN">用于定位外层异步重载的精确参数类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A required <see cref="ModPatchTarget" /> using <see cref="MethodType.Async" />.</para>
        ///     <para xml:lang="zh-CN">使用 <see cref="MethodType.Async" /> 的必需 <see cref="ModPatchTarget" />。</para>
        /// </returns>
        public static ModPatchTarget AsyncMethod<TTarget>(string methodName, params Type[] parameterTypes)
        {
            return AsyncMethod(typeof(TTarget), methodName, parameterTypes);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a target for the compiler-generated <c>MoveNext</c> method of an async overload with an exact parameter signature.</para>
        ///     <para xml:lang="zh-CN">创建按精确参数签名定位的异步重载中由编译器生成的 <c>MoveNext</c> 方法目标。</para>
        /// </summary>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type that declares or inherits the outer async method.</para>
        ///     <para xml:lang="zh-CN">声明或继承外层异步方法的类型。</para>
        /// </param>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the outer async method.</para>
        ///     <para xml:lang="zh-CN">外层异步方法的名称。</para>
        /// </param>
        /// <param name="parameterTypes">
        ///     <para xml:lang="en">Exact parameter types identifying the outer async overload.</para>
        ///     <para xml:lang="zh-CN">用于定位外层异步重载的精确参数类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A required <see cref="ModPatchTarget" /> using <see cref="MethodType.Async" />.</para>
        ///     <para xml:lang="zh-CN">使用 <see cref="MethodType.Async" /> 的必需 <see cref="ModPatchTarget" />。</para>
        /// </returns>
        public static ModPatchTarget AsyncMethod(Type targetType, string methodName, params Type[] parameterTypes)
        {
            return new(targetType, methodName, parameterTypes, MethodType.Async);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a target for the compiler-generated <c>MoveNext</c> method of an iterator.</para>
        ///     <para xml:lang="zh-CN">创建迭代器中由编译器生成的 <c>MoveNext</c> 方法目标。</para>
        /// </summary>
        /// <typeparam name="TTarget">
        ///     <para xml:lang="en">Type that declares or inherits the outer iterator method.</para>
        ///     <para xml:lang="zh-CN">声明或继承外层迭代器方法的类型。</para>
        /// </typeparam>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the outer iterator method.</para>
        ///     <para xml:lang="zh-CN">外层迭代器方法的名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A required <see cref="ModPatchTarget" /> using <see cref="MethodType.Enumerator" />.</para>
        ///     <para xml:lang="zh-CN">使用 <see cref="MethodType.Enumerator" /> 的必需 <see cref="ModPatchTarget" />。</para>
        /// </returns>
        public static ModPatchTarget EnumeratorMethod<TTarget>(string methodName)
        {
            return EnumeratorMethod(typeof(TTarget), methodName);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a target for the compiler-generated <c>MoveNext</c> method of an iterator.</para>
        ///     <para xml:lang="zh-CN">创建迭代器中由编译器生成的 <c>MoveNext</c> 方法目标。</para>
        /// </summary>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type that declares or inherits the outer iterator method.</para>
        ///     <para xml:lang="zh-CN">声明或继承外层迭代器方法的类型。</para>
        /// </param>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the outer iterator method.</para>
        ///     <para xml:lang="zh-CN">外层迭代器方法的名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A required <see cref="ModPatchTarget" /> using <see cref="MethodType.Enumerator" />.</para>
        ///     <para xml:lang="zh-CN">使用 <see cref="MethodType.Enumerator" /> 的必需 <see cref="ModPatchTarget" />。</para>
        /// </returns>
        public static ModPatchTarget EnumeratorMethod(Type targetType, string methodName)
        {
            return new(targetType, methodName, MethodType.Enumerator);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a target for the compiler-generated <c>MoveNext</c> method of an iterator overload with an exact parameter signature.</para>
        ///     <para xml:lang="zh-CN">创建按精确参数签名定位的迭代器重载中由编译器生成的 <c>MoveNext</c> 方法目标。</para>
        /// </summary>
        /// <typeparam name="TTarget">
        ///     <para xml:lang="en">Type that declares or inherits the outer iterator method.</para>
        ///     <para xml:lang="zh-CN">声明或继承外层迭代器方法的类型。</para>
        /// </typeparam>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the outer iterator method.</para>
        ///     <para xml:lang="zh-CN">外层迭代器方法的名称。</para>
        /// </param>
        /// <param name="parameterTypes">
        ///     <para xml:lang="en">Exact parameter types identifying the outer iterator overload.</para>
        ///     <para xml:lang="zh-CN">用于定位外层迭代器重载的精确参数类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A required <see cref="ModPatchTarget" /> using <see cref="MethodType.Enumerator" />.</para>
        ///     <para xml:lang="zh-CN">使用 <see cref="MethodType.Enumerator" /> 的必需 <see cref="ModPatchTarget" />。</para>
        /// </returns>
        public static ModPatchTarget EnumeratorMethod<TTarget>(string methodName, params Type[] parameterTypes)
        {
            return EnumeratorMethod(typeof(TTarget), methodName, parameterTypes);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a target for the compiler-generated <c>MoveNext</c> method of an iterator overload with an exact parameter signature.</para>
        ///     <para xml:lang="zh-CN">创建按精确参数签名定位的迭代器重载中由编译器生成的 <c>MoveNext</c> 方法目标。</para>
        /// </summary>
        /// <param name="targetType">
        ///     <para xml:lang="en">Type that declares or inherits the outer iterator method.</para>
        ///     <para xml:lang="zh-CN">声明或继承外层迭代器方法的类型。</para>
        /// </param>
        /// <param name="methodName">
        ///     <para xml:lang="en">Name of the outer iterator method.</para>
        ///     <para xml:lang="zh-CN">外层迭代器方法的名称。</para>
        /// </param>
        /// <param name="parameterTypes">
        ///     <para xml:lang="en">Exact parameter types identifying the outer iterator overload.</para>
        ///     <para xml:lang="zh-CN">用于定位外层迭代器重载的精确参数类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A required <see cref="ModPatchTarget" /> using <see cref="MethodType.Enumerator" />.</para>
        ///     <para xml:lang="zh-CN">使用 <see cref="MethodType.Enumerator" /> 的必需 <see cref="ModPatchTarget" />。</para>
        /// </returns>
        public static ModPatchTarget EnumeratorMethod(Type targetType, string methodName, params Type[] parameterTypes)
        {
            return new(targetType, methodName, parameterTypes, MethodType.Enumerator);
        }
    }
}

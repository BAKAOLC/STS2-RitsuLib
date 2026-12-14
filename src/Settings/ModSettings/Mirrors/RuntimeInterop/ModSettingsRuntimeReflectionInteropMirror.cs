namespace STS2RitsuLib.Settings
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Exposes registration entry points for runtime-interoperability providers that supply a
    ///         <c>CreateRitsuLibSettingsSchema</c> method and value resolvers without a compile-time dependency from
    ///         RitsuLib to the provider assembly.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供运行时互操作设置提供器的注册入口；提供器通过 <c>CreateRitsuLibSettingsSchema</c> 方法及值解析器提供设置，
    ///         RitsuLib 无需在编译期依赖提供器程序集。
    ///     </para>
    /// </summary>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         Explicit registration evaluates only the requested provider. Reentrant registration requests return zero;
    ///         the outer attempt processes queued explicit providers before it completes normally. Failed providers may
    ///         be retried by a later registration attempt. Global discovery is performed by
    ///         <see cref="TryRegisterMirroredPages" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         显式注册仅执行指定提供器。重入的注册请求返回零，由外层尝试在正常完成前处理排队的显式提供器；
    ///         失败的提供器可在后续注册尝试中重试。<see cref="TryRegisterMirroredPages" /> 执行全局发现。
    ///     </para>
    /// </remarks>
    public static class ModSettingsRuntimeReflectionInteropMirror
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds a provider type name to runtime discovery without immediately registering its mirrored settings
        ///         pages.
        ///     </para>
        ///     <para xml:lang="zh-CN">将提供器类型名加入运行时发现列表，但不立即注册其镜像设置页面。</para>
        /// </summary>
        /// <param name="providerTypeFullName">
        ///     <para xml:lang="en">The fully qualified provider type name.</para>
        ///     <para xml:lang="zh-CN">提供器类型的完全限定名。</para>
        /// </param>
        /// <param name="assemblyName">
        ///     <para xml:lang="en">The optional assembly name used to narrow type resolution.</para>
        ///     <para xml:lang="zh-CN">用于缩小类型解析范围的可选程序集名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when <paramref name="providerTypeFullName" /> is non-empty and accepted;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="providerTypeFullName" /> 非空且被接受时为 <see langword="true" />；否则为
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool RegisterProviderType(string providerTypeFullName, string? assemblyName = null)
        {
            return RuntimeInteropMirrorSource.RegisterProviderType(providerTypeFullName, assemblyName);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds a provider type to runtime discovery without immediately registering its mirrored settings pages.
        ///     </para>
        ///     <para xml:lang="zh-CN">将提供器类型加入运行时发现列表，但不立即注册其镜像设置页面。</para>
        /// </summary>
        /// <param name="providerType">
        ///     <para xml:lang="en">The provider type to register for runtime discovery.</para>
        ///     <para xml:lang="zh-CN">要注册到运行时发现列表的提供器类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when <paramref name="providerType" /> has a valid full name and was accepted;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="providerType" /> 具有有效完全限定名且被接受时为 <see langword="true" />；否则为
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool RegisterProviderType(Type providerType)
        {
            return RuntimeInteropMirrorSource.RegisterProviderType(providerType);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds <typeparamref name="TProvider" /> to runtime discovery without immediately registering its
        ///         mirrored settings pages.
        ///     </para>
        ///     <para xml:lang="zh-CN">将 <typeparamref name="TProvider" /> 加入运行时发现列表，但不立即注册其镜像设置页面。</para>
        /// </summary>
        /// <typeparam name="TProvider">
        ///     <para xml:lang="en">The provider type to register for runtime discovery.</para>
        ///     <para xml:lang="zh-CN">要注册到运行时发现列表的提供器类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when <typeparamref name="TProvider" /> has a valid full name and was accepted;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <typeparamref name="TProvider" /> 具有有效完全限定名且被接受时为 <see langword="true" />；否则为
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool RegisterProviderType<TProvider>()
        {
            return RuntimeInteropMirrorSource.RegisterProviderType<TProvider>();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds a provider type name to runtime discovery and immediately attempts to register mirrored settings
        ///         pages for that provider.
        ///     </para>
        ///     <para xml:lang="zh-CN">将提供器类型名加入运行时发现列表，并立即尝试为该提供器注册镜像设置页面。</para>
        /// </summary>
        /// <param name="providerTypeFullName">
        ///     <para xml:lang="en">The fully qualified provider type name.</para>
        ///     <para xml:lang="zh-CN">提供器类型的完全限定名。</para>
        /// </param>
        /// <param name="assemblyName">
        ///     <para xml:lang="en">The optional assembly name used to narrow type resolution.</para>
        ///     <para xml:lang="zh-CN">用于缩小类型解析范围的可选程序集名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The number of providers that newly registered mirrored pages in this pass, or zero when the request is
        ///         invalid, already processed, failed, or reentrant.
        ///     </para>
        ///     <para xml:lang="zh-CN">本次处理中新增注册了镜像页面的提供器数量；请求无效、已处理、失败或发生重入时返回零。</para>
        /// </returns>
        public static int RegisterProviderTypeAndTryRegister(string providerTypeFullName, string? assemblyName = null)
        {
            return RuntimeInteropMirrorSource.RegisterProviderTypeAndTryRegister(providerTypeFullName, assemblyName);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds a provider type to runtime discovery and immediately attempts to register mirrored settings pages
        ///         for that provider.
        ///     </para>
        ///     <para xml:lang="zh-CN">将提供器类型加入运行时发现列表，并立即尝试为该提供器注册镜像设置页面。</para>
        /// </summary>
        /// <param name="providerType">
        ///     <para xml:lang="en">The provider type to register and evaluate.</para>
        ///     <para xml:lang="zh-CN">要注册并执行的提供器类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The number of providers that newly registered mirrored pages in this pass, or zero when the type is
        ///         invalid, already processed, failed, or reentrant.
        ///     </para>
        ///     <para xml:lang="zh-CN">本次处理中新增注册了镜像页面的提供器数量；类型无效、已处理、失败或发生重入时返回零。</para>
        /// </returns>
        public static int RegisterProviderTypeAndTryRegister(Type providerType)
        {
            return RuntimeInteropMirrorSource.RegisterProviderTypeAndTryRegister(providerType);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds <typeparamref name="TProvider" /> to runtime discovery and immediately attempts to register
        ///         mirrored settings pages for that provider.
        ///     </para>
        ///     <para xml:lang="zh-CN">将 <typeparamref name="TProvider" /> 加入运行时发现列表，并立即尝试为该提供器注册镜像设置页面。</para>
        /// </summary>
        /// <typeparam name="TProvider">
        ///     <para xml:lang="en">The provider type to register and evaluate.</para>
        ///     <para xml:lang="zh-CN">要注册并执行的提供器类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The number of providers that newly registered mirrored pages in this pass, or zero when the type is
        ///         invalid, already processed, failed, or reentrant.
        ///     </para>
        ///     <para xml:lang="zh-CN">本次处理中新增注册了镜像页面的提供器数量；类型无效、已处理、失败或发生重入时返回零。</para>
        /// </returns>
        public static int RegisterProviderTypeAndTryRegister<TProvider>()
        {
            return RuntimeInteropMirrorSource.RegisterProviderTypeAndTryRegister<TProvider>();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Discovers assembly-declared and runtime-registered interoperability providers and attempts to register
        ///         mirrored settings pages for every unprocessed provider.
        ///     </para>
        ///     <para xml:lang="zh-CN">发现程序集声明及运行时注册的所有互操作提供器，并尝试为尚未处理的提供器注册镜像设置页面。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The number of providers that newly registered mirrored pages in this pass, or zero if none registered
        ///         or if the call is reentrant.
        ///     </para>
        ///     <para xml:lang="zh-CN">本次处理中新增注册了镜像页面的提供器数量；未注册任何页面或发生重入时返回零。</para>
        /// </returns>
        public static int TryRegisterMirroredPages()
        {
            return RuntimeInteropMirrorSource.TryRegisterMirroredPages();
        }
    }
}

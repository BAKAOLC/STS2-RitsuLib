using System.Collections.Concurrent;
using MegaCrit.Sts2.Core.Logging;

namespace STS2RitsuLib.Patching.Core
{
    /// <summary>
    ///     <para xml:lang="en">Provides a thread-safe registry mapping patch types to their owning <see cref="Logger" /> instances.</para>
    ///     <para xml:lang="zh-CN">提供将补丁类型映射到其所属 <see cref="Logger" /> 实例的线程安全注册表。</para>
    /// </summary>
    public static class PatchLog
    {
        private static readonly ConcurrentDictionary<Type, Logger> Registry = new();

        /// <summary>
        ///     <para xml:lang="en">Associates <paramref name="logger" /> with <paramref name="patchType" />, replacing any previous binding.</para>
        ///     <para xml:lang="zh-CN">将 <paramref name="logger" /> 绑定到 <paramref name="patchType" />，并替换原有绑定。</para>
        /// </summary>
        /// <param name="patchType">
        ///     <para xml:lang="en">Patch type to associate with the logger.</para>
        ///     <para xml:lang="zh-CN">要绑定日志器的补丁类型。</para>
        /// </param>
        /// <param name="logger">
        ///     <para xml:lang="en">Logger instance to use for <paramref name="patchType" />.</para>
        ///     <para xml:lang="zh-CN">供 <paramref name="patchType" /> 使用的日志器实例。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="patchType" /> or <paramref name="logger" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="patchType" /> 或 <paramref name="logger" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public static void Bind(Type patchType, Logger logger)
        {
            ArgumentNullException.ThrowIfNull(patchType);
            ArgumentNullException.ThrowIfNull(logger);

            Registry[patchType] = logger;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Resolves the logger bound to <paramref name="patchType" />, falling back to <see cref="RitsuLibFramework.Logger" />
        ///         when none is bound.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         解析绑定到 <paramref name="patchType" /> 的日志器；若未绑定，则回退到 <see cref="RitsuLibFramework.Logger" />。
        ///     </para>
        /// </summary>
        /// <param name="patchType">
        ///     <para xml:lang="en">Patch type whose logger should be retrieved.</para>
        ///     <para xml:lang="zh-CN">要获取日志器的补丁类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The logger bound to <paramref name="patchType" />, or <see cref="RitsuLibFramework.Logger" /> if unbound.</para>
        ///     <para xml:lang="zh-CN">绑定到 <paramref name="patchType" /> 的日志器；未绑定时返回 <see cref="RitsuLibFramework.Logger" />。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="patchType" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="patchType" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public static Logger For(Type patchType)
        {
            ArgumentNullException.ThrowIfNull(patchType);
            return Registry.TryGetValue(patchType, out var logger)
                ? logger
                : RitsuLibFramework.Logger;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Resolves the logger bound to <typeparamref name="TPatch" />, falling back to <see cref="RitsuLibFramework.Logger" />
        ///         when none is bound.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         解析绑定到 <typeparamref name="TPatch" /> 的日志器；若未绑定，则回退到 <see cref="RitsuLibFramework.Logger" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="TPatch">
        ///     <para xml:lang="en">Patch type whose logger should be retrieved.</para>
        ///     <para xml:lang="zh-CN">要获取日志器的补丁类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">The logger bound to <typeparamref name="TPatch" />, or <see cref="RitsuLibFramework.Logger" /> if unbound.</para>
        ///     <para xml:lang="zh-CN">绑定到 <typeparamref name="TPatch" /> 的日志器；未绑定时返回 <see cref="RitsuLibFramework.Logger" />。</para>
        /// </returns>
        public static Logger For<TPatch>()
        {
            return For(typeof(TPatch));
        }
    }
}

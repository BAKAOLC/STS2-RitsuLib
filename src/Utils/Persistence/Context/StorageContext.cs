using System.Collections.Immutable;

namespace STS2RitsuLib.Utils.Persistence.Context
{
    /// <summary>
    ///     <para xml:lang="en">Carries extensible storage-addressing values alongside persistence operations.</para>
    ///     <para xml:lang="zh-CN">在持久化操作中携带可扩展的存储寻址值。</para>
    /// </summary>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         This type is intentionally generic because some <see cref="SaveScope" /> values may require
    ///         additional addressing information, such as a run fingerprint. Add each new value as a
    ///         <see cref="StorageContextKey{TValue}" /> rather than another method parameter.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         此类型刻意保持通用，因为部分 <see cref="SaveScope" /> 值可能需要额外的寻址信息，例如一局游戏的指纹。应以
    ///         <see cref="StorageContextKey{TValue}" /> 表示每个新增值，而不是继续增加方法参数。
    ///     </para>
    /// </remarks>
    public sealed class StorageContext
    {
        private readonly ImmutableDictionary<string, object?> _values;

        private StorageContext(ImmutableDictionary<string, object?> values)
        {
            _values = values;
        }

        /// <summary>
        ///     <para xml:lang="en">Shared empty <see cref="StorageContext" /> instance containing no values.</para>
        ///     <para xml:lang="zh-CN">不包含任何值的共享空 <see cref="StorageContext" /> 实例。</para>
        /// </summary>
        public static StorageContext Empty { get; } = new(ImmutableDictionary<string, object?>.Empty);

        /// <summary>
        ///     <para xml:lang="en">Attempts to retrieve the typed value associated with <paramref name="key" />.</para>
        ///     <para xml:lang="zh-CN">尝试获取与 <paramref name="key" /> 关联的强类型值。</para>
        /// </summary>
        /// <typeparam name="TValue">
        ///     <para xml:lang="en">Value type associated with <paramref name="key" />.</para>
        ///     <para xml:lang="zh-CN">与 <paramref name="key" /> 关联的值类型。</para>
        /// </typeparam>
        /// <param name="key">
        ///     <para xml:lang="en">Context key to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的上下文键。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the stored <typeparamref name="TValue" />;
        ///         otherwise, receives the default value of <typeparamref name="TValue" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当此方法返回 <see langword="true" /> 时接收存储的 <typeparamref name="TValue" />；否则接收
        ///         <typeparamref name="TValue" /> 的默认值。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when <paramref name="key" /> exists and its stored value is a
        ///         <typeparamref name="TValue" />; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="key" /> 存在且其存储值类型为 <typeparamref name="TValue" /> 时返回
        ///         <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="key" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="key" /> 为 <see langword="null" /> 时引发。</para>
        /// </exception>
        public bool TryGet<TValue>(StorageContextKey<TValue> key, out TValue value)
        {
            ArgumentNullException.ThrowIfNull(key);
            if (_values.TryGetValue(key.Id, out var raw) && raw is TValue typed)
            {
                value = typed;
                return true;
            }

            value = default!;
            return false;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns a new <see cref="StorageContext" /> with <paramref name="value" /> stored under
        ///         <paramref name="key" />, replacing any prior entry for that key.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回一个新的 <see cref="StorageContext" />，在 <paramref name="key" /> 下存储
        ///         <paramref name="value" />，并替换该键原有的值。
        ///     </para>
        /// </summary>
        /// <typeparam name="TValue">
        ///     <para xml:lang="en">Value type associated with <paramref name="key" />.</para>
        ///     <para xml:lang="zh-CN">与 <paramref name="key" /> 关联的值类型。</para>
        /// </typeparam>
        /// <param name="key">
        ///     <para xml:lang="en">Context key under which to store <paramref name="value" />.</para>
        ///     <para xml:lang="zh-CN">用于存储 <paramref name="value" /> 的上下文键。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">Value to associate with <paramref name="key" />.</para>
        ///     <para xml:lang="zh-CN">要与 <paramref name="key" /> 关联的值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new immutable <see cref="StorageContext" /> containing the updated entry.</para>
        ///     <para xml:lang="zh-CN">包含更新后条目的新不可变 <see cref="StorageContext" />。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="key" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="key" /> 为 <see langword="null" /> 时引发。</para>
        /// </exception>
        public StorageContext With<TValue>(StorageContextKey<TValue> key, TValue value)
        {
            ArgumentNullException.ThrowIfNull(key);
            return new(_values.SetItem(key.Id, value));
        }

        /// <summary>
        ///     <para xml:lang="en">Returns a new <see cref="StorageContext" /> without <paramref name="key" />.</para>
        ///     <para xml:lang="zh-CN">返回一个不含 <paramref name="key" /> 的新 <see cref="StorageContext" />。</para>
        /// </summary>
        /// <typeparam name="TValue">
        ///     <para xml:lang="en">Value type associated with <paramref name="key" />.</para>
        ///     <para xml:lang="zh-CN">与 <paramref name="key" /> 关联的值类型。</para>
        /// </typeparam>
        /// <param name="key">
        ///     <para xml:lang="en">Context key to remove from the returned context.</para>
        ///     <para xml:lang="zh-CN">要从返回上下文中移除的上下文键。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new immutable <see cref="StorageContext" /> with <paramref name="key" /> removed.</para>
        ///     <para xml:lang="zh-CN">已移除 <paramref name="key" /> 的新不可变 <see cref="StorageContext" />。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="key" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="key" /> 为 <see langword="null" /> 时引发。</para>
        /// </exception>
        public StorageContext Without<TValue>(StorageContextKey<TValue> key)
        {
            ArgumentNullException.ThrowIfNull(key);
            return new(_values.Remove(key.Id));
        }
    }
}

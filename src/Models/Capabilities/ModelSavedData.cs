using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.Models.Capabilities
{
    /// <summary>
    ///     <para xml:lang="en">Provides a handle for a typed model-saved-data slot.</para>
    ///     <para xml:lang="zh-CN">提供类型化模型保存数据槽位的句柄。</para>
    /// </summary>
    /// <typeparam name="TTarget">
    ///     <para xml:lang="en">Model type that owns values stored in this slot.</para>
    ///     <para xml:lang="zh-CN">拥有此槽位所存数据的模型类型。</para>
    /// </typeparam>
    /// <typeparam name="TPayload">
    ///     <para xml:lang="en">Serializable payload type stored per model instance.</para>
    ///     <para xml:lang="zh-CN">按模型实例存储的可序列化载荷类型。</para>
    /// </typeparam>
    public sealed class ModelSavedData<TTarget, TPayload>
        where TTarget : AbstractModel
        where TPayload : class, new()
    {
        private readonly StoredModelSavedDataSlot<TTarget, TPayload> _slot;

        internal ModelSavedData(StoredModelSavedDataSlot<TTarget, TPayload> slot)
        {
            _slot = slot;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the current value, creating it with the default factory when necessary.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取当前值；必要时使用默认工厂创建。
        ///     </para>
        /// </summary>
        /// <param name="model">
        ///     <para xml:lang="en">Model instance whose saved value is retrieved or initialized.</para>
        ///     <para xml:lang="zh-CN">要获取或初始化保存值的模型实例。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The existing or newly created <typeparamref name="TPayload" /> instance.</para>
        ///     <para xml:lang="zh-CN">已存在或新创建的 <typeparamref name="TPayload" /> 实例。</para>
        /// </returns>
        public TPayload Get(TTarget model)
        {
            return _slot.GetOrCreate(model);
        }

        /// <summary>
        ///     <para xml:lang="en">Attempts to get an existing value without creating one.</para>
        ///     <para xml:lang="zh-CN">尝试获取已有值，但不创建新值。</para>
        /// </summary>
        /// <param name="model">
        ///     <para xml:lang="en">Model instance to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的模型实例。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the stored payload; otherwise
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <see langword="true" /> 时接收已保存的载荷实例；否则为 <see langword="null" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="model" /> has a stored value; otherwise
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若 <paramref name="model" /> 已有保存值则返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool TryGet(TTarget model, out TPayload value)
        {
            return _slot.TryGet(model, out value);
        }

        /// <summary>
        ///     <para xml:lang="en">Sets the value for <paramref name="model" />.</para>
        ///     <para xml:lang="zh-CN">设置 <paramref name="model" /> 的值。</para>
        /// </summary>
        /// <param name="model">
        ///     <para xml:lang="en">Model instance whose saved value is replaced.</para>
        ///     <para xml:lang="zh-CN">要设置保存值的模型实例。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">Payload instance to store and mark dirty.</para>
        ///     <para xml:lang="zh-CN">要存储并标记为脏的载荷实例。</para>
        /// </param>
        public void Set(TTarget model, TPayload value)
        {
            _slot.Set(model, value);
        }

        /// <summary>
        ///     <para xml:lang="en">Marks the current value dirty after an in-place mutation.</para>
        ///     <para xml:lang="zh-CN">在原地修改后将当前值标记为脏。</para>
        /// </summary>
        /// <param name="model">
        ///     <para xml:lang="en">Model instance whose stored payload was mutated in place.</para>
        ///     <para xml:lang="zh-CN">已原地修改保存载荷的模型实例。</para>
        /// </param>
        public void MarkDirty(TTarget model)
        {
            _slot.MarkDirty(model);
        }

        /// <summary>
        ///     <para xml:lang="en">Removes the saved value from <paramref name="model" />.</para>
        ///     <para xml:lang="zh-CN">从 <paramref name="model" /> 移除保存值。</para>
        /// </summary>
        /// <param name="model">
        ///     <para xml:lang="en">Model instance whose saved value should be removed.</para>
        ///     <para xml:lang="zh-CN">要移除保存值的模型实例。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a stored value was removed; otherwise <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         成功移除了已有保存值时返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool Remove(TTarget model)
        {
            return _slot.Remove(model);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Invokes <paramref name="mutate" /> and writes the value back as dirty even if the callback throws.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         调用 <paramref name="mutate" />；即使回调抛出异常，也会将该值写回并标记为脏。
        ///     </para>
        /// </summary>
        /// <param name="model">
        ///     <para xml:lang="en">Model instance whose saved payload is mutated.</para>
        ///     <para xml:lang="zh-CN">要修改保存载荷的模型实例。</para>
        /// </param>
        /// <param name="mutate">
        ///     <para xml:lang="en">Callback that mutates the retrieved or newly created payload instance.</para>
        ///     <para xml:lang="zh-CN">用于修改所获取或新建载荷实例的回调委托。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The mutated <typeparamref name="TPayload" /> instance.</para>
        ///     <para xml:lang="zh-CN">修改后的 <typeparamref name="TPayload" /> 实例。</para>
        /// </returns>
        public TPayload Modify(TTarget model, Action<TPayload> mutate)
        {
            ArgumentNullException.ThrowIfNull(mutate);
            var value = _slot.GetOrCreate(model);
            try
            {
                mutate(value);
            }
            finally
            {
                _slot.Set(model, value);
            }

            return value;
        }
    }
}

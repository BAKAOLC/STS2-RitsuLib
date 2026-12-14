using System.Diagnostics.CodeAnalysis;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Saves.Runs;
#if STS2_AT_LEAST_0_109_0
using SavedPropertyCache = MegaCrit.Sts2.Core.Multiplayer.Serialization.ModelIdSerializationCache;

#else
using SavedPropertyCache = MegaCrit.Sts2.Core.Saves.Runs.SavedPropertiesTypeCache;
#endif

namespace STS2RitsuLib.Utils
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Stores mod-attached state on arbitrary reference objects and bridges it through
    ///         <see cref="SavedProperties" /> for models that participate in vanilla save serialization.
    ///     </para>
    ///     <para xml:lang="zh-CN">在任意引用对象上存储模组附加状态，并通过 <see cref="SavedProperties" /> 接入参与原版存档序列化的模型。</para>
    /// </summary>
    /// <typeparam name="TKey">
    ///     <para xml:lang="en">
    ///         Reference type of objects that own the attached state; models participating in vanilla save
    ///         serialization export and import their entries automatically.
    ///     </para>
    ///     <para xml:lang="zh-CN">持有附加状态的引用类型；参与原版存档序列化的模型会自动导出和导入其条目。</para>
    /// </typeparam>
    /// <typeparam name="TValue">
    ///     <para xml:lang="en">
    ///         <see cref="SavedProperties" />-compatible value type (<c>int</c>, <c>bool</c>, <c>string</c>,
    ///         <see cref="ModelId" />, <c>int[]</c>, <see cref="SerializableCard" />, <c>SerializableCard[]</c>,
    ///         <c>List&lt;SerializableCard&gt;</c>, enum, or enum array).
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         与 <see cref="SavedProperties" /> 兼容的值类型（<c>int</c>、<c>bool</c>、<c>string</c>、<see cref="ModelId" />、
    ///         <c>int[]</c>、<see cref="SerializableCard" />、<c>SerializableCard[]</c>、<c>List&lt;SerializableCard&gt;</c>、
    ///         枚举或枚举数组）。
    ///     </para>
    /// </typeparam>
    public sealed class SavedAttachedState<TKey, TValue> where TKey : class
    {
        private readonly AttachedState<TKey, TValue> _table;

        /// <summary>
        ///     <para xml:lang="en">Creates persisted attached state using an optional parameterless factory for default values.</para>
        ///     <para xml:lang="zh-CN">使用可选的无参工厂创建具有默认值的持久化附加状态。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">
        ///         Non-empty property suffix combined with the <typeparamref name="TKey" /> type name to form a unique
        ///         persisted property key.
        ///     </para>
        ///     <para xml:lang="zh-CN">非空属性后缀，与 <typeparamref name="TKey" /> 类型名组合以构成唯一的持久化属性键。</para>
        /// </param>
        /// <param name="defaultValueFactory">
        ///     <para xml:lang="en">
        ///         Optional parameterless factory producing initial values for missing keys, or <see langword="null" />
        ///         to use the default value of <typeparamref name="TValue" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">为缺失键生成初始值的可选无参工厂；为 <see langword="null" /> 时使用 <typeparamref name="TValue" /> 的默认值。</para>
        /// </param>
        /// <param name="order">
        ///     <para xml:lang="en">Deterministic serialization ordering key relative to other saved attached states; smaller values run first.</para>
        ///     <para xml:lang="zh-CN">相对于其他持久化附加状态的确定性序列化排序键；较小值优先。</para>
        /// </param>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">Thrown when <paramref name="name" /> is <see langword="null" />, empty, or whitespace.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="name" /> 为 <see langword="null" />、空字符串或仅包含空白字符时引发。</para>
        /// </exception>
        /// <exception cref="NotSupportedException">
        ///     <para xml:lang="en">Thrown when <typeparamref name="TValue" /> is not supported by <see cref="SavedProperties" />.</para>
        ///     <para xml:lang="zh-CN">当 <typeparamref name="TValue" /> 不受 <see cref="SavedProperties" /> 支持时引发。</para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         Thrown when the resulting persisted property key is already registered or registration occurs after
        ///         saved-property cache finalization.
        ///     </para>
        ///     <para xml:lang="zh-CN">当生成的持久化属性键已注册，或在存档属性缓存定型之后才注册时引发。</para>
        /// </exception>
        public SavedAttachedState(string name, Func<TValue>? defaultValueFactory = null, int order = 0)
            : this(name, _ => defaultValueFactory != null ? defaultValueFactory() : default!, order)
        {
        }

        /// <summary>
        ///     <para xml:lang="en">Creates persisted attached state using an optional per-key factory for default values.</para>
        ///     <para xml:lang="zh-CN">使用可选的按键工厂创建具有默认值的持久化附加状态。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">
        ///         Non-empty property suffix combined with the <typeparamref name="TKey" /> type name to form a unique
        ///         persisted property key.
        ///     </para>
        ///     <para xml:lang="zh-CN">非空属性后缀，与 <typeparamref name="TKey" /> 类型名组合以构成唯一的持久化属性键。</para>
        /// </param>
        /// <param name="valueFactory">
        ///     <para xml:lang="en">
        ///         Optional per-key factory producing initial values for missing keys, or <see langword="null" /> to
        ///         use the default value of <typeparamref name="TValue" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">为缺失键生成初始值的可选按键工厂；为 <see langword="null" /> 时使用 <typeparamref name="TValue" /> 的默认值。</para>
        /// </param>
        /// <param name="order">
        ///     <para xml:lang="en">Deterministic serialization ordering key relative to other saved attached states; smaller values run first.</para>
        ///     <para xml:lang="zh-CN">相对于其他持久化附加状态的确定性序列化排序键；较小值优先。</para>
        /// </param>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">Thrown when <paramref name="name" /> is <see langword="null" />, empty, or whitespace.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="name" /> 为 <see langword="null" />、空字符串或仅包含空白字符时引发。</para>
        /// </exception>
        /// <exception cref="NotSupportedException">
        ///     <para xml:lang="en">Thrown when <typeparamref name="TValue" /> is not supported by <see cref="SavedProperties" />.</para>
        ///     <para xml:lang="zh-CN">当 <typeparamref name="TValue" /> 不受 <see cref="SavedProperties" /> 支持时引发。</para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         Thrown when the resulting persisted property key is already registered or registration occurs after
        ///         saved-property cache finalization.
        ///     </para>
        ///     <para xml:lang="zh-CN">当生成的持久化属性键已注册，或在存档属性缓存定型之后才注册时引发。</para>
        /// </exception>
        public SavedAttachedState(string name, Func<TKey, TValue>? valueFactory, int order = 0)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            SavedAttachedStateRegistry.ValidateSupportedType(typeof(TValue));

            _table = new(valueFactory);
            var registration = new SavedAttachedStateRegistration<TKey, TValue>(typeof(TKey).Name + "_" + name, order,
                this);
            SavedAttachedStateRegistry.Register(registration);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Accesses the attached value for <paramref name="key" />; reading delegates to
        ///         <see cref="GetOrCreate" /> and writing delegates to <see cref="Set" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">访问 <paramref name="key" /> 的附加值；读取时调用 <see cref="GetOrCreate" />，写入时调用 <see cref="Set" />。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Target object owning the attached value.</para>
        ///     <para xml:lang="zh-CN">持有附加值的目标对象。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Existing or newly created value attached to <paramref name="key" />.</para>
        ///     <para xml:lang="zh-CN">附加到 <paramref name="key" /> 的现有值或新创建的值。</para>
        /// </returns>
        public TValue this[TKey key]
        {
            get => GetOrCreate(key);
            set => Set(key, value);
        }

        /// <summary>
        ///     <para xml:lang="en">Determines whether an entry exists for <paramref name="key" /> without creating one.</para>
        ///     <para xml:lang="zh-CN">确定 <paramref name="key" /> 是否存在条目，但不创建条目。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Target object to inspect.</para>
        ///     <para xml:lang="zh-CN">要检查的目标对象。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if an entry exists for <paramref name="key" />; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="key" /> 存在条目时返回 <see langword="true" />；否则返回 <see langword="false" />。</para>
        /// </returns>
        public bool ContainsKey(TKey key)
        {
            return _table.ContainsKey(key);
        }

        /// <summary>
        ///     <para xml:lang="en">Adds an entry for <paramref name="key" /> if absent.</para>
        ///     <para xml:lang="zh-CN">如果 <paramref name="key" /> 缺少条目，则添加条目。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Target object to associate with <paramref name="value" />.</para>
        ///     <para xml:lang="zh-CN">要与 <paramref name="value" /> 关联的目标对象。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">Value to attach when no entry currently exists for <paramref name="key" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="key" /> 尚无条目时要附加的值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the entry was added; <see langword="false" /> if <paramref name="key" />
        ///         already had a value.
        ///     </para>
        ///     <para xml:lang="zh-CN">成功添加条目时返回 <see langword="true" />；<paramref name="key" /> 已有值时返回 <see langword="false" />。</para>
        /// </returns>
        public bool TryAdd(TKey key, TValue value)
        {
            return _table.TryAdd(key, value);
        }

        /// <summary>
        ///     <para xml:lang="en">Adds an entry for <paramref name="key" />.</para>
        ///     <para xml:lang="zh-CN">为 <paramref name="key" /> 添加条目。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Target object to associate with <paramref name="value" />.</para>
        ///     <para xml:lang="zh-CN">要与 <paramref name="value" /> 关联的目标对象。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">Value to attach to <paramref name="key" />.</para>
        ///     <para xml:lang="zh-CN">要附加到 <paramref name="key" /> 的值。</para>
        /// </param>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">An entry for <paramref name="key" /> already exists.</para>
        ///     <para xml:lang="zh-CN"><paramref name="key" /> 的条目已存在。</para>
        /// </exception>
        public void Add(TKey key, TValue value)
        {
            _table.Add(key, value);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the existing value for <paramref name="key" /> or adds <paramref name="value" /> and
        ///         returns it.
        ///     </para>
        ///     <para xml:lang="zh-CN">返回 <paramref name="key" /> 的现有值；不存在时添加并返回 <paramref name="value" />。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Target object to look up or attach state to.</para>
        ///     <para xml:lang="zh-CN">要查找或附加状态的目标对象。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">Value to store and return when <paramref name="key" /> has no existing entry.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="key" /> 尚无条目时存储并返回的值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Existing or newly added value attached to <paramref name="key" />.</para>
        ///     <para xml:lang="zh-CN">附加到 <paramref name="key" /> 的现有值或新添加的值。</para>
        /// </returns>
        public TValue GetOrAdd(TKey key, TValue value)
        {
            return _table.GetOrAdd(key, value);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the existing value for <paramref name="key" /> or creates one with
        ///         <paramref name="valueFactory" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">返回 <paramref name="key" /> 的现有值；不存在时使用 <paramref name="valueFactory" /> 创建一个。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Target object to look up or attach state to.</para>
        ///     <para xml:lang="zh-CN">要查找或附加状态的目标对象。</para>
        /// </param>
        /// <param name="valueFactory">
        ///     <para xml:lang="en">Factory invoked to produce a value when <paramref name="key" /> has no existing entry.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="key" /> 尚无条目时调用以生成值的工厂。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Existing or newly created value attached to <paramref name="key" />.</para>
        ///     <para xml:lang="zh-CN">附加到 <paramref name="key" /> 的现有值或新创建的值。</para>
        /// </returns>
        public TValue GetOrAdd(TKey key, Func<TKey, TValue> valueFactory)
        {
            return _table.GetOrAdd(key, valueFactory);
        }

        /// <summary>
        ///     <para xml:lang="en">Returns the existing value for <paramref name="key" /> or creates and stores one.</para>
        ///     <para xml:lang="zh-CN">返回 <paramref name="key" /> 的现有值；不存在时创建并存储一个。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Target object to look up or initialize using the configured factory.</para>
        ///     <para xml:lang="zh-CN">要查找或使用已配置工厂初始化的目标对象。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Existing or newly initialized value attached to <paramref name="key" />.</para>
        ///     <para xml:lang="zh-CN">附加到 <paramref name="key" /> 的现有值或新初始化的值。</para>
        /// </returns>
        public TValue GetOrCreate(TKey key)
        {
            return _table.GetOrCreate(key);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the value for <paramref name="key" /> if present; otherwise the default value of
        ///         <typeparamref name="TValue" /> without creating an entry.
        ///     </para>
        ///     <para xml:lang="zh-CN">存在时返回 <paramref name="key" /> 的值；否则返回 <typeparamref name="TValue" /> 的默认值，且不创建条目。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Target object to query.</para>
        ///     <para xml:lang="zh-CN">要查询的目标对象。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Attached value if present; otherwise the default value of <typeparamref name="TValue" />.</para>
        ///     <para xml:lang="zh-CN">存在时返回附加值；否则返回 <typeparamref name="TValue" /> 的默认值。</para>
        /// </returns>
        public TValue? GetValueOrDefault(TKey key)
        {
            return _table.GetValueOrDefault(key);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the value for <paramref name="key" /> if present; otherwise
        ///         <paramref name="defaultValue" /> without creating an entry.
        ///     </para>
        ///     <para xml:lang="zh-CN">存在时返回 <paramref name="key" /> 的值；否则返回 <paramref name="defaultValue" />，且不创建条目。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Target object to query.</para>
        ///     <para xml:lang="zh-CN">要查询的目标对象。</para>
        /// </param>
        /// <param name="defaultValue">
        ///     <para xml:lang="en">Fallback value returned when <paramref name="key" /> has no attached entry.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="key" /> 没有附加条目时返回的回退值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Attached value if present; otherwise <paramref name="defaultValue" />.</para>
        ///     <para xml:lang="zh-CN">存在时返回附加值；否则返回 <paramref name="defaultValue" />。</para>
        /// </returns>
        public TValue GetValueOrDefault(TKey key, TValue defaultValue)
        {
            return _table.GetValueOrDefault(key, defaultValue);
        }

        /// <summary>
        ///     <para xml:lang="en">Attempts to read the attached value without creating it.</para>
        ///     <para xml:lang="zh-CN">尝试读取附加值，但不创建它。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Target object to query.</para>
        ///     <para xml:lang="zh-CN">要查询的目标对象。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the attached value; otherwise, receives
        ///         the default value of <typeparamref name="TValue" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当此方法返回 <see langword="true" /> 时接收附加值；否则接收 <typeparamref name="TValue" /> 的默认值。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if an entry exists for <paramref name="key" />; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="key" /> 存在条目时返回 <see langword="true" />；否则返回 <see langword="false" />。</para>
        /// </returns>
        public bool TryGetValue(TKey key, [MaybeNullWhen(false)] out TValue value)
        {
            return _table.TryGetValue(key, out value);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Stores <paramref name="value" /> for <paramref name="key" />, replacing any existing entry, and
        ///         returns the value.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <paramref name="key" /> 存储 <paramref name="value" />，替换任何现有条目，并返回该值。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Target object to associate with <paramref name="value" />.</para>
        ///     <para xml:lang="zh-CN">要与 <paramref name="value" /> 关联的目标对象。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">Value to store for <paramref name="key" />.</para>
        ///     <para xml:lang="zh-CN">要为 <paramref name="key" /> 存储的值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The stored <paramref name="value" />.</para>
        ///     <para xml:lang="zh-CN">已存储的 <paramref name="value" />。</para>
        /// </returns>
        public TValue Set(TKey key, TValue value)
        {
            return _table.Set(key, value);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Updates the stored value using <paramref name="updater" />, creating the entry first when
        ///         absent.
        ///     </para>
        ///     <para xml:lang="zh-CN">使用 <paramref name="updater" /> 更新已存储值；条目不存在时会先创建。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Target object whose attached value will be updated.</para>
        ///     <para xml:lang="zh-CN">要更新其附加值的目标对象。</para>
        /// </param>
        /// <param name="updater">
        ///     <para xml:lang="en">Transform function receiving the current value and returning the replacement value.</para>
        ///     <para xml:lang="zh-CN">接收当前值并返回替换值的转换函数。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The updated value stored for <paramref name="key" />.</para>
        ///     <para xml:lang="zh-CN">为 <paramref name="key" /> 存储的更新后值。</para>
        /// </returns>
        public TValue Update(TKey key, Func<TValue, TValue> updater)
        {
            return _table.Update(key, updater);
        }

        /// <summary>
        ///     <para xml:lang="en">Removes any value attached to <paramref name="key" />.</para>
        ///     <para xml:lang="zh-CN">移除附加到 <paramref name="key" /> 的任何值。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Target object whose attached entry should be removed.</para>
        ///     <para xml:lang="zh-CN">要移除其附加条目的目标对象。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if an entry was removed; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">成功移除条目时返回 <see langword="true" />；否则返回 <see langword="false" />。</para>
        /// </returns>
        public bool Remove(TKey key)
        {
            return _table.Remove(key);
        }

        /// <summary>
        ///     <para xml:lang="en">Removes the value attached to <paramref name="key" /> if present.</para>
        ///     <para xml:lang="zh-CN">存在时移除附加到 <paramref name="key" /> 的值。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Target object whose attached entry should be removed.</para>
        ///     <para xml:lang="zh-CN">要移除其附加条目的目标对象。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the removed value; otherwise, receives
        ///         the default value of <typeparamref name="TValue" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当此方法返回 <see langword="true" /> 时接收被移除的值；否则接收 <typeparamref name="TValue" /> 的默认值。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if an entry was removed; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">成功移除条目时返回 <see langword="true" />；否则返回 <see langword="false" />。</para>
        /// </returns>
        public bool TryRemove(TKey key, [MaybeNullWhen(false)] out TValue value)
        {
            return _table.TryRemove(key, out value);
        }

        /// <summary>
        ///     <para xml:lang="en">Removes all in-memory entries without unregistering the persisted field or altering disk data.</para>
        ///     <para xml:lang="zh-CN">移除所有内存条目，但不注销持久化字段，也不更改磁盘数据。</para>
        /// </summary>
        public void Clear()
        {
            _table.Clear();
        }

        private sealed class SavedAttachedStateRegistration<TSavedKey, TSavedValue>(
            string name,
            int order,
            SavedAttachedState<TSavedKey, TSavedValue> owner) : ISavedAttachedState where TSavedKey : class
        {
            public string Name { get; } = name;

            public int Order { get; } = order;

            public Type TargetType { get; } = typeof(TSavedKey);

            public bool Export(object model, SavedProperties props)
            {
                return SavedAttachedStateRegistry.AddToProperties(
                    props,
                    Name,
                    owner.GetOrCreate((TSavedKey)model));
            }

            public void Import(object model, SavedProperties props)
            {
                if (SavedAttachedStateRegistry.TryGetFromProperties<TSavedValue>(props, Name, out var value))
                    owner.Set((TSavedKey)model, value!);
            }
        }
    }

    internal interface ISavedAttachedState
    {
        string Name { get; }
        int Order { get; }
        Type TargetType { get; }
        bool Export(object model, SavedProperties props);
        void Import(object model, SavedProperties props);
    }

    internal static class SavedAttachedStateRegistry
    {
        private static readonly Lock SyncRoot = new();
        private static readonly List<ISavedAttachedState> RegisteredStates = [];
        private static readonly HashSet<string> RegisteredNames = [];
        private static Dictionary<Type, ISavedAttachedState[]> _statesByModelType = [];
        private static bool _hasAnyStates;
        private static bool _propertyNamesFinalized;

        private static readonly HashSet<Type> SupportedTypes =
        [
            typeof(int),
            typeof(bool),
            typeof(string),
            typeof(ModelId),
            typeof(int[]),
            typeof(SerializableCard),
            typeof(SerializableCard[]),
            typeof(List<SerializableCard>),
        ];

        internal static void Register(ISavedAttachedState state)
        {
            ArgumentNullException.ThrowIfNull(state);

            lock (SyncRoot)
            {
                ThrowIfPropertyNamesFinalized(state.Name);
                if (!RegisteredNames.Add(state.Name))
                    throw new InvalidOperationException($"SavedAttachedState name is not unique: {state.Name}");

                RegisteredStates.Add(state);
                RegisteredStates.Sort(static (a, b) =>
                {
                    var orderCompare = a.Order.CompareTo(b.Order);
                    return orderCompare != 0 ? orderCompare : string.CompareOrdinal(a.Name, b.Name);
                });
                Volatile.Write(ref _hasAnyStates, true);
                Volatile.Write(ref _statesByModelType, []);
            }
        }

        internal static void RegisterPropertyName(string name)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);

            lock (SyncRoot)
            {
                ThrowIfPropertyNamesFinalized(name);
                RegisteredNames.Add(name);
            }
        }

        internal static IReadOnlyList<string> FinalizePropertyNameRegistration(bool injectIntoBaseGameCache = true)
        {
            string[] names;
            lock (SyncRoot)
            {
                if (_propertyNamesFinalized)
                    return [];

                _propertyNamesFinalized = true;
                names =
                [
                    .. RegisteredNames
                        .OrderBy(static name => name, StringComparer.Ordinal),
                ];
            }

            // ReSharper disable once InvertIf
            if (injectIntoBaseGameCache)
                foreach (var name in names)
                    InjectNameIntoBaseGameCache(name);

            return names;
        }

        internal static IReadOnlyList<ISavedAttachedState> GetStatesForModel(object model)
        {
            ArgumentNullException.ThrowIfNull(model);

            if (!Volatile.Read(ref _hasAnyStates))
                return [];

            var modelType = model.GetType();
            var cache = Volatile.Read(ref _statesByModelType);
            if (cache.TryGetValue(modelType, out var states))
                return states;

            lock (SyncRoot)
            {
                cache = Volatile.Read(ref _statesByModelType);
                if (cache.TryGetValue(modelType, out states))
                    return states;

                states = [.. RegisteredStates.Where(state => state.TargetType.IsAssignableFrom(modelType))];
                var updatedCache = new Dictionary<Type, ISavedAttachedState[]>(cache)
                {
                    [modelType] = states,
                };
                Volatile.Write(ref _statesByModelType, updatedCache);
                return states;
            }
        }

        internal static void ValidateSupportedType(Type type)
        {
            ArgumentNullException.ThrowIfNull(type);
            if (SupportedTypes.Contains(type) || type.IsEnum || (type.IsArray && type.GetElementType()?.IsEnum == true))
                return;

            throw new NotSupportedException(
                $"SavedAttachedState uses unsupported type {type.Name}. Only SavedProperties-compatible value types are supported.");
        }

        internal static bool AddToProperties(SavedProperties props, string name, object? value)
        {
            switch (value)
            {
                case null:
                    return false;
                case int i:
                    (props.ints ??= []).Add(new(name, i));
                    return true;
                case bool b:
                    (props.bools ??= []).Add(new(name, b));
                    return true;
                case string s:
                    (props.strings ??= []).Add(new(name, s));
                    return true;
                case Enum e:
                    (props.ints ??= []).Add(new(name, Convert.ToInt32(e)));
                    return true;
                case ModelId modelId:
                    (props.modelIds ??= []).Add(new(name, modelId));
                    return true;
                case SerializableCard card:
                    (props.cards ??= []).Add(new(name, card));
                    return true;
                case int[] ints:
                    (props.intArrays ??= []).Add(new(name, ints));
                    return true;
                case Enum[] enums:
                    (props.intArrays ??= []).Add(new(name, [.. enums.Select(Convert.ToInt32)]));
                    return true;
                case SerializableCard[] cardArray:
                    (props.cardArrays ??= []).Add(new(name, cardArray));
                    return true;
                case List<SerializableCard> cardList:
                    (props.cardArrays ??= []).Add(new(name, [.. cardList]));
                    return true;
                default:
                    return false;
            }
        }

        internal static bool TryGetFromProperties<T>(SavedProperties props, string name, out T? value)
        {
            value = default;

            if (typeof(T) == typeof(int) || typeof(T).IsEnum)
            {
                var found = props.ints?.FirstOrDefault(p => p.name == name);
                if (found == null) return false;

                value = typeof(T).IsEnum
                    ? (T)Enum.ToObject(typeof(T), found.Value.value)
                    : (T)(object)found.Value.value;
                return true;
            }

            if (typeof(T) == typeof(bool))
            {
                var found = props.bools?.FirstOrDefault(p => p.name == name);
                if (found == null) return false;

                value = (T)(object)found.Value.value;
                return true;
            }

            if (typeof(T) == typeof(string))
            {
                var found = props.strings?.FirstOrDefault(p => p.name == name);
                if (found == null) return false;

                value = (T)(object)found.Value.value;
                return true;
            }

            if (typeof(T) == typeof(ModelId))
            {
                var found = props.modelIds?.FirstOrDefault(p => p.name == name);
                if (found == null) return false;

                value = (T)(object)found.Value.value;
                return true;
            }

            if (typeof(T) == typeof(int[]) || (typeof(T).IsArray && typeof(T).GetElementType()?.IsEnum == true))
            {
                var found = props.intArrays?.FirstOrDefault(p => p.name == name);
                if (found == null) return false;

                if (typeof(T).IsArray && typeof(T).GetElementType()?.IsEnum == true)
                {
                    var enumType = typeof(T).GetElementType()!;
                    var enumArray = Array.CreateInstance(enumType, found.Value.value.Length);
                    for (var i = 0; i < found.Value.value.Length; i++)
                        enumArray.SetValue(Enum.ToObject(enumType, found.Value.value[i]), i);
                    value = (T)(object)enumArray;
                }
                else
                {
                    value = (T)(object)found.Value.value;
                }

                return true;
            }

            if (typeof(T) == typeof(SerializableCard))
            {
                var found = props.cards?.FirstOrDefault(p => p.name == name);
                if (found == null) return false;

                value = (T)(object)found.Value.value;
                return true;
            }

            if (typeof(T) != typeof(SerializableCard[]) && typeof(T) != typeof(List<SerializableCard>)) return false;
            {
                var found = props.cardArrays?.FirstOrDefault(p => p.name == name);
                if (found == null) return false;

                value = typeof(T) == typeof(List<SerializableCard>)
                    ? (T)(object)found.Value.value.ToList()
                    : (T)(object)found.Value.value;
                return true;
            }
        }

        private static void InjectNameIntoBaseGameCache(string name)
        {
            var propertyToId = AccessTools.StaticFieldRefAccess<Dictionary<string, int>>(
                typeof(SavedPropertyCache),
                "_propertyNameToNetIdMap");
            var idToProperty = AccessTools.StaticFieldRefAccess<List<string>>(
                typeof(SavedPropertyCache),
                "_netIdToPropertyNameMap");

            if (propertyToId.ContainsKey(name))
                throw new InvalidOperationException(
                    $"SavedAttachedState name is not unique in the saved-property net-id cache: {name}");

            propertyToId[name] = idToProperty.Count;
            idToProperty.Add(name);

            var newBitSize = (int)Math.Ceiling(Math.Log2(idToProperty.Count));
#if STS2_AT_LEAST_0_109_0
            AccessTools.Property(typeof(SavedPropertyCache), nameof(SavedPropertyCache.PropertyIdBitSize))
#else
            AccessTools.Property(typeof(SavedPropertyCache), nameof(SavedPropertyCache.NetIdBitSize))
#endif
                ?.SetValue(null, newBitSize);
        }

        private static void ThrowIfPropertyNamesFinalized(string name)
        {
            if (_propertyNamesFinalized)
                throw new InvalidOperationException(
                    $"SavedProperties extension property name '{name}' was registered after saved-property cache finalization. " +
                    "Register SavedAttachedState and ModelSavedData during mod type discovery or mod initialization.");
        }
    }
}

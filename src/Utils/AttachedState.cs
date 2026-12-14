using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace STS2RitsuLib.Utils
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Stores mod-attached state on arbitrary reference objects without subclassing or boxing through
    ///         <c>object</c> APIs.
    ///     </para>
    ///     <para xml:lang="zh-CN">在任意引用对象上存储模组附加状态，无需子类化，也无需通过 <c>object</c> API 装箱。</para>
    /// </summary>
    /// <typeparam name="TKey">
    ///     <para xml:lang="en">Reference type of the host object that owns the attached state.</para>
    ///     <para xml:lang="zh-CN">持有附加状态的宿主引用类型。</para>
    /// </typeparam>
    /// <typeparam name="TValue">
    ///     <para xml:lang="en">Type of the attached state value.</para>
    ///     <para xml:lang="zh-CN">附加状态值的类型。</para>
    /// </typeparam>
    /// <remarks>
    ///     <para xml:lang="en">Entries follow the key object's lifetime. Callers must explicitly clear state when a live key is reused for a new combat, run, or UI binding.</para>
    ///     <para xml:lang="zh-CN">条目随键对象的生命周期保留。仍存活的键被复用于新战斗、新一局游戏或新界面绑定时，调用方必须显式清理状态。</para>
    /// </remarks>
    /// <param name="valueFactory">
    ///     <para xml:lang="en">Optional per-key factory; when <see langword="null" />, lazily created values use <c>default(TValue)</c>.</para>
    ///     <para xml:lang="zh-CN">可选的按键工厂；为 <see langword="null" /> 时，惰性创建的值使用 <c>default(TValue)</c>。</para>
    /// </param>
    [TypeForwardedFrom("STS2-RitsuLib.Runtime, Version=0.6.2.0, Culture=neutral, PublicKeyToken=null")]
    public sealed class AttachedState<TKey, TValue>(Func<TKey, TValue>? valueFactory)
        where TKey : class
    {
        private readonly ConditionalWeakTable<TKey, Box> _table = [];
        private readonly Func<TKey, TValue> _valueFactory = valueFactory ?? (_ => default!);

        /// <summary>
        ///     <para xml:lang="en">Creates state storage using an optional parameterless factory for default values.</para>
        ///     <para xml:lang="zh-CN">使用可选的无参工厂创建状态存储，用于按需生成默认值。</para>
        /// </summary>
        /// <param name="defaultValueFactory">
        ///     <para xml:lang="en">
        ///         Optional parameterless factory invoked to create initial values; when <see langword="null" />,
        ///         lazily created values use <c>default(TValue)</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的无参工厂，用于创建初始值；为 <see langword="null" /> 时，惰性创建的值使用 <c>default(TValue)</c>。</para>
        /// </param>
        public AttachedState(Func<TValue>? defaultValueFactory = null)
            : this(_ => defaultValueFactory != null ? defaultValueFactory() : default!)
        {
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the attached value for <paramref name="key" />, creating it on first read via
        ///         <see cref="GetOrCreate" />, or stores a replacement value via <see cref="Set" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         读取 <paramref name="key" /> 的附加值（首次读取时通过 <see cref="GetOrCreate" /> 创建），或通过
        ///         <see cref="Set" /> 写入替换值。
        ///     </para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Host object whose attached state is accessed.</para>
        ///     <para xml:lang="zh-CN">要访问其附加状态的宿主对象。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The existing or newly created value attached to <paramref name="key" />.</para>
        ///     <para xml:lang="zh-CN">附加到 <paramref name="key" /> 的现有值或新创建值。</para>
        /// </returns>
        public TValue this[TKey key]
        {
            get => GetOrCreate(key);
            set => Set(key, value);
        }

        /// <summary>
        ///     <para xml:lang="en">Determines whether an entry exists for <paramref name="key" /> without creating one.</para>
        ///     <para xml:lang="zh-CN">检查 <paramref name="key" /> 是否已存在条目，且不会创建新条目。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Host object to check.</para>
        ///     <para xml:lang="zh-CN">要检查的宿主对象。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if an entry exists for <paramref name="key" />; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">如果 <paramref name="key" /> 存在条目则为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public bool ContainsKey(TKey key)
        {
            ArgumentNullException.ThrowIfNull(key);
            return _table.TryGetValue(key, out _);
        }

        /// <summary>
        ///     <para xml:lang="en">Adds an entry for <paramref name="key" /> if absent.</para>
        ///     <para xml:lang="zh-CN">在 <paramref name="key" /> 尚未关联条目时添加新条目。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Host object to attach the value to.</para>
        ///     <para xml:lang="zh-CN">要附加值的宿主对象。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">Value to store when no entry exists.</para>
        ///     <para xml:lang="zh-CN">尚无条目时要存储的值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the entry was added; <see langword="false" /> if
        ///         <paramref name="key" /> already had a value.
        ///     </para>
        ///     <para xml:lang="zh-CN">成功添加条目时为 <see langword="true" />；<paramref name="key" /> 已有值时为 <see langword="false" />。</para>
        /// </returns>
        public bool TryAdd(TKey key, TValue value)
        {
            ArgumentNullException.ThrowIfNull(key);
            return _table.TryAdd(key, new(value));
        }

        /// <summary>
        ///     <para xml:lang="en">Adds an entry for <paramref name="key" />.</para>
        ///     <para xml:lang="zh-CN">为 <paramref name="key" /> 添加条目。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Host object to attach the value to.</para>
        ///     <para xml:lang="zh-CN">要附加值的宿主对象。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">Value to attach.</para>
        ///     <para xml:lang="zh-CN">要附加的值。</para>
        /// </param>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">An entry for <paramref name="key" /> already exists.</para>
        ///     <para xml:lang="zh-CN"><paramref name="key" /> 的条目已存在。</para>
        /// </exception>
        public void Add(TKey key, TValue value)
        {
            ArgumentNullException.ThrowIfNull(key);
            if (!_table.TryAdd(key, new(value)))
                throw new ArgumentException("An item with the same key has already been added.", nameof(key));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the existing value for <paramref name="key" />, or adds <paramref name="value" /> and
        ///         returns it.
        ///     </para>
        ///     <para xml:lang="zh-CN">返回 <paramref name="key" /> 的现有值；不存在时添加并返回 <paramref name="value" />。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Host object to look up or attach to.</para>
        ///     <para xml:lang="zh-CN">要查找或附加状态的宿主对象。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">Value to store if <paramref name="key" /> has no entry.</para>
        ///     <para xml:lang="zh-CN"><paramref name="key" /> 无条目时要存储的值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The existing or newly added value for <paramref name="key" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="key" /> 对应的现有值或新添加值。</para>
        /// </returns>
        public TValue GetOrAdd(TKey key, TValue value)
        {
            ArgumentNullException.ThrowIfNull(key);
            return _table.GetValue(key, _ => new(value)).Value;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the existing value for <paramref name="key" />, or creates and stores one using
        ///         <paramref name="valueFactory" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">返回 <paramref name="key" /> 的现有值；不存在时使用 <paramref name="valueFactory" /> 创建并存储一个新值。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Host object to look up or attach to.</para>
        ///     <para xml:lang="zh-CN">要查找或附加状态的宿主对象。</para>
        /// </param>
        /// <param name="valueFactory">
        ///     <para xml:lang="en">Factory invoked to produce a value when <paramref name="key" /> has no entry.</para>
        ///     <para xml:lang="zh-CN"><paramref name="key" /> 无条目时用于生成值的工厂委托。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The existing or newly created value for <paramref name="key" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="key" /> 对应的现有值或新创建值。</para>
        /// </returns>
        public TValue GetOrAdd(TKey key, Func<TKey, TValue> valueFactory)
        {
            ArgumentNullException.ThrowIfNull(key);
            ArgumentNullException.ThrowIfNull(valueFactory);
            return _table.GetValue(key, k => new(valueFactory(k))).Value;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the existing value for <paramref name="key" />, or creates and stores one using the
        ///         configured factory.
        ///     </para>
        ///     <para xml:lang="zh-CN">返回 <paramref name="key" /> 的现有值；不存在时使用已配置的工厂创建并存储一个新值。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Host object to look up or attach to.</para>
        ///     <para xml:lang="zh-CN">要查找或附加状态的宿主对象。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The existing or newly created value for <paramref name="key" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="key" /> 对应的现有值或新创建值。</para>
        /// </returns>
        public TValue GetOrCreate(TKey key)
        {
            ArgumentNullException.ThrowIfNull(key);
            return _table.GetValue(key, k => new(_valueFactory(k))).Value;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the value for <paramref name="key" /> if present without creating an entry; otherwise,
        ///         returns <c>default(TValue)</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">存在时返回 <paramref name="key" /> 的附加值而不创建条目；否则返回 <c>default(TValue)</c>。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Host object to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的宿主对象。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The attached value when present; otherwise, <c>default(TValue)</c>.</para>
        ///     <para xml:lang="zh-CN">存在条目时返回附加值；否则返回 <c>default(TValue)</c>。</para>
        /// </returns>
        public TValue? GetValueOrDefault(TKey key)
        {
            ArgumentNullException.ThrowIfNull(key);
            return TryGetValue(key, out var value) ? value : default;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the value for <paramref name="key" /> if present without creating an entry; otherwise,
        ///         returns <paramref name="defaultValue" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">存在时返回 <paramref name="key" /> 的附加值而不创建条目；否则返回 <paramref name="defaultValue" />。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Host object to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的宿主对象。</para>
        /// </param>
        /// <param name="defaultValue">
        ///     <para xml:lang="en">Fallback value returned when <paramref name="key" /> has no entry.</para>
        ///     <para xml:lang="zh-CN"><paramref name="key" /> 无条目时返回的回退值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The attached value when present; otherwise, <paramref name="defaultValue" />.</para>
        ///     <para xml:lang="zh-CN">存在条目时返回附加值；否则返回 <paramref name="defaultValue" />。</para>
        /// </returns>
        public TValue GetValueOrDefault(TKey key, TValue defaultValue)
        {
            ArgumentNullException.ThrowIfNull(key);
            return TryGetValue(key, out var value) ? value : defaultValue;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Attempts to read the attached value for <paramref name="key" /> without creating an entry.
        ///     </para>
        ///     <para xml:lang="zh-CN">尝试读取 <paramref name="key" /> 的附加值，且不会创建条目。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Host object to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的宿主对象。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">
        ///         When this method returns, contains the attached value if found; otherwise,
        ///         <c>default(TValue)</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">此方法返回时，若找到则包含附加值；否则为 <c>default(TValue)</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if an entry existed for <paramref name="key" />; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">如果 <paramref name="key" /> 存在条目则为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public bool TryGetValue(TKey key, [MaybeNullWhen(false)] out TValue value)
        {
            ArgumentNullException.ThrowIfNull(key);

            if (_table.TryGetValue(key, out var box))
            {
                value = box.Value;
                return true;
            }

            value = default!;
            return false;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Stores <paramref name="value" /> for <paramref name="key" />, replacing any existing entry, and
        ///         returns the stored value.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <paramref name="key" /> 存储 <paramref name="value" />，替换任何现有条目，并返回该值。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Host object to attach the value to.</para>
        ///     <para xml:lang="zh-CN">要附加值的宿主对象。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">Value to store.</para>
        ///     <para xml:lang="zh-CN">要存储的值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The stored <paramref name="value" />.</para>
        ///     <para xml:lang="zh-CN">已存储的 <paramref name="value" />。</para>
        /// </returns>
        public TValue Set(TKey key, TValue value)
        {
            ArgumentNullException.ThrowIfNull(key);
            _table.AddOrUpdate(key, new(value));
            return value;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Updates the stored value for <paramref name="key" /> using <paramref name="updater" />, creating
        ///         the entry first when absent.
        ///     </para>
        ///     <para xml:lang="zh-CN">使用 <paramref name="updater" /> 更新 <paramref name="key" /> 的已存储值；条目不存在时会先创建。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Host object whose attached state is updated.</para>
        ///     <para xml:lang="zh-CN">要更新其附加状态的宿主对象。</para>
        /// </param>
        /// <param name="updater">
        ///     <para xml:lang="en">
        ///         Transformation function that receives the current value and produces the replacement value.
        ///     </para>
        ///     <para xml:lang="zh-CN">接收当前值并生成替换值的转换函数。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The updated value stored for <paramref name="key" />.</para>
        ///     <para xml:lang="zh-CN">为 <paramref name="key" /> 存储的更新后值。</para>
        /// </returns>
        public TValue Update(TKey key, Func<TValue, TValue> updater)
        {
            ArgumentNullException.ThrowIfNull(updater);
            var updated = updater(GetOrCreate(key));
            return Set(key, updated);
        }

        /// <summary>
        ///     <para xml:lang="en">Removes any value attached to <paramref name="key" />.</para>
        ///     <para xml:lang="zh-CN">移除附加到 <paramref name="key" /> 的值。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Host object whose attached entry should be removed.</para>
        ///     <para xml:lang="zh-CN">要移除附加条目的宿主对象。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if an entry was removed; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">成功移除条目时为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public bool Remove(TKey key)
        {
            ArgumentNullException.ThrowIfNull(key);
            return _table.Remove(key);
        }

        /// <summary>
        ///     <para xml:lang="en">Removes and returns the value attached to <paramref name="key" /> if present.</para>
        ///     <para xml:lang="zh-CN">若存在附加到 <paramref name="key" /> 的值，则将其移除并返回。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Host object whose attached entry should be removed.</para>
        ///     <para xml:lang="zh-CN">要移除附加条目的宿主对象。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">
        ///         When this method returns, contains the removed value if an entry existed; otherwise,
        ///         <c>default(TValue)</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">此方法返回时，若原条目存在则包含被移除的值；否则为 <c>default(TValue)</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if an entry was removed; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">成功移除条目时为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public bool TryRemove(TKey key, [MaybeNullWhen(false)] out TValue value)
        {
            ArgumentNullException.ThrowIfNull(key);

            if (!_table.TryGetValue(key, out var box))
            {
                value = default!;
                return false;
            }

            var extracted = box.Value;
            if (!_table.Remove(key))
            {
                value = default!;
                return false;
            }

            value = extracted;
            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Removes all entries from the table without affecting live <typeparamref name="TKey" />
        ///         instances.
        ///     </para>
        ///     <para xml:lang="zh-CN">移除表中的所有条目，但不影响仍存活的 <typeparamref name="TKey" /> 实例。</para>
        /// </summary>
        public void Clear()
        {
            _table.Clear();
        }

        private sealed class Box(TValue value)
        {
            public TValue Value { get; } = value;
        }
    }
}

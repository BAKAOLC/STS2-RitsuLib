using System.Collections;
using MegaCrit.Sts2.Core.Random;

namespace STS2RitsuLib.Utils
{
    /// <summary>
    ///     <para xml:lang="en">Optional contract for items that supply their own selection weight.</para>
    ///     <para xml:lang="zh-CN">供元素自行提供抽取权重的可选契约。</para>
    /// </summary>
    public interface IWeightedValue
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Positive relative weight used by <see cref="WeightedList{T}" /> when no explicit weight is
        ///         supplied.
        ///     </para>
        ///     <para xml:lang="zh-CN">未提供显式权重时，供 <see cref="WeightedList{T}" /> 使用的正相对权重。</para>
        /// </summary>
        int Weight { get; }
    }

    /// <summary>
    ///     <para xml:lang="en">Weighted random list with optional draw-without-replacement support.</para>
    ///     <para xml:lang="zh-CN">支持可选不放回抽取的加权随机列表。</para>
    /// </summary>
    /// <typeparam name="T">
    ///     <para xml:lang="en">Type of elements stored in and drawn from the list.</para>
    ///     <para xml:lang="zh-CN">列表中存储并用于抽取的元素类型。</para>
    /// </typeparam>
    public class WeightedList<T> : IList<T>
    {
        private readonly List<Entry> _entries = [];

        /// <summary>
        ///     <para xml:lang="en">Sum of all entry weights, or zero when the list is empty.</para>
        ///     <para xml:lang="zh-CN">所有条目权重之和；列表为空时为 0。</para>
        /// </summary>
        public int TotalWeight { get; private set; }

        /// <inheritdoc />
        public bool IsReadOnly => false;

        /// <inheritdoc />
        public int Count => _entries.Count;

        /// <inheritdoc />
        /// <remarks>
        ///     <para xml:lang="en">
        ///         Assigning a new element replaces the stored value while preserving the entry's existing weight.
        ///     </para>
        ///     <para xml:lang="zh-CN">设置新元素时会替换存储的值，但保留该条目原有的权重。</para>
        /// </remarks>
        public T this[int index]
        {
            get => _entries[index].Value;
            set => _entries[index] = new(value, _entries[index].Weight);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Appends <paramref name="item" /> using <see cref="IWeightedValue.Weight" /> when implemented, or
        ///         weight 1 otherwise.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         追加 <paramref name="item" />；若其实现了 <see cref="IWeightedValue" />，则使用其
        ///         <see cref="IWeightedValue.Weight" />，否则使用权重 1。
        ///     </para>
        /// </summary>
        /// <param name="item">
        ///     <para xml:lang="en">Element to append to the list.</para>
        ///     <para xml:lang="zh-CN">要追加到列表末尾的元素。</para>
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en">
        ///         <paramref name="item" /> implements <see cref="IWeightedValue" /> and supplies a non-positive
        ///         weight.
        ///     </para>
        ///     <para xml:lang="zh-CN"><paramref name="item" /> 实现了 <see cref="IWeightedValue" /> 且提供了非正权重。</para>
        /// </exception>
        /// <exception cref="OverflowException">
        ///     <para xml:lang="en">The resulting total weight exceeds <see cref="int.MaxValue" />.</para>
        ///     <para xml:lang="zh-CN">相加后的总权重超过 <see cref="int.MaxValue" />。</para>
        /// </exception>
        public void Add(T item)
        {
            Add(item, item is IWeightedValue weighted ? weighted.Weight : 1);
        }

        /// <inheritdoc />
        public void Clear()
        {
            _entries.Clear();
            TotalWeight = 0;
        }

        /// <inheritdoc />
        public bool Contains(T item)
        {
            return _entries.Any(entry => EqualityComparer<T>.Default.Equals(entry.Value, item));
        }

        /// <inheritdoc />
        public void CopyTo(T[] array, int arrayIndex)
        {
            _entries.Select(entry => entry.Value).ToList().CopyTo(array, arrayIndex);
        }

        /// <inheritdoc />
        public IEnumerator<T> GetEnumerator()
        {
            return _entries.Select(entry => entry.Value).GetEnumerator();
        }

        /// <inheritdoc />
        public int IndexOf(T item)
        {
            for (var i = 0; i < _entries.Count; i++)
                if (EqualityComparer<T>.Default.Equals(_entries[i].Value, item))
                    return i;

            return -1;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Inserts <paramref name="item" /> at <paramref name="index" /> using
        ///         <see cref="IWeightedValue.Weight" /> when implemented, or weight 1 otherwise.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在 <paramref name="index" /> 处插入 <paramref name="item" />；若其实现了
        ///         <see cref="IWeightedValue" />，则使用其 <see cref="IWeightedValue.Weight" />，否则使用权重 1。
        ///     </para>
        /// </summary>
        /// <param name="index">
        ///     <para xml:lang="en">Zero-based index at which to insert the element.</para>
        ///     <para xml:lang="zh-CN">插入元素的从零开始的索引。</para>
        /// </param>
        /// <param name="item">
        ///     <para xml:lang="en">Element to insert into the list.</para>
        ///     <para xml:lang="zh-CN">要插入到列表中的元素。</para>
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en">
        ///         <paramref name="index" /> is less than zero or greater than <see cref="Count" />, or
        ///         <paramref name="item" /> implements <see cref="IWeightedValue" /> and supplies a non-positive
        ///         weight.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="index" /> 小于 0 或大于 <see cref="Count" />，或 <paramref name="item" /> 实现了
        ///         <see cref="IWeightedValue" /> 且提供了非正权重。
        ///     </para>
        /// </exception>
        /// <exception cref="OverflowException">
        ///     <para xml:lang="en">The resulting total weight exceeds <see cref="int.MaxValue" />.</para>
        ///     <para xml:lang="zh-CN">相加后的总权重超过 <see cref="int.MaxValue" />。</para>
        /// </exception>
        public void Insert(int index, T item)
        {
            Insert(index, item, item is IWeightedValue weighted ? weighted.Weight : 1);
        }

        /// <inheritdoc />
        public bool Remove(T item)
        {
            var index = IndexOf(item);
            if (index < 0)
                return false;

            RemoveAt(index);
            return true;
        }

        /// <inheritdoc />
        public void RemoveAt(int index)
        {
            var entry = _entries[index];
            _entries.RemoveAt(index);
            TotalWeight -= entry.Weight;
        }

        /// <inheritdoc />
        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        /// <summary>
        ///     <para xml:lang="en">Appends <paramref name="item" /> with an explicit positive <paramref name="weight" />.</para>
        ///     <para xml:lang="zh-CN">以显式的正权重 <paramref name="weight" /> 追加 <paramref name="item" />。</para>
        /// </summary>
        /// <param name="item">
        ///     <para xml:lang="en">Element to append to the list.</para>
        ///     <para xml:lang="zh-CN">要追加到列表末尾的元素。</para>
        /// </param>
        /// <param name="weight">
        ///     <para xml:lang="en">Positive relative selection weight assigned to the entry.</para>
        ///     <para xml:lang="zh-CN">分配给该条目的正相对抽取权重。</para>
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en"><paramref name="weight" /> is less than or equal to zero.</para>
        ///     <para xml:lang="zh-CN"><paramref name="weight" /> 小于或等于 0。</para>
        /// </exception>
        /// <exception cref="OverflowException">
        ///     <para xml:lang="en">The resulting total weight exceeds <see cref="int.MaxValue" />.</para>
        ///     <para xml:lang="zh-CN">相加后的总权重超过 <see cref="int.MaxValue" />。</para>
        /// </exception>
        public void Add(T item, int weight)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(weight);
            var nextTotalWeight = checked(TotalWeight + weight);
            _entries.Add(new(item, weight));
            TotalWeight = nextTotalWeight;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Appends each element from <paramref name="items" />, resolving its weight from
        ///         <paramref name="weightSelector" />, <see cref="IWeightedValue" />, or a fallback weight of 1.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <paramref name="items" /> 中的每个元素追加到列表；权重按 <paramref name="weightSelector" />、
        ///         <see cref="IWeightedValue" /> 或默认权重 1 的顺序确定。
        ///     </para>
        /// </summary>
        /// <param name="items">
        ///     <para xml:lang="en">Sequence of elements to append.</para>
        ///     <para xml:lang="zh-CN">要追加的元素序列。</para>
        /// </param>
        /// <param name="weightSelector">
        ///     <para xml:lang="en">
        ///         Optional callback returning a positive weight for each element. When <see langword="null" />,
        ///         elements implementing <see cref="IWeightedValue" /> supply their own weight and others default to
        ///         1.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选回调，用于为每个元素返回正权重。为 <see langword="null" /> 时，实现了 <see cref="IWeightedValue" />
        ///         的元素使用自身权重，其余元素默认使用权重 1。
        ///     </para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="items" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="items" /> 为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en">A resolved weight for any element is less than or equal to zero.</para>
        ///     <para xml:lang="zh-CN">任意元素解析得到的权重小于或等于 0。</para>
        /// </exception>
        /// <exception cref="OverflowException">
        ///     <para xml:lang="en">The resulting total weight exceeds <see cref="int.MaxValue" />.</para>
        ///     <para xml:lang="zh-CN">相加后的总权重超过 <see cref="int.MaxValue" />。</para>
        /// </exception>
        public void AddRange(IEnumerable<T> items, Func<T, int>? weightSelector = null)
        {
            ArgumentNullException.ThrowIfNull(items);

            foreach (var item in items)
                Add(item, weightSelector?.Invoke(item) ?? (item is IWeightedValue weighted ? weighted.Weight : 1));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Draws a weighted random element using <paramref name="rng" />, optionally removing the chosen
        ///         entry from the list.
        ///     </para>
        ///     <para xml:lang="zh-CN">使用 <paramref name="rng" /> 按权重随机抽取一个元素，并可选择从列表中移除选中条目。</para>
        /// </summary>
        /// <param name="rng">
        ///     <para xml:lang="en">Random number generator used to roll against <see cref="TotalWeight" />.</para>
        ///     <para xml:lang="zh-CN">用于按 <see cref="TotalWeight" /> 进行抽取的随机数生成器。</para>
        /// </param>
        /// <param name="remove">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, removes the selected entry from the list and subtracts its weight
        ///         from <see cref="TotalWeight" />. Defaults to <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时，从列表中移除选中的条目并从 <see cref="TotalWeight" /> 中扣除其权重；
        ///         默认为 <see langword="false" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The randomly selected element.</para>
        ///     <para xml:lang="zh-CN">按权重随机选中的元素。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="rng" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="rng" /> 为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         The list is empty, <see cref="TotalWeight" /> is not positive, or <paramref name="rng" />
        ///         produced a roll outside the valid weight range.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         列表为空、<see cref="TotalWeight" /> 非正，或 <paramref name="rng" /> 返回的随机值超出了有效权重范围。
        ///     </para>
        /// </exception>
        public T GetRandom(Rng rng, bool remove = false)
        {
            ArgumentNullException.ThrowIfNull(rng);

            if (_entries.Count == 0 || TotalWeight <= 0)
                throw new InvalidOperationException("Cannot roll from an empty weighted list.");

            var roll = rng.NextInt(TotalWeight);
            var cumulative = 0;

            for (var i = 0; i < _entries.Count; i++)
            {
                var entry = _entries[i];
                cumulative += entry.Weight;
                if (roll >= cumulative)
                    continue;

                if (remove)
                    RemoveAt(i);

                return entry.Value;
            }

            throw new InvalidOperationException($"Weighted roll {roll} exceeded total weight {TotalWeight}.");
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Attempts to draw a weighted random element using <paramref name="rng" />, returning
        ///         <see langword="false" /> when the list is empty or has non-positive total weight instead of
        ///         throwing like <see cref="GetRandom" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尝试使用 <paramref name="rng" /> 按权重随机抽取一个元素；列表为空或总权重非正时返回
        ///         <see langword="false" />，而不会像 <see cref="GetRandom" /> 那样抛出异常。
        ///     </para>
        /// </summary>
        /// <param name="rng">
        ///     <para xml:lang="en">Random number generator used to roll against <see cref="TotalWeight" />.</para>
        ///     <para xml:lang="zh-CN">用于按 <see cref="TotalWeight" /> 进行抽取的随机数生成器。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the selected element; otherwise,
        ///         receives the default value of <typeparamref name="T" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         方法返回 <see langword="true" /> 时接收选中的元素；否则接收 <typeparamref name="T" /> 的默认值。
        ///     </para>
        /// </param>
        /// <param name="remove">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, removes the selected entry from the list and subtracts its weight
        ///         from <see cref="TotalWeight" />. Defaults to <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时，从列表中移除选中的条目并从 <see cref="TotalWeight" /> 中扣除其权重；
        ///         默认为 <see langword="false" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if an element was drawn; <see langword="false" /> if the list is empty or
        ///         <see cref="TotalWeight" /> is not positive.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         成功抽取到元素时返回 <see langword="true" />；列表为空或 <see cref="TotalWeight" /> 非正时返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">
        ///         The list is non-empty with positive <see cref="TotalWeight" /> and <paramref name="rng" /> is
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         列表非空且 <see cref="TotalWeight" /> 为正时，<paramref name="rng" /> 为 <see langword="null" />。
        ///     </para>
        /// </exception>
        public bool TryGetRandom(Rng rng, out T value, bool remove = false)
        {
            if (_entries.Count == 0 || TotalWeight <= 0)
            {
                value = default!;
                return false;
            }

            value = GetRandom(rng, remove);
            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Inserts <paramref name="item" /> at <paramref name="index" /> with an explicit positive
        ///         <paramref name="weight" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         以显式的正权重 <paramref name="weight" /> 将 <paramref name="item" /> 插入到 <paramref name="index" /> 处。
        ///     </para>
        /// </summary>
        /// <param name="index">
        ///     <para xml:lang="en">Zero-based index at which to insert the element.</para>
        ///     <para xml:lang="zh-CN">插入元素的从零开始的索引。</para>
        /// </param>
        /// <param name="item">
        ///     <para xml:lang="en">Element to insert into the list.</para>
        ///     <para xml:lang="zh-CN">要插入到列表中的元素。</para>
        /// </param>
        /// <param name="weight">
        ///     <para xml:lang="en">Positive relative selection weight assigned to the entry.</para>
        ///     <para xml:lang="zh-CN">分配给该条目的正相对抽取权重。</para>
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en">
        ///         <paramref name="weight" /> is less than or equal to zero, or <paramref name="index" /> is less than
        ///         zero or greater than <see cref="Count" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="weight" /> 小于或等于 0，或 <paramref name="index" /> 小于 0 或大于 <see cref="Count" />。
        ///     </para>
        /// </exception>
        /// <exception cref="OverflowException">
        ///     <para xml:lang="en">The resulting total weight exceeds <see cref="int.MaxValue" />.</para>
        ///     <para xml:lang="zh-CN">相加后的总权重超过 <see cref="int.MaxValue" />。</para>
        /// </exception>
        public void Insert(int index, T item, int weight)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(weight);
            if ((uint)index > (uint)_entries.Count)
                throw new ArgumentOutOfRangeException(nameof(index));

            var nextTotalWeight = checked(TotalWeight + weight);
            _entries.Insert(index, new(item, weight));
            TotalWeight = nextTotalWeight;
        }

        private readonly record struct Entry(T Value, int Weight);
    }
}

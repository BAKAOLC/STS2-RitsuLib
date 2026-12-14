using Godot;

namespace STS2RitsuLib.Ui.Virtualization
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Represents an inclusive-start, exclusive-end index window of items currently materialized for a
    ///         virtualized list or grid.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         表示虚拟化列表或网格当前需要物化的元素索引窗口（左闭右开区间）。
    ///     </para>
    /// </summary>
    /// <param name="StartIndex">
    ///     <para xml:lang="en">Zero-based inclusive start index.</para>
    ///     <para xml:lang="zh-CN">基于 0 的起始索引（含）。</para>
    /// </param>
    /// <param name="EndIndexExclusive">
    ///     <para xml:lang="en">Zero-based exclusive end index.</para>
    ///     <para xml:lang="zh-CN">基于 0 的结束索引（不含）。</para>
    /// </param>
    public readonly record struct RitsuVirtualRange(int StartIndex, int EndIndexExclusive)
    {
        /// <summary>
        ///     <para xml:lang="en">An empty virtual range.</para>
        ///     <para xml:lang="zh-CN">空的虚拟化范围。</para>
        /// </summary>
        public static RitsuVirtualRange Empty => new(0, 0);

        /// <summary>
        ///     <para xml:lang="en">Gets the number of items covered by this range.</para>
        ///     <para xml:lang="zh-CN">获取此范围包含的元素数量。</para>
        /// </summary>
        public int Count => Math.Max(0, EndIndexExclusive - StartIndex);

        /// <summary>
        ///     <para xml:lang="en">Gets whether this range contains no items.</para>
        ///     <para xml:lang="zh-CN">获取此范围是否为空。</para>
        /// </summary>
        public bool IsEmpty => EndIndexExclusive <= StartIndex;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Computes the visible item range for a uniform-height virtualized list with optional overscan.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为等高虚拟化列表计算可见元素范围（支持上下预渲染缓冲行数）。
        ///     </para>
        /// </summary>
        /// <param name="totalCount">
        ///     <para xml:lang="en">Total number of items in the list. Non-positive values yield <see cref="Empty" />.</para>
        ///     <para xml:lang="zh-CN">列表中的元素总数。非正数时返回 <see cref="Empty" />。</para>
        /// </param>
        /// <param name="scrollOffset">
        ///     <para xml:lang="en">Current scroll offset along the virtualized axis in pixels; negative or non-finite values are treated as <c>0</c>.</para>
        ///     <para xml:lang="zh-CN">沿虚拟化轴的当前滚动偏移量（像素）；负数或非有限值按 <c>0</c> 处理。</para>
        /// </param>
        /// <param name="viewportExtent">
        ///     <para xml:lang="en">Visible viewport extent along the virtualized axis in pixels; non-finite values or values smaller than the clamped item extent fall back to the clamped item extent.</para>
        ///     <para xml:lang="zh-CN">沿虚拟化轴的可见视口尺寸（像素）；非有限值或小于截断后元素尺寸的值会回退为截断后的元素尺寸。</para>
        /// </param>
        /// <param name="itemExtent">
        ///     <para xml:lang="en">Uniform extent of each item in pixels; clamped to at least <c>1</c>.</para>
        ///     <para xml:lang="zh-CN">每个元素的统一尺寸（像素）；最小限制为 <c>1</c>。</para>
        /// </param>
        /// <param name="spacing">
        ///     <para xml:lang="en">Gap between adjacent items in pixels; negative or non-finite values are treated as <c>0</c>.</para>
        ///     <para xml:lang="zh-CN">相邻元素之间的间距（像素）；负数或非有限值按 <c>0</c> 处理。</para>
        /// </param>
        /// <param name="overscan">
        ///     <para xml:lang="en">Number of extra items to materialize before and after the visible window; negative values are treated as <c>0</c>.</para>
        ///     <para xml:lang="zh-CN">在可见窗口前后额外预渲染的元素数量；负数按 <c>0</c> 处理。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The clamped inclusive-start, exclusive-end range of item indices to materialize, or <see cref="Empty" /> when <paramref name="totalCount" /> is not positive.</para>
        ///     <para xml:lang="zh-CN">截断后的待物化元素索引范围（左闭右开）；当 <paramref name="totalCount" /> 非正数时返回 <see cref="Empty" />。</para>
        /// </returns>
        public static RitsuVirtualRange Compute(
            int totalCount,
            float scrollOffset,
            float viewportExtent,
            float itemExtent,
            float spacing = 0f,
            int overscan = 2)
        {
            if (totalCount <= 0)
                return Empty;

            var safeItem = MathF.Max(1f, float.IsFinite(itemExtent) ? itemExtent : 1f);
            var safeSpacing = MathF.Max(0f, float.IsFinite(spacing) ? spacing : 0f);
            var stride = safeItem + safeSpacing;
            var safeScroll = MathF.Max(0f, float.IsFinite(scrollOffset) ? scrollOffset : 0f);
            var safeViewport = MathF.Max(safeItem, float.IsFinite(viewportExtent) ? viewportExtent : safeItem);
            var safeOverscan = Math.Max(0, overscan);

            var firstVisible = (int)MathF.Floor(safeScroll / stride);
            var lastVisible = (int)MathF.Floor((safeScroll + safeViewport) / stride);
            var start = Math.Clamp(firstVisible - safeOverscan, 0, totalCount);
            var end = Math.Clamp(lastVisible + 1 + safeOverscan, start, totalCount);
            return new(start, end);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Computes the visible item range for a uniform-row virtualized grid.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为等行高虚拟化网格计算可见元素索引范围。
        ///     </para>
        /// </summary>
        /// <param name="totalCount">
        ///     <para xml:lang="en">Total number of items in the grid. Non-positive values yield <see cref="Empty" />.</para>
        ///     <para xml:lang="zh-CN">网格中的元素总数。非正数时返回 <see cref="Empty" />。</para>
        /// </param>
        /// <param name="columns">
        ///     <para xml:lang="en">Number of columns per row; clamped to at least <c>1</c>.</para>
        ///     <para xml:lang="zh-CN">每行的列数；最小限制为 <c>1</c>。</para>
        /// </param>
        /// <param name="scrollOffset">
        ///     <para xml:lang="en">Current vertical scroll offset in pixels; negative or non-finite values are treated as <c>0</c>.</para>
        ///     <para xml:lang="zh-CN">当前垂直滚动偏移量（像素）；负数或非有限值按 <c>0</c> 处理。</para>
        /// </param>
        /// <param name="viewportHeight">
        ///     <para xml:lang="en">Visible viewport height in pixels; non-finite values or values smaller than the clamped row height fall back to the clamped row height.</para>
        ///     <para xml:lang="zh-CN">可见视口高度（像素）；非有限值或小于截断后行高的值会回退为截断后的行高。</para>
        /// </param>
        /// <param name="rowHeight">
        ///     <para xml:lang="en">Uniform height of each row in pixels; clamped to at least <c>1</c>.</para>
        ///     <para xml:lang="zh-CN">每行的统一高度（像素）；最小限制为 <c>1</c>。</para>
        /// </param>
        /// <param name="rowSpacing">
        ///     <para xml:lang="en">Vertical spacing between adjacent rows in pixels; negative or non-finite values are treated as <c>0</c>.</para>
        ///     <para xml:lang="zh-CN">相邻行之间的垂直间距（像素）；负数或非有限值按 <c>0</c> 处理。</para>
        /// </param>
        /// <param name="overscanRows">
        ///     <para xml:lang="en">Number of extra rows to materialize above and below the visible window; negative values are treated as <c>0</c>.</para>
        ///     <para xml:lang="zh-CN">在可见窗口上下额外预渲染的行数；负数按 <c>0</c> 处理。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The clamped inclusive-start, exclusive-end range of item indices to materialize, or <see cref="Empty" /> when <paramref name="totalCount" /> is not positive.</para>
        ///     <para xml:lang="zh-CN">截断后的待物化元素索引范围（左闭右开）；当 <paramref name="totalCount" /> 非正数时返回 <see cref="Empty" />。</para>
        /// </returns>
        public static RitsuVirtualRange ComputeGrid(
            int totalCount,
            int columns,
            float scrollOffset,
            float viewportHeight,
            float rowHeight,
            float rowSpacing = 0f,
            int overscanRows = 2)
        {
            if (totalCount <= 0)
                return Empty;

            var safeColumns = Math.Max(1, columns);
            var totalRows = (totalCount + safeColumns - 1) / safeColumns;
            var rowRange = Compute(totalRows, scrollOffset, viewportHeight, rowHeight, rowSpacing, overscanRows);
            var start = Math.Min(totalCount, rowRange.StartIndex * safeColumns);
            var end = Math.Min(totalCount, rowRange.EndIndexExclusive * safeColumns);
            return new(start, end);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Describes the visible index window, leading and trailing spacer heights, and total content height for a
    ///         variable-height virtualized list.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         描述变高虚拟化列表的可见索引窗口、顶部占位高度、底部占位高度及总高度。
    ///     </para>
    /// </summary>
    /// <param name="StartIndex">
    ///     <para xml:lang="en">Zero-based inclusive start index of the materialized window.</para>
    ///     <para xml:lang="zh-CN">待物化窗口基于 0 的起始索引（含）。</para>
    /// </param>
    /// <param name="EndIndexExclusive">
    ///     <para xml:lang="en">Zero-based exclusive end index of the materialized window.</para>
    ///     <para xml:lang="zh-CN">待物化窗口基于 0 的结束索引（不含）。</para>
    /// </param>
    /// <param name="TopSpacerHeight">
    ///     <para xml:lang="en">Combined height in pixels of items preceding <paramref name="StartIndex" />.</para>
    ///     <para xml:lang="zh-CN">位于 <paramref name="StartIndex" /> 之前所有元素的累计占位高度（像素）。</para>
    /// </param>
    /// <param name="BottomSpacerHeight">
    ///     <para xml:lang="en">Combined height in pixels of items starting at <paramref name="EndIndexExclusive" />.</para>
    ///     <para xml:lang="zh-CN">从 <paramref name="EndIndexExclusive" /> 起所有后续元素的累计占位高度（像素）。</para>
    /// </param>
    /// <param name="TotalHeight">
    ///     <para xml:lang="en">Total estimated or measured height of the entire list in pixels.</para>
    ///     <para xml:lang="zh-CN">整个列表的估算或已测量总高度（像素）。</para>
    /// </param>
    public readonly record struct RitsuVariableLayoutMetrics(
        int StartIndex,
        int EndIndexExclusive,
        float TopSpacerHeight,
        float BottomSpacerHeight,
        float TotalHeight)
    {
        /// <summary>
        ///     <para xml:lang="en">Gets an empty layout metrics snapshot.</para>
        ///     <para xml:lang="zh-CN">获取空的布局度量快照。</para>
        /// </summary>
        public static RitsuVariableLayoutMetrics Empty => new(0, 0, 0f, 0f, 0f);

        /// <summary>
        ///     <para xml:lang="en">Gets the index range covered by this layout snapshot.</para>
        ///     <para xml:lang="zh-CN">获取此布局快照覆盖的索引范围。</para>
        /// </summary>
        public RitsuVirtualRange Range => new(StartIndex, EndIndexExclusive);
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Caches measured control heights keyed by stable item identifiers to support variable-height list
    ///         virtualization without layout thrashing.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         按稳定元素键缓存已测量的控件高度，用于支持不抖动的变高列表虚拟化。
    ///     </para>
    /// </summary>
    /// <typeparam name="TKey">
    ///     <para xml:lang="en">Stable item key type.</para>
    ///     <para xml:lang="zh-CN">稳定元素键类型。</para>
    /// </typeparam>
    public sealed class RitsuVariableHeightCache<TKey>
        where TKey : notnull
    {
        private readonly Dictionary<TKey, (float Height, long LastUsed)> _heights;
        private readonly int _maxEntries;
        private long _clock;

        /// <summary>
        ///     <para xml:lang="en">Creates a variable-height cache with an optional equality comparer and entry cap.</para>
        ///     <para xml:lang="zh-CN">创建带可选比较器及条目上限的变高缓存。</para>
        /// </summary>
        /// <param name="comparer">
        ///     <para xml:lang="en">Optional equality comparer for <typeparamref name="TKey" />, or <see langword="null" /> to use the default comparer.</para>
        ///     <para xml:lang="zh-CN">用于 <typeparamref name="TKey" /> 的可选相等比较器；传入 <see langword="null" /> 时使用默认比较器。</para>
        /// </param>
        /// <param name="maxEntries">
        ///     <para xml:lang="en">Maximum number of cached heights before least-recently-used entries are evicted. Must be at least <c>16</c>.</para>
        ///     <para xml:lang="zh-CN">触发最久未使用淘汰前可缓存的最大高度条目数，不能小于 <c>16</c>。</para>
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en"><paramref name="maxEntries" /> is less than <c>16</c>.</para>
        ///     <para xml:lang="zh-CN"><paramref name="maxEntries" /> 小于 <c>16</c>。</para>
        /// </exception>
        public RitsuVariableHeightCache(IEqualityComparer<TKey>? comparer = null, int maxEntries = 4096)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(maxEntries, 16);
            _maxEntries = maxEntries;
            _heights = new(comparer);
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the number of currently cached item heights.</para>
        ///     <para xml:lang="zh-CN">获取当前已缓存的元素高度条目数。</para>
        /// </summary>
        public int Count => _heights.Count;

        /// <summary>
        ///     <para xml:lang="en">Records a measured height for <paramref name="key" />.</para>
        ///     <para xml:lang="zh-CN">为 <paramref name="key" /> 记录测量到的高度。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Stable key identifying the item.</para>
        ///     <para xml:lang="zh-CN">标识该元素的稳定键。</para>
        /// </param>
        /// <param name="height">
        ///     <para xml:lang="en">Measured item height in pixels. Non-finite or non-positive values are ignored.</para>
        ///     <para xml:lang="zh-CN">测量得到的元素高度（像素）。非有限值或非正数会被忽略。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if the entry was newly cached or changed by more than <c>0.5</c> pixels; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">若条目为首次缓存或高度变化超过 <c>0.5</c> 像素则为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public bool RecordHeight(TKey key, float height)
        {
            if (!float.IsFinite(height) || height <= 0f)
                return false;

            if (_heights.TryGetValue(key, out var existing))
            {
                var changed = MathF.Abs(existing.Height - height) > 0.5f;
                _heights[key] = (height, ++_clock);
                return changed;
            }

            EvictIfNeeded();
            _heights[key] = (height, ++_clock);
            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">Returns the cached height for <paramref name="key" />, or <paramref name="estimatedHeight" /> if unmeasured.</para>
        ///     <para xml:lang="zh-CN">返回 <paramref name="key" /> 的已缓存高度；尚未测量时返回 <paramref name="estimatedHeight" />。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Stable key identifying the item.</para>
        ///     <para xml:lang="zh-CN">标识该元素的稳定键。</para>
        /// </param>
        /// <param name="estimatedHeight">
        ///     <para xml:lang="en">Fallback height in pixels when <paramref name="key" /> has not been measured yet; clamped to at least <c>1</c>.</para>
        ///     <para xml:lang="zh-CN"><paramref name="key" /> 尚未测量时的回退高度（像素）；最小限制为 <c>1</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The cached height in pixels, or the clamped <paramref name="estimatedHeight" /> if unmeasured.</para>
        ///     <para xml:lang="zh-CN">已缓存的高度（像素）；若尚未测量则返回截断后的 <paramref name="estimatedHeight" />。</para>
        /// </returns>
        public float GetHeightOrEstimate(TKey key, float estimatedHeight)
        {
            if (_heights.TryGetValue(key, out var entry))
            {
                _heights[key] = (entry.Height, ++_clock);
                return entry.Height;
            }

            return MathF.Max(1f, float.IsFinite(estimatedHeight) ? estimatedHeight : 1f);
        }

        /// <summary>
        ///     <para xml:lang="en">Removes all cached heights (for example when container width changes significantly).</para>
        ///     <para xml:lang="zh-CN">清空所有已缓存高度（例如在容器宽度发生显著变化时调用）。</para>
        /// </summary>
        public void Clear()
        {
            _heights.Clear();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Computes visible indices and top/bottom spacer heights for <paramref name="keys" /> given the
        ///         current scroll offset and viewport height.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         根据当前滚动偏移量与视口高度，为 <paramref name="keys" /> 计算可见索引窗口与上下占位高度。
        ///     </para>
        /// </summary>
        /// <param name="keys">
        ///     <para xml:lang="en">Ordered list of stable item keys in the virtualized list.</para>
        ///     <para xml:lang="zh-CN">虚拟化列表中按顺序排列的稳定元素键集合。</para>
        /// </param>
        /// <param name="scrollOffset">
        ///     <para xml:lang="en">Current vertical scroll offset in pixels; negative or non-finite values are treated as <c>0</c>.</para>
        ///     <para xml:lang="zh-CN">当前垂直滚动偏移量（像素）；负数或非有限值按 <c>0</c> 处理。</para>
        /// </param>
        /// <param name="viewportHeight">
        ///     <para xml:lang="en">Visible viewport height in pixels; clamped to at least <c>1</c>.</para>
        ///     <para xml:lang="zh-CN">可见视口高度（像素）；最小限制为 <c>1</c>。</para>
        /// </param>
        /// <param name="estimatedItemHeight">
        ///     <para xml:lang="en">Fallback height in pixels for items without a cached measurement; clamped to at least <c>1</c>.</para>
        ///     <para xml:lang="zh-CN">尚未缓存测量值的元素的回退高度（像素）；最小限制为 <c>1</c>。</para>
        /// </param>
        /// <param name="spacing">
        ///     <para xml:lang="en">Vertical spacing between adjacent items in pixels; negative or non-finite values are treated as <c>0</c>.</para>
        ///     <para xml:lang="zh-CN">相邻元素之间的垂直间距（像素）；负数或非有限值按 <c>0</c> 处理。</para>
        /// </param>
        /// <param name="overscan">
        ///     <para xml:lang="en">Number of extra items to materialize above and below the visible window; negative values are treated as <c>0</c>.</para>
        ///     <para xml:lang="zh-CN">在可见窗口上下额外预渲染的元素数量；负数按 <c>0</c> 处理。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The computed layout metrics, or <see cref="RitsuVariableLayoutMetrics.Empty" /> when <paramref name="keys" /> is empty.</para>
        ///     <para xml:lang="zh-CN">计算得到的布局度量；当 <paramref name="keys" /> 为空时返回 <see cref="RitsuVariableLayoutMetrics.Empty" />。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="keys" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="keys" /> 为 <see langword="null" />。</para>
        /// </exception>
        public RitsuVariableLayoutMetrics ComputeLayout(
            IReadOnlyList<TKey> keys,
            float scrollOffset,
            float viewportHeight,
            float estimatedItemHeight,
            float spacing = 0f,
            int overscan = 3)
        {
            ArgumentNullException.ThrowIfNull(keys);
            var count = keys.Count;
            if (count == 0)
                return RitsuVariableLayoutMetrics.Empty;

            var safeScroll = MathF.Max(0f, float.IsFinite(scrollOffset) ? scrollOffset : 0f);
            var safeViewport = MathF.Max(1f, float.IsFinite(viewportHeight) ? viewportHeight : 1f);
            var safeSpacing = MathF.Max(0f, float.IsFinite(spacing) ? spacing : 0f);
            var safeOverscan = Math.Max(0, overscan);
            var viewportBottom = safeScroll + safeViewport;

            var itemHeights = new float[count];
            var cursor = 0f;
            var firstVisible = -1;
            var lastVisible = -1;

            for (var i = 0; i < count; i++)
            {
                var h = GetHeightOrEstimate(keys[i], estimatedItemHeight);
                itemHeights[i] = h;
                var itemTop = cursor;
                var itemBottom = itemTop + h;
                if (firstVisible < 0 && itemBottom >= safeScroll)
                    firstVisible = i;
                if (itemTop <= viewportBottom)
                    lastVisible = i;

                cursor = itemBottom + (i + 1 < count ? safeSpacing : 0f);
            }

            if (firstVisible < 0)
                firstVisible = count - 1;
            if (lastVisible < firstVisible)
                lastVisible = firstVisible;

            var start = Math.Max(0, firstVisible - safeOverscan);
            var end = Math.Min(count, lastVisible + 1 + safeOverscan);

            var topSpacer = 0f;
            for (var i = 0; i < start; i++)
                topSpacer += itemHeights[i] + safeSpacing;
            if (topSpacer > 0f && start < count)
                topSpacer = MathF.Max(0f, topSpacer - safeSpacing);

            var bottomSpacer = 0f;
            for (var i = end; i < count; i++)
                bottomSpacer += itemHeights[i] + safeSpacing;
            if (bottomSpacer > 0f && end > 0)
                bottomSpacer = MathF.Max(0f, bottomSpacer - safeSpacing);

            return new(start, end, topSpacer, bottomSpacer, cursor);
        }

        private void EvictIfNeeded()
        {
            if (_heights.Count < _maxEntries)
                return;

            var removeCount = Math.Max(1, _maxEntries / 8);
            var oldest = _heights
                .OrderBy(static pair => pair.Value.LastUsed)
                .Take(removeCount)
                .Select(static pair => pair.Key)
                .ToArray();
            foreach (var key in oldest)
                _heights.Remove(key);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Reconciles Godot child controls inside a parent container by stable item keys, preserving existing
    ///         controls in-place and minimizing node creation, removal, and reordering.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         按稳定元素键对父容器内的 Godot 子控件执行差分复用，原地保留现有控件并最小化节点创建、移除与重排。
    ///     </para>
    /// </summary>
    /// <typeparam name="TKey">
    ///     <para xml:lang="en">Stable key type identifying each item.</para>
    ///     <para xml:lang="zh-CN">标识每个元素的稳定键类型。</para>
    /// </typeparam>
    /// <typeparam name="TItem">
    ///     <para xml:lang="en">Source item type.</para>
    ///     <para xml:lang="zh-CN">源数据项类型。</para>
    /// </typeparam>
    /// <typeparam name="TControl">
    ///     <para xml:lang="en">Godot <see cref="Control" /> type representing each item.</para>
    ///     <para xml:lang="zh-CN">用于呈现每个元素的 Godot <see cref="Control" /> 类型。</para>
    /// </typeparam>
    public sealed class RitsuKeyedChildReconciler<TKey, TItem, TControl>
        where TKey : notnull
        where TControl : Control
    {
        private readonly Dictionary<TKey, TControl> _activeByKey;
        private readonly Stack<TControl> _pool = [];
        private readonly int _maxPoolSize;

        /// <summary>
        ///     <para xml:lang="en">Creates a keyed child reconciler with optional key comparer and control pool cap.</para>
        ///     <para xml:lang="zh-CN">创建带可选键比较器与控件池上限的按键子控件差分器。</para>
        /// </summary>
        /// <param name="comparer">
        ///     <para xml:lang="en">Optional equality comparer for <typeparamref name="TKey" />, or <see langword="null" /> to use the default comparer.</para>
        ///     <para xml:lang="zh-CN">用于 <typeparamref name="TKey" /> 的可选相等比较器；传入 <see langword="null" /> 时使用默认比较器。</para>
        /// </param>
        /// <param name="maxPoolSize">
        ///     <para xml:lang="en">Maximum number of detached controls retained for reuse; negative values are treated as <c>0</c> (pooling disabled).</para>
        ///     <para xml:lang="zh-CN">保留以供复用的已分离控件上限；负数按 <c>0</c> 处理（不启用控件池）。</para>
        /// </param>
        public RitsuKeyedChildReconciler(IEqualityComparer<TKey>? comparer = null, int maxPoolSize = 0)
        {
            _activeByKey = new(comparer);
            _maxPoolSize = Math.Max(0, maxPoolSize);
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the currently active controls indexed by key.</para>
        ///     <para xml:lang="zh-CN">获取当前按稳定键索引的活动控件集合。</para>
        /// </summary>
        public IReadOnlyDictionary<TKey, TControl> ActiveControls => _activeByKey;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Reconciles <paramref name="items" /> into <paramref name="parent" />, creating or reusing controls
        ///         and reordering them to match <paramref name="items" /> starting at <paramref name="baseChildIndex" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <paramref name="items" /> 差分同步到 <paramref name="parent" />，创建或复用对应控件，
        ///         并从 <paramref name="baseChildIndex" /> 起按序排列。
        ///     </para>
        /// </summary>
        /// <param name="parent">
        ///     <para xml:lang="en">Parent Godot <see cref="Node" /> hosting the managed child controls.</para>
        ///     <para xml:lang="zh-CN">承载受管理子控件的 Godot 父节点 <see cref="Node" />。</para>
        /// </param>
        /// <param name="items">
        ///     <para xml:lang="en">Ordered sequence of source items to display. Subsequent entries producing a duplicate key are skipped.</para>
        ///     <para xml:lang="zh-CN">按序显示的数据项集合。后续产生重复键的条目会被跳过。</para>
        /// </param>
        /// <param name="keySelector">
        ///     <para xml:lang="en">Extracts a stable key for each item.</para>
        ///     <para xml:lang="zh-CN">为每个数据项提取稳定键的委托。</para>
        /// </param>
        /// <param name="factory">
        ///     <para xml:lang="en">Creates a new <typeparamref name="TControl" /> instance when no active or pooled control is available.</para>
        ///     <para xml:lang="zh-CN">当没有可复用的活动或池化控件时，创建新 <typeparamref name="TControl" /> 实例的工厂委托。</para>
        /// </param>
        /// <param name="update">
        ///     <para xml:lang="en">Optional callback invoked for each active control with the control, item, and item index.</para>
        ///     <para xml:lang="zh-CN">对每个活动控件调用的可选更新回调，依次传入控件、数据项及其索引。</para>
        /// </param>
        /// <param name="onRecycleOrRemove">
        ///     <para xml:lang="en">Optional callback invoked before a stale control is detached for pooling or freed.</para>
        ///     <para xml:lang="zh-CN">在过期控件被分离入池或释放前调用的可选清理回调。</para>
        /// </param>
        /// <param name="baseChildIndex">
        ///     <para xml:lang="en">Zero-based child index in <paramref name="parent" /> at which the reconciled controls start; negative values are treated as <c>0</c>.</para>
        ///     <para xml:lang="zh-CN">同步后的控件在 <paramref name="parent" /> 中的起始子索引（基于 0）；负数按 <c>0</c> 处理。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="parent" />, <paramref name="items" />, <paramref name="keySelector" />, or <paramref name="factory" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="parent" />、<paramref name="items" />、<paramref name="keySelector" /> 或 <paramref name="factory" /> 为 <see langword="null" />。</para>
        /// </exception>
        public void Reconcile(
            Node parent,
            IReadOnlyList<TItem> items,
            Func<TItem, TKey> keySelector,
            Func<TItem, TControl> factory,
            Action<TControl, TItem, int>? update = null,
            Action<TControl>? onRecycleOrRemove = null,
            int baseChildIndex = 0)
        {
            ArgumentNullException.ThrowIfNull(parent);
            ArgumentNullException.ThrowIfNull(items);
            ArgumentNullException.ThrowIfNull(keySelector);
            ArgumentNullException.ThrowIfNull(factory);

            var nextKeys = new HashSet<TKey>(_activeByKey.Comparer);
            var orderedControls = new List<(TKey Key, TControl Control)>(items.Count);

            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var key = keySelector(item);
                if (!nextKeys.Add(key))
                    continue;

                if (!_activeByKey.TryGetValue(key, out var control) || !GodotObject.IsInstanceValid(control))
                {
                    control = TryPopValidPooled() ?? factory(item);
                    _activeByKey[key] = control;
                    if (control.GetParent() != parent)
                    {
                        control.GetParent()?.RemoveChild(control);
                        parent.AddChild(control);
                    }
                }

                update?.Invoke(control, item, i);
                orderedControls.Add((key, control));
            }

            var staleKeys = new List<TKey>();
            foreach (var (key, control) in _activeByKey)
                if (!nextKeys.Contains(key) || !GodotObject.IsInstanceValid(control))
                    staleKeys.Add(key);

            foreach (var staleKey in staleKeys)
            {
                var staleControl = _activeByKey[staleKey];
                _activeByKey.Remove(staleKey);
                ReleaseControl(staleControl, onRecycleOrRemove);
            }

            var safeBase = Math.Max(0, baseChildIndex);
            for (var i = 0; i < orderedControls.Count; i++)
            {
                var control = orderedControls[i].Control;
                var targetIndex = Math.Min(safeBase + i, parent.GetChildCount() - 1);
                if (control.GetParent() == parent && control.GetIndex() != targetIndex)
                    parent.MoveChild(control, targetIndex);
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Removes and frees all active and pooled controls managed by this reconciler.</para>
        ///     <para xml:lang="zh-CN">移除并释放此差分器管理的所有活动及池化控件。</para>
        /// </summary>
        /// <param name="onRemove">
        ///     <para xml:lang="en">Optional callback invoked on each valid control before it is detached and queued for deletion.</para>
        ///     <para xml:lang="zh-CN">在每个有效控件被分离并排入释放队列前调用的可选回调。</para>
        /// </param>
        public void Clear(Action<TControl>? onRemove = null)
        {
            foreach (var control in _activeByKey.Values)
                DisposeControl(control, onRemove);
            _activeByKey.Clear();

            while (_pool.Count > 0)
                DisposeControl(_pool.Pop(), onRemove);
        }

        private TControl? TryPopValidPooled()
        {
            while (_pool.Count > 0)
            {
                var candidate = _pool.Pop();
                if (GodotObject.IsInstanceValid(candidate) && !candidate.IsQueuedForDeletion())
                    return candidate;
            }

            return null;
        }

        private void ReleaseControl(TControl control, Action<TControl>? onRecycleOrRemove)
        {
            if (!GodotObject.IsInstanceValid(control))
                return;

            onRecycleOrRemove?.Invoke(control);
            control.GetParent()?.RemoveChild(control);
            if (_pool.Count < _maxPoolSize)
                _pool.Push(control);
            else
                control.QueueFree();
        }

        private static void DisposeControl(TControl control, Action<TControl>? onRemove)
        {
            if (!GodotObject.IsInstanceValid(control))
                return;

            onRemove?.Invoke(control);
            control.GetParent()?.RemoveChild(control);
            control.QueueFree();
        }
    }
}

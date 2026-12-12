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
    ///         Describes the visible window and leading/trailing spacer heights for a variable-height virtualized list.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         描述变高虚拟化列表的可见索引窗口、顶部占位高度、底部占位高度及总高度。
    ///     </para>
    /// </summary>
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

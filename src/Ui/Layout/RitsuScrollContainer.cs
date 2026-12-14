using Godot;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Ui.Layout
{
    /// <summary>
    ///     <para xml:lang="en">Controls when <see cref="RitsuScrollContainer" /> reserves right-side scrollbar gutter space.</para>
    ///     <para xml:lang="zh-CN">控制 <see cref="RitsuScrollContainer" /> 何时为右侧滚动条预留间距。</para>
    /// </summary>
    public enum RitsuScrollGutterMode
    {
        /// <summary>
        ///     <para xml:lang="en">Reserve gutter space only while the vertical scrollbar is visible.</para>
        ///     <para xml:lang="zh-CN">仅在垂直滚动条可见时预留右侧间距。</para>
        /// </summary>
        WhenScrollbarVisible,

        /// <summary>
        ///     <para xml:lang="en">Always reserve gutter space to prevent horizontal jitter when content crosses viewport height.</para>
        ///     <para xml:lang="zh-CN">始终预留右侧间距，防止内容跨越视口高度时发生水平抖动。</para>
        /// </summary>
        Always,

        /// <summary>
        ///     <para xml:lang="en">Never reserve extra gutter space.</para>
        ///     <para xml:lang="zh-CN">不额外预留右侧间距。</para>
        /// </summary>
        Never,
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Tracks tail-follow state for streaming logs or live event lists so programmatic appends scroll to the
    ///         latest entry only while the user remains near the bottom.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         跟踪实时日志或事件流的尾部跟随状态，仅当用户停留在底部附近时在追加新条目后自动滚动到底部。
    ///     </para>
    /// </summary>
    public sealed class RitsuScrollFollowState
    {
        private readonly float _bottomThreshold;

        /// <summary>
        ///     <para xml:lang="en">Creates a tail-follow tracker with the specified pixel tolerance from the bottom.</para>
        ///     <para xml:lang="zh-CN">创建带有指定底部像素容差的尾部跟随跟踪器。</para>
        /// </summary>
        /// <param name="bottomThreshold">
        ///     <para xml:lang="en">
        ///         Maximum distance in pixels from the bottom still considered pinned to the tail; non-finite values
        ///         fall back to 28 and values below 1 are clamped to 1.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         仍视为停留在底部的最大像素距离；非有限值回退为 28，小于 1 的值钳制为 1。
        ///     </para>
        /// </param>
        /// <param name="initiallyFollowing">
        ///     <para xml:lang="en">Initial value of <see cref="IsFollowingTail" />.</para>
        ///     <para xml:lang="zh-CN"><see cref="IsFollowingTail" /> 的初始状态。</para>
        /// </param>
        public RitsuScrollFollowState(float bottomThreshold = 28f, bool initiallyFollowing = true)
        {
            _bottomThreshold = MathF.Max(1f, float.IsFinite(bottomThreshold) ? bottomThreshold : 28f);
            IsFollowingTail = initiallyFollowing;
        }

        /// <summary>
        ///     <para xml:lang="en">Indicates whether automatic tail following is currently active.</para>
        ///     <para xml:lang="zh-CN">指示当前是否启用自动尾部跟随。</para>
        /// </summary>
        public bool IsFollowingTail { get; private set; }

        /// <summary>
        ///     <para xml:lang="en">Updates <see cref="IsFollowingTail" /> from the current scrollbar state.</para>
        ///     <para xml:lang="zh-CN">根据当前滚动条状态更新 <see cref="IsFollowingTail" />。</para>
        /// </summary>
        /// <param name="scroll">
        ///     <para xml:lang="en">Scroll container whose vertical scrollbar position is inspected.</para>
        ///     <para xml:lang="zh-CN">要检查垂直滚动条位置的滚动容器。</para>
        /// </param>
        public void ObserveScroll(ScrollContainer scroll)
        {
            ArgumentNullException.ThrowIfNull(scroll);
            var vBar = scroll.GetVScrollBar();
            if (vBar == null || !GodotObject.IsInstanceValid(vBar) || !vBar.Visible)
            {
                IsFollowingTail = true;
                return;
            }

            var maxOffset = Math.Max(0d, vBar.MaxValue - vBar.Page);
            IsFollowingTail = maxOffset - vBar.Value <= _bottomThreshold;
        }

        /// <summary>
        ///     <para xml:lang="en">Explicitly enables or disables tail following.</para>
        ///     <para xml:lang="zh-CN">显式开启或关闭尾部跟随状态。</para>
        /// </summary>
        /// <param name="following">
        ///     <para xml:lang="en"><see langword="true" /> to enable tail following; <see langword="false" /> to pause it.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时开启尾部跟随；为 <see langword="false" /> 时暂停。</para>
        /// </param>
        public void SetFollowingTail(bool following)
        {
            IsFollowingTail = following;
        }

        /// <summary>
        ///     <para xml:lang="en">Scrolls <paramref name="scroll" /> to the bottom when <see cref="IsFollowingTail" /> is active.</para>
        ///     <para xml:lang="zh-CN">当 <see cref="IsFollowingTail" /> 处于启用状态时将 <paramref name="scroll" /> 滚动到底部。</para>
        /// </summary>
        /// <param name="scroll">
        ///     <para xml:lang="en">Scroll container to scroll to its vertical maximum when following.</para>
        ///     <para xml:lang="zh-CN">启用跟随时要滚动到垂直底部的滚动容器。</para>
        /// </param>
        public void ApplyIfFollowing(ScrollContainer scroll)
        {
            ArgumentNullException.ThrowIfNull(scroll);
            if (!IsFollowingTail || !GodotObject.IsInstanceValid(scroll))
                return;

            var vBar = scroll.GetVScrollBar();
            if (vBar == null || !GodotObject.IsInstanceValid(vBar))
                return;

            scroll.ScrollVertical = Mathf.RoundToInt((float)Math.Max(0d, vBar.MaxValue));
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         A themed <see cref="ScrollContainer" /> with automatic scrollbar gutter management, coalesced visible-range
    ///         change notifications, optional module theme-scope binding, and zero idle <c>_Process</c> overhead.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         带主题样式的 <see cref="ScrollContainer" />，支持自动滚动条留白管理、合并防抖的可见区域变化通知、
    ///         可选模块主题作用域绑定，且空闲时零 <c>_Process</c> 开销。
    ///     </para>
    /// </summary>
    public partial class RitsuScrollContainer : ScrollContainer
    {
        private readonly RitsuShellThemeScope? _themeScope;
        private RitsuScrollGutterMode _gutterMode = RitsuScrollGutterMode.WhenScrollbarVisible;
        private bool _rangeNotificationQueued;
        private RitsuShellThemeBinding? _themeBinding;
        private bool _wired;

        /// <summary>
        ///     <para xml:lang="en">Creates a themed scroll container tracking the global shell theme.</para>
        ///     <para xml:lang="zh-CN">创建跟踪全局 Shell 主题的滚动容器。</para>
        /// </summary>
        public RitsuScrollContainer()
            : this(null)
        {
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a themed scroll container optionally bound to a module <see cref="RitsuShellThemeScope" />.</para>
        ///     <para xml:lang="zh-CN">创建可选绑定到模块 <see cref="RitsuShellThemeScope" /> 的主题滚动容器。</para>
        /// </summary>
        /// <param name="themeScope">
        ///     <para xml:lang="en">
        ///         Optional module theme scope; <see langword="null" /> binds to the global shell theme.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的模块主题作用域；为 <see langword="null" /> 时绑定到全局 Shell 主题。
        ///     </para>
        /// </param>
        public RitsuScrollContainer(RitsuShellThemeScope? themeScope)
        {
            _themeScope = themeScope;
            HorizontalScrollMode = ScrollMode.Disabled;
            VerticalScrollMode = ScrollMode.Auto;
            SizeFlagsHorizontal = SizeFlags.ExpandFill;
            SizeFlagsVertical = SizeFlags.ExpandFill;
            SetProcess(false);
        }

        /// <summary>
        ///     <para xml:lang="en">Controls when right-side scrollbar gutter space is reserved on <see cref="ContentFrame" />.</para>
        ///     <para xml:lang="zh-CN">控制何时在 <see cref="ContentFrame" /> 上为右侧滚动条预留间距。</para>
        /// </summary>
        public RitsuScrollGutterMode GutterMode
        {
            get => _gutterMode;
            set
            {
                if (_gutterMode == value)
                    return;
                _gutterMode = value;
                SyncContentGutter();
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Managed inner <see cref="MarginContainer" /> created by <see cref="EnsureContentFrame" />, or
        ///         <see langword="null" /> before creation.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         由 <see cref="EnsureContentFrame" /> 创建的受管内部 <see cref="MarginContainer" />；尚未创建时为
        ///         <see langword="null" />。
        ///     </para>
        /// </summary>
        public MarginContainer? ContentFrame { get; private set; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Raised on the main thread (coalesced per frame) whenever the vertical scroll position or container
        ///         viewport size changes.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         每当垂直滚动位置或容器视口尺寸变化时在主线程触发（每帧合并一次）。
        ///     </para>
        /// </summary>
        public event Action? VisibleRangeChanged;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates (if needed) and returns an inner <see cref="MarginContainer" /> whose right margin tracks
        ///         <see cref="GutterMode" /> automatically.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         按需创建并返回内部 <see cref="MarginContainer" />，其右侧边距会自动根据 <see cref="GutterMode" /> 更新。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">The managed inner <see cref="MarginContainer" /> for scroll content.</para>
        ///     <para xml:lang="zh-CN">用于承载滚动内容的受管内部 <see cref="MarginContainer" />。</para>
        /// </returns>
        public MarginContainer EnsureContentFrame()
        {
            if (ContentFrame != null && IsInstanceValid(ContentFrame))
                return ContentFrame;

            ContentFrame = new()
            {
                Name = "RitsuScrollContentFrame",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            AddChild(ContentFrame);
            SyncContentGutter();
            return ContentFrame;
        }

        /// <inheritdoc />
        public override void _Ready()
        {
            base._Ready();
            if (!_wired)
            {
                _wired = true;
                var vBar = GetVScrollBar();
                if (vBar != null)
                {
                    vBar.ValueChanged += OnScrollMetricChanged;
                    vBar.VisibilityChanged += OnScrollbarVisibilityChanged;
                }

                Resized += OnResized;
            }

            _themeBinding ??= _themeScope != null
                ? RitsuShellThemeBinding.Attach(this, _themeScope, ApplyTheme, applyImmediately: true)
                : RitsuShellThemeBinding.Attach(this, ApplyTheme, applyImmediately: true);
            SyncContentGutter();
        }

        private void ApplyTheme(RitsuShellTheme theme)
        {
            if (!IsInstanceValid(this))
                return;

            ModSettingsUiControlTheming.ApplySettingsScrollContainerTheme(this, theme);
            SyncContentGutter(theme);
        }

        private void OnScrollMetricChanged(double _)
        {
            QueueVisibleRangeChanged();
        }

        private void OnScrollbarVisibilityChanged()
        {
            SyncContentGutter();
            QueueVisibleRangeChanged();
        }

        private void OnResized()
        {
            SyncContentGutter();
            QueueVisibleRangeChanged();
        }

        private void SyncContentGutter()
        {
            SyncContentGutter(_themeScope?.Current ?? RitsuShellTheme.Current);
        }

        private void SyncContentGutter(RitsuShellTheme theme)
        {
            if (ContentFrame == null || !IsInstanceValid(ContentFrame))
                return;

            var gutter = _gutterMode switch
            {
                RitsuScrollGutterMode.Never => 0,
                RitsuScrollGutterMode.Always =>
                    ModSettingsUiControlTheming.ResolveSettingsScrollContentRightGutter(this, theme),
                _ => GetVScrollBar() is { Visible: true }
                    ? ModSettingsUiControlTheming.ResolveSettingsScrollContentRightGutter(this, theme)
                    : 0,
            };

            if (ContentFrame.GetThemeConstant("margin_right") == gutter)
                return;

            ContentFrame.AddThemeConstantOverride("margin_right", gutter);
            ContentFrame.QueueSort();
        }

        private void QueueVisibleRangeChanged()
        {
            if (_rangeNotificationQueued || !IsInsideTree())
                return;

            _rangeNotificationQueued = true;
            Callable.From(FlushVisibleRangeChanged).CallDeferred();
        }

        private void FlushVisibleRangeChanged()
        {
            _rangeNotificationQueued = false;
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;

            VisibleRangeChanged?.Invoke();
        }
    }
}

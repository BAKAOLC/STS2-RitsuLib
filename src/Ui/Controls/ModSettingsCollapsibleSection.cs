using Godot;
using STS2RitsuLib.Ui.Layout;
using STS2RitsuLib.Ui.Shell;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Settings
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         A reusable collapsible content section with optional header actions and lazy content. Use on
    ///         the Godot main thread.
    ///     </para>
    ///     <para xml:lang="zh-CN">支持可选标题操作与延迟创建内容的可复用折叠栏。请在 Godot 主线程使用。</para>
    /// </summary>
    public sealed partial class ModSettingsCollapsibleSection : Control
    {
        private readonly Control[]? _contentControls;
        private readonly string? _description;
        private readonly ModSettingsActionsButton? _headerActions;
        private readonly string? _sectionId;
        private readonly string? _title;
        private string? _collapsedSummary;
        private Control? _content;
        private bool _contentEnabled = true;
        private Control? _header;
        private HBoxContainer? _headerRow;
        private bool _layoutRefreshDeferred;
        private Action? _lazyContentBuilder;
        private bool _lazyContentBuilt;
        private int _separation;
        private StyleBoxFlat _surfaceStyle = RitsuShellChromeStyles.CreateSurfaceStyle();
        private ModSettingsCollapsibleHeaderButton? _toggle;

        /// <summary>
        ///     <para xml:lang="en">Creates and configures a collapsible section on the Godot main thread.</para>
        ///     <para xml:lang="zh-CN">在 Godot 主线程创建并配置折叠栏。</para>
        /// </summary>
        /// <param name="title">
        ///     <para xml:lang="en">The section title text. Cannot be <see langword="null" />, though an empty string is allowed.</para>
        ///     <para xml:lang="zh-CN">折叠栏标题文本；不能为 <see langword="null" />，但允许为空字符串。</para>
        /// </param>
        /// <param name="sectionId">
        ///     <para xml:lang="en">Optional local node-name suffix; it is not a global registration ID.</para>
        ///     <para xml:lang="zh-CN">可选的局部节点名称后缀，并非全局注册 ID。</para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">Optional description shown below the header title; <see langword="null" /> or whitespace hides it.</para>
        ///     <para xml:lang="zh-CN">显示在标题下方的可选说明；为 <see langword="null" /> 或空白字符串时隐藏。</para>
        /// </param>
        /// <param name="startCollapsed">
        ///     <para xml:lang="en"><see langword="true" /> to start with content collapsed; <see langword="false" /> to start expanded.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时初始折叠内容；为 <see langword="false" /> 时初始展开。</para>
        /// </param>
        /// <param name="contentControls">
        ///     <para xml:lang="en">
        ///         Distinct, valid, parentless controls to place in <see cref="ContentHost" />. The array is copied;
        ///         keep each control parentless until this section enters the scene tree and adopts them.
        ///     </para>
        ///     <para xml:lang="zh-CN">要放入 <see cref="ContentHost" /> 的互不重复、有效且无父节点的控件数组。构造函数会复制该数组；在此折叠栏进入场景树并接管这些控件前，请保持它们无父节点。</para>
        /// </param>
        /// <param name="headerActions">
        ///     <para xml:lang="en">
        ///         Optional valid, parentless action button distinct from <paramref name="contentControls" />, adopted by
        ///         the section when it enters the scene tree.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的标题操作按钮，须有效、无父节点且不与 <paramref name="contentControls" /> 中的控件重复；折叠栏进入场景树时会将其接管。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">
        ///         <paramref name="title" />, <paramref name="contentControls" />, or any element of
        ///         <paramref name="contentControls" /> is <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN"><paramref name="title" />、<paramref name="contentControls" /> 或 <paramref name="contentControls" /> 中的任一元素为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         Any control in <paramref name="contentControls" /> is invalid, already has a parent, or is
        ///         duplicated; or <paramref name="headerActions" /> is invalid, already has a parent, or is also
        ///         contained in <paramref name="contentControls" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="contentControls" /> 中存在无效、已有父节点或重复的控件；或 <paramref name="headerActions" />
        ///         无效、已有父节点，或同时包含在 <paramref name="contentControls" /> 中。
        ///     </para>
        /// </exception>
        public ModSettingsCollapsibleSection(string title, string? sectionId, string? description, bool startCollapsed,
            Control[] contentControls, ModSettingsActionsButton? headerActions = null)
        {
            ArgumentNullException.ThrowIfNull(title);
            ArgumentNullException.ThrowIfNull(contentControls);
            var controls = new HashSet<Control>(ReferenceEqualityComparer.Instance);
            foreach (var control in contentControls)
            {
                ArgumentNullException.ThrowIfNull(control);
                if (!IsInstanceValid(control) || control.GetParent() != null || !controls.Add(control))
                    throw new ArgumentException("Content controls must be valid, distinct, and parentless.",
                        nameof(contentControls));
            }

            if (headerActions != null && (!IsInstanceValid(headerActions) || headerActions.GetParent() != null ||
                                          controls.Contains(headerActions)))
                throw new ArgumentException("Header actions must be valid, parentless, and separate from content.",
                    nameof(headerActions));
            _title = title;
            _sectionId = sectionId;
            _description = description;
            IsCollapsed = startCollapsed;
            _contentControls = [.. contentControls];
            _headerActions = headerActions;
            MouseFilter = MouseFilterEnum.Ignore;
            ClipContents = true;
            SizeFlagsHorizontal = SizeFlags.ExpandFill;
            _separation = RitsuShellThemeLayoutResolver.ResolveInt("components.collapsible.layout.cardSeparation", 8);
            RitsuShellThemeBinding.Attach(this, ApplyTheme);
        }

        /// <summary>
        ///     <para xml:lang="en">Initializes an unconfigured collapsible section for Godot scene deserialization.</para>
        ///     <para xml:lang="zh-CN">为 Godot 场景反序列化初始化尚未配置的折叠栏。</para>
        /// </summary>
        public ModSettingsCollapsibleSection()
        {
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the section's content container. Add child controls here without freeing or reparenting the
        ///         container; added controls become owned children of this section.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取此折叠栏的内容容器。可向其中添加子控件，但不得释放或重新挂载该容器；添加的控件将成为此折叠栏的自有子节点。</para>
        /// </summary>
        public Control ContentHost => _content ??= CreateContentHost();

        /// <summary>
        ///     <para xml:lang="en">Gets whether content is collapsed, including before the section enters the scene tree.</para>
        ///     <para xml:lang="zh-CN">获取内容当前是否处于折叠状态；在折叠栏进入场景树前同样有效。</para>
        /// </summary>
        public bool IsCollapsed { get; private set; }

        /// <inheritdoc />
        public override void _Ready()
        {
            if (!string.IsNullOrWhiteSpace(_sectionId))
                Name = $"Section_{_sectionId}";

            if (_title != null)
                _toggle = new(_title, _description, ToggleCollapsed)
                {
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                };

            if (_toggle != null || _headerActions != null)
            {
                if (_toggle != null && _headerActions == null)
                {
                    _header = _toggle;
                    AddChild(_toggle);
                }
                else
                {
                    var headerRow = new HBoxContainer
                    {
                        SizeFlagsHorizontal = SizeFlags.ExpandFill,
                        MouseFilter = MouseFilterEnum.Ignore,
                        Alignment = BoxContainer.AlignmentMode.Center,
                    };
                    headerRow.AddThemeConstantOverride("separation",
                        RitsuShellThemeLayoutResolver.ResolveInt("components.collapsible.layout.headerRowSeparation",
                            10));
                    _headerRow = headerRow;
                    if (_toggle != null)
                    {
                        _toggle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                        headerRow.AddChild(_toggle);
                    }
                    else
                    {
                        headerRow.AddChild(new Control
                        {
                            SizeFlagsHorizontal = SizeFlags.ExpandFill,
                            MouseFilter = MouseFilterEnum.Ignore,
                        });
                    }

                    if (_headerActions != null)
                    {
                        _headerActions.SizeFlagsVertical = SizeFlags.ShrinkCenter;
                        headerRow.AddChild(_headerActions);
                    }

                    _header = headerRow;
                    AddChild(headerRow);
                }
            }

            _content ??= CreateContentHost();
            if (_contentControls != null)
                foreach (var control in _contentControls)
                {
                    if (control.GetParent() == _content)
                        continue;
                    if (control.GetParent() != null)
                        throw new InvalidOperationException(
                            "Section content was adopted by another parent before initialization.");
                    _content.AddChild(control);
                }

            AddChild(_content);

            ApplyCollapsedState();
            ApplyContentEnabledState();
            if (!string.IsNullOrWhiteSpace(_collapsedSummary))
                _toggle?.SetCollapsedSummary(_collapsedSummary);
            RequestLayout();
        }

        /// <inheritdoc />
        public override void _Notification(int what)
        {
            base._Notification(what);
            switch (what)
            {
                case (int)NotificationResized:
                    LayoutChildren();
                    break;
                case (int)NotificationThemeChanged:
                    ApplyTheme(RitsuShellTheme.Current);
                    break;
            }
        }

        internal void SetCollapsedSummary(string? summary)
        {
            _collapsedSummary = summary;
            _toggle?.SetCollapsedSummary(summary);
        }

        private void ApplyTheme(RitsuShellTheme theme)
        {
            _surfaceStyle = RitsuShellChromeStyles.CreateSurfaceStyle();
            _separation = RitsuShellThemeLayoutResolver.ResolveInt(theme,
                "components.collapsible.layout.cardSeparation", 8);
            _headerRow?.AddThemeConstantOverride("separation",
                RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.collapsible.layout.headerRowSeparation",
                    10));
            if (_content is RitsuVerticalStack stack)
                stack.Separation = RitsuShellThemeLayoutResolver.ResolveInt(theme,
                    "components.collapsible.layout.contentSeparation", 8);
            RequestLayout();
        }

        /// <inheritdoc />
        public override Vector2 _GetMinimumSize()
        {
            var margins = GetSurfaceMargins();
            var contentWidth = ResolveInnerWidth(margins);
            PrepareChildWidth(_header, contentWidth, false);
            PrepareChildWidth(_content, contentWidth, false);

            var minWidth = 0f;
            var minHeight = 0f;
            var headerMin = GetVisibleMinSize(_header);
            var contentMin = GetVisibleMinSize(_content);
            if (headerMin.Y > 0f)
            {
                minWidth = Math.Max(minWidth, headerMin.X);
                minHeight += headerMin.Y;
            }

            if (!(contentMin.Y > 0f))
                return new(minWidth + margins.Left + margins.Right, minHeight + margins.Top + margins.Bottom);
            if (minHeight > 0f)
                minHeight += _separation;
            minWidth = Math.Max(minWidth, contentMin.X);
            minHeight += contentMin.Y;

            return new(minWidth + margins.Left + margins.Right, minHeight + margins.Top + margins.Bottom);
        }

        /// <inheritdoc />
        public override void _Draw()
        {
            DrawStyleBox(_surfaceStyle, new(Vector2.Zero, Size));
        }

        private void ToggleCollapsed()
        {
            SetCollapsed(!IsCollapsed);
            if (!IsCollapsed)
                Callable.From(EnsureExpandedSectionVisible).CallDeferred();
        }

        /// <summary>
        ///     <para xml:lang="en">Expands the section and invokes a registered lazy content builder once, if present.</para>
        ///     <para xml:lang="zh-CN">展开折叠栏；若已注册延迟内容创建器，则运行一次以构建内容。</para>
        /// </summary>
        public void Expand()
        {
            SetCollapsed(false);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Sets the collapsed state. Expanding invokes a registered lazy content builder once; exceptions
        ///         thrown by the builder propagate.
        ///     </para>
        ///     <para xml:lang="zh-CN">设置折叠状态。展开时会运行一次已注册的延迟内容创建器；创建器抛出的异常会继续向上传播。</para>
        /// </summary>
        /// <param name="collapsed">
        ///     <para xml:lang="en"><see langword="true" /> to collapse and hide the content; <see langword="false" /> to expand and show it.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时折叠并隐藏内容；为 <see langword="false" /> 时展开并显示内容。</para>
        /// </param>
        public void SetCollapsed(bool collapsed)
        {
            IsCollapsed = collapsed;
            if (!collapsed)
                EnsureLazyContentBuilt();
            ApplyCollapsedState();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Runs a registered lazy content builder once without changing the collapsed state. Exceptions thrown
        ///         by the builder propagate, and a failed builder is not retried.
        ///     </para>
        ///     <para xml:lang="zh-CN">在不改变折叠状态的情况下运行一次已注册的延迟内容创建器。创建器抛出的异常会继续向上传播，且失败后不会重试。</para>
        /// </summary>
        public void EnsureContentBuilt()
        {
            EnsureLazyContentBuilt();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a lazy content builder for this section. If the section is already expanded, the builder
        ///         runs immediately; otherwise it runs on the first expansion or call to
        ///         <see cref="EnsureContentBuilt" />. The builder is attempted only once even if it throws.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为此折叠栏注册延迟内容创建器。若折叠栏已处于展开状态，创建器会立即运行；否则会在首次展开或调用
        ///         <see cref="EnsureContentBuilt" /> 时运行。即使抛出异常，创建器也只会尝试执行一次。
        ///     </para>
        /// </summary>
        /// <param name="builder">
        ///     <para xml:lang="en">
        ///         A non-<see langword="null" /> callback invoked on the Godot main thread to populate
        ///         <see cref="ContentHost" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">在 Godot 主线程调用的非 <see langword="null" /> 回调，用于向 <see cref="ContentHost" /> 添加子控件。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="builder" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="builder" /> 为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">A lazy content builder has already been registered or invoked for this section.</para>
        ///     <para xml:lang="zh-CN">此折叠栏已经注册或调用过延迟内容创建器。</para>
        /// </exception>
        public void SetLazyContentBuilder(Action builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            if (_lazyContentBuilder != null || _lazyContentBuilt)
                throw new InvalidOperationException("A lazy content builder has already been registered or invoked.");
            _lazyContentBuilder = builder;
            if (!IsCollapsed)
                EnsureLazyContentBuilt();
        }

        private void EnsureLazyContentBuilt()
        {
            if (_lazyContentBuilt || _lazyContentBuilder == null)
                return;

            var builder = _lazyContentBuilder;
            _lazyContentBuilt = true;
            _lazyContentBuilder = null;
            builder();
            ApplyContentEnabledState();
        }

        private void ApplyCollapsedState()
        {
            if (_content != null)
            {
                _content.Visible = !IsCollapsed;
                RitsuVerticalStack.RequestAncestorLayouts(_content);
            }

            _toggle?.SetSelected(!IsCollapsed);
            RequestLayout();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Updates the visual state of the section header to reflect whether its content is enabled. This does
        ///         not disable, free, or alter child controls.
        ///     </para>
        ///     <para xml:lang="zh-CN">更新折叠栏标题的视觉状态以反映内容是否启用；此操作不会禁用、释放或修改子控件。</para>
        /// </summary>
        /// <param name="enabled">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to use the enabled visual appearance; <see langword="false" /> to use the
        ///         dimmed disabled appearance.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时使用启用状态的视觉样式；为 <see langword="false" /> 时使用弱化的禁用视觉样式。</para>
        /// </param>
        public void SetContentEnabled(bool enabled)
        {
            _contentEnabled = enabled;
            ApplyContentEnabledState();
        }

        private void ApplyContentEnabledState()
        {
            _toggle?.SetContentEnabled(_contentEnabled);
        }

        private static Control CreateContentHost()
        {
            return new RitsuVerticalStack(
                RitsuShellThemeLayoutResolver.ResolveInt("components.collapsible.layout.contentSeparation", 8))
            {
                MouseFilter = MouseFilterEnum.Ignore,
            };
        }

        private void RequestLayout(bool defer = true)
        {
            UpdateMinimumSize();
            LayoutChildren();
            QueueRedraw();
            RequestAncestorAndScrollLayouts();
            if (defer)
                ScheduleDeferredLayoutRefresh();
        }

        private void ScheduleDeferredLayoutRefresh()
        {
            if (_layoutRefreshDeferred || !IsInsideTree())
                return;

            _layoutRefreshDeferred = true;
            Callable.From(DeferredRequestLayout).CallDeferred();
        }

        private void DeferredRequestLayout()
        {
            _layoutRefreshDeferred = false;
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;

            RequestLayout(false);
        }

        private void RequestAncestorAndScrollLayouts()
        {
            RitsuVerticalStack.RequestAncestorLayouts(this);
            for (var current = GetParent() as Control; current != null; current = current.GetParent() as Control)
            {
                current.UpdateMinimumSize();
                if (current is Container container && container.IsInsideTree())
                    container.QueueSort();

                if (current is ScrollContainer scroll)
                    scroll.QueueSort();
            }
        }

        private void LayoutChildren()
        {
            if (!IsInsideTree())
                return;

            var margins = GetSurfaceMargins();
            var x = (float)margins.Left;
            var y = (float)margins.Top;
            var width = ResolveInnerWidth(margins);
            PrepareChildWidth(_header, width, true);
            PrepareChildWidth(_content, width, true);

            if (_header is { Visible: true })
            {
                var headerMin = _header.GetCombinedMinimumSize();
                _header.Position = new(x, y);
                _header.Size = new(width, headerMin.Y);
                y += headerMin.Y;
            }

            if (_content is not { Visible: true })
                return;

            if (y > margins.Top)
                y += _separation;
            var contentMin = _content.GetCombinedMinimumSize();
            _content.Position = new(x, y);
            _content.Size = new(width, contentMin.Y);
        }

        private float ResolveInnerWidth(BoxEdges margins)
        {
            return Math.Max(0f, Size.X - margins.Left - margins.Right);
        }

        private static void PrepareChildWidth(Control? control, float width, bool requestLayout)
        {
            if (control is not { Visible: true } || width <= 1f)
                return;

            if (control is RitsuVerticalStack stack)
            {
                if (requestLayout)
                    stack.SetLayoutWidth(width);
                else
                    stack.SetLayoutWidthFromParent(width);
            }

            if (Math.Abs(control.Size.X - width) >= 0.5f)
                control.Size = new(width, control.Size.Y);
        }

        private BoxEdges GetSurfaceMargins()
        {
            return new(
                Mathf.RoundToInt(_surfaceStyle.ContentMarginLeft),
                Mathf.RoundToInt(_surfaceStyle.ContentMarginTop),
                Mathf.RoundToInt(_surfaceStyle.ContentMarginRight),
                Mathf.RoundToInt(_surfaceStyle.ContentMarginBottom));
        }

        private static Vector2 GetVisibleMinSize(Control? control)
        {
            return control is { Visible: true } ? control.GetCombinedMinimumSize() : Vector2.Zero;
        }

        private void EnsureExpandedSectionVisible()
        {
            if (!IsInstanceValid(this) || !IsInsideTree() || !IsVisibleInTree())
                return;

            var scroll = FindAncestorScrollContainer(this);
            if (scroll == null || !IsInstanceValid(scroll))
                return;

            var target = _header ?? this;
            var scrollRect = scroll.GetGlobalRect();
            var targetRect = target.GetGlobalRect();
            if (targetRect.Position.Y < scrollRect.Position.Y || targetRect.End.Y > scrollRect.End.Y)
                scroll.EnsureControlVisible(target);
        }

        private static ScrollContainer? FindAncestorScrollContainer(Node node)
        {
            for (var current = node.GetParent(); current != null; current = current.GetParent())
                if (current is ScrollContainer scroll)
                    return scroll;

            return null;
        }
    }
}

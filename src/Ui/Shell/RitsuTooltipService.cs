using Godot;
using STS2RitsuLib.Ui.Shell.Theme;
using Timer = Godot.Timer;

namespace STS2RitsuLib.Ui.Shell
{
    /// <summary>
    ///     <para xml:lang="en">Represents one label/value detail row inside a <see cref="RitsuTooltipContent" /> card.</para>
    ///     <para xml:lang="zh-CN">表示 <see cref="RitsuTooltipContent" /> 提示卡中的一行键值明细。</para>
    /// </summary>
    /// <param name="Label">
    ///     <para xml:lang="en">Left-aligned row label text.</para>
    ///     <para xml:lang="zh-CN">左对齐的行标签文本。</para>
    /// </param>
    /// <param name="Value">
    ///     <para xml:lang="en">Right-aligned row value text.</para>
    ///     <para xml:lang="zh-CN">右对齐的行数值文本。</para>
    /// </param>
    /// <param name="ValueColor">
    ///     <para xml:lang="en">
    ///         Optional override color for <paramref name="Value" />; <see langword="null" /> uses the theme's primary
    ///         label color.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         <paramref name="Value" /> 的可选覆盖颜色；为 <see langword="null" /> 时使用主题的主标签色。
    ///     </para>
    /// </param>
    public sealed record RitsuTooltipRow(string Label, string Value, Color? ValueColor = null);

    /// <summary>
    ///     <para xml:lang="en">Describes structured rich content rendered by <see cref="RitsuTooltipService" />.</para>
    ///     <para xml:lang="zh-CN">描述由 <see cref="RitsuTooltipService" /> 渲染的结构化提示内容。</para>
    /// </summary>
    /// <param name="Title">
    ///     <para xml:lang="en">Primary heading text displayed at the top of the tooltip card.</para>
    ///     <para xml:lang="zh-CN">显示在提示卡顶部的主标题文本。</para>
    /// </param>
    /// <param name="Body">
    ///     <para xml:lang="en">Optional body text displayed below the header; omitted when <see langword="null" /> or whitespace.</para>
    ///     <para xml:lang="zh-CN">显示在标题区域下方的可选正文文本；为 <see langword="null" /> 或空白时省略。</para>
    /// </param>
    /// <param name="Subtitle">
    ///     <para xml:lang="en">Optional subtitle displayed beneath <paramref name="Title" />; omitted when <see langword="null" /> or whitespace.</para>
    ///     <para xml:lang="zh-CN">显示在 <paramref name="Title" /> 下方的可选副标题文本；为 <see langword="null" /> 或空白时省略。</para>
    /// </param>
    /// <param name="AccentColor">
    ///     <para xml:lang="en">Optional accent bar color; <see langword="null" /> uses the theme's accent color.</para>
    ///     <para xml:lang="zh-CN">可选的左侧强调条颜色；为 <see langword="null" /> 时使用主题强调色。</para>
    /// </param>
    /// <param name="Rows">
    ///     <para xml:lang="en">Optional label/value detail rows rendered below a divider when non-empty.</para>
    ///     <para xml:lang="zh-CN">可选的键值明细行集合；非空时显示在分隔线下方。</para>
    /// </param>
    public sealed record RitsuTooltipContent(
        string Title,
        string? Body = null,
        string? Subtitle = null,
        Color? AccentColor = null,
        IReadOnlyList<RitsuTooltipRow>? Rows = null);

    /// <summary>
    ///     <para xml:lang="en">Implemented by controls that dynamically supply <see cref="RitsuTooltipContent" /> on hover.</para>
    ///     <para xml:lang="zh-CN">由在悬停时动态提供 <see cref="RitsuTooltipContent" /> 的控件实现。</para>
    /// </summary>
    public interface IRitsuTooltipAnchorProvider
    {
        /// <summary>
        ///     <para xml:lang="en">Returns the tooltip content to display, or <see langword="null" /> to suppress display.</para>
        ///     <para xml:lang="zh-CN">返回要显示的提示内容；返回 <see langword="null" /> 表示不显示。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">
        ///         Structured <see cref="RitsuTooltipContent" /> to render, or <see langword="null" /> to suppress the
        ///         tooltip.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         要渲染的结构化 <see cref="RitsuTooltipContent" />；返回 <see langword="null" /> 表示抑制提示显示。
        ///     </para>
        /// </returns>
        RitsuTooltipContent? GetTooltipContent();
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Displays themed structured tooltips on <see cref="RitsuUiLayer.Tooltip" /> with automatic viewport clamping,
    ///         cursor avoidance, and leak-free hover bindings.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在 <see cref="RitsuUiLayer.Tooltip" /> 层级显示带主题的结构化提示卡，支持自动视口边界钳制、
    ///         光标避让与无泄漏悬停绑定。
    ///     </para>
    /// </summary>
    public static partial class RitsuTooltipService
    {
        private const float CursorOffsetX = 14f;
        private const float CursorOffsetY = 18f;
        private const float ViewportPadding = 12f;
        private const float MinWidth = 170f;
        private const float MaxWidth = 420f;

        private static readonly Dictionary<ulong, TooltipOverlayHost> HostsByViewport = [];

        /// <summary>
        ///     <para xml:lang="en">Shows a structured tooltip anchored to <paramref name="anchor" />.</para>
        ///     <para xml:lang="zh-CN">显示锚定到 <paramref name="anchor" /> 的结构化提示卡。</para>
        /// </summary>
        /// <param name="anchor">
        ///     <para xml:lang="en">Control inside the scene tree that owns the tooltip and determines its viewport.</para>
        ///     <para xml:lang="zh-CN">位于场景树内、作为提示卡锚点并决定所在视口的控件。</para>
        /// </param>
        /// <param name="content">
        ///     <para xml:lang="en">Structured tooltip content to render.</para>
        ///     <para xml:lang="zh-CN">要渲染的结构化提示内容。</para>
        /// </param>
        /// <param name="themeScope">
        ///     <para xml:lang="en">Optional module theme scope; <see langword="null" /> uses the global shell theme.</para>
        ///     <para xml:lang="zh-CN">可选的模块主题作用域；为 <see langword="null" /> 时使用全局 Shell 主题。</para>
        /// </param>
        public static void Show(
            Control anchor,
            RitsuTooltipContent content,
            RitsuShellThemeScope? themeScope = null)
        {
            ArgumentNullException.ThrowIfNull(anchor);
            ArgumentNullException.ThrowIfNull(content);
            if (!GodotObject.IsInstanceValid(anchor) || !anchor.IsInsideTree())
                return;

            var viewport = anchor.GetViewport();
            if (viewport == null || !GodotObject.IsInstanceValid(viewport))
                return;

            var host = GetOrCreateHost(viewport);
            host.ShowForAnchor(anchor, viewport.GetMousePosition(), content, themeScope);
        }

        /// <summary>
        ///     <para xml:lang="en">Shows a structured tooltip at a specific viewport global position.</para>
        ///     <para xml:lang="zh-CN">在指定视口全局坐标处显示结构化提示卡。</para>
        /// </summary>
        /// <param name="viewport">
        ///     <para xml:lang="en">Target <see cref="Viewport" /> in which the tooltip overlay is hosted.</para>
        ///     <para xml:lang="zh-CN">承载提示卡叠层的目标 <see cref="Viewport" />。</para>
        /// </param>
        /// <param name="globalPosition">
        ///     <para xml:lang="en">Reference pointer position in viewport coordinates used for cursor-avoidance placement.</para>
        ///     <para xml:lang="zh-CN">视口坐标系下的参考指针位置，用于计算光标避让后的放置坐标。</para>
        /// </param>
        /// <param name="content">
        ///     <para xml:lang="en">Structured tooltip content to render.</para>
        ///     <para xml:lang="zh-CN">要渲染的结构化提示内容。</para>
        /// </param>
        /// <param name="themeScope">
        ///     <para xml:lang="en">Optional module theme scope; <see langword="null" /> uses the global shell theme.</para>
        ///     <para xml:lang="zh-CN">可选的模块主题作用域；为 <see langword="null" /> 时使用全局 Shell 主题。</para>
        /// </param>
        public static void ShowAt(
            Viewport viewport,
            Vector2 globalPosition,
            RitsuTooltipContent content,
            RitsuShellThemeScope? themeScope = null)
        {
            ArgumentNullException.ThrowIfNull(viewport);
            ArgumentNullException.ThrowIfNull(content);
            if (!GodotObject.IsInstanceValid(viewport))
                return;

            var host = GetOrCreateHost(viewport);
            host.ShowForAnchor(null, globalPosition, content, themeScope);
        }

        /// <summary>
        ///     <para xml:lang="en">Hides the active tooltip, optionally only when owned by <paramref name="anchor" />.</para>
        ///     <para xml:lang="zh-CN">隐藏当前活动提示卡；若传入 <paramref name="anchor" /> 则仅在该控件为当前锚点时隐藏。</para>
        /// </summary>
        /// <param name="anchor">
        ///     <para xml:lang="en">
        ///         Optional anchor control filter; pass <see langword="null" /> to hide active tooltips regardless of
        ///         owner.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的锚点控件过滤条件；传入 <see langword="null" /> 时无论归属均隐藏当前活动提示卡。
        ///     </para>
        /// </param>
        public static void Hide(Control? anchor = null)
        {
            foreach (var host in HostsByViewport.Values.ToArray())
                if (GodotObject.IsInstanceValid(host))
                    host.HideCard(anchor);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Attaches automatic delayed hover tooltip display to <paramref name="control" /> and returns a lease
        ///         to detach the handlers.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <paramref name="control" /> 附加自动延迟悬停提示，并返回用于解绑的租约句柄。
        ///     </para>
        /// </summary>
        /// <param name="control">
        ///     <para xml:lang="en">Control whose hover and visibility events trigger tooltip display and dismissal.</para>
        ///     <para xml:lang="zh-CN">通过其悬停与可见性事件触发提示卡显示与隐藏的目标控件。</para>
        /// </param>
        /// <param name="contentProvider">
        ///     <para xml:lang="en">
        ///         Callback invoked when the hover delay elapses to produce <see cref="RitsuTooltipContent" />, or
        ///         <see langword="null" /> to suppress display.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         悬停延迟结束后调用的回调，返回要显示的 <see cref="RitsuTooltipContent" />；返回
        ///         <see langword="null" /> 时不显示。
        ///     </para>
        /// </param>
        /// <param name="themeScope">
        ///     <para xml:lang="en">Optional module theme scope; <see langword="null" /> uses the global shell theme.</para>
        ///     <para xml:lang="zh-CN">可选的模块主题作用域；为 <see langword="null" /> 时使用全局 Shell 主题。</para>
        /// </param>
        /// <param name="delaySeconds">
        ///     <para xml:lang="en">
        ///         Hover delay in seconds before showing the tooltip, clamped to the inclusive range 0 to 1.5;
        ///         non-finite values fall back to 0.16.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         显示提示前的悬停延迟（秒），将被钳制在 0 到 1.5 之间（含边界）；非有限值回退为 0.16。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         An idempotent <see cref="IDisposable" /> lease that unsubscribes hover handlers and hides any tooltip
        ///         owned by <paramref name="control" /> when disposed.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         释放时解绑悬停事件并隐藏由 <paramref name="control" /> 持有的提示卡的幂等
        ///         <see cref="IDisposable" /> 租约。
        ///     </para>
        /// </returns>
        public static IDisposable Attach(
            Control control,
            Func<RitsuTooltipContent?> contentProvider,
            RitsuShellThemeScope? themeScope = null,
            double delaySeconds = 0.16d)
        {
            ArgumentNullException.ThrowIfNull(control);
            ArgumentNullException.ThrowIfNull(contentProvider);
            var safeDelay = double.IsFinite(delaySeconds) ? Math.Clamp(delaySeconds, 0d, 1.5d) : 0.16d;
            return new TooltipHoverBinding(control, contentProvider, themeScope, safeDelay);
        }

        private static TooltipOverlayHost GetOrCreateHost(Viewport viewport)
        {
            var id = viewport.GetInstanceId();
            if (HostsByViewport.TryGetValue(id, out var existing) && GodotObject.IsInstanceValid(existing))
                return existing;

            var host = new TooltipOverlayHost(id)
            {
                Name = "RitsuTooltipOverlayHost",
                Layer = RitsuUiLayer.Tooltip,
                ProcessMode = Node.ProcessModeEnum.Always,
            };
            viewport.AddChild(host);
            HostsByViewport[id] = host;
            return host;
        }

        private static void UnregisterHost(ulong viewportId, TooltipOverlayHost host)
        {
            if (HostsByViewport.TryGetValue(viewportId, out var current) && ReferenceEquals(current, host))
                HostsByViewport.Remove(viewportId);
        }

        private sealed partial class TooltipOverlayHost : CanvasLayer
        {
            private readonly ulong _viewportId;
            private Control? _activeAnchor;
            private PanelContainer? _card;
            private int _showRevision;

            public TooltipOverlayHost(ulong viewportId)
            {
                _viewportId = viewportId;
            }

            public TooltipOverlayHost()
            {
            }

            public override void _ExitTree()
            {
                UnregisterHost(_viewportId, this);
                base._ExitTree();
            }

            public void ShowForAnchor(
                Control? anchor,
                Vector2 pointerPosition,
                RitsuTooltipContent content,
                RitsuShellThemeScope? themeScope)
            {
                ClearCard();
                _activeAnchor = anchor;
                var theme = themeScope?.Current ?? RitsuShellTheme.Current;
                var card = BuildCard(content, theme);
                _card = card;
                var revision = ++_showRevision;
                AddChild(card);
                PositionCard(card, pointerPosition);
                Callable.From(() =>
                {
                    if (revision == _showRevision && ReferenceEquals(_card, card) &&
                        IsInstanceValid(card) && card.IsInsideTree())
                        PositionCard(card, pointerPosition);
                }).CallDeferred();
            }

            public void HideCard(Control? anchor)
            {
                if (anchor != null && !ReferenceEquals(_activeAnchor, anchor))
                    return;
                ClearCard();
            }

            private void ClearCard()
            {
                _activeAnchor = null;
                _showRevision++;
                if (_card == null)
                    return;
                if (IsInstanceValid(_card))
                {
                    RemoveChild(_card);
                    _card.QueueFree();
                }

                _card = null;
            }

            private static PanelContainer BuildCard(RitsuTooltipContent content, RitsuShellTheme theme)
            {
                var card = new PanelContainer
                {
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                    CustomMinimumSize = new(MinWidth, 0f),
                };
                var panelStyle = RitsuShellChromeStyles.CreateTooltipPanelStyle(theme);
                card.AddThemeStyleboxOverride("panel", panelStyle);

                var horizontalPadding = panelStyle.ContentMarginLeft + panelStyle.ContentMarginRight;
                var maxContentWidth = MathF.Max(MinWidth - horizontalPadding, MaxWidth - horizontalPadding);
                var bodyFontSize = theme.Metric.FontSize.Tooltip > 0
                    ? theme.Metric.FontSize.Tooltip
                    : theme.Metric.FontSize.Secondary;
                var subtitleFontSize = Math.Max(11, theme.Metric.FontSize.HintSmall);

                var desiredContentWidth = MinWidth - horizontalPadding;
                desiredContentWidth = MathF.Max(desiredContentWidth,
                    MeasureSingleLineWidth(theme.Font.BodyBold, content.Title, theme.Metric.FontSize.PopupRow) + 14f);
                if (!string.IsNullOrWhiteSpace(content.Subtitle))
                    desiredContentWidth = MathF.Max(desiredContentWidth,
                        MeasureSingleLineWidth(theme.Font.Body, content.Subtitle, subtitleFontSize) + 14f);
                if (!string.IsNullOrWhiteSpace(content.Body))
                    desiredContentWidth = MathF.Max(desiredContentWidth,
                        MeasureSingleLineWidth(theme.Font.Body, content.Body, bodyFontSize) + 4f);
                if (content.Rows is { Count: > 0 } measureRows)
                    foreach (var row in measureRows)
                    {
                        var rowWidth = MeasureSingleLineWidth(theme.Font.Body, row.Label, bodyFontSize) +
                                       MeasureSingleLineWidth(theme.Font.BodyBold, row.Value, bodyFontSize) + 18f;
                        desiredContentWidth = MathF.Max(desiredContentWidth, rowWidth);
                    }

                var contentWidth = MathF.Min(maxContentWidth, MathF.Ceiling(desiredContentWidth));
                var headerTextWidth = MathF.Max(120f, contentWidth - 11f);

                var column = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
                column.AddThemeConstantOverride("separation", 5);
                card.AddChild(column);

                var heading = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
                heading.AddThemeConstantOverride("separation", 8);
                heading.AddChild(new ColorRect
                {
                    Color = content.AccentColor ?? theme.State.Accent,
                    CustomMinimumSize = new(3f, 0f),
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                });

                var headerText = new VBoxContainer
                {
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                };
                headerText.AddThemeConstantOverride("separation", 2);
                heading.AddChild(headerText);

                var titleLabel = new Label
                {
                    Text = content.Title,
                    AutowrapMode = TextServer.AutowrapMode.WordSmart,
                    CustomMinimumSize = new(headerTextWidth, 0f),
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                };
                titleLabel.AddThemeFontOverride("font", theme.Font.BodyBold);
                titleLabel.AddThemeFontSizeOverride("font_size", theme.Metric.FontSize.PopupRow);
                titleLabel.AddThemeColorOverride("font_color", theme.Text.LabelPrimary);
                headerText.AddChild(titleLabel);

                if (!string.IsNullOrWhiteSpace(content.Subtitle))
                {
                    var subtitleLabel = new Label
                    {
                        Text = content.Subtitle,
                        AutowrapMode = TextServer.AutowrapMode.WordSmart,
                        CustomMinimumSize = new(headerTextWidth, 0f),
                        MouseFilter = Control.MouseFilterEnum.Ignore,
                    };
                    subtitleLabel.AddThemeFontOverride("font", theme.Font.Body);
                    subtitleLabel.AddThemeFontSizeOverride("font_size", subtitleFontSize);
                    subtitleLabel.AddThemeColorOverride("font_color", theme.Text.Hint);
                    headerText.AddChild(subtitleLabel);
                }

                column.AddChild(heading);

                if (!string.IsNullOrWhiteSpace(content.Body))
                {
                    var bodyLabel = new Label
                    {
                        Text = content.Body,
                        AutowrapMode = TextServer.AutowrapMode.WordSmart,
                        CustomMinimumSize = new(contentWidth, 0f),
                        MouseFilter = Control.MouseFilterEnum.Ignore,
                    };
                    bodyLabel.AddThemeFontOverride("font", theme.Font.Body);
                    bodyLabel.AddThemeFontSizeOverride("font_size", bodyFontSize);
                    bodyLabel.AddThemeColorOverride("font_color", theme.Text.LabelSecondary);
                    column.AddChild(bodyLabel);
                }

                if (content.Rows is { Count: > 0 } rows)
                {
                    var divider = new ColorRect
                    {
                        Color = theme.Color.Divider,
                        CustomMinimumSize = new(0f, 1f),
                        MouseFilter = Control.MouseFilterEnum.Ignore,
                    };
                    column.AddChild(divider);

                    foreach (var row in rows)
                    {
                        var rowBox = new HBoxContainer
                        {
                            CustomMinimumSize = new(contentWidth, 0f),
                            MouseFilter = Control.MouseFilterEnum.Ignore,
                        };
                        rowBox.AddThemeConstantOverride("separation", 12);

                        var keyLabel = new Label
                        {
                            Text = row.Label,
                            SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin,
                            MouseFilter = Control.MouseFilterEnum.Ignore,
                        };
                        keyLabel.AddThemeFontOverride("font", theme.Font.Body);
                        keyLabel.AddThemeFontSizeOverride("font_size", bodyFontSize);
                        keyLabel.AddThemeColorOverride("font_color", theme.Text.LabelSecondary);
                        rowBox.AddChild(keyLabel);

                        var valLabel = new Label
                        {
                            Text = row.Value,
                            HorizontalAlignment = HorizontalAlignment.Right,
                            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                            MouseFilter = Control.MouseFilterEnum.Ignore,
                        };
                        valLabel.AddThemeFontOverride("font", theme.Font.BodyBold);
                        valLabel.AddThemeFontSizeOverride("font_size", bodyFontSize);
                        valLabel.AddThemeColorOverride("font_color", row.ValueColor ?? theme.Text.LabelPrimary);
                        rowBox.AddChild(valLabel);

                        column.AddChild(rowBox);
                    }
                }

                return card;
            }

            private static float MeasureSingleLineWidth(Font? font, string? text, int fontSize)
            {
                if (font == null || string.IsNullOrEmpty(text))
                    return 0f;

                var max = 0f;
                foreach (var line in text.Split('\n'))
                {
                    var width = font.GetStringSize(line, HorizontalAlignment.Left, -1f, fontSize).X;
                    if (width > max)
                        max = width;
                }

                return max;
            }

            private void PositionCard(PanelContainer card, Vector2 pointer)
            {
                var viewport = GetViewport();
                if (viewport == null || !IsInstanceValid(viewport))
                    return;

                var viewportSize = viewport.GetVisibleRect().Size;
                var cardSize = card.GetCombinedMinimumSize();
                var width = MathF.Min(MaxWidth, MathF.Max(MinWidth, cardSize.X));
                card.Size = new(width, 0f);
                var actualSize = card.GetCombinedMinimumSize();
                width = MathF.Max(width, actualSize.X);
                var height = MathF.Max(24f, actualSize.Y);
                card.Size = new(width, height);

                var x = pointer.X + CursorOffsetX;
                if (x + width + ViewportPadding > viewportSize.X)
                    x = pointer.X - width - CursorOffsetX;
                var y = pointer.Y + CursorOffsetY;
                if (y + height + ViewportPadding > viewportSize.Y)
                    y = pointer.Y - height - CursorOffsetY;

                x = Mathf.Clamp(x, ViewportPadding,
                    MathF.Max(ViewportPadding, viewportSize.X - width - ViewportPadding));
                y = Mathf.Clamp(y, ViewportPadding,
                    MathF.Max(ViewportPadding, viewportSize.Y - height - ViewportPadding));
                card.Position = new(x, y);
            }
        }

        private sealed class TooltipHoverBinding : IDisposable
        {
            private readonly Control _control;
            private readonly Func<RitsuTooltipContent?> _provider;
            private readonly RitsuShellThemeScope? _themeScope;
            private readonly double _delaySeconds;
            private Timer? _timer;
            private int _disposed;
            private bool _hovered;

            public TooltipHoverBinding(
                Control control,
                Func<RitsuTooltipContent?> provider,
                RitsuShellThemeScope? themeScope,
                double delaySeconds)
            {
                _control = control;
                _provider = provider;
                _themeScope = themeScope;
                _delaySeconds = delaySeconds;
                _control.MouseEntered += OnMouseEntered;
                _control.MouseExited += OnMouseExited;
                _control.Hidden += OnHiddenOrExited;
                _control.TreeExited += OnHiddenOrExited;
            }

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _disposed, 1) != 0)
                    return;

                StopTimer();
                if (GodotObject.IsInstanceValid(_control))
                {
                    _control.MouseEntered -= OnMouseEntered;
                    _control.MouseExited -= OnMouseExited;
                    _control.Hidden -= OnHiddenOrExited;
                    _control.TreeExited -= OnHiddenOrExited;
                    Hide(_control);
                }
            }

            private void OnMouseEntered()
            {
                if (Volatile.Read(ref _disposed) != 0 || !GodotObject.IsInstanceValid(_control) ||
                    !_control.IsInsideTree())
                    return;

                _hovered = true;
                if (_delaySeconds <= 0.001d)
                {
                    ShowNow();
                    return;
                }

                EnsureTimer();
                _timer?.Start(_delaySeconds);
            }

            private void OnMouseExited()
            {
                _hovered = false;
                StopTimer();
                Hide(_control);
            }

            private void OnHiddenOrExited()
            {
                _hovered = false;
                StopTimer();
                Hide(_control);
            }

            private void EnsureTimer()
            {
                if (_timer != null && GodotObject.IsInstanceValid(_timer))
                    return;

                _timer = new()
                {
                    OneShot = true,
                    WaitTime = _delaySeconds,
                };
                _timer.Timeout += ShowNow;
                _control.AddChild(_timer);
            }

            private void StopTimer()
            {
                if (_timer == null)
                    return;

                if (GodotObject.IsInstanceValid(_timer))
                {
                    _timer.Stop();
                    _timer.QueueFree();
                }

                _timer = null;
            }

            private void ShowNow()
            {
                if (!_hovered || Volatile.Read(ref _disposed) != 0 || !GodotObject.IsInstanceValid(_control) ||
                    !_control.IsInsideTree() || !_control.IsVisibleInTree())
                    return;

                var content = _provider();
                if (content == null)
                    return;

                Show(_control, content, _themeScope);
            }
        }
    }
}

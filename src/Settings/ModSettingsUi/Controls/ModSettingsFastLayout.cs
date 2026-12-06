using Godot;
using MegaCrit.Sts2.addons.mega_text;
using STS2RitsuLib.Ui.Layout;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Settings
{
    /// <summary>
    ///     <para xml:lang="en">Creates the reusable layout, page chrome, and controls used by RitsuLib settings pages.</para>
    ///     <para xml:lang="zh-CN">创建 RitsuLib 设置页面使用的可复用布局、页面框架与控件。</para>
    /// </summary>
    public static partial class ModSettingsUiFactory
    {
        internal partial class FastSettingLine : Control, IRitsuWidthConstrainedControl
        {
            private readonly RitsuShellThemeBinding? _themeBinding;
            private Control? _actionControl;
            private MegaRichTextLabel? _descriptionLabel;
            private bool _hasValueThemeMinSize;
            private bool _isModifiedFromDefault;
            private MegaRichTextLabel? _label;
            private string? _lastDescriptionText;
            private string? _lastLabelText;
            private Vector2 _lastValueThemeMinSize;
            private bool _layingOut;
            private int _layoutDeferDepth;
            private bool _layoutDirty;
            private float _layoutWidthOverride = -1f;
            private BoxEdges _lineMargins;
            private string? _readOnlyReason;
            private StyleBoxFlat _surfaceStyle;
            private bool _suppressChildMinSizeNotification;
            private Control? _valueControl;

            public FastSettingLine(Control? valueControl)
            {
                Name = "FastSettingLine";
                SizeFlagsHorizontal = SizeFlags.ExpandFill;
                MouseFilter = MouseFilterEnum.Ignore;
                ClipContents = false;

                var theme = RitsuShellTheme.Current;
                _lineMargins = ResolveLineMargins(theme);
                _surfaceStyle = CreateEntrySurfaceStyle();

                _label = CreateHeaderLabel(string.Empty, theme.Metric.FontSize.SettingLineTitle,
                    HorizontalAlignment.Left, null, theme.Text.RichTitle);
                _label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                _label.MinimumSizeChanged += OnChildMinimumSizeChanged;
                AddChild(_label);

                _valueControl = valueControl;
                if (_valueControl != null)
                {
                    PrepareValueControl(_valueControl, theme);
                    _valueControl.MinimumSizeChanged += OnChildMinimumSizeChanged;
                    AddChild(_valueControl);
                }

                _themeBinding = RitsuShellThemeBinding.Attach(this, ApplyTheme);
            }

            public FastSettingLine()
            {
                _surfaceStyle = CreateEntrySurfaceStyle();
            }

            internal int ReuseVersion { get; private set; }

            void IRitsuWidthConstrainedControl.SetLayoutWidthFromParent(float width)
            {
                var normalized = width > 1f ? width : -1f;
                if (Math.Abs(_layoutWidthOverride - normalized) < 0.5f)
                    return;
                _layoutWidthOverride = normalized;
            }

            internal T GetValueControl<T>() where T : Control
            {
                return (T)_valueControl!;
            }

            internal void SetModifiedFromDefault(bool isModified)
            {
                if (_isModifiedFromDefault == isModified)
                    return;

                _isModifiedFromDefault = isModified;
                QueueRedraw();
            }

            internal void SetReadOnlyReason(string? reason)
            {
                var normalized = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
                if (string.Equals(_readOnlyReason, normalized, StringComparison.Ordinal))
                    return;

                _readOnlyReason = normalized;
                TooltipText = _readOnlyReason ?? string.Empty;
                if (_readOnlyReason != null && MouseFilter == MouseFilterEnum.Ignore)
                    MouseFilter = MouseFilterEnum.Pass;
                QueueRedraw();
            }

            internal int Bind(ModSettingsUiContext context, Func<string> labelProvider,
                Func<string> descriptionProvider, Control? actionControl,
                ModSettingsText? labelRefreshSource = null, ModSettingsText? descriptionRefreshSource = null)
            {
                ReuseVersion++;
                Visible = true;
                MouseFilter = MouseFilterEnum.Ignore;
                ProcessMode = ProcessModeEnum.Inherit;
                Modulate = Colors.White;
                _isModifiedFromDefault = false;
                _readOnlyReason = null;
                TooltipText = string.Empty;
                _hasValueThemeMinSize = false;
                _themeBinding?.RebindForPool();
                _themeBinding?.ApplyLatestNow();

                using (DeferLineLayoutRequests())
                {
                    SetLabel(labelProvider());
                    SetDescription(descriptionProvider());
                    ReplaceActionControl(actionControl);

                    if (_valueControl != null)
                    {
                        PrepareValueControl(_valueControl, RitsuShellTheme.Current);
                        if (actionControl is ModSettingsActionsButton actionsButton)
                            AttachContextMenuTargets(this, _valueControl, actionsButton);
                    }
                }

                var version = ReuseVersion;
                var labelSpec = labelRefreshSource?.GetUiRefreshSpec() ?? ModSettingsUiRefreshSpec.StaticDisplay;
                RegisterRefreshWhenAlive(context, this, () =>
                {
                    if (ReuseVersion != version)
                        return;
                    SetLabel(labelProvider());
                }, labelSpec);
                var descriptionSpec = descriptionRefreshSource?.GetUiRefreshSpec() ??
                                      ModSettingsUiRefreshSpec.StaticDisplay;
                RegisterRefreshWhenAlive(context, this, () =>
                {
                    if (ReuseVersion != version)
                        return;
                    SetDescription(descriptionProvider());
                }, descriptionSpec);
                return version;
            }

            internal void ReleaseForPool()
            {
                ReuseVersion++;
                ClearEnabledStateRecursive(this);
                this.ReleaseFocusIfInsideTree();
                Visible = false;
                ProcessMode = ProcessModeEnum.Inherit;
                Modulate = Colors.White;
                MouseFilter = MouseFilterEnum.Ignore;
                TooltipText = string.Empty;
                _isModifiedFromDefault = false;
                _readOnlyReason = null;
                _lastLabelText = null;
                _lastDescriptionText = null;
                _layoutWidthOverride = -1f;
                _hasValueThemeMinSize = false;
                ClearPoolMetadata(this);
                if (_valueControl != null && IsInstanceValid(_valueControl))
                    ClearPoolMetadata(_valueControl);
                SetLabel(string.Empty);
                SetDescription(string.Empty);

                switch (_valueControl)
                {
                    case ModSettingsToggleControl toggle:
                        toggle.ClearBinding();
                        break;
                    case ModSettingsTextButton textButton:
                        textButton.ClearAction();
                        break;
                }

                ReplaceActionControl(null);
                if (GetParent() is { } parent)
                    parent.RemoveChild(this);
                ClearChildLayoutState();
            }

            internal void RefreshLayoutAfterAdded()
            {
                RequestLayout();
                CallDeferred(MethodName.DeferredRefreshLayoutAfterAdded);
            }

            private void DeferredRefreshLayoutAfterAdded()
            {
                if (!IsInsideTree())
                    return;

                RequestLayout();
            }

            public override void _Notification(int what)
            {
                base._Notification(what);
                if (what == NotificationEnterTree)
                {
                    RequestLayout();
                    return;
                }

                if (what == (int)NotificationResized)
                {
                    LayoutChildren();
                    return;
                }

                if (what != (int)NotificationThemeChanged)
                    return;
                ApplyTheme(RitsuShellTheme.Current);
            }

            public override Vector2 _GetMinimumSize()
            {
                var surfaceMargins = GetSurfaceMargins();
                var valueMin = GetVisibleMinSize(_valueControl);
                var actionMin = GetVisibleMinSize(_actionControl);
                var rowSeparation = ResolveRowSeparation();
                var availableContentWidth = ResolveCurrentContentWidth();
                var controlWidth = valueMin.X + actionMin.X;
                if (valueMin.X > 0f && actionMin.X > 0f)
                    controlWidth += rowSeparation;
                var stacked = ShouldStackVertically(availableContentWidth, controlWidth, rowSeparation);
                var textMin =
                    ComputeTextColumnMinSize(stacked ? availableContentWidth : ResolveCurrentTextColumnWidth());
                var controlsHeight = Math.Max(valueMin.Y, actionMin.Y);

                if (stacked)
                {
                    var splitActionRow = valueMin.X > 0f && actionMin.X > 0f &&
                                         availableContentWidth > 1f &&
                                         controlWidth > availableContentWidth;
                    var stackedControlsWidth = splitActionRow
                        ? Math.Max(valueMin.X, actionMin.X)
                        : controlWidth;
                    var stackedControlsHeight = splitActionRow
                        ? valueMin.Y + ResolveLeftColumnSeparation() + actionMin.Y
                        : controlsHeight;
                    var stackedWidth = Math.Max(textMin.X, stackedControlsWidth);
                    var stackedHeight = textMin.Y;
                    if (stackedControlsHeight > 0f)
                        stackedHeight += (stackedHeight > 0f ? ResolveLeftColumnSeparation() : 0f) +
                                         stackedControlsHeight;
                    return new(
                        _lineMargins.Left + _lineMargins.Right + surfaceMargins.Left + surfaceMargins.Right +
                        stackedWidth,
                        _lineMargins.Top + _lineMargins.Bottom + surfaceMargins.Top + surfaceMargins.Bottom +
                        stackedHeight);
                }

                if (availableContentWidth > 1f)
                {
                    actionMin.X = Math.Min(actionMin.X, availableContentWidth);
                    var remaining = Math.Max(0f, availableContentWidth - actionMin.X -
                                                 (actionMin.X > 0f ? rowSeparation : 0f));
                    valueMin.X = Math.Min(valueMin.X, remaining);
                    controlWidth = valueMin.X + actionMin.X +
                                   (valueMin.X > 0f && actionMin.X > 0f ? rowSeparation : 0f);
                }

                var rowWidth = textMin.X + controlWidth;
                if (textMin.X > 0f && controlWidth > 0f)
                    rowWidth += rowSeparation;
                var rowHeight = Math.Max(textMin.Y, controlsHeight);

                return new(
                    _lineMargins.Left + _lineMargins.Right + surfaceMargins.Left + surfaceMargins.Right + rowWidth,
                    _lineMargins.Top + _lineMargins.Bottom + surfaceMargins.Top + surfaceMargins.Bottom + rowHeight);
            }

            public override void _Draw()
            {
                var surfaceRect = GetSurfaceRect();
                DrawStyleBox(_surfaceStyle, surfaceRect);
                if (!_isModifiedFromDefault || surfaceRect.Size.Y <= 12f)
                    return;

                var theme = RitsuShellTheme.Current;
                var barColor = theme.State.FocusRing;
                var barRect = new Rect2(
                    surfaceRect.Position.X + 3f,
                    surfaceRect.Position.Y + 7f,
                    3f,
                    Mathf.Max(4f, surfaceRect.Size.Y - 14f));
                DrawRect(barRect, new(barColor.R, barColor.G, barColor.B, 0.85f));
            }

            protected void ReplaceValueControl(Control? next)
            {
                if (_valueControl != null && IsInstanceValid(_valueControl))
                {
                    _valueControl.MinimumSizeChanged -= OnChildMinimumSizeChanged;
                    if (_valueControl.GetParent() == this)
                        RemoveChild(_valueControl);
                }

                _valueControl = next;
                if (_valueControl != null)
                {
                    _hasValueThemeMinSize = false;
                    PrepareValueControl(_valueControl, RitsuShellTheme.Current);
                    _valueControl.MinimumSizeChanged += OnChildMinimumSizeChanged;
                    if (_valueControl.GetParent() != this)
                        AddChild(_valueControl);
                }

                RequestLayout();
            }

            private void ReplaceActionControl(Control? next)
            {
                if (_actionControl != null && IsInstanceValid(_actionControl))
                {
                    _actionControl.MinimumSizeChanged -= OnChildMinimumSizeChanged;
                    if (_actionControl.GetParent() == this)
                        RemoveChild(_actionControl);
                    _actionControl.QueueFree();
                }

                _actionControl = next;
                if (_actionControl == null)
                {
                    RequestLayout();
                    return;
                }

                _actionControl.SizeFlagsVertical = SizeFlags.ShrinkCenter;
                _actionControl.MinimumSizeChanged += OnChildMinimumSizeChanged;
                AddChild(_actionControl);
                RequestLayout();
            }

            private void ApplyTheme(RitsuShellTheme theme)
            {
                _lineMargins = ResolveLineMargins(theme);
                _surfaceStyle = CreateEntrySurfaceStyle();

                if (_label != null && IsInstanceValid(_label))
                {
                    var titleSize = theme.Metric.FontSize.SettingLineTitle;
                    _label.BeginBulkThemeOverride();
                    try
                    {
                        _label.AddThemeFontOverride("normal_font", theme.Font.Body);
                        _label.AddThemeFontOverride("bold_font", theme.Font.BodyBold);
                        _label.AddThemeFontSizeOverride("normal_font_size", titleSize);
                        _label.AddThemeFontSizeOverride("bold_font_size", titleSize);
                        _label.AddThemeFontSizeOverride("italics_font_size", titleSize);
                        _label.AddThemeFontSizeOverride("bold_italics_font_size", titleSize);
                        _label.AddThemeFontSizeOverride("mono_font_size", titleSize);
                    }
                    finally
                    {
                        _label.EndBulkThemeOverride();
                    }

                    _label.MinFontSize = Math.Max(14, titleSize - 3);
                    _label.MaxFontSize = titleSize;
                    _label.Modulate = theme.Text.RichTitle;
                    ResetSettingTitleLabelLayout(_label, theme);
                }

                if (_valueControl != null && IsInstanceValid(_valueControl))
                    PrepareValueControl(_valueControl, theme);

                RequestLayout();
            }

            private void PrepareValueControl(Control valueControl, RitsuShellTheme theme)
            {
                var defaultMin = new Vector2(
                    Math.Max(theme.Metric.Entry.ValueMinWidth, valueControl.CustomMinimumSize.X),
                    Mathf.Max(valueControl.CustomMinimumSize.Y, theme.Metric.Entry.ValueMinHeight));
                ModSettingsUiControlTheming.ApplyThemeDefaultMinSize(
                    valueControl,
                    ref _lastValueThemeMinSize,
                    ref _hasValueThemeMinSize,
                    defaultMin);
                valueControl.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
                valueControl.SizeFlagsVertical = SizeFlags.ShrinkCenter;
                valueControl.ProcessMode = ProcessModeEnum.Inherit;
                valueControl.Modulate = Colors.White;
            }

            private static void ClearPoolMetadata(Control control)
            {
                if (control.HasMeta(DisabledStylePathMetaKey))
                    control.RemoveMeta(DisabledStylePathMetaKey);
                if (control.HasMeta(ContextMenuButtonMetaKey))
                    control.RemoveMeta(ContextMenuButtonMetaKey);
            }

            private static BoxEdges ResolveLineMargins(RitsuShellTheme theme)
            {
                var lineMargins = RitsuShellThemeLayoutResolver.ResolveEdges(theme,
                    "components.entryLine.layout.margin", 8);
                return new(
                    RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.entryLine.layout.margin.left",
                        lineMargins.Left),
                    RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.entryLine.layout.margin.top", 4),
                    RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.entryLine.layout.margin.right",
                        lineMargins.Right),
                    RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.entryLine.layout.margin.bottom", 4));
            }

            private void SetLabel(string text)
            {
                var displayText = string.IsNullOrWhiteSpace(text)
                    ? ModSettingsLocalization.Get("entry.label.empty", "-")
                    : text;
                if (string.Equals(_lastLabelText, displayText, StringComparison.Ordinal) && _label is { Visible: true })
                    return;

                _lastLabelText = displayText;
                var label = EnsureRichLabel();
                label.SetTextAutoSize(displayText);
                ResetSettingTitleLabelLayout(label, RitsuShellTheme.Current);
                label.Visible = true;

                RequestLayout();
            }

            private void SetDescription(string text)
            {
                var normalized = string.IsNullOrWhiteSpace(text) ? string.Empty : text;
                if (string.Equals(_lastDescriptionText, normalized, StringComparison.Ordinal))
                    return;

                _lastDescriptionText = normalized;
                if (normalized.Length == 0)
                {
                    if (_descriptionLabel != null)
                    {
                        _descriptionLabel.SetTextAutoSize(string.Empty);
                        _descriptionLabel.Visible = false;
                    }

                    RequestLayout();
                    return;
                }

                var descriptionLabel = EnsureRichDescriptionLabel();
                descriptionLabel.SetTextAutoSize(normalized);
                descriptionLabel.Visible = true;

                RequestLayout();
            }

            private MegaRichTextLabel EnsureRichLabel()
            {
                if (_label != null)
                    return _label;

                _label = CreateHeaderLabel(string.Empty, RitsuShellTheme.Current.Metric.FontSize.SettingLineTitle,
                    HorizontalAlignment.Left, null, RitsuShellTheme.Current.Text.RichTitle);
                ResetSettingTitleLabelLayout(_label, RitsuShellTheme.Current);
                _label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                _label.MinimumSizeChanged += OnChildMinimumSizeChanged;
                AddChild(_label);
                return _label;
            }

            private static void ResetSettingTitleLabelLayout(MegaRichTextLabel label, RitsuShellTheme theme)
            {
                var minHeight = ResolveSettingTitleLineMinHeight(theme);
                if (label.CustomMinimumSize.Y < minHeight)
                    label.CustomMinimumSize = new(label.CustomMinimumSize.X, minHeight);
                label.ScrollActive = false;
                label.ScrollToLine(0);
            }

            private MegaRichTextLabel EnsureRichDescriptionLabel()
            {
                if (_descriptionLabel != null)
                    return _descriptionLabel;

                _descriptionLabel = CreateDescriptionLabel(string.Empty);
                _descriptionLabel.MinimumSizeChanged += OnChildMinimumSizeChanged;
                AddChild(_descriptionLabel);
                return _descriptionLabel;
            }

            private void OnChildMinimumSizeChanged()
            {
                if (_suppressChildMinSizeNotification || _layingOut)
                    return;
                RequestLayout();
            }

            private void RequestLayout()
            {
                if (_layoutDeferDepth > 0)
                {
                    _layoutDirty = true;
                    return;
                }

                UpdateMinimumSize();
                LayoutChildren();
                QueueRedraw();
                FastVerticalStack.RequestAncestorLayouts(this);
            }

            private IDisposable DeferLineLayoutRequests()
            {
                _layoutDeferDepth++;
                return new LineLayoutScope(this);
            }

            private void LayoutChildren()
            {
                if (!IsInsideTree() || _layingOut)
                    return;

                _layingOut = true;
                try
                {
                    var content = GetContentRect();
                    var rowSeparation = ResolveRowSeparation();
                    var columnSeparation = ResolveLeftColumnSeparation();
                    var actionMin = GetVisibleMinSize(_actionControl);
                    var valueMin = GetVisibleMinSize(_valueControl);
                    var contentLeft = content.Position.X;
                    var right = content.Position.X + content.Size.X;
                    var controlWidth = valueMin.X + actionMin.X +
                                       (valueMin.X > 0f && actionMin.X > 0f ? rowSeparation : 0f);
                    var stacked = ShouldStackVertically(content.Size.X, controlWidth, rowSeparation);

                    if (stacked)
                    {
                        var fullTextWidth = Math.Max(0f, content.Size.X);
                        PrepareTextLabelWidth(_label, fullTextWidth);
                        PrepareTextLabelWidth(_descriptionLabel, fullTextWidth);
                        var stackedLabelMin = GetLabelMinSize();
                        var stackedDescMin = GetDescriptionMinSize();
                        var curY = content.Position.Y;

                        if (_label is { Visible: true })
                        {
                            _label.Position = new(contentLeft, curY);
                            _label.Size = new(fullTextWidth, stackedLabelMin.Y);
                            curY += stackedLabelMin.Y;
                        }

                        if (_descriptionLabel is { Visible: true })
                        {
                            if (curY > content.Position.Y)
                                curY += columnSeparation;
                            _descriptionLabel.Position = new(contentLeft, curY);
                            _descriptionLabel.Size = new(fullTextWidth, stackedDescMin.Y);
                            curY += stackedDescMin.Y;
                        }

                        if (curY > content.Position.Y)
                            curY += columnSeparation;

                        var splitActionRow = _valueControl is { Visible: true } &&
                                             _actionControl is { Visible: true } &&
                                             controlWidth > content.Size.X;
                        if (splitActionRow)
                        {
                            _valueControl!.Position = new(contentLeft, curY);
                            _valueControl.Size = new(Math.Max(0f, content.Size.X), valueMin.Y);
                            curY += valueMin.Y + columnSeparation;
                            var actionWidth = Math.Min(actionMin.X, Math.Max(0f, content.Size.X));
                            _actionControl!.Position = new(right - actionWidth, curY);
                            _actionControl.Size = new(actionWidth, actionMin.Y);
                        }
                        else
                        {
                            var controlsRowHeight = Math.Max(valueMin.Y, actionMin.Y);
                            var controlsRight = right;
                            if (_actionControl is { Visible: true })
                            {
                                var actionWidth = Math.Min(actionMin.X, Math.Max(0f, controlsRight - contentLeft));
                                _actionControl.Position = new(controlsRight - actionWidth,
                                    curY + Math.Max(0f, (controlsRowHeight - actionMin.Y) * 0.5f));
                                _actionControl.Size = new(actionWidth, actionMin.Y);
                                controlsRight -= actionWidth + rowSeparation;
                            }

                            if (_valueControl is { Visible: true })
                            {
                                _valueControl.Position = new(contentLeft,
                                    curY + Math.Max(0f, (controlsRowHeight - valueMin.Y) * 0.5f));
                                _valueControl.Size = new(Math.Max(0f, controlsRight - contentLeft), valueMin.Y);
                            }
                        }

                        return;
                    }

                    if (_actionControl is { Visible: true })
                    {
                        var actionWidth = Math.Min(actionMin.X, Math.Max(0f, right - contentLeft));
                        _actionControl.Position = new(right - actionWidth,
                            content.Position.Y + Math.Max(0f, (content.Size.Y - actionMin.Y) * 0.5f));
                        _actionControl.Size = new(actionWidth, actionMin.Y);
                        right -= actionWidth + rowSeparation;
                    }

                    if (_valueControl is { Visible: true })
                    {
                        var valueWidth = Math.Min(valueMin.X, Math.Max(0f, right - contentLeft));
                        _valueControl.Position = new(right - valueWidth,
                            content.Position.Y + Math.Max(0f, (content.Size.Y - valueMin.Y) * 0.5f));
                        _valueControl.Size = new(valueWidth, valueMin.Y);
                        right -= valueWidth + rowSeparation;
                    }

                    var textWidth = Math.Max(0f, right - content.Position.X);
                    PrepareTextLabelWidth(_label, textWidth);
                    PrepareTextLabelWidth(_descriptionLabel, textWidth);
                    var labelMin = GetLabelMinSize();
                    var descriptionMin = GetDescriptionMinSize();
                    var textHeight = labelMin.Y;
                    if (descriptionMin.Y > 0f)
                        textHeight += columnSeparation + descriptionMin.Y;
                    var y = content.Position.Y + Math.Max(0f, (content.Size.Y - textHeight) * 0.5f);

                    if (_label is { Visible: true })
                    {
                        _label.Position = new(content.Position.X, y);
                        _label.Size = new(textWidth, labelMin.Y);
                        y += labelMin.Y;
                    }

                    y += columnSeparation;
                    if (_descriptionLabel is not { Visible: true }) return;
                    _descriptionLabel.Position = new(content.Position.X, y);
                    _descriptionLabel.Size = new(textWidth, descriptionMin.Y);
                }
                finally
                {
                    _layingOut = false;
                }
            }

            private void PrepareTextLabelWidth(MegaRichTextLabel? label, float width)
            {
                if (label is not { Visible: true } || width <= 1f)
                    return;

                if (Math.Abs(label.Size.X - width) < 0.5f)
                    return;

                var prevSuppress = _suppressChildMinSizeNotification;
                _suppressChildMinSizeNotification = true;
                try
                {
                    label.Size = new(width, Math.Max(label.Size.Y, label.CustomMinimumSize.Y));
                    label.UpdateMinimumSize();
                }
                finally
                {
                    _suppressChildMinSizeNotification = prevSuppress;
                }
            }

            private void ClearChildLayoutState()
            {
                ClearControlLayout(_label);
                ClearControlLayout(_descriptionLabel);
                ClearControlLayout(_valueControl);
                ClearControlLayout(_actionControl);
                Size = Vector2.Zero;
                CustomMinimumSize = Vector2.Zero;
            }

            private static void ClearControlLayout(Control? control)
            {
                if (control == null || !IsInstanceValid(control))
                    return;

                control.Position = Vector2.Zero;
                control.Size = Vector2.Zero;
            }

            private bool ShouldStackVertically(float availableContentWidth, float controlWidth, float rowSeparation)
            {
                const float minHorizontalLabelWidth = 160f;
                if (availableContentWidth <= 1f || controlWidth <= 0f)
                    return false;

                var hasText = _label is { Visible: true } || _descriptionLabel is { Visible: true };
                return hasText && availableContentWidth < controlWidth + rowSeparation + minHorizontalLabelWidth;
            }

            private Vector2 ComputeTextColumnMinSize(float currentTextWidth)
            {
                PrepareTextLabelWidth(_label, currentTextWidth);
                PrepareTextLabelWidth(_descriptionLabel, currentTextWidth);
                var labelMin = GetLabelMinSize();
                var descriptionMin = GetDescriptionMinSize();
                var height = labelMin.Y;
                if (descriptionMin.Y > 0f)
                    height += ResolveLeftColumnSeparation() + descriptionMin.Y;
                return new(Math.Min(Math.Max(labelMin.X, descriptionMin.X), ResolveTextColumnMaxMinimumWidth()),
                    height);
            }

            private float ResolveCurrentTextColumnWidth()
            {
                var contentWidth = ResolveCurrentContentWidth();
                if (contentWidth <= 1f)
                    return 0f;

                var actionMin = GetVisibleMinSize(_actionControl);
                var valueMin = GetVisibleMinSize(_valueControl);
                var rowSeparation = ResolveRowSeparation();
                var controlWidth = valueMin.X + actionMin.X;
                if (valueMin.X > 0f && actionMin.X > 0f)
                    controlWidth += rowSeparation;
                if (controlWidth > 0f)
                    controlWidth += rowSeparation;
                return Math.Max(0f, contentWidth - controlWidth);
            }

            private float ResolveCurrentContentWidth()
            {
                var effectiveWidth = _layoutWidthOverride > 1f ? _layoutWidthOverride : Size.X;
                if (effectiveWidth <= 1f)
                    return 0f;

                var surfaceMargins = GetSurfaceMargins();
                return Math.Max(0f,
                    effectiveWidth - _lineMargins.Left - _lineMargins.Right -
                    surfaceMargins.Left - surfaceMargins.Right);
            }

            private Rect2 GetSurfaceRect()
            {
                return new(
                    _lineMargins.Left,
                    _lineMargins.Top,
                    Math.Max(0f, Size.X - _lineMargins.Left - _lineMargins.Right),
                    Math.Max(0f, Size.Y - _lineMargins.Top - _lineMargins.Bottom));
            }

            private Rect2 GetContentRect()
            {
                var surface = GetSurfaceRect();
                var margins = GetSurfaceMargins();
                return new(
                    surface.Position.X + margins.Left,
                    surface.Position.Y + margins.Top,
                    Math.Max(0f, surface.Size.X - margins.Left - margins.Right),
                    Math.Max(0f, surface.Size.Y - margins.Top - margins.Bottom));
            }

            private BoxEdges GetSurfaceMargins()
            {
                return new(
                    Mathf.RoundToInt(_surfaceStyle.ContentMarginLeft),
                    Mathf.RoundToInt(_surfaceStyle.ContentMarginTop),
                    Mathf.RoundToInt(_surfaceStyle.ContentMarginRight),
                    Mathf.RoundToInt(_surfaceStyle.ContentMarginBottom));
            }

            private Vector2 GetLabelMinSize()
            {
                return GetVisibleMinSize(_label);
            }

            private Vector2 GetDescriptionMinSize()
            {
                return GetVisibleMinSize(_descriptionLabel);
            }

            private static Vector2 GetVisibleMinSize(Control? control)
            {
                return control is { Visible: true } ? control.GetCombinedMinimumSize() : Vector2.Zero;
            }

            private static int ResolveRowSeparation()
            {
                return RitsuShellThemeLayoutResolver.ResolveInt("components.entryLine.layout.rowSeparation", 20);
            }

            private static int ResolveLeftColumnSeparation()
            {
                return RitsuShellThemeLayoutResolver.ResolveInt(
                    "components.entryLine.layout.leftColumnSeparation", 5);
            }

            private static int ResolveSettingTitleLineMinHeight(RitsuShellTheme theme)
            {
                return RitsuShellThemeLayoutResolver.ResolveInt(
                    theme,
                    "components.entryLine.layout.titleMinHeight",
                    Mathf.CeilToInt(theme.Metric.FontSize.SettingLineTitle * 1.35f));
            }

            private static int ResolveTextColumnMaxMinimumWidth()
            {
                return RitsuShellThemeLayoutResolver.ResolveInt(
                    "components.entryLine.layout.textColumnMaxMinimumWidth", 360);
            }

            private sealed class LineLayoutScope(FastSettingLine line) : IDisposable
            {
                private bool _disposed;

                public void Dispose()
                {
                    if (_disposed)
                        return;

                    _disposed = true;
                    line._layoutDeferDepth = Math.Max(0, line._layoutDeferDepth - 1);
                    if (line._layoutDeferDepth != 0 || !line._layoutDirty)
                        return;

                    line._layoutDirty = false;
                    line.RequestLayout();
                }
            }
        }

        private sealed partial class FastPageHeaderBar : Control, IRitsuWidthConstrainedControl
        {
            private readonly Control? _backButton;
            private readonly Control? _description;
            private readonly Control? _title;
            private readonly Control? _trailingMenu;
            private bool _layingOut;
            private float _layoutWidthOverride = -1f;
            private StyleBoxFlat? _trayStyle;

            public FastPageHeaderBar(
                Control title,
                Control description,
                Control? backButton,
                Control? trailingMenu)
            {
                _title = title;
                _description = description;
                _backButton = backButton;
                _trailingMenu = trailingMenu;
                _trayStyle = CreatePageToolbarTrayStyle();
                SizeFlagsHorizontal = SizeFlags.ExpandFill;
                MouseFilter = MouseFilterEnum.Ignore;
                ClipContents = false;

                if (_backButton != null)
                    AddChild(_backButton);
                AddChild(_title);
                AddChild(_description);
                if (_trailingMenu != null)
                    AddChild(_trailingMenu);

                RitsuShellThemeBinding.Attach(this, ApplyTheme);
            }

            public FastPageHeaderBar()
            {
            }

            void IRitsuWidthConstrainedControl.SetLayoutWidthFromParent(float width)
            {
                var normalized = width > 1f ? width : -1f;
                if (Math.Abs(_layoutWidthOverride - normalized) < 0.5f)
                    return;
                _layoutWidthOverride = normalized;
            }

            private void ApplyTheme(RitsuShellTheme theme)
            {
                _trayStyle = CreatePageToolbarTrayStyle();
                if (_title is MegaRichTextLabel titleLabel && IsInstanceValid(titleLabel))
                    titleLabel.Modulate = theme.Text.RichTitle;
                if (_description is MegaRichTextLabel descLabel && IsInstanceValid(descLabel))
                {
                    var descSize = theme.Metric.FontSize.PageDescription;
                    descLabel.BeginBulkThemeOverride();
                    try
                    {
                        descLabel.AddThemeFontSizeOverride("normal_font_size", descSize);
                        descLabel.AddThemeFontSizeOverride("bold_font_size", descSize);
                        descLabel.AddThemeFontSizeOverride("italics_font_size", descSize);
                        descLabel.AddThemeFontSizeOverride("bold_italics_font_size", descSize);
                        descLabel.AddThemeFontSizeOverride("mono_font_size", descSize);
                    }
                    finally
                    {
                        descLabel.EndBulkThemeOverride();
                    }

                    descLabel.MaxFontSize = descSize;
                    descLabel.Modulate = theme.Text.RichSecondary;
                }

                RequestLayout();
            }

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

            public override Vector2 _GetMinimumSize()
            {
                var margins = GetTrayMargins();
                var centerMin = GetCenterMinSize();
                var sideMin = ResolveSideSlotMinSize();
                var rowSeparation = ResolveRowSeparation();
                var backMin = GetVisibleMinSize(_backButton);
                var trailingMin = GetVisibleMinSize(_trailingMenu);
                var sideWidth = Math.Max(sideMin.X, Math.Max(backMin.X, trailingMin.X));
                return new(
                    margins.Left + margins.Right + sideWidth * 2f + rowSeparation * 2f + centerMin.X,
                    margins.Top + margins.Bottom + Math.Max(sideMin.Y,
                        Math.Max(centerMin.Y, Math.Max(backMin.Y, trailingMin.Y))));
            }

            public override void _Draw()
            {
                DrawStyleBox(_trayStyle, new(Vector2.Zero, Size));
            }

            private void RequestLayout()
            {
                UpdateMinimumSize();
                LayoutChildren();
                QueueRedraw();
                FastVerticalStack.RequestAncestorLayouts(this);
            }

            private void LayoutChildren()
            {
                if (!IsInsideTree() || _layingOut)
                    return;

                _layingOut = true;
                try
                {
                    var margins = GetTrayMargins();
                    var rowSeparation = ResolveRowSeparation();
                    var centerSeparation = ResolveCenterSeparation();
                    var sideMin = ResolveSideSlotMinSize();
                    var effectiveWidth = Size.X > 1f ? Size.X : Math.Max(0f, _layoutWidthOverride);
                    var contentX = (float)margins.Left;
                    var contentY = (float)margins.Top;
                    var contentWidth = Math.Max(0f, effectiveWidth - margins.Left - margins.Right);
                    var contentHeight = Math.Max(0f, Size.Y - margins.Top - margins.Bottom);
                    var sideWidth = sideMin.X;
                    var titleMin = GetVisibleMinSize(_title);
                    var descriptionMin = GetVisibleMinSize(_description);
                    var centerHeight = titleMin.Y;
                    if (descriptionMin.Y > 0f)
                        centerHeight += centerSeparation + descriptionMin.Y;

                    LayoutSideControl(_backButton, new(contentX, contentY, sideWidth, contentHeight), false);
                    LayoutSideControl(_trailingMenu,
                        new(contentX + contentWidth - sideWidth, contentY, sideWidth, contentHeight), true);

                    var centerX = contentX + sideWidth + rowSeparation;
                    var centerWidth = Math.Max(0f, contentWidth - sideWidth * 2f - rowSeparation * 2f);
                    var y = contentY + Math.Max(0f, (contentHeight - centerHeight) * 0.5f);
                    if (_title is { Visible: true })
                    {
                        _title.Position = new(centerX, y);
                        _title.Size = new(centerWidth, titleMin.Y);
                        y += titleMin.Y;
                    }

                    if (_description is { Visible: false } or null)
                        return;
                    y += centerSeparation;
                    _description.Position = new(centerX, y);
                    _description.Size = new(centerWidth, descriptionMin.Y);
                }
                finally
                {
                    _layingOut = false;
                }
            }

            private static void LayoutSideControl(Control? control, Rect2 slot, bool alignEnd)
            {
                if (control is not { Visible: true })
                    return;

                var min = control.GetCombinedMinimumSize();
                control.Position = new(
                    alignEnd ? slot.Position.X + Math.Max(0f, slot.Size.X - min.X) : slot.Position.X,
                    slot.Position.Y + Math.Max(0f, (slot.Size.Y - min.Y) * 0.5f));
                control.Size = min;
            }

            private Vector2 GetCenterMinSize()
            {
                var titleMin = GetVisibleMinSize(_title);
                var descriptionMin = GetVisibleMinSize(_description);
                var sep = ResolveCenterSeparation();
                var height = titleMin.Y;
                if (descriptionMin.Y > 0f)
                    height += sep + descriptionMin.Y;
                return new(Math.Max(titleMin.X, descriptionMin.X), height);
            }

            private BoxEdges GetTrayMargins()
            {
                if (_trayStyle != null)
                    return new(
                        Mathf.RoundToInt(_trayStyle.ContentMarginLeft),
                        Mathf.RoundToInt(_trayStyle.ContentMarginTop),
                        Mathf.RoundToInt(_trayStyle.ContentMarginRight),
                        Mathf.RoundToInt(_trayStyle.ContentMarginBottom));
                return default;
            }

            private static Vector2 GetVisibleMinSize(Control? control)
            {
                return control is { Visible: true } ? control.GetCombinedMinimumSize() : Vector2.Zero;
            }

            private static Vector2 ResolveSideSlotMinSize()
            {
                return RitsuShellThemeLayoutResolver.ResolveMinSize(
                    "components.pageToolbar.layout.sideSlot.minSize",
                    new(104f, 44f));
            }

            private static int ResolveRowSeparation()
            {
                return RitsuShellThemeLayoutResolver.ResolveInt("components.pageToolbar.layout.rowSeparation", 10);
            }

            private static int ResolveCenterSeparation()
            {
                return RitsuShellThemeLayoutResolver.ResolveInt("components.pageToolbar.layout.centerSeparation", 5);
            }
        }
    }
}

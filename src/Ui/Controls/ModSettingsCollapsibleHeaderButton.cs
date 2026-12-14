using Godot;
using STS2RitsuLib.Ui.Layout;
using STS2RitsuLib.Ui.Shell;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Settings
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         A themed expandable-section header button with a title, optional subtitle, and selection indicator.
    ///         Use on the Godot main thread.
    ///     </para>
    ///     <para xml:lang="zh-CN">带标题、可选副标题和选中指示器的主题折叠栏标题按钮。请在 Godot 主线程使用。</para>
    /// </summary>
    public sealed partial class ModSettingsCollapsibleHeaderButton : ModSettingsGamepadCompatibleButton
    {
        private bool _applyingSelectedState;
        private Label? _arrowLabel;
        private Label? _badgeLabel;
        private bool _contentEnabled = true;
        private Vector2 _dynamicMinimumSize;
        private BoxEdges _headerPadding;
        private int _headerSeparation;
        private bool _selected;
        private string? _subtitle;
        private Label? _subtitleLabel;
        private string? _summaryBadgeText;
        private int _textSeparation;
        private string _title = string.Empty;
        private Label? _titleLabel;
        private bool _visualContentEnabled;
        private bool _visualSelected;
        private bool _visualStateApplied;

        /// <summary>
        ///     <para xml:lang="en">Creates and configures a collapsible section header button on the Godot main thread.</para>
        ///     <para xml:lang="zh-CN">在 Godot 主线程创建并配置折叠栏标题按钮。</para>
        /// </summary>
        /// <param name="title">
        ///     <para xml:lang="en">The header title text. Cannot be <see langword="null" />, though an empty string is allowed.</para>
        ///     <para xml:lang="zh-CN">标题文本；不能为 <see langword="null" />，但允许为空字符串。</para>
        /// </param>
        /// <param name="subtitle">
        ///     <para xml:lang="en">Optional subtitle text shown below the title; <see langword="null" /> or whitespace hides it.</para>
        ///     <para xml:lang="zh-CN">显示在标题下方的可选副标题；为 <see langword="null" /> 或空白字符串时隐藏。</para>
        /// </param>
        /// <param name="action">
        ///     <para xml:lang="en">The callback invoked when the header is pressed; exceptions thrown by the callback propagate.</para>
        ///     <para xml:lang="zh-CN">按下标题时调用的回调；回调抛出的异常会继续向上传播。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="title" /> or <paramref name="action" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="title" /> 或 <paramref name="action" /> 为 <see langword="null" />。</para>
        /// </exception>
        public ModSettingsCollapsibleHeaderButton(string title, string? subtitle, Action action)
        {
            ArgumentNullException.ThrowIfNull(title);
            ArgumentNullException.ThrowIfNull(action);
            _title = title;
            _subtitle = subtitle;
            FocusMode = FocusModeEnum.All;
            MouseFilter = MouseFilterEnum.Stop;
            Flat = false;
            ClipContents = false;
            Text = string.Empty;
            CustomMinimumSize = ResolveHeaderMinSize(subtitle);
            SizeFlagsHorizontal = SizeFlags.ExpandFill;

            AddThemeStyleboxOverride("normal", CreateHeaderStyle(false, false, true));
            AddThemeStyleboxOverride("hover", CreateHeaderStyle(false, true, true));
            AddThemeStyleboxOverride("pressed", CreateHeaderStyle(true, true, true));
            AddThemeStyleboxOverride("focus", CreateHeaderFocusStyle(false, true));

            var headerPadding = RitsuShellThemeLayoutResolver.ResolveEdges(
                "components.collapsible.layout.header.padding", 14);
            _headerPadding = new(
                RitsuShellThemeLayoutResolver.ResolveInt("components.collapsible.layout.header.padding.left",
                    headerPadding.Left),
                RitsuShellThemeLayoutResolver.ResolveInt("components.collapsible.layout.header.padding.top", 10),
                RitsuShellThemeLayoutResolver.ResolveInt("components.collapsible.layout.header.padding.right",
                    headerPadding.Right),
                RitsuShellThemeLayoutResolver.ResolveInt("components.collapsible.layout.header.padding.bottom", 10));
            _headerSeparation = RitsuShellThemeLayoutResolver.ResolveInt(
                "components.collapsible.layout.header.separation", 12);
            _textSeparation = RitsuShellThemeLayoutResolver.ResolveInt(
                "components.collapsible.layout.header.textSeparation", 2);

            var arrowLabel = new Label
            {
                CustomMinimumSize = RitsuShellThemeLayoutResolver.ResolveMinSize(
                    "components.collapsible.layout.header.arrow.minSize",
                    new(28f, 28f)),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
            };
            arrowLabel.AddThemeFontOverride("font", RitsuShellTheme.Current.Font.BodyBold);
            arrowLabel.AddThemeFontSizeOverride("font_size", RitsuShellTheme.Current.Metric.FontSize.HeaderArrow);
            arrowLabel.AddThemeColorOverride("font_color", RitsuShellTheme.Current.Text.RichSecondary);
            AddChild(arrowLabel);
            _arrowLabel = arrowLabel;

            var titleLabel = new Label
            {
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = MouseFilterEnum.Ignore,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                ClipText = false,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            titleLabel.AddThemeFontOverride("font", RitsuShellTheme.Current.Font.BodyBold);
            titleLabel.AddThemeFontSizeOverride("font_size", RitsuShellTheme.Current.Metric.FontSize.HeaderTitle);
            titleLabel.AddThemeColorOverride("font_color", RitsuShellTheme.Current.Text.LabelPrimary);
            AddChild(titleLabel);
            _titleLabel = titleLabel;

            var subtitleLabel = new Label
            {
                Text = subtitle ?? string.Empty,
                Visible = !string.IsNullOrWhiteSpace(subtitle),
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                ClipText = false,
            };
            subtitleLabel.AddThemeFontOverride("font", RitsuShellTheme.Current.Font.Body);
            subtitleLabel.AddThemeFontSizeOverride("font_size", RitsuShellTheme.Current.Metric.FontSize.HeaderSubtitle);
            subtitleLabel.AddThemeColorOverride("font_color", RitsuShellTheme.Current.Text.LabelSecondary);
            AddChild(subtitleLabel);
            _subtitleLabel = subtitleLabel;

            var badgeLabel = new Label
            {
                Visible = false,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
            };
            AddChild(badgeLabel);
            _badgeLabel = badgeLabel;

            RitsuShellThemeBinding.Attach(this, ApplyTheme, applyImmediately: true);
            Pressed += action;
        }

        /// <summary>
        ///     <para xml:lang="en">Initializes an unconfigured header button for Godot scene deserialization.</para>
        ///     <para xml:lang="zh-CN">为 Godot 场景反序列化初始化尚未配置的标题按钮。</para>
        /// </summary>
        public ModSettingsCollapsibleHeaderButton()
        {
        }

        /// <summary>
        ///     <para xml:lang="en">Updates the title and optional subtitle and requests layout.</para>
        ///     <para xml:lang="zh-CN">更新标题与可选副标题，并请求重新布局。</para>
        /// </summary>
        /// <param name="title">
        ///     <para xml:lang="en">The header title text. Cannot be <see langword="null" />, though an empty string is allowed.</para>
        ///     <para xml:lang="zh-CN">标题文本；不能为 <see langword="null" />，但允许为空字符串。</para>
        /// </param>
        /// <param name="subtitle">
        ///     <para xml:lang="en">Optional subtitle text shown below the title; <see langword="null" /> or whitespace hides it.</para>
        ///     <para xml:lang="zh-CN">显示在标题下方的可选副标题；为 <see langword="null" /> 或空白字符串时隐藏。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="title" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="title" /> 为 <see langword="null" />。</para>
        /// </exception>
        public void SetTexts(string title, string? subtitle)
        {
            ArgumentNullException.ThrowIfNull(title);
            _title = title;
            _subtitle = subtitle;
            if (_titleLabel != null)
                _titleLabel.Text = title;
            if (_subtitleLabel != null)
            {
                _subtitleLabel.Text = subtitle ?? string.Empty;
                _subtitleLabel.Visible = !string.IsNullOrWhiteSpace(subtitle);
            }

            CustomMinimumSize = ResolveHeaderMinSize(subtitle);
            RequestLayout();
        }

        /// <inheritdoc />
        public override Vector2 _GetMinimumSize()
        {
            return new(
                Math.Max(CustomMinimumSize.X, _dynamicMinimumSize.X),
                Math.Max(CustomMinimumSize.Y, _dynamicMinimumSize.Y));
        }

        /// <inheritdoc />
        public override void _Ready()
        {
            if (_titleLabel != null)
                _titleLabel.Text = _title;
            if (_subtitleLabel != null)
                _subtitleLabel.Text = _subtitle ?? string.Empty;
            ApplySelectedState();
            RequestLayout();
        }

        /// <inheritdoc />
        public override void _Notification(int what)
        {
            base._Notification(what);
            switch (what)
            {
                case (int)NotificationResized:
                    LayoutLabels();
                    break;
                case (int)NotificationThemeChanged:
                    if (_applyingSelectedState)
                    {
                        RequestLayout();
                        break;
                    }

                    ApplyTheme(RitsuShellTheme.Current);
                    break;
            }
        }

        internal void SetCollapsedSummary(string? summary)
        {
            _summaryBadgeText = string.IsNullOrWhiteSpace(summary) ? null : summary.Trim();
            UpdateBadgeVisibility();
            RequestLayout();
        }

        private void UpdateBadgeVisibility()
        {
            if (_badgeLabel == null)
                return;

            var showBadge = !_selected && !string.IsNullOrWhiteSpace(_summaryBadgeText);
            _badgeLabel.Text = _summaryBadgeText ?? string.Empty;
            _badgeLabel.Visible = showBadge;
        }

        private void ApplyTheme(RitsuShellTheme theme)
        {
            RefreshLayoutTokens(theme);
            CustomMinimumSize = ResolveHeaderMinSize(_subtitle);

            if (_arrowLabel != null)
            {
                _arrowLabel.BeginBulkThemeOverride();
                try
                {
                    _arrowLabel.AddThemeFontOverride("font", theme.Font.BodyBold);
                    _arrowLabel.AddThemeFontSizeOverride("font_size", theme.Metric.FontSize.HeaderArrow);
                    _arrowLabel.AddThemeColorOverride("font_color", theme.Text.RichSecondary);
                }
                finally
                {
                    _arrowLabel.EndBulkThemeOverride();
                }
            }

            if (_titleLabel != null)
            {
                _titleLabel.BeginBulkThemeOverride();
                try
                {
                    _titleLabel.AddThemeFontOverride("font", theme.Font.BodyBold);
                    _titleLabel.AddThemeFontSizeOverride("font_size", theme.Metric.FontSize.HeaderTitle);
                    _titleLabel.AddThemeColorOverride("font_color", theme.Text.LabelPrimary);
                }
                finally
                {
                    _titleLabel.EndBulkThemeOverride();
                }
            }

            if (_subtitleLabel != null)
            {
                _subtitleLabel.BeginBulkThemeOverride();
                try
                {
                    _subtitleLabel.AddThemeFontOverride("font", theme.Font.Body);
                    _subtitleLabel.AddThemeFontSizeOverride("font_size", theme.Metric.FontSize.HeaderSubtitle);
                    _subtitleLabel.AddThemeColorOverride("font_color", theme.Text.LabelSecondary);
                }
                finally
                {
                    _subtitleLabel.EndBulkThemeOverride();
                }
            }

            if (_badgeLabel != null)
            {
                _badgeLabel.BeginBulkThemeOverride();
                try
                {
                    _badgeLabel.AddThemeFontOverride("font", theme.Font.BodyBold);
                    _badgeLabel.AddThemeFontSizeOverride("font_size", theme.Metric.FontSize.PillCount);
                    _badgeLabel.AddThemeColorOverride("font_color", theme.Text.LabelSecondary);
                }
                finally
                {
                    _badgeLabel.EndBulkThemeOverride();
                }
            }

            _visualStateApplied = false;
            ApplySelectedState();
            RequestLayout();
        }

        /// <summary>
        ///     <para xml:lang="en">Updates the selection indicator without invoking the pressed callback.</para>
        ///     <para xml:lang="zh-CN">更新选中指示器，而不触发按下回调。</para>
        /// </summary>
        /// <param name="selected">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to display the selected, expanded indicator; <see langword="false" /> to
        ///         display the collapsed indicator.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时显示选中展开指示器；为 <see langword="false" /> 时显示折叠指示器。</para>
        /// </param>
        public void SetSelected(bool selected)
        {
            _selected = selected;
            ApplySelectedState();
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
            ApplySelectedState();
        }

        private void ApplySelectedState()
        {
            if (_visualStateApplied && _visualSelected == _selected && _visualContentEnabled == _contentEnabled)
                return;

            _visualSelected = _selected;
            _visualContentEnabled = _contentEnabled;
            _visualStateApplied = true;

            _applyingSelectedState = true;
            BeginBulkThemeOverride();
            try
            {
                var theme = RitsuShellTheme.Current;
                AddThemeStyleboxOverride("normal", CreateHeaderStyle(theme, _selected, false, _contentEnabled));
                AddThemeStyleboxOverride("hover", CreateHeaderStyle(theme, _selected, true, _contentEnabled));
                AddThemeStyleboxOverride("pressed", CreateHeaderStyle(theme, true, true, _contentEnabled));
                AddThemeStyleboxOverride("focus", CreateHeaderFocusStyle(theme, _selected, _contentEnabled));
            }
            finally
            {
                EndBulkThemeOverride();
                _applyingSelectedState = false;
            }

            if (_arrowLabel != null)
                _arrowLabel.Text = _selected ? "▼" : "▶";
            UpdateBadgeVisibility();

            var opacity = _contentEnabled ? 1f : ResolveDisabledOpacityFactor();
            ApplyLabelOpacity(_arrowLabel, opacity);
            ApplyLabelOpacity(_titleLabel, opacity);
            ApplyLabelOpacity(_subtitleLabel, opacity);
            ApplyLabelOpacity(_badgeLabel, opacity);
            QueueRedraw();
        }

        private void RequestLayout()
        {
            UpdateMinimumSize();
            LayoutLabels();
        }

        private void RequestAncestorLayout()
        {
            if (GetParent() is Control parent)
            {
                parent.UpdateMinimumSize();
                if (parent is Container container && container.IsInsideTree())
                    container.QueueSort();
            }

            RitsuVerticalStack.RequestAncestorLayouts(this);
        }

        private void RefreshLayoutTokens(RitsuShellTheme theme)
        {
            _headerPadding = RitsuShellThemeLayoutResolver.ResolveEdges(
                theme, "components.collapsible.layout.header.padding", 14, 10);
            _headerSeparation = RitsuShellThemeLayoutResolver.ResolveInt(
                theme, "components.collapsible.layout.header.separation", 12);
            _textSeparation = RitsuShellThemeLayoutResolver.ResolveInt(
                theme, "components.collapsible.layout.header.textSeparation", 2);
        }

        private void LayoutLabels()
        {
            if (!IsInsideTree())
                return;

            var contentX = (float)_headerPadding.Left;
            var contentY = (float)_headerPadding.Top;
            var contentWidth = Math.Max(0f, Size.X - _headerPadding.Left - _headerPadding.Right);
            var contentHeight = Math.Max(0f, Size.Y - _headerPadding.Top - _headerPadding.Bottom);
            var arrowMin = _arrowLabel?.GetCombinedMinimumSize() ?? Vector2.Zero;
            if (_arrowLabel is { Visible: true })
            {
                _arrowLabel.Position = new(contentX, contentY + Math.Max(0f, (contentHeight - arrowMin.Y) * 0.5f));
                _arrowLabel.Size = arrowMin;
            }

            var textX = contentX + arrowMin.X + _headerSeparation;
            var badgeVisible = _badgeLabel is { Visible: true };
            var badgeMin = badgeVisible ? _badgeLabel!.GetCombinedMinimumSize() : Vector2.Zero;
            var badgeReserve = badgeVisible ? badgeMin.X + _headerSeparation : 0f;
            var textWidth = Math.Max(0f, contentX + contentWidth - textX - badgeReserve);
            var titleMin = GetWrappedLabelMinSize(_titleLabel, textWidth);
            var subtitleVisible = _subtitleLabel is { Visible: true };
            var subtitleMin = subtitleVisible ? GetWrappedLabelMinSize(_subtitleLabel, textWidth) : Vector2.Zero;
            var textHeight = titleMin.Y;
            if (subtitleVisible)
                textHeight += _textSeparation + subtitleMin.Y;

            var nextDynamicMin = new Vector2(
                0f,
                _headerPadding.Top + _headerPadding.Bottom + Math.Max(Math.Max(arrowMin.Y, badgeMin.Y), textHeight));
            if (_dynamicMinimumSize.DistanceSquaredTo(nextDynamicMin) > 0.01f)
            {
                _dynamicMinimumSize = nextDynamicMin;
                UpdateMinimumSize();
                RequestAncestorLayout();
            }

            if (badgeVisible)
            {
                _badgeLabel!.Position = new(
                    contentX + contentWidth - badgeMin.X,
                    contentY + Math.Max(0f, (contentHeight - badgeMin.Y) * 0.5f));
                _badgeLabel.Size = badgeMin;
            }

            var y = contentY + Math.Max(0f, (contentHeight - textHeight) * 0.5f);
            if (_titleLabel is { Visible: true })
            {
                _titleLabel.Position = new(textX, y);
                _titleLabel.Size = new(textWidth, titleMin.Y);
                y += titleMin.Y;
            }

            if (!subtitleVisible)
                return;
            y += _textSeparation;
            _subtitleLabel!.Position = new(textX, y);
            _subtitleLabel.Size = new(textWidth, subtitleMin.Y);
        }

        private static Vector2 GetWrappedLabelMinSize(Label? label, float width)
        {
            if (label is not { Visible: true })
                return Vector2.Zero;

            label.Size = new(Math.Max(1f, width), label.Size.Y);
            label.UpdateMinimumSize();
            return label.GetCombinedMinimumSize();
        }

        private static StyleBoxFlat CreateHeaderStyle(bool selected, bool hovered, bool contentEnabled)
        {
            return CreateHeaderStyle(RitsuShellTheme.Current, selected, hovered, contentEnabled);
        }

        private static StyleBoxFlat CreateHeaderStyle(
            RitsuShellTheme theme,
            bool selected,
            bool hovered,
            bool contentEnabled)
        {
            var key = $"settings.collapsible.header.{selected}.{hovered}.{contentEnabled}";
            return RitsuShellStyleCache.GetOrBuild(theme, key, t =>
            {
                var border = RitsuShellThemeLayoutResolver.ResolveEdges(t,
                    "components.collapsible.layout.borderWidth", 2);
                var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                    "components.collapsible.layout.cornerRadius", t.State.ControlRadius);

                return new()
                {
                    BgColor = !contentEnabled
                        ? t.Component.Collapsible.Disabled.Bg
                        : selected
                            ? t.Component.Collapsible.Selected.Bg
                            : hovered
                                ? t.Component.Collapsible.Hover.Bg
                                : t.Component.Collapsible.Default.Bg,
                    BorderColor = !contentEnabled
                        ? t.Component.Collapsible.Disabled.Border
                        : selected
                            ? t.Component.Collapsible.Selected.Border
                            : t.Component.Collapsible.Default.Border,
                    BorderWidthLeft = border.Left,
                    BorderWidthTop = border.Top,
                    BorderWidthRight = border.Right,
                    BorderWidthBottom = border.Bottom,
                    CornerRadiusTopLeft = cornerRadii.TopLeft,
                    CornerRadiusTopRight = cornerRadii.TopRight,
                    CornerRadiusBottomRight = cornerRadii.BottomRight,
                    CornerRadiusBottomLeft = cornerRadii.BottomLeft,
                };
            });
        }

        private static StyleBoxFlat CreateHeaderFocusStyle(bool selected, bool contentEnabled)
        {
            return CreateHeaderFocusStyle(RitsuShellTheme.Current, selected, contentEnabled);
        }

        private static StyleBoxFlat CreateHeaderFocusStyle(
            RitsuShellTheme theme,
            bool selected,
            bool contentEnabled)
        {
            if (!contentEnabled)
                return CreateHeaderStyle(theme, selected, false, false);

            return RitsuShellChromeStyles.CreateFocusRingOverlayStyle(theme.State.ControlRadius);
        }

        private static void ApplyLabelOpacity(Label? label, float opacity)
        {
            if (label == null)
                return;
            var m = label.Modulate;
            label.Modulate = new(m.R, m.G, m.B, opacity);
        }

        private static float ResolveDisabledOpacityFactor()
        {
            if (RitsuShellTheme.Current.TryGetNumber("semantic.state.disabled.opacity", out var rawValue) &&
                (float)rawValue is > 0.05f and <= 1.0f and var value)
                return value;

            return 0.78f;
        }

        private static Vector2 ResolveHeaderMinSize(string? subtitle)
        {
            var hasSubtitle = !string.IsNullOrWhiteSpace(subtitle);
            var fallback = new Vector2(0f, hasSubtitle ? 84f : 56f);
            var path = hasSubtitle
                ? "components.collapsible.layout.header.minSizeWithSubtitle"
                : "components.collapsible.layout.header.minSize";
            return RitsuShellThemeLayoutResolver.ResolveMinSize(path, fallback);
        }
    }
}

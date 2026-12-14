using System.Runtime.CompilerServices;
using Godot;
using STS2RitsuLib.Ui.Shell;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Settings
{
    /// <summary>
    ///     <para xml:lang="en">A themed on/off toggle switch control used by settings entries.</para>
    ///     <para xml:lang="zh-CN">设置条目使用的主题开关控件。</para>
    /// </summary>
    public sealed partial class ModSettingsToggleControl : ModSettingsGamepadCompatibleButton
    {
        private static readonly StyleBoxEmpty EmptyStyle = new();
        private static readonly ConditionalWeakTable<RitsuShellTheme, SwitchDrawBundle> DrawBundles = [];
        private const float ThumbGlideDurationSeconds = 0.12f;
        private bool _initialValue;
        private bool _isOn;
        private bool _switchOnly;
        private float _thumbProgress;
        private float _thumbTarget;
        private bool _applyingVisualState;
        private bool _hasThemeMinSize;
        private Vector2 _lastThemeMinSize;
        private Action<bool>? _onChanged;
        private readonly RitsuShellThemeBinding? _themeBinding;

        /// <summary>
        ///     <para xml:lang="en">Creates a toggle control with an initial state and an optional user-change callback.</para>
        ///     <para xml:lang="zh-CN">创建具有初始状态与可选用户变更回调的开关控件。</para>
        /// </summary>
        /// <param name="initialValue">
        ///     <para xml:lang="en"><see langword="true" /> to initialize the toggle in the on state; <see langword="false" /> for the off state.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时初始化为开启状态；为 <see langword="false" /> 时初始化为关闭状态。</para>
        /// </param>
        /// <param name="onChanged">
        ///     <para xml:lang="en">Optional callback invoked with the new state after the user toggles the control, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">用户切换开关后以新状态调用的可选回调；可为 <see langword="null" />。</para>
        /// </param>
        public ModSettingsToggleControl(bool initialValue, Action<bool>? onChanged)
        {
            _initialValue = initialValue;
            _onChanged = onChanged;

            SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
            SizeFlagsVertical = SizeFlags.ShrinkCenter;
            FocusMode = FocusModeEnum.All;
            MouseFilter = MouseFilterEnum.Stop;
            Flat = false;
            Alignment = HorizontalAlignment.Center;
            Pressed += ToggleValue;
            Resized += RefreshLayout;
            MouseEntered += QueueRedraw;
            MouseExited += QueueRedraw;
            FocusEntered += QueueRedraw;
            FocusExited += QueueRedraw;
            _themeBinding = RitsuShellThemeBinding.Attach(this, ApplyTheme, applyImmediately: true);
            SetProcess(false);
        }

        /// <summary>
        ///     <para xml:lang="en">Initializes an unconfigured toggle control for Godot scene deserialization.</para>
        ///     <para xml:lang="zh-CN">为 Godot 场景反序列化初始化未配置的开关控件。</para>
        /// </summary>
        public ModSettingsToggleControl()
        {
        }

        internal void BindValue(bool value, Action<bool>? onChanged)
        {
            _initialValue = value;
            _onChanged = onChanged;
            _hasThemeMinSize = false;
            _themeBinding?.RebindForPool();
            SetValue(value);
            _themeBinding?.ApplyLatestNow();
        }

        internal void ClearBinding()
        {
            _onChanged = null;
            this.ReleaseFocusIfInsideTree();
            Disabled = false;
            ProcessMode = ProcessModeEnum.Inherit;
            Modulate = Colors.White;
        }

        /// <summary>
        ///     <para xml:lang="en">Applies the configured initial state and visual appearance when the control becomes ready.</para>
        ///     <para xml:lang="zh-CN">在控件就绪时应用已配置的初始状态与视觉外观。</para>
        /// </summary>
        public override void _Ready()
        {
            _isOn = _initialValue;
            _thumbProgress = _isOn ? 1f : 0f;
            _thumbTarget = _thumbProgress;
            SetProcess(false);
            ApplyVisualState();
        }

        /// <inheritdoc />
        public override void _Process(double delta)
        {
            var step = (float)Math.Max(0d, delta) / ThumbGlideDurationSeconds;
            if (MathF.Abs(_thumbTarget - _thumbProgress) <= step)
            {
                _thumbProgress = _thumbTarget;
                SetProcess(false);
            }
            else
            {
                _thumbProgress += _thumbTarget > _thumbProgress ? step : -step;
            }

            QueueRedraw();
        }

        /// <inheritdoc />
        public override void _Draw()
        {
            var bundle = GetSwitchDrawBundle(RitsuShellTheme.Current);
            var switchSize = bundle.SwitchSize;
            var inset = bundle.Inset;
            var trackRect = new Rect2(
                _switchOnly ? (Size.X - switchSize.X) * 0.5f : Size.X - bundle.RightPadding - switchSize.X,
                (Size.Y - switchSize.Y) * 0.5f, switchSize.X, switchSize.Y);

            var emphasizedTrack = _switchOnly && !Disabled && (IsHovered() || HasFocus());
            var track = Disabled
                ? bundle.TrackDisabled
                : _isOn
                    ? emphasizedTrack ? bundle.TrackOnEmph : bundle.TrackOn
                    : emphasizedTrack
                        ? bundle.TrackOffEmph
                        : bundle.TrackOff;
            track.Draw(GetCanvasItem(), trackRect);

            var thumbSize = Mathf.Min(switchSize.X, switchSize.Y) - inset * 2f;
            var thumbTravelLeft = trackRect.Position.X + inset;
            var thumbTravelRight = trackRect.End.X - inset - thumbSize;
            var easedProgress = _thumbProgress * _thumbProgress * (3f - 2f * _thumbProgress);
            var thumbRect = new Rect2(
                Mathf.Lerp(thumbTravelLeft, thumbTravelRight, easedProgress),
                trackRect.Position.Y + (switchSize.Y - thumbSize) * 0.5f, thumbSize, thumbSize);
            var thumb = Disabled
                ? bundle.ThumbDisabled
                : _isOn
                    ? bundle.ThumbOn
                    : bundle.ThumbOff;
            thumb.Draw(GetCanvasItem(), thumbRect);

            if (_switchOnly && !Disabled && HasFocus())
                bundle.FocusRing.Draw(GetCanvasItem(), trackRect.Grow(2f));
        }

        private static Color ResolveSwitchColor(RitsuShellTheme theme, string path, Color fallback)
        {
            return theme.TryGetColor($"components.toggle.switch.{path}", out var color)
                ? color
                : fallback;
        }

        private static float ResolveSwitchContentWidth(RitsuShellTheme theme)
        {
            var size = RitsuShellThemeLayoutResolver.ResolveMinSize(theme,
                "components.toggle.switch.layout.size", new(52f, 26f));
            var gap = RitsuShellThemeLayoutResolver.ResolveFloat(theme, "components.toggle.switch.layout.textGap", 12f);
            return Mathf.Max(size.X, 2f) + Mathf.Max(gap, 0f);
        }

        private void RefreshLayout()
        {
            if (_applyingVisualState)
                return;

            if (_switchOnly != ShouldUseSwitchOnly())
                ApplyVisualState();
            else
                QueueRedraw();
        }

        private bool ShouldUseSwitchOnly()
        {
            var width = SizeFlagsHorizontal == SizeFlags.ShrinkEnd && CustomMinimumSize.X > 0f
                ? CustomMinimumSize.X
                : Size.X;
            if (width <= 0f)
                return false;

            var theme = RitsuShellTheme.Current;
            var font = GetThemeFont("font");
            var fontSize = theme.Metric.FontSize.Button;
            var onWidth = font.GetStringSize(RitsuModuleLocalization.Get("toggle.on", "On"),
                HorizontalAlignment.Left, -1f, fontSize).X;
            var offWidth = font.GetStringSize(RitsuModuleLocalization.Get("toggle.off", "Off"),
                HorizontalAlignment.Left, -1f, fontSize).X;
            var style = GetCardStyle(theme, _isOn, false, false);
            return width < Mathf.Max(onWidth, offWidth) + style.ContentMarginLeft + style.ContentMarginRight;
        }

        /// <summary>
        ///     <para xml:lang="en">Updates the displayed state immediately without animating or invoking the user-change callback.</para>
        ///     <para xml:lang="zh-CN">立即更新显示状态，不播放过渡动画，也不触发用户变更回调。</para>
        /// </summary>
        /// <param name="value">
        ///     <para xml:lang="en"><see langword="true" /> to display the on state; <see langword="false" /> to display the off state.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时显示开启状态；为 <see langword="false" /> 时显示关闭状态。</para>
        /// </param>
        public void SetValue(bool value)
        {
            _initialValue = value;
            _isOn = value;
            _thumbTarget = _isOn ? 1f : 0f;
            _thumbProgress = _thumbTarget;
            SetProcess(false);
            ApplyVisualState();
        }

        private void ToggleValue()
        {
            _isOn = !_isOn;
            _thumbTarget = _isOn ? 1f : 0f;
            if (IsInsideTree())
                SetProcess(true);
            else
                _thumbProgress = _thumbTarget;
            ApplyVisualState();
            InvokeOnChanged(_isOn);
        }

        private void InvokeOnChanged(bool value)
        {
            _onChanged?.Invoke(value);
        }

        private void ApplyVisualState()
        {
            ApplyVisualState(RitsuShellTheme.Current);
        }

        private void ApplyTheme(RitsuShellTheme theme)
        {
            ModSettingsUiControlTheming.ApplyThemeDefaultMinSize(
                this,
                ref _lastThemeMinSize,
                ref _hasThemeMinSize,
                RitsuShellThemeLayoutResolver.ResolveMinSize(theme,
                    "components.toggle.layout.entry.minSize",
                    new(theme.Metric.Entry.ValueMinWidth, theme.Metric.Entry.ValueMinHeight)));
            BeginBulkThemeOverride();
            try
            {
                AddThemeFontOverride("font", theme.Font.BodyBold);
                AddThemeFontSizeOverride("font_size", theme.Metric.FontSize.Button);
                AddThemeColorOverride("font_color", theme.Text.LabelPrimary);
                AddThemeColorOverride("font_hover_color", theme.Text.HoverHighlight);
                AddThemeColorOverride("font_pressed_color", theme.Text.HoverHighlight);
                AddThemeColorOverride("font_focus_color", theme.Text.HoverHighlight);
                AddThemeColorOverride("font_disabled_color", theme.State.DisabledText);
                ModSettingsUiControlTheming.EnableAdaptiveButtonText(this, 11, theme.Metric.FontSize.Button);
            }
            finally
            {
                EndBulkThemeOverride();
            }

            ApplyVisualState(theme);
        }

        private void ApplyVisualState(RitsuShellTheme theme)
        {
            if (_applyingVisualState)
                return;

            _applyingVisualState = true;
            BeginBulkThemeOverride();
            try
            {
                _switchOnly = ShouldUseSwitchOnly();
                var stateText = _isOn
                    ? RitsuModuleLocalization.Get("toggle.on", "On")
                    : RitsuModuleLocalization.Get("toggle.off", "Off");
                Text = _switchOnly ? string.Empty : stateText;
                TooltipText = _switchOnly ? stateText : string.Empty;
                if (_switchOnly)
                {
                    AddThemeStyleboxOverride("normal", EmptyStyle);
                    AddThemeStyleboxOverride("hover", EmptyStyle);
                    AddThemeStyleboxOverride("pressed", EmptyStyle);
                    AddThemeStyleboxOverride("focus", EmptyStyle);
                    AddThemeStyleboxOverride("disabled", EmptyStyle);
                }
                else
                {
                    AddThemeStyleboxOverride("normal", GetCardStyle(theme, _isOn, false, false));
                    AddThemeStyleboxOverride("hover", GetCardStyle(theme, _isOn, true, false));
                    AddThemeStyleboxOverride("pressed", GetCardStyle(theme, _isOn, true, true));
                    AddThemeStyleboxOverride("focus",
                        RitsuShellChromeStyles.CreateFocusRingOverlayStyle(theme.State.ControlRadius));
                    AddThemeStyleboxOverride("disabled", GetDisabledStyle(theme));
                }

                ModSettingsUiControlTheming.RefreshAdaptiveButtonText(this);
                QueueRedraw();
            }
            finally
            {
                EndBulkThemeOverride();
                _applyingVisualState = false;
            }
        }

        private static StyleBoxFlat GetSwitchTrackStyle(
            RitsuShellTheme theme,
            bool disabled,
            bool on,
            bool emphasized)
        {
            var state = disabled ? "disabled" : on ? "on" : "off";
            var key = emphasized ? $"toggle.switch.track.{state}.emph" : $"toggle.switch.track.{state}";
            return RitsuShellStyleCache.GetOrBuild(theme, key, t =>
            {
                var bgFallback = disabled
                    ? t.State.ToggleTrackDisabledBg
                    : on
                        ? t.State.ToggleTrackOnBg
                        : t.State.ToggleTrackOffBg;
                var borderFallback = disabled
                    ? t.State.ToggleTrackDisabledBorder
                    : on
                        ? t.State.ToggleTrackOnBorder
                        : t.State.ToggleTrackOffBorder;
                var trackRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                    "components.toggle.switch.track.layout.cornerRadius", t.State.PillRadius);
                var trackBorder = RitsuShellThemeLayoutResolver.ResolveEdges(t,
                    "components.toggle.switch.track.layout.borderWidth", 1);
                return new()
                {
                    BgColor = ResolveSwitchColor(t, $"track.{state}.bg", bgFallback),
                    BorderColor = emphasized
                        ? t.State.FocusRing
                        : ResolveSwitchColor(t, $"track.{state}.border", borderFallback),
                    BorderWidthLeft = trackBorder.Left,
                    BorderWidthTop = trackBorder.Top,
                    BorderWidthRight = trackBorder.Right,
                    BorderWidthBottom = trackBorder.Bottom,
                    CornerRadiusTopLeft = trackRadii.TopLeft,
                    CornerRadiusTopRight = trackRadii.TopRight,
                    CornerRadiusBottomRight = trackRadii.BottomRight,
                    CornerRadiusBottomLeft = trackRadii.BottomLeft,
                };
            });
        }

        private static StyleBoxFlat GetSwitchThumbStyle(RitsuShellTheme theme, bool disabled, bool on)
        {
            var state = disabled ? "disabled" : on ? "on" : "off";
            var key = $"toggle.switch.thumb.{state}";
            return RitsuShellStyleCache.GetOrBuild(theme, key, t =>
            {
                var bgFallback = disabled
                    ? t.State.ToggleThumbDisabledBg
                    : on
                        ? t.State.ToggleThumbOnBg
                        : t.State.ToggleThumbOffBg;
                var borderFallback = disabled
                    ? t.State.ToggleThumbDisabledBorder
                    : on
                        ? t.State.ToggleThumbOnBorder
                        : t.State.ToggleThumbOffBorder;
                var thumbRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                    "components.toggle.switch.thumb.layout.cornerRadius", t.State.PillRadius);
                var thumbBorder = RitsuShellThemeLayoutResolver.ResolveEdges(t,
                    "components.toggle.switch.thumb.layout.borderWidth", 1);
                return new()
                {
                    BgColor = ResolveSwitchColor(t, $"thumb.{state}.bg", bgFallback),
                    BorderColor = ResolveSwitchColor(t, $"thumb.{state}.border", borderFallback),
                    BorderWidthLeft = thumbBorder.Left,
                    BorderWidthTop = thumbBorder.Top,
                    BorderWidthRight = thumbBorder.Right,
                    BorderWidthBottom = thumbBorder.Bottom,
                    CornerRadiusTopLeft = thumbRadii.TopLeft,
                    CornerRadiusTopRight = thumbRadii.TopRight,
                    CornerRadiusBottomRight = thumbRadii.BottomRight,
                    CornerRadiusBottomLeft = thumbRadii.BottomLeft,
                };
            });
        }

        private static StyleBoxFlat GetCardStyle(RitsuShellTheme theme, bool on, bool hovered, bool pressed)
        {
            var stateKey = (on, hovered, pressed) switch
            {
                (true, _, true) => "toggle.card.on.pressed",
                (true, true, false) => "toggle.card.on.hover",
                (true, false, false) => "toggle.card.on",
                (false, _, true) => "toggle.card.off.pressed",
                (false, true, false) => "toggle.card.off.hover",
                _ => "toggle.card.off",
            };
            return RitsuShellStyleCache.GetOrBuild(theme, stateKey, t =>
            {
                var borderColor = on
                    ? t.Component.Toggle.On.Border
                    : hovered
                        ? t.State.Accent
                        : t.Component.Toggle.Off.Border;
                var border = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.toggle.layout.borderWidth", 2);
                var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                    "components.toggle.layout.cornerRadius", t.State.ControlRadius);
                var padding = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.toggle.layout.padding", 14, 8);
                var shadowSize = hovered && !pressed
                    ? RitsuShellThemeLayoutResolver.ResolveInt(t, "components.toggle.layout.shadowSizeHover", 4)
                    : RitsuShellThemeLayoutResolver.ResolveInt(t, "components.toggle.layout.shadowSize", 0);
                var baseBg = on
                    ? t.Component.Toggle.On.Bg
                    : hovered
                        ? t.Component.Toggle.OffHover.Bg
                        : t.Component.Toggle.Off.Bg;
                var bg = pressed
                    ? baseBg.Lerp(t.Surface.Inset.Bg, 0.25f)
                    : on && hovered
                        ? baseBg.Lerp(t.Component.Toggle.On.Border, 0.14f)
                        : baseBg;
                return new()
                {
                    BgColor = bg,
                    BorderColor = borderColor,
                    BorderWidthLeft = border.Left,
                    BorderWidthTop = border.Top,
                    BorderWidthRight = border.Right,
                    BorderWidthBottom = border.Bottom,
                    CornerRadiusTopLeft = cornerRadii.TopLeft,
                    CornerRadiusTopRight = cornerRadii.TopRight,
                    CornerRadiusBottomRight = cornerRadii.BottomRight,
                    CornerRadiusBottomLeft = cornerRadii.BottomLeft,
                    ShadowColor = hovered && !pressed
                        ? new(borderColor.R, borderColor.G, borderColor.B, 0.28f)
                        : t.Component.Toggle.Shadow,
                    ShadowSize = shadowSize,
                    ContentMarginLeft = padding.Left,
                    ContentMarginTop = padding.Top,
                    ContentMarginRight = padding.Right + ResolveSwitchContentWidth(t),
                    ContentMarginBottom = padding.Bottom,
                };
            });
        }

        internal static StyleBoxFlat CreateDisabledStyle()
        {
            return GetDisabledStyle(RitsuShellTheme.Current);
        }

        private static StyleBoxFlat GetDisabledStyle(RitsuShellTheme theme)
        {
            return RitsuShellStyleCache.GetOrBuild(theme, "toggle.card.disabled", static t =>
            {
                var border = RitsuShellThemeLayoutResolver.ResolveEdges(t,
                    "components.toggle.layout.borderWidthDisabled", 2);
                var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                    "components.toggle.layout.cornerRadius", t.State.ControlRadius);
                var padding = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.toggle.layout.padding", 14, 8);
                return new()
                {
                    BgColor = t.Component.Toggle.Disabled.Bg,
                    BorderColor = t.Component.Toggle.Disabled.Border,
                    BorderWidthLeft = border.Left,
                    BorderWidthTop = border.Top,
                    BorderWidthRight = border.Right,
                    BorderWidthBottom = border.Bottom,
                    CornerRadiusTopLeft = cornerRadii.TopLeft,
                    CornerRadiusTopRight = cornerRadii.TopRight,
                    CornerRadiusBottomRight = cornerRadii.BottomRight,
                    CornerRadiusBottomLeft = cornerRadii.BottomLeft,
                    ContentMarginLeft = padding.Left,
                    ContentMarginTop = padding.Top,
                    ContentMarginRight = padding.Right + ResolveSwitchContentWidth(t),
                    ContentMarginBottom = padding.Bottom,
                };
            });
        }

        private static SwitchDrawBundle GetSwitchDrawBundle(RitsuShellTheme theme)
        {
            return DrawBundles.GetValue(theme, static t =>
            {
                var switchSize = RitsuShellThemeLayoutResolver.ResolveMinSize(t,
                    "components.toggle.switch.layout.size", new(52f, 26f));
                switchSize = new(Mathf.Max(switchSize.X, 2f), Mathf.Max(switchSize.Y, 2f));
                var inset = Mathf.Clamp(
                    RitsuShellThemeLayoutResolver.ResolveFloat(t, "components.toggle.switch.layout.inset", 3f),
                    0f,
                    (Mathf.Min(switchSize.X, switchSize.Y) - 1f) * 0.5f);
                var padding = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.toggle.layout.padding", 14, 8);
                return new()
                {
                    SwitchSize = switchSize,
                    Inset = inset,
                    RightPadding = padding.Right,
                    TrackOn = GetSwitchTrackStyle(t, false, true, false),
                    TrackOnEmph = GetSwitchTrackStyle(t, false, true, true),
                    TrackOff = GetSwitchTrackStyle(t, false, false, false),
                    TrackOffEmph = GetSwitchTrackStyle(t, false, false, true),
                    TrackDisabled = GetSwitchTrackStyle(t, true, false, false),
                    ThumbOn = GetSwitchThumbStyle(t, false, true),
                    ThumbOff = GetSwitchThumbStyle(t, false, false),
                    ThumbDisabled = GetSwitchThumbStyle(t, true, false),
                    FocusRing = RitsuShellChromeStyles.CreateFocusRingOverlayStyle(t.State.PillRadius),
                };
            });
        }

        private sealed class SwitchDrawBundle
        {
            public required Vector2 SwitchSize { get; init; }
            public required float Inset { get; init; }
            public required float RightPadding { get; init; }
            public required StyleBoxFlat TrackOn { get; init; }
            public required StyleBoxFlat TrackOnEmph { get; init; }
            public required StyleBoxFlat TrackOff { get; init; }
            public required StyleBoxFlat TrackOffEmph { get; init; }
            public required StyleBoxFlat TrackDisabled { get; init; }
            public required StyleBoxFlat ThumbOn { get; init; }
            public required StyleBoxFlat ThumbOff { get; init; }
            public required StyleBoxFlat ThumbDisabled { get; init; }
            public required StyleBoxFlat FocusRing { get; init; }
        }
    }
}

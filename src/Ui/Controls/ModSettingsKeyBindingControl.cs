using Godot;
using STS2RitsuLib.RuntimeInput;
using STS2RitsuLib.Ui.Shell;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Settings
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         A single-binding editor that captures keyboard combinations and, when enabled, Godot input
    ///         actions.
    ///     </para>
    ///     <para xml:lang="zh-CN">捕获键盘组合，并可按配置捕获 Godot 输入动作的单绑定编辑器。</para>
    /// </summary>
    public sealed partial class ModSettingsKeyBindingControl : VBoxContainer, IModSettingsDirectionalInputClaimant
    {
        private readonly bool _allowActionBindings;
        private readonly bool _allowModifierCombos;
        private readonly bool _allowModifierOnly;
        private readonly bool _distinguishModifierSides;
        private readonly Action<string>? _onChanged;
        private readonly HashSet<string> _pendingModifierBindings = [];
        private Button? _captureButton;
        private bool _capturing;
        private ModSettingsMiniButton? _clearButton;
        private string _currentValue = string.Empty;
        private bool _hasThemeMinSize;
        private Label? _hintLabel;
        private Vector2 _lastThemeMinSize;
        private HBoxContainer? _row;

        /// <summary>
        ///     <para xml:lang="en">Creates a keyboard-binding editor with the requested modifier-capture rules.</para>
        ///     <para xml:lang="zh-CN">创建采用指定修饰键捕获规则的键盘绑定编辑器。</para>
        /// </summary>
        /// <param name="initialValue">
        ///     <para xml:lang="en">The binding text shown initially; this overload does not normalize it.</para>
        ///     <para xml:lang="zh-CN">初始显示的绑定文本；此重载不会对其进行规范化。</para>
        /// </param>
        /// <param name="allowModifierCombos">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to include held modifier keys when a non-modifier key is captured;
        ///         <see langword="false" /> to record only the final key.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时，捕获非修饰键时会包含当前按住的修饰键；为 <see langword="false" /> 时仅记录最终按键。</para>
        /// </param>
        /// <param name="allowModifierOnly">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to allow releasing a captured modifier key to commit a modifier-only binding;
        ///         otherwise <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时，释放已捕获的修饰键可提交仅含修饰键的绑定；否则为 <see langword="false" />。</para>
        /// </param>
        /// <param name="distinguishModifierSides">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to qualify captured modifier keys as left- or right-side tokens;
        ///         <see langword="false" /> to record side-agnostic modifier tokens.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时将捕获的修饰键记录为区分左右的侧别标记；为 <see langword="false" /> 时不区分左右侧。</para>
        /// </param>
        /// <param name="onChanged">
        ///     <para xml:lang="en">The callback invoked after the user captures or clears the binding.</para>
        ///     <para xml:lang="zh-CN">用户捕获新绑定或清除绑定后调用的回调。</para>
        /// </param>
        public ModSettingsKeyBindingControl(string initialValue, bool allowModifierCombos, bool allowModifierOnly,
            bool distinguishModifierSides, Action<string> onChanged)
            : this(initialValue, allowModifierCombos, allowModifierOnly, distinguishModifierSides, onChanged, false)
        {
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a single-binding editor with optional Godot input-action capture.</para>
        ///     <para xml:lang="zh-CN">创建可选择启用 Godot 输入动作捕获的单绑定编辑器。</para>
        /// </summary>
        /// <param name="initialValue">
        ///     <para xml:lang="en">The binding text shown initially; this constructor does not normalize it.</para>
        ///     <para xml:lang="zh-CN">初始显示的绑定文本；此构造函数不会对其进行规范化。</para>
        /// </param>
        /// <param name="allowModifierCombos">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to include held modifier keys when a non-modifier key is captured;
        ///         <see langword="false" /> to record only the final key.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时，捕获非修饰键时会包含当前按住的修饰键；为 <see langword="false" /> 时仅记录最终按键。</para>
        /// </param>
        /// <param name="allowModifierOnly">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to allow releasing a captured modifier key to commit a modifier-only binding;
        ///         otherwise <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时，释放已捕获的修饰键可提交仅含修饰键的绑定；否则为 <see langword="false" />。</para>
        /// </param>
        /// <param name="distinguishModifierSides">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to qualify captured modifier keys as left- or right-side tokens;
        ///         <see langword="false" /> to record side-agnostic modifier tokens.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时将捕获的修饰键记录为区分左右的侧别标记；为 <see langword="false" /> 时不区分左右侧。</para>
        /// </param>
        /// <param name="onChanged">
        ///     <para xml:lang="en">The callback invoked after the user captures or clears the binding.</para>
        ///     <para xml:lang="zh-CN">用户捕获新绑定或清除绑定后调用的回调。</para>
        /// </param>
        /// <param name="allowActionBindings">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to allow pressed Godot input actions to be captured as
        ///         <c>action:&lt;name&gt;</c> tokens; otherwise <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时允许将按下的 Godot 输入动作捕获为 <c>action:&lt;name&gt;</c> 标记；否则为 <see langword="false" />。</para>
        /// </param>
        public ModSettingsKeyBindingControl(string initialValue, bool allowModifierCombos, bool allowModifierOnly,
            bool distinguishModifierSides, Action<string> onChanged, bool allowActionBindings)
        {
            _allowModifierCombos = allowModifierCombos;
            _allowModifierOnly = allowModifierOnly;
            _allowActionBindings = allowActionBindings;
            _distinguishModifierSides = distinguishModifierSides;
            _onChanged = onChanged;
            _currentValue = initialValue;

            SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
            MouseFilter = MouseFilterEnum.Ignore;

            var row = new HBoxContainer
            {
                MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
            };
            AddChild(row);
            _row = row;

            var captureButton = new Button
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                FocusMode = FocusModeEnum.All,
                MouseFilter = MouseFilterEnum.Stop,
                ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            };
            row.AddChild(captureButton);
            _captureButton = captureButton;

            var clearButton = new ModSettingsMiniButton(RitsuModuleLocalization.Get("button.clear", "Clear"),
                ClearBinding)
            {
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
            };
            row.AddChild(clearButton);
            _clearButton = clearButton;

            var hint = new Label
            {
                MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
            };
            AddChild(hint);
            _hintLabel = hint;

            RitsuShellThemeBinding.Attach(this, ApplyTheme, applyImmediately: true);
            RefreshText();
            SetProcessUnhandledKeyInput(true);
            SetProcessUnhandledInput(allowActionBindings);
        }

        /// <summary>
        ///     <para xml:lang="en">Initializes an unconfigured key-binding editor for Godot scene deserialization.</para>
        ///     <para xml:lang="zh-CN">为 Godot 场景反序列化初始化尚未配置的绑定编辑器。</para>
        /// </summary>
        public ModSettingsKeyBindingControl()
        {
        }

        bool IModSettingsDirectionalInputClaimant.ClaimsDirectionalInput => _capturing;

        /// <inheritdoc />
        public override void _Notification(int what)
        {
            switch ((long)what)
            {
                case NotificationEnterTree:
                    if (GetViewport() is { } enterViewport)
                        enterViewport.GuiFocusChanged += OnCaptureFocusChanged;
                    break;
                case NotificationExitTree:
                    if (GetViewport() is { } exitViewport)
                        exitViewport.GuiFocusChanged -= OnCaptureFocusChanged;
                    CancelCapture(false);
                    break;
                case NotificationVisibilityChanged:
                    if (!IsVisibleInTree())
                        CancelCapture();
                    else if (!_capturing)
                        RefreshText();
                    break;
            }
        }

        /// <inheritdoc />
        public override void _Ready()
        {
            if (_captureButton != null)
                _captureButton.Pressed += BeginCapture;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Replaces the current binding value without normalizing it, entering capture mode, or invoking the
        ///         change callback.
        ///     </para>
        ///     <para xml:lang="zh-CN">替换当前绑定值而不进行规范化、不进入捕获模式，也不调用变更回调。</para>
        /// </summary>
        /// <param name="value">
        ///     <para xml:lang="en">The binding text to store and display.</para>
        ///     <para xml:lang="zh-CN">要保存并显示的绑定文本。</para>
        /// </param>
        public void SetValue(string value)
        {
            _currentValue = value;
            if (!_capturing)
                RefreshText();
        }

        /// <inheritdoc />
        public override void _UnhandledKeyInput(InputEvent @event)
        {
            if (!_capturing || @event is not InputEventKey keyEvent || keyEvent.IsEcho())
                return;

            GetViewport()?.SetInputAsHandled();

            if (keyEvent.Pressed)
            {
                switch (keyEvent.Keycode)
                {
                    case Key.Escape:
                        CancelCapture();
                        return;
                    case Key.Backspace or Key.Delete:
                        _capturing = false;
                        _pendingModifierBindings.Clear();
                        ApplyBinding(string.Empty, true);
                        return;
                }

                if (IsModifierKey(keyEvent.Keycode))
                {
                    if (!_allowModifierCombos && !_allowModifierOnly)
                        return;

                    _pendingModifierBindings.Add(GetRecordedKeyName(keyEvent, _distinguishModifierSides));
                    RefreshText();
                    return;
                }

                var binding = BuildBindingFromPendingModifiers(keyEvent, _allowModifierCombos,
                    _distinguishModifierSides, _pendingModifierBindings);
                if (string.IsNullOrWhiteSpace(binding))
                    return;

                _capturing = false;
                _pendingModifierBindings.Clear();
                ApplyBinding(binding, true);
                return;
            }

            if (_pendingModifierBindings.Count == 0 || !IsModifierKey(keyEvent.Keycode))
                return;

            var modifierBinding = _allowModifierOnly
                ? string.Join('+', OrderedModifierTokens(_pendingModifierBindings))
                : null;
            _capturing = false;
            _pendingModifierBindings.Clear();
            if (modifierBinding != null)
                ApplyBinding(modifierBinding, true);
            else
                RefreshText();
        }

        /// <inheritdoc />
        public override void _UnhandledInput(InputEvent @event)
        {
            if (!_allowActionBindings || !_capturing ||
                @event is not InputEventAction { Pressed: true } actionEvent || actionEvent.IsEcho())
                return;

            var binding = RuntimeHotkeyParser.ActionBinding(actionEvent.Action.ToString());
            if (string.IsNullOrWhiteSpace(binding))
                return;

            GetViewport()?.SetInputAsHandled();
            _capturing = false;
            _pendingModifierBindings.Clear();
            ApplyBinding(binding, true);
        }

        private void BeginCapture()
        {
            _capturing = true;
            _pendingModifierBindings.Clear();
            RefreshText();
            _captureButton?.GrabFocus();
        }

        private void ClearBinding()
        {
            _capturing = false;
            _pendingModifierBindings.Clear();
            ApplyBinding(string.Empty, true);
        }

        private void OnCaptureFocusChanged(Control control)
        {
            if (_capturing && (control == null || !IsInstanceValid(control) ||
                               (control != this && !IsAncestorOf(control))))
                CancelCapture();
        }

        private void CancelCapture(bool refreshPresentation = true)
        {
            if (!_capturing)
                return;

            _capturing = false;
            _pendingModifierBindings.Clear();
            if (refreshPresentation)
                RefreshText();
        }

        private void ApplyBinding(string value, bool notify)
        {
            _currentValue = value;
            RefreshText();
            if (notify)
                InvokeOnChanged(value);
        }

        private void InvokeOnChanged(string value)
        {
            _onChanged?.Invoke(value);
        }

        private void RefreshText()
        {
            var pendingBindingText = _pendingModifierBindings.Count == 0
                ? string.Empty
                : string.Join('+', OrderedModifierTokens(_pendingModifierBindings));

            var captureText = _capturing
                ? string.IsNullOrWhiteSpace(pendingBindingText)
                    ? RitsuModuleLocalization.Get("keybinding.capturing", "Press combination...")
                    : pendingBindingText + "+..."
                : string.IsNullOrWhiteSpace(_currentValue)
                    ? RitsuModuleLocalization.Get("keybinding.unbound", "Unbound")
                    : _currentValue;
            if (_captureButton != null)
            {
                _captureButton.Text = captureText;
                _captureButton.TooltipText = captureText;
                ApplyCaptureButtonStateStyle(RitsuShellTheme.Current);
            }

            var hintText = _capturing
                ? string.IsNullOrWhiteSpace(pendingBindingText)
                    ? RitsuModuleLocalization.Get("keybinding.hint.capturing",
                        _allowActionBindings
                            ? "Press a key combination or controller action. Esc cancels, Backspace/Delete clears."
                            : "Press a key combination. Esc cancels, Backspace/Delete clears.")
                    : _allowModifierOnly
                        ? RitsuModuleLocalization.Get("keybinding.hint.capturingPending",
                            "Modifier keys recorded. Press another key to complete, or release to keep a modifier-only binding.")
                        : RitsuModuleLocalization.Get("keybinding.hint.capturingPendingNonModifier",
                            "Modifier keys recorded. Press a non-modifier key to complete, or Esc to cancel.")
                : _allowActionBindings
                    ? RitsuModuleLocalization.Get("keybinding.hint.input",
                        "Click to record. Supports key combinations and controller actions.")
                    : _allowModifierCombos
                        ? _allowModifierOnly
                            ? RitsuModuleLocalization.Get("keybinding.hint.combo",
                                "Click to record. Supports key combinations.")
                            : RitsuModuleLocalization.Get("keybinding.hint.comboNonModifier",
                                "Click to record. Supports key combinations and requires a non-modifier key.")
                        : RitsuModuleLocalization.Get("keybinding.hint.single", "Click to record a single key.");
            if (_hintLabel != null)
            {
                _hintLabel.Text = hintText;
                _hintLabel.AddThemeColorOverride("font_color",
                    _capturing ? RitsuShellTheme.Current.State.Accent : RitsuShellTheme.Current.Text.LabelSecondary);
            }
        }

        private void ApplyTheme(RitsuShellTheme theme)
        {
            ModSettingsUiControlTheming.ApplyThemeDefaultMinSize(
                this,
                ref _lastThemeMinSize,
                ref _hasThemeMinSize,
                RitsuShellThemeLayoutResolver.ResolveMinSize(theme,
                    "components.keybinding.layout.block.minSize",
                    new(theme.Metric.Keybinding.BlockWidth, 80f)));
            AddThemeConstantOverride("separation",
                RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.keybinding.layout.blockSeparation", 8));

            _row?.AddThemeConstantOverride("separation",
                RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.keybinding.layout.rowSeparation", 6));

            if (_captureButton != null)
            {
                _captureButton.BeginBulkThemeOverride();
                try
                {
                    _captureButton.CustomMinimumSize = RitsuShellThemeLayoutResolver.ResolveMinSize(theme,
                        "components.keybinding.layout.captureButton.minSize",
                        new(theme.Metric.Keybinding.CaptureMinWidth, theme.Metric.Entry.ValueMinHeight));
                    _captureButton.AddThemeFontOverride("font", theme.Font.BodyBold);
                    _captureButton.AddThemeFontSizeOverride("font_size", theme.Metric.FontSize.ValueLabel);
                    _captureButton.AddThemeColorOverride("font_color", theme.Text.LabelPrimary);
                    _captureButton.AddThemeColorOverride("font_hover_color", theme.Text.HoverHighlight);
                    _captureButton.AddThemeColorOverride("font_pressed_color", theme.Text.HoverHighlight);
                    _captureButton.AddThemeColorOverride("font_focus_color", theme.Text.HoverHighlight);
                    _captureButton.AddThemeColorOverride("font_disabled_color", theme.State.DisabledText);
                    ApplyCaptureButtonStateStyle(theme);
                }
                finally
                {
                    _captureButton.EndBulkThemeOverride();
                }
            }

            if (_clearButton != null)
                _clearButton.CustomMinimumSize = RitsuShellThemeLayoutResolver.ResolveMinSize(theme,
                    "components.keybinding.layout.clearButton.minSize",
                    new(64f, theme.Metric.Entry.ValueMinHeight));

            if (_hintLabel == null)
                return;

            _hintLabel.BeginBulkThemeOverride();
            try
            {
                _hintLabel.AddThemeFontOverride("font", theme.Font.Body);
                _hintLabel.AddThemeFontSizeOverride("font_size", theme.Metric.Keybinding.HintFontSize);
                _hintLabel.AddThemeColorOverride("font_color",
                    _capturing ? theme.State.Accent : theme.Text.LabelSecondary);
            }
            finally
            {
                _hintLabel.EndBulkThemeOverride();
            }
        }

        private void ApplyCaptureButtonStateStyle(RitsuShellTheme theme)
        {
            if (_captureButton == null)
                return;

            if (_capturing)
            {
                var recording = CreateCaptureRecordingStyle(theme);
                _captureButton.AddThemeStyleboxOverride("normal", recording);
                _captureButton.AddThemeStyleboxOverride("hover", recording);
                _captureButton.AddThemeStyleboxOverride("pressed", recording);
                _captureButton.AddThemeStyleboxOverride("focus",
                    RitsuShellChromeStyles.CreateFocusRingOverlayStyle(theme.State.ControlRadius));
                _captureButton.AddThemeStyleboxOverride("disabled",
                    ModSettingsUiControlTheming.GetDisabledSurfaceStyle(theme));
                return;
            }

            ModSettingsUiControlTheming.ApplyInteractiveSurfaceButtonStates(_captureButton, theme);
        }

        internal static StyleBoxFlat CreateCaptureRecordingStyle(RitsuShellTheme theme)
        {
            return RitsuShellStyleCache.GetOrBuild(theme, "settings.keybinding.recording", static t =>
            {
                var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                    "components.surface.layout.cornerRadius", t.State.ControlRadius);
                var padding = RitsuShellThemeLayoutResolver.ResolveEdges(t,
                    "components.surface.layout.padding", 12, 8);
                return new()
                {
                    BgColor = t.Component.Dropdown.Open.Bg,
                    BorderColor = t.State.Accent,
                    BorderWidthLeft = 2,
                    BorderWidthTop = 2,
                    BorderWidthRight = 2,
                    BorderWidthBottom = 2,
                    CornerRadiusTopLeft = cornerRadii.TopLeft,
                    CornerRadiusTopRight = cornerRadii.TopRight,
                    CornerRadiusBottomRight = cornerRadii.BottomRight,
                    CornerRadiusBottomLeft = cornerRadii.BottomLeft,
                    ShadowColor = new(t.State.Accent.R, t.State.Accent.G, t.State.Accent.B, 0.30f),
                    ShadowSize = 4,
                    ContentMarginLeft = padding.Left,
                    ContentMarginTop = padding.Top,
                    ContentMarginRight = padding.Right,
                    ContentMarginBottom = padding.Bottom,
                };
            });
        }

        internal static string BuildBindingFromPendingModifiers(InputEventKey keyEvent, bool allowModifierCombos,
            bool distinguishModifierSides, IEnumerable<string> pendingModifiers)
        {
            var parts = allowModifierCombos
                ? OrderedModifierTokens(pendingModifiers).ToList()
                : [];
            parts.Add(GetRecordedKeyName(keyEvent, distinguishModifierSides));
            return string.Join('+', parts);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Converts a captured key event to a binding token, using <see cref="InputEventKey.Location" /> to
        ///         qualify left- and right-side modifier keys when requested.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将捕获的按键事件转换为绑定标记，并在需要时根据 <see cref="InputEventKey.Location" /> 标明修饰键的左、右侧。
        ///     </para>
        /// </summary>
        /// <param name="keyEvent">
        ///     <para xml:lang="en">The captured keyboard event.</para>
        ///     <para xml:lang="zh-CN">捕获的键盘事件。</para>
        /// </param>
        /// <param name="distinguishModifierSides">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to preserve left- and right-side modifier locations and physical keycodes in
        ///         the returned token; otherwise <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时在返回标记中保留修饰键的左右侧别与物理键码；否则为 <see langword="false" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A key token accepted by <see cref="RuntimeHotkeyParser" />.</para>
        ///     <para xml:lang="zh-CN">可被 <see cref="RuntimeHotkeyParser" /> 解析的按键标记。</para>
        /// </returns>
        internal static string GetRecordedKeyName(InputEventKey keyEvent, bool distinguishModifierSides)
        {
            if (distinguishModifierSides)
            {
                var modifierKind = RuntimeHotkeyParser.GetModifierKindForKeyEvent(keyEvent);
                if (modifierKind != ModifierKind.None)
                    switch (keyEvent.Location)
                    {
                        case KeyLocation.Left:
                            return $"Left{modifierKind}";
                        case KeyLocation.Right:
                            return $"Right{modifierKind}";
                    }
            }

            var code = distinguishModifierSides ? keyEvent.PhysicalKeycode : keyEvent.Keycode;
            if (code == Key.None)
                code = keyEvent.Keycode;
            return code.ToString();
        }

        internal static IEnumerable<string> OrderedModifierTokens(IEnumerable<string> tokens)
        {
            return tokens.OrderBy(GetModifierSortOrder).ThenBy(static t => t, StringComparer.OrdinalIgnoreCase);
        }

        private static int GetModifierSortOrder(string token)
        {
            var normalized = token.ToLowerInvariant();
            if (normalized.Contains("ctrl") || normalized.Contains("control"))
                return 0;
            if (normalized.Contains("alt"))
                return 1;
            if (normalized.Contains("shift"))
                return 2;
            if (normalized.Contains("meta") || normalized.Contains("cmd") || normalized.Contains("command"))
                return 3;
            return 100;
        }

        internal static bool IsModifierKey(Key key)
        {
            var name = key.ToString().ToLowerInvariant();
            return name.Contains("shift") || name.Contains("ctrl") || name.Contains("control") ||
                   name.Contains("alt") || name.Contains("meta") || name.Contains("cmd") ||
                   name.Contains("command");
        }
    }
}

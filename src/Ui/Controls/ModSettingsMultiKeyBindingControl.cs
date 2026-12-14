using Godot;
using STS2RitsuLib.RuntimeInput;
using STS2RitsuLib.Ui.Layout;
using STS2RitsuLib.Ui.Shell;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Settings
{
    /// <summary>
    ///     <para xml:lang="en">A native settings editor for adding, replacing, and removing multiple keyboard bindings.</para>
    ///     <para xml:lang="zh-CN">用于添加、替换和移除多个键盘绑定的原生设置编辑器。</para>
    /// </summary>
    public sealed partial class ModSettingsMultiKeyBindingControl : VBoxContainer, IModSettingsDirectionalInputClaimant
    {
        private readonly bool _allowModifierCombos;
        private readonly bool _allowModifierOnly;
        private readonly bool _distinguishModifierSides;
        private readonly Action<List<string>>? _onChanged;
        private readonly HashSet<string> _pendingModifierBindings = [];
        private Button? _activeCaptureButton;
        private VBoxContainer? _bindingsList;
        private bool _capturing;
        private int _capturingIndex = -1;
        private bool _capturingNewBinding;
        private Label? _hintLabel;
        private bool _rebuildingList;
        private List<string> _values = [];

        /// <summary>
        ///     <para xml:lang="en">Creates a multi-binding editor with the requested modifier-capture rules.</para>
        ///     <para xml:lang="zh-CN">创建采用指定修饰键捕获规则的多绑定编辑器。</para>
        /// </summary>
        /// <param name="initialValues">
        ///     <para xml:lang="en">
        ///         The initial bindings, or <see langword="null" /> for an empty list; invalid values and later
        ///         duplicates are discarded after normalization.
        ///     </para>
        ///     <para xml:lang="zh-CN">初始绑定列表，为 <see langword="null" /> 时视为空列表；规范化后会丢弃无效值及后续重复项。</para>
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
        ///     <para xml:lang="en">
        ///         The callback invoked with a new normalized binding list after the user adds, replaces, removes, or
        ///         clears bindings.
        ///     </para>
        ///     <para xml:lang="zh-CN">用户添加、替换、移除或清空绑定后，以新的规范化绑定列表调用的回调。</para>
        /// </param>
        public ModSettingsMultiKeyBindingControl(IEnumerable<string>? initialValues, bool allowModifierCombos,
            bool allowModifierOnly, bool distinguishModifierSides, Action<List<string>> onChanged)
        {
            _allowModifierCombos = allowModifierCombos;
            _allowModifierOnly = allowModifierOnly;
            _distinguishModifierSides = distinguishModifierSides;
            _onChanged = onChanged;
            _values = NormalizeBindings(initialValues);

            SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
            MouseFilter = MouseFilterEnum.Ignore;

            var bindingsList = new VBoxContainer
            {
                MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            AddChild(bindingsList);
            _bindingsList = bindingsList;

            var hint = new Label
            {
                MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
            };
            AddChild(hint);
            _hintLabel = hint;

            RitsuShellThemeBinding.Attach(this, ApplyTheme, applyImmediately: true);
            RefreshPresentation();
            SetProcessUnhandledKeyInput(true);
        }

        /// <summary>
        ///     <para xml:lang="en">Initializes an unconfigured multi-binding editor for Godot scene deserialization.</para>
        ///     <para xml:lang="zh-CN">为 Godot 场景反序列化初始化尚未配置的多绑定编辑器。</para>
        /// </summary>
        public ModSettingsMultiKeyBindingControl()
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
                        RefreshPresentation();
                    break;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Normalizes and replaces the current bindings without entering capture mode or invoking the
        ///         change callback.
        ///     </para>
        ///     <para xml:lang="zh-CN">规范化并替换当前绑定列表，不进入捕获模式，也不调用变更回调。</para>
        /// </summary>
        /// <param name="values">
        ///     <para xml:lang="en">
        ///         The replacement bindings, or <see langword="null" /> to clear the list; invalid values and later
        ///         duplicates are discarded after normalization.
        ///     </para>
        ///     <para xml:lang="zh-CN">用于替换的绑定列表，为 <see langword="null" /> 时清空列表；规范化后会丢弃无效值及后续重复项。</para>
        /// </param>
        public void SetValue(IEnumerable<string>? values)
        {
            _values = NormalizeBindings(values);
            if (!_capturing)
                RefreshPresentation();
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
                        var removeIndex = _capturingIndex;
                        _capturing = false;
                        _capturingIndex = -1;
                        _capturingNewBinding = false;
                        _pendingModifierBindings.Clear();
                        if (removeIndex >= 0)
                            RemoveBindingAt(removeIndex);
                        else
                            RefreshPresentation();
                        return;
                }

                if (ModSettingsKeyBindingControl.IsModifierKey(keyEvent.Keycode))
                {
                    if (!_allowModifierCombos && !_allowModifierOnly)
                        return;

                    _pendingModifierBindings.Add(ModSettingsKeyBindingControl.GetRecordedKeyName(keyEvent,
                        _distinguishModifierSides));
                    RefreshPresentation();
                    return;
                }

                var binding = ModSettingsKeyBindingControl.BuildBindingFromPendingModifiers(keyEvent,
                    _allowModifierCombos, _distinguishModifierSides, _pendingModifierBindings);
                if (string.IsNullOrWhiteSpace(binding))
                    return;

                var isNew = _capturingNewBinding;
                var targetIndex = _capturingIndex;
                _capturing = false;
                _capturingIndex = -1;
                _capturingNewBinding = false;
                _pendingModifierBindings.Clear();
                CommitCapturedBinding(binding, isNew, targetIndex);
                return;
            }

            if (_pendingModifierBindings.Count == 0 || !ModSettingsKeyBindingControl.IsModifierKey(keyEvent.Keycode))
                return;

            var modifierBinding = _allowModifierOnly
                ? string.Join('+', ModSettingsKeyBindingControl.OrderedModifierTokens(_pendingModifierBindings))
                : null;
            var isNewModifier = _capturingNewBinding;
            var targetModifierIndex = _capturingIndex;
            _capturing = false;
            _capturingIndex = -1;
            _capturingNewBinding = false;
            _pendingModifierBindings.Clear();
            if (modifierBinding != null)
                CommitCapturedBinding(modifierBinding, isNewModifier, targetModifierIndex);
            else
                RefreshPresentation();
        }

        private void BeginAddCapture()
        {
            _capturing = true;
            _capturingIndex = -1;
            _capturingNewBinding = true;
            _pendingModifierBindings.Clear();
            RefreshPresentation();
        }

        private void BeginCapture(int index)
        {
            _capturing = true;
            _capturingIndex = index;
            _capturingNewBinding = false;
            _pendingModifierBindings.Clear();
            RefreshPresentation();
        }

        private void FocusActiveCaptureButton()
        {
            if (_activeCaptureButton != null && IsInstanceValid(_activeCaptureButton) &&
                _activeCaptureButton.IsVisibleInTree())
                _activeCaptureButton.GrabFocus();
        }

        private void OnCaptureFocusChanged(Control control)
        {
            if (_rebuildingList || !_capturing)
                return;

            if (control == null || !IsInstanceValid(control) || (control != this && !IsAncestorOf(control)))
                CancelCapture();
        }

        private void CancelCapture(bool refreshPresentation = true)
        {
            if (!_capturing)
                return;

            _capturing = false;
            _capturingIndex = -1;
            _capturingNewBinding = false;
            _pendingModifierBindings.Clear();
            if (refreshPresentation)
                RefreshPresentation();
        }

        private void AddBinding(string value, bool notify)
        {
            var next = NormalizeBindings(_values.Append(value));
            ApplyBindings(next, notify);
        }

        private void ReplaceBindingAt(int index, string value)
        {
            if (index < 0 || index >= _values.Count)
            {
                AddBinding(value, true);
                return;
            }

            var next = _values.ToList();
            next[index] = value;
            ApplyBindings(next, true);
        }

        private void CommitCapturedBinding(string value, bool isNewBinding, int targetIndex)
        {
            if (isNewBinding || targetIndex < 0)
                AddBinding(value, true);
            else
                ReplaceBindingAt(targetIndex, value);
        }

        private void RemoveBindingAt(int index)
        {
            if (index < 0 || index >= _values.Count)
                return;

            var next = _values.ToList();
            next.RemoveAt(index);
            if (_capturing)
            {
                if (_capturingIndex == index)
                {
                    _capturing = false;
                    _capturingIndex = -1;
                    _capturingNewBinding = false;
                    _pendingModifierBindings.Clear();
                }
                else if (_capturingIndex > index)
                {
                    _capturingIndex--;
                }
            }

            ApplyBindings(next, true);
        }

        private void ApplyBindings(IEnumerable<string> values, bool notify)
        {
            _values = NormalizeBindings(values);
            RefreshPresentation();
            if (notify)
                InvokeOnChanged([.. _values]);
        }

        private void InvokeOnChanged(List<string> values)
        {
            _onChanged?.Invoke(values);
        }

        private void RefreshPresentation()
        {
            var theme = RitsuShellTheme.Current;
            var pendingBindingText = _pendingModifierBindings.Count == 0
                ? string.Empty
                : string.Join('+', ModSettingsKeyBindingControl.OrderedModifierTokens(_pendingModifierBindings));

            var hintText = _capturing
                ? string.IsNullOrWhiteSpace(pendingBindingText)
                    ? _capturingIndex >= 0
                        ? RitsuModuleLocalization.Get("ritsulib.keybindingMulti.capturingRow",
                            "Press a new key combination for the selected binding. Esc cancels, Backspace/Delete removes it.")
                        : RitsuModuleLocalization.Get("ritsulib.keybindingMulti.capturingAdd",
                            "Press a key combination to add. Esc or Backspace/Delete cancels.")
                    : _allowModifierOnly
                        ? RitsuModuleLocalization.Get("keybinding.hint.capturingPending",
                            "Modifier keys recorded. Press another key to complete, or release to keep a modifier-only binding.")
                        : RitsuModuleLocalization.Get("keybinding.hint.capturingPendingNonModifier",
                            "Modifier keys recorded. Press a non-modifier key to complete, or Esc to cancel.")
                : _allowModifierCombos
                    ? _allowModifierOnly
                        ? RitsuModuleLocalization.Get("ritsulib.keybindingMulti.hint",
                            "Add one or more bindings. Use Rebind on a row to replace just that binding.")
                        : RitsuModuleLocalization.Get("keybinding.hint.comboNonModifier",
                            "Click to record. Supports key combinations and requires a non-modifier key.")
                    : RitsuModuleLocalization.Get("keybinding.hint.single", "Click to record a single key.");
            if (_hintLabel != null)
            {
                _hintLabel.Text = hintText;
                _hintLabel.AddThemeColorOverride("font_color",
                    _capturing ? theme.State.Accent : theme.Text.LabelSecondary);
            }

            RebuildBindingsList();
        }

        private void RebuildBindingsList(RitsuShellTheme? themeOverride = null)
        {
            if (_bindingsList == null)
                return;

            var theme = themeOverride ?? RitsuShellTheme.Current;
            var disabled = IsEffectivelyDisabled();
            _rebuildingList = true;
            _activeCaptureButton = null;
            try
            {
                foreach (var child in _bindingsList.GetChildren())
                {
                    _bindingsList.RemoveChild(child);
                    child.QueueFree();
                }

                if (_values.Count == 0)
                {
                    var empty = new Label
                    {
                        Text = RitsuModuleLocalization.Get("ritsulib.keybindingMulti.empty", "No bindings recorded."),
                        MouseFilter = MouseFilterEnum.Ignore,
                        AutowrapMode = TextServer.AutowrapMode.WordSmart,
                    };
                    empty.AddThemeFontOverride("font", theme.Font.Body);
                    empty.AddThemeFontSizeOverride("font_size", theme.Metric.FontSize.PillCount);
                    empty.AddThemeColorOverride("font_color", theme.Text.LabelSecondary);
                    _bindingsList.AddChild(empty);
                }

                var rowPendingBindingText = _pendingModifierBindings.Count == 0
                    ? string.Empty
                    : string.Join('+', ModSettingsKeyBindingControl.OrderedModifierTokens(_pendingModifierBindings));

                for (var i = 0; i < _values.Count; i++)
                {
                    var bindingIndex = i;
                    var isCapturingThisRow = _capturing && _capturingIndex == bindingIndex;
                    var binding = _values[bindingIndex];
                    var rowText = isCapturingThisRow
                        ? string.IsNullOrWhiteSpace(rowPendingBindingText)
                            ? RitsuModuleLocalization.Get("keybinding.capturing", "Press combination...")
                            : rowPendingBindingText + "+..."
                        : string.IsNullOrWhiteSpace(binding)
                            ? RitsuModuleLocalization.Get("keybinding.unbound", "Unbound")
                            : binding;

                    _bindingsList.AddChild(CreateBindingRow(
                        theme,
                        rowText,
                        isCapturingThisRow,
                        () => BeginCapture(bindingIndex),
                        RitsuModuleLocalization.Get("button.remove", "Remove"),
                        () => RemoveBindingAt(bindingIndex),
                        disabled));
                }

                var isCapturingAddRow = _capturing && _capturingNewBinding;
                var addRowText = isCapturingAddRow
                    ? string.IsNullOrWhiteSpace(rowPendingBindingText)
                        ? RitsuModuleLocalization.Get("keybinding.capturing", "Press combination...")
                        : rowPendingBindingText + "+..."
                    : RitsuModuleLocalization.Get("ritsulib.keybindingMulti.add", "Add binding");

                _bindingsList.AddChild(CreateBindingRow(
                    theme,
                    addRowText,
                    isCapturingAddRow,
                    BeginAddCapture,
                    RitsuModuleLocalization.Get("button.clear", "Clear all"),
                    ClearAllBindings,
                    disabled));

                _bindingsList.UpdateMinimumSize();
                _bindingsList.QueueSort();
                UpdateMinimumSize();
                QueueSort();
                RitsuVerticalStack.RequestAncestorLayouts(this);
                if (_capturing)
                    FocusActiveCaptureButton();
            }
            finally
            {
                _rebuildingList = false;
            }
        }

        private void ClearAllBindings()
        {
            _capturing = false;
            _capturingIndex = -1;
            _capturingNewBinding = false;
            _pendingModifierBindings.Clear();
            ApplyBindings([], true);
        }

        private void ApplyTheme(RitsuShellTheme theme)
        {
            AddThemeConstantOverride("separation",
                RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.keybinding.layout.multi.blockSeparation",
                    8));
            _bindingsList?.AddThemeConstantOverride("separation",
                RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.keybinding.layout.multi.listSeparation",
                    6));
            if (_hintLabel != null)
            {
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

            if (IsInsideTree())
                RebuildBindingsList(theme);
        }

        private HBoxContainer CreateBindingRow(
            RitsuShellTheme theme,
            string primaryText,
            bool isCapturingRow,
            Action primaryAction,
            string secondaryText,
            Action secondaryAction,
            bool disabled)
        {
            var row = new HBoxContainer
            {
                MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
            };
            row.AddThemeConstantOverride("separation",
                RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.keybinding.layout.multi.rowSeparation", 6));

            var primaryButton = new Button
            {
                Text = primaryText,
                TooltipText = primaryText,
                CustomMinimumSize = RitsuShellThemeLayoutResolver.ResolveMinSize(theme,
                    "components.keybinding.layout.multi.captureButton.minSize",
                    new(theme.Metric.Keybinding.CaptureMinWidth,
                        theme.Metric.Entry.ValueMinHeight)),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                FocusMode = FocusModeEnum.All,
                MouseFilter = MouseFilterEnum.Stop,
                ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            };
            primaryButton.BeginBulkThemeOverride();
            try
            {
                primaryButton.AddThemeFontOverride("font", theme.Font.BodyBold);
                primaryButton.AddThemeFontSizeOverride("font_size", theme.Metric.FontSize.MiniButton);
                primaryButton.AddThemeColorOverride("font_color", theme.Text.LabelPrimary);
                primaryButton.AddThemeColorOverride("font_hover_color", theme.Text.HoverHighlight);
                primaryButton.AddThemeColorOverride("font_pressed_color", theme.Text.HoverHighlight);
                primaryButton.AddThemeColorOverride("font_focus_color", theme.Text.HoverHighlight);
                primaryButton.AddThemeColorOverride("font_disabled_color", theme.State.DisabledText);
                if (isCapturingRow)
                {
                    var recording = ModSettingsKeyBindingControl.CreateCaptureRecordingStyle(theme);
                    primaryButton.AddThemeStyleboxOverride("normal", recording);
                    primaryButton.AddThemeStyleboxOverride("hover", recording);
                    primaryButton.AddThemeStyleboxOverride("pressed", recording);
                    primaryButton.AddThemeStyleboxOverride("focus",
                        RitsuShellChromeStyles.CreateFocusRingOverlayStyle(theme, theme.State.ControlRadius));
                    primaryButton.AddThemeStyleboxOverride("disabled",
                        ModSettingsUiControlTheming.GetDisabledSurfaceStyle(theme));
                }
                else
                {
                    ModSettingsUiControlTheming.ApplyInteractiveSurfaceButtonStates(primaryButton, theme);
                }
            }
            finally
            {
                primaryButton.EndBulkThemeOverride();
            }

            primaryButton.Pressed += primaryAction;
            if (disabled)
            {
                primaryButton.Disabled = true;
                primaryButton.FocusMode = FocusModeEnum.None;
                primaryButton.MouseFilter = MouseFilterEnum.Ignore;
                primaryButton.ProcessMode = ProcessModeEnum.Disabled;
            }

            row.AddChild(primaryButton);
            if (isCapturingRow)
                _activeCaptureButton = primaryButton;

            var secondaryButton = new ModSettingsMiniButton(secondaryText, secondaryAction)
            {
                CustomMinimumSize = RitsuShellThemeLayoutResolver.ResolveMinSize(theme,
                    "components.keybinding.layout.multi.secondaryButton.minSize",
                    new(86f, theme.Metric.Entry.ValueMinHeight)),
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
            };
            if (disabled)
            {
                secondaryButton.Disabled = true;
                secondaryButton.FocusMode = FocusModeEnum.None;
                secondaryButton.MouseFilter = MouseFilterEnum.Ignore;
                secondaryButton.ProcessMode = ProcessModeEnum.Disabled;
            }

            row.AddChild(secondaryButton);

            return row;
        }

        private bool IsEffectivelyDisabled()
        {
            return ProcessMode == ProcessModeEnum.Disabled;
        }

        private static List<string> NormalizeBindings(IEnumerable<string>? values)
        {
            var normalized = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var value in values ?? [])
            {
                if (!RuntimeHotkeyParser.TryNormalizeBinding(value, out var normalizedBinding))
                    continue;
                if (seen.Add(normalizedBinding))
                    normalized.Add(normalizedBinding);
            }

            return normalized;
        }
    }
}

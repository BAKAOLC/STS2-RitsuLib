using System.Globalization;
using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using STS2RitsuLib.Compat;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Settings
{
    /// <summary>
    ///     <para xml:lang="en">A themed numeric slider paired with an editable value box. Must be created and used on the Godot main thread.</para>
    ///     <para xml:lang="zh-CN">带有可编辑数值框的主题数值滑块。必须在 Godot 主线程上创建和使用。</para>
    /// </summary>
    public sealed partial class ModSettingsSliderControl : Control
    {
        private double _bindingValueAtConstruct;
        private readonly Func<double, string>? _formatter;
        private readonly Action<double>? _onChanged;
        private bool _editingRawValue;
        private bool _hasInvalidInput;
        private bool _hasThemeMinSize;
        private NControllerManager? _hookedControllerManager;
        private Vector2 _lastThemeMinSize;
        private string _rawTextOnFocus = string.Empty;
        private HSlider? _slider;
        private bool _suppressCallbacks;
        private LineEdit? _valueEdit;

        /// <summary>
        ///     <para xml:lang="en">Creates and configures a numeric slider control on the Godot main thread.</para>
        ///     <para xml:lang="zh-CN">在 Godot 主线程上创建并配置数值滑块控件。</para>
        /// </summary>
        /// <param name="initialValue">
        ///     <para xml:lang="en">The finite initial value, which is clamped to the configured range and snapped to <paramref name="step" />.</para>
        ///     <para xml:lang="zh-CN">有限初始值，会被截断到配置范围并按 <paramref name="step" /> 步进对齐。</para>
        /// </param>
        /// <param name="minValue">
        ///     <para xml:lang="en">The finite inclusive lower bound, which must not exceed <paramref name="maxValue" />.</para>
        ///     <para xml:lang="zh-CN">有限的包含性下限，不得大于 <paramref name="maxValue" />。</para>
        /// </param>
        /// <param name="maxValue">
        ///     <para xml:lang="en">The finite inclusive upper bound, which must be greater than or equal to <paramref name="minValue" />.</para>
        ///     <para xml:lang="zh-CN">有限的包含性上限，不得小于 <paramref name="minValue" />。</para>
        /// </param>
        /// <param name="step">
        ///     <para xml:lang="en">The finite non-negative step increment; zero disables snapping.</para>
        ///     <para xml:lang="zh-CN">有限的非负步进增量；为零时禁用步进对齐。</para>
        /// </param>
        /// <param name="formatter">
        ///     <para xml:lang="en">
        ///         Display formatter invoked on the main thread. Recoverable exceptions fall back to invariant numeric
        ///         formatting.
        ///     </para>
        ///     <para xml:lang="zh-CN">在主线程上调用的显示格式化回调。遇到可恢复异常时会回退为固定区域性数值文本。</para>
        /// </param>
        /// <param name="onChanged">
        ///     <para xml:lang="en">Callback invoked on the main thread after the user changes the value; exceptions propagate.</para>
        ///     <para xml:lang="zh-CN">用户修改数值后在主线程上调用的回调；异常会直接向外传播。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="formatter" /> or <paramref name="onChanged" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="formatter" /> 或 <paramref name="onChanged" /> 为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en">
        ///         <paramref name="initialValue" />, <paramref name="minValue" />, <paramref name="maxValue" />, or
        ///         <paramref name="step" /> is not finite, <paramref name="maxValue" /> is less than
        ///         <paramref name="minValue" />, or <paramref name="step" /> is negative.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="initialValue" />、<paramref name="minValue" />、<paramref name="maxValue" /> 或
        ///         <paramref name="step" /> 不是有限数值，<paramref name="maxValue" /> 小于 <paramref name="minValue" />，或
        ///         <paramref name="step" /> 为负数。
        ///     </para>
        /// </exception>
        public ModSettingsSliderControl(
            double initialValue,
            double minValue,
            double maxValue,
            double step,
            Func<double, string> formatter,
            Action<double> onChanged)
        {
            ArgumentNullException.ThrowIfNull(formatter);
            ArgumentNullException.ThrowIfNull(onChanged);
            if (!double.IsFinite(initialValue))
                throw new ArgumentOutOfRangeException(nameof(initialValue));
            if (!double.IsFinite(minValue))
                throw new ArgumentOutOfRangeException(nameof(minValue));
            if (!double.IsFinite(maxValue) || maxValue < minValue)
                throw new ArgumentOutOfRangeException(nameof(maxValue));
            if (!double.IsFinite(step) || step < 0)
                throw new ArgumentOutOfRangeException(nameof(step));
            _formatter = formatter;
            _onChanged = onChanged;
            _bindingValueAtConstruct = initialValue;

            SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
            SizeFlagsVertical = SizeFlags.ShrinkCenter;
            MouseFilter = MouseFilterEnum.Ignore;
            var rangeTooltip = ModSettingsSliderCore.FormatRangeTooltip(minValue, maxValue, step);

            var valueEdit = new LineEdit
            {
                Name = "SliderValue",
                SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                Alignment = HorizontalAlignment.Center,
                SelectAllOnFocus = true,
                CaretBlink = true,
                TooltipText = rangeTooltip,
            };
            AddChild(valueEdit);
            _valueEdit = valueEdit;

            var normalizedInitial = NormalizeSliderValue(initialValue, minValue, maxValue, step);
            var slider = new HSlider
            {
                Name = "Slider",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                FocusMode = FocusModeEnum.All,
                MouseFilter = MouseFilterEnum.Pass,
                Scrollable = false,
                MinValue = minValue,
                MaxValue = maxValue,
                Step = step,
                Value = normalizedInitial,
                TooltipText = rangeTooltip,
            };
            AddChild(slider);
            _slider = slider;

            RitsuShellThemeBinding.Attach(this, ApplyTheme, applyImmediately: true);
        }

        /// <summary>
        ///     <para xml:lang="en">Initializes an unconfigured slider control for Godot scene deserialization.</para>
        ///     <para xml:lang="zh-CN">为 Godot 场景反序列化初始化未配置的滑块控件。</para>
        /// </summary>
        public ModSettingsSliderControl()
        {
        }

        /// <inheritdoc />
        public override void _EnterTree()
        {
            base._EnterTree();
            _hookedControllerManager = NControllerManager.Instance;
            if (_hookedControllerManager != null)
            {
                _hookedControllerManager.ControllerDetected += OnControllerUiModeChanged;
                _hookedControllerManager.MouseDetected += OnControllerUiModeChanged;
            }

            ApplySliderMouseFilterForInputMode();
        }

        /// <inheritdoc />
        public override void _ExitTree()
        {
            if (_hookedControllerManager != null)
            {
                _hookedControllerManager.ControllerDetected -= OnControllerUiModeChanged;
                _hookedControllerManager.MouseDetected -= OnControllerUiModeChanged;
                _hookedControllerManager = null;
            }

            base._ExitTree();
        }

        /// <inheritdoc />
        public override void _Ready()
        {
            if (_slider == null)
                return;

            RefreshValueLabel(_slider.Value);
            _slider.ValueChanged += OnSliderValueChanged;
            _slider.DragEnded += _ => _slider.ReleaseFocusIfInsideTree();
            if (_valueEdit == null) return;
            _valueEdit.TextChanged += _ => ClearInvalidInputFeedback();
            _valueEdit.FocusEntered += OnValueFocusEntered;
            _valueEdit.TextSubmitted += OnValueSubmitted;
            _valueEdit.FocusExited += OnValueFocusExited;

            SyncBindingToCanonicalSliderValue(_bindingValueAtConstruct);
            ApplySliderMouseFilterForInputMode();
            LayoutChildren();
        }

        /// <inheritdoc />
        public override void _Notification(int what)
        {
            base._Notification(what);
            if (what == (int)NotificationResized)
                LayoutChildren();
        }

        /// <inheritdoc />
        public override Vector2 _GetMinimumSize()
        {
            return ModSettingsSliderCore.ComputeMinimumSize(_valueEdit);
        }

        private void OnControllerUiModeChanged()
        {
            ApplySliderMouseFilterForInputMode();
        }

        private void ApplySliderMouseFilterForInputMode()
        {
            if (_slider == null)
                return;

            var blockMouse = Sts2InputCompat.IsUsingDirectionalNavigation;
            _slider.MouseFilter = blockMouse ? MouseFilterEnum.Ignore : MouseFilterEnum.Pass;
        }

        private void LayoutChildren()
        {
            ModSettingsSliderCore.LayoutChildren(this, _valueEdit, _slider);
        }

        private void ApplyTheme(RitsuShellTheme theme)
        {
            ModSettingsSliderCore.ApplyTheme(this, _valueEdit, _slider, theme, _hasInvalidInput,
                ref _lastThemeMinSize, ref _hasThemeMinSize);
        }

        private void OnSliderValueChanged(double value)
        {
            if (_suppressCallbacks)
                return;
            RefreshValueLabel(value);
            InvokeOnChanged(value);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Updates the displayed value, clamping and snapping it to the configured range without invoking the
        ///         change callback. Has no effect on an unconfigured control.
        ///     </para>
        ///     <para xml:lang="zh-CN">更新显示数值，并按已配置范围进行截断与步进对齐，不触发变更回调。对未配置的控件无效。</para>
        /// </summary>
        /// <param name="value">
        ///     <para xml:lang="en">The finite numeric value to display.</para>
        ///     <para xml:lang="zh-CN">要显示的有限数值。</para>
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en"><paramref name="value" /> is not finite.</para>
        ///     <para xml:lang="zh-CN"><paramref name="value" /> 不是有限数值。</para>
        /// </exception>
        public void SetValue(double value)
        {
            if (!double.IsFinite(value))
                throw new ArgumentOutOfRangeException(nameof(value));
            if (_slider == null)
                return;

            var min = _slider.MinValue;
            var max = _slider.MaxValue;
            var normalized = NormalizeSliderValue(value, min, max, _slider.Step);
            _bindingValueAtConstruct = normalized;

            _suppressCallbacks = true;
            try
            {
                _slider.Value = normalized;
                var actual = _slider.Value;
                RefreshValueLabel(actual);
            }
            finally
            {
                _suppressCallbacks = false;
            }
        }

        private static double NormalizeSliderValue(double value, double minValue, double maxValue, double step)
        {
            var v = Math.Clamp(value, minValue, maxValue);
            if (step > 0d)
                v = Mathf.Snapped(v, step);
            return v;
        }

        private void InvokeOnChanged(double value)
        {
            _onChanged?.Invoke(value);
        }

        private void SyncBindingToCanonicalSliderValue(double bindingClaimed)
        {
            if (_slider == null)
                return;
            SetValue(bindingClaimed);
        }

        private void RefreshValueLabel(double value)
        {
            if (_valueEdit == null || _formatter == null)
                return;

            try
            {
                _valueEdit.Text = _formatter(value);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn(
                    $"[ModSettingsSliderControl] Formatter failed for value '{value}'; using invariant fallback: {ex}");
                _valueEdit.Text = value.ToString("0.##", CultureInfo.InvariantCulture);
            }
        }

        private void OnValueSubmitted(string text)
        {
            CommitRawEditorText(text);
            _valueEdit.ReleaseFocusIfInsideTree();
        }

        private void OnValueFocusEntered()
        {
            if (_slider == null || _valueEdit == null)
                return;

            ClearInvalidInputFeedback();
            _editingRawValue = true;
            _rawTextOnFocus = _slider.Value.ToString("R", CultureInfo.InvariantCulture);
            _valueEdit.Text = _rawTextOnFocus;
            _valueEdit.SelectAll();
        }

        private void OnValueFocusExited()
        {
            if (_valueEdit != null)
                CommitRawEditorText(_valueEdit.Text);
        }

        private void CommitRawEditorText(string text)
        {
            if (!_editingRawValue)
                return;

            _editingRawValue = false;
            if (string.Equals(text.Trim(), _rawTextOnFocus, StringComparison.Ordinal))
            {
                RefreshValueLabel(_slider?.Value ?? 0d);
                return;
            }

            TryApplyTypedValue(text);
        }

        private void TryApplyTypedValue(string text)
        {
            if (_slider == null)
                return;

            if ((!double.TryParse(text, NumberStyles.Float,
                     CultureInfo.InvariantCulture, out var value) &&
                 !double.TryParse(text, out value)) ||
                !double.IsFinite(value))
            {
                RefreshValueLabel(_slider.Value);
                ShowInvalidInputFeedback();
                return;
            }

            ClearInvalidInputFeedback();
            value = NormalizeSliderValue(value, _slider.MinValue, _slider.MaxValue, _slider.Step);
            _slider.Value = value;
            RefreshValueLabel(_slider.Value);
        }

        private void ShowInvalidInputFeedback()
        {
            if (_valueEdit == null)
                return;

            _hasInvalidInput = true;
            ModSettingsSliderCore.ApplyInvalidBorder(_valueEdit, RitsuShellTheme.Current);
        }

        private void ClearInvalidInputFeedback()
        {
            if (!_hasInvalidInput || _valueEdit == null)
                return;

            _hasInvalidInput = false;
            var theme = RitsuShellTheme.Current;
            ModSettingsUiControlTheming.ApplyEntryLineEditValueFieldThemeCore(_valueEdit, theme.Font.Body, 17, theme);
        }
    }
}

using System.Globalization;
using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using STS2RitsuLib.Compat;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Settings
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Compatibility slider for the obsolete float-binding overload; Godot renders double values while
    ///         normalization and callbacks remain in <see cref="float" /> space.
    ///     </para>
    ///     <para xml:lang="zh-CN">用于已弃用浮点绑定重载的兼容滑块；Godot 内部以双精度值呈现，而规范化和回调仍保持在 <see cref="float" /> 精度。</para>
    /// </summary>
    public sealed partial class ModSettingsFloatSliderControl : Control
    {
        private float _bindingValueAtConstruct;
        private readonly Func<float, string>? _formatter;
        private readonly Action<float>? _onChanged;
        private bool _editingRawValue;
        private bool _hasInvalidInput;
        private bool _hasThemeMinSize;
        private NControllerManager? _hookedControllerManagerFloat;
        private Vector2 _lastThemeMinSize;
        private string _rawTextOnFocus = string.Empty;
        private HSlider? _slider;
        private bool _suppressCallbacks;
        private LineEdit? _valueEdit;

        /// <summary>
        ///     <para xml:lang="en">Creates a float-backed slider with an editable formatted value field.</para>
        ///     <para xml:lang="zh-CN">创建带可编辑格式化数值字段的单精度浮点滑块。</para>
        /// </summary>
        /// <param name="initialValue">
        ///     <para xml:lang="en">The initial value, normalized to the configured range and step.</para>
        ///     <para xml:lang="zh-CN">初始值；会按配置的范围和步长进行规范化。</para>
        /// </param>
        /// <param name="minValue">
        ///     <para xml:lang="en">The inclusive minimum value.</para>
        ///     <para xml:lang="zh-CN">允许的最小值（含边界）。</para>
        /// </param>
        /// <param name="maxValue">
        ///     <para xml:lang="en">The inclusive maximum value.</para>
        ///     <para xml:lang="zh-CN">允许的最大值（含边界）。</para>
        /// </param>
        /// <param name="step">
        ///     <para xml:lang="en">The non-negative increment used to snap values, or <c>0</c> for continuous values without snapping.</para>
        ///     <para xml:lang="zh-CN">用于吸附数值的非负步长；为 <c>0</c> 时表示连续取值，不进行步长吸附。</para>
        /// </param>
        /// <param name="formatter">
        ///     <para xml:lang="en">Formats effective slider values for display in the text field.</para>
        ///     <para xml:lang="zh-CN">将滑块实际值格式化为文本框显示文本的函数。</para>
        /// </param>
        /// <param name="onChanged">
        ///     <para xml:lang="en">The callback invoked when user input changes the effective value.</para>
        ///     <para xml:lang="zh-CN">用户输入改变实际值时调用的回调。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="formatter" /> or <paramref name="onChanged" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="formatter" /> 或 <paramref name="onChanged" /> 为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en">
        ///         <paramref name="initialValue" />, <paramref name="minValue" />, <paramref name="maxValue" />, or
        ///         <paramref name="step" /> is not finite; <paramref name="maxValue" /> is less than
        ///         <paramref name="minValue" />; or <paramref name="step" /> is negative.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="initialValue" />、<paramref name="minValue" />、<paramref name="maxValue" /> 或
        ///         <paramref name="step" /> 不是有限值，<paramref name="maxValue" /> 小于 <paramref name="minValue" />，或
        ///         <paramref name="step" /> 为负数。
        ///     </para>
        /// </exception>
        public ModSettingsFloatSliderControl(
            float initialValue,
            float minValue,
            float maxValue,
            float step,
            Func<float, string> formatter,
            Action<float> onChanged)
        {
            ArgumentNullException.ThrowIfNull(formatter);
            ArgumentNullException.ThrowIfNull(onChanged);
            if (!float.IsFinite(initialValue))
                throw new ArgumentOutOfRangeException(nameof(initialValue));
            if (!float.IsFinite(minValue))
                throw new ArgumentOutOfRangeException(nameof(minValue));
            if (!float.IsFinite(maxValue) || maxValue < minValue)
                throw new ArgumentOutOfRangeException(nameof(maxValue));
            if (!float.IsFinite(step) || step < 0f)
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
        ///     <para xml:lang="en">Initializes an unconfigured slider for Godot scene deserialization.</para>
        ///     <para xml:lang="zh-CN">为 Godot 场景反序列化初始化尚未配置的滑块。</para>
        /// </summary>
        public ModSettingsFloatSliderControl()
        {
        }

        /// <inheritdoc />
        public override void _EnterTree()
        {
            base._EnterTree();
            _hookedControllerManagerFloat = NControllerManager.Instance;
            if (_hookedControllerManagerFloat != null)
            {
                _hookedControllerManagerFloat.ControllerDetected += OnFloatSliderControllerUiModeChanged;
                _hookedControllerManagerFloat.MouseDetected += OnFloatSliderControllerUiModeChanged;
            }

            ApplyFloatSliderMouseFilterForInputMode();
        }

        /// <inheritdoc />
        public override void _ExitTree()
        {
            if (_hookedControllerManagerFloat != null)
            {
                _hookedControllerManagerFloat.ControllerDetected -= OnFloatSliderControllerUiModeChanged;
                _hookedControllerManagerFloat.MouseDetected -= OnFloatSliderControllerUiModeChanged;
                _hookedControllerManagerFloat = null;
            }

            base._ExitTree();
        }

        /// <inheritdoc />
        public override void _Ready()
        {
            if (_slider == null)
                return;

            RefreshValueLabel((float)_slider.Value);
            _slider.ValueChanged += OnSliderValueChanged;
            _slider.DragEnded += _ => _slider.ReleaseFocusIfInsideTree();
            if (_valueEdit == null) return;
            _valueEdit.TextChanged += _ => ClearInvalidInputFeedback();
            _valueEdit.FocusEntered += OnValueFocusEntered;
            _valueEdit.TextSubmitted += OnValueSubmitted;
            _valueEdit.FocusExited += OnValueFocusExited;

            SyncBindingToCanonicalSliderValue(_bindingValueAtConstruct);
            ApplyFloatSliderMouseFilterForInputMode();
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

        private void OnFloatSliderControllerUiModeChanged()
        {
            ApplyFloatSliderMouseFilterForInputMode();
        }

        private void ApplyFloatSliderMouseFilterForInputMode()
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
            var f = (float)value;
            RefreshValueLabel(f);
            InvokeOnChanged(f);
        }

        /// <summary>
        ///     <para xml:lang="en">Normalizes and displays a value without invoking the change callback.</para>
        ///     <para xml:lang="zh-CN">规范化并显示指定值，而不调用变更回调。</para>
        /// </summary>
        /// <param name="value">
        ///     <para xml:lang="en">The value to clamp, snap, and display.</para>
        ///     <para xml:lang="zh-CN">要进行范围限制、步长吸附并显示的数值。</para>
        /// </param>
        public void SetValue(float value)
        {
            if (!float.IsFinite(value))
                throw new ArgumentOutOfRangeException(nameof(value));
            if (_slider == null)
                return;

            var min = (float)_slider.MinValue;
            var max = (float)_slider.MaxValue;
            var step = (float)_slider.Step;
            var normalized = NormalizeSliderValue(value, min, max, step);
            _bindingValueAtConstruct = normalized;

            _suppressCallbacks = true;
            try
            {
                _slider.Value = normalized;
                var actual = (float)_slider.Value;
                RefreshValueLabel(actual);
            }
            finally
            {
                _suppressCallbacks = false;
            }
        }

        private static float NormalizeSliderValue(float value, float minValue, float maxValue, float step)
        {
            var v = Mathf.Clamp(value, minValue, maxValue);
            if (step > 0f)
                v = Mathf.Snapped(v, step);
            return v;
        }

        private void InvokeOnChanged(float value)
        {
            _onChanged?.Invoke(value);
        }

        private void SyncBindingToCanonicalSliderValue(float bindingClaimed)
        {
            if (_slider == null)
                return;
            SetValue(bindingClaimed);
        }

        private void RefreshValueLabel(float value)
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
                    $"[ModSettingsFloatSliderControl] Formatter failed for value '{value}'; using invariant fallback: {ex}");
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
            _rawTextOnFocus = ((float)_slider.Value).ToString("R", CultureInfo.InvariantCulture);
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
                RefreshValueLabel((float)(_slider?.Value ?? 0d));
                return;
            }

            TryApplyTypedValue(text);
        }

        private void TryApplyTypedValue(string text)
        {
            if (_slider == null)
                return;

            if ((!float.TryParse(text, NumberStyles.Float,
                     CultureInfo.InvariantCulture, out var value) &&
                 !float.TryParse(text, out value)) ||
                !float.IsFinite(value))
            {
                RefreshValueLabel((float)_slider.Value);
                ShowInvalidInputFeedback();
                return;
            }

            ClearInvalidInputFeedback();
            value = NormalizeSliderValue(value, (float)_slider.MinValue, (float)_slider.MaxValue,
                (float)_slider.Step);
            _slider.Value = value;
            RefreshValueLabel((float)_slider.Value);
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

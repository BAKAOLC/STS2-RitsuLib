using Godot;
using STS2RitsuLib.Ui.Shell;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Settings
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Single-line string editor backed by a <see cref="LineEdit" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         由 <see cref="LineEdit" /> 实现的单行字符串编辑器。
    ///     </para>
    /// </summary>
    public sealed partial class ModSettingsStringLineControl : HBoxContainer
    {
        private readonly Func<string, bool>? _commitValidation;
        private readonly int? _maxLength;
        private readonly Action<string>? _onChanged;
        private readonly Func<string, bool>? _validationVisual;
        private bool _hasEditorThemeMinSize;
        private bool _hasThemeMinSize;
        private string _lastCommitted = string.Empty;
        private Vector2 _lastEditorThemeMinSize;
        private Vector2 _lastThemeMinSize;
        private bool _suppressCallbacks;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a single-line string editor.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建单行字符串编辑器。
        ///     </para>
        /// </summary>
        /// <param name="initialValue">
        ///     <para xml:lang="en">
        ///         Initial text, clamped to <paramref name="maxLength" /> when configured. <see langword="null" /> is
        ///         treated as an empty string.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         初始文本，配置了长度上限时会按 <paramref name="maxLength" /> 截断；<see langword="null" /> 按空字符串处理。
        ///     </para>
        /// </param>
        /// <param name="placeholder">
        ///     <para xml:lang="en">
        ///         Optional placeholder shown while the field is empty.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         字段为空时显示的可选占位文本。
        ///     </para>
        /// </param>
        /// <param name="maxLength">
        ///     <para xml:lang="en">
        ///         Optional maximum text length. <see langword="null" /> or values less than 1 disable the limit.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的最大文本长度；为 <see langword="null" /> 或小于 1 时不限制长度。
        ///     </para>
        /// </param>
        /// <param name="onChanged">
        ///     <para xml:lang="en">
        ///         Callback invoked with each newly committed value.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         每次提交新值时调用的回调。
        ///     </para>
        /// </param>
        public ModSettingsStringLineControl(string? initialValue, string? placeholder, int? maxLength,
            Action<string> onChanged)
            : this(initialValue, placeholder, maxLength, onChanged, null)
        {
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a single-line string editor with optional validation styling. Validation affects appearance
        ///         only and does not block commits.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建带可选验证样式的单行字符串编辑器。验证仅影响外观，不会阻止提交。
        ///     </para>
        /// </summary>
        /// <param name="initialValue">
        ///     <para xml:lang="en">
        ///         Initial text, clamped to <paramref name="maxLength" /> when configured. <see langword="null" /> is
        ///         treated as an empty string.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         初始文本，配置了长度上限时会按 <paramref name="maxLength" /> 截断；<see langword="null" /> 按空字符串处理。
        ///     </para>
        /// </param>
        /// <param name="placeholder">
        ///     <para xml:lang="en">
        ///         Optional placeholder shown while the field is empty.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         字段为空时显示的可选占位文本。
        ///     </para>
        /// </param>
        /// <param name="maxLength">
        ///     <para xml:lang="en">
        ///         Optional maximum text length. <see langword="null" /> or values less than 1 disable the limit.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的最大文本长度；为 <see langword="null" /> 或小于 1 时不限制长度。
        ///     </para>
        /// </param>
        /// <param name="onChanged">
        ///     <para xml:lang="en">
        ///         Callback invoked with each newly committed value.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         每次提交新值时调用的回调。
        ///     </para>
        /// </param>
        /// <param name="validationVisual">
        ///     <para xml:lang="en">
        ///         Optional predicate that selects normal or error styling for the current text. Returning
        ///         <see langword="false" /> or throwing selects the error style.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选谓词，用于按当前文本选择正常或错误样式。返回 <see langword="false" /> 或抛出异常时使用错误样式。
        ///     </para>
        /// </param>
        public ModSettingsStringLineControl(string? initialValue, string? placeholder, int? maxLength,
            Action<string> onChanged, Func<string, bool>? validationVisual)
            : this(initialValue, placeholder, maxLength, onChanged, validationVisual, null)
        {
        }

        internal ModSettingsStringLineControl(string? initialValue, string? placeholder, int? maxLength,
            Action<string> onChanged, Func<string, bool>? validationVisual, Func<string, bool>? commitValidation)
        {
            ArgumentNullException.ThrowIfNull(onChanged);

            _onChanged = onChanged;
            _maxLength = maxLength;
            _commitValidation = commitValidation;
            _validationVisual = validationVisual;
            _lastCommitted = ModSettingsStringEditorShared.ClampToMaxLength(initialValue ?? string.Empty, maxLength);

            SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
            SizeFlagsVertical = SizeFlags.ShrinkCenter;
            MouseFilter = MouseFilterEnum.Ignore;

            var edit = new LineEdit
            {
                Text = _lastCommitted,
                PlaceholderText = placeholder ?? string.Empty,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                CaretBlink = true,
                SelectAllOnFocus = false,
                Alignment = HorizontalAlignment.Left,
            };
            if (maxLength is >= 1)
                edit.MaxLength = maxLength.Value;
            edit.TextChanged += OnLineEditTextChanged;
            edit.TextSubmitted += text =>
            {
                Commit(text, true);
                edit.ReleaseFocusIfInsideTree();
            };
            edit.FocusExited += () => Commit(edit.Text, true);
            AddChild(edit);
            Editor = edit;
            RitsuShellThemeBinding.Attach(this, ApplyTheme, applyImmediately: true);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates an uninitialized control for Godot scene instantiation.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建供 Godot 场景实例化使用的未初始化控件。
        ///     </para>
        /// </summary>
        public ModSettingsStringLineControl()
        {
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the inner <see cref="LineEdit" />, or <see langword="null" /> after parameterless construction.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取内部 <see cref="LineEdit" />；通过无参构造函数创建后为 <see langword="null" />。
        ///     </para>
        /// </summary>
        public LineEdit? Editor { get; private set; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Updates the displayed and committed value, clamping to the configured maximum length, without invoking
        ///         the change callback or recreating the control.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         更新显示值和已提交值（按配置的最大长度截断），不调用变更回调，也不重新创建控件。
        ///     </para>
        /// </summary>
        /// <param name="value">
        ///     <para xml:lang="en">
        ///         Value to display. <see langword="null" /> is treated as an empty string.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         要显示的值；<see langword="null" /> 按空字符串处理。
        ///     </para>
        /// </param>
        public void SetValue(string? value)
        {
            if (Editor == null)
                return;

            var v = ModSettingsStringEditorShared.ClampToMaxLength(value ?? string.Empty, _maxLength);
            if (v == _lastCommitted && Editor.Text == v)
                return;

            _suppressCallbacks = true;
            try
            {
                Editor.Text = v;
                _lastCommitted = v;
            }
            finally
            {
                _suppressCallbacks = false;
            }

            ApplyValidationChrome(v);
        }

        private void OnLineEditTextChanged(string newText)
        {
            if (_suppressCallbacks)
                return;
            Commit(newText, false);
        }

        private void Commit(string? text, bool revertInvalid)
        {
            if (_suppressCallbacks)
                return;

            var t = ModSettingsStringEditorShared.ClampToMaxLength(text ?? string.Empty, _maxLength);
            if (!CanCommit(t))
            {
                ApplyValidationChrome(t);
                if (revertInvalid && Editor != null)
                    Editor.Text = _lastCommitted;
                return;
            }

            if (t == _lastCommitted)
            {
                ApplyValidationChrome(Editor?.Text ?? t);
                return;
            }

            _onChanged?.Invoke(t);
            _lastCommitted = t;
            ApplyValidationChrome(t);
        }

        private bool CanCommit(string text)
        {
            if (_commitValidation == null)
                return true;

            try
            {
                return _commitValidation(text);
            }
            catch (Exception ex)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[Settings] A string commit validator failed: {ex}");
                return false;
            }
        }

        private void ApplyTheme(RitsuShellTheme theme)
        {
            ModSettingsUiControlTheming.ApplyThemeDefaultMinSize(
                this,
                ref _lastThemeMinSize,
                ref _hasThemeMinSize,
                RitsuShellThemeLayoutResolver.ResolveMinSize(theme,
                    "components.stringEntry.layout.singleLine.minSize",
                    new(theme.Metric.StringEntry.MinWidth, theme.Metric.Entry.ValueMinHeight)));

            if (Editor == null || !IsInstanceValid(Editor))
                return;

            ModSettingsUiControlTheming.ApplyThemeDefaultMinSize(
                Editor,
                ref _lastEditorThemeMinSize,
                ref _hasEditorThemeMinSize,
                RitsuShellThemeLayoutResolver.ResolveMinSize(theme,
                    "components.stringEntry.layout.singleLine.editorMinSize",
                    new(0f, theme.Metric.Slider.ValueFieldHeight)));
            ModSettingsStringEditorShared.ApplyStringLineEditTheme(Editor, theme);
            ApplyValidationChrome(Editor.Text, theme);
        }

        private void ApplyValidationChrome(string text, RitsuShellTheme? explicitTheme = null)
        {
            var validator = _validationVisual ?? _commitValidation;
            if (validator == null || Editor == null)
                return;

            bool ok;
            try
            {
                ok = validator(text);
            }
            catch (Exception ex)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[Settings] A string validation visual failed: {ex}");
                ok = false;
            }

            var theme = explicitTheme ?? RitsuShellTheme.Current;
            var style = GetValidationStyle(theme, ok);
            Editor.AddThemeStyleboxOverride("normal", style);
            Editor.AddThemeStyleboxOverride("focus", ok
                ? RitsuShellChromeStyles.CreateEntryFieldFrameStyle(theme, true)
                : style);
        }

        private static StyleBoxFlat GetValidationStyle(RitsuShellTheme theme, bool valid)
        {
            var key = valid ? "stringValidation.neutral" : "stringValidation.invalid";
            return RitsuShellStyleCache.GetOrBuild(theme, key, t =>
            {
                var corners = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                    "components.stringValidation.layout.cornerRadius", t.Metric.Radius.Validation);
                var border = RitsuShellThemeLayoutResolver.ResolveEdges(t,
                    valid
                        ? "components.stringValidation.layout.neutral.borderWidth"
                        : "components.stringValidation.layout.invalid.borderWidth",
                    valid ? t.Metric.BorderWidth.Thin : t.Metric.BorderWidth.Normal);
                var padding = RitsuShellThemeLayoutResolver.ResolveEdges(t,
                    "components.entryField.layout.padding", 12, 8);
                var colors = valid
                    ? t.Component.StringValidation.Neutral
                    : t.Component.StringValidation.Invalid;
                return new()
                {
                    BgColor = colors.Bg,
                    BorderColor = colors.Border,
                    BorderWidthBottom = border.Bottom,
                    BorderWidthTop = border.Top,
                    BorderWidthLeft = border.Left,
                    BorderWidthRight = border.Right,
                    CornerRadiusTopLeft = corners.TopLeft,
                    CornerRadiusTopRight = corners.TopRight,
                    CornerRadiusBottomLeft = corners.BottomLeft,
                    CornerRadiusBottomRight = corners.BottomRight,
                    ContentMarginLeft = padding.Left,
                    ContentMarginTop = padding.Top,
                    ContentMarginRight = padding.Right,
                    ContentMarginBottom = padding.Bottom,
                };
            });
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Multiline string editor backed by a <see cref="TextEdit" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         由 <see cref="TextEdit" /> 实现的多行字符串编辑器。
    ///     </para>
    /// </summary>
    public sealed partial class ModSettingsStringMultilineControl : HBoxContainer
    {
        private readonly int? _maxLength;
        private readonly Action<string>? _onChanged;
        private bool _hasThemeMinSize;
        private string _lastCommitted = string.Empty;
        private Vector2 _lastThemeMinSize;
        private bool _suppressCallbacks;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a multiline string editor.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建多行字符串编辑器。
        ///     </para>
        /// </summary>
        /// <param name="initialValue">
        ///     <para xml:lang="en">
        ///         Initial text, clamped to <paramref name="maxLength" /> when configured. <see langword="null" /> is
        ///         treated as an empty string.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         初始文本，配置了长度上限时会按 <paramref name="maxLength" /> 截断；<see langword="null" /> 按空字符串处理。
        ///     </para>
        /// </param>
        /// <param name="placeholder">
        ///     <para xml:lang="en">
        ///         Optional placeholder shown while the field is empty.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         字段为空时显示的可选占位文本。
        ///     </para>
        /// </param>
        /// <param name="maxLength">
        ///     <para xml:lang="en">
        ///         Optional maximum text length. <see langword="null" /> or values less than 1 disable the limit.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的最大文本长度；为 <see langword="null" /> 或小于 1 时不限制长度。
        ///     </para>
        /// </param>
        /// <param name="onChanged">
        ///     <para xml:lang="en">
        ///         Callback invoked with each newly committed value.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         每次提交新值时调用的回调。
        ///     </para>
        /// </param>
        public ModSettingsStringMultilineControl(string? initialValue, string? placeholder, int? maxLength,
            Action<string> onChanged)
        {
            ArgumentNullException.ThrowIfNull(onChanged);

            _onChanged = onChanged;
            _maxLength = maxLength;
            _lastCommitted = ModSettingsStringEditorShared.ClampToMaxLength(initialValue ?? string.Empty, maxLength);

            SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
            SizeFlagsVertical = SizeFlags.ShrinkCenter;
            MouseFilter = MouseFilterEnum.Ignore;

            var edit = new TextEdit
            {
                Text = _lastCommitted,
                PlaceholderText = placeholder ?? string.Empty,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                WrapMode = TextEdit.LineWrappingMode.Boundary,
                ScrollFitContentHeight = false,
                CaretBlink = true,
            };
            edit.TextChanged += () =>
            {
                if (_suppressCallbacks)
                    return;
                Commit(edit.Text);
            };
            edit.FocusExited += () => Commit(edit.Text);
            AddChild(edit);
            Editor = edit;
            RitsuShellThemeBinding.Attach(this, ApplyTheme, applyImmediately: true);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates an uninitialized control for Godot scene instantiation.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建供 Godot 场景实例化使用的未初始化控件。
        ///     </para>
        /// </summary>
        public ModSettingsStringMultilineControl()
        {
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the inner <see cref="TextEdit" />, or <see langword="null" /> after parameterless construction.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取内部 <see cref="TextEdit" />；通过无参构造函数创建后为 <see langword="null" />。
        ///     </para>
        /// </summary>
        public TextEdit? Editor { get; private set; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Updates the displayed and committed value, clamping to the configured maximum length, without invoking
        ///         the change callback or recreating the control.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         更新显示值和已提交值（按配置的最大长度截断），不调用变更回调，也不重新创建控件。
        ///     </para>
        /// </summary>
        /// <param name="value">
        ///     <para xml:lang="en">
        ///         Value to display. <see langword="null" /> is treated as an empty string.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         要显示的值；<see langword="null" /> 按空字符串处理。
        ///     </para>
        /// </param>
        public void SetValue(string? value)
        {
            if (Editor == null)
                return;

            var v = ModSettingsStringEditorShared.ClampToMaxLength(value ?? string.Empty, _maxLength);
            if (v == _lastCommitted && Editor.Text == v)
                return;

            _suppressCallbacks = true;
            try
            {
                Editor.Text = v;
                _lastCommitted = v;
            }
            finally
            {
                _suppressCallbacks = false;
            }
        }

        private void ApplyTheme(RitsuShellTheme theme)
        {
            ModSettingsUiControlTheming.ApplyThemeDefaultMinSize(
                this,
                ref _lastThemeMinSize,
                ref _hasThemeMinSize,
                RitsuShellThemeLayoutResolver.ResolveMinSize(theme,
                    "components.stringEntry.layout.multiline.minSize",
                    new(theme.Metric.StringEntry.MinWidth, theme.Metric.StringEntry.MultilineMinHeight)));
            if (Editor != null && IsInstanceValid(Editor))
                ModSettingsStringEditorShared.ApplyStringTextEditTheme(Editor, theme);
        }

        private void Commit(string? text)
        {
            if (_suppressCallbacks || Editor == null)
                return;

            var raw = text ?? string.Empty;
            var t = ModSettingsStringEditorShared.ClampToMaxLength(raw, _maxLength);
            if (t != raw)
            {
                var caretLine = Editor.GetCaretLine();
                var caretColumn = Editor.GetCaretColumn();
                _suppressCallbacks = true;
                try
                {
                    Editor.Text = t;
                    var maxLine = Math.Max(0, Editor.GetLineCount() - 1);
                    var clampedLine = Math.Clamp(caretLine, 0, maxLine);
                    var clampedCol = Math.Clamp(caretColumn, 0, Editor.GetLine(clampedLine).Length);
                    Editor.SetCaretLine(clampedLine);
                    Editor.SetCaretColumn(clampedCol);
                }
                finally
                {
                    _suppressCallbacks = false;
                }
            }

            if (t == _lastCommitted)
                return;

            _onChanged?.Invoke(t);
            _lastCommitted = t;
        }
    }
}

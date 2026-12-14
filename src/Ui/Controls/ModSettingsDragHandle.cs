using System.Globalization;
using Godot;
using Godot.Collections;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using STS2RitsuLib.Compat;
using STS2RitsuLib.Ui.Shell;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Settings
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         A themed drag handle with a one-based row label. Drag data belongs to the caller's
    ///         drag-and-drop protocol. Use on the Godot main thread.
    ///     </para>
    ///     <para xml:lang="zh-CN">显示从 1 开始的行号的主题拖拽手柄。拖拽数据由调用方的拖放协议定义。请在 Godot 主线程使用。</para>
    /// </summary>
    public sealed partial class ModSettingsDragHandle : Button
    {
        private readonly Func<Dictionary>? _dragDataProvider;
        private readonly Func<int>? _rowIndexZeroBased;
        private VBoxContainer? _content;
        private Label? _gripLabel;
        private bool _hasThemeMinSize;
        private Label? _hintLabel;
        private NControllerManager? _hookedControllerManagerDrag;
        private Label? _indexNumberLabel;
        private Vector2 _lastThemeMinSize;

        /// <summary>
        ///     <para xml:lang="en">Creates and configures a drag handle on the Godot main thread.</para>
        ///     <para xml:lang="zh-CN">在 Godot 主线程创建并配置拖拽手柄。</para>
        /// </summary>
        /// <param name="rowIndexZeroBased">
        ///     <para xml:lang="en">
        ///         Callback returning the current non-negative zero-based row index; invoked during construction and on
        ///         <see cref="RefreshIndexDisplay" />, with exceptions propagating.
        ///     </para>
        ///     <para xml:lang="zh-CN">返回当前从 0 开始的非负行号的回调；在构造期间和调用 <see cref="RefreshIndexDisplay" /> 时执行，其抛出的异常会继续向上传播。</para>
        /// </param>
        /// <param name="dragDataProvider">
        ///     <para xml:lang="en">
        ///         Callback returning drag data understood by the drop target; invoked when dragging starts, with
        ///         exceptions propagating.
        ///     </para>
        ///     <para xml:lang="zh-CN">返回放置目标可识别的拖拽数据的回调；在开始拖拽时调用，其抛出的异常会继续向上传播。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="rowIndexZeroBased" /> or <paramref name="dragDataProvider" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="rowIndexZeroBased" /> 或 <paramref name="dragDataProvider" /> 为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en"><paramref name="rowIndexZeroBased" /> returns a negative index.</para>
        ///     <para xml:lang="zh-CN"><paramref name="rowIndexZeroBased" /> 返回了负数索引。</para>
        /// </exception>
        public ModSettingsDragHandle(Func<int> rowIndexZeroBased, Func<Dictionary> dragDataProvider)
        {
            ArgumentNullException.ThrowIfNull(rowIndexZeroBased);
            ArgumentNullException.ThrowIfNull(dragDataProvider);
            _rowIndexZeroBased = rowIndexZeroBased;
            _dragDataProvider = dragDataProvider;

            FocusMode = FocusModeEnum.All;
            MouseFilter = MouseFilterEnum.Stop;
            Flat = false;
            SizeFlagsVertical = SizeFlags.ExpandFill;
            MouseDefaultCursorShape = CursorShape.Drag;

            var content = new VBoxContainer
            {
                AnchorRight = 1f,
                AnchorBottom = 1f,
                MouseFilter = MouseFilterEnum.Ignore,
                Alignment = BoxContainer.AlignmentMode.Center,
            };
            AddChild(content);
            _content = content;

            var number = new Label
            {
                Text = FormatDragIndexLabel(_rowIndexZeroBased()),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            content.AddChild(number);
            _indexNumberLabel = number;

            var grip = new Label
            {
                Text = "::::",
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            content.AddChild(grip);
            _gripLabel = grip;

            var hint = new Label
            {
                Text = RitsuModuleLocalization.Get("list.dragShort", "Drag"),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            content.AddChild(hint);
            _hintLabel = hint;

            RitsuShellThemeBinding.Attach(this, ApplyTheme, applyImmediately: true);
        }

        /// <summary>
        ///     <para xml:lang="en">Initializes an unconfigured drag handle for Godot scene deserialization.</para>
        ///     <para xml:lang="zh-CN">为 Godot 场景反序列化初始化尚未配置的拖拽手柄。</para>
        /// </summary>
        public ModSettingsDragHandle()
        {
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Refreshes the displayed one-based row number by invoking the index callback. Callback exceptions
        ///         propagate.
        ///     </para>
        ///     <para xml:lang="zh-CN">调用行号回调刷新显示的从 1 开始的行号；回调抛出的异常会继续向上传播。</para>
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en">The row-index callback returns a negative index.</para>
        ///     <para xml:lang="zh-CN">行号回调返回了负数索引。</para>
        /// </exception>
        public void RefreshIndexDisplay()
        {
            if (_indexNumberLabel != null && _rowIndexZeroBased != null)
                _indexNumberLabel.Text = FormatDragIndexLabel(_rowIndexZeroBased());
        }

        private static string FormatDragIndexLabel(int zeroBasedRowIndex)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(zeroBasedRowIndex);
            return ((long)zeroBasedRowIndex + 1).ToString(CultureInfo.CurrentCulture);
        }

        /// <inheritdoc />
        public override void _EnterTree()
        {
            base._EnterTree();
            _hookedControllerManagerDrag = NControllerManager.Instance;
            if (_hookedControllerManagerDrag != null)
            {
                _hookedControllerManagerDrag.ControllerDetected += ApplyDragHandleMousePolicy;
                _hookedControllerManagerDrag.MouseDetected += ApplyDragHandleMousePolicy;
            }

            ApplyDragHandleMousePolicy();
        }

        /// <inheritdoc />
        public override void _ExitTree()
        {
            if (_hookedControllerManagerDrag != null)
            {
                _hookedControllerManagerDrag.ControllerDetected -= ApplyDragHandleMousePolicy;
                _hookedControllerManagerDrag.MouseDetected -= ApplyDragHandleMousePolicy;
                _hookedControllerManagerDrag = null;
            }

            base._ExitTree();
        }

        /// <inheritdoc />
        public override void _Ready()
        {
            ApplyDragHandleMousePolicy();
            base._Ready();
        }

        private void ApplyDragHandleMousePolicy()
        {
            var blockMouse = Sts2InputCompat.IsUsingDirectionalNavigation;
            MouseFilter = blockMouse ? MouseFilterEnum.Ignore : MouseFilterEnum.Stop;
            FocusMode = FocusModeEnum.All;
        }

        /// <inheritdoc />
        public override Variant _GetDragData(Vector2 atPosition)
        {
            if (Sts2InputCompat.IsUsingDirectionalNavigation)
                return default;

            if (_dragDataProvider == null)
                return default;

            var preview = new PanelContainer
            {
                CustomMinimumSize = new(48f, RitsuShellTheme.Current.Metric.Entry.ValueMinHeight),
                MouseFilter = MouseFilterEnum.Ignore,
            };
            preview.AddThemeStyleboxOverride("panel", RitsuShellChromeStyles.CreateListItemCardStyle(true));
            SetDragPreview(preview);
            return Variant.From(_dragDataProvider());
        }

        private void ApplyTheme(RitsuShellTheme theme)
        {
            ModSettingsUiControlTheming.ApplyThemeDefaultMinSize(
                this,
                ref _lastThemeMinSize,
                ref _hasThemeMinSize,
                RitsuShellThemeLayoutResolver.ResolveMinSize(theme,
                    "components.dragHandle.layout.minSize",
                    new(52f, 0f)));
            BeginBulkThemeOverride();
            try
            {
                AddThemeStyleboxOverride("normal", CreateRailStyle(theme, false));
                AddThemeStyleboxOverride("hover", CreateRailStyle(theme, true));
                AddThemeStyleboxOverride("pressed", CreateRailStyle(theme, true));
                AddThemeStyleboxOverride("focus",
                    RitsuShellChromeStyles.CreateFocusRingOverlayStyle(theme, theme.State.ControlRadius));
                AddThemeStyleboxOverride("disabled", ModSettingsUiControlTheming.GetDisabledSurfaceStyle(theme));
            }
            finally
            {
                EndBulkThemeOverride();
            }

            _content?.AddThemeConstantOverride("separation",
                RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.dragHandle.layout.contentSeparation", 3));

            if (_indexNumberLabel != null)
            {
                _indexNumberLabel.BeginBulkThemeOverride();
                try
                {
                    _indexNumberLabel.AddThemeFontOverride("font", theme.Font.BodyBold);
                    _indexNumberLabel.AddThemeFontSizeOverride("font_size", theme.Metric.FontSize.ValueLabel);
                    _indexNumberLabel.AddThemeColorOverride("font_color", theme.Text.Number);
                }
                finally
                {
                    _indexNumberLabel.EndBulkThemeOverride();
                }
            }

            if (_gripLabel != null)
            {
                _gripLabel.BeginBulkThemeOverride();
                try
                {
                    _gripLabel.AddThemeFontOverride("font", theme.Font.BodyBold);
                    _gripLabel.AddThemeFontSizeOverride("font_size", theme.Metric.FontSize.Grip);
                    _gripLabel.AddThemeColorOverride("font_color", theme.Text.Grip);
                }
                finally
                {
                    _gripLabel.EndBulkThemeOverride();
                }
            }

            if (_hintLabel == null)
                return;

            _hintLabel.BeginBulkThemeOverride();
            try
            {
                _hintLabel.AddThemeFontOverride("font", theme.Font.Body);
                _hintLabel.AddThemeFontSizeOverride("font_size", theme.Metric.FontSize.HintSmall);
                _hintLabel.AddThemeColorOverride("font_color", theme.Text.Hint);
            }
            finally
            {
                _hintLabel.EndBulkThemeOverride();
            }
        }

        private static StyleBoxFlat CreateRailStyle(RitsuShellTheme theme, bool highlighted)
        {
            return RitsuShellStyleCache.GetOrBuild(theme,
                highlighted ? "settings.dragHandle.highlighted" : "settings.dragHandle",
                t => BuildRailStyle(t, highlighted));
        }

        private static StyleBoxFlat BuildRailStyle(RitsuShellTheme theme, bool highlighted)
        {
            var border =
                RitsuShellThemeLayoutResolver.ResolveEdges(theme, "components.dragHandle.layout.borderWidth", 0);
            border = new(
                RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.dragHandle.layout.borderWidth.left", 0),
                RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.dragHandle.layout.borderWidth.top", 0),
                RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.dragHandle.layout.borderWidth.right",
                    border.Right == 0 ? 1 : border.Right),
                RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.dragHandle.layout.borderWidth.bottom", 0));
            var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(
                theme,
                "components.dragHandle.layout.cornerRadius",
                theme.State.ControlRadius);
            var padding =
                RitsuShellThemeLayoutResolver.ResolveEdges(theme, "components.dragHandle.layout.padding", 6, 8);
            return new()
            {
                BgColor = highlighted
                    ? theme.Component.DragHandle.Selected.Bg
                    : theme.Component.DragHandle.Default.Bg,
                BorderColor = highlighted
                    ? theme.Component.DragHandle.Selected.Border
                    : theme.Component.DragHandle.Default.Border,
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
                ContentMarginRight = padding.Right,
                ContentMarginBottom = padding.Bottom,
            };
        }
    }
}

using Godot;
using MegaCrit.Sts2.Core.ControllerInput;
using STS2RitsuLib.Compat;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Ui.Shell
{
    /// <summary>
    ///     <para xml:lang="en">Configures presentation and dismissal behavior for a public <see cref="RitsuModalDialog" />.</para>
    ///     <para xml:lang="zh-CN">配置公开 <see cref="RitsuModalDialog" /> 的显示样式与关闭行为。</para>
    /// </summary>
    public sealed class RitsuModalOptions
    {
        /// <summary>
        ///     <para xml:lang="en">Dialog title text displayed at the top of the modal; hidden when blank.</para>
        ///     <para xml:lang="zh-CN">显示在对话框顶部的标题文本；为空或空白时隐藏。</para>
        /// </summary>
        public string Title { get; init; } = "";

        /// <summary>
        ///     <para xml:lang="en">
        ///         Optional body text displayed beneath the title; hidden when <see langword="null" /> or whitespace.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         显示在标题下方的可选正文文本；为 <see langword="null" /> 或空白时隐藏。
        ///     </para>
        /// </summary>
        public string? Body { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Minimum content area width and height in pixels. Defaults to 420×0.</para>
        ///     <para xml:lang="zh-CN">内容区域的最小宽度与高度（像素），默认为 420×0。</para>
        /// </summary>
        public Vector2 MinimumContentSize { get; init; } = new(420f, 0f);

        /// <summary>
        ///     <para xml:lang="en">
        ///         Whether pressing Escape or a cancel action dismisses the dialog. Defaults to <see langword="true" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         按下 Escape 或取消操作时是否关闭对话框，默认为 <see langword="true" />。
        ///     </para>
        /// </summary>
        public bool DismissOnEscape { get; init; } = true;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Whether clicking the dim backdrop outside the dialog card dismisses the dialog. Defaults to
        ///         <see langword="true" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         点击对话框外部半透明遮罩时是否关闭对话框，默认为 <see langword="true" />。
        ///     </para>
        /// </summary>
        public bool DismissOnBackdropClick { get; init; } = true;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Optional module <see cref="RitsuShellThemeScope" /> used to style this modal instead of the global
        ///         shell theme.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的模块 <see cref="RitsuShellThemeScope" />，用于替代全局 Shell 主题为此模态框着色。
        ///     </para>
        /// </summary>
        public RitsuShellThemeScope? ThemeScope { get; init; }
    }

    /// <summary>
    ///     <para xml:lang="en">Handle representing an active modal dialog opened through <see cref="RitsuModalHost" />.</para>
    ///     <para xml:lang="zh-CN">表示通过 <see cref="RitsuModalHost" /> 打开的活动模态对话框句柄。</para>
    /// </summary>
    public sealed class RitsuModalDialog
    {
        private readonly Action _closeAction;
        private readonly Action<IReadOnlyList<Control>> _wireFocusAction;

        internal RitsuModalDialog(
            CanvasLayer layer,
            VBoxContainer contentHost,
            Action closeAction,
            Action<IReadOnlyList<Control>> wireFocusAction)
        {
            Layer = layer;
            ContentHost = contentHost;
            _closeAction = closeAction;
            _wireFocusAction = wireFocusAction;
        }

        /// <summary>
        ///     <para xml:lang="en">Hosting <see cref="CanvasLayer" /> for this modal dialog.</para>
        ///     <para xml:lang="zh-CN">承载该模态对话框的 <see cref="CanvasLayer" />。</para>
        /// </summary>
        public CanvasLayer Layer { get; }

        /// <summary>
        ///     <para xml:lang="en">Vertical container where custom dialog controls are mounted.</para>
        ///     <para xml:lang="zh-CN">用于挂载自定义对话框控件的垂直容器。</para>
        /// </summary>
        public VBoxContainer ContentHost { get; }

        /// <summary>
        ///     <para xml:lang="en">Configures keyboard/controller focus trapping across <paramref name="controls" />.</para>
        ///     <para xml:lang="zh-CN">在 <paramref name="controls" /> 之间配置键盘与手柄焦点循环限制。</para>
        /// </summary>
        /// <param name="controls">
        ///     <para xml:lang="en">Ordered list of focusable controls cycled by Tab and Shift+Tab inside the modal.</para>
        ///     <para xml:lang="zh-CN">模态框内按 Tab 与 Shift+Tab 顺序循环切换的可聚焦控件列表。</para>
        /// </param>
        public void WireFocusOrder(IReadOnlyList<Control> controls)
        {
            ArgumentNullException.ThrowIfNull(controls);
            _wireFocusAction(controls);
        }

        /// <summary>
        ///     <para xml:lang="en">Closes this modal dialog and restores previous focus.</para>
        ///     <para xml:lang="zh-CN">关闭此模态对话框并恢复先前焦点。</para>
        /// </summary>
        public void Close()
        {
            _closeAction();
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Public modal dialog host providing confirmation, notice, and custom themed modal dialogs with
    ///         nested layer stacking (capped at <see cref="RitsuUiLayer.MaxModal" />), focus trapping, and
    ///         <see cref="RitsuBlockingOverlayRegistry" /> integration.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         公开的模态对话框宿主，提供确认框、提示框与自定义主题模态框，支持嵌套层级叠加（上限为
    ///         <see cref="RitsuUiLayer.MaxModal" />）、焦点捕获以及 <see cref="RitsuBlockingOverlayRegistry" /> 集成。
    ///     </para>
    /// </summary>
    public static partial class RitsuModalHost
    {
        private static readonly Dictionary<ulong, List<ModalRecord>> StacksByViewport = [];

        /// <summary>
        ///     <para xml:lang="en">Returns whether any public modal dialog is currently open in <paramref name="viewport" />.</para>
        ///     <para xml:lang="zh-CN">返回 <paramref name="viewport" /> 中当前是否存在已打开的公开模态对话框。</para>
        /// </summary>
        /// <param name="viewport">
        ///     <para xml:lang="en">Viewport to inspect, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">要检查的视口，可为 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="viewport" /> is valid and currently hosts at least one open
        ///         <see cref="RitsuModalDialog" />; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若 <paramref name="viewport" /> 有效且当前至少打开了一个 <see cref="RitsuModalDialog" />，则返回
        ///         <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool HasActiveModal(Viewport? viewport)
        {
            if (viewport == null || !GodotObject.IsInstanceValid(viewport))
                return false;

            var id = viewport.GetInstanceId();
            if (!StacksByViewport.TryGetValue(id, out var stack))
                return false;

            PruneStack(id, stack);
            return stack.Count > 0;
        }

        /// <summary>
        ///     <para xml:lang="en">Opens a themed confirmation modal with Confirm and Cancel actions.</para>
        ///     <para xml:lang="zh-CN">打开一个带确认与取消操作的主题确认对话框。</para>
        /// </summary>
        /// <param name="attachParent">
        ///     <para xml:lang="en">Scene-tree node under which the modal <see cref="CanvasLayer" /> is attached.</para>
        ///     <para xml:lang="zh-CN">用于挂载模态 <see cref="CanvasLayer" /> 的场景树父节点。</para>
        /// </param>
        /// <param name="title">
        ///     <para xml:lang="en">Dialog title text.</para>
        ///     <para xml:lang="zh-CN">对话框标题文本。</para>
        /// </param>
        /// <param name="message">
        ///     <para xml:lang="en">Body message describing the action to confirm.</para>
        ///     <para xml:lang="zh-CN">说明待确认操作的正文消息。</para>
        /// </param>
        /// <param name="onConfirm">
        ///     <para xml:lang="en">Callback invoked after the user confirms and the dialog closes.</para>
        ///     <para xml:lang="zh-CN">用户点击确认并关闭对话框后调用的回调。</para>
        /// </param>
        /// <param name="onCancel">
        ///     <para xml:lang="en">Optional callback invoked when canceled via the Cancel button, Escape, or backdrop click.</para>
        ///     <para xml:lang="zh-CN">用户通过取消按钮、Escape 或点击遮罩取消时调用的可选回调。</para>
        /// </param>
        /// <param name="confirmText">
        ///     <para xml:lang="en">Optional label for the confirm button; defaults to <c>"Confirm"</c>.</para>
        ///     <para xml:lang="zh-CN">确认按钮的可选文本；默认使用 <c>"Confirm"</c>。</para>
        /// </param>
        /// <param name="cancelText">
        ///     <para xml:lang="en">Optional label for the cancel button; defaults to <c>"Cancel"</c>.</para>
        ///     <para xml:lang="zh-CN">取消按钮的可选文本；默认使用 <c>"Cancel"</c>。</para>
        /// </param>
        /// <param name="destructive">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, styles the confirm button with <see cref="ModSettingsButtonTone.Danger" />;
        ///         otherwise uses <see cref="ModSettingsButtonTone.Accent" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时以 <see cref="ModSettingsButtonTone.Danger" /> 样式渲染确认按钮；
        ///         否则使用 <see cref="ModSettingsButtonTone.Accent" />。
        ///     </para>
        /// </param>
        /// <param name="themeScope">
        ///     <para xml:lang="en">Optional module theme scope; <see langword="null" /> uses the global shell theme.</para>
        ///     <para xml:lang="zh-CN">可选的模块主题作用域；为 <see langword="null" /> 时使用全局 Shell 主题。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Handle representing the newly opened <see cref="RitsuModalDialog" />.</para>
        ///     <para xml:lang="zh-CN">表示新打开的 <see cref="RitsuModalDialog" /> 的句柄。</para>
        /// </returns>
        public static RitsuModalDialog ShowConfirm(
            Node attachParent,
            string title,
            string message,
            Action onConfirm,
            Action? onCancel = null,
            string? confirmText = null,
            string? cancelText = null,
            bool destructive = false,
            RitsuShellThemeScope? themeScope = null)
        {
            ArgumentNullException.ThrowIfNull(onConfirm);
            return OpenCustom(
                attachParent,
                new()
                {
                    Title = title,
                    Body = message,
                    ThemeScope = themeScope,
                },
                (contentHost, dialog) =>
                {
                    var actions = new HBoxContainer
                    {
                        Alignment = BoxContainer.AlignmentMode.End,
                        SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                    };
                    actions.AddThemeConstantOverride("separation", 10);
                    contentHost.AddChild(actions);

                    var cancelButton = new ModSettingsTextButton(
                        string.IsNullOrWhiteSpace(cancelText) ? "Cancel" : cancelText,
                        ModSettingsButtonTone.Normal,
                        () =>
                        {
                            dialog.Close();
                            onCancel?.Invoke();
                        },
                        themeScope)
                    {
                        CustomMinimumSize = new(112f, 38f),
                    };
                    actions.AddChild(cancelButton);

                    var confirmButton = new ModSettingsTextButton(
                        string.IsNullOrWhiteSpace(confirmText) ? "Confirm" : confirmText,
                        destructive ? ModSettingsButtonTone.Danger : ModSettingsButtonTone.Accent,
                        () =>
                        {
                            dialog.Close();
                            onConfirm();
                        },
                        themeScope)
                    {
                        CustomMinimumSize = new(124f, 38f),
                    };
                    actions.AddChild(confirmButton);
                    dialog.WireFocusOrder([cancelButton, confirmButton]);
                    Callable.From(() =>
                    {
                        if (GodotObject.IsInstanceValid(confirmButton) && confirmButton.IsVisibleInTree())
                            confirmButton.GrabFocus();
                    }).CallDeferred();
                },
                onCancel);
        }

        /// <summary>
        ///     <para xml:lang="en">Opens a themed single-button notice modal.</para>
        ///     <para xml:lang="zh-CN">打开一个单按钮主题提示对话框。</para>
        /// </summary>
        /// <param name="attachParent">
        ///     <para xml:lang="en">Scene-tree node under which the modal <see cref="CanvasLayer" /> is attached.</para>
        ///     <para xml:lang="zh-CN">用于挂载模态 <see cref="CanvasLayer" /> 的场景树父节点。</para>
        /// </param>
        /// <param name="title">
        ///     <para xml:lang="en">Dialog title text.</para>
        ///     <para xml:lang="zh-CN">对话框标题文本。</para>
        /// </param>
        /// <param name="message">
        ///     <para xml:lang="en">Body message presented in the notice.</para>
        ///     <para xml:lang="zh-CN">提示框中展示的正文消息。</para>
        /// </param>
        /// <param name="onDismiss">
        ///     <para xml:lang="en">Optional callback invoked after the notice is dismissed.</para>
        ///     <para xml:lang="zh-CN">提示框关闭后调用的可选回调。</para>
        /// </param>
        /// <param name="dismissText">
        ///     <para xml:lang="en">Optional label for the dismiss button; defaults to <c>"OK"</c>.</para>
        ///     <para xml:lang="zh-CN">关闭按钮的可选文本；默认使用 <c>"OK"</c>。</para>
        /// </param>
        /// <param name="themeScope">
        ///     <para xml:lang="en">Optional module theme scope; <see langword="null" /> uses the global shell theme.</para>
        ///     <para xml:lang="zh-CN">可选的模块主题作用域；为 <see langword="null" /> 时使用全局 Shell 主题。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Handle representing the newly opened <see cref="RitsuModalDialog" />.</para>
        ///     <para xml:lang="zh-CN">表示新打开的 <see cref="RitsuModalDialog" /> 的句柄。</para>
        /// </returns>
        public static RitsuModalDialog ShowNotice(
            Node attachParent,
            string title,
            string message,
            Action? onDismiss = null,
            string? dismissText = null,
            RitsuShellThemeScope? themeScope = null)
        {
            return OpenCustom(
                attachParent,
                new()
                {
                    Title = title,
                    Body = message,
                    ThemeScope = themeScope,
                },
                (contentHost, dialog) =>
                {
                    var actions = new HBoxContainer
                    {
                        Alignment = BoxContainer.AlignmentMode.End,
                        SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                    };
                    contentHost.AddChild(actions);

                    var okButton = new ModSettingsTextButton(
                        string.IsNullOrWhiteSpace(dismissText) ? "OK" : dismissText,
                        ModSettingsButtonTone.Accent,
                        () =>
                        {
                            dialog.Close();
                            onDismiss?.Invoke();
                        },
                        themeScope)
                    {
                        CustomMinimumSize = new(116f, 38f),
                    };
                    actions.AddChild(okButton);
                    dialog.WireFocusOrder([okButton]);
                    Callable.From(() =>
                    {
                        if (GodotObject.IsInstanceValid(okButton) && okButton.IsVisibleInTree())
                            okButton.GrabFocus();
                    }).CallDeferred();
                },
                onDismiss);
        }

        /// <summary>
        ///     <para xml:lang="en">Opens a custom modal dialog and invokes <paramref name="buildContent" /> to populate it.</para>
        ///     <para xml:lang="zh-CN">打开自定义模态对话框，并调用 <paramref name="buildContent" /> 填充内容。</para>
        /// </summary>
        /// <param name="attachParent">
        ///     <para xml:lang="en">
        ///         Scene-tree node inside an active viewport under which the modal <see cref="CanvasLayer" /> is
        ///         attached.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         位于活动视口内、用于挂载模态 <see cref="CanvasLayer" /> 的场景树父节点。
        ///     </para>
        /// </param>
        /// <param name="options">
        ///     <para xml:lang="en">Presentation, dismissal, and theme-scope options for the modal.</para>
        ///     <para xml:lang="zh-CN">控制模态框显示、关闭行为与主题作用域的配置选项。</para>
        /// </param>
        /// <param name="buildContent">
        ///     <para xml:lang="en">
        ///         Builder callback receiving the custom content <see cref="VBoxContainer" /> and the dialog handle.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         用于填充自定义内容的构建回调，接收内容 <see cref="VBoxContainer" /> 与对话框句柄。
        ///     </para>
        /// </param>
        /// <param name="onDismissed">
        ///     <para xml:lang="en">
        ///         Optional callback invoked when the user dismisses the modal via Escape or backdrop click (not when
        ///         closed programmatically via <see cref="RitsuModalDialog.Close" />).
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         用户通过 Escape 或点击遮罩关闭模态框时调用的可选回调（通过 <see cref="RitsuModalDialog.Close" />
        ///         以代码关闭时不会触发）。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Handle representing the newly opened <see cref="RitsuModalDialog" />.</para>
        ///     <para xml:lang="zh-CN">表示新打开的 <see cref="RitsuModalDialog" /> 的句柄。</para>
        /// </returns>
        public static RitsuModalDialog OpenCustom(
            Node attachParent,
            RitsuModalOptions options,
            Action<VBoxContainer, RitsuModalDialog> buildContent,
            Action? onDismissed = null)
        {
            ArgumentNullException.ThrowIfNull(attachParent);
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(buildContent);

            var viewport = attachParent.GetViewport();
            if (viewport == null || !GodotObject.IsInstanceValid(viewport))
                throw new InvalidOperationException("Cannot open a modal without an active viewport.");

            var viewportId = viewport.GetInstanceId();
            if (StacksByViewport.TryGetValue(viewportId, out var existingStack))
                PruneStack(viewportId, existingStack);
            if (!StacksByViewport.TryGetValue(viewportId, out var stack))
            {
                stack = [];
                StacksByViewport[viewportId] = stack;
            }

            var layerIndex = Math.Min(RitsuUiLayer.MaxModal, RitsuUiLayer.Modal + stack.Count);
            var previousFocus = viewport.GuiGetFocusOwner();

            var layer = new ModalHostLayer
            {
                Name = "RitsuModalDialogLayer",
                Layer = layerIndex,
                ProcessMode = Node.ProcessModeEnum.Always,
            };
            attachParent.AddChild(layer);

            var shield = new ModalHostShield(options.DismissOnEscape)
            {
                Name = "RitsuModalShield",
                MouseFilter = Control.MouseFilterEnum.Stop,
            };
            shield.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            layer.AddChild(shield);

            var dim = new ColorRect
            {
                Name = "RitsuModalBackdrop",
                MouseFilter = Control.MouseFilterEnum.Stop,
            };
            dim.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            shield.AddChild(dim);

            var center = new CenterContainer
            {
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            shield.AddChild(center);

            var panel = new PanelContainer
            {
                MouseFilter = Control.MouseFilterEnum.Stop,
            };
            center.AddChild(panel);

            var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            margin.AddThemeConstantOverride("margin_left", 22);
            margin.AddThemeConstantOverride("margin_top", 20);
            margin.AddThemeConstantOverride("margin_right", 22);
            margin.AddThemeConstantOverride("margin_bottom", 20);
            panel.AddChild(margin);

            var bodyStack = new VBoxContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                CustomMinimumSize = options.MinimumContentSize,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            bodyStack.AddThemeConstantOverride("separation", 14);
            margin.AddChild(bodyStack);

            var titleLabel = new Label
            {
                Text = options.Title,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                Visible = !string.IsNullOrWhiteSpace(options.Title),
            };
            bodyStack.AddChild(titleLabel);

            var bodyLabel = new Label
            {
                Text = options.Body ?? "",
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                Visible = !string.IsNullOrWhiteSpace(options.Body),
            };
            ScrollContainer? bodyScroll = null;
            var isLongBody = !string.IsNullOrWhiteSpace(options.Body) &&
                             (options.Body.Length > 360 || options.Body.Count(static c => c == '\n') >= 6);
            if (isLongBody)
            {
                var maxBodyHeight = MathF.Min(320f, MathF.Max(160f, viewport.GetVisibleRect().Size.Y * 0.42f));
                bodyScroll = new()
                {
                    HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                    CustomMinimumSize = new(0f, maxBodyHeight),
                };
                bodyScroll.AddChild(bodyLabel);
                bodyStack.AddChild(bodyScroll);
            }
            else
            {
                bodyStack.AddChild(bodyLabel);
            }

            var customHost = new VBoxContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            customHost.AddThemeConstantOverride("separation", 10);
            bodyStack.AddChild(customHost);

            if (options.ThemeScope != null)
                RitsuShellThemeBinding.Attach(shield, options.ThemeScope, ApplyTheme, applyImmediately: true);
            else
                RitsuShellThemeBinding.Attach(shield, ApplyTheme, applyImmediately: true);

            var record = new ModalRecord(viewportId, viewport, layer, shield, previousFocus);
            stack.Add(record);

            if (options.DismissOnBackdropClick)
                dim.GuiInput += input =>
                {
                    if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                    {
                        CloseAndMaybeNotify(true);
                        viewport.SetInputAsHandled();
                    }
                };

            shield.SetCallbacks(
                () => ReferenceEquals(GetTopRecord(viewportId), record),
                () => CloseAndMaybeNotify(true));
            layer.ExitedExternally = () => CloseRecord(record);

            var dialog = new RitsuModalDialog(
                layer,
                customHost,
                () => CloseAndMaybeNotify(false),
                controls =>
                {
                    record.FocusControls = [.. controls];
                    shield.SetFocusControls(record.FocusControls);
                });
            buildContent(customHost, dialog);
            return dialog;

            void CloseAndMaybeNotify(bool invokeDismiss)
            {
                var wasOpen = CloseRecord(record);
                if (wasOpen && invokeDismiss)
                    onDismissed?.Invoke();
            }

            void ApplyTheme(RitsuShellTheme theme)
            {
                if (!GodotObject.IsInstanceValid(panel))
                    return;
                RitsuShellTooltipTheme.ApplyToTreeRoot(shield, theme);
                dim.Color = theme.Color.ModalBackdrop;
                panel.AddThemeStyleboxOverride("panel",
                    RitsuShellPanelStyles.CreateFramedSurface(theme, theme.Surface.Content,
                        theme.Metric.Radius.Default));
                var panelMargins = RitsuShellThemeLayoutResolver.ResolveEdges(theme,
                    "components.modal.layout.panel.margin", 22, 20);
                margin.AddThemeConstantOverride("margin_left", panelMargins.Left);
                margin.AddThemeConstantOverride("margin_top", panelMargins.Top);
                margin.AddThemeConstantOverride("margin_right", panelMargins.Right);
                margin.AddThemeConstantOverride("margin_bottom", panelMargins.Bottom);
                titleLabel.AddThemeFontOverride("font", theme.Font.BodyBold);
                titleLabel.AddThemeFontSizeOverride("font_size", theme.Metric.FontSize.OverlayTitle);
                titleLabel.AddThemeColorOverride("font_color", theme.Text.RichTitle);
                bodyLabel.AddThemeFontOverride("font", theme.Font.Body);
                bodyLabel.AddThemeFontSizeOverride("font_size", theme.Metric.FontSize.Secondary);
                bodyLabel.AddThemeColorOverride("font_color", theme.Text.RichBody);
                if (bodyScroll != null && GodotObject.IsInstanceValid(bodyScroll))
                    ModSettingsUiControlTheming.ApplySettingsScrollContainerTheme(bodyScroll, theme);
            }
        }

        private static bool CloseRecord(ModalRecord record)
        {
            if (record.Closed)
                return false;
            record.Closed = true;

            if (StacksByViewport.TryGetValue(record.ViewportId, out var stack))
            {
                stack.Remove(record);
                if (stack.Count == 0)
                    StacksByViewport.Remove(record.ViewportId);
            }

            if (GodotObject.IsInstanceValid(record.Layer))
            {
                RitsuBlockingOverlayRegistry.Unregister(record.Layer);
                record.Layer.QueueFree();
            }

            var previousFocus = record.PreviousFocus;
            Callable.From(() =>
            {
                if (previousFocus != null && GodotObject.IsInstanceValid(previousFocus) &&
                    previousFocus.IsInsideTree() && previousFocus.IsVisibleInTree())
                    previousFocus.GrabFocus();
            }).CallDeferred();
            return true;
        }

        private static ModalRecord? GetTopRecord(ulong viewportId)
        {
            if (!StacksByViewport.TryGetValue(viewportId, out var stack))
                return null;

            PruneStack(viewportId, stack);
            return stack.Count > 0 ? stack[^1] : null;
        }

        private static void PruneStack(ulong viewportId, List<ModalRecord> stack)
        {
            for (var i = stack.Count - 1; i >= 0; i--)
                if (stack[i].Closed || !GodotObject.IsInstanceValid(stack[i].Layer))
                    stack.RemoveAt(i);

            if (stack.Count == 0)
                StacksByViewport.Remove(viewportId);
        }

        private sealed class ModalRecord(
            ulong viewportId,
            Viewport viewport,
            ModalHostLayer layer,
            ModalHostShield shield,
            Control? previousFocus)
        {
            public ulong ViewportId { get; } = viewportId;
            public Viewport Viewport { get; } = viewport;
            public ModalHostLayer Layer { get; } = layer;
            public ModalHostShield Shield { get; } = shield;
            public Control? PreviousFocus { get; } = previousFocus;
            public IReadOnlyList<Control>? FocusControls { get; set; }
            public bool Closed { get; set; }
        }

        private sealed partial class ModalHostLayer : CanvasLayer
        {
            public Action? ExitedExternally { get; set; }

            public override void _EnterTree()
            {
                base._EnterTree();
                RitsuBlockingOverlayRegistry.Register(this);
            }

            public override void _ExitTree()
            {
                RitsuBlockingOverlayRegistry.Unregister(this);
                ExitedExternally?.Invoke();
                base._ExitTree();
            }
        }

        private sealed partial class ModalHostShield : Control
        {
            private readonly bool _dismissOnEscape;
            private IReadOnlyList<Control>? _focusControls;
            private Func<bool>? _isTop;
            private Action? _onDismiss;

            public ModalHostShield(bool dismissOnEscape)
            {
                _dismissOnEscape = dismissOnEscape;
            }

            public ModalHostShield()
            {
            }

            public void SetCallbacks(Func<bool> isTop, Action onDismiss)
            {
                _isTop = isTop;
                _onDismiss = onDismiss;
            }

            public void SetFocusControls(IReadOnlyList<Control> controls)
            {
                _focusControls = controls;
            }

            public override void _Ready()
            {
                SetProcessInput(true);
                SetProcessUnhandledInput(true);
            }

            public override void _Input(InputEvent @event)
            {
                if (_isTop?.Invoke() != true)
                    return;

                if (@event is InputEventKey { Pressed: true, Keycode: Key.Tab } tabKey && !tabKey.IsEcho())
                {
                    CycleFocus(tabKey.ShiftPressed ? -1 : 1);
                    GetViewport()?.SetInputAsHandled();
                    return;
                }

                var isCancel = !@event.IsEcho() &&
                               (@event is InputEventKey { Pressed: true, Keycode: Key.Escape } ||
                                @event.IsActionPressed("ui_cancel") ||
                                @event.IsActionPressed(MegaInput.cancel) ||
                                @event.IsActionPressed(MegaInput.pauseAndBack));
                if (isCancel)
                {
                    if (_dismissOnEscape)
                        _onDismiss?.Invoke();
                    GetViewport()?.SetInputAsHandled();
                    return;
                }

                base._Input(@event);
            }

            public override void _UnhandledInput(InputEvent @event)
            {
                if (_isTop?.Invoke() != true)
                    return;

                if (!@event.IsEcho() &&
                    (@event.IsActionPressed("ui_up") ||
                     @event.IsActionPressed("ui_down") ||
                     @event.IsActionPressed("ui_left") ||
                     @event.IsActionPressed("ui_right") ||
                     @event.IsActionPressed(Sts2InputCompat.ConfirmAction)))
                {
                    GetViewport()?.SetInputAsHandled();
                    return;
                }

                base._UnhandledInput(@event);
            }

            private void CycleFocus(int delta)
            {
                if (_focusControls == null || _focusControls.Count == 0)
                    return;

                var live = _focusControls
                    .Where(static c => IsInstanceValid(c) && c.IsVisibleInTree() &&
                                       c.FocusMode != FocusModeEnum.None)
                    .ToList();
                if (live.Count == 0)
                    return;

                var owner = GetViewport()?.GuiGetFocusOwner();
                var index = owner != null ? live.IndexOf(owner) : -1;
                var next = index < 0
                    ? delta > 0 ? 0 : live.Count - 1
                    : (index + delta + live.Count) % live.Count;
                live[next].GrabFocus();
            }
        }
    }
}

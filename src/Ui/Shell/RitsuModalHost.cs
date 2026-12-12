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
        ///     <para xml:lang="en">Gets the dialog title text.</para>
        ///     <para xml:lang="zh-CN">获取对话框标题文本。</para>
        /// </summary>
        public string Title { get; init; } = "";

        /// <summary>
        ///     <para xml:lang="en">Gets the optional body text displayed inside the scrollable area.</para>
        ///     <para xml:lang="zh-CN">获取显示在滚动区域内的可选正文文本。</para>
        /// </summary>
        public string? Body { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Gets the minimum content area width and height.</para>
        ///     <para xml:lang="zh-CN">获取内容区域的最小宽度与高度。</para>
        /// </summary>
        public Vector2 MinimumContentSize { get; init; } = new(420f, 0f);

        /// <summary>
        ///     <para xml:lang="en">Gets whether pressing Escape / Cancel dismisses the dialog.</para>
        ///     <para xml:lang="zh-CN">获取按下 Escape / 取消键时是否关闭对话框。</para>
        /// </summary>
        public bool DismissOnEscape { get; init; } = true;

        /// <summary>
        ///     <para xml:lang="en">Gets whether clicking the dim backdrop outside the card dismisses the dialog.</para>
        ///     <para xml:lang="zh-CN">获取点击对话框外部半透明遮罩时是否关闭对话框。</para>
        /// </summary>
        public bool DismissOnBackdropClick { get; init; } = true;

        /// <summary>
        ///     <para xml:lang="en">Optional module theme scope used to style this modal instead of the global theme.</para>
        ///     <para xml:lang="zh-CN">可选的模块主题作用域，用于替代全局主题为此模态框着色。</para>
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
        ///     <para xml:lang="en">Gets the hosting <see cref="CanvasLayer" />.</para>
        ///     <para xml:lang="zh-CN">获取承载该对话框的 <see cref="CanvasLayer" />。</para>
        /// </summary>
        public CanvasLayer Layer { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the vertical container where dialog controls are mounted.</para>
        ///     <para xml:lang="zh-CN">获取用于挂载对话框内容的垂直容器。</para>
        /// </summary>
        public VBoxContainer ContentHost { get; }

        /// <summary>
        ///     <para xml:lang="en">Configures keyboard/controller focus trapping across <paramref name="controls" />.</para>
        ///     <para xml:lang="zh-CN">在 <paramref name="controls" /> 之间配置键盘与手柄焦点循环限制。</para>
        /// </summary>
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
                        })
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
                        })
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
                        })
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
            bodyStack.AddChild(bodyLabel);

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
                dim.Color = theme.Color.ModalBackdrop;
                panel.AddThemeStyleboxOverride("panel",
                    RitsuShellPanelStyles.CreateFramedSurface(theme.Surface.Content, theme.Metric.Radius.Default));
                titleLabel.AddThemeFontOverride("font", theme.Font.BodyBold);
                titleLabel.AddThemeFontSizeOverride("font_size", 20);
                titleLabel.AddThemeColorOverride("font_color", theme.Text.RichTitle);
                bodyLabel.AddThemeFontOverride("font", theme.Font.Body);
                bodyLabel.AddThemeFontSizeOverride("font_size", theme.Metric.FontSize.Secondary);
                bodyLabel.AddThemeColorOverride("font_color", theme.Text.RichBody);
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

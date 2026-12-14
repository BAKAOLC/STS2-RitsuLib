using Godot;
using MegaCrit.Sts2.Core.ControllerInput;
using STS2RitsuLib.Compat;
using STS2RitsuLib.Ui;
using STS2RitsuLib.Ui.Shell;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Settings
{
    internal static partial class ModSettingsModalHost
    {
        private static readonly Dictionary<ulong, List<ModalEntry>> StacksByViewport = [];

        internal static bool HasActiveModal(Viewport? viewport)
        {
            if (viewport == null || !GodotObject.IsInstanceValid(viewport))
                return false;

            if (!StacksByViewport.TryGetValue(viewport.GetInstanceId(), out var stack))
                return false;

            PruneStack(viewport.GetInstanceId(), stack);
            return stack.Count > 0;
        }

        internal static bool IsFocusInsideTopModal(Viewport? viewport, Control? control)
        {
            if (control == null || viewport == null || !GodotObject.IsInstanceValid(viewport) ||
                !GodotObject.IsInstanceValid(control))
                return false;

            var top = GetTopEntry(viewport.GetInstanceId());
            if (top == null || !GodotObject.IsInstanceValid(top.Layer))
                return false;

            return top.Layer.IsAncestorOf(control);
        }

        internal static ModalPresentation Open(
            Node attachParent,
            string layerName,
            string title,
            string body,
            string layoutPrefix,
            Vector2 defaultContentMinSize,
            int defaultSeparation,
            bool escapeTriggersCancel,
            Action<ModalEntry, bool> onEscapeDismiss)
        {
            ArgumentNullException.ThrowIfNull(attachParent);
            var viewport = attachParent.GetViewport();
            if (viewport == null || !GodotObject.IsInstanceValid(viewport))
                throw new InvalidOperationException("Cannot open a settings modal without an active viewport.");

            var viewportId = viewport.GetInstanceId();
            var existingDepth = StacksByViewport.TryGetValue(viewportId, out var existingStack)
                ? existingStack.Count(static item => !item.Closed && GodotObject.IsInstanceValid(item.Layer))
                : 0;
            var previousFocus = viewport.GuiGetFocusOwner();
            var canvasLayer = new ModalCanvasLayer
            {
                Layer = Math.Min(RitsuUiLayer.MaxModal, RitsuUiLayer.Modal + existingDepth),
                Name = layerName,
            };
            ModalEntry? entry = null;
            var addedToStack = false;
            Action? connectedViewportSized = null;
            CanvasItem? connectedHostCanvas = null;
            Action? connectedHostHidden = null;
            var activeMinContent = defaultContentMinSize;
            var updatingScrollLayout = false;
            var lastScrollHeight = -1f;
            var lastRightGutter = -1;

            try
            {
                attachParent.AddChild(canvasLayer);

                var shield = new ModalShield(escapeTriggersCancel)
                {
                    Name = "ModalShieldRoot",
                };
                canvasLayer.AddChild(shield);

                var dim = new ColorRect
                {
                    Name = "ModalDim",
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

                var rootPanel = new PanelContainer
                {
                    MouseFilter = Control.MouseFilterEnum.Stop,
                };
                center.AddChild(rootPanel);

                var margin = new MarginContainer
                {
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                };
                rootPanel.AddChild(margin);

                var bodyStack = new VBoxContainer
                {
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                };
                margin.AddChild(bodyStack);

                var titleLabel = ModSettingsUiFactory.CreateHeaderLabel(title, 22, HorizontalAlignment.Left, null,
                    RitsuShellTheme.Current.Text.RichTitle);
                titleLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                bodyStack.AddChild(titleLabel);

                var bodyScroll = new ScrollContainer
                {
                    Name = "ModalBodyScroll",
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                    HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                    VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
                    MouseFilter = Control.MouseFilterEnum.Pass,
                };
                ModSettingsUiControlTheming.ApplySettingsScrollContainerTheme(bodyScroll);
                bodyStack.AddChild(bodyScroll);

                var bodyScrollFrame = new MarginContainer
                {
                    Name = "ModalBodyScrollFrame",
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                };
                bodyScroll.AddChild(bodyScrollFrame);

                var scrollContent = new VBoxContainer
                {
                    Name = "ModalBodyScrollContent",
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                };
                bodyScrollFrame.AddChild(scrollContent);

                var bodyLabel = ModSettingsUiFactory.CreateHeaderLabel(
                    string.IsNullOrWhiteSpace(body) ? "\u200b" : body.Trim(),
                    17,
                    HorizontalAlignment.Left,
                    null,
                    RitsuShellTheme.Current.Text.RichBody);
                bodyLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                bodyLabel.FitContent = true;
                bodyLabel.Visible = !string.IsNullOrWhiteSpace(body);
                scrollContent.AddChild(bodyLabel);

                RitsuShellThemeBinding.Attach(shield, ApplyTheme, applyImmediately: true);

                bodyLabel.Resized += RequestScrollLayoutUpdate;
                scrollContent.MinimumSizeChanged += RequestScrollLayoutUpdate;
                var viewportSizedHandler = FitToViewport;
                viewport.SizeChanged += viewportSizedHandler;
                connectedViewportSized = viewportSizedHandler;
                FitToViewport();
                Callable.From(FitToViewport).CallDeferred();

                entry = new(viewportId, viewport, attachParent, canvasLayer, shield, previousFocus,
                    viewportSizedHandler);
                shield.SetCallbacks(
                    () => ReferenceEquals(GetTopEntry(viewportId), entry),
                    isEscapeKey => onEscapeDismiss(entry, isEscapeKey));
                if (attachParent is CanvasItem hostCanvas)
                {
                    var onHostHidden = () => RemoveEntry(entry, false);
                    entry.HostCanvas = hostCanvas;
                    entry.HostHiddenHandler = onHostHidden;
                    hostCanvas.Hidden += onHostHidden;
                    connectedHostCanvas = hostCanvas;
                    connectedHostHidden = onHostHidden;
                }

                if (!StacksByViewport.TryGetValue(viewportId, out var stack))
                {
                    stack = [];
                    StacksByViewport[viewportId] = stack;
                }

                stack.Add(entry);
                addedToStack = true;
                canvasLayer.ClosedExternally = () => RemoveEntry(entry, false);
                return new(entry, bodyStack, bodyScroll, scrollContent, RequestScrollLayoutUpdate);

                void ApplyTheme(RitsuShellTheme theme)
                {
                    dim.Color = theme.Color.ModalBackdrop;
                    rootPanel.AddThemeStyleboxOverride("panel", ModSettingsUiFactory.CreateSurfaceStyle());
                    ModSettingsUiControlTheming.ApplySettingsScrollContainerTheme(bodyScroll);
                    var margins = RitsuShellThemeLayoutResolver.ResolveEdges(theme,
                        $"{layoutPrefix}.margin", 22);
                    margins = new(
                        RitsuShellThemeLayoutResolver.ResolveInt(theme, $"{layoutPrefix}.margin.left", margins.Left),
                        RitsuShellThemeLayoutResolver.ResolveInt(theme, $"{layoutPrefix}.margin.top", 20),
                        RitsuShellThemeLayoutResolver.ResolveInt(theme, $"{layoutPrefix}.margin.right", margins.Right),
                        RitsuShellThemeLayoutResolver.ResolveInt(theme, $"{layoutPrefix}.margin.bottom", 20));
                    margin.AddThemeConstantOverride("margin_left", margins.Left);
                    margin.AddThemeConstantOverride("margin_top", margins.Top);
                    margin.AddThemeConstantOverride("margin_right", margins.Right);
                    margin.AddThemeConstantOverride("margin_bottom", margins.Bottom);

                    activeMinContent = RitsuShellThemeLayoutResolver.ResolveMinSize(theme,
                        $"{layoutPrefix}.contentMinSize", defaultContentMinSize);
                    var minPanel = RitsuShellThemeLayoutResolver.ResolveMinSize(theme,
                        $"{layoutPrefix}.minSize", Vector2.Zero);
                    bodyStack.CustomMinimumSize = activeMinContent;
                    if (minPanel.X > 0f || minPanel.Y > 0f)
                        rootPanel.CustomMinimumSize = minPanel;
                    var separation = RitsuShellThemeLayoutResolver.ResolveInt(theme, $"{layoutPrefix}.separation",
                        defaultSeparation);
                    bodyStack.AddThemeConstantOverride("separation", separation);
                    scrollContent.AddThemeConstantOverride("separation", Math.Max(8, separation - 2));

                    titleLabel.AddThemeColorOverride("default_color", theme.Text.RichTitle);
                    bodyLabel.AddThemeColorOverride("default_color", theme.Text.RichBody);
                    RequestScrollLayoutUpdate();
                }

                void FitToViewport()
                {
                    if (!GodotObject.IsInstanceValid(shield) || !GodotObject.IsInstanceValid(viewport))
                        return;
                    var size = viewport.GetVisibleRect().Size;
                    shield.Position = Vector2.Zero;
                    shield.Size = size;
                    UpdateScrollLayout();
                }

                void RequestScrollLayoutUpdate()
                {
                    if (updatingScrollLayout || !GodotObject.IsInstanceValid(bodyScroll))
                        return;
                    Callable.From(UpdateScrollLayout).CallDeferred();
                }

                void UpdateScrollLayout()
                {
                    if (updatingScrollLayout ||
                        !GodotObject.IsInstanceValid(viewport) ||
                        !GodotObject.IsInstanceValid(bodyStack) ||
                        !GodotObject.IsInstanceValid(bodyScroll) ||
                        !GodotObject.IsInstanceValid(bodyScrollFrame) ||
                        !GodotObject.IsInstanceValid(scrollContent))
                        return;

                    updatingScrollLayout = true;
                    try
                    {
                        var viewportSize = viewport.GetVisibleRect().Size;
                        var maxContentWidth = MathF.Max(320f, viewportSize.X - 120f);
                        var clampedWidth = activeMinContent.X > 0f
                            ? MathF.Min(activeMinContent.X, maxContentWidth)
                            : 0f;
                        if (MathF.Abs(bodyStack.CustomMinimumSize.X - clampedWidth) > 0.5f ||
                            MathF.Abs(bodyStack.CustomMinimumSize.Y - activeMinContent.Y) > 0.5f)
                            bodyStack.CustomMinimumSize = new(clampedWidth, activeMinContent.Y);

                        var hasVisibleContent = scrollContent.GetChildren()
                            .OfType<Control>()
                            .Any(static child => child.Visible);
                        bodyScroll.Visible = hasVisibleContent;
                        if (!hasVisibleContent)
                            return;

                        var reservedHeight = MathF.Max(220f,
                            titleLabel.GetCombinedMinimumSize().Y + 180f);
                        var maxScrollHeight = MathF.Max(140f,
                            MathF.Min(viewportSize.Y - reservedHeight, viewportSize.Y * 0.64f));

                        var contentHeight = scrollContent.GetCombinedMinimumSize().Y;
                        if (bodyLabel.Visible)
                        {
                            var richHeight = MathF.Max(bodyLabel.GetContentHeight(),
                                bodyLabel.GetCombinedMinimumSize().Y);
                            contentHeight = MathF.Max(contentHeight, richHeight);
                        }

                        var desiredHeight = contentHeight + 4f;
                        var targetHeight = MathF.Min(desiredHeight, maxScrollHeight);
                        var needsScroll = desiredHeight > maxScrollHeight + 1f;
                        var rightGutter = needsScroll
                            ? ModSettingsUiControlTheming.ResolveSettingsScrollContentRightGutter(bodyScroll)
                            : 0;

                        if (rightGutter != lastRightGutter)
                        {
                            lastRightGutter = rightGutter;
                            bodyScrollFrame.AddThemeConstantOverride("margin_right", rightGutter);
                        }

                        if (MathF.Abs(targetHeight - lastScrollHeight) > 1f)
                        {
                            lastScrollHeight = targetHeight;
                            bodyScroll.CustomMinimumSize = new(0f, targetHeight);
                        }
                    }
                    finally
                    {
                        updatingScrollLayout = false;
                    }
                }
            }
            catch
            {
                if (addedToStack && entry != null)
                {
                    RemoveEntry(entry, true);
                }
                else
                {
                    if (connectedViewportSized != null && GodotObject.IsInstanceValid(viewport))
                        viewport.SizeChanged -= connectedViewportSized;
                    if (connectedHostCanvas != null && connectedHostHidden != null &&
                        GodotObject.IsInstanceValid(connectedHostCanvas))
                        connectedHostCanvas.Hidden -= connectedHostHidden;
                    if (GodotObject.IsInstanceValid(canvasLayer))
                    {
                        RitsuBlockingOverlayRegistry.Unregister(canvasLayer);
                        canvasLayer.GetParent()?.RemoveChild(canvasLayer);
                        canvasLayer.QueueFree();
                    }

                    if (previousFocus != null && GodotObject.IsInstanceValid(previousFocus) &&
                        previousFocus.IsInsideTree() && previousFocus.IsVisibleInTree())
                        previousFocus.GrabFocus();
                }

                throw;
            }
        }

        internal static void WireFocusTrap(ModalEntry entry, IReadOnlyList<Control> controls, bool vertical)
        {
            if (controls.Count == 0)
                return;

            entry.FocusControls = [.. controls];
            entry.Shield.SetFocusControls(entry.FocusControls);

            for (var i = 0; i < controls.Count; i++)
            {
                var current = controls[i];
                var selfPath = current.GetPath();
                var prevPath = controls[Math.Max(0, i - 1)].GetPath();
                var nextPath = controls[Math.Min(controls.Count - 1, i + 1)].GetPath();
                var cyclePrevPath = controls[(i - 1 + controls.Count) % controls.Count].GetPath();
                var cycleNextPath = controls[(i + 1) % controls.Count].GetPath();
                current.FocusPrevious = cyclePrevPath;
                current.FocusNext = cycleNextPath;
                if (vertical)
                {
                    current.FocusNeighborLeft = selfPath;
                    current.FocusNeighborRight = selfPath;
                    current.FocusNeighborTop = prevPath;
                    current.FocusNeighborBottom = nextPath;
                }
                else
                {
                    current.FocusNeighborLeft = prevPath;
                    current.FocusNeighborRight = nextPath;
                    current.FocusNeighborTop = selfPath;
                    current.FocusNeighborBottom = selfPath;
                }
            }
        }

        internal static void FocusDeferred(Control? target)
        {
            if (target == null)
                return;

            Callable.From(() =>
            {
                if (GodotObject.IsInstanceValid(target) && target.IsVisibleInTree())
                    target.GrabFocus();
            }).CallDeferred();
        }

        internal static void CloseModalsForHost(Node host)
        {
            ArgumentNullException.ThrowIfNull(host);
            if (StacksByViewport.Count == 0)
                return;

            List<ModalEntry>? owned = null;
            foreach (var stack in StacksByViewport.Values)
                for (var i = stack.Count - 1; i >= 0; i--)
                {
                    var entry = stack[i];
                    if (entry.Closed || !GodotObject.IsInstanceValid(entry.AttachParent))
                        continue;
                    if (!ReferenceEquals(entry.AttachParent, host) && !host.IsAncestorOf(entry.AttachParent))
                        continue;
                    owned ??= [];
                    owned.Add(entry);
                }

            if (owned == null)
                return;

            foreach (var entry in owned)
                RemoveEntry(entry, false);
        }

        internal static void Close(ModalEntry entry)
        {
            RemoveEntry(entry, true);
        }

        private static void RemoveEntry(ModalEntry entry, bool restoreFocus)
        {
            if (entry.Closed)
                return;
            entry.Closed = true;

            if (GodotObject.IsInstanceValid(entry.Viewport))
                entry.Viewport.SizeChanged -= entry.ViewportSizedHandler;
            if (entry is { HostCanvas: not null, HostHiddenHandler: not null } &&
                GodotObject.IsInstanceValid(entry.HostCanvas))
                entry.HostCanvas.Hidden -= entry.HostHiddenHandler;
            entry.HostCanvas = null;
            entry.HostHiddenHandler = null;

            var wasTop = false;
            if (StacksByViewport.TryGetValue(entry.ViewportId, out var stack))
            {
                var index = stack.IndexOf(entry);
                if (index >= 0)
                {
                    wasTop = index == stack.Count - 1;
                    if (!wasTop && index + 1 < stack.Count)
                    {
                        var above = stack[index + 1];
                        if (above.PreviousFocus != null && GodotObject.IsInstanceValid(entry.Layer) &&
                            GodotObject.IsInstanceValid(above.PreviousFocus) &&
                            entry.Layer.IsAncestorOf(above.PreviousFocus))
                            above.PreviousFocus = entry.PreviousFocus;
                    }

                    stack.RemoveAt(index);
                }

                if (stack.Count == 0)
                    StacksByViewport.Remove(entry.ViewportId);
            }

            if (GodotObject.IsInstanceValid(entry.Layer))
            {
                RitsuBlockingOverlayRegistry.Unregister(entry.Layer);
                entry.Layer.QueueFree();
            }

            if (!restoreFocus || !wasTop)
                return;

            var target = entry.PreviousFocus;
            var viewportId = entry.ViewportId;
            Callable.From(() =>
            {
                var currentTop = GetTopEntry(viewportId);
                if (currentTop != null)
                {
                    var activeFocus = GodotObject.IsInstanceValid(currentTop.Viewport)
                        ? currentTop.Viewport.GuiGetFocusOwner()
                        : null;
                    if (activeFocus == null || !GodotObject.IsInstanceValid(activeFocus) ||
                        !GodotObject.IsInstanceValid(currentTop.Layer) ||
                        !currentTop.Layer.IsAncestorOf(activeFocus))
                    {
                        if (target != null && GodotObject.IsInstanceValid(target) && target.IsInsideTree() &&
                            target.IsVisibleInTree() && GodotObject.IsInstanceValid(currentTop.Layer) &&
                            currentTop.Layer.IsAncestorOf(target))
                        {
                            target.GrabFocus();
                            return;
                        }

                        var fallback = currentTop.FocusControls?.FirstOrDefault(static c =>
                            GodotObject.IsInstanceValid(c) && c.IsVisibleInTree());
                        fallback?.GrabFocus();
                    }

                    return;
                }

                if (target != null && GodotObject.IsInstanceValid(target) && target.IsInsideTree() &&
                    target.IsVisibleInTree())
                    target.GrabFocus();
            }).CallDeferred();
        }

        private static ModalEntry? GetTopEntry(ulong viewportId)
        {
            if (!StacksByViewport.TryGetValue(viewportId, out var stack))
                return null;

            PruneStack(viewportId, stack);
            return stack.Count > 0 ? stack[^1] : null;
        }

        private static void PruneStack(ulong viewportId, List<ModalEntry> stack)
        {
            for (var i = stack.Count - 1; i >= 0; i--)
            {
                var item = stack[i];
                if (item.Closed || !GodotObject.IsInstanceValid(item.Layer))
                    stack.RemoveAt(i);
            }

            if (stack.Count == 0)
                StacksByViewport.Remove(viewportId);
        }

        internal readonly record struct ModalPresentation(
            ModalEntry Entry,
            VBoxContainer BodyStack,
            ScrollContainer BodyScroll,
            VBoxContainer ScrollContent,
            Action RefreshScrollLayout)
        {
            internal void Deconstruct(out ModalEntry entry, out VBoxContainer bodyStack)
            {
                entry = Entry;
                bodyStack = BodyStack;
            }
        }

        internal sealed class ModalEntry(
            ulong viewportId,
            Viewport viewport,
            Node attachParent,
            ModalCanvasLayer layer,
            ModalShield shield,
            Control? previousFocus,
            Action viewportSizedHandler)
        {
            internal ulong ViewportId { get; } = viewportId;
            internal Viewport Viewport { get; } = viewport;
            internal Node AttachParent { get; } = attachParent;
            internal ModalCanvasLayer Layer { get; } = layer;
            internal ModalShield Shield { get; } = shield;
            internal Control? PreviousFocus { get; set; } = previousFocus;
            internal IReadOnlyList<Control>? FocusControls { get; set; }
            internal CanvasItem? HostCanvas { get; set; }
            internal Action? HostHiddenHandler { get; set; }
            internal Action ViewportSizedHandler { get; } = viewportSizedHandler;
            internal bool Closed { get; set; }
        }

        internal sealed partial class ModalCanvasLayer : CanvasLayer
        {
            internal Action? ClosedExternally { get; set; }

            public override void _EnterTree()
            {
                base._EnterTree();
                RitsuBlockingOverlayRegistry.Register(this);
            }

            public override void _ExitTree()
            {
                RitsuBlockingOverlayRegistry.Unregister(this);
                ClosedExternally?.Invoke();
                base._ExitTree();
            }
        }

        internal sealed partial class ModalShield : Control
        {
            private readonly bool _escapeTriggersCancel;
            private IReadOnlyList<Control>? _focusControls;
            private Func<bool>? _isTopModal;
            private Action<bool>? _onDismiss;

            public ModalShield(bool escapeTriggersCancel)
            {
                _escapeTriggersCancel = escapeTriggersCancel;
                MouseFilter = MouseFilterEnum.Stop;
            }

            public ModalShield()
            {
            }

            internal void SetCallbacks(Func<bool> isTopModal, Action<bool> onDismiss)
            {
                _isTopModal = isTopModal;
                _onDismiss = onDismiss;
            }

            internal void SetFocusControls(IReadOnlyList<Control> controls)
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
                if (_isTopModal?.Invoke() != true)
                    return;

                if (@event is InputEventKey { Pressed: true, Keycode: Key.Tab } tabKey && !tabKey.IsEcho())
                {
                    CycleModalFocus(tabKey.ShiftPressed ? -1 : 1);
                    GetViewport()?.SetInputAsHandled();
                    return;
                }

                var isEscapeKey = @event is InputEventKey { Pressed: true, Keycode: Key.Escape };
                var isCancel = !@event.IsEcho() &&
                               (isEscapeKey ||
                                @event.IsActionPressed("ui_cancel") ||
                                @event.IsActionPressed(MegaInput.cancel) ||
                                @event.IsActionPressed(MegaInput.pauseAndBack));
                if (isCancel)
                {
                    if (_escapeTriggersCancel)
                        _onDismiss?.Invoke(isEscapeKey);
                    GetViewport()?.SetInputAsHandled();
                    return;
                }

                if (@event.IsActionReleased("ui_cancel") ||
                    @event.IsActionReleased(MegaInput.cancel) ||
                    @event.IsActionReleased(MegaInput.pauseAndBack))
                {
                    GetViewport()?.SetInputAsHandled();
                    return;
                }

                base._Input(@event);
            }

            public override void _UnhandledInput(InputEvent @event)
            {
                if (_isTopModal?.Invoke() != true)
                    return;

                if (ShouldConsumeModalInput(@event))
                {
                    GetViewport()?.SetInputAsHandled();
                    return;
                }

                base._UnhandledInput(@event);
            }

            private void CycleModalFocus(int delta)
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
                var nextIndex = index < 0
                    ? delta > 0 ? 0 : live.Count - 1
                    : (index + delta + live.Count) % live.Count;
                live[nextIndex].GrabFocus();
            }

            private static bool ShouldConsumeModalInput(InputEvent @event)
            {
                if (@event.IsEcho())
                    return false;

                return @event.IsActionPressed("ui_up") ||
                       @event.IsActionPressed("ui_down") ||
                       @event.IsActionPressed("ui_left") ||
                       @event.IsActionPressed("ui_right") ||
                       @event.IsActionPressed("ui_accept") ||
                       @event.IsActionPressed("ui_cancel") ||
                       @event.IsActionPressed(MegaInput.left) ||
                       @event.IsActionPressed(MegaInput.right) ||
                       @event.IsActionPressed(MegaInput.select) ||
                       @event.IsActionPressed(Sts2InputCompat.ConfirmAction) ||
                       @event.IsActionPressed(MegaInput.cancel) ||
                       @event.IsActionPressed(MegaInput.pauseAndBack);
            }
        }
    }
}

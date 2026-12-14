using Godot;
using STS2RitsuLib.Utils;

namespace STS2RitsuLib.Settings
{
    public static partial class ModSettingsUiFactory
    {
        private static readonly AttachedState<Control, ControlEnablementState> ControlEnablementStates = new();

        internal static Control MaybeWrapDynamicEnabled(ModSettingsUiContext context, Control host,
            Func<bool>? predicate, Func<bool>? canApply = null)
        {
            if (predicate == null)
                return host;

            var gate = new object();
            Apply();
            RegisterRefreshWhenAlive(context, host, Apply, ModSettingsUiRefreshSpec.Always);
            return host;

            void Apply()
            {
                if (canApply != null && !canApply())
                    return;
                if (!GodotObject.IsInstanceValid(host))
                    return;
                var enabled = ModSettingsPredicate.Evaluate(predicate);
                ApplyEnabledRecursive(host, gate, enabled);
            }
        }

        internal static void AttachHostSurfaceReadOnlySync(ModSettingsUiContext context, Control host,
            ModSettingsHostSurface readOnlyMask, Func<bool>? canApply = null)
        {
            if (readOnlyMask == ModSettingsHostSurface.None)
                return;

            var gate = new object();
            Apply();
            RegisterRefreshWhenAlive(context, host, Apply, ModSettingsUiRefreshSpec.Always);
            return;

            void Apply()
            {
                if (canApply != null && !canApply())
                    return;
                if (!GodotObject.IsInstanceValid(host))
                    return;

                var enabled = !ModSettingsHostSurfaceResolver.IsReadOnlyOnCurrentHost(readOnlyMask);
                ApplyEnabledRecursive(host, gate, enabled,
                    enabled ? null : ResolveHostReadOnlyReason(readOnlyMask));
            }
        }

        private static string ResolveHostReadOnlyReason(ModSettingsHostSurface readOnlyMask)
        {
            const ModSettingsHostSurface runSurfaces =
                ModSettingsHostSurface.RunPause | ModSettingsHostSurface.CombatPause;
            var blocksMainMenu = readOnlyMask.HasFlag(ModSettingsHostSurface.MainMenu);
            var blocksRunPause = readOnlyMask.HasFlag(ModSettingsHostSurface.RunPause);
            var blocksCombatPause = readOnlyMask.HasFlag(ModSettingsHostSurface.CombatPause);

            if (blocksCombatPause && !blocksRunPause && !blocksMainMenu)
                return ModSettingsLocalization.Get("entry.readOnlyInCombat",
                    "Read-only during combat. Change this setting outside combat.");

            if ((readOnlyMask & runSurfaces) != ModSettingsHostSurface.None && !blocksMainMenu)
                return ModSettingsLocalization.Get("entry.readOnlyInRun",
                    "Read-only during an active run. Change this setting from the main menu.");

            if (blocksMainMenu && (readOnlyMask & runSurfaces) == ModSettingsHostSurface.None)
                return ModSettingsLocalization.Get("entry.readOnlyMainMenu",
                    "Read-only on the main menu. Change this setting during a run.");

            return ModSettingsLocalization.Get("entry.readOnlyCurrentScreen",
                "Read-only on this screen.");
        }

        internal static void ApplyEnabledRecursive(
            Node node,
            object gate,
            bool enabled,
            string? disabledReason = null,
            bool isFallbackReason = false)
        {
            if (!enabled && string.IsNullOrWhiteSpace(disabledReason))
            {
                disabledReason = ModSettingsLocalization.Get("entry.disabledReason",
                    "This setting is currently disabled.");
                isFallbackReason = true;
            }

            ApplyEnabledRecursiveCore(node, gate, enabled, disabledReason, isFallbackReason);
        }

        private static void ApplyEnabledRecursiveCore(
            Node node,
            object gate,
            bool enabled,
            string? disabledReason,
            bool isFallbackReason)
        {
            if (node is Control control)
                ApplyEnabledToControl(control, gate, enabled,
                    control is FastSettingLine ? disabledReason : null,
                    isFallbackReason);

            foreach (var child in node.GetChildren())
                if (child != null)
                    ApplyEnabledRecursiveCore(child, gate, enabled, disabledReason, isFallbackReason);
        }

        internal static void ClearEnabledStateRecursive(Node node)
        {
            if (node is Control control && ControlEnablementStates.TryGetValue(control, out var state))
            {
                if (!state.IsEnabledApplied)
                    state.Restore(control);
                if (control is FastSettingLine line)
                    line.SetReadOnlyReason(null);
                ControlEnablementStates.Remove(control);
            }

            foreach (var child in node.GetChildren())
                if (child != null)
                    ClearEnabledStateRecursive(child);
        }

        private static void ApplyEnabledToControl(
            Control control,
            object gate,
            bool enabled,
            string? disabledReason,
            bool isFallbackReason)
        {
            if (!GodotObject.IsInstanceValid(control))
                return;

            var state = ControlEnablementStates.GetOrAdd(control, static current => new(current));
            var isEnabled = state.SetGate(gate, enabled, disabledReason, isFallbackReason);
            if (control is FastSettingLine line)
                line.SetReadOnlyReason(state.ResolveDisabledReason());
            if (isEnabled == state.IsEnabledApplied)
                return;
            if (isEnabled)
            {
                state.Restore(control);
                return;
            }

            state.Capture(control);

            if (control is ModSettingsActionsButton actions)
                actions.ForceCloseDropdown();
            if (control is IModSettingsTransientPopupOwner popupOwner)
                popupOwner.ForceCloseTransientUi();
            if (control.HasFocus())
                control.ReleaseFocus();

            if (control is FastSettingLine)
            {
                control.ProcessMode = Node.ProcessModeEnum.Inherit;
                control.MouseFilter = Control.MouseFilterEnum.Pass;
            }
            else
            {
                control.ProcessMode = Node.ProcessModeEnum.Disabled;
                control.MouseFilter = Control.MouseFilterEnum.Ignore;
            }

            control.FocusMode = Control.FocusModeEnum.None;
            control.Modulate = ResolveDisabledModulate(control, state.Modulate);
            switch (control)
            {
                case BaseButton button:
                    button.Disabled = true;
                    break;
                case LineEdit lineEdit:
                    lineEdit.Editable = false;
                    break;
                case TextEdit textEdit:
                    textEdit.Editable = false;
                    break;
                case Slider slider:
                    slider.Editable = false;
                    break;
            }

            state.IsEnabledApplied = false;
        }

        private sealed class ControlEnablementState
        {
            private readonly Dictionary<object, (string Reason, bool IsFallback)> _gateReasons =
                new(ReferenceEqualityComparer.Instance);

            private int _disabledGateCount;

            public ControlEnablementState(Control control)
            {
                Capture(control);
            }

            public bool ButtonDisabled { get; private set; }
            public Dictionary<object, bool> Gates { get; } = new(ReferenceEqualityComparer.Instance);
            public bool IsEnabledApplied { get; set; } = true;
            public bool LineEditEditable { get; private set; }
            public Color Modulate { get; private set; }
            public Control.MouseFilterEnum MouseFilter { get; private set; }
            public Node.ProcessModeEnum ProcessMode { get; private set; }
            public Control.FocusModeEnum FocusMode { get; private set; }
            public bool TextEditEditable { get; private set; }
            public bool SliderEditable { get; private set; }

            public void Capture(Control current)
            {
                MouseFilter = current.MouseFilter;
                ProcessMode = current.ProcessMode;
                FocusMode = current.FocusMode;
                Modulate = current.Modulate;
                ButtonDisabled = current is BaseButton { Disabled: true };
                LineEditEditable = current is not LineEdit { Editable: false };
                TextEditEditable = current is not TextEdit { Editable: false };
                SliderEditable = current is not Slider { Editable: false };
            }

            public bool SetGate(object gate, bool enabled, string? disabledReason = null, bool isFallbackReason = false)
            {
                if (Gates.TryGetValue(gate, out var previous))
                {
                    if (previous != enabled)
                        _disabledGateCount += enabled ? -1 : 1;
                }
                else if (!enabled)
                {
                    _disabledGateCount++;
                }

                Gates[gate] = enabled;
                if (enabled || string.IsNullOrWhiteSpace(disabledReason))
                    _gateReasons.Remove(gate);
                else
                    _gateReasons[gate] = (disabledReason, isFallbackReason);
                return _disabledGateCount == 0;
            }

            public string? ResolveDisabledReason()
            {
                if (_disabledGateCount == 0 || _gateReasons.Count == 0)
                    return null;

                string? fallback = null;
                foreach (var (reason, isFallback) in _gateReasons.Values)
                {
                    if (!isFallback)
                        return reason;
                    fallback ??= reason;
                }

                return fallback;
            }

            public void Restore(Control control)
            {
                control.MouseFilter = MouseFilter;
                control.ProcessMode = ProcessMode;
                control.FocusMode = FocusMode;
                control.Modulate = Modulate;
                switch (control)
                {
                    case BaseButton button:
                        button.Disabled = ButtonDisabled;
                        break;
                    case LineEdit lineEdit:
                        lineEdit.Editable = LineEditEditable;
                        break;
                    case TextEdit textEdit:
                        textEdit.Editable = TextEditEditable;
                        break;
                    case Slider slider:
                        slider.Editable = SliderEditable;
                        break;
                }

                IsEnabledApplied = true;
            }
        }
    }
}

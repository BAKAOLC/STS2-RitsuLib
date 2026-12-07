using Godot;
using STS2RitsuLib.Ui.Shell;
using STS2RitsuLib.Ui.Shell.Theme;
using STS2RitsuLib.Ui.Toast;

namespace STS2RitsuLib.Settings
{
    public partial class RitsuModSettingsSubmenu
    {
        private const double AutosaveDelaySeconds = 0.35;
        private const double RefreshDebounceSeconds = AutosaveDelaySeconds + 0.04;
        private const int MaxAutoSaveRetries = 2;
        private const double FirstRetryBackoffSeconds = 0.6;
        private const double SecondRetryBackoffSeconds = 1.8;
        private const double SavedStatusDisplaySeconds = 2.2;

        private readonly HashSet<IModSettingsBinding> _dirtyBindings =
            new(ModSettingsBindingReferenceEquality.Instance);

        private readonly Dictionary<IModSettingsBinding, long> _dirtyWriteGenerations =
            new(ModSettingsBindingReferenceEquality.Instance);

        private readonly Dictionary<IModSettingsBinding, FailedSaveRecord> _failedSaveRoots =
            new(ModSettingsBindingReferenceEquality.Instance);

        private double _savedStatusFadeTimer = -1;
        private Button? _saveStatusButton;
        private SaveIndicatorState _saveStatusState = SaveIndicatorState.Idle;
        private double _saveTimer = -1;
        private long _writeGeneration;

        internal void MarkDirty(IModSettingsBinding binding)
        {
            ArgumentNullException.ThrowIfNull(binding);
            if (!MarkDirtyRecursive(binding, new(ModSettingsBindingReferenceEquality.Instance)))
                return;

            _saveTimer = AutosaveDelaySeconds;
            if (_failedSaveRoots.Count == 0)
                SetSaveIndicatorState(SaveIndicatorState.Pending);
            UpdateSaveCoordinatorProcessState();
        }

        private bool MarkDirtyRecursive(IModSettingsBinding binding, HashSet<IModSettingsBinding> visited)
        {
            if (!visited.Add(binding))
                return false;

            _refreshBindingTriggers.Add(binding);
            var hasPersistable = false;
            if (binding is not ITransientModSettingsBinding)
            {
                _dirtyBindings.Add(binding);
                _dirtyWriteGenerations[binding] = ++_writeGeneration;
                _failedSaveRoots.Remove(binding);
                hasPersistable = true;
            }

            if (binding is not IModSettingsUiRefreshPropagation propagation)
                return hasPersistable;

            foreach (var extra in propagation.ExtraBindingsToMarkDirtyForUi)
                hasPersistable |= MarkDirtyRecursive(extra, visited);

            return hasPersistable;
        }

        private void StepSaveCoordinator(double delta)
        {
            if (_saveTimer >= 0)
            {
                _saveTimer -= delta;
                if (_saveTimer <= 0)
                    FlushDirtyBindings();
            }

            if (_savedStatusFadeTimer >= 0)
            {
                _savedStatusFadeTimer -= delta;
                if (_savedStatusFadeTimer <= 0)
                {
                    _savedStatusFadeTimer = -1;
                    if (_saveStatusState == SaveIndicatorState.Saved)
                        SetSaveIndicatorState(SaveIndicatorState.Idle);
                }
            }

            UpdateSaveCoordinatorProcessState();
        }

        private void UpdateSaveCoordinatorProcessState()
        {
            SetProcess(_saveTimer >= 0 || _savedStatusFadeTimer >= 0);
        }

        private void FlushDirtyBindings(bool isManualRetry = false)
        {
            if (_dirtyBindings.Count == 0 && (!isManualRetry || _failedSaveRoots.Count == 0))
            {
                _saveTimer = -1;
                UpdateSaveCoordinatorProcessState();
                return;
            }

            var pending =
                new HashSet<IModSettingsBinding>(_dirtyBindings, ModSettingsBindingReferenceEquality.Instance);
            if (isManualRetry)
                foreach (var failed in _failedSaveRoots.Keys)
                    pending.Add(failed);

            var roots = ModSettingsBindingFlushPlanner.SelectEffectiveSaveRoots(pending);
            _dirtyBindings.ExceptWith(pending);
            foreach (var removed in pending)
                _dirtyWriteGenerations.Remove(removed);

            var succeededCount = 0;
            var succeededTargets = new HashSet<IModSettingsBinding>(ModSettingsBindingReferenceEquality.Instance);
            var retriedThisFlush = new Dictionary<IModSettingsBinding, long>(
                ModSettingsBindingReferenceEquality.Instance);
            var autoRetryRequested = false;
            var nextRetryDelay = double.MaxValue;

            foreach (var binding in roots)
                try
                {
                    binding.Save();
                    _failedSaveRoots.Remove(binding);
                    CollectCoveredSaveTargets(binding, succeededTargets);
                    succeededCount++;
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    var prevAttempts = !isManualRetry && _failedSaveRoots.TryGetValue(binding, out var existing)
                        ? existing.AutoRetryCount
                        : 0;
                    var nextAttempts = prevAttempts + 1;
                    var bindingType = binding.GetType();
                    var errorSummary = $"{bindingType.Name}: {ex.Message}";
                    _failedSaveRoots[binding] = new(errorSummary, nextAttempts);
                    RitsuLibFramework.Logger.Warn(
                        $"[Settings] Failed to save '{bindingType.FullName ?? bindingType.Name}' (attempt {nextAttempts}): {ex}");

                    if (nextAttempts <= MaxAutoSaveRetries)
                    {
                        if (_dirtyBindings.Add(binding))
                        {
                            var retryGeneration = ++_writeGeneration;
                            _dirtyWriteGenerations[binding] = retryGeneration;
                            retriedThisFlush[binding] = retryGeneration;
                        }

                        autoRetryRequested = true;
                        var delay = nextAttempts == 1 ? FirstRetryBackoffSeconds : SecondRetryBackoffSeconds;
                        if (delay < nextRetryDelay)
                            nextRetryDelay = delay;
                    }
                }

            if (succeededTargets.Count > 0 && _failedSaveRoots.Count > 0)
            {
                foreach (var covered in succeededTargets)
                {
                    _failedSaveRoots.Remove(covered);
                    if (retriedThisFlush.Remove(covered, out var retryGen) &&
                        _dirtyWriteGenerations.TryGetValue(covered, out var currentGen) &&
                        currentGen == retryGen)
                    {
                        _dirtyBindings.Remove(covered);
                        _dirtyWriteGenerations.Remove(covered);
                    }
                }

                List<IModSettingsBinding>? resolvedDecorators = null;
                foreach (var failed in _failedSaveRoots.Keys)
                {
                    if (!AreAllSaveTargetsCovered(failed, succeededTargets))
                        continue;
                    resolvedDecorators ??= [];
                    resolvedDecorators.Add(failed);
                }

                if (resolvedDecorators != null)
                    foreach (var resolved in resolvedDecorators)
                    {
                        _failedSaveRoots.Remove(resolved);
                        if (retriedThisFlush.Remove(resolved, out var retryGen) &&
                            _dirtyWriteGenerations.TryGetValue(resolved, out var currentGen) &&
                            currentGen == retryGen)
                        {
                            _dirtyBindings.Remove(resolved);
                            _dirtyWriteGenerations.Remove(resolved);
                        }
                    }

                if (retriedThisFlush.Count == 0)
                    autoRetryRequested = false;
            }

            if (_dirtyBindings.Count > 0)
            {
                _saveTimer = autoRetryRequested ? nextRetryDelay : AutosaveDelaySeconds;
                SetSaveIndicatorState(_failedSaveRoots.Count > 0
                    ? SaveIndicatorState.Failed
                    : SaveIndicatorState.Pending);
            }
            else if (_failedSaveRoots.Count > 0)
            {
                _saveTimer = -1;
                SetSaveIndicatorState(SaveIndicatorState.Failed);
                if (isManualRetry)
                    RitsuToastService.ShowWarning(
                        ModSettingsLocalization.Get("save.status.failedToast",
                            "Some settings could not be saved. Click the save status pill to retry."));
            }
            else
            {
                _saveTimer = -1;
                if (succeededCount > 0)
                {
                    _savedStatusFadeTimer = SavedStatusDisplaySeconds;
                    SetSaveIndicatorState(SaveIndicatorState.Saved);
                }
                else
                {
                    SetSaveIndicatorState(SaveIndicatorState.Idle);
                }
            }

            UpdateSaveCoordinatorProcessState();
        }

        private void RetryFailedSaves()
        {
            if (_failedSaveRoots.Count == 0 && _dirtyBindings.Count == 0)
                return;

            FlushDirtyBindings(true);
        }

        private Control CreateSaveStatusControl()
        {
            var button = new ModSettingsGamepadCompatibleButton
            {
                Name = "RitsuSaveStatusPill",
                Visible = false,
                FocusMode = FocusModeEnum.None,
                SizeFlagsHorizontal = SizeFlags.ShrinkEnd,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                CustomMinimumSize = new(0f, 28f),
                MouseDefaultCursorShape = CursorShape.Arrow,
            };
            button.Pressed += RetryFailedSaves;
            _saveStatusButton = button;
            ApplySaveStatusPresentation();
            return button;
        }

        private void SetSaveIndicatorState(SaveIndicatorState state)
        {
            var wasFocusableFailed = _saveStatusState == SaveIndicatorState.Failed;
            _saveStatusState = state;
            ApplySaveStatusPresentation();
            if (wasFocusableFailed != (state == SaveIndicatorState.Failed))
                RefreshFocusNavigation();
        }

        private void ApplySaveStatusPresentation()
        {
            if (_saveStatusButton == null || !IsInstanceValid(_saveStatusButton))
                return;

            var theme = RitsuShellTheme.Current;
            switch (_saveStatusState)
            {
                case SaveIndicatorState.Idle:
                    _saveStatusButton.Visible = false;
                    return;
                case SaveIndicatorState.Pending:
                    _saveStatusButton.Visible = true;
                    _saveStatusButton.Disabled = true;
                    _saveStatusButton.FocusMode = FocusModeEnum.None;
                    _saveStatusButton.MouseDefaultCursorShape = CursorShape.Arrow;
                    _saveStatusButton.Text = ModSettingsLocalization.Get("save.status.saving", "Saving…");
                    _saveStatusButton.TooltipText = string.Empty;
                    ApplySavePillStyle(_saveStatusButton, theme, false);
                    break;
                case SaveIndicatorState.Saved:
                    _saveStatusButton.Visible = true;
                    _saveStatusButton.Disabled = true;
                    _saveStatusButton.FocusMode = FocusModeEnum.None;
                    _saveStatusButton.MouseDefaultCursorShape = CursorShape.Arrow;
                    _saveStatusButton.Text = ModSettingsLocalization.Get("save.status.saved", "Saved");
                    _saveStatusButton.TooltipText = string.Empty;
                    ApplySavePillStyle(_saveStatusButton, theme, false);
                    break;
                case SaveIndicatorState.Failed:
                    _saveStatusButton.Visible = true;
                    _saveStatusButton.Disabled = false;
                    _saveStatusButton.FocusMode = FocusModeEnum.All;
                    _saveStatusButton.MouseDefaultCursorShape = CursorShape.PointingHand;
                    _saveStatusButton.Text = ModSettingsLocalization.Get("save.status.failedRetry",
                        "Save failed · Retry");
                    _saveStatusButton.TooltipText = string.Join("\n",
                        _failedSaveRoots.Values.Select(static r => r.Error).Take(4));
                    ApplySavePillStyle(_saveStatusButton, theme, true);
                    break;
            }
        }

        private static void ApplySavePillStyle(Button button, RitsuShellTheme theme, bool isDanger)
        {
            var styleKey = isDanger ? "saveStatusPill.danger" : "saveStatusPill.neutral";
            var style = RitsuShellStyleCache.GetOrBuild(theme, styleKey, t => new()
            {
                BgColor = isDanger ? t.State.DangerBg : t.Surface.Inset.Bg,
                BorderColor = isDanger ? t.State.Danger : t.Surface.Inset.Border,
                BorderWidthLeft = 1,
                BorderWidthTop = 1,
                BorderWidthRight = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = t.State.PillRadius,
                CornerRadiusTopRight = t.State.PillRadius,
                CornerRadiusBottomRight = t.State.PillRadius,
                CornerRadiusBottomLeft = t.State.PillRadius,
                ContentMarginLeft = 12,
                ContentMarginTop = 4,
                ContentMarginRight = 12,
                ContentMarginBottom = 4,
            });
            var fg = isDanger ? theme.State.Danger : theme.Text.RichSecondary;
            button.BeginBulkThemeOverride();
            try
            {
                button.AddThemeFontOverride("font", isDanger ? theme.Font.BodyBold : theme.Font.Body);
                button.AddThemeFontSizeOverride("font_size", 14);
                button.AddThemeColorOverride("font_color", fg);
                button.AddThemeColorOverride("font_hover_color", theme.Text.HoverHighlight);
                button.AddThemeColorOverride("font_pressed_color", theme.Text.HoverHighlight);
                button.AddThemeColorOverride("font_focus_color", theme.Text.HoverHighlight);
                button.AddThemeColorOverride("font_disabled_color", fg);
                button.AddThemeStyleboxOverride("normal", style);
                button.AddThemeStyleboxOverride("hover", style);
                button.AddThemeStyleboxOverride("pressed", style);
                button.AddThemeStyleboxOverride("disabled", style);
                button.AddThemeStyleboxOverride("focus",
                    RitsuShellChromeStyles.CreateFocusRingOverlayStyle(theme.State.PillRadius));
            }
            finally
            {
                button.EndBulkThemeOverride();
            }
        }

        private static void CollectCoveredSaveTargets(
            IModSettingsBinding root,
            HashSet<IModSettingsBinding> targets)
        {
            if (!targets.Add(root))
                return;
            if (root is not IModSettingsBindingSaveDispatch dispatch)
                return;

            foreach (var target in dispatch.ImmediateSaveTargets)
                CollectCoveredSaveTargets(target, targets);
        }

        private static bool AreAllSaveTargetsCovered(
            IModSettingsBinding binding,
            HashSet<IModSettingsBinding> succeededTargets)
        {
            if (binding is not IModSettingsBindingSaveDispatch dispatch)
                return false;

            var visited = new HashSet<IModSettingsBinding>(ModSettingsBindingReferenceEquality.Instance) { binding };
            var hasAnyTarget = false;
            foreach (var target in dispatch.ImmediateSaveTargets)
            {
                hasAnyTarget = true;
                if (!IsTargetTreeCovered(target, succeededTargets, visited))
                    return false;
            }

            return hasAnyTarget;
        }

        private static bool IsTargetTreeCovered(
            IModSettingsBinding target,
            HashSet<IModSettingsBinding> succeededTargets,
            HashSet<IModSettingsBinding> visited)
        {
            if (succeededTargets.Contains(target))
                return true;
            if (!visited.Add(target) || target is not IModSettingsBindingSaveDispatch dispatch)
                return false;

            var hasChildren = false;
            foreach (var child in dispatch.ImmediateSaveTargets)
            {
                hasChildren = true;
                if (!IsTargetTreeCovered(child, succeededTargets, visited))
                    return false;
            }

            return hasChildren;
        }

        private readonly record struct FailedSaveRecord(string Error, int AutoRetryCount);

        private enum SaveIndicatorState
        {
            Idle,
            Pending,
            Saved,
            Failed,
        }
    }
}

using System.Runtime.CompilerServices;
using System.Text;
using Godot;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using STS2RitsuLib.Compat;
using STS2RitsuLib.Data;
using STS2RitsuLib.Diagnostics.Logging;
using STS2RitsuLib.Patching.Inlining;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Ui.Shell;
using STS2RitsuLib.Ui.Shell.Theme;
using STS2RitsuLib.Ui.Toast;

namespace STS2RitsuLib.Diagnostics.Ui
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Displays RitsuLib framework health, patch rollback details, mod conflicts, and runtime exception
    ///         diagnostics with dual-layer self-recovery UI rendering.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         展示 RitsuLib 框架健康状态、补丁回滚详情、模组冲突与运行时异常诊断，并具备双层自恢复界面构建能力。
    ///     </para>
    /// </summary>
    internal sealed partial class RitsuDiagnosticsPanel : Control, IScreenContext
    {
        private const int ControllerScrollStep = 72;
        private static readonly ConditionalWeakTable<Button, CopyFlashState> CopyFlashStates = new();
        private readonly Action<RitsuDiagnosticsPanel>? _closeAction;
        private ScrollContainer? _mainScroll;
        private RitsuShellThemeBinding? _themeBinding;

        public RitsuDiagnosticsPanel()
        {
            Name = "RitsuRuntimeDiagnosticsPanel";
            MouseFilter = MouseFilterEnum.Stop;
        }

        internal RitsuDiagnosticsPanel(Action<RitsuDiagnosticsPanel>? closeAction)
            : this()
        {
            _closeAction = closeAction;
        }

        internal bool InitializationFailed { get; private set; }

        internal bool UsedEmergencyFallbackUi { get; private set; }

        public Control? DefaultFocusedControl { get; private set; }

        public override void _Ready()
        {
            SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            SetProcessUnhandledInput(true);

            try
            {
                BuildStyledUi();
                _themeBinding ??= RitsuShellThemeBinding.Attach(this, OnThemeChanged);
                _themeBinding.MarkApplied(RitsuShellTheme.Current);
            }
            catch (Exception styledEx) when (RitsuLibExceptionPolicy.IsRecoverable(styledEx))
            {
                ClearAllChildren();
                RitsuLibFramework.Logger.Warn(
                    $"[Diagnostics] Styled diagnostics panel build failed; falling back to plain Godot UI: {styledEx.Message}");

                try
                {
                    BuildEmergencyPlainUi();
                    UsedEmergencyFallbackUi = true;
                }
                catch (Exception emergencyEx) when (RitsuLibExceptionPolicy.IsRecoverable(emergencyEx))
                {
                    ClearAllChildren();
                    DefaultFocusedControl = null;
                    _mainScroll = null;
                    InitializationFailed = true;
                    RitsuLibFramework.Logger.Warn(
                        $"[Diagnostics] Emergency plain diagnostics panel build failed: {emergencyEx.Message}");
                    return;
                }
            }

            Callable.From(() =>
            {
                if (!IsInstanceValid(this) || InitializationFailed)
                    return;

                if (DefaultFocusedControl != null &&
                    IsInstanceValid(DefaultFocusedControl) &&
                    DefaultFocusedControl.IsVisibleInTree())
                    DefaultFocusedControl.GrabFocus();
            }).CallDeferred();
        }

        public override void _UnhandledInput(InputEvent @event)
        {
            if (IsCancelEvent(@event))
            {
                RequestClose();
                GetViewport()?.SetInputAsHandled();
                return;
            }

            if (!@event.IsEcho() && TryScrollFromInput(@event))
            {
                GetViewport()?.SetInputAsHandled();
                return;
            }

            base._UnhandledInput(@event);
        }

        internal static void PopulateIntoWorkspaceModal(
            ModSettingsModalHost.ModalPresentation presentation,
            Action closeAction)
        {
            RefreshLocalizedDiagnosticsForDisplay();
            var snapshot = RitsuDiagnosticStore.GetSnapshot();
            presentation.BodyScroll.FollowFocus = true;
            var bodyFocusControls = new List<Control>();
            BuildStyledBodySections(
                presentation.ScrollContent,
                snapshot,
                presentation.BodyScroll,
                bodyFocusControls,
                presentation.RefreshScrollLayout);

            var actionRow = new HBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                Alignment = BoxContainer.AlignmentMode.End,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            actionRow.AddThemeConstantOverride("separation", 10);

            var actionFocusControls = new List<Control>(4);

            var copyLabel = SafeLocalize("ritsulib.diagnostics.panel.action.copyReport", "Copy report");
            var copyButton = new ModSettingsTextButton(
                copyLabel,
                ModSettingsButtonTone.Normal,
                null)
            {
                CustomMinimumSize = new(160f, RitsuShellTheme.Current.Metric.Entry.ValueMinHeight),
            };
            copyButton.Pressed += () => CopyReportToClipboard(copyButton, copyLabel);
            actionRow.AddChild(copyButton);
            actionFocusControls.Add(copyButton);

            var logsButton = new ModSettingsTextButton(
                SafeLocalize("ritsulib.diagnostics.panel.action.openLogs", "Open logs folder"),
                ModSettingsButtonTone.Normal,
                OpenLogsFolder)
            {
                CustomMinimumSize = new(170f, RitsuShellTheme.Current.Metric.Entry.ValueMinHeight),
            };
            actionRow.AddChild(logsButton);
            actionFocusControls.Add(logsButton);

            if (!string.IsNullOrWhiteSpace(RitsuDebugLogPipeline.ViewerUrl))
            {
                var viewerButton = new ModSettingsTextButton(
                    SafeLocalize("ritsulib.diagnostics.panel.action.openLogViewer", "Open log viewer"),
                    ModSettingsButtonTone.Normal,
                    TryOpenDebugLogViewer)
                {
                    CustomMinimumSize = new(170f, RitsuShellTheme.Current.Metric.Entry.ValueMinHeight),
                };
                actionRow.AddChild(viewerButton);
                actionFocusControls.Add(viewerButton);
            }

            var closeButton = new ModSettingsTextButton(
                SafeLocalize("ritsulib.diagnostics.panel.action.close", "Close"),
                ModSettingsButtonTone.Accent,
                closeAction)
            {
                CustomMinimumSize = new(130f, RitsuShellTheme.Current.Metric.Entry.ValueMinHeight),
            };
            actionRow.AddChild(closeButton);
            actionFocusControls.Add(closeButton);

            presentation.BodyStack.AddChild(actionRow);
            var allFocusControls = new List<Control>(bodyFocusControls.Count + actionFocusControls.Count);
            allFocusControls.AddRange(bodyFocusControls);
            allFocusControls.AddRange(actionFocusControls);
            ModSettingsModalHost.WireFocusTrap(presentation.Entry, allFocusControls, false);
            if (bodyFocusControls.Count > 0)
            {
                for (var i = 0; i < bodyFocusControls.Count; i++)
                {
                    var current = bodyFocusControls[i];
                    var selfPath = current.GetPath();
                    current.FocusNeighborLeft = selfPath;
                    current.FocusNeighborRight = selfPath;
                    current.FocusNeighborTop = i > 0 ? bodyFocusControls[i - 1].GetPath() : selfPath;
                    current.FocusNeighborBottom = i + 1 < bodyFocusControls.Count
                        ? bodyFocusControls[i + 1].GetPath()
                        : closeButton.GetPath();
                }

                var lastBodyPath = bodyFocusControls[^1].GetPath();
                for (var i = 0; i < actionFocusControls.Count; i++)
                {
                    var current = actionFocusControls[i];
                    var selfPath = current.GetPath();
                    current.FocusNeighborLeft = actionFocusControls[Math.Max(0, i - 1)].GetPath();
                    current.FocusNeighborRight =
                        actionFocusControls[Math.Min(actionFocusControls.Count - 1, i + 1)].GetPath();
                    current.FocusNeighborTop = lastBodyPath;
                    current.FocusNeighborBottom = selfPath;
                }
            }

            var allowActionVerticalScroll = bodyFocusControls.Count == 0;
            foreach (var actionControl in actionFocusControls)
            {
                var capturedControl = actionControl;
                capturedControl.GuiInput += inputEvent =>
                {
                    if (!TryGetVerticalScrollDirection(inputEvent, out var direction, out var isPage))
                        return;

                    if (!isPage && !allowActionVerticalScroll)
                        return;

                    if (TryStepScroll(presentation.BodyScroll, direction, isPage))
                        capturedControl.AcceptEvent();
                };
            }

            presentation.RefreshScrollLayout();
            ModSettingsModalHost.FocusDeferred(closeButton);
        }

        private void OnThemeChanged(RitsuShellTheme theme)
        {
            if (!IsInstanceValid(this) || !IsInsideTree() || UsedEmergencyFallbackUi || InitializationFailed)
                return;
            var scrollY = _mainScroll != null && IsInstanceValid(_mainScroll) ? _mainScroll.ScrollVertical : 0;
            ClearAllChildren();
            BuildStyledUi(theme);
            if (_mainScroll != null && IsInstanceValid(_mainScroll))
                _mainScroll.ScrollVertical = scrollY;
        }

        private void BuildStyledUi()
        {
            BuildStyledUi(RitsuShellTheme.Current);
        }

        private void BuildStyledUi(RitsuShellTheme theme)
        {
            RitsuShellTooltipTheme.ApplyToTreeRoot(this, theme);
            RefreshLocalizedDiagnosticsForDisplay();
            var snapshot = RitsuDiagnosticStore.GetSnapshot();

            var backdrop = new ColorRect
            {
                Color = theme.Color.ModalBackdrop,
                MouseFilter = MouseFilterEnum.Stop,
            };
            backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            AddChild(backdrop);

            var center = new CenterContainer
            {
                MouseFilter = MouseFilterEnum.Ignore,
            };
            center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            AddChild(center);

            var viewportSize = GetViewportRect().Size;
            var dialogWidth = viewportSize.X > 100f ? Mathf.Clamp(viewportSize.X - 112f, 680f, 1020f) : 960f;
            var dialogHeight = viewportSize.Y > 100f ? Mathf.Clamp(viewportSize.Y - 104f, 440f, 700f) : 620f;

            var panel = new PanelContainer
            {
                CustomMinimumSize = new(dialogWidth, dialogHeight),
                MouseFilter = MouseFilterEnum.Stop,
            };
            panel.AddThemeStyleboxOverride(
                "panel",
                RitsuShellPanelStyles.CreateFramedSurface(
                    theme,
                    theme.Surface.Content,
                    theme.Metric.Radius.Default));
            center.AddChild(panel);

            var margin = new MarginContainer();
            margin.AddThemeConstantOverride("margin_left", 26);
            margin.AddThemeConstantOverride("margin_top", 22);
            margin.AddThemeConstantOverride("margin_right", 26);
            margin.AddThemeConstantOverride("margin_bottom", 22);
            panel.AddChild(margin);

            var root = new VBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            root.AddThemeConstantOverride("separation", 14);
            margin.AddChild(root);

            var header = new HBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            header.AddThemeConstantOverride("separation", 12);

            var titleBlock = new VBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            titleBlock.AddThemeConstantOverride("separation", 2);

            var title = CreateStyledLabel(
                SafeLocalize("ritsulib.diagnostics.panel.title", "Runtime diagnostics"),
                22,
                theme.Text.RichTitle,
                true);
            titleBlock.AddChild(title);
            titleBlock.AddChild(CreateStyledLabel(
                FormatHeaderSubtitle(),
                13,
                theme.Text.LabelSecondary));
            header.AddChild(titleBlock);

            var actions = new HBoxContainer
            {
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            actions.AddThemeConstantOverride("separation", 8);

            var copyLabel = SafeLocalize("ritsulib.diagnostics.panel.action.copyReport", "Copy report");
            var copyButton = new ModSettingsTextButton(
                copyLabel,
                ModSettingsButtonTone.Normal,
                null)
            {
                CustomMinimumSize = new(108f, 34f),
            };
            copyButton.Pressed += () => CopyReportToClipboard(copyButton, copyLabel);
            actions.AddChild(copyButton);

            var logsButton = new ModSettingsTextButton(
                SafeLocalize("ritsulib.diagnostics.panel.action.openLogs", "Open logs folder"),
                ModSettingsButtonTone.Normal,
                OpenLogsFolder)
            {
                CustomMinimumSize = new(122f, 34f),
            };
            actions.AddChild(logsButton);

            if (!string.IsNullOrWhiteSpace(RitsuDebugLogPipeline.ViewerUrl))
            {
                var viewerButton = new ModSettingsTextButton(
                    SafeLocalize("ritsulib.diagnostics.panel.action.openLogViewer", "Open log viewer"),
                    ModSettingsButtonTone.Normal,
                    TryOpenDebugLogViewer)
                {
                    CustomMinimumSize = new(122f, 34f),
                };
                actions.AddChild(viewerButton);
            }

            var closeButton = new ModSettingsTextButton(
                SafeLocalize("ritsulib.diagnostics.panel.action.close", "Close"),
                ModSettingsButtonTone.Accent,
                RequestClose)
            {
                CustomMinimumSize = new(86f, 34f),
            };
            actions.AddChild(closeButton);
            header.AddChild(actions);
            DefaultFocusedControl = closeButton;
            root.AddChild(header);

            root.AddChild(new ColorRect
            {
                CustomMinimumSize = new(0f, 1f),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                Color = theme.Surface.Inset.Border,
                MouseFilter = MouseFilterEnum.Ignore,
            });

            var scroll = new ScrollContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                FollowFocus = true,
                MouseFilter = MouseFilterEnum.Stop,
                FocusMode = FocusModeEnum.None,
            };
            ModSettingsUiControlTheming.ApplySettingsScrollContainerTheme(scroll, theme);
            _mainScroll = scroll;

            var scrollMargin = new MarginContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            scrollMargin.AddThemeConstantOverride(
                "margin_right",
                ModSettingsUiControlTheming.ResolveSettingsScrollContentRightGutter(scroll, theme));
            scroll.AddChild(scrollMargin);

            var content = new VBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            content.AddThemeConstantOverride("separation", 12);
            scrollMargin.AddChild(content);

            BuildStyledBodySections(content, snapshot, scroll);
            root.AddChild(scroll);
        }

        private void BuildEmergencyPlainUi()
        {
            var snapshot = RitsuDiagnosticStore.GetSnapshot();

            var viewportMargin = new MarginContainer
            {
                MouseFilter = MouseFilterEnum.Ignore,
            };
            viewportMargin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            viewportMargin.AddThemeConstantOverride("margin_left", 36);
            viewportMargin.AddThemeConstantOverride("margin_top", 32);
            viewportMargin.AddThemeConstantOverride("margin_right", 36);
            viewportMargin.AddThemeConstantOverride("margin_bottom", 32);
            AddChild(viewportMargin);

            var panel = new PanelContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Stop,
            };
            viewportMargin.AddChild(panel);

            var margin = new MarginContainer();
            margin.AddThemeConstantOverride("margin_left", 20);
            margin.AddThemeConstantOverride("margin_top", 18);
            margin.AddThemeConstantOverride("margin_right", 20);
            margin.AddThemeConstantOverride("margin_bottom", 18);
            panel.AddChild(margin);

            var root = new VBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
            };
            root.AddThemeConstantOverride("separation", 10);
            margin.AddChild(root);

            var header = new HBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            header.AddThemeConstantOverride("separation", 10);

            var title = new Label
            {
                Text = SafeLocalize("ritsulib.diagnostics.panel.title", "Runtime diagnostics"),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            header.AddChild(title);

            var copyLabel = SafeLocalize("ritsulib.diagnostics.panel.action.copyReport", "Copy report");
            var copyButton = new Button
            {
                Text = copyLabel,
            };
            copyButton.Pressed += () => CopyReportToClipboard(copyButton, copyLabel);
            header.AddChild(copyButton);

            var logsButton = new Button
            {
                Text = SafeLocalize("ritsulib.diagnostics.panel.action.openLogs", "Open logs folder"),
            };
            logsButton.Pressed += OpenLogsFolder;
            header.AddChild(logsButton);

            if (!string.IsNullOrWhiteSpace(RitsuDebugLogPipeline.ViewerUrl))
            {
                var viewerButton = new Button
                {
                    Text = SafeLocalize("ritsulib.diagnostics.panel.action.openLogViewer", "Open log viewer"),
                };
                viewerButton.Pressed += TryOpenDebugLogViewer;
                header.AddChild(viewerButton);
            }

            var closeButton = new Button
            {
                Text = SafeLocalize("ritsulib.diagnostics.panel.action.close", "Close"),
            };
            closeButton.Pressed += RequestClose;
            header.AddChild(closeButton);
            DefaultFocusedControl = closeButton;
            root.AddChild(header);

            var statusLabel = new Label
            {
                Text = FormatStatusHeadline(snapshot) + "\n" + FormatMetaLine(snapshot),
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            root.AddChild(statusLabel);

            var scroll = new ScrollContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            };
            _mainScroll = scroll;
            root.AddChild(scroll);

            var reportLabel = new Label
            {
                Text = BuildPlainTextOverview(snapshot),
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            scroll.AddChild(reportLabel);
        }

        private static void BuildStyledBodySections(
            VBoxContainer content,
            RitsuDiagnosticSnapshot snapshot,
            ScrollContainer? scrollContainer = null,
            List<Control>? focusableBodyControls = null,
            Action? onLayoutChanged = null)
        {
            var theme = RitsuShellTheme.Current;
            var statusColor = snapshot.IsFrameworkHalted
                ? theme.State.Danger
                : snapshot.FrameworkErrorCount > 0 || snapshot.FrameworkWarningCount > 0
                    ? theme.State.Warning
                    : theme.State.Success;

            var statusCard = CreateAccentCard(statusColor, 4);
            var statusBox = CreateCardBody(statusCard, 16, 12);

            statusBox.AddChild(CreateStyledLabel(FormatStatusHeadline(snapshot), 17, statusColor, true));
            statusBox.AddChild(CreateStyledLabel(
                FormatMetaLine(snapshot),
                13,
                RitsuShellTheme.Current.Text.LabelSecondary));
            if (!string.IsNullOrWhiteSpace(snapshot.FrameworkFailureSummary))
                statusBox.AddChild(CreateStyledLabel(
                    snapshot.FrameworkFailureSummary,
                    14,
                    RitsuShellTheme.Current.Text.RichBody));
            content.AddChild(statusCard);

            if (snapshot.RollbackSummary is { } rollback)
            {
                var rollbackCard = CreateAccentCard(theme.State.Danger, 3);
                var rollbackBox = CreateCardBody(rollbackCard, 16, 12);
                rollbackBox.AddChild(CreateStyledLabel(
                    SafeLocalize("ritsulib.diagnostics.panel.rollback.title", "Patch rollback summary"),
                    15,
                    RitsuShellTheme.Current.Text.RichTitle,
                    true));
                rollbackBox.AddChild(CreateStyledLabel(
                    SafeFormat(
                        "ritsulib.diagnostics.panel.rollback.counts",
                        "Removed: {0} · Failed: {1} · Uncertain: {2} · Retained leases: {3}",
                        rollback.RemovedTargets,
                        rollback.FailedTargets,
                        rollback.UncertainTargets,
                        rollback.RetainedDynamicLeases),
                    14,
                    RitsuShellTheme.Current.Text.RichBody));

                if (rollback.HasIncompleteOrUncertainRollback)
                    rollbackBox.AddChild(CreateStyledLabel(
                        SafeLocalize(
                            "ritsulib.diagnostics.panel.rollback.restartAdvice",
                            "Rollback was incomplete or uncertain. Restart the game after resolving conflicting mods."),
                        14,
                        theme.State.Warning,
                        true));

                foreach (var detail in rollback.Details)
                {
                    var line =
                        $"[{detail.Area}] {detail.PatchId} ({detail.Stage}/{detail.RollbackOutcome}) -> {detail.TargetSignature}";
                    if (!string.IsNullOrWhiteSpace(detail.ErrorSummary))
                        line += $"\n  {detail.ErrorSummary}";
                    rollbackBox.AddChild(CreateStyledLabel(
                        line,
                        13,
                        RitsuShellTheme.Current.Text.RichSecondary));
                }

                content.AddChild(rollbackCard);
            }

            var frameworkIssues = snapshot.Issues
                .Where(RitsuDiagnosticStore.IsFrameworkOwnedIssue)
                .ToArray();
            var externalIssues = snapshot.Issues
                .Where(static issue => !RitsuDiagnosticStore.IsFrameworkOwnedIssue(issue))
                .ToArray();
            var detailsPairs = new List<(Button ToggleButton, Control DetailsBox)>();

            content.AddChild(CreateStyledLabel(
                SafeLocalize("ritsulib.diagnostics.panel.issues.frameworkTitle", "RitsuLib framework diagnostics"),
                16,
                RitsuShellTheme.Current.Text.RichTitle,
                true));

            if (frameworkIssues.Length == 0)
            {
                var emptyCard = CreateStyledCard();
                var emptyBox = CreateCardBody(emptyCard, 16, 12);
                emptyBox.AddChild(CreateStyledLabel(
                    SafeLocalize(
                        "ritsulib.diagnostics.panel.issues.empty",
                        "No RitsuLib framework errors or warnings have been recorded in this session."),
                    14,
                    RitsuShellTheme.Current.Text.LabelSecondary));
                content.AddChild(emptyCard);
            }
            else
            {
                foreach (var issue in frameworkIssues)
                    content.AddChild(BuildIssueCard(issue, detailsPairs, focusableBodyControls, onLayoutChanged));
            }

            if (externalIssues.Length > 0)
            {
                content.AddChild(CreateStyledLabel(
                    SafeLocalize(
                        "ritsulib.diagnostics.panel.issues.externalTitle",
                        "Other mod compatibility notices"),
                    16,
                    RitsuShellTheme.Current.Text.RichTitle,
                    true));
                content.AddChild(CreateStyledLabel(
                    SafeLocalize(
                        "ritsulib.diagnostics.panel.issues.externalHint",
                        "High-confidence compatibility or load errors attributed to other mods. These do not indicate a RitsuLib failure."),
                    13,
                    RitsuShellTheme.Current.Text.LabelSecondary));

                foreach (var issue in externalIssues)
                    content.AddChild(BuildIssueCard(issue, detailsPairs, focusableBodyControls, onLayoutChanged));
            }

            if (scrollContainer != null)
                for (var i = 0; i < detailsPairs.Count; i++)
                    AttachDetailsScrollNavigation(
                        detailsPairs[i].ToggleButton,
                        detailsPairs[i].DetailsBox,
                        scrollContainer,
                        i == 0,
                        i == detailsPairs.Count - 1);
        }

        private static Control BuildIssueCard(
            RitsuDiagnosticIssue issue,
            List<(Button ToggleButton, Control DetailsBox)> detailsPairs,
            List<Control>? focusableBodyControls = null,
            Action? onLayoutChanged = null)
        {
            var headerColor = ResolveIssueHeaderColor(issue.Severity);
            var card = CreateAccentCard(headerColor, 3);
            var body = CreateCardBody(card, 16, 12);

            var topRow = new HBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            topRow.AddThemeConstantOverride("separation", 8);

            var tagLabel = CreateStyledLabel(
                FormatIssueTag(issue),
                12,
                headerColor,
                true);
            tagLabel.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            tagLabel.AutowrapMode = TextServer.AutowrapMode.Off;
            topRow.AddChild(tagLabel);

            var countSuffix = issue.Count > 1 ? $"  ×{issue.Count}" : string.Empty;
            var titleLabel = CreateStyledLabel(
                $"{issue.Title}{countSuffix}",
                15,
                RitsuShellTheme.Current.Text.RichTitle,
                true);
            topRow.AddChild(titleLabel);
            body.AddChild(topRow);

            if (!string.IsNullOrWhiteSpace(issue.Summary) &&
                !string.Equals(issue.Summary.Trim(), issue.Title.Trim(), StringComparison.Ordinal))
                body.AddChild(CreateStyledLabel(
                    NormalizeDisplayText(issue.Summary),
                    14,
                    RitsuShellTheme.Current.Text.RichBody));

            if (!string.IsNullOrWhiteSpace(issue.SuspectedModName) ||
                !string.IsNullOrWhiteSpace(issue.SuspectedModId))
            {
                var modLabel = !string.IsNullOrWhiteSpace(issue.SuspectedModName) &&
                               !string.IsNullOrWhiteSpace(issue.SuspectedModId) &&
                               !string.Equals(issue.SuspectedModName, issue.SuspectedModId,
                                   StringComparison.OrdinalIgnoreCase)
                    ? $"{issue.SuspectedModName} [{issue.SuspectedModId}]"
                    : issue.SuspectedModName ?? issue.SuspectedModId!;
                body.AddChild(CreateStyledLabel(
                    SafeFormat("ritsulib.diagnostics.panel.issue.suspectedMod", "Suspected mod: {0}", modLabel),
                    13,
                    RitsuShellTheme.Current.State.Warning,
                    true));
            }
            else if (!string.IsNullOrWhiteSpace(issue.AssemblyName) ||
                     !string.IsNullOrWhiteSpace(issue.HarmonyOwner))
            {
                var hint = string.Join(
                    ", ",
                    new[]
                    {
                        string.IsNullOrWhiteSpace(issue.AssemblyName) ? null : $"assembly={issue.AssemblyName}",
                        string.IsNullOrWhiteSpace(issue.HarmonyOwner) ? null : $"owner={issue.HarmonyOwner}",
                    }.Where(static item => item != null));
                body.AddChild(CreateStyledLabel(
                    SafeFormat("ritsulib.diagnostics.panel.issue.originHint", "Origin hint: {0}", hint),
                    13,
                    RitsuShellTheme.Current.Text.LabelSecondary));
            }

            if (!string.IsNullOrWhiteSpace(issue.TargetSignature))
                body.AddChild(CreateStyledLabel(
                    SafeFormat("ritsulib.diagnostics.panel.issue.target", "Target: {0}",
                        FormatCompactTargetSignature(issue.TargetSignature)),
                    13,
                    RitsuShellTheme.Current.Text.LabelSecondary));

            if (!string.IsNullOrWhiteSpace(issue.TechnicalDetails) &&
                !string.Equals(issue.TechnicalDetails.Trim(), issue.TargetSignature?.Trim(),
                    StringComparison.Ordinal) &&
                !string.Equals(issue.TechnicalDetails.Trim(), issue.Summary.Trim(), StringComparison.Ordinal))
            {
                var normalizedDetails = NormalizeDisplayText(issue.TechnicalDetails);
                var showDetailsText = SafeLocalize(
                    "ritsulib.diagnostics.panel.issue.showDetails",
                    "Show technical details");
                var hideDetailsText = SafeLocalize(
                    "ritsulib.diagnostics.panel.issue.hideDetails",
                    "Hide technical details");

                var detailsBox = new PanelContainer
                {
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    Visible = false,
                };
                detailsBox.AddThemeStyleboxOverride("panel", CreateDetailsInsetStyle());
                var detailsMargin = new MarginContainer();
                detailsMargin.AddThemeConstantOverride("margin_left", 10);
                detailsMargin.AddThemeConstantOverride("margin_top", 8);
                detailsMargin.AddThemeConstantOverride("margin_right", 10);
                detailsMargin.AddThemeConstantOverride("margin_bottom", 8);
                detailsMargin.AddChild(CreateStyledLabel(
                    normalizedDetails,
                    12,
                    RitsuShellTheme.Current.Text.RichSecondary));
                detailsBox.AddChild(detailsMargin);

                var toggleRow = new HBoxContainer
                {
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    MouseFilter = MouseFilterEnum.Ignore,
                };
                var toggleButton = new ModSettingsTextButton(
                    $"▸ {showDetailsText}",
                    ModSettingsButtonTone.Normal,
                    null)
                {
                    SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
                    CustomMinimumSize = new(132f, 28f),
                };
                toggleButton.Pressed += () =>
                {
                    if (!IsInstanceValid(detailsBox) || !IsInstanceValid(toggleButton))
                        return;

                    var nextVisible = !detailsBox.Visible;
                    detailsBox.Visible = nextVisible;
                    toggleButton.Text = nextVisible ? $"▾ {hideDetailsText}" : $"▸ {showDetailsText}";
                    onLayoutChanged?.Invoke();
                };
                toggleRow.AddChild(toggleButton);
                focusableBodyControls?.Add(toggleButton);
                detailsPairs.Add((toggleButton, detailsBox));
                body.AddChild(toggleRow);
                body.AddChild(detailsBox);
            }

            return card;
        }

        private static string FormatIssueTag(RitsuDiagnosticIssue issue)
        {
            return issue.Category switch
            {
                RitsuDiagnosticCategory.FrameworkLoadFailure =>
                    SafeLocalize("ritsulib.diagnostics.panel.tag.frameworkFailure", "[Init Failure]"),
                RitsuDiagnosticCategory.FrameworkDegradedFeature =>
                    SafeLocalize("ritsulib.diagnostics.panel.tag.frameworkDegraded", "[Degraded]"),
                RitsuDiagnosticCategory.PatchConflict =>
                    SafeLocalize("ritsulib.diagnostics.panel.tag.patchConflict", "[Patch Conflict]"),
                RitsuDiagnosticCategory.ModLoadFailure =>
                    SafeLocalize("ritsulib.diagnostics.panel.tag.modLoadFailure", "[Mod Load Error]"),
                RitsuDiagnosticCategory.CompatibilityWarning =>
                    SafeLocalize("ritsulib.diagnostics.panel.tag.compatibility", "[Compatibility]"),
                _ => issue.Severity == RitsuDiagnosticSeverity.Error
                    ? SafeLocalize("ritsulib.diagnostics.panel.tag.error", "[Error]")
                    : SafeLocalize("ritsulib.diagnostics.panel.tag.warning", "[Warning]"),
            };
        }

        private static string BuildPlainTextOverview(RitsuDiagnosticSnapshot snapshot)
        {
            var sb = new StringBuilder(2048);
            if (!string.IsNullOrWhiteSpace(snapshot.FrameworkFailureSummary))
                sb.AppendLine(snapshot.FrameworkFailureSummary).AppendLine();

            if (snapshot.RollbackSummary is { } rollback)
            {
                sb.AppendLine(SafeLocalize("ritsulib.diagnostics.panel.rollback.title", "Patch rollback summary"));
                sb.AppendLine(SafeFormat(
                    "ritsulib.diagnostics.panel.rollback.counts",
                    "Removed: {0} · Failed: {1} · Uncertain: {2} · Retained leases: {3}",
                    rollback.RemovedTargets,
                    rollback.FailedTargets,
                    rollback.UncertainTargets,
                    rollback.RetainedDynamicLeases));
                if (rollback.HasIncompleteOrUncertainRollback)
                    sb.AppendLine(SafeLocalize(
                        "ritsulib.diagnostics.panel.rollback.restartAdvice",
                        "Rollback was incomplete or uncertain. Restart the game after resolving conflicting mods."));

                foreach (var detail in rollback.Details)
                {
                    sb.AppendLine(
                        $"- [{detail.Area}] {detail.PatchId} ({detail.Stage}/{detail.RollbackOutcome}) -> {detail.TargetSignature}");
                    if (!string.IsNullOrWhiteSpace(detail.ErrorSummary))
                        sb.AppendLine($"  {detail.ErrorSummary}");
                }

                sb.AppendLine();
            }

            if (snapshot.Issues.Count == 0)
            {
                sb.AppendLine(SafeLocalize(
                    "ritsulib.diagnostics.panel.issues.empty",
                    "No runtime issues have been recorded in this session."));
                return sb.ToString().TrimEnd();
            }

            foreach (var issue in snapshot.Issues)
            {
                var countSuffix = issue.Count > 1 ? $" (x{issue.Count})" : string.Empty;
                sb.AppendLine($"[{issue.Severity}/{issue.Category}/{issue.Confidence}] {issue.Title}{countSuffix}");
                sb.AppendLine($"  {issue.Summary}");
                if (!string.IsNullOrWhiteSpace(issue.TargetSignature))
                    sb.AppendLine($"  Target: {issue.TargetSignature}");
                if (!string.IsNullOrWhiteSpace(issue.TechnicalDetails))
                    sb.AppendLine($"  {issue.TechnicalDetails}");
                sb.AppendLine();
            }

            return NormalizeDisplayText(sb.ToString());
        }

        private static string FormatStatusHeadline(RitsuDiagnosticSnapshot snapshot)
        {
            if (snapshot.IsFrameworkHalted)
                return SafeLocalize(
                    "ritsulib.diagnostics.panel.status.failed",
                    "Framework status: Initialization failed (halted)");

            if (snapshot.FrameworkErrorCount > 0 || snapshot.FrameworkWarningCount > 0)
                return SafeFormat(
                    "ritsulib.diagnostics.panel.status.warning",
                    "Framework status: Active with warnings ({0} error(s), {1} warning(s))",
                    snapshot.FrameworkErrorCount,
                    snapshot.FrameworkWarningCount);

            return SafeLocalize(
                "ritsulib.diagnostics.panel.status.healthy",
                "Framework status: Healthy");
        }

        private static string FormatHeaderSubtitle()
        {
            var hostText = Sts2HostVersion.ReleaseLabel ?? Sts2HostVersion.Numeric?.ToString() ?? "unknown";
            return SafeFormat(
                "ritsulib.diagnostics.panel.subtitle",
                "RitsuLib v{0} · Game {1} · Baseline {2}",
                Const.Version,
                hostText,
                RitsuLibFramework.GetCompatBaselineDisplay());
        }

        private static string FormatMetaLine(RitsuDiagnosticSnapshot snapshot)
        {
            if (snapshot.ExternalNoticeCount > 0)
                return SafeFormat(
                    "ritsulib.diagnostics.panel.metaWithExternal",
                    "Framework errors: {0} · Framework warnings: {1} · Other mod notices: {2}",
                    snapshot.FrameworkErrorCount,
                    snapshot.FrameworkWarningCount,
                    snapshot.ExternalNoticeCount);

            return SafeFormat(
                "ritsulib.diagnostics.panel.metaCounts",
                "Framework errors: {0} · Framework warnings: {1}",
                snapshot.FrameworkErrorCount,
                snapshot.FrameworkWarningCount);
        }

        private static PanelContainer CreateStyledCard()
        {
            var card = new PanelContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            card.AddThemeStyleboxOverride("panel", ModSettingsUiFactory.CreateListItemCardStyle());
            return card;
        }

        private static PanelContainer CreateAccentCard(Color accentColor, int leftBorderWidth)
        {
            var card = new PanelContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            var accented = (StyleBoxFlat)ModSettingsUiFactory.CreateListItemCardStyle().Duplicate();
            accented.BorderWidthLeft = leftBorderWidth;
            accented.BorderColor = accentColor;
            card.AddThemeStyleboxOverride("panel", accented);

            return card;
        }

        private static StyleBoxFlat CreateDetailsInsetStyle()
        {
            var theme = RitsuShellTheme.Current;
            return RitsuShellStyleCache.GetOrBuild(theme, "diagnostics.detailsInset", static t => new()
            {
                BgColor = t.Surface.Inset.Bg,
                BorderWidthLeft = 1,
                BorderWidthTop = 1,
                BorderWidthRight = 1,
                BorderWidthBottom = 1,
                BorderColor = t.Surface.Inset.Border,
                CornerRadiusTopLeft = t.Metric.Radius.Default,
                CornerRadiusTopRight = t.Metric.Radius.Default,
                CornerRadiusBottomLeft = t.Metric.Radius.Default,
                CornerRadiusBottomRight = t.Metric.Radius.Default,
            });
        }

        private static Color ResolveIssueHeaderColor(RitsuDiagnosticSeverity severity)
        {
            return severity switch
            {
                RitsuDiagnosticSeverity.Error => RitsuShellTheme.Current.State.Danger,
                RitsuDiagnosticSeverity.Warning => RitsuShellTheme.Current.State.Warning,
                _ => RitsuShellTheme.Current.Text.RichTitle,
            };
        }

        private static VBoxContainer CreateCardBody(PanelContainer card, int horizontalPad = 14, int verticalPad = 10)
        {
            var margin = new MarginContainer();
            margin.AddThemeConstantOverride("margin_left", horizontalPad);
            margin.AddThemeConstantOverride("margin_top", verticalPad);
            margin.AddThemeConstantOverride("margin_right", horizontalPad);
            margin.AddThemeConstantOverride("margin_bottom", verticalPad);
            card.AddChild(margin);

            var box = new VBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            box.AddThemeConstantOverride("separation", 6);
            margin.AddChild(box);
            return box;
        }

        private static Label CreateStyledLabel(string text, int fontSize, Color color, bool bold = false)
        {
            var label = new Label
            {
                Text = text,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            label.AddThemeFontOverride(
                "font",
                bold ? RitsuShellTheme.Current.Font.BodyBold : RitsuShellTheme.Current.Font.Body);
            label.AddThemeFontSizeOverride("font_size", fontSize);
            label.AddThemeColorOverride("font_color", color);
            return label;
        }

        private static void CopyReportToClipboard(Button? copyButton, string originalButtonText)
        {
            try
            {
                var report = RitsuDiagnosticStore.BuildSanitizedReport();
                DisplayServer.ClipboardSet(report);
                try
                {
                    ModSettingsClipboardAccess.InvalidateCache();
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    _ = ex;
                }

                var copiedText = SafeLocalize(
                    "ritsulib.diagnostics.panel.action.copied",
                    "Diagnostic report copied to clipboard.");
                var titleText = SafeLocalize("ritsulib.diagnostics.panel.title", "Runtime diagnostics");
                var toastDispatched = false;
                try
                {
                    var toastEnabled = TryGetToastEnabled();
                    var result = RitsuToastService.TryShowImmediateOnReadyHost(
                        RitsuToastRequest.Info(copiedText, titleText),
                        toastEnabled);
                    toastDispatched = result == RitsuToastDispatchResult.AcceptedByHost;
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    RitsuLibFramework.Logger.Debug(
                        $"[Diagnostics] Toast notification unavailable for copy feedback: {ex.Message}");
                }

                if (!toastDispatched && copyButton != null && IsInstanceValid(copyButton))
                    FlashButtonCopiedLabel(copyButton, originalButtonText);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn($"[Diagnostics] Failed to copy diagnostic report: {ex.Message}");
            }
        }

        private static void FlashButtonCopiedLabel(Button button, string originalText)
        {
            var copiedShort = SafeLocalize("ritsulib.diagnostics.panel.action.copiedShort", "Copied");
            var state = CopyFlashStates.GetOrCreateValue(button);
            var generation = ++state.Generation;
            button.Text = copiedShort;
            var timer = button.GetTree()?.CreateTimer(1.8d);
            if (timer == null)
                return;

            timer.Timeout += () =>
            {
                if (state.Generation == generation && IsInstanceValid(button))
                    button.Text = originalText;
            };
        }

        private static void RefreshLocalizedDiagnosticsForDisplay()
        {
            try
            {
                ModSettingsLocalization.Instance.EnsureLoaded();
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                _ = ex;
            }

            try
            {
                HarmonyInliningProtectionService.PublishActiveAuditDiagnostics();
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                _ = ex;
            }
        }

        private static bool TryGetToastEnabled()
        {
            try
            {
                return RitsuLibSettingsStore.GetToastSettings().Enabled;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                _ = ex;
                return true;
            }
        }

        private static string NormalizeDisplayText(string text)
        {
            return text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').TrimEnd();
        }

        private static string FormatCompactTargetSignature(string targetSignature)
        {
            var trimmed = targetSignature.Trim();
            var openParen = trimmed.IndexOf('(');
            var head = openParen >= 0 ? trimmed[..openParen] : trimmed;
            var lastTopLevelSpace = FindLastTopLevelChar(head, ' ');
            var qualifiedMember = lastTopLevelSpace >= 0 ? head[(lastTopLevelSpace + 1)..] : head;
            var memberDot = FindLastTopLevelChar(qualifiedMember, '.');
            string shortMember;
            if (memberDot <= 0)
            {
                shortMember = CompactGenericSegment(qualifiedMember);
            }
            else
            {
                var methodPart = CompactGenericSegment(qualifiedMember[(memberDot + 1)..]);
                var typePart = qualifiedMember[..memberDot];
                var typeDot = FindLastTopLevelChar(typePart, '.');
                var shortType = CompactGenericSegment(typeDot >= 0 ? typePart[(typeDot + 1)..] : typePart);
                shortMember = $"{shortType}.{methodPart}";
            }

            if (openParen < 0)
                return shortMember;

            var closeParen = trimmed.LastIndexOf(')');
            if (closeParen <= openParen + 1)
                return $"{shortMember}()";

            var paramCount = CountTopLevelParameters(trimmed[(openParen + 1)..closeParen]);
            return $"{shortMember}({paramCount} param{(paramCount == 1 ? string.Empty : "s")})";
        }

        private static string CompactGenericSegment(string segment)
        {
            var genericStart = segment.IndexOf('<');
            return genericStart >= 0 ? $"{segment[..genericStart]}<…>" : segment;
        }

        private static int FindLastTopLevelChar(string text, char target)
        {
            var depth = 0;
            var lastIndex = -1;
            for (var i = 0; i < text.Length; i++)
            {
                var ch = text[i];
                depth = ch switch
                {
                    '<' => depth + 1,
                    '>' when depth > 0 => depth - 1,
                    _ => depth,
                };
                if (depth == 0 && ch == target)
                    lastIndex = i;
            }

            return lastIndex;
        }

        private static int CountTopLevelParameters(string paramSpan)
        {
            if (string.IsNullOrWhiteSpace(paramSpan))
                return 0;

            var depth = 0;
            var count = 1;
            foreach (var ch in paramSpan)
            {
                depth = ch switch
                {
                    '<' or '(' or '[' => depth + 1,
                    '>' or ')' or ']' when depth > 0 => depth - 1,
                    _ => depth,
                };
                if (depth == 0 && ch == ',')
                    count++;
            }

            return count;
        }

        private static void OpenLogsFolder()
        {
            GameCommonFolderOpener.OpenLogsFromUi(
                SafeLocalize("ritsulib.diagnostics.panel.title", "Runtime diagnostics"),
                "[Diagnostics][Panel][OpenLogs]");
        }

        private static void TryOpenDebugLogViewer()
        {
            var url = RitsuDebugLogPipeline.ViewerUrl;
            if (string.IsNullOrWhiteSpace(url))
                return;

            try
            {
                OS.ShellOpen(url);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn($"[Diagnostics] Failed to open debug log viewer '{url}': {ex.Message}");
            }
        }

        private static bool IsCancelEvent(InputEvent @event)
        {
            if (@event.IsEcho())
                return false;

            if (@event is InputEventKey { Pressed: true, Keycode: Key.Escape })
                return true;

            try
            {
                return @event.IsActionPressed(MegaInput.cancel) ||
                       @event.IsActionPressed(MegaInput.pauseAndBack);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                _ = ex;
                return false;
            }
        }

        private bool TryScrollFromInput(InputEvent inputEvent)
        {
            if (_mainScroll == null || !IsInstanceValid(_mainScroll))
                return false;

            return TryGetVerticalScrollDirection(inputEvent, out var direction, out var isPage) &&
                   TryStepScroll(_mainScroll, direction, isPage);
        }

        private static void AttachDetailsScrollNavigation(
            Button toggleButton,
            Control detailsBox,
            ScrollContainer scroll,
            bool isFirstBodyControl,
            bool isLastBodyControl)
        {
            toggleButton.GuiInput += inputEvent =>
            {
                if (!TryGetVerticalScrollDirection(inputEvent, out var direction, out var isPage))
                    return;

                if (!TryScrollExpandedRegion(
                        scroll,
                        detailsBox,
                        direction,
                        isPage,
                        isFirstBodyControl,
                        isLastBodyControl))
                    return;

                toggleButton.AcceptEvent();
            };
        }

        private static bool TryGetVerticalScrollDirection(
            InputEvent inputEvent,
            out int direction,
            out bool isPage)
        {
            direction = 0;
            isPage = false;
            try
            {
                if (inputEvent.IsActionPressed("ui_page_down", true) ||
                    inputEvent is InputEventKey { Pressed: true, Keycode: Key.Pagedown })
                {
                    direction = 1;
                    isPage = true;
                    return true;
                }

                if (inputEvent.IsActionPressed("ui_page_up", true) ||
                    inputEvent is InputEventKey { Pressed: true, Keycode: Key.Pageup })
                {
                    direction = -1;
                    isPage = true;
                    return true;
                }

                if (inputEvent.IsActionPressed("ui_down", true) || inputEvent.IsActionPressed(MegaInput.down, true))
                {
                    direction = 1;
                    return true;
                }

                if (inputEvent.IsActionPressed("ui_up", true) || inputEvent.IsActionPressed(MegaInput.up, true))
                {
                    direction = -1;
                    return true;
                }
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                _ = ex;
            }

            return false;
        }

        private static bool TryScrollExpandedRegion(
            ScrollContainer scroll,
            Control detailsBox,
            int direction,
            bool isPage,
            bool isFirstBodyControl,
            bool isLastBodyControl)
        {
            if (!IsInstanceValid(scroll))
                return false;

            var bar = scroll.GetVScrollBar();
            if (!IsInstanceValid(bar))
                return false;

            var maxScroll = Math.Max(bar.MinValue, bar.MaxValue - bar.Page);
            if (direction > 0)
            {
                if (bar.Value >= maxScroll - 0.5d)
                    return false;

                if (isPage)
                    return TryStepScroll(scroll, direction, true);

                var detailsClippedBelow =
                    IsInstanceValid(detailsBox) &&
                    detailsBox.Visible &&
                    detailsBox.GetGlobalRect().End.Y > scroll.GetGlobalRect().End.Y + 2f;
                if (!detailsClippedBelow && !isLastBodyControl)
                    return false;

                return TryStepScroll(scroll, direction, false);
            }

            if (bar.Value <= bar.MinValue + 0.5d)
                return false;

            if (isPage || isFirstBodyControl)
                return TryStepScroll(scroll, direction, isPage);

            return false;
        }

        private static bool TryStepScroll(ScrollContainer scroll, int direction, bool isPage)
        {
            if (!IsInstanceValid(scroll))
                return false;

            var bar = scroll.GetVScrollBar();
            if (!IsInstanceValid(bar))
                return false;

            var maxScroll = Math.Max(bar.MinValue, bar.MaxValue - bar.Page);
            var step = isPage
                ? Math.Max(ControllerScrollStep, bar.Page * 0.85d)
                : ControllerScrollStep;
            var target = Math.Clamp(bar.Value + direction * step, bar.MinValue, maxScroll);
            if (Math.Abs(target - bar.Value) < 0.5d)
                return false;

            bar.Value = target;
            return true;
        }

        private void RequestClose()
        {
            if (_closeAction != null)
            {
                _closeAction(this);
                return;
            }

            if (NModalContainer.Instance is { } container &&
                IsInstanceValid(container) &&
                ReferenceEquals(container.OpenModal, this))
                container.Clear();
        }

        private void ClearAllChildren()
        {
            foreach (var child in GetChildren())
            {
                RemoveChild(child);
                child.QueueFree();
            }
        }

        private static string SafeLocalize(string key, string fallback)
        {
            try
            {
                return ModSettingsLocalization.Get(key, fallback);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                _ = ex;
                return fallback;
            }
        }

        private static string SafeFormat(string key, string fallback, params object?[] args)
        {
            var template = SafeLocalize(key, fallback);
            try
            {
                return string.Format(template, args);
            }
            catch (FormatException)
            {
                return string.Format(fallback, args);
            }
        }

        private sealed class CopyFlashState
        {
            public int Generation;
        }
    }
}

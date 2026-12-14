using System.Text;
using Godot;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using STS2RitsuLib.Compat;
using STS2RitsuLib.Diagnostics.Logging;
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
        private readonly Action<RitsuDiagnosticsPanel>? _closeAction;
        private Label? _feedbackLabel;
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
                    _feedbackLabel = null;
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
            var snapshot = RitsuDiagnosticStore.GetSnapshot();
            var feedbackLabel = CreateStyledLabel(
                string.Empty,
                14,
                RitsuShellTheme.Current.Text.LabelSecondary);
            feedbackLabel.Visible = false;

            BuildStyledBodySections(presentation.ScrollContent, snapshot);
            presentation.BodyStack.AddChild(feedbackLabel);

            var actionRow = new HBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                Alignment = BoxContainer.AlignmentMode.End,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            actionRow.AddThemeConstantOverride("separation", 10);

            var focusControls = new List<Control>(4);

            var copyButton = new ModSettingsTextButton(
                SafeLocalize("ritsulib.diagnostics.panel.action.copyReport", "Copy report"),
                ModSettingsButtonTone.Normal,
                () => CopyReportToClipboard(feedbackLabel))
            {
                CustomMinimumSize = new(160f, RitsuShellTheme.Current.Metric.Entry.ValueMinHeight),
            };
            actionRow.AddChild(copyButton);
            focusControls.Add(copyButton);

            var logsButton = new ModSettingsTextButton(
                SafeLocalize("ritsulib.diagnostics.panel.action.openLogs", "Open logs folder"),
                ModSettingsButtonTone.Normal,
                OpenLogsFolder)
            {
                CustomMinimumSize = new(170f, RitsuShellTheme.Current.Metric.Entry.ValueMinHeight),
            };
            actionRow.AddChild(logsButton);
            focusControls.Add(logsButton);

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
                focusControls.Add(viewerButton);
            }

            var closeButton = new ModSettingsTextButton(
                SafeLocalize("ritsulib.diagnostics.panel.action.close", "Close"),
                ModSettingsButtonTone.Accent,
                closeAction)
            {
                CustomMinimumSize = new(130f, RitsuShellTheme.Current.Metric.Entry.ValueMinHeight),
            };
            actionRow.AddChild(closeButton);
            focusControls.Add(closeButton);

            presentation.BodyStack.AddChild(actionRow);
            ModSettingsModalHost.WireFocusTrap(presentation.Entry, focusControls, false);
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

            var copyButton = new ModSettingsTextButton(
                SafeLocalize("ritsulib.diagnostics.panel.action.copyReport", "Copy report"),
                ModSettingsButtonTone.Normal,
                () => CopyReportToClipboard(_feedbackLabel))
            {
                CustomMinimumSize = new(108f, 34f),
            };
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

            _feedbackLabel = CreateStyledLabel(
                string.Empty,
                13,
                theme.State.Success);
            _feedbackLabel.Visible = false;
            root.AddChild(_feedbackLabel);

            var scroll = new ScrollContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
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

            BuildStyledBodySections(content, snapshot);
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

            var copyButton = new Button
            {
                Text = SafeLocalize("ritsulib.diagnostics.panel.action.copyReport", "Copy report"),
            };
            copyButton.Pressed += () => CopyReportToClipboard(_feedbackLabel);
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

            _feedbackLabel = new()
            {
                Visible = false,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
            };
            root.AddChild(_feedbackLabel);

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

        private static void BuildStyledBodySections(VBoxContainer content, RitsuDiagnosticSnapshot snapshot)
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
                    content.AddChild(BuildIssueCard(issue));
            }

            if (externalIssues.Length == 0)
                return;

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
                content.AddChild(BuildIssueCard(issue));
        }

        private static Control BuildIssueCard(RitsuDiagnosticIssue issue)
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
                    issue.Summary,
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
                    SafeFormat("ritsulib.diagnostics.panel.issue.target", "Target: {0}", issue.TargetSignature),
                    13,
                    RitsuShellTheme.Current.Text.LabelSecondary));

            if (!string.IsNullOrWhiteSpace(issue.TechnicalDetails) &&
                !string.Equals(issue.TechnicalDetails.Trim(), issue.TargetSignature?.Trim(),
                    StringComparison.Ordinal) &&
                !string.Equals(issue.TechnicalDetails.Trim(), issue.Summary.Trim(), StringComparison.Ordinal))
            {
                var detailsBox = new PanelContainer
                {
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                };
                detailsBox.AddThemeStyleboxOverride("panel", CreateDetailsInsetStyle());
                var detailsMargin = new MarginContainer();
                detailsMargin.AddThemeConstantOverride("margin_left", 10);
                detailsMargin.AddThemeConstantOverride("margin_top", 8);
                detailsMargin.AddThemeConstantOverride("margin_right", 10);
                detailsMargin.AddThemeConstantOverride("margin_bottom", 8);
                detailsMargin.AddChild(CreateStyledLabel(
                    issue.TechnicalDetails,
                    12,
                    RitsuShellTheme.Current.Text.RichSecondary));
                detailsBox.AddChild(detailsMargin);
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

            return sb.ToString().TrimEnd();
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

        private static void CopyReportToClipboard(Label? feedbackLabel)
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
                if (feedbackLabel != null && IsInstanceValid(feedbackLabel))
                {
                    feedbackLabel.Text = copiedText;
                    feedbackLabel.Visible = true;
                }

                if (!RitsuLibFramework.IsExecutionHalted)
                    RitsuToastService.ShowInfo(
                        copiedText,
                        SafeLocalize("ritsulib.diagnostics.panel.title", "Runtime diagnostics"));
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn($"[Diagnostics] Failed to copy diagnostic report: {ex.Message}");
            }
        }

        private static void OpenLogsFolder()
        {
            GameCommonFolderOpener.OpenLogsWithoutToast("[Diagnostics][Panel][OpenLogs]");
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

            var direction = 0;
            try
            {
                if (inputEvent.IsActionPressed("ui_down") || inputEvent.IsActionPressed(MegaInput.down))
                    direction = 1;
                else if (inputEvent.IsActionPressed("ui_up") || inputEvent.IsActionPressed(MegaInput.up))
                    direction = -1;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                _ = ex;
                return false;
            }

            if (direction == 0)
                return false;

            var bar = _mainScroll.GetVScrollBar();
            if (!IsInstanceValid(bar))
                return false;

            bar.Value = Math.Clamp(bar.Value + direction * ControllerScrollStep, bar.MinValue, bar.MaxValue);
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
    }
}

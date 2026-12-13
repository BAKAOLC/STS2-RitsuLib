using System.Text;
using Godot;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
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

        private void BuildStyledUi()
        {
            var snapshot = RitsuDiagnosticStore.GetSnapshot();

            var viewportMargin = new MarginContainer
            {
                MouseFilter = MouseFilterEnum.Ignore,
            };
            viewportMargin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            viewportMargin.AddThemeConstantOverride("margin_left", 32);
            viewportMargin.AddThemeConstantOverride("margin_top", 28);
            viewportMargin.AddThemeConstantOverride("margin_right", 32);
            viewportMargin.AddThemeConstantOverride("margin_bottom", 28);
            AddChild(viewportMargin);

            var panel = new PanelContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Stop,
            };
            panel.AddThemeStyleboxOverride(
                "panel",
                RitsuShellPanelStyles.CreateFramedSurface(
                    RitsuShellTheme.Current.Surface.Content,
                    RitsuShellTheme.Current.Metric.Radius.Default));
            viewportMargin.AddChild(panel);

            var margin = new MarginContainer();
            margin.AddThemeConstantOverride("margin_left", 24);
            margin.AddThemeConstantOverride("margin_top", 22);
            margin.AddThemeConstantOverride("margin_right", 24);
            margin.AddThemeConstantOverride("margin_bottom", 20);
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

            var title = CreateStyledLabel(
                SafeLocalize("ritsulib.diagnostics.panel.title", "Runtime diagnostics"),
                26,
                RitsuShellTheme.Current.Text.RichTitle,
                true);
            title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            header.AddChild(title);

            var copyButton = new ModSettingsTextButton(
                SafeLocalize("ritsulib.diagnostics.panel.action.copyReport", "Copy report"),
                ModSettingsButtonTone.Normal,
                () => CopyReportToClipboard(_feedbackLabel))
            {
                CustomMinimumSize = new(160f, RitsuShellTheme.Current.Metric.Entry.ValueMinHeight),
            };
            header.AddChild(copyButton);

            var logsButton = new ModSettingsTextButton(
                SafeLocalize("ritsulib.diagnostics.panel.action.openLogs", "Open logs folder"),
                ModSettingsButtonTone.Normal,
                OpenLogsFolder)
            {
                CustomMinimumSize = new(170f, RitsuShellTheme.Current.Metric.Entry.ValueMinHeight),
            };
            header.AddChild(logsButton);

            if (!string.IsNullOrWhiteSpace(RitsuDebugLogPipeline.ViewerUrl))
            {
                var viewerButton = new ModSettingsTextButton(
                    SafeLocalize("ritsulib.diagnostics.panel.action.openLogViewer", "Open log viewer"),
                    ModSettingsButtonTone.Normal,
                    TryOpenDebugLogViewer)
                {
                    CustomMinimumSize = new(170f, RitsuShellTheme.Current.Metric.Entry.ValueMinHeight),
                };
                header.AddChild(viewerButton);
            }

            var closeButton = new ModSettingsTextButton(
                SafeLocalize("ritsulib.diagnostics.panel.action.close", "Close"),
                ModSettingsButtonTone.Accent,
                RequestClose)
            {
                CustomMinimumSize = new(130f, RitsuShellTheme.Current.Metric.Entry.ValueMinHeight),
            };
            header.AddChild(closeButton);
            DefaultFocusedControl = closeButton;
            root.AddChild(header);

            _feedbackLabel = CreateStyledLabel(
                string.Empty,
                14,
                RitsuShellTheme.Current.Text.LabelSecondary);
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
            ModSettingsUiControlTheming.ApplySettingsScrollContainerTheme(scroll);
            _mainScroll = scroll;

            var scrollMargin = new MarginContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            scrollMargin.AddThemeConstantOverride(
                "margin_right",
                ModSettingsUiControlTheming.ResolveSettingsScrollContentRightGutter(scroll));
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
            var statusCard = CreateStyledCard();
            var statusBox = CreateCardBody(statusCard);
            Color statusColor = snapshot.IsFrameworkHalted
                ? new(1f, 0.48f, 0.44f)
                : snapshot.ErrorCount > 0 || snapshot.WarningCount > 0
                    ? new(1f, 0.78f, 0.36f)
                    : new(0.55f, 0.9f, 0.62f);

            statusBox.AddChild(CreateStyledLabel(FormatStatusHeadline(snapshot), 19, statusColor, true));
            statusBox.AddChild(CreateStyledLabel(
                FormatMetaLine(snapshot),
                14,
                RitsuShellTheme.Current.Text.LabelSecondary));
            if (!string.IsNullOrWhiteSpace(snapshot.FrameworkFailureSummary))
                statusBox.AddChild(CreateStyledLabel(
                    snapshot.FrameworkFailureSummary,
                    15,
                    RitsuShellTheme.Current.Text.RichBody));
            content.AddChild(statusCard);

            if (snapshot.RollbackSummary is { } rollback)
            {
                var rollbackCard = CreateStyledCard();
                var rollbackBox = CreateCardBody(rollbackCard);
                rollbackBox.AddChild(CreateStyledLabel(
                    SafeLocalize("ritsulib.diagnostics.panel.rollback.title", "Patch rollback summary"),
                    17,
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
                    15,
                    RitsuShellTheme.Current.Text.RichBody));

                if (rollback.HasIncompleteOrUncertainRollback)
                    rollbackBox.AddChild(CreateStyledLabel(
                        SafeLocalize(
                            "ritsulib.diagnostics.panel.rollback.restartAdvice",
                            "Rollback was incomplete or uncertain. Restart the game after resolving conflicting mods."),
                        15,
                        new(1f, 0.68f, 0.38f),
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

            content.AddChild(CreateStyledLabel(
                SafeLocalize("ritsulib.diagnostics.panel.issues.title", "Recorded issues"),
                18,
                RitsuShellTheme.Current.Text.RichTitle,
                true));

            if (snapshot.Issues.Count == 0)
            {
                var emptyCard = CreateStyledCard();
                var emptyBox = CreateCardBody(emptyCard);
                emptyBox.AddChild(CreateStyledLabel(
                    SafeLocalize(
                        "ritsulib.diagnostics.panel.issues.empty",
                        "No runtime issues have been recorded in this session."),
                    15,
                    RitsuShellTheme.Current.Text.LabelSecondary));
                content.AddChild(emptyCard);
                return;
            }

            foreach (var issue in snapshot.Issues)
            {
                var card = CreateStyledCard();
                var body = CreateCardBody(card);
                var headerColor = ResolveIssueHeaderColor(issue.Severity);
                var countSuffix = issue.Count > 1 ? $" (x{issue.Count})" : string.Empty;
                body.AddChild(CreateStyledLabel(
                    $"[{issue.Severity}/{issue.Category}/{issue.Confidence}] {issue.Title}{countSuffix}",
                    16,
                    headerColor,
                    true));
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
                        14,
                        new(1f, 0.82f, 0.52f)));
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
                        RitsuShellTheme.Current.Text.RichSecondary));

                if (!string.IsNullOrWhiteSpace(issue.TechnicalDetails))
                    body.AddChild(CreateStyledLabel(
                        issue.TechnicalDetails,
                        12,
                        RitsuShellTheme.Current.Text.RichSecondary));

                content.AddChild(card);
            }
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

            if (snapshot.ErrorCount > 0 || snapshot.WarningCount > 0)
                return SafeFormat(
                    "ritsulib.diagnostics.panel.status.warning",
                    "Framework status: Active with warnings ({0} error(s), {1} warning(s))",
                    snapshot.ErrorCount,
                    snapshot.WarningCount);

            return SafeLocalize(
                "ritsulib.diagnostics.panel.status.healthy",
                "Framework status: Healthy");
        }

        private static string FormatMetaLine(RitsuDiagnosticSnapshot snapshot)
        {
            var droppedTotal = snapshot.DroppedIssueCount + snapshot.DroppedExceptionEvents;
            return droppedTotal > 0
                ? SafeFormat(
                    "ritsulib.diagnostics.panel.metaDropped",
                    "RitsuLib v{0} (compat {1}) · Recorded issues: {2} · Dropped events: {3}",
                    Const.Version,
                    RitsuLibFramework.GetCompatBranchLabel(),
                    snapshot.TotalIssueCount,
                    droppedTotal)
                : SafeFormat(
                    "ritsulib.diagnostics.panel.meta",
                    "RitsuLib v{0} (compat {1}) · Recorded issues: {2}",
                    Const.Version,
                    RitsuLibFramework.GetCompatBranchLabel(),
                    snapshot.TotalIssueCount);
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

        private static Color ResolveIssueHeaderColor(RitsuDiagnosticSeverity severity)
        {
            return severity switch
            {
                RitsuDiagnosticSeverity.Error => new(1f, 0.52f, 0.48f),
                RitsuDiagnosticSeverity.Warning => new(1f, 0.8f, 0.4f),
                _ => RitsuShellTheme.Current.Text.RichTitle,
            };
        }

        private static VBoxContainer CreateCardBody(PanelContainer card)
        {
            var margin = new MarginContainer();
            margin.AddThemeConstantOverride("margin_left", 14);
            margin.AddThemeConstantOverride("margin_top", 10);
            margin.AddThemeConstantOverride("margin_right", 14);
            margin.AddThemeConstantOverride("margin_bottom", 10);
            card.AddChild(margin);

            var box = new VBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            box.AddThemeConstantOverride("separation", 5);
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

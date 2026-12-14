using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Nodes;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Ui.Overlay;
using STS2RitsuLib.Ui.Shell;
using STS2RitsuLib.Ui.Shell.Theme;
using STS2RitsuLib.Ui.Toast;

namespace STS2RitsuLib.Telemetry.Integration
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Shows the telemetry consent notification on the first main menu and starts delivery of authorized
    ///         startup data.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         首次进入主菜单时显示遥测授权通知，并开始投递已获授权的启动数据。
    ///     </para>
    /// </summary>
    internal static class TelemetryConsentPromptCoordinator
    {
        private static bool _handledFirstMainMenu;

        /// <summary>
        ///     <para xml:lang="en">Runs the first-main-menu flow at most once per process.</para>
        ///     <para xml:lang="zh-CN">每个进程最多运行一次首次主菜单流程。</para>
        /// </summary>
        internal static void TryRunFirstMainMenuFlow()
        {
            if (_handledFirstMainMenu)
                return;

            _handledFirstMainMenu = true;
            TelemetryRuntime.RefreshStartupModInventorySnapshot(nameof(MainMenuReadyEvent));
            TelemetryRuntime.ReplayStartupSnapshotToAuthorizedApplicants();

            var pending = TelemetryRegistry.GetApplicants()
                .Where(applicant => TelemetryConsentStore.GetApplicantConsent(applicant.ApplicantId).Consent ==
                                    TelemetryConsentState.Unknown)
                .ToArray();

            if (pending.Length == 0)
            {
                RitsuLibFramework.Logger.Debug(
                    "[Telemetry] No pending first-run consent prompt; flushing authorized startup telemetry.");
                TelemetryTaskRunner.Forget(TelemetryQueue.FlushAllAsync(), "flush_all_after_startup");
                return;
            }

            var host = ResolveHostNode();
            if (host == null)
            {
                RitsuLibFramework.Logger.Warn(
                    "[Telemetry] Cannot show consent prompt: no active Godot scene tree host was found.");
                return;
            }

            RitsuLibFramework.Logger.Debug(
                $"[Telemetry] Showing persistent consent toast for {pending.Length} applicant(s).");
            ShowPendingConsentToast();
        }

        private static void ShowPendingConsentToast()
        {
            var pending = ResolvePendingApplicants();
            if (pending.Length == 0)
                return;

            RitsuToastService.Show(new(
                string.Format(
                    L("ritsulib.telemetry.toast.body", "{0} telemetry applicant(s) need review."),
                    pending.Length),
                L("ritsulib.telemetry.toast.title", "Telemetry permission"),
                null,
                RitsuToastLevel.Warning,
                null,
                ShowPendingConsentPrompt)
            {
                IsPersistent = true,
            });
        }

        private static void ShowPendingConsentPrompt()
        {
            var pending = ResolvePendingApplicants();
            if (pending.Length == 0)
                return;

            var applicant = pending[0];
            var host = ResolveHostNode();
            if (host == null)
            {
                RitsuLibFramework.Logger.Warn(
                    "[Telemetry] Cannot show consent prompt: no active Godot scene tree host was found.");
                return;
            }

            RitsuLibFramework.Logger.Debug(
                $"[Telemetry] Showing consent prompt for applicant '{applicant.ApplicantId}'.");
            ShowApplicantConsentModal(host, applicant);
        }

        private static void ShowApplicantConsentModal(Node host, TelemetryApplicant applicant)
        {
            var sharedContributions = TelemetryRegistry.GetRequestedSharedContributions(applicant);
            var selectedRequests = new HashSet<string>(
                applicant.Requests.Select(static r => r.RequestId),
                StringComparer.OrdinalIgnoreCase);
            var selectedShared = new HashSet<(string ContributorModId, string ContributionId)>(
                sharedContributions.Select(static p => (p.ContributorModId, p.ContributionId)),
                SharedSourceComparer.Instance);
            var totalCount = applicant.Requests.Count + sharedContributions.Count;
            bool customized;
            var completed = false;

            var presentation = ModSettingsModalHost.Open(
                host,
                "RitsuTelemetryConsentModal",
                L("ritsulib.telemetry.prompt.title", "Telemetry consent"),
                BuildPromptBody(applicant, sharedContributions, selectedRequests, selectedShared, false),
                "components.modal.layout.panel",
                new(620f, 0f),
                12,
                false,
                (entry, _) => Dismiss(entry));

            var bodyLabel = presentation.ScrollContent.GetChildren().OfType<MegaRichTextLabel>().FirstOrDefault();

            var footer = new HBoxContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            footer.AddThemeConstantOverride("separation", 8);
            presentation.BodyStack.AddChild(footer);

            var focusControls = new List<Control>(3);
            var rejectBtn = new ModSettingsTextButton(
                L("ritsulib.telemetry.prompt.rejectShort", "Reject"),
                ModSettingsButtonTone.Danger,
                () => Reject(presentation.Entry))
            {
                CustomMinimumSize = new(104f, 36f),
                SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd,
            };

            var allowButton = new ModSettingsTextButton(
                L("ritsulib.telemetry.prompt.allowShort", "Allow"),
                ModSettingsButtonTone.Accent,
                () => ConfirmSelection(presentation.Entry))
            {
                CustomMinimumSize = new(104f, 36f),
                SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd,
            };

            if (applicant.Requests.Count > 0)
            {
                var customizeBtn = CreateIconActionButton(
                    RitsuDebugToolsGlyph.Sliders,
                    L("ritsulib.telemetry.prompt.customize", "Customize options"),
                    ModSettingsButtonTone.Normal,
                    () => ShowCustomizeOptionsModal(
                        host,
                        applicant,
                        sharedContributions,
                        selectedRequests,
                        selectedShared,
                        () =>
                        {
                            customized = !IsAllSelected(applicant, sharedContributions, selectedRequests,
                                selectedShared);
                            RefreshPromptSummary();
                        },
                        () => ConfirmSelection(presentation.Entry)));
                footer.AddChild(customizeBtn);
                focusControls.Add(customizeBtn);
            }

            footer.AddChild(new Control
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            });

            footer.AddChild(rejectBtn);
            focusControls.Add(rejectBtn);
            footer.AddChild(allowButton);
            focusControls.Add(allowButton);

            ModSettingsModalHost.WireFocusTrap(presentation.Entry, focusControls, false);
            ModSettingsModalHost.FocusDeferred(allowButton);
            return;

            void RefreshPromptSummary()
            {
                var activeCount =
                    CountEffectiveSelection(applicant, sharedContributions, selectedRequests, selectedShared);
                if (bodyLabel != null && GodotObject.IsInstanceValid(bodyLabel))
                {
                    bodyLabel.Text = BuildPromptBody(
                        applicant,
                        sharedContributions,
                        selectedRequests,
                        selectedShared,
                        customized);
                    presentation.RefreshScrollLayout();
                }

                if (!GodotObject.IsInstanceValid(allowButton))
                    return;

                allowButton.Text = !customized
                    ? L("ritsulib.telemetry.prompt.allowShort", "Allow")
                    : selectedRequests.Count == 0
                        ? L("ritsulib.telemetry.prompt.rejectShort", "Reject")
                        : string.Format(
                            L("ritsulib.telemetry.prompt.allowSelected", "Allow ({0}/{1})"),
                            activeCount,
                            totalCount);
            }

            void ConfirmSelection(ModSettingsModalHost.ModalEntry entry)
            {
                if (completed)
                    return;
                completed = true;
                try
                {
                    var effectiveShared = sharedContributions
                        .Where(p => selectedShared.Contains((p.ContributorModId, p.ContributionId)) &&
                                    TelemetryRegistry.HasMatchingRequest(applicant, p, r =>
                                        selectedRequests.Contains(r.RequestId)))
                        .Select(static p => (p.ContributorModId, p.ContributionId));
                    TelemetryConsentStore.SetApplicantSelections(
                        applicant.ApplicantId,
                        selectedRequests,
                        effectiveShared);
                    RitsuLibFramework.Logger.Info(
                        $"[Telemetry] User saved first-run telemetry selection for applicant '{applicant.ApplicantId}' " +
                        $"({selectedRequests.Count}/{applicant.Requests.Count} request(s)).");
                }
                finally
                {
                    ModSettingsModalHost.Close(entry);
                    ShowPendingConsentToast();
                }
            }

            void Reject(ModSettingsModalHost.ModalEntry entry)
            {
                if (completed)
                    return;
                completed = true;
                try
                {
                    DenyApplicant(applicant);
                }
                finally
                {
                    ModSettingsModalHost.Close(entry);
                }
            }

            void Dismiss(ModSettingsModalHost.ModalEntry entry)
            {
                if (completed)
                    return;
                completed = true;
                ModSettingsModalHost.Close(entry);
                ShowPendingConsentToast();
            }
        }

        private static void ShowCustomizeOptionsModal(
            Node host,
            TelemetryApplicant applicant,
            IReadOnlyList<ITelemetryContributionProvider> sharedContributions,
            HashSet<string> selectedRequests,
            HashSet<(string ContributorModId, string ContributionId)> selectedShared,
            Action onBack,
            Action onApply)
        {
            var presentation = ModSettingsModalHost.Open(
                host,
                "RitsuTelemetryCustomizeModal",
                $"{applicant.ResolveDisplayName()} — {L("ritsulib.telemetry.prompt.customizeTitle", "Configure telemetry options")}",
                L(
                    "ritsulib.telemetry.prompt.customizeIntro",
                    "All options are enabled by default. Turn off any item you do not want to share."),
                "components.modal.layout.panel",
                new(640f, 0f),
                10,
                true,
                (entry, _) => CloseBack(entry));

            var focusControls = new List<Control>();
            var sharedRows =
                new List<(ITelemetryContributionProvider Provider, ModSettingsToggleControl Toggle, PanelContainer Card
                    )>();
            var applyBtn = new ModSettingsTextButton(
                L("ritsulib.telemetry.prompt.applySelection", "Apply"),
                ModSettingsButtonTone.Accent,
                () =>
                {
                    ModSettingsModalHost.Close(presentation.Entry);
                    onApply();
                })
            {
                CustomMinimumSize = new(112f, 36f),
                SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd,
            };

            var requestCountByCategory = applicant.Requests
                .GroupBy(static r => r.Category)
                .ToDictionary(static g => g.Key, static g => g.Count());

            foreach (var request in applicant.Requests)
            {
                var requestId = request.RequestId;
                var label = FormatRequestHeading(request, requestCountByCategory);
                var toggle = CreateCompactSwitch(
                    selectedRequests.Contains(requestId),
                    enabled =>
                    {
                        if (enabled)
                            selectedRequests.Add(requestId);
                        else
                            selectedRequests.Remove(requestId);
                        RefreshDependentControls();
                    });
                presentation.ScrollContent.AddChild(
                    CreateOptionCard(label, request.ResolveDescription(), toggle));
                focusControls.Add(toggle);
            }

            if (sharedContributions.Count > 0)
            {
                var sharedHeading = ModSettingsUiFactory.CreateHeaderLabel(
                    L("ritsulib.telemetry.section.shared.title", "Additional shared data sources"),
                    16,
                    HorizontalAlignment.Left,
                    null,
                    RitsuShellTheme.Current.Text.RichTitle);
                sharedHeading.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                RitsuShellThemeBinding.Attach(sharedHeading, theme => sharedHeading.Modulate = theme.Text.RichTitle);
                presentation.ScrollContent.AddChild(sharedHeading);

                foreach (var provider in sharedContributions)
                {
                    var key = (provider.ContributorModId, provider.ContributionId);
                    var toggle = CreateCompactSwitch(
                        selectedShared.Contains(key),
                        enabled =>
                        {
                            if (enabled)
                                selectedShared.Add(key);
                            else
                                selectedShared.Remove(key);
                        });
                    var card = CreateOptionCard(
                        $"{provider.ContributorModId}/{provider.ContributionId}",
                        ResolveCategory(provider.Category),
                        toggle);
                    presentation.ScrollContent.AddChild(card);
                    sharedRows.Add((provider, toggle, card));
                    focusControls.Add(toggle);
                }
            }

            var footer = new HBoxContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            footer.AddThemeConstantOverride("separation", 8);
            presentation.BodyStack.AddChild(footer);

            var backBtn = CreateIconActionButton(
                RitsuDebugToolsGlyph.ChevronLeft,
                L("button.back", "Back"),
                ModSettingsButtonTone.Normal,
                () => CloseBack(presentation.Entry));
            footer.AddChild(backBtn);
            focusControls.Add(backBtn);

            footer.AddChild(new Control
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            });

            footer.AddChild(applyBtn);
            focusControls.Add(applyBtn);

            RefreshDependentControls();
            ModSettingsModalHost.WireFocusTrap(presentation.Entry, focusControls, true);
            presentation.RefreshScrollLayout();
            ModSettingsModalHost.FocusDeferred(applyBtn);
            return;

            void RefreshDependentControls()
            {
                var disabledTip = L(
                    "ritsulib.telemetry.shared.requiresRequest",
                    "Enable a matching data request above first.");
                foreach (var (provider, toggle, card) in sharedRows)
                {
                    var canEnable = TelemetryRegistry.HasMatchingRequest(applicant, provider,
                        r => selectedRequests.Contains(r.RequestId));
                    toggle.Disabled = !canEnable;
                    toggle.Modulate = canEnable ? Colors.White : new(1f, 1f, 1f, 0.45f);
                    card.TooltipText = canEnable ? string.Empty : disabledTip;
                    toggle.SetValue(canEnable &&
                                    selectedShared.Contains((provider.ContributorModId, provider.ContributionId)));
                }

                if (!GodotObject.IsInstanceValid(applyBtn))
                    return;

                var hasAny = selectedRequests.Count > 0;
                applyBtn.Text = hasAny
                    ? L("ritsulib.telemetry.prompt.applySelection", "Apply")
                    : L("ritsulib.telemetry.prompt.rejectShort", "Reject");
            }

            void CloseBack(ModSettingsModalHost.ModalEntry entry)
            {
                ModSettingsModalHost.Close(entry);
                onBack();
            }
        }

        private static ModSettingsToggleControl CreateCompactSwitch(bool initialValue, Action<bool> onChanged)
        {
            return new(initialValue, onChanged)
            {
                CustomMinimumSize = new(56f, 32f),
                SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            };
        }

        private static PanelContainer CreateOptionCard(string title, string description, Control control)
        {
            var card = new PanelContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Pass,
            };
            var row = new HBoxContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            row.AddThemeConstantOverride("separation", 12);
            card.AddChild(row);

            var textStack = new VBoxContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            textStack.AddThemeConstantOverride("separation", 2);
            row.AddChild(textStack);

            var titleLabel = new Label
            {
                Text = title,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            textStack.AddChild(titleLabel);

            Label? descLabel = null;
            if (!string.IsNullOrWhiteSpace(description))
            {
                descLabel = new()
                {
                    Text = description,
                    AutowrapMode = TextServer.AutowrapMode.WordSmart,
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                };
                textStack.AddChild(descLabel);
            }

            row.AddChild(control);

            RitsuShellThemeBinding.Attach(card, theme =>
            {
                card.AddThemeStyleboxOverride("panel", RitsuShellStyleCache.GetOrBuild(theme, "telemetry.optionCard",
                    t =>
                        new()
                        {
                            BgColor = t.Surface.Entry.Bg,
                            BorderColor = t.Surface.Entry.Border,
                            BorderWidthLeft = 1,
                            BorderWidthTop = 1,
                            BorderWidthRight = 1,
                            BorderWidthBottom = 1,
                            CornerRadiusTopLeft = t.Metric.Radius.Default,
                            CornerRadiusTopRight = t.Metric.Radius.Default,
                            CornerRadiusBottomRight = t.Metric.Radius.Default,
                            CornerRadiusBottomLeft = t.Metric.Radius.Default,
                            ContentMarginLeft = 12f,
                            ContentMarginTop = 8f,
                            ContentMarginRight = 10f,
                            ContentMarginBottom = 8f,
                        }));
                titleLabel.AddThemeFontOverride("font", theme.Font.BodyBold);
                titleLabel.AddThemeFontSizeOverride("font_size", 15);
                titleLabel.AddThemeColorOverride("font_color", theme.Text.LabelPrimary);
                if (descLabel != null)
                {
                    descLabel.AddThemeFontOverride("font", theme.Font.Body);
                    descLabel.AddThemeFontSizeOverride("font_size", 14);
                    descLabel.AddThemeColorOverride("font_color", theme.Text.LabelSecondary);
                }
            }, applyImmediately: true);

            return card;
        }

        private static RitsuDebugToolsIconButton CreateIconActionButton(
            RitsuDebugToolsGlyph glyph,
            string tooltip,
            ModSettingsButtonTone tone,
            Action onPressed)
        {
            var button = new RitsuDebugToolsIconButton(36f, 36f)
            {
                SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin,
            };
            button.Pressed += onPressed;
            RitsuShellThemeBinding.Attach(button, theme =>
            {
                var fg = tone switch
                {
                    ModSettingsButtonTone.Accent => theme.Component.TextButton.Accent.Fg,
                    ModSettingsButtonTone.Danger => theme.Component.TextButton.Danger.Fg,
                    _ => theme.Component.TextButton.Neutral.Fg,
                };
                button.Configure(RitsuDebugToolsIcons.Get(glyph, 18, fg), tooltip, tone);
            }, applyImmediately: true);
            return button;
        }

        private static TelemetryApplicant[] ResolvePendingApplicants()
        {
            return
            [
                .. TelemetryRegistry.GetApplicants()
                    .Where(applicant => TelemetryConsentStore.GetApplicantConsent(applicant.ApplicantId).Consent ==
                                        TelemetryConsentState.Unknown),
            ];
        }

        private static void DenyApplicant(TelemetryApplicant applicant)
        {
            TelemetryConsentStore.SetApplicantConsent(applicant.ApplicantId, TelemetryConsentState.Denied);
            TelemetryQueue.ClearApplicant(applicant.ApplicantId);

            RitsuLibFramework.Logger.Info(
                $"[Telemetry] User rejected first-run telemetry consent for applicant '{applicant.ApplicantId}'.");
            ShowPendingConsentToast();
        }

        private static string BuildPromptBody(
            TelemetryApplicant applicant,
            IReadOnlyList<ITelemetryContributionProvider> sharedContributions,
            HashSet<string> selectedRequests,
            HashSet<(string ContributorModId, string ContributionId)> selectedShared,
            bool showSelectionMarkers)
        {
            var lines = new List<string>
            {
                L(
                    "ritsulib.telemetry.prompt.bodyIntro",
                    "This mod requests permission to send telemetry to its fixed endpoint. Startup information has already been sampled locally and will only be sent after consent."),
                "",
                $"{applicant.ResolveDisplayName()} ({applicant.ApplicantId})",
                string.Format(
                    L("ritsulib.telemetry.prompt.endpoint", "Endpoint: {0}"),
                    applicant.Adapter.EndpointDescription),
            };

            var requestCountByCategory = applicant.Requests
                .GroupBy(static r => r.Category)
                .ToDictionary(static g => g.Key, static g => g.Count());

            lines.AddRange(applicant.Requests.Select(request =>
            {
                var heading = FormatRequestHeading(request, requestCountByCategory);
                if (!showSelectionMarkers)
                    return string.Format(
                        L("ritsulib.telemetry.prompt.requestLine", "- {0}: {1}"),
                        heading,
                        request.ResolveDescription());

                var mark = selectedRequests.Contains(request.RequestId) ? "✓" : "×";
                return string.Format(
                    L("ritsulib.telemetry.request.lineStatus", "{0} {1}: {2}"),
                    mark,
                    heading,
                    request.ResolveDescription());
            }));

            if (sharedContributions.Count > 0)
            {
                lines.Add("");
                lines.Add(L("ritsulib.telemetry.prompt.shared.heading", "Additional shared data sources:"));
                lines.AddRange(sharedContributions.Select(provider =>
                {
                    var active = selectedShared.Contains((provider.ContributorModId, provider.ContributionId)) &&
                                 TelemetryRegistry.HasMatchingRequest(applicant, provider,
                                     r => selectedRequests.Contains(r.RequestId));
                    var prefix = showSelectionMarkers ? active ? "✓" : "×" : "-";
                    return string.Format(
                        L("ritsulib.telemetry.shared.lineStatus", "{0} {1}/{2} ({3})"),
                        prefix,
                        provider.ContributorModId,
                        provider.ContributionId,
                        ResolveCategory(provider.Category));
                }));
            }

            lines.Add("");

            lines.Add(L(
                "ritsulib.telemetry.prompt.footer",
                "You can manage each applicant later from RitsuLib > Telemetry."));
            return string.Join("\n", lines);
        }

        private static bool IsAllSelected(
            TelemetryApplicant applicant,
            IReadOnlyList<ITelemetryContributionProvider> sharedContributions,
            HashSet<string> selectedRequests,
            HashSet<(string ContributorModId, string ContributionId)> selectedShared)
        {
            return applicant.Requests.All(r => selectedRequests.Contains(r.RequestId)) &&
                   sharedContributions.All(p => selectedShared.Contains((p.ContributorModId, p.ContributionId)));
        }

        private static int CountEffectiveSelection(
            TelemetryApplicant applicant,
            IReadOnlyList<ITelemetryContributionProvider> sharedContributions,
            HashSet<string> selectedRequests,
            HashSet<(string ContributorModId, string ContributionId)> selectedShared)
        {
            var requestCount = applicant.Requests.Count(r => selectedRequests.Contains(r.RequestId));
            var sharedCount = sharedContributions.Count(p =>
                selectedShared.Contains((p.ContributorModId, p.ContributionId)) &&
                TelemetryRegistry.HasMatchingRequest(applicant, p, r => selectedRequests.Contains(r.RequestId)));
            return requestCount + sharedCount;
        }

        private static string FormatRequestHeading(
            TelemetryRequest request,
            IReadOnlyDictionary<TelemetryDataCategory, int> countByCategory)
        {
            var categoryName = ResolveCategory(request.Category);
            if (request.Category == TelemetryDataCategory.Custom ||
                (countByCategory.TryGetValue(request.Category, out var count) && count > 1))
                return $"{categoryName} ({request.RequestId})";
            return categoryName;
        }

        private static Node? ResolveHostNode()
        {
            if (NGame.Instance != null)
                return NGame.Instance;

            return Engine.GetMainLoop() is SceneTree tree ? tree.Root : null;
        }

        private static string L(string key, string fallback)
        {
            return ModSettingsLocalization.Get(key, fallback);
        }

        private static string ResolveCategory(TelemetryDataCategory category)
        {
            return L($"ritsulib.telemetry.category.{category}", category.ToString());
        }

        private sealed class SharedSourceComparer : IEqualityComparer<(string ContributorModId, string ContributionId)>
        {
            internal static readonly SharedSourceComparer Instance = new();

            public bool Equals(
                (string ContributorModId, string ContributionId) x,
                (string ContributorModId, string ContributionId) y)
            {
                return string.Equals(x.ContributorModId, y.ContributorModId, StringComparison.OrdinalIgnoreCase) &&
                       string.Equals(x.ContributionId, y.ContributionId, StringComparison.OrdinalIgnoreCase);
            }

            public int GetHashCode((string ContributorModId, string ContributionId) obj)
            {
                return HashCode.Combine(
                    StringComparer.OrdinalIgnoreCase.GetHashCode(obj.ContributorModId),
                    StringComparer.OrdinalIgnoreCase.GetHashCode(obj.ContributionId));
            }
        }
    }
}

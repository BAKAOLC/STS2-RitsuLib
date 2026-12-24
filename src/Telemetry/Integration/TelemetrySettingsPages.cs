using Godot;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Ui.Overlay;
using STS2RitsuLib.Ui.Shell.Theme;
using STS2RitsuLib.Utils.Persistence;

namespace STS2RitsuLib.Telemetry.Integration
{
    /// <summary>
    ///     <para xml:lang="en">Registers the single-page telemetry permission manager.</para>
    ///     <para xml:lang="zh-CN">注册单页遥测权限管理界面。</para>
    /// </summary>
    internal static class TelemetrySettingsPages
    {
        private const string RootPageId = "telemetry";
        private static readonly Lock Sync = new();
        private static bool _rootRegistered;

        /// <summary>
        ///     <para xml:lang="en">Ensures that the telemetry settings page is registered.</para>
        ///     <para xml:lang="zh-CN">确保遥测设置页面已注册。</para>
        /// </summary>
        internal static void EnsureRootPage()
        {
            var shouldRegister = false;
            lock (Sync)
            {
                if (!_rootRegistered)
                {
                    _rootRegistered = true;
                    shouldRegister = true;
                }
            }

            if (!shouldRegister)
                return;

            try
            {
                RegisterAllPages();
            }
            catch
            {
                lock (Sync)
                {
                    _rootRegistered = false;
                }

                throw;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Re-registers the telemetry settings page after an applicant is registered.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册申请方后重新注册遥测设置页面。
        ///     </para>
        /// </summary>
        internal static void RegisterApplicantPage(TelemetryApplicant applicant)
        {
            ArgumentNullException.ThrowIfNull(applicant);
            EnsureRootPage();
            RegisterAllPages();
        }

        internal static void RefreshPagesIfRegistered()
        {
            lock (Sync)
            {
                if (!_rootRegistered)
                    return;
            }

            RegisterAllPages();
        }

        private static void RegisterAllPages()
        {
            var applicants = TelemetryRegistry.GetApplicants();
            RegisterRootPage(applicants);
            foreach (var applicant in applicants)
                RegisterApplicantDetailPage(applicant);
        }

        private static void RegisterRootPage(IReadOnlyList<TelemetryApplicant> applicants)
        {
            RitsuLibFramework.RegisterModSettings(
                Const.ModId,
                page =>
                {
                    page.AsChildOf(Const.ModId)
                        .WithSortOrder(-240)
                        .WithTitle(T("ritsulib.telemetry.page.title", "Telemetry"))
                        .WithDescription(T("ritsulib.telemetry.page.description", "Manage data sharing permissions."));

                    if (applicants.Count == 0)
                    {
                        page.AddSection("empty", section => section
                            .AddParagraph(
                                "empty",
                                T("ritsulib.telemetry.applicants.empty", "No telemetry applicants are registered.")));
                        return;
                    }

                    foreach (var applicant in applicants)
                    {
                        var applicantId = applicant.ApplicantId;
                        var isRitsuLib = string.Equals(
                            applicantId,
                            Const.ModId,
                            StringComparison.OrdinalIgnoreCase);
                        page.AddSection(
                            $"applicant_{BuildSafeId(applicantId)}",
                            section =>
                            {
                                section
                                    .WithTitle(ModSettingsText.DynamicFullRefreshOnly(() =>
                                        BuildApplicantSectionTitle(applicantId)))
                                    .WithDescription(ModSettingsText.DynamicFullRefreshOnly(() =>
                                        BuildApplicantSectionDescription(applicantId)))
                                    .Collapsible(!isRitsuLib)
                                    .AddCustom(
                                        "actions",
                                        T("ritsulib.telemetry.actions.label", "Permission"),
                                        host => BuildApplicantActionButtons(applicantId, host, true))
                                    .AddParagraph(
                                        "requests",
                                        ModSettingsText.DynamicFullRefreshOnly(() =>
                                            BuildApplicantRequests(applicantId)));

                                if (isRitsuLib)
                                    section.AddButton(
                                        "open_public_telemetry_dashboard",
                                        T("ritsulib.telemetry.publicStats.label", "Public telemetry dashboard"),
                                        T("ritsulib.about.openInBrowser.button", "Open in browser"),
                                        static () => RitsuLibModSettingsBootstrap.TryOpenExternalUrl(
                                            RitsuLibModSettingsBootstrap.PublicTelemetryStatsUrl,
                                            L("ritsulib.telemetry.publicStats.label", "Public telemetry dashboard"),
                                            "[Telemetry][PublicStats]"),
                                        ModSettingsButtonTone.Normal,
                                        T("ritsulib.telemetry.publicStats.description",
                                            "Open ritsulib-stats.ritsukage.com to view aggregated public statistics."));
                            });
                    }
                },
                RootPageId);
        }

        private static void RegisterApplicantDetailPage(TelemetryApplicant applicant)
        {
            var applicantId = applicant.ApplicantId;
            var pageId = BuildApplicantPageId(applicantId);
            var sharedProviders = TelemetryRegistry.GetRequestedSharedContributions(applicant);
            var countByCategory = applicant.Requests
                .GroupBy(static r => r.Category)
                .ToDictionary(static g => g.Key, static g => g.Count());

            RitsuLibFramework.RegisterModSettings(
                Const.ModId,
                page =>
                {
                    page.AsChildOf(RootPageId)
                        .WithTitle(ModSettingsText.DynamicFullRefreshOnly(() =>
                            BuildApplicantSectionTitle(applicantId)))
                        .WithDescription(ModSettingsText.DynamicFullRefreshOnly(() =>
                            BuildApplicantDetailDescription(applicantId)))
                        .AddSection("requests", section =>
                        {
                            section.WithTitle(T("ritsulib.telemetry.section.requests.title", "Requested data"))
                                .WithDescription(T(
                                    "ritsulib.telemetry.section.requests.description",
                                    "Toggle individual telemetry options. Turning all items off revokes consent."))
                                .AddCustom(
                                    "actions",
                                    T("ritsulib.telemetry.actions.label", "Permission"),
                                    host => BuildApplicantActionButtons(applicantId, host, false));

                            foreach (var request in applicant.Requests)
                            {
                                var requestId = request.RequestId;
                                var entryId = $"req_{BuildSafeId(requestId)}";
                                var binding = new ModSettingsCallbackValueBinding<bool>(
                                    Const.ModId,
                                    $"telemetry.{BuildSafeId(applicantId)}.req.{BuildSafeId(requestId)}",
                                    SaveScope.Global,
                                    () => TelemetryRegistry.TryGetApplicant(applicantId, out var current) &&
                                          TelemetryRegistry.TryGetRequest(current, requestId, out var currentRequest) &&
                                          TelemetryConsentStore.IsRequestGranted(current, currentRequest),
                                    enabled => TelemetryConsentStore.SetRequestConsent(applicantId, requestId, enabled),
                                    static () => { });

                                section.AddToggle(
                                    entryId,
                                    ModSettingsText.Dynamic(() => FormatRequestHeading(request, countByCategory)),
                                    binding,
                                    ModSettingsText.Dynamic(request.ResolveDescription));
                            }

                            if (string.Equals(applicantId, Const.ModId, StringComparison.OrdinalIgnoreCase))
                                section.AddButton(
                                    "open_public_telemetry_dashboard",
                                    T("ritsulib.telemetry.publicStats.label", "Public telemetry dashboard"),
                                    T("ritsulib.about.openInBrowser.button", "Open in browser"),
                                    static () => RitsuLibModSettingsBootstrap.TryOpenExternalUrl(
                                        RitsuLibModSettingsBootstrap.PublicTelemetryStatsUrl,
                                        L("ritsulib.telemetry.publicStats.label", "Public telemetry dashboard"),
                                        "[Telemetry][PublicStats]"),
                                    ModSettingsButtonTone.Normal,
                                    T("ritsulib.telemetry.publicStats.description",
                                        "Open ritsulib-stats.ritsukage.com to view aggregated public statistics."));
                        });

                    if (sharedProviders.Count == 0)
                        return;

                    page.AddSection("shared_sources", section =>
                    {
                        section.WithTitle(T(
                                "ritsulib.telemetry.section.shared.title",
                                "Additional shared data sources"))
                            .WithDescription(T(
                                "ritsulib.telemetry.section.shared.description",
                                "Optional extra data from other mods. Requires a matching data request above to be enabled."));

                        foreach (var provider in sharedProviders)
                        {
                            var contributorModId = provider.ContributorModId;
                            var contributionId = provider.ContributionId;
                            var entryId = $"shared_{BuildSafeId($"{contributorModId}_{contributionId}")}";
                            var binding = new ModSettingsCallbackValueBinding<bool>(
                                Const.ModId,
                                $"telemetry.{BuildSafeId(applicantId)}.shared.{BuildSafeId($"{contributorModId}_{contributionId}")}",
                                SaveScope.Global,
                                () => TelemetryConsentStore.IsSharedContributionGranted(
                                    applicantId,
                                    contributorModId,
                                    contributionId),
                                enabled => TelemetryConsentStore.SetSharedContributionConsent(
                                    applicantId,
                                    contributorModId,
                                    contributionId,
                                    enabled),
                                static () => { });

                            section.AddToggle(
                                    entryId,
                                    ModSettingsText.Literal($"{contributorModId}/{contributionId}"),
                                    binding,
                                    ModSettingsText.Dynamic(() => ResolveCategory(provider.Category)))
                                .WithEntryEnabledWhen(
                                    entryId,
                                    () => TelemetryRegistry.TryGetApplicant(applicantId, out var current) &&
                                          TelemetryRegistry.HasGrantedRequestSubscribingTo(current, provider));
                        }
                    });
                },
                pageId);
        }

        private static Control BuildApplicantActionButtons(
            string applicantId,
            IModSettingsUiActionHost host,
            bool includeConfigureButton)
        {
            var row = new HBoxContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                Alignment = includeConfigureButton
                    ? BoxContainer.AlignmentMode.Begin
                    : BoxContainer.AlignmentMode.End,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            row.AddThemeConstantOverride("separation", 12);

            RefreshActionRow();
            return row;

            void RefreshActionRow()
            {
                ClearChildren(row);

                if (includeConfigureButton)
                {
                    var statusLabel = new Label
                    {
                        Text = BuildApplicantCompactStatus(applicantId),
                        SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                        SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                        AutowrapMode = TextServer.AutowrapMode.WordSmart,
                        MouseFilter = Control.MouseFilterEnum.Ignore,
                    };
                    RitsuShellThemeBinding.Attach(statusLabel, theme =>
                    {
                        statusLabel.AddThemeFontOverride("font", theme.Font.Body);
                        statusLabel.AddThemeFontSizeOverride("font_size", 14);
                        statusLabel.AddThemeColorOverride("font_color", theme.Text.LabelSecondary);
                    }, applyImmediately: true);
                    row.AddChild(statusLabel);
                }

                var buttons = new HBoxContainer
                {
                    SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                    Alignment = BoxContainer.AlignmentMode.End,
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                };
                buttons.AddThemeConstantOverride("separation", 8);

                var (state, grantedCount, totalCount) = EvaluateApplicantCounts(applicantId);
                var isGranted = state == TelemetryConsentState.Granted;
                var isPartial = isGranted && totalCount > 0 && grantedCount < totalCount;

                if (!isGranted || isPartial)
                {
                    var allowButton = new ModSettingsTextButton(
                        isPartial
                            ? L("ritsulib.telemetry.allowAll.button", "Allow all")
                            : L("ritsulib.telemetry.allow.button", "Allow"),
                        ModSettingsButtonTone.Accent,
                        () =>
                        {
                            GrantAll(applicantId);
                            RefreshActionRow();
                            host.RequestRefresh();
                        })
                    {
                        CustomMinimumSize = new(88f, 36f),
                    };
                    buttons.AddChild(allowButton);
                }

                if (isGranted)
                {
                    var revokeButton = new ModSettingsTextButton(
                        L("ritsulib.telemetry.revoke.button", "Revoke"),
                        ModSettingsButtonTone.Danger,
                        () =>
                        {
                            Revoke(applicantId);
                            RefreshActionRow();
                            host.RequestRefresh();
                        })
                    {
                        CustomMinimumSize = new(88f, 36f),
                    };
                    buttons.AddChild(revokeButton);
                }

                if (includeConfigureButton)
                {
                    var configureButton = CreateIconButton(
                        RitsuDebugToolsGlyph.Sliders,
                        L("ritsulib.telemetry.configure.tooltip", "Configure individual telemetry options"),
                        () =>
                        {
                            if (host is ModSettingsUiContext context)
                                context.NavigateToPage(BuildApplicantPageId(applicantId));
                        });
                    buttons.AddChild(configureButton);
                }

                var queued = TelemetryQueue.GetQueuedEventCount(applicantId);
                if (queued > 0)
                {
                    var retryButton = new ModSettingsTextButton(
                        "↻",
                        ModSettingsButtonTone.Normal,
                        () =>
                        {
                            TelemetryTaskRunner.Forget(
                                TelemetryQueue.FlushApplicantAsync(applicantId, true),
                                "flush_applicant_from_settings");
                            RefreshActionRow();
                            host.RequestRefresh();
                        })
                    {
                        CustomMinimumSize = new(36f, 36f),
                        TooltipText = string.Format(
                            L("ritsulib.telemetry.retry.tooltip", "Retry sending queued telemetry ({0})"),
                            queued),
                    };
                    buttons.AddChild(retryButton);
                }

                row.AddChild(buttons);
            }
        }

        private static RitsuDebugToolsIconButton CreateIconButton(
            RitsuDebugToolsGlyph glyph,
            string tooltip,
            Action onPressed)
        {
            var button = new RitsuDebugToolsIconButton(36f, 36f);
            button.Pressed += onPressed;
            RitsuShellThemeBinding.Attach(button, theme =>
            {
                var fg = theme.Component.TextButton.Neutral.Fg;
                button.Configure(RitsuDebugToolsIcons.Get(glyph, 18, fg), tooltip, ModSettingsButtonTone.Normal);
            }, applyImmediately: true);
            return button;
        }

        private static void ClearChildren(Node node)
        {
            while (node.GetChildCount() > 0)
            {
                var child = node.GetChild(0);
                node.RemoveChild(child);
                child.QueueFree();
            }
        }

        private static string BuildApplicantSectionTitle(string applicantId)
        {
            if (!TelemetryRegistry.TryGetApplicant(applicantId, out var applicant))
                return applicantId;

            return string.Format(
                L("ritsulib.telemetry.applicant.row.label", "{0}"),
                applicant.ResolveDisplayName());
        }

        private static string BuildApplicantSectionDescription(string applicantId)
        {
            if (!TelemetryRegistry.TryGetApplicant(applicantId, out var applicant))
                return L("ritsulib.telemetry.applicant.missing", "Telemetry applicant is no longer registered.");

            var (state, grantedCount, totalCount) = EvaluateApplicantCounts(applicantId);
            if (state == TelemetryConsentState.Granted && totalCount > 0)
                return grantedCount == totalCount
                    ? string.Format(
                        L("ritsulib.telemetry.consent.grantedCount", "Granted ({0}/{1})"),
                        grantedCount,
                        totalCount)
                    : string.Format(
                        L("ritsulib.telemetry.consent.partial", "Partially granted ({0}/{1})"),
                        grantedCount,
                        totalCount);

            return string.Format(
                L("ritsulib.telemetry.applicant.row.description", "{0} · {1} request(s)"),
                ResolveConsent(state),
                applicant.Requests.Count);
        }

        private static string BuildApplicantDetailDescription(string applicantId)
        {
            if (!TelemetryRegistry.TryGetApplicant(applicantId, out _))
                return L("ritsulib.telemetry.applicant.missing", "Telemetry applicant is no longer registered.");

            return $"{BuildApplicantSectionDescription(applicantId)} · {BuildApplicantCompactStatus(applicantId)}";
        }

        private static string BuildApplicantCompactStatus(string applicantId)
        {
            if (!TelemetryRegistry.TryGetApplicant(applicantId, out var applicant))
                return L("ritsulib.telemetry.applicant.missing", "Telemetry applicant is no longer registered.");

            return string.Format(
                L("ritsulib.telemetry.status.compact", "Endpoint: {0} · Queued: {1}"),
                applicant.Adapter.EndpointDescription,
                TelemetryQueue.GetQueuedEventCount(applicantId));
        }

        private static string BuildApplicantRequests(string applicantId)
        {
            if (!TelemetryRegistry.TryGetApplicant(applicantId, out var applicant))
                return L("ritsulib.telemetry.applicant.missing", "Telemetry applicant is no longer registered.");

            var countByCategory = applicant.Requests
                .GroupBy(static r => r.Category)
                .ToDictionary(static g => g.Key, static g => g.Count());
            var consent = TelemetryConsentStore.GetApplicantConsent(applicantId);
            var requests = string.Join(
                "\n",
                applicant.Requests.Select(request =>
                {
                    var granted = consent.Consent == TelemetryConsentState.Granted &&
                                  consent.GrantedRequests.Contains(request.RequestId);
                    var marker = consent.Consent == TelemetryConsentState.Unknown
                        ? "•"
                        : granted
                            ? "✓"
                            : "×";
                    return string.Format(
                        L("ritsulib.telemetry.request.lineStatus", "{0} {1}: {2}"),
                        marker,
                        FormatRequestHeading(request, countByCategory),
                        request.ResolveDescription());
                }));

            var shared = BuildSharedContributionRequests(applicant, consent);
            var combined = string.Join(
                "\n\n",
                new[] { requests, shared }.Where(text => !string.IsNullOrWhiteSpace(text)));

            return string.IsNullOrWhiteSpace(combined)
                ? L("ritsulib.telemetry.requests.empty", "This applicant has no data requests.")
                : combined;
        }

        private static void GrantAll(string applicantId)
        {
            if (!TelemetryRegistry.TryGetApplicant(applicantId, out var applicant))
                return;

            var shared = TelemetryRegistry.GetRequestedSharedContributions(applicant)
                .Select(static p => (p.ContributorModId, p.ContributionId));
            TelemetryConsentStore.SetApplicantSelections(
                applicantId,
                applicant.Requests.Select(static r => r.RequestId),
                shared);
        }

        private static void Revoke(string applicantId)
        {
            TelemetryConsentStore.SetApplicantConsent(applicantId, TelemetryConsentState.Denied);
            TelemetryQueue.ClearApplicant(applicantId);
        }

        private static string BuildSafeId(string value)
        {
            return TelemetryPaths.BuildUniqueSegment(value);
        }

        private static string BuildApplicantPageId(string applicantId)
        {
            return $"{RootPageId}_{BuildSafeId(applicantId)}";
        }

        private static (TelemetryConsentState State, int GrantedCount, int TotalCount) EvaluateApplicantCounts(
            string applicantId)
        {
            var consent = TelemetryConsentStore.GetApplicantConsent(applicantId);
            if (!TelemetryRegistry.TryGetApplicant(applicantId, out var applicant))
                return (consent.Consent, 0, 0);

            var sharedProviders = TelemetryRegistry.GetRequestedSharedContributions(applicant);
            var total = applicant.Requests.Count + sharedProviders.Count;
            if (consent.Consent != TelemetryConsentState.Granted)
                return (consent.Consent, 0, total);

            var grantedRequests = applicant.Requests.Count(r => consent.GrantedRequests.Contains(r.RequestId));
            var grantedShared = sharedProviders.Count(p =>
                TelemetryConsentStore.IsSharedContributionGranted(applicantId, p.ContributorModId, p.ContributionId) &&
                TelemetryRegistry.HasGrantedRequestSubscribingTo(applicant, p));
            return (consent.Consent, grantedRequests + grantedShared, total);
        }

        private static string ResolveConsent(TelemetryConsentState state)
        {
            return state switch
            {
                TelemetryConsentState.Granted => L("ritsulib.telemetry.consent.granted", "Granted"),
                TelemetryConsentState.Denied => L("ritsulib.telemetry.consent.denied", "Denied"),
                _ => L("ritsulib.telemetry.consent.unknown", "Not decided"),
            };
        }

        private static string ResolveCategory(TelemetryDataCategory category)
        {
            return L($"ritsulib.telemetry.category.{category}", category.ToString());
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

        private static string BuildSharedContributionRequests(
            TelemetryApplicant applicant,
            TelemetryApplicantConsent consent)
        {
            var providers = TelemetryRegistry.GetRequestedSharedContributions(applicant);
            if (providers.Count == 0)
                return "";

            var lines = new List<string>
            {
                L("ritsulib.telemetry.shared.heading", "Additional shared data sources:"),
            };
            lines.AddRange(providers.Select(provider =>
            {
                var active = consent.Consent == TelemetryConsentState.Granted &&
                             consent.SharedContributionSources.TryGetValue(provider.ContributorModId, out var ids) &&
                             ids.Contains(provider.ContributionId) &&
                             TelemetryRegistry.HasGrantedRequestSubscribingTo(applicant, provider);
                var marker = consent.Consent == TelemetryConsentState.Unknown
                    ? "•"
                    : active
                        ? "✓"
                        : "×";
                return string.Format(
                    L("ritsulib.telemetry.shared.lineStatus", "{0} {1}/{2} ({3})"),
                    marker,
                    provider.ContributorModId,
                    provider.ContributionId,
                    ResolveCategory(provider.Category));
            }));
            return string.Join("\n", lines);
        }

        private static ModSettingsText T(string key, string fallback)
        {
            return ModSettingsLocalization.Text(key, fallback);
        }

        private static string L(string key, string fallback)
        {
            return ModSettingsLocalization.Get(key, fallback);
        }
    }
}

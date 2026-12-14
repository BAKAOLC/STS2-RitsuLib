using System.Text;
using Godot;
using STS2RitsuLib.Compat;
using STS2RitsuLib.Diagnostics;
using STS2RitsuLib.Diagnostics.Ui;
using STS2RitsuLib.Ui.Toast;

namespace STS2RitsuLib.Settings
{
    internal static partial class RitsuLibModSettingsBootstrap
    {
        internal const string DocumentationUrl = "https://sts2-ritsulib.ritsukage.com/";
        internal const string PublicTelemetryStatsUrl = "https://ritsulib-stats.ritsukage.com/";
        internal const string SourceRepositoryUrl = "https://github.com/BAKAOLC/STS2-RitsuLib";
        internal const string ReleasesUrl = "https://github.com/BAKAOLC/STS2-RitsuLib/releases";
        internal const string IssuesUrl = "https://github.com/BAKAOLC/STS2-RitsuLib/issues";
        internal const string ContactEmail = "utsumabo@ritsukage.com";

        internal static string SteamWorkshopUrl =>
            $"https://steamcommunity.com/sharedfiles/filedetails/?id={Const.SteamWorkshopItemId}";

        private static void RegisterAboutSettingsPage()
        {
            RitsuLibFramework.RegisterModSettings(
                Const.ModId,
                page => page
                    .AsChildOf(Const.ModId)
                    .WithSortOrder(-125)
                    .WithTitle(T("ritsulib.about.page.title", "About & resources"))
                    .WithDescription(T("ritsulib.about.page.description",
                        "Framework version, API compatibility information, documentation, and official project links."))
                    .AddSection("overview", section => section
                        .WithTitle(T("ritsulib.about.section.overview.title", "Framework information"))
                        .AddParagraph(
                            "summary",
                            ModSettingsText.DynamicFullRefreshOnly(BuildAboutOverviewParagraph)))
                    .AddSection("links", section => section
                        .WithTitle(T("ritsulib.about.section.links.title", "Official resources"))
                        .WithDescription(T("ritsulib.about.section.links.description",
                            "Open official RitsuLib web pages in your system browser."))
                        .AddButton(
                            "about_open_docs",
                            T("ritsulib.about.links.docs.label", "Documentation"),
                            T("ritsulib.about.openInBrowser.button", "Open in browser"),
                            static () => TryOpenExternalUrl(
                                DocumentationUrl,
                                L("ritsulib.about.links.docs.label", "Documentation"),
                                "[Settings][About][Docs]"),
                            ModSettingsButtonTone.Accent,
                            T("ritsulib.about.links.docs.description",
                                "Modding guides, API overview, and compatibility notes (sts2-ritsulib.ritsukage.com)."))
                        .AddButton(
                            "about_open_public_stats",
                            T("ritsulib.about.links.publicStats.label", "Public telemetry dashboard"),
                            T("ritsulib.about.openInBrowser.button", "Open in browser"),
                            static () => TryOpenExternalUrl(
                                PublicTelemetryStatsUrl,
                                L("ritsulib.about.links.publicStats.label", "Public telemetry dashboard"),
                                "[Settings][About][PublicStats]"),
                            ModSettingsButtonTone.Normal,
                            T("ritsulib.about.links.publicStats.description",
                                "Aggregated public usage statistics across versions, platforms, languages, and regions (ritsulib-stats.ritsukage.com)."))
                        .AddButton(
                            "about_open_github",
                            T("ritsulib.about.links.github.label", "Source repository (GitHub)"),
                            T("ritsulib.about.openInBrowser.button", "Open in browser"),
                            static () => TryOpenExternalUrl(
                                SourceRepositoryUrl,
                                L("ritsulib.about.links.github.label", "Source repository (GitHub)"),
                                "[Settings][About][GitHub]"),
                            ModSettingsButtonTone.Normal,
                            T("ritsulib.about.links.github.description",
                                "Browse the MIT-licensed source code and development history on GitHub."))
                        .AddButton(
                            "about_open_releases",
                            T("ritsulib.about.links.releases.label", "Releases & downloads"),
                            T("ritsulib.about.openInBrowser.button", "Open in browser"),
                            static () => TryOpenExternalUrl(
                                ReleasesUrl,
                                L("ritsulib.about.links.releases.label", "Releases & downloads"),
                                "[Settings][About][Releases]"),
                            ModSettingsButtonTone.Normal,
                            T("ritsulib.about.links.releases.description",
                                "View version release notes and standalone downloads on GitHub."))
                        .AddButton(
                            "about_open_issues",
                            T("ritsulib.about.links.issues.label", "Issue tracker"),
                            T("ritsulib.about.openInBrowser.button", "Open in browser"),
                            static () => TryOpenExternalUrl(
                                IssuesUrl,
                                L("ritsulib.about.links.issues.label", "Issue tracker"),
                                "[Settings][About][Issues]"),
                            ModSettingsButtonTone.Normal,
                            T("ritsulib.about.links.issues.description",
                                "Report bugs or compatibility issues. Attach the original godot.log or self-check .zip instead of AI-summarized recaps."))
                        .AddButton(
                            "about_copy_email",
                            T("ritsulib.about.links.email.label", "Contact email"),
                            T("ritsulib.about.links.email.button", "Copy email"),
                            static () => CopyContactEmail(),
                            ModSettingsButtonTone.Normal,
                            T("ritsulib.about.links.email.description",
                                "utsumabo@ritsukage.com — For bug reports, attach the original godot.log or self-check .zip (no AI summaries)."))
                        .AddButton(
                            "about_open_workshop",
                            T("ritsulib.about.links.workshop.label", "Steam Workshop"),
                            T("ritsulib.about.openInBrowser.button", "Open in browser"),
                            static () => TryOpenExternalUrl(
                                SteamWorkshopUrl,
                                L("ritsulib.about.links.workshop.label", "Steam Workshop"),
                                "[Settings][About][Workshop]"),
                            ModSettingsButtonTone.Normal,
                            T("ritsulib.about.links.workshop.description",
                                "Open the official RitsuLib Steam Workshop page.")))
                    .AddSection("troubleshooting", section => section
                        .WithTitle(T("ritsulib.about.section.troubleshooting.title", "Troubleshooting"))
                        .AddButton(
                            "about_open_diagnostics",
                            T("ritsulib.diagnostics.settings.label", "Runtime diagnostics"),
                            T("ritsulib.diagnostics.settings.button", "View diagnostics"),
                            static host => RuntimeDiagnosticAlertCoordinator.TryOpenDiagnosticsPanel(
                                (host as ModSettingsUiContext)?.ModalHost),
                            ModSettingsButtonTone.Normal,
                            T("ritsulib.diagnostics.settings.description",
                                "Inspect framework health, patch rollback details, mod conflicts, and runtime exception diagnostics."))
                        .AddButton(
                            "about_open_logs",
                            T("ritsulib.commonFolders.logs.label", "Logs folder"),
                            T("ritsulib.commonFolders.logs.button", "Open logs"),
                            static () => GameCommonFolderOpener.OpenLogsFromUi(
                                L("ritsulib.commonFolders.toastTitle", "Common folders"),
                                "[Settings][About][Logs]"),
                            ModSettingsButtonTone.Normal,
                            T("ritsulib.commonFolders.logs.description",
                                "Opens the same folder as the open logs console command."))),
                "about");
        }

        internal static void TryOpenExternalUrl(string url, string toastTitle, string logTag)
        {
            if (string.IsNullOrWhiteSpace(url))
                return;

            try
            {
                var error = OS.ShellOpen(url);
                if (error == Error.Ok)
                    return;

                RitsuLibFramework.Logger.Warn($"{logTag} Failed to open '{url}': {error}");
                RitsuToastService.ShowWarning(
                    string.Format(
                        L("ritsulib.about.openInBrowser.failed", "Could not open the link in your browser ({0})."),
                        error),
                    toastTitle);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn($"{logTag} Failed to open '{url}': {ex.Message}");
                RitsuToastService.ShowWarning(
                    string.Format(
                        L("ritsulib.about.openInBrowser.failed", "Could not open the link in your browser ({0})."),
                        ex.Message),
                    toastTitle);
            }
        }

        private static void CopyContactEmail()
        {
            try
            {
                DisplayServer.ClipboardSet(ContactEmail);
                RitsuToastService.ShowInfo(
                    string.Format(
                        L("ritsulib.about.links.email.copied", "Copied {0} to clipboard."),
                        ContactEmail),
                    L("ritsulib.about.links.email.label", "Contact email"));
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn($"[Settings][About][Email] Failed to copy contact email: {ex.Message}");
            }
        }

        private static string BuildAboutOverviewParagraph()
        {
            var sb = new StringBuilder();
            var versionText = RitsuLibBuildInfo.IsDevBuild
                ? $"v{Const.Version} ({RitsuLibBuildInfo.InformationalVersion})"
                : $"v{Const.Version}";
            var hostText = Sts2HostVersion.ReleaseLabel ?? Sts2HostVersion.Numeric?.ToString() ?? "unknown";
            var baseline = RitsuLibFramework.GetCompatBranchLabel();
            var baselineDisplay = RitsuLibFramework.GetCompatBaselineDisplay();
            var snapshot = RitsuDiagnosticStore.GetSnapshot();

            sb.AppendLine(string.Format(
                L("ritsulib.about.overview.version", "RitsuLib version: {0}"),
                versionText));
            sb.AppendLine(string.Format(
                L("ritsulib.about.overview.hostVersion", "Detected game version: {0}"),
                hostText));
            sb.AppendLine(string.Format(
                L("ritsulib.about.overview.apiCompat", "API compatibility baseline: {0}"),
                baselineDisplay));

            if (Sts2HostVersion.Numeric != null &&
                Version.TryParse(baseline, out var baselineVersion) &&
                Sts2HostVersion.Numeric > baselineVersion)
            {
                var forwardNote = snapshot.IsFrameworkHalted
                    ? L("ritsulib.about.overview.apiCompatForwardFailed",
                        "Warning: Initialization failed on {0} using the {1} baseline. Check Runtime Diagnostics and update RitsuLib.")
                    : snapshot.FrameworkErrorCount > 0 || snapshot.FrameworkWarningCount > 0
                        ? L("ritsulib.about.overview.apiCompatForwardWarning",
                            "Note: Running on {0} using the {1} baseline with framework warnings detected. Check Runtime Diagnostics for details.")
                        : L("ritsulib.about.overview.apiCompatForwardNote",
                            "Note: Running on {0} using the {1} baseline; all framework patches loaded cleanly with no API incompatibilities detected.");
                sb.AppendLine(string.Format(forwardNote, hostText, baselineDisplay));
            }

            if (RuntimeFrameworkVersionSummary.TryBuildBaseLibDisplayLine(out var baseLibLine))
                sb.AppendLine(baseLibLine);

            sb.Append(string.Format(
                L("ritsulib.about.overview.license", "Author: OLC ({0}) · License: MIT (100% free and open source)"),
                ContactEmail));
            return sb.ToString();
        }
    }
}

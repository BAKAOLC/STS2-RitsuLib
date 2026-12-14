using Godot;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Ui;
using STS2RitsuLib.Ui.Shell;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Diagnostics
{
    internal sealed partial class ModDataCloudProgressOverlay : CanvasLayer
    {
        private readonly Label? _countLabel;
        private readonly Label? _pathLabel;
        private readonly ProgressBar? _progressBar;
        private readonly Label? _titleLabel;

        private ModDataCloudProgressOverlay(int totalSteps, string title)
        {
            Layer = RitsuUiLayer.BlockingProgress;
            Name = "RitsuModDataCloudProgress";

            var dim = new ColorRect
            {
                MouseFilter = Control.MouseFilterEnum.Stop,
            };
            dim.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            AddChild(dim);

            var center = new CenterContainer
            {
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            AddChild(center);

            var panel = new PanelContainer
            {
                CustomMinimumSize = new(440f, 0f),
            };
            center.AddChild(panel);

            var v = new VBoxContainer();
            v.AddThemeConstantOverride("separation", 12);
            panel.AddChild(v);

            _titleLabel = new()
            {
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Text = title,
            };
            v.AddChild(_titleLabel);

            _progressBar = new()
            {
                MinValue = 0,
                MaxValue = Math.Max(1, totalSteps),
                Value = 0,
                ShowPercentage = false,
                CustomMinimumSize = new(420f, 28f),
            };
            v.AddChild(_progressBar);

            var detailCol = new VBoxContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            };
            detailCol.AddThemeConstantOverride("separation", 6);
            v.AddChild(detailCol);

            _countLabel = new()
            {
                AutowrapMode = TextServer.AutowrapMode.Off,
                Text = string.Empty,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            };
            detailCol.AddChild(_countLabel);

            _pathLabel = new()
            {
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Text = string.Empty,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            };
            detailCol.AddChild(_pathLabel);

            RitsuShellThemeBinding.Attach(panel, theme =>
            {
                RitsuShellTooltipTheme.ApplyToTreeRoot(panel, theme);
                dim.Color = theme.Color.ModalBackdrop;
                panel.AddThemeStyleboxOverride("panel", CreatePanelStyle(theme));
                _titleLabel.AddThemeFontOverride("font", theme.Font.BodyBold);
                _titleLabel.AddThemeFontSizeOverride("font_size", theme.Metric.FontSize.OverlayTitle);
                _titleLabel.AddThemeColorOverride("font_color", theme.Text.RichTitle);
                ModSettingsUiControlTheming.ApplyProgressBarTheme(_progressBar, theme);
                _countLabel.AddThemeFontOverride("font", theme.Font.Body);
                _countLabel.AddThemeFontSizeOverride("font_size", theme.Metric.FontSize.OverlayBody);
                _countLabel.AddThemeColorOverride("font_color", theme.Text.RichBody);
                _pathLabel.AddThemeFontOverride("font", theme.Font.Body);
                _pathLabel.AddThemeFontSizeOverride("font_size", theme.Metric.FontSize.OverlayPath);
                _pathLabel.AddThemeColorOverride("font_color", theme.Text.RichMuted);
            }, applyImmediately: true);
        }

        public ModDataCloudProgressOverlay()
        {
        }

        public static ModDataCloudProgressOverlay Attach(Node root, int totalSteps, string title)
        {
            var overlay = new ModDataCloudProgressOverlay(totalSteps, title);
            root.AddChild(overlay);
            return overlay;
        }

        public void SetProgress(int completedSteps, int totalSteps, string? currentRelativePath)
        {
            if (_progressBar != null)
            {
                _progressBar.MaxValue = Math.Max(1, totalSteps);
                _progressBar.Value = Math.Clamp(completedSteps, 0, (int)_progressBar.MaxValue);
            }

            var total = Math.Max(1, totalSteps);
            var countFmt = ModSettingsLocalization.Get("ritsulib.modCloud.progress.count", "{0} / {1}");
            if (_countLabel != null)
                _countLabel.Text = string.Format(countFmt, Math.Min(completedSteps, total), total);

            if (_pathLabel == null) return;
            var id = string.IsNullOrWhiteSpace(currentRelativePath) ? "…" : currentRelativePath;
            _pathLabel.Text = id;
        }

        public override void _EnterTree()
        {
            base._EnterTree();
            RitsuBlockingOverlayRegistry.Register(this);
        }

        public override void _ExitTree()
        {
            RitsuBlockingOverlayRegistry.Unregister(this);
            base._ExitTree();
        }

        public void Detach()
        {
            RitsuBlockingOverlayRegistry.Unregister(this);
            if (IsInstanceValid(this))
                QueueFree();
        }

        private static StyleBoxFlat CreatePanelStyle(RitsuShellTheme theme)
        {
            return new()
            {
                BgColor = theme.Component.OverlayPanel.Bg,
                BorderColor = theme.Component.OverlayPanel.Border,
                BorderWidthLeft = theme.Metric.BorderWidth.Overlay,
                BorderWidthTop = theme.Metric.BorderWidth.Overlay,
                BorderWidthRight = theme.Metric.BorderWidth.Overlay,
                BorderWidthBottom = theme.Metric.BorderWidth.Overlay,
                CornerRadiusTopLeft = theme.Metric.Radius.Overlay,
                CornerRadiusTopRight = theme.Metric.Radius.Overlay,
                CornerRadiusBottomRight = theme.Metric.Radius.Overlay,
                CornerRadiusBottomLeft = theme.Metric.Radius.Overlay,
                ContentMarginLeft = theme.Metric.Overlay.PaddingH,
                ContentMarginTop = theme.Metric.Overlay.PaddingV,
                ContentMarginRight = theme.Metric.Overlay.PaddingH,
                ContentMarginBottom = theme.Metric.Overlay.PaddingV,
                ShadowColor = theme.State.PopupShadowColor,
                ShadowSize = 14,
            };
        }
    }
}

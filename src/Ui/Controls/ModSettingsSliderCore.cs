using System.Globalization;
using System.Runtime.CompilerServices;
using Godot;
using STS2RitsuLib.Ui.Shell;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Settings
{
    internal static class ModSettingsSliderCore
    {
        private static readonly ConditionalWeakTable<RitsuShellTheme, SliderGrabberTextures> GrabberTextures = [];

        internal static void ApplyTheme(
            Control host,
            LineEdit? valueEdit,
            HSlider? slider,
            RitsuShellTheme theme,
            bool hasInvalidInput,
            ref Vector2 lastThemeMinSize,
            ref bool hasThemeMinSize)
        {
            ModSettingsUiControlTheming.ApplyThemeDefaultMinSize(
                host,
                ref lastThemeMinSize,
                ref hasThemeMinSize,
                RitsuShellThemeLayoutResolver.ResolveMinSize(theme,
                    "components.slider.layout.rowMinSize",
                    new(theme.Metric.Slider.RowMinWidth, theme.Metric.Entry.ValueMinHeight)));

            if (valueEdit != null)
            {
                valueEdit.CustomMinimumSize = RitsuShellThemeLayoutResolver.ResolveMinSize(theme,
                    "components.slider.layout.valueField.minSize",
                    new(theme.Metric.Slider.ValueFieldWidth, theme.Metric.Slider.ValueFieldHeight));
                ModSettingsUiControlTheming.ApplyEntryLineEditValueFieldThemeCore(valueEdit, theme.Font.Body, 17,
                    theme);
                if (hasInvalidInput)
                    ApplyInvalidBorder(valueEdit, theme);
            }

            if (slider != null)
            {
                var grabbers = GetGrabberTextures(theme);
                slider.BeginBulkThemeOverride();
                try
                {
                    slider.CustomMinimumSize = RitsuShellThemeLayoutResolver.ResolveMinSize(theme,
                        "components.slider.layout.track.barMinSize",
                        new(0f, 24f));
                    slider.AddThemeStyleboxOverride("slider", CreateTrackStyle(theme));
                    slider.AddThemeStyleboxOverride("grabber_area", CreateFillStyle(theme, false));
                    slider.AddThemeStyleboxOverride("grabber_area_highlight", CreateFillStyle(theme, true));
                    slider.AddThemeIconOverride("grabber", grabbers.Normal);
                    slider.AddThemeIconOverride("grabber_highlight", grabbers.Highlight);
                    slider.AddThemeIconOverride("grabber_disabled", grabbers.Disabled);
                }
                finally
                {
                    slider.EndBulkThemeOverride();
                }
            }

            host.UpdateMinimumSize();
            LayoutChildren(host, valueEdit, slider, theme);
        }

        internal static void ApplyInvalidBorder(LineEdit valueEdit, RitsuShellTheme theme)
        {
            var invalidStyle = ModSettingsUiControlTheming.CreateInvalidEntryFieldStyle(theme);
            valueEdit.AddThemeStyleboxOverride("normal", invalidStyle);
            valueEdit.AddThemeStyleboxOverride("focus", invalidStyle);
        }

        internal static Vector2 ComputeMinimumSize(LineEdit? valueEdit)
        {
            var theme = RitsuShellTheme.Current;
            var valueMin = valueEdit?.GetCombinedMinimumSize() ?? Vector2.Zero;
            var trackMin = RitsuShellThemeLayoutResolver.ResolveMinSize(theme,
                "components.slider.layout.track.minSize",
                new(theme.Metric.Slider.TrackMinWidth, theme.Metric.Slider.ValueFieldHeight));
            var separation = RitsuShellThemeLayoutResolver.ResolveInt(theme, "components.slider.layout.rowSeparation",
                8);
            var rowMin = RitsuShellThemeLayoutResolver.ResolveMinSize(theme,
                "components.slider.layout.rowMinSize",
                new(theme.Metric.Slider.RowMinWidth, theme.Metric.Entry.ValueMinHeight));
            return new(
                Math.Max(rowMin.X, valueMin.X + separation + trackMin.X),
                Math.Max(rowMin.Y, Math.Max(valueMin.Y, trackMin.Y)));
        }

        internal static void LayoutChildren(
            Control host,
            LineEdit? valueEdit,
            HSlider? slider,
            RitsuShellTheme? theme = null)
        {
            if (valueEdit == null || slider == null)
                return;

            var t = theme ?? RitsuShellTheme.Current;
            var separation = RitsuShellThemeLayoutResolver.ResolveInt(t, "components.slider.layout.rowSeparation", 8);
            var valueMin = valueEdit.GetCombinedMinimumSize();
            var trackMin = RitsuShellThemeLayoutResolver.ResolveMinSize(t,
                "components.slider.layout.track.minSize",
                new(t.Metric.Slider.TrackMinWidth, t.Metric.Slider.ValueFieldHeight));
            var topMargin = RitsuShellThemeLayoutResolver.ResolveInt(t, "components.slider.layout.track.margin.top", 4);
            var bottomMargin = RitsuShellThemeLayoutResolver.ResolveInt(t,
                "components.slider.layout.track.margin.bottom", 4);
            var contentHeight = Math.Max(valueMin.Y, trackMin.Y);

            var clampedValueW = host.Size.X > 1f
                ? Math.Min(valueMin.X, Math.Max(48f, host.Size.X * 0.45f))
                : valueMin.X;
            var valueY = Math.Max(0f, (host.Size.Y - valueMin.Y) * 0.5f);
            valueEdit.Position = new(0f, valueY);
            valueEdit.Size = new(clampedValueW, valueMin.Y);

            var trackX = clampedValueW + separation;
            var availableTrackW = Math.Max(0f, host.Size.X - trackX);
            var trackW = host.Size.X > 1f ? availableTrackW : trackMin.X;
            var trackH = Math.Max(0f, contentHeight - topMargin - bottomMargin);
            var trackY = Math.Max(0f, (host.Size.Y - contentHeight) * 0.5f) + topMargin;
            slider.Position = new(trackX, trackY);
            slider.Size = new(trackW, trackH);
        }

        internal static string FormatRangeTooltip(double minValue, double maxValue, double step)
        {
            var minText = minValue.ToString("0.####", CultureInfo.InvariantCulture);
            var maxText = maxValue.ToString("0.####", CultureInfo.InvariantCulture);
            if (step > 0d)
            {
                var stepText = step.ToString("0.####", CultureInfo.InvariantCulture);
                return ModSettingsLocalizedFormatting.Format(
                    RitsuModuleLocalization.Get("slider.rangeStepTooltip", "Range: {0} – {1} (step {2})"),
                    minText,
                    maxText,
                    stepText);
            }

            return ModSettingsLocalizedFormatting.Format(
                RitsuModuleLocalization.Get("slider.rangeTooltip", "Range: {0} – {1}"),
                minText,
                maxText);
        }

        private static StyleBoxFlat CreateTrackStyle(RitsuShellTheme theme)
        {
            return RitsuShellStyleCache.GetOrBuild(theme, "settings.slider.track", static t =>
            {
                var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                    "components.slider.layout.grabber.cornerRadius",
                    t.State.ControlRadius);
                var padding = RitsuShellThemeLayoutResolver.ResolveEdges(t,
                    "components.slider.layout.grabber.padding", 8, 5);
                var bg = t.TryGetColor("components.slider.track.bg", out var trackBg)
                    ? trackBg
                    : t.State.SliderTrackBg;
                var border = t.TryGetColor("components.slider.track.border", out var trackBorder)
                    ? trackBorder
                    : t.State.SliderTrackBorder;
                return new()
                {
                    BgColor = bg,
                    BorderColor = border,
                    BorderWidthLeft = 1,
                    BorderWidthTop = 1,
                    BorderWidthRight = 1,
                    BorderWidthBottom = 1,
                    CornerRadiusTopLeft = cornerRadii.TopLeft,
                    CornerRadiusTopRight = cornerRadii.TopRight,
                    CornerRadiusBottomRight = cornerRadii.BottomRight,
                    CornerRadiusBottomLeft = cornerRadii.BottomLeft,
                    ContentMarginLeft = padding.Left,
                    ContentMarginTop = padding.Top,
                    ContentMarginRight = padding.Right,
                    ContentMarginBottom = padding.Bottom,
                };
            });
        }

        private static StyleBoxFlat CreateFillStyle(RitsuShellTheme theme, bool highlighted)
        {
            var key = highlighted ? "settings.slider.fill.highlight" : "settings.slider.fill";
            return RitsuShellStyleCache.GetOrBuild(theme, key, t =>
            {
                var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                    "components.slider.layout.grabber.cornerRadius",
                    t.State.ControlRadius);
                var padding = RitsuShellThemeLayoutResolver.ResolveEdges(t,
                    "components.slider.layout.grabber.padding", 8, 5);
                var bg = highlighted
                    ? t.TryGetColor("components.slider.track.highlight", out var hl)
                        ? hl
                        : t.State.SliderFillHoverBg
                    : t.State.SliderFillBg;
                return new()
                {
                    BgColor = bg,
                    CornerRadiusTopLeft = cornerRadii.TopLeft,
                    CornerRadiusTopRight = cornerRadii.TopRight,
                    CornerRadiusBottomRight = cornerRadii.BottomRight,
                    CornerRadiusBottomLeft = cornerRadii.BottomLeft,
                    ContentMarginLeft = padding.Left,
                    ContentMarginTop = padding.Top,
                    ContentMarginRight = padding.Right,
                    ContentMarginBottom = padding.Bottom,
                };
            });
        }

        private static SliderGrabberTextures GetGrabberTextures(RitsuShellTheme theme)
        {
            return GrabberTextures.GetValue(theme, static t =>
            {
                var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                    "components.slider.layout.grabber.cornerRadius",
                    t.State.ControlRadius);
                var grabberRadius = Math.Max(0,
                    Math.Max(
                        Math.Max(cornerRadii.TopLeft, cornerRadii.TopRight),
                        Math.Max(cornerRadii.BottomRight, cornerRadii.BottomLeft)));
                return new(
                    CreateGrabberTexture(t.State.SliderFillBg, t.Surface.Content, 20, 14f, grabberRadius),
                    CreateGrabberTexture(t.State.SliderFillHoverBg, t.State.FocusRing, 20, 18f, grabberRadius),
                    CreateGrabberTexture(t.State.DisabledBorder, t.State.DisabledBg, 20, 14f, grabberRadius));
            });
        }

        private static ImageTexture CreateGrabberTexture(
            Color fill,
            Color ring,
            int canvasSize,
            float visualSize,
            float cornerRadius)
        {
            var image = Image.CreateEmpty(canvasSize, canvasSize, false, Image.Format.Rgba8);
            var center = (canvasSize - 1) * 0.5f;
            var half = visualSize * 0.5f;
            var radius = Math.Clamp(cornerRadius, 0f, half);
            var boxHalf = half - radius;
            const float borderWidth = 2.0f;

            for (var y = 0; y < canvasSize; y++)
            for (var x = 0; x < canvasSize; x++)
            {
                var qx = MathF.Abs(x - center) - boxHalf;
                var qy = MathF.Abs(y - center) - boxHalf;
                var outX = MathF.Max(qx, 0f);
                var outY = MathF.Max(qy, 0f);
                var sdf = MathF.Sqrt(outX * outX + outY * outY) + MathF.Min(MathF.Max(qx, qy), 0f) - radius;
                if (sdf >= 0.5f)
                {
                    image.SetPixel(x, y, Colors.Transparent);
                    continue;
                }

                var aa = Math.Clamp(0.5f - sdf, 0f, 1f);
                var baseColor = sdf <= -borderWidth ? fill : ring;
                image.SetPixel(x, y, new(baseColor.R, baseColor.G, baseColor.B, baseColor.A * aa));
            }

            return ImageTexture.CreateFromImage(image);
        }

        private sealed record SliderGrabberTextures(
            ImageTexture Normal,
            ImageTexture Highlight,
            ImageTexture Disabled);
    }
}

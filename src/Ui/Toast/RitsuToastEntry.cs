using Godot;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Ui.Toast
{
    internal sealed partial class RitsuToastEntry : PanelContainer
    {
        private const float AccentStripeWidth = 3f;
        private const float AccentStripePaddingExtra = 5f;
        private Label? _bodyLabel;
        private Button? _closeButton;
        private bool _hoverPaused;
        private TextureRect? _image;
        private bool _isHovered;
        private bool _pressedInside;
        private StyleBoxFlat? _panelHover;
        private StyleBoxFlat? _panelNormal;
        private ColorRect? _progressFill;
        private float _progressFraction = 1f;
        private ColorRect? _progressTrack;
        private bool _progressVisible;
        private RitsuToastRequest _request = new(string.Empty);
        private VBoxContainer? _rootColumn;
        private HBoxContainer? _row;
        private RitsuToastVisualStyle _style = null!;
        private VBoxContainer? _textColumn;
        private Label? _titleLabel;

        public RitsuToastEntry()
        {
            Name = "RitsuToastEntry";
            MouseFilter = MouseFilterEnum.Stop;
            FocusMode = FocusModeEnum.None;
            ProcessMode = ProcessModeEnum.Always;
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            SizeFlagsVertical = SizeFlags.ShrinkBegin;
            BuildTree();
        }

        public event Action<RitsuToastEntry>? Clicked;
        public event Action<RitsuToastEntry>? CloseRequested;
        public event Action<RitsuToastEntry, bool>? HoverStateChanged;

        internal static bool ShouldShowCloseButton(RitsuToastRequest request)
        {
            return request.DismissOnClick && (request.IsPersistent || request.OnClick != null);
        }

        public void Configure(RitsuToastRequest request, RitsuToastVisualStyle style)
        {
            _progressVisible = false;
            _progressFraction = 1f;
            _isHovered = false;
            _hoverPaused = false;
            CustomMinimumSize = Vector2.Zero;
            Size = Vector2.Zero;
            UpdateRequest(request, style);
            Modulate = new(Modulate.R, Modulate.G, Modulate.B, 0f);
            Scale = Vector2.One;
        }

        public void UpdateRequest(RitsuToastRequest request, RitsuToastVisualStyle style)
        {
            _request = request;
            UpdateInteractiveCursor(request);
            ApplyContent();
            ApplyStyle(style);
            ResetSize();
        }

        public void UpdateMetadataOnly(RitsuToastRequest request)
        {
            _request = request;
            UpdateInteractiveCursor(request);
            if (_closeButton != null)
                _closeButton.Visible = ShouldShowCloseButton(request);
        }

        public void SetHoverPaused(bool paused)
        {
            if (_hoverPaused == paused)
                return;
            _hoverPaused = paused;
            ApplyProgressVisual();
        }

        public override void _Draw()
        {
            base._Draw();
            if (_style == null || Size.Y <= 12f)
                return;

            var inset = Math.Max(0f, _style.BorderWidth);
            var verticalPad = _style.CornerRadius > 0
                ? Math.Max(_style.BorderWidth + 2f, _style.CornerRadius * 0.5f)
                : Math.Max(0f, _style.BorderWidth);
            var stripeHeight = Math.Max(4f, Size.Y - verticalPad * 2f);
            var accent = _style.AccentColor;
            DrawRect(new(inset, verticalPad, AccentStripeWidth, stripeHeight),
                new(accent.R, accent.G, accent.B, _isHovered ? 1f : 0.9f));
        }

        public void SetProgress(bool visible, float fraction)
        {
            _progressVisible = visible;
            _progressFraction = float.IsFinite(fraction) ? Mathf.Clamp(fraction, 0f, 1f) : 0f;
            ApplyProgressVisual();
        }

        public void SetPivotCenter(Vector2 measuredSize)
        {
            PivotOffset = measuredSize * 0.5f;
        }

        public Vector2 Measure(float width, float minHeight)
        {
            var measuredWidth = Math.Max(120f, width);
            var measuredMinHeight = Math.Max(0f, minHeight);
            CustomMinimumSize = new(measuredWidth, measuredMinHeight);
            ApplyMeasurementWidth(measuredWidth);
            ResetSize();
            var min = GetCombinedMinimumSize();
            var measuredSize = new Vector2(
                Math.Max(CustomMinimumSize.X, min.X),
                Math.Max(CustomMinimumSize.Y, min.Y));
            ApplyMeasuredSize(measuredSize);
            return measuredSize;
        }

        public void ApplyMeasuredSize(Vector2 measuredSize)
        {
            var size = new Vector2(Math.Max(1f, measuredSize.X), Math.Max(1f, measuredSize.Y));
            CustomMinimumSize = size;
            Size = size;
            QueueSort();
            _rootColumn?.QueueSort();
            _row?.QueueSort();
            _textColumn?.QueueSort();
            ApplyProgressVisual();
        }

        public void ApplyStyle(RitsuToastVisualStyle style)
        {
            _style = style;
            var theme = RitsuShellTheme.Current;
            var hasCustomOverride = _request.StyleOverride != null;
            _panelNormal = RitsuToastThemeResolver.ResolvePanelStyle(theme, _request.Level, style, hasCustomOverride,
                false);
            _panelHover = RitsuToastThemeResolver.ResolvePanelStyle(theme, _request.Level, style, hasCustomOverride,
                true);
            ApplyHoverVisual(_isHovered);
            _titleLabel?.AddThemeColorOverride("font_color", style.TitleColor);
            _titleLabel?.AddThemeFontSizeOverride("font_size", style.TitleFontSize);
            _titleLabel?.AddThemeFontOverride("font", theme.Font.BodyBold);
            _bodyLabel?.AddThemeColorOverride("font_color", style.BodyColor);
            _bodyLabel?.AddThemeFontSizeOverride("font_size", style.BodyFontSize);
            _bodyLabel?.AddThemeFontOverride("font", theme.Font.Body);
            if (_closeButton != null)
            {
                var closeSize = Math.Max(20f, style.CloseButtonSize);
                var closeNormal = RitsuToastThemeResolver.ResolveCloseButtonStyle(
                    theme, _request.Level, style, hasCustomOverride, false);
                var closeHover = RitsuToastThemeResolver.ResolveCloseButtonStyle(
                    theme, _request.Level, style, hasCustomOverride, true);
                _closeButton.CustomMinimumSize = new(closeSize, closeSize);
                _closeButton.AddThemeFontOverride("font", theme.Font.BodyBold);
                _closeButton.AddThemeFontSizeOverride("font_size", Math.Max(12, style.BadgeFontSize + 1));
                _closeButton.AddThemeColorOverride("font_color", style.TitleColor);
                _closeButton.AddThemeColorOverride("font_hover_color", theme.Text.HoverHighlight);
                _closeButton.AddThemeColorOverride("font_pressed_color", theme.Text.HoverHighlight);
                _closeButton.AddThemeStyleboxOverride("normal", closeNormal);
                _closeButton.AddThemeStyleboxOverride("hover", closeHover);
                _closeButton.AddThemeStyleboxOverride("pressed", closeHover);
                _closeButton.AddThemeStyleboxOverride("focus", closeHover);
            }

            if (_textColumn != null)
            {
                _textColumn.AddThemeConstantOverride("separation",
                    (int)Math.Round(style.TextSpacing, MidpointRounding.AwayFromZero));
                _textColumn.CustomMinimumSize = new(
                    Math.Max(1f, style.Width - style.PaddingHorizontal * 2f - AccentStripePaddingExtra), 0f);
                _textColumn.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            }

            _rootColumn?.AddThemeConstantOverride("separation",
                (int)Math.Round(style.ProgressSpacing, MidpointRounding.AwayFromZero));
            _row?.AddThemeConstantOverride("separation",
                (int)Math.Round(style.RowSpacing, MidpointRounding.AwayFromZero));
            if (_image != null)
                _image.CustomMinimumSize = new(style.ImageSize, style.ImageSize);
            if (_progressTrack != null)
            {
                _progressTrack.Color = style.ProgressTrackColor;
                _progressTrack.CustomMinimumSize = new(0f, Math.Max(0f, style.ProgressHeight));
            }

            if (_progressFill != null)
                _progressFill.Color = style.ProgressFillColor;
            ApplyProgressVisual();
            QueueRedraw();
        }

        public void SetImageOnRight(bool imageOnRight)
        {
            if (_row == null || _image == null || _textColumn == null)
                return;

            var imageIndex = _image.GetIndex();
            var textIndex = _textColumn.GetIndex();
            if (imageOnRight)
            {
                if (imageIndex > textIndex)
                    return;
                _row.MoveChild(_image, textIndex);
                return;
            }

            if (imageIndex < textIndex)
                return;
            _row.MoveChild(_image, 0);
        }

        public void SetPositionImmediate(Vector2 target)
        {
            Position = target;
        }

        public void ResetForPool()
        {
            Modulate = new(Modulate.R, Modulate.G, Modulate.B);
            Scale = Vector2.One;
            Position = Vector2.Zero;
            _request = new(string.Empty);
            _panelNormal = null;
            _panelHover = null;
            _isHovered = false;
            _pressedInside = false;
            _hoverPaused = false;
            if (_titleLabel != null)
                _titleLabel.Text = string.Empty;
            if (_bodyLabel != null)
                _bodyLabel.Text = string.Empty;
            if (_closeButton != null)
                _closeButton.Visible = false;

            _progressVisible = false;
            _progressFraction = 1f;
            ApplyProgressVisual();
            CustomMinimumSize = Vector2.Zero;
            Size = Vector2.Zero;
            if (_image == null) return;
            _image.Texture = null;
            _image.Visible = false;
        }

        private void BuildTree()
        {
            _rootColumn = new();
            AddChild(_rootColumn);

            _row = new()
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            _rootColumn.AddChild(_row);

            _image = new()
            {
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                Visible = false,
            };
            _row.AddChild(_image);

            _textColumn = new()
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
            };
            _row.AddChild(_textColumn);

            _closeButton = new()
            {
                Text = "×",
                FocusMode = FocusModeEnum.None,
                MouseFilter = MouseFilterEnum.Stop,
                MouseDefaultCursorShape = CursorShape.PointingHand,
                SizeFlagsHorizontal = SizeFlags.ShrinkEnd,
                SizeFlagsVertical = SizeFlags.ShrinkBegin,
                Visible = false,
            };
            _closeButton.Pressed += () => CloseRequested?.Invoke(this);
            _row.AddChild(_closeButton);

            _titleLabel = new()
            {
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            _textColumn.AddChild(_titleLabel);

            _bodyLabel = new()
            {
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            _textColumn.AddChild(_bodyLabel);

            _progressTrack = new()
            {
                MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                Visible = false,
            };
            _rootColumn.AddChild(_progressTrack);

            _progressFill = new()
            {
                MouseFilter = MouseFilterEnum.Ignore,
            };
            _progressTrack.AddChild(_progressFill);
            _progressTrack.Resized += ApplyProgressVisual;

            MouseEntered += () =>
            {
                _isHovered = true;
                ApplyHoverVisual(true);
                QueueRedraw();
                HoverStateChanged?.Invoke(this, true);
            };
            MouseExited += () =>
            {
                _isHovered = false;
                _pressedInside = false;
                ApplyHoverVisual(false);
                QueueRedraw();
                HoverStateChanged?.Invoke(this, false);
            };
            GuiInput += OnGuiInput;
        }

        private void OnGuiInput(InputEvent inputEvent)
        {
            if (inputEvent is not InputEventMouseButton { ButtonIndex: MouseButton.Left } mouseButton)
                return;

            if (mouseButton.Pressed)
            {
                _pressedInside = true;
                GetViewport()?.SetInputAsHandled();
                return;
            }

            var wasPressedInside = _pressedInside;
            _pressedInside = false;
            if (wasPressedInside && new Rect2(Vector2.Zero, Size).HasPoint(mouseButton.Position))
            {
                Clicked?.Invoke(this);
                GetViewport()?.SetInputAsHandled();
            }
        }

        private void ApplyContent()
        {
            if (_titleLabel != null)
            {
                _titleLabel.Text = _request.Title ?? string.Empty;
                _titleLabel.Visible = !string.IsNullOrWhiteSpace(_request.Title);
            }

            if (_bodyLabel != null)
                _bodyLabel.Text = _request.Body;

            var hasImage = _request.Image != null;
            if (_image != null)
            {
                _image.Texture = _request.Image;
                _image.Visible = hasImage;
            }

            if (_closeButton != null)
                _closeButton.Visible = ShouldShowCloseButton(_request);
        }

        private void UpdateInteractiveCursor(RitsuToastRequest request)
        {
            MouseDefaultCursorShape = request.DismissOnClick || request.OnClick != null
                ? CursorShape.PointingHand
                : CursorShape.Arrow;
        }

        private void ApplyProgressVisual()
        {
            if (_progressTrack == null || _progressFill == null)
                return;

            _progressTrack.Visible = _progressVisible;
            if (!_progressVisible)
            {
                _progressFill.Visible = false;
                return;
            }

            var trackSize = _progressTrack.Size;
            var height = trackSize.Y > 0f ? trackSize.Y : Math.Max(0f, _style?.ProgressHeight ?? 0f);
            _progressFill.Visible = _progressFraction > 0f && height > 0f;
            if (_style != null)
            {
                var fill = _style.ProgressFillColor;
                _progressFill.Color = _hoverPaused ? new(fill.R, fill.G, fill.B, fill.A * 0.45f) : fill;
            }

            _progressFill.Position = Vector2.Zero;
            _progressFill.Size = new(Math.Max(0f, trackSize.X * _progressFraction), height);
        }

        private void ApplyMeasurementWidth(float outerWidth)
        {
            if (_style == null)
                return;

            var contentWidth = Math.Max(1f, outerWidth - _style.PaddingHorizontal * 2f - AccentStripePaddingExtra);
            var textWidth = _request.Image != null
                ? Math.Max(1f, contentWidth - _style.ImageSize - _style.RowSpacing)
                : contentWidth;
            if (ShouldShowCloseButton(_request))
                textWidth = Math.Max(1f, textWidth - Math.Max(20f, _style.CloseButtonSize) - _style.RowSpacing);

            if (_rootColumn != null)
            {
                _rootColumn.CustomMinimumSize = new(contentWidth, 0f);
                _rootColumn.Size = new(contentWidth, Math.Max(1f, _rootColumn.Size.Y));
            }

            if (_row != null)
            {
                _row.CustomMinimumSize = new(contentWidth, 0f);
                _row.Size = new(contentWidth, Math.Max(1f, _row.Size.Y));
            }

            if (_textColumn != null)
            {
                _textColumn.CustomMinimumSize = new(textWidth, 0f);
                _textColumn.Size = new(textWidth, Math.Max(1f, _textColumn.Size.Y));
            }

            if (_titleLabel != null)
            {
                _titleLabel.CustomMinimumSize = new(textWidth, 0f);
                _titleLabel.Size = new(textWidth, Math.Max(1f, _titleLabel.Size.Y));
            }

            // ReSharper disable once InvertIf
            if (_bodyLabel != null)
            {
                _bodyLabel.CustomMinimumSize = new(textWidth, 0f);
                _bodyLabel.Size = new(textWidth, Math.Max(1f, _bodyLabel.Size.Y));
            }
        }

        private void ApplyHoverVisual(bool hovering)
        {
            var panel = hovering ? _panelHover : _panelNormal;
            if (panel == null)
                return;
            AddThemeStyleboxOverride("panel", panel);
        }
    }
}

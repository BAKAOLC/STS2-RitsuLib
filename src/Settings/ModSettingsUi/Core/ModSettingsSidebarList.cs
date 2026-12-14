using Godot;
using MegaCrit.Sts2.Core.ControllerInput;
using STS2RitsuLib.Compat;
using STS2RitsuLib.Ui.Shell;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Settings
{
    internal sealed record ModSettingsSidebarRow(
        ModSettingsSidebarItemKind Kind,
        string ModId,
        string? PageId,
        string? SectionId,
        string Key,
        string Label,
        string? Prefix,
        int Depth,
        string? Meta,
        Action Activate,
        Func<bool>? VisibleWhen)
    {
        public bool Selected { get; set; }

        public Action? CollapseToggle { get; init; }

        public ModSettingsSidebarTooltipInfo? TooltipInfo { get; init; }

        public bool Visible { get; set; } = true;
    }

    internal sealed record ModSettingsSidebarTooltipInfo(
        string ModId,
        string Name,
        string? Author,
        string? Version,
        string? Description,
        string? ImagePath);

    internal sealed partial class ModSettingsSidebarList : Control
    {
        private const float ModTooltipImageSize = 128f;
        private const float ModTooltipWidth = 492f;
        private const float ModGroupChevronHitWidth = 30f;

        private static readonly Dictionary<string, Texture2D?> ModImageTextureCache =
            new(StringComparer.OrdinalIgnoreCase);

        private readonly RitsuModSettingsSubmenu _owner = null!;
        private readonly List<ModSettingsSidebarRow> _rows = [];
        private readonly Dictionary<TrimCacheKey, string> _trimCache = [];
        private readonly List<ModSettingsSidebarRow> _visibleRows = [];
        private Control? _focusTooltipCard;
        private bool _focusTooltipEnabledByNavigation;
        private ModSettingsSidebarRow? _focusTooltipRow;
        private bool _hovered;
        private int _hoveredVisibleIndex = -1;
        private RitsuShellTheme? _trimCacheTheme;

        public ModSettingsSidebarList(RitsuModSettingsSubmenu owner)
        {
            _owner = owner;
            FocusMode = FocusModeEnum.All;
            MouseFilter = MouseFilterEnum.Stop;
            ClipContents = false;
            RitsuShellThemeBinding.Attach(this, OnThemeChanged);
        }

        public ModSettingsSidebarList()
        {
        }

        internal int VisibleRowCount => _visibleRows.Count;

        internal int ActiveVisibleIndex { get; private set; }

        public void ClearRows()
        {
            _rows.Clear();
            _visibleRows.Clear();
            _trimCache.Clear();
            ActiveVisibleIndex = 0;
            _hoveredVisibleIndex = -1;
            _focusTooltipEnabledByNavigation = false;
            HideFocusTooltip();
            TooltipText = string.Empty;
            UpdateMinimumSize();
            RequestScrollContainerLayout();
            QueueRedraw();
        }

        public void SetRows(IEnumerable<ModSettingsSidebarRow> rows)
        {
            _rows.Clear();
            _rows.AddRange(rows);
            _trimCache.Clear();
            RefreshRows(false);
            SyncSelection(_owner.GetSelectedModId(), _owner.GetSelectedPageKey(), _owner.GetSelectedSectionKey());
            RequestScrollContainerLayout();
        }

        public void SyncSelection(string? selectedModId, string? selectedPageKey, string? selectedSectionKey)
        {
            var selectedVisibleIndex = -1;
            foreach (var row in _rows)
            {
                row.Selected = row.Kind switch
                {
                    ModSettingsSidebarItemKind.ModGroup =>
                        string.Equals(row.ModId, selectedModId, StringComparison.OrdinalIgnoreCase),
                    ModSettingsSidebarItemKind.Page =>
                        string.Equals(row.Key, selectedPageKey, StringComparison.OrdinalIgnoreCase),
                    ModSettingsSidebarItemKind.Section =>
                        string.Equals(row.Key, selectedSectionKey, StringComparison.OrdinalIgnoreCase),
                    _ => false,
                };
            }

            var selectedPriority = -1;
            for (var i = 0; i < _visibleRows.Count; i++)
            {
                if (!_visibleRows[i].Selected)
                    continue;
                var priority = _visibleRows[i].Kind switch
                {
                    ModSettingsSidebarItemKind.Section => 3,
                    ModSettingsSidebarItemKind.Page => 2,
                    _ => 1,
                };
                if (priority < selectedPriority)
                    continue;
                selectedPriority = priority;
                selectedVisibleIndex = i;
            }

            if (selectedVisibleIndex >= 0)
                ActiveVisibleIndex = selectedVisibleIndex;
            ClampActiveIndex();
            ClampHoveredIndex();
            UpdateTooltip();
            UpdateFocusTooltip();
            UpdateMinimumSize();
            RequestScrollContainerLayout();
            QueueRedraw();
        }

        public void RefreshRows(bool redraw = true)
        {
            RebuildVisibleRows();
            ClampActiveIndex();
            ClampHoveredIndex();
            if (!redraw)
                return;
            UpdateTooltip();
            UpdateFocusTooltip();
            UpdateMinimumSize();
            RequestScrollContainerLayout();
            QueueRedraw();
        }

        public void MoveActiveBy(int delta)
        {
            var count = _visibleRows.Count;
            if (count == 0)
                return;

            _hovered = false;
            _hoveredVisibleIndex = -1;
            _focusTooltipEnabledByNavigation = true;
            ActiveVisibleIndex = Mathf.Clamp(ActiveVisibleIndex + delta, 0, count - 1);
            EnsureActiveVisible();
            UpdateTooltip();
            UpdateFocusTooltip();
            QueueRedraw();
        }

        internal void FocusFirstRowFromTop()
        {
            if (_visibleRows.Count == 0)
                return;

            _hovered = false;
            _hoveredVisibleIndex = -1;
            ActiveVisibleIndex = 0;
            _focusTooltipEnabledByNavigation = true;
            GrabFocus();
            EnsureActiveVisible();
            UpdateTooltip();
            UpdateFocusTooltip();
            QueueRedraw();
        }

        public void EnsureActiveRowVisible()
        {
            EnsureActiveVisible();
        }

        public void ShowFocusTooltipFromNavigation()
        {
            _hovered = false;
            _hoveredVisibleIndex = -1;
            _focusTooltipEnabledByNavigation = true;
            EnsureActiveVisible();
            UpdateTooltip();
            UpdateFocusTooltip();
            QueueRedraw();
        }

        public override Vector2 _GetMinimumSize()
        {
            var height = 0f;
            for (var i = 0; i < _visibleRows.Count; i++)
            {
                var row = _visibleRows[i];
                if (i > 0)
                    height += ResolveSeparation(row.Kind);
                height += ResolveRowHeight(row);
            }

            return new(1f, height);
        }

        public override void _Notification(int what)
        {
            base._Notification(what);
            switch (what)
            {
                case (int)NotificationMouseEnter:
                    _hovered = true;
                    _focusTooltipEnabledByNavigation = false;
                    HideFocusTooltip();
                    SetHoverFromY(GetLocalMousePosition().Y, false);
                    break;
                case (int)NotificationMouseExit:
                    if (_hovered || _hoveredVisibleIndex != -1)
                    {
                        _hovered = false;
                        _hoveredVisibleIndex = -1;
                        UpdateTooltip();
                        QueueRedraw();
                    }

                    break;
                case (int)NotificationFocusEnter:
                    EnsureActiveVisible();
                    QueueRedraw();
                    break;
                case (int)NotificationFocusExit:
                    _focusTooltipEnabledByNavigation = false;
                    HideFocusTooltip();
                    QueueRedraw();
                    break;
                case (int)NotificationThemeChanged:
                    OnThemeChanged(RitsuShellTheme.Current);
                    break;
            }
        }

        public override void _GuiInput(InputEvent @event)
        {
            switch (@event)
            {
                case InputEventScreenTouch or InputEventScreenDrag:
                    DisableFocusTooltip();
                    break;
                case InputEventMouseMotion motion:
                    DisableFocusTooltip();
                    SetHoverFromY(motion.Position.Y, false);
                    return;
                case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mouse:
                    DisableFocusTooltip();
                    if (SetHoverFromY(mouse.Position.Y, true))
                    {
                        ActiveVisibleIndex = _hoveredVisibleIndex;
                        if (GetActiveRow() is
                            {
                                Kind: ModSettingsSidebarItemKind.ModGroup,
                                CollapseToggle: { } collapseToggle,
                            } && mouse.Position.X < ModGroupChevronHitWidth)
                            InvokeRowAction(collapseToggle);
                        else
                            ActivateCurrent();
                    }

                    AcceptEvent();
                    return;
                case InputEventMouseButton { Pressed: true }:
                    DisableFocusTooltip();
                    break;
            }

            if (!@event.IsEcho() &&
                (@event.IsActionPressed(MegaInput.select) ||
                 @event.IsActionPressed(Sts2InputCompat.ConfirmAction) ||
                 @event.IsActionPressed("ui_accept")))
            {
                ActivateCurrent();
                AcceptEvent();
                return;
            }

            base._GuiInput(@event);
        }

        public override void _Draw()
        {
            var theme = RitsuShellTheme.Current;
            if (!ReferenceEquals(_trimCacheTheme, theme))
            {
                _trimCache.Clear();
                _trimCacheTheme = theme;
            }

            var y = 0f;
            for (var i = 0; i < _visibleRows.Count; i++)
            {
                var row = _visibleRows[i];
                if (i > 0)
                    y += ResolveSeparation(row.Kind);
                var h = ResolveRowHeight(row);
                DrawRow(theme, row, i, new(0f, y, Size.X, h));
                y += h;
            }
        }

        public override Control _MakeCustomTooltip(string forText)
        {
            if (string.IsNullOrWhiteSpace(forText))
                return null!;

            var row = GetTooltipRow();
            return row is { Kind: ModSettingsSidebarItemKind.ModGroup, TooltipInfo: not null }
                ? BuildModTooltip(row)
                : null!;
        }

        private void OnThemeChanged(RitsuShellTheme theme)
        {
            _trimCache.Clear();
            _trimCacheTheme = theme;
            HideFocusTooltip();
            UpdateFocusTooltip();
            UpdateMinimumSize();
            QueueRedraw();
        }

        private void RebuildVisibleRows()
        {
            _visibleRows.Clear();
            foreach (var row in _rows)
            {
                row.Visible = ModSettingsPredicate.Evaluate(row.VisibleWhen);
                if (!row.Visible)
                    continue;

                _visibleRows.Add(row);
            }
        }

        private void DrawRow(RitsuShellTheme theme, ModSettingsSidebarRow row, int visibleIndex, Rect2 rect)
        {
            var active = HasFocus() && visibleIndex == ActiveVisibleIndex;
            var hovered = _hovered && visibleIndex == _hoveredVisibleIndex;
            var highlighted = active || hovered || row.Selected;
            var style = ModSettingsSidebarButton.CreateStyle(row.Selected, active || hovered, row.Kind, row.Depth);
            DrawStyleBox(style, rect);
            if (active)
                DrawStyleBox(ModSettingsSidebarButton.CreateFocusStyle(row.Selected, row.Kind, row.Depth), rect);

            var font = row.Kind == ModSettingsSidebarItemKind.ModGroup
                ? theme.Font.BodyBold
                : theme.Font.Body;
            var fontSize = row.Kind switch
            {
                ModSettingsSidebarItemKind.ModGroup => 19,
                ModSettingsSidebarItemKind.Page => 17,
                ModSettingsSidebarItemKind.Section => 15,
                _ => 16,
            };
            var left = style.ContentMarginLeft + ResolveTextLeftInset(row.Kind);
            var right = style.ContentMarginRight;
            var textX = rect.Position.X + left;
            var textWidth = Math.Max(1f, rect.Size.X - left - right);
            var label = string.IsNullOrWhiteSpace(row.Prefix) ? row.Label : $"{row.Prefix}  {row.Label}";
            var color = highlighted
                ? theme.Text.HoverHighlight
                : row.Kind == ModSettingsSidebarItemKind.Section
                    ? theme.Text.SidebarSection
                    : theme.Text.LabelPrimary;

            const int metaSize = 14;
            const float metaGap = 1f;
            var metaFont = theme.Font.Body;
            var fontHeight = font.GetHeight(fontSize);
            var baseline = ResolveCenteredTextBaseline(font, fontSize, rect.Position.Y, rect.Size.Y);
            var showMeta = row.Kind == ModSettingsSidebarItemKind.ModGroup &&
                           !string.IsNullOrWhiteSpace(row.Meta) &&
                           theme.Metric.Sidebar.ShowInlinePageCount;
            if (showMeta)
            {
                var metaHeight = metaFont.GetHeight(metaSize);
                var totalHeight = fontHeight + metaGap + metaHeight;
                var textTop = rect.Position.Y + Math.Max(0f, (rect.Size.Y - totalHeight) * 0.5f);
                baseline = textTop + font.GetAscent(fontSize);
            }

            DrawString(font, new(textX, baseline), TrimToWidthCached(font, label, fontSize, textWidth),
                HorizontalAlignment.Left, textWidth, fontSize, color);

            if (!showMeta)
                return;

            var metaColor = highlighted
                ? theme.Text.HoverHighlight
                : theme.Text.RichSecondary;
            DrawString(metaFont,
                new(textX, baseline + (fontHeight - font.GetAscent(fontSize)) + metaGap +
                           metaFont.GetAscent(metaSize)),
                TrimToWidthCached(metaFont, row.Meta!, metaSize, textWidth),
                HorizontalAlignment.Left, textWidth, metaSize, metaColor);
        }

        private bool SetHoverFromY(float y, bool requireHit)
        {
            var range = ResolveVisibleRowIndexAt(y);
            if (range < 0)
            {
                if (requireHit)
                    return false;

                if (_hoveredVisibleIndex != -1)
                {
                    _hoveredVisibleIndex = -1;
                    UpdateTooltip();
                    QueueRedraw();
                }

                return true;
            }

            var changed = !_hovered || _hoveredVisibleIndex != range;
            _hovered = true;
            _hoveredVisibleIndex = range;
            if (!changed)
                return true;

            UpdateTooltip();
            QueueRedraw();
            return true;
        }

        private int ResolveVisibleRowIndexAt(float localY)
        {
            var y = 0f;
            for (var i = 0; i < _visibleRows.Count; i++)
            {
                var row = _visibleRows[i];
                if (i > 0)
                    y += ResolveSeparation(row.Kind);
                var h = ResolveRowHeight(row);
                if (localY >= y && localY <= y + h)
                    return i;
                y += h;
            }

            return -1;
        }

        private void ActivateCurrent()
        {
            var row = GetActiveRow();
            if (row == null)
                return;

            InvokeRowAction(row.Activate);
        }

        private static void InvokeRowAction(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn($"[ModSettingsSidebarList] action failed: {ex.Message}");
            }
        }

        private ModSettingsSidebarRow? GetActiveRow()
        {
            return GetVisibleRow(ActiveVisibleIndex);
        }

        private ModSettingsSidebarRow? GetTooltipRow()
        {
            return _hovered && _hoveredVisibleIndex >= 0
                ? GetVisibleRow(_hoveredVisibleIndex)
                : GetActiveRow();
        }

        private ModSettingsSidebarRow? GetVisibleRow(int targetVisibleIndex)
        {
            return targetVisibleIndex >= 0 && targetVisibleIndex < _visibleRows.Count
                ? _visibleRows[targetVisibleIndex]
                : null;
        }

        private void ClampActiveIndex()
        {
            var count = _visibleRows.Count;
            ActiveVisibleIndex = count <= 0 ? 0 : Mathf.Clamp(ActiveVisibleIndex, 0, count - 1);
        }

        private void ClampHoveredIndex()
        {
            var count = _visibleRows.Count;
            if (count <= 0 || _hoveredVisibleIndex >= count)
                _hoveredVisibleIndex = -1;
        }

        private void EnsureActiveVisible()
        {
            if (FindAncestorScrollContainer(this) is not { } scroll)
                return;

            var top = ResolveVisibleRowTop(ActiveVisibleIndex);
            var height = ResolveActiveRowHeight();
            var bottom = top + height;
            var viewTop = scroll.ScrollVertical;
            var viewBottom = viewTop + scroll.Size.Y;
            if (top < viewTop)
                scroll.ScrollVertical = Mathf.RoundToInt(top);
            else if (bottom > viewBottom)
                scroll.ScrollVertical = Mathf.RoundToInt(Mathf.Max(0f, bottom - scroll.Size.Y));
        }

        private float ResolveVisibleRowTop(int visibleIndex)
        {
            var y = 0f;
            var limit = Math.Min(visibleIndex, _visibleRows.Count);
            for (var i = 0; i < limit; i++)
            {
                if (i > 0)
                    y += ResolveSeparation(_visibleRows[i].Kind);
                y += ResolveRowHeight(_visibleRows[i]);
            }

            if (visibleIndex > 0 && visibleIndex < _visibleRows.Count)
                y += ResolveSeparation(_visibleRows[visibleIndex].Kind);
            return y;
        }

        private float ResolveActiveRowHeight()
        {
            return GetActiveRow() is { } row ? ResolveRowHeight(row) : 0f;
        }

        private void DisableFocusTooltip()
        {
            if (!_focusTooltipEnabledByNavigation && _focusTooltipCard == null)
                return;
            _focusTooltipEnabledByNavigation = false;
            HideFocusTooltip();
        }

        private void UpdateFocusTooltip()
        {
            if (!_focusTooltipEnabledByNavigation || !HasFocus() || _hovered)
            {
                HideFocusTooltip();
                return;
            }

            var row = GetActiveRow();
            if (row is not { Kind: ModSettingsSidebarItemKind.ModGroup, TooltipInfo: not null })
            {
                HideFocusTooltip();
                return;
            }

            if (ReferenceEquals(_focusTooltipRow, row) &&
                _focusTooltipCard != null &&
                IsInstanceValid(_focusTooltipCard))
            {
                PositionFocusTooltip(_focusTooltipCard);
                return;
            }

            HideFocusTooltip();
            var card = BuildModTooltip(row);
            card.Name = "RitsuSidebarFocusTooltip";
            card.MouseFilter = MouseFilterEnum.Ignore;
            card.ZIndex = 1000;
            _owner.AddChild(card);
            _focusTooltipCard = card;
            _focusTooltipRow = row;
            PositionFocusTooltip(card);
        }

        private void HideFocusTooltip()
        {
            if (_focusTooltipCard != null && IsInstanceValid(_focusTooltipCard))
                _focusTooltipCard.QueueFree();

            _focusTooltipCard = null;
            _focusTooltipRow = null;
        }

        private void PositionFocusTooltip(Control card)
        {
            if (!IsInstanceValid(card) || !IsInstanceValid(_owner))
                return;

            var size = card.GetCombinedMinimumSize();
            if (size.X <= 0f || size.Y <= 0f)
                size = card.CustomMinimumSize;
            card.Size = size;

            var listRect = GetGlobalRect();
            var ownerRect = _owner.GetGlobalRect();
            var rowTop = ResolveVisibleRowTop(ActiveVisibleIndex);
            var rowHeight = ResolveActiveRowHeight();
            var preferredGlobal = new Vector2(
                listRect.End.X + 12f,
                listRect.Position.Y + rowTop + (rowHeight - size.Y) * 0.5f);

            var position = preferredGlobal - ownerRect.Position;
            position.X = Mathf.Clamp(position.X, 8f, Math.Max(8f, ownerRect.Size.X - size.X - 8f));
            position.Y = Mathf.Clamp(position.Y, 8f, Math.Max(8f, ownerRect.Size.Y - size.Y - 8f));
            card.Position = position;
        }

        private void UpdateTooltip()
        {
            var next = GetTooltipRow() is { } row ? row.Label : string.Empty;
            if (!string.Equals(TooltipText, next, StringComparison.Ordinal))
                TooltipText = next;
        }

        private static Control BuildModTooltip(ModSettingsSidebarRow row)
        {
            var info = row.TooltipInfo!;
            var texture = LoadModImageTexture(info.ImagePath);
            return new ModSettingsSidebarTooltipCard(row, texture);
        }

        private static Texture2D? LoadModImageTexture(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return null;

            if (ModImageTextureCache.TryGetValue(path, out var cached) && IsTextureUsable(cached))
                return cached;

            ModImageTextureCache.Remove(path);

            Texture2D? texture = null;
            try
            {
                if (ResourceLoader.Exists(path))
                    texture = ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Ignore);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn(
                    $"[ModSettingsSidebarTooltip] Failed to load mod image '{path}': {ex.Message}");
            }

            ModImageTextureCache[path] = texture;
            return texture;
        }

        private static bool IsTextureUsable(Texture2D? texture)
        {
            if (texture == null)
                return false;

            try
            {
                return IsInstanceValid(texture);
            }
            catch (ObjectDisposedException)
            {
                return false;
            }
        }

        private static StyleBoxFlat GetModImageFrameStyle(RitsuShellTheme theme)
        {
            return RitsuShellStyleCache.GetOrBuild(theme, "sidebar.tooltip.imageFrame", static t =>
            {
                var border = RitsuShellThemeLayoutResolver.ResolveEdges(t, "components.tooltip.layout.borderWidth",
                    t.Metric.BorderWidth.Thin);
                var cornerRadii = RitsuShellThemeLayoutResolver.ResolveCornerRadii(t,
                    "components.tooltip.layout.image.cornerRadius", t.Metric.Radius.Default);
                return new()
                {
                    BgColor = t.Surface.Inset.Bg,
                    BorderColor = t.Surface.Inset.Border,
                    BorderWidthLeft = border.Left,
                    BorderWidthTop = border.Top,
                    BorderWidthRight = border.Right,
                    BorderWidthBottom = border.Bottom,
                    CornerRadiusTopLeft = cornerRadii.TopLeft,
                    CornerRadiusTopRight = cornerRadii.TopRight,
                    CornerRadiusBottomRight = cornerRadii.BottomRight,
                    CornerRadiusBottomLeft = cornerRadii.BottomLeft,
                    ContentMarginLeft = 4,
                    ContentMarginTop = 4,
                    ContentMarginRight = 4,
                    ContentMarginBottom = 4,
                };
            });
        }

        private static string NormalizeTooltipDescription(string? description)
        {
            return string.IsNullOrWhiteSpace(description) ? string.Empty : description.Trim();
        }

        private static string ResolvePlaceholderInitial(string name, string modId)
        {
            var source = string.IsNullOrWhiteSpace(name) ? modId : name;
            return string.IsNullOrWhiteSpace(source)
                ? "?"
                : source.Trim()[0].ToString().ToUpperInvariant();
        }

        private void RequestScrollContainerLayout(bool defer = true)
        {
            UpdateMinimumSize();
            if (GetParent() is Control parent)
            {
                parent.UpdateMinimumSize();
                if (parent is Container container)
                    container.QueueSort();
            }

            if (FindAncestorScrollContainer(this) is { } scroll)
                scroll.QueueSort();

            if (defer)
                Callable.From(DeferredRequestScrollContainerLayout).CallDeferred();
        }

        private void DeferredRequestScrollContainerLayout()
        {
            if (!IsInsideTree())
                return;

            RequestScrollContainerLayout(false);
        }

        private static float ResolveRowHeight(ModSettingsSidebarRow row)
        {
            var theme = RitsuShellTheme.Current;
            return row.Kind switch
            {
                ModSettingsSidebarItemKind.ModGroup =>
                    theme.Metric.Sidebar.ShowInlinePageCount
                        ? Math.Max(64f, theme.State.SidebarModGroupHeight)
                        : theme.State.SidebarModGroupHeight,
                ModSettingsSidebarItemKind.Page => theme.State.SidebarPageHeight,
                ModSettingsSidebarItemKind.Section => theme.State.SidebarSectionHeight,
                _ => theme.State.SidebarUtilityHeight,
            };
        }

        private static float ResolveTextLeftInset(ModSettingsSidebarItemKind kind)
        {
            return kind switch
            {
                ModSettingsSidebarItemKind.Page => 8f,
                ModSettingsSidebarItemKind.Section => 12f,
                _ => 0f,
            };
        }

        private static float ResolveCenteredTextBaseline(Font font, int fontSize, float y, float height)
        {
            return y + Math.Max(0f, (height - font.GetHeight(fontSize)) * 0.5f) + font.GetAscent(fontSize);
        }

        private static float ResolveSeparation(ModSettingsSidebarItemKind kind)
        {
            return kind switch
            {
                ModSettingsSidebarItemKind.ModGroup => RitsuShellTheme.Current.Metric.Sidebar.ModListSeparation,
                ModSettingsSidebarItemKind.Section => RitsuShellTheme.Current.Metric.Sidebar.SectionRailSeparation,
                _ => RitsuShellTheme.Current.Metric.Sidebar.PageTreeSeparation,
            };
        }

        private string TrimToWidthCached(Font font, string text, int fontSize, float maxWidth)
        {
            if (string.IsNullOrEmpty(text))
                return text;

            var widthBucket = Mathf.RoundToInt(maxWidth);
            var key = new TrimCacheKey(font.GetInstanceId(), fontSize, widthBucket, text);
            if (_trimCache.TryGetValue(key, out var cached))
                return cached;

            if (_trimCache.Count > 512)
                _trimCache.Clear();

            var trimmed = TrimToWidth(font, text, fontSize, maxWidth);
            _trimCache[key] = trimmed;
            return trimmed;
        }

        private static string TrimToWidth(Font font, string text, int fontSize, float maxWidth)
        {
            if (string.IsNullOrEmpty(text) ||
                font.GetStringSize(text, HorizontalAlignment.Left, -1f, fontSize).X <= maxWidth)
                return text;

            const string ellipsis = "...";
            var lo = 0;
            var hi = text.Length;
            while (lo < hi)
            {
                var mid = (lo + hi + 1) / 2;
                var candidate = text[..mid] + ellipsis;
                if (font.GetStringSize(candidate, HorizontalAlignment.Left, -1f, fontSize).X <= maxWidth)
                    lo = mid;
                else
                    hi = mid - 1;
            }

            return text[..Math.Max(0, lo)] + ellipsis;
        }

        private static ScrollContainer? FindAncestorScrollContainer(Node node)
        {
            for (var current = node.GetParent(); current != null; current = current.GetParent())
                if (current is ScrollContainer scroll)
                    return scroll;

            return null;
        }

        private readonly record struct TrimCacheKey(ulong FontId, int FontSize, int WidthBucket, string Text);

        private sealed partial class ModSettingsSidebarTooltipCard : Control
        {
            private const float Gap = 14f;
            private const float MetaLabelWidth = 58f;
            private const float MetaGap = 6f;
            private const float RowGap = 4f;
            private const float DescriptionGap = 7f;

            private const TextServer.LineBreakFlag WrapFlags =
                TextServer.LineBreakFlag.Mandatory | TextServer.LineBreakFlag.WordBound |
                TextServer.LineBreakFlag.Adaptive;

            private readonly ModSettingsSidebarRow _row = null!;
            private readonly Texture2D? _texture;

            public ModSettingsSidebarTooltipCard(ModSettingsSidebarRow row, Texture2D? texture)
            {
                _row = row;
                _texture = texture;
                MouseFilter = MouseFilterEnum.Ignore;
                CustomMinimumSize = Measure();
            }

            public ModSettingsSidebarTooltipCard()
            {
            }

            public override Vector2 _GetMinimumSize()
            {
                return Measure();
            }

            public override void _Draw()
            {
                var theme = RitsuShellTheme.Current;
                var info = _row.TooltipInfo!;
                var panelStyle = RitsuShellChromeStyles.CreateTooltipPanelStyle();
                DrawStyleBox(panelStyle, new(Vector2.Zero, Size));

                var content = new Rect2(
                    panelStyle.ContentMarginLeft,
                    panelStyle.ContentMarginTop,
                    Math.Max(1f, Size.X - panelStyle.ContentMarginLeft - panelStyle.ContentMarginRight),
                    Math.Max(1f, Size.Y - panelStyle.ContentMarginTop - panelStyle.ContentMarginBottom));

                DrawImageSlot(theme, info, new(content.Position, new(ModTooltipImageSize, ModTooltipImageSize)));

                var textX = content.Position.X + ModTooltipImageSize + Gap;
                var y = content.Position.Y;
                var width = Math.Max(1f, content.Size.X - ModTooltipImageSize - Gap);

                y = DrawWrappedText(info.Name, theme.Font.BodyBold, 22, theme.Text.LabelPrimary, textX, y, width);
                y += RowGap;
                y = DrawMetaLine(theme, "sidebar.tooltip.author", "Author", info.Author, textX, y, width);
                y = DrawMetaLine(theme, "sidebar.tooltip.version", "Version", info.Version, textX, y, width);
                y = DrawMetaLine(theme, "sidebar.tooltip.id", "ID", info.ModId, textX, y, width);

                var description = NormalizeTooltipDescription(info.Description);
                if (string.IsNullOrWhiteSpace(description))
                    return;

                y += DescriptionGap - RowGap;
                DrawWrappedText(description, theme.Font.Body, 15, theme.Text.LabelSecondary, textX, y, width);
            }

            private Vector2 Measure()
            {
                var theme = RitsuShellTheme.Current;
                var panelStyle = RitsuShellChromeStyles.CreateTooltipPanelStyle();
                var contentWidth = ModTooltipWidth - panelStyle.ContentMarginLeft - panelStyle.ContentMarginRight;
                var textWidth = Math.Max(1f, contentWidth - ModTooltipImageSize - Gap);
                var textHeight = MeasureWrappedText(_row.TooltipInfo!.Name, theme.Font.BodyBold, 22, textWidth);
                textHeight += RowGap;
                textHeight += MeasureMetaLine(theme, "sidebar.tooltip.author", "Author", _row.TooltipInfo.Author,
                    textWidth);
                textHeight += MeasureMetaLine(theme, "sidebar.tooltip.version", "Version", _row.TooltipInfo.Version,
                    textWidth);
                textHeight += MeasureMetaLine(theme, "sidebar.tooltip.id", "ID", _row.TooltipInfo.ModId, textWidth);

                var description = NormalizeTooltipDescription(_row.TooltipInfo.Description);
                if (!string.IsNullOrWhiteSpace(description))
                {
                    textHeight += DescriptionGap;
                    textHeight += MeasureWrappedText(description, theme.Font.Body, 15, textWidth);
                }

                var contentHeight = Math.Max(ModTooltipImageSize, textHeight);
                return new(
                    ModTooltipWidth,
                    panelStyle.ContentMarginTop + contentHeight + panelStyle.ContentMarginBottom);
            }

            private void DrawImageSlot(RitsuShellTheme theme, ModSettingsSidebarTooltipInfo info, Rect2 rect)
            {
                DrawStyleBox(GetModImageFrameStyle(theme), rect);
                var inner = rect.Grow(-4f);
                if (TryDrawTexture(_texture, inner))
                    return;

                var text = ResolvePlaceholderInitial(info.Name, info.ModId);
                var font = theme.Font.BodyBold;
                const int fontSize = 34;
                var textSize = font.GetStringSize(text, HorizontalAlignment.Center, -1f, fontSize);
                var pos = new Vector2(
                    inner.Position.X + Math.Max(0f, (inner.Size.X - textSize.X) * 0.5f),
                    inner.Position.Y + Math.Max(0f, (inner.Size.Y - font.GetHeight(fontSize)) * 0.5f) +
                    font.GetAscent(fontSize));
                DrawString(font, pos, text, HorizontalAlignment.Left, inner.Size.X, fontSize,
                    theme.Text.HoverHighlight);
            }

            private bool TryDrawTexture(Texture2D? texture, Rect2 bounds)
            {
                if (texture == null || !IsTextureUsable(texture))
                    return false;

                try
                {
                    DrawTextureRect(texture, FitTextureRect(texture, bounds), false);
                    return true;
                }
                catch (ObjectDisposedException)
                {
                    return false;
                }
            }

            private static Rect2 FitTextureRect(Texture2D texture, Rect2 bounds)
            {
                var textureSize = texture.GetSize();
                if (textureSize.X <= 0f || textureSize.Y <= 0f)
                    return bounds;

                var scale = Math.Min(bounds.Size.X / textureSize.X, bounds.Size.Y / textureSize.Y);
                var size = textureSize * scale;
                return new(bounds.Position + (bounds.Size - size) * 0.5f, size);
            }

            private float DrawMetaLine(RitsuShellTheme theme, string labelKey, string fallback, string? value, float x,
                float y, float width)
            {
                if (string.IsNullOrWhiteSpace(value))
                    return y;

                var label = ModSettingsLocalization.Get(labelKey, fallback);
                var labelFont = theme.Font.BodyBold;
                var valueFont = theme.Font.Body;
                const int fontSize = 13;
                var valueX = x + MetaLabelWidth + MetaGap;
                var valueWidth = Math.Max(1f, width - MetaLabelWidth - MetaGap);
                var trimmedValue = value.Trim();
                var labelHeight = labelFont.GetHeight(fontSize);
                var valueHeight = MeasureWrappedText(trimmedValue, valueFont, fontSize, valueWidth);
                var rowHeight = Math.Max(labelHeight, valueHeight);

                DrawString(labelFont, new(x, y + labelFont.GetAscent(fontSize)), label,
                    HorizontalAlignment.Left, MetaLabelWidth, fontSize, theme.Text.RichSecondary);
                DrawMultilineString(valueFont, new(valueX, y + valueFont.GetAscent(fontSize)), trimmedValue,
                    HorizontalAlignment.Left, valueWidth, fontSize, -1, theme.Text.LabelPrimary, WrapFlags);

                return y + rowHeight + RowGap;
            }

            private float DrawWrappedText(string text, Font font, int fontSize, Color color, float x, float y,
                float width)
            {
                if (string.IsNullOrWhiteSpace(text))
                    return y;

                var trimmed = text.Trim();
                DrawMultilineString(font, new(x, y + font.GetAscent(fontSize)), trimmed,
                    HorizontalAlignment.Left, width, fontSize, -1, color, WrapFlags);
                return y + MeasureWrappedText(trimmed, font, fontSize, width);
            }

            private static float MeasureMetaLine(RitsuShellTheme theme, string labelKey, string fallback, string? value,
                float width)
            {
                if (string.IsNullOrWhiteSpace(value))
                    return 0f;

                _ = ModSettingsLocalization.Get(labelKey, fallback);
                const int fontSize = 13;
                var valueWidth = Math.Max(1f, width - MetaLabelWidth - MetaGap);
                var labelHeight = theme.Font.BodyBold.GetHeight(fontSize);
                var valueHeight = MeasureWrappedText(value.Trim(), theme.Font.Body, fontSize, valueWidth);
                return Math.Max(labelHeight, valueHeight) + RowGap;
            }

            private static float MeasureWrappedText(string text, Font font, int fontSize, float width)
            {
                if (string.IsNullOrWhiteSpace(text))
                    return 0f;

                return font.GetMultilineStringSize(text.Trim(), HorizontalAlignment.Left, width, fontSize, -1,
                    WrapFlags).Y;
            }
        }
    }
}

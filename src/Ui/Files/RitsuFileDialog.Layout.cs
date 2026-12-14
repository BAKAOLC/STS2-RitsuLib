using Godot;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Ui.Overlay;
using STS2RitsuLib.Ui.Shell;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Ui.Files
{
    public sealed partial class RitsuFileDialog
    {
        private const float ToolbarControlHeight = 38f;
        private readonly List<ModSettingsTextButton> _buttons = [];
        private readonly List<PanelContainer> _panels = [];
        private readonly List<(SplitContainer Split, Label Grip)> _splits = [];
        private ColorRect _backdrop = null!;
        private HBoxContainer _breadcrumbRow = null!;
        private ScrollContainer _breadcrumbScroll = null!;
        private PanelContainer _breadcrumbSurface = null!;
        private Label _filesOverlayLabel = null!;
        private Label? _promptErrorLabel;
        private ColorRect? _promptShade;
        private Texture2D? _fileIcon;
        private Texture2D? _folderIcon;
        private Texture2D? _refreshIcon;
        private Texture2D? _favoriteIcon;
        private readonly List<ModSettingsTextButton> _iconButtons = [];

        private void BuildLayout()
        {
            var preferences = RitsuFileDialogPreferences.Current;
            _fileIcon = LoadIcon("images/file.svg");
            _folderIcon = LoadIcon("images/folder.svg");
            _refreshIcon = LoadIcon("images/refresh.svg");
            _favoriteIcon = LoadIcon("images/favorite.svg");
            _backdrop = new() { MouseFilter = MouseFilterEnum.Stop };
            _backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            AddChild(_backdrop);
            var scaledViewportSize = GetViewportRect().Size * 0.78f;
            _window = new(new()
            {
                Title = _options.Title ?? Text(_options.Mode switch
                {
                    FileDialog.FileModeEnum.OpenDir => "title.directory",
                    FileDialog.FileModeEnum.SaveFile => "title.save",
                    FileDialog.FileModeEnum.OpenFiles => "title.multiple",
                    FileDialog.FileModeEnum.OpenAny => "title.any",
                    _ => "title.file",
                }),
                InitialSize = new(
                    Math.Clamp(scaledViewportSize.X, 720f, 1180f),
                    Math.Clamp(scaledViewportSize.Y, 480f, 760f)),
                MinimumSize = new(720, 480),
                TitleFontSize = 20,
                FitInitialSizeToContent = false,
                Movable = true,
                Resizable = true,
            });
            _window.Closed += (_, _) => Cancel();
            _window.Resized += () => Callable.From(RebuildFocusGraph).CallDeferred();
            var body = new VBoxContainer
                { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            body.AddThemeConstantOverride("separation", 10);
            _window.SetContent(body);
            AddChild(_window);

            var toolbar = Row(body);
            _back = IconButton(toolbar, Glyph(RitsuDebugToolsGlyph.ChevronLeft), () => TraverseHistory(-1), "back");
            _forward = IconButton(toolbar, Glyph(RitsuDebugToolsGlyph.ChevronRight), () => TraverseHistory(1),
                "forward");
            IconButton(toolbar, Glyph(RitsuDebugToolsGlyph.ChevronUp), GoUp, "up");
            toolbar.AddChild(Label("path"));
            var drives = DriveInfo.GetDrives().Select(drive => (Value: drive.Name, Label: drive.Name)).ToArray();
            _drives = new(drives, drives.FirstOrDefault().Value ?? "", value => Navigate(value))
            {
                CustomMinimumSize = new(80, ToolbarControlHeight),
                SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
                TooltipText = Text("driveHint"),
            };
            toolbar.AddChild(_drives);
            _breadcrumbSurface = new()
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new(120, ToolbarControlHeight),
                MouseFilter = MouseFilterEnum.Stop,
                TooltipText = Text("pathHint"),
            };
            _breadcrumbSurface.GuiInput += input =>
            {
                if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                    ShowPathEditor(true);
            };
            toolbar.AddChild(_breadcrumbSurface);
            _breadcrumbScroll = new()
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Auto,
                VerticalScrollMode = ScrollContainer.ScrollMode.Disabled,
                MouseFilter = MouseFilterEnum.Pass,
            };
            _breadcrumbSurface.AddChild(_breadcrumbScroll);
            _breadcrumbRow = new()
            {
                SizeFlagsVertical = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Pass,
                Alignment = BoxContainer.AlignmentMode.Begin,
            };
            _breadcrumbRow.AddThemeConstantOverride("separation", 2);
            _breadcrumbScroll.AddChild(_breadcrumbRow);
            _regions.Add(_breadcrumbRow);

            _path = Edit("", "path", 120);
            _path.Visible = false;
            toolbar.AddChild(_path);
            _path.TextSubmitted += value =>
            {
                HidePathEditor();
                Navigate(value);
            };
            _path.FocusExited += HidePathEditor;
            _regions.Add(_path);
            IconButton(toolbar, _refreshIcon, () => Navigate(_directory, _historyPosition), "refresh");
            _favorite = IconButton(toolbar, _favoriteIcon, ToggleFavorite, "favorite");
            if (_options.Mode is not (FileDialog.FileModeEnum.OpenFile or FileDialog.FileModeEnum.OpenFiles))
                IconButton(toolbar, Glyph(RitsuDebugToolsGlyph.Plus), CreateDirectoryPrompt, "newFolder");

            var split = new HSplitContainer
                { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            body.AddChild(split);
            AddSplitGrip(split);
            var sidebar = new VSplitContainer { CustomMinimumSize = new(240, 0) };
            split.AddChild(sidebar);
            AddSplitGrip(sidebar);
            var favoriteBox = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
            sidebar.AddChild(favoriteBox);
            var favoriteHeader = Row(favoriteBox);
            favoriteHeader.AddChild(Label("favorites", true));
            IconButton(favoriteHeader, Glyph(RitsuDebugToolsGlyph.ChevronUp), () => MoveFavorite(-1), "favoriteUp");
            IconButton(favoriteHeader, Glyph(RitsuDebugToolsGlyph.ChevronDown), () => MoveFavorite(1), "favoriteDown");
            Button(favoriteHeader, "…", () => ShowFavoriteActions(_favorites.Cursor), 44, "actions");
            _favorites = new() { Name = "Favorites" };
            _favorites.SetGrid(false);
            favoriteBox.AddChild(_favorites);
            _favorites.ItemSelected += index => NavigateFavorite((int)index);
            _favorites.ItemActivated += index => NavigateFavorite((int)index);
            _favorites.ItemClicked += (index, _, button) =>
            {
                if (button == (long)MouseButton.Right)
                    ShowFavoriteActions((int)index);
            };
            _regions.Add(_favorites);
            var recentBox = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
            sidebar.AddChild(recentBox);
            recentBox.AddChild(Label("recent"));
            _recent = new() { Name = "RecentDirectories" };
            _recent.SetGrid(false);
            recentBox.AddChild(_recent);
            _recent.ItemSelected += index => NavigateRecent((int)index);
            _recent.ItemActivated += index => NavigateRecent((int)index);
            _regions.Add(_recent);

            var fileBox = new VBoxContainer
                { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            split.AddChild(fileBox);
            var tools = Row(fileBox);
            tools.AddChild(Label("contents", true));
            _hidden = Button(tools, Text("hidden"), ToggleHidden, 56, "hiddenHint");
            _grid = Button(tools, Text("grid"), () => SetDisplayMode(true), 48, "gridHint");
            _list = Button(tools, Text("list"), () => SetDisplayMode(false), 48, "listHint");
            _filterToggle = Button(tools, Text("filter"), ToggleNameFilter, 56, "filterHint");
            var sort = new ModSettingsDropdownChoiceControl<int>(
                [.. Enumerable.Range(0, 6).Select(index => (index, Text("sort." + index)))],
                preferences.SortOrder, index =>
                {
                    preferences.SortOrder = index;
                    SchedulePreferencesSave();
                    PopulateFiles();
                }) { CustomMinimumSize = new(150, ToolbarControlHeight), TooltipText = Text("sortHint") };
            tools.AddChild(sort);
            Button(tools, "…", () => ShowFileActions(_files.GetSelectedItems().FirstOrDefault(-1)), 44, "actions");
            var filesArea = new Control
            {
                SizeFlagsVertical = SizeFlags.ExpandFill,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            fileBox.AddChild(filesArea);
            _files = new()
            {
                Name = "Files",
                SelectMode = _options.Mode == FileDialog.FileModeEnum.OpenFiles
                    ? ItemList.SelectModeEnum.Multi
                    : ItemList.SelectModeEnum.Single,
            };
            _files.SetGrid(preferences.Thumbnails);
            _files.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            filesArea.AddChild(_files);
            _filesOverlayLabel = new()
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                MouseFilter = MouseFilterEnum.Ignore,
                Visible = false,
            };
            _filesOverlayLabel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            filesArea.AddChild(_filesOverlayLabel);
            _touchLists = [_files, _favorites, _recent];
            _files.ItemSelected += index => OnSelection((int)index);
            _files.MultiSelected += (index, _) => OnSelection((int)index);
            _files.ItemActivated += index => ActivateEntry((int)index);
            _files.ControllerActivated += index => ActivateEntry(index, true);
            _files.ItemClicked += (index, _, button) =>
            {
                if (button == (long)MouseButton.Right)
                    ShowFileActions((int)index);
            };
            _files.EmptyClicked += (_, button) =>
            {
                if (button == (long)MouseButton.Right)
                    ShowFileActions(-1);
            };
            _regions.Add(_files);
            _nameFilterRow = Row(fileBox);
            _nameFilterRow.AddChild(Label("filter"));
            _nameFilter = Edit("", "filter", 80);
            _nameFilter.ClearButtonEnabled = true;
            _nameFilterRow.AddChild(_nameFilter);
            _nameFilter.TextChanged += _ => _nameFilterDebounce = 0.14d;
            _nameFilterRow.Visible = preferences.ShowNameFilter;
            var nameRow = Row(fileBox);
            nameRow.Visible = _options.Mode != FileDialog.FileModeEnum.OpenDir;
            nameRow.AddChild(Label("file"));
            _filename = Edit(_options.InitialFile, "filePlaceholder", 120);
            nameRow.AddChild(_filename);
            _filename.TextSubmitted += _ => ConfirmSelection();
            _filename.TextChanged += _ => RefreshAccept();
            _regions.Add(_filename);
            _filterPatterns =
            [
                .. _options.Filters.Select(filter => filter.Split(';')[0].Split(',',
                    StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)),
            ];
            var choices = new List<(int Value, string Label)>();
            if (_filterPatterns.Length > 1)
                choices.Add((-1, Text("allRecognized")));
            for (var i = 0; i < _options.Filters.Count; i++)
            {
                var parts = _options.Filters[i].Split(';', 2);
                choices.Add((i, parts.Length > 1 ? parts[1].Trim() + " (" + parts[0].Trim() + ")" : parts[0]));
            }

            choices.Add((-2, Text("allFiles")));
            _filterIndex = choices[0].Value;
            var filters = new ModSettingsDropdownChoiceControl<int>(choices, _filterIndex, index =>
            {
                _filterIndex = index;
                PopulateFiles();
            })
            {
                CustomMinimumSize = new(210, ToolbarControlHeight),
                SizeFlagsHorizontal = SizeFlags.ShrinkEnd,
                TooltipText = Text("fileTypeHint"),
            };
            nameRow.AddChild(filters);
            _regions.Add(filters);
            _status = Label("loading");
            _status.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            body.AddChild(_status);
            var footer = Row(body);
            _inputHint = Label("keyboardHint", true);
            footer.AddChild(_inputHint);
            InitializeInputMode();
            Button(footer, Text("cancel"), Cancel, 100);
            _accept = Button(footer, Text(_options.Mode switch
            {
                FileDialog.FileModeEnum.SaveFile => "save",
                FileDialog.FileModeEnum.OpenDir => "selectFolder",
                _ => "open",
            }), ConfirmSelection, 130);
            _regions.Add(_accept);
            RefreshSidebar();
            RefreshToggleButtons();
        }

        private static HBoxContainer Row(Node parent)
        {
            var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            row.AddThemeConstantOverride("separation", 6);
            parent.AddChild(row);
            return row;
        }

        private Label Label(string key, bool expand = false)
        {
            var label = new Label
            {
                Text = Text(key),
                SizeFlagsHorizontal = expand ? SizeFlags.ExpandFill : SizeFlags.Fill,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                TextOverrunBehavior =
                    expand ? TextServer.OverrunBehavior.TrimEllipsis : TextServer.OverrunBehavior.NoTrimming,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            _labels.Add(label);
            return label;
        }

        private LineEdit Edit(string value, string placeholder, float width)
        {
            var edit = ModSettingsUiControlTheming.CreateStyledLineEdit(value, Text(placeholder), width,
                ToolbarControlHeight, 14);
            edit.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            edit.TooltipText = Text(placeholder switch
            {
                "path" => "pathHint",
                "filter" => "filterHint",
                _ => placeholder,
            });
            edit.FocusExited += CloseKeyboard;
            _edits.Add(edit);
            return edit;
        }

        private ModSettingsTextButton Button(Node parent, string text, Action action, float width,
            string? tooltip = null)
        {
            var button = new ModSettingsTextButton(text, ModSettingsButtonTone.Normal, action)
            {
                CustomMinimumSize = new(Math.Max(width, RitsuShellTheme.Current.Font.BodyBold.GetStringSize(text,
                    fontSize: 14).X + 28), ToolbarControlHeight),
                TooltipText = tooltip == null ? text : Text(tooltip),
            };
            _buttons.Add(button);
            parent.AddChild(button);
            return button;
        }

        private void ApplyTheme()
        {
            if (_closing || !_attached)
                return;
            var theme = RitsuShellTheme.Current;
            _backdrop.Color = theme.Color.ModalBackdrop;
            if (_promptShade != null && IsInstanceValid(_promptShade))
                _promptShade.Color = theme.Color.ModalBackdrop;
            RitsuShellTooltipTheme.ApplyToTreeRoot(this, theme);
            foreach (var label in _labels.Where(IsInstanceValid))
            {
                label.AddThemeFontOverride("font", theme.Font.BodyBold);
                label.AddThemeFontSizeOverride("font_size", 14);
                label.AddThemeColorOverride("font_color", theme.Text.LabelPrimary);
            }

            ApplyStatusTheme(theme);
            if (_promptErrorLabel != null && IsInstanceValid(_promptErrorLabel))
                _promptErrorLabel.AddThemeColorOverride("font_color", theme.State.Danger);

            foreach (var edit in _edits.Where(IsInstanceValid))
            {
                ModSettingsUiControlTheming.ApplyEntryLineEditValueFieldTheme(edit, theme.Font.BodyBold, 14);
                ModSettingsUiControlTheming.ApplyPopupMenuListTheme(edit.GetMenu(), 14);
                edit.AddThemeIconOverride("clear",
                    RitsuDebugToolsIcons.Get(RitsuDebugToolsGlyph.Close, 18, theme.Text.LabelSecondary));
            }

            foreach (var button in _buttons.Where(IsInstanceValid))
            {
                button.Notification((int)NotificationThemeChanged);
                ModSettingsUiControlTheming.RefreshAdaptiveButtonText(button);
            }

            foreach (var panel in _panels.Where(IsInstanceValid))
                panel.AddThemeStyleboxOverride("panel", RitsuShellChromeStyles.CreateSurfaceStyle());
            if (IsInstanceValid(_breadcrumbSurface))
                _breadcrumbSurface.AddThemeStyleboxOverride("panel",
                    RitsuShellChromeStyles.CreateEntryFieldFrameStyle(false));
            if (IsInstanceValid(_breadcrumbScroll))
                ModSettingsUiControlTheming.ApplySettingsScrollContainerTheme(_breadcrumbScroll, theme);
            foreach (var (split, grip) in _splits)
            {
                var style = (StyleBoxFlat)RitsuShellChromeStyles.CreateInsetSurfaceStyle().Duplicate();
                style.BgColor = theme.Component.DragHandle.Default.Bg;
                style.BorderColor = theme.Component.DragHandle.Default.Border;
                split.AddThemeStyleboxOverride("split_bar_background", style);
                grip.AddThemeFontOverride("font", theme.Font.BodyBold);
                grip.AddThemeFontSizeOverride("font_size", theme.Metric.FontSize.Grip);
                grip.AddThemeColorOverride("font_color", theme.Text.Grip);
            }

            _files.ApplyTheme();
            _favorites.ApplyTheme();
            _recent.ApplyTheme();
            RetintListIcons(_files, theme.Text.LabelSecondary, true);
            RetintListIcons(_favorites, theme.Text.LabelSecondary, false);
            RetintListIcons(_recent, theme.Text.LabelSecondary, false);
            RefreshBreadcrumbs();
            ApplyIconButtonStyles();
        }

        private void ApplyStatusTheme(RitsuShellTheme theme)
        {
            var statusColor = _statusIsError ? theme.State.Danger : theme.Text.LabelSecondary;
            if (IsInstanceValid(_status))
            {
                _status.AddThemeFontOverride("font", theme.Font.Body);
                _status.AddThemeFontSizeOverride("font_size", 14);
                _status.AddThemeColorOverride("font_color", statusColor);
            }

            if (!IsInstanceValid(_filesOverlayLabel))
                return;
            _filesOverlayLabel.AddThemeFontOverride("font", theme.Font.Body);
            _filesOverlayLabel.AddThemeFontSizeOverride("font_size", 15);
            _filesOverlayLabel.AddThemeColorOverride("font_color", statusColor);
        }

        private void RetintListIcons(ItemList list, Color iconTint, bool preserveThumbnails)
        {
            if (!IsInstanceValid(list))
                return;
            for (var i = 0; i < list.ItemCount; i++)
            {
                var icon = list.GetItemIcon(i);
                var isPlaceholder = ReferenceEquals(icon, _fileIcon) || ReferenceEquals(icon, _folderIcon);
                list.SetItemIconModulate(i, !preserveThumbnails || isPlaceholder ? iconTint : Colors.White);
            }
        }

        private void ShowPathEditor(bool selectAll)
        {
            if (_closing)
                return;
            _breadcrumbSurface.Visible = false;
            _path.Visible = true;
            _path.Text = _directory;
            _path.GrabFocus();
            if (selectAll)
                _path.SelectAll();
            ScheduleRebuildFocusGraph();
        }

        private void HidePathEditor()
        {
            if (_closing || !IsInstanceValid(_path) || !IsInstanceValid(_breadcrumbSurface))
                return;
            _path.Visible = false;
            _breadcrumbSurface.Visible = true;
            ScheduleRebuildFocusGraph();
        }

        private void RefreshBreadcrumbs()
        {
            if (!IsInstanceValid(_breadcrumbRow))
                return;
            var focus = GetViewport()?.GuiGetFocusOwner();
            var restoreBreadcrumbFocus = focus != null && IsInstanceValid(focus) && _breadcrumbRow.IsAncestorOf(focus);
            foreach (var child in _breadcrumbRow.GetChildren())
            {
                _breadcrumbRow.RemoveChild(child);
                child.QueueFree();
            }

            if (string.IsNullOrWhiteSpace(_directory))
            {
                if (restoreBreadcrumbFocus && IsInstanceValid(_files))
                    _files.GrabFocus();
                ScheduleRebuildFocusGraph();
                return;
            }

            var theme = RitsuShellTheme.Current;
            var segments = BuildPathSegments(_directory);
            var focusRing = RitsuShellChromeStyles.CreateFocusRingOverlayStyle(theme.State.ControlRadius);
            Button? lastSegmentButton = null;
            for (var i = 0; i < segments.Count; i++)
            {
                if (i > 0)
                {
                    var sep = new Label
                    {
                        Text = "›",
                        VerticalAlignment = VerticalAlignment.Center,
                        MouseFilter = MouseFilterEnum.Ignore,
                    };
                    sep.AddThemeFontOverride("font", theme.Font.Body);
                    sep.AddThemeFontSizeOverride("font_size", 14);
                    sep.AddThemeColorOverride("font_color", theme.Text.LabelSecondary);
                    _breadcrumbRow.AddChild(sep);
                }

                var (label, targetPath) = segments[i];
                var isCurrent = i == segments.Count - 1;
                var segmentButton = new ModSettingsGamepadCompatibleButton
                {
                    Text = label,
                    Flat = true,
                    FocusMode = FocusModeEnum.All,
                    MouseDefaultCursorShape = CursorShape.PointingHand,
                    SizeFlagsVertical = SizeFlags.ShrinkCenter,
                    TooltipText = targetPath,
                };
                segmentButton.BeginBulkThemeOverride();
                try
                {
                    segmentButton.AddThemeFontOverride("font", isCurrent ? theme.Font.BodyBold : theme.Font.Body);
                    segmentButton.AddThemeFontSizeOverride("font_size", 14);
                    segmentButton.AddThemeColorOverride("font_color",
                        isCurrent ? theme.Text.LabelPrimary : theme.Text.LabelSecondary);
                    segmentButton.AddThemeColorOverride("font_hover_color", theme.Text.HoverHighlight);
                    segmentButton.AddThemeColorOverride("font_pressed_color", theme.Text.HoverHighlight);
                    segmentButton.AddThemeColorOverride("font_focus_color", theme.Text.HoverHighlight);
                    segmentButton.AddThemeStyleboxOverride("focus", focusRing);
                }
                finally
                {
                    segmentButton.EndBulkThemeOverride();
                }

                segmentButton.Pressed += () => Navigate(targetPath);
                _breadcrumbRow.AddChild(segmentButton);
                lastSegmentButton = segmentButton;
            }

            if (restoreBreadcrumbFocus && _breadcrumbSurface.Visible)
                (lastSegmentButton ?? (Control)_files).GrabFocus();

            ScheduleRebuildFocusGraph();
            Callable.From(() =>
            {
                if (IsInstanceValid(_breadcrumbScroll))
                    _breadcrumbScroll.ScrollHorizontal = int.MaxValue;
            }).CallDeferred();
        }

        private static List<(string Label, string FullPath)> BuildPathSegments(string directory)
        {
            var result = new List<(string Label, string FullPath)>();
            var current = directory;
            while (!string.IsNullOrEmpty(current))
            {
                var trimmed = Path.TrimEndingDirectorySeparator(current);
                var name = Path.GetFileName(trimmed);
                if (string.IsNullOrEmpty(name))
                {
                    result.Add((current, current));
                    break;
                }

                result.Add((name, current));
                var parent = Directory.GetParent(current)?.FullName;
                if (string.IsNullOrEmpty(parent) ||
                    RitsuFileDialogPreferences.PathComparer.Equals(parent, current))
                    break;
                current = parent;
            }

            result.Reverse();
            return result;
        }

        private ModSettingsTextButton IconButton(Node parent, Texture2D? icon, Action action, string tooltip)
        {
            var button = Button(parent, "", action, 44, tooltip);
            button.Icon = icon;
            button.IconAlignment = HorizontalAlignment.Center;
            button.ExpandIcon = true;
            button.AddThemeConstantOverride("icon_max_width", 20);
            _iconButtons.Add(button);
            return button;
        }

        private void AddSplitGrip(SplitContainer split)
        {
            split.DraggerVisibility = SplitContainer.DraggerVisibilityEnum.Hidden;
            var grip = new Label
            {
                Text = split.Vertical ? "::::" : ":\n:\n:",
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            split.GetDragAreaControl().AddChild(grip);
            grip.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            _splits.Add((split, grip));
        }

        private void ApplyIconButtonStyles()
        {
            var theme = RitsuShellTheme.Current;
            var disabledTint = new Color(
                theme.Text.LabelSecondary.R,
                theme.Text.LabelSecondary.G,
                theme.Text.LabelSecondary.B,
                0.45f);
            foreach (var button in _iconButtons)
            {
                button.AddThemeColorOverride("icon_normal_color", theme.Text.LabelPrimary);
                button.AddThemeColorOverride("icon_hover_color", theme.Text.HoverHighlight);
                button.AddThemeColorOverride("icon_pressed_color", theme.Text.HoverHighlight);
                button.AddThemeColorOverride("icon_focus_color", theme.Text.HoverHighlight);
                button.AddThemeColorOverride("icon_disabled_color", disabledTint);
                foreach (var state in new[] { "normal", "hover", "pressed", "focus", "disabled" })
                {
                    var style = (StyleBox)button.GetThemeStylebox(state).Duplicate();
                    style.ContentMarginLeft = 4;
                    style.ContentMarginRight = 4;
                    button.AddThemeStyleboxOverride(state, style);
                }
            }
        }

        private static Texture2D? Glyph(RitsuDebugToolsGlyph glyph) =>
            RitsuDebugToolsIcons.Get(glyph, 20, Colors.White);

        private static ImageTexture LoadIcon(string path)
        {
            using var image = new Image();
            var error = image.LoadSvgFromString(RitsuAssetStore.Pack.ReadAllText(path), 2f);
            if (error != Error.Ok)
                throw new InvalidDataException($"Could not load file picker icon '{path}': {error}");
            return ImageTexture.CreateFromImage(image);
        }
    }
}

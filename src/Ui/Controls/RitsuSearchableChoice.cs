using Godot;
using STS2RitsuLib.Search;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Ui.Controls
{
    /// <summary>
    ///     <para xml:lang="en">Represents one selectable entry in a <see cref="RitsuSearchableChoice" /> control.</para>
    ///     <para xml:lang="zh-CN">表示 <see cref="RitsuSearchableChoice" /> 控件中的一个可选项。</para>
    /// </summary>
    public sealed record RitsuSearchableChoiceOption(
        string Id,
        string Label,
        string? SearchText = null)
    {
        internal string CombinedSearchText { get; } = $"{Label} {Id} {SearchText}";
        internal RitsuSearchPreparedText PreparedSearchText { get; } = new($"{Label} {Id} {SearchText}");
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         A themed collapsible searchable choice selector supporting live theme binding (global or module scope),
    ///         <see cref="RitsuSearchMatcher" /> fuzzy/pinyin matching, and dynamic option updates.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         带主题的可折叠搜索选择器，支持全局或模块作用域实时主题绑定、<see cref="RitsuSearchMatcher" />
    ///         模糊与拼音搜索，以及动态替换选项列表。
    ///     </para>
    /// </summary>
    public sealed partial class RitsuSearchableChoice : VBoxContainer
    {
        private const float MaximumListHeight = 220f;
        private readonly Dictionary<string, Button> _optionButtons = new(StringComparer.Ordinal);
        private readonly Dictionary<string, RitsuSearchableChoiceOption> _options = new(StringComparer.Ordinal);
        private readonly RitsuShellThemeScope? _themeScope;
        private VBoxContainer? _body;
        private Label? _emptyLabel;
        private bool _expanded;
        private Button? _header;
        private VBoxContainer? _list;
        private ScrollContainer? _scroll;
        private LineEdit? _search;
        private RitsuShellThemeBinding? _themeBinding;
        private string _title = "";
        private string _emptyText = "";

        /// <summary>
        ///     <para xml:lang="en">Initializes an empty instance for Godot scene deserialization.</para>
        ///     <para xml:lang="zh-CN">为 Godot 场景反序列化初始化空实例。</para>
        /// </summary>
        public RitsuSearchableChoice()
        {
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a configured searchable choice selector.</para>
        ///     <para xml:lang="zh-CN">创建已配置的可搜索选择控件。</para>
        /// </summary>
        public RitsuSearchableChoice(
            string title,
            string searchPlaceholder,
            string emptyText,
            IReadOnlyList<RitsuSearchableChoiceOption> options,
            string? selectedId = null,
            RitsuShellThemeScope? themeScope = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(title);
            ArgumentException.ThrowIfNullOrWhiteSpace(searchPlaceholder);
            ArgumentException.ThrowIfNullOrWhiteSpace(emptyText);
            ArgumentNullException.ThrowIfNull(options);

            _title = title;
            _emptyText = emptyText;
            _themeScope = themeScope;
            SizeFlagsHorizontal = SizeFlags.ExpandFill;
            AddThemeConstantOverride("separation", 7);

            _header = new ModSettingsMiniButton(string.Empty, ToggleExpanded)
            {
                Alignment = HorizontalAlignment.Left,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new(220f, CurrentTheme.Metric.Entry.ValueMinHeight),
            };
            AddChild(_header);

            _body = new()
            {
                Visible = false,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            _body.AddThemeConstantOverride("separation", 7);
            AddChild(_body);

            _search = ModSettingsUiControlTheming.CreateStyledLineEdit(string.Empty, searchPlaceholder);
            _search.ClearButtonEnabled = true;
            _search.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            _search.TextChanged += _ => RefreshVisibleOptions();
            _body.AddChild(_search);

            _scroll = new()
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            };
            ModSettingsUiControlTheming.ApplySettingsScrollContainerThemeForDropdownList(_scroll, CurrentTheme);
            _body.AddChild(_scroll);

            var frame = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _scroll.AddChild(frame);
            _list = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _list.AddThemeConstantOverride("separation", 5);
            frame.AddChild(_list);

            _emptyLabel = new()
            {
                Text = _emptyText,
                Visible = false,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
            };
            _list.AddChild(_emptyLabel);

            SetOptions(options, selectedId);
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the currently selected option identifier, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">获取当前选中项的标识符；未选中时为 <see langword="null" />。</para>
        /// </summary>
        public string? SelectedId { get; private set; }

        /// <summary>
        ///     <para xml:lang="en">Raised when the user selects a different option.</para>
        ///     <para xml:lang="zh-CN">当用户选择不同选项时触发。</para>
        /// </summary>
        public event Action<string?>? SelectionChanged;

        private RitsuShellTheme CurrentTheme => _themeScope?.Current ?? RitsuShellTheme.Current;

        /// <inheritdoc />
        public override void _Ready()
        {
            base._Ready();
            _themeBinding ??= _themeScope != null
                ? RitsuShellThemeBinding.Attach(this, _themeScope, ApplyTheme, applyImmediately: true)
                : RitsuShellThemeBinding.Attach(this, ApplyTheme, applyImmediately: true);
        }

        /// <summary>
        ///     <para xml:lang="en">Replaces all options and updates the selected identifier without firing <see cref="SelectionChanged" />.</para>
        ///     <para xml:lang="zh-CN">替换所有选项并更新选中标识符，不触发 <see cref="SelectionChanged" />。</para>
        /// </summary>
        public void SetOptions(IReadOnlyList<RitsuSearchableChoiceOption> options, string? selectedId = null)
        {
            ArgumentNullException.ThrowIfNull(options);
            if (options.Any(static option => option == null ||
                                             string.IsNullOrWhiteSpace(option.Id) ||
                                             string.IsNullOrWhiteSpace(option.Label)))
                throw new ArgumentException("Searchable choices require non-empty IDs and labels.", nameof(options));
            if (options.Select(static option => option.Id).Distinct(StringComparer.Ordinal).Count() != options.Count)
                throw new ArgumentException("Searchable choice IDs must be unique.", nameof(options));

            _options.Clear();
            foreach (var button in _optionButtons.Values)
                if (IsInstanceValid(button))
                {
                    button.GetParent()?.RemoveChild(button);
                    button.QueueFree();
                }

            _optionButtons.Clear();

            var rowHeight = CurrentTheme.Metric.Entry.ValueMinHeight;
            foreach (var option in options)
            {
                _options[option.Id] = option;
                if (_list == null)
                    continue;

                var capturedId = option.Id;
                var button = ModSettingsUiControlTheming.CreateCompactSettingsToggleButton(
                    option.Label, false, _themeScope);
                button.CustomMinimumSize = new(0f, rowHeight);
                button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                button.TooltipText = $"{option.Label}\n{option.Id}";
                button.Pressed += () => Select(capturedId);
                _optionButtons.Add(option.Id, button);
                _list.AddChild(button);
            }

            if (_list != null && _emptyLabel != null && IsInstanceValid(_emptyLabel))
                _list.MoveChild(_emptyLabel, _list.GetChildCount() - 1);

            if (_scroll != null)
                _scroll.CustomMinimumSize = new(0f, ResolveListHeight(options.Count));

            SetSelectedId(selectedId ?? SelectedId);
            RefreshVisibleOptions();
        }

        /// <summary>
        ///     <para xml:lang="en">Updates the selected identifier without firing <see cref="SelectionChanged" />.</para>
        ///     <para xml:lang="zh-CN">更新选中标识符，不触发 <see cref="SelectionChanged" />。</para>
        /// </summary>
        public void SetSelectedId(string? selectedId)
        {
            if (selectedId != null && !_options.ContainsKey(selectedId))
                selectedId = null;
            SelectedId = selectedId;
            RefreshSelection();
        }

        private void ApplyTheme(RitsuShellTheme theme)
        {
            if (!IsInstanceValid(this))
                return;

            if (_header != null && IsInstanceValid(_header))
                _header.CustomMinimumSize = new(220f, theme.Metric.Entry.ValueMinHeight);
            if (_scroll != null && IsInstanceValid(_scroll))
                ModSettingsUiControlTheming.ApplySettingsScrollContainerThemeForDropdownList(_scroll, theme);
            if (_emptyLabel != null && IsInstanceValid(_emptyLabel))
            {
                _emptyLabel.AddThemeFontOverride("font", theme.Font.Body);
                _emptyLabel.AddThemeColorOverride("font_color", theme.Text.Hint);
            }

            RefreshSelection(theme);
        }

        private void ToggleExpanded()
        {
            if (_body == null || _search == null)
                return;

            _expanded = !_expanded;
            _body.Visible = _expanded;
            RefreshHeader();
            if (!_expanded)
                return;

            RefreshVisibleOptions();
            _search.GrabFocus();
        }

        private void Select(string id)
        {
            var changed = !string.Equals(SelectedId, id, StringComparison.Ordinal);
            SelectedId = id;
            _expanded = false;
            if (_body != null)
                _body.Visible = false;
            if (_search != null)
                _search.Text = string.Empty;
            RefreshVisibleOptions();
            RefreshSelection();
            if (changed)
                SelectionChanged?.Invoke(SelectedId);
        }

        private void RefreshSelection()
        {
            RefreshSelection(CurrentTheme);
        }

        private void RefreshSelection(RitsuShellTheme theme)
        {
            foreach (var (id, button) in _optionButtons)
            {
                if (!IsInstanceValid(button))
                    continue;
                var selected = string.Equals(SelectedId, id, StringComparison.Ordinal);
                button.ButtonPressed = selected;
                ModSettingsUiControlTheming.ApplySettingsToggleButtonStyle(button, selected, false, theme);
                ModSettingsUiControlTheming.RefreshAdaptiveButtonText(button);
            }

            RefreshHeader();
        }

        private void RefreshHeader()
        {
            if (_header == null || !IsInstanceValid(_header))
                return;

            var selected = SelectedId != null && _options.TryGetValue(SelectedId, out var option)
                ? $" · {option.Label}"
                : $" ({_options.Count})";
            _header.Text = $"{_title}{selected}  {(_expanded ? "▾" : "▸")}";
            _header.TooltipText = SelectedId != null && _options.TryGetValue(SelectedId, out option)
                ? $"{_title}\n{option.Label}\n{option.Id}"
                : _title;
            ModSettingsUiControlTheming.RefreshAdaptiveButtonText(_header);
        }

        private void RefreshVisibleOptions()
        {
            var query = _search?.Text ?? string.Empty;
            var terms = query.Split(
                (char[]?)null,
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var visibleCount = 0;
            foreach (var (id, button) in _optionButtons)
            {
                if (!IsInstanceValid(button))
                    continue;
                var option = _options[id];
                var visible = terms.All(term =>
                    RitsuSearchMatcher.Contains(option.CombinedSearchText, term, option.PreparedSearchText));
                button.Visible = visible;
                if (visible)
                    visibleCount++;
            }

            if (_emptyLabel != null && IsInstanceValid(_emptyLabel))
                _emptyLabel.Visible = visibleCount == 0;
        }

        private float ResolveListHeight(int optionCount)
        {
            var rowHeight = CurrentTheme.Metric.Entry.ValueMinHeight + 5f;
            return Math.Min(MaximumListHeight, Math.Max(rowHeight, Math.Max(1, optionCount) * rowHeight));
        }
    }
}

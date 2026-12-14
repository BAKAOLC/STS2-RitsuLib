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
    /// <param name="Id">
    ///     <para xml:lang="en">The unique non-whitespace identifier for this option.</para>
    ///     <para xml:lang="zh-CN">该选项的唯一非空白标识符。</para>
    /// </param>
    /// <param name="Label">
    ///     <para xml:lang="en">The non-whitespace display label shown to the user.</para>
    ///     <para xml:lang="zh-CN">向用户显示的非空白选项标签。</para>
    /// </param>
    /// <param name="SearchText">
    ///     <para xml:lang="en">Optional extra search keywords indexed alongside <paramref name="Label" /> and <paramref name="Id" />, or <see langword="null" />.</para>
    ///     <para xml:lang="zh-CN">与 <paramref name="Label" /> 和 <paramref name="Id" /> 一同参与搜索匹配的可选附加关键词，可为 <see langword="null" />。</para>
    /// </param>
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
    ///         A themed collapsible searchable choice selector supporting global or scoped live theme binding,
    ///         <see cref="RitsuSearchMatcher" /> fuzzy and pinyin matching, and dynamic option replacement.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         采用主题样式的可折叠搜索选择器，支持全局或限定作用域的实时主题绑定、<see cref="RitsuSearchMatcher" />
    ///         模糊与拼音匹配，以及动态替换选项列表。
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
        ///     <para xml:lang="en">Initializes an unconfigured instance for Godot scene deserialization.</para>
        ///     <para xml:lang="zh-CN">为 Godot 场景反序列化初始化未配置的空实例。</para>
        /// </summary>
        public RitsuSearchableChoice()
        {
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a configured collapsible searchable choice selector.</para>
        ///     <para xml:lang="zh-CN">创建已配置的可折叠搜索选择控件。</para>
        /// </summary>
        /// <param name="title">
        ///     <para xml:lang="en">The non-whitespace header title displayed on the collapsible toggle button.</para>
        ///     <para xml:lang="zh-CN">显示在可折叠标题按钮上的非空白标题文本。</para>
        /// </param>
        /// <param name="searchPlaceholder">
        ///     <para xml:lang="en">The non-whitespace placeholder shown when the search box is empty.</para>
        ///     <para xml:lang="zh-CN">搜索输入框为空时显示的非空白占位文本。</para>
        /// </param>
        /// <param name="emptyText">
        ///     <para xml:lang="en">The non-whitespace message shown when no options match the current query.</para>
        ///     <para xml:lang="zh-CN">当前搜索词未匹配任何选项时显示的非空白提示文本。</para>
        /// </param>
        /// <param name="options">
        ///     <para xml:lang="en">The initial list of selectable options. Each entry must have a unique non-whitespace identifier and non-whitespace label.</para>
        ///     <para xml:lang="zh-CN">初始可选项列表；每项都必须具有唯一的非空白标识符与非空白标签。</para>
        /// </param>
        /// <param name="selectedId">
        ///     <para xml:lang="en">Optional initially selected option identifier, or <see langword="null" />. Unknown identifiers leave the selection empty.</para>
        ///     <para xml:lang="zh-CN">可选的初始选中项标识符，可为 <see langword="null" />；未匹配任何选项时保持未选中状态。</para>
        /// </param>
        /// <param name="themeScope">
        ///     <para xml:lang="en">Optional theme scope for live styling, or <see langword="null" /> to bind to the global shell theme.</para>
        ///     <para xml:lang="zh-CN">用于实时主题绑定的可选主题作用域；为 <see langword="null" /> 时绑定到全局界面主题。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">
        ///         <paramref name="title" />, <paramref name="searchPlaceholder" />, <paramref name="emptyText" />, or
        ///         <paramref name="options" /> is <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="title" />、<paramref name="searchPlaceholder" />、<paramref name="emptyText" /> 或
        ///         <paramref name="options" /> 为 <see langword="null" />。
        ///     </para>
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <paramref name="title" />, <paramref name="searchPlaceholder" />, or <paramref name="emptyText" /> is
        ///         empty or whitespace, or <paramref name="options" /> contains a <see langword="null" /> entry, a blank
        ///         identifier or label, or duplicate identifiers.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="title" />、<paramref name="searchPlaceholder" /> 或 <paramref name="emptyText" />
        ///         为空白字符串，或 <paramref name="options" /> 包含 <see langword="null" /> 项、空白标识符或标签、或重复标识符。
        ///     </para>
        /// </exception>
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

            _header = new ModSettingsMiniButton(string.Empty, ToggleExpanded, _themeScope)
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

            _search = ModSettingsUiControlTheming.CreateStyledLineEdit(searchPlaceholder, _themeScope);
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
        ///     <para xml:lang="en">Gets the currently selected option identifier, or <see langword="null" /> if no option is selected.</para>
        ///     <para xml:lang="zh-CN">获取当前选中项的标识符；未选中任何选项时为 <see langword="null" />。</para>
        /// </summary>
        public string? SelectedId { get; private set; }

        /// <summary>
        ///     <para xml:lang="en">Raised when the user selects a different option, passing the newly selected option identifier.</para>
        ///     <para xml:lang="zh-CN">当用户选择不同选项时触发，并传入新选中项的标识符。</para>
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
        ///     <para xml:lang="en">Replaces all available options and updates the active selection without raising <see cref="SelectionChanged" />.</para>
        ///     <para xml:lang="zh-CN">替换所有可选项并更新当前选中状态，不触发 <see cref="SelectionChanged" />。</para>
        /// </summary>
        /// <param name="options">
        ///     <para xml:lang="en">The replacement list of selectable options. Each entry must have a unique non-whitespace identifier and non-whitespace label.</para>
        ///     <para xml:lang="zh-CN">用于替换的可选项列表；每项都必须具有唯一的非空白标识符与非空白标签。</para>
        /// </param>
        /// <param name="selectedId">
        ///     <para xml:lang="en">
        ///         The option identifier to select after replacement, or <see langword="null" /> to retain the current
        ///         <see cref="SelectedId" /> if it still exists in <paramref name="options" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         替换后要选中的选项标识符；为 <see langword="null" /> 时，若当前 <see cref="SelectedId" /> 仍存在于
        ///         <paramref name="options" /> 中则予以保留。
        ///     </para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="options" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="options" /> 为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en"><paramref name="options" /> contains a <see langword="null" /> entry, a blank identifier or label, or duplicate identifiers.</para>
        ///     <para xml:lang="zh-CN"><paramref name="options" /> 包含 <see langword="null" /> 项、空白标识符或标签，或存在重复标识符。</para>
        /// </exception>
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
        ///     <para xml:lang="en">
        ///         Updates <see cref="SelectedId" /> without raising <see cref="SelectionChanged" />. Identifiers not
        ///         present in the current options clear the selection.
        ///     </para>
        ///     <para xml:lang="zh-CN">更新 <see cref="SelectedId" /> 而不触发 <see cref="SelectionChanged" />。若标识符不在当前选项列表中，则清空选中状态。</para>
        /// </summary>
        /// <param name="selectedId">
        ///     <para xml:lang="en">The option identifier to select, or <see langword="null" /> to clear the selection.</para>
        ///     <para xml:lang="zh-CN">要选中的选项标识符；传入 <see langword="null" /> 可清空当前选中状态。</para>
        /// </param>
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

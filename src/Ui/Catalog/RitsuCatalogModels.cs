using Godot;
using STS2RitsuLib.Search;

namespace STS2RitsuLib.Ui.Catalog
{
    /// <summary>
    ///     <para xml:lang="en">Selects the item layout used by a <see cref="RitsuCatalogBrowser" />.</para>
    ///     <para xml:lang="zh-CN">选择 <see cref="RitsuCatalogBrowser" /> 使用的目录项布局。</para>
    /// </summary>
    public enum RitsuCatalogPresentation
    {
        /// <summary>
        ///     <para xml:lang="en">Shows one full-width item per row.</para>
        ///     <para xml:lang="zh-CN">每行显示一个占满宽度的目录项。</para>
        /// </summary>
        List,

        /// <summary>
        ///     <para xml:lang="en">Shows compact icon tiles in an adaptive multi-column grid.</para>
        ///     <para xml:lang="zh-CN">以自适应多列网格显示紧凑图标卡片。</para>
        /// </summary>
        Grid,
    }

    /// <summary>
    ///     <para xml:lang="en">Selects how selected-item details are presented by a <see cref="RitsuCatalogBrowser" />.</para>
    ///     <para xml:lang="zh-CN">选择 <see cref="RitsuCatalogBrowser" /> 呈现所选目录项详情的方式。</para>
    /// </summary>
    public enum RitsuCatalogDetailPresentation
    {
        /// <summary>
        ///     <para xml:lang="en">Keeps a compact catalog beside an always-visible detail pane.</para>
        ///     <para xml:lang="zh-CN">在常驻详情面板旁保留紧凑目录。</para>
        /// </summary>
        Inline,

        /// <summary>
        ///     <para xml:lang="en">Uses the full browser for items and slides details over its right edge on demand.</para>
        ///     <para xml:lang="zh-CN">让目录占满浏览器，并在需要时从右侧滑入覆盖式详情抽屉。</para>
        /// </summary>
        Drawer,
    }

    /// <summary>
    ///     <para xml:lang="en">Selects the visual tone of a catalog item's explicit quick action.</para>
    ///     <para xml:lang="zh-CN">选择目录项显式快捷操作的视觉色调。</para>
    /// </summary>
    public enum RitsuCatalogItemActionTone
    {
        /// <summary>
        ///     <para xml:lang="en">Uses the normal neutral action style.</para>
        ///     <para xml:lang="zh-CN">使用普通的中性操作样式。</para>
        /// </summary>
        Normal,

        /// <summary>
        ///     <para xml:lang="en">Uses the destructive-action style.</para>
        ///     <para xml:lang="zh-CN">使用破坏性操作样式。</para>
        /// </summary>
        Danger,
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Describes one discoverable icon action rendered directly on a catalog item. Selecting the item remains a
    ///         separate operation.
    ///     </para>
    ///     <para xml:lang="zh-CN">描述直接呈现在目录项上的一个易发现图标操作；选择目录项仍是独立操作。</para>
    /// </summary>
    public sealed class RitsuCatalogItemAction
    {
        /// <summary>
        ///     <para xml:lang="en">Creates an icon action.</para>
        ///     <para xml:lang="zh-CN">创建图标操作。</para>
        /// </summary>
        /// <param name="icon">
        ///     <para xml:lang="en">The live icon texture. The caller retains ownership.</para>
        ///     <para xml:lang="zh-CN">仍然有效的图标纹理；调用方保留所有权。</para>
        /// </param>
        /// <param name="tooltip">
        ///     <para xml:lang="en">The non-empty accessible action description.</para>
        ///     <para xml:lang="zh-CN">非空的无障碍操作说明。</para>
        /// </param>
        /// <param name="action">
        ///     <para xml:lang="en">The synchronous action invoked on the Godot main thread.</para>
        ///     <para xml:lang="zh-CN">在 Godot 主线程同步调用的操作。</para>
        /// </param>
        /// <param name="tone">
        ///     <para xml:lang="en">The visual tone; the default is neutral.</para>
        ///     <para xml:lang="zh-CN">视觉色调；默认为中性。</para>
        /// </param>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">Thrown when <paramref name="tooltip" /> is empty or too long.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="tooltip" /> 为空或过长时抛出。</para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="icon" /> or <paramref name="action" /> is <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="icon" /> 或 <paramref name="action" /> 为 <see langword="null" /> 时抛出。
        ///     </para>
        /// </exception>
        /// <exception cref="ObjectDisposedException">
        ///     <para xml:lang="en">Thrown when <paramref name="icon" /> is no longer valid.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="icon" /> 不再有效时抛出。</para>
        /// </exception>
        public RitsuCatalogItemAction(
            Texture2D icon,
            string tooltip,
            Action action,
            RitsuCatalogItemActionTone tone = RitsuCatalogItemActionTone.Normal)
        {
            ArgumentNullException.ThrowIfNull(icon);
            ArgumentException.ThrowIfNullOrWhiteSpace(tooltip);
            ArgumentNullException.ThrowIfNull(action);
#pragma warning disable CA1513
            if (!GodotObject.IsInstanceValid(icon))
                throw new ObjectDisposedException(nameof(icon));
#pragma warning restore CA1513
            if (tooltip.Length > RitsuCatalogItem.MaximumTextLength)
                throw new ArgumentException("The action tooltip is too long.", nameof(tooltip));
            if (!Enum.IsDefined(tone))
                throw new ArgumentOutOfRangeException(nameof(tone));
            Icon = icon;
            Tooltip = tooltip;
            Action = action;
            Tone = tone;
        }

        /// <summary>
        ///     <para xml:lang="en">Icon texture rendered on the action button.</para>
        ///     <para xml:lang="zh-CN">显示在操作按钮上的图标纹理。</para>
        /// </summary>
        public Texture2D Icon { get; }

        /// <summary>
        ///     <para xml:lang="en">Accessible description shown in the action's hover tip.</para>
        ///     <para xml:lang="zh-CN">在操作的悬停提示中显示的无障碍说明。</para>
        /// </summary>
        public string Tooltip { get; }

        /// <summary>
        ///     <para xml:lang="en">Synchronous callback invoked on the Godot main thread when triggered.</para>
        ///     <para xml:lang="zh-CN">触发时在 Godot 主线程同步执行的回调。</para>
        /// </summary>
        public Action Action { get; }

        /// <summary>
        ///     <para xml:lang="en">Visual emphasis tone applied to the action button.</para>
        ///     <para xml:lang="zh-CN">应用于操作按钮的视觉强调色调。</para>
        /// </summary>
        public RitsuCatalogItemActionTone Tone { get; }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Describes one immutable item displayed by a <see cref="RitsuCatalogBrowser" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">描述由 <see cref="RitsuCatalogBrowser" /> 显示的一个不可变目录项。</para>
    /// </summary>
    public sealed class RitsuCatalogItem
    {
        /// <summary>
        ///     <para xml:lang="en">The maximum supported length of an item ID.</para>
        ///     <para xml:lang="zh-CN">目录项 ID 支持的最大长度。</para>
        /// </summary>
        public const int MaximumIdLength = 256;

        /// <summary>
        ///     <para xml:lang="en">The maximum supported length of item display text.</para>
        ///     <para xml:lang="zh-CN">目录项显示文本支持的最大长度。</para>
        /// </summary>
        public const int MaximumTextLength = 2048;

        private RitsuCatalogSearchDocument? _defaultSearchDocument;
        private RitsuSearchPreparedText? _preparedSearchText;

        /// <summary>
        ///     <para xml:lang="en">Creates an immutable catalog item.</para>
        ///     <para xml:lang="zh-CN">创建一个不可变目录项。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">A non-empty stable ID unique within the browser.</para>
        ///     <para xml:lang="zh-CN">在浏览器中唯一且非空的稳定 ID。</para>
        /// </param>
        /// <param name="title">
        ///     <para xml:lang="en">The primary display title.</para>
        ///     <para xml:lang="zh-CN">主要显示标题。</para>
        /// </param>
        /// <param name="subtitle">
        ///     <para xml:lang="en">Optional secondary display text.</para>
        ///     <para xml:lang="zh-CN">可选的次要显示文本。</para>
        /// </param>
        /// <param name="searchText">
        ///     <para xml:lang="en">Optional additional searchable text that is not rendered.</para>
        ///     <para xml:lang="zh-CN">不会显示、但可参与搜索的可选附加文本。</para>
        /// </param>
        /// <param name="icon">
        ///     <para xml:lang="en">Optional icon texture. The browser does not take ownership of the texture.</para>
        ///     <para xml:lang="zh-CN">可选图标纹理；浏览器不取得该纹理的所有权。</para>
        /// </param>
        /// <param name="badge">
        ///     <para xml:lang="en">Optional short badge displayed at the end of the row.</para>
        ///     <para xml:lang="zh-CN">显示在行尾的可选短徽标。</para>
        /// </param>
        /// <param name="iconFactory">
        ///     <para xml:lang="en">
        ///         Optional side-effect-free factory that supplies an icon when the item needs to be displayed. Do not
        ///         provide both <paramref name="icon" /> and this factory. The caller retains ownership of each returned
        ///         texture and must keep it valid while the item may be displayed.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选且无副作用的图标工厂，在需要显示该项时提供图标。不得同时提供 <paramref name="icon" /> 和此工厂；
        ///         调用方仍持有每次返回的纹理，并须在该项可能显示期间保持纹理有效。
        ///     </para>
        /// </param>
        /// <param name="tooltip">
        ///     <para xml:lang="en">
        ///         Optional complete hover text. When omitted, the browser derives a hover tip from the title,
        ///         subtitle, and ID.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的完整悬停提示文本；省略时浏览器会根据标题、副标题和 ID 生成悬停提示。</para>
        /// </param>
        /// <param name="quickAction">
        ///     <para xml:lang="en">
        ///         Optional explicit icon action rendered on the item. The browser does not treat it as item selection.
        ///     </para>
        ///     <para xml:lang="zh-CN">呈现在目录项上的可选显式图标操作；浏览器不会将其视为目录项选择。</para>
        /// </param>
        /// <param name="accentColor">
        ///     <para xml:lang="en">
        ///         Optional normalized color for the item's non-text accent marker. Text and icons should still identify
        ///         the item's meaning without relying on color alone.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         目录项非文本强调标记使用的可选标准化颜色。文字和图标仍应在不依赖颜色的情况下表达目录项含义。
        ///     </para>
        /// </param>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">Thrown when an ID or required title is invalid, or text exceeds its limit.</para>
        ///     <para xml:lang="zh-CN">ID、必需标题无效或文本超过限制时抛出。</para>
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="accentColor" /> contains a non-finite component, a component outside zero
        ///         through one, or a fully transparent alpha value.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="accentColor" /> 包含非有限分量、超出零至一范围的分量或完全透明的 Alpha 值时抛出。
        ///     </para>
        /// </exception>
        /// <exception cref="ObjectDisposedException">
        ///     <para xml:lang="en">Thrown when <paramref name="icon" /> is no longer a valid Godot object.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="icon" /> 不再是有效的 Godot 对象时抛出。</para>
        /// </exception>
        public RitsuCatalogItem(
            string id,
            string title,
            string? subtitle = null,
            string? searchText = null,
            Texture2D? icon = null,
            string? badge = null,
            Func<Texture2D?>? iconFactory = null,
            string? tooltip = null,
            RitsuCatalogItemAction? quickAction = null,
            Color? accentColor = null)
        {
            Id = ValidateRequired(id, nameof(id), MaximumIdLength);
            Title = ValidateRequired(title, nameof(title), MaximumTextLength);
            Subtitle = ValidateOptional(subtitle, nameof(subtitle));
            SearchText = ValidateOptional(searchText, nameof(searchText));
            Badge = ValidateOptional(badge, nameof(badge));
            Tooltip = ValidateOptional(tooltip, nameof(tooltip));
            QuickAction = quickAction;
            if (accentColor is { } color &&
                (!float.IsFinite(color.R) ||
                 !float.IsFinite(color.G) ||
                 !float.IsFinite(color.B) ||
                 !float.IsFinite(color.A) ||
                 color.R is < 0f or > 1f ||
                 color.G is < 0f or > 1f ||
                 color.B is < 0f or > 1f ||
                 color.A is <= 0f or > 1f))
                throw new ArgumentOutOfRangeException(nameof(accentColor));
            AccentColor = accentColor;
            if (icon != null && iconFactory != null)
                throw new ArgumentException("Provide either an icon or an icon factory, not both.",
                    nameof(iconFactory));
#pragma warning disable CA1513 // Preserve the public API's parameter-based ObjectName.
            if (icon != null && !GodotObject.IsInstanceValid(icon))
                throw new ObjectDisposedException(nameof(icon));
#pragma warning restore CA1513
            Icon = icon;
            IconFactory = iconFactory;
        }

        internal RitsuCatalogSearchDocument? SearchDocument { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Stable item ID unique within the catalog browser.</para>
        ///     <para xml:lang="zh-CN">在目录浏览器中唯一的稳定目录项 ID。</para>
        /// </summary>
        public string Id { get; }

        /// <summary>
        ///     <para xml:lang="en">Primary display title rendered for this item.</para>
        ///     <para xml:lang="zh-CN">此目录项的主要显示标题。</para>
        /// </summary>
        public string Title { get; }

        /// <summary>
        ///     <para xml:lang="en">Optional secondary display text shown beneath or beside the title.</para>
        ///     <para xml:lang="zh-CN">可选的次要显示文本。</para>
        /// </summary>
        public string? Subtitle { get; }

        /// <summary>
        ///     <para xml:lang="en">Optional additional searchable text that is not rendered.</para>
        ///     <para xml:lang="zh-CN">不会显示、但可参与搜索的可选附加文本。</para>
        /// </summary>
        public string? SearchText { get; }

        /// <summary>
        ///     <para xml:lang="en">Optional icon texture; the caller remains responsible for its lifetime.</para>
        ///     <para xml:lang="zh-CN">可选图标纹理；调用方仍负责其生命周期。</para>
        /// </summary>
        public Texture2D? Icon { get; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Optional lazy icon factory invoked synchronously on the Godot main thread; the caller retains
        ///         ownership of returned textures.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的惰性图标工厂；浏览器会在 Godot 主线程同步调用它，返回纹理仍由调用方持有。
        ///     </para>
        /// </summary>
        public Func<Texture2D?>? IconFactory { get; }

        /// <summary>
        ///     <para xml:lang="en">Optional short badge displayed at the trailing edge of the row or tile.</para>
        ///     <para xml:lang="zh-CN">显示在行尾或卡片上的可选短徽标。</para>
        /// </summary>
        public string? Badge { get; }

        /// <summary>
        ///     <para xml:lang="en">Optional complete hover-tip text overriding the browser's derived default.</para>
        ///     <para xml:lang="zh-CN">覆盖浏览器默认生成内容的可选完整悬停提示文本。</para>
        /// </summary>
        public string? Tooltip { get; }

        /// <summary>
        ///     <para xml:lang="en">Optional color applied to the browser's non-text accent marker.</para>
        ///     <para xml:lang="zh-CN">应用于浏览器非文本强调标记的可选颜色。</para>
        /// </summary>
        public Color? AccentColor { get; }

        /// <summary>
        ///     <para xml:lang="en">Optional explicit icon action rendered directly on the item.</para>
        ///     <para xml:lang="zh-CN">直接显示在目录项上的可选显式图标操作。</para>
        /// </summary>
        public RitsuCatalogItemAction? QuickAction { get; }

        internal bool Matches(string[] terms, RitsuCatalogSearchFields fields, RitsuSearchOptions options)
        {
            var document = SearchDocument ?? (_defaultSearchDocument ??= new());
            return document.Matches(this, terms, fields, options);
        }

        internal bool Matches(string[] terms)
        {
            return terms.Length == 0 || terms.All(Matches);
        }

        private bool Matches(string term)
        {
            if (Title.Contains(term, StringComparison.CurrentCultureIgnoreCase) ||
                (Subtitle?.Contains(term, StringComparison.CurrentCultureIgnoreCase) ?? false) ||
                (SearchText?.Contains(term, StringComparison.CurrentCultureIgnoreCase) ?? false) ||
                Id.Contains(term, StringComparison.OrdinalIgnoreCase))
                return true;

            var prepared = Volatile.Read(ref _preparedSearchText);
            if (prepared == null)
            {
                var created = new RitsuSearchPreparedText(
                    string.Join('\n', Title, Subtitle ?? string.Empty, SearchText ?? string.Empty, Id));
                prepared = Interlocked.CompareExchange(ref _preparedSearchText, created, null) ?? created;
            }

            return prepared.ScoreExpansion(term) >= 0;
        }

        private static string ValidateRequired(string value, string parameterName, int maximumLength)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
            if (value.Length > maximumLength)
                throw new ArgumentException($"Text cannot exceed {maximumLength} characters.", parameterName);
            return value;
        }

        private static string? ValidateOptional(string? value, string parameterName)
        {
            if (value == null)
                return null;
            if (value.Length > MaximumTextLength)
                throw new ArgumentException($"Text cannot exceed {MaximumTextLength} characters.", parameterName);
            return value;
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Describes one selectable option in a catalog filter group.
    ///     </para>
    ///     <para xml:lang="zh-CN">描述目录筛选组中的一个可选项。</para>
    /// </summary>
    public sealed class RitsuCatalogFilterOption
    {
        /// <summary>
        ///     <para xml:lang="en">Creates a filter option backed by a side-effect-free predicate.</para>
        ///     <para xml:lang="zh-CN">创建由无副作用谓词支持的筛选项。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">A non-empty stable ID unique within the filter group.</para>
        ///     <para xml:lang="zh-CN">在筛选组中唯一且非空的稳定 ID。</para>
        /// </param>
        /// <param name="label">
        ///     <para xml:lang="en">The option label shown to the user.</para>
        ///     <para xml:lang="zh-CN">向用户显示的选项标签。</para>
        /// </param>
        /// <param name="matches">
        ///     <para xml:lang="en">
        ///         A fast, side-effect-free predicate. Recoverable callback failures exclude the item and are logged.
        ///     </para>
        ///     <para xml:lang="zh-CN">快速且无副作用的谓词；可恢复的回调失败会排除该项并写入日志。</para>
        /// </param>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">Thrown when the ID or label is empty or exceeds the supported limit.</para>
        ///     <para xml:lang="zh-CN">ID 或标签为空或超过支持的限制时抛出。</para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="matches" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="matches" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public RitsuCatalogFilterOption(string id, string label, Func<RitsuCatalogItem, bool> matches)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            ArgumentException.ThrowIfNullOrWhiteSpace(label);
            ArgumentNullException.ThrowIfNull(matches);
            if (id.Length > RitsuCatalogItem.MaximumIdLength)
                throw new ArgumentException("Filter option ID is too long.", nameof(id));
            if (label.Length > RitsuCatalogItem.MaximumTextLength)
                throw new ArgumentException("Filter option label is too long.", nameof(label));
            Id = id;
            Label = label;
            Matches = matches;
        }

        /// <summary>
        ///     <para xml:lang="en">Stable option ID unique within its filter group.</para>
        ///     <para xml:lang="zh-CN">在所属筛选组内唯一的稳定选项 ID。</para>
        /// </summary>
        public string Id { get; }

        /// <summary>
        ///     <para xml:lang="en">Option label displayed to the user.</para>
        ///     <para xml:lang="zh-CN">向用户显示的选项标签。</para>
        /// </summary>
        public string Label { get; }

        /// <summary>
        ///     <para xml:lang="en">Predicate evaluated against each item to decide whether it matches this option.</para>
        ///     <para xml:lang="zh-CN">用于判定目录项是否符合此筛选项的谓词。</para>
        /// </summary>
        public Func<RitsuCatalogItem, bool> Matches { get; }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Describes one single-choice filter group. The browser automatically adds an unfiltered first option.
    ///     </para>
    ///     <para xml:lang="zh-CN">描述一个单选筛选组；浏览器会自动添加不筛选的首个选项。</para>
    /// </summary>
    public sealed class RitsuCatalogFilter
    {
        /// <summary>
        ///     <para xml:lang="en">Creates a filter group from an immutable snapshot of its options.</para>
        ///     <para xml:lang="zh-CN">根据筛选项的不可变快照创建筛选组。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">A non-empty stable ID unique within the browser.</para>
        ///     <para xml:lang="zh-CN">在浏览器中唯一且非空的稳定 ID。</para>
        /// </param>
        /// <param name="label">
        ///     <para xml:lang="en">The filter-group label.</para>
        ///     <para xml:lang="zh-CN">筛选组标签。</para>
        /// </param>
        /// <param name="allLabel">
        ///     <para xml:lang="en">The label used by the automatically supplied unfiltered option.</para>
        ///     <para xml:lang="zh-CN">自动提供的不筛选选项所使用的标签。</para>
        /// </param>
        /// <param name="options">
        ///     <para xml:lang="en">One or more options with unique IDs.</para>
        ///     <para xml:lang="zh-CN">一个或多个具有唯一 ID 的筛选项。</para>
        /// </param>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">Thrown for invalid text, no options, too many options, or duplicate option IDs.</para>
        ///     <para xml:lang="zh-CN">文本无效、没有筛选项、筛选项过多或选项 ID 重复时抛出。</para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="options" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="options" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public RitsuCatalogFilter(
            string id,
            string label,
            string allLabel,
            IReadOnlyList<RitsuCatalogFilterOption> options)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            ArgumentException.ThrowIfNullOrWhiteSpace(label);
            ArgumentException.ThrowIfNullOrWhiteSpace(allLabel);
            ArgumentNullException.ThrowIfNull(options);
            if (id.Length > RitsuCatalogItem.MaximumIdLength)
                throw new ArgumentException("Filter ID is too long.", nameof(id));
            if (label.Length > RitsuCatalogItem.MaximumTextLength)
                throw new ArgumentException("Filter label is too long.", nameof(label));
            if (allLabel.Length > RitsuCatalogItem.MaximumTextLength)
                throw new ArgumentException("Unfiltered-option label is too long.", nameof(allLabel));
            if (options.Count is <= 0 or > 64)
                throw new ArgumentException("A filter must contain between 1 and 64 options.", nameof(options));
            if (options.Any(static option => option == null))
                throw new ArgumentException("Filter options cannot contain null.", nameof(options));
            if (options.Select(static option => option.Id).Distinct(StringComparer.Ordinal).Count() != options.Count)
                throw new ArgumentException("Filter option IDs must be unique.", nameof(options));
            Id = id;
            Label = label;
            AllLabel = allLabel;
            Options = Array.AsReadOnly([.. options]);
        }

        /// <summary>
        ///     <para xml:lang="en">Stable filter-group ID unique within the browser.</para>
        ///     <para xml:lang="zh-CN">在浏览器中唯一的稳定筛选组 ID。</para>
        /// </summary>
        public string Id { get; }

        /// <summary>
        ///     <para xml:lang="en">Filter-group label displayed to the user.</para>
        ///     <para xml:lang="zh-CN">向用户显示的筛选组标签。</para>
        /// </summary>
        public string Label { get; }

        /// <summary>
        ///     <para xml:lang="en">Label shown for the automatically added unfiltered option.</para>
        ///     <para xml:lang="zh-CN">自动添加的不筛选选项所显示的标签。</para>
        /// </summary>
        public string AllLabel { get; }

        /// <summary>
        ///     <para xml:lang="en">Immutable snapshot of the selectable filter options.</para>
        ///     <para xml:lang="zh-CN">可选筛选项的不可变快照。</para>
        /// </summary>
        public IReadOnlyList<RitsuCatalogFilterOption> Options { get; }
    }

    /// <summary>
    ///     <para xml:lang="en">Configures presentation and callbacks for a <see cref="RitsuCatalogBrowser" />.</para>
    ///     <para xml:lang="zh-CN">配置 <see cref="RitsuCatalogBrowser" /> 的呈现和回调。</para>
    /// </summary>
    public sealed class RitsuCatalogBrowserOptions
    {
        /// <summary>
        ///     <para xml:lang="en">Item layout presentation; defaults to <see cref="RitsuCatalogPresentation.List" />.</para>
        ///     <para xml:lang="zh-CN">目录项布局呈现方式；默认为 <see cref="RitsuCatalogPresentation.List" />。</para>
        /// </summary>
        public RitsuCatalogPresentation Presentation { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         How selected-item details are presented. Defaults to an on-demand drawer that does not
        ///         reduce the catalog's layout width.
        ///     </para>
        ///     <para xml:lang="zh-CN">所选目录项详情的呈现方式；默认使用不会缩减目录布局宽度的按需抽屉。</para>
        /// </summary>
        public RitsuCatalogDetailPresentation DetailPresentation { get; init; } =
            RitsuCatalogDetailPresentation.Drawer;

        /// <summary>
        ///     <para xml:lang="en">Placeholder text displayed in the search field.</para>
        ///     <para xml:lang="zh-CN">搜索框中显示的占位文本。</para>
        /// </summary>
        public string SearchPlaceholder { get; init; } = "Search";

        internal string? SearchPreferenceId { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Text displayed when no item matches the active search and filters.</para>
        ///     <para xml:lang="zh-CN">没有目录项符合当前搜索与筛选条件时显示的文本。</para>
        /// </summary>
        public string EmptyText { get; init; } = "No matching items";

        /// <summary>
        ///     <para xml:lang="en">Placeholder text displayed in the detail pane before any item is selected.</para>
        ///     <para xml:lang="zh-CN">尚未选择目录项时在详情区域显示的占位文本。</para>
        /// </summary>
        public string DetailPlaceholderText { get; init; } = "Select an item to view details";

        /// <summary>
        ///     <para xml:lang="en">Fallback text displayed when an item's detail view fails to build.</para>
        ///     <para xml:lang="zh-CN">无法构建目录项详情视图时显示的回退文本。</para>
        /// </summary>
        public string DetailUnavailableText { get; init; } = "Details are unavailable for this item";

        /// <summary>
        ///     <para xml:lang="en">Minimum height of the browser control, from 240 through 1200 pixels.</para>
        ///     <para xml:lang="zh-CN">浏览器控件的最小高度，范围为 240 至 1200 像素。</para>
        /// </summary>
        public float MinimumHeight { get; init; } = 560f;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Catalog width in inline presentation, from 220 through 720 pixels. Drawer presentation instead
        ///         expands the catalog across the available space.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         常驻详情布局下的目录宽度，范围为 220 至 720 像素；抽屉详情布局会改为占用全部可用空间。
        ///     </para>
        /// </summary>
        public float CatalogWidth { get; init; } = 380f;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Minimum width of the inline detail pane or detail drawer, from 280 through 720 pixels.
        ///     </para>
        ///     <para xml:lang="zh-CN">常驻详情面板或详情抽屉的最小宽度，范围为 280 至 720 像素。</para>
        /// </summary>
        public float DetailMinimumWidth { get; init; } = 360f;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Maximum width of the detail drawer, from 320 through 960 pixels. The value must not be
        ///         smaller than <see cref="DetailMinimumWidth" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         详情抽屉的最大宽度，范围为 320 至 960 像素；该值不得小于 <see cref="DetailMinimumWidth" />。
        ///     </para>
        /// </summary>
        public float DetailMaximumWidth { get; init; } = 640f;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Preferred fraction of available width used by a detail drawer, from 0.3
        ///         through 0.75. The browser still applies the configured minimum, maximum, and catalog reservation.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         详情抽屉优先使用的可用宽度比例，范围为 0.3 至 0.75；浏览器仍会应用配置的最小值、最大值和目录预留宽度。
        ///     </para>
        /// </summary>
        public float DetailPreferredWidthFraction { get; init; } = 0.44f;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Width kept visible for the catalog beside an open drawer, from 220 through 720
        ///         pixels, whenever the workspace is large enough.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         详情抽屉展开时为其旁目录保留的可见宽度，范围为 220 至 720 像素，并在工作区足够宽时生效。
        ///     </para>
        /// </summary>
        public float MinimumVisibleCatalogWidth { get; init; } = 300f;

        /// <summary>
        ///     <para xml:lang="en">Row height of each catalog item in list presentation, from 48 through 120 pixels.</para>
        ///     <para xml:lang="zh-CN">列表呈现下每个目录项的行高，范围为 48 至 120 像素。</para>
        /// </summary>
        public float RowHeight { get; init; } = 64f;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Preferred minimum grid-tile width, from 72 through 320 pixels. The browser
        ///         derives the column count from the available viewport width.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         网格卡片的首选最小宽度，范围为 72 至 320 像素；浏览器会按可用视口宽度计算列数。
        ///     </para>
        /// </summary>
        public float GridTileMinimumWidth { get; init; } = 112f;

        /// <summary>
        ///     <para xml:lang="en">Height of each grid tile, from 72 through 240 pixels.</para>
        ///     <para xml:lang="zh-CN">网格卡片高度，范围为 72 至 240 像素。</para>
        /// </summary>
        public float GridTileHeight { get; init; } = 104f;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Optional factory building detail content for the selected item. Each returned control must
        ///         be a live, unattached node; the browser owns and frees it after replacement.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为选中目录项构建详情内容的可选工厂。每次返回的控件必须仍然有效且没有父节点；浏览器会取得所有权并在替换后释放。
        ///     </para>
        /// </summary>
        public Func<RitsuCatalogItem, Control>? DetailFactory { get; init; }

        internal void Validate()
        {
            ValidateText(SearchPlaceholder, nameof(SearchPlaceholder));
            ValidateText(EmptyText, nameof(EmptyText));
            ValidateText(DetailPlaceholderText, nameof(DetailPlaceholderText));
            ValidateText(DetailUnavailableText, nameof(DetailUnavailableText));
            if (MinimumHeight is < 240f or > 1200f || !float.IsFinite(MinimumHeight))
                throw new ArgumentOutOfRangeException(nameof(MinimumHeight));
            if (CatalogWidth is < 220f or > 720f || !float.IsFinite(CatalogWidth))
                throw new ArgumentOutOfRangeException(nameof(CatalogWidth));
            if (DetailMinimumWidth is < 280f or > 720f || !float.IsFinite(DetailMinimumWidth))
                throw new ArgumentOutOfRangeException(nameof(DetailMinimumWidth));
            if (DetailMaximumWidth is < 320f or > 960f || !float.IsFinite(DetailMaximumWidth) ||
                DetailMaximumWidth < DetailMinimumWidth)
                throw new ArgumentOutOfRangeException(nameof(DetailMaximumWidth));
            if (DetailPreferredWidthFraction is < 0.3f or > 0.75f ||
                !float.IsFinite(DetailPreferredWidthFraction))
                throw new ArgumentOutOfRangeException(nameof(DetailPreferredWidthFraction));
            if (MinimumVisibleCatalogWidth is < 220f or > 720f || !float.IsFinite(MinimumVisibleCatalogWidth))
                throw new ArgumentOutOfRangeException(nameof(MinimumVisibleCatalogWidth));
            if (RowHeight is < 48f or > 120f || !float.IsFinite(RowHeight))
                throw new ArgumentOutOfRangeException(nameof(RowHeight));
            if (!Enum.IsDefined(Presentation))
                throw new ArgumentOutOfRangeException(nameof(Presentation));
            if (!Enum.IsDefined(DetailPresentation))
                throw new ArgumentOutOfRangeException(nameof(DetailPresentation));
            if (GridTileMinimumWidth is < 72f or > 320f || !float.IsFinite(GridTileMinimumWidth))
                throw new ArgumentOutOfRangeException(nameof(GridTileMinimumWidth));
            if (GridTileHeight is < 72f or > 240f || !float.IsFinite(GridTileHeight))
                throw new ArgumentOutOfRangeException(nameof(GridTileHeight));
        }

        private static void ValidateText(string value, string parameterName)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
            if (value.Length > RitsuCatalogItem.MaximumTextLength)
                throw new ArgumentException("Text is too long.", parameterName);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Provides data for a catalog selection change.</para>
    ///     <para xml:lang="zh-CN">提供目录选择变更的数据。</para>
    /// </summary>
    public sealed class RitsuCatalogSelectionChangedEventArgs : EventArgs
    {
        internal RitsuCatalogSelectionChangedEventArgs(RitsuCatalogItem? item)
        {
            Item = item;
        }

        /// <summary>
        ///     <para xml:lang="en">Selected item, or <see langword="null" /> when the selection was cleared.</para>
        ///     <para xml:lang="zh-CN">当前选中的目录项；清除选择时为 <see langword="null" />。</para>
        /// </summary>
        public RitsuCatalogItem? Item { get; }
    }
}

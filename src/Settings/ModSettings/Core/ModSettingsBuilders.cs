using System.Reflection;
using Godot;

namespace STS2RitsuLib.Settings
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Builds a mod settings page by configuring its metadata, hierarchy, host-surface behavior, and sections.
    ///     </para>
    ///     <para xml:lang="zh-CN">用于配置元数据、页面层级、宿主上下文行为及节的模组设置页面构建器。</para>
    /// </summary>
    public sealed class ModSettingsPageBuilder
    {
        private readonly HashSet<string> _sectionIds = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<ModSettingsSection> _sections = [];
        private bool _hideDescription;

        private ModSettingsMenuCapabilities _menuCapabilities = ModSettingsMenuCapabilities.All;

        private int? _modSidebarOrder;
        private Func<bool>? _pageEnabledWhen;
        private ModSettingsHostSurface _pageReadOnlyOnHostSurfaces = ModSettingsHostSurface.None;
        private ModSettingsHostSurface _pageVisibleOnHostSurfaces = ModSettingsHostSurface.All;
        private Func<bool>? _pageVisibleWhen;
        private bool _sidebarVisibleOnlyWhenActive;
        private bool _useSourceAssemblyManifest = true;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Initializes a builder for <paramref name="modId" />. A <see langword="null" /> or whitespace
        ///         <paramref name="pageId" /> defaults to the mod ID.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <paramref name="modId" /> 初始化构建器；<paramref name="pageId" /> 为 <see langword="null" />
        ///         或空白时默认使用模组 ID。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">The ID of the mod that owns this settings page.</para>
        ///     <para xml:lang="zh-CN">拥有此设置页面的模组 ID。</para>
        /// </param>
        /// <param name="pageId">
        ///     <para xml:lang="en">
        ///         The optional stable page ID; defaults to <paramref name="modId" /> when <see langword="null" /> or
        ///         whitespace.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的稳定页面 ID；为 <see langword="null" /> 或空白时默认使用 <paramref name="modId" />。
        ///     </para>
        /// </param>
        public ModSettingsPageBuilder(string modId, string? pageId = null)
            : this(modId, pageId, null)
        {
        }

        internal ModSettingsPageBuilder(string modId, string? pageId, Assembly? sourceAssembly)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ModId = modId;
            PageId = string.IsNullOrWhiteSpace(pageId) ? modId : pageId;
            SourceAssembly = sourceAssembly;
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the owning mod ID.</para>
        ///     <para xml:lang="zh-CN">获取所属模组 ID。</para>
        /// </summary>
        public string ModId { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the stable page ID used for navigation and page-level clipboard snapshots.</para>
        ///     <para xml:lang="zh-CN">获取用于导航及页面级剪贴板快照的稳定页面 ID。</para>
        /// </summary>
        public string PageId { get; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the assembly that registered the page, if known. It can be used to locate the owning
        ///         <c>ModManager</c> manifest for sidebar presentation.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取注册此页面的程序集（如已知）；该程序集可用于查找所属 <c>ModManager</c> 清单并生成侧边栏展示信息。
        ///     </para>
        /// </summary>
        public Assembly? SourceAssembly { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the optional ID of the page under which this page is nested.</para>
        ///     <para xml:lang="zh-CN">获取此页面所隶属父页面的可选 ID。</para>
        /// </summary>
        public string? ParentPageId { get; private set; }

        /// <summary>
        ///     <para xml:lang="en">Gets the optional localized page title displayed in navigation and headers.</para>
        ///     <para xml:lang="zh-CN">获取在导航及标题区域显示的可选本地化页面标题。</para>
        /// </summary>
        public ModSettingsText? Title { get; private set; }

        /// <summary>
        ///     <para xml:lang="en">Gets the optional localized page description.</para>
        ///     <para xml:lang="zh-CN">获取可选的本地化页面说明。</para>
        /// </summary>
        public ModSettingsText? Description { get; private set; }

        /// <summary>
        ///     <para xml:lang="en">Gets the optional mod display name used by the settings sidebar.</para>
        ///     <para xml:lang="zh-CN">获取设置侧边栏使用的可选模组显示名称。</para>
        /// </summary>
        public ModSettingsText? ModDisplayName { get; private set; }

        /// <summary>
        ///     <para xml:lang="en">Gets the sort order among sibling pages; lower values appear first.</para>
        ///     <para xml:lang="zh-CN">获取同级页面之间的排序值；数值较小的页面排在前面。</para>
        /// </summary>
        public int SortOrder { get; private set; }

        /// <summary>
        ///     <para xml:lang="en">Nests the page under <paramref name="parentPageId" /> in the settings hierarchy.</para>
        ///     <para xml:lang="zh-CN">在设置页面层级中将此页面置于 <paramref name="parentPageId" /> 之下。</para>
        /// </summary>
        /// <param name="parentPageId">
        ///     <para xml:lang="en">The stable ID of the parent page.</para>
        ///     <para xml:lang="zh-CN">父页面的稳定 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsPageBuilder AsChildOf(string parentPageId)
        {
            ParentPageId = parentPageId;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Sets the localized page title.</para>
        ///     <para xml:lang="zh-CN">设置本地化页面标题。</para>
        /// </summary>
        /// <param name="title">
        ///     <para xml:lang="en">The localized title displayed in navigation and page headers.</para>
        ///     <para xml:lang="zh-CN">显示在导航与页面标题栏中的本地化标题。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsPageBuilder WithTitle(ModSettingsText title)
        {
            Title = title;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Sets the localized page description.</para>
        ///     <para xml:lang="zh-CN">设置本地化页面说明。</para>
        /// </summary>
        /// <param name="description">
        ///     <para xml:lang="en">The localized description displayed in the page header.</para>
        ///     <para xml:lang="zh-CN">显示在页面标题区域的本地化说明。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsPageBuilder WithDescription(ModSettingsText description)
        {
            Description = description;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Controls whether the page header omits its description and the manifest-description fallback.
        ///     </para>
        ///     <para xml:lang="zh-CN">控制页面标题区域是否隐藏说明并禁用清单说明回退。</para>
        /// </summary>
        /// <param name="hidden">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to hide the page description and manifest fallback; <see langword="false" /> to
        ///         display them normally.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时隐藏页面说明与清单回退说明；为 <see langword="false" /> 时正常显示。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsPageBuilder WithDescriptionHidden(bool hidden = true)
        {
            _hideDescription = hidden;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Sets the mod display name that <see cref="Build" /> registers with
        ///         <see cref="ModSettingsRegistry" /> for the sidebar.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         设置模组显示名称；<see cref="Build" /> 会将其注册到 <see cref="ModSettingsRegistry" /> 供侧边栏使用。
        ///     </para>
        /// </summary>
        /// <param name="displayName">
        ///     <para xml:lang="en">The localized mod display name shown in the sidebar.</para>
        ///     <para xml:lang="zh-CN">显示在侧边栏中的本地化模组名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsPageBuilder WithModDisplayName(ModSettingsText displayName)
        {
            ModDisplayName = displayName;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Sets the sort order of this page among sibling pages; lower values appear first.
        ///     </para>
        ///     <para xml:lang="zh-CN">设置此页面在同级页面中的排序值；数值较小的页面排在前面。</para>
        /// </summary>
        /// <param name="sortOrder">
        ///     <para xml:lang="en">The sibling sort order; lower values appear earlier.</para>
        ///     <para xml:lang="zh-CN">同级排序值；数值越小越靠前。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsPageBuilder WithSortOrder(int sortOrder)
        {
            SortOrder = sortOrder;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Sets the mod-group sidebar order that <see cref="Build" /> registers for <see cref="ModId" />.
        ///         Repeated registrations for the same mod must use the same value.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         设置 <see cref="Build" /> 为 <see cref="ModId" /> 注册的模组分组侧边栏排序值；同一模组的重复注册必须使用相同值。
        ///     </para>
        /// </summary>
        /// <param name="order">
        ///     <para xml:lang="en">The sidebar sort order for the owning mod group; lower values appear earlier.</para>
        ///     <para xml:lang="zh-CN">所属模组分组的侧边栏排序值；数值越小越靠前。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsPageBuilder WithModSidebarOrder(int order)
        {
            _modSidebarOrder = order;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Sets a predicate that is re-evaluated on settings UI refresh. Returning <see langword="false" /> hides
        ///         the page from both the sidebar and main content.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         设置在设置界面刷新时重新求值的谓词；返回 <see langword="false" /> 时，在侧边栏及主内容中隐藏此页面。
        ///     </para>
        /// </summary>
        /// <param name="predicate">
        ///     <para xml:lang="en">The visibility predicate evaluated when refreshing the settings UI.</para>
        ///     <para xml:lang="zh-CN">设置界面刷新时求值的可见性谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsPageBuilder WithVisibleWhen(Func<bool> predicate)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            _pageVisibleWhen = predicate;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Sets a predicate whose <see langword="false" /> result dims the page and disables interaction.
        ///     </para>
        ///     <para xml:lang="zh-CN">设置启用状态谓词；返回 <see langword="false" /> 时页面会变暗且不可交互。</para>
        /// </summary>
        /// <param name="predicate">
        ///     <para xml:lang="en">The enabled-state predicate evaluated when refreshing the settings UI.</para>
        ///     <para xml:lang="zh-CN">设置界面刷新时求值的启用状态谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsPageBuilder WithEnabledWhen(Func<bool> predicate)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            _pageEnabledWhen = predicate;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Sets the host surfaces on which the page is visible. Pages are visible on all surfaces by default.
        ///     </para>
        ///     <para xml:lang="zh-CN">设置此页面可见的宿主上下文；默认在所有宿主上下文中可见。</para>
        /// </summary>
        /// <param name="surfaces">
        ///     <para xml:lang="en">The bitmask of host surfaces on which the page is visible.</para>
        ///     <para xml:lang="zh-CN">指示此页面在哪些宿主上下文中可见的位掩码。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsPageBuilder WithVisibleOnHostSurfaces(ModSettingsHostSurface surfaces)
        {
            _pageVisibleOnHostSurfaces = surfaces;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Makes the sidebar item visible only while this page or one of its descendants is active.
        ///     </para>
        ///     <para xml:lang="zh-CN">使侧边栏条目仅在此页面或其后代页面处于活动状态时可见。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsPageBuilder WithSidebarVisibleOnlyWhenActive()
        {
            _sidebarVisibleOnlyWhenActive = true;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Controls whether the sidebar may use <see cref="SourceAssembly" /> to locate the <c>ModManager</c>
        ///         manifest for this page's mod group. Lookup is enabled by default.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         控制侧边栏是否可以通过 <see cref="SourceAssembly" /> 查找此页面所属模组分组的 <c>ModManager</c>
        ///         清单；默认启用。
        ///     </para>
        /// </summary>
        /// <param name="enabled">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to allow source-assembly manifest lookup; <see langword="false" /> to disable
        ///         it.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时允许通过来源程序集查找清单；为 <see langword="false" /> 时禁用。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsPageBuilder WithSourceAssemblyManifestLookup(bool enabled = true)
        {
            _useSourceAssemblyManifest = enabled;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Disables sidebar manifest lookup through this page's source assembly.</para>
        ///     <para xml:lang="zh-CN">禁用通过此页面来源程序集进行的侧边栏清单查找。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsPageBuilder WithoutSourceAssemblyManifestLookup()
        {
            return WithSourceAssemblyManifestLookup(false);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Sets the host surfaces on which the page's value controls are read-only. This mask is combined with
        ///         each section's read-only mask.
        ///     </para>
        ///     <para xml:lang="zh-CN">设置此页面数值控件处于只读状态的宿主上下文；该掩码会与各节的只读掩码合并。</para>
        /// </summary>
        /// <param name="surfaces">
        ///     <para xml:lang="en">The bitmask of host surfaces on which value controls are read-only.</para>
        ///     <para xml:lang="zh-CN">指示数值控件在哪些宿主上下文中处于只读状态的位掩码。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsPageBuilder WithReadOnlyOnHostSurfaces(ModSettingsHostSurface surfaces)
        {
            _pageReadOnlyOnHostSurfaces = surfaces;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Sets the context-menu actions exposed for the page itself.</para>
        ///     <para xml:lang="zh-CN">设置页面自身上下文菜单公开的操作。</para>
        /// </summary>
        /// <param name="capabilities">
        ///     <para xml:lang="en">The bitmask of context-menu capabilities exposed for the page.</para>
        ///     <para xml:lang="zh-CN">指示页面公开哪些上下文菜单能力的位掩码。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsPageBuilder WithMenuCapabilities(ModSettingsMenuCapabilities capabilities)
        {
            _menuCapabilities = capabilities;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Configures and adds a section. <paramref name="id" /> must be unique within this page,
        ///         case-insensitively.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         配置并添加节；<paramref name="id" /> 在此页面内必须不区分大小写地保持唯一。
        ///     </para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The unique, case-insensitive section ID within this page.</para>
        ///     <para xml:lang="zh-CN">在此页面内不区分大小写唯一的节 ID。</para>
        /// </param>
        /// <param name="configure">
        ///     <para xml:lang="en">The callback that configures the section's metadata and entries.</para>
        ///     <para xml:lang="zh-CN">用于配置节元数据与条目的回调。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsPageBuilder AddSection(string id, Action<ModSettingsSectionBuilder> configure)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            ArgumentNullException.ThrowIfNull(configure);

            if (!_sectionIds.Add(id))
                throw new InvalidOperationException($"Duplicate settings section id '{id}' for mod '{ModId}'.");

            var builder = new ModSettingsSectionBuilder(id);
            configure(builder);
            _sections.Add(builder.Build());
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Materializes the page and performs pending mod-display and sidebar-order registrations. At least one
        ///         section must have been added.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         生成页面并执行待处理的模组显示名称及侧边栏排序注册；必须已添加至少一个节。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">The built settings page.</para>
        ///     <para xml:lang="zh-CN">构建完成的设置页面。</para>
        /// </returns>
        public ModSettingsPage Build()
        {
            if (_sections.Count == 0)
                throw new InvalidOperationException($"Settings page '{PageId}' for mod '{ModId}' has no sections.");

            if (ModDisplayName != null)
                ModSettingsRegistry.RegisterModDisplayName(ModId, ModDisplayName);

            if (_modSidebarOrder is { } modOrder)
                ModSettingsRegistry.RegisterModSidebarOrder(ModId, modOrder);

            return new(
                ModId,
                PageId,
                ParentPageId,
                Title,
                Description,
                SortOrder,
                [.. _sections],
                _pageVisibleWhen,
                _pageEnabledWhen,
                _menuCapabilities,
                _pageVisibleOnHostSurfaces,
                _pageReadOnlyOnHostSurfaces,
                _sidebarVisibleOnlyWhenActive,
                _hideDescription,
                SourceAssembly,
                _useSourceAssemblyManifest
            );
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Builds a settings section by configuring its display, availability, host-surface behavior, and typed
    ///         entries.
    ///     </para>
    ///     <para xml:lang="zh-CN">用于配置显示内容、可用状态、宿主上下文行为及类型化条目的设置节构建器。</para>
    /// </summary>
    public sealed class ModSettingsSectionBuilder
    {
        private readonly List<ModSettingsEntryDefinition> _entries = [];
        private readonly Dictionary<string, Func<bool>> _entryEnabledWhen = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _entryIds = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Func<bool>> _entryVisibleWhen = new(StringComparer.OrdinalIgnoreCase);

        private ModSettingsMenuCapabilities _menuCapabilities = ModSettingsMenuCapabilities.All;

        private Func<bool>? _sectionEnabledWhen;

        private ModSettingsHostSurface _sectionReadOnlyOnHostSurfaces = ModSettingsHostSurface.None;
        private ModSettingsHostSurface _sectionVisibleOnHostSurfaces = ModSettingsHostSurface.All;

        private Func<bool>? _sectionVisibleWhen;

        internal ModSettingsSectionBuilder(string id)
        {
            Id = id;
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the stable section ID within its page.</para>
        ///     <para xml:lang="zh-CN">获取节在所属页面内的稳定 ID。</para>
        /// </summary>
        public string Id { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the optional localized section title.</para>
        ///     <para xml:lang="zh-CN">获取可选的本地化节标题。</para>
        /// </summary>
        public ModSettingsText? Title { get; private set; }

        /// <summary>
        ///     <para xml:lang="en">Gets the optional localized description displayed below the title.</para>
        ///     <para xml:lang="zh-CN">获取标题下方显示的可选本地化说明。</para>
        /// </summary>
        public ModSettingsText? Description { get; private set; }

        /// <summary>
        ///     <para xml:lang="en">Gets whether the section can be collapsed.</para>
        ///     <para xml:lang="zh-CN">获取此节是否可以折叠。</para>
        /// </summary>
        public bool IsCollapsible { get; private set; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets whether the section initially starts collapsed when <see cref="IsCollapsible" /> is enabled.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取启用 <see cref="IsCollapsible" /> 时此节是否初始折叠。</para>
        /// </summary>
        public bool StartCollapsed { get; private set; }

        /// <summary>
        ///     <para xml:lang="en">Sets the localized section title.</para>
        ///     <para xml:lang="zh-CN">设置本地化节标题。</para>
        /// </summary>
        /// <param name="title">
        ///     <para xml:lang="en">The localized title displayed in the section header.</para>
        ///     <para xml:lang="zh-CN">显示在节标题栏中的本地化标题。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder WithTitle(ModSettingsText title)
        {
            Title = title;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Sets the localized section description.</para>
        ///     <para xml:lang="zh-CN">设置本地化节说明。</para>
        /// </summary>
        /// <param name="description">
        ///     <para xml:lang="en">The localized description displayed below the section title.</para>
        ///     <para xml:lang="zh-CN">显示在节标题下方的本地化说明。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder WithDescription(ModSettingsText description)
        {
            Description = description;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Makes the section collapsible and optionally starts it collapsed.</para>
        ///     <para xml:lang="zh-CN">使此节可折叠，并可选择让其初始处于折叠状态。</para>
        /// </summary>
        /// <param name="startCollapsed">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to collapse the section initially; <see langword="false" /> to start expanded.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时默认折叠此节；为 <see langword="false" /> 时默认展开。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder Collapsible(bool startCollapsed = false)
        {
            IsCollapsible = true;
            StartCollapsed = startCollapsed;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Sets a predicate whose <see langword="false" /> result hides the section and its sidebar shortcut.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         设置可见性谓词；返回 <see langword="false" /> 时隐藏此节及其侧边栏快捷入口。
        ///     </para>
        /// </summary>
        /// <param name="predicate">
        ///     <para xml:lang="en">The visibility predicate evaluated when refreshing the settings UI.</para>
        ///     <para xml:lang="zh-CN">设置界面刷新时求值的可见性谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder WithVisibleWhen(Func<bool> predicate)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            _sectionVisibleWhen = predicate;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Sets a predicate whose <see langword="false" /> result dims the section and disables interaction.
        ///     </para>
        ///     <para xml:lang="zh-CN">设置启用状态谓词；返回 <see langword="false" /> 时此节会变暗且不可交互。</para>
        /// </summary>
        /// <param name="predicate">
        ///     <para xml:lang="en">The enabled-state predicate evaluated when refreshing the settings UI.</para>
        ///     <para xml:lang="zh-CN">设置界面刷新时求值的启用状态谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder WithEnabledWhen(Func<bool> predicate)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            _sectionEnabledWhen = predicate;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Sets the host surfaces on which the section is visible. Sections are visible on all surfaces by
        ///         default.
        ///     </para>
        ///     <para xml:lang="zh-CN">设置此节可见的宿主上下文；默认在所有宿主上下文中可见。</para>
        /// </summary>
        /// <param name="surfaces">
        ///     <para xml:lang="en">The bitmask of host surfaces on which the section is visible.</para>
        ///     <para xml:lang="zh-CN">指示此节在哪些宿主上下文中可见的位掩码。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder WithVisibleOnHostSurfaces(ModSettingsHostSurface surfaces)
        {
            _sectionVisibleOnHostSurfaces = surfaces;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Sets the host surfaces on which this section's value controls are read-only. This mask is combined
        ///         with the owning page's mask.
        ///     </para>
        ///     <para xml:lang="zh-CN">设置此节数值控件处于只读状态的宿主上下文；该掩码会与所属页面的掩码合并。</para>
        /// </summary>
        /// <param name="surfaces">
        ///     <para xml:lang="en">The bitmask of host surfaces on which value controls are read-only.</para>
        ///     <para xml:lang="zh-CN">指示数值控件在哪些宿主上下文中处于只读状态的位掩码。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder WithReadOnlyOnHostSurfaces(ModSettingsHostSurface surfaces)
        {
            _sectionReadOnlyOnHostSurfaces = surfaces;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Sets the context-menu actions exposed for the section itself.</para>
        ///     <para xml:lang="zh-CN">设置节自身上下文菜单公开的操作。</para>
        /// </summary>
        /// <param name="capabilities">
        ///     <para xml:lang="en">The bitmask of context-menu capabilities exposed for the section.</para>
        ///     <para xml:lang="zh-CN">指示此节公开哪些上下文菜单能力的位掩码。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder WithMenuCapabilities(ModSettingsMenuCapabilities capabilities)
        {
            _menuCapabilities = capabilities;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Adds a non-interactive heading row.</para>
        ///     <para xml:lang="zh-CN">添加不带交互控件的标题行。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The unique, case-insensitive entry ID within this section.</para>
        ///     <para xml:lang="zh-CN">在此节内不区分大小写唯一的条目 ID。</para>
        /// </param>
        /// <param name="label">
        ///     <para xml:lang="en">The heading text.</para>
        ///     <para xml:lang="zh-CN">标题文本。</para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">The optional secondary description displayed below the heading.</para>
        ///     <para xml:lang="zh-CN">显示在标题下方的可选次级说明。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder AddHeader(
            string id,
            ModSettingsText label,
            ModSettingsText? description = null)
        {
            AddEntry(id, new HeaderModSettingsEntryDefinition(id, label, description));
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds a read-only rich-text paragraph with an optional maximum body height for scrolling.
        ///     </para>
        ///     <para xml:lang="zh-CN">添加只读富文本段落，并可指定启用滚动的正文最大高度。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The unique, case-insensitive entry ID within this section.</para>
        ///     <para xml:lang="zh-CN">在此节内不区分大小写唯一的条目 ID。</para>
        /// </param>
        /// <param name="text">
        ///     <para xml:lang="en">The rich-text body content of the paragraph.</para>
        ///     <para xml:lang="zh-CN">段落的富文本正文内容。</para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">The optional secondary description.</para>
        ///     <para xml:lang="zh-CN">可选的次级说明。</para>
        /// </param>
        /// <param name="maxBodyHeight">
        ///     <para xml:lang="en">
        ///         The optional maximum body height in pixels before vertical scrolling is enabled; unlimited when
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         启用垂直滚动前的可选正文最大高度（像素）；为 <see langword="null" /> 时不限制高度。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder AddParagraph(
            string id,
            ModSettingsText text,
            ModSettingsText? description = null,
            float? maxBodyHeight = null)
        {
            AddEntry(id, new ParagraphModSettingsEntryDefinition(id, text, description, maxBodyHeight));
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Adds a read-only information card with a title, optional subtitle, and rich-text body.</para>
        ///     <para xml:lang="zh-CN">添加包含标题、可选副标题及富文本正文的只读信息卡。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The unique, case-insensitive entry ID within this section.</para>
        ///     <para xml:lang="zh-CN">在此节内不区分大小写唯一的条目 ID。</para>
        /// </param>
        /// <param name="label">
        ///     <para xml:lang="en">The card title.</para>
        ///     <para xml:lang="zh-CN">信息卡标题。</para>
        /// </param>
        /// <param name="body">
        ///     <para xml:lang="en">The rich-text body displayed inside the card.</para>
        ///     <para xml:lang="zh-CN">显示在信息卡内部的富文本正文。</para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">The optional subtitle displayed beneath the card title.</para>
        ///     <para xml:lang="zh-CN">显示在信息卡标题下方的可选副标题。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder AddInfoCard(
            string id,
            ModSettingsText label,
            ModSettingsText body,
            ModSettingsText? description = null)
        {
            AddEntry(id, new InfoCardModSettingsEntryDefinition(id, label, body, description));
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds a read-only runtime hotkey summary with descriptive text on the left and binding labels on the
        ///         right.
        ///     </para>
        ///     <para xml:lang="zh-CN">添加只读的运行时热键摘要，左侧显示说明文本，右侧显示绑定标签。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The unique, case-insensitive entry ID within this section.</para>
        ///     <para xml:lang="zh-CN">在此节内不区分大小写唯一的条目 ID。</para>
        /// </param>
        /// <param name="label">
        ///     <para xml:lang="en">The summary row title.</para>
        ///     <para xml:lang="zh-CN">摘要行标题。</para>
        /// </param>
        /// <param name="body">
        ///     <para xml:lang="en">The descriptive text displayed on the left side of the row.</para>
        ///     <para xml:lang="zh-CN">显示在行左侧的说明文本。</para>
        /// </param>
        /// <param name="bindings">
        ///     <para xml:lang="en">The formatted binding labels displayed on the right side of the row.</para>
        ///     <para xml:lang="zh-CN">显示在行右侧的格式化绑定标签列表。</para>
        /// </param>
        /// <param name="idSuffix">
        ///     <para xml:lang="en">The optional trailing identifier text displayed alongside the label.</para>
        ///     <para xml:lang="zh-CN">显示在标题旁边的可选标识后缀文本。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder AddRuntimeHotkeySummary(
            string id,
            ModSettingsText label,
            ModSettingsText body,
            IReadOnlyList<ModSettingsText> bindings,
            ModSettingsText? idSuffix = null)
        {
            AddEntry(id, new RuntimeHotkeySummaryModSettingsEntryDefinition(id, label, body, bindings, idSuffix));
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Adds an image preview resolved from <paramref name="textureProvider" /> when created.</para>
        ///     <para xml:lang="zh-CN">添加创建时通过 <paramref name="textureProvider" /> 解析的图像预览。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The unique, case-insensitive entry ID within this section.</para>
        ///     <para xml:lang="zh-CN">在此节内不区分大小写唯一的条目 ID。</para>
        /// </param>
        /// <param name="label">
        ///     <para xml:lang="en">The visible row label.</para>
        ///     <para xml:lang="zh-CN">可见的行标签。</para>
        /// </param>
        /// <param name="textureProvider">
        ///     <para xml:lang="en">The provider invoked when creating the row to resolve the preview texture.</para>
        ///     <para xml:lang="zh-CN">创建行时调用、用于解析预览纹理的提供器。</para>
        /// </param>
        /// <param name="previewHeight">
        ///     <para xml:lang="en">The target preview height in pixels; must be finite and greater than zero.</para>
        ///     <para xml:lang="zh-CN">目标预览高度（像素）；必须为有限正数。</para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">The optional secondary description.</para>
        ///     <para xml:lang="zh-CN">可选的次级说明。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder AddImage(
            string id,
            ModSettingsText label,
            Func<Texture2D?> textureProvider,
            float previewHeight = 160f,
            ModSettingsText? description = null)
        {
            ArgumentNullException.ThrowIfNull(textureProvider);
            if (!float.IsFinite(previewHeight) || previewHeight <= 0f)
                throw new ArgumentOutOfRangeException(nameof(previewHeight),
                    "Image previewHeight must be finite and > 0.");

            AddEntry(id, new ImageModSettingsEntryDefinition(id, label, textureProvider, previewHeight, description));
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds an editable list backed by <paramref name="binding" />, using
        ///         <paramref name="itemEditorFactory" /> for each item when provided.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         添加由 <paramref name="binding" /> 支持的可编辑列表；提供 <paramref name="itemEditorFactory" />
        ///         时使用该工厂创建各列表项编辑器。
        ///     </para>
        /// </summary>
        /// <typeparam name="TItem">
        ///     <para xml:lang="en">The list item type.</para>
        ///     <para xml:lang="zh-CN">列表项类型。</para>
        /// </typeparam>
        /// <param name="id">
        ///     <para xml:lang="en">The unique, case-insensitive entry ID within this section.</para>
        ///     <para xml:lang="zh-CN">在此节内不区分大小写唯一的条目 ID。</para>
        /// </param>
        /// <param name="label">
        ///     <para xml:lang="en">The visible row label.</para>
        ///     <para xml:lang="zh-CN">可见的行标签。</para>
        /// </param>
        /// <param name="binding">
        ///     <para xml:lang="en">The binding that stores the editable list.</para>
        ///     <para xml:lang="zh-CN">存储可编辑列表的绑定。</para>
        /// </param>
        /// <param name="createItem">
        ///     <para xml:lang="en">The factory invoked to create a new item when the add button is clicked.</para>
        ///     <para xml:lang="zh-CN">点击添加按钮时调用、用于创建新列表项的工厂委托。</para>
        /// </param>
        /// <param name="itemLabel">
        ///     <para xml:lang="en">The delegate that produces the display label for each item.</para>
        ///     <para xml:lang="zh-CN">为每个列表项生成显示标签的委托。</para>
        /// </param>
        /// <param name="itemDescription">
        ///     <para xml:lang="en">The optional delegate that produces a secondary description for each item.</para>
        ///     <para xml:lang="zh-CN">为每个列表项生成次级说明的可选委托。</para>
        /// </param>
        /// <param name="itemEditorFactory">
        ///     <para xml:lang="en">
        ///         The optional factory that builds an inline editor control for each item.
        ///     </para>
        ///     <para xml:lang="zh-CN">为每个列表项构建内联编辑器控件的可选工厂委托。</para>
        /// </param>
        /// <param name="itemDataAdapter">
        ///     <para xml:lang="en">
        ///         The optional structured value adapter used for item cloning and clipboard operations.
        ///     </para>
        ///     <para xml:lang="zh-CN">用于列表项克隆与剪贴板操作的可选结构化值适配器。</para>
        /// </param>
        /// <param name="addButtonText">
        ///     <para xml:lang="en">
        ///         The optional label for the add-item button; uses the localized default when <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         添加项按钮的可选标签；为 <see langword="null" /> 时使用内置本地化默认文本。
        ///     </para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">The optional secondary description for the list row.</para>
        ///     <para xml:lang="zh-CN">列表行的可选次级说明。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder AddList<TItem>(
            string id,
            ModSettingsText label,
            IModSettingsValueBinding<List<TItem>> binding,
            Func<TItem> createItem,
            Func<TItem, ModSettingsText> itemLabel,
            Func<TItem, ModSettingsText?>? itemDescription = null,
            Func<ModSettingsListItemContext<TItem>, Control>? itemEditorFactory = null,
            IStructuredModSettingsValueAdapter<TItem>? itemDataAdapter = null,
            ModSettingsText? addButtonText = null,
            ModSettingsText? description = null)
        {
            return AddList(
                id,
                label,
                binding,
                createItem,
                itemLabel,
                itemDescription,
                itemEditorFactory,
                itemDataAdapter,
                addButtonText,
                description,
                false,
                false,
                null);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds an editable list backed by <paramref name="binding" />, with optional collapsible item cards and
        ///         compact controls in each item header.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         添加由 <paramref name="binding" /> 支持的可编辑列表，并可启用可折叠列表项卡片及标题栏紧凑控件。
        ///     </para>
        /// </summary>
        /// <typeparam name="TItem">
        ///     <para xml:lang="en">The list item type.</para>
        ///     <para xml:lang="zh-CN">列表项类型。</para>
        /// </typeparam>
        /// <param name="id">
        ///     <para xml:lang="en">The unique, case-insensitive entry ID within this section.</para>
        ///     <para xml:lang="zh-CN">在此节内不区分大小写唯一的条目 ID。</para>
        /// </param>
        /// <param name="label">
        ///     <para xml:lang="en">The visible row label.</para>
        ///     <para xml:lang="zh-CN">可见的行标签。</para>
        /// </param>
        /// <param name="binding">
        ///     <para xml:lang="en">The binding that stores the editable list.</para>
        ///     <para xml:lang="zh-CN">存储可编辑列表的绑定。</para>
        /// </param>
        /// <param name="createItem">
        ///     <para xml:lang="en">The factory invoked to create a new item when the add button is clicked.</para>
        ///     <para xml:lang="zh-CN">点击添加按钮时调用、用于创建新列表项的工厂委托。</para>
        /// </param>
        /// <param name="itemLabel">
        ///     <para xml:lang="en">The delegate that produces the display label for each item.</para>
        ///     <para xml:lang="zh-CN">为每个列表项生成显示标签的委托。</para>
        /// </param>
        /// <param name="itemDescription">
        ///     <para xml:lang="en">The optional delegate that produces a secondary description for each item.</para>
        ///     <para xml:lang="zh-CN">为每个列表项生成次级说明的可选委托。</para>
        /// </param>
        /// <param name="itemEditorFactory">
        ///     <para xml:lang="en">
        ///         The optional factory that builds an inline editor control for each item.
        ///     </para>
        ///     <para xml:lang="zh-CN">为每个列表项构建内联编辑器控件的可选工厂委托。</para>
        /// </param>
        /// <param name="itemDataAdapter">
        ///     <para xml:lang="en">
        ///         The optional structured value adapter used for item cloning and clipboard operations.
        ///     </para>
        ///     <para xml:lang="zh-CN">用于列表项克隆与剪贴板操作的可选结构化值适配器。</para>
        /// </param>
        /// <param name="addButtonText">
        ///     <para xml:lang="en">
        ///         The optional label for the add-item button; uses the localized default when <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         添加项按钮的可选标签；为 <see langword="null" /> 时使用内置本地化默认文本。
        ///     </para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">The optional secondary description for the list row.</para>
        ///     <para xml:lang="zh-CN">列表行的可选次级说明。</para>
        /// </param>
        /// <param name="collapsibleItems">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to allow individual item cards to collapse; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时允许单个列表项卡片折叠；否则为 <see langword="false" />。
        ///     </para>
        /// </param>
        /// <param name="startItemsCollapsed">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to start collapsible item cards collapsed; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时让可折叠列表项卡片默认折叠；否则为 <see langword="false" />。
        ///     </para>
        /// </param>
        /// <param name="itemHeaderAccessoryFactory">
        ///     <para xml:lang="en">
        ///         The optional factory that creates a compact accessory control displayed inside each item header.
        ///     </para>
        ///     <para xml:lang="zh-CN">在每个列表项标题栏内创建紧凑附加控件的可选工厂委托。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder AddList<TItem>(
            string id,
            ModSettingsText label,
            IModSettingsValueBinding<List<TItem>> binding,
            Func<TItem> createItem,
            Func<TItem, ModSettingsText> itemLabel,
            Func<TItem, ModSettingsText?>? itemDescription,
            Func<ModSettingsListItemContext<TItem>, Control>? itemEditorFactory,
            IStructuredModSettingsValueAdapter<TItem>? itemDataAdapter,
            ModSettingsText? addButtonText,
            ModSettingsText? description,
            bool collapsibleItems,
            bool startItemsCollapsed,
            Func<ModSettingsListItemContext<TItem>, Control?>? itemHeaderAccessoryFactory)
        {
            ArgumentNullException.ThrowIfNull(createItem);
            ArgumentNullException.ThrowIfNull(itemLabel);
            AddEntry(id, new ListModSettingsEntryDefinition<TItem>(
                id,
                label,
                binding,
                createItem,
                itemLabel,
                itemDescription,
                itemEditorFactory,
                itemDataAdapter,
                addButtonText ?? ModSettingsLocalization.Text("button.add", "Add"),
                description,
                collapsibleItems,
                startItemsCollapsed,
                itemHeaderAccessoryFactory));
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Adds a boolean toggle.</para>
        ///     <para xml:lang="zh-CN">添加布尔开关。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The unique, case-insensitive entry ID within this section.</para>
        ///     <para xml:lang="zh-CN">在此节内不区分大小写唯一的条目 ID。</para>
        /// </param>
        /// <param name="label">
        ///     <para xml:lang="en">The visible row label.</para>
        ///     <para xml:lang="zh-CN">可见的行标签。</para>
        /// </param>
        /// <param name="binding">
        ///     <para xml:lang="en">The binding that stores the boolean value.</para>
        ///     <para xml:lang="zh-CN">存储布尔值的绑定。</para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">The optional secondary description.</para>
        ///     <para xml:lang="zh-CN">可选的次级说明。</para>
        /// </param>
        /// <param name="visibleWhen">
        ///     <para xml:lang="en">
        ///         An optional visibility predicate re-evaluated on settings UI refresh; always visible when
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在设置界面刷新时重新求值的可选可见性谓词；为 <see langword="null" /> 时始终可见。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder AddToggle(
            string id,
            ModSettingsText label,
            IModSettingsValueBinding<bool> binding,
            ModSettingsText? description = null,
            Func<bool>? visibleWhen = null)
        {
            AddEntry(id, new ToggleModSettingsEntryDefinition(id, label, binding, description, visibleWhen));
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Adds an integer slider over an inclusive range with a positive step.</para>
        ///     <para xml:lang="zh-CN">添加在闭区间内按正步长调整数值的整数滑块。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The unique, case-insensitive entry ID within this section.</para>
        ///     <para xml:lang="zh-CN">在此节内不区分大小写唯一的条目 ID。</para>
        /// </param>
        /// <param name="label">
        ///     <para xml:lang="en">The visible row label.</para>
        ///     <para xml:lang="zh-CN">可见的行标签。</para>
        /// </param>
        /// <param name="binding">
        ///     <para xml:lang="en">The binding that stores the integer value.</para>
        ///     <para xml:lang="zh-CN">存储整数值的绑定。</para>
        /// </param>
        /// <param name="minValue">
        ///     <para xml:lang="en">The inclusive minimum slider value.</para>
        ///     <para xml:lang="zh-CN">滑块的最小允许值（含）。</para>
        /// </param>
        /// <param name="maxValue">
        ///     <para xml:lang="en">
        ///         The inclusive maximum slider value; must be greater than or equal to <paramref name="minValue" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">滑块的最大允许值（含）；必须大于或等于 <paramref name="minValue" />。</para>
        /// </param>
        /// <param name="step">
        ///     <para xml:lang="en">The slider increment; must be greater than zero.</para>
        ///     <para xml:lang="zh-CN">滑块步长；必须大于 0。</para>
        /// </param>
        /// <param name="valueFormatter">
        ///     <para xml:lang="en">
        ///         An optional formatter for the displayed value label; uses default integer formatting when
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         用于格式化显示数值标签的可选委托；为 <see langword="null" /> 时使用默认整数格式。
        ///     </para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">The optional secondary description.</para>
        ///     <para xml:lang="zh-CN">可选的次级说明。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder AddIntSlider(
            string id,
            ModSettingsText label,
            IModSettingsValueBinding<int> binding,
            int minValue,
            int maxValue,
            int step = 1,
            Func<int, string>? valueFormatter = null,
            ModSettingsText? description = null)
        {
            if (maxValue < minValue)
                throw new ArgumentOutOfRangeException(nameof(maxValue), "Slider maxValue must be >= minValue.");

            if (step <= 0)
                throw new ArgumentOutOfRangeException(nameof(step), "Slider step must be > 0.");

            AddEntry(id, new IntSliderModSettingsEntryDefinition(
                id,
                label,
                binding,
                minValue,
                maxValue,
                step,
                valueFormatter,
                description));
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds a <see cref="double" /> slider over a finite inclusive range with a finite positive step.
        ///     </para>
        ///     <para xml:lang="zh-CN">添加在有限闭区间内按有限正步长调整数值的 <see cref="double" /> 滑块。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The unique, case-insensitive entry ID within this section.</para>
        ///     <para xml:lang="zh-CN">在此节内不区分大小写唯一的条目 ID。</para>
        /// </param>
        /// <param name="label">
        ///     <para xml:lang="en">The visible row label.</para>
        ///     <para xml:lang="zh-CN">可见的行标签。</para>
        /// </param>
        /// <param name="binding">
        ///     <para xml:lang="en">The binding that stores the <see cref="double" /> value.</para>
        ///     <para xml:lang="zh-CN">存储 <see cref="double" /> 值的绑定。</para>
        /// </param>
        /// <param name="minValue">
        ///     <para xml:lang="en">The finite inclusive minimum slider value.</para>
        ///     <para xml:lang="zh-CN">滑块的有限最小允许值（含）。</para>
        /// </param>
        /// <param name="maxValue">
        ///     <para xml:lang="en">
        ///         The finite inclusive maximum slider value; must be greater than or equal to
        ///         <paramref name="minValue" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">滑块的有限最大允许值（含）；必须大于或等于 <paramref name="minValue" />。</para>
        /// </param>
        /// <param name="step">
        ///     <para xml:lang="en">The slider increment; must be finite and greater than zero.</para>
        ///     <para xml:lang="zh-CN">滑块步长；必须为有限正数。</para>
        /// </param>
        /// <param name="valueFormatter">
        ///     <para xml:lang="en">
        ///         An optional formatter for the displayed value label; uses default numeric formatting when
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         用于格式化显示数值标签的可选委托；为 <see langword="null" /> 时使用默认数值格式。
        ///     </para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">The optional secondary description.</para>
        ///     <para xml:lang="zh-CN">可选的次级说明。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder AddSlider(
            string id,
            ModSettingsText label,
            IModSettingsValueBinding<double> binding,
            double minValue,
            double maxValue,
            double step = 1d,
            Func<double, string>? valueFormatter = null,
            ModSettingsText? description = null)
        {
            if (!double.IsFinite(minValue))
                throw new ArgumentOutOfRangeException(nameof(minValue), "Slider minValue must be finite.");

            if (!double.IsFinite(maxValue))
                throw new ArgumentOutOfRangeException(nameof(maxValue), "Slider maxValue must be finite.");

            if (maxValue < minValue)
                throw new ArgumentOutOfRangeException(nameof(maxValue), "Slider maxValue must be >= minValue.");

            if (!double.IsFinite(step) || step <= 0d)
                throw new ArgumentOutOfRangeException(nameof(step), "Slider step must be finite and > 0.");

            AddEntry(id, new SliderModSettingsEntryDefinition(
                id,
                label,
                binding,
                minValue,
                maxValue,
                step,
                valueFormatter,
                description));
            return this;
        }

        internal ModSettingsSectionBuilder AddFloatSlider(
            string id,
            ModSettingsText label,
            IModSettingsValueBinding<float> binding,
            float minValue,
            float maxValue,
            float step = 1f,
            Func<float, string>? valueFormatter = null,
            ModSettingsText? description = null)
        {
            ArgumentNullException.ThrowIfNull(binding);
            if (!float.IsFinite(minValue))
                throw new ArgumentOutOfRangeException(nameof(minValue), "Slider minValue must be finite.");

            if (!float.IsFinite(maxValue))
                throw new ArgumentOutOfRangeException(nameof(maxValue), "Slider maxValue must be finite.");

            if (maxValue < minValue)
                throw new ArgumentOutOfRangeException(nameof(maxValue), "Slider maxValue must be >= minValue.");

            if (!float.IsFinite(step) || step <= 0f)
                throw new ArgumentOutOfRangeException(nameof(step), "Slider step must be finite and > 0.");

            AddEntry(id, new FloatSliderModSettingsEntryDefinition(
                id,
                label,
                binding,
                minValue,
                maxValue,
                step,
                valueFormatter,
                description));
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds a non-empty fixed option set using the specified <paramref name="presentation" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">使用指定的 <paramref name="presentation" /> 添加非空的固定选项集。</para>
        /// </summary>
        /// <typeparam name="TValue">
        ///     <para xml:lang="en">The option value type.</para>
        ///     <para xml:lang="zh-CN">选项值类型。</para>
        /// </typeparam>
        /// <param name="id">
        ///     <para xml:lang="en">The unique, case-insensitive entry ID within this section.</para>
        ///     <para xml:lang="zh-CN">在此节内不区分大小写唯一的条目 ID。</para>
        /// </param>
        /// <param name="label">
        ///     <para xml:lang="en">The visible row label.</para>
        ///     <para xml:lang="zh-CN">可见的行标签。</para>
        /// </param>
        /// <param name="binding">
        ///     <para xml:lang="en">The binding that stores the selected value.</para>
        ///     <para xml:lang="zh-CN">存储所选值的绑定。</para>
        /// </param>
        /// <param name="options">
        ///     <para xml:lang="en">The non-empty sequence of selectable options.</para>
        ///     <para xml:lang="zh-CN">非空的可选项目序列。</para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">The optional secondary description.</para>
        ///     <para xml:lang="zh-CN">可选的次级说明。</para>
        /// </param>
        /// <param name="presentation">
        ///     <para xml:lang="en">The visual presentation for the choices.</para>
        ///     <para xml:lang="zh-CN">选项使用的视觉呈现方式。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder AddChoice<TValue>(
            string id,
            ModSettingsText label,
            IModSettingsValueBinding<TValue> binding,
            IEnumerable<ModSettingsChoiceOption<TValue>> options,
            ModSettingsText? description = null,
            ModSettingsChoicePresentation presentation = ModSettingsChoicePresentation.Stepper)
        {
            ArgumentNullException.ThrowIfNull(options);
            var materializedOptions = options.ToArray();
            if (materializedOptions.Length == 0)
                throw new InvalidOperationException($"Choice setting '{id}' requires at least one option.");

            AddEntry(id, new ChoiceModSettingsEntryDefinition<TValue>(
                id,
                label,
                binding,
                materializedOptions,
                presentation,
                description));
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds options that are re-evaluated on settings UI refresh and immediately before a drop-down list
        ///         opens. An empty result temporarily disables the control without changing the bound value.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         添加在设置界面刷新及下拉列表展开前重新计算的选项；空结果会暂时禁用控件，但不会更改绑定值。
        ///     </para>
        /// </summary>
        /// <typeparam name="TValue">
        ///     <para xml:lang="en">The option value type.</para>
        ///     <para xml:lang="zh-CN">选项值类型。</para>
        /// </typeparam>
        /// <param name="id">
        ///     <para xml:lang="en">The stable entry ID within the section.</para>
        ///     <para xml:lang="zh-CN">条目在节内的稳定 ID。</para>
        /// </param>
        /// <param name="label">
        ///     <para xml:lang="en">The visible row label.</para>
        ///     <para xml:lang="zh-CN">可见的行标签。</para>
        /// </param>
        /// <param name="binding">
        ///     <para xml:lang="en">The binding that stores the selected value.</para>
        ///     <para xml:lang="zh-CN">存储所选值的绑定。</para>
        /// </param>
        /// <param name="optionsProvider">
        ///     <para xml:lang="en">
        ///         The provider invoked when the entry is added, when the control is created, on UI refresh, and before
        ///         a drop-down list opens.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         添加条目、创建控件、界面刷新以及下拉列表展开前调用的选项提供器。
        ///     </para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">The optional secondary description.</para>
        ///     <para xml:lang="zh-CN">可选的次级说明。</para>
        /// </param>
        /// <param name="presentation">
        ///     <para xml:lang="en">The visual presentation for the choices.</para>
        ///     <para xml:lang="zh-CN">选项使用的视觉呈现方式。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder AddDynamicChoice<TValue>(
            string id,
            ModSettingsText label,
            IModSettingsValueBinding<TValue> binding,
            Func<IReadOnlyList<ModSettingsChoiceOption<TValue>>> optionsProvider,
            ModSettingsText? description = null,
            ModSettingsChoicePresentation presentation = ModSettingsChoicePresentation.Stepper)
        {
            ArgumentNullException.ThrowIfNull(optionsProvider);
            var options = optionsProvider()
                          ?? throw new InvalidOperationException(
                              $"Dynamic choice setting '{id}' returned a null option list.");

            var entry = new ChoiceModSettingsEntryDefinition<TValue>(
                id,
                label,
                binding,
                options,
                presentation,
                description)
            {
                OptionsProvider = optionsProvider,
            };
            AddEntry(id, entry);
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds a fixed choice control containing every value of <typeparamref name="TEnum" />, with optional
        ///         custom labels.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         添加包含 <typeparamref name="TEnum" /> 所有枚举值的固定选项控件，并可指定自定义标签。
        ///     </para>
        /// </summary>
        /// <typeparam name="TEnum">
        ///     <para xml:lang="en">The enum type whose values populate the choices.</para>
        ///     <para xml:lang="zh-CN">用于生成选项的枚举类型。</para>
        /// </typeparam>
        /// <param name="id">
        ///     <para xml:lang="en">The unique, case-insensitive entry ID within this section.</para>
        ///     <para xml:lang="zh-CN">在此节内不区分大小写唯一的条目 ID。</para>
        /// </param>
        /// <param name="label">
        ///     <para xml:lang="en">The visible row label.</para>
        ///     <para xml:lang="zh-CN">可见的行标签。</para>
        /// </param>
        /// <param name="binding">
        ///     <para xml:lang="en">The binding that stores the selected enum value.</para>
        ///     <para xml:lang="zh-CN">存储所选枚举值的绑定。</para>
        /// </param>
        /// <param name="optionLabelFactory">
        ///     <para xml:lang="en">
        ///         An optional delegate that formats each enum value's label; defaults to the enum member name when
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         用于生成各枚举值标签的可选委托；为 <see langword="null" /> 时默认使用枚举成员名称。
        ///     </para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">The optional secondary description.</para>
        ///     <para xml:lang="zh-CN">可选的次级说明。</para>
        /// </param>
        /// <param name="presentation">
        ///     <para xml:lang="en">The visual presentation for the choices.</para>
        ///     <para xml:lang="zh-CN">选项使用的视觉呈现方式。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder AddEnumChoice<TEnum>(
            string id,
            ModSettingsText label,
            IModSettingsValueBinding<TEnum> binding,
            Func<TEnum, ModSettingsText>? optionLabelFactory = null,
            ModSettingsText? description = null,
            ModSettingsChoicePresentation presentation = ModSettingsChoicePresentation.Stepper)
            where TEnum : struct, Enum
        {
            optionLabelFactory ??= value => ModSettingsText.Literal(value.ToString());

            return AddChoice(
                id,
                label,
                binding,
                Enum.GetValues<TEnum>()
                    .Select(value => new ModSettingsChoiceOption<TEnum>(value, optionLabelFactory(value))),
                description,
                presentation);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds a serialized-string color picker with alpha editing enabled and intensity editing disabled.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         添加由序列化字符串支持的颜色选择器；默认启用透明度编辑并禁用强度编辑。
        ///     </para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The stable entry ID within the section.</para>
        ///     <para xml:lang="zh-CN">条目在节内的稳定 ID。</para>
        /// </param>
        /// <param name="label">
        ///     <para xml:lang="en">The visible row label.</para>
        ///     <para xml:lang="zh-CN">可见的行标签。</para>
        /// </param>
        /// <param name="binding">
        ///     <para xml:lang="en">
        ///         The binding that stores the serialized color; hexadecimal strings are preferred.
        ///     </para>
        ///     <para xml:lang="zh-CN">存储序列化颜色的绑定；建议使用十六进制字符串。</para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">The optional secondary description.</para>
        ///     <para xml:lang="zh-CN">可选的次级说明。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder AddColor(
            string id,
            ModSettingsText label,
            IModSettingsValueBinding<string> binding,
            ModSettingsText? description = null)
        {
            return AddColor(id, label, binding, description, true, false);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds a serialized-string color picker with explicit alpha and intensity editing options.
        ///     </para>
        ///     <para xml:lang="zh-CN">添加由序列化字符串支持的颜色选择器，并明确指定透明度及强度编辑选项。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The stable entry ID within the section.</para>
        ///     <para xml:lang="zh-CN">条目在节内的稳定 ID。</para>
        /// </param>
        /// <param name="label">
        ///     <para xml:lang="en">The visible row label.</para>
        ///     <para xml:lang="zh-CN">可见的行标签。</para>
        /// </param>
        /// <param name="binding">
        ///     <para xml:lang="en">
        ///         The binding that stores the serialized color; hexadecimal strings are preferred.
        ///     </para>
        ///     <para xml:lang="zh-CN">存储序列化颜色的绑定；建议使用十六进制字符串。</para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">The optional secondary description.</para>
        ///     <para xml:lang="zh-CN">可选的次级说明。</para>
        /// </param>
        /// <param name="editAlpha">
        ///     <para xml:lang="en">Whether the picker allows editing the alpha channel.</para>
        ///     <para xml:lang="zh-CN">颜色选择器是否允许编辑透明度通道。</para>
        /// </param>
        /// <param name="editIntensity">
        ///     <para xml:lang="en">
        ///         Whether the picker enables HDR intensity editing through Godot
        ///         <c>ColorPicker.EditIntensity</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         颜色选择器是否通过 Godot <c>ColorPicker.EditIntensity</c> 启用 HDR 强度编辑。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder AddColor(
            string id,
            ModSettingsText label,
            IModSettingsValueBinding<string> binding,
            ModSettingsText? description,
            bool editAlpha,
            bool editIntensity)
        {
            AddEntry(id,
                new ColorModSettingsEntryDefinition(id, label, binding, description, editAlpha, editIntensity));
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Adds a single-line text field.</para>
        ///     <para xml:lang="zh-CN">添加单行文本字段。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The unique, case-insensitive entry ID within this section.</para>
        ///     <para xml:lang="zh-CN">在此节内不区分大小写唯一的条目 ID。</para>
        /// </param>
        /// <param name="label">
        ///     <para xml:lang="en">The visible row label.</para>
        ///     <para xml:lang="zh-CN">可见的行标签。</para>
        /// </param>
        /// <param name="binding">
        ///     <para xml:lang="en">The binding that stores the string value.</para>
        ///     <para xml:lang="zh-CN">存储字符串值的绑定。</para>
        /// </param>
        /// <param name="placeholder">
        ///     <para xml:lang="en">The optional placeholder text shown when the field is empty.</para>
        ///     <para xml:lang="zh-CN">字段为空时显示的可选占位文本。</para>
        /// </param>
        /// <param name="maxLength">
        ///     <para xml:lang="en">
        ///         The optional maximum character length; must be at least 1 when specified, or <see langword="null" />
        ///         for no limit.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的最大字符长度；指定时必须至少为 1，为 <see langword="null" /> 时不限制长度。
        ///     </para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">The optional secondary description.</para>
        ///     <para xml:lang="zh-CN">可选的次级说明。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder AddString(
            string id,
            ModSettingsText label,
            IModSettingsValueBinding<string> binding,
            ModSettingsText? placeholder = null,
            int? maxLength = null,
            ModSettingsText? description = null)
        {
            return AddString(id, label, binding, placeholder, maxLength, description, null);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds a single-line text field with optional invalid-state styling. Returning <see langword="false" />
        ///         from the visual validator does not block committing the value.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         添加可提供无效状态样式的单行文本字段；校验返回 <see langword="false" /> 不会阻止提交该值。
        ///     </para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The unique, case-insensitive entry ID within this section.</para>
        ///     <para xml:lang="zh-CN">在此节内不区分大小写唯一的条目 ID。</para>
        /// </param>
        /// <param name="label">
        ///     <para xml:lang="en">The visible row label.</para>
        ///     <para xml:lang="zh-CN">可见的行标签。</para>
        /// </param>
        /// <param name="binding">
        ///     <para xml:lang="en">The binding that stores the string value.</para>
        ///     <para xml:lang="zh-CN">存储字符串值的绑定。</para>
        /// </param>
        /// <param name="placeholder">
        ///     <para xml:lang="en">The optional placeholder text shown when the field is empty.</para>
        ///     <para xml:lang="zh-CN">字段为空时显示的可选占位文本。</para>
        /// </param>
        /// <param name="maxLength">
        ///     <para xml:lang="en">
        ///         The optional maximum character length; must be at least 1 when specified, or <see langword="null" />
        ///         for no limit.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的最大字符长度；指定时必须至少为 1，为 <see langword="null" /> 时不限制长度。
        ///     </para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">The optional secondary description.</para>
        ///     <para xml:lang="zh-CN">可选的次级说明。</para>
        /// </param>
        /// <param name="valueValidationVisual">
        ///     <para xml:lang="en">
        ///         An optional predicate that controls invalid-state styling without blocking value commits.
        ///     </para>
        ///     <para xml:lang="zh-CN">用于控制无效状态样式的可选谓词，不会阻止提交值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder AddString(
            string id,
            ModSettingsText label,
            IModSettingsValueBinding<string> binding,
            ModSettingsText? placeholder,
            int? maxLength,
            ModSettingsText? description,
            Func<string, bool>? valueValidationVisual)
        {
            return AddString(id, label, binding, placeholder, maxLength, description, valueValidationVisual, null);
        }

        internal ModSettingsSectionBuilder AddString(
            string id,
            ModSettingsText label,
            IModSettingsValueBinding<string> binding,
            ModSettingsText? placeholder,
            int? maxLength,
            ModSettingsText? description,
            Func<string, bool>? valueValidationVisual,
            Func<string, bool>? valueValidationCommit)
        {
            if (maxLength is < 1)
                throw new ArgumentOutOfRangeException(nameof(maxLength), "maxLength must be null or >= 1.");

            AddEntry(id,
                new StringModSettingsEntryDefinition(id, label, binding, placeholder, maxLength, description)
                {
                    ValueValidationVisual = valueValidationVisual,
                    ValueValidationCommit = valueValidationCommit,
                });
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Adds a multiline text field.</para>
        ///     <para xml:lang="zh-CN">添加多行文本字段。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The unique, case-insensitive entry ID within this section.</para>
        ///     <para xml:lang="zh-CN">在此节内不区分大小写唯一的条目 ID。</para>
        /// </param>
        /// <param name="label">
        ///     <para xml:lang="en">The visible row label.</para>
        ///     <para xml:lang="zh-CN">可见的行标签。</para>
        /// </param>
        /// <param name="binding">
        ///     <para xml:lang="en">The binding that stores the multiline string value.</para>
        ///     <para xml:lang="zh-CN">存储多行字符串值的绑定。</para>
        /// </param>
        /// <param name="placeholder">
        ///     <para xml:lang="en">The optional placeholder text shown when the field is empty.</para>
        ///     <para xml:lang="zh-CN">字段为空时显示的可选占位文本。</para>
        /// </param>
        /// <param name="maxLength">
        ///     <para xml:lang="en">
        ///         The optional maximum character length; must be at least 1 when specified, or <see langword="null" />
        ///         for no limit.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的最大字符长度；指定时必须至少为 1，为 <see langword="null" /> 时不限制长度。
        ///     </para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">The optional secondary description.</para>
        ///     <para xml:lang="zh-CN">可选的次级说明。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder AddMultilineString(
            string id,
            ModSettingsText label,
            IModSettingsValueBinding<string> binding,
            ModSettingsText? placeholder = null,
            int? maxLength = null,
            ModSettingsText? description = null)
        {
            if (maxLength is < 1)
                throw new ArgumentOutOfRangeException(nameof(maxLength), "maxLength must be null or >= 1.");

            AddEntry(id,
                new MultilineStringModSettingsEntryDefinition(id, label, binding, placeholder, maxLength, description));
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Adds a keyboard binding capture row.</para>
        ///     <para xml:lang="zh-CN">添加键盘绑定捕获行。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The unique, case-insensitive entry ID within this section.</para>
        ///     <para xml:lang="zh-CN">在此节内不区分大小写唯一的条目 ID。</para>
        /// </param>
        /// <param name="label">
        ///     <para xml:lang="en">The visible row label.</para>
        ///     <para xml:lang="zh-CN">可见的行标签。</para>
        /// </param>
        /// <param name="binding">
        ///     <para xml:lang="en">The binding that stores the serialized keyboard binding.</para>
        ///     <para xml:lang="zh-CN">存储序列化键盘绑定的绑定。</para>
        /// </param>
        /// <param name="allowModifierCombos">
        ///     <para xml:lang="en">Whether modifier key combinations are permitted during capture.</para>
        ///     <para xml:lang="zh-CN">捕获时是否允许修饰键组合。</para>
        /// </param>
        /// <param name="allowModifierOnly">
        ///     <para xml:lang="en">Whether standalone modifier keys can be captured without a primary key.</para>
        ///     <para xml:lang="zh-CN">是否允许单独捕获修饰键而不搭配主键。</para>
        /// </param>
        /// <param name="distinguishModifierSides">
        ///     <para xml:lang="en">Whether left and right modifier keys are recorded as distinct bindings.</para>
        ///     <para xml:lang="zh-CN">是否将左右修饰键区分记录为不同绑定。</para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">The optional secondary description.</para>
        ///     <para xml:lang="zh-CN">可选的次级说明。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder AddKeyBinding(
            string id,
            ModSettingsText label,
            IModSettingsValueBinding<string> binding,
            bool allowModifierCombos = true,
            bool allowModifierOnly = true,
            bool distinguishModifierSides = false,
            ModSettingsText? description = null)
        {
            var entry = new KeyBindingModSettingsEntryDefinition(id, label, binding, allowModifierCombos,
                allowModifierOnly, distinguishModifierSides, description)
            {
                MenuCapabilities = ModSettingsMenuCapabilities.Copy | ModSettingsMenuCapabilities.ResetToDefault,
            };
            AddEntry(id, entry);
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds an input binding capture row that can record keyboard shortcuts and, when enabled, Godot or
        ///         Slay the Spire 2 input actions.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         添加输入绑定捕获行，可记录键盘快捷键，并可选择允许记录 Godot 或《杀戮尖塔 2》输入动作。
        ///     </para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The unique, case-insensitive entry ID within this section.</para>
        ///     <para xml:lang="zh-CN">在此节内不区分大小写唯一的条目 ID。</para>
        /// </param>
        /// <param name="label">
        ///     <para xml:lang="en">The visible row label.</para>
        ///     <para xml:lang="zh-CN">可见的行标签。</para>
        /// </param>
        /// <param name="binding">
        ///     <para xml:lang="en">The binding that stores the serialized input binding.</para>
        ///     <para xml:lang="zh-CN">存储序列化输入绑定的绑定。</para>
        /// </param>
        /// <param name="allowModifierCombos">
        ///     <para xml:lang="en">Whether modifier key combinations are permitted during capture.</para>
        ///     <para xml:lang="zh-CN">捕获时是否允许修饰键组合。</para>
        /// </param>
        /// <param name="allowModifierOnly">
        ///     <para xml:lang="en">Whether standalone modifier keys can be captured without a primary key.</para>
        ///     <para xml:lang="zh-CN">是否允许单独捕获修饰键而不搭配主键。</para>
        /// </param>
        /// <param name="distinguishModifierSides">
        ///     <para xml:lang="en">Whether left and right modifier keys are recorded as distinct bindings.</para>
        ///     <para xml:lang="zh-CN">是否将左右修饰键区分记录为不同绑定。</para>
        /// </param>
        /// <param name="allowActionBindings">
        ///     <para xml:lang="en">Whether Godot or Slay the Spire 2 input actions can also be bound.</para>
        ///     <para xml:lang="zh-CN">是否同时允许绑定 Godot 或《杀戮尖塔 2》输入动作。</para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">The optional secondary description.</para>
        ///     <para xml:lang="zh-CN">可选的次级说明。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder AddInputBinding(
            string id,
            ModSettingsText label,
            IModSettingsValueBinding<string> binding,
            bool allowModifierCombos = true,
            bool allowModifierOnly = true,
            bool distinguishModifierSides = false,
            bool allowActionBindings = true,
            ModSettingsText? description = null)
        {
            var entry = new InputBindingModSettingsEntryDefinition(id, label, binding, allowModifierCombos,
                allowModifierOnly, distinguishModifierSides, allowActionBindings, description)
            {
                MenuCapabilities = ModSettingsMenuCapabilities.Copy | ModSettingsMenuCapabilities.ResetToDefault,
            };
            AddEntry(id, entry);
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds a keyboard binding capture row that stores multiple bindings. Callers must explicitly opt in
        ///         by passing <see langword="true" /> for <paramref name="allowMultipleBindings" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         添加可存储多个绑定的键盘绑定捕获行；调用方必须将 <paramref name="allowMultipleBindings" />
        ///         显式设为 <see langword="true" />。
        ///     </para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The unique, case-insensitive entry ID within this section.</para>
        ///     <para xml:lang="zh-CN">在此节内不区分大小写唯一的条目 ID。</para>
        /// </param>
        /// <param name="label">
        ///     <para xml:lang="en">The visible row label.</para>
        ///     <para xml:lang="zh-CN">可见的行标签。</para>
        /// </param>
        /// <param name="binding">
        ///     <para xml:lang="en">The binding that stores the list of serialized keyboard bindings.</para>
        ///     <para xml:lang="zh-CN">存储序列化键盘绑定列表的绑定。</para>
        /// </param>
        /// <param name="allowMultipleBindings">
        ///     <para xml:lang="en">
        ///         Must be <see langword="true" /> to explicitly opt into native multi-binding support.
        ///     </para>
        ///     <para xml:lang="zh-CN">必须为 <see langword="true" />，以显式启用原生多绑定支持。</para>
        /// </param>
        /// <param name="allowModifierCombos">
        ///     <para xml:lang="en">Whether modifier key combinations are permitted during capture.</para>
        ///     <para xml:lang="zh-CN">捕获时是否允许修饰键组合。</para>
        /// </param>
        /// <param name="allowModifierOnly">
        ///     <para xml:lang="en">Whether standalone modifier keys can be captured without a primary key.</para>
        ///     <para xml:lang="zh-CN">是否允许单独捕获修饰键而不搭配主键。</para>
        /// </param>
        /// <param name="distinguishModifierSides">
        ///     <para xml:lang="en">Whether left and right modifier keys are recorded as distinct bindings.</para>
        ///     <para xml:lang="zh-CN">是否将左右修饰键区分记录为不同绑定。</para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">The optional secondary description.</para>
        ///     <para xml:lang="zh-CN">可选的次级说明。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder AddKeyBinding(
            string id,
            ModSettingsText label,
            IModSettingsValueBinding<List<string>> binding,
            // ReSharper disable once ParameterOnlyUsedForPreconditionCheck.Global
            bool allowMultipleBindings,
            bool allowModifierCombos = true,
            bool allowModifierOnly = true,
            bool distinguishModifierSides = false,
            ModSettingsText? description = null)
        {
            if (!allowMultipleBindings)
                throw new InvalidOperationException(
                    "List<string> key binding rows require allowMultipleBindings=true to opt into native multi-binding support.");

            var entry = new MultiKeyBindingModSettingsEntryDefinition(id, label, binding, allowModifierCombos,
                allowModifierOnly, distinguishModifierSides, description)
            {
                MenuCapabilities = ModSettingsMenuCapabilities.Copy | ModSettingsMenuCapabilities.ResetToDefault,
            };
            AddEntry(id, entry);
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds a button that invokes <paramref name="action" /> without storing a setting value.
        ///     </para>
        ///     <para xml:lang="zh-CN">添加调用 <paramref name="action" /> 且不存储设置值的按钮。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The unique, case-insensitive entry ID within this section.</para>
        ///     <para xml:lang="zh-CN">在此节内不区分大小写唯一的条目 ID。</para>
        /// </param>
        /// <param name="label">
        ///     <para xml:lang="en">The visible row label.</para>
        ///     <para xml:lang="zh-CN">可见的行标签。</para>
        /// </param>
        /// <param name="buttonText">
        ///     <para xml:lang="en">The localized text shown on the button.</para>
        ///     <para xml:lang="zh-CN">显示在按钮上的本地化文本。</para>
        /// </param>
        /// <param name="action">
        ///     <para xml:lang="en">The callback invoked when the button is pressed.</para>
        ///     <para xml:lang="zh-CN">按下按钮时调用的回调。</para>
        /// </param>
        /// <param name="tone">
        ///     <para xml:lang="en">The visual emphasis tone of the button.</para>
        ///     <para xml:lang="zh-CN">按钮的视觉强调风格。</para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">The optional secondary description.</para>
        ///     <para xml:lang="zh-CN">可选的次级说明。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder AddButton(
            string id,
            ModSettingsText label,
            ModSettingsText buttonText,
            Action action,
            ModSettingsButtonTone tone = ModSettingsButtonTone.Normal,
            ModSettingsText? description = null)
        {
            ArgumentNullException.ThrowIfNull(action);
            AddEntry(id, new ButtonModSettingsEntryDefinition(id, label, buttonText, action, tone, description));
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds a button whose <paramref name="action" /> receives the settings UI host, allowing it to request
        ///         a refresh after deferred work.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         添加将设置界面宿主传给 <paramref name="action" /> 的按钮，以便回调在延迟工作完成后请求刷新。
        ///     </para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The unique, case-insensitive entry ID within this section.</para>
        ///     <para xml:lang="zh-CN">在此节内不区分大小写唯一的条目 ID。</para>
        /// </param>
        /// <param name="label">
        ///     <para xml:lang="en">The visible row label.</para>
        ///     <para xml:lang="zh-CN">可见的行标签。</para>
        /// </param>
        /// <param name="buttonText">
        ///     <para xml:lang="en">The localized text shown on the button.</para>
        ///     <para xml:lang="zh-CN">显示在按钮上的本地化文本。</para>
        /// </param>
        /// <param name="action">
        ///     <para xml:lang="en">
        ///         The callback invoked when the button is pressed, receiving the active settings UI host.
        ///     </para>
        ///     <para xml:lang="zh-CN">按下按钮时调用并接收当前设置界面宿主的回调。</para>
        /// </param>
        /// <param name="tone">
        ///     <para xml:lang="en">The visual emphasis tone of the button.</para>
        ///     <para xml:lang="zh-CN">按钮的视觉强调风格。</para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">The optional secondary description.</para>
        ///     <para xml:lang="zh-CN">可选的次级说明。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder AddButton(
            string id,
            ModSettingsText label,
            ModSettingsText buttonText,
            Action<IModSettingsUiActionHost> action,
            ModSettingsButtonTone tone = ModSettingsButtonTone.Normal,
            ModSettingsText? description = null)
        {
            ArgumentNullException.ThrowIfNull(action);
            AddEntry(id,
                new HostContextButtonModSettingsEntryDefinition(id, label, buttonText, action, tone, description));
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Adds a row that navigates to the registered page <paramref name="targetPageId" />.</para>
        ///     <para xml:lang="zh-CN">添加导航到已注册页面 <paramref name="targetPageId" /> 的行。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The unique, case-insensitive entry ID within this section.</para>
        ///     <para xml:lang="zh-CN">在此节内不区分大小写唯一的条目 ID。</para>
        /// </param>
        /// <param name="label">
        ///     <para xml:lang="en">The visible row label.</para>
        ///     <para xml:lang="zh-CN">可见的行标签。</para>
        /// </param>
        /// <param name="targetPageId">
        ///     <para xml:lang="en">The stable ID of the target settings page to open.</para>
        ///     <para xml:lang="zh-CN">要打开的目标设置页面的稳定 ID。</para>
        /// </param>
        /// <param name="buttonText">
        ///     <para xml:lang="en">
        ///         The optional label for the navigation button; defaults to <c>&gt;</c> when <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         导航按钮的可选标签；为 <see langword="null" /> 时默认显示 <c>&gt;</c>。
        ///     </para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">The optional secondary description.</para>
        ///     <para xml:lang="zh-CN">可选的次级说明。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder AddSubpage(
            string id,
            ModSettingsText label,
            string targetPageId,
            ModSettingsText? buttonText = null,
            ModSettingsText? description = null)
        {
            AddEntry(id,
                new SubpageModSettingsEntryDefinition(
                    id,
                    label,
                    targetPageId,
                    buttonText ?? ModSettingsText.Literal(">"),
                    description));
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Adds a custom row created by <paramref name="controlFactory" />.</para>
        ///     <para xml:lang="zh-CN">添加由 <paramref name="controlFactory" /> 创建的自定义行。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The unique, case-insensitive entry ID within this section.</para>
        ///     <para xml:lang="zh-CN">在此节内不区分大小写唯一的条目 ID。</para>
        /// </param>
        /// <param name="label">
        ///     <para xml:lang="en">The visible row label.</para>
        ///     <para xml:lang="zh-CN">可见的行标签。</para>
        /// </param>
        /// <param name="controlFactory">
        ///     <para xml:lang="en">
        ///         The factory that creates the custom Godot control using the active settings UI host.
        ///     </para>
        ///     <para xml:lang="zh-CN">使用当前设置界面宿主创建自定义 Godot 控件的工厂委托。</para>
        /// </param>
        /// <param name="description">
        ///     <para xml:lang="en">The optional secondary description.</para>
        ///     <para xml:lang="zh-CN">可选的次级说明。</para>
        /// </param>
        /// <param name="visibleWhen">
        ///     <para xml:lang="en">
        ///         An optional visibility predicate re-evaluated on settings UI refresh; always visible when
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在设置界面刷新时重新求值的可选可见性谓词；为 <see langword="null" /> 时始终可见。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder AddCustom(
            string id,
            ModSettingsText label,
            Func<IModSettingsUiActionHost, Control> controlFactory,
            ModSettingsText? description = null,
            Func<bool>? visibleWhen = null)
        {
            ArgumentNullException.ThrowIfNull(controlFactory);
            AddEntry(id, new CustomModSettingsEntryDefinition(id, label, controlFactory, description, visibleWhen));
            return this;
        }

        internal ModSettingsSection Build()
        {
            return _entries.Count == 0
                ? throw new InvalidOperationException($"Settings section '{Id}' has no entries.")
                : new(Id, Title, Description, IsCollapsible, StartCollapsed, BuildEntries(), _sectionVisibleWhen,
                    _sectionEnabledWhen,
                    _menuCapabilities, _sectionVisibleOnHostSurfaces, _sectionReadOnlyOnHostSurfaces);
        }

        /// <summary>
        ///     <para xml:lang="en">Sets the context-menu actions exposed for one previously added entry.</para>
        ///     <para xml:lang="zh-CN">设置先前已添加条目所公开的上下文菜单操作。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The ID of the previously added entry within this section.</para>
        ///     <para xml:lang="zh-CN">此节中先前已添加条目的 ID。</para>
        /// </param>
        /// <param name="capabilities">
        ///     <para xml:lang="en">The bitmask of context-menu capabilities exposed for the entry.</para>
        ///     <para xml:lang="zh-CN">指示该条目公开哪些上下文菜单能力的位掩码。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder ConfigureEntryMenu(string id, ModSettingsMenuCapabilities capabilities)
        {
            var entry = _entries.FirstOrDefault(existing =>
                            string.Equals(existing.Id, id, StringComparison.OrdinalIgnoreCase))
                        ?? throw new InvalidOperationException(
                            $"Settings entry '{id}' does not exist in section '{Id}'.");
            entry.MenuCapabilities = capabilities;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Sets the host surfaces on which one previously added entry's interactive controls are read-only.
        ///     </para>
        ///     <para xml:lang="zh-CN">设置先前已添加条目的交互控件处于只读状态的宿主上下文。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The ID of the previously added entry within this section.</para>
        ///     <para xml:lang="zh-CN">此节中先前已添加条目的 ID。</para>
        /// </param>
        /// <param name="surfaces">
        ///     <para xml:lang="en">The bitmask of host surfaces on which the entry's controls are read-only.</para>
        ///     <para xml:lang="zh-CN">指示该条目控件在哪些宿主上下文中处于只读状态的位掩码。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder WithEntryReadOnlyOnHostSurfaces(string id,
            ModSettingsHostSurface surfaces)
        {
            var entry = _entries.FirstOrDefault(existing =>
                            string.Equals(existing.Id, id, StringComparison.OrdinalIgnoreCase))
                        ?? throw new InvalidOperationException(
                            $"Settings entry '{id}' does not exist in section '{Id}'.");
            entry.ReadOnlyOnHostSurfaces = surfaces;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Sets a visibility predicate for one previously added entry. It applies to every entry type and is
        ///         re-evaluated on settings UI refresh.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为先前已添加的条目设置可见性谓词；该谓词适用于所有条目类型，并会在设置界面刷新时重新求值。
        ///     </para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The ID of the previously added entry within this section.</para>
        ///     <para xml:lang="zh-CN">此节中先前已添加条目的 ID。</para>
        /// </param>
        /// <param name="predicate">
        ///     <para xml:lang="en">The visibility predicate evaluated when refreshing the settings UI.</para>
        ///     <para xml:lang="zh-CN">设置界面刷新时求值的可见性谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder WithEntryVisibleWhen(string id, Func<bool> predicate)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            ArgumentNullException.ThrowIfNull(predicate);

            if (!_entryIds.Contains(id))
                throw new InvalidOperationException($"Settings entry '{id}' does not exist in section '{Id}'.");

            _entryVisibleWhen[id] = predicate;
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Sets an enabled-state predicate for one previously added entry. Returning <see langword="false" />
        ///         dims the row and disables interaction.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为先前已添加的条目设置启用状态谓词；返回 <see langword="false" /> 时该行会变暗且不可交互。
        ///     </para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The ID of the previously added entry within this section.</para>
        ///     <para xml:lang="zh-CN">此节中先前已添加条目的 ID。</para>
        /// </param>
        /// <param name="predicate">
        ///     <para xml:lang="en">The enabled-state predicate evaluated when refreshing the settings UI.</para>
        ///     <para xml:lang="zh-CN">设置界面刷新时求值的启用状态谓词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder instance for method chaining.</para>
        ///     <para xml:lang="zh-CN">用于链式调用的当前构建器实例。</para>
        /// </returns>
        public ModSettingsSectionBuilder WithEntryEnabledWhen(string id, Func<bool> predicate)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            ArgumentNullException.ThrowIfNull(predicate);

            if (!_entryIds.Contains(id))
                throw new InvalidOperationException($"Settings entry '{id}' does not exist in section '{Id}'.");

            _entryEnabledWhen[id] = predicate;
            return this;
        }

        private void AddEntry(string id, ModSettingsEntryDefinition entry)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);

            if (!_entryIds.Add(id))
                throw new InvalidOperationException($"Duplicate settings entry id '{id}' in section '{Id}'.");

            _entries.Add(entry);
        }

        private ModSettingsEntryDefinition[] BuildEntries()
        {
            var result = new ModSettingsEntryDefinition[_entries.Count];
            for (var i = 0; i < _entries.Count; i++)
            {
                var entry = _entries[i];
                if (_entryEnabledWhen.TryGetValue(entry.Id, out var enabledPredicate))
                    entry = new ModSettingsEntryEnabledWrapper(entry, enabledPredicate)
                    {
                        MenuCapabilities = entry.MenuCapabilities,
                        ReadOnlyOnHostSurfaces = entry.ReadOnlyOnHostSurfaces,
                    };
                if (_entryVisibleWhen.TryGetValue(entry.Id, out var visibilityPredicate))
                {
                    var wrapped = new ModSettingsEntryVisibilityWrapper(entry, visibilityPredicate)
                    {
                        MenuCapabilities = entry.MenuCapabilities,
                        ReadOnlyOnHostSurfaces = entry.ReadOnlyOnHostSurfaces,
                    };
                    result[i] = wrapped;
                    continue;
                }

                result[i] = entry;
            }

            return result;
        }
    }
}

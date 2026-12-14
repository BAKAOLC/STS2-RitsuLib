using STS2RitsuLib.Content;

namespace STS2RitsuLib.Keywords
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Represents a declarative content-pack keyword entry that can be applied to a
    ///         <see cref="ModKeywordRegistry" /> in one call.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         表示内容包使用的声明式关键词条目，可通过一次调用应用到
    ///         <see cref="ModKeywordRegistry" />。
    ///     </para>
    /// </summary>
    public sealed record KeywordRegistrationEntry
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Initializes an entry with card-description placement and hover-tip inclusion behavior.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用卡牌描述插入位置和悬停提示包含行为初始化条目。
        ///     </para>
        /// </summary>
        /// <param name="Id">
        ///     <para xml:lang="en">Keyword ID, trimmed during registration and compared case-insensitively.</para>
        ///     <para xml:lang="zh-CN">关键词 ID；注册时会移除首尾空白，比较时不区分大小写。</para>
        /// </param>
        /// <param name="TitleTable">
        ///     <para xml:lang="en">Localization table containing the keyword's title.</para>
        ///     <para xml:lang="zh-CN">包含关键词标题的本地化表。</para>
        /// </param>
        /// <param name="TitleKey">
        ///     <para xml:lang="en">Localization key for the keyword's title.</para>
        ///     <para xml:lang="zh-CN">关键词标题的本地化键。</para>
        /// </param>
        /// <param name="DescriptionTable">
        ///     <para xml:lang="en">Localization table containing the keyword's description.</para>
        ///     <para xml:lang="zh-CN">包含关键词描述的本地化表。</para>
        /// </param>
        /// <param name="DescriptionKey">
        ///     <para xml:lang="en">Localization key for the keyword's description.</para>
        ///     <para xml:lang="zh-CN">关键词描述的本地化键。</para>
        /// </param>
        /// <param name="IconPath">
        ///     <para xml:lang="en">Optional Godot resource path for the keyword icon, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">关键词图标的可选 Godot 资源路径；无图标时为 <see langword="null" />。</para>
        /// </param>
        /// <param name="cardDescriptionPlacement">
        ///     <para xml:lang="en">
        ///         Inline keyword text placement in card descriptions. Defaults to
        ///         <see cref="ModKeywordCardDescriptionPlacement.None" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         内联关键词文本在卡牌描述中的插入位置。默认为 <see cref="ModKeywordCardDescriptionPlacement.None" />。
        ///     </para>
        /// </param>
        /// <param name="includeInCardHoverTip">
        ///     <para xml:lang="en">Whether card and template hover-tip helpers include this keyword. Defaults to <see langword="true" />.</para>
        ///     <para xml:lang="zh-CN">卡牌和模板的悬停提示辅助方法是否包含此关键词。默认为 <see langword="true" />。</para>
        /// </param>
        public KeywordRegistrationEntry(
            string Id,
            string TitleTable,
            string TitleKey,
            string DescriptionTable,
            string DescriptionKey,
            string? IconPath = null,
            ModKeywordCardDescriptionPlacement cardDescriptionPlacement = ModKeywordCardDescriptionPlacement.None,
            bool includeInCardHoverTip = true)
        {
            this.Id = Id;
            this.TitleTable = TitleTable;
            this.TitleKey = TitleKey;
            this.DescriptionTable = DescriptionTable;
            this.DescriptionKey = DescriptionKey;
            this.IconPath = IconPath;
            CardDescriptionPlacement = cardDescriptionPlacement;
            IncludeInCardHoverTip = includeInCardHoverTip;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Keyword ID, trimmed during registration and compared case-insensitively.
        ///     </para>
        ///     <para xml:lang="zh-CN">关键词 ID；注册时会移除首尾空白，比较时不区分大小写。</para>
        /// </summary>
        public string Id { get; init; } = string.Empty;

        /// <summary>
        ///     <para xml:lang="en">Localization table containing the keyword's title.</para>
        ///     <para xml:lang="zh-CN">包含关键词标题的本地化表。</para>
        /// </summary>
        public string TitleTable { get; init; } = string.Empty;

        /// <summary>
        ///     <para xml:lang="en">Localization key for the keyword's title.</para>
        ///     <para xml:lang="zh-CN">关键词标题的本地化键。</para>
        /// </summary>
        public string TitleKey { get; init; } = string.Empty;

        /// <summary>
        ///     <para xml:lang="en">Localization table containing the keyword's description.</para>
        ///     <para xml:lang="zh-CN">包含关键词描述的本地化表。</para>
        /// </summary>
        public string DescriptionTable { get; init; } = string.Empty;

        /// <summary>
        ///     <para xml:lang="en">Localization key for the keyword's description.</para>
        ///     <para xml:lang="zh-CN">关键词描述的本地化键。</para>
        /// </summary>
        public string DescriptionKey { get; init; } = string.Empty;

        /// <summary>
        ///     <para xml:lang="en">Optional Godot resource path for the keyword icon, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">关键词图标的可选 Godot 资源路径；无图标时为 <see langword="null" />。</para>
        /// </summary>
        public string? IconPath { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Inline keyword text placement in card descriptions. Defaults to
        ///         <see cref="ModKeywordCardDescriptionPlacement.None" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         内联关键词文本在卡牌描述中的插入位置。默认为 <see cref="ModKeywordCardDescriptionPlacement.None" />。
        ///     </para>
        /// </summary>
        public ModKeywordCardDescriptionPlacement CardDescriptionPlacement { get; init; } =
            ModKeywordCardDescriptionPlacement.None;

        /// <summary>
        ///     <para xml:lang="en">Whether card and template hover-tip helpers include this keyword.</para>
        ///     <para xml:lang="zh-CN">卡牌和模板的悬停提示辅助方法是否包含此关键词。</para>
        /// </summary>
        public bool IncludeInCardHoverTip { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers this entry with <paramref name="registry" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将此条目注册到 <paramref name="registry" />。
        ///     </para>
        /// </summary>
        /// <param name="registry">
        ///     <para xml:lang="en">Target keyword registry that receives this entry.</para>
        ///     <para xml:lang="zh-CN">接收此条目的目标关键词注册表。</para>
        /// </param>
        public void Register(ModKeywordRegistry registry)
        {
            registry.RegisterCore(
                Id,
                TitleTable,
                TitleKey,
                DescriptionTable,
                DescriptionKey,
                IconPath,
                CardDescriptionPlacement,
                IncludeInCardHoverTip);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a <c>card_keywords</c> entry whose ID and localization-key stem are both produced by
        ///         <see cref="ModContentRegistry.GetQualifiedKeywordId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建 <c>card_keywords</c> 条目，其 ID 和本地化键前缀均由
        ///         <see cref="ModContentRegistry.GetQualifiedKeywordId" /> 生成。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod ID used to qualify the keyword ID.</para>
        ///     <para xml:lang="zh-CN">用于限定关键词 ID 的归属模组 ID。</para>
        /// </param>
        /// <param name="localKeywordStem">
        ///     <para xml:lang="en">Local keyword stem within the owning mod's namespace.</para>
        ///     <para xml:lang="zh-CN">归属模组命名空间内的本地关键词词干。</para>
        /// </param>
        /// <param name="iconPath">
        ///     <para xml:lang="en">Optional Godot resource path for the keyword icon, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">关键词图标的可选 Godot 资源路径；无图标时为 <see langword="null" />。</para>
        /// </param>
        /// <param name="cardDescriptionPlacement">
        ///     <para xml:lang="en">Inline keyword text placement in card descriptions.</para>
        ///     <para xml:lang="zh-CN">内联关键词文本在卡牌描述中的插入位置。</para>
        /// </param>
        /// <param name="includeInCardHoverTip">
        ///     <para xml:lang="en">Whether card and template hover-tip helpers include this keyword.</para>
        ///     <para xml:lang="zh-CN">卡牌和模板的悬停提示辅助方法是否包含此关键词。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A keyword entry targeting <c>card_keywords</c> with <c>"{id}.title"</c> and
        ///         <c>"{id}.description"</c> localization keys.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         指向 <c>card_keywords</c> 表并使用 <c>"{id}.title"</c> 与 <c>"{id}.description"</c>
        ///         本地化键的关键词条目。
        ///     </para>
        /// </returns>
        public static KeywordRegistrationEntry OwnedCardByLocNamespace(
            string modId,
            string localKeywordStem,
            string? iconPath,
            ModKeywordCardDescriptionPlacement cardDescriptionPlacement,
            bool includeInCardHoverTip)
        {
            var id = ModContentRegistry.GetQualifiedKeywordId(modId, localKeywordStem);

            return new(
                id,
                "card_keywords",
                $"{id}.title",
                "card_keywords",
                $"{id}.description",
                iconPath,
                cardDescriptionPlacement,
                includeInCardHoverTip);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a mod-owned <c>card_keywords</c> entry with
        ///         <see cref="ModKeywordCardDescriptionPlacement.None" /> and card hover-tip inclusion enabled.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用 <see cref="ModKeywordCardDescriptionPlacement.None" /> 且默认包含在卡牌悬停提示中的配置，
        ///         创建归属指定模组的 <c>card_keywords</c> 条目。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod ID used to qualify the keyword ID.</para>
        ///     <para xml:lang="zh-CN">用于限定关键词 ID 的归属模组 ID。</para>
        /// </param>
        /// <param name="localKeywordStem">
        ///     <para xml:lang="en">Local keyword stem within the owning mod's namespace.</para>
        ///     <para xml:lang="zh-CN">归属模组命名空间内的本地关键词词干。</para>
        /// </param>
        /// <param name="iconPath">
        ///     <para xml:lang="en">Optional Godot resource path for the keyword icon, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">关键词图标的可选 Godot 资源路径；无图标时为 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A keyword entry targeting <c>card_keywords</c> with <c>"{id}.title"</c> and
        ///         <c>"{id}.description"</c> localization keys.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         指向 <c>card_keywords</c> 表并使用 <c>"{id}.title"</c> 与 <c>"{id}.description"</c>
        ///         本地化键的关键词条目。
        ///     </para>
        /// </returns>
        public static KeywordRegistrationEntry OwnedCardByLocNamespace(
            string modId,
            string localKeywordStem,
            string? iconPath = null)
        {
            return OwnedCardByLocNamespace(
                modId,
                localKeywordStem,
                iconPath,
                ModKeywordCardDescriptionPlacement.None,
                true);
        }
    }
}

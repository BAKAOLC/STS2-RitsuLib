namespace STS2RitsuLib.Content
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Describes an optional card-library compendium filter for a standalone
    ///         <see cref="MegaCrit.Sts2.Core.Models.CardPoolModel" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         描述独立牌池 <see cref="MegaCrit.Sts2.Core.Models.CardPoolModel" /> 的可选卡牌库百科大全筛选器。
    ///     </para>
    /// </summary>
    public sealed class CardLibraryCompendiumSharedPoolFilterRegistration
    {
        /// <summary>
        ///     <para xml:lang="en">ID of the mod that registered this filter.</para>
        ///     <para xml:lang="zh-CN">注册此筛选器的模组 ID。</para>
        /// </summary>
        public required string OwningModId { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Globally unique filter ID containing only ASCII letters, digits, and underscores.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         全局唯一的筛选器 ID，仅可包含 ASCII 字母、数字与下划线。
        ///     </para>
        /// </summary>
        public required string StableId { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Godot resource path of the filter button icon texture.</para>
        ///     <para xml:lang="zh-CN">筛选器按钮图标贴图的 Godot 资源路径。</para>
        /// </summary>
        public required string IconTexturePath { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Concrete card-pool type whose <c>AllCardIds</c> define the cards shown by this filter.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         具体牌池类型；其 <c>AllCardIds</c> 决定此筛选器包含的卡牌。
        ///     </para>
        /// </summary>
        public required Type CardPoolType { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Optional ordered placement preferences. When <see langword="null" /> or empty, the filter is appended
        ///         to the end of the filter strip.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的有序放置偏好。为 <see langword="null" /> 或空时，会将筛选器追加到筛选器条末尾。
        ///     </para>
        /// </summary>
        public IReadOnlyList<CardLibraryCompendiumPlacementRule>? PlacementRules { get; init; }
    }
}

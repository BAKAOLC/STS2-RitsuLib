namespace STS2RitsuLib.Content
{
    /// <summary>
    ///     <para xml:lang="en">Specifies whether a compendium pool filter is inserted before or after its anchor.</para>
    ///     <para xml:lang="zh-CN">指定百科大全牌池筛选器插入到其锚点之前还是之后。</para>
    /// </summary>
    public enum CardLibraryCompendiumFilterInsertRelation
    {
        /// <summary>
        ///     <para xml:lang="en">Inserts immediately before the anchor.</para>
        ///     <para xml:lang="zh-CN">紧接锚点之前插入。</para>
        /// </summary>
        Before,

        /// <summary>
        ///     <para xml:lang="en">Inserts immediately after the anchor.</para>
        ///     <para xml:lang="zh-CN">紧接锚点之后插入。</para>
        /// </summary>
        After,
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Describes one anchor-relative placement preference for a card-library compendium filter. Exactly one
    ///         anchor property must be set.
    ///     </para>
    ///     <para xml:lang="zh-CN">描述卡牌库百科大全筛选器的一项相对锚点放置偏好。必须且仅能设置其中一个锚点属性。</para>
    /// </summary>
    public sealed class CardLibraryCompendiumPlacementRule
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Unique node name of a vanilla pool-filter anchor, such as a constant from
        ///         <see cref="CardLibraryCompendiumVanillaFilterNames" />, or <see langword="null" /> when using
        ///         another anchor type.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         原版牌池筛选器锚点的唯一节点名称（例如 <see cref="CardLibraryCompendiumVanillaFilterNames" /> 中的常量）；
        ///         使用其他锚点类型时为 <see langword="null" />。
        ///     </para>
        /// </summary>
        public string? VanillaFilterAnchorUniqueName { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Public <c>ModelId.Entry</c> of another mod character to use as the anchor, or <see langword="null" />
        ///         when using another anchor type.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         用作锚点的另一模组角色的公共 <c>ModelId.Entry</c>；使用其他锚点类型时为 <see langword="null" />。
        ///     </para>
        /// </summary>
        public string? ModCharacterModelIdEntry { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Stable ID of another registered shared-pool filter to use as the anchor, or <see langword="null" />
        ///         when using another anchor type.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         用作锚点的另一已注册共享牌池筛选器的稳定 ID；使用其他锚点类型时为 <see langword="null" />。
        ///     </para>
        /// </summary>
        public string? ModSharedCompendiumFilterStableId { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Whether this filter is placed immediately before or after the resolved anchor.</para>
        ///     <para xml:lang="zh-CN">此筛选器是放置在已解析锚点紧前方还是紧后方。</para>
        /// </summary>
        public CardLibraryCompendiumFilterInsertRelation Relation { get; init; }

        internal void ThrowIfInvalid()
        {
            var n = (string.IsNullOrWhiteSpace(VanillaFilterAnchorUniqueName) ? 0 : 1)
                    + (string.IsNullOrWhiteSpace(ModCharacterModelIdEntry) ? 0 : 1)
                    + (string.IsNullOrWhiteSpace(ModSharedCompendiumFilterStableId) ? 0 : 1);
            if (n != 1)
                throw new InvalidOperationException(
                    "Each placement rule must set exactly one of VanillaFilterAnchorUniqueName, " +
                    "ModCharacterModelIdEntry, or ModSharedCompendiumFilterStableId.");
        }

        internal static void ThrowIfInvalidRules(IReadOnlyList<CardLibraryCompendiumPlacementRule>? rules)
        {
            if (rules is null)
                return;

            foreach (var r in rules)
                r.ThrowIfInvalid();
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Provides built-in placement rules for mod filters in the card-library compendium.</para>
    ///     <para xml:lang="zh-CN">提供卡牌库百科大全中模组筛选器的内置放置规则。</para>
    /// </summary>
    public static class CardLibraryCompendiumPlacementDefaults
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Default character-filter placement preferences, attempting placement before
        ///         <see cref="CardLibraryCompendiumVanillaFilterNames.ColorlessPool" />, then
        ///         <see cref="CardLibraryCompendiumVanillaFilterNames.AncientsPool" />, then
        ///         <see cref="CardLibraryCompendiumVanillaFilterNames.MiscPool" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         默认的角色筛选器放置偏好：依次尝试放置在 <see cref="CardLibraryCompendiumVanillaFilterNames.ColorlessPool" />、
        ///         <see cref="CardLibraryCompendiumVanillaFilterNames.AncientsPool" /> 与 <see cref="CardLibraryCompendiumVanillaFilterNames.MiscPool" /> 之前。
        ///     </para>
        /// </summary>
        public static IReadOnlyList<CardLibraryCompendiumPlacementRule> DefaultCharacterRowRules { get; } =
        [
            new()
            {
                VanillaFilterAnchorUniqueName = CardLibraryCompendiumVanillaFilterNames.ColorlessPool,
                Relation = CardLibraryCompendiumFilterInsertRelation.Before,
            },
            new()
            {
                VanillaFilterAnchorUniqueName = CardLibraryCompendiumVanillaFilterNames.AncientsPool,
                Relation = CardLibraryCompendiumFilterInsertRelation.Before,
            },
            new()
            {
                VanillaFilterAnchorUniqueName = CardLibraryCompendiumVanillaFilterNames.MiscPool,
                Relation = CardLibraryCompendiumFilterInsertRelation.Before,
            },
        ];
    }
}

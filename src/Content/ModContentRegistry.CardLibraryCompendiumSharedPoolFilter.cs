using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.Content
{
    public sealed partial class ModContentRegistry
    {
        private static readonly List<CardLibraryCompendiumSharedPoolFilterRegistration>
            CardLibraryCompendiumSharedPoolFilters =
                [];

        private static readonly HashSet<string> CardLibraryCompendiumSharedPoolFilterStableIds =
            new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a card-library compendium filter for <typeparamref name="TPool" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <typeparamref name="TPool" /> 注册卡牌库百科大全筛选器。
        ///     </para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Concrete <see cref="CardPoolModel" /> type represented by the filter.</para>
        ///     <para xml:lang="zh-CN">该筛选器对应的具体 <see cref="CardPoolModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="stableId">
        ///     <para xml:lang="en">Globally unique filter ID containing only ASCII letters, digits, and underscores.</para>
        ///     <para xml:lang="zh-CN">全局唯一的筛选器 ID，仅可包含 ASCII 字母、数字与下划线。</para>
        /// </param>
        /// <param name="iconTexturePath">
        ///     <para xml:lang="en">Godot resource path of the filter button icon texture.</para>
        ///     <para xml:lang="zh-CN">筛选器按钮图标贴图的 Godot 资源路径。</para>
        /// </param>
        public void RegisterCardLibraryCompendiumSharedPoolFilter<TPool>(string stableId, string iconTexturePath)
            where TPool : CardPoolModel
        {
            RegisterCardLibraryCompendiumSharedPoolFilter(stableId, iconTexturePath, typeof(TPool), null);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a card-library compendium filter for <typeparamref name="TPool" /> with ordered placement
        ///         preferences.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <typeparamref name="TPool" /> 注册带有有序放置偏好的卡牌库百科大全筛选器。</para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Concrete <see cref="CardPoolModel" /> type represented by the filter.</para>
        ///     <para xml:lang="zh-CN">该筛选器对应的具体 <see cref="CardPoolModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="stableId">
        ///     <para xml:lang="en">Globally unique filter ID containing only ASCII letters, digits, and underscores.</para>
        ///     <para xml:lang="zh-CN">全局唯一的筛选器 ID，仅可包含 ASCII 字母、数字与下划线。</para>
        /// </param>
        /// <param name="iconTexturePath">
        ///     <para xml:lang="en">Godot resource path of the filter button icon texture.</para>
        ///     <para xml:lang="zh-CN">筛选器按钮图标贴图的 Godot 资源路径。</para>
        /// </param>
        /// <param name="placementRules">
        ///     <para xml:lang="en">
        ///         Optional ordered placement preferences. When <see langword="null" /> or empty, the filter is appended
        ///         to the end of the filter strip.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的有序放置偏好；为 <see langword="null" /> 或空时追加到筛选器条末尾。</para>
        /// </param>
        public void RegisterCardLibraryCompendiumSharedPoolFilter<TPool>(
            string stableId,
            string iconTexturePath,
            IReadOnlyList<CardLibraryCompendiumPlacementRule>? placementRules)
            where TPool : CardPoolModel
        {
            RegisterCardLibraryCompendiumSharedPoolFilter(stableId, iconTexturePath, typeof(TPool), placementRules);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a card-library compendium filter for <paramref name="cardPoolType" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <paramref name="cardPoolType" /> 注册卡牌库百科大全筛选器。
        ///     </para>
        /// </summary>
        /// <param name="stableId">
        ///     <para xml:lang="en">Globally unique filter ID containing only ASCII letters, digits, and underscores.</para>
        ///     <para xml:lang="zh-CN">全局唯一的筛选器 ID，仅可包含 ASCII 字母、数字与下划线。</para>
        /// </param>
        /// <param name="iconTexturePath">
        ///     <para xml:lang="en">Godot resource path of the filter button icon texture.</para>
        ///     <para xml:lang="zh-CN">筛选器按钮图标贴图的 Godot 资源路径。</para>
        /// </param>
        /// <param name="cardPoolType">
        ///     <para xml:lang="en">Concrete <see cref="CardPoolModel" /> type represented by the filter.</para>
        ///     <para xml:lang="zh-CN">该筛选器对应的具体 <see cref="CardPoolModel" /> 类型。</para>
        /// </param>
        public void RegisterCardLibraryCompendiumSharedPoolFilter(string stableId, string iconTexturePath,
            Type cardPoolType)
        {
            RegisterCardLibraryCompendiumSharedPoolFilter(stableId, iconTexturePath, cardPoolType, null);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a card-library compendium filter for <paramref name="cardPoolType" /> with ordered placement
        ///         preferences.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <paramref name="cardPoolType" /> 注册带有有序放置偏好的卡牌库百科大全筛选器。</para>
        /// </summary>
        /// <param name="stableId">
        ///     <para xml:lang="en">Globally unique filter ID containing only ASCII letters, digits, and underscores.</para>
        ///     <para xml:lang="zh-CN">全局唯一的筛选器 ID，仅可包含 ASCII 字母、数字与下划线。</para>
        /// </param>
        /// <param name="iconTexturePath">
        ///     <para xml:lang="en">Godot resource path of the filter button icon texture.</para>
        ///     <para xml:lang="zh-CN">筛选器按钮图标贴图的 Godot 资源路径。</para>
        /// </param>
        /// <param name="cardPoolType">
        ///     <para xml:lang="en">Concrete <see cref="CardPoolModel" /> type represented by the filter.</para>
        ///     <para xml:lang="zh-CN">该筛选器对应的具体 <see cref="CardPoolModel" /> 类型。</para>
        /// </param>
        /// <param name="placementRules">
        ///     <para xml:lang="en">
        ///         Optional ordered placement preferences. When <see langword="null" /> or empty, the filter is appended
        ///         to the end of the filter strip.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的有序放置偏好；为 <see langword="null" /> 或空时追加到筛选器条末尾。</para>
        /// </param>
        public void RegisterCardLibraryCompendiumSharedPoolFilter(string stableId, string iconTexturePath,
            Type cardPoolType,
            IReadOnlyList<CardLibraryCompendiumPlacementRule>? placementRules)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(stableId);
            ArgumentException.ThrowIfNullOrWhiteSpace(iconTexturePath);
            ArgumentNullException.ThrowIfNull(cardPoolType);
            ThrowIfInvalidCompendiumSharedPoolFilterStableId(stableId);
            EnsureModelType(cardPoolType, typeof(CardPoolModel), nameof(cardPoolType));
            CardLibraryCompendiumPlacementRule.ThrowIfInvalidRules(placementRules);

            lock (SyncRoot)
            {
                EnsureMutable("register card library compendium shared pool filter");
                if (!CardLibraryCompendiumSharedPoolFilterStableIds.Add(stableId))
                    throw new InvalidOperationException(
                        $"Duplicate card library compendium shared pool filter stable id: '{stableId}'.");

                CardLibraryCompendiumSharedPoolFilters.Add(new()
                {
                    OwningModId = ModId,
                    StableId = stableId,
                    IconTexturePath = iconTexturePath,
                    CardPoolType = cardPoolType,
                    PlacementRules = placementRules is { Count: > 0 } ? placementRules : null,
                });
            }

            _logger.Info(
                $"[Content] Registered card library compendium shared pool filter '{stableId}' -> {cardPoolType.Name}");
        }

        internal static IReadOnlyList<CardLibraryCompendiumSharedPoolFilterRegistration>
            GetCardLibraryCompendiumSharedPoolFilters()
        {
            lock (SyncRoot)
            {
                return [.. CardLibraryCompendiumSharedPoolFilters];
            }
        }

        private static void ThrowIfInvalidCompendiumSharedPoolFilterStableId(string stableId)
        {
            if (stableId.Any(c => !char.IsAsciiLetter(c) && !char.IsAsciiDigit(c) && c != '_'))
                throw new ArgumentException(
                    "Stable id must contain only ASCII letters, digits, or underscores (safe for Godot node names).",
                    nameof(stableId));
        }
    }
}

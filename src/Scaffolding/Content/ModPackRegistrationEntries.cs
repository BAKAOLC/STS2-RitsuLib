using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Timeline;
using STS2RitsuLib.Content;
using STS2RitsuLib.Timeline;
using STS2RitsuLib.Timeline.Scaffolding;
using STS2RitsuLib.Unlocks;

namespace STS2RitsuLib.Scaffolding.Content
{
    internal static class ModEpochGatedContentPackHelper
    {
        internal static void ApplyExplicitTypes<TEpoch>(ModContentPackContext context, IReadOnlyList<Type> cardTypes,
            IReadOnlyList<Type> relicTypes) where TEpoch : EpochModel, new()
        {
            ApplyExplicitTypes(typeof(TEpoch), context, cardTypes, relicTypes);
        }

        internal static void ApplyExplicitTypes(Type epochType, ModContentPackContext context,
            IReadOnlyList<Type> cardTypes, IReadOnlyList<Type> relicTypes)
        {
            var cards = SnapshotConcreteModelTypes<CardModel>(cardTypes ?? [], nameof(cardTypes));
            var relics = SnapshotConcreteModelTypes<RelicModel>(relicTypes ?? [], nameof(relicTypes));
            if (cards.Count == 0 && relics.Count == 0)
                throw new ArgumentException(
                    $"Epoch gated content for '{epochType.Name}' needs at least one card or relic type.");

            var epochId = ModTimelineRegistry.GetEpochId(epochType);
            ModEpochGatedContentRegistry.Register(context.ModId, epochId, cards, relics);
            foreach (var t in cards)
                context.Unlocks.RequireEpoch(t, epochId);
            foreach (var t in relics)
                context.Unlocks.RequireEpoch(t, epochId);
        }

        internal static void ApplyRelicsFromPool<TEpoch, TRelicPool>(ModContentPackContext context)
            where TEpoch : EpochModel, new()
            where TRelicPool : RelicPoolModel
        {
            ApplyRelicsFromPool(typeof(TEpoch), typeof(TRelicPool), context);
        }

        internal static void ApplyRelicsFromPool(Type epochType, Type relicPoolType, ModContentPackContext context)
        {
            var types = ModContentRegistry.GetRegisteredModelsInPool(context.ModId, relicPoolType)
                .Where(static t => typeof(RelicModel).IsAssignableFrom(t))
                .ToArray();
            if (types.Length == 0)
                throw new InvalidOperationException(
                    $"Epoch gated relics: no relic types in pool '{relicPoolType.Name}' for mod '{context.ModId}'.");

            var epochId = ModTimelineRegistry.GetEpochId(epochType);
            ModEpochGatedContentRegistry.Register(context.ModId, epochId, null, types);
            foreach (var t in types)
                context.Unlocks.RequireEpoch(t, epochId);
        }

        internal static void ApplyCardsFromPool<TEpoch, TCardPool>(ModContentPackContext context)
            where TEpoch : EpochModel, new()
            where TCardPool : CardPoolModel
        {
            ApplyCardsFromPool(typeof(TEpoch), typeof(TCardPool), context);
        }

        internal static void ApplyCardsFromPool(Type epochType, Type cardPoolType, ModContentPackContext context)
        {
            var types = ModContentRegistry.GetRegisteredModelsInPool(context.ModId, cardPoolType)
                .Where(static t => typeof(CardModel).IsAssignableFrom(t))
                .ToArray();
            if (types.Length == 0)
                throw new InvalidOperationException(
                    $"Epoch gated cards: no card types in pool '{cardPoolType.Name}' for mod '{context.ModId}'.");

            var epochId = ModTimelineRegistry.GetEpochId(epochType);
            ModEpochGatedContentRegistry.Register(context.ModId, epochId, types, null);
            foreach (var t in types)
                context.Unlocks.RequireEpoch(t, epochId);
        }

        internal static void ApplyRequireAllPoolCards<TEpoch, TPool>(ModContentPackContext context)
            where TEpoch : EpochModel, new()
            where TPool : CardPoolModel
        {
            ApplyRequireAllPoolCards(typeof(TEpoch), typeof(TPool), context);
        }

        internal static void ApplyRequireAllPoolCards(Type epochType, Type poolType, ModContentPackContext context)
        {
            var epochId = ModTimelineRegistry.GetEpochId(epochType);
            foreach (var t in ModContentRegistry.GetRegisteredModelsInPool(context.ModId, poolType))
                if (typeof(CardModel).IsAssignableFrom(t))
                    context.Unlocks.RequireEpochIfUnset(t, epochId);
        }

        internal static void ApplyRequireAllPoolRelics<TEpoch, TPool>(ModContentPackContext context)
            where TEpoch : EpochModel, new()
            where TPool : RelicPoolModel
        {
            ApplyRequireAllPoolRelics(typeof(TEpoch), typeof(TPool), context);
        }

        internal static void ApplyRequireAllPoolRelics(Type epochType, Type poolType, ModContentPackContext context)
        {
            var epochId = ModTimelineRegistry.GetEpochId(epochType);
            foreach (var t in ModContentRegistry.GetRegisteredModelsInPool(context.ModId, poolType))
                if (typeof(RelicModel).IsAssignableFrom(t))
                    context.Unlocks.RequireEpochIfUnset(t, epochId);
        }

        internal static void ApplyRequireAllPoolPotions<TEpoch, TPool>(ModContentPackContext context)
            where TEpoch : EpochModel, new()
            where TPool : PotionPoolModel
        {
            ApplyRequireAllPoolPotions(typeof(TEpoch), typeof(TPool), context);
        }

        internal static void ApplyRequireAllPoolPotions(Type epochType, Type poolType, ModContentPackContext context)
        {
            var epochId = ModTimelineRegistry.GetEpochId(epochType);
            foreach (var t in ModContentRegistry.GetRegisteredModelsInPool(context.ModId, poolType))
                if (typeof(PotionModel).IsAssignableFrom(t))
                    context.Unlocks.RequireEpochIfUnset(t, epochId);
        }

        internal static void ApplyExplicitPotions<TEpoch>(ModContentPackContext context, IReadOnlyList<Type> types)
            where TEpoch : EpochModel, new()
        {
            ApplyExplicitPotions(typeof(TEpoch), context, types);
        }

        internal static void ApplyExplicitPotions(Type epochType, ModContentPackContext context,
            IReadOnlyList<Type> types)
        {
            var potions = SnapshotConcreteModelTypes<PotionModel>(types, nameof(types));
            if (potions.Count == 0)
                throw new ArgumentException(
                    $"Epoch potion gating for '{epochType.Name}' needs at least one potion type.");

            var epochId = ModTimelineRegistry.GetEpochId(epochType);
            foreach (var t in potions)
                context.Unlocks.RequireEpoch(t, epochId);
        }

        private static IReadOnlyList<Type> SnapshotConcreteModelTypes<TModel>(
            IReadOnlyList<Type> types,
            string paramName)
            where TModel : AbstractModel
        {
            ArgumentNullException.ThrowIfNull(types, paramName);

            var snapshot = types.ToArray();
            foreach (var type in snapshot)
                if (type == null || type.IsAbstract || type.IsInterface || type.ContainsGenericParameters ||
                    !typeof(TModel).IsAssignableFrom(type))
                    throw new ArgumentException(
                        $"Type '{type?.FullName ?? "<null>"}' must be a closed concrete " +
                        $"{typeof(TModel).Name} subtype.",
                        paramName);

            return Array.AsReadOnly(snapshot);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Registers the <typeparamref name="TEpoch" /> <see cref="EpochModel" /> type with the base game's epoch
    ///         discovery.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         将 <see cref="EpochModel" /> 类型 <typeparamref name="TEpoch" /> 注册到游戏本体的历史节点发现流程。
    ///     </para>
    /// </summary>
    /// <typeparam name="TEpoch">
    ///     <para xml:lang="en">The epoch model type to register.</para>
    ///     <para xml:lang="zh-CN">要注册的历史节点模型类型。</para>
    /// </typeparam>
    public sealed class EpochPackEntry<TEpoch> : IModContentPackEntry
        where TEpoch : EpochModel, new()
    {
        /// <inheritdoc />
        public void Apply(ModContentPackContext context)
        {
            context.Timeline.RegisterEpoch<TEpoch>();
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Registers the <typeparamref name="TStory" /> <see cref="StoryModel" /> type with the base game's story
    ///         discovery.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         将 <see cref="StoryModel" /> 类型 <typeparamref name="TStory" /> 注册到游戏本体的故事发现流程。
    ///     </para>
    /// </summary>
    /// <typeparam name="TStory">
    ///     <para xml:lang="en">The story model type to register.</para>
    ///     <para xml:lang="zh-CN">要注册的故事模型类型。</para>
    /// </typeparam>
    public sealed class StoryPackEntry<TStory> : IModContentPackEntry
        where TStory : StoryModel, new()
    {
        /// <inheritdoc />
        public void Apply(ModContentPackContext context)
        {
            context.Timeline.RegisterStory<TStory>();
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Registers <typeparamref name="TEpoch" /> and appends it to the <typeparamref name="TStory" /> story column.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         注册历史节点 <typeparamref name="TEpoch" />，并将其追加到故事 <typeparamref name="TStory" /> 所属列。
    ///     </para>
    /// </summary>
    /// <typeparam name="TStory">
    ///     <para xml:lang="en">The story model type whose timeline column receives the epoch.</para>
    ///     <para xml:lang="zh-CN">接收该历史节点的时间线故事列对应的故事模型类型。</para>
    /// </typeparam>
    /// <typeparam name="TEpoch">
    ///     <para xml:lang="en">The epoch model type to register and append.</para>
    ///     <para xml:lang="zh-CN">要注册并追加的历史节点模型类型。</para>
    /// </typeparam>
    public sealed class StoryEpochPackEntry<TStory, TEpoch> : IModContentPackEntry
        where TStory : StoryModel, new()
        where TEpoch : EpochModel, new()
    {
        /// <inheritdoc />
        public void Apply(ModContentPackContext context)
        {
            context.Timeline.RegisterStoryEpoch<TStory, TEpoch>();
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Content-pack entry that registers an epoch requirement via
    ///         <see cref="ModUnlockRegistry.RequireEpoch{TModel, TEpoch}" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         通过 <see cref="ModUnlockRegistry.RequireEpoch{TModel, TEpoch}" /> 注册历史节点解锁要求的内容包条目。
    ///     </para>
    /// </summary>
    /// <typeparam name="TModel">
    ///     <para xml:lang="en">The model type kept locked until the epoch is obtained or revealed.</para>
    ///     <para xml:lang="zh-CN">在获得或揭示该历史节点前保持锁定的模型类型。</para>
    /// </typeparam>
    /// <typeparam name="TEpoch">
    ///     <para xml:lang="en">The required epoch model type.</para>
    ///     <para xml:lang="zh-CN">作为解锁前置条件的历史节点模型类型。</para>
    /// </typeparam>
    public sealed class RequireEpochPackEntry<TModel, TEpoch> : IModContentPackEntry
        where TModel : AbstractModel
        where TEpoch : EpochModel, new()
    {
        /// <inheritdoc />
        public void Apply(ModContentPackContext context)
        {
            context.Unlocks.RequireEpoch<TModel, TEpoch>();
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Requires <typeparamref name="TEpoch" /> for every card type returned by
    ///         <see cref="CardUnlockEpochTemplate.EnumerateUnlockCardTypes" />. To declare card lists only in the
    ///         content pack, prefer <see cref="TimelineColumnPackEntry{TStory}" /> with
    ///         <see cref="PackDeclaredCardUnlockEpochTemplate" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         要求 <see cref="CardUnlockEpochTemplate.EnumerateUnlockCardTypes" /> 返回的每种卡牌类型均需解锁历史节点
    ///         <typeparamref name="TEpoch" />。若只想在内容包中声明卡牌列表，请优先将
    ///         <see cref="TimelineColumnPackEntry{TStory}" /> 与 <see cref="PackDeclaredCardUnlockEpochTemplate" />
    ///         配合使用。
    ///     </para>
    /// </summary>
    /// <typeparam name="TEpoch">
    ///     <para xml:lang="en">The card-unlock epoch template type whose declared card types will require it.</para>
    ///     <para xml:lang="zh-CN">提供待绑定卡牌列表的卡牌解锁历史节点模板类型。</para>
    /// </typeparam>
    public sealed class BindCardUnlockEpochPackEntry<TEpoch> : IModContentPackEntry
        where TEpoch : CardUnlockEpochTemplate, new()
    {
        /// <inheritdoc />
        public void Apply(ModContentPackContext context)
        {
            var epoch = new TEpoch();
            var id = epoch.Id;
            foreach (var t in epoch.EnumerateUnlockCardTypes())
                context.Unlocks.RequireEpoch(t, id);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Requires <typeparamref name="TEpoch" /> for every relic type returned by
    ///         <see cref="RelicUnlockEpochTemplate.EnumerateUnlockRelicTypes" />. To declare relic lists only in the
    ///         content pack, prefer <see cref="TimelineColumnPackEntry{TStory}" /> with
    ///         <see cref="PackDeclaredRelicUnlockEpochTemplate" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         要求 <see cref="RelicUnlockEpochTemplate.EnumerateUnlockRelicTypes" /> 返回的每种遗物类型均需解锁历史节点
    ///         <typeparamref name="TEpoch" />。若只想在内容包中声明遗物列表，请优先将
    ///         <see cref="TimelineColumnPackEntry{TStory}" /> 与 <see cref="PackDeclaredRelicUnlockEpochTemplate" />
    ///         配合使用。
    ///     </para>
    /// </summary>
    /// <typeparam name="TEpoch">
    ///     <para xml:lang="en">The relic-unlock epoch template type whose declared relic types will require it.</para>
    ///     <para xml:lang="zh-CN">提供待绑定遗物列表的遗物解锁历史节点模板类型。</para>
    /// </typeparam>
    public sealed class BindRelicUnlockEpochPackEntry<TEpoch> : IModContentPackEntry
        where TEpoch : RelicUnlockEpochTemplate, new()
    {
        /// <inheritdoc />
        public void Apply(ModContentPackContext context)
        {
            var epoch = new TEpoch();
            var id = epoch.Id;
            foreach (var t in epoch.EnumerateUnlockRelicTypes())
                context.Unlocks.RequireEpoch(t, id);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Content-pack entry that registers a post-run unlock rule via
    ///         <see cref="ModUnlockRegistry.UnlockEpochAfterRunAs{TCharacter, TEpoch}" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         通过 <see cref="ModUnlockRegistry.UnlockEpochAfterRunAs{TCharacter, TEpoch}" /> 注册单局结束后历史节点解锁规则的
    ///         内容包条目。
    ///     </para>
    /// </summary>
    /// <typeparam name="TCharacter">
    ///     <para xml:lang="en">The character model type that must complete a non-abandoned run.</para>
    ///     <para xml:lang="zh-CN">需要完成未放弃的一局游戏的角色模型类型。</para>
    /// </typeparam>
    /// <typeparam name="TEpoch">
    ///     <para xml:lang="en">The epoch model type granted when the condition is met.</para>
    ///     <para xml:lang="zh-CN">满足条件后授予的历史节点模型类型。</para>
    /// </typeparam>
    public sealed class UnlockEpochAfterRunAsPackEntry<TCharacter, TEpoch> : IModContentPackEntry
        where TCharacter : CharacterModel
        where TEpoch : EpochModel, new()
    {
        /// <inheritdoc />
        public void Apply(ModContentPackContext context)
        {
            context.Unlocks.UnlockEpochAfterRunAs<TCharacter, TEpoch>();
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Content-pack entry that registers a victory unlock rule via
    ///         <see cref="ModUnlockRegistry.UnlockEpochAfterWinAs{TCharacter, TEpoch}" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         通过 <see cref="ModUnlockRegistry.UnlockEpochAfterWinAs{TCharacter, TEpoch}" /> 注册获胜后历史节点解锁规则的
    ///         内容包条目。
    ///     </para>
    /// </summary>
    /// <typeparam name="TCharacter">
    ///     <para xml:lang="en">The character model type that must win a run.</para>
    ///     <para xml:lang="zh-CN">需要赢得一局游戏的角色模型类型。</para>
    /// </typeparam>
    /// <typeparam name="TEpoch">
    ///     <para xml:lang="en">The epoch model type granted on victory.</para>
    ///     <para xml:lang="zh-CN">获胜后授予的历史节点模型类型。</para>
    /// </typeparam>
    public sealed class UnlockEpochAfterWinAsPackEntry<TCharacter, TEpoch> : IModContentPackEntry
        where TCharacter : CharacterModel
        where TEpoch : EpochModel, new()
    {
        /// <inheritdoc />
        public void Apply(ModContentPackContext context)
        {
            context.Unlocks.UnlockEpochAfterWinAs<TCharacter, TEpoch>();
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Content-pack entry that registers an Ascension-victory unlock rule via
    ///         <see cref="ModUnlockRegistry.UnlockEpochAfterAscensionWin{TCharacter, TEpoch}" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         通过 <see cref="ModUnlockRegistry.UnlockEpochAfterAscensionWin{TCharacter, TEpoch}" />
    ///         注册进阶获胜历史节点解锁规则的内容包条目。
    ///     </para>
    /// </summary>
    /// <typeparam name="TCharacter">
    ///     <para xml:lang="en">The character model type that must win at the required Ascension level.</para>
    ///     <para xml:lang="zh-CN">需要在指定进阶等级获胜的角色模型类型。</para>
    /// </typeparam>
    /// <typeparam name="TEpoch">
    ///     <para xml:lang="en">The epoch model type granted when the condition is met.</para>
    ///     <para xml:lang="zh-CN">满足条件后授予的历史节点模型类型。</para>
    /// </typeparam>
    public sealed class UnlockEpochAfterAscensionWinPackEntry<TCharacter, TEpoch> : IModContentPackEntry
        where TCharacter : CharacterModel
        where TEpoch : EpochModel, new()
    {
        private readonly int _ascensionLevel;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Initializes a new entry requiring a victory at or above the specified Ascension level.
        ///     </para>
        ///     <para xml:lang="zh-CN">初始化要求在指定或更高进阶等级获胜的条目。</para>
        /// </summary>
        /// <param name="ascensionLevel">
        ///     <para xml:lang="en">The minimum non-negative Ascension level required to unlock the epoch.</para>
        ///     <para xml:lang="zh-CN">解锁该历史节点所需的最低进阶等级（非负整数）。</para>
        /// </param>
        public UnlockEpochAfterAscensionWinPackEntry(int ascensionLevel)
        {
            _ascensionLevel = ascensionLevel;
        }

        /// <inheritdoc />
        public void Apply(ModContentPackContext context)
        {
            context.Unlocks.UnlockEpochAfterAscensionWin<TCharacter, TEpoch>(_ascensionLevel);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Content-pack entry that registers a run-count unlock rule via
    ///         <see cref="ModUnlockRegistry.UnlockEpochAfterRunCount{TEpoch}" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         通过 <see cref="ModUnlockRegistry.UnlockEpochAfterRunCount{TEpoch}" /> 注册按游戏局数解锁历史节点规则的
    ///         内容包条目。
    ///     </para>
    /// </summary>
    /// <typeparam name="TEpoch">
    ///     <para xml:lang="en">The epoch model type granted once the run-count threshold is reached.</para>
    ///     <para xml:lang="zh-CN">达到游戏局数阈值后授予的历史节点模型类型。</para>
    /// </typeparam>
    public sealed class UnlockEpochAfterRunCountPackEntry<TEpoch> : IModContentPackEntry
        where TEpoch : EpochModel, new()
    {
        private readonly bool _requireVictory;
        private readonly int _requiredRuns;

        /// <summary>
        ///     <para xml:lang="en">Initializes a new entry with the specified run-count threshold.</para>
        ///     <para xml:lang="zh-CN">初始化采用指定游戏局数阈值的条目。</para>
        /// </summary>
        /// <param name="requiredRuns">
        ///     <para xml:lang="en">The minimum total number of recorded runs required (at least <c>1</c>).</para>
        ///     <para xml:lang="zh-CN">要求记录的总游戏局数下限（至少为 <c>1</c>）。</para>
        /// </param>
        /// <param name="requireVictory">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, the run that meets or exceeds <paramref name="requiredRuns" /> must also
        ///         be a victory. Defaults to <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时，达到或超过 <paramref name="requiredRuns" /> 的该局游戏还必须取得胜利；默认为
        ///         <see langword="false" />。
        ///     </para>
        /// </param>
        public UnlockEpochAfterRunCountPackEntry(int requiredRuns, bool requireVictory = false)
        {
            _requiredRuns = requiredRuns;
            _requireVictory = requireVictory;
        }

        /// <inheritdoc />
        public void Apply(ModContentPackContext context)
        {
            context.Unlocks.UnlockEpochAfterRunCount<TEpoch>(_requiredRuns, _requireVictory);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Content-pack entry that registers an elite-victory unlock rule via
    ///         <see cref="ModUnlockRegistry.UnlockEpochAfterEliteVictories{TCharacter, TEpoch}" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         通过 <see cref="ModUnlockRegistry.UnlockEpochAfterEliteVictories{TCharacter, TEpoch}" />
    ///         注册精英战胜次数历史节点解锁规则的内容包条目。
    ///     </para>
    /// </summary>
    /// <typeparam name="TCharacter">
    ///     <para xml:lang="en">The character model type whose elite victories are counted.</para>
    ///     <para xml:lang="zh-CN">统计精英战胜次数的角色模型类型。</para>
    /// </typeparam>
    /// <typeparam name="TEpoch">
    ///     <para xml:lang="en">The epoch model type granted once the threshold is reached.</para>
    ///     <para xml:lang="zh-CN">达到阈值后授予的历史节点模型类型。</para>
    /// </typeparam>
    public sealed class UnlockEpochAfterEliteVictoriesPackEntry<TCharacter, TEpoch> : IModContentPackEntry
        where TCharacter : CharacterModel
        where TEpoch : EpochModel, new()
    {
        private readonly int _requiredEliteWins;

        /// <summary>
        ///     <para xml:lang="en">Initializes a new entry with the specified elite-victory threshold.</para>
        ///     <para xml:lang="zh-CN">初始化采用指定精英战胜次数阈值的条目。</para>
        /// </summary>
        /// <param name="requiredEliteWins">
        ///     <para xml:lang="en">
        ///         The required number of elite victories (at least <c>1</c>). Defaults to <c>15</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">要求战胜精英的次数（至少为 <c>1</c>），默认为 <c>15</c>。</para>
        /// </param>
        public UnlockEpochAfterEliteVictoriesPackEntry(int requiredEliteWins = 15)
        {
            _requiredEliteWins = requiredEliteWins;
        }

        /// <inheritdoc />
        public void Apply(ModContentPackContext context)
        {
            context.Unlocks.UnlockEpochAfterEliteVictories<TCharacter, TEpoch>(_requiredEliteWins);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Content-pack entry that registers a boss-victory unlock rule via
    ///         <see cref="ModUnlockRegistry.UnlockEpochAfterBossVictories{TCharacter, TEpoch}" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         通过 <see cref="ModUnlockRegistry.UnlockEpochAfterBossVictories{TCharacter, TEpoch}" />
    ///         注册首领战胜次数历史节点解锁规则的内容包条目。
    ///     </para>
    /// </summary>
    /// <typeparam name="TCharacter">
    ///     <para xml:lang="en">The character model type whose boss victories are counted.</para>
    ///     <para xml:lang="zh-CN">统计首领战胜次数的角色模型类型。</para>
    /// </typeparam>
    /// <typeparam name="TEpoch">
    ///     <para xml:lang="en">The epoch model type granted once the threshold is reached.</para>
    ///     <para xml:lang="zh-CN">达到阈值后授予的历史节点模型类型。</para>
    /// </typeparam>
    public sealed class UnlockEpochAfterBossVictoriesPackEntry<TCharacter, TEpoch> : IModContentPackEntry
        where TCharacter : CharacterModel
        where TEpoch : EpochModel, new()
    {
        private readonly int _requiredBossWins;

        /// <summary>
        ///     <para xml:lang="en">Initializes a new entry with the specified boss-victory threshold.</para>
        ///     <para xml:lang="zh-CN">初始化采用指定首领战胜次数阈值的条目。</para>
        /// </summary>
        /// <param name="requiredBossWins">
        ///     <para xml:lang="en">
        ///         The required number of boss victories (at least <c>1</c>). Defaults to <c>15</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">要求战胜首领的次数（至少为 <c>1</c>），默认为 <c>15</c>。</para>
        /// </param>
        public UnlockEpochAfterBossVictoriesPackEntry(int requiredBossWins = 15)
        {
            _requiredBossWins = requiredBossWins;
        }

        /// <inheritdoc />
        public void Apply(ModContentPackContext context)
        {
            context.Unlocks.UnlockEpochAfterBossVictories<TCharacter, TEpoch>(_requiredBossWins);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Content-pack entry that registers an Ascension 1 victory unlock rule via
    ///         <see cref="ModUnlockRegistry.UnlockEpochAfterAscensionOneWin{TCharacter, TEpoch}" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         通过 <see cref="ModUnlockRegistry.UnlockEpochAfterAscensionOneWin{TCharacter, TEpoch}" />
    ///         注册进阶 1 获胜后历史节点解锁规则的内容包条目。
    ///     </para>
    /// </summary>
    /// <typeparam name="TCharacter">
    ///     <para xml:lang="en">The character model type that must win an Ascension 1 run.</para>
    ///     <para xml:lang="zh-CN">需要赢得进阶 1 一局游戏的角色模型类型。</para>
    /// </typeparam>
    /// <typeparam name="TEpoch">
    ///     <para xml:lang="en">The epoch model type granted after the Ascension 1 victory.</para>
    ///     <para xml:lang="zh-CN">赢得进阶 1 后授予的历史节点模型类型。</para>
    /// </typeparam>
    public sealed class UnlockEpochAfterAscensionOneWinPackEntry<TCharacter, TEpoch> : IModContentPackEntry
        where TCharacter : CharacterModel
        where TEpoch : EpochModel, new()
    {
        /// <inheritdoc />
        public void Apply(ModContentPackContext context)
        {
            context.Unlocks.UnlockEpochAfterAscensionOneWin<TCharacter, TEpoch>();
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Content-pack entry that registers an Ascension-reveal rule via
    ///         <see cref="ModUnlockRegistry.RevealAscensionAfterEpoch{TCharacter, TEpoch}" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         通过 <see cref="ModUnlockRegistry.RevealAscensionAfterEpoch{TCharacter, TEpoch}" />
    ///         注册进阶界面显示规则的内容包条目。
    ///     </para>
    /// </summary>
    /// <typeparam name="TCharacter">
    ///     <para xml:lang="en">The character model type whose Ascension UI is revealed.</para>
    ///     <para xml:lang="zh-CN">要显示进阶界面的角色模型类型。</para>
    /// </typeparam>
    /// <typeparam name="TEpoch">
    ///     <para xml:lang="en">The epoch model type that must be revealed first.</para>
    ///     <para xml:lang="zh-CN">显示进阶界面前必须先揭示的历史节点模型类型。</para>
    /// </typeparam>
    public sealed class RevealAscensionAfterEpochPackEntry<TCharacter, TEpoch> : IModContentPackEntry
        where TCharacter : CharacterModel
        where TEpoch : EpochModel, new()
    {
        /// <inheritdoc />
        public void Apply(ModContentPackContext context)
        {
            context.Unlocks.RevealAscensionAfterEpoch<TCharacter, TEpoch>();
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Content-pack entry that registers a post-run character-unlock rule via
    ///         <see cref="ModUnlockRegistry.UnlockCharacterAfterRunAs{TCharacter, TEpoch}" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         通过 <see cref="ModUnlockRegistry.UnlockCharacterAfterRunAs{TCharacter, TEpoch}" />
    ///         注册单局结束后角色解锁规则的内容包条目。
    ///     </para>
    /// </summary>
    /// <typeparam name="TCharacter">
    ///     <para xml:lang="en">The character model type whose completed run triggers the character-unlock epoch.</para>
    ///     <para xml:lang="zh-CN">完成一局游戏后触发角色解锁历史节点的角色模型类型。</para>
    /// </typeparam>
    /// <typeparam name="TEpoch">
    ///     <para xml:lang="en">The character-unlock epoch model type granted after the run.</para>
    ///     <para xml:lang="zh-CN">单局结束后授予的角色解锁历史节点模型类型。</para>
    /// </typeparam>
    public sealed class UnlockCharacterAfterRunAsPackEntry<TCharacter, TEpoch> : IModContentPackEntry
        where TCharacter : CharacterModel
        where TEpoch : EpochModel, new()
    {
        /// <inheritdoc />
        public void Apply(ModContentPackContext context)
        {
            context.Unlocks.UnlockCharacterAfterRunAs<TCharacter, TEpoch>();
        }
    }
}

using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.Content
{
    public sealed partial class ModContentRegistry
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Generates and registers a placeholder card in <typeparamref name="TPool" /> using
        ///         <paramref name="stableEntryStem" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用 <paramref name="stableEntryStem" /> 生成占位卡牌并注册到 <typeparamref name="TPool" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Concrete <see cref="CardPoolModel" /> type to register the placeholder card into.</para>
        ///     <para xml:lang="zh-CN">要注册占位卡牌的具体 <see cref="CardPoolModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="stableEntryStem">
        ///     <para xml:lang="en">Author-chosen stem used to construct the card's stable public entry.</para>
        ///     <para xml:lang="zh-CN">用于构造该卡牌稳定公共条目的自定义词干。</para>
        /// </param>
        /// <param name="descriptor">
        ///     <para xml:lang="en">Model metadata controlling the generated placeholder card's cost, type, rarity, target, and library visibility.</para>
        ///     <para xml:lang="zh-CN">控制所生成占位卡牌费用、类型、稀有度、目标及卡牌库可见性的模型描述。</para>
        /// </param>
        public void RegisterPlaceholderCard<TPool>(string stableEntryStem,
            PlaceholderCardDescriptor descriptor = default)
            where TPool : CardPoolModel
        {
            RegisterPlaceholderCard<TPool>(ModelPublicEntryOptions.FromStem(stableEntryStem), descriptor);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Generates and registers a placeholder card in <typeparamref name="TPool" /> using
        ///         <paramref name="publicEntry" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">使用 <paramref name="publicEntry" /> 生成占位卡牌并注册到 <typeparamref name="TPool" />。</para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Concrete <see cref="CardPoolModel" /> type to register the placeholder card into.</para>
        ///     <para xml:lang="zh-CN">要注册占位卡牌的具体 <see cref="CardPoolModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="publicEntry">
        ///     <para xml:lang="en">Public entry options defining the generated card's stable <see cref="ModelDb" /> ID.</para>
        ///     <para xml:lang="zh-CN">定义所生成卡牌稳定 <see cref="ModelDb" /> ID 的公共条目选项。</para>
        /// </param>
        /// <param name="descriptor">
        ///     <para xml:lang="en">Model metadata controlling the generated placeholder card's properties.</para>
        ///     <para xml:lang="zh-CN">控制所生成占位卡牌属性的模型描述。</para>
        /// </param>
        public void RegisterPlaceholderCard<TPool>(ModelPublicEntryOptions publicEntry,
            PlaceholderCardDescriptor descriptor)
            where TPool : CardPoolModel
        {
            var emitted = PlaceholderModelTypeEmitter.EmitCardType(ModId, in descriptor);
            RegisterPoolModel(
                typeof(TPool),
                emitted,
                typeof(CardPoolModel),
                typeof(CardModel),
                "card",
                publicEntry);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Generates and registers a placeholder relic in <typeparamref name="TPool" /> using
        ///         <paramref name="stableEntryStem" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用 <paramref name="stableEntryStem" /> 生成占位遗物并注册到 <typeparamref name="TPool" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Concrete <see cref="RelicPoolModel" /> type to register the placeholder relic into.</para>
        ///     <para xml:lang="zh-CN">要注册占位遗物的具体 <see cref="RelicPoolModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="stableEntryStem">
        ///     <para xml:lang="en">Author-chosen stem used to construct the relic's stable public entry.</para>
        ///     <para xml:lang="zh-CN">用于构造该遗物稳定公共条目的自定义词干。</para>
        /// </param>
        /// <param name="descriptor">
        ///     <para xml:lang="en">Model metadata controlling the generated placeholder relic's properties.</para>
        ///     <para xml:lang="zh-CN">控制所生成占位遗物属性的模型描述。</para>
        /// </param>
        public void RegisterPlaceholderRelic<TPool>(string stableEntryStem,
            PlaceholderRelicDescriptor descriptor = default)
            where TPool : RelicPoolModel
        {
            RegisterPlaceholderRelic<TPool>(ModelPublicEntryOptions.FromStem(stableEntryStem), descriptor);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Generates and registers a placeholder relic in <typeparamref name="TPool" /> using
        ///         <paramref name="publicEntry" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用 <paramref name="publicEntry" /> 生成占位遗物并注册到 <typeparamref name="TPool" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Concrete <see cref="RelicPoolModel" /> type to register the placeholder relic into.</para>
        ///     <para xml:lang="zh-CN">要注册占位遗物的具体 <see cref="RelicPoolModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="publicEntry">
        ///     <para xml:lang="en">Public entry options defining the generated relic's stable <see cref="ModelDb" /> ID.</para>
        ///     <para xml:lang="zh-CN">定义所生成遗物稳定 <see cref="ModelDb" /> ID 的公共条目选项。</para>
        /// </param>
        /// <param name="descriptor">
        ///     <para xml:lang="en">Model metadata controlling the generated placeholder relic's properties.</para>
        ///     <para xml:lang="zh-CN">控制所生成占位遗物属性的模型描述。</para>
        /// </param>
        public void RegisterPlaceholderRelic<TPool>(ModelPublicEntryOptions publicEntry,
            PlaceholderRelicDescriptor descriptor)
            where TPool : RelicPoolModel
        {
            var emitted = PlaceholderModelTypeEmitter.EmitRelicType(ModId, in descriptor);
            RegisterPoolModel(
                typeof(TPool),
                emitted,
                typeof(RelicPoolModel),
                typeof(RelicModel),
                "relic",
                publicEntry);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Generates and registers a placeholder potion in <typeparamref name="TPool" /> using
        ///         <paramref name="stableEntryStem" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用 <paramref name="stableEntryStem" /> 生成占位药水并注册到 <typeparamref name="TPool" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Concrete <see cref="PotionPoolModel" /> type to register the placeholder potion into.</para>
        ///     <para xml:lang="zh-CN">要注册占位药水的具体 <see cref="PotionPoolModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="stableEntryStem">
        ///     <para xml:lang="en">Author-chosen stem used to construct the potion's stable public entry.</para>
        ///     <para xml:lang="zh-CN">用于构造该药水稳定公共条目的自定义词干。</para>
        /// </param>
        /// <param name="descriptor">
        ///     <para xml:lang="en">Model metadata controlling the generated placeholder potion's properties.</para>
        ///     <para xml:lang="zh-CN">控制所生成占位药水属性的模型描述。</para>
        /// </param>
        public void RegisterPlaceholderPotion<TPool>(string stableEntryStem,
            PlaceholderPotionDescriptor descriptor = default)
            where TPool : PotionPoolModel
        {
            RegisterPlaceholderPotion<TPool>(ModelPublicEntryOptions.FromStem(stableEntryStem), descriptor);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Generates and registers a placeholder potion in <typeparamref name="TPool" /> using
        ///         <paramref name="publicEntry" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用 <paramref name="publicEntry" /> 生成占位药水并注册到 <typeparamref name="TPool" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Concrete <see cref="PotionPoolModel" /> type to register the placeholder potion into.</para>
        ///     <para xml:lang="zh-CN">要注册占位药水的具体 <see cref="PotionPoolModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="publicEntry">
        ///     <para xml:lang="en">Public entry options defining the generated potion's stable <see cref="ModelDb" /> ID.</para>
        ///     <para xml:lang="zh-CN">定义所生成药水稳定 <see cref="ModelDb" /> ID 的公共条目选项。</para>
        /// </param>
        /// <param name="descriptor">
        ///     <para xml:lang="en">Model metadata controlling the generated placeholder potion's properties.</para>
        ///     <para xml:lang="zh-CN">控制所生成占位药水属性的模型描述。</para>
        /// </param>
        public void RegisterPlaceholderPotion<TPool>(ModelPublicEntryOptions publicEntry,
            PlaceholderPotionDescriptor descriptor)
            where TPool : PotionPoolModel
        {
            var emitted = PlaceholderModelTypeEmitter.EmitPotionType(ModId, in descriptor);
            RegisterPoolModel(
                typeof(TPool),
                emitted,
                typeof(PotionPoolModel),
                typeof(PotionModel),
                "potion",
                publicEntry);
        }
    }
}

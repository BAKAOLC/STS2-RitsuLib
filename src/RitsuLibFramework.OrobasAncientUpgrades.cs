using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using STS2RitsuLib.Relics;

namespace STS2RitsuLib
{
    public static partial class RitsuLibFramework
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers an <see cref="ArchaicTooth" /> transcendence pair. If the player's deck contains
        ///         <typeparamref name="TStarterCard" />, obtaining the relic transforms it into
        ///         <typeparamref name="TAncientCard" /> while preserving upgrades and enchantments, matching vanilla
        ///         starter cards.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册 <see cref="ArchaicTooth" /> 超越配对。若玩家牌组包含 <typeparamref name="TStarterCard" />，获得该遗物时会将其
        ///         转化为 <typeparamref name="TAncientCard" />，并像原版初始卡牌一样保留升级与附魔。
        ///     </para>
        /// </summary>
        /// <typeparam name="TStarterCard">
        ///     <para xml:lang="en">Concrete starter <see cref="CardModel" /> type to match in the player's deck.</para>
        ///     <para xml:lang="zh-CN">要在玩家牌组中匹配的具体初始 <see cref="CardModel" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TAncientCard">
        ///     <para xml:lang="en">Concrete Ancient-rarity <see cref="CardModel" /> type to transform the starter card into.</para>
        ///     <para xml:lang="zh-CN">要将初始卡牌转化而成的具体先古稀有度 <see cref="CardModel" /> 类型。</para>
        /// </typeparam>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         Both types are stored for lazy <see cref="ModelDb" /> resolution, so registration is safe during
        ///         content-pack <c>Apply()</c> before <see cref="ModelDb" /> entries are finalized.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         两个类型均以延迟解析方式通过 <see cref="ModelDb" /> 查找，因此可在内容包 <c>Apply()</c> 期间、
        ///         <see cref="ModelDb" /> 条目定稿前安全调用。
        ///     </para>
        /// </remarks>
        /// <param name="registeringModId">
        ///     <para xml:lang="en">Optional mod ID included in log messages when a mapping is replaced.</para>
        ///     <para xml:lang="zh-CN">映射被替换时包含在日志消息中的可选模组 ID。</para>
        /// </param>
        public static void RegisterArchaicToothTranscendenceMapping<TStarterCard, TAncientCard>(
            string? registeringModId = null)
            where TStarterCard : CardModel
            where TAncientCard : CardModel
        {
            RegisterArchaicToothTranscendenceMapping(
                typeof(TStarterCard),
                typeof(TAncientCard),
                registeringModId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers an <see cref="ArchaicTooth" /> transcendence mapping from CLR types. The starter ID resolves
        ///         lazily, so registration can occur before content registration assigns RitsuLib's fixed public
        ///         <see cref="ModelDb" /> entry.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用 CLR 类型注册 <see cref="ArchaicTooth" /> 超越映射。初始卡牌 ID 会延迟解析，因此可在内容注册为类型分配
        ///         RitsuLib 固定的公共 <see cref="ModelDb" /> 条目前进行注册。
        ///     </para>
        /// </summary>
        /// <param name="starterCardType">
        ///     <para xml:lang="en">Closed concrete <see cref="CardModel" /> subtype to match in the player's deck.</para>
        ///     <para xml:lang="zh-CN">要在玩家牌组中匹配的封闭具体 <see cref="CardModel" /> 子类型。</para>
        /// </param>
        /// <param name="ancientCardType">
        ///     <para xml:lang="en">
        ///         Closed concrete Ancient-rarity <see cref="CardModel" /> subtype, resolved through <see cref="ModelDb" />
        ///         when the blessing runs.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         封闭具体的先古稀有度 <see cref="CardModel" /> 子类型；祝福运行时通过 <see cref="ModelDb" /> 解析。
        ///     </para>
        /// </param>
        /// <param name="registeringModId">
        ///     <para xml:lang="en">Optional mod ID included in log messages when a mapping is replaced.</para>
        ///     <para xml:lang="zh-CN">映射被替换时包含在日志消息中的可选模组 ID。</para>
        /// </param>
        public static void RegisterArchaicToothTranscendenceMapping(Type starterCardType, Type ancientCardType,
            string? registeringModId = null)
        {
            OrobasAncientUpgradeRegistry.RegisterTranscendence(starterCardType, ancientCardType, registeringModId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers an <see cref="ArchaicTooth" /> transcendence mapping from an explicit starter ID and
        ///         Ancient-card type.
        ///     </para>
        ///     <para xml:lang="zh-CN">使用显式初始卡牌 ID 和先古卡牌类型注册 <see cref="ArchaicTooth" /> 超越映射。</para>
        /// </summary>
        /// <param name="starterCardId">
        ///     <para xml:lang="en">Deck card model ID to match.</para>
        ///     <para xml:lang="zh-CN">要匹配的牌组卡牌模型 ID。</para>
        /// </param>
        /// <param name="ancientCardType">
        ///     <para xml:lang="en">
        ///         Closed concrete Ancient-rarity <see cref="CardModel" /> subtype, resolved through <see cref="ModelDb" />
        ///         when the blessing runs.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         封闭具体的先古稀有度 <see cref="CardModel" /> 子类型；祝福运行时通过 <see cref="ModelDb" /> 解析。
        ///     </para>
        /// </param>
        /// <param name="registeringModId">
        ///     <para xml:lang="en">Optional mod ID included in log messages when a mapping is replaced.</para>
        ///     <para xml:lang="zh-CN">映射被替换时包含在日志消息中的可选模组 ID。</para>
        /// </param>
        public static void RegisterArchaicToothTranscendenceMapping(ModelId starterCardId, Type ancientCardType,
            string? registeringModId = null)
        {
            OrobasAncientUpgradeRegistry.RegisterTranscendence(starterCardId, ancientCardType, registeringModId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a <see cref="TouchOfOrobas" /> refinement pair. If the player's starter relic is
        ///         <typeparamref name="TStarterRelic" />, the blessing replaces it with <typeparamref name="TUpgradedRelic" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册 <see cref="TouchOfOrobas" /> 精炼配对。若玩家的初始遗物是 <typeparamref name="TStarterRelic" />，该祝福会将其
        ///         替换为 <typeparamref name="TUpgradedRelic" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="TStarterRelic">
        ///     <para xml:lang="en">Concrete starter <see cref="RelicModel" /> type to match.</para>
        ///     <para xml:lang="zh-CN">要匹配的具体初始 <see cref="RelicModel" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TUpgradedRelic">
        ///     <para xml:lang="en">Concrete upgraded <see cref="RelicModel" /> type that replaces the starter relic.</para>
        ///     <para xml:lang="zh-CN">用于替换初始遗物的具体升级后 <see cref="RelicModel" /> 类型。</para>
        /// </typeparam>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         Both types are stored for lazy <see cref="ModelDb" /> resolution, so registration is safe during
        ///         content-pack <c>Apply()</c> before <see cref="ModelDb" /> entries are finalized.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         两个类型均以延迟解析方式通过 <see cref="ModelDb" /> 查找，因此可在内容包 <c>Apply()</c> 期间、
        ///         <see cref="ModelDb" /> 条目定稿前安全调用。
        ///     </para>
        /// </remarks>
        /// <param name="registeringModId">
        ///     <para xml:lang="en">Optional mod ID included in log messages when a mapping is replaced.</para>
        ///     <para xml:lang="zh-CN">映射被替换时包含在日志消息中的可选模组 ID。</para>
        /// </param>
        public static void RegisterTouchOfOrobasRefinementMapping<TStarterRelic, TUpgradedRelic>(
            string? registeringModId = null)
            where TStarterRelic : RelicModel
            where TUpgradedRelic : RelicModel
        {
            RegisterTouchOfOrobasRefinementMapping(
                typeof(TStarterRelic),
                typeof(TUpgradedRelic),
                registeringModId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a <see cref="TouchOfOrobas" /> refinement mapping from CLR types. The starter ID resolves lazily,
        ///         so registration can occur before content registration assigns RitsuLib's fixed public <see cref="ModelDb" />
        ///         entry.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用 CLR 类型注册 <see cref="TouchOfOrobas" /> 精炼映射。初始遗物 ID 会延迟解析，因此可在内容注册为类型分配
        ///         RitsuLib 固定的公共 <see cref="ModelDb" /> 条目前进行注册。
        ///     </para>
        /// </summary>
        /// <param name="starterRelicType">
        ///     <para xml:lang="en">Closed concrete starter <see cref="RelicModel" /> subtype to match.</para>
        ///     <para xml:lang="zh-CN">要匹配的封闭具体初始 <see cref="RelicModel" /> 子类型。</para>
        /// </param>
        /// <param name="upgradedRelicType">
        ///     <para xml:lang="en">
        ///         Closed concrete <see cref="RelicModel" /> subtype, resolved through <see cref="ModelDb" /> when the
        ///         blessing runs.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         封闭具体的 <see cref="RelicModel" /> 子类型；祝福运行时通过 <see cref="ModelDb" /> 解析。
        ///     </para>
        /// </param>
        /// <param name="registeringModId">
        ///     <para xml:lang="en">Optional mod ID included in log messages when a mapping is replaced.</para>
        ///     <para xml:lang="zh-CN">映射被替换时包含在日志消息中的可选模组 ID。</para>
        /// </param>
        public static void RegisterTouchOfOrobasRefinementMapping(Type starterRelicType, Type upgradedRelicType,
            string? registeringModId = null)
        {
            OrobasAncientUpgradeRegistry.RegisterRefinement(starterRelicType, upgradedRelicType, registeringModId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a <see cref="TouchOfOrobas" /> refinement mapping from an explicit starter ID and
        ///         upgraded-relic type.
        ///     </para>
        ///     <para xml:lang="zh-CN">使用显式初始遗物 ID 和升级后遗物类型注册 <see cref="TouchOfOrobas" /> 精炼映射。</para>
        /// </summary>
        /// <param name="starterRelicId">
        ///     <para xml:lang="en">Starter-relic model ID to match.</para>
        ///     <para xml:lang="zh-CN">要匹配的初始遗物模型 ID。</para>
        /// </param>
        /// <param name="upgradedRelicType">
        ///     <para xml:lang="en">
        ///         Closed concrete <see cref="RelicModel" /> subtype, resolved through <see cref="ModelDb" /> when the
        ///         blessing runs.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         封闭具体的 <see cref="RelicModel" /> 子类型；祝福运行时通过 <see cref="ModelDb" /> 解析。
        ///     </para>
        /// </param>
        /// <param name="registeringModId">
        ///     <para xml:lang="en">Optional mod ID included in log messages when a mapping is replaced.</para>
        ///     <para xml:lang="zh-CN">映射被替换时包含在日志消息中的可选模组 ID。</para>
        /// </param>
        public static void RegisterTouchOfOrobasRefinementMapping(ModelId starterRelicId, Type upgradedRelicType,
            string? registeringModId = null)
        {
            OrobasAncientUpgradeRegistry.RegisterRefinement(starterRelicId, upgradedRelicType, registeringModId);
        }
    }
}

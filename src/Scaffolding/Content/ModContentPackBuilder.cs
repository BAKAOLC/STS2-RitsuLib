using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Timeline;
using SmartFormat.Core.Extensions;
using STS2RitsuLib.CardPiles;
using STS2RitsuLib.CardTags;
using STS2RitsuLib.Combat.HealthBars;
using STS2RitsuLib.Content;
using STS2RitsuLib.Diagnostics;
using STS2RitsuLib.Keywords;
using STS2RitsuLib.Localization.SmartFormat;
using STS2RitsuLib.Scaffolding.Ancients.Options;
using STS2RitsuLib.Scaffolding.Cards.HandGlow;
using STS2RitsuLib.Scaffolding.Cards.HandOutline;
using STS2RitsuLib.Scaffolding.Characters;
using STS2RitsuLib.Timeline;
using STS2RitsuLib.Timeline.Scaffolding;
using STS2RitsuLib.TopBar;
using STS2RitsuLib.Unlocks;
using STS2RitsuLib.Utils;
#if STS2_AT_LEAST_0_113_0
using RegisteredSingletonModel = MegaCrit.Sts2.Core.Models.RunModel;

#else
using RegisteredSingletonModel = MegaCrit.Sts2.Core.Models.SingletonModel;
#endif

namespace STS2RitsuLib.Scaffolding.Content
{
    /// <summary>
    ///     <para xml:lang="en">Provides an immutable snapshot of the registries used to apply a content pack.</para>
    ///     <para xml:lang="zh-CN">提供应用内容包时所用注册表的不可变快照。</para>
    /// </summary>
    /// <param name="ModId">
    ///     <para xml:lang="en">The owning mod ID.</para>
    ///     <para xml:lang="zh-CN">所属模组的 ID。</para>
    /// </param>
    /// <param name="Content">
    ///     <para xml:lang="en">The content registry for models and pools.</para>
    ///     <para xml:lang="zh-CN">模型和内容池的内容注册表。</para>
    /// </param>
    /// <param name="Keywords">
    ///     <para xml:lang="en">The keyword registry.</para>
    ///     <para xml:lang="zh-CN">关键词注册表。</para>
    /// </param>
    /// <param name="Timeline">
    ///     <para xml:lang="en">The epoch and story timeline registry.</para>
    ///     <para xml:lang="zh-CN">历史节点和故事的时间线注册表。</para>
    /// </param>
    /// <param name="Unlocks">
    ///     <para xml:lang="en">The unlock-rule registry.</para>
    ///     <para xml:lang="zh-CN">解锁规则注册表。</para>
    /// </param>
    public readonly record struct ModContentPackContext(
        string ModId,
        ModContentRegistry Content,
        ModKeywordRegistry Keywords,
        ModTimelineRegistry Timeline,
        ModUnlockRegistry Unlocks)
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a context while accepting a card-tag registry for call-site symmetry. The supplied registry
        ///         is not stored; <see cref="CardTags" /> always resolves the per-mod singleton.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建上下文，并为保持调用形式一致而接受卡牌标签注册表。传入的注册表不会被保存；
        ///         <see cref="CardTags" /> 始终解析为该模组的单例。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">The owning mod ID.</para>
        ///     <para xml:lang="zh-CN">所属模组的 ID。</para>
        /// </param>
        /// <param name="content">
        ///     <para xml:lang="en">The content registry for models and pools.</para>
        ///     <para xml:lang="zh-CN">模型和内容池的内容注册表。</para>
        /// </param>
        /// <param name="keywords">
        ///     <para xml:lang="en">The keyword registry.</para>
        ///     <para xml:lang="zh-CN">关键词注册表。</para>
        /// </param>
        /// <param name="timeline">
        ///     <para xml:lang="en">The epoch and story timeline registry.</para>
        ///     <para xml:lang="zh-CN">历史节点和故事的时间线注册表。</para>
        /// </param>
        /// <param name="unlocks">
        ///     <para xml:lang="en">The unlock-rule registry.</para>
        ///     <para xml:lang="zh-CN">解锁规则注册表。</para>
        /// </param>
        /// <param name="cardTagRegistry">
        ///     <para xml:lang="en">
        ///         Accepted for call-site symmetry and ignored; <see cref="CardTags" /> resolves the per-mod singleton.
        ///     </para>
        ///     <para xml:lang="zh-CN">为保持调用形式一致而接受并忽略；<see cref="CardTags" /> 始终解析为该模组的单例。</para>
        /// </param>
        public ModContentPackContext(
            string modId,
            ModContentRegistry content,
            ModKeywordRegistry keywords,
            ModTimelineRegistry timeline,
            ModUnlockRegistry unlocks,
            ModCardTagRegistry cardTagRegistry) : this(modId, content, keywords, timeline, unlocks)
        {
            _ = cardTagRegistry;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a context while accepting card-tag and card-pile registries for call-site symmetry.
        ///         The supplied card-pile registry is not stored; <see cref="CardPiles" /> always resolves the
        ///         per-mod singleton.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建上下文，并为保持调用形式一致而接受卡牌标签和牌堆注册表。传入的牌堆注册表不会被保存；
        ///         <see cref="CardPiles" /> 始终解析为该模组的单例。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">The owning mod ID.</para>
        ///     <para xml:lang="zh-CN">所属模组的 ID。</para>
        /// </param>
        /// <param name="content">
        ///     <para xml:lang="en">The content registry for models and pools.</para>
        ///     <para xml:lang="zh-CN">模型和内容池的内容注册表。</para>
        /// </param>
        /// <param name="keywords">
        ///     <para xml:lang="en">The keyword registry.</para>
        ///     <para xml:lang="zh-CN">关键词注册表。</para>
        /// </param>
        /// <param name="timeline">
        ///     <para xml:lang="en">The epoch and story timeline registry.</para>
        ///     <para xml:lang="zh-CN">历史节点和故事的时间线注册表。</para>
        /// </param>
        /// <param name="unlocks">
        ///     <para xml:lang="en">The unlock-rule registry.</para>
        ///     <para xml:lang="zh-CN">解锁规则注册表。</para>
        /// </param>
        /// <param name="cardTagRegistry">
        ///     <para xml:lang="en">
        ///         Accepted for call-site symmetry and ignored; <see cref="CardTags" /> resolves the per-mod singleton.
        ///     </para>
        ///     <para xml:lang="zh-CN">为保持调用形式一致而接受并忽略；<see cref="CardTags" /> 始终解析为该模组的单例。</para>
        /// </param>
        /// <param name="cardPileRegistry">
        ///     <para xml:lang="en">
        ///         Accepted for call-site symmetry and ignored; <see cref="CardPiles" /> resolves the per-mod singleton.
        ///     </para>
        ///     <para xml:lang="zh-CN">为保持调用形式一致而接受并忽略；<see cref="CardPiles" /> 始终解析为该模组的单例。</para>
        /// </param>
        public ModContentPackContext(
            string modId,
            ModContentRegistry content,
            ModKeywordRegistry keywords,
            ModTimelineRegistry timeline,
            ModUnlockRegistry unlocks,
            ModCardTagRegistry cardTagRegistry,
            ModCardPileRegistry cardPileRegistry) : this(modId, content, keywords, timeline, unlocks,
            cardTagRegistry)
        {
            _ = cardPileRegistry;
        }

        /// <summary>
        ///     <para xml:lang="en">The custom <see cref="CardTag" /> registry for <see cref="ModId" />.</para>
        ///     <para xml:lang="zh-CN"><see cref="ModId" /> 对应的自定义 <see cref="CardTag" /> 注册表。</para>
        /// </summary>
        public ModCardTagRegistry CardTags => ModCardTagRegistry.For(ModId);

        /// <summary>
        ///     <para xml:lang="en">The custom <see cref="CardPile" /> registry for <see cref="ModId" />.</para>
        ///     <para xml:lang="zh-CN"><see cref="ModId" /> 对应的自定义 <see cref="CardPile" /> 注册表。</para>
        /// </summary>
        public ModCardPileRegistry CardPiles => ModCardPileRegistry.For(ModId);

        /// <summary>
        ///     <para xml:lang="en">The SmartFormat extension registry for <see cref="ModId" />.</para>
        ///     <para xml:lang="zh-CN"><see cref="ModId" /> 对应的 SmartFormat 扩展注册表。</para>
        /// </summary>
        public ModSmartFormatExtensionRegistry SmartFormat => ModSmartFormatExtensionRegistry.For(ModId);

        /// <summary>
        ///     <para xml:lang="en">The top-bar button registry for <see cref="ModId" />.</para>
        ///     <para xml:lang="zh-CN"><see cref="ModId" /> 对应的顶部栏按钮注册表。</para>
        /// </summary>
        public ModTopBarButtonRegistry TopBarButtons => ModTopBarButtonRegistry.For(ModId);

        /// <summary>
        ///     <para xml:lang="en">Returns the dynamic-enum-value registry for <see cref="ModId" />.</para>
        ///     <para xml:lang="zh-CN">获取 <see cref="ModId" /> 的动态枚举值注册表。</para>
        /// </summary>
        /// <typeparam name="TEnum">
        ///     <para xml:lang="en">The target enum type extended with dynamic values.</para>
        ///     <para xml:lang="zh-CN">要扩展动态值的目标枚举类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">The per-mod <see cref="ModDynamicEnumValueRegistry{TEnum}" /> instance.</para>
        ///     <para xml:lang="zh-CN">该模组对应的 <see cref="ModDynamicEnumValueRegistry{TEnum}" /> 实例。</para>
        /// </returns>
        public ModDynamicEnumValueRegistry<TEnum> DynamicEnumValues<TEnum>() where TEnum : struct, Enum
        {
            return DynamicEnumValueRegistry<TEnum>.For(ModId);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Provides a fluent API for collecting and applying common mod registrations.</para>
    ///     <para xml:lang="zh-CN">提供流式 API，用于收集和应用常见的模组注册操作。</para>
    /// </summary>
    public sealed class ModContentPackBuilder
    {
        private readonly string _modId;
        private readonly List<Action<ModContentPackContext>> _steps = [];

        private ModContentPackBuilder(string modId)
        {
            _modId = modId;
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a builder for <paramref name="modId" />.</para>
        ///     <para xml:lang="zh-CN">为 <paramref name="modId" /> 创建构建器。</para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">The owning mod ID; surrounding whitespace is trimmed.</para>
        ///     <para xml:lang="zh-CN">所属模组的 ID；会去除首尾空白。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="ModContentPackBuilder" /> scoped to <paramref name="modId" />.</para>
        ///     <para xml:lang="zh-CN">作用域绑定到 <paramref name="modId" /> 的新 <see cref="ModContentPackBuilder" />。</para>
        /// </returns>
        public static ModContentPackBuilder For(string modId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            return new(modId.Trim());
        }

        /// <summary>
        ///     <para xml:lang="en">Queues <see cref="ModContentRegistry.RegisterCharacter{TCharacter}" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="ModContentRegistry.RegisterCharacter{TCharacter}" /> 加入队列。</para>
        /// </summary>
        /// <typeparam name="TCharacter">
        ///     <para xml:lang="en">Concrete <see cref="CharacterModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="CharacterModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder Character<TCharacter>() where TCharacter : CharacterModel
        {
            return AddStep(ctx => ctx.Content.RegisterCharacter<TCharacter>());
        }

        /// <summary>
        ///     <para xml:lang="en">Queues <see cref="ModContentRegistry.RegisterBadge{TBadge}" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="ModContentRegistry.RegisterBadge{TBadge}" /> 加入队列。</para>
        /// </summary>
        /// <typeparam name="TBadge">
        ///     <para xml:lang="en">Concrete <see cref="ModBadgeTemplate" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="ModBadgeTemplate" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder Badge<TBadge>() where TBadge : ModBadgeTemplate
        {
            return AddStep(ctx => ctx.Content.RegisterBadge<TBadge>());
        }

        /// <summary>
        ///     <para xml:lang="en">Queues character registration and additive starter-content configuration.</para>
        ///     <para xml:lang="zh-CN">将角色注册和追加式初始内容配置一并加入队列。</para>
        /// </summary>
        /// <typeparam name="TCharacter">
        ///     <para xml:lang="en">Concrete <see cref="CharacterModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="CharacterModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="configure">
        ///     <para xml:lang="en">Callback that configures the <see cref="CharacterRegistrationEntry{TCharacter}" />.</para>
        ///     <para xml:lang="zh-CN">用于配置 <see cref="CharacterRegistrationEntry{TCharacter}" /> 的回调。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder Character<TCharacter>(Action<CharacterRegistrationEntry<TCharacter>> configure)
            where TCharacter : CharacterModel
        {
            ArgumentNullException.ThrowIfNull(configure);

            var entry = new CharacterRegistrationEntry<TCharacter>();
            configure(entry);
            return AddStep(ctx => entry.Register(ctx.Content));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues <see cref="ModContentRegistry.RegisterCharacterStarterCard{TCharacter,TCard}(int)" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <see cref="ModContentRegistry.RegisterCharacterStarterCard{TCharacter,TCard}(int)" /> 加入队列。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCharacter">
        ///     <para xml:lang="en">Target <see cref="CharacterModel" /> whose starter deck receives the card.</para>
        ///     <para xml:lang="zh-CN">接收初始卡牌的目标 <see cref="CharacterModel" />。</para>
        /// </typeparam>
        /// <typeparam name="TCard">
        ///     <para xml:lang="en">Concrete <see cref="CardModel" /> type to add to the starter deck.</para>
        ///     <para xml:lang="zh-CN">要加入初始牌组的具体 <see cref="CardModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="count">
        ///     <para xml:lang="en">Number of copies to add. Defaults to <c>1</c>.</para>
        ///     <para xml:lang="zh-CN">要添加的卡牌份数；默认为 <c>1</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder CharacterStarterCard<TCharacter, TCard>(int count = 1)
            where TCharacter : CharacterModel
            where TCard : CardModel
        {
            return CharacterStarterCard<TCharacter, TCard>(count, 0);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues <see cref="ModContentRegistry.RegisterCharacterStarterCard{TCharacter,TCard}(int,int)" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <see cref="ModContentRegistry.RegisterCharacterStarterCard{TCharacter,TCard}(int,int)" /> 加入队列。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCharacter">
        ///     <para xml:lang="en">Target <see cref="CharacterModel" /> whose starter deck receives the card.</para>
        ///     <para xml:lang="zh-CN">接收初始卡牌的目标 <see cref="CharacterModel" />。</para>
        /// </typeparam>
        /// <typeparam name="TCard">
        ///     <para xml:lang="en">Concrete <see cref="CardModel" /> type to add to the starter deck.</para>
        ///     <para xml:lang="zh-CN">要加入初始牌组的具体 <see cref="CardModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="count">
        ///     <para xml:lang="en">Number of copies to add.</para>
        ///     <para xml:lang="zh-CN">要添加的卡牌份数。</para>
        /// </param>
        /// <param name="order">
        ///     <para xml:lang="en">Sort order applied relative to other additive starter cards.</para>
        ///     <para xml:lang="zh-CN">相对于其他追加初始卡牌的排序顺序。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder CharacterStarterCard<TCharacter, TCard>(int count, int order)
            where TCharacter : CharacterModel
            where TCard : CardModel
        {
            return AddStep(ctx => ctx.Content.RegisterCharacterStarterCard<TCharacter, TCard>(count, order));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues <see cref="ModContentRegistry.RegisterCharacterStarterRelic{TCharacter,TRelic}(int)" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <see cref="ModContentRegistry.RegisterCharacterStarterRelic{TCharacter,TRelic}(int)" /> 加入队列。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCharacter">
        ///     <para xml:lang="en">Target <see cref="CharacterModel" /> whose starter relics receive the relic.</para>
        ///     <para xml:lang="zh-CN">接收初始遗物的目标 <see cref="CharacterModel" />。</para>
        /// </typeparam>
        /// <typeparam name="TRelic">
        ///     <para xml:lang="en">Concrete <see cref="RelicModel" /> type to add as a starter relic.</para>
        ///     <para xml:lang="zh-CN">要作为初始遗物添加的具体 <see cref="RelicModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="count">
        ///     <para xml:lang="en">Number of copies to add. Defaults to <c>1</c>.</para>
        ///     <para xml:lang="zh-CN">要添加的遗物份数；默认为 <c>1</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder CharacterStarterRelic<TCharacter, TRelic>(int count = 1)
            where TCharacter : CharacterModel
            where TRelic : RelicModel
        {
            return CharacterStarterRelic<TCharacter, TRelic>(count, 0);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues <see cref="ModContentRegistry.RegisterCharacterStarterRelic{TCharacter,TRelic}(int,int)" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <see cref="ModContentRegistry.RegisterCharacterStarterRelic{TCharacter,TRelic}(int,int)" /> 加入队列。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCharacter">
        ///     <para xml:lang="en">Target <see cref="CharacterModel" /> whose starter relics receive the relic.</para>
        ///     <para xml:lang="zh-CN">接收初始遗物的目标 <see cref="CharacterModel" />。</para>
        /// </typeparam>
        /// <typeparam name="TRelic">
        ///     <para xml:lang="en">Concrete <see cref="RelicModel" /> type to add as a starter relic.</para>
        ///     <para xml:lang="zh-CN">要作为初始遗物添加的具体 <see cref="RelicModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="count">
        ///     <para xml:lang="en">Number of copies to add.</para>
        ///     <para xml:lang="zh-CN">要添加的遗物份数。</para>
        /// </param>
        /// <param name="order">
        ///     <para xml:lang="en">Sort order applied relative to other additive starter relics.</para>
        ///     <para xml:lang="zh-CN">相对于其他追加初始遗物的排序顺序。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder CharacterStarterRelic<TCharacter, TRelic>(int count, int order)
            where TCharacter : CharacterModel
            where TRelic : RelicModel
        {
            return AddStep(ctx => ctx.Content.RegisterCharacterStarterRelic<TCharacter, TRelic>(count, order));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues <see cref="ModContentRegistry.RegisterCharacterStarterPotion{TCharacter,TPotion}(int)" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <see cref="ModContentRegistry.RegisterCharacterStarterPotion{TCharacter,TPotion}(int)" /> 加入队列。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCharacter">
        ///     <para xml:lang="en">Target <see cref="CharacterModel" /> whose starter potions receive the potion.</para>
        ///     <para xml:lang="zh-CN">接收初始药水的目标 <see cref="CharacterModel" />。</para>
        /// </typeparam>
        /// <typeparam name="TPotion">
        ///     <para xml:lang="en">Concrete <see cref="PotionModel" /> type to add as a starter potion.</para>
        ///     <para xml:lang="zh-CN">要作为初始药水添加的具体 <see cref="PotionModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="count">
        ///     <para xml:lang="en">Number of copies to add. Defaults to <c>1</c>.</para>
        ///     <para xml:lang="zh-CN">要添加的药水份数；默认为 <c>1</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder CharacterStarterPotion<TCharacter, TPotion>(int count = 1)
            where TCharacter : CharacterModel
            where TPotion : PotionModel
        {
            return CharacterStarterPotion<TCharacter, TPotion>(count, 0);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues <see cref="ModContentRegistry.RegisterCharacterStarterPotion{TCharacter,TPotion}(int,int)" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <see cref="ModContentRegistry.RegisterCharacterStarterPotion{TCharacter,TPotion}(int,int)" /> 加入队列。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCharacter">
        ///     <para xml:lang="en">Target <see cref="CharacterModel" /> whose starter potions receive the potion.</para>
        ///     <para xml:lang="zh-CN">接收初始药水的目标 <see cref="CharacterModel" />。</para>
        /// </typeparam>
        /// <typeparam name="TPotion">
        ///     <para xml:lang="en">Concrete <see cref="PotionModel" /> type to add as a starter potion.</para>
        ///     <para xml:lang="zh-CN">要作为初始药水添加的具体 <see cref="PotionModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="count">
        ///     <para xml:lang="en">Number of copies to add.</para>
        ///     <para xml:lang="zh-CN">要添加的药水份数。</para>
        /// </param>
        /// <param name="order">
        ///     <para xml:lang="en">Sort order applied relative to other additive starter potions.</para>
        ///     <para xml:lang="zh-CN">相对于其他追加初始药水的排序顺序。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder CharacterStarterPotion<TCharacter, TPotion>(int count, int order)
            where TCharacter : CharacterModel
            where TPotion : PotionModel
        {
            return AddStep(ctx => ctx.Content.RegisterCharacterStarterPotion<TCharacter, TPotion>(count, order));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues a direct character-asset replacement by character ID.</para>
        ///     <para xml:lang="zh-CN">按角色 ID 将直接角色资源替换注册加入队列。</para>
        /// </summary>
        /// <param name="characterEntry">
        ///     <para xml:lang="en">Target character model entry key (for example, <c>IRONCLAD</c>).</para>
        ///     <para xml:lang="zh-CN">目标角色模型的条目键（例如 <c>IRONCLAD</c>）。</para>
        /// </param>
        /// <param name="assetProfile">
        ///     <para xml:lang="en">Asset overrides applied to the target character.</para>
        ///     <para xml:lang="zh-CN">要应用到目标角色的资源替换配置。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder CharacterAssetReplacement(string characterEntry,
            CharacterAssetProfile assetProfile)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(characterEntry);
            ArgumentNullException.ThrowIfNull(assetProfile);
            return AddStep(ctx => ctx.Content.RegisterCharacterAssetReplacement(characterEntry, assetProfile));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues <see cref="ModContentRegistry.RegisterAct{TAct}" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="ModContentRegistry.RegisterAct{TAct}" /> 加入队列。</para>
        /// </summary>
        /// <typeparam name="TAct">
        ///     <para xml:lang="en">Concrete <see cref="ActModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="ActModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder Act<TAct>() where TAct : ActModel
        {
            return AddStep(ctx => ctx.Content.RegisterAct<TAct>());
        }

        /// <summary>
        ///     <para xml:lang="en">Queues <see cref="ModContentRegistry.RegisterActEnterForce{TAct}" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="ModContentRegistry.RegisterActEnterForce{TAct}" /> 加入队列。</para>
        /// </summary>
        /// <typeparam name="TAct">
        ///     <para xml:lang="en">Concrete <see cref="ActModel" /> type forced into the slot when this rule wins.</para>
        ///     <para xml:lang="zh-CN">此规则胜出时强制放入该槽位的具体 <see cref="ActModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="slotIndex">
        ///     <para xml:lang="en">Non-negative, zero-based act slot index; 1 is the second act.</para>
        ///     <para xml:lang="zh-CN">非负、从零开始的阶段槽位索引；1 表示第 2 阶段。</para>
        /// </param>
        /// <param name="priority">
        ///     <para xml:lang="en">Rule priority compared across all force rules; earlier registration breaks ties.</para>
        ///     <para xml:lang="zh-CN">与所有强制规则比较的优先级；同优先级时先注册者胜出。</para>
        /// </param>
        /// <param name="eligibility">
        ///     <para xml:lang="en">Deterministic, side-effect-free callback deciding whether this rule applies.</para>
        ///     <para xml:lang="zh-CN">决定此规则是否适用的确定性、无副作用回调。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder ActEnterForce<TAct>(int slotIndex, int priority,
            Func<ActEnterResolveContext, bool> eligibility)
            where TAct : ActModel
        {
            return AddStep(ctx => ctx.Content.RegisterActEnterForce<TAct>(slotIndex, priority, eligibility));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues a forced choice restricted to the supplied weighted act candidates.
        ///         Equal weights give equal probabilities; no existing act is implicitly added.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将仅限于指定加权阶段候选的强制选择加入队列。
        ///         相同权重对应相同概率，不会自动添加已有阶段。
        ///     </para>
        /// </summary>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         Arguments are validated and the array is copied immediately, so later caller mutations do not affect
        ///         the queued rule. Apply before content freezes; no ordinary pool declaration is required.
        ///         Registration occurs when the queued step is applied. Repeated calls create independent rules.
        ///         Priority, callback timing, process lifetime and selection follow
        ///         <see cref="ModContentRegistry.RegisterActEnterForcePool" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         立即验证参数并复制数组，调用方后续修改不会影响已排队的规则。
        ///         必须在内容冻结前应用，无须声明普通池。应用队列步骤时才会注册，重复调用会创建独立规则。
        ///         优先级、回调时机、进程生命周期与抽选规则见
        ///         <see cref="ModContentRegistry.RegisterActEnterForcePool" />。
        ///     </para>
        /// </remarks>
        /// <returns>
        ///     <para xml:lang="en">This builder for further content registration.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续注册内容。</para>
        /// </returns>
        /// <param name="slotIndex">
        ///     <para xml:lang="en">The non-negative, zero-based act slot; 1 is the second act.</para>
        ///     <para xml:lang="zh-CN">非负、从零开始的阶段槽位索引；1 表示第 2 阶段。</para>
        /// </param>
        /// <param name="priority">
        ///     <para xml:lang="en">The priority compared with all force rules; earlier registration breaks ties.</para>
        ///     <para xml:lang="zh-CN">与所有强制规则比较的优先级；同优先级时先注册者胜出。</para>
        /// </param>
        /// <param name="eligibility">
        ///     <para xml:lang="en">A non-null, deterministic callback deciding whether the entire set applies at act entry.</para>
        ///     <para xml:lang="zh-CN">在进入阶段时判断整个集合是否适用的非空、确定性回调。</para>
        /// </param>
        /// <param name="candidates">
        ///     <para xml:lang="en">1 to 256 distinct, non-null concrete act types and finite, strictly positive weights.</para>
        ///     <para xml:lang="zh-CN">1 到 256 个互不重复的非空具体阶段类型及有限正权重。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">The callback, array, or a candidate type is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">回调、数组或某个候选类型为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en">The slot is negative or the candidate count is outside <c>[1, 256]</c>.</para>
        ///     <para xml:lang="zh-CN">槽位为负数，或候选数量不在 1 到 256 范围内。</para>
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">A candidate type is invalid or duplicated, or a weight is non-finite or non-positive.</para>
        ///     <para xml:lang="zh-CN">候选类型无效或重复，或权重不是有限正数。</para>
        /// </exception>
        public ModContentPackBuilder ActEnterForcePool(int slotIndex, int priority,
            Func<ActEnterResolveContext, bool> eligibility, params (Type ActType, double Weight)[] candidates)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(slotIndex);
            ArgumentNullException.ThrowIfNull(eligibility);
            var snapshot = ModContentRegistry.PrepareActEnterForceCandidates(candidates);
            return AddStep(ctx => ctx.Content.RegisterActEnterForcePool(slotIndex, priority, eligibility, snapshot));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues <see cref="ModContentRegistry.RegisterActEnterUniformPool" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="ModContentRegistry.RegisterActEnterUniformPool" /> 加入队列。</para>
        /// </summary>
        /// <param name="slotIndex">
        ///     <para xml:lang="en">Non-negative, zero-based act slot index to declare a uniform pool for.</para>
        ///     <para xml:lang="zh-CN">要声明均匀候选池的非负、从零开始的阶段槽位索引。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder ActEnterUniformPool(int slotIndex)
        {
            return AddStep(ctx => ctx.Content.RegisterActEnterUniformPool(slotIndex));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues <see cref="ModContentRegistry.RegisterActEnterUniformPoolCandidate{TAct}" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <see cref="ModContentRegistry.RegisterActEnterUniformPoolCandidate{TAct}" /> 加入队列。
        ///     </para>
        /// </summary>
        /// <typeparam name="TAct">
        ///     <para xml:lang="en">Concrete <see cref="ActModel" /> candidate type to add to the uniform pool.</para>
        ///     <para xml:lang="zh-CN">要加入均匀候选池的具体 <see cref="ActModel" /> 候选类型。</para>
        /// </typeparam>
        /// <param name="slotIndex">
        ///     <para xml:lang="en">Non-negative, zero-based act slot index whose uniform pool receives this candidate.</para>
        ///     <para xml:lang="zh-CN">接收此候选的非负、从零开始的阶段槽位索引。</para>
        /// </param>
        /// <param name="eligibility">
        ///     <para xml:lang="en">Deterministic callback deciding whether this candidate is eligible at act entry.</para>
        ///     <para xml:lang="zh-CN">在进入阶段时决定此候选是否符合条件的确定性回调。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder ActEnterUniformPoolCandidate<TAct>(int slotIndex,
            Func<ActEnterResolveContext, bool> eligibility)
            where TAct : ActModel
        {
            return AddStep(ctx => ctx.Content.RegisterActEnterUniformPoolCandidate<TAct>(slotIndex, eligibility));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues <see cref="ModContentRegistry.RegisterActEnterWeightedPool" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="ModContentRegistry.RegisterActEnterWeightedPool" /> 加入队列。</para>
        /// </summary>
        /// <param name="slotIndex">
        ///     <para xml:lang="en">Non-negative, zero-based act slot index to declare a weighted pool for.</para>
        ///     <para xml:lang="zh-CN">要声明加权候选池的非负、从零开始的阶段槽位索引。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder ActEnterWeightedPool(int slotIndex)
        {
            return AddStep(ctx => ctx.Content.RegisterActEnterWeightedPool(slotIndex));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues <see cref="ModContentRegistry.RegisterActEnterWeightedPoolCandidate{TAct}" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <see cref="ModContentRegistry.RegisterActEnterWeightedPoolCandidate{TAct}" /> 加入队列。
        ///     </para>
        /// </summary>
        /// <typeparam name="TAct">
        ///     <para xml:lang="en">Concrete <see cref="ActModel" /> candidate type to add to the weighted pool.</para>
        ///     <para xml:lang="zh-CN">要加入加权候选池的具体 <see cref="ActModel" /> 候选类型。</para>
        /// </typeparam>
        /// <param name="slotIndex">
        ///     <para xml:lang="en">Non-negative, zero-based act slot index whose weighted pool receives this candidate.</para>
        ///     <para xml:lang="zh-CN">接收此候选的非负、从零开始的阶段槽位索引。</para>
        /// </param>
        /// <param name="eligibility">
        ///     <para xml:lang="en">Deterministic callback deciding whether this candidate is eligible at act entry.</para>
        ///     <para xml:lang="zh-CN">在进入阶段时决定此候选是否符合条件的确定性回调。</para>
        /// </param>
        /// <param name="weight">
        ///     <para xml:lang="en">Deterministic callback returning the candidate's finite, positive selection weight.</para>
        ///     <para xml:lang="zh-CN">返回此候选有限正抽选权重的确定性回调。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder ActEnterWeightedPoolCandidate<TAct>(int slotIndex,
            Func<ActEnterResolveContext, bool> eligibility, Func<ActEnterResolveContext, double> weight)
            where TAct : ActModel
        {
            return AddStep(ctx =>
                ctx.Content.RegisterActEnterWeightedPoolCandidate<TAct>(slotIndex, eligibility, weight));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues <see cref="ModContentRegistry.RegisterActEncounter{TAct,TEncounter}" /> so the encounter
        ///         appears only in that act.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <see cref="ModContentRegistry.RegisterActEncounter{TAct,TEncounter}" /> 加入队列，
        ///         使该遭遇仅出现在指定阶段。
        ///     </para>
        /// </summary>
        /// <typeparam name="TAct">
        ///     <para xml:lang="en">Target <see cref="ActModel" /> whose encounter pool receives the encounter.</para>
        ///     <para xml:lang="zh-CN">接收此遭遇的目标 <see cref="ActModel" />。</para>
        /// </typeparam>
        /// <typeparam name="TEncounter">
        ///     <para xml:lang="en">Concrete <see cref="EncounterModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="EncounterModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder ActEncounter<TAct, TEncounter>()
            where TAct : ActModel
            where TEncounter : EncounterModel
        {
            return AddStep(ctx => ctx.Content.RegisterActEncounter<TAct, TEncounter>());
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues <see cref="ModContentRegistry.RegisterGlobalEncounter{TEncounter}" /> so the encounter is
        ///         merged into every act's encounter pool.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <see cref="ModContentRegistry.RegisterGlobalEncounter{TEncounter}" /> 加入队列，
        ///         使该遭遇合并到每个阶段的遭遇池。
        ///     </para>
        /// </summary>
        /// <typeparam name="TEncounter">
        ///     <para xml:lang="en">Concrete <see cref="EncounterModel" /> type to merge into all acts.</para>
        ///     <para xml:lang="zh-CN">要合并到所有阶段的具体 <see cref="EncounterModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder GlobalEncounter<TEncounter>() where TEncounter : EncounterModel
        {
            return AddStep(ctx => ctx.Content.RegisterGlobalEncounter<TEncounter>());
        }

        /// <summary>
        ///     <para xml:lang="en">Queues registration of a standalone monster type.</para>
        ///     <para xml:lang="zh-CN">将独立怪物类型的注册加入队列。</para>
        /// </summary>
        /// <typeparam name="TMonster">
        ///     <para xml:lang="en">Concrete <see cref="MonsterModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="MonsterModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder Monster<TMonster>() where TMonster : MonsterModel
        {
            return AddStep(ctx => ctx.Content.RegisterMonster<TMonster>());
        }

        /// <summary>
        ///     <para xml:lang="en">Queues card registration with the default public-entry options.</para>
        ///     <para xml:lang="zh-CN">使用默认公开条目选项将卡牌注册加入队列。</para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Target <see cref="CardPoolModel" /> that owns the card.</para>
        ///     <para xml:lang="zh-CN">所属目标 <see cref="CardPoolModel" />。</para>
        /// </typeparam>
        /// <typeparam name="TCard">
        ///     <para xml:lang="en">Concrete <see cref="CardModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="CardModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder Card<TPool, TCard>()
            where TPool : CardPoolModel
            where TCard : CardModel
        {
            return AddStep(ctx => ctx.Content.RegisterCard<TPool, TCard>());
        }

        /// <summary>
        ///     <para xml:lang="en">Queues card registration with the specified public-entry options.</para>
        ///     <para xml:lang="zh-CN">使用指定的公开条目选项将卡牌注册加入队列。</para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Target <see cref="CardPoolModel" /> that owns the card.</para>
        ///     <para xml:lang="zh-CN">所属目标 <see cref="CardPoolModel" />。</para>
        /// </typeparam>
        /// <typeparam name="TCard">
        ///     <para xml:lang="en">Concrete <see cref="CardModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="CardModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="publicEntry">
        ///     <para xml:lang="en">Options controlling the card's stable public model entry.</para>
        ///     <para xml:lang="zh-CN">控制卡牌稳定公开模型条目的选项。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder Card<TPool, TCard>(ModelPublicEntryOptions publicEntry)
            where TPool : CardPoolModel
            where TCard : CardModel
        {
            return AddStep(ctx => ctx.Content.RegisterCard<TPool, TCard>(publicEntry));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues <see cref="ModContentRegistry.RegisterCardHandGlow{TCard}" /> for gold and red hand-glow rules.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <see cref="ModContentRegistry.RegisterCardHandGlow{TCard}" /> 加入队列，用于手牌的金色和红色发光规则。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCard">
        ///     <para xml:lang="en">Concrete <see cref="CardModel" /> type whose hand glow is configured.</para>
        ///     <para xml:lang="zh-CN">要配置手牌发光规则的具体 <see cref="CardModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="rules">
        ///     <para xml:lang="en">Gold and red hand-glow predicates for <typeparamref name="TCard" />.</para>
        ///     <para xml:lang="zh-CN">适用于 <typeparamref name="TCard" /> 的金色和红色手牌发光条件。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder CardHandGlow<TCard>(ModCardHandGlowRules rules) where TCard : CardModel
        {
            return AddStep(ctx => ctx.Content.RegisterCardHandGlow<TCard>(rules));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues typed custom hand-outline rules.</para>
        ///     <para xml:lang="zh-CN">将类型化的自定义手牌描边规则加入队列。</para>
        /// </summary>
        /// <typeparam name="TCard">
        ///     <para xml:lang="en">Concrete <see cref="CardModel" /> type whose hand outline is configured.</para>
        ///     <para xml:lang="zh-CN">要配置手牌描边规则的具体 <see cref="CardModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="rules">
        ///     <para xml:lang="en">Typed custom hand-outline rule set.</para>
        ///     <para xml:lang="zh-CN">类型化的自定义手牌描边规则集合。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder CardHandOutline<TCard>(ModCardHandOutlineRules<TCard> rules)
            where TCard : CardModel
        {
            return AddStep(ctx => ctx.Content.RegisterCardHandOutline(rules));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues one typed custom hand-outline rule.</para>
        ///     <para xml:lang="zh-CN">将一条类型化的自定义手牌描边规则加入队列。</para>
        /// </summary>
        /// <typeparam name="TCard">
        ///     <para xml:lang="en">Concrete <see cref="CardModel" /> type whose hand outline is configured.</para>
        ///     <para xml:lang="zh-CN">要配置手牌描边规则的具体 <see cref="CardModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="rule">
        ///     <para xml:lang="en">Single typed custom hand-outline switch rule.</para>
        ///     <para xml:lang="zh-CN">单条类型化的自定义手牌描边切换规则。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder CardHandOutline<TCard>(ModCardHandOutlineSwitchRule<TCard> rule)
            where TCard : CardModel
        {
            return AddStep(ctx => ctx.Content.RegisterCardHandOutline(rule));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues multiple typed custom hand-outline rules.</para>
        ///     <para xml:lang="zh-CN">将多条类型化的自定义手牌描边规则加入队列。</para>
        /// </summary>
        /// <typeparam name="TCard">
        ///     <para xml:lang="en">Concrete <see cref="CardModel" /> type whose hand outline is configured.</para>
        ///     <para xml:lang="zh-CN">要配置手牌描边规则的具体 <see cref="CardModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="rules">
        ///     <para xml:lang="en">Ordered custom hand-outline switch rules.</para>
        ///     <para xml:lang="zh-CN">有序的自定义手牌描边切换规则。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder CardHandOutline<TCard>(params ModCardHandOutlineSwitchRule<TCard>[] rules)
            where TCard : CardModel
        {
            return CardHandOutline(ModCardHandOutlineRules<TCard>.Of(rules));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues a delegate-based custom hand-outline rule.</para>
        ///     <para xml:lang="zh-CN">将基于委托的自定义手牌描边规则加入队列。</para>
        /// </summary>
        /// <typeparam name="TCard">
        ///     <para xml:lang="en">Concrete <see cref="CardModel" /> type whose hand outline is configured.</para>
        ///     <para xml:lang="zh-CN">要配置手牌描边规则的具体 <see cref="CardModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="colorWhen">
        ///     <para xml:lang="en">
        ///         Callback returning the outline <see cref="Color" /> to show for a card instance, or
        ///         <see langword="null" /> when no custom outline applies.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回卡牌实例应显示的描边 <see cref="Color" /> 的回调；不应用自定义描边时返回 <see langword="null" />。
        ///     </para>
        /// </param>
        /// <param name="priority">
        ///     <para xml:lang="en">Rule priority when multiple outline rules match. Defaults to <c>0</c>.</para>
        ///     <para xml:lang="zh-CN">多条描边规则同时匹配时的优先级；默认为 <c>0</c>。</para>
        /// </param>
        /// <param name="visibleWhenUnplayable">
        ///     <para xml:lang="en">
        ///         Whether the outline remains visible when the card cannot currently be played. Defaults to
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">卡牌当前无法打出时是否仍显示描边；默认为 <see langword="false" />。</para>
        /// </param>
        /// <param name="refreshEveryFrame">
        ///     <para xml:lang="en">
        ///         Whether <paramref name="colorWhen" /> is re-evaluated every frame while in hand. Defaults to
        ///         <see langword="true" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">卡牌位于手牌中时是否每帧重新计算 <paramref name="colorWhen" />；默认为 <see langword="true" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder CardHandOutline<TCard>(
            Func<TCard, Color?> colorWhen,
            int priority = 0,
            bool visibleWhenUnplayable = false,
            bool refreshEveryFrame = true)
            where TCard : CardModel
        {
            return AddStep(ctx => ctx.Content.RegisterCardHandOutline(
                colorWhen,
                priority,
                visibleWhenUnplayable,
                refreshEveryFrame));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues a generated placeholder card that has no custom CLR type.</para>
        ///     <para xml:lang="zh-CN">将没有自定义 CLR 类型的生成式占位卡牌加入队列。</para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Target <see cref="CardPoolModel" /> that owns the placeholder card.</para>
        ///     <para xml:lang="zh-CN">所属目标 <see cref="CardPoolModel" />。</para>
        /// </typeparam>
        /// <param name="stableEntryStem">
        ///     <para xml:lang="en">Stable local stem used to build the placeholder card's public model entry.</para>
        ///     <para xml:lang="zh-CN">用于生成占位卡牌公开模型条目的稳定局部词干。</para>
        /// </param>
        /// <param name="descriptor">
        ///     <para xml:lang="en">Optional metadata defining the generated card's cost, type, rarity, and target.</para>
        ///     <para xml:lang="zh-CN">可选元数据，用于定义生成卡牌的费用、类型、稀有度和目标方式。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder PlaceholderCard<TPool>(string stableEntryStem,
            PlaceholderCardDescriptor descriptor = default)
            where TPool : CardPoolModel
        {
            return AddStep(ctx => ctx.Content.RegisterPlaceholderCard<TPool>(stableEntryStem, descriptor));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues a concrete card type with a stable public-entry stem.</para>
        ///     <para xml:lang="zh-CN">使用稳定的公开条目词干将具体卡牌类型加入队列。</para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Target <see cref="CardPoolModel" /> that owns the card.</para>
        ///     <para xml:lang="zh-CN">所属目标 <see cref="CardPoolModel" />。</para>
        /// </typeparam>
        /// <typeparam name="TCard">
        ///     <para xml:lang="en">Concrete <see cref="CardModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="CardModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="stableEntryStem">
        ///     <para xml:lang="en">Stable local stem used to derive the card's fixed public model entry.</para>
        ///     <para xml:lang="zh-CN">用于生成卡牌固定公开模型条目的稳定局部词干。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder PlaceholderCard<TPool, TCard>(string stableEntryStem)
            where TPool : CardPoolModel
            where TCard : CardModel
        {
            return Card<TPool, TCard>(ModelPublicEntryOptions.FromStem(stableEntryStem));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues relic registration with the default public-entry options.</para>
        ///     <para xml:lang="zh-CN">使用默认公开条目选项将遗物注册加入队列。</para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Target <see cref="RelicPoolModel" /> that owns the relic.</para>
        ///     <para xml:lang="zh-CN">所属目标 <see cref="RelicPoolModel" />。</para>
        /// </typeparam>
        /// <typeparam name="TRelic">
        ///     <para xml:lang="en">Concrete <see cref="RelicModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="RelicModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder Relic<TPool, TRelic>()
            where TPool : RelicPoolModel
            where TRelic : RelicModel
        {
            return AddStep(ctx => ctx.Content.RegisterRelic<TPool, TRelic>());
        }

        /// <summary>
        ///     <para xml:lang="en">Queues relic registration with the specified public-entry options.</para>
        ///     <para xml:lang="zh-CN">使用指定的公开条目选项将遗物注册加入队列。</para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Target <see cref="RelicPoolModel" /> that owns the relic.</para>
        ///     <para xml:lang="zh-CN">所属目标 <see cref="RelicPoolModel" />。</para>
        /// </typeparam>
        /// <typeparam name="TRelic">
        ///     <para xml:lang="en">Concrete <see cref="RelicModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="RelicModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="publicEntry">
        ///     <para xml:lang="en">Options controlling the relic's stable public model entry.</para>
        ///     <para xml:lang="zh-CN">控制遗物稳定公开模型条目的选项。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder Relic<TPool, TRelic>(ModelPublicEntryOptions publicEntry)
            where TPool : RelicPoolModel
            where TRelic : RelicModel
        {
            return AddStep(ctx => ctx.Content.RegisterRelic<TPool, TRelic>(publicEntry));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues a generated placeholder relic that has no custom CLR type.</para>
        ///     <para xml:lang="zh-CN">将没有自定义 CLR 类型的生成式占位遗物加入队列。</para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Target <see cref="RelicPoolModel" /> that owns the placeholder relic.</para>
        ///     <para xml:lang="zh-CN">所属目标 <see cref="RelicPoolModel" />。</para>
        /// </typeparam>
        /// <param name="stableEntryStem">
        ///     <para xml:lang="en">Stable local stem used to build the placeholder relic's public model entry.</para>
        ///     <para xml:lang="zh-CN">用于生成占位遗物公开模型条目的稳定局部词干。</para>
        /// </param>
        /// <param name="descriptor">
        ///     <para xml:lang="en">Optional metadata defining the generated relic's rarity and display properties.</para>
        ///     <para xml:lang="zh-CN">可选元数据，用于定义生成遗物的稀有度与展示属性。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder PlaceholderRelic<TPool>(string stableEntryStem,
            PlaceholderRelicDescriptor descriptor = default)
            where TPool : RelicPoolModel
        {
            return AddStep(ctx => ctx.Content.RegisterPlaceholderRelic<TPool>(stableEntryStem, descriptor));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues a concrete relic type with a stable public-entry stem.</para>
        ///     <para xml:lang="zh-CN">使用稳定的公开条目词干将具体遗物类型加入队列。</para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Target <see cref="RelicPoolModel" /> that owns the relic.</para>
        ///     <para xml:lang="zh-CN">所属目标 <see cref="RelicPoolModel" />。</para>
        /// </typeparam>
        /// <typeparam name="TRelic">
        ///     <para xml:lang="en">Concrete <see cref="RelicModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="RelicModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="stableEntryStem">
        ///     <para xml:lang="en">Stable local stem used to derive the relic's fixed public model entry.</para>
        ///     <para xml:lang="zh-CN">用于生成遗物固定公开模型条目的稳定局部词干。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder PlaceholderRelic<TPool, TRelic>(string stableEntryStem)
            where TPool : RelicPoolModel
            where TRelic : RelicModel
        {
            return Relic<TPool, TRelic>(ModelPublicEntryOptions.FromStem(stableEntryStem));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues potion registration with the default public-entry options.</para>
        ///     <para xml:lang="zh-CN">使用默认公开条目选项将药水注册加入队列。</para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Target <see cref="PotionPoolModel" /> that owns the potion.</para>
        ///     <para xml:lang="zh-CN">所属目标 <see cref="PotionPoolModel" />。</para>
        /// </typeparam>
        /// <typeparam name="TPotion">
        ///     <para xml:lang="en">Concrete <see cref="PotionModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="PotionModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder Potion<TPool, TPotion>()
            where TPool : PotionPoolModel
            where TPotion : PotionModel
        {
            return AddStep(ctx => ctx.Content.RegisterPotion<TPool, TPotion>());
        }

        /// <summary>
        ///     <para xml:lang="en">Queues potion registration with the specified public-entry options.</para>
        ///     <para xml:lang="zh-CN">使用指定的公开条目选项将药水注册加入队列。</para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Target <see cref="PotionPoolModel" /> that owns the potion.</para>
        ///     <para xml:lang="zh-CN">所属目标 <see cref="PotionPoolModel" />。</para>
        /// </typeparam>
        /// <typeparam name="TPotion">
        ///     <para xml:lang="en">Concrete <see cref="PotionModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="PotionModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="publicEntry">
        ///     <para xml:lang="en">Options controlling the potion's stable public model entry.</para>
        ///     <para xml:lang="zh-CN">控制药水稳定公开模型条目的选项。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder Potion<TPool, TPotion>(ModelPublicEntryOptions publicEntry)
            where TPool : PotionPoolModel
            where TPotion : PotionModel
        {
            return AddStep(ctx => ctx.Content.RegisterPotion<TPool, TPotion>(publicEntry));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues a generated placeholder potion that has no custom CLR type.</para>
        ///     <para xml:lang="zh-CN">将没有自定义 CLR 类型的生成式占位药水加入队列。</para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Target <see cref="PotionPoolModel" /> that owns the placeholder potion.</para>
        ///     <para xml:lang="zh-CN">所属目标 <see cref="PotionPoolModel" />。</para>
        /// </typeparam>
        /// <param name="stableEntryStem">
        ///     <para xml:lang="en">Stable local stem used to build the placeholder potion's public model entry.</para>
        ///     <para xml:lang="zh-CN">用于生成占位药水公开模型条目的稳定局部词干。</para>
        /// </param>
        /// <param name="descriptor">
        ///     <para xml:lang="en">Optional metadata defining the generated potion's rarity, usage, and target.</para>
        ///     <para xml:lang="zh-CN">可选元数据，用于定义生成药水的稀有度、使用时机和目标方式。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder PlaceholderPotion<TPool>(string stableEntryStem,
            PlaceholderPotionDescriptor descriptor = default)
            where TPool : PotionPoolModel
        {
            return AddStep(ctx => ctx.Content.RegisterPlaceholderPotion<TPool>(stableEntryStem, descriptor));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues a concrete potion type with a stable public-entry stem.</para>
        ///     <para xml:lang="zh-CN">使用稳定的公开条目词干将具体药水类型加入队列。</para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Target <see cref="PotionPoolModel" /> that owns the potion.</para>
        ///     <para xml:lang="zh-CN">所属目标 <see cref="PotionPoolModel" />。</para>
        /// </typeparam>
        /// <typeparam name="TPotion">
        ///     <para xml:lang="en">Concrete <see cref="PotionModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="PotionModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="stableEntryStem">
        ///     <para xml:lang="en">Stable local stem used to derive the potion's fixed public model entry.</para>
        ///     <para xml:lang="zh-CN">用于生成药水固定公开模型条目的稳定局部词干。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder PlaceholderPotion<TPool, TPotion>(string stableEntryStem)
            where TPool : PotionPoolModel
            where TPotion : PotionModel
        {
            return Potion<TPool, TPotion>(ModelPublicEntryOptions.FromStem(stableEntryStem));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues <see cref="ModContentRegistry.RegisterPower{TPower}" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="ModContentRegistry.RegisterPower{TPower}" /> 加入队列。</para>
        /// </summary>
        /// <typeparam name="TPower">
        ///     <para xml:lang="en">Concrete <see cref="PowerModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="PowerModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder Power<TPower>() where TPower : PowerModel
        {
            return AddStep(ctx => ctx.Content.RegisterPower<TPower>());
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues <see cref="RitsuLibFramework.RegisterHealthBarForecast{TSource}" /> for a forecast source
        ///         that is not a power.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <see cref="RitsuLibFramework.RegisterHealthBarForecast{TSource}" /> 加入队列，
        ///         用于不属于能力的生命条预测来源。
        ///     </para>
        /// </summary>
        /// <typeparam name="TSource">
        ///     <para xml:lang="en">
        ///         Concrete <see cref="IHealthBarForecastSource" /> type with a parameterless constructor.
        ///     </para>
        ///     <para xml:lang="zh-CN">具有无参构造函数的具体 <see cref="IHealthBarForecastSource" /> 类型。</para>
        /// </typeparam>
        /// <param name="sourceId">
        ///     <para xml:lang="en">
        ///         Optional explicit source identifier; when <see langword="null" />, an identifier is derived from
        ///         <typeparamref name="TSource" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的显式来源标识；为 <see langword="null" /> 时根据 <typeparamref name="TSource" /> 推导。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder HealthBarForecast<TSource>(string? sourceId = null)
            where TSource : IHealthBarForecastSource, new()
        {
            return AddStep(ctx => RitsuLibFramework.RegisterHealthBarForecast<TSource>(ctx.ModId, sourceId));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues <see cref="ModContentRegistry.RegisterOrb{TOrb}" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="ModContentRegistry.RegisterOrb{TOrb}" /> 加入队列。</para>
        /// </summary>
        /// <typeparam name="TOrb">
        ///     <para xml:lang="en">Concrete <see cref="OrbModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="OrbModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder Orb<TOrb>() where TOrb : OrbModel
        {
            return AddStep(ctx => ctx.Content.RegisterOrb<TOrb>());
        }

        /// <summary>
        ///     <para xml:lang="en">Queues <see cref="ModContentRegistry.RegisterEnchantment{TEnchantment}" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="ModContentRegistry.RegisterEnchantment{TEnchantment}" /> 加入队列。</para>
        /// </summary>
        /// <typeparam name="TEnchantment">
        ///     <para xml:lang="en">Concrete <see cref="EnchantmentModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="EnchantmentModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder Enchantment<TEnchantment>() where TEnchantment : EnchantmentModel
        {
            return AddStep(ctx => ctx.Content.RegisterEnchantment<TEnchantment>());
        }

        /// <summary>
        ///     <para xml:lang="en">Queues <see cref="ModContentRegistry.RegisterAffliction{TAffliction}" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="ModContentRegistry.RegisterAffliction{TAffliction}" /> 加入队列。</para>
        /// </summary>
        /// <typeparam name="TAffliction">
        ///     <para xml:lang="en">Concrete <see cref="AfflictionModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="AfflictionModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder Affliction<TAffliction>() where TAffliction : AfflictionModel
        {
            return AddStep(ctx => ctx.Content.RegisterAffliction<TAffliction>());
        }

        /// <summary>
        ///     <para xml:lang="en">Queues <see cref="ModContentRegistry.RegisterAchievement{TAchievement}" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="ModContentRegistry.RegisterAchievement{TAchievement}" /> 加入队列。</para>
        /// </summary>
        /// <typeparam name="TAchievement">
        ///     <para xml:lang="en">Concrete <see cref="AchievementModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="AchievementModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder Achievement<TAchievement>() where TAchievement : AchievementModel
        {
            return AddStep(ctx => ctx.Content.RegisterAchievement<TAchievement>());
        }

        /// <summary>
        ///     <para xml:lang="en">Queues <see cref="ModContentRegistry.RegisterSingleton{TSingleton}" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="ModContentRegistry.RegisterSingleton{TSingleton}" /> 加入队列。</para>
        /// </summary>
        /// <typeparam name="TSingleton">
        ///     <para xml:lang="en">The concrete <see cref="RegisteredSingletonModel" /> type for the active game target.</para>
        ///     <para xml:lang="zh-CN">当前游戏目标对应的具体 <see cref="RegisteredSingletonModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for further registration steps.</para>
        ///     <para xml:lang="zh-CN">当前构建器，可继续添加注册步骤。</para>
        /// </returns>
        public ModContentPackBuilder Singleton<TSingleton>() where TSingleton : RegisteredSingletonModel
        {
            return AddStep(ctx => ctx.Content.RegisterSingleton<TSingleton>());
        }

        /// <summary>
        ///     <para xml:lang="en">Queues a beneficial modifier with the default list placement.</para>
        ///     <para xml:lang="zh-CN">使用默认列表位置将正面修饰符注册加入队列。</para>
        /// </summary>
        /// <typeparam name="TModifier">
        ///     <para xml:lang="en">Concrete <see cref="ModifierModel" /> type to register as a good modifier.</para>
        ///     <para xml:lang="zh-CN">要注册为正面修饰符的具体 <see cref="ModifierModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder GoodModifier<TModifier>() where TModifier : ModifierModel
        {
            return AddStep(ctx => ctx.Content.RegisterGoodModifier<TModifier>());
        }

        /// <summary>
        ///     <para xml:lang="en">Queues a beneficial modifier with an explicit list sort order.</para>
        ///     <para xml:lang="zh-CN">使用明确的列表排序顺序将正面修饰符注册加入队列。</para>
        /// </summary>
        /// <typeparam name="TModifier">
        ///     <para xml:lang="en">Concrete <see cref="ModifierModel" /> type to register as a good modifier.</para>
        ///     <para xml:lang="zh-CN">要注册为正面修饰符的具体 <see cref="ModifierModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="modifierListSortOrder">
        ///     <para xml:lang="en">Sort key ordering this modifier within the custom-mode modifier list.</para>
        ///     <para xml:lang="zh-CN">在自定义模式修饰符列表中排列此修饰符所用的排序值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder GoodModifier<TModifier>(int modifierListSortOrder) where TModifier : ModifierModel
        {
            return AddStep(ctx => ctx.Content.RegisterGoodModifier<TModifier>(modifierListSortOrder));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues a detrimental modifier with the default list placement.</para>
        ///     <para xml:lang="zh-CN">使用默认列表位置将负面修饰符注册加入队列。</para>
        /// </summary>
        /// <typeparam name="TModifier">
        ///     <para xml:lang="en">Concrete <see cref="ModifierModel" /> type to register as a bad modifier.</para>
        ///     <para xml:lang="zh-CN">要注册为负面修饰符的具体 <see cref="ModifierModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder BadModifier<TModifier>() where TModifier : ModifierModel
        {
            return AddStep(ctx => ctx.Content.RegisterBadModifier<TModifier>());
        }

        /// <summary>
        ///     <para xml:lang="en">Queues a detrimental modifier with an explicit list sort order.</para>
        ///     <para xml:lang="zh-CN">使用明确的列表排序顺序将负面修饰符注册加入队列。</para>
        /// </summary>
        /// <typeparam name="TModifier">
        ///     <para xml:lang="en">Concrete <see cref="ModifierModel" /> type to register as a bad modifier.</para>
        ///     <para xml:lang="zh-CN">要注册为负面修饰符的具体 <see cref="ModifierModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="modifierListSortOrder">
        ///     <para xml:lang="en">Sort key ordering this modifier within the custom-mode modifier list.</para>
        ///     <para xml:lang="zh-CN">在自定义模式修饰符列表中排列此修饰符所用的排序值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder BadModifier<TModifier>(int modifierListSortOrder) where TModifier : ModifierModel
        {
            return AddStep(ctx => ctx.Content.RegisterBadModifier<TModifier>(modifierListSortOrder));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues <see cref="ModContentRegistry.RegisterMutuallyExclusiveModifierGroup(Type[])" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <see cref="ModContentRegistry.RegisterMutuallyExclusiveModifierGroup(Type[])" /> 加入队列。
        ///     </para>
        /// </summary>
        /// <param name="modifierTypes">
        ///     <para xml:lang="en">Concrete <see cref="ModifierModel" /> types that cannot be enabled together.</para>
        ///     <para xml:lang="zh-CN">不能同时启用的具体 <see cref="ModifierModel" /> 类型集合。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder MutuallyExclusiveModifierGroup(params Type[] modifierTypes)
        {
            return AddStep(ctx => ctx.Content.RegisterMutuallyExclusiveModifierGroup(modifierTypes));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues <see cref="ModContentRegistry.RegisterSharedCardPool{TPool}" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="ModContentRegistry.RegisterSharedCardPool{TPool}" /> 加入队列。</para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Concrete shared <see cref="CardPoolModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体共享 <see cref="CardPoolModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder SharedCardPool<TPool>() where TPool : CardPoolModel
        {
            return AddStep(ctx => ctx.Content.RegisterSharedCardPool<TPool>());
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues a shared-pool filter for the card library compendium.
        ///     </para>
        ///     <para xml:lang="zh-CN">将卡牌库百科大全的共享卡池筛选器加入队列。</para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Concrete shared <see cref="CardPoolModel" /> type represented by the filter.</para>
        ///     <para xml:lang="zh-CN">该筛选器对应的具体共享 <see cref="CardPoolModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="stableId">
        ///     <para xml:lang="en">Globally unique filter ID containing only ASCII letters, digits, and underscores.</para>
        ///     <para xml:lang="zh-CN">全局唯一的筛选器 ID，仅可包含 ASCII 字母、数字与下划线。</para>
        /// </param>
        /// <param name="iconTexturePath">
        ///     <para xml:lang="en">Godot resource path of the filter button icon texture.</para>
        ///     <para xml:lang="zh-CN">筛选器按钮图标贴图的 Godot 资源路径。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder CardLibraryCompendiumSharedPoolFilter<TPool>(string stableId,
            string iconTexturePath)
            where TPool : CardPoolModel
        {
            return AddStep(ctx =>
                ctx.Content.RegisterCardLibraryCompendiumSharedPoolFilter<TPool>(stableId, iconTexturePath));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues a shared-pool filter with placement rules for the card library compendium.
        ///     </para>
        ///     <para xml:lang="zh-CN">将带有位置规则的卡牌库百科大全共享卡池筛选器加入队列。</para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Concrete shared <see cref="CardPoolModel" /> type represented by the filter.</para>
        ///     <para xml:lang="zh-CN">该筛选器对应的具体共享 <see cref="CardPoolModel" /> 类型。</para>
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
        ///         Optional ordered placement preferences; when <see langword="null" /> or empty, the filter is appended
        ///         to the end of the filter strip.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的有序放置偏好；为 <see langword="null" /> 或空时追加到筛选器条末尾。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder CardLibraryCompendiumSharedPoolFilter<TPool>(
            string stableId,
            string iconTexturePath,
            IReadOnlyList<CardLibraryCompendiumPlacementRule>? placementRules)
            where TPool : CardPoolModel
        {
            return AddStep(ctx =>
                ctx.Content.RegisterCardLibraryCompendiumSharedPoolFilter<TPool>(stableId, iconTexturePath,
                    placementRules));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues <see cref="ModContentRegistry.RegisterSharedRelicPool{TPool}" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="ModContentRegistry.RegisterSharedRelicPool{TPool}" /> 加入队列。</para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Concrete shared <see cref="RelicPoolModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体共享 <see cref="RelicPoolModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder SharedRelicPool<TPool>() where TPool : RelicPoolModel
        {
            return AddStep(ctx => ctx.Content.RegisterSharedRelicPool<TPool>());
        }

        /// <summary>
        ///     <para xml:lang="en">Queues <see cref="ModContentRegistry.RegisterSharedPotionPool{TPool}" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="ModContentRegistry.RegisterSharedPotionPool{TPool}" /> 加入队列。</para>
        /// </summary>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Concrete shared <see cref="PotionPoolModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体共享 <see cref="PotionPoolModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder SharedPotionPool<TPool>() where TPool : PotionPoolModel
        {
            return AddStep(ctx => ctx.Content.RegisterSharedPotionPool<TPool>());
        }

        /// <summary>
        ///     <para xml:lang="en">Queues <see cref="ModContentRegistry.RegisterSharedEvent{TEvent}" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="ModContentRegistry.RegisterSharedEvent{TEvent}" /> 加入队列。</para>
        /// </summary>
        /// <typeparam name="TEvent">
        ///     <para xml:lang="en">Concrete shared <see cref="EventModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体共享 <see cref="EventModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder SharedEvent<TEvent>() where TEvent : EventModel
        {
            return AddStep(ctx => ctx.Content.RegisterSharedEvent<TEvent>());
        }

        /// <summary>
        ///     <para xml:lang="en">Queues <see cref="ModContentRegistry.RegisterActEvent{TAct,TEvent}" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="ModContentRegistry.RegisterActEvent{TAct,TEvent}" /> 加入队列。</para>
        /// </summary>
        /// <typeparam name="TAct">
        ///     <para xml:lang="en">Target <see cref="ActModel" /> whose event pool receives the event.</para>
        ///     <para xml:lang="zh-CN">接收此事件的目标 <see cref="ActModel" />。</para>
        /// </typeparam>
        /// <typeparam name="TEvent">
        ///     <para xml:lang="en">Concrete <see cref="EventModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="EventModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder ActEvent<TAct, TEvent>()
            where TAct : ActModel
            where TEvent : EventModel
        {
            return AddStep(ctx => ctx.Content.RegisterActEvent<TAct, TEvent>());
        }

        /// <summary>
        ///     <para xml:lang="en">Queues <see cref="ModContentRegistry.RegisterSharedAncient{TAncient}" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="ModContentRegistry.RegisterSharedAncient{TAncient}" /> 加入队列。</para>
        /// </summary>
        /// <typeparam name="TAncient">
        ///     <para xml:lang="en">Concrete shared <see cref="AncientEventModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体共享 <see cref="AncientEventModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder SharedAncient<TAncient>() where TAncient : AncientEventModel
        {
            return AddStep(ctx => ctx.Content.RegisterSharedAncient<TAncient>());
        }

        /// <summary>
        ///     <para xml:lang="en">Queues <see cref="ModContentRegistry.RegisterActAncient{TAct,TAncient}" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="ModContentRegistry.RegisterActAncient{TAct,TAncient}" /> 加入队列。</para>
        /// </summary>
        /// <typeparam name="TAct">
        ///     <para xml:lang="en">Target <see cref="ActModel" /> whose Ancient pool receives the Ancient.</para>
        ///     <para xml:lang="zh-CN">接收此先古之民的目标 <see cref="ActModel" />。</para>
        /// </typeparam>
        /// <typeparam name="TAncient">
        ///     <para xml:lang="en">Concrete <see cref="AncientEventModel" /> type to register.</para>
        ///     <para xml:lang="zh-CN">要注册的具体 <see cref="AncientEventModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder ActAncient<TAct, TAncient>()
            where TAct : ActModel
            where TAncient : AncientEventModel
        {
            return AddStep(ctx => ctx.Content.RegisterActAncient<TAct, TAncient>());
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues <see cref="ModContentRegistry.RegisterAncientOption{TAncient}" /> to add an initial option.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <see cref="ModContentRegistry.RegisterAncientOption{TAncient}" /> 加入队列，以添加初始选项。
        ///     </para>
        /// </summary>
        /// <typeparam name="TAncient">
        ///     <para xml:lang="en">Target <see cref="AncientEventModel" /> receiving the initial option.</para>
        ///     <para xml:lang="zh-CN">接收初始选项的目标 <see cref="AncientEventModel" />。</para>
        /// </typeparam>
        /// <param name="rule">
        ///     <para xml:lang="en">Rule describing the initial option to contribute.</para>
        ///     <para xml:lang="zh-CN">描述要添加的初始选项的规则。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder AncientOption<TAncient>(ModAncientOptionRule rule)
            where TAncient : AncientEventModel
        {
            return AddStep(ctx => ctx.Content.RegisterAncientOption<TAncient>(rule));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues a card for the Trash Heap's Grab pool.</para>
        ///     <para xml:lang="zh-CN">将卡牌加入“垃圾堆”事件“随便拿点垃圾”候选池的注册队列。</para>
        /// </summary>
        /// <typeparam name="TCard">
        ///     <para xml:lang="en">Concrete <see cref="CardModel" /> type to add to the Grab candidate pool.</para>
        ///     <para xml:lang="zh-CN">要加入“随便拿点垃圾”候选池的具体 <see cref="CardModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder TrashHeapCard<TCard>()
            where TCard : CardModel
        {
            return AddStep(ctx => ctx.Content.RegisterTrashHeapCard<TCard>());
        }

        /// <summary>
        ///     <para xml:lang="en">Queues a relic for the Trash Heap's Dive In pool.</para>
        ///     <para xml:lang="zh-CN">将遗物加入“垃圾堆”事件“扎进垃圾堆”候选池的注册队列。</para>
        /// </summary>
        /// <typeparam name="TRelic">
        ///     <para xml:lang="en">Concrete <see cref="RelicModel" /> type to add to the Dive In candidate pool.</para>
        ///     <para xml:lang="zh-CN">要加入“扎进垃圾堆”候选池的具体 <see cref="RelicModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder TrashHeapRelic<TRelic>()
            where TRelic : RelicModel
        {
            return AddStep(ctx => ctx.Content.RegisterTrashHeapRelic<TRelic>());
        }

        /// <summary>
        ///     <para xml:lang="en">Queues <see cref="ModSmartFormatExtensionRegistry.Register{TFormatter}" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="ModSmartFormatExtensionRegistry.Register{TFormatter}" /> 加入队列。</para>
        /// </summary>
        /// <typeparam name="TFormatter">
        ///     <para xml:lang="en">Concrete SmartFormat <see cref="IFormatter" /> type with a parameterless constructor.</para>
        ///     <para xml:lang="zh-CN">具有无参构造函数的具体 SmartFormat <see cref="IFormatter" /> 类型。</para>
        /// </typeparam>
        /// <param name="order">
        ///     <para xml:lang="en">Relative registration order among custom formatters. Defaults to <c>0</c>.</para>
        ///     <para xml:lang="zh-CN">在自定义格式化器中的相对注册顺序；默认为 <c>0</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder SmartFormatter<TFormatter>(int order = 0)
            where TFormatter : IFormatter, new()
        {
            return AddStep(ctx => ctx.SmartFormat.Register<TFormatter>(order));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues <see cref="ModSmartFormatExtensionRegistry.RegisterFormatterType" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="ModSmartFormatExtensionRegistry.RegisterFormatterType" /> 加入队列。</para>
        /// </summary>
        /// <param name="formatterType">
        ///     <para xml:lang="en">Concrete <see cref="IFormatter" /> CLR type to instantiate and register.</para>
        ///     <para xml:lang="zh-CN">要实例化并注册的具体 <see cref="IFormatter" /> CLR 类型。</para>
        /// </param>
        /// <param name="order">
        ///     <para xml:lang="en">Relative registration order among custom formatters. Defaults to <c>0</c>.</para>
        ///     <para xml:lang="zh-CN">在自定义格式化器中的相对注册顺序；默认为 <c>0</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder SmartFormatter(Type formatterType, int order = 0)
        {
            return AddStep(ctx => ctx.SmartFormat.RegisterFormatterType(formatterType, order));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues <see cref="ModSmartFormatExtensionRegistry.RegisterSource{TSource}" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="ModSmartFormatExtensionRegistry.RegisterSource{TSource}" /> 加入队列。</para>
        /// </summary>
        /// <typeparam name="TSource">
        ///     <para xml:lang="en">Concrete SmartFormat <see cref="ISource" /> type with a parameterless constructor.</para>
        ///     <para xml:lang="zh-CN">具有无参构造函数的具体 SmartFormat <see cref="ISource" /> 类型。</para>
        /// </typeparam>
        /// <param name="order">
        ///     <para xml:lang="en">Relative registration order among custom sources. Defaults to <c>0</c>.</para>
        ///     <para xml:lang="zh-CN">在自定义数据源中的相对注册顺序；默认为 <c>0</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder SmartFormatSource<TSource>(int order = 0)
            where TSource : ISource, new()
        {
            return AddStep(ctx => ctx.SmartFormat.RegisterSource<TSource>(order));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues <see cref="ModSmartFormatExtensionRegistry.RegisterSourceType" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="ModSmartFormatExtensionRegistry.RegisterSourceType" /> 加入队列。</para>
        /// </summary>
        /// <param name="sourceType">
        ///     <para xml:lang="en">Concrete <see cref="ISource" /> CLR type to instantiate and register.</para>
        ///     <para xml:lang="zh-CN">要实例化并注册的具体 <see cref="ISource" /> CLR 类型。</para>
        /// </param>
        /// <param name="order">
        ///     <para xml:lang="en">Relative registration order among custom sources. Defaults to <c>0</c>.</para>
        ///     <para xml:lang="zh-CN">在自定义数据源中的相对注册顺序；默认为 <c>0</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder SmartFormatSource(Type sourceType, int order = 0)
        {
            return AddStep(ctx => ctx.SmartFormat.RegisterSourceType(sourceType, order));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues a card keyword whose qualified ID also identifies its localization entries.
        ///     </para>
        ///     <para xml:lang="zh-CN">将限定 ID 同时用作本地化条目标识的卡牌关键词注册加入队列。</para>
        /// </summary>
        /// <param name="localKeywordStem">
        ///     <para xml:lang="en">Mod-local keyword stem combined with the mod ID to form the qualified keyword ID.</para>
        ///     <para xml:lang="zh-CN">模组内的局部关键词词干，将与模组 ID 组合生成限定关键词 ID。</para>
        /// </param>
        /// <param name="iconPath">
        ///     <para xml:lang="en">Optional Godot resource path for the keyword hover-tip icon.</para>
        ///     <para xml:lang="zh-CN">关键词悬停提示图标的可选 Godot 资源路径。</para>
        /// </param>
        /// <param name="cardDescriptionPlacement">
        ///     <para xml:lang="en">Where the keyword label is automatically rendered in card descriptions.</para>
        ///     <para xml:lang="zh-CN">关键词标签在卡牌描述中的自动显示位置。</para>
        /// </param>
        /// <param name="includeInCardHoverTip">
        ///     <para xml:lang="en">
        ///         Whether cards carrying this keyword automatically include its hover tip.
        ///     </para>
        ///     <para xml:lang="zh-CN">带有此关键词的卡牌是否自动包含其悬停提示。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder CardKeywordOwnedByLocNamespace(
            string localKeywordStem,
            string? iconPath,
            ModKeywordCardDescriptionPlacement cardDescriptionPlacement,
            bool includeInCardHoverTip)
        {
            return AddStep(ctx =>
                ctx.Keywords.RegisterCardKeywordOwnedByLocNamespace(localKeywordStem, iconPath,
                    cardDescriptionPlacement, includeInCardHoverTip));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues a mod-qualified card keyword with the legacy hover-tip defaults.
        ///     </para>
        ///     <para xml:lang="zh-CN">使用旧版悬停提示默认值将模组限定的卡牌关键词注册加入队列。</para>
        /// </summary>
        /// <param name="localKeywordStem">
        ///     <para xml:lang="en">Mod-local keyword stem combined with the mod ID to form the qualified keyword ID.</para>
        ///     <para xml:lang="zh-CN">模组内的局部关键词词干，将与模组 ID 组合生成限定关键词 ID。</para>
        /// </param>
        /// <param name="iconPath">
        ///     <para xml:lang="en">Optional Godot resource path for the keyword hover-tip icon.</para>
        ///     <para xml:lang="zh-CN">关键词悬停提示图标的可选 Godot 资源路径。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder CardKeywordOwnedByLocNamespace(
            string localKeywordStem,
            string? iconPath = null)
        {
            return CardKeywordOwnedByLocNamespace(
                localKeywordStem,
                iconPath,
                ModKeywordCardDescriptionPlacement.None,
                true);
        }

        /// <summary>
        ///     <para xml:lang="en">Queues a mod-owned keyword using a local stem.</para>
        ///     <para xml:lang="zh-CN">使用本地词干将模组所属关键词注册加入队列。</para>
        /// </summary>
        /// <param name="localKeywordStem">
        ///     <para xml:lang="en">Mod-local keyword stem combined with the mod ID to form the qualified keyword ID.</para>
        ///     <para xml:lang="zh-CN">模组内的局部关键词词干，将与模组 ID 组合生成限定关键词 ID。</para>
        /// </param>
        /// <param name="titleTable">
        ///     <para xml:lang="en">Localization table containing the keyword's title entry.</para>
        ///     <para xml:lang="zh-CN">包含关键词标题条目的本地化表名。</para>
        /// </param>
        /// <param name="titleKey">
        ///     <para xml:lang="en">
        ///         Optional localization key for the title; when <see langword="null" />, derived from the keyword ID.
        ///     </para>
        ///     <para xml:lang="zh-CN">标题的可选本地化键；为 <see langword="null" /> 时根据关键词 ID 推导。</para>
        /// </param>
        /// <param name="descriptionTable">
        ///     <para xml:lang="en">
        ///         Optional localization table for the description; when <see langword="null" />,
        ///         <paramref name="titleTable" /> is reused.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         描述的可选本地化表名；为 <see langword="null" /> 时复用 <paramref name="titleTable" />。
        ///     </para>
        /// </param>
        /// <param name="descriptionKey">
        ///     <para xml:lang="en">
        ///         Optional localization key for the description; when <see langword="null" />, derived from the keyword ID.
        ///     </para>
        ///     <para xml:lang="zh-CN">描述的可选本地化键；为 <see langword="null" /> 时根据关键词 ID 推导。</para>
        /// </param>
        /// <param name="iconPath">
        ///     <para xml:lang="en">Optional Godot resource path for the keyword hover-tip icon.</para>
        ///     <para xml:lang="zh-CN">关键词悬停提示图标的可选 Godot 资源路径。</para>
        /// </param>
        /// <param name="cardDescriptionPlacement">
        ///     <para xml:lang="en">Where the keyword label is automatically rendered in card descriptions.</para>
        ///     <para xml:lang="zh-CN">关键词标签在卡牌描述中的自动显示位置。</para>
        /// </param>
        /// <param name="includeInCardHoverTip">
        ///     <para xml:lang="en">
        ///         Whether cards carrying this keyword automatically include its hover tip.
        ///     </para>
        ///     <para xml:lang="zh-CN">带有此关键词的卡牌是否自动包含其悬停提示。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder KeywordOwned(
            string localKeywordStem,
            string titleTable,
            string? titleKey,
            string? descriptionTable,
            string? descriptionKey,
            string? iconPath,
            ModKeywordCardDescriptionPlacement cardDescriptionPlacement,
            bool includeInCardHoverTip)
        {
            return AddStep(ctx =>
                ctx.Keywords.RegisterOwned(localKeywordStem, titleTable, titleKey, descriptionTable, descriptionKey,
                    iconPath, cardDescriptionPlacement, includeInCardHoverTip));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues a mod-owned keyword with the legacy hover-tip defaults.</para>
        ///     <para xml:lang="zh-CN">使用旧版悬停提示默认值将模组所属关键词注册加入队列。</para>
        /// </summary>
        /// <param name="localKeywordStem">
        ///     <para xml:lang="en">Mod-local keyword stem combined with the mod ID to form the qualified keyword ID.</para>
        ///     <para xml:lang="zh-CN">模组内的局部关键词词干，将与模组 ID 组合生成限定关键词 ID。</para>
        /// </param>
        /// <param name="titleTable">
        ///     <para xml:lang="en">
        ///         Localization table containing the keyword's title entry. Defaults to <c>card_keywords</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">包含关键词标题条目的本地化表名；默认为 <c>card_keywords</c>。</para>
        /// </param>
        /// <param name="titleKey">
        ///     <para xml:lang="en">
        ///         Optional localization key for the title; when <see langword="null" />, derived from the keyword ID.
        ///     </para>
        ///     <para xml:lang="zh-CN">标题的可选本地化键；为 <see langword="null" /> 时根据关键词 ID 推导。</para>
        /// </param>
        /// <param name="descriptionTable">
        ///     <para xml:lang="en">
        ///         Optional localization table for the description; when <see langword="null" />,
        ///         <paramref name="titleTable" /> is reused.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         描述的可选本地化表名；为 <see langword="null" /> 时复用 <paramref name="titleTable" />。
        ///     </para>
        /// </param>
        /// <param name="descriptionKey">
        ///     <para xml:lang="en">
        ///         Optional localization key for the description; when <see langword="null" />, derived from the keyword ID.
        ///     </para>
        ///     <para xml:lang="zh-CN">描述的可选本地化键；为 <see langword="null" /> 时根据关键词 ID 推导。</para>
        /// </param>
        /// <param name="iconPath">
        ///     <para xml:lang="en">Optional Godot resource path for the keyword hover-tip icon.</para>
        ///     <para xml:lang="zh-CN">关键词悬停提示图标的可选 Godot 资源路径。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder KeywordOwned(
            string localKeywordStem,
            string titleTable = "card_keywords",
            string? titleKey = null,
            string? descriptionTable = null,
            string? descriptionKey = null,
            string? iconPath = null)
        {
            return KeywordOwned(
                localKeywordStem,
                titleTable,
                titleKey,
                descriptionTable,
                descriptionKey,
                iconPath,
                ModKeywordCardDescriptionPlacement.None,
                true);
        }

        /// <summary>
        ///     <para xml:lang="en">Queues <see cref="ModTimelineRegistry.RegisterEpoch{TEpoch}" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="ModTimelineRegistry.RegisterEpoch{TEpoch}" /> 加入队列。</para>
        /// </summary>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Concrete <see cref="EpochModel" /> type with a parameterless constructor.</para>
        ///     <para xml:lang="zh-CN">具有无参构造函数的具体 <see cref="EpochModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder Epoch<TEpoch>() where TEpoch : EpochModel, new()
        {
            return AddStep(ctx => ctx.Timeline.RegisterEpoch<TEpoch>());
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues an epoch registration and its position in a story column.
        ///     </para>
        ///     <para xml:lang="zh-CN">将历史节点注册及其在故事列中的顺序加入队列。</para>
        /// </summary>
        /// <typeparam name="TStory">
        ///     <para xml:lang="en">Owning <see cref="StoryModel" /> type whose column includes the epoch.</para>
        ///     <para xml:lang="zh-CN">包含该历史节点的所属 <see cref="StoryModel" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Concrete <see cref="EpochModel" /> type to register in the story.</para>
        ///     <para xml:lang="zh-CN">要注册到该故事中的具体 <see cref="EpochModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder StoryEpoch<TStory, TEpoch>()
            where TStory : StoryModel, new()
            where TEpoch : EpochModel, new()
        {
            return AddStep(ctx => ctx.Timeline.RegisterStoryEpoch<TStory, TEpoch>());
        }

        /// <summary>
        ///     <para xml:lang="en">Queues an explicit timeline slot for a <see cref="ModEpochTemplate" />.</para>
        ///     <para xml:lang="zh-CN">为 <see cref="ModEpochTemplate" /> 将明确的时间线槽位加入队列。</para>
        /// </summary>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Concrete <see cref="ModEpochTemplate" /> type to place on the timeline.</para>
        ///     <para xml:lang="zh-CN">要放置到时间线上的具体 <see cref="ModEpochTemplate" /> 类型。</para>
        /// </typeparam>
        /// <param name="era">
        ///     <para xml:lang="en">Target <see cref="EpochEra" /> column on the timeline.</para>
        ///     <para xml:lang="zh-CN">时间线上的目标 <see cref="EpochEra" /> 列。</para>
        /// </param>
        /// <param name="eraPosition">
        ///     <para xml:lang="en">Non-negative vertical slot index within <paramref name="era" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="era" /> 列内非负的纵向槽位索引。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder ModEpochTimelineSlot<TEpoch>(EpochEra era, int eraPosition)
            where TEpoch : ModEpochTemplate
        {
            return AddStep(ctx =>
                ModTimelineLayoutRegistry.RegisterTimelineSlot(typeof(TEpoch), era, eraPosition, ctx.ModId));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues an automatically positioned timeline slot in the specified era.</para>
        ///     <para xml:lang="zh-CN">将在指定 <see cref="EpochEra" /> 列中自动定位的时间线槽位加入队列。</para>
        /// </summary>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Concrete <see cref="ModEpochTemplate" /> type to place on the timeline.</para>
        ///     <para xml:lang="zh-CN">要放置到时间线上的具体 <see cref="ModEpochTemplate" /> 类型。</para>
        /// </typeparam>
        /// <param name="era">
        ///     <para xml:lang="en">Target <see cref="EpochEra" /> column in which to claim the first free slot.</para>
        ///     <para xml:lang="zh-CN">用于占用首个空闲槽位的目标 <see cref="EpochEra" /> 列。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder ModEpochAutoTimelineSlot<TEpoch>(EpochEra era)
            where TEpoch : ModEpochTemplate
        {
            return AddStep(ctx => ModTimelineLayoutRegistry.RegisterAutoTimelineSlot(typeof(TEpoch), era, ctx.ModId));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues an automatic timeline slot before an era column.</para>
        ///     <para xml:lang="zh-CN">将自动定位在指定 <see cref="EpochEra" /> 列之前的时间线槽位加入队列。</para>
        /// </summary>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Concrete <see cref="ModEpochTemplate" /> type to place on the timeline.</para>
        ///     <para xml:lang="zh-CN">要放置到时间线上的具体 <see cref="ModEpochTemplate" /> 类型。</para>
        /// </typeparam>
        /// <param name="anchorEra">
        ///     <para xml:lang="en">Anchor <see cref="EpochEra" /> column before which to search for a free slot.</para>
        ///     <para xml:lang="zh-CN">作为锚点的 <see cref="EpochEra" /> 列，将在其前方搜索空闲槽位。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder ModEpochAutoTimelineSlotBeforeColumn<TEpoch>(EpochEra anchorEra)
            where TEpoch : ModEpochTemplate
        {
            return AddStep(ctx =>
                ModTimelineLayoutRegistry.RegisterAutoTimelineSlotBeforeEraColumn(typeof(TEpoch), anchorEra,
                    ctx.ModId));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues an automatic timeline slot after an era column.</para>
        ///     <para xml:lang="zh-CN">将自动定位在指定 <see cref="EpochEra" /> 列之后的时间线槽位加入队列。</para>
        /// </summary>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Concrete <see cref="ModEpochTemplate" /> type to place on the timeline.</para>
        ///     <para xml:lang="zh-CN">要放置到时间线上的具体 <see cref="ModEpochTemplate" /> 类型。</para>
        /// </typeparam>
        /// <param name="anchorEra">
        ///     <para xml:lang="en">Anchor <see cref="EpochEra" /> column after which to search for a free slot.</para>
        ///     <para xml:lang="zh-CN">作为锚点的 <see cref="EpochEra" /> 列，将在其后方搜索空闲槽位。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder ModEpochAutoTimelineSlotAfterColumn<TEpoch>(EpochEra anchorEra)
            where TEpoch : ModEpochTemplate
        {
            return AddStep(ctx =>
                ModTimelineLayoutRegistry.RegisterAutoTimelineSlotAfterEraColumn(typeof(TEpoch), anchorEra, ctx.ModId));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues an automatic timeline slot within an era column.</para>
        ///     <para xml:lang="zh-CN">将自动定位在指定 <see cref="EpochEra" /> 列内的新时间线槽位加入队列。</para>
        /// </summary>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Concrete <see cref="ModEpochTemplate" /> type to place on the timeline.</para>
        ///     <para xml:lang="zh-CN">要放置到时间线上的具体 <see cref="ModEpochTemplate" /> 类型。</para>
        /// </typeparam>
        /// <param name="anchorEra">
        ///     <para xml:lang="en">Anchor <see cref="EpochEra" /> column in which to place the slot.</para>
        ///     <para xml:lang="zh-CN">作为放置目标的锚点 <see cref="EpochEra" /> 列。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder ModEpochAutoTimelineSlotInColumn<TEpoch>(EpochEra anchorEra)
            where TEpoch : ModEpochTemplate
        {
            return AddStep(ctx =>
                ModTimelineLayoutRegistry.RegisterAutoTimelineSlotInEraColumn(typeof(TEpoch), anchorEra, ctx.ModId));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues an automatic timeline slot before a reference epoch's column.</para>
        ///     <para xml:lang="zh-CN">将自动定位在参考历史节点所在列之前的时间线槽位加入队列。</para>
        /// </summary>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Concrete <see cref="ModEpochTemplate" /> type to place on the timeline.</para>
        ///     <para xml:lang="zh-CN">要放置到时间线上的具体 <see cref="ModEpochTemplate" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TReferenceEpoch">
        ///     <para xml:lang="en">Reference <see cref="EpochModel" /> whose column serves as the anchor.</para>
        ///     <para xml:lang="zh-CN">提供锚点列的参考 <see cref="EpochModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder ModEpochAutoTimelineSlotBeforeEpochColumn<TEpoch, TReferenceEpoch>()
            where TEpoch : ModEpochTemplate
            where TReferenceEpoch : EpochModel, new()
        {
            return AddStep(ctx =>
                ModTimelineLayoutRegistry.RegisterAutoTimelineSlotBeforeEpochColumn(typeof(TEpoch),
                    typeof(TReferenceEpoch), ctx.ModId));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues an automatic timeline slot after a reference epoch's column.</para>
        ///     <para xml:lang="zh-CN">将自动定位在参考历史节点所在列之后的时间线槽位加入队列。</para>
        /// </summary>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Concrete <see cref="ModEpochTemplate" /> type to place on the timeline.</para>
        ///     <para xml:lang="zh-CN">要放置到时间线上的具体 <see cref="ModEpochTemplate" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TReferenceEpoch">
        ///     <para xml:lang="en">Reference <see cref="EpochModel" /> whose column serves as the anchor.</para>
        ///     <para xml:lang="zh-CN">提供锚点列的参考 <see cref="EpochModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder ModEpochAutoTimelineSlotAfterEpochColumn<TEpoch, TReferenceEpoch>()
            where TEpoch : ModEpochTemplate
            where TReferenceEpoch : EpochModel, new()
        {
            return AddStep(ctx =>
                ModTimelineLayoutRegistry.RegisterAutoTimelineSlotAfterEpochColumn(typeof(TEpoch),
                    typeof(TReferenceEpoch), ctx.ModId));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues an automatic timeline slot in a reference epoch's column.</para>
        ///     <para xml:lang="zh-CN">将自动定位在参考历史节点所在列内的时间线槽位加入队列。</para>
        /// </summary>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Concrete <see cref="ModEpochTemplate" /> type to place on the timeline.</para>
        ///     <para xml:lang="zh-CN">要放置到时间线上的具体 <see cref="ModEpochTemplate" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TReferenceEpoch">
        ///     <para xml:lang="en">Reference <see cref="EpochModel" /> whose column serves as the anchor.</para>
        ///     <para xml:lang="zh-CN">提供锚点列的参考 <see cref="EpochModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder ModEpochAutoTimelineSlotInEpochColumn<TEpoch, TReferenceEpoch>()
            where TEpoch : ModEpochTemplate
            where TReferenceEpoch : EpochModel, new()
        {
            return AddStep(ctx =>
                ModTimelineLayoutRegistry.RegisterAutoTimelineSlotInEpochColumn(typeof(TEpoch),
                    typeof(TReferenceEpoch), ctx.ModId));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues a <see cref="TimelineColumnPackEntry{TStory}" /> that defines column order and per-epoch
        ///         unlock bindings in one fluent block.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <see cref="TimelineColumnPackEntry{TStory}" /> 加入队列，以一个流式配置块定义列顺序和各历史节点的解锁绑定。
        ///     </para>
        /// </summary>
        /// <typeparam name="TStory">
        ///     <para xml:lang="en">Concrete <see cref="StoryModel" /> type owning the timeline column.</para>
        ///     <para xml:lang="zh-CN">所属时间线列的具体 <see cref="StoryModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="configure">
        ///     <para xml:lang="en">Callback that configures the <see cref="TimelineColumnBuilder{TStory}" />.</para>
        ///     <para xml:lang="zh-CN">用于配置 <see cref="TimelineColumnBuilder{TStory}" /> 的回调。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder TimelineColumn<TStory>(Action<TimelineColumnBuilder<TStory>> configure)
            where TStory : StoryModel, new()
        {
            ArgumentNullException.ThrowIfNull(configure);
            return PackEntry(new TimelineColumnPackEntry<TStory>(configure));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues <see cref="ModTimelineRegistry.RegisterStory{TStory}" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="ModTimelineRegistry.RegisterStory{TStory}" /> 加入队列。</para>
        /// </summary>
        /// <typeparam name="TStory">
        ///     <para xml:lang="en">Concrete <see cref="StoryModel" /> type with a parameterless constructor.</para>
        ///     <para xml:lang="zh-CN">具有无参构造函数的具体 <see cref="StoryModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder Story<TStory>() where TStory : StoryModel, new()
        {
            return AddStep(ctx => ctx.Timeline.RegisterStory<TStory>());
        }

        /// <summary>
        ///     <para xml:lang="en">Queues <see cref="ModUnlockRegistry.RequireEpoch{TModel,TEpoch}" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="ModUnlockRegistry.RequireEpoch{TModel,TEpoch}" /> 加入队列。</para>
        /// </summary>
        /// <typeparam name="TModel">
        ///     <para xml:lang="en">Concrete <see cref="AbstractModel" /> type gated by <typeparamref name="TEpoch" />.</para>
        ///     <para xml:lang="zh-CN">受 <typeparamref name="TEpoch" /> 解锁限制的具体 <see cref="AbstractModel" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Required <see cref="EpochModel" /> type that unlocks <typeparamref name="TModel" />.</para>
        ///     <para xml:lang="zh-CN">解锁 <typeparamref name="TModel" /> 所需的 <see cref="EpochModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder RequireEpoch<TModel, TEpoch>()
            where TModel : AbstractModel
            where TEpoch : EpochModel, new()
        {
            return AddStep(ctx => ctx.Unlocks.RequireEpoch<TModel, TEpoch>());
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues a binding that requires <typeparamref name="TEpoch" /> for each card declared by that epoch.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将绑定加入队列，使该历史节点声明的每张卡牌均需先解锁 <typeparamref name="TEpoch" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Concrete <see cref="CardUnlockEpochTemplate" /> declaring the gated cards.</para>
        ///     <para xml:lang="zh-CN">声明受限卡牌的具体 <see cref="CardUnlockEpochTemplate" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder BindCardUnlockEpoch<TEpoch>()
            where TEpoch : CardUnlockEpochTemplate, new()
        {
            return PackEntry(new BindCardUnlockEpochPackEntry<TEpoch>());
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues a binding that requires <typeparamref name="TEpoch" /> for each relic declared by that epoch.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将绑定加入队列，使该历史节点声明的每件遗物均需先解锁 <typeparamref name="TEpoch" />。
        ///     </para>
        /// </summary>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Concrete <see cref="RelicUnlockEpochTemplate" /> declaring the gated relics.</para>
        ///     <para xml:lang="zh-CN">声明受限遗物的具体 <see cref="RelicUnlockEpochTemplate" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder BindRelicUnlockEpoch<TEpoch>()
            where TEpoch : RelicUnlockEpochTemplate, new()
        {
            return PackEntry(new BindRelicUnlockEpochPackEntry<TEpoch>());
        }

        /// <summary>
        ///     <para xml:lang="en">Queues explicit card unlock content for <typeparamref name="TEpoch" />.</para>
        ///     <para xml:lang="zh-CN">为 <typeparamref name="TEpoch" /> 将明确的卡牌解锁内容加入队列。</para>
        /// </summary>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Concrete <see cref="EpochModel" /> type that unlocks the supplied cards.</para>
        ///     <para xml:lang="zh-CN">解锁指定卡牌的具体 <see cref="EpochModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="cardTypes">
        ///     <para xml:lang="en">Concrete <see cref="CardModel" /> types unlocked by <typeparamref name="TEpoch" />.</para>
        ///     <para xml:lang="zh-CN">由 <typeparamref name="TEpoch" /> 解锁的具体 <see cref="CardModel" /> 类型列表。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder EpochCards<TEpoch>(IReadOnlyList<Type> cardTypes)
            where TEpoch : EpochModel
        {
            ArgumentNullException.ThrowIfNull(cardTypes);
            return AddStep(ctx =>
                ModEpochGatedContentPackHelper.ApplyExplicitTypes(typeof(TEpoch), ctx, cardTypes, []));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues explicit card unlock content for <typeparamref name="TEpoch" />.</para>
        ///     <para xml:lang="zh-CN">为 <typeparamref name="TEpoch" /> 将明确的卡牌解锁内容加入队列。</para>
        /// </summary>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Concrete <see cref="EpochModel" /> type that unlocks the supplied cards.</para>
        ///     <para xml:lang="zh-CN">解锁指定卡牌的具体 <see cref="EpochModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="cardTypes">
        ///     <para xml:lang="en">Concrete <see cref="CardModel" /> types unlocked by <typeparamref name="TEpoch" />.</para>
        ///     <para xml:lang="zh-CN">由 <typeparamref name="TEpoch" /> 解锁的具体 <see cref="CardModel" /> 类型数组。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder EpochCards<TEpoch>(params Type[] cardTypes)
            where TEpoch : EpochModel
        {
            return EpochCards<TEpoch>((IReadOnlyList<Type>)cardTypes);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues all cards registered in <typeparamref name="TPool" /> as unlock content for
        ///         <typeparamref name="TEpoch" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <typeparamref name="TPool" /> 中注册的所有卡牌作为 <typeparamref name="TEpoch" /> 的解锁内容加入队列。
        ///     </para>
        /// </summary>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Concrete <see cref="EpochModel" /> type that unlocks the pool's cards.</para>
        ///     <para xml:lang="zh-CN">解锁卡池中卡牌的具体 <see cref="EpochModel" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Registered <see cref="CardPoolModel" /> whose cards are bound to <typeparamref name="TEpoch" />.</para>
        ///     <para xml:lang="zh-CN">其已注册卡牌将绑定到 <typeparamref name="TEpoch" /> 的 <see cref="CardPoolModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder EpochCardsFromPool<TEpoch, TPool>()
            where TEpoch : EpochModel
            where TPool : CardPoolModel
        {
            return AddStep(ctx =>
                ModEpochGatedContentPackHelper.ApplyCardsFromPool(typeof(TEpoch), typeof(TPool), ctx));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues explicit relic unlock content for <typeparamref name="TEpoch" />.</para>
        ///     <para xml:lang="zh-CN">为 <typeparamref name="TEpoch" /> 将明确的遗物解锁内容加入队列。</para>
        /// </summary>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Concrete <see cref="EpochModel" /> type that unlocks the supplied relics.</para>
        ///     <para xml:lang="zh-CN">解锁指定遗物的具体 <see cref="EpochModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="relicTypes">
        ///     <para xml:lang="en">Concrete <see cref="RelicModel" /> types unlocked by <typeparamref name="TEpoch" />.</para>
        ///     <para xml:lang="zh-CN">由 <typeparamref name="TEpoch" /> 解锁的具体 <see cref="RelicModel" /> 类型列表。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder EpochRelics<TEpoch>(IReadOnlyList<Type> relicTypes)
            where TEpoch : EpochModel
        {
            ArgumentNullException.ThrowIfNull(relicTypes);
            return AddStep(ctx =>
                ModEpochGatedContentPackHelper.ApplyExplicitTypes(typeof(TEpoch), ctx, [], relicTypes));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues explicit relic unlock content for <typeparamref name="TEpoch" />.</para>
        ///     <para xml:lang="zh-CN">为 <typeparamref name="TEpoch" /> 将明确的遗物解锁内容加入队列。</para>
        /// </summary>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Concrete <see cref="EpochModel" /> type that unlocks the supplied relics.</para>
        ///     <para xml:lang="zh-CN">解锁指定遗物的具体 <see cref="EpochModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="relicTypes">
        ///     <para xml:lang="en">Concrete <see cref="RelicModel" /> types unlocked by <typeparamref name="TEpoch" />.</para>
        ///     <para xml:lang="zh-CN">由 <typeparamref name="TEpoch" /> 解锁的具体 <see cref="RelicModel" /> 类型数组。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder EpochRelics<TEpoch>(params Type[] relicTypes)
            where TEpoch : EpochModel
        {
            return EpochRelics<TEpoch>((IReadOnlyList<Type>)relicTypes);
        }

        /// <summary>
        ///     <para xml:lang="en">Queues explicit potion requirements for <typeparamref name="TEpoch" />.</para>
        ///     <para xml:lang="zh-CN">为 <typeparamref name="TEpoch" /> 将明确的药水解锁要求加入队列。</para>
        /// </summary>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Concrete <see cref="EpochModel" /> type required to unlock the supplied potions.</para>
        ///     <para xml:lang="zh-CN">解锁指定药水所需的具体 <see cref="EpochModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="potionTypes">
        ///     <para xml:lang="en">Concrete <see cref="PotionModel" /> types gated by <typeparamref name="TEpoch" />.</para>
        ///     <para xml:lang="zh-CN">受 <typeparamref name="TEpoch" /> 限制的具体 <see cref="PotionModel" /> 类型列表。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder EpochPotions<TEpoch>(IReadOnlyList<Type> potionTypes)
            where TEpoch : EpochModel
        {
            ArgumentNullException.ThrowIfNull(potionTypes);
            return AddStep(ctx =>
                ModEpochGatedContentPackHelper.ApplyExplicitPotions(typeof(TEpoch), ctx, potionTypes));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues explicit potion requirements for <typeparamref name="TEpoch" />.</para>
        ///     <para xml:lang="zh-CN">为 <typeparamref name="TEpoch" /> 将明确的药水解锁要求加入队列。</para>
        /// </summary>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Concrete <see cref="EpochModel" /> type required to unlock the supplied potions.</para>
        ///     <para xml:lang="zh-CN">解锁指定药水所需的具体 <see cref="EpochModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="potionTypes">
        ///     <para xml:lang="en">Concrete <see cref="PotionModel" /> types gated by <typeparamref name="TEpoch" />.</para>
        ///     <para xml:lang="zh-CN">受 <typeparamref name="TEpoch" /> 限制的具体 <see cref="PotionModel" /> 类型数组。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder EpochPotions<TEpoch>(params Type[] potionTypes)
            where TEpoch : EpochModel
        {
            return EpochPotions<TEpoch>((IReadOnlyList<Type>)potionTypes);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues an epoch requirement, when not already set, for every registered card in
        ///         <typeparamref name="TPool" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <typeparamref name="TPool" /> 中每张尚未设置要求的已注册卡牌，将历史节点解锁要求加入队列。
        ///     </para>
        /// </summary>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Fallback <see cref="EpochModel" /> type required for unassigned cards in the pool.</para>
        ///     <para xml:lang="zh-CN">为池中未指定解锁要求的卡牌所设置的兜底 <see cref="EpochModel" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Registered <see cref="CardPoolModel" /> whose cards are checked.</para>
        ///     <para xml:lang="zh-CN">要处理的已注册 <see cref="CardPoolModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder RequireAllCardsInPool<TEpoch, TPool>()
            where TEpoch : EpochModel
            where TPool : CardPoolModel
        {
            return AddStep(ctx =>
                ModEpochGatedContentPackHelper.ApplyRequireAllPoolCards(typeof(TEpoch), typeof(TPool), ctx));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues an epoch requirement, when not already set, for every registered relic in
        ///         <typeparamref name="TPool" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <typeparamref name="TPool" /> 中每件尚未设置要求的已注册遗物，将历史节点解锁要求加入队列。
        ///     </para>
        /// </summary>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Fallback <see cref="EpochModel" /> type required for unassigned relics in the pool.</para>
        ///     <para xml:lang="zh-CN">为池中未指定解锁要求的遗物所设置的兜底 <see cref="EpochModel" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Registered <see cref="RelicPoolModel" /> whose relics are checked.</para>
        ///     <para xml:lang="zh-CN">要处理的已注册 <see cref="RelicPoolModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder RequireAllRelicsInPool<TEpoch, TPool>()
            where TEpoch : EpochModel
            where TPool : RelicPoolModel
        {
            return AddStep(ctx =>
                ModEpochGatedContentPackHelper.ApplyRequireAllPoolRelics(typeof(TEpoch), typeof(TPool), ctx));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues an epoch requirement, when not already set, for every registered potion in
        ///         <typeparamref name="TPool" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <typeparamref name="TPool" /> 中每瓶尚未设置要求的已注册药水，将历史节点解锁要求加入队列。
        ///     </para>
        /// </summary>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Fallback <see cref="EpochModel" /> type required for unassigned potions in the pool.</para>
        ///     <para xml:lang="zh-CN">为池中未指定解锁要求的药水所设置的兜底 <see cref="EpochModel" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Registered <see cref="PotionPoolModel" /> whose potions are checked.</para>
        ///     <para xml:lang="zh-CN">要处理的已注册 <see cref="PotionPoolModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder RequireAllPotionsInPool<TEpoch, TPool>()
            where TEpoch : EpochModel
            where TPool : PotionPoolModel
        {
            return AddStep(ctx =>
                ModEpochGatedContentPackHelper.ApplyRequireAllPoolPotions(typeof(TEpoch), typeof(TPool), ctx));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues every relic registered in <typeparamref name="TPool" /> as unlock content for
        ///         <typeparamref name="TEpoch" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <typeparamref name="TPool" /> 中注册的所有遗物作为 <typeparamref name="TEpoch" /> 的解锁内容加入队列。
        ///     </para>
        /// </summary>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Concrete <see cref="EpochModel" /> type that unlocks the pool's relics.</para>
        ///     <para xml:lang="zh-CN">解锁遗物池中遗物的具体 <see cref="EpochModel" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TPool">
        ///     <para xml:lang="en">Registered <see cref="RelicPoolModel" /> whose relics are bound to <typeparamref name="TEpoch" />.</para>
        ///     <para xml:lang="zh-CN">其已注册遗物将绑定到 <typeparamref name="TEpoch" /> 的 <see cref="RelicPoolModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder EpochRelicsFromPool<TEpoch, TPool>()
            where TEpoch : EpochModel
            where TPool : RelicPoolModel
        {
            return AddStep(ctx =>
                ModEpochGatedContentPackHelper.ApplyRelicsFromPool(typeof(TEpoch), typeof(TPool), ctx));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues <see cref="ModUnlockRegistry.UnlockEpochAfterRunAs{TCharacter,TEpoch}" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <see cref="ModUnlockRegistry.UnlockEpochAfterRunAs{TCharacter,TEpoch}" /> 加入队列。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCharacter">
        ///     <para xml:lang="en">Character whose completed run triggers the unlock.</para>
        ///     <para xml:lang="zh-CN">完成一局游戏后触发解锁的角色类型。</para>
        /// </typeparam>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Concrete <see cref="EpochModel" /> type unlocked after the run.</para>
        ///     <para xml:lang="zh-CN">单局结束后解锁的具体 <see cref="EpochModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder UnlockEpochAfterRunAs<TCharacter, TEpoch>()
            where TCharacter : CharacterModel
            where TEpoch : EpochModel, new()
        {
            return AddStep(ctx => ctx.Unlocks.UnlockEpochAfterRunAs<TCharacter, TEpoch>());
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues <see cref="ModUnlockRegistry.UnlockEpochAfterWinAs{TCharacter,TEpoch}" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <see cref="ModUnlockRegistry.UnlockEpochAfterWinAs{TCharacter,TEpoch}" /> 加入队列。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCharacter">
        ///     <para xml:lang="en">Character whose victorious run triggers the unlock.</para>
        ///     <para xml:lang="zh-CN">通关后触发解锁的角色类型。</para>
        /// </typeparam>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Concrete <see cref="EpochModel" /> type unlocked upon victory.</para>
        ///     <para xml:lang="zh-CN">获胜后解锁的具体 <see cref="EpochModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder UnlockEpochAfterWinAs<TCharacter, TEpoch>()
            where TCharacter : CharacterModel
            where TEpoch : EpochModel, new()
        {
            return AddStep(ctx => ctx.Unlocks.UnlockEpochAfterWinAs<TCharacter, TEpoch>());
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues <see cref="ModUnlockRegistry.UnlockEpochAfterAscensionWin{TCharacter,TEpoch}" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <see cref="ModUnlockRegistry.UnlockEpochAfterAscensionWin{TCharacter,TEpoch}" /> 加入队列。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCharacter">
        ///     <para xml:lang="en">Character whose ascension victory triggers the unlock.</para>
        ///     <para xml:lang="zh-CN">进阶胜利后触发解锁的角色类型。</para>
        /// </typeparam>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Concrete <see cref="EpochModel" /> type unlocked upon victory.</para>
        ///     <para xml:lang="zh-CN">获胜后解锁的具体 <see cref="EpochModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="ascensionLevel">
        ///     <para xml:lang="en">Minimum ascension level required for the victory to count.</para>
        ///     <para xml:lang="zh-CN">计入解锁条件所需的最低进阶等级。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder UnlockEpochAfterAscensionWin<TCharacter, TEpoch>(int ascensionLevel)
            where TCharacter : CharacterModel
            where TEpoch : EpochModel, new()
        {
            return AddStep(ctx => ctx.Unlocks.UnlockEpochAfterAscensionWin<TCharacter, TEpoch>(ascensionLevel));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues <see cref="ModUnlockRegistry.UnlockEpochAfterRunCount{TEpoch}" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="ModUnlockRegistry.UnlockEpochAfterRunCount{TEpoch}" /> 加入队列。</para>
        /// </summary>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Concrete <see cref="EpochModel" /> type unlocked once the run threshold is met.</para>
        ///     <para xml:lang="zh-CN">达到对局次数阈值后解锁的具体 <see cref="EpochModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="requiredRuns">
        ///     <para xml:lang="en">Total number of qualifying runs required.</para>
        ///     <para xml:lang="zh-CN">所需满足条件的单局游戏总次数。</para>
        /// </param>
        /// <param name="requireVictory">
        ///     <para xml:lang="en">
        ///         Whether only victorious runs count toward <paramref name="requiredRuns" />. Defaults to
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         是否仅将获胜的单局计入 <paramref name="requiredRuns" />；默认为 <see langword="false" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder UnlockEpochAfterRunCount<TEpoch>(int requiredRuns, bool requireVictory = false)
            where TEpoch : EpochModel, new()
        {
            return AddStep(ctx => ctx.Unlocks.UnlockEpochAfterRunCount<TEpoch>(requiredRuns, requireVictory));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues <see cref="ModUnlockRegistry.UnlockEpochAfterEliteVictories{TCharacter,TEpoch}" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <see cref="ModUnlockRegistry.UnlockEpochAfterEliteVictories{TCharacter,TEpoch}" /> 加入队列。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCharacter">
        ///     <para xml:lang="en">Character whose elite combat victories are counted.</para>
        ///     <para xml:lang="zh-CN">统计精英战斗胜利次数的角色类型。</para>
        /// </typeparam>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Concrete <see cref="EpochModel" /> type unlocked once the threshold is met.</para>
        ///     <para xml:lang="zh-CN">达到阈值后解锁的具体 <see cref="EpochModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="requiredEliteWins">
        ///     <para xml:lang="en">Cumulative elite victories required. Defaults to <c>15</c>.</para>
        ///     <para xml:lang="zh-CN">所需的累计精英胜利次数；默认为 <c>15</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder UnlockEpochAfterEliteVictories<TCharacter, TEpoch>(int requiredEliteWins = 15)
            where TCharacter : CharacterModel
            where TEpoch : EpochModel, new()
        {
            return AddStep(ctx => ctx.Unlocks.UnlockEpochAfterEliteVictories<TCharacter, TEpoch>(requiredEliteWins));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues <see cref="ModUnlockRegistry.UnlockEpochAfterBossVictories{TCharacter,TEpoch}" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <see cref="ModUnlockRegistry.UnlockEpochAfterBossVictories{TCharacter,TEpoch}" /> 加入队列。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCharacter">
        ///     <para xml:lang="en">Character whose boss combat victories are counted.</para>
        ///     <para xml:lang="zh-CN">统计首领战斗胜利次数的角色类型。</para>
        /// </typeparam>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Concrete <see cref="EpochModel" /> type unlocked once the threshold is met.</para>
        ///     <para xml:lang="zh-CN">达到阈值后解锁的具体 <see cref="EpochModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="requiredBossWins">
        ///     <para xml:lang="en">Cumulative boss victories required. Defaults to <c>15</c>.</para>
        ///     <para xml:lang="zh-CN">所需的累计首领胜利次数；默认为 <c>15</c>。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder UnlockEpochAfterBossVictories<TCharacter, TEpoch>(int requiredBossWins = 15)
            where TCharacter : CharacterModel
            where TEpoch : EpochModel, new()
        {
            return AddStep(ctx => ctx.Unlocks.UnlockEpochAfterBossVictories<TCharacter, TEpoch>(requiredBossWins));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues <see cref="ModUnlockRegistry.UnlockEpochAfterAscensionOneWin{TCharacter,TEpoch}" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <see cref="ModUnlockRegistry.UnlockEpochAfterAscensionOneWin{TCharacter,TEpoch}" /> 加入队列。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCharacter">
        ///     <para xml:lang="en">Character whose Ascension 1 victory triggers the unlock.</para>
        ///     <para xml:lang="zh-CN">在进阶 1 获胜后触发解锁的角色类型。</para>
        /// </typeparam>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Concrete <see cref="EpochModel" /> type unlocked upon victory.</para>
        ///     <para xml:lang="zh-CN">获胜后解锁的具体 <see cref="EpochModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder UnlockEpochAfterAscensionOneWin<TCharacter, TEpoch>()
            where TCharacter : CharacterModel
            where TEpoch : EpochModel, new()
        {
            return AddStep(ctx => ctx.Unlocks.UnlockEpochAfterAscensionOneWin<TCharacter, TEpoch>());
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues <see cref="ModUnlockRegistry.RevealAscensionAfterEpoch{TCharacter,TEpoch}" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <see cref="ModUnlockRegistry.RevealAscensionAfterEpoch{TCharacter,TEpoch}" /> 加入队列。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCharacter">
        ///     <para xml:lang="en">Character whose ascension track is revealed.</para>
        ///     <para xml:lang="zh-CN">要显示进阶选项的角色类型。</para>
        /// </typeparam>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Concrete <see cref="EpochModel" /> type whose unlock reveals ascension.</para>
        ///     <para xml:lang="zh-CN">解锁后显示进阶的具体 <see cref="EpochModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder RevealAscensionAfterEpoch<TCharacter, TEpoch>()
            where TCharacter : CharacterModel
            where TEpoch : EpochModel, new()
        {
            return AddStep(ctx => ctx.Unlocks.RevealAscensionAfterEpoch<TCharacter, TEpoch>());
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues <see cref="ModUnlockRegistry.UnlockCharacterAfterRunAs{TCharacter,TEpoch}" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <see cref="ModUnlockRegistry.UnlockCharacterAfterRunAs{TCharacter,TEpoch}" /> 加入队列。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCharacter">
        ///     <para xml:lang="en">Character whose completed run unlocks <typeparamref name="TEpoch" />.</para>
        ///     <para xml:lang="zh-CN">完成一局游戏后用于解锁 <typeparamref name="TEpoch" /> 的角色类型。</para>
        /// </typeparam>
        /// <typeparam name="TEpoch">
        ///     <para xml:lang="en">Character-unlock <see cref="EpochModel" /> type unlocked after the run.</para>
        ///     <para xml:lang="zh-CN">单局结束后解锁的角色解锁 <see cref="EpochModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder UnlockCharacterAfterRunAs<TCharacter, TEpoch>()
            where TCharacter : CharacterModel
            where TEpoch : EpochModel, new()
        {
            return AddStep(ctx => ctx.Unlocks.UnlockCharacterAfterRunAs<TCharacter, TEpoch>());
        }

        /// <summary>
        ///     <para xml:lang="en">Appends an <see cref="IContentRegistrationEntry" /> step.</para>
        ///     <para xml:lang="zh-CN">追加一个 <see cref="IContentRegistrationEntry" /> 步骤。</para>
        /// </summary>
        /// <param name="entry">
        ///     <para xml:lang="en">The content registration entry to queue.</para>
        ///     <para xml:lang="zh-CN">要加入队列的内容注册条目。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder Entry(IContentRegistrationEntry entry)
        {
            ArgumentNullException.ThrowIfNull(entry);
            return AddStep(ctx => entry.Register(ctx.Content));
        }

        /// <summary>
        ///     <para xml:lang="en">Appends the content registration entries in enumeration order.</para>
        ///     <para xml:lang="zh-CN">按枚举顺序追加各内容注册条目。</para>
        /// </summary>
        /// <param name="entries">
        ///     <para xml:lang="en">The sequence of content registration entries to queue.</para>
        ///     <para xml:lang="zh-CN">要按顺序加入队列的内容注册条目序列。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder Entries(IEnumerable<IContentRegistrationEntry> entries)
        {
            ArgumentNullException.ThrowIfNull(entries);

            foreach (var entry in entries)
                Entry(entry);

            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Appends a <see cref="KeywordRegistrationEntry" /> step.</para>
        ///     <para xml:lang="zh-CN">追加一个 <see cref="KeywordRegistrationEntry" /> 步骤。</para>
        /// </summary>
        /// <param name="entry">
        ///     <para xml:lang="en">The keyword registration entry to queue.</para>
        ///     <para xml:lang="zh-CN">要加入队列的关键词注册条目。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder Keyword(KeywordRegistrationEntry entry)
        {
            ArgumentNullException.ThrowIfNull(entry);
            return AddStep(ctx => entry.Register(ctx.Keywords));
        }

        /// <summary>
        ///     <para xml:lang="en">Appends the keyword registration entries in enumeration order.</para>
        ///     <para xml:lang="zh-CN">按枚举顺序追加各关键词注册条目。</para>
        /// </summary>
        /// <param name="entries">
        ///     <para xml:lang="en">The sequence of keyword registration entries to queue.</para>
        ///     <para xml:lang="zh-CN">要按顺序加入队列的关键词注册条目序列。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder Keywords(IEnumerable<KeywordRegistrationEntry> entries)
        {
            ArgumentNullException.ThrowIfNull(entries);

            foreach (var entry in entries)
                Keyword(entry);

            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Queues a mod-owned card tag using a local stem.</para>
        ///     <para xml:lang="zh-CN">使用本地词干将模组所属卡牌标签注册加入队列。</para>
        /// </summary>
        /// <param name="localTagStem">
        ///     <para xml:lang="en">Mod-local card-tag stem combined with the mod ID to form the qualified tag ID.</para>
        ///     <para xml:lang="zh-CN">模组内的局部卡牌标签词干，将与模组 ID 组合生成限定标签 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder CardTagOwned(string localTagStem)
        {
            return AddStep(ctx => ctx.CardTags.RegisterOwned(localTagStem));
        }

        /// <summary>
        ///     <para xml:lang="en">Appends a <see cref="CardTagRegistrationEntry" /> step.</para>
        ///     <para xml:lang="zh-CN">追加一个 <see cref="CardTagRegistrationEntry" /> 步骤。</para>
        /// </summary>
        /// <param name="entry">
        ///     <para xml:lang="en">The card-tag registration entry to queue.</para>
        ///     <para xml:lang="zh-CN">要加入队列的卡牌标签注册条目。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder CardTag(CardTagRegistrationEntry entry)
        {
            ArgumentNullException.ThrowIfNull(entry);
            return AddStep(ctx => entry.Register(ctx.CardTags));
        }

        /// <summary>
        ///     <para xml:lang="en">Appends the card-tag registration entries in enumeration order.</para>
        ///     <para xml:lang="zh-CN">按枚举顺序追加各卡牌标签注册条目。</para>
        /// </summary>
        /// <param name="entries">
        ///     <para xml:lang="en">The sequence of card-tag registration entries to queue.</para>
        ///     <para xml:lang="zh-CN">要按顺序加入队列的卡牌标签注册条目序列。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder CardTags(IEnumerable<CardTagRegistrationEntry> entries)
        {
            ArgumentNullException.ThrowIfNull(entries);

            foreach (var entry in entries)
                CardTag(entry);

            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Queues a mod-owned dynamic enum value using a local stem.</para>
        ///     <para xml:lang="zh-CN">使用本地词干将模组所属动态枚举值注册加入队列。</para>
        /// </summary>
        /// <typeparam name="TEnum">
        ///     <para xml:lang="en">The target enum type extended with the dynamic value.</para>
        ///     <para xml:lang="zh-CN">要添加动态值的目标枚举类型。</para>
        /// </typeparam>
        /// <param name="localStem">
        ///     <para xml:lang="en">Mod-local stem combined with the mod ID to form the dynamic enum entry name.</para>
        ///     <para xml:lang="zh-CN">模组内的局部词干，将与模组 ID 组合生成动态枚举项名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder DynamicEnumValue<TEnum>(string localStem) where TEnum : struct, Enum
        {
            return AddStep(ctx => ctx.DynamicEnumValues<TEnum>().RegisterOwned(localStem));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues a mod-owned card pile using a local stem.</para>
        ///     <para xml:lang="zh-CN">使用本地词干将模组所属牌堆注册加入队列。</para>
        /// </summary>
        /// <param name="localPileStem">
        ///     <para xml:lang="en">Mod-local card-pile stem combined with the mod ID to form the qualified pile ID.</para>
        ///     <para xml:lang="zh-CN">模组内的局部牌堆词干，将与模组 ID 组合生成限定牌堆 ID。</para>
        /// </param>
        /// <param name="spec">
        ///     <para xml:lang="en">
        ///         Optional pile behavior specification; when <see langword="null" />, a default
        ///         <see cref="ModCardPileSpec" /> is used.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的牌堆行为规范；为 <see langword="null" /> 时使用默认的 <see cref="ModCardPileSpec" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder CardPileOwned(string localPileStem, ModCardPileSpec? spec = null)
        {
            return AddStep(ctx => ctx.CardPiles.RegisterOwned(localPileStem, spec ?? new ModCardPileSpec()));
        }

        /// <summary>
        ///     <para xml:lang="en">Appends a <see cref="CardPileRegistrationEntry" /> step.</para>
        ///     <para xml:lang="zh-CN">追加一个 <see cref="CardPileRegistrationEntry" /> 步骤。</para>
        /// </summary>
        /// <param name="entry">
        ///     <para xml:lang="en">The card-pile registration entry to queue.</para>
        ///     <para xml:lang="zh-CN">要加入队列的牌堆注册条目。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder CardPile(CardPileRegistrationEntry entry)
        {
            ArgumentNullException.ThrowIfNull(entry);
            return AddStep(ctx => entry.Register(ctx.CardPiles));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues a card-pile registration using a raw global ID.</para>
        ///     <para xml:lang="zh-CN">使用原始全局 ID 将牌堆注册加入队列。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">Explicit global identifier for the custom card pile.</para>
        ///     <para xml:lang="zh-CN">自定义牌堆的显式全局标识符。</para>
        /// </param>
        /// <param name="spec">
        ///     <para xml:lang="en">Behavior and display specification for the custom card pile.</para>
        ///     <para xml:lang="zh-CN">自定义牌堆的行为与展示规范。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder CardPile(string id, ModCardPileSpec spec)
        {
            return AddStep(ctx => ctx.CardPiles.Register(id, spec));
        }

        /// <summary>
        ///     <para xml:lang="en">Appends the card-pile registration entries in enumeration order.</para>
        ///     <para xml:lang="zh-CN">按枚举顺序追加各牌堆注册条目。</para>
        /// </summary>
        /// <param name="entries">
        ///     <para xml:lang="en">The sequence of card-pile registration entries to queue.</para>
        ///     <para xml:lang="zh-CN">要按顺序加入队列的牌堆注册条目序列。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder CardPiles(IEnumerable<CardPileRegistrationEntry> entries)
        {
            ArgumentNullException.ThrowIfNull(entries);

            foreach (var entry in entries)
                CardPile(entry);

            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Queues a mod-owned top-bar button using a local stem.</para>
        ///     <para xml:lang="zh-CN">使用本地词干将模组所属顶部栏按钮注册加入队列。</para>
        /// </summary>
        /// <param name="localButtonStem">
        ///     <para xml:lang="en">Mod-local button stem combined with the mod ID to form the qualified button ID.</para>
        ///     <para xml:lang="zh-CN">模组内的局部按钮词干，将与模组 ID 组合生成限定按钮 ID。</para>
        /// </param>
        /// <param name="spec">
        ///     <para xml:lang="en">Presentation and interaction specification for the top-bar button.</para>
        ///     <para xml:lang="zh-CN">顶部栏按钮的外观与交互规范。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder TopBarButtonOwned(string localButtonStem, ModTopBarButtonSpec spec)
        {
            return AddStep(ctx => ctx.TopBarButtons.RegisterOwned(localButtonStem, spec));
        }

        /// <summary>
        ///     <para xml:lang="en">Appends a <see cref="TopBarButtonRegistrationEntry" /> step.</para>
        ///     <para xml:lang="zh-CN">追加一个 <see cref="TopBarButtonRegistrationEntry" /> 步骤。</para>
        /// </summary>
        /// <param name="entry">
        ///     <para xml:lang="en">The top-bar button registration entry to queue.</para>
        ///     <para xml:lang="zh-CN">要加入队列的顶部栏按钮注册条目。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder TopBarButton(TopBarButtonRegistrationEntry entry)
        {
            ArgumentNullException.ThrowIfNull(entry);
            return AddStep(ctx => entry.Register(ctx.TopBarButtons));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues a top-bar button registration using a raw global ID.</para>
        ///     <para xml:lang="zh-CN">使用原始全局 ID 将顶部栏按钮注册加入队列。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">Explicit global identifier for the top-bar button.</para>
        ///     <para xml:lang="zh-CN">顶部栏按钮的显式全局标识符。</para>
        /// </param>
        /// <param name="spec">
        ///     <para xml:lang="en">Presentation and interaction specification for the top-bar button.</para>
        ///     <para xml:lang="zh-CN">顶部栏按钮的外观与交互规范。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder TopBarButton(string id, ModTopBarButtonSpec spec)
        {
            return AddStep(ctx => ctx.TopBarButtons.Register(id, spec));
        }

        /// <summary>
        ///     <para xml:lang="en">Appends the top-bar button registration entries in enumeration order.</para>
        ///     <para xml:lang="zh-CN">按枚举顺序追加各顶部栏按钮注册条目。</para>
        /// </summary>
        /// <param name="entries">
        ///     <para xml:lang="en">The sequence of top-bar button registration entries to queue.</para>
        ///     <para xml:lang="zh-CN">要按顺序加入队列的顶部栏按钮注册条目序列。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder TopBarButtons(IEnumerable<TopBarButtonRegistrationEntry> entries)
        {
            ArgumentNullException.ThrowIfNull(entries);

            foreach (var entry in entries)
                TopBarButton(entry);

            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Queues the supplied <see cref="ModContentRegistry" /> entries.</para>
        ///     <para xml:lang="zh-CN">将提供的 <see cref="ModContentRegistry" /> 条目加入队列。</para>
        /// </summary>
        /// <param name="entries">
        ///     <para xml:lang="en">
        ///         Optional sequence of content registration entries; ignored when <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的内容注册条目序列；为 <see langword="null" /> 时不执行操作。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder ContentManifest(IEnumerable<IContentRegistrationEntry>? entries)
        {
            return entries != null ? Entries(entries) : this;
        }

        /// <summary>
        ///     <para xml:lang="en">Queues the supplied <see cref="ModKeywordRegistry" /> entries.</para>
        ///     <para xml:lang="zh-CN">将提供的 <see cref="ModKeywordRegistry" /> 条目加入队列。</para>
        /// </summary>
        /// <param name="entries">
        ///     <para xml:lang="en">
        ///         Optional sequence of keyword registration entries; ignored when <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的关键词注册条目序列；为 <see langword="null" /> 时不执行操作。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder KeywordManifest(IEnumerable<KeywordRegistrationEntry>? entries)
        {
            return entries != null ? Keywords(entries) : this;
        }

        /// <summary>
        ///     <para xml:lang="en">Queues the supplied <see cref="ModCardTagRegistry" /> entries.</para>
        ///     <para xml:lang="zh-CN">将提供的 <see cref="ModCardTagRegistry" /> 条目加入队列。</para>
        /// </summary>
        /// <param name="entries">
        ///     <para xml:lang="en">
        ///         Optional sequence of card-tag registration entries; ignored when <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的卡牌标签注册条目序列；为 <see langword="null" /> 时不执行操作。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder CardTagManifest(IEnumerable<CardTagRegistrationEntry>? entries)
        {
            return entries != null ? CardTags(entries) : this;
        }

        /// <summary>
        ///     <para xml:lang="en">Queues the supplied <see cref="ModCardPileRegistry" /> entries.</para>
        ///     <para xml:lang="zh-CN">将提供的 <see cref="ModCardPileRegistry" /> 条目加入队列。</para>
        /// </summary>
        /// <param name="entries">
        ///     <para xml:lang="en">
        ///         Optional sequence of card-pile registration entries; ignored when <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的牌堆注册条目序列；为 <see langword="null" /> 时不执行操作。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder CardPileManifest(IEnumerable<CardPileRegistrationEntry>? entries)
        {
            return entries != null ? CardPiles(entries) : this;
        }

        /// <summary>
        ///     <para xml:lang="en">Queues the supplied <see cref="ModTopBarButtonRegistry" /> entries.</para>
        ///     <para xml:lang="zh-CN">将提供的 <see cref="ModTopBarButtonRegistry" /> 条目加入队列。</para>
        /// </summary>
        /// <param name="entries">
        ///     <para xml:lang="en">
        ///         Optional sequence of top-bar button registration entries; ignored when <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的顶部栏按钮注册条目序列；为 <see langword="null" /> 时不执行操作。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder TopBarButtonManifest(IEnumerable<TopBarButtonRegistrationEntry>? entries)
        {
            return entries != null ? TopBarButtons(entries) : this;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues timeline and unlock entries. These entries normally follow content registration so
        ///         <see cref="RequireEpoch{TModel,TEpoch}" /> can resolve character IDs.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将时间线和解锁条目加入队列。这些条目通常在内容注册之后应用，以便
        ///         <see cref="RequireEpoch{TModel,TEpoch}" /> 解析角色 ID。
        ///     </para>
        /// </summary>
        /// <param name="entries">
        ///     <para xml:lang="en">
        ///         Optional sequence of content-pack entries; ignored when <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的内容包条目序列；为 <see langword="null" /> 时不执行操作。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder PackManifest(IEnumerable<IModContentPackEntry>? entries)
        {
            return PackEntries(entries);
        }

        /// <summary>
        ///     <para xml:lang="en">Queues optional content and keyword manifests.</para>
        ///     <para xml:lang="zh-CN">将可选的内容和关键词清单加入队列。</para>
        /// </summary>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         <see cref="IContentRegistrationEntry" /> may include
        ///         <see cref="ArchaicToothTranscendenceRegistrationEntry{TStarterCard,TAncientCard}" />,
        ///         <see cref="TouchOfOrobasRefinementRegistrationEntry{TStarterRelic,TUpgradedRelic}" />, and related Orobas
        ///         entries alongside cards/relics/etc. Keywords use a different registry; prefer
        ///         <see cref="ContentManifest" /> / <see cref="KeywordManifest" /> / <see cref="PackManifest" /> when you want
        ///         that split to be explicit.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <see cref="IContentRegistrationEntry" /> 可以包含
        ///         <see cref="ArchaicToothTranscendenceRegistrationEntry{TStarterCard,TAncientCard}" />、
        ///         <see cref="TouchOfOrobasRefinementRegistrationEntry{TStarterRelic,TUpgradedRelic}" />，以及与卡牌、遗物等并列的相关欧洛巴斯
        ///         条目。关键词使用不同的注册表；当你希望这种拆分显式可见时，优先使用 <see cref="ContentManifest" /> / <see cref="KeywordManifest" /> /
        ///         <see cref="PackManifest" />。
        ///     </para>
        /// </remarks>
        /// <param name="contentEntries">
        ///     <para xml:lang="en">
        ///         Optional content registration entries; ignored when <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的内容注册条目序列；为 <see langword="null" /> 时忽略。</para>
        /// </param>
        /// <param name="keywordEntries">
        ///     <para xml:lang="en">
        ///         Optional keyword registration entries; ignored when <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的关键词注册条目序列；为 <see langword="null" /> 时忽略。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder Manifest(
            IEnumerable<IContentRegistrationEntry>? contentEntries = null,
            IEnumerable<KeywordRegistrationEntry>? keywordEntries = null)
        {
            if (contentEntries != null)
                Entries(contentEntries);

            if (keywordEntries != null)
                Keywords(keywordEntries);

            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Queues optional content, keyword, and content-pack manifests.</para>
        ///     <para xml:lang="zh-CN">将可选的内容、关键词和内容包清单加入队列。</para>
        /// </summary>
        /// <param name="contentEntries">
        ///     <para xml:lang="en">
        ///         Optional content registration entries; ignored when <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的内容注册条目序列；为 <see langword="null" /> 时忽略。</para>
        /// </param>
        /// <param name="keywordEntries">
        ///     <para xml:lang="en">
        ///         Optional keyword registration entries; ignored when <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的关键词注册条目序列；为 <see langword="null" /> 时忽略。</para>
        /// </param>
        /// <param name="packEntries">
        ///     <para xml:lang="en">
        ///         Optional content-pack entries; ignored when <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的内容包条目序列；为 <see langword="null" /> 时忽略。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder Manifest(
            IEnumerable<IContentRegistrationEntry>? contentEntries,
            IEnumerable<KeywordRegistrationEntry>? keywordEntries,
            IEnumerable<IModContentPackEntry>? packEntries)
        {
            Manifest(contentEntries, keywordEntries);
            if (packEntries != null)
                PackEntries(packEntries);

            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Appends an <see cref="IModContentPackEntry" />.</para>
        ///     <para xml:lang="zh-CN">追加一个 <see cref="IModContentPackEntry" />。</para>
        /// </summary>
        /// <param name="entry">
        ///     <para xml:lang="en">The content-pack entry to queue.</para>
        ///     <para xml:lang="zh-CN">要加入队列的内容包条目。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder PackEntry(IModContentPackEntry entry)
        {
            ArgumentNullException.ThrowIfNull(entry);
            return AddStep(entry.Apply);
        }

        /// <summary>
        ///     <para xml:lang="en">Appends the content-pack entries in enumeration order.</para>
        ///     <para xml:lang="zh-CN">按枚举顺序追加各内容包条目。</para>
        /// </summary>
        /// <param name="entries">
        ///     <para xml:lang="en">
        ///         Optional sequence of content-pack entries; ignored when <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的内容包条目序列；为 <see langword="null" /> 时不执行操作。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder PackEntries(IEnumerable<IModContentPackEntry>? entries)
        {
            if (entries == null)
                return this;

            foreach (var entry in entries)
                PackEntry(entry);

            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Queues an Archaic Tooth transcendence mapping for this mod.</para>
        ///     <para xml:lang="zh-CN">将此模组的“古老牙齿”超越映射加入队列。</para>
        /// </summary>
        /// <typeparam name="TStarterCard">
        ///     <para xml:lang="en">Starter <see cref="CardModel" /> type eligible for transcendence.</para>
        ///     <para xml:lang="zh-CN">可被超越的初始 <see cref="CardModel" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TAncientCard">
        ///     <para xml:lang="en">Resulting Ancient <see cref="CardModel" /> type produced after transcendence.</para>
        ///     <para xml:lang="zh-CN">超越后生成的先古 <see cref="CardModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder ArchaicToothTranscendence<TStarterCard, TAncientCard>()
            where TStarterCard : CardModel
            where TAncientCard : CardModel
        {
            return AddStep(ctx =>
                RitsuLibFramework.RegisterArchaicToothTranscendenceMapping<TStarterCard, TAncientCard>(ctx.ModId));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues an Archaic Tooth transcendence mapping by starter-card ID and Ancient-card type.
        ///     </para>
        ///     <para xml:lang="zh-CN">按初始卡牌 ID 和先古卡牌类型将“古老牙齿”超越映射加入队列。</para>
        /// </summary>
        /// <param name="starterCardId">
        ///     <para xml:lang="en">Model ID of the starter card to transform.</para>
        ///     <para xml:lang="zh-CN">要转化的初始卡牌模型 ID。</para>
        /// </param>
        /// <param name="ancientCardType">
        ///     <para xml:lang="en">Concrete Ancient <see cref="CardModel" /> type produced after transcendence.</para>
        ///     <para xml:lang="zh-CN">超越后生成的具体先古 <see cref="CardModel" /> 类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder ArchaicToothTranscendence(ModelId starterCardId, Type ancientCardType)
        {
            ArgumentNullException.ThrowIfNull(ancientCardType);
            return AddStep(ctx =>
                RitsuLibFramework.RegisterArchaicToothTranscendenceMapping(
                    starterCardId,
                    ancientCardType,
                    ctx.ModId));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues a Dusty Tome card mapping for this mod.</para>
        ///     <para xml:lang="zh-CN">将此模组的“尘封魔典”卡牌映射加入队列。</para>
        /// </summary>
        /// <typeparam name="TCharacter">
        ///     <para xml:lang="en">Character type for which <typeparamref name="TAncientCard" /> is preferred.</para>
        ///     <para xml:lang="zh-CN">优先选择 <typeparamref name="TAncientCard" /> 的角色类型。</para>
        /// </typeparam>
        /// <typeparam name="TAncientCard">
        ///     <para xml:lang="en">Concrete Ancient <see cref="CardModel" /> type added as a Dusty Tome candidate.</para>
        ///     <para xml:lang="zh-CN">作为“尘封魔典”候选项添加的具体先古 <see cref="CardModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder DustyTomeCard<TCharacter, TAncientCard>()
            where TCharacter : CharacterModel
            where TAncientCard : CardModel
        {
            return AddStep(ctx =>
                RitsuLibFramework.RegisterDustyTomeCard<TCharacter, TAncientCard>(ctx.ModId));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues a Dusty Tome mapping by character ID and Ancient-card type.</para>
        ///     <para xml:lang="zh-CN">按角色 ID 和先古卡牌类型将“尘封魔典”映射加入队列。</para>
        /// </summary>
        /// <param name="characterId">
        ///     <para xml:lang="en">Model ID of the character for which <paramref name="ancientCardType" /> is preferred.</para>
        ///     <para xml:lang="zh-CN">优先选择 <paramref name="ancientCardType" /> 的角色模型 ID。</para>
        /// </param>
        /// <param name="ancientCardType">
        ///     <para xml:lang="en">Concrete Ancient <see cref="CardModel" /> type added as a Dusty Tome candidate.</para>
        ///     <para xml:lang="zh-CN">作为“尘封魔典”候选项添加的具体先古 <see cref="CardModel" /> 类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder DustyTomeCard(ModelId characterId, Type ancientCardType)
        {
            ArgumentNullException.ThrowIfNull(ancientCardType);
            return AddStep(ctx =>
                RitsuLibFramework.RegisterDustyTomeCard(characterId, ancientCardType, ctx.ModId));
        }

        /// <summary>
        ///     <para xml:lang="en">Queues a Touch of Orobas refinement mapping for this mod.</para>
        ///     <para xml:lang="zh-CN">将此模组的“欧洛巴斯之触”精炼映射加入队列。</para>
        /// </summary>
        /// <typeparam name="TStarterRelic">
        ///     <para xml:lang="en">Starter <see cref="RelicModel" /> type eligible for refinement.</para>
        ///     <para xml:lang="zh-CN">可被精炼的初始 <see cref="RelicModel" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TUpgradedRelic">
        ///     <para xml:lang="en">Resulting upgraded <see cref="RelicModel" /> type produced by refinement.</para>
        ///     <para xml:lang="zh-CN">精炼后生成的升级 <see cref="RelicModel" /> 类型。</para>
        /// </typeparam>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder TouchOfOrobasRefinement<TStarterRelic, TUpgradedRelic>()
            where TStarterRelic : RelicModel
            where TUpgradedRelic : RelicModel
        {
            return AddStep(ctx =>
                RitsuLibFramework.RegisterTouchOfOrobasRefinementMapping<TStarterRelic, TUpgradedRelic>(ctx.ModId));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Queues a Touch of Orobas refinement mapping by starter-relic ID and upgraded-relic type.
        ///     </para>
        ///     <para xml:lang="zh-CN">按初始遗物 ID 和升级遗物类型将“欧洛巴斯之触”精炼映射加入队列。</para>
        /// </summary>
        /// <param name="starterRelicId">
        ///     <para xml:lang="en">Model ID of the starter relic to refine.</para>
        ///     <para xml:lang="zh-CN">要精炼的初始遗物模型 ID。</para>
        /// </param>
        /// <param name="upgradedRelicType">
        ///     <para xml:lang="en">Concrete upgraded <see cref="RelicModel" /> type produced by refinement.</para>
        ///     <para xml:lang="zh-CN">精炼后生成的具体升级 <see cref="RelicModel" /> 类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder TouchOfOrobasRefinement(ModelId starterRelicId, Type upgradedRelicType)
        {
            ArgumentNullException.ThrowIfNull(upgradedRelicType);
            return AddStep(ctx =>
                RitsuLibFramework.RegisterTouchOfOrobasRefinementMapping(
                    starterRelicId,
                    upgradedRelicType,
                    ctx.ModId));
        }

        /// <summary>
        ///     <para xml:lang="en">Appends a custom delegate to execute during <see cref="Apply" />.</para>
        ///     <para xml:lang="zh-CN">追加一个在 <see cref="Apply" /> 期间执行的自定义委托。</para>
        /// </summary>
        /// <param name="step">
        ///     <para xml:lang="en">Custom registration step invoked with the materialized <see cref="ModContentPackContext" />.</para>
        ///     <para xml:lang="zh-CN">接收已创建 <see cref="ModContentPackContext" /> 的自定义注册步骤。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This builder for chaining additional registrations.</para>
        ///     <para xml:lang="zh-CN">当前构建器，用于继续链式注册。</para>
        /// </returns>
        public ModContentPackBuilder Custom(Action<ModContentPackContext> step)
        {
            return AddStep(step);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates the registry context without running queued steps.</para>
        ///     <para xml:lang="zh-CN">创建注册表上下文，但不执行队列中的步骤。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A <see cref="ModContentPackContext" /> bound to this builder's mod ID.</para>
        ///     <para xml:lang="zh-CN">绑定到此构建器模组 ID 的 <see cref="ModContentPackContext" />。</para>
        /// </returns>
        public ModContentPackContext BuildContext()
        {
            return new(
                _modId,
                RitsuLibFramework.GetContentRegistry(_modId),
                RitsuLibFramework.GetKeywordRegistry(_modId),
                RitsuLibFramework.GetTimelineRegistry(_modId),
                RitsuLibFramework.GetUnlockRegistry(_modId),
                RitsuLibFramework.GetCardTagRegistry(_modId),
                RitsuLibFramework.GetCardPileRegistry(_modId));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Schedules all queued registration steps for the framework discovery window and returns the
        ///         materialized context.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         安排所有队列中的注册步骤在框架发现窗口执行，并返回已创建的上下文。
        ///     </para>
        /// </summary>
        /// <remarks>
        ///     <para xml:lang="en">A failed step is reported and skipped without preventing later steps from running.</para>
        ///     <para xml:lang="zh-CN">失败的步骤会被报告并跳过，不会阻止后续步骤继续执行。</para>
        /// </remarks>
        /// <returns>
        ///     <para xml:lang="en">The materialized <see cref="ModContentPackContext" /> for this mod.</para>
        ///     <para xml:lang="zh-CN">为此模组创建的 <see cref="ModContentPackContext" />。</para>
        /// </returns>
        public ModContentPackContext Apply()
        {
            var context = BuildContext();
            var steps = _steps.ToArray();
            RitsuLibFramework.EnqueueDeferredContentPack(
                _modId,
                ctx =>
                {
                    var logger = RitsuLibFramework.CreateLogger(_modId);
                    var succeeded = 0;
                    var failed = 0;
                    for (var i = 0; i < steps.Length; i++)
                        try
                        {
                            steps[i](ctx);
                            succeeded++;
                        }
                        catch (Exception ex)
                        {
                            failed++;
                            var description = $"deferred content pack step {i + 1} of {steps.Length}";
                            RegistrationFreezeDiagnostics.RecordFailure("ContentPack", _modId, description, ex);
                            logger.ErrorNoTrace(
                                $"[ContentPack] Failed {description} for mod '{_modId}': " +
                                $"{ex.GetType().Name}: {ex.Message}");
                        }

                    logger.Info(
                        $"[ContentPack] Applied {succeeded} deferred registration step(s); {failed} failed.");
                },
                $"{_modId}:{steps.Length} step(s)");
            return context;
        }

        private ModContentPackBuilder AddStep(Action<ModContentPackContext> step)
        {
            ArgumentNullException.ThrowIfNull(step);
            _steps.Add(step);
            return this;
        }
    }
}

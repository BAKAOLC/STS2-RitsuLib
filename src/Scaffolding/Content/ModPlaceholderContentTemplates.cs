using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.Content;

namespace STS2RitsuLib.Scaffolding.Content
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides the no-op base implementation used by generated placeholder cards. Mods normally register
    ///         placeholders through
    ///         <see cref="ModContentRegistry.RegisterPlaceholderCard{TPool}(string, PlaceholderCardDescriptor)" />
    ///         instead of subclassing this type.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供生成式占位卡牌使用的无操作基础实现。模组通常应通过
    ///         <see cref="ModContentRegistry.RegisterPlaceholderCard{TPool}(string, PlaceholderCardDescriptor)" />
    ///         注册占位卡牌，而不是继承此类型。
    ///     </para>
    /// </summary>
    /// <param name="baseCost">
    ///     <para xml:lang="en">The card's base energy cost.</para>
    ///     <para xml:lang="zh-CN">卡牌的基础能量费用。</para>
    /// </param>
    /// <param name="type">
    ///     <para xml:lang="en">The card type.</para>
    ///     <para xml:lang="zh-CN">卡牌类型。</para>
    /// </param>
    /// <param name="rarity">
    ///     <para xml:lang="en">The card rarity.</para>
    ///     <para xml:lang="zh-CN">卡牌稀有度。</para>
    /// </param>
    /// <param name="target">
    ///     <para xml:lang="en">The targeting mode used when playing the card.</para>
    ///     <para xml:lang="zh-CN">打出卡牌时使用的目标选择方式。</para>
    /// </param>
    /// <param name="showInCardLibrary">
    ///     <para xml:lang="en">
    ///         Whether the placeholder card appears in the in-game card library. Defaults to <see langword="false" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">占位卡牌是否显示在游戏内卡牌图鉴中，默认为 <see langword="false" />。</para>
    /// </param>
    public abstract class ModPlaceholderCardTemplate(
        int baseCost,
        CardType type,
        CardRarity rarity,
        TargetType target,
        bool showInCardLibrary = false)
        : ModCardTemplate(baseCost, type, rarity, target, showInCardLibrary)
    {
        /// <summary>
        ///     <para xml:lang="en">Completes immediately without applying a card effect.</para>
        ///     <para xml:lang="zh-CN">立即完成，不产生任何卡牌效果。</para>
        /// </summary>
        /// <param name="choiceContext">
        ///     <para xml:lang="en">The multiplayer choice context for the card play; unused by placeholder cards.</para>
        ///     <para xml:lang="zh-CN">打出卡牌时的多人选择上下文；占位卡牌不使用此参数。</para>
        /// </param>
        /// <param name="cardPlay">
        ///     <para xml:lang="en">The card-play metadata; unused by placeholder cards.</para>
        ///     <para xml:lang="zh-CN">打出卡牌的元数据；占位卡牌不使用此参数。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A completed <see cref="Task" />.</para>
        ///     <para xml:lang="zh-CN">已完成的 <see cref="Task" />。</para>
        /// </returns>
        protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
        {
            return Task.CompletedTask;
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides the configurable base implementation used by generated placeholder relics. Prefer
    ///         <see cref="ModContentRegistry.RegisterPlaceholderRelic{TPool}(string, PlaceholderRelicDescriptor)" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供生成式占位遗物使用的可配置基础实现。请优先使用
    ///         <see cref="ModContentRegistry.RegisterPlaceholderRelic{TPool}(string, PlaceholderRelicDescriptor)" />。
    ///     </para>
    /// </summary>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         On STS2 0.113.0 and later, the configured run eligibility is evaluated after the game's mode and late-act
    ///         restrictions; allowing a placeholder does not bypass those restrictions.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在 STS2 0.113.0 及更高版本中，配置的单局可用性会在游戏的模式及后期阶段限制之后判断；
    ///         允许占位遗物出现并不会绕过这些限制。
    ///     </para>
    /// </remarks>
    /// <param name="rarity">
    ///     <para xml:lang="en">The relic rarity.</para>
    ///     <para xml:lang="zh-CN">遗物稀有度。</para>
    /// </param>
    /// <param name="isUsedUp">
    ///     <para xml:lang="en">Whether the relic starts in the used-up state. Defaults to <see langword="false" />.</para>
    ///     <para xml:lang="zh-CN">遗物是否处于已耗尽状态，默认为 <see langword="false" />。</para>
    /// </param>
    /// <param name="hasUponPickupEffect">
    ///     <para xml:lang="en">Whether the relic declares an upon-pickup effect. Defaults to <see langword="false" />.</para>
    ///     <para xml:lang="zh-CN">遗物是否声明具有拾取时效果，默认为 <see langword="false" />。</para>
    /// </param>
    /// <param name="spawnsPets">
    ///     <para xml:lang="en">Whether the relic spawns pets during combat. Defaults to <see langword="false" />.</para>
    ///     <para xml:lang="zh-CN">遗物在战斗中是否生成宠物，默认为 <see langword="false" />。</para>
    /// </param>
    /// <param name="isStackable">
    ///     <para xml:lang="en">
    ///         Whether the player can hold multiple copies of the relic. Defaults to <see langword="false" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">玩家是否可以叠加持有多个该遗物，默认为 <see langword="false" />。</para>
    /// </param>
    /// <param name="addsPet">
    ///     <para xml:lang="en">
    ///         Whether acquiring the relic adds a pet to the player. Defaults to <see langword="false" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">获得该遗物时是否为玩家添加宠物，默认为 <see langword="false" />。</para>
    /// </param>
    /// <param name="showCounter">
    ///     <para xml:lang="en">
    ///         Whether the relic renders a numeric counter on its icon. Defaults to <see langword="false" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">是否在遗物图标上显示数值计数器，默认为 <see langword="false" />。</para>
    /// </param>
    /// <param name="displayAmount">
    ///     <para xml:lang="en">
    ///         The counter value displayed when <paramref name="showCounter" /> is <see langword="true" />. Defaults to
    ///         <c>0</c>.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         当 <paramref name="showCounter" /> 为 <see langword="true" /> 时显示的计数值，默认为 <c>0</c>。
    ///     </para>
    /// </param>
    /// <param name="includeEnergyHoverTip">
    ///     <para xml:lang="en">
    ///         Whether the relic automatically includes an energy hover tip. Defaults to <see langword="false" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">是否自动附加能量悬停提示，默认为 <see langword="false" />。</para>
    /// </param>
    /// <param name="merchantCostOverride">
    ///     <para xml:lang="en">
    ///         An explicit merchant gold cost when non-negative; negative values use the default cost for
    ///         <paramref name="rarity" />. Defaults to <c>-1</c>.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         非负时指定商人售价；负值时沿用 <paramref name="rarity" /> 对应的默认售价，默认为 <c>-1</c>。
    ///     </para>
    /// </param>
    /// <param name="alwaysAllowedInRun">
    ///     <para xml:lang="en">
    ///         Whether the relic reports itself as eligible to appear in a run. Defaults to <see langword="true" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">遗物是否声明自身允许在单局游戏中出现，默认为 <see langword="true" />。</para>
    /// </param>
    /// <param name="flashSfx">
    ///     <para xml:lang="en">
    ///         The sound event played when the relic flashes. Defaults to <c>event:/sfx/ui/relic_activate_general</c>.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         遗物触发闪烁时播放的音效事件路径，默认为 <c>event:/sfx/ui/relic_activate_general</c>。
    ///     </para>
    /// </param>
    /// <param name="shouldFlashOnPlayer">
    ///     <para xml:lang="en">
    ///         Whether the relic plays its flash feedback on the owning player. Defaults to <see langword="true" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">遗物触发时是否在所属玩家身上播放闪烁反馈，默认为 <see langword="true" />。</para>
    /// </param>
    public abstract class ModPlaceholderRelicTemplate(
        RelicRarity rarity,
        bool isUsedUp = false,
        bool hasUponPickupEffect = false,
        bool spawnsPets = false,
        bool isStackable = false,
        bool addsPet = false,
        bool showCounter = false,
        int displayAmount = 0,
        bool includeEnergyHoverTip = false,
        int merchantCostOverride = -1,
        bool alwaysAllowedInRun = true,
        string flashSfx = "event:/sfx/ui/relic_activate_general",
        bool shouldFlashOnPlayer = true)
        : ModRelicTemplate
    {
        /// <inheritdoc />
        public override RelicRarity Rarity => rarity;

        /// <inheritdoc />
        public override bool IsUsedUp => isUsedUp;

        /// <inheritdoc />
        public override bool HasUponPickupEffect => hasUponPickupEffect;

        /// <inheritdoc />
        public override bool SpawnsPets => spawnsPets;

        /// <inheritdoc />
        public override bool IsStackable => isStackable;

        /// <inheritdoc />
        public override bool AddsPet => addsPet;

        /// <inheritdoc />
        public override bool ShowCounter => showCounter;

        /// <inheritdoc />
        public override int DisplayAmount => displayAmount;

        /// <inheritdoc />
        protected override bool IncludeEnergyHoverTip => includeEnergyHoverTip;

        /// <inheritdoc />
        public override int MerchantCost => merchantCostOverride >= 0 ? merchantCostOverride : base.MerchantCost;

        /// <inheritdoc />
        public override string FlashSfx => flashSfx;

        /// <inheritdoc />
        public override bool ShouldFlashOnPlayer => shouldFlashOnPlayer;

        /// <inheritdoc />
#if STS2_AT_LEAST_0_113_0
        protected override bool IsAllowedInternal(IRunState runState)
#else
        public override bool IsAllowed(IRunState runState)
#endif
        {
            return alwaysAllowedInRun;
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides the configurable no-op base implementation used by generated placeholder potions. Prefer
    ///         <see cref="ModContentRegistry.RegisterPlaceholderPotion{TPool}(string, PlaceholderPotionDescriptor)" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供生成式占位药水使用的可配置无操作基础实现。请优先使用
    ///         <see cref="ModContentRegistry.RegisterPlaceholderPotion{TPool}(string, PlaceholderPotionDescriptor)" />。
    ///     </para>
    /// </summary>
    /// <param name="rarity">
    ///     <para xml:lang="en">The potion rarity.</para>
    ///     <para xml:lang="zh-CN">药水稀有度。</para>
    /// </param>
    /// <param name="usage">
    ///     <para xml:lang="en">When the potion is allowed to be used.</para>
    ///     <para xml:lang="zh-CN">允许使用该药水的时机。</para>
    /// </param>
    /// <param name="targetType">
    ///     <para xml:lang="en">The targeting mode used when drinking or throwing the potion.</para>
    ///     <para xml:lang="zh-CN">使用该药水时的目标选择方式。</para>
    /// </param>
    /// <param name="canBeGeneratedInCombat">
    ///     <para xml:lang="en">
    ///         Whether the potion can be randomly generated during combat. Defaults to <see langword="true" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">该药水是否可在战斗中随机生成，默认为 <see langword="true" />。</para>
    /// </param>
    /// <param name="passesCustomUsabilityCheck">
    ///     <para xml:lang="en">
    ///         The result returned by the placeholder potion's custom usability check. Defaults to
    ///         <see langword="true" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">占位药水自定义可用性检查的返回值，默认为 <see langword="true" />。</para>
    /// </param>
    public abstract class ModPlaceholderPotionTemplate(
        PotionRarity rarity,
        PotionUsage usage,
        TargetType targetType,
        bool canBeGeneratedInCombat = true,
        bool passesCustomUsabilityCheck = true)
        : ModPotionTemplate
    {
        /// <inheritdoc />
        public override PotionRarity Rarity => rarity;

        /// <inheritdoc />
        public override PotionUsage Usage => usage;

        /// <inheritdoc />
        public override TargetType TargetType => targetType;

        /// <inheritdoc />
        public override bool CanBeGeneratedInCombat => canBeGeneratedInCombat;

        /// <inheritdoc />
        public override bool PassesCustomUsabilityCheck => passesCustomUsabilityCheck;

        /// <summary>
        ///     <para xml:lang="en">Completes immediately without applying a potion effect.</para>
        ///     <para xml:lang="zh-CN">立即完成，不产生任何药水效果。</para>
        /// </summary>
        /// <param name="choiceContext">
        ///     <para xml:lang="en">The multiplayer choice context for using the potion; unused by placeholder potions.</para>
        ///     <para xml:lang="zh-CN">使用药水时的多人选择上下文；占位药水不使用此参数。</para>
        /// </param>
        /// <param name="target">
        ///     <para xml:lang="en">The selected target creature, if any; unused by placeholder potions.</para>
        ///     <para xml:lang="zh-CN">选定的目标生物（如有）；占位药水不使用此参数。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A completed <see cref="Task" />.</para>
        ///     <para xml:lang="zh-CN">已完成的 <see cref="Task" />。</para>
        /// </returns>
        protected override Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
        {
            return Task.CompletedTask;
        }
    }
}

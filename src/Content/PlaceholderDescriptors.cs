using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Entities.Relics;

namespace STS2RitsuLib.Content
{
    /// <summary>
    ///     <para xml:lang="en">Configures the model properties of a generated placeholder card.</para>
    ///     <para xml:lang="zh-CN">配置生成的占位卡牌模型属性。</para>
    /// </summary>
    /// <param name="BaseCost">
    ///     <para xml:lang="en">The card's base energy cost. Defaults to <c>1</c>.</para>
    ///     <para xml:lang="zh-CN">卡牌的基础能量费用，默认为 <c>1</c>。</para>
    /// </param>
    /// <param name="Type">
    ///     <para xml:lang="en">The card type. Defaults to <see cref="CardType.Skill" />.</para>
    ///     <para xml:lang="zh-CN">卡牌类型，默认为 <see cref="CardType.Skill" />。</para>
    /// </param>
    /// <param name="Rarity">
    ///     <para xml:lang="en">The card rarity. Defaults to <see cref="CardRarity.Token" />.</para>
    ///     <para xml:lang="zh-CN">卡牌稀有度，默认为 <see cref="CardRarity.Token" />。</para>
    /// </param>
    /// <param name="Target">
    ///     <para xml:lang="en">The targeting mode used when playing the card. Defaults to <see cref="TargetType.None" />.</para>
    ///     <para xml:lang="zh-CN">打出卡牌时使用的目标选择方式，默认为 <see cref="TargetType.None" />。</para>
    /// </param>
    /// <param name="ShowInCardLibrary">
    ///     <para xml:lang="en">
    ///         Whether the placeholder card appears in the in-game card library. Defaults to <see langword="false" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">占位卡牌是否显示在游戏内卡牌图鉴中，默认为 <see langword="false" />。</para>
    /// </param>
    public readonly record struct PlaceholderCardDescriptor(
        int BaseCost = 1,
        CardType Type = CardType.Skill,
        CardRarity Rarity = CardRarity.Token,
        TargetType Target = TargetType.None,
        bool ShowInCardLibrary = false);

    /// <summary>
    ///     <para xml:lang="en">Configures the model properties of a generated placeholder relic.</para>
    ///     <para xml:lang="zh-CN">配置生成的占位遗物模型属性。</para>
    /// </summary>
    /// <param name="Rarity">
    ///     <para xml:lang="en">The relic rarity. Defaults to <see cref="RelicRarity.Common" />.</para>
    ///     <para xml:lang="zh-CN">遗物稀有度，默认为 <see cref="RelicRarity.Common" />。</para>
    /// </param>
    /// <param name="IsUsedUp">
    ///     <para xml:lang="en">Whether the relic starts in the used-up state. Defaults to <see langword="false" />.</para>
    ///     <para xml:lang="zh-CN">遗物是否处于已耗尽状态，默认为 <see langword="false" />。</para>
    /// </param>
    /// <param name="HasUponPickupEffect">
    ///     <para xml:lang="en">Whether the relic declares an upon-pickup effect. Defaults to <see langword="false" />.</para>
    ///     <para xml:lang="zh-CN">遗物是否声明具有拾取时效果，默认为 <see langword="false" />。</para>
    /// </param>
    /// <param name="SpawnsPets">
    ///     <para xml:lang="en">Whether the relic spawns pets during combat. Defaults to <see langword="false" />.</para>
    ///     <para xml:lang="zh-CN">遗物在战斗中是否生成宠物，默认为 <see langword="false" />。</para>
    /// </param>
    /// <param name="IsStackable">
    ///     <para xml:lang="en">
    ///         Whether the player can hold multiple copies of the relic. Defaults to <see langword="false" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">玩家是否可以叠加持有多个该遗物，默认为 <see langword="false" />。</para>
    /// </param>
    /// <param name="AddsPet">
    ///     <para xml:lang="en">
    ///         Whether acquiring the relic adds a pet to the player. Defaults to <see langword="false" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">获得该遗物时是否为玩家添加宠物，默认为 <see langword="false" />。</para>
    /// </param>
    /// <param name="ShowCounter">
    ///     <para xml:lang="en">
    ///         Whether the relic renders a numeric counter on its icon. Defaults to <see langword="false" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">是否在遗物图标上显示数值计数器，默认为 <see langword="false" />。</para>
    /// </param>
    /// <param name="DisplayAmount">
    ///     <para xml:lang="en">
    ///         The counter value displayed when <paramref name="ShowCounter" /> is <see langword="true" />. Defaults
    ///         to <c>0</c>.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         当 <paramref name="ShowCounter" /> 为 <see langword="true" /> 时显示的计数值，默认为 <c>0</c>。
    ///     </para>
    /// </param>
    /// <param name="IncludeEnergyHoverTip">
    ///     <para xml:lang="en">
    ///         Whether the relic automatically includes the energy hover tip. Defaults to <see langword="false" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">是否自动附加能量悬停提示，默认为 <see langword="false" />。</para>
    /// </param>
    /// <param name="MerchantCostOverride">
    ///     <para xml:lang="en">
    ///         An explicit merchant gold cost when non-negative; negative values use the default cost for
    ///         <paramref name="Rarity" />. Defaults to <c>-1</c>.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         非负时指定商人售价；负值时沿用 <paramref name="Rarity" /> 对应的默认售价，默认为 <c>-1</c>。
    ///     </para>
    /// </param>
    /// <param name="AlwaysAllowedInRun">
    ///     <para xml:lang="en">
    ///         Whether the relic reports itself as eligible to appear in a run. Defaults to <see langword="true" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">遗物是否声明自身允许在单局游戏中出现，默认为 <see langword="true" />。</para>
    /// </param>
    /// <param name="FlashSfx">
    ///     <para xml:lang="en">
    ///         The sound event played when the relic flashes. Defaults to
    ///         <c>event:/sfx/ui/relic_activate_general</c>.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         遗物触发闪烁时播放的音效事件路径，默认为 <c>event:/sfx/ui/relic_activate_general</c>。
    ///     </para>
    /// </param>
    /// <param name="ShouldFlashOnPlayer">
    ///     <para xml:lang="en">
    ///         Whether the relic plays its flash feedback on the owning player. Defaults to <see langword="true" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">遗物触发时是否在所属玩家身上播放闪烁反馈，默认为 <see langword="true" />。</para>
    /// </param>
    public readonly record struct PlaceholderRelicDescriptor(
        RelicRarity Rarity = RelicRarity.Common,
        bool IsUsedUp = false,
        bool HasUponPickupEffect = false,
        bool SpawnsPets = false,
        bool IsStackable = false,
        bool AddsPet = false,
        bool ShowCounter = false,
        int DisplayAmount = 0,
        bool IncludeEnergyHoverTip = false,
        int MerchantCostOverride = -1,
        bool AlwaysAllowedInRun = true,
        string FlashSfx = "event:/sfx/ui/relic_activate_general",
        bool ShouldFlashOnPlayer = true);

    /// <summary>
    ///     <para xml:lang="en">Configures the model properties of a generated placeholder potion.</para>
    ///     <para xml:lang="zh-CN">配置生成的占位药水模型属性。</para>
    /// </summary>
    /// <param name="Rarity">
    ///     <para xml:lang="en">The potion rarity. Defaults to <see cref="PotionRarity.Common" />.</para>
    ///     <para xml:lang="zh-CN">药水稀有度，默认为 <see cref="PotionRarity.Common" />。</para>
    /// </param>
    /// <param name="Usage">
    ///     <para xml:lang="en">When the potion is allowed to be used. Defaults to <see cref="PotionUsage.AnyTime" />.</para>
    ///     <para xml:lang="zh-CN">允许使用该药水的时机，默认为 <see cref="PotionUsage.AnyTime" />。</para>
    /// </param>
    /// <param name="Target">
    ///     <para xml:lang="en">
    ///         The targeting mode used when drinking or throwing the potion. Defaults to <see cref="TargetType.None" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">使用该药水时的目标选择方式，默认为 <see cref="TargetType.None" />。</para>
    /// </param>
    /// <param name="CanBeGeneratedInCombat">
    ///     <para xml:lang="en">
    ///         Whether the potion can be randomly generated during combat. Defaults to <see langword="true" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">该药水是否可在战斗中随机生成，默认为 <see langword="true" />。</para>
    /// </param>
    /// <param name="PassesCustomUsabilityCheck">
    ///     <para xml:lang="en">
    ///         The result returned by the placeholder potion's custom usability check. Defaults to
    ///         <see langword="true" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">占位药水自定义可用性检查的返回值，默认为 <see langword="true" />。</para>
    /// </param>
    public readonly record struct PlaceholderPotionDescriptor(
        PotionRarity Rarity = PotionRarity.Common,
        PotionUsage Usage = PotionUsage.AnyTime,
        TargetType Target = TargetType.None,
        bool CanBeGeneratedInCombat = true,
        bool PassesCustomUsabilityCheck = true);
}

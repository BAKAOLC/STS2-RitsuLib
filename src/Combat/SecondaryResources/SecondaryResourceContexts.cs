using CombatStateLike = MegaCrit.Sts2.Core.Combat.ICombatState;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.Combat.SecondaryResources
{
    /// <summary>
    ///     <para xml:lang="en">Provides shared data for operations on a player's secondary resource.</para>
    ///     <para xml:lang="zh-CN">提供操作玩家次级资源时使用的共享数据。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">The active combat state.</para>
    ///     <para xml:lang="zh-CN">当前的战斗状态。</para>
    /// </param>
    /// <param name="Player">
    ///     <para xml:lang="en">The player who owns the secondary resource.</para>
    ///     <para xml:lang="zh-CN">拥有该次级资源的玩家。</para>
    /// </param>
    /// <param name="Definition">
    ///     <para xml:lang="en">The registered secondary-resource definition.</para>
    ///     <para xml:lang="zh-CN">已注册的次级资源定义。</para>
    /// </param>
    /// <param name="Source">
    ///     <para xml:lang="en">The optional model responsible for the operation.</para>
    ///     <para xml:lang="zh-CN">触发该操作的可选模型。</para>
    /// </param>
    public readonly record struct SecondaryResourceContext(
        CombatStateLike CombatState,
        Player Player,
        SecondaryResourceDefinition Definition,
        AbstractModel? Source);

    /// <summary>
    ///     <para xml:lang="en">Provides data for maximum-amount calculation.</para>
    ///     <para xml:lang="zh-CN">提供计算最大数量时使用的数据。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">The active combat state.</para>
    ///     <para xml:lang="zh-CN">当前的战斗状态。</para>
    /// </param>
    /// <param name="Player">
    ///     <para xml:lang="en">The player who owns the secondary resource.</para>
    ///     <para xml:lang="zh-CN">拥有该次级资源的玩家。</para>
    /// </param>
    /// <param name="Definition">
    ///     <para xml:lang="en">The registered secondary-resource definition.</para>
    ///     <para xml:lang="zh-CN">已注册的次级资源定义。</para>
    /// </param>
    public readonly record struct SecondaryResourceMaxContext(
        CombatStateLike CombatState,
        Player Player,
        SecondaryResourceDefinition Definition);

    /// <summary>
    ///     <para xml:lang="en">Describes a committed resource amount change.</para>
    ///     <para xml:lang="zh-CN">描述已提交的资源数量变化。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">The active combat state.</para>
    ///     <para xml:lang="zh-CN">当前的战斗状态。</para>
    /// </param>
    /// <param name="Player">
    ///     <para xml:lang="en">The player who owns the secondary resource.</para>
    ///     <para xml:lang="zh-CN">拥有该次级资源的玩家。</para>
    /// </param>
    /// <param name="Definition">
    ///     <para xml:lang="en">The registered secondary-resource definition.</para>
    ///     <para xml:lang="zh-CN">已注册的次级资源定义。</para>
    /// </param>
    /// <param name="OldAmount">
    ///     <para xml:lang="en">The resource amount before the change.</para>
    ///     <para xml:lang="zh-CN">变化前的资源数量。</para>
    /// </param>
    /// <param name="NewAmount">
    ///     <para xml:lang="en">The resource amount after the change.</para>
    ///     <para xml:lang="zh-CN">变化后的资源数量。</para>
    /// </param>
    /// <param name="Delta">
    ///     <para xml:lang="en">
    ///         The signed net change between <paramref name="OldAmount" /> and <paramref name="NewAmount" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         <paramref name="OldAmount" /> 与 <paramref name="NewAmount" /> 之间的带符号净变化量。
    ///     </para>
    /// </param>
    /// <param name="Reason">
    ///     <para xml:lang="en">The reason describing why the resource changed.</para>
    ///     <para xml:lang="zh-CN">描述资源变化原因的枚举值。</para>
    /// </param>
    /// <param name="Source">
    ///     <para xml:lang="en">The optional model responsible for the change.</para>
    ///     <para xml:lang="zh-CN">引起此次变化的可选模型。</para>
    /// </param>
    public readonly record struct SecondaryResourceChangeContext(
        CombatStateLike CombatState,
        Player Player,
        SecondaryResourceDefinition Definition,
        int OldAmount,
        int NewAmount,
        int Delta,
        SecondaryResourceChangeReason Reason,
        AbstractModel? Source);

    /// <summary>
    ///     <para xml:lang="en">Describes a proposed resource payment.</para>
    ///     <para xml:lang="zh-CN">描述拟执行的资源支付。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">The active combat state.</para>
    ///     <para xml:lang="zh-CN">当前的战斗状态。</para>
    /// </param>
    /// <param name="Player">
    ///     <para xml:lang="en">The player paying the secondary resource.</para>
    ///     <para xml:lang="zh-CN">支付该次级资源的玩家。</para>
    /// </param>
    /// <param name="Definition">
    ///     <para xml:lang="en">The registered secondary-resource definition.</para>
    ///     <para xml:lang="zh-CN">已注册的次级资源定义。</para>
    /// </param>
    /// <param name="Card">
    ///     <para xml:lang="en">The optional card whose play triggered the payment.</para>
    ///     <para xml:lang="zh-CN">触发本次支付的可选卡牌。</para>
    /// </param>
    /// <param name="Amount">
    ///     <para xml:lang="en">The resource amount being spent.</para>
    ///     <para xml:lang="zh-CN">正在支付的资源数量。</para>
    /// </param>
    /// <param name="Source">
    ///     <para xml:lang="en">The optional model responsible for the payment.</para>
    ///     <para xml:lang="zh-CN">发起本次支付的可选模型。</para>
    /// </param>
    public readonly record struct SecondaryResourceSpendContext(
        CombatStateLike CombatState,
        Player Player,
        SecondaryResourceDefinition Definition,
        CardModel? Card,
        int Amount,
        AbstractModel? Source);

    /// <summary>
    ///     <para xml:lang="en">Provides data for resolving the insufficient-payment policy.</para>
    ///     <para xml:lang="zh-CN">提供解析资源不足支付策略时使用的数据。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">The active combat state.</para>
    ///     <para xml:lang="zh-CN">当前的战斗状态。</para>
    /// </param>
    /// <param name="Player">
    ///     <para xml:lang="en">The player attempting the payment.</para>
    ///     <para xml:lang="zh-CN">尝试执行支付的玩家。</para>
    /// </param>
    /// <param name="Definition">
    ///     <para xml:lang="en">The registered secondary-resource definition.</para>
    ///     <para xml:lang="zh-CN">已注册的次级资源定义。</para>
    /// </param>
    /// <param name="Card">
    ///     <para xml:lang="en">The card requiring the payment.</para>
    ///     <para xml:lang="zh-CN">需要执行该支付的卡牌。</para>
    /// </param>
    /// <param name="UseId">
    ///     <para xml:lang="en">The identifier of the payment use being resolved.</para>
    ///     <para xml:lang="zh-CN">正在解析的支付条款标识符。</para>
    /// </param>
    /// <param name="Kind">
    ///     <para xml:lang="en">The kind of secondary-resource payment use.</para>
    ///     <para xml:lang="zh-CN">次级资源支付条款的类型。</para>
    /// </param>
    /// <param name="Cost">
    ///     <para xml:lang="en">The total required resource cost.</para>
    ///     <para xml:lang="zh-CN">所需的总资源费用。</para>
    /// </param>
    /// <param name="AmountAvailable">
    ///     <para xml:lang="en">The resource amount currently available to spend.</para>
    ///     <para xml:lang="zh-CN">当前可用于支付的资源数量。</para>
    /// </param>
    /// <param name="AmountToSpend">
    ///     <para xml:lang="en">The portion of the cost that will be spent from the resource itself.</para>
    ///     <para xml:lang="zh-CN">将从该资源本身扣除的数量。</para>
    /// </param>
    /// <param name="Shortfall">
    ///     <para xml:lang="en">
    ///         The unpaid shortfall remaining after spending <paramref name="AmountToSpend" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">扣除 <paramref name="AmountToSpend" /> 后仍剩余的未支付缺口。</para>
    /// </param>
    /// <param name="Source">
    ///     <para xml:lang="en">The optional model responsible for the payment.</para>
    ///     <para xml:lang="zh-CN">发起本次支付的可选模型。</para>
    /// </param>
    public readonly record struct SecondaryResourceInsufficientPaymentContext(
        CombatStateLike CombatState,
        Player Player,
        SecondaryResourceDefinition Definition,
        CardModel Card,
        string UseId,
        SecondaryResourceUseKind Kind,
        int Cost,
        int AmountAvailable,
        int AmountToSpend,
        int Shortfall,
        AbstractModel? Source);

    /// <summary>
    ///     <para xml:lang="en">Provides data for side-effect-free planning of a replacement payment.</para>
    ///     <para xml:lang="zh-CN">提供无副作用地规划替代支付时使用的数据。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">The active combat state.</para>
    ///     <para xml:lang="zh-CN">当前的战斗状态。</para>
    /// </param>
    /// <param name="Player">
    ///     <para xml:lang="en">The player attempting the payment.</para>
    ///     <para xml:lang="zh-CN">尝试执行支付的玩家。</para>
    /// </param>
    /// <param name="Definition">
    ///     <para xml:lang="en">The registered secondary-resource definition.</para>
    ///     <para xml:lang="zh-CN">已注册的次级资源定义。</para>
    /// </param>
    /// <param name="Card">
    ///     <para xml:lang="en">The card requiring the payment.</para>
    ///     <para xml:lang="zh-CN">需要执行该支付的卡牌。</para>
    /// </param>
    /// <param name="UseId">
    ///     <para xml:lang="en">The identifier of the payment use being resolved.</para>
    ///     <para xml:lang="zh-CN">正在解析的支付条款标识符。</para>
    /// </param>
    /// <param name="Kind">
    ///     <para xml:lang="en">The kind of secondary-resource payment use.</para>
    ///     <para xml:lang="zh-CN">次级资源支付条款的类型。</para>
    /// </param>
    /// <param name="Cost">
    ///     <para xml:lang="en">The total required resource cost.</para>
    ///     <para xml:lang="zh-CN">所需的总资源费用。</para>
    /// </param>
    /// <param name="AmountAvailable">
    ///     <para xml:lang="en">The resource amount currently available to spend.</para>
    ///     <para xml:lang="zh-CN">当前可用于支付的资源数量。</para>
    /// </param>
    /// <param name="AmountToSpend">
    ///     <para xml:lang="en">The portion of the cost planned to be spent from the resource itself.</para>
    ///     <para xml:lang="zh-CN">计划从该资源本身扣除的数量。</para>
    /// </param>
    /// <param name="Shortfall">
    ///     <para xml:lang="en">The shortfall available for replacement payment.</para>
    ///     <para xml:lang="zh-CN">可由替代支付弥补的缺口数量。</para>
    /// </param>
    /// <param name="Source">
    ///     <para xml:lang="en">The optional model responsible for the payment.</para>
    ///     <para xml:lang="zh-CN">发起本次支付的可选模型。</para>
    /// </param>
    public readonly record struct SecondaryResourceShortfallResolutionContext(
        CombatStateLike CombatState,
        Player Player,
        SecondaryResourceDefinition Definition,
        CardModel Card,
        string UseId,
        SecondaryResourceUseKind Kind,
        int Cost,
        int AmountAvailable,
        int AmountToSpend,
        int Shortfall,
        AbstractModel? Source);

    /// <summary>
    ///     <para xml:lang="en">Describes a committed required payment that still has a shortfall.</para>
    ///     <para xml:lang="zh-CN">描述已提交且仍有缺口的必需支付。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">The active combat state.</para>
    ///     <para xml:lang="zh-CN">当前的战斗状态。</para>
    /// </param>
    /// <param name="Player">
    ///     <para xml:lang="en">The player who committed the payment.</para>
    ///     <para xml:lang="zh-CN">提交本次支付的玩家。</para>
    /// </param>
    /// <param name="Definition">
    ///     <para xml:lang="en">The registered secondary-resource definition.</para>
    ///     <para xml:lang="zh-CN">已注册的次级资源定义。</para>
    /// </param>
    /// <param name="Card">
    ///     <para xml:lang="en">The card whose required payment had a shortfall.</para>
    ///     <para xml:lang="zh-CN">必需支付存在缺口的卡牌。</para>
    /// </param>
    /// <param name="UseId">
    ///     <para xml:lang="en">The identifier of the payment use that was committed.</para>
    ///     <para xml:lang="zh-CN">已提交的支付条款标识符。</para>
    /// </param>
    /// <param name="Kind">
    ///     <para xml:lang="en">The kind of secondary-resource payment use.</para>
    ///     <para xml:lang="zh-CN">次级资源支付条款的类型。</para>
    /// </param>
    /// <param name="Cost">
    ///     <para xml:lang="en">The total required resource cost.</para>
    ///     <para xml:lang="zh-CN">所需的总资源费用。</para>
    /// </param>
    /// <param name="AmountAvailable">
    ///     <para xml:lang="en">The resource amount that was available before committing the payment.</para>
    ///     <para xml:lang="zh-CN">提交支付前可用的资源数量。</para>
    /// </param>
    /// <param name="AmountSpent">
    ///     <para xml:lang="en">The amount actually spent from the secondary resource.</para>
    ///     <para xml:lang="zh-CN">实际从该次级资源中支付的数量。</para>
    /// </param>
    /// <param name="OriginalShortfall">
    ///     <para xml:lang="en">The initial shortfall before any replacement payment was applied.</para>
    ///     <para xml:lang="zh-CN">应用任何替代支付之前的初始缺口。</para>
    /// </param>
    /// <param name="CoveredShortfall">
    ///     <para xml:lang="en">The portion of the shortfall covered by replacement payments.</para>
    ///     <para xml:lang="zh-CN">由替代支付所弥补的缺口数量。</para>
    /// </param>
    /// <param name="Shortfall">
    ///     <para xml:lang="en">The remaining uncovered shortfall after replacement payments.</para>
    ///     <para xml:lang="zh-CN">扣除替代支付后仍未弥补的剩余缺口。</para>
    /// </param>
    /// <param name="Source">
    ///     <para xml:lang="en">The optional model responsible for the payment.</para>
    ///     <para xml:lang="zh-CN">发起本次支付的可选模型。</para>
    /// </param>
    /// <param name="Ledger">
    ///     <para xml:lang="en">The play ledger recording secondary-resource payments for this card play.</para>
    ///     <para xml:lang="zh-CN">记录本次出牌次级资源支付详情的出牌账本。</para>
    /// </param>
    public readonly record struct SecondaryResourceShortfallContext(
        CombatStateLike CombatState,
        Player Player,
        SecondaryResourceDefinition Definition,
        CardModel Card,
        string UseId,
        SecondaryResourceUseKind Kind,
        int Cost,
        int AmountAvailable,
        int AmountSpent,
        int OriginalShortfall,
        int CoveredShortfall,
        int Shortfall,
        AbstractModel? Source,
        SecondaryResourcePlayLedger Ledger);

    /// <summary>
    ///     <para xml:lang="en">Provides data for global resource-cost modification.</para>
    ///     <para xml:lang="zh-CN">提供全局修正资源费用时使用的数据。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">The active combat state.</para>
    ///     <para xml:lang="zh-CN">当前的战斗状态。</para>
    /// </param>
    /// <param name="Player">
    ///     <para xml:lang="en">The player who owns the card.</para>
    ///     <para xml:lang="zh-CN">拥有该卡牌的玩家。</para>
    /// </param>
    /// <param name="Card">
    ///     <para xml:lang="en">The card whose secondary-resource cost is being calculated.</para>
    ///     <para xml:lang="zh-CN">正在计算次级资源费用的卡牌。</para>
    /// </param>
    /// <param name="Definition">
    ///     <para xml:lang="en">The registered secondary-resource definition.</para>
    ///     <para xml:lang="zh-CN">已注册的次级资源定义。</para>
    /// </param>
    /// <param name="OriginalCost">
    ///     <para xml:lang="en">The card's base secondary-resource cost before global hooks run.</para>
    ///     <para xml:lang="zh-CN">全局钩子运行前卡牌的基础次级资源费用。</para>
    /// </param>
    public readonly record struct SecondaryResourceCostContext(
        CombatStateLike CombatState,
        Player Player,
        CardModel Card,
        SecondaryResourceDefinition Definition,
        decimal OriginalCost);

    /// <summary>
    ///     <para xml:lang="en">Provides data for a card-local secondary-resource cost modifier.</para>
    ///     <para xml:lang="zh-CN">提供卡牌局部修正次级资源费用时使用的数据。</para>
    /// </summary>
    /// <param name="Card">
    ///     <para xml:lang="en">The card whose secondary-resource cost is being modified.</para>
    ///     <para xml:lang="zh-CN">正在修正次级资源费用的卡牌。</para>
    /// </param>
    /// <param name="Definition">
    ///     <para xml:lang="en">The registered secondary-resource definition.</para>
    ///     <para xml:lang="zh-CN">已注册的次级资源定义。</para>
    /// </param>
    /// <param name="Use">
    ///     <para xml:lang="en">The payment use whose cost is being calculated.</para>
    ///     <para xml:lang="zh-CN">正在计算费用的支付条款。</para>
    /// </param>
    /// <param name="OriginalCost">
    ///     <para xml:lang="en">The base cost defined by <paramref name="Use" />.</para>
    ///     <para xml:lang="zh-CN">由 <paramref name="Use" /> 定义的基础费用。</para>
    /// </param>
    public readonly record struct SecondaryResourceCardCostContext(
        CardModel Card,
        SecondaryResourceDefinition Definition,
        SecondaryResourcePlayUse Use,
        decimal OriginalCost);

    /// <summary>
    ///     <para xml:lang="en">Provides data for modifying a captured secondary X value.</para>
    ///     <para xml:lang="zh-CN">提供修正已捕获次级 X 值时使用的数据。</para>
    /// </summary>
    /// <param name="CombatState">
    ///     <para xml:lang="en">The active combat state.</para>
    ///     <para xml:lang="zh-CN">当前的战斗状态。</para>
    /// </param>
    /// <param name="Player">
    ///     <para xml:lang="en">The player playing the card.</para>
    ///     <para xml:lang="zh-CN">打出该卡牌的玩家。</para>
    /// </param>
    /// <param name="Card">
    ///     <para xml:lang="en">The X-cost card being played.</para>
    ///     <para xml:lang="zh-CN">正在打出的 X 费用卡牌。</para>
    /// </param>
    /// <param name="Definition">
    ///     <para xml:lang="en">The registered secondary-resource definition.</para>
    ///     <para xml:lang="zh-CN">已注册的次级资源定义。</para>
    /// </param>
    /// <param name="OriginalValue">
    ///     <para xml:lang="en">The initial X value captured before hooks modify it.</para>
    ///     <para xml:lang="zh-CN">钩子修正前捕获的初始 X 值。</para>
    /// </param>
    public readonly record struct SecondaryResourceXContext(
        CombatStateLike CombatState,
        Player Player,
        CardModel Card,
        SecondaryResourceDefinition Definition,
        int OriginalValue);
}

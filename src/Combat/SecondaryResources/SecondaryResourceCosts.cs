using CombatStateLike = MegaCrit.Sts2.Core.Combat.ICombatState;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Cards.FreePlay;
using STS2RitsuLib.Models;
using STS2RitsuLib.Models.Capabilities;
using STS2RitsuLib.Utils;

namespace STS2RitsuLib.Combat.SecondaryResources
{
    /// <summary>
    ///     <para xml:lang="en">Specifies how long an attached secondary-resource card cost remains active.</para>
    ///     <para xml:lang="zh-CN">指定附加到卡牌上的次级资源费用的生效时长。</para>
    /// </summary>
    public enum SecondaryResourceCostDuration
    {
        /// <summary>
        ///     <para xml:lang="en">Persists until explicitly replaced or cleared.</para>
        ///     <para xml:lang="zh-CN">持续生效，直至被显式替换或清除。</para>
        /// </summary>
        Permanent,

        /// <summary>
        ///     <para xml:lang="en">Clears after the card is next played successfully.</para>
        ///     <para xml:lang="zh-CN">在卡牌下一次成功打出后清除。</para>
        /// </summary>
        UntilPlayed,

        /// <summary>
        ///     <para xml:lang="en">Clears at the end of the current turn.</para>
        ///     <para xml:lang="zh-CN">在当前回合结束时清除。</para>
        /// </summary>
        ThisTurn,

        /// <summary>
        ///     <para xml:lang="en">Lasts for the lifetime of the card's current combat instance.</para>
        ///     <para xml:lang="zh-CN">在卡牌当前战斗实例的生命周期内持续生效。</para>
        /// </summary>
        ThisCombat,
    }

    /// <summary>
    ///     <para xml:lang="en">Describes a fixed or X cost paid with a single secondary resource.</para>
    ///     <para xml:lang="zh-CN">描述使用一种次级资源支付的固定费用或 X 费用。</para>
    /// </summary>
    /// <param name="Amount">
    ///     <para xml:lang="en">
    ///         The fixed amount required when <paramref name="CostsX" /> is <see langword="false" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         当 <paramref name="CostsX" /> 为 <see langword="false" /> 时需要支付的固定数量。
    ///     </para>
    /// </param>
    /// <param name="CostsX">
    ///     <para xml:lang="en">
    ///         <see langword="true" /> to consume all available resource as an X cost; <see langword="false" /> for a
    ///         fixed cost.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为 <see langword="true" /> 时作为 X 费用消耗全部可用资源；为 <see langword="false" /> 时表示固定费用。
    ///     </para>
    /// </param>
    /// <param name="XMultiplier">
    ///     <para xml:lang="en">
    ///         The positive multiplier applied to the resolved X value when <paramref name="CostsX" /> is
    ///         <see langword="true" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         当 <paramref name="CostsX" /> 为 <see langword="true" /> 时应用于解析后 X 值的正数倍率。
    ///     </para>
    /// </param>
    public sealed record SecondaryResourceCost(
        int Amount,
        bool CostsX = false,
        int XMultiplier = 1)
    {
        /// <summary>
        ///     <para xml:lang="en">Gets a shared fixed cost of zero.</para>
        ///     <para xml:lang="zh-CN">获取共享的零值固定费用。</para>
        /// </summary>
        public static SecondaryResourceCost Free { get; } = new(0);

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets whether this descriptor requires payment (either an X cost or a positive fixed amount).
        ///     </para>
        ///     <para xml:lang="zh-CN">获取该描述是否表示需要支付的费用（X 费用或正数固定费用）。</para>
        /// </summary>
        public bool IsMaterial => CostsX || Amount > 0;

        /// <summary>
        ///     <para xml:lang="en">Creates an X-cost descriptor with the specified value multiplier.</para>
        ///     <para xml:lang="zh-CN">创建具有指定数值倍率的 X 费用描述。</para>
        /// </summary>
        /// <param name="multiplier">
        ///     <para xml:lang="en">The positive multiplier applied to the resolved X value.</para>
        ///     <para xml:lang="zh-CN">应用于解析后 X 值的正数倍率。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new <see cref="SecondaryResourceCost" /> configured as an X cost.</para>
        ///     <para xml:lang="zh-CN">配置为 X 费用的新 <see cref="SecondaryResourceCost" /> 实例。</para>
        /// </returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en"><paramref name="multiplier" /> is less than or equal to zero.</para>
        ///     <para xml:lang="zh-CN"><paramref name="multiplier" /> 小于或等于零。</para>
        /// </exception>
        public static SecondaryResourceCost X(int multiplier = 1)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(multiplier);
            return new(0, true, multiplier);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Stores layered secondary-resource costs attached to a single card.</para>
    ///     <para xml:lang="zh-CN">存储附加到单张卡牌上的分层次级资源费用。</para>
    /// </summary>
    public sealed class SecondaryResourceCostSet
    {
        private readonly Dictionary<string, List<SecondaryResourceCostLayer>> _costs =
            new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        ///     <para xml:lang="en">Gets whether at least one attached cost layer can require payment.</para>
        ///     <para xml:lang="zh-CN">获取是否至少有一个已附加的费用层可能需要支付。</para>
        /// </summary>
        public bool HasCosts =>
            _costs.Values.SelectMany(static layers => layers).Any(static layer => layer.Cost.IsMaterial);

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the resource IDs that currently have attached cost layers, in deterministic ordinal order.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取当前存在附加费用层的资源 ID，按确定的序数顺序排列。</para>
        /// </summary>
        public IReadOnlyList<string> ResourceIds =>
            [.. _costs.Keys.OrderBy(static id => id, StringComparer.Ordinal)];

        internal bool HasLayers => _costs.Count > 0;

        internal bool HasPermanentLayers =>
            _costs.Values
                .SelectMany(static layers => layers)
                .Any(static layer => layer.Duration == SecondaryResourceCostDuration.Permanent);

        /// <summary>
        ///     <para xml:lang="en">Occurs after the attached cost layers change.</para>
        ///     <para xml:lang="zh-CN">在附加费用层发生变化后触发。</para>
        /// </summary>
        public event Action? Changed;

        /// <summary>
        ///     <para xml:lang="en">Sets a persistent fixed cost for a resource.</para>
        ///     <para xml:lang="zh-CN">为指定资源设置持续生效的固定费用。</para>
        /// </summary>
        /// <param name="resourceId">
        ///     <para xml:lang="en">The full registered resource ID.</para>
        ///     <para xml:lang="zh-CN">已注册资源的完整 ID。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">The fixed cost amount; negative values are clamped to zero.</para>
        ///     <para xml:lang="zh-CN">固定费用数量；负值会被限制为零。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This <see cref="SecondaryResourceCostSet" /> instance for fluent chaining.</para>
        ///     <para xml:lang="zh-CN">当前 <see cref="SecondaryResourceCostSet" /> 实例，便于链式调用。</para>
        /// </returns>
        public SecondaryResourceCostSet Set(string resourceId, int amount)
        {
            return Set(resourceId, new SecondaryResourceCost(Math.Max(0, amount)));
        }

        /// <summary>
        ///     <para xml:lang="en">Sets a persistent cost descriptor for a resource.</para>
        ///     <para xml:lang="zh-CN">为指定资源设置持续生效的费用描述。</para>
        /// </summary>
        /// <param name="resourceId">
        ///     <para xml:lang="en">The full registered resource ID.</para>
        ///     <para xml:lang="zh-CN">已注册资源的完整 ID。</para>
        /// </param>
        /// <param name="cost">
        ///     <para xml:lang="en">The cost descriptor to attach.</para>
        ///     <para xml:lang="zh-CN">要附加的费用描述。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This <see cref="SecondaryResourceCostSet" /> instance for fluent chaining.</para>
        ///     <para xml:lang="zh-CN">当前 <see cref="SecondaryResourceCostSet" /> 实例，便于链式调用。</para>
        /// </returns>
        public SecondaryResourceCostSet Set(string resourceId, SecondaryResourceCost cost)
        {
            return Set(resourceId, cost, SecondaryResourceCostDuration.Permanent);
        }

        /// <summary>
        ///     <para xml:lang="en">Sets a cost descriptor for a resource with the specified duration.</para>
        ///     <para xml:lang="zh-CN">为指定资源设置具有指定生效时长的费用描述。</para>
        /// </summary>
        /// <param name="resourceId">
        ///     <para xml:lang="en">The full registered resource ID.</para>
        ///     <para xml:lang="zh-CN">已注册资源的完整 ID。</para>
        /// </param>
        /// <param name="cost">
        ///     <para xml:lang="en">The cost descriptor to attach.</para>
        ///     <para xml:lang="zh-CN">要附加的费用描述。</para>
        /// </param>
        /// <param name="duration">
        ///     <para xml:lang="en">How long the cost layer remains active.</para>
        ///     <para xml:lang="zh-CN">该费用层的生效时长。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This <see cref="SecondaryResourceCostSet" /> instance for fluent chaining.</para>
        ///     <para xml:lang="zh-CN">当前 <see cref="SecondaryResourceCostSet" /> 实例，便于链式调用。</para>
        /// </returns>
        public SecondaryResourceCostSet Set(
            string resourceId,
            SecondaryResourceCost cost,
            SecondaryResourceCostDuration duration)
        {
            return Set(resourceId, cost, duration, null);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Sets a persistent fixed cost whose shortfall does not prevent the card from being played.
        ///     </para>
        ///     <para xml:lang="zh-CN">设置一项持续生效、且出现缺口时不会阻止打出卡牌的固定费用。</para>
        /// </summary>
        /// <param name="resourceId">
        ///     <para xml:lang="en">The full registered resource ID.</para>
        ///     <para xml:lang="zh-CN">已注册资源的完整 ID。</para>
        /// </param>
        /// <param name="amount">
        ///     <para xml:lang="en">The fixed cost amount; negative values are clamped to zero.</para>
        ///     <para xml:lang="zh-CN">固定费用数量；负值会被限制为零。</para>
        /// </param>
        /// <param name="onShortfall">
        ///     <para xml:lang="en">An optional callback invoked after committing a payment with a remaining shortfall.</para>
        ///     <para xml:lang="zh-CN">在提交仍有剩余缺口的支付后调用的可选回调。</para>
        /// </param>
        /// <param name="spendAvailable">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to spend any available resource before recording the shortfall;
        ///         <see langword="false" /> to leave available resource untouched.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时先消耗当前可用资源再记录缺口；为 <see langword="false" /> 时不消耗已有资源。
        ///     </para>
        /// </param>
        /// <param name="resolveShortfall">
        ///     <para xml:lang="en">
        ///         An optional side-effect-free planner that covers part or all of the shortfall with a replacement
        ///         payment.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的无副作用替代支付规划器，用于以替代支付补足部分或全部缺口。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This <see cref="SecondaryResourceCostSet" /> instance for fluent chaining.</para>
        ///     <para xml:lang="zh-CN">当前 <see cref="SecondaryResourceCostSet" /> 实例，便于链式调用。</para>
        /// </returns>
        public SecondaryResourceCostSet SetAllowingShortfall(
            string resourceId,
            int amount,
            SecondaryResourceShortfallPaymentHandler? onShortfall = null,
            bool spendAvailable = true,
            SecondaryResourceShortfallResolver? resolveShortfall = null)
        {
            return SetAllowingShortfall(
                resourceId,
                new SecondaryResourceCost(Math.Max(0, amount)),
                onShortfall,
                spendAvailable,
                resolveShortfall);
        }

        /// <summary>
        ///     <para xml:lang="en">Sets a cost descriptor whose shortfall does not prevent the card from being played.</para>
        ///     <para xml:lang="zh-CN">设置一项出现缺口时不会阻止打出卡牌的费用描述。</para>
        /// </summary>
        /// <param name="resourceId">
        ///     <para xml:lang="en">The full registered resource ID.</para>
        ///     <para xml:lang="zh-CN">已注册资源的完整 ID。</para>
        /// </param>
        /// <param name="cost">
        ///     <para xml:lang="en">The cost descriptor to attach.</para>
        ///     <para xml:lang="zh-CN">要附加的费用描述。</para>
        /// </param>
        /// <param name="onShortfall">
        ///     <para xml:lang="en">An optional callback invoked after committing a payment with a remaining shortfall.</para>
        ///     <para xml:lang="zh-CN">在提交仍有剩余缺口的支付后调用的可选回调。</para>
        /// </param>
        /// <param name="spendAvailable">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to spend any available resource before recording the shortfall;
        ///         <see langword="false" /> to leave available resource untouched.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时先消耗当前可用资源再记录缺口；为 <see langword="false" /> 时不消耗已有资源。
        ///     </para>
        /// </param>
        /// <param name="resolveShortfall">
        ///     <para xml:lang="en">
        ///         An optional side-effect-free planner that covers part or all of the shortfall with a replacement
        ///         payment.
        ///     </para>
        ///     <para xml:lang="zh-CN">可选的无副作用替代支付规划器，用于以替代支付补足部分或全部缺口。</para>
        /// </param>
        /// <param name="duration">
        ///     <para xml:lang="en">How long the cost layer remains active.</para>
        ///     <para xml:lang="zh-CN">该费用层的生效时长。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This <see cref="SecondaryResourceCostSet" /> instance for fluent chaining.</para>
        ///     <para xml:lang="zh-CN">当前 <see cref="SecondaryResourceCostSet" /> 实例，便于链式调用。</para>
        /// </returns>
        public SecondaryResourceCostSet SetAllowingShortfall(
            string resourceId,
            SecondaryResourceCost cost,
            SecondaryResourceShortfallPaymentHandler? onShortfall = null,
            bool spendAvailable = true,
            SecondaryResourceShortfallResolver? resolveShortfall = null,
            SecondaryResourceCostDuration duration = SecondaryResourceCostDuration.Permanent)
        {
            return Set(
                resourceId,
                cost,
                duration,
                SecondaryResourceInsufficientPayment.AllowPlay(onShortfall, spendAvailable, resolveShortfall));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Sets a cost descriptor for a resource with the specified duration and insufficient-payment policy,
        ///         replacing any existing layer of the same duration.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为指定资源设置具有指定生效时长与资源不足支付策略的费用描述，并替换同一生效时长的已有费用层。
        ///     </para>
        /// </summary>
        /// <param name="resourceId">
        ///     <para xml:lang="en">The full registered resource ID.</para>
        ///     <para xml:lang="zh-CN">已注册资源的完整 ID。</para>
        /// </param>
        /// <param name="cost">
        ///     <para xml:lang="en">The cost descriptor to attach.</para>
        ///     <para xml:lang="zh-CN">要附加的费用描述。</para>
        /// </param>
        /// <param name="duration">
        ///     <para xml:lang="en">How long the cost layer remains active.</para>
        ///     <para xml:lang="zh-CN">该费用层的生效时长。</para>
        /// </param>
        /// <param name="insufficientPayment">
        ///     <para xml:lang="en">
        ///         The optional insufficient-payment policy for this layer, or <see langword="null" /> to fall back to
        ///         the resource definition's default policy.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         该费用层专用的可选资源不足支付策略；为 <see langword="null" /> 时回退至资源定义的默认策略。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">This <see cref="SecondaryResourceCostSet" /> instance for fluent chaining.</para>
        ///     <para xml:lang="zh-CN">当前 <see cref="SecondaryResourceCostSet" /> 实例，便于链式调用。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en"><paramref name="resourceId" /> is empty or whitespace.</para>
        ///     <para xml:lang="zh-CN"><paramref name="resourceId" /> 为空或仅包含空白字符。</para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="cost" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="cost" /> 为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <para xml:lang="en"><paramref name="cost" /> is an X cost with a non-positive multiplier.</para>
        ///     <para xml:lang="zh-CN"><paramref name="cost" /> 是倍率为非正数的 X 费用。</para>
        /// </exception>
        public SecondaryResourceCostSet Set(
            string resourceId,
            SecondaryResourceCost cost,
            SecondaryResourceCostDuration duration,
            SecondaryResourceInsufficientPayment? insufficientPayment)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(resourceId);
            ArgumentNullException.ThrowIfNull(cost);
            ValidateCost(cost);

            var layers = GetLayers(resourceId);
            layers.RemoveAll(layer => layer.Duration == duration);
            layers.Add(new(cost, duration, insufficientPayment));
            Changed?.Invoke();
            return this;
        }

        /// <summary>
        ///     <para xml:lang="en">Clears all cost layers attached for a resource.</para>
        ///     <para xml:lang="zh-CN">清除指定资源附加的所有费用层。</para>
        /// </summary>
        /// <param name="resourceId">
        ///     <para xml:lang="en">The full registered resource ID.</para>
        ///     <para xml:lang="zh-CN">已注册资源的完整 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if any cost layers were removed; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         如果移除了任意费用层，则返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool Clear(string resourceId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(resourceId);
            var removed = _costs.Remove(resourceId.Trim());
            if (removed)
                Changed?.Invoke();

            return removed;
        }

        /// <summary>
        ///     <para xml:lang="en">Clears all cost layers with the specified duration across every resource.</para>
        ///     <para xml:lang="zh-CN">清除所有资源中具有指定生效时长的费用层。</para>
        /// </summary>
        /// <param name="duration">
        ///     <para xml:lang="en">The duration of the cost layers to remove.</para>
        ///     <para xml:lang="zh-CN">要移除的费用层的生效时长。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if at least one cost layer was removed; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         如果至少移除了一个费用层，则返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool ClearDuration(SecondaryResourceCostDuration duration)
        {
            var changed = false;
            foreach (var resourceId in _costs.Keys.ToArray())
            {
                changed |= _costs[resourceId].RemoveAll(layer => layer.Duration == duration) > 0;
                if (_costs[resourceId].Count == 0)
                    _costs.Remove(resourceId);
            }

            if (changed)
                Changed?.Invoke();

            return changed;
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the currently active cost descriptor for a resource.</para>
        ///     <para xml:lang="zh-CN">获取指定资源当前生效的费用描述。</para>
        /// </summary>
        /// <param name="resourceId">
        ///     <para xml:lang="en">The full registered resource ID.</para>
        ///     <para xml:lang="zh-CN">已注册资源的完整 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The topmost attached <see cref="SecondaryResourceCost" />, or <see cref="SecondaryResourceCost.Free" />
        ///         when none is attached.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         最顶层附加的 <see cref="SecondaryResourceCost" />；未附加任何费用时返回 <see cref="SecondaryResourceCost.Free" />。
        ///     </para>
        /// </returns>
        public SecondaryResourceCost Get(string resourceId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(resourceId);
            if (!_costs.TryGetValue(resourceId.Trim(), out var layers) || layers.Count == 0)
                return SecondaryResourceCost.Free;

            return layers[^1].Cost;
        }

        /// <summary>
        ///     <para xml:lang="en">Returns a snapshot of the active payment-bearing costs in deterministic resource order.</para>
        ///     <para xml:lang="zh-CN">按确定的资源顺序返回当前需要支付的费用快照。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A case-insensitive read-only dictionary mapping resource IDs to their active material costs.
        ///     </para>
        ///     <para xml:lang="zh-CN">一个不区分大小写的只读字典，将资源 ID 映射到其当前需要支付的费用。</para>
        /// </returns>
        public IReadOnlyDictionary<string, SecondaryResourceCost> Snapshot()
        {
            return _costs
                .Select(pair => new KeyValuePair<string, SecondaryResourceCost>(pair.Key, pair.Value[^1].Cost))
                .Where(static pair => pair.Value.IsMaterial)
                .OrderBy(static pair => pair.Key, StringComparer.Ordinal)
                .ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.OrdinalIgnoreCase);
        }

        internal IReadOnlyList<SecondaryResourcePlayUse> SnapshotUses()
        {
            return
            [
                .. _costs
                    .Select(static pair =>
                    {
                        var layer = pair.Value[^1];
                        var permanentCost = pair.Value.LastOrDefault(static candidate =>
                            candidate.Duration == SecondaryResourceCostDuration.Permanent)?.Cost ?? layer.Cost;
                        return new SecondaryResourcePlayUse(
                            pair.Key,
                            pair.Key,
                            layer.Cost,
                            SecondaryResourceUseKind.RequiredCost)
                        {
                            Duration = layer.Duration,
                            BaseCost = permanentCost,
                            InsufficientPayment = layer.InsufficientPayment,
                        };
                    })
                    .Where(static use => use.IsMaterial)
                    .OrderBy(static use => use.Id, StringComparer.Ordinal),
            ];
        }

        internal SecondaryResourceCostSet Clone()
        {
            var clone = new SecondaryResourceCostSet();
            foreach (var (resourceId, layers) in _costs)
                clone._costs[resourceId] = [.. layers];

            return clone;
        }

        internal bool ResetPermanentLayersFrom(SecondaryResourceCostSet? canonicalCosts)
        {
            var changed = false;
            foreach (var resourceId in _costs.Keys.ToArray())
            {
                changed |= _costs[resourceId].RemoveAll(static layer =>
                    layer.Duration == SecondaryResourceCostDuration.Permanent) > 0;
                if (_costs[resourceId].Count == 0)
                    _costs.Remove(resourceId);
            }

            if (canonicalCosts != null)
                foreach (var (resourceId, canonicalLayers) in canonicalCosts._costs)
                {
                    var permanentLayers = canonicalLayers
                        .Where(static layer => layer.Duration == SecondaryResourceCostDuration.Permanent)
                        .ToArray();
                    if (permanentLayers.Length == 0)
                        continue;

                    if (_costs.TryGetValue(resourceId, out var layers))
                        layers.InsertRange(0, permanentLayers);
                    else
                        _costs[resourceId] = [.. permanentLayers];
                    changed = true;
                }

            if (changed)
                Changed?.Invoke();

            return changed;
        }

        private List<SecondaryResourceCostLayer> GetLayers(string resourceId)
        {
            var id = resourceId.Trim();
            if (_costs.TryGetValue(id, out var layers))
                return layers;

            layers = [];
            _costs[id] = layers;

            return layers;
        }

        private static void ValidateCost(SecondaryResourceCost cost)
        {
            if (cost is { CostsX: true, XMultiplier: <= 0 })
                throw new ArgumentOutOfRangeException(
                    nameof(cost),
                    "An X secondary-resource cost must have a positive multiplier.");
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides extension methods for accessing and managing secondary-resource costs attached to cards.
    ///     </para>
    ///     <para xml:lang="zh-CN">提供用于访问和管理卡牌附加次级资源费用的扩展方法。</para>
    /// </summary>
    public static partial class SecondaryResourceCardExtensions
    {
        private static readonly AttachedState<CardModel, SecondaryResourceCostSet> CostSets = new(() => new());

        /// <summary>
        ///     <para xml:lang="en">Gets or creates the secondary-resource cost set attached to <paramref name="card" />.</para>
        ///     <para xml:lang="zh-CN">获取或创建附加到 <paramref name="card" /> 的次级资源费用集合。</para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">The card whose attached cost set is requested.</para>
        ///     <para xml:lang="zh-CN">要获取附加费用集合的目标卡牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The <see cref="SecondaryResourceCostSet" /> attached to <paramref name="card" />.</para>
        ///     <para xml:lang="zh-CN">附加到 <paramref name="card" /> 的 <see cref="SecondaryResourceCostSet" />。</para>
        /// </returns>
        public static SecondaryResourceCostSet SecondaryCosts(this CardModel card)
        {
            ArgumentNullException.ThrowIfNull(card);
            return CostSets.GetOrCreate(card);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Attempts to retrieve the secondary-resource cost set attached to <paramref name="card" /> without
        ///         allocating a new one.
        ///     </para>
        ///     <para xml:lang="zh-CN">尝试获取已附加到 <paramref name="card" /> 的次级资源费用集合，且不会创建新集合。</para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">The card to inspect.</para>
        ///     <para xml:lang="zh-CN">要检查的卡牌。</para>
        /// </param>
        /// <param name="costs">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the attached cost set; otherwise,
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         此方法返回 <see langword="true" /> 时接收已附加的费用集合；否则为 <see langword="null" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if a cost set is attached; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">如果已附加费用集合，则返回 <see langword="true" />；否则返回 <see langword="false" />。</para>
        /// </returns>
        public static bool TryGetSecondaryCosts(this CardModel card, out SecondaryResourceCostSet costs)
        {
            ArgumentNullException.ThrowIfNull(card);
            return CostSets.TryGetValue(card, out costs!);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Clears secondary-resource costs and play uses that last until <paramref name="card" /> is next played.
        ///     </para>
        ///     <para xml:lang="zh-CN">清除持续至 <paramref name="card" /> 下一次打出的次级资源费用和出牌支付条款。</para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">The card whose until-played cost and use layers should be cleared.</para>
        ///     <para xml:lang="zh-CN">要清除直至打出费用层与支付条款层的卡牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if any cost or play-use layer was removed; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         如果移除了任意费用层或出牌支付条款层，则返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool ClearSecondaryCostsUntilPlayed(this CardModel card)
        {
            var changed = card.TryGetSecondaryCosts(out var costs) &&
                          costs.ClearDuration(SecondaryResourceCostDuration.UntilPlayed);
            return card.ClearSecondaryResourceUsesUntilPlayed() || changed;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Clears secondary-resource costs and play uses that last only for the current turn.
        ///     </para>
        ///     <para xml:lang="zh-CN">清除仅在当前回合生效的次级资源费用和出牌支付条款。</para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">The card whose current-turn cost and use layers should be cleared.</para>
        ///     <para xml:lang="zh-CN">要清除当前回合费用层与支付条款层的卡牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if any cost or play-use layer was removed; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         如果移除了任意费用层或出牌支付条款层，则返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool ClearSecondaryCostsThisTurn(this CardModel card)
        {
            var changed = card.TryGetSecondaryCosts(out var costs) &&
                          costs.ClearDuration(SecondaryResourceCostDuration.ThisTurn);
            return card.ClearSecondaryResourceUsesThisTurn() || changed;
        }

        internal static bool HasMaterialSecondaryCosts(this CardModel card)
        {
            return card.HasMaterialSecondaryResourceWork();
        }

        internal static bool CopySecondaryCostsTo(this CardModel source, CardModel destination)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(destination);

            if (!source.TryGetSecondaryCosts(out var costs) || !costs.HasLayers)
                return false;

            CostSets.Set(destination, costs.Clone());
            return true;
        }

        internal static void ResetSecondaryResourcesForDowngrade(this CardModel card)
        {
            ArgumentNullException.ThrowIfNull(card);
            var canonical = ModelDb.GetById<CardModel>(card.Id).ToMutable();
            canonical.ResetSecondaryCostsForDowngradeFrom(card);
            canonical.ResetSecondaryResourceUsesForDowngradeFrom(card);
        }

        // ReSharper disable once UnusedMethodReturnValue.Local
        private static bool ResetSecondaryCostsForDowngradeFrom(
            this CardModel canonical,
            CardModel card)
        {
            ArgumentNullException.ThrowIfNull(canonical);
            ArgumentNullException.ThrowIfNull(card);

            var hasCanonicalCosts = canonical.TryGetSecondaryCosts(out var canonicalCosts) &&
                                    canonicalCosts.HasPermanentLayers;
            // ReSharper disable once InvertIf
            if (!card.TryGetSecondaryCosts(out var costs))
            {
                if (!hasCanonicalCosts)
                    return false;

                costs = CostSets.Set(card, new());
            }

            return costs.ResetPermanentLayersFrom(hasCanonicalCosts ? canonicalCosts : null);
        }
    }

    internal static class SecondaryResourceCloneBridge
    {
        private static bool _initialized;

        public static void Initialize()
        {
            if (_initialized)
                return;

            ModelCloneRegistry.For(Const.ModId)
                .Register<CardModel>("secondary_resource_costs", CopySecondaryCosts);
            _initialized = true;
        }

        private static void CopySecondaryCosts(CardModel prototype, CardModel clone)
        {
            prototype.CopySecondaryCostsTo(clone);
            prototype.CopySecondaryResourceUsesTo(clone);
        }
    }

    internal sealed record SecondaryResourceCostLayer(
        SecondaryResourceCost Cost,
        SecondaryResourceCostDuration Duration,
        SecondaryResourceInsufficientPayment? InsufficientPayment = null);

    /// <summary>
    ///     <para xml:lang="en">Describes one resolved secondary-resource payment entry in a card-play plan.</para>
    ///     <para xml:lang="zh-CN">描述出牌计划中一项已解析的次级资源支付条目。</para>
    /// </summary>
    /// <param name="ResourceId">
    ///     <para xml:lang="en">The full registered ID of the secondary resource.</para>
    ///     <para xml:lang="zh-CN">已注册次级资源的完整 ID。</para>
    /// </param>
    /// <param name="Definition">
    ///     <para xml:lang="en">The registered definition of the secondary resource.</para>
    ///     <para xml:lang="zh-CN">已注册次级资源的定义。</para>
    /// </param>
    /// <param name="Cost">
    ///     <para xml:lang="en">
    ///         The resolved displayed fixed cost, or the per-stack cost for a repeatable extra spend.
    ///     </para>
    ///     <para xml:lang="zh-CN">解析后显示的固定费用；对于可重复额外支付，表示每层的费用。</para>
    /// </param>
    /// <param name="AmountAvailable">
    ///     <para xml:lang="en">
    ///         The resource amount available to this entry before spending, or zero in preview plans.
    ///     </para>
    ///     <para xml:lang="zh-CN">该条目消耗前可用的资源数量；预览计划中为零。</para>
    /// </param>
    /// <param name="AmountToSpend">
    ///     <para xml:lang="en">The resource amount planned to be spent when committing this entry.</para>
    ///     <para xml:lang="zh-CN">提交该条目时计划消耗的资源数量。</para>
    /// </param>
    /// <param name="Value">
    ///     <para xml:lang="en">
    ///         The resolved effective value exposed to card effects: the fixed cost, the multiplied X value, or the
    ///         number of extra stacks purchased.
    ///     </para>
    ///     <para xml:lang="zh-CN">提供给卡牌效果的解析有效值：固定费用、乘以倍率后的 X 值或购买的额外支付层数。</para>
    /// </param>
    /// <param name="CostsX">
    ///     <para xml:lang="en"><see langword="true" /> if this entry represents an X cost; otherwise, <see langword="false" />.</para>
    ///     <para xml:lang="zh-CN">若该条目表示 X 费用，则为 <see langword="true" />；否则为 <see langword="false" />。</para>
    /// </param>
    /// <param name="IsFree">
    ///     <para xml:lang="en">
    ///         <see langword="true" /> if free-play rules waive this entry's payment; otherwise,
    ///         <see langword="false" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">若免费出牌规则免除了该条目的支付，则为 <see langword="true" />；否则为 <see langword="false" />。</para>
    /// </param>
    public sealed record SecondaryResourcePaymentLine(
        string ResourceId,
        SecondaryResourceDefinition Definition,
        int Cost,
        int AmountAvailable,
        int AmountToSpend,
        int Value,
        bool CostsX,
        bool IsFree)
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets whether the entry is a preview, is free, or has enough available resource to cover
        ///         <see cref="Cost" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取该条目是否为预览、免费，或拥有足够的可用资源以支付 <see cref="Cost" />。</para>
        /// </summary>
        public bool IsAffordable => IsPreview || IsFree || AmountAvailable >= Cost;

        /// <summary>
        ///     <para xml:lang="en">Gets the unpaid shortfall remaining after planned replacement payments are applied.</para>
        ///     <para xml:lang="zh-CN">获取应用规划的替代支付后仍剩余的费用缺口。</para>
        /// </summary>
        public int Shortfall { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Gets the unpaid shortfall before any replacement payment is applied.</para>
        ///     <para xml:lang="zh-CN">获取应用任何替代支付前的原始费用缺口。</para>
        /// </summary>
        public int OriginalShortfall { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Gets the portion of <see cref="OriginalShortfall" /> covered by replacement payments.</para>
        ///     <para xml:lang="zh-CN">获取替代支付在 <see cref="OriginalShortfall" /> 中补足的数量。</para>
        /// </summary>
        public int CoveredShortfall { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Gets the insufficient-payment policy selected for this entry.</para>
        ///     <para xml:lang="zh-CN">获取为该条目选定的资源不足支付策略。</para>
        /// </summary>
        public SecondaryResourceInsufficientPayment InsufficientPayment { get; init; } =
            SecondaryResourceInsufficientPayment.BlockPlay;

        /// <summary>
        ///     <para xml:lang="en">Gets whether secondary-resource spend hooks permit this entry's planned spend.</para>
        ///     <para xml:lang="zh-CN">获取次级资源支付钩子是否允许该条目的计划消耗。</para>
        /// </summary>
        public bool SpendAllowed { get; init; } = true;

        /// <summary>
        ///     <para xml:lang="en">Gets whether this entry can execute its planned resource spend.</para>
        ///     <para xml:lang="zh-CN">获取该条目是否可以执行其计划的资源消耗。</para>
        /// </summary>
        public bool CanSpend => IsPreview || IsFree || AmountToSpend <= 0 || SpendAllowed;

        /// <summary>
        ///     <para xml:lang="en">Gets whether this entry cannot prevent the card from being played on its own.</para>
        ///     <para xml:lang="zh-CN">获取该条目是否不会单独阻止卡牌打出。</para>
        /// </summary>
        public bool IsOptional => !BlocksPlay;

        /// <summary>
        ///     <para xml:lang="en">Gets whether this entry represents a repeatable extra payment.</para>
        ///     <para xml:lang="zh-CN">获取该条目是否为可重复的额外支付。</para>
        /// </summary>
        public bool IsExtraSpend => Kind == SecondaryResourceUseKind.ExtraSpend;

        /// <summary>
        ///     <para xml:lang="en">Gets whether this entry permits the card play to proceed.</para>
        ///     <para xml:lang="zh-CN">获取该条目是否允许继续打出卡牌。</para>
        /// </summary>
        public bool CanPlay => !BlocksPlay || ((IsAffordable || IsShortfallPlayable || IsShortfallCovered) && CanSpend);

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets whether this required entry has a resource shortfall that its policy permits.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取该必需条目是否存在其支付策略所允许的资源缺口。</para>
        /// </summary>
        public bool IsShortfallPlayable =>
            BlocksPlay &&
            Activated &&
            Shortfall > 0 &&
            InsufficientPayment.AllowsPlay;

        /// <summary>
        ///     <para xml:lang="en">Gets whether planned replacement payments cover the entire <see cref="OriginalShortfall" />.</para>
        ///     <para xml:lang="zh-CN">获取规划的替代支付是否已补足全部 <see cref="OriginalShortfall" />。</para>
        /// </summary>
        public bool IsShortfallCovered =>
            BlocksPlay &&
            Activated &&
            OriginalShortfall > 0 &&
            CoveredShortfall >= OriginalShortfall;

        /// <summary>
        ///     <para xml:lang="en">Gets the replacement-payment plan selected for this entry.</para>
        ///     <para xml:lang="zh-CN">获取为该条目选定的替代支付方案。</para>
        /// </summary>
        public SecondaryResourceShortfallResolution ShortfallResolution { get; init; } =
            SecondaryResourceShortfallResolution.None;

        /// <summary>
        ///     <para xml:lang="en">Gets the number of complete repeatable extra-payment units purchased by this entry.</para>
        ///     <para xml:lang="zh-CN">获取该条目购买的完整可重复额外支付单位数。</para>
        /// </summary>
        public int ExtraStacks { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Gets the total resource amount spent on repeatable extra payments.</para>
        ///     <para xml:lang="zh-CN">获取用于可重复额外支付的资源总量。</para>
        /// </summary>
        public int ExtraAmountToSpend { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Gets the stable payment-use identifier represented by this entry.</para>
        ///     <para xml:lang="zh-CN">获取该条目所表示的稳定支付条款标识符。</para>
        /// </summary>
        public string UseId { get; init; } = ResourceId;

        /// <summary>
        ///     <para xml:lang="en">Gets the payment role of this entry.</para>
        ///     <para xml:lang="zh-CN">获取该条目的支付用途。</para>
        /// </summary>
        public SecondaryResourceUseKind Kind { get; init; } = SecondaryResourceUseKind.RequiredCost;

        /// <summary>
        ///     <para xml:lang="en">Gets whether failure to pay this entry can prevent the card from being played.</para>
        ///     <para xml:lang="zh-CN">获取该条目无法支付时是否可能阻止卡牌打出。</para>
        /// </summary>
        public bool BlocksPlay { get; init; } = true;

        /// <summary>
        ///     <para xml:lang="en">Gets whether this entry is active in the current card-play plan.</para>
        ///     <para xml:lang="zh-CN">获取该条目是否已在当前出牌计划中激活。</para>
        /// </summary>
        public bool Activated { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets whether this entry was resolved without an owning player or combat state for display only.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取该条目是否在没有所属玩家或战斗状态的情况下解析，仅供显示使用。</para>
        /// </summary>
        public bool IsPreview { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Gets the baseline fixed cost used for display-color comparison.</para>
        ///     <para xml:lang="zh-CN">获取用于显示颜色对比的基础固定费用。</para>
        /// </summary>
        public int BaseCost { get; init; } = Cost;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the fixed cost before the upgrade currently being previewed, or <see langword="null" /> when no
        ///         upgrade preview baseline is available.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取当前预览升级生效前的固定费用；若无升级预览基准值，则为 <see langword="null" />。
        ///     </para>
        /// </summary>
        public int? UpgradePreviewBaseCost { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets whether a temporary layer, cost modifier, or free-play state affects this entry's displayed fixed
        ///         cost.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取临时费用层、费用修正或免费出牌状态是否影响了该条目显示的固定费用。</para>
        /// </summary>
        public bool HasRuntimeCostModifier { get; init; }
    }

    /// <summary>
    ///     <para xml:lang="en">Describes the resolved secondary-resource payment plan for one card play.</para>
    ///     <para xml:lang="zh-CN">描述一次出牌所采用的已解析次级资源支付计划。</para>
    /// </summary>
    /// <param name="Card">
    ///     <para xml:lang="en">The card for which the payment plan was resolved.</para>
    ///     <para xml:lang="zh-CN">为其解析支付计划的卡牌。</para>
    /// </param>
    /// <param name="Player">
    ///     <para xml:lang="en">
    ///         The owning player, or <see langword="null" /> when resolved as a display-only preview without an owner.
    ///     </para>
    ///     <para xml:lang="zh-CN">卡牌所属玩家；在无所属玩家的情况下解析为仅供显示的预览计划时为 <see langword="null" />。</para>
    /// </param>
    /// <param name="IsFree">
    ///     <para xml:lang="en">
    ///         <see langword="true" /> if free-play rules applied while resolving the plan; otherwise,
    ///         <see langword="false" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">若解析该计划时适用了免费出牌规则，则为 <see langword="true" />；否则为 <see langword="false" />。</para>
    /// </param>
    /// <param name="Lines">
    ///     <para xml:lang="en">The ordered list of resolved secondary-resource payment entries.</para>
    ///     <para xml:lang="zh-CN">按顺序排列的已解析次级资源支付条目列表。</para>
    /// </param>
    public sealed record SecondaryResourcePaymentPlan(
        CardModel Card,
        Player? Player,
        bool IsFree,
        IReadOnlyList<SecondaryResourcePaymentLine> Lines)
    {
        /// <summary>
        ///     <para xml:lang="en">Gets whether every payment entry in <see cref="Lines" /> permits the card to be played.</para>
        ///     <para xml:lang="zh-CN">获取 <see cref="Lines" /> 中的每项支付条目是否都允许打出卡牌。</para>
        /// </summary>
        public bool IsAffordable => Lines.All(static line => line.CanPlay);

        /// <summary>
        ///     <para xml:lang="en">Gets whether the plan contains at least one payment entry.</para>
        ///     <para xml:lang="zh-CN">获取该计划是否至少包含一项支付条目。</para>
        /// </summary>
        public bool HasLines => Lines.Count > 0;

        /// <summary>
        ///     <para xml:lang="en">Gets whether the plan was resolved without an owning player and cannot be committed.</para>
        ///     <para xml:lang="zh-CN">获取该计划是否在没有所属玩家的情况下解析，因而无法提交。</para>
        /// </summary>
        public bool IsPreview => Player == null;

        /// <summary>
        ///     <para xml:lang="en">Creates a payment plan with no secondary-resource entries.</para>
        ///     <para xml:lang="zh-CN">创建一项不包含次级资源支付条目的计划。</para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">The card associated with the empty payment plan.</para>
        ///     <para xml:lang="zh-CN">与空支付计划关联的卡牌。</para>
        /// </param>
        /// <param name="player">
        ///     <para xml:lang="en">The owning player, or <see langword="null" /> for a preview plan.</para>
        ///     <para xml:lang="zh-CN">所属玩家；预览计划中为 <see langword="null" />。</para>
        /// </param>
        /// <param name="isFree">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to mark the empty plan as free-play; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时将空计划标记为免费出牌；否则为 <see langword="false" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An empty <see cref="SecondaryResourcePaymentPlan" />.</para>
        ///     <para xml:lang="zh-CN">空的 <see cref="SecondaryResourcePaymentPlan" />。</para>
        /// </returns>
        public static SecondaryResourcePaymentPlan Empty(CardModel card, Player? player, bool isFree = false)
        {
            return new(card, player, isFree, []);
        }
    }

    internal readonly record struct SecondaryResourcePaymentFreeMode(
        bool FixedCostsFree,
        bool XCostsFree)
    {
        public static SecondaryResourcePaymentFreeMode None { get; } = new(false, false);
        public static SecondaryResourcePaymentFreeMode AllCosts { get; } = new(true, true);
        public static SecondaryResourcePaymentFreeMode AutoPlayCapture { get; } = new(true, false);

        public bool IsFree => FixedCostsFree || XCostsFree;

        public static SecondaryResourcePaymentFreeMode FromCardCostScope(FreePlayCardCostScope scope)
        {
            return new(scope.FixedSecondaryCostsFree, scope.XSecondaryCostsFree);
        }

        public bool AppliesTo(SecondaryResourceCost cost)
        {
            return cost.CostsX ? XCostsFree : FixedCostsFree;
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Builds and commits secondary-resource payment plans for card plays.</para>
    ///     <para xml:lang="zh-CN">构建并提交出牌所需的次级资源支付计划。</para>
    /// </summary>
    public static class SecondaryResourcePaymentResolver
    {
        /// <summary>
        ///     <para xml:lang="en">Resolves the secondary-resource payment plan for <paramref name="card" />.</para>
        ///     <para xml:lang="zh-CN">解析 <paramref name="card" /> 的次级资源支付计划。</para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">The card whose secondary-resource costs and play uses are resolved.</para>
        ///     <para xml:lang="zh-CN">要解析次级资源费用和出牌支付条款的卡牌。</para>
        /// </param>
        /// <param name="isFree">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to resolve all secondary-resource costs as free; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时将所有次级资源费用按免费解析；否则为 <see langword="false" />。
        ///     </para>
        /// </param>
        /// <param name="source">
        ///     <para xml:lang="en">The optional model responsible for initiating the card play.</para>
        ///     <para xml:lang="zh-CN">发起此次出牌的可选模型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The resolved <see cref="SecondaryResourcePaymentPlan" />.</para>
        ///     <para xml:lang="zh-CN">解析得到的 <see cref="SecondaryResourcePaymentPlan" />。</para>
        /// </returns>
        public static SecondaryResourcePaymentPlan Plan(
            CardModel card,
            bool isFree = false,
            AbstractModel? source = null)
        {
            return Plan(
                card,
                isFree ? SecondaryResourcePaymentFreeMode.AllCosts : SecondaryResourcePaymentFreeMode.None,
                source);
        }

        internal static SecondaryResourcePaymentPlan Plan(
            CardModel card,
            SecondaryResourcePaymentFreeMode freeMode,
            AbstractModel? source = null)
        {
            ArgumentNullException.ThrowIfNull(card);
            return Plan(card, card.CombatState, freeMode, source);
        }

        internal static SecondaryResourcePaymentPlan PlanForCombat(
            CardModel card,
            CombatStateLike combatState,
            SecondaryResourcePaymentFreeMode freeMode,
            AbstractModel? source = null)
        {
            ArgumentNullException.ThrowIfNull(card);
            ArgumentNullException.ThrowIfNull(combatState);
            return Plan(card, combatState, freeMode, source);
        }

        private static SecondaryResourcePaymentPlan Plan(
            CardModel card,
            CombatStateLike? combatState,
            SecondaryResourcePaymentFreeMode freeMode,
            AbstractModel? source)
        {
            ArgumentNullException.ThrowIfNull(card);

            var player = TryGetOwner(card);
            if (!ModSecondaryResourceRegistry.HasAny)
                return SecondaryResourcePaymentPlan.Empty(card, player, freeMode.IsFree);

            var uses = SnapshotUses(card);
            if (uses.Count == 0)
                return SecondaryResourcePaymentPlan.Empty(card, player, freeMode.IsFree);

            if (player == null || combatState == null)
                return PlanPreview(card, uses, freeMode);

            var lines = new List<SecondaryResourcePaymentLine>();
            var remainingByResource = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var use in uses)
            {
                if (!ModSecondaryResourceRegistry.TryGet(use.ResourceId, out var definition))
                    continue;

                if (!remainingByResource.TryGetValue(definition.Id, out var available))
                {
                    available = SecondaryResourceCmd.Get(player, definition.Id);
                    remainingByResource[definition.Id] = available;
                }

                var line = ResolveLine(combatState, player, card, definition, use, available, freeMode, source);
                lines.Add(line);
                remainingByResource[definition.Id] = Math.Max(0, available - line.AmountToSpend);
            }

            return new(card, player, freeMode.IsFree, lines);
        }

        private static Player? TryGetOwner(CardModel card)
        {
            return card.IsCanonical ? null : card.Owner;
        }

        /// <summary>
        ///     <para xml:lang="en">Determines whether every secondary-resource payment permits <paramref name="card" /> to be played.</para>
        ///     <para xml:lang="zh-CN">判断每项次级资源支付是否都允许打出 <paramref name="card" />。</para>
        /// </summary>
        /// <param name="card">
        ///     <para xml:lang="en">The card to check.</para>
        ///     <para xml:lang="zh-CN">要检查的卡牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if all secondary-resource payment entries allow play; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         如果所有次级资源支付条目都允许出牌，则返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool CanPay(CardModel card)
        {
            return Plan(card).IsAffordable;
        }

        /// <summary>
        ///     <para xml:lang="en">Commits a still-valid resolved payment plan, queues its pending play ledger, and executes any shortfall handlers.</para>
        ///     <para xml:lang="zh-CN">提交一项仍然有效的已解析支付计划，将待绑定的出牌支付记录加入队列，并执行所需的缺口处理回调。</para>
        /// </summary>
        /// <param name="plan">
        ///     <para xml:lang="en">The resolved payment plan to commit.</para>
        ///     <para xml:lang="zh-CN">要提交的已解析支付计划。</para>
        /// </param>
        /// <param name="source">
        ///     <para xml:lang="en">The optional model recorded as the payment source; defaults to the card when <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">记录为支付来源的可选模型；为 <see langword="null" /> 时默认使用该卡牌。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task that resolves to the committed <see cref="SecondaryResourcePlayLedger" />.</para>
        ///     <para xml:lang="zh-CN">解析为已提交 <see cref="SecondaryResourcePlayLedger" /> 的异步任务。</para>
        /// </returns>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         <paramref name="plan" /> contains duplicate use IDs, includes an unplayable entry, lacks an owning
        ///         player while having entries, or no longer has enough resource to complete payment.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="plan" /> 包含重复的支付条款 ID、存在不可打出的条目、在包含条目时缺少所属玩家，或剩余资源已不足以完成支付。
        ///     </para>
        /// </exception>
        public static async Task<SecondaryResourcePlayLedger> Commit(
            SecondaryResourcePaymentPlan plan,
            AbstractModel? source = null)
        {
            ArgumentNullException.ThrowIfNull(plan);
            ValidateCommitPlan(plan);

            if (plan.Player == null)
            {
                if (plan.HasLines)
                    throw new InvalidOperationException(
                        $"Cannot commit secondary resource payments for {plan.Card.Id.Entry} without a player owner.");

                var empty = SecondaryResourcePlayLedger.Empty(plan.Card, null, plan.IsFree);
                SecondaryResourcePlayLedgerRuntime.SetPending(plan.Card, empty);
                return empty;
            }

            var builder = new SecondaryResourcePlayLedgerBuilder(plan.Card, plan.Player, plan.IsFree);
            foreach (var line in plan.Lines)
            {
                if (line is { IsFree: false, AmountToSpend: > 0 })
                {
                    var spent = await SecondaryResourceCmd.SpendResolvedCardPayment(
                        plan.Player,
                        line.ResourceId,
                        line.AmountToSpend,
                        plan.Card,
                        source ?? plan.Card);
                    if (!spent)
                        throw new InvalidOperationException(
                            $"Secondary resource payment failed for {line.ResourceId} on {plan.Card.Id.Entry}.");
                }

                builder.Add(line);
            }

            var ledger = builder.Build();
            SecondaryResourcePlayLedgerRuntime.SetPending(plan.Card, ledger);
            try
            {
                await RunShortfallPayments(plan, ledger, source ?? plan.Card);
                return ledger;
            }
            catch
            {
                SecondaryResourcePlayLedgerRuntime.TryRemovePending(plan.Card, ledger);
                throw;
            }
        }

        private static void ValidateCommitPlan(SecondaryResourcePaymentPlan plan)
        {
            var duplicateUse = plan.Lines
                .GroupBy(static line => line.UseId, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault(static group => group.Count() > 1);
            if (duplicateUse != null)
                throw new InvalidOperationException(
                    $"Secondary resource payment plan for {plan.Card.Id.Entry} contains duplicate use id '{duplicateUse.Key}'.");

            var unplayableLine = plan.Lines.FirstOrDefault(static line => !line.CanPlay);
            if (unplayableLine != null)
                throw new InvalidOperationException(
                    $"Cannot commit unplayable secondary resource payment for {unplayableLine.ResourceId} on {plan.Card.Id.Entry}.");

            if (plan.Player == null)
                return;

            foreach (var group in plan.Lines
                         .Where(static line => line is { IsFree: false, AmountToSpend: > 0 })
                         .GroupBy(static line => line.ResourceId, StringComparer.OrdinalIgnoreCase))
            {
                var required = group.Aggregate(0L, static (sum, line) => sum + line.AmountToSpend);
                if (required > SecondaryResourceCmd.Get(plan.Player, group.Key))
                    throw new InvalidOperationException(
                        $"Secondary resource payment plan for {plan.Card.Id.Entry} no longer has enough '{group.Key}'.");
            }
        }

        private static async Task RunShortfallPayments(
            SecondaryResourcePaymentPlan plan,
            SecondaryResourcePlayLedger ledger,
            AbstractModel? source)
        {
            if (plan.Player?.Creature?.CombatState == null)
                return;

            var combatState = plan.Player.Creature.CombatState;
            foreach (var line in plan.Lines)
            {
                if (line is not { Activated: true, OriginalShortfall: > 0, IsFree: false } ||
                    !line.InsufficientPayment.AllowsPlay)
                    continue;

                var context = new SecondaryResourceShortfallContext(
                    combatState,
                    plan.Player,
                    line.Definition,
                    plan.Card,
                    line.UseId,
                    line.Kind,
                    line.Cost,
                    line.AmountAvailable,
                    line.AmountToSpend,
                    line.OriginalShortfall,
                    line.CoveredShortfall,
                    line.Shortfall,
                    source,
                    ledger);

                if (line.CoveredShortfall > 0)
                    await line.ShortfallResolution.Commit(context);

                if (line.Shortfall <= 0)
                    continue;

                await line.InsufficientPayment.InvokeShortfall(context);
                await SecondaryResourceHook.AfterShortfallPayment(context);
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Creates and queues a pending free-play ledger without modifying any resource amounts.</para>
        ///     <para xml:lang="zh-CN">创建并将一份待绑定的免费出牌支付记录加入队列，且不改变任何资源数量。</para>
        /// </summary>
        /// <param name="plan">
        ///     <para xml:lang="en">The payment plan whose entries are recorded as free.</para>
        ///     <para xml:lang="zh-CN">要以免费方式记录其条目的支付计划。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The queued free-play <see cref="SecondaryResourcePlayLedger" />.</para>
        ///     <para xml:lang="zh-CN">已加入队列的免费出牌 <see cref="SecondaryResourcePlayLedger" />。</para>
        /// </returns>
        public static SecondaryResourcePlayLedger CommitFree(SecondaryResourcePaymentPlan plan)
        {
            ArgumentNullException.ThrowIfNull(plan);

            var builder = new SecondaryResourcePlayLedgerBuilder(plan.Card, plan.Player, true);
            foreach (var line in plan.Lines)
            {
                var freeLine = line.Kind == SecondaryResourceUseKind.OptionalSpend
                    ? line with
                    {
                        IsFree = true,
                        AmountToSpend = 0,
                        Value = 0,
                        Activated = true,
                        OriginalShortfall = 0,
                        CoveredShortfall = 0,
                        Shortfall = 0,
                        ShortfallResolution = SecondaryResourceShortfallResolution.None,
                        ExtraAmountToSpend = 0,
                        ExtraStacks = 0,
                    }
                    : line with
                    {
                        IsFree = true,
                        AmountToSpend = 0,
                        Activated = true,
                        OriginalShortfall = 0,
                        CoveredShortfall = 0,
                        Shortfall = 0,
                        ShortfallResolution = SecondaryResourceShortfallResolution.None,
                        ExtraAmountToSpend = 0,
                        ExtraStacks = 0,
                    };
                builder.Add(freeLine);
            }

            var ledger = builder.Build();
            SecondaryResourcePlayLedgerRuntime.SetPending(plan.Card, ledger);
            return ledger;
        }

        internal static SecondaryResourcePlayLedger CommitAutoPlayCapture(SecondaryResourcePaymentPlan plan)
        {
            ArgumentNullException.ThrowIfNull(plan);

            var builder = new SecondaryResourcePlayLedgerBuilder(plan.Card, plan.Player, true);
            foreach (var line in plan.Lines)
            {
                var capturedLine = line with
                {
                    IsFree = true,
                    AmountToSpend = 0,
                    Value = line is { CostsX: false, Kind: SecondaryResourceUseKind.OptionalSpend }
                        ? 0
                        : line.Value,
                    OriginalShortfall = 0,
                    CoveredShortfall = 0,
                    Shortfall = 0,
                    ShortfallResolution = SecondaryResourceShortfallResolution.None,
                    ExtraAmountToSpend = 0,
                    ExtraStacks = 0,
                };
                builder.Add(capturedLine);
            }

            var ledger = builder.Build();
            SecondaryResourcePlayLedgerRuntime.SetPending(plan.Card, ledger);
            return ledger;
        }

        private static IReadOnlyList<SecondaryResourcePlayUse> SnapshotUses(CardModel card)
        {
            var uses = new List<SecondaryResourcePlayUse>();
            if (card.TryGetSecondaryCosts(out var costs))
                uses.AddRange(costs.SnapshotUses());

            if (card.TryGetSecondaryResourceUses(out var playUses))
                uses.AddRange(playUses.Snapshot());

            uses.AddRange(GetCapabilityUses(card));

            var result = uses
                .Where(static use => use.IsMaterial)
                .OrderBy(static use => use.Kind switch
                {
                    SecondaryResourceUseKind.RequiredCost => 0,
                    SecondaryResourceUseKind.ExtraSpend => 1,
                    _ => 2,
                })
                .ThenBy(static use => use.Id, StringComparer.Ordinal)
                .ToArray();

            var duplicateUse = result
                .GroupBy(static use => use.Id, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault(static group => group.Count() > 1);
            if (duplicateUse != null)
                throw new InvalidOperationException(
                    $"Card {card.Id.Entry} has duplicate secondary-resource use id '{duplicateUse.Key}'.");

            return result;
        }

        internal static IReadOnlyList<SecondaryResourcePlayUse> SnapshotUsesForUpgradePreview(CardModel card)
        {
            ArgumentNullException.ThrowIfNull(card);
            return SnapshotUses(card);
        }

        private static SecondaryResourcePaymentPlan PlanPreview(
            CardModel card,
            IReadOnlyList<SecondaryResourcePlayUse> uses,
            SecondaryResourcePaymentFreeMode freeMode)
        {
            var lines = new List<SecondaryResourcePaymentLine>();
            foreach (var use in uses)
            {
                if (!ModSecondaryResourceRegistry.TryGet(use.ResourceId, out var definition))
                    continue;

                lines.Add(ResolvePreviewLine(card, definition, use, freeMode));
            }

            return new(card, null, freeMode.IsFree, lines);
        }

        private static SecondaryResourcePaymentLine ResolvePreviewLine(
            CardModel card,
            SecondaryResourceDefinition definition,
            SecondaryResourcePlayUse use,
            SecondaryResourcePaymentFreeMode freeMode)
        {
            var cost = use.Cost;
            var isFree = freeMode.AppliesTo(cost);
            var localCost = ModifyLocalCost(card, definition, use, cost.Amount);
            var baseCost = Math.Max(0, use.BaseCost.Amount);
            var upgradePreviewBaseCost = SecondaryResourceUpgradePreviewCosts.GetBaseCost(card, use);
            var fixedCost = SecondaryResourceAmountMath.CeilingAndClamp(localCost, 0, int.MaxValue);
            var displayCost = isFree ? 0 : fixedCost;
            var insufficientPayment = use.InsufficientPayment ?? definition.DefaultInsufficientPayment;
            var hasRuntimeCostModifier = use.Duration != SecondaryResourceCostDuration.Permanent ||
                                         localCost != cost.Amount ||
                                         isFree;
            if (!cost.CostsX)
                return new(definition.Id, definition, displayCost, 0, isFree ? 0 : fixedCost, fixedCost, false, isFree)
                {
                    UseId = use.Id,
                    Kind = use.Kind,
                    BlocksPlay = use.Kind == SecondaryResourceUseKind.RequiredCost,
                    Activated = use.Kind == SecondaryResourceUseKind.RequiredCost || isFree,
                    IsPreview = true,
                    BaseCost = baseCost,
                    UpgradePreviewBaseCost = upgradePreviewBaseCost,
                    HasRuntimeCostModifier = hasRuntimeCostModifier,
                    InsufficientPayment = insufficientPayment,
                };

            return new(definition.Id, definition, fixedCost, 0, 0, 0, true, isFree)
            {
                UseId = use.Id,
                Kind = use.Kind,
                BlocksPlay = use.Kind == SecondaryResourceUseKind.RequiredCost,
                Activated = isFree,
                IsPreview = true,
                BaseCost = baseCost,
                UpgradePreviewBaseCost = upgradePreviewBaseCost,
                HasRuntimeCostModifier = hasRuntimeCostModifier,
                InsufficientPayment = insufficientPayment,
            };
        }

        private static SecondaryResourcePaymentLine ResolveLine(
            CombatStateLike combatState,
            Player player,
            CardModel card,
            SecondaryResourceDefinition definition,
            SecondaryResourcePlayUse use,
            int available,
            SecondaryResourcePaymentFreeMode freeMode,
            AbstractModel? source)
        {
            var cost = use.Cost;
            var isFree = freeMode.AppliesTo(cost);
            var localCost = ModifyLocalCost(card, definition, use, cost.Amount);
            var baseCost = Math.Max(0, use.BaseCost.Amount);
            var upgradePreviewBaseCost = SecondaryResourceUpgradePreviewCosts.GetBaseCost(card, use);
            var modifiedCost = SecondaryResourceHook.ModifyCost(
                new(combatState, player, card, definition, localCost),
                localCost);
            var fixedCost = SecondaryResourceAmountMath.CeilingAndClamp(modifiedCost, 0, int.MaxValue);
            var displayCost = isFree ? 0 : fixedCost;
            var hasRuntimeCostModifier = use.Duration != SecondaryResourceCostDuration.Permanent ||
                                         localCost != cost.Amount ||
                                         modifiedCost != localCost ||
                                         isFree;
            var isRequired = use.Kind == SecondaryResourceUseKind.RequiredCost;
            var baseInsufficientPayment = use.InsufficientPayment ?? definition.DefaultInsufficientPayment;

            if (!cost.CostsX)
            {
                var availableToSpend = Math.Max(0, available);
                if (use.Kind == SecondaryResourceUseKind.ExtraSpend)
                    return ResolveExtraSpendLine(
                        combatState,
                        player,
                        card,
                        definition,
                        use,
                        available,
                        availableToSpend,
                        fixedCost,
                        displayCost,
                        baseCost,
                        upgradePreviewBaseCost,
                        isFree,
                        source);

                var originalShortfall = isFree ? 0 : Math.Max(0, fixedCost - availableToSpend);
                var initialAmountToSpend = ResolveAmountToSpend(
                    isRequired,
                    true,
                    isFree,
                    fixedCost,
                    availableToSpend,
                    baseInsufficientPayment);
                var insufficientPayment = ResolveInsufficientPayment(
                    combatState,
                    player,
                    card,
                    definition,
                    use,
                    fixedCost,
                    available,
                    initialAmountToSpend,
                    originalShortfall,
                    source,
                    baseInsufficientPayment);
                var shortfallResolution = SecondaryResourceShortfallResolution.None;
                if (isRequired && originalShortfall > 0 && insufficientPayment.AllowsPlay)
                {
                    var shortfallContext = new SecondaryResourceShortfallResolutionContext(
                        combatState,
                        player,
                        definition,
                        card,
                        use.Id,
                        use.Kind,
                        fixedCost,
                        available,
                        ResolveAmountToSpend(true, true, isFree, fixedCost, availableToSpend, insufficientPayment),
                        originalShortfall,
                        source ?? card);
                    shortfallResolution = insufficientPayment.Resolve(shortfallContext);
                    shortfallResolution = SecondaryResourceHook.ResolveShortfall(
                        shortfallContext,
                        shortfallResolution);
                }

                var coveredShortfall = Math.Min(originalShortfall, Math.Max(0, shortfallResolution.CoveredAmount));
                var shortfall = originalShortfall - coveredShortfall;
                var shortfallAllowed = isRequired &&
                                       originalShortfall > 0 &&
                                       insufficientPayment.AllowsPlay &&
                                       (shortfall > 0 || coveredShortfall >= originalShortfall);
                var activated = isFree || availableToSpend >= fixedCost || shortfallAllowed;
                var amountToSpend = ResolveAmountToSpend(
                    isRequired,
                    activated,
                    isFree,
                    fixedCost,
                    availableToSpend,
                    insufficientPayment);
                var spendAllowed = CanSpend(combatState, player, card, definition, amountToSpend, source);
                if (!isRequired && !spendAllowed)
                {
                    activated = false;
                    amountToSpend = 0;
                }

                if (!activated)
                {
                    originalShortfall = 0;
                    coveredShortfall = 0;
                    shortfall = 0;
                    shortfallResolution = SecondaryResourceShortfallResolution.None;
                }

                var value = !isRequired && !activated ? 0 : fixedCost;
                return new(definition.Id, definition, displayCost, available, amountToSpend, value, false, isFree)
                {
                    UseId = use.Id,
                    Kind = use.Kind,
                    BlocksPlay = isRequired,
                    Activated = activated,
                    SpendAllowed = spendAllowed,
                    BaseCost = baseCost,
                    UpgradePreviewBaseCost = upgradePreviewBaseCost,
                    HasRuntimeCostModifier = hasRuntimeCostModifier,
                    OriginalShortfall = originalShortfall,
                    CoveredShortfall = coveredShortfall,
                    Shortfall = shortfall,
                    InsufficientPayment = insufficientPayment,
                    ShortfallResolution = shortfallResolution,
                };
            }

            var xBase = Math.Max(0, available);
            var nativeXValue = Hook.ModifyXValue(combatState, card, xBase);
            var xValue = SecondaryResourceHook.ModifyXValue(
                new(combatState, player, card, definition, xBase),
                nativeXValue);
            if (cost.XMultiplier <= 0)
                throw new InvalidOperationException(
                    $"Secondary-resource X cost '{use.Id}' on {card.Id.Entry} must have a positive multiplier.");

            xValue = SecondaryResourceAmountMath.MultiplyNonNegativeSaturating(xValue, cost.XMultiplier);
            var xActivated = isRequired || isFree || available > 0;
            var amountToSpendForX = isFree || !xActivated ? 0 : xBase;
            var xSpendAllowed = CanSpend(combatState, player, card, definition, amountToSpendForX, source);
            // ReSharper disable once InvertIf
            if (!isRequired && !xSpendAllowed)
            {
                xActivated = false;
                amountToSpendForX = 0;
            }

            var effectiveXValue = isFree && !isRequired ? 0 : xValue;
            return new(
                definition.Id,
                definition,
                fixedCost,
                available,
                amountToSpendForX,
                xActivated ? effectiveXValue : 0,
                true,
                isFree)
            {
                UseId = use.Id,
                Kind = use.Kind,
                BlocksPlay = isRequired,
                Activated = xActivated,
                SpendAllowed = xSpendAllowed,
                BaseCost = baseCost,
                UpgradePreviewBaseCost = upgradePreviewBaseCost,
                HasRuntimeCostModifier = hasRuntimeCostModifier,
                InsufficientPayment = baseInsufficientPayment,
            };
        }

        private static SecondaryResourcePaymentLine ResolveExtraSpendLine(
            CombatStateLike combatState,
            Player player,
            CardModel card,
            SecondaryResourceDefinition definition,
            SecondaryResourcePlayUse use,
            int available,
            int availableToSpend,
            int perStackAmount,
            int displayCost,
            int baseCost,
            int? upgradePreviewBaseCost,
            bool isFree,
            AbstractModel? source)
        {
            var maxStacks = use.MaxExtraStacks ?? int.MaxValue;
            var stacks = isFree || perStackAmount <= 0
                ? 0
                : Math.Min(maxStacks, availableToSpend / perStackAmount);
            var amountToSpend = stacks * perStackAmount;
            var spendAllowed = CanSpend(combatState, player, card, definition, amountToSpend, source);
            // ReSharper disable once InvertIf
            if (!spendAllowed)
            {
                stacks = 0;
                amountToSpend = 0;
            }

            return new(
                definition.Id,
                definition,
                displayCost,
                available,
                amountToSpend,
                stacks,
                false,
                isFree)
            {
                UseId = use.Id,
                Kind = use.Kind,
                BlocksPlay = false,
                Activated = stacks > 0,
                SpendAllowed = spendAllowed,
                BaseCost = baseCost,
                UpgradePreviewBaseCost = upgradePreviewBaseCost,
                HasRuntimeCostModifier = isFree || perStackAmount != baseCost,
                ExtraStacks = stacks,
                ExtraAmountToSpend = amountToSpend,
            };
        }

        private static int ResolveAmountToSpend(
            bool isRequired,
            bool activated,
            bool isFree,
            int fixedCost,
            int available,
            SecondaryResourceInsufficientPayment insufficientPayment)
        {
            if (!activated || isFree)
                return 0;

            if (!isRequired || available >= fixedCost)
                return fixedCost;

            return insufficientPayment is { AllowsPlay: true, SpendAvailable: true }
                ? available
                : 0;
        }

        private static SecondaryResourceInsufficientPayment ResolveInsufficientPayment(
            CombatStateLike combatState,
            Player player,
            CardModel card,
            SecondaryResourceDefinition definition,
            SecondaryResourcePlayUse use,
            int cost,
            int available,
            int amountToSpend,
            int shortfall,
            AbstractModel? source,
            SecondaryResourceInsufficientPayment payment)
        {
            if (use.Kind != SecondaryResourceUseKind.RequiredCost || shortfall <= 0)
                return payment;

            return SecondaryResourceHook.ModifyInsufficientPayment(
                new(
                    combatState,
                    player,
                    definition,
                    card,
                    use.Id,
                    use.Kind,
                    cost,
                    available,
                    amountToSpend,
                    shortfall,
                    source ?? card),
                payment);
        }

        private static IEnumerable<SecondaryResourcePlayUse> GetCapabilityUses(CardModel card)
        {
            foreach (var capability in ModelCapabilityHost.GetCapabilities<ICardSecondaryResourceUseContributor>(card))
            {
                var contributed = capability.GetSecondaryResourceUses(card)?.ToArray() ??
                                  throw new InvalidOperationException(
                                      $"Secondary-resource use contributor '{capability.GetType().FullName}' returned null.");
                foreach (var use in contributed)
                    ValidateCapabilityUse(use);

                foreach (var use in contributed.Select(static use => use with
                         {
                             Id = use.Id.Trim(),
                             ResourceId = use.ResourceId.Trim(),
                         }))
                    if (use.IsMaterial)
                        yield return use;
            }
        }

        private static void ValidateCapabilityUse(SecondaryResourcePlayUse? use)
        {
            if (use == null)
                throw new InvalidOperationException("A secondary-resource use contributor returned a null use.");
            if (string.IsNullOrWhiteSpace(use.Id))
                throw new InvalidOperationException(
                    "A secondary-resource use contributor returned a use without an id.");
            if (string.IsNullOrWhiteSpace(use.ResourceId))
                throw new InvalidOperationException(
                    $"Secondary-resource use '{use.Id}' does not specify a resource id.");
            // Ordered validation guards produce field-specific diagnostics.
            // ReSharper disable once ConvertIfStatementToSwitchStatement
            if (use.Cost == null)
                throw new InvalidOperationException(
                    $"Secondary-resource use '{use.Id}' does not specify a cost.");
            if (use.Cost is { CostsX: true, XMultiplier: <= 0 })
                throw new InvalidOperationException(
                    $"Secondary-resource X use '{use.Id}' must have a positive multiplier.");
            if (use.MaxExtraStacks is < 0)
                throw new InvalidOperationException(
                    $"Secondary-resource use '{use.Id}' has a negative maximum stack count.");
            if (use is { Kind: SecondaryResourceUseKind.ExtraSpend, Cost.CostsX: true })
                throw new InvalidOperationException(
                    $"Repeatable extra secondary-resource use '{use.Id}' cannot have an X cost.");
        }

        private static decimal ModifyLocalCost(
            CardModel card,
            SecondaryResourceDefinition definition,
            SecondaryResourcePlayUse use,
            decimal cost)
        {
            var result = cost;
            var context = new SecondaryResourceCardCostContext(card, definition, use, cost);
            // Contributor order is significant and each result feeds the next contributor.
            // ReSharper disable once LoopCanBeConvertedToQuery
            foreach (var capability in ModelCapabilityHost.GetCapabilities<ICardSecondaryResourceCostContributor>(card))
                result = capability.ModifySecondaryResourceCost(context, result);

            return result;
        }

        private static bool CanSpend(
            CombatStateLike combatState,
            Player player,
            CardModel card,
            SecondaryResourceDefinition definition,
            int amount,
            AbstractModel? source)
        {
            return amount <= 0 ||
                   SecondaryResourceHook.ShouldSpend(
                       new(combatState, player, definition, card, amount, source ?? card));
        }
    }

    internal static class SecondaryResourceUpgradePreviewCosts
    {
        private static readonly AttachedState<CardModel, Dictionary<SecondaryResourcePlayUseKey, int>> BeforeUpgrade =
            new();

        internal static void Capture(CardModel card)
        {
            ArgumentNullException.ThrowIfNull(card);
            var uses = SecondaryResourcePaymentResolver.SnapshotUsesForUpgradePreview(card);
            BeforeUpgrade.Set(
                card,
                uses.ToDictionary(
                    static use => SecondaryResourcePlayUseKey.From(use),
                    static use => Math.Max(0, use.BaseCost.Amount)));
        }

        internal static void Clear(CardModel card)
        {
            ArgumentNullException.ThrowIfNull(card);
            BeforeUpgrade.Remove(card);
        }

        internal static int? GetBaseCost(CardModel card, SecondaryResourcePlayUse use)
        {
            ArgumentNullException.ThrowIfNull(card);
            ArgumentNullException.ThrowIfNull(use);
            return BeforeUpgrade.TryGetValue(card, out var costs) &&
                   costs.TryGetValue(SecondaryResourcePlayUseKey.From(use), out var cost)
                ? cost
                : null;
        }
    }

    internal readonly record struct SecondaryResourcePlayUseKey(
        string Id,
        string ResourceId,
        SecondaryResourceUseKind Kind)
    {
        public static SecondaryResourcePlayUseKey From(SecondaryResourcePlayUse use)
        {
            return new(use.Id, use.ResourceId, use.Kind);
        }
    }
}

using System.Collections.Concurrent;
using Godot;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using STS2RitsuLib.Content;
using STS2RitsuLib.Scaffolding.Cards.HandOutline.Patches;

namespace STS2RitsuLib.Scaffolding.Cards.HandOutline
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Registers and evaluates custom hand-card outline colors. Rules registered for a base card type also
    ///         apply to its derived types.
    ///     </para>
    ///     <para xml:lang="zh-CN">注册并评估自定义手牌描边颜色；为卡牌基类注册的规则同样适用于其派生类型。</para>
    /// </summary>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         Registration must occur during mod initialization before content registration is frozen.
    ///     </para>
    ///     <para xml:lang="zh-CN">规则必须在内容注册冻结前（通常在模组初始化阶段）完成注册。</para>
    /// </remarks>
    public static class ModCardHandOutlineRegistry
    {
        private static int _hasAny;
        private static int _sequence;

        private static readonly ConcurrentDictionary<Type, List<RegisteredRule>> RulesByCardType = new();
        private static readonly ConcurrentDictionary<int, byte> LoggedRuleFailures = new();

        internal static bool HasAny => Volatile.Read(ref _hasAny) != 0;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers an untyped hand-card outline rule set for <typeparamref name="TCard" /> and its derived
        ///         types.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <typeparamref name="TCard" /> 及其派生类型注册非泛型手牌描边规则集。</para>
        /// </summary>
        /// <typeparam name="TCard">
        ///     <para xml:lang="en">Card model type targeted by the rules.</para>
        ///     <para xml:lang="zh-CN">规则所针对的卡牌模型类型。</para>
        /// </typeparam>
        /// <param name="rules">
        ///     <para xml:lang="en">Untyped outline rule set to register.</para>
        ///     <para xml:lang="zh-CN">要注册的非泛型描边规则集。</para>
        /// </param>
        public static void Register<TCard>(ModCardHandOutlineRules rules) where TCard : CardModel
        {
            Register(typeof(TCard), rules);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a typed hand-card outline rule set for <typeparamref name="TCard" /> and its derived types.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <typeparamref name="TCard" /> 及其派生类型注册泛型手牌描边规则集。</para>
        /// </summary>
        /// <typeparam name="TCard">
        ///     <para xml:lang="en">Card model type targeted by the rules.</para>
        ///     <para xml:lang="zh-CN">规则所针对的卡牌模型类型。</para>
        /// </typeparam>
        /// <param name="rules">
        ///     <para xml:lang="en">Typed outline rule set to register.</para>
        ///     <para xml:lang="zh-CN">要注册的泛型描边规则集。</para>
        /// </param>
        public static void Register<TCard>(ModCardHandOutlineRules<TCard> rules) where TCard : CardModel
        {
            Register<TCard>(rules.ToUntyped());
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a single typed hand-card outline rule for <typeparamref name="TCard" /> and its derived
        ///         types.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <typeparamref name="TCard" /> 及其派生类型注册单条泛型手牌描边规则。</para>
        /// </summary>
        /// <typeparam name="TCard">
        ///     <para xml:lang="en">Card model type targeted by the rule.</para>
        ///     <para xml:lang="zh-CN">规则所针对的卡牌模型类型。</para>
        /// </typeparam>
        /// <param name="rule">
        ///     <para xml:lang="en">Typed outline rule to register.</para>
        ///     <para xml:lang="zh-CN">要注册的泛型描边规则。</para>
        /// </param>
        public static void Register<TCard>(ModCardHandOutlineSwitchRule<TCard> rule) where TCard : CardModel
        {
            Register(typeof(TCard), rule.ToUntyped());
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers one or more typed hand-card outline rules for <typeparamref name="TCard" /> and its derived
        ///         types.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <typeparamref name="TCard" /> 及其派生类型注册一条或多条泛型手牌描边规则。</para>
        /// </summary>
        /// <typeparam name="TCard">
        ///     <para xml:lang="en">Card model type targeted by the rules.</para>
        ///     <para xml:lang="zh-CN">规则所针对的卡牌模型类型。</para>
        /// </typeparam>
        /// <param name="rules">
        ///     <para xml:lang="en">Typed outline rules to register.</para>
        ///     <para xml:lang="zh-CN">要注册的泛型描边规则数组。</para>
        /// </param>
        public static void Register<TCard>(params ModCardHandOutlineSwitchRule<TCard>[] rules) where TCard : CardModel
        {
            Register(ModCardHandOutlineRules<TCard>.Of(rules));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers an untyped hand-card outline rule set for a closed <see cref="CardModel" /> subtype and its
        ///         derived types.
        ///     </para>
        ///     <para xml:lang="zh-CN">为封闭的 <see cref="CardModel" /> 子类型及其派生类型注册非泛型手牌描边规则集。</para>
        /// </summary>
        /// <param name="cardType">
        ///     <para xml:lang="en">Closed <see cref="CardModel" /> subtype targeted by the rules.</para>
        ///     <para xml:lang="zh-CN">规则所针对的封闭 <see cref="CardModel" /> 子类型。</para>
        /// </param>
        /// <param name="rules">
        ///     <para xml:lang="en">Untyped outline rule set to register.</para>
        ///     <para xml:lang="zh-CN">要注册的非泛型描边规则集。</para>
        /// </param>
        public static void Register(Type cardType, ModCardHandOutlineRules rules)
        {
            ValidateRegistration(cardType);

            foreach (var rule in rules.Enumerate())
                Register(cardType, rule);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a single untyped hand-card outline rule for a closed <see cref="CardModel" /> subtype and
        ///         its derived types.
        ///     </para>
        ///     <para xml:lang="zh-CN">为封闭的 <see cref="CardModel" /> 子类型及其派生类型注册单条非泛型手牌描边规则。</para>
        /// </summary>
        /// <param name="cardType">
        ///     <para xml:lang="en">Closed <see cref="CardModel" /> subtype targeted by the rule.</para>
        ///     <para xml:lang="zh-CN">规则所针对的封闭 <see cref="CardModel" /> 子类型。</para>
        /// </param>
        /// <param name="rule">
        ///     <para xml:lang="en">Untyped outline rule to register; its color resolver must not be <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">要注册的非泛型描边规则；其颜色解析器不可为 <see langword="null" />。</para>
        /// </param>
        public static void Register(Type cardType, ModCardHandOutlineSwitchRule rule)
        {
            ArgumentNullException.ThrowIfNull(rule.ColorWhen);
            ValidateRegistration(cardType);

            var seq = Interlocked.Increment(ref _sequence);
            var wrapped = new RegisteredRule(rule, seq);

            RulesByCardType.AddOrUpdate(
                cardType,
                _ => [wrapped],
                (_, existing) =>
                {
                    var copy = new List<RegisteredRule>(existing) { wrapped };
                    return copy;
                });
            Volatile.Write(ref _hasAny, 1);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers one or more untyped hand-card outline rules for a closed <see cref="CardModel" /> subtype
        ///         and its derived types.
        ///     </para>
        ///     <para xml:lang="zh-CN">为封闭的 <see cref="CardModel" /> 子类型及其派生类型注册一条或多条非泛型手牌描边规则。</para>
        /// </summary>
        /// <param name="cardType">
        ///     <para xml:lang="en">Closed <see cref="CardModel" /> subtype targeted by the rules.</para>
        ///     <para xml:lang="zh-CN">规则所针对的封闭 <see cref="CardModel" /> 子类型。</para>
        /// </param>
        /// <param name="rules">
        ///     <para xml:lang="en">Untyped outline rules to register.</para>
        ///     <para xml:lang="zh-CN">要注册的非泛型描边规则数组。</para>
        /// </param>
        public static void Register(Type cardType, params ModCardHandOutlineSwitchRule[] rules)
        {
            Register(cardType, ModCardHandOutlineRules.Of(rules));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Clears all registered outline rules and logged failure records for tests or tooling.
        ///     </para>
        ///     <para xml:lang="zh-CN">清除所有已注册的描边规则及失败日志记录，供测试或工具使用。</para>
        /// </summary>
        public static void ClearForTests()
        {
            RulesByCardType.Clear();
            LoggedRuleFailures.Clear();
            Volatile.Write(ref _hasAny, 0);
        }

        /// <summary>
        ///     <para xml:lang="en">Applies the highest-priority matching outline to a hand-card holder.</para>
        ///     <para xml:lang="zh-CN">将优先级最高的匹配描边应用到手牌容器。</para>
        /// </summary>
        /// <param name="holder">
        ///     <para xml:lang="en">Hand-card holder to evaluate and update, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">要评估并更新的手牌容器，可为 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if an outline was applied; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">成功应用描边时返回 <see langword="true" />；否则返回 <see langword="false" />。</para>
        /// </returns>
        public static bool TryRefreshOutlineForHolder(NHandCardHolder? holder)
        {
            // ReSharper disable once ConvertIfStatementToReturnStatement
            if (!ModCardHandOutlinePatchHelper.TryGetRule(holder, out var model, out var evaluation))
                return false;

            return ModCardHandOutlinePatchHelper.ApplyHighlight(holder, model, evaluation);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Applies the highest-priority matching outline only when its rule requests per-frame refresh.
        ///     </para>
        ///     <para xml:lang="zh-CN">仅当优先级最高的匹配规则要求逐帧刷新时应用描边。</para>
        /// </summary>
        /// <param name="holder">
        ///     <para xml:lang="en">Hand-card holder to evaluate and update, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">要评估并更新的手牌容器，可为 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a matching per-frame outline was applied; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">成功应用匹配的逐帧刷新描边时返回 <see langword="true" />；否则返回 <see langword="false" />。</para>
        /// </returns>
        public static bool TryRefreshDynamicOutlineForHolder(NHandCardHolder? holder)
        {
            if (!ModCardHandOutlinePatchHelper.TryGetRule(holder, out var model, out var evaluation) ||
                !evaluation.Rule.RefreshEveryFrame)
                return false;

            return ModCardHandOutlinePatchHelper.ApplyHighlight(holder, model, evaluation);
        }

        internal static ModCardHandOutlineEvaluation? EvaluateBest(CardModel model)
        {
            RegisteredRule? best = null;
            Color bestColor = default;

            for (var t = model.GetType();
                 t != null && typeof(CardModel).IsAssignableFrom(t);
                 t = t.BaseType)
            {
                if (!RulesByCardType.TryGetValue(t, out var list))
                    continue;

                foreach (var entry in list)
                {
                    Color? color;
                    try
                    {
                        color = entry.Rule.ResolveColor(model);
                    }
                    catch (Exception ex)
                    {
                        if (LoggedRuleFailures.TryAdd(entry.Sequence, 0))
                            RitsuLibFramework.Logger.Warn(
                                $"[CardHandOutline] Rule {entry.Sequence} for {t.FullName} threw and was ignored: {ex}");
                        continue;
                    }

                    if (!color.HasValue)
                        continue;

                    if (best is not null && IsLowerPriority(entry, best.Value))
                        continue;

                    best = entry;
                    bestColor = color.Value;
                }
            }

            return best.HasValue ? new(best.Value.Rule, bestColor) : null;
        }

        private static bool IsLowerPriority(RegisteredRule candidate, RegisteredRule best)
        {
            return candidate.Rule.Priority < best.Rule.Priority
                   || (candidate.Rule.Priority == best.Rule.Priority && candidate.Sequence <= best.Sequence);
        }

        private static void ValidateRegistration(Type cardType)
        {
            ArgumentNullException.ThrowIfNull(cardType);

            if (ModContentRegistry.IsFrozen)
                throw new InvalidOperationException(
                    "Cannot register card hand outline rules after content registration has been frozen. " +
                    "Register from your mod initializer before ModelDb initializes.");

            if (cardType.IsInterface || cardType.ContainsGenericParameters ||
                !typeof(CardModel).IsAssignableFrom(cardType))
                throw new ArgumentException(
                    $"Type '{cardType.FullName}' must be a closed subtype of {typeof(CardModel).FullName}.",
                    nameof(cardType));
        }

        private readonly record struct RegisteredRule(ModCardHandOutlineSwitchRule Rule, int Sequence);
    }
}

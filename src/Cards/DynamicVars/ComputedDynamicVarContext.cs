using System.Diagnostics.CodeAnalysis;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;

namespace STS2RitsuLib.Cards.DynamicVars
{
    /// <summary>
    ///     <para xml:lang="en">Provides input to a context-aware computed dynamic-variable evaluator.</para>
    ///     <para xml:lang="zh-CN">为上下文感知的计算型动态变量求值器提供输入。</para>
    /// </summary>
    public sealed class ComputedDynamicVarContext
    {
        private static readonly AsyncLocal<HashSet<DynamicVar>?> EvaluationStack = new();

        internal ComputedDynamicVarContext(
            DynamicVar variable,
            AbstractModel? modelOwner,
            CardModel? card,
            Creature? target,
            CardPreviewMode? previewMode,
            bool runGlobalHooks)
        {
            Variable = variable;
            ModelOwner = modelOwner;
            Card = card;
            Target = target;
            PreviewMode = previewMode;
            RunGlobalHooks = runGlobalHooks;
        }

        /// <summary>
        ///     <para xml:lang="en">Dynamic variable currently being evaluated.</para>
        ///     <para xml:lang="zh-CN">当前正在求值的动态变量。</para>
        /// </summary>
        public DynamicVar Variable { get; }

        /// <summary>
        ///     <para xml:lang="en">Model assigned through <see cref="DynamicVar.SetOwner" />, if any.</para>
        ///     <para xml:lang="zh-CN">通过 <see cref="DynamicVar.SetOwner" /> 指定的所属模型（若有）。</para>
        /// </summary>
        public AbstractModel? ModelOwner { get; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Effective card for this evaluation. During an enchantment preview, this may differ from
        ///         <see cref="ModelOwner" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         此次求值使用的有效卡牌。在附魔预览期间，它可能不同于 <see cref="ModelOwner" />。
        ///     </para>
        /// </summary>
        public CardModel? Card { get; }

        /// <summary>
        ///     <para xml:lang="en">Current preview target or explicit calculation target, if any.</para>
        ///     <para xml:lang="zh-CN">当前预览目标或显式计算目标（若有）。</para>
        /// </summary>
        public Creature? Target { get; }

        /// <summary>
        ///     <para xml:lang="en">Active card preview mode, or <see langword="null" /> during current-value evaluation.</para>
        ///     <para xml:lang="zh-CN">当前的卡牌预览模式；计算当前值时为 <see langword="null" />。</para>
        /// </summary>
        public CardPreviewMode? PreviewMode { get; }

        /// <summary>
        ///     <para xml:lang="en">Whether global hooks should participate in this preview evaluation.</para>
        ///     <para xml:lang="zh-CN">此次预览求值是否应运行全局钩子。</para>
        /// </summary>
        public bool RunGlobalHooks { get; }

        /// <summary>
        ///     <para xml:lang="en">Key name of <see cref="Variable" />.</para>
        ///     <para xml:lang="zh-CN"><see cref="Variable" /> 的键名。</para>
        /// </summary>
        public string Name => Variable.Name;

        /// <summary>
        ///     <para xml:lang="en">Stored mutable base value of <see cref="Variable" />.</para>
        ///     <para xml:lang="zh-CN"><see cref="Variable" /> 存储的可变基础值。</para>
        /// </summary>
        public decimal BaseValue => Variable.BaseValue;

        /// <summary>
        ///     <para xml:lang="en">Whether this invocation is evaluating a card preview.</para>
        ///     <para xml:lang="zh-CN">此次调用是否正在计算卡牌预览值。</para>
        /// </summary>
        public bool IsPreview => PreviewMode.HasValue;

        /// <summary>
        ///     <para xml:lang="en">Whether this invocation is evaluating the current value rather than a preview.</para>
        ///     <para xml:lang="zh-CN">此次调用是否正在计算当前值而非预览值。</para>
        /// </summary>
        public bool IsCurrentValue => !IsPreview;

        /// <summary>
        ///     <para xml:lang="en">Whether this invocation is a normal card preview.</para>
        ///     <para xml:lang="zh-CN">此次调用是否为普通卡牌预览。</para>
        /// </summary>
        public bool IsNormalPreview => PreviewMode == CardPreviewMode.Normal;

        /// <summary>
        ///     <para xml:lang="en">Whether an effective <see cref="Card" /> is available.</para>
        ///     <para xml:lang="zh-CN">是否存在有效的 <see cref="Card" />。</para>
        /// </summary>
        [MemberNotNullWhen(true, nameof(Card))]
        public bool HasCard => Card != null;

        /// <summary>
        ///     <para xml:lang="en">Whether a <see cref="Target" /> creature is available.</para>
        ///     <para xml:lang="zh-CN">是否存在目标生物 <see cref="Target" />。</para>
        /// </summary>
        [MemberNotNullWhen(true, nameof(Target))]
        public bool HasTarget => Target != null;

        /// <summary>
        ///     <para xml:lang="en">Whether the effective card is a mutable runtime instance.</para>
        ///     <para xml:lang="zh-CN">有效卡牌是否为可变运行时实例。</para>
        /// </summary>
        [MemberNotNullWhen(true, nameof(Card))]
        public bool IsMutableCard => Card is { IsMutable: true };

        /// <summary>
        ///     <para xml:lang="en">Whether the effective card is a canonical definition instance.</para>
        ///     <para xml:lang="zh-CN">有效卡牌是否为规范定义实例。</para>
        /// </summary>
        [MemberNotNullWhen(true, nameof(Card))]
        public bool IsCanonicalCard => Card is { IsCanonical: true };

        /// <summary>
        ///     <para xml:lang="en">Whether the effective card is currently upgraded.</para>
        ///     <para xml:lang="zh-CN">有效卡牌当前是否已升级。</para>
        /// </summary>
        [MemberNotNullWhen(true, nameof(Card))]
        public bool IsUpgraded => Card?.IsUpgraded == true;

        /// <summary>
        ///     <para xml:lang="en">Whether the effective card is an enchantment preview instance.</para>
        ///     <para xml:lang="zh-CN">有效卡牌是否为附魔预览实例。</para>
        /// </summary>
        [MemberNotNullWhen(true, nameof(Card))]
        public bool IsEnchantmentPreview => Card?.IsEnchantmentPreview == true;

        /// <summary>
        ///     <para xml:lang="en">Whether this invocation is an upgrade preview.</para>
        ///     <para xml:lang="zh-CN">此次调用是否为升级预览。</para>
        /// </summary>
        public bool IsUpgradePreview => PreviewMode == CardPreviewMode.Upgrade;

        /// <summary>
        ///     <para xml:lang="en">Whether this invocation is a multi-creature targeting preview.</para>
        ///     <para xml:lang="zh-CN">此次调用是否为多生物目标预览。</para>
        /// </summary>
        public bool IsMultiTargetPreview => PreviewMode == CardPreviewMode.MultiCreatureTargeting;

        /// <summary>
        ///     <para xml:lang="en">Whether this evaluation is a preview that should apply global hooks.</para>
        ///     <para xml:lang="zh-CN">此次求值是否为应应用全局钩子的预览。</para>
        /// </summary>
        public bool ShouldRunGlobalHooks => IsPreview && RunGlobalHooks;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Player who owns the effective mutable card. For canonical cards, returns <see langword="null" />
        ///         without accessing the guarded <see cref="CardModel.Owner" /> property.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         有效可变卡牌的所属玩家。对于规范卡牌，直接返回 <see langword="null" />，不访问受保护的
        ///         <see cref="CardModel.Owner" /> 属性。
        ///     </para>
        /// </summary>
        public Player? Player => Card is { IsMutable: true } ? Card.Owner : null;

        /// <summary>
        ///     <para xml:lang="en">Whether a <see cref="Player" /> owner is available.</para>
        ///     <para xml:lang="zh-CN">是否存在所属玩家 <see cref="Player" />。</para>
        /// </summary>
        [MemberNotNullWhen(true, nameof(Player))]
        public bool HasPlayer => Player != null;

        /// <summary>
        ///     <para xml:lang="en">Creature that owns or uses the effective card, if available.</para>
        ///     <para xml:lang="zh-CN">拥有或使用有效卡牌的生物（若有）。</para>
        /// </summary>
        public Creature? SourceCreature => Player?.Creature;

        /// <summary>
        ///     <para xml:lang="en">Whether a <see cref="SourceCreature" /> is available.</para>
        ///     <para xml:lang="zh-CN">是否存在来源生物 <see cref="SourceCreature" />。</para>
        /// </summary>
        [MemberNotNullWhen(true, nameof(SourceCreature))]
        public bool HasSourceCreature => SourceCreature != null;

        /// <summary>
        ///     <para xml:lang="en">Run containing the effective card, if available.</para>
        ///     <para xml:lang="zh-CN">有效卡牌所属的单局状态（若有）。</para>
        /// </summary>
        public IRunState? RunState => Card?.RunState;

        /// <summary>
        ///     <para xml:lang="en">Whether a <see cref="RunState" /> is available.</para>
        ///     <para xml:lang="zh-CN">是否存在单局状态 <see cref="RunState" />。</para>
        /// </summary>
        [MemberNotNullWhen(true, nameof(RunState))]
        public bool HasRunState => RunState != null;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Active combat associated with the card or its owner. For cards outside combat piles, this
        ///         falls back to the owner's combat.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         与卡牌或其拥有者关联的当前战斗。卡牌不在战斗牌堆中时，回退到拥有者的战斗。
        ///     </para>
        /// </summary>
        public ICombatState? CombatState => Card?.CombatState ?? SourceCreature?.CombatState;

        /// <summary>
        ///     <para xml:lang="en">Whether a <see cref="CombatState" /> is available.</para>
        ///     <para xml:lang="zh-CN">是否存在战斗状态 <see cref="CombatState" />。</para>
        /// </summary>
        [MemberNotNullWhen(true, nameof(CombatState))]
        public bool HasCombatState => CombatState != null;

        /// <summary>
        ///     <para xml:lang="en">Lowest-level scope reported by the effective card, if available.</para>
        ///     <para xml:lang="zh-CN">有效卡牌报告的最小作用域（若有）。</para>
        /// </summary>
        public ICardScope? CardScope => Card?.CardScope;

        /// <summary>
        ///     <para xml:lang="en">Whether a <see cref="CardScope" /> is available.</para>
        ///     <para xml:lang="zh-CN">是否存在卡牌作用域 <see cref="CardScope" />。</para>
        /// </summary>
        [MemberNotNullWhen(true, nameof(CardScope))]
        public bool HasCardScope => CardScope != null;

        /// <summary>
        ///     <para xml:lang="en">Whether the effective card belongs to an active run.</para>
        ///     <para xml:lang="zh-CN">有效卡牌是否属于一局游戏。</para>
        /// </summary>
        [MemberNotNullWhen(true, nameof(RunState))]
        public bool IsInRun => HasRunState;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Whether the card owner is currently in combat. This may be <see langword="true" /> for a card in
        ///         a non-combat pile such as the deck.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         卡牌拥有者当前是否处于战斗中。即使卡牌位于牌组等非战斗牌堆中，此值也可能为
        ///         <see langword="true" />。
        ///     </para>
        /// </summary>
        [MemberNotNullWhen(true, nameof(CombatState))]
        public bool IsInCombat => HasCombatState;

        /// <summary>
        ///     <para xml:lang="en">Whether the card itself currently reports a combat state.</para>
        ///     <para xml:lang="zh-CN">卡牌自身当前是否报告战斗状态。</para>
        /// </summary>
        [MemberNotNullWhen(true, nameof(Card))]
        public bool IsCardInCombat => Card?.CombatState != null;

        /// <summary>
        ///     <para xml:lang="en">Dynamic variable set belonging to the effective card, if available.</para>
        ///     <para xml:lang="zh-CN">有效卡牌所属的动态变量集合（若有）。</para>
        /// </summary>
        public DynamicVarSet? CardVars => Card?.DynamicVars;

        /// <summary>
        ///     <para xml:lang="en">Attempts to get a dynamic variable from <see cref="CardVars" />.</para>
        ///     <para xml:lang="zh-CN">尝试从 <see cref="CardVars" /> 获取动态变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的动态变量键。</para>
        /// </param>
        /// <param name="dynamicVar">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, contains the matching variable; otherwise,
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         此方法返回 <see langword="true" /> 时输出匹配的变量，否则为 <see langword="null" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if <paramref name="name" /> was found; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">找到 <paramref name="name" /> 时为 <see langword="true" />，否则为 <see langword="false" />。</para>
        /// </returns>
        public bool TryGetCardVar(string name, [MaybeNullWhen(false)] out DynamicVar dynamicVar)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);

            if (CardVars is { } vars && vars.TryGetValue(name, out dynamicVar))
                return true;

            dynamicVar = null;
            return false;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Attempts to get a dynamic variable of type <typeparamref name="TVar" /> from
        ///         <see cref="CardVars" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">尝试从 <see cref="CardVars" /> 获取 <typeparamref name="TVar" /> 类型的动态变量。</para>
        /// </summary>
        /// <typeparam name="TVar">
        ///     <para xml:lang="en">Expected <see cref="DynamicVar" /> subtype.</para>
        ///     <para xml:lang="zh-CN">预期的 <see cref="DynamicVar" /> 子类型。</para>
        /// </typeparam>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的动态变量键。</para>
        /// </param>
        /// <param name="dynamicVar">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, contains the matching <typeparamref name="TVar" />;
        ///         otherwise, <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         此方法返回 <see langword="true" /> 时输出匹配的 <typeparamref name="TVar" />，否则为
        ///         <see langword="null" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="name" /> was found and is an instance of
        ///         <typeparamref name="TVar" />; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         找到 <paramref name="name" /> 且其类型为 <typeparamref name="TVar" /> 时为
        ///         <see langword="true" />，否则为 <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool TryGetCardVar<TVar>(string name, [MaybeNullWhen(false)] out TVar dynamicVar)
            where TVar : DynamicVar
        {
            if (TryGetCardVar(name, out var value) && value is TVar typed)
            {
                dynamicVar = typed;
                return true;
            }

            dynamicVar = null;
            return false;
        }

        /// <summary>
        ///     <para xml:lang="en">Gets a required card variable of type <typeparamref name="TVar" />.</para>
        ///     <para xml:lang="zh-CN">获取必需的 <typeparamref name="TVar" /> 类型卡牌变量。</para>
        /// </summary>
        /// <typeparam name="TVar">
        ///     <para xml:lang="en">Expected <see cref="DynamicVar" /> subtype.</para>
        ///     <para xml:lang="zh-CN">预期的 <see cref="DynamicVar" /> 子类型。</para>
        /// </typeparam>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key to retrieve.</para>
        ///     <para xml:lang="zh-CN">要获取的动态变量键。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The matching <typeparamref name="TVar" /> instance.</para>
        ///     <para xml:lang="zh-CN">匹配的 <typeparamref name="TVar" /> 实例。</para>
        /// </returns>
        /// <exception cref="KeyNotFoundException">
        ///     <para xml:lang="en">
        ///         <paramref name="name" /> is missing from <see cref="CardVars" /> or is not of type
        ///         <typeparamref name="TVar" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <see cref="CardVars" /> 中不存在 <paramref name="name" />，或其类型不是
        ///         <typeparamref name="TVar" />。
        ///     </para>
        /// </exception>
        public TVar GetRequiredCardVar<TVar>(string name) where TVar : DynamicVar
        {
            if (TryGetCardVar<TVar>(name, out var dynamicVar))
                return dynamicVar;

            throw new KeyNotFoundException(
                $"Card dynamic var '{name}' was missing or was not a {typeof(TVar).Name}.");
        }

        /// <summary>
        ///     <para xml:lang="en">Gets a card variable's base value, or <paramref name="defaultValue" /> when absent.</para>
        ///     <para xml:lang="zh-CN">获取卡牌变量的基础值；变量不存在时返回 <paramref name="defaultValue" />。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的动态变量键。</para>
        /// </param>
        /// <param name="defaultValue">
        ///     <para xml:lang="en">Fallback value returned when <paramref name="name" /> is not present.</para>
        ///     <para xml:lang="zh-CN">未找到 <paramref name="name" /> 时返回的默认值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The variable's <see cref="DynamicVar.BaseValue" />, or <paramref name="defaultValue" />.</para>
        ///     <para xml:lang="zh-CN">变量的 <see cref="DynamicVar.BaseValue" />，若变量不存在则为 <paramref name="defaultValue" />。</para>
        /// </returns>
        public decimal GetCardBaseValueOrDefault(string name, decimal defaultValue = 0m)
        {
            return TryGetCardVar(name, out var dynamicVar) ? dynamicVar.BaseValue : defaultValue;
        }

        /// <summary>
        ///     <para xml:lang="en">Gets a card variable's integer value, or <paramref name="defaultValue" /> when absent.</para>
        ///     <para xml:lang="zh-CN">获取卡牌变量的整数值；变量不存在时返回 <paramref name="defaultValue" />。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的动态变量键。</para>
        /// </param>
        /// <param name="defaultValue">
        ///     <para xml:lang="en">Fallback integer returned when <paramref name="name" /> is not present.</para>
        ///     <para xml:lang="zh-CN">未找到 <paramref name="name" /> 时返回的默认整数值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The variable's <see cref="DynamicVar.IntValue" />, or <paramref name="defaultValue" />.</para>
        ///     <para xml:lang="zh-CN">变量的 <see cref="DynamicVar.IntValue" />，若变量不存在则为 <paramref name="defaultValue" />。</para>
        /// </returns>
        public int GetCardIntOrDefault(string name, int defaultValue = 0)
        {
            return TryGetCardVar(name, out var dynamicVar) ? dynamicVar.IntValue : defaultValue;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Evaluates another card variable in the current context: updates and returns its preview value during
        ///         card previews, computes an <see cref="IComputedDynamicVar" /> for <see cref="Target" /> otherwise, or
        ///         reads a regular variable's base value. Self-references and recursive cycles fall back to the
        ///         variable's base value.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在当前上下文中对另一卡牌变量求值：卡牌预览期间会更新并返回其预览值；其余情况下对
        ///         <see cref="IComputedDynamicVar" /> 按 <see cref="Target" /> 计算，对普通变量则读取基础值。
        ///         自引用或递归环路会回退到对应变量的基础值。
        ///     </para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key to evaluate.</para>
        ///     <para xml:lang="zh-CN">要求值的动态变量键。</para>
        /// </param>
        /// <param name="defaultValue">
        ///     <para xml:lang="en">Fallback value returned when <paramref name="name" /> is not present.</para>
        ///     <para xml:lang="zh-CN">未找到 <paramref name="name" /> 时返回的默认值。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The evaluated variable value, or <paramref name="defaultValue" /> when absent.</para>
        ///     <para xml:lang="zh-CN">变量的求值结果；变量不存在时为 <paramref name="defaultValue" />。</para>
        /// </returns>
        public decimal EvaluateCardVarOrDefault(string name, decimal defaultValue = 0m)
        {
            if (!TryGetCardVar(name, out var dynamicVar))
                return defaultValue;

            if (ReferenceEquals(dynamicVar, Variable))
                return BaseValue;

            var previousStack = EvaluationStack.Value;
            if (previousStack?.Contains(dynamicVar) == true)
                return dynamicVar.BaseValue;

            var currentStack = previousStack is null
                ? new HashSet<DynamicVar>(ReferenceEqualityComparer.Instance)
                : new HashSet<DynamicVar>(previousStack, ReferenceEqualityComparer.Instance);
            currentStack.Add(dynamicVar);
            EvaluationStack.Value = currentStack;

            try
            {
                if (PreviewMode is not { } previewMode || Card == null)
                    return dynamicVar is IComputedDynamicVar computed
                        ? computed.Calculate(Target)
                        : dynamicVar.BaseValue;
                dynamicVar.UpdateCardPreview(Card, previewMode, Target, RunGlobalHooks);
                return dynamicVar.PreviewValue;
            }
            finally
            {
                EvaluationStack.Value = previousStack;
            }
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Computes a dynamic value from an evaluation context.</para>
    ///     <para xml:lang="zh-CN">根据求值上下文计算动态值。</para>
    /// </summary>
    /// <param name="context">
    ///     <para xml:lang="en">Context describing the variable, card, target, and preview state.</para>
    ///     <para xml:lang="zh-CN">描述变量、卡牌、目标与预览状态的求值上下文。</para>
    /// </param>
    /// <returns>
    ///     <para xml:lang="en">The computed decimal value for this evaluation.</para>
    ///     <para xml:lang="zh-CN">此次求值计算得到的小数值。</para>
    /// </returns>
    public delegate decimal ComputedDynamicVarFactory(ComputedDynamicVarContext context);

    /// <summary>
    ///     <para xml:lang="en">Defines current-value evaluation for RitsuLib computed dynamic variables.</para>
    ///     <para xml:lang="zh-CN">定义 RitsuLib 计算型动态变量的当前值求值接口。</para>
    /// </summary>
    public interface IComputedDynamicVar
    {
        /// <summary>
        ///     <para xml:lang="en">Computes the current value for an optional target.</para>
        ///     <para xml:lang="zh-CN">计算可选目标对应的当前值。</para>
        /// </summary>
        /// <param name="target">
        ///     <para xml:lang="en">Optional target creature, or <see langword="null" /> when evaluating without a target.</para>
        ///     <para xml:lang="zh-CN">可选目标生物；无目标求值时为 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The full computed decimal value.</para>
        ///     <para xml:lang="zh-CN">完整的计算小数值。</para>
        /// </returns>
        decimal Calculate(Creature? target = null);
    }

    internal sealed class ComputedDynamicVarEvaluator
    {
        private readonly ComputedDynamicVarFactory? _contextFactory;
        private readonly Func<CardModel?, Creature?, decimal>? _currentValueFactory;
        private readonly Func<CardModel?, CardPreviewMode, Creature?, bool, decimal>? _previewValueFactory;

        internal ComputedDynamicVarEvaluator(
            Func<CardModel?, Creature?, decimal> currentValueFactory,
            Func<CardModel?, CardPreviewMode, Creature?, bool, decimal>? previewValueFactory)
        {
            ArgumentNullException.ThrowIfNull(currentValueFactory);
            _currentValueFactory = currentValueFactory;
            _previewValueFactory = previewValueFactory;
        }

        internal ComputedDynamicVarEvaluator(ComputedDynamicVarFactory contextFactory)
        {
            ArgumentNullException.ThrowIfNull(contextFactory);
            _contextFactory = contextFactory;
        }

        internal decimal Calculate(DynamicVar variable, AbstractModel? modelOwner, Creature? target)
        {
            return _contextFactory?.Invoke(new(variable, modelOwner, modelOwner as CardModel, target, null, false))
                   ?? _currentValueFactory!(modelOwner as CardModel, target);
        }

        internal decimal CalculatePreview(
            DynamicVar variable,
            AbstractModel? modelOwner,
            CardModel card,
            CardPreviewMode previewMode,
            Creature? target,
            bool runGlobalHooks)
        {
            if (_contextFactory != null)
                return _contextFactory(new(
                    variable,
                    modelOwner,
                    card,
                    target,
                    previewMode,
                    runGlobalHooks));

            return _previewValueFactory?.Invoke(card, previewMode, target, runGlobalHooks)
                   ?? _currentValueFactory!(card, target);
        }
    }
}

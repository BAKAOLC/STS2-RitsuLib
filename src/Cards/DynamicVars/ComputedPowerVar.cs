using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.Cards.DynamicVars
{
    /// <summary>
    ///     <para xml:lang="en">Represents a <see cref="PowerVar{T}" /> whose displayed amount is computed by delegates.</para>
    ///     <para xml:lang="zh-CN">表示显示层数由委托计算的 <see cref="PowerVar{T}" />。</para>
    /// </summary>
    /// <typeparam name="T">
    ///     <para xml:lang="en">Power model type whose applied stack amount this variable represents.</para>
    ///     <para xml:lang="zh-CN">此变量所表示施加层数的能力模型类型。</para>
    /// </typeparam>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         On STS2 0.113.0 and later, string and numeric conversions use the current preview value truncated to a whole
    ///         number, following the game. <see cref="Calculate(Creature)" /> retains the full computed decimal value.
    ///         On STS2 0.111.0, conversions evaluate the current value without a target.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在 STS2 0.113.0 及更高版本中，字符串与数值转换遵循游戏规则，使用当前预览值截去小数部分后的整数。
    ///         <see cref="Calculate(Creature)" /> 保留完整的计算小数值。在 STS2 0.111.0 中，转换会在没有目标时计算当前值。
    ///     </para>
    /// </remarks>
    public sealed class ComputedPowerVar<T> : PowerVar<T>, IComputedDynamicVar where T : PowerModel
    {
        private readonly ComputedDynamicVarEvaluator _evaluator;

        /// <summary>
        ///     <para xml:lang="en">Creates a computed power variable named after <typeparamref name="T" />.</para>
        ///     <para xml:lang="zh-CN">创建以 <typeparamref name="T" /> 命名的计算型能力层数变量。</para>
        /// </summary>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the current power amount from the owning card, which may be <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌计算当前能力层数；卡牌可能为 <see langword="null" />。</para>
        /// </param>
        /// <param name="previewBaseValueFactory">
        ///     <para xml:lang="en">Optional preview evaluator; when omitted, <paramref name="currentValueFactory" /> is used.</para>
        ///     <para xml:lang="zh-CN">可选的预览求值器；省略时使用 <paramref name="currentValueFactory" />。</para>
        /// </param>
        public ComputedPowerVar(
            decimal baseValue,
            Func<CardModel?, decimal> currentValueFactory,
            Func<CardModel?, CardPreviewMode, Creature?, bool, decimal>? previewBaseValueFactory = null)
            : this(typeof(T).Name, baseValue, currentValueFactory, previewBaseValueFactory)
        {
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a named computed power variable with optional preview-specific evaluation.</para>
        ///     <para xml:lang="zh-CN">创建可指定预览求值逻辑的具名计算型能力层数变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the current power amount from the owning card, which may be <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌计算当前能力层数；卡牌可能为 <see langword="null" />。</para>
        /// </param>
        /// <param name="previewBaseValueFactory">
        ///     <para xml:lang="en">Optional preview evaluator; when omitted, <paramref name="currentValueFactory" /> is used.</para>
        ///     <para xml:lang="zh-CN">可选的预览求值器；省略时使用 <paramref name="currentValueFactory" />。</para>
        /// </param>
        public ComputedPowerVar(
            string name,
            decimal baseValue,
            Func<CardModel?, decimal> currentValueFactory,
            Func<CardModel?, CardPreviewMode, Creature?, bool, decimal>? previewBaseValueFactory = null)
            : this(name, baseValue, (card, _) => currentValueFactory(card), previewBaseValueFactory)
        {
            ArgumentNullException.ThrowIfNull(currentValueFactory);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a target-aware computed power variable named after <typeparamref name="T" />.</para>
        ///     <para xml:lang="zh-CN">创建以 <typeparamref name="T" /> 命名且支持目标感知求值的计算型能力层数变量。</para>
        /// </summary>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the current power amount from the owning card and current target.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌和当前目标计算当前能力层数。</para>
        /// </param>
        /// <param name="previewBaseValueFactory">
        ///     <para xml:lang="en">Optional preview evaluator; when omitted, <paramref name="currentValueFactory" /> is used.</para>
        ///     <para xml:lang="zh-CN">可选的预览求值器；省略时使用 <paramref name="currentValueFactory" />。</para>
        /// </param>
        public ComputedPowerVar(
            decimal baseValue,
            Func<CardModel?, Creature?, decimal> currentValueFactory,
            Func<CardModel?, CardPreviewMode, Creature?, bool, decimal>? previewBaseValueFactory = null)
            : this(typeof(T).Name, baseValue, currentValueFactory, previewBaseValueFactory)
        {
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a named, target-aware computed power variable.</para>
        ///     <para xml:lang="zh-CN">创建具名且支持目标感知求值的计算型能力层数变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value. The evaluator does not return it automatically.</para>
        ///     <para xml:lang="zh-CN">初始存储的基础值；求值器不会自动返回此值。</para>
        /// </param>
        /// <param name="currentValueFactory">
        ///     <para xml:lang="en">Computes the current power amount from the owning card and current target.</para>
        ///     <para xml:lang="zh-CN">根据所属卡牌和当前目标计算当前能力层数。</para>
        /// </param>
        /// <param name="previewBaseValueFactory">
        ///     <para xml:lang="en">Optional preview evaluator; when omitted, <paramref name="currentValueFactory" /> is used.</para>
        ///     <para xml:lang="zh-CN">可选的预览求值器；省略时使用 <paramref name="currentValueFactory" />。</para>
        /// </param>
        public ComputedPowerVar(
            string name,
            decimal baseValue,
            Func<CardModel?, Creature?, decimal> currentValueFactory,
            Func<CardModel?, CardPreviewMode, Creature?, bool, decimal>? previewBaseValueFactory = null)
            : base(name, baseValue)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            ArgumentNullException.ThrowIfNull(currentValueFactory);

            _evaluator = new(currentValueFactory, previewBaseValueFactory);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a context-aware computed power variable named after <typeparamref name="T" />.</para>
        ///     <para xml:lang="zh-CN">创建以 <typeparamref name="T" /> 命名的上下文感知计算型能力层数变量。</para>
        /// </summary>
        /// <param name="contextFactory">
        ///     <para xml:lang="en">Context-aware evaluator invoked for both current-value and preview calculations.</para>
        ///     <para xml:lang="zh-CN">在计算当前值与预览值时调用的上下文感知求值器。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value exposed via <see cref="ComputedDynamicVarContext.BaseValue" />.</para>
        ///     <para xml:lang="zh-CN">通过 <see cref="ComputedDynamicVarContext.BaseValue" /> 暴露的初始存储基础值。</para>
        /// </param>
        public ComputedPowerVar(
            ComputedDynamicVarFactory contextFactory,
            decimal baseValue = 0m)
            : this(typeof(T).Name, baseValue, contextFactory)
        {
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a named, context-aware computed power variable.</para>
        ///     <para xml:lang="zh-CN">创建具名的上下文感知计算型能力层数变量。</para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Dynamic-variable key.</para>
        ///     <para xml:lang="zh-CN">动态变量键。</para>
        /// </param>
        /// <param name="contextFactory">
        ///     <para xml:lang="en">Context-aware evaluator invoked for both current-value and preview calculations.</para>
        ///     <para xml:lang="zh-CN">在计算当前值与预览值时调用的上下文感知求值器。</para>
        /// </param>
        /// <param name="baseValue">
        ///     <para xml:lang="en">Initial stored base value exposed via <see cref="ComputedDynamicVarContext.BaseValue" />.</para>
        ///     <para xml:lang="zh-CN">通过 <see cref="ComputedDynamicVarContext.BaseValue" /> 暴露的初始存储基础值。</para>
        /// </param>
        public ComputedPowerVar(
            string name,
            ComputedDynamicVarFactory contextFactory,
            decimal baseValue = 0m)
            : this(name, baseValue, contextFactory)
        {
        }

        internal ComputedPowerVar(
            string name,
            decimal baseValue,
            ComputedDynamicVarFactory contextFactory)
            : base(name, baseValue)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            ArgumentNullException.ThrowIfNull(contextFactory);

            _evaluator = new(contextFactory);
        }

        /// <summary>
        ///     <para xml:lang="en">Computes the power amount for the owning card, if any, and <paramref name="target" />.</para>
        ///     <para xml:lang="zh-CN">计算当前所属卡牌（若有）和 <paramref name="target" /> 对应的能力层数。</para>
        /// </summary>
        /// <param name="target">
        ///     <para xml:lang="en">Optional target creature used during evaluation, or <see langword="null" /> if none.</para>
        ///     <para xml:lang="zh-CN">求值时使用的可选目标生物；无目标时为 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The full computed decimal power amount.</para>
        ///     <para xml:lang="zh-CN">完整的计算能力层数小数值。</para>
        /// </returns>
        public decimal Calculate(Creature? target)
        {
            return _evaluator.Calculate(this, _owner, target);
        }

        /// <summary>
        ///     <para xml:lang="en">Computes the power amount for the owning card, if any, without a target.</para>
        ///     <para xml:lang="zh-CN">计算当前所属卡牌（若有）在没有目标时的能力层数。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">The full computed decimal power amount without a target.</para>
        ///     <para xml:lang="zh-CN">无目标时的完整计算能力层数小数值。</para>
        /// </returns>
        public decimal Calculate()
        {
            return Calculate(null);
        }

        /// <inheritdoc />
        public override void UpdateCardPreview(
            CardModel card,
            CardPreviewMode previewMode,
            Creature? target,
            bool runGlobalHooks)
        {
            PreviewValue = _evaluator.CalculatePreview(
                this,
                _owner,
                card,
                previewMode,
                target,
                runGlobalHooks);
        }

#if !STS2_AT_LEAST_0_113_0
        /// <inheritdoc />
        protected override decimal GetBaseValueForIConvertible()
        {
            return Calculate(null);
        }

        /// <inheritdoc />
        public override string ToString()
        {
            // ReSharper disable once SpecifyACultureInStringConversionExplicitly
            return Calculate(null).ToString();
        }
#endif
    }
}

using Godot;
using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.Scaffolding.Cards.HandOutline
{
    /// <summary>
    ///     <para xml:lang="en">Groups one or more untyped hand-card outline rules.</para>
    ///     <para xml:lang="zh-CN">组合一条或多条非泛型手牌描边规则。</para>
    /// </summary>
    public readonly record struct ModCardHandOutlineRules
    {
        private readonly ModCardHandOutlineSwitchRule[] _rules;

        /// <summary>
        ///     <para xml:lang="en">Creates a rule set from the supplied rules.</para>
        ///     <para xml:lang="zh-CN">使用给定规则创建规则集。</para>
        /// </summary>
        /// <param name="rules">
        ///     <para xml:lang="en">Untyped outline rules to include in the rule set.</para>
        ///     <para xml:lang="zh-CN">要包含在规则集中的非泛型描边规则。</para>
        /// </param>
        public ModCardHandOutlineRules(params ModCardHandOutlineSwitchRule[] rules)
        {
            ArgumentNullException.ThrowIfNull(rules);
            _rules = [.. rules];
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a rule set from the supplied rules.</para>
        ///     <para xml:lang="zh-CN">使用给定规则创建规则集。</para>
        /// </summary>
        /// <param name="rules">
        ///     <para xml:lang="en">Untyped outline rules to include in the rule set.</para>
        ///     <para xml:lang="zh-CN">要包含在规则集中的非泛型描边规则。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A rule set containing the supplied rules.</para>
        ///     <para xml:lang="zh-CN">包含给定规则的规则集。</para>
        /// </returns>
        public static ModCardHandOutlineRules Of(params ModCardHandOutlineSwitchRule[] rules)
        {
            return new(rules);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a rule set containing one fixed-color rule.</para>
        ///     <para xml:lang="zh-CN">创建包含一条固定颜色规则的规则集。</para>
        /// </summary>
        /// <param name="when">
        ///     <para xml:lang="en">Predicate determining whether the rule applies to a card.</para>
        ///     <para xml:lang="zh-CN">判断该规则是否适用于当前卡牌的谓词。</para>
        /// </param>
        /// <param name="color">
        ///     <para xml:lang="en">Fixed outline color applied when <paramref name="when" /> matches.</para>
        ///     <para xml:lang="zh-CN"><paramref name="when" /> 匹配时应用的固定描边颜色。</para>
        /// </param>
        /// <param name="priority">
        ///     <para xml:lang="en">Selection priority. Higher values win; ties favor the most recently registered rule.</para>
        ///     <para xml:lang="zh-CN">选择优先级；数值较高者优先，相同时采用最近注册的规则。</para>
        /// </param>
        /// <param name="visibleWhenUnplayable">
        ///     <para xml:lang="en">
        ///         Whether to show the outline during combat when the vanilla holder would hide its highlight.
        ///     </para>
        ///     <para xml:lang="zh-CN">战斗中原版手牌容器会隐藏高亮时，是否仍显示描边。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A rule set containing the fixed-color rule.</para>
        ///     <para xml:lang="zh-CN">包含该固定颜色规则的规则集。</para>
        /// </returns>
        public static ModCardHandOutlineRules Fixed(
            Func<CardModel, bool> when,
            Color color,
            int priority = 0,
            bool visibleWhenUnplayable = false)
        {
            return new(ModCardHandOutlineSwitchRule.Fixed(when, color, priority, visibleWhenUnplayable));
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a typed rule set containing one fixed-color rule.</para>
        ///     <para xml:lang="zh-CN">创建包含一条固定颜色规则的泛型规则集。</para>
        /// </summary>
        /// <typeparam name="TCard">
        ///     <para xml:lang="en">Card model type accepted by the predicate.</para>
        ///     <para xml:lang="zh-CN">谓词接受的卡牌模型类型。</para>
        /// </typeparam>
        /// <param name="when">
        ///     <para xml:lang="en">Typed predicate determining whether the rule applies to a card.</para>
        ///     <para xml:lang="zh-CN">判断该规则是否适用于当前卡牌的泛型谓词。</para>
        /// </param>
        /// <param name="color">
        ///     <para xml:lang="en">Fixed outline color applied when <paramref name="when" /> matches.</para>
        ///     <para xml:lang="zh-CN"><paramref name="when" /> 匹配时应用的固定描边颜色。</para>
        /// </param>
        /// <param name="priority">
        ///     <para xml:lang="en">Selection priority. Higher values win; ties favor the most recently registered rule.</para>
        ///     <para xml:lang="zh-CN">选择优先级；数值较高者优先，相同时采用最近注册的规则。</para>
        /// </param>
        /// <param name="visibleWhenUnplayable">
        ///     <para xml:lang="en">
        ///         Whether to show the outline during combat when the vanilla holder would hide its highlight.
        ///     </para>
        ///     <para xml:lang="zh-CN">战斗中原版手牌容器会隐藏高亮时，是否仍显示描边。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A typed rule set containing the fixed-color rule.</para>
        ///     <para xml:lang="zh-CN">包含该固定颜色规则的泛型规则集。</para>
        /// </returns>
        public static ModCardHandOutlineRules<TCard> Fixed<TCard>(
            Func<TCard, bool> when,
            Color color,
            int priority = 0,
            bool visibleWhenUnplayable = false)
            where TCard : CardModel
        {
            return ModCardHandOutlineRules<TCard>.Fixed(when, color, priority, visibleWhenUnplayable);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a rule set containing one color-resolving rule.</para>
        ///     <para xml:lang="zh-CN">创建包含一条颜色解析规则的规则集。</para>
        /// </summary>
        /// <param name="colorWhen">
        ///     <para xml:lang="en">
        ///         Resolver returning the outline color, or <see langword="null" /> when the rule does not match.
        ///     </para>
        ///     <para xml:lang="zh-CN">返回描边颜色的解析器；规则不匹配时返回 <see langword="null" />。</para>
        /// </param>
        /// <param name="priority">
        ///     <para xml:lang="en">Selection priority. Higher values win; ties favor the most recently registered rule.</para>
        ///     <para xml:lang="zh-CN">选择优先级；数值较高者优先，相同时采用最近注册的规则。</para>
        /// </param>
        /// <param name="visibleWhenUnplayable">
        ///     <para xml:lang="en">
        ///         Whether to show the outline during combat when the vanilla holder would hide its highlight.
        ///     </para>
        ///     <para xml:lang="zh-CN">战斗中原版手牌容器会隐藏高亮时，是否仍显示描边。</para>
        /// </param>
        /// <param name="refreshEveryFrame">
        ///     <para xml:lang="en">Whether to evaluate and apply the rule every process frame.</para>
        ///     <para xml:lang="zh-CN">是否在每个处理帧评估并应用规则。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A rule set containing the color-resolving rule.</para>
        ///     <para xml:lang="zh-CN">包含该颜色解析规则的规则集。</para>
        /// </returns>
        public static ModCardHandOutlineRules Switch(
            Func<CardModel, Color?> colorWhen,
            int priority = 0,
            bool visibleWhenUnplayable = false,
            bool refreshEveryFrame = true)
        {
            return new(ModCardHandOutlineSwitchRule.Switch(colorWhen, priority, visibleWhenUnplayable,
                refreshEveryFrame));
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a typed rule set containing one color-resolving rule.</para>
        ///     <para xml:lang="zh-CN">创建包含一条颜色解析规则的泛型规则集。</para>
        /// </summary>
        /// <typeparam name="TCard">
        ///     <para xml:lang="en">Card model type accepted by the color resolver.</para>
        ///     <para xml:lang="zh-CN">颜色解析器接受的卡牌模型类型。</para>
        /// </typeparam>
        /// <param name="colorWhen">
        ///     <para xml:lang="en">
        ///         Typed resolver returning the outline color, or <see langword="null" /> when the rule does not match.
        ///     </para>
        ///     <para xml:lang="zh-CN">返回描边颜色的泛型解析器；规则不匹配时返回 <see langword="null" />。</para>
        /// </param>
        /// <param name="priority">
        ///     <para xml:lang="en">Selection priority. Higher values win; ties favor the most recently registered rule.</para>
        ///     <para xml:lang="zh-CN">选择优先级；数值较高者优先，相同时采用最近注册的规则。</para>
        /// </param>
        /// <param name="visibleWhenUnplayable">
        ///     <para xml:lang="en">
        ///         Whether to show the outline during combat when the vanilla holder would hide its highlight.
        ///     </para>
        ///     <para xml:lang="zh-CN">战斗中原版手牌容器会隐藏高亮时，是否仍显示描边。</para>
        /// </param>
        /// <param name="refreshEveryFrame">
        ///     <para xml:lang="en">Whether to evaluate and apply the rule every process frame.</para>
        ///     <para xml:lang="zh-CN">是否在每个处理帧评估并应用规则。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A typed rule set containing the color-resolving rule.</para>
        ///     <para xml:lang="zh-CN">包含该颜色解析规则的泛型规则集。</para>
        /// </returns>
        public static ModCardHandOutlineRules<TCard> Switch<TCard>(
            Func<TCard, Color?> colorWhen,
            int priority = 0,
            bool visibleWhenUnplayable = false,
            bool refreshEveryFrame = true)
            where TCard : CardModel
        {
            return ModCardHandOutlineRules<TCard>.Switch(colorWhen, priority, visibleWhenUnplayable,
                refreshEveryFrame);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a rule set containing one predicate-guarded dynamic-color rule.</para>
        ///     <para xml:lang="zh-CN">创建包含一条由谓词控制的动态颜色规则的规则集。</para>
        /// </summary>
        /// <param name="when">
        ///     <para xml:lang="en">Predicate determining whether the rule applies to a card.</para>
        ///     <para xml:lang="zh-CN">判断该规则是否适用于当前卡牌的谓词。</para>
        /// </param>
        /// <param name="colorWhen">
        ///     <para xml:lang="en">Color provider invoked when <paramref name="when" /> returns <see langword="true" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="when" /> 返回 <see langword="true" /> 时用于计算描边颜色的委托。</para>
        /// </param>
        /// <param name="priority">
        ///     <para xml:lang="en">Selection priority. Higher values win; ties favor the most recently registered rule.</para>
        ///     <para xml:lang="zh-CN">选择优先级；数值较高者优先，相同时采用最近注册的规则。</para>
        /// </param>
        /// <param name="visibleWhenUnplayable">
        ///     <para xml:lang="en">
        ///         Whether to show the outline during combat when the vanilla holder would hide its highlight.
        ///     </para>
        ///     <para xml:lang="zh-CN">战斗中原版手牌容器会隐藏高亮时，是否仍显示描边。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A rule set containing the dynamic-color rule.</para>
        ///     <para xml:lang="zh-CN">包含该动态颜色规则的规则集。</para>
        /// </returns>
        public static ModCardHandOutlineRules Dynamic(
            Func<CardModel, bool> when,
            Func<CardModel, Color> colorWhen,
            int priority = 0,
            bool visibleWhenUnplayable = false)
        {
            return new(ModCardHandOutlineSwitchRule.Dynamic(when, colorWhen, priority, visibleWhenUnplayable));
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a typed rule set containing one predicate-guarded dynamic-color rule.</para>
        ///     <para xml:lang="zh-CN">创建包含一条由谓词控制的动态颜色规则的泛型规则集。</para>
        /// </summary>
        /// <typeparam name="TCard">
        ///     <para xml:lang="en">Card model type accepted by the predicate and color provider.</para>
        ///     <para xml:lang="zh-CN">谓词和颜色提供器接受的卡牌模型类型。</para>
        /// </typeparam>
        /// <param name="when">
        ///     <para xml:lang="en">Typed predicate determining whether the rule applies to a card.</para>
        ///     <para xml:lang="zh-CN">判断该规则是否适用于当前卡牌的泛型谓词。</para>
        /// </param>
        /// <param name="colorWhen">
        ///     <para xml:lang="en">
        ///         Typed color provider invoked when <paramref name="when" /> returns <see langword="true" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">当 <paramref name="when" /> 返回 <see langword="true" /> 时用于计算描边颜色的泛型委托。</para>
        /// </param>
        /// <param name="priority">
        ///     <para xml:lang="en">Selection priority. Higher values win; ties favor the most recently registered rule.</para>
        ///     <para xml:lang="zh-CN">选择优先级；数值较高者优先，相同时采用最近注册的规则。</para>
        /// </param>
        /// <param name="visibleWhenUnplayable">
        ///     <para xml:lang="en">
        ///         Whether to show the outline during combat when the vanilla holder would hide its highlight.
        ///     </para>
        ///     <para xml:lang="zh-CN">战斗中原版手牌容器会隐藏高亮时，是否仍显示描边。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A typed rule set containing the dynamic-color rule.</para>
        ///     <para xml:lang="zh-CN">包含该动态颜色规则的泛型规则集。</para>
        /// </returns>
        public static ModCardHandOutlineRules<TCard> Dynamic<TCard>(
            Func<TCard, bool> when,
            Func<TCard, Color> colorWhen,
            int priority = 0,
            bool visibleWhenUnplayable = false)
            where TCard : CardModel
        {
            return ModCardHandOutlineRules<TCard>.Dynamic(when, colorWhen, priority, visibleWhenUnplayable);
        }

        internal IEnumerable<ModCardHandOutlineSwitchRule> Enumerate()
        {
            return _rules ?? [];
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Groups one or more hand-card outline rules typed for <typeparamref name="TCard" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         组合一条或多条适用于 <typeparamref name="TCard" /> 的泛型手牌描边规则。
    ///     </para>
    /// </summary>
    /// <typeparam name="TCard">
    ///     <para xml:lang="en">Card model type targeted by the contained rules.</para>
    ///     <para xml:lang="zh-CN">所包含规则针对的卡牌模型类型。</para>
    /// </typeparam>
    public readonly record struct ModCardHandOutlineRules<TCard> where TCard : CardModel
    {
        private readonly ModCardHandOutlineSwitchRule<TCard>[] _rules;

        /// <summary>
        ///     <para xml:lang="en">Creates a typed rule set from the supplied rules.</para>
        ///     <para xml:lang="zh-CN">使用给定规则创建泛型规则集。</para>
        /// </summary>
        /// <param name="rules">
        ///     <para xml:lang="en">Typed outline rules to include in the rule set.</para>
        ///     <para xml:lang="zh-CN">要包含在规则集中的泛型描边规则。</para>
        /// </param>
        public ModCardHandOutlineRules(params ModCardHandOutlineSwitchRule<TCard>[] rules)
        {
            ArgumentNullException.ThrowIfNull(rules);
            _rules = [.. rules];
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a typed rule set from the supplied rules.</para>
        ///     <para xml:lang="zh-CN">使用给定规则创建泛型规则集。</para>
        /// </summary>
        /// <param name="rules">
        ///     <para xml:lang="en">Typed outline rules to include in the rule set.</para>
        ///     <para xml:lang="zh-CN">要包含在规则集中的泛型描边规则。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A typed rule set containing the supplied rules.</para>
        ///     <para xml:lang="zh-CN">包含给定规则的泛型规则集。</para>
        /// </returns>
        public static ModCardHandOutlineRules<TCard> Of(params ModCardHandOutlineSwitchRule<TCard>[] rules)
        {
            return new(rules);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a typed rule set containing one fixed-color rule.</para>
        ///     <para xml:lang="zh-CN">创建包含一条固定颜色规则的泛型规则集。</para>
        /// </summary>
        /// <param name="when">
        ///     <para xml:lang="en">Typed predicate determining whether the rule applies to a card.</para>
        ///     <para xml:lang="zh-CN">判断该规则是否适用于当前卡牌的泛型谓词。</para>
        /// </param>
        /// <param name="color">
        ///     <para xml:lang="en">Fixed outline color applied when <paramref name="when" /> matches.</para>
        ///     <para xml:lang="zh-CN"><paramref name="when" /> 匹配时应用的固定描边颜色。</para>
        /// </param>
        /// <param name="priority">
        ///     <para xml:lang="en">Selection priority. Higher values win; ties favor the most recently registered rule.</para>
        ///     <para xml:lang="zh-CN">选择优先级；数值较高者优先，相同时采用最近注册的规则。</para>
        /// </param>
        /// <param name="visibleWhenUnplayable">
        ///     <para xml:lang="en">
        ///         Whether to show the outline during combat when the vanilla holder would hide its highlight.
        ///     </para>
        ///     <para xml:lang="zh-CN">战斗中原版手牌容器会隐藏高亮时，是否仍显示描边。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A typed rule set containing the fixed-color rule.</para>
        ///     <para xml:lang="zh-CN">包含该固定颜色规则的泛型规则集。</para>
        /// </returns>
        public static ModCardHandOutlineRules<TCard> Fixed(
            Func<TCard, bool> when,
            Color color,
            int priority = 0,
            bool visibleWhenUnplayable = false)
        {
            return new(ModCardHandOutlineSwitchRule<TCard>.Fixed(when, color, priority, visibleWhenUnplayable));
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a typed rule set containing one color-resolving rule.</para>
        ///     <para xml:lang="zh-CN">创建包含一条颜色解析规则的泛型规则集。</para>
        /// </summary>
        /// <param name="colorWhen">
        ///     <para xml:lang="en">
        ///         Typed resolver returning the outline color, or <see langword="null" /> when the rule does not match.
        ///     </para>
        ///     <para xml:lang="zh-CN">返回描边颜色的泛型解析器；规则不匹配时返回 <see langword="null" />。</para>
        /// </param>
        /// <param name="priority">
        ///     <para xml:lang="en">Selection priority. Higher values win; ties favor the most recently registered rule.</para>
        ///     <para xml:lang="zh-CN">选择优先级；数值较高者优先，相同时采用最近注册的规则。</para>
        /// </param>
        /// <param name="visibleWhenUnplayable">
        ///     <para xml:lang="en">
        ///         Whether to show the outline during combat when the vanilla holder would hide its highlight.
        ///     </para>
        ///     <para xml:lang="zh-CN">战斗中原版手牌容器会隐藏高亮时，是否仍显示描边。</para>
        /// </param>
        /// <param name="refreshEveryFrame">
        ///     <para xml:lang="en">Whether to evaluate and apply the rule every process frame.</para>
        ///     <para xml:lang="zh-CN">是否在每个处理帧评估并应用规则。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A typed rule set containing the color-resolving rule.</para>
        ///     <para xml:lang="zh-CN">包含该颜色解析规则的泛型规则集。</para>
        /// </returns>
        public static ModCardHandOutlineRules<TCard> Switch(
            Func<TCard, Color?> colorWhen,
            int priority = 0,
            bool visibleWhenUnplayable = false,
            bool refreshEveryFrame = true)
        {
            return new(ModCardHandOutlineSwitchRule<TCard>.Switch(
                colorWhen,
                priority,
                visibleWhenUnplayable,
                refreshEveryFrame));
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a typed rule set containing one predicate-guarded dynamic-color rule.</para>
        ///     <para xml:lang="zh-CN">创建包含一条由谓词控制的动态颜色规则的泛型规则集。</para>
        /// </summary>
        /// <param name="when">
        ///     <para xml:lang="en">Typed predicate determining whether the rule applies to a card.</para>
        ///     <para xml:lang="zh-CN">判断该规则是否适用于当前卡牌的泛型谓词。</para>
        /// </param>
        /// <param name="colorWhen">
        ///     <para xml:lang="en">
        ///         Typed color provider invoked when <paramref name="when" /> returns <see langword="true" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">当 <paramref name="when" /> 返回 <see langword="true" /> 时用于计算描边颜色的泛型委托。</para>
        /// </param>
        /// <param name="priority">
        ///     <para xml:lang="en">Selection priority. Higher values win; ties favor the most recently registered rule.</para>
        ///     <para xml:lang="zh-CN">选择优先级；数值较高者优先，相同时采用最近注册的规则。</para>
        /// </param>
        /// <param name="visibleWhenUnplayable">
        ///     <para xml:lang="en">
        ///         Whether to show the outline during combat when the vanilla holder would hide its highlight.
        ///     </para>
        ///     <para xml:lang="zh-CN">战斗中原版手牌容器会隐藏高亮时，是否仍显示描边。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A typed rule set containing the dynamic-color rule.</para>
        ///     <para xml:lang="zh-CN">包含该动态颜色规则的泛型规则集。</para>
        /// </returns>
        public static ModCardHandOutlineRules<TCard> Dynamic(
            Func<TCard, bool> when,
            Func<TCard, Color> colorWhen,
            int priority = 0,
            bool visibleWhenUnplayable = false)
        {
            return new(ModCardHandOutlineSwitchRule<TCard>.Dynamic(when, colorWhen, priority, visibleWhenUnplayable));
        }

        /// <summary>
        ///     <para xml:lang="en">Converts typed rules to the untyped registry representation.</para>
        ///     <para xml:lang="zh-CN">将泛型规则集转换为注册表使用的非泛型表示。</para>
        /// </summary>
        /// <param name="rules">
        ///     <para xml:lang="en">Typed rule set to convert.</para>
        ///     <para xml:lang="zh-CN">要转换的泛型规则集。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An equivalent untyped rule set.</para>
        ///     <para xml:lang="zh-CN">等效的非泛型规则集。</para>
        /// </returns>
        public static implicit operator ModCardHandOutlineRules(ModCardHandOutlineRules<TCard> rules)
        {
            return rules.ToUntyped();
        }

        internal ModCardHandOutlineRules ToUntyped()
        {
            return ModCardHandOutlineRules.Of([.. (_rules ?? []).Select(static rule => rule.ToUntyped())]);
        }
    }
}

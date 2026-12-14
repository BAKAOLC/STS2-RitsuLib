using Godot;
using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.Scaffolding.Cards.HandOutline
{
    /// <summary>
    ///     <para xml:lang="en">Defines an untyped hand-card outline rule.</para>
    ///     <para xml:lang="zh-CN">定义非泛型手牌描边规则。</para>
    /// </summary>
    /// <param name="ColorWhen">
    ///     <para xml:lang="en">
    ///         Returns the outline color, or <see langword="null" /> when the rule does not match.
    ///     </para>
    ///     <para xml:lang="zh-CN">返回描边颜色；规则不匹配时返回 <see langword="null" />。</para>
    /// </param>
    /// <param name="Priority">
    ///     <para xml:lang="en">
    ///         Selection priority. Higher values win; ties favor the most recently registered rule.
    ///     </para>
    ///     <para xml:lang="zh-CN">选择优先级；值较高者优先，相同时采用最近注册的规则。</para>
    /// </param>
    /// <param name="VisibleWhenUnplayable">
    ///     <para xml:lang="en">
    ///         Whether to show the outline during combat when the vanilla holder would hide its highlight.
    ///     </para>
    ///     <para xml:lang="zh-CN">战斗中原版手牌容器会隐藏高亮时，是否仍显示描边。</para>
    /// </param>
    /// <param name="RefreshEveryFrame">
    ///     <para xml:lang="en">Whether to evaluate and apply the rule every process frame.</para>
    ///     <para xml:lang="zh-CN">是否在每个处理帧评估并应用规则。</para>
    /// </param>
    public readonly record struct ModCardHandOutlineSwitchRule(
        Func<CardModel, Color?> ColorWhen,
        int Priority = 0,
        bool VisibleWhenUnplayable = false,
        bool RefreshEveryFrame = true)
    {
        /// <summary>
        ///     <para xml:lang="en">Creates a rule from a color resolver.</para>
        ///     <para xml:lang="zh-CN">使用颜色解析器创建规则。</para>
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
        ///     <para xml:lang="en">An untyped outline rule backed by <paramref name="colorWhen" />.</para>
        ///     <para xml:lang="zh-CN">由 <paramref name="colorWhen" /> 驱动的非泛型描边规则。</para>
        /// </returns>
        public static ModCardHandOutlineSwitchRule Switch(
            Func<CardModel, Color?> colorWhen,
            int priority = 0,
            bool visibleWhenUnplayable = false,
            bool refreshEveryFrame = true)
        {
            ArgumentNullException.ThrowIfNull(colorWhen);
            return new(colorWhen, priority, visibleWhenUnplayable, refreshEveryFrame);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a rule typed for <typeparamref name="TCard" /> from a color resolver.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用颜色解析器创建适用于 <typeparamref name="TCard" /> 的泛型规则。
        ///     </para>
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
        ///     <para xml:lang="en">A typed outline rule backed by <paramref name="colorWhen" />.</para>
        ///     <para xml:lang="zh-CN">由 <paramref name="colorWhen" /> 驱动的泛型描边规则。</para>
        /// </returns>
        public static ModCardHandOutlineSwitchRule<TCard> Switch<TCard>(
            Func<TCard, Color?> colorWhen,
            int priority = 0,
            bool visibleWhenUnplayable = false,
            bool refreshEveryFrame = true)
            where TCard : CardModel
        {
            return ModCardHandOutlineSwitchRule<TCard>.Switch(
                colorWhen,
                priority,
                visibleWhenUnplayable,
                refreshEveryFrame);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a fixed-color rule guarded by a predicate, with per-frame refresh disabled.</para>
        ///     <para xml:lang="zh-CN">创建由谓词控制的固定颜色规则，默认不启用逐帧刷新。</para>
        /// </summary>
        /// <param name="when">
        ///     <para xml:lang="en">Predicate determining whether the rule applies to a card.</para>
        ///     <para xml:lang="zh-CN">判断该规则是否适用于当前卡牌的谓词。</para>
        /// </param>
        /// <param name="color">
        ///     <para xml:lang="en">Fixed outline color applied when <paramref name="when" /> returns <see langword="true" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="when" /> 返回 <see langword="true" /> 时应用的固定描边颜色。</para>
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
        ///     <para xml:lang="en">An untyped fixed-color outline rule.</para>
        ///     <para xml:lang="zh-CN">非泛型固定颜色描边规则。</para>
        /// </returns>
        public static ModCardHandOutlineSwitchRule Fixed(
            Func<CardModel, bool> when,
            Color color,
            int priority = 0,
            bool visibleWhenUnplayable = false)
        {
            ArgumentNullException.ThrowIfNull(when);
            return new(card => when(card) ? color : null, priority, visibleWhenUnplayable, false);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a fixed-color rule typed for <typeparamref name="TCard" /> and guarded by a predicate, with
        ///         per-frame refresh disabled.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <typeparamref name="TCard" /> 创建由谓词控制的泛型固定颜色规则，默认不启用逐帧刷新。
        ///     </para>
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
        ///     <para xml:lang="en">Fixed outline color applied when <paramref name="when" /> returns <see langword="true" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="when" /> 返回 <see langword="true" /> 时应用的固定描边颜色。</para>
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
        ///     <para xml:lang="en">A typed fixed-color outline rule.</para>
        ///     <para xml:lang="zh-CN">泛型固定颜色描边规则。</para>
        /// </returns>
        public static ModCardHandOutlineSwitchRule<TCard> Fixed<TCard>(
            Func<TCard, bool> when,
            Color color,
            int priority = 0,
            bool visibleWhenUnplayable = false)
            where TCard : CardModel
        {
            return ModCardHandOutlineSwitchRule<TCard>.Fixed(when, color, priority, visibleWhenUnplayable);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a dynamic-color rule guarded by a predicate.</para>
        ///     <para xml:lang="zh-CN">创建由谓词控制的动态颜色规则。</para>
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
        ///     <para xml:lang="en">An untyped dynamic-color outline rule with per-frame refresh enabled.</para>
        ///     <para xml:lang="zh-CN">启用了逐帧刷新的非泛型动态颜色描边规则。</para>
        /// </returns>
        public static ModCardHandOutlineSwitchRule Dynamic(
            Func<CardModel, bool> when,
            Func<CardModel, Color> colorWhen,
            int priority = 0,
            bool visibleWhenUnplayable = false)
        {
            ArgumentNullException.ThrowIfNull(when);
            ArgumentNullException.ThrowIfNull(colorWhen);
            return new(card => when(card) ? colorWhen(card) : null, priority, visibleWhenUnplayable);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a dynamic-color rule typed for <typeparamref name="TCard" /> and guarded by a predicate.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <typeparamref name="TCard" /> 创建由谓词控制的泛型动态颜色规则。
        ///     </para>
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
        ///     <para xml:lang="en">A typed dynamic-color outline rule with per-frame refresh enabled.</para>
        ///     <para xml:lang="zh-CN">启用了逐帧刷新的泛型动态颜色描边规则。</para>
        /// </returns>
        public static ModCardHandOutlineSwitchRule<TCard> Dynamic<TCard>(
            Func<TCard, bool> when,
            Func<TCard, Color> colorWhen,
            int priority = 0,
            bool visibleWhenUnplayable = false)
            where TCard : CardModel
        {
            return ModCardHandOutlineSwitchRule<TCard>.Dynamic(when, colorWhen, priority, visibleWhenUnplayable);
        }

        internal Color? ResolveColor(CardModel card)
        {
            return ColorWhen(card);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Defines a hand-card outline rule typed for <typeparamref name="TCard" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">定义适用于 <typeparamref name="TCard" /> 的泛型手牌描边规则。</para>
    /// </summary>
    /// <typeparam name="TCard">
    ///     <para xml:lang="en">Card model type accepted by the resolver.</para>
    ///     <para xml:lang="zh-CN">解析器接受的卡牌模型类型。</para>
    /// </typeparam>
    /// <param name="ColorWhen">
    ///     <para xml:lang="en">
    ///         Returns the outline color, or <see langword="null" /> when the rule does not match.
    ///     </para>
    ///     <para xml:lang="zh-CN">返回描边颜色；规则不匹配时返回 <see langword="null" />。</para>
    /// </param>
    /// <param name="Priority">
    ///     <para xml:lang="en">
    ///         Selection priority. Higher values win; ties favor the most recently registered rule.
    ///     </para>
    ///     <para xml:lang="zh-CN">选择优先级；值较高者优先，相同时采用最近注册的规则。</para>
    /// </param>
    /// <param name="VisibleWhenUnplayable">
    ///     <para xml:lang="en">
    ///         Whether to show the outline during combat when the vanilla holder would hide its highlight.
    ///     </para>
    ///     <para xml:lang="zh-CN">战斗中原版手牌容器会隐藏高亮时，是否仍显示描边。</para>
    /// </param>
    /// <param name="RefreshEveryFrame">
    ///     <para xml:lang="en">Whether to evaluate and apply the rule every process frame.</para>
    ///     <para xml:lang="zh-CN">是否在每个处理帧评估并应用规则。</para>
    /// </param>
    public readonly record struct ModCardHandOutlineSwitchRule<TCard>(
        Func<TCard, Color?> ColorWhen,
        int Priority = 0,
        bool VisibleWhenUnplayable = false,
        bool RefreshEveryFrame = true)
        where TCard : CardModel
    {
        /// <summary>
        ///     <para xml:lang="en">Creates a typed rule from a color resolver.</para>
        ///     <para xml:lang="zh-CN">使用颜色解析器创建泛型规则。</para>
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
        ///     <para xml:lang="en">A typed outline rule backed by <paramref name="colorWhen" />.</para>
        ///     <para xml:lang="zh-CN">由 <paramref name="colorWhen" /> 驱动的泛型描边规则。</para>
        /// </returns>
        public static ModCardHandOutlineSwitchRule<TCard> Switch(
            Func<TCard, Color?> colorWhen,
            int priority = 0,
            bool visibleWhenUnplayable = false,
            bool refreshEveryFrame = true)
        {
            ArgumentNullException.ThrowIfNull(colorWhen);
            return new(colorWhen, priority, visibleWhenUnplayable, refreshEveryFrame);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a fixed-color rule guarded by a typed predicate, with per-frame refresh disabled.
        ///     </para>
        ///     <para xml:lang="zh-CN">创建由泛型谓词控制的固定颜色规则，默认不启用逐帧刷新。</para>
        /// </summary>
        /// <param name="when">
        ///     <para xml:lang="en">Typed predicate determining whether the rule applies to a card.</para>
        ///     <para xml:lang="zh-CN">判断该规则是否适用于当前卡牌的泛型谓词。</para>
        /// </param>
        /// <param name="color">
        ///     <para xml:lang="en">Fixed outline color applied when <paramref name="when" /> returns <see langword="true" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="when" /> 返回 <see langword="true" /> 时应用的固定描边颜色。</para>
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
        ///     <para xml:lang="en">A typed fixed-color outline rule.</para>
        ///     <para xml:lang="zh-CN">泛型固定颜色描边规则。</para>
        /// </returns>
        public static ModCardHandOutlineSwitchRule<TCard> Fixed(
            Func<TCard, bool> when,
            Color color,
            int priority = 0,
            bool visibleWhenUnplayable = false)
        {
            ArgumentNullException.ThrowIfNull(when);
            return new(card => when(card) ? color : null, priority, visibleWhenUnplayable, false);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a dynamic-color rule guarded by a typed predicate.</para>
        ///     <para xml:lang="zh-CN">创建由泛型谓词控制的动态颜色规则。</para>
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
        ///     <para xml:lang="en">A typed dynamic-color outline rule with per-frame refresh enabled.</para>
        ///     <para xml:lang="zh-CN">启用了逐帧刷新的泛型动态颜色描边规则。</para>
        /// </returns>
        public static ModCardHandOutlineSwitchRule<TCard> Dynamic(
            Func<TCard, bool> when,
            Func<TCard, Color> colorWhen,
            int priority = 0,
            bool visibleWhenUnplayable = false)
        {
            ArgumentNullException.ThrowIfNull(when);
            ArgumentNullException.ThrowIfNull(colorWhen);
            return new(card => when(card) ? colorWhen(card) : null, priority, visibleWhenUnplayable);
        }

        /// <summary>
        ///     <para xml:lang="en">Converts a typed rule to the untyped registry representation.</para>
        ///     <para xml:lang="zh-CN">将泛型规则转换为注册表使用的非泛型表示。</para>
        /// </summary>
        /// <param name="rule">
        ///     <para xml:lang="en">Typed outline rule to convert.</para>
        ///     <para xml:lang="zh-CN">要转换的泛型描边规则。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An equivalent untyped outline rule.</para>
        ///     <para xml:lang="zh-CN">等效的非泛型描边规则。</para>
        /// </returns>
        public static implicit operator ModCardHandOutlineSwitchRule(ModCardHandOutlineSwitchRule<TCard> rule)
        {
            return rule.ToUntyped();
        }

        internal ModCardHandOutlineSwitchRule ToUntyped()
        {
            ArgumentNullException.ThrowIfNull(ColorWhen);
            var colorWhen = ColorWhen;
            return new(
                card => card is TCard typed ? colorWhen(typed) : null,
                Priority,
                VisibleWhenUnplayable,
                RefreshEveryFrame);
        }
    }
}

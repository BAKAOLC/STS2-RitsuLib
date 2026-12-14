using Godot;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Scaffolding.Cards.HandOutline;

namespace STS2RitsuLib.Content
{
    public sealed partial class ModContentRegistry
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers in-hand outline color rules for <typeparamref name="TCard" />. The highest-priority
        ///         matching rule wins.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <typeparamref name="TCard" /> 注册手牌描边颜色规则。优先级最高的匹配规则生效。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCard">
        ///     <para xml:lang="en">Concrete <see cref="CardModel" /> type to attach the outline rules to.</para>
        ///     <para xml:lang="zh-CN">要附加描边规则的具体 <see cref="CardModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="rules">
        ///     <para xml:lang="en">Rule collection defining in-hand outline colors for <typeparamref name="TCard" />.</para>
        ///     <para xml:lang="zh-CN">定义 <typeparamref name="TCard" /> 手牌描边颜色的规则集合。</para>
        /// </param>
        public void RegisterCardHandOutline<TCard>(ModCardHandOutlineRules<TCard> rules) where TCard : CardModel
        {
            EnsureMutable("register card hand outline rules");
            ModCardHandOutlineRegistry.Register(rules);
        }

        /// <summary>
        ///     <para xml:lang="en">Registers one in-hand outline rule for <typeparamref name="TCard" />.</para>
        ///     <para xml:lang="zh-CN">为 <typeparamref name="TCard" /> 注册一条手牌描边规则。</para>
        /// </summary>
        /// <typeparam name="TCard">
        ///     <para xml:lang="en">Concrete <see cref="CardModel" /> type to attach the outline rule to.</para>
        ///     <para xml:lang="zh-CN">要附加描边规则的具体 <see cref="CardModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="rule">
        ///     <para xml:lang="en">The switch rule to register.</para>
        ///     <para xml:lang="zh-CN">要注册的手牌描边切换规则。</para>
        /// </param>
        public void RegisterCardHandOutline<TCard>(ModCardHandOutlineSwitchRule<TCard> rule) where TCard : CardModel
        {
            EnsureMutable("register card hand outline rule");
            ModCardHandOutlineRegistry.Register(rule);
        }

        /// <summary>
        ///     <para xml:lang="en">Registers multiple in-hand outline rules for <typeparamref name="TCard" />.</para>
        ///     <para xml:lang="zh-CN">为 <typeparamref name="TCard" /> 注册多条手牌描边规则。</para>
        /// </summary>
        /// <typeparam name="TCard">
        ///     <para xml:lang="en">Concrete <see cref="CardModel" /> type to attach the outline rules to.</para>
        ///     <para xml:lang="zh-CN">要附加描边规则的具体 <see cref="CardModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="rules">
        ///     <para xml:lang="en">The switch rules to register.</para>
        ///     <para xml:lang="zh-CN">要注册的手牌描边切换规则数组。</para>
        /// </param>
        public void RegisterCardHandOutline<TCard>(params ModCardHandOutlineSwitchRule<TCard>[] rules)
            where TCard : CardModel
        {
            RegisterCardHandOutline(ModCardHandOutlineRules<TCard>.Of(rules));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers an in-hand outline resolver for <typeparamref name="TCard" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <typeparamref name="TCard" /> 注册手牌描边解析器。</para>
        /// </summary>
        /// <typeparam name="TCard">
        ///     <para xml:lang="en">Concrete <see cref="CardModel" /> type to attach the outline resolver to.</para>
        ///     <para xml:lang="zh-CN">要附加描边解析器的具体 <see cref="CardModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="colorWhen">
        ///     <para xml:lang="en">
        ///         Returns the outline color for a card instance, or <see langword="null" /> when the rule does not match.
        ///     </para>
        ///     <para xml:lang="zh-CN">返回卡牌实例的描边颜色；规则不匹配时返回 <see langword="null" />。</para>
        /// </param>
        /// <param name="priority">
        ///     <para xml:lang="en">
        ///         Selection priority. Higher values win; ties favor the most recently registered rule.
        ///     </para>
        ///     <para xml:lang="zh-CN">选择优先级；值较高者优先，相同时采用最近注册的规则。</para>
        /// </param>
        /// <param name="visibleWhenUnplayable">
        ///     <para xml:lang="en">
        ///         Whether to show the outline during combat when the vanilla card holder would hide its highlight.
        ///     </para>
        ///     <para xml:lang="zh-CN">战斗中原版手牌容器会隐藏高亮时，是否仍显示描边。</para>
        /// </param>
        /// <param name="refreshEveryFrame">
        ///     <para xml:lang="en">
        ///         Whether to re-evaluate and apply the outline rule on every process frame.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         是否在每个处理帧重新评估并应用此描边规则。
        ///     </para>
        /// </param>
        public void RegisterCardHandOutline<TCard>(
            Func<TCard, Color?> colorWhen,
            int priority = 0,
            bool visibleWhenUnplayable = false,
            bool refreshEveryFrame = true)
            where TCard : CardModel
        {
            RegisterCardHandOutline(ModCardHandOutlineSwitchRule<TCard>.Switch(
                colorWhen,
                priority,
                visibleWhenUnplayable,
                refreshEveryFrame));
        }
    }
}

using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.Scaffolding.Ancients.Options
{
    /// <summary>
    ///     <para xml:lang="en">Describes additional choices to append to an Ancient's initial option list.</para>
    ///     <para xml:lang="zh-CN">描述要追加到先古之民初始选项列表中的额外选项。</para>
    /// </summary>
    public sealed class ModAncientOptionRule
    {
        /// <summary>
        ///     <para xml:lang="en">Creates a rule with the specified option factory.</para>
        ///     <para xml:lang="zh-CN">使用指定的选项工厂创建规则。</para>
        /// </summary>
        /// <param name="optionFactory">
        ///     <para xml:lang="en">
        ///         Produces zero or more <see cref="EventOption" /> instances to append for the current Ancient instance.
        ///     </para>
        ///     <para xml:lang="zh-CN">为当前先古之民实例生成零个或多个要追加的 <see cref="EventOption" /> 实例。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="optionFactory" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="optionFactory" /> 为 <see langword="null" />。</para>
        /// </exception>
        public ModAncientOptionRule(Func<AncientEventModel, IEnumerable<EventOption>> optionFactory)
        {
            ArgumentNullException.ThrowIfNull(optionFactory);
            OptionFactory = optionFactory;
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the factory delegate that produces options to append for a matching Ancient instance.</para>
        ///     <para xml:lang="zh-CN">获取为匹配的先古之民实例生成待追加选项的工厂委托。</para>
        /// </summary>
        public Func<AncientEventModel, IEnumerable<EventOption>> OptionFactory { get; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets or initializes an optional predicate evaluated before <see cref="OptionFactory" /> runs. When
        ///         <see langword="null" />, the rule always applies.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取或初始化在调用 <see cref="OptionFactory" /> 前评估的可选条件谓词；为 <see langword="null" /> 时规则始终生效。
        ///     </para>
        /// </summary>
        public Func<AncientEventModel, bool>? Condition { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets or initializes the rule priority. Higher-priority rules run first, and ties preserve registration
        ///         order. Defaults to <c>0</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取或初始化规则优先级。优先级较高的规则先运行，优先级相同时保持注册顺序，默认为 <c>0</c>。</para>
        /// </summary>
        public int Priority { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets or initializes whether to skip generated options whose non-empty <see cref="EventOption.TextKey" />
        ///         already exists in the option list. Defaults to <see langword="true" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取或初始化是否跳过非空 <see cref="EventOption.TextKey" /> 已存在于选项列表中的生成选项，默认为
        ///         <see langword="true" />。
        ///     </para>
        /// </summary>
        public bool SkipDuplicateTextKeys { get; init; } = true;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a rule whose factory produces at most one option for each matching Ancient instance.
        ///     </para>
        ///     <para xml:lang="zh-CN">创建一个选项工厂为每个匹配的先古之民实例至多返回一个选项的规则。</para>
        /// </summary>
        /// <param name="optionFactory">
        ///     <para xml:lang="en">
        ///         Produces a single <see cref="EventOption" /> to append, or <see langword="null" /> to append nothing.
        ///     </para>
        ///     <para xml:lang="zh-CN">生成要追加的单个 <see cref="EventOption" />；返回 <see langword="null" /> 时不追加任何选项。</para>
        /// </param>
        /// <param name="condition">
        ///     <para xml:lang="en">
        ///         Optional predicate evaluated before <paramref name="optionFactory" /> runs, or <see langword="null" /> to
        ///         always apply.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在调用 <paramref name="optionFactory" /> 前评估的可选条件谓词；为 <see langword="null" /> 时始终生效。
        ///     </para>
        /// </param>
        /// <param name="priority">
        ///     <para xml:lang="en">Rule priority; higher values run first and ties preserve registration order.</para>
        ///     <para xml:lang="zh-CN">规则优先级；数值越大越先运行，相同时保持注册顺序。</para>
        /// </param>
        /// <param name="skipDuplicateTextKeys">
        ///     <para xml:lang="en">
        ///         Whether to skip the generated option when its non-empty <see cref="EventOption.TextKey" /> already exists
        ///         in the option list.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当生成选项的非空 <see cref="EventOption.TextKey" /> 已存在于选项列表中时，是否跳过该选项。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A new <see cref="ModAncientOptionRule" /> configured with the specified single-option factory and settings.
        ///     </para>
        ///     <para xml:lang="zh-CN">使用指定单选项工厂和配置创建的新 <see cref="ModAncientOptionRule" />。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="optionFactory" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="optionFactory" /> 为 <see langword="null" />。</para>
        /// </exception>
        public static ModAncientOptionRule Single(
            Func<AncientEventModel, EventOption?> optionFactory,
            Func<AncientEventModel, bool>? condition = null,
            int priority = 0,
            bool skipDuplicateTextKeys = true)
        {
            ArgumentNullException.ThrowIfNull(optionFactory);

            return new(ancient =>
            {
                var option = optionFactory(ancient);
                return option == null ? [] : [option];
            })
            {
                Condition = condition,
                Priority = priority,
                SkipDuplicateTextKeys = skipDuplicateTextKeys,
            };
        }
    }
}

using MegaCrit.Sts2.Core.Timeline;

namespace STS2RitsuLib.Timeline
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Collects ordered epoch CLR types for each concrete <see cref="StoryModel" /> type.
    ///         <see cref="ModTimelineRegistry.RegisterStoryEpoch{TStory,TEpoch}" /> adds entries, and
    ///         <see cref="Scaffolding.ModStoryTemplate" /> reads them instead of using a hard-coded type list.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为每个具体 <see cref="StoryModel" /> 类型收集有序的历史节点 CLR 类型。
    ///         <see cref="ModTimelineRegistry.RegisterStoryEpoch{TStory,TEpoch}" /> 会添加条目，
    ///         <see cref="Scaffolding.ModStoryTemplate" /> 则读取这些条目，而非使用硬编码的类型列表。
    ///     </para>
    /// </summary>
    public static class ModStoryEpochBindings
    {
        private static readonly Lock Sync = new();

        private static readonly Dictionary<Type, List<Type>> StoryToEpochs = [];

        private static readonly Dictionary<Type, Type> EpochToStory = [];

        private static bool _frozen;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Appends <paramref name="epochType" /> to <paramref name="storyType" />'s column in registration order.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         按注册顺序将 <paramref name="epochType" /> 追加到 <paramref name="storyType" /> 的列中。
        ///     </para>
        /// </summary>
        /// <param name="storyType">
        ///     <para xml:lang="en">
        ///         Closed concrete <see cref="StoryModel" /> subtype with a public parameterless constructor.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         具有公共无参构造函数的封闭具体 <see cref="StoryModel" /> 子类型。
        ///     </para>
        /// </param>
        /// <param name="epochType">
        ///     <para xml:lang="en">
        ///         Closed concrete <see cref="EpochModel" /> subtype with a public parameterless constructor.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         具有公共无参构造函数的封闭具体 <see cref="EpochModel" /> 子类型。
        ///     </para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">
        ///         <paramref name="storyType" /> or <paramref name="epochType" /> is <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="storyType" /> 或 <paramref name="epochType" /> 为 <see langword="null" />。
        ///     </para>
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <paramref name="storyType" /> is not a valid concrete <see cref="StoryModel" /> subtype, or
        ///         <paramref name="epochType" /> is not a valid concrete <see cref="EpochModel" /> subtype.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="storyType" /> 不是有效的具体 <see cref="StoryModel" /> 子类型，或
        ///         <paramref name="epochType" /> 不是有效的具体 <see cref="EpochModel" /> 子类型。
        ///     </para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         Registration is frozen, the epoch is already present in this story, or the epoch belongs to another story.
        ///     </para>
        ///     <para xml:lang="zh-CN">注册已被冻结、该历史节点已存在于此故事中，或该历史节点已属于另一个故事。</para>
        /// </exception>
        public static void Append(Type storyType, Type epochType)
        {
            ArgumentNullException.ThrowIfNull(storyType);
            ArgumentNullException.ThrowIfNull(epochType);

            if (!typeof(StoryModel).IsAssignableFrom(storyType) ||
                storyType.IsAbstract ||
                storyType.IsInterface ||
                storyType.ContainsGenericParameters ||
                storyType.GetConstructor(Type.EmptyTypes) == null)
                throw new ArgumentException(
                    $"Type '{storyType.FullName}' must be a closed concrete StoryModel subtype with a public " +
                    "parameterless constructor.",
                    nameof(storyType));

            if (!typeof(EpochModel).IsAssignableFrom(epochType) ||
                epochType.IsAbstract ||
                epochType.IsInterface ||
                epochType.ContainsGenericParameters ||
                epochType.GetConstructor(Type.EmptyTypes) == null)
                throw new ArgumentException(
                    $"Type '{epochType.FullName}' must be a closed concrete EpochModel subtype with a public " +
                    "parameterless constructor.",
                    nameof(epochType));

            lock (Sync)
            {
                ThrowIfFrozen();

                if (EpochToStory.TryGetValue(epochType, out var owner) && owner != storyType)
                    throw new InvalidOperationException(
                        $"Epoch type '{epochType.Name}' is already bound to story '{owner.Name}'; cannot bind to '{storyType.Name}'.");

                if (!StoryToEpochs.TryGetValue(storyType, out var list)) list = [];

                if (list.Contains(epochType))
                    throw new InvalidOperationException(
                        $"Epoch type '{epochType.Name}' is already listed for story '{storyType.Name}'.");

                EpochToStory[epochType] = storyType;
                StoryToEpochs.TryAdd(storyType, list);
                list.Add(epochType);
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the ordered epoch types for a concrete story type, or an empty list when none are bound.
        ///     </para>
        ///     <para xml:lang="zh-CN">返回具体故事类型的有序历史节点类型；没有绑定时返回空列表。</para>
        /// </summary>
        /// <param name="storyConcreteType">
        ///     <para xml:lang="en">Concrete <see cref="StoryModel" /> CLR type whose bound epochs are queried.</para>
        ///     <para xml:lang="zh-CN">要查询绑定历史节点的具体 <see cref="StoryModel" /> CLR 类型。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A snapshot of bound <see cref="EpochModel" /> CLR types in registration order, or an empty list when
        ///         no epochs are bound to <paramref name="storyConcreteType" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         按注册顺序排列的已绑定 <see cref="EpochModel" /> CLR 类型快照；若未绑定任何历史节点，则返回空列表。
        ///     </para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="storyConcreteType" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="storyConcreteType" /> 为 <see langword="null" />。</para>
        /// </exception>
        public static IReadOnlyList<Type> GetOrderedEpochTypes(Type storyConcreteType)
        {
            ArgumentNullException.ThrowIfNull(storyConcreteType);

            lock (Sync)
            {
                return StoryToEpochs.TryGetValue(storyConcreteType, out var list)
                    ? list.ToArray()
                    : [];
            }
        }

        internal static void Freeze()
        {
            lock (Sync)
            {
                _frozen = true;
            }
        }

        private static void ThrowIfFrozen()
        {
            if (_frozen)
                throw new InvalidOperationException(
                    "Story–epoch bindings are frozen; register before model initialization.");
        }
    }
}

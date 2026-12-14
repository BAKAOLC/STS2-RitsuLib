namespace STS2RitsuLib.Combat.Ui.ExtraCornerAmountLabels
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Implement this on an <see cref="MegaCrit.Sts2.Core.MonsterMoves.Intents.AbstractIntent" /> subclass to
    ///         add plain-text badges to its <see cref="MegaCrit.Sts2.Core.Nodes.Combat.NIntent" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在 <see cref="MegaCrit.Sts2.Core.MonsterMoves.Intents.AbstractIntent" /> 子类上实现此接口，
    ///         可在对应的 <see cref="MegaCrit.Sts2.Core.Nodes.Combat.NIntent" /> 上添加纯文本角标。
    ///     </para>
    /// </summary>
    public interface IIntentExtraCornerAmountLabelsProvider
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the plain-text extra badges to render on the intent icon. Whitespace-only text, invalid corners,
        ///         and invalid custom bounds are ignored; each built-in corner uses only its first entry, while custom
        ///         entries may overlap with later entries drawn on top.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取要渲染在意图图标上的纯文本额外角标。仅含空白的文本、无效角落和无效自定义边界会被忽略；
        ///         每个内置角落只使用第一个条目，自定义条目可以重叠且后面的条目绘制在上层。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A non-null list of plain-text badge slots for the intent.</para>
        ///     <para xml:lang="zh-CN">该意图的非空纯文本角标条目列表。</para>
        /// </returns>
        IReadOnlyList<ExtraIconAmountLabelSlot> GetIntentExtraCornerAmountLabelSlots();
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides plain-text and rich-text intent badges. This interface takes precedence over
    ///         <see cref="IIntentExtraCornerAmountLabelsProvider" /> when both are implemented.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供纯文本和富文本意图角标。同时实现两个提供接口时，此接口优先于
    ///         <see cref="IIntentExtraCornerAmountLabelsProvider" />。
    ///     </para>
    /// </summary>
    public interface IIntentExtraCornerAmountLabelSpecsProvider
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the plain-text and rich-text extra badges to render on the intent icon under the same filtering
        ///         and ordering rules as
        ///         <see cref="IIntentExtraCornerAmountLabelsProvider.GetIntentExtraCornerAmountLabelSlots" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         获取要渲染在意图图标上的纯文本及富文本额外角标；筛选和顺序规则与
        ///         <see cref="IIntentExtraCornerAmountLabelsProvider.GetIntentExtraCornerAmountLabelSlots" /> 相同。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A non-null list of badge descriptions for the intent.</para>
        ///     <para xml:lang="zh-CN">该意图的非空角标描述列表。</para>
        /// </returns>
        IReadOnlyList<ExtraIconAmountLabelSpec> GetIntentExtraCornerAmountLabelSpecs();
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides optional invalidation for badge changes between the host's normal
    ///         <see cref="MegaCrit.Sts2.Core.Nodes.Combat.NIntent.UpdateVisuals" /> calls.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         当角标在宿主正常调用 <see cref="MegaCrit.Sts2.Core.Nodes.Combat.NIntent.UpdateVisuals" /> 的间隔内
    ///         发生变化时，提供可选的主动刷新通知。
    ///     </para>
    /// </summary>
    public interface IIntentExtraCornerAmountLabelsChangeSource
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Occurs on the Godot main thread when either provider's returned badges may have changed.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         任一提供接口返回的角标可能发生变化时，在 Godot 主线程上发生。
        ///     </para>
        /// </summary>
        event Action? IntentExtraCornerAmountLabelsInvalidated;
    }
}

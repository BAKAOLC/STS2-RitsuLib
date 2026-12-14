using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Scaffolding.Content;

namespace STS2RitsuLib.Models.Capabilities
{
    /// <summary>
    ///     <para xml:lang="en">Current orb value-label display state passed to orb value display contributors.</para>
    ///     <para xml:lang="zh-CN">传给充能球数值标签贡献者的当前显示状态。</para>
    /// </summary>
    /// <param name="Orb">
    ///     <para xml:lang="en">Orb model whose value labels are being rendered.</para>
    ///     <para xml:lang="zh-CN">正在渲染数值标签的充能球模型。</para>
    /// </param>
    /// <param name="IsEvoking">
    ///     <para xml:lang="en">Whether the orb is currently being previewed or triggered for evoke.</para>
    ///     <para xml:lang="zh-CN">充能球当前是否处于激发预览或激发状态。</para>
    /// </param>
    /// <param name="DisplayMode">
    ///     <para xml:lang="en">Current value-label visibility mode before this contributor runs.</para>
    ///     <para xml:lang="zh-CN">此贡献者运行前的当前数值标签可见性模式。</para>
    /// </param>
    /// <param name="PassiveText">
    ///     <para xml:lang="en">Current passive value label text.</para>
    ///     <para xml:lang="zh-CN">当前的被动数值标签文本。</para>
    /// </param>
    /// <param name="EvokeText">
    ///     <para xml:lang="en">Current evoke value label text.</para>
    ///     <para xml:lang="zh-CN">当前的激发数值标签文本。</para>
    /// </param>
    public readonly record struct OrbValueDisplayContext(
        OrbModel Orb,
        bool IsEvoking,
        ModOrbValueDisplayMode DisplayMode,
        string PassiveText,
        string EvokeText);

    /// <summary>
    ///     <para xml:lang="en">Resolved orb value-label display state.</para>
    ///     <para xml:lang="zh-CN">已解析的充能球数值标签显示状态。</para>
    /// </summary>
    /// <param name="DisplayMode">
    ///     <para xml:lang="en">Final value-label visibility mode.</para>
    ///     <para xml:lang="zh-CN">最终的数值标签可见性模式。</para>
    /// </param>
    /// <param name="PassiveText">
    ///     <para xml:lang="en">Final passive value label text.</para>
    ///     <para xml:lang="zh-CN">最终的被动数值标签文本。</para>
    /// </param>
    /// <param name="EvokeText">
    ///     <para xml:lang="en">Final evoke value label text.</para>
    ///     <para xml:lang="zh-CN">最终的激发数值标签文本。</para>
    /// </param>
    public readonly record struct OrbValueDisplayState(
        ModOrbValueDisplayMode DisplayMode,
        string PassiveText,
        string EvokeText);

    /// <summary>
    ///     <para xml:lang="en">Context passed to orb hover-tip description contributors.</para>
    ///     <para xml:lang="zh-CN">传给充能球悬停提示说明贡献者的上下文。</para>
    /// </summary>
    /// <param name="Orb">
    ///     <para xml:lang="en">Orb model whose primary hover tip is being composed.</para>
    ///     <para xml:lang="zh-CN">正在组合主悬停提示的充能球模型。</para>
    /// </param>
    /// <param name="BaseDescription">
    ///     <para xml:lang="en">Original description text of the orb's primary hover tip.</para>
    ///     <para xml:lang="zh-CN">充能球主悬停提示的原始说明文本。</para>
    /// </param>
    /// <param name="IsSmart">
    ///     <para xml:lang="en">Whether the hover tip is rendered in smart/dynamic description mode.</para>
    ///     <para xml:lang="zh-CN">悬停提示是否处于智能动态说明模式。</para>
    /// </param>
    public readonly record struct OrbHoverTipDescriptionContext(
        OrbModel Orb,
        string BaseDescription,
        bool IsSmart);

    /// <summary>
    ///     <para xml:lang="en">Placement for capability-provided orb hover-tip description fragments.</para>
    ///     <para xml:lang="zh-CN">能力提供的充能球悬停提示说明片段插入位置。</para>
    /// </summary>
    public enum OrbHoverTipDescriptionFragmentPlacement
    {
        /// <summary>
        ///     <para xml:lang="en">Insert before the orb's own description.</para>
        ///     <para xml:lang="zh-CN">插入到充能球自身说明之前。</para>
        /// </summary>
        BeforeBase,

        /// <summary>
        ///     <para xml:lang="en">Insert after the orb's own description.</para>
        ///     <para xml:lang="zh-CN">插入到充能球自身说明之后。</para>
        /// </summary>
        AfterBase,
    }

    /// <summary>
    ///     <para xml:lang="en">Orb hover-tip description fragment contributed by a capability.</para>
    ///     <para xml:lang="zh-CN">由能力贡献的充能球悬停提示说明片段。</para>
    /// </summary>
    /// <param name="Text">
    ///     <para xml:lang="en">Description fragment text; blank values are ignored.</para>
    ///     <para xml:lang="zh-CN">说明片段文本；空白文本会被忽略。</para>
    /// </param>
    /// <param name="Placement">
    ///     <para xml:lang="en">Whether to insert the fragment before or after the orb's base description.</para>
    ///     <para xml:lang="zh-CN">指定将片段插入到充能球基础说明之前还是之后。</para>
    /// </param>
    /// <param name="Order">
    ///     <para xml:lang="en">Ascending sort key within the same placement group; ties preserve capability attachment order.</para>
    ///     <para xml:lang="zh-CN">同一插入位置组内的升序排序键；相同时保持能力附加顺序。</para>
    /// </param>
    public readonly record struct OrbHoverTipDescriptionFragment(
        string Text,
        OrbHoverTipDescriptionFragmentPlacement Placement = OrbHoverTipDescriptionFragmentPlacement.AfterBase,
        int Order = 0);

    /// <summary>
    ///     <para xml:lang="en">Optional orb capability that overrides passive and evoke value-label display.</para>
    ///     <para xml:lang="zh-CN">可选充能球能力：覆盖被动与激发数值标签的显示方式。</para>
    /// </summary>
    public interface IOrbValueDisplayContributor
    {
        /// <summary>
        ///     <para xml:lang="en">Returns a label visibility override, or <see langword="null" /> to keep the current mode.</para>
        ///     <para xml:lang="zh-CN">返回标签可见性覆盖；返回 <see langword="null" /> 表示保持当前模式。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">Current orb value-label display context.</para>
        ///     <para xml:lang="zh-CN">当前的充能球数值标签显示上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Override display mode, or <see langword="null" /> to leave it unchanged.</para>
        ///     <para xml:lang="zh-CN">覆盖后的显示模式，或返回 <see langword="null" /> 保持不变。</para>
        /// </returns>
        ModOrbValueDisplayMode? GetValueDisplayMode(OrbValueDisplayContext context)
        {
            return null;
        }

        /// <summary>
        ///     <para xml:lang="en">Returns passive label text, or <see langword="null" /> to keep the current text.</para>
        ///     <para xml:lang="zh-CN">返回被动标签文本；返回 <see langword="null" /> 表示保持当前文本。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">Current orb value-label display context.</para>
        ///     <para xml:lang="zh-CN">当前的充能球数值标签显示上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Override passive value text, or <see langword="null" /> to leave it unchanged.</para>
        ///     <para xml:lang="zh-CN">覆盖后的被动数值文本，或返回 <see langword="null" /> 保持不变。</para>
        /// </returns>
        string? GetPassiveValueDisplayText(OrbValueDisplayContext context)
        {
            return null;
        }

        /// <summary>
        ///     <para xml:lang="en">Returns evoke label text, or <see langword="null" /> to keep the current text.</para>
        ///     <para xml:lang="zh-CN">返回激发标签文本；返回 <see langword="null" /> 表示保持当前文本。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">Current orb value-label display context.</para>
        ///     <para xml:lang="zh-CN">当前的充能球数值标签显示上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Override evoke value text, or <see langword="null" /> to leave it unchanged.</para>
        ///     <para xml:lang="zh-CN">覆盖后的激发数值文本，或返回 <see langword="null" /> 保持不变。</para>
        /// </returns>
        string? GetEvokeValueDisplayText(OrbValueDisplayContext context)
        {
            return null;
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Optional orb capability that contributes text to the owning orb's primary hover tip.</para>
    ///     <para xml:lang="zh-CN">可选充能球能力：向所属充能球的主悬停提示贡献文本。</para>
    /// </summary>
    public interface IOrbHoverTipDescriptionContributor
    {
        /// <summary>
        ///     <para xml:lang="en">Returns description fragments merged into the primary orb hover tip.</para>
        ///     <para xml:lang="zh-CN">返回合并到主充能球悬停提示中的说明片段。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">Hover-tip description context for the orb.</para>
        ///     <para xml:lang="zh-CN">充能球的悬停提示说明上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Description fragments to insert before or after the orb's base description.</para>
        ///     <para xml:lang="zh-CN">要插入到充能球基础说明之前或之后的说明片段序列。</para>
        /// </returns>
        IEnumerable<OrbHoverTipDescriptionFragment> GetHoverTipDescriptionFragments(
            OrbHoverTipDescriptionContext context);
    }

    internal static partial class ModelCapabilityHost
    {
        private const string OrbValueDisplaySurface = "orb display/value-labels";
        private const string OrbHoverTipDescriptionSurface = "orb display/hover-tip-description";

        internal static OrbValueDisplayState ApplyOrbValueDisplay(OrbValueDisplayContext context)
        {
            var state = new OrbValueDisplayState(context.DisplayMode, context.PassiveText, context.EvokeText);
            if (!TryGetCapabilitySnapshot(context.Orb, ModelCapabilityInterfaceFlags.OrbValueDisplay, out var snapshot))
                return state;

            var currentContext = context;

            foreach (var item in snapshot)
            {
                if (item is not IOrbValueDisplayContributor capability)
                    continue;

                // TryRun invokes the callback synchronously before currentContext advances to the next contributor.
                // ReSharper disable AccessToModifiedClosure
                TryRun(item, context.Orb, OrbValueDisplaySurface, () =>
                {
                    if (capability.GetValueDisplayMode(currentContext) is { } mode)
                        state = state with { DisplayMode = mode };

                    if (capability.GetPassiveValueDisplayText(currentContext) is { } passiveText)
                        state = state with { PassiveText = passiveText };

                    if (capability.GetEvokeValueDisplayText(currentContext) is { } evokeText)
                        state = state with { EvokeText = evokeText };
                });
                // ReSharper restore AccessToModifiedClosure

                currentContext = currentContext with
                {
                    DisplayMode = state.DisplayMode,
                    PassiveText = state.PassiveText,
                    EvokeText = state.EvokeText,
                };
            }

            return state;
        }

        internal static void ApplyOrbHoverTipDescriptionFragments(
            OrbModel orb,
            ref IEnumerable<IHoverTip> result)
        {
            if (!TryGetCapabilitySnapshot(orb, ModelCapabilityInterfaceFlags.OrbHoverTipDescription, out var snapshot))
                return;

            var tips = result.ToList();
            var index = tips.FindIndex(tip => string.Equals(tip.Id, orb.Id.ToString(), StringComparison.Ordinal));
            if (index < 0 || tips[index] is not HoverTip hoverTip)
                return;

            var context = new OrbHoverTipDescriptionContext(orb, hoverTip.Description, hoverTip.IsSmart);
            List<OrderedOrbHoverTipDescriptionFragment> beforeFragments = [];
            List<OrderedOrbHoverTipDescriptionFragment> afterFragments = [];
            var capabilityIndex = 0;

            foreach (var item in snapshot)
            {
                if (item is not IOrbHoverTipDescriptionContributor capability)
                    continue;

                var sourceIndex = capabilityIndex++;
                TryRun(item, orb, OrbHoverTipDescriptionSurface, () =>
                {
                    foreach (var fragment in capability.GetHoverTipDescriptionFragments(context) ?? [])
                    {
                        if (string.IsNullOrWhiteSpace(fragment.Text))
                            continue;

                        var ordered = new OrderedOrbHoverTipDescriptionFragment(
                            fragment.Text,
                            fragment.Order,
                            sourceIndex);
                        if (fragment.Placement == OrbHoverTipDescriptionFragmentPlacement.BeforeBase)
                            beforeFragments.Add(ordered);
                        else
                            afterFragments.Add(ordered);
                    }
                });
            }

            if (beforeFragments.Count == 0 && afterFragments.Count == 0)
                return;

            var description = string.Join('\n',
                beforeFragments
                    .OrderBy(static fragment => fragment.Order)
                    .ThenBy(static fragment => fragment.SourceIndex)
                    .Select(static fragment => fragment.Text)
                    .Concat(string.IsNullOrWhiteSpace(hoverTip.Description) ? [] : [hoverTip.Description])
                    .Concat(afterFragments
                        .OrderBy(static fragment => fragment.Order)
                        .ThenBy(static fragment => fragment.SourceIndex)
                        .Select(static fragment => fragment.Text)));

            tips[index] = hoverTip with { Description = description };
            result = IHoverTip.RemoveDupes(tips);
        }

        private readonly record struct OrderedOrbHoverTipDescriptionFragment(
            string Text,
            int Order,
            int SourceIndex);
    }
}

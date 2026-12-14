using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.Scaffolding.Content
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Applies <see cref="IModEncounterActValidity" /> when building each act's encounter candidate pool.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         构建各阶段的遭遇候选池时应用 <see cref="IModEncounterActValidity" />。
    ///     </para>
    /// </summary>
    public static class ModEncounterActValidityFilter
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns whether <paramref name="encounter" /> can appear in <paramref name="act" />. Encounters
        ///         without <see cref="IModEncounterActValidity" /> are allowed.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回 <paramref name="encounter" /> 能否出现在 <paramref name="act" /> 中。未实现
        ///         <see cref="IModEncounterActValidity" /> 的遭遇默认允许出现。
        ///     </para>
        /// </summary>
        /// <param name="act">
        ///     <para xml:lang="en">The act whose encounter pool is being evaluated.</para>
        ///     <para xml:lang="zh-CN">正在评估遭遇候选池的目标阶段。</para>
        /// </param>
        /// <param name="encounter">
        ///     <para xml:lang="en">The encounter candidate to validate against <paramref name="act" />.</para>
        ///     <para xml:lang="zh-CN">要针对 <paramref name="act" /> 验证的候选遭遇。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="encounter" /> is allowed in <paramref name="act" />;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         允许 <paramref name="encounter" /> 出现在 <paramref name="act" /> 中时返回 <see langword="true" />；
        ///         否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool IsValidForAct(ActModel act, EncounterModel encounter)
        {
            ArgumentNullException.ThrowIfNull(act);
            ArgumentNullException.ThrowIfNull(encounter);

            return encounter is not IModEncounterActValidity validity || validity.IsValidForAct(act);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Keeps only encounters for which <see cref="IsValidForAct" /> returns <see langword="true" /> for
        ///         <paramref name="act" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         只保留针对 <paramref name="act" /> 调用 <see cref="IsValidForAct" /> 时返回
        ///         <see langword="true" /> 的遭遇。
        ///     </para>
        /// </summary>
        /// <param name="act">
        ///     <para xml:lang="en">The act whose encounter pool is being filtered.</para>
        ///     <para xml:lang="zh-CN">正在筛选遭遇候选池的目标阶段。</para>
        /// </param>
        /// <param name="encounters">
        ///     <para xml:lang="en">The candidate encounters to filter.</para>
        ///     <para xml:lang="zh-CN">待筛选的候选遭遇序列。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A sequence containing only encounters allowed in <paramref name="act" />.</para>
        ///     <para xml:lang="zh-CN">仅包含允许出现在 <paramref name="act" /> 中的遭遇序列。</para>
        /// </returns>
        public static IEnumerable<EncounterModel> FilterForAct(
            ActModel act,
            IEnumerable<EncounterModel> encounters)
        {
            ArgumentNullException.ThrowIfNull(act);
            ArgumentNullException.ThrowIfNull(encounters);

            return encounters.Where(encounter => IsValidForAct(act, encounter));
        }
    }
}

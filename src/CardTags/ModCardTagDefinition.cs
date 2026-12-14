using MegaCrit.Sts2.Core.Entities.Cards;

namespace STS2RitsuLib.CardTags
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Describes a registered mod card tag and its dynamic <see cref="CardTag" /> value.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         描述已注册的模组卡牌标签及其动态 <see cref="CardTag" /> 值。
    ///     </para>
    /// </summary>
    /// <param name="ModId">
    ///     <para xml:lang="en">The identifier of the mod that owns this card tag.</para>
    ///     <para xml:lang="zh-CN">拥有此卡牌标签的模组 ID。</para>
    /// </param>
    /// <param name="Id">
    ///     <para xml:lang="en">The normalized string identifier of the registered card tag.</para>
    ///     <para xml:lang="zh-CN">已注册卡牌标签的规范化字符串 ID。</para>
    /// </param>
    /// <param name="CardTagValue">
    ///     <para xml:lang="en">
    ///         The deterministic dynamic <see cref="CardTag" /> enum value assigned to the tag.
    ///     </para>
    ///     <para xml:lang="zh-CN">分配给该标签的确定性动态 <see cref="CardTag" /> 枚举值。</para>
    /// </param>
    public sealed record ModCardTagDefinition(string ModId, string Id, CardTag CardTagValue);
}

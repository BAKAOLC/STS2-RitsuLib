using STS2RitsuLib.Content;

namespace STS2RitsuLib.CardTags
{
    /// <summary>
    ///     <para xml:lang="en">Represents a declarative card-tag registration entry for content packs.</para>
    ///     <para xml:lang="zh-CN">表示内容包使用的声明式卡牌标签注册条目。</para>
    /// </summary>
    /// <param name="Id">
    ///     <para xml:lang="en">The card-tag identifier to register.</para>
    ///     <para xml:lang="zh-CN">要注册的卡牌标签 ID。</para>
    /// </param>
    public sealed record CardTagRegistrationEntry(string Id)
    {
        /// <summary>
        ///     <para xml:lang="en">Registers this entry with <paramref name="registry" />.</para>
        ///     <para xml:lang="zh-CN">将此条目注册到 <paramref name="registry" />。</para>
        /// </summary>
        /// <param name="registry">
        ///     <para xml:lang="en">The card-tag registry that receives this entry.</para>
        ///     <para xml:lang="zh-CN">接收此条目的卡牌标签注册表。</para>
        /// </param>
        public void Register(ModCardTagRegistry registry)
        {
            registry.Register(Id);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates an entry whose ID is qualified with
        ///         <see cref="ModContentRegistry.GetQualifiedCardTagId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建通过 <see cref="ModContentRegistry.GetQualifiedCardTagId" /> 生成限定 ID 的条目。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">The owning mod identifier used to qualify the tag ID.</para>
        ///     <para xml:lang="zh-CN">用于限定标签 ID 的所属模组 ID。</para>
        /// </param>
        /// <param name="localTagStem">
        ///     <para xml:lang="en">The mod-local tag stem before qualification.</para>
        ///     <para xml:lang="zh-CN">限定前的模组本地标签名。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A registration entry containing the mod-qualified card-tag ID.</para>
        ///     <para xml:lang="zh-CN">包含模组限定卡牌标签 ID 的注册条目。</para>
        /// </returns>
        public static CardTagRegistrationEntry Owned(string modId, string localTagStem)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentException.ThrowIfNullOrWhiteSpace(localTagStem);

            return new(ModContentRegistry.GetQualifiedCardTagId(modId, localTagStem));
        }
    }
}

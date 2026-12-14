using STS2RitsuLib.Content;

namespace STS2RitsuLib.CardPiles
{
    /// <summary>
    ///     <para xml:lang="en">Represents a declarative card-pile registration for a content pack.</para>
    ///     <para xml:lang="zh-CN">表示内容包中的声明式牌堆注册项。</para>
    /// </summary>
    public sealed record CardPileRegistrationEntry
    {
        /// <summary>
        ///     <para xml:lang="en">Creates a registration entry for a global card-pile ID.</para>
        ///     <para xml:lang="zh-CN">为全局牌堆 ID 创建注册项。</para>
        /// </summary>
        /// <param name="id">
        ///     <para xml:lang="en">The global card-pile ID to register.</para>
        ///     <para xml:lang="zh-CN">要注册的全局牌堆 ID。</para>
        /// </param>
        /// <param name="spec">
        ///     <para xml:lang="en">The card-pile behavior and presentation settings.</para>
        ///     <para xml:lang="zh-CN">牌堆的行为与展示设置。</para>
        /// </param>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en"><paramref name="id" /> is empty or contains only whitespace.</para>
        ///     <para xml:lang="zh-CN"><paramref name="id" /> 为空或仅包含空白字符。</para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="id" /> or <paramref name="spec" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="id" /> 或 <paramref name="spec" /> 为 <see langword="null" />。</para>
        /// </exception>
        public CardPileRegistrationEntry(string id, ModCardPileSpec spec)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            ArgumentNullException.ThrowIfNull(spec);

            Id = id;
            Spec = spec;
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the global card-pile ID.</para>
        ///     <para xml:lang="zh-CN">获取要注册的全局牌堆 ID。</para>
        /// </summary>
        public string Id { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the settings applied during registration.</para>
        ///     <para xml:lang="zh-CN">获取注册时应用的牌堆设置。</para>
        /// </summary>
        public ModCardPileSpec Spec { get; }

        /// <summary>
        ///     <para xml:lang="en">Registers this entry with <paramref name="registry" />.</para>
        ///     <para xml:lang="zh-CN">使用 <paramref name="registry" /> 注册此项。</para>
        /// </summary>
        /// <param name="registry">
        ///     <para xml:lang="en">The owning mod's card-pile registry.</para>
        ///     <para xml:lang="zh-CN">所属模组的牌堆注册表。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="registry" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="registry" /> 为 <see langword="null" />。</para>
        /// </exception>
        public void Register(ModCardPileRegistry registry)
        {
            ArgumentNullException.ThrowIfNull(registry);
            registry.Register(Id, Spec);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates an entry whose ID is qualified with
        ///         <see cref="ModContentRegistry.GetQualifiedCardPileId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建使用 <see cref="ModContentRegistry.GetQualifiedCardPileId" /> 限定 ID 的注册项。
        ///     </para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">The mod ID included in the qualified card-pile ID.</para>
        ///     <para xml:lang="zh-CN">用于生成限定牌堆 ID 的模组 ID。</para>
        /// </param>
        /// <param name="localPileStem">
        ///     <para xml:lang="en">The card-pile ID stem local to the mod.</para>
        ///     <para xml:lang="zh-CN">模组内的局部牌堆 ID 主体。</para>
        /// </param>
        /// <param name="spec">
        ///     <para xml:lang="en">The card-pile behavior and presentation settings.</para>
        ///     <para xml:lang="zh-CN">牌堆的行为与展示设置。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The registration entry containing the qualified ID.</para>
        ///     <para xml:lang="zh-CN">包含限定 ID 的注册项。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <paramref name="modId" /> or <paramref name="localPileStem" /> is empty or contains only whitespace.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="modId" /> 或 <paramref name="localPileStem" /> 为空或仅包含空白字符。
        ///     </para>
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="modId" />, <paramref name="localPileStem" />, or <paramref name="spec" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="modId" />、<paramref name="localPileStem" /> 或 <paramref name="spec" /> 为 <see langword="null" />。</para>
        /// </exception>
        public static CardPileRegistrationEntry Owned(string modId, string localPileStem, ModCardPileSpec spec)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentException.ThrowIfNullOrWhiteSpace(localPileStem);
            ArgumentNullException.ThrowIfNull(spec);

            return new(ModContentRegistry.GetQualifiedCardPileId(modId, localPileStem), spec);
        }
    }
}

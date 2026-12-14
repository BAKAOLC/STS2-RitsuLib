namespace STS2RitsuLib.CardPiles.Nodes
{
    /// <summary>
    ///     <para xml:lang="en">Creates mod card-pile buttons intended for top-bar placement.</para>
    ///     <para xml:lang="zh-CN">创建用于放置在顶部栏的模组牌堆按钮。</para>
    /// </summary>
    // ReSharper disable once ConvertToStaticClass
    public sealed class NModTopBarPileButton
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a pile button for <paramref name="definition" /> using
        ///         <see cref="NModCardPileButton.Create" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用 <see cref="NModCardPileButton.Create" /> 为 <paramref name="definition" /> 创建牌堆按钮。
        ///     </para>
        /// </summary>
        /// <param name="definition">
        ///     <para xml:lang="en">Registered card-pile definition to bind to the top-bar button.</para>
        ///     <para xml:lang="zh-CN">要绑定到顶部栏按钮的已注册牌堆定义。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A newly constructed <see cref="NModCardPileButton" /> in pile mode.</para>
        ///     <para xml:lang="zh-CN">新创建的牌堆模式 <see cref="NModCardPileButton" /> 按钮。</para>
        /// </returns>
        public static NModCardPileButton Create(ModCardPileDefinition definition)
        {
            return NModCardPileButton.Create(definition);
        }
    }
}

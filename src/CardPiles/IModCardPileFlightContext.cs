using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;

namespace STS2RitsuLib.CardPiles
{
    /// <summary>
    ///     <para xml:lang="en">Exposes data shared by mod card-pile flight-position requests.</para>
    ///     <para xml:lang="zh-CN">公开模组牌堆飞行位置解析请求共用的上下文数据。</para>
    /// </summary>
    public interface IModCardPileFlightContext
    {
        /// <summary>
        ///     <para xml:lang="en">Gets the registered definition of the mod pile associated with this request.</para>
        ///     <para xml:lang="zh-CN">获取与此次请求关联的模组牌堆注册定义。</para>
        /// </summary>
        ModCardPileDefinition Definition { get; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the default flight position computed by RitsuLib when no custom resolver overrides it.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取未返回自定义覆盖位置时，由 RitsuLib 计算的默认飞行位置。</para>
        /// </summary>
        Vector2 DefaultPosition { get; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the source pile when the request represents a pile-to-pile flight, or <see langword="null" /> otherwise.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取表示牌堆间飞行时的来源牌堆；否则为 <see langword="null" />。</para>
        /// </summary>
        CardPile? StartPile { get; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the destination pile when the request represents a pile-to-pile flight, or <see langword="null" /> otherwise.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取表示牌堆间飞行时的目标牌堆；否则为 <see langword="null" />。</para>
        /// </summary>
        CardPile? TargetPile { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the live card node involved in the request, or <see langword="null" /> when unavailable.</para>
        ///     <para xml:lang="zh-CN">获取请求涉及的实时卡牌节点；不可用时为 <see langword="null" />。</para>
        /// </summary>
        NCard? CardNode { get; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets the card model represented by <see cref="CardNode" />, or <see langword="null" /> when unavailable.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取 <see cref="CardNode" /> 表示的卡牌模型；不可用时为 <see langword="null" />。</para>
        /// </summary>
        CardModel? CardModel { get; }
    }
}

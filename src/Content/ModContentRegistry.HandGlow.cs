using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Scaffolding.Cards.HandGlow;

namespace STS2RitsuLib.Content
{
    public sealed partial class ModContentRegistry
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers gold and red in-hand glow rules for <typeparamref name="TCard" />. Multiple
        ///         registrations for the same card type are combined with logical OR.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <typeparamref name="TCard" /> 注册手牌中的金色与红色发光规则。同一卡牌类型的多次注册
        ///         按逻辑或合并。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCard">
        ///     <para xml:lang="en">Concrete <see cref="CardModel" /> type to attach the glow rules to.</para>
        ///     <para xml:lang="zh-CN">要附加发光规则的具体 <see cref="CardModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="rules">
        ///     <para xml:lang="en">Predicates contributing to the card's gold and red in-hand glow channels.</para>
        ///     <para xml:lang="zh-CN">参与计算卡牌手牌金色与红色发光通道的谓词集合。</para>
        /// </param>
        public void RegisterCardHandGlow<TCard>(ModCardHandGlowRules rules) where TCard : CardModel
        {
            EnsureMutable("register card hand glow rules");
            ModCardHandGlowRegistry.Register<TCard>(rules);
        }
    }
}

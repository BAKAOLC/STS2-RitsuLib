using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using STS2RitsuLib.Relics;

namespace STS2RitsuLib
{
    public static partial class RitsuLibFramework
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers <typeparamref name="TAncientCard" /> as a preferred Ancient card candidate for
        ///         <see cref="DustyTome" /> when played as <typeparamref name="TCharacter" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将 <typeparamref name="TAncientCard" /> 注册为 <typeparamref name="TCharacter" /> 角色在触发
        ///         <see cref="DustyTome" /> 时优先选择的先古卡牌候选项。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCharacter">
        ///     <para xml:lang="en">Concrete <see cref="CharacterModel" /> type for which the candidate applies.</para>
        ///     <para xml:lang="zh-CN">适用该候选项的具体 <see cref="CharacterModel" /> 角色类型。</para>
        /// </typeparam>
        /// <typeparam name="TAncientCard">
        ///     <para xml:lang="en">Concrete Ancient-rarity <see cref="CardModel" /> type to register as a candidate.</para>
        ///     <para xml:lang="zh-CN">要注册为候选项的具体先古稀有度 <see cref="CardModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="registeringModId">
        ///     <para xml:lang="en">Optional mod ID included in diagnostic logs.</para>
        ///     <para xml:lang="zh-CN">用于诊断日志的可选模组 ID。</para>
        /// </param>
        public static void RegisterDustyTomeCard<TCharacter, TAncientCard>(string? registeringModId = null)
            where TCharacter : CharacterModel
            where TAncientCard : CardModel
        {
            RegisterDustyTomeCard(typeof(TCharacter), typeof(TAncientCard), registeringModId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a preferred <see cref="DustyTome" /> Ancient card candidate from CLR types for the character
        ///         and card.
        ///     </para>
        ///     <para xml:lang="zh-CN">使用角色与卡牌的 CLR 类型，注册供 <see cref="DustyTome" /> 优先选择的先古卡牌候选项。</para>
        /// </summary>
        /// <param name="characterType">
        ///     <para xml:lang="en">Closed concrete subtype of <see cref="CharacterModel" /> for which the candidate applies.</para>
        ///     <para xml:lang="zh-CN">适用该候选项的封闭具体 <see cref="CharacterModel" /> 子类型。</para>
        /// </param>
        /// <param name="ancientCardType">
        ///     <para xml:lang="en">
        ///         Closed concrete subtype of <see cref="CardModel" /> with Ancient rarity, resolved through
        ///         <see cref="ModelDb" /> when needed.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         具有先古稀有度的封闭具体 <see cref="CardModel" /> 子类型；需要时通过 <see cref="ModelDb" /> 解析。
        ///     </para>
        /// </param>
        /// <param name="registeringModId">
        ///     <para xml:lang="en">Optional mod ID included in diagnostic logs.</para>
        ///     <para xml:lang="zh-CN">用于诊断日志的可选模组 ID。</para>
        /// </param>
        public static void RegisterDustyTomeCard(Type characterType, Type ancientCardType,
            string? registeringModId = null)
        {
            DustyTomeCardRegistry.Register(characterType, ancientCardType, registeringModId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a preferred <see cref="DustyTome" /> Ancient card candidate from an explicit character model ID
        ///         and card type.
        ///     </para>
        ///     <para xml:lang="zh-CN">使用显式角色模型 ID 与卡牌类型，注册供 <see cref="DustyTome" /> 优先选择的先古卡牌候选项。</para>
        /// </summary>
        /// <param name="characterId">
        ///     <para xml:lang="en">Character model ID for which the candidate applies.</para>
        ///     <para xml:lang="zh-CN">适用该候选项的角色模型 ID。</para>
        /// </param>
        /// <param name="ancientCardType">
        ///     <para xml:lang="en">
        ///         Closed concrete subtype of <see cref="CardModel" /> with Ancient rarity, resolved through
        ///         <see cref="ModelDb" /> when needed.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         具有先古稀有度的封闭具体 <see cref="CardModel" /> 子类型；需要时通过 <see cref="ModelDb" /> 解析。
        ///     </para>
        /// </param>
        /// <param name="registeringModId">
        ///     <para xml:lang="en">Optional mod ID included in diagnostic logs.</para>
        ///     <para xml:lang="zh-CN">用于诊断日志的可选模组 ID。</para>
        /// </param>
        public static void RegisterDustyTomeCard(ModelId characterId, Type ancientCardType,
            string? registeringModId = null)
        {
            DustyTomeCardRegistry.Register(characterId, ancientCardType, registeringModId);
        }
    }
}

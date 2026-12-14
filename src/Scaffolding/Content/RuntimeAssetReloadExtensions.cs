using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Scaffolding.Content.Patches;

namespace STS2RitsuLib.Scaffolding.Content
{
    /// <summary>
    ///     <para xml:lang="en">Provides model extension methods for requesting runtime visual reloads.</para>
    ///     <para xml:lang="zh-CN">提供用于请求运行时视觉重载的模型扩展方法。</para>
    /// </summary>
    public static class RuntimeAssetReloadExtensions
    {
        /// <summary>
        ///     <para xml:lang="en">Requests card-node reloads matching this card by reference or ID.</para>
        ///     <para xml:lang="zh-CN">请求重新加载引用或 ID 与此卡牌匹配的卡牌节点。</para>
        /// </summary>
        /// <param name="model">
        ///     <para xml:lang="en">The card model whose matching card nodes should be reloaded.</para>
        ///     <para xml:lang="zh-CN">需要重新加载对应卡牌节点的卡牌模型。</para>
        /// </param>
        public static void RequestVisualReload(this CardModel model)
        {
            ArgumentNullException.ThrowIfNull(model);
            RuntimeAssetRefreshCoordinator.RequestCardsWhere(candidate =>
                ReferenceEquals(candidate, model) || candidate.Id == model.Id);
        }

        /// <summary>
        ///     <para xml:lang="en">Requests relic-node reloads matching this relic by reference or ID.</para>
        ///     <para xml:lang="zh-CN">请求重新加载引用或 ID 与此遗物匹配的遗物节点。</para>
        /// </summary>
        /// <param name="model">
        ///     <para xml:lang="en">The relic model whose matching relic nodes should be reloaded.</para>
        ///     <para xml:lang="zh-CN">需要重新加载对应遗物节点的遗物模型。</para>
        /// </param>
        public static void RequestVisualReload(this RelicModel model)
        {
            ArgumentNullException.ThrowIfNull(model);
            RuntimeAssetRefreshCoordinator.RequestRelicsWhere(candidate =>
                ReferenceEquals(candidate, model) || candidate.Id == model.Id);
        }

        /// <summary>
        ///     <para xml:lang="en">Requests potion-node reloads matching this potion by reference or ID.</para>
        ///     <para xml:lang="zh-CN">请求重新加载引用或 ID 与此药水匹配的药水节点。</para>
        /// </summary>
        /// <param name="model">
        ///     <para xml:lang="en">The potion model whose matching potion nodes should be reloaded.</para>
        ///     <para xml:lang="zh-CN">需要重新加载对应药水节点的药水模型。</para>
        /// </param>
        public static void RequestVisualReload(this PotionModel model)
        {
            ArgumentNullException.ThrowIfNull(model);
            RuntimeAssetRefreshCoordinator.RequestPotionsWhere(candidate =>
                ReferenceEquals(candidate, model) || candidate.Id == model.Id);
        }

        /// <summary>
        ///     <para xml:lang="en">Requests power-node reloads matching this power by reference or ID.</para>
        ///     <para xml:lang="zh-CN">请求重新加载引用或 ID 与此能力匹配的能力节点。</para>
        /// </summary>
        /// <param name="model">
        ///     <para xml:lang="en">The power model whose matching power nodes should be reloaded.</para>
        ///     <para xml:lang="zh-CN">需要重新加载对应能力节点的能力模型。</para>
        /// </param>
        public static void RequestVisualReload(this PowerModel model)
        {
            ArgumentNullException.ThrowIfNull(model);
            RuntimeAssetRefreshCoordinator.RequestPowersWhere(candidate =>
                ReferenceEquals(candidate, model) || candidate.Id == model.Id);
        }

        /// <summary>
        ///     <para xml:lang="en">Requests visual updates for orb nodes matching this orb by reference or ID.</para>
        ///     <para xml:lang="zh-CN">请求更新引用或 ID 与此充能球匹配的充能球节点视觉效果。</para>
        /// </summary>
        /// <param name="model">
        ///     <para xml:lang="en">The orb model whose matching orb nodes should be updated.</para>
        ///     <para xml:lang="zh-CN">需要更新对应充能球节点的充能球模型。</para>
        /// </param>
        public static void RequestVisualReload(this OrbModel model)
        {
            ArgumentNullException.ThrowIfNull(model);
            RuntimeAssetRefreshCoordinator.RequestOrbsWhere(candidate =>
                ReferenceEquals(candidate, model) || candidate.Id == model.Id);
        }
    }
}

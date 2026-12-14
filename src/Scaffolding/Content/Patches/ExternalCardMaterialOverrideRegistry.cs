using Godot;
using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.Scaffolding.Content.Patches
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Registers external <see cref="Material" /> override providers for card frames, portraits, title
    ///         banners, and card-pool frames, including base-game models that cannot implement RitsuLib interfaces
    ///         directly. Updating providers automatically requests a deferred card visual refresh through
    ///         <see cref="RuntimeAssetRefreshCoordinator" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为卡牌边框、卡图、标题横幅以及牌池边框注册外部 <see cref="Material" /> 覆盖提供器（包括无法直接实现
    ///         RitsuLib 接口的原版模型）。更新提供器时会自动通过 <see cref="RuntimeAssetRefreshCoordinator" />
    ///         请求延迟刷新卡牌视觉效果。
    ///     </para>
    /// </summary>
    public static class ExternalCardMaterialOverrideRegistry
    {
        private static readonly Lock SyncRoot = new();

        private static readonly Dictionary<string, Func<CardModel, Material?>> FrameProviders =
            new(StringComparer.Ordinal);

        private static readonly Dictionary<string, Func<CardModel, Material?>> PortraitProviders =
            new(StringComparer.Ordinal);

        private static readonly Dictionary<string, Func<CardModel, Material?>> BannerProviders =
            new(StringComparer.Ordinal);

        private static readonly Dictionary<string, Func<CardPoolModel, Material?>> PoolFrameProviders =
            new(StringComparer.Ordinal);

        /// <summary>
        ///     <para xml:lang="en">Registers or replaces a card-frame material provider.</para>
        ///     <para xml:lang="zh-CN">注册或替换卡牌边框材质提供器。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Non-empty registration key used to replace or remove the provider via <see cref="UnregisterFrameProvider" />.</para>
        ///     <para xml:lang="zh-CN">非空注册键，用于替换或通过 <see cref="UnregisterFrameProvider" /> 移除该提供器。</para>
        /// </param>
        /// <param name="provider">
        ///     <para xml:lang="en">Callback returning a frame <see cref="Material" /> for a <see cref="CardModel" />, or <see langword="null" /> to pass.</para>
        ///     <para xml:lang="zh-CN">返回 <see cref="CardModel" /> 边框 <see cref="Material" /> 的回调；返回 <see langword="null" /> 时跳过。</para>
        /// </param>
        public static void RegisterFrameProvider(string key, Func<CardModel, Material?> provider)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            ArgumentNullException.ThrowIfNull(provider);
            lock (SyncRoot)
            {
                FrameProviders[key] = provider;
            }

            RuntimeAssetRefreshCoordinator.Request(RuntimeAssetRefreshScope.Cards);
        }

        /// <summary>
        ///     <para xml:lang="en">Registers or replaces a card-portrait material provider.</para>
        ///     <para xml:lang="zh-CN">注册或替换卡图材质提供器。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Non-empty registration key used to replace or remove the provider via <see cref="UnregisterPortraitProvider" />.</para>
        ///     <para xml:lang="zh-CN">非空注册键，用于替换或通过 <see cref="UnregisterPortraitProvider" /> 移除该提供器。</para>
        /// </param>
        /// <param name="provider">
        ///     <para xml:lang="en">Callback returning a portrait <see cref="Material" /> for a <see cref="CardModel" />, or <see langword="null" /> to pass.</para>
        ///     <para xml:lang="zh-CN">返回 <see cref="CardModel" /> 卡图 <see cref="Material" /> 的回调；返回 <see langword="null" /> 时跳过。</para>
        /// </param>
        public static void RegisterPortraitProvider(string key, Func<CardModel, Material?> provider)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            ArgumentNullException.ThrowIfNull(provider);
            lock (SyncRoot)
            {
                PortraitProviders[key] = provider;
            }

            RuntimeAssetRefreshCoordinator.Request(RuntimeAssetRefreshScope.Cards);
        }

        /// <summary>
        ///     <para xml:lang="en">Registers or replaces a card title-banner material provider.</para>
        ///     <para xml:lang="zh-CN">注册或替换卡牌标题横幅材质提供器。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Non-empty registration key used to replace or remove the provider via <see cref="UnregisterBannerProvider" />.</para>
        ///     <para xml:lang="zh-CN">非空注册键，用于替换或通过 <see cref="UnregisterBannerProvider" /> 移除该提供器。</para>
        /// </param>
        /// <param name="provider">
        ///     <para xml:lang="en">Callback returning a title-banner <see cref="Material" /> for a <see cref="CardModel" />, or <see langword="null" /> to pass.</para>
        ///     <para xml:lang="zh-CN">返回 <see cref="CardModel" /> 标题横幅 <see cref="Material" /> 的回调；返回 <see langword="null" /> 时跳过。</para>
        /// </param>
        public static void RegisterBannerProvider(string key, Func<CardModel, Material?> provider)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            ArgumentNullException.ThrowIfNull(provider);
            lock (SyncRoot)
            {
                BannerProviders[key] = provider;
            }

            RuntimeAssetRefreshCoordinator.Request(RuntimeAssetRefreshScope.Cards);
        }

        /// <summary>
        ///     <para xml:lang="en">Removes a card-frame material provider by key.</para>
        ///     <para xml:lang="zh-CN">按键移除卡牌边框材质提供器。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Non-empty registration key previously passed to <see cref="RegisterFrameProvider" />.</para>
        ///     <para xml:lang="zh-CN">先前传递给 <see cref="RegisterFrameProvider" /> 的非空注册键。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a provider registered under <paramref name="key" /> was removed;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若移除了以 <paramref name="key" /> 注册的提供器则返回 <see langword="true" />；否则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool UnregisterFrameProvider(string key)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            bool removed;
            lock (SyncRoot)
            {
                removed = FrameProviders.Remove(key);
            }

            if (removed)
                RuntimeAssetRefreshCoordinator.Request(RuntimeAssetRefreshScope.Cards);
            return removed;
        }

        /// <summary>
        ///     <para xml:lang="en">Removes a card-portrait material provider by key.</para>
        ///     <para xml:lang="zh-CN">按键移除卡图材质提供器。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Non-empty registration key previously passed to <see cref="RegisterPortraitProvider" />.</para>
        ///     <para xml:lang="zh-CN">先前传递给 <see cref="RegisterPortraitProvider" /> 的非空注册键。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a provider registered under <paramref name="key" /> was removed;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若移除了以 <paramref name="key" /> 注册的提供器则返回 <see langword="true" />；否则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool UnregisterPortraitProvider(string key)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            bool removed;
            lock (SyncRoot)
            {
                removed = PortraitProviders.Remove(key);
            }

            if (removed)
                RuntimeAssetRefreshCoordinator.Request(RuntimeAssetRefreshScope.Cards);
            return removed;
        }

        /// <summary>
        ///     <para xml:lang="en">Removes a card title-banner material provider by key.</para>
        ///     <para xml:lang="zh-CN">按键移除卡牌标题横幅材质提供器。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Non-empty registration key previously passed to <see cref="RegisterBannerProvider" />.</para>
        ///     <para xml:lang="zh-CN">先前传递给 <see cref="RegisterBannerProvider" /> 的非空注册键。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a provider registered under <paramref name="key" /> was removed;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若移除了以 <paramref name="key" /> 注册的提供器则返回 <see langword="true" />；否则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool UnregisterBannerProvider(string key)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            bool removed;
            lock (SyncRoot)
            {
                removed = BannerProviders.Remove(key);
            }

            if (removed)
                RuntimeAssetRefreshCoordinator.Request(RuntimeAssetRefreshScope.Cards);
            return removed;
        }

        /// <summary>
        ///     <para xml:lang="en">Registers or replaces a card-pool frame-material provider.</para>
        ///     <para xml:lang="zh-CN">注册或替换牌池边框材质提供器。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Non-empty registration key used to replace or remove the provider via <see cref="UnregisterPoolFrameProvider" />.</para>
        ///     <para xml:lang="zh-CN">非空注册键，用于替换或通过 <see cref="UnregisterPoolFrameProvider" /> 移除该提供器。</para>
        /// </param>
        /// <param name="provider">
        ///     <para xml:lang="en">Callback returning a frame <see cref="Material" /> for a <see cref="CardPoolModel" />, or <see langword="null" /> to pass.</para>
        ///     <para xml:lang="zh-CN">返回 <see cref="CardPoolModel" /> 边框 <see cref="Material" /> 的回调；返回 <see langword="null" /> 时跳过。</para>
        /// </param>
        public static void RegisterPoolFrameProvider(string key, Func<CardPoolModel, Material?> provider)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            ArgumentNullException.ThrowIfNull(provider);
            lock (SyncRoot)
            {
                PoolFrameProviders[key] = provider;
            }

            RuntimeAssetRefreshCoordinator.Request(RuntimeAssetRefreshScope.Cards);
        }

        /// <summary>
        ///     <para xml:lang="en">Removes a card-pool frame-material provider by key.</para>
        ///     <para xml:lang="zh-CN">按键移除牌池边框材质提供器。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Non-empty registration key previously passed to <see cref="RegisterPoolFrameProvider" />.</para>
        ///     <para xml:lang="zh-CN">先前传递给 <see cref="RegisterPoolFrameProvider" /> 的非空注册键。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a provider registered under <paramref name="key" /> was removed;
        ///         otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若移除了以 <paramref name="key" /> 注册的提供器则返回 <see langword="true" />；否则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool UnregisterPoolFrameProvider(string key)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            bool removed;
            lock (SyncRoot)
            {
                removed = PoolFrameProviders.Remove(key);
            }

            if (removed)
                RuntimeAssetRefreshCoordinator.Request(RuntimeAssetRefreshScope.Cards);
            return removed;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Removes all card and card-pool material providers and requests a deferred card visual refresh.
        ///     </para>
        ///     <para xml:lang="zh-CN">移除所有卡牌和牌池材质提供器，并请求延迟刷新卡牌视觉效果。</para>
        /// </summary>
        public static void Clear()
        {
            lock (SyncRoot)
            {
                FrameProviders.Clear();
                PortraitProviders.Clear();
                BannerProviders.Clear();
                PoolFrameProviders.Clear();
            }

            RuntimeAssetRefreshCoordinator.Request(RuntimeAssetRefreshScope.Cards);
        }

        internal static bool TryGetFrameMaterial(CardModel card, out Material material)
        {
            foreach (var provider in Snapshot(FrameProviders))
            {
                Material? value;
                try
                {
                    value = provider(card);
                }
                catch (Exception ex)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[Assets] External frame material provider failed for '{card.GetType().Name}': {ex.Message}");
                    continue;
                }

                if (value == null)
                    continue;

                if (!GodotObject.IsInstanceValid(value))
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[Assets] External frame material provider returned an invalid Material for '{card.GetType().Name}'. Ignoring it.");
                    continue;
                }

                material = value;
                return true;
            }

            material = null!;
            return false;
        }

        internal static bool TryGetPortraitMaterial(CardModel card, out Material material)
        {
            foreach (var provider in Snapshot(PortraitProviders))
            {
                Material? value;
                try
                {
                    value = provider(card);
                }
                catch (Exception ex)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[Assets] External portrait material provider failed for '{card.GetType().Name}': {ex.Message}");
                    continue;
                }

                if (value == null)
                    continue;

                if (!GodotObject.IsInstanceValid(value))
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[Assets] External portrait material provider returned an invalid Material for '{card.GetType().Name}'. Ignoring it.");
                    continue;
                }

                material = value;
                return true;
            }

            material = null!;
            return false;
        }

        internal static bool TryGetBannerMaterial(CardModel card, out Material material)
        {
            foreach (var provider in Snapshot(BannerProviders))
            {
                Material? value;
                try
                {
                    value = provider(card);
                }
                catch (Exception ex)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[Assets] External banner material provider failed for '{card.GetType().Name}': {ex.Message}");
                    continue;
                }

                if (value == null)
                    continue;

                if (!GodotObject.IsInstanceValid(value))
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[Assets] External banner material provider returned an invalid Material for '{card.GetType().Name}'. Ignoring it.");
                    continue;
                }

                material = value;
                return true;
            }

            material = null!;
            return false;
        }

        internal static bool TryGetPoolFrameMaterial(CardPoolModel pool, out Material material)
        {
            foreach (var provider in Snapshot(PoolFrameProviders))
            {
                Material? value;
                try
                {
                    value = provider(pool);
                }
                catch (Exception ex)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[Assets] External pool frame material provider failed for '{pool.GetType().Name}': {ex.Message}");
                    continue;
                }

                if (value == null)
                    continue;

                if (!GodotObject.IsInstanceValid(value))
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[Assets] External pool frame material provider returned an invalid Material for '{pool.GetType().Name}'. Ignoring it.");
                    continue;
                }

                material = value;
                return true;
            }

            material = null!;
            return false;
        }

        private static Func<CardModel, Material?>[] Snapshot(Dictionary<string, Func<CardModel, Material?>> providers)
        {
            lock (SyncRoot)
            {
                return [.. providers.Values];
            }
        }

        private static Func<CardPoolModel, Material?>[] Snapshot(
            Dictionary<string, Func<CardPoolModel, Material?>> providers)
        {
            lock (SyncRoot)
            {
                return [.. providers.Values];
            }
        }
    }
}

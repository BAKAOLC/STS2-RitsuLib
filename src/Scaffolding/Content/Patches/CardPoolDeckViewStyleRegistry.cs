using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Content;

namespace STS2RitsuLib.Scaffolding.Content.Patches
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides external card-pool deck-view style overrides for pools that cannot implement RitsuLib
    ///         interfaces directly, including base-game pools.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为无法直接实现 RitsuLib 接口的卡池（包括游戏本体卡池）提供外部牌组查看界面样式覆盖。
    ///     </para>
    /// </summary>
    public static class CardPoolDeckViewStyleRegistry
    {
        private static readonly Lock SyncRoot = new();

        private static readonly Dictionary<string, Func<CardPoolModel, CardPoolDeckViewStyle?>> Providers =
            new(StringComparer.Ordinal);

        /// <summary>
        ///     <para xml:lang="en">Registers or replaces a deck-view style provider under the specified key.</para>
        ///     <para xml:lang="zh-CN">以指定键注册或替换牌组查看界面样式提供器。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">
        ///         The non-empty registration key identifying the provider (compared using ordinal matching).
        ///     </para>
        ///     <para xml:lang="zh-CN">标识该提供器的非空注册键（区分大小写）。</para>
        /// </param>
        /// <param name="provider">
        ///     <para xml:lang="en">
        ///         A delegate that receives a <see cref="CardPoolModel" /> and returns a
        ///         <see cref="CardPoolDeckViewStyle" />, or <see langword="null" /> to fall through to subsequent
        ///         providers.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         接收 <see cref="CardPoolModel" /> 并返回 <see cref="CardPoolDeckViewStyle" /> 的委托；返回
        ///         <see langword="null" /> 时回退到后续提供器。
        ///     </para>
        /// </param>
        public static void RegisterProvider(string key, Func<CardPoolModel, CardPoolDeckViewStyle?> provider)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            ArgumentNullException.ThrowIfNull(provider);
            lock (SyncRoot)
            {
                Providers[key] = provider;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Removes the deck-view style provider registered under the specified key.</para>
        ///     <para xml:lang="zh-CN">移除以指定键注册的牌组查看界面样式提供器。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">The non-empty registration key to remove (compared using ordinal matching).</para>
        ///     <para xml:lang="zh-CN">要移除的非空注册键（区分大小写）。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a matching provider was found and removed; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">找到并移除了匹配的提供器时返回 <see langword="true" />；否则返回 <see langword="false" />。</para>
        /// </returns>
        public static bool UnregisterProvider(string key)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            lock (SyncRoot)
            {
                return Providers.Remove(key);
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Removes all registered deck-view style providers.</para>
        ///     <para xml:lang="zh-CN">移除所有已注册的牌组查看界面样式提供器。</para>
        /// </summary>
        public static void Clear()
        {
            lock (SyncRoot)
            {
                Providers.Clear();
            }
        }

        internal static bool TryGetStyle(CardPoolModel pool, out CardPoolDeckViewStyle style)
        {
            if (ModContentRegistry.TryGetEffectiveCardPoolAssetReplacement(pool, out var registered) &&
                registered.DeckViewStyle != null)
            {
                style = registered.DeckViewStyle;
                return true;
            }

            switch (pool)
            {
                case IModCardPoolDeckViewStyle { DeckViewStyle: not null } direct:
                    style = direct.DeckViewStyle;
                    return true;
                case IModCardPoolAssetOverrides { AssetProfile.DeckViewStyle: { } deckViewStyle }:
                    style = deckViewStyle;
                    return true;
            }

            foreach (var provider in Snapshot())
            {
                CardPoolDeckViewStyle? value;
                try
                {
                    value = provider(pool);
                }
                catch (Exception ex)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[Assets] Card-pool deck-view style provider failed for '{pool.GetType().Name}': {ex.Message}");
                    continue;
                }

                if (value == null)
                    continue;

                style = value;
                return true;
            }

            style = null!;
            return false;
        }

        private static Func<CardPoolModel, CardPoolDeckViewStyle?>[] Snapshot()
        {
            lock (SyncRoot)
            {
                return [.. Providers.Values];
            }
        }
    }
}

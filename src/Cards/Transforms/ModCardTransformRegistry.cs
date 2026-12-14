using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;

namespace STS2RitsuLib.Cards.Transforms
{
    /// <summary>
    ///     <para xml:lang="en">Provides per-mod registration for base-game card-transformation listeners.</para>
    ///     <para xml:lang="zh-CN">提供按模组注册游戏本体卡牌转化监听器的功能。</para>
    /// </summary>
    public sealed class ModCardTransformRegistry
    {
        private static readonly Lock SyncRoot = new();

        private static readonly Dictionary<string, ModCardTransformRegistry> Registries =
            new(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<(string ModId, string ListenerId), ListenerEntry> Listeners = [];
        private static long _nextRegistrationOrder;

        private readonly string _modId;

        private ModCardTransformRegistry(string modId)
        {
            _modId = modId;
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the transformation registry for <paramref name="modId" />, creating it on first use.</para>
        ///     <para xml:lang="zh-CN">获取 <paramref name="modId" /> 的转化注册表，并在首次使用时创建。</para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Owning mod identifier used to scope listener registrations.</para>
        ///     <para xml:lang="zh-CN">用于划分监听器注册作用域的所属模组标识。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The <see cref="ModCardTransformRegistry" /> instance associated with <paramref name="modId" />.</para>
        ///     <para xml:lang="zh-CN">与 <paramref name="modId" /> 关联的 <see cref="ModCardTransformRegistry" /> 实例。</para>
        /// </returns>
        public static ModCardTransformRegistry For(string modId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);

            lock (SyncRoot)
            {
                if (Registries.TryGetValue(modId, out var existing))
                    return existing;

                var created = new ModCardTransformRegistry(modId);
                Registries[modId] = created;
                return created;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Registers or replaces a listener for every completed base-game card transformation.</para>
        ///     <para xml:lang="zh-CN">注册或替换监听器，以接收每次已完成的游戏本体卡牌转化。</para>
        /// </summary>
        /// <param name="listenerId">
        ///     <para xml:lang="en">Stable identifier unique within this mod; re-registering replaces the existing entry while preserving its dispatch order.</para>
        ///     <para xml:lang="zh-CN">在此模组内唯一的稳定标识；重复注册会替换原有条目并保留其分发顺序。</para>
        /// </param>
        /// <param name="listener">
        ///     <para xml:lang="en">Callback invoked after each completed card transformation.</para>
        ///     <para xml:lang="zh-CN">每次卡牌转化完成后调用的回调。</para>
        /// </param>
        public void Register(string listenerId, Action<ModCardTransformContext> listener)
        {
            ArgumentNullException.ThrowIfNull(listener);
            Register(listenerId, _ => true, context =>
            {
                listener(context);
                return Task.CompletedTask;
            });
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers or replaces an asynchronous listener for every completed base-game card
        ///         transformation.
        ///     </para>
        ///     <para xml:lang="zh-CN">注册或替换异步监听器，以接收每次已完成的游戏本体卡牌转化。</para>
        /// </summary>
        /// <param name="listenerId">
        ///     <para xml:lang="en">Stable identifier unique within this mod; re-registering replaces the existing entry while preserving its dispatch order.</para>
        ///     <para xml:lang="zh-CN">在此模组内唯一的稳定标识；重复注册会替换原有条目并保留其分发顺序。</para>
        /// </param>
        /// <param name="listener">
        ///     <para xml:lang="en">Asynchronous callback awaited after each completed card transformation.</para>
        ///     <para xml:lang="zh-CN">每次卡牌转化完成后等待执行的异步回调。</para>
        /// </param>
        public void Register(string listenerId, Func<ModCardTransformContext, Task> listener)
        {
            ArgumentNullException.ThrowIfNull(listener);
            Register(listenerId, _ => true, listener);
        }

        /// <summary>
        ///     <para xml:lang="en">Registers or replaces a listener with a custom predicate.</para>
        ///     <para xml:lang="zh-CN">注册或替换带自定义谓词的监听器。</para>
        /// </summary>
        /// <param name="listenerId">
        ///     <para xml:lang="en">Stable identifier unique within this mod; re-registering replaces the existing entry while preserving its dispatch order.</para>
        ///     <para xml:lang="zh-CN">在此模组内唯一的稳定标识；重复注册会替换原有条目并保留其分发顺序。</para>
        /// </param>
        /// <param name="predicate">
        ///     <para xml:lang="en">Filter evaluated against each transformation context to decide whether <paramref name="listener" /> runs.</para>
        ///     <para xml:lang="zh-CN">针对每次转化上下文求值的过滤条件，用于决定是否执行 <paramref name="listener" />。</para>
        /// </param>
        /// <param name="listener">
        ///     <para xml:lang="en">Callback invoked when <paramref name="predicate" /> returns <see langword="true" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="predicate" /> 返回 <see langword="true" /> 时调用的回调。</para>
        /// </param>
        public void Register(
            string listenerId,
            Func<ModCardTransformContext, bool> predicate,
            Action<ModCardTransformContext> listener)
        {
            ArgumentNullException.ThrowIfNull(listener);
            Register(listenerId, predicate, context =>
            {
                listener(context);
                return Task.CompletedTask;
            });
        }

        /// <summary>
        ///     <para xml:lang="en">Registers or replaces an asynchronous listener with a custom predicate.</para>
        ///     <para xml:lang="zh-CN">注册或替换带自定义谓词的异步监听器。</para>
        /// </summary>
        /// <param name="listenerId">
        ///     <para xml:lang="en">Stable identifier unique within this mod; re-registering replaces the existing entry while preserving its dispatch order.</para>
        ///     <para xml:lang="zh-CN">在此模组内唯一的稳定标识；重复注册会替换原有条目并保留其分发顺序。</para>
        /// </param>
        /// <param name="predicate">
        ///     <para xml:lang="en">Filter evaluated against each transformation context to decide whether <paramref name="listener" /> runs.</para>
        ///     <para xml:lang="zh-CN">针对每次转化上下文求值的过滤条件，用于决定是否执行 <paramref name="listener" />。</para>
        /// </param>
        /// <param name="listener">
        ///     <para xml:lang="en">Asynchronous callback awaited when <paramref name="predicate" /> returns <see langword="true" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="predicate" /> 返回 <see langword="true" /> 时等待执行的异步回调。</para>
        /// </param>
        public void Register(
            string listenerId,
            Func<ModCardTransformContext, bool> predicate,
            Func<ModCardTransformContext, Task> listener)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(listenerId);
            ArgumentNullException.ThrowIfNull(predicate);
            ArgumentNullException.ThrowIfNull(listener);

            lock (SyncRoot)
            {
                var key = (_modId, listenerId);
                var registrationOrder = Listeners.TryGetValue(key, out var existing)
                    ? existing.RegistrationOrder
                    : _nextRegistrationOrder++;

                Listeners[key] = new(_modId, listenerId, predicate, listener, registrationOrder);
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Registers or replaces a typed listener for an original and replacement card pair.</para>
        ///     <para xml:lang="zh-CN">注册或替换针对原卡牌与替换卡牌类型组合的监听器。</para>
        /// </summary>
        /// <typeparam name="TOriginal">
        ///     <para xml:lang="en">Expected original card model type.</para>
        ///     <para xml:lang="zh-CN">预期的原卡牌模型类型。</para>
        /// </typeparam>
        /// <typeparam name="TReplacement">
        ///     <para xml:lang="en">Expected replacement card model type.</para>
        ///     <para xml:lang="zh-CN">预期的替换卡牌模型类型。</para>
        /// </typeparam>
        /// <param name="listenerId">
        ///     <para xml:lang="en">Stable identifier unique within this mod; re-registering replaces the existing entry while preserving its dispatch order.</para>
        ///     <para xml:lang="zh-CN">在此模组内唯一的稳定标识；重复注册会替换原有条目并保留其分发顺序。</para>
        /// </param>
        /// <param name="listener">
        ///     <para xml:lang="en">Callback receiving the typed original and replacement cards.</para>
        ///     <para xml:lang="zh-CN">接收具体类型原卡牌与替换卡牌的回调。</para>
        /// </param>
        public void Register<TOriginal, TReplacement>(
            string listenerId,
            Action<TOriginal, TReplacement> listener)
            where TOriginal : CardModel
            where TReplacement : CardModel
        {
            ArgumentNullException.ThrowIfNull(listener);

            Register(
                listenerId,
                context => context is { Original: TOriginal, Replacement: TReplacement },
                context =>
                {
                    listener((TOriginal)context.Original, (TReplacement)context.Replacement);
                    return Task.CompletedTask;
                });
        }

        /// <summary>
        ///     <para xml:lang="en">Registers or replaces a typed asynchronous listener for an original and replacement card pair.</para>
        ///     <para xml:lang="zh-CN">注册或替换针对原卡牌与替换卡牌类型组合的异步监听器。</para>
        /// </summary>
        /// <typeparam name="TOriginal">
        ///     <para xml:lang="en">Expected original card model type.</para>
        ///     <para xml:lang="zh-CN">预期的原卡牌模型类型。</para>
        /// </typeparam>
        /// <typeparam name="TReplacement">
        ///     <para xml:lang="en">Expected replacement card model type.</para>
        ///     <para xml:lang="zh-CN">预期的替换卡牌模型类型。</para>
        /// </typeparam>
        /// <param name="listenerId">
        ///     <para xml:lang="en">Stable identifier unique within this mod; re-registering replaces the existing entry while preserving its dispatch order.</para>
        ///     <para xml:lang="zh-CN">在此模组内唯一的稳定标识；重复注册会替换原有条目并保留其分发顺序。</para>
        /// </param>
        /// <param name="listener">
        ///     <para xml:lang="en">Asynchronous callback receiving the typed original and replacement cards.</para>
        ///     <para xml:lang="zh-CN">接收具体类型原卡牌与替换卡牌的异步回调。</para>
        /// </param>
        public void Register<TOriginal, TReplacement>(
            string listenerId,
            Func<TOriginal, TReplacement, Task> listener)
            where TOriginal : CardModel
            where TReplacement : CardModel
        {
            ArgumentNullException.ThrowIfNull(listener);

            Register(
                listenerId,
                context => context is { Original: TOriginal, Replacement: TReplacement },
                context => listener((TOriginal)context.Original, (TReplacement)context.Replacement));
        }

        /// <summary>
        ///     <para xml:lang="en">Registers or replaces a listener for cards transformed from <typeparamref name="TOriginal" />.</para>
        ///     <para xml:lang="zh-CN">注册或替换监听器，以处理从 <typeparamref name="TOriginal" /> 转化而来的卡牌。</para>
        /// </summary>
        /// <typeparam name="TOriginal">
        ///     <para xml:lang="en">Expected original card model type.</para>
        ///     <para xml:lang="zh-CN">预期的原卡牌模型类型。</para>
        /// </typeparam>
        /// <param name="listenerId">
        ///     <para xml:lang="en">Stable identifier unique within this mod; re-registering replaces the existing entry while preserving its dispatch order.</para>
        ///     <para xml:lang="zh-CN">在此模组内唯一的稳定标识；重复注册会替换原有条目并保留其分发顺序。</para>
        /// </param>
        /// <param name="listener">
        ///     <para xml:lang="en">Callback receiving the typed original card and its replacement card.</para>
        ///     <para xml:lang="zh-CN">接收具体类型原卡牌及其替换卡牌的回调。</para>
        /// </param>
        public void RegisterFrom<TOriginal>(
            string listenerId,
            Action<TOriginal, CardModel> listener)
            where TOriginal : CardModel
        {
            ArgumentNullException.ThrowIfNull(listener);

            Register(
                listenerId,
                context => context.Original is TOriginal,
                context =>
                {
                    listener((TOriginal)context.Original, context.Replacement);
                    return Task.CompletedTask;
                });
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers or replaces an asynchronous listener for cards transformed from
        ///         <typeparamref name="TOriginal" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">注册或替换异步监听器，以处理从 <typeparamref name="TOriginal" /> 转化而来的卡牌。</para>
        /// </summary>
        /// <typeparam name="TOriginal">
        ///     <para xml:lang="en">Expected original card model type.</para>
        ///     <para xml:lang="zh-CN">预期的原卡牌模型类型。</para>
        /// </typeparam>
        /// <param name="listenerId">
        ///     <para xml:lang="en">Stable identifier unique within this mod; re-registering replaces the existing entry while preserving its dispatch order.</para>
        ///     <para xml:lang="zh-CN">在此模组内唯一的稳定标识；重复注册会替换原有条目并保留其分发顺序。</para>
        /// </param>
        /// <param name="listener">
        ///     <para xml:lang="en">Asynchronous callback receiving the typed original card and its replacement card.</para>
        ///     <para xml:lang="zh-CN">接收具体类型原卡牌及其替换卡牌的异步回调。</para>
        /// </param>
        public void RegisterFrom<TOriginal>(
            string listenerId,
            Func<TOriginal, CardModel, Task> listener)
            where TOriginal : CardModel
        {
            ArgumentNullException.ThrowIfNull(listener);

            Register(
                listenerId,
                context => context.Original is TOriginal,
                context => listener((TOriginal)context.Original, context.Replacement));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers or replaces a listener for cards transformed into
        ///         <typeparamref name="TReplacement" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">注册或替换监听器，以处理转化为 <typeparamref name="TReplacement" /> 的卡牌。</para>
        /// </summary>
        /// <typeparam name="TReplacement">
        ///     <para xml:lang="en">Expected replacement card model type.</para>
        ///     <para xml:lang="zh-CN">预期的替换卡牌模型类型。</para>
        /// </typeparam>
        /// <param name="listenerId">
        ///     <para xml:lang="en">Stable identifier unique within this mod; re-registering replaces the existing entry while preserving its dispatch order.</para>
        ///     <para xml:lang="zh-CN">在此模组内唯一的稳定标识；重复注册会替换原有条目并保留其分发顺序。</para>
        /// </param>
        /// <param name="listener">
        ///     <para xml:lang="en">Callback receiving the original card and the typed replacement card.</para>
        ///     <para xml:lang="zh-CN">接收原卡牌及具体类型替换卡牌的回调。</para>
        /// </param>
        public void RegisterTo<TReplacement>(
            string listenerId,
            Action<CardModel, TReplacement> listener)
            where TReplacement : CardModel
        {
            ArgumentNullException.ThrowIfNull(listener);

            Register(
                listenerId,
                context => context.Replacement is TReplacement,
                context =>
                {
                    listener(context.Original, (TReplacement)context.Replacement);
                    return Task.CompletedTask;
                });
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers or replaces an asynchronous listener for cards transformed into
        ///         <typeparamref name="TReplacement" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">注册或替换异步监听器，以处理转化为 <typeparamref name="TReplacement" /> 的卡牌。</para>
        /// </summary>
        /// <typeparam name="TReplacement">
        ///     <para xml:lang="en">Expected replacement card model type.</para>
        ///     <para xml:lang="zh-CN">预期的替换卡牌模型类型。</para>
        /// </typeparam>
        /// <param name="listenerId">
        ///     <para xml:lang="en">Stable identifier unique within this mod; re-registering replaces the existing entry while preserving its dispatch order.</para>
        ///     <para xml:lang="zh-CN">在此模组内唯一的稳定标识；重复注册会替换原有条目并保留其分发顺序。</para>
        /// </param>
        /// <param name="listener">
        ///     <para xml:lang="en">Asynchronous callback receiving the original card and the typed replacement card.</para>
        ///     <para xml:lang="zh-CN">接收原卡牌及具体类型替换卡牌的异步回调。</para>
        /// </param>
        public void RegisterTo<TReplacement>(
            string listenerId,
            Func<CardModel, TReplacement, Task> listener)
            where TReplacement : CardModel
        {
            ArgumentNullException.ThrowIfNull(listener);

            Register(
                listenerId,
                context => context.Replacement is TReplacement,
                context => listener(context.Original, (TReplacement)context.Replacement));
        }

        /// <summary>
        ///     <para xml:lang="en">Removes a listener registered by this mod.</para>
        ///     <para xml:lang="zh-CN">移除此模组注册的监听器。</para>
        /// </summary>
        /// <param name="listenerId">
        ///     <para xml:lang="en">Identifier of the listener to remove.</para>
        ///     <para xml:lang="zh-CN">要移除的监听器标识。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> if a listener with <paramref name="listenerId" /> was removed; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN">若移除了对应 <paramref name="listenerId" /> 的监听器则为 <see langword="true" />，否则为 <see langword="false" />。</para>
        /// </returns>
        public bool Unregister(string listenerId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(listenerId);

            lock (SyncRoot)
            {
                return Listeners.Remove((_modId, listenerId));
            }
        }

        internal static async Task NotifyTransformedAsync(
            CardModel original,
            CardModel replacement,
            CardPile originalPile,
            int originalPileIndex)
        {
            ArgumentNullException.ThrowIfNull(original);
            ArgumentNullException.ThrowIfNull(replacement);
            ArgumentNullException.ThrowIfNull(originalPile);

            var context = new ModCardTransformContext(original, replacement, originalPile, originalPileIndex);
            ListenerEntry[] listeners;
            lock (SyncRoot)
            {
                listeners = [.. Listeners.Values.OrderBy(static entry => entry.RegistrationOrder)];
            }

            foreach (var entry in listeners)
                try
                {
                    if (entry.Predicate(context))
                        await entry.Listener(context);
                }
                catch (Exception ex)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[ModCardTransformRegistry] Listener '{entry.ModId}/{entry.ListenerId}' failed for " +
                        $"{original.Id}: {ex}");
                    throw;
                }
        }

        private sealed record ListenerEntry(
            string ModId,
            string ListenerId,
            Func<ModCardTransformContext, bool> Predicate,
            Func<ModCardTransformContext, Task> Listener,
            long RegistrationOrder);
    }
}

using CombatStateLike = MegaCrit.Sts2.Core.Combat.ICombatState;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using System.Runtime.CompilerServices;
using STS2RitsuLib.Performance;

namespace STS2RitsuLib.Models.Capabilities
{
    /// <summary>
    ///     <para xml:lang="en">Listener resolved from a model, model capability, or global listener registry.</para>
    ///     <para xml:lang="zh-CN">从模型、模型能力或全局监听器注册表解析出的监听器。</para>
    /// </summary>
    /// <typeparam name="TListener">
    ///     <para xml:lang="en">Hook listener interface or class type.</para>
    ///     <para xml:lang="zh-CN">钩子监听器接口或类类型。</para>
    /// </typeparam>
    /// <param name="Listener">
    ///     <para xml:lang="en">Resolved listener instance.</para>
    ///     <para xml:lang="zh-CN">解析得到的监听器实例。</para>
    /// </param>
    /// <param name="Model">
    ///     <para xml:lang="en">
    ///         Backing <see cref="AbstractModel" /> associated with <paramref name="Listener" />, or <see langword="null" />
    ///         for non-model capabilities and global listeners.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         与 <paramref name="Listener" /> 关联的底层 <see cref="AbstractModel" />；非模型能力或全局监听器为
    ///         <see langword="null" />。
    ///     </para>
    /// </param>
    public readonly record struct ModelHookListener<TListener>(TListener Listener, AbstractModel? Model)
        where TListener : class;

    /// <summary>
    ///     <para xml:lang="en">Shared dispatcher for model- and capability-backed hook listener streams.</para>
    ///     <para xml:lang="zh-CN">由模型和能力提供的钩子监听器流所共用的分发器。</para>
    /// </summary>
    public static class ModelHookListenerDispatcher
    {
        /// <summary>
        ///     <para xml:lang="en">Resolves listeners from combat hook models, attached capabilities, and optional extra models.</para>
        ///     <para xml:lang="zh-CN">从战斗钩子模型、已附加能力与可选的额外模型中解析监听器。</para>
        /// </summary>
        /// <typeparam name="TListener">
        ///     <para xml:lang="en">Hook listener type to collect.</para>
        ///     <para xml:lang="zh-CN">要收集的钩子监听器类型。</para>
        /// </typeparam>
        /// <param name="combatState">
        ///     <para xml:lang="en">Active combat state supplying combat hook models.</para>
        ///     <para xml:lang="zh-CN">提供战斗钩子模型的当前战斗状态。</para>
        /// </param>
        /// <param name="extraModels">
        ///     <para xml:lang="en">Additional models (with <see langword="null" /> entries ignored) inspected after combat models.</para>
        ///     <para xml:lang="zh-CN">在战斗模型之后检查的额外模型（<see langword="null" /> 项会被忽略）。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Deduplicated listener stream in dispatch order.</para>
        ///     <para xml:lang="zh-CN">按分发顺序排列且已去重的监听器序列。</para>
        /// </returns>
        public static IEnumerable<ModelHookListener<TListener>> FromCombat<TListener>(
            CombatStateLike combatState,
            params AbstractModel?[] extraModels)
            where TListener : class
        {
            ArgumentNullException.ThrowIfNull(combatState);
            ArgumentNullException.ThrowIfNull(extraModels);
            return FromModelsCore<TListener>(
                ModelHookIndex.ScopeForInterface<TListener>(combatState.IterateHookListeners()), null, null,
                extraModels);
        }

        internal static IEnumerable<ModelHookListener<TListener>> FromCombat<TListener>(
            CombatStateLike combatState,
            ModelHookListenerRegistry<TListener> globalListeners,
            params AbstractModel?[] extraModels)
            where TListener : class
        {
            return FromModelsCore(ModelHookIndex.ScopeForInterface<TListener>(combatState.IterateHookListeners()),
                globalListeners, null, extraModels);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Resolves combat listeners and inserts an optional adapter immediately after each source model or
        ///         model-backed capability for which <paramref name="adapterResolver" /> returns one.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         解析战斗监听器；当 <paramref name="adapterResolver" /> 为来源模型或由模型承载的能力返回适配器时，
        ///         将该适配器紧接在对应来源之后插入。
        ///     </para>
        /// </summary>
        /// <typeparam name="TListener">
        ///     <para xml:lang="en">Hook listener type to collect.</para>
        ///     <para xml:lang="zh-CN">要收集的钩子监听器类型。</para>
        /// </typeparam>
        /// <param name="combatState">
        ///     <para xml:lang="en">Active combat state supplying combat hook models.</para>
        ///     <para xml:lang="zh-CN">提供战斗钩子模型的当前战斗状态。</para>
        /// </param>
        /// <param name="adapterResolver">
        ///     <para xml:lang="en">Callback returning an optional adapter listener for a model, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">为模型返回可选适配器监听器的回调，无适配器时返回 <see langword="null" />。</para>
        /// </param>
        /// <param name="extraModels">
        ///     <para xml:lang="en">Additional models (with <see langword="null" /> entries ignored) inspected after combat models.</para>
        ///     <para xml:lang="zh-CN">在战斗模型之后检查的额外模型（<see langword="null" /> 项会被忽略）。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Deduplicated listener stream including resolved adapters in dispatch order.</para>
        ///     <para xml:lang="zh-CN">包含已解析适配器、按分发顺序排列且已去重的监听器序列。</para>
        /// </returns>
        public static IEnumerable<ModelHookListener<TListener>> FromCombatWithAdapters<TListener>(
            CombatStateLike combatState,
            Func<AbstractModel, TListener?> adapterResolver,
            params AbstractModel?[] extraModels)
            where TListener : class
        {
            ArgumentNullException.ThrowIfNull(combatState);
            ArgumentNullException.ThrowIfNull(adapterResolver);
            ArgumentNullException.ThrowIfNull(extraModels);
            return FromModelsCore(combatState.IterateHookListeners(), null, adapterResolver, extraModels);
        }

        internal static IEnumerable<ModelHookListener<TListener>> FromCombatWithAdapters<TListener>(
            CombatStateLike combatState,
            ModelHookListenerRegistry<TListener> globalListeners,
            Func<AbstractModel, TListener?> adapterResolver,
            params AbstractModel?[] extraModels)
            where TListener : class
        {
            ArgumentNullException.ThrowIfNull(adapterResolver);
            return FromModelsCore(combatState.IterateHookListeners(), globalListeners, adapterResolver, extraModels);
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves listeners from run hook models, attached capabilities, and optional extra models.</para>
        ///     <para xml:lang="zh-CN">从本局钩子模型、已附加能力与可选的额外模型中解析监听器。</para>
        /// </summary>
        /// <typeparam name="TListener">
        ///     <para xml:lang="en">Hook listener type to collect.</para>
        ///     <para xml:lang="zh-CN">要收集的钩子监听器类型。</para>
        /// </typeparam>
        /// <param name="runState">
        ///     <para xml:lang="en">Active run state supplying run-level hook models.</para>
        ///     <para xml:lang="zh-CN">提供本局钩子模型的当前单局状态。</para>
        /// </param>
        /// <param name="combatState">
        ///     <para xml:lang="en">Optional active combat state included in hook enumeration, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">纳入钩子枚举的可选当前战斗状态，不在战斗中时为 <see langword="null" />。</para>
        /// </param>
        /// <param name="extraModels">
        ///     <para xml:lang="en">Additional models (with <see langword="null" /> entries ignored) inspected after run models.</para>
        ///     <para xml:lang="zh-CN">在本局模型之后检查的额外模型（<see langword="null" /> 项会被忽略）。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Deduplicated listener stream in dispatch order.</para>
        ///     <para xml:lang="zh-CN">按分发顺序排列且已去重的监听器序列。</para>
        /// </returns>
        public static IEnumerable<ModelHookListener<TListener>> FromRun<TListener>(
            IRunState runState,
            CombatStateLike? combatState,
            params AbstractModel?[] extraModels)
            where TListener : class
        {
            ArgumentNullException.ThrowIfNull(runState);
            ArgumentNullException.ThrowIfNull(extraModels);
            return FromModelsCore<TListener>(
                ModelHookIndex.ScopeForInterface<TListener>(runState.IterateHookListeners(combatState)), null, null,
                extraModels);
        }

        internal static IEnumerable<ModelHookListener<TListener>> FromRun<TListener>(
            IRunState runState,
            CombatStateLike? combatState,
            ModelHookListenerRegistry<TListener> globalListeners,
            params AbstractModel?[] extraModels)
            where TListener : class
        {
            return FromModels(ModelHookIndex.ScopeForInterface<TListener>(runState.IterateHookListeners(combatState)),
                globalListeners, extraModels);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Resolves listeners from an explicit model sequence, attached capabilities, and optional extra
        ///         models.
        ///     </para>
        ///     <para xml:lang="zh-CN">从显式模型序列、已附加能力与可选的额外模型中解析监听器。</para>
        /// </summary>
        /// <typeparam name="TListener">
        ///     <para xml:lang="en">Hook listener type to collect.</para>
        ///     <para xml:lang="zh-CN">要收集的钩子监听器类型。</para>
        /// </typeparam>
        /// <param name="models">
        ///     <para xml:lang="en">Primary sequence of models to inspect for listeners and attached capabilities.</para>
        ///     <para xml:lang="zh-CN">要检查监听器与已附加能力的主模型序列。</para>
        /// </param>
        /// <param name="extraModels">
        ///     <para xml:lang="en">Additional models (with <see langword="null" /> entries ignored) inspected after <paramref name="models" />.</para>
        ///     <para xml:lang="zh-CN">在 <paramref name="models" /> 之后检查的额外模型（<see langword="null" /> 项会被忽略）。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Deduplicated listener stream in dispatch order.</para>
        ///     <para xml:lang="zh-CN">按分发顺序排列且已去重的监听器序列。</para>
        /// </returns>
        public static IEnumerable<ModelHookListener<TListener>> FromModels<TListener>(
            IEnumerable<AbstractModel> models,
            params AbstractModel?[] extraModels)
            where TListener : class
        {
            ArgumentNullException.ThrowIfNull(models);
            ArgumentNullException.ThrowIfNull(extraModels);
            return FromModelsCore<TListener>(models, null, null, extraModels);
        }

        internal static IEnumerable<ModelHookListener<TListener>> FromModels<TListener>(
            IEnumerable<AbstractModel> models,
            ModelHookListenerRegistry<TListener> globalListeners,
            params AbstractModel?[] extraModels)
            where TListener : class
        {
            return FromModelsCore(models, globalListeners, null, extraModels);
        }

        private static IEnumerable<ModelHookListener<TListener>> FromModelsCore<TListener>(
            IEnumerable<AbstractModel> models,
            ModelHookListenerRegistry<TListener>? globalListeners,
            Func<AbstractModel, TListener?>? adapterResolver,
            params AbstractModel?[] extraModels)
            where TListener : class
        {
            ListenerSet<TListener> seen = default;
            HashSet<AbstractModel>? adaptedModels = null;

            try
            {
                foreach (var model in models)
                {
                    if (model is TListener modelListener && seen.Add(modelListener))
                        yield return new(modelListener, model);

                    if (TryResolveAdapter(model, adapterResolver, ref adaptedModels, ref seen, out var adapter))
                        yield return new(adapter, model);

                    if (!ModelCapabilities.HasAnyAttachedCapabilities ||
                        !ModelCapabilities.TryGet(model, out var capabilities) ||
                        capabilities.Count == 0)
                        continue;

                    var candidates = capabilities.GetAttachedSnapshot();
                    foreach (var capability in candidates)
                    {
                        if (!ReferenceEquals(capability.Owner, model))
                            continue;

                        if (capability is TListener listener && seen.Add(listener))
                            yield return new(listener, capability as AbstractModel);

                        if (capability is AbstractModel capabilityModel &&
                            TryResolveAdapter(capabilityModel, adapterResolver, ref adaptedModels, ref seen,
                                out adapter))
                            yield return new(adapter, capabilityModel);
                    }
                }

                foreach (var model in extraModels)
                {
                    switch (model)
                    {
                        case null:
                            continue;
                        case TListener modelListener when seen.Add(modelListener):
                            yield return new(modelListener, model);
                            break;
                    }

                    if (TryResolveAdapter(model, adapterResolver, ref adaptedModels, ref seen, out var adapter))
                        yield return new(adapter, model);

                    if (!ModelCapabilities.HasAnyAttachedCapabilities ||
                        !ModelCapabilities.TryGet(model, out var capabilities) ||
                        capabilities.Count == 0)
                        continue;

                    var candidates = capabilities.GetAttachedSnapshot();
                    foreach (var capability in candidates)
                    {
                        if (!ReferenceEquals(capability.Owner, model))
                            continue;

                        if (capability is TListener listener && seen.Add(listener))
                            yield return new(listener, capability as AbstractModel);

                        if (capability is AbstractModel capabilityModel &&
                            TryResolveAdapter(capabilityModel, adapterResolver, ref adaptedModels, ref seen,
                                out adapter))
                            yield return new(adapter, capabilityModel);
                    }
                }

                if (globalListeners == null)
                    yield break;

                foreach (var listener in globalListeners.Snapshot())
                    if (seen.Add(listener))
                        yield return new(listener, null);
            }
            finally
            {
                seen.Dispose();
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool TryResolveAdapter<TListener>(AbstractModel model,
            Func<AbstractModel, TListener?>? adapterResolver, ref HashSet<AbstractModel>? adaptedModels,
            ref ListenerSet<TListener> seen, out TListener adapter) where TListener : class
        {
            adapter = null!;
            if (adapterResolver == null || adaptedModels?.Contains(model) == true)
                return false;

            var savedQuery = ModelHookIndex.SuspendCurrentQuery();
            TListener? resolved;
            try
            {
                resolved = adapterResolver(model);
            }
            finally
            {
                ModelHookIndex.RestoreCurrentQuery(savedQuery);
            }

            if (resolved == null)
                return false;

            adaptedModels ??= new(ReferenceEqualityComparer.Instance);
            adaptedModels.Add(model);
            if (!seen.Add(resolved))
                return false;

            adapter = resolved;
            return true;
        }

        private struct ListenerSet<TListener> where TListener : class
        {
            private const int MaxRetainedListeners = 128;
            [ThreadStatic] private static HashSet<TListener>? _available;
            private TListener? _first;
            private HashSet<TListener>? _multiple;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal bool Add(TListener listener)
            {
                if (_multiple != null)
                    return _multiple.Add(listener);
                if (_first == null)
                {
                    _first = listener;
                    return true;
                }

                if (ReferenceEquals(_first, listener))
                    return false;

                _multiple = _available ?? new(ReferenceEqualityComparer.Instance);
                _available = null;
                _multiple.Add(_first);
                _multiple.Add(listener);
                return true;
            }

            internal void Dispose()
            {
                if (_multiple == null)
                    return;

                var retain = _multiple.Count <= MaxRetainedListeners && _available == null;
                _multiple.Clear();
                if (retain)
                    _available = _multiple;
                _multiple = null;
                _first = null;
            }
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Thread-safe process-wide hook listener registry.</para>
    ///     <para xml:lang="zh-CN">线程安全的进程级钩子监听器注册表。</para>
    /// </summary>
    /// <typeparam name="TListener">
    ///     <para xml:lang="en">Hook listener type stored by this registry.</para>
    ///     <para xml:lang="zh-CN">此注册表存储的钩子监听器类型。</para>
    /// </typeparam>
    internal sealed class ModelHookListenerRegistry<TListener>
        where TListener : class
    {
        private readonly List<TListener> _listeners = [];
        private readonly Lock _syncRoot = new();
        private TListener[] _snapshot = [];

        internal void Register(TListener listener)
        {
            ArgumentNullException.ThrowIfNull(listener);
            lock (_syncRoot)
            {
                if (_listeners.Contains(listener))
                    return;

                _listeners.Add(listener);
                Volatile.Write(ref _snapshot, [.. _listeners]);
            }
        }

        internal TListener[] Snapshot()
        {
            return Volatile.Read(ref _snapshot);
        }
    }
}

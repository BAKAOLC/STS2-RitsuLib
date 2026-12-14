using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Performance;

namespace STS2RitsuLib.Models.Capabilities
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Opt-in contract for model-backed capabilities that should receive the owner's vanilla model hook callbacks.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         基于模型的能力可实现此可选契约，以接收所属模型的游戏原版模型钩子回调。
    ///     </para>
    /// </summary>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         Gameplay-affecting multiplayer logic should use this path because vanilla hooks await model callbacks
    ///         deterministically.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         影响多人同步的游戏逻辑应使用此路径，因为游戏原版钩子会按确定性顺序等待模型回调完成。
    ///     </para>
    /// </remarks>
    public interface IModelCapabilityHookListener
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Indicates whether this capability is inserted into its owning model's vanilla hook listener stream.
        ///         Defaults to <see langword="true" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">指示此能力是否加入所属模型的游戏原版钩子监听器流；默认为 <see langword="true" />。</para>
        /// </summary>
        bool ShouldReceiveOwnerHooks => true;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Execution order relative to the owning model. Negative values run before the owner; zero and positive
        ///         values run after the owner, with ties preserving capability order. Defaults to <c>0</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         相对所属模型的执行顺序。负值先于所属模型运行，零和正值在所属模型之后运行；数值相同时保持能力附加顺序。默认为 <c>0</c>。
        ///     </para>
        /// </summary>
        int OwnerHookOrder => 0;
    }

    internal static class ModelCapabilityHookListeners
    {
        private static readonly object NoOwnerHookCapabilitiesMarker = new();

        private static readonly ConditionalWeakTable<AbstractModel, object> OwnersWithoutHookCapabilities = [];

        internal static void InvalidateDefaultCapabilitySourceCache()
        {
            OwnersWithoutHookCapabilities.Clear();
            ModelHookIndex.InvalidateGlobal();
        }

        internal static void InvalidateOwnerHookCapabilityCache(AbstractModel owner)
        {
            OwnersWithoutHookCapabilities.Remove(owner);
            ModelHookIndex.InvalidateCard(owner);
        }

        internal static IEnumerable<AbstractModel> ExpandOwnerHookListeners(IEnumerable<AbstractModel> owners)
        {
            foreach (var owner in owners)
            {
                if (owner is IModelCapability capability)
                {
                    if (capability.Owner == null)
                        yield return owner;
                    continue;
                }

                if ((!ModelCapabilities.HasEverAttached(ModelCapabilityInterfaceFlags.OwnerHookListener) &&
                     !ModelCapabilityDefaults.HasAnyModifiers &&
                     owner is not IModelCapabilitySource) ||
                    OwnersWithoutHookCapabilities.TryGetValue(owner, out _))
                {
                    yield return owner;
                    continue;
                }

                var capabilities = GetOwnerHookCapabilities(owner);
                if (capabilities.Count == 0)
                {
                    yield return owner;
                    continue;
                }

                var index = 0;

                for (; index < capabilities.Count && capabilities[index].OwnerHookOrder < 0; index++)
                {
                    var entry = capabilities[index];
                    if (TryGetStillAttachedModel(entry, owner, out var model))
                        yield return model;
                }

                yield return owner;

                for (; index < capabilities.Count; index++)
                {
                    var entry = capabilities[index];
                    if (TryGetStillAttachedModel(entry, owner, out var model))
                        yield return model;
                }
            }
        }

        private static OwnerHookCapabilitySnapshot GetOwnerHookCapabilities(AbstractModel owner)
        {
            if (!ModelCapabilities.TryGet(owner, out var collection))
            {
                if (!ModelCapabilityDefaults.HasDefaultCapabilitySource(owner))
                {
                    MarkOwnerWithoutHookCapabilities(owner);
                    return default;
                }

                var savedQuery = ModelHookIndex.SuspendCurrentQuery();
                try
                {
                    collection = ModelCapabilities.Get(owner);
                }
                finally
                {
                    ModelHookIndex.RestoreCurrentQuery(savedQuery);
                }
            }

            if (collection.Count == 0 ||
                (collection.InterfaceMask & ModelCapabilityInterfaceFlags.OwnerHookListener) == 0)
            {
                MarkOwnerWithoutHookCapabilities(owner);
                return default;
            }

            var capabilities = collection.GetOwnerHookCandidateSnapshot();
            if (capabilities.Length == 0)
            {
                MarkOwnerWithoutHookCapabilities(owner);
                return default;
            }

            OwnerHookCapabilityEntry? singleListener = null;
            List<OwnerHookCapabilityEntry>? listeners = null;
            var savedGetterQuery = ModelHookIndex.SuspendCurrentQuery();
            try
            {
                for (var index = 0; index < capabilities.Length; index++)
                {
                    var capability = capabilities[index];
                    if (capability is not (IModelCapabilityHookListener { ShouldReceiveOwnerHooks: true } listener
                        and AbstractModel model))
                        continue;

                    var entry = new OwnerHookCapabilityEntry(capability, model, listener.OwnerHookOrder, index);
                    if (!singleListener.HasValue)
                    {
                        singleListener = entry;
                        continue;
                    }

                    listeners ??= new(capabilities.Length)
                    {
                        singleListener.Value,
                    };
                    listeners.Add(entry);
                }
            }
            finally
            {
                ModelHookIndex.RestoreCurrentQuery(savedGetterQuery);
            }

            if (listeners == null)
                return new(singleListener);

            listeners.Sort(static (left, right) =>
            {
                var order = left.OwnerHookOrder.CompareTo(right.OwnerHookOrder);
                return order != 0 ? order : left.Index.CompareTo(right.Index);
            });

            return new(listeners);
        }

        private static void MarkOwnerWithoutHookCapabilities(AbstractModel owner)
        {
            OwnersWithoutHookCapabilities.TryAdd(owner, NoOwnerHookCapabilitiesMarker);
        }

        private static bool TryGetStillAttachedModel(
            OwnerHookCapabilityEntry entry,
            AbstractModel owner,
            out AbstractModel model)
        {
            model = entry.Model;
            return ReferenceEquals(entry.Capability.Owner, owner);
        }

        private readonly record struct OwnerHookCapabilityEntry(
            IModelCapability Capability,
            AbstractModel Model,
            int OwnerHookOrder,
            int Index);

        private readonly struct OwnerHookCapabilitySnapshot
        {
            private readonly OwnerHookCapabilityEntry? _single;
            private readonly List<OwnerHookCapabilityEntry>? _multiple;

            public OwnerHookCapabilitySnapshot(OwnerHookCapabilityEntry? single)
            {
                _single = single;
                _multiple = null;
            }

            public OwnerHookCapabilitySnapshot(List<OwnerHookCapabilityEntry> multiple)
            {
                _single = null;
                _multiple = multiple;
            }

            public int Count => _multiple?.Count ?? (_single.HasValue ? 1 : 0);

            public OwnerHookCapabilityEntry this[int index]
            {
                get
                {
                    if (_multiple != null)
                        return _multiple[index];
                    if (index == 0 && _single is { } single)
                        return single;

                    throw new ArgumentOutOfRangeException(nameof(index));
                }
            }
        }
    }
}

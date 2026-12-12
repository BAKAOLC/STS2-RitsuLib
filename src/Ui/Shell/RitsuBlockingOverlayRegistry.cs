using Godot;

namespace STS2RitsuLib.Ui.Shell
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Tracks active blocking <see cref="CanvasLayer" /> overlays so lower layers and shortcut handlers
    ///         can defer cancel/navigation input while a blocking overlay is visible.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         跟踪当前活动的阻塞式 <see cref="CanvasLayer" /> 叠层，使下层界面与快捷键处理器在阻塞叠层可见时
    ///         能够避让取消与导航输入。
    ///     </para>
    /// </summary>
    public static class RitsuBlockingOverlayRegistry
    {
        private static readonly Dictionary<CanvasLayer, LayerRegistration> Registrations = [];

        /// <summary>
        ///     <para xml:lang="en">Gets a monotonic generation counter incremented when active blocking layers change.</para>
        ///     <para xml:lang="zh-CN">获取在活动阻塞叠层集合变化时单调递增的代际计数。</para>
        /// </summary>
        public static long Generation { get; private set; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Raised when a blocking overlay is registered, unregistered, enters or exits the scene tree, or
        ///         toggles visibility.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当阻塞叠层注册、注销、进出场景树或切换可见性时触发。
        ///     </para>
        /// </summary>
        public static event Action? Changed;

        /// <summary>
        ///     <para xml:lang="en">Registers <paramref name="layer" /> as an active blocking overlay and returns a lease to unregister it.</para>
        ///     <para xml:lang="zh-CN">将 <paramref name="layer" /> 注册为活动阻塞叠层，并返回用于注销的租约。</para>
        /// </summary>
        public static IDisposable Acquire(CanvasLayer layer)
        {
            ArgumentNullException.ThrowIfNull(layer);
            PruneInvalid();
            var entry = GetOrAddEntry(layer, out var added);
            entry.LeaseCount++;
            if (added)
                NotifyChanged();
            return new BlockingOverlayLease(layer);
        }

        /// <summary>
        ///     <para xml:lang="en">Registers <paramref name="layer" /> as an active blocking overlay.</para>
        ///     <para xml:lang="zh-CN">将 <paramref name="layer" /> 注册为活动阻塞叠层。</para>
        /// </summary>
        public static void Register(CanvasLayer layer)
        {
            ArgumentNullException.ThrowIfNull(layer);
            PruneInvalid();
            var entry = GetOrAddEntry(layer, out var added);
            if (entry.ExplicitRegistered && !added)
                return;

            entry.ExplicitRegistered = true;
            if (added)
                NotifyChanged();
        }

        /// <summary>
        ///     <para xml:lang="en">Unregisters <paramref name="layer" /> from active blocking overlays.</para>
        ///     <para xml:lang="zh-CN">将 <paramref name="layer" /> 从活动阻塞叠层中注销。</para>
        /// </summary>
        public static void Unregister(CanvasLayer layer)
        {
            ArgumentNullException.ThrowIfNull(layer);
            var removed = false;
            if (Registrations.TryGetValue(layer, out var entry))
            {
                entry.ExplicitRegistered = false;
                if (entry.LeaseCount <= 0)
                {
                    RemoveEntry(layer, entry);
                    removed = true;
                }
            }

            var pruned = PruneInvalid();
            if (removed || pruned)
                NotifyChanged();
        }

        /// <summary>
        ///     <para xml:lang="en">Returns whether any visible blocking overlay is currently active in <paramref name="viewport" />.</para>
        ///     <para xml:lang="zh-CN">返回 <paramref name="viewport" /> 中当前是否存在可见的活动阻塞叠层。</para>
        /// </summary>
        public static bool HasActiveBlockingOverlay(Viewport? viewport)
        {
            if (Registrations.Count == 0)
                return false;

            var viewportId = viewport != null && GodotObject.IsInstanceValid(viewport)
                ? viewport.GetInstanceId()
                : 0UL;

            List<CanvasLayer>? invalid = null;
            var found = false;
            foreach (var layer in Registrations.Keys)
            {
                if (!GodotObject.IsInstanceValid(layer))
                {
                    (invalid ??= []).Add(layer);
                    continue;
                }

                if (!layer.IsInsideTree() || !layer.Visible)
                    continue;

                if (viewportId == 0UL)
                {
                    found = true;
                    break;
                }

                var layerViewport = layer.GetViewport();
                if (layerViewport != null && layerViewport.GetInstanceId() == viewportId)
                {
                    found = true;
                    break;
                }
            }

            if (invalid != null)
            {
                foreach (var dead in invalid)
                    Registrations.Remove(dead);
                NotifyChanged();
            }

            return found;
        }

        /// <summary>
        ///     <para xml:lang="en">Returns whether <paramref name="control" /> is hosted inside an active visible blocking overlay.</para>
        ///     <para xml:lang="zh-CN">返回 <paramref name="control" /> 是否位于某个活动且可见的阻塞叠层之内。</para>
        /// </summary>
        public static bool IsFocusUnderActiveBlockingOverlay(Control? control)
        {
            if (control == null || Registrations.Count == 0 || !GodotObject.IsInstanceValid(control))
                return false;

            for (Node? current = control; current != null; current = current.GetParent())
            {
                if (current is not CanvasLayer layer)
                    continue;

                if (Registrations.ContainsKey(layer) && layer.IsInsideTree() && layer.Visible)
                    return true;
            }

            return false;
        }

        private static LayerRegistration GetOrAddEntry(CanvasLayer layer, out bool added)
        {
            if (Registrations.TryGetValue(layer, out var existing))
            {
                added = false;
                return existing;
            }

            var entry = new LayerRegistration(OnRegisteredLayerStateChanged);
            Registrations.Add(layer, entry);
            if (GodotObject.IsInstanceValid(layer))
            {
                layer.VisibilityChanged += entry.StateChangedHandler;
                layer.TreeEntered += entry.StateChangedHandler;
                layer.TreeExited += entry.StateChangedHandler;
            }

            added = true;
            return entry;
        }

        private static void RemoveEntry(CanvasLayer layer, LayerRegistration entry)
        {
            Registrations.Remove(layer);
            if (!GodotObject.IsInstanceValid(layer))
                return;

            layer.VisibilityChanged -= entry.StateChangedHandler;
            layer.TreeEntered -= entry.StateChangedHandler;
            layer.TreeExited -= entry.StateChangedHandler;
        }

        private static void ReleaseLease(CanvasLayer layer)
        {
            var removed = false;
            if (Registrations.TryGetValue(layer, out var entry))
            {
                entry.LeaseCount = Math.Max(0, entry.LeaseCount - 1);
                if (entry is { ExplicitRegistered: false, LeaseCount: 0 })
                {
                    RemoveEntry(layer, entry);
                    removed = true;
                }
            }

            var pruned = PruneInvalid();
            if (removed || pruned)
                NotifyChanged();
        }

        private static void OnRegisteredLayerStateChanged()
        {
            PruneInvalid();
            NotifyChanged();
        }

        private static bool PruneInvalid()
        {
            List<CanvasLayer>? invalid = null;
            foreach (var layer in Registrations.Keys)
                if (!GodotObject.IsInstanceValid(layer))
                    (invalid ??= []).Add(layer);

            if (invalid == null)
                return false;

            foreach (var layer in invalid)
                Registrations.Remove(layer);
            return true;
        }

        private static void NotifyChanged()
        {
            Generation++;
            var handlers = Changed?.GetInvocationList();
            if (handlers == null)
                return;

            foreach (var handler in handlers)
                try
                {
                    ((Action)handler).Invoke();
                }
                catch (Exception ex)
                {
                    RitsuLibFramework.Logger.Warn($"[UiLayer] Blocking overlay Changed callback failed: {ex}");
                }
        }

        private sealed class LayerRegistration(Action stateChangedHandler)
        {
            public Action StateChangedHandler { get; } = stateChangedHandler;
            public bool ExplicitRegistered { get; set; }
            public int LeaseCount { get; set; }
        }

        private sealed class BlockingOverlayLease(CanvasLayer layer) : IDisposable
        {
            private int _disposed;

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _disposed, 1) == 0)
                    ReleaseLease(layer);
            }
        }
    }
}

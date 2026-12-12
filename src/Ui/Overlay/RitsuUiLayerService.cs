using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Capstones;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Ui.Shell;

namespace STS2RitsuLib.Ui.Overlay
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Identifies well-known native STS2 UI containers that mods may inspect or attach nodes beneath.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         标识模组可查询或在其下挂载节点的 STS2 原生界面容器槽位。
    ///     </para>
    /// </summary>
    public enum RitsuNativeUiSlot
    {
        /// <summary>
        ///     <para xml:lang="en">The root <see cref="NGame" /> node.</para>
        ///     <para xml:lang="zh-CN"><see cref="NGame" /> 根节点。</para>
        /// </summary>
        GameRoot,

        /// <summary>
        ///     <para xml:lang="en">The active run's <c>NRun.GlobalUi</c> container.</para>
        ///     <para xml:lang="zh-CN">当前对局的 <c>NRun.GlobalUi</c> 容器。</para>
        /// </summary>
        RunGlobalUi,

        /// <summary>
        ///     <para xml:lang="en">The active combat room's <c>NCombatRoom.Ui</c> container.</para>
        ///     <para xml:lang="zh-CN">当前战斗房间的 <c>NCombatRoom.Ui</c> 容器。</para>
        /// </summary>
        CombatRoomUi,

        /// <summary>
        ///     <para xml:lang="en">The run's <c>NCapstoneContainer</c> overlay container.</para>
        ///     <para xml:lang="zh-CN">当前对局的 <c>NCapstoneContainer</c> 顶层界面容器。</para>
        /// </summary>
        CapstoneContainer,

        /// <summary>
        ///     <para xml:lang="en">The run's <c>NTopBar</c> node.</para>
        ///     <para xml:lang="zh-CN">当前对局的 <c>NTopBar</c> 顶部栏节点。</para>
        /// </summary>
        TopBar,
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Configures automatic visibility rules for a managed <see cref="RitsuOverlayLayerHost" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为托管的 <see cref="RitsuOverlayLayerHost" /> 配置自动显隐策略。
    ///     </para>
    /// </summary>
    public sealed record RitsuOverlayVisibilityPolicy
    {
        /// <summary>
        ///     <para xml:lang="en">A policy that never hides the layer automatically.</para>
        ///     <para xml:lang="zh-CN">永不自动隐藏叠层的默认策略。</para>
        /// </summary>
        public static RitsuOverlayVisibilityPolicy AlwaysVisible { get; } = new();

        /// <summary>
        ///     <para xml:lang="en">When <see langword="true" />, the layer is only visible while <see cref="NCombatRoom.Instance" /> is active.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时，仅在 <see cref="NCombatRoom.Instance" /> 活动期间可见。</para>
        /// </summary>
        public bool CombatOnly { get; init; }

        /// <summary>
        ///     <para xml:lang="en">When <see langword="true" />, hides the layer while a native capstone screen is open.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时，在原生顶层界面打开时自动隐藏。</para>
        /// </summary>
        public bool HideWhenCapstoneOpen { get; init; }

        /// <summary>
        ///     <para xml:lang="en">When <see langword="true" />, hides the layer while a RitsuLib modal or blocking overlay is active.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时，在 RitsuLib 模态框或阻塞叠层活动时自动隐藏。</para>
        /// </summary>
        public bool HideWhenBlockingOverlayActive { get; init; }

        /// <summary>
        ///     <para xml:lang="en">When <see langword="true" />, hides the layer while a RitsuLib primary workspace (Mod Settings or Debug Tools) is open.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时，在 RitsuLib 主工作区（模组设置或开发者工具）打开时自动隐藏。</para>
        /// </summary>
        public bool HideWhenWorkspaceOpen { get; init; }

        /// <summary>
        ///     <para xml:lang="en">When <see langword="true" />, hides the layer while the game screen transition overlay is visible.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时，在游戏切屏过渡动画可见时自动隐藏。</para>
        /// </summary>
        public bool HideDuringTransition { get; init; }

        /// <summary>
        ///     <para xml:lang="en">Optional custom visibility predicate evaluated alongside built-in flags.</para>
        ///     <para xml:lang="zh-CN">与内置策略标记一并评估的可选自定义可见性谓词。</para>
        /// </summary>
        public Func<bool>? CustomVisibilityPredicate { get; init; }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Represents a managed Godot <see cref="CanvasLayer" /> host created by <see cref="RitsuUiLayerService" />,
    ///         providing a full-rect root container, a dedicated hover-tip container, and optional automatic visibility.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         表示由 <see cref="RitsuUiLayerService" /> 创建的托管 Godot <see cref="CanvasLayer" /> 宿主，
    ///         提供全屏根容器、专用悬浮提示容器及可选的自动显隐策略。
    ///     </para>
    /// </summary>
    public sealed class RitsuOverlayLayerHost : IDisposable
    {
        private readonly IDisposable? _hoverTipLease;
        private readonly IDisposable? _gameReadyLease;
        private int _disposed;
        private bool _attached;
        private bool _userVisible = true;
        private RitsuOverlayVisibilityPolicy _policy;

        internal RitsuOverlayLayerHost(
            string name,
            int layer,
            RitsuOverlayVisibilityPolicy policy,
            bool registerHoverTips)
        {
            _policy = policy;
            CanvasLayer = new()
            {
                Name = name,
                Layer = layer,
                ProcessMode = Node.ProcessModeEnum.Always,
            };

            Root = new()
            {
                Name = $"{name}Root",
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            Root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            CanvasLayer.AddChild(Root);

            HoverTipLayer = new()
            {
                Name = $"{name}HoverTips",
                MouseFilter = Control.MouseFilterEnum.Ignore,
                ZIndex = 900,
            };
            HoverTipLayer.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            CanvasLayer.AddChild(HoverTipLayer);

            if (registerHoverTips)
                _hoverTipLease = RitsuUiLayerService.RegisterHoverTipContainer(Root, HoverTipLayer);

            if (!TryAttachNow(NGame.Instance))
                _gameReadyLease = RitsuLibFramework.SubscribeLifecycleOnce<GameReadyEvent>(evt =>
                {
                    if (Volatile.Read(ref _disposed) == 0)
                        TryAttachNow(evt.Game);
                });
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the underlying <see cref="CanvasLayer" />.</para>
        ///     <para xml:lang="zh-CN">获取底层的 <see cref="CanvasLayer" /> 节点。</para>
        /// </summary>
        public CanvasLayer CanvasLayer { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the full-rect <see cref="Control" /> container where mod controls should be added.</para>
        ///     <para xml:lang="zh-CN">获取供模组挂载控件的全屏 <see cref="Control" /> 根容器。</para>
        /// </summary>
        public Control Root { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the dedicated hover-tip container layered above <see cref="Root" />.</para>
        ///     <para xml:lang="zh-CN">获取位于 <see cref="Root" /> 之上的专用悬浮提示容器。</para>
        /// </summary>
        public Control HoverTipLayer { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets or sets the <see cref="CanvasLayer.Layer" /> z-order value.</para>
        ///     <para xml:lang="zh-CN">获取或设置 <see cref="CanvasLayer.Layer" /> 层级值。</para>
        /// </summary>
        public int Layer
        {
            get => GodotObject.IsInstanceValid(CanvasLayer) ? CanvasLayer.Layer : 0;
            set
            {
                if (GodotObject.IsInstanceValid(CanvasLayer))
                    CanvasLayer.Layer = value;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Gets or sets whether the caller wants this layer visible before visibility policy checks.</para>
        ///     <para xml:lang="zh-CN">获取或设置调用方期望的显隐状态（仍受自动显隐策略约束）。</para>
        /// </summary>
        public bool Visible
        {
            get => _userVisible;
            set
            {
                _userVisible = value;
                RefreshVisibility();
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Gets or sets the automatic visibility policy for this layer.</para>
        ///     <para xml:lang="zh-CN">获取或设置此叠层的自动显隐策略。</para>
        /// </summary>
        public RitsuOverlayVisibilityPolicy VisibilityPolicy
        {
            get => _policy;
            set
            {
                _policy = value ?? RitsuOverlayVisibilityPolicy.AlwaysVisible;
                RefreshVisibility();
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Re-evaluates the effective visibility immediately.</para>
        ///     <para xml:lang="zh-CN">立即重新计算并应用有效可见性。</para>
        /// </summary>
        public void RefreshVisibility()
        {
            if (Volatile.Read(ref _disposed) != 0 || !GodotObject.IsInstanceValid(CanvasLayer))
                return;

            CanvasLayer.Visible = _userVisible && EvaluatePolicy(_policy, CanvasLayer);
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
                return;

            _gameReadyLease?.Dispose();
            _hoverTipLease?.Dispose();
            RitsuUiLayerService.UnregisterHost(this);

            if (!GodotObject.IsInstanceValid(CanvasLayer))
                return;

            CanvasLayer.GetParent()?.RemoveChild(CanvasLayer);
            CanvasLayer.QueueFree();
        }

        private bool TryAttachNow(Node? gameNode)
        {
            if (_attached || Volatile.Read(ref _disposed) != 0 || !GodotObject.IsInstanceValid(CanvasLayer))
                return _attached;
            if (gameNode == null || !GodotObject.IsInstanceValid(gameNode) || !gameNode.IsInsideTree() ||
                !gameNode.IsNodeReady())
                return false;

            gameNode.AddChild(CanvasLayer);
            _attached = true;
            RefreshVisibility();
            return true;
        }

        private static bool EvaluatePolicy(RitsuOverlayVisibilityPolicy policy, CanvasLayer layer)
        {
            if (policy.CombatOnly && NCombatRoom.Instance == null)
                return false;

            if (policy.HideWhenCapstoneOpen && NCapstoneContainer.Instance is { InUse: true })
                return false;

            if (policy.HideWhenWorkspaceOpen && RitsuOverlayHostService.TryGetActiveScreen(out _))
                return false;

            if (policy.HideWhenBlockingOverlayActive)
            {
                var viewport = layer.IsInsideTree() ? layer.GetViewport() : NGame.Instance?.GetViewport();
                if (ModSettingsModalHost.HasActiveModal(viewport) ||
                    RitsuBlockingOverlayRegistry.HasActiveBlockingOverlay(viewport))
                    return false;
            }

            if (policy.HideDuringTransition &&
                NGame.Instance?.Transition is { } transition &&
                GodotObject.IsInstanceValid(transition) &&
                transition.Visible)
                return false;

            if (policy.CustomVisibilityPredicate != null)
                try
                {
                    if (!policy.CustomVisibilityPredicate())
                        return false;
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    RitsuLibFramework.Logger.Warn($"[UiLayer] Visibility predicate failed: {ex.Message}");
                }

            return true;
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides multi-layer UI hosting, native container lookup, active-screen provider registration, and
    ///         hover-tip layer routing for mods.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为模组提供多层级 UI 托管、原生容器定位、活动屏幕提供器注册及悬浮提示层路由能力。
    ///     </para>
    /// </summary>
    public static class RitsuUiLayerService
    {
        private static readonly Lock SyncRoot = new();
        private static readonly List<RitsuOverlayLayerHost> ManagedHosts = [];
        private static readonly List<ScreenProviderEntry> ScreenProviders = [];
        private static readonly List<HoverTipContainerEntry> HoverTipContainers = [];
        private static int _activeScreenHooked;
        private static long _nextEntryId;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a managed <see cref="RitsuOverlayLayerHost" /> at the specified <see cref="RitsuUiLayer" /> band.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在指定的 <see cref="RitsuUiLayer" /> 层级创建受管的 <see cref="RitsuOverlayLayerHost" /> 宿主。
        ///     </para>
        /// </summary>
        /// <param name="name">
        ///     <para xml:lang="en">Node name assigned to the created <see cref="CanvasLayer" />.</para>
        ///     <para xml:lang="zh-CN">赋予所创建 <see cref="CanvasLayer" /> 的节点名称。</para>
        /// </param>
        /// <param name="layer">
        ///     <para xml:lang="en">Godot <c>CanvasLayer.Layer</c> z-order value (see <see cref="RitsuUiLayer" />).</para>
        ///     <para xml:lang="zh-CN">Godot <c>CanvasLayer.Layer</c> 层级值（参见 <see cref="RitsuUiLayer" />）。</para>
        /// </param>
        /// <param name="policy">
        ///     <para xml:lang="en">Optional automatic visibility policy.</para>
        ///     <para xml:lang="zh-CN">可选的自动显隐策略。</para>
        /// </param>
        /// <param name="registerHoverTips">
        ///     <para xml:lang="en">When <see langword="true" />, automatically routes STS2 hover tips created by controls inside this layer to its hover-tip container.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时，自动将此层内控件创建的 STS2 悬浮提示路由到该层的提示容器。</para>
        /// </param>
        public static RitsuOverlayLayerHost CreateLayer(
            string name,
            int layer = RitsuUiLayer.PersistentHud,
            RitsuOverlayVisibilityPolicy? policy = null,
            bool registerHoverTips = true)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            EnsureActiveScreenHooked();

            var host = new RitsuOverlayLayerHost(
                name.Trim(),
                layer,
                policy ?? RitsuOverlayVisibilityPolicy.AlwaysVisible,
                registerHoverTips);
            lock (SyncRoot)
            {
                ManagedHosts.Add(host);
            }

            return host;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Refreshes automatic visibility evaluation for all currently registered managed layer hosts.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         立即刷新所有已注册托管层级宿主的自动显隐状态。
        ///     </para>
        /// </summary>
        public static void RefreshAllLayerVisibility()
        {
            RitsuOverlayLayerHost[] snapshot;
            lock (SyncRoot)
            {
                snapshot = [.. ManagedHosts];
            }

            foreach (var host in snapshot)
                host.RefreshVisibility();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Tries to resolve a well-known native STS2 UI host node for <paramref name="slot" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尝试解析 <paramref name="slot" /> 对应的 STS2 原生界面宿主节点。
        ///     </para>
        /// </summary>
        public static bool TryGetNativeHost(RitsuNativeUiSlot slot, out Node host)
        {
            Node? candidate = slot switch
            {
                RitsuNativeUiSlot.GameRoot => NGame.Instance,
                RitsuNativeUiSlot.RunGlobalUi => NRun.Instance?.GlobalUi,
                RitsuNativeUiSlot.CombatRoomUi => NCombatRoom.Instance?.Ui,
                RitsuNativeUiSlot.CapstoneContainer => NCapstoneContainer.Instance,
                RitsuNativeUiSlot.TopBar => NRun.Instance?.GlobalUi?.TopBar,
                _ => null,
            };

            if (candidate != null && GodotObject.IsInstanceValid(candidate))
            {
                host = candidate;
                return true;
            }

            host = null!;
            return false;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a provider that can claim the active <see cref="IScreenContext" /> for controller and
        ///         keyboard navigation when a mod overlay is open. Higher <paramref name="priority" /> values run first.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册一个活动屏幕提供器，在模组叠层打开时接管手柄与键盘导航的 <see cref="IScreenContext" />。
        ///         <paramref name="priority" /> 数值越大越优先。
        ///     </para>
        /// </summary>
        public static IDisposable RegisterActiveScreenProvider(Func<IScreenContext?> provider, int priority = 0)
        {
            ArgumentNullException.ThrowIfNull(provider);
            var id = Interlocked.Increment(ref _nextEntryId);
            var entry = new ScreenProviderEntry(id, priority, provider);
            lock (SyncRoot)
            {
                ScreenProviders.Add(entry);
                ScreenProviders.Sort(static (left, right) =>
                {
                    var priorityCompare = right.Priority.CompareTo(left.Priority);
                    return priorityCompare != 0 ? priorityCompare : right.Id.CompareTo(left.Id);
                });
            }

            return new ActionLease(() =>
            {
                lock (SyncRoot)
                {
                    ScreenProviders.RemoveAll(item => item.Id == id);
                }
            });
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a hover-tip target container for controls residing under <paramref name="scopeRoot" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为位于 <paramref name="scopeRoot" /> 子树内的控件注册悬浮提示目标容器。
        ///     </para>
        /// </summary>
        public static IDisposable RegisterHoverTipContainer(Control scopeRoot, Control hoverTipContainer)
        {
            ArgumentNullException.ThrowIfNull(scopeRoot);
            ArgumentNullException.ThrowIfNull(hoverTipContainer);
            var id = Interlocked.Increment(ref _nextEntryId);
            var entry = new HoverTipContainerEntry(id, scopeRoot, hoverTipContainer);
            lock (SyncRoot)
            {
                HoverTipContainers.Add(entry);
            }

            return new ActionLease(() =>
            {
                lock (SyncRoot)
                {
                    HoverTipContainers.RemoveAll(item => item.Id == id);
                }
            });
        }

        internal static bool TryGetRegisteredActiveScreen(out IScreenContext screen)
        {
            ScreenProviderEntry[] snapshot;
            lock (SyncRoot)
            {
                if (ScreenProviders.Count == 0)
                {
                    screen = null!;
                    return false;
                }

                snapshot = [.. ScreenProviders];
            }

            foreach (var entry in snapshot)
                try
                {
                    if (entry.Provider() is { } active)
                    {
                        screen = active;
                        return true;
                    }
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    RitsuLibFramework.Logger.Warn($"[UiLayer] Active screen provider failed: {ex.Message}");
                }

            screen = null!;
            return false;
        }

        internal static bool TryAttachHoverTips(Control owner, NHoverTipSet? hoverTips)
        {
            if (hoverTips == null || !GodotObject.IsInstanceValid(owner) || !GodotObject.IsInstanceValid(hoverTips))
                return false;

            HoverTipContainerEntry[] snapshot;
            lock (SyncRoot)
            {
                if (HoverTipContainers.Count == 0)
                    return false;

                HoverTipContainers.RemoveAll(static item =>
                    !GodotObject.IsInstanceValid(item.ScopeRoot) ||
                    !GodotObject.IsInstanceValid(item.HoverTipContainer));
                snapshot = [.. HoverTipContainers];
            }

            for (var i = snapshot.Length - 1; i >= 0; i--)
            {
                var entry = snapshot[i];
                if (!GodotObject.IsInstanceValid(entry.ScopeRoot) ||
                    !GodotObject.IsInstanceValid(entry.HoverTipContainer))
                    continue;

                if (!ReferenceEquals(entry.ScopeRoot, owner) && !entry.ScopeRoot.IsAncestorOf(owner))
                    continue;

                if (hoverTips.GetParent() != entry.HoverTipContainer)
                    hoverTips.Reparent(entry.HoverTipContainer);
                return true;
            }

            return false;
        }

        internal static void UnregisterHost(RitsuOverlayLayerHost host)
        {
            lock (SyncRoot)
            {
                ManagedHosts.Remove(host);
            }
        }

        private static void EnsureActiveScreenHooked()
        {
            if (Interlocked.Exchange(ref _activeScreenHooked, 1) != 0)
                return;

            ActiveScreenContext.Instance.Updated += RefreshAllLayerVisibility;
            RitsuBlockingOverlayRegistry.Changed += RefreshAllLayerVisibility;
        }

        private sealed record ScreenProviderEntry(long Id, int Priority, Func<IScreenContext?> Provider);

        private sealed record HoverTipContainerEntry(long Id, Control ScopeRoot, Control HoverTipContainer);

        private sealed class ActionLease(Action onDispose) : IDisposable
        {
            private int _disposed;

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _disposed, 1) == 0)
                    onDispose();
            }
        }
    }
}

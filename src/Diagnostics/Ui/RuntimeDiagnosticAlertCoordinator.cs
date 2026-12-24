using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using STS2RitsuLib.Data;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Ui.Toast;

namespace STS2RitsuLib.Diagnostics.Ui
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Coordinates main-thread diagnostic toast dispatch and safe opening of <see cref="RitsuDiagnosticsPanel" />
    ///         across native and settings-workspace modal hosts.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         协调主线程上的诊断浮动通知派发，以及在原生模态容器与设置工作区模态宿主中安全打开
    ///         <see cref="RitsuDiagnosticsPanel" />。
    ///     </para>
    /// </summary>
    internal static class RuntimeDiagnosticAlertCoordinator
    {
        private const string PumpNodeName = "RitsuDiagnosticAlertPumpNode";
        private static readonly Lock Sync = new();
        private static IDisposable? _gameReadySubscription;
        private static RitsuDiagnosticAlertPumpNode? _pumpNode;
        private static ulong _lastProcessedFrame = ulong.MaxValue;
        private static long _lastObservedToastRevision = -1;
        private static long _lastObservedRegistryRevisionForDegraded = -1;
        private static bool _hasDeferredPendingToast;
        private static int _optionalDegradedToastQueued;
        private static bool _initialized;

        internal static void Initialize()
        {
            lock (Sync)
            {
                if (_initialized)
                    return;

                try
                {
                    _gameReadySubscription ??= RitsuLibFramework.SubscribeLifecycle<GameReadyEvent>(
                        evt => EnsurePumpAttached(evt.Game),
                        false);
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    RitsuLibFramework.Logger.Debug(
                        $"[Diagnostics] Skipped GameReadyEvent alert pump subscription; will attach on host ready: {ex.Message}");
                }

                _initialized = true;
            }

            EnsurePumpAttached(NGame.Instance);
        }

        internal static void EnsureAttachedToReadyHost(Node? gameNode)
        {
            Initialize();
            EnsurePumpAttached(gameNode ?? NGame.Instance);
        }

        internal static bool PumpFrame(
            ulong? frameOverride = null,
            Func<RitsuToastRequest, bool, RitsuToastDispatchResult>? dispatcher = null,
            Func<bool>? toastEnabledProvider = null)
        {
            var currentFrame = frameOverride ?? TryGetCurrentProcessFrame();
            if (currentFrame.HasValue)
            {
                if (currentFrame.Value == _lastProcessedFrame)
                    return false;

                _lastProcessedFrame = currentFrame.Value;
            }

            TryQueueOptionalDegradationToastOnce();

            var currentToastRevision = RitsuDiagnosticStore.ToastRevision;
            if (!_hasDeferredPendingToast && currentToastRevision == _lastObservedToastRevision)
                return false;

            if (!RitsuDiagnosticStore.TryPeekPendingToast(out var pending))
            {
                _hasDeferredPendingToast = false;
                _lastObservedToastRevision = currentToastRevision;
                return false;
            }

            var enabled = toastEnabledProvider?.Invoke() ?? TryGetToastEnabled();
            var request = (pending.Severity == RitsuDiagnosticSeverity.Error
                    ? RitsuToastRequest.Error(pending.Body, pending.Title)
                    : RitsuToastRequest.Warning(pending.Body, pending.Title))
                .WithClick(() => TryOpenDiagnosticsPanel());

            RitsuToastDispatchResult dispatchResult;
            try
            {
                dispatchResult = (dispatcher ?? RitsuToastService.TryShowImmediateOnReadyHost)(request, enabled);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn($"[Diagnostics] Diagnostic toast dispatch failed: {ex.Message}");
                _hasDeferredPendingToast = true;
                return false;
            }

            switch (dispatchResult)
            {
                case RitsuToastDispatchResult.AcceptedByHost:
                    RitsuDiagnosticStore.CompletePendingToast(pending.Sequence, true);
                    _hasDeferredPendingToast = false;
                    return true;
                case RitsuToastDispatchResult.SkippedDisabled:
                    RitsuDiagnosticStore.CompletePendingToast(pending.Sequence, false);
                    _hasDeferredPendingToast = false;
                    return false;
                case RitsuToastDispatchResult.DeferredHostNotReady:
                default:
                    _hasDeferredPendingToast = true;
                    return false;
            }
        }

        internal static bool TryOpenDiagnosticsPanel(Node? workspaceHost = null)
        {
            if (workspaceHost != null && GodotObject.IsInstanceValid(workspaceHost))
                return TryOpenInWorkspaceModal(workspaceHost);

            return TryOpenInNativeModalContainer();
        }

        internal static void ResetForTesting()
        {
            lock (Sync)
            {
                _lastProcessedFrame = ulong.MaxValue;
                _lastObservedToastRevision = -1;
                _lastObservedRegistryRevisionForDegraded = -1;
                _hasDeferredPendingToast = false;
                Interlocked.Exchange(ref _optionalDegradedToastQueued, 0);
            }
        }

        private static bool TryOpenInWorkspaceModal(Node workspaceHost)
        {
            ModSettingsModalHost.ModalEntry? openedEntry = null;
            try
            {
                var presentation = ModSettingsModalHost.Open(
                    workspaceHost,
                    "RitsuRuntimeDiagnosticsModal",
                    SafeLocalize("ritsulib.diagnostics.panel.title", "Runtime diagnostics"),
                    string.Empty,
                    "components.diagnosticsModal.layout.panel",
                    new(760f, 0f),
                    12,
                    true,
                    static (entry, _) => ModSettingsModalHost.Close(entry));
                openedEntry = presentation.Entry;
                RitsuDiagnosticsPanel.PopulateIntoWorkspaceModal(
                    presentation,
                    () => ModSettingsModalHost.Close(presentation.Entry));
                return true;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn(
                    $"[Diagnostics] Workspace diagnostics modal failed; falling back to native modal container: {ex.Message}");
                if (openedEntry != null)
                    try
                    {
                        ModSettingsModalHost.Close(openedEntry);
                    }
                    catch (Exception closeEx) when (RitsuLibExceptionPolicy.IsRecoverable(closeEx))
                    {
                        _ = closeEx;
                    }

                return TryOpenInNativeModalContainer();
            }
        }

        private static bool TryOpenInNativeModalContainer()
        {
            var container = NModalContainer.Instance;
            if (container == null || !GodotObject.IsInstanceValid(container))
            {
                RitsuLibFramework.Logger.Warn(
                    "[Diagnostics] NModalContainer is unavailable; falling back to opening logs folder.");
                GameCommonFolderOpener.OpenLogsWithoutToast("[Diagnostics][PanelUnavailableOpenLogs]");
                return false;
            }

            if (container.OpenModal is RitsuDiagnosticsPanel existingPanel &&
                GodotObject.IsInstanceValid(existingPanel))
                return true;

            RitsuDiagnosticsPanel? panel = null;
            var addThrew = false;
            try
            {
                panel = new(opened => CloseNativePanelIfOwned(container, opened));
                container.Add(panel);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                addThrew = true;
                RitsuLibFramework.Logger.Warn($"[Diagnostics] Native diagnostics modal Add() failed: {ex.Message}");
            }

            var accepted = !addThrew &&
                           panel != null &&
                           GodotObject.IsInstanceValid(panel) &&
                           !panel.InitializationFailed &&
                           ReferenceEquals(container.OpenModal, panel);
            if (!accepted)
            {
                var rejectedByOtherModal = !addThrew &&
                                           panel is { InitializationFailed: false } &&
                                           container.OpenModal != null &&
                                           !ReferenceEquals(container.OpenModal, panel);
                CleanupUnacceptedNativePanel(container, panel);
                if (!rejectedByOtherModal)
                    GameCommonFolderOpener.OpenLogsWithoutToast("[Diagnostics][PanelFallbackOpenLogs]");
                return false;
            }

            var openedPanel = panel!;
            Callable.From(() =>
            {
                if (!GodotObject.IsInstanceValid(container) || !GodotObject.IsInstanceValid(openedPanel))
                    return;

                if (!openedPanel.InitializationFailed)
                    return;

                CleanupUnacceptedNativePanel(container, openedPanel);
                GameCommonFolderOpener.OpenLogsWithoutToast("[Diagnostics][PanelDeferredFallbackOpenLogs]");
            }).CallDeferred();

            return true;
        }

        private static void CloseNativePanelIfOwned(NModalContainer container, RitsuDiagnosticsPanel? panel)
        {
            if (panel == null || !GodotObject.IsInstanceValid(container))
                return;

            if (ReferenceEquals(container.OpenModal, panel))
                container.Clear();
        }

        private static void CleanupUnacceptedNativePanel(NModalContainer container, RitsuDiagnosticsPanel? panel)
        {
            if (panel == null)
                return;

            try
            {
                if (GodotObject.IsInstanceValid(container) && ReferenceEquals(container.OpenModal, panel))
                {
                    container.Clear();
                    return;
                }

                if (GodotObject.IsInstanceValid(panel))
                {
                    panel.GetParent()?.RemoveChild(panel);
                    panel.QueueFree();
                }
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn(
                    $"[Diagnostics] Failed to clean up unaccepted diagnostics panel: {ex.Message}");
            }
        }

        private static void EnsurePumpAttached(Node? gameNode)
        {
            if (gameNode == null ||
                !GodotObject.IsInstanceValid(gameNode) ||
                !gameNode.IsInsideTree() ||
                !gameNode.IsNodeReady())
                return;

            lock (Sync)
            {
                if (_pumpNode != null && GodotObject.IsInstanceValid(_pumpNode) && _pumpNode.IsInsideTree())
                    return;

                if (gameNode.GetNodeOrNull<RitsuDiagnosticAlertPumpNode>(PumpNodeName) is { } existing &&
                    GodotObject.IsInstanceValid(existing))
                {
                    _pumpNode = existing;
                    return;
                }

                var pump = new RitsuDiagnosticAlertPumpNode
                {
                    Name = PumpNodeName,
                };
                gameNode.AddChild(pump);
                _pumpNode = pump;
            }
        }

        private static void TryQueueOptionalDegradationToastOnce()
        {
            if (Volatile.Read(ref _optionalDegradedToastQueued) != 0)
                return;

            var registryRevision = RitsuDiagnosticStore.RegistryRevision;
            if (registryRevision == _lastObservedRegistryRevisionForDegraded)
                return;

            _lastObservedRegistryRevisionForDegraded = registryRevision;
            var snapshot = RitsuDiagnosticStore.GetSnapshot();
            if (snapshot.IsFrameworkHalted)
                return;

            var hasDegraded = snapshot.Issues.Any(static issue =>
                issue.Category == RitsuDiagnosticCategory.FrameworkDegradedFeature);
            if (!hasDegraded)
                return;

            if (Interlocked.CompareExchange(ref _optionalDegradedToastQueued, 1, 0) != 0)
                return;

            RitsuDiagnosticStore.TryEnqueueHighConfidenceToast(
                "ritsulib|optional_degraded_once",
                RitsuDiagnosticSeverity.Warning,
                SafeLocalize("ritsulib.diagnostics.toast.degradedTitle", "RitsuLib degraded feature"),
                SafeLocalize(
                    "ritsulib.diagnostics.toast.degradedBody",
                    "One or more optional RitsuLib features were disabled due to patch or compatibility issues. Click to inspect details."));
        }

        private static ulong? TryGetCurrentProcessFrame()
        {
            try
            {
                return Engine.GetProcessFrames();
            }
            catch
            {
                return null;
            }
        }

        private static bool TryGetToastEnabled()
        {
            try
            {
                return RitsuLibSettingsStore.GetToastSettings().Enabled;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                _ = ex;
                return true;
            }
        }

        private static string SafeLocalize(string key, string fallback)
        {
            try
            {
                return ModSettingsLocalization.Get(key, fallback);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                _ = ex;
                return fallback;
            }
        }
    }
}

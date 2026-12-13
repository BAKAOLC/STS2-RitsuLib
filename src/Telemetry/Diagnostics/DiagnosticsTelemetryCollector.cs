using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using STS2RitsuLib.Diagnostics;

namespace STS2RitsuLib.Telemetry.Diagnostics
{
    internal static partial class DiagnosticsTelemetryCollector
    {
        private const int MaxRecentFingerprints = 128;
        private const int ExceptionTelemetryQueueCapacity = 32;
        private static readonly Lock Sync = new();
        private static readonly Queue<string> RecentFingerprintOrder = new();
        private static readonly HashSet<string> RecentFingerprints = new(StringComparer.Ordinal);

        private static readonly Channel<PendingExceptionTelemetry> ExceptionTelemetryChannel =
            Channel.CreateBounded<PendingExceptionTelemetry>(
                new(ExceptionTelemetryQueueCapacity)
                {
                    SingleReader = true,
                    FullMode = BoundedChannelFullMode.DropOldest,
                },
                static _ => Interlocked.Decrement(ref _pendingExceptionTelemetryCount));

        private static bool _globalHandlersInitialized;
        private static int _exceptionWorkerStarted;
        private static int _pendingExceptionTelemetryCount;

        internal static JsonObject BuildExceptionPayload(Exception exception)
        {
            return new()
            {
                ["exception"] = BuildExceptionNode(exception),
                ["framework_runtime"] = BuildFrameworkRuntimeNode(),
            };
        }

        private static JsonObject BuildExceptionNode(Exception exception)
        {
            var node = new JsonObject
            {
                ["type"] = exception.GetType().FullName ?? exception.GetType().Name,
                ["message"] = exception.Message,
                ["stack_trace"] = exception.StackTrace,
            };

            if (exception.InnerException != null)
                node["inner"] = BuildExceptionNode(exception.InnerException);

            return node;
        }

        private static JsonObject BuildFrameworkRuntimeNode()
        {
            var snapshot = RitsuLibFramework.CaptureRuntimeSnapshot();
            return new()
            {
                ["is_initialized"] = snapshot.IsInitialized,
                ["is_active"] = snapshot.IsActive,
                ["profile_services_initialized"] = snapshot.ProfileServicesInitialized,
                ["has_registered_mod_settings"] = snapshot.HasRegisteredModSettings,
                ["lifecycle_observer_count"] = snapshot.LifecycleObserverCount,
                ["registered_script_assembly_count"] = snapshot.RegisteredScriptAssemblyCount,
                ["patcher_areas"] = new JsonArray([
                    .. snapshot.PatcherAreas.Select(area => new JsonObject
                    {
                        ["area_name"] = area.AreaName,
                        ["is_registered"] = area.IsRegistered,
                        ["is_applied"] = area.IsApplied,
                        ["registered_patch_count"] = area.RegisteredPatchCount,
                        ["registered_dynamic_patch_count"] = area.RegisteredDynamicPatchCount,
                        ["applied_patch_count"] = area.AppliedPatchCount,
                    }),
                ]),
            };
        }

        internal static void CaptureExceptionForAuthorizedApplicants(Exception exception, string source)
        {
            ArgumentNullException.ThrowIfNull(exception);
            ArgumentException.ThrowIfNullOrWhiteSpace(source);

            try
            {
                var snapshot = TelemetryRegistry.GetDiagnosticsApplicantSnapshot();
                if (snapshot.Length == 0)
                    return;

                List<ApprovedApplicantCapture>? approved = null;
                List<string>? deferredWarnings = null;
                foreach (var entry in snapshot)
                {
                    if (!TelemetryConsentStore.IsDiagnosticsRequestGrantedSnapshot(entry.ApplicantId))
                        continue;

                    var context = new TelemetryCaptureContext(
                        "exception",
                        "diagnostics",
                        entry.Request.Category,
                        source,
                        exception);
                    if (!TelemetryCaptureFilter.ShouldCaptureNoLog(entry.Request, context, out var filterError))
                    {
                        if (filterError != null)
                            (deferredWarnings ??= []).Add(
                                $"[Telemetry] Capture filter failed for applicant '{entry.ApplicantId}' and event 'exception': {filterError}");
                        continue;
                    }

                    (approved ??= []).Add(new(entry.ApplicantId, context));
                }

                if (approved is not { Count: > 0 } && deferredWarnings is not { Count: > 0 })
                    return;

                if (!TryMarkRecent(exception, source))
                    return;

                EnsureExceptionTelemetryWorkerStarted();
                Interlocked.Increment(ref _pendingExceptionTelemetryCount);
                var workItem = new PendingExceptionTelemetry(
                    exception,
                    source,
                    approved?.ToArray() ?? [],
                    deferredWarnings?.ToArray() ?? []);
                if (!ExceptionTelemetryChannel.Writer.TryWrite(workItem))
                    Interlocked.Decrement(ref _pendingExceptionTelemetryCount);
            }
            catch (Exception captureException)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[Telemetry] Exception diagnostics capture failed: {captureException.Message}");
            }
        }

        internal static async Task FlushExceptionTelemetryForTestingAsync(TimeSpan timeout)
        {
            EnsureExceptionTelemetryWorkerStarted();
            var deadline = Stopwatch.GetTimestamp() + (long)(timeout.TotalSeconds * Stopwatch.Frequency);
            while (Volatile.Read(ref _pendingExceptionTelemetryCount) > 0 && Stopwatch.GetTimestamp() < deadline)
                await Task.Delay(10).ConfigureAwait(false);
        }

        private static void EnsureExceptionTelemetryWorkerStarted()
        {
            if (Interlocked.CompareExchange(ref _exceptionWorkerStarted, 1, 0) != 0)
                return;

            _ = Task.Run(ProcessPendingExceptionTelemetryAsync);
        }

        private static async Task ProcessPendingExceptionTelemetryAsync()
        {
            await foreach (var item in ExceptionTelemetryChannel.Reader.ReadAllAsync().ConfigureAwait(false))
                try
                {
                    using var scope = new TelemetryDiagnosticsScope();
                    foreach (var warning in item.DeferredWarnings)
                        RitsuLibFramework.Logger.Warn(warning);

                    if (item.ApprovedApplicants.Length == 0)
                        continue;

                    var consentedTargets = new List<ApprovedApplicantCapture>(item.ApprovedApplicants.Length);
                    foreach (var approved in item.ApprovedApplicants)
                    {
                        if (!TelemetryRegistry.TryGetApplicant(approved.ApplicantId, out var applicant) ||
                            !TelemetryRegistry.TryGetRequest(applicant, "diagnostics", out var request) ||
                            !TelemetryConsentStore.IsRequestGranted(applicant, request))
                            continue;

                        consentedTargets.Add(approved);
                    }

                    if (consentedTargets.Count == 0)
                        continue;

                    var basePayload = BuildExceptionPayload(item.Exception);
                    var properties = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["payload_kind"] = "exception",
                        ["capture_source"] = item.Source,
                        ["exception_type"] = item.Exception.GetType().FullName ?? item.Exception.GetType().Name,
                    };

                    var capturedCount = 0;
                    for (var i = 0; i < consentedTargets.Count; i++)
                    {
                        var target = consentedTargets[i];
                        var payload = i == 0 ? basePayload : basePayload.DeepClone();
                        if (new TelemetryClient(target.ApplicantId).TryCapturePreFilteredException(
                                payload,
                                target.Context,
                                properties))
                            capturedCount++;
                    }

                    RitsuLibFramework.Logger.Debug(
                        $"[Telemetry] Captured exception diagnostics from '{item.Source}' for {capturedCount} authorized applicant(s): {item.Exception.GetType().Name}.");
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[Telemetry] Background exception diagnostics capture failed: {ex.Message}");
                }
                finally
                {
                    Interlocked.Decrement(ref _pendingExceptionTelemetryCount);
                }
        }

        internal static void InitializeGlobalExceptionHandlers()
        {
            lock (Sync)
            {
                if (_globalHandlersInitialized)
                    return;

                try
                {
                    AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
                    TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
                    InitializeEngineErrors();
                    _globalHandlersInitialized = true;
                }
                catch
                {
                    AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
                    TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
                    throw;
                }
            }
        }

        private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs args)
        {
            if (args.ExceptionObject is Exception exception)
            {
                RuntimeExceptionDiagnostics.ObserveException(exception, "dotnet_unhandled_exception");
                CaptureExceptionForAuthorizedApplicants(exception, "dotnet_unhandled_exception");
            }
        }

        private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs args)
        {
            RuntimeExceptionDiagnostics.ObserveException(args.Exception, "dotnet_unobserved_task_exception");
            CaptureExceptionForAuthorizedApplicants(args.Exception, "dotnet_unobserved_task_exception");
            args.SetObserved();
        }

        private static bool TryMarkRecent(Exception exception, string source)
        {
            var stackHead = exception.StackTrace?.Split('\n').FirstOrDefault()?.Trim() ?? "";
            var fingerprint = string.Join(
                "\n",
                source,
                exception.GetType().FullName ?? exception.GetType().Name,
                exception.Message,
                stackHead);

            lock (Sync)
            {
                if (!RecentFingerprints.Add(fingerprint))
                    return false;

                RecentFingerprintOrder.Enqueue(fingerprint);
                while (RecentFingerprintOrder.Count > MaxRecentFingerprints)
                    RecentFingerprints.Remove(RecentFingerprintOrder.Dequeue());
                return true;
            }
        }

        private readonly record struct ApprovedApplicantCapture(
            string ApplicantId,
            TelemetryCaptureContext Context);

        private sealed record PendingExceptionTelemetry(
            Exception Exception,
            string Source,
            ApprovedApplicantCapture[] ApprovedApplicants,
            string[] DeferredWarnings);
    }
}

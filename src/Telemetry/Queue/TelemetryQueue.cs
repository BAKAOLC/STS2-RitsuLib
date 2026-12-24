using System.Collections.Concurrent;
using System.Text.Json;
using STS2RitsuLib.Utils;
using STS2RitsuLib.Telemetry.Diagnostics;

namespace STS2RitsuLib.Telemetry
{
    internal static class TelemetryQueue
    {
        private const int MaxEventsPerApplicant = 2000;
        private const long MaxQueueBytesPerApplicant = 2 * 1024 * 1024;
        private const int MaxEventsPerFlush = 1000;
        private const int ProbeBatchEvents = 5;
        private const int LongBackoffFailureThreshold = 6;
        private const int MaxFailureCount = 12;
        private const int MaxConcurrentApplicantFlushes = 4;
        private static readonly TimeSpan MaxEventAge = TimeSpan.FromDays(14);
        private static readonly TimeSpan FlushDelay = TimeSpan.FromMilliseconds(250);
        private static readonly TimeSpan DiskPersistDelay = TimeSpan.FromSeconds(2);
        private static readonly TimeSpan RetryPersistDelay = TimeSpan.FromSeconds(15);
        private static readonly Lock ScheduleSync = new();
        private static readonly Lock PendingSync = new();

        private static readonly ConcurrentDictionary<string, ApplicantGate> ApplicantGates =
            new(StringComparer.OrdinalIgnoreCase);

        private static readonly ConcurrentDictionary<string, DateTimeOffset> BackoffUntilByApplicant =
            new(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, PendingBuffer> PendingEnqueues =
            new(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, long> ClearGenerations =
            new(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, object> ScheduledPersists =
            new(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, ActiveFlushHandle> ActiveFlushes =
            new(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, object> ScheduledFlushes =
            new(StringComparer.OrdinalIgnoreCase);

        static TelemetryQueue()
        {
            AppDomain.CurrentDomain.ProcessExit += static (_, _) => PersistAllDirtyQueuesSafe();
        }

        internal static bool Enqueue(TelemetryEnvelope envelope, long? expectedClearGeneration = null)
        {
            ArgumentNullException.ThrowIfNull(envelope);
            var clearGeneration = expectedClearGeneration ?? GetClearGeneration(envelope.ApplicantId);
            if (!TryFreezeAndMeasureEnvelope(envelope, out var frozen, out var byteLength, out var rejectionReason))
            {
                TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents([envelope]);
                throw new InvalidOperationException(
                    $"Rejected telemetry event '{envelope.EventName}' for '{envelope.ApplicantId}': {rejectionReason}");
            }

            List<TelemetryEnvelope>? discardedOverflow = null;
            int pendingCount;
            var droppedForConsentOrClear = false;
            lock (PendingSync)
            {
                if (GetClearGenerationNoLock(envelope.ApplicantId) != clearGeneration ||
                    !IsEnvelopeAuthorized(frozen))
                {
                    droppedForConsentOrClear = true;
                    pendingCount = 0;
                }
                else
                {
                    if (!PendingEnqueues.TryGetValue(envelope.ApplicantId, out var pending))
                    {
                        pending = new();
                        PendingEnqueues.Add(envelope.ApplicantId, pending);
                    }

                    pending.Add(frozen, byteLength);
                    while (pending.Count > 1 &&
                           (pending.Count > MaxEventsPerApplicant || pending.TotalBytes > MaxQueueBytesPerApplicant))
                    {
                        (discardedOverflow ??= []).Add(pending.RemoveOldest());
                    }

                    pendingCount = pending.Count;
                }
            }

            if (droppedForConsentOrClear)
            {
                TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents([envelope]);
                RitsuLibFramework.Logger.Debug(
                    $"[Telemetry] Dropped event '{envelope.EventName}' for applicant '{envelope.ApplicantId}' because consent changed or queue was cleared.");
                return false;
            }

            if (discardedOverflow is { Count: > 0 })
                TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(discardedOverflow);

            SchedulePersistApplicant(envelope.ApplicantId);
            RitsuLibFramework.Logger.Debug(
                $"[Telemetry] Buffered event '{envelope.EventName}' for applicant '{envelope.ApplicantId}'. Pending buffer size: {pendingCount}.");
            return true;
        }

        internal static Task<bool> EnqueueAsync(
            TelemetryEnvelope envelope,
            long? expectedClearGeneration = null,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(envelope);
            var clearGeneration = expectedClearGeneration ?? GetClearGeneration(envelope.ApplicantId);
            return Task.Run(() => EnqueueAndPersistNow(envelope, clearGeneration), cancellationToken);
        }

        internal static void ScheduleFlushApplicant(string applicantId)
        {
            if (BackoffUntilByApplicant.TryGetValue(applicantId, out var retryAt) &&
                DateTimeOffset.UtcNow < retryAt)
                return;

            object marker;
            lock (ScheduleSync)
            {
                if (ScheduledFlushes.ContainsKey(applicantId))
                    return;

                marker = new();
                ScheduledFlushes.Add(applicantId, marker);
            }

            TelemetryTaskRunner.Forget(FlushScheduledAsync(applicantId, marker), "flush_applicant_scheduled");
        }

        private static void SchedulePersistApplicant(string applicantId, TimeSpan? delay = null)
        {
            object marker;
            lock (PendingSync)
            {
                if (ScheduledPersists.ContainsKey(applicantId))
                    return;

                marker = new();
                ScheduledPersists.Add(applicantId, marker);
            }

            TelemetryTaskRunner.Forget(
                PersistScheduledAsync(applicantId, marker, delay ?? DiskPersistDelay),
                "persist_applicant_queue");
        }

        private static async Task PersistScheduledAsync(string applicantId, object marker, TimeSpan delay)
        {
            await Task.Delay(delay).ConfigureAwait(false);
            lock (PendingSync)
            {
                if (!ScheduledPersists.TryGetValue(applicantId, out var current) ||
                    !ReferenceEquals(current, marker))
                    return;

                ScheduledPersists.Remove(applicantId);
            }

            PersistApplicantBufferSafe(applicantId);
        }

        private static async Task FlushScheduledAsync(string applicantId, object marker)
        {
            await Task.Delay(FlushDelay).ConfigureAwait(false);
            lock (ScheduleSync)
            {
                if (!ScheduledFlushes.TryGetValue(applicantId, out var current) ||
                    !ReferenceEquals(current, marker))
                    return;

                ScheduledFlushes.Remove(applicantId);
            }

            await FlushApplicantAsync(applicantId).ConfigureAwait(false);
        }

        public static async Task FlushApplicantAsync(string applicantId, CancellationToken cancellationToken = default)
        {
            await FlushApplicantAsync(applicantId, false, cancellationToken).ConfigureAwait(false);
        }

        internal static async Task FlushApplicantAsync(
            string applicantId,
            bool ignoreBackoff,
            CancellationToken cancellationToken = default)
        {
            using var diagnosticsScope = new TelemetryDiagnosticsScope();
            TelemetryApplicant applicant;
            ActiveFlushHandle ownedFlush;
            while (true)
            {
                Task activeFlush;
                lock (ScheduleSync)
                {
                    ScheduledFlushes.Remove(applicantId);
                    if (!TelemetryRegistry.TryGetApplicant(applicantId, out applicant))
                    {
                        RitsuLibFramework.Logger.Warn(
                            $"[Telemetry] Flush skipped: unknown applicant '{applicantId}'.");
                        return;
                    }

                    if (ActiveFlushes.TryGetValue(applicantId, out var active))
                    {
                        activeFlush = active.Completion.Task;
                    }
                    else
                    {
                        ownedFlush = new(
                            new(TaskCreationOptions.RunContinuationsAsynchronously),
                            new());
                        ActiveFlushes.Add(applicantId, ownedFlush);
                        break;
                    }
                }

                RitsuLibFramework.Logger.Debug(
                    $"[Telemetry] Waiting for the active flush for '{applicantId}'.");
                await activeFlush.WaitAsync(cancellationToken).ConfigureAwait(false);
            }

            var flushStartGeneration = GetClearGeneration(applicantId);
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken,
                ownedFlush.Cancellation.Token);
            var flushToken = linkedCts.Token;
            try
            {
                var maxBatchEvents = MaxEventsPerFlush;
                var bypassBackoff = ignoreBackoff;
                while (true)
                {
                    var batchLimit = maxBatchEvents;
                    var currentBypassBackoff = bypassBackoff;
                    var (batch, batchClearGeneration) = await Task.Run(
                            () => PrepareBatch(applicantId, applicant, batchLimit, currentBypassBackoff),
                            flushToken)
                        .ConfigureAwait(false);
                    if (batch.Length == 0)
                        return;

                    if (flushToken.IsCancellationRequested ||
                        GetClearGeneration(applicantId) != batchClearGeneration)
                        return;

                    if (!batch.All(IsEnvelopeAuthorized))
                    {
                        ClearInFlightPrefix(applicantId);
                        continue;
                    }

                    RitsuLibFramework.Logger.Debug(
                        $"[Telemetry] Sending {batch.Length} queued event(s) for applicant '{applicantId}' via {applicant.Adapter.AdapterId}.");

                    TelemetrySendResult result;
                    var unsendablePayload = false;
                    try
                    {
                        switch (applicant.Adapter)
                        {
                            case HttpJsonTelemetryAdapter httpAdapter:
                                (result, unsendablePayload) = await httpAdapter
                                    .SendBatchAsync(applicant, batch, flushToken)
                                    .ConfigureAwait(false);
                                break;
                            case PostHogTelemetryAdapter postHogAdapter:
                                (result, unsendablePayload) = await postHogAdapter
                                    .SendBatchAsync(applicant, batch, flushToken)
                                    .ConfigureAwait(false);
                                break;
                            default:
                                result = await applicant.Adapter.SendAsync(applicant, batch, flushToken)
                                    .ConfigureAwait(false);
                                break;
                        }
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (OperationCanceledException) when (ownedFlush.Cancellation.IsCancellationRequested)
                    {
                        return;
                    }
                    catch (Exception ex)
                    {
                        if (ownedFlush.Cancellation.IsCancellationRequested ||
                            GetClearGeneration(applicantId) != batchClearGeneration)
                            return;
                        result = TelemetrySendResult.Fail(ex.Message);
                    }

                    if (unsendablePayload && batch.Length > 1)
                    {
                        ClearInFlightPrefix(applicantId);
                        maxBatchEvents = batch.Length / 2;
                        continue;
                    }

                    bypassBackoff = false;
                    var shouldContinue = await Task.Run(
                            () => CommitBatchResult(
                                applicantId,
                                batch,
                                batchClearGeneration,
                                result,
                                unsendablePayload),
                            CancellationToken.None)
                        .ConfigureAwait(false);
                    if (!shouldContinue)
                        return;
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException) when (ownedFlush.Cancellation.IsCancellationRequested)
            {
                // Queue was cleared/revoked while flush was active; stop without recording failure backoff.
            }
            catch (Exception ex)
            {
                if (!ownedFlush.Cancellation.IsCancellationRequested)
                    await Task.Run(
                            () => RecordFlushFailure(applicantId, ex, flushStartGeneration),
                            CancellationToken.None)
                        .ConfigureAwait(false);
            }
            finally
            {
                ClearInFlightPrefix(applicantId);
                lock (ScheduleSync)
                {
                    if (ActiveFlushes.TryGetValue(applicantId, out var active) &&
                        ReferenceEquals(active, ownedFlush))
                        ActiveFlushes.Remove(applicantId);
                }

                ownedFlush.Completion.TrySetResult();
                ownedFlush.Cancellation.Dispose();
            }
        }

        public static async Task FlushAllAsync(CancellationToken cancellationToken = default)
        {
            var applicants = TelemetryRegistry.GetApplicants();
            if (applicants.Count == 0)
                return;

            using var concurrencyGate = new SemaphoreSlim(MaxConcurrentApplicantFlushes);
            var tasks = applicants.Select(async applicant =>
            {
                await concurrencyGate.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    await FlushApplicantAsync(applicant.ApplicantId, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[Telemetry] Concurrent flush failed for applicant '{applicant.ApplicantId}': {ex.Message}");
                }
                finally
                {
                    concurrencyGate.Release();
                }
            }).ToArray();

            await Task.WhenAll(tasks).ConfigureAwait(false);
        }

        public static void ClearApplicant(string applicantId)
        {
            var gate = GetApplicantGate(applicantId);
            lock (gate.IoLock)
            {
                var discarded = new List<TelemetryEnvelope>();
                var drainedPending = DrainPendingEnqueuesAndBumpClearGeneration(applicantId);
                CancelActiveFlush(applicantId);
                var pendingCommitted = false;
                try
                {
                    foreach (var item in drainedPending)
                        discarded.Add(item.Envelope);
                    if (TryGetOrLoadQueueCacheLocked(gate, applicantId, out var cache, out _))
                        discarded.AddRange(cache.Document.Events);
                    var write = WriteQueue(applicantId, new());
                    if (!write.Success)
                        throw new InvalidOperationException(
                            $"Failed to clear telemetry queue for '{applicantId}': {write.ErrorMessage}");

                    gate.Queue = ApplicantQueueCache.Empty();
                    pendingCommitted = true;
                }
                catch
                {
                    if (!pendingCommitted)
                        RestorePendingEnqueues(applicantId, drainedPending);
                    throw;
                }

                DeleteClearedQueueBackups(applicantId);
                BackoffUntilByApplicant.TryRemove(applicantId, out _);
                gate.State = new();
                WriteStateWithWarning(applicantId, gate.State);

                TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(discarded);
                RitsuLibFramework.Logger.Info($"[Telemetry] Cleared queue for applicant '{applicantId}'.");
            }
        }

        internal static void PruneUnauthorized(string applicantId)
        {
            if (!TelemetryRegistry.TryGetApplicant(applicantId, out var applicant))
                return;

            var cancelledActiveFlush = CancelActiveFlush(applicantId);
            var hasRemainingEvents = false;
            try
            {
                var gate = GetApplicantGate(applicantId);
                lock (gate.IoLock)
                {
                    if (!TryGetOrLoadQueueCacheLocked(gate, applicantId, out var existing, out var readError))
                    {
                        RitsuLibFramework.Logger.Warn(
                            $"[Telemetry] Skipped unauthorized telemetry pruning for '{applicantId}' because queue file could not be read: {readError}");
                        return;
                    }

                    var pending = DrainPendingEnqueues(applicantId);
                    var (authorizedPending, unauthorizedPending) = SplitPendingByAuthorization(pending);
                    var pendingHandled = authorizedPending.Length == 0;
                    try
                    {
                        var candidate = existing.Clone();
                        AppendPendingItems(candidate, authorizedPending);
                        var dropped = DropUnauthorizedEvents(applicant, candidate);
                        var retentionDropped = EnforceRetentionLocked(candidate, DateTimeOffset.UtcNow);
                        if (dropped.Count == 0 && retentionDropped.Count == 0 && authorizedPending.Length == 0 &&
                            !candidate.Dirty)
                        {
                            pendingHandled = true;
                            hasRemainingEvents = candidate.Document.Events.Count > 0;
                            if (unauthorizedPending.Count > 0)
                                TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(unauthorizedPending);
                            return;
                        }

                        var write = WriteQueue(applicantId, candidate.Document);
                        if (!write.Success)
                        {
                            RestorePendingEnqueues(applicantId, authorizedPending);
                            pendingHandled = true;
                            hasRemainingEvents = candidate.Document.Events.Count > 0;
                            if (unauthorizedPending.Count > 0)
                                TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(unauthorizedPending);
                            RitsuLibFramework.Logger.Warn(
                                $"[Telemetry] Failed to persist unauthorized telemetry removal for '{applicantId}': {write.ErrorMessage}");
                            return;
                        }

                        candidate.Dirty = false;
                        gate.Queue = candidate;
                        pendingHandled = true;
                        hasRemainingEvents = candidate.Document.Events.Count > 0;
                        if (unauthorizedPending.Count > 0)
                            TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(unauthorizedPending);
                        TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(dropped);
                        TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(retentionDropped);
                        if (dropped.Count > 0)
                            RitsuLibFramework.Logger.Info(
                                $"[Telemetry] Pruned {dropped.Count} unauthorized queued event(s) for applicant '{applicantId}'.");
                    }
                    catch
                    {
                        if (!pendingHandled)
                            RestorePendingEnqueues(applicantId, authorizedPending);
                        throw;
                    }
                }
            }
            finally
            {
                if (cancelledActiveFlush && hasRemainingEvents)
                    ScheduleFlushApplicant(applicantId);
            }
        }

        public static int GetQueuedEventCount(string applicantId)
        {
            var gate = GetApplicantGate(applicantId);
            lock (gate.IoLock)
            {
                var pendingCount = GetPendingEnqueueCount(applicantId);
                if (gate.Queue != null)
                    return gate.Queue.Document.Events.Count + pendingCount;

                if (!TryGetOrLoadQueueCacheLocked(gate, applicantId, out var loaded, out _))
                    return pendingCount;

                return loaded.Document.Events.Count + pendingCount;
            }
        }

        private static (TelemetryEnvelope[] Batch, long ClearGeneration) PrepareBatch(
            string applicantId,
            TelemetryApplicant applicant,
            int maxBatchEvents,
            bool ignoreBackoff)
        {
            var gate = GetApplicantGate(applicantId);
            lock (gate.IoLock)
            {
                var now = DateTimeOffset.UtcNow;
                var clearGeneration = GetClearGeneration(applicantId);
                var state = GetOrLoadStateLocked(gate, applicantId);
                if (!ignoreBackoff && IsInBackoff(state, now))
                    return ([], clearGeneration);

                if (!TryGetOrLoadQueueCacheLocked(gate, applicantId, out var existing, out var readError))
                    throw new InvalidOperationException(
                        $"Failed to load telemetry queue for '{applicantId}': {readError}");

                var pending = DrainPendingEnqueues(applicantId);
                var pendingHandled = pending.Length == 0;
                try
                {
                    var candidate = existing.Clone();
                    AppendPendingItems(candidate, pending);
                    var dropped = DropUnauthorizedEvents(applicant, candidate);
                    var retentionDropped = EnforceRetentionLocked(candidate, now);
                    if (dropped.Count > 0 || retentionDropped.Count > 0 || pending.Length > 0 || candidate.Dirty)
                    {
                        var write = WriteQueue(applicantId, candidate.Document);
                        if (!write.Success)
                        {
                            RestorePendingEnqueues(applicantId, pending);
                            pendingHandled = true;
                            throw new InvalidOperationException(
                                $"Failed to persist telemetry queue for '{applicantId}': {write.ErrorMessage}");
                        }

                        candidate.Dirty = false;
                        gate.Queue = candidate;
                        pendingHandled = true;
                        if (dropped.Count > 0)
                        {
                            TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(dropped);
                            RitsuLibFramework.Logger.Info(
                                $"[Telemetry] Dropped {dropped.Count} unauthorized queued event(s) for applicant '{applicantId}'.");
                        }

                        if (retentionDropped.Count > 0)
                        {
                            TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(retentionDropped);
                            RitsuLibFramework.Logger.Debug(
                                $"[Telemetry] Dropped {retentionDropped.Count} expired or over-quota queued event(s) for applicant '{applicantId}'.");
                        }
                    }

                    var active = gate.Queue!;
                    if (active.Document.Events.Count == 0)
                    {
                        active.InFlightCount = 0;
                        RitsuLibFramework.Logger.Debug(
                            $"[Telemetry] Flush skipped for '{applicantId}': queue is empty.");
                        return ([], clearGeneration);
                    }

                    var effectiveLimit = state.FailureCount >= LongBackoffFailureThreshold
                        ? Math.Min(maxBatchEvents, ProbeBatchEvents)
                        : maxBatchEvents;
                    var batch = active.Document.Events
                        .Take(effectiveLimit)
                        .Select(CloneFrozenEnvelope)
                        .ToArray();
                    active.InFlightCount = batch.Length;
                    return (batch, clearGeneration);
                }
                catch
                {
                    if (!pendingHandled)
                        RestorePendingEnqueues(applicantId, pending);
                    throw;
                }
            }
        }

        private static bool CommitBatchResult(
            string applicantId,
            IReadOnlyList<TelemetryEnvelope> batch,
            long batchClearGeneration,
            TelemetrySendResult result,
            bool discardUnsendable)
        {
            var gate = GetApplicantGate(applicantId);
            lock (gate.IoLock)
            {
                if (GetClearGeneration(applicantId) != batchClearGeneration)
                    return false;

                var now = DateTimeOffset.UtcNow;
                var state = GetOrLoadStateLocked(gate, applicantId);
                state.LastSendUtc = now;

                if (result.Success || discardUnsendable)
                {
                    var outcome = discardUnsendable ? "Rejected unsendable" : "Sent";
                    if (!TryGetOrLoadQueueCacheLocked(gate, applicantId, out var existing, out var readError))
                    {
                        RitsuLibFramework.Logger.Warn(
                            $"[Telemetry] {outcome} {batch.Count} event(s) for applicant '{applicantId}', but queue file could not be read: {readError}");
                        ApplyFailureBackoff(applicantId, state, now, readError);
                        WriteStateWithWarning(applicantId, state);
                        return false;
                    }

                    var pending = DrainPendingEnqueues(applicantId);
                    var (authorizedPending, unauthorizedPending) = SplitPendingByAuthorization(pending);
                    var pendingHandled = authorizedPending.Length == 0;
                    try
                    {
                        var candidate = existing.Clone();
                        AppendPendingItems(candidate, authorizedPending);
                        var survivingInFlight = candidate.InFlightCount;
                        candidate.InFlightCount = 0;
                        if (!TryRemoveSentPrefix(candidate, batch, survivingInFlight))
                        {
                            RestorePendingEnqueues(applicantId, authorizedPending);
                            pendingHandled = true;
                            if (unauthorizedPending.Count > 0)
                                TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(unauthorizedPending);
                            existing.InFlightCount = 0;
                            RitsuLibFramework.Logger.Warn(
                                $"[Telemetry] {outcome} {batch.Count} event(s) for applicant '{applicantId}', but queue changed unexpectedly. Keeping queued events to avoid data loss.");
                            return false;
                        }

                        var unauthorizedDropped = DropUnauthorizedEventsLocked(applicantId, candidate);
                        var retentionDropped = EnforceRetentionLocked(candidate, now);
                        var queueWrite = WriteQueue(applicantId, candidate.Document);
                        if (!queueWrite.Success)
                        {
                            RestorePendingEnqueues(applicantId, authorizedPending);
                            pendingHandled = true;
                            if (unauthorizedPending.Count > 0)
                                TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(unauthorizedPending);
                            existing.InFlightCount = 0;
                            RitsuLibFramework.Logger.Warn(
                                $"[Telemetry] {outcome} {batch.Count} event(s) for applicant '{applicantId}', but failed to persist queue removal: {queueWrite.ErrorMessage}");
                            ApplyFailureBackoff(applicantId, state, now, queueWrite.ErrorMessage);
                            WriteStateWithWarning(applicantId, state);
                            return false;
                        }

                        candidate.Dirty = false;
                        gate.Queue = candidate;
                        pendingHandled = true;
                        if (unauthorizedPending.Count > 0)
                            TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(unauthorizedPending);
                        if (unauthorizedDropped.Count > 0)
                            TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(unauthorizedDropped);
                        if (retentionDropped.Count > 0)
                            TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(retentionDropped);

                        if (discardUnsendable)
                        {
                            TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(batch);
                            RitsuLibFramework.Logger.Warn(
                                $"[Telemetry] Discarded an unsendable or oversized event for applicant '{applicantId}': {result.ErrorMessage}");
                        }
                        else
                            TelemetryRuntime.MarkStartupDeliveryConfirmed(batch);

                        state.LastError = null;
                        state.FailureCount = 0;
                        state.NextRetryUtc = null;
                        BackoffUntilByApplicant.TryRemove(applicantId, out _);
                        RitsuLibFramework.Logger.Debug(
                            $"[Telemetry] {outcome} {batch.Count} event(s) for applicant '{applicantId}'. Remaining queue size: {candidate.Document.Events.Count}.");
                        WriteStateWithWarning(applicantId, state);
                        return true;
                    }
                    catch
                    {
                        if (!pendingHandled)
                            RestorePendingEnqueues(applicantId, authorizedPending);
                        existing.InFlightCount = 0;
                        throw;
                    }
                }

                if (gate.Queue != null)
                    gate.Queue.InFlightCount = 0;
                ApplyFailureBackoff(applicantId, state, now, result.ErrorMessage);
                WriteStateWithWarning(applicantId, state);
                RitsuLibFramework.Logger.Warn(
                    $"[Telemetry] Send failed for applicant '{applicantId}' (failure #{state.FailureCount}, next retry in {FormatDelay(state.NextRetryUtc - now)}): {result.ErrorMessage}");
                return false;
            }
        }

        private static bool EnqueueAndPersistNow(TelemetryEnvelope envelope, long clearGeneration)
        {
            if (!TryFreezeAndMeasureEnvelope(envelope, out var frozen, out var envelopeBytes, out var rejectionReason))
            {
                TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents([envelope]);
                throw new InvalidOperationException(
                    $"Rejected telemetry event '{envelope.EventName}' for '{envelope.ApplicantId}': {rejectionReason}");
            }

            var gate = GetApplicantGate(envelope.ApplicantId);
            lock (gate.IoLock)
            {
                if (GetClearGeneration(envelope.ApplicantId) != clearGeneration || !IsEnvelopeAuthorized(frozen))
                {
                    TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents([envelope]);
                    RitsuLibFramework.Logger.Debug(
                        $"[Telemetry] Dropped event '{envelope.EventName}' for applicant '{envelope.ApplicantId}' because consent changed or queue was cleared.");
                    return false;
                }

                var now = DateTimeOffset.UtcNow;
                if (!TryGetOrLoadQueueCacheLocked(gate, envelope.ApplicantId, out var existing, out var readError))
                {
                    TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents([envelope]);
                    throw new InvalidOperationException(
                        $"Failed to load telemetry queue for '{envelope.ApplicantId}': {readError}");
                }

                var pending = DrainPendingEnqueues(envelope.ApplicantId);
                var (authorizedPending, unauthorizedPending) = SplitPendingByAuthorization(pending);
                var pendingHandled = authorizedPending.Length == 0;
                try
                {
                    var candidate = existing.Clone();
                    AppendPendingItems(candidate, authorizedPending);
                    candidate.Add(frozen, envelopeBytes);
                    var unauthorizedDropped = DropUnauthorizedEventsLocked(envelope.ApplicantId, candidate);
                    if (candidate.Document.Events.Count == 0 ||
                        !ReferenceEquals(candidate.Document.Events[^1], frozen))
                    {
                        RestorePendingEnqueues(envelope.ApplicantId, authorizedPending);
                        pendingHandled = true;
                        if (unauthorizedPending.Count > 0)
                            TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(unauthorizedPending);
                        TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents([envelope]);
                        return false;
                    }

                    var discarded = EnforceRetentionLocked(candidate, now);
                    if (candidate.Document.Events.Count == 0 ||
                        !ReferenceEquals(candidate.Document.Events[^1], frozen))
                    {
                        RestorePendingEnqueues(envelope.ApplicantId, authorizedPending);
                        pendingHandled = true;
                        if (unauthorizedPending.Count > 0)
                            TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(unauthorizedPending);
                        TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents([envelope]);
                        throw new InvalidOperationException(
                            $"Telemetry event '{envelope.EventName}' for '{envelope.ApplicantId}' could not be retained under active queue limits.");
                    }

                    var write = WriteQueue(envelope.ApplicantId, candidate.Document);
                    if (!write.Success)
                    {
                        RestorePendingEnqueues(envelope.ApplicantId, authorizedPending);
                        pendingHandled = true;
                        if (unauthorizedPending.Count > 0)
                            TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(unauthorizedPending);
                        TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents([envelope]);
                        throw new InvalidOperationException(
                            $"Failed to persist telemetry queue for '{envelope.ApplicantId}': {write.ErrorMessage}");
                    }

                    candidate.Dirty = false;
                    gate.Queue = candidate;
                    pendingHandled = true;
                    if (unauthorizedPending.Count > 0)
                        TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(unauthorizedPending);
                    if (unauthorizedDropped.Count > 0)
                        TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(unauthorizedDropped);
                    if (discarded.Count > 0)
                        TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(discarded);
                    RitsuLibFramework.Logger.Debug(
                        $"[Telemetry] Queued event '{envelope.EventName}' for applicant '{envelope.ApplicantId}'. Queue size: {candidate.Document.Events.Count}.");
                    return true;
                }
                catch
                {
                    if (!pendingHandled)
                        RestorePendingEnqueues(envelope.ApplicantId, authorizedPending);
                    throw;
                }
            }
        }

        private static void PersistApplicantBufferSafe(string applicantId, bool allowRetry = true)
        {
            var shouldRetry = false;
            try
            {
                var gate = GetApplicantGate(applicantId);
                lock (gate.IoLock)
                {
                    if (GetPendingEnqueueCount(applicantId) == 0 && gate.Queue is not { Dirty: true })
                        return;

                    if (!TryGetOrLoadQueueCacheLocked(gate, applicantId, out var existing, out var readError))
                    {
                        shouldRetry = true;
                        RitsuLibFramework.Logger.Warn(
                            $"[Telemetry] Deferred background queue persistence for '{applicantId}' because queue file could not be read: {readError}");
                        return;
                    }

                    var pending = DrainPendingEnqueues(applicantId);
                    if (pending.Length == 0 && !existing.Dirty)
                        return;

                    var (authorizedPending, unauthorizedPending) = SplitPendingByAuthorization(pending);
                    var pendingHandled = authorizedPending.Length == 0;
                    try
                    {
                        var candidate = existing.Clone();
                        AppendPendingItems(candidate, authorizedPending);
                        var unauthorizedDropped = DropUnauthorizedEventsLocked(applicantId, candidate);
                        var discarded = EnforceRetentionLocked(candidate, DateTimeOffset.UtcNow);
                        if (authorizedPending.Length == 0 && unauthorizedDropped.Count == 0 &&
                            discarded.Count == 0 && !existing.Dirty)
                        {
                            pendingHandled = true;
                            if (unauthorizedPending.Count > 0)
                                TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(unauthorizedPending);
                            return;
                        }

                        var write = WriteQueue(applicantId, candidate.Document);
                        if (!write.Success)
                        {
                            RestorePendingEnqueues(applicantId, authorizedPending);
                            pendingHandled = true;
                            shouldRetry = true;
                            if (unauthorizedPending.Count > 0)
                                TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(unauthorizedPending);
                            RitsuLibFramework.Logger.Warn(
                                $"[Telemetry] Failed to persist buffered telemetry queue for '{applicantId}': {write.ErrorMessage}");
                            return;
                        }

                        candidate.Dirty = false;
                        gate.Queue = candidate;
                        pendingHandled = true;
                        if (unauthorizedPending.Count > 0)
                            TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(unauthorizedPending);
                        if (unauthorizedDropped.Count > 0)
                            TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(unauthorizedDropped);
                        if (discarded.Count > 0)
                            TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(discarded);
                        RitsuLibFramework.Logger.Debug(
                            $"[Telemetry] Persisted telemetry queue for '{applicantId}'. Queue size: {candidate.Document.Events.Count} (~{candidate.TotalEstimatedBytes / 1024} KiB).");
                    }
                    catch
                    {
                        if (!pendingHandled)
                            RestorePendingEnqueues(applicantId, authorizedPending);
                        throw;
                    }
                }
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                shouldRetry = GetPendingEnqueueCount(applicantId) > 0 ||
                              (ApplicantGates.TryGetValue(applicantId, out var gate) &&
                               gate.Queue is { Dirty: true });
                RitsuLibFramework.Logger.Warn(
                    $"[Telemetry] Background queue persistence failed for '{applicantId}': {ex.Message}");
            }
            finally
            {
                if (allowRetry && shouldRetry)
                    SchedulePersistApplicant(applicantId, RetryPersistDelay);
            }
        }

        private static void PersistAllDirtyQueuesSafe()
        {
            string[] applicantIds;
            lock (PendingSync)
            {
                applicantIds = [.. PendingEnqueues.Keys];
            }

            applicantIds =
            [
                .. applicantIds
                    .Concat(ApplicantGates.Keys)
                    .Distinct(StringComparer.OrdinalIgnoreCase),
            ];

            foreach (var applicantId in applicantIds)
                PersistApplicantBufferSafe(applicantId, false);
        }

        private static ApplicantGate GetApplicantGate(string applicantId)
        {
            return ApplicantGates.GetOrAdd(applicantId, static _ => new());
        }

        private static void ClearInFlightPrefix(string applicantId)
        {
            if (!ApplicantGates.TryGetValue(applicantId, out var gate))
                return;

            lock (gate.IoLock)
            {
                if (gate.Queue != null)
                    gate.Queue.InFlightCount = 0;
            }
        }

        private static PendingItem[] DrainPendingEnqueues(string applicantId)
        {
            lock (PendingSync)
            {
                if (!PendingEnqueues.Remove(applicantId, out var pending) || pending.Count == 0)
                    return [];

                return pending.ToArray();
            }
        }

        private static PendingItem[] DrainPendingEnqueuesAndBumpClearGeneration(string applicantId)
        {
            lock (PendingSync)
            {
                ClearGenerations[applicantId] = GetClearGenerationNoLock(applicantId) + 1;
                if (!PendingEnqueues.Remove(applicantId, out var pending) || pending.Count == 0)
                    return [];

                return pending.ToArray();
            }
        }

        internal static long GetClearGeneration(string applicantId)
        {
            lock (PendingSync)
            {
                return GetClearGenerationNoLock(applicantId);
            }
        }

        private static bool CancelActiveFlush(string applicantId)
        {
            CancellationTokenSource? cts;
            lock (ScheduleSync)
            {
                cts = ActiveFlushes.TryGetValue(applicantId, out var active) ? active.Cancellation : null;
            }

            if (cts == null)
                return false;

            try
            {
                cts.Cancel();
                return true;
            }
            catch (ObjectDisposedException)
            {
                return false;
            }
        }

        private static void DeleteClearedQueueBackups(string applicantId)
        {
            var queuePath = TelemetryPaths.QueuePath(applicantId);
            var deleteBackup = FileOperations.DeleteFile(queuePath + ".backup", "TelemetryQueue");
            if (!deleteBackup.Success)
                RitsuLibFramework.Logger.Warn(
                    $"[Telemetry] Failed to delete telemetry queue backup for applicant '{applicantId}': {deleteBackup.ErrorMessage}");

            var legacyPath = TelemetryPaths.LegacyQueuePath(applicantId);
            if (string.Equals(queuePath, legacyPath, StringComparison.Ordinal))
                return;

            var deleteLegacy = FileOperations.DeleteFile(legacyPath, "TelemetryQueueLegacy");
            if (!deleteLegacy.Success)
                RitsuLibFramework.Logger.Warn(
                    $"[Telemetry] Failed to delete legacy telemetry queue for applicant '{applicantId}': {deleteLegacy.ErrorMessage}");

            var deleteLegacyBackup = FileOperations.DeleteFile(legacyPath + ".backup", "TelemetryQueueLegacy");
            if (!deleteLegacyBackup.Success)
                RitsuLibFramework.Logger.Warn(
                    $"[Telemetry] Failed to delete legacy telemetry queue backup for applicant '{applicantId}': {deleteLegacyBackup.ErrorMessage}");
        }

        private static long GetClearGenerationNoLock(string applicantId)
        {
            return ClearGenerations.GetValueOrDefault(applicantId);
        }

        private static (PendingItem[] Authorized, List<TelemetryEnvelope> Unauthorized)
            SplitPendingByAuthorization(PendingItem[] pending)
        {
            if (pending.Length == 0)
                return ([], []);

            var authorized = new List<PendingItem>(pending.Length);
            var unauthorized = new List<TelemetryEnvelope>();
            foreach (var item in pending)
            {
                if (IsEnvelopeAuthorized(item.Envelope))
                    authorized.Add(item);
                else
                    unauthorized.Add(item.Envelope);
            }

            return ([.. authorized], unauthorized);
        }

        private static bool IsEnvelopeAuthorized(TelemetryEnvelope? envelope)
        {
            return envelope != null &&
                   TelemetryRegistry.TryGetApplicant(envelope.ApplicantId, out var applicant) &&
                   string.Equals(envelope.Schema, TelemetrySchemas.EventV1, StringComparison.Ordinal) &&
                   string.Equals(envelope.ApplicantId, applicant.ApplicantId, StringComparison.OrdinalIgnoreCase) &&
                   !string.IsNullOrWhiteSpace(envelope.EventName) &&
                   envelope.Properties != null &&
                   TelemetryRegistry.TryGetRequest(applicant, envelope.RequestId, out var request) &&
                   request.Category == envelope.Category &&
                   TelemetryConsentStore.IsRequestGranted(applicant, request);
        }

        private static List<TelemetryEnvelope> DropUnauthorizedEventsLocked(
            string applicantId,
            ApplicantQueueCache cache)
        {
            if (TelemetryRegistry.TryGetApplicant(applicantId, out var applicant))
                return DropUnauthorizedEvents(applicant, cache);

            var dropped = new List<TelemetryEnvelope>(cache.Document.Events.Count);
            for (var i = cache.Document.Events.Count - 1; i >= 0; i--)
            {
                var evt = cache.Document.Events[i];
                if (evt != null)
                    dropped.Add(evt);
                cache.RemoveAt(i);
            }

            dropped.Reverse();
            return dropped;
        }

        private static TelemetryEnvelope CloneFrozenEnvelope(TelemetryEnvelope source)
        {
            return new()
            {
                Schema = source.Schema,
                ApplicantId = source.ApplicantId,
                EventName = source.EventName,
                RequestId = source.RequestId,
                Category = source.Category,
                TimestampUtc = source.TimestampUtc,
                Properties = new(source.Properties, source.Properties.Comparer),
                Payload = source.Payload?.DeepClone(),
            };
        }

        private static void RestorePendingEnqueues(string applicantId, PendingItem[] eventsToRestore)
        {
            if (eventsToRestore.Length == 0)
                return;

            List<TelemetryEnvelope>? overflowDropped = null;
            lock (PendingSync)
            {
                if (!PendingEnqueues.TryGetValue(applicantId, out var current))
                {
                    current = new();
                    PendingEnqueues.Add(applicantId, current);
                }

                current.PrependRange(eventsToRestore);
                while (current.Count > 1 &&
                       (current.Count > MaxEventsPerApplicant || current.TotalBytes > MaxQueueBytesPerApplicant))
                {
                    (overflowDropped ??= []).Add(current.RemoveOldest());
                }
            }

            if (overflowDropped is { Count: > 0 })
                TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(overflowDropped);
        }

        private static int GetPendingEnqueueCount(string applicantId)
        {
            lock (PendingSync)
            {
                return PendingEnqueues.TryGetValue(applicantId, out var pending) ? pending.Count : 0;
            }
        }

        private static void AppendPendingItems(ApplicantQueueCache cache, PendingItem[] pending)
        {
            foreach (var item in pending)
                cache.Add(item.Envelope, item.ByteLength);
        }

        private static bool TryGetOrLoadQueueCacheLocked(
            ApplicantGate gate,
            string applicantId,
            out ApplicantQueueCache cache,
            out string? readError)
        {
            readError = null;
            if (gate.Queue != null)
            {
                cache = gate.Queue;
                return true;
            }

            if (!TryReadQueueFromDisk(applicantId, out var document, out readError))
            {
                cache = null!;
                return false;
            }

            var loaded = ApplicantQueueCache.FromDocument(document, applicantId);
            gate.Queue = loaded;
            cache = loaded;
            return true;
        }

        private static TelemetryQueueState GetOrLoadStateLocked(ApplicantGate gate, string applicantId)
        {
            if (gate.State != null)
                return gate.State;

            var loaded = ReadState(applicantId);
            gate.State = loaded;
            SyncBackoffHint(applicantId, loaded);
            return loaded;
        }

        private static void SyncBackoffHint(string applicantId, TelemetryQueueState state)
        {
            var retryAt = ResolveRetryUntil(state);
            if (retryAt is { } until && until > DateTimeOffset.UtcNow)
                BackoffUntilByApplicant[applicantId] = until;
            else
                BackoffUntilByApplicant.TryRemove(applicantId, out _);
        }

        private static DateTimeOffset? ResolveRetryUntil(TelemetryQueueState state)
        {
            if (state.FailureCount <= 0)
                return null;

            if (state.NextRetryUtc is { } nextRetry)
                return nextRetry;

            return state.LastSendUtc is { } lastSend
                ? lastSend + ComputeRetryDelay(state.FailureCount)
                : null;
        }

        private static bool IsInBackoff(TelemetryQueueState state, DateTimeOffset now)
        {
            return ResolveRetryUntil(state) is { } until && now < until;
        }

        private static void ApplyFailureBackoff(
            string applicantId,
            TelemetryQueueState state,
            DateTimeOffset now,
            string? error)
        {
            state.LastError = error;
            state.FailureCount = Math.Min(state.FailureCount + 1, MaxFailureCount);
            state.NextRetryUtc = now + ComputeRetryDelay(state.FailureCount);
            SyncBackoffHint(applicantId, state);
        }

        private static TimeSpan ComputeRetryDelay(int failureCount)
        {
            return failureCount switch
            {
                <= 0 => TimeSpan.Zero,
                1 => TimeSpan.FromSeconds(5),
                2 => TimeSpan.FromSeconds(10),
                3 => TimeSpan.FromSeconds(20),
                4 => TimeSpan.FromSeconds(40),
                5 => TimeSpan.FromSeconds(80),
                6 => TimeSpan.FromMinutes(5),
                7 => TimeSpan.FromMinutes(15),
                8 => TimeSpan.FromHours(1),
                9 => TimeSpan.FromHours(3),
                10 => TimeSpan.FromHours(6),
                11 => TimeSpan.FromHours(12),
                _ => TimeSpan.FromHours(24),
            };
        }

        private static string FormatDelay(TimeSpan? delay)
        {
            if (delay is not { } value || value <= TimeSpan.Zero)
                return "0s";

            if (value.TotalHours >= 1)
                return $"{value.TotalHours:0.#}h";
            if (value.TotalMinutes >= 1)
                return $"{value.TotalMinutes:0.#}m";
            return $"{Math.Ceiling(value.TotalSeconds):0}s";
        }

        private static List<TelemetryEnvelope> EnforceRetentionLocked(ApplicantQueueCache cache, DateTimeOffset now)
        {
            var discarded = new List<TelemetryEnvelope>();
            var cutoff = now - MaxEventAge;
            var protectedPrefix = Math.Clamp(cache.InFlightCount, 0, cache.Document.Events.Count);

            for (var i = cache.Document.Events.Count - 1; i >= protectedPrefix; i--)
            {
                var evt = cache.Document.Events[i];
                if (evt == null || evt.TimestampUtc < cutoff)
                {
                    if (evt != null)
                        discarded.Add(evt);
                    cache.RemoveAt(i);
                }
            }

            discarded.Reverse();

            var inFlightBytes = cache.GetPrefixBytes(protectedPrefix);
            while (cache.Document.Events.Count > protectedPrefix &&
                   (cache.Document.Events.Count - protectedPrefix > MaxEventsPerApplicant ||
                    cache.TotalEstimatedBytes - inFlightBytes > MaxQueueBytesPerApplicant))
            {
                var oldest = cache.Document.Events[protectedPrefix];
                cache.RemoveAt(protectedPrefix);
                if (oldest != null)
                    discarded.Add(oldest);
            }

            return discarded;
        }

        private static bool TryReadQueueFromDisk(
            string applicantId,
            out TelemetryQueueDocument document,
            out string? readError)
        {
            readError = null;
            var path = TelemetryPaths.QueuePath(applicantId);
            var result = FileOperations.ReadJson<TelemetryQueueDocument>(
                path,
                TelemetryJson.Options,
                "TelemetryQueue");
            if (result is { Success: true, Data: not null })
            {
                document = result.Data;
                document.Events ??= [];
                return true;
            }

            if (IsRecoverableCorruptJsonReadFailure(result.ErrorMessage))
            {
                document = new();
                return true;
            }

            if (!IsMissingFileReadFailure(result.ErrorMessage))
            {
                document = null!;
                readError = result.ErrorMessage ?? "Failed to read telemetry queue file";
                return false;
            }

            var legacyPath = TelemetryPaths.LegacyQueuePath(applicantId);
            if (!string.Equals(path, legacyPath, StringComparison.Ordinal))
            {
                var legacyResult = FileOperations.ReadJson<TelemetryQueueDocument>(
                    legacyPath,
                    TelemetryJson.Options,
                    "TelemetryQueueLegacy");
                if (legacyResult is { Success: true, Data: not null })
                {
                    document = legacyResult.Data;
                    document.Events ??= [];
                    document.Events =
                    [
                        .. document.Events.Where(evt =>
                            evt != null &&
                            string.Equals(evt.ApplicantId, applicantId, StringComparison.OrdinalIgnoreCase)),
                    ];
                    var migrationWrite = WriteQueue(applicantId, document);
                    if (!migrationWrite.Success)
                        RitsuLibFramework.Logger.Warn(
                            $"[Telemetry] Failed to persist migrated queue for applicant '{applicantId}': {migrationWrite.ErrorMessage}");
                    return true;
                }

                if (!IsRecoverableCorruptJsonReadFailure(legacyResult.ErrorMessage) &&
                    !IsMissingFileReadFailure(legacyResult.ErrorMessage))
                {
                    document = null!;
                    readError = legacyResult.ErrorMessage ?? "Failed to read legacy telemetry queue file";
                    return false;
                }
            }

            document = new();
            return true;
        }

        private static bool IsMissingFileReadFailure(string? errorMessage)
        {
            return string.Equals(errorMessage, "File not found", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsRecoverableCorruptJsonReadFailure(string? errorMessage)
        {
            if (string.IsNullOrWhiteSpace(errorMessage))
                return false;

            return errorMessage.StartsWith("JSON parsing error", StringComparison.OrdinalIgnoreCase) ||
                   errorMessage.StartsWith("Deserialization resulted in null object",
                       StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(errorMessage, "File is empty", StringComparison.OrdinalIgnoreCase);
        }

        private static FileOperations.WriteResult WriteQueue(string applicantId, TelemetryQueueDocument doc)
        {
            return FileOperations.WriteJson(TelemetryPaths.QueuePath(applicantId), doc, TelemetryJson.Options,
                "TelemetryQueue");
        }

        private static TelemetryQueueState ReadState(string applicantId)
        {
            var path = TelemetryPaths.StatePath(applicantId);
            var result = FileOperations.ReadJson<TelemetryQueueState>(
                path,
                TelemetryJson.Options,
                "TelemetryQueueState");
            var migrated = false;
            if (result is not { Success: true, Data: not null })
            {
                var legacyPath = TelemetryPaths.LegacyStatePath(applicantId);
                if (!string.Equals(path, legacyPath, StringComparison.Ordinal))
                {
                    result = FileOperations.ReadJson<TelemetryQueueState>(
                        legacyPath,
                        TelemetryJson.Options,
                        "TelemetryQueueStateLegacy");
                    migrated = result is { Success: true, Data: not null };
                }
            }

            var state = result is { Success: true, Data: not null } ? result.Data : new();
            state.FailureCount = Math.Clamp(state.FailureCount, 0, MaxFailureCount);
            if (migrated)
                WriteStateWithWarning(applicantId, state);

            return state;
        }

        private static FileOperations.WriteResult WriteState(string applicantId, TelemetryQueueState state)
        {
            return FileOperations.WriteJson(TelemetryPaths.StatePath(applicantId), state, TelemetryJson.Options,
                "TelemetryQueueState");
        }

        private static void WriteStateWithWarning(string applicantId, TelemetryQueueState state)
        {
            var write = WriteState(applicantId, state);
            if (!write.Success)
                RitsuLibFramework.Logger.Warn(
                    $"[Telemetry] Failed to persist queue state for applicant '{applicantId}': {write.ErrorMessage}");
        }

        private static void RecordFlushFailure(
            string applicantId,
            Exception exception,
            long expectedClearGeneration)
        {
            RitsuLibFramework.Logger.Warn(
                $"[Telemetry] Flush failed for applicant '{applicantId}': {exception.Message}");

            try
            {
                var gate = GetApplicantGate(applicantId);
                lock (gate.IoLock)
                {
                    if (GetClearGeneration(applicantId) != expectedClearGeneration)
                        return;

                    var now = DateTimeOffset.UtcNow;
                    var state = GetOrLoadStateLocked(gate, applicantId);
                    state.LastSendUtc = now;
                    ApplyFailureBackoff(applicantId, state, now, exception.Message);
                    WriteStateWithWarning(applicantId, state);
                }
            }
            catch (Exception stateException)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[Telemetry] Failed to record flush failure for applicant '{applicantId}': {stateException.Message}");
            }
        }

        private static List<TelemetryEnvelope> DropUnauthorizedEvents(
            TelemetryApplicant applicant,
            ApplicantQueueCache cache)
        {
            var dropped = new List<TelemetryEnvelope>();
            for (var i = cache.Document.Events.Count - 1; i >= 0; i--)
            {
                var evt = cache.Document.Events[i];
                if (evt != null &&
                    string.Equals(evt.Schema, TelemetrySchemas.EventV1, StringComparison.Ordinal) &&
                    string.Equals(evt.ApplicantId, applicant.ApplicantId, StringComparison.OrdinalIgnoreCase) &&
                    !string.IsNullOrWhiteSpace(evt.EventName) &&
                    evt.Properties != null &&
                    TelemetryRegistry.TryGetRequest(applicant, evt.RequestId, out var request) &&
                    request.Category == evt.Category &&
                    TelemetryConsentStore.IsRequestGranted(applicant, request))
                    continue;

                if (evt != null)
                    dropped.Add(evt);
                cache.RemoveAt(i);
            }

            dropped.Reverse();
            return dropped;
        }

        private static bool TryRemoveSentPrefix(
            ApplicantQueueCache cache,
            IReadOnlyList<TelemetryEnvelope> sent,
            int survivingInFlight)
        {
            if (survivingInFlight < 0 || survivingInFlight > sent.Count ||
                survivingInFlight > cache.Document.Events.Count)
                return false;

            if (survivingInFlight == 0)
                return true;

            var sentIndex = 0;
            for (var i = 0; i < survivingInFlight; i++)
            {
                var queued = cache.Document.Events[i];
                while (sentIndex < sent.Count && !IsSameQueuedEvent(queued, sent[sentIndex]))
                    sentIndex++;

                if (sentIndex >= sent.Count)
                    return false;

                sentIndex++;
            }

            cache.RemovePrefix(survivingInFlight);
            return true;
        }

        private static bool IsSameQueuedEvent(TelemetryEnvelope left, TelemetryEnvelope right)
        {
            return left.Schema == right.Schema &&
                   left.ApplicantId == right.ApplicantId &&
                   left.EventName == right.EventName &&
                   left.RequestId == right.RequestId &&
                   left.Category == right.Category &&
                   left.TimestampUtc == right.TimestampUtc;
        }

        private static bool TryFreezeAndMeasureEnvelope(
            TelemetryEnvelope? envelope,
            out TelemetryEnvelope frozen,
            out int byteLength,
            out string? rejectionReason)
        {
            frozen = null!;
            byteLength = 0;
            rejectionReason = null;
            if (envelope == null)
            {
                rejectionReason = "event is null";
                return false;
            }

            byte[] wrapperBytes;
            try
            {
                wrapperBytes = JsonSerializer.SerializeToUtf8Bytes(
                    new TelemetryQueueDocument { Events = [envelope] },
                    TelemetryJson.Options);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                rejectionReason = $"JSON serialization failed: {ex.Message}";
                return false;
            }

            if (wrapperBytes.Length > MaxQueueBytesPerApplicant)
            {
                rejectionReason =
                    $"serialized size ({wrapperBytes.Length} bytes) exceeds queue limit ({MaxQueueBytesPerApplicant} bytes)";
                return false;
            }

            try
            {
                var roundTripped =
                    JsonSerializer.Deserialize<TelemetryQueueDocument>(wrapperBytes, TelemetryJson.Options);
                if (roundTripped?.Events is not [{ } cloned] || cloned.Properties == null)
                {
                    rejectionReason = "serialized envelope could not be reconstructed";
                    return false;
                }

                frozen = cloned;
                byteLength = wrapperBytes.Length;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                rejectionReason = $"JSON round-trip failed: {ex.Message}";
                return false;
            }

            return true;
        }

        private sealed record ActiveFlushHandle(
            TaskCompletionSource Completion,
            CancellationTokenSource Cancellation);

        private readonly record struct PendingItem(TelemetryEnvelope Envelope, int ByteLength);

        private sealed class PendingBuffer
        {
            private readonly List<PendingItem> _items = [];

            internal int Count => _items.Count;

            internal long TotalBytes { get; private set; }

            internal void Add(TelemetryEnvelope envelope, int byteLength)
            {
                _items.Add(new(envelope, byteLength));
                TotalBytes += byteLength;
            }

            internal void PrependRange(PendingItem[] items)
            {
                if (items.Length == 0)
                    return;

                _items.InsertRange(0, items);
                foreach (var item in items)
                    TotalBytes += item.ByteLength;
            }

            internal TelemetryEnvelope RemoveOldest()
            {
                var oldest = _items[0];
                _items.RemoveAt(0);
                TotalBytes -= oldest.ByteLength;
                if (TotalBytes < 0)
                    TotalBytes = 0;
                return oldest.Envelope;
            }

            internal PendingItem[] ToArray()
            {
                return [.. _items];
            }
        }

        private sealed class ApplicantGate
        {
            internal Lock IoLock { get; } = new();
            internal ApplicantQueueCache? Queue { get; set; }
            internal TelemetryQueueState? State { get; set; }
        }

        private sealed class ApplicantQueueCache
        {
            private readonly List<int> _eventSizes;

            private ApplicantQueueCache(TelemetryQueueDocument document, List<int> eventSizes, long totalBytes)
            {
                Document = document;
                _eventSizes = eventSizes;
                TotalEstimatedBytes = totalBytes;
            }

            internal TelemetryQueueDocument Document { get; }

            internal long TotalEstimatedBytes { get; private set; }

            internal int InFlightCount { get; set; }

            internal bool Dirty { get; set; }

            internal static ApplicantQueueCache Empty()
            {
                return new(new(), [], 0);
            }

            internal static ApplicantQueueCache FromDocument(TelemetryQueueDocument document, string applicantId)
            {
                var validEvents = new List<TelemetryEnvelope>(document.Events.Count);
                var sizes = new List<int>(document.Events.Count);
                long total = 0;
                var droppedAny = false;
                foreach (var evt in document.Events)
                {
                    if (!TryFreezeAndMeasureEnvelope(evt, out var frozen, out var size, out var reason))
                    {
                        droppedAny = true;
                        RitsuLibFramework.Logger.Warn(
                            $"[Telemetry] Skipped invalid or oversized persisted event '{evt?.EventName ?? "<null>"}' for applicant '{applicantId}': {reason}");
                        continue;
                    }

                    validEvents.Add(frozen);
                    sizes.Add(size);
                    total += size;
                }

                document.Events = validEvents;
                return new(document, sizes, total)
                {
                    Dirty = droppedAny,
                };
            }

            internal ApplicantQueueCache Clone()
            {
                var docCopy = new TelemetryQueueDocument
                {
                    SchemaVersion = Document.SchemaVersion,
                    Events = [.. Document.Events],
                };
                return new(docCopy, [.. _eventSizes], TotalEstimatedBytes)
                {
                    InFlightCount = InFlightCount,
                    Dirty = Dirty,
                };
            }

            internal void Add(TelemetryEnvelope envelope, int size)
            {
                Document.Events.Add(envelope);
                _eventSizes.Add(size);
                TotalEstimatedBytes += size;
                Dirty = true;
            }

            internal void RemoveAt(int index)
            {
                Document.Events.RemoveAt(index);
                TotalEstimatedBytes -= _eventSizes[index];
                if (TotalEstimatedBytes < 0)
                    TotalEstimatedBytes = 0;
                _eventSizes.RemoveAt(index);
                if (index < InFlightCount)
                    InFlightCount--;
                Dirty = true;
            }

            internal void RemovePrefix(int count)
            {
                for (var i = 0; i < count; i++)
                    TotalEstimatedBytes -= _eventSizes[i];
                if (TotalEstimatedBytes < 0)
                    TotalEstimatedBytes = 0;
                Document.Events.RemoveRange(0, count);
                _eventSizes.RemoveRange(0, count);
                InFlightCount = Math.Max(0, InFlightCount - count);
                Dirty = true;
            }

            internal long GetPrefixBytes(int count)
            {
                var bounded = Math.Clamp(count, 0, _eventSizes.Count);
                long sum = 0;
                for (var i = 0; i < bounded; i++)
                    sum += _eventSizes[i];
                return sum;
            }
        }
    }
}

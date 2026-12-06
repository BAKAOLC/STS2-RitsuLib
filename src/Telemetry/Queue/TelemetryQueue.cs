using STS2RitsuLib.Utils;
using STS2RitsuLib.Telemetry.Diagnostics;

namespace STS2RitsuLib.Telemetry
{
    internal static class TelemetryQueue
    {
        private const int MaxEventsPerApplicant = 2000;
        private const int MaxEventsPerFlush = 1000;
        private static readonly Lock Sync = new();
        private static readonly TimeSpan FlushDelay = TimeSpan.FromMilliseconds(250);

        private static readonly Dictionary<string, TaskCompletionSource> ActiveFlushes =
            new(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, object> ScheduledFlushes =
            new(StringComparer.OrdinalIgnoreCase);

        internal static void Enqueue(TelemetryEnvelope envelope)
        {
            lock (Sync)
            {
                var doc = ReadQueue(envelope.ApplicantId);
                doc.Events.Add(envelope);
                TelemetryEnvelope[] discarded = [];
                if (doc.Events.Count > MaxEventsPerApplicant)
                {
                    var overflow = doc.Events.Count - MaxEventsPerApplicant;
                    discarded = [.. doc.Events.Take(overflow)];
                    doc.Events.RemoveRange(0, overflow);
                }

                var write = WriteQueue(envelope.ApplicantId, doc);
                if (!write.Success)
                {
                    TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents([envelope]);
                    throw new InvalidOperationException(
                        $"Failed to persist telemetry queue for '{envelope.ApplicantId}': {write.ErrorMessage}");
                }

                TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(discarded);
                RitsuLibFramework.Logger.Debug(
                    $"[Telemetry] Queued event '{envelope.EventName}' for applicant '{envelope.ApplicantId}'. Queue size: {doc.Events.Count}.");
            }
        }

        internal static Task EnqueueAsync(
            TelemetryEnvelope envelope,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(envelope);
            return Task.Run(() => Enqueue(envelope), cancellationToken);
        }

        internal static void ScheduleFlushApplicant(string applicantId)
        {
            object marker;
            lock (Sync)
            {
                if (ScheduledFlushes.ContainsKey(applicantId))
                    return;

                marker = new();
                ScheduledFlushes.Add(applicantId, marker);
            }

            TelemetryTaskRunner.Forget(FlushScheduledAsync(applicantId, marker), "flush_applicant_scheduled");
        }

        private static async Task FlushScheduledAsync(string applicantId, object marker)
        {
            await Task.Delay(FlushDelay).ConfigureAwait(false);
            lock (Sync)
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
            using var diagnosticsScope = new TelemetryDiagnosticsScope();
            TelemetryApplicant applicant;
            TaskCompletionSource ownedFlush;
            while (true)
            {
                Task activeFlush;
                lock (Sync)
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
                        activeFlush = active.Task;
                    }
                    else
                    {
                        ownedFlush = new(TaskCreationOptions.RunContinuationsAsynchronously);
                        ActiveFlushes.Add(applicantId, ownedFlush);
                        break;
                    }
                }

                RitsuLibFramework.Logger.Debug(
                    $"[Telemetry] Waiting for the active flush for '{applicantId}'.");
                await activeFlush.WaitAsync(cancellationToken).ConfigureAwait(false);
            }

            try
            {
                var maxBatchEvents = MaxEventsPerFlush;
                while (true)
                {
                    var batchLimit = maxBatchEvents;
                    var batch = await Task.Run(
                            () => PrepareBatch(applicantId, applicant, batchLimit),
                            cancellationToken)
                        .ConfigureAwait(false);
                    if (batch.Length == 0)
                        return;

                    RitsuLibFramework.Logger.Debug(
                        $"[Telemetry] Sending {batch.Length} queued event(s) for applicant '{applicantId}' via {applicant.Adapter.AdapterId}.");

                    TelemetrySendResult result;
                    var payloadTooLarge = false;
                    try
                    {
                        if (applicant.Adapter is HttpJsonTelemetryAdapter httpAdapter)
                            (result, payloadTooLarge) = await httpAdapter
                                .SendBatchAsync(applicant, batch, cancellationToken)
                                .ConfigureAwait(false);
                        else
                            result = await applicant.Adapter.SendAsync(applicant, batch, cancellationToken)
                                .ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        result = TelemetrySendResult.Fail(ex.Message);
                    }

                    if (payloadTooLarge && batch.Length > 1)
                    {
                        maxBatchEvents = batch.Length / 2;
                        continue;
                    }

                    var shouldContinue = await Task.Run(
                            () => CommitBatchResult(applicantId, batch, result, payloadTooLarge),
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
            catch (Exception ex)
            {
                await Task.Run(
                        () => RecordFlushFailure(applicantId, ex),
                        CancellationToken.None)
                    .ConfigureAwait(false);
            }
            finally
            {
                lock (Sync)
                {
                    if (ActiveFlushes.TryGetValue(applicantId, out var active) &&
                        ReferenceEquals(active, ownedFlush))
                        ActiveFlushes.Remove(applicantId);
                }

                ownedFlush.TrySetResult();
            }
        }

        public static async Task FlushAllAsync(CancellationToken cancellationToken = default)
        {
            foreach (var applicant in TelemetryRegistry.GetApplicants())
                await FlushApplicantAsync(applicant.ApplicantId, cancellationToken);
        }

        public static void ClearApplicant(string applicantId)
        {
            lock (Sync)
            {
                var doc = ReadQueue(applicantId);
                var write = WriteQueue(applicantId, new());
                if (!write.Success)
                    throw new InvalidOperationException(
                        $"Failed to clear telemetry queue for '{applicantId}': {write.ErrorMessage}");

                TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(doc.Events);
                RitsuLibFramework.Logger.Info($"[Telemetry] Cleared queue for applicant '{applicantId}'.");
            }
        }

        internal static void PruneUnauthorized(string applicantId)
        {
            if (!TelemetryRegistry.TryGetApplicant(applicantId, out var applicant))
                return;

            lock (Sync)
            {
                var doc = ReadQueue(applicantId);
                var dropped = DropUnauthorizedEvents(applicant, doc);
                if (dropped.Count == 0)
                    return;

                var write = WriteQueue(applicantId, doc);
                if (!write.Success)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[Telemetry] Failed to persist unauthorized telemetry removal for '{applicantId}': {write.ErrorMessage}");
                    return;
                }

                TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(dropped);
                RitsuLibFramework.Logger.Info(
                    $"[Telemetry] Pruned {dropped.Count} unauthorized queued event(s) for applicant '{applicantId}'.");
            }
        }

        public static int GetQueuedEventCount(string applicantId)
        {
            lock (Sync)
            {
                return ReadQueue(applicantId).Events.Count;
            }
        }

        private static TelemetryEnvelope[] PrepareBatch(string applicantId, TelemetryApplicant applicant,
            int maxBatchEvents)
        {
            lock (Sync)
            {
                var doc = ReadQueue(applicantId);
                var dropped = DropUnauthorizedEvents(applicant, doc);
                if (dropped.Count > 0)
                {
                    var write = WriteQueue(applicantId, doc);
                    if (!write.Success)
                        throw new InvalidOperationException(
                            $"Failed to persist unauthorized telemetry removal for '{applicantId}': {write.ErrorMessage}");

                    TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(dropped);
                    RitsuLibFramework.Logger.Info(
                        $"[Telemetry] Dropped {dropped.Count} unauthorized queued event(s) for applicant '{applicantId}'.");
                }

                var state = ReadState(applicantId);
                if (state is { FailureCount: > 0, LastSendUtc: { } lastSend })
                {
                    var retryDelay =
                        TimeSpan.FromSeconds(Math.Min(300, 5 * Math.Pow(2, Math.Min(state.FailureCount - 1, 6))));
                    if (DateTimeOffset.UtcNow - lastSend < retryDelay)
                        return [];
                }

                if (doc.Events.Count != 0) return [.. doc.Events.Take(maxBatchEvents)];
                RitsuLibFramework.Logger.Debug(
                    $"[Telemetry] Flush skipped for '{applicantId}': queue is empty.");
                return [];
            }
        }

        private static bool CommitBatchResult(
            string applicantId,
            IReadOnlyList<TelemetryEnvelope> batch,
            TelemetrySendResult result,
            bool discardOversized)
        {
            lock (Sync)
            {
                var state = ReadState(applicantId);
                state.LastSendUtc = DateTimeOffset.UtcNow;

                if (result.Success || discardOversized)
                {
                    var outcome = discardOversized ? "Rejected oversized" : "Sent";
                    var queue = ReadQueue(applicantId);
                    if (!TryRemoveSentPrefix(queue, batch))
                    {
                        RitsuLibFramework.Logger.Warn(
                            $"[Telemetry] {outcome} {batch.Count} event(s) for applicant '{applicantId}', but queue changed unexpectedly. Keeping queued events to avoid data loss.");
                        return false;
                    }

                    var queueWrite = WriteQueue(applicantId, queue);
                    if (!queueWrite.Success)
                    {
                        RitsuLibFramework.Logger.Warn(
                            $"[Telemetry] {outcome} {batch.Count} event(s) for applicant '{applicantId}', but failed to persist queue removal: {queueWrite.ErrorMessage}");
                        state.LastError = queueWrite.ErrorMessage;
                        state.FailureCount = Math.Min(state.FailureCount, 6) + 1;
                        WriteStateWithWarning(applicantId, state);
                        return false;
                    }

                    if (discardOversized)
                    {
                        TelemetryRuntime.ResetStartupDeliveryForDiscardedEvents(batch);
                        RitsuLibFramework.Logger.Warn(
                            $"[Telemetry] Discarded an oversized event for applicant '{applicantId}': {result.ErrorMessage}");
                    }
                    else
                        TelemetryRuntime.MarkStartupDeliveryConfirmed(batch);

                    state.LastError = null;
                    state.FailureCount = 0;
                    RitsuLibFramework.Logger.Debug(
                        $"[Telemetry] {outcome} {batch.Count} event(s) for applicant '{applicantId}'. Remaining queue size: {queue.Events.Count}.");
                    WriteStateWithWarning(applicantId, state);
                    return true;
                }

                state.LastError = result.ErrorMessage;
                state.FailureCount = Math.Min(state.FailureCount, 6) + 1;
                WriteStateWithWarning(applicantId, state);
                RitsuLibFramework.Logger.Warn(
                    $"[Telemetry] Send failed for applicant '{applicantId}': {result.ErrorMessage}");
                return false;
            }
        }

        private static TelemetryQueueDocument ReadQueue(string applicantId)
        {
            var path = TelemetryPaths.QueuePath(applicantId);
            var result = FileOperations.ReadJson<TelemetryQueueDocument>(
                path,
                TelemetryJson.Options,
                "TelemetryQueue");
            var migrated = false;
            if (result is not { Success: true, Data: not null })
            {
                var legacyPath = TelemetryPaths.LegacyQueuePath(applicantId);
                if (!string.Equals(path, legacyPath, StringComparison.Ordinal))
                {
                    result = FileOperations.ReadJson<TelemetryQueueDocument>(
                        legacyPath,
                        TelemetryJson.Options,
                        "TelemetryQueueLegacy");
                    migrated = result is { Success: true, Data: not null };
                }
            }

            var document = result is { Success: true, Data: not null } ? result.Data : new();
            document.Events ??= [];
            // Keep migration filtering and persistence grouped as one optional transaction.
            // ReSharper disable once InvertIf
            if (migrated)
            {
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
            }

            return document;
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
            state.FailureCount = Math.Clamp(state.FailureCount, 0, 7);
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

        private static void RecordFlushFailure(string applicantId, Exception exception)
        {
            RitsuLibFramework.Logger.Warn(
                $"[Telemetry] Flush failed for applicant '{applicantId}': {exception.Message}");

            try
            {
                lock (Sync)
                {
                    var state = ReadState(applicantId);
                    state.LastSendUtc = DateTimeOffset.UtcNow;
                    state.LastError = exception.Message;
                    state.FailureCount = Math.Min(state.FailureCount, 6) + 1;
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
            TelemetryQueueDocument queue)
        {
            var dropped = new List<TelemetryEnvelope>();
            for (var i = queue.Events.Count - 1; i >= 0; i--)
            {
                var evt = queue.Events[i];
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
                queue.Events.RemoveAt(i);
            }

            dropped.Reverse();
            return dropped;
        }

        private static bool TryRemoveSentPrefix(TelemetryQueueDocument queue, IReadOnlyList<TelemetryEnvelope> sent)
        {
            if (sent.Count > queue.Events.Count)
                return false;

            if (sent.Where((t, i) => !IsSameQueuedEvent(queue.Events[i], t)).Any()) return false;

            queue.Events.RemoveRange(0, sent.Count);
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
    }
}

using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text.Json.Serialization;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Replay;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.Diagnostics;

namespace STS2RitsuLib.Networking.StateDivergence
{
    internal sealed record StateDivergenceActionTypesSnapshot(
        int Count,
        uint MapHash,
        IReadOnlyList<string> TypeNames);

    internal sealed record StateDivergenceCombatHistoryEntry(
        int Index,
        string EntryType,
        string? Actor,
        string Text);

    internal sealed record StateDivergenceCombatHistorySnapshot(
        int TotalEntryCount,
        int IncludedEntryCount,
        int DroppedOldEntryCount,
        IReadOnlyList<StateDivergenceCombatHistoryEntry> Entries);

    internal sealed record StateDivergenceReplayEventEntry(
        int Index,
        string EventType,
        ulong? PlayerId,
        string? ActionType,
        string? ActionSummary,
        uint? HookId,
        string? GameActionType,
        uint? ActionId,
        uint? ChoiceId,
        string? ChoiceSummary);

    internal sealed record StateDivergenceChecksumTraceEntry(
        uint Id,
        uint Checksum,
        string ChecksumHex,
        string Context,
        string? FingerprintContext);

    internal sealed record StateDivergenceCombatReplaySnapshot(
        bool IsRecording,
        uint? ModelIdHash,
        uint? NextActionId,
        uint? NextChecksumId,
        uint? NextHookId,
        IReadOnlyList<uint> ChoiceIds,
        IReadOnlyList<int> RewardIds,
        int TotalEventCount,
        int IncludedEventCount,
        int DroppedOldEventCount,
        IReadOnlyList<StateDivergenceReplayEventEntry> Events,
        int TotalChecksumCount,
        int IncludedChecksumCount,
        int DroppedOldChecksumCount,
        IReadOnlyList<StateDivergenceChecksumTraceEntry> RecentReplayChecksums);

    internal sealed record StateDivergenceChecksumTrackerSnapshot(
        uint NextId,
        IReadOnlyList<StateDivergenceChecksumTraceEntry> RecentChecksums,
        StateDivergenceChecksumTraceEntry? PreviousChecksum,
        bool HasPreviousStateDump);

    internal sealed record StateDivergencePlayerActionQueueSnapshot(
        ulong OwnerId,
        bool IsPaused,
        bool IsCancellingCombatActions,
        bool IsCancellingPlayerDrivenCombatActions,
        bool IsCancellingPlayCardActions,
        IReadOnlyList<string> Actions);

    internal sealed record StateDivergencePendingChoiceSnapshot(
        ulong SenderId,
        uint ChoiceId,
        bool IsCompleted);

    internal sealed record StateDivergenceSynchronizerSnapshot(
        bool? ActionExecutorIsPaused,
        bool? ActionExecutorIsRunning,
        string? CurrentlyRunningAction,
        string? SynchronizerCombatState,
        uint? NextHookId,
        IReadOnlyList<string> HookActions,
        IReadOnlyList<string> WaitingForPlayerTurn,
        IReadOnlyList<string> WaitingForCombatEnd,
        uint? NextActionId,
        bool? ActionQueueIsEmpty,
        bool? ActionQueueWasReset,
        bool? ActionQueueIsInCombat,
        bool? ActionQueueIsHoldingHookActions,
        IReadOnlyList<string> WaitingForResumption,
        IReadOnlyList<StateDivergencePlayerActionQueueSnapshot> PlayerQueues,
        IReadOnlyList<uint> ChoiceIds,
        IReadOnlyList<StateDivergencePendingChoiceSnapshot> PendingReceivedChoices);

    internal sealed record StateDivergenceDiagnosticIssueEntry(
        long Sequence,
        string Severity,
        string Category,
        string Confidence,
        int Count,
        string Source,
        string Title,
        string Summary,
        string? SuspectedModId,
        string? AssemblyName,
        string? TargetSignature,
        DateTimeOffset LastSeenUtc);

    internal sealed record StateDivergenceRitsuDiagnosticsSnapshot(
        bool IsFrameworkHalted,
        string? FrameworkFailureSummary,
        int TotalIssueCount,
        int ErrorCount,
        int WarningCount,
        int FrameworkErrorCount,
        int FrameworkWarningCount,
        int ExternalNoticeCount,
        int DroppedIssueCount,
        long DroppedExceptionEvents,
        IReadOnlyList<StateDivergenceDiagnosticIssueEntry> Issues);

    internal sealed record StateDivergenceOperationalContext(
        DateTimeOffset CapturedAtUtc,
        StateDivergenceActionTypesSnapshot? ActionTypes,
        StateDivergenceCombatHistorySnapshot? CombatHistory,
        StateDivergenceCombatReplaySnapshot? CombatReplay,
        StateDivergenceChecksumTrackerSnapshot? ChecksumTracker,
        StateDivergenceSynchronizerSnapshot? Synchronizers,
        StateDivergenceRitsuDiagnosticsSnapshot? RitsuDiagnostics)
    {
        [JsonIgnore] public string? PreviousStateDump { get; init; }

        [JsonIgnore] public NetFullCombatState? PreviousFullState { get; init; }

        public StateDivergenceOperationalContext ToWireSnapshot(
            int maxCombatHistory = 48,
            int maxReplayEvents = 48,
            int maxReplayChecksums = 20,
            int maxDiagnosticIssues = 8)
        {
            return new(
                CapturedAtUtc,
                ActionTypes,
                TrimCombatHistory(CombatHistory, maxCombatHistory),
                TrimCombatReplay(CombatReplay, maxReplayEvents, maxReplayChecksums),
                ChecksumTracker,
                Synchronizers,
                TrimDiagnostics(RitsuDiagnostics, maxDiagnosticIssues));
        }

        private static StateDivergenceCombatHistorySnapshot? TrimCombatHistory(
            StateDivergenceCombatHistorySnapshot? snapshot,
            int maxEntries)
        {
            if (snapshot == null || snapshot.Entries.Count <= maxEntries)
                return snapshot;

            var entries = maxEntries <= 0 ? [] : snapshot.Entries.TakeLast(maxEntries).ToArray();
            return snapshot with
            {
                IncludedEntryCount = entries.Length,
                DroppedOldEntryCount = Math.Max(0, snapshot.TotalEntryCount - entries.Length),
                Entries = entries,
            };
        }

        private static StateDivergenceCombatReplaySnapshot? TrimCombatReplay(
            StateDivergenceCombatReplaySnapshot? snapshot,
            int maxEvents,
            int maxChecksums)
        {
            if (snapshot == null)
                return null;

            var events = snapshot.Events.Count <= maxEvents
                ? snapshot.Events
                : maxEvents <= 0
                    ? []
                    : snapshot.Events.TakeLast(maxEvents).ToArray();
            var checksums = snapshot.RecentReplayChecksums.Count <= maxChecksums
                ? snapshot.RecentReplayChecksums
                : maxChecksums <= 0
                    ? []
                    : snapshot.RecentReplayChecksums.TakeLast(maxChecksums).ToArray();
            return snapshot with
            {
                IncludedEventCount = events.Count,
                DroppedOldEventCount = Math.Max(0, snapshot.TotalEventCount - events.Count),
                Events = events,
                IncludedChecksumCount = checksums.Count,
                DroppedOldChecksumCount = Math.Max(0, snapshot.TotalChecksumCount - checksums.Count),
                RecentReplayChecksums = checksums,
            };
        }

        private static StateDivergenceRitsuDiagnosticsSnapshot? TrimDiagnostics(
            StateDivergenceRitsuDiagnosticsSnapshot? snapshot,
            int maxIssues)
        {
            if (snapshot == null || snapshot.Issues.Count <= maxIssues)
                return snapshot;

            return snapshot with
            {
                Issues = maxIssues <= 0 ? [] : snapshot.Issues.TakeLast(maxIssues).ToArray(),
            };
        }
    }

    internal static class StateDivergenceOperationalContextCapture
    {
        private const int MaxLocalCombatHistoryEntries = 512;
        private const int MaxLocalReplayEvents = 512;
        private const int MaxLocalReplayChecksums = 40;
        private const int MaxLocalDiagnosticIssues = 16;
        private const int MaxActionQueueItems = 64;
        private const int MaxSummaryChars = 320;

        private const BindingFlags AnyInstanceField =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly FieldInfo? ActionTypesCacheField =
            AccessTools.DeclaredField(typeof(ActionTypes), "_cache");

        private static readonly FieldInfo? NetTypeCacheIdToTypeField =
            AccessTools.DeclaredField(typeof(NetTypeCache<INetAction>), "_idToType");

        private static readonly FieldInfo? CombatReplayField =
            AccessTools.DeclaredField(typeof(CombatReplayWriter), "_replay");

        private static readonly FieldInfo? ChecksumTrackerChecksumsField =
            AccessTools.DeclaredField(typeof(ChecksumTracker), "_checksums");

        private static readonly FieldInfo? SyncHookActionsField =
            AccessTools.DeclaredField(typeof(ActionQueueSynchronizer), "_hookActions");

        private static readonly FieldInfo? SyncWaitingForPlayerTurnField =
            AccessTools.DeclaredField(typeof(ActionQueueSynchronizer), "_requestedActionsWaitingForPlayerTurn");

        private static readonly FieldInfo? SyncWaitingForCombatEndField =
            AccessTools.DeclaredField(typeof(ActionQueueSynchronizer), "_outOfCombatActionsWaitingForCombatEnd");

        private static readonly FieldInfo? QueueSetQueuesField =
            AccessTools.DeclaredField(typeof(ActionQueueSet), "_actionQueues");

        private static readonly FieldInfo? QueueSetResumptionField =
            AccessTools.DeclaredField(typeof(ActionQueueSet), "_actionsWaitingForResumption");

        private static readonly FieldInfo? QueueSetIsInCombatField =
            AccessTools.DeclaredField(typeof(ActionQueueSet), "_isInCombat");

        private static readonly FieldInfo? QueueSetIsHoldingHookActionsField =
            AccessTools.DeclaredField(typeof(ActionQueueSet), "_isHoldingHookActions");

        private static readonly FieldInfo? QueueSetWasResetField =
            AccessTools.DeclaredField(typeof(ActionQueueSet), "_wasReset");

        private static readonly FieldInfo? ChoiceSyncReceivedChoicesField =
            AccessTools.DeclaredField(typeof(PlayerChoiceSynchronizer), "_receivedChoices");

        public static StateDivergenceOperationalContext CaptureLocal(
            uint currentChecksumId,
            ChecksumTracker? tracker = null)
        {
            var runManager = RunManager.Instance;
            var activeTracker = tracker ?? runManager?.ChecksumTracker;
            var checksumSnapshot = CaptureChecksumTracker(
                activeTracker,
                currentChecksumId,
                out var previousStateDump,
                out var previousFullState);

            return new(
                DateTimeOffset.UtcNow,
                CaptureActionTypes(),
                CaptureCombatHistory(),
                CaptureCombatReplay(runManager?.CombatReplayWriter),
                checksumSnapshot,
                CaptureSynchronizers(runManager),
                CaptureRitsuDiagnostics())
            {
                PreviousStateDump = previousStateDump,
                PreviousFullState = previousFullState,
            };
        }

        public static StateDivergenceActionTypesSnapshot? CaptureActionTypes()
        {
            try
            {
                var cache = ActionTypesCacheField?.GetValue(null);
                if (cache == null || NetTypeCacheIdToTypeField?.GetValue(cache) is not List<Type> types)
                    return null;

                var names = types
                    .Select(static type => type.FullName ?? type.Name)
                    .ToArray();
                return new(names.Length, StableHash(names), names);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn(
                    $"[State divergence diagnostics] Failed to capture ActionTypes map: {ex.Message}");
                return null;
            }
        }

        private static StateDivergenceCombatHistorySnapshot? CaptureCombatHistory()
        {
            try
            {
                var history = CombatManager.Instance?.History;
                if (history == null)
                    return null;

                var all = history.Entries.ToArray();
                var startIndex = Math.Max(0, all.Length - MaxLocalCombatHistoryEntries);
                var entries = new List<StateDivergenceCombatHistoryEntry>(all.Length - startIndex);
                for (var i = startIndex; i < all.Length; i++)
                {
                    var entry = all[i];
                    entries.Add(new(
                        i,
                        entry.GetType().Name,
                        FormatCreature(entry.Actor),
                        FormatCombatHistoryText(entry)));
                }

                return new(all.Length, entries.Count, startIndex, entries);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn(
                    $"[State divergence diagnostics] Failed to capture CombatHistory: {ex.Message}");
                return null;
            }
        }

        private static StateDivergenceCombatReplaySnapshot? CaptureCombatReplay(CombatReplayWriter? replayWriter)
        {
            if (replayWriter == null)
                return null;

            try
            {
                if (CombatReplayField?.GetValue(replayWriter) is not CombatReplay replay)
                    return new(false, null, null, null, null, [], [], 0, 0, 0, [], 0, 0, 0, []);

                var allEvents = replay.events ?? [];
                var eventStart = Math.Max(0, allEvents.Count - MaxLocalReplayEvents);
                var events = new List<StateDivergenceReplayEventEntry>(allEvents.Count - eventStart);
                for (var i = eventStart; i < allEvents.Count; i++)
                {
                    var ev = allEvents[i];
                    events.Add(new(
                        i,
                        ev.eventType.ToString(),
                        ev.playerId,
                        ev.action?.GetType().Name,
                        ev.action != null ? FormatNetAction(ev.action) : null,
                        ev.hookId,
                        ev.gameActionType?.ToString(),
                        ev.actionId,
                        ev.choiceId,
                        ev.playerChoiceResult is { } choice ? FormatPlayerChoiceResult(choice) : null));
                }

                var allChecksums = replay.checksumData ?? [];
                var checksumStart = Math.Max(0, allChecksums.Count - MaxLocalReplayChecksums);
                var checksums = new List<StateDivergenceChecksumTraceEntry>(allChecksums.Count - checksumStart);
                for (var i = checksumStart; i < allChecksums.Count; i++)
                {
                    var item = allChecksums[i];
                    checksums.Add(new(
                        item.checksumData.id,
                        item.checksumData.checksum,
                        item.checksumData.checksum.ToString("x8", CultureInfo.InvariantCulture),
                        Truncate(item.context, MaxSummaryChars),
                        null));
                }

                return new(
                    true,
                    replay.modelIdHash,
                    replay.nextActionId,
                    replay.nextChecksumId,
                    replay.nextHookId,
                    [.. replay.choiceIds],
                    [.. replay.rewardIds],
                    allEvents.Count,
                    events.Count,
                    eventStart,
                    events,
                    allChecksums.Count,
                    checksums.Count,
                    checksumStart,
                    checksums);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn(
                    $"[State divergence diagnostics] Failed to capture CombatReplay context: {ex.Message}");
                return null;
            }
        }

        private static StateDivergenceChecksumTrackerSnapshot? CaptureChecksumTracker(
            ChecksumTracker? tracker,
            uint currentChecksumId,
            out string? previousStateDump,
            out NetFullCombatState? previousFullState)
        {
            previousStateDump = null;
            previousFullState = null;
            if (tracker == null)
                return null;

            try
            {
                var recent = new List<StateDivergenceChecksumTraceEntry>();
                StateDivergenceChecksumTraceEntry? previousEntry = null;
                if (ChecksumTrackerChecksumsField?.GetValue(tracker) is IList trackedList)
                {
                    var currentIndex = -1;
                    var entries = new List<(StateDivergenceChecksumTraceEntry Trace, NetFullCombatState? State)>(
                        trackedList.Count);
                    foreach (var item in trackedList)
                    {
                        var type = item?.GetType();
                        if (type?.GetField("data", AnyInstanceField)?.GetValue(item) is not NetChecksumData data)
                            continue;

                        var context = type.GetField("context", AnyInstanceField)?.GetValue(item) as string ?? "";
                        var fingerprint = type.GetField("fingerprintContext", AnyInstanceField)?.GetValue(item)
                            as string;
                        var fullState = type.GetField("fullState", AnyInstanceField)?.GetValue(item)
                            as NetFullCombatState;
                        var trace = new StateDivergenceChecksumTraceEntry(
                            data.id,
                            data.checksum,
                            data.checksum.ToString("x8", CultureInfo.InvariantCulture),
                            Truncate(context, MaxSummaryChars),
                            string.IsNullOrWhiteSpace(fingerprint) ? null : Truncate(fingerprint, MaxSummaryChars));
                        if (data.id == currentChecksumId)
                            currentIndex = entries.Count;
                        entries.Add((trace, fullState));
                        recent.Add(trace);
                    }

                    var previousIndex = currentIndex > 0
                        ? currentIndex - 1
                        : entries.FindLastIndex(entry => entry.Trace.Id < currentChecksumId);
                    if (previousIndex >= 0 && previousIndex < entries.Count)
                    {
                        previousEntry = entries[previousIndex].Trace;
                        previousFullState = entries[previousIndex].State;
                        previousStateDump = previousFullState?.ToString();
                    }
                }

                return new(
                    tracker.NextId,
                    recent,
                    previousEntry,
                    !string.IsNullOrWhiteSpace(previousStateDump));
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn(
                    $"[State divergence diagnostics] Failed to capture ChecksumTracker timeline: {ex.Message}");
                return null;
            }
        }

        private static StateDivergenceSynchronizerSnapshot? CaptureSynchronizers(RunManager? runManager)
        {
            if (runManager == null)
                return null;

            try
            {
                var executor = runManager.ActionExecutor;
                var synchronizer = runManager.ActionQueueSynchronizer;
                var queueSet = runManager.ActionQueueSet;
                var choiceSync = runManager.PlayerChoiceSynchronizer;

                var hookActions = ReadFormattedGameActions(SyncHookActionsField?.GetValue(synchronizer));
                var waitingTurn = ReadFormattedGameActions(SyncWaitingForPlayerTurnField?.GetValue(synchronizer));
                var waitingCombatEnd = ReadFormattedGameActions(SyncWaitingForCombatEndField?.GetValue(synchronizer));
                var waitingResumption = ReadWaitingForResumption(QueueSetResumptionField?.GetValue(queueSet));
                var playerQueues = ReadPlayerActionQueues(QueueSetQueuesField?.GetValue(queueSet));
                var pendingChoices = ReadPendingChoices(ChoiceSyncReceivedChoicesField?.GetValue(choiceSync));

                return new(
                    executor?.IsPaused,
                    executor?.IsRunning,
                    executor?.CurrentlyRunningAction is { } running ? FormatGameAction(running) : null,
                    synchronizer?.CombatState.ToString(),
                    synchronizer?.NextHookId,
                    hookActions,
                    waitingTurn,
                    waitingCombatEnd,
                    queueSet?.NextActionId,
                    queueSet?.IsEmpty,
                    queueSet != null ? QueueSetWasResetField?.GetValue(queueSet) as bool? : null,
                    queueSet != null ? QueueSetIsInCombatField?.GetValue(queueSet) as bool? : null,
                    queueSet != null ? QueueSetIsHoldingHookActionsField?.GetValue(queueSet) as bool? : null,
                    waitingResumption,
                    playerQueues,
                    choiceSync != null ? [.. choiceSync.ChoiceIds] : [],
                    pendingChoices);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn(
                    $"[State divergence diagnostics] Failed to capture synchronizer state: {ex.Message}");
                return null;
            }
        }

        private static StateDivergenceRitsuDiagnosticsSnapshot CaptureRitsuDiagnostics()
        {
            var snapshot = RitsuDiagnosticStore.GetSnapshot();
            var issues = snapshot.Issues
                .TakeLast(MaxLocalDiagnosticIssues)
                .Select(static issue => new StateDivergenceDiagnosticIssueEntry(
                    issue.Sequence,
                    issue.Severity.ToString(),
                    issue.Category.ToString(),
                    issue.Confidence.ToString(),
                    issue.Count,
                    issue.Source,
                    issue.Title,
                    issue.Summary,
                    issue.SuspectedModId,
                    issue.AssemblyName,
                    issue.TargetSignature,
                    issue.LastSeenUtc))
                .ToArray();
            return new(
                snapshot.IsFrameworkHalted,
                snapshot.FrameworkFailureSummary,
                snapshot.TotalIssueCount,
                snapshot.ErrorCount,
                snapshot.WarningCount,
                snapshot.FrameworkErrorCount,
                snapshot.FrameworkWarningCount,
                snapshot.ExternalNoticeCount,
                snapshot.DroppedIssueCount,
                snapshot.DroppedExceptionEvents,
                issues);
        }

        private static IReadOnlyList<string> ReadFormattedGameActions(object? collection)
        {
            if (collection is not IEnumerable enumerable)
                return [];

            var list = new List<string>();
            foreach (var item in enumerable)
            {
                if (item is not GameAction action)
                    continue;

                list.Add(FormatGameAction(action));
                if (list.Count >= MaxActionQueueItems)
                    break;
            }

            return list;
        }

        private static IReadOnlyList<string> ReadWaitingForResumption(object? collection)
        {
            if (collection is not IEnumerable enumerable)
                return [];

            var list = new List<string>();
            foreach (var item in enumerable)
            {
                if (item == null)
                    continue;

                var type = item.GetType();
                var oldId = type.GetField("oldId", AnyInstanceField)?.GetValue(item);
                var newId = type.GetField("newId", AnyInstanceField)?.GetValue(item);
                list.Add($"{oldId}->{newId}");
                if (list.Count >= MaxActionQueueItems)
                    break;
            }

            return list;
        }

        private static IReadOnlyList<StateDivergencePlayerActionQueueSnapshot> ReadPlayerActionQueues(
            object? collection)
        {
            if (collection is not IEnumerable enumerable)
                return [];

            var queues = new List<StateDivergencePlayerActionQueueSnapshot>();
            foreach (var item in enumerable)
            {
                if (item == null)
                    continue;

                var type = item.GetType();
                var ownerId = type.GetField("ownerId", AnyInstanceField)?.GetValue(item) is ulong id ? id : 0UL;
                var isPaused = type.GetField("isPaused", AnyInstanceField)?.GetValue(item) is true;
                var isCancellingCombat =
                    type.GetField("isCancellingCombatActions", AnyInstanceField)?.GetValue(item) is true;
                var isCancellingPlayerDriven =
                    type.GetField("isCancellingPlayerDrivenCombatActions", AnyInstanceField)?.GetValue(item) is true;
                var isCancellingPlayCard = ReadIsCancellingPlayCardActions(item, type);
                var actions = ReadFormattedGameActions(type.GetField("actions", AnyInstanceField)?.GetValue(item));
                queues.Add(new(
                    ownerId,
                    isPaused,
                    isCancellingCombat,
                    isCancellingPlayerDriven,
                    isCancellingPlayCard,
                    actions));
            }

            return queues;
        }

        private static bool ReadIsCancellingPlayCardActions(object queue, Type queueType)
        {
            if (queueType.GetProperty("IsCancellingPlayCardActions", AnyInstanceField)?.GetValue(queue) is bool prop)
                return prop;

            if (queueType.GetField("isCancellingPlayCardActions", AnyInstanceField)?.GetValue(queue) is bool field)
                return field;

            return queueType.GetField("actionCancellingPlayCardActions", AnyInstanceField)?.GetValue(queue) != null;
        }

        private static IReadOnlyList<StateDivergencePendingChoiceSnapshot> ReadPendingChoices(object? collection)
        {
            if (collection is not IEnumerable enumerable)
                return [];

            var choices = new List<StateDivergencePendingChoiceSnapshot>();
            foreach (var item in enumerable)
            {
                if (item == null)
                    continue;

                var type = item.GetType();
                var senderId = type.GetField("senderId", AnyInstanceField)?.GetValue(item) is ulong id ? id : 0UL;
                var choiceId = type.GetField("choiceId", AnyInstanceField)?.GetValue(item) is uint cid ? cid : 0U;
                var completed = type.GetField("completionSource", AnyInstanceField)?.GetValue(item)
                    is TaskCompletionSource<NetPlayerChoiceResult> { Task.IsCompleted: true };
                choices.Add(new(senderId, choiceId, completed));
                if (choices.Count >= MaxActionQueueItems)
                    break;
            }

            return choices;
        }

        private static string FormatGameAction(GameAction action)
        {
            try
            {
                var idText = action.Id.HasValue ? $"#{action.Id.Value}" : "#?";
                var detail = action.ToString();
                var typeName = action.GetType().Name;
                var header =
                    $"{typeName}{idText}[owner={action.OwnerId}, state={action.State}, type={action.ActionType}]";
                if (string.IsNullOrWhiteSpace(detail) ||
                    string.Equals(detail, action.GetType().FullName, StringComparison.Ordinal) ||
                    string.Equals(detail, typeName, StringComparison.Ordinal))
                    return header;

                return Truncate($"{header} {detail}", MaxSummaryChars);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return $"{action.GetType().Name}[format-error={ex.GetType().Name}]";
            }
        }

        private static string FormatNetAction(INetAction action)
        {
            try
            {
                var type = action.GetType();
                var text = action.ToString();
                if (!string.IsNullOrWhiteSpace(text) &&
                    !string.Equals(text, type.FullName, StringComparison.Ordinal) &&
                    !string.Equals(text, type.Name, StringComparison.Ordinal))
                    return Truncate(text, MaxSummaryChars);

                var parts = new List<string>();
                foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public).Take(6))
                    parts.Add($"{field.Name}={FormatSimpleValue(field.GetValue(action))}");

                return parts.Count == 0
                    ? type.Name
                    : Truncate($"{type.Name}({string.Join(", ", parts)})", MaxSummaryChars);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return $"{action.GetType().Name}[format-error={ex.GetType().Name}]";
            }
        }

        private static string FormatPlayerChoiceResult(NetPlayerChoiceResult result)
        {
            var parts = new List<string> { $"type={result.type}" };
            if (result.canonicalCards is { Count: > 0 })
                parts.Add(
                    $"canonical=[{string.Join(", ", result.canonicalCards.Select(static c => c.Id.ToString()))}]");
            if (result.combatCards is { Count: > 0 })
                parts.Add($"combat=[{string.Join(", ", result.combatCards.Select(static c => c.ToString()))}]");
            if (result.deckCards is { Count: > 0 })
                parts.Add($"deck=[{string.Join(", ", result.deckCards.Select(static c => c.ToString()))}]");
            if (result.mutableCards is { Count: > 0 })
                parts.Add(
                    $"mutable=[{string.Join(", ", result.mutableCards.Select(static c => c.Id?.ToString() ?? "null"))}]");
            if (result.mutableCardOwner.HasValue)
                parts.Add($"mutableOwner={result.mutableCardOwner.Value}");
            if (result.indexes is { Count: > 0 })
                parts.Add($"indexes=[{string.Join(", ", result.indexes)}]");
            if (result.playerId.HasValue)
                parts.Add($"playerId={result.playerId.Value}");
            return Truncate(string.Join("; ", parts), MaxSummaryChars);
        }

        private static string? FormatCreature(Creature? creature)
        {
            if (creature == null)
                return null;

            if (creature.Player != null)
                return $"Player:{creature.Player.NetId}({creature.ModelId})";

            return creature.CombatId.HasValue
                ? $"{creature.ModelId}#{creature.CombatId.Value}"
                : creature.ModelId.ToString();
        }

        private static string FormatCombatHistoryText(CombatHistoryEntry entry)
        {
            try
            {
                return Truncate(entry.HumanReadableString, MaxSummaryChars);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return $"{entry.GetType().Name}[format-error={ex.GetType().Name}]";
            }
        }

        private static string FormatSimpleValue(object? value)
        {
            return value switch
            {
                null => "null",
                string text => text,
                IEnumerable enumerable =>
                    $"[{string.Join(", ", enumerable.Cast<object?>().Take(6).Select(static v => v?.ToString() ?? "null"))}]",
                _ => value.ToString() ?? "null",
            };
        }

        private static string Truncate(string value, int maxChars)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= maxChars)
                return value;

            return value[..Math.Max(0, maxChars - 3)] + "...";
        }

        private static uint StableHash(IEnumerable<string> values)
        {
            unchecked
            {
                var hash = 2166136261u;
                foreach (var value in values)
                {
                    foreach (var ch in value)
                    {
                        hash ^= ch;
                        hash *= 16777619u;
                    }

                    hash ^= 0xffu;
                    hash *= 16777619u;
                }

                return hash;
            }
        }
    }
}

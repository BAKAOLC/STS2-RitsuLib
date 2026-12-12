using System.Reflection;
using System.Text;
using System.Text.Json;
using Godot;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Replay;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Managers;
using STS2RitsuLib.RunData;
using STS2RitsuLib.RunData.Patches;

namespace STS2RitsuLib.Networking.StateDivergence
{
    internal sealed record StateDivergenceRunSaveArtifact(
        string EntryName,
        byte[] Utf8JsonBytes,
        long? StartTime);

    internal sealed record StateDivergenceRunSaveCaptureResult(
        StateDivergenceRunSaveArtifact? LiveSave,
        string? LiveSaveError,
        StateDivergenceRunSaveArtifact? RoomStartSave,
        string? RoomStartSaveError,
        StateDivergenceRunSaveArtifact? DiskSave,
        string? DiskSaveError)
    {
        public IReadOnlyList<string> IncludedEntryNames
        {
            get
            {
                var names = new List<string>(3);
                if (LiveSave != null)
                    names.Add(LiveSave.EntryName);
                if (RoomStartSave != null)
                    names.Add(RoomStartSave.EntryName);
                if (DiskSave != null)
                    names.Add(DiskSave.EntryName);
                return names;
            }
        }
    }

    internal static class StateDivergenceRunSaveCapture
    {
        internal const string LiveSaveEntryName = "run-save-live.save";
        internal const string RoomStartSaveEntryName = "run-save-room-start.save";
        internal const string DiskSaveEntryName = "run-save-disk.save";
        private const int MaxSaveArtifactBytes = 4 * 1024 * 1024;

        private static readonly FieldInfo? CombatReplayField =
            typeof(CombatReplayWriter).GetField("_replay", BindingFlags.Instance | BindingFlags.NonPublic);

        public static StateDivergenceRunSaveCaptureResult CaptureCurrentRun()
        {
            var runManager = RunManager.Instance;
            if (runManager?.State == null)
                return new(
                    null,
                    "No active run state.",
                    null,
                    "No active run state.",
                    null,
                    "No active run state.");

            var live = CaptureLiveSave(runManager, out var liveError);
            var roomStart = CaptureRoomStartSave(runManager, out var roomStartError);
            var disk = CaptureDiskSave(runManager, live?.StartTime, out var diskError);

            return new(live, liveError, roomStart, roomStartError, disk, diskError);
        }

        private static StateDivergenceRunSaveArtifact? CaptureLiveSave(RunManager runManager, out string? error)
        {
            error = null;
            try
            {
                SerializableRun liveSave;
                using (RunSavedDataPatchHelpers.SuppressSaveRunCapture())
                {
                    liveSave = runManager.ToSave(null);
                }

                var rawBytes = Encoding.UTF8.GetBytes(JsonSerializationUtility.ToJson(liveSave));
                var bytes = RunSavedDataRegistry.InjectIntoUtf8Json(rawBytes, liveSave);
                if (bytes.Length > MaxSaveArtifactBytes)
                {
                    error = $"Live save exceeded {MaxSaveArtifactBytes} bytes ({bytes.Length} bytes).";
                    return null;
                }

                return new(LiveSaveEntryName, bytes, liveSave.StartTime);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                error = ex.Message;
                RitsuLibFramework.Logger.Warn(
                    $"[State divergence diagnostics] Failed to capture live run save: {ex.Message}");
                return null;
            }
        }

        private static StateDivergenceRunSaveArtifact? CaptureRoomStartSave(RunManager runManager, out string? error)
        {
            error = null;
            try
            {
                var replayWriter = runManager.CombatReplayWriter;
                if (replayWriter == null ||
                    CombatReplayField?.GetValue(replayWriter) is not CombatReplay { serializableRun: { } snapshot })
                {
                    error = "No room-start combat replay snapshot is available.";
                    return null;
                }

                var rawBytes = Encoding.UTF8.GetBytes(JsonSerializationUtility.ToJson(snapshot));
                var bytes = RunSavedDataRegistry.InjectIntoUtf8Json(rawBytes, snapshot);
                if (bytes.Length > MaxSaveArtifactBytes)
                {
                    error = $"Room-start save exceeded {MaxSaveArtifactBytes} bytes ({bytes.Length} bytes).";
                    return null;
                }

                return new(RoomStartSaveEntryName, bytes, snapshot.StartTime);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                error = ex.Message;
                RitsuLibFramework.Logger.Warn(
                    $"[State divergence diagnostics] Failed to capture room-start run save: {ex.Message}");
                return null;
            }
        }

        private static StateDivergenceRunSaveArtifact? CaptureDiskSave(
            RunManager runManager,
            long? expectedStartTime,
            out string? error)
        {
            error = null;
            try
            {
                var netType = runManager.NetService?.Type;
                if (netType is not (NetGameType.Host or NetGameType.Singleplayer))
                {
                    error = $"Skipped disk save for network role '{netType?.ToString() ?? "None"}'.";
                    return null;
                }

                if (!runManager.ShouldSave)
                {
                    error = "Run saving is disabled for this session.";
                    return null;
                }

                var saveManager = SaveManager.Instance;
                if (saveManager is not { IsProfileInitialized: true })
                {
                    error = "Save profile is not initialized.";
                    return null;
                }

                if (saveManager.CurrentRunSaveTask is { IsCompleted: false })
                {
                    error = "Skipped disk save while an asynchronous run save is in flight.";
                    return null;
                }

                if (!expectedStartTime.HasValue)
                {
                    error = "Skipped disk save because live run start_time could not be verified.";
                    return null;
                }

                var fileName = netType == NetGameType.Host
                    ? RunSaveManager.multiplayerRunSaveFileName
                    : RunSaveManager.runSaveFileName;
                var profileScopedPath = saveManager.GetProfileScopedPath(
                    Path.Combine(UserDataPathProvider.SavesDir, fileName));
                var osPath = ResolveOsPath(profileScopedPath);
                if (string.IsNullOrWhiteSpace(osPath) || !File.Exists(osPath))
                {
                    error = "Run save file does not exist on disk.";
                    return null;
                }

                var fileInfo = new FileInfo(osPath);
                if (fileInfo.Length is <= 0 or > MaxSaveArtifactBytes)
                {
                    error = $"Disk save size ({fileInfo.Length} bytes) is outside the allowed range.";
                    return null;
                }

                var bytes = File.ReadAllBytes(osPath);
                if (!TryReadStartTime(bytes, out var diskStartTime))
                {
                    error = "Could not parse start_time from disk run save.";
                    return null;
                }

                if (diskStartTime != expectedStartTime.Value)
                {
                    error = "Disk run save start_time does not match the active run.";
                    return null;
                }

                return new(DiskSaveEntryName, bytes, diskStartTime);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                error = ex.Message;
                RitsuLibFramework.Logger.Warn(
                    $"[State divergence diagnostics] Failed to capture disk run save: {ex.Message}");
                return null;
            }
        }

        private static string ResolveOsPath(string path)
        {
            if (path.StartsWith("user://", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("res://", StringComparison.OrdinalIgnoreCase))
                return ProjectSettings.GlobalizePath(path);

            return path;
        }

        private static bool TryReadStartTime(byte[] utf8JsonBytes, out long startTime)
        {
            startTime = 0;
            using var document = JsonDocument.Parse(utf8JsonBytes);
            return document.RootElement.ValueKind == JsonValueKind.Object &&
                   document.RootElement.TryGetProperty("start_time", out var property) &&
                   property.TryGetInt64(out startTime);
        }
    }
}

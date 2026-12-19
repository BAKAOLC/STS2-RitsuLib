using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Godot;
using STS2RitsuLib.Networking.Checksums;
using STS2RitsuLib.Utils.Persistence;

namespace STS2RitsuLib.Networking.StateDivergence
{
    internal static class StateDivergenceLogBundleWriter
    {
        private const int BundlesToKeep = 5;
        private const string BundlePrefix = "ritsulib_state_divergence_";
        private const int DefaultMaxSubmissionBundleBytes = 2_500_000;
        private const string LocalLogsEntryName = "local-debug-log.records.json";
        internal const string LocalCombatContextEntryName = "local-combat-context.json";
        internal const string LocalCustomChecksumsEntryName = "local-custom-checksums.json";
        internal const string LocalPreviousStateEntryName = "local-previous-state.txt";
        private const string MetadataEntryName = "metadata.json";
        internal const string RemoteCombatContextEntryName = "remote-combat-context.json";
        internal const string RemoteCustomChecksumsEntryName = "remote-custom-checksums.json";
        private const string RemoteLogsEntryName = "remote-debug-log.records.json";
        private const string ReportEntryName = "state-divergence-report.txt";
        private static readonly Lock BundleWriteLock = new();
        private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);

        private static readonly string[] RequiredBundleEntries =
        [
            ReportEntryName,
            MetadataEntryName,
            LocalLogsEntryName,
        ];

        private static readonly HashSet<string> OptionalBundleEntries = new(StringComparer.Ordinal)
        {
            RemoteLogsEntryName,
            LocalCombatContextEntryName,
            RemoteCombatContextEntryName,
            LocalCustomChecksumsEntryName,
            RemoteCustomChecksumsEntryName,
            LocalPreviousStateEntryName,
            StateDivergenceRunSaveCapture.LiveSaveEntryName,
            StateDivergenceRunSaveCapture.RoomStartSaveEntryName,
            StateDivergenceRunSaveCapture.DiskSaveEntryName,
        };

        private static readonly string[] SaveTrimOrder =
        [
            StateDivergenceRunSaveCapture.DiskSaveEntryName,
            StateDivergenceRunSaveCapture.RoomStartSaveEntryName,
            StateDivergenceRunSaveCapture.LiveSaveEntryName,
            LocalPreviousStateEntryName,
            RemoteCombatContextEntryName,
            LocalCombatContextEntryName,
            RemoteCustomChecksumsEntryName,
            LocalCustomChecksumsEntryName,
        ];

        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
        {
            WriteIndented = true,
        };

        public static bool TryWrite(
            StateDivergenceDiagnosticReport report,
            StateDivergenceRecentLogSnapshot? localLogs,
            StateDivergenceRecentLogSnapshot? remoteLogs,
            string trigger,
            out string? zipPath,
            out string? zipFileName,
            out string? errorMessage,
            StateDivergenceRunSaveCaptureResult? runSaves = null,
            StateDivergenceOperationalContext? localContext = null,
            StateDivergenceOperationalContext? remoteContext = null,
            NetChecksumDiagnosticSnapshot? localCustomChecksums = null,
            NetChecksumDiagnosticSnapshot? remoteCustomChecksums = null)
        {
            zipPath = null;
            zipFileName = null;
            errorMessage = null;
            lock (BundleWriteLock)
            {
                string? stagingDir = null;
                try
                {
                    var logsDir = ResolveLogsDirectory();
                    Directory.CreateDirectory(logsDir);

                    var runId = DateTime.Now.ToString("yyyyMMdd_HHmmss_fffffff");
                    var baseName =
                        $"{BundlePrefix}{runId}_checksum_{report.LocalChecksum.Id}_{report.LocalChecksum.Checksum:x8}_{Guid.NewGuid():N}";
                    stagingDir = RitsuLibDataPaths.CreateTemporaryDirectory("state-divergence");
                    var payloadDir = Path.Combine(stagingDir, "payload");
                    Directory.CreateDirectory(payloadDir);

                    File.WriteAllText(
                        Path.Combine(payloadDir, ReportEntryName),
                        StateDivergenceDiagnosticsPanel.BuildExportReport(report),
                        Utf8NoBom);
                    WriteJson(Path.Combine(payloadDir, MetadataEntryName),
                        BuildMetadata(report, localLogs, remoteLogs, runSaves, localContext, remoteContext,
                            localCustomChecksums, remoteCustomChecksums, trigger));
                    WriteJson(Path.Combine(payloadDir, LocalLogsEntryName), localLogs?.Records ?? []);
                    if (remoteLogs != null)
                        WriteJson(Path.Combine(payloadDir, RemoteLogsEntryName), remoteLogs.Records);
                    if (localContext != null)
                        WriteJson(Path.Combine(payloadDir, LocalCombatContextEntryName), localContext);
                    if (remoteContext != null)
                        WriteJson(Path.Combine(payloadDir, RemoteCombatContextEntryName), remoteContext);
                    if (localCustomChecksums != null)
                        WriteJson(Path.Combine(payloadDir, LocalCustomChecksumsEntryName), localCustomChecksums);
                    if (remoteCustomChecksums != null)
                        WriteJson(Path.Combine(payloadDir, RemoteCustomChecksumsEntryName), remoteCustomChecksums);
                    if (!string.IsNullOrWhiteSpace(localContext?.PreviousStateDump))
                        File.WriteAllText(
                            Path.Combine(payloadDir, LocalPreviousStateEntryName),
                            localContext.PreviousStateDump,
                            Utf8NoBom);
                    WriteRunSaveArtifact(payloadDir, runSaves?.LiveSave);
                    WriteRunSaveArtifact(payloadDir, runSaves?.RoomStartSave);
                    WriteRunSaveArtifact(payloadDir, runSaves?.DiskSave);

                    var stagedZipPath = Path.Combine(stagingDir, baseName + ".zip");
                    ZipFile.CreateFromDirectory(payloadDir, stagedZipPath, CompressionLevel.Optimal, false);
                    ValidateBundle(stagedZipPath, remoteLogs != null);

                    var publishedZipPath = Path.Combine(logsDir, Path.GetFileName(stagedZipPath));
                    PublishBundle(stagedZipPath, publishedZipPath);
                    zipPath = publishedZipPath;
                    zipFileName = Path.GetFileName(publishedZipPath);
                    PruneOldBundles(logsDir, publishedZipPath);
                    return true;
                }
                catch (Exception ex)
                {
                    errorMessage = ex.Message;
                    return false;
                }
                finally
                {
                    if (!string.IsNullOrWhiteSpace(stagingDir) && Directory.Exists(stagingDir))
                        try
                        {
                            Directory.Delete(stagingDir, true);
                        }
                        catch
                        {
                            // ignored
                        }
                }
            }
        }

        internal static bool IsPublishedBundlePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return false;

            try
            {
                var fullPath = Path.GetFullPath(path);
                var directory = Path.GetDirectoryName(fullPath);
                var fileName = Path.GetFileName(fullPath);
                var comparison = OperatingSystem.IsWindows()
                    ? StringComparison.OrdinalIgnoreCase
                    : StringComparison.Ordinal;
                return string.Equals(directory, Path.GetFullPath(ResolveLogsDirectory()), comparison) &&
                       fileName.StartsWith(BundlePrefix, StringComparison.Ordinal) &&
                       fileName.EndsWith(".zip", StringComparison.Ordinal);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return false;
            }
        }

        internal static byte[] BuildSanitizedSubmissionBundle(string sourcePath)
        {
            return BuildSanitizedSubmissionBundle(sourcePath, new());
        }

        internal static byte[] BuildSanitizedSubmissionBundle(
            string sourcePath,
            StateDivergenceAnonymizationSession session,
            int maxBundleBytes = DefaultMaxSubmissionBundleBytes)
        {
            ArgumentNullException.ThrowIfNull(session);
            lock (BundleWriteLock)
            {
                return BuildSanitizedSubmissionBundleCore(sourcePath, session, maxBundleBytes);
            }
        }

        private static byte[] BuildSanitizedSubmissionBundleCore(
            string sourcePath,
            StateDivergenceAnonymizationSession session,
            int maxBundleBytes)
        {
            using var sourceArchive = ZipFile.OpenRead(sourcePath);
            ValidateBundleEntries(sourceArchive, null);

            var sanitizedEntries = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            var entryOrder = new List<string>(sourceArchive.Entries.Count);
            foreach (var sourceEntry in sourceArchive.Entries)
            {
                using var source = sourceEntry.Open();
                var isSaveFile = sourceEntry.FullName.EndsWith(".save", StringComparison.Ordinal);
                var sanitizedBytes = isSaveFile || sourceEntry.FullName.EndsWith(".json", StringComparison.Ordinal)
                    ? StateDivergenceSanitizer.SanitizeJsonBytes(source, session, isSaveFile)
                    : StateDivergenceSanitizer.SanitizeTextBytes(source, session);
                sanitizedEntries[sourceEntry.FullName] = sanitizedBytes;
                entryOrder.Add(sourceEntry.FullName);
            }

            var zipBytes = PackageSubmissionEntries(entryOrder, sanitizedEntries);
            if (zipBytes.Length <= maxBundleBytes)
                return zipBytes;

            foreach (var trimEntry in SaveTrimOrder)
            {
                if (!sanitizedEntries.Remove(trimEntry))
                    continue;

                RitsuLibFramework.Logger.Info(
                    $"[State divergence diagnostics] Omitting '{trimEntry}' from telemetry submission to stay within the {maxBundleBytes}-byte bundle budget.");
                zipBytes = PackageSubmissionEntries(entryOrder, sanitizedEntries);
                if (zipBytes.Length <= maxBundleBytes)
                    return zipBytes;
            }

            throw new InvalidOperationException(
                $"Sanitized state divergence bundle ({zipBytes.Length} bytes) exceeds the {maxBundleBytes}-byte submission budget.");
        }

        private static byte[] PackageSubmissionEntries(
            IReadOnlyList<string> entryOrder,
            IReadOnlyDictionary<string, byte[]> entries)
        {
            using var output = new MemoryStream();
            using (var submissionArchive = new ZipArchive(output, ZipArchiveMode.Create, true))
            {
                foreach (var entryName in entryOrder)
                {
                    if (!entries.TryGetValue(entryName, out var bytes))
                        continue;

                    var submissionEntry = submissionArchive.CreateEntry(
                        entryName,
                        CompressionLevel.Optimal);
                    using var destination = submissionEntry.Open();
                    destination.Write(bytes, 0, bytes.Length);
                }
            }

            return output.ToArray();
        }

        private static object BuildMetadata(
            StateDivergenceDiagnosticReport report,
            StateDivergenceRecentLogSnapshot? localLogs,
            StateDivergenceRecentLogSnapshot? remoteLogs,
            StateDivergenceRunSaveCaptureResult? runSaves,
            StateDivergenceOperationalContext? localContext,
            StateDivergenceOperationalContext? remoteContext,
            NetChecksumDiagnosticSnapshot? localCustomChecksums,
            NetChecksumDiagnosticSnapshot? remoteCustomChecksums,
            string trigger)
        {
            return new
            {
                generatedAtUtc = DateTimeOffset.UtcNow,
                trigger,
                ritsuLibVersion = Const.Version,
                report.Role,
                report.RemotePeerId,
                localChecksum = report.LocalChecksum,
                remoteChecksum = report.RemoteChecksum,
                localLogs = Summarize(localLogs),
                remoteLogs = Summarize(remoteLogs),
                runSaves = SummarizeRunSaves(runSaves),
                localCombatContext = SummarizeOperationalContext(localContext),
                remoteCombatContext = SummarizeOperationalContext(remoteContext),
                localCustomChecksums = SummarizeCustomChecksums(localCustomChecksums),
                remoteCustomChecksums = SummarizeCustomChecksums(remoteCustomChecksums),
            };
        }

        private static object SummarizeCustomChecksums(NetChecksumDiagnosticSnapshot? snapshot)
        {
            if (snapshot == null)
                return new
                {
                    available = false,
                };

            return new
            {
                available = true,
                protocolVersion = snapshot.ProtocolVersion,
                vanillaChecksum = snapshot.VanillaChecksum,
                foldedChecksum = snapshot.FoldedChecksum,
                manifestDigest = $"0x{snapshot.ManifestDigest:x16}",
                combinedDigest = $"0x{snapshot.CombinedDigest:x16}",
                contributionCount = snapshot.Contributions.Count,
                failedContributionCount = snapshot.Contributions.Count(static c => c.Failed),
                fieldsTrimmed = snapshot.FieldsTrimmed,
            };
        }

        private static object SummarizeOperationalContext(StateDivergenceOperationalContext? context)
        {
            if (context == null)
                return new
                {
                    available = false,
                };

            return new
            {
                available = true,
                capturedAtUtc = context.CapturedAtUtc,
                actionTypeCount = context.ActionTypes?.Count,
                actionTypesMapHash = context.ActionTypes?.MapHash,
                combatHistoryTotalCount = context.CombatHistory?.TotalEntryCount,
                combatHistoryIncludedCount = context.CombatHistory?.IncludedEntryCount,
                combatReplayRecording = context.CombatReplay?.IsRecording,
                combatReplayEventCount = context.CombatReplay?.TotalEventCount,
                combatReplayIncludedEventCount = context.CombatReplay?.IncludedEventCount,
                trackedChecksumCount = context.ChecksumTracker?.RecentChecksums.Count,
                previousChecksumId = context.ChecksumTracker?.PreviousChecksum?.Id,
                hasPreviousStateDump = context.ChecksumTracker?.HasPreviousStateDump ?? false,
                ritsuDiagnosticIssueCount = context.RitsuDiagnostics?.TotalIssueCount,
                ritsuDiagnosticErrorCount = context.RitsuDiagnostics?.ErrorCount,
            };
        }

        private static object SummarizeRunSaves(StateDivergenceRunSaveCaptureResult? runSaves)
        {
            return new
            {
                live = SummarizeRunSaveArtifact(runSaves?.LiveSave, runSaves?.LiveSaveError),
                roomStart = SummarizeRunSaveArtifact(runSaves?.RoomStartSave, runSaves?.RoomStartSaveError),
                disk = SummarizeRunSaveArtifact(runSaves?.DiskSave, runSaves?.DiskSaveError),
            };
        }

        private static object SummarizeRunSaveArtifact(StateDivergenceRunSaveArtifact? artifact, string? error)
        {
            if (artifact == null)
                return new
                {
                    available = false,
                    error,
                };

            return new
            {
                available = true,
                entryName = artifact.EntryName,
                byteCount = artifact.Utf8JsonBytes.Length,
                startTime = artifact.StartTime,
            };
        }

        private static void WriteRunSaveArtifact(string payloadDir, StateDivergenceRunSaveArtifact? artifact)
        {
            if (artifact == null)
                return;

            File.WriteAllBytes(Path.Combine(payloadDir, artifact.EntryName), artifact.Utf8JsonBytes);
        }

        private static object Summarize(StateDivergenceRecentLogSnapshot? logs)
        {
            if (logs == null)
                return new
                {
                    available = false,
                };

            return new
            {
                available = true,
                logs.CapturedAtUtc,
                logs.TotalRecordCount,
                logs.IncludedRecordCount,
                logs.DroppedOldRecordCount,
            };
        }

        private static void WriteJson(string path, object value)
        {
            File.WriteAllText(path, JsonSerializer.Serialize(value, JsonOptions), Utf8NoBom);
        }

        private static void ValidateBundle(string path, bool expectRemoteLogs)
        {
            using var archive = ZipFile.OpenRead(path);
            ValidateBundleEntries(archive, expectRemoteLogs);

            foreach (var entry in archive.Entries)
            {
                using var entryStream = entry.Open();
                entryStream.CopyTo(Stream.Null);
            }
        }

        private static void ValidateBundleEntries(ZipArchive archive, bool? expectRemoteLogs)
        {
            var entries = archive.Entries.ToDictionary(entry => entry.FullName, StringComparer.Ordinal);
            foreach (var requiredEntry in RequiredBundleEntries)
                if (!entries.ContainsKey(requiredEntry))
                    throw new InvalidDataException(
                        $"The state divergence bundle is missing the required entry '{requiredEntry}'.");

            var hasRemoteLogs = entries.ContainsKey(RemoteLogsEntryName);
            if (expectRemoteLogs.HasValue && hasRemoteLogs != expectRemoteLogs.Value)
                throw new InvalidDataException(expectRemoteLogs.Value
                    ? "The state divergence bundle is missing the remote log entry."
                    : "The state divergence bundle contains an unexpected remote log entry.");

            foreach (var entryName in entries.Keys)
                if (!RequiredBundleEntries.Contains(entryName, StringComparer.Ordinal) &&
                    !OptionalBundleEntries.Contains(entryName))
                    throw new InvalidDataException(
                        $"The state divergence bundle contains an unexpected entry '{entryName}'.");
        }

        private static void PruneOldBundles(string logsDir, string currentZipPath)
        {
            try
            {
                var currentFullPath = Path.GetFullPath(currentZipPath);
                var bundles = Directory.EnumerateFiles(logsDir, BundlePrefix + "*.zip", SearchOption.TopDirectoryOnly)
                    .Select(path => new FileInfo(path))
                    .Where(file => file.Exists)
                    .OrderByDescending(file => file.LastWriteTimeUtc)
                    .ThenByDescending(file => file.Name, StringComparer.OrdinalIgnoreCase)
                    .ToArray();

                foreach (var file in bundles.Skip(BundlesToKeep))
                {
                    if (string.Equals(Path.GetFullPath(file.FullName), currentFullPath,
                            StringComparison.OrdinalIgnoreCase))
                        continue;

                    file.Delete();
                }
            }
            catch (Exception ex)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[State divergence diagnostics] failed to prune old diagnostic bundles: {ex.Message}");
            }
        }

        private static string ResolveLogsDirectory()
        {
            return Path.Combine(ResolveUserDataDirectory(), "logs");
        }

        private static void PublishBundle(string stagedZipPath, string publishedZipPath)
        {
            try
            {
                File.Copy(stagedZipPath, publishedZipPath);
            }
            catch
            {
                if (File.Exists(publishedZipPath))
                    File.Delete(publishedZipPath);
                throw;
            }
        }

        private static string ResolveUserDataDirectory()
        {
            var userDataDir = OS.GetUserDataDir();
            return string.IsNullOrWhiteSpace(userDataDir) ? AppContext.BaseDirectory : userDataDir;
        }
    }
}

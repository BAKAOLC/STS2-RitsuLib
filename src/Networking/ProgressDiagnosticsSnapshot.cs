using MegaCrit.Sts2.Core.Saves;
using STS2RitsuLib.Compat;

namespace STS2RitsuLib.Networking
{
    internal sealed record ProgressDiagnosticsSnapshot(
        int SchemaVersion,
        int NumberOfRuns,
        IReadOnlyList<ProgressEpochEntry> Epochs)
    {
        public static ProgressDiagnosticsSnapshot CreateLocal()
        {
            var progressState = SaveManager.Instance.Progress;
            var progress = progressState.ToSerializable();
            return new(
                progress.SchemaVersion,
                Sts2ProgressStatsCompat.GetTotalNumberOfRuns(progressState),
                [
                    .. progress.Epochs
                        .OrderBy(epoch => epoch.Id, StringComparer.Ordinal)
                        .Select(epoch => new ProgressEpochEntry(epoch.Id, epoch.State.ToString(), epoch.ObtainDate)),
                ]);
        }
    }

    internal sealed record ProgressEpochEntry(string Id, string State, long ObtainDate);
}

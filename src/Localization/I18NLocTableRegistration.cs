using MegaCrit.Sts2.Core.Localization;
using STS2RitsuLib.Utils;

namespace STS2RitsuLib.Localization
{
    internal sealed class I18NLocTableRegistration : IDisposable
    {
        private readonly Lock _snapshotLock = new();
        private LocTable _currentTable;
        private long _currentVersion = -1;
        private int _disposed;

        internal I18NLocTableRegistration(string tableId, I18N i18N)
        {
            TableId = tableId;
            I18N = i18N;
            _currentTable = null!;
            i18N.InternalChanged += Refresh;
            i18N.Disposed += OnSourceDisposed;

            try
            {
                var (initialTable, initialVersion) = I18NLocTable.CreateWithVersion(tableId, i18N);
                TryPublishSnapshot(initialTable, initialVersion);

                ObjectDisposedException.ThrowIf(i18N.IsDisposed, i18N);

                if (i18N.LoadedVersion > Volatile.Read(ref _currentVersion))
                    Refresh();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        internal I18N I18N { get; }

        internal LocTable CurrentTable => Volatile.Read(ref _currentTable);

        private string TableId { get; }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
                return;

            I18N.InternalChanged -= Refresh;
            I18N.Disposed -= OnSourceDisposed;
        }

        private void Refresh()
        {
            if (Volatile.Read(ref _disposed) != 0)
                return;

            I18NLocTable replacement;
            long version;
            try
            {
                (replacement, version) = I18NLocTable.CreateWithVersion(TableId, I18N);
            }
            catch (ObjectDisposedException)
            {
                I18NLocTableBridge.RemoveIfCurrent(TableId, this);
                return;
            }

            TryPublishSnapshot(replacement, version);
        }

        private void TryPublishSnapshot(LocTable candidate, long version)
        {
            lock (_snapshotLock)
            {
                if (Volatile.Read(ref _disposed) != 0 || version < _currentVersion)
                    return;

                _currentVersion = version;
                Volatile.Write(ref _currentTable, candidate);
            }
        }

        private void OnSourceDisposed(I18N _)
        {
            I18NLocTableBridge.RemoveIfCurrent(TableId, this);
        }
    }
}

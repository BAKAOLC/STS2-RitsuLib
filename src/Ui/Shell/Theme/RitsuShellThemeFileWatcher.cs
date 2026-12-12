using Godot;
using Timer = System.Timers.Timer;

namespace STS2RitsuLib.Ui.Shell.Theme
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Coordinates debounced, thread-safe live reloading for on-disk <c>*.theme.json</c> files.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         协调磁盘 <c>*.theme.json</c> 文件的防抖、线程安全实时重载。
    ///     </para>
    /// </summary>
    internal static class RitsuShellThemeFileWatcher
    {
        private const double DebounceMilliseconds = 160d;

        private static readonly Lock Gate = new();
        private static FileSystemWatcher? _watcher;
        private static Timer? _debounceTimer;
        private static int _activeLeaseCount;
        private static int _internalWriteSuppressionCount;
        private static long _watcherSessionId;
        private static long _latestEventGeneration;
        private static long _scheduledFlushGeneration;

        internal static event Action? DiskThemesReloaded;

        internal static IDisposable Acquire()
        {
            lock (Gate)
            {
                _activeLeaseCount++;
                if (_activeLeaseCount == 1)
                    TryStartLocked();
            }

            return new Lease();
        }

        internal static IDisposable SuppressInternalWrites()
        {
            Interlocked.Increment(ref _internalWriteSuppressionCount);
            return new Suppression();
        }

        internal static bool ReloadNowFromUserAction()
        {
            var reloaded = RitsuShellThemeRuntime.TryReloadActiveThemePreservingLastValid(true);
            var scopesReloaded = RitsuShellThemeRuntime.TryReloadAllModuleScopesPreservingLastValid();
            NotifyDiskThemesReloaded();
            return reloaded && scopesReloaded;
        }

        private static void Release()
        {
            lock (Gate)
            {
                if (_activeLeaseCount <= 0)
                    return;

                _activeLeaseCount--;
                if (_activeLeaseCount == 0)
                    StopLocked();
            }
        }

        private static void TryStartLocked()
        {
            if (_watcher != null)
                return;

            if (!RitsuShellThemePaths.TryEnsureShellThemesDirectory(out var themesAbs))
                return;

            var sessionId = ++_watcherSessionId;
            FileSystemWatcher? watcher = null;
            Timer? timer = null;
            try
            {
                timer = new(DebounceMilliseconds)
                {
                    AutoReset = false,
                };
                timer.Elapsed += (_, _) => OnDebounceElapsed(sessionId);

                watcher = new(themesAbs, "*.theme.json")
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
                };
                watcher.Changed += OnFileEvent;
                watcher.Created += OnFileEvent;
                watcher.Deleted += OnFileEvent;
                watcher.Renamed += OnRenamedEvent;
                watcher.EnableRaisingEvents = true;

                _debounceTimer = timer;
                _watcher = watcher;
            }
            catch (Exception ex)
            {
                DisposeWatcherAndTimer(watcher, timer);
                RitsuLibFramework.Logger.Warn(
                    $"[ShellTheme] Live shell-theme watcher is unavailable: {ex}");
            }
        }

        private static void StopLocked()
        {
            _watcherSessionId++;
            var watcher = _watcher;
            var timer = _debounceTimer;
            _watcher = null;
            _debounceTimer = null;
            _scheduledFlushGeneration = 0;
            DisposeWatcherAndTimer(watcher, timer);
        }

        private static void DisposeWatcherAndTimer(FileSystemWatcher? watcher, Timer? timer)
        {
            if (watcher != null)
                try
                {
                    watcher.EnableRaisingEvents = false;
                    watcher.Changed -= OnFileEvent;
                    watcher.Created -= OnFileEvent;
                    watcher.Deleted -= OnFileEvent;
                    watcher.Renamed -= OnRenamedEvent;
                    watcher.Dispose();
                }
                catch (Exception ex)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[ShellTheme] Failed to dispose shell-theme watcher: {ex}");
                }

            if (timer == null)
                return;

            try
            {
                timer.Stop();
                timer.Dispose();
            }
            catch (Exception ex)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[ShellTheme] Failed to dispose shell-theme debounce timer: {ex}");
            }
        }

        private static void OnFileEvent(object sender, FileSystemEventArgs e)
        {
            ScheduleDebouncedReload();
        }

        private static void OnRenamedEvent(object sender, RenamedEventArgs e)
        {
            ScheduleDebouncedReload();
        }

        private static void ScheduleDebouncedReload()
        {
            if (Volatile.Read(ref _internalWriteSuppressionCount) > 0)
                return;

            lock (Gate)
            {
                if (_activeLeaseCount <= 0 || _debounceTimer == null)
                    return;

                _latestEventGeneration++;
                _debounceTimer.Stop();
                _debounceTimer.Start();
            }
        }

        private static void OnDebounceElapsed(long sessionId)
        {
            if (Volatile.Read(ref _internalWriteSuppressionCount) > 0)
                return;

            long generationToFlush;
            lock (Gate)
            {
                if (_activeLeaseCount <= 0 || _watcherSessionId != sessionId)
                    return;

                generationToFlush = _latestEventGeneration;
                if (generationToFlush == _scheduledFlushGeneration)
                    return;

                _scheduledFlushGeneration = generationToFlush;
            }

            try
            {
                Callable.From(() => FlushReloadOnMainThread(sessionId, generationToFlush)).CallDeferred();
            }
            catch (Exception ex)
            {
                lock (Gate)
                {
                    if (_watcherSessionId == sessionId && _scheduledFlushGeneration == generationToFlush)
                        _scheduledFlushGeneration = 0;
                }

                RitsuLibFramework.Logger.Warn(
                    $"[ShellTheme] Could not defer live shell-theme reload: {ex}");
            }
        }

        private static void FlushReloadOnMainThread(long sessionId, long generation)
        {
            lock (Gate)
            {
                if (_activeLeaseCount <= 0 || _watcherSessionId != sessionId || _latestEventGeneration != generation)
                    return;
            }

            if (Volatile.Read(ref _internalWriteSuppressionCount) > 0)
                return;

            RitsuShellThemeRuntime.TryReloadActiveThemePreservingLastValid(true);
            RitsuShellThemeRuntime.TryReloadAllModuleScopesPreservingLastValid();
            NotifyDiskThemesReloaded();
        }

        private static void NotifyDiskThemesReloaded()
        {
            var handlers = DiskThemesReloaded?.GetInvocationList();
            if (handlers == null)
                return;

            foreach (var handler in handlers)
                try
                {
                    ((Action)handler).Invoke();
                }
                catch (Exception ex)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[ShellTheme] DiskThemesReloaded callback failed: {ex}");
                }
        }

        private sealed class Lease : IDisposable
        {
            private int _disposed;

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _disposed, 1) == 0)
                    Release();
            }
        }

        private sealed class Suppression : IDisposable
        {
            private int _disposed;

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _disposed, 1) == 0)
                    Interlocked.Decrement(ref _internalWriteSuppressionCount);
            }
        }
    }
}

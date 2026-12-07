using Godot;

namespace STS2RitsuLib.Ui.Shell.Theme
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Manages leak-free, main-thread deferred live theme updates for a Godot <see cref="Control" />.
    ///         Subscriptions are paired with <see cref="Node.TreeEntered" /> / <see cref="Node.TreeExited" />,
    ///         deduplicated by theme snapshot version, and guarded against disposed, queued-for-deletion,
    ///         detached, or recycled pooled nodes.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为 Godot <see cref="Control" /> 管理无泄漏、主线程延迟调度的实时主题更新。
    ///         订阅与 <see cref="Node.TreeEntered" /> / <see cref="Node.TreeExited" /> 成对绑定，按主题快照代际去重，
    ///         并防护已释放、排队删除、已出树或已被对象池复用的节点。
    ///     </para>
    /// </summary>
    internal sealed class RitsuShellThemeBinding
    {
        private readonly Action<RitsuShellTheme> _applyTheme;
        private readonly Control _control;
        private readonly Func<int>? _generationProvider;
        private int _expectedGeneration;
        private long _lastAppliedVersion = -1;
        private int _refreshQueued;
        private bool _subscribed;

        private RitsuShellThemeBinding(
            Control control,
            Action<RitsuShellTheme> applyTheme,
            Func<int>? generationProvider)
        {
            _control = control;
            _applyTheme = applyTheme;
            _generationProvider = generationProvider;
            _expectedGeneration = generationProvider?.Invoke() ?? 0;
        }

        internal static RitsuShellThemeBinding Attach(
            Control control,
            Action<RitsuShellTheme> applyTheme,
            Func<int>? generationProvider = null,
            bool applyImmediately = false)
        {
            ArgumentNullException.ThrowIfNull(control);
            ArgumentNullException.ThrowIfNull(applyTheme);

            var binding = new RitsuShellThemeBinding(control, applyTheme, generationProvider);
            control.TreeEntered += binding.OnTreeEntered;
            control.TreeExited += binding.OnTreeExited;

            if (control.IsInsideTree())
                binding.Subscribe();

            if (applyImmediately)
                binding.ApplyLatestNow(force: true);

            return binding;
        }

        internal void MarkApplied(RitsuShellTheme theme)
        {
            _lastAppliedVersion = theme.SnapshotVersion;
            if (_generationProvider != null)
                _expectedGeneration = _generationProvider();
        }

        internal void RebindForPool(RitsuShellTheme? alreadyAppliedTheme = null)
        {
            if (_generationProvider != null)
                _expectedGeneration = _generationProvider();

            _lastAppliedVersion = alreadyAppliedTheme?.SnapshotVersion ?? -1;
        }

        internal void ApplyLatestNow(bool force = false)
        {
            if (!IsControlAlive())
                return;

            if (_generationProvider != null && _generationProvider() != _expectedGeneration)
                return;

            var current = RitsuShellTheme.Current;
            if (!force && _lastAppliedVersion == current.SnapshotVersion)
                return;

            _applyTheme(current);
            _lastAppliedVersion = current.SnapshotVersion;
        }

        internal void Detach()
        {
            Unsubscribe();
            if (!GodotObject.IsInstanceValid(_control))
                return;

            _control.TreeEntered -= OnTreeEntered;
            _control.TreeExited -= OnTreeExited;
        }

        private bool IsControlAlive()
        {
            return GodotObject.IsInstanceValid(_control) && !_control.IsQueuedForDeletion();
        }

        private void OnTreeEntered()
        {
            Subscribe();
            if (!IsControlAlive() || !_control.IsInsideTree())
                return;

            var current = RitsuShellTheme.Current;
            if (_lastAppliedVersion != current.SnapshotVersion)
                ApplyLatestNow();
        }

        private void OnTreeExited()
        {
            Unsubscribe();
            Interlocked.Exchange(ref _refreshQueued, 0);
        }

        private void Subscribe()
        {
            if (_subscribed)
                return;

            RitsuShellThemeRuntime.ThemeChanged += OnThemeChanged;
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed)
                return;

            RitsuShellThemeRuntime.ThemeChanged -= OnThemeChanged;
            _subscribed = false;
        }

        private void OnThemeChanged()
        {
            if (Interlocked.Exchange(ref _refreshQueued, 1) != 0)
                return;

            try
            {
                Callable.From(FlushDeferredApply).CallDeferred();
            }
            catch (Exception ex)
            {
                Interlocked.Exchange(ref _refreshQueued, 0);
                RitsuLibFramework.Logger.Warn(
                    $"[ShellTheme] Could not defer theme refresh for '{_control.GetType().Name}': {ex}");
            }
        }

        private void FlushDeferredApply()
        {
            Interlocked.Exchange(ref _refreshQueued, 0);
            if (!IsControlAlive() || !_control.IsInsideTree())
                return;

            ApplyLatestNow();
        }
    }
}

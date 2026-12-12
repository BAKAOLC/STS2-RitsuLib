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
    public sealed class RitsuShellThemeBinding
    {
        private readonly Action<RitsuShellTheme> _applyTheme;
        private readonly Control _control;
        private readonly Func<int>? _generationProvider;
        private readonly RitsuShellThemeScope? _scope;
        private int _expectedGeneration;
        private long _lastAppliedVersion = -1;
        private int _refreshQueued;
        private bool _subscribed;

        private RitsuShellThemeBinding(
            Control control,
            Action<RitsuShellTheme> applyTheme,
            Func<int>? generationProvider,
            RitsuShellThemeScope? scope = null)
        {
            _control = control;
            _applyTheme = applyTheme;
            _generationProvider = generationProvider;
            _scope = scope;
            _expectedGeneration = generationProvider?.Invoke() ?? 0;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Attaches a live theme binding to <paramref name="control" /> tracking the global
        ///         <see cref="RitsuShellThemeRuntime" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将实时主题绑定附加到 <paramref name="control" />，跟踪全局 <see cref="RitsuShellThemeRuntime" />。
        ///     </para>
        /// </summary>
        public static RitsuShellThemeBinding Attach(
            Control control,
            Action<RitsuShellTheme> applyTheme,
            Func<int>? generationProvider = null,
            bool applyImmediately = false)
        {
            ArgumentNullException.ThrowIfNull(control);
            ArgumentNullException.ThrowIfNull(applyTheme);

            return AttachCore(control, applyTheme, generationProvider, scope: null, applyImmediately);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Attaches a live theme binding to <paramref name="control" /> tracking an independent
        ///         <see cref="RitsuShellThemeScope" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         将实时主题绑定附加到 <paramref name="control" />，跟踪独立的 <see cref="RitsuShellThemeScope" />。
        ///     </para>
        /// </summary>
        public static RitsuShellThemeBinding Attach(
            Control control,
            RitsuShellThemeScope scope,
            Action<RitsuShellTheme> applyTheme,
            Func<int>? generationProvider = null,
            bool applyImmediately = false)
        {
            ArgumentNullException.ThrowIfNull(control);
            ArgumentNullException.ThrowIfNull(scope);
            ArgumentNullException.ThrowIfNull(applyTheme);

            return AttachCore(control, applyTheme, generationProvider, scope, applyImmediately);
        }

        private static RitsuShellThemeBinding AttachCore(
            Control control,
            Action<RitsuShellTheme> applyTheme,
            Func<int>? generationProvider,
            RitsuShellThemeScope? scope,
            bool applyImmediately)
        {
            var binding = new RitsuShellThemeBinding(control, applyTheme, generationProvider, scope);
            control.TreeEntered += binding.OnTreeEntered;
            control.TreeExited += binding.OnTreeExited;

            if (control.IsInsideTree())
                binding.Subscribe();

            if (applyImmediately)
                binding.ApplyLatestNow(force: true);

            return binding;
        }

        /// <summary>
        ///     <para xml:lang="en">Records that <paramref name="theme" /> has already been applied to the control.</para>
        ///     <para xml:lang="zh-CN">记录 <paramref name="theme" /> 已经应用到目标控件。</para>
        /// </summary>
        public void MarkApplied(RitsuShellTheme theme)
        {
            ArgumentNullException.ThrowIfNull(theme);
            _lastAppliedVersion = theme.SnapshotVersion;
            if (_generationProvider != null)
                _expectedGeneration = _generationProvider();
        }

        /// <summary>
        ///     <para xml:lang="en">Updates generation tracking when a pooled control is recycled for new data.</para>
        ///     <para xml:lang="zh-CN">当对象池中的控件被复用于新数据时，刷新代际跟踪信息。</para>
        /// </summary>
        public void RebindForPool(RitsuShellTheme? alreadyAppliedTheme = null)
        {
            if (_generationProvider != null)
                _expectedGeneration = _generationProvider();

            _lastAppliedVersion = alreadyAppliedTheme?.SnapshotVersion ?? -1;
        }

        /// <summary>
        ///     <para xml:lang="en">Applies the latest theme snapshot immediately if the control is alive and outdated.</para>
        ///     <para xml:lang="zh-CN">若控件仍存活且主题版本已过期，则立即应用最新主题快照。</para>
        /// </summary>
        public void ApplyLatestNow(bool force = false)
        {
            if (!IsControlAlive())
                return;

            if (_generationProvider != null && _generationProvider() != _expectedGeneration)
                return;

            var current = GetCurrentTheme();
            if (!force && _lastAppliedVersion == current.SnapshotVersion)
                return;

            _applyTheme(current);
            _lastAppliedVersion = current.SnapshotVersion;
        }

        /// <summary>
        ///     <para xml:lang="en">Detaches all tree and theme-change subscriptions from the control.</para>
        ///     <para xml:lang="zh-CN">从控件上解绑所有场景树及主题变更订阅。</para>
        /// </summary>
        public void Detach()
        {
            Unsubscribe();
            if (!GodotObject.IsInstanceValid(_control))
                return;

            _control.TreeEntered -= OnTreeEntered;
            _control.TreeExited -= OnTreeExited;
        }

        private RitsuShellTheme GetCurrentTheme()
        {
            return _scope != null ? _scope.Current : RitsuShellTheme.Current;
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

            var current = GetCurrentTheme();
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

            if (_scope != null)
                _scope.ThemeChanged += OnThemeChanged;
            else
                RitsuShellThemeRuntime.ThemeChanged += OnThemeChanged;
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed)
                return;

            if (_scope != null)
                _scope.ThemeChanged -= OnThemeChanged;
            else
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

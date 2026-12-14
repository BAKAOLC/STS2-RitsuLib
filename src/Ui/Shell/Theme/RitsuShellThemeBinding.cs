using Godot;

namespace STS2RitsuLib.Ui.Shell.Theme
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Manages leak-free, main-thread deferred live theme updates for a Godot <see cref="Control" />.
    ///         Subscriptions are paired with <see cref="Node.TreeEntered" /> and <see cref="Node.TreeExited" />,
    ///         deduplicated by theme snapshot version, and guarded against disposed, queued-for-deletion,
    ///         detached, or recycled pooled nodes.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为 Godot <see cref="Control" /> 管理无泄漏、主线程延迟调度的实时主题更新。
    ///         订阅与 <see cref="Node.TreeEntered" /> 和 <see cref="Node.TreeExited" /> 成对绑定，按主题快照版本去重，
    ///         并防护已释放、待删除、已移出场景树或已被对象池复用的节点。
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
        /// <param name="control">
        ///     <para xml:lang="en">The target control whose scene-tree lifecycle drives theme subscriptions.</para>
        ///     <para xml:lang="zh-CN">目标控件，其场景树生命周期用于驱动主题订阅的挂载与解除。</para>
        /// </param>
        /// <param name="applyTheme">
        ///     <para xml:lang="en">
        ///         The callback invoked on the main thread to apply a new theme snapshot to <paramref name="control" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">在主线程上调用、用于将新主题快照应用到 <paramref name="control" /> 的回调。</para>
        /// </param>
        /// <param name="generationProvider">
        ///     <para xml:lang="en">
        ///         Optional callback returning the current reuse generation for pooled controls; updates are skipped
        ///         when the returned value differs from the captured generation.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选回调，返回对象池控件当前的复用代际；当返回值与记录的代际不一致时将跳过更新。
        ///     </para>
        /// </param>
        /// <param name="applyImmediately">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, forces an immediate theme application before returning; when
        ///         <see langword="false" />, waits for a theme change or tree entry.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时在返回前立即强制应用当前主题；为 <see langword="false" /> 时等待主题变更或进入场景树。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The attached <see cref="RitsuShellThemeBinding" /> instance.</para>
        ///     <para xml:lang="zh-CN">已附加的 <see cref="RitsuShellThemeBinding" /> 实例。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">
        ///         <paramref name="control" /> or <paramref name="applyTheme" /> is <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="control" /> 或 <paramref name="applyTheme" /> 为 <see langword="null" />。
        ///     </para>
        /// </exception>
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
        /// <param name="control">
        ///     <para xml:lang="en">The target control whose scene-tree lifecycle drives theme subscriptions.</para>
        ///     <para xml:lang="zh-CN">目标控件，其场景树生命周期用于驱动主题订阅的挂载与解除。</para>
        /// </param>
        /// <param name="scope">
        ///     <para xml:lang="en">The independent theme scope to observe instead of the global runtime.</para>
        ///     <para xml:lang="zh-CN">要监听的独立主题作用域，用于替代全局主题运行时。</para>
        /// </param>
        /// <param name="applyTheme">
        ///     <para xml:lang="en">
        ///         The callback invoked on the main thread to apply a new theme snapshot to <paramref name="control" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">在主线程上调用、用于将新主题快照应用到 <paramref name="control" /> 的回调。</para>
        /// </param>
        /// <param name="generationProvider">
        ///     <para xml:lang="en">
        ///         Optional callback returning the current reuse generation for pooled controls; updates are skipped
        ///         when the returned value differs from the captured generation.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选回调，返回对象池控件当前的复用代际；当返回值与记录的代际不一致时将跳过更新。
        ///     </para>
        /// </param>
        /// <param name="applyImmediately">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, forces an immediate theme application before returning; when
        ///         <see langword="false" />, waits for a theme change or tree entry.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时在返回前立即强制应用当前主题；为 <see langword="false" /> 时等待主题变更或进入场景树。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The attached <see cref="RitsuShellThemeBinding" /> instance.</para>
        ///     <para xml:lang="zh-CN">已附加的 <see cref="RitsuShellThemeBinding" /> 实例。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">
        ///         <paramref name="control" />, <paramref name="scope" />, or <paramref name="applyTheme" /> is
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="control" />、<paramref name="scope" /> 或 <paramref name="applyTheme" /> 为
        ///         <see langword="null" />。
        ///     </para>
        /// </exception>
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
        ///     <para xml:lang="en">
        ///         Records that <paramref name="theme" /> has already been applied to the control so redundant
        ///         updates for the same snapshot version are skipped.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         记录 <paramref name="theme" /> 已应用到目标控件，从而跳过同一快照版本的重复更新。
        ///     </para>
        /// </summary>
        /// <param name="theme">
        ///     <para xml:lang="en">The theme snapshot that was applied to the control.</para>
        ///     <para xml:lang="zh-CN">已应用到该控件的主题快照。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="theme" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="theme" /> 为 <see langword="null" />。</para>
        /// </exception>
        public void MarkApplied(RitsuShellTheme theme)
        {
            ArgumentNullException.ThrowIfNull(theme);
            _lastAppliedVersion = theme.SnapshotVersion;
            if (_generationProvider != null)
                _expectedGeneration = _generationProvider();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Refreshes pool generation tracking and snapshot version state when a pooled control is recycled
        ///         for new data.
        ///     </para>
        ///     <para xml:lang="zh-CN">当对象池中的控件被复用于新数据时，刷新代际跟踪与快照版本状态。</para>
        /// </summary>
        /// <param name="alreadyAppliedTheme">
        ///     <para xml:lang="en">
        ///         Optional theme snapshot already applied during rebinding; pass <see langword="null" /> to
        ///         require applying the current snapshot on the next refresh.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         重新绑定时已应用的主题快照（可选）；传入 <see langword="null" /> 表示下次刷新时必须重新应用当前快照。
        ///     </para>
        /// </param>
        public void RebindForPool(RitsuShellTheme? alreadyAppliedTheme = null)
        {
            if (_generationProvider != null)
                _expectedGeneration = _generationProvider();

            _lastAppliedVersion = alreadyAppliedTheme?.SnapshotVersion ?? -1;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Applies the latest theme snapshot immediately if the control is still alive and matches its
        ///         expected pool generation.
        ///     </para>
        ///     <para xml:lang="zh-CN">若控件仍存活且匹配预期的对象池代际，则立即应用最新主题快照。</para>
        /// </summary>
        /// <param name="force">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, reapplies the current snapshot even if its version was already
        ///         applied; when <see langword="false" />, skips unchanged snapshot versions.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时即使当前快照版本已应用也会强制重新应用；为 <see langword="false" />
        ///         时跳过未变化的快照版本。
        ///     </para>
        /// </param>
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
        ///     <para xml:lang="en">Detaches all scene-tree and theme-change subscriptions from the control.</para>
        ///     <para xml:lang="zh-CN">解除控件上的全部场景树及主题变更订阅。</para>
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

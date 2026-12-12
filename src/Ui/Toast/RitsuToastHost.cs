using Godot;
using STS2RitsuLib.Ui.Shell;

namespace STS2RitsuLib.Ui.Toast
{
    internal sealed partial class RitsuToastHost : CanvasLayer
    {
        private readonly List<VisibleToast> _closing = [];
        private readonly Stack<RitsuToastEntry> _entryPool = [];
        private readonly Queue<PendingToast> _pending = [];
        private readonly List<VisibleToast> _pendingEnter = [];
        private readonly List<VisibleToast> _prewarming = [];
        private readonly List<VisibleToast> _visible = [];
        private bool _hasDeferredReflowQueued;
        private bool _hasPendingEnterDispatchQueued;
        private bool _hasPrewarmCommitQueued;
        private int _hoveringCount;
        private Control? _root;
        private RitsuToastSettings _settings = RitsuToastSettings.Default;
        private Viewport? _subscribedViewport;
        private Action? _viewportSizeChangedHandler;
        private Control? _warmupRoot;

        public RitsuToastHost()
        {
            Layer = RitsuUiLayer.Toast;
            Name = "RitsuToastHost";
            ProcessMode = ProcessModeEnum.Always;
        }

        public override void _Ready()
        {
            _root = new()
            {
                Name = "Root",
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            AddChild(_root);
            _warmupRoot = new()
            {
                Name = "WarmupRoot",
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Position = new(-100000f, -100000f),
                Modulate = new(1f, 1f, 1f, 0f),
            };
            AddChild(_warmupRoot);
            var viewport = GetViewport();
            if (viewport != null)
            {
                _subscribedViewport = viewport;
                _viewportSizeChangedHandler = () =>
                {
                    Reflow(false);
                    QueueDeferredReflow();
                };
                viewport.SizeChanged += _viewportSizeChangedHandler;
            }

            Visible = _settings.Enabled;
            RitsuShellTooltipTheme.ApplyToTreeRoot(_root);
            SetProcess(false);
            TryDequeue();
            QueueDeferredReflow();
        }

        public override void _ExitTree()
        {
            if (_subscribedViewport != null &&
                IsInstanceValid(_subscribedViewport) &&
                _viewportSizeChangedHandler != null)
                _subscribedViewport.SizeChanged -= _viewportSizeChangedHandler;

            _subscribedViewport = null;
            _viewportSizeChangedHandler = null;
        }

        public override void _Process(double delta)
        {
            if (_visible.Count == 0 && _closing.Count == 0)
            {
                SetProcess(false);
                return;
            }

            StepAnimations(delta);
            if (_hoveringCount > 0)
                return;

            for (var i = _visible.Count - 1; i >= 0; i--)
            {
                var item = _visible[i];
                if (!IsInstanceValid(item.Entry))
                {
                    FinalizeClose(item);
                    continue;
                }

                if (item.IsClosing || item.Entering || item.Request.IsPersistent || item.TotalSeconds <= 0d)
                    continue;
                item.RemainingSeconds -= delta;
                if (item.RemainingSeconds > 0d)
                {
                    UpdateProgress(item);
                    continue;
                }

                item.RemainingSeconds = 0d;
                UpdateProgress(item);
                RequestClose(item, false);
            }
        }

        public void ApplySettings(RitsuToastSettings settings)
        {
            _settings = settings;
            Visible = settings.Enabled;
            if (!settings.Enabled)
            {
                for (var i = _visible.Count - 1; i >= 0; i--)
                    RequestClose(_visible[i], true);
                for (var i = _closing.Count - 1; i >= 0; i--)
                    FinalizeClose(_closing[i]);
                for (var i = _prewarming.Count - 1; i >= 0; i--)
                    RecyclePrewarming(_prewarming[i]);
                _prewarming.Clear();
                _pendingEnter.Clear();
                _pending.Clear();
                _hoveringCount = 0;
                SyncProcessState();
                return;
            }

            Reflow(false);
            TryDequeue();
        }

        public void Enqueue(Guid id, RitsuToastRequest request)
        {
            if (!_settings.Enabled)
                return;
            if (_root == null || GetOccupiedSlotsCount() >= Math.Max(1, _settings.QueuePolicy.MaxVisible))
            {
                _pending.Enqueue(new(id, request));
                return;
            }

            ShowNow(id, request);
        }

        public bool IsAlive(Guid id)
        {
            return _pending.Any(item => item.Id == id)
                   || _prewarming.Any(item => item.Id == id && !item.IsClosing)
                   || _visible.Any(item => item.Id == id && !item.IsClosing);
        }

        public bool Close(Guid id, bool immediate)
        {
            if (RemovePending(id))
                return true;

            var item = FindLiveToast(id);
            if (item == null)
            {
                var closing = _closing.FirstOrDefault(toast => toast.Id == id);
                if (closing == null)
                    return false;
                if (immediate)
                    FinalizeClose(closing);
                return true;
            }

            RequestClose(item, immediate || !item.HasEntered);
            return true;
        }

        public int CloseAll(bool immediate)
        {
            var closed = _pending.Count;
            _pending.Clear();

            var active = _prewarming
                .Concat(_visible)
                .Where(item => !item.IsClosing)
                .Distinct()
                .ToList();
            closed += active.Count + _closing.Count;
            foreach (var item in active)
                RequestClose(item, immediate || !item.HasEntered);

            if (!immediate)
                return closed;

            foreach (var item in _closing.ToList())
                FinalizeClose(item);

            return closed;
        }

        public bool Update(Guid id, RitsuToastRequest request, bool resetDuration)
        {
            return Update(id, _ => request, resetDuration);
        }

        public bool Update(Guid id, Func<RitsuToastRequest, RitsuToastRequest> update, bool resetDuration)
        {
            var pending = FindPending(id);
            if (pending != null)
            {
                pending.Request = update(pending.Request);
                return true;
            }

            var item = FindLiveToast(id);
            if (item == null)
                return false;

            ApplyRequestUpdate(item, update(item.Request), resetDuration);
            return true;
        }

        public bool ResetDuration(Guid id, double? durationSeconds)
        {
            var pending = FindPending(id);
            if (pending != null)
            {
                if (durationSeconds.HasValue)
                    pending.Request = pending.Request.WithDuration(durationSeconds);
                return true;
            }

            var item = FindLiveToast(id);
            if (item == null)
                return false;

            ApplyRequestUpdate(
                item,
                durationSeconds.HasValue
                    ? item.Request.WithDuration(durationSeconds)
                    : item.Request,
                true);
            return true;
        }

        public void RefreshTheme()
        {
            if (_root != null && IsInstanceValid(_root))
                RitsuShellTooltipTheme.ApplyToTreeRoot(_root);
            foreach (var toast in _prewarming.Concat(_visible).Distinct())
            {
                if (!IsInstanceValid(toast.Entry))
                    continue;

                var style = toast.Request.StyleOverride ?? RitsuToastThemeResolver.Resolve(toast.Request.Level);
                toast.Style = style;
                toast.Entry.ApplyStyle(style);
                toast.HasMeasuredSize = false;
                UpdateProgress(toast);
            }

            Reflow(false);
        }

        private PendingToast? FindPending(Guid id)
        {
            return _pending.FirstOrDefault(item => item.Id == id);
        }

        private VisibleToast? FindLiveToast(Guid id)
        {
            return _prewarming.FirstOrDefault(item => item.Id == id && !item.IsClosing)
                   ?? _visible.FirstOrDefault(item => item.Id == id && !item.IsClosing);
        }

        private bool RemovePending(Guid id)
        {
            var removed = false;
            var count = _pending.Count;
            for (var i = 0; i < count; i++)
            {
                var pending = _pending.Dequeue();
                if (pending.Id == id)
                {
                    removed = true;
                    continue;
                }

                _pending.Enqueue(pending);
            }

            return removed;
        }

        private void ApplyRequestUpdate(VisibleToast item, RitsuToastRequest request, bool resetDuration)
        {
            var previous = item.Request;
            var wasProgressVisible = ShouldShowProgress(previous, item.TotalSeconds);
            var nextTotalSeconds = resetDuration ? ResolveDuration(request) : item.TotalSeconds;
            var isProgressVisible = ShouldShowProgress(request, nextTotalSeconds);
            var layoutOrStyleChanged =
                !string.Equals(previous.Title, request.Title, StringComparison.Ordinal) ||
                !string.Equals(previous.Body, request.Body, StringComparison.Ordinal) ||
                !ReferenceEquals(previous.Image, request.Image) ||
                previous.Level != request.Level ||
                !Equals(previous.StyleOverride, request.StyleOverride) ||
                previous.OnClick != null != (request.OnClick != null) ||
                RitsuToastEntry.ShouldShowCloseButton(previous) != RitsuToastEntry.ShouldShowCloseButton(request) ||
                wasProgressVisible != isProgressVisible;

            item.Request = request;
            if (resetDuration)
            {
                item.TotalSeconds = nextTotalSeconds;
                item.RemainingSeconds = nextTotalSeconds;
            }

            if (!layoutOrStyleChanged)
            {
                item.Entry.UpdateMetadataOnly(request);
                UpdateProgress(item);
                SyncProcessState();
                return;
            }

            item.Style = request.StyleOverride ?? RitsuToastThemeResolver.Resolve(request.Level);
            item.Entry.UpdateRequest(request, item.Style);
            item.HasMeasuredSize = false;
            UpdateProgress(item);

            Reflow(false);
            QueueDeferredReflow();
            SyncProcessState();
        }

        private double ResolveDuration(RitsuToastRequest request)
        {
            var fallback = double.IsFinite(_settings.DurationSeconds)
                ? Math.Max(0d, _settings.DurationSeconds)
                : RitsuToastSettings.DefaultDurationSeconds;
            if (!request.DurationSeconds.HasValue)
                return fallback;

            var duration = request.DurationSeconds.Value;
            return double.IsFinite(duration) ? Math.Max(0d, duration) : fallback;
        }

        private static bool ShouldShowProgress(RitsuToastRequest request, double totalSeconds)
        {
            return request.ProgressFraction.HasValue || (!request.IsPersistent && totalSeconds > 0d);
        }

        private static void UpdateProgress(VisibleToast item)
        {
            if (item.Request.ProgressFraction is { } explicitProgress)
            {
                item.Entry.SetProgress(true, explicitProgress);
                return;
            }

            var show = ShouldShowProgress(item.Request, item.TotalSeconds);
            var fraction = show ? (float)(item.RemainingSeconds / item.TotalSeconds) : 1f;
            item.Entry.SetProgress(show, fraction);
        }

        private void ShowNow(Guid id, RitsuToastRequest request)
        {
            if (_root == null || _warmupRoot == null)
                return;

            var style = request.StyleOverride ?? RitsuToastThemeResolver.Resolve(request.Level);
            var entry = AcquireEntry();
            entry.Configure(request, style);
            entry.Clicked += OnEntryClicked;
            entry.CloseRequested += OnEntryCloseRequested;
            entry.HoverStateChanged += OnEntryHoverStateChanged;
            _warmupRoot.AddChild(entry);
            var duration = ResolveDuration(request);
            var visibleToast = new VisibleToast(id, entry, request, style, duration, duration);
            UpdateProgress(visibleToast);
            _prewarming.Add(visibleToast);
            QueuePrewarmCommit();
        }

        private void RequestClose(VisibleToast item, bool immediate)
        {
            if (item.IsClosing)
                return;

            item.IsClosing = true;
            item.Entry.Clicked -= OnEntryClicked;
            item.Entry.CloseRequested -= OnEntryCloseRequested;
            item.Entry.HoverStateChanged -= OnEntryHoverStateChanged;
            _prewarming.Remove(item);
            _pendingEnter.Remove(item);
            var removedFromVisible = _visible.Remove(item);
            if (!_closing.Contains(item))
                _closing.Add(item);
            if (item.IsHovering)
            {
                item.IsHovering = false;
                ReconcileHoverPausedState();
            }

            if (immediate)
            {
                item.Exiting = false;
                item.ExitCompleted = true;
                FinalizeClose(item);
                return;
            }

            var axis = ResolveAnchorAxis();
            var preset = item.Request.AnimationOverride ?? _settings.AnimationPreset;
            item.Exiting = true;
            item.ExitCompleted = false;
            item.ExitElapsed = 0f;
            item.ExitDuration = Math.Max(0.01f, item.Style.ExitDuration);
            item.ExitPreset = preset;
            item.ExitAxis = axis;
            item.ExitSlideDistance = item.Style.ExitSlideDistance;
            item.ExitFromPosition = item.Entry.Position;
            item.ExitFromScale = item.Entry.Scale;
            item.ExitFromAlpha = item.Entry.Modulate.A;
            if (removedFromVisible)
            {
                TryDequeue();
                Reflow(false);
            }

            SyncProcessState();
        }

        private void FinalizeClose(VisibleToast item)
        {
            _closing.Remove(item);
            _prewarming.Remove(item);
            _pendingEnter.Remove(item);
            _visible.Remove(item);
            if (item.IsHovering)
            {
                item.IsHovering = false;
                ReconcileHoverPausedState();
            }

            if (IsInstanceValid(item.Entry))
            {
                item.Entry.ResetForPool();
                item.Entry.GetParent()?.RemoveChild(item.Entry);
                _entryPool.Push(item.Entry);
            }

            TryDequeue(true);
            Reflow(false);
            SyncProcessState();
        }

        private void TryDequeue(bool commitImmediately = false)
        {
            var enqueuedAny = false;
            while (_settings.Enabled &&
                   _pending.Count > 0 &&
                   GetOccupiedSlotsCount() < Math.Max(1, _settings.QueuePolicy.MaxVisible))
            {
                var pending = _pending.Dequeue();
                ShowNow(pending.Id, pending.Request);
                enqueuedAny = true;
            }

            if (!commitImmediately || !enqueuedAny)
                return;
            CommitPrewarmedEntries(true);
        }

        private void OnEntryClicked(RitsuToastEntry entry)
        {
            var item = _visible.FirstOrDefault(x => x.Entry == entry);
            if (item == null || item.IsClosing)
                return;

            if (item.Request.DismissOnClick)
                RequestClose(item, false);
            var callback = item.Request.OnClick;

            try
            {
                callback?.Invoke();
            }
            catch (Exception ex)
            {
                RitsuLibFramework.Logger.Warn($"[Toast] Click callback failed: {ex}");
            }
        }

        private void OnEntryCloseRequested(RitsuToastEntry entry)
        {
            var item = _visible.FirstOrDefault(x => x.Entry == entry);
            if (item == null || item.IsClosing)
                return;
            RequestClose(item, false);
        }

        private void OnEntryHoverStateChanged(RitsuToastEntry entry, bool hovering)
        {
            var item = _visible.FirstOrDefault(x => x.Entry == entry);
            if (item == null || item.IsClosing || item.IsHovering == hovering)
                return;
            item.IsHovering = hovering;
            ReconcileHoverPausedState();
        }

        private void ReconcileHoverPausedState()
        {
            var count = _visible.Count(static item =>
                item is { IsClosing: false, IsHovering: true } && IsInstanceValid(item.Entry));
            _hoveringCount = count;
            var paused = count > 0;
            foreach (var item in _visible)
                if (!item.IsClosing && IsInstanceValid(item.Entry))
                    item.Entry.SetHoverPaused(paused);
        }

        private void SyncProcessState()
        {
            SetProcess(_visible.Count > 0 || _closing.Count > 0);
        }

        private void Reflow(bool immediate)
        {
            if (_root == null || _visible.Count == 0)
                return;

            var viewportSize = ResolveViewportSize();
            var gap = Math.Max(0f, _settings.QueuePolicy.Gap);
            var placement = _settings.Placement;
            var stackModel = ResolveStackModel(placement, viewportSize);
            var measured = new List<Vector2>(_visible.Count);
            var margin = 0f;
            var imageOnRight = stackModel.Horizontal == ToastHorizontalAnchor.Left;
            foreach (var item in _visible)
            {
                item.Entry.SetImageOnRight(imageOnRight);
                var size = item is { HasEntered: false, HasMeasuredSize: true }
                    ? item.MeasuredSize
                    : MeasureItem(item, viewportSize.X);
                item.MeasuredSize = size;
                item.HasMeasuredSize = true;
                item.Entry.ApplyMeasuredSize(size);
                measured.Add(size);
                margin = Math.Max(margin, item.Style.ScreenMargin);
            }

            var slotYs = BuildSlotYPositions(measured, gap, stackModel.HeadY, stackModel.Direction,
                stackModel.CenterVertically);
            var shiftY = ResolveVerticalBlockShift(slotYs, measured, viewportSize.Y, margin, stackModel.Direction);

            for (var i = 0; i < _visible.Count; i++)
            {
                var item = _visible[i];
                var size = measured[i];
                var x = ResolveAnchoredX(stackModel.Horizontal, size.X, viewportSize.X, placement.Offset.X);
                x = ClampX(x, size.X, viewportSize.X, item.Style.ScreenMargin);
                var y = slotYs[i] + shiftY;
                var target = new Vector2(x, y);
                item.TargetPosition = target;
                if (item.HasEntered)
                    BeginMoveAnimation(item, target, immediate);
                else
                    item.Entry.SetPositionImmediate(target);
            }
        }

        private void QueueDeferredReflow()
        {
            if (_hasDeferredReflowQueued || !IsInsideTree())
                return;

            _hasDeferredReflowQueued = true;
            CallDeferred(nameof(DeferredReflow));
        }

        private void DeferredReflow()
        {
            _hasDeferredReflowQueued = false;
            Reflow(false);
        }

        private void QueuePendingEnterDispatch()
        {
            if (_hasPendingEnterDispatchQueued || !IsInsideTree())
                return;
            _hasPendingEnterDispatchQueued = true;
            CallDeferred(nameof(DispatchPendingEnterAnimations));
        }

        private void QueuePrewarmCommit()
        {
            if (_hasPrewarmCommitQueued || !IsInsideTree())
                return;
            _hasPrewarmCommitQueued = true;
            CallDeferred(nameof(CommitPrewarmedEntries));
        }

        private void CommitPrewarmedEntries()
        {
            CommitPrewarmedEntries(false);
        }

        private void CommitPrewarmedEntries(bool dispatchImmediately)
        {
            _hasPrewarmCommitQueued = false;
            if (_root == null || _prewarming.Count == 0)
                return;

            var prewarmed = _prewarming.ToList();
            _prewarming.Clear();
            var viewportSize = ResolveViewportSize();
            var stackModel = ResolveStackModel(_settings.Placement, viewportSize);
            var imageOnRight = stackModel.Horizontal == ToastHorizontalAnchor.Left;
            foreach (var item in prewarmed.Where(item => !item.IsClosing && IsInstanceValid(item.Entry)))
            {
                item.Entry.SetImageOnRight(imageOnRight);
                item.Entry.SetHoverPaused(_hoveringCount > 0);
                item.MeasuredSize = MeasureItem(item, viewportSize.X);
                item.HasMeasuredSize = true;
                item.Entry.GetParent()?.RemoveChild(item.Entry);
                _root.AddChild(item.Entry);
                _visible.Insert(0, item);
                _pendingEnter.Add(item);
            }

            Reflow(false);
            foreach (var item in _pendingEnter.Where(item => !item.IsClosing && IsInstanceValid(item.Entry)))
                item.Entry.SetPositionImmediate(item.TargetPosition);

            if (dispatchImmediately)
                DispatchPendingEnterAnimations();
            else
                QueuePendingEnterDispatch();
            QueueDeferredReflow();
            TryDequeue();
            SyncProcessState();
        }

        private void DispatchPendingEnterAnimations()
        {
            _hasPendingEnterDispatchQueued = false;
            if (_pendingEnter.Count == 0)
                return;

            var axis = ResolveAnchorAxis();
            var pending = _pendingEnter.ToList();
            _pendingEnter.Clear();
            foreach (var item in pending.Where(item => !item.IsClosing && IsInstanceValid(item.Entry)))
            {
                item.Entry.SetPositionImmediate(item.TargetPosition);
                item.Entry.SetPivotCenter(item.MeasuredSize);
                BeginEnterAnimation(item, axis);
            }
        }

        private RitsuToastEntry AcquireEntry()
        {
            return _entryPool.Count > 0 ? _entryPool.Pop() : new();
        }

        private int GetOccupiedSlotsCount()
        {
            return _visible.Count + _prewarming.Count;
        }

        private Vector2 MeasureItem(VisibleToast item, float viewportWidth)
        {
            var desiredWidth = item.Style.Width;
            var desiredMinHeight = item.Style.MinHeight;
            if (item.Request.Image != null)
            {
                var imageDrivenHeight = item.Style.ImageSize + item.Style.PaddingVertical * 2f;
                desiredMinHeight = Math.Max(desiredMinHeight, imageDrivenHeight);
            }

            var maxWidth = Math.Max(120f, viewportWidth - item.Style.ScreenMargin * 2f);
            var width = Math.Min(desiredWidth, maxWidth);
            var size = item.Entry.Measure(width, desiredMinHeight);
            return size is { X: > 1f, Y: > 1f } ? size : new(width, desiredMinHeight);
        }

        private void RecyclePrewarming(VisibleToast item)
        {
            item.Entry.Clicked -= OnEntryClicked;
            item.Entry.CloseRequested -= OnEntryCloseRequested;
            item.Entry.HoverStateChanged -= OnEntryHoverStateChanged;
            if (!IsInstanceValid(item.Entry))
                return;
            item.Entry.ResetForPool();
            item.Entry.GetParent()?.RemoveChild(item.Entry);
            _entryPool.Push(item.Entry);
        }

        private static List<float> BuildSlotYPositions(IReadOnlyList<Vector2> sizes, float gap, float headY,
            int direction, bool centerVertically)
        {
            var positions = new List<float>(sizes.Count);
            var startY = headY;
            if (centerVertically && sizes.Count > 0)
            {
                var totalHeight = gap * (sizes.Count - 1);
                for (var i = 0; i < sizes.Count; i++)
                    totalHeight += sizes[i].Y;
                startY = headY - totalHeight * 0.5f;
            }

            var cursor = 0f;
            for (var i = 0; i < sizes.Count; i++)
            {
                var h = sizes[i].Y;
                var y = direction >= 0
                    ? startY + cursor
                    : startY - cursor - h;
                positions.Add(y);
                cursor += h + gap;
            }

            return positions;
        }

        private static float ResolveVerticalBlockShift(IReadOnlyList<float> slotYs, IReadOnlyList<Vector2> sizes,
            float viewportHeight, float margin, int direction)
        {
            if (slotYs.Count == 0)
                return 0f;

            var blockTop = float.MaxValue;
            var blockBottom = float.MinValue;
            for (var i = 0; i < slotYs.Count; i++)
            {
                var top = slotYs[i];
                var bottom = top + sizes[i].Y;
                if (top < blockTop)
                    blockTop = top;
                if (bottom > blockBottom)
                    blockBottom = bottom;
            }

            var maxY = viewportHeight - margin;
            var available = maxY - margin;
            var blockHeight = blockBottom - blockTop;

            if (blockHeight > available)
                return direction >= 0 ? margin - blockTop : maxY - blockBottom;

            var shift = 0f;
            if (blockTop < margin)
                shift = margin - blockTop;
            if (blockBottom + shift > maxY)
                shift = maxY - blockBottom;
            return shift;
        }

        private static float ClampX(float x, float width, float viewportWidth, float margin)
        {
            var maxX = Math.Max(margin, viewportWidth - width - margin);
            return Mathf.Clamp(x, margin, maxX);
        }

        private static float ResolveAnchoredX(ToastHorizontalAnchor horizontal, float width, float viewportWidth,
            float offsetX)
        {
            return horizontal switch
            {
                ToastHorizontalAnchor.Left => 0f + offsetX,
                ToastHorizontalAnchor.Center => (viewportWidth - width) * 0.5f + offsetX,
                _ => viewportWidth - width + offsetX,
            };
        }

        private static ToastStackModel ResolveStackModel(RitsuToastPlacement placement, Vector2 viewportSize)
        {
            var offset = placement.Offset;
            return placement.Anchor switch
            {
                RitsuToastAnchor.TopLeft => new(0f + offset.Y, 1, ToastHorizontalAnchor.Left, false),
                RitsuToastAnchor.TopCenter => new(0f + offset.Y, 1, ToastHorizontalAnchor.Center, false),
                RitsuToastAnchor.TopRight => new(0f + offset.Y, 1, ToastHorizontalAnchor.Right, false),
                RitsuToastAnchor.MiddleLeft => new(viewportSize.Y * 0.5f + offset.Y, 1, ToastHorizontalAnchor.Left,
                    true),
                RitsuToastAnchor.MiddleCenter =>
                    new(viewportSize.Y * 0.5f + offset.Y, 1, ToastHorizontalAnchor.Center, true),
                RitsuToastAnchor.MiddleRight =>
                    new(viewportSize.Y * 0.5f + offset.Y, 1, ToastHorizontalAnchor.Right, true),
                RitsuToastAnchor.BottomLeft => new(viewportSize.Y + offset.Y, -1, ToastHorizontalAnchor.Left, false),
                RitsuToastAnchor.BottomCenter => new(viewportSize.Y + offset.Y, -1, ToastHorizontalAnchor.Center,
                    false),
                _ => new(viewportSize.Y + offset.Y, -1, ToastHorizontalAnchor.Right, false),
            };
        }

        private Vector2 ResolveViewportSize()
        {
            var viewportSize = GetViewport()?.GetVisibleRect().Size ?? Vector2.Zero;
            if (viewportSize is { X: > 1f, Y: > 1f })
                return viewportSize;

            var windowSize = GetWindow()?.Size ?? Vector2.Zero;
            if (windowSize is { X: > 1f, Y: > 1f })
                return windowSize;

            var displaySize = DisplayServer.WindowGetSize();
            if (displaySize is { X: > 1, Y: > 1 })
                return new(displaySize.X, displaySize.Y);

            return new(1920f, 1080f);
        }

        private Vector2 ResolveAnchorAxis()
        {
            var anchor = _settings.Placement.Anchor;
            return anchor switch
            {
                RitsuToastAnchor.TopLeft or RitsuToastAnchor.MiddleLeft or RitsuToastAnchor.BottomLeft => Vector2.Left,
                RitsuToastAnchor.TopRight or RitsuToastAnchor.MiddleRight or RitsuToastAnchor.BottomRight =>
                    Vector2.Right,
                _ => Vector2.Up,
            };
        }

        private void BeginEnterAnimation(VisibleToast item, Vector2 axis)
        {
            var preset = item.Request.AnimationOverride ?? _settings.AnimationPreset;
            item.HasEntered = true;
            item.Entering = true;
            item.EnterElapsed = 0f;
            item.EnterDuration = Math.Max(0.01f, item.Style.EnterDuration);
            item.EnterPreset = preset;
            item.EnterAxis = axis;
            item.EnterSlideDistance = item.Style.EnterSlideDistance;
            item.EnterScale = item.Style.EnterScale;
            item.EnterToPosition = item.TargetPosition;

            item.Entry.Modulate = new(item.Entry.Modulate.R, item.Entry.Modulate.G, item.Entry.Modulate.B, 0f);
            item.Entry.Scale = Vector2.One;
            item.Entry.Position = item.TargetPosition;

            switch (preset)
            {
                case RitsuToastAnimationPreset.FadeScale:
                    item.Entry.Scale = new(item.EnterScale, item.EnterScale);
                    item.EnterFromPosition = item.EnterToPosition;
                    break;
                case RitsuToastAnimationPreset.FadeSlide:
                    item.EnterFromPosition = item.EnterToPosition + axis * item.EnterSlideDistance;
                    item.Entry.Position = item.EnterFromPosition;
                    break;
                default:
                    item.EnterFromPosition = item.EnterToPosition;
                    break;
            }
        }

        private void BeginMoveAnimation(VisibleToast item, Vector2 target, bool immediate)
        {
            if (immediate)
            {
                item.Moving = false;
                item.Entry.SetPositionImmediate(target);
                return;
            }

            if (item.Entering)
            {
                var delta = target - item.EnterToPosition;
                item.EnterToPosition = target;
                item.EnterFromPosition += delta;
                return;
            }

            var duration = Math.Max(0f, item.Style.MoveDuration);
            if (duration <= 0.01f)
            {
                item.Moving = false;
                item.Entry.SetPositionImmediate(target);
                return;
            }

            item.Moving = true;
            item.MoveElapsed = 0f;
            item.MoveDuration = duration;
            item.MoveFromPosition = item.Entry.Position;
            item.MoveToPosition = target;
        }

        private void StepAnimations(double delta)
        {
            var dt = (float)Math.Max(0d, delta);

            foreach (var item in _visible)
            {
                if (item.IsClosing || !IsInstanceValid(item.Entry))
                    continue;
                if (item.Entering)
                    StepEnter(item, dt);
                else if (item.Moving)
                    StepMove(item, dt);
            }

            for (var i = _closing.Count - 1; i >= 0; i--)
            {
                var item = _closing[i];
                if (!IsInstanceValid(item.Entry) || !item.Exiting)
                {
                    FinalizeClose(item);
                    continue;
                }

                StepExit(item, dt);
                if (item.ExitCompleted)
                    FinalizeClose(item);
            }
        }

        private static void StepEnter(VisibleToast item, float dt)
        {
            item.EnterElapsed += dt;
            var t = Mathf.Clamp(item.EnterElapsed / item.EnterDuration, 0f, 1f);
            var p = EaseOutCubic(t);

            var c = item.Entry.Modulate;
            item.Entry.Modulate = new(c.R, c.G, c.B, p);

            switch (item.EnterPreset)
            {
                case RitsuToastAnimationPreset.FadeScale:
                {
                    var s = Mathf.Lerp(item.EnterScale, 1f, EaseOutBack(t));
                    item.Entry.Scale = new(s, s);
                    item.Entry.Position = item.EnterToPosition;
                    break;
                }
                case RitsuToastAnimationPreset.FadeSlide:
                {
                    item.Entry.Position = item.EnterFromPosition.Lerp(item.EnterToPosition, p);
                    item.Entry.Scale = Vector2.One;
                    break;
                }
                default:
                    item.Entry.Position = item.EnterToPosition;
                    item.Entry.Scale = Vector2.One;
                    break;
            }

            if (!(t >= 1f)) return;
            item.Entering = false;
            item.Entry.Modulate = new(c.R, c.G, c.B);
            item.Entry.Scale = Vector2.One;
            item.Entry.Position = item.EnterToPosition;
        }

        private static void StepMove(VisibleToast item, float dt)
        {
            item.MoveElapsed += dt;
            var t = Mathf.Clamp(item.MoveElapsed / item.MoveDuration, 0f, 1f);
            var p = EaseOutCubic(t);
            item.Entry.Position = item.MoveFromPosition.Lerp(item.MoveToPosition, p);
            if (!(t >= 1f)) return;
            item.Moving = false;
            item.Entry.Position = item.MoveToPosition;
        }

        private static void StepExit(VisibleToast item, float dt)
        {
            item.ExitElapsed += dt;
            var t = Mathf.Clamp(item.ExitElapsed / item.ExitDuration, 0f, 1f);
            var p = EaseInCubic(t);

            var c = item.Entry.Modulate;
            item.Entry.Modulate = new(c.R, c.G, c.B, Mathf.Lerp(item.ExitFromAlpha, 0f, t));

            switch (item.ExitPreset)
            {
                case RitsuToastAnimationPreset.FadeScale:
                {
                    item.Entry.Scale = item.ExitFromScale.Lerp(Vector2.One * 0.94f, p);
                    break;
                }
                case RitsuToastAnimationPreset.FadeSlide:
                {
                    item.Entry.Position = item.ExitFromPosition + item.ExitAxis * item.ExitSlideDistance * p;
                    break;
                }
            }

            if (t >= 1f)
                item.ExitCompleted = true;
        }

        private static float EaseOutCubic(float t)
        {
            var u = 1f - t;
            return 1f - u * u * u;
        }

        private static float EaseInCubic(float t)
        {
            return t * t * t;
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            var u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        private sealed class PendingToast(Guid id, RitsuToastRequest request)
        {
            public Guid Id { get; } = id;
            public RitsuToastRequest Request { get; set; } = request;
        }

        private sealed class VisibleToast(
            Guid id,
            RitsuToastEntry entry,
            RitsuToastRequest request,
            RitsuToastVisualStyle style,
            double totalSeconds,
            double remainingSeconds)
        {
            public Guid Id { get; } = id;
            public RitsuToastEntry Entry { get; } = entry;
            public RitsuToastRequest Request { get; set; } = request;
            public double TotalSeconds { get; set; } = totalSeconds;
            public double RemainingSeconds { get; set; } = remainingSeconds;
            public Vector2 TargetPosition { get; set; }
            public Vector2 MeasuredSize { get; set; }
            public bool HasMeasuredSize { get; set; }
            public bool HasEntered { get; set; }
            public bool IsHovering { get; set; }
            public bool IsClosing { get; set; }
            public RitsuToastVisualStyle Style { get; set; } = style;

            public bool Entering { get; set; }
            public float EnterElapsed { get; set; }
            public float EnterDuration { get; set; }
            public RitsuToastAnimationPreset EnterPreset { get; set; }
            public Vector2 EnterAxis { get; set; }
            public float EnterSlideDistance { get; set; }
            public float EnterScale { get; set; }
            public Vector2 EnterFromPosition { get; set; }
            public Vector2 EnterToPosition { get; set; }

            public bool Moving { get; set; }
            public float MoveElapsed { get; set; }
            public float MoveDuration { get; set; }
            public Vector2 MoveFromPosition { get; set; }
            public Vector2 MoveToPosition { get; set; }

            public bool Exiting { get; set; }
            public bool ExitCompleted { get; set; }
            public float ExitElapsed { get; set; }
            public float ExitDuration { get; set; }
            public RitsuToastAnimationPreset ExitPreset { get; set; }
            public Vector2 ExitAxis { get; set; }
            public float ExitSlideDistance { get; set; }
            public Vector2 ExitFromPosition { get; set; }
            public Vector2 ExitFromScale { get; set; }
            public float ExitFromAlpha { get; set; }
        }

        private enum ToastHorizontalAnchor
        {
            Left,
            Center,
            Right,
        }

        private readonly record struct ToastStackModel(
            float HeadY,
            int Direction,
            ToastHorizontalAnchor Horizontal,
            bool CenterVertically);
    }
}

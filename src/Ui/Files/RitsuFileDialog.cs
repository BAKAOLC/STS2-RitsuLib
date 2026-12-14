using Godot;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Ui.Shell;
using STS2RitsuLib.Ui.Shell.Theme;
using STS2RitsuLib.Ui.Windows;

namespace STS2RitsuLib.Ui.Files
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         A themed filesystem picker supporting file, multi-file, directory, file-or-directory, and save modes,
    ///         controller and touch navigation, image thumbnails, and persistent favorites, recent directories, and
    ///         display preferences.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         采用库主题的文件系统选择器，支持单文件、多文件、目录、文件或目录以及保存模式，提供手柄与触控导航、
    ///         图像缩略图，并持久化收藏夹、最近目录与显示偏好。
    ///     </para>
    /// </summary>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         Call <see cref="Show(Node, RitsuFileDialogOptions, Action{IReadOnlyList{string}}, Action)" /> on the
    ///         Godot main thread. Each dialog owns its modal layer and frees itself on completion or when its owner
    ///         leaves the scene tree. Save mode selects a target path without writing any file; only explicitly
    ///         confirming folder creation creates a directory on disk.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         请在 Godot 主线程上调用
    ///         <see cref="Show(Node, RitsuFileDialogOptions, Action{IReadOnlyList{string}}, Action)" />。每个对话框持有独立的模态层，
    ///         并在操作完成或所属节点离开场景树时自动释放。保存模式仅选择目标路径而不写入文件；只有显式确认新建文件夹时才会在磁盘上创建目录。
    ///     </para>
    /// </remarks>
    public sealed partial class RitsuFileDialog : Control, IScreenContext
    {
        private static readonly List<RitsuFileDialog> OpenDialogs = [];
        private readonly RitsuFileThumbnailCache _thumbnails = new();
        private readonly List<string> _history = [];
        private readonly List<Control> _regions = [];
        private readonly List<LineEdit> _edits = [];
        private readonly List<Label> _labels = [];
        private RitsuFileList[] _touchLists = [];
        private RitsuFileDialogOptions _options = new();
        private Action<IReadOnlyList<string>>? _selected;
        private Action? _canceled;
        private CanvasLayer _layer = null!;
        private RitsuFloatingWindow _window = null!;
        private Control? _previousFocus;
        private Control? _lastFocus;
        private Input.MouseModeEnum _previousMouseMode;
        private RitsuFileList _files = null!;
        private RitsuFileList _favorites = null!;
        private RitsuFileList _recent = null!;
        private LineEdit _path = null!;
        private LineEdit _filename = null!;
        private LineEdit _nameFilter = null!;
        private Control _nameFilterRow = null!;
        private double _nameFilterDebounce = -1d;
        private double _preferencesSaveDebounce = -1d;
        private Label _status = null!;
        private bool _statusIsError;
        private ModSettingsTextButton _back = null!;
        private ModSettingsTextButton _forward = null!;
        private ModSettingsTextButton _favorite = null!;
        private ModSettingsTextButton _hidden = null!;
        private ModSettingsTextButton _grid = null!;
        private ModSettingsTextButton _list = null!;
        private ModSettingsTextButton _filterToggle = null!;
        private ModSettingsTextButton _accept = null!;
        private ModSettingsDropdownChoiceControl<string> _drives = null!;
        private Control? _prompt;
        private Control? _promptFocus;
        private Control? _beforePromptFocus;
        private bool _keyboardOpen;
        private bool _closing;
        private bool _attached;
        private RitsuShellThemeBinding? _themeBinding;
        private bool _loading;
        private int _historyPosition = -1;
        private int _filterIndex;
        private string _directory = "";
        private RitsuFileEntry[] _entries = [];
        private RitsuFileEntry[] _visibleEntries = [];
        private string[][] _filterPatterns = [];
        private CancellationTokenSource? _listingCancellation;
        private Task<RitsuFileEntry[]>? _listing;
        private string _listingDirectory = "";
        private int? _listingHistoryPosition;
        private double _thumbnailRefresh;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Initializes an unattached dialog for Godot scene deserialization. Use
        ///         <see cref="Show(Node, RitsuFileDialogOptions, Action{IReadOnlyList{string}}, Action)" /> to configure
        ///         and display a modal picker.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 Godot 场景反序列化初始化未挂载的对话框；请使用 <see cref="Show(Node, RitsuFileDialogOptions, Action{IReadOnlyList{string}}, Action)" /> 配置并打开模态选择器。</para>
        /// </summary>
        public RitsuFileDialog()
        {
            MouseFilter = MouseFilterEnum.Stop;
        }

        internal static RitsuFileDialog? ActiveDialog =>
            OpenDialogs.LastOrDefault(dialog => IsInstanceValid(dialog) && dialog.IsInsideTree() && !dialog._closing);

        Control IScreenContext.DefaultFocusedControl =>
            _promptFocus is { } promptFocus && IsInstanceValid(promptFocus) && promptFocus.IsVisibleInTree()
                ? promptFocus
                : _lastFocus is { } lastFocus && IsInstanceValid(lastFocus) && lastFocus.IsVisibleInTree()
                    ? lastFocus
                    : _files;

        /// <summary>
        ///     <para xml:lang="en">Opens a modal filesystem picker above <paramref name="owner" />, preserving the current focus for restoration on close.</para>
        ///     <para xml:lang="zh-CN">在 <paramref name="owner" /> 上方打开模态文件系统选择器，并保留当前焦点以便关闭后恢复。</para>
        /// </summary>
        /// <param name="owner">
        ///     <para xml:lang="en">A live node in the main viewport's scene tree. Its lifetime bounds the dialog's lifetime.</para>
        ///     <para xml:lang="zh-CN">主视口场景树中的有效节点；其生命周期决定对话框的最长生命周期。</para>
        /// </param>
        /// <param name="options">
        ///     <para xml:lang="en">Selection and persistence options, validated and snapshotted before opening.</para>
        ///     <para xml:lang="zh-CN">选择与持久化选项，在对话框打开前校验并生成快照。</para>
        /// </param>
        /// <param name="onSelected">
        ///     <para xml:lang="en">
        ///         Callback invoked once on the main thread after the modal closes with a read-only snapshot of selected
        ///         absolute paths. Save mode may return a path that does not yet exist. Recoverable callback exceptions
        ///         are logged.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         模态窗口关闭后在主线程上调用一次的回调，传入所选绝对路径的只读快照；保存模式可返回尚不存在的路径。
        ///         可恢复的回调异常会被记录到日志。
        ///     </para>
        /// </param>
        /// <param name="onCanceled">
        ///     <para xml:lang="en">
        ///         Optional callback invoked once on cancel or when <paramref name="owner" /> leaves the scene tree,
        ///         mutually exclusive with <paramref name="onSelected" />. May be <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">取消或 <paramref name="owner" /> 离开场景树时调用一次的可选回调，与 <paramref name="onSelected" /> 互斥，可为 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The displayed dialog instance. It frees itself upon closing; callers may call <see cref="Cancel" /> while it remains valid.</para>
        ///     <para xml:lang="zh-CN">已显示的对话框实例；关闭后会自动释放，调用方可在其有效期间调用 <see cref="Cancel" /> 取消。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="owner" />, <paramref name="options" />, or <paramref name="onSelected" /> is <see langword="null" />, or a required option property is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="owner" />、<paramref name="options" /> 或 <paramref name="onSelected" /> 为 <see langword="null" />，或某个必需的选项属性为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">One or more values in <paramref name="options" /> are invalid or out of range.</para>
        ///     <para xml:lang="zh-CN"><paramref name="options" /> 中的一个或多个选项值无效或超出范围。</para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en"><paramref name="owner" /> is invalid or is not inside the main viewport's scene tree.</para>
        ///     <para xml:lang="zh-CN"><paramref name="owner" /> 无效或不在主视口的场景树中。</para>
        /// </exception>
        public static RitsuFileDialog Show(Node owner, RitsuFileDialogOptions options,
            Action<IReadOnlyList<string>> onSelected, Action? onCanceled = null)
        {
            ArgumentNullException.ThrowIfNull(owner);
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(onSelected);
            if (!IsInstanceValid(owner) || !owner.IsInsideTree() || owner.GetViewport() != owner.GetTree().Root)
                throw new InvalidOperationException("The picker owner must be inside the main viewport's scene tree.");
            var captured = options.Snapshot();
            var dialog = new RitsuFileDialog
            {
                _options = captured,
                _selected = onSelected,
                _canceled = onCanceled,
                _previousFocus = owner.GetViewport().GuiGetFocusOwner(),
                _previousMouseMode = Input.MouseMode,
                Name = "RitsuFileDialog",
            };
            var layer = new CanvasLayer { Name = "RitsuFileDialogLayer", Layer = RitsuUiLayer.Dialog };
            dialog._layer = layer;
            owner.AddChild(layer);
            layer.AddChild(dialog);
            return dialog;
        }

        /// <summary>
        ///     <para xml:lang="en">Cancels the picker, invokes the cancel callback if registered, and restores focus. Repeated calls before deletion have no effect.</para>
        ///     <para xml:lang="zh-CN">取消当前选择，在已注册取消回调时触发该回调，并恢复先前焦点；节点释放前重复调用无效。</para>
        /// </summary>
        public void Cancel()
        {
            Finish(null);
        }

        /// <inheritdoc />
        public override void _Ready()
        {
            _attached = true;
            OpenDialogs.Add(this);
            if (IsInstanceValid(_layer))
                RitsuBlockingOverlayRegistry.Register(_layer);
            SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            Input.MouseMode = Input.MouseModeEnum.Visible;
            BuildLayout();
            RitsuShellThemeRuntime.ValidateRuntimeFontsIfNeeded();
            _themeBinding = RitsuShellThemeBinding.Attach(this, _ => ApplyTheme());
            GetViewport().SizeChanged += FitViewport;
            _thumbnails.Evicting += ResetThumbnail;
            ApplyTheme();
            _themeBinding.MarkApplied(RitsuShellTheme.Current);
            FitViewport();
            ActiveScreenContext.Instance.Update();
            Navigate(ResolveInitialDirectory());
            Callable.From(() =>
            {
                if (!_closing && IsInsideTree())
                {
                    _files.GrabFocus();
                    RebuildFocusGraph();
                }
            }).CallDeferred();
        }

        /// <inheritdoc />
        public override void _ExitTree()
        {
            if (!_closing && _attached)
                Finish(null);
            if (IsInstanceValid(_layer))
                RitsuBlockingOverlayRegistry.Unregister(_layer);
            RitsuFileDialogPreferences.Current.FlushIfDirty();
            _themeBinding?.Detach();
            _themeBinding = null;
            if (GetViewport() is { } viewport)
                viewport.SizeChanged -= FitViewport;
            _listingCancellation?.Cancel();
            var cancellation = _listingCancellation;
            if (_listing != null)
                _ = _listing.ContinueWith(_ => cancellation?.Dispose(), TaskScheduler.Default);
            else
                cancellation?.Dispose();
            if (IsInstanceValid(_files))
                _files.Clear();
            _thumbnails.Dispose();
            _fileIcon?.Dispose();
            _folderIcon?.Dispose();
            _refreshIcon?.Dispose();
            _favoriteIcon?.Dispose();
            OpenDialogs.Remove(this);
            base._ExitTree();
        }

        private void Finish(IReadOnlyList<string>? paths)
        {
            if (_closing)
                return;
            var wasActive = ActiveDialog == this;
            _closing = true;
            Hide();
            if (IsInstanceValid(_layer))
                RitsuBlockingOverlayRegistry.Unregister(_layer);
            RitsuFileDialogPreferences.Current.FlushIfDirty();
            _listingCancellation?.Cancel();
            OpenDialogs.Remove(this);
            CloseKeyboard();
            ActiveScreenContext.Instance.Update();
            if (wasActive)
            {
                Input.MouseMode = ActiveDialog == null ? _previousMouseMode : Input.MouseModeEnum.Visible;
                var target = _previousFocus;
                Callable.From(() =>
                {
                    if (ActiveDialog is { } active)
                        ((IScreenContext)active).DefaultFocusedControl?.GrabFocus();
                    else if (target != null && IsInstanceValid(target) && target.IsInsideTree() &&
                             target.IsVisibleInTree())
                        target.GrabFocus();
                }).CallDeferred();
            }

            var selected = _selected;
            var canceled = _canceled;
            _selected = null;
            _canceled = null;
            if (IsInstanceValid(_layer) && !_layer.IsQueuedForDeletion())
                _layer.QueueFree();
            try
            {
                if (paths == null)
                    canceled?.Invoke();
                else
                    selected?.Invoke(Array.AsReadOnly<string>([.. paths]));
            }
            catch (Exception exception) when (RitsuLibExceptionPolicy.IsRecoverable(exception))
            {
                RitsuLibFramework.Logger.Warn($"[FileDialog] Completion callback failed: {exception}");
            }
        }

        /// <inheritdoc />
        public override void _Process(double delta)
        {
            if (_closing)
                return;
            CompleteListing();
            _thumbnails.Drain();
            if (_nameFilterDebounce >= 0d)
            {
                _nameFilterDebounce -= delta;
                if (_nameFilterDebounce <= 0d)
                {
                    _nameFilterDebounce = -1d;
                    PopulateFiles();
                }
            }

            if (_preferencesSaveDebounce >= 0d)
            {
                _preferencesSaveDebounce -= delta;
                if (_preferencesSaveDebounce <= 0d)
                {
                    _preferencesSaveDebounce = -1d;
                    RitsuFileDialogPreferences.Current.FlushIfDirty();
                }
            }

            _thumbnailRefresh -= delta;
            if (_thumbnailRefresh <= 0)
            {
                _thumbnailRefresh = 0.12;
                RefreshThumbnails();
            }

            if (ActiveDialog != this)
                return;
            var focus = GetViewport().GuiGetFocusOwner();
            if (focus != null && IsAncestorOf(focus))
                _lastFocus = focus;
            else
                ((IScreenContext)this).DefaultFocusedControl?.GrabFocus();
        }

        private void FitViewport()
        {
            Size = GetViewportRect().Size;
            Callable.From(RebuildFocusGraph).CallDeferred();
        }

        private void SchedulePreferencesSave()
        {
            RitsuFileDialogPreferences.Current.MarkDirty();
            _preferencesSaveDebounce = 0.4d;
        }

        private static string Text(string key) => RitsuFileDialogText.Get(key);
    }
}

using Godot;

namespace STS2RitsuLib.Ui.Files
{
    /// <summary>
    ///     <para xml:lang="en">Configures a themed <see cref="RitsuFileDialog" />. Options are validated and snapshotted when the dialog opens.</para>
    ///     <para xml:lang="zh-CN">配置使用库主题的 <see cref="RitsuFileDialog" />。对话框打开时会校验并捕获所有选项。</para>
    /// </summary>
    public sealed class RitsuFileDialogOptions
    {
        /// <summary>
        ///     <para xml:lang="en">A non-whitespace window title of up to 256 characters, or <see langword="null" /> to use the default localized title for <see cref="Mode" />.</para>
        ///     <para xml:lang="zh-CN">最多 256 个字符的非空白窗口标题；为 <see langword="null" /> 时使用 <see cref="Mode" /> 对应的默认本地化标题。</para>
        /// </summary>
        public string? Title { get; init; }

        /// <summary>
        ///     <para xml:lang="en">The selection mode: single file, multiple files, directory, file or directory, or save file. Defaults to <see cref="FileDialog.FileModeEnum.OpenFile" />.</para>
        ///     <para xml:lang="zh-CN">选择模式，支持单文件、多文件、目录、文件或目录以及保存文件。默认为 <see cref="FileDialog.FileModeEnum.OpenFile" />。</para>
        /// </summary>
        public FileDialog.FileModeEnum Mode { get; init; } = FileDialog.FileModeEnum.OpenFile;

        /// <summary>
        ///     <para xml:lang="en">
        ///         A non-whitespace key of up to 256 characters used to remember the last visited directory. Use a
        ///         mod-qualified purpose key to keep unrelated pickers separate. Favorites and recent directories are
        ///         shared across pickers on this device and are not synchronized to other devices. Defaults to
        ///         <c>"default"</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         用于记忆上次访问目录的非空白键，最多 256 个字符。建议使用带模组前缀的用途键以区分不同选择器。
        ///         收藏夹与最近目录由本设备上的所有选择器共享，不会同步到其他设备。默认为 <c>"default"</c>。
        ///     </para>
        /// </summary>
        public string StateKey { get; init; } = "default";

        /// <summary>
        ///     <para xml:lang="en">
        ///         Optional initial filesystem directory. An existing explicit directory takes precedence over the
        ///         remembered directory for <see cref="StateKey" />; otherwise the picker falls back to the remembered
        ///         directory, the user's home directory, or the current working directory.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的初始文件系统目录。显式提供且存在的目录优先于 <see cref="StateKey" /> 对应的记忆目录；
        ///         否则依次回退至记忆目录、用户主目录或当前工作目录。
        ///     </para>
        /// </summary>
        public string? InitialDirectory { get; init; }

        /// <summary>
        ///     <para xml:lang="en">The initial file name without directory components. An empty string leaves the file name field blank. Must not be <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">不包含目录部分的初始文件名；空字符串表示文件名字段保持空白。不可为 <see langword="null" />。</para>
        /// </summary>
        public string InitialFile { get; init; } = "";

        /// <summary>
        ///     <para xml:lang="en">
        ///         Up to 128 filters in Godot's <c>patterns;description</c> format, such as <c>*.png,*.jpg;Images</c>.
        ///         Each entry may contain at most 512 characters and must specify at least one pattern. An empty list
        ///         allows all files.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         最多 128 个采用 Godot <c>patterns;description</c> 格式的文件筛选项，例如 <c>*.png,*.jpg;Images</c>；
        ///         每项最多 512 个字符且至少包含一个匹配模式。空列表表示允许所有文件。
        ///     </para>
        /// </summary>
        public IReadOnlyList<string> Filters { get; init; } = [];

        internal RitsuFileDialogOptions Snapshot()
        {
            if (Mode is < FileDialog.FileModeEnum.OpenFile or > FileDialog.FileModeEnum.SaveFile)
                throw new ArgumentOutOfRangeException(nameof(Mode));
            ArgumentException.ThrowIfNullOrWhiteSpace(StateKey);
            if (StateKey.Length > 256)
                throw new ArgumentOutOfRangeException(nameof(StateKey));
            if (Title != null && (string.IsNullOrWhiteSpace(Title) || Title.Length > 256))
                throw new ArgumentException("The title must contain 1 to 256 nonblank characters.", nameof(Title));
            ArgumentNullException.ThrowIfNull(InitialFile);
            if (InitialFile.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || InitialFile.Contains('/') ||
                InitialFile.Contains('\\'))
                throw new ArgumentException("Expected a file name without directory components.", nameof(InitialFile));
            ArgumentNullException.ThrowIfNull(Filters);
            if (Filters.Count > 128 || Filters.Any(filter => string.IsNullOrWhiteSpace(filter) || filter.Length > 512 ||
                                                             filter.Split(';')[0].Split(',',
                                                                 StringSplitOptions.TrimEntries |
                                                                 StringSplitOptions.RemoveEmptyEntries).Length == 0))
                throw new ArgumentException("Invalid file filters.", nameof(Filters));
            return new()
            {
                Title = Title,
                Mode = Mode,
                StateKey = StateKey,
                InitialDirectory = InitialDirectory,
                InitialFile = InitialFile,
                Filters = [.. Filters],
            };
        }
    }
}

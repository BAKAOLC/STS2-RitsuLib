using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace STS2RitsuLib.Utils
{
    /// <summary>
    ///     <para xml:lang="en">Reads resources by relative path from a RPAK file, ZIP file, or directory.</para>
    ///     <para xml:lang="zh-CN">通过相对路径读取 RPAK 文件、ZIP 文件或目录中的资源。</para>
    /// </summary>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         Each instance owns its source independently. Pack files open on first use and remain open until disposal.
    ///         RPAK keeps only its path index in memory and reads resource ranges directly on demand,
    ///         decompressing only the requested resource when necessary.
    ///         Resource contents are not cached. RPAK and directory reads may run concurrently; ZIP reads are serialized.
    ///         Dispose waits for active reads, including asynchronous requests. Atomically replacing an RPAK file leaves
    ///         existing readers on their original file snapshot; create another reader to use the replacement. In-place
    ///         writes are not supported. Dispose ZIP readers before replacement. Directory reads use current file contents.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         每个实例独立持有自己的来源。资源包在首次使用时打开，并保持到实例释放。
    ///         RPAK 仅将路径索引保留在内存中，按需直接读取资源区间，必要时仅解压所请求的资源，不缓存资源内容。
    ///         RPAK 与目录读取可并发执行，ZIP 读取串行执行。释放实例会等待进行中的读取，包括异步请求。
    ///         原子替换 RPAK 后，已有读取器继续读取原文件快照；新建读取器后才使用替换版本，不支持原地写入。
    ///         替换 ZIP 前应释放读取器；目录读取使用文件当前的内容。
    ///     </para>
    /// </remarks>
    public sealed class ResourcePack : IDisposable
    {
        private readonly Lock _sync = new();
        private readonly Lock _zipSync = new();
        private readonly string _sourcePath;
        private readonly SourceKind _sourceKind;
        private ZipArchive? _archive;
        private PackedFile? _packedFile;
        private bool _disposed;
        private int _activeReads;
        private TaskCompletionSource? _readersDrained;

        private ResourcePack(string path, SourceKind sourceKind)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            _sourcePath = Path.GetFullPath(path);
            _sourceKind = sourceKind;
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a reader for a RitsuLib RPAK v1 resource file without opening it.</para>
        ///     <para xml:lang="zh-CN">创建 RitsuLib RPAK v1 资源文件读取器，不立即打开文件。</para>
        /// </summary>
        /// <param name="path">
        ///     <para xml:lang="en">Pack file path; relative paths are resolved against the current directory now.</para>
        ///     <para xml:lang="zh-CN">资源包文件路径；相对路径在创建时根据当前目录解析。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">An independent reader owned and disposed by the caller; no registration occurs.</para>
        ///     <para xml:lang="zh-CN">由调用方独立持有并负责释放的读取器；不会发生任何注册。</para>
        /// </returns>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         The first read or enumeration validates the header and index. Version 1 supports at most 100,000 entries,
        ///         a 16 MiB index, and 4,096 UTF-8 bytes per path. Names are case-sensitive and duplicates are rejected.
        ///         Invalid or unsupported pack data throws <see cref="InvalidDataException" />; file access errors propagate normally.
        ///         Entries may be stored directly or compressed individually with zlib. No files are extracted to disk.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         首次读取或枚举时验证文件头与索引。版本 1 最多支持 100000 个条目、16 MiB 索引及每条路径 4096 个 UTF-8 字节。
        ///         名称区分大小写，拒绝重名条目。无效或不支持的数据抛出 <see cref="InvalidDataException" />；文件访问错误正常传播。
        ///         条目可直接存储或单独使用 zlib 压缩，不会向磁盘展开文件。
        ///     </para>
        /// </remarks>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">The path is <see langword="null" />, blank, or invalid.</para>
        ///     <para xml:lang="zh-CN">路径为 <see langword="null" />、空白或无效。</para>
        /// </exception>
        public static ResourcePack FromFile(string path)
        {
            return new(path, SourceKind.PackedFile);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a ZIP-backed reader without opening or checking the archive.</para>
        ///     <para xml:lang="zh-CN">创建 ZIP 资源读取器，不打开或检查归档。</para>
        /// </summary>
        /// <param name="path">
        ///     <para xml:lang="en">ZIP file path; relative paths are resolved against the current directory now.</para>
        ///     <para xml:lang="zh-CN">ZIP 文件路径；相对路径在创建时根据当前目录解析。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A reader owned and disposed by the caller.</para>
        ///     <para xml:lang="zh-CN">由调用方持有并负责释放的读取器。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">The path is <see langword="null" />, blank, or invalid.</para>
        ///     <para xml:lang="zh-CN">路径为 <see langword="null" />、空白或无效。</para>
        /// </exception>
        public static ResourcePack FromZip(string path)
        {
            return new(path, SourceKind.Zip);
        }

        /// <summary>
        ///     <para xml:lang="en">Creates a directory-backed reader without checking the directory.</para>
        ///     <para xml:lang="zh-CN">创建目录资源读取器，不检查目录是否存在。</para>
        /// </summary>
        /// <param name="path">
        ///     <para xml:lang="en">Root directory path; relative paths are resolved against the current directory now.</para>
        ///     <para xml:lang="zh-CN">根目录路径；相对路径在创建时根据当前目录解析。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A reader owned and disposed by the caller.</para>
        ///     <para xml:lang="zh-CN">由调用方持有并负责释放的读取器。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">The path is <see langword="null" />, blank, or invalid.</para>
        ///     <para xml:lang="zh-CN">路径为 <see langword="null" />、空白或无效。</para>
        /// </exception>
        public static ResourcePack FromDirectory(string path)
        {
            return new(path, SourceKind.Directory);
        }

        /// <summary>
        ///     <para xml:lang="en">Reads one resource into a new caller-owned byte array.</para>
        ///     <para xml:lang="zh-CN">将一个资源读取为由调用方持有的新字节数组。</para>
        /// </summary>
        /// <param name="path">
        ///     <para xml:lang="en">
        ///         Nonempty relative file path. Both slash styles are accepted; rooted paths, colons, null characters, empty segments,
        ///         and dot segments are rejected. Pack names are case-sensitive; directory names follow the file system.
        ///         For duplicate ZIP names, the first matching entry is used.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         非空相对文件路径，接受两种斜线；不允许绝对路径、冒号、空字符、空路径段及点路径段。
        ///         包内名称区分大小写，目录名称遵循文件系统规则；ZIP 重名条目使用第一个匹配项。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The resource bytes, independent of the pack's lifetime.</para>
        ///     <para xml:lang="zh-CN">资源字节，其生命周期与资源包无关。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">The relative path is invalid.</para>
        ///     <para xml:lang="zh-CN">相对路径无效。</para>
        /// </exception>
        /// <exception cref="ObjectDisposedException">
        ///     <para xml:lang="en">The reader has been disposed.</para>
        ///     <para xml:lang="zh-CN">读取器已释放。</para>
        /// </exception>
        /// <exception cref="IOException">
        ///     <para xml:lang="en">The source or resource is missing, unreadable, or too large for one byte array.</para>
        ///     <para xml:lang="zh-CN">来源或资源缺失、无法读取，或超出单个字节数组的容量。</para>
        /// </exception>
        /// <exception cref="InvalidDataException">
        ///     <para xml:lang="en">Pack data is invalid or uses an unsupported format or compression.</para>
        ///     <para xml:lang="zh-CN">资源包数据无效或使用不支持的格式或压缩方式。</para>
        /// </exception>
        /// <exception cref="UnauthorizedAccessException">
        ///     <para xml:lang="en">The file system denies access.</para>
        ///     <para xml:lang="zh-CN">文件系统拒绝访问。</para>
        /// </exception>
        public byte[] ReadAllBytes(string path)
        {
            path = BeginRead(path);
            try
            {
                return _sourceKind switch
                {
                    SourceKind.Directory => File.ReadAllBytes(Path.Combine(_sourcePath, path)),
                    SourceKind.PackedFile => _packedFile!.ReadAllBytes(path),
                    _ => ReadZipBytes(path),
                };
            }
            finally
            {
                EndRead();
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Asynchronously reads one resource into a new caller-owned byte array.</para>
        ///     <para xml:lang="zh-CN">异步读取一个资源，返回由调用方持有的新字节数组。</para>
        /// </summary>
        /// <param name="path">
        ///     <para xml:lang="en">Relative resource path with the same rules as <see cref="ReadAllBytes"/>.</para>
        ///     <para xml:lang="zh-CN">资源相对路径，规则与 <see cref="ReadAllBytes"/> 相同。</para>
        /// </param>
        /// <param name="cancellationToken">
        ///     <para xml:lang="en">Cancels file I/O, queued ZIP reads, and RPAK decompression between blocks.</para>
        ///     <para xml:lang="zh-CN">取消文件 I/O、排队的 ZIP 读取，以及 RPAK 解压块之间的后续处理。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task returning independent resource bytes; failures follow <see cref="ReadAllBytes"/>.</para>
        ///     <para xml:lang="zh-CN">返回独立资源字节的任务；失败行为遵循 <see cref="ReadAllBytes"/>。</para>
        /// </returns>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         RPAK reads use asynchronous I/O at independent offsets on one shared handle, without a shared file cursor.
        ///         Compressed entries decode on worker threads. Multiple calls may run concurrently; each allocates the
        ///         requested resource's full decoded size, plus its stored size for compressed entries. The first request
        ///         initializes the small path index synchronously. ZIP reads run on worker threads and remain serialized.
        ///         Dispose waits for requests already started. No game objects are created; callers must return to the game
        ///         thread before using APIs that require it. Cancellation is cooperative and never changes the pack contents.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         RPAK 使用共享句柄上的独立偏移执行异步 I/O，不共享文件游标；压缩条目在工作线程解码。
        ///         多次调用可并发执行；每次分配完整的解码后资源大小，压缩条目还需分配存储数据大小。
        ///         首次请求会同步初始化较小的路径索引。ZIP 在工作线程读取，但仍保持串行。
        ///         释放实例会等待已开始的请求。此方法不创建游戏对象；调用需要游戏线程的 API 前应回到游戏线程。
        ///         取消为协作式操作，不会更改资源包内容。
        ///     </para>
        /// </remarks>
        /// <exception cref="OperationCanceledException">
        ///     <para xml:lang="en">The cancellation token was canceled.</para>
        ///     <para xml:lang="zh-CN">取消令牌已取消。</para>
        /// </exception>
        public async Task<byte[]> ReadAllBytesAsync(string path, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            path = BeginRead(path);
            try
            {
                return _sourceKind switch
                {
                    SourceKind.Directory => await File
                        .ReadAllBytesAsync(Path.Combine(_sourcePath, path), cancellationToken)
                        .ConfigureAwait(false),
                    SourceKind.PackedFile => await _packedFile!.ReadAllBytesAsync(path, cancellationToken)
                        .ConfigureAwait(false),
                    _ => await Task.Run(() => ReadZipBytes(path), cancellationToken).ConfigureAwait(false),
                };
            }
            finally
            {
                EndRead();
            }
        }

        private byte[] ReadZipBytes(string path)
        {
            lock (_zipSync)
            {
                var entry = GetArchive().GetEntry(path)
                            ?? throw new FileNotFoundException($"Resource not found: {path}", path);
                if (entry.Length > Array.MaxLength)
                    throw new IOException($"Resource exceeds the maximum byte array length: {path}");
                using var stream = entry.Open();
                var bytes = new byte[(int)entry.Length];
                stream.ReadExactly(bytes);
                return bytes;
            }
        }

        internal bool Contains(string path)
        {
            path = BeginRead(path);
            try
            {
                return _sourceKind switch
                {
                    SourceKind.Directory => File.Exists(Path.Combine(_sourcePath, path)),
                    SourceKind.PackedFile => _packedFile!.Contains(path),
                    _ => ContainsZipEntry(path),
                };
            }
            finally
            {
                EndRead();
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Reads resource text with BOM detection, using UTF-8 unless another encoding is provided.</para>
        ///     <para xml:lang="zh-CN">读取资源文本并识别 BOM；未指定其他编码时使用 UTF-8。</para>
        /// </summary>
        /// <param name="path">
        ///     <para xml:lang="en">Relative resource path with the same rules as <see cref="ReadAllBytes"/>.</para>
        ///     <para xml:lang="zh-CN">资源相对路径，规则与 <see cref="ReadAllBytes"/> 相同。</para>
        /// </param>
        /// <param name="encoding">
        ///     <para xml:lang="en">Encoding used when no BOM is present; <see langword="null" /> selects UTF-8.</para>
        ///     <para xml:lang="zh-CN">没有 BOM 时使用的编码；<see langword="null" /> 表示 UTF-8。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Decoded text; read errors propagate as documented by <see cref="ReadAllBytes"/>.</para>
        ///     <para xml:lang="zh-CN">解码后的文本；读取错误按 <see cref="ReadAllBytes"/> 的说明传播。</para>
        /// </returns>
        public string ReadAllText(string path, Encoding? encoding = null)
        {
            using var stream = new MemoryStream(ReadAllBytes(path), false);
            using var reader = new StreamReader(stream, encoding ?? Encoding.UTF8, true);
            return reader.ReadToEnd();
        }

        /// <summary>
        ///     <para xml:lang="en">Lists resource files in a directory without reading their contents.</para>
        ///     <para xml:lang="zh-CN">列出目录中的资源文件，不读取文件内容。</para>
        /// </summary>
        /// <param name="directory">
        ///     <para xml:lang="en">Relative directory following <see cref="ReadAllBytes"/> path rules; empty means the pack root.</para>
        ///     <para xml:lang="zh-CN">遵循 <see cref="ReadAllBytes"/> 路径规则的相对目录；空字符串表示资源包根目录。</para>
        /// </param>
        /// <param name="recursive">
        ///     <para xml:lang="en">Whether to include files in subdirectories.</para>
        ///     <para xml:lang="zh-CN">是否包含子目录中的文件。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A snapshot of pack-relative paths with forward slashes, deduplicated and sorted ordinally.
        ///         An absent pack prefix yields an empty list. Missing file-system directories and read errors propagate normally.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用正斜线的包内相对路径快照，按序号规则去重并排序。
        ///         资源包中不存在的目录前缀返回空列表；文件系统目录缺失及读取错误正常向外传播。
        ///     </para>
        /// </returns>
        /// <exception cref="ObjectDisposedException">
        ///     <para xml:lang="en">The reader has been disposed.</para>
        ///     <para xml:lang="zh-CN">读取器已释放。</para>
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">The relative directory is invalid.</para>
        ///     <para xml:lang="zh-CN">相对目录无效。</para>
        /// </exception>
        public IReadOnlyList<string> EnumerateFiles(string directory = "", bool recursive = false)
        {
            lock (_sync)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                directory = NormalizePath(directory, true);
                IEnumerable<string> paths;
                if (_sourceKind != SourceKind.Directory)
                {
                    var prefix = directory.Length == 0 ? "" : directory + "/";
                    paths = _sourceKind == SourceKind.PackedFile
                        ? GetPackedFile().Paths
                        : GetZipPaths();
                    paths = paths.Where(path => path.StartsWith(prefix, StringComparison.Ordinal)
                                                && (recursive || !path[prefix.Length..].Contains('/')));
                }
                else
                    paths = Directory.EnumerateFiles(Path.Combine(_sourcePath, directory), "*",
                            recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly)
                        .Select(path => Path.GetRelativePath(_sourcePath, path).Replace('\\', '/'));

                return [.. paths.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Closes the owned archive after any active read completes. Repeated calls have no effect.</para>
        ///     <para xml:lang="zh-CN">等待当前读取结束后关闭持有的归档；重复调用无额外效果。</para>
        /// </summary>
        public void Dispose()
        {
            Task? pendingReads;
            lock (_sync)
            {
                if (!_disposed)
                {
                    _disposed = true;
                    if (_activeReads == 0)
                        CloseSources();
                    else
                        _readersDrained = new(TaskCreationOptions.RunContinuationsAsynchronously);
                }

                pendingReads = _readersDrained?.Task;
            }

            pendingReads?.GetAwaiter().GetResult();
        }

        private string BeginRead(string path)
        {
            lock (_sync)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                path = NormalizePath(path, false);
                switch (_sourceKind)
                {
                    case SourceKind.PackedFile:
                        GetPackedFile();
                        break;
                    case SourceKind.Zip:
                        GetArchive();
                        break;
                }

                _activeReads++;
                return path;
            }
        }

        private void EndRead()
        {
            TaskCompletionSource? drained = null;
            lock (_sync)
            {
                _activeReads--;
                if (_activeReads == 0 && _disposed)
                {
                    CloseSources();
                    drained = _readersDrained;
                }
            }

            drained?.SetResult();
        }

        private void CloseSources()
        {
            _archive?.Dispose();
            _archive = null;
            _packedFile?.Dispose();
            _packedFile = null;
        }

        private string[] GetZipPaths()
        {
            lock (_zipSync)
                return [.. GetArchive().Entries.Where(entry => entry.Name.Length != 0).Select(entry => entry.FullName)];
        }

        private bool ContainsZipEntry(string path)
        {
            lock (_zipSync)
                return GetArchive().GetEntry(path) != null;
        }

        internal static string NormalizePath(string path, bool allowEmpty)
        {
            ArgumentNullException.ThrowIfNull(path);
            if (allowEmpty && path.Length == 0)
                return path;
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            var normalized = path.Replace('\\', '/');
            if (normalized.Contains(':') || normalized.Contains('\0')
                                         || normalized.Split('/').Any(part => part is "" or "." or ".."))
                throw new ArgumentException("Expected a relative resource path without empty or dot segments.",
                    nameof(path));
            return normalized;
        }

        private ZipArchive GetArchive()
        {
            return _archive ??= ZipFile.OpenRead(_sourcePath);
        }

        private PackedFile GetPackedFile()
        {
            return _packedFile ??= new(_sourcePath);
        }

        private enum SourceKind
        {
            Directory,
            Zip,
            PackedFile,
        }

        private sealed class PackedFile : IDisposable
        {
            private const int HeaderSize = 32;
            private const int EntrySize = 32;
            private const int MaxEntries = 100_000;
            private const int MaxIndexBytes = 16 * 1024 * 1024;
            private const int MaxPathBytes = 4096;
            private readonly FileStream _stream;
            private readonly Dictionary<string, Entry> _entries;

            internal PackedFile(string path)
            {
                _stream = new(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 4096,
                    FileOptions.RandomAccess | FileOptions.Asynchronous);
                try
                {
                    _entries = ReadIndex();
                }
                catch
                {
                    _stream.Dispose();
                    throw;
                }
            }

            internal IEnumerable<string> Paths => _entries.Keys;

            internal bool Contains(string path)
            {
                return _entries.ContainsKey(path);
            }

            public void Dispose()
            {
                _stream.Dispose();
            }

            internal byte[] ReadAllBytes(string path)
            {
                var entry = GetEntry(path);
                var stored = new byte[(int)entry.StoredLength];
                var cursor = 0;
                while (cursor < stored.Length)
                {
                    var read = RandomAccess.Read(_stream.SafeFileHandle, stored.AsSpan(cursor), entry.Offset + cursor);
                    if (read == 0)
                        throw new EndOfStreamException($"Truncated RPAK resource: {path}");
                    cursor += read;
                }

                return Decode(stored, entry, path, CancellationToken.None);
            }

            internal async Task<byte[]> ReadAllBytesAsync(string path, CancellationToken cancellationToken)
            {
                var entry = GetEntry(path);
                var stored = new byte[(int)entry.StoredLength];
                var cursor = 0;
                while (cursor < stored.Length)
                {
                    var read = await RandomAccess.ReadAsync(_stream.SafeFileHandle, stored.AsMemory(cursor),
                        entry.Offset + cursor, cancellationToken).ConfigureAwait(false);
                    if (read == 0)
                        throw new EndOfStreamException($"Truncated RPAK resource: {path}");
                    cursor += read;
                }

                if (entry.Codec == 0)
                    return stored;
                return await Task.Run(() => Decode(stored, entry, path, cancellationToken), cancellationToken)
                    .ConfigureAwait(false);
            }

            private Entry GetEntry(string path)
            {
                if (!_entries.TryGetValue(path, out var entry))
                    throw new FileNotFoundException($"Resource not found: {path}", path);
                if (entry.Length > Array.MaxLength || entry.StoredLength > Array.MaxLength)
                    throw new IOException($"Resource exceeds the maximum byte array length: {path}");
                return entry;
            }

            private static byte[] Decode(byte[] stored, Entry entry, string path, CancellationToken cancellationToken)
            {
                if (entry.Codec == 0)
                    return stored;
                using var input = new MemoryStream(stored, false);
                using var decoder = new ZLibStream(input, CompressionMode.Decompress);
                var bytes = new byte[(int)entry.Length];
                var cursor = 0;
                while (cursor < bytes.Length)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var read = decoder.Read(bytes.AsSpan(cursor, Math.Min(64 * 1024, bytes.Length - cursor)));
                    if (read == 0)
                        throw new InvalidDataException($"Truncated compressed RPAK resource: {path}");
                    cursor += read;
                }

                cancellationToken.ThrowIfCancellationRequested();

                if (decoder.ReadByte() != -1)
                    throw new InvalidDataException($"RPAK resource exceeds its declared length: {path}");
                return bytes;
            }

            private Dictionary<string, Entry> ReadIndex()
            {
                if (_stream.Length < HeaderSize)
                    throw new InvalidDataException("Truncated RPAK header.");
                Span<byte> header = stackalloc byte[HeaderSize];
                _stream.ReadExactly(header);
                if (!header[..8].SequenceEqual("RITSUPK\0"u8)
                    || BinaryPrimitives.ReadUInt32LittleEndian(header[8..]) != 1)
                    throw new InvalidDataException("Unsupported RPAK signature or version.");
                var count = BinaryPrimitives.ReadUInt32LittleEndian(header[12..]);
                var indexLength = BinaryPrimitives.ReadUInt64LittleEndian(header[16..]);
                var dataOffset = BinaryPrimitives.ReadUInt64LittleEndian(header[24..]);
                if (count > MaxEntries || indexLength > MaxIndexBytes || indexLength < (ulong)count * EntrySize
                    || dataOffset < HeaderSize + indexLength || dataOffset > (ulong)_stream.Length
                    || dataOffset % 4096 != 0)
                    throw new InvalidDataException("Invalid RPAK index bounds.");
                var index = new byte[(int)indexLength];
                _stream.ReadExactly(index);
                var entries = new Dictionary<string, Entry>((int)count, StringComparer.Ordinal);
                var utf8 = new UTF8Encoding(false, true);
                var cursor = 0;
                for (var i = 0; i < count; i++)
                {
                    if (index.Length - cursor < EntrySize)
                        throw new InvalidDataException("Truncated RPAK entry.");
                    var entry = index.AsSpan(cursor, EntrySize);
                    var pathLength = BinaryPrimitives.ReadUInt32LittleEndian(entry);
                    var codec = BinaryPrimitives.ReadUInt32LittleEndian(entry[4..]);
                    var offset = BinaryPrimitives.ReadUInt64LittleEndian(entry[8..]);
                    var storedLength = BinaryPrimitives.ReadUInt64LittleEndian(entry[16..]);
                    var length = BinaryPrimitives.ReadUInt64LittleEndian(entry[24..]);
                    cursor += EntrySize;
                    if (pathLength is 0 or > MaxPathBytes || pathLength > index.Length - cursor
                                                          || offset < dataOffset || offset > (ulong)_stream.Length
                                                          || storedLength > (ulong)_stream.Length - offset
                                                          || length > long.MaxValue || codec > 1
                                                          || (codec == 0 && storedLength != length))
                        throw new InvalidDataException("Invalid RPAK entry bounds.");
                    string name;
                    try
                    {
                        name = utf8.GetString(index, cursor, (int)pathLength);
                        if (NormalizePath(name, false) != name)
                            throw new InvalidDataException("RPAK paths must use forward slashes.");
                    }
                    catch (ArgumentException exception)
                    {
                        throw new InvalidDataException("Invalid RPAK resource path.", exception);
                    }

                    if (!entries.TryAdd(name, new((long)offset, (long)storedLength, (long)length, codec)))
                        throw new InvalidDataException($"Duplicate RPAK resource path: {name}");
                    cursor += (int)pathLength;
                }

                if (cursor != index.Length)
                    throw new InvalidDataException("Unexpected trailing RPAK index data.");
                return entries;
            }

            private readonly record struct Entry(long Offset, long StoredLength, long Length, uint Codec);
        }
    }
}

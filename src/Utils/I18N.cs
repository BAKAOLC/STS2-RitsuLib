using System.Collections;
using System.Collections.ObjectModel;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Godot;
using MegaCrit.Sts2.Core.Localization;

namespace STS2RitsuLib.Utils
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Loads merged JSON translation dictionaries from resource packs, the file system, embedded resources, and PCK
    ///         paths, reacting to game locale changes when possible.
    ///     </para>
    ///     <para xml:lang="zh-CN">从资源包、文件系统、嵌入资源和 PCK 路径加载并合并 JSON 翻译字典，并在可行时响应游戏语言切换。</para>
    /// </summary>
    public class I18N : IDisposable, IEnumerable<KeyValuePair<string, string>>
    {
        private readonly string? _fallbackLanguage;
        private readonly string? _assetFolder;
        private readonly bool _useFrameworkLanguage;
        private readonly ResourcePack? _resourcePack;
        private readonly string[] _fsFolders;
        private readonly string _instanceName;
        private readonly string[] _pckFolders;
        private readonly Assembly _resourceAssembly;
        private readonly string[] _resourceFolders;
        private readonly Lock _loadedPublishLock = new();
        private IReadOnlyList<string>? _availableLanguagesCache;
        private int _disposed;
        private LoadedTranslations _loaded = LoadedTranslations.Empty;
        private long _loadedVersion;
        private long _nextLoadOrder;
        private long _publishedLoadOrder;
        private bool _registeredInLocaleHub;

        /// <summary>
        ///     <para xml:lang="en">Creates an instance, optionally wiring locale change subscription when sources are configured.</para>
        ///     <para xml:lang="zh-CN">创建实例；当配置了翻译来源时，可自动接入语言切换订阅。</para>
        /// </summary>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         This overload falls back from non-English languages to <c>eng</c>, matching the game's
        ///         <c>LocTable</c> fallback behavior.
        ///     </para>
        ///     <para xml:lang="zh-CN">此重载会让非英语语言回退到 <c>eng</c>，与游戏 <c>LocTable</c> 的回退行为一致。</para>
        /// </remarks>
        /// <param name="instanceName">
        ///     <para xml:lang="en">Optional diagnostic name used in log messages; <see langword="null" /> defaults to <c>I18N</c>.</para>
        ///     <para xml:lang="zh-CN">日志消息中使用的可选诊断名称；为 <see langword="null" /> 时默认使用 <c>I18N</c>。</para>
        /// </param>
        /// <param name="fsFolders">
        ///     <para xml:lang="en">Optional filesystem directories searched for <c>&lt;lang&gt;.json</c> files, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">用于查找 <c>&lt;lang&gt;.json</c> 文件的可选文件系统目录列表，或 <see langword="null" />。</para>
        /// </param>
        /// <param name="resourceFolders">
        ///     <para xml:lang="en">
        ///         Optional embedded-resource namespace prefixes searched in <paramref name="resourceAssembly" />, or
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">在 <paramref name="resourceAssembly" /> 中查找嵌入资源的可选命名空间前缀列表，或 <see langword="null" />。</para>
        /// </param>
        /// <param name="pckFolders">
        ///     <para xml:lang="en">Optional Godot PCK directories searched for <c>&lt;lang&gt;.json</c> files, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">用于查找 <c>&lt;lang&gt;.json</c> 文件的可选 Godot PCK 目录列表，或 <see langword="null" />。</para>
        /// </param>
        /// <param name="resourceAssembly">
        ///     <para xml:lang="en">
        ///         Assembly containing embedded translation resources; <see langword="null" /> uses the calling assembly.
        ///     </para>
        ///     <para xml:lang="zh-CN">包含嵌入翻译资源的程序集；为 <see langword="null" /> 时使用调用方程序集。</para>
        /// </param>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public I18N(string? instanceName = null,
            string[]? fsFolders = null,
            string[]? resourceFolders = null,
            string[]? pckFolders = null,
            Assembly? resourceAssembly = null)
            : this(instanceName, fsFolders, resourceFolders, pckFolders,
                resourceAssembly ?? Assembly.GetCallingAssembly(), null)
        {
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates an instance with an explicit fallback language when
        ///         <paramref name="fallbackLanguage" /> is non-blank.
        ///     </para>
        ///     <para xml:lang="zh-CN">创建实例；<paramref name="fallbackLanguage" /> 非空白时将其用作显式回退语言。</para>
        /// </summary>
        /// <param name="instanceName">
        ///     <para xml:lang="en">Optional diagnostic name used in log messages; <see langword="null" /> defaults to <c>I18N</c>.</para>
        ///     <para xml:lang="zh-CN">日志消息中使用的可选诊断名称；为 <see langword="null" /> 时默认使用 <c>I18N</c>。</para>
        /// </param>
        /// <param name="fsFolders">
        ///     <para xml:lang="en">Optional filesystem directories searched for <c>&lt;lang&gt;.json</c> files, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">用于查找 <c>&lt;lang&gt;.json</c> 文件的可选文件系统目录列表，或 <see langword="null" />。</para>
        /// </param>
        /// <param name="resourceFolders">
        ///     <para xml:lang="en">
        ///         Optional embedded-resource namespace prefixes searched in <paramref name="resourceAssembly" />, or
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">在 <paramref name="resourceAssembly" /> 中查找嵌入资源的可选命名空间前缀列表，或 <see langword="null" />。</para>
        /// </param>
        /// <param name="pckFolders">
        ///     <para xml:lang="en">Optional Godot PCK directories searched for <c>&lt;lang&gt;.json</c> files, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">用于查找 <c>&lt;lang&gt;.json</c> 文件的可选 Godot PCK 目录列表，或 <see langword="null" />。</para>
        /// </param>
        /// <param name="resourceAssembly">
        ///     <para xml:lang="en">
        ///         Assembly containing embedded translation resources; <see langword="null" /> uses the calling assembly.
        ///     </para>
        ///     <para xml:lang="zh-CN">包含嵌入翻译资源的程序集；为 <see langword="null" /> 时使用调用方程序集。</para>
        /// </param>
        /// <param name="fallbackLanguage">
        ///     <para xml:lang="en">
        ///         Explicit fallback language code, or <see langword="null" />/whitespace to use the default <c>eng</c>
        ///         fallback.
        ///     </para>
        ///     <para xml:lang="zh-CN">显式回退语言代码；为 <see langword="null" /> 或空白时使用默认的 <c>eng</c> 回退。</para>
        /// </param>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public I18N(string? instanceName,
            string[]? fsFolders,
            string[]? resourceFolders,
            string[]? pckFolders,
            Assembly? resourceAssembly,
            string? fallbackLanguage)
            : this(instanceName, fsFolders, resourceFolders, pckFolders,
                resourceAssembly ?? Assembly.GetCallingAssembly(), fallbackLanguage, null, null)
        {
        }

        private I18N(string? instanceName, string[]? fsFolders, string[]? resourceFolders,
            string[]? pckFolders, Assembly resourceAssembly, string? fallbackLanguage, string? assetFolder,
            ResourcePack? resourcePack, bool useFrameworkLanguage = false)
        {
            _useFrameworkLanguage = useFrameworkLanguage;
            _assetFolder = assetFolder;
            _resourcePack = resourcePack;
            _instanceName = instanceName ?? "I18N";
            _resourceFolders = resourceFolders?.Where(f => !string.IsNullOrWhiteSpace(f)).ToArray() ?? [];
            _fsFolders = fsFolders?.Where(f => !string.IsNullOrWhiteSpace(f)).ToArray() ?? [];
            _pckFolders = pckFolders?.Where(f => !string.IsNullOrWhiteSpace(f)).ToArray() ?? [];
            _resourceAssembly = resourceAssembly;
            _fallbackLanguage = string.IsNullOrWhiteSpace(fallbackLanguage)
                ? null
                : NormalizeLanguageCode(fallbackLanguage);

            if (_resourceFolders.Length == 0 && _fsFolders.Length == 0 && _pckFolders.Length == 0 &&
                _assetFolder == null)
                RitsuLibFramework.Logger.Warn($"[{_instanceName}] Initialized with no translation sources");
            else
                Initialize();
        }

        internal bool IsDisposed => Volatile.Read(ref _disposed) != 0;

        internal static I18N CreateForAssets(string instanceName, string folder)
        {
            return new(instanceName, null, null, null, typeof(I18N).Assembly, null,
                ResourcePack.NormalizePath(folder, true), RitsuAssetStore.Pack, useFrameworkLanguage: true);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates localization backed by language-code JSON files in a resource pack, with normal locale
        ///         subscription and fallback behavior. Translation read failures are logged and use the usual fallback.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         从资源包内以语言代码命名的 JSON 文件创建本地化实例，使用常规语言订阅与回退行为。
        ///         翻译读取失败时记录错误并按常规逻辑回退。
        ///     </para>
        /// </summary>
        /// <param name="resourcePack">
        ///     <para xml:lang="en">
        ///         Caller-owned pack that must outlive this <see cref="I18N" /> instance; <see cref="I18N" /> never
        ///         disposes it.
        ///     </para>
        ///     <para xml:lang="zh-CN">由调用方持有的资源包，其生命周期必须覆盖此 <see cref="I18N" /> 实例；<see cref="I18N" /> 不会释放它。</para>
        /// </param>
        /// <param name="folder">
        ///     <para xml:lang="en">Relative directory containing files such as <c>eng.json</c>; empty selects the pack root.</para>
        ///     <para xml:lang="zh-CN">包含 <c>eng.json</c> 等文件的相对目录；空字符串表示资源包根目录。</para>
        /// </param>
        /// <param name="instanceName">
        ///     <para xml:lang="en">Diagnostic name used in log messages; <see langword="null" /> defaults to <c>I18N</c>.</para>
        ///     <para xml:lang="zh-CN">日志中的实例名称；为 <see langword="null" /> 时默认使用 <c>I18N</c>。</para>
        /// </param>
        /// <param name="fallbackLanguage">
        ///     <para xml:lang="en">Optional fallback language; blank uses the normal English fallback.</para>
        ///     <para xml:lang="zh-CN">可选回退语言；空白时使用常规英语回退。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A new caller-owned localization instance; cached translations refresh on locale change or
        ///         <see cref="ForceReload" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">由调用方持有的新本地化实例；缓存翻译在语言变更或调用 <see cref="ForceReload" /> 时刷新。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="resourcePack" /> or <paramref name="folder" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="resourcePack" /> 或 <paramref name="folder" /> 为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">The folder is not a valid resource-relative path.</para>
        ///     <para xml:lang="zh-CN">目录不是有效的资源相对路径。</para>
        /// </exception>
        public static I18N FromResourcePack(ResourcePack resourcePack, string folder = "", string? instanceName = null,
            string? fallbackLanguage = null)
        {
            ArgumentNullException.ThrowIfNull(resourcePack);
            folder = ResourcePack.NormalizePath(folder, true);
            return new(instanceName, null, null, null, typeof(I18N).Assembly, fallbackLanguage, folder, resourcePack);
        }

        /// <summary>
        ///     <para xml:lang="en">Releases subscriptions and clears loaded translations.</para>
        ///     <para xml:lang="zh-CN">释放订阅并清空已经加载的翻译。</para>
        /// </summary>
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;

            InvokeDisposedSafely();
            TryUnsubscribe();
            Volatile.Write(ref _loaded, LoadedTranslations.Empty);
            Disposed = null;
            InternalChanged = null;
            Changed = null;
            RitsuLibFramework.Logger.Info($"[{_instanceName}] Instance disposed and resources released");
            GC.SuppressFinalize(this);
        }

        /// <summary>
        ///     <para xml:lang="en">Enumerates the current merged translations as key-value pairs.</para>
        ///     <para xml:lang="zh-CN">以键值对形式枚举当前已合并的翻译。</para>
        /// </summary>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         Enumeration uses a snapshot copy to avoid collection-modified exceptions if a reload occurs
        ///         during iteration.
        ///     </para>
        ///     <para xml:lang="zh-CN">枚举使用快照副本，避免迭代期间重新加载翻译造成集合已修改异常。</para>
        /// </remarks>
        /// <returns>
        ///     <para xml:lang="en">An enumerator over a snapshot of the current merged translation entries.</para>
        ///     <para xml:lang="zh-CN">遍历当前已合并翻译条目快照的枚举器。</para>
        /// </returns>
        public IEnumerator<KeyValuePair<string, string>> GetEnumerator()
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            var loaded = GetLoadedTranslations();
            return loaded.Translations.ToArray().AsEnumerable().GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        internal event Action<I18N>? Disposed;

        internal event Action? InternalChanged;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Raised after translations are reloaded, including explicit <see cref="ForceReload" /> calls,
        ///         subscribed locale-change notifications, and lazily detected locale changes.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         翻译重新加载后触发，包括显式调用 <see cref="ForceReload" />、已订阅的语言变化通知，以及延迟检测到的语言变化。
        ///     </para>
        /// </summary>
        public event Action? Changed;

        /// <summary>
        ///     <para xml:lang="en">Returns the translation for <paramref name="key" /> or <paramref name="fallback" /> if missing.</para>
        ///     <para xml:lang="zh-CN">返回 <paramref name="key" /> 的翻译；缺失时返回 <paramref name="fallback" />。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Case-insensitive translation key to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的不区分大小写翻译键。</para>
        /// </param>
        /// <param name="fallback">
        ///     <para xml:lang="en">Fallback text returned when <paramref name="key" /> is not present.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="key" /> 不存在时返回的回退文本。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The localized string for <paramref name="key" />, or <paramref name="fallback" /> if absent.</para>
        ///     <para xml:lang="zh-CN"><paramref name="key" /> 对应的本地化文本；若不存在则返回 <paramref name="fallback" />。</para>
        /// </returns>
        public string Get(string key, string fallback)
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            return GetLoadedTranslations().Translations.GetValueOrDefault(key) ?? fallback;
        }

        internal string GetPublishedOrFallback(string key, string fallback)
        {
            if (IsDisposed)
                return fallback;

            return Volatile.Read(ref _loaded).Translations.GetValueOrDefault(key) ?? fallback;
        }

        /// <summary>
        ///     <para xml:lang="en">Attempts to look up the translation for <paramref name="key" /> in the current merged dictionary.</para>
        ///     <para xml:lang="zh-CN">尝试在当前合并字典中查找 <paramref name="key" /> 对应的翻译。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Case-insensitive translation key to look up.</para>
        ///     <para xml:lang="zh-CN">要查找的不区分大小写翻译键。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the translated text; otherwise,
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">此方法返回 <see langword="true" /> 时接收对应的翻译文本；否则为 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en"><see langword="true" /> when <paramref name="key" /> exists; otherwise, <see langword="false" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="key" /> 存在时返回 <see langword="true" />，否则返回 <see langword="false" />。</para>
        /// </returns>
        public bool TryGet(string key, out string value)
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            return GetLoadedTranslations().Translations.TryGetValue(key, out value!);
        }

        /// <summary>
        ///     <para xml:lang="en">Determines whether <paramref name="key" /> exists in the current merged dictionary.</para>
        ///     <para xml:lang="zh-CN">判断 <paramref name="key" /> 是否存在于当前合并字典中。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Case-insensitive translation key to test.</para>
        ///     <para xml:lang="zh-CN">要检查的不区分大小写翻译键。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when <paramref name="key" /> is present in either the current language or its
        ///         fallback; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN"><paramref name="key" /> 存在于当前语言或回退语言中时返回 <see langword="true" />，否则返回 <see langword="false" />。</para>
        /// </returns>
        public bool ContainsKey(string key)
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            return GetLoadedTranslations().Translations.ContainsKey(key);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Determines whether <paramref name="key" /> exists in the current language before fallback
        ///         language entries are considered.
        ///     </para>
        ///     <para xml:lang="zh-CN">判断在考虑回退语言条目前，<paramref name="key" /> 是否已存在于当前语言中。</para>
        /// </summary>
        /// <param name="key">
        ///     <para xml:lang="en">Case-insensitive translation key to test.</para>
        ///     <para xml:lang="zh-CN">要检查的不区分大小写翻译键。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> when <paramref name="key" /> was loaded from the primary language; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN"><paramref name="key" /> 由主语言加载时返回 <see langword="true" />，否则返回 <see langword="false" />。</para>
        /// </returns>
        public bool ContainsLocalKey(string key)
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            return GetLoadedTranslations().LocalKeys.Contains(key);
        }

        /// <summary>
        ///     <para xml:lang="en">Returns a stable snapshot view of the current merged translations.</para>
        ///     <para xml:lang="zh-CN">返回当前合并翻译的稳定快照视图。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">A read-only dictionary representing the currently loaded merged translations.</para>
        ///     <para xml:lang="zh-CN">表示当前已加载合并翻译的只读字典视图。</para>
        /// </returns>
        public IReadOnlyDictionary<string, string> Snapshot()
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            return new ReadOnlyDictionary<string, string>(GetLoadedTranslations().Translations);
        }

        /// <summary>
        ///     <para xml:lang="en">Enumerates translation keys in the current merged dictionary.</para>
        ///     <para xml:lang="zh-CN">枚举当前合并字典中的翻译键。</para>
        /// </summary>
        /// <param name="prefix">
        ///     <para xml:lang="en">
        ///         When non-blank, limits results to keys beginning with this prefix using ordinal
        ///         case-insensitive comparison.
        ///     </para>
        ///     <para xml:lang="zh-CN">非空白时，仅返回以此输入前缀开头的键，比较时按序号忽略大小写。</para>
        /// </param>
        /// <param name="orderByKey">
        ///     <para xml:lang="en">When <see langword="true" />, keys are ordered with ordinal case-insensitive comparison.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时，按键名以序号忽略大小写排序。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Matching translation keys from the current merged dictionary.</para>
        ///     <para xml:lang="zh-CN">当前合并字典中符合条件的翻译键序列。</para>
        /// </returns>
        public IEnumerable<string> EnumerateKeys(string? prefix = null, bool orderByKey = true)
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            var loaded = GetLoadedTranslations();

            IEnumerable<string> keys = loaded.Translations.Keys;
            if (!string.IsNullOrWhiteSpace(prefix))
                keys = keys.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

            return orderByKey
                ? keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase)
                : keys;
        }

        /// <summary>
        ///     <para xml:lang="en">Returns all keys from the current merged dictionary as a new list, optionally sorted.</para>
        ///     <para xml:lang="zh-CN">将当前合并字典中的全部键作为新列表返回，并可选择排序。</para>
        /// </summary>
        /// <param name="orderByKey">
        ///     <para xml:lang="en">When <see langword="true" />, sorts the returned keys using ordinal case-insensitive order.</para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时，按序号忽略大小写对返回的键进行排序。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A new list containing all keys in the current merged dictionary.</para>
        ///     <para xml:lang="zh-CN">包含当前合并字典中全部键的新列表。</para>
        /// </returns>
        public IReadOnlyList<string> GetAllKeys(bool orderByKey = true)
        {
            return [.. EnumerateKeys(null, orderByKey)];
        }

        /// <summary>
        ///     <para xml:lang="en">Returns known language codes discoverable from configured sources.</para>
        ///     <para xml:lang="zh-CN">返回可从已配置来源中发现的已知语言代码。</para>
        /// </summary>
        /// <param name="useCache">
        ///     <para xml:lang="en">
        ///         When <see langword="true" />, returns the cached discovery list if already populated; when
        ///         <see langword="false" />, rescans all configured sources.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <see langword="true" /> 时复用已缓存的发现列表；为 <see langword="false" /> 时重新扫描所有已配置来源。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Sorted distinct normalized language codes discovered across configured sources.</para>
        ///     <para xml:lang="zh-CN">从已配置来源发现的去重排序规范化语言代码列表。</para>
        /// </returns>
        public IReadOnlyList<string> EnumerateAvailableLanguages(bool useCache = true)
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);

            if (useCache && _availableLanguagesCache != null)
                return _availableLanguagesCache;

            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (_assetFolder != null)
                foreach (var path in _resourcePack!.EnumerateFiles(_assetFolder))
                    if (path.EndsWith(".json", StringComparison.Ordinal))
                        set.Add(NormalizeLanguageCode(Path.GetFileNameWithoutExtension(path)));

            foreach (var folder in _fsFolders)
            foreach (var lang in EnumerateJsonLanguagesInFolder(folder))
                set.Add(lang);

            foreach (var folder in _pckFolders)
            foreach (var lang in EnumerateJsonLanguagesInFolder(folder))
                set.Add(lang);

            foreach (var res in _resourceFolders)
            foreach (var lang in EnumerateEmbeddedLanguages(res))
                set.Add(lang);

            var list = set
                .Select(NormalizeLanguageCode)
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(s => s, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            _availableLanguagesCache = list;
            return list;
        }

        /// <summary>
        ///     <para xml:lang="en">Reloads translations for the current resolved language and raises <see cref="Changed" />.</para>
        ///     <para xml:lang="zh-CN">重新加载当前解析语言的翻译，并触发 <see cref="Changed" />。</para>
        /// </summary>
        public void ForceReload()
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            var loadOrder = Interlocked.Increment(ref _nextLoadOrder);
            var language = ResolveLanguage();
            var loaded = LoadTranslations(language);
            if (!TryPublishLoadedTranslations(loadOrder, loaded, out var published))
                return;
            _availableLanguagesCache = null;
            RitsuLibFramework.Logger.Debug(
                $"[{_instanceName}] Successfully reloaded translations for language '{language}' ({published.Translations.Count} entries)");
            BroadcastChange();
        }

        internal long LoadedVersion => Volatile.Read(ref _loaded).Version;

        internal static void EnsureLocaleHubAttached()
        {
            try
            {
                var instance = LocManager.Instance;
                // ReSharper disable once ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
                if (instance != null)
                    LocaleChangeHub.EnsureManagerSubscribed(instance);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Debug(
                    $"[I18N] Deferred locale hub attachment until LocManager is ready: {ex.Message}");
            }
        }

        internal (Dictionary<string, string> Local, Dictionary<string, string> Fallback, long Version)
            CaptureLocTableData()
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            var loaded = GetLoadedTranslations();
            var local = new Dictionary<string, string>(loaded.LocalKeys.Count, StringComparer.OrdinalIgnoreCase);
            var fallback = new Dictionary<string, string>(
                loaded.Translations.Count - loaded.LocalKeys.Count,
                StringComparer.OrdinalIgnoreCase);

            foreach (var (key, value) in loaded.Translations)
                if (loaded.LocalKeys.Contains(key))
                    local.Add(key, value);
                else
                    fallback.Add(key, value);

            return (local, fallback, loaded.Version);
        }

        private void Initialize()
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            ForceReload();
            TrySubscribe();
        }

        private void TrySubscribe()
        {
            if (IsDisposed) return;

            try
            {
                var instance = LocManager.Instance;
                // ReSharper disable once ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
                if (instance == null)
                {
                    RitsuLibFramework.Logger.Debug(
                        $"[{_instanceName}] LocManager not available, will detect language changes lazily");
                    return;
                }

                if (LocaleChangeHub.EnsureSubscribed(instance, this))
                    RitsuLibFramework.Logger.Info($"[{_instanceName}] Subscribed to locale change notifications");
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn(
                    $"[{_instanceName}] Unable to subscribe to locale changes, falling back to lazy detection: {ex.Message}");
            }
        }

        private void TryUnsubscribe()
        {
            if (LocaleChangeHub.Unregister(this))
                RitsuLibFramework.Logger.Info(
                    $"[{_instanceName}] Successfully unsubscribed from locale change notifications");
        }

        private void BroadcastChange()
        {
            InvokeActionHandlersSafely(InternalChanged, "internal change");
            InvokeActionHandlersSafely(Changed, "change");
        }

        private void InvokeActionHandlersSafely(Action? handlers, string kind)
        {
            if (handlers == null)
                return;

            foreach (var entry in handlers.GetInvocationList())
            {
                if (IsDisposed)
                    return;

                try
                {
                    ((Action)entry).Invoke();
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    RitsuLibFramework.Logger.ErrorNoTrace(
                        $"[{_instanceName}] Error in {kind} subscriber: {ex}");
                }
            }
        }

        private void InvokeDisposedSafely()
        {
            var handlers = Disposed;
            if (handlers == null)
                return;

            foreach (var entry in handlers.GetInvocationList())
                try
                {
                    ((Action<I18N>)entry).Invoke(this);
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    RitsuLibFramework.Logger.ErrorNoTrace(
                        $"[{_instanceName}] Error in dispose subscriber: {ex}");
                }
        }

        private void OnLocaleChanged()
        {
            if (IsDisposed) return;
            var language = ResolveLanguage();
            RitsuLibFramework.Logger.Info(
                $"[{_instanceName}] Locale change detected, switching to language: {language}");
            ForceReload();
        }

        private LoadedTranslations GetLoadedTranslations()
        {
            EnsureLoaded();
            return Volatile.Read(ref _loaded);
        }

        internal void EnsureLoaded()
        {
            if (IsDisposed) return;
            TrySubscribe();
            if (IsDisposed) return;

            var language = ResolveLanguage();
            var current = Volatile.Read(ref _loaded);
            if (string.Equals(current.Language, language, StringComparison.OrdinalIgnoreCase)) return;

            var loadOrder = Interlocked.Increment(ref _nextLoadOrder);
            language = ResolveLanguage();
            current = Volatile.Read(ref _loaded);
            if (string.Equals(current.Language, language, StringComparison.OrdinalIgnoreCase)) return;

            var loaded = LoadTranslations(language);
            if (!TryPublishLoadedTranslations(loadOrder, loaded, out var published))
                return;
            RitsuLibFramework.Logger.Debug(
                $"[{_instanceName}] Successfully loaded translations for language '{language}' ({published.Translations.Count} entries)");
            BroadcastChange();
        }

        private bool TryPublishLoadedTranslations(
            long loadOrder,
            LoadedTranslations loaded,
            out LoadedTranslations published)
        {
            lock (_loadedPublishLock)
            {
                if (IsDisposed || loadOrder < _publishedLoadOrder)
                {
                    published = null!;
                    return false;
                }

                _publishedLoadOrder = loadOrder;
                var version = ++_loadedVersion;
                published = loaded with { Version = version };
                Volatile.Write(ref _loaded, published);
                return true;
            }
        }

        private LoadedTranslations LoadTranslations(string language)
        {
            var merged = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var localKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var sourceCount = 0;
            var primarySourceCount = 0;
            var fallbackSourceCount = 0;
            string? fallbackLanguage = null;

            foreach (var step in ResolveLanguageLoadSteps(language))
            {
                if (!step.IsPrimary)
                    fallbackLanguage = step.Language;

                if (_assetFolder != null)
                {
                    var dictionary = TryLoadAssetTranslations(_assetFolder, step.Language);
                    if (dictionary is { Count: > 0 })
                    {
                        MergeTranslations(dictionary, step.IsPrimary);
                        sourceCount++;
                        CountSource(step.IsPrimary);
                    }
                }

                foreach (var folder in _fsFolders)
                {
                    var path = $"{folder}/{step.Language}.json";
                    var dictionary = TryLoadFromFileSystem(path);
                    if (dictionary is not { Count: > 0 }) continue;

                    var newKeys = MergeTranslations(dictionary, step.IsPrimary);
                    sourceCount++;
                    CountSource(step.IsPrimary);
                    RitsuLibFramework.Logger.Debug(
                        $"[{_instanceName}] Merged {DescribeLoadStep(step)} from FS: {path} ({dictionary.Count} entries, {newKeys} new)");
                }

                foreach (var res in _resourceFolders)
                {
                    var dictionary = TryLoadEmbedded(res, step.Language);
                    if (dictionary is not { Count: > 0 }) continue;

                    var newKeys = MergeTranslations(dictionary, step.IsPrimary);
                    sourceCount++;
                    CountSource(step.IsPrimary);
                    RitsuLibFramework.Logger.Debug(
                        $"[{_instanceName}] Merged {DescribeLoadStep(step)} from embedded: {res}.{step.Language}.json ({dictionary.Count} entries, {newKeys} new)");
                }

                foreach (var res in _pckFolders)
                {
                    var path = $"{res}/{step.Language}.json";
                    var dictionary = TryLoadFromPck(path);
                    if (dictionary is not { Count: > 0 }) continue;

                    var newKeys = MergeTranslations(dictionary, step.IsPrimary);
                    sourceCount++;
                    CountSource(step.IsPrimary);
                    RitsuLibFramework.Logger.Debug(
                        $"[{_instanceName}] Merged {DescribeLoadStep(step)} from PCK: {path} ({dictionary.Count} entries, {newKeys} new)");
                }
            }

            if (merged.Count == 0)
                RitsuLibFramework.Logger.Warn($"[{_instanceName}] No translations found for '{language}'");
            else
                RitsuLibFramework.Logger.Info(
                    $"[{_instanceName}] Loaded translations: language='{NormalizeLanguageCode(language)}', " +
                    $"fallback='{fallbackLanguage ?? "<none>"}', entries={merged.Count}, local={localKeys.Count}, " +
                    $"fallbackEntries={merged.Count - localKeys.Count}, sources={sourceCount} " +
                    $"(local={primarySourceCount}, fallback={fallbackSourceCount})");

            return new(0, language, merged, localKeys);

            void CountSource(bool isPrimary)
            {
                if (isPrimary)
                    primarySourceCount++;
                else
                    fallbackSourceCount++;
            }

            int MergeTranslations(IReadOnlyDictionary<string, string> dictionary, bool isPrimary)
            {
                var newKeys = 0;
                foreach (var kvp in dictionary)
                {
                    if (isPrimary)
                        localKeys.Add(kvp.Key);
                    if (merged.TryAdd(kvp.Key, kvp.Value))
                        newKeys++;
                }

                return newKeys;
            }
        }

        private IEnumerable<LanguageLoadStep> ResolveLanguageLoadSteps(string language)
        {
            var normalizedLanguage = NormalizeLanguageCode(language);
            yield return new(normalizedLanguage, true);

            var fallback = ResolveFallbackLanguage(normalizedLanguage);
            if (!string.IsNullOrWhiteSpace(fallback) &&
                !string.Equals(normalizedLanguage, fallback, StringComparison.OrdinalIgnoreCase))
                yield return new(fallback, false);
        }

        private string? ResolveFallbackLanguage(string language)
        {
            if (_fallbackLanguage != null)
                return _fallbackLanguage;

            return string.Equals(language, "eng", StringComparison.OrdinalIgnoreCase) ? null : "eng";
        }

        private static string DescribeLoadStep(LanguageLoadStep step)
        {
            return step.IsPrimary ? "current language" : $"fallback language '{step.Language}'";
        }

        private static IReadOnlyList<string> EnumerateJsonLanguagesInFolder(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) return [];

            var list = new List<string>();
            try
            {
                using var dir = DirAccess.Open(folder);
                if (dir == null) return [];

                list.AddRange(from file in dir.GetFiles()
                    where file.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
                    select file[..^5]
                    into name
                    where !string.IsNullOrWhiteSpace(name)
                    select name);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return [];
            }

            return list;
        }

        private IReadOnlyList<string> EnumerateEmbeddedLanguages(string resourceFolder)
        {
            if (string.IsNullOrWhiteSpace(resourceFolder)) return [];

            string[]? names;
            try
            {
                names = _resourceAssembly.GetManifestResourceNames();
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return [];
            }

            var prefix = resourceFolder + ".";

            return
            [
                .. from name in names
                where name.StartsWith(prefix, StringComparison.Ordinal)
                where name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
                select name[prefix.Length..^5]
                into core
                let dot = core.IndexOf('.')
                where dot < 0
                where !string.IsNullOrWhiteSpace(core)
                select core,
            ];
        }

        private Dictionary<string, string>? TryLoadEmbedded(string resourceFolder, string language)
        {
            var resourceName = $"{resourceFolder}.{language}.json";

            try
            {
                using var stream = _resourceAssembly.GetManifestResourceStream(resourceName);
                if (stream == null)
                {
                    RitsuLibFramework.Logger.Debug(
                        $"[{_instanceName}] Embedded resource not found: '{resourceName}' in assembly '{_resourceAssembly.GetName().Name}'");
                    return null;
                }

                var translations = JsonSerializer.Deserialize<Dictionary<string, string>>(stream);

                if (translations != null) return translations;
                RitsuLibFramework.Logger.ErrorNoTrace(
                    $"[{_instanceName}] Deserialization resulted in null object for embedded resource '{resourceName}'");
                return null;
            }
            catch (JsonException ex)
            {
                RitsuLibFramework.Logger.ErrorNoTrace(
                    $"[{_instanceName}] JSON parsing error in embedded resource '{resourceName}': {ex.Message}");
                return null;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.ErrorNoTrace(
                    $"[{_instanceName}] Unexpected error loading embedded resource '{resourceName}': {ex.Message}");
                return null;
            }
        }


        private Dictionary<string, string>? TryLoadAssetTranslations(string folder, string language)
        {
            var path = folder.Length == 0 ? $"{language}.json" : $"{folder}/{language}.json";
            try
            {
                if (!_resourcePack!.Contains(path))
                {
                    RitsuLibFramework.Logger.Debug($"[{_instanceName}] Translation asset not found: '{path}'");
                    return null;
                }

                return JsonSerializer.Deserialize<Dictionary<string, string>>(_resourcePack!.ReadAllText(path));
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.ErrorNoTrace(
                    $"[{_instanceName}] Could not load translation asset '{path}': {ex.Message}");
                return null;
            }
        }

        private Dictionary<string, string>? TryLoadFromPck(string path)
        {
            var result = FileOperations.ReadJson<Dictionary<string, string>>(path, null, _instanceName);
            if (!result.Success || result.Data == null) return null;
            return result.Data;
        }

        private Dictionary<string, string>? TryLoadFromFileSystem(string path)
        {
            if (!FileOperations.FileExists(path))
            {
                RitsuLibFramework.Logger.Debug($"[{_instanceName}] FS file not found: '{path}'");
                return null;
            }

            var result = FileOperations.ReadJson<Dictionary<string, string>>(path, null, _instanceName);
            if (!result.Success || result.Data == null) return null;
            return result.Data;
        }

        private string ResolveLanguage()
        {
            if (_useFrameworkLanguage && RitsuModuleLocalization.LanguageOverride is { } language)
                return language;

            return ResolveCurrentLanguageCode();
        }

        /// <summary>
        ///     <para xml:lang="en">Resolves the current game locale to a normalized language code.</para>
        ///     <para xml:lang="zh-CN">将当前游戏语言设置解析为规范化语言代码。</para>
        /// </summary>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         Resolution tries <c>LocManager.Instance.Language</c> first, then
        ///         <see cref="TranslationServer.GetLocale" />. Regional locales from Godot (e.g. <c>en_CN</c>,
        ///         <c>de_AT</c>, <c>zh_Hans_CN</c>) map to their matching RitsuLib language code. Other values follow
        ///         <see cref="NormalizeLanguageCode" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         解析会先尝试 <c>LocManager.Instance.Language</c>，再尝试
        ///         <see cref="TranslationServer.GetLocale" />。Godot 返回的带区域后缀语言代码（如 <c>en_CN</c>、
        ///         <c>de_AT</c>、<c>zh_Hans_CN</c>）会映射到对应的 RitsuLib 语言代码，其他值由
        ///         <see cref="NormalizeLanguageCode" /> 规范化。
        ///     </para>
        /// </remarks>
        /// <returns>
        ///     <para xml:lang="en">Normalized language code for the active game locale, defaulting to <c>eng</c>.</para>
        ///     <para xml:lang="zh-CN">当前游戏区域对应的规范化语言代码，默认回退为 <c>eng</c>。</para>
        /// </returns>
        public static string ResolveCurrentLanguageCode()
        {
            string? language = null;
            try
            {
                var instance = LocManager.Instance;
                // ReSharper disable once ConditionalAccessQualifierIsNonNullableAccordingToAPIContract
                language = instance?.Language;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                // Silently ignore LocManager access errors
            }

            if (!string.IsNullOrWhiteSpace(language)) return NormalizeLanguageCode(language);

            try
            {
                language = TranslationServer.GetLocale();
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                // Silently ignore TranslationServer access errors
            }

            return ResolveGodotLocaleFallback(language);
        }

        private static string ResolveGodotLocaleFallback(string? language)
        {
            var locale = NormalizeLanguageCode(language);
            var separatorIndex = locale.IndexOf('_');
            if (separatorIndex <= 0)
                return locale;

            if (locale.StartsWith("zh_hant_", StringComparison.Ordinal) ||
                locale.StartsWith("zh_tw_", StringComparison.Ordinal) ||
                locale.StartsWith("zh_hk_", StringComparison.Ordinal) ||
                locale.StartsWith("zh_mo_", StringComparison.Ordinal))
                return "zht";

            if (locale.StartsWith("zh_hans_", StringComparison.Ordinal) ||
                locale.StartsWith("zh_cn_", StringComparison.Ordinal) ||
                locale.StartsWith("zh_sg_", StringComparison.Ordinal))
                return "zhs";

            if (locale.StartsWith("es_es_", StringComparison.Ordinal))
                return "spa";

            var primary = locale[..separatorIndex];
            return primary is "en" or "zh" or "ja" or "ko" or "de" or "es" or "fr" or "id" or "it" or "pl" or "pt"
                or "ru" or "th" or "tr" or "ar"
                ? NormalizeLanguageCode(primary)
                : locale;
        }

        /// <summary>
        ///     <para xml:lang="en">Normalizes a locale or language input to RitsuLib's stable language-code identifiers.</para>
        ///     <para xml:lang="zh-CN">将区域设置或语言输入规范化为 RitsuLib 使用的稳定语言代码标识符。</para>
        /// </summary>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         Examples include <c>zh-CN</c> to <c>zhs</c>, <c>en-US</c> to <c>eng</c>, and <c>ja-JP</c> to
        ///         <c>jpn</c>. Unrecognized values are lower-cased with <c>-</c> replaced by <c>_</c>;
        ///         <see langword="null" /> or whitespace values fall back to <c>eng</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         例如，<c>zh-CN</c> 会变为 <c>zhs</c>，<c>en-US</c> 会变为 <c>eng</c>，<c>ja-JP</c> 会变为
        ///         <c>jpn</c>。无法识别的值会转为小写并将 <c>-</c> 替换为 <c>_</c>；<see langword="null" /> 或空白值会回退到
        ///         <c>eng</c>。
        ///     </para>
        /// </remarks>
        /// <param name="language">
        ///     <para xml:lang="en">Raw locale or language identifier to normalize, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">要规范化的原始区域或语言标识符，或 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">Normalized RitsuLib language code, defaulting to <c>eng</c> when blank.</para>
        ///     <para xml:lang="zh-CN">规范化后的 RitsuLib 语言代码；输入空白时默认为 <c>eng</c>。</para>
        /// </returns>
        public static string NormalizeLanguageCode(string? language)
        {
            if (string.IsNullOrWhiteSpace(language)) return "eng";
            var text = language.Trim().Replace('-', '_').ToLowerInvariant();
            return text switch
            {
                "zh_cn" or "zh_hans" or "zh_sg" or "zh" => "zhs",
                "zh_tw" or "zh_hk" or "zh_mo" or "zh_hant" or "zht" => "zht",
                "en_us" or "en_gb" or "en" or "eng" => "eng",
                "ja" or "ja_jp" or "jpn" => "jpn",
                "ko" or "ko_kr" or "kor" => "kor",
                "de" or "de_de" or "deu" => "deu",
                "es_es" or "spa" => "spa",
                "es" or "es_419" or "esp" => "esp",
                "fr" or "fr_fr" or "fra" => "fra",
                "id" or "id_id" or "ind" => "ind",
                "it" or "it_it" or "ita" => "ita",
                "pl" or "pl_pl" or "pol" => "pol",
                "pt" or "pt_br" or "ptb" => "ptb",
                "ru" or "ru_ru" or "rus" => "rus",
                "th" or "th_th" or "tha" => "tha",
                "tr" or "tr_tr" or "tur" => "tur",
                "ar" or "ara" => "ara",
                _ => text,
            };
        }

        private sealed record LoadedTranslations(
            long Version,
            string? Language,
            Dictionary<string, string> Translations,
            HashSet<string> LocalKeys)
        {
            internal static LoadedTranslations Empty { get; } = new(
                0,
                null,
                new(StringComparer.OrdinalIgnoreCase),
                new(StringComparer.OrdinalIgnoreCase));
        }

        private readonly record struct LanguageLoadStep(string Language, bool IsPrimary);

        /// <summary>
        ///     Dispatches game locale changes to live <see cref="I18N" /> instances through a single per-<see cref="LocManager" />
        ///     subscription so creating or disposing instances during callbacks never mutates <see cref="LocManager" />'s callback list.
        /// </summary>
        private static class LocaleChangeHub
        {
            private static readonly Lock Gate = new();

            private static readonly ConditionalWeakTable<LocManager, ManagerSubscriptionState> SubscribedManagers =
                new();

            private static readonly List<WeakReference<I18N>> Subscribers = [];

            public static void EnsureManagerSubscribed(LocManager locManager)
            {
                ManagerSubscriptionState state;
                lock (Gate)
                {
                    state = SubscribedManagers.GetOrCreateValue(locManager);
                }

                EnsureManagerSubscribedCore(locManager, state);
            }

            public static bool EnsureSubscribed(LocManager locManager, I18N instance)
            {
                ManagerSubscriptionState state;
                bool newlyRegistered;
                lock (Gate)
                {
                    if (instance.IsDisposed)
                        return false;

                    state = SubscribedManagers.GetOrCreateValue(locManager);

                    newlyRegistered = !instance._registeredInLocaleHub;
                    if (newlyRegistered)
                    {
                        PruneDeadSubscribersLocked();
                        Subscribers.Add(new(instance));
                        instance._registeredInLocaleHub = true;
                    }
                }

                EnsureManagerSubscribedCore(locManager, state);
                return newlyRegistered;
            }

            public static bool Unregister(I18N instance)
            {
                lock (Gate)
                {
                    if (!instance._registeredInLocaleHub)
                        return false;

                    instance._registeredInLocaleHub = false;
                    for (var i = Subscribers.Count - 1; i >= 0; i--)
                        if (!Subscribers[i].TryGetTarget(out var target) || ReferenceEquals(target, instance))
                            Subscribers.RemoveAt(i);
                    return true;
                }
            }

            private static void EnsureManagerSubscribedCore(LocManager locManager, ManagerSubscriptionState state)
            {
                if (state.IsSubscribed)
                    return;

                lock (state.SubscribeGate)
                {
                    if (state.IsSubscribed)
                        return;

                    locManager.SubscribeToLocaleChange(() => OnLocManagerLocaleChanged(locManager));
                    state.IsSubscribed = true;
                }
            }

            private static void OnLocManagerLocaleChanged(LocManager source)
            {
                try
                {
                    if (!ReferenceEquals(LocManager.Instance, source))
                        return;
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    return;
                }

                List<I18N> snapshot;
                lock (Gate)
                {
                    snapshot = new(Subscribers.Count);
                    for (var i = Subscribers.Count - 1; i >= 0; i--)
                        if (Subscribers[i].TryGetTarget(out var target) && !target.IsDisposed)
                            snapshot.Add(target);
                        else
                            Subscribers.RemoveAt(i);
                }

                snapshot.Reverse();
                foreach (var target in snapshot)
                    try
                    {
                        if (!target.IsDisposed)
                            target.OnLocaleChanged();
                    }
                    catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                    {
                        RitsuLibFramework.Logger.ErrorNoTrace(
                            $"[{target._instanceName}] Error handling locale change notification: {ex}");
                    }
            }

            private static void PruneDeadSubscribersLocked()
            {
                for (var i = Subscribers.Count - 1; i >= 0; i--)
                    if (!Subscribers[i].TryGetTarget(out var target) || target.IsDisposed)
                        Subscribers.RemoveAt(i);
            }

            private sealed class ManagerSubscriptionState
            {
                public readonly Lock SubscribeGate = new();
                public volatile bool IsSubscribed;
            }
        }
    }
}

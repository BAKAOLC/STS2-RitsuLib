namespace STS2RitsuLib.RunData
{
    /// <summary>
    ///     <para xml:lang="en">Provides a per-mod registry of run saved-data slots.</para>
    ///     <para xml:lang="zh-CN">提供按模组划分的局内保存数据槽位注册表。</para>
    /// </summary>
    public sealed class RunSavedDataStore
    {
        private static readonly Lock StoresLock = new();

        private static readonly Dictionary<string, RunSavedDataStore> Stores =
            new(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<string, IRunSavedDataSlot> _slots =
            new(StringComparer.OrdinalIgnoreCase);

        private RunSavedDataStore(string modId)
        {
            ModId = modId;
        }

        /// <summary>
        ///     <para xml:lang="en">Identifier of the mod that owns this store.</para>
        ///     <para xml:lang="zh-CN">拥有此存储的模组标识符。</para>
        /// </summary>
        public string ModId { get; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets or creates the process-wide saved-data store for <paramref name="modId" /> (matched
        ///         case-insensitively).
        ///     </para>
        ///     <para xml:lang="zh-CN">获取或创建 <paramref name="modId" /> 对应的进程级保存数据存储（不区分大小写）。</para>
        /// </summary>
        /// <param name="modId">
        ///     <para xml:lang="en">Identifier of the owning mod.</para>
        ///     <para xml:lang="zh-CN">所属模组的标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The <see cref="RunSavedDataStore" /> dedicated to <paramref name="modId" />.</para>
        ///     <para xml:lang="zh-CN">专属于 <paramref name="modId" /> 的 <see cref="RunSavedDataStore" /> 实例。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">Thrown when <paramref name="modId" /> is <see langword="null" /> or whitespace.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="modId" /> 为 <see langword="null" /> 或空白字符串时抛出。</para>
        /// </exception>
        public static RunSavedDataStore For(string modId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            lock (StoresLock)
            {
                if (Stores.TryGetValue(modId, out var store))
                    return store;

                store = new(modId);
                Stores[modId] = store;
                return store;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">Registers saved data shared by the whole run.</para>
        ///     <para xml:lang="zh-CN">注册由整局游戏共享的保存数据。</para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Serializable reference type stored in the slot.</para>
        ///     <para xml:lang="zh-CN">槽位中存储的可序列化引用类型。</para>
        /// </typeparam>
        /// <param name="key">
        ///     <para xml:lang="en">Unique slot key within this mod store.</para>
        ///     <para xml:lang="zh-CN">在此模组存储内唯一的槽位键名。</para>
        /// </param>
        /// <param name="defaultFactory">
        ///     <para xml:lang="en">
        ///         Optional factory producing default slot instances; when <see langword="null" />, uses
        ///         <typeparamref name="T" />'s parameterless constructor.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         用于创建槽位默认实例的可选工厂；为 <see langword="null" /> 时使用 <typeparamref name="T" /> 的无参构造函数。
        ///     </para>
        /// </param>
        /// <param name="options">
        ///     <para xml:lang="en">
        ///         Optional serialization, write-policy, lobby-sync, and migration settings; uses default
        ///         <see cref="RunSavedDataOptions" /> when <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的序列化、写入策略、大厅同步与迁移选项；为 <see langword="null" /> 时使用默认的
        ///         <see cref="RunSavedDataOptions" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A typed accessor for the registered run-scoped slot.</para>
        ///     <para xml:lang="zh-CN">已注册整局作用域槽位的强类型访问器。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">Thrown when <paramref name="key" /> is <see langword="null" /> or whitespace.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="key" /> 为 <see langword="null" /> 或空白字符串时抛出。</para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">Thrown when <paramref name="key" /> is already registered in this store.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="key" /> 已在此存储中注册时抛出。</para>
        /// </exception>
        public RunSavedData<T> Register<T>(
            string key,
            Func<T>? defaultFactory = null,
            RunSavedDataOptions? options = null)
            where T : class, new()
        {
            var slot = new RunSavedDataRunSlot<T>(ModId, key, defaultFactory, options);
            RegisterSlot(slot);
            return new(slot);
        }

        /// <summary>
        ///     <para xml:lang="en">Registers run saved data stored separately for each player.</para>
        ///     <para xml:lang="zh-CN">注册为每名玩家分别存储的局内保存数据。</para>
        /// </summary>
        /// <typeparam name="T">
        ///     <para xml:lang="en">Serializable reference type stored per player in the slot.</para>
        ///     <para xml:lang="zh-CN">槽位中按玩家存储的可序列化引用类型。</para>
        /// </typeparam>
        /// <param name="key">
        ///     <para xml:lang="en">Unique slot key within this mod store.</para>
        ///     <para xml:lang="zh-CN">在此模组存储内唯一的槽位键名。</para>
        /// </param>
        /// <param name="defaultFactory">
        ///     <para xml:lang="en">
        ///         Optional factory producing default per-player instances; when <see langword="null" />, uses
        ///         <typeparamref name="T" />'s parameterless constructor.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         用于创建单个玩家默认实例的可选工厂；为 <see langword="null" /> 时使用 <typeparamref name="T" /> 的无参构造函数。
        ///     </para>
        /// </param>
        /// <param name="options">
        ///     <para xml:lang="en">
        ///         Optional serialization, write-policy, lobby-sync, and migration settings; uses default
        ///         <see cref="RunSavedDataOptions" /> when <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         可选的序列化、写入策略、大厅同步与迁移选项；为 <see langword="null" /> 时使用默认的
        ///         <see cref="RunSavedDataOptions" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A typed accessor for the registered per-player slot.</para>
        ///     <para xml:lang="zh-CN">已注册按玩家存储槽位的强类型访问器。</para>
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">Thrown when <paramref name="key" /> is <see langword="null" /> or whitespace.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="key" /> 为 <see langword="null" /> 或空白字符串时抛出。</para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">Thrown when <paramref name="key" /> is already registered in this store.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="key" /> 已在此存储中注册时抛出。</para>
        /// </exception>
        public PlayerRunSavedData<T> RegisterPerPlayer<T>(
            string key,
            Func<T>? defaultFactory = null,
            RunSavedDataOptions? options = null)
            where T : class, new()
        {
            var slot = new RunSavedDataPlayerSlot<T>(ModId, key, defaultFactory, options);
            RegisterSlot(slot);
            return new(slot);
        }

        private void RegisterSlot(IRunSavedDataSlot slot)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(slot.Key);
            lock (_slots)
            {
                if (!_slots.TryAdd(slot.Key, slot))
                    throw new InvalidOperationException($"RunSavedData key is already registered: {ModId}::{slot.Key}");

                try
                {
                    RunSavedDataRegistry.Register(slot);
                }
                catch
                {
                    if (_slots.TryGetValue(slot.Key, out var current) && ReferenceEquals(current, slot))
                        _slots.Remove(slot.Key);
                    throw;
                }
            }
        }
    }
}

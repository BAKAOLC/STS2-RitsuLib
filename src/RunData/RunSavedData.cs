using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Runs;

namespace STS2RitsuLib.RunData
{
    /// <summary>
    ///     <para xml:lang="en">Provides access to a saved-data slot shared by the whole run.</para>
    ///     <para xml:lang="zh-CN">提供对整局游戏共享的保存数据槽位的访问。</para>
    /// </summary>
    /// <typeparam name="T">
    ///     <para xml:lang="en">Serializable reference type stored in this slot.</para>
    ///     <para xml:lang="zh-CN">此槽位中存储的可序列化引用类型。</para>
    /// </typeparam>
    public sealed class RunSavedData<T> where T : class, new()
    {
        private readonly RunSavedDataRunSlot<T> _slot;

        internal RunSavedData(RunSavedDataRunSlot<T> slot)
        {
            _slot = slot;
            Lobby = new(slot);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Lobby staging accessor for reading or editing values before a new run commits its initial snapshot.
        ///     </para>
        ///     <para xml:lang="zh-CN">用于在新一局游戏提交初始快照前读写暂存数据的大厅暂存访问器。</para>
        /// </summary>
        public RunSavedDataLobbyScope<T> Lobby { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets the current value, creating a default value if none exists.</para>
        ///     <para xml:lang="zh-CN">获取当前值；若不存在，则创建默认值。</para>
        /// </summary>
        /// <param name="runState">
        ///     <para xml:lang="en">The run state whose slot value is retrieved.</para>
        ///     <para xml:lang="zh-CN">要获取槽位值的局内状态。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The existing slot value, or a newly created default instance.</para>
        ///     <para xml:lang="zh-CN">已存在的槽位值，或新创建的默认实例。</para>
        /// </returns>
        public T Get(RunState runState)
        {
            return _slot.GetOrCreate(runState);
        }

        /// <summary>
        ///     <para xml:lang="en">Attempts to get an existing value without creating a default instance.</para>
        ///     <para xml:lang="zh-CN">尝试获取现有值，不自动创建默认实例。</para>
        /// </summary>
        /// <param name="runState">
        ///     <para xml:lang="en">The run state to query.</para>
        ///     <para xml:lang="zh-CN">要查询的局内状态。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the stored value; otherwise,
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当此方法返回 <see langword="true" /> 时接收存储的值；否则为 <see langword="null" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a value is present for <paramref name="runState" />; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若 <paramref name="runState" /> 中存在该槽位的值，则返回 <see langword="true" />；否则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool TryGet(RunState runState, out T value)
        {
            return _slot.TryGet(runState, out value);
        }

        /// <summary>
        ///     <para xml:lang="en">Sets the value for the run and marks the slot as modified.</para>
        ///     <para xml:lang="zh-CN">为本局游戏设置槽位值，并将其标记为已变更。</para>
        /// </summary>
        /// <param name="runState">
        ///     <para xml:lang="en">The run state whose slot value is updated.</para>
        ///     <para xml:lang="zh-CN">要更新槽位值的局内状态。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">The non-null value to store.</para>
        ///     <para xml:lang="zh-CN">要存储的非空值。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="value" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="value" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public void Set(RunState runState, T value)
        {
            ArgumentNullException.ThrowIfNull(value);
            _slot.Set(runState, value);
        }

        /// <summary>
        ///     <para xml:lang="en">Removes the value from the run.</para>
        ///     <para xml:lang="zh-CN">从本局游戏中移除该槽位的值。</para>
        /// </summary>
        /// <param name="runState">
        ///     <para xml:lang="en">The run state whose slot value is removed.</para>
        ///     <para xml:lang="zh-CN">要移除槽位值的局内状态。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if an existing value was removed; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若移除了已存在的值，则返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool Remove(RunState runState)
        {
            return _slot.Remove(runState);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Retrieves or creates the run's value, applies <paramref name="mutate" />, and marks the slot as
        ///         modified.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取或创建本局的值，应用 <paramref name="mutate" /> 修改，并将槽位标记为已变更。</para>
        /// </summary>
        /// <param name="runState">
        ///     <para xml:lang="en">The run state whose slot value is modified.</para>
        ///     <para xml:lang="zh-CN">要修改槽位值的局内状态。</para>
        /// </param>
        /// <param name="mutate">
        ///     <para xml:lang="en">Delegate that mutates the slot instance in place.</para>
        ///     <para xml:lang="zh-CN">就地修改槽位实例的委托。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The mutated value stored in the slot.</para>
        ///     <para xml:lang="zh-CN">修改后存储在槽位中的值。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="mutate" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="mutate" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public T Modify(RunState runState, Action<T> mutate)
        {
            ArgumentNullException.ThrowIfNull(mutate);
            var value = _slot.GetOrCreate(runState);
            mutate(value);
            _slot.Set(runState, value);
            return value;
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Provides access to run saved data stored separately for each player.</para>
    ///     <para xml:lang="zh-CN">提供对按玩家分别存储的局内保存数据的访问。</para>
    /// </summary>
    /// <typeparam name="T">
    ///     <para xml:lang="en">Serializable reference type stored for each player in this slot.</para>
    ///     <para xml:lang="zh-CN">此槽位中为每名玩家存储的可序列化引用类型。</para>
    /// </typeparam>
    public sealed class PlayerRunSavedData<T> where T : class, new()
    {
        private readonly RunSavedDataPlayerSlot<T> _slot;

        internal PlayerRunSavedData(RunSavedDataPlayerSlot<T> slot)
        {
            _slot = slot;
            Lobby = new(slot);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Lobby staging accessor for reading or editing per-player values before a new run commits its initial
        ///         snapshot.
        ///     </para>
        ///     <para xml:lang="zh-CN">用于在新一局游戏提交初始快照前读写各玩家暂存数据的大厅暂存访问器。</para>
        /// </summary>
        public PlayerRunSavedDataLobbyScope<T> Lobby { get; }

        /// <summary>
        ///     <para xml:lang="en">Gets a player's value, creating a default value if none exists.</para>
        ///     <para xml:lang="zh-CN">获取玩家的值；若不存在，则创建默认值。</para>
        /// </summary>
        /// <param name="runState">
        ///     <para xml:lang="en">The run state containing the player's data.</para>
        ///     <para xml:lang="zh-CN">包含该玩家数据的局内状态。</para>
        /// </param>
        /// <param name="netId">
        ///     <para xml:lang="en">Network ID of the target player.</para>
        ///     <para xml:lang="zh-CN">目标玩家的网络 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The player's existing value, or a newly created default instance.</para>
        ///     <para xml:lang="zh-CN">该玩家已存在的值，或新创建的默认实例。</para>
        /// </returns>
        public T Get(RunState runState, ulong netId)
        {
            return _slot.GetOrCreate(runState, netId);
        }

        /// <summary>
        ///     <para xml:lang="en">Gets a player's value, creating a default value if none exists.</para>
        ///     <para xml:lang="zh-CN">获取玩家的值；若不存在，则创建默认值。</para>
        /// </summary>
        /// <param name="player">
        ///     <para xml:lang="en">The player whose slot value is retrieved.</para>
        ///     <para xml:lang="zh-CN">要获取槽位值的玩家。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The player's existing value, or a newly created default instance.</para>
        ///     <para xml:lang="zh-CN">该玩家已存在的值，或新创建的默认实例。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="player" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="player" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="player" /> does not belong to a concrete <see cref="RunState" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">当 <paramref name="player" /> 不属于具体的 <see cref="RunState" /> 时抛出。</para>
        /// </exception>
        public T Get(Player player)
        {
            ArgumentNullException.ThrowIfNull(player);
            return Get(GetRunState(player), player.NetId);
        }

        /// <summary>
        ///     <para xml:lang="en">Attempts to get a player's existing value without creating a default instance.</para>
        ///     <para xml:lang="zh-CN">尝试获取玩家的现有值，不自动创建默认实例。</para>
        /// </summary>
        /// <param name="runState">
        ///     <para xml:lang="en">The run state to query.</para>
        ///     <para xml:lang="zh-CN">要查询的局内状态。</para>
        /// </param>
        /// <param name="netId">
        ///     <para xml:lang="en">Network ID of the target player.</para>
        ///     <para xml:lang="zh-CN">目标玩家的网络 ID。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the stored value; otherwise,
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当此方法返回 <see langword="true" /> 时接收存储的值；否则为 <see langword="null" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a value is present for the player; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若该玩家存在对应的值，则返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool TryGet(RunState runState, ulong netId, out T value)
        {
            return _slot.TryGet(runState, netId, out value);
        }

        /// <summary>
        ///     <para xml:lang="en">Sets a player's value and marks the slot as modified.</para>
        ///     <para xml:lang="zh-CN">设置玩家的槽位值，并将槽位标记为已变更。</para>
        /// </summary>
        /// <param name="runState">
        ///     <para xml:lang="en">The run state containing the player's data.</para>
        ///     <para xml:lang="zh-CN">包含该玩家数据的局内状态。</para>
        /// </param>
        /// <param name="netId">
        ///     <para xml:lang="en">Network ID of the target player.</para>
        ///     <para xml:lang="zh-CN">目标玩家的网络 ID。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">The non-null value to store for the player.</para>
        ///     <para xml:lang="zh-CN">要为该玩家存储的非空值。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="value" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="value" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public void Set(RunState runState, ulong netId, T value)
        {
            ArgumentNullException.ThrowIfNull(value);
            _slot.Set(runState, netId, value);
        }

        /// <summary>
        ///     <para xml:lang="en">Removes a player's value.</para>
        ///     <para xml:lang="zh-CN">移除指定玩家的槽位值。</para>
        /// </summary>
        /// <param name="runState">
        ///     <para xml:lang="en">The run state containing the player's data.</para>
        ///     <para xml:lang="zh-CN">包含该玩家数据的局内状态。</para>
        /// </param>
        /// <param name="netId">
        ///     <para xml:lang="en">Network ID of the target player.</para>
        ///     <para xml:lang="zh-CN">目标玩家的网络 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if an existing value for the player was removed; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若移除了该玩家已存在的值，则返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool Remove(RunState runState, ulong netId)
        {
            return _slot.Remove(runState, netId);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Retrieves or creates a player's value, applies <paramref name="mutate" />, and marks the slot as
        ///         modified.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取或创建玩家的值，应用 <paramref name="mutate" /> 修改，并将槽位标记为已变更。</para>
        /// </summary>
        /// <param name="runState">
        ///     <para xml:lang="en">The run state containing the player's data.</para>
        ///     <para xml:lang="zh-CN">包含该玩家数据的局内状态。</para>
        /// </param>
        /// <param name="netId">
        ///     <para xml:lang="en">Network ID of the target player.</para>
        ///     <para xml:lang="zh-CN">目标玩家的网络 ID。</para>
        /// </param>
        /// <param name="mutate">
        ///     <para xml:lang="en">Delegate that mutates the player's slot instance in place.</para>
        ///     <para xml:lang="zh-CN">就地修改玩家槽位实例的委托。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The mutated value stored for the player.</para>
        ///     <para xml:lang="zh-CN">修改后为该玩家存储的值。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="mutate" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="mutate" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public T Modify(RunState runState, ulong netId, Action<T> mutate)
        {
            return _slot.Modify(runState, netId, mutate);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Retrieves or creates a player's value, applies <paramref name="mutate" />, and marks the slot as
        ///         modified.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取或创建玩家的值，应用 <paramref name="mutate" /> 修改，并将槽位标记为已变更。</para>
        /// </summary>
        /// <param name="player">
        ///     <para xml:lang="en">The player whose slot value is modified.</para>
        ///     <para xml:lang="zh-CN">要修改槽位值的玩家。</para>
        /// </param>
        /// <param name="mutate">
        ///     <para xml:lang="en">Delegate that mutates the player's slot instance in place.</para>
        ///     <para xml:lang="zh-CN">就地修改玩家槽位实例的委托。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The mutated value stored for the player.</para>
        ///     <para xml:lang="zh-CN">修改后为该玩家存储的值。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="player" /> or <paramref name="mutate" /> is <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="player" /> 或 <paramref name="mutate" /> 为 <see langword="null" /> 时抛出。
        ///     </para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="player" /> does not belong to a concrete <see cref="RunState" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">当 <paramref name="player" /> 不属于具体的 <see cref="RunState" /> 时抛出。</para>
        /// </exception>
        public T Modify(Player player, Action<T> mutate)
        {
            ArgumentNullException.ThrowIfNull(player);
            return _slot.Modify(player, mutate);
        }

        private static RunState GetRunState(Player player)
        {
            if (player.RunState is RunState runState)
                return runState;

            throw new InvalidOperationException("Player does not belong to a concrete RunState.");
        }
    }
}

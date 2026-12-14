using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Lobby;
using MegaCrit.Sts2.Core.Runs;

namespace STS2RitsuLib.RunData
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Coordinates lobby-scoped run saved-data staging and commits staged values when a new run begins.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         协调大厅范围内的局内保存数据暂存，并在新一局游戏开始时提交暂存值。
    ///     </para>
    /// </summary>
    public static class RunSavedDataLobby
    {
        /// <summary>
        ///     <para xml:lang="en">Publishes a manual staging-change event for the specified lobby session.</para>
        ///     <para xml:lang="zh-CN">为当前大厅会话发布暂存数据变更事件。</para>
        /// </summary>
        /// <param name="lobby">
        ///     <para xml:lang="en">The start-run lobby whose staging state changed.</para>
        ///     <para xml:lang="zh-CN">暂存状态发生变更的开局大厅。</para>
        /// </param>
        public static void NotifyStagingChanged(StartRunLobby lobby)
        {
            PublishStagingEvent(lobby, RunSavedDataLobbyStagingReason.Manual);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Pushes local staged lobby data to the host via <see cref="LobbyPlayerChangedCharacterMessage" />, or
        ///         merges it locally when running as the host or in single-player.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         通过 <see cref="LobbyPlayerChangedCharacterMessage" /> 将本地暂存的大厅数据推送至主机；作为主机或单人游戏时则在本地合并。
        ///     </para>
        /// </summary>
        /// <param name="lobby">
        ///     <para xml:lang="en">The active start-run lobby session.</para>
        ///     <para xml:lang="zh-CN">当前的开局大厅会话。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the contribution was merged locally or sent to the host;
        ///         <see langword="false" /> if no slots are registered or the push could not be sent.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若贡献已在本地合并或已发送至主机，则返回 <see langword="true" />；若未注册任何槽位或无法发送，则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TryPushContribution(StartRunLobby lobby)
        {
            return RunSavedDataLobbySync.TryPushContribution(lobby);
        }

        internal static void PublishStagingEvent(StartRunLobby lobby, RunSavedDataLobbyStagingReason reason)
        {
            if (!RunSavedDataRegistry.HasSlots)
                return;

            var netType = lobby.NetService.Type;
            RitsuLibFramework.PublishLifecycleEvent(
                new RunSavedDataLobbyStagingEvent(
                    lobby,
                    netType.IsMultiplayer(),
                    netType == NetGameType.Host,
                    reason,
                    DateTimeOffset.UtcNow),
                nameof(RunSavedDataLobbyStagingEvent));
        }

        internal static void CommitSession(StartRunLobby lobby, RunState runState)
        {
            if (!RunSavedDataLobbyRuntime.TryGetSession(lobby, out var session))
                return;

            foreach (var slot in RunSavedDataRegistry.GetRegisteredSlots())
                slot.CommitLobbyStaging(session, runState);

            RunSavedDataLobbyRuntime.RemoveSession(lobby);
        }

        internal static void RemovePlayer(StartRunLobby lobby, ulong netId)
        {
            if (!RunSavedDataLobbyRuntime.TryGetSession(lobby, out var session) || !session.RemovePlayer(netId))
                return;

            PublishStagingEvent(lobby, RunSavedDataLobbyStagingReason.PlayerLeft);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Provides lobby staging access to a slot shared by the whole run.</para>
    ///     <para xml:lang="zh-CN">提供对整局游戏共享槽位的大厅暂存访问。</para>
    /// </summary>
    /// <typeparam name="T">
    ///     <para xml:lang="en">Serializable reference type stored in this slot.</para>
    ///     <para xml:lang="zh-CN">此槽位中存储的可序列化引用类型。</para>
    /// </typeparam>
    public sealed class RunSavedDataLobbyScope<T> where T : class, new()
    {
        private readonly RunSavedDataRunSlot<T> _slot;

        internal RunSavedDataLobbyScope(RunSavedDataRunSlot<T> slot)
        {
            _slot = slot;
        }

        private void MaybeSync(StartRunLobby lobby)
        {
            if (_slot.Options.SyncLobbyOnChange)
                RunSavedDataLobby.TryPushContribution(lobby);
        }

        /// <summary>
        ///     <para xml:lang="en">Gets the staged value, creating a default value if none exists.</para>
        ///     <para xml:lang="zh-CN">获取暂存值；若不存在，则创建默认值。</para>
        /// </summary>
        /// <param name="lobby">
        ///     <para xml:lang="en">The start-run lobby whose staged value is retrieved.</para>
        ///     <para xml:lang="zh-CN">要获取暂存值的开局大厅。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The existing staged value, or a newly created default instance.</para>
        ///     <para xml:lang="zh-CN">已存在的暂存值，或新创建的默认实例。</para>
        /// </returns>
        public T GetOrCreate(StartRunLobby lobby)
        {
            var session = RunSavedDataLobbyRuntime.GetSession(lobby);
            if (session.TryGetRun(_slot.SlotKey, out var raw) && raw is T typed)
                return typed;

            var created = _slot.CreateDefaultValue();
            session.SetRun(_slot.SlotKey, created);
            return created;
        }

        /// <summary>
        ///     <para xml:lang="en">Attempts to get an existing staged value without creating a default instance.</para>
        ///     <para xml:lang="zh-CN">尝试获取现有暂存值，不自动创建默认实例。</para>
        /// </summary>
        /// <param name="lobby">
        ///     <para xml:lang="en">The start-run lobby to query.</para>
        ///     <para xml:lang="zh-CN">要查询的开局大厅。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the staged value; otherwise,
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当此方法返回 <see langword="true" /> 时接收暂存值；否则为 <see langword="null" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a staged value exists; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若存在暂存值，则返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool TryGet(StartRunLobby lobby, out T value)
        {
            if (RunSavedDataLobbyRuntime.TryGetSession(lobby, out var session) &&
                session.TryGetRun(_slot.SlotKey, out var raw) &&
                raw is T typed)
            {
                value = typed;
                return true;
            }

            value = null!;
            return false;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Sets the staged value and pushes a lobby contribution if <see cref="RunSavedDataOptions.SyncLobbyOnChange" />
        ///         is enabled.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         设置暂存值；若启用了 <see cref="RunSavedDataOptions.SyncLobbyOnChange" />，还会自动推送大厅贡献。
        ///     </para>
        /// </summary>
        /// <param name="lobby">
        ///     <para xml:lang="en">The start-run lobby whose staged value is updated.</para>
        ///     <para xml:lang="zh-CN">要更新暂存值的开局大厅。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">The non-null value to stage.</para>
        ///     <para xml:lang="zh-CN">要暂存的非空值。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="value" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="value" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public void Set(StartRunLobby lobby, T value)
        {
            ArgumentNullException.ThrowIfNull(value);
            RunSavedDataLobbyRuntime.GetSession(lobby).SetRun(_slot.SlotKey, value);
            MaybeSync(lobby);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Removes the staged value and pushes a lobby contribution if a value was removed and
        ///         <see cref="RunSavedDataOptions.SyncLobbyOnChange" /> is enabled.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         移除暂存值；若成功移除且启用了 <see cref="RunSavedDataOptions.SyncLobbyOnChange" />，还会自动推送大厅贡献。
        ///     </para>
        /// </summary>
        /// <param name="lobby">
        ///     <para xml:lang="en">The start-run lobby whose staged value is removed.</para>
        ///     <para xml:lang="zh-CN">要移除暂存值的开局大厅。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if an existing staged value was removed; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若移除了已存在的暂存值，则返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool Remove(StartRunLobby lobby)
        {
            var removed = RunSavedDataLobbyRuntime.TryGetSession(lobby, out var session) &&
                          session.RemoveRun(_slot.SlotKey);
            if (removed)
                MaybeSync(lobby);
            return removed;
        }

        /// <summary>
        ///     <para xml:lang="en">Retrieves or creates the staged value, applies <paramref name="mutate" />, and stores it.</para>
        ///     <para xml:lang="zh-CN">获取或创建暂存值，应用 <paramref name="mutate" /> 修改并重新存储。</para>
        /// </summary>
        /// <param name="lobby">
        ///     <para xml:lang="en">The start-run lobby whose staged value is modified.</para>
        ///     <para xml:lang="zh-CN">要修改暂存值的开局大厅。</para>
        /// </param>
        /// <param name="mutate">
        ///     <para xml:lang="en">Delegate that mutates the staged instance in place.</para>
        ///     <para xml:lang="zh-CN">就地修改暂存实例的委托。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The mutated staged value.</para>
        ///     <para xml:lang="zh-CN">修改后的暂存值。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="mutate" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="mutate" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public T Modify(StartRunLobby lobby, Action<T> mutate)
        {
            ArgumentNullException.ThrowIfNull(mutate);
            var value = GetOrCreate(lobby);
            mutate(value);
            Set(lobby, value);
            return value;
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Provides lobby staging access to a slot stored separately for each player.</para>
    ///     <para xml:lang="zh-CN">提供对按玩家分别存储的槽位的大厅暂存访问。</para>
    /// </summary>
    /// <typeparam name="T">
    ///     <para xml:lang="en">Serializable reference type stored for each player in this slot.</para>
    ///     <para xml:lang="zh-CN">此槽位中为每名玩家存储的可序列化引用类型。</para>
    /// </typeparam>
    public sealed class PlayerRunSavedDataLobbyScope<T> where T : class, new()
    {
        private readonly RunSavedDataPlayerSlot<T> _slot;

        internal PlayerRunSavedDataLobbyScope(RunSavedDataPlayerSlot<T> slot)
        {
            _slot = slot;
        }

        private void MaybeSync(StartRunLobby lobby)
        {
            if (_slot.Options.SyncLobbyOnChange)
                RunSavedDataLobby.TryPushContribution(lobby);
        }

        /// <summary>
        ///     <para xml:lang="en">Gets a player's staged value, creating a default value if none exists.</para>
        ///     <para xml:lang="zh-CN">获取玩家的暂存值；若不存在，则创建默认值。</para>
        /// </summary>
        /// <param name="lobby">
        ///     <para xml:lang="en">The start-run lobby containing the staged player data.</para>
        ///     <para xml:lang="zh-CN">包含玩家暂存数据的开局大厅。</para>
        /// </param>
        /// <param name="netId">
        ///     <para xml:lang="en">Network ID of the target player.</para>
        ///     <para xml:lang="zh-CN">目标玩家的网络 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The player's existing staged value, or a newly created default instance.</para>
        ///     <para xml:lang="zh-CN">该玩家已存在的暂存值，或新创建的默认实例。</para>
        /// </returns>
        public T GetOrCreate(StartRunLobby lobby, ulong netId)
        {
            var session = RunSavedDataLobbyRuntime.GetSession(lobby);
            if (session.TryGetPlayer(_slot.SlotKey, netId, out var raw) && raw is T typed)
                return typed;

            var created = _slot.CreatePlayerDefaultValue();
            session.SetPlayer(_slot.SlotKey, netId, created);
            return created;
        }

        /// <summary>
        ///     <para xml:lang="en">Gets a player's staged value, creating a default value if none exists.</para>
        ///     <para xml:lang="zh-CN">获取玩家的暂存值；若不存在，则创建默认值。</para>
        /// </summary>
        /// <param name="lobby">
        ///     <para xml:lang="en">The start-run lobby containing the staged player data.</para>
        ///     <para xml:lang="zh-CN">包含玩家暂存数据的开局大厅。</para>
        /// </param>
        /// <param name="player">
        ///     <para xml:lang="en">The target player.</para>
        ///     <para xml:lang="zh-CN">目标玩家。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The player's existing staged value, or a newly created default instance.</para>
        ///     <para xml:lang="zh-CN">该玩家已存在的暂存值，或新创建的默认实例。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="player" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="player" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public T GetOrCreate(StartRunLobby lobby, Player player)
        {
            ArgumentNullException.ThrowIfNull(player);
            return GetOrCreate(lobby, player.NetId);
        }

        /// <summary>
        ///     <para xml:lang="en">Attempts to get a player's staged value without creating a default instance.</para>
        ///     <para xml:lang="zh-CN">尝试获取玩家的现有暂存值，不自动创建默认实例。</para>
        /// </summary>
        /// <param name="lobby">
        ///     <para xml:lang="en">The start-run lobby to query.</para>
        ///     <para xml:lang="zh-CN">要查询的开局大厅。</para>
        /// </param>
        /// <param name="netId">
        ///     <para xml:lang="en">Network ID of the target player.</para>
        ///     <para xml:lang="zh-CN">目标玩家的网络 ID。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the player's staged value; otherwise,
        ///         <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当此方法返回 <see langword="true" /> 时接收玩家的暂存值；否则为 <see langword="null" />。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if a staged value exists for the player; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若该玩家存在暂存值，则返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool TryGet(StartRunLobby lobby, ulong netId, out T value)
        {
            if (RunSavedDataLobbyRuntime.TryGetSession(lobby, out var session) &&
                session.TryGetPlayer(_slot.SlotKey, netId, out var raw) &&
                raw is T typed)
            {
                value = typed;
                return true;
            }

            value = null!;
            return false;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Sets a player's staged value and pushes a lobby contribution if
        ///         <see cref="RunSavedDataOptions.SyncLobbyOnChange" /> is enabled.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         设置玩家的暂存值；若启用了 <see cref="RunSavedDataOptions.SyncLobbyOnChange" />，还会自动推送大厅贡献。
        ///     </para>
        /// </summary>
        /// <param name="lobby">
        ///     <para xml:lang="en">The start-run lobby containing the staged player data.</para>
        ///     <para xml:lang="zh-CN">包含玩家暂存数据的开局大厅。</para>
        /// </param>
        /// <param name="netId">
        ///     <para xml:lang="en">Network ID of the target player.</para>
        ///     <para xml:lang="zh-CN">目标玩家的网络 ID。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">The non-null value to stage for the player.</para>
        ///     <para xml:lang="zh-CN">要为该玩家暂存的非空值。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="value" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="value" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public void Set(StartRunLobby lobby, ulong netId, T value)
        {
            ArgumentNullException.ThrowIfNull(value);
            RunSavedDataLobbyRuntime.GetSession(lobby).SetPlayer(_slot.SlotKey, netId, value);
            MaybeSync(lobby);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Sets a player's staged value and pushes a lobby contribution if
        ///         <see cref="RunSavedDataOptions.SyncLobbyOnChange" /> is enabled.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         设置玩家的暂存值；若启用了 <see cref="RunSavedDataOptions.SyncLobbyOnChange" />，还会自动推送大厅贡献。
        ///     </para>
        /// </summary>
        /// <param name="lobby">
        ///     <para xml:lang="en">The start-run lobby containing the staged player data.</para>
        ///     <para xml:lang="zh-CN">包含玩家暂存数据的开局大厅。</para>
        /// </param>
        /// <param name="player">
        ///     <para xml:lang="en">The target player.</para>
        ///     <para xml:lang="zh-CN">目标玩家。</para>
        /// </param>
        /// <param name="value">
        ///     <para xml:lang="en">The non-null value to stage for the player.</para>
        ///     <para xml:lang="zh-CN">要为该玩家暂存的非空值。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="player" /> or <paramref name="value" /> is <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="player" /> 或 <paramref name="value" /> 为 <see langword="null" /> 时抛出。
        ///     </para>
        /// </exception>
        public void Set(StartRunLobby lobby, Player player, T value)
        {
            ArgumentNullException.ThrowIfNull(player);
            Set(lobby, player.NetId, value);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Removes a player's staged value and pushes a lobby contribution if a value was removed and
        ///         <see cref="RunSavedDataOptions.SyncLobbyOnChange" /> is enabled.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         移除玩家的暂存值；若成功移除且启用了 <see cref="RunSavedDataOptions.SyncLobbyOnChange" />，还会自动推送大厅贡献。
        ///     </para>
        /// </summary>
        /// <param name="lobby">
        ///     <para xml:lang="en">The start-run lobby containing the staged player data.</para>
        ///     <para xml:lang="zh-CN">包含玩家暂存数据的开局大厅。</para>
        /// </param>
        /// <param name="netId">
        ///     <para xml:lang="en">Network ID of the target player.</para>
        ///     <para xml:lang="zh-CN">目标玩家的网络 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if an existing staged value for the player was removed; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若移除了该玩家已存在的暂存值，则返回 <see langword="true" />；否则返回 <see langword="false" />。
        ///     </para>
        /// </returns>
        public bool Remove(StartRunLobby lobby, ulong netId)
        {
            var removed = RunSavedDataLobbyRuntime.TryGetSession(lobby, out var session) &&
                          session.RemovePlayer(_slot.SlotKey, netId);
            if (removed)
                MaybeSync(lobby);
            return removed;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Retrieves or creates a player's staged value, applies <paramref name="mutate" />, and stores it.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取或创建玩家的暂存值，应用 <paramref name="mutate" /> 修改并重新存储。</para>
        /// </summary>
        /// <param name="lobby">
        ///     <para xml:lang="en">The start-run lobby containing the staged player data.</para>
        ///     <para xml:lang="zh-CN">包含玩家暂存数据的开局大厅。</para>
        /// </param>
        /// <param name="netId">
        ///     <para xml:lang="en">Network ID of the target player.</para>
        ///     <para xml:lang="zh-CN">目标玩家的网络 ID。</para>
        /// </param>
        /// <param name="mutate">
        ///     <para xml:lang="en">Delegate that mutates the player's staged instance in place.</para>
        ///     <para xml:lang="zh-CN">就地修改玩家暂存实例的委托。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The mutated staged value for the player.</para>
        ///     <para xml:lang="zh-CN">修改后该玩家的暂存值。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="mutate" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="mutate" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        public T Modify(StartRunLobby lobby, ulong netId, Action<T> mutate)
        {
            ArgumentNullException.ThrowIfNull(mutate);
            var value = GetOrCreate(lobby, netId);
            mutate(value);
            Set(lobby, netId, value);
            return value;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Retrieves or creates a player's staged value, applies <paramref name="mutate" />, and stores it.
        ///     </para>
        ///     <para xml:lang="zh-CN">获取或创建玩家的暂存值，应用 <paramref name="mutate" /> 修改并重新存储。</para>
        /// </summary>
        /// <param name="lobby">
        ///     <para xml:lang="en">The start-run lobby containing the staged player data.</para>
        ///     <para xml:lang="zh-CN">包含玩家暂存数据的开局大厅。</para>
        /// </param>
        /// <param name="player">
        ///     <para xml:lang="en">The target player.</para>
        ///     <para xml:lang="zh-CN">目标玩家。</para>
        /// </param>
        /// <param name="mutate">
        ///     <para xml:lang="en">Delegate that mutates the player's staged instance in place.</para>
        ///     <para xml:lang="zh-CN">就地修改玩家暂存实例的委托。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The mutated staged value for the player.</para>
        ///     <para xml:lang="zh-CN">修改后该玩家的暂存值。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="player" /> or <paramref name="mutate" /> is <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="player" /> 或 <paramref name="mutate" /> 为 <see langword="null" /> 时抛出。
        ///     </para>
        /// </exception>
        public T Modify(StartRunLobby lobby, Player player, Action<T> mutate)
        {
            ArgumentNullException.ThrowIfNull(player);
            return Modify(lobby, player.NetId, mutate);
        }
    }
}

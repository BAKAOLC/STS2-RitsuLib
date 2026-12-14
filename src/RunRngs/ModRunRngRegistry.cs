using STS2RitsuLib.Utils;
#if STS2_AT_LEAST_0_109_0
using MegaCrit.Sts2.Core.Saves;
#endif
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.RunData;
using StsRng = MegaCrit.Sts2.Core.Random.Rng;

namespace STS2RitsuLib.RunRngs
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides persistent independent random-number streams for mods, scoped either to a run or to a player
    ///         within that run.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为模组提供可持久化的独立随机数流，作用域可以是整局游戏，也可以是该局中的单个玩家。
    ///     </para>
    /// </summary>
    public static class ModRunRngRegistry
    {
        private const string SaveKey = "mod_run_rng";
        private const string StreamSeedPrefix = "ritsulib.mod_run_rng";

        private static readonly RunSavedData<ModRunRngState> SavedData =
            RunSavedDataStore.For(Const.ModId).Register<ModRunRngState>(
                SaveKey,
                () => new(),
                new() { WritePolicy = RunSavedDataWritePolicy.WhenNonDefault });

        private static readonly AttachedState<RunState, RuntimeState> Runtimes = new();

        /// <summary>
        ///     <para xml:lang="en">Gets a persistent independent RNG stream for the specified run, mod ID, and stream ID.</para>
        ///     <para xml:lang="zh-CN">获取指定一局游戏、模组 ID 和流 ID 对应的可持久化独立 RNG 流。</para>
        /// </summary>
        /// <param name="runState">
        ///     <para xml:lang="en">The run state that owns the RNG stream.</para>
        ///     <para xml:lang="zh-CN">拥有该 RNG 流的局内状态。</para>
        /// </param>
        /// <param name="modId">
        ///     <para xml:lang="en">Identifier of the mod requesting the stream.</para>
        ///     <para xml:lang="zh-CN">请求该随机数流的模组标识符。</para>
        /// </param>
        /// <param name="streamId">
        ///     <para xml:lang="en">Mod-local stream name distinguishing independent RNG sequences.</para>
        ///     <para xml:lang="zh-CN">用于区分不同独立随机序列的模组内流名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The cached or newly initialized <see cref="StsRng" /> stream seeded from the run and restored from
        ///         saved state on reload.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         已缓存或新初始化的 <see cref="StsRng" /> 实例，其基于本局种子初始化并在读档时自动恢复状态。
        ///     </para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="runState" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="runState" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="modId" /> or <paramref name="streamId" /> is <see langword="null" /> or
        ///         whitespace.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="modId" /> 或 <paramref name="streamId" /> 为 <see langword="null" /> 或空白字符串时抛出。
        ///     </para>
        /// </exception>
        public static StsRng Get(RunState runState, string modId, string streamId)
        {
            ArgumentNullException.ThrowIfNull(runState);
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentException.ThrowIfNullOrWhiteSpace(streamId);

            var runtime = Runtimes.GetOrAdd(runState, _ => new());
            return runtime.GetOrCreate(runState, modId, streamId);
        }

        /// <summary>
        ///     <para xml:lang="en">Gets a persistent independent RNG stream scoped to <paramref name="player" /> within its run.</para>
        ///     <para xml:lang="zh-CN">获取在 <paramref name="player" /> 所在局内以该玩家为作用域的可持久化独立 RNG 流。</para>
        /// </summary>
        /// <param name="player">
        ///     <para xml:lang="en">The player that owns the RNG stream.</para>
        ///     <para xml:lang="zh-CN">拥有该 RNG 流的玩家。</para>
        /// </param>
        /// <param name="modId">
        ///     <para xml:lang="en">Identifier of the mod requesting the stream.</para>
        ///     <para xml:lang="zh-CN">请求该随机数流的模组标识符。</para>
        /// </param>
        /// <param name="streamId">
        ///     <para xml:lang="en">Mod-local stream name distinguishing independent RNG sequences.</para>
        ///     <para xml:lang="zh-CN">用于区分不同独立随机序列的模组内流名称。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The cached or newly initialized <see cref="StsRng" /> stream seeded from the player's run RNG and
        ///         restored from saved state on reload.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         已缓存或新初始化的 <see cref="StsRng" /> 实例，其基于该玩家的本局种子初始化并在读档时自动恢复状态。
        ///     </para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">Thrown when <paramref name="player" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">当 <paramref name="player" /> 为 <see langword="null" /> 时抛出。</para>
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="modId" /> or <paramref name="streamId" /> is <see langword="null" /> or
        ///         whitespace.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="modId" /> 或 <paramref name="streamId" /> 为 <see langword="null" /> 或空白字符串时抛出。
        ///     </para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">
        ///         Thrown when <paramref name="player" /> does not belong to a concrete <see cref="RunState" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">当 <paramref name="player" /> 不属于具体的 <see cref="RunState" /> 时抛出。</para>
        /// </exception>
        public static StsRng Get(Player player, string modId, string streamId)
        {
            ArgumentNullException.ThrowIfNull(player);
            ArgumentException.ThrowIfNullOrWhiteSpace(modId);
            ArgumentException.ThrowIfNullOrWhiteSpace(streamId);

            if (player.RunState is not RunState runState)
                throw new InvalidOperationException("Player does not belong to a concrete RunState.");

            var runtime = Runtimes.GetOrAdd(runState, _ => new());
            return runtime.GetOrCreate(player, modId, streamId);
        }

        internal static void SyncToSavedData(RunState runState)
        {
            if (!Runtimes.TryGetValue(runState, out var runtime) || runtime.IsEmpty)
                return;

            var state = SavedData.Get(runState);
            runtime.CopyStateTo(state);
            SavedData.Set(runState, state);
        }

        private sealed class RuntimeState
        {
            private readonly Dictionary<PlayerStreamKey, StsRng> _playerRngs = [];
            private readonly Dictionary<StreamKey, StsRng> _runRngs = [];
            private readonly Lock _syncRoot = new();

            public bool IsEmpty
            {
                get
                {
                    lock (_syncRoot)
                    {
                        return _runRngs.Count == 0 && _playerRngs.Count == 0;
                    }
                }
            }

            public StsRng GetOrCreate(RunState runState, string modId, string streamId)
            {
                var key = new StreamKey(modId, streamId);
                lock (_syncRoot)
                {
                    if (_runRngs.TryGetValue(key, out var rng))
                        return rng;

                    rng = CreateRunRng(runState, key);
                    _runRngs[key] = rng;
                    return rng;
                }
            }

            public StsRng GetOrCreate(Player player, string modId, string streamId)
            {
                var key = new PlayerStreamKey(player.NetId, modId, streamId);
                lock (_syncRoot)
                {
                    if (_playerRngs.TryGetValue(key, out var rng))
                        return rng;

                    rng = CreatePlayerRng(player, key);
                    _playerRngs[key] = rng;
                    return rng;
                }
            }

            public void CopyStateTo(ModRunRngState state)
            {
                lock (_syncRoot)
                {
                    foreach (var (key, rng) in _runRngs)
                    {
                        state.SetRunCounter(key.ModId, key.StreamId, rng.GetCounter());
#if STS2_AT_LEAST_0_109_0
                        state.SetRunRngState(key.ModId, key.StreamId, ModRunRngSnapshot.From(rng));
#endif
                    }

                    foreach (var (key, rng) in _playerRngs)
                    {
                        state.SetPlayerCounter(key.NetId, key.ModId, key.StreamId, rng.GetCounter());
#if STS2_AT_LEAST_0_109_0
                        state.SetPlayerRngState(key.NetId, key.ModId, key.StreamId, ModRunRngSnapshot.From(rng));
#endif
                    }
                }
            }

            private static StsRng CreateRunRng(RunState runState, StreamKey key)
            {
                var streamSeedName = $"{StreamSeedPrefix}/run/{key.ModId}/{key.StreamId}";
                var hasState = SavedData.TryGet(runState, out var state);
#if STS2_AT_LEAST_0_109_0
                if (hasState && state.TryGetRunRngState(key.ModId, key.StreamId, out var rngState))
                    return new(rngState.ToSerializable());
#endif
                var counter = hasState ? state.GetRunCounter(key.ModId, key.StreamId) : 0;

                var rng = new StsRng(runState.Rng.Seed, streamSeedName);
                return rng.FastForwarded(counter);
            }

            private static StsRng CreatePlayerRng(Player player, PlayerStreamKey key)
            {
                var streamSeedName = $"{StreamSeedPrefix}/player/{key.ModId}/{key.StreamId}";
                ModRunRngState state = null!;
                var hasState = player.RunState is RunState runState && SavedData.TryGet(runState, out state);
#if STS2_AT_LEAST_0_109_0
                if (hasState && state.TryGetPlayerRngState(key.NetId, key.ModId, key.StreamId, out var rngState))
                    return new(rngState.ToSerializable());
#endif
                var counter = hasState ? state.GetPlayerCounter(key.NetId, key.ModId, key.StreamId) : 0;

                var rng = new StsRng(player.PlayerRng.Seed, streamSeedName);
                return rng.FastForwarded(counter);
            }
        }

        private readonly record struct StreamKey(string ModId, string StreamId);

        private readonly record struct PlayerStreamKey(ulong NetId, string ModId, string StreamId);
    }

    /// <summary>
    ///     <para xml:lang="en">Persisted counter and state data for mod RNG streams.</para>
    ///     <para xml:lang="zh-CN">模组 RNG 流的持久化计数器与状态数据。</para>
    /// </summary>
    public sealed class ModRunRngState
    {
        /// <summary>
        ///     <para xml:lang="en">Run-scoped RNG draw counts keyed by mod ID and stream ID.</para>
        ///     <para xml:lang="zh-CN">按模组 ID 和流 ID 索引的整局作用域 RNG 抽取次数。</para>
        /// </summary>
        public Dictionary<string, Dictionary<string, int>> Counters { get; set; } =
            new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        ///     <para xml:lang="en">Player-scoped RNG draw counts keyed by player network ID, mod ID, and stream ID.</para>
        ///     <para xml:lang="zh-CN">按玩家网络 ID、模组 ID 和流 ID 索引的玩家作用域 RNG 抽取次数。</para>
        /// </summary>
        public Dictionary<ulong, Dictionary<string, Dictionary<string, int>>> PlayerCounters { get; set; } = [];

        /// <summary>
        ///     <para xml:lang="en">Full run-scoped RNG state snapshots keyed by mod ID and stream ID.</para>
        ///     <para xml:lang="zh-CN">按模组 ID 和流 ID 索引的整局作用域完整 RNG 状态快照。</para>
        /// </summary>
        public Dictionary<string, Dictionary<string, ModRunRngSnapshot>> RngStates { get; set; } =
            new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        ///     <para xml:lang="en">Full player-scoped RNG state snapshots keyed by player network ID, mod ID, and stream ID.</para>
        ///     <para xml:lang="zh-CN">按玩家网络 ID、模组 ID 和流 ID 索引的玩家作用域完整 RNG 状态快照。</para>
        /// </summary>
        public Dictionary<ulong, Dictionary<string, Dictionary<string, ModRunRngSnapshot>>> PlayerRngStates
        {
            get;
            set;
        } =
            [];

        internal int GetRunCounter(string modId, string streamId)
        {
            return Counters.TryGetValue(modId, out var streams) &&
                   streams.TryGetValue(streamId, out var counter) &&
                   counter > 0
                ? counter
                : 0;
        }

        internal int GetPlayerCounter(ulong netId, string modId, string streamId)
        {
            return PlayerCounters.TryGetValue(netId, out var mods) &&
                   mods.TryGetValue(modId, out var streams) &&
                   streams.TryGetValue(streamId, out var counter) &&
                   counter > 0
                ? counter
                : 0;
        }

        internal bool TryGetRunRngState(string modId, string streamId, out ModRunRngSnapshot state)
        {
            if (RngStates.TryGetValue(modId, out var streams) &&
                streams.TryGetValue(streamId, out var found) &&
                found is { IsValid: true })
            {
                state = found;
                return true;
            }

            state = null!;
            return false;
        }

        internal bool TryGetPlayerRngState(
            ulong netId,
            string modId,
            string streamId,
            out ModRunRngSnapshot state)
        {
            if (PlayerRngStates.TryGetValue(netId, out var mods) &&
                mods.TryGetValue(modId, out var streams) &&
                streams.TryGetValue(streamId, out var found) &&
                found is { IsValid: true })
            {
                state = found;
                return true;
            }

            state = null!;
            return false;
        }

        internal void SetRunCounter(string modId, string streamId, int counter)
        {
            if (!Counters.TryGetValue(modId, out var streams))
            {
                streams = new(StringComparer.OrdinalIgnoreCase);
                Counters[modId] = streams;
            }

            streams[streamId] = Math.Max(0, counter);
        }

        internal void SetPlayerCounter(ulong netId, string modId, string streamId, int counter)
        {
            if (!PlayerCounters.TryGetValue(netId, out var mods))
            {
                mods = new(StringComparer.OrdinalIgnoreCase);
                PlayerCounters[netId] = mods;
            }

            if (!mods.TryGetValue(modId, out var streams))
            {
                streams = new(StringComparer.OrdinalIgnoreCase);
                mods[modId] = streams;
            }

            streams[streamId] = Math.Max(0, counter);
        }

        internal void SetRunRngState(string modId, string streamId, ModRunRngSnapshot state)
        {
            if (!RngStates.TryGetValue(modId, out var streams))
            {
                streams = new(StringComparer.OrdinalIgnoreCase);
                RngStates[modId] = streams;
            }

            streams[streamId] = state;
        }

        internal void SetPlayerRngState(
            ulong netId,
            string modId,
            string streamId,
            ModRunRngSnapshot state)
        {
            if (!PlayerRngStates.TryGetValue(netId, out var mods))
            {
                mods = new(StringComparer.OrdinalIgnoreCase);
                PlayerRngStates[netId] = mods;
            }

            if (!mods.TryGetValue(modId, out var streams))
            {
                streams = new(StringComparer.OrdinalIgnoreCase);
                mods[modId] = streams;
            }

            streams[streamId] = state;
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Serializable complete state of one mod RNG stream.</para>
    ///     <para xml:lang="zh-CN">一个模组 RNG 流的可序列化完整状态。</para>
    /// </summary>
    public sealed class ModRunRngSnapshot
    {
        /// <summary>
        ///     <para xml:lang="en">Number of values generated by the RNG stream.</para>
        ///     <para xml:lang="zh-CN">该随机数流已生成的随机数次数。</para>
        /// </summary>
        public int Counter { get; set; }

        /// <summary>
        ///     <para xml:lang="en">First 64-bit word of the generator's internal state.</para>
        ///     <para xml:lang="zh-CN">生成器内部状态的第 1 个 64 位状态字。</para>
        /// </summary>
        public ulong State0 { get; set; }

        /// <summary>
        ///     <para xml:lang="en">Second 64-bit word of the generator's internal state.</para>
        ///     <para xml:lang="zh-CN">生成器内部状态的第 2 个 64 位状态字。</para>
        /// </summary>
        public ulong State1 { get; set; }

        /// <summary>
        ///     <para xml:lang="en">Third 64-bit word of the generator's internal state.</para>
        ///     <para xml:lang="zh-CN">生成器内部状态的第 3 个 64 位状态字。</para>
        /// </summary>
        public ulong State2 { get; set; }

        /// <summary>
        ///     <para xml:lang="en">Fourth 64-bit word of the generator's internal state.</para>
        ///     <para xml:lang="zh-CN">生成器内部状态的第 4 个 64 位状态字。</para>
        /// </summary>
        public ulong State3 { get; set; }

        internal bool IsValid =>
            Counter >= 0 &&
            (State0 != 0 || State1 != 0 || State2 != 0 || State3 != 0);

#if STS2_AT_LEAST_0_109_0
        internal static ModRunRngSnapshot From(StsRng rng)
        {
            var state = rng.ToSerializable();
            return new()
            {
                Counter = state.counter,
                State0 = state.state0,
                State1 = state.state1,
                State2 = state.state2,
                State3 = state.state3,
            };
        }

        internal SerializableRng ToSerializable()
        {
            return new()
            {
                counter = Counter,
                state0 = State0,
                state1 = State1,
                state2 = State2,
                state3 = State3,
            };
        }
#endif
    }

    internal static class ModRunRngExtensions
    {
        public static int GetCounter(this StsRng rng)
        {
#if STS2_AT_LEAST_0_109_0
            return rng.ToSerializable().counter;
#else
            return rng.Counter;
#endif
        }

        public static StsRng FastForwarded(this StsRng rng, int counter)
        {
#if STS2_AT_LEAST_0_109_0
            for (var i = 0; i < counter; i++)
                rng.NextUnsignedLong();
#else
            if (counter > 0)
                rng.FastForwardCounter(counter);
#endif

            return rng;
        }
    }
}

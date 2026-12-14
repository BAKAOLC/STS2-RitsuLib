using CombatStateLike = MegaCrit.Sts2.Core.Combat.ICombatState;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.RunData;

namespace STS2RitsuLib.Combat.SecondaryResources
{
    /// <summary>
    ///     <para xml:lang="en">Saves and restores persistent secondary-resource state.</para>
    ///     <para xml:lang="zh-CN">保存和恢复需要持久化的次级资源状态。</para>
    /// </summary>
    public static class SecondaryResourcePersistence
    {
        private const string SaveKey = "secondary_resources";

        private static readonly RunSavedData<SecondaryResourceRunSaveState> SavedData =
            RunSavedDataStore.For(Const.ModId).Register<SecondaryResourceRunSaveState>(
                SaveKey,
                () => new(),
                new() { WritePolicy = RunSavedDataWritePolicy.WhenNonDefault });

        private static readonly Lock InitializeGate = new();
        private static bool _initialized;
        private static bool _initializing;

        /// <summary>
        ///     <para xml:lang="en">Registers the combat lifecycle handlers used for persistence.</para>
        ///     <para xml:lang="zh-CN">注册持久化所用的战斗生命周期处理器。</para>
        /// </summary>
        public static void Initialize()
        {
            lock (InitializeGate)
            {
                if (_initialized || _initializing)
                    return;

                _initializing = true;
            }

            IDisposable? startingSubscription = null;
            IDisposable? endedSubscription = null;
            try
            {
                startingSubscription =
                    RitsuLibFramework.SubscribeLifecycle<CombatStartingEvent>(OnCombatStarting);
                endedSubscription =
                    RitsuLibFramework.SubscribeLifecycle<CombatEndedEvent>(OnCombatEnded);
                lock (InitializeGate)
                {
                    _initialized = true;
                }
            }
            catch
            {
                endedSubscription?.Dispose();
                startingSubscription?.Dispose();
                throw;
            }
            finally
            {
                lock (InitializeGate)
                {
                    _initializing = false;
                }
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a serializable snapshot of persistent secondary-resource amounts for all players in the combat.
        ///         Run-scoped resources are always included; combat-scoped resources are included only when
        ///         <paramref name="includeCombatScoped" /> is <see langword="true" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为战斗中所有玩家创建可序列化的持久化次级资源数量快照。始终包含本局范围的资源；仅当
        ///         <paramref name="includeCombatScoped" /> 为 <see langword="true" /> 时包含战斗范围的资源。
        ///     </para>
        /// </summary>
        /// <param name="combatState">
        ///     <para xml:lang="en">The combat state whose players are captured into the snapshot.</para>
        ///     <para xml:lang="zh-CN">要捕获玩家资源状态的战斗状态。</para>
        /// </param>
        /// <param name="includeCombatScoped">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to also capture <see cref="SecondaryResourcePersistencePolicy.Combat" />
        ///         resources; <see langword="false" /> to capture only <see cref="SecondaryResourcePersistencePolicy.Run" />
        ///         resources.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时同时捕获 <see cref="SecondaryResourcePersistencePolicy.Combat" />
        ///         范围的资源；为 <see langword="false" /> 时仅捕获 <see cref="SecondaryResourcePersistencePolicy.Run" />
        ///         范围的资源。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A serializable snapshot containing the captured amounts, or an empty snapshot if no secondary resources
        ///         are registered.
        ///     </para>
        ///     <para xml:lang="zh-CN">包含已捕获数量的可序列化快照；若未注册任何次级资源，则返回空快照。</para>
        /// </returns>
        public static SecondaryResourceRunSaveState CreateSnapshot(
            CombatStateLike combatState,
            bool includeCombatScoped)
        {
            ArgumentNullException.ThrowIfNull(combatState);

            var snapshot = new SecondaryResourceRunSaveState();
            if (!ModSecondaryResourceRegistry.HasAny)
                return snapshot;

            foreach (var player in combatState.Players)
                CapturePlayer(player, snapshot, includeCombatScoped);

            return snapshot;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Restores registered run- and combat-scoped secondary-resource values from a snapshot into a combat.
        ///     </para>
        ///     <para xml:lang="zh-CN">将快照中已注册的本局范围与战斗范围次级资源值恢复到战斗中。</para>
        /// </summary>
        /// <param name="combatState">
        ///     <para xml:lang="en">The target combat state whose matching players receive the restored values.</para>
        ///     <para xml:lang="zh-CN">接收恢复数值的目标战斗状态。</para>
        /// </param>
        /// <param name="snapshot">
        ///     <para xml:lang="en">The saved snapshot containing player resource amounts to restore.</para>
        ///     <para xml:lang="zh-CN">包含待恢复玩家资源数量的已保存快照。</para>
        /// </param>
        public static void RestoreSnapshot(CombatStateLike combatState, SecondaryResourceRunSaveState snapshot)
        {
            ArgumentNullException.ThrowIfNull(combatState);
            ArgumentNullException.ThrowIfNull(snapshot);

            if (!ModSecondaryResourceRegistry.HasAny)
                return;

            foreach (var player in combatState.Players)
                if (snapshot.PlayerAmounts.TryGetValue(player.NetId, out var amounts))
                    RestorePlayer(player, amounts);
        }

        internal static void SyncRunScopedToSavedData(RunState runState, CombatStateLike combatState)
        {
            if (!ModSecondaryResourceRegistry.HasAny)
            {
                SavedData.Remove(runState);
                return;
            }

            var snapshot = CreateSnapshot(combatState, false);
            if (snapshot.IsEmpty)
                SavedData.Remove(runState);
            else
                SavedData.Set(runState, snapshot);
        }

        private static void OnCombatStarting(CombatStartingEvent evt)
        {
            if (!ModSecondaryResourceRegistry.HasAny ||
                evt.RunState is not RunState runState ||
                evt.CombatState == null ||
                !SavedData.TryGet(runState, out var snapshot))
                return;

            RestoreSnapshot(evt.CombatState, snapshot);
        }

        private static void OnCombatEnded(CombatEndedEvent evt)
        {
            if (evt is { RunState: RunState runState, CombatState: not null })
                SyncRunScopedToSavedData(runState, evt.CombatState);
        }

        private static void CapturePlayer(
            Player player,
            SecondaryResourceRunSaveState snapshot,
            bool includeCombatScoped)
        {
            if (!SecondaryResourceStateStore.TryGet(player, out var state))
                return;

            foreach (var (resourceId, amount) in state.Snapshot())
            {
                if (!ModSecondaryResourceRegistry.TryGet(resourceId, out var definition))
                    continue;

                if (definition.PersistencePolicy == SecondaryResourcePersistencePolicy.Run ||
                    (includeCombatScoped && definition.PersistencePolicy == SecondaryResourcePersistencePolicy.Combat))
                    snapshot.Set(player.NetId, resourceId, amount);
            }
        }

        private static void RestorePlayer(Player player, Dictionary<string, int> amounts)
        {
            foreach (var (resourceId, amount) in amounts)
            {
                if (!ModSecondaryResourceRegistry.TryGet(resourceId, out var definition))
                    continue;

                if (definition.PersistencePolicy is SecondaryResourcePersistencePolicy.Run
                    or SecondaryResourcePersistencePolicy.Combat)
                    SecondaryResourceStateStore.SetFromPersistence(player, resourceId, amount);
            }
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Stores serializable secondary-resource state grouped by player network ID.</para>
    ///     <para xml:lang="zh-CN">存储按玩家网络 ID 分组的可序列化次级资源状态。</para>
    /// </summary>
    public sealed class SecondaryResourceRunSaveState
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Saved resource amounts indexed first by player network ID and then by resource ID.
        ///     </para>
        ///     <para xml:lang="zh-CN">已保存的资源数量映射，外层按玩家网络 ID 索引，内层按资源 ID 索引。</para>
        /// </summary>
        public Dictionary<ulong, Dictionary<string, int>> PlayerAmounts { get; set; } = [];

        /// <summary>
        ///     <para xml:lang="en">
        ///         Indicates whether the snapshot contains no stored resource amounts for any player.
        ///     </para>
        ///     <para xml:lang="zh-CN">指示快照中是否未为任何玩家存储资源数量。</para>
        /// </summary>
        public bool IsEmpty => PlayerAmounts.Count == 0 ||
                               PlayerAmounts.Values.All(static amounts => amounts.Count == 0);

        internal void Set(ulong playerNetId, string resourceId, int amount)
        {
            if (!PlayerAmounts.TryGetValue(playerNetId, out var amounts))
            {
                amounts = new(StringComparer.OrdinalIgnoreCase);
                PlayerAmounts[playerNetId] = amounts;
            }

            amounts[resourceId] = amount;
        }
    }
}

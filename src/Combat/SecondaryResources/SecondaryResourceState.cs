using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Utils;

namespace STS2RitsuLib.Combat.SecondaryResources
{
    /// <summary>
    ///     <para xml:lang="en">Stores one player's mutable secondary-resource amounts for a combat.</para>
    ///     <para xml:lang="zh-CN">存储一名玩家在一场战斗中的可变次级资源数量。</para>
    /// </summary>
    public sealed class SecondaryResourceState
    {
        private readonly Dictionary<string, int> _amounts = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        ///     <para xml:lang="en">Indicates whether at least one resource amount has been stored explicitly.</para>
        ///     <para xml:lang="zh-CN">指示是否至少已显式存储了一项资源数量。</para>
        /// </summary>
        public bool HasValues => _amounts.Count > 0;

        /// <summary>
        ///     <para xml:lang="en">Occurs after a resource's effective amount changes.</para>
        ///     <para xml:lang="zh-CN">在资源的实际数量变化后发生。</para>
        /// </summary>
        public event Action<SecondaryResourceChangedEvent>? Changed;

        /// <summary>
        ///     <para xml:lang="en">Gets the current amount without creating state for an unknown resource.</para>
        ///     <para xml:lang="zh-CN">获取当前数量，且不会为未知资源创建状态。</para>
        /// </summary>
        /// <param name="resourceId">
        ///     <para xml:lang="en">The secondary-resource identifier to query.</para>
        ///     <para xml:lang="zh-CN">要查询的次级资源标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The stored amount, the clamped default amount for a registered resource, or <c>0</c> if unregistered.
        ///     </para>
        ///     <para xml:lang="zh-CN">已存储的数量；若尚未存储则返回已注册资源的钳制默认数量，未注册时返回 <c>0</c>。</para>
        /// </returns>
        public int Get(string resourceId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(resourceId);

            if (_amounts.TryGetValue(resourceId.Trim(), out var amount))
                return amount;

            return !ModSecondaryResourceRegistry.TryGet(resourceId, out var definition)
                ? 0
                : Clamp(definition, definition.DefaultAmount);
        }

        /// <summary>
        ///     <para xml:lang="en">Returns a key-sorted snapshot of explicitly stored amounts.</para>
        ///     <para xml:lang="zh-CN">返回按键排序的显式存储数量快照。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">
        ///         A case-insensitive dictionary containing all explicitly stored amounts ordered by resource identifier.
        ///     </para>
        ///     <para xml:lang="zh-CN">按资源标识符排序、不区分大小写的显式存储数量字典。</para>
        /// </returns>
        public IReadOnlyDictionary<string, int> Snapshot()
        {
            return _amounts
                .OrderBy(static pair => pair.Key, StringComparer.Ordinal)
                .ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.OrdinalIgnoreCase);
        }

        internal int Set(
            Player player,
            SecondaryResourceDefinition definition,
            int amount,
            SecondaryResourceChangeReason reason,
            AbstractModel? source,
            bool emit = true)
        {
            ArgumentNullException.ThrowIfNull(player);
            ArgumentNullException.ThrowIfNull(definition);

            var oldAmount = Get(definition.Id);
            var newAmount = Clamp(player, definition, amount);
            if (oldAmount == newAmount)
            {
                _amounts.TryAdd(definition.Id, newAmount);
                return newAmount;
            }

            _amounts[definition.Id] = newAmount;
            if (emit)
                Changed?.Invoke(new(player, definition, oldAmount, newAmount, reason, source));

            return newAmount;
        }

        internal bool Remove(string resourceId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(resourceId);
            return _amounts.Remove(resourceId.Trim());
        }

        private static int Clamp(
            Player player,
            SecondaryResourceDefinition definition,
            int amount)
        {
            var hardClamped = Clamp(definition, amount);
            if (!definition.ClampToMaxAmount)
                return hardClamped;

            return SecondaryResourceStateStore.GetMaxAmount(player, definition.Id) is { } maxAmount
                ? Math.Min(hardClamped, maxAmount)
                : hardClamped;
        }

        private static int Clamp(SecondaryResourceDefinition definition, int amount)
        {
            return Math.Clamp(amount, definition.MinAmount, definition.HardMaxAmount);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">Describes a secondary-resource amount change notification.</para>
    ///     <para xml:lang="zh-CN">描述次级资源数量变化通知。</para>
    /// </summary>
    /// <param name="Player">
    ///     <para xml:lang="en">The player whose secondary-resource amount changed.</para>
    ///     <para xml:lang="zh-CN">次级资源数量发生变化的玩家。</para>
    /// </param>
    /// <param name="Definition">
    ///     <para xml:lang="en">The registered definition of the changed secondary resource.</para>
    ///     <para xml:lang="zh-CN">发生变化的次级资源定义。</para>
    /// </param>
    /// <param name="OldAmount">
    ///     <para xml:lang="en">The effective resource amount before the change.</para>
    ///     <para xml:lang="zh-CN">变化前的实际资源数量。</para>
    /// </param>
    /// <param name="NewAmount">
    ///     <para xml:lang="en">The effective resource amount after clamping and applying the change.</para>
    ///     <para xml:lang="zh-CN">钳制并应用变化后的实际资源数量。</para>
    /// </param>
    /// <param name="Reason">
    ///     <para xml:lang="en">The reason classifying why the amount changed.</para>
    ///     <para xml:lang="zh-CN">说明数量变化原因的分类值。</para>
    /// </param>
    /// <param name="Source">
    ///     <para xml:lang="en">The optional model responsible for the change.</para>
    ///     <para xml:lang="zh-CN">引起此次变化的可选模型。</para>
    /// </param>
    public sealed record SecondaryResourceChangedEvent(
        Player Player,
        SecondaryResourceDefinition Definition,
        int OldAmount,
        int NewAmount,
        SecondaryResourceChangeReason Reason,
        AbstractModel? Source)
    {
        /// <summary>
        ///     <para xml:lang="en">Saturating signed difference from the old amount to the new amount.</para>
        ///     <para xml:lang="zh-CN">从旧数量到新数量的饱和带符号差值。</para>
        /// </summary>
        public int Delta => SecondaryResourceAmountMath.SubtractSaturating(NewAmount, OldAmount);
    }

    /// <summary>
    ///     <para xml:lang="en">Provides per-player storage for secondary-resource combat state.</para>
    ///     <para xml:lang="zh-CN">提供按玩家划分的次级资源战斗状态存储。</para>
    /// </summary>
    public static class SecondaryResourceStateStore
    {
        private static readonly AttachedState<PlayerCombatState, SecondaryResourceState> States = new(() => new());

        /// <summary>
        ///     <para xml:lang="en">
        ///         Gets or creates state for <paramref name="player" /> when at least one resource is registered.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         至少注册了一个资源时，获取或创建 <paramref name="player" /> 的状态。
        ///     </para>
        /// </summary>
        /// <param name="player">
        ///     <para xml:lang="en">The player whose combat secondary-resource state is retrieved.</para>
        ///     <para xml:lang="zh-CN">要获取次级资源战斗状态的玩家。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The <see cref="SecondaryResourceState" /> attached to <paramref name="player" />.</para>
        ///     <para xml:lang="zh-CN">附加到 <paramref name="player" /> 的 <see cref="SecondaryResourceState" />。</para>
        /// </returns>
        public static SecondaryResourceState Get(Player player)
        {
            ArgumentNullException.ThrowIfNull(player);

            return !ModSecondaryResourceRegistry.HasAny
                ? throw new InvalidOperationException("No secondary resources are registered.")
                : States.GetOrCreate(GetPlayerCombatState(player));
        }

        /// <summary>
        ///     <para xml:lang="en">Attempts to get existing state without creating it.</para>
        ///     <para xml:lang="zh-CN">尝试获取现有状态，且不会创建状态。</para>
        /// </summary>
        /// <param name="player">
        ///     <para xml:lang="en">The player whose state is queried.</para>
        ///     <para xml:lang="zh-CN">要查询状态的玩家。</para>
        /// </param>
        /// <param name="state">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="true" />, receives the player's existing state.
        ///     </para>
        ///     <para xml:lang="zh-CN">当此方法返回 <see langword="true" /> 时，接收玩家现有的资源状态。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if <paramref name="player" /> has an initialized combat state; otherwise,
        ///         <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         若 <paramref name="player" /> 已存在初始化后的次级资源状态，则返回 <see langword="true" />；否则返回
        ///         <see langword="false" />。
        ///     </para>
        /// </returns>
        public static bool TryGet(Player player, out SecondaryResourceState state)
        {
            ArgumentNullException.ThrowIfNull(player);
            state = null!;

            return ModSecondaryResourceRegistry.HasAny &&
                   player.PlayerCombatState != null &&
                   States.TryGetValue(player.PlayerCombatState, out state!);
        }

        /// <summary>
        ///     <para xml:lang="en">Gets a current amount without creating player state.</para>
        ///     <para xml:lang="zh-CN">获取当前数量，且不会创建玩家状态。</para>
        /// </summary>
        /// <param name="player">
        ///     <para xml:lang="en">The player whose resource amount is queried.</para>
        ///     <para xml:lang="zh-CN">要查询资源数量的玩家。</para>
        /// </param>
        /// <param name="resourceId">
        ///     <para xml:lang="en">The secondary-resource identifier to query.</para>
        ///     <para xml:lang="zh-CN">要查询的次级资源标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The player's current amount, the resource's clamped default amount, or <c>0</c> if unregistered.
        ///     </para>
        ///     <para xml:lang="zh-CN">玩家当前的资源数量、资源的钳制默认数量，或未注册时返回 <c>0</c>。</para>
        /// </returns>
        public static int GetAmount(Player player, string resourceId)
        {
            ArgumentNullException.ThrowIfNull(player);
            ArgumentException.ThrowIfNullOrWhiteSpace(resourceId);

            if (!ModSecondaryResourceRegistry.HasAny)
                return 0;

            if (TryGet(player, out var state))
                return state.Get(resourceId);

            return ModSecondaryResourceRegistry.TryGet(resourceId, out var definition)
                ? Math.Clamp(definition.DefaultAmount, definition.MinAmount, definition.HardMaxAmount)
                : 0;
        }

        /// <summary>
        ///     <para xml:lang="en">Calculates the current maximum for a registered resource.</para>
        ///     <para xml:lang="zh-CN">计算已注册资源的当前最大数量。</para>
        /// </summary>
        /// <param name="player">
        ///     <para xml:lang="en">The player whose effective resource maximum is evaluated.</para>
        ///     <para xml:lang="zh-CN">要计算有效资源最大值的玩家。</para>
        /// </param>
        /// <param name="resourceId">
        ///     <para xml:lang="en">The registered secondary-resource identifier to evaluate.</para>
        ///     <para xml:lang="zh-CN">要计算的已注册次级资源标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The hook-adjusted and clamped maximum amount, or <see langword="null" /> if the resource is
        ///         unregistered or defines no base maximum.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         经钩子修正并钳制后的最大数量；若资源未注册或未定义基础最大值，则返回 <see langword="null" />。
        ///     </para>
        /// </returns>
        public static int? GetMaxAmount(Player player, string resourceId)
        {
            ArgumentNullException.ThrowIfNull(player);
            ArgumentException.ThrowIfNullOrWhiteSpace(resourceId);

            if (!ModSecondaryResourceRegistry.TryGet(resourceId, out var definition) ||
                definition.BaseMaxAmount == null)
                return null;

            var combatState = player.Creature?.CombatState;
            if (combatState == null)
                return Math.Clamp(definition.BaseMaxAmount.Value, definition.MinAmount, definition.HardMaxAmount);

            var context = new SecondaryResourceMaxContext(combatState, player, definition);
            var modified = SecondaryResourceHook.ModifyMaxAmount(context, definition.BaseMaxAmount.Value);
            return SecondaryResourceAmountMath.FloorAndClamp(
                modified,
                definition.MinAmount,
                definition.HardMaxAmount);
        }

        internal static void SetFromPersistence(Player player, string resourceId, int amount)
        {
            if (!ModSecondaryResourceRegistry.TryGet(resourceId, out var definition))
                return;

            Get(player).Set(player, definition, amount, SecondaryResourceChangeReason.Set, null, false);
        }

        private static PlayerCombatState GetPlayerCombatState(Player player)
        {
            return player.PlayerCombatState ??
                   throw new InvalidOperationException("Player does not have a combat state.");
        }
    }

    internal static class SecondaryResourceAmountMath
    {
        public static int AddSaturating(int left, int right)
        {
            return (int)Math.Clamp((long)left + right, int.MinValue, int.MaxValue);
        }

        public static int SubtractSaturating(int left, int right)
        {
            return (int)Math.Clamp((long)left - right, int.MinValue, int.MaxValue);
        }

        public static int FloorAndClamp(decimal value, int min, int max)
        {
            return (int)Math.Clamp(decimal.Floor(value), min, max);
        }

        public static int CeilingAndClamp(decimal value, int min, int max)
        {
            return (int)Math.Clamp(decimal.Ceiling(value), min, max);
        }

        public static int MultiplyNonNegativeSaturating(int left, int right)
        {
            return (int)Math.Min(int.MaxValue, (long)Math.Max(0, left) * Math.Max(0, right));
        }

        public static int RoundAndClamp(decimal value, int min, int max)
        {
            return (int)Math.Clamp(decimal.Round(value, 0, MidpointRounding.ToEven), min, max);
        }

        public static int TruncateAndClamp(decimal value, int min, int max)
        {
            return (int)Math.Clamp(decimal.Truncate(value), min, max);
        }
    }
}

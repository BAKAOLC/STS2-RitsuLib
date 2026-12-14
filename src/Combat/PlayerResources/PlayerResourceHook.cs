using CombatStateLike = MegaCrit.Sts2.Core.Combat.ICombatState;
using MegaCrit.Sts2.Core.Entities.Players;
using STS2RitsuLib.Models.Capabilities;

namespace STS2RitsuLib.Combat.PlayerResources
{
    /// <summary>
    ///     <para xml:lang="en">Dispatches built-in player-resource hooks to models, capabilities, and global listeners.</para>
    ///     <para xml:lang="zh-CN">将游戏内置玩家资源钩子分发给模型、模型能力和全局监听器。</para>
    /// </summary>
    public static class PlayerResourceHook
    {
        private static readonly ModelHookListenerRegistry<IPlayerResourceHookListener> GlobalListeners = new();

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers a process-wide listener. Effects owned by a model should normally implement
        ///         <see cref="IPlayerResourceHookListener" /> directly.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册进程级监听器。由模型持有的效果通常应直接实现 <see cref="IPlayerResourceHookListener" />。
        ///     </para>
        /// </summary>
        /// <param name="listener">
        ///     <para xml:lang="en">The process-wide hook listener to register.</para>
        ///     <para xml:lang="zh-CN">要注册的进程级钩子监听器。</para>
        /// </param>
        public static void RegisterGlobalListener(IPlayerResourceHookListener listener)
        {
            GlobalListeners.Register(listener);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Dispatches after-energy-gained hooks to active combat listeners and registered global listeners.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         向当前战斗中的活跃监听器与已注册的全局监听器分发获得能量后的钩子。
        ///     </para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The energy-gain event context.</para>
        ///     <para xml:lang="zh-CN">获得能量事件的上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task that completes after all invoked listeners finish.</para>
        ///     <para xml:lang="zh-CN">在所有被调用的监听器执行完成后完成的任务。</para>
        /// </returns>
        public static async Task AfterEnergyGained(PlayerResourceGainContext context)
        {
            foreach (var entry in IterateListeners(context.CombatState))
                await Invoke(entry, context, static (listener, ctx) => listener.AfterPlayerEnergyGained(ctx));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Dispatches after-stars-gained hooks to active combat listeners and registered global listeners.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         向当前战斗中的活跃监听器与已注册的全局监听器分发获得辉星后的钩子。
        ///     </para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The stars-gain event context.</para>
        ///     <para xml:lang="zh-CN">获得辉星事件的上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task that completes after all invoked listeners finish.</para>
        ///     <para xml:lang="zh-CN">在所有被调用的监听器执行完成后完成的任务。</para>
        /// </returns>
        public static async Task AfterStarsGained(PlayerResourceGainContext context)
        {
            foreach (var entry in IterateListeners(context.CombatState))
                await Invoke(entry, context, static (listener, ctx) => listener.AfterPlayerStarsGained(ctx));
        }

        internal static async Task AfterEnergyGainedIfChanged(Player player, int oldAmount)
        {
            if (!TryCreateGainContext(player, PlayerResourceKind.Energy, oldAmount, out var context))
                return;

            await AfterEnergyGained(context);
        }

        internal static async Task AfterStarsGainedIfChanged(Player player, int oldAmount)
        {
            if (!TryCreateGainContext(player, PlayerResourceKind.Stars, oldAmount, out var context))
                return;

            await AfterStarsGained(context);
        }

        private static bool TryCreateGainContext(
            Player player,
            PlayerResourceKind resource,
            int oldAmount,
            out PlayerResourceGainContext context)
        {
            context = default;

            if (player.PlayerCombatState == null || player.Creature?.CombatState is not { } combatState)
                return false;

            var newAmount = resource switch
            {
                PlayerResourceKind.Energy => player.PlayerCombatState.Energy,
                PlayerResourceKind.Stars => player.PlayerCombatState.Stars,
                _ => oldAmount,
            };

            var amount = newAmount - oldAmount;
            if (amount <= 0)
                return false;

            context = new(combatState, player, resource, amount, oldAmount, newAmount);
            return true;
        }

        private static IEnumerable<ModelHookListener<IPlayerResourceHookListener>> IterateListeners(
            CombatStateLike combatState)
        {
            return ModelHookListenerDispatcher.FromCombat(combatState, GlobalListeners);
        }

        private static async Task Invoke(
            ModelHookListener<IPlayerResourceHookListener> entry,
            PlayerResourceGainContext context,
            Func<IPlayerResourceHookListener, PlayerResourceGainContext, Task> callback)
        {
            await callback(entry.Listener, context);
            entry.Model?.InvokeExecutionFinished();
        }
    }
}

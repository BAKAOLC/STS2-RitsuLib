namespace STS2RitsuLib.Combat.PlayerResources
{
    /// <summary>
    ///     <para xml:lang="en">Defines optional gameplay hooks for built-in player resources.</para>
    ///     <para xml:lang="zh-CN">定义游戏内置玩家资源的可选钩子。</para>
    /// </summary>
    public interface IPlayerResourceHookListener
    {
        /// <summary>
        ///     <para xml:lang="en">Runs after the player gains energy through <c>PlayerCmd.GainEnergy</c>.</para>
        ///     <para xml:lang="zh-CN">在玩家通过 <c>PlayerCmd.GainEnergy</c> 获得能量后运行。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The context describing the player and the energy gained.</para>
        ///     <para xml:lang="zh-CN">描述玩家及所获得能量的上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task that completes when post-gain handling finishes.</para>
        ///     <para xml:lang="zh-CN">在获得后处理完成时完成的任务。</para>
        /// </returns>
        Task AfterPlayerEnergyGained(PlayerResourceGainContext context)
        {
            return Task.CompletedTask;
        }

        /// <summary>
        ///     <para xml:lang="en">Runs after the player gains stars through <c>PlayerCmd.GainStars</c>.</para>
        ///     <para xml:lang="zh-CN">在玩家通过 <c>PlayerCmd.GainStars</c> 获得辉星后运行。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The context describing the player and the stars gained.</para>
        ///     <para xml:lang="zh-CN">描述玩家及所获得辉星的上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task that completes when post-gain handling finishes.</para>
        ///     <para xml:lang="zh-CN">在获得后处理完成时完成的任务。</para>
        /// </returns>
        Task AfterPlayerStarsGained(PlayerResourceGainContext context)
        {
            return Task.CompletedTask;
        }
    }
}

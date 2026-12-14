namespace STS2RitsuLib.Combat.AttackHits
{
    /// <summary>
    ///     <para xml:lang="en">Defines optional hooks for individual attack hits.</para>
    ///     <para xml:lang="zh-CN">定义单次攻击命中的可选钩子。</para>
    /// </summary>
    public interface IAttackHitHookListener
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Runs before the hit's damage command. Game commands may be awaited here, and mutable inputs on
        ///         <see cref="AttackHitContext" /> affect only this hit.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在此次命中的伤害命令执行前运行。可在此等待游戏命令；修改 <see cref="AttackHitContext" /> 中的输入
        ///         只影响此次命中。
        ///     </para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">The mutable context for the current attack hit.</para>
        ///     <para xml:lang="zh-CN">当前攻击命中的可变上下文。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task that completes when before-hit handling finishes.</para>
        ///     <para xml:lang="zh-CN">在前置命中处理完成时完成的任务。</para>
        /// </returns>
        Task BeforeAttackHit(AttackHitContext context)
        {
            return Task.CompletedTask;
        }

        /// <summary>
        ///     <para xml:lang="en">Runs after the hit's damage command resolves.</para>
        ///     <para xml:lang="zh-CN">在此次命中的伤害命令结算后运行。</para>
        /// </summary>
        /// <param name="context">
        ///     <para xml:lang="en">
        ///         The context for the resolved attack hit, including <see cref="AttackHitContext.Results" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">已结算攻击命中的上下文，包含 <see cref="AttackHitContext.Results" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A task that completes when after-hit handling finishes.</para>
        ///     <para xml:lang="zh-CN">在后置命中处理完成时完成的任务。</para>
        /// </returns>
        Task AfterAttackHit(AttackHitContext context)
        {
            return Task.CompletedTask;
        }
    }
}

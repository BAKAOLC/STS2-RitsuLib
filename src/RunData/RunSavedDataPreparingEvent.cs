using MegaCrit.Sts2.Core.Runs;

namespace STS2RitsuLib.RunData
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Notifies mods before run saved data is exported for authoritative new-run initialization.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在为权威端的新一局游戏初始化导出局内保存数据前通知模组。
    ///     </para>
    /// </summary>
    /// <param name="RunState">
    ///     <para xml:lang="en">The newly constructed run state whose saved data is about to be exported.</para>
    ///     <para xml:lang="zh-CN">即将导出保存数据的新建局内状态。</para>
    /// </param>
    /// <param name="IsMultiplayer">
    ///     <para xml:lang="en"><see langword="true" /> if the run is a multiplayer session; otherwise, <see langword="false" />.</para>
    ///     <para xml:lang="zh-CN">若本局为多人会话，则为 <see langword="true" />；否则为 <see langword="false" />。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp at which the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件发生时的 UTC 时间戳。</para>
    /// </param>
    public sealed record RunSavedDataPreparingEvent(
        RunState RunState,
        bool IsMultiplayer,
        DateTimeOffset OccurredAtUtc) : IFrameworkLifecycleEvent;
}

using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;

namespace STS2RitsuLib.RunData
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Notifies mods that start-run lobby staging data can be read or changed before it is committed to the run.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         通知模组可在开局大厅暂存数据提交到一局游戏前读取或修改这些数据。
    ///     </para>
    /// </summary>
    /// <param name="Lobby">
    ///     <para xml:lang="en">The start-run lobby session associated with the staging update.</para>
    ///     <para xml:lang="zh-CN">与此次暂存更新关联的开局大厅会话。</para>
    /// </param>
    /// <param name="IsMultiplayer">
    ///     <para xml:lang="en"><see langword="true" /> if the lobby is a multiplayer session; otherwise, <see langword="false" />.</para>
    ///     <para xml:lang="zh-CN">若该大厅属于多人会话，则为 <see langword="true" />；否则为 <see langword="false" />。</para>
    /// </param>
    /// <param name="IsHost">
    ///     <para xml:lang="en"><see langword="true" /> if the local peer is the lobby host; otherwise, <see langword="false" />.</para>
    ///     <para xml:lang="zh-CN">若本地端是大厅主机，则为 <see langword="true" />；否则为 <see langword="false" />。</para>
    /// </param>
    /// <param name="Reason">
    ///     <para xml:lang="en">The reason this staging event was raised.</para>
    ///     <para xml:lang="zh-CN">触发此暂存事件的原因。</para>
    /// </param>
    /// <param name="OccurredAtUtc">
    ///     <para xml:lang="en">UTC timestamp at which the event was raised.</para>
    ///     <para xml:lang="zh-CN">事件发生时的 UTC 时间戳。</para>
    /// </param>
    public sealed record RunSavedDataLobbyStagingEvent(
        StartRunLobby Lobby,
        bool IsMultiplayer,
        bool IsHost,
        RunSavedDataLobbyStagingReason Reason,
        DateTimeOffset OccurredAtUtc) : IFrameworkLifecycleEvent;
}

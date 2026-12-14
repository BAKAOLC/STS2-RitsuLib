using STS2RitsuLib.Utils.Persistence.Migration;

namespace STS2RitsuLib.RunData
{
    /// <summary>
    ///     <para xml:lang="en">Configures a run saved-data slot.</para>
    ///     <para xml:lang="zh-CN">配置局内保存数据槽位。</para>
    /// </summary>
    public sealed class RunSavedDataOptions
    {
        /// <summary>
        ///     <para xml:lang="en">Current schema version written when serializing this slot; defaults to <c>1</c>.</para>
        ///     <para xml:lang="zh-CN">序列化此槽位时写入的当前架构版本；默认为 <c>1</c>。</para>
        /// </summary>
        public int SchemaVersion { get; init; } = 1;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Policy controlling when this slot is serialized into saved run data; defaults to
        ///         <see cref="RunSavedDataWritePolicy.WhenSet" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         决定何时将此槽位序列化到局内存档的写入策略；默认为 <see cref="RunSavedDataWritePolicy.WhenSet" />。
        ///     </para>
        /// </summary>
        public RunSavedDataWritePolicy WritePolicy { get; init; } = RunSavedDataWritePolicy.WhenSet;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Whether writes through <see cref="RunSavedDataLobbyScope{T}" /> or
        ///         <see cref="PlayerRunSavedDataLobbyScope{T}" /> automatically push a contribution update in multiplayer;
        ///         defaults to <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在多人游戏中通过 <see cref="RunSavedDataLobbyScope{T}" /> 或
        ///         <see cref="PlayerRunSavedDataLobbyScope{T}" /> 写入后是否自动推送贡献更新；默认为
        ///         <see langword="false" />。
        ///     </para>
        /// </summary>
        public bool SyncLobbyOnChange { get; init; }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Optional schema migrations applied when loading data persisted with an older
        ///         <see cref="SchemaVersion" />, or <see langword="null" /> if none are defined.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         加载旧版 <see cref="SchemaVersion" /> 存档数据时应用的可选架构迁移列表；未定义时为
        ///         <see langword="null" />。
        ///     </para>
        /// </summary>
        public IReadOnlyList<IMigration>? Migrations { get; init; }
    }
}

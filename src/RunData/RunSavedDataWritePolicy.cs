namespace STS2RitsuLib.RunData
{
    /// <summary>
    ///     <para xml:lang="en">Specifies when a run saved-data slot is serialized into saved run data.</para>
    ///     <para xml:lang="zh-CN">指定局内保存数据槽位在何时写入存档。</para>
    /// </summary>
    public enum RunSavedDataWritePolicy
    {
        /// <summary>
        ///     <para xml:lang="en">Writes the slot only after a value is explicitly set or modified through the API.</para>
        ///     <para xml:lang="zh-CN">仅在通过 API 显式设置或修改槽位值后才写入存档。</para>
        /// </summary>
        WhenSet,

        /// <summary>
        ///     <para xml:lang="en">Writes the slot only when its current value differs from a newly created default value.</para>
        ///     <para xml:lang="zh-CN">仅在当前值与新建默认值不同时写入存档。</para>
        /// </summary>
        WhenNonDefault,

        /// <summary>
        ///     <para xml:lang="en">Writes the slot whenever it is registered and has a value present for the run.</para>
        ///     <para xml:lang="zh-CN">只要槽位已注册且在本局中存在有效值，就写入存档。</para>
        /// </summary>
        AlwaysWhenRegistered,
    }
}

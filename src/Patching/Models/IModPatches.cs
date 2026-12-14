using STS2RitsuLib.Patching.Core;

namespace STS2RitsuLib.Patching.Models
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Defines a group of mod patches that can register themselves with a <see cref="ModPatcher" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         定义一组可自行注册到 <see cref="ModPatcher" /> 的模组补丁。
    ///     </para>
    /// </summary>
    public interface IModPatches
    {
        /// <summary>
        ///     <para xml:lang="en">Registers all patches in this group with <paramref name="patcher" />.</para>
        ///     <para xml:lang="zh-CN">将此补丁组中的所有补丁注册到 <paramref name="patcher" />。</para>
        /// </summary>
        /// <param name="patcher">
        ///     <para xml:lang="en">Patcher instance that receives the registered patches.</para>
        ///     <para xml:lang="zh-CN">接收所注册补丁的补丁器实例。</para>
        /// </param>
        static abstract void AddTo(ModPatcher patcher);
    }
}

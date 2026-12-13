using Godot;
using MegaCrit.Sts2.Core.Nodes;

namespace STS2RitsuLib.Scaffolding.Godot
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides main-thread-safe Godot node tree mutations matching the base game's <c>GodotTreeExtensions</c> behavior.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         提供与原版 <c>GodotTreeExtensions</c> 行为一致的主线程安全 Godot 节点树操作。
    ///     </para>
    /// </summary>
    public static class RitsuGodotTreeCompat
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Adds a child immediately or defers the call using the same conditions as the base game's
        ///         <c>MegaCrit.Sts2.Core.Helpers.GodotTreeExtensions.AddChildSafely</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         按照游戏 <c>MegaCrit.Sts2.Core.Helpers.GodotTreeExtensions.AddChildSafely</c> 的相同条件，
        ///         立即添加子节点或延迟调用。
        ///     </para>
        /// </summary>
        public static void AddChildSafely(Node parent, Node? child)
        {
            if (child == null || !GodotObject.IsInstanceValid(parent))
                return;

            if (NGame.IsMainThread() && (parent.IsNodeReady() || !parent.IsInsideTree()))
            {
                parent.AddChild(child);
                return;
            }

            parent.CallDeferred(Node.MethodName.AddChild, child);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Moves a child immediately or defers the call using the same conditions as the base game's
        ///         <c>MegaCrit.Sts2.Core.Helpers.GodotTreeExtensions.MoveChildSafely</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         按照游戏 <c>MegaCrit.Sts2.Core.Helpers.GodotTreeExtensions.MoveChildSafely</c> 的相同条件，
        ///         立即移动子节点或延迟调用。
        ///     </para>
        /// </summary>
        public static void MoveChildSafely(Node parent, Node? child, int index)
        {
            if (child == null || !GodotObject.IsInstanceValid(parent))
                return;

            if (NGame.IsMainThread() && (parent.IsNodeReady() || !parent.IsInsideTree()))
            {
                parent.MoveChild(child, index);
                return;
            }

            parent.CallDeferred(Node.MethodName.MoveChild, child, index);
        }
    }
}

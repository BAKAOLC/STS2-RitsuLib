using Godot;
using STS2RitsuLib.Scaffolding.Visuals.Definition;

namespace STS2RitsuLib.Scaffolding.Godot
{
    /// <summary>
    ///     <para xml:lang="en">Defines the public typed factory contract used by <see cref="RitsuGodotNodeFactories" />.</para>
    ///     <para xml:lang="zh-CN">定义 <see cref="RitsuGodotNodeFactories" /> 使用的公开强类型工厂契约。</para>
    /// </summary>
    /// <typeparam name="TNode">
    ///     <para xml:lang="en">The Godot <see cref="Node" /> type produced by this factory.</para>
    ///     <para xml:lang="zh-CN">此工厂生成的 Godot <see cref="Node" /> 类型。</para>
    /// </typeparam>
    public interface IRitsuGodotNodeFactory<out TNode> where TNode : Node
    {
        /// <summary>
        ///     <para xml:lang="en">Converts an instantiated Godot scene root into <typeparamref name="TNode" />.</para>
        ///     <para xml:lang="zh-CN">将已实例化的 Godot 场景根节点转换为 <typeparamref name="TNode" />。</para>
        /// </summary>
        /// <param name="source">
        ///     <para xml:lang="en">The instantiated scene root node to convert.</para>
        ///     <para xml:lang="zh-CN">要转换的已实例化场景根节点。</para>
        /// </param>
        /// <param name="style">
        ///     <para xml:lang="en">Optional visual style overrides to apply to the resulting node.</para>
        ///     <para xml:lang="zh-CN">要应用于结果节点的可选视觉样式覆盖。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The created <typeparamref name="TNode" /> instance.</para>
        ///     <para xml:lang="zh-CN">创建的 <typeparamref name="TNode" /> 实例。</para>
        /// </returns>
        TNode CreateFromNode(Node source, VisualNodeStyle? style);

        /// <summary>
        ///     <para xml:lang="en">Creates <typeparamref name="TNode" /> from a loaded resource or resource path.</para>
        ///     <para xml:lang="zh-CN">从已加载的资源或资源路径创建 <typeparamref name="TNode" />。</para>
        /// </summary>
        /// <param name="resource">
        ///     <para xml:lang="en">A loaded Godot resource, <see cref="PackedScene" />, or resource path supported by the factory.</para>
        ///     <para xml:lang="zh-CN">工厂支持的已加载 Godot 资源、<see cref="PackedScene" /> 或资源路径。</para>
        /// </param>
        /// <param name="style">
        ///     <para xml:lang="en">Optional visual style overrides to apply to the resulting node.</para>
        ///     <para xml:lang="zh-CN">要应用于结果节点的可选视觉样式覆盖。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The created <typeparamref name="TNode" /> instance.</para>
        ///     <para xml:lang="zh-CN">创建的 <typeparamref name="TNode" /> 实例。</para>
        /// </returns>
        TNode CreateFromResource(object resource, VisualNodeStyle? style);
    }
}

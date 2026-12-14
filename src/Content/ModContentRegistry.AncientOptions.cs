using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Scaffolding.Ancients.Options;

namespace STS2RitsuLib.Content
{
    public sealed partial class ModContentRegistry
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers an initial-option rule for <typeparamref name="TAncient" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">为先古之民 <typeparamref name="TAncient" /> 注册初始选项规则。</para>
        /// </summary>
        /// <typeparam name="TAncient">
        ///     <para xml:lang="en">Concrete <see cref="AncientEventModel" /> type to extend.</para>
        ///     <para xml:lang="zh-CN">要扩展的具体先古之民事件模型 <see cref="AncientEventModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="rule">
        ///     <para xml:lang="en">Option rule defining the condition, priority, and generated initial options.</para>
        ///     <para xml:lang="zh-CN">定义触发条件、优先级及生成初始选项的规则。</para>
        /// </param>
        public void RegisterAncientOption<TAncient>(ModAncientOptionRule rule)
            where TAncient : AncientEventModel
        {
            EnsureMutable("register ancient option rule");
            ModAncientOptionRegistry.Register<TAncient>(ModId, rule);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers an initial-option rule for <paramref name="ancientType" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">为先古之民 <paramref name="ancientType" /> 注册初始选项规则。</para>
        /// </summary>
        /// <param name="ancientType">
        ///     <para xml:lang="en">Concrete <see cref="AncientEventModel" /> type to extend.</para>
        ///     <para xml:lang="zh-CN">要扩展的具体先古之民事件模型 <see cref="AncientEventModel" /> 类型。</para>
        /// </param>
        /// <param name="rule">
        ///     <para xml:lang="en">Option rule defining the condition, priority, and generated initial options.</para>
        ///     <para xml:lang="zh-CN">定义触发条件、优先级及生成初始选项的规则。</para>
        /// </param>
        public void RegisterAncientOption(Type ancientType, ModAncientOptionRule rule)
        {
            ArgumentNullException.ThrowIfNull(ancientType);
            EnsureMutable($"register ancient option rule for '{ancientType.Name}'");
            ModAncientOptionRegistry.Register(ancientType, ModId, rule);
        }
    }
}

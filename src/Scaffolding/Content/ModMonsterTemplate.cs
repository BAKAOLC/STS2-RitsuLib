using Godot;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using STS2RitsuLib.Scaffolding.Content.Patches;
using STS2RitsuLib.Scaffolding.Visuals.StateMachine;

namespace STS2RitsuLib.Scaffolding.Content
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides a base <see cref="MonsterModel" /> for mods with optional combat-visual scene overrides,
    ///         runtime visual creation, and custom animation systems.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为模组提供基础 <see cref="MonsterModel" />，支持可选的战斗形象场景替换、运行时形象创建以及
    ///         自定义动画系统。
    ///     </para>
    /// </summary>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         Override <see cref="SetupCustomCombatAnimationStateMachine" /> when combat triggers should be handled
    ///         by a <see cref="ModAnimStateMachine" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         如需由 <see cref="ModAnimStateMachine" /> 处理战斗触发器，请重写
    ///         <see cref="SetupCustomCombatAnimationStateMachine" />。
    ///     </para>
    /// </remarks>
#pragma warning disable CS0618
    // Template keeps the obsolete IModMonsterCreatureVisualsFactory wired so existing derived classes and external
    // consumers that type-check against the old interface name continue to work.
    public abstract class ModMonsterTemplate : MonsterModel, IModMonsterAssetOverrides,
        IModCreatureVisualsFactory, IModMonsterCreatureVisualsFactory, IModCreatureAnimatorFactory,
        IModCreatureCombatAnimationStateMachineFactory, IModNonSpineAnimationStateMachineFactory
#pragma warning restore CS0618
    {
        CreatureAnimator? IModCreatureAnimatorFactory.TryCreateCreatureAnimator(MegaSprite controller)
        {
            return SetupCustomCreatureAnimator(controller);
        }

        ModAnimStateMachine? IModCreatureCombatAnimationStateMachineFactory.TryCreateCombatAnimationStateMachine(
            Node visualsRoot)
        {
            return ResolveCombatAnimationStateMachine(visualsRoot);
        }

        NCreatureVisuals? IModCreatureVisualsFactory.TryCreateCreatureVisuals()
        {
            return TryCreateCreatureVisuals();
        }

        /// <inheritdoc />
        public virtual MonsterAssetProfile AssetProfile => MonsterAssetProfile.Empty;

        /// <inheritdoc />
        public virtual string? CustomVisualsPath => AssetProfile.VisualsScenePath;

#pragma warning disable CS0618
        NCreatureVisuals? IModMonsterCreatureVisualsFactory.TryCreateCreatureVisuals()
        {
            return TryCreateCreatureVisuals();
        }
#pragma warning restore CS0618

        ModAnimStateMachine? IModNonSpineAnimationStateMachineFactory.TryCreateNonSpineAnimationStateMachine(
            Node visualsRoot)
        {
            return ResolveCombatAnimationStateMachine(visualsRoot);
        }

        private ModAnimStateMachine? ResolveCombatAnimationStateMachine(Node visualsRoot)
        {
            var fromNew = SetupCustomCombatAnimationStateMachine(visualsRoot, this);
#pragma warning disable CS0618
            return fromNew ?? SetupCustomNonSpineAnimationStateMachine(visualsRoot, this);
#pragma warning restore CS0618
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates combat visuals for this monster at runtime instead of loading a scene path.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在运行时为此怪物创建战斗形象，替代从场景路径加载。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The runtime-created <see cref="NCreatureVisuals" />, or <see langword="null" /> to fall back to
        ///         <see cref="CustomVisualsPath" /> or the base-game visuals path.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         运行时创建的 <see cref="NCreatureVisuals" />；返回 <see langword="null" /> 时回退到
        ///         <see cref="CustomVisualsPath" /> 或游戏本体形象路径。
        ///     </para>
        /// </returns>
        protected virtual NCreatureVisuals? TryCreateCreatureVisuals()
        {
            return null;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a custom Spine <see cref="CreatureAnimator" /> for this monster's combat visuals.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为此怪物的战斗形象创建自定义 Spine <see cref="CreatureAnimator" />。
        ///     </para>
        /// </summary>
        /// <param name="controller">
        ///     <para xml:lang="en">The Spine controller attached to the monster's combat visuals.</para>
        ///     <para xml:lang="zh-CN">附加到怪物战斗形象的 Spine 控制器。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The custom <see cref="CreatureAnimator" />, or <see langword="null" /> to defer to
        ///         <see cref="MonsterModel.GenerateAnimator" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         自定义的 <see cref="CreatureAnimator" />；返回 <see langword="null" /> 时交由
        ///         <see cref="MonsterModel.GenerateAnimator" /> 处理。
        ///     </para>
        /// </returns>
        protected virtual CreatureAnimator? SetupCustomCreatureAnimator(MegaSprite controller)
        {
            return null;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a <see cref="ModAnimStateMachine" /> to drive this monster's combat visuals. Any supported
        ///         backend may be used, including Spine through <see cref="ModAnimStateMachineBuilder.BuildSpine" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         创建用于驱动此怪物战斗形象的 <see cref="ModAnimStateMachine" />。可使用任意受支持的后端，包括通过
        ///         <see cref="ModAnimStateMachineBuilder.BuildSpine" /> 使用 Spine 后端。
        ///     </para>
        /// </summary>
        /// <param name="visualsRoot">
        ///     <para xml:lang="en">The root node of the monster's combat visuals.</para>
        ///     <para xml:lang="zh-CN">怪物战斗形象的根节点。</para>
        /// </param>
        /// <param name="monster">
        ///     <para xml:lang="en">The monster model instance, always <see langword="this" />.</para>
        ///     <para xml:lang="zh-CN">怪物模型实例，始终为 <see langword="this" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The configured <see cref="ModAnimStateMachine" />, or <see langword="null" /> to use the base
        ///         animation path.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         配置好的 <see cref="ModAnimStateMachine" />；返回 <see langword="null" /> 时使用游戏本体的动画路径。
        ///     </para>
        /// </returns>
        protected virtual ModAnimStateMachine? SetupCustomCombatAnimationStateMachine(Node visualsRoot,
            MonsterModel monster)
        {
            return null;
        }

        /// <inheritdoc cref="SetupCustomCombatAnimationStateMachine" />
        [Obsolete("Override SetupCustomCombatAnimationStateMachine instead.")]
        protected virtual ModAnimStateMachine? SetupCustomNonSpineAnimationStateMachine(Node visualsRoot,
            MonsterModel monster)
        {
            return null;
        }
    }
}

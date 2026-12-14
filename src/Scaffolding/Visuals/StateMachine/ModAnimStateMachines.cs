using Godot;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Scaffolding.Characters;
using STS2RitsuLib.Scaffolding.Visuals.Definition;

namespace STS2RitsuLib.Scaffolding.Visuals.StateMachine
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides convenience factories for the standard creature-animation state graph. They mirror BaseLib's
    ///         <c>CustomCharacterModel.SetupAnimationState</c> shape for Spine and for the non-Spine backends selected
    ///         from a visuals root.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为标准生物动画状态图提供便捷工厂。它们既适用于 Spine，也适用于从视觉根节点选择的非 Spine 后端，
    ///         状态图结构与 BaseLib 的 <c>CustomCharacterModel.SetupAnimationState</c> 对应。
    ///     </para>
    /// </summary>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         <see cref="Standard" /> produces a vanilla <see cref="CreatureAnimator" /> so callers can return it
    ///         directly from <see cref="CharacterModel.GenerateAnimator" />; this is the closest drop-in replacement
    ///         for the BaseLib helper.
    ///     </para>
    ///     <para xml:lang="en">
    ///         <see cref="StandardCue" /> produces a backend-agnostic <see cref="ModAnimStateMachine" /> for
    ///         non-Spine visuals rooted at a <see cref="Node" /> (cue frame sequences, Godot animation-tree state
    ///         machine, Godot animation player, or animated sprite).
    ///     </para>
    ///     <para xml:lang="en">
    ///         Terminal states (<c>Dead</c>) leave <see cref="ModAnimState.NextState" /> and
    ///         <see cref="AnimState.NextState" /> unset so completion does not auto-return to idle, matching the
    ///         vanilla behavior.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         <see cref="Standard" /> 会生成原版 <see cref="CreatureAnimator" />，调用方可以直接从
    ///         <see cref="CharacterModel.GenerateAnimator" /> 返回它；这是最接近 BaseLib 辅助方法的直接替代方案。
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         <see cref="StandardCue" /> 会为以 <see cref="Node" /> 为根的非 Spine 视觉生成
    ///         与后端无关的 <see cref="ModAnimStateMachine" />（视觉提示帧序列、Godot 动画树状态机、Godot
    ///         动画播放器或动画精灵）。
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         终止状态（<c>Dead</c>）会让 <see cref="ModAnimState.NextState" /> 与 <see cref="AnimState.NextState" />
    ///         保持未设置，因此完成后不会自动回到待机状态，与原版行为一致。
    ///     </para>
    /// </remarks>
    public static class ModAnimStateMachines
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Builds a Spine <see cref="CreatureAnimator" /> with the standard idle, dead, hit, attack, cast, and
        ///         relaxed triggers. An optional <see langword="null" /> name reuses the idle state.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         构建带有待机、死亡、受击、攻击、施放和放松触发器的 Spine <see cref="CreatureAnimator" />。
        ///         可选动画名为 <see langword="null" /> 时复用待机状态。
        ///     </para>
        /// </summary>
        /// <param name="controller">
        ///     <para xml:lang="en">The Spine <see cref="MegaSprite" /> controller driven by the animator.</para>
        ///     <para xml:lang="zh-CN">由动画器驱动的 Spine <see cref="MegaSprite" /> 控制器。</para>
        /// </param>
        /// <param name="idleName">
        ///     <para xml:lang="en">Required looping idle animation name.</para>
        ///     <para xml:lang="zh-CN">必填且循环播放的待机动画名称。</para>
        /// </param>
        /// <param name="deadName">
        ///     <para xml:lang="en">Optional death animation name; <see langword="null" /> reuses the idle state.</para>
        ///     <para xml:lang="zh-CN">可选的死亡动画名称；<see langword="null" /> 时复用待机状态。</para>
        /// </param>
        /// <param name="deadLoop">
        ///     <para xml:lang="en">Whether the death animation should loop.</para>
        ///     <para xml:lang="zh-CN">死亡动画是否循环播放。</para>
        /// </param>
        /// <param name="hitName">
        ///     <para xml:lang="en">Optional hit animation name; <see langword="null" /> reuses the idle state.</para>
        ///     <para xml:lang="zh-CN">可选的受击动画名称；<see langword="null" /> 时复用待机状态。</para>
        /// </param>
        /// <param name="hitLoop">
        ///     <para xml:lang="en">Whether the hit animation should loop.</para>
        ///     <para xml:lang="zh-CN">受击动画是否循环播放。</para>
        /// </param>
        /// <param name="attackName">
        ///     <para xml:lang="en">Optional attack animation name; <see langword="null" /> reuses the idle state.</para>
        ///     <para xml:lang="zh-CN">可选的攻击动画名称；<see langword="null" /> 时复用待机状态。</para>
        /// </param>
        /// <param name="attackLoop">
        ///     <para xml:lang="en">Whether the attack animation should loop.</para>
        ///     <para xml:lang="zh-CN">攻击动画是否循环播放。</para>
        /// </param>
        /// <param name="castName">
        ///     <para xml:lang="en">Optional cast animation name; <see langword="null" /> reuses the idle state.</para>
        ///     <para xml:lang="zh-CN">可选的施放动画名称；<see langword="null" /> 时复用待机状态。</para>
        /// </param>
        /// <param name="castLoop">
        ///     <para xml:lang="en">Whether the cast animation should loop.</para>
        ///     <para xml:lang="zh-CN">施放动画是否循环播放。</para>
        /// </param>
        /// <param name="relaxedName">
        ///     <para xml:lang="en">Optional relaxed animation name; <see langword="null" /> reuses the idle state.</para>
        ///     <para xml:lang="zh-CN">可选的放松动画名称；<see langword="null" /> 时复用待机状态。</para>
        /// </param>
        /// <param name="relaxedLoop">
        ///     <para xml:lang="en">Whether the relaxed animation should loop.</para>
        ///     <para xml:lang="zh-CN">放松动画是否循环播放。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A configured <see cref="CreatureAnimator" /> initialized in the idle state.</para>
        ///     <para xml:lang="zh-CN">已初始化为待机状态的 <see cref="CreatureAnimator" />。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="controller" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="controller" /> 为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <paramref name="idleName" /> is <see langword="null" />, empty, or whitespace; or any non-
        ///         <see langword="null" /> optional animation name is empty or whitespace.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="idleName" /> 为 <see langword="null" />、空字符串或仅含空白，或任意非
        ///         <see langword="null" /> 的可选动画名称为空字符串或仅含空白。
        ///     </para>
        /// </exception>
        public static CreatureAnimator Standard(MegaSprite controller,
            string idleName,
            string? deadName = null, bool deadLoop = false,
            string? hitName = null, bool hitLoop = false,
            string? attackName = null, bool attackLoop = false,
            string? castName = null, bool castLoop = false,
            string? relaxedName = null, bool relaxedLoop = true)
        {
            ArgumentNullException.ThrowIfNull(controller);
            ArgumentException.ThrowIfNullOrWhiteSpace(idleName);
            ValidateOptionalAnimationName(deadName, nameof(deadName));
            ValidateOptionalAnimationName(hitName, nameof(hitName));
            ValidateOptionalAnimationName(attackName, nameof(attackName));
            ValidateOptionalAnimationName(castName, nameof(castName));
            ValidateOptionalAnimationName(relaxedName, nameof(relaxedName));

            var idle = new AnimState(idleName, true);
            var dead = deadName == null ? idle : new(deadName, deadLoop);
            var hit = hitName == null
                ? idle
                : new(hitName, hitLoop) { NextState = idle };
            var attack = attackName == null
                ? idle
                : new(attackName, attackLoop) { NextState = idle };
            var cast = castName == null
                ? idle
                : new(castName, castLoop) { NextState = idle };

            AnimState relaxed;
            if (relaxedName == null)
            {
                relaxed = idle;
            }
            else
            {
                relaxed = new(relaxedName, relaxedLoop);
                relaxed.AddBranch("Idle", idle);
            }

            var animator = new CreatureAnimator(idle, controller);
            animator.AddAnyState("Idle", idle);
            animator.AddAnyState("Dead", dead);
            animator.AddAnyState("Hit", hit);
            animator.AddAnyState("Attack", attack);
            animator.AddAnyState("Cast", cast);
            animator.AddAnyState("Relaxed", relaxed);
            return animator;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Builds a non-Spine <see cref="ModAnimStateMachine" /> over <paramref name="visualsRoot" /> with the
        ///         standard idle, dead, hit, attack, cast, and relaxed triggers; optional <see langword="null" /> names
        ///         target the idle state.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在 <paramref name="visualsRoot" /> 上构建非 Spine <see cref="ModAnimStateMachine" />，含有标准的待机、
        ///         死亡、受击、攻击、施放和放松触发器；可选名称为 <see langword="null" /> 时会指向待机状态。
        ///     </para>
        /// </summary>
        /// <param name="visualsRoot">
        ///     <para xml:lang="en">Visual root node used by <see cref="CompositeBackendFactory" />.</para>
        ///     <para xml:lang="zh-CN"><see cref="CompositeBackendFactory" /> 使用的视觉根节点。</para>
        /// </param>
        /// <param name="character">
        ///     <para xml:lang="en">Optional character model used to discover cue sets.</para>
        ///     <para xml:lang="zh-CN">用于发现视觉提示集的可选角色模型。</para>
        /// </param>
        /// <param name="idleName">
        ///     <para xml:lang="en">Required looping idle animation ID.</para>
        ///     <para xml:lang="zh-CN">必填且循环播放的待机动画 ID。</para>
        /// </param>
        /// <param name="deadName">
        ///     <para xml:lang="en">Optional death animation ID; <see langword="null" /> targets idle.</para>
        ///     <para xml:lang="zh-CN">可选的死亡动画 ID；<see langword="null" /> 时指向待机动画。</para>
        /// </param>
        /// <param name="deadLoop">
        ///     <para xml:lang="en">Whether the death animation should loop.</para>
        ///     <para xml:lang="zh-CN">死亡动画是否循环。</para>
        /// </param>
        /// <param name="hitName">
        ///     <para xml:lang="en">Optional hit animation ID; <see langword="null" /> targets idle.</para>
        ///     <para xml:lang="zh-CN">可选的受击动画 ID；<see langword="null" /> 时指向待机动画。</para>
        /// </param>
        /// <param name="hitLoop">
        ///     <para xml:lang="en">Whether the hit animation should loop.</para>
        ///     <para xml:lang="zh-CN">受击动画是否循环。</para>
        /// </param>
        /// <param name="attackName">
        ///     <para xml:lang="en">Optional attack animation ID; <see langword="null" /> targets idle.</para>
        ///     <para xml:lang="zh-CN">可选的攻击动画 ID；<see langword="null" /> 时指向待机动画。</para>
        /// </param>
        /// <param name="attackLoop">
        ///     <para xml:lang="en">Whether the attack animation should loop.</para>
        ///     <para xml:lang="zh-CN">攻击动画是否循环。</para>
        /// </param>
        /// <param name="castName">
        ///     <para xml:lang="en">Optional cast animation ID; <see langword="null" /> targets idle.</para>
        ///     <para xml:lang="zh-CN">可选的施放动画 ID；<see langword="null" /> 时指向待机动画。</para>
        /// </param>
        /// <param name="castLoop">
        ///     <para xml:lang="en">Whether the cast animation should loop.</para>
        ///     <para xml:lang="zh-CN">施放动画是否循环。</para>
        /// </param>
        /// <param name="relaxedName">
        ///     <para xml:lang="en">Optional relaxed animation ID; <see langword="null" /> targets idle.</para>
        ///     <para xml:lang="zh-CN">可选的放松动画 ID；<see langword="null" /> 时指向待机动画。</para>
        /// </param>
        /// <param name="relaxedLoop">
        ///     <para xml:lang="en">Whether the relaxed animation should loop.</para>
        ///     <para xml:lang="zh-CN">放松动画是否循环。</para>
        /// </param>
        /// <param name="cueSet">
        ///     <para xml:lang="en">Optional explicit cue set, which takes precedence over character-derived cues.</para>
        ///     <para xml:lang="zh-CN">可选的显式视觉提示集，优先于从角色取得的视觉提示集。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A started <see cref="ModAnimStateMachine" /> initialized in the idle state.</para>
        ///     <para xml:lang="zh-CN">已启动并初始化为待机状态的 <see cref="ModAnimStateMachine" />。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="visualsRoot" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="visualsRoot" /> 为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <paramref name="idleName" /> is <see langword="null" />, empty, or whitespace; or any non-
        ///         <see langword="null" /> optional animation ID is empty or whitespace.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="idleName" /> 为 <see langword="null" />、空字符串或仅含空白，或任意非
        ///         <see langword="null" /> 的可选动画 ID 为空字符串或仅含空白。
        ///     </para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">No supported animation backend could be built for <paramref name="visualsRoot" />.</para>
        ///     <para xml:lang="zh-CN">无法为 <paramref name="visualsRoot" /> 构建任何受支持的动画后端。</para>
        /// </exception>
        public static ModAnimStateMachine StandardCue(Node visualsRoot, CharacterModel? character,
            string idleName,
            string? deadName = null, bool deadLoop = false,
            string? hitName = null, bool hitLoop = false,
            string? attackName = null, bool attackLoop = false,
            string? castName = null, bool castLoop = false,
            string? relaxedName = null, bool relaxedLoop = true,
            VisualCueSet? cueSet = null)
        {
            ArgumentNullException.ThrowIfNull(visualsRoot);
            ArgumentException.ThrowIfNullOrWhiteSpace(idleName);
            ValidateOptionalAnimationName(deadName, nameof(deadName));
            ValidateOptionalAnimationName(hitName, nameof(hitName));
            ValidateOptionalAnimationName(attackName, nameof(attackName));
            ValidateOptionalAnimationName(castName, nameof(castName));
            ValidateOptionalAnimationName(relaxedName, nameof(relaxedName));

            var builder = ModAnimStateMachineBuilder.Create()
                .AddState(idleName, true).AsInitial().Done();

            AddOptional(builder, deadName, deadLoop, idleName, false);
            AddOptional(builder, hitName, hitLoop, idleName, true);
            AddOptional(builder, attackName, attackLoop, idleName, true);
            AddOptional(builder, castName, castLoop, idleName, true);

            var relaxedTarget = idleName;
            if (relaxedName != null && !string.Equals(relaxedName, idleName, StringComparison.Ordinal))
            {
                builder.AddState(relaxedName, relaxedLoop).Done();
                builder.AddBranch(relaxedName, "Idle", idleName);
                relaxedTarget = relaxedName;
            }

            builder.AddAnyState("Idle", idleName);
            builder.AddAnyState("Dead", deadName ?? idleName);
            builder.AddAnyState("Hit", hitName ?? idleName);
            builder.AddAnyState("Attack", attackName ?? idleName);
            builder.AddAnyState("Cast", castName ?? idleName);
            builder.AddAnyState("Relaxed", relaxedTarget);

            return builder.BuildForVisualsRoot(visualsRoot, character, cueSet);
        }

        /// <summary>
        ///     <para xml:lang="en">Builds the standard graph, preferring the character's merchant visual cue set.</para>
        ///     <para xml:lang="zh-CN">构建标准状态图，并优先使用角色的商人视觉提示集。</para>
        /// </summary>
        /// <param name="visualsRoot">
        ///     <para xml:lang="en">Visual root node used by <see cref="CompositeBackendFactory" />.</para>
        ///     <para xml:lang="zh-CN"><see cref="CompositeBackendFactory" /> 使用的视觉根节点。</para>
        /// </param>
        /// <param name="character">
        ///     <para xml:lang="en">Optional character model whose merchant cue set is preferred before general visual cues.</para>
        ///     <para xml:lang="zh-CN">可选的角色模型；优先使用其商人视觉提示集，未提供时回退到通用视觉提示集。</para>
        /// </param>
        /// <param name="idleName">
        ///     <para xml:lang="en">Required looping idle animation ID.</para>
        ///     <para xml:lang="zh-CN">必填且循环播放的待机动画 ID。</para>
        /// </param>
        /// <param name="deadName">
        ///     <para xml:lang="en">Optional death animation ID; <see langword="null" /> targets idle.</para>
        ///     <para xml:lang="zh-CN">可选的死亡动画 ID；<see langword="null" /> 时指向待机动画。</para>
        /// </param>
        /// <param name="deadLoop">
        ///     <para xml:lang="en">Whether the death animation should loop.</para>
        ///     <para xml:lang="zh-CN">死亡动画是否循环。</para>
        /// </param>
        /// <param name="hitName">
        ///     <para xml:lang="en">Optional hit animation ID; <see langword="null" /> targets idle.</para>
        ///     <para xml:lang="zh-CN">可选的受击动画 ID；<see langword="null" /> 时指向待机动画。</para>
        /// </param>
        /// <param name="hitLoop">
        ///     <para xml:lang="en">Whether the hit animation should loop.</para>
        ///     <para xml:lang="zh-CN">受击动画是否循环。</para>
        /// </param>
        /// <param name="attackName">
        ///     <para xml:lang="en">Optional attack animation ID; <see langword="null" /> targets idle.</para>
        ///     <para xml:lang="zh-CN">可选的攻击动画 ID；<see langword="null" /> 时指向待机动画。</para>
        /// </param>
        /// <param name="attackLoop">
        ///     <para xml:lang="en">Whether the attack animation should loop.</para>
        ///     <para xml:lang="zh-CN">攻击动画是否循环。</para>
        /// </param>
        /// <param name="castName">
        ///     <para xml:lang="en">Optional cast animation ID; <see langword="null" /> targets idle.</para>
        ///     <para xml:lang="zh-CN">可选的施放动画 ID；<see langword="null" /> 时指向待机动画。</para>
        /// </param>
        /// <param name="castLoop">
        ///     <para xml:lang="en">Whether the cast animation should loop.</para>
        ///     <para xml:lang="zh-CN">施放动画是否循环。</para>
        /// </param>
        /// <param name="relaxedName">
        ///     <para xml:lang="en">Optional relaxed animation ID; <see langword="null" /> targets idle.</para>
        ///     <para xml:lang="zh-CN">可选的放松动画 ID；<see langword="null" /> 时指向待机动画。</para>
        /// </param>
        /// <param name="relaxedLoop">
        ///     <para xml:lang="en">Whether the relaxed animation should loop.</para>
        ///     <para xml:lang="zh-CN">放松动画是否循环。</para>
        /// </param>
        /// <param name="cueSet">
        ///     <para xml:lang="en">Optional explicit cue set, which takes precedence over character-derived merchant cues.</para>
        ///     <para xml:lang="zh-CN">可选的显式视觉提示集，优先于从角色取得的商人视觉提示集。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A started <see cref="ModAnimStateMachine" /> initialized in the idle state.</para>
        ///     <para xml:lang="zh-CN">已启动并初始化为待机状态的 <see cref="ModAnimStateMachine" />。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="visualsRoot" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="visualsRoot" /> 为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <paramref name="idleName" /> is <see langword="null" />, empty, or whitespace; or any non-
        ///         <see langword="null" /> optional animation ID is empty or whitespace.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="idleName" /> 为 <see langword="null" />、空字符串或仅含空白，或任意非
        ///         <see langword="null" /> 的可选动画 ID 为空字符串或仅含空白。
        ///     </para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">No supported animation backend could be built for <paramref name="visualsRoot" />.</para>
        ///     <para xml:lang="zh-CN">无法为 <paramref name="visualsRoot" /> 构建任何受支持的动画后端。</para>
        /// </exception>
        public static ModAnimStateMachine StandardMerchantCue(Node visualsRoot, CharacterModel? character,
            string idleName,
            string? deadName = null, bool deadLoop = false,
            string? hitName = null, bool hitLoop = false,
            string? attackName = null, bool attackLoop = false,
            string? castName = null, bool castLoop = false,
            string? relaxedName = null, bool relaxedLoop = true,
            VisualCueSet? cueSet = null)
        {
            return StandardCue(
                visualsRoot,
                character,
                idleName,
                deadName,
                deadLoop,
                hitName,
                hitLoop,
                attackName,
                attackLoop,
                castName,
                castLoop,
                relaxedName,
                relaxedLoop,
                cueSet ?? TryGetMerchantCueSet(character));
        }

        /// <summary>
        ///     <para xml:lang="en">Builds the standard graph, preferring the character's rest-site visual cue set.</para>
        ///     <para xml:lang="zh-CN">构建标准状态图，并优先使用角色的休息处视觉提示集。</para>
        /// </summary>
        /// <param name="visualsRoot">
        ///     <para xml:lang="en">Visual root node used by <see cref="CompositeBackendFactory" />.</para>
        ///     <para xml:lang="zh-CN"><see cref="CompositeBackendFactory" /> 使用的视觉根节点。</para>
        /// </param>
        /// <param name="character">
        ///     <para xml:lang="en">Optional character model whose rest-site cue set is preferred before general visual cues.</para>
        ///     <para xml:lang="zh-CN">可选的角色模型；优先使用其休息处视觉提示集，未提供时回退到通用视觉提示集。</para>
        /// </param>
        /// <param name="idleName">
        ///     <para xml:lang="en">Required looping idle animation ID.</para>
        ///     <para xml:lang="zh-CN">必填且循环播放的待机动画 ID。</para>
        /// </param>
        /// <param name="deadName">
        ///     <para xml:lang="en">Optional death animation ID; <see langword="null" /> targets idle.</para>
        ///     <para xml:lang="zh-CN">可选的死亡动画 ID；<see langword="null" /> 时指向待机动画。</para>
        /// </param>
        /// <param name="deadLoop">
        ///     <para xml:lang="en">Whether the death animation should loop.</para>
        ///     <para xml:lang="zh-CN">死亡动画是否循环。</para>
        /// </param>
        /// <param name="hitName">
        ///     <para xml:lang="en">Optional hit animation ID; <see langword="null" /> targets idle.</para>
        ///     <para xml:lang="zh-CN">可选的受击动画 ID；<see langword="null" /> 时指向待机动画。</para>
        /// </param>
        /// <param name="hitLoop">
        ///     <para xml:lang="en">Whether the hit animation should loop.</para>
        ///     <para xml:lang="zh-CN">受击动画是否循环。</para>
        /// </param>
        /// <param name="attackName">
        ///     <para xml:lang="en">Optional attack animation ID; <see langword="null" /> targets idle.</para>
        ///     <para xml:lang="zh-CN">可选的攻击动画 ID；<see langword="null" /> 时指向待机动画。</para>
        /// </param>
        /// <param name="attackLoop">
        ///     <para xml:lang="en">Whether the attack animation should loop.</para>
        ///     <para xml:lang="zh-CN">攻击动画是否循环。</para>
        /// </param>
        /// <param name="castName">
        ///     <para xml:lang="en">Optional cast animation ID; <see langword="null" /> targets idle.</para>
        ///     <para xml:lang="zh-CN">可选的施放动画 ID；<see langword="null" /> 时指向待机动画。</para>
        /// </param>
        /// <param name="castLoop">
        ///     <para xml:lang="en">Whether the cast animation should loop.</para>
        ///     <para xml:lang="zh-CN">施放动画是否循环。</para>
        /// </param>
        /// <param name="relaxedName">
        ///     <para xml:lang="en">Optional relaxed animation ID; <see langword="null" /> targets idle.</para>
        ///     <para xml:lang="zh-CN">可选的放松动画 ID；<see langword="null" /> 时指向待机动画。</para>
        /// </param>
        /// <param name="relaxedLoop">
        ///     <para xml:lang="en">Whether the relaxed animation should loop.</para>
        ///     <para xml:lang="zh-CN">放松动画是否循环。</para>
        /// </param>
        /// <param name="cueSet">
        ///     <para xml:lang="en">Optional explicit cue set, which takes precedence over character-derived rest-site cues.</para>
        ///     <para xml:lang="zh-CN">可选的显式视觉提示集，优先于从角色取得的休息处视觉提示集。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A started <see cref="ModAnimStateMachine" /> initialized in the idle state.</para>
        ///     <para xml:lang="zh-CN">已启动并初始化为待机状态的 <see cref="ModAnimStateMachine" />。</para>
        /// </returns>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en"><paramref name="visualsRoot" /> is <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN"><paramref name="visualsRoot" /> 为 <see langword="null" />。</para>
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <paramref name="idleName" /> is <see langword="null" />, empty, or whitespace; or any non-
        ///         <see langword="null" /> optional animation ID is empty or whitespace.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="idleName" /> 为 <see langword="null" />、空字符串或仅含空白，或任意非
        ///         <see langword="null" /> 的可选动画 ID 为空字符串或仅含空白。
        ///     </para>
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     <para xml:lang="en">No supported animation backend could be built for <paramref name="visualsRoot" />.</para>
        ///     <para xml:lang="zh-CN">无法为 <paramref name="visualsRoot" /> 构建任何受支持的动画后端。</para>
        /// </exception>
        public static ModAnimStateMachine StandardRestSiteCue(Node visualsRoot, CharacterModel? character,
            string idleName,
            string? deadName = null, bool deadLoop = false,
            string? hitName = null, bool hitLoop = false,
            string? attackName = null, bool attackLoop = false,
            string? castName = null, bool castLoop = false,
            string? relaxedName = null, bool relaxedLoop = true,
            VisualCueSet? cueSet = null)
        {
            return StandardCue(
                visualsRoot,
                character,
                idleName,
                deadName,
                deadLoop,
                hitName,
                hitLoop,
                attackName,
                attackLoop,
                castName,
                castLoop,
                relaxedName,
                relaxedLoop,
                cueSet ?? TryGetRestSiteCueSet(character));
        }

        private static void AddOptional(ModAnimStateMachineBuilder builder, string? name, bool loop, string idleName,
            bool hasNext)
        {
            if (name == null || string.Equals(name, idleName, StringComparison.Ordinal))
                return;

            var scope = builder.AddState(name, loop);
            if (hasNext)
                scope.WithNext(idleName);
        }

        private static void ValidateOptionalAnimationName(string? name, string paramName)
        {
            if (name != null && string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Optional animation names must not be empty or whitespace.", paramName);
        }

        private static VisualCueSet? TryGetMerchantCueSet(CharacterModel? character)
        {
            return character is not IModCharacterAssetOverrides overrides
                ? null
                : overrides.WorldProceduralVisuals?.Merchant?.CueSet ?? overrides.VisualCues;
        }

        private static VisualCueSet? TryGetRestSiteCueSet(CharacterModel? character)
        {
            return character is not IModCharacterAssetOverrides overrides
                ? null
                : overrides.WorldProceduralVisuals?.RestSite?.CueSet ?? overrides.VisualCues;
        }
    }
}

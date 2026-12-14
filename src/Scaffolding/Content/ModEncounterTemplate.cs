using Godot;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using STS2RitsuLib.Scaffolding.Content.Patches;

namespace STS2RitsuLib.Scaffolding.Content
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Provides a base <see cref="EncounterModel" /> for mods with asset overrides, optional runtime combat
    ///         scene creation, act-specific eligibility, and a choice of act, encounter-specific, or programmatically
    ///         created combat backgrounds.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         为模组提供基础 <see cref="EncounterModel" />，支持资源替换、可选的运行时战斗场景创建、按阶段限制
    ///         适用范围，以及在阶段背景、遭遇专属背景和程序化背景之间进行选择。
    ///     </para>
    /// </summary>
    /// <remarks>
    ///     <para xml:lang="en">
    ///         Register this encounter for one act through
    ///         <see cref="STS2RitsuLib.Content.ModContentRegistry.RegisterActEncounter{TAct,TEncounter}" />, or for
    ///         every act through
    ///         <see cref="STS2RitsuLib.Content.ModContentRegistry.RegisterGlobalEncounter{TEncounter}" />. Each
    ///         <see cref="MonsterModel" /> used by the encounter must also be registered.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         可通过
    ///         <see cref="STS2RitsuLib.Content.ModContentRegistry.RegisterActEncounter{TAct,TEncounter}" /> 将其注册到
    ///         单个阶段，或通过
    ///         <see cref="STS2RitsuLib.Content.ModContentRegistry.RegisterGlobalEncounter{TEncounter}" /> 注册到所有阶段。
    ///         遭遇所使用的每个 <see cref="MonsterModel" /> 也必须单独注册。
    ///     </para>
    /// </remarks>
    public abstract class ModEncounterTemplate : EncounterModel, IModEncounterAssetOverrides,
        IModEncounterCombatSceneFactory, IModEncounterActValidity
    {
        private BackgroundAssets? _programmaticCombatBackgroundSlot;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Whether combat uses the parent act's background. Defaults to <see langword="true" />; set to
        ///         <see langword="false" /> to enable encounter-specific background paths from <see cref="AssetProfile" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         战斗是否使用所属阶段的背景；默认为 <see langword="true" />。设为
        ///         <see langword="false" /> 时启用 <see cref="AssetProfile" /> 中的遭遇专属背景路径。
        ///     </para>
        /// </summary>
        protected virtual bool UseActCombatBackground => true;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Whether <see cref="BuildProgrammaticCombatBackground" /> supplies the combat background.
        ///         Valid encounter-specific background paths take precedence.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         是否由 <see cref="BuildProgrammaticCombatBackground" /> 提供战斗背景。有效的遭遇专属背景路径
        ///         优先级更高。
        ///     </para>
        /// </summary>
        protected virtual bool UseProgrammaticCombatBackground => false;

        internal bool UsesProgrammaticCombatBackground => UseProgrammaticCombatBackground;

        /// <inheritdoc />
        protected override bool HasCustomBackground =>
            UseProgrammaticCombatBackground
            || (!UseActCombatBackground && (
                !string.IsNullOrWhiteSpace(CustomBackgroundLayersDirectoryPath)
                || !string.IsNullOrWhiteSpace(CustomBackgroundScenePath)));

        /// <inheritdoc />
        public override bool HasScene =>
            base.HasScene
            || SuppliesEncounterCombatSceneFromFactory
            || (!string.IsNullOrWhiteSpace(CustomEncounterScenePath)
                && ResourceLoader.Exists(CustomEncounterScenePath));

        /// <summary>
        ///     <para xml:lang="en">
        ///         Whether <see cref="HasScene" /> should return <see langword="true" /> even when
        ///         <see cref="CustomEncounterScenePath" /> is not configured, indicating that
        ///         <see cref="TryCreateEncounterCombatScene" /> supplies the combat scene.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         未配置 <see cref="CustomEncounterScenePath" /> 时，<see cref="HasScene" /> 是否仍应返回
        ///         <see langword="true" />，以表明战斗场景由 <see cref="TryCreateEncounterCombatScene" /> 提供。
        ///     </para>
        /// </summary>
        protected virtual bool SuppliesEncounterCombatSceneFromFactory => false;

        /// <inheritdoc />
        public virtual bool IsValidForAct(ActModel act)
        {
            return true;
        }

        /// <inheritdoc />
        public virtual EncounterAssetProfile AssetProfile => EncounterAssetProfile.Empty;

        /// <inheritdoc />
        public virtual string? CustomEncounterScenePath => AssetProfile.EncounterScenePath;

        /// <inheritdoc />
        public virtual string? CustomBackgroundScenePath => AssetProfile.BackgroundScenePath;

        /// <inheritdoc />
        public virtual string? CustomBackgroundLayersDirectoryPath => AssetProfile.BackgroundLayersDirectoryPath;

        /// <inheritdoc />
        public virtual string? CustomBossNodePath => AssetProfile.BossNodeSpinePath;

        /// <inheritdoc />
        public virtual IEnumerable<string>? CustomExtraAssetPaths => AssetProfile.ExtraAssetPaths;

        /// <inheritdoc />
        public virtual IEnumerable<string>? CustomMapNodeAssetPaths => AssetProfile.MapNodeAssetPaths;

        /// <inheritdoc />
        public virtual string? CustomRunHistoryIconPath => AssetProfile.RunHistoryIconPath;

        /// <inheritdoc />
        public virtual string? CustomRunHistoryIconOutlinePath => AssetProfile.RunHistoryIconOutlinePath;

        bool IModEncounterCombatSceneFactory.SuppliesEncounterCombatSceneFromFactory =>
            SuppliesEncounterCombatSceneFromFactory;

        Control? IModEncounterCombatSceneFactory.TryCreateEncounterCombatScene()
        {
            return TryCreateEncounterCombatScene();
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Creates a runtime combat scene root control for this encounter.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         在运行时为此遭遇创建战斗场景根控件。
        ///     </para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The runtime-created combat root control, or <see langword="null" /> to fall back to scene-path
        ///         loading.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         运行时创建的战斗根控件；返回 <see langword="null" /> 时回退至按场景路径加载。
        ///     </para>
        /// </returns>
        protected virtual Control? TryCreateEncounterCombatScene()
        {
            return null;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Builds combat background assets programmatically when <see cref="UseProgrammaticCombatBackground" />
        ///         is enabled.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         启用 <see cref="UseProgrammaticCombatBackground" /> 时以程序化方式构建战斗背景资源。
        ///     </para>
        /// </summary>
        /// <param name="parentAct">
        ///     <para xml:lang="en">
        ///         The act hosting this encounter; call <see cref="ActModel.GenerateBackgroundAssets(Rng)" /> on it to
        ///         reuse the act's own background.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         此遭遇所属的阶段；可调用其 <see cref="ActModel.GenerateBackgroundAssets(Rng)" /> 以复用阶段背景。
        ///     </para>
        /// </param>
        /// <param name="rng">
        ///     <para xml:lang="en">The deterministic random number generator for background selection.</para>
        ///     <para xml:lang="zh-CN">用于选择背景变体的确定性随机数生成器。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         The generated <see cref="BackgroundAssets" />, or <see langword="null" /> to fall back to the base
        ///         disk layout.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         生成的 <see cref="BackgroundAssets" />；返回 <see langword="null" /> 时回退至游戏本体的磁盘布局。
        ///     </para>
        /// </returns>
        protected virtual BackgroundAssets? BuildProgrammaticCombatBackground(ActModel parentAct, Rng rng)
        {
            return null;
        }

        internal void PrepareProgrammaticCombatBackground(ActModel parentAct, Rng rng)
        {
            _programmaticCombatBackgroundSlot = null;
            if (!UseProgrammaticCombatBackground)
                return;

            try
            {
                _programmaticCombatBackgroundSlot = BuildProgrammaticCombatBackground(parentAct, rng);
            }
            catch (Exception ex)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[Assets] Mod encounter '{Id.Entry}' programmatic combat background failed ({ex.GetType().Name}: {ex.Message}).");
            }
        }

        internal void AbandonProgrammaticCombatBackgroundSlot()
        {
            _programmaticCombatBackgroundSlot = null;
        }

        internal BackgroundAssets? ConsumeProgrammaticCombatBackgroundSlot()
        {
            var slot = _programmaticCombatBackgroundSlot;
            _programmaticCombatBackgroundSlot = null;
            return slot;
        }
    }
}

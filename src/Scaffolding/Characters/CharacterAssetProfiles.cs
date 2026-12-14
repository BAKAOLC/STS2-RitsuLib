using STS2RitsuLib.Scaffolding.Characters.Visuals.Definition;
using STS2RitsuLib.Scaffolding.Content;
using STS2RitsuLib.Scaffolding.Visuals.Definition;

namespace STS2RitsuLib.Scaffolding.Characters
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Creates and merges <see cref="CharacterAssetProfile" /> instances using base-game path conventions.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         按照原版路径约定创建和合并 <see cref="CharacterAssetProfile" /> 实例。
    ///     </para>
    /// </summary>
    public static class CharacterAssetProfiles
    {
        /// <summary>
        ///     <para xml:lang="en">Default placeholder character ID.</para>
        ///     <para xml:lang="zh-CN">默认的占位角色 ID。</para>
        /// </summary>
        public const string DefaultPlaceholderCharacterId = "ironclad";

        /// <summary>
        ///     <para xml:lang="en">
        ///         Builds a profile containing base-game-layout paths derived from
        ///         <paramref name="characterId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         构建包含原版布局路径的配置；各路径根据 <paramref name="characterId" /> 派生。
        ///     </para>
        /// </summary>
        /// <param name="characterId">
        ///     <para xml:lang="en">Base-game or character identifier (trimmed and lowercased).</para>
        ///     <para xml:lang="zh-CN">原版或角色标识符，解析时会去除首尾空白并转为小写。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A populated <see cref="CharacterAssetProfile" /> following base-game path conventions.</para>
        ///     <para xml:lang="zh-CN">遵循原版路径约定的 <see cref="CharacterAssetProfile" /> 实例。</para>
        /// </returns>
        public static CharacterAssetProfile FromCharacterId(string characterId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(characterId);

            var id = characterId.Trim().ToLowerInvariant();

            return new(
                new(
                    $"res://scenes/creature_visuals/{id}.tscn",
                    $"res://scenes/combat/energy_counters/{id}_energy_counter.tscn",
                    $"res://scenes/merchant/characters/{id}_merchant.tscn",
                    $"res://scenes/rest_site/characters/{id}_rest_site.tscn"),
                new(
                    $"res://images/ui/top_panel/character_icon_{id}.png",
                    $"res://images/ui/top_panel/character_icon_{id}_outline.png",
                    $"res://scenes/ui/character_icons/{id}_icon.tscn",
                    $"res://scenes/screens/char_select/char_select_bg_{id}.tscn",
                    $"res://images/packed/character_select/char_select_{id}.png",
                    $"res://images/packed/character_select/char_select_{id}_locked.png",
                    $"res://materials/transitions/{id}_transition_mat.tres",
                    $"res://images/packed/map/icons/map_marker_{id}.png"),
                new(
                    $"res://scenes/vfx/card_trail_{id}.tscn"),
                Audio: new(
                    $"event:/sfx/characters/{id}/{id}_select",
                    $"event:/sfx/ui/wipe_{id}",
                    $"event:/sfx/characters/{id}/{id}_attack",
                    $"event:/sfx/characters/{id}/{id}_cast",
                    $"event:/sfx/characters/{id}/{id}_die"),
                Multiplayer: new(
                    $"res://images/ui/hands/multiplayer_hand_{id}_point.png",
                    $"res://images/ui/hands/multiplayer_hand_{id}_rock.png",
                    $"res://images/ui/hands/multiplayer_hand_{id}_paper.png",
                    $"res://images/ui/hands/multiplayer_hand_{id}_scissors.png"));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Returns the supplied profile, filling its missing fields from a placeholder character when one is
        ///         specified.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         返回给定配置；指定占位角色时，以该角色的配置填充缺失字段。
        ///     </para>
        /// </summary>
        /// <param name="profile">
        ///     <para xml:lang="en">Explicit character asset profile, or <see langword="null" /> to start from an empty profile.</para>
        ///     <para xml:lang="zh-CN">显式指定的角色资源配置；为 <see langword="null" /> 时从空配置开始。</para>
        /// </param>
        /// <param name="placeholderCharacterId">
        ///     <para xml:lang="en">
        ///         Optional base-game character ID supplying fallback fields, or <see langword="null" />/whitespace to
        ///         disable fallback filling.
        ///     </para>
        ///     <para xml:lang="zh-CN">提供回退字段的可选原版角色 ID；为 <see langword="null" /> 或空白时不进行回退填充。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The resolved <see cref="CharacterAssetProfile" />.</para>
        ///     <para xml:lang="zh-CN">解析后的 <see cref="CharacterAssetProfile" />。</para>
        /// </returns>
        public static CharacterAssetProfile Resolve(CharacterAssetProfile? profile, string? placeholderCharacterId)
        {
            profile ??= CharacterAssetProfile.Empty;

            return string.IsNullOrWhiteSpace(placeholderCharacterId)
                ? profile
                : Merge(FromCharacterId(placeholderCharacterId), profile);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Merges profiles field by field, preferring non-<see langword="null" /> values from
        ///         <paramref name="profile" />. For card overrides, <see cref="CardVisualStyle.Default" /> is treated
        ///         as unspecified.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         逐字段合并配置，优先使用 <paramref name="profile" /> 中非 <see langword="null" /> 的值；
        ///         合并卡牌覆盖时，<see cref="CardVisualStyle.Default" /> 视为未指定。
        ///     </para>
        /// </summary>
        /// <param name="fallback">
        ///     <para xml:lang="en">Base profile supplying default values for unspecified fields, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">为未指定字段提供默认值的回退配置，可为 <see langword="null" />。</para>
        /// </param>
        /// <param name="profile">
        ///     <para xml:lang="en">Overlay profile whose non-<see langword="null" /> fields take precedence, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">优先采用其非 <see langword="null" /> 字段的覆盖配置，可为 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A merged <see cref="CharacterAssetProfile" /> combining both inputs.</para>
        ///     <para xml:lang="zh-CN">合并两份输入后得到的 <see cref="CharacterAssetProfile" />。</para>
        /// </returns>
        public static CharacterAssetProfile Merge(CharacterAssetProfile? fallback, CharacterAssetProfile? profile)
        {
            fallback ??= CharacterAssetProfile.Empty;
            profile ??= CharacterAssetProfile.Empty;

            return new(
                MergeScenes(fallback.Scenes, profile.Scenes),
                MergeUi(fallback.Ui, profile.Ui),
                MergeVfx(fallback.Vfx, profile.Vfx),
                MergeSpine(fallback.Spine, profile.Spine),
                MergeAudio(fallback.Audio, profile.Audio),
                MergeMultiplayer(fallback.Multiplayer, profile.Multiplayer),
                MergeVisualCues(fallback.VisualCues, profile.VisualCues),
                MergeWorldProceduralVisuals(fallback.WorldProceduralVisuals, profile.WorldProceduralVisuals),
                MergeVanillaRelicVisualOverrides(fallback.VanillaRelicVisualOverrides,
                    profile.VanillaRelicVisualOverrides),
                MergeVanillaPotionVisualOverrides(fallback.VanillaPotionVisualOverrides,
                    profile.VanillaPotionVisualOverrides),
                MergeVanillaCardVisualOverrides(fallback.VanillaCardVisualOverrides,
                    profile.VanillaCardVisualOverrides));
        }

        /// <summary>
        ///     <para xml:lang="en">Creates the base-game Ironclad profile.</para>
        ///     <para xml:lang="zh-CN">创建原版铁甲战士资源配置。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">Asset profile populated with Ironclad's base-game paths.</para>
        ///     <para xml:lang="zh-CN">填充了铁甲战士原版路径的资源配置。</para>
        /// </returns>
        public static CharacterAssetProfile Ironclad()
        {
            return FromCharacterId("ironclad");
        }

        /// <summary>
        ///     <para xml:lang="en">Creates the base-game Silent profile.</para>
        ///     <para xml:lang="zh-CN">创建原版静默猎手资源配置。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">Asset profile populated with Silent's base-game paths.</para>
        ///     <para xml:lang="zh-CN">填充了静默猎手原版路径的资源配置。</para>
        /// </returns>
        public static CharacterAssetProfile Silent()
        {
            return FromCharacterId("silent");
        }

        /// <summary>
        ///     <para xml:lang="en">Creates the base-game Defect profile.</para>
        ///     <para xml:lang="zh-CN">创建原版故障机器人资源配置。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">Asset profile populated with Defect's base-game paths.</para>
        ///     <para xml:lang="zh-CN">填充了故障机器人原版路径的资源配置。</para>
        /// </returns>
        public static CharacterAssetProfile Defect()
        {
            return FromCharacterId("defect");
        }

        /// <summary>
        ///     <para xml:lang="en">Creates the base-game Regent profile.</para>
        ///     <para xml:lang="zh-CN">创建原版储君资源配置。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">Asset profile populated with Regent's base-game paths.</para>
        ///     <para xml:lang="zh-CN">填充了储君原版路径的资源配置。</para>
        /// </returns>
        public static CharacterAssetProfile Regent()
        {
            return FromCharacterId("regent");
        }

        /// <summary>
        ///     <para xml:lang="en">Creates the base-game Necrobinder profile.</para>
        ///     <para xml:lang="zh-CN">创建原版亡灵契约师资源配置。</para>
        /// </summary>
        /// <returns>
        ///     <para xml:lang="en">Asset profile populated with Necrobinder's base-game paths.</para>
        ///     <para xml:lang="zh-CN">填充了亡灵契约师原版路径的资源配置。</para>
        /// </returns>
        public static CharacterAssetProfile Necrobinder()
        {
            return FromCharacterId("necrobinder");
        }

        private static CharacterSceneAssetSet? MergeScenes(CharacterSceneAssetSet? fallback,
            CharacterSceneAssetSet? profile)
        {
            if (fallback == null)
                return profile;

            if (profile == null)
                return fallback;

            return new(profile.VisualsPath ?? fallback.VisualsPath,
                profile.EnergyCounterPath ?? fallback.EnergyCounterPath,
                profile.MerchantAnimPath ?? fallback.MerchantAnimPath,
                profile.RestSiteAnimPath ?? fallback.RestSiteAnimPath);
        }

        private static CharacterUiAssetSet? MergeUi(CharacterUiAssetSet? fallback, CharacterUiAssetSet? profile)
        {
            if (fallback == null)
                return profile;

            if (profile == null)
                return fallback;

            return new(profile.IconTexturePath ?? fallback.IconTexturePath,
                profile.IconOutlineTexturePath ?? fallback.IconOutlineTexturePath,
                profile.IconPath ?? fallback.IconPath, profile.CharacterSelectBgPath ?? fallback.CharacterSelectBgPath,
                profile.CharacterSelectIconPath ?? fallback.CharacterSelectIconPath,
                profile.CharacterSelectLockedIconPath ?? fallback.CharacterSelectLockedIconPath,
                profile.CharacterSelectTransitionPath ?? fallback.CharacterSelectTransitionPath,
                profile.MapMarkerPath ?? fallback.MapMarkerPath);
        }

        private static CharacterVfxAssetSet? MergeVfx(CharacterVfxAssetSet? fallback, CharacterVfxAssetSet? profile)
        {
            if (fallback == null)
                return profile;

            return profile == null
                ? fallback
                : new(profile.TrailPath ?? fallback.TrailPath, profile.TrailStyle ?? fallback.TrailStyle);
        }

        private static CharacterSpineAssetSet? MergeSpine(CharacterSpineAssetSet? fallback,
            CharacterSpineAssetSet? profile)
        {
            if (fallback == null)
                return profile;

            return profile == null ? fallback : new(profile.CombatSkeletonDataPath ?? fallback.CombatSkeletonDataPath);
        }

        private static CharacterAudioAssetSet? MergeAudio(CharacterAudioAssetSet? fallback,
            CharacterAudioAssetSet? profile)
        {
            if (fallback == null)
                return profile;

            return profile == null
                ? fallback
                : new(profile.CharacterSelectSfx ?? fallback.CharacterSelectSfx,
                    profile.CharacterTransitionSfx ?? fallback.CharacterTransitionSfx,
                    profile.AttackSfx ?? fallback.AttackSfx, profile.CastSfx ?? fallback.CastSfx,
                    profile.DeathSfx ?? fallback.DeathSfx);
        }

        private static CharacterMultiplayerAssetSet? MergeMultiplayer(
            CharacterMultiplayerAssetSet? fallback,
            CharacterMultiplayerAssetSet? profile)
        {
            if (fallback == null)
                return profile;

            return profile == null
                ? fallback
                : new(profile.ArmPointingTexturePath ?? fallback.ArmPointingTexturePath,
                    profile.ArmRockTexturePath ?? fallback.ArmRockTexturePath,
                    profile.ArmPaperTexturePath ?? fallback.ArmPaperTexturePath,
                    profile.ArmScissorsTexturePath ?? fallback.ArmScissorsTexturePath);
        }

        private static CharacterVanillaRelicVisualOverride[]? MergeVanillaRelicVisualOverrides(
            CharacterVanillaRelicVisualOverride[]? fallback,
            CharacterVanillaRelicVisualOverride[]? profile)
        {
            if (fallback is not { Length: > 0 })
                return profile is { Length: > 0 } ? profile : null;

            if (profile is not { Length: > 0 })
                return fallback;

            var map = new Dictionary<string, CharacterVanillaRelicVisualOverride>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in fallback)
                map[e.RelicModelIdEntry] = e;

            foreach (var e in profile)
                if (map.TryGetValue(e.RelicModelIdEntry, out var existing))
                    map[e.RelicModelIdEntry] = e with { Assets = MergeRelicAssetProfiles(existing.Assets, e.Assets) };
                else
                    map[e.RelicModelIdEntry] = e;

            var merged = new CharacterVanillaRelicVisualOverride[map.Count];
            var i = 0;
            foreach (var kv in map.OrderBy(static p => p.Key, StringComparer.OrdinalIgnoreCase))
                merged[i++] = kv.Value;

            return merged;
        }

        internal static RelicAssetProfile MergeRelicAssetProfiles(RelicAssetProfile fallback, RelicAssetProfile profile)
        {
            return new(
                profile.IconPath ?? fallback.IconPath,
                profile.IconOutlinePath ?? fallback.IconOutlinePath,
                profile.BigIconPath ?? fallback.BigIconPath);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Merges nullable relic profiles, preferring fields from <paramref name="preferred" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         合并可空遗物配置，优先使用 <paramref name="preferred" /> 中已设置的字段。
        ///     </para>
        /// </summary>
        /// <param name="fallback">
        ///     <para xml:lang="en">Fallback relic asset profile, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">回退遗物资源配置，可为 <see langword="null" />。</para>
        /// </param>
        /// <param name="preferred">
        ///     <para xml:lang="en">Preferred relic asset profile whose fields take precedence, or <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">优先采用的遗物资源配置，可为 <see langword="null" />。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The merged relic asset profile, or <see langword="null" /> if both inputs are <see langword="null" />.</para>
        ///     <para xml:lang="zh-CN">合并后的遗物资源配置；两者均为 <see langword="null" /> 时返回 <see langword="null" />。</para>
        /// </returns>
        internal static RelicAssetProfile? MergeRelicAssetProfilesPreferSecond(RelicAssetProfile? fallback,
            RelicAssetProfile? preferred)
        {
            if (fallback == null)
                return preferred;
            return preferred == null ? fallback : MergeRelicAssetProfiles(fallback, preferred);
        }

        private static CharacterVanillaPotionVisualOverride[]? MergeVanillaPotionVisualOverrides(
            CharacterVanillaPotionVisualOverride[]? fallback,
            CharacterVanillaPotionVisualOverride[]? profile)
        {
            if (fallback is not { Length: > 0 })
                return profile is { Length: > 0 } ? profile : null;

            if (profile is not { Length: > 0 })
                return fallback;

            var map = new Dictionary<string, CharacterVanillaPotionVisualOverride>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in fallback)
                map[e.PotionModelIdEntry] = e;

            foreach (var e in profile)
                if (map.TryGetValue(e.PotionModelIdEntry, out var existing))
                    map[e.PotionModelIdEntry] = e with
                    {
                        Assets = MergePotionAssetProfiles(existing.Assets, e.Assets),
                    };
                else
                    map[e.PotionModelIdEntry] = e;

            var merged = new CharacterVanillaPotionVisualOverride[map.Count];
            var i = 0;
            foreach (var kv in map.OrderBy(static p => p.Key, StringComparer.OrdinalIgnoreCase))
                merged[i++] = kv.Value;

            return merged;
        }

        internal static PotionAssetProfile MergePotionAssetProfiles(PotionAssetProfile fallback,
            PotionAssetProfile profile)
        {
            return new(
                profile.ImagePath ?? fallback.ImagePath,
                profile.OutlinePath ?? fallback.OutlinePath);
        }

        internal static PotionAssetProfile? MergePotionAssetProfilesPreferSecond(PotionAssetProfile? fallback,
            PotionAssetProfile? preferred)
        {
            if (fallback == null)
                return preferred;
            return preferred == null ? fallback : MergePotionAssetProfiles(fallback, preferred);
        }

        private static CharacterVanillaCardVisualOverride[]? MergeVanillaCardVisualOverrides(
            CharacterVanillaCardVisualOverride[]? fallback,
            CharacterVanillaCardVisualOverride[]? profile)
        {
            if (fallback is not { Length: > 0 })
                return profile is { Length: > 0 } ? profile : null;

            if (profile is not { Length: > 0 })
                return fallback;

            var map = new Dictionary<string, CharacterVanillaCardVisualOverride>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in fallback)
                map[e.CardModelIdEntry] = e;

            foreach (var e in profile)
                if (map.TryGetValue(e.CardModelIdEntry, out var existing))
                    map[e.CardModelIdEntry] = e with
                    {
                        Assets = MergeCardAssetProfiles(existing.Assets, e.Assets),
                    };
                else
                    map[e.CardModelIdEntry] = e;

            var merged = new CharacterVanillaCardVisualOverride[map.Count];
            var i = 0;
            foreach (var kv in map.OrderBy(static p => p.Key, StringComparer.OrdinalIgnoreCase))
                merged[i++] = kv.Value;

            return merged;
        }

        internal static CardAssetProfile MergeCardAssetProfiles(CardAssetProfile fallback, CardAssetProfile profile)
        {
            return new(
                profile.PortraitPath ?? fallback.PortraitPath,
                profile.BetaPortraitPath ?? fallback.BetaPortraitPath,
                profile.FramePath ?? fallback.FramePath,
                profile.PortraitBorderPath ?? fallback.PortraitBorderPath,
                profile.EnergyIconPath ?? fallback.EnergyIconPath,
                profile.FrameMaterialPath ?? fallback.FrameMaterialPath,
                profile.OverlayScenePath ?? fallback.OverlayScenePath,
                profile.BannerTexturePath ?? fallback.BannerTexturePath,
                profile.BannerMaterialPath ?? fallback.BannerMaterialPath,
                profile.FrameMaterial ?? fallback.FrameMaterial,
                profile.BannerMaterial ?? fallback.BannerMaterial,
                profile.PortraitMaterialPath ?? fallback.PortraitMaterialPath,
                profile.PortraitMaterial ?? fallback.PortraitMaterial,
                profile.AncientBorderPath ?? fallback.AncientBorderPath,
                profile.AncientTextBgPath ?? fallback.AncientTextBgPath,
                profile.PortraitBorderMaterialPath ?? fallback.PortraitBorderMaterialPath,
                profile.PortraitBorderMaterial ?? fallback.PortraitBorderMaterial,
                profile.EnergyIconMaterialPath ?? fallback.EnergyIconMaterialPath,
                profile.EnergyIconMaterial ?? fallback.EnergyIconMaterial,
                profile.AncientBorderMaterialPath ?? fallback.AncientBorderMaterialPath,
                profile.AncientBorderMaterial ?? fallback.AncientBorderMaterial,
                profile.AncientTextBgMaterialPath ?? fallback.AncientTextBgMaterialPath,
                profile.AncientTextBgMaterial ?? fallback.AncientTextBgMaterial,
                profile.AncientBannerPath ?? fallback.AncientBannerPath,
                profile.AncientBannerMaterialPath ?? fallback.AncientBannerMaterialPath,
                profile.AncientBannerMaterial ?? fallback.AncientBannerMaterial,
                profile.VisualStyle != CardVisualStyle.Default ? profile.VisualStyle : fallback.VisualStyle);
        }

        internal static CardAssetProfile? MergeCardAssetProfilesPreferSecond(CardAssetProfile? fallback,
            CardAssetProfile? preferred)
        {
            if (fallback == null)
                return preferred;
            return preferred == null ? fallback : MergeCardAssetProfiles(fallback, preferred);
        }

        private static CharacterWorldProceduralVisualSet? MergeWorldProceduralVisuals(
            CharacterWorldProceduralVisualSet? fallback,
            CharacterWorldProceduralVisualSet? profile)
        {
            if (fallback == null)
                return profile;

            if (profile == null)
                return fallback;

            var merchant = profile.Merchant ?? fallback.Merchant;
            var restSite = profile.RestSite ?? fallback.RestSite;

            if (merchant == null && restSite == null)
                return null;

            return new(merchant, restSite);
        }

        private static VisualCueSet? MergeVisualCues(
            VisualCueSet? fallback,
            VisualCueSet? profile)
        {
            if (fallback == null)
                return profile;

            if (profile == null)
                return fallback;

            var mergedTex = MergeCueTextureMap(fallback.TexturePathByCue, profile.TexturePathByCue);
            var mergedSeq = MergeCueFrameSequenceMap(fallback.FrameSequenceByCue, profile.FrameSequenceByCue);

            if (mergedTex == null && mergedSeq == null)
                return new();

            return new(mergedTex, mergedSeq);
        }

        private static IReadOnlyDictionary<string, string>? MergeCueTextureMap(
            IReadOnlyDictionary<string, string>? fallback,
            IReadOnlyDictionary<string, string>? profile)
        {
            if (profile is not { Count: > 0 }) return fallback is { Count: > 0 } ? fallback : null;
            if (fallback is not { Count: > 0 })
                return profile;

            var merged = new Dictionary<string, string>(fallback, StringComparer.OrdinalIgnoreCase);
            foreach (var kv in profile)
                merged[kv.Key] = kv.Value;

            return merged;
        }

        private static IReadOnlyDictionary<string, VisualFrameSequence>? MergeCueFrameSequenceMap(
            IReadOnlyDictionary<string, VisualFrameSequence>? fallback,
            IReadOnlyDictionary<string, VisualFrameSequence>? profile)
        {
            if (profile is not { Count: > 0 }) return fallback is { Count: > 0 } ? fallback : null;
            if (fallback is not { Count: > 0 })
                return profile;

            var merged = new Dictionary<string, VisualFrameSequence>(fallback,
                StringComparer.OrdinalIgnoreCase);
            foreach (var kv in profile)
                merged[kv.Key] = kv.Value;

            return merged;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Fills missing components and fields in <paramref name="profile" /> from
        ///         <paramref name="fallback" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用 <paramref name="fallback" /> 填充 <paramref name="profile" /> 中缺失的组件和字段。
        ///     </para>
        /// </summary>
        /// <param name="profile">
        ///     <para xml:lang="en">Primary profile whose specified fields are preserved.</para>
        ///     <para xml:lang="zh-CN">保留其已指定字段的主配置。</para>
        /// </param>
        /// <param name="fallback">
        ///     <para xml:lang="en">Fallback profile supplying missing components and fields.</para>
        ///     <para xml:lang="zh-CN">提供缺失组件与字段的回退配置。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A merged <see cref="CharacterAssetProfile" />.</para>
        ///     <para xml:lang="zh-CN">合并后的 <see cref="CharacterAssetProfile" />。</para>
        /// </returns>
        public static CharacterAssetProfile FillMissingFrom(this CharacterAssetProfile profile,
            CharacterAssetProfile fallback)
        {
            ArgumentNullException.ThrowIfNull(profile);
            ArgumentNullException.ThrowIfNull(fallback);
            return Merge(fallback, profile);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Fills missing fields from the base-game-layout profile for <paramref name="characterId" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用 <paramref name="characterId" /> 对应的原版布局配置填充缺失字段。
        ///     </para>
        /// </summary>
        /// <param name="profile">
        ///     <para xml:lang="en">Primary profile whose specified fields are preserved.</para>
        ///     <para xml:lang="zh-CN">保留其已指定字段的主配置。</para>
        /// </param>
        /// <param name="characterId">
        ///     <para xml:lang="en">Base-game character identifier used to build the placeholder profile.</para>
        ///     <para xml:lang="zh-CN">用于构建占位配置的原版角色标识符。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A merged <see cref="CharacterAssetProfile" /> with missing fields filled from the placeholder.</para>
        ///     <para xml:lang="zh-CN">由占位配置补全缺失字段后的 <see cref="CharacterAssetProfile" />。</para>
        /// </returns>
        public static CharacterAssetProfile WithPlaceholder(this CharacterAssetProfile profile, string characterId)
        {
            ArgumentNullException.ThrowIfNull(profile);
            return profile.FillMissingFrom(FromCharacterId(characterId));
        }

        /// <summary>
        ///     <para xml:lang="en">Returns a copy with its scene assets replaced.</para>
        ///     <para xml:lang="zh-CN">返回替换了场景资源的副本。</para>
        /// </summary>
        /// <param name="profile">
        ///     <para xml:lang="en">Source asset profile.</para>
        ///     <para xml:lang="zh-CN">源角色资源配置。</para>
        /// </param>
        /// <param name="scenes">
        ///     <para xml:lang="en">Replacement scene asset set.</para>
        ///     <para xml:lang="zh-CN">替换用的场景资源集合。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A copy of <paramref name="profile" /> with <see cref="CharacterAssetProfile.Scenes" /> set to <paramref name="scenes" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="CharacterAssetProfile.Scenes" /> 替换为 <paramref name="scenes" /> 的 <paramref name="profile" /> 副本。</para>
        /// </returns>
        public static CharacterAssetProfile WithScenes(this CharacterAssetProfile profile,
            CharacterSceneAssetSet scenes)
        {
            ArgumentNullException.ThrowIfNull(profile);
            ArgumentNullException.ThrowIfNull(scenes);
            return profile with { Scenes = scenes };
        }

        /// <summary>
        ///     <para xml:lang="en">Returns a copy with its UI assets replaced.</para>
        ///     <para xml:lang="zh-CN">返回替换了界面资源的副本。</para>
        /// </summary>
        /// <param name="profile">
        ///     <para xml:lang="en">Source asset profile.</para>
        ///     <para xml:lang="zh-CN">源角色资源配置。</para>
        /// </param>
        /// <param name="ui">
        ///     <para xml:lang="en">Replacement UI asset set.</para>
        ///     <para xml:lang="zh-CN">替换用的界面资源集合。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A copy of <paramref name="profile" /> with <see cref="CharacterAssetProfile.Ui" /> set to <paramref name="ui" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="CharacterAssetProfile.Ui" /> 替换为 <paramref name="ui" /> 的 <paramref name="profile" /> 副本。</para>
        /// </returns>
        public static CharacterAssetProfile WithUi(this CharacterAssetProfile profile, CharacterUiAssetSet ui)
        {
            ArgumentNullException.ThrowIfNull(profile);
            ArgumentNullException.ThrowIfNull(ui);
            return profile with { Ui = ui };
        }

        /// <summary>
        ///     <para xml:lang="en">Returns a copy with its VFX assets replaced.</para>
        ///     <para xml:lang="zh-CN">返回替换了视觉特效资源的副本。</para>
        /// </summary>
        /// <param name="profile">
        ///     <para xml:lang="en">Source asset profile.</para>
        ///     <para xml:lang="zh-CN">源角色资源配置。</para>
        /// </param>
        /// <param name="vfx">
        ///     <para xml:lang="en">Replacement VFX asset set.</para>
        ///     <para xml:lang="zh-CN">替换用的视觉特效资源集合。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A copy of <paramref name="profile" /> with <see cref="CharacterAssetProfile.Vfx" /> set to <paramref name="vfx" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="CharacterAssetProfile.Vfx" /> 替换为 <paramref name="vfx" /> 的 <paramref name="profile" /> 副本。</para>
        /// </returns>
        public static CharacterAssetProfile WithVfx(this CharacterAssetProfile profile, CharacterVfxAssetSet vfx)
        {
            ArgumentNullException.ThrowIfNull(profile);
            ArgumentNullException.ThrowIfNull(vfx);
            return profile with { Vfx = vfx };
        }

        /// <summary>
        ///     <para xml:lang="en">Returns a copy with its Spine assets replaced.</para>
        ///     <para xml:lang="zh-CN">返回替换了 Spine 资源的副本。</para>
        /// </summary>
        /// <param name="profile">
        ///     <para xml:lang="en">Source asset profile.</para>
        ///     <para xml:lang="zh-CN">源角色资源配置。</para>
        /// </param>
        /// <param name="spine">
        ///     <para xml:lang="en">Replacement Spine asset set.</para>
        ///     <para xml:lang="zh-CN">替换用的 Spine 资源集合。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A copy of <paramref name="profile" /> with <see cref="CharacterAssetProfile.Spine" /> set to <paramref name="spine" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="CharacterAssetProfile.Spine" /> 替换为 <paramref name="spine" /> 的 <paramref name="profile" /> 副本。</para>
        /// </returns>
        public static CharacterAssetProfile WithSpine(this CharacterAssetProfile profile, CharacterSpineAssetSet spine)
        {
            ArgumentNullException.ThrowIfNull(profile);
            ArgumentNullException.ThrowIfNull(spine);
            return profile with { Spine = spine };
        }

        /// <summary>
        ///     <para xml:lang="en">Returns a copy with its audio assets replaced.</para>
        ///     <para xml:lang="zh-CN">返回替换了音频资源的副本。</para>
        /// </summary>
        /// <param name="profile">
        ///     <para xml:lang="en">Source asset profile.</para>
        ///     <para xml:lang="zh-CN">源角色资源配置。</para>
        /// </param>
        /// <param name="audio">
        ///     <para xml:lang="en">Replacement audio asset set.</para>
        ///     <para xml:lang="zh-CN">替换用的音频资源集合。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A copy of <paramref name="profile" /> with <see cref="CharacterAssetProfile.Audio" /> set to <paramref name="audio" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="CharacterAssetProfile.Audio" /> 替换为 <paramref name="audio" /> 的 <paramref name="profile" /> 副本。</para>
        /// </returns>
        public static CharacterAssetProfile WithAudio(this CharacterAssetProfile profile, CharacterAudioAssetSet audio)
        {
            ArgumentNullException.ThrowIfNull(profile);
            ArgumentNullException.ThrowIfNull(audio);
            return profile with { Audio = audio };
        }

        /// <summary>
        ///     <para xml:lang="en">Returns a copy with its multiplayer assets replaced.</para>
        ///     <para xml:lang="zh-CN">返回替换了多人游戏资源的副本。</para>
        /// </summary>
        /// <param name="profile">
        ///     <para xml:lang="en">Source asset profile.</para>
        ///     <para xml:lang="zh-CN">源角色资源配置。</para>
        /// </param>
        /// <param name="multiplayer">
        ///     <para xml:lang="en">Replacement multiplayer asset set.</para>
        ///     <para xml:lang="zh-CN">替换用的多人游戏资源集合。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A copy of <paramref name="profile" /> with <see cref="CharacterAssetProfile.Multiplayer" /> set to <paramref name="multiplayer" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="CharacterAssetProfile.Multiplayer" /> 替换为 <paramref name="multiplayer" /> 的 <paramref name="profile" /> 副本。</para>
        /// </returns>
        public static CharacterAssetProfile WithMultiplayer(this CharacterAssetProfile profile,
            CharacterMultiplayerAssetSet multiplayer)
        {
            ArgumentNullException.ThrowIfNull(profile);
            ArgumentNullException.ThrowIfNull(multiplayer);
            return profile with { Multiplayer = multiplayer };
        }

        /// <summary>
        ///     <para xml:lang="en">Returns a copy with its visual cues replaced.</para>
        ///     <para xml:lang="zh-CN">返回替换了视觉提示的副本。</para>
        /// </summary>
        /// <param name="profile">
        ///     <para xml:lang="en">Source asset profile.</para>
        ///     <para xml:lang="zh-CN">源角色资源配置。</para>
        /// </param>
        /// <param name="visualCues">
        ///     <para xml:lang="en">Replacement visual cue set.</para>
        ///     <para xml:lang="zh-CN">替换用的视觉提示集合。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A copy of <paramref name="profile" /> with <see cref="CharacterAssetProfile.VisualCues" /> set to <paramref name="visualCues" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="CharacterAssetProfile.VisualCues" /> 替换为 <paramref name="visualCues" /> 的 <paramref name="profile" /> 副本。</para>
        /// </returns>
        public static CharacterAssetProfile WithVisualCues(this CharacterAssetProfile profile, VisualCueSet visualCues)
        {
            ArgumentNullException.ThrowIfNull(profile);
            ArgumentNullException.ThrowIfNull(visualCues);
            return profile with { VisualCues = visualCues };
        }

        /// <summary>
        ///     <para xml:lang="en">Returns a copy with its procedural world visuals replaced.</para>
        ///     <para xml:lang="zh-CN">返回替换了程序化世界视觉资源的副本。</para>
        /// </summary>
        /// <param name="profile">
        ///     <para xml:lang="en">Source asset profile.</para>
        ///     <para xml:lang="zh-CN">源角色资源配置。</para>
        /// </param>
        /// <param name="worldVisuals">
        ///     <para xml:lang="en">Replacement procedural world visual set.</para>
        ///     <para xml:lang="zh-CN">替换用的程序化世界视觉资源集合。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A copy of <paramref name="profile" /> with <see cref="CharacterAssetProfile.WorldProceduralVisuals" /> set to <paramref name="worldVisuals" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="CharacterAssetProfile.WorldProceduralVisuals" /> 替换为 <paramref name="worldVisuals" /> 的 <paramref name="profile" /> 副本。</para>
        /// </returns>
        public static CharacterAssetProfile WithWorldProceduralVisuals(this CharacterAssetProfile profile,
            CharacterWorldProceduralVisualSet worldVisuals)
        {
            ArgumentNullException.ThrowIfNull(profile);
            ArgumentNullException.ThrowIfNull(worldVisuals);
            return profile with { WorldProceduralVisuals = worldVisuals };
        }

        /// <summary>
        ///     <para xml:lang="en">Returns a copy with its base-game relic visual overrides replaced.</para>
        ///     <para xml:lang="zh-CN">返回替换了原版遗物视觉覆盖的副本。</para>
        /// </summary>
        /// <param name="profile">
        ///     <para xml:lang="en">Source asset profile.</para>
        ///     <para xml:lang="zh-CN">源角色资源配置。</para>
        /// </param>
        /// <param name="vanillaRelicVisualOverrides">
        ///     <para xml:lang="en">Replacement base-game relic visual override entries.</para>
        ///     <para xml:lang="zh-CN">替换用的原版遗物视觉覆盖条目数组。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A copy of <paramref name="profile" /> with <see cref="CharacterAssetProfile.VanillaRelicVisualOverrides" /> set to <paramref name="vanillaRelicVisualOverrides" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="CharacterAssetProfile.VanillaRelicVisualOverrides" /> 替换为 <paramref name="vanillaRelicVisualOverrides" /> 的 <paramref name="profile" /> 副本。</para>
        /// </returns>
        public static CharacterAssetProfile WithVanillaRelicVisualOverrides(this CharacterAssetProfile profile,
            CharacterVanillaRelicVisualOverride[] vanillaRelicVisualOverrides)
        {
            ArgumentNullException.ThrowIfNull(profile);
            ArgumentNullException.ThrowIfNull(vanillaRelicVisualOverrides);
            return profile with { VanillaRelicVisualOverrides = vanillaRelicVisualOverrides };
        }

        /// <summary>
        ///     <para xml:lang="en">Returns a copy with its base-game potion visual overrides replaced.</para>
        ///     <para xml:lang="zh-CN">返回替换了原版药水视觉覆盖的副本。</para>
        /// </summary>
        /// <param name="profile">
        ///     <para xml:lang="en">Source asset profile.</para>
        ///     <para xml:lang="zh-CN">源角色资源配置。</para>
        /// </param>
        /// <param name="vanillaPotionVisualOverrides">
        ///     <para xml:lang="en">Replacement base-game potion visual override entries.</para>
        ///     <para xml:lang="zh-CN">替换用的原版药水视觉覆盖条目数组。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A copy of <paramref name="profile" /> with <see cref="CharacterAssetProfile.VanillaPotionVisualOverrides" /> set to <paramref name="vanillaPotionVisualOverrides" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="CharacterAssetProfile.VanillaPotionVisualOverrides" /> 替换为 <paramref name="vanillaPotionVisualOverrides" /> 的 <paramref name="profile" /> 副本。</para>
        /// </returns>
        public static CharacterAssetProfile WithVanillaPotionVisualOverrides(this CharacterAssetProfile profile,
            CharacterVanillaPotionVisualOverride[] vanillaPotionVisualOverrides)
        {
            ArgumentNullException.ThrowIfNull(profile);
            ArgumentNullException.ThrowIfNull(vanillaPotionVisualOverrides);
            return profile with { VanillaPotionVisualOverrides = vanillaPotionVisualOverrides };
        }

        /// <summary>
        ///     <para xml:lang="en">Returns a copy with its base-game card visual overrides replaced.</para>
        ///     <para xml:lang="zh-CN">返回替换了原版卡牌视觉覆盖的副本。</para>
        /// </summary>
        /// <param name="profile">
        ///     <para xml:lang="en">Source asset profile.</para>
        ///     <para xml:lang="zh-CN">源角色资源配置。</para>
        /// </param>
        /// <param name="vanillaCardVisualOverrides">
        ///     <para xml:lang="en">Replacement base-game card visual override entries.</para>
        ///     <para xml:lang="zh-CN">替换用的原版卡牌视觉覆盖条目数组。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">A copy of <paramref name="profile" /> with <see cref="CharacterAssetProfile.VanillaCardVisualOverrides" /> set to <paramref name="vanillaCardVisualOverrides" />.</para>
        ///     <para xml:lang="zh-CN">将 <see cref="CharacterAssetProfile.VanillaCardVisualOverrides" /> 替换为 <paramref name="vanillaCardVisualOverrides" /> 的 <paramref name="profile" /> 副本。</para>
        /// </returns>
        public static CharacterAssetProfile WithVanillaCardVisualOverrides(this CharacterAssetProfile profile,
            CharacterVanillaCardVisualOverride[] vanillaCardVisualOverrides)
        {
            ArgumentNullException.ThrowIfNull(profile);
            ArgumentNullException.ThrowIfNull(vanillaCardVisualOverrides);
            return profile with { VanillaCardVisualOverrides = vanillaCardVisualOverrides };
        }
    }
}

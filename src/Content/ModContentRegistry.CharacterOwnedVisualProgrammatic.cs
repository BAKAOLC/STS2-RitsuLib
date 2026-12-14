using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Scaffolding.Characters;
using STS2RitsuLib.Scaffolding.Content;
using STS2RitsuLib.Scaffolding.Content.Patches;

namespace STS2RitsuLib.Content
{
    public sealed partial class ModContentRegistry
    {
        private static long _characterOwnedVisualProgrammaticWriteOrder;

        private static readonly Dictionary<string, Dictionary<string, CharacterOwnedVisualProgrammaticLayer>>
            CharacterOwnedVisualProgrammaticByCharacterEntry =
                new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        ///     <para xml:lang="en">
        ///         Tries to build the programmatic owned-visual profile registered for
        ///         <paramref name="characterEntry" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         尝试构建为 <paramref name="characterEntry" /> 注册的编程式所属视觉配置。
        ///     </para>
        /// </summary>
        internal static bool TryBuildProgrammaticCharacterOwnedVisualProfile(
            string characterEntry,
            out CharacterAssetProfile assetProfile)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(characterEntry);
            var key = NormalizeCharacterAssetEntryKey(characterEntry);

            lock (SyncRoot)
            {
                if (CharacterOwnedVisualProgrammaticByCharacterEntry.TryGetValue(key, out var byMod) &&
                    byMod.Count != 0)
                    return TryMergeCharacterOwnedVisualProgrammaticLayers(byMod.Values, out assetProfile);
                assetProfile = CharacterAssetProfile.Empty;
                return false;
            }
        }

        private static bool TryMergeCharacterOwnedVisualProgrammaticLayers(
            IEnumerable<CharacterOwnedVisualProgrammaticLayer> layers,
            out CharacterAssetProfile mergedProfile)
        {
            var ordered = layers.ToList();
            if (ordered.Count == 0)
            {
                mergedProfile = CharacterAssetProfile.Empty;
                return false;
            }

            ordered.Sort(static (x, y) => x.WriteOrder.CompareTo(y.WriteOrder));

            var merged = ordered[0].Profile;
            for (var i = 1; i < ordered.Count; i++)
                merged = CharacterAssetProfiles.Merge(merged, ordered[i].Profile);

            mergedProfile = merged;
            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers relic visuals used when <paramref name="characterEntry" /> owns the specified relic.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册 <paramref name="characterEntry" /> 拥有指定遗物时使用的遗物视觉资源。
        ///     </para>
        /// </summary>
        /// <param name="characterEntry">
        ///     <para xml:lang="en">The owning character's model <c>Id.Entry</c> key.</para>
        ///     <para xml:lang="zh-CN">持有该遗物的角色模型 <c>Id.Entry</c> 键。</para>
        /// </param>
        /// <param name="relicModelIdEntry">
        ///     <para xml:lang="en">The target relic's model <c>Id.Entry</c> key.</para>
        ///     <para xml:lang="zh-CN">目标遗物模型的 <c>Id.Entry</c> 键。</para>
        /// </param>
        /// <param name="assets">
        ///     <para xml:lang="en">The relic visual assets to apply when owned by this character.</para>
        ///     <para xml:lang="zh-CN">该角色持有此遗物时要应用的遗物视觉资源。</para>
        /// </param>
        public void RegisterCharacterOwnedRelicVisualOverride(
            string characterEntry,
            string relicModelIdEntry,
            RelicAssetProfile assets)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(characterEntry);
            ArgumentException.ThrowIfNullOrWhiteSpace(relicModelIdEntry);
            ArgumentNullException.ThrowIfNull(assets);

            var fragment = new CharacterAssetProfile(
                VanillaRelicVisualOverrides:
                [
                    new(NormalizeOwnedModelIdEntry(relicModelIdEntry), assets),
                ]);

            RegisterCharacterOwnedVisualProgrammaticLayer(characterEntry, fragment);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers relic visuals used when <typeparamref name="TCharacter" /> owns
        ///         <typeparamref name="TRelic" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册 <typeparamref name="TCharacter" /> 拥有 <typeparamref name="TRelic" /> 时使用的遗物视觉资源。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCharacter">
        ///     <para xml:lang="en">The owning <see cref="CharacterModel" /> type.</para>
        ///     <para xml:lang="zh-CN">持有该遗物的 <see cref="CharacterModel" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TRelic">
        ///     <para xml:lang="en">The target <see cref="RelicModel" /> type.</para>
        ///     <para xml:lang="zh-CN">目标 <see cref="RelicModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="assets">
        ///     <para xml:lang="en">The relic visual assets to apply when owned by <typeparamref name="TCharacter" />.</para>
        ///     <para xml:lang="zh-CN"><typeparamref name="TCharacter" /> 持有此遗物时要应用的遗物视觉资源。</para>
        /// </param>
        public void RegisterCharacterOwnedRelicVisualOverride<TCharacter, TRelic>(RelicAssetProfile assets)
            where TCharacter : CharacterModel
            where TRelic : RelicModel
        {
            RegisterCharacterOwnedRelicVisualOverride(
                ModelDb.GetId<TCharacter>().Entry,
                ModelDb.GetId<TRelic>().Entry,
                assets);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers potion visuals used when <paramref name="characterEntry" /> owns the specified potion.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册 <paramref name="characterEntry" /> 拥有指定药水时使用的药水视觉资源。
        ///     </para>
        /// </summary>
        /// <param name="characterEntry">
        ///     <para xml:lang="en">The owning character's model <c>Id.Entry</c> key.</para>
        ///     <para xml:lang="zh-CN">持有该药水的角色模型 <c>Id.Entry</c> 键。</para>
        /// </param>
        /// <param name="potionModelIdEntry">
        ///     <para xml:lang="en">The target potion's model <c>Id.Entry</c> key.</para>
        ///     <para xml:lang="zh-CN">目标药水模型的 <c>Id.Entry</c> 键。</para>
        /// </param>
        /// <param name="assets">
        ///     <para xml:lang="en">The potion visual assets to apply when owned by this character.</para>
        ///     <para xml:lang="zh-CN">该角色持有此药水时要应用的药水视觉资源。</para>
        /// </param>
        public void RegisterCharacterOwnedPotionVisualOverride(
            string characterEntry,
            string potionModelIdEntry,
            PotionAssetProfile assets)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(characterEntry);
            ArgumentException.ThrowIfNullOrWhiteSpace(potionModelIdEntry);
            ArgumentNullException.ThrowIfNull(assets);

            var fragment = new CharacterAssetProfile(
                VanillaPotionVisualOverrides:
                [
                    new(NormalizeOwnedModelIdEntry(potionModelIdEntry), assets),
                ]);

            RegisterCharacterOwnedVisualProgrammaticLayer(characterEntry, fragment);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers potion visuals used when <typeparamref name="TCharacter" /> owns
        ///         <typeparamref name="TPotion" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册 <typeparamref name="TCharacter" /> 拥有 <typeparamref name="TPotion" /> 时使用的药水视觉资源。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCharacter">
        ///     <para xml:lang="en">The owning <see cref="CharacterModel" /> type.</para>
        ///     <para xml:lang="zh-CN">持有该药水的 <see cref="CharacterModel" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TPotion">
        ///     <para xml:lang="en">The target <see cref="PotionModel" /> type.</para>
        ///     <para xml:lang="zh-CN">目标 <see cref="PotionModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="assets">
        ///     <para xml:lang="en">The potion visual assets to apply when owned by <typeparamref name="TCharacter" />.</para>
        ///     <para xml:lang="zh-CN"><typeparamref name="TCharacter" /> 持有此药水时要应用的药水视觉资源。</para>
        /// </param>
        public void RegisterCharacterOwnedPotionVisualOverride<TCharacter, TPotion>(PotionAssetProfile assets)
            where TCharacter : CharacterModel
            where TPotion : PotionModel
        {
            RegisterCharacterOwnedPotionVisualOverride(
                ModelDb.GetId<TCharacter>().Entry,
                ModelDb.GetId<TPotion>().Entry,
                assets);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers card visuals used when <paramref name="characterEntry" /> owns the specified card.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册 <paramref name="characterEntry" /> 拥有指定卡牌时使用的卡牌视觉资源。
        ///     </para>
        /// </summary>
        /// <param name="characterEntry">
        ///     <para xml:lang="en">The owning character's model <c>Id.Entry</c> key.</para>
        ///     <para xml:lang="zh-CN">持有该卡牌的角色模型 <c>Id.Entry</c> 键。</para>
        /// </param>
        /// <param name="cardModelIdEntry">
        ///     <para xml:lang="en">The target card's model <c>Id.Entry</c> key.</para>
        ///     <para xml:lang="zh-CN">目标卡牌模型的 <c>Id.Entry</c> 键。</para>
        /// </param>
        /// <param name="assets">
        ///     <para xml:lang="en">The card visual assets to apply when owned by this character.</para>
        ///     <para xml:lang="zh-CN">该角色持有此卡牌时要应用的卡牌视觉资源。</para>
        /// </param>
        public void RegisterCharacterOwnedCardVisualOverride(
            string characterEntry,
            string cardModelIdEntry,
            CardAssetProfile assets)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(characterEntry);
            ArgumentException.ThrowIfNullOrWhiteSpace(cardModelIdEntry);
            ArgumentNullException.ThrowIfNull(assets);

            var fragment = new CharacterAssetProfile(
                VanillaCardVisualOverrides:
                [
                    new(NormalizeOwnedModelIdEntry(cardModelIdEntry), assets),
                ]);

            RegisterCharacterOwnedVisualProgrammaticLayer(characterEntry, fragment);
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Registers card visuals used when <typeparamref name="TCharacter" /> owns
        ///         <typeparamref name="TCard" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         注册 <typeparamref name="TCharacter" /> 拥有 <typeparamref name="TCard" /> 时使用的卡牌视觉资源。
        ///     </para>
        /// </summary>
        /// <typeparam name="TCharacter">
        ///     <para xml:lang="en">The owning <see cref="CharacterModel" /> type.</para>
        ///     <para xml:lang="zh-CN">持有该卡牌的 <see cref="CharacterModel" /> 类型。</para>
        /// </typeparam>
        /// <typeparam name="TCard">
        ///     <para xml:lang="en">The target <see cref="CardModel" /> type.</para>
        ///     <para xml:lang="zh-CN">目标 <see cref="CardModel" /> 类型。</para>
        /// </typeparam>
        /// <param name="assets">
        ///     <para xml:lang="en">The card visual assets to apply when owned by <typeparamref name="TCharacter" />.</para>
        ///     <para xml:lang="zh-CN"><typeparamref name="TCharacter" /> 持有此卡牌时要应用的卡牌视觉资源。</para>
        /// </param>
        public void RegisterCharacterOwnedCardVisualOverride<TCharacter, TCard>(CardAssetProfile assets)
            where TCharacter : CharacterModel
            where TCard : CardModel
        {
            RegisterCharacterOwnedCardVisualOverride(
                ModelDb.GetId<TCharacter>().Entry,
                ModelDb.GetId<TCard>().Entry,
                assets);
        }

        private void RegisterCharacterOwnedVisualProgrammaticLayer(
            string characterEntry,
            CharacterAssetProfile fragment)
        {
            var key = NormalizeCharacterAssetEntryKey(characterEntry);

            lock (SyncRoot)
            {
                if (!CharacterOwnedVisualProgrammaticByCharacterEntry.TryGetValue(key, out var byMod))
                {
                    byMod = new(StringComparer.OrdinalIgnoreCase);
                    CharacterOwnedVisualProgrammaticByCharacterEntry[key] = byMod;
                }

                _characterOwnedVisualProgrammaticWriteOrder++;
                var write = _characterOwnedVisualProgrammaticWriteOrder;

                if (byMod.TryGetValue(ModId, out var existing))
                {
                    var merged = CharacterAssetProfiles.Merge(existing.Profile, fragment);
                    byMod[ModId] = new(merged, write);
                }
                else
                {
                    byMod[ModId] = new(fragment, write);
                }
            }

            ModCharacterOwnedVisualOverrideHelper.InvalidateCachesForCharacterEntry(key);
            RuntimeAssetRefreshCoordinator.Request(
                RuntimeAssetRefreshScope.Cards | RuntimeAssetRefreshScope.Relics | RuntimeAssetRefreshScope.Potions);
            _logger.Info($"[Content] Programmatic owned visual override for character '{key}' ({ModId}).");
        }

        private sealed record CharacterOwnedVisualProgrammaticLayer(
            CharacterAssetProfile Profile,
            long WriteOrder);
    }
}

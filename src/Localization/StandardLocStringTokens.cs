using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using SmartFormat.Core.Extensions;
using STS2RitsuLib.Localization.SmartFormat;

namespace STS2RitsuLib.Localization
{
    internal static class StandardLocStringTokens
    {
        internal const string SingleStarIconKey = "singleStarIcon";
        internal const string EnergyPrefixKey = "energyPrefix";
        internal const string SingleStarIconSprite = "[img]res://images/packed/sprite_fonts/star_icon.png[/img]";

        internal static LocString AddStandardIconTokens(LocString locString, string? energyPrefix = null)
        {
            ArgumentNullException.ThrowIfNull(locString);

            if (!locString.Variables.ContainsKey(SingleStarIconKey))
                locString.Add(SingleStarIconKey, SingleStarIconSprite);

            if (!locString.Variables.ContainsKey(EnergyPrefixKey))
                locString.Add(EnergyPrefixKey, energyPrefix ?? string.Empty);

            var effectivePrefix = locString.Variables.TryGetValue(EnergyPrefixKey, out var existing) &&
                                  existing is string existingPrefix &&
                                  !string.IsNullOrEmpty(existingPrefix)
                ? existingPrefix
                : energyPrefix;

            if (string.IsNullOrEmpty(effectivePrefix))
                return locString;

            foreach (var value in locString.Variables.Values)
                if (value is EnergyVar energyVar && string.IsNullOrEmpty(energyVar.ColorPrefix))
                    energyVar.ColorPrefix = effectivePrefix;

            return locString;
        }

        internal static LocString AddStandardIconTokens(AbstractModel model, LocString locString)
        {
            ArgumentNullException.ThrowIfNull(model);
            ArgumentNullException.ThrowIfNull(locString);

            return AddStandardIconTokens(locString, ResolveEnergyPrefix(model, locString));
        }

        internal static string? ResolveEnergyPrefix(AbstractModel model, LocString? locString = null)
        {
            if (locString != null &&
                locString.Variables.TryGetValue(EnergyPrefixKey, out var value) &&
                value is string existingPrefix &&
                !string.IsNullOrEmpty(existingPrefix))
                return existingPrefix;

            return model switch
            {
                CardModel or EnchantmentModel or PotionModel or PowerModel or RelicModel or IPoolModel =>
                    EnergyIconHelper.GetPrefix(model),
                AfflictionModel { HasCard: true } affliction => EnergyIconHelper.GetPrefix(affliction.Card),
                OrbModel { IsMutable: true } orb => orb.Owner.Character.CardPool.Title,
                _ => null,
            };
        }
    }

    internal sealed class StandardIconLocStringSource : ISource
    {
        public bool TryEvaluateSelector(ISelectorInfo selectorInfo)
        {
            ArgumentNullException.ThrowIfNull(selectorInfo);

            if (selectorInfo.SelectorIndex != 0)
                return false;

            if (StringComparer.Ordinal.Equals(selectorInfo.SelectorText, StandardLocStringTokens.SingleStarIconKey))
            {
                selectorInfo.Result = StandardLocStringTokens.SingleStarIconSprite;
                return true;
            }

            if (StringComparer.Ordinal.Equals(selectorInfo.SelectorText, StandardLocStringTokens.EnergyPrefixKey))
            {
                selectorInfo.Result = string.Empty;
                return true;
            }

            return false;
        }
    }

    internal static class StandardLocStringTokensBootstrap
    {
        private static bool _initialized;

        internal static void Initialize()
        {
            if (_initialized)
                return;

            _initialized = true;
            ModSmartFormatExtensionRegistry.For(Const.ModId)
                .RegisterSource<StandardIconLocStringSource>();
        }
    }
}

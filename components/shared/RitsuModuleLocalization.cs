using STS2RitsuLib.Utils;

namespace STS2RitsuLib
{
    internal static class RitsuModuleLocalization
    {
        private static readonly Lazy<I18N> Localization = new(() => I18N.CreateForAssets(
            "RitsuLib-ModSettings", "localization/settings"));

        internal static I18N Instance => Localization.Value;

        internal static event Action? LanguageChanged;

        internal static string NormalizeLanguage(string? value)
        {
            if (string.IsNullOrWhiteSpace(value) || value == "game")
                return "game";

            var code = I18N.NormalizeLanguageCode(value);
            return Instance.EnumerateAvailableLanguages().Contains(code) ? code : "game";
        }

        internal static void ApplyLanguage(string? value)
        {
            var code = NormalizeLanguage(value);
            if (code == "game" && !Localization.IsValueCreated)
                return;

            var language = code == "game" ? null : code;
            if (Instance.LanguageOverride == language)
                return;

            Instance.LanguageOverride = language;
            Instance.ForceReload();
            LanguageChanged?.Invoke();
        }

        internal static string Get(string key, string fallback)
        {
            return Instance.Get(key, fallback);
        }

        internal static string GetPublishedOrFallback(string key, string fallback)
        {
            return Localization.IsValueCreated
                ? Localization.Value.GetPublishedOrFallback(key, fallback)
                : fallback;
        }
    }
}

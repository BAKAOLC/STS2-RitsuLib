using STS2RitsuLib.Utils;

namespace STS2RitsuLib
{
    internal static class RitsuModuleLocalization
    {
        private static readonly Lazy<I18N> Localization = new(() => I18N.CreateForAssets(
            "RitsuLib-ModSettings", "localization/settings"));

        internal static I18N Instance => Localization.Value;

        private static string? _languageOverride;

        internal static string? LanguageOverride => Volatile.Read(ref _languageOverride);

        internal static event Action? LanguageChanged;

        internal static string NormalizeLanguage(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return "game";

            var trimmed = value.Trim();
            if (string.Equals(trimmed, "game", StringComparison.OrdinalIgnoreCase))
                return "game";

            var code = I18N.NormalizeLanguageCode(trimmed);
            return Instance.EnumerateAvailableLanguages().Contains(code, StringComparer.OrdinalIgnoreCase)
                ? code
                : "game";
        }

        internal static void ApplyLanguage(string? value)
        {
            var code = NormalizeLanguage(value);
            if (string.Equals(code, "game", StringComparison.OrdinalIgnoreCase) && !Localization.IsValueCreated)
                return;

            var language = string.Equals(code, "game", StringComparison.OrdinalIgnoreCase) ? null : code;
            if (string.Equals(LanguageOverride, language, StringComparison.OrdinalIgnoreCase))
                return;

            Volatile.Write(ref _languageOverride, language);
            Instance.ForceReload();
            NotifyLanguageChanged();
        }

        private static void NotifyLanguageChanged()
        {
            var handlers = LanguageChanged?.GetInvocationList();
            if (handlers == null)
                return;

            foreach (var handler in handlers)
                try
                {
                    ((Action)handler).Invoke();
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    RitsuLibFramework.Logger.Warn($"[Localization] UI language change listener failed: {ex.Message}");
                }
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

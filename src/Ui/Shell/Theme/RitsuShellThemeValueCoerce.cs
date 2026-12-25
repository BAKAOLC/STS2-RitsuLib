using System.Globalization;
using System.Reflection;
using Godot;
using Godot.Collections;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.Fonts;
using FileAccess = Godot.FileAccess;

namespace STS2RitsuLib.Ui.Shell.Theme
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Converts resolved token values into colors, finite numbers, Boolean values, and fonts used by
    ///         shell-theme snapshots.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         将已解析的令牌值转换为 Shell 主题快照所用的颜色、有限数值、布尔值及字体。
    ///     </para>
    /// </summary>
    internal static class RitsuShellThemeValueCoerce
    {
        public const string DefaultFontFallbackPath = "res://themes/kreon_regular_shared.tres";

        private const string GameFallbacksAppliedMetaKey = "_ritsulib_game_font_fallbacks_applied";

        private static readonly Lock FontGate = new();

        private static readonly System.Collections.Generic.Dictionary<string, Font> FontCache =
            new(StringComparer.Ordinal);

        private static readonly MethodInfo? GetFontForLanguageMethod =
            AccessTools.Method(typeof(FontManager), "GetFontForLanguage", [typeof(string), typeof(FontType)]);

        private static readonly MethodInfo? GetSubstituteFontMethod =
            AccessTools.Method(typeof(FontManager), nameof(FontManager.GetSubstituteFont),
                [typeof(string), typeof(FontType)]);

        private static readonly string[] GameFallbackFontPaths =
        [
            "res://themes/fonts/ara/alyamama_regular_shared.tres",
            "res://themes/fonts/zhs/noto_sans_mono_cjksc_regular_shared.tres",
            "res://themes/fonts/jpn/noto_sans_cjkjp_regular_shared.tres",
            "res://themes/fonts/kor/gyeonggi_cheonnyeon_batang_bold_shared.tres",
            "res://themes/fonts/tha/cs_chat_thai_ui_shared.tres",
            "res://themes/fonts/rus/fira_sans_extra_condensed_regular_shared.tres",
        ];

        private static readonly HashSet<string> GameLocaleFontResourcePaths = new(StringComparer.OrdinalIgnoreCase)
        {
            "res://themes/fonts/zhs/noto_sans_mono_cjksc_regular_shared.tres",
            "res://themes/fonts/zhs/source_han_serif_sc_bold_shared.tres",
            "res://themes/fonts/zhs/source_han_serif_sc_medium_shared.tres",
            "res://themes/fonts/jpn/noto_sans_cjkjp_regular_shared.tres",
            "res://themes/fonts/jpn/noto_sans_cjkjp_bold_shared.tres",
            "res://themes/fonts/jpn/noto_sans_cjkjp_medium_shared.tres",
            "res://themes/fonts/kor/gyeonggi_cheonnyeon_batang_bold_shared.tres",
            "res://themes/fonts/tha/cs_chat_thai_ui_shared.tres",
            "res://themes/fonts/rus/fira_sans_extra_condensed_regular_shared.tres",
            "res://themes/fonts/rus/fira_sans_extra_condensed_bold_shared.tres",
            "res://themes/fonts/rus/fira_sans_extra_condensed_italic_shared.tres",
        };

        private static Font? _fallbackFont;

        public static bool TryAsColor(object? raw, out Color color)
        {
            color = Colors.Transparent;
            if (raw is Color direct)
            {
                color = direct;
                return true;
            }

            return raw is string s && TryParseHexColor(s, out color);
        }

        public static bool TryAsDouble(object? raw, out double value)
        {
            value = 0;
            switch (raw)
            {
                case null:
                    return false;
                case double d when double.IsFinite(d):
                    value = d;
                    return true;
                case double:
                    return false;
                case long l:
                    value = l;
                    return true;
                case int i:
                    value = i;
                    return true;
                case bool b:
                    value = b ? 1d : 0d;
                    return true;
                case string s when double.TryParse(
                    s,
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out var parsed) && double.IsFinite(parsed):
                    value = parsed;
                    return true;
                default:
                    return false;
            }
        }

        public static bool TryAsBool(object? raw, out bool value)
        {
            value = false;
            switch (raw)
            {
                case bool b:
                    value = b;
                    return true;
                case long l:
                    value = l != 0;
                    return true;
                case int i:
                    value = i != 0;
                    return true;
                case double d when double.IsFinite(d):
                    value = d >= 0.5;
                    return true;
                case double:
                    return false;
                case string s when bool.TryParse(s, out var parsed):
                    value = parsed;
                    return true;
                default:
                    return false;
            }
        }

        public static Font AsFont(object? raw, FontType fontType = FontType.Regular)
        {
            if (!TryGetActiveSubstitute(GetCurrentLanguage(), fontType, out var font) || font == null)
                return TryLoadFont(raw as string);

            if (RitsuModuleLocalization.LanguageOverride != null)
            {
                var fallback = TryLoadFont(raw as string);
                if (ReferenceEquals(font, fallback))
                    return font;

                return new FontVariation { BaseFont = font, Fallbacks = [fallback] };
            }

            ApplyGameFallbacks(font);
            return font;
        }

        internal static void InvalidateFontCache()
        {
            lock (FontGate)
            {
                FontCache.Clear();
                _fallbackFont = null;
            }
        }

        internal static string? GetCurrentLanguage()
        {
            return RitsuModuleLocalization.LanguageOverride ?? LocManager.Instance?.Language;
        }

        internal static bool AreFontTokensCurrent(FontTokens fonts)
        {
            return AreFontTokensCurrent(fonts, default);
        }

        internal static FontSubstitutionState CaptureFontSubstitutionState()
        {
            var language = GetCurrentLanguage();
            return new(
                TryGetActiveSubstitute(language, FontType.Regular, out _),
                TryGetActiveSubstitute(language, FontType.Bold, out _));
        }

        internal static bool IsFontValid(Font? font)
        {
            if (font == null || !GodotObject.IsInstanceValid(font))
                return false;

            var current = font;
            for (var depth = 0; depth < 8; depth++)
            {
                if (current is not FontVariation variation)
                    return true;

                var baseFont = variation.BaseFont;
                if (baseFont == null)
                    return true;
                if (!GodotObject.IsInstanceValid(baseFont))
                    return false;

                current = baseFont;
            }

            return true;
        }

        internal static bool AreFontInstancesValid(FontTokens fonts)
        {
            return IsFontValid(fonts.Body) &&
                   IsFontValid(fonts.BodyBold) &&
                   IsFontValid(fonts.Button);
        }

        internal static bool AreFontTokensCurrent(FontTokens fonts, FontSubstitutionState substitutionState)
        {
            if (!AreFontInstancesValid(fonts))
                return false;

            var language = GetCurrentLanguage();
            return IsFontSlotCurrent(fonts.Body, language, FontType.Regular,
                       substitutionState.RegularSubstituted) &&
                   IsFontSlotCurrent(fonts.BodyBold, language, FontType.Bold,
                       substitutionState.BoldSubstituted) &&
                   IsFontSlotCurrent(fonts.Button, language, FontType.Bold,
                       substitutionState.BoldSubstituted);
        }

        public static bool TryParseHexColor(string raw, out Color color)
        {
            color = Colors.Transparent;
            var span = raw.AsSpan().Trim();
            if (span.Length > 0 && span[0] == '#')
                span = span[1..];

            if (span.Length != 6 && span.Length != 8)
                return false;

            if (!TryParseHexByte(span[0], span[1], out var r) ||
                !TryParseHexByte(span[2], span[3], out var g) ||
                !TryParseHexByte(span[4], span[5], out var b))
                return false;

            byte a = 255;
            if (span.Length == 8 && !TryParseHexByte(span[6], span[7], out a))
                return false;

            color = new(r / 255f, g / 255f, b / 255f, a / 255f);
            return true;
        }

        private static bool TryParseHexByte(char hi, char lo, out byte value)
        {
            var h = HexNibble(hi);
            var l = HexNibble(lo);
            if ((h | l) < 0)
            {
                value = 0;
                return false;
            }

            value = (byte)((h << 4) | l);
            return true;
        }

        private static int HexNibble(char c)
        {
            return c switch
            {
                >= '0' and <= '9' => c - '0',
                >= 'a' and <= 'f' => c - 'a' + 10,
                >= 'A' and <= 'F' => c - 'A' + 10,
                _ => -1,
            };
        }

        private static Font TryLoadFont(string? rawPath)
        {
            var fallback = GetFallbackFont();
            if (string.IsNullOrWhiteSpace(rawPath))
                return fallback;

            var s = rawPath.Trim();
            if (!TryNormalizeFontPath(ref s))
                return fallback;

            lock (FontGate)
            {
                if (FontCache.TryGetValue(s, out var cached) && IsFontValid(cached))
                    return cached;

                var loaded = LoadValidFontResource(s) ?? fallback;
                ApplyGameFallbacks(loaded);

                FontCache[s] = loaded;
                return loaded;
            }
        }

        private static bool TryGetActiveSubstitute(
            string? language,
            FontType fontType,
            out Font? substitute)
        {
            substitute = null;
            var useLocaleFont = RitsuModuleLocalization.LanguageOverride != null;
            if (!useLocaleFont && !HasExternalFontSubstitutionPatch())
                return false;

            if (string.IsNullOrWhiteSpace(language) || !FontManager.NeedsFontSubstitution(language))
                return false;

            try
            {
                var candidate = FontManager.GetSubstituteFont(language, fontType);
                if (!IsFontValid(candidate) || (!useLocaleFont && IsGameLocaleFontResource(candidate!)))
                    return false;

                substitute = candidate;
                return true;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn($"[ShellTheme] Cannot load {language} {fontType} font: {ex.Message}");
                return false;
            }
        }

        private static bool IsFontSlotCurrent(
            Font font,
            string? language,
            FontType fontType,
            bool snapshotSubstituted)
        {
            var substituted = TryGetActiveSubstitute(language, fontType, out var candidate);
            if (substituted != snapshotSubstituted)
                return false;

            return !substituted || ReferenceEquals(candidate, font) ||
                   (font is FontVariation variation && ReferenceEquals(candidate, variation.BaseFont));
        }

        private static bool HasExternalFontSubstitutionPatch()
        {
            return HasHarmonyPatch(GetFontForLanguageMethod) || HasHarmonyPatch(GetSubstituteFontMethod);

            static bool HasHarmonyPatch(MethodBase? method)
            {
                if (method == null)
                    return false;

                var patchInfo = Harmony.GetPatchInfo(method);
                return patchInfo != null &&
                       (patchInfo.Prefixes.Count > 0 ||
                        patchInfo.Postfixes.Count > 0 ||
                        patchInfo.Transpilers.Count > 0 ||
                        patchInfo.Finalizers.Count > 0);
            }
        }

        private static bool IsGameLocaleFontResource(Font font)
        {
            while (true)
            {
                if (!GodotObject.IsInstanceValid(font))
                    return false;

                var path = font.ResourcePath;
                if (!string.IsNullOrWhiteSpace(path) && GameLocaleFontResourcePaths.Contains(path))
                    return true;

                if (font is FontVariation { BaseFont: { } baseFont })
                {
                    font = baseFont;
                    continue;
                }

                if (font is not FontFile fontFile)
                    return false;
                var basePath = fontFile.ResourcePath;
                return !string.IsNullOrWhiteSpace(basePath) && GameLocaleFontResourcePaths.Contains(basePath);
            }
        }

        private static void ApplyGameFallbacks(Font font)
        {
            if (!IsFontValid(font))
                return;

            var baseFont = FindBaseFontFile(font);
            if (baseFont != null)
                AddGameFallbacks(baseFont);
        }

        private static FontFile? FindBaseFontFile(Font font)
        {
            var visited = new HashSet<Font>(ReferenceEqualityComparer.Instance);
            while (GodotObject.IsInstanceValid(font) && visited.Add(font))
            {
                if (font is FontFile fontFile)
                    return fontFile;

                if (font is not FontVariation { BaseFont: { } baseFont })
                    return null;

                font = baseFont;
            }

            return null;
        }

        private static void AddGameFallbacks(FontFile baseFont)
        {
            if (baseFont.HasMeta(GameFallbacksAppliedMetaKey))
                return;

            var combined = new Array<Font>();
            var existing = baseFont.GetFallbacks();
            if (existing != null)
                foreach (var f in existing)
                    if (IsFontValid(f))
                        combined.Add(f);

            foreach (var path in GameFallbackFontPaths)
                AddFontFallbackIfAvailable(baseFont, combined, path);

            baseFont.SetFallbacks(combined);
            baseFont.SetMeta(GameFallbacksAppliedMetaKey, true);
        }

        private static void AddFontFallbackIfAvailable(FontFile baseFont, Array<Font> target, string path)
        {
            if (TryLoadFontResource(path, out var resourceFont))
            {
                if (ReferenceEquals(resourceFont, baseFont) ||
                    ReferenceEquals(FindBaseFontFile(resourceFont), baseFont))
                    return;

                target.Add(resourceFont);
                return;
            }

            if (!RawFontFileExists(path))
                return;

            var font = new FontFile();
            if (font.LoadDynamicFont(path) == Error.Ok)
            {
                target.Add(font);
                return;
            }

            font.Dispose();
        }

        private static Font? LoadValidFontResource(string path)
        {
            var loaded = ResourceLoader.Load<Font>(path);
            if (IsFontValid(loaded))
                return loaded;

            var reloaded = ResourceLoader.Load<Font>(path, cacheMode: ResourceLoader.CacheMode.Ignore);
            return IsFontValid(reloaded) ? reloaded : null;
        }

        private static bool TryLoadFontResource(string path, out Font font)
        {
            font = null!;
            if (!IsGodotPath(path) || !ResourceLoader.Exists(path))
                return false;

            var loaded = LoadValidFontResource(path);
            if (loaded == null)
                return false;

            font = loaded;
            return true;
        }

        private static bool RawFontFileExists(string path)
        {
            return IsGodotPath(path)
                ? FileAccess.FileExists(path)
                : File.Exists(path);
        }

        private static bool IsGodotPath(string path)
        {
            return path.StartsWith("res://", StringComparison.OrdinalIgnoreCase) ||
                   path.StartsWith("user://", StringComparison.OrdinalIgnoreCase);
        }

        private static Font GetFallbackFont()
        {
            lock (FontGate)
            {
                if (IsFontValid(_fallbackFont))
                    return _fallbackFont!;

                var loaded = LoadValidFontResource(DefaultFontFallbackPath);
                if (loaded == null)
                {
                    var engineFallback = ThemeDB.FallbackFont;
                    loaded = IsFontValid(engineFallback) ? engineFallback : new FontVariation();
                }

                ApplyGameFallbacks(loaded);

                _fallbackFont = loaded;
                FontCache[DefaultFontFallbackPath] = loaded;
                return loaded;
            }
        }

        private static bool TryNormalizeFontPath(ref string path)
        {
            if (path.StartsWith("res://", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("user://", StringComparison.OrdinalIgnoreCase))
                return true;

            if (!RitsuShellThemePaths.TryEnsureShellThemesDirectory(out var themesAbs))
                return false;

            try
            {
                if (Path.IsPathRooted(path))
                    return false;

                var themesRoot = Path.GetFullPath(themesAbs);
                var absolutePath = Path.GetFullPath(Path.Combine(themesRoot, path));
                var relativePath = Path.GetRelativePath(themesRoot, absolutePath);
                if (relativePath == ".." ||
                    relativePath.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal) ||
                    Path.IsPathRooted(relativePath))
                    return false;

                path = ProjectSettings.LocalizePath(absolutePath);
                return true;
            }
            catch (Exception ex)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[ShellTheme] Could not resolve theme-relative font path '{path}': {ex}");
                return false;
            }
        }
    }

    internal readonly record struct FontSubstitutionState(bool RegularSubstituted, bool BoldSubstituted);
}

using System.Globalization;
using Godot;

namespace STS2RitsuLib.RuntimeInput
{
    internal static class RuntimeHotkeyParser
    {
        private const string ActionPrefix = "action:";

        private static readonly Lazy<Dictionary<string, Key>> KeycodeLookup = new(BuildKeycodeLookup);

        internal static bool TryNormalizeBinding(string? text, out string normalized)
        {
            return TryParse(text, out _, out normalized);
        }

        public static bool TryParse(string? text, out RuntimeHotkeyBinding binding, out string normalized)
        {
            binding = default;
            normalized = string.Empty;
            if (string.IsNullOrWhiteSpace(text))
                return false;

            if (TryParseActionBinding(text, out binding, out normalized))
                return true;

            var parts = text.Split('+', StringSplitOptions.TrimEntries);
            if (parts.Length == 0 || parts.Any(string.IsNullOrEmpty))
                return false;

            var ctrl = ModifierRequirement.NotPressed;
            var alt = ModifierRequirement.NotPressed;
            var shift = ModifierRequirement.NotPressed;
            var meta = ModifierRequirement.NotPressed;
            Key? primaryKey = null;
            var seenModifiers = new HashSet<ModifierKind>();

            foreach (var rawPart in parts)
            {
                var token = rawPart.Trim();
                if (TryParseModifierToken(token, out var kind, out var requirement))
                {
                    if (!seenModifiers.Add(kind))
                        return false;

                    switch (kind)
                    {
                        case ModifierKind.Ctrl:
                            ctrl = requirement;
                            break;
                        case ModifierKind.Alt:
                            alt = requirement;
                            break;
                        case ModifierKind.Shift:
                            shift = requirement;
                            break;
                        case ModifierKind.Meta:
                            meta = requirement;
                            break;
                    }

                    if (parts.Length == 1)
                        primaryKey = ModifierKindToPrimaryKey(kind);
                    continue;
                }

                if (primaryKey != null || !TryParseKeyToken(token, out var parsedKey))
                    return false;
                primaryKey = parsedKey;
            }

            primaryKey ??= ctrl != ModifierRequirement.NotPressed
                ? ModifierKindToPrimaryKey(ModifierKind.Ctrl)
                : alt != ModifierRequirement.NotPressed
                    ? ModifierKindToPrimaryKey(ModifierKind.Alt)
                    : shift != ModifierRequirement.NotPressed
                        ? ModifierKindToPrimaryKey(ModifierKind.Shift)
                        : meta != ModifierRequirement.NotPressed
                            ? ModifierKindToPrimaryKey(ModifierKind.Meta)
                            : null;

            if (primaryKey == null)
                return false;

            normalized = BuildCanonicalString(primaryKey.Value, ctrl, alt, shift, meta);
            binding = new(RuntimeHotkeyBindingKind.Key, primaryKey.Value, ctrl, alt, shift, meta, null, normalized);
            return true;
        }

        public static string ActionBinding(string actionName)
        {
            var normalizedAction = NormalizeActionName(actionName);
            return string.IsNullOrWhiteSpace(normalizedAction) ? string.Empty : $"{ActionPrefix}{normalizedAction}";
        }

        public static string NormalizeOrDefault(string? text, string fallback)
        {
            return TryParse(text, out _, out var normalized) ? normalized : fallback;
        }

        internal static bool IsModifierKey(Key key)
        {
            return GetModifierKind(key) != ModifierKind.None;
        }

        internal static ModifierKind GetModifierKind(Key key)
        {
            var name = key.ToString().ToLowerInvariant();
            if (name.Contains("ctrl") || name.Contains("control"))
                return ModifierKind.Ctrl;
            if (name.Contains("alt"))
                return ModifierKind.Alt;
            if (name.Contains("shift"))
                return ModifierKind.Shift;
            if (name.Contains("meta") || name.Contains("cmd") || name.Contains("command"))
                return ModifierKind.Meta;
            return ModifierKind.None;
        }

        internal static ModifierKind GetModifierKindForKeyEvent(InputEventKey keyEvent)
        {
            return GetModifierKind(keyEvent.PhysicalKeycode) is var physicalKind and not ModifierKind.None
                ? physicalKind
                : GetModifierKind(keyEvent.Keycode);
        }

        internal static bool ModifierStateMatches(
            ModifierKind kind,
            ModifierRequirement requirement,
            InputEventKey keyEvent,
            RuntimeModifierSideState modifierSides)
        {
            return requirement switch
            {
                ModifierRequirement.NotPressed => !IsModifierPressed(kind, keyEvent),
                ModifierRequirement.AnySide => IsModifierPressed(kind, keyEvent),
                ModifierRequirement.LeftOnly or ModifierRequirement.RightOnly =>
                    IsModifierPressed(kind, keyEvent) && modifierSides.IsPressed(kind, requirement),
                _ => false,
            };
        }

        private static bool IsModifierPressed(ModifierKind kind, InputEventKey keyEvent)
        {
            if (GetModifierKindForKeyEvent(keyEvent) == kind)
                return true;

            return kind switch
            {
                ModifierKind.Ctrl => keyEvent.CtrlPressed,
                ModifierKind.Alt => keyEvent.AltPressed,
                ModifierKind.Shift => keyEvent.ShiftPressed,
                ModifierKind.Meta => keyEvent.MetaPressed,
                _ => false,
            };
        }

        private static bool TryParseModifierToken(string token, out ModifierKind kind,
            out ModifierRequirement requirement)
        {
            var normalized = token.Replace("_", string.Empty, true, CultureInfo.InvariantCulture)
                .Replace("-", string.Empty, true, CultureInfo.InvariantCulture)
                .ToLowerInvariant();

            switch (normalized)
            {
                case "ctrl":
                case "control":
                    kind = ModifierKind.Ctrl;
                    requirement = ModifierRequirement.AnySide;
                    return true;
                case "leftctrl":
                case "leftcontrol":
                case "lctrl":
                case "lcontrol":
                    kind = ModifierKind.Ctrl;
                    requirement = ModifierRequirement.LeftOnly;
                    return true;
                case "rightctrl":
                case "rightcontrol":
                case "rctrl":
                case "rcontrol":
                    kind = ModifierKind.Ctrl;
                    requirement = ModifierRequirement.RightOnly;
                    return true;
                case "alt":
                    kind = ModifierKind.Alt;
                    requirement = ModifierRequirement.AnySide;
                    return true;
                case "leftalt":
                case "lalt":
                    kind = ModifierKind.Alt;
                    requirement = ModifierRequirement.LeftOnly;
                    return true;
                case "rightalt":
                case "ralt":
                    kind = ModifierKind.Alt;
                    requirement = ModifierRequirement.RightOnly;
                    return true;
                case "shift":
                    kind = ModifierKind.Shift;
                    requirement = ModifierRequirement.AnySide;
                    return true;
                case "leftshift":
                case "lshift":
                    kind = ModifierKind.Shift;
                    requirement = ModifierRequirement.LeftOnly;
                    return true;
                case "rightshift":
                case "rshift":
                    kind = ModifierKind.Shift;
                    requirement = ModifierRequirement.RightOnly;
                    return true;
                case "meta":
                case "cmd":
                case "command":
                    kind = ModifierKind.Meta;
                    requirement = ModifierRequirement.AnySide;
                    return true;
                case "leftmeta":
                case "leftcmd":
                case "leftcommand":
                case "lmeta":
                case "lcmd":
                    kind = ModifierKind.Meta;
                    requirement = ModifierRequirement.LeftOnly;
                    return true;
                case "rightmeta":
                case "rightcmd":
                case "rightcommand":
                case "rmeta":
                case "rcmd":
                    kind = ModifierKind.Meta;
                    requirement = ModifierRequirement.RightOnly;
                    return true;
                default:
                    kind = ModifierKind.None;
                    requirement = ModifierRequirement.NotPressed;
                    return false;
            }
        }

        private static bool TryParseKeyToken(string token, out Key key)
        {
            key = Key.None;
            if (string.IsNullOrWhiteSpace(token))
                return false;

            if (token.Contains(',') || IsInvalidNumericToken(token))
                return false;

            if (!StartsWithNumericToken(token) &&
                Enum.TryParse(token, true, out Key parsed) &&
                IsBindableKey(parsed))
            {
                key = parsed;
                return true;
            }

            if (TryParseKeyAlias(token, out key))
                return true;

            var lookup = KeycodeLookup.Value;
            if (lookup.TryGetValue(token, out key))
                return true;

            var compact = StripKeySeparators(token);
            return compact.Length > 0 && lookup.TryGetValue(compact, out key);
        }

        private static bool IsBindableKey(Key key)
        {
            return key != Key.None &&
                   key != Key.Special &&
                   key != Key.Unknown &&
                   Enum.IsDefined(key);
        }

        private static bool StartsWithNumericToken(string token)
        {
            var first = token[0];
            return char.IsDigit(first) || first is '+' or '-';
        }

        private static bool IsInvalidNumericToken(string token)
        {
            if (token.Length <= 1)
                return false;

            var index = token[0] is '+' or '-' ? 1 : 0;
            if (index >= token.Length)
                return false;

            for (var i = index; i < token.Length; i++)
                if (!char.IsDigit(token[i]))
                    return false;

            return true;
        }

        private static string StripKeySeparators(string token)
        {
            return token
                .Replace(" ", string.Empty, StringComparison.Ordinal)
                .Replace("_", string.Empty, StringComparison.Ordinal)
                .Replace("-", string.Empty, StringComparison.Ordinal);
        }

        private static bool TryParseKeyAlias(string token, out Key key)
        {
            if (token == "-")
            {
                key = Key.Minus;
                return true;
            }

            var compact = StripKeySeparators(token).ToLowerInvariant();
            key = compact switch
            {
                "keypad0" or "numpad0" => Key.Kp0,
                "keypad1" or "numpad1" => Key.Kp1,
                "keypad2" or "numpad2" => Key.Kp2,
                "keypad3" or "numpad3" => Key.Kp3,
                "keypad4" or "numpad4" => Key.Kp4,
                "keypad5" or "numpad5" => Key.Kp5,
                "keypad6" or "numpad6" => Key.Kp6,
                "keypad7" or "numpad7" => Key.Kp7,
                "keypad8" or "numpad8" => Key.Kp8,
                "keypad9" or "numpad9" => Key.Kp9,
                "keypadadd" or "numpadadd" or "keypadplus" or "numpadplus" or "kpplus" => Key.KpAdd,
                "keypadsubtract" or "numpadsubtract" or "keypadminus" or "numpadminus" or "kpminus" => Key.KpSubtract,
                "keypadmultiply" or "numpadmultiply" or "keypadstar" or "numpadstar" or "kpstar" => Key.KpMultiply,
                "keypaddivide" or "numpaddivide" or "keypadslash" or "numpadslash" or "kpslash" => Key.KpDivide,
                "keypadperiod" or "numpadperiod" or "keypaddecimal" or "numpaddecimal" or "kpdecimal"
                    or "keypaddot" or "numpaddot" or "kpdot" => Key.KpPeriod,
                "keypadenter" or "numpadenter" or "keypadreturn" or "numpadreturn" or "kpreturn" => Key.KpEnter,
                _ => Key.None,
            };
            return key != Key.None;
        }

        private static Dictionary<string, Key> BuildKeycodeLookup()
        {
            var map = new Dictionary<string, Key>(StringComparer.OrdinalIgnoreCase);
            foreach (var candidate in Enum.GetValues<Key>())
            {
                if (!IsBindableKey(candidate))
                    continue;

                string keycodeString;
                try
                {
                    keycodeString = OS.GetKeycodeString(candidate);
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    continue;
                }

                if (string.IsNullOrWhiteSpace(keycodeString))
                    continue;

                map.TryAdd(keycodeString, candidate);
                var compact = StripKeySeparators(keycodeString);
                if (compact.Length > 0)
                    map.TryAdd(compact, candidate);
            }

            return map;
        }

        private static bool TryParseActionBinding(string text, out RuntimeHotkeyBinding binding, out string normalized)
        {
            binding = default;
            normalized = string.Empty;

            var trimmed = text.Trim();
            if (!trimmed.StartsWith(ActionPrefix, StringComparison.OrdinalIgnoreCase))
                return false;

            var actionName = NormalizeActionName(trimmed[ActionPrefix.Length..]);
            if (string.IsNullOrWhiteSpace(actionName))
                return false;

            normalized = $"{ActionPrefix}{actionName}";
            binding = new(
                RuntimeHotkeyBindingKind.Action,
                Key.None,
                ModifierRequirement.NotPressed,
                ModifierRequirement.NotPressed,
                ModifierRequirement.NotPressed,
                ModifierRequirement.NotPressed,
                actionName,
                normalized);
            return true;
        }

        private static string NormalizeActionName(string? actionName)
        {
            return actionName?.Trim() ?? string.Empty;
        }

        private static string BuildCanonicalString(Key primaryKey, ModifierRequirement ctrl, ModifierRequirement alt,
            ModifierRequirement shift, ModifierRequirement meta)
        {
            var parts = new List<string>();
            if (ctrl != ModifierRequirement.NotPressed && !SameModifierAsPrimary(primaryKey, ModifierKind.Ctrl))
                parts.Add(RequirementToken(ModifierKind.Ctrl, ctrl));
            if (alt != ModifierRequirement.NotPressed && !SameModifierAsPrimary(primaryKey, ModifierKind.Alt))
                parts.Add(RequirementToken(ModifierKind.Alt, alt));
            if (shift != ModifierRequirement.NotPressed && !SameModifierAsPrimary(primaryKey, ModifierKind.Shift))
                parts.Add(RequirementToken(ModifierKind.Shift, shift));
            if (meta != ModifierRequirement.NotPressed && !SameModifierAsPrimary(primaryKey, ModifierKind.Meta))
                parts.Add(RequirementToken(ModifierKind.Meta, meta));
            parts.Add(PrimaryKeyToken(primaryKey, ctrl, alt, shift, meta));
            return string.Join('+', parts);
        }

        private static bool SameModifierAsPrimary(Key primaryKey, ModifierKind kind)
        {
            return GetModifierKind(primaryKey) == kind;
        }

        private static string RequirementToken(ModifierKind kind, ModifierRequirement requirement)
        {
            return requirement switch
            {
                ModifierRequirement.AnySide => kind.ToString(),
                ModifierRequirement.LeftOnly => $"Left{kind}",
                ModifierRequirement.RightOnly => $"Right{kind}",
                _ => string.Empty,
            };
        }

        private static string PrimaryKeyToken(
            Key key,
            ModifierRequirement ctrl,
            ModifierRequirement alt,
            ModifierRequirement shift,
            ModifierRequirement meta)
        {
            return GetModifierKind(key) switch
            {
                ModifierKind.Ctrl => RequirementToken(ModifierKind.Ctrl, ctrl),
                ModifierKind.Alt => RequirementToken(ModifierKind.Alt, alt),
                ModifierKind.Shift => RequirementToken(ModifierKind.Shift, shift),
                ModifierKind.Meta => RequirementToken(ModifierKind.Meta, meta),
                _ => key.ToString(),
            };
        }

        private static Key ModifierKindToPrimaryKey(ModifierKind kind)
        {
            return kind switch
            {
                ModifierKind.Ctrl => Key.Ctrl,
                ModifierKind.Alt => Key.Alt,
                ModifierKind.Shift => Key.Shift,
                ModifierKind.Meta => Key.Meta,
                _ => Key.None,
            };
        }
    }
}

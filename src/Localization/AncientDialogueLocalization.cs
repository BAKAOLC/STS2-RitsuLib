using System.Globalization;
using MegaCrit.Sts2.Core.Entities.Ancients;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Content;

namespace STS2RitsuLib.Localization
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Loads ancient-event dialogue lines from localization tables and adds them to
    ///         <see cref="AncientDialogueSet" /> instances for modded characters.
    ///     </para>
    ///     <para xml:lang="zh-CN">从本地化表加载先古之民事件对话，并将其添加到模组角色的 <see cref="AncientDialogueSet" /> 实例中。</para>
    /// </summary>
    public static class AncientDialogueLocalization
    {
        private const string AncientLocTable = "ancients";
        private const string ArchitectKey = "THE_ARCHITECT";
        private const string ArchitectBaseKeyPrefix = ArchitectKey + ".talk.";
        private const string AttackKeySuffix = "-attack";
        private const string StartAttackKeySuffix = "-startattack";
        private const string EndAttackKeySuffix = "-endattack";
        private const string VisitIndexKeySuffix = "-visit";

        /// <summary>
        ///     <para xml:lang="en">
        ///         Builds the <c>{ancient}.talk.{character}.</c> localization-key prefix for an ancient event and
        ///         character entry ID.
        ///     </para>
        ///     <para xml:lang="zh-CN">为先古之民事件和角色条目 ID 构建 <c>{ancient}.talk.{character}.</c> 本地化键前缀。</para>
        /// </summary>
        /// <param name="ancientEntry">
        ///     <para xml:lang="en">Model entry ID of the ancient event.</para>
        ///     <para xml:lang="zh-CN">先古之民事件的模型条目 ID。</para>
        /// </param>
        /// <param name="characterEntry">
        ///     <para xml:lang="en">Model entry ID of the character, or a special group key such as <c>ANY</c>.</para>
        ///     <para xml:lang="zh-CN">角色的模型条目 ID，或诸如 <c>ANY</c> 的特殊分组键。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The formatted localization-key prefix ending with a dot.</para>
        ///     <para xml:lang="zh-CN">以句点结尾的格式化本地化键前缀。</para>
        /// </returns>
        public static string BaseLocKey(string ancientEntry, string characterEntry)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(ancientEntry);
            ArgumentException.ThrowIfNullOrWhiteSpace(characterEntry);
            return $"{ancientEntry}.talk.{characterEntry}.";
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Reads the contiguous, zero-based dialogue sequences for an ancient event and character from the
        ///         <c>ancients</c> localization table.
        ///     </para>
        ///     <para xml:lang="zh-CN">从 <c>ancients</c> 本地化表读取指定先古之民事件和角色从零开始、连续编号的对话序列。</para>
        /// </summary>
        /// <param name="ancientEntry">
        ///     <para xml:lang="en">Model entry ID of the ancient event.</para>
        ///     <para xml:lang="zh-CN">先古之民事件的模型条目 ID。</para>
        /// </param>
        /// <param name="character">
        ///     <para xml:lang="en">Character whose dialogue sequences will be read.</para>
        ///     <para xml:lang="zh-CN">要读取对话序列的角色。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         Ordered list of <see cref="AncientDialogue" /> sequences found for <paramref name="character" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">为 <paramref name="character" /> 查找到的有序 <see cref="AncientDialogue" /> 序列列表。</para>
        /// </returns>
        public static List<AncientDialogue> GetDialoguesForCharacter(string ancientEntry, CharacterModel character)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(ancientEntry);
            ArgumentNullException.ThrowIfNull(character);
            return GetDialoguesForKey(AncientLocTable, BaseLocKey(ancientEntry, character.Id.Entry));
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Reads dialogue sequences under <paramref name="baseKey" /> from <paramref name="locTable" />.
        ///         Sequence and line indices must each be contiguous and start at zero; scanning stops at the first missing index.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         从 <paramref name="locTable" /> 读取 <paramref name="baseKey" />
        ///         下的对话序列。序列索引和行索引均须从零开始且连续；遇到首个缺失索引时即停止扫描。
        ///     </para>
        /// </summary>
        /// <param name="locTable">
        ///     <para xml:lang="en">Name of the localization table to read from.</para>
        ///     <para xml:lang="zh-CN">要读取的本地化表名称。</para>
        /// </param>
        /// <param name="baseKey">
        ///     <para xml:lang="en">Localization-key prefix under which dialogue indices are scanned.</para>
        ///     <para xml:lang="zh-CN">用于扫描对话索引的本地化键前缀。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         Ordered list of <see cref="AncientDialogue" /> sequences populated with visit indices, sound paths,
        ///         and attacker flags.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         已填充访问索引、音效路径及攻击者标记的有序 <see cref="AncientDialogue" /> 序列列表。
        ///     </para>
        /// </returns>
        public static List<AncientDialogue> GetDialoguesForKey(string locTable, string baseKey)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(locTable);
            ArgumentException.ThrowIfNullOrWhiteSpace(baseKey);

            var dialogues = new List<AncientDialogue>();
            var isArchitect = baseKey.StartsWith(ArchitectBaseKeyPrefix, StringComparison.OrdinalIgnoreCase);

            var dialogueIndex = 0;
            var visitIndex = 0;

            while (DialogueExists(locTable, baseKey, dialogueIndex))
            {
                visitIndex = ResolveVisitIndex(locTable, baseKey, dialogueIndex, visitIndex, isArchitect);

                var sfxPaths = new List<string>();
                var lineKey = ExistingLine(locTable, baseKey, dialogueIndex, sfxPaths.Count);
                while (lineKey != null)
                {
                    sfxPaths.Add(GetSfxPath(locTable, lineKey));
                    lineKey = ExistingLine(locTable, baseKey, dialogueIndex, sfxPaths.Count);
                }

                var (startAttackers, endAttackers) =
                    ResolveArchitectAttackers(locTable, baseKey, dialogueIndex, isArchitect);

                dialogues.Add(new([.. sfxPaths])
                {
                    VisitIndex = visitIndex,
                    StartAttackers = startAttackers,
                    EndAttackers = endAttackers,
                });

                dialogueIndex++;
            }

            return dialogues;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Builds an <see cref="AncientDialogueSet" /> for a modded ancient event from the <c>ancients</c>
        ///         localization table. It reads the first <c>{id}.talk.firstVisitEver.*</c> sequence, all <c>{id}.talk.ANY.*</c>
        ///         sequences, and sequences for each base-game character.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         根据 <c>ancients</c> 本地化表为模组先古之民事件构建 <see cref="AncientDialogueSet" />。该方法读取首个
        ///         <c>{id}.talk.firstVisitEver.*</c> 序列、全部 <c>{id}.talk.ANY.*</c> 序列，以及每个原版角色的对话序列。
        ///     </para>
        /// </summary>
        /// <param name="ancientEntry">
        ///     <para xml:lang="en">Model entry ID of the modded ancient event.</para>
        ///     <para xml:lang="zh-CN">模组先古之民事件的模型条目 ID。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         An <see cref="AncientDialogueSet" /> populated with first-visit, base-game character, and agnostic
        ///         dialogues.
        ///     </para>
        ///     <para xml:lang="zh-CN">已填充首次访问、原版角色及通用对话的 <see cref="AncientDialogueSet" />。</para>
        /// </returns>
        /// <remarks>
        ///     <para xml:lang="en">
        ///         Characters registered in <see cref="ModContentRegistry" /> are intentionally omitted.
        ///         RitsuLib's <c>PopulateLocKeys</c> prefix adds their entries once through
        ///         <see cref="AppendCharacterDialogues" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         此处会有意跳过在 <see cref="ModContentRegistry" /> 中注册的角色；RitsuLib 的 <c>PopulateLocKeys</c> 前置补丁会通过
        ///         <see cref="AppendCharacterDialogues" /> 添加一次这些角色的条目。
        ///     </para>
        /// </remarks>
        public static AncientDialogueSet BuildDialogueSetForModAncient(string ancientEntry)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(ancientEntry);

            var modCharacterEntries = ModContentRegistry.GetModCharacters()
                .Select(static c => c.Id.Entry)
                .ToHashSet(StringComparer.Ordinal);

            var firstVisitSequences = GetDialoguesForKey(AncientLocTable, BaseLocKey(ancientEntry, "firstVisitEver"));
            var firstVisitEver = firstVisitSequences.Count > 0 ? firstVisitSequences[0] : null;

            var characterDialogues = new Dictionary<string, IReadOnlyList<AncientDialogue>>();
            foreach (var character in ModelDb.AllCharacters)
            {
                if (modCharacterEntries.Contains(character.Id.Entry))
                    continue;

                var forCharacter = GetDialoguesForKey(AncientLocTable, BaseLocKey(ancientEntry, character.Id.Entry));
                if (forCharacter.Count > 0)
                    characterDialogues[character.Id.Entry] = forCharacter;
            }

            var agnostic = GetDialoguesForKey(AncientLocTable, BaseLocKey(ancientEntry, "ANY"));

            return new()
            {
                FirstVisitEverDialogue = firstVisitEver,
                CharacterDialogues = characterDialogues,
                AgnosticDialogues = agnostic,
            };
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Fills missing dialogue indices for <paramref name="characters" /> in
        ///         <paramref name="dialogueSet" /> for <paramref name="ancientEntry" /> from localization.
        ///         Existing entries retain their indices and instances; only the localized suffix beyond the current
        ///         list count is appended. Repeated calls and repeated characters do not append the same indices again.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         使用本地化数据补齐 <paramref name="dialogueSet" /> 中 <paramref name="characters" /> 在
        ///         <paramref name="ancientEntry" /> 下缺失的对话索引。保留已有条目的索引和实例，仅追加超出当前列表长度的
        ///         本地化对话；重复调用或重复传入角色不会再次追加相同索引。
        ///     </para>
        /// </summary>
        /// <param name="dialogueSet">
        ///     <para xml:lang="en">Target <see cref="AncientDialogueSet" /> to append character dialogues into.</para>
        ///     <para xml:lang="zh-CN">要追加角色对话的目标 <see cref="AncientDialogueSet" />。</para>
        /// </param>
        /// <param name="ancientEntry">
        ///     <para xml:lang="en">Model entry ID of the ancient event.</para>
        ///     <para xml:lang="zh-CN">先古之民事件的模型条目 ID。</para>
        /// </param>
        /// <param name="characters">
        ///     <para xml:lang="en">Characters whose localized dialogue sequences should be appended; <see langword="null" /> elements are skipped.</para>
        ///     <para xml:lang="zh-CN">要追加本地化对话序列的角色集合；<see langword="null" /> 元素会被跳过。</para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">The number of <see cref="AncientDialogue" /> instances appended.</para>
        ///     <para xml:lang="zh-CN">追加的 <see cref="AncientDialogue" /> 实例数。</para>
        /// </returns>
        public static int AppendCharacterDialogues(
            AncientDialogueSet dialogueSet,
            string ancientEntry,
            IEnumerable<CharacterModel> characters)
        {
            ArgumentNullException.ThrowIfNull(dialogueSet);
            ArgumentException.ThrowIfNullOrWhiteSpace(ancientEntry);
            ArgumentNullException.ThrowIfNull(characters);

            var added = 0;

            foreach (var character in characters)
            {
                if (character == null)
                    continue;

                var newDialogues = GetDialoguesForCharacter(ancientEntry, character);
                if (newDialogues.Count == 0)
                    continue;

                var characterEntry = character.Id.Entry;
                var currentDialogues = dialogueSet.CharacterDialogues.GetValueOrDefault(characterEntry, []);
                if (currentDialogues.Count >= newDialogues.Count)
                    continue;

                dialogueSet.CharacterDialogues[characterEntry] =
                    [.. currentDialogues, .. newDialogues.Skip(currentDialogues.Count)];
                added += newDialogues.Count - currentDialogues.Count;
            }

            return added;
        }

        private static string GetSfxPath(string locTable, string dialogueLoc)
        {
            return LocString.GetIfExists(locTable, dialogueLoc + ".sfx")?.GetRawText() ?? string.Empty;
        }

        private static int ResolveVisitIndex(string locTable, string baseKey, int dialogueIndex, int currentVisitIndex,
            bool isArchitect)
        {
            if (isArchitect)
                currentVisitIndex = dialogueIndex;
            else
                currentVisitIndex = dialogueIndex switch
                {
                    0 => 0,
                    1 => 1,
                    2 => 4,
                    _ => currentVisitIndex + 3,
                };

            var visitLoc = LocString.GetIfExists(locTable, $"{baseKey}{dialogueIndex}{VisitIndexKeySuffix}");
            if (visitLoc == null)
                return currentVisitIndex;

            var rawVisitIndex = visitLoc.GetRawText();
            if (int.TryParse(rawVisitIndex, NumberStyles.Integer, CultureInfo.InvariantCulture,
                    out var parsedVisitIndex)
                && parsedVisitIndex >= 0)
                return parsedVisitIndex;

            AncientDialogueMissingWarnings.WarnOnce(
                $"invalid_visit:{locTable}:{visitLoc.LocEntryKey}:{rawVisitIndex}",
                $"[Ancient] Ignoring invalid visit index '{rawVisitIndex}' in " +
                $"'{locTable}:{visitLoc.LocEntryKey}'; expected a non-negative integer.");
            return currentVisitIndex;
        }

        private static (ArchitectAttackers StartAttackers, ArchitectAttackers EndAttackers) ResolveArchitectAttackers(
            string locTable,
            string baseKey,
            int dialogueIndex,
            bool isArchitect)
        {
            if (!isArchitect)
                return (ArchitectAttackers.None, ArchitectAttackers.None);

            var startAttackers = ArchitectAttackers.None;
            var endAttackers = ArchitectAttackers.Architect;

            TryOverrideAttackers(
                locTable,
                $"{baseKey}{dialogueIndex}{AttackKeySuffix}",
                ref endAttackers);
            TryOverrideAttackers(
                locTable,
                $"{baseKey}{dialogueIndex}{StartAttackKeySuffix}",
                ref startAttackers);
            TryOverrideAttackers(
                locTable,
                $"{baseKey}{dialogueIndex}{EndAttackKeySuffix}",
                ref endAttackers);

            return (startAttackers, endAttackers);
        }

        private static void TryOverrideAttackers(
            string locTable,
            string key,
            ref ArchitectAttackers attackers)
        {
            var locString = LocString.GetIfExists(locTable, key);
            if (locString == null)
                return;

            var rawAttackers = locString.GetRawText();
            if (Enum.TryParse(rawAttackers, true, out ArchitectAttackers parsed)
                && Enum.IsDefined(parsed))
            {
                attackers = parsed;
                return;
            }

            AncientDialogueMissingWarnings.WarnOnce(
                $"invalid_attackers:{locTable}:{key}:{rawAttackers}",
                $"[Ancient] Ignoring invalid Architect attackers value '{rawAttackers}' in '{locTable}:{key}'. " +
                $"Expected one of: {string.Join(", ", Enum.GetNames<ArchitectAttackers>())}.");
        }

        private static bool DialogueExists(string locTable, string baseKey, int index)
        {
            return LocString.Exists(locTable, $"{baseKey}{index}-0.ancient") ||
                   LocString.Exists(locTable, $"{baseKey}{index}-0r.ancient") ||
                   LocString.Exists(locTable, $"{baseKey}{index}-0.char") ||
                   LocString.Exists(locTable, $"{baseKey}{index}-0r.char");
        }

        private static string? ExistingLine(string locTable, string baseKey, int dialogueIndex, int lineIndex)
        {
            var locEntry = $"{baseKey}{dialogueIndex}-{lineIndex}r.ancient";
            if (LocString.Exists(locTable, locEntry)) return locEntry;

            locEntry = $"{baseKey}{dialogueIndex}-{lineIndex}r.char";
            if (LocString.Exists(locTable, locEntry)) return locEntry;

            locEntry = $"{baseKey}{dialogueIndex}-{lineIndex}.ancient";
            if (LocString.Exists(locTable, locEntry)) return locEntry;

            locEntry = $"{baseKey}{dialogueIndex}-{lineIndex}.char";
            return LocString.Exists(locTable, locEntry) ? locEntry : null;
        }
    }
}

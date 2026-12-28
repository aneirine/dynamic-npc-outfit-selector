using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using StardewValley.GameData.Characters;

namespace NpcOutfitSelector
{
    internal sealed record LocalAssetScan(Dictionary<string, List<CharacterAppearanceData>> Options, List<string> Warnings);

    internal sealed class LocalAssetFile
    {
        public string NpcName;
        public string RawCondition;
        public string RelativePath; // relative to this mod's own folder
    }

    // Scans this mod's own assets/Characters and assets/Portraits folders for player-dropped PNGs
    // named "{NpcName}_{Condition}.png", at any subfolder depth — for players with loose sprite
    // sheets but no Content Patcher pack of their own.
    internal static class LocalAssetScanner
    {
        private static List<LocalAssetFile> ScanFolder(
            string modFolderPath,
            string subfolder,
            IReadOnlyList<string> knownNpcNames,
            List<string> warnings)
        {
            string root = Path.Combine(modFolderPath, "assets", subfolder);
            var results = new List<LocalAssetFile>();
            if (!Directory.Exists(root))
            {
                return results;
            }

            // Longest name first, so e.g. "Mister Qi" isn't shadowed by a shorter accidental match.
            List<string> namesByLength = knownNpcNames.OrderByDescending(n => n.Length).ToList();
            var seenBasenames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string filePath in Directory.EnumerateFiles(root, "*.png", SearchOption.AllDirectories))
            {
                string basename = Path.GetFileNameWithoutExtension(filePath);

                if (!seenBasenames.Add(basename))
                {
                    warnings.Add(
                        $"Skipping duplicate local asset filename '{basename}.png' — a file with that "
                        + $"exact name was already found elsewhere under assets/{subfolder}/.");
                    continue;
                }

                string matchedNpc = null;
                string condition = null;
                foreach (string npcName in namesByLength)
                {
                    string normalizedNpc = npcName.Replace(" ", "");
                    if (basename.StartsWith(normalizedNpc + "_", StringComparison.OrdinalIgnoreCase))
                    {
                        matchedNpc = npcName;
                        condition = basename.Substring(normalizedNpc.Length + 1);
                        break;
                    }
                }

                if (matchedNpc is null)
                {
                    warnings.Add(
                        $"Skipping '{basename}.png' under assets/{subfolder}/ — its name doesn't start "
                        + "with a known NPC name followed by '_' (expected e.g. 'Haley_Spring.png').");
                    continue;
                }

                results.Add(new LocalAssetFile
                {
                    NpcName = matchedNpc,
                    RawCondition = condition,
                    RelativePath = Path.GetRelativePath(modFolderPath, filePath).Replace('\\', '/'),
                });
            }

            return results;
        }

        // Turns the scanned files into pickable appearance entries, pairing each sprite with the
        // portrait named for the same condition. Portraits are optional, so a missing one is null
        // rather than a skipped entry.
        public static LocalAssetScan Scan(string modFolderPath, IReadOnlyList<string> knownNpcNames)
        {
            var warnings = new List<string>();
            List<LocalAssetFile> spriteFiles = ScanFolder(modFolderPath, "Characters", knownNpcNames, warnings);
            List<LocalAssetFile> portraitFiles = ScanFolder(modFolderPath, "Portraits", knownNpcNames, warnings);

            var portraitAssetByKey = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (LocalAssetFile portraitFile in portraitFiles)
            {
                portraitAssetByKey[$"{portraitFile.NpcName}::{portraitFile.RawCondition}"] =
                    ToAssetName(portraitFile.RelativePath);
            }

            var result = new Dictionary<string, List<CharacterAppearanceData>>(StringComparer.OrdinalIgnoreCase);
            foreach (LocalAssetFile spriteFile in spriteFiles)
            {
                string category = AppearanceCategory.NormalizeLocalCondition(spriteFile.RawCondition);
                portraitAssetByKey.TryGetValue(
                    $"{spriteFile.NpcName}::{spriteFile.RawCondition}", out string portraitAsset);

                CharacterAppearanceData entry = AppearanceCategory.BuildLocalEntry(
                    id: $"{AppearanceConstants.LocalAssetIdPrefix}{spriteFile.NpcName}::{category}::{spriteFile.RawCondition}",
                    category: category,
                    sprite: ToAssetName(spriteFile.RelativePath),
                    portrait: portraitAsset);

                if (!result.TryGetValue(spriteFile.NpcName, out List<CharacterAppearanceData> list))
                {
                    list = new List<CharacterAppearanceData>();
                    result[spriteFile.NpcName] = list;
                }
                list.Add(entry);
            }

            return new LocalAssetScan(result, warnings);
        }

        // A saved pick of one of these files, by exact Id or else by NPC and file name. The Id
        // also embeds a guess at the condition, which 1.1.0 changed for season files with a
        // weather or place, so a 1.0.1 pick of such a file only matches the second way. The
        // file name alone is unique, since the scan skips duplicates.
        public static CharacterAppearanceData FindSaved(IEnumerable<CharacterAppearanceData> options, string savedId)
        {
            List<CharacterAppearanceData> list = options.ToList();
            CharacterAppearanceData exact = list.FirstOrDefault(a => a.Id == savedId);
            if (exact is not null || !TryParseId(savedId, out string npcName, out string rawCondition))
            {
                return exact;
            }

            return list.FirstOrDefault(a =>
                TryParseId(a.Id, out string optionNpc, out string optionRaw)
                && optionNpc.Equals(npcName, StringComparison.OrdinalIgnoreCase)
                && optionRaw.Equals(rawCondition, StringComparison.OrdinalIgnoreCase));
        }

        // "LocalAsset::{npc}::{category}::{rawCondition}"; the category may itself contain "::".
        private static bool TryParseId(string id, out string npcName, out string rawCondition)
        {
            npcName = rawCondition = null;
            if (id?.StartsWith(AppearanceConstants.LocalAssetIdPrefix, StringComparison.Ordinal) != true)
            {
                return false;
            }

            string[] parts = id.Split(AppearanceConstants.KeySeparator);
            if (parts.Length < 4)
            {
                return false;
            }

            npcName = parts[1];
            rawCondition = parts[^1];
            return true;
        }

        public static string ToAssetName(string relativePath) =>
            AppearanceConstants.LocalAssetPathPrefix + Path.ChangeExtension(relativePath, null);
    }
}

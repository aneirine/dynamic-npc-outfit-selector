using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using StardewValley.GameData.Characters;

namespace NpcOutfitSelector
{
    internal sealed record LocalAssetScan(Dictionary<string, List<CharacterAppearanceData>> Options, List<string> Warnings);

    internal sealed record LocalAssetFile(string NpcName, string RawCondition, string RelativePath);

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

            // Longest first: one NPC's name can start with another's.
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

                string npcName = namesByLength.FirstOrDefault(
                    name => basename.StartsWith(FileNameOf(name) + "_", StringComparison.OrdinalIgnoreCase));
                if (npcName is null)
                {
                    warnings.Add(
                        $"Skipping '{basename}.png' under assets/{subfolder}/ — its name doesn't start "
                        + "with a known NPC name followed by '_' (expected e.g. 'Haley_Spring.png').");
                    continue;
                }

                results.Add(new LocalAssetFile(
                    npcName,
                    basename.Substring(FileNameOf(npcName).Length + 1),
                    Path.GetRelativePath(modFolderPath, filePath).Replace('\\', '/')));
            }

            return results;
        }

        private static string FileNameOf(string npcName) => npcName.Replace(" ", "");

        public static LocalAssetScan Scan(string modFolderPath, IReadOnlyList<string> knownNpcNames)
        {
            var warnings = new List<string>();
            List<LocalAssetFile> sprites = ScanFolder(modFolderPath, "Characters", knownNpcNames, warnings);
            Dictionary<string, string> portraits = ScanFolder(modFolderPath, "Portraits", knownNpcNames, warnings)
                .ToDictionary(PairingKey, file => ToAssetName(file.RelativePath), StringComparer.OrdinalIgnoreCase);

            Dictionary<string, List<CharacterAppearanceData>> options = sprites
                .GroupBy(sprite => sprite.NpcName, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    npc => npc.Key,
                    npc => npc.Select(sprite => ToOutfit(sprite, portraits.GetValueOrDefault(PairingKey(sprite)))).ToList(),
                    StringComparer.OrdinalIgnoreCase);
            return new LocalAssetScan(options, warnings);
        }

        private static string PairingKey(LocalAssetFile file) => $"{file.NpcName}::{file.RawCondition}";

        private static CharacterAppearanceData ToOutfit(LocalAssetFile sprite, string portrait)
        {
            string category = AppearanceClassifier.CategoryFromFileName(sprite.RawCondition);
            return AppearanceEntryBuilder.BuildLocalEntry(
                id: new LocalAssetId(sprite.NpcName, category, sprite.RawCondition).ToString(),
                category: category,
                sprite: ToAssetName(sprite.RelativePath),
                portrait: portrait);
        }

        // A 1.0.1 pick can carry an older guess at the category, so the file name decides.
        public static CharacterAppearanceData FindSaved(IReadOnlyCollection<CharacterAppearanceData> options, string savedId)
        {
            CharacterAppearanceData exact = options.FirstOrDefault(option => option.Id == savedId);
            if (exact is not null || !LocalAssetId.TryParse(savedId, out LocalAssetId saved))
            {
                return exact;
            }
            return options.FirstOrDefault(option => LocalAssetId.TryParse(option.Id, out LocalAssetId id) && id.IsSameFile(saved));
        }

        private static string ToAssetName(string relativePath) =>
            AppearanceConstants.LocalAssetPathPrefix + Path.ChangeExtension(relativePath, null);
    }
}

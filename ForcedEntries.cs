using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley.GameData.Characters;

namespace NpcOutfitSelector
{
    internal static class ForcedEntries
    {
        public const string IdPrefix = "NpcOutfitSelector.Force.";

        public static List<string> Apply(
            IDictionary<string, CharacterData> data,
            ModConfig config,
            IReadOnlyDictionary<string, List<CharacterAppearanceData>> localAssetsByNpc,
            TodaysPicks today = null)
        {
            var notes = new List<string>();
            foreach (string npcName in config.SelectedOutfits.Keys)
            {
                if (!data.TryGetValue(npcName, out CharacterData charData))
                {
                    continue;
                }

                charData.Appearance ??= new List<CharacterAppearanceData>();
                var forced = new List<(string Category, CharacterAppearanceData Entry)>();

                CharacterAppearanceData Find(string id) => FindOutfit(npcName, charData, id, localAssetsByNpc);
                foreach ((string category, string outfitId) in config.GetEffectivePicks(npcName))
                {
                    CharacterAppearanceData outfit = Find(
                        today?.TryGetRandom(npcName, category, id => Find(id) is not null, out string random) == true ? random : outfitId);
                    if (outfit is null)
                    {
                        continue;
                    }

                    CharacterAppearanceData entry = AppearanceEntryBuilder.BuildForcedEntry(
                        id: $"{IdPrefix}{npcName}.{category}",
                        category: category,
                        sprite: outfit.Sprite,
                        portrait: outfit.Portrait);
                    charData.Appearance.Insert(0, entry);
                    forced.Add((category, entry));
                }

                LeaveOutTies(npcName, charData.Appearance, forced, notes);
            }
            return notes;
        }

        private static CharacterAppearanceData FindOutfit(
            string npcName,
            CharacterData npc,
            string outfitId,
            IReadOnlyDictionary<string, List<CharacterAppearanceData>> localAssetsByNpc)
        {
            if (outfitId is null)
            {
                return null;
            }
            if (outfitId == AppearanceConstants.DefaultAppearanceId)
            {
                return BaseTextures.DefaultOutfit(npcName, npc);
            }
            return npc.Appearance.FirstOrDefault(entry => entry.Id == outfitId)
                ?? (localAssetsByNpc.TryGetValue(npcName, out List<CharacterAppearanceData> ownFiles)
                    ? LocalAssetScanner.FindSaved(ownFiles, outfitId)
                    : null);
        }

        // The game picks between equal entries at random each day.
        private static void LeaveOutTies(
            string npcName,
            List<CharacterAppearanceData> appearance,
            List<(string Category, CharacterAppearanceData Entry)> forced,
            List<string> notes)
        {
            IEnumerable<List<(string Category, CharacterAppearanceData Entry)>> ties = forced
                .GroupBy(pick => TieKey(pick.Entry))
                .Where(group => group.Count() > 1)
                .Select(group => group.OrderBy(pick => pick.Category, Comparer<string>.Create(CategoryKey.CompareForTie)).ToList());

            foreach (List<(string Category, CharacterAppearanceData Entry)> tie in ties)
            {
                string winner = tie[0].Category;
                foreach ((string category, CharacterAppearanceData entry) in tie.Skip(1))
                {
                    appearance.Remove(entry);
                    notes.Add($"{npcName}: \"{category}\" in config.json is not used because \"{winner}\" applies at exactly "
                        + "the same time (before 1.1.3 one of them was picked at random each day). Both are kept in the file; "
                        + "clear the one you don't want.");
                }
            }
        }

        // The game matches IS_EVENT ids exactly and everything else ignoring case.
        private static string TieKey(CharacterAppearanceData entry)
        {
            string condition = entry.Condition is null
                ? ""
                : string.Join(", ", entry.Condition.Split(", ").Select(query =>
                    query.StartsWith("IS_EVENT ", StringComparison.Ordinal) ? query : query.ToUpperInvariant()));
            return string.Join("|", entry.Precedence, condition, entry.Season, entry.Indoors, entry.Outdoors, entry.IsIslandAttire, entry.Weight);
        }
    }
}

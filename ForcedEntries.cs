using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley.GameData.Characters;

namespace NpcOutfitSelector
{
    // Turns the saved picks into the appearance entries injected into Data/Characters. Separate
    // from the asset event so the result can be checked without the game's content pipeline.
    internal static class ForcedEntries
    {
        // Marks entries this injects to force a choice; filtered out of the grid so a forced entry
        // doesn't show up as a duplicate of its source.
        public const string IdPrefix = "NpcOutfitSelector.Force.";

        // Returns a note for every pick left out because another one applies at exactly the same
        // time (see LeaveOutTies).
        public static List<string> Apply(
            IDictionary<string, CharacterData> data,
            ModConfig config,
            IReadOnlyDictionary<string, List<CharacterAppearanceData>> localAssetsByNpc)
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

                foreach ((string category, string outfitId) in config.GetEffectivePicks(npcName))
                {
                    if (outfitId is null)
                    {
                        continue;
                    }

                    string sprite;
                    string portrait;
                    if (outfitId == AppearanceConstants.DefaultAppearanceId)
                    {
                        sprite = BaseTextures.Sprite(npcName, charData);
                        portrait = BaseTextures.Portrait(npcName, charData);
                    }
                    else
                    {
                        CharacterAppearanceData match = charData.Appearance.FirstOrDefault(a => a.Id == outfitId);
                        if (match is null && localAssetsByNpc.TryGetValue(npcName, out List<CharacterAppearanceData> localOptions))
                        {
                            match = LocalAssetScanner.FindSaved(localOptions, outfitId);
                        }
                        if (match is null)
                        {
                            continue;
                        }
                        sprite = match.Sprite;
                        portrait = match.Portrait;
                    }

                    CharacterAppearanceData entry = AppearanceCategory.BuildForcedEntry(
                        id: $"{IdPrefix}{npcName}.{category}",
                        category: category,
                        sprite: sprite,
                        portrait: portrait);
                    charData.Appearance.Insert(0, entry);
                    forced.Add((category, entry));
                }

                LeaveOutTies(npcName, charData.Appearance, forced, notes);
            }
            return notes;
        }

        // Two forced entries with the same Precedence and the same conditions are a coin flip in
        // game (ChooseAppearance picks among them by day-seeded random). Only the first in
        // CompareForTie order stays. Entries that differ in anything the game checks are left
        // alone, so a config without such a tie gets exactly what 1.1.2 gave it.
        private static void LeaveOutTies(
            string npcName,
            List<CharacterAppearanceData> appearance,
            List<(string Category, CharacterAppearanceData Entry)> forced,
            List<string> notes)
        {
            IEnumerable<List<(string Category, CharacterAppearanceData Entry)>> ties = forced
                .GroupBy(pick => TieKey(pick.Entry))
                .Where(group => group.Count() > 1)
                .Select(group => group.OrderBy(pick => pick.Category, Comparer<string>.Create(AppearanceCategory.CompareForTie)).ToList());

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

        // What decides whether the game considers an entry. Conditions compare ignoring case, as
        // SEASON, WEATHER and LOCATION_NAME do in game; an IS_EVENT id is matched exactly there.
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

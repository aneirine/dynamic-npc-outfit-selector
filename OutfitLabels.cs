using System;
using System.Collections.Generic;

namespace NpcOutfitSelector
{
    internal static class OutfitLabels
    {
        // "Author.Pack.HaleyIceFestival" -> "Ice Festival".
        public static string Short(string outfitId, string npcName)
        {
            if (string.IsNullOrWhiteSpace(outfitId))
            {
                return "(no id)";
            }
            if (LocalAssetId.TryParse(outfitId, out LocalAssetId localId))
            {
                return Spaced(localId.RawCondition);
            }

            string last = outfitId.TrimEnd('.', '/', '\\', '_', ' ');
            last = last.Substring(last.LastIndexOfAny(new[] { '.', '/', '\\' }) + 1);
            string withoutName = last.StartsWith(npcName, StringComparison.OrdinalIgnoreCase)
                ? last.Substring(npcName.Length).Trim('_', '-', ' ')
                : last;
            string label = Spaced(withoutName.Length > 0 ? withoutName : last);
            return label.Length > 0 ? label : outfitId;
        }

        // "Spring::Weather_Raining::Where_Beach" -> "Spring, raining, at Beach".
        public static string Condition(string categoryKey)
        {
            (string baseCategory, string weather, string where) = CategoryKey.Decompose(categoryKey);
            string day = string.IsNullOrWhiteSpace(baseCategory) ? "Any day" : baseCategory;
            return weather is null && where is null ? day : $"{day}, {Narrowing(categoryKey)}";
        }

        // "Spring::Weather_Raining::Where_Beach" -> "raining, at Beach".
        public static string Narrowing(string categoryKey)
        {
            (_, string weather, string where) = CategoryKey.Decompose(categoryKey);
            var parts = new List<string>();
            if (weather is not null)
            {
                parts.Add(DropdownChoices.Label(weather).ToLowerInvariant());
            }
            if (AppearanceConstants.IndoorValue.Equals(where, StringComparison.OrdinalIgnoreCase))
            {
                parts.Add("indoors");
            }
            else if (AppearanceConstants.OutdoorValue.Equals(where, StringComparison.OrdinalIgnoreCase))
            {
                parts.Add("outdoors");
            }
            else if (where is not null)
            {
                parts.Add("at " + DropdownChoices.Label(where));
            }
            return string.Join(", ", parts);
        }

        // Packs start their ids with their own mod id; null when no installed mod matches.
        public static string ModOf(string outfitId, IEnumerable<(string Id, string Name)> mods)
        {
            (string Id, string Name) best = default;
            foreach ((string Id, string Name) mod in mods)
            {
                bool isPrefix = outfitId.Length > mod.Id.Length
                    && outfitId.StartsWith(mod.Id, StringComparison.OrdinalIgnoreCase)
                    && !char.IsLetterOrDigit(outfitId[mod.Id.Length]);
                if (isPrefix && mod.Id.Length > (best.Id?.Length ?? 0))
                {
                    best = mod;
                }
            }
            return best.Name;
        }

        // A season tile's line: the season's own pick, then what is picked for only a part of it.
        public static string SeasonStatus(SeasonPick pick, Func<string, bool> fits)
        {
            if (pick.IsRandom && pick.Outfits.Count > 0)
            {
                return $"Random from {pick.Outfits.Count}";
            }
            string whole = pick.SavedId is null ? "Not set" : pick.Outfit is null ? "Missing" : "Picked";
            if (pick.NarrowerPicks.Count == 0 || (pick.SavedId is not null && pick.Outfit is null))
            {
                return whole;
            }
            string start = pick.SavedId is null ? "Only " : "+ ";
            string named = start + pick.NarrowerPicks[0];
            return pick.NarrowerPicks.Count == 1 && fits(named)
                ? named
                : $"{start}{pick.NarrowerPicks.Count} {(pick.NarrowerPicks.Count == 1 ? "condition" : "conditions")}";
        }

        public static string Fit(string text, float maxWidth, Func<string, float> measure)
        {
            if (measure(text) <= maxWidth)
            {
                return text;
            }
            for (int length = text.Length - 1; length > 0; length--)
            {
                string shortened = text.Substring(0, length).TrimEnd() + "...";
                if (measure(shortened) <= maxWidth)
                {
                    return shortened;
                }
            }
            return "";
        }

        private static string Spaced(string text) => DropdownChoices.Label(text.Replace('_', ' ')).Trim();
    }
}

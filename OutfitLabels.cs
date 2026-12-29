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
            var parts = new List<string> { string.IsNullOrWhiteSpace(baseCategory) ? "Any day" : baseCategory };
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

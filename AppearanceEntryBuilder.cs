using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley.GameData.Characters;

namespace NpcOutfitSelector
{
    internal static class AppearanceEntryBuilder
    {
        public static CharacterAppearanceData BuildForcedEntry(string id, string category, string sprite, string portrait)
        {
            CharacterAppearanceData entry = BuildLocalEntry(id, category, sprite, portrait);
            entry.Precedence = AppearanceConstants.ForcedPrecedenceBase - CategoryKey.ScoreFor(category);
            entry.IsIslandAttire = CategoryKey.IsIslandCategory(CategoryKey.Decompose(category).Base);
            return entry;
        }

        public static CharacterAppearanceData BuildLocalEntry(string id, string category, string sprite, string portrait)
        {
            string where = CategoryKey.Decompose(category).Where;
            return new CharacterAppearanceData
            {
                Id = id,
                Sprite = sprite,
                Portrait = portrait,
                Condition = BuildCondition(category),
                Indoors = !AppearanceConstants.OutdoorValue.Equals(where, StringComparison.OrdinalIgnoreCase),
                Outdoors = !AppearanceConstants.IndoorValue.Equals(where, StringComparison.OrdinalIgnoreCase),
            };
        }

        private static string BuildCondition(string category)
        {
            (string baseCategory, string weather, string where) = CategoryKey.Decompose(category);
            var queries = new List<string>();

            if (CategoryKey.IsSeason(baseCategory))
            {
                queries.Add($"SEASON {baseCategory}");
            }
            else if (CategoryKey.EventIdFor(baseCategory) is string eventId)
            {
                queries.Add($"IS_EVENT {eventId}");
            }

            // Target is the NPC's location; Here would be the player's.
            if (weather is not null)
            {
                string constant = AppearanceConstants.WeatherConstantsByKey.TryGetValue(weather, out string known) ? known : weather;
                queries.Add($"WEATHER Target {QuoteIfSpaced(constant)}");
            }
            if (CategoryKey.IsExactPlace(where))
            {
                queries.Add($"LOCATION_NAME Target {QuoteIfSpaced(where)}");
            }

            return queries.Count > 0 ? string.Join(", ", queries) : null;
        }

        private static string QuoteIfSpaced(string value) => value.Any(char.IsWhiteSpace) ? $"\"{value}\"" : value;
    }
}

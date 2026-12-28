using System;
using System.Collections.Generic;
using System.Linq;

namespace NpcOutfitSelector
{
    internal sealed record NpcSurroundings(string Weather, bool IsOutdoors, string Place);

    internal static class DropdownDefaults
    {
        // Opens on the pick the NPC is wearing now, so the page doesn't look unset while a narrower pick applies.
        public static (string Weather, string Where) NarrowestActivePick(
            IReadOnlyDictionary<string, string> picks, string baseCategory, NpcSurroundings now)
        {
            (string _, string weather, string where) = picks
                .Where(pick => pick.Value is not null)
                .Select(pick => pick.Key)
                .Where(key => Applies(CategoryKey.Decompose(key), baseCategory, now))
                .OrderByDescending(CategoryKey.ScoreFor)
                .Select(CategoryKey.Decompose)
                .FirstOrDefault();

            return (
                CategoryKey.CanonicalWeatherSpelling(weather) ?? AppearanceConstants.AnyOption,
                CategoryKey.CanonicalWhereSpelling(where) ?? AppearanceConstants.AnyOption);
        }

        private static bool Applies((string Base, string Weather, string Where) key, string baseCategory, NpcSurroundings now)
        {
            string insideOrOut = now.IsOutdoors ? AppearanceConstants.OutdoorValue : AppearanceConstants.IndoorValue;
            return key.Base.Equals(baseCategory, StringComparison.OrdinalIgnoreCase)
                && (key.Weather is null || key.Weather.Equals(CategoryKey.WeatherKeyForConstant(now.Weather), StringComparison.OrdinalIgnoreCase))
                && (key.Where is null
                    || key.Where.Equals(insideOrOut, StringComparison.OrdinalIgnoreCase)
                    || key.Where.Equals(now.Place, StringComparison.OrdinalIgnoreCase));
        }
    }
}

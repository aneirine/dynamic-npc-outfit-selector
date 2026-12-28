using System;
using System.Collections.Generic;
using System.Linq;

namespace NpcOutfitSelector
{
    internal sealed record NpcSurroundings(string Weather, bool IsOutdoors, string Place);

    internal static class DropdownDefaults
    {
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
                IsSame(where, now.Place) ? now.Place : CategoryKey.CanonicalWhereSpelling(where) ?? AppearanceConstants.AnyOption);
        }

        private static bool Applies((string Base, string Weather, string Where) key, string baseCategory, NpcSurroundings now)
        {
            string insideOrOut = now.IsOutdoors ? AppearanceConstants.OutdoorValue : AppearanceConstants.IndoorValue;
            return IsSame(key.Base, baseCategory)
                && (key.Weather is null || IsSame(key.Weather, CategoryKey.WeatherKeyForConstant(now.Weather)))
                && (key.Where is null || IsSame(key.Where, insideOrOut) || IsSame(key.Where, now.Place));
        }

        private static bool IsSame(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}

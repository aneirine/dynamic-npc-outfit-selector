using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace NpcOutfitSelector
{
    internal static class DropdownChoices
    {
        private static readonly Regex CamelCaseBoundary = new("(?<=[a-z])(?=[A-Z])", RegexOptions.Compiled);

        public static readonly string[] Weather =
            AppearanceConstants.WeatherConstantsByKey.Keys.Prepend(AppearanceConstants.AnyOption).ToArray();

        public static string[] Where(IEnumerable<string> placesInSave)
        {
            var places = new SortedSet<string>(AppearanceConstants.KnownPlaces, StringComparer.OrdinalIgnoreCase);
            places.UnionWith(placesInSave);
            return new[] { AppearanceConstants.AnyOption, AppearanceConstants.IndoorValue, AppearanceConstants.OutdoorValue }
                .Concat(places)
                .ToArray();
        }

        public static string Label(string choice) => choice is null ? null : CamelCaseBoundary.Replace(choice, " ");
    }
}

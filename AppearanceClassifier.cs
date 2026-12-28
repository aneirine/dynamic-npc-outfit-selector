using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using StardewValley.GameData.Characters;

namespace NpcOutfitSelector
{
    internal static class AppearanceClassifier
    {
        private static readonly Regex EventIdPattern = new(@"IS_EVENT\s+(\S+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex SeasonPattern = new(
            $@"\bSEASON\s+({string.Join("|", AppearanceConstants.Seasons)})\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex WeatherPattern = new(
            @"\bWEATHER\s+\S+\s+([A-Za-z]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex PlacePattern = new(
            @"\bLOCATION_NAME\s+\S+\s+([A-Za-z0-9_]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static string Classify(CharacterAppearanceData entry)
        {
            if (entry.Id == AppearanceConstants.DefaultAppearanceId)
            {
                return AppearanceConstants.DefaultAppearanceId;
            }
            if (entry.IsIslandAttire || HasBeachSuffix(entry.Sprite) || HasBeachSuffix(entry.Portrait))
            {
                return AppearanceConstants.IslandCategory;
            }
            return CategoryKey.Compose(ClassifyBase(entry), ClassifyWeather(entry), ClassifyWhere(entry));
        }

        public static string[] CollectBaseCategories(IEnumerable<CharacterAppearanceData> entries)
        {
            var found = new HashSet<string>(AppearanceConstants.Seasons, StringComparer.OrdinalIgnoreCase)
            {
                AppearanceConstants.IslandCategory,
            };
            found.UnionWith(AppearanceConstants.FestivalNamesByEventId.Values);
            found.UnionWith(entries
                .Select(Classify)
                .Where(category => category != AppearanceConstants.DefaultAppearanceId)
                .Select(category => CategoryKey.CanonicalBase(CategoryKey.Decompose(category).Base)));

            return found.OrderBy(MenuRank).ThenBy(category => category, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        // The result becomes part of a custom PNG's saved Id: changing any guess here, wrong ones
        // included, orphans players' picks.
        public static string CategoryFromFileName(string rawCondition)
        {
            string token = rawCondition.Trim();

            string season = AppearanceConstants.Seasons.FirstOrDefault(name => token.StartsWith(name, StringComparison.OrdinalIgnoreCase));
            if (season is not null)
            {
                return CategoryFromSeasonFile(season, token.Substring(season.Length).Split('_', StringSplitOptions.RemoveEmptyEntries));
            }
            if (token.StartsWith(AppearanceConstants.LegacyIslandCategory, StringComparison.OrdinalIgnoreCase))
            {
                return AppearanceConstants.LegacyIslandCategory;
            }

            string letters = LettersOf(token);
            return AppearanceConstants.FestivalNamesByEventId.Values.FirstOrDefault(festival =>
                LettersOf(festival).Contains(letters, StringComparison.OrdinalIgnoreCase)
                || letters.Contains(LettersOf(festival), StringComparison.OrdinalIgnoreCase))
                ?? token;
        }

        private static string CategoryFromSeasonFile(string season, string[] words)
        {
            bool HasWord(string value) => words.Any(word => word.Equals(value, StringComparison.OrdinalIgnoreCase));
            bool HasWordStarting(string value) => words.Any(word => word.StartsWith(value, StringComparison.OrdinalIgnoreCase));

            string where = AppearanceConstants.KnownPlaces.FirstOrDefault(HasWord);
            if (where is null && HasWordStarting(AppearanceConstants.IndoorValue))
            {
                where = AppearanceConstants.IndoorValue;
            }
            else if (where is null && HasWordStarting(AppearanceConstants.OutdoorValue))
            {
                where = AppearanceConstants.OutdoorValue;
            }
            return CategoryKey.Compose(season, AppearanceConstants.WeatherConstantsByKey.Keys.FirstOrDefault(HasWord), where);
        }

        private static string ClassifyBase(CharacterAppearanceData entry)
        {
            if (entry.Season.HasValue)
            {
                return entry.Season.Value.ToString();
            }

            // Events first: an id like "festival_spring13" also contains a season.
            string condition = entry.Condition ?? string.Empty;
            if (FirstGroup(EventIdPattern, condition) is string eventId)
            {
                return AppearanceConstants.FestivalNamesByEventId.TryGetValue(eventId, out string festival)
                    ? festival
                    : AppearanceConstants.CustomEventLabelPrefix + eventId;
            }
            if (FirstGroup(SeasonPattern, condition) is string season)
            {
                return AppearanceConstants.Seasons.First(name => name.Equals(season, StringComparison.OrdinalIgnoreCase));
            }
            return LocalAssetId.TryParse(entry.Id, out LocalAssetId localId)
                ? CategoryKey.CanonicalBase(localId.Category)
                : AppearanceConstants.OtherCategory;
        }

        private static string ClassifyWeather(CharacterAppearanceData entry)
        {
            string constant = FirstGroup(WeatherPattern, entry.Condition);
            return CategoryKey.WeatherKeyForConstant(constant) ?? constant;
        }

        private static string ClassifyWhere(CharacterAppearanceData entry)
        {
            if (FirstGroup(PlacePattern, entry.Condition) is string place)
            {
                return place;
            }
            if (entry.Indoors == entry.Outdoors)
            {
                return null;
            }
            return entry.Outdoors ? AppearanceConstants.OutdoorValue : AppearanceConstants.IndoorValue;
        }

        private static string FirstGroup(Regex pattern, string condition)
        {
            Match match = pattern.Match(condition ?? string.Empty);
            return match.Success ? match.Groups[1].Value.Trim(',', '"', '\'', ' ') : null;
        }

        private static bool HasBeachSuffix(string assetPath) =>
            assetPath?.EndsWith("_Beach", StringComparison.OrdinalIgnoreCase) == true;

        private static string LettersOf(string text) => new(text.Where(char.IsLetter).ToArray());

        private static int MenuRank(string category)
        {
            int season = Array.IndexOf(AppearanceConstants.Seasons, category);
            if (season >= 0)
            {
                return season;
            }
            return category == AppearanceConstants.IslandCategory ? AppearanceConstants.Seasons.Length : AppearanceConstants.Seasons.Length + 1;
        }
    }
}

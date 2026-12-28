using System;
using System.Collections.Generic;
using System.Linq;

namespace NpcOutfitSelector
{
    // Key format: Base[::Weather_x][::Where_x]. Keys live in players' config.json forever.
    internal static class CategoryKey
    {
        public static string Compose(string baseCategory, string weather, string where)
        {
            var segments = new List<string>();
            if (!IsAny(baseCategory))
            {
                segments.Add(baseCategory);
            }
            if (!IsAny(weather))
            {
                segments.Add(AppearanceConstants.WeatherPrefix + weather);
            }
            if (!IsAny(where))
            {
                segments.Add(AppearanceConstants.WherePrefix + where);
            }
            return string.Join(AppearanceConstants.KeySeparator, segments);
        }

        public static (string Base, string Weather, string Where) Decompose(string category)
        {
            string[] parts = (category ?? string.Empty).Split(AppearanceConstants.KeySeparator);
            string baseCategory = string.Empty;
            string weather = null;
            string where = null;

            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].StartsWith(AppearanceConstants.WeatherPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    weather = parts[i].Substring(AppearanceConstants.WeatherPrefix.Length);
                }
                else if (parts[i].StartsWith(AppearanceConstants.WherePrefix, StringComparison.OrdinalIgnoreCase))
                {
                    where = parts[i].Substring(AppearanceConstants.WherePrefix.Length);
                }
                else if (i == 0)
                {
                    baseCategory = parts[i];
                }
            }

            return (baseCategory, weather, where);
        }

        // Must keep reading every key exactly as 1.1.0 and 1.1.1 did, quirks included.
        public static string EffectiveKey(string key)
        {
            (string baseCategory, string weather, string where) = Decompose(key);
            return Compose(CanonicalBase(baseCategory), weather, where);
        }

        public static string RenameLegacyBase(string key)
        {
            int end = key.IndexOf(AppearanceConstants.KeySeparator, StringComparison.Ordinal);
            string first = end < 0 ? key : key.Substring(0, end);
            return first.Equals(AppearanceConstants.LegacyIslandCategory, StringComparison.OrdinalIgnoreCase)
                ? AppearanceConstants.IslandCategory + key.Substring(first.Length)
                : key;
        }

        public static string CanonicalBase(string baseCategory) =>
            IsIslandCategory(baseCategory) ? AppearanceConstants.IslandCategory : baseCategory;

        public static bool IsIslandCategory(string baseCategory) =>
            AppearanceConstants.IslandCategory.Equals(baseCategory, StringComparison.OrdinalIgnoreCase)
            || AppearanceConstants.LegacyIslandCategory.Equals(baseCategory, StringComparison.OrdinalIgnoreCase);

        public static bool IsSeason(string baseCategory) =>
            AppearanceConstants.Seasons.Contains(baseCategory, StringComparer.OrdinalIgnoreCase);

        public static bool IsExactPlace(string where) =>
            where is not null
            && !AppearanceConstants.IndoorValue.Equals(where, StringComparison.OrdinalIgnoreCase)
            && !AppearanceConstants.OutdoorValue.Equals(where, StringComparison.OrdinalIgnoreCase);

        public static string EventIdFor(string baseCategory)
        {
            if (AppearanceConstants.FestivalEventIdsByName.TryGetValue(baseCategory, out string festivalId))
            {
                return festivalId;
            }
            return baseCategory.StartsWith(AppearanceConstants.CustomEventLabelPrefix, StringComparison.Ordinal)
                ? baseCategory.Substring(AppearanceConstants.CustomEventLabelPrefix.Length)
                : null;
        }

        public static string WeatherKeyForConstant(string weatherConstant) =>
            AppearanceConstants.WeatherKeysByConstant.TryGetValue(weatherConstant ?? string.Empty, out string key) ? key : null;

        public static int ScoreFor(string category)
        {
            (string baseCategory, string weather, string where) = Decompose(category);

            int score = BaseScore(baseCategory);
            if (weather is not null)
            {
                score += AppearanceConstants.WeatherScore;
            }
            if (where is not null)
            {
                score += IsExactPlace(where) ? AppearanceConstants.ExactPlaceScore : AppearanceConstants.CoarseWhereScore;
            }
            return score;
        }

        // The game compares these conditions ignoring case, except IS_EVENT ids, which it matches exactly.
        public static bool IsSameSlot(string effectiveA, string effectiveB)
        {
            if (effectiveA == effectiveB)
            {
                return true;
            }
            if (!string.Equals(effectiveA, effectiveB, StringComparison.OrdinalIgnoreCase) || ScoreFor(effectiveA) != ScoreFor(effectiveB))
            {
                return false;
            }

            string baseA = Decompose(effectiveA).Base;
            return !baseA.StartsWith(AppearanceConstants.CustomEventLabelPrefix, StringComparison.Ordinal)
                || baseA == Decompose(effectiveB).Base;
        }

        // Decides which outfit players see when two picks tie: changing this order changes their outfits.
        public static int CompareForTie(string effectiveA, string effectiveB)
        {
            int result = IsOther(effectiveA).CompareTo(IsOther(effectiveB));
            if (result == 0)
            {
                result = (CanonicalSpelling(effectiveB) == effectiveB).CompareTo(CanonicalSpelling(effectiveA) == effectiveA);
            }
            if (result == 0)
            {
                result = string.Compare(effectiveA, effectiveB, StringComparison.OrdinalIgnoreCase);
            }
            return result != 0 ? result : string.CompareOrdinal(effectiveA, effectiveB);
        }

        public static string CanonicalWeatherSpelling(string weather) =>
            KnownSpelling(weather, AppearanceConstants.WeatherConstantsByKey.Keys);

        public static string CanonicalWhereSpelling(string where) =>
            KnownSpelling(where, AppearanceConstants.KnownPlaces.Prepend(AppearanceConstants.OutdoorValue).Prepend(AppearanceConstants.IndoorValue));

        private static string CanonicalSpelling(string effectiveKey)
        {
            (string baseCategory, string weather, string where) = Decompose(effectiveKey);
            return Compose(CanonicalBaseSpelling(baseCategory), CanonicalWeatherSpelling(weather), CanonicalWhereSpelling(where));
        }

        private static string CanonicalBaseSpelling(string baseCategory) =>
            KnownSpelling(
                CanonicalBase(baseCategory),
                AppearanceConstants.Seasons
                    .Append(AppearanceConstants.OtherCategory)
                    .Concat(AppearanceConstants.FestivalNamesByEventId.Values));

        private static string KnownSpelling(string value, IEnumerable<string> known) =>
            known.FirstOrDefault(name => name.Equals(value, StringComparison.OrdinalIgnoreCase)) ?? value;

        private static int BaseScore(string baseCategory)
        {
            if (string.IsNullOrWhiteSpace(baseCategory))
            {
                return AppearanceConstants.NoBaseScore;
            }
            if (EventIdFor(baseCategory) is not null)
            {
                return AppearanceConstants.FestivalBaseScore;
            }
            return IsSeason(baseCategory) || IsIslandCategory(baseCategory)
                ? AppearanceConstants.SeasonBaseScore
                : AppearanceConstants.CustomBaseScore;
        }

        private static bool IsOther(string key) =>
            AppearanceConstants.OtherCategory.Equals(Decompose(key).Base, StringComparison.OrdinalIgnoreCase);

        private static bool IsAny(string value) =>
            string.IsNullOrWhiteSpace(value) || value.Equals(AppearanceConstants.AnyOption, StringComparison.OrdinalIgnoreCase);
    }
}

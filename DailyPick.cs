using System;
using System.Collections.Generic;
using System.Linq;

namespace NpcOutfitSelector
{
    internal readonly record struct GameDay(ulong SaveId, int TotalDays)
    {
        public const int DaysPerSeason = 28;

        public int SeasonsPassed => this.TotalDays / DaysPerSeason;

        public string Season => AppearanceConstants.Seasons[this.SeasonsPassed % AppearanceConstants.Seasons.Length];
    }

    // Worked out from the day, never remembered: a reload, or another player with the same list, gets the same outfit.
    // The list is dealt like cards: everything once in a shuffled order, then a new shuffle.
    internal static class DailyPick
    {
        // outfitsOf: what can be worn in a season, by its name. No day repeats the one before, even across seasons.
        public static string ForSeason(string seed, GameDay day, Func<string, IEnumerable<string>> outfitsOf)
        {
            List<string>[] bySeason = AppearanceConstants.Seasons.Select(season => InOrder(outfitsOf(season))).ToArray();
            string yesterday = null;
            for (int season = 0; season < day.SeasonsPassed; season++)
            {
                yesterday = Deal(bySeason[season % bySeason.Length], $"{seed}|{season}", GameDay.DaysPerSeason - 1, yesterday);
            }
            return Deal(
                bySeason[day.SeasonsPassed % bySeason.Length], $"{seed}|{day.SeasonsPassed}", day.TotalDays % GameDay.DaysPerSeason, yesterday);
        }

        public static string ForAnyDay(string seed, GameDay day, IEnumerable<string> outfits) =>
            Deal(InOrder(outfits), seed, day.TotalDays, before: null);

        // Ticking the same outfits in another order must not change anything.
        private static List<string> InOrder(IEnumerable<string> outfits) =>
            outfits.Distinct().OrderBy(id => id, StringComparer.Ordinal).ToList();

        private static string Deal(List<string> outfits, string seed, int index, string before)
        {
            int count = outfits.Count;
            if (count < 2)
            {
                return outfits.FirstOrDefault();
            }
            if (count == 2)
            {
                int first = (int)(Hash(seed) % 2);
                if (outfits[first] == before)
                {
                    first = 1 - first;
                }
                return outfits[(first + index) % 2];
            }

            // Swapping the first two never moves the last one, so a round depends only on the round before it.
            int round = index / count;
            List<string> dealt = Shuffle(outfits, $"{seed}|{round}");
            string previous = round == 0 ? before : Shuffle(outfits, $"{seed}|{round - 1}")[count - 1];
            if (dealt[0] == previous)
            {
                (dealt[0], dealt[1]) = (dealt[1], dealt[0]);
            }
            return dealt[index % count];
        }

        private static List<string> Shuffle(List<string> outfits, string seed)
        {
            var shuffled = new List<string>(outfits);
            for (int i = shuffled.Count - 1; i > 0; i--)
            {
                int other = (int)(Hash($"{seed}|{i}") % (ulong)(i + 1));
                (shuffled[i], shuffled[other]) = (shuffled[other], shuffled[i]);
            }
            return shuffled;
        }

        // FNV-1a and a final mix, because string.GetHashCode differs on every start.
        private static ulong Hash(string text)
        {
            unchecked
            {
                ulong hash = 14695981039346656037;
                foreach (char c in text)
                {
                    hash = (hash ^ c) * 1099511628211;
                }
                hash = (hash ^ (hash >> 30)) * 0xbf58476d1ce4e5b9;
                hash = (hash ^ (hash >> 27)) * 0x94d049bb133111eb;
                return hash ^ (hash >> 31);
            }
        }
    }
}

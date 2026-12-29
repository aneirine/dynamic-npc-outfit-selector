using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;

namespace NpcOutfitSelector
{
    // Day is null while no save is loaded; the pick from config.json is used then.
    internal sealed record TodaysPicks(ModConfig Config, OutfitPools Pools, GameDay? Day)
    {
        public static TodaysPicks From(ConfigStore store) =>
            new(store.Config, store.Pools.Current, Context.IsWorldReady ? new GameDay(Game1.uniqueIDForThisGame, Game1.Date.TotalDays) : null);

        // False when the slot isn't random; the outfit is null when none in the list is installed.
        public bool TryGetRandom(string npcName, string category, Func<string, bool> isAvailable, out string outfitId)
        {
            outfitId = null;
            if (this.Day is not GameDay day || this.Pools.GetActive(npcName, category, this.Config) is not OutfitPool pool)
            {
                return false;
            }

            string seed = $"{day.SaveId}|{npcName}";
            outfitId = day.Season.Equals(category, StringComparison.OrdinalIgnoreCase)
                ? DailyPick.ForSeason(seed, day, season => this.WornIn(npcName, season).Where(isAvailable))
                : DailyPick.ForAnyDay($"{seed}|{CategoryKey.EffectiveKey(category).ToUpperInvariant()}", day, pool.Outfits.Where(isAvailable));
            return true;
        }

        // 0 when the slot isn't random.
        public int RandomCount(string npcName, string category, Func<string, bool> isAvailable) =>
            this.Pools.GetActive(npcName, category, this.Config)?.Outfits.Distinct().Count(isAvailable) ?? 0;

        private IEnumerable<string> WornIn(string npcName, string season)
        {
            if (this.Pools.GetActive(npcName, season, this.Config) is OutfitPool pool)
            {
                return pool.Outfits;
            }
            return this.Config.GetOverride(npcName, season) is string single ? new[] { single } : Array.Empty<string>();
        }
    }
}

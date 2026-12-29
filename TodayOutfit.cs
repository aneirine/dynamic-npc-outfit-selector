using System;

namespace NpcOutfitSelector
{
    internal sealed record TodayOutfit(string Name, string Reason)
    {
        // The game leaves the appearance id empty when the NPC's normal textures are used.
        public static TodayOutfit From(string appearanceId, NpcOutfits npc, TodaysPicks picks)
        {
            if (string.IsNullOrEmpty(appearanceId))
            {
                return new TodayOutfit("Default", "The character's normal look.");
            }

            string forcedPrefix = $"{ForcedEntries.IdPrefix}{npc.Name}.";
            if (!appearanceId.StartsWith(forcedPrefix, StringComparison.Ordinal))
            {
                return new TodayOutfit(OutfitLabels.Short(appearanceId, npc.Name), "Chosen by the game or an outfit mod.");
            }

            string category = appearanceId.Substring(forcedPrefix.Length);
            bool IsAvailable(string id) => LocalAssetScanner.FindSaved(npc.Outfits, id) is not null;
            if (!picks.TryGetRandom(npc.Name, category, IsAvailable, out string outfitId))
            {
                outfitId = picks.Config.GetOverride(npc.Name, category);
            }
            int count = picks.RandomCount(npc.Name, category, IsAvailable);
            string condition = OutfitLabels.Condition(category);
            return new TodayOutfit(
                outfitId is null ? "?" : OutfitLabels.Short(outfitId, npc.Name),
                count > 1 ? $"Random from your {count} for {condition}." : $"Your pick for {condition}.");
        }
    }
}

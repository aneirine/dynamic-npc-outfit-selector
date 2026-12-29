using System;

namespace NpcOutfitSelector
{
    internal sealed record TodayOutfit(string Name, string Reason)
    {
        // The game leaves the appearance id empty when the NPC's normal textures are used.
        public static TodayOutfit From(string appearanceId, NpcOutfits npc, ModConfig saved)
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
            string outfitId = saved.GetOverride(npc.Name, category);
            return new TodayOutfit(
                outfitId is null ? "?" : OutfitLabels.Short(outfitId, npc.Name),
                $"Your pick for {OutfitLabels.Condition(category)}.");
        }
    }
}

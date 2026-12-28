using StardewValley.GameData.Characters;

namespace NpcOutfitSelector
{
    internal static class BaseTextures
    {
        public static CharacterAppearanceData DefaultOutfit(string npcName, CharacterData npc)
        {
            string textureName = string.IsNullOrEmpty(npc.TextureName) ? npcName : npc.TextureName;
            return new CharacterAppearanceData
            {
                Id = AppearanceConstants.DefaultAppearanceId,
                Sprite = $"Characters/{textureName}",
                Portrait = $"Portraits/{textureName}",
            };
        }
    }
}

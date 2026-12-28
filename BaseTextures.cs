using StardewValley.GameData.Characters;

namespace NpcOutfitSelector
{
    internal static class BaseTextures
    {
        public static string Sprite(string npcName, CharacterData data) => $"Characters/{TextureName(npcName, data)}";

        public static string Portrait(string npcName, CharacterData data) => $"Portraits/{TextureName(npcName, data)}";

        private static string TextureName(string npcName, CharacterData data) =>
            string.IsNullOrEmpty(data.TextureName) ? npcName : data.TextureName;
    }
}

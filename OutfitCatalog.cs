using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley.GameData.Characters;

namespace NpcOutfitSelector
{
    internal sealed record NpcOutfits(string Name, CharacterData Data, List<CharacterAppearanceData> Outfits);

    internal sealed class OutfitCatalog
    {
        public const string AssetName = "Data/Characters";
        private const string UnrevealedNpcKey = "???";

        private readonly IGameContentHelper content;
        private readonly LocalAssetCatalog localAssets;

        public OutfitCatalog(IGameContentHelper content, LocalAssetCatalog localAssets)
        {
            this.content = content;
            this.localAssets = localAssets;
        }

        public void Refresh()
        {
            this.localAssets.RescanOnNextUse();
            this.content.InvalidateCache(AssetName);
        }

        public List<NpcOutfits> Load()
        {
            var characters = this.content.Load<Dictionary<string, CharacterData>>(AssetName);
            return Collect(characters, this.localAssets.OptionsFor(characters.Keys));
        }

        internal static List<NpcOutfits> Collect(
            IDictionary<string, CharacterData> characters, IReadOnlyDictionary<string, List<CharacterAppearanceData>> localOptions) =>
            characters
                .Where(npc => npc.Key != UnrevealedNpcKey)
                .OrderBy(npc => npc.Key, StringComparer.OrdinalIgnoreCase)
                .Select(npc => new NpcOutfits(npc.Key, npc.Value, OutfitsOf(npc.Key, npc.Value, localOptions)))
                .ToList();

        private static List<CharacterAppearanceData> OutfitsOf(
            string npcName, CharacterData data, IReadOnlyDictionary<string, List<CharacterAppearanceData>> localOptions)
        {
            var outfits = new List<CharacterAppearanceData>
            {
                new()
                {
                    Id = AppearanceConstants.DefaultAppearanceId,
                    Sprite = BaseTextures.Sprite(npcName, data),
                    Portrait = BaseTextures.Portrait(npcName, data),
                },
            };
            if (data.Appearance is not null)
            {
                outfits.AddRange(data.Appearance.Where(
                    entry => entry.Id?.StartsWith(ForcedEntries.IdPrefix, StringComparison.Ordinal) != true));
            }
            if (localOptions.TryGetValue(npcName, out List<CharacterAppearanceData> ownFiles))
            {
                outfits.AddRange(ownFiles);
            }
            return outfits;
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using StardewValley.GameData.Characters;

namespace NpcOutfitSelector.Tests
{
    internal static class OutfitCatalogTests
    {
        public static void Run()
        {
            var characters = new Dictionary<string, CharacterData>
            {
                ["???"] = new(),
                ["Mister Qi"] = new() { TextureName = "MrQi" },
                ["Haley"] = new()
                {
                    Appearance = new List<CharacterAppearanceData>
                    {
                        new() { Id = ForcedEntries.IdPrefix + "Haley.Spring" },
                        new() { Id = "pack.A" },
                        new() { Id = null },
                    },
                },
            };
            var ownFiles = new Dictionary<string, List<CharacterAppearanceData>>
            {
                ["Haley"] = new() { new() { Id = "LocalAsset::Haley::Spring::Spring" } },
            };
            List<NpcOutfits> npcs = OutfitCatalog.Collect(characters, ownFiles);

            Assert.Section("What the menu offers");
            Assert.Equal("every real NPC, by name", string.Join(", ", npcs.Select(npc => npc.Name)), "Haley, Mister Qi");
            Assert.Equal("Default, then packs, then own files, without this mod's forced entries",
                string.Join(", ", npcs[0].Outfits.Select(outfit => outfit.Id ?? "(null)")),
                "Default, pack.A, (null), LocalAsset::Haley::Spring::Spring");
            Assert.Equal("Default shows the NPC's real texture", npcs[1].Outfits[0].Sprite, "Characters/MrQi");

            Assert.Section("Console commands find an NPC as typed");
            Assert.Equal("a name with a space", ConsoleCommands.Find(npcs, "Mister Qi")?.Name, "Mister Qi");
            Assert.Equal("in any case", ConsoleCommands.Find(npcs, "haley")?.Name, "Haley");
            Assert.Equal("an unknown name", ConsoleCommands.Find(npcs, "Hal"), null);
        }
    }
}

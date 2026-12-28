using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley.GameData.Characters;

namespace NpcOutfitSelector
{
    internal sealed class ConsoleCommands
    {
        private readonly IMonitor monitor;
        private readonly OutfitCatalog catalog;
        private readonly ConfigStore configStore;

        public ConsoleCommands(IMonitor monitor, OutfitCatalog catalog, ConfigStore configStore)
        {
            this.monitor = monitor;
            this.catalog = catalog;
            this.configStore = configStore;
        }

        public void Register(ICommandHelper commands)
        {
            commands.Add(
                "outfit_dump",
                "Dumps the Appearance entries this mod currently reads from Data/Characters.\n\n"
                + "Usage: outfit_dump [npc name]\n"
                + "- outfit_dump           : lists every NPC with its appearance-entry count\n"
                + "- outfit_dump Marnie    : lists full detail (Id, Condition, Season, Sprite, Portrait) for that NPC",
                (_, args) => this.Dump(args));

            commands.Add(
                "outfit_categories",
                "Shows, for one NPC, what this mod resolves as the selected outfit for every "
                + "category (dropdown option): the saved override if any, otherwise the computed "
                + "natural pick. Usage: outfit_categories <npc name>",
                (_, args) => this.ShowCategories(args));
        }

        internal static NpcOutfits Find(IReadOnlyCollection<NpcOutfits> npcs, string name) =>
            npcs.FirstOrDefault(npc => npc.Name == name)
            ?? npcs.FirstOrDefault(npc => npc.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

        private void Dump(string[] args)
        {
            if (!this.TryLoad(out List<NpcOutfits> npcs))
            {
                return;
            }
            if (args.Length == 0)
            {
                foreach (NpcOutfits listed in npcs)
                {
                    this.Print($"{listed.Name}: {listed.Data.Appearance?.Count ?? 0} appearance entries");
                }
                this.Print($"Total: {npcs.Count} characters. Run 'outfit_dump <name>' for full detail on one.");
                return;
            }
            if (!this.TryFind(npcs, args, out NpcOutfits npc))
            {
                return;
            }

            List<CharacterAppearanceData> entries = npc.Data.Appearance ?? new List<CharacterAppearanceData>();
            this.Print($"{npc.Name}: {entries.Count} appearance entries");
            foreach (CharacterAppearanceData entry in entries)
            {
                this.Print(
                    $"  Id={entry.Id}\n"
                    + $"    Condition:  {entry.Condition}\n"
                    + $"    Season:     {entry.Season?.ToString() ?? "(none)"}\n"
                    + $"    Sprite:     {entry.Sprite}\n"
                    + $"    Portrait:   {entry.Portrait}\n"
                    + $"    Precedence: {entry.Precedence}");
            }
        }

        private void ShowCategories(string[] args)
        {
            if (args.Length == 0)
            {
                this.monitor.Log("Usage: outfit_categories <npc name>", LogLevel.Warn);
                return;
            }
            if (!this.TryLoad(out List<NpcOutfits> npcs) || !this.TryFind(npcs, args, out NpcOutfits npc))
            {
                return;
            }

            this.Print($"{npc.Name}: resolved outfit per category:");
            foreach (string category in AppearanceClassifier.CollectBaseCategories(npcs.SelectMany(other => other.Outfits)))
            {
                string natural = npc.Outfits
                    .Where(outfit => AppearanceClassifier.Classify(outfit) == category)
                    .MinBy(outfit => outfit.Precedence)
                    ?.Id ?? AppearanceConstants.DefaultAppearanceId;
                string picked = this.configStore.Config.GetOverride(npc.Name, category);
                this.Print($"  {category,-20} natural={natural,-55} override={picked ?? "(none)",-55} resolved={picked ?? natural}");
            }
        }

        private bool TryLoad(out List<NpcOutfits> npcs)
        {
            try
            {
                this.catalog.Refresh();
                npcs = this.catalog.Load();
                return true;
            }
            catch (Exception ex)
            {
                this.monitor.Log($"Could not load {OutfitCatalog.AssetName}: {ex.Message}", LogLevel.Error);
                npcs = null;
                return false;
            }
        }

        private bool TryFind(List<NpcOutfits> npcs, string[] args, out NpcOutfits npc)
        {
            string name = string.Join(" ", args);
            npc = Find(npcs, name);
            if (npc is null)
            {
                this.monitor.Log($"No character named '{name}' in {OutfitCatalog.AssetName}.", LogLevel.Warn);
            }
            return npc is not null;
        }

        private void Print(string line) => this.monitor.Log(line, LogLevel.Info);
    }
}

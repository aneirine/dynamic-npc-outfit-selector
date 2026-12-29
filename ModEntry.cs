using System;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley.GameData.Characters;

namespace NpcOutfitSelector
{
    public class ModEntry : Mod
    {
        private ConfigStore configStore;
        private LocalAssetCatalog localAssets;
        private OutfitMenu menu;
        private bool otherModsHaveLoaded;

        public override void Entry(IModHelper helper)
        {
            this.configStore = new ConfigStore(helper.Data, helper.DirectoryPath, this.Monitor);
            this.localAssets = new LocalAssetCatalog(helper.DirectoryPath);
            var catalog = new OutfitCatalog(helper.GameContent, this.localAssets);
            this.menu = new OutfitMenu(helper, this.ModManifest, this.Monitor, this.configStore, catalog);
            new ConsoleCommands(this.Monitor, catalog, this.configStore).Register(helper.ConsoleCommands);

            helper.Events.GameLoop.GameLaunched += this.OnGameLaunched;
            helper.Events.GameLoop.DayStarted += this.OnDayStarted;
            helper.Events.Display.MenuChanged += this.menu.OnMenuChanged;
            helper.Events.Input.ButtonPressed += this.menu.OnButtonPressed;
            helper.Events.Input.ButtonPressed += new WardrobeOpener(helper, this.Monitor, this.configStore, catalog, this.menu).OnButtonPressed;
            helper.Events.Content.AssetRequested += this.OnAssetRequested;
        }

        // Content Patcher adds its NPCs in its first UpdateTicked: subscribing here, not in Entry, runs after it.
        private void OnGameLaunched(object sender, GameLaunchedEventArgs e) =>
            this.Helper.Events.GameLoop.UpdateTicked += this.OnFirstUpdateTicked;

        private void OnFirstUpdateTicked(object sender, UpdateTickedEventArgs e)
        {
            this.Helper.Events.GameLoop.UpdateTicked -= this.OnFirstUpdateTicked;
            this.otherModsHaveLoaded = true;
            this.Helper.GameContent.InvalidateCache(OutfitCatalog.AssetName);
            this.menu.Build();
        }

        private void OnDayStarted(object sender, DayStartedEventArgs e)
        {
            // Raised once per split-screen player, but they all share one page.
            if (Context.ScreenId == 0)
            {
                this.menu.Build();
            }
            // The game dressed everyone during the night, before the day changed.
            if (this.configStore.Pools.Current.HasRandom)
            {
                SavedPicks.ShowInGame(this.Helper.GameContent, this.configStore);
            }
        }

        private void OnAssetRequested(object sender, AssetRequestedEventArgs e)
        {
            if (e.NameWithoutLocale.StartsWith(AppearanceConstants.LocalAssetPathPrefix))
            {
                string relativePath = e.NameWithoutLocale.BaseName.Substring(AppearanceConstants.LocalAssetPathPrefix.Length) + ".png";
                e.LoadFromModFile<Texture2D>(relativePath, AssetLoadPriority.Medium);
            }
            else if (e.NameWithoutLocale.IsEquivalentTo(OutfitCatalog.AssetName))
            {
                // After packs that use Late themselves: they can add outfits to pick, or replace the whole list.
                e.Edit(this.AddForcedEntries, AssetEditPriority.Late + 1000);
            }
        }

        private void AddForcedEntries(IAssetData asset)
        {
            this.configStore.EnsureRead();
            var characters = asset.AsDictionary<string, CharacterData>().Data;
            var ties = ForcedEntries.Apply(characters, this.configStore.Config, this.localAssets.OptionsFor(characters.Keys), TodaysPicks.From(this.configStore));

            // The game first loads this asset before Content Patcher has added any NPC.
            if (!this.otherModsHaveLoaded)
            {
                return;
            }
            foreach (string warning in this.localAssets.Warnings)
            {
                this.Monitor.LogOnce(warning, LogLevel.Warn);
            }
            foreach (string tie in ties)
            {
                this.Monitor.LogOnce(tie, LogLevel.Info);
            }
        }
    }
}

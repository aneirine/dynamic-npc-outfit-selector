using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

namespace NpcOutfitSelector
{
    internal sealed class WardrobeOpener
    {
        private readonly IModHelper helper;
        private readonly IMonitor monitor;
        private readonly ConfigStore store;
        private readonly OutfitCatalog catalog;
        private readonly OutfitMenu gmcmPage;

        public WardrobeOpener(IModHelper helper, IMonitor monitor, ConfigStore store, OutfitCatalog catalog, OutfitMenu gmcmPage)
        {
            this.helper = helper;
            this.monitor = monitor;
            this.store = store;
            this.catalog = catalog;
            this.gmcmPage = gmcmPage;
        }

        public void OnButtonPressed(object sender, ButtonPressedEventArgs e)
        {
            if (Context.IsPlayerFree && this.store.Config.MenuHotkey?.JustPressed() == true)
            {
                this.Open();
            }
        }

        private void Open()
        {
            this.store.Reload();
            this.catalog.Refresh();
            List<NpcOutfits> npcs;
            try
            {
                npcs = this.catalog.Load();
            }
            catch (Exception ex)
            {
                this.monitor.Log($"Could not load {OutfitCatalog.AssetName}: {ex.Message}", LogLevel.Warn);
                return;
            }
            if (npcs.Count == 0)
            {
                return;
            }

            var model = new WardrobeModel(this.store, npcs, Game1.season.ToString());
            Game1.activeClickableMenu = new WardrobeMenu(this.helper.GameContent, this.store, model, this.InstalledMods())
            {
                OpenMoreConditions = this.gmcmPage.CanOpen ? () => this.OpenGmcmPageNextTick(model.Npc.Name) : null,
            };
            Game1.playSound("bigSelect");
        }

        private List<(string Id, string Name)> InstalledMods() =>
            this.helper.ModRegistry.GetAll().Select(mod => (mod.Manifest.UniqueID, mod.Manifest.Name)).ToList();

        // The click that asks for it is still being handled by the closing window.
        private void OpenGmcmPageNextTick(string npcName)
        {
            int screenId = Context.ScreenId;
            void OnUpdateTicked(object sender, UpdateTickedEventArgs e)
            {
                if (Context.ScreenId != screenId)
                {
                    return;
                }
                this.helper.Events.GameLoop.UpdateTicked -= OnUpdateTicked;
                if (Context.IsPlayerFree)
                {
                    this.gmcmPage.Open(npcName);
                }
            }
            this.helper.Events.GameLoop.UpdateTicked += OnUpdateTicked;
        }
    }
}

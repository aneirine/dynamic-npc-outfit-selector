using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Locations;

namespace NpcOutfitSelector
{
    internal sealed class OutfitMenu
    {
        private const string SearchFieldId = "Search_Query";
        private const string HotkeyFieldId = "Menu_Hotkey";
        private const string CategoryFieldId = "SelectedCategory_";
        private const string WeatherFieldId = "SelectedWeather_";
        private const string WhereFieldId = "SelectedLocation_";

        private sealed class Dropdowns
        {
            public string Category;
            public string Weather;
            public string Where;

            public string Key => CategoryKey.Compose(this.Category, this.Weather, this.Where);
        }

        private readonly IModHelper helper;
        private readonly IManifest manifest;
        private readonly IMonitor monitor;
        private readonly ConfigStore configStore;
        private readonly OutfitCatalog catalog;
        private readonly PerScreen<ConfigDraft> drafts;
        private readonly GmcmLink gmcm;
        private readonly PageRows rows;
        private readonly PerScreen<Dictionary<string, Dropdowns>> dropdownsByNpc = new(() => new Dictionary<string, Dropdowns>());

        private List<NpcOutfits> npcs = new();
        private List<NpcOutfits> npcsOnPage = new();
        private string[] categories = AppearanceConstants.Seasons;
        private string searchQuery = "";
        private int searchingScreenId;
        private bool isReopening;

        public OutfitMenu(IModHelper helper, IManifest manifest, IMonitor monitor, ConfigStore configStore, OutfitCatalog catalog)
        {
            this.helper = helper;
            this.manifest = manifest;
            this.monitor = monitor;
            this.configStore = configStore;
            this.catalog = catalog;
            this.drafts = new PerScreen<ConfigDraft>(() => new ConfigDraft(configStore));
            this.gmcm = new GmcmLink(helper.ModRegistry, manifest);
            this.rows = new PageRows(helper.Events);
        }

        private ConfigDraft Draft => this.drafts.Value;

        public void OnMenuChanged(object sender, MenuChangedEventArgs e)
        {
            // Registering again would leave the page on screen drawing options that no longer exist.
            if (GmcmLink.IsGmcmMenu(e.NewMenu) && !this.gmcm.IsOwnPage(e.NewMenu))
            {
                this.Build();
            }
        }

        public void OnButtonPressed(object sender, ButtonPressedEventArgs e)
        {
            if (GmcmLink.FindOpenMenu() is not null)
            {
                // Reopening replaces the open page, so on another mod's page it would lose that mod's changes.
                if (e.Button == SButton.Enter && this.gmcm.IsOwnPageOpen() != false)
                {
                    this.ApplySearchNextTick();
                }
            }
            else if (Context.IsPlayerFree && this.configStore.Config.MenuHotkey?.JustPressed() == true && this.gmcm.Api is not null)
            {
                this.searchQuery = "";
                this.Build();
                this.gmcm.ShowOwnPage();
            }
        }

        public void Build()
        {
            if (this.gmcm.Api is null)
            {
                this.monitor.LogOnce("Install Generic Mod Config Menu to pick outfits in game; without it only config.json is used.", LogLevel.Info);
                return;
            }

            this.Draft.Reload();
            this.catalog.Refresh();
            try
            {
                this.npcs = this.catalog.Load();
            }
            catch (Exception ex)
            {
                this.npcs = new List<NpcOutfits>();
                this.monitor.Log($"Could not load {OutfitCatalog.AssetName}: {ex.Message}", LogLevel.Warn);
            }
            this.categories = AppearanceClassifier.CollectBaseCategories(this.npcs.SelectMany(npc => npc.Outfits));
            this.Register();
        }

        // GMCM can't change an open page, and reopening it while it handles input crashes the game.
        private void ApplySearchNextTick()
        {
            this.searchingScreenId = Context.ScreenId;
            this.helper.Events.GameLoop.UpdateTicked -= this.ApplySearch;
            this.helper.Events.GameLoop.UpdateTicked += this.ApplySearch;
        }

        private void ApplySearch(object sender, UpdateTickedEventArgs e)
        {
            if (Context.ScreenId != this.searchingScreenId)
            {
                return;
            }

            this.helper.Events.GameLoop.UpdateTicked -= this.ApplySearch;
            this.Register();
            this.isReopening = true;
            try
            {
                this.gmcm.ShowOwnPage();
            }
            finally
            {
                this.isReopening = false;
            }
        }

        private void Register()
        {
            IGenericModConfigMenuApi api = this.gmcm.Api;
            api.Unregister(this.manifest);
            api.Register(this.manifest, reset: () => this.Draft.ResetToDefaults(), save: this.Save);
            api.OnFieldChanged(this.manifest, this.OnFieldChanged);

            // Must stay first: GMCM opens options in page order, and this one reloads what the others show.
            api.AddComplexOption(
                this.manifest,
                name: () => "",
                draw: this.DrawNotice,
                height: this.NoticeHeight,
                beforeMenuOpened: this.OnPageOpening,
                beforeMenuClosed: () => this.Draft.Discard());

            if (this.npcs.Count == 0)
            {
                api.AddParagraph(this.manifest, () => "Could not read Data/Characters yet. Load a save and reopen this menu.");
                return;
            }

            this.AddHotkeyAndSearch(api);

            this.npcsOnPage = this.npcs
                .Where(npc => npc.Name.Contains(this.searchQuery?.Trim() ?? "", StringComparison.OrdinalIgnoreCase))
                .ToList();
            this.ResetDropdowns();

            string[] whereChoices = DropdownChoices.Where(PlacesInSave());
            foreach (NpcOutfits npc in this.npcsOnPage)
            {
                this.AddNpc(api, npc, whereChoices);
            }
            this.monitor.Log($"Built the page: {this.npcsOnPage.Count} characters, {this.npcsOnPage.Sum(npc => npc.Outfits.Count)} outfits.");
        }

        private void AddHotkeyAndSearch(IGenericModConfigMenuApi api)
        {
            api.AddKeybindList(
                this.manifest,
                getValue: () => this.Draft.Hotkey,
                setValue: value => this.Draft.Current.MenuHotkey = value,
                name: () => "Open this menu",
                tooltip: () => "Opens this page directly while playing. Clear it to disable the shortcut.",
                fieldId: HotkeyFieldId);

            api.AddTextOption(
                this.manifest,
                getValue: () => this.searchQuery,
                setValue: value => this.searchQuery = value,
                name: () => "Search NPCs",
                tooltip: () => "Type a name and press Enter to filter the list. The filter is kept when "
                    + "you leave the menu — use Clear search below to drop it.",
                fieldId: SearchFieldId);

            this.AddRow(api, "Search_Clear", new MenuButton
            {
                Label = () => "Clear search",
                IsEnabled = () => !string.IsNullOrWhiteSpace(this.searchQuery),
                OnClick = () =>
                {
                    this.searchQuery = "";
                    this.ApplySearchNextTick();
                },
            });
        }

        private void AddNpc(IGenericModConfigMenuApi api, NpcOutfits npc, string[] whereChoices)
        {
            string name = npc.Name;

            api.AddSectionTitle(this.manifest, () => name);

            this.AddRow(
                api,
                "ResetNpc_" + name,
                new MenuButton
                {
                    Label = () => $"Reset {name}",
                    IsEnabled = () => this.Draft.Current.HasAnyPick(name),
                    OnClick = () => this.Draft.Current.ResetNpc(name),
                    Note = () => this.configStore.Config.HasAnyPick(name) && !this.Draft.Current.HasAnyPick(name)
                        ? "Cleared. Save to keep, Cancel to undo."
                        : null,
                    Sound = "trashcan",
                },
                tooltip: () => $"Removes every outfit picked for {name}, in every condition, so the game "
                    + "(or the packs you have installed) decides again. Other characters aren't touched. "
                    + "Nothing changes until you press Save.");

            api.AddTextOption(
                this.manifest,
                getValue: () => this.DropdownsOf(name).Category,
                setValue: value => this.DropdownsOf(name).Category = value,
                name: () => "Select option",
                tooltip: () => "Choose which condition to assign an outfit for",
                choices: this.categories,
                fieldId: CategoryFieldId + name);

            api.AddTextOption(
                this.manifest,
                getValue: () => this.DropdownsOf(name).Weather,
                setValue: value => this.DropdownsOf(name).Weather = value,
                name: () => "Weather",
                tooltip: () => "Narrow the choice above to one weather. Leave on Any to cover every weather.",
                choices: DropdownChoices.Weather,
                formatChoice: DropdownChoices.Label,
                fieldId: WeatherFieldId + name);

            api.AddTextOption(
                this.manifest,
                getValue: () => this.DropdownsOf(name).Where,
                setValue: value => this.DropdownsOf(name).Where = value,
                name: () => "Where",
                tooltip: () => "Narrow the choice above to indoors, outdoors, or one exact place. "
                    + "This is where the NPC is, not where you are. A named place wins over plain "
                    + "Indoor/Outdoor, which stays as the fallback when no exact place is set.",
                choices: whereChoices,
                formatChoice: DropdownChoices.Label,
                fieldId: WhereFieldId + name);

            this.AddRow(api, "AppearanceGrid_" + name, new AppearancePreviewGrid(this.helper.GameContent, OutfitCards.FrameSizeOf(npc.Data), npc.Outfits)
            {
                GetPickedId = () => this.Draft.Current.GetOverride(name, this.DropdownsOf(name).Key) is string saved
                    ? LocalAssetScanner.FindSaved(npc.Outfits, saved)?.Id ?? saved
                    : null,
                Pick = outfitId => this.Draft.Current.SetSelectedOutfitId(name, this.DropdownsOf(name).Key, outfitId),
                ClearPick = () => this.Draft.Current.ClearOverride(name, this.DropdownsOf(name).Key),
            });
        }

        private void AddRow(IGenericModConfigMenuApi api, string fieldId, IPageRow row, Func<string> tooltip = null) =>
            api.AddComplexOption(
                this.manifest,
                name: () => "",
                draw: (spriteBatch, position) => this.rows.Draw(row, spriteBatch, position),
                tooltip: tooltip,
                height: () => row.Height,
                fieldId: fieldId);

        private void OnPageOpening()
        {
            if (!this.isReopening)
            {
                this.Draft.Reload();
            }
            this.ResetDropdowns();
        }

        private void ResetDropdowns()
        {
            Dictionary<string, NpcSurroundings> surroundings = SurroundingsByNpc();
            string category = Context.IsWorldReady ? Game1.season.ToString() : this.categories[0];
            foreach (string npcName in this.npcsOnPage.Select(npc => npc.Name))
            {
                Dropdowns dropdowns = this.DropdownsOf(npcName);
                dropdowns.Category = category;
                (dropdowns.Weather, dropdowns.Where) = surroundings.TryGetValue(npcName, out NpcSurroundings now)
                    ? DropdownDefaults.NarrowestActivePick(this.Draft.Current.GetEffectivePicks(npcName), category, now)
                    : (AppearanceConstants.AnyOption, AppearanceConstants.AnyOption);
            }
        }

        // GMCM calls an option's setValue only on Save; this is raised at once.
        private void OnFieldChanged(string fieldId, object value)
        {
            switch (value)
            {
                case string query when fieldId == SearchFieldId:
                    this.searchQuery = query;
                    break;
                // The shared keybinds page raises this too, but never says when it's cancelled.
                case KeybindList hotkey when fieldId == HotkeyFieldId && this.gmcm.IsOwnPageOpen() == true:
                    this.Draft.Current.MenuHotkey = hotkey;
                    break;
                case string choice when this.TryFindDropdowns(fieldId, CategoryFieldId, out Dropdowns dropdowns):
                    dropdowns.Category = choice;
                    break;
                case string choice when this.TryFindDropdowns(fieldId, WeatherFieldId, out Dropdowns dropdowns):
                    dropdowns.Weather = choice;
                    break;
                case string choice when this.TryFindDropdowns(fieldId, WhereFieldId, out Dropdowns dropdowns):
                    dropdowns.Where = choice;
                    break;
            }
        }

        private bool TryFindDropdowns(string fieldId, string prefix, out Dropdowns dropdowns)
        {
            bool isMatch = fieldId.StartsWith(prefix, StringComparison.Ordinal);
            dropdowns = isMatch ? this.DropdownsOf(fieldId.Substring(prefix.Length)) : null;
            return isMatch;
        }

        private Dropdowns DropdownsOf(string npcName)
        {
            if (!this.dropdownsByNpc.Value.TryGetValue(npcName, out Dropdowns dropdowns))
            {
                this.dropdownsByNpc.Value[npcName] = dropdowns = new Dropdowns { Category = this.categories[0] };
            }
            return dropdowns;
        }

        private void Save()
        {
            // GMCM's shared keybinds page saves every mod that has a hotkey.
            bool saved = this.gmcm.IsOwnPageOpen() == false ? this.Draft.SaveHotkeyOnly() : this.Draft.Save();
            if (!saved)
            {
                return;
            }

            this.helper.GameContent.InvalidateCache(OutfitCatalog.AssetName);
            if (Context.IsWorldReady)
            {
                // The game itself only looks again when an NPC changes location.
                foreach (string npcName in this.configStore.NpcsPickedThisSession)
                {
                    Game1.getCharacterFromName(npcName)?.reloadSprite(onlyAppearance: true);
                }
            }
        }

        private string NoticeText()
        {
            if (this.configStore.LoadError is null)
            {
                return this.configStore.EmptyFileWarning;
            }
            return "config.json could not be read, so this page can't save. Your file hasn't been changed. "
                + "Fix the mistake in it (or move it away to start over), then reopen this menu."
                + this.configStore.RestoreHint + " The SMAPI log has the details.";
        }

        private int NoticeHeight() =>
            this.NoticeText() is string text ? (int)Game1.smallFont.MeasureString(WrapToPanel(text)).Y : 0;

        private void DrawNotice(SpriteBatch spriteBatch, Vector2 position)
        {
            if (this.NoticeText() is string text)
            {
                spriteBatch.DrawString(Game1.smallFont, WrapToPanel(text), PageRows.TopLeftOf(position).ToVector2(), Color.Red);
            }
        }

        private static string WrapToPanel(string text) => Game1.parseText(text, Game1.smallFont, PageRows.PanelWidth);

        private static Dictionary<string, NpcSurroundings> SurroundingsByNpc()
        {
            var surroundings = new Dictionary<string, NpcSurroundings>();
            if (Context.IsWorldReady)
            {
                Utility.ForEachVillager(npc =>
                {
                    if (npc.currentLocation is GameLocation location)
                    {
                        surroundings[npc.Name] = new NpcSurroundings(location.GetWeather()?.Weather, location.IsOutdoors, location.Name);
                    }
                    return true;
                });
            }
            return surroundings;
        }

        private static IEnumerable<string> PlacesInSave()
        {
            if (!Context.IsWorldReady)
            {
                return Enumerable.Empty<string>();
            }
            return Game1.locations
                .Where(location => location is not null and not MineShaft && location.ParentBuilding is null)
                .Select(location => location.Name)
                .Where(name => !string.IsNullOrWhiteSpace(name)
                    && !name.StartsWith("UndergroundMine", StringComparison.OrdinalIgnoreCase));
        }
    }
}

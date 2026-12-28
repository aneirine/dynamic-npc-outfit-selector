using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.GameData.Characters;
using StardewValley.Locations;
using StardewValley.Menus;

namespace NpcOutfitSelector
{
    public class ModEntry : Mod
    {
        private const string CategoryFieldIdPrefix = "SelectedCategory_";
        private const string WeatherFieldIdPrefix = "SelectedWeather_";
        private const string LocationFieldIdPrefix = "SelectedLocation_";
        private const string SearchQueryFieldId = "Search_Query";
        private const string SearchClearFieldId = "Search_Clear";
        private const string MenuHotkeyFieldId = "Menu_Hotkey";
        private const string ConfigNoticeFieldId = "Config_Notice";
        private const string ResetNpcFieldIdPrefix = "ResetNpc_";

        // Vanilla's key for an as-yet-unrevealed NPC slot — not a real character, skip it everywhere.
        private const string UnrevealedNpcKey = "???";

        // The three axes the player picks per NPC; combined into one category key (see
        // CategoryKey.Compose) at the moment an outfit is checked.
        private readonly Dictionary<string, string> selectedCategoryByNpc = new();
        private readonly Dictionary<string, string> selectedWeatherByNpc = new();
        private readonly Dictionary<string, string> selectedLocationByNpc = new();

        private PageRows rows;

        // Every NPC this session has ever had an override for, kept because a save that *removes*
        // overrides still has to repaint the characters those overrides used to apply to. Reloading
        // one that didn't actually change is harmless — it just re-picks the same appearance.
        private readonly HashSet<string> npcsTouchedByConfig = new(StringComparer.OrdinalIgnoreCase);
        // configStore.Config is what the game gets. The menu edits a copy, which only save hands
        // back, so Cancel, a keybinds-page save, or a Data/Characters reload can't apply it.
        private ConfigStore configStore;
        private ConfigDraft draft;
        private bool configRead;
        private LocalAssetCatalog localAssets;
        private bool otherModsHaveLoaded;

        // Applied on Enter, not per keystroke: a rebuild replaces GMCM's Textbox, which only takes
        // keyboard focus back on a mouse click. Survives closing the menu — Clear search is the
        // way out, so a filter can't strand the player.
        private string searchQuery = "";

        private bool isReopening;
        private IClickableMenu reopenedPage;
        private string[] categories = Array.Empty<string>();
        private readonly List<string> npcsOnPage = new();

        public override void Entry(IModHelper helper)
        {
            this.configStore = new ConfigStore(helper.Data, helper.DirectoryPath, this.Monitor);

            this.draft = new ConfigDraft(this.configStore);
            this.rows = new PageRows(helper.Events);
            this.localAssets = new LocalAssetCatalog(helper.DirectoryPath);

            helper.Events.GameLoop.GameLaunched += this.OnGameLaunched;
            helper.Events.GameLoop.SaveLoaded += this.OnSaveLoaded;
            helper.Events.GameLoop.DayStarted += this.OnDayStarted;
            helper.Events.Display.MenuChanged += this.OnMenuChanged;
            helper.Events.Content.AssetRequested += this.OnAssetRequested;
            helper.Events.Input.ButtonPressed += this.OnButtonPressed;

            helper.ConsoleCommands.Add(
                "outfit_dump",
                "Dumps the Appearance entries this mod currently reads from Data/Characters.\n\n"
                + "Usage: outfit_dump [npc name]\n"
                + "- outfit_dump           : lists every NPC with its appearance-entry count\n"
                + "- outfit_dump Marnie    : lists full detail (Id, Condition, Season, Sprite, Portrait) for that NPC",
                this.OnDumpCommand);

            helper.ConsoleCommands.Add(
                "outfit_categories",
                "Shows, for one NPC, what this mod resolves as the selected outfit for every "
                + "category (dropdown option) — the saved override if any, otherwise the computed "
                + "natural pick. Usage: outfit_categories <npc name>",
                this.OnCategoriesCommand);
        }

        private void OnCategoriesCommand(string command, string[] args)
        {
            if (args.Length == 0)
            {
                this.Monitor.Log("Usage: outfit_categories <npc name>", LogLevel.Warn);
                return;
            }

            Dictionary<string, CharacterData> characters;
            try
            {
                characters = this.LoadCharacters();
            }
            catch (Exception ex)
            {
                this.Monitor.Log($"Could not load Data/Characters: {ex.Message}", LogLevel.Error);
                return;
            }

            string npcName = args[0];
            if (!characters.TryGetValue(npcName, out CharacterData data))
            {
                this.Monitor.Log($"No character named '{npcName}' in Data/Characters.", LogLevel.Warn);
                return;
            }

            this.EnsureConfigRead();
            ModConfig config = this.configStore.Config;
            Dictionary<string, List<CharacterAppearanceData>> localOptions = this.localAssets.OptionsFor(characters.Keys);

            List<CharacterAppearanceData> displayAppearances = BuildDisplayAppearances(npcName, data, localOptions);

            string[] categories = AppearanceClassifier.CollectBaseCategories(
                characters.Values.SelectMany(d => d.Appearance ?? Enumerable.Empty<CharacterAppearanceData>())
                    .Concat(localOptions.Values.SelectMany(list => list)));
            this.Monitor.Log($"{npcName} — resolved outfit per category:", LogLevel.Info);
            foreach (string category in categories)
            {
                string natural = GetNaturalOutfitId(displayAppearances, category);
                string overrideId = config.GetOverride(npcName, category);
                bool hasOverride = overrideId is not null;
                string resolved = config.GetSelectedOutfitId(npcName, category, natural);

                this.Monitor.Log(
                    $"  {category,-20} natural={natural,-55} override={(hasOverride ? overrideId : "(none)"),-55} resolved={resolved}",
                    LogLevel.Info);
            }
        }

        private void OnGameLaunched(object sender, GameLaunchedEventArgs e)
        {
            // Deferred one tick so every mod's GameLaunched handler (including Content Patcher's)
            // has already run — otherwise Data/Characters can still be missing other packs' edits.
            this.Helper.Events.GameLoop.UpdateTicked += this.OnFirstUpdateTicked;
        }

        private void OnFirstUpdateTicked(object sender, UpdateTickedEventArgs e)
        {
            this.Helper.Events.GameLoop.UpdateTicked -= this.OnFirstUpdateTicked;
            this.otherModsHaveLoaded = true;
            this.BuildMenu();
        }

        private void OnSaveLoaded(object sender, SaveLoadedEventArgs e)
        {
            this.BuildMenu();
        }

        private void OnDayStarted(object sender, DayStartedEventArgs e)
        {
            this.BuildMenu();
        }

        private void OnMenuChanged(object sender, MenuChangedEventArgs e)
        {
            if (e.NewMenu?.GetType().Name.Contains("ModConfigMenu") != true)
            {
                return;
            }

            // Registering again would leave the page on screen drawing options that no longer exist.
            bool isOwnPage = this.IsOwnPageOpen() ?? ReferenceEquals(e.NewMenu, this.reopenedPage);
            if (!isOwnPage)
            {
                this.BuildMenu();
            }
        }

        // Mirrors GMCM's own ActiveConfigMenu lookup. Its menu is never simply
        // Game1.activeClickableMenu: on the title screen it nests under TitleMenu.subMenu, and
        // in-game it's a child of the pause menu. Both have to be walked.
        private static IClickableMenu GetActiveGmcmMenu()
        {
            IClickableMenu menu = Game1.activeClickableMenu is TitleMenu
                ? TitleMenu.subMenu
                : Game1.activeClickableMenu;

            while (menu?.GetChildMenu() is not null)
            {
                menu = menu.GetChildMenu();
            }

            return menu is not null && menu.GetType().Name.Contains("ModConfigMenu") ? menu : null;
        }

        private void OnButtonPressed(object sender, ButtonPressedEventArgs e)
        {
            if (GetActiveGmcmMenu() is not null)
            {
                // Rebuilding replaces whatever page is open, so on another mod's page Enter would
                // throw away its unsaved changes.
                if (e.Button == SButton.Enter && this.IsOwnPageOpen() != false)
                {
                    this.ScheduleSearchApply();
                }
                return;
            }

            // Free-roam only, so the shortcut can't fire mid-cutscene or while another menu has
            // the keyboard — and can't collide with Enter above, which needs our page already open.
            if (Context.IsPlayerFree && this.configStore.Config.MenuHotkey?.JustPressed() == true)
            {
                this.searchQuery = "";
                this.RebuildAndShowMenu(keepDraft: false);
            }
        }

        // Null when this GMCM can't say, in which case callers act as 1.1.1 did.
        private bool? IsOwnPageOpen()
        {
            var gmcm = this.Helper.ModRegistry.GetApi<IGenericModConfigMenuCurrentMenuApi>("spacechase0.GenericModConfigMenu");
            if (gmcm is null)
            {
                return null;
            }

            return gmcm.TryGetCurrentMenu(out IManifest mod, out _)
                && mod?.UniqueID.Equals(this.ModManifest.UniqueID, StringComparison.OrdinalIgnoreCase) == true;
        }

        // Deferred a tick so the reopen never runs while the game is still handling the click or
        // keypress that asked for it — doing it inline caused a reentrant
        // MenuChanged -> BuildMenu -> OpenModMenu loop that crashed the game.
        private void ScheduleSearchApply()
        {
            this.Helper.Events.GameLoop.UpdateTicked -= this.OnSearchApplyTicked;
            this.Helper.Events.GameLoop.UpdateTicked += this.OnSearchApplyTicked;
        }

        private void OnSearchApplyTicked(object sender, UpdateTickedEventArgs e)
        {
            this.Helper.Events.GameLoop.UpdateTicked -= this.OnSearchApplyTicked;
            this.RebuildAndShowMenu(keepDraft: true);
        }

        private void OnAssetRequested(object sender, AssetRequestedEventArgs e)
        {
            if (e.NameWithoutLocale.BaseName.StartsWith(AppearanceConstants.LocalAssetPathPrefix, StringComparison.OrdinalIgnoreCase))
            {
                string relativePath = e.NameWithoutLocale.BaseName.Substring(AppearanceConstants.LocalAssetPathPrefix.Length) + ".png";
                e.LoadFromModFile<Texture2D>(relativePath, AssetLoadPriority.Medium);
                return;
            }

            if (!e.NameWithoutLocale.IsEquivalentTo("Data/Characters"))
            {
                return;
            }

            e.Edit(asset =>
            {
                this.EnsureConfigRead();

                IDictionary<string, CharacterData> data = asset.AsDictionary<string, CharacterData>().Data;
                List<string> notes = ForcedEntries.Apply(data, this.configStore.Config, this.localAssets.OptionsFor(data.Keys));

                // The game first loads this asset before Content Patcher has added any NPC.
                if (!this.otherModsHaveLoaded)
                {
                    return;
                }
                foreach (string warning in this.localAssets.Warnings)
                {
                    this.Monitor.LogOnce(warning, LogLevel.Warn);
                }
                foreach (string note in notes)
                {
                    this.Monitor.LogOnce(note, LogLevel.Info);
                }
            }, AssetEditPriority.Late);
        }

        private void OnGmcmFieldChanged(string fieldId, object value)
        {
            if (fieldId is null)
            {
                return;
            }

            if (fieldId == SearchQueryFieldId && value is string query)
            {
                // Tracked live so the box's own text persists across a rebuild, but this alone
                // doesn't touch the visible NPC list — see ScheduleSearchApply.
                this.searchQuery = query;
                return;
            }

            // The shared keybinds page raises this too, but its Cancel tells us nothing.
            if (fieldId == MenuHotkeyFieldId && value is KeybindList hotkey && this.IsOwnPageOpen() == true)
            {
                this.draft.Current.MenuHotkey = hotkey;
                return;
            }

            if (value is not string choice)
            {
                return;
            }

            if (fieldId.StartsWith(CategoryFieldIdPrefix))
            {
                this.selectedCategoryByNpc[fieldId.Substring(CategoryFieldIdPrefix.Length)] = choice;
            }
            else if (fieldId.StartsWith(WeatherFieldIdPrefix))
            {
                this.selectedWeatherByNpc[fieldId.Substring(WeatherFieldIdPrefix.Length)] = choice;
            }
            else if (fieldId.StartsWith(LocationFieldIdPrefix))
            {
                this.selectedLocationByNpc[fieldId.Substring(LocationFieldIdPrefix.Length)] = choice;
            }
        }

        // GMCM's Table is built once per menu and can't be swapped, so a changed option list means
        // replacing the whole menu. Never call from a GMCM callback — the reopen re-enters
        // MenuChanged.
        private void RebuildAndShowMenu(bool keepDraft)
        {
            var gmcm = this.Helper.ModRegistry.GetApi<IGenericModConfigMenuApi>("spacechase0.GenericModConfigMenu");
            if (gmcm is null)
            {
                return;
            }

            this.BuildMenu(keepDraft);
            this.isReopening = keepDraft;
            try
            {
                gmcm.OpenModMenu(this.ModManifest);
                this.reopenedPage = GetActiveGmcmMenu();
            }
            finally
            {
                this.isReopening = false;
            }
        }

        // Place names from the loaded save, so other mods' locations appear on their own. Skips
        // what would bury the list without ever dressing anyone: mine levels and farm buildings.
        private IEnumerable<string> DiscoverPlaces()
        {
            if (!Context.IsWorldReady)
            {
                yield break;
            }

            foreach (GameLocation location in Game1.locations)
            {
                if (string.IsNullOrWhiteSpace(location?.Name)
                    || location is MineShaft
                    || location.ParentBuilding is not null
                    || location.Name.StartsWith("UndergroundMine", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                yield return location.Name;
            }
        }

        private void ResetDropdowns()
        {
            var locations = new Dictionary<string, GameLocation>(StringComparer.OrdinalIgnoreCase);
            if (Context.IsWorldReady)
            {
                Utility.ForEachVillager(npc =>
                {
                    locations[npc.Name] = npc.currentLocation;
                    return true;
                });
            }

            string currentSeason = Context.IsWorldReady ? Game1.season.ToString() : this.categories[0];
            foreach (string npcName in this.npcsOnPage)
            {
                string weather = AppearanceConstants.AnyOption;
                string where = AppearanceConstants.AnyOption;
                if (locations.TryGetValue(npcName, out GameLocation location) && location is not null)
                {
                    (weather, where) = DropdownDefaults.NarrowestActivePick(
                        this.draft.Current.GetEffectivePicks(npcName),
                        currentSeason,
                        new NpcSurroundings(location.GetWeather()?.Weather, location.IsOutdoors, location.Name));
                }
                this.selectedCategoryByNpc[npcName] = currentSeason;
                this.selectedWeatherByNpc[npcName] = weather;
                this.selectedLocationByNpc[npcName] = where;
            }
        }

        // Falls back to this NPC's own highest-priority (lowest Precedence) entry for the category,
        // instead of a blind "Default", when the player hasn't picked anything yet.
        private static string GetNaturalOutfitId(List<CharacterAppearanceData> displayAppearances, string category)
        {
            CharacterAppearanceData best = null;
            foreach (CharacterAppearanceData app in displayAppearances)
            {
                if (AppearanceClassifier.Classify(app) != category)
                {
                    continue;
                }
                if (best is null || app.Precedence < best.Precedence)
                {
                    best = app;
                }
            }

            return best?.Id ?? AppearanceConstants.DefaultAppearanceId;
        }

        // Reads without writing, so it's safe to call on every menu open. If the file can't be
        // read, the last good config stays in play and saving is refused (see ConfigStore).
        private void ReloadConfig()
        {
            this.configStore.Reload();
            this.configRead = true;
            this.npcsTouchedByConfig.UnionWith(this.configStore.Config.SelectedOutfits.Keys);
        }

        // Only the first time: after a failed read, asset loads shouldn't retry and re-log it.
        private void EnsureConfigRead()
        {
            if (!this.configRead)
            {
                this.ReloadConfig();
            }
        }

        // A fresh visit starts from what's saved, so picks from a cancelled one are gone.
        private void StartDraft()
        {
            this.ReloadConfig();
            this.draft.Discard();
        }

        private void OnPageOpening()
        {
            if (!this.isReopening)
            {
                this.StartDraft();
            }
            this.ResetDropdowns();
        }

        private string ConfigNoticeText() =>
            this.configStore.LoadError is not null
                ? "config.json could not be read, so this page can't save. Your file hasn't been changed. "
                    + "Fix the mistake in it (or move it away to start over), then reopen this menu."
                    + this.configStore.RestoreHint + " The SMAPI log has the details."
                : this.configStore.EmptyFileWarning;

        private int ConfigNoticeHeight()
        {
            string text = this.ConfigNoticeText();
            return text is null ? 0 : (int)Game1.smallFont.MeasureString(WrapToPanel(text)).Y;
        }

        private void DrawConfigNotice(SpriteBatch spriteBatch, Vector2 pos)
        {
            string text = this.ConfigNoticeText();
            if (text is not null)
            {
                spriteBatch.DrawString(Game1.smallFont, WrapToPanel(text), PageRows.TopLeftOf(pos).ToVector2(), Color.Red);
            }
        }

        private static string WrapToPanel(string text) => Game1.parseText(text, Game1.smallFont, PageRows.PanelWidth);

        private Dictionary<string, CharacterData> LoadCharacters()
        {
            // Force a fresh read — otherwise a stale cached copy can miss another mod's edits.
            this.Helper.GameContent.InvalidateCache("Data/Characters");
            return this.Helper.GameContent.Load<Dictionary<string, CharacterData>>("Data/Characters");
        }

        private static List<CharacterAppearanceData> BuildDisplayAppearances(
            string npcName, CharacterData data, IReadOnlyDictionary<string, List<CharacterAppearanceData>> localAssetsByNpc)
        {
            var displayAppearances = new List<CharacterAppearanceData>
            {
                new CharacterAppearanceData
                {
                    Id = AppearanceConstants.DefaultAppearanceId,
                    Sprite = BaseTextures.Sprite(npcName, data),
                    Portrait = BaseTextures.Portrait(npcName, data),
                },
            };
            if (data.Appearance is not null)
            {
                displayAppearances.AddRange(data.Appearance.Where(
                    a => a.Id is null || !a.Id.StartsWith(ForcedEntries.IdPrefix, StringComparison.Ordinal)));
            }
            if (localAssetsByNpc.TryGetValue(npcName, out List<CharacterAppearanceData> localOptions))
            {
                displayAppearances.AddRange(localOptions);
            }

            return displayAppearances;
        }

        private void OnDumpCommand(string command, string[] args)
        {
            Dictionary<string, CharacterData> characters;
            try
            {
                characters = this.LoadCharacters();
            }
            catch (Exception ex)
            {
                this.Monitor.Log($"Could not load Data/Characters: {ex.Message}", LogLevel.Error);
                return;
            }

            if (args.Length == 0)
            {
                foreach (var pair in characters.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
                {
                    int count = pair.Value.Appearance?.Count ?? 0;
                    this.Monitor.Log($"{pair.Key}: {count} appearance entries", LogLevel.Info);
                }
                this.Monitor.Log($"Total: {characters.Count} characters. Run 'outfit_dump <name>' for full detail on one.", LogLevel.Info);
                return;
            }

            string npcName = args[0];
            if (!characters.TryGetValue(npcName, out CharacterData data))
            {
                this.Monitor.Log($"No character named '{npcName}' in Data/Characters.", LogLevel.Warn);
                return;
            }

            List<CharacterAppearanceData> appearances = data.Appearance;
            if (appearances is null || appearances.Count == 0)
            {
                this.Monitor.Log($"{npcName}: no appearance entries.", LogLevel.Info);
                return;
            }

            this.Monitor.Log($"{npcName}: {appearances.Count} appearance entries", LogLevel.Info);
            foreach (CharacterAppearanceData app in appearances)
            {
                this.Monitor.Log(
                    $"  Id={app.Id}\n"
                    + $"    Condition:  {app.Condition}\n"
                    + $"    Season:     {app.Season?.ToString() ?? "(none)"}\n"
                    + $"    Sprite:     {app.Sprite}\n"
                    + $"    Portrait:   {app.Portrait}\n"
                    + $"    Precedence: {app.Precedence}",
                    LogLevel.Info);
            }
        }

        private void BuildMenu(bool keepDraft = false)
        {
            var gmcm = this.Helper.ModRegistry.GetApi<IGenericModConfigMenuApi>("spacechase0.GenericModConfigMenu");
            if (gmcm is null)
            {
                this.Monitor.Log("Generic Mod Config Menu not installed; nothing to show.", LogLevel.Info);
                return;
            }

            // Rebuilds for search keep the draft: a rebuild isn't a new visit, so unsaved picks stay.
            if (!keepDraft)
            {
                this.StartDraft();
            }

            try { gmcm.Unregister(this.ModManifest); }
            catch { }

            gmcm.Register(
                mod: this.ModManifest,
                // GMCM's "Default" button calls this then automatically calls save() right after.
                reset: this.draft.ResetToDefaults,
                save: () =>
                {
                    bool saved = this.IsOwnPageOpen() == false ? this.draft.SaveHotkeyOnly() : this.draft.Save();
                    if (!saved)
                    {
                        return;
                    }
                    this.Helper.GameContent.InvalidateCache("Data/Characters");

                    // The game only re-picks an NPC's appearance when it warps between locations —
                    // reload explicitly so a save-in-progress updates immediately.
                    if (!Context.IsWorldReady)
                    {
                        return;
                    }

                    // Deliberately not just the current keys: "Default" empties the whole config
                    // before this runs, so the characters that need repainting are exactly the ones
                    // no longer listed here.
                    this.npcsTouchedByConfig.UnionWith(this.configStore.Config.SelectedOutfits.Keys);
                    foreach (string npcName in this.npcsTouchedByConfig)
                    {
                        Game1.getCharacterFromName(npcName)?.reloadSprite();
                    }
                },
                titleScreenOnly: false
            );

            // setValue on AddBoolOption/AddTextOption only fires on Save; OnFieldChanged fires live,
            // which the grid below needs to update its checked outfit as soon as the category changes.
            gmcm.OnFieldChanged(this.ModManifest, this.OnGmcmFieldChanged);

            this.localAssets.RescanOnNextUse();
            Dictionary<string, CharacterData> characters;
            try
            {
                characters = this.LoadCharacters();
            }
            catch (Exception ex)
            {
                this.Monitor.Log($"Could not load Data/Characters: {ex.Message}", LogLevel.Warn);
                gmcm.AddParagraph(this.ModManifest, () =>
                    "Could not read Data/Characters yet. Load a save and reopen this menu.");
                return;
            }

            Dictionary<string, List<CharacterAppearanceData>> localOptions = this.localAssets.OptionsFor(characters.Keys);

            // First on the page: GMCM runs beforeMenuOpened in page order, so the file is read
            // here before any other option asks for a value.
            gmcm.AddComplexOption(
                mod: this.ModManifest,
                name: () => "",
                draw: this.DrawConfigNotice,
                height: this.ConfigNoticeHeight,
                beforeMenuOpened: this.OnPageOpening,
                beforeMenuClosed: this.draft.Discard,
                fieldId: ConfigNoticeFieldId
            );

            gmcm.AddKeybindList(
                mod: this.ModManifest,
                name: () => "Open this menu",
                tooltip: () => "Opens this page directly while playing. Clear it to disable the shortcut.",
                getValue: () => this.draft.Current.MenuHotkey,
                setValue: value => this.draft.Current.MenuHotkey = value,
                fieldId: MenuHotkeyFieldId
            );

            gmcm.AddTextOption(
                mod: this.ModManifest,
                name: () => "Search NPCs",
                tooltip: () => "Type a name and press Enter to filter the list. The filter is kept when "
                    + "you leave the menu — use Clear search below to drop it.",
                getValue: () => this.searchQuery,
                setValue: value => this.searchQuery = value,
                fieldId: SearchQueryFieldId
            );

            var searchClearButton = new MenuButton
            {
                Label = () => "Clear search",
                IsEnabled = () => !string.IsNullOrWhiteSpace(this.searchQuery),
                OnClick = () =>
                {
                    this.searchQuery = "";
                    this.ScheduleSearchApply();
                },
            };

            gmcm.AddComplexOption(
                mod: this.ModManifest,
                name: () => "",
                draw: (spriteBatch, position) => this.rows.Draw(searchClearButton, spriteBatch, position),
                height: () => searchClearButton.Height,
                fieldId: SearchClearFieldId
            );

            int appearanceCount = 0;

            string[] whereChoices = DropdownChoices.Where(this.DiscoverPlaces());

            var displayAppearancesByNpc = new Dictionary<string, List<CharacterAppearanceData>>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in characters)
            {
                if (pair.Key == UnrevealedNpcKey)
                {
                    continue;
                }
                displayAppearancesByNpc[pair.Key] = BuildDisplayAppearances(pair.Key, pair.Value, localOptions);
            }

            // Every NPC gets the same full set of categories, not just what it already has — the
            // whole point is being able to force e.g. a summer look onto winter.
            this.categories = AppearanceClassifier.CollectBaseCategories(
                displayAppearancesByNpc.Values.SelectMany(list => list));

            this.npcsOnPage.Clear();
            this.npcsOnPage.AddRange(displayAppearancesByNpc.Keys
                .Where(name => name.Contains(this.searchQuery?.Trim() ?? "", StringComparison.OrdinalIgnoreCase))
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase));
            this.ResetDropdowns();

            foreach (string npcName in this.npcsOnPage)
            {

                gmcm.AddSectionTitle(this.ModManifest, () => npcName);

                // Edits the draft like a grid click: Save writes it, Cancel throws it away.
                var resetButton = new MenuButton
                {
                    Label = () => $"Reset {npcName}",
                    IsEnabled = () => this.draft.Current.HasAnyPick(npcName),
                    OnClick = () => this.draft.Current.ResetNpc(npcName),
                    Note = () => this.configStore.Config.HasAnyPick(npcName) && !this.draft.Current.HasAnyPick(npcName)
                        ? "Cleared. Save to keep, Cancel to undo."
                        : null,
                    Sound = "trashcan",
                };

                gmcm.AddComplexOption(
                    mod: this.ModManifest,
                    name: () => "",
                    draw: (spriteBatch, position) => this.rows.Draw(resetButton, spriteBatch, position),
                    tooltip: () => $"Removes every outfit picked for {npcName}, in every condition, so the game "
                        + "(or the packs you have installed) decides again. Other characters aren't touched. "
                        + "Nothing changes until you press Save.",
                    height: () => resetButton.Height,
                    fieldId: $"{ResetNpcFieldIdPrefix}{npcName}"
                );

                List<CharacterAppearanceData> displayAppearances = displayAppearancesByNpc[npcName];
                appearanceCount += displayAppearances.Count;

                gmcm.AddTextOption(
                    mod: this.ModManifest,
                    name: () => "Select option",
                    tooltip: () => "Choose which condition to assign an outfit for",
                    getValue: () => this.selectedCategoryByNpc[npcName],
                    setValue: value => this.selectedCategoryByNpc[npcName] = value,
                    choices: this.categories,
                    fieldId: $"{CategoryFieldIdPrefix}{npcName}"
                );

                gmcm.AddTextOption(
                    mod: this.ModManifest,
                    name: () => "Weather",
                    tooltip: () => "Narrow the choice above to one weather. Leave on Any to cover every weather.",
                    getValue: () => this.selectedWeatherByNpc[npcName],
                    setValue: value => this.selectedWeatherByNpc[npcName] = value,
                    choices: DropdownChoices.Weather,
                    formatChoice: DropdownChoices.Label,
                    fieldId: $"{WeatherFieldIdPrefix}{npcName}"
                );

                gmcm.AddTextOption(
                    mod: this.ModManifest,
                    name: () => "Where",
                    tooltip: () => "Narrow the choice above to indoors, outdoors, or one exact place. "
                        + "This is where the NPC is, not where you are. A named place wins over plain "
                        + "Indoor/Outdoor, which stays as the fallback when no exact place is set.",
                    getValue: () => this.selectedLocationByNpc[npcName],
                    setValue: value => this.selectedLocationByNpc[npcName] = value,
                    choices: whereChoices,
                    formatChoice: DropdownChoices.Label,
                    fieldId: $"{LocationFieldIdPrefix}{npcName}"
                );

                string CurrentCategory() => CategoryKey.Compose(
                    this.selectedCategoryByNpc[npcName],
                    this.selectedWeatherByNpc[npcName],
                    this.selectedLocationByNpc[npcName]);
                var previewGrid = new AppearancePreviewGrid(
                    this.Helper.GameContent, OutfitCards.FrameSizeOf(characters[npcName]), displayAppearances)
                {
                    // Through FindSaved, so a 1.0.1-era custom PNG Id still ticks its card.
                    GetPickedId = () => this.draft.Current.GetOverride(npcName, CurrentCategory()) is string saved
                        ? LocalAssetScanner.FindSaved(displayAppearances, saved)?.Id ?? saved
                        : null,
                    Pick = outfitId => this.draft.Current.SetSelectedOutfitId(npcName, CurrentCategory(), outfitId),
                    ClearPick = () => this.draft.Current.ClearOverride(npcName, CurrentCategory()),
                };

                gmcm.AddComplexOption(
                    mod: this.ModManifest,
                    name: () => "",
                    draw: (spriteBatch, position) => this.rows.Draw(previewGrid, spriteBatch, position),
                    height: () => previewGrid.Height,
                    fieldId: $"AppearanceGrid_{npcName}"
                );
            }

            this.Monitor.Log(
                $"Built GMCM list: {this.npcsOnPage.Count} characters, {appearanceCount} appearance entries "
                + $"({localOptions.Values.Sum(list => list.Count)} from local assets).",
                LogLevel.Info);
        }
    }
}

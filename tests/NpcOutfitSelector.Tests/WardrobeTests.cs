using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using StardewValley.GameData.Characters;

namespace NpcOutfitSelector.Tests
{
    internal static class WardrobeTests
    {
        public static void Run()
        {
            PicksStayInTheDraft();
            OtherConditionsAreKeptAndListed();
            EveryOldConfigSurvives();
            SearchFilters();
            MissingOutfitIsKept();
            ResetIsUndoable();
            UnreadableConfigIsNotReplaced();
            Labels();
            ModNames();
            SeasonTiles();
            Today();
            Cards();
            Scrolling();
            LayoutFits();
            LargeScreens();
        }

        private static void PicksStayInTheDraft()
        {
            Assert.Section("Wardrobe: one outfit per season, saved only by Save");
            using var file = new ConfigFile(@"{ ""SelectedOutfits"": { ""Haley"": { ""Spring"": ""pack.HaleyA"" } }, ""MenuHotkey"": ""F2"" }");
            WardrobeModel model = file.Open();
            Assert.Equal("opens on someone with a pick", model.Npc.Name, "Haley");
            Assert.Equal("nothing changed yet", model.HasUnsavedChanges, false);

            model.Pick("pack.HaleyB");
            Assert.Equal("a new pick replaces the old one", model.PickFor(model.Npc, "Spring").SavedId, "pack.HaleyB");
            Assert.Equal("and is unsaved", model.HasUnsavedChanges, true);
            Assert.Equal("the file is untouched", file.Picks("Haley"), "Spring=pack.HaleyA");

            model.Pick("pack.HaleyA");
            Assert.Equal("picking the old one again is no change", model.HasUnsavedChanges, false);

            model.SelectSeason("Winter");
            model.Pick("pack.HaleyB");
            Assert.Equal("saving works", model.Save(), true);
            Assert.Equal("the format is the same as before", file.Picks("Haley"), "Spring=pack.HaleyA, Winter=pack.HaleyB");
            Assert.Equal("the hotkey stays", (string)file.Json["MenuHotkey"], "F2");
            Assert.Equal("nothing unsaved is left", model.HasUnsavedChanges, false);

            model.ClearPick();
            Assert.Equal("clearing is a change", model.HasUnsavedChanges, true);
            Assert.Equal("a new window starts from the file", file.Open().PickFor(model.Npc, "Winter").SavedId, "pack.HaleyB");
        }

        private static void OtherConditionsAreKeptAndListed()
        {
            Assert.Section("Wardrobe: weather, place and festival picks are shown and never lost");
            using var file = new ConfigFile(@"{ ""SelectedOutfits"": { ""Haley"": {
                    ""Luau"": ""pack.HaleyA"", ""spring"": ""pack.HaleyA"", ""Spring::Weather_Raining"": ""pack.HaleyB"",
                    ""Spring::Where_Beach"": null, ""Weather_Snowing"": ""pack.HaleyB"" } }, ""Unknown"": 5 }");
            WardrobeModel model = file.Open();
            SeasonPick spring = model.PickFor(model.Npc, "Spring");
            Assert.Equal("a key in lower case is the season's pick", spring.SavedId, "pack.HaleyA");
            Assert.Equal("one narrower pick, not counting the empty one", string.Join("; ", spring.NarrowerPicks), "raining");
            Assert.Equal("the open season's first", string.Join("; ", model.OtherConditions()), "Spring, raining; Luau; Any day, snowing");
            Assert.Equal("a season without any", model.PickFor(model.Npc, "Fall").NarrowerPicks.Count, 0);

            model.Pick("pack.HaleyB");
            model.Save();
            Assert.Equal("only the season changed", file.Picks("Haley"),
                "Luau=pack.HaleyA, spring=pack.HaleyB, Spring::Weather_Raining=pack.HaleyB, Spring::Where_Beach=, Weather_Snowing=pack.HaleyB");
            Assert.Equal("unknown fields stay", (int)file.Json["Unknown"], 5);

            model.ClearPick();
            model.Save();
            Assert.Equal("clearing the season keeps its narrower pick", model.PickFor(model.Npc, "Spring").NarrowerPicks.Count, 1);
        }

        private static void EveryOldConfigSurvives()
        {
            Assert.Section("Wardrobe: editing one season changes nothing else in configs of every version");
            foreach (string fixture in Directory.GetFiles(ConfigFileTests.FixturePath("."), "config-*.json").OrderBy(path => path))
            {
                string name = Path.GetFileName(fixture);
                using var file = new ConfigFile(File.ReadAllText(fixture));
                WardrobeModel model = file.Open();
                if (file.Store.LoadError is not null)
                {
                    Assert.Note($"{name} can't be read, skipped");
                    continue;
                }

                HashSet<string> before = AllPicks(file.Store.Config);
                Assert.Equal($"{name}: opening changes nothing", model.HasUnsavedChanges, false);
                model.SelectNpc(new NpcOutfits("Zz New", new CharacterData(), new List<CharacterAppearanceData>()));
                model.SelectSeason("Fall");
                model.Pick("pack.New");
                Assert.Equal($"{name}: saves", model.Save(), true);

                file.Store.Reload();
                HashSet<string> after = AllPicks(file.Store.Config);
                before.Add("Zz New/Fall=pack.New");
                Assert.Equal($"{name}: only the new pick was added", after.SetEquals(before), true);
            }
        }

        private static void SearchFilters()
        {
            Assert.Section("Wardrobe: search");
            using var file = new ConfigFile("{}");
            WardrobeModel model = file.Open();
            Assert.Equal("opens on the first character when nobody has a pick", model.Npc.Name, "Abigail");
            model.Search = " HAL ";
            Assert.Equal("finds by part of the name", string.Join(", ", model.VisibleNpcs.Select(npc => npc.Name)), "Haley");
            Assert.Equal("the open character stays", model.Npc.Name, "Abigail");
            model.Search = "xyz";
            Assert.Equal("nobody", model.VisibleNpcs.Count, 0);
            model.Search = null;
            Assert.Equal("empty shows everyone", model.VisibleNpcs.Count, 2);
        }

        private static void MissingOutfitIsKept()
        {
            Assert.Section("Wardrobe: a pick from a pack that isn't installed");
            using var file = new ConfigFile(@"{ ""SelectedOutfits"": { ""Haley"": { ""Spring"": ""gone.Dress"" } } }");
            WardrobeModel model = file.Open();
            SeasonPick pick = model.PickFor(model.Npc, "Spring");
            Assert.Equal("its id is shown", pick.SavedId, "gone.Dress");
            Assert.Equal("without an outfit", pick.Outfit is null, true);
            model.SelectSeason("Fall");
            model.Pick("pack.HaleyA");
            model.Save();
            Assert.Equal("saving keeps it", file.Picks("Haley"), "Spring=gone.Dress, Fall=pack.HaleyA");
        }

        private static void ResetIsUndoable()
        {
            Assert.Section("Wardrobe: Reset");
            using var file = new ConfigFile(@"{ ""SelectedOutfits"": { ""Abigail"": { ""Fall"": ""pack.X"" }, ""Haley"": { ""Spring"": ""pack.HaleyA"", ""Luau"": ""pack.HaleyB"" } } }");
            WardrobeModel model = file.Open();
            model.SelectNpc(model.VisibleNpcs.Single(npc => npc.Name == "Haley"));
            Assert.Equal("there is something to reset", model.CanReset, true);
            model.Reset();
            Assert.Equal("every condition is cleared", model.OtherConditions().Count, 0);
            Assert.Equal("then there isn't", model.CanReset, false);
            Assert.Equal("the file keeps them until Save", file.Picks("Haley"), "Spring=pack.HaleyA, Luau=pack.HaleyB");
            model.Save();
            Assert.Equal("others aren't touched", file.Picks("Abigail"), "Fall=pack.X");
            Assert.Equal("Haley is gone from the file", file.Json["SelectedOutfits"]["Haley"] is null, true);
        }

        private static void UnreadableConfigIsNotReplaced()
        {
            Assert.Section("Wardrobe: a config.json with a mistake");
            const string broken = "{ \"SelectedOutfits\": { ";
            using var file = new ConfigFile(broken);
            WardrobeModel model = file.Open();
            model.Pick("pack.HaleyA");
            Assert.Equal("isn't saved over", model.Save(), false);
            Assert.Equal("and stays as it was", file.Text, broken);
            Assert.Equal("there is a notice", SavedPicks.NoticeFor(file.Store) is not null, true);
        }

        private static void Labels()
        {
            Assert.Section("Wardrobe: short outfit names");
            Assert.Equal("a pack's id", OutfitLabels.Short("Author.Pack.HaleyIceFestival", "Haley"), "Ice Festival");
            Assert.Equal("underscores", OutfitLabels.Short("Author.Pack_Haley_Spring", "Haley"), "Pack Haley Spring");
            Assert.Equal("only the name", OutfitLabels.Short("Author.Haley", "Haley"), "Haley");
            Assert.Equal("no dots", OutfitLabels.Short("Default", "Haley"), "Default");
            Assert.Equal("a dot at the end", OutfitLabels.Short("Author.Dress.", "Haley"), "Dress");
            Assert.Equal("only dots", OutfitLabels.Short("...", "Haley"), "...");
            Assert.Equal("an own PNG", OutfitLabels.Short("LocalAsset::Haley::Spring::Spring_red_dress", "Haley"), "Spring red dress");
            Assert.Equal("no id", OutfitLabels.Short(null, "Haley"), "(no id)");
            Assert.Equal("weather and place", OutfitLabels.Condition("Fall::Weather_GreenRain::Where_BusStop"), "Fall, green rain, at Bus Stop");
            Assert.Equal("indoors", OutfitLabels.Condition("Winter::Where_indoor"), "Winter, indoors");
            Assert.Equal("short enough", OutfitLabels.Fit("Spring", 6, text => text.Length), "Spring");
            Assert.Equal("too long", OutfitLabels.Fit("Spring dress", 10, text => text.Length), "Spring...");
            Assert.Equal("no room at all", OutfitLabels.Fit("Spring", 2, text => text.Length), "");
        }

        private static void ModNames()
        {
            Assert.Section("Wardrobe: which mod an outfit is from");
            var mods = new List<(string, string)> { ("Author.Pack", "Pack"), ("Author.Pack.Extra", "Extra"), ("Author", "Short") };
            Assert.Equal("the id's start", OutfitLabels.ModOf("Author.Pack.HaleyFall", mods), "Pack");
            Assert.Equal("the longest match wins", OutfitLabels.ModOf("author.pack.extra_Haley", mods), "Extra");
            Assert.Equal("only whole parts match", OutfitLabels.ModOf("Author.Package.Haley", mods), "Short");
            Assert.Equal("unknown", OutfitLabels.ModOf("Default", mods), null);
            Assert.Equal("the bare mod id isn't an outfit of it", OutfitLabels.ModOf("Author.Pack", mods), "Short");
        }

        private static void SeasonTiles()
        {
            Assert.Section("Wardrobe: what a season tile says");
            string Status(string savedId, bool installed, bool fits, params string[] narrower) =>
                OutfitLabels.SeasonStatus(new SeasonPick(savedId, IsRandom: false, new[] { installed ? Outfit(savedId) : null }.Where(outfit => outfit is not null).ToList(), MissingCount: 0, narrower), _ => fits);
            Assert.Equal("nothing", Status(null, false, true), "Not set");
            Assert.Equal("picked", Status("a", true, true), "Picked");
            Assert.Equal("not installed", Status("a", false, true, "indoors"), "Missing");
            Assert.Equal("picked and one more", Status("a", true, true, "indoors"), "+ indoors");
            Assert.Equal("one condition only", Status(null, false, true, "indoors"), "Only indoors");
            Assert.Equal("too long to name", Status(null, false, false, "snowing, outdoors"), "Only 1 condition");
            Assert.Equal("several", Status("a", true, true, "indoors", "raining"), "+ 2 conditions");
        }

        private static void Today()
        {
            Assert.Section("Wardrobe: what the NPC wears today and why");
            var config = new ModConfig();
            config.SetSelectedOutfitId("Haley", "Spring::Weather_Raining", "pack.HaleyB");
            var picks = new TodaysPicks(config, new OutfitPools(), Day: null);
            NpcOutfits haley = Npcs()[1];
            Assert.Equal("the game leaves it empty", TodayOutfit.From(null, haley, picks), new TodayOutfit("Default", "The character's normal look."));
            Assert.Equal("a pack's own entry", TodayOutfit.From("pack.HaleyA", haley, picks), new TodayOutfit("A", "Chosen by the game or an outfit mod."));

            var data = new Dictionary<string, CharacterData> { ["Haley"] = haley.Data };
            haley.Data.Appearance = haley.Outfits.Skip(1).ToList();
            ForcedEntries.Apply(data, config, new Dictionary<string, List<CharacterAppearanceData>>());
            Assert.Equal("the player's pick, by the id the game gets",
                TodayOutfit.From(haley.Data.Appearance[0].Id, haley, picks), new TodayOutfit("B", "Your pick for Spring, raining."));
        }

        private static void Cards()
        {
            Assert.Section("Wardrobe: cards, this season's first");
            var outfits = new List<CharacterAppearanceData>
            {
                Outfit("Default"), Outfit("pack.Fall", "SEASON Fall"), Outfit("pack.Spring", "SEASON Spring"), Outfit("pack.Any"), new() { Id = "pack.NoSprite" },
            };
            WardrobeCards cards = WardrobeCards.LayOut(outfits, "Spring", width: 160);
            Assert.Equal("order", string.Join(", ", cards.Cards.Select(card => card.Outfit?.Id ?? "(no pick)")),
                "(no pick), Default, pack.Spring, pack.Fall, pack.Any");
            Assert.Equal("headers", string.Join(", ", cards.Headers.Select(header => header.Text)), "For Spring, Other outfits");
            Assert.Equal("two fit in a row, the third wraps", cards.Cards[2].Bounds, new Rectangle(0, 224, 76, 174));
            Assert.Equal("the checkbox is under the character", cards.Cards.All(card =>
                card.Preview.Bottom < card.RadioButton.Top && card.Bounds.Contains(card.Preview) && card.Bounds.Contains(card.RadioButton)
                && card.Preview.Center.X == card.RadioButton.Center.X), true);
            Assert.Equal("the last card ends inside the height", cards.Cards.Max(card => card.Bounds.Bottom) <= cards.Height, true);
            Assert.Equal("cards don't overlap",
                cards.Cards.Any(a => cards.Cards.Any(b => a != b && a.Bounds.Intersects(b.Bounds))), false);
            Assert.Equal("a season's outfits all in one group", WardrobeCards.LayOut(outfits.Take(1), "Spring", 160).Headers.Count, 1);
            Assert.Equal("one column when there's no room", WardrobeCards.LayOut(outfits, "Spring", 50).Cards.All(card => card.Bounds.X == 0), true);
        }

        private static void Scrolling()
        {
            Assert.Section("Wardrobe: scrolling");
            var area = new ScrollArea();
            var track = new Rectangle(0, 100, 24, 200);
            area.Resize(new Rectangle(0, 100, 50, 200), 150);
            area.ScrollBy(50);
            Assert.Equal("content that fits doesn't scroll", area.Offset, 0);
            area.Resize(new Rectangle(0, 100, 50, 200), 1000);
            area.ScrollBy(5000);
            Assert.Equal("stops at the end", area.Offset, 800);
            Assert.Equal("the thumb is at the bottom", area.ThumbIn(track).Bottom, 300);
            area.DragTo(0, track);
            Assert.Equal("dragging above the track goes to the top", area.Offset, 0);
            area.DragTo(200, track);
            Assert.Equal("the middle is the middle", area.Offset, 400);
            area.Reveal(900, 72);
            Assert.Equal("a row below comes into view", area.Offset, 772);
            area.Reveal(100, 72);
            Assert.Equal("and one above", area.Offset, 100);
            area.ScrollTo(800);
            area.Resize(new Rectangle(0, 100, 50, 200), 300);
            Assert.Equal("shorter content pulls it back", area.Offset, 100);
        }

        private static void LayoutFits()
        {
            Assert.Section("Wardrobe: the window fits the screen at every UI scale");
            foreach ((int width, int height, bool showsWholeCard) in new[]
                { (3840, 2160, true), (2560, 1440, true), (1920, 1080, true), (1280, 720, true), (1707, 960, true), (1024, 576, true), (853, 480, false) })
            {
                WardrobeLayout layout = WardrobeLayout.For(width, height);
                Rectangle[] parts = layout.SeasonTiles
                    .Concat(new[] { layout.Search, layout.NpcList, layout.NpcTrack, layout.Today, layout.Heading, layout.SameButton, layout.RandomButton, layout.OtherPicks, layout.Cards, layout.CardTrack, layout.Footer })
                    .ToArray();
                string size = $"{width}x{height}";
                Assert.Equal($"{size}: on screen", new Rectangle(0, 0, width, height).Contains(layout.Window), true);
                Assert.Equal($"{size}: everything inside the window", parts.All(part => layout.Window.Contains(part)), true);
                Assert.Equal($"{size}: nothing overlaps", parts.Where((a, i) => parts.Skip(i + 1).Any(b => a.Intersects(b))).Any(), false);
                Assert.Equal($"{size}: a whole card shows", layout.Cards.Height >= WardrobeCards.HeaderHeight + WardrobeCards.CardHeight, showsWholeCard);
            }
        }

        private static void LargeScreens()
        {
            Assert.Section("Wardrobe: the window grows with the screen");
            Assert.Equal("1080p stays as it was", WardrobeLayout.For(1920, 1080).Window.Size, new Point(1248, 900));
            Assert.Equal("1440p", WardrobeLayout.For(2560, 1440).Window.Size, new Point(1664, 1152));
            Assert.Equal("4K stops at a readable size", WardrobeLayout.For(3840, 2160).Window.Size, new Point(2000, 1500));
        }

        private static HashSet<string> AllPicks(ModConfig config) =>
            config.SelectedOutfits.SelectMany(npc => npc.Value.Select(pick => $"{npc.Key}/{pick.Key}={pick.Value}")).ToHashSet();

        private static List<NpcOutfits> Npcs() => new()
        {
            new("Abigail", new CharacterData(), new() { Outfit("Default"), Outfit("pack.X") }),
            new("Haley", new CharacterData(), new() { Outfit("Default"), Outfit("pack.HaleyA"), Outfit("pack.HaleyB") }),
        };

        private static CharacterAppearanceData Outfit(string id, string condition = null) =>
            new() { Id = id, Sprite = "Characters/" + id, Portrait = "Portraits/" + id, Condition = condition };

        private sealed class ConfigFile : System.IDisposable
        {
            private readonly TempFolder folder = new();
            private readonly FakeDataHelper data;

            public ConfigFile(string json)
            {
                this.data = new FakeDataHelper(this.folder.Path);
                File.WriteAllText(this.data.FullPath(ConfigStore.FileName), json);
                this.Store = new ConfigStore(this.data, this.folder.Path, new FakeMonitor());
            }

            public ConfigStore Store { get; }

            public string Text => File.ReadAllText(this.data.FullPath(ConfigStore.FileName));

            public JObject Json => JObject.Parse(this.Text);

            public WardrobeModel Open()
            {
                this.Store.Reload();
                return new WardrobeModel(this.Store, Npcs(), "Spring");
            }

            public string Picks(string npcName) =>
                string.Join(", ", ((JObject)this.Json["SelectedOutfits"][npcName]).Properties().Select(pick => $"{pick.Name}={pick.Value}"));

            public void Dispose() => this.folder.Dispose();
        }
    }
}

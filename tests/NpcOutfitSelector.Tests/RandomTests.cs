using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NpcOutfitSelector.Compat;
using StardewValley.GameData.Characters;

namespace NpcOutfitSelector.Tests
{
    internal static class RandomTests
    {
        private const ulong SaveId = 452004896;
        private const int Year = 112;

        private static readonly string[] Ids = { "pack.A", "pack.B", "pack.C", "pack.D", "pack.E" };

        public static void Run()
        {
            PicksAreStable();
            NoRepeats();
            EveryOutfitGetsItsTurn();
            TurningOnAndOff();
            TickingChangesOnlyTheList();
            SavedTogether();
            WithoutAFileNothingChanges();
            OlderVersionsSeeOnePick();
            AnotherPickWins();
            OldPageKeepsOtherLists();
            ResetClearsLists();
            MissingOutfits();
            BadFilesAreLeftAlone();
            OneFileOnly();
            NarrowerSlots();
            EverySlotWorks();
            Labels();
        }

        private static void PicksAreStable()
        {
            Assert.Section("Random: the same day always gives the same outfit");
            string Month(string npc, ulong save, IEnumerable<string> ids) =>
                string.Join("", Enumerable.Range(0, 28).Select(day => DailyPick.ForSeason($"{save}|{npc}", new GameDay(save, day), _ => ids)[^1]));
            string haley = Month("Haley", SaveId, Ids);
            Assert.Equal("fixed forever: changing it would change players' outfits", haley, Expected);
            Assert.Equal("the order of ticking doesn't matter", Month("Haley", SaveId, Ids.Reverse()), haley);
            Assert.Equal("another character has another order", Month("Alex", SaveId, Ids) != haley, true);
            Assert.Equal("so does another save", Month("Haley", SaveId + 1, Ids) != haley, true);
        }

        private const string Expected = "AECDBACDBEABEDCEABDCBCDEADCB";

        private static void NoRepeats()
        {
            Assert.Section("Random: never the same outfit two days in a row, also from season to season");
            var seasons = new Dictionary<string, string[]>[]
            {
                AllYear(Ids), AllYear(Ids[..4]), AllYear(Ids[..3]), AllYear(Ids[..2]),
                new() { ["Spring"] = Ids[..2], ["Summer"] = Ids[1..3], ["Fall"] = Ids[..3], ["Winter"] = new[] { "pack.A" } },
                new() { ["Spring"] = new[] { "pack.B" }, ["Summer"] = Ids[..2], ["Fall"] = Array.Empty<string>(), ["Winter"] = Ids },
            };
            foreach (Dictionary<string, string[]> lists in seasons)
            {
                int repeats = 0;
                int outside = 0;
                foreach (string npc in new[] { "Haley", "Alex", "Emily", "Sam", "Leah" })
                {
                    string before = null;
                    for (int day = 0; day < 5 * Year; day++)
                    {
                        var today = new GameDay(SaveId, day);
                        string[] list = lists[today.Season];
                        string outfit = DailyPick.ForSeason(npc, today, season => lists[season]);
                        outside += list.Length == 0 ? (outfit is null ? 0 : 1) : list.Contains(outfit) ? 0 : 1;
                        repeats += list.Length > 1 && outfit == before ? 1 : 0;
                        before = outfit;
                    }
                }
                string name = string.Join("/", lists.Values.Select(list => list.Length));
                Assert.Equal($"{name} outfits, 5 years: repeats", repeats, 0);
                Assert.Equal($"{name} outfits, 5 years: always from the season's list", outside, 0);
            }
            int anyDay = Enumerable.Range(1, 1000).Count(day =>
                DailyPick.ForAnyDay("x", new GameDay(1, day), Ids[..3]) == DailyPick.ForAnyDay("x", new GameDay(1, day - 1), Ids[..3]));
            Assert.Equal("a slot that isn't a season", anyDay, 0);
        }

        private static void EveryOutfitGetsItsTurn()
        {
            Assert.Section("Random: outfits are spread evenly");
            foreach (int count in new[] { 2, 3, 5 })
            {
                List<string> worn = Enumerable.Range(0, 10 * Year).Select(day => DailyPick.ForSeason("Haley", new GameDay(SaveId, day), _ => Ids[..count])).ToList();
                double fair = worn.Count / (double)count;
                Assert.Equal($"{count} outfits: each within 5% of its share", worn.GroupBy(id => id).All(group => Math.Abs(group.Count() - fair) < fair * 0.05), true);
                Assert.Equal($"{count} outfits: all of them", worn.Distinct().Count(), count);
            }
            Assert.Equal("the first day differs between characters",
                Enumerable.Range(0, 40).Select(i => DailyPick.ForSeason($"Npc{i}", new GameDay(SaveId, 0), _ => Ids)).Distinct().Count(), 5);
            Assert.Equal("one outfit is worn every day", DailyPick.ForSeason("Haley", new GameDay(SaveId, 60), _ => Ids[..1]), "pack.A");
            Assert.Equal("an empty list gives nothing", DailyPick.ForSeason("Haley", new GameDay(SaveId, 60), _ => Array.Empty<string>()), null);
        }

        private static void TurningOnAndOff()
        {
            Assert.Section("Random: the switch");
            using var files = new Files(@"{ ""SelectedOutfits"": { ""Haley"": { ""Spring"": ""pack.A"" } } }");
            WardrobeModel model = files.Open();
            Assert.Equal("off by default", model.IsRandom, false);
            model.SetRandom(true);
            Assert.Equal("on", model.IsRandom, true);
            Assert.Equal("starts with the outfit already picked", files.Ticked(model), "pack.A");
            model.SetRandom(false);
            Assert.Equal("on and off again is no change", model.HasUnsavedChanges, false);

            model.SetRandom(true);
            model.Pick("pack.B");
            model.Pick("pack.C");
            model.SelectSeason("Summer");
            Assert.Equal("only this season", model.IsRandom, false);
            model.SelectSeason("Spring");
            model.SetRandom(false);
            Assert.Equal("off: one outfit again", files.Ticked(model), "pack.A");
            model.Save();
            Assert.Equal("the list is hidden, not lost", files.Pool("Haley", "Spring"), "False pack.A: pack.A, pack.B, pack.C");

            model = files.Open();
            Assert.Equal("still off", model.IsRandom, false);
            model.Pick("pack.D");
            model.SetRandom(true);
            Assert.Equal("on: the list is back, with today's single pick", files.Ticked(model), "pack.A, pack.B, pack.C, pack.D");
        }

        private static void TickingChangesOnlyTheList()
        {
            Assert.Section("Random: ticking");
            using var files = new Files("{}");
            WardrobeModel model = files.Open();
            model.SetRandom(true);
            Assert.Equal("nothing ticked is no pick", model.PickFor(model.Npc, "Spring").SavedId, null);
            Assert.Equal("random stays on", model.IsRandom, true);
            model.Pick("pack.B");
            model.Pick("pack.C");
            Assert.Equal("config.json gets the first", model.PickFor(model.Npc, "Spring").SavedId, "pack.B");
            model.Pick("pack.B");
            Assert.Equal("unticking it moves on to the next", model.PickFor(model.Npc, "Spring").SavedId, "pack.C");
            model.Pick("pack.C");
            Assert.Equal("all unticked", files.Ticked(model), "");
            Assert.Equal("random is still on", model.IsRandom, true);
            model.Pick("pack.B");
            model.Pick("pack.D");
            model.ClearPick();
            Assert.Equal("No pick unticks everything", files.Ticked(model), "");
            Assert.Equal("and keeps the switch", model.IsRandom, true);
        }

        private static void SavedTogether()
        {
            Assert.Section("Random: saving and reading back");
            using var files = new Files(@"{ ""SelectedOutfits"": { ""Haley"": { ""Luau"": ""pack.E"" } } }");
            WardrobeModel model = files.Open();
            model.SetRandom(true);
            model.Pick("pack.B");
            model.Pick("pack.A");
            Assert.Equal("no file before Save", files.HasPools, false);
            Assert.Equal("unsaved", model.HasUnsavedChanges, true);
            Assert.Equal("saves", model.Save(), true);
            Assert.Equal("nothing unsaved is left", model.HasUnsavedChanges, false);
            Assert.Equal("config.json has one ordinary pick", files.Picks("Haley"), "Luau=pack.E, Spring=pack.B");
            Assert.Equal("the list", files.Pool("Haley", "Spring"), "True pack.B: pack.B, pack.A");
            Assert.Equal("the format version", (int)files.Pools["FormatVersion"], 1);
            Assert.Equal("no temporary file is left", File.Exists(files.PathOf(PoolStore.FileName + ".tmp")), false);

            model = files.Open();
            Assert.Equal("read back", files.Ticked(model), "pack.B, pack.A");
            Assert.Equal("opening changes nothing", model.HasUnsavedChanges, false);

            JObject json = files.Pools;
            json["Future"] = 7;
            json["Pools"]["Haley"]["Spring"]["Weights"] = new JArray(1, 2);
            json["Pools"]["Haley"]["Winter::Weather_Snowing"] = JObject.Parse(@"{ ""Random"": true, ""Anchor"": null, ""Outfits"": [ ""pack.A"" ] }");
            File.WriteAllText(files.PathOf(PoolStore.FileName), json.ToString());
            model = files.Open();
            model.Pick("pack.C");
            model.Save();
            Assert.Equal("fields it doesn't know stay", (int)files.Pools["Future"], 7);
            Assert.Equal("in a list too", files.Pools["Pools"]["Haley"]["Spring"]["Weights"].Count(), 2);
            Assert.Equal("and lists this window doesn't show", files.Pool("Haley", "Winter::Weather_Snowing"), "True : pack.A");
            Assert.Equal("an earlier copy", File.Exists(files.PathOf(PoolStore.BackupFileName)), true);
        }

        private static void WithoutAFileNothingChanges()
        {
            Assert.Section("Random: without lists, every known config gives exactly what it did");
            string root = Path.Combine(AppContext.BaseDirectory, "fixtures");
            string[] configs = Directory.GetFiles(root, "config-*.json")
                .Concat(Directory.GetFiles(Path.Combine(root, "generated"), "gen-*.json", SearchOption.AllDirectories)).ToArray();
            int different = 0;
            int written = 0;
            foreach (string config in configs)
            {
                using var files = new Files(File.ReadAllText(config));
                files.Store.Reload();
                Dictionary<string, CharacterData> before = CompatScenario.Characters();
                Dictionary<string, CharacterData> after = CompatScenario.Characters();
                ForcedEntries.Apply(before, files.Store.Config, CompatScenario.LocalAssets());
                ForcedEntries.Apply(after, files.Store.Config, CompatScenario.LocalAssets(), files.On(40));
                different += CompatScenario.Describe(before).SequenceEqual(CompatScenario.Describe(after)) ? 0 : 1;
                new ConfigDraft(files.Store).Save();
                written += files.HasPools ? 1 : 0;
            }
            Assert.Note($"{configs.Length} configs");
            Assert.Equal("some were found", configs.Length > 100, true);
            Assert.Equal("different", different, 0);
            Assert.Equal("a list file appeared", written, 0);
        }

        private static void OlderVersionsSeeOnePick()
        {
            Assert.Section("Random: config.json is what an ordinary pick would have written, for configs of every version");
            foreach (string fixture in Directory.GetFiles(ConfigFileTests.FixturePath("."), "config-*.json").OrderBy(path => path))
            {
                using var random = new Files(File.ReadAllText(fixture));
                using var plain = new Files(File.ReadAllText(fixture));
                WardrobeModel model = random.Open();
                WardrobeModel other = plain.Open();
                if (random.Store.LoadError is not null)
                {
                    continue;
                }
                foreach (WardrobeModel each in new[] { model, other })
                {
                    each.SelectSeason("Fall");
                    each.ClearPick();
                }
                model.SetRandom(true);
                model.Pick("pack.C");
                model.Pick("pack.D");
                other.Pick("pack.C");
                model.Save();
                other.Save();
                Assert.Equal(Path.GetFileName(fixture), random.ConfigText, plain.ConfigText);
            }
        }

        private static void AnotherPickWins()
        {
            Assert.Section("Random: a pick changed by an older version or by hand wins");
            using var files = Files.WithList();
            string withList = files.ConfigText;
            Assert.Equal("the list decides", string.Join(",", Enumerable.Range(0, 28).Select(files.Worn).Distinct().OrderBy(id => id)), "pack.A,pack.B,pack.C");

            files.WriteConfig(withList.Replace("pack.A", "pack.D"));
            WardrobeModel model = files.Open();
            Assert.Equal("random is off", model.IsRandom, false);
            Assert.Equal("every day", string.Join(",", Enumerable.Range(0, 28).Select(files.Worn).Distinct()), "pack.D");
            Assert.Equal("opening isn't a change", model.HasUnsavedChanges, false);

            model.Pick("pack.A");
            Assert.Equal("picking the list's outfit doesn't bring it back", model.IsRandom, false);
            model.Save();
            Assert.Equal("after saving either", string.Join(",", Enumerable.Range(0, 28).Select(files.Worn).Distinct()), "pack.A");
            Assert.Equal("the list is kept hidden", files.Pool("Haley", "Spring"), "False pack.A: pack.A, pack.B, pack.C");

            using var cleared = Files.WithList();
            cleared.WriteConfig("{}");
            cleared.Open();
            Assert.Equal("a cleared pick is no pick", cleared.Worn(3), "none");

            using var untouched = Files.WithList();
            untouched.WriteConfig(untouched.ConfigText.Replace("\"MenuHotkey\"", "\"Extra\": 1, \"MenuHotkey\""));
            Assert.Equal("another change in config.json doesn't matter", untouched.Open().IsRandom, true);
        }

        private static void OldPageKeepsOtherLists()
        {
            Assert.Section("Random: saving from the old page");
            using var files = Files.WithList();
            var page = new ConfigDraft(files.Store);
            page.Reload();
            page.Current.SetSelectedOutfitId("Haley", "Winter", "pack.D");
            page.Current.SetSelectedOutfitId("Abigail", "Spring", "pack.D");
            string before = files.PoolText;
            Assert.Equal("saves", page.Save(), true);
            Assert.Equal("the lists aren't touched", files.PoolText, before);
            Assert.Equal("and still apply", files.Open().IsRandom, true);

            page.Reload();
            page.Current.SetSelectedOutfitId("Haley", "Spring", "pack.D");
            page.Save();
            page.Reload();
            page.Current.SetSelectedOutfitId("Haley", "Spring", "pack.A");
            page.Save();
            Assert.Equal("a pick made there turns random off for its season, for good", files.Open().IsRandom, false);
            Assert.Equal("the list is kept hidden", files.Pool("Haley", "Spring"), "False pack.A: pack.A, pack.B, pack.C");

            using var hotkey = Files.WithList();
            var keybinds = new ConfigDraft(hotkey.Store);
            keybinds.Reload();
            keybinds.SaveHotkeyOnly();
            Assert.Equal("saving only the hotkey keeps the list", hotkey.Open().IsRandom, true);
        }

        private static void ResetClearsLists()
        {
            Assert.Section("Random: Reset and Default");
            using var files = Files.WithList();
            WardrobeModel model = files.Open();
            model.Reset();
            Assert.Equal("random is off", model.IsRandom, false);
            Assert.Equal("nothing to reset now", model.CanReset, false);
            Assert.Equal("the file keeps it until Save", files.Pool("Haley", "Spring").StartsWith("True"), true);
            Assert.Equal("Cancel brings it back", files.Open().IsRandom, true);
            model.Save();
            Assert.Equal("then it's gone", files.Pools["Pools"]["Haley"] is null, true);
            model.SetRandom(true);
            Assert.Equal("and doesn't return", files.Ticked(model), "");

            using var hidden = Files.WithList();
            model = hidden.Open();
            model.SetRandom(false);
            model.ClearPick();
            Assert.Equal("a hidden list can be reset too", model.CanReset, true);

            using var all = Files.WithList();
            var page = new ConfigDraft(all.Store);
            page.Reload();
            page.ResetToDefaults();
            page.Save();
            Assert.Equal("Default clears every list", all.Pools["Pools"].Count(), 0);
            Assert.Equal("with a copy", File.ReadAllText(all.PathOf(PoolStore.ResetBackupFileName)).Contains("pack.B"), true);
        }

        private static void MissingOutfits()
        {
            Assert.Section("Random: outfits from a pack that was removed");
            using var files = Files.WithList("pack.A", "gone.X", "pack.B");
            WardrobeModel model = files.Open();
            SeasonPick pick = model.PickFor(model.Npc, "Spring");
            Assert.Equal("the installed ones are used", string.Join(",", Enumerable.Range(0, 28).Select(files.Worn).Distinct().OrderBy(id => id)), "pack.A,pack.B");
            Assert.Equal("shown", pick.Outfits.Count, 2);
            Assert.Equal("the other is counted", pick.MissingCount, 1);
            model.Pick("pack.C");
            model.Save();
            Assert.Equal("and stays in the file", files.Pool("Haley", "Spring"), "True pack.A: pack.A, gone.X, pack.B, pack.C");

            using var anchor = Files.WithList("gone.X", "pack.B", "pack.C");
            Assert.Equal("the list works when config.json's own pick is the missing one", anchor.Worn(5) is "pack.B" or "pack.C", true);

            using var none = Files.WithList("gone.X", "gone.Y");
            Assert.Equal("none installed", none.Worn(5), "none");
        }

        private static void BadFilesAreLeftAlone()
        {
            Assert.Section("Random: a list file that can't be used");
            foreach ((string name, string text) in new[]
            {
                ("cut off", @"{ ""FormatVersion"": 1, ""Pools"": { ""Haley"": "),
                ("newer", @"{ ""FormatVersion"": 2, ""Pools"": { ""Haley"": { ""Spring"": { ""Random"": true, ""Anchor"": ""pack.A"", ""Outfits"": [ ""pack.B"" ] } } } }"),
                ("version isn't a number", @"{ ""FormatVersion"": ""one"" }"),
                ("a list in the wrong place", @"{ ""FormatVersion"": 1, ""Pools"": [] }"),
                ("a slot that's text", @"{ ""FormatVersion"": 1, ""Pools"": { ""Haley"": { ""Spring"": ""pack.A"" } } }"),
                ("outfits that aren't a list", @"{ ""FormatVersion"": 1, ""Pools"": { ""Haley"": { ""Spring"": { ""Random"": true, ""Outfits"": 5 } } } }"),
            })
            {
                using var files = new Files(@"{ ""SelectedOutfits"": { ""Haley"": { ""Spring"": ""pack.A"" } } }", text);
                WardrobeModel model = files.Open();
                Assert.Equal($"{name}: random can't be turned on", model.CanUseRandom, false);
                model.SetRandom(true);
                Assert.Equal($"{name}: it stays off", model.IsRandom, false);
                Assert.Equal($"{name}: the ordinary pick is worn", files.Worn(3), "pack.A");
                Assert.Equal($"{name}: there is a notice", SavedPicks.NoticeFor(files.Store)?.Contains(PoolStore.FileName), true);
                model.Pick("pack.D");
                Assert.Equal($"{name}: ordinary picks can be saved", model.Save(), true);
                model.Reset();
                model.Save();
                Assert.Equal($"{name}: the file is untouched", files.PoolText, text);
            }

            foreach ((string name, string text) in new[]
                { ("empty", ""), ("empty object", "{}"), ("nulls", @"{ ""Pools"": { ""Haley"": null, ""Alex"": { ""Fall"": null, ""Spring"": { ""Outfits"": [ null ] } } } }") })
            {
                using var files = new Files("{}", text);
                WardrobeModel model = files.Open();
                Assert.Equal($"{name}: works", model.CanUseRandom, true);
                model.SetRandom(true);
                model.Pick("pack.A");
                model.Pick("pack.B");
                Assert.Equal($"{name}: saves", model.Save(), true);
                Assert.Equal($"{name}: reads back", files.Open().IsRandom, true);
            }
        }

        private static void OneFileOnly()
        {
            Assert.Section("Random: when only one of the two files could be written");
            using (var files = Files.WithList())
            {
                WardrobeModel model = files.Open();
                model.Pick("pack.A");
                using (File.Open(files.PathOf(PoolStore.FileName), FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    Assert.Equal("lists locked: not saved", model.Save(), false);
                }
                Assert.Equal("the change is still there", model.HasUnsavedChanges, true);
                Assert.Equal("the changed pick is worn every day", string.Join(",", Enumerable.Range(0, 28).Select(files.Worn).Distinct()), "pack.B");
                Assert.Equal("a second Save finishes it", model.Save(), true);
                Assert.Equal("now random", files.Open().IsRandom, true);
                Assert.Equal("with the new list", files.Pool("Haley", "Spring"), "True pack.B: pack.B, pack.C");
            }
            using (var files = Files.WithList())
            {
                WardrobeModel model = files.Open();
                model.Reset();
                string before = files.PoolText;
                File.SetAttributes(files.PathOf(ConfigStore.FileName), FileAttributes.ReadOnly);
                Assert.Equal("config.json read-only: not saved", model.Save(), false);
                File.SetAttributes(files.PathOf(ConfigStore.FileName), FileAttributes.Normal);
                Assert.Equal("then the lists aren't written either", files.PoolText, before);
                Assert.Equal("everything still works as before", files.Open().IsRandom, true);
            }
        }

        private static void NarrowerSlots()
        {
            Assert.Section("Random: weather, places and festivals still win");
            using var files = Files.WithList();
            var page = new ConfigDraft(files.Store);
            page.Reload();
            page.Current.SetSelectedOutfitId("Haley", "Spring::Weather_Raining", "pack.E");
            page.Current.SetSelectedOutfitId("Haley", "Luau", "pack.D");
            page.Save();
            List<CharacterAppearanceData> forced = files.Forced(4);
            Assert.Equal("order", string.Join(", ", forced.OrderBy(entry => entry.Precedence).Select(entry => entry.Id.Split("Haley.")[1])),
                "Luau, Spring::Weather_Raining, Spring");
            Assert.Equal("their outfits don't change", string.Join(", ", forced.OrderBy(entry => entry.Precedence).Take(2).Select(entry => entry.Sprite)),
                "Characters/pack.D, Characters/pack.E");

            using var weather = new Files(
                @"{ ""SelectedOutfits"": { ""Haley"": { ""Spring::Weather_Raining"": ""pack.A"" } } }",
                @"{ ""FormatVersion"": 1, ""Pools"": { ""Haley"": { ""spring::weather_raining"": { ""Random"": true, ""Anchor"": ""pack.A"", ""Outfits"": [ ""pack.B"", ""pack.C"" ] } } } }");
            weather.Open();
            Assert.Equal("the format already works for such a slot",
                string.Join(",", Enumerable.Range(0, 9).Select(day => weather.Forced(day).Single().Sprite).Distinct().OrderBy(s => s)), "Characters/pack.B,Characters/pack.C");
        }

        private static void EverySlotWorks()
        {
            Assert.Section("Random: any condition with weather and place, not only seasons");
            string[] slots =
            {
                "Summer", "Summer::Weather_Raining", "Summer::Where_Indoor", "Winter::Weather_Snowing::Where_Outdoor", "Island", "Island::Where_Beach",
                "Luau", "Other", "Weather_Raining", "Event: SomeMod_Party", "My own condition::Where_Town",
            };
            using var files = new Files("{}");
            NpcOutfits haley = files.Open().VisibleNpcs.Single(npc => npc.Name == "Haley");
            var draft = new ConfigDraft(files.Store);
            draft.Reload();
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = new SlotDraft(draft, haley, slots[i]);
                slot.SetRandom(true);
                foreach (string id in Ids.Take(2 + (i % 4)))
                {
                    slot.Pick(id);
                }
            }
            Assert.Equal("saves", draft.Save(), true);

            files.Store.Reload();
            for (int i = 0; i < slots.Length; i++)
            {
                string key = CategoryKey.EffectiveKey(slots[i]);
                (int from, int days) = key == "Summer" ? (28, 28) : (0, Year);
                List<string> worn = Enumerable.Range(from, days).Select(day =>
                    files.Forced(day).Single(entry => entry.Id == $"{ForcedEntries.IdPrefix}Haley.{key}").Sprite).ToList();
                Assert.Equal($"{slots[i]}: every outfit, no repeats",
                    (worn.Distinct().Count(), worn.Zip(worn.Skip(1)).Count(pair => pair.First == pair.Second)), (2 + (i % 4), 0));
                Assert.Equal($"{slots[i]}: one pick in config.json", files.Store.Config.GetOverride("Haley", key), "pack.A");
            }

            var reopened = new ConfigDraft(files.Store);
            reopened.Reload();
            new SlotDraft(reopened, haley, "summer::weather_raining").SetRandom(false);
            reopened.Save();
            Assert.Equal("off for one slot, found in another spelling", files.Pool("Haley", "Summer::Weather_Raining").StartsWith("False"), true);
            Assert.Equal("the others stay on", files.Store.Pools.Current.All().Count(slot => slot.Pool.Random), slots.Length - 1);

            using var legacy = new Files(
                @"{ ""SelectedOutfits"": { ""Haley"": { ""Beach"": ""pack.A"" } } }",
                @"{ ""FormatVersion"": 1, ""Pools"": { ""Haley"": { ""Beach"": { ""Random"": true, ""Anchor"": ""pack.A"", ""Outfits"": [ ""pack.B"" ] } } } }");
            legacy.Store.Reload();
            Assert.Equal("the island's old name", new SlotDraft(new ConfigDraft(legacy.Store), haley, "Island").IsRandom,
                legacy.Store.Config.GetOverride("Haley", "Island") is not null);
        }

        private static void Labels()
        {
            Assert.Section("Random: what the window says");
            using var files = Files.WithList();
            WardrobeModel model = files.Open();
            Assert.Equal("the tile", OutfitLabels.SeasonStatus(model.PickFor(model.Npc, "Spring"), _ => true), "Random from 3");
            var today = TodayOutfit.From($"{ForcedEntries.IdPrefix}Haley.Spring", model.Npc, files.On(3));
            Assert.Equal("why", today.Reason, "Random from your 3 for Spring.");
            Assert.Equal("the name is the one worn", "pack." + today.Name, files.Worn(3));
            model.SetRandom(false);
            Assert.Equal("off", OutfitLabels.SeasonStatus(model.PickFor(model.Npc, "Spring"), _ => true), "Picked");
        }

        private static Dictionary<string, string[]> AllYear(string[] ids) => AppearanceConstants.Seasons.ToDictionary(season => season, _ => ids);

        private sealed class Files : IDisposable
        {
            private readonly TempFolder folder = new();

            public Files(string config, string pools = null)
            {
                this.WriteConfig(config);
                if (pools is not null)
                {
                    File.WriteAllText(this.PathOf(PoolStore.FileName), pools);
                }
                this.Store = new ConfigStore(new FakeDataHelper(this.folder.Path), this.folder.Path, new FakeMonitor());
            }

            public ConfigStore Store { get; }

            public bool HasPools => File.Exists(this.PathOf(PoolStore.FileName));

            public string ConfigText => File.ReadAllText(this.PathOf(ConfigStore.FileName));

            public string PoolText => File.ReadAllText(this.PathOf(PoolStore.FileName));

            public JObject Pools => JObject.Parse(this.PoolText);

            public static Files WithList(params string[] ids)
            {
                ids = ids.Length > 0 ? ids : Ids[..3];
                var files = new Files(
                    new JObject { ["SelectedOutfits"] = new JObject { ["Haley"] = new JObject { ["Spring"] = ids[0] } }, ["MenuHotkey"] = "F9" }.ToString(),
                    new JObject
                    {
                        ["FormatVersion"] = 1,
                        ["Pools"] = new JObject
                        {
                            ["Haley"] = new JObject { ["Spring"] = new JObject { ["Random"] = true, ["Anchor"] = ids[0], ["Outfits"] = new JArray(ids) } },
                        },
                    }.ToString());
                files.Store.Reload();
                return files;
            }

            public void WriteConfig(string text)
            {
                // An antivirus can still hold the file the mod just wrote.
                for (int attempt = 1; ; attempt++)
                {
                    try
                    {
                        File.WriteAllText(this.PathOf(ConfigStore.FileName), text);
                        return;
                    }
                    catch (IOException) when (attempt < 10)
                    {
                        System.Threading.Thread.Sleep(50);
                    }
                }
            }

            public string PathOf(string name) => Path.Combine(this.folder.Path, name);

            public WardrobeModel Open()
            {
                this.Store.Reload();
                var model = new WardrobeModel(this.Store, Npcs(), "Spring");
                model.SelectNpc(model.VisibleNpcs.Single(npc => npc.Name == "Haley"));
                return model;
            }

            public TodaysPicks On(int day) => new(this.Store.Config, this.Store.Pools.Current, new GameDay(SaveId, day));

            public List<CharacterAppearanceData> Forced(int day)
            {
                NpcOutfits haley = Npcs()[1];
                haley.Data.Appearance = haley.Outfits.Skip(1).ToList();
                ForcedEntries.Apply(
                    new Dictionary<string, CharacterData> { ["Haley"] = haley.Data }, this.Store.Config, new Dictionary<string, List<CharacterAppearanceData>>(), this.On(day));
                return haley.Data.Appearance.Where(entry => entry.Id.StartsWith(ForcedEntries.IdPrefix)).ToList();
            }

            public string Worn(int day) =>
                this.Forced(day).SingleOrDefault(entry => entry.Id.EndsWith(".Spring"))?.Sprite.Substring("Characters/".Length) ?? "none";

            public string Ticked(WardrobeModel model) => string.Join(", ", model.PickFor(model.Npc, model.Season).Outfits.Select(outfit => outfit.Id));

            public string Picks(string npcName) =>
                string.Join(", ", ((JObject)JObject.Parse(this.ConfigText)["SelectedOutfits"][npcName]).Properties().Select(pick => $"{pick.Name}={pick.Value}"));

            public string Pool(string npcName, string category)
            {
                JToken pool = this.Pools["Pools"][npcName][category];
                return $"{pool["Random"]} {pool["Anchor"]}: {string.Join(", ", pool["Outfits"])}";
            }

            public void Dispose() => this.folder.Dispose();

            private static List<NpcOutfits> Npcs() => new()
            {
                new("Abigail", new CharacterData(), Outfits()),
                new("Haley", new CharacterData(), Outfits()),
            };

            private static List<CharacterAppearanceData> Outfits() =>
                Ids.Prepend("Default").Select(id => new CharacterAppearanceData { Id = id, Sprite = "Characters/" + id, Portrait = "Portraits/" + id }).ToList();
        }
    }
}

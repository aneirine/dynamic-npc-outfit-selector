using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NpcOutfitSelector.Compat;
using StardewValley.GameData.Characters;

namespace NpcOutfitSelector.Tests
{
    // The released 1.1.1 as the reference, not a model of it. Every config in
    // fixtures/generated/old was run through the 1.1.1 sources by tests/Oracle-1.1.1, and what
    // that build handed the game is in expected-1.1.1.json. The current code has to hand the game
    // exactly the same, from the old file and from the file it saves (fixtures/generated/new),
    // and 1.1.1 reading that saved file has to as well (expected-1.1.1-on-new.json), so going
    // back to 1.1.1 after a save changes nothing either. The same again against the released
    // 1.1.2 (tests/Oracle-1.1.2), which also reads files this version saved after menu edits.
    internal static class CompatTests
    {
        private static string Dir => Path.Combine(AppContext.BaseDirectory, "fixtures", "generated");

        // Fixes announced in the 1.1.2 changelog: 1.1.1 silently dropped these picks. Each entry
        // is the line the current code adds that 1.1.1 didn't.
        private static readonly Dictionary<string, string[]> KnownFixes = new()
        {
            ["known-fix-101-png.json"] = new[]
            {
                "Haley: NpcOutfitSelector.Force.Haley.Winter | sprite Mods/NpcOutfitSelector/LocalAssets/assets/Characters/Winter_Snowing_Outdoor"
                + " | portrait (null) | season - | condition SEASON Winter | precedence -5000016 | weight 1 | in/out True/True | island False",
            },
        };

        public static void Run()
        {
            Assert.Section("Generated configs: the current code hands the game what the released 1.1.1 did, real ties settled");
            Dictionary<string, List<string>> expected = ReadExpected("expected-1.1.1.json");
            Dictionary<string, List<string>> expectedOnNew = ReadExpected("expected-1.1.1-on-new.json");
            string[] cases = Directory.GetFiles(Path.Combine(Dir, "old"), "*.json").Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal).ToArray();

            var oldFailures = new List<string>();
            var newFailures = new List<string>();
            var staleNew = new List<string>();
            var downgradeFailures = new List<string>();
            int entries = 0;

            foreach (string name in cases)
            {
                if (!expected.TryGetValue(name, out List<string> reference))
                {
                    oldFailures.Add($"{name}: no 1.1.1 result; rerun the oracle");
                    continue;
                }
                KnownFixes.TryGetValue(name, out string[] fixes);
                List<string> want = Patch(reference, fixes);
                entries += want.Count;

                (List<string> fromOld, JObject saved) = RunCurrent(Path.Combine(Dir, "old", name));
                Compare(name + " (old file)", fromOld, want, oldFailures, currentAgainstReleased: true);

                string newPath = Path.Combine(Dir, "new", name);
                if (!File.Exists(newPath) || !JToken.DeepEquals(ReadJson(newPath), saved))
                {
                    staleNew.Add(name);
                }
                else
                {
                    Compare(name + " (saved by this version)", RunCurrent(newPath).Described, want, newFailures, currentAgainstReleased: true);
                }

                if (!expectedOnNew.TryGetValue(name, out List<string> onNew))
                {
                    downgradeFailures.Add($"{name}: no 1.1.1 result for the saved file; rerun the oracle");
                }
                else
                {
                    Compare(name + " (saved by this version, read by 1.1.1)", Patch(onNew, fixes), want, downgradeFailures);
                }
            }

            Assert.Note($"{cases.Length} configs, {entries} Data/Characters entries compared line by line");
            Assert.Note($"real ties settled (1.1.3, P3-9): {settledEntries} entries left out in {settledConfigs.Count} comparisons");
            foreach (string label in settledConfigs.Take(40))
            {
                Assert.Note("    " + label);
            }
            Assert.Equal("every case has a 1.1.1 result", cases.Length > 0 && cases.All(expected.ContainsKey), true);
            Assert.Equal("old file: same as 1.1.1", Report(oldFailures), 0);
            Assert.Equal("fixtures/generated/new is what this version saves", string.Join(", ", staleNew), "");
            Assert.Equal("saved file: same as 1.1.1", Report(newFailures), 0);
            Assert.Equal("saved file read by 1.1.1: same as before", Report(downgradeFailures), 0);
            Assert.Equal("known fixes are the only differences", KnownFixes.Keys.All(cases.Contains), true);
            Assert.True("some generated configs do have real ties", settledConfigs.Count > 0);

            AgainstReleased112(cases);
        }

        // The released 1.1.2 (tests/Oracle-1.1.2, built from tag 1.1.2) on the same configs, on the
        // files this version saves (new/), and on files it saves after menu edits (edited/: one
        // character reset, a Winter and a Casual pick, a Spring pick cleared). 1.1.2 must read
        // every file this version writes, and give the same outfits, so going back to 1.1.2 is
        // safe; real ties are the one allowed difference, and only in this version's favour.
        private static void AgainstReleased112(string[] cases)
        {
            Assert.Section("Generated configs: the released 1.1.2 and this version, both ways");
            Dictionary<string, List<string>> on112 = ReadExpected("expected-1.1.2.json");
            Dictionary<string, List<string>> on112New = ReadExpected("expected-1.1.2-on-new.json");
            Dictionary<string, List<string>> on112Edited = ReadExpected("expected-1.1.2-on-edited.json");

            var sameAs112 = new List<string>();
            var downgradeSaved = new List<string>();
            var downgradeEdited = new List<string>();
            var staleEdited = new List<string>();
            var unreadBy112 = new List<string>();
            int settledBefore = settledConfigs.Count;

            foreach (string name in cases)
            {
                if (!on112.TryGetValue(name, out List<string> reference) || !on112New.TryGetValue(name, out List<string> onNew)
                    || !on112Edited.TryGetValue(name, out List<string> onEdited))
                {
                    sameAs112.Add($"{name}: no 1.1.2 result; rerun tests/Oracle-1.1.2");
                    continue;
                }

                Compare(name + " (old file, 1.1.2)", RunCurrent(Path.Combine(Dir, "old", name)).Described, reference, sameAs112, currentAgainstReleased: true);
                Compare(name + " (saved by this version, read by 1.1.2)", onNew, reference, downgradeSaved);

                string editedPath = Path.Combine(Dir, "edited", name);
                if (!File.Exists(editedPath) || !JToken.DeepEquals(ReadJson(editedPath), RunEdited(Path.Combine(Dir, "old", name))))
                {
                    staleEdited.Add(name);
                    continue;
                }
                if (onEdited.Any(line => line.StartsWith("LOAD ERROR", StringComparison.Ordinal)))
                {
                    unreadBy112.Add(name);
                }
                Compare(name + " (edited and saved by this version, read by 1.1.2)", RunCurrent(editedPath).Described, onEdited, downgradeEdited, currentAgainstReleased: true);
            }

            Assert.Note($"real ties settled against 1.1.2: {settledConfigs.Count - settledBefore} comparisons");
            Assert.Equal("old file: same as 1.1.2", Report(sameAs112), 0);
            Assert.Equal("saved file read by 1.1.2: same as before", Report(downgradeSaved), 0);
            Assert.Equal("fixtures/generated/edited is what this version writes", string.Join(", ", staleEdited), "");
            Assert.Equal("1.1.2 reads every edited file", string.Join(", ", unreadBy112), "");
            Assert.Equal("edited file: 1.1.2 gives the same outfits", Report(downgradeEdited), 0);
        }

        // The edits each file in edited/ went through, done the way the menu does them: on a copy
        // of the loaded config, handed to ConfigStore.Save. NPCs are taken in file order.
        internal static JObject RunEdited(string configPath)
        {
            using var folder = new TempFolder();
            var data = new FakeDataHelper(folder.Path);
            File.Copy(configPath, data.FullPath(ConfigStore.FileName));
            var store = new ConfigStore(data, folder.Path, new FakeMonitor());
            store.Reload();
            if (store.LoadError is not null)
            {
                return null;
            }

            ModConfig draft = store.Config.Clone();
            List<string> npcs = draft.SelectedOutfits.Keys.ToList();
            if (npcs.Count > 0)
            {
                draft.ResetNpc(npcs[0]);
            }
            if (npcs.Count > 1)
            {
                draft.SetSelectedOutfitId(npcs[1], "Winter", $"pack.{npcs[1]}.B");
                draft.SetSelectedOutfitId(npcs[1], "Casual", $"pack.{npcs[1]}.C");
            }
            if (npcs.Count > 2)
            {
                draft.ClearOverride(npcs[2], "Spring");
            }
            return store.Save(draft) ? ReadJson(data.FullPath(ConfigStore.FileName)) : null;
        }

        // Load through ConfigStore as the game does, apply, and save the result once the way the
        // menu's Save does.
        internal static (List<string> Described, JObject Saved) RunCurrent(string configPath)
        {
            using var folder = new TempFolder();
            var data = new FakeDataHelper(folder.Path);
            File.Copy(configPath, data.FullPath(ConfigStore.FileName));
            var store = new ConfigStore(data, folder.Path, new FakeMonitor());
            store.Reload();
            if (store.LoadError is not null)
            {
                return (new List<string> { $"LOAD ERROR: {store.LoadError}" }, null);
            }

            Dictionary<string, CharacterData> characters = CompatScenario.Characters();
            ForcedEntries.Apply(characters, store.Config, CompatScenario.LocalAssets());
            List<string> described = CompatScenario.Describe(characters);

            store.Save(store.Config);
            return (described, ReadJson(data.FullPath(ConfigStore.FileName)));
        }

        private static List<string> Patch(List<string> reference, string[] added)
        {
            if (added is null)
            {
                return reference;
            }
            // Each one was the last forced entry inserted for its NPC, so it heads that NPC's list.
            var result = new List<string>(reference);
            foreach (string line in added.Reverse())
            {
                string npc = line.Substring(0, line.IndexOf(':'));
                int first = result.FindIndex(l => l.StartsWith(npc + ": ", StringComparison.Ordinal));
                result.Insert(first < 0 ? result.Count : first, line);
            }
            return result;
        }

        // With currentAgainstReleased, the one deliberate change of 1.1.3 (P3-9) is allowed: where 1.1.1 handed
        // the game forced entries it could only pick between at random (same NPC, Precedence and
        // conditions), exactly one of them must be left. Every other line must still match 1.1.1
        // exactly and in order, so a config without such a tie gets the very same entries.
        private static void Compare(string label, List<string> actual, List<string> want, List<string> failures, bool currentAgainstReleased = false)
        {
            if (currentAgainstReleased)
            {
                want = want.Select(FollowTheNpc).ToList();
            }
            if (actual.SequenceEqual(want))
            {
                return;
            }
            if (currentAgainstReleased)
            {
                List<HashSet<string>> ties = TieGroups(want);
                var tied = new HashSet<string>(ties.SelectMany(group => group));
                if (ties.Count > 0
                    && actual.Where(line => !tied.Contains(line)).SequenceEqual(want.Where(line => !tied.Contains(line)))
                    && ties.All(group => actual.Count(group.Contains) == 1))
                {
                    settledConfigs.Add(label);
                    settledEntries += ties.Sum(group => group.Count - 1);
                    return;
                }
            }
            failures.Add(label);
            foreach (string line in want.Except(actual).Take(5))
            {
                failures.Add($"    1.1.1 had: {line}");
            }
            foreach (string line in actual.Except(want).Take(5))
            {
                failures.Add($"    now has:   {line}");
            }
            if (!want.Except(actual).Any() && !actual.Except(want).Any())
            {
                failures.Add("    same entries, different order");
            }
        }

        // Releases up to 1.1.2 tested the player's location in their own entries, against the README.
        private static string FollowTheNpc(string releasedLine) =>
            releasedLine.Contains(": " + ForcedEntries.IdPrefix, StringComparison.Ordinal)
                ? releasedLine.Replace("WEATHER Here ", "WEATHER Target ").Replace("LOCATION_NAME Here ", "LOCATION_NAME Target ")
                : releasedLine;

        private static readonly List<string> settledConfigs = new();
        private static int settledEntries;

        // Forced entries of one NPC that the game can only pick between at random. Read from the
        // description lines alone, so this doesn't lean on the code under test. SEASON, WEATHER
        // and LOCATION_NAME compare ignoring case in game; IS_EVENT matches exactly.
        internal static List<HashSet<string>> TieGroups(List<string> lines) =>
            lines
                .Where(line => line.Contains(": " + ForcedEntries.IdPrefix, StringComparison.Ordinal))
                .GroupBy(line =>
                {
                    string npc = line.Substring(0, line.IndexOf(": ", StringComparison.Ordinal));
                    string[] fields = line.Split(" | ");
                    string condition = string.Join(", ", fields.Single(f => f.StartsWith("condition ", StringComparison.Ordinal))
                        .Substring("condition ".Length)
                        .Split(", ")
                        .Select(query => query.StartsWith("IS_EVENT ", StringComparison.Ordinal) ? query : query.ToUpperInvariant()));
                    return npc + "|" + condition + "|" + string.Join("|", fields.Where(f =>
                        f.StartsWith("season ", StringComparison.Ordinal) || f.StartsWith("precedence ", StringComparison.Ordinal)
                        || f.StartsWith("weight ", StringComparison.Ordinal) || f.StartsWith("in/out ", StringComparison.Ordinal)
                        || f.StartsWith("island ", StringComparison.Ordinal)));
                })
                .Where(group => group.Count() > 1)
                .Select(group => new HashSet<string>(group))
                .ToList();

        private static int Report(List<string> failures)
        {
            foreach (string line in failures.Take(40))
            {
                Assert.Note(line);
            }
            return failures.Count(line => !line.StartsWith("    ", StringComparison.Ordinal));
        }

        private static Dictionary<string, List<string>> ReadExpected(string fileName)
        {
            string path = Path.Combine(Dir, fileName);
            return File.Exists(path)
                ? JsonConvert.DeserializeObject<Dictionary<string, List<string>>>(File.ReadAllText(path))
                : new Dictionary<string, List<string>>();
        }

        private static JObject ReadJson(string path) => CompatScenario.CreateSmapiJsonHelper().ReadJsonFileIfExists(path, out JObject result) ? result : null;
    }
}

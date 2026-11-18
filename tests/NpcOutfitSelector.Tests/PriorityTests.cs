using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley.GameData.Characters;

namespace NpcOutfitSelector.Tests
{
    // Which outfit the game can pick on a given day, for configs with two custom categories,
    // Other, case variants and keys with no base (P1-7). The game gathers every entry at the
    // lowest Precedence whose conditions hold and picks among them by day-seeded weighted random,
    // so more than one candidate here is a coin flip in game.
    internal static class PriorityTests
    {
        public static void Run()
        {
            CustomCategories();
            CaseVariants();
            KeysWithNoBase();
            MenuSeesCaseVariants();
        }

        private static void CustomCategories()
        {
            Assert.Section("Two custom categories");
            ModConfig config = Picks(("Casual", "pack.A"), ("Wedding", "pack.B"));
            Assert.Equal("both apply every day", Candidates(config, Day.SummerSunTown), "Casual=pack.A | Wedding=pack.B");
            Assert.Equal("a season still beats both", Candidates(Picks(("Casual", "pack.A"), ("Wedding", "pack.B"), ("Summer", "pack.C")), Day.SummerSunTown), "Summer=pack.C");

            Assert.Section("A custom category and Other");
            Assert.Equal("Other alone applies every day", Candidates(Picks(("Other", "pack.A")), Day.WinterSnowSaloon), "Other=pack.A");
            Assert.Equal("with Casual", Candidates(Picks(("Other", "pack.A"), ("Casual", "pack.B")), Day.SummerSunTown), "Casual=pack.B | Other=pack.A");
            Assert.Equal("narrowed the same way",
                Candidates(Picks(("Other::Where_Indoor", "pack.A"), ("Casual::Where_Indoor", "pack.B")), Day.WinterSnowSaloon),
                "Casual::Where_Indoor=pack.B | Other::Where_Indoor=pack.A");
            Assert.Equal("narrowed differently, so never both",
                Candidates(Picks(("Other::Weather_Raining", "pack.A"), ("Casual::Weather_Sunny", "pack.B")), Day.SummerSunTown),
                "Casual::Weather_Sunny=pack.B");
            Assert.Equal("an outfit that's gone isn't a candidate",
                Candidates(Picks(("Casual", "pack.Missing"), ("Other", "pack.A")), Day.SummerSunTown), "Other=pack.A");
            Assert.Equal("nor is a null pick",
                Candidates(Picks(("Casual", null), ("Other", "pack.A")), Day.SummerSunTown), "Other=pack.A");
        }

        private static void CaseVariants()
        {
            Assert.Section("Case variants of one key");
            Assert.Equal("winter and Winter",
                Candidates(Picks(("winter", "pack.A"), ("Winter", "pack.B")), Day.WinterSnowSaloon), "Winter=pack.B | winter=pack.A");
            Assert.Equal("a narrowed pair",
                Candidates(Picks(("Winter::Weather_Snowing", "pack.A"), ("winter::weather_snowing", "pack.B")), Day.WinterSnowSaloon),
                "Winter::Weather_Snowing=pack.A | winter::Weather_snowing=pack.B");
            Assert.Equal("a place in two spellings",
                Candidates(Picks(("Summer::Where_Town", "pack.A"), ("Summer::Where_town", "pack.B")), Day.SummerSunTown),
                "Summer::Where_Town=pack.A | Summer::Where_town=pack.B");
            Assert.Equal("a custom category in two spellings",
                Candidates(Picks(("casual", "pack.A"), ("Casual", "pack.B")), Day.SummerSunTown), "Casual=pack.B | casual=pack.A");
            Assert.Equal("one of them gone",
                Candidates(Picks(("Winter", "pack.Missing"), ("winter", "pack.A")), Day.WinterSnowSaloon), "winter=pack.A");
            Assert.Equal("a lone lower-case key works",
                Candidates(Picks(("winter::weather_snowing", "pack.A")), Day.WinterSnowSaloon), "winter::Weather_snowing=pack.A");
            Assert.Equal("a hand-typed event id is matched exactly by the game, so these differ",
                $"{Score("Event: 58")}/{Score("event: 58")}", "32/8");
        }

        private static void KeysWithNoBase()
        {
            Assert.Section("Keys with no base");
            ModConfig config = Picks(("Weather_Sunny", "pack.A"), ("Where_Town", "pack.B"), ("Where_Outdoor", "pack.C"));
            Assert.Equal("an exact place beats weather", Candidates(config, Day.SummerSunTown), "Where_Town=pack.B");
            Assert.Equal("weather beats outdoors", Candidates(config, Day.SummerSunBeach), "Weather_Sunny=pack.A");
            Assert.Equal("any category beats them", Candidates(Picks(("Weather_Sunny", "pack.A"), ("Casual", "pack.B")), Day.SummerSunTown), "Casual=pack.B");
        }

        private static void MenuSeesCaseVariants()
        {
            Assert.Section("The menu and a hand-typed lower-case key");
            ModConfig config = Picks(("winter::weather_snowing", "pack.A"));
            Assert.Equal("isn't shown as set", config.HasOverride("Haley", "Winter::Weather_Snowing"), false);
            Assert.Equal("its outfit isn't shown", config.GetSelectedOutfitId("Haley", "Winter::Weather_Snowing", "natural"), "natural");
            config.SetSelectedOutfitId("Haley", "Winter::Weather_Snowing", "pack.B");
            Assert.Equal("a pick adds a second key", string.Join(", ", config.SelectedOutfits["Haley"].Keys), "winter::weather_snowing, Winter::Weather_Snowing");
            config.ClearOverride("Haley", "Winter::Weather_Snowing");
            Assert.Equal("clearing leaves the hand-typed one", string.Join(", ", config.SelectedOutfits["Haley"].Keys), "winter::weather_snowing");
        }

        // A day as ChooseAppearance sees it from the NPC's location.
        internal sealed record Day(string Season, string Weather, string Place, bool Outdoors, string EventId = null)
        {
            public static readonly Day SummerSunTown = new("Summer", "Sun", "Town", true);
            public static readonly Day SummerSunBeach = new("Summer", "Sun", "Beach", true);
            public static readonly Day WinterSnowSaloon = new("Winter", "Snow", "Saloon", false);
        }

        internal static ModConfig Picks(params (string Key, string Outfit)[] picks)
        {
            var config = new ModConfig();
            var byKey = new Dictionary<string, string>();
            foreach ((string key, string outfit) in picks)
            {
                byKey[key] = outfit;
            }
            config.SelectedOutfits["Haley"] = byKey;
            return config;
        }

        // Haley's forced entries that the game would choose between on this day, as
        // "key=outfit", sorted. Only this mod's entries: they sit far below any pack's Precedence.
        internal static string Candidates(ModConfig config, Day day)
        {
            var data = new Dictionary<string, CharacterData>
            {
                ["Haley"] = new CharacterData
                {
                    Appearance = new[] { "A", "B", "C", "D" }
                        .Select(letter => new CharacterAppearanceData { Id = $"pack.{letter}", Sprite = $"Characters/Haley_{letter}" })
                        .ToList(),
                },
            };
            ForcedEntries.Apply(data, config, new Dictionary<string, List<CharacterAppearanceData>>());

            List<CharacterAppearanceData> eligible = data["Haley"].Appearance
                .Where(e => e.Id.StartsWith(ForcedEntries.IdPrefix, StringComparison.Ordinal))
                .Where(e => !e.IsIslandAttire && (day.Outdoors ? e.Outdoors : e.Indoors) && Holds(e.Condition, day))
                .ToList();
            if (eligible.Count == 0)
            {
                return "(none)";
            }

            int best = eligible.Min(e => e.Precedence);
            return string.Join(" | ", eligible
                .Where(e => e.Precedence == best)
                .Select(e => $"{e.Id.Substring(ForcedEntries.IdPrefix.Length + "Haley.".Length)}=pack.{e.Sprite.Substring("Characters/Haley_".Length)}")
                .OrderBy(s => s, StringComparer.Ordinal));
        }

        // The four queries this mod writes, evaluated the way the game does (decompiled 1.6):
        // SEASON parses an enum ignoring case, WEATHER and LOCATION_NAME compare ignoring case,
        // IS_EVENT compares the id exactly.
        private static bool Holds(string condition, Day day)
        {
            if (string.IsNullOrEmpty(condition))
            {
                return true;
            }

            foreach (string query in condition.Split(", "))
            {
                string[] parts = query.Split(' ');
                bool holds = parts[0] switch
                {
                    "SEASON" => parts.Skip(1).Any(s => s.Equals(day.Season, StringComparison.OrdinalIgnoreCase)),
                    "WEATHER" => parts.Skip(2).Any(w => w.Equals(day.Weather, StringComparison.OrdinalIgnoreCase)),
                    "LOCATION_NAME" => parts.Skip(2).Any(p => p.Equals(day.Place, StringComparison.OrdinalIgnoreCase)),
                    "IS_EVENT" => day.EventId is not null && parts.Skip(1).Contains(day.EventId),
                    _ => throw new InvalidOperationException($"unexpected query {query}"),
                };
                if (!holds)
                {
                    return false;
                }
            }
            return true;
        }

        private static int Score(string key) => AppearanceCategory.ScoreForCategory(key);
    }
}

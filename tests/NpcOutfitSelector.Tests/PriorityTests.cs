using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley.GameData.Characters;

namespace NpcOutfitSelector.Tests
{
    // Which outfit the game can pick on a given day, for configs with two custom categories,
    // Other, case variants and keys with no base (P1-7). The game gathers every entry at the
    // lowest Precedence whose conditions hold and picks among them by day-seeded weighted random,
    // so more than one candidate here is a coin flip in game. 1.1.2 left those coin flips in; the
    // lines marked "1.1.2:" say what it did, and 1.1.3 settles them (P3-9, decision D2).
    internal static class PriorityTests
    {
        public static void Run()
        {
            WeatherAndPlaceFollowTheNpc();
            CustomCategories();
            CaseVariants();
            KeysWithNoBase();
            MenuSeesCaseVariants();
            Notes();
        }

        private static void WeatherAndPlaceFollowTheNpc()
        {
            Assert.Section("Weather and place are the NPC's, not the player's");
            Day npcAtBeach = Day.SummerSunBeach with { PlayerPlace = "Town" };
            Day playerAtBeach = Day.SummerSunTown with { PlayerPlace = "Beach" };
            ModConfig beach = Picks(("Summer", "pack.A"), ("Summer::Where_Beach", "pack.B"));
            Assert.Equal("the NPC at the beach, the player in town", Candidates(beach, npcAtBeach), "Summer::Where_Beach=pack.B");
            Assert.Equal("the player at the beach, the NPC in town", Candidates(beach, playerAtBeach), "Summer=pack.A");
            ModConfig rain = Picks(("Spring", "pack.A"), ("Spring::Weather_Raining", "pack.B"));
            Assert.Equal("rain where the NPC is, sun where the player is", Candidates(rain, Day.SpringRainTown), "Spring::Weather_Raining=pack.B");
            Assert.Equal("the other way round",
                Candidates(rain, Day.SpringRainTown with { Weather = "Sun", PlayerWeather = "Rain" }), "Spring=pack.A");
        }

        private static void CustomCategories()
        {
            Assert.Section("Two custom categories");
            ModConfig config = Picks(("Casual", "pack.A"), ("Wedding", "pack.B"));
            // 1.1.2: "Casual=pack.A | Wedding=pack.B"
            Assert.Equal("one applies every day, alphabetically first", Candidates(config, Day.SummerSunTown), "Casual=pack.A");
            Assert.Equal("whatever the file order", Candidates(Picks(("Wedding", "pack.B"), ("Casual", "pack.A")), Day.SummerSunTown), "Casual=pack.A");
            Assert.Equal("a season still beats both", Candidates(Picks(("Casual", "pack.A"), ("Wedding", "pack.B"), ("Summer", "pack.C")), Day.SummerSunTown), "Summer=pack.C");
            Assert.Equal("the other one takes over when the first one's outfit is gone",
                Candidates(Picks(("Casual", "pack.Missing"), ("Wedding", "pack.B")), Day.SummerSunTown), "Wedding=pack.B");

            Assert.Section("A custom category and Other");
            Assert.Equal("Other alone applies every day, as before", Candidates(Picks(("Other", "pack.A")), Day.WinterSnowSaloon), "Other=pack.A");
            // 1.1.2: "Casual=pack.B | Other=pack.A"
            Assert.Equal("with Casual, Casual wins", Candidates(Picks(("Other", "pack.A"), ("Casual", "pack.B")), Day.SummerSunTown), "Casual=pack.B");
            Assert.Equal("Other loses even to a name after it", Candidates(Picks(("Other", "pack.A"), ("Wedding", "pack.B")), Day.SummerSunTown), "Wedding=pack.B");
            // 1.1.2: "Casual::Where_Indoor=pack.B | Other::Where_Indoor=pack.A"
            Assert.Equal("narrowed the same way",
                Candidates(Picks(("Other::Where_Indoor", "pack.A"), ("Casual::Where_Indoor", "pack.B")), Day.WinterSnowSaloon),
                "Casual::Where_Indoor=pack.B");
            Assert.Equal("narrowed differently, so never both",
                Candidates(Picks(("Other::Weather_Raining", "pack.A"), ("Casual::Weather_Sunny", "pack.B")), Day.SummerSunTown),
                "Casual::Weather_Sunny=pack.B");
            Assert.Equal("and Other still applies on its own days",
                Candidates(Picks(("Other::Weather_Raining", "pack.A"), ("Casual::Weather_Sunny", "pack.B")), Day.SpringRainTown),
                "Other::Weather_Raining=pack.A");
            Assert.Equal("an outfit that's gone isn't a candidate",
                Candidates(Picks(("Casual", "pack.Missing"), ("Other", "pack.A")), Day.SummerSunTown), "Other=pack.A");
            Assert.Equal("nor is a null pick",
                Candidates(Picks(("Casual", null), ("Other", "pack.A")), Day.SummerSunTown), "Other=pack.A");
            Assert.Equal("two names for the same weather tie too",
                Candidates(Picks(("Casual::Weather_Sunny", "pack.A"), ("Casual::Weather_Sun", "pack.B")), Day.SummerSunTown),
                "Casual::Weather_Sun=pack.B");
        }

        private static void CaseVariants()
        {
            Assert.Section("Case variants of one key");
            // 1.1.2: "Winter=pack.B | winter=pack.A"
            Assert.Equal("winter and Winter: the menu's spelling wins",
                Candidates(Picks(("winter", "pack.A"), ("Winter", "pack.B")), Day.WinterSnowSaloon), "Winter=pack.B");
            // 1.1.2: "Winter::Weather_Snowing=pack.A | winter::Weather_snowing=pack.B"
            Assert.Equal("a narrowed pair",
                Candidates(Picks(("Winter::Weather_Snowing", "pack.A"), ("winter::weather_snowing", "pack.B")), Day.WinterSnowSaloon),
                "Winter::Weather_Snowing=pack.A");
            // 1.1.2: "Summer::Where_Town=pack.A | Summer::Where_town=pack.B"
            Assert.Equal("a place in two spellings",
                Candidates(Picks(("Summer::Where_town", "pack.B"), ("Summer::Where_Town", "pack.A")), Day.SummerSunTown),
                "Summer::Where_Town=pack.A");
            // 1.1.2: "Casual=pack.B | casual=pack.A"
            Assert.Equal("a custom category in two spellings",
                Candidates(Picks(("casual", "pack.A"), ("Casual", "pack.B")), Day.SummerSunTown), "Casual=pack.B");
            Assert.Equal("neither in the menu's spelling",
                Candidates(Picks(("WINTER", "pack.A"), ("winter", "pack.B")), Day.WinterSnowSaloon), "WINTER=pack.A");
            Assert.Equal("one of them gone", Candidates(Picks(("Winter", "pack.Missing"), ("winter", "pack.A")), Day.WinterSnowSaloon), "winter=pack.A");
            Assert.Equal("one of them null", Candidates(Picks(("Winter", null), ("winter", "pack.A")), Day.WinterSnowSaloon), "winter=pack.A");
            Assert.Equal("a lone lower-case key works",
                Candidates(Picks(("winter::weather_snowing", "pack.A")), Day.WinterSnowSaloon), "winter::Weather_snowing=pack.A");
            Assert.Equal("a hand-typed event id is matched exactly by the game, so these differ",
                $"{Score("Event: 58")}/{Score("event: 58")}", "32/8");
            Assert.Equal("and are not one slot",
                AppearanceCategory.IsSameSlot("Event: abc", "Event: ABC") || AppearanceCategory.IsSameSlot("Event: 58", "event: 58"), false);
            Assert.Equal("so both stay at the event",
                Candidates(Picks(("Event: abc", "pack.A"), ("Event: ABC", "pack.B")), Day.SummerSunTown with { EventId = "abc" }), "Event: abc=pack.A");
        }

        private static void KeysWithNoBase()
        {
            Assert.Section("Keys with no base");
            ModConfig config = Picks(("Weather_Sunny", "pack.A"), ("Where_Town", "pack.B"), ("Where_Outdoor", "pack.C"));
            Assert.Equal("an exact place beats weather", Candidates(config, Day.SummerSunTown), "Where_Town=pack.B");
            Assert.Equal("weather beats outdoors", Candidates(config, Day.SummerSunBeach), "Weather_Sunny=pack.A");
            Assert.Equal("any category beats them", Candidates(Picks(("Weather_Sunny", "pack.A"), ("Casual", "pack.B")), Day.SummerSunTown), "Casual=pack.B");
            Assert.Equal("two spellings of one",
                Candidates(Picks(("weather_sunny", "pack.A"), ("Weather_Sunny", "pack.B")), Day.SummerSunTown), "Weather_Sunny=pack.B");
        }

        private static void MenuSeesCaseVariants()
        {
            Assert.Section("The menu and a hand-typed lower-case key");
            ModConfig config = Picks(("winter::weather_snowing", "pack.A"));
            // 1.1.2: false, "natural", a second key added, the hand-typed one left behind
            Assert.Equal("is shown as set", config.HasOverride("Haley", "Winter::Weather_Snowing"), true);
            Assert.Equal("with its outfit", config.GetSelectedOutfitId("Haley", "Winter::Weather_Snowing", "natural"), "pack.A");
            config.SetSelectedOutfitId("Haley", "Winter::Weather_Snowing", "pack.B");
            Assert.Equal("a pick updates it, keeping its spelling", string.Join(", ", config.SelectedOutfits["Haley"]), "[winter::weather_snowing, pack.B]");
            config.ClearOverride("Haley", "Winter::Weather_Snowing");
            Assert.Equal("clearing removes it", config.SelectedOutfits["Haley"].Count, 0);

            Assert.Section("The menu and two spellings of one slot");
            config = Picks(("winter", "pack.A"), ("Winter", "pack.B"), ("Spring", "pack.C"));
            Assert.Equal("shows the one the game uses", config.GetSelectedOutfitId("Haley", "Winter", "natural"), "pack.B");
            config.SetSelectedOutfitId("Haley", "Winter", "pack.D");
            Assert.Equal("a pick changes that one", string.Join(", ", config.SelectedOutfits["Haley"]), "[winter, pack.A], [Winter, pack.D], [Spring, pack.C]");
            Assert.Equal("and the game uses it", Candidates(config, Day.WinterSnowSaloon), "Winter=pack.D");
            config = Picks(("Winter", null), ("winter", "pack.A"));
            Assert.Equal("a null one shows the other", config.GetSelectedOutfitId("Haley", "Winter", "natural"), "pack.A");
            config.ClearOverride("Haley", "Winter");
            Assert.Equal("clearing removes both", config.SelectedOutfits["Haley"].Count, 0);
            config = Picks(("Event: 58", "pack.A"), ("event: 58", "pack.B"));
            Assert.Equal("an event id stays its own slot", config.GetSelectedOutfitId("Haley", "Event: 58", "natural"), "pack.A");
            config.ClearOverride("Haley", "Event: 58");
            Assert.Equal("and clearing it keeps the other", string.Join(", ", config.SelectedOutfits["Haley"].Keys), "event: 58");
        }

        private static void Notes()
        {
            Assert.Section("A tie left out is reported");
            var data = new Dictionary<string, CharacterData> { ["Haley"] = Haley() };
            List<string> notes = ForcedEntries.Apply(data, Picks(("Other", "pack.A"), ("Casual", "pack.B"), ("winter", "pack.C"), ("Winter", "pack.D")),
                new Dictionary<string, List<CharacterAppearanceData>>());
            Assert.Equal("one note per pick left out", notes.Count, 2);
            Assert.Equal("naming both keys", notes.Count(n => n.Contains("\"Other\"") && n.Contains("\"Casual\"")), 1);
            Assert.Equal("the forced entries left", string.Join(", ", data["Haley"].Appearance.Where(e => e.Id.StartsWith(ForcedEntries.IdPrefix)).Select(e => e.Id)),
                "NpcOutfitSelector.Force.Haley.Winter, NpcOutfitSelector.Force.Haley.Casual");
            Assert.Equal("no tie, no note",
                ForcedEntries.Apply(new Dictionary<string, CharacterData> { ["Haley"] = Haley() }, Picks(("Casual", "pack.A"), ("Winter", "pack.B")),
                    new Dictionary<string, List<CharacterAppearanceData>>()).Count, 0);
        }

        // A day as ChooseAppearance sees it from the NPC's location.
        internal sealed record Day(string Season, string Weather, string Place, bool Outdoors, string EventId = null)
        {
            public string PlayerWeather { get; init; } = "Sun";
            public string PlayerPlace { get; init; } = "Farm";

            public static readonly Day SummerSunTown = new("Summer", "Sun", "Town", true);
            public static readonly Day SummerSunBeach = new("Summer", "Sun", "Beach", true);
            public static readonly Day WinterSnowSaloon = new("Winter", "Snow", "Saloon", false);
            public static readonly Day SpringRainTown = new("Spring", "Rain", "Town", true);
        }

        // Haley with four installed pack outfits; pack.Missing is not one of them.
        private static CharacterData Haley() => new()
        {
            Appearance = new[] { "A", "B", "C", "D" }
                .Select(letter => new CharacterAppearanceData { Id = $"pack.{letter}", Sprite = $"Characters/Haley_{letter}" })
                .ToList(),
        };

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
            var data = new Dictionary<string, CharacterData> { ["Haley"] = Haley() };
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
                    "WEATHER" => parts.Skip(2).Any(w => w.Equals(OfLocation(parts[1], day.PlayerWeather, day.Weather), StringComparison.OrdinalIgnoreCase)),
                    "LOCATION_NAME" => parts.Skip(2).Any(p => p.Equals(OfLocation(parts[1], day.PlayerPlace, day.Place), StringComparison.OrdinalIgnoreCase)),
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

        private static string OfLocation(string locationArg, string player, string npc) => locationArg switch
        {
            "Here" => player,
            "Target" => npc,
            _ => throw new InvalidOperationException($"unexpected location {locationArg}"),
        };

        private static int Score(string key) => AppearanceCategory.ScoreForCategory(key);
    }
}

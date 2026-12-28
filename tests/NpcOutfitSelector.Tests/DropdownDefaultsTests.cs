using System.Collections.Generic;
using System.Linq;

namespace NpcOutfitSelector.Tests
{
    internal static class DropdownDefaultsTests
    {
        private static readonly NpcSurroundings RainyTown = new("Rain", IsOutdoors: true, "Town");

        public static void Run()
        {
            Assert.Section("The dropdowns open on the pick that applies right now");
            Assert.Equal("nothing picked", Open(RainyTown), "Any, Any");
            Assert.Equal("the plain season", Open(RainyTown, "Spring"), "Any, Any");
            Assert.Equal("weather beats the season", Open(RainyTown, "Spring", "Spring::Weather_Raining"), "Raining, Any");
            Assert.Equal("a place beats weather", Open(RainyTown, "Spring::Weather_Raining", "Spring::Where_Town"), "Any, Town");
            Assert.Equal("outdoors counts in town", Open(RainyTown, "Spring::Where_Outdoor"), "Any, Outdoor");
            Assert.Equal("another weather or place doesn't", Open(RainyTown, "Spring::Weather_Sunny", "Spring::Where_Beach", "Spring::Where_Indoor"), "Any, Any");
            Assert.Equal("nor another season", Open(RainyTown, "Summer::Weather_Raining"), "Any, Any");
            Assert.Equal("a hand-typed key opens on the menu's spelling", Open(RainyTown, "spring::weather_raining::where_town"), "Raining, Town");

            var moddedPlace = new NpcSurroundings("Sun", IsOutdoors: true, "Custom_Place");
            Assert.Equal("a modded place too", Open(moddedPlace, "Spring::Where_custom_place"), "Any, Custom_Place");

            var emptySlot = new Dictionary<string, string> { ["Spring::Weather_Raining"] = null };
            Assert.Equal("a slot saved as null isn't a pick", Describe(emptySlot, RainyTown), "Any, Any");
        }

        private static string Open(NpcSurroundings now, params string[] keys) => Describe(keys.ToDictionary(key => key, _ => "pack.A"), now);

        private static string Describe(Dictionary<string, string> picks, NpcSurroundings now)
        {
            (string weather, string where) = DropdownDefaults.NarrowestActivePick(picks, "Spring", now);
            return $"{weather}, {where}";
        }
    }
}

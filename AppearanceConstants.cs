using System;
using System.Collections.Generic;
using System.Linq;

namespace NpcOutfitSelector
{
    // Saved in players' config.json: never respell a value here.
    internal static class AppearanceConstants
    {
        public const string KeySeparator = "::";
        public const string AnyOption = "Any";
        public const string WeatherPrefix = "Weather_";
        public const string WherePrefix = "Where_";

        public const string IndoorValue = "Indoor";
        public const string OutdoorValue = "Outdoor";

        public const string DefaultAppearanceId = "Default";

        public const string LocalAssetPathPrefix = "Mods/NpcOutfitSelector/LocalAssets/";

        public const string IslandCategory = "Island";
        public const string LegacyIslandCategory = "Beach";

        public const string OtherCategory = "Other";

        public const string CustomEventLabelPrefix = "Event: ";

        public static readonly string[] Seasons = { "Spring", "Summer", "Fall", "Winter" };

        public static readonly string[] KnownPlaces =
        {
            "Farm", "Town", "Beach", "Mountain", "Forest", "Desert", "Railroad", "BusStop", "Woods",
            "IslandSouth", "IslandNorth", "IslandWest",
            "Saloon", "SeedShop", "Hospital", "Blacksmith", "AnimalShop", "FishShop", "JojaMart",
            "ScienceHouse", "ManorHouse", "ArchaeologyHouse", "CommunityCenter", "Mine",
        };

        public static readonly Dictionary<string, string> WeatherConstantsByKey = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Sunny"] = "Sun",
            ["Raining"] = "Rain",
            ["Lightning"] = "Storm",
            ["Snowing"] = "Snow",
            ["GreenRain"] = "GreenRain",
            ["Windy"] = "Wind",
        };

        public static readonly Dictionary<string, string> WeatherKeysByConstant =
            WeatherConstantsByKey.ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.OrdinalIgnoreCase);

        public static readonly Dictionary<string, string> FestivalNamesByEventId = new(StringComparer.OrdinalIgnoreCase)
        {
            ["festival_spring13"] = "Egg Festival",
            ["festival_spring24"] = "Flower Dance",
            ["festival_summer11"] = "Luau",
            ["festival_summer28"] = "Dance of the Moonlight Jellies",
            ["festival_fall16"] = "Stardew Valley Fair",
            ["festival_fall27"] = "Spirit's Eve",
            ["festival_winter8"] = "Festival of Ice",
            ["festival_winter25"] = "Feast of the Winter Star",
        };

        public static readonly Dictionary<string, string> FestivalEventIdsByName =
            FestivalNamesByEventId.ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.OrdinalIgnoreCase);

        public const int ForcedPrecedenceBase = -5_000_000;

        // Powers of two: the game picks between equal scores at random each day.
        public const int CoarseWhereScore = 1;
        public const int WeatherScore = 2;
        public const int ExactPlaceScore = 4;

        // Spaced above 7, the most the scores above can add up to.
        public const int NoBaseScore = 0;
        public const int CustomBaseScore = 8;
        public const int SeasonBaseScore = 16;
        public const int FestivalBaseScore = 32;
    }
}

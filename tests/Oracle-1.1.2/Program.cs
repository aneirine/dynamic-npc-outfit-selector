using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using NpcOutfitSelector.Compat;
using NpcOutfitSelector.Tests;
using StardewValley.GameData.Characters;

namespace NpcOutfitSelector.Oracle
{
    // Runs config files through the released 1.1.2 code and records what it handed the game.
    // ConfigStore, ForcedEntries and the rest are compiled from the 1.1.2 sources (see the
    // .csproj); in 1.1.2 those two already are the mod's load and Data/Characters edit, so this
    // only calls them the way ModEntry does. Don't "fix" anything here: being 1.1.2 is the point.
    internal static class Program
    {
        // dotnet NpcOutfitSelector.Oracle112.dll <folder of configs> <output.json>
        private static int Main(string[] args)
        {
            string gamePath = Assembly.GetExecutingAssembly().GetCustomAttributes<AssemblyMetadataAttribute>()
                .FirstOrDefault(a => a.Key == "GamePath")?.Value;
            string[] probePaths = { gamePath, Path.Combine(gamePath, "smapi-internal") };
            AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
            {
                string file = probePaths.Select(p => Path.Combine(p, new AssemblyName(e.Name).Name + ".dll")).FirstOrDefault(File.Exists);
                return file is null ? null : Assembly.LoadFrom(file);
            };
            return Run(args[0], args[1]);
        }

        private static int Run(string configsDir, string outputPath)
        {
            var results = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (string configPath in Directory.GetFiles(configsDir, "*.json").OrderBy(p => p, StringComparer.Ordinal))
            {
                using var folder = new TempFolder();
                var data = new FakeDataHelper(folder.Path);
                File.Copy(configPath, data.FullPath(ConfigStore.FileName));
                results[Path.GetFileName(configPath)] = Describe112(data, folder.Path);
            }

            File.WriteAllText(outputPath, JsonConvert.SerializeObject(results, Formatting.Indented) + "\n");
            Console.WriteLine($"1.1.2: {results.Count} configs -> {outputPath}");
            return 0;
        }

        // 1.1.2 ModEntry: ReloadConfig on first use, then the Data/Characters edit.
        private static List<string> Describe112(FakeDataHelper data, string folder)
        {
            try
            {
                var store = new ConfigStore(data, folder, new FakeMonitor());
                store.Reload();
                if (store.LoadError is not null)
                {
                    return new List<string> { $"LOAD ERROR: {store.LoadError}" };
                }

                Dictionary<string, CharacterData> characters = CompatScenario.Characters();
                ForcedEntries.Apply(characters, store.Config, CompatScenario.LocalAssets());
                return CompatScenario.Describe(characters);
            }
            catch (Exception ex)
            {
                return new List<string> { $"1.1.2 CRASHED: {ex.GetType().Name}" };
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using StardewModdingAPI;

namespace NpcOutfitSelector
{
    // The lists of random outfits. config.json keeps one ordinary pick per slot, so older versions can read it.
    internal sealed class PoolStore
    {
        public const string FileName = "outfit-pools.json";
        public const string BackupFileName = "outfit-pools.backup.json";
        public const string ResetBackupFileName = "outfit-pools.before-reset.json";
        public const int FormatVersion = 1;

        private const string VersionField = "FormatVersion";
        private const string PoolsField = "Pools";

        private readonly IDataHelper data;
        private readonly string folder;
        private readonly IMonitor monitor;
        private bool backedUpThisSession;

        public PoolStore(IDataHelper data, string folder, IMonitor monitor)
        {
            this.data = data;
            this.folder = folder;
            this.monitor = monitor;
        }

        public OutfitPools Current { get; private set; } = new();

        // The file is never written while this is set.
        public string LoadError { get; private set; }

        public void Reload()
        {
            try
            {
                this.Current = Parse(this.data.ReadJsonFile<JObject>(FileName));
                this.LoadError = null;
            }
            catch (Exception ex)
            {
                this.Current = new OutfitPools();
                this.LoadError = ex.Message;
                this.monitor.LogOnce(
                    $"Random outfits are off: could not read {this.PathOf(FileName)}. It has not been changed, and nothing will be saved over it. "
                    + $"Fix or remove it, then reopen the menu.{this.RestoreHint()}\n{ex.Message}",
                    LogLevel.Error);
            }
        }

        public bool Save(OutfitPools pools, bool isReset = false)
        {
            string path = this.PathOf(FileName);
            if (this.LoadError is not null)
            {
                this.monitor.Log($"Random outfits not saved: {path} could not be read, and saving would replace it.\n{this.LoadError}", LogLevel.Error);
                return false;
            }

            try
            {
                JObject file = this.data.ReadJsonFile<JObject>(FileName) ?? new JObject();
                if (Parse(file).All().Any())
                {
                    if (!this.backedUpThisSession)
                    {
                        File.Copy(path, this.PathOf(BackupFileName), overwrite: true);
                        this.backedUpThisSession = true;
                    }
                    if (isReset)
                    {
                        File.Copy(path, this.PathOf(ResetBackupFileName), overwrite: true);
                    }
                }

                Update(file, pools);
                string temporary = path + ".tmp";
                File.WriteAllText(temporary, file.ToString(Formatting.Indented));
                Replace(path, temporary);
            }
            catch (Exception ex)
            {
                this.monitor.Log($"Random outfits not saved to {path}. The picks in {ConfigStore.FileName} were.\n{ex.Message}", LogLevel.Error);
                return false;
            }

            this.Current = pools;
            return true;
        }

        // An antivirus can hold a file for a moment after it was written.
        private static void Replace(string path, string temporary)
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    File.Move(temporary, path, overwrite: true);
                    return;
                }
                catch (Exception ex) when (attempt < 6 && ex is (IOException or UnauthorizedAccessException))
                {
                    Thread.Sleep(50);
                }
            }
        }

        private static OutfitPools Parse(JObject file)
        {
            var pools = new OutfitPools();
            if (file is null)
            {
                return pools;
            }
            if (file[VersionField] is JToken version && (version.Type != JTokenType.Integer || (long)version > FormatVersion))
            {
                throw new InvalidDataException($"Its {VersionField} is {version}, but this version of the mod reads up to {FormatVersion}. A newer version may have saved it.");
            }

            var serializer = new JsonSerializer();
            foreach (JProperty npc in ObjectIn(file, PoolsField).Properties())
            {
                var byCategory = new Dictionary<string, OutfitPool>();
                foreach (JProperty slot in ObjectIn(npc.Parent, npc.Name).Properties().Where(slot => slot.Value.Type != JTokenType.Null))
                {
                    OutfitPool pool = slot.Value.ToObject<OutfitPool>(serializer);
                    pool.Outfits = pool.Outfits?.Where(id => id is not null).ToList() ?? new List<string>();
                    byCategory[slot.Name] = pool;
                }
                pools.ByNpc[npc.Name] = byCategory;
            }
            return pools;
        }

        private static JObject ObjectIn(JToken parent, string name) => parent[name] switch
        {
            null or { Type: JTokenType.Null } => new JObject(),
            JObject value => value,
            JToken other => throw new InvalidDataException($"{other.Path} should be in {{ }}."),
        };

        // Changes only what this version knows; other fields stay.
        private static void Update(JObject file, OutfitPools pools)
        {
            file[VersionField] ??= FormatVersion;
            JObject before = ObjectIn(file, PoolsField);
            var after = new JObject();
            foreach ((string npcName, Dictionary<string, OutfitPool> byCategory) in pools.ByNpc.Where(npc => npc.Value.Count > 0))
            {
                var slots = new JObject();
                foreach ((string category, OutfitPool pool) in byCategory)
                {
                    JObject slot = (before[npcName] as JObject)?[category] is JObject old ? (JObject)old.DeepClone() : new JObject();
                    slot[nameof(OutfitPool.Random)] = pool.Random;
                    slot[nameof(OutfitPool.Anchor)] = pool.Anchor;
                    slot[nameof(OutfitPool.Outfits)] = new JArray(pool.Outfits);
                    slots[category] = slot;
                }
                after[npcName] = slots;
            }
            file[PoolsField] = after;
        }

        private string RestoreHint() => File.Exists(this.PathOf(BackupFileName)) ? $" {BackupFileName} beside it has an earlier copy." : "";

        private string PathOf(string fileName) => Path.Combine(this.folder, fileName);
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI.Utilities;

namespace NpcOutfitSelector
{
    public class ModConfig
    {
        // NPC -> category key -> outfit Id, the saved format since 1.0.1.
        public Dictionary<string, Dictionary<string, string>> SelectedOutfits { get; set; } = new();

        public KeybindList MenuHotkey { get; set; } = KeybindList.Parse("F9");

        public Dictionary<string, string> GetEffectivePicks(string npcName)
        {
            var picks = new Dictionary<string, string>();
            if (!this.SelectedOutfits.TryGetValue(npcName, out Dictionary<string, string> byCategory) || byCategory is null)
            {
                return picks;
            }

            foreach ((string key, string effective) in EffectiveSources(byCategory))
            {
                picks[effective] = byCategory[key];
            }
            return picks;
        }

        public string GetOverride(string npcName, string category)
        {
            string key = this.SlotKey(npcName, category);
            return key is null ? null : this.SelectedOutfits[npcName][key];
        }

        public string GetSelectedOutfitId(string npcName, string category, string naturalOutfitId) =>
            this.GetOverride(npcName, category) ?? naturalOutfitId;

        public bool HasOverride(string npcName, string category) => this.GetOverride(npcName, category) is not null;

        public void ClearOverride(string npcName, string category)
        {
            if (this.SelectedOutfits.TryGetValue(npcName, out Dictionary<string, string> byCategory) && byCategory is not null)
            {
                foreach (string key in byCategory.Keys.Where(k => CategoryKey.IsSameSlot(CategoryKey.EffectiveKey(k), category)).ToList())
                {
                    byCategory.Remove(key);
                }
            }
        }

        public void SetSelectedOutfitId(string npcName, string category, string outfitId)
        {
            if (!this.SelectedOutfits.TryGetValue(npcName, out Dictionary<string, string> byCategory) || byCategory is null)
            {
                byCategory = new Dictionary<string, string>();
                this.SelectedOutfits[npcName] = byCategory;
            }

            byCategory[this.SlotKey(npcName, category, includeEmpty: true) ?? category] = outfitId;
        }

        public void ResetNpc(string npcName) => this.SelectedOutfits.Remove(npcName);

        public bool HasAnyPick(string npcName) =>
            this.SelectedOutfits.TryGetValue(npcName, out Dictionary<string, string> byCategory)
            && byCategory is not null
            && byCategory.Values.Any(outfitId => outfitId is not null);

        private string SlotKey(string npcName, string category, bool includeEmpty = false)
        {
            if (!this.SelectedOutfits.TryGetValue(npcName, out Dictionary<string, string> byCategory) || byCategory is null)
            {
                return null;
            }

            List<(string Key, string Effective)> slot = EffectiveSources(byCategory)
                .Where(pair => CategoryKey.IsSameSlot(pair.Effective, category))
                .OrderBy(pair => pair.Effective, Comparer<string>.Create(CategoryKey.CompareForTie))
                .ToList();
            return slot.Where(pair => byCategory[pair.Key] is not null).Select(pair => pair.Key).FirstOrDefault()
                ?? (includeEmpty ? slot.Select(pair => pair.Key).FirstOrDefault() : null);
        }

        public ModConfig Clone() => new()
        {
            SelectedOutfits = this.SelectedOutfits.ToDictionary(
                npc => npc.Key,
                npc => npc.Value is null ? null : new Dictionary<string, string>(npc.Value)),
            MenuHotkey = this.MenuHotkey,
        };

        public void RepairNulls()
        {
            this.SelectedOutfits ??= new();
            foreach (string npcName in this.SelectedOutfits.Where(npc => npc.Value is null).Select(npc => npc.Key).ToList())
            {
                this.SelectedOutfits[npcName] = new Dictionary<string, string>();
            }
        }

        public List<string> MigrateLegacyKeys()
        {
            var warnings = new List<string>();
            foreach ((string npcName, Dictionary<string, string> byCategory) in this.SelectedOutfits)
            {
                if (byCategory is null)
                {
                    continue;
                }

                foreach (string key in byCategory.Keys.ToList())
                {
                    string renamed = CategoryKey.RenameLegacyBase(key);
                    string effective = CategoryKey.EffectiveKey(key);
                    bool hasTwin = byCategory.Keys.Any(other => other != key && CategoryKey.EffectiveKey(other) == effective);
                    if (renamed != key && !hasTwin)
                    {
                        RenameKeepingOrder(byCategory, key, renamed);
                    }
                }

                Dictionary<string, string> applied = EffectiveSources(byCategory).ToDictionary(pair => pair.Effective, pair => pair.Key);
                foreach (string key in byCategory.Keys)
                {
                    string winner = applied[CategoryKey.EffectiveKey(key)];
                    if (winner != key)
                    {
                        warnings.Add($"{npcName}: \"{key}\" in config.json is ignored because \"{winner}\" sets the same "
                            + "outfit slot. Both are kept in the file; delete the one you don't want.");
                    }
                }
            }
            return warnings;
        }

        // 1.1.1's rule for duplicates: the key already in canonical form wins, else the first in the file.
        private static IEnumerable<(string Key, string Effective)> EffectiveSources(Dictionary<string, string> byCategory)
        {
            var winners = new Dictionary<string, string>();
            foreach (string key in byCategory.Keys.Where(k => CategoryKey.EffectiveKey(k) == k))
            {
                winners[key] = key;
            }
            foreach (string key in byCategory.Keys)
            {
                winners.TryAdd(CategoryKey.EffectiveKey(key), key);
            }

            return byCategory.Keys
                .Select(key => (Key: key, Effective: CategoryKey.EffectiveKey(key)))
                .Where(pair => winners[pair.Effective] == pair.Key);
        }

        // File order decides which duplicate applies.
        private static void RenameKeepingOrder(Dictionary<string, string> byCategory, string from, string to)
        {
            List<KeyValuePair<string, string>> entries = byCategory.ToList();
            byCategory.Clear();
            foreach ((string key, string value) in entries)
            {
                byCategory[key == from ? to : key] = value;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI.Utilities;

namespace NpcOutfitSelector
{
    public class ModConfig
    {
        // npcName -> (category key -> chosen appearance Id). This shape is what 1.0.1 wrote and
        // must stay loadable; see AppearanceConstants for the key syntax. Keys are kept as the
        // player wrote them; everything that acts on them goes through GetEffectivePicks.
        public Dictionary<string, Dictionary<string, string>> SelectedOutfits { get; set; } = new();

        // Opens this mod's config page directly while playing. Set to "" to disable.
        public KeybindList MenuHotkey { get; set; } = KeybindList.Parse("F9");

        // Each key read the way 1.1.1 read it (AppearanceCategory.EffectiveKey). When several
        // keys read the same, the one 1.1.1 kept applies: the key already in that form, else the
        // first in the file. The others stay in the file but do nothing. Values may be null. Keys
        // that differ only in case are still separate here; ForcedEntries settles which applies.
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

        // The outfit picked for the slot this category names, or null. Keys that differ only in
        // case fill one slot; the one shown is the one the game uses (see ForcedEntries).
        public string GetOverride(string npcName, string category)
        {
            string key = this.SlotKey(npcName, category);
            return key is null ? null : this.SelectedOutfits[npcName][key];
        }

        public string GetSelectedOutfitId(string npcName, string category, string naturalOutfitId) =>
            this.GetOverride(npcName, category) ?? naturalOutfitId;

        public bool HasOverride(string npcName, string category) => this.GetOverride(npcName, category) is not null;

        // Every key that fills this slot goes, so a hand-written twin or case variant can't take over.
        public void ClearOverride(string npcName, string category)
        {
            if (this.SelectedOutfits.TryGetValue(npcName, out Dictionary<string, string> byCategory) && byCategory is not null)
            {
                foreach (string key in byCategory.Keys.Where(k => AppearanceCategory.IsSameSlot(AppearanceCategory.EffectiveKey(k), category)).ToList())
                {
                    byCategory.Remove(key);
                }
            }
        }

        // Staged in memory only; the menu's save callback writes it to disk. A key that already
        // fills this slot keeps its spelling.
        public void SetSelectedOutfitId(string npcName, string category, string outfitId)
        {
            if (!this.SelectedOutfits.TryGetValue(npcName, out Dictionary<string, string> byCategory) || byCategory is null)
            {
                byCategory = new Dictionary<string, string>();
                this.SelectedOutfits[npcName] = byCategory;
            }

            byCategory[this.SlotKey(npcName, category, includeEmpty: true) ?? category] = outfitId;
        }

        // Drops every pick for one character, staged in memory like any other edit. Only that
        // exact name goes: another spelling is a different entry in Data/Characters.
        public void ResetNpc(string npcName) => this.SelectedOutfits.Remove(npcName);

        public bool HasAnyPick(string npcName) =>
            this.SelectedOutfits.TryGetValue(npcName, out Dictionary<string, string> byCategory)
            && byCategory is not null
            && byCategory.Values.Any(outfitId => outfitId is not null);

        // The key, as written, that the menu reads and writes for this slot: among the keys that
        // apply (see EffectiveSources) and fill it, the first with a pick in CompareForTie order.
        // includeEmpty also accepts one whose value is null, so a pick reuses its spelling.
        private string SlotKey(string npcName, string category, bool includeEmpty = false)
        {
            if (!this.SelectedOutfits.TryGetValue(npcName, out Dictionary<string, string> byCategory) || byCategory is null)
            {
                return null;
            }

            List<(string Key, string Effective)> slot = EffectiveSources(byCategory)
                .Where(pair => AppearanceCategory.IsSameSlot(pair.Effective, category))
                .OrderBy(pair => pair.Effective, Comparer<string>.Create(AppearanceCategory.CompareForTie))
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

        // A hand-edited null crashed 1.1.1 on load. Either one means "nothing picked".
        public void RepairNulls()
        {
            this.SelectedOutfits ??= new();
            foreach (string npcName in this.SelectedOutfits.Where(npc => npc.Value is null).Select(npc => npc.Key).ToList())
            {
                this.SelectedOutfits[npcName] = new Dictionary<string, string>();
            }
        }

        // Renames a 1.0.1 "Beach" base to "Island", the spelling the menu writes, as 1.1.1 did
        // on load. Skipped when another key already fills that slot: both stay and 1.1.1's winner
        // keeps applying. Returns a warning for every key left doing nothing.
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
                    string renamed = AppearanceCategory.RenameLegacyBase(key);
                    string effective = AppearanceCategory.EffectiveKey(key);
                    bool hasTwin = byCategory.Keys.Any(other => other != key && AppearanceCategory.EffectiveKey(other) == effective);
                    if (renamed != key && !hasTwin)
                    {
                        RenameKeepingOrder(byCategory, key, renamed);
                    }
                }

                Dictionary<string, string> applied = EffectiveSources(byCategory).ToDictionary(pair => pair.Effective, pair => pair.Key);
                foreach (string key in byCategory.Keys)
                {
                    string winner = applied[AppearanceCategory.EffectiveKey(key)];
                    if (winner != key)
                    {
                        warnings.Add($"{npcName}: \"{key}\" in config.json is ignored because \"{winner}\" sets the same "
                            + "outfit slot. Both are kept in the file; delete the one you don't want.");
                    }
                }
            }
            return warnings;
        }

        // Pairs of (key as written, key as read) for the keys that apply, in file order.
        private static IEnumerable<(string Key, string Effective)> EffectiveSources(Dictionary<string, string> byCategory)
        {
            var winners = new Dictionary<string, string>();
            foreach (string key in byCategory.Keys.Where(k => AppearanceCategory.EffectiveKey(k) == k))
            {
                winners[key] = key;
            }
            foreach (string key in byCategory.Keys)
            {
                winners.TryAdd(AppearanceCategory.EffectiveKey(key), key);
            }

            return byCategory.Keys
                .Select(key => (Key: key, Effective: AppearanceCategory.EffectiveKey(key)))
                .Where(pair => winners[pair.Effective] == pair.Key);
        }

        // Dictionary order is file order, which decides which twin applies, so a rename must not
        // move the key to the end.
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

using System.Collections.Generic;
using System.Linq;

namespace NpcOutfitSelector
{
    internal sealed class OutfitPool
    {
        public bool Random { get; set; }

        // What config.json held for the slot when the list was saved. Another pick there wins over the list.
        public string Anchor { get; set; }

        public List<string> Outfits { get; set; } = new();

        public OutfitPool Clone() => new() { Random = this.Random, Anchor = this.Anchor, Outfits = new List<string>(this.Outfits) };

        public bool IsSameAs(OutfitPool other) =>
            this.Random == other.Random && this.Anchor == other.Anchor && this.Outfits.SequenceEqual(other.Outfits);
    }

    internal sealed class OutfitPools
    {
        // NPC -> category key -> list.
        public Dictionary<string, Dictionary<string, OutfitPool>> ByNpc { get; init; } = new();

        public bool HasRandom => this.All().Any(slot => slot.Pool.Random);

        public OutfitPool Get(string npcName, string category) =>
            this.KeyOf(npcName, category) is string key ? this.ByNpc[npcName][key] : null;

        public OutfitPool GetActive(string npcName, string category, ModConfig config) =>
            this.Get(npcName, category) is OutfitPool pool && IsActive(pool, npcName, category, config) ? pool : null;

        public OutfitPool GetOrAdd(string npcName, string category)
        {
            if (this.Get(npcName, category) is OutfitPool existing)
            {
                return existing;
            }
            if (!this.ByNpc.TryGetValue(npcName, out Dictionary<string, OutfitPool> byCategory))
            {
                this.ByNpc[npcName] = byCategory = new Dictionary<string, OutfitPool>();
            }
            return byCategory[category] = new OutfitPool();
        }

        public void Remove(string npcName, string category)
        {
            if (this.KeyOf(npcName, category) is string key)
            {
                this.ByNpc[npcName].Remove(key);
            }
        }

        public void ResetNpc(string npcName) => this.ByNpc.Remove(npcName);

        public bool HasAny(string npcName) =>
            this.ByNpc.TryGetValue(npcName, out Dictionary<string, OutfitPool> byCategory) && byCategory.Count > 0;

        // Otherwise picking the old anchor again later would bring the list back by surprise.
        public void HideOutdated(ModConfig config)
        {
            foreach ((string npcName, string category, OutfitPool pool) in this.All())
            {
                pool.Random = IsActive(pool, npcName, category, config);
            }
        }

        public OutfitPools Clone() => new()
        {
            ByNpc = this.ByNpc.ToDictionary(npc => npc.Key, npc => npc.Value.ToDictionary(slot => slot.Key, slot => slot.Value.Clone())),
        };

        public bool IsSameAs(OutfitPools other) =>
            this.All().Count() == other.All().Count()
            && this.All().All(slot => other.ByNpc.TryGetValue(slot.Npc, out Dictionary<string, OutfitPool> byCategory)
                && byCategory.TryGetValue(slot.Category, out OutfitPool pool) && pool.IsSameAs(slot.Pool));

        public IEnumerable<(string Npc, string Category, OutfitPool Pool)> All() =>
            this.ByNpc.SelectMany(npc => npc.Value.Select(slot => (npc.Key, slot.Key, slot.Value)));

        private static bool IsActive(OutfitPool pool, string npcName, string category, ModConfig config) =>
            pool.Random && config.GetOverride(npcName, CategoryKey.EffectiveKey(category)) == pool.Anchor;

        private string KeyOf(string npcName, string category) =>
            this.ByNpc.TryGetValue(npcName, out Dictionary<string, OutfitPool> byCategory)
                ? byCategory.Keys.FirstOrDefault(key => key == category)
                    ?? byCategory.Keys.FirstOrDefault(key => CategoryKey.IsSameSlot(CategoryKey.EffectiveKey(key), CategoryKey.EffectiveKey(category)))
                : null;
    }
}

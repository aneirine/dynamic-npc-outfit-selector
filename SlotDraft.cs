using System.Collections.Generic;
using System.Linq;
using StardewValley.GameData.Characters;

namespace NpcOutfitSelector
{
    // Unsaved picks of one NPC for one category key: a season, or any condition with weather and place.
    internal sealed class SlotDraft
    {
        private readonly ConfigDraft draft;
        private readonly NpcOutfits npc;
        private readonly string category;

        public SlotDraft(ConfigDraft draft, NpcOutfits npc, string category)
        {
            this.draft = draft;
            this.npc = npc;
            this.category = CategoryKey.EffectiveKey(category);
        }

        // With random on, the one outfit of the list that config.json gets.
        public string SavedId => this.draft.Current.GetOverride(this.npc.Name, this.category);

        public bool IsRandom => this.ActivePool is not null;

        // Only the installed ones.
        public List<CharacterAppearanceData> Outfits =>
            this.PickedIds.Select(this.Find).Where(outfit => outfit is not null).Distinct().ToList();

        public int MissingCount => this.PickedIds.Count(id => this.Find(id) is null);

        private OutfitPool ActivePool => this.draft.Pools.GetActive(this.npc.Name, this.category, this.draft.Current);

        private IEnumerable<string> PickedIds => this.ActivePool?.Outfits ?? new[] { this.SavedId }.Where(id => id is not null);

        // Replaces the pick or, with random on, ticks and unticks the outfit.
        public void Pick(string outfitId)
        {
            if (this.ActivePool is not OutfitPool pool)
            {
                this.SetSaved(outfitId);
                return;
            }

            if (pool.Outfits.RemoveAll(id => id == outfitId || this.Find(id)?.Id == outfitId) == 0)
            {
                pool.Outfits.Add(outfitId);
            }
            this.UpdateAnchor(pool);
        }

        public void Clear()
        {
            if (this.ActivePool is OutfitPool pool)
            {
                pool.Outfits.Clear();
                this.UpdateAnchor(pool);
            }
            else
            {
                this.SetSaved(null);
            }
        }

        // Turning random off hides the list, so turning it on again brings it back.
        public void SetRandom(bool isRandom)
        {
            if (isRandom == this.IsRandom)
            {
                return;
            }

            string current = this.SavedId;
            OutfitPool pool = this.draft.Pools.GetOrAdd(this.npc.Name, this.category);
            pool.Random = isRandom;
            if (isRandom)
            {
                if (current is not null && !pool.Outfits.Contains(current))
                {
                    pool.Outfits.Add(current);
                }
                this.UpdateAnchor(pool);
            }
            else if (pool.Outfits.All(id => id == current))
            {
                this.draft.Pools.Remove(this.npc.Name, this.category);
            }
        }

        private void UpdateAnchor(OutfitPool pool)
        {
            string current = this.SavedId;
            pool.Anchor = current is not null && pool.Outfits.Contains(current) && this.Find(current) is not null
                ? current
                : pool.Outfits.FirstOrDefault(id => this.Find(id) is not null) ?? pool.Outfits.FirstOrDefault();
            if (pool.Anchor != current)
            {
                this.SetSaved(pool.Anchor);
            }
        }

        private void SetSaved(string outfitId)
        {
            if (outfitId is null)
            {
                this.draft.Current.ClearOverride(this.npc.Name, this.category);
            }
            else
            {
                this.draft.Current.SetSelectedOutfitId(this.npc.Name, this.category, outfitId);
            }
        }

        private CharacterAppearanceData Find(string savedId) => LocalAssetScanner.FindSaved(this.npc.Outfits, savedId);
    }
}

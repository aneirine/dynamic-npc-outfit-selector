using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley.GameData.Characters;

namespace NpcOutfitSelector
{
    internal sealed record SeasonPick(string SavedId, CharacterAppearanceData Outfit, IReadOnlyList<string> NarrowerPicks);

    internal sealed class WardrobeModel
    {
        private readonly ConfigStore store;
        private readonly ConfigDraft draft;
        private readonly IReadOnlyList<NpcOutfits> npcs;
        private string search = "";

        public WardrobeModel(ConfigStore store, IReadOnlyList<NpcOutfits> npcs, string season)
        {
            this.store = store;
            this.draft = new ConfigDraft(store);
            this.npcs = npcs;
            this.VisibleNpcs = npcs;
            this.Season = season;
            this.Npc = npcs.FirstOrDefault(npc => store.Config.HasAnyPick(npc.Name)) ?? npcs.FirstOrDefault();
        }

        public IReadOnlyList<NpcOutfits> VisibleNpcs { get; private set; }

        public NpcOutfits Npc { get; private set; }

        public string Season { get; private set; }

        public string Search
        {
            get => this.search;
            set
            {
                this.search = value ?? "";
                this.VisibleNpcs = this.npcs
                    .Where(npc => npc.Name.Contains(this.search.Trim(), StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }
        }

        public bool HasUnsavedChanges => !PicksIn(this.draft.Current).SetEquals(PicksIn(this.store.Config));

        public bool CanReset => this.draft.Current.HasAnyPick(this.Npc.Name);

        public void SelectNpc(NpcOutfits npc) => this.Npc = npc;

        public void SelectSeason(string season) => this.Season = season;

        public SeasonPick PickFor(NpcOutfits npc, string season)
        {
            string savedId = this.draft.Current.GetOverride(npc.Name, season);
            return new SeasonPick(
                savedId,
                savedId is null ? null : LocalAssetScanner.FindSaved(npc.Outfits, savedId),
                this.OtherKeysOf(npc).Where(key => IsBase(key, season)).Select(OutfitLabels.Narrowing).ToList());
        }

        public void Pick(string outfitId) => this.draft.Current.SetSelectedOutfitId(this.Npc.Name, this.Season, outfitId);

        public void ClearPick() => this.draft.Current.ClearOverride(this.Npc.Name, this.Season);

        public void Reset() => this.draft.Current.ResetNpc(this.Npc.Name);

        public bool Save() => this.draft.Save();

        // Picks this window doesn't edit, the ones for the open season first.
        public IReadOnlyList<string> OtherConditions() =>
            this.OtherKeysOf(this.Npc)
                .OrderBy(key => IsBase(key, this.Season) ? 0 : 1)
                .Select(OutfitLabels.Condition)
                .ToList();

        private IEnumerable<string> OtherKeysOf(NpcOutfits npc) =>
            this.draft.Current.GetEffectivePicks(npc.Name)
                .Where(pick => pick.Value is not null && !CategoryKey.IsSeason(pick.Key))
                .Select(pick => pick.Key);

        private static bool IsBase(string key, string season) =>
            CategoryKey.Decompose(key).Base.Equals(season, StringComparison.OrdinalIgnoreCase);

        private static HashSet<(string Npc, string Key, string OutfitId)> PicksIn(ModConfig config) =>
            config.SelectedOutfits
                .Where(npc => npc.Value is not null)
                .SelectMany(npc => npc.Value.Where(pick => pick.Value is not null).Select(pick => (npc.Key, pick.Key, pick.Value)))
                .ToHashSet();
    }
}

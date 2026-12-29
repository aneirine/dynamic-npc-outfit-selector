using StardewModdingAPI.Utilities;

namespace NpcOutfitSelector
{
    internal sealed class ConfigDraft
    {
        private readonly ConfigStore store;
        private ModConfig edited;
        private OutfitPools editedPools;
        private bool isReset;

        public ConfigDraft(ConfigStore store)
        {
            this.store = store;
        }

        public ModConfig Current => this.edited ??= this.store.Config.Clone();

        public OutfitPools Pools => this.editedPools ??= this.SavedPools();

        public bool HasChangedPools => this.editedPools is not null && !this.editedPools.IsSameAs(this.SavedPools());

        // Doesn't start a draft: GMCM's keybinds page reads this without ever opening or closing our page.
        public KeybindList Hotkey => (this.edited ?? this.store.Config).MenuHotkey;

        public void Reload()
        {
            this.store.Reload();
            this.Discard();
        }

        public void Discard()
        {
            this.edited = null;
            this.editedPools = null;
            this.isReset = false;
        }

        public void ResetToDefaults()
        {
            this.edited = new ModConfig();
            this.editedPools = new OutfitPools();
            this.isReset = true;
        }

        public void ResetNpc(string npcName)
        {
            this.Current.ResetNpc(npcName);
            this.Pools.ResetNpc(npcName);
        }

        public bool Save()
        {
            bool wasReset = this.isReset;
            this.isReset = false;
            OutfitPools pools = this.Pools.Clone();
            pools.HideOutdated(this.Current);

            // config.json first: if the lists then can't be written, a list whose pick changed no longer applies.
            return this.store.Save(this.Current.Clone(), wasReset)
                && (pools.IsSameAs(this.store.Pools.Current) || this.store.Pools.Save(pools, wasReset));
        }

        public bool SaveHotkeyOnly()
        {
            KeybindList hotkey = this.Current.MenuHotkey;
            this.Reload();
            this.Current.MenuHotkey = hotkey;
            bool saved = this.Save();
            this.Discard();
            return saved;
        }

        private OutfitPools SavedPools()
        {
            OutfitPools saved = this.store.Pools.Current.Clone();
            if (this.store.LoadError is null)
            {
                saved.HideOutdated(this.store.Config);
            }
            return saved;
        }
    }
}

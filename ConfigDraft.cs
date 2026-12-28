using StardewModdingAPI.Utilities;

namespace NpcOutfitSelector
{
    internal sealed class ConfigDraft
    {
        private readonly ConfigStore store;
        private bool isReset;

        public ConfigDraft(ConfigStore store)
        {
            this.store = store;
        }

        public ModConfig Current { get; private set; } = new();

        public void Reload()
        {
            this.store.Reload();
            this.Discard();
        }

        public void Discard()
        {
            this.Current = this.store.Config.Clone();
            this.isReset = false;
        }

        public void ResetToDefaults()
        {
            this.Current = new ModConfig();
            this.isReset = true;
        }

        public bool Save()
        {
            bool wasReset = this.isReset;
            this.isReset = false;
            return this.store.Save(this.Current.Clone(), wasReset);
        }

        public bool SaveHotkeyOnly()
        {
            KeybindList hotkey = this.Current.MenuHotkey;
            this.Discard();
            this.Current.MenuHotkey = hotkey;
            return this.Save();
        }
    }
}

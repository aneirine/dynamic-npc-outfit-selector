using StardewModdingAPI.Utilities;

namespace NpcOutfitSelector
{
    internal sealed class ConfigDraft
    {
        private readonly ConfigStore store;
        private ModConfig edited;
        private bool isReset;

        public ConfigDraft(ConfigStore store)
        {
            this.store = store;
        }

        public ModConfig Current => this.edited ??= this.store.Config.Clone();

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
            this.isReset = false;
        }

        public void ResetToDefaults()
        {
            this.edited = new ModConfig();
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
            this.Reload();
            this.Current.MenuHotkey = hotkey;
            bool saved = this.Save();
            this.Discard();
            return saved;
        }
    }
}

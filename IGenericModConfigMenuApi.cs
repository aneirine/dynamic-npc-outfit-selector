using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;

namespace NpcOutfitSelector
{
    public interface IGenericModConfigMenuApi
    {
        void Register(IManifest mod, Action reset, Action save, bool titleScreenOnly = false);

        void Unregister(IManifest mod);

        void AddSectionTitle(IManifest mod, Func<string> text, Func<string> tooltip = null);

        void AddParagraph(IManifest mod, Func<string> text);

        void AddKeybindList(
            IManifest mod,
            Func<KeybindList> getValue,
            Action<KeybindList> setValue,
            Func<string> name = null,
            Func<string> tooltip = null,
            string fieldId = null);

        void AddTextOption(
            IManifest mod,
            Func<string> getValue,
            Action<string> setValue,
            Func<string> name,
            Func<string> tooltip = null,
            string[] choices = null,
            Func<string, string> formatChoice = null,
            string fieldId = null);

        void OnFieldChanged(IManifest mod, Action<string, object> onChange);

        void OpenModMenu(IManifest mod);

        void AddComplexOption(
            IManifest mod,
            Func<string> name,
            Action<SpriteBatch, Vector2> draw,
            Func<string> tooltip = null,
            Action beforeMenuOpened = null,
            Action beforeSave = null,
            Action afterSave = null,
            Action beforeReset = null,
            Action afterReset = null,
            Action beforeMenuClosed = null,
            Func<int> height = null,
            string fieldId = null);
    }

    // Separate, so a GMCM without this method keeps the rest of the API working.
    public interface IGenericModConfigMenuCurrentMenuApi
    {
        // mod is null on GMCM's shared keybinds page.
        bool TryGetCurrentMenu(out IManifest mod, out string page);
    }
}

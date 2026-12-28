using System.IO;
using StardewModdingAPI.Utilities;

namespace NpcOutfitSelector.Tests
{
    internal static class ConfigDraftTests
    {
        public static void Run()
        {
            using var folder = new TempFolder();
            var data = new FakeDataHelper(folder.Path);
            File.Copy(ConfigFileTests.FixturePath("config-1.1.2.json"), data.FullPath(ConfigStore.FileName));
            var store = new ConfigStore(data, folder.Path, new FakeMonitor());
            var draft = new ConfigDraft(store);
            string hotkey = Load(data).MenuHotkey.ToString();

            Assert.Section("The menu's draft: only Save reaches the config");
            draft.Reload();
            draft.Current.SetSelectedOutfitId("Haley", "Fall", "pack.New");
            draft.Current.MenuHotkey = KeybindList.Parse("F2");
            Assert.Equal("an edit stays out of the game's config", store.Config.GetOverride("Haley", "Fall") == "pack.New", false);
            draft.Discard();
            Assert.Equal("a cancelled pick is gone", draft.Current.GetOverride("Haley", "Fall") == "pack.New", false);
            Assert.Equal("and so is a cancelled hotkey", draft.Current.MenuHotkey.ToString(), hotkey);

            draft.Current.SetSelectedOutfitId("Haley", "Fall", "pack.New");
            Assert.Equal("saving works", draft.Save(), true);
            Assert.Equal("the pick is in the file", Load(data).GetOverride("Haley", "Fall"), "pack.New");
            draft.Current.ClearOverride("Haley", "Fall");
            Assert.Equal("later edits don't leak into the saved config", store.Config.GetOverride("Haley", "Fall"), "pack.New");

            Assert.Section("The shared keybinds page saves the hotkey and nothing else");
            draft.Current.MenuHotkey = KeybindList.Parse("F3");
            draft.SaveHotkeyOnly();
            Assert.Equal("the hotkey is saved", Load(data).MenuHotkey.ToString(), "F3");
            Assert.Equal("an unsaved edit isn't", Load(data).GetOverride("Haley", "Fall"), "pack.New");

            ModConfig byHand = Load(data);
            byHand.SetSelectedOutfitId("Sam", "Winter", "pack.ByHand");
            data.WriteJsonFile(ConfigStore.FileName, byHand);
            draft.Current.MenuHotkey = KeybindList.Parse("F4");
            draft.SaveHotkeyOnly();
            Assert.Equal("a pick typed into the file meanwhile stays", Load(data).GetOverride("Sam", "Winter"), "pack.ByHand");

            Assert.Section("Two split-screen players have a draft each");
            var second = new ConfigDraft(store);
            Assert.Equal("a player who never opened the page sees the saved hotkey", second.Hotkey.ToString(), "F4");
            draft.Current.SetSelectedOutfitId("Haley", "Winter", "pack.Unsaved");
            second.Reload();
            Assert.Equal("the other player opening the page keeps this one's picks", draft.Current.GetOverride("Haley", "Winter"), "pack.Unsaved");
            Assert.Equal("and doesn't see them", second.Current.GetOverride("Haley", "Winter") == "pack.Unsaved", false);
            second.Discard();
            draft.Current.MenuHotkey = KeybindList.Parse("F5");
            draft.Save();
            Assert.Equal("a saved hotkey reaches the other player", second.Hotkey.ToString(), "F5");

            Assert.Section("Default backs the file up, once");
            string resetBackup = data.FullPath(ConfigStore.ResetBackupFileName);
            draft.ResetToDefaults();
            draft.Discard();
            draft.Save();
            Assert.Equal("a discarded reset is an ordinary save", File.Exists(resetBackup), false);
            draft.ResetToDefaults();
            draft.Save();
            Assert.Equal("a reset makes its backup", File.Exists(resetBackup), true);
            Assert.Equal("and empties the picks", Load(data).SelectedOutfits.Count, 0);
        }

        private static ModConfig Load(FakeDataHelper data) => ConfigFileTests.Load(data, new FakeMonitor());
    }
}

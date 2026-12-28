using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;

namespace NpcOutfitSelector
{
    // No ReadConfig (it rewrites the file on read) and no temp file plus rename (it breaks Vortex's hard link).
    internal sealed class ConfigStore
    {
        public const string FileName = "config.json";
        public const string BackupFileName = "config.backup.json";
        public const string ResetBackupFileName = "config.before-reset.json";

        private readonly IDataHelper data;
        private readonly string folder;
        private readonly IMonitor monitor;
        private readonly HashSet<string> npcsPickedThisSession = new();
        private bool backedUpThisSession;
        private bool wasRead;

        public ConfigStore(IDataHelper data, string folder, IMonitor monitor)
        {
            this.data = data;
            this.folder = folder;
            this.monitor = monitor;
        }

        public ModConfig Config { get; private set; } = new();

        public string LoadError { get; private set; }

        public string EmptyFileWarning { get; private set; }

        public string RestoreHint { get; private set; } = "";

        // Includes NPCs whose picks were removed: they need repainting too.
        public IReadOnlyCollection<string> NpcsPickedThisSession => this.npcsPickedThisSession;

        public void EnsureRead()
        {
            if (!this.wasRead)
            {
                this.Reload();
            }
        }

        public void Reload()
        {
            this.wasRead = true;
            string path = this.PathOf(FileName);
            this.RefreshRestoreHint();

            ModConfig loaded;
            try
            {
                loaded = this.data.ReadJsonFile<ModConfig>(FileName);
            }
            catch (Exception ex)
            {
                this.LoadError = ex.Message;
                this.monitor.Log(
                    $"Could not read {path}. It has not been changed, and nothing will be saved over it "
                    + $"until it can be read: fix or remove it, then reopen the menu.{this.RestoreHint}\n{ex.Message}",
                    LogLevel.Error);
                return;
            }

            this.LoadError = null;
            this.EmptyFileWarning = null;

            // SMAPI returns null for an empty file too. Don't overwrite that one: the player may still restore it.
            if (loaded is null)
            {
                if (!File.Exists(path))
                {
                    this.CreateDefaultFile(path);
                }
                else if (this.RestoreHint != "")
                {
                    this.EmptyFileWarning = $"{FileName} is empty, so no outfits are picked.{this.RestoreHint}";
                    this.monitor.LogOnce($"{path} is empty.{this.RestoreHint}", LogLevel.Warn);
                }
                loaded = new ModConfig();
            }

            loaded.RepairNulls();
            foreach (string warning in loaded.MigrateLegacyKeys())
            {
                this.monitor.LogOnce(warning, LogLevel.Warn);
            }
            this.Use(loaded);
        }

        public bool Save(ModConfig config, bool isReset = false)
        {
            string path = this.PathOf(FileName);
            if (this.LoadError is not null)
            {
                this.monitor.Log($"Not saved: {path} could not be read, and saving would replace it.\n{this.LoadError}", LogLevel.Error);
                return false;
            }

            JObject file;
            try
            {
                file = this.data.ReadJsonFile<JObject>(FileName) ?? new JObject();
            }
            catch (Exception ex)
            {
                this.monitor.Log($"Not saved: {path} was changed since it was read and can no longer be read.\n{ex.Message}", LogLevel.Error);
                return false;
            }

            try
            {
                bool worthKeeping = File.Exists(path) && HasSettingsToKeep(file);
                if (!this.backedUpThisSession)
                {
                    if (worthKeeping)
                    {
                        CopyBackup(path, this.PathOf(BackupFileName));
                    }
                    this.backedUpThisSession = true;
                }
                if (isReset)
                {
                    if (worthKeeping)
                    {
                        CopyBackup(path, this.PathOf(ResetBackupFileName));
                        this.monitor.Log(
                            $"Reset: your previous settings were copied to {this.PathOf(ResetBackupFileName)}. "
                            + $"To undo the reset, close the game and replace {FileName} with that file.",
                            LogLevel.Info);
                    }
                    else if (File.Exists(this.PathOf(ResetBackupFileName)))
                    {
                        this.monitor.Log(
                            $"Reset: nothing was set, so {this.PathOf(ResetBackupFileName)} was left as it was. "
                            + "It still holds the settings from before the last reset that had any.",
                            LogLevel.Info);
                    }
                }
            }
            catch (Exception ex)
            {
                this.monitor.Log($"Not saved: could not back up {path} first.\n{ex.Message}", LogLevel.Error);
                return false;
            }
            finally
            {
                this.RefreshRestoreHint();
            }

            // Its own serializer, because other mods can change Newtonsoft's global defaults.
            SetField(file, nameof(ModConfig.SelectedOutfits), JObject.FromObject(config.SelectedOutfits, new JsonSerializer()));
            SetField(file, nameof(ModConfig.MenuHotkey), config.MenuHotkey is null ? JValue.CreateNull() : new JValue(config.MenuHotkey.ToString()));

            try
            {
                this.data.WriteJsonFile(FileName, file);
            }
            catch (Exception ex)
            {
                this.monitor.Log($"Could not save {path}.{this.RestoreHint}\n{ex.Message}", LogLevel.Error);
                return false;
            }

            this.Use(config);
            this.EmptyFileWarning = null;
            return true;
        }

        private void Use(ModConfig config)
        {
            this.Config = config;
            this.npcsPickedThisSession.UnionWith(config.SelectedOutfits.Keys);
        }

        // SMAPI matches field names ignoring case, and the last match in the file wins.
        private static void SetField(JObject file, string name, JToken value)
        {
            JProperty written = file.Properties().LastOrDefault(field => field.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (written is null)
            {
                file.Add(name, value);
            }
            else
            {
                written.Value = value;
            }
        }

        internal static bool HasSettingsToKeep(JObject file)
        {
            if (file is null)
            {
                return false;
            }

            JToken outfits = file.GetValue(nameof(ModConfig.SelectedOutfits), StringComparison.OrdinalIgnoreCase);
            bool hasPicks = outfits switch
            {
                null => false,
                JObject npcs => npcs.Properties().Any(npc => npc.Value is JObject slots
                    ? slots.Properties().Any(slot => slot.Value.Type != JTokenType.Null)
                    : npc.Value.Type != JTokenType.Null),
                _ => outfits.Type != JTokenType.Null,
            };
            return hasPicks || HasCustomHotkey(file);
        }

        private static bool HasCustomHotkey(JObject file)
        {
            JToken hotkey = file.GetValue(nameof(ModConfig.MenuHotkey), StringComparison.OrdinalIgnoreCase);
            if (hotkey is null)
            {
                return false;
            }
            if (hotkey.Type != JTokenType.String)
            {
                return true;
            }
            return !KeybindList.TryParse((string)hotkey, out KeybindList parsed, out _)
                || parsed.ToString() != new ModConfig().MenuHotkey.ToString();
        }

        private void RefreshRestoreHint()
        {
            this.RestoreHint = HasSettingsToKeep(this.TryRead(BackupFileName))
                ? $" {BackupFileName} beside it has an earlier copy: to go back to it, close the game "
                    + $"and replace {FileName} with it."
                : "";
        }

        // File.Copy keeps the read-only flag, which would block every later backup.
        private static void CopyBackup(string from, string to)
        {
            ClearReadOnly(to);
            File.Copy(from, to, overwrite: true);
            ClearReadOnly(to);
        }

        private static void ClearReadOnly(string path)
        {
            if (File.Exists(path) && File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly))
            {
                File.SetAttributes(path, File.GetAttributes(path) & ~FileAttributes.ReadOnly);
            }
        }

        private void CreateDefaultFile(string path)
        {
            try
            {
                this.data.WriteJsonFile(FileName, new ModConfig());
            }
            catch (Exception ex)
            {
                this.monitor.Log($"Could not create {path} with the default settings.\n{ex.Message}", LogLevel.Warn);
            }
        }

        private JObject TryRead(string fileName)
        {
            try
            {
                return this.data.ReadJsonFile<JObject>(fileName);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private string PathOf(string fileName) => Path.Combine(this.folder, fileName);
    }
}

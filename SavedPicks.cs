using StardewModdingAPI;
using StardewValley;

namespace NpcOutfitSelector
{
    internal static class SavedPicks
    {
        public static void ShowInGame(IGameContentHelper content, ConfigStore store)
        {
            content.InvalidateCache(OutfitCatalog.AssetName);
            if (Context.IsWorldReady)
            {
                // The game itself only looks again when an NPC changes location.
                foreach (string npcName in store.NpcsPickedThisSession)
                {
                    Game1.getCharacterFromName(npcName)?.reloadSprite(onlyAppearance: true);
                }
            }
        }

        public static string NoticeFor(ConfigStore store) =>
            store.LoadError is null
                ? store.EmptyFileWarning ?? (store.Pools.LoadError is null
                    ? null
                    : $"{PoolStore.FileName} could not be read, so random outfits are off. Your file hasn't been changed. "
                        + "Fix the mistake in it (or move it away to start over), then reopen this menu. The SMAPI log has the details.")
                : "config.json could not be read, so this page can't save. Your file hasn't been changed. "
                    + "Fix the mistake in it (or move it away to start over), then reopen this menu."
                    + store.RestoreHint + " The SMAPI log has the details.";
    }
}

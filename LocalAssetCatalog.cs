using System.Collections.Generic;
using System.Linq;
using StardewValley.GameData.Characters;

namespace NpcOutfitSelector
{
    internal sealed class LocalAssetCatalog
    {
        private readonly string modFolderPath;
        private HashSet<string> scannedNpcNames;
        private LocalAssetScan scan;

        public LocalAssetCatalog(string modFolderPath)
        {
            this.modFolderPath = modFolderPath;
        }

        public IReadOnlyList<string> Warnings => this.scan.Warnings;

        public Dictionary<string, List<CharacterAppearanceData>> OptionsFor(ICollection<string> npcNames)
        {
            if (this.scannedNpcNames?.SetEquals(npcNames) != true)
            {
                this.scan = LocalAssetScanner.Scan(this.modFolderPath, npcNames.ToList());
                this.scannedNpcNames = npcNames.ToHashSet();
            }
            return this.scan.Options;
        }

        public void RescanOnNextUse() => this.scannedNpcNames = null;
    }
}

using System;

namespace NpcOutfitSelector
{
    // LocalAsset::{npc}::{category}::{condition as in the file name}, saved in players' config.json forever.
    internal readonly record struct LocalAssetId(string NpcName, string Category, string RawCondition)
    {
        private const string Prefix = "LocalAsset::";

        public override string ToString() =>
            Prefix + string.Join(AppearanceConstants.KeySeparator, this.NpcName, this.Category, this.RawCondition);

        public static bool TryParse(string id, out LocalAssetId parsed)
        {
            parsed = default;
            if (id?.StartsWith(Prefix, StringComparison.Ordinal) != true)
            {
                return false;
            }

            string[] parts = id.Split(AppearanceConstants.KeySeparator);
            if (parts.Length < 4)
            {
                return false;
            }

            // The category can contain the separator itself.
            parsed = new LocalAssetId(parts[1], string.Join(AppearanceConstants.KeySeparator, parts[2..^1]), parts[^1]);
            return true;
        }

        public bool IsSameFile(LocalAssetId other) =>
            this.NpcName.Equals(other.NpcName, StringComparison.OrdinalIgnoreCase)
            && this.RawCondition.Equals(other.RawCondition, StringComparison.OrdinalIgnoreCase);
    }
}

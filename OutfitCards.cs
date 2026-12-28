using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewValley.GameData.Characters;

namespace NpcOutfitSelector
{
    internal sealed record OutfitCard(CharacterAppearanceData Outfit, Rectangle Preview)
    {
        // Without an Id there is nothing to save, so such an outfit is only shown.
        public bool IsSelectable => this.Outfit is null || !string.IsNullOrWhiteSpace(this.Outfit.Id);

        public bool IsNoOverride => this.Outfit is null;

        public Rectangle RadioButton => new(
            this.Preview.X + ((this.Preview.Width - OutfitCards.RadioSize) / 2),
            this.Preview.Bottom + OutfitCards.RadioGap,
            OutfitCards.RadioSize,
            OutfitCards.RadioSize);
    }

    internal static class OutfitCards
    {
        public const int PreviewWidth = 64;
        public const int PreviewHeight = 128;
        public const int RadioSize = 36;
        public const int RadioGap = 10;
        private const int Columns = 6;
        private const int RowHeight = PreviewHeight + RadioGap + RadioSize;

        public static List<OutfitCard> LayOut(IEnumerable<CharacterAppearanceData> outfits) =>
            outfits
                .Where(outfit => !string.IsNullOrWhiteSpace(outfit.Sprite))
                .Prepend(null)
                .Select((outfit, index) => new OutfitCard(
                    outfit, new Rectangle(index % Columns * PreviewWidth, index / Columns * RowHeight, PreviewWidth, PreviewHeight)))
                .ToList();

        public static int HeightOf(IReadOnlyCollection<OutfitCard> cards) =>
            (int)Math.Ceiling(cards.Count / (double)Columns) * RowHeight;

        public static float ScaleFor(Point frameSize) =>
            Math.Min(PreviewWidth / (float)frameSize.X, PreviewHeight / (float)frameSize.Y);

        public static Point FrameSizeOf(CharacterData npc) =>
            npc.Size.X > 0 && npc.Size.Y > 0 ? npc.Size : new Point(16, 32);
    }
}

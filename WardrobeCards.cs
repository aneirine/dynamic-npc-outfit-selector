using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewValley.GameData.Characters;

namespace NpcOutfitSelector
{
    internal sealed record WardrobeCard(CharacterAppearanceData Outfit, Rectangle Bounds)
    {
        public bool IsNoPick => this.Outfit is null;

        public bool HasId => this.Outfit is null || !string.IsNullOrWhiteSpace(this.Outfit.Id);

        public Rectangle Preview => new(
            this.Bounds.X + ((this.Bounds.Width - OutfitCards.PreviewWidth) / 2), this.Bounds.Y, OutfitCards.PreviewWidth, OutfitCards.PreviewHeight);

        public Rectangle RadioButton => new(
            this.Bounds.X + ((this.Bounds.Width - OutfitCards.RadioSize) / 2), this.Bounds.Bottom - OutfitCards.RadioSize, OutfitCards.RadioSize, OutfitCards.RadioSize);
    }

    internal sealed record WardrobeCards(IReadOnlyList<WardrobeCard> Cards, IReadOnlyList<(string Text, int Top)> Headers, int Height)
    {
        public const int CardWidth = 76;
        public const int CardHeight = OutfitCards.PreviewHeight + OutfitCards.RadioGap + OutfitCards.RadioSize;
        public const int HeaderHeight = 36;
        private const int RowGap = 14;

        public static WardrobeCards LayOut(IEnumerable<CharacterAppearanceData> outfits, string season, int width)
        {
            ILookup<bool, CharacterAppearanceData> bySeason = outfits
                .Where(outfit => !string.IsNullOrWhiteSpace(outfit.Sprite))
                .ToLookup(outfit => IsFor(outfit, season));
            int columns = Math.Max(1, width / CardWidth);

            var cards = new List<WardrobeCard>();
            var headers = new List<(string, int)>();
            int top = 0;
            void AddGroup(string header, IReadOnlyList<CharacterAppearanceData> group)
            {
                if (group.Count == 0)
                {
                    return;
                }
                headers.Add((header, top));
                top += HeaderHeight;
                for (int i = 0; i < group.Count; i++)
                {
                    cards.Add(new WardrobeCard(
                        group[i],
                        new Rectangle(i % columns * CardWidth, top + (i / columns * (CardHeight + RowGap)), CardWidth, CardHeight)));
                }
                top += ((group.Count + columns - 1) / columns * (CardHeight + RowGap));
            }

            AddGroup($"For {season}", bySeason[true].Prepend(null).ToList());
            AddGroup("Other outfits", bySeason[false].ToList());
            return new WardrobeCards(cards, headers, top);
        }

        private static bool IsFor(CharacterAppearanceData outfit, string season)
        {
            string category = AppearanceClassifier.Classify(outfit);
            return category == AppearanceConstants.DefaultAppearanceId
                || CategoryKey.Decompose(category).Base.Equals(season, StringComparison.OrdinalIgnoreCase);
        }
    }
}

using System;
using System.Linq;
using Microsoft.Xna.Framework;

namespace NpcOutfitSelector
{
    internal sealed class WardrobeLayout
    {
        public const int NpcRowHeight = 72;
        public const int ButtonHeight = 48;
        private const int CompactBelow = 700;
        private const int ScrollBarWidth = 24;
        private const int ModeWidth = 232;

        private WardrobeLayout()
        {
        }

        public Rectangle Window { get; private init; }

        // On a low screen the previews in the tiles make room for the outfit cards.
        public bool IsCompact { get; private init; }

        public Rectangle Search { get; private init; }

        public Rectangle NpcList { get; private init; }

        public Rectangle NpcTrack { get; private init; }

        public Rectangle Today { get; private init; }

        public Rectangle[] SeasonTiles { get; private init; }

        public Rectangle Heading { get; private init; }

        public Rectangle SameButton { get; private init; }

        public Rectangle RandomButton { get; private init; }

        // Beside the two buttons.
        public Rectangle OtherPicks { get; private init; }

        public Rectangle Cards { get; private init; }

        public Rectangle CardTrack { get; private init; }

        public Rectangle Footer { get; private init; }

        public static WardrobeLayout For(int screenWidth, int screenHeight)
        {
            bool isCompact = screenHeight < CompactBelow;
            int margin = screenHeight < 800 ? 16 : 32;
            int width = Math.Min(Math.Clamp(screenWidth * 65 / 100, 1240, 2000), screenWidth - (2 * margin));
            int height = Math.Min(Math.Clamp(screenHeight * 80 / 100, 900, 1500), screenHeight - (2 * margin));
            var window = new Rectangle((screenWidth - width) / 2, (screenHeight - height) / 2, width, height);

            int gap = isCompact ? 8 : 12;
            Rectangle inner = window;
            inner.Inflate(isCompact ? -20 : -28, isCompact ? -20 : -28);

            int listWidth = width < 1000 ? 212 : 268;
            var search = new Rectangle(inner.X, inner.Y, listWidth, 48);
            int listTop = search.Bottom + gap;
            var npcList = new Rectangle(inner.X, listTop, listWidth - ScrollBarWidth - 4, inner.Bottom - listTop);

            int left = inner.X + listWidth + (2 * gap);
            int rightWidth = inner.Right - left;
            var today = new Rectangle(left, inner.Y, rightWidth, isCompact ? 44 : 88);
            int tileTop = today.Bottom + gap;
            int tileHeight = isCompact ? 72 : 136;
            var heading = new Rectangle(left, tileTop + tileHeight + gap, rightWidth, ButtonHeight);
            var mode = new Rectangle(left, heading.Bottom + 4, ModeWidth, 44);
            var random = new Rectangle(mode.Right, mode.Y, ModeWidth, mode.Height);
            var footer = new Rectangle(left, inner.Bottom - ButtonHeight, rightWidth, ButtonHeight);
            int cardTop = mode.Bottom + 8;
            var cards = new Rectangle(left, cardTop, rightWidth - ScrollBarWidth - 4, footer.Y - gap - cardTop);

            return new WardrobeLayout
            {
                Window = window,
                IsCompact = isCompact,
                Search = search,
                NpcList = npcList,
                NpcTrack = TrackBeside(npcList),
                Today = today,
                SeasonTiles = SplitInto(AppearanceConstants.Seasons.Length, new Rectangle(left, tileTop, rightWidth, tileHeight), gap),
                Heading = heading,
                SameButton = mode,
                RandomButton = random,
                OtherPicks = new Rectangle(random.Right + 16, mode.Y, left + rightWidth - random.Right - 16, mode.Height),
                Cards = cards,
                CardTrack = TrackBeside(cards),
                Footer = footer,
            };
        }

        private static Rectangle TrackBeside(Rectangle view) => new(view.Right + 4, view.Y, ScrollBarWidth, view.Height);

        private static Rectangle[] SplitInto(int count, Rectangle row, int gap)
        {
            int width = (row.Width - ((count - 1) * gap)) / count;
            return Enumerable.Range(0, count).Select(i => new Rectangle(row.X + (i * (width + gap)), row.Y, width, row.Height)).ToArray();
        }
    }
}

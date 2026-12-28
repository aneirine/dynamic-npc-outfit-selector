using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley.GameData.Characters;

namespace NpcOutfitSelector.Tests
{
    internal static class MenuRowTests
    {
        public static void Run()
        {
            ClicksStayInsideTheVisiblePage();
            CardLayout();
            CardsThatCannotBeSaved();
            PreviewFrames();
        }

        private static void ClicksStayInsideTheVisiblePage()
        {
            Assert.Section("A row only takes clicks where the page shows it");
            var page = new Rectangle(40, 100, 1240, 500);
            var cutOff = new PageRows.DrawnRow(new FakeRow(174), new Point(60, 520), page);
            Assert.Equal("on its visible part", cutOff.Contains(new Point(80, 590)), true);
            Assert.Equal("where the page cuts it off, over Save and Cancel", cutOff.Contains(new Point(80, 640)), false);
            Assert.Equal("above the row", cutOff.Contains(new Point(80, 519)), false);
            var scrolledUp = new PageRows.DrawnRow(new FakeRow(174), new Point(60, 0), page);
            Assert.Equal("over the page title", scrolledUp.Contains(new Point(80, 60)), false);
            Assert.Equal("just under the title", scrolledUp.Contains(new Point(80, 120)), true);
            Assert.Equal("below the row", scrolledUp.Contains(new Point(80, 174)), false);
        }

        private static void CardLayout()
        {
            Assert.Section("Outfit cards: six in a row, no override first");
            List<OutfitCard> cards = OutfitCards.LayOut(Enumerable.Range(1, 6).Select(i => Outfit($"pack.{i}")));
            Assert.Equal("cards", cards.Count, 7);
            Assert.Equal("the first clears the pick", cards[0].IsNoOverride, true);
            Assert.Equal("then the outfits in order", cards[1].Outfit.Id, "pack.1");
            Assert.Equal("the sixth card ends the row", cards[5].Preview, new Rectangle(320, 0, 64, 128));
            Assert.Equal("the seventh starts the next", cards[6].Preview, new Rectangle(0, 174, 64, 128));
            Assert.Equal("its radio button is centred below it", cards[6].RadioButton, new Rectangle(14, 312, 36, 36));
            Assert.Equal("height", OutfitCards.HeightOf(cards), 348);
        }

        private static void CardsThatCannotBeSaved()
        {
            Assert.Section("Pack entries that can't be picked");
            List<OutfitCard> cards = OutfitCards.LayOut(new[] { Outfit(null), Outfit(" "), Outfit("pack.A"), new() { Id = "pack.NoSprite" } });
            Assert.Equal("an entry without a sprite has no card", cards.Count, 4);
            Assert.Equal("an entry without an id is shown but not selectable", cards[1].IsSelectable || cards[2].IsSelectable, false);
            Assert.Equal("the others are", cards[0].IsSelectable && cards[3].IsSelectable, true);
        }

        private static void PreviewFrames()
        {
            Assert.Section("Previews use the NPC's own frame size");
            Assert.Equal("most NPCs", OutfitCards.FrameSizeOf(new CharacterData()), new Point(16, 32));
            Assert.Equal("at the usual scale", OutfitCards.ScaleFor(new Point(16, 32)), 4f);
            Assert.Equal("Krobus and Dwarf", OutfitCards.FrameSizeOf(new CharacterData { Size = new Point(16, 24) }), new Point(16, 24));
            Assert.Equal("at the same scale", OutfitCards.ScaleFor(new Point(16, 24)), 4f);
            Assert.Equal("a wide NPC shrinks to fit", OutfitCards.ScaleFor(new Point(32, 32)), 2f);
            Assert.Equal("a broken size falls back", OutfitCards.FrameSizeOf(new CharacterData { Size = Point.Zero }), new Point(16, 32));
        }

        private static CharacterAppearanceData Outfit(string id) => new() { Id = id, Sprite = "Characters/Haley_A" };

        private sealed record FakeRow(int Height) : IPageRow
        {
            public void Draw(SpriteBatch spriteBatch, Point topLeft) { }

            public void Click(Point cursor, Point topLeft) { }
        }
    }
}

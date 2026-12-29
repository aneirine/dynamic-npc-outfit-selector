using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.GameData.Characters;
using StardewValley.Menus;

namespace NpcOutfitSelector
{
    internal sealed class AppearancePreviewGrid : IPageRow
    {
        private readonly OutfitPreviews previews;
        private readonly Point frameSize;
        private readonly List<OutfitCard> cards;

        public AppearancePreviewGrid(IGameContentHelper content, Point frameSize, IEnumerable<CharacterAppearanceData> outfits)
        {
            this.previews = new OutfitPreviews(content);
            this.frameSize = frameSize;
            this.cards = OutfitCards.LayOut(outfits);
            this.Height = OutfitCards.HeightOf(this.cards);
        }

        public int Height { get; }

        public Func<string> GetPickedId { get; init; }

        public Action<string> Pick { get; init; }

        public Action ClearPick { get; init; }

        public void Draw(SpriteBatch spriteBatch, Point topLeft)
        {
            Point cursor = PageRows.UiCursor;
            string pickedId = this.GetPickedId();
            OutfitCard hovered = null;

            foreach (OutfitCard card in this.cards)
            {
                Rectangle preview = At(card.Preview, topLeft);
                bool isHovered = preview.Contains(cursor);
                if (isHovered)
                {
                    hovered = card;
                }

                if (card.IsNoOverride)
                {
                    spriteBatch.Draw(Game1.staminaRect, preview, Color.White * 0.25f);
                }
                else if (this.TextureOf(card) is Texture2D texture)
                {
                    OutfitPreviews.Draw(spriteBatch, texture, this.frameSize, preview, isHovered);
                }

                if (this.IsClickable(card))
                {
                    DrawRadioButton(spriteBatch, At(card.RadioButton, topLeft), isChecked: card.Outfit?.Id == pickedId);
                }
            }

            if (hovered is not null)
            {
                IClickableMenu.drawToolTip(spriteBatch, TooltipFor(hovered), null, null);
            }
        }

        public void Click(Point cursor, Point topLeft)
        {
            OutfitCard clicked = this.cards.FirstOrDefault(
                card => At(card.RadioButton, topLeft).Contains(cursor) && this.IsClickable(card));
            if (clicked is null || clicked.Outfit?.Id == this.GetPickedId())
            {
                return;
            }

            Game1.playSound("drumkit6");
            if (clicked.IsNoOverride)
            {
                this.ClearPick();
            }
            else
            {
                this.Pick(clicked.Outfit.Id);
            }
        }

        private static Rectangle At(Rectangle bounds, Point topLeft) =>
            new(topLeft.X + bounds.X, topLeft.Y + bounds.Y, bounds.Width, bounds.Height);

        private static void DrawRadioButton(SpriteBatch spriteBatch, Rectangle bounds, bool isChecked) =>
            spriteBatch.Draw(
                Game1.mouseCursors, bounds, isChecked ? OptionsCheckbox.sourceRectChecked : OptionsCheckbox.sourceRectUnchecked, Color.White);

        private static string TooltipFor(OutfitCard card)
        {
            if (card.IsNoOverride)
            {
                return "No override\n(use the game's own choice)";
            }
            string id = card.IsSelectable ? card.Outfit.Id : "(no id, can't be picked)";
            return $"{id}\n{card.Outfit.Season?.ToString() ?? "any season"}";
        }

        private bool IsClickable(OutfitCard card) =>
            card.IsNoOverride || (card.IsSelectable && this.TextureOf(card) is not null);

        private Texture2D TextureOf(OutfitCard card) => this.previews.TextureOf(card.Outfit.Sprite, this.frameSize);
    }
}

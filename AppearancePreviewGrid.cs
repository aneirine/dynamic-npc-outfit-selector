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
        private const int TicksPerFrame = 8;
        private const int MaxWalkFrames = 4;

        private readonly IGameContentHelper content;
        private readonly Point frameSize;
        private readonly List<OutfitCard> cards;
        private readonly Dictionary<OutfitCard, Texture2D> textures = new();

        public AppearancePreviewGrid(IGameContentHelper content, Point frameSize, IEnumerable<CharacterAppearanceData> outfits)
        {
            this.content = content;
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
                    this.DrawPreview(spriteBatch, texture, preview, isHovered);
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

        private void DrawPreview(SpriteBatch spriteBatch, Texture2D texture, Rectangle preview, bool isWalking)
        {
            int walkFrames = Math.Min(MaxWalkFrames, texture.Width / this.frameSize.X);
            int frame = isWalking ? Game1.ticks / TicksPerFrame % walkFrames : 0;
            float scale = OutfitCards.ScaleFor(this.frameSize);
            spriteBatch.Draw(
                texture,
                new Vector2(preview.X, preview.Bottom - (this.frameSize.Y * scale)),
                new Rectangle(frame * this.frameSize.X, 0, this.frameSize.X, this.frameSize.Y),
                Color.White, 0f, Vector2.Zero, scale, SpriteEffects.None, 1f);
        }

        private Texture2D TextureOf(OutfitCard card)
        {
            if (!this.textures.TryGetValue(card, out Texture2D texture))
            {
                this.textures[card] = texture = this.LoadTexture(card.Outfit.Sprite);
            }
            return texture;
        }

        private Texture2D LoadTexture(string assetName)
        {
            try
            {
                Texture2D texture = this.content.Load<Texture2D>(assetName);
                bool fits = texture.Width >= this.frameSize.X && texture.Height >= this.frameSize.Y && texture.Width % this.frameSize.X == 0;
                return fits ? texture : null;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}

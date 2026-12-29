using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;

namespace NpcOutfitSelector
{
    internal sealed class MenuButton : IPageRow
    {
        private const int LabelPadding = 24;
        private const int NoteGap = 16;

        private static readonly Rectangle FrameSource = new(432, 439, 9, 9);

        public int Height => 48;

        public int MinWidth { get; init; } = 180;

        public int Width => Math.Max(this.MinWidth, (int)Game1.smallFont.MeasureString(this.Label()).X + (2 * LabelPadding));

        public Func<string> Label { get; init; }

        public Func<bool> IsEnabled { get; init; }

        public Action OnClick { get; init; }

        public Func<string> Note { get; init; } = () => null;

        public string Sound { get; init; } = "drumkit6";

        public void Draw(SpriteBatch spriteBatch, Point topLeft)
        {
            Rectangle bounds = this.BoundsAt(topLeft);
            float opacity = this.IsEnabled() ? 1f : 0.5f;
            IClickableMenu.drawTextureBox(
                spriteBatch, Game1.mouseCursors, FrameSource, bounds.X, bounds.Y, bounds.Width, bounds.Height,
                Color.White * opacity, 4f, drawShadow: false);

            string label = this.Label();
            float labelX = bounds.X + ((bounds.Width - Game1.smallFont.MeasureString(label).X) / 2f);
            this.DrawText(spriteBatch, label, labelX, bounds.Y, opacity);
            if (this.Note() is string note)
            {
                this.DrawText(spriteBatch, note, bounds.Right + NoteGap, bounds.Y, 0.75f);
            }
        }

        public void Click(Point cursor, Point topLeft)
        {
            if (this.IsEnabled() && this.BoundsAt(topLeft).Contains(cursor))
            {
                if (this.Sound is not null)
                {
                    Game1.playSound(this.Sound);
                }
                this.OnClick();
            }
        }

        private Rectangle BoundsAt(Point topLeft) => new(topLeft.X, topLeft.Y, this.Width, this.Height);

        private void DrawText(SpriteBatch spriteBatch, string text, float x, int top, float opacity)
        {
            float y = top + ((this.Height - Game1.smallFont.MeasureString(text).Y) / 2f);
            spriteBatch.DrawString(Game1.smallFont, text, new Vector2(x, y), Game1.textColor * opacity);
        }
    }
}

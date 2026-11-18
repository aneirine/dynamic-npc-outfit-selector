using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;

namespace NpcOutfitSelector
{
    // A clickable button on the mod's page ("Clear search", "Reset <NPC>"). GMCM has no button
    // primitive, so this is drawn into an AddComplexOption slot and hit-tested against our own
    // cursor reading — the same approach AppearancePreviewGrid already uses for its outfit cards.
    internal sealed class MenuButton : IDisposable
    {
        private const int MinButtonWidth = 180;
        private const int ButtonHeight = 48;
        private const int LabelPadding = 24;
        private const int NoteGap = 16;

        private static readonly Rectangle ButtonFrameSource = new(432, 439, 9, 9);

        private readonly IModHelper helper;
        private readonly Func<string> label;
        private readonly Func<bool> isEnabled;
        private readonly Action onClick;
        private readonly Func<string> note;
        private readonly string sound;

        // The game test driver reads these two by name; keep them.
        private Rectangle lastBounds;

        // GMCM only calls Draw() for rows scrolled into view; without this a scrolled-away button
        // keeps stale bounds and could swallow a click meant for something else.
        private bool isVisibleThisFrame;

        public int Height => ButtonHeight;

        // note: grey text drawn right of the button, or null for none.
        public MenuButton(IModHelper helper, Func<string> label, Func<bool> isEnabled, Action onClick, Func<string> note = null, string sound = "drumkit6")
        {
            this.helper = helper;
            this.label = label;
            this.isEnabled = isEnabled;
            this.onClick = onClick;
            this.note = note;
            this.sound = sound;
            this.helper.Events.Input.ButtonPressed += this.OnButtonPressed;
            this.helper.Events.Display.Rendering += this.OnRendering;
        }

        public void Dispose()
        {
            this.helper.Events.Input.ButtonPressed -= this.OnButtonPressed;
            this.helper.Events.Display.Rendering -= this.OnRendering;
        }

        private void OnRendering(object sender, RenderingEventArgs e)
        {
            this.isVisibleThisFrame = false;
        }

        public void Draw(SpriteBatch spriteBatch, Vector2 pos)
        {
            this.isVisibleThisFrame = true;

            // GMCM passes pos.X as the row's horizontal midpoint, which is also the centered
            // panel's centre — rebuild its left edge so the button lines up with the options above.
            int panelWidth = Math.Min(1200, Game1.uiViewport.Width - 200);
            int x = (int)pos.X - (panelWidth / 2);

            string text = this.label();
            Vector2 labelSize = Game1.smallFont.MeasureString(text);
            int width = Math.Max(MinButtonWidth, (int)labelSize.X + (2 * LabelPadding));
            this.lastBounds = new Rectangle(x, (int)pos.Y, width, ButtonHeight);

            // Dimmed when there's nothing to do, so it reads as unavailable rather than broken.
            bool enabled = this.isEnabled();
            IClickableMenu.drawTextureBox(
                spriteBatch,
                Game1.mouseCursors,
                ButtonFrameSource,
                this.lastBounds.X,
                this.lastBounds.Y,
                this.lastBounds.Width,
                this.lastBounds.Height,
                enabled ? Color.White : Color.White * 0.5f,
                4f,
                drawShadow: false);

            spriteBatch.DrawString(
                Game1.smallFont,
                text,
                new Vector2(
                    this.lastBounds.X + ((width - labelSize.X) / 2f),
                    this.lastBounds.Y + ((ButtonHeight - labelSize.Y) / 2f)),
                Game1.textColor * (enabled ? 1f : 0.5f));

            string noteText = this.note?.Invoke();
            if (!string.IsNullOrEmpty(noteText))
            {
                Vector2 noteSize = Game1.smallFont.MeasureString(noteText);
                spriteBatch.DrawString(
                    Game1.smallFont,
                    noteText,
                    new Vector2(this.lastBounds.Right + NoteGap, this.lastBounds.Y + ((ButtonHeight - noteSize.Y) / 2f)),
                    Game1.textColor * 0.75f);
            }
        }

        private void OnButtonPressed(object sender, ButtonPressedEventArgs e)
        {
            if (e.Button != SButton.MouseLeft || !this.isVisibleThisFrame || !this.isEnabled())
            {
                return;
            }

            // Not e.Cursor.GetScaledScreenPixels(): ButtonPressed fires outside UI mode, so that
            // returns zoom-space coords and misses whenever zoom and UI scale differ.
            if (!this.lastBounds.Contains(AppearancePreviewGrid.GetUiCursor()))
            {
                return;
            }

            Game1.playSound(this.sound);
            this.onClick();
        }
    }
}

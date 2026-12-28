using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;

namespace NpcOutfitSelector
{
    internal interface IPageRow
    {
        int Height { get; }

        void Draw(SpriteBatch spriteBatch, Point topLeft);

        void Click(Point cursor, Point topLeft);
    }

    // GMCM only draws custom rows, so clicks are matched here against what it drew last.
    internal sealed class PageRows
    {
        private readonly PerScreen<List<DrawnRow>> drawnThisFrame = new(() => new List<DrawnRow>());

        public PageRows(IModEvents events)
        {
            events.Display.Rendering += (_, _) => this.drawnThisFrame.Value.Clear();
            events.Input.ButtonPressed += this.OnButtonPressed;
        }

        public static int PanelWidth => Math.Min(1200, Game1.uiViewport.Width - 200);

        // GMCM passes the middle of the row, not its left edge.
        public static Point TopLeftOf(Vector2 rowPosition) => new((int)(rowPosition.X - (PanelWidth / 2f)), (int)rowPosition.Y);

        // ButtonPressed fires outside UI mode, where e.Cursor would be in zoom coordinates.
        public static Point UiCursor => new(Game1.getMouseX(ui_scale: true), Game1.getMouseY(ui_scale: true));

        public void Draw(IPageRow row, SpriteBatch spriteBatch, Vector2 rowPosition)
        {
            Point topLeft = TopLeftOf(rowPosition);
            // GMCM clips the page to this rectangle; what it cuts off must not take clicks.
            Rectangle visibleArea = spriteBatch.GraphicsDevice.ScissorRectangle;
            this.drawnThisFrame.Value.Add(new DrawnRow(row, topLeft, visibleArea));
            row.Draw(spriteBatch, topLeft);
        }

        private void OnButtonPressed(object sender, ButtonPressedEventArgs e)
        {
            if (e.Button != SButton.MouseLeft || this.drawnThisFrame.Value.Count == 0)
            {
                return;
            }

            Point cursor = UiCursor;
            foreach (DrawnRow drawn in this.drawnThisFrame.Value.Where(drawn => drawn.Contains(cursor)).ToList())
            {
                drawn.Row.Click(cursor, drawn.TopLeft);
            }
        }

        internal readonly record struct DrawnRow(IPageRow Row, Point TopLeft, Rectangle VisibleArea)
        {
            public bool Contains(Point cursor) =>
                this.VisibleArea.Contains(cursor)
                && cursor.Y >= this.TopLeft.Y
                && cursor.Y < this.TopLeft.Y + this.Row.Height;
        }
    }
}

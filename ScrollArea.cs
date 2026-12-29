using System;
using Microsoft.Xna.Framework;

namespace NpcOutfitSelector
{
    internal sealed class ScrollArea
    {
        private const int MinThumbHeight = 32;

        public Rectangle View { get; private set; }

        public int ContentHeight { get; private set; }

        public int Offset { get; private set; }

        public int MaxOffset => Math.Max(0, this.ContentHeight - this.View.Height);

        public bool CanScroll => this.MaxOffset > 0;

        // Where the content's own (0, 0) is on screen.
        public Point Origin => new(this.View.X, this.View.Y - this.Offset);

        public void Resize(Rectangle view, int contentHeight)
        {
            this.View = view;
            this.ContentHeight = contentHeight;
            this.ScrollTo(this.Offset);
        }

        public void ScrollTo(int offset) => this.Offset = Math.Clamp(offset, 0, this.MaxOffset);

        public void ScrollBy(int distance) => this.ScrollTo(this.Offset + distance);

        public void Reveal(int top, int height)
        {
            if (top < this.Offset)
            {
                this.ScrollTo(top);
            }
            else if (top + height > this.Offset + this.View.Height)
            {
                this.ScrollTo(top + height - this.View.Height);
            }
        }

        public Rectangle ThumbIn(Rectangle track)
        {
            if (!this.CanScroll)
            {
                return track;
            }
            int height = Math.Clamp(track.Height * this.View.Height / this.ContentHeight, Math.Min(MinThumbHeight, track.Height), track.Height);
            int top = (track.Height - height) * this.Offset / this.MaxOffset;
            return new Rectangle(track.X, track.Y + top, track.Width, height);
        }

        public void DragTo(int cursorY, Rectangle track)
        {
            int thumbHeight = this.ThumbIn(track).Height;
            int room = track.Height - thumbHeight;
            if (room > 0)
            {
                this.ScrollTo((int)Math.Round((cursorY - track.Y - (thumbHeight / 2.0)) * this.MaxOffset / room));
            }
        }
    }
}

using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;

namespace NpcOutfitSelector
{
    internal sealed class OutfitPreviews
    {
        private const int TicksPerFrame = 8;
        private const int MaxWalkFrames = 4;

        private readonly IGameContentHelper content;
        private readonly Dictionary<(string Asset, Point FrameSize), Texture2D> textures = new();

        public OutfitPreviews(IGameContentHelper content)
        {
            this.content = content;
        }

        // Null when it can't be loaded or isn't a sheet of frames this size.
        public Texture2D TextureOf(string assetName, Point frameSize)
        {
            if (!this.textures.TryGetValue((assetName, frameSize), out Texture2D texture))
            {
                this.textures[(assetName, frameSize)] = texture = this.Load(assetName, frameSize);
            }
            return texture;
        }

        // Stands on the bottom edge of the bounds, in their middle.
        public static void Draw(SpriteBatch spriteBatch, Texture2D texture, Point frameSize, Rectangle bounds, bool isWalking)
        {
            int walkFrames = Math.Min(MaxWalkFrames, texture.Width / frameSize.X);
            int frame = isWalking ? Game1.ticks / TicksPerFrame % walkFrames : 0;
            float scale = Math.Min(bounds.Width / (float)frameSize.X, bounds.Height / (float)frameSize.Y);
            spriteBatch.Draw(
                texture,
                new Vector2(bounds.X + (int)((bounds.Width - (frameSize.X * scale)) / 2f), bounds.Bottom - (frameSize.Y * scale)),
                new Rectangle(frame * frameSize.X, 0, frameSize.X, frameSize.Y),
                Color.White, 0f, Vector2.Zero, scale, SpriteEffects.None, 1f);
        }

        private Texture2D Load(string assetName, Point frameSize)
        {
            try
            {
                Texture2D texture = this.content.Load<Texture2D>(assetName);
                bool fits = texture.Width >= frameSize.X && texture.Height >= frameSize.Y && texture.Width % frameSize.X == 0;
                return fits ? texture : null;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}

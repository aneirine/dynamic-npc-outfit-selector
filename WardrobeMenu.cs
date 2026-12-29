using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace NpcOutfitSelector
{
    internal sealed class WardrobeMenu : IClickableMenu
    {
        private const int ScrollStep = 72;
        private const int TextPadding = 12;
        private const int MaxTilePreviews = 4;
        private const int TilePreviewWidth = 40;

        private static readonly Rectangle BoxSource = new(403, 373, 9, 9);
        private static readonly Rectangle TrackSource = new(403, 383, 6, 6);
        private static readonly Rectangle ThumbSource = new(435, 463, 6, 10);
        private static readonly Color RandomColor = new(52, 84, 156);
        private static readonly Color SelectedTint = Color.Wheat;

        private readonly IGameContentHelper content;
        private readonly ConfigStore store;
        private readonly WardrobeModel model;
        private readonly IReadOnlyList<(string Id, string Name)> mods;
        private readonly OutfitPreviews previews;
        private readonly TextBox searchBox;
        private readonly ScrollArea npcScroll = new();
        private readonly ScrollArea cardScroll = new();
        private readonly MenuButton resetButton;
        private readonly MenuButton cancelButton;
        private readonly MenuButton saveButton;
        private readonly MenuButton moreButton;

        private Point laidOutFor;
        private WardrobeLayout layout;
        private WardrobeCards cards;
        private TodayOutfit today;
        private NPC todayNpc;
        private ScrollArea dragged;
        private string saveResult;
        private string tooltip;

        public WardrobeMenu(IGameContentHelper content, ConfigStore store, WardrobeModel model, IReadOnlyList<(string Id, string Name)> mods)
        {
            this.content = content;
            this.store = store;
            this.model = model;
            this.mods = mods;
            this.previews = new OutfitPreviews(content);
            this.searchBox = new TextBox(Game1.content.Load<Texture2D>("LooseSprites\\textBox"), null, Game1.smallFont, Game1.textColor)
            {
                TitleText = "Find a character",
            };

            this.resetButton = new MenuButton
            {
                MinWidth = 0,
                Label = () => $"Reset {this.model.Npc.Name}",
                IsEnabled = () => this.model.CanReset,
                OnClick = this.model.Reset,
                Sound = "trashcan",
            };
            this.cancelButton = new MenuButton
            {
                MinWidth = 0,
                Label = () => this.model.HasUnsavedChanges ? "Cancel" : "Close",
                IsEnabled = () => true,
                OnClick = () => this.exitThisMenu(),
                Sound = null,
            };
            this.saveButton = new MenuButton
            {
                MinWidth = 0,
                Label = () => "Save",
                IsEnabled = () => this.model.HasUnsavedChanges && this.store.LoadError is null,
                OnClick = this.Save,
                Sound = "coin",
            };
            this.moreButton = new MenuButton
            {
                MinWidth = 0,
                Label = () => "Weather, festivals...",
                IsEnabled = () => !this.model.HasUnsavedChanges,
                OnClick = this.LeaveForMoreConditions,
            };

            this.Relayout();
            this.RefreshToday();
            this.RevealNpc();
            this.RevealPick();
        }

        // Null without GMCM, which has the page for the other conditions.
        public Action OpenMoreConditions { get; init; }

        public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds) => this.Relayout();

        // Snapping needs a component for every control; until then the stick moves a free cursor.
        public override bool overrideSnappyMenuCursorMovementBan() => true;

        public override void update(GameTime time)
        {
            if (this.laidOutFor != ScreenSize())
            {
                this.Relayout();
            }
            if (this.searchBox.Text != this.model.Search)
            {
                this.model.Search = this.searchBox.Text;
                this.npcScroll.Resize(this.layout.NpcList, this.model.VisibleNpcs.Count * WardrobeLayout.NpcRowHeight);
                this.npcScroll.ScrollTo(0);
            }
        }

        public override void receiveKeyPress(Keys key)
        {
            if (this.searchBox.Selected)
            {
                if (key == Keys.Escape)
                {
                    this.searchBox.Selected = false;
                }
                return;
            }
            if (key == Keys.Escape)
            {
                this.exitThisMenu();
                return;
            }
            base.receiveKeyPress(key);
        }

        public override void receiveGamePadButton(Buttons button)
        {
            if (button == Buttons.B)
            {
                this.searchBox.Selected = false;
            }
        }

        public override void receiveScrollWheelAction(int direction)
        {
            Point cursor = Cursor();
            ScrollArea area = cursor.X < this.layout.Today.X ? this.npcScroll : this.cardScroll;
            area.ScrollBy(-Math.Sign(direction) * ScrollStep);
        }

        public override void receiveLeftClick(int x, int y, bool playSound = true)
        {
            var cursor = new Point(x, y);
            if (this.upperRightCloseButton.containsPoint(x, y))
            {
                this.exitThisMenu(playSound);
                return;
            }

            this.searchBox.Update();
            if (this.searchBox.Selected)
            {
                return;
            }

            foreach ((MenuButton button, Point topLeft) in this.PlacedButtons())
            {
                button.Click(cursor, topLeft);
            }
            if (Game1.activeClickableMenu != this)
            {
                return;
            }

            if (this.TryStartDrag(cursor, this.npcScroll, this.layout.NpcTrack) || this.TryStartDrag(cursor, this.cardScroll, this.layout.CardTrack))
            {
                return;
            }
            this.ClickNpc(cursor);
            this.ClickSeason(cursor);
            this.ClickMode(cursor);
            this.ClickCard(cursor);
        }

        public override void leftClickHeld(int x, int y) =>
            this.dragged?.DragTo(y, this.dragged == this.npcScroll ? this.layout.NpcTrack : this.layout.CardTrack);

        public override void releaseLeftClick(int x, int y) => this.dragged = null;

        public override void draw(SpriteBatch b)
        {
            this.tooltip = null;
            if (!Game1.options.showClearBackgrounds)
            {
                b.Draw(Game1.fadeToBlackRect, new Rectangle(0, 0, Game1.uiViewport.Width, Game1.uiViewport.Height), Color.Black * 0.6f);
            }
            drawTextureBox(b, this.xPositionOnScreen, this.yPositionOnScreen, this.width, this.height, Color.White);

            this.DrawSearch(b);
            this.DrawClipped(b, this.npcScroll, this.DrawNpcs);
            DrawScrollBar(b, this.npcScroll, this.layout.NpcTrack);

            this.DrawToday(b);
            for (int i = 0; i < AppearanceConstants.Seasons.Length; i++)
            {
                this.DrawSeason(b, AppearanceConstants.Seasons[i], this.layout.SeasonTiles[i]);
            }
            this.DrawHeading(b);
            this.DrawClipped(b, this.cardScroll, this.DrawCards);
            DrawScrollBar(b, this.cardScroll, this.layout.CardTrack);
            this.DrawFooter(b);

            base.draw(b);
            if (this.tooltip is not null)
            {
                drawHoverText(b, this.tooltip, Game1.smallFont);
            }
            this.drawMouse(b);
        }

        protected override void cleanupBeforeExit() => this.searchBox.Selected = false;

        private static Point ScreenSize() => new(Game1.uiViewport.Width, Game1.uiViewport.Height);

        private static Point Cursor() => new(Game1.getMouseX(), Game1.getMouseY());

        private void Relayout()
        {
            this.laidOutFor = ScreenSize();
            this.layout = WardrobeLayout.For(this.laidOutFor.X, this.laidOutFor.Y);
            this.initialize(
                this.layout.Window.X, this.layout.Window.Y, this.layout.Window.Width, this.layout.Window.Height, showUpperRightCloseButton: true);
            this.searchBox.X = this.layout.Search.X;
            this.searchBox.Y = this.layout.Search.Y;
            this.searchBox.Width = this.layout.Search.Width;
            this.dragged = null;
            this.npcScroll.Resize(this.layout.NpcList, this.model.VisibleNpcs.Count * WardrobeLayout.NpcRowHeight);
            this.LayOutCards();
        }

        private void LayOutCards()
        {
            this.cards = WardrobeCards.LayOut(this.model.Npc.Outfits, this.model.Season, this.layout.Cards.Width);
            this.cardScroll.Resize(this.layout.Cards, this.cards.Height);
        }

        private void RevealNpc()
        {
            int index = this.model.VisibleNpcs.ToList().IndexOf(this.model.Npc);
            if (index >= 0)
            {
                this.npcScroll.Reveal(index * WardrobeLayout.NpcRowHeight, WardrobeLayout.NpcRowHeight);
            }
        }

        private void RevealPick()
        {
            this.cardScroll.ScrollTo(0);
            if (this.cards.Cards.FirstOrDefault(this.IsPicked) is WardrobeCard picked)
            {
                this.cardScroll.Reveal(picked.Bounds.Y, picked.Bounds.Height);
            }
        }

        private void RefreshToday()
        {
            this.todayNpc = Game1.getCharacterFromName(this.model.Npc.Name);
            this.today = this.todayNpc is null
                ? null
                : TodayOutfit.From(this.todayNpc.LastAppearanceId, this.model.Npc, TodaysPicks.From(this.store));
        }

        private void Save()
        {
            this.saveResult = this.model.Save() ? "Saved" : "Not saved, see the SMAPI log";
            SavedPicks.ShowInGame(this.content, this.store);
            this.RefreshToday();
        }

        private void LeaveForMoreConditions()
        {
            this.exitThisMenuNoSound();
            this.OpenMoreConditions();
        }

        private IEnumerable<(MenuButton Button, Point TopLeft)> PlacedButtons()
        {
            Rectangle footer = this.layout.Footer;
            int saveX = footer.Right - this.saveButton.Width;
            yield return (this.resetButton, footer.Location);
            yield return (this.cancelButton, new Point(saveX - 12 - this.cancelButton.Width, footer.Y));
            yield return (this.saveButton, new Point(saveX, footer.Y));
            if (this.OpenMoreConditions is not null)
            {
                yield return (this.moreButton, new Point(this.layout.Heading.Right - this.moreButton.Width, this.layout.Heading.Y + 6));
            }
        }

        private bool TryStartDrag(Point cursor, ScrollArea area, Rectangle track)
        {
            if (!area.CanScroll || !track.Contains(cursor))
            {
                return false;
            }
            this.dragged = area;
            area.DragTo(cursor.Y, track);
            return true;
        }

        private void ClickNpc(Point cursor)
        {
            if (this.NpcAt(cursor) is NpcOutfits npc && npc != this.model.Npc)
            {
                Game1.playSound("smallSelect");
                this.model.SelectNpc(npc);
                this.LayOutCards();
                this.RevealPick();
                this.RefreshToday();
            }
        }

        private void ClickSeason(Point cursor)
        {
            int index = Array.FindIndex(this.layout.SeasonTiles, tile => tile.Contains(cursor));
            if (index >= 0 && AppearanceConstants.Seasons[index] != this.model.Season)
            {
                Game1.playSound("smallSelect");
                this.model.SelectSeason(AppearanceConstants.Seasons[index]);
                this.LayOutCards();
                this.RevealPick();
            }
        }

        private void ClickMode(Point cursor)
        {
            bool isRandom = this.layout.RandomButton.Contains(cursor);
            if ((isRandom || this.layout.SameButton.Contains(cursor)) && isRandom != this.model.IsRandom && this.model.CanUseRandom)
            {
                Game1.playSound("drumkit6");
                this.saveResult = null;
                this.model.SetRandom(isRandom);
                this.RevealPick();
            }
        }

        private void ClickCard(Point cursor)
        {
            if (this.CardAt(cursor) is not WardrobeCard card || !this.CanPick(card)
                || (this.IsPicked(card) && (card.IsNoPick || !this.model.IsRandom)))
            {
                return;
            }

            Game1.playSound("drumkit6");
            this.saveResult = null;
            if (card.IsNoPick)
            {
                this.model.ClearPick();
            }
            else
            {
                this.model.Pick(card.Outfit.Id);
            }
        }

        private NpcOutfits NpcAt(Point cursor)
        {
            if (!this.npcScroll.View.Contains(cursor))
            {
                return null;
            }
            return this.model.VisibleNpcs.ElementAtOrDefault((cursor.Y - this.npcScroll.Origin.Y) / WardrobeLayout.NpcRowHeight);
        }

        private WardrobeCard CardAt(Point cursor)
        {
            if (!this.cardScroll.View.Contains(cursor))
            {
                return null;
            }
            Point inContent = cursor - this.cardScroll.Origin;
            return this.cards.Cards.FirstOrDefault(card => card.Bounds.Contains(inContent));
        }

        private bool CanPick(WardrobeCard card) => card.IsNoPick || (card.HasId && this.TextureOf(this.model.Npc, card.Outfit) is not null);

        private bool IsPicked(WardrobeCard card)
        {
            SeasonPick pick = this.model.PickFor(this.model.Npc, this.model.Season);
            return card.IsNoPick ? pick.SavedId is null : pick.Outfits.Any(outfit => outfit.Id == card.Outfit.Id);
        }

        private Texture2D TextureOf(NpcOutfits npc, StardewValley.GameData.Characters.CharacterAppearanceData outfit) =>
            this.previews.TextureOf(outfit.Sprite, OutfitCards.FrameSizeOf(npc.Data));

        private void DrawSearch(SpriteBatch b)
        {
            this.searchBox.Draw(b, drawShadow: false);
            if (this.searchBox.Text == "" && !this.searchBox.Selected)
            {
                DrawText(b, "Find a character", new Rectangle(this.layout.Search.X + 16, this.layout.Search.Y, this.layout.Search.Width - 24, 48), 0.5f);
            }
        }

        private void DrawNpcs(SpriteBatch b)
        {
            Point cursor = Cursor();
            NpcOutfits hovered = this.NpcAt(cursor);
            for (int i = 0; i < this.model.VisibleNpcs.Count; i++)
            {
                var row = new Rectangle(
                    this.npcScroll.Origin.X, this.npcScroll.Origin.Y + (i * WardrobeLayout.NpcRowHeight),
                    this.npcScroll.View.Width, WardrobeLayout.NpcRowHeight);
                if (row.Intersects(this.npcScroll.View))
                {
                    this.DrawNpc(b, this.model.VisibleNpcs[i], row, isHovered: this.model.VisibleNpcs[i] == hovered);
                }
            }
        }

        private void DrawNpc(SpriteBatch b, NpcOutfits npc, Rectangle row, bool isHovered)
        {
            if (npc == this.model.Npc)
            {
                DrawBox(b, row, SelectedTint);
            }
            else if (isHovered)
            {
                b.Draw(Game1.staminaRect, row, Color.White * 0.25f);
            }

            var face = new Rectangle(row.X + 6, row.Y + 4, 64, 64);
            Texture2D portrait = this.previews.TextureOf(npc.Outfits[0].Portrait, new Point(64, 64));
            if (portrait is not null)
            {
                b.Draw(portrait, face, new Rectangle(0, 0, 64, 64), Color.White);
            }
            else if (this.TextureOf(npc, npc.Outfits[0]) is Texture2D sprite)
            {
                OutfitPreviews.Draw(b, sprite, OutfitCards.FrameSizeOf(npc.Data), face, isWalking: false);
            }

            int textX = face.Right + 8;
            DrawText(b, npc.Name, new Rectangle(textX, face.Y, row.Right - textX - 6, face.Height));
        }

        private void DrawToday(SpriteBatch b)
        {
            Rectangle strip = this.layout.Today;
            DrawBox(b, strip, Color.White);
            string title = this.today is null ? $"{this.model.Npc.Name} isn't in this save right now." : $"Today: {this.today.Name}";
            string reason = this.today?.Reason ?? "";

            if (this.layout.IsCompact)
            {
                DrawText(b, $"{title}  {reason}".Trim(), Inset(strip));
            }
            else
            {
                int textX = strip.X + TextPadding;
                if (this.todayNpc?.Sprite?.Texture is Texture2D texture)
                {
                    Point frameSize = OutfitCards.FrameSizeOf(this.model.Npc.Data);
                    OutfitPreviews.Draw(b, texture, frameSize, new Rectangle(strip.X + 12, strip.Y + 10, 48, 68), isWalking: false);
                    textX += 60;
                }
                DrawText(b, title, new Rectangle(textX, strip.Y + 10, strip.Right - textX - TextPadding, 34));
                DrawText(b, reason, new Rectangle(textX, strip.Y + 44, strip.Right - textX - TextPadding, 34), 0.75f);
            }
            if (reason != "" && strip.Contains(Cursor()))
            {
                this.tooltip = $"{title}\n{reason}\nWhat {this.model.Npc.Name} is wearing in the game now. It changes after you save.";
            }
        }

        private void DrawSeason(SpriteBatch b, string season, Rectangle tile)
        {
            SeasonPick pick = this.model.PickFor(this.model.Npc, season);
            bool isOpen = season == this.model.Season;
            bool isHovered = tile.Contains(Cursor());
            DrawBox(b, tile, isOpen ? SelectedTint : isHovered ? Color.White : Color.White * 0.8f);
            if (isOpen)
            {
                b.Draw(Game1.staminaRect, new Rectangle(tile.X + 8, tile.Bottom - 8, tile.Width - 16, 4), Game1.textColor);
            }

            DrawText(b, season, new Rectangle(tile.X + 10, tile.Y + 6, tile.Width - 20, 32), isCentered: true);
            var line = new Rectangle(tile.X + 10, tile.Bottom - 42, tile.Width - 20, 32);
            string status = OutfitLabels.SeasonStatus(pick, text => Game1.smallFont.MeasureString(text).X <= line.Width);
            DrawText(
                b, status, line, pick.SavedId is null ? 0.6f : 1f, isCentered: true, color: pick.IsRandom && pick.Outfits.Count > 0 ? RandomColor : null);
            if (!this.layout.IsCompact)
            {
                this.DrawTilePreviews(b, pick, new Rectangle(tile.X + 8, tile.Y + 36, tile.Width - 16, 60), isHovered);
            }

            if (isHovered)
            {
                this.tooltip = SeasonTooltip(season, pick);
            }
        }

        private void DrawTilePreviews(SpriteBatch b, SeasonPick pick, Rectangle area, bool isWalking)
        {
            List<Texture2D> textures = pick.Outfits
                .Select(outfit => this.TextureOf(this.model.Npc, outfit))
                .Where(texture => texture is not null)
                .Take(MaxTilePreviews)
                .ToList();
            int left = area.Center.X - (textures.Count * TilePreviewWidth / 2);
            for (int i = 0; i < textures.Count; i++)
            {
                var bounds = new Rectangle(left + (i * TilePreviewWidth), area.Y, TilePreviewWidth, area.Height);
                OutfitPreviews.Draw(b, textures[i], OutfitCards.FrameSizeOf(this.model.Npc.Data), bounds, isWalking);
            }
        }

        private static string SeasonTooltip(string season, SeasonPick pick)
        {
            string text = pick.IsRandom && pick.SavedId is not null
                ? $"{season}: one of {pick.Outfits.Count} outfits each day." + MissingNote(pick)
                : pick.SavedId is null
                ? $"{season}: the game or your outfit mods decide."
                : pick.Outfit is null
                    ? $"{season}: {pick.SavedId}\nThis outfit isn't installed now. The pick is kept."
                    : $"{season}: {pick.SavedId}";
            return pick.NarrowerPicks.Count > 0
                ? $"{text}\nAnother outfit when it's:\n{string.Join("\n", pick.NarrowerPicks.Select(condition => "- " + condition))}"
                : text;
        }

        private static string MissingNote(SeasonPick pick) =>
            pick.MissingCount == 0 ? "" : $"\n{pick.MissingCount} more in the list aren't installed now. They are kept.";

        private void DrawHeading(SpriteBatch b)
        {
            Rectangle heading = this.layout.Heading;
            int width = heading.Width - (this.OpenMoreConditions is null ? 0 : this.moreButton.Width + 12);
            string outfits = this.model.IsRandom ? "outfits" : "outfit";
            DrawText(b, $"{this.model.Season} {outfits} for {this.model.Npc.Name}", new Rectangle(heading.X, heading.Y, width, heading.Height));

            this.DrawMode(
                b, this.layout.SameButton, "Always the same", isOn: !this.model.IsRandom,
                $"{this.model.Npc.Name} wears one outfit all {this.model.Season}.\nThe random list is kept for later.");
            this.DrawMode(
                b, this.layout.RandomButton, "Random each day", isOn: this.model.IsRandom,
                this.model.CanUseRandom
                    ? "Tick several outfits: each morning one of them is chosen,\nand never the same one two days in a row."
                    : $"Off: {PoolStore.FileName} has a mistake. See the SMAPI log.");

            IReadOnlyList<string> others = this.model.OtherConditions();
            if (others.Count > 0)
            {
                Rectangle line = this.layout.OtherPicks;
                DrawText(b, "Also: " + string.Join("; ", others), line, 0.75f);
                if (line.Contains(Cursor()))
                {
                    this.tooltip = "Also picked, and used instead when it applies:\n" + string.Join("\n", others.Take(12))
                        + (others.Count > 12 ? $"\n...and {others.Count - 12} more" : "");
                }
            }
        }

        private void DrawMode(SpriteBatch b, Rectangle bounds, string label, bool isOn, string help)
        {
            bool isHovered = bounds.Contains(Cursor());
            DrawBox(b, bounds, isOn ? SelectedTint : isHovered ? Color.White : Color.White * 0.8f);
            DrawText(b, label, bounds, isOn ? 1f : 0.6f, isCentered: true);
            if (isOn)
            {
                b.Draw(Game1.staminaRect, new Rectangle(bounds.X + 8, bounds.Bottom - 8, bounds.Width - 16, 4), Game1.textColor);
            }
            if (isHovered)
            {
                this.tooltip = help;
            }
        }

        private void DrawCards(SpriteBatch b)
        {
            Point origin = this.cardScroll.Origin;
            foreach ((string text, int top) in this.cards.Headers)
            {
                DrawText(b, text, new Rectangle(origin.X + 2, origin.Y + top, this.cardScroll.View.Width, WardrobeCards.HeaderHeight), 0.75f);
            }

            WardrobeCard hovered = this.CardAt(Cursor());
            foreach (WardrobeCard card in this.cards.Cards)
            {
                if (At(card.Bounds, origin).Intersects(this.cardScroll.View))
                {
                    this.DrawCard(b, card, origin, isHovered: card == hovered);
                }
            }
            if (hovered is not null)
            {
                this.tooltip = this.TooltipFor(hovered);
            }
        }

        private void DrawCard(SpriteBatch b, WardrobeCard card, Point origin, bool isHovered)
        {
            if (card.IsNoPick)
            {
                b.Draw(Game1.staminaRect, At(card.Preview, origin), Color.White * (isHovered ? 0.4f : 0.25f));
            }
            else if (this.TextureOf(this.model.Npc, card.Outfit) is Texture2D texture)
            {
                OutfitPreviews.Draw(b, texture, OutfitCards.FrameSizeOf(this.model.Npc.Data), At(card.Preview, origin), isHovered);
            }
            if (this.CanPick(card))
            {
                b.Draw(
                    Game1.mouseCursors, At(card.RadioButton, origin),
                    this.IsPicked(card) ? OptionsCheckbox.sourceRectChecked : OptionsCheckbox.sourceRectUnchecked, Color.White);
            }
        }

        private string TooltipFor(WardrobeCard card)
        {
            if (card.IsNoPick)
            {
                return "No pick\nThe game or your outfit mods decide.";
            }
            if (!card.HasId)
            {
                return "(no id, can't be picked)";
            }
            string id = card.Outfit.Id;
            string source = LocalAssetId.TryParse(id, out _) ? "Your own PNG" : OutfitLabels.ModOf(id, this.mods) ?? id;
            string name = OutfitLabels.Short(id, this.model.Npc.Name);
            string text = source == name ? name : $"{name}\n{source}";
            return this.CanPick(card) ? text : $"{text}\nIts image can't be loaded, so it can't be picked.";
        }

        private void DrawFooter(SpriteBatch b)
        {
            foreach ((MenuButton button, Point topLeft) in this.PlacedButtons())
            {
                button.Draw(b, topLeft);
            }

            string notice = SavedPicks.NoticeFor(this.store);
            string status = this.store.LoadError is not null ? "Can't save: config.json has a mistake"
                : this.model.HasUnsavedChanges ? "Unsaved changes"
                : this.saveResult ?? (notice is null ? "" : this.store.EmptyFileWarning is not null ? "config.json is empty" : "Random outfits are off");
            int left = this.layout.Footer.X + this.resetButton.Width + 12;
            int right = this.layout.Footer.Right - this.saveButton.Width - this.cancelButton.Width - 24;
            var area = new Rectangle(left, this.layout.Footer.Y, right - left, WardrobeLayout.ButtonHeight);
            DrawText(b, status, area, 0.75f);

            Point cursor = Cursor();
            if (notice is not null && area.Contains(cursor))
            {
                this.tooltip = Game1.parseText(notice, Game1.smallFont, 600);
            }
            else if (new Rectangle(this.layout.Footer.X, this.layout.Footer.Y, this.resetButton.Width, WardrobeLayout.ButtonHeight).Contains(cursor))
            {
                this.tooltip = $"Removes every outfit picked for {this.model.Npc.Name},\nfor weather, places and festivals too. Nothing changes until you save.";
            }
        }

        private void DrawClipped(SpriteBatch b, ScrollArea area, Action<SpriteBatch> draw)
        {
            GraphicsDevice device = b.GraphicsDevice;
            Rectangle previous = device.ScissorRectangle;
            b.End();
            b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, Utility.ScissorEnabled);
            device.ScissorRectangle = Rectangle.Intersect(area.View, device.Viewport.Bounds);
            try
            {
                draw(b);
            }
            finally
            {
                b.End();
                device.ScissorRectangle = previous;
                b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
            }
        }

        private static void DrawScrollBar(SpriteBatch b, ScrollArea area, Rectangle track)
        {
            if (area.CanScroll)
            {
                drawTextureBox(b, Game1.mouseCursors, TrackSource, track.X, track.Y, track.Width, track.Height, Color.White, 4f, drawShadow: false);
                b.Draw(Game1.mouseCursors, area.ThumbIn(track), ThumbSource, Color.White);
            }
        }

        private static void DrawBox(SpriteBatch b, Rectangle bounds, Color tint) =>
            drawTextureBox(b, Game1.mouseCursors, BoxSource, bounds.X, bounds.Y, bounds.Width, bounds.Height, tint, 4f, drawShadow: false);

        private static void DrawText(SpriteBatch b, string text, Rectangle area, float opacity = 1f, bool isCentered = false, Color? color = null)
        {
            string fitted = OutfitLabels.Fit(text, area.Width, value => Game1.smallFont.MeasureString(value).X);
            Vector2 size = Game1.smallFont.MeasureString(fitted);
            float x = isCentered ? area.X + ((area.Width - size.X) / 2f) : area.X;
            float y = area.Y + ((area.Height - size.Y) / 2f);
            b.DrawString(Game1.smallFont, fitted, new Vector2((int)x, (int)y), (color ?? Game1.textColor) * opacity);
        }

        private static Rectangle Inset(Rectangle bounds)
        {
            bounds.Inflate(-TextPadding, 0);
            return bounds;
        }

        private static Rectangle At(Rectangle bounds, Point origin) => new(bounds.Location + origin, bounds.Size);
    }
}

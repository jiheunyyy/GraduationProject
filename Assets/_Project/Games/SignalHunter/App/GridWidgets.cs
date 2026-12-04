using System;
using ArHunt;
using UnityEngine;

namespace SignalHunter
{
    /// <summary>
    /// What one grid tile shows. The picture is the first of these that is there: the texture, the sprite set on the
    /// content's own asset, the icon file named by iconId (which also names the fixed pictures: lock, empty slot),
    /// and last the glyph on a disc of glyphColor.
    /// </summary>
    internal struct TileContent
    {
        public string caption;
        public Texture picture;

        /// <summary>Draws the texture as a black shape: something not met yet.</summary>
        public bool silhouette;
        public Sprite sprite;
        public string iconId;
        public string glyph;
        public Color? glyphColor;

        /// <summary>The count or stage at the top right corner.</summary>
        public string badge;

        /// <summary>What the tile is in use for, at the top left corner.</summary>
        public string mark;

        /// <summary>The element's colour as a band over the picture.</summary>
        public Color? stripe;
        public bool selected;
        public bool dim;

        /// <summary>A tile that does not answer a tap.</summary>
        public bool locked;
    }

    /// <summary>
    /// The grid every menu list is drawn with (the bag, the codex, the recipes): four columns of tiles that scroll
    /// only when they are taller than their room. Stateless: the scroll position is the caller's.
    /// </summary>
    internal static class GridWidgets
    {
        // The disc behind a tile's letter when the tile is dimmed.
        static readonly Color DimGlyph = new Color(.82f, .78f, .7f);

        internal const int Columns = 4;

        // Item cells are about as tall as they are wide on a phone (a bag of square slots); portraits get a little more room.
        internal const float CellGap = 8,
            ScrollGutter = 25,
            ItemCell = 108,
            PortraitCell = 128;

        internal static float GridHeight(int count, float cellHeight) =>
            (count + Columns - 1) / Columns * (cellHeight + CellGap) - CellGap;

        /// <summary>Cells of a bag that fills its room: what is owned, then empty slots down to the bottom of the sheet.</summary>
        internal static int FillCells(int count, float height, float cellHeight) =>
            Mathf.Max((count + Columns - 1) / Columns, Mathf.FloorToInt((height + CellGap) / (cellHeight + CellGap)))
            * Columns;

        /// <summary>Cell width of a grid in the given room: full width while everything fits, a gutter for the scrollbar once it does not.</summary>
        internal static float CellWidth(float width, float height, int count, float cellHeight) =>
            (width - (GridHeight(count, cellHeight) > height + .5f ? ScrollGutter : 0) - CellGap * (Columns - 1))
            / Columns;

        /// <summary>Four-column grid; scrolls only when it is taller than the room. Returns the y just below it.</summary>
        internal static float Grid(
            ref Vector2 scroll,
            float x,
            float y,
            float width,
            float height,
            int count,
            float cellHeight,
            Action<int, Rect> cell
        )
        {
            float content = GridHeight(count, cellHeight),
                w = CellWidth(width, height, count, cellHeight);
            bool scrolls = content > height + .5f;
            float shown = scrolls ? Mathf.Max(100, height) : content;
            scroll = GUI.BeginScrollView(
                new Rect(x, y, width, shown),
                scroll,
                new Rect(0, 0, scrolls ? width - ScrollGutter : width, content)
            );
            for (int i = 0; i < count; i++)
                cell(i, new Rect(i % Columns * (w + CellGap), i / Columns * (cellHeight + CellGap), w, cellHeight));
            GUI.EndScrollView();
            return y + shown;
        }

        /// <summary>One grid tile: picture area on top, caption below, optional corner badge. Returns true when tapped.</summary>
        // The icon is the sprite set on the content's own asset; iconId (a file of Presentation/SignalIcons) is the fallback and names the fixed pictures (lock, empty slot).
        internal static bool Tile(Rect r, in TileContent tile)
        {
            bool clicked = SignalSkin.Card(r, tile.selected, !tile.locked);
            // Picture on top, caption under it, both clear of the card's bottom lip.
            // With an element stripe on top, the picture starts below it with a little air between the two.
            var art = tile.stripe.HasValue
                ? new Rect(r.x + 8, r.y + 20, r.width - 16, r.height - 58)
                : new Rect(r.x + 6, r.y + 6, r.width - 12, r.height - 44);
            if (tile.stripe.HasValue)
                CozyGui.Box(new Rect(r.x + 8, r.y + 8, r.width - 16, 6), tile.stripe.Value, 3);
            if (tile.picture)
            {
                var color = GUI.color;
                GUI.color = tile.silhouette ? Color.black : Color.white;
                GUI.DrawTexture(art, tile.picture, ScaleMode.ScaleToFit, true);
                GUI.color = color;
            }
            else if (tile.glyph != null)
            {
                float s = Mathf.Min(art.width, art.height);
                var circle = new Rect(art.center.x - s / 2, art.center.y - s / 2, s, s);
                // Colour pixel icons stand on the card by themselves; the tinted disc only backs the letter fallback.
                var icon = tile.sprite ? tile.sprite.texture : SignalSkin.Icon(tile.iconId);
                if (icon)
                    SignalSkin.DrawIcon(circle, icon, tile.dim);
                else
                {
                    CozyGui.Circle(circle, tile.dim ? DimGlyph : tile.glyphColor ?? SignalSkin.Gold);
                    CozyGui.Title(
                        circle,
                        tile.glyph,
                        22,
                        tile.dim ? SignalSkin.InkSoft : SignalSkin.Ink,
                        TextAnchor.MiddleCenter,
                        true
                    );
                }
            }
            SignalSkin.Text(
                new Rect(r.x + 4, r.yMax - 38, r.width - 8, 26),
                tile.caption,
                14,
                tile.dim,
                TextAnchor.MiddleCenter,
                !tile.dim
            );
            if (!string.IsNullOrEmpty(tile.badge))
            {
                var b = new Rect(r.xMax - 44, r.y + 6, 38, 22);
                CozyGui.Box(b, SignalSkin.Track, 8);
                CozyGui.Text(b, tile.badge, 14, SignalSkin.Light, TextAnchor.MiddleCenter, true);
            }
            if (!string.IsNullOrEmpty(tile.mark))
            {
                // What the tile is in use for (taken along), at the corner opposite the count so that both are read.
                var m = new Rect(r.x + 6, r.y + 6, 38, 22);
                CozyGui.Box(m, SignalSkin.Gold, 8);
                CozyGui.Text(m, tile.mark, 14, SignalSkin.Ink, TextAnchor.MiddleCenter, true);
            }
            return clicked;
        }

        internal static string Glyph(string name) => string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1);
    }
}

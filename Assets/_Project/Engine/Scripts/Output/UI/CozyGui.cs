using System.Collections.Generic;
using UnityEngine;

namespace ArHunt
{
    /// <summary>Phone UI tokens and rendering, scaled from a 540-unit reference width. See UI-Design-Guide.md.</summary>
    public static class CozyGui
    {
        // Phone UI design tokens, in a 540-unit reference width. See Docs/Design/UI-Design-Guide.md.
        public const float CardRadius = 8,
            ButtonRadius = 6,
            ModalRadius = 12;
        public const float Margin = 16,
            Padding = 16,
            Gap = 8,
            LineGap = 4;
        public const float Touch = 56,
            TouchSmall = 48,
            Action = 56,
            ToolSize = 40,
            HeaderHeight = 112;
        public const int TitleSize = 24,
            ButtonSize = 22,
            BodySize = 20,
            HintSize = 18,
            SmallSize = 18;

        public static Rect HeaderRect(float width, float top) =>
            new Rect(Margin, top, width - Margin * 2 - ToolSize - Gap, HeaderHeight);

        public static Rect HeaderFrameRect(float width, float top) =>
            new Rect(Margin, top, width - Margin * 2, HeaderHeight);

        public static Rect CloseRect(Rect card) =>
            new Rect(card.xMax - Padding - ToolSize, card.y + Padding, ToolSize, ToolSize);

        /// <summary>The whole screen and a margin past each edge: what a veil or a backdrop fills, so that no strip of
        /// what lies under it shows at the border.</summary>
        public static Rect Overscan(float width, float height) => new Rect(-20, -20, width + 40, height + 40);

        /// <summary>The built-in palette. The colours the screens use (below) are these, unless a product's skin answers with its own.</summary>
        public static class BuiltIn
        {
            public static readonly Color Cream = new Color32(248, 249, 245, 248),
                CreamEdge = new Color32(220, 226, 220, 255);
            public static readonly Color ToolFace = new Color32(210, 219, 211, 255),
                ToolShade = new Color32(174, 188, 177, 255);
            public static readonly Color Ink = new Color32(38, 49, 45, 255),
                InkSoft = new Color32(105, 115, 109, 255);
            public static readonly Color TitleInk = new Color32(28, 47, 37, 255),
                QuestFace = new Color32(232, 239, 227, 255);
            public static readonly Color Leaf = new Color32(76, 112, 92, 255),
                LeafDark = new Color32(51, 83, 66, 255);
            public static readonly Color Sky = new Color32(227, 234, 235, 255),
                SkyDark = new Color32(105, 128, 136, 255);
            public static readonly Color Sun = new Color32(220, 195, 140, 255),
                SunDark = new Color32(138, 109, 50, 255);
            public static readonly Color Peach = new Color32(230, 207, 194, 255),
                PeachDark = new Color32(151, 99, 77, 255);
            public static readonly Color AlertRed = new Color32(232, 72, 64, 255);
            public static readonly Color Disabled = new Color32(228, 232, 227, 255),
                DisabledDark = new Color32(196, 204, 197, 255);
        }

        /// <summary>
        /// Colours with one meaning each that no skin changes: the shadows, washes and faces the screens lay over a
        /// card or over the camera's picture. A screen names one of these or a constant of its own; none writes
        /// numbers where it draws.
        /// </summary>
        public static class Shades
        {
            /// <summary>Under a card, under the crosshair, and behind text drawn straight on the camera's picture.</summary>
            public static readonly Color CardShadow = new Color(0, 0, 0, .1f),
                CrosshairShadow = new Color(0, 0, 0, .45f),
                LabelShadow = new Color(0, 0, 0, .6f),
                TextShadow = new Color(0, 0, 0, .85f);

            /// <summary>The inner face of a glass panel (Glass).</summary>
            public static readonly Color GlassFace = new Color(1, .97f, .89f, .78f);

            /// <summary>The empty part of a bar that fills.</summary>
            public static readonly Color Track = new Color32(236, 224, 196, 255);

            /// <summary>A row or pill that is the player's own or already done, and one that is neither.</summary>
            public static readonly Color OwnFace = new Color32(226, 243, 214, 255),
                PlainFace = new Color32(240, 232, 214, 255);

            /// <summary>Laid over a pressed cell of a dark bar.</summary>
            public static readonly Color PressedWash = new Color(1, 1, 1, .14f);

            /// <summary>
            /// The screen's flash when the light is used, in play and in the PC and test screens; Faded gives it
            /// the flash's strength.
            /// </summary>
            public static readonly Color TorchFlash = new Color(1, 1, .85f),
                TestTorchFlash = new Color(1, 1, .8f);
        }

        /// <summary>The colour at another opacity (0 to 1).</summary>
        public static Color Faded(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);

        /// <summary>
        /// Everything this toolkit remembers between calls, in one place: the product's look, the two drawing modes,
        /// the screen in reference units, and what the current event pass has queued. The rest of the class is
        /// functions of it, and caches of the styles and textures they made.
        /// </summary>
        sealed class State
        {
            // The product's look (UseSkin, UseTypeface); the fonts are the shared ones until a product sets its own.
            public ISkin skin;
            public Font font,
                headingFont,
                numberFont;

            // Screen pixels per design pixel row of a bitmap-style typeface (0: an outline font, any size is fine),
            // and the scale the cached styles were made for.
            public int pixelGrid;
            public float styledScale;

            // The drawing modes (DarkScope, InertScope).
            public bool onDark,
                inert;

            // The screen in reference units (Begin).
            public float scale = 1,
                width,
                height;

            // The areas registered in the current event pass that must not pass a tap to the world.
            public readonly List<Rect> blocks = new List<Rect>();
            public int blockFrame = -1;
            public EventType blockEvent;

            // The portraits and scrims of the current repaint, drawn at End().
            public readonly List<(MonsterPortrait portrait, Rect slot, Rect? clip)> portraits =
                new List<(MonsterPortrait, Rect, Rect?)>();
            public readonly List<(int below, Color color)> scrims = new List<(int, Color)>();
        }

        static readonly State state = new State();

        /// <summary>
        /// Puts the drawing modes back to what they were when the block that changed one ends, also when it throws.
        /// </summary>
        public readonly struct ModeScope : System.IDisposable
        {
            readonly bool onDark,
                inert;

            readonly Event maskedInput;
            readonly EventType previousType;

            internal ModeScope(bool onDark, bool inert, Event maskedInput = null)
            {
                this.onDark = onDark;
                this.inert = inert;
                this.maskedInput = maskedInput;
                previousType = maskedInput?.type ?? EventType.Ignore;
                if (maskedInput != null)
                    maskedInput.type = EventType.Ignore;
            }

            public void Dispose()
            {
                state.onDark = onDark;
                state.inert = inert;
                if (maskedInput != null)
                    maskedInput.type = previousType;
            }
        }

        /// <summary>
        /// True while drawing on a dark card (DarkCard): the palette answers with colours that read on it.
        /// </summary>
        public static bool OnDark => state.onDark;

        /// <summary>
        /// Draws the block as on a dark card, or not: <c>using (CozyGui.DarkScope(CozyGui.DarkCard(rect)))</c>.
        /// </summary>
        public static ModeScope DarkScope(bool onDark)
        {
            var scope = new ModeScope(state.onDark, state.inert);
            state.onDark = onDark;
            return scope;
        }

        static Color Tone(Color builtIn) => Skin == null ? builtIn : Skin.Tone(builtIn, OnDark);

        public static Color Cream => Tone(BuiltIn.Cream);
        public static Color CreamEdge => Tone(BuiltIn.CreamEdge);
        public static Color ToolFace => Tone(BuiltIn.ToolFace);
        public static Color ToolShade => Tone(BuiltIn.ToolShade);
        public static Color Ink => Tone(BuiltIn.Ink);
        public static Color InkSoft => Tone(BuiltIn.InkSoft);
        public static Color TitleInk => Tone(BuiltIn.TitleInk);
        public static Color QuestFace => Tone(BuiltIn.QuestFace);
        public static Color Leaf => Tone(BuiltIn.Leaf);
        public static Color LeafDark => Tone(BuiltIn.LeafDark);
        public static Color Sky => Tone(BuiltIn.Sky);
        public static Color SkyDark => Tone(BuiltIn.SkyDark);
        public static Color Sun => Tone(BuiltIn.Sun);
        public static Color SunDark => Tone(BuiltIn.SunDark);
        public static Color Peach => Tone(BuiltIn.Peach);
        public static Color PeachDark => Tone(BuiltIn.PeachDark);
        public static Color AlertRed => Tone(BuiltIn.AlertRed);
        public static Color Disabled => Tone(BuiltIn.Disabled);
        public static Color DisabledDark => Tone(BuiltIn.DisabledDark);
        static Texture2D circle;
        static readonly Dictionary<int, GUIStyle> labels = new Dictionary<int, GUIStyle>();

        // Rounded styles for corner radii 4, 8, 16, 30: small bars keep their shape instead of stretching a big corner.
        static readonly int[] Radii = { 2, 4, 6, 8, 12 };
        static GUIStyle[] roundedStyles;
        public const float ReferenceWidth = 540;
        public static float Scale => state.scale;
        public static float Width => state.width;
        public static float Height => state.height;
        public static float SafeTop => Mathf.Max(Margin, (Screen.height - Screen.safeArea.yMax) / Scale + Gap);
        public static float SafeBottom => Mathf.Max(Margin, Screen.safeArea.yMin / Scale + Gap);

        /// <summary>Sets the GUI matrix; returns the screen size in reference units (Width × Height).</summary>
        public static void Begin()
        {
            if (!state.font)
                state.font = Resources.Load<Font>(EngineResources.BodyFont);
            if (!state.numberFont)
                state.numberFont = Resources.Load<Font>(EngineResources.NumberFont);
            if (!state.headingFont)
                state.headingFont = Resources.Load<Font>(EngineResources.HeadingFont);
            if (roundedStyles == null || !roundedStyles[0].normal.background)
            {
                roundedStyles = new GUIStyle[Radii.Length];
                for (int i = 0; i < Radii.Length; i++)
                    roundedStyles[i] = new GUIStyle
                    {
                        normal = { background = MakeRounded(Radii[i] * 2 + 8, Radii[i]) },
                        border = new RectOffset(Radii[i], Radii[i], Radii[i], Radii[i]),
                    };
            }
            if (!circle)
                circle = MakeRounded(96, 48);
            // Portrait phones use the width; landscape/desktop keeps everything readable by the shorter side.
            state.scale = Mathf.Max(.1f, Mathf.Min(Screen.width, Screen.height * .62f) / ReferenceWidth);
            state.width = Screen.width / Scale;
            state.height = Screen.height / Scale;
            // Snapped sizes depend on the scale: a resized window gets fresh styles.
            if (state.pixelGrid > 0 && !Mathf.Approximately(state.styledScale, Scale))
                ClearStyles();
            state.styledScale = Scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1));
        }

        /// <summary>
        /// One product-wide typeface for body, headings and numbers; null returns to the shared fonts.
        /// A bitmap-style font passes its design height in pixels as <paramref name="grid"/>: every size then snaps
        /// to a whole multiple of it on screen, so its pixels stay square.
        /// </summary>
        /// <summary>The product's typeface while one is set (null: the built-in fonts), for text drawn outside IMGUI.</summary>
        public static Font Typeface => state.font;

        public static void UseTypeface(Font typeface, int grid = 0)
        {
            state.font = state.headingFont = state.numberFont = typeface;
            state.pixelGrid = typeface ? Mathf.Max(0, grid) : 0;
            ClearStyles();
        }

        static void ClearStyles()
        {
            labels.Clear();
            numberStyles.Clear();
            wrapped.Clear();
        }

        /// <summary>
        /// A product's own shapes for the shared controls: the panel behind a card and the face of a button.
        /// Text, icons, sizes, colours and input stay with CozyGui; only the drawn shape changes.
        /// </summary>
        public interface ISkin
        {
            /// <summary>Card background; <paramref name="face"/> is the card's own face colour when it has one.</summary>
            void Panel(Rect rect, Color? face);

            /// <summary>Button face, rectangular or round alike, already offset when pressed.</summary>
            void Button(Rect rect, Color face);

            /// <summary>Height at the bottom of a button that is rim, not face: labels and icons centre above it.</summary>
            float ButtonLip { get; }

            /// <summary>Dark bar that holds a row of labelled tools (the product's tab-bar look).</summary>
            void Plank(Rect rect);

            /// <summary>
            /// The product's colour for one of the built-in palette's (CozyGui.BuiltIn); the same colour to keep it.
            /// <paramref name="onDark"/>: the colour is used on the product's dark bar (Plank), not on a card.
            /// </summary>
            Color Tone(Color builtIn, bool onDark);
            Color MicrophoneFace(bool speaking);

            /// <summary>Draws the product's own picture for a line icon and returns true; false leaves the line icon.</summary>
            bool DrawIcon(Rect rect, CozyIcon icon, Color color);

            /// <summary>Draws the product's picture of a hunt item (by its ID) and returns true; false when it has none.</summary>
            bool DrawItem(Rect rect, string itemId);
        }

        /// <summary>The running product's skin; null draws the built-in rounded shapes.</summary>
        public static ISkin Skin => state.skin;

        public static void UseSkin(ISkin skin) => state.skin = skin;

        static Rect Face(Rect button) =>
            Skin == null ? button : new Rect(button.x, button.y, button.width, button.height - Skin.ButtonLip);

        static int FontSize(int size)
        {
            if (state.pixelGrid <= 0)
                return size;
            int steps = Mathf.Max(1, Mathf.RoundToInt(size * Scale / state.pixelGrid));
            return Mathf.Max(1, Mathf.RoundToInt(steps * state.pixelGrid / Scale));
        }

        public static void End()
        {
            DrawPortraits();
            GUI.matrix = Matrix4x4.identity;
        }

        public static Vector2 ToGui(Vector2 screen) =>
            new Vector2(screen.x / Scale, (Screen.height - screen.y) / Scale);

        // World-input blocking (stage 4). Buttons consume their own MouseDown through hotControl, but disabled
        // buttons and card backgrounds do not, so UI containers register their area here during each event pass;
        // the touch router (which runs after every HUD) asks Covers() for the same pass. Plain Box/Circle never block:
        // the crosshair and other world cues are drawn with them.
        static void BeginBlockPass()
        {
            var e = Event.current;
            if (e == null)
                return;
            if (state.blockFrame != Time.frameCount || state.blockEvent != e.type)
            {
                state.blocks.Clear();
                state.blockFrame = Time.frameCount;
                state.blockEvent = e.type;
            }
        }

        /// <summary>Registers a GUI-space rectangle (current CozyGui scale) that must not pass a tap to the world.</summary>
        public static void BlockWorldInput(Rect guiRect)
        {
            BeginBlockPass();
            state.blocks.Add(
                new Rect(guiRect.x * Scale, guiRect.y * Scale, guiRect.width * Scale, guiRect.height * Scale)
            );
        }

        /// <summary>Whether a top-left-origin screen pixel lies in a UI area registered in this event pass.</summary>
        public static bool Covers(Vector2 screenPixelTopLeft)
        {
            var e = Event.current;
            if (e == null || state.blockFrame != Time.frameCount || state.blockEvent != e.type)
                return false;
            foreach (var r in state.blocks)
                if (r.Contains(screenPixelTopLeft))
                    return true;
            return false;
        }

        public static int BlockCount => state.blocks.Count;

        // Anti-aliased rounded square, white, used tinted through GUI.color and 9-sliced.
        static Texture2D MakeRounded(int size, float radius)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(radius - (x + .5f), 0, x + .5f - (size - radius));
                float dy = Mathf.Max(radius - (y + .5f), 0, y + .5f - (size - radius));
                float alpha = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + .5f);
                pixels[y * size + x] = new Color(1, 1, 1, alpha);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        public static void Box(Rect rect, Color color, float radius = 4)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            // A skinned product is drawn in hard-edged shapes: its bars and chips lose the soft corners too.
            if (Skin != null)
            {
                var before = GUI.color;
                GUI.color = color;
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
                GUI.color = before;
                return;
            }
            float limit = Mathf.Min(radius, Mathf.Min(rect.width, rect.height) * .5f);
            int pick = 0;
            for (int i = 0; i < Radii.Length; i++)
                if (Radii[i] <= limit)
                    pick = i;
            var previous = GUI.color;
            GUI.color = color;
            roundedStyles[pick].Draw(rect, false, false, false, false);
            GUI.color = previous;
        }

        public static void Circle(Rect rect, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, circle);
            GUI.color = previous;
        }

        /// <summary>Translucent cream panel for overlays that should not hide the camera view (debug).</summary>
        public static void Glass(Rect rect)
        {
            BlockWorldInput(rect);
            Box(rect, Faded(CreamEdge, .75f));
            Box(new Rect(rect.x + 3, rect.y + 3, rect.width - 6, rect.height - 6), Shades.GlassFace);
        }

        /// <summary>Cream card with a soft shadow and a warm edge.</summary>
        public static void Card(Rect rect, bool blockInput = true, float radius = CardRadius, Color? face = null)
        {
            if (blockInput)
                BlockWorldInput(rect);
            if (Skin != null)
            {
                Skin.Panel(rect, face);
                return;
            }
            Box(new Rect(rect.x, rect.y + 3, rect.width, rect.height), Shades.CardShadow, radius);
            Box(rect, CreamEdge, radius);
            Box(
                new Rect(rect.x + 1, rect.y + 1, rect.width - 2, rect.height - 2),
                face ?? Cream,
                Mathf.Max(2, radius - 2)
            );
        }

        /// <summary>
        /// A header card. A skinned product draws it as its dark bar and returns true: draw on it in a DarkScope.
        /// </summary>
        public static bool DarkCard(Rect rect)
        {
            if (Skin == null)
            {
                Card(rect);
                return false;
            }
            BlockWorldInput(rect);
            Skin.Plank(rect);
            return true;
        }

        public static GUIStyle Style(
            int size,
            TextAnchor anchor = TextAnchor.UpperLeft,
            bool bold = false,
            bool display = false
        )
        {
            int key = size * 100 + (int)anchor * 4 + (bold ? 1 : 0) + (display ? 2 : 0);
            if (!labels.TryGetValue(key, out var style))
                labels[key] = style = new GUIStyle
                {
                    font = display && state.headingFont ? state.headingFont : state.font,
                    fontSize = FontSize(size),
                    alignment = anchor,
                    wordWrap = true,
                    richText = true,
                    fontStyle = FontStyle.Normal,
                };
            return style;
        }

        static readonly Dictionary<(string, int, bool, float, bool), string> wrapped =
            new Dictionary<(string, int, bool, float, bool), string>();

        /// <summary>Prefer spaces over splitting Korean syllables. Oversized single words retain Unity's fallback wrap.</summary>
        public static string WrapText(string text, float width, int size, bool bold = false, bool display = false)
        {
            if (string.IsNullOrEmpty(text) || width <= 0 || text.Contains("<"))
                return text;
            var key = (text, size, bold, width, display);
            if (wrapped.TryGetValue(key, out var cached))
                return cached;
            var style = Style(size, TextAnchor.UpperLeft, bold, display);
            var output = new System.Text.StringBuilder();
            var paragraphs = text.Replace("\r\n", "\n").Split('\n');
            for (int p = 0; p < paragraphs.Length; p++)
            {
                if (p > 0)
                    output.Append('\n');
                string line = "";
                foreach (var word in paragraphs[p].Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries))
                {
                    string next = line.Length == 0 ? word : line + " " + word;
                    if (line.Length > 0 && style.CalcSize(new GUIContent(next)).x > width - 2)
                    {
                        output.Append(line).Append('\n');
                        line = word;
                    }
                    else
                        line = next;
                }
                output.Append(line);
            }
            if (wrapped.Count >= 512)
                wrapped.Clear();
            return wrapped[key] = output.ToString();
        }

        public static float TextHeight(string text, float width, int size, bool bold = false, bool display = false)
        {
            var style = Style(size, TextAnchor.UpperLeft, bold, display);
            var lines = WrapText(text ?? "", width, size, bold, display).Split('\n');
            float height = 0;
            foreach (var line in lines)
                height += style.CalcHeight(new GUIContent(line.Length == 0 ? " " : line), width);
            return height + Mathf.Max(0, lines.Length - 1) * LineGap;
        }

        public static void Text(
            Rect rect,
            string text,
            int size = BodySize,
            Color? color = null,
            TextAnchor anchor = TextAnchor.UpperLeft,
            bool bold = false,
            bool display = false
        )
        {
            text = text ?? "";
            var style = Style(size, anchor, bold, display);
            style.normal.textColor = color ?? Ink;
            string wrappedText = WrapText(text, rect.width, size, bold, display);
            if (!wrappedText.Contains("\n"))
            {
                GUI.Label(rect, wrappedText, style);
                return;
            }
            float height = TextHeight(text, rect.width, size, bold, display);
            float y =
                rect.y
                + (
                    (int)anchor / 3 == 1 ? (rect.height - height) * .5f
                    : (int)anchor / 3 == 2 ? rect.height - height
                    : 0
                );
            var lineStyle = Style(size, (TextAnchor)((int)anchor % 3), bold, display);
            lineStyle.normal.textColor = color ?? Ink;
            foreach (string line in wrappedText.Split('\n'))
            {
                float lineHeight = lineStyle.CalcHeight(new GUIContent(line.Length == 0 ? " " : line), rect.width);
                GUI.Label(new Rect(rect.x, y, rect.width, lineHeight), line, lineStyle);
                y += lineHeight + LineGap;
            }
        }

        static readonly Dictionary<int, GUIStyle> numberStyles = new Dictionary<int, GUIStyle>();

        public static void Numbers(
            Rect rect,
            string text,
            int size = BodySize,
            Color? color = null,
            TextAnchor anchor = TextAnchor.MiddleLeft,
            bool bold = false
        )
        {
            int key = size * 100 + (int)anchor * 2 + (bold ? 1 : 0);
            if (!numberStyles.TryGetValue(key, out var style))
                numberStyles[key] = style = new GUIStyle
                {
                    font = state.numberFont,
                    fontSize = FontSize(size),
                    alignment = anchor,
                    fontStyle = bold && state.pixelGrid <= 0 ? FontStyle.Bold : FontStyle.Normal,
                };
            style.normal.textColor = color ?? Ink;
            GUI.Label(rect, text, style);
        }

        public static void Title(
            Rect rect,
            string text,
            int size = TitleSize,
            Color? color = null,
            TextAnchor anchor = TextAnchor.UpperLeft,
            bool bold = true
        ) => Text(rect, text, size, !color.HasValue || color.Value == Ink ? TitleInk : color, anchor, bold, true);

        public static void IconTitle(
            Rect rect,
            string text,
            CozyIcon icon,
            int size = TitleSize,
            Color? color = null,
            float iconSize = 24
        )
        {
            Color ink = color ?? TitleInk;
            CozyIcons.Draw(new Rect(rect.x, rect.center.y - iconSize * .5f, iconSize, iconSize), icon, ink);
            float offset = iconSize + Gap;
            Title(
                new Rect(rect.x + offset, rect.y, rect.width - offset, rect.height),
                text,
                size,
                ink,
                TextAnchor.MiddleLeft
            );
        }

        /// <summary>Chunky rounded button; pressed buttons sink. Optional icon left of the label.</summary>
        public static bool Button(Rect rect, string label, Color face, bool enabled = true, CozyIcon? icon = null)
        {
            bool clicked = Clickable(rect, enabled, out bool hot);
            if (!enabled)
                face = Disabled;
            float sink = hot ? 1 : 0;
            var top = new Rect(rect.x, rect.y + sink, rect.width, rect.height);
            if (Skin != null)
                Skin.Button(top, face);
            else
                Box(top, face, ButtonRadius);
            top = Face(top);
            // Soft shine on the upper part, brown content on light faces (yellow, grey, sky) and white on the rest.
            Color content =
                !enabled ? InkSoft
                : face.grayscale > .72f ? Ink
                : Color.white;
            if (icon.HasValue && string.IsNullOrEmpty(label))
            {
                float s = rect.height * .56f;
                CozyIcons.Draw(new Rect(top.center.x - s * .5f, top.center.y - s * .5f, s, s), icon.Value, content);
            }
            else if (icon.HasValue)
            {
                float s = rect.height * (icon.Value == CozyIcon.Notebook ? .65f : .5f),
                    textWidth = Style(ButtonSize, TextAnchor.MiddleLeft, true, true).CalcSize(new GUIContent(label)).x;
                float start = top.center.x - (s + 10 + textWidth) * .5f;
                CozyIcons.Draw(new Rect(start, top.center.y - s * .5f, s, s), icon.Value, content);
                Title(
                    new Rect(start + s + 10, top.y, textWidth + 4, top.height),
                    label,
                    ButtonSize,
                    content,
                    TextAnchor.MiddleLeft,
                    true
                );
            }
            else
                Title(top, label, ButtonSize, content, TextAnchor.MiddleCenter, true);
            return clicked;
        }

        /// <summary>Round button holding one icon (tools, cancel, light…).</summary>
        public static bool IconButton(Rect rect, CozyIcon icon, Color face, bool enabled = true, float hitPadding = 0)
        {
            // A skinned product closes its cards with a plain X and leaves a screen with a plain arrow, not buttons.
            if (Skin != null && icon == CozyIcon.Close)
                return BareIconButton(rect, icon, enabled, Mathf.Max(hitPadding, 6));
            if (Skin != null && icon == CozyIcon.Back)
                return BareIconButton(rect, icon, enabled, Mathf.Max(hitPadding, 6), Ink, Cream);
            var hit = new Rect(
                rect.x - hitPadding,
                rect.y - hitPadding,
                rect.width + hitPadding * 2,
                rect.height + hitPadding * 2
            );
            bool clicked = Clickable(hit, enabled, out bool hot);
            if (!enabled)
                face = Disabled;
            float sink = hot ? 1 : 0;
            var top = new Rect(rect.x, rect.y + sink, rect.width, rect.height);
            if (Skin != null)
                Skin.Button(top, face);
            else
                Circle(top, face);
            top = Face(top);
            float s = rect.width * (icon == CozyIcon.Hammer ? .62f : .46f);
            CozyIcons.Draw(
                new Rect(top.center.x - s * .5f, top.center.y - s * .5f, s, s),
                icon,
                !enabled ? InkSoft
                    : face.grayscale > .72f ? Ink
                    : Color.white
            );
            return clicked;
        }

        /// <summary>
        /// An icon that is its own control. With an outline colour it is drawn outlined, so it reads over a card and
        /// over the camera view alike.
        /// </summary>
        public static bool BareIconButton(
            Rect rect,
            CozyIcon icon,
            bool enabled = true,
            float hitPadding = 0,
            Color? color = null,
            Color? outline = null
        )
        {
            var hit = new Rect(
                rect.x - hitPadding,
                rect.y - hitPadding,
                rect.width + hitPadding * 2,
                rect.height + hitPadding * 2
            );
            bool clicked = Clickable(hit, enabled, out bool hot);
            float size = rect.width * (outline.HasValue ? .72f : .6f);
            var place = outline.HasValue
                ? new Rect(rect.center.x - size * .5f, rect.center.y - size * .5f + (hot ? 2 : 0), size, size)
                : new Rect(rect.center.x - size * .5f, rect.center.y - 4 - size * .5f + (hot ? 1 : 0), size, size);
            if (outline.HasValue)
                for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if (dx != 0 || dy != 0)
                        CozyIcons.Draw(
                            new Rect(place.x + dx * 2, place.y + dy * 2, size, size),
                            icon,
                            outline.Value,
                            plain: true
                        );
            CozyIcons.Draw(place, icon, color ?? (enabled ? Ink : InkSoft), plain: outline.HasValue);
            return clicked;
        }

        /// <summary>The one crosshair used everywhere (scan, obstacle placement, flashlight, debug): white plus with a dark outline.</summary>
        public static void Crosshair(Vector2 c)
        {
            const float t = 6,
                arm = 22;
            var shadow = Shades.CrosshairShadow;
            Box(new Rect(c.x - arm - 2, c.y - t * .5f - 2, arm * 2 + 4, t + 4), shadow);
            Box(new Rect(c.x - t * .5f - 2, c.y - arm - 2, t + 4, arm * 2 + 4), shadow);
            Box(new Rect(c.x - arm, c.y - t * .5f, arm * 2, t), Color.white);
            Box(new Rect(c.x - t * .5f, c.y - arm, t, arm * 2), Color.white);
        }

        /// <summary>Circular icon button for the main thumb action (flashlight).</summary>
        public static bool CircleButton(Rect rect, CozyIcon icon, Color face, Color shade, bool enabled = true)
        {
            bool clicked = Clickable(rect, enabled, out bool hot);
            if (!enabled)
            {
                face = Disabled;
                shade = DisabledDark;
            }
            float sink = hot ? 2 : 0;
            var top = new Rect(rect.x, rect.y + sink, rect.width, rect.height);
            if (Skin != null)
                Skin.Button(top, face);
            else
            {
                Circle(new Rect(rect.x, rect.y + 4, rect.width, rect.height), shade);
                Circle(top, face);
            }
            top = Face(top);
            float s = rect.width * .48f;
            CozyIcons.Draw(
                new Rect(top.center.x - s * .5f, top.center.y - s * .5f, s, s),
                icon,
                !enabled ? InkSoft
                    : face.grayscale > .72f ? Ink
                    : Color.white
            );
            return clicked;
        }

        /// <summary>
        /// While true, controls are drawn but take no input: for the screen that stays visible under a popup.
        /// </summary>
        public static bool Inert => state.inert;

        /// <summary>
        /// Draws the block with its controls inert, or live again: <c>using (CozyGui.InertScope(true))</c>.
        /// </summary>
        public static ModeScope InertScope(bool inert)
        {
            // Unity's scroll views handle wheel and drag events independently of Clickable.
            // Hide the event while drawing a covered layer and return it to the foreground.
            var input = Event.current;
            bool mask = inert && input != null && (input.isMouse || input.isScrollWheel
                || input.type is EventType.TouchDown or EventType.TouchMove or EventType.TouchUp);
            var scope = new ModeScope(state.onDark, state.inert, mask ? input : null);
            state.inert = inert;
            return scope;
        }

        public static bool Clickable(Rect rect, bool enabled, out bool hot)
        {
            if (Inert)
                enabled = false;
            // Enabled or not, a button's area is UI: a tap on a greyed button must not reach the world.
            BlockWorldInput(rect);
            int id = GUIUtility.GetControlID(FocusType.Passive);
            var e = Event.current;
            hot = enabled && GUIUtility.hotControl == id;
            if (!enabled)
                return false;
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (rect.Contains(e.mousePosition))
                    {
                        GUIUtility.hotControl = id;
                        e.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id)
                    {
                        GUIUtility.hotControl = 0;
                        e.Use();
                        return rect.Contains(e.mousePosition);
                    }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id)
                        e.Use();
                    break;
            }
            return false;
        }

        /// <summary>Small rounded chip: icon + short value, centred together in the chip.</summary>
        public static void Chip(Rect rect, CozyIcon icon, string value)
        {
            Box(rect, QuestFace);
            float s = rect.height * .62f,
                gap = 8;
            var style = Style(SmallSize, TextAnchor.MiddleLeft, true);
            float textWidth = style.CalcSize(new GUIContent(value)).x;
            float start = rect.center.x - (s + gap + textWidth) * .5f;
            CozyIcons.Draw(new Rect(start, rect.center.y - s * .5f, s, s), icon, InkSoft);
            Numbers(
                new Rect(start + s + gap, rect.y, textWidth + 12, rect.height),
                value,
                SmallSize,
                Ink,
                TextAnchor.MiddleLeft,
                true
            );
        }

        public static bool Primary(Rect rect, string label, bool enabled = true, CozyIcon? icon = null) =>
            Button(rect, label, Leaf, enabled, icon);

        public static bool Secondary(Rect rect, string label, bool enabled = true, CozyIcon? icon = null) =>
            Button(rect, label, Sky, enabled, icon);

        /// <summary>Debug readout under the crosshair: the camera colour as a swatch plus the material it maps to.</summary>
        public static void MaterialChip(Rect rect, Color swatch, string label)
        {
            // No background: white text with a soft shadow so it reads over any camera image.
            float s = rect.height - 16;
            Circle(new Rect(rect.x + 10, rect.y + 8, s, s), Color.white);
            Circle(new Rect(rect.x + 13, rect.y + 11, s - 6, s - 6), Faded(swatch, 1));
            var text = new Rect(rect.x + s + 22, rect.y, rect.width - s - 30, rect.height);
            Text(
                new Rect(text.x + 2, text.y + 2, text.width, text.height),
                label,
                22,
                Shades.LabelShadow,
                TextAnchor.MiddleLeft,
                true
            );
            Text(text, label, 22, Color.white, TextAnchor.MiddleLeft, true);
        }

        /// <summary>One-row progress: icon, rounded bar, value text on the right.</summary>
        public static void Progress(
            Rect rect,
            CozyIcon icon,
            float value,
            string valueText,
            Color fill,
            float valueWidth = 120,
            int valueSize = 24
        )
        {
            float s = rect.height;
            CozyIcons.Draw(new Rect(rect.x, rect.y, s, s), icon, InkSoft);
            var bar = new Rect(rect.x + s + 12, rect.center.y - 12, rect.width - s - 24 - valueWidth, 24);
            Box(bar, Shades.Track);
            float v = Mathf.Clamp01(value);
            if (v > 0)
                Box(new Rect(bar.x, bar.y, Mathf.Max(24, bar.width * v), bar.height), v >= 1 ? Leaf : fill);
            Text(
                new Rect(rect.xMax - valueWidth, rect.y, valueWidth, rect.height),
                valueText,
                valueSize,
                v >= 1 ? LeafDark : InkSoft,
                TextAnchor.MiddleRight,
                true
            );
        }

        /// <summary>Compact step dots: done steps green with a tick, current step yellow, names under the dots.</summary>
        public static void Steps(Rect rect, string[] names, int current)
        {
            float cell = rect.width / names.Length,
                diameter = 24;
            float cy = rect.y + 14;
            for (int i = 0; i < names.Length - 1; i++)
            {
                float left = rect.x + cell * (i + .5f) + diameter * .5f + Gap;
                float right = rect.x + cell * (i + 1.5f) - diameter * .5f - Gap;
                Box(new Rect(left, cy - 1, right - left, 2), i < current ? Leaf : CreamEdge, 2);
            }
            for (int i = 0; i < names.Length; i++)
            {
                float cx = rect.x + cell * (i + .5f);
                var dot = new Rect(cx - diameter * .5f, cy - diameter * .5f, diameter, diameter);
                Circle(
                    dot,
                    i < current ? Leaf
                        : i == current ? Sun
                        : Disabled
                );
                if (i < current)
                    CozyIcons.Draw(new Rect(dot.x + 5, dot.y + 5, 14, 14), CozyIcon.Check, Color.white);
                else
                    Numbers(dot, (i + 1).ToString(), SmallSize, Ink, TextAnchor.MiddleCenter);
                Title(
                    new Rect(rect.x + i * cell, rect.y + 32, cell, 24),
                    names[i],
                    SmallSize,
                    i == current ? TitleInk : InkSoft,
                    TextAnchor.MiddleCenter
                );
            }
        }

        /// <summary>
        /// The hunt target's animated portrait at a fixed size: the body fills `rect`, arms may reach past it.
        /// Drawn at End(), above every other element of this UI; a scrim laid after it still darkens it.
        /// </summary>
        public static void Mole(MonsterPortrait portrait, Rect rect, Rect? clip = null)
        {
            if (Event.current.type == EventType.Repaint)
                state.portraits.Add((portrait, rect, clip));
        }

        /// <summary>
        /// The wash over the whole screen under a sheet or a popup. Use this, not a plain box: the portraits are
        /// drawn last of all, and only a scrim also darkens the ones that were on the screen before it.
        /// </summary>
        public static void Scrim(float width, float height, Color color)
        {
            Box(new Rect(-20, -20, width + 40, height + 40), color, 0);
            if (Event.current.type == EventType.Repaint)
                state.scrims.Add((state.portraits.Count, color));
        }

        static void DrawPortraits()
        {
            for (int i = 0; i < state.portraits.Count; i++)
            {
                var item = state.portraits[i];
                var portrait = item.portrait;
                if (!portrait || !portrait.Texture)
                    continue;
                var rect = item.slot;
                // What the scrims above this portrait would have made of it, had it been drawn in its turn.
                var tint = Color.white;
                foreach (var scrim in state.scrims)
                    if (scrim.below > i)
                        tint = Color.Lerp(tint, Faded(scrim.color, 1), scrim.color.a);
                if (item.clip.HasValue)
                {
                    GUI.BeginClip(item.clip.Value);
                    rect.position -= item.clip.Value.position;
                }
                float s = rect.width * portrait.DisplaySpread;
                var color = GUI.color;
                GUI.color = tint;
                GUI.DrawTexture(
                    new Rect(rect.center.x - s * .5f, rect.center.y - s * .5f, s, s),
                    portrait.Use(),
                    ScaleMode.ScaleToFit,
                    true
                );
                GUI.color = color;
                if (item.clip.HasValue)
                    GUI.EndClip();
            }
            state.portraits.Clear();
            state.scrims.Clear();
        }
    }
}

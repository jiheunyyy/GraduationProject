using System.Collections.Generic;
using ArHunt;
using UnityEngine;

namespace SignalHunter
{
    /// <summary>
    /// Signal Hunter's look: pixel-art parchment and wood recoloured from Crusenho's "Complete UI Essential Pack"
    /// (CC BY 4.0), drawn 9-sliced in the shared 540-unit GUI space at two units per art pixel.
    /// Only this product uses it; the mole game keeps CozyGui's cards.
    /// </summary>
    public static class SignalSkin
    {
        public enum Tone
        {
            Wood,
            Gold,
            Red,
            Grey,
        }

        /// <summary>Heights shared by every screen: the one main action of a screen, and ordinary controls (title ribbon, back, craft).</summary>
        public const float MainHeight = 76,
            ControlHeight = 52;
        public static readonly Color Ink = new Color32(74, 52, 32, 255),
            InkSoft = new Color32(132, 104, 76, 255);
        public static readonly Color Light = new Color32(255, 246, 224, 255),
            Gold = new Color32(255, 208, 96, 255);
        public static readonly Color Sky = new Color32(108, 194, 217, 255);

        /// <summary>The dark brown that outlines words written straight on the scene (the title, battle words, results).</summary>
        public static readonly Color TitleOutline = new Color32(64, 40, 28, 255);
        public static readonly Color Track = new Color32(92, 64, 40, 255),
            Experience = new Color32(120, 200, 110, 255);

        // The button and card art is near-white, so these multiply straight into the face colour.
        static readonly Color GoldTint = new Color(1f, .84f, .42f),
            RedTint = new Color(.93f, .45f, .4f),
            GreyTint = new Color(.66f, .7f, .78f);
        static readonly Color SelectedTint = new Color(1f, .88f, .56f),
            DimIcon = new Color(.7f, .66f, .6f, .5f);
        static readonly Dictionary<string, GUIStyle> styles = new Dictionary<string, GUIStyle>();

        static GUIStyle Slice(string name, int horizontal, int top, int bottom)
        {
            if (!styles.TryGetValue(name, out var style) || !style.normal.background)
            {
                var texture = Resources.Load<Texture2D>("SignalUI/" + name);
                style = new GUIStyle
                {
                    normal = { background = texture },
                    border = new RectOffset(horizontal, horizontal, top, bottom),
                };
                styles[name] = style;
            }
            return style;
        }

        static void Draw(Rect rect, string name, int horizontal, int top, int bottom, Color tint)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            var style = Slice(name, horizontal, top, bottom);
            if (!style.normal.background)
            {
                CozyGui.Box(rect, tint * new Color(.8f, .7f, .5f, 1), 8);
                return;
            }
            var color = GUI.color;
            GUI.color = tint;
            style.Draw(rect, false, false, false, false);
            GUI.color = color;
        }

        /// <summary>
        /// Makes the whole product look like its menu, the shared hunt and battle HUD included: Mulmaru
        /// (SIL OFL 1.1, a 12-pixel Korean pixel font) for every text, and this skin's panel and button for the
        /// shared cards and buttons. Remove() hands the shared UI back to the built-in look.
        /// </summary>
        public static void Apply()
        {
            var typeface = Resources.Load<Font>("SignalFonts/Mulmaru");
            if (typeface)
                CozyGui.UseTypeface(typeface, 12);
            CozyGui.UseSkin(new Shared());
        }

        public static void Remove()
        {
            CozyGui.UseTypeface(null);
            CozyGui.UseSkin(null);
        }

        sealed class Shared : CozyGui.ISkin
        {
            public void Panel(Rect rect, Color? face) => Draw(rect, "panel", 12, 12, 12, face ?? Color.white);

            public void Button(Rect rect, Color face) => Draw(rect, "button", 8, 8, 12, face);

            public float ButtonLip => 6;

            public Color MicrophoneFace(bool speaking) => speaking ? Experience : Gold;

            public void Plank(Rect rect) => Draw(rect, "panel_dark", 12, 12, 12, Color.white);

            // The shared screens (exploration, settings) in this game's colours: gold for the main action, parchment
            // for the rest, brown ink, an earthy green for good news.
            static readonly System.Collections.Generic.Dictionary<Color, Color> tones =
                new System.Collections.Generic.Dictionary<Color, Color>
                {
                    { CozyGui.BuiltIn.Leaf, GoldTint },
                    { CozyGui.BuiltIn.LeafDark, new Color32(92, 122, 52, 255) },
                    { CozyGui.BuiltIn.Sky, new Color32(255, 250, 238, 255) },
                    { CozyGui.BuiltIn.SkyDark, new Color32(132, 104, 76, 255) },
                    { CozyGui.BuiltIn.Cream, new Color32(255, 248, 232, 255) },
                    { CozyGui.BuiltIn.CreamEdge, new Color32(232, 204, 160, 255) },
                    { CozyGui.BuiltIn.ToolFace, new Color32(244, 226, 190, 255) },
                    { CozyGui.BuiltIn.ToolShade, new Color32(160, 120, 78, 255) },
                    { CozyGui.BuiltIn.Ink, Ink },
                    { CozyGui.BuiltIn.InkSoft, InkSoft },
                    { CozyGui.BuiltIn.TitleInk, Ink },
                    { CozyGui.BuiltIn.QuestFace, new Color32(255, 243, 218, 255) },
                    { CozyGui.BuiltIn.Peach, new Color32(244, 214, 186, 255) },
                    { CozyGui.BuiltIn.PeachDark, new Color32(172, 84, 58, 255) },
                    { CozyGui.BuiltIn.AlertRed, RedTint },
                    { CozyGui.BuiltIn.Disabled, new Color32(214, 204, 190, 255) },
                    { CozyGui.BuiltIn.DisabledDark, new Color32(168, 154, 138, 255) },
                };

            // On the wooden bar: titles go light, the quieter text and the unlit parts take the wood's own tans.
            static readonly System.Collections.Generic.Dictionary<Color, Color> onWood =
                new System.Collections.Generic.Dictionary<Color, Color>
                {
                    { CozyGui.BuiltIn.TitleInk, Light },
                    { CozyGui.BuiltIn.InkSoft, new Color32(232, 208, 168, 255) },
                    { CozyGui.BuiltIn.CreamEdge, new Color32(120, 82, 46, 255) },
                    { CozyGui.BuiltIn.Disabled, new Color32(214, 184, 140, 255) },
                };

            public Color Tone(Color builtIn, bool onDark) =>
                onDark && onWood.TryGetValue(builtIn, out var wood) ? wood
                : tones.TryGetValue(builtIn, out var own) ? own
                : builtIn;

            // The shared screens' line icons that have a pixel picture in this game's icon set.
            static readonly System.Collections.Generic.Dictionary<CozyIcon, string> pictures =
                new System.Collections.Generic.Dictionary<CozyIcon, string>
                {
                    // Only where a label stands next to the picture: the hunt's own tools (light, obstacle, sensor, timer,
                    // quests, reset) stay line icons, which read at a glance during play.
                    { CozyIcon.Bag, "menu_inventory" },
                    { CozyIcon.Hammer, "action_craft" },
                    { CozyIcon.Notebook, "menu_quest" },
                };

            public bool DrawItem(Rect rect, string itemId)
            {
                var picture = Icon(itemId);
                if (!picture)
                    return false;
                SignalSkin.DrawIcon(rect, picture);
                return true;
            }

            public bool DrawIcon(Rect rect, CozyIcon icon, Color color)
            {
                if (!pictures.TryGetValue(icon, out var id))
                    return false;
                var picture = Icon(id);
                if (!picture)
                    return false;
                // The picture keeps its own colours; only a faded request (a disabled control) fades it.
                // A pixel picture needs more room than a line icon to read: it may spill a little past the slot.
                float grow = rect.width * .15f;
                SignalSkin.DrawIcon(
                    new Rect(rect.x - grow, rect.y - grow, rect.width + grow * 2, rect.height + grow * 2),
                    picture,
                    color.a < .99f
                );
                return true;
            }
        }

        static Texture2D backdrop;

        /// <summary>
        /// Full-screen backdrop: meadow and mountain under a cloudy sky (CraftPix "Simple Nature Pixel Background",
        /// OGA-BY 3.0). Anchored to the bottom so the meadow meets the screen edge; two units per art pixel like the
        /// rest of the skin, larger only when the screen outgrows the art.
        /// </summary>
        public static void Backdrop(float width, float height)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            CozyGui.Box(new Rect(-20, -20, width + 40, height + 40), Sky, 0);
            if (!backdrop)
                backdrop = Resources.Load<Texture2D>("SignalUI/backdrop");
            if (!backdrop)
                return;
            float unit = Mathf.Max(2f, width / backdrop.width, height / backdrop.height);
            float w = backdrop.width * unit,
                h = backdrop.height * unit;
            GUI.DrawTexture(new Rect((width - w) * .5f, height - h, w, h), backdrop, ScaleMode.StretchToFill, true);
        }

        /// <summary>
        /// The window of a centre popup (an entry of the bag or the codex, settings, a question): the game's light
        /// sheet over the dimmed page, with dark ink on it.
        /// </summary>
        public static void Popup(Rect rect) => Panel(rect);

        /// <summary>An entry's popup and settings are this size and stand here, whatever they hold.</summary>
        public static Rect PopupRect(float w, float h)
        {
            float height = Mathf.Min(640, h - CozyGui.SafeTop - CozyGui.SafeBottom - 110);
            return new Rect(24, (h - height) * .5f + 10, w - 48, height);
        }

        /// <summary>Parchment panel (dark: wood plank).</summary>
        public static void Panel(Rect rect, bool dark = false, Color? tint = null) =>
            Draw(rect, dark ? "panel_dark" : "panel", 12, 12, 12, tint ?? Color.white);

        /// <summary>Red ribbon with folded ends; the text sits on the front strip.</summary>
        public static void Banner(Rect rect, string text, int size = 26)
        {
            Draw(rect, "banner", 26, 10, 12, Color.white);
            CozyGui.Title(
                new Rect(rect.x + 30, rect.y + 8, rect.width - 60, rect.height - 12),
                text,
                size,
                Light,
                TextAnchor.MiddleCenter,
                true
            );
        }

        public static bool Button(
            Rect rect,
            string label,
            Tone tone = Tone.Wood,
            bool enabled = true,
            int size = 22,
            CozyIcon? icon = null
        )
        {
            bool clicked = CozyGui.Clickable(rect, enabled, out bool hot);
            var top = new Rect(rect.x, rect.y + (hot ? 2 : 0), rect.width, rect.height);
            Color tint =
                !enabled ? new Color(GreyTint.r, GreyTint.g, GreyTint.b, .75f)
                : tone == Tone.Gold ? GoldTint
                : tone == Tone.Red ? RedTint
                : tone == Tone.Grey ? GreyTint
                : Color.white;
            if (hot && enabled)
                tint *= new Color(.92f, .92f, .92f, 1);
            Draw(top, "button", 8, 8, 12, tint);
            // Parchment and gold faces carry dark ink. Red and grey carry light text.
            Color content =
                !enabled ? new Color(1, 1, 1, .85f)
                : tone == Tone.Gold || tone == Tone.Wood ? Ink
                : Light;
            // The art's bottom lip is not part of the face: centre the label above it.
            var face = new Rect(top.x, top.y, top.width, top.height - 6);
            if (icon.HasValue)
            {
                float s = Mathf.Min(rect.height * .5f, 40);
                float textWidth = CozyGui
                    .Style(size, TextAnchor.MiddleLeft, true, true)
                    .CalcSize(new GUIContent(label))
                    .x;
                // An icon alone sits in the middle; the gap belongs to the label.
                float gap = label.Length > 0 ? 12 : 0,
                    start = face.center.x - (s + gap + textWidth) * .5f;
                CozyIcons.Draw(new Rect(start, face.center.y - s * .5f, s, s), icon.Value, content);
                CozyGui.Title(
                    new Rect(start + s + gap, face.y, textWidth + 6, face.height),
                    label,
                    size,
                    content,
                    TextAnchor.MiddleLeft,
                    true
                );
            }
            else
                CozyGui.Title(face, label, size, content, TextAnchor.MiddleCenter, true);
            if (clicked)
                SignalAudio.Play(tone == Tone.Grey ? "back" : "click");
            return clicked;
        }

        /// <summary>An icon that is its own control, with no button face behind it (close, settings).</summary>
        public static bool BareIcon(Rect rect, CozyIcon icon, Color color, float hitPadding = 10)
        {
            bool clicked = CozyGui.Clickable(
                new Rect(
                    rect.x - hitPadding,
                    rect.y - hitPadding,
                    rect.width + hitPadding * 2,
                    rect.height + hitPadding * 2
                ),
                true,
                out bool hot
            );
            float sink = hot ? 2 : 0;
            // A dark copy underneath keeps the icon readable on wood and parchment alike.
            CozyIcons.Draw(
                new Rect(rect.x, rect.y + sink + 2, rect.width, rect.height),
                icon,
                new Color(.2f, .12f, .06f, .35f)
            );
            CozyIcons.Draw(
                new Rect(rect.x, rect.y + sink, rect.width, rect.height),
                icon,
                hot ? color * new Color(.85f, .85f, .85f, 1) : color
            );
            if (clicked)
                SignalAudio.Play(icon == CozyIcon.Close || icon == CozyIcon.Back ? "back" : "click");
            return clicked;
        }

        /// <summary>The arrow that leaves a page: outlined, because it stands on the scenery.</summary>
        public static bool Back(Rect rect)
        {
            bool clicked = CozyGui.BareIconButton(rect, CozyIcon.Back, true, 10, Light, new Color32(64, 40, 28, 255));
            if (clicked)
                SignalAudio.Play("back");
            return clicked;
        }

        /// <summary>
        /// Action charges as orbs: one per charge, coloured while it is there and grey once spent, so a spend and a
        /// recharge are seen as an orb going out and coming back. <paramref name="note"/> is the countdown to the
        /// next one. Boxed, it is a parchment chip of its own; unboxed, it is written straight on the panel behind
        /// it in <paramref name="ink"/>.
        /// </summary>
        public static void Charges(
            Rect rect,
            string caption,
            string orb,
            int have,
            int most,
            string note = null,
            bool boxed = true,
            Color? ink = null
        )
        {
            var face = rect;
            float inset = 0;
            if (boxed)
            {
                Draw(rect, "card", 4, 4, 10, Color.white);
                face = new Rect(rect.x, rect.y, rect.width, rect.height - 6);
                inset = 12;
            }
            Color label = ink ?? InkSoft;
            // An orb is about as tall as the caption beside it.
            const float size = OrbSize,
                gap = 3;
            float row = most * size + (most - 1) * gap,
                start = face.x + inset + 30;
            var full = Icon(orb);
            var spent = Icon("charge_empty");
            if (!boxed)
            {
                // Unboxed: the caption and orbs on the first line, the countdown centred under the orbs.
                const float line = 24;
                CozyGui.Text(new Rect(face.x, face.y, 34, line), caption, 16, label, TextAnchor.MiddleLeft, true);
                for (int i = 0; i < most; i++)
                    DrawIcon(
                        new Rect(start + i * (size + gap), face.y + (line - size) * .5f, size, size),
                        i < have ? full : spent,
                        false,
                        true
                    );
                if (!string.IsNullOrEmpty(note))
                    CozyGui.Text(
                        new Rect(start - 10, face.y + line + 1, row + 20, face.height - line - 1),
                        note,
                        15,
                        label,
                        TextAnchor.MiddleCenter,
                        true
                    );
                return;
            }
            CozyGui.Text(
                new Rect(face.x + inset, face.y, 34, face.height),
                caption,
                16,
                label,
                TextAnchor.MiddleLeft,
                true
            );
            for (int i = 0; i < most; i++)
                DrawIcon(
                    new Rect(start + i * (size + gap), face.center.y - size * .5f, size, size),
                    i < have ? full : spent,
                    false,
                    true
                );
            if (string.IsNullOrEmpty(note))
                return;
            // Boxed: the countdown against the chip's right edge.
            if (boxed)
                CozyGui.Text(
                    new Rect(face.x + 8, face.y, face.width - 22, face.height),
                    note,
                    16,
                    label,
                    TextAnchor.MiddleRight,
                    true
                );
        }

        /// <summary>An amount of gold: the coin, then the number (no letter for the currency). Against the left edge of the rect, or the right.</summary>
        public static void Coins(
            Rect rect,
            string amount,
            int size = 17,
            bool soft = false,
            bool right = false,
            bool bold = false
        )
        {
            float s = Mathf.Min(rect.height, size + 7),
                width = CozyGui.Style(size, TextAnchor.MiddleLeft, bold).CalcSize(new GUIContent(amount)).x + 4;
            float x = right ? rect.xMax - width - s - 4 : rect.x;
            DrawIcon(new Rect(x, rect.center.y - s * .5f, s, s), Icon("gold"), false, true);
            Text(new Rect(x + s + 4, rect.y, width + 2, rect.height), amount, size, soft, TextAnchor.MiddleLeft, bold);
        }

        public const float LinkHeight = 40;

        /// <summary>
        /// An action written as plain underlined words, with an optional line icon before them: the quieter of two
        /// choices on a card (the louder one is the button).
        /// </summary>
        public static bool Link(Rect rect, string label, CozyIcon? icon = null, int size = 19)
        {
            bool clicked = CozyGui.Clickable(rect, true, out bool hot);
            Color ink = hot ? Ink : InkSoft;
            float textWidth = CozyGui.Style(size, TextAnchor.MiddleLeft, true, true).CalcSize(new GUIContent(label)).x;
            float s = icon.HasValue ? 20 : 0,
                gap = icon.HasValue ? 8 : 0,
                start = rect.center.x - (s + gap + textWidth) * .5f;
            if (icon.HasValue)
                CozyIcons.Draw(new Rect(start, rect.center.y - s * .5f, s, s), icon.Value, ink);
            CozyGui.Title(
                new Rect(start + s + gap, rect.y, textWidth + 6, rect.height),
                label,
                size,
                ink,
                TextAnchor.MiddleLeft,
                true
            );
            CozyGui.Box(
                new Rect(start + s + gap, rect.center.y + size * .5f + 4, textWidth, 2),
                new Color(ink.r, ink.g, ink.b, .45f),
                0
            );
            if (clicked)
                SignalAudio.Play("back");
            return clicked;
        }

        /// <summary>
        /// A plate with a stepped arrowhead on one side (direction -1: pointing left, 1: right, 0: no head), drawn
        /// in pixel steps like the rest of the art.
        /// </summary>
        public static void ArrowPlate(Rect body, int direction, Color face)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            CozyGui.Box(body, face, 0);
            if (direction == 0)
                return;
            const int steps = 4;
            const float wide = 5;
            float step = body.height / (2f * (steps + 1));
            for (int i = 0; i < steps; i++)
            {
                float inset = (i + 1) * step,
                    x = direction < 0 ? body.x - (i + 1) * wide : body.xMax + i * wide;
                CozyGui.Box(new Rect(x, body.y + inset, wide, body.height - inset * 2), face, 0);
            }
        }

        /// <summary>A four-pointed pixel star: a plus of thin bars around a square heart. <paramref name="unit"/> is one art pixel.</summary>
        public static void Star(Vector2 centre, float unit, Color color)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            CozyGui.Box(new Rect(centre.x - unit * .5f, centre.y - unit * 3.5f, unit, unit * 7), color, 0);
            CozyGui.Box(new Rect(centre.x - unit * 3.5f, centre.y - unit * .5f, unit * 7, unit), color, 0);
            CozyGui.Box(new Rect(centre.x - unit * 1.5f, centre.y - unit * 1.5f, unit * 3, unit * 3), color, 0);
        }

        /// <summary>The X that closes a card or popup.</summary>
        public static bool Close(Rect rect) => BareIcon(rect, CozyIcon.Close, Ink);

        public static bool Main(Rect rect, string label, bool enabled = true) =>
            Button(rect, label, Tone.Gold, enabled);

        public static bool Small(Rect rect, string label, bool enabled = true) =>
            Button(rect, label, Tone.Wood, enabled, 20);

        /// <summary>Selectable parchment card; returns true when tapped.</summary>
        public static bool Card(Rect rect, bool selected = false, bool clickable = true)
        {
            bool clicked = clickable && CozyGui.Clickable(rect, true, out _);
            Draw(rect, "card", 4, 4, 10, selected ? SelectedTint : Color.white);
            if (clicked)
                SignalAudio.Play("click", .7f);
            return clicked;
        }

        /// <summary>Recessed empty slot, for the unused cells of a bag grid.</summary>
        public static void Slot(Rect rect) => Draw(rect, "slot", 6, 6, 6, Color.white);

        public static void Bar(Rect rect, float value, Color fill, string label = null)
        {
            CozyGui.Box(rect, Track, 0);
            var inner = new Rect(rect.x + 4, rect.y + 4, (rect.width - 8) * Mathf.Clamp01(value), rect.height - 8);
            if (inner.width > 4)
                CozyGui.Box(inner, fill, 0);
            if (!string.IsNullOrEmpty(label))
                CozyGui.Text(rect, label, 16, Light, TextAnchor.MiddleCenter);
        }

        /// <summary>Small parchment pill with a caption and a value (AP, BP, gold).</summary>
        public static void Chip(Rect rect, string caption, string value)
        {
            Draw(rect, "card", 4, 4, 10, Color.white);
            var face = new Rect(rect.x, rect.y, rect.width, rect.height - 6);
            CozyGui.Text(
                new Rect(face.x + 14, face.y, face.width * .4f, face.height),
                caption,
                16,
                InkSoft,
                TextAnchor.MiddleLeft,
                true
            );
            CozyGui.Text(
                new Rect(face.x + 8, face.y, face.width - 22, face.height),
                value,
                17,
                Ink,
                TextAnchor.MiddleRight,
                true
            );
        }

        static readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();

        /// <summary>Icon by content ID from Resources/SignalIcons (32-pixel colour pixel art). Null when there is none.</summary>
        public static Texture2D Icon(string id)
        {
            if (string.IsNullOrEmpty(id))
                return null;
            if (!icons.TryGetValue(id, out var texture))
            {
                texture = Resources.Load<Texture2D>("SignalIcons/" + id);
                icons[id] = texture;
            }
            return texture;
        }

        /// <summary>Side of an AP/BP orb, in GUI units: one and a half screen pixels per art pixel on a phone.</summary>
        public const float OrbSize = 24;

        /// <summary>
        /// Draws the icon centred in the rect at the largest whole number of screen pixels per art pixel that fits.
        /// <paramref name="fill"/> fills the rect instead, for the few small pictures (the orbs) whose right size
        /// lies between two whole steps.
        /// </summary>
        public static void DrawIcon(Rect rect, Texture2D icon, bool dim = false, bool fill = false)
        {
            if (!icon || Event.current.type != EventType.Repaint)
                return;
            float scale = Mathf.Max(CozyGui.Scale, .01f);
            float factor = fill
                ? Mathf.Min(rect.width, rect.height) * scale / Mathf.Max(icon.width, icon.height)
                : Mathf.Max(
                    1,
                    Mathf.FloorToInt(
                        Mathf.Min(rect.width, rect.height) * scale / Mathf.Max(icon.width, icon.height) + .01f
                    )
                );
            float w = icon.width * factor / scale,
                h = icon.height * factor / scale;
            var fitted = new Rect(
                Mathf.Round((rect.center.x - w * .5f) * scale) / scale,
                Mathf.Round((rect.center.y - h * .5f) * scale) / scale,
                w,
                h
            );
            var color = GUI.color;
            GUI.color = dim ? DimIcon : Color.white;
            GUI.DrawTexture(fitted, icon, ScaleMode.StretchToFill, true);
            GUI.color = color;
        }

        /// <summary>Button with a picture icon from the icon set instead of a line icon.</summary>
        public static bool IconButton(
            Rect rect,
            string label,
            string iconId,
            Tone tone = Tone.Wood,
            bool enabled = true,
            int size = 26
        )
        {
            var icon = Icon(iconId);
            if (!icon)
                return Button(rect, label, tone, enabled, size);
            bool clicked = Button(rect, "", tone, enabled, size);
            Color content =
                !enabled ? new Color(1, 1, 1, .85f)
                : tone == Tone.Gold || tone == Tone.Wood ? Ink
                : Light;
            // A control-height button has just enough room for the icon at twice its pixel size; less margin keeps it there.
            float s = Mathf.Min(rect.height - (rect.height < 60 ? 14 : 24), 64),
                middle = rect.center.y - 3;
            float textWidth = CozyGui.Style(size, TextAnchor.MiddleLeft, true, true).CalcSize(new GUIContent(label)).x;
            float start = rect.center.x - (s + 14 + textWidth) * .5f;
            DrawIcon(new Rect(start, middle - s * .5f, s, s), icon, !enabled);
            CozyGui.Title(
                new Rect(start + s + 14, rect.y, textWidth + 6, rect.height - 6),
                label,
                size,
                content,
                TextAnchor.MiddleLeft,
                true
            );
            return clicked;
        }

        /// <summary>
        /// Folder tab for the top edge of a sheet, open at the bottom. The selected one carries the sheet's colours
        /// and is drawn after the sheet so the two join; the others are darker, a little lower, and go behind it.
        /// Returns true when tapped.
        /// </summary>
        public static bool Tab(Rect rect, string label, bool selected, int size = 20)
        {
            bool clicked = !selected && CozyGui.Clickable(rect, true, out _);
            var shape = selected ? rect : new Rect(rect.x, rect.y + 8, rect.width, rect.height - 8);
            Draw(shape, selected ? "tab_on" : "tab_off", 10, 10, 2, Color.white);
            CozyGui.Title(
                new Rect(shape.x, shape.y + 2, shape.width, shape.height - 4),
                label,
                size,
                selected ? Ink : InkSoft,
                TextAnchor.MiddleCenter,
                true
            );
            if (clicked)
                SignalAudio.Play("click", .7f);
            return clicked;
        }

        /// <summary>
        /// Bottom navigation: a wood bar across the screen edge with one cell per place. The current place is a
        /// raised parchment plate; the others are bare icons on the wood. Returns the tapped cell, or -1.
        /// </summary>
        public static int NavBar(Rect bar, Rect cells, string[] labels, string[] iconIds, int current)
        {
            Draw(bar, "panel_dark", 12, 12, 12, Color.white);
            int picked = -1;
            float width = cells.width / labels.Length;
            const float s = 48,
                caption = 22;
            for (int i = 0; i < labels.Length; i++)
            {
                var cell = new Rect(cells.x + i * width, cells.y, width, cells.height);
                bool here = i == current;
                if (!here && CozyGui.Clickable(cell, true, out _))
                {
                    picked = i;
                    SignalAudio.Play("click");
                }
                if (here)
                    Draw(
                        new Rect(cell.x + 4, cell.y + 2, cell.width - 8, cell.height - 2),
                        "card",
                        4,
                        4,
                        10,
                        Color.white
                    );
                float start = cell.center.y - (s + caption) * .5f - (here ? 3 : 0);
                DrawIcon(new Rect(cell.center.x - s * .5f, start, s, s), Icon(iconIds[i]));
                CozyGui.Title(
                    new Rect(cell.x, start + s, cell.width, caption),
                    labels[i],
                    16,
                    here ? Ink : Light,
                    TextAnchor.MiddleCenter,
                    true
                );
            }
            return picked;
        }

        /// <summary>Text with a solid outline, for writing straight on the scenery where no panel is behind it.</summary>
        public static void Outlined(
            Rect rect,
            string text,
            int size,
            Color fill,
            Color outline,
            float thickness = 2,
            TextAnchor anchor = TextAnchor.MiddleCenter
        )
        {
            if (Event.current.type != EventType.Repaint)
                return;
            for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
                if (dx != 0 || dy != 0)
                    CozyGui.Title(
                        new Rect(rect.x + dx * thickness, rect.y + dy * thickness, rect.width, rect.height),
                        text,
                        size,
                        outline,
                        anchor,
                        true
                    );
            // A heavier drop under the letters, like a sign's shadow.
            CozyGui.Title(
                new Rect(rect.x, rect.y + thickness * 2, rect.width, rect.height),
                text,
                size,
                outline,
                anchor,
                true
            );
            CozyGui.Title(rect, text, size, fill, anchor, true);
        }

        public static void Text(
            Rect rect,
            string text,
            int size = 18,
            bool soft = false,
            TextAnchor anchor = TextAnchor.UpperLeft,
            bool bold = false
        ) => CozyGui.Text(rect, text, size, soft ? InkSoft : Ink, anchor, bold);
    }
}

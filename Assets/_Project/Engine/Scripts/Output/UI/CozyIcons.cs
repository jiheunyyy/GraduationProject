using System.Collections.Generic;
using UnityEngine;

namespace ArHunt
{
    public enum CozyIcon
    {
        Gear,
        Flashlight,
        Clock,
        Box,
        Mic,
        Refresh,
        Close,
        Check,
        Target,
        Play,
        Floor,
        LookAround,
        Alert,
        Bug,
        Back,
        Obstacle,
        Pin,
        Power,
        Dice,
        Sound,
        Vibration,
        Sensor,
        Hammer,
        Notebook,
        Bag,
        Info,
    }

    /// <summary>
    /// Simple rounded line icons generated at runtime from distance fields (white, tinted with GUI.color),
    /// so the phone UI needs no image assets. Coordinates: x right, y up, unit square [-1, 1].
    /// </summary>
    public static class CozyIcons
    {
        const int Size = 128;

        // Half-width in [-1,1] design space: 2.16 pixels at a 24-unit icon size.
        const float Stroke = .09f;
        static readonly Dictionary<CozyIcon, Texture2D> cache = new Dictionary<CozyIcon, Texture2D>();

        /// <param name="plain">Always the line icon, even when the product has its own picture for it.</param>
        public static void Draw(Rect rect, CozyIcon icon, Color color, bool plain = false)
        {
            if (!plain && CozyGui.Skin != null && CozyGui.Skin.DrawIcon(rect, icon, color))
                return;
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Get(icon), ScaleMode.ScaleToFit, true);
            GUI.color = previous;
        }

        public static Texture2D Get(CozyIcon icon)
        {
            if (cache.TryGetValue(icon, out var texture) && texture)
                return texture;
            texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
                name = "Icon " + icon,
            };
            var pixels = new Color32[Size * Size];
            float pixel = 2f / Size;
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                var p = new Vector2((x + .5f) * pixel - 1, (y + .5f) * pixel - 1);
                float alpha = Mathf.Clamp01(.5f - Distance(icon, p) / pixel);
                pixels[y * Size + x] = new Color(1, 1, 1, alpha);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return cache[icon] = texture;
        }

        // Negative inside the shape.
        static float Distance(CozyIcon icon, Vector2 p)
        {
            const float line = .11f;
            switch (icon)
            {
                case CozyIcon.Bag:
                {
                    float body = Mathf.Abs(Box(p - new Vector2(0, -.10f), new Vector2(.55f, .56f), .14f)) - .075f;
                    float handle = Mathf.Abs(Box(p - new Vector2(0, .53f), new Vector2(.24f, .22f), .12f)) - .075f;
                    float pocket = Mathf.Abs(Box(p - new Vector2(0, -.29f), new Vector2(.30f, .19f), .06f)) - .06f;
                    return Mathf.Min(body, Mathf.Min(handle, pocket));
                }
                case CozyIcon.Info:
                {
                    // An "i" in a circle, as heavy and as wide as the gear it stands beside.
                    float ring = Ring(p, .7f, line);
                    float stem = Segment(p, new Vector2(0, .06f), new Vector2(0, -.38f)) - line;
                    return Mathf.Min(ring, Mathf.Min(stem, Circle(p - new Vector2(0, .38f), .13f)));
                }
                case CozyIcon.Sound:
                {
                    float speaker = Mathf.Min(
                        Box(p - new Vector2(-.48f, 0), new Vector2(.18f, .22f), .02f),
                        Mathf.Min(
                            Segment(p, new Vector2(-.32f, .2f), new Vector2(.05f, .55f)),
                            Mathf.Min(
                                Segment(p, new Vector2(.05f, .55f), new Vector2(.05f, -.55f)),
                                Segment(p, new Vector2(.05f, -.55f), new Vector2(-.32f, -.2f))
                            )
                        ) - .07f
                    );
                    float waves = p.x > .28f && Mathf.Abs(p.y) < .6f ? Ring(p - new Vector2(.05f, 0), .65f, .07f) : 1;
                    return Mathf.Min(speaker, waves);
                }
                case CozyIcon.Vibration:
                {
                    float phone = Mathf.Abs(Box(p, new Vector2(.3f, .6f), .05f)) - .07f;
                    var q = new Vector2(Mathf.Abs(p.x), p.y);
                    float wave =
                        Mathf.Min(
                            Segment(q, new Vector2(.58f, -.45f), new Vector2(.75f, -.15f)),
                            Mathf.Min(
                                Segment(q, new Vector2(.75f, -.15f), new Vector2(.58f, .15f)),
                                Segment(q, new Vector2(.58f, .15f), new Vector2(.75f, .45f))
                            )
                        ) - .06f;
                    return Mathf.Min(phone, wave);
                }
                case CozyIcon.Obstacle:
                {
                    // Broad fence silhouette: no tiny cut-out stripes that vanish on a phone.
                    float rails =
                        Mathf.Min(
                            Segment(p, new Vector2(-.65f, .35f), new Vector2(.65f, .35f)),
                            Segment(p, new Vector2(-.65f, -.08f), new Vector2(.65f, -.08f))
                        ) - Stroke;
                    float posts =
                        Mathf.Min(
                            Segment(p, new Vector2(-.45f, .59f), new Vector2(-.45f, -.62f)),
                            Segment(p, new Vector2(.45f, .59f), new Vector2(.45f, -.62f))
                        ) - Stroke;
                    return Mathf.Min(rails, posts);
                }
                case CozyIcon.Sensor:
                {
                    // A detection point and two pairs of waves; deliberately distinct from an aiming reticle.
                    float waves = Mathf.Min(Ring(p, .42f, Stroke), Ring(p, .72f, Stroke));
                    waves = Mathf.Max(waves, .26f - Mathf.Abs(p.x));
                    return Mathf.Min(Circle(p, .13f), waves);
                }
                case CozyIcon.Hammer:
                {
                    var q = Rotate(p, -40);
                    float handle = Segment(q, new Vector2(0, -.68f), new Vector2(0, .35f)) - .16f;
                    float head = Box(q - new Vector2(0, .38f), new Vector2(.56f, .25f), .05f);
                    return Mathf.Min(handle, head);
                }
                case CozyIcon.Gear:
                {
                    float angle = Mathf.Atan2(p.y, p.x),
                        sector = Mathf.PI * 2 / 8;
                    float a = Mathf.Repeat(angle + sector * .5f, sector) - sector * .5f;
                    var q = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * p.magnitude;
                    float teeth = Box(q - new Vector2(.63f, 0), new Vector2(.18f, .12f), .04f);
                    float body = Mathf.Min(Circle(p, .59f), teeth);
                    return Mathf.Max(body, -Circle(p, .34f));
                }
                case CozyIcon.Flashlight:
                {
                    var r = Rotate(p, -35);
                    float handle = Box(r - new Vector2(-.32f, 0), new Vector2(.38f, .17f), .08f);
                    float head = Box(r - new Vector2(.22f, 0), new Vector2(.18f, .3f), .08f);
                    float rays =
                        Mathf.Min(
                            Segment(r, new Vector2(.55f, 0), new Vector2(.85f, 0)),
                            Mathf.Min(
                                Segment(r, new Vector2(.52f, .38f), new Vector2(.75f, .6f)),
                                Segment(r, new Vector2(.52f, -.38f), new Vector2(.75f, -.6f))
                            )
                        )
                        - line * .8f;
                    return Mathf.Min(Mathf.Min(handle, head), rays);
                }
                case CozyIcon.Clock:
                    return Mathf.Min(
                        Ring(p, .7f, line),
                        Mathf.Min(
                            Segment(p, Vector2.zero, new Vector2(0, .42f)),
                            Segment(p, Vector2.zero, new Vector2(.3f, -.12f))
                        ) - line
                    );
                case CozyIcon.Box:
                {
                    float outline = Mathf.Abs(Box(p, new Vector2(.62f, .6f), .10f)) - Stroke;
                    float lid = Segment(p, new Vector2(-.62f, .22f), new Vector2(.62f, .22f)) - Stroke;
                    float tape = Segment(p, new Vector2(0, .22f), new Vector2(0, .6f)) - Stroke;
                    return Mathf.Min(outline, Mathf.Min(lid, tape));
                }
                case CozyIcon.Mic:
                {
                    float capsule = Segment(p, new Vector2(0, .13f), new Vector2(0, .47f)) - .23f;
                    float cup = p.y < .16f ? Ring(p - new Vector2(0, .16f), .47f, Stroke) : 1;
                    float stand = Segment(p, new Vector2(0, -.31f), new Vector2(0, -.62f)) - Stroke;
                    float foot = Segment(p, new Vector2(-.28f, -.62f), new Vector2(.28f, -.62f)) - Stroke;
                    return Mathf.Min(Mathf.Min(capsule, cup), Mathf.Min(stand, foot));
                }
                case CozyIcon.Refresh:
                case CozyIcon.LookAround:
                {
                    // Open upper-right quadrant and join the head to the arc endpoint.
                    float angle = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg;
                    float stroke = icon == CozyIcon.Refresh ? .09f : .085f;
                    float arc = angle > 0 && angle < 70 ? 1 : Ring(p, .58f, stroke);
                    float head =
                        Mathf.Min(
                            Segment(p, new Vector2(.58f, .08f), new Vector2(.32f, -.16f)),
                            Segment(p, new Vector2(.58f, .08f), new Vector2(.82f, -.18f))
                        ) - stroke;
                    float result = Mathf.Min(arc, head);
                    if (icon == CozyIcon.LookAround)
                        result = Mathf.Min(result, Circle(p, .16f));
                    return result;
                }
                case CozyIcon.Back:
                    return Mathf.Min(
                            Segment(p, new Vector2(-.65f, 0), new Vector2(.65f, 0)),
                            Mathf.Min(
                                Segment(p, new Vector2(-.65f, 0), new Vector2(-.15f, .5f)),
                                Segment(p, new Vector2(-.65f, 0), new Vector2(-.15f, -.5f))
                            )
                        ) - .09f;
                case CozyIcon.Close:
                    return Mathf.Min(
                            Segment(p, new Vector2(-.55f, -.55f), new Vector2(.55f, .55f)),
                            Segment(p, new Vector2(-.55f, .55f), new Vector2(.55f, -.55f))
                        ) - Stroke;
                case CozyIcon.Notebook:
                {
                    float cover = Mathf.Abs(Box(p - new Vector2(.06f, 0), new Vector2(.56f, .7f), .1f)) - Stroke;
                    float spine = Segment(p, new Vector2(-.24f, -.68f), new Vector2(-.24f, .68f)) - Stroke;
                    float text =
                        Mathf.Min(
                            Segment(p, new Vector2(-.02f, .28f), new Vector2(.38f, .28f)),
                            Segment(p, new Vector2(-.02f, -.02f), new Vector2(.38f, -.02f))
                        ) - Stroke;
                    return Mathf.Min(cover, Mathf.Min(spine, text));
                }
                case CozyIcon.Check:
                    return Mathf.Min(
                            Segment(p, new Vector2(-.6f, 0), new Vector2(-.15f, -.45f)),
                            Segment(p, new Vector2(-.15f, -.45f), new Vector2(.65f, .5f))
                        ) - Stroke;
                case CozyIcon.Target:
                    return Mathf.Min(
                        Ring(p, .55f, line * .9f),
                        Mathf.Min(
                            Mathf.Min(
                                Segment(p, new Vector2(0, .3f), new Vector2(0, .85f)),
                                Segment(p, new Vector2(0, -.3f), new Vector2(0, -.85f))
                            ),
                            Mathf.Min(
                                Segment(p, new Vector2(.3f, 0), new Vector2(.85f, 0)),
                                Segment(p, new Vector2(-.3f, 0), new Vector2(-.85f, 0))
                            )
                        )
                            - line * .9f
                    );
                case CozyIcon.Bug:
                {
                    // Little beetle: round body with a centre line, head, and three legs per side.
                    float body = Box(p - new Vector2(0, -.12f), new Vector2(.4f, .5f), .38f);
                    float head = Circle(p - new Vector2(0, .5f), .2f);
                    float split = Segment(p, new Vector2(0, .3f), new Vector2(0, -.58f)) - .05f;
                    float legs = 1;
                    foreach (float y in new[] { .15f, -.12f, -.4f })
                        legs = Mathf.Min(
                            legs,
                            Mathf.Min(
                                Segment(p, new Vector2(.35f, y), new Vector2(.75f, y + .12f)),
                                Segment(p, new Vector2(-.35f, y), new Vector2(-.75f, y + .12f))
                            ) - .07f
                        );
                    return Mathf.Min(Mathf.Max(Mathf.Min(body, head), -split), legs);
                }
                case CozyIcon.Alert:
                    return Mathf.Min(
                        Segment(p, new Vector2(0, -.02f), new Vector2(0, .58f)) - .15f,
                        Circle(p - new Vector2(0, -.56f), .16f)
                    );
                case CozyIcon.Play:
                    return Triangle(p, new Vector2(-.4f, .62f), new Vector2(-.4f, -.62f), new Vector2(.65f, 0)) - .06f;
                case CozyIcon.Floor:
                {
                    // Floor tile in perspective: a flattened rounded diamond outline with a grid line.
                    var q = new Vector2(p.x, p.y * 1.8f);
                    float diamond = Mathf.Abs(Diamond(q, .78f)) - line * 1.2f;
                    float grid = Mathf.Max(
                        Mathf.Min(Mathf.Abs(q.x + q.y), Mathf.Abs(q.x - q.y)) - line * .9f,
                        Diamond(q, .78f)
                    );
                    return Mathf.Min(diamond, grid);
                }
                case CozyIcon.Pin:
                {
                    // Map pin: round head tapering to a point, with a hole in the head.
                    float head = Circle(p - new Vector2(0, .25f), .45f);
                    float tip = Triangle(p, new Vector2(-.39f, .03f), new Vector2(.39f, .03f), new Vector2(0, -.8f));
                    return Mathf.Max(Mathf.Min(head, tip), -Circle(p - new Vector2(0, .25f), .17f));
                }
                case CozyIcon.Power:
                {
                    // Power symbol: a ring open at the top with a short bar through the gap.
                    float ring = Ring(p, .58f, line);
                    if (p.y > 0 && Mathf.Abs(p.x) < .3f)
                        ring = Mathf.Max(ring, .3f - Mathf.Abs(p.x));
                    return Mathf.Min(ring, Segment(p, new Vector2(0, .05f), new Vector2(0, .78f)) - line);
                }
                case CozyIcon.Dice:
                {
                    // Die showing five: rounded square outline with five pips.
                    float outline = Mathf.Abs(Box(p, new Vector2(.68f, .68f), .2f)) - line;
                    float pips = Circle(p, .13f);
                    foreach (
                        var c in new[]
                        {
                            new Vector2(-.3f, -.3f),
                            new Vector2(.3f, .3f),
                            new Vector2(-.3f, .3f),
                            new Vector2(.3f, -.3f),
                        }
                    )
                        pips = Mathf.Min(pips, Circle(p - c, .13f));
                    return Mathf.Min(outline, pips);
                }
                default:
                    return 1;
            }
        }

        static Vector2 Rotate(Vector2 p, float degrees)
        {
            float r = degrees * Mathf.Deg2Rad,
                c = Mathf.Cos(r),
                s = Mathf.Sin(r);
            return new Vector2(c * p.x - s * p.y, s * p.x + c * p.y);
        }

        static float Circle(Vector2 p, float r) => p.magnitude - r;

        static float Ring(Vector2 p, float r, float half) => Mathf.Abs(p.magnitude - r) - half;

        static float Box(Vector2 p, Vector2 half, float radius)
        {
            var d = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - half + Vector2.one * radius;
            return new Vector2(Mathf.Max(d.x, 0), Mathf.Max(d.y, 0)).magnitude
                + Mathf.Min(Mathf.Max(d.x, d.y), 0)
                - radius;
        }

        static float Diamond(Vector2 p, float r) => (Mathf.Abs(p.x) + Mathf.Abs(p.y) - r) * .7071f;

        static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Vector2.Dot(ab, ab));
            return (p - a - ab * t).magnitude;
        }

        static float Triangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d = Mathf.Min(Segment(p, a, b), Mathf.Min(Segment(p, b, c), Segment(p, c, a)));
            float s1 = Cross(b - a, p - a),
                s2 = Cross(c - b, p - b),
                s3 = Cross(a - c, p - c);
            bool inside = (s1 >= 0 && s2 >= 0 && s3 >= 0) || (s1 <= 0 && s2 <= 0 && s3 <= 0);
            return inside ? -d : d;
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    }
}

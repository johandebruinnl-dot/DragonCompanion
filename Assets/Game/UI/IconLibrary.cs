using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Procedurally drawn icons (signed-distance shapes with outline, gradient fill and highlight).
    /// Element icons follow the reference sheet: flame, snowflake, leaf, moon, mountain, gear, bolt, swirl.
    /// </summary>
    public static class IconLibrary
    {
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        static float U(float a, float b) => Mathf.Min(a, b);
        static float Sub(float a, float b) => Mathf.Max(a, -b);
        static Vector2 V(float x, float y) => new Vector2(x, y);

        static float Star(Vector2 p, Vector2 c, float r1, float r2, int points, float rot = 90f)
        {
            var pts = new Vector2[points * 2];
            for (int i = 0; i < points * 2; i++)
            {
                float a = (rot + i * 180f / points) * Mathf.Deg2Rad;
                float r = i % 2 == 0 ? r1 : r2;
                pts[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            }
            return TextureFactory.SdPolygon(p, pts);
        }

        static float Gear(Vector2 p, Vector2 c, float r, int teeth, float hole)
        {
            float d = TextureFactory.SdCircle(p, c, r * 0.78f);
            Vector2 q = p - c;
            float ang = Mathf.Atan2(q.y, q.x);
            float sector = Mathf.PI * 2f / teeth;
            float a = Mathf.Round(ang / sector) * sector;
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Vector2 local = new Vector2(Vector2.Dot(q, dir), Vector2.Dot(q, new Vector2(-dir.y, dir.x)));
            float tooth = TextureFactory.SdBox(local, new Vector2(r * 0.85f, 0), new Vector2(r * 0.2f, r * 0.17f), r * 0.04f);
            d = U(d, tooth);
            return Sub(d, TextureFactory.SdCircle(p, c, hole));
        }

        public static Sprite Get(string key)
        {
            if (string.IsNullOrEmpty(key)) key = "star";
            if (Cache.TryGetValue(key, out var s)) return s;
            s = Build(key);
            Cache[key] = s;
            return s;
        }

        static Sprite Build(string key)
        {
            switch (key)
            {
                case "Fire":
                {
                    var outer = new[] { V(0.5f, 0.94f), V(0.6f, 0.76f), V(0.76f, 0.58f), V(0.8f, 0.38f), V(0.7f, 0.18f), V(0.5f, 0.08f), V(0.3f, 0.18f), V(0.2f, 0.38f), V(0.25f, 0.58f), V(0.34f, 0.66f), V(0.38f, 0.52f), V(0.44f, 0.74f) };
                    var inner = new[] { V(0.5f, 0.62f), V(0.62f, 0.42f), V(0.6f, 0.26f), V(0.5f, 0.18f), V(0.4f, 0.26f), V(0.38f, 0.4f) };
                    return TextureFactory.Icon(key, p => TextureFactory.SdPolygon(p, outer), ColorUtil.Hex("#FFB13B"), ColorUtil.Hex("#E8402A"),
                        (px, n) => TextureFactory.PaintOver(px, n, p => TextureFactory.SdPolygon(p, inner), ColorUtil.Hex("#FFE58A")));
                }
                case "Ice":
                    return TextureFactory.Icon(key, p =>
                    {
                        float d = 9f;
                        for (int i = 0; i < 3; i++)
                        {
                            float a = i * 60f * Mathf.Deg2Rad + Mathf.PI / 2f;
                            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.38f;
                            d = U(d, TextureFactory.SdSegment(p, V(0.5f, 0.5f) - dir, V(0.5f, 0.5f) + dir, 0.045f));
                            for (int s = -1; s <= 1; s += 2)
                            {
                                Vector2 b = V(0.5f, 0.5f) + dir * 0.62f * s;
                                Vector2 perp = new Vector2(-dir.y, dir.x).normalized * 0.11f;
                                d = U(d, TextureFactory.SdSegment(p, b, b + dir.normalized * 0.12f * s + perp, 0.03f));
                                d = U(d, TextureFactory.SdSegment(p, b, b + dir.normalized * 0.12f * s - perp, 0.03f));
                            }
                        }
                        return d;
                    }, Color.white, ColorUtil.Hex("#7CC8FF"));
                case "Forest":
                case "leaf":
                {
                    var leaf = new List<Vector2>();
                    for (int i = 0; i <= 12; i++) { float t = i / 12f; leaf.Add(V(0.18f + t * 0.64f, 0.18f + t * 0.64f) + new Vector2(-0.7f, 0.7f) * Mathf.Sin(t * Mathf.PI) * 0.17f); }
                    for (int i = 12; i >= 0; i--) { float t = i / 12f; leaf.Add(V(0.18f + t * 0.64f, 0.18f + t * 0.64f) - new Vector2(-0.7f, 0.7f) * Mathf.Sin(t * Mathf.PI) * 0.17f); }
                    var arr = leaf.ToArray();
                    return TextureFactory.Icon(key, p => U(TextureFactory.SdPolygon(p, arr), TextureFactory.SdSegment(p, V(0.12f, 0.12f), V(0.24f, 0.24f), 0.03f)),
                        ColorUtil.Hex("#B6F07A"), ColorUtil.Hex("#3E9B3A"),
                        (px, n) => TextureFactory.PaintOver(px, n, p => TextureFactory.SdSegment(p, V(0.24f, 0.24f), V(0.74f, 0.74f), 0.012f), ColorUtil.Hex("#2E7A2A")));
                }
                case "Ghost":
                    return TextureFactory.Icon(key, p => Sub(TextureFactory.SdCircle(p, V(0.47f, 0.5f), 0.34f), TextureFactory.SdCircle(p, V(0.62f, 0.62f), 0.28f)),
                        ColorUtil.Hex("#D9B8FF"), ColorUtil.Hex("#7B4DD6"),
                        (px, n) => { TextureFactory.PaintOver(px, n, p => Star(p, V(0.72f, 0.3f), 0.07f, 0.025f, 4), ColorUtil.Hex("#F3E6FF")); });
                case "Rock":
                {
                    var m = new[] { V(0.06f, 0.18f), V(0.36f, 0.78f), V(0.5f, 0.56f), V(0.62f, 0.7f), V(0.94f, 0.18f) };
                    var snow = new[] { V(0.27f, 0.6f), V(0.36f, 0.78f), V(0.45f, 0.62f), V(0.4f, 0.58f), V(0.35f, 0.64f) };
                    return TextureFactory.Icon(key, p => TextureFactory.SdPolygon(p, m), ColorUtil.Hex("#E6D2AE"), ColorUtil.Hex("#9A7B54"),
                        (px, n) => TextureFactory.PaintOver(px, n, p => TextureFactory.SdPolygon(p, snow), Color.white));
                }
                case "Mechanical":
                case "settings":
                    return TextureFactory.Icon(key, p => Gear(p, V(0.5f, 0.5f), 0.4f, 8, 0.12f),
                        key == "settings" ? ColorUtil.Hex("#E3E8F2") : ColorUtil.Hex("#FFD27A"), key == "settings" ? ColorUtil.Hex("#8C98AE") : ColorUtil.Hex("#C27A2A"));
                case "Lightning":
                {
                    var b = new[] { V(0.6f, 0.94f), V(0.26f, 0.48f), V(0.47f, 0.48f), V(0.36f, 0.06f), V(0.76f, 0.56f), V(0.54f, 0.56f), V(0.7f, 0.94f) };
                    return TextureFactory.Icon(key, p => TextureFactory.SdPolygon(p, b), ColorUtil.Hex("#FFF59A"), ColorUtil.Hex("#F2B414"));
                }
                case "Air":
                    return TextureFactory.Icon(key, p =>
                    {
                        float d = 9f;
                        Vector2 prev = V(0.5f, 0.5f);
                        for (int i = 1; i <= 26; i++)
                        {
                            float t = i / 26f;
                            float a = t * Mathf.PI * 3.1f;
                            float r = 0.02f + t * 0.3f;
                            Vector2 q = V(0.5f, 0.52f) + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                            d = U(d, TextureFactory.SdSegment(p, prev, q, 0.035f));
                            prev = q;
                        }
                        d = U(d, TextureFactory.SdSegment(p, V(0.18f, 0.26f), V(0.62f, 0.26f), 0.035f));
                        d = U(d, TextureFactory.SdSegment(p, V(0.3f, 0.14f), V(0.8f, 0.14f), 0.035f));
                        return d;
                    }, ColorUtil.Hex("#EAF8FF"), ColorUtil.Hex("#6FBCE8"));
                case "Neutral":
                case "spark":
                    return TextureFactory.Icon(key, p => Star(p, V(0.5f, 0.5f), 0.42f, 0.13f, 4), ColorUtil.Hex("#FFFFFF"), ColorUtil.Hex("#9FD8FF"));
                case "star":
                case "rank":
                    return TextureFactory.Icon(key, p => Star(p, V(0.5f, 0.48f), 0.42f, 0.18f, 5), ColorUtil.Hex("#FFF2A6"), ColorUtil.Hex("#F0A81E"));
                case "flower":
                    return TextureFactory.Icon(key, p =>
                    {
                        float d = 9f;
                        for (int i = 0; i < 6; i++)
                        {
                            float a = i / 6f * Mathf.PI * 2f;
                            d = U(d, TextureFactory.SdCircle(p, V(0.5f, 0.52f) + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.2f, 0.15f));
                        }
                        return d;
                    }, ColorUtil.Hex("#FFE27A"), ColorUtil.Hex("#FFA51E"),
                        (px, n) => TextureFactory.PaintOver(px, n, p => TextureFactory.SdCircle(p, V(0.5f, 0.52f), 0.11f), ColorUtil.Hex("#C8641E")));
                case "gem":
                {
                    var g = new[] { V(0.5f, 0.08f), V(0.86f, 0.5f), V(0.72f, 0.8f), V(0.28f, 0.8f), V(0.14f, 0.5f) };
                    return TextureFactory.Icon(key, p => TextureFactory.SdPolygon(p, g), ColorUtil.Hex("#C9FFD8"), ColorUtil.Hex("#2FAE5E"),
                        (px, n) =>
                        {
                            TextureFactory.PaintOver(px, n, p => TextureFactory.SdSegment(p, V(0.14f, 0.5f), V(0.86f, 0.5f), 0.01f), new Color(1, 1, 1, 0.6f));
                            TextureFactory.PaintOver(px, n, p => TextureFactory.SdSegment(p, V(0.5f, 0.08f), V(0.38f, 0.5f), 0.01f), new Color(1, 1, 1, 0.5f));
                            TextureFactory.PaintOver(px, n, p => TextureFactory.SdSegment(p, V(0.5f, 0.08f), V(0.62f, 0.5f), 0.01f), new Color(1, 1, 1, 0.5f));
                        });
                }
                case "mushroom":
                case "spore":
                    return TextureFactory.Icon(key, p => U(Sub(TextureFactory.SdEllipse(p, V(0.5f, 0.5f), V(0.4f, 0.3f)), TextureFactory.SdBox(p, V(0.5f, 0.3f), V(0.5f, 0.2f))),
                            TextureFactory.SdBox(p, V(0.5f, 0.32f), V(0.12f, 0.2f), 0.06f)),
                        ColorUtil.Hex("#FF8A7A"), ColorUtil.Hex("#C8322B"),
                        (px, n) =>
                        {
                            TextureFactory.PaintOver(px, n, p => TextureFactory.SdBox(p, V(0.5f, 0.3f), V(0.11f, 0.19f), 0.06f), ColorUtil.Hex("#F6E7C8"));
                            TextureFactory.PaintOver(px, n, p => U(TextureFactory.SdCircle(p, V(0.38f, 0.66f), 0.06f), U(TextureFactory.SdCircle(p, V(0.6f, 0.7f), 0.05f), TextureFactory.SdCircle(p, V(0.72f, 0.58f), 0.04f))), Color.white);
                        });
                case "treat":
                    return TextureFactory.Icon(key, p => TextureFactory.SdCircle(p, V(0.5f, 0.5f), 0.36f), ColorUtil.Hex("#FFD58A"), ColorUtil.Hex("#D9893A"),
                        (px, n) =>
                        {
                            foreach (var c in new[] { V(0.38f, 0.6f), V(0.6f, 0.62f), V(0.5f, 0.42f), V(0.66f, 0.38f), V(0.36f, 0.36f) })
                                TextureFactory.PaintOver(px, n, p => TextureFactory.SdCircle(p, c, 0.045f), ColorUtil.Hex("#7A3E1A"));
                        });
                case "potion":
                case "heal":
                    if (key == "heal")
                        return TextureFactory.Icon(key, p => U(TextureFactory.SdBox(p, V(0.5f, 0.5f), V(0.12f, 0.36f), 0.05f), TextureFactory.SdBox(p, V(0.5f, 0.5f), V(0.36f, 0.12f), 0.05f)),
                            ColorUtil.Hex("#C8FFB0"), ColorUtil.Hex("#3FAE4A"));
                    return TextureFactory.Icon(key, p => U(TextureFactory.SdCircle(p, V(0.5f, 0.38f), 0.28f), TextureFactory.SdBox(p, V(0.5f, 0.7f), V(0.09f, 0.14f), 0.02f)),
                        ColorUtil.Hex("#FFC2D6"), ColorUtil.Hex("#E2457A"),
                        (px, n) =>
                        {
                            TextureFactory.PaintOver(px, n, p => TextureFactory.SdBox(p, V(0.5f, 0.86f), V(0.11f, 0.05f), 0.02f), ColorUtil.Hex("#A8743F"));
                            TextureFactory.PaintOver(px, n, p => TextureFactory.SdCircle(p, V(0.42f, 0.46f), 0.06f), new Color(1, 1, 1, 0.7f));
                        });
                case "scroll":
                case "journal":
                    return TextureFactory.Icon(key, p => U(TextureFactory.SdBox(p, V(0.5f, 0.5f), V(0.3f, 0.34f), 0.03f), U(TextureFactory.SdCircle(p, V(0.5f, 0.84f), 0.0f) + 9f, U(TextureFactory.SdBox(p, V(0.5f, 0.86f), V(0.36f, 0.06f), 0.06f), TextureFactory.SdBox(p, V(0.5f, 0.14f), V(0.36f, 0.06f), 0.06f)))),
                        ColorUtil.Hex("#FFF4D6"), ColorUtil.Hex("#E2C48A"),
                        (px, n) =>
                        {
                            for (int i = 0; i < 4; i++)
                            {
                                float y = 0.66f - i * 0.11f;
                                TextureFactory.PaintOver(px, n, p => TextureFactory.SdSegment(p, V(0.3f, y), V(0.7f - (i % 2) * 0.1f, y), 0.015f), ColorUtil.Hex("#8A6A44"));
                            }
                        });
                case "academy":
                    return TextureFactory.Icon(key, p => U(TextureFactory.SdPolygon(p, new[] { V(0.08f, 0.24f), V(0.5f, 0.16f), V(0.5f, 0.78f), V(0.08f, 0.84f) }),
                            TextureFactory.SdPolygon(p, new[] { V(0.5f, 0.16f), V(0.92f, 0.24f), V(0.92f, 0.84f), V(0.5f, 0.78f) })),
                        ColorUtil.Hex("#FFF4D6"), ColorUtil.Hex("#E2C48A"),
                        (px, n) =>
                        {
                            TextureFactory.PaintOver(px, n, p => TextureFactory.SdSegment(p, V(0.5f, 0.16f), V(0.5f, 0.78f), 0.02f), ColorUtil.Hex("#8A5A32"));
                            for (int i = 0; i < 3; i++)
                            {
                                float y = 0.62f - i * 0.12f;
                                TextureFactory.PaintOver(px, n, p => U(TextureFactory.SdSegment(p, V(0.16f, y), V(0.42f, y - 0.02f), 0.012f), TextureFactory.SdSegment(p, V(0.58f, y - 0.02f), V(0.84f, y), 0.012f)), ColorUtil.Hex("#8A6A44"));
                            }
                        });
                case "fountain":
                    return TextureFactory.Icon(key, p => U(TextureFactory.SdBox(p, V(0.5f, 0.22f), V(0.4f, 0.1f), 0.05f), U(TextureFactory.SdBox(p, V(0.5f, 0.42f), V(0.07f, 0.14f), 0.02f), TextureFactory.SdEllipse(p, V(0.5f, 0.58f), V(0.24f, 0.07f)))),
                        ColorUtil.Hex("#F2EBDD"), ColorUtil.Hex("#B8AC95"),
                        (px, n) =>
                        {
                            TextureFactory.PaintOver(px, n, p => U(TextureFactory.SdCircle(p, V(0.5f, 0.78f), 0.07f), U(TextureFactory.SdSegment(p, V(0.5f, 0.74f), V(0.28f, 0.36f), 0.025f), TextureFactory.SdSegment(p, V(0.5f, 0.74f), V(0.72f, 0.36f), 0.025f))), ColorUtil.Hex("#6EC6FF"));
                        });
                case "map":
                    return TextureFactory.Icon(key, p => TextureFactory.SdPolygon(p, new[] { V(0.1f, 0.2f), V(0.36f, 0.12f), V(0.64f, 0.22f), V(0.9f, 0.14f), V(0.9f, 0.8f), V(0.64f, 0.88f), V(0.36f, 0.78f), V(0.1f, 0.86f) }),
                        ColorUtil.Hex("#FFF0C8"), ColorUtil.Hex("#E2C07A"),
                        (px, n) =>
                        {
                            TextureFactory.PaintOver(px, n, p => U(TextureFactory.SdSegment(p, V(0.36f, 0.12f), V(0.36f, 0.78f), 0.012f), TextureFactory.SdSegment(p, V(0.64f, 0.22f), V(0.64f, 0.88f), 0.012f)), ColorUtil.Hex("#B8925A"));
                            TextureFactory.PaintOver(px, n, p => TextureFactory.SdCircle(p, V(0.5f, 0.52f), 0.07f), ColorUtil.Hex("#E2483D"));
                        });
                case "ring":
                    return TextureFactory.Icon(key, p => U(Sub(TextureFactory.SdCircle(p, V(0.5f, 0.42f), 0.32f), TextureFactory.SdCircle(p, V(0.5f, 0.42f), 0.21f)), Star(p, V(0.5f, 0.76f), 0.15f, 0.08f, 6)),
                        ColorUtil.Hex("#FFE48A"), ColorUtil.Hex("#D08A1E"),
                        (px, n) => TextureFactory.PaintOver(px, n, p => TextureFactory.SdCircle(p, V(0.5f, 0.76f), 0.07f), ColorUtil.Hex("#7FE0FF")));
                case "shop":
                case "bag":
                    return TextureFactory.Icon(key, p => U(TextureFactory.SdEllipse(p, V(0.5f, 0.4f), V(0.34f, 0.3f)), TextureFactory.SdBox(p, V(0.5f, 0.72f), V(0.14f, 0.08f), 0.04f)),
                        ColorUtil.Hex("#E2B57A"), ColorUtil.Hex("#9A6A3A"),
                        (px, n) => TextureFactory.PaintOver(px, n, p => TextureFactory.SdSegment(p, V(0.34f, 0.64f), V(0.66f, 0.64f), 0.025f), ColorUtil.Hex("#7A4A2A")));
                case "heart":
                    return TextureFactory.Icon(key, p => U(U(TextureFactory.SdCircle(p, V(0.35f, 0.6f), 0.19f), TextureFactory.SdCircle(p, V(0.65f, 0.6f), 0.19f)),
                            TextureFactory.SdPolygon(p, new[] { V(0.18f, 0.56f), V(0.5f, 0.14f), V(0.82f, 0.56f), V(0.5f, 0.62f) })),
                        ColorUtil.Hex("#FF9CB4"), ColorUtil.Hex("#E2335A"));
                case "heart_empty":
                    return TextureFactory.Icon(key, p => U(U(TextureFactory.SdCircle(p, V(0.35f, 0.6f), 0.19f), TextureFactory.SdCircle(p, V(0.65f, 0.6f), 0.19f)),
                            TextureFactory.SdPolygon(p, new[] { V(0.18f, 0.56f), V(0.5f, 0.14f), V(0.82f, 0.56f), V(0.5f, 0.62f) })),
                        ColorUtil.Hex("#6A5A6E"), ColorUtil.Hex("#3E3346"));
                case "coin":
                    return TextureFactory.Icon(key, p => TextureFactory.SdCircle(p, V(0.5f, 0.5f), 0.38f), ColorUtil.Hex("#FFE58A"), ColorUtil.Hex("#E0A01E"),
                        (px, n) => TextureFactory.PaintOver(px, n, p => Mathf.Abs(TextureFactory.SdCircle(p, V(0.5f, 0.5f), 0.27f)) - 0.02f, ColorUtil.Hex("#B87A12")));
                case "bite":
                    return TextureFactory.Icon(key, p => U(TextureFactory.SdPolygon(p, new[] { V(0.18f, 0.78f), V(0.46f, 0.78f), V(0.32f, 0.22f) }), TextureFactory.SdPolygon(p, new[] { V(0.54f, 0.78f), V(0.82f, 0.78f), V(0.68f, 0.22f) })),
                        Color.white, ColorUtil.Hex("#D8D2C8"));
                case "dodge":
                    return TextureFactory.Icon(key, p => U(TextureFactory.SdSegment(p, V(0.16f, 0.7f), V(0.66f, 0.7f), 0.05f), U(TextureFactory.SdSegment(p, V(0.28f, 0.5f), V(0.84f, 0.5f), 0.05f), TextureFactory.SdSegment(p, V(0.16f, 0.3f), V(0.6f, 0.3f), 0.05f))),
                        ColorUtil.Hex("#EAF8FF"), ColorUtil.Hex("#8CC8F0"));
                case "close":
                    return TextureFactory.Icon(key, p => U(TextureFactory.SdSegment(p, V(0.25f, 0.25f), V(0.75f, 0.75f), 0.07f), TextureFactory.SdSegment(p, V(0.25f, 0.75f), V(0.75f, 0.25f), 0.07f)), ColorUtil.Hex("#FFB0A0"), ColorUtil.Hex("#D8443A"));
                case "check":
                    return TextureFactory.Icon(key, p => U(TextureFactory.SdSegment(p, V(0.2f, 0.5f), V(0.42f, 0.26f), 0.07f), TextureFactory.SdSegment(p, V(0.42f, 0.26f), V(0.82f, 0.74f), 0.07f)), ColorUtil.Hex("#C8FFB0"), ColorUtil.Hex("#3FAE4A"));
                case "lock":
                    return TextureFactory.Icon(key, p => U(TextureFactory.SdBox(p, V(0.5f, 0.34f), V(0.28f, 0.22f), 0.05f), Sub(TextureFactory.SdCircle(p, V(0.5f, 0.6f), 0.2f), TextureFactory.SdCircle(p, V(0.5f, 0.6f), 0.12f))),
                        ColorUtil.Hex("#E3E8F2"), ColorUtil.Hex("#8C98AE"));
                case "quest":
                    return TextureFactory.Icon(key, p => U(TextureFactory.SdBox(p, V(0.5f, 0.6f), V(0.08f, 0.26f), 0.06f), TextureFactory.SdCircle(p, V(0.5f, 0.18f), 0.09f)), ColorUtil.Hex("#FFE58A"), ColorUtil.Hex("#F0A81E"));
                case "pin":
                    return TextureFactory.Icon(key, p => U(TextureFactory.SdCircle(p, V(0.5f, 0.62f), 0.26f), TextureFactory.SdPolygon(p, new[] { V(0.28f, 0.52f), V(0.5f, 0.08f), V(0.72f, 0.52f) })),
                        ColorUtil.Hex("#FF8A7A"), ColorUtil.Hex("#D8322B"),
                        (px, n) => TextureFactory.PaintOver(px, n, p => TextureFactory.SdCircle(p, V(0.5f, 0.62f), 0.1f), Color.white));
                case "player":
                    return TextureFactory.Icon(key, p => U(TextureFactory.SdCircle(p, V(0.5f, 0.66f), 0.2f), TextureFactory.SdEllipse(p, V(0.5f, 0.2f), V(0.32f, 0.22f))),
                        ColorUtil.Hex("#7FE0D0"), ColorUtil.Hex("#2F8F83"));
                case "talk":
                    return TextureFactory.Icon(key, p => U(TextureFactory.SdBox(p, V(0.5f, 0.58f), V(0.36f, 0.24f), 0.12f), TextureFactory.SdPolygon(p, new[] { V(0.28f, 0.4f), V(0.24f, 0.16f), V(0.46f, 0.36f) })),
                        Color.white, ColorUtil.Hex("#D8D2E8"),
                        (px, n) =>
                        {
                            foreach (float x in new[] { 0.36f, 0.5f, 0.64f })
                                TextureFactory.PaintOver(px, n, p => TextureFactory.SdCircle(p, V(x, 0.58f), 0.04f), ColorUtil.Hex("#5A4A6E"));
                        });
                case "door":
                    return TextureFactory.Icon(key, p => U(TextureFactory.SdBox(p, V(0.5f, 0.36f), V(0.26f, 0.28f), 0.02f), TextureFactory.SdCircle(p, V(0.5f, 0.62f), 0.26f)),
                        ColorUtil.Hex("#C8884A"), ColorUtil.Hex("#7A4A2A"),
                        (px, n) => TextureFactory.PaintOver(px, n, p => TextureFactory.SdCircle(p, V(0.64f, 0.4f), 0.04f), ColorUtil.Hex("#F2C94C")));
                case "dragon":
                    return TextureFactory.Icon(key, p => U(TextureFactory.SdCircle(p, V(0.5f, 0.44f), 0.3f),
                            U(TextureFactory.SdPolygon(p, new[] { V(0.28f, 0.62f), V(0.22f, 0.92f), V(0.42f, 0.7f) }), TextureFactory.SdPolygon(p, new[] { V(0.72f, 0.62f), V(0.78f, 0.92f), V(0.58f, 0.7f) }))),
                        ColorUtil.Hex("#B6F07A"), ColorUtil.Hex("#3E9B3A"),
                        (px, n) =>
                        {
                            TextureFactory.PaintOver(px, n, p => U(TextureFactory.SdCircle(p, V(0.39f, 0.48f), 0.07f), TextureFactory.SdCircle(p, V(0.61f, 0.48f), 0.07f)), Color.white);
                            TextureFactory.PaintOver(px, n, p => U(TextureFactory.SdCircle(p, V(0.4f, 0.47f), 0.04f), TextureFactory.SdCircle(p, V(0.62f, 0.47f), 0.04f)), ColorUtil.Hex("#1E2A1E"));
                        });
                // [PROPOSED] Mother Island districts and rifts.
                case "bank":
                    return TextureFactory.Icon(key, p => U(U(TextureFactory.SdPolygon(p, new[] { V(0.1f, 0.62f), V(0.5f, 0.88f), V(0.9f, 0.62f) }), TextureFactory.SdBox(p, V(0.5f, 0.14f), V(0.4f, 0.06f), 0.02f)),
                            U(U(TextureFactory.SdBox(p, V(0.25f, 0.38f), V(0.06f, 0.2f), 0.01f), TextureFactory.SdBox(p, V(0.5f, 0.38f), V(0.06f, 0.2f), 0.01f)), TextureFactory.SdBox(p, V(0.75f, 0.38f), V(0.06f, 0.2f), 0.01f))),
                        ColorUtil.Hex("#FFF0C8"), ColorUtil.Hex("#C9A44A"),
                        (px, n) => TextureFactory.PaintOver(px, n, p => TextureFactory.SdCircle(p, V(0.5f, 0.7f), 0.07f), ColorUtil.Hex("#E9C46A")));
                case "auction":
                    return TextureFactory.Icon(key, p => U(TextureFactory.SdSegment(p, V(0.3f, 0.3f), V(0.62f, 0.62f), 0.06f),
                            U(TextureFactory.SdBox(p, V(0.68f, 0.68f), V(0.12f, 0.2f), 0.04f), TextureFactory.SdBox(p, V(0.36f, 0.14f), V(0.28f, 0.06f), 0.03f))),
                        ColorUtil.Hex("#E2B57A"), ColorUtil.Hex("#8A5A32"),
                        (px, n) => TextureFactory.PaintOver(px, n, p => TextureFactory.SdBox(p, V(0.68f, 0.68f), V(0.13f, 0.04f), 0.01f), ColorUtil.Hex("#E9C46A")));
                case "portal":
                    return TextureFactory.Icon(key, p => U(Sub(TextureFactory.SdCircle(p, V(0.5f, 0.56f), 0.36f), TextureFactory.SdCircle(p, V(0.5f, 0.56f), 0.22f)), TextureFactory.SdBox(p, V(0.5f, 0.14f), V(0.38f, 0.07f), 0.03f)),
                        ColorUtil.Hex("#F2EBDD"), ColorUtil.Hex("#B4A890"),
                        (px, n) => TextureFactory.PaintOver(px, n, p => TextureFactory.SdCircle(p, V(0.5f, 0.56f), 0.2f), ColorUtil.Hex("#7FD6FF")));
                case "nest":
                    return TextureFactory.Icon(key, p => U(TextureFactory.SdEllipse(p, V(0.5f, 0.32f), V(0.4f, 0.16f)), TextureFactory.SdEllipse(p, V(0.5f, 0.52f), V(0.18f, 0.22f))),
                        ColorUtil.Hex("#FFE8A8"), ColorUtil.Hex("#C8943A"),
                        (px, n) =>
                        {
                            TextureFactory.PaintOver(px, n, p => TextureFactory.SdEllipse(p, V(0.5f, 0.52f), V(0.16f, 0.2f)), ColorUtil.Hex("#B6F07A"));
                            TextureFactory.PaintOver(px, n, p => TextureFactory.SdSegment(p, V(0.16f, 0.3f), V(0.84f, 0.3f), 0.02f), ColorUtil.Hex("#9A6A3A"));
                        });
                case "rift":
                {
                    var crack = new[] { V(0.42f, 0.92f), V(0.58f, 0.92f), V(0.52f, 0.66f), V(0.66f, 0.5f), V(0.5f, 0.3f), V(0.56f, 0.08f), V(0.4f, 0.28f), V(0.34f, 0.5f), V(0.48f, 0.66f) };
                    return TextureFactory.Icon(key, p => TextureFactory.SdCircle(p, V(0.5f, 0.5f), 0.42f), ColorUtil.Hex("#5A4A7A"), ColorUtil.Hex("#2A2040"),
                        (px, n) => TextureFactory.PaintOver(px, n, p => TextureFactory.SdPolygon(p, crack), ColorUtil.Hex("#E8C8FF")));
                }
                case "crystal":
                {
                    var shard = new[] { V(0.5f, 0.92f), V(0.7f, 0.6f), V(0.62f, 0.1f), V(0.38f, 0.1f), V(0.3f, 0.6f) };
                    return TextureFactory.Icon(key, p => TextureFactory.SdPolygon(p, shard), ColorUtil.Hex("#F0D8FF"), ColorUtil.Hex("#8A5AD6"),
                        (px, n) => TextureFactory.PaintOver(px, n, p => TextureFactory.SdSegment(p, V(0.5f, 0.88f), V(0.5f, 0.14f), 0.012f), new Color(1, 1, 1, 0.6f)));
                }
                default:
                    return TextureFactory.Icon(key, p => TextureFactory.SdCircle(p, V(0.5f, 0.5f), 0.36f), ColorUtil.Hex("#FFFFFF"), ColorUtil.Hex("#B8B8C8"));
            }
        }

        /// <summary>Icon key for an item definition.</summary>
        public static Sprite ForItem(string itemId)
        {
            var def = GameData.Item(itemId);
            return Get(def != null ? def.icon : "star");
        }
    }
}

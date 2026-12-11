using System;
using System.Collections.Generic;
using UnityEngine;

// Draws every slot machine graphic at runtime (anti-aliased signed-distance shapes),
// so the casino needs no imported texture assets.
public static class SlotSymbolArt
{
    const int Size = 128;
    delegate float Sdf(float x, float y);

    static readonly Dictionary<SlotSymbol, Sprite> symbols = new();
    static Sprite rounded, circle, verticalFade;

    public static Sprite Get(SlotSymbol symbol)
    {
        if (symbols.TryGetValue(symbol, out Sprite sprite) && sprite != null) return sprite;
        sprite = MakeSprite(DrawSymbol(symbol), Size, Vector4.zero, "Slot " + symbol);
        symbols[symbol] = sprite;
        return sprite;
    }

    // White rounded rectangle, 9-sliced: tint it with Image.color.
    public static Sprite Rounded
    {
        get
        {
            if (rounded != null) return rounded;
            const int s = 64; const float r = 18f;
            var px = new Color[s * s];
            Fill(px, s, (x, y) => RoundBox(x, y, s / 2f, s / 2f, s / 2f - 1f, s / 2f - 1f, r), (x, y) => Color.white);
            rounded = MakeSprite(px, s, new Vector4(22, 22, 22, 22), "Slot Rounded");
            return rounded;
        }
    }

    public static Sprite Circle
    {
        get
        {
            if (circle != null) return circle;
            const int s = 64;
            var px = new Color[s * s];
            Fill(px, s, (x, y) => CircleD(x, y, s / 2f, s / 2f, s / 2f - 1f), (x, y) => Color.white);
            circle = MakeSprite(px, s, Vector4.zero, "Slot Circle");
            return circle;
        }
    }

    // Opaque at the bottom, transparent at the top: used for the curved-reel shading.
    public static Sprite VerticalFade
    {
        get
        {
            if (verticalFade != null) return verticalFade;
            const int w = 4, h = 64;
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float a = 1f - y / (h - 1f);
                for (int x = 0; x < w; x++) px[y * w + x] = new Color(1f, 1f, 1f, a * a);
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Slot Fade" };
            tex.SetPixels(px); tex.Apply(false, true);
            verticalFade = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            verticalFade.name = "Slot Fade";
            return verticalFade;
        }
    }

    static Color[] DrawSymbol(SlotSymbol symbol)
    {
        var px = new Color[Size * Size];
        switch (symbol)
        {
            case SlotSymbol.Cherry: DrawCherry(px); break;
            case SlotSymbol.Lemon: DrawLemon(px); break;
            case SlotSymbol.Bell: DrawBell(px); break;
            case SlotSymbol.Star: DrawStar(px); break;
            case SlotSymbol.Bar: DrawBar(px); break;
            case SlotSymbol.Diamond: DrawDiamond(px); break;
            case SlotSymbol.Seven: DrawSeven(px); break;
        }
        return px;
    }

    static void DrawCherry(Color[] px)
    {
        Color stem = new Color(0.22f, 0.45f, 0.12f);
        Fill(px, Size, (x, y) => Capsule(x, y, 44, 58, 70, 106, 3.5f), (x, y) => stem);
        Fill(px, Size, (x, y) => Capsule(x, y, 86, 54, 70, 106, 3.5f), (x, y) => stem);
        Fill(px, Size, (x, y) => Ellipse(x, y, 88, 106, 20, 8), Gradient(new Color(0.2f, 0.55f, 0.15f), new Color(0.45f, 0.85f, 0.3f)));
        foreach (var (cx, cy) in new[] { (42f, 42f), (86f, 38f) })
        {
            Fill(px, Size, (x, y) => CircleD(x, y, cx, cy, 24) - 3f, (x, y) => new Color(0.35f, 0.02f, 0.05f));
            Fill(px, Size, (x, y) => CircleD(x, y, cx, cy, 24), Gradient(new Color(0.6f, 0.02f, 0.08f), new Color(1f, 0.2f, 0.22f)));
            Fill(px, Size, (x, y) => CircleD(x, y, cx - 9, cy + 9, 6), (x, y) => new Color(1, 1, 1, 0.65f));
        }
    }

    static void DrawLemon(Color[] px)
    {
        Sdf lemon = (x, y) => Mathf.Min(Ellipse(x, y, 64, 64, 48, 36), Mathf.Min(CircleD(x, y, 14, 64, 8), CircleD(x, y, 114, 64, 8)));
        Fill(px, Size, (x, y) => lemon(x, y) - 3f, (x, y) => new Color(0.6f, 0.4f, 0.02f));
        Fill(px, Size, lemon, Gradient(new Color(0.95f, 0.7f, 0.05f), new Color(1f, 0.96f, 0.35f)));
        Fill(px, Size, (x, y) => Ellipse(x, y, 48, 80, 18, 7), (x, y) => new Color(1, 1, 1, 0.55f));
    }

    static void DrawBell(Color[] px)
    {
        Sdf body = (x, y) =>
        {
            float dome = CircleD(x, y, 64, 78, 32);
            float t = Mathf.Clamp01((y - 30f) / 48f);
            float half = Mathf.Lerp(48f, 32f, t);
            float skirt = Mathf.Max(Mathf.Abs(x - 64) - half, Mathf.Max(30f - y, y - 80f));
            float lip = RoundBox(x, y, 64, 30, 52, 7, 5);
            return Mathf.Min(dome, Mathf.Min(skirt, lip));
        };
        Fill(px, Size, (x, y) => CircleD(x, y, 64, 20, 11) - 3f, (x, y) => new Color(0.45f, 0.28f, 0.02f));
        Fill(px, Size, (x, y) => CircleD(x, y, 64, 20, 11), Gradient(new Color(0.75f, 0.5f, 0.05f), new Color(1f, 0.85f, 0.3f)));
        Fill(px, Size, (x, y) => Mathf.Min(body(x, y), CircleD(x, y, 64, 112, 8)) - 3f, (x, y) => new Color(0.45f, 0.28f, 0.02f));
        Fill(px, Size, (x, y) => Mathf.Min(body(x, y), CircleD(x, y, 64, 112, 8)), Gradient(new Color(0.85f, 0.55f, 0.05f), new Color(1f, 0.9f, 0.35f)));
        Fill(px, Size, (x, y) => Ellipse(x, y, 47, 74, 7, 22), (x, y) => new Color(1, 1, 1, 0.5f));
    }

    static void DrawStar(Color[] px)
    {
        var pts = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float angle = Mathf.PI / 2f + i * Mathf.PI / 5f;
            float r = i % 2 == 0 ? 58f : 25f;
            pts[i] = new Vector2(64 + Mathf.Cos(angle) * r, 60 + Mathf.Sin(angle) * r);
        }
        Fill(px, Size, (x, y) => Polygon(x, y, pts) - 4f, (x, y) => new Color(0.6f, 0.3f, 0.0f));
        Fill(px, Size, (x, y) => Polygon(x, y, pts), Gradient(new Color(1f, 0.55f, 0.05f), new Color(1f, 0.95f, 0.3f)));
        Fill(px, Size, (x, y) => Ellipse(x, y, 52, 78, 7, 12), (x, y) => new Color(1, 1, 1, 0.5f));
    }

    static void DrawBar(Color[] px)
    {
        Fill(px, Size, (x, y) => RoundBox(x, y, 64, 64, 58, 34, 12), (x, y) => new Color(0.95f, 0.75f, 0.2f));
        Fill(px, Size, (x, y) => RoundBox(x, y, 64, 64, 52, 28, 9), Gradient(new Color(0.02f, 0.02f, 0.04f), new Color(0.2f, 0.2f, 0.26f)));
        // Letters B A R as simple strokes.
        Color gold = new Color(1f, 0.85f, 0.3f);
        const float w = 3.6f;
        Sdf letters = (x, y) =>
        {
            float b = Mathf.Min(Capsule(x, y, 26, 50, 26, 78, w),
                      Mathf.Min(Capsule(x, y, 26, 78, 37, 78, w),
                      Mathf.Min(Capsule(x, y, 26, 64, 38, 64, w),
                      Mathf.Min(Capsule(x, y, 26, 50, 38, 50, w),
                      Mathf.Min(Mathf.Abs(CircleD(x, y, 37, 71, 7)) - w + (x < 37 ? 99 : 0),
                                Mathf.Abs(CircleD(x, y, 38, 57, 7)) - w + (x < 38 ? 99 : 0))))));
            float a = Mathf.Min(Capsule(x, y, 52, 50, 64, 78, w), Mathf.Min(Capsule(x, y, 64, 78, 76, 50, w), Capsule(x, y, 57, 60, 71, 60, w)));
            float r = Mathf.Min(Capsule(x, y, 88, 50, 88, 78, w),
                      Mathf.Min(Capsule(x, y, 88, 78, 98, 78, w),
                      Mathf.Min(Capsule(x, y, 88, 64, 98, 64, w),
                      Mathf.Min(Mathf.Abs(CircleD(x, y, 98, 71, 7)) - w + (x < 98 ? 99 : 0),
                                Capsule(x, y, 94, 64, 104, 50, w)))));
            return Mathf.Min(b, Mathf.Min(a, r));
        };
        Fill(px, Size, letters, (x, y) => gold);
    }

    static void DrawDiamond(Color[] px)
    {
        var pts = new[] { new Vector2(64, 12), new Vector2(118, 74), new Vector2(98, 96), new Vector2(30, 96), new Vector2(10, 74) };
        Fill(px, Size, (x, y) => Polygon(x, y, pts) - 4f, (x, y) => new Color(0.05f, 0.2f, 0.45f));
        Fill(px, Size, (x, y) => Polygon(x, y, pts), Gradient(new Color(0.15f, 0.55f, 0.95f), new Color(0.65f, 0.95f, 1f)));
        Color facet = new Color(1f, 1f, 1f, 0.55f);
        Sdf facets = (x, y) => Mathf.Min(Capsule(x, y, 12, 74, 116, 74, 1.4f),
            Mathf.Min(Capsule(x, y, 30, 96, 46, 74, 1.4f), Mathf.Min(Capsule(x, y, 98, 96, 82, 74, 1.4f),
            Mathf.Min(Capsule(x, y, 64, 96, 46, 74, 1.4f), Mathf.Min(Capsule(x, y, 64, 96, 82, 74, 1.4f),
            Mathf.Min(Capsule(x, y, 46, 74, 64, 14, 1.4f), Capsule(x, y, 82, 74, 64, 14, 1.4f)))))));
        Fill(px, Size, facets, (x, y) => facet);
        Fill(px, Size, (x, y) => Polygon(x, y, new[] { new Vector2(46, 74), new Vector2(64, 96), new Vector2(82, 74) }), (x, y) => new Color(1, 1, 1, 0.3f));
    }

    static void DrawSeven(Color[] px)
    {
        var pts = new[] { new Vector2(22, 112), new Vector2(106, 112), new Vector2(106, 96), new Vector2(62, 14), new Vector2(38, 14), new Vector2(82, 92), new Vector2(22, 92) };
        Fill(px, Size, (x, y) => Polygon(x, y, pts) - 8f, (x, y) => new Color(1f, 0.8f, 0.2f));
        Fill(px, Size, (x, y) => Polygon(x, y, pts) - 4f, (x, y) => new Color(0.35f, 0.0f, 0.02f));
        Fill(px, Size, (x, y) => Polygon(x, y, pts), Gradient(new Color(0.7f, 0.0f, 0.05f), new Color(1f, 0.25f, 0.2f)));
        Fill(px, Size, (x, y) => Capsule(x, y, 28, 104, 98, 104, 2f), (x, y) => new Color(1, 1, 1, 0.5f));
    }

    // ---------- painting ----------

    static Func<float, float, Color> Gradient(Color bottom, Color top) => (x, y) => Color.Lerp(bottom, top, Mathf.Clamp01(y / Size));

    static void Fill(Color[] px, int size, Sdf sdf, Func<float, float, Color> color)
    {
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float fx = x + 0.5f, fy = y + 0.5f;
            float coverage = Mathf.Clamp01(0.5f - sdf(fx, fy));
            if (coverage <= 0f) continue;
            Color src = color(fx, fy);
            src.a *= coverage;
            int i = y * size + x;
            Color dst = px[i];
            float outA = src.a + dst.a * (1f - src.a);
            if (outA <= 0f) continue;
            Color rgb = (src * src.a + dst * dst.a * (1f - src.a)) / outA;
            rgb.a = outA;
            px[i] = rgb;
        }
    }

    static Sprite MakeSprite(Color[] px, int size, Vector4 border, string name)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = name };
        tex.SetPixels(px);
        tex.Apply(true, true);
        Sprite sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        sprite.name = name;
        return sprite;
    }

    // ---------- signed distance functions (negative inside) ----------

    static float CircleD(float x, float y, float cx, float cy, float r) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;

    static float Ellipse(float x, float y, float cx, float cy, float rx, float ry)
    {
        float nx = (x - cx) / rx, ny = (y - cy) / ry;
        return (Mathf.Sqrt(nx * nx + ny * ny) - 1f) * Mathf.Min(rx, ry);
    }

    static float RoundBox(float x, float y, float cx, float cy, float hx, float hy, float r)
    {
        float qx = Mathf.Abs(x - cx) - hx + r, qy = Mathf.Abs(y - cy) - hy + r;
        float outside = Mathf.Sqrt(Mathf.Max(qx, 0) * Mathf.Max(qx, 0) + Mathf.Max(qy, 0) * Mathf.Max(qy, 0));
        return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
    }

    static float Capsule(float x, float y, float ax, float ay, float bx, float by, float r)
    {
        float px = x - ax, py = y - ay, dx = bx - ax, dy = by - ay;
        float h = Mathf.Clamp01((px * dx + py * dy) / (dx * dx + dy * dy));
        float ex = px - dx * h, ey = py - dy * h;
        return Mathf.Sqrt(ex * ex + ey * ey) - r;
    }

    static float Polygon(float x, float y, Vector2[] v)
    {
        float best = float.MaxValue;
        bool inside = false;
        for (int i = 0, j = v.Length - 1; i < v.Length; j = i++)
        {
            Vector2 a = v[j], b = v[i];
            best = Mathf.Min(best, Capsule(x, y, a.x, a.y, b.x, b.y, 0f));
            if ((b.y > y) != (a.y > y) && x < (a.x - b.x) * (y - b.y) / (a.y - b.y) + b.x) inside = !inside;
        }
        return inside ? -best : best;
    }
}

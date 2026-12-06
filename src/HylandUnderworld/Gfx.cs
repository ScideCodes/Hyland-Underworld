using System;
using UnityEngine;

namespace HylandUnderworld
{
    /// <summary>Anti-aliased runtime sprites. Every edge ramps alpha over ~1.5px (smoothstep) and all textures get mipmaps + trilinear filtering.</summary>
    internal static class Gfx
    {
        /// <summary>Common finishing: mipmaps, trilinear, clamp, kept alive. Pass a texture created with mipChain=true.</summary>
        internal static Sprite Finish(Texture2D t, bool repeat = false, Vector4? border = null, float ppu = 100f)
        {
            t.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Trilinear; t.anisoLevel = 4;
            t.Apply(true, false);
            t.hideFlags = HideFlags.HideAndDontSave;
            Sprite s = border.HasValue
                ? Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect, border.Value)
                : Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), ppu);
            s.hideFlags = HideFlags.HideAndDontSave;
            return s;
        }

        /// <summary>Coverage for a signed distance in px (negative inside): 1 inside, 0 outside, smoothstep over 1.5px.</summary>
        internal static float Cov(float d) => 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(d / 1.5f + 0.5f));

        internal static float EllipseDist(float x, float y, float cx, float cy, float a, float b)
            => (Mathf.Sqrt(Mathf.Pow((x - cx) / a, 2) + Mathf.Pow((y - cy) / b, 2)) - 1f) * Mathf.Min(a, b);

        internal static float BoxDist(float x, float y, float x0, float y0, float x1, float y1)
            => Mathf.Max(Mathf.Max(x0 - x, x - x1), Mathf.Max(y0 - y, y - y1));

        private static Sprite _circle, _round, _shadow, _line, _head;

        /// <summary>White AA disc 128px.</summary>
        internal static Sprite Circle()
        {
            if (_circle != null) return _circle;
            const int n = 128; var t = new Texture2D(n, n, TextureFormat.RGBA32, true);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt(Mathf.Pow(x + 0.5f - n / 2f, 2) + Mathf.Pow(y + 0.5f - n / 2f, 2)) - (n / 2f - 1.5f);
                t.SetPixel(x, y, new Color(1, 1, 1, Cov(d)));
            }
            return _circle = Finish(t);
        }

        /// <summary>White rounded rect (9-sliced, radius 3px at 1:1) with AA edge: use Image.type = Sliced.</summary>
        internal static Sprite RoundRect()
        {
            if (_round != null) return _round;
            const int n = 32; const float r = 4f;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                float qx = Mathf.Abs(px - n / 2f) - (n / 2f - 1f - r), qy = Mathf.Abs(py - n / 2f) - (n / 2f - 1f - r);
                float d = Mathf.Sqrt(Mathf.Max(qx, 0) * Mathf.Max(qx, 0) + Mathf.Max(qy, 0) * Mathf.Max(qy, 0)) + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
                t.SetPixel(x, y, new Color(1, 1, 1, Cov(d)));
            }
            return _round = Finish(t, false, new Vector4(10, 10, 10, 10));
        }

        /// <summary>Soft drop-shadow blob (9-sliced): size the Image ~20px bigger than the card.</summary>
        internal static Sprite SoftShadow()
        {
            if (_shadow != null) return _shadow;
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float dx = Mathf.Abs(x + 0.5f - n / 2f) - (n / 2f - 22f), dy = Mathf.Abs(y + 0.5f - n / 2f) - (n / 2f - 22f);
                float d = Mathf.Sqrt(Mathf.Max(dx, 0) * Mathf.Max(dx, 0) + Mathf.Max(dy, 0) * Mathf.Max(dy, 0)) + Mathf.Min(Mathf.Max(dx, dy), 0);
                float a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d + 4f) / 20f));
                t.SetPixel(x, y, new Color(0, 0, 0, a));
            }
            return _shadow = Finish(t, false, new Vector4(26, 26, 26, 26));
        }

        /// <summary>16x16 horizontal line with soft vertical profile. Draw 8px tall: core is ~3px.</summary>
        internal static Sprite Line()
        {
            if (_line != null) return _line;
            var t = new Texture2D(8, 16, TextureFormat.RGBA32, true);
            for (int y = 0; y < 16; y++) for (int x = 0; x < 8; x++)
            {
                float d = Mathf.Abs(y + 0.5f - 8f) - 3f;
                t.SetPixel(x, y, new Color(1, 1, 1, 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(d / 2.4f))));
            }
            return _line = Finish(t);
        }

        /// <summary>Head-and-shoulders silhouette on a transparent ground (white, tint it). 256x320, drawn at 2x for smooth edges.</summary>
        internal static Sprite Head()
        {
            if (_head != null) return _head;
            const int w = 256, h = 320;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                float d1 = EllipseDist(x + 0.5f, y + 0.5f, 128f, 200f, 52f, 60f);
                float d2 = EllipseDist(x + 0.5f, y + 0.5f, 128f, 16f, 116f, 124f);
                float d3 = BoxDist(x + 0.5f, y + 0.5f, 108f, 120f, 148f, 150f);
                t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Max(Cov(d1), Mathf.Max(Cov(d2), Cov(d3)))));
            }
            return _head = Finish(t);
        }
    }
}

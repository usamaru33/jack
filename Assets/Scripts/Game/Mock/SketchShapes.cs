using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlockClimber.Game.Mock
{
    /// <summary>
    /// 手描き版の絵。鉛筆でざっと描いたような、少し揺れた線の図形を実行時にテクスチャへ描く。
    /// テクスチャは 1px（モック単位）＝4テクセル。
    /// </summary>
    public static class SketchShapes
    {
        public const int Texels = 4;
        public static readonly Color Paper = new Color(0.965f, 0.945f, 0.898f);
        public static readonly Color Pencil = new Color(0.17f, 0.17f, 0.19f);
        public static readonly Color RedPencil = new Color(0.82f, 0.22f, 0.2f);
        public static readonly Color BluePencil = new Color(0.2f, 0.42f, 0.78f);
        public static readonly Color RuleBlue = new Color(0.62f, 0.74f, 0.86f, 0.55f);
        public static readonly Color Highlighter = new Color(1f, 0.93f, 0.45f, 0.85f);

        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        /// <summary>描き込み先。座標は px（左下原点）、線は丸いペン先を並べて描く。</summary>
        sealed class Sheet
        {
            public readonly int Width;
            public readonly int Height;
            readonly Color[] _pixels;
            readonly float _pad;

            public Sheet(float widthPx, float heightPx, float padPx)
            {
                _pad = padPx;
                Width = Mathf.CeilToInt((widthPx + padPx * 2f) * Texels);
                Height = Mathf.CeilToInt((heightPx + padPx * 2f) * Texels);
                _pixels = new Color[Width * Height];
            }

            void Dot(float tx, float ty, float radius, Color color)
            {
                var x0 = Mathf.Max(0, Mathf.FloorToInt(tx - radius - 1));
                var x1 = Mathf.Min(Width - 1, Mathf.CeilToInt(tx + radius + 1));
                var y0 = Mathf.Max(0, Mathf.FloorToInt(ty - radius - 1));
                var y1 = Mathf.Min(Height - 1, Mathf.CeilToInt(ty + radius + 1));
                for (var y = y0; y <= y1; y++)
                {
                    for (var x = x0; x <= x1; x++)
                    {
                        var d = Mathf.Sqrt((x + 0.5f - tx) * (x + 0.5f - tx) + (y + 0.5f - ty) * (y + 0.5f - ty));
                        var a = Mathf.Clamp01(radius - d + 0.5f) * color.a;
                        if (a <= 0f) continue;
                        Blend(x, y, new Color(color.r, color.g, color.b, a));
                    }
                }
            }

            void Blend(int x, int y, Color src)
            {
                var i = y * Width + x;
                var dst = _pixels[i];
                // 重ねるほど濃くなる（鉛筆の重ね描き）。色は上書き寄り
                var a = src.a + dst.a * (1f - src.a);
                if (a <= 0f) return;
                var r = (src.r * src.a + dst.r * dst.a * (1f - src.a)) / a;
                var g = (src.g * src.a + dst.g * dst.a * (1f - src.a)) / a;
                var b = (src.b * src.a + dst.b * dst.a * (1f - src.a)) / a;
                _pixels[i] = new Color(r, g, b, a);
            }

            /// <summary>px 座標の点を通る線。太さは px。</summary>
            public void Stroke(IReadOnlyList<Vector2> points, float widthPx, Color color)
            {
                var radius = widthPx * Texels / 2f;
                for (var i = 1; i < points.Count; i++)
                {
                    var a = (points[i - 1] + new Vector2(_pad, _pad)) * Texels;
                    var b = (points[i] + new Vector2(_pad, _pad)) * Texels;
                    var length = Vector2.Distance(a, b);
                    var steps = Mathf.Max(1, Mathf.CeilToInt(length / 0.6f));
                    for (var s = 0; s <= steps; s++)
                    {
                        var p = Vector2.Lerp(a, b, s / (float)steps);
                        Dot(p.x, p.y, radius, color);
                    }
                }
            }

            /// <summary>中を塗る（矩形・少しはみ出してもよい）。</summary>
            public void Fill(float x, float y, float w, float h, Color color)
            {
                var x0 = Mathf.Max(0, Mathf.FloorToInt((x + _pad) * Texels));
                var x1 = Mathf.Min(Width, Mathf.CeilToInt((x + w + _pad) * Texels));
                var y0 = Mathf.Max(0, Mathf.FloorToInt((y + _pad) * Texels));
                var y1 = Mathf.Min(Height, Mathf.CeilToInt((y + h + _pad) * Texels));
                for (var ty = y0; ty < y1; ty++)
                {
                    for (var tx = x0; tx < x1; tx++) Blend(tx, ty, color);
                }
            }

            public Sprite ToSprite(Vector2 pivot, Vector4 border = default)
            {
                var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.DontSave,
                };
                texture.SetPixels(_pixels);
                texture.Apply();
                var sprite = Sprite.Create(texture, new UnityEngine.Rect(0, 0, Width, Height), pivot,
                    MockShapes.PixelsPerUnit * Texels, 0, SpriteMeshType.FullRect, border);
                sprite.hideFlags = HideFlags.DontSave;
                return sprite;
            }
        }

        /// <summary>手のぶれ：線の途中を少しずつ横にずらした点列。</summary>
        static List<Vector2> Wobbly(Vector2 a, Vector2 b, float wobble, System.Random random)
        {
            var points = new List<Vector2>();
            var length = Vector2.Distance(a, b);
            var segments = Mathf.Max(2, Mathf.CeilToInt(length / 7f));
            var normal = new Vector2(-(b - a).y, (b - a).x).normalized;
            var drift = 0f;
            for (var i = 0; i <= segments; i++)
            {
                var t = i / (float)segments;
                drift = Mathf.Lerp(drift, ((float)random.NextDouble() * 2f - 1f) * wobble, 0.6f);
                var taper = Mathf.Sin(t * Mathf.PI); // 端はぶれない
                points.Add(Vector2.Lerp(a, b, t) + normal * drift * taper);
            }
            return points;
        }

        /// <summary>角を少しはみ出させて4辺を別々に引いた四角。</summary>
        static void SketchRect(Sheet canvas, float w, float h, float widthPx, Color color, System.Random random, float overshoot = 2.5f)
        {
            float Jit(float amount) => ((float)random.NextDouble() * 2f - 1f) * amount;
            var corners = new[]
            {
                new Vector2(Jit(1f), Jit(1f)),
                new Vector2(w + Jit(1f), Jit(1f)),
                new Vector2(w + Jit(1f), h + Jit(1f)),
                new Vector2(Jit(1f), h + Jit(1f)),
            };
            for (var i = 0; i < 4; i++)
            {
                var a = corners[i];
                var b = corners[(i + 1) % 4];
                var dir = (b - a).normalized;
                var start = a - dir * ((float)random.NextDouble() * overshoot);
                var end = b + dir * ((float)random.NextDouble() * overshoot);
                canvas.Stroke(Wobbly(start, end, 0.9f, random), widthPx, color);
            }
        }

        /// <summary>斜線のハッチング。</summary>
        static void Hatch(Sheet canvas, float w, float h, float spacing, float widthPx, Color color, System.Random random, bool cross = false)
        {
            // x − y = c の斜線を、矩形の中だけ少し内側に引く
            for (var c = -h + spacing / 2f; c < w; c += spacing)
            {
                var a = c >= 0f ? new Vector2(c, 0f) : new Vector2(0f, -c);
                var b = c + h <= w ? new Vector2(c + h, h) : new Vector2(w, w - c);
                var dir = (b - a).normalized;
                a += dir * 1.5f;
                b -= dir * 1.5f;
                if (Vector2.Distance(a, b) < 3f) continue;
                canvas.Stroke(Wobbly(a, b, 0.5f, random), widthPx, color);
                if (cross) canvas.Stroke(Wobbly(new Vector2(w - a.x, a.y), new Vector2(w - b.x, b.y), 0.5f, random), widthPx, color);
            }
        }

        static Sprite Cached(string key, Func<Sprite> create)
        {
            if (!Cache.TryGetValue(key, out var sprite) || sprite == null)
            {
                sprite = create();
                Cache[key] = sprite;
            }
            return sprite;
        }

        /// <summary>
        /// ブロック。kind＝"normal" / "hard" / "base"、danger＝残りHP1（赤鉛筆）。
        /// 左上が原点（pivot (0,1)）なので、ブロックの x と上面の位置にそのまま置ける。
        /// </summary>
        public static Sprite Block(string kind, bool danger, int variant, float w, float h) =>
            Cached($"block-{kind}-{danger}-{variant}-{w:0.0}x{h:0.0}", () =>
            {
                const float pad = 4f;
                var random = new System.Random(variant * 7919 + kind.GetHashCode() % 1000 + (danger ? 31 : 0));
                var canvas = new Sheet(w, h, pad);
                var ink = danger ? RedPencil : Pencil;
                switch (kind)
                {
                    case "hard":
                        canvas.Fill(1f, 1f, w - 2f, h - 2f, new Color(1f, 1f, 1f, 0.55f));
                        Hatch(canvas, w, h, 5f, 0.9f, new Color(ink.r, ink.g, ink.b, 0.55f), random);
                        break;
                    case "base":
                        canvas.Fill(1f, 1f, w - 2f, h - 2f, new Color(0.85f, 0.83f, 0.78f, 0.9f));
                        Hatch(canvas, w, h, 7f, 0.8f, new Color(ink.r, ink.g, ink.b, 0.3f), random, cross: true);
                        break;
                    default:
                        canvas.Fill(1f, 1f, w - 2f, h - 2f, new Color(1f, 1f, 1f, 0.75f));
                        break;
                }
                SketchRect(canvas, w, h, 1.6f, ink, random);
                // 2度なぞり（薄く）
                SketchRect(canvas, w, h, 1.0f, new Color(ink.r, ink.g, ink.b, 0.45f), random, 1.5f);
                return canvas.ToSprite(new Vector2(pad / (w + pad * 2f), 1f - pad / (h + pad * 2f)));
            });

        /// <summary>ヒビ（ギザギザの線）。ブロックの左上原点。</summary>
        public static Sprite Crack(int level, float w, float h) => Cached($"crack-{level}-{w:0.0}x{h:0.0}", () =>
        {
            const float pad = 2f;
            var random = new System.Random(level * 101);
            var canvas = new Sheet(w, h, pad);
            var color = new Color(Pencil.r, Pencil.g, Pencil.b, 0.8f);
            canvas.Stroke(new[] { new Vector2(0.36f * w, h - 2f), new Vector2(0.46f * w, h * 0.55f), new Vector2(0.4f * w, h * 0.4f), new Vector2(0.5f * w, 3f) }, 1.1f, color);
            if (level >= 2)
            {
                canvas.Stroke(new[] { new Vector2(0.72f * w, h - 3f), new Vector2(0.6f * w, h * 0.5f), new Vector2(0.7f * w, 2f) }, 1.1f, color);
                canvas.Stroke(new[] { new Vector2(0.46f * w, h * 0.55f), new Vector2(0.6f * w, h * 0.5f) }, 0.9f, color);
            }
            return canvas.ToSprite(new Vector2(pad / (w + pad * 2f), 1f - pad / (h + pad * 2f)));
        });

        /// <summary>手描きの丸（1周と少し回して閉じる）。fill は中の塗り。直径は px。</summary>
        public static Sprite Ball(string key, float diameter, Color fill, Color ink) => Cached($"ball-{key}-{diameter}", () =>
        {
            const float pad = 4f;
            var random = new System.Random(key.Length * 17 + 3);
            var canvas = new Sheet(diameter, diameter, pad);
            var center = new Vector2(diameter / 2f, diameter / 2f);
            var r = diameter / 2f;
            // 塗り：中心から少しはみ出し気味の円
            for (var y = 0f; y <= diameter; y += 0.25f)
            {
                var dy = y - r;
                var half = Mathf.Sqrt(Mathf.Max(0f, r * r - dy * dy)) - 0.6f;
                if (half > 0f) canvas.Fill(r - half, y, half * 2f, 0.25f, fill);
            }
            var points = new List<Vector2>();
            var phase = (float)random.NextDouble() * Mathf.PI * 2f;
            const int count = 48;
            for (var i = 0; i <= count * 1.15f; i++)
            {
                var t = phase + i / (float)count * Mathf.PI * 2f;
                var rr = r + Mathf.Sin(t * 3f + phase) * 0.5f + i / (float)count * 0.8f;
                points.Add(center + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * rr);
            }
            canvas.Stroke(points, 1.6f, ink);
            return canvas.ToSprite(new Vector2(0.5f, 0.5f));
        });

        /// <summary>小さな紙くず（破片）。</summary>
        public static Sprite Scrap(int variant) => Cached($"scrap-{variant}", () =>
        {
            var random = new System.Random(variant * 13 + 5);
            var canvas = new Sheet(6f, 6f, 1.5f);
            canvas.Fill(0.5f, 0.5f, 5f, 5f, new Color(1f, 1f, 1f, 0.9f));
            SketchRect(canvas, 6f, 6f, 1f, Pencil, random, 1f);
            return canvas.ToSprite(new Vector2(0.5f, 0.5f));
        });

        /// <summary>横いっぱいの手描きの線（奈落・ゴール）。zigzag なら波線、dashed なら破線。</summary>
        public static Sprite Line(string key, float width, Color color, bool zigzag, bool dashed) => Cached($"line-{key}", () =>
        {
            const float pad = 4f;
            var random = new System.Random(key.GetHashCode() % 997);
            var canvas = new Sheet(width, 8f, pad);
            if (zigzag)
            {
                var points = new List<Vector2>();
                for (var x = 0f; x <= width; x += 6f) points.Add(new Vector2(x, 4f + ((int)(x / 6f) % 2 == 0 ? -2.5f : 2.5f)));
                canvas.Stroke(points, 1.6f, color);
            }
            else
            {
                var step = dashed ? 16f : width;
                for (var x = 0f; x < width; x += step)
                {
                    var end = Mathf.Min(width, x + (dashed ? 10f : width));
                    canvas.Stroke(Wobbly(new Vector2(x, 4f), new Vector2(end, 4f), 0.8f, random), 1.8f, color);
                }
            }
            return canvas.ToSprite(new Vector2(pad / (width + pad * 2f), 0.5f));
        });

        /// <summary>UI 用：手描きの枠（Sliced）。fill は中の色。</summary>
        public static Sprite UiBox(string key, Color fill, Color ink, float widthPx = 1.6f) => Cached($"uibox-{key}", () =>
        {
            const float size = 40f;
            const float pad = 3f;
            var random = new System.Random(key.Length * 31 + 7);
            var canvas = new Sheet(size, size, pad);
            if (fill.a > 0f) canvas.Fill(1f, 1f, size - 2f, size - 2f, fill);
            SketchRect(canvas, size, size, widthPx, ink, random, 2f);
            var border = (pad + 10f) * Texels;
            return canvas.ToSprite(new Vector2(0.5f, 0.5f), new Vector4(border, border, border, border));
        });

        /// <summary>UI 用：手描きの丸囲み（選択中の印）。</summary>
        public static Sprite UiCircle => Cached("uicircle", () =>
        {
            const float w = 60f, h = 30f, pad = 3f;
            var canvas = new Sheet(w, h, pad);
            var points = new List<Vector2>();
            for (var i = 0; i <= 56; i++)
            {
                var t = 0.3f + i / 48f * Mathf.PI * 2f;
                var grow = i / 48f;
                points.Add(new Vector2(w / 2f + Mathf.Cos(t) * (w / 2f - 1f - grow), h / 2f + Mathf.Sin(t) * (h / 2f - 1f + grow * 0.5f)));
            }
            canvas.Stroke(points, 1.8f, RedPencil);
            return canvas.ToSprite(new Vector2(0.5f, 0.5f));
        });

        static Font _font;

        /// <summary>手書きっぽいOSのフォント（なければ普通の日本語フォント）。</summary>
        public static Font Font
        {
            get
            {
                if (_font == null)
                {
                    _font = Font.CreateDynamicFontFromOSFont(new[]
                    {
                        "Klee", "Klee Medium", "UD Digi Kyokasho N-R", "UD デジタル 教科書体 N-R", "UD Digi Kyokasho NK-R",
                        "Ink Free", "Segoe Print", "Comic Sans MS",
                        "Hiragino Sans", "Yu Gothic UI", "Meiryo", "Noto Sans CJK JP", "MS Gothic", "Segoe UI Symbol",
                    }, 32);
                    _font.hideFlags = HideFlags.DontSave;
                }
                return _font;
            }
        }
    }
}

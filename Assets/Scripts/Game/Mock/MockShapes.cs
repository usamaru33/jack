using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlockClimber.Game.Mock
{
    /// <summary>
    /// モック表示用の図形スプライトを実行時に作る（画像アセットを使わない）。
    /// ワールドは 1ユニット＝モックの42px（横幅420px＝10ユニット）。
    /// </summary>
    public static class MockShapes
    {
        public const float PixelsPerUnit = 42f;
        const int Supersample = 4;

        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public static float Px(float px) => px / PixelsPerUnit;

        public static Color Hex(string hex, float alpha = 1f)
        {
            ColorUtility.TryParseHtmlString(hex, out var color);
            color.a = alpha;
            return color;
        }

        public static Color Rgba(int r, int g, int b, float a) => new Color(r / 255f, g / 255f, b / 255f, a);

        static Texture2D NewTexture(int width, int height, Func<int, int, Color> pixel)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color[width * height];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++) pixels[y * width + x] = pixel(x, y);
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        static Sprite Cached(string key, Func<Sprite> create)
        {
            if (!Cache.TryGetValue(key, out var sprite) || sprite == null)
            {
                sprite = create();
                sprite.hideFlags = HideFlags.DontSave;
                Cache[key] = sprite;
            }
            return sprite;
        }

        /// <summary>白い四角（1ユニット四方）。</summary>
        public static Sprite Square => Cached("square", () =>
            Sprite.Create(NewTexture(4, 4, (x, y) => Color.white), new UnityEngine.Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f));

        /// <summary>角丸の白い四角。SpriteRenderer の Sliced で使う。radius はモックの px。</summary>
        public static Sprite RoundedRect(float radiusPx) => Cached($"round{radiusPx}", () =>
        {
            var r = Mathf.Max(1, Mathf.CeilToInt(radiusPx * Supersample));
            var size = r * 2 + 2;
            var texture = NewTexture(size, size, (x, y) =>
            {
                var cx = Mathf.Clamp(x + 0.5f, r, size - r);
                var cy = Mathf.Clamp(y + 0.5f, r, size - r);
                var d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                return new Color(1f, 1f, 1f, Mathf.Clamp01(r - d + 0.5f));
            });
            return Sprite.Create(texture, new UnityEngine.Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
                PixelsPerUnit * Supersample, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
        });

        /// <summary>UI（uGUI）用の角丸。ピクセル単位の半径。</summary>
        public static Sprite UiRoundedRect(int radius) => Cached($"uiround{radius}", () =>
        {
            var r = radius * 2;
            var size = r * 2 + 2;
            var texture = NewTexture(size, size, (x, y) =>
            {
                var cx = Mathf.Clamp(x + 0.5f, r, size - r);
                var cy = Mathf.Clamp(y + 0.5f, r, size - r);
                var d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                return new Color(1f, 1f, 1f, Mathf.Clamp01(r - d + 0.5f));
            });
            return Sprite.Create(texture, new UnityEngine.Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
                200f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
        });

        /// <summary>直径1ユニットの円。</summary>
        public static Sprite Circle => Cached("circle", () => CircleSprite((dx, dy, d) => Color.white));

        /// <summary>直径1ユニットの輪。thickness は半径に対する太さの割合。</summary>
        public static Sprite Ring(float thickness) => Cached($"ring{thickness}", () =>
        {
            const int size = 128;
            const float outer = size / 2f - 1f;
            var inner = outer * (1f - thickness);
            var texture = NewTexture(size, size, (x, y) =>
            {
                var d = Mathf.Sqrt((x + 0.5f - size / 2f) * (x + 0.5f - size / 2f) + (y + 0.5f - size / 2f) * (y + 0.5f - size / 2f));
                var a = Mathf.Clamp01(outer - d + 0.5f) * Mathf.Clamp01(d - inner + 0.5f);
                return new Color(1f, 1f, 1f, a);
            });
            return Sprite.Create(texture, new UnityEngine.Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        });

        /// <summary>
        /// 径方向グラデーションの円（ボールの本体）。光源はボールの左上（半径の30%）。
        /// stops は (位置0〜1, 色)。
        /// </summary>
        public static Sprite RadialBall(string key, params (float t, Color color)[] stops) => Cached($"ball{key}", () =>
            CircleSprite((dx, dy, d) =>
            {
                // 光源 (−0.3, +0.3)（左上）から、円の縁までの距離で 0〜1
                var lx = dx + 0.3f;
                var ly = dy - 0.3f;
                var t = Mathf.Clamp01(Mathf.Sqrt(lx * lx + ly * ly) / 1.3f);
                return Evaluate(stops, t);
            }));

        static Sprite CircleSprite(Func<float, float, float, Color> color)
        {
            const int size = 128;
            const float radius = size / 2f - 1f;
            var texture = NewTexture(size, size, (x, y) =>
            {
                var dx = (x + 0.5f - size / 2f) / radius;
                var dy = (y + 0.5f - size / 2f) / radius;
                var d = Mathf.Sqrt(dx * dx + dy * dy);
                var c = color(dx, dy, d);
                c.a *= Mathf.Clamp01((1f - d) * radius + 0.5f);
                return c;
            });
            return Sprite.Create(texture, new UnityEngine.Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        /// <summary>縦グラデーション（上→下）。高さ1ユニット・幅1ユニット。</summary>
        public static Sprite VerticalGradient(string key, params (float t, Color color)[] stopsTopToBottom) => Cached($"grad{key}", () =>
        {
            const int height = 128;
            var texture = NewTexture(2, height, (x, y) => Evaluate(stopsTopToBottom, 1f - (y + 0.5f) / height));
            return Sprite.Create(texture, new UnityEngine.Rect(0, 0, 2, height), new Vector2(0.5f, 0.5f), height,
                0, SpriteMeshType.FullRect);
        });

        static Color Evaluate((float t, Color color)[] stops, float t)
        {
            if (t <= stops[0].t) return stops[0].color;
            for (var i = 1; i < stops.Length; i++)
            {
                if (t <= stops[i].t)
                {
                    var k = (t - stops[i - 1].t) / (stops[i].t - stops[i - 1].t);
                    return Color.Lerp(stops[i - 1].color, stops[i].color, k);
                }
            }
            return stops[stops.Length - 1].color;
        }

        /// <summary>スプライトを幅 w・高さ h（ユニット）に引き伸ばす。</summary>
        public static void FitScale(Transform transform, Sprite sprite, float width, float height)
        {
            var size = sprite.bounds.size;
            transform.localScale = new Vector3(width / size.x, height / size.y, 1f);
        }

        static Font _font;

        /// <summary>日本語が出るOSのフォント。</summary>
        public static Font Font
        {
            get
            {
                if (_font == null)
                {
                    _font = Font.CreateDynamicFontFromOSFont(new[]
                    {
                        "Hiragino Sans", "Hiragino Kaku Gothic ProN", "Yu Gothic UI", "Meiryo UI", "Meiryo",
                        "Noto Sans CJK JP", "Noto Sans JP", "MS Gothic", "Arial",
                        // 記号（↻ ♪ ♛ ✸ など）の予備
                        "Segoe UI Symbol", "Segoe UI Emoji", "Apple Symbols",
                    }, 32);
                    _font.hideFlags = HideFlags.DontSave;
                }
                return _font;
            }
        }
    }
}

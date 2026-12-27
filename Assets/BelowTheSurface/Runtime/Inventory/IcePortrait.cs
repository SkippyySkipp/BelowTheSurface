using System.Collections.Generic;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    internal static partial class IcePortrait
    {
        const int Size = 128;
        static readonly Dictionary<(Sprite, bool, bool, bool), Sprite> cache = new();
        static readonly int[] lengths = { 9, 15, 11, 18, 8 };

        // Read only the requested portrait, including when the source is an unreadable atlas.
        internal static Sprite For(Sprite source, bool ice = true, bool storm = false, bool moon = false)
        {
            if (!source || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return source;
            var key = (source, ice, storm, moon);
            if (cache.TryGetValue(key, out var cached) && cached) return cached;
            var atlas = source.texture;
            var rect = source.textureRect;
            var scale = new Vector2(rect.width / atlas.width, rect.height / atlas.height);
            var offset = new Vector2(rect.x / atlas.width, rect.y / atlas.height);
            var image = new Texture2D(Size, Size, TextureFormat.RGBA32, false) {
                name = source.name + (moon ? " lunar" : "") + (storm ? " storm" : "") + (ice ? " frost" : ""), wrapMode = TextureWrapMode.Clamp
            };
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(Size, Size, 0, RenderTextureFormat.ARGB32);
            try
            {
                Graphics.Blit(atlas, target, scale, offset);
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, Size, Size), 0, 0, false);
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
            // Tight sprites can fill their entire rect. Reserve space below the belly
            // and restore the source aspect ratio before fitting the ice.
            var sample = image.GetPixels32();
            var pixels = new Color32[Size * Size];
            int margin = ice ? 18 : 4;
            float fit = Mathf.Min((Size - 4) / rect.width, (Size - margin - 4) / rect.height);
            int width = Mathf.Max(1, Mathf.RoundToInt(rect.width * fit));
            int height = Mathf.Max(1, Mathf.RoundToInt(rect.height * fit));
            int left = (Size - width) / 2;
            int lower = margin + (Size - margin - 4 - height) / 2;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pixels[(lower + y) * Size + left + x] =
                        sample[(y * Size / height) * Size + x * Size / width];
            if (ice) Paint(pixels);
            if (moon || storm) Weather(pixels, storm, moon, lower + height / 2);
            image.SetPixels32(pixels);
            image.Apply(false, true);
            return cache[key] = Sprite.Create(image, new Rect(0, 0, Size, Size), Vector2.one * .5f,
                Size, 0, SpriteMeshType.FullRect);
        }

        // Keep species markings and alpha. Trace hot red lateral lines and branching
        // lightning in portrait space so the effect stays readable in a small slot.
        static void Weather(Color32[] pixels, bool storm, bool moon, int mid)
        {
            var rim = new Color32(255, 42, 52, 255);
            var arc = new Color32(64, 138, 255, 255);
            var core = new Color32(217, 255, 255, 255);
            for (int y = 1; y < Size - 1; y++)
            for (int x = 1; x < Size - 1; x++)
            {
                int i = y * Size + x;
                Color32 c = pixels[i];
                if (c.a < 20 || (y < mid - 12 && c.b > 220 && c.g > 160)) continue;
                float l = (.3f * c.r + .55f * c.g + .15f * c.b) / 255;
                bool edge = pixels[i-1].a < 50 || pixels[i+1].a < 50 ||
                    pixels[i-Size].a < 50 || pixels[i+Size].a < 50;
                var tint = moon ? Color32.Lerp(new Color32(38, 3, 28, 255), rim, l) :
                    Color32.Lerp(new Color32(10, 9, 59, 255), arc, l);
                Color32 paint = Color32.Lerp(c, tint, moon ? .75f : .59f);
                if (moon)
                {
                    float line = Mathf.Abs(y - mid - 4 * Mathf.Sin(x * .065f));
                    float vein = Mathf.Abs(line - Mathf.Abs((x + 9) % 26 - 13) * 1.6f);
                    if (edge || line < 5 || (x < 90 && vein < 1.6f)) paint = rim;
                    if (line < 1.6f) paint = new Color32(255, 193, 119, 255);
                }
                if (storm)
                {
                    float v = y - mid;
                    float bolt = Mathf.Min(ArcDistance(x, v, 36, 1), ArcDistance(x, v, 82, -1));
                    float fork = Mathf.Min(ArcDistance(x, v - 10, 58, -1), ArcDistance(x, v + 9, 100, 1));
                    if (bolt < 6) paint = Color32.Lerp(paint, arc, 1 - bolt / 6);
                    if (bolt < 3.6f || fork < 1.8f || (edge && !moon)) paint = arc;
                    if (bolt < 1.55f || fork < .75f) paint = core;
                }
                paint.a = c.a;
                pixels[i] = paint;
            }
        }

        static float ArcDistance(float x, float y, float center, float direction)
        {
            // Alternate long leaders with short return strokes.
            float offset = y < -18 ? -3 + (y + 18) * .85f :
                y < -13 ? -3 - (y + 18) * 2.3f :
                y < 4 ? -14.5f + (y + 13) * 1.25f :
                y < 9 ? 6.75f - (y - 4) * 2.7f :
                y < 24 ? -6.75f + (y - 9) * 1.28f :
                12.45f - (y - 24) * .54f;
            return Mathf.Abs(x - center - direction * offset);
        }

        static void Paint(Color32[] pixels)
        {
            var snow = new Color32(237, 255, 255, 255);
            var blue = new Color32(47, 172, 231, 255);
            var light = new Color32(119, 239, 255, 255);
            // Follow the actual belly profile so the crystals meet fins and curved bodies.
            var bottom = new int[Size];
            for (int x = 0; x < Size; x++)
            {
                int y = 0;
                while (y < Size && pixels[y * Size + x].a < 120) y++;
                bottom[x] = y;
                for (int row = y; row < Size; row++)
                {
                    int i = row * Size + x;
                    var c = pixels[i];
                    if (c.a == 0) continue;
                    int edge = row - y;
                    bool crest = row >= Size - 3 || pixels[i + Size * 3].a < 80;
                    int band = 6 + Mathf.RoundToInt(3 * Mathf.Sin(.37f * x));
                    var tint = edge < 3 || crest ? snow : edge < band ? light : blue;
                    pixels[i] = Color32.Lerp(c, tint, crest || edge < band ? .88f : .18f);
                    pixels[i].a = c.a;
                }
            }
            // Fit the frost to the opaque belly, including portraits with atlas padding.
            int left = 0, right = Size - 1;
            while (left < Size && bottom[left] == Size) left++;
            while (right > left && bottom[right] == Size) right--;
            if (right - left < 16) return;
            for (int n = 0; n < lengths.Length; n++)
            {
                int x = Mathf.RoundToInt(Mathf.Lerp(left, right, .28f + n * .115f));
                if (bottom[x] >= Size - 3 || pixels[(bottom[x] + 2) * Size + x].a < 100) continue;
                int root = bottom[x] + 2;
                int length = Mathf.Min(root, lengths[n] + 2);
                for (int d = 0; d < length; d++)
                {
                    int width = Mathf.RoundToInt(4 * (1f - (float)d / length));
                    int center = x;
                    for (int u = -width; u <= width; u++)
                        pixels[(root - d) * Size + center + u] =
                            d < 4 || u == -width || width == 0 ? snow : u < 1 ? light : blue;
                }
            }
        }
    }
}

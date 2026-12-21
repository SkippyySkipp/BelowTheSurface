using UnityEngine;
using UnityEngine.UI;

namespace BelowTheSurface.Player
{
    // One transparent HUD mesh. Fixed seeds keep each branch in place as it grows.
    public sealed class VisorFracture : MaskableGraphic
    {
        private int stage;
        private uint seed;

        internal void Show(float severity)
        {
            int next = Mathf.CeilToInt(severity * 60);
            if (stage == next) return;
            stage = next;
            enabled = stage > 0;
            SetVerticesDirty();
        }

        private float Noise()
        {
            seed = unchecked(seed * 1664525u + 1013904223u);
            return (seed >> 8) / 16777216f;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = rectTransform.rect;
            float t = stage / 60f;
            float unit = Mathf.Min(r.width, r.height);
            if (stage == 0 || unit <= 0) return;
            // Only the tint changes with pressure. Leave the middle of each edge clear.
            float reach = unit * .022f;
            float opacity = .17f + .2f * t;
            for (int edge = 0; edge < 4; edge++)
            {
                Vector2 inward = edge < 2 ? Vector2.right : Vector2.up;
                if (edge % 2 == 1) inward = -inward;
                Vector2 along = Vector2.Perpendicular(inward);
                float span = edge < 2 ? r.height : r.width;
                Vector2 mid = r.center - inward * (edge < 2 ? r.width : r.height) * .5f;
                Vector2 a = mid - along * span * .5f, b = mid + along * span * .5f;
                CornerGlow(mesh, a, along * (span * .23f), inward * reach, opacity);
                CornerGlow(mesh, b, -along * (span * .23f), inward * reach, opacity);
                for (int i = 0; i < 4; i++)
                {
                    seed = (uint)(17391 + 39433 * edge + i * 89539);
                    float delay = i == 0 ? edge * .14f : .28f + Noise() * .5f;
                    if (t <= delay) continue;
                    float progress = Mathf.Clamp01((t - delay) * 1.8f);
                    float u = (i + .18f + .64f * Noise()) * .25f;
                    Vector2 start = Vector2.Lerp(a, b, u);
                    Vector2 direction = (inward + along * (.5f - u + Noise() - .5f)).normalized;
                    Branch(mesh, start, direction, unit * (.018f + Noise() * .021f),
                        unit * .0025f, 1 + (int)(progress * 12), true);
                }
            }
        }

        private static void CornerGlow(VertexHelper mesh, Vector2 corner, Vector2 along, Vector2 inward, float opacity)
        {
            const int steps = 12;
            for (int i = 0; i <= steps; i++)
            {
                float u = i / (float)steps;
                float falloff = 1f - Mathf.SmoothStep(0f, 1f, u);
                Vector2 p = corner + along * u;
                int index = mesh.currentVertCount;
                for (int j = 0; j <= 4; j++)
                {
                    float v = j * .25f;
                    float alpha = opacity * falloff * (1f - v) * (1f - v);
                    mesh.AddVert(p + inward * (v * (1f - u * u)), new Color(1f, .09f, .05f, alpha), Vector2.zero);
                    if (i == 0 || j == 0) continue;
                    int k = index + j;
                    mesh.AddTriangle(k - 6, k - 1, k);
                    mesh.AddTriangle(k - 6, k, k - 5);
                }
            }
        }

        private void Branch(VertexHelper mesh, Vector2 p, Vector2 dir, float length, float width, int count, bool main)
        {
            Vector2 side = Vector2.Perpendicular(dir);
            for (int i = 0; i < count; i++)
            {
                Vector2 q = p + length * (dir * (.55f + Noise()) + side * (Noise() - .5f) * 1.25f);
                Vector2 n = Vector2.Perpendicular(q - p).normalized * Mathf.Max(width, .8f / canvas.scaleFactor);
                Color32 light = new Color32(197, 244, 255, main ? (byte)220 : (byte)165);
                Color32 dark = new Color32(2, 13, 28, 210);
                Quad(mesh, p, q, q - n, p - n, dark, dark);
                Quad(mesh, p, q, q + n * .65f, p + n * .65f, light, light);
                if (main && i % 3 == 1)
                {
                    float sign = Noise() < .5f ? -1 : 1;
                    Branch(mesh, q, (dir * .55f + side * sign).normalized,
                        length * .55f, width * .64f, 3 + (int)(Noise() * 4), false);
                }
                width *= main ? .92f : .76f;
                p = q;
            }
        }

        private static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 near, Color32 far)
        {
            int i = mesh.currentVertCount;
            mesh.AddVert(a, near, Vector2.zero);
            mesh.AddVert(b, near, Vector2.zero);
            mesh.AddVert(c, far, Vector2.zero);
            mesh.AddVert(d, far, Vector2.zero);
            mesh.AddTriangle(i, i+1, i+2);
            mesh.AddTriangle(i, i+2, i+3);
        }
    }
}

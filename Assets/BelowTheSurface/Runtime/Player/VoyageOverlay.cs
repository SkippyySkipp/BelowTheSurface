using UnityEngine;

namespace BelowTheSurface.Player
{
    // Immediate-mode counterpart to VoyageGlass. All dimensions are in the
    // caller's scaled HUD space, including type measurement and outlines.
    internal sealed class VoyageOverlay
    {
        internal static readonly Color Cream = new Color32(255, 248, 232, 255);
        internal static readonly Color Amber = new Color32(255, 185, 99, 255);
        internal static readonly Color Rim = new Color32(255, 166, 74, 228);
        static readonly Color Edge = new Color32(19, 15, 16, 243);
        readonly GUIStyle face = new() { font = Resources.Load<Font>("FredokaOne-Regular"), richText = false };
        readonly GUIContent content = new();

        internal float Width(string text, int size)
        {
            face.fontSize = size;
            face.wordWrap = false;
            content.text = text;
            return Mathf.Ceil(face.CalcSize(content).x);
        }

        internal float Height(string text, int size, float width)
        {
            face.fontSize = size;
            face.wordWrap = true;
            content.text = text;
            return Mathf.Ceil(face.CalcHeight(content, width));
        }

        internal void Text(Rect rect, string text, int size, Color color,
            TextAnchor anchor = TextAnchor.MiddleCenter, bool wrap = false, bool richText = false)
        {
            if (string.IsNullOrEmpty(text)) return;
            face.fontSize = size;
            face.alignment = anchor;
            face.wordWrap = wrap;
            face.richText = richText;
            content.text = text;
            float stroke = Mathf.Clamp(size * .055f, 1f, 2.5f);
            face.normal.textColor = Edge;
            for (int i = 0; i < 4; i++)
            {
                var edge = rect;
                edge.x += (i & 1) == 0 ? -stroke : stroke;
                edge.y += (i & 2) == 0 ? -stroke : stroke;
                GUI.Label(edge, content, face);
            }
            face.normal.textColor = color;
            GUI.Label(rect, content, face);
            face.richText = false;
        }

        internal static void Fill(Rect rect, Color color, float radius = 0, float border = 0)
        {
            if (rect.width <= 0 || rect.height <= 0) return;
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0,
                color * GUI.color, border, radius);
        }

        internal static void Glass(Rect rect, float opacity = .41f, float radius = 13)
        {
            Fill(rect, new Color(.067f, .07f, .082f, opacity), radius);
            Fill(rect, Rim, radius, 2);
        }

        internal void Key(Rect rect, string key)
        {
            Fill(rect, new Color(.07f, .06f, .06f, .45f), 6);
            Fill(rect, Rim, 6, 1.5f);
            Text(rect, key, 17, Amber);
        }
    }
}

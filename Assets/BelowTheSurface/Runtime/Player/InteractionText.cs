using UnityEngine;
using UnityEngine.UI;

namespace BelowTheSurface.Player
{
    internal static partial class InteractionText
    {
        private static readonly Color32 Edge = new(9, 11, 17, 255);
        [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
        private static Font fredoka;
        private static Font Face => fredoka ? fredoka : fredoka = Resources.Load<Font>("FredokaOne-Regular");

        public static void Apply(Text label, int size, float width, float stroke, bool hidePanel = true)
        {
            if (!label) return;
            if (hidePanel && label.transform.parent.TryGetComponent<Image>(out var background))
                background.enabled = false;
            if (Face) label.font = Face;
            label.fontStyle = FontStyle.Normal;
            label.color = Color.white;
            label.supportRichText = false;
            label.alignment = TextAnchor.MiddleCenter;
            label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = size * 2 / 3;
            label.resizeTextMaxSize = label.fontSize = size;
            if (!label.TryGetComponent<Outline>(out var outline))
                outline = label.gameObject.AddComponent<Outline>();
            outline.effectColor = Edge;
            outline.effectDistance = new Vector2(stroke, -stroke);
        }

        // Co-op tags and key hints are drawn by OnGUI, outside the HUD canvas.
        [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
        private static GUIStyle tag;
        public static void Draw(Rect rect, string text, bool left = false, Color? ink = null)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(text)) return;
            tag ??= new GUIStyle { richText = false, clipping = TextClipping.Clip };
            tag.font = Face;
            foreach (char c in text)
            {
                if (Face && Face.HasCharacter(c)) continue;
                tag.font = GUI.skin.label.font;
                break;
            }
            tag.fontSize = left ? 16 : 18;
            tag.alignment = left ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            tag.normal.textColor = Edge;
            for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
                if (x != 0 || y != 0)
                    GUI.Label(new Rect(rect.x+x, rect.y+y, rect.width, rect.height), text, tag);
            tag.normal.textColor = ink ?? Color.white;
            GUI.Label(rect, text, tag);
        }
    }
}

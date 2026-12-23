using UnityEngine;
using UnityEngine.UIElements;

namespace BelowTheSurface.Player
{
    // Draw at panel resolution. Only the depth ticks and the launch sweep need repainting.
    internal static class ChartArt
    {
        internal static readonly Color Navy = new Color32(5,24,39,255);
        internal static readonly Color White = new Color32(255,253,247,248);
        internal static readonly Color Paper = new Color32(255,241,217,255);
        internal static readonly Color Orange = new Color32(255,171,80,255);
        internal static readonly Color Gold = new Color32(255,195,117,255);
        internal static readonly Color Mint = new Color32(101,230,219,255);
        internal static readonly Color Coral = new Color32(255,131,121,255);
        internal static readonly Color Steel = new Color32(119,150,161,255);

        internal static void Line(Painter2D p, Vector2 a, Vector2 b, Color color, float width)
        {
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.strokeColor = color;
            p.lineWidth = width;
            p.Stroke();
        }

        internal static void Circle(Painter2D p, Vector2 center, float r, Color color, float stroke=0)
        {
            p.BeginPath();
            p.Arc(center, r, Angle.Degrees(0), Angle.Degrees(360));
            if (stroke>0)
            {
                p.lineWidth = stroke;
                p.strokeColor = color;
                p.Stroke();
            }
            else
            {
                p.fillColor = color;
                p.Fill();
            }
        }

        internal static void Triangle(Painter2D p, Vector2 a, Vector2 b, Vector2 c, Color ink)
        {
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.LineTo(c);
            p.ClosePath();
            p.fillColor = ink;
            p.Fill();
        }

        internal static Vector2 Radial(float degrees)
        {
            float angle = degrees*Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));
        }

        internal static void Rose(Painter2D p, Vector2 center, float r)
        {
            bool large = r>30;
            Circle(p, center, r*.82f, Gold, large ? 1.8f : 1.3f);
            Circle(p, center, r*.61f, Steel, 1);
            if (large)
            {
                Circle(p, center, r*.97f, new Color32(102,203,203,80), 1);
                for (int i=0; i<72; i++)
                {
                    var dir = Radial(5*i)*r;
                    Line(p, center+dir*.86f, center+dir*(i%3==0 ? .96f : .90f),
                        i%3==0 ? Gold : Steel, i%3==0 ? 1.8f : 1);
                }
            }
            for (int i=0; i<8; i++)
            {
                bool major = i>=4;
                var direction = Radial((major ? 0 : 45)+i*90)*r;
                var side = new Vector2(-direction.y,direction.x)*(major ? .16f : .08f);
                var tip = center+direction*(major ? 1 : .56f);
                Color ink = !major ? Mint : i==4 ? Gold : Paper;
                Triangle(p,center,center-side,tip,ink);
                Triangle(p,center,center+side,tip,Color.Lerp(ink,Navy,.44f));
            }
            Circle(p, center, r*.15f, Navy);
            Circle(p, center, r*.09f, Gold);
        }

        internal static void Vital(Painter2D p, bool air)
        {
            if (air)
            {
                Circle(p, new Vector2(11.5f,20), 8, Navy, 3.6f);
                Circle(p, new Vector2(22,8), 4.5f, Navy, 3.3f);
                Circle(p, new Vector2(11.5f,20), 8, White, 2.3f);
                Circle(p, new Vector2(22,8), 4.5f, White, 2);
                Circle(p, new Vector2(25,23), 2.5f, White);
                p.BeginPath();
                p.MoveTo(new Vector2(7,20));
                p.BezierCurveTo(new Vector2(7,18),new Vector2(9,16),new Vector2(11,16));
                p.strokeColor = Paper;
                p.lineWidth = 1.7f;
                p.Stroke();
                return;
            }

            p.BeginPath();
            p.MoveTo(new Vector2(16,29));
            p.BezierCurveTo(new Vector2(-12,11),new Vector2(9,-3),new Vector2(16,9));
            p.BezierCurveTo(new Vector2(23,-3),new Vector2(44,11),new Vector2(16,29));
            p.ClosePath();
            p.lineWidth = 1.8f;
            p.strokeColor = Navy;
            p.Stroke();
            p.fillColor = Orange;
            p.Fill();
            p.BeginPath();
            p.MoveTo(new Vector2(5,16));
            p.LineTo(new Vector2(12,16));
            p.LineTo(new Vector2(15,11));
            p.LineTo(new Vector2(18,21));
            p.LineTo(new Vector2(20,16));
            p.LineTo(new Vector2(27,16));
            p.strokeColor = Navy;
            p.lineWidth = 1.8f;
            p.Stroke();
        }
    }
}

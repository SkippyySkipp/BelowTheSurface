using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace BelowTheSurface.Player
{
    internal sealed class OceanLaunch
    {
        readonly LanternWatchMenu menu;
        readonly VisualElement root, sweep, progress;
        readonly Label activity, completion;
        int lastPercent = -1;

        internal static OceanLaunch Open(Scene scene)
        {
            var panel = LanternWatchMenu.Create(scene, "OceanLaunch", 1500, true, out var view);
            if (!panel) return null;
            panel.gameObject.name = "Ocean launch";
            Object.DontDestroyOnLoad(panel.gameObject);
            return new OceanLaunch(panel,view);
        }

        OceanLaunch(LanternWatchMenu panel, VisualElement view)
        {
            menu = panel;
            root = view.Q("launch");
            root.Q("sea").generateVisualContent += DrawSea;
            root.Q("dial").generateVisualContent += ctx => ChartArt.Rose(ctx.painter2D, new Vector2(88,88), 75);
            sweep = root.Q("sweep");
            sweep.generateVisualContent += DrawSweep;
            activity = root.Q<Label>("activity");
            completion = root.Q<Label>("completion");
            progress = root.Q("progress");
        }

        internal void Refresh(bool loading, AsyncOperation scene)
        {
            sweep.style.rotate = new Rotate(Angle.Degrees(Time.unscaledTime * 60 % 360));
            if (scene == null)
            {
                activity.text = loading ? "Charting your course" : "Preparing your crew";
                completion.text = "";
                lastPercent = -1;
                // Steam has no progress estimate. Sweep a highlight without implying a percentage.
                progress.style.width = Length.Percent(26);
                progress.style.left = Length.Percent(37 + 37 * Mathf.Sin(Time.unscaledTime * 3));
                return;
            }

            // Unity reserves the last step for activation and scene setup.
            int percent = scene.isDone ? 100 : Mathf.Min(99,Mathf.FloorToInt(scene.progress*100/.9f));
            if (lastPercent == percent) return;
            lastPercent = percent;
            activity.text = percent >= 99 ? "Preparing the deck" : "Loading the ocean";
            completion.text = percent + "%";
            progress.style.left = 0;
            progress.style.width = Length.Percent(percent);
        }

        internal void Finish()
        {
            completion.text = "100%";
            activity.text = "Ready to dive";
            progress.style.left = 0;
            progress.style.width = Length.Percent(100);
            root.Query().ForEach(e => e.pickingMode = PickingMode.Ignore);
            root.pickingMode = PickingMode.Ignore;
            float start = Time.unscaledTime;
            root.schedule.Execute(() =>
            {
                float remaining = 1 - (Time.unscaledTime - start) / .24f;
                if (remaining <= 0) Close();
                else root.style.opacity = remaining;
            }).Every(16);
        }

        internal void Close()
        {
            if (menu) Object.Destroy(menu.gameObject);
        }

        static void DrawSweep(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            Vector2 c = new Vector2(88,88);
            for (int i=0; i<2; i++)
            {
                p.BeginPath();
                p.strokeColor = i==0 ? ChartArt.White : ChartArt.Orange;
                p.lineWidth = 2;
                p.Arc(c,82,Angle.Degrees(i*180-48),Angle.Degrees(i*180+2));
                p.Stroke();
                ChartArt.Circle(p,c+ChartArt.Radial(i*180+92)*82,3.5f,p.strokeColor);
            }
        }

        // Two shelves frame the type. All scenery is static vector geometry, regenerated on resize.
        static readonly ushort[] Quad = {0,1,2,2,3,0};
        static void DrawSea(MeshGenerationContext ctx)
        {
            Vector2 size = ctx.visualElement.contentRect.size;
            float w = size.x, h = size.y;
            var p = ctx.painter2D;
            var sky = ctx.Allocate(4,6);
            var surface = new Color32(19,55,78,255);
            var deep = new Color32(5,18,32,255);
            void Corner(float x, float y, Color32 color) =>
                sky.SetNextVertex(new Vertex { position = new Vector3(x,y,Vertex.nearZ), tint = color });
            Corner(0,0,surface);
            Corner(w,0,surface);
            Corner(w,h,deep);
            Corner(0,h,deep);
            sky.SetAllIndices(Quad);

            var rng = new System.Random(732);
            float Rand() => (float)rng.NextDouble();
            // Taper the sunlight into the water column, keeping the center legible.
            for (int i=0; i<13; i++)
            {
                float x = w*(.02f + (i+Rand())/13f);
                float width = w*(.008f+.045f*Rand());
                float reach = h*(.35f+.46f*Rand());
                float drift = reach * (.27f + .12f*Rand());
                var ray = ctx.Allocate(4,6);
                var light = new Color32(130,194,219,(byte)(5+Rand()*7));
                var fade = new Color32(130,194,219,0);
                void Beam(float dx, float y, Color32 color) =>
                    ray.SetNextVertex(new Vertex { position = new Vector3(x+dx,y,Vertex.nearZ), tint = color });
                Beam(0,0,light);
                Beam(width,0,light);
                Beam(width-drift,reach,fade);
                Beam(-drift,reach,fade);
                ray.SetAllIndices(Quad);
            }
            for (int i=0; i<72; i++)
            {
                Vector2 at = new Vector2(w*Rand(), h*Rand());
                if (Mathf.Abs(at.x-w*.5f)<290 && Mathf.Abs(at.y-h*.5f)<210) continue;
                ChartArt.Circle(p,at, .65f+Rand()*1.35f, new Color(.57f,.78f,.88f,.06f+.16f*Rand()));
            }
            for (int side=0; side<2; side++)
            {
                int sign = side==0 ? 1 : -1;
                float edge = side*w;
                for (int j=0; j<12; j++)
                {
                    float t = (j+Rand()*.65f)/12f;
                    Vector2 at = new Vector2(edge+sign*w*(.045f+.20f*t),h*(.18f+side*.16f+.13f*Rand()-.05f*Mathf.Sin(t*5)));
                    Fish(p,at,sign*(.015f+Rand()*.027f)*h);
                }
                for (int layer=0; layer<3; layer++)
                {
                    Color ink = layer switch {
                        0=>new Color32(13,40,56,255), 1=>new Color32(9,31,48,255), _=>new Color32(6,23,38,255) };
                    float top = h*(.44f+layer*.155f+side*.055f);
                    float shelf = w*(.27f-layer*.055f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(edge,h));
                    for (int j=0; j<=21; j++)
                    {
                        float t = j/21f;
                        float y = Mathf.Min(h,Mathf.Lerp(top,h,t*t*.64f+t*.34f)+h*(.065f*Rand()-.03f));
                        p.LineTo(new Vector2(edge+sign*t*shelf,y));
                    }
                    p.LineTo(new Vector2(edge+sign*shelf,h));
                    p.ClosePath();
                    p.fillColor = ink;
                    p.Fill();
                    for (int j=0; j<14; j++)
                    {
                        float t = Rand()*.88f;
                        float baseY = Mathf.Lerp(top,h,t*t*.64f+t*.34f) + h*.05f;
                        Kelp(p, new Vector2(edge+sign*t*shelf,baseY), h*(.09f+.18f*Rand())*(1-.5f*t),sign,ink);
                    }
                }
                for (int j=0; j<19; j++)
                {
                    float t = j/19f;
                    float x = edge+sign*w*(.16f+.053f*Mathf.Sin(t*6+side)+.055f*Rand());
                    var bubble = new Vector2(x,h*(.94f-.42f*t));
                    float radius = 1.5f+Rand()*4.8f;
                    ChartArt.Circle(p,bubble,radius,new Color32(112,179,208,30),1);
                    ChartArt.Circle(p,bubble-new Vector2(.32f,.35f)*radius,.19f*radius,new Color32(182,220,237,60));
                }
            }
        }

        static void Kelp(Painter2D p, Vector2 origin, float length, float sign, Color ink)
        {
            Vector2 Point(float t) => origin+length*new Vector2(sign*(.055f*Mathf.Sin(7*t)+t*.08f),-t);
            p.strokeColor = ink;
            p.lineWidth = length*.022f;
            p.BeginPath();
            p.MoveTo(origin);
            for (int i=1; i<=16; i++) p.LineTo(Point(i/16f));
            p.Stroke();
            for (int i=0; i<8; i++)
            {
                float t = .12f+i*.115f;
                var a = Point(t);
                float d = sign*(i%2==0 ? 1 : -1)*length*(1-t*.7f);
                var tip = a+new Vector2(d*.19f,-length*.24f);
                p.BeginPath();
                p.MoveTo(a);
                p.BezierCurveTo(a+new Vector2(.15f*d,-.05f*length),tip+new Vector2(0,.09f*length),tip);
                p.BezierCurveTo(tip+new Vector2(-.07f*d,.08f*length),a+new Vector2(.02f*d,-.19f*length),a);
                p.ClosePath();
                p.fillColor = ink;
                p.Fill();
            }
        }

        static void Fish(Painter2D p, Vector2 origin, float length)
        {
            Vector2 At(float x, float y) => origin + new Vector2(x,y)*length;
            Color ink = new Color32(6,24,38,110);
            p.BeginPath();
            p.MoveTo(At(.6f,0));
            p.BezierCurveTo(At(.27f,-.28f),At(-.15f,-.23f),At(-.5f,0));
            p.BezierCurveTo(At(-.05f,.14f),At(.19f,.25f),At(.6f,0));
            p.ClosePath();
            p.fillColor = ink;
            p.Fill();
            ChartArt.Triangle(p,At(-.36f,0),At(-.73f,-.19f),At(-.67f,.18f),ink);
            ChartArt.Triangle(p,At(-.35f,-.08f),At(.21f,-.09f),At(-.08f,-.28f),ink);
        }
    }
}

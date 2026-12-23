using UnityEngine;
using UnityEngine.UIElements;

namespace BelowTheSurface.Player
{
    // Retained on the diver's inventory panel so safe-area insets, menus and scaling stay in sync.
    internal sealed class DiveInstruments
    {
        readonly VisualElement navigation, depth, scale, location, support;
        readonly Label metres, caption, biome, province, bearing;
        readonly Meter air, health;
        int lastDepth = -1, ticks = -1, danger = -1;
        bool echo, hasLocation, hasDepth;
        string lastProvince;

        internal DiveInstruments(VisualElement hud)
        {
            navigation = hud.Q("navigation");
            var wallet = hud.Q("wallet");
            var hunt = hud.Q("hunt");
            void ClearWallet(GeometryChangedEvent evt)
            {
                if (navigation.layout.width > 0)
                {
                    navigation.EnableInClassList("below-wallet", wallet.layout.xMax + 12 > navigation.layout.xMin);
                    // Follow the measured bottom even if the bearing wraps to a second line.
                    if(hunt!=null)hunt.style.top=Mathf.Max(74,navigation.layout.yMax+7);
                }
            }
            wallet.RegisterCallback<GeometryChangedEvent>(ClearWallet);
            navigation.RegisterCallback<GeometryChangedEvent>(ClearWallet);
            depth = hud.Q("bathymeter");
            scale = depth.Q("depth-fill");
            metres = depth.Q<Label>("metres");
            caption = depth.Q<Label>("depth-caption");
            location = hud.Q("position");
            biome = location.Q<Label>("biome");
            province = location.Q<Label>("province");
            bearing = navigation.Q<Label>("bearing");
            location.Q("port-star").generateVisualContent += ctx => DrawRule(ctx, -1);
            location.Q("starboard-star").generateVisualContent += ctx => DrawRule(ctx, 1);
            support = hud.Q("life-support");
            air = new Meter(hud.Q("air"), true);
            health = new Meter(hud.Q("health"), false);
        }

        static void DrawRule(MeshGenerationContext ctx, int side)
        {
            var rect = ctx.visualElement.contentRect;
            if (rect.width < 18) return;
            var pen = ctx.painter2D;
            var star = rect.center + Vector2.right * (side * (9 - rect.width * .5f));
            var end = rect.center + Vector2.right * (side * (rect.width * .5f - 3));
            ChartArt.Line(pen, star, end, ChartArt.Orange, 1.4f);
            for (int i = 0; i < 4; i++)
            {
                Vector2 axis = ChartArt.Radial(i * 90);
                Vector2 cross = new Vector2(-axis.y, axis.x) * 2;
                ChartArt.Triangle(pen, star - cross, star + cross, star + axis * 7, ChartArt.Gold);
            }
            ChartArt.Circle(pen, star, 1.6f, ChartArt.White);
        }

        // First Dive uses IMGUI units. Map the finished panel (including any wrapped
        // heading, pressure warning and depth gauge) into that same coordinate space.
        internal Rect NavigationBounds(Vector2 viewport)
        {
            if (navigation.panel == null || (!hasLocation && !hasDepth)) return default;
            var size = navigation.panel.visualTree.layout.size;
            if (!(size.x > 0 && size.y > 0)) return default;
            var units = new Vector2(viewport.x / size.x, viewport.y / size.y);
            var bounds = navigation.worldBound;
            return new Rect(bounds.position * units, bounds.size * units);
        }

        internal void Locate(bool visible)
        {
            if (hasLocation == visible) return;
            hasLocation = visible;
            location.EnableInClassList("hidden", !visible);
            bearing.EnableInClassList("hidden", !visible || string.IsNullOrEmpty(bearing.text));
            navigation.EnableInClassList("with-region", visible);
            navigation.EnableInClassList("hidden", !hasLocation && !hasDepth);
        }

        internal void Position(string name, string localName, string info, bool warning)
        {
            biome.text = name;
            if (lastProvince != localName)
            {
                lastProvince = localName;
                bool named = !string.IsNullOrEmpty(localName);
                navigation.EnableInClassList("with-province", named);
                province.text = named ? "·  " + localName : "";
                province.EnableInClassList("hidden", !named);
            }
            bearing.text = info;
            bearing.EnableInClassList("hidden", string.IsNullOrEmpty(info));
            navigation.EnableInClassList("pressure", warning);
        }

        internal void Vitals(PlayerHealth body, PlayerVitals tank, float threshold,bool jammed=false)
        {
            support.EnableInClassList("hidden", body.IsDead || jammed);
            air.Show(tank.Oxygen, tank.MaximumOxygen, tank.OxygenNormalized <= threshold, tank.UnlimitedOxygen);
            health.Show(body.CurrentHealth, body.MaximumHealth, body.Critical || body.HealthNormalized <= threshold, false);
        }

        internal void Depth(bool visible, float value, float range, float stress, bool anomaly)
        {
            if (hasDepth != visible)
            {
                hasDepth = visible;
                navigation.EnableInClassList("with-depth", visible);
                depth.EnableInClassList("hidden", !visible);
                navigation.EnableInClassList("hidden", !hasLocation && !hasDepth);
            }
            if (!visible) return;
            int whole = Mathf.RoundToInt(value);
            if (whole != lastDepth)
            {
                lastDepth = whole;
                metres.text = $"{whole}<size=12>m</size>";
            }
            if (echo != anomaly)
            {
                echo = anomaly;
                depth.EnableInClassList("echo", echo);
                caption.EnableInClassList("hidden", !echo);
            }
            int fill = Mathf.RoundToInt(100 * Mathf.Clamp01(value / Mathf.Max(1,range)));
            int warning = Mathf.RoundToInt(12 * Mathf.Clamp01(stress));
            if (ticks != fill)
            {
                ticks = fill;
                scale.style.width = Length.Percent(fill);
            }
            if (danger == warning) return;
            danger = warning;
            metres.style.color = Color.Lerp(ChartArt.White, ChartArt.Coral, warning / 12f);
            scale.style.backgroundColor = Color.Lerp(ChartArt.Orange, ChartArt.Coral, warning / 12f);
        }

        sealed class Meter
        {
            readonly VisualElement row, level;
            readonly Label label, current, capacity;
            readonly bool oxygen;
            int value = -1, max = -1, percent = -1;
            bool low;

            internal Meter(VisualElement element, bool isAir)
            {
                row = element;
                oxygen = isAir;
                label = row.Q<Label>(className:"meter-name");
                current = row.Q<Label>(className:"current");
                capacity = row.Q<Label>(className:"capacity");
                level = row.Q(className:"level");
                row.Q(className:"glyph").generateVisualContent += ctx => ChartArt.Vital(ctx.painter2D, oxygen);
                var marks = row.Q(className:"divisions");
                marks.generateVisualContent += ctx =>
                {
                    for (int n=1; n<4; n++)
                    {
                        var v = new Vector2(marks.contentRect.width * n/4f,0);
                        ChartArt.Line(ctx.painter2D, v, v + Vector2.up*marks.contentRect.height, ChartArt.Navy, 1.5f);
                    }
                };
            }

            internal void Show(float amount, float limit, bool warning, bool unlimited)
            {
                int next = unlimited ? int.MaxValue : Mathf.CeilToInt(amount);
                int total = unlimited ? 0 : Mathf.CeilToInt(limit);
                int fill = unlimited ? 100 : Mathf.RoundToInt(100 * Mathf.Clamp01(amount / Mathf.Max(1,limit)));
                if (value!=next) current.text = unlimited ? "∞" : next.ToString();
                if (max!=total) capacity.text = unlimited ? "" : $"/ {total}";
                if (fill!=percent) level.style.width = Length.Percent(fill);
                value = next;
                max = total;
                percent = fill;
                if (low == (warning && !unlimited)) return;
                low = warning && !unlimited;
                row.EnableInClassList("low", low);
                label.text = oxygen ? (low ? "LOW AIR" : "AIR") : (low ? "LOW HP" : "HEALTH");
            }
        }
    }
}

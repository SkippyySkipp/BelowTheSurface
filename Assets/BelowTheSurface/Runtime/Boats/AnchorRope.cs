using System.Collections.Generic;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Boats
{
    // Client-side rigging. The winch and crew still share the same replicated AnchorDown.
    internal sealed class AnchorRope
    {
        readonly Transform hull, head;
        readonly BoatPrefab vessel;
        readonly MeshRenderer source, line;
        readonly Mesh mesh;
        Vector3 stow, feed, rail, hullOffset;
        readonly Quaternion rest;
        readonly bool hasEye;
        bool stowed, planted;
        Vector3 restingPoint;
        static readonly Vector3 RailOffset = new(-.069f, .204f, .117f);
        static readonly Vector3 DropOffset = new(-.26f, .09f, 0);

        internal AnchorRope(BoatPrefab boat, Transform drum, Transform anchor, Material fallback, bool authored)
        {
            vessel = boat;
            hull = boat.transform;
            head = anchor;
            hasEye = authored;
            hullOffset = boat.WinchOffset(false);
            stow = hull.InverseTransformPoint(head.position);
            rest = Quaternion.Inverse(hull.rotation) * head.rotation;
            var hub = hull.InverseTransformPoint(drum.position);
            // Tangent to the wound hemp on the inboard side, then over the cap rail.
            feed = authored ? hub + new Vector3(.066f, .018f, .07f) : hub;
            rail = authored ? hub + RailOffset : stow + Vector3.up * .22f;
            source = boat.RiggingSource;
            line = new GameObject("Anchor rope").AddComponent<MeshRenderer>();
            line.transform.SetParent(hull, false);
            line.sharedMaterial = source ? source.sharedMaterial : fallback;
            mesh = new Mesh { name = "Spliced hemp" };
            mesh.MarkDynamic();
            line.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        }

        internal void Refit(Vector3 offset)
        {
            if (!hasEye || offset == hullOffset) return;
            var move = offset - hullOffset;
            stow += move;
            feed += move;
            rail += move;
            hullOffset = offset;
            stowed = false;
        }

        internal void Dispose()
        {
            if (line) Object.Destroy(line.gameObject);
            if (mesh) Object.Destroy(mesh);
        }

        // The host can run without any renderers. Resolve the landing once, in world space,
        // so delayed clients and late joiners see the anchor on the same patch of ground.
        internal static Vector3 Landing(BoatPrefab boat)
        {
            var hull = boat.transform;
            var winch = hull.Find("Port anchor/Windlass");
            if (!winch) return Vector3.zero;
            return Bottom(DivingBell.PortSide(boat,winch.position + hull.TransformVector(RailOffset + DropOffset)), hull.lossyScale.y * .524f);
        }

        static Vector3 Bottom(Vector3 point, float height)
        {
            float bed = DeepWater.Surface(point);
            point.y = float.IsFinite(bed) ? Mathf.Min(point.y, bed + height) : point.y - 110f;
            return point;
        }

        internal void Update(float progress, float clock, Vector3 anchorBottom)
        {
            // Hull upgrades replace the materials on the same renderer.
            if (source && source.sharedMaterial != line.sharedMaterial)
                line.sharedMaterial = source.sharedMaterial;
            if (stowed && progress == 0) return;
            stowed = progress == 0;
            float release = Mathf.SmoothStep(0, 1, progress / .1f);
            float drop = Mathf.InverseLerp(.1f, 1, progress);
            float swing = Mathf.Sin(clock * 2.35f) * Mathf.Sin(drop * Mathf.PI);
            Vector3 clear = rail + DropOffset;
            Vector3 point = hull.TransformPoint(Vector3.Lerp(stow, clear, release));
            point += Vector3.up * (.09f * Mathf.Sin(release * Mathf.PI));
            point += (hull.forward * .11f + hull.right * .042f) * swing;
            if (vessel.HasBell)
                point=Vector3.Lerp(point,DivingBell.PortSide(vessel,point),release);
            if (drop > 0)
            {
                // Keep the iron still on the bottom as the floating hull pitches.
                if (drop == 1 && anchorBottom != Vector3.zero)
                    point = anchorBottom;
                else if (planted && drop == 1 &&
                    Vector3.ProjectOnPlane(point - restingPoint, Vector3.up).sqrMagnitude < 4)
                    point = restingPoint;
                else
                {
                    float height = (hasEye ? .524f : .42f) * hull.lossyScale.y;
                    point = Vector3.Lerp(point, Bottom(point, height), drop);
                }
                // A saved landing can predate the bell or a wider pressure refit.
                var clearPoint=DivingBell.PortSide(vessel,point);
                if (clearPoint!=point && drop==1)
                {
                    clearPoint.y=hull.position.y;
                    point=Bottom(clearPoint,(hasEye?.524f:.42f)*hull.lossyScale.y);
                }
                point=DivingBell.Outside(point,1.15f);
                restingPoint = point;
            }
            planted = drop == 1;
            var hanging = Quaternion.LookRotation(Vector3.ProjectOnPlane(hull.forward, Vector3.up))
                * Quaternion.Euler(5 * swing, rest.eulerAngles.y + 12 * swing, 6 * swing);
            head.SetPositionAndRotation(point, Quaternion.Slerp(hull.rotation * rest, hanging, release));

            vertices.Clear();
            normals.Clear();
            tangents.Clear();
            uv.Clear();
            triangles.Clear();
            path.Clear();
            Vector3 eye = hull.InverseTransformPoint(head.position);
            Vector3 lead = Vector3.up;
            Vector3 reference = Vector3.forward;
            if (hasEye)
            {
                Quaternion orientation = Quaternion.Inverse(hull.rotation) * head.rotation;
                Vector3 radial = orientation * Quaternion.AngleAxis(-71 * (1 - release), Vector3.forward) * Vector3.up;
                // Keep the bight in the eye, but let the neck turn towards the rail under load.
                Vector3 towardRail = (rail - eye).normalized;
                lead = Vector3.RotateTowards(radial, towardRail, release * .88f, 0);
                reference = Splice(eye, radial, lead, orientation * Vector3.forward);
            }
            else path.Add(eye);

            // Payout is measured from the splice. Keep the top bend short even on long drops.
            Vector3 start = path[path.Count - 1];
            float length = Vector3.Distance(start, rail);
            float pull = Mathf.Clamp01(length / 2);
            float drift = Mathf.Min(.32f, length * .026f) * pull;
            Vector3 current = Vector3.forward * (drift * (.66f + .34f * Mathf.Sin(clock * .83f)));
            Vector3 shoulder = rail + new Vector3(-.16f, -.125f, 0);
            float bend = Mathf.SmoothStep(0, 1, (rail.y - start.y) / .42f);
            Vector3 corner = Vector3.Lerp(rail, shoulder, bend);
            Vector3 incoming = Vector3.Lerp(Vector3.right, Vector3.up, bend).normalized;
            float span = Vector3.Distance(corner, start);
            // A fair curve between the two fittings. With the bell down, run
            // vertically past the shell before sweeping back to the fairlead.
            Vector3 tangent=start+lead*Mathf.Clamp(span*.28f,.075f,.27f);
            if (vessel.HasBell && drop>0)
            {
                Vector3 iron=hull.TransformPoint(start), block=hull.TransformPoint(corner);
                float depth=Mathf.Max(.01f,block.y-iron.y);
                float open=Mathf.SmoothStep(0,1,Mathf.InverseLerp(DivingBell.Dock,DivingBell.Deployed,vessel.Bell.Depth));
                float sweep=Mathf.Lerp(depth,Mathf.Min(depth,Mathf.Max(4,vessel.Bell.Depth-4.9f)),open);
                var axis=Vector3.ProjectOnPlane(iron-block,Vector3.up);
                Vector3 guide=hull.InverseTransformPoint(block+axis-Vector3.up*sweep);
                if(depth-sweep>.05f)
                {
                    var rise=hull.InverseTransformVector(Vector3.up*((depth-sweep)*.32f));
                    Curve(start,tangent+current,guide-rise+current,guide,Mathf.Clamp(Mathf.CeilToInt((depth-sweep)*2),12,384));
                }
                else guide=start;
                Vector3 run=corner-guide;
                Vector3 lower=guide==start ? Vector3.Lerp(run,hull.InverseTransformVector(Vector3.up*sweep),open)
                    : hull.InverseTransformVector(Vector3.up*sweep);
                Curve(guide,guide+lower*.34f+current,corner-run*.32f+current,corner,
                    Mathf.Clamp(Mathf.CeilToInt(run.magnitude*4),28,384));
                incoming=(run*.32f-current).normalized;
            }
            else Curve(start,tangent+current,corner-incoming*Mathf.Max(.11f,span*.32f)+current,corner,
                Mathf.Clamp(Mathf.CeilToInt(span/.32f),12,512));
            if (bend > .001f)
                Curve(corner, corner + incoming * (.085f * bend), rail + Vector3.left * (.09f * bend), rail, 9);
            Curve(rail, rail + Vector3.right * .12f, feed + Vector3.up * .17f, feed, 18);
            Tube(.023f, false, reference);
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTangents(tangents);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
        }

        // A bight through the 96 mm opening, with four turns of darker seizing over the return.
        Vector3 Splice(Vector3 eye, Vector3 radial, Vector3 lead, Vector3 axis)
        {
            Vector3 neck = eye + radial * .064f;
            Vector3 cross = Quaternion.FromToRotation(radial, lead) * axis;
            Vector3 side = Vector3.Cross(lead, cross);
            for (int i = 0; i <= 64; i++)
            {
                float t = i / 64f, a = t * 8 * Mathf.PI;
                float width = Mathf.Lerp(.044f, .028f, t * t);
                float tuck = Mathf.Clamp01(Mathf.Min(t, 1 - t) * 32);
                path.Add(neck + lead * (.047f + .052f * t) +
                    cross * (width * tuck * Mathf.Cos(a)) + side * (.026f * Mathf.Sin(a)));
            }
            Tube(.007f, true, lead);
            path.Clear();
            path.Add(neck + lead * .093f);
            path.Add(neck + lead * .065f - cross * .014f);
            path.Add(neck + lead * .046f - cross * .02f);
            for (int i = 0; i <= 14; i++)
            {
                float a = i * Mathf.PI / 14;
                path.Add(neck - radial * (.043f * Mathf.Sin(a)) - axis * (.044f * Mathf.Cos(a)));
            }
            path.Add(neck + lead * .046f + cross * .02f);
            path.Add(neck + lead * .065f + cross * .014f);
            path.Add(neck + lead * .099f);
            return side;
        }

        void Curve(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int count)
        {
            for (int i = 1; i <= count; i++)
            {
                float t = (float)i / count, s = 1 - t;
                path.Add(a * (s*s*s) + b * (3*s*s*t) + c * (3*s*t*t) + d * (t*t*t));
            }
        }

        const int Sides = 12;
        static readonly Vector2[] Circle = CrossSection();

        static Vector2[] CrossSection()
        {
            var points = new Vector2[Sides + 1];
            for (int j = 0; j < Sides; j++)
            {
                float angle = j * (2 * Mathf.PI / Sides);
                points[j] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }
            points[Sides] = points[0];
            return points;
        }

        readonly List<Vector3> path = new(128);
        readonly List<Vector3> vertices = new(2304), normals = new(2304);
        readonly List<Vector4> tangents = new(2304);
        readonly List<Vector2> uv = new(2304);
        readonly List<int> triangles = new(12288);

        void Tube(float radius, bool thread, Vector3 reference)
        {
            // Same trim, twist pitch and three-strand wrap as ArtSource/Tidefin/build.py.
            // Split at whole twists so a long line never samples the neighbouring timber.
            float turns = thread ? 18 : 32;
            float repeat = radius * 84 * (turns - 2) / turns;
            float distance = 0;
            Vector3 previous = path[0];
            Vector3 tangent = (path[1] - previous).normalized;
            Vector3 normal = Vector3.ProjectOnPlane(reference, tangent).normalized;
            if (normal == Vector3.zero) normal = Vector3.Cross(tangent, Vector3.up).normalized;
            Ring(previous, tangent, normal, 0, radius, thread, false);
            for (int i = 1; i < path.Count; i++)
            {
                Vector3 p = path[i];
                float step = Vector3.Distance(p, previous);
                if (step < .00001f) continue;
                Vector3 next = i + 1 < path.Count ? path[i + 1] : p;
                Vector3 direction = ((p - previous).normalized + (next - p).normalized).normalized;
                while (distance + step >= repeat)
                {
                    float fraction = (repeat - distance) / step;
                    Vector3 seam = Vector3.Lerp(previous, p, fraction);
                    Vector3 along = Vector3.Slerp(tangent, direction, fraction);
                    normal = Quaternion.FromToRotation(tangent, along) * normal;
                    Ring(seam, along, normal, 1, radius, thread, true);
                    Ring(seam, along, normal, 0, radius, thread, false);
                    step -= repeat - distance;
                    distance = 0;
                    previous = seam;
                    tangent = along;
                }
                distance += step;
                normal = Quaternion.FromToRotation(tangent, direction) * normal;
                tangent = direction;
                previous = p;
                if (step > .00001f) Ring(p, tangent, normal, distance / repeat, radius, thread, true);
            }
        }

        void Ring(Vector3 centre, Vector3 along, Vector3 normal, float u, float radius, bool thread, bool connect)
        {
            Vector3 across = Vector3.Cross(along, normal);
            float inset = 1f / (thread ? 18 : 32);
            float x = Mathf.Lerp(inset, 1 - inset, u);
            for (int j = 0; j <= Sides; j++)
            {
                float v = (float)j / Sides;
                Vector3 n = normal * Circle[j].x + across * Circle[j].y;
                int k = vertices.Count;
                vertices.Add(centre + n * radius);
                normals.Add(n);
                tangents.Add(new Vector4(along.x, along.y, along.z, -1));
                uv.Add(new Vector2(x, ((thread ? 1258 : 1162) + v * 76) / 2048f));
                if (!connect || j == 0) continue;
                int prev = k - Sides - 1;
                triangles.Add(prev - 1); triangles.Add(prev); triangles.Add(k);
                triangles.Add(prev - 1); triangles.Add(k); triangles.Add(k - 1);
            }
        }
    }
}

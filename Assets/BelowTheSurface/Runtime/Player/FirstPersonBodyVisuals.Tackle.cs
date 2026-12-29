using System.Collections;
using System.Collections.Generic;
using BelowTheSurface.Inventory;
using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Player
{
    public sealed partial class FirstPersonBodyVisuals
    {
        private Transform nozzle;
        private int nozzleStyle = -1;
        private Mesh hoseMesh;
        private Material sleeve;
        private MeshRenderer hose;
        private const int Rings = 35, Sides = 10, Bend = 11, CurrentRings = 8;
        // Match the flared rim and the two sight-glass seals in tackle.py (metres).
        private const float Rim = .389f, GlassFront = .186f, GlassBack = -.068f;
        private const float DrawIn = .51f, BellTime = .14f, GlassTime = .6f, RearTime = .11f;
        private const float ThroughTool = BellTime + GlassTime + RearTime;
        // Sleeve radius is 47 mm. Fit the entire silhouette, including fins, inside bends.
        private const float InTubeScale = .18f;
        private bool ShowVacuum => !HandsBusy && (ThirdPerson ? NetworkVacuum : profile.VacuumInHand) &&
            (transit.Count > 0 || !(heldFish.TwoHands || (liftedItem && liftedFish.TwoHands)));

        // Roll the tool across the sight line as the catch enters the glass. Use
        // all live catches so a second suction stroke cannot snap the wrist back.
        private float InspectCatch
        {
            get
            {
                float weight = 0;
                foreach (var fish in transit)
                    weight = Mathf.Max(weight, Pulse(.31f, .68f, 1.24f, 1.58f, Time.time - fish.start));
                return weight;
            }
        }
        private Vector3[] path, vertices, normals;
        private Vector2[] coordinates;
        private readonly List<(Transform model, Vector3 origin, float scale, float tubeScale, float start, float duration)> transit = new();

        // Visuals only. The school and hold have already completed the authoritative catch.
        private void SendFish(ItemDefinition fish, Vector3 localPoint, float length, ushort appearance)
        {
            if (!body || !profile || !profile.Boat) return;
            var model = fish.SpawnModel(body).transform;
            if (!ThirdPerson) ShadeGear(model);
            Ocean.CatchAppearance.Apply(model, appearance, !ThirdPerson);
            var parts = model.GetComponentsInChildren<Renderer>();
            if (parts.Length == 0) { Destroy(model.gameObject); return; }
            // Measure in model space, independent of the animated hand and first-frame renderer bounds.
            var bounds = new Bounds(Vector3.zero,Vector3.zero);
            var inverse=model.worldToLocalMatrix;
            foreach(var part in parts)
            {
                var box=part.localBounds;
                var matrix=inverse*part.localToWorldMatrix;
                for(int i=0;i<8;i++) bounds.Encapsulate(matrix.MultiplyPoint3x4(box.center+
                    Vector3.Scale(box.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));
            }
            float diameter=2*Mathf.Max(bounds.min.magnitude,bounds.max.magnitude);
            float scale = Ocean.FishSchool.ModelScale(length) / bodyScale;
            float tubeScale = Mathf.Min(scale, InTubeScale * .43f / Mathf.Max(.38f,diameter) / bodyScale);
            model.localScale = Vector3.one * scale;
            model.position = transform.TransformPoint(localPoint);
            float speed = movement.RemoteAvatar ? NetworkVacuumSpeed : profile.VacuumSpeed;
            float duration = Mathf.Clamp(Vector3.Distance(transform.position, profile.Outlet) / 22f, .65f, 5f);
            transit.Add((model, model.position, scale, tubeScale, Time.time, duration / Mathf.Max(1, speed)));
        }

        private void ClearHose()
        {
            if (hose) hose.enabled = false;
            if (nozzle) nozzle.gameObject.SetActive(false);
            foreach (var f in transit) if (f.model) Destroy(f.model.gameObject);
            transit.Clear();
        }

        private void UpdateHose(bool active)
        {
            // A docked tool is personal. Never render another player's dock over ours.
            bool docked = !ThirdPerson && !profile.VacuumTaken && profile.HasVacuum;
            if (!profile.Boat || (!active && transit.Count == 0 && !docked))
            {
                ClearHose();
                return;
            }
            var kit = TackleCatalog.Current;
            int style = movement.RemoteAvatar ? Mathf.Clamp(remoteFinish, 0, kit.intakes.Length-1) : profile.VacuumFinish;
            if (nozzleStyle != style || !nozzle)
            {
                if (nozzle) Destroy(nozzle.gameObject);
                nozzleStyle = style;
                nozzle = Instantiate(kit.intakes[style].model, body, false).transform;
                PressureTrim.Enhance(nozzle.gameObject,style,true);
                if (!ThirdPerson) ShadeGear(nozzle);
                if (!hose) BuildHose();
                sleeve.SetColor("_Tint", kit.lights[style]);
            }
            if (!nozzle.gameObject.activeSelf) nozzle.gameObject.SetActive(true);
            var outlet = profile.Outlet;
            if (!active && transit.Count == 0)
            {
                var boat = profile.Boat.transform;
                nozzle.SetPositionAndRotation(outlet + boat.up*.19f + boat.forward*.106f,
                    boat.rotation * Quaternion.Euler(-90,0,0));
                // The sleeve ends at the docking collar.
                hose.enabled = true;
                for (int j = 0; j < Rings; j++)
                    path[j] = Vector3.Lerp(nozzle.TransformPoint(0,.106f,GlassFront), outlet, j/(Rings-1f));
                DrawHose();
                return;
            }

            var sight = transform.rotation * Quaternion.Euler(Mathf.Clamp(movement.Pitch,-72,75),0,0);
            nozzle.SetPositionAndRotation(left.glove.TransformPoint(Palm(-1)) + sight * new Vector3(.012f,.025f,0),
                sight * Quaternion.Euler(-6,13+46*InspectCatch,0));
            hose.enabled = true;
            path[0] = nozzle.TransformPoint(0,.106f,GlassFront);
            path[1] = nozzle.TransformPoint(0,.106f,GlassBack);
            path[2] = nozzle.TransformPoint(0,.106f,-.182f);
            // Lead the hose behind the off hand, clear of the camera even when looking straight down.
            Vector3 start = path[2];
            Vector3 elbow = start - nozzle.forward*.24f - transform.right*.28f;
            Vector3 shoulder = harness.TransformPoint(chestCenter + new Vector3(-.46f,.02f,-.24f));
            for (int i = 3; i <= Bend; i++)
            {
                float t = (i-2f)/(Bend-2);
                path[i] = Curve(start, elbow, shoulder, t);
            }
            float sag = Mathf.Min(2, (outlet - shoulder).magnitude*.09f);
            Vector3 mid = (shoulder+outlet)*.5f - Vector3.up*(2*sag) - transform.right*.45f;
            for (int i = Bend+1; i < Rings; i++)
                path[i] = Curve(shoulder, mid, outlet, (i-Bend)/(float)(Rings-1-Bend));
            DrawHose();
            AnimateCatch();
        }

        private static Vector3 Curve(Vector3 a, Vector3 b, Vector3 c, float t) =>
            a*((1-t)*(1-t)) + b*(2*t*(1-t)) + c*(t*t);

        private void AnimateCatch()
        {
            for (int i = transit.Count-1; i >= 0; i--)
            {
                var fish = transit[i];
                float age = Time.time - fish.start;
                float progress = (age-DrawIn-ThroughTool) / fish.duration;
                if (progress >= 1)
                {
                    Destroy(fish.model.gameObject);
                    transit.RemoveAt(i);
                    continue;
                }
                Vector3 mouth = nozzle.TransformPoint(0,.106f,Rim);
                if (age < DrawIn)
                {
                    float t = age/DrawIn;
                    Vector3 approach = mouth + nozzle.forward * Mathf.Min(.48f, (mouth-fish.origin).magnitude*.5f);
                    // Corkscrew once into the bell, tapering to zero at both ends.
                    float angle = t*2*Mathf.PI;
                    Vector3 spin = nozzle.right*Mathf.Cos(angle) + nozzle.up*Mathf.Sin(angle);
                    fish.model.position = Curve(fish.origin, approach, mouth, t*t) + spin*(.125f*Mathf.Sin(t*Mathf.PI));
                    fish.model.localScale = Vector3.one * Mathf.SmoothStep(fish.scale, fish.tubeScale, Mathf.InverseLerp(.25f,1,t));
                    Vector3 dir = Vector3.Lerp(approach-fish.origin, mouth-approach, t*t);
                    if (dir.sqrMagnitude > .00001f) fish.model.forward = dir;
                }
                else if (age < DrawIn + ThroughTool)
                {
                    // Pass quickly through the opaque fittings. Spend most of the
                    // journey in clear glass with the flank turned toward the diver.
                    float t = age - DrawIn;
                    Vector3 position = t < BellTime ? Vector3.Lerp(mouth, path[0], t/BellTime) :
                        t < BellTime + GlassTime ? Vector3.Lerp(path[0], path[1], (t-BellTime)/GlassTime) :
                        Vector3.Lerp(path[1], path[2], (t-BellTime-GlassTime)/RearTime);
                    fish.model.SetPositionAndRotation(position, Quaternion.LookRotation(-nozzle.forward, nozzle.up));
                    fish.model.localScale = Vector3.one * fish.tubeScale;
                }
                else
                {
                    fish.model.localScale = Vector3.one * (fish.tubeScale*Mathf.Clamp01((1-progress)*14));
                    float along = progress < .22f ? Mathf.Lerp(2,Bend,progress/.22f) :
                        Mathf.Lerp(Bend,Rings-1,(progress-.22f)/.78f);
                    int n = Mathf.Min((int)along, Rings-2);
                    fish.model.position = Vector3.Lerp(path[n], path[n+1], along-n);
                    Vector3 dir = path[n+1]-path[n];
                    if (dir.sqrMagnitude > .000001f) fish.model.forward = dir;
                }
            }
        }

        private void BuildHose()
        {
            var tube = new GameObject("Vacuum inspection hose");
            tube.transform.SetParent(body,false);
            hose = tube.AddComponent<MeshRenderer>();
            hose.shadowCastingMode = ShadowCastingMode.Off;
            sleeve = new Material(Resources.Load<Shader>("TackleHose"));
            hose.sharedMaterial = sleeve;
            hoseMesh = new Mesh { name = "Flexible return line" };
            hoseMesh.MarkDynamic();
            tube.AddComponent<MeshFilter>().sharedMesh = hoseMesh;
            path = new Vector3[Rings];
            vertices = new Vector3[(Rings+CurrentRings)*(Sides+1)];
            normals = new Vector3[vertices.Length];
            coordinates = new Vector2[vertices.Length];
            var indices = new int[6*Sides*(Rings+CurrentRings-2)];
            int cursor = 0;
            for (int i = 0; i < Rings+CurrentRings-1; i++)
            {
                if (i == Rings-1) continue; // separate intake current and hose
                for (int j = 0; j < Sides; j++)
                {
                    int a = i*(Sides+1)+j, b = a+Sides+1;
                    indices[cursor++] = a;
                    indices[cursor++] = a+1;
                    indices[cursor++] = b;
                    indices[cursor++] = b;
                    indices[cursor++] = a+1;
                    indices[cursor++] = b+1;
                }
            }
            hoseMesh.vertices = vertices;
            hoseMesh.triangles = indices;
        }

        private void DrawHose()
        {
            Vector3 u = nozzle.right;
            float length = 0;
            var local = body.worldToLocalMatrix;
            for (int i = 0; i < Rings; i++)
            {
                if (i > 0) length += Vector3.Distance(path[i-1],path[i]);
                Vector3 axis = path[Mathf.Min(Rings-1,i+1)] - path[Mathf.Max(0,i-1)];
                if (axis.sqrMagnitude < .0000001f) axis = -nozzle.forward;
                axis.Normalize();
                // Parallel transport keeps the longitudinal highlights continuous through bends.
                u = Vector3.ProjectOnPlane(u,axis);
                if (u.sqrMagnitude < .0001f) u = Vector3.Cross(axis, Mathf.Abs(axis.y)<.9f ? Vector3.up : Vector3.right);
                u.Normalize();
                Vector3 v = Vector3.Cross(axis,u);
                for (int j = 0; j <= Sides; j++)
                {
                    int k = i*(Sides+1)+j;
                    float f = (float)j/Sides;
                    float a = f*(2*Mathf.PI);
                    Vector3 radial = u*Mathf.Cos(a)+v*Mathf.Sin(a);
                    vertices[k] = local.MultiplyPoint3x4(path[i]+radial*(i <= 1 ? .054f : .047f));
                    normals[k] = local.MultiplyVector(radial).normalized;
                    coordinates[k] = new Vector2(f,length);
                }
            }
            // A short, flared region outside the mouth carries the suction streaks.
            // Keep the geometry collapsed between catches, using the same draw call.
            float age = transit.Count > 0 ? Time.time-transit[transit.Count-1].start : 1;
            float flow = Mathf.Clamp01((DrawIn+.09f-age)*9);
            var mouth = nozzle.TransformPoint(0,.106f,Rim-.004f);
            for (int i = 0; i < CurrentRings; i++)
            {
                float t = i/(CurrentRings-1f);
                for (int j = 0; j <= Sides; j++)
                {
                    int k = (i+Rings)*(Sides+1)+j;
                    float f = j/(float)Sides;
                    float a = f*2*Mathf.PI;
                    Vector3 d = nozzle.right*Mathf.Cos(a)+nozzle.up*Mathf.Sin(a);
                    float r = (.064f+nozzleStyle*.004f+.32f*t*t)*flow;
                    vertices[k] = local.MultiplyPoint3x4(mouth + d*r + nozzle.forward*(.78f*t*flow));
                    normals[k] = local.MultiplyVector(d);
                    coordinates[k] = new Vector2(f,-1-t);
                }
            }
            hoseMesh.vertices = vertices;
            hoseMesh.normals = normals;
            hoseMesh.uv = coordinates;
            hoseMesh.RecalculateBounds();
        }

        private IEnumerator ScatterBait(ItemDefinition item, Vector3 target)
        {
            int tier = item.BaitModel;
            yield return new WaitForSeconds(.16f);
            if (!body || !isActiveAndEnabled) yield break;
            var prefab = TackleCatalog.Current.portions[tier].model;
            var origin = right.glove.TransformPoint(Palm(1));
            var food = new Transform[5];
            for (int i = 0; i < food.Length; i++)
            {
                food[i] = Instantiate(prefab, body, false).transform;
                if (!ThirdPerson) ShadeGear(food[i]);
                Destroy(food[i].gameObject, 4.1f);
            }
            for (float t = 0; t < 4; t += Time.deltaTime)
            {
                for (int i = 0; i < food.Length; i++)
                {
                    if (!food[i]) continue;
                    var drift = new Vector3(Mathf.Cos(i*2.4f), .15f*i-.42f, Mathf.Sin(i*2.4f));
                    float release = Mathf.Clamp01((t-.025f*i)*2.8f);
                    Vector3 spot = target + drift*(.15f+t*.09f) - Vector3.up*(t*.12f);
                    food[i].SetPositionAndRotation(Curve(origin, (origin+spot)*.5f+Vector3.up*.22f, spot,
                        1-(1-release)*(1-release)), Quaternion.Euler(i*71+t*48, i*92+t*32,t*14));
                    food[i].localScale = Vector3.one * ((1-.083f*i)*Mathf.Clamp01(4-t));
                }
                yield return null;
            }
            foreach (var piece in food) if (piece) Destroy(piece.gameObject);
        }
    }
}

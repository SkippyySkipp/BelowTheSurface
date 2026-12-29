using System.Collections.Generic;
using BelowTheSurface.Inventory;
using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Boats
{
    // One visual per active diver. Rescue authority and speed stay with the crew's boat.
    internal sealed class RescueLine
    {
        internal static readonly string[] Grades = { "Hemp", "Double braid", "Aramid", "Armored" };
        static readonly Color32[] Core = { new(146,78,36,255), new(15,77,85,255), new(215,57,15,255), new(14,33,47,255) };
        static readonly Color32[] Trace = { new(213,147,76,255), new(254,221,170,255), new(255,201,143,255), new(42,234,224,255) };
        static readonly Color32[] Edge = { new(111,60,30,255), new(36,148,145,255), new(47,25,19,255), new(221,146,50,255) };

        // The rope station is at the life ring. Pay out over the cap rail aft of it.
        internal static Vector3 Mount(BoatPrefab boat) =>
            boat.Bow(true) + boat.transform.TransformVector(boat.HasWorkDeck
                ? new Vector3(-.065f,-.097f,-.235f) : new Vector3(-.116f,.144f,-.235f));
        internal static Vector3 Lead(BoatPrefab boat) =>
            Mount(boat) + boat.transform.TransformVector(.06f,.054f + .009f * Grade(boat),0);
        internal static int Grade(BoatPrefab boat) => Mathf.Clamp(boat.Level(3), 0, Grades.Length - 1);

        const int Sides = 12, Stride = Sides + 1, Rings = 192;
        readonly List<Vector3> path = new(Rings);
        readonly List<Vector3> vertices = new(Rings * Stride);
        readonly List<Vector3> normals = new(Rings * Stride);
        readonly List<Vector2> uv = new(Rings * Stride);
        readonly int[] triangles = new int[(Rings-1)*Sides*6];
        readonly Vector2[] circle = new Vector2[Stride];
        readonly Mesh mesh;
        readonly MeshRenderer line;
        internal Transform LineTransform => line.transform;
        readonly Material braid;
        Transform snap;
        int grade = -1;
        float radius, tension, recall;
        bool tethered, fromLock;
        BoatPrefab reel;
        readonly List<Vector3> curve = new(Rings);
        readonly List<Vector3> released = new(Rings);

        internal RescueLine(Transform body)
        {
            line = new GameObject("Rescue line").AddComponent<MeshRenderer>();
            line.transform.SetParent(body, false);
            line.shadowCastingMode = ShadowCastingMode.Off;
            braid = new Material(Resources.Load<Shader>("RescueBraid"));
            line.sharedMaterial = braid;
            mesh = new Mesh { name = "Braided lifeline" };
            mesh.MarkDynamic();
            line.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            for (int j = 0; j <= Sides; j++)
            {
                float a = j * (2 * Mathf.PI / Sides);
                circle[j] = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            }
            int k = 0;
            for (int i = 0; i < Rings-1; i++)
                for (int j = 0; j < Sides; j++)
                {
                    int a = i * Stride + j, b = a + Stride;
                    triangles[k++] = a; triangles[k++] = a+1; triangles[k++] = b;
                    triangles[k++] = b; triangles[k++] = a+1; triangles[k++] = b+1;
                }
        }

        void Begin(BoatPrefab boat, bool clipped)
        {
            path.Clear();
            int next = Grade(boat);
            if (grade != next)
            {
                grade = next;
                radius = .010f + .0016f * grade;
                braid.SetColor("_Core", Core[grade]);
                braid.SetColor("_Trace", Trace[grade]);
                braid.SetColor("_Edge", Edge[grade]);
                braid.SetFloat("_Grade", grade);
                if (snap) Object.Destroy(snap.gameObject);
                snap = null;
            }
            if (clipped && !snap)
                snap = Object.Instantiate(TackleCatalog.Current.snaps[grade].model, line.transform, false).transform;
            if (snap && snap.gameObject.activeSelf != clipped) snap.gameObject.SetActive(clipped);
        }

        // Uses the rescue braid renderer, with its own mesh, endpoints and material.
        internal void BetweenDivers(Vector3 start,Vector3 end,bool air,float extension,float phase)
        {
            if((start-end).sqrMagnitude<.0025f){Hide();return;}
            if(grade<0)
            {
                grade=air?2:3;
                radius=air?.0125f:.0095f;
                braid.SetColor("_Core",Core[grade]);
                braid.SetColor("_Trace",Trace[grade]);
                braid.SetColor("_Edge",Edge[grade]);
                braid.SetFloat("_Grade",grade);
            }
            path.Clear();
            float bow=Mathf.Min((end-start).magnitude*.37f,air?.31f:.71f)*(1-.93f*extension);
            Vector3 side=Vector3.Cross((end-start).normalized,Vector3.up);
            for(int i=0;i<=32;i++)
            {
                float t=i/32f;
                float weight=4*t*(1-t);
                Add(Vector3.Lerp(start,end,t)+weight*bow*(Vector3.down+.11f*Mathf.Sin(phase+t*4.3f)*side));
            }
            Draw(Vector3.up);
        }

        internal void Moor(BoatPrefab boat,Vector3 post,Vector3 cleat)
        {
            Begin(boat,false);
            radius=.036f;
            for(int i=0;i<=16;i++)
            {
                float t=i/16f;
                Add(Vector3.Lerp(post,cleat,t)-Vector3.up*(.58f*t*(1-t)));
            }
            Draw(Vector3.up);
        }

        public void Hide()
        {
            if (line) line.enabled = false;
            if (snap && snap.gameObject.activeSelf) snap.gameObject.SetActive(false);
            tension = 0;
            tethered=false;
            recall=0;
        }

        public void Dispose()
        {
            if (line) Object.Destroy(line.gameObject);
            Object.Destroy(mesh);
            Object.Destroy(braid);
        }

        public void Tether(BoatPrefab boat, Vector3 belt, Quaternion posture, bool swimming, bool pulling, bool cabin = false)
        {
            reel=boat;
            fromLock=cabin;
            tethered=true;
            recall=0;
            Begin(boat, true);
            tension = Mathf.MoveTowards(tension, pulling ? 1 : 0, Time.deltaTime * 3.8f);
            Vector3 lead = cabin ? boat.Bell.Socket(boat,true) : Lead(boat);
            Vector3 outboard = boat.transform.right;
            Vector3 delta = lead - belt;
            float distance = delta.magnitude;
            Vector3 side = posture * new Vector3(.72f,0,-.694f);
            // Swing the swivel under load, keeping the ferrule clear of the suit and mask.
            Vector3 aim = Vector3.ClampMagnitude(delta, 1);
            Vector3 axis = (side * 1.18f + aim * (.66f + .34f*tension) +
                            Vector3.down * (swimming ? .07f : .34f)).normalized;
            snap.SetPositionAndRotation(belt, Quaternion.LookRotation(
                Vector3.ProjectOnPlane(Vector3.Cross(side, posture * Vector3.up),axis), axis) * Quaternion.Euler(0,36,0));
            Vector3 socket = snap.TransformPoint(0,.164f,0);
            Add(socket);

            // Slack drifts with the current. Ease it out during hand-over-hand or emergency retrieval.
            float slack = Mathf.Min(distance * .24f, swimming ? 1.2f : .34f) * (1 - .92f*tension);
            Vector3 bow = Vector3.down * slack;
            if (swimming)
                bow += new Vector3(.36f*Mathf.Sin(Time.time*.82f),0,.28f*Mathf.Cos(Time.time*.61f))*slack;
            Vector3 rail = cabin ? boat.Bell.Point(boat,new(3.92f,-.39f,5.06f)) :
                swimming ? lead + outboard*.28f - boat.transform.up*.14f : lead;
            Vector3 span = rail - socket;
            Vector3 a = socket + axis * Mathf.Min(.24f, distance*.32f);
            Vector3 b = rail - span*.24f + bow;
            if (swimming) b += outboard * Mathf.Min(distance*.22f,.42f);
            // Fixed work even on very deep dives. Cluster rings near each end.
            int steps = Mathf.Clamp(Mathf.CeilToInt(distance*4), 16, 52);
            for (int i=1; i<=steps; i++)
            {
                float t = Mathf.SmoothStep(0,1,i/(float)steps), u = 1-t;
                Add(u*u*u*socket + 3*u*u*t*a + 3*u*t*t*b + t*t*t*rail);
            }
            if (cabin)
                Bend(boat.Bell.Point(boat,new(2.72f,-.39f,4.92f)),lead,8);
            else if (swimming)
                Bend(rail + boat.transform.up*.18f, lead, 8);
            RouteLine();
            Draw(posture * Vector3.forward);
        }

        // Reuse the last visible path on every peer. Trim by arc length so
        // the snap follows the bends back instead of flying through the lock.
        internal void Retract()
        {
            if (!tethered || !reel || !snap || path.Count<2) { Hide(); return; }
            Vector3 lead=fromLock ? reel.Bell.Socket(reel,true) : Lead(reel);
            if (recall==0) { released.Clear(); released.AddRange(path); }
            float length=0;
            for(int i=1;i<released.Count;i++) length+=Vector3.Distance(released[i-1],released[i]);
            recall+=Time.deltaTime/Mathf.Clamp(length/27,.38f,2.4f);
            if (recall>=1) { Hide(); return; }
            float trim=Mathf.SmoothStep(0,1,recall)*length;
            path.Clear();
            Vector3 shift=lead-released[released.Count-1];
            for(int i=1;i<released.Count;i++)
            {
                Vector3 start=released[i-1],end=released[i];
                float span=Vector3.Distance(start,end);
                if(trim>=span) { trim-=span; continue; }
                if(path.Count==0) Add(Vector3.MoveTowards(start,end,trim)+shift);
                Add(end+shift);
            }
            if(path.Count<2) { Hide(); return; }
            RouteLine();
            if (path.Count<2) { Hide(); return; }
            snap.SetPositionAndRotation(path[0],Quaternion.FromToRotation(Vector3.up,(path[1]-path[0]).normalized));
            Draw(Vector3.forward);
        }

        void RouteLine()
        {
            var ocean=Ocean.OceanRenderer.Active;
            if (!ocean) return;
            Bypass(ocean.Vessel);
            Bypass(ocean.OtherVessel);
            Bypass(ocean.ThirdVessel);
            Bypass(ocean.FourthVessel);
            Bypass(ocean.FifthVessel);
            Bypass(ocean.SixthVessel);
        }

        // Subdivide only the part of a span crossing the bell. A fixed
        // sampling rate alone misses deep dives with long near-vertical spans.
        void Bypass(BoatPrefab boat)
        {
            if (!boat || !boat.HasBell || path.Count<2) return;
            var bell=boat.Bell;
            var center=bell.Point(boat,Vector3.zero);
            var right=(bell.Point(boat,Vector3.right)-center).normalized;
            var forward=Vector3.Cross(right,Vector3.up);
            var gate=bell.Point(boat,Vector3.forward*8.26f);
            // Projecting just the rings misses a diameter crossing. Interpolate
            // around the rim between far-apart projections, including the two
            // outside corners when switching sides of the protruding airlock.
            void AlongRim(Vector3 end,int reserve)
            {
                if (path.Count==0) { Add(end); return; }
                Vector3 start=path[path.Count-1];
                float length=(start-end).magnitude;
                if (length>.58f && path.Count+reserve+1<Rings)
                {
                    float x0=Vector3.Dot(start-center,right), x1=Vector3.Dot(end-center,right);
                    float z0=Vector3.Dot(start-center,forward),z1=Vector3.Dot(end-center,forward);
                    float a=Mathf.Atan2(x0,z0), b=Mathf.Atan2(x1,z1);
                    float turn=Mathf.DeltaAngle(a*Mathf.Rad2Deg,b*Mathf.Rad2Deg)*Mathf.Deg2Rad;
                    float r0=Mathf.Sqrt(x0*x0+z0*z0), r1=Mathf.Sqrt(x1*x1+z1*z1);
                    int n=Mathf.Min(Mathf.CeilToInt(Mathf.Max(length/.44f,Mathf.Abs(turn)*6)),Rings-path.Count-reserve);
                    bool across=x0*x1<=0 && Mathf.Abs(a-b)<Mathf.PI && Mathf.Abs(x1-x0)>1 &&
                        Mathf.Min(Mathf.Abs(start.y-center.y),Mathf.Abs(end.y-center.y))<2.38f;
                    for(int j=1;j<n;j++)
                    {
                        float t=j/(float)n;
                        float theta=a+turn*t;
                        var normal=right*Mathf.Sin(theta)+forward*Mathf.Cos(theta);
                        var v=center+normal*Mathf.Lerp(r0,r1,t);
                        v.y=Mathf.Lerp(start.y,end.y,t);
                        DivingBell.KeepClear(boat,ref v,.14f);
                        if (across && Mathf.Abs(theta)<.61f)
                        {
                            float ahead=Vector3.Dot(gate-v,forward);
                            v+=forward*Mathf.Max(0,ahead);
                        }
                        Add(v);
                    }
                }
                Add(end);
            }
            curve.Clear();
            curve.AddRange(path);
            path.Clear();
            for(int i=1;i<curve.Count;i++)
            {
                var a=curve[i-1];
                var d=curve[i]-a;
                float length=d.magnitude;
                if (length<.0001f) continue;
                var axis=d/length;
                float mid=Mathf.Clamp(Vector3.Dot(center-a,axis),0,length);
                if ((a+axis*mid-center).sqrMagnitude>13*13) { Add(a); continue; }
                float lo=Mathf.Max(0,mid-13),hi=Mathf.Min(length,mid+13);
                if (lo>0 && path.Count+curve.Count-i+1<Rings) Add(a);
                int steps=Mathf.Clamp(Mathf.CeilToInt((hi-lo)/.48f),1,Mathf.Max(1,Rings-path.Count-(curve.Count-i)));
                for(int j=0;j<steps;j++)
                {
                    var point=a+axis*Mathf.Lerp(lo,hi,j/(float)steps);
                    // Keep the ferrule on the outside of its own socket.
                    if (fromLock && boat==reel && (point-curve[curve.Count-1]).sqrMagnitude<.12f) continue;
                    var projected=point;
                    DivingBell.KeepClear(boat,ref projected,.12f);
                    if (projected!=point && i==1 && j==0 && lo==0 && bell.Ready)
                    {
                        // Retain the last short length between the fairlead and the
                        // harness while the diver is swimming into the open flap.
                        var local=bell.Local(boat,point-Vector3.up*.8f);
                        if(local.z>7.29f && Mathf.Abs(local.x)<1.4f) Add(point);
                    }
                    if (projected!=point || (path.Count>0 && (point-path[path.Count-1]).sqrMagnitude>.36f &&
                        (point-center).sqrMagnitude<12*12))
                        AlongRim(projected,curve.Count-i+steps-j-1);
                    else Add(point);
                }
            }
            Add(curve[curve.Count-1]);
        }

        // This short feed is fixed in hull space and rebuilt only on a crew upgrade.
        public void Windlass(BoatPrefab boat, Renderer winch)
        {
            Begin(boat, false);
            Transform hull = boat.transform;
            Vector3 start = Mount(boat) + hull.TransformVector(-.058f,.046f,0);
            Vector3 drum = winch.bounds.center + hull.TransformVector(-.054f,.067f,0);
            Add(start);
            // Unwind from the coil and arrive tangent to the drum. A single
            // cubic keeps the feed above the bolster without an unsupported kink.
            Vector3 a=start+hull.TransformVector(-.063f,boat.HasWorkDeck?-.012f:0,.076f);
            Vector3 b=drum+hull.TransformVector(0,.014f,-.105f);
            for(int i=1;i<=14;i++)
            {
                float t=i/14f;
                var middle=Vector3.Lerp(a,b,t);
                var fromCoil=Vector3.Lerp(Vector3.Lerp(start,a,t),middle,t);
                var toReel=Vector3.Lerp(middle,Vector3.Lerp(b,drum,t),t);
                Add(Vector3.Lerp(fromCoil,toReel,t));
            }
            Draw(hull.up);
        }

        public void Haul(BoatPrefab boat, Vector3 lead, Vector3 start, Vector3 end, Quaternion pose)
        {
            Begin(boat, false);
            Add(lead);
            Add(start);
            Add(end);
            Bend(end + pose * new Vector3(.07f,.03f,-.10f), end + pose * new Vector3(.10f,-.11f,-.11f), 8);
            Add(end + pose * new Vector3(.13f,-.59f,-.08f));
            Draw(pose * Vector3.right);
        }

        void Bend(Vector3 control, Vector3 end, int steps)
        {
            Vector3 start = path[path.Count-1];
            for (int i=1; i<=steps; i++)
            {
                float t=i/(float)steps;
                Add(Vector3.Lerp(Vector3.Lerp(start,control,t), Vector3.Lerp(control,end,t), t));
            }
        }

        void Add(Vector3 point)
        {
            if (path.Count == 0 || (point-path[path.Count-1]).sqrMagnitude > .000001f)
                path.Add(point);
        }

        void Draw(Vector3 normal)
        {
            var sea=Ocean.OceanRenderer.Active;
            if(sea && sea.HasSnowSurface)
            {
                // Find where the suspended line enters the water, including
                // during recall when its inboard end tracks the moving reel.
                float level=sea.Settings.waterLevel;
                for(int j=1; j<path.Count; ++j)
                {
                    var a=path[j-1]; var b=path[j];
                    if((a.y-level)*(b.y-level)>0)continue;
                    var p=Vector3.Lerp(a,b,Mathf.InverseLerp(a.y,b.y,level));
                    float wave=Ocean.WaterHeightSampler.Sample(p).height;
                    sea.TouchSnow(this,Vector3.Lerp(a,b,Mathf.InverseLerp(a.y,b.y,wave)),.2f,.19f);
                    break;
                }
            }
            vertices.Clear();
            normals.Clear();
            uv.Clear();
            Matrix4x4 local = line.transform.worldToLocalMatrix;
            float metres = 0;
            for (int i=0; i<path.Count; i++)
            {
                Vector3 incoming = i==0 ? Vector3.zero : path[i]-path[i-1];
                Vector3 outgoing = i==path.Count-1 ? Vector3.zero : path[i+1]-path[i];
                metres += incoming.magnitude;
                Vector3 tangent = incoming.normalized + outgoing.normalized;
                if (tangent.sqrMagnitude < .0001f) tangent = outgoing;
                tangent.Normalize();
                // Transport the cross section around bends without a flip at vertical.
                normal = Vector3.ProjectOnPlane(normal,tangent);
                if (normal.sqrMagnitude < .0001f)
                    normal = Vector3.Cross(tangent, Mathf.Abs(tangent.y) < .95f ? Vector3.up : Vector3.right);
                normal.Normalize();
                Vector3 cross = Vector3.Cross(tangent,normal);
                for (int j=0; j<=Sides; j++)
                {
                    Vector3 n = normal*circle[j].x + cross*circle[j].y;
                    vertices.Add(local.MultiplyPoint3x4(path[i]+n*radius));
                    normals.Add(local.MultiplyVector(n));
                    uv.Add(new Vector2(j/(float)Sides, metres/(radius*8)));
                }
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0, (path.Count-1)*Sides*6, 0);
            line.enabled = true;
        }
    }
}

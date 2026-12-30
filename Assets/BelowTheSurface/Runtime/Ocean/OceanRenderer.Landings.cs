using System.Collections.Generic;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    public sealed partial class OceanRenderer
    {
        // A headless host and a client with no view of the island still need
        // solid ground for a travelling diver. Share static pairs amongst all
        // nearby players, with a grace period when leaving the shallows.
        sealed class Landing
        {
            internal GameObject root;
            internal float seen;
            internal MountainFoot mountain;
        }
        // A vertical, outward-facing skirt around the actual foot of the ridge.
        // It is a physics surface only. Normal capsule sweeps can slide along it,
        // including during a jump, without a per-frame velocity or camera correction.
        sealed class MountainFoot
        {
            const int Sides = 160;
            const float Slice = 2 * Mathf.PI / Sides;
            readonly float[] limit = new float[Sides];
            internal readonly Mesh wall;

            internal MountainFoot(in PassageAtlas.Isle isle, Mesh summit)
            {
                var reach = new float[Sides];
                var scale = isle.SummitScale;
                using (UnityEngine.Pool.ListPool<Vector3>.Get(out var points))
                {
                    summit.GetVertices(points);
                    foreach (var p in points)
                    {
                        // Ignore the buried mesh and the flat margin under the sand.
                        if (p.y * scale.y < 1.25f) continue;
                        float x = p.x * scale.x / isle.a, z = p.z * scale.z / isle.b;
                        int i = (Mathf.RoundToInt(Mathf.Atan2(z, x) / Slice) + Sides) % Sides;
                        reach[i] = Mathf.Max(reach[i], Mathf.Sqrt(x*x + z*z));
                    }
                }

                var verts = new Vector3[Sides * 2];
                var tris = new int[Sides * 6];
                float top = summit.bounds.max.y * scale.y + 5f;
                for (int i = 0; i < Sides; ++i)
                {
                    float angle = i * Slice;
                    // Cover gaps between samples, leaving a continuous strip of beach.
                    float r = Mathf.Max(reach[i], Mathf.Max(reach[(i+1)%Sides], reach[(i+Sides-1)%Sides]));
                    limit[i] = Mathf.Min(r + .65f / isle.b, isle.Radius(angle) - 1.6f / isle.b);
                    var foot = new Vector3(isle.a * Mathf.Cos(angle), 0, isle.b * Mathf.Sin(angle)) * limit[i];
                    int u = i * 2, v = (u + 2) % verts.Length, t = i * 6;
                    verts[u] = foot + Vector3.down * 6;
                    verts[u+1] = foot + Vector3.up * top;
                    tris[t] = u; tris[t+1] = u+1; tris[t+2] = v;
                    tris[t+3] = v; tris[t+4] = u+1; tris[t+5] = v+1;
                }
                wall = new Mesh { name = "Mountain foot " + isle.id, vertices = verts, triangles = tris };
            }

            // An old save or a rejoin can start behind a new wall. Recover only
            // points well inside it, at the same bearing in the shallow surf.
            internal Vector3 Recover(in PassageAtlas.Isle isle, Vector3 feet, float water)
            {
                if (feet.y < water - 3) return feet;
                var local = Quaternion.Inverse(isle.Rotation) * (feet - isle.centre);
                float x = local.x / isle.a, z = local.z / isle.b;
                float angle = Mathf.Atan2(z, x);
                float sample = angle / Slice;
                int lower = Mathf.FloorToInt(sample);
                int i = (lower + Sides) % Sides;
                float radius = Mathf.Lerp(limit[i], limit[(i+1)%Sides], sample - lower) - .75f / isle.b;
                if (x*x + z*z >= radius*radius) return feet;
                var ray = new Vector3(isle.a * Mathf.Cos(angle), 0, isle.b * Mathf.Sin(angle));
                return isle.centre + isle.Rotation * ray * (isle.Radius(angle) + 2f/isle.b) + Vector3.up * water;
            }
        }

        readonly Dictionary<Vector3,Landing> landings=new();
        readonly List<Vector3> expiredLand=new();
        float checkLand;

        // The shore material and wild plants use the same registered plots
        // even during a lodge upgrade, independently of the active camera.
        internal float BeachGap(Vector3 point)
        {
            float gap=float.PositiveInfinity;
            for(int i=0;i<lodgeCount;i++)
            {
                ref readonly var lodge=ref lodges[i];
                var offset=point-lodge.origin;
                if(Mathf.Abs(offset.x)>65 || Mathf.Abs(offset.z)>65)continue;
                var p=lodge.toLocal*offset;
                gap=Mathf.Min(gap,Tidebank.DistanceToShore(p.x,p.z));
            }
            return gap;
        }

        internal Vector3 TouchLand(Vector3 feet)
        {
            if(!HasFloor || feet.y<Settings.waterLevel-24)return feet;
            var group=PassageAtlas.Candidates(feet.x,feet.z);
            if(group!=null)for(int k=0;k<group.Count;k++)
            {
                ref readonly var isle=ref PassageAtlas.Islands[group[k]];
                if(isle.Distance(feet.x,feet.z)>35)continue;
                if(!Refresh(isle.centre))Seat(isle.centre,isle.Rotation,isle.id,isle.Summit,isle.SummitScale);
                if(isle.Ridge)feet=landings[isle.centre].mountain.Recover(isle,feet,Settings.waterLevel);
            }
            var bank=OffshoreBank.At(FloorSeed,feet);
            if(bank.Exposed && bank.BeachDistance(feet)<35 && !Refresh(bank.centre))
                Seat(bank.centre,Quaternion.Euler(0,bank.turn,0),PassageAtlas.BankOffset+bank.shape,
                    "Skerry"+bank.shape,Vector3.one);
            return feet;
        }
        bool Refresh(Vector3 centre)
        {
            if(!landings.TryGetValue(centre,out var shore))return false;
            shore.seen=Time.unscaledTime;
            return true;
        }
        void Seat(Vector3 centre,Quaternion spin,int index,string name,Vector3 size)
        {
            var terrain=new GameObject("Landing "+index);
            terrain.SetActive(false);
            terrain.transform.SetPositionAndRotation(centre+Vector3.up*Settings.waterLevel,spin);
            terrain.AddComponent<MeshCollider>().sharedMesh=CoastMesh.Load("Cay"+index.ToString("00"));
            var rock=new GameObject(name);
            rock.transform.SetParent(terrain.transform,false);
            rock.transform.localScale=size;
            var summit=CoastMesh.Load(name);
            rock.AddComponent<MeshCollider>().sharedMesh=summit;
            var landing=new Landing {root=terrain,seen=Time.unscaledTime};
            if(index<PassageAtlas.Islands.Length && PassageAtlas.Islands[index].Ridge)
            {
                landing.mountain=new MountainFoot(PassageAtlas.Islands[index],summit);
                terrain.AddComponent<MeshCollider>().sharedMesh=landing.mountain.wall;
            }
            terrain.SetActive(true);
            landings.Add(centre,landing);
        }
        void TrimLand(bool all)
        {
            if(!all && Time.unscaledTime<checkLand)return;
            checkLand=Time.unscaledTime+1;
            foreach(var item in landings)
            {
                if(!all && Time.unscaledTime-item.Value.seen<4)continue;
                if(item.Value.root)
                {
                    item.Value.root.SetActive(false);
                    Destroy(item.Value.root);
                }
                if(item.Value.mountain!=null)Destroy(item.Value.mountain.wall);
                expiredLand.Add(item.Key);
            }
            foreach(var key in expiredLand)landings.Remove(key);
            expiredLand.Clear();
        }
    }
}

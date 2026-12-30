using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    // The seed defines actual stone all the way down the shelf. Only sections
    // within the current visibility volume need meshes, even over a 1 km drop.
    internal sealed partial class DeepWater : System.IDisposable
    {
        const float Crown=1.9f, MinimumDepth=10f;
        const int Cell=34, Layer=14, Drift=16, Forms=20;
        const float Reach=6.05f;
        internal struct Stack
        {
            internal Vector3 root;
            internal int layers, style;
            // The crown crystals and basalt pipes project above the top ring.
            internal float Top=>root.y+layers*Layer+Crown;
        }

        static uint Hash(int seed,int x,int z,int layer)
        {
            uint h=unchecked((uint)(seed^x*73856093^z*19349663^layer*83492791));
            h=unchecked((h^(h>>16))*0x7feb352d);
            h=unchecked((h^(h>>15))*0x846ca68b);
            return h^(h>>16);
        }
        static float Unit(uint h,int bit)=>((h>>bit)&255)/255f;

        internal static bool Tower(OceanRenderer ocean,int x,int z,out Stack s)
        {
            s=default;
            if (!ocean || !ocean.HasFloor) return false;
            return ocean.Discoveries.Tower(ocean,x,z,out s);
        }

        internal static Stack PlaceTower(OceanRenderer ocean,int x,int z)
        {
            uint h=Hash(ocean.FloorSeed,x,z,217);
            if (Unit(h,0)>=ocean.Settings.spireCoverage) return default;
            Vector3 p=new((x+.5f)*Cell+(Unit(h,8)-.5f)*7,0,(z+.5f)*Cell+(Unit(h,16)-.5f)*9);
            if (Soundings.Near(p.x,p.z,25)>0 || Seafloor.Reserved(ocean,p.x,p.z,0,Reach+1)) return default;
            float sea=ocean.Settings.waterLevel;
            p.y=Seafloor.Height(p)-2.2f;
            if (p.y>sea-74 || LegendGrounds.BlocksPatrol(ocean,p,Reach)) return default;
            // Bury the skirts on sloping terrain. Never put a shaft through
            // another shelf or across a major discovery.
            for (int i=0;i<4;i++)
            {
                var edge=p+(i==0?Vector3.forward:i==1?Vector3.right:i==2?Vector3.back:Vector3.left)*4.6f;
                float floor=Seafloor.Height(edge);
                if (Abs(floor-p.y)>10 || Seafloor.Reserved(ocean,edge.x,edge.z,0,1.3f)) return default;
                p.y=Min(p.y,floor-1);
            }
            uint shape=Hash(ocean.FloorSeed,x,z,37);
            // Bury the spare length below the bed so the rock and kelp keep their scale.
            if (sea-p.y>=90 && (shape>>16)<ocean.Settings.sunlitSpireChance*65536f)
            {
                float summit=sea-Lerp(MinimumDepth,18f,Unit(shape,8))-Crown;
                int count=CeilToInt((summit-p.y)/Layer);
                p.y=summit-count*Layer;
                return new Stack{root=p,style=(int)(shape%10),layers=count};
            }
            float height=(sea-p.y-28)*Lerp(.56f,.99f,Unit(h,24));
            return new Stack{root=p,style=(int)(shape%10),layers=Max(2,FloorToInt(height/Layer))};
        }

        // Query only at command time. A solid stack must never disappear
        // because the camera changed or the pressure grade increased.
        internal static float Limit(OceanRenderer sea,Vector3 hull,Vector3 lockEnd,float width,float limit)
        {
            if (!sea || !sea.HasFloor) return limit;
            if(sea.NearbyReef(hull) is LegendGrounds region)
            {
                foreach(var r in region.reefs)
                {
                    if(r.drift)continue;
                    var ab=new Vector2(lockEnd.x-hull.x,lockEnd.z-hull.z);
                    var ac=new Vector2(r.crown.x-hull.x,r.crown.z-hull.z);
                    float t=Clamp01(Vector2.Dot(ac,ab)/Max(.001f,ab.sqrMagnitude));
                    if((ac-ab*t).magnitude<r.radius+6*width)
                        limit=Min(limit,sea.Settings.waterLevel-r.crown.y-6);
                }
            }
            int a=FloorToInt(hull.x/Cell), b=FloorToInt(hull.z/Cell);
            for(int z=b-1;z<=b+1;z++) for(int x=a-1;x<=a+1;x++)
            {
                if(!Tower(sea,x,z,out var s)) continue;
                Vector2 p=new(s.root.x,s.root.z);
                var h=new Vector2(hull.x,hull.z);
                var d=new Vector2(lockEnd.x,lockEnd.z)-h;
                var near=h+d*Clamp01(Vector2.Dot(p-h,d)/Max(.01f,d.sqrMagnitude));
                if ((p-h).magnitude<Reach+5.6f*width || (near-p).magnitude<Reach+2.2f*width)
                    limit=Min(limit,sea.Settings.waterLevel-s.Top-6);
            }
            return limit;
        }

        // The static rock core is shared with movement, anchors, migratory
        // routes and pickups. Fronds and small ledges don't need colliders.
        const float Core=3.92f;
        static bool Column(Vector3 p,float margin,out Stack s)
        {
            s=default;
            int x=FloorToInt(p.x/Cell),z=FloorToInt(p.z/Cell);
            float radius=Core+margin;
            if (Abs(p.x-(x+.5f)*Cell)>3.5f+radius || Abs(p.z-(z+.5f)*Cell)>4.5f+radius ||
                !Tower(OceanRenderer.Active,x,z,out s)) return false;
            float dx=p.x-s.root.x,dz=p.z-s.root.z;
            return dx*dx+dz*dz<radius*radius;
        }

        internal static float Surface(Vector3 p)
        {
            var sea=OceanRenderer.Active;
            if(sea && sea.ReefAt(p,0,out var r))return r.crown.y;
            return Column(p,0,out var s)?s.Top:Seafloor.Height(p);
        }

        internal static Vector3 ClearStone(Vector3 p,float radius)
        {
            var sea=OceanRenderer.Active;
            if(!sea || !sea.HasFloor || p.y-radius>sea.Settings.waterLevel-MinimumDepth || !Column(p,radius,out var s) ||
                p.y>=s.Top+radius) return p;
            var outwards=p-s.root;
            outwards.y=0;
            float r=outwards.magnitude;
            if(s.Top+radius-p.y<Core+radius-r) p.y=s.Top+radius;
            else p+=(r>.0001f ? outwards/r : Vector3.right)*(Core+radius-r);
            return p;
        }

        internal static Vector3 FreeWater(Vector3 p,float radius)
        {
            var sea=OceanRenderer.Active;
            p=ClearStone(p,radius);
            if(sea && sea.ReefAt(p,radius,out var r))p=r.Push(p,radius);
            return Boats.DivingBell.Outside(p,radius);
        }

        internal static Vector3 Slide(Vector3 feet,Vector3 step)
        {
            var sea=OceanRenderer.Active;
            if (!sea || !sea.HasFloor) return step;
            if(sea.ReefAt(feet+step,.22f,out var r) && feet.y+step.y<r.crown.y+.14f)
            {
                if(feet.y>=r.crown.y+.13f)step.y=Max(step.y,r.crown.y+.14f-feet.y);
                else
                {
                    var delta=feet-r.crown;
                    delta.y=0;
                    var n=delta.normalized;
                    step-=n*Min(0,Vector3.Dot(n,step));
                }
            }
            if(feet.y+step.y>sea.Settings.waterLevel-MinimumDepth+.15f)return step;
            Vector3 end=feet+step;
            if(!Column(end,.22f,out var s) || end.y>s.Top+.14f) return step;
            Vector3 outward=end-s.root;
            outward.y=0;
            if(feet.y>=s.Top+.13f) step.y=Max(step.y,s.Top+.14f-feet.y);
            else
            {
                var normal=outward.normalized;
                step-=normal*Min(0,Vector3.Dot(step,normal));
            }
            return step;
        }

        readonly Mesh[] shapes=new Mesh[Forms+1];
        readonly List<Matrix4x4>[] groups=new List<Matrix4x4>[Forms+1];
        readonly List<Stack> towers=new(48);
        readonly Material paint;
        Vector2Int previous=new(int.MinValue,int.MinValue);
        int lastSeed;
        float lastCoverage,lastSea,lastSunlit;

        internal DeepWater()
        {
            paint=new Material(Resources.Load<Material>("Seafloor/Passage")) {enableInstancing=SystemInfo.supportsInstancing};
            var maker=new FormsKit();
            for(int i=0;i<shapes.Length;i++)
            {
                shapes[i]=maker.Make(i);
                groups[i]=new List<Matrix4x4>(96);
            }
        }

        internal void Draw(Camera camera,OceanRenderer ocean,Plane[] planes,int quality)
        {
            var eye=camera.transform.position;
            float sea=ocean.Settings.waterLevel;
            int seed=ocean.FloorSeed;
            var cell=new Vector2Int(FloorToInt(eye.x/Cell),FloorToInt(eye.z/Cell));
            if(cell!=previous || seed!=lastSeed || sea!=lastSea || lastSunlit!=ocean.Settings.sunlitSpireChance || lastCoverage!=ocean.Settings.spireCoverage)
            {
                previous=cell;
                lastSeed=seed;
                lastSea=sea;
                lastSunlit=ocean.Settings.sunlitSpireChance;
                lastCoverage=ocean.Settings.spireCoverage;
                towers.Clear();
                for(int z=cell.y-3;z<=cell.y+3;z++) for(int x=cell.x-3;x<=cell.x+3;x++)
                    if(Tower(ocean,x,z,out var s)) towers.Add(s);
            }
            foreach(var batch in groups) batch.Clear();
            float range=quality==0?30:quality==1?47:68;
            // Stop well behind the last visible emissive tips; in the abyss
            // high quality used to submit cells completely lost in the haze.
            if (RenderSettings.fog && RenderSettings.fogMode==FogMode.ExponentialSquared)
                range=Min(range,Max(24,6.6f/Max(.001f,RenderSettings.fogDensity)));
            void Submit(int type,Vector3 at,Quaternion turn,Vector3 dimensions,Vector3 scale)
            {
                var box=new Bounds(at,dimensions);
                if(box.SqrDistance(eye)<range*range && GeometryUtility.TestPlanesAABB(planes,box))
                    groups[type].Add(Matrix4x4.TRS(at,turn,scale));
            }
            foreach(var s in towers)
            {
                int first=Max(0,FloorToInt((eye.y-range-s.root.y)/Layer));
                int last=Min(s.layers-1,FloorToInt((eye.y+range-s.root.y)/Layer));
                for(int k=first;k<=last;k++)
                {
                    int form=(s.style+k*3)%10;
                    Submit(form,s.root+Vector3.up*((k+.5f)*Layer),Quaternion.Euler(0,60*((s.style+k)%6),0),
                        new Vector3(13,Layer+11,13),Vector3.one);
                }
                Submit(Forms,s.root+Vector3.up*s.layers*Layer,Quaternion.identity,new Vector3(12,4,12),Vector3.one);
            }
            int radius=CeilToInt((range+8)/Drift);
            int ox=FloorToInt(eye.x/Drift),oz=FloorToInt(eye.z/Drift);
            int low=Max(1,FloorToInt((sea-eye.y-range-6)/Drift));
            int high=FloorToInt((sea-eye.y+range+6)/Drift);
            for(int y=low;y<=high;y++)
            for(int z=oz-radius;z<=oz+radius;z++)
            for(int x=ox-radius;x<=ox+radius;x++)
            {
                uint h=Hash(seed,x,z,y+1187);
                if (Unit(h,0)>=ocean.Settings.driftCoverage) continue;
                float depth=(y+.22f+.56f*Unit(h,24))*Drift;
                var p=new Vector3((x+.16f+.68f*Unit(h,8))*Drift,sea-depth,(z+.16f+.68f*Unit(h,16))*Drift);
                if(depth<48 || (eye-p).sqrMagnitude>(range+8)*(range+8) ||
                    !GeometryUtility.TestPlanesAABB(planes,new Bounds(p,new Vector3(11,16,11))) ||
                    Seafloor.Height(p)>p.y-8) continue;
                uint a=Hash(seed,x,z,y+2171);
                int style=10+(int)(a%10);
                float size=.72f+Unit(a,16)*.64f;
                // Do not let free-floating colonies sprout through a stone shaft.
                if (Tower(ocean,FloorToInt(p.x/Cell),FloorToInt(p.z/Cell),out var stone) && p.y<stone.Top+5 &&
                    (new Vector2(stone.root.x-p.x,stone.root.z-p.z)).sqrMagnitude<6.6f*6.6f) continue;
                p=Boats.DivingBell.Outside(p,size*5.6f);
                Submit(style,p,Quaternion.Euler(0,360*Unit(a,8),0),new Vector3(12,18,12),Vector3.one*size);
            }
            paint.SetFloat("_WaveTime",ocean.WaveTime);
            paint.SetFloat("_Range",range);
            var draw=new RenderParams(paint){camera=camera,shadowCastingMode=ShadowCastingMode.Off,
                receiveShadows=false,lightProbeUsage=LightProbeUsage.Off};
            for(int i=0;i<groups.Length;i++)
            {
                var batch=groups[i];
                if (batch.Count==0) continue;
                if (paint.enableInstancing) Graphics.RenderMeshInstanced(draw,shapes[i],0,batch,batch.Count);
                else foreach(var m in batch) Graphics.RenderMesh(draw,shapes[i],0,m);
            }
        }
        public void Dispose()
        {
            foreach(var shape in shapes) Object.Destroy(shape);
            Object.Destroy(paint);
        }
    }
}

using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace BelowTheSurface.Ocean
{
    public sealed partial class Seafloor
    {
        // Only the nearest landmark needs a resident mesh. World-space origins
        // come from the collision surface, including seed and water level.

        Mesh motes;
        Material patina;
        static Mesh Illumination(int site)
        {
            int id=Soundings.Formation(site);
            var vertices=new System.Collections.Generic.List<Vector3>();
            var hue=new System.Collections.Generic.List<Color32>();
            var uvs=new System.Collections.Generic.List<Vector4>();
            var triangles=new System.Collections.Generic.List<int>();
            Color lamp=new Color(1,.698f,.32f);
            void Halo(Vector3 at,float radius,Color tint,float smoke=0)
            {
                int k=vertices.Count;
                for(int n=0;n<4;n++)
                {
                    vertices.Add(at);
                    hue.Add(tint.linear);
                    uvs.Add(new Vector4(n is 0 or 3?-1:1,n<2?-1:1,radius,smoke));
                }
                triangles.Add(k);triangles.Add(k+1);triangles.Add(k+2);
                triangles.Add(k);triangles.Add(k+2);triangles.Add(k+3);
            }
            if(site==9)
            {
                for(int side=-1;side<=1;side+=2)
                    Halo(new Vector3(side*3.45f,1.31f,1.24f),2.24f,new Color(.14f,.82f,1,.29f));
            }
            if(site==10)Halo(new Vector3(1.16f,4.38f,3.29f),2.17f,new Color(.13f,.91f,.84f,.23f));
            if(id==6)
            {
                for(int j=0;j<9;j++)
                {
                    var p=Soundings.Vent(j)+up*(Soundings.VentHeight(j)*1.13f);
                    Halo(p,1.4f,new Color(1,.46f,.126f));
                    for(int n=1;n<=26;n++)
                        Halo(p,1.22f,new Color(.23f,.17f,.118f),(n+j*3.1f)/26f);
                }
            }
            if(id==8)
            {
                Halo(new Vector3(.4f,4.31f,3),.79f,lamp);
                for(int s=-1;s<=1;s+=2)
                {
                    var p=new Vector3(.4f+s*.62f,1.87f,2.29f);
                    Halo(p,1.54f,lamp);
                    for(int n=1;n<=18;n++)
                    {
                        float t=n/18f;
                        Halo(p+new Vector3(s*.66f,-1.74f,-2.1f)*t,.077f+.55f*t,lamp*(.39f-.27f*t));
                    }
                }
            }
            if(id==3 || id==7)Halo(id==3?new Vector3(-1.32f,2.47f,.68f):new Vector3(-2.95f,1.12f,1.6f),2.56f,lamp);
            if(vertices.Count==0)return null;
            var mesh=new Mesh{name="Suspended silt and mineral plumes"};
            mesh.SetVertices(vertices);mesh.SetColors(hue);mesh.SetUVs(0,uvs);mesh.SetTriangles(triangles,0);
            mesh.bounds=new Bounds(up*4,one*34);
            return mesh;
        }

        Mesh shallows;
        Vector3 sandbar;
        int shoalSeed;
        bool FirstLight(Vector3 eye,float range,out Vector3 light)
        {
            light=default;
            if(!ocean.Vessel || ocean.Vessel.FirstDiveSite is not Vector3 point)return false;
            float dx=eye.x-point.x,dz=eye.z-point.z;
            light=point;
            return dx*dx+dz*dz<range*range;
        }
        void DrawShallows(Camera camera,Vector3 eye)
        {
            if(!FirstLight(eye,53,out var p) || Abs(eye.y-p.y)>38)return;
            p.y=Height(p);
            if(!shallows || sandbar!=p || shoalSeed!=ocean.FloorSeed)
            {
                if(shallows)Destroy(shallows);
                sandbar=p;shoalSeed=ocean.FloorSeed;
                shallows=CoastMesh.Sandbar(p);
            }
            if(!littoral)littoral=CoastMesh.Surface();
            var draw=new RenderParams(littoral){camera=camera,receiveShadows=true,lightProbeUsage=LightProbeUsage.Off};
            Graphics.RenderMesh(draw,shallows,0,Matrix4x4.Translate(p));
        }

        static readonly string[] formations={"FirstLight","SunWindow","GreenPassage","BrokenHold","TwinPeaks",
            "JellyDrift","SulfurChimneys","FallenRing","LastSignal",
            "IceSaddle","DrownedBell","EmberWell","LastWatch"};
        Mesh landmark;
        Material littoral;
        int resident;
        void DrawLandmark(Camera camera,Vector3 eye)
        {
            int id=Soundings.Near(eye.x,eye.z,89);
            if(id<1 || Abs(ocean.Settings.waterLevel-eye.y-Soundings.TargetDepth(id))>95)
            {
                landmark=null;
                if(motes)Destroy(motes);
                if(resident>0)SetLanding(Vector4.zero);
                resident=0;
                return;
            }
            var p=Soundings.Position(id);
            p.y=Height(p);
            if(resident!=id || !landmark)
            {
                if(motes)Destroy(motes);
                landmark=CoastMesh.Load(formations[id]);
                motes=Illumination(id);
                resident=id;
            }
            if(!littoral)littoral=CoastMesh.Surface();
            SetLanding(new Vector4(p.x,p.y,p.z,Soundings.Formation(id)));
            var draw=new RenderParams(littoral)
            {
                camera=camera,shadowCastingMode=ShadowCastingMode.On,
                receiveShadows=true,lightProbeUsage=LightProbeUsage.Off
            };
            Graphics.RenderMesh(draw,landmark,0,Matrix4x4.Translate(p));
            if(motes)
            {
                if(!patina)patina=new Material(Resources.Load<Shader>("Haven/DiveBloom"));
                draw.material=patina;
                draw.shadowCastingMode=ShadowCastingMode.Off;
                Graphics.RenderMesh(draw,motes,0,Matrix4x4.Translate(p));
            }
        }

        void SetLanding(Vector4 position)
        {
            if(sand)sand.SetVector("_BTS_DiveMark",position);
            if(littoral)littoral.SetVector("_BTS_DiveMark",position);
        }
    }

}

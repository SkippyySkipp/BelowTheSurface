using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace BelowTheSurface.Ocean
{
    // Local-space geometry. One indexed surface for the bank and one for the
    // field of boulders / vegetation. Geometry and materials belong to the plot.
    internal sealed class Tidebank : MonoBehaviour
    {
        Mesh terrain, details;
        Material material;

        void OnDestroy()
        {
            if(terrain)Destroy(terrain);
            if(details)Destroy(details);
            if(material)Destroy(material);
        }

        internal static void Attach(Transform parent,float width,float back,bool headless)
        {
            var root=new GameObject("Windward beach");
            root.transform.SetParent(parent,false);
            root.AddComponent<Tidebank>().Build(width,back,headless);
        }

        void Submit(Mesh mesh,string label,bool collide,bool headless)
        {
            var go=new GameObject(label);
            go.transform.SetParent(transform,false);
            if(collide)go.AddComponent<MeshCollider>().sharedMesh=mesh;
            if(headless)return;
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=go.AddComponent<MeshRenderer>();
            r.sharedMaterial=material;
            r.shadowCastingMode=ShadowCastingMode.On;
        }

        // Exposed tide line in the lodge frame. Windward terraces are higher
        // than the lee beach. Keep the nose of the island behind the pier.
        internal static float DistanceToShore(float x,float z)
        {
            float v=(z-11)*1.48f;
            float theta=Atan2(v,x);
            return Sqrt(x*x+v*v)-28.2f-1.28f*Sin(theta*3+.7f)-1.14f*Cos(theta*5+.22f)-.61f*Sin(theta*8);
        }

        void Build(float width,float back,bool headless)
        {
            if(!headless)material=CoastMesh.Surface();
            var form=new CoastMesh(49625);
            var localToWorld=transform.localToWorldMatrix;
            float Height(float x,float z)
            {
                float inland=-DistanceToShore(x,z);
                float lump=PerlinNoise(x*.118f+37,z*.122f+27);
                float rill=PerlinNoise(x*.247f+311,z*.31f+257);
                float slope=SmoothStep(0,1,InverseLerp(.25f,5.9f,inland));
                float edge=Max(Abs(x)-width-.84f,z-back-1);
                float outcrop=SmoothStep(0,1,InverseLerp(0,3.4f,edge))*slope;
                float fold=Sin(z*.53f+x*.26f+1.7f*lump);
                float ridge=SmoothStep(0,1,InverseLerp(5,21,z));
                float rise=(.41f+ridge*(2.1f+4.3f*lump)+1.42f*Pow(Max(0,fold),3)+.6f*rill);
                float ledge=outcrop*rise*SmoothStep(0,1,InverseLerp(1,10,inland));
                float swale=Sin(.44f*x-.67f*z+3*lump)*.19f*(1-SmoothStep(0,1,Abs(inland)/4));
                float baseY=Min(.88f,.203f*inland)+Min(0,inland+3)*.42f+swale;
                float y=baseY-1.32f+(lump-.51f)*.44f+(rill-.5f)*.135f+ledge;
                if(inland>=-6)return y;
                // Ease into the actual seeded triangles around this berth. The
                // outer boundary stays buried even when the shelf drops away.
                var world=localToWorld.MultiplyPoint3x4(new Vector3(x,0,z));
                float bed=Seafloor.Height(world)-world.y;
                if(!float.IsFinite(bed))return y;
                float cover=Clamp((11+inland)*.34f,-1.15f,1.5f);
                return Lerp(y,bed+cover,SmoothStep(0,1,InverseLerp(6,12,-inland)));
            }

            const int nx=168,nz=132;
            for(int iz=0;iz<=nz;iz++)
            for(int ix=0;ix<=nx;ix++)
            {
                float x=(ix-nx*.5f)*.55f,z=11+(iz-nz*.5f)*.55f;
                float y=Height(x,z);
                var v=new Vector3(x,y,z);
                float moss=SmoothStep(0,1,InverseLerp(.52f,1.6f,y+1.32f+.31f*Sin(x*.75f+z)));
                form.Add(v,Color.Lerp(new Color(.94f,.793f,.577f),new Color(.46f,.57f,.218f),moss),-1,moss);
                if(ix>0 && iz>0)form.Quad(form.Count-nx-3,form.Count-2,form.Count-1,form.Count-nx-2);
            }
            terrain=form.Finish("Shell sand and folded headland");
            Submit(terrain,"Sloping sand",true,headless);
            if(headless)return;
            // The authoritative beach and collider are already complete. Build
            // the full foliage batch after scene activation on a covered load.
            if(Player.DiveDisplay.BeforeReveal(1))StartCoroutine(AfterActivation());
            else Dress();

            System.Collections.IEnumerator AfterActivation()
            {
                while(Player.DiveDisplay.BeforeReveal(1))yield return null;
                Dress();
            }

            void Dress()
            {
                for(int i=0;i<360;i++)
                {
                    float x=form.Roll(-32,32),z=form.Roll(-9.4f,31);
                    float edge=Max(Abs(x)-width-1,z-back-1);
                    if(edge<.8f || (Abs(x)<8 && z<0))continue;
                    var p=new Vector3(x,Height(x,z),z);
                    if(p.y< -3)continue;
                    float shore=DistanceToShore(x,z);
                    float grove=PerlinNoise(x*.099f+3,z*.1f+5);
                    if(shore< -4 && p.y>-.65f && z>3.8f && grove>.44f && edge>2.7f && i<190)
                    {
                        form.Fir(p+down*.48f,form.Roll(3.3f,9.8f)*Lerp(.65f,1.3f,InverseLerp(1,20,z)));
                    }
                    else if(shore< -2.7f && p.y>-.79f && i%3!=0)
                    {
                        for(int j=0;j<3;j++)
                        {
                            float a=x+form.Roll(-.7f,.7f),b=z+form.Roll(-.8f,.8f);
                            form.Grass(new(a,Height(a,b)-.04f,b),form.Roll(.24f,.79f),false);
                        }
                    }
                    else if(grove>.52f || z>12 || x<0 && i%3==0)
                    {
                        float size=Min(edge*.7f,form.Roll(.35f,z>8?2.14f:1.26f));
                        var bank=Quaternion.Euler(-7,18+form.Roll(-13,13),form.Roll(7,22));
                        form.Stone(p+down*.15f,new(size*1.47f,size*.82f,size),bank);
                        var dx=x+size*1.31f;
                        form.Stone(new(dx,Height(dx,z)-.04f,z),new(size*.67f,size*.42f,size*.74f),bank);
                    }
                    else if(p.y< -1.44f && shore<4 && i%3==0)
                        form.Grass(p+down*.12f,form.Roll(.42f,.89f),true);
                }

                // Follow the actual exposure of the bank instead of draping an
                // even distribution of foliage over dry shoreline and paths.
                int plants=OceanRenderer.SceneryQuality switch{0=>190,1=>436,_=>690};
                for(int i=0;i<plants;i++)
                {
                    float x=form.Roll(-34,34),z=form.Roll(-10,30);
                    if(Max(Abs(x)-width-1,z-back-1)<1 || z<0 && Abs(x)<8)continue;
                    float y=Height(x,z);
                    float cover=PerlinNoise(x*.176f+321,z*.203f+73);

                    if(y>-.55f && cover>.49f)
                    {
                        for(int j=0;j<4;j++)
                        {
                            float u=x+form.Roll(-.55f,.55f),v=z+form.Roll(-.54f,.54f);
                            var place=new Vector3(u,Height(u,v)-.06f,v);
                            form.Grass(place,form.Roll(.32f,.68f),false);
                            if(j<2 && cover>.56f)
                            {
                                form.Plant("SeaAster",place,one*form.Roll(.48f,.85f),Quaternion.Euler(0,form.Roll(0,360),0));
                            }
                        }
                    }
                    else if(y< -1.62f && y> -3.4f && cover>.43f)
                    {
                        for(int j=0;j<4;j++)
                        {
                            float u=x+form.Roll(-.42f,.42f),v=z+form.Roll(-.61f,.62f);
                            form.Grass(new(u,Height(u,v)-.083f,v),form.Roll(.34f,.74f),true);
                        }
                    }
                    else if(y> -2.22f && y< -.48f && cover>.45f)
                    {

                        for(int j=0;j<3;j++)
                        {
                            float u=x+form.Roll(-.45f,.45f),v=z+form.Roll(-.52f,.52f);
                            float size=form.Roll(.045f,.19f);
                            form.Stone(new(u,Height(u,v),v),new(size*1.4f,size*.63f,size),Quaternion.Euler(7,45,-11));
                        }
                    }
                }

                details=form.Finish("Pine boughs, eelgrass and tide rocks");
                Submit(details,"Rock garden",false,false);
                details.UploadMeshData(true);
            }
        }
    }

    internal sealed class CoastMesh
    {
        readonly List<Vector3> verts=new();
        readonly List<Color32> colors=new();
        readonly List<Vector2> uv=new();
        readonly List<int> tris=new();
        readonly List<CombineInstance> specimens=new();
        readonly Dictionary<string,Mesh> kit=new();
        readonly System.Random random;
        internal CoastMesh(int seed)=>random=new System.Random(seed);
        internal float Roll(float lo,float hi)=>Lerp(lo,hi,(float)random.NextDouble());
        internal int Count=>verts.Count;
        internal void Add(Vector3 v,Color c,int kind,float detail=0)
        {
            verts.Add(v);
            colors.Add(c.linear);
            uv.Add(new Vector2(kind,detail));
        }
        internal void Quad(int a,int b,int c,int d)
        {
            tris.Add(a);tris.Add(b);tris.Add(c);tris.Add(c);tris.Add(d);tris.Add(a);
        }

        // The coastline is sampled per plot. Plants and weathered stone are
        // authored in Blender and seated individually against that surface.
        internal Mesh Finish(string name)
        {
            var mesh=new Mesh{name=name};
            if(specimens.Count>0)
            {
                mesh.indexFormat=IndexFormat.UInt32;
                mesh.CombineMeshes(specimens.ToArray(),true,true,false);
                return mesh;
            }
            mesh.SetVertices(verts);mesh.SetColors(colors);mesh.SetUVs(0,uv);
            mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            verts.Clear();colors.Clear();uv.Clear();tris.Clear();
            return mesh;
        }

        static readonly string[] trees={"Hemlock","Spruce","Juniper"}, rocks={"Schist","Gneiss","Granite"};
        internal void Plant(string name,Vector3 p,Vector3 size,Quaternion q)
        {
            if(!kit.TryGetValue(name,out var asset))kit[name]=asset=Load(name);
            specimens.Add(new CombineInstance {mesh=asset,transform=Matrix4x4.TRS(p,q,size)});
        }
        internal static void BindRelief(Material material)
        {
            material.SetTexture("_Brush",Resources.Load<Texture2D>("Shoals/Brushwork"));
            material.SetTexture("_Estuary",Resources.Load<Texture2D>("Haven/Soundings/Estuary"));
            material.SetTexture("_SlateNormal",Resources.Load<Texture2D>("Haven/Soundings/FoldedSlate"));
            material.SetTexture("_SandNormal",Resources.Load<Texture2D>("Haven/Soundings/LittoralSand"));
        }
        internal static Material Surface()
        {
            var result=new Material(Resources.Load<Shader>("Haven/Littoral"));
            BindRelief(result);
            return result;
        }
        internal static Mesh Load(string name)
        {
            var model=Resources.Load<Mesh>("Haven/Soundings/"+name);
            if(!model)throw new System.InvalidOperationException("Missing Soundings mesh "+name);
            return model;
        }
        internal void Stone(Vector3 p,Vector3 extent,Quaternion turn)=>
            Plant(extent.x<.28f?"Shingle":rocks[random.Next(3)],p,extent,turn);
        internal void Fir(Vector3 p,float h)=>Plant(trees[random.Next(3)],p,one*h,Quaternion.Euler(0,Roll(0,360),0));
        internal void Grass(Vector3 p,float h,bool eel)=>
            Plant(eel?"Eelgrass":"Marram",p,one*h,Quaternion.Euler(0,Roll(0,360),0));

        internal static Mesh Sandbar(Vector3 origin)
        {
            var mesh=Object.Instantiate(Load("FirstLight"));
            var roots=mesh.uv3;
            var positions=mesh.vertices;
            var normals=mesh.normals;
            var root=new Vector2(float.PositiveInfinity,float.PositiveInfinity);
            Matrix4x4 floor=Matrix4x4.identity;
            for(int j=0;j<positions.Length;j++)
            {
                if(roots[j]!=root)
                {
                    root=roots[j];
                    Vector3 basePoint=new(root.x,0,root.y);
                    var world=origin+basePoint;
                    float delta=Seafloor.Height(world)-origin.y;
                    float h=.15f;
                    var n=new Vector3(Seafloor.Height(world+left*h)-Seafloor.Height(world+right*h),2*h,
                        Seafloor.Height(world+back*h)-Seafloor.Height(world+forward*h));
                    floor=Matrix4x4.TRS(basePoint+up*delta,Quaternion.FromToRotation(up,n),one)*
                          Matrix4x4.Translate(-basePoint);
                }
                normals[j]=floor.MultiplyVector(normals[j]);
                positions[j]=floor.MultiplyPoint3x4(positions[j]);
            }
            mesh.vertices=positions;
            mesh.normals=normals;
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}

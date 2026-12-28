using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Boats
{
    public sealed partial class BoatPrefab
    {
        internal bool PlateModel(int tier,out Mesh mesh,out Material[] materials,out MeshFilter[] fittings)
        {
            mesh=null;materials=null;fittings=null;
            if(HeadlessHull || tier<1 || tier>HullCount+5 || !PrepareHull())return false;
            if(tier==1)
            {
                mesh=hullParts[0].original;materials=hullParts[0].materials;
                return mesh && materials.Length>0;
            }
            MeshFilter part;
            if(tier==2)part=hullParts[0].upgrade;
            else if(tier>HullCount)
            {
                var item=Resources.Load<GameObject>("Haven/"+Inventory.HarborLog.fleetNames[tier-HullCount-1]);
                if(!item)return false;
                fittings=item.GetComponentsInChildren<MeshFilter>(true);
                part=System.Array.Find(fittings,x=>x.name.EndsWith("Solid"));
            }
            else
            {
                var name=HullName(tier);
                var item=Resources.Load<GameObject>("Fleet/"+name);
                part=item?item.transform.Find(name+"_LOD0")?.GetComponent<MeshFilter>():null;
            }
            if(!part || !part.sharedMesh)return false;
            mesh=part.sharedMesh;
            materials=part.GetComponent<MeshRenderer>().sharedMaterials;
            return materials.Length>0;
        }
    }

    // Offscreen turntable. Draw only the selected renderer into a small texture.
    // No preview scene, collider, second player camera or changes to the live boat.
    internal sealed class ShipwrightStudio : System.IDisposable
    {
        Material proof;
        RenderTexture print,view;
        int design=-1,boat=-1,angle=-1;
        static RenderTexture Target(int width,int height,string label)
        {
            var t=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){
                name=label,antiAliasing=2,hideFlags=HideFlags.HideAndDontSave};
            t.Create();return t;
        }
        static float Radius(Vector3 a,Vector3 e)=>Mathf.Abs(a.x)*e.x+Mathf.Abs(a.y)*e.y+Mathf.Abs(a.z)*e.z;
        internal Texture Show(BoatPrefab vessel,int id,int tier,int side,bool inspect)
        {
            if(!FleetPaint.Valid(id) || !vessel || SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)return null;
            if(!proof)
            {
                var shader=Resources.Load<Shader>("Fleet/PrintPlate");
                if(!shader || !shader.isSupported)return null;
                proof=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
            }
            if(design!=id || !print || !print.IsCreated())
            {
                if(!print)print=Target(640,320,"Engraving proof");
                proof.SetTexture("_Inlay",Resources.Load<Texture2D>("Fleet/Inlay/Plate"+FleetPaint.Plate(id).ToString("00")));
                proof.SetColor("_HullInk",FleetPaint.Ink(id,0));
                proof.SetColor("_StripeInk",FleetPaint.Ink(id,1));
                proof.SetColor("_FoilInk",FleetPaint.Ink(id,2));
                var prior=RenderTexture.active;
                try{Graphics.Blit(null,print,proof,1);}finally{RenderTexture.active=prior;}
                design=id;boat=-1;
            }
            if(inspect)return print;
            if(boat==tier && angle==side && view && view.IsCreated())return view;
            if(!vessel.PlateModel(tier,out var mesh,out var slots,out var fittings))return print;
            if(!view)view=Target(768,384,"Shipwright hull");
            var bounds=mesh.bounds;
            if(fittings!=null)foreach(var f in fittings)bounds.Encapsulate(f.sharedMesh.bounds);
            float turn=side*Mathf.PI/4+.19f;
            var right=new Vector3(Mathf.Sin(turn),0,Mathf.Cos(turn));
            var forward=(Vector3.Cross(right,Vector3.up)+.19f*Vector3.up).normalized;
            var up=Vector3.Cross(forward,right).normalized;
            float zoom=.955f/Mathf.Max(Radius(right,bounds.extents),Radius(up,bounds.extents)*2,.1f);
            var b=new MaterialPropertyBlock();
            int collector=Mathf.Max(tier-BoatPrefab.HullCount,0);
            BoatPrefab.Stamp(b,id,tier,collector);
            b.SetFloat("_Fleet",tier>=3 && collector==0?1:0);
            b.SetVector("_Pivot",new Vector4(bounds.center.x,bounds.center.y,bounds.center.z,.48f/bounds.extents.magnitude));
            b.SetVector("_AxisX",new Vector4(right.x,right.y,right.z,zoom));
            b.SetVector("_AxisY",new Vector4(up.x,up.y,up.z,zoom*2));
            b.SetVector("_AxisZ",forward);
            using(var cmd=new CommandBuffer{name="Keelmark preview"})
            {
                cmd.SetRenderTarget(view);
                cmd.ClearRenderTarget(true,true,Color.clear);
                void Draw(Mesh model,Material[] skin)
                {
                    for(int k=0;k<model.subMeshCount;k++)
                    {
                        var src=skin[Mathf.Min(k,skin.Length-1)];
                        if(!src)continue;
                        if(collector>0)
                            src=Resources.Load<Material>(src.name switch
                            {
                                "FleetLacquer"=>"Fleet/FleetLacquer","FleetGlass"=>"Fleet/FleetGlass",_=>"Haven/Harbor"
                            });
                        if(src.HasProperty("_BaseMap") && src.GetTexture("_BaseMap"))b.SetTexture("_BaseMap",src.GetTexture("_BaseMap"));
                        if(src.HasProperty("_BumpMap") && src.GetTexture("_BumpMap"))b.SetTexture("_BumpMap",src.GetTexture("_BumpMap"));
                        b.SetFloat("_Pane",src.name.Contains("Glass") || src.name.Contains("Lantern")?1:0);
                        cmd.DrawMesh(model,Matrix4x4.identity,proof,k,0,b);
                    }
                }
                if(fittings==null)Draw(mesh,slots);
                else foreach(var f in fittings)Draw(f.sharedMesh,f.GetComponent<MeshRenderer>().sharedMaterials);
                Graphics.ExecuteCommandBuffer(cmd);
            }
            boat=tier;angle=side;
            return view;
        }
        public void Dispose()
        {
            if(print){print.Release();Object.Destroy(print);}
            if(view){view.Release();Object.Destroy(view);}
            if(proof)Object.Destroy(proof);
            design=boat=angle=-1;
        }
    }
}

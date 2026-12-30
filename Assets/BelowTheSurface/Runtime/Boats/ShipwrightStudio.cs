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
            if(tier<=2)
            {
                var skiff=hullParts[0];
                mesh=tier==1?skiff.original:skiff.upgrade;
                materials=tier==1?skiff.materials:skiff.crown;
                return mesh && materials.Length>0;
            }
            MeshFilter part;
            if(tier>HullCount)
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
            var renderer=part.GetComponent<MeshRenderer>();
            materials=tier>HullCount?renderer.sharedMaterials:HullSkin(renderer,tier);
            return materials is {Length:>0};
        }
    }

    // Offscreen turntable. Draw only the selected renderer into a small texture.
    // No preview scene, collider, second player camera or changes to the live boat.
    internal sealed class ShipwrightStudio : System.IDisposable
    {
        Material proof;
        RenderTexture print,view;
        int design=-1,boat=-1,angle=-1,light;
        float waterLevel,rollLimit;
        CommandBuffer motion;

        // Only a moving trial retains draw commands. Reuse the hull,
        // materials and render target between frames without loading assets.
        internal void Pose(float seconds)
        {
            if(motion==null || light==0 || !proof || !view || !view.IsCreated())return;
            float roll=Mathf.Min(light==3?.097f:.035f,rollLimit)*(Mathf.Sin(seconds*1.55f)+.28f*Mathf.Sin(seconds*2.86f));
            proof.SetVector("_Seaway",new Vector4(light,seconds,waterLevel,roll));
            Graphics.ExecuteCommandBuffer(motion);
        }
        internal void EndTrial()
        {
            motion?.Dispose();motion=null;
            if(light>0)boat=-1;
            light=0;
            if(proof)proof.SetVector("_Seaway",Vector4.zero);
        }
        static RenderTexture Target(int width,int height,string label)
        {
            var t=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){
                name=label,antiAliasing=2,hideFlags=HideFlags.HideAndDontSave};
            t.Create();return t;
        }
        static float Radius(Vector3 a,Vector3 e)=>Mathf.Abs(a.x)*e.x+Mathf.Abs(a.y)*e.y+Mathf.Abs(a.z)*e.z;
        internal Texture Show(BoatPrefab vessel,int id,int tier,int side,bool inspect,int weather=0)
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
            if(inspect){EndTrial();return print;}
            if(boat==tier && angle==side && light==weather && view && view.IsCreated())return view;
            EndTrial();
            if(!vessel.PlateModel(tier,out var mesh,out var slots,out var fittings))return print;
            if(!view)view=Target(768,384,"Shipwright hull");
            var bounds=mesh.bounds;
            if(fittings!=null)foreach(var f in fittings)bounds.Encapsulate(f.sharedMesh.bounds);
            float turn=side*Mathf.PI/4+.19f;
            var right=new Vector3(Mathf.Sin(turn),0,Mathf.Cos(turn));
            var forward=(Vector3.Cross(right,Vector3.up)+.19f*Vector3.up).normalized;
            var up=Vector3.Cross(forward,right).normalized;
            float zoom=.955f/Mathf.Max(Radius(right,bounds.extents),Radius(up,bounds.extents)*2,.1f);
            light=Mathf.Clamp(weather,0,3);
            if(light>0)zoom*=.91f;
            var b=new MaterialPropertyBlock();
            int collector=Mathf.Max(tier-BoatPrefab.HullCount,0);
            BoatPrefab.Stamp(b,id,tier,collector);
            bool fleet=tier>=3 && collector==0;
            b.SetFloat("_Fleet",fleet?1:0);
            // The fleet meshes use the boarding deck as the local datum.
            // Keep the strakes above each crest, including the widest beam.
            rollLimit=fleet?Mathf.Min(.097f,.152f/Mathf.Max(1,bounds.extents.x)):.097f;
            float bootTop=light>0 && fleet?.334f:0;
            b.SetFloat("_BootTop",bootTop);
            float y=bounds.center.y;
            if(light>0)
            {
                // Let the tide ride a little below centre on short launches.
                float slack=1-Radius(up,bounds.extents)*zoom*2;
                float centerShift=Mathf.Clamp(-.34f+(y+bootTop)*up.y*zoom*2,-slack,slack);
                y-=centerShift/(zoom*2*up.y);
            }
            waterLevel=-(y+bootTop)*up.y*zoom*2;
            b.SetVector("_Pivot",new Vector4(bounds.center.x,y,bounds.center.z,.48f/bounds.extents.magnitude));
            b.SetVector("_AxisX",new Vector4(right.x,right.y,right.z,zoom));
            b.SetVector("_AxisY",new Vector4(up.x,up.y,up.z,zoom*2));
            b.SetVector("_AxisZ",forward);
            var cmd=new CommandBuffer{name="Keelmark preview"};
            try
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
                void Vessel(bool mirror)
                {
                    b.SetFloat("_Mirror",mirror?1:0);
                    if(fittings==null)Draw(mesh,slots);
                    else foreach(var f in fittings)Draw(f.sharedMesh,f.GetComponent<MeshRenderer>().sharedMaterials);
                }
                if(light>0)
                {
                    cmd.DrawProcedural(Matrix4x4.identity,proof,2,MeshTopology.Triangles,3);
                    Vessel(true);
                    cmd.ClearRenderTarget(true,false,Color.clear);
                }
                Vessel(false);
                if(light==0)Graphics.ExecuteCommandBuffer(cmd);
                else {motion=cmd;Pose(0);}
            }
            finally {if(cmd!=motion)cmd.Dispose();}
            boat=tier;angle=side;
            return view;
        }
        public void Dispose()
        {
            EndTrial();
            if(print){print.Release();Object.Destroy(print);}
            if(view){view.Release();Object.Destroy(view);}
            if(proof)Object.Destroy(proof);
            design=boat=angle=-1;
        }
    }
}

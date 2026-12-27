using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Ocean
{
    // Static finds share their imported meshes. A single GPU draw carries the entire plankton field.
    internal sealed class TideVisual : System.IDisposable
    {
        readonly Dictionary<string,MeshFilter> finds=new(), distant=new();
        readonly Material paint=new(Resources.Load<Shader>("Tides/Salvage"));
        readonly Material dust=new(Resources.Load<Shader>("Tides/Plume"));
        readonly Mesh motes=new(){name="Tidal plankton"};
        readonly MaterialPropertyBlock brush=new();
        static readonly int Region=Shader.PropertyToID("_BTS_Tide");
        static readonly int Passage=Shader.PropertyToID("_BTS_Passage");
        static readonly int Water=Shader.PropertyToID("_BTS_Eddy");
        int serial;

        internal TideVisual()
        {
            var kit=Resources.Load<GameObject>("Tides/Relics");
            foreach(var f in kit.GetComponentsInChildren<MeshFilter>())
            {
                string name=f.name;
                if(name.EndsWith("Far",System.StringComparison.Ordinal)) distant.Add(name[..^3],f);
                else finds.Add(name,f);
            }
            paint.SetTexture("_Pigment",Resources.Load<Texture2D>("Discoveries/Pigment"));
            paint.SetTexture("_Relief",Resources.Load<Texture2D>("Discoveries/Relief"));
            paint.SetTexture("_Surface",Resources.Load<Texture2D>("Discoveries/Surface"));
            const int count=228;
            var v=new Vector3[4*count];
            var uv=new Vector2[4*count];
            var indices=new int[6*count];
            var rng=new System.Random(814);
            float Range()=>(float)rng.NextDouble()*2-1;
            for(int i=0;i<count;i++)
            {
                Vector3 p;
                do p=new Vector3(Range(),Range(),Range()); while(p.sqrMagnitude>1);
                int k=i*4;
                for(int j=0;j<4;j++) v[k+j]=p;
                uv[k]=new(-1,-1); uv[k+1]=new(-1,1); uv[k+2]=new(1,1); uv[k+3]=new(1,-1);
                int n=i*6;
                indices[n]=k; indices[n+1]=indices[n+3]=k+1;
                indices[n+2]=indices[n+5]=k+3; indices[n+4]=k+2;
            }
            motes.vertices=v; motes.uv=uv; motes.triangles=indices;
            motes.bounds=new Bounds(Vector3.zero,Vector3.one*2.2f);
            motes.UploadMeshData(true);
        }

        internal void Sample(OceanEvent e,OceanEvents.Definition d,float clock,Vector3 eye)
        {
            float age=clock-e.start;
            float fade=Mathf.SmoothStep(0,1,Mathf.Min(age,e.seconds-age)/2.4f);
            var p=e.center;
            var dir=e.Course*d.flow;
            Shader.SetGlobalVector(Region,new Vector4(p.x,p.y,p.z,1/d.radius));
            int kind=e.id switch{Passages.Bloom=>1,Passages.Spiral=>2,Passages.Eclipse=>3,_=>0};
            float strength=Passages.Strength(e,clock);
            Shader.SetGlobalVector(Passage,new Vector4(kind,age,strength,fade));
            Shader.SetGlobalVector(Water,new Vector4(dir.x*fade,dir.z*fade,d.glow*fade,kind==1?strength:kind==3?-strength:0));
            if((p-eye).sqrMagnitude>(d.radius+56)*(d.radius+56)) return;
            if(serial!=e.serial)
            {
                serial=e.serial;
                ColorUtility.TryParseHtmlString("#"+d.tint,out var tint);
                dust.SetColor("_Tint",tint);
                paint.SetColor("_Tint",tint);
            }
            dust.SetVector("_Flow",new Vector4(dir.x,dir.z,age,fade));
            var field=new RenderParams(dust){shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false};
            Graphics.RenderMesh(field,motes,0,Matrix4x4.TRS(p,Quaternion.identity,Vector3.one*d.radius));
            if(kind==1)
                for(int i=1;i<=3;i++)
                    Graphics.RenderMesh(field,motes,0,Matrix4x4.TRS(p+Vector3.up*(i-2)*2,
                        Quaternion.Euler(0,112*i+age*(i-1),0),new Vector3(.88f,.21f,.93f)*d.radius));
            var draw=new RenderParams(paint){shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false,matProps=brush};
            if(kind==2)
            {
                // Broken fragments, deliberately smaller than interactable cargo.
                for(int k=0;k<6;k++)
                {
                    var model=finds[k%3==0?"Cask":"Wreckage"];
                    float r=d.radius*(.31f+.101f*k);
                    float turn=k*137.5f-age*68/r;
                    var orbit=Quaternion.Euler(0,turn,0)*Vector3.forward;
                    var pos=p+orbit*r;
                    pos.y=WaterHeightSampler.Sample(pos).height-.19f;
                    brush.SetVector("_Find",new Vector4(0,0,fade,0));
                    var pivot=Quaternion.Euler(15*Mathf.Sin(k+age),turn+86,14*Mathf.Cos(age*2+k));
                    Graphics.RenderMesh(draw,model.sharedMesh,0,Matrix4x4.TRS(pos,pivot,Vector3.one*.41f)*model.transform.localToWorldMatrix);
                }
            }
            for(int i=0;i<e.sites.Length;i++)
            {
                if(!e.Available(i)) continue;
                string name=d.models[i%d.models.Length];
                var mesh=finds[name];
                Vector3 point=e.Site(i,d,clock)-Vector3.up*.45f;
                if((eye-point).sqrMagnitude>14*14 && distant.TryGetValue(name,out var lod)) mesh=lod;
                float roll=d.flow>0 ? Mathf.Sin(age*1.2f+i)*10 : 0;
                var rot=Quaternion.Euler(0,e.yaw+i*137.5f,roll);
                float scale=.9f+.16f*Mathf.Sin(i*11);
                float appear=Mathf.SmoothStep(0,1,Mathf.Min(age,e.seconds-age)/1.4f);
                brush.SetVector("_Find",new Vector4(name=="Colony"?1:0,name=="Geode"?1:0,appear,0));
                Graphics.RenderMesh(draw,mesh.sharedMesh,0,Matrix4x4.TRS(point,rot,Vector3.one*scale)*mesh.transform.localToWorldMatrix);
            }
        }

        public void Dispose()
        {
            Shader.SetGlobalVector(Region,Vector4.zero);
            Shader.SetGlobalVector(Passage,Vector4.zero);
            Shader.SetGlobalVector(Water,Vector4.zero);
            Object.Destroy(motes);
            Object.Destroy(paint);
            Object.Destroy(dust);
        }
    }
}

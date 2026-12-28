#if UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using Unity.Collections;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using BelowTheSurface.Ocean;

// Run only on a copy. Compare against the same empty horizon rendered by
// the same camera and pipeline, including color-space conversion.
public static class MistCheck
{
    [Serializable] sealed class Fitting { public string name=""; public Vector4[] lamps=Array.Empty<Vector4>(); }
    [Serializable] sealed class Table { public Fitting[] boats=Array.Empty<Fitting>(); }
    static int count;
    static void Require(bool ok,string reason)
    {
        if(!ok)throw new InvalidOperationException(reason);
        count++;
    }
    public static void Run()
    {
        if(!Application.isBatchMode || !(PlayerSettings.companyName=="UnchartedGuestQA" ||
            PlayerSettings.companyName=="UnchartedIsolatedQA"))throw new InvalidOperationException("Scratch copy required");
        bool before=Array.IndexOf(Environment.GetCommandLineArgs(),"-recordMist")>=0;
        string prefix=before?"Before":"After";
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        Color dusk=new(.105f,.075f,.112f,1f);
        var light=new GameObject("Late sun").AddComponent<Light>();
        light.type=LightType.Directional;
        light.transform.rotation=Quaternion.Euler(18,154,0);
        light.color=new Color(1,.74f,.53f);
        light.intensity=.87f;
        RenderSettings.sun=light;
        RenderSettings.ambientMode=AmbientMode.Flat;
        RenderSettings.ambientLight=new Color(.21f,.25f,.32f,1);
        var eye=new GameObject("Twilight").AddComponent<Camera>();
        eye.enabled=false;
        eye.clearFlags=CameraClearFlags.SolidColor;
        eye.backgroundColor=dusk.gamma;
        eye.allowHDR=false;
        eye.allowMSAA=false;
        eye.nearClipPlane=.1f;eye.farClipPlane=1800;
        eye.transform.position=Vector3.zero;
        eye.transform.rotation=Quaternion.identity;
        const int w=896,h=504;
        var rt=eye.targetTexture=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        rt.Create();
        var pixels=new Texture2D(w,h,TextureFormat.RGB24,false);
        float Score(string name=null)
        {
            eye.Render();
            var last=RenderTexture.active;
            RenderTexture.active=rt;
            pixels.ReadPixels(new Rect(0,0,w,h),0,0);
            pixels.Apply();
            RenderTexture.active=last;
            if(name!=null)File.WriteAllBytes(prefix+"Mist"+name+".png",pixels.EncodeToPNG());
            var values=pixels.GetPixels32();
            double sum=0;
            var clear=values[0];
            for(int i=0;i<values.Length;i++)
            {
                Color32 v=values[i];
                sum+=Math.Abs((int)v.r-clear.r)+Math.Abs((int)v.b-clear.b)+Math.Abs((int)v.g-clear.g);
            }
            return (float)(sum/values.Length);
        }
        void Weather(float mist,float gale=0)
        {
            Shader.SetGlobalVector("_BTS_SurfaceLight",new Vector4(.17f,.38f,gale,1));
            Shader.SetGlobalVector("_BTS_SkyTint",dusk);
            Shader.SetGlobalVector("_PelagicWeather",new Vector4(0,0,mist,0));
            Shader.SetGlobalVector("_BTS_WaterColumn",Vector4.zero);
            RenderSettings.fogStartDistance=500;
            RenderSettings.fogEndDistance=1650;
            if(before)
            {
                Shader.SetGlobalVector("_BTS_WeatherAir",Vector4.zero);
                RenderSettings.fog=true;
                RenderSettings.fogColor=dusk.gamma;
                RenderSettings.fogMode=mist>.001f?FogMode.ExponentialSquared:FogMode.Linear;
                RenderSettings.fogDensity=Mathf.Lerp(.01f,.032f,mist);
            }
            else UnderwaterEnvironment.SurfaceAir(dusk,mist,gale,0,true,FogMode.Linear,.01f);
        }
        var props=new MaterialPropertyBlock();
        props.SetFloat("_Power",1);
        props.SetColor("_Signal",new Color(1,.58f,.21f));
        props.SetColor("_Paint",new Color(.135f,.348f,.54f));
        props.SetColor("_Brightwork",new Color(.92f,.63f,.31f));
        foreach(string id in PassingFleet.Hulls)
        {
            var model=Resources.Load<GameObject>("Fleet/"+id).transform.Find(id+"_LOD0");
            var body=UnityEngine.Object.Instantiate(model.gameObject);
            var mesh=body.GetComponent<MeshFilter>().sharedMesh;
            var draw=body.GetComponent<MeshRenderer>();
            draw.SetPropertyBlock(props);
            var size=mesh.bounds.extents;
            Require(draw.sharedMaterials.Length>=2 && mesh.subMeshCount==draw.sharedMaterials.Length,id+" slots");
            foreach(var m in draw.sharedMaterials)Require(m && !ShaderUtil.ShaderHasError(m.shader),id+" material");
            body.transform.rotation=Quaternion.Euler(0,79,0);
            float Shot(float range,float mist,string name=null,float gale=0)
            {
                Weather(mist,gale);
                body.transform.position=Vector3.forward*range-body.transform.TransformVector(mesh.bounds.center);
                eye.fieldOfView=2*Mathf.Rad2Deg*Mathf.Atan(Mathf.Max(size.z*.75f,size.y*1.23f)/range);
                return Score(name);
            }
            string sample=id==PassingFleet.Hulls[0]?id:null;
            float clear=Shot(150,0,sample==null?null:"Clear");
            float heavy=Shot(150,1,sample==null?null:"Dense");
            float partial=Shot(150,.33f,sample==null?null:"Partial");
            float close=Shot(15,1,sample==null?null:"Close");
            float storm=Shot(150,0,sample==null?null:"Gale",1);
            Debug.Log($"MIST {id} clear {clear:F3} gale {storm:F3} partial {partial:F3} dense {heavy:F3} close {close:F3}");
            Require(clear>1 && close>clear*.26f,id+" nearby and clear silhouettes");
            if(!before)Require(heavy<clear*.003f && partial<clear*.74f && storm<clear*.022f,id+" weather response");
            float mid=Shot(75,0,null,1);
            float nearFront=Shot(15,0,null,1);
            if(!before)Require(mid>storm+.06f && mid<nearFront*.8f,id+" progressive gale");
            Require(nearFront>clear*.3f,id+" gale preserves nearby hull");
            props.SetFloat("_PassageHaze",PassingFleet.HorizonFade(194.9f));
            draw.SetPropertyBlock(props);
            float edge=Shot(194.9f,0);
            Require(edge<clear*.004f,id+" smooth shipping boundary");
            props.SetFloat("_PassageHaze",0);
            draw.SetPropertyBlock(props);
            Require(Mathf.Abs(Shot(150,0)-clear)<.075f,id+" clear weather restored");
            UnityEngine.Object.DestroyImmediate(body);
        }
        if(!before)
        {
            var list=JsonUtility.FromJson<Table>(Resources.Load<TextAsset>("Fleet/DeckLamps").text);
            var glow=new Material(Resources.Load<Shader>("Haven/LanternGlow"));
            int total=0;
            foreach(var row in list.boats)
            {
                string id=row.name;
                var source=id is "Tidefin" or "Crownfin"
                    ? AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/BelowTheSurface/Models/Boats/{id}/{id}.fbx")
                    : Resources.Load<GameObject>("Fleet/"+id);
                for(int level=0;level<3;level++)
                {
                    var part=source.transform.Find(id+"_LOD"+level);
                    var mesh=part.GetComponent<MeshFilter>().sharedMesh;
                    using var data=MeshUtility.AcquireReadOnlyMeshData(mesh);
                    using var vertices=new NativeArray<Vector3>(mesh.vertexCount,Allocator.Temp);
                    using var coords=new NativeArray<Vector2>(mesh.vertexCount,Allocator.Temp);
                    data[0].GetVertices(vertices);
                    data[0].GetUVs(0,coords);
                    foreach(Vector4 lamp in row.lamps)
                    {
                        Vector3 pos=lamp;
                        int panes=0;
                        var extent=new Bounds(pos,Vector3.zero);
                        for(int index=0;index<vertices.Length;index++)
                        {
                            Vector2 uv=coords[index];
                            if(uv.x<.123f || uv.x>.377f || uv.y<.828f || uv.y>.952f)continue;
                            Vector3 off=(vertices[index]-pos)/lamp.w;
                            float r=new Vector2(off.x,off.z).magnitude;
                            if(Mathf.Abs(off.y+.169f)<.003f && Mathf.Abs(r-.143f)<.003f ||
                               Mathf.Abs(off.y-.146f)<.003f && Mathf.Abs(r-.175f)<.003f)
                            {
                                extent.Encapsulate(vertices[index]);
                                panes++;
                            }
                        }
                        Require(panes>=16 && (extent.center-pos).magnitude<.019f*lamp.w,
                            $"{id} LOD {level} glass at {lamp}, {panes} vertices");
                    }
                }
                total+=row.lamps.Length;
                Weather(0);
                var model=UnityEngine.Object.Instantiate(source.transform.Find(id+"_LOD0").gameObject);
                model.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                var draw=model.GetComponent<MeshRenderer>();
                var glass=draw.sharedMaterials[1];
                Require(glass && !ShaderUtil.ShaderHasError(glass.shader) && glass.GetFloat("_Fleet")>1.5f,id+" deck lighting");
                var halos=LanternBatch.Build(row.lamps);
                var halo=LanternBatch.Attach(model.transform,halos,glow);
                Vector4 primary=row.lamps[0];
                Vector3 burner=primary;
                Vector3 offset=id=="Iceblink"?new Vector3(1.1f,.04f,-.67f):new Vector3(.673f,.08f,1.312f);
                eye.transform.position=burner+offset*primary.w;
                eye.transform.LookAt(burner);
                eye.fieldOfView=39;
                float Switch(bool on)
                {
                    // A stay may cross the middle of a pane. Sample a patch
                    // of glass with the separate additive halo disabled.
                    halo.enabled=false;
                    props.SetFloat("_Power",on?1:0);
                    draw.SetPropertyBlock(props);
                    Score(on?null:id+"Off");
                    var patch=pixels.GetPixels(w/2-72,h/2-56,144,112);
                    float light=0;
                    foreach(var c in patch)light+=.28f*c.r+.62f*c.g+.1f*c.b;
                    if(on)
                    {
                        halo.enabled=true;
                        Score(id+"On");
                    }
                    return light/patch.Length;
                }
                float dark=Switch(false),lit=Switch(true);
                Debug.Log($"GLASS {id} off {dark:F3} on {lit:F3} burners {row.lamps.Length}");
                Require(lit>dark+.18f,id+" visible flame from the glass");
                UnityEngine.Object.DestroyImmediate(model);
                UnityEngine.Object.DestroyImmediate(halos);
            }
            UnityEngine.Object.DestroyImmediate(glow);
            Debug.Log("GLASS PASS "+total+" lamps across "+list.boats.Length+" hulls");
        }
        eye.targetTexture=null;
        UnityEngine.Object.DestroyImmediate(pixels);
        rt.Release();
        UnityEngine.Object.DestroyImmediate(rt);
        Debug.Log("MIST PASS "+count);
    }
}
#endif

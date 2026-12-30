#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Ocean;

// Run on the isolated graphics-enabled copy. Keep framing and exposure fixed
// while measuring the same model with and without the surface air at each range.
public static class HazeCrewCheck
{
    static string Setup()
    {
        if(!Application.isBatchMode || !(PlayerSettings.companyName=="UnchartedGuestQA" ||
            PlayerSettings.companyName=="UnchartedIsolatedQA"))throw new InvalidOperationException("Scratch copy required");
        var args=Environment.GetCommandLineArgs();
        int flag=Array.IndexOf(args,"-hazeFolder");
        var folder=flag>=0?args[flag+1]:"HazeAfter";
        Directory.CreateDirectory(folder);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        Color noon=new(.51f,.85f,1,1);
        var sun=new GameObject("Noon").AddComponent<Light>();
        sun.type=LightType.Directional;
        sun.transform.rotation=Quaternion.Euler(54,147,0);
        sun.color=new Color(1,.95f,.88f);
        sun.intensity=1.26f;
        RenderSettings.sun=sun;
        RenderSettings.ambientMode=AmbientMode.Flat;
        RenderSettings.ambientLight=new Color(.47f,.59f,.68f);
        RenderSettings.fogStartDistance=500;
        RenderSettings.fogEndDistance=1650;
        Shader.SetGlobalVector("_BTS_SurfaceLight",new Vector4(1,0,0,1));
        Shader.SetGlobalVector("_BTS_SkyTint",noon);
        Shader.SetGlobalVector("_BTS_WaterColumn",Vector4.zero);
        return folder;
    }

    // A repeatable stage with the actual sky, range, sea and approach
    // materials. The generated voyage seed would move them between runs.
    public static void Coast()
    {
        string folder=Setup();
        var harbor=Resources.Load<MeridianHarbor>("LastSignal/Harbor");
        var root=new GameObject("Sound").transform;
        var banks=Resources.Load<Texture2D>("Cumulus");
        var sky=new Material(Resources.Load<Shader>("TradeSky"));
        sky.SetTexture("_Banks",banks);
        sky.SetVector("_ToSun",-RenderSettings.sun.transform.forward);
        sky.SetVector("_Zenith",new Vector4(.016f,.21f,.66f,0));
        sky.SetVector("_SkyClock",new Vector4(16,1,0,0));
        RenderSettings.skybox=sky;
        Shader.SetGlobalTexture("_BTS_Banks",banks);
        MeshRenderer Build(Mesh mesh,Material surface,Vector3 at,Vector3 size,float yaw)
        {
            var entity=new GameObject(mesh.name);
            entity.transform.SetPositionAndRotation(at,Quaternion.Euler(0,yaw,0));
            entity.transform.localScale=size;
            entity.AddComponent<MeshFilter>().sharedMesh=mesh;
            var draw=entity.AddComponent<MeshRenderer>();
            draw.sharedMaterial=surface;
            draw.shadowCastingMode=ShadowCastingMode.Off;
            return draw;
        }
        var sea=Build(OceanRenderer.SurfaceMesh(241,true,8,2.15f,1900),harbor.sea,Vector3.zero,Vector3.one,0);
        var block=new MaterialPropertyBlock();
        block.SetTexture("_BreakerFoam",Resources.Load<Texture2D>("BreakerFoam"));
        const int n=OceanWaveMath.ShaderWaveCount;
        OceanRenderer.BindSurface(harbor.shelf,block,true,16,0,new OceanWaveMath.GerstnerWave[n],new Vector4[n],new Vector4[n],1);
        sea.SetPropertyBlock(block);
        block.Clear();
        block.SetVector("_Island",new Vector4(0,.26f,1,.32f));
        var islands=new Material(Resources.Load<Shader>("OuterIsles"));
        var kit=new OuterIsles.Builder();
        Build(kit.Range(1),islands,new Vector3(-308,0,665),new Vector3(186,143,532),-86).SetPropertyBlock(block);
        Build(kit.Range(4),islands,new Vector3(355,0,811),new Vector3(232,181,496),87).SetPropertyBlock(block);
        var rig=CoopSession.FoundryPart("HorizonRig",root,new Vector3(-56,6,141));
        var quay=CoopSession.FoundryPart("HorizonQuay",root,new Vector3(59,.70f,158));
        CoopSession.Landfall(rig,rig.position,229);
        CoopSession.Landfall(quay,quay.position,223);
        var stack=new Vector3(12,0,112);
        CoopSession.FoundryPart("ParallaxNeedle",root,stack);
        CoopSession.FoundryPart("ParallaxSpire",root,stack);
        string hull=PassingFleet.Hulls[0];
        var boat=UnityEngine.Object.Instantiate(Resources.Load<GameObject>("Fleet/"+hull).transform.Find(hull+"_LOD0"),root);
        boat.SetPositionAndRotation(new Vector3(-21,0,159),Quaternion.Euler(0,74,0));
        boat.localScale=Vector3.one*1.3f;
        block.Clear();
        block.SetFloat("_PassageHaze",PassingFleet.HorizonFade(boat.position.magnitude));
        boat.GetComponent<MeshRenderer>().SetPropertyBlock(block);
        var eye=new GameObject("Watch").AddComponent<Camera>();
        eye.enabled=false;
        eye.clearFlags=CameraClearFlags.Skybox;
        eye.GetUniversalAdditionalCameraData().requiresDepthTexture=true;
        eye.farClipPlane=1700;
        eye.fieldOfView=24;
        eye.transform.SetPositionAndRotation(new Vector3(0,2.2f,0),Quaternion.Euler(1,0,0));
        const int w=1632,h=612;
        var rt=eye.targetTexture=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        rt.Create();
        var pixels=new Texture2D(w,h,TextureFormat.RGB24,false);
        foreach(float mist in new[]{0,.13f,1})
        {
            var horizon=Color.Lerp(new Color(.51f,.85f,1),new Color(.55f,.698f,.70f),mist*.65f);
            sky.SetVector("_Horizon",horizon);
            Shader.SetGlobalVector("_BTS_SkyTint",horizon);
            Shader.SetGlobalVector("_PelagicWeather",new Vector4(0,0,mist,0));
            UnderwaterEnvironment.SurfaceAir(horizon,mist,0,0,true,FogMode.Linear,.01f);
            eye.Render();
            var last=RenderTexture.active;
            RenderTexture.active=rt;
            pixels.ReadPixels(new Rect(0,0,w,h),0,0);
            RenderTexture.active=last;
            File.WriteAllBytes(Path.Combine(folder,mist==0?"Clear.png":mist==1?"Fog.png":"Mist.png"),pixels.EncodeToPNG());
        }
        eye.targetTexture=null;
        rt.Release();
        UnityEngine.Object.DestroyImmediate(pixels);
        UnityEngine.Object.DestroyImmediate(rt);
        foreach(var s in new[]{harbor.sea.shader,islands.shader,sky.shader})
            if(ShaderUtil.ShaderHasError(s))throw new InvalidOperationException(s.name);
        Debug.Log("HAZE COAST CAPTURED");
    }

    // Contact sheet of all the profiles with the real sea and surface materials.
    public static void Profiles()
    {
        string folder=Setup();
        var harbor=Resources.Load<MeridianHarbor>("LastSignal/Harbor");
        var banks=Resources.Load<Texture2D>("Cumulus");
        var sky=new Material(Resources.Load<Shader>("TradeSky"));
        sky.SetTexture("_Banks",banks);
        sky.SetVector("_ToSun",-RenderSettings.sun.transform.forward);
        sky.SetVector("_Zenith",new Vector4(.016f,.21f,.66f,0));
        sky.SetVector("_SkyClock",new Vector4(16,1,0,0));
        RenderSettings.skybox=sky;
        Shader.SetGlobalTexture("_BTS_Banks",banks);
        sky.SetVector("_Horizon",new Vector4(.51f,.85f,1,1));
        var coast=new Material(Resources.Load<Shader>("OuterIsles"));
        coast.SetTexture("_Estuary",Resources.Load<Texture2D>("Haven/Soundings/Estuary"));
        MeshRenderer Show(Mesh mesh,Material material)
        {
            var go=new GameObject(mesh.name);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var draw=go.AddComponent<MeshRenderer>();
            draw.sharedMaterial=material;
            draw.shadowCastingMode=ShadowCastingMode.Off;
            return draw;
        }
        var surface=Show(OceanRenderer.SurfaceMesh(241,true,8,2.15f,1900),harbor.sea);
        var props=new MaterialPropertyBlock();
        props.SetTexture("_BreakerFoam",Resources.Load<Texture2D>("BreakerFoam"));
        const int n=OceanWaveMath.ShaderWaveCount;
        OceanRenderer.BindSurface(harbor.shelf,props,true,16,0,new OceanWaveMath.GerstnerWave[n],new Vector4[n],new Vector4[n],1);
        surface.SetPropertyBlock(props);
        var lens=new GameObject("Bearing").AddComponent<Camera>();
        lens.GetUniversalAdditionalCameraData().requiresDepthTexture=true;
        lens.enabled=false;
        lens.clearFlags=CameraClearFlags.Skybox;
        lens.farClipPlane=1660;
        lens.fieldOfView=42;
        const int w=520,h=300;
        lens.aspect=w/(float)h;
        var rt=lens.targetTexture=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        var sheet=new Texture2D(4*w,5*h,TextureFormat.RGB24,false);
        int index=0;
        void Photograph(Mesh piece,bool near)
        {
            var model=Show(piece,coast);
            var box=piece.bounds;
            float range=Mathf.Max(box.size.x*.94f,box.size.y*1.62f)+box.extents.z*.57f;
            var target=new Vector3(box.center.x,box.max.y*.42f,box.center.z);
            lens.transform.position=target+new Vector3(.21f,near?.11f:-.065f,-1)*range;
            lens.transform.LookAt(target);
            props.Clear();
            props.SetVector("_Island",new Vector4(near?1:2,.24f,1,.17f));
            model.SetPropertyBlock(props);
            lens.Render();
            var last=RenderTexture.active;
            RenderTexture.active=rt;
            sheet.ReadPixels(new Rect(0,0,w,h),index%4*w,(4-index/4)*h);
            RenderTexture.active=last;
            index++;
            UnityEngine.Object.DestroyImmediate(model.gameObject);
        }
        var kit=new OuterIsles.Builder();
        for(int i=0;i<8;i++)
        {
            var clone=kit.Headland(i);
            Photograph(clone,false);
            UnityEngine.Object.DestroyImmediate(clone);
        }
        for(int i=0;i<OffshoreBank.Shapes;i++)Photograph(CoastMesh.Load("Skerry"+i),true);
        sheet.Apply();
        File.WriteAllBytes(Path.Combine(folder,"Profiles.png"),sheet.EncodeToPNG());
        lens.targetTexture=null;
        RenderTexture.ReleaseTemporary(rt);
        UnityEngine.Object.DestroyImmediate(sheet);
        foreach(var shader in new[]{harbor.sea.shader,coast.shader,sky.shader})
            if(ShaderUtil.ShaderHasError(shader))throw new InvalidOperationException(shader.name);
        Debug.Log("PROFILES PASS "+index);
    }

    public static void Run()
    {
        string folder=Setup();
        bool record=Path.GetFileName(folder)=="HazeBefore";
        Color noon=new(.51f,.85f,1,1);
        var eye=new GameObject("Lookout").AddComponent<Camera>();
        eye.enabled=false;
        eye.clearFlags=CameraClearFlags.SolidColor;
        eye.backgroundColor=noon.gamma;
        eye.allowHDR=eye.allowMSAA=false;
        eye.nearClipPlane=.1f;
        eye.farClipPlane=1800;
        const int w=544,h=306;
        var rt=eye.targetTexture=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        rt.Create();
        var pixels=new Texture2D(w,h,TextureFormat.RGB24,false);
        var chart=new Texture2D(w*2,h*2,TextureFormat.RGB24,false);
        int failed=0;
        float Read(int panel=-1)
        {
            eye.Render();
            var last=RenderTexture.active;
            RenderTexture.active=rt;
            pixels.ReadPixels(new Rect(0,0,w,h),0,0);
            RenderTexture.active=last;
            Color32[] image=pixels.GetPixels32();
            if(panel>=0)chart.SetPixels32((panel%2)*w,(1-panel/2)*h,w,h,image);
            Color32 bg=image[0];
            double sum=0;
            foreach(Color32 c in image)
                sum+=Math.Abs(c.r-bg.r)+Math.Abs(c.g-bg.g)+Math.Abs(c.b-bg.b);
            return (float)(sum/image.Length);
        }
        var setup=new GameObject("Seaward").transform;
        foreach(string id in new[]{"HorizonRig","HorizonQuay","HorizonVisitor","FulmarCrag","PassingBoat"})
        {
            bool ship=id=="PassingBoat";
            Transform item;
            if(ship)
            {
                string name=PassingFleet.Hulls[0];
                item=UnityEngine.Object.Instantiate(Resources.Load<GameObject>("Fleet/"+name).transform.Find(name+"_LOD0"),setup);
                item.localRotation=Quaternion.Euler(0,79,0);
            }
            else item=CoopSession.FoundryPart(id,setup,Vector3.zero);
            var renderers=item.GetComponentsInChildren<MeshRenderer>();
            var bounds=renderers[0].bounds;
            foreach(var draw in renderers)
            {
                bounds.Encapsulate(draw.bounds);
                foreach(var mat in draw.sharedMaterials)
                {
                    for(int pass=0;pass<mat.passCount;pass++)ShaderUtil.CompilePass(mat,pass,true);
                    if(!mat || !mat.shader.isSupported || ShaderUtil.ShaderHasError(mat.shader))
                        throw new InvalidOperationException(id+" shader");
                }
            }
            float Shot(float range,int panel,float mist=0)
            {
                eye.backgroundColor=noon.gamma;
                eye.transform.position=bounds.center-Vector3.forward*range;
                float height=Mathf.Max(bounds.extents.x*h/w,bounds.extents.y);
                eye.fieldOfView=2*Mathf.Rad2Deg*Mathf.Atan(1.15f*height/(range-bounds.extents.z));
                Shader.SetGlobalVector("_PelagicWeather",new Vector4(0,0,mist,0));
                UnderwaterEnvironment.SurfaceAir(noon,0,0,0,false,FogMode.Linear,.01f);
                float dry=Read();
                UnderwaterEnvironment.SurfaceAir(noon,mist,0,0,true,FogMode.Linear,.01f);
                float amount=Read(panel);
                if(dry<.1f)throw new InvalidOperationException(id+" silhouette missing");
                return amount/dry;
            }
            float near=Shot(33,0),mid=Shot(101,1),far=Shot(181,2),dense=Shot(181,3,1);
            File.WriteAllBytes(Path.Combine(folder,id+".png"),chart.EncodeToPNG());
            Debug.Log($"HAZE {id} close={near:F3} mid={mid:F3} far={far:F3} dense={dense:F3}");
            if(near<.89f || mid>=near-.025f || far>=mid-.06f || far<.12f || dense>.004f)failed++;
            if(ship || id.StartsWith("Horizon",StringComparison.Ordinal))
            {
                // The final fade must reveal terrain behind a ship too, even
                // when the terrain is much darker than the sunlit sky.
                eye.backgroundColor=new Color(.24f,.42f,.46f);
                UnderwaterEnvironment.SurfaceAir(noon,0,0,0,true,FogMode.Linear,.01f);
                Shader.SetGlobalVector("_PelagicWeather",Vector4.zero);
                float solid=Read();
                if(ship)
                {
                    var block=new MaterialPropertyBlock();
                    block.SetFloat("_PassageHaze",PassingFleet.HorizonFade(194.9f));
                    foreach(var r in renderers)r.SetPropertyBlock(block);
                }
                else CoopSession.Landfall(item,bounds.center,181f);
                float edge=Read();
                Debug.Log($"HAZE {id} edge against headland {edge:F3} vs {solid:F3}");
                if(edge>solid*.004f)failed++;
            }
            UnityEngine.Object.DestroyImmediate(item.gameObject);
        }
        eye.targetTexture=null;
        rt.Release();
        UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(pixels);
        UnityEngine.Object.DestroyImmediate(chart);
        if(!record && failed>0)throw new InvalidOperationException("Haze regressions: "+failed);
        Debug.Log(record?"HAZE BASELINE":"HAZE PASS");
    }
}
#endif

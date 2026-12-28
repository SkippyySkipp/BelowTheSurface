#if UNITY_EDITOR
using System;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using BelowTheSurface.Multiplayer;
using U=UnityEngine.Object;
// Editor-only turntable for checking all imports in an isolated scratch project.
// Uses gameplay finishes where available. Multi-mesh libraries are spread into a grid.
// Relighting, tints, hidden LOD parts and seasonal coats are checked in Play Mode.
public static class StudioProof
{
    static readonly MethodInfo Haven=typeof(CoopSession).GetMethod("Haven",BindingFlags.Static|BindingFlags.NonPublic);
    static readonly BelowTheSurface.Boats.DivingBell bell=new();
    static Material Surface(string group,string key, Material mat)
    {
        string role=mat?mat.name:"";
        if(group=="DiveBell" && key=="Nautilus")
        {
            var flags=BindingFlags.NonPublic|BindingFlags.Instance;
            var type=bell.GetType();
            type.GetField("shader",flags).SetValue(bell,Resources.Load<Shader>("DiveBell/Pressure"));
            type.GetField("hullPaint",flags).SetValue(bell,AssetDatabase.LoadAssetAtPath<Material>("Assets/BelowTheSurface/Models/Boats/Tidefin/Anchor/TidefinRig.mat"));
            return (Material)type.GetMethod("Finish",flags).Invoke(bell,new object[]{role});
        }
        if(group=="Abyss" && key is "Mimic" or "Siren")
        {
            var m=new Material(Resources.Load<Shader>("Abyss/"+key));
            m.SetFloat("_Opacity",1);
            m.SetTexture("_Paint",Resources.Load<Texture2D>("Abyss/"+key+"Paint"));
            if(key=="Mimic"){
                m.SetTexture("_NormalMap",Resources.Load<Texture2D>("Abyss/MimicNormal"));
                m.SetTexture("_Surface",Resources.Load<Texture2D>("Abyss/MimicSurface"));
            }
            else m.SetTexture("_Relief",Resources.Load<Texture2D>("Abyss/SirenRelief"));
            return m;
        }
        if(group=="Tides"){
            var m=new Material(Resources.Load<Shader>("Tides/Salvage"));
            foreach(string t in new[]{"Pigment","Relief","Surface"})m.SetTexture("_"+t,Resources.Load<Texture2D>("Discoveries/"+t));
            return m;
        }
        string name=group switch
        {
            "Fleet"=>role.Contains("Glass")?"Fleet/FleetGlass":"Fleet/FleetLacquer",
            "Discoveries"=>"Discoveries/Patina",
            "Shoals" or "Seafloor" or "Abyss"=>group+"/Colony",
            "Nacre"=>key is "Hoard" or "Airleaf" or "Shadebud"?"Nacre/Patina":"Nacre/Palace",
            "Pressure"=>(key is "Furnace" or "Eclipse" or "Oracle" or "Prism"?"Abyss/":"Pressure/")+key,
            _=>null
        };
        return name==null?mat:Resources.Load<Material>(name)??mat;
    }
    static float Span(Vector3 axis, Vector3 e) => Vector3.Dot(new Vector3(Mathf.Abs(axis.x),Mathf.Abs(axis.y),Mathf.Abs(axis.z)),e);
    public static void Run()
    {
        if(!Application.isBatchMode || !(PlayerSettings.companyName is "UnchartedIsolatedQA" or "UnchartedGuestQA")) throw new Exception("Scratch only");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        var cam=new GameObject("Camera").AddComponent<Camera>();
        cam.enabled=false;cam.allowHDR=false;cam.clearFlags=CameraClearFlags.SolidColor;
        cam.backgroundColor=new Color(.232f,.322f,.373f);
        var sun=new GameObject("Sun").AddComponent<Light>();
        sun.type=LightType.Directional;sun.intensity=1.47f;sun.color=new Color(1,.94f,.844f);
        sun.transform.rotation=Quaternion.Euler(48,38,0);RenderSettings.sun=sun;
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.63f,.697f,.756f);
        Shader.SetGlobalVector("_BTS_SurfaceLight",new Vector4(1,.85f,1,1));
        Shader.SetGlobalVector("_BTS_SkyTint",new Vector4(.58f,.75f,.94f,1));
        Shader.SetGlobalVector("_BTS_WaterColumn",new Vector4(.08f,.3f,.4f,0));
        var root=new GameObject("Turntable").transform;
        var brush=Resources.Load<Texture2D>("Shoals/Brushwork");
        var paths=AssetDatabase.GetAllAssetPaths().Where(p=>p.StartsWith("Assets/") &&
            Path.GetExtension(p).ToLowerInvariant() is ".fbx" or ".obj" or ".blend" or ".gltf" or ".glb" or ".dae").OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        const int width=400, height=304;
        var rt=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        rt.antiAliasing=4;rt.Create();cam.targetTexture=rt;cam.aspect=(float)width/height;
        var tex=new Texture2D(width,height,TextureFormat.RGB24,false);
        var prior=RenderTexture.active;
        var args=Environment.GetCommandLineArgs();
        string output=args.Contains("-studio")?args[Array.IndexOf(args,"-studio")+1]:"Studio";
        Directory.CreateDirectory(output);
        using var file=new StreamWriter(output+"/index.tsv");
        file.WriteLine("Id\tPath\tBounds\tSurfaces\tMode");
        int i=0;
        foreach(var path in paths)
        {
            ++i;
            var key=Path.GetFileNameWithoutExtension(path);
            string group=path.Split('/')[3];
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var obj=group=="Haven" && key.StartsWith("Marine")?CoopSession.FoundryPart(key.Substring(6),root,Vector3.zero).gameObject:
                group=="Haven"? ((Transform)Haven.Invoke(null,new object[]{key,root,Vector3.zero,1f,false})).gameObject:U.Instantiate(prefab,root,false);
            foreach(var lod in obj.GetComponentsInChildren<LODGroup>(true))lod.enabled=false;
            var renderers=obj.GetComponentsInChildren<Renderer>(true);
            if(key is "Outer" or "Midwater" || group=="Tides")
            {
                int columns=Mathf.CeilToInt(Mathf.Sqrt(renderers.Length*1.25f));
                int offset=0;
                foreach(var part in renderers)
                {
                    float extent=part.bounds.size.magnitude;
                    if(extent<=.0001f)continue;
                    part.transform.localScale/=extent;
                    part.transform.position+=new Vector3(offset%columns,-offset/columns,0)-part.bounds.center;
                    ++offset;
                }
            }
            var high=renderers.Where(r=>!r.name.Contains("LOD1") && !r.name.Contains("LOD2") && !r.name.Contains("LOD3") && !r.name.Contains("WaterSeal")).ToArray();
            if(high.Length==0)high=renderers;
            foreach(var r in renderers)r.enabled=high.Contains(r);
            var b=high[0].bounds;
            var surfaces=new HashSet<string>();
            foreach(var r in high)
            {
                r.sharedMaterials=r.sharedMaterials.Select(m=>Surface(group,key,m)).ToArray();
                var block=new MaterialPropertyBlock();r.GetPropertyBlock(block);
                if(group is "Abyss" or "Seafloor" or "Shoals")
                {
                    block.SetTexture("_Brush",brush);block.SetTexture("_Footprint",Texture2D.blackTexture);
                }
                if(group=="Tides"){
                    block.SetVector("_Find",new Vector4(0,0,1,0));
                    block.SetColor("_Tint",Color.white);
                }
                if(group=="Fleet")
                {
                    block.SetColor("_Paint",new Color(.04f,.48f,.51f));
                    block.SetColor("_Brightwork",new Color(.94f,.63f,.28f));
                    block.SetFloat("_Power",1);
                }
                r.SetPropertyBlock(block);
                foreach(var m in r.sharedMaterials) surfaces.Add(m?m.name+":"+m.shader.name:"none");
                b.Encapsulate(r.bounds);
            }
            float d=Mathf.Max(.01f,b.extents.magnitude);
            string id=i.ToString("0000");
            for(int side=0;side<2;side++)
            {
                int sign=side==0?1:-1;
                bool tall=b.size.z>b.size.x*1.34f;
                var dir=new Vector3((tall?.91f:.48f)*sign,side==0?.39f:.77f,(tall?-.39f:-.93f)*sign).normalized;
                if(key is "Outer" or "Midwater"||group=="Tides")dir=side==0?Vector3.back:Vector3.forward;
                cam.transform.position=b.center+dir*(5.3f*d);cam.transform.LookAt(b.center);
                cam.nearClipPlane=d;cam.farClipPlane=d*9;
                var radius=Mathf.Max(Span(cam.transform.right,b.extents)/cam.aspect,Span(cam.transform.up,b.extents));
                cam.fieldOfView=Mathf.Clamp(2*Mathf.Atan2(radius*1.11f,5.15f*d)*Mathf.Rad2Deg,1,65);
                cam.Render();RenderTexture.active=rt;
                tex.ReadPixels(new Rect(0,0,width,height),0,0,false);tex.Apply(false);
                File.WriteAllBytes(output+"/"+id+(side==0?"a":"b")+".jpg",tex.EncodeToJPG(93));
                RenderTexture.active=prior;
            }
            file.WriteLine($"{id}\t{path}\t{b.size:F3}\t{string.Join(",",surfaces)}\t{group}");
            U.DestroyImmediate(obj);
            if(i%50==0){file.Flush();Debug.Log("PROOF "+i+" "+key);}
        }
        file.Flush();cam.targetTexture=null;rt.Release();
        Debug.Log("PROOF DONE "+i);
    }
}
#endif

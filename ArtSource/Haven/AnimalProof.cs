#if UNITY_EDITOR
using System;
using System.Linq;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using BelowTheSurface.Ocean;
using U=UnityEngine.Object;

// Exercise the gameplay sculptor, the binary animal readers and the seven
// guardian models in a clean scene. The material's field-guide mode freezes
// the gait so a painted eye can be compared from either side.
public static class AnimalProof
{
    public static void Run()
    {
        if(!Application.isBatchMode || !(PlayerSettings.companyName is "UnchartedIsolatedQA" or "UnchartedGuestQA"))
            throw new InvalidOperationException("Scratch scene only");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        var cam=new GameObject("Field guide").AddComponent<Camera>();
        cam.enabled=false;
        cam.allowHDR=false;
        cam.orthographic=true;
        cam.clearFlags=CameraClearFlags.SolidColor;
        cam.backgroundColor=new Color(.069f,.193f,.238f);
        RenderSettings.ambientMode=AmbientMode.Flat;
        RenderSettings.ambientLight=new Color(.64f,.72f,.79f);
        var sun=new GameObject("Sun").AddComponent<Light>();
        sun.type=LightType.Directional;
        sun.intensity=1.58f;
        sun.transform.rotation=Quaternion.Euler(42,53,0);
        RenderSettings.sun=sun;
        Shader.SetGlobalFloat("_PelagicPortrait",1);
        Shader.SetGlobalVector("_BTS_SurfaceLight",new Vector4(1,.85f,1,1));
        Shader.SetGlobalVector("_BTS_WaterColumn",new Vector4(.08f,.3f,.4f,0));
        const int width=360,height=224;
        var rt=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        rt.antiAliasing=4;
        rt.Create();
        cam.targetTexture=rt;
        cam.aspect=(float)width/height;
        var texture=new Texture2D(width,height,TextureFormat.RGB24,false);
        var prior=RenderTexture.active;
        var args=Environment.GetCommandLineArgs();
        string path=args.Contains("-fauna")?args[Array.IndexOf(args,"-fauna")+1]:"Fauna";
        Directory.CreateDirectory(path);
        using var list=new StreamWriter(path+"/index.tsv");
        list.WriteLine("Id\tPath\tBounds\tSurfaces\tMode\tVertices\tTriangles\tWeakNormals");
        int id=0,shortNormals=0;
        var specimen=new GameObject("Plate");
        var filter=specimen.AddComponent<MeshFilter>();
        var renderer=specimen.AddComponent<MeshRenderer>();
        void Study(string name,string group,Mesh mesh,Material coat)
        {
            if(!mesh || !coat || !coat.shader || !coat.shader.isSupported || !mesh.HasVertexAttribute(VertexAttribute.TexCoord0))
                throw new InvalidDataException(name);
            var coords=mesh.vertices;
            var normals=mesh.normals;
            if(coords.Length==0 || coords.Length!=normals.Length || coords.Any(v=>!float.IsFinite(v.sqrMagnitude)) ||
                normals.Any(v=>!float.IsFinite(v.sqrMagnitude)))throw new InvalidDataException(name);
            var used=new bool[coords.Length];
            foreach(int j in mesh.triangles)used[j]=true;
            if(used.Any(vertex=>!vertex))throw new InvalidDataException("Disconnected vertex in "+name);
            int weak=normals.Count(n=>n.sqrMagnitude<.1f);
            shortNormals+=weak;
            filter.sharedMesh=mesh;
            renderer.sharedMaterial=coat;
            var b=new Bounds(coords[0],Vector3.zero);
            foreach(var v in coords)b.Encapsulate(v);
            string code=(++id).ToString("0000");
            for(int side=0;side<2;side++)
            {
                Vector3 dir=side==0?new(.981f,.11f,.19f):new(-.729f,.57f,.43f);
                float radius=Mathf.Max(.03f,b.extents.magnitude);
                cam.transform.position=b.center+dir.normalized*(4*radius);
                cam.transform.LookAt(b.center);
                cam.nearClipPlane=radius;
                cam.farClipPlane=8*radius;
                var right=cam.transform.right;
                var up=cam.transform.up;
                float size=0;
                foreach(var v in coords)
                {
                    var delta=v-b.center;
                    size=Mathf.Max(size,Mathf.Max(Mathf.Abs(Vector3.Dot(up,delta)),Mathf.Abs(Vector3.Dot(right,delta))/cam.aspect));
                }
                cam.orthographicSize=1.1f*size;
                cam.Render();
                RenderTexture.active=rt;
                texture.ReadPixels(new Rect(0,0,width,height),0,0,false);
                texture.Apply(false);
                RenderTexture.active=prior;
                File.WriteAllBytes(path+"/"+code+(side==0?"a":"b")+".jpg",texture.EncodeToJPG(92));
            }
            list.WriteLine($"{code}\t{name}\t{b.size:F3}\t{coat.shader.name}\t{group}\t{coords.Length}\t{mesh.GetIndexCount(0)/3}\t{weak}");
            if(id%100==0){list.Flush();Debug.Log("FAUNA "+id);}
        }
        var fish=PelagicBody.Create(1,null);
        var artist=fish.GetComponent<PelagicBody>();
        var live=fish.GetComponent<MeshFilter>().sharedMesh;
        var skin=fish.GetComponent<Renderer>();
        skin.enabled=false;
        for(int i=1;i<=PelagicCatalog.All.Count;i++)
        {
            if(i!=1)artist.Bind(i);
            Study(live.name,"Fish",live,skin.sharedMaterial);
        }
        var coast=AssetDatabase.FindAssets("t:Mesh",new[]{"Assets/BelowTheSurface/Models/CoastalSchool"})
            .Select(AssetDatabase.GUIDToAssetPath).Where(x=>x.EndsWith(".asset")).OrderBy(s=>s,StringComparer.Ordinal).ToArray();
        if(coast.Length!=6)throw new InvalidDataException("Missing inshore fish");
        foreach(string file in coast)
        {
            var fishMesh=AssetDatabase.LoadAssetAtPath<Mesh>(file);
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(Path.ChangeExtension(file,"prefab"));
            if(!model || model.GetComponent<MeshFilter>().sharedMesh!=fishMesh)throw new InvalidDataException(file);
            Study(Path.GetFileNameWithoutExtension(file),"Coastal",fishMesh,model.GetComponent<Renderer>().sharedMaterial);
        }
        foreach(string key in new[]{"Humpback","Bottlenose"})
        {
            float length=key=="Humpback"?14:2.85f;
            var paint=new Material(Resources.Load<Shader>("Cetaceans/Skin"));
            foreach(var s in new[]{"Skin","Normal","Finish"})
                paint.SetTexture("_"+s,Resources.Load<Texture2D>("Cetaceans/"+key+s));
            paint.SetVector("_Pose",new Vector4(length,.3f,.03f,.1f));
            foreach(string suffix in new[]{"","Far"})
            {
                var mesh=Cetaceans.Read(key+suffix,length);
                Study(key+suffix,"Cetaceans",mesh,paint);
                U.DestroyImmediate(mesh);
            }
            U.DestroyImmediate(paint);
        }
        foreach(var relic in LegendHunt.All)
        {
            var mesh=GuardianRelic.LoadMesh(relic);
            var paint=new Material(Resources.Load<Shader>("GuardianLoot/Relic"));
            paint.SetTexture("_Pigment",Resources.Load<Texture2D>(relic.Art+"Color"));
            paint.SetTexture("_Relief",Resources.Load<Texture2D>(relic.Art+"Normal"));
            paint.SetTexture("_Finish",Resources.Load<Texture2D>(relic.Art+"Finish"));
            Study(relic.relic,"Relics",mesh,paint);
            U.DestroyImmediate(paint);
            U.DestroyImmediate(mesh);
        }
        list.Flush();
        cam.targetTexture=null;
        rt.Release();
        if(shortNormals!=0 || id!=PelagicCatalog.All.Count+coast.Length+4+LegendHunt.All.Length)
            throw new InvalidDataException("Inspect the plate index for "+shortNormals+" weak normals across "+id+" models.");
        Debug.Log("FAUNA DONE "+id+" weak normals "+shortNormals);
    }
}
#endif

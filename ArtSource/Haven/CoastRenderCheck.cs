#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Run only in a disposable batch project. Two cameras draw in one frame so
// weather, caustics, world time and lighting cannot change between submissions.
internal sealed class CoastRenderCheck : MonoBehaviour
{
    const string Flag="Soundings.Paired";
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    const int Layer=30, Width=640, Height=360;
    public static void Run()
    {
        if(!Application.isBatchMode || Application.companyName!="UnchartedGuestQA")
            throw new InvalidOperationException("Requires a disposable guest batch editor");
        EditorApplication.delayCall+=()=>
        {
            SessionState.SetBool(Flag,true);
            EditorSceneManager.OpenScene("Assets/BelowTheSurface/Scenes/OceanTest.unity");
            EditorApplication.EnterPlaymode();
        };
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Slot()
    {
        if(!SessionState.GetBool(Flag,false))return;
        if(!Application.isBatchMode || Application.companyName!="UnchartedGuestQA")
            throw new InvalidOperationException();
        DiveDisplay.SaveSlot=-UnityEngine.Random.Range(1500000000,1800000000);
        if(DiveDisplay.HasWorld(DiveDisplay.SaveSlot))throw new InvalidOperationException("Occupied slot");
        PlayerPrefs.SetInt(DiveDisplay.SlotKey(DiveDisplay.SaveSlot)+".shelfSeed",-1499002291);
    }
    [RuntimeInitializeOnLoadMethod]
    static void Setup()
    {
        if(!SessionState.GetBool(Flag,false))return;
        SessionState.EraseBool(Flag);
        new GameObject("Coast comparison").AddComponent<CoastRenderCheck>();
    }
    Camera Lens()
    {
        var cam=new GameObject("Isolated coast camera").AddComponent<Camera>();
        cam.enabled=false;
        cam.clearFlags=CameraClearFlags.SolidColor;
        cam.backgroundColor=new Color(.7f,.04f,.69f);
        cam.aspect=16f/9;
        cam.fieldOfView=45;
        cam.cullingMask=1<<Layer;
        cam.targetTexture=new RenderTexture(Width,Height,24);
        cam.targetTexture.Create();
        return cam;
    }
    static void Read(Camera camera,Texture2D output)
    {
        var old=RenderTexture.active;
        camera.Render();
        RenderTexture.active=camera.targetTexture;
        output.ReadPixels(new Rect(0,0,Width,Height),0,0);
        output.Apply();
        RenderTexture.active=old;
    }
    void Update(){if(Time.realtimeSinceStartup>390)EditorApplication.Exit(3);}
    IEnumerator Start()
    {
        for(int i=0;i<30;i++)yield return null;
        using var terrain=new OuterIsles();
        var lens=typeof(OuterIsles).GetField("lens",Private);
        var submit=typeof(OuterIsles).GetMethod("Submit",Private);
        var paint=(Material)typeof(OuterIsles).GetField("paint",Private).GetValue(terrain);
        var block=new MaterialPropertyBlock();
        var original=Lens();
        var tiled=Lens();
        lens.SetValue(terrain,tiled);
        var a=new Texture2D(Width,Height,TextureFormat.RGBA32,false);
        var b=new Texture2D(Width,Height,TextureFormat.RGBA32,false);
        int count=0,failed=0,maxChanged=0;
        foreach(string name in CoastTileCheck.Models())
        {
            var source=CoastMesh.Load(name);
            var tiles=CoastTiles.Load(name);
            bool sky=name=="TarnPass" || name.StartsWith("Divide");
            var size=source.bounds.size;
            float span=Mathf.Max(size.x,size.y,size.z);
            var pose=Matrix4x4.TRS(Vector3.zero,Quaternion.Euler(0,37,0),new Vector3(99,85,106)/span)*
                Matrix4x4.Translate(-source.bounds.center);
            block.SetFloat("_ChartedCoast",sky?0:1);
            block.SetVector("_Island",new Vector4(sky?0:name.StartsWith("Cay")?2:-1,.5f,1,.25f));
            for(int side=0;side<2;side++)
            {
                var at=side==0?new Vector3(28,89,-96):new Vector3(-22,43,61);
                original.transform.position=tiled.transform.position=at;
                original.transform.rotation=tiled.transform.rotation=Quaternion.LookRotation(Vector3.right*(side*15)-at);
                var draw=new RenderParams(paint){camera=original,layer=Layer,matProps=block,receiveShadows=false,
                    shadowCastingMode=ShadowCastingMode.Off,lightProbeUsage=LightProbeUsage.Off};
                Graphics.RenderMesh(draw,source,0,pose);
                draw.camera=tiled;
                submit.Invoke(terrain,new object[]{draw,tiles,pose,sky});
                Read(original,a);
                Read(tiled,b);
                var before=a.GetRawTextureData<Color32>();
                var after=b.GetRawTextureData<Color32>();
                int changed=0,covered=0;
                for(int i=0;i<before.Length;i++)
                {
                    var x=before[i];var y=after[i];
                    if(!x.Equals(before[0]))covered++;
                    if(Math.Abs(x.r-y.r)>8 || Math.Abs(x.g-y.g)>8 || Math.Abs(x.b-y.b)>8)changed++;
                }
                maxChanged=Math.Max(maxChanged,changed);
                bool bad=covered<300 || changed>before.Length/1000;
                if(bad || side==0 && (name=="Cay50" || name=="TarnPass" || name=="Crown1" || name=="Folded0"))
                {
                    string id="Paired"+name+"_"+side;
                    File.WriteAllBytes(id+"A.png",a.EncodeToPNG());
                    File.WriteAllBytes(id+"B.png",b.EncodeToPNG());
                }
                if(bad){Debug.LogError($"COAST IMAGE FAIL {name} side={side} coverage={covered} differences={changed}");failed++;}
                count++;
                yield return null;
            }
        }
        foreach(var camera in new[]{original,tiled})
        {
            var tex=camera.targetTexture;
            camera.targetTexture=null;
            tex.Release();
            Destroy(tex);
            Destroy(camera.gameObject);
        }
        Destroy(a);Destroy(b);
        Debug.Log($"COAST IMAGES frames={count} maxChanged={maxChanged} failed={failed}");
        EditorApplication.Exit(failed>0?1:0);
    }
}
#endif

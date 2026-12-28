#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using Patch=BelowTheSurface.Ocean.BiomeCatalog.Patch;

// Scratch-only comparison of the batches that survive actual culling.
// Both revisions use the same seed, camera, quality and draw range.
public sealed class GardenSurvey : MonoBehaviour
{
    const string Flag="GardenSurvey.Isolated";
    const int Seed=-1499002291;
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static object Read(object o,string name)=>o.GetType().GetField(name,Hidden).GetValue(o);
    static object Call(object o,string name,params object[] a)=>o.GetType().GetMethod(name,Hidden).Invoke(o,a);
    public static void Run()
    {
        if(!Application.isBatchMode || PlayerSettings.companyName!="UnchartedGuestQA")
            throw new InvalidOperationException("Requires isolated test project");
        EditorApplication.delayCall+=()=>EditorApplication.delayCall+=()=>
        {
            SessionState.SetBool(Flag,true);
            EditorSceneManager.OpenScene("Assets/BelowTheSurface/Scenes/OceanTest.unity");
            EditorApplication.EnterPlaymode();
        };
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        if(!SessionState.GetBool(Flag,false))return;
        if(!Application.isBatchMode || Application.companyName!="UnchartedGuestQA")throw new InvalidOperationException();
        DiveDisplay.SaveSlot=-UnityEngine.Random.Range(1100000000,1400000000);
        if(DiveDisplay.HasWorld(DiveDisplay.SaveSlot))throw new InvalidOperationException();
        PlayerPrefs.SetInt(DiveDisplay.SlotKey(DiveDisplay.SaveSlot)+".shelfSeed",Seed);
    }
    [RuntimeInitializeOnLoadMethod]
    static void Begin()
    {
        if(!SessionState.GetBool(Flag,false))return;
        SessionState.EraseBool(Flag);
        new GameObject("Garden survey").AddComponent<GardenSurvey>();
    }

    void Update(){if(Time.realtimeSinceStartup>400)EditorApplication.Exit(3);}
    IEnumerator Start()
    {
        var routine=Survey();
        while(true)
        {
            try { if(!routine.MoveNext())break; }
            catch(Exception e){Debug.LogException(e);EditorApplication.Exit(2);yield break;}
            yield return routine.Current;
        }
    }
    IEnumerator Survey()
    {
        QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;
        for(int i=0;i<45;i++)yield return null;
        var session=FindAnyObjectByType<CoopSession>();
        var motor=FindAnyObjectByType<BoatTestPlayer>();
        var profile=motor.GetComponent<FishingProfile>();
        var sea=OceanRenderer.Active;
        var scene=FindAnyObjectByType<UnderwaterEnvironment>();
        if(!profile.AtHarbor || !sea || sea.FloorSeed!=Seed)throw new Exception("Expected test map");
        var floor=sea.GetComponent<Seafloor>();
        var host=((IDictionary)Read(session,"peers"))[1];
        Call(session,"LeavePier",Read(session,"primary"));Call(session,"SetSail",host);
        Physics.SyncTransforms();
        if(profile.AtHarbor)throw new Exception("Moored");
        scene.SetHour(sea,14.2f);sea.ClimateOverrides=66;sea.SetGale(false);
        var camera=Camera.main;
        var rt=new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        rt.Create();camera.enabled=false;camera.targetTexture=rt;camera.aspect=16f/9;
        var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);
        var argv=Environment.GetCommandLineArgs();
        var path=argv[Array.IndexOf(argv,"-garden")+1];
        Directory.CreateDirectory(path);
        var near=(Dictionary<Patch,List<Matrix4x4>>)Read(floor,"batches");
        var far=(Dictionary<Patch,List<Matrix4x4>>)Read(floor,"distant");
        var lod=(Dictionary<Patch,Mesh>)Read(floor,"lod");
        var mid=floor.GetType().GetField("middle",Hidden)?.GetValue(floor) as Dictionary<Patch,List<Matrix4x4>>;
        var models=floor.GetType().GetField("midModels",Hidden)?.GetValue(floor) as Dictionary<Patch,Mesh>;
        if(mid!=null && (models==null || new HashSet<Mesh>(models.Values).Count!=67))throw new Exception("Missing intermediate garden shapes");
        var display=DiveDisplay.Active;
        // The normal launch hook skips batch mode.
        if(!display)display=new GameObject("Scratch quality settings").AddComponent<DiveDisplay>();
        int quality=display.GraphicsQuality;
        bool shadows=display.GraphicsShadows;
        var locations=new List<Vector3>();
        var marks=new List<Vector3>();
        int count=0;
        for(int j=0;j<360 && count<5;j++)
        {
            var dir=Quaternion.Euler(0,137.508f*j,0)*Vector3.forward;
            Vector3 pos=dir*(26+j*.54f);
            if(count==0)pos=new Vector3(-17.65f,0,35.42f);
            pos.y=Seafloor.Height(pos);
            if(!float.IsFinite(pos.y) || pos.y>profile.SeaLevel-5 || pos.y<profile.SeaLevel-23)continue;
            var target=pos+dir*6.4f;
            target.y=Seafloor.Height(target);
            if(!float.IsFinite(target.y) || Mathf.Abs(target.y-pos.y)>3.8f)continue;
            locations.Add(pos+Vector3.up*2.7f);marks.Add(target+Vector3.up*.8f);count++;
        }
        if(count<5)throw new Exception("Too few sites");
        motor.ServerControlled=true;
        for(int q=0;q<3;q++)
        {
            display.SetGraphics(q,q>0);
            long faces=0;
            int close=0,outer=0,medium=0;
            for(int i=0;i<count;i++)
            {
                var at=locations[i];
                motor.RestoreMotion(at-Vector3.up*1.35f,Vector3.zero,0,1,1,null);
                motor.SetNetworkState(true,false,0);
                motor.GetComponent<PlayerVitals>().ApplyNetworkState(100,profile.SeaLevel-at.y);
                for(int f=0;f<65;f++)
                {
                    camera.transform.position=at;camera.transform.LookAt(marks[i]);
                    // A remote camera should not see the player's gloves inside its lens.
                    foreach(var part in motor.GetComponentsInChildren<Renderer>())part.forceRenderingOff=true;
                    // A disabled camera has no normal late frame. Submit this lens explicitly.
                    floor.DrawFor(camera);
                    if((int)Read(floor,"quality")!=q)throw new Exception("Quality mismatch");
                    camera.Render();
                    if(f>=57)
                    {
                        foreach(var x in near){close+=x.Value.Count;faces+=(long)x.Key.mesh.GetIndexCount(0)/3*x.Value.Count;}
                        if(mid!=null)foreach(var x in mid){medium+=x.Value.Count;faces+=(long)models[x.Key].GetIndexCount(0)/3*x.Value.Count;}
                        foreach(var x in far){outer+=x.Value.Count;faces+=(long)lod[x.Key].GetIndexCount(0)/3*x.Value.Count;}
                    }
                    yield return null;
                }
                var old=RenderTexture.active;RenderTexture.active=rt;
                tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply(false);RenderTexture.active=old;
                File.WriteAllBytes($"{path}/{q}-{i}.png",tex.EncodeToPNG());
                Debug.Log($"GARDEN SITE {q} {i} {at} {marks[i]}");
            }
            Debug.Log($"GARDEN COST {q} near={close} middle={medium} far={outer} triangles={faces} views={8*count}");
            if(mid!=null && medium==0)throw new Exception("No intermediate models drawn");
            if(close+outer==0)throw new Exception("No visible beds");
        }
        display.SetGraphics(quality,shadows);
        camera.targetTexture=null;
        rt.Release();
        Debug.Log("GARDEN PASS");
        EditorApplication.Exit(0);
    }
}
#endif

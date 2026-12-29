#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using BelowTheSurface.Boats;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;

// Run with -batchmode -force-d3d11 -diveStudy -executeMethod HelmArtCheck.Run
// in the isolated graphics clone. Capture the live, refitted OceanTest boat.
[DefaultExecutionOrder(31300)]
public sealed class HelmArtCheck : MonoBehaviour
{
    const string Key="FleetArtProbe";
    public static void Run()
    {
        if(!Application.isBatchMode || PlayerSettings.companyName!="UnchartedIsolatedQA")
            throw new InvalidOperationException("Use a scratch graphics clone");
        SessionState.SetBool(Key,true);
        EditorSceneManager.OpenScene("Assets/BelowTheSurface/Scenes/OceanTest.unity");
        EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Isolate()
    {
        if(SessionState.GetBool(Key,false))DiveDisplay.SaveSlot=-1-(Guid.NewGuid().GetHashCode()&0x3fffffff);
    }
    [RuntimeInitializeOnLoadMethod]
    static void Init()
    {
        if(!SessionState.GetBool(Key,false))return;
        SessionState.EraseBool(Key);
        new GameObject("Helm review").AddComponent<HelmArtCheck>();
    }
    const BindingFlags F=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static object Read(object obj,string field)=>obj.GetType().GetField(field,F).GetValue(obj);
    static object Call(object obj,string method,params object[] args)=>obj.GetType().GetMethod(method,F).Invoke(obj,args);
    int frames,fail;
    void Update(){if(++frames>1100)EditorApplication.Exit(3);}
    void Check(bool ok,string what)
    {
        if(ok)return;
        fail++;
        Debug.LogError("HELM FAIL "+what);
    }
    IEnumerator Start()
    {
        Directory.CreateDirectory("HelmArt");
        if(!DiveDisplay.Active)new GameObject("Fleet review").AddComponent<DiveDisplay>();
        for(int i=0;i<10;i++)yield return null;
        Time.captureDeltaTime=1f/30;
        var session=FindAnyObjectByType<CoopSession>();
        bool loops=Environment.GetCommandLineArgs().Contains("-helmLoops");
        var peer=((IDictionary)Read(session,"peers"))[1];
        var crewRig=Call(session,"CrewFor",0);
        Call(session,"LeavePier",crewRig);
        Call(session,"SetSail",peer);
        Physics.SyncTransforms();
        for(int i=0;i<6;i++)yield return null;
        var motor=Camera.main.GetComponentInParent<BoatTestPlayer>();
        if(!motor)motor=FindAnyObjectByType<FishingProfile>().GetComponent<BoatTestPlayer>();
        var avatar=motor.GetComponent<FirstPersonBodyVisuals>();
        var boat=motor.GetComponent<FishingProfile>().Boat;
        Transform hull=boat.transform;
        var body=boat.GetComponent<Rigidbody>();
        FindAnyObjectByType<UnderwaterEnvironment>().SetHour(OceanRenderer.Active,15.6f);
        if(loops)OceanRenderer.Active.SetGale(false);
        session.enabled=false;
        motor.ServerControlled=true;
        var cam=Camera.main;
        var rt=new RenderTexture(1360,800,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        void Picture(string name,Vector3 from,Vector3 to,float angle,bool show=true)
        {
            var c=cam.transform;
            var position=c.position;
            var rotation=c.rotation;
            float oldFov=cam.fieldOfView;
            var parts=motor.GetComponentsInChildren<Renderer>().Where(x=>x.enabled).ToArray();
            if(!show)foreach(var part in parts)part.enabled=false;
            var previous=RenderTexture.active;
            cam.fieldOfView=angle;
            c.position=hull.TransformPoint(from);
            c.LookAt(hull.TransformPoint(to),hull.up);
            if(avatar.ThirdPerson)Call(avatar,"UpdateOverlapFade");
            cam.targetTexture=rt;
            cam.Render();
            RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
            tex.Apply();
            File.WriteAllBytes("HelmArt/"+name+".png",tex.EncodeToPNG());
            RenderTexture.active=previous;
            cam.targetTexture=null;
            c.SetPositionAndRotation(position,rotation);
            cam.fieldOfView=oldFov;
            if(!show)foreach(var part in parts)part.enabled=true;
        }
        for(int tier=1;tier<=BoatPrefab.HullCount;tier++)
        {
            if(tier>1)Check(boat.TryUpgradeHull(tier),"upgrade "+tier);
            if(loops && tier!=1 && tier!=3 && tier!=BoatPrefab.HullCount)continue;
            foreach(int crew in tier<3 ? new[]{2,6,1} : new[]{6})
            {
                if(loops && tier==1 && crew!=2)continue;
                boat.FitCrew(crew);
                Call(crewRig,"Display",Read(peer,"Diver"),false,true);
                bool wide=tier<3 && crew>=3;
                Check(boat.Expanded==wide && boat.GetComponent<Rigidbody>()==body,"unchanged root "+tier);
                string tag=BoatPrefab.HullName(tier)+(wide?"Expanded":"");
                Check(boat.RiggingSource.GetComponent<MeshFilter>().sharedMesh.name.Contains(tag+"_LOD0"),"fit "+tag);
                if(crew==1)continue;
                boat.Driver=1;
                boat.Storage.deckLit=true;
                boat.Storage.floodLit=tier>=3;
                boat.Throttle=1;
                motor.HelmBoat=boat;
                motor.RestoreMotion(hull.TransformPoint(boat.HelmSeat),Vector3.zero,0,0,10,body);
                motor.RestoreLook(Quaternion.Euler(0,body.rotation.eulerAngles.y,0),26);
                motor.SetNetworkState(false,true,0);
                motor.CorrectOwner();
                motor.HoldWheel();
                if(loops)
                {
                    // A regular cadence and the actual eye socket let us inspect
                    // the entire dip, catch and release without cutting cameras.
                    foreach(var sign in hull.GetComponentsInChildren<Canvas>())sign.enabled=false;
                    const int count=36;
                    for(int frame=-6;frame<count;frame++)
                    {
                        float t=Mathf.Max(frame,0)/(float)count;
                        boat.Stroke=t;
                        boat.Rudder=(tier==1 ? .21f : .9f)*Mathf.Sin(2*Mathf.PI*t);
                        yield return null;
                        if(frame<0)continue;
                        var eye=hull.InverseTransformPoint(cam.transform.position);
                        Picture($"{tag}-Loop{frame+1:00}",eye,eye+new Vector3(0,-.54f,1),80);
                    }
                    Debug.Log($"HELM LOOP {tag} {count} captured at 30 fps");
                    motor.HelmBoat=null;
                    boat.Driver=0;
                    continue;
                }
                float maxGap=0;
                for(int frame=0; frame<12; frame++)
                {
                    boat.Stroke=frame/12f;
                    boat.Rudder=Mathf.Sin(Mathf.PI*2*boat.Stroke);
                    yield return null;
                    for(int side=-1;side<=1;side+=2)
                    {
                        Check(boat.HelmHand(side,out var target,out _),"grip "+tag);
                        var arm=Read(avatar,side<0?"left":"right");
                        var glove=(Transform)Read(arm,"glove");
                        float scale=(float)Read(avatar,"bodyScale");
                        Vector3 palm=glove.position+glove.rotation*(new Vector3(-side*.027f,-.105f,.004f)*scale);
                        if(frame>0)maxGap=Mathf.Max(maxGap,Vector3.Distance(palm,target));
                    }
                    if(frame==3 || frame==8 && (tier<4 || tier==10 || tier==18))
                        Picture(tag+"-Hands"+frame,hull.InverseTransformPoint(cam.transform.position),boat.HelmGrip,72);
                }
                Debug.Log($"HELM {tag} palm gap {maxGap:F3} m");
                Check(maxGap<.054f,"reach "+tag);
                Check(hull.GetComponentsInChildren<LODGroup>().Count(x=>x.name=="Rocker")== (tier<3 ? 1 : 2),"electrical "+tag);
                var sw=hull.InverseTransformPoint(boat.SwitchPoint(false));
                Picture(tag+"-Panel",sw+(tier>=3 ? new Vector3(.86f,.32f,.04f) : new Vector3(.15f,.22f,-.71f)),sw,46,false);
                Picture(tag+"-Bridge",new(.71f,1.6f,-.41f),boat.HelmGrip,48,false);
                foreach(bool rescue in new[]{false,true})
                {
                    var hub=hull.InverseTransformPoint(hull.Find((rescue?"Starboard rescue winch":"Port anchor")+"/Windlass").position);
                    Picture(tag+(rescue?"-Rescue":"-Windlass"),hub+new Vector3(rescue?-.95f:.95f,.37f,-.44f),hub,39,false);
                }
                if(tier<3)
                {
                    Picture(tag+"-Deck",new(3,6,-4),new(0,.3f,0),45,false);
                    Picture(tag+"-Side",new(-6,2,4),new(0,.39f,.19f),45,false);
                }
                avatar.ThirdPerson=true;
                var hood=motor.transform.Find("First Person Body/Harness/Hood").GetComponent<Renderer>();
                var mode=hood.shadowCastingMode;
                hood.enabled=true;
                hood.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
                yield return null;
                Picture(tag+"-Driver",tag=="Redshift" ? new(1.21f,1.63f,1.69f) : new(2,1.75f,2.07f),
                    new(boat.HelmGrip.x,.9f,.83f),43);
                avatar.ThirdPerson=false;
                hood.shadowCastingMode=mode;
                motor.HelmBoat=null;
                boat.Driver=0;
                if(tier<3)
                {
                    var wet=(float[])Read(boat,"sprayStart");
                    Debug.Log($"HELM {tag} last blade entries {wet[0]:F3} {wet[1]:F3}");
                    for(int frame=0;frame<17;frame++)yield return null;
                    foreach(var sweep in (Transform[])Read(boat,"sweep"))
                    {
                        var end=hull.InverseTransformPoint(sweep.TransformPoint(Vector3.left*(wide?1.95f:1.68f)));
                        Check(end.z>2 && Mathf.Abs(end.x)>boat.SkiffWidth,"stowed clear "+tag);
                    }
                    Picture(tag+"-Stowed",new(3,6,-4),new(0,.3f,0),45,false);
                }
            }
        }
        Destroy(tex);
        rt.Release();
        Debug.Log("HELM ART DONE "+fail+" failed");
        EditorApplication.Exit(fail==0 ? 0 : 1);
    }
}
#endif

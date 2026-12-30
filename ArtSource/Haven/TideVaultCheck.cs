#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using BelowTheSurface.Player;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Multiplayer;

// Install alongside HousingCheck only in a scratch copy. Route -vault through VaultRun.
public partial class HousingCheck
{
    void CheckPanel(object craft,Transform hull)
    {
        var names=new[]{"depth","speed","vertical","rate","battery","integrity"};
        var old=names.Select(n=>(float)Get(craft,n)).ToArray();
        var setting=new[]{24f,6.4f,-2.98f,43f,0f,75f};
        Transform Handle(string name)=>(Transform)Get(session,name);
        for(int i=0;i<names.Length;i++)Set(craft,names[i],setting[i]);
        Call(session,"PosePanel",craft);
        void Read(string title,float degrees)
        {
            var needle=Handle(title+"Needle");
            Check(needle && Quaternion.Angle(needle.localRotation,Quaternion.Euler(0,0,degrees))<.08f,title+" calibrated");
        }
        Read("depth",0);Read("charge",135);Read("speed",-135);Read("plane",135);Read("state",-67.5f);
        Check(Quaternion.Angle(Handle("throttleGrip").localRotation,Handle("trimGrip").localRotation)>33,"independent helm controls");
        VaultFrame("Instruments",hull.TransformPoint(0,.084f,.087f),hull.TransformPoint(0,-.047f,1.07f),52);
        Set(craft,"depth",48f);Set(craft,"speed",-2.816f);Set(craft,"vertical",2.98f);
        Set(craft,"rate",-43f);Set(craft,"battery",100f);Set(craft,"integrity",0f);
        Call(session,"PosePanel",craft);
        Read("depth",-135);Read("charge",-135);Read("speed",135);Read("plane",-135);Read("state",135);
        VaultFrame("InstrumentsReturn",hull.TransformPoint(0,.084f,.087f),hull.TransformPoint(0,-.047f,1.07f),52);
        for(int i=0;i<names.Length;i++)Set(craft,names[i],old[i]);
        Call(session,"PosePanel",craft);
        Read("depth",135-270*old[0]/48);
        Read("charge",135-270*old[4]/100);
    }
    void CheckPelicanShell(Transform hull)
    {
        // The water cutout follows the glass/interior, not propulsion, float or collision envelope.
        Check(CoopSession.PelicanAirLocal(new Vector3(0,.646f,.123f)) &&
            CoopSession.PelicanAirLocal(new Vector3(-.712f,.646f,-.971f)) &&
            CoopSession.PelicanAirLocal(new Vector3(0,0,1.9f)) &&
            !CoopSession.PelicanAirLocal(new Vector3(0,0,1.96f)) &&
            !CoopSession.PelicanAirLocal(new Vector3(1.65f,0,0)) &&
            !CoopSession.PelicanAirLocal(new Vector3(0,0,-3.8f)),
            "Pelican air covers seats and bow, excludes ocean and exterior machinery");
        Check(Shader.GetGlobalVector("_BTS_PelicanAir")==CoopSession.PelicanAirShape &&
            Shader.GetGlobalVector("_BTS_PelicanTail")==CoopSession.PelicanAirTail &&
            (Shader.GetGlobalMatrix("_BTS_ToPelican").MultiplyPoint3x4(hull.position)).magnitude<.001f,
            "Pelican shader cutout follows current rendered pose");
        foreach(var name in new[]{"BelowTheSurface/StylizedOcean","BelowTheSurface/Plankton","BelowTheSurface/Saltglass"})
        {
            var shader=Shader.Find(name);
            Check(shader && !ShaderUtil.ShaderHasError(shader),"dry hull shader "+name);
        }
        foreach(var part in hull.GetComponentsInChildren<MeshFilter>())
        {
            var mesh=part.sharedMesh;
            using var read=MeshUtility.AcquireReadOnlyMeshData(mesh);
            using var points=new Unity.Collections.NativeArray<Vector3>(mesh.vertexCount,Unity.Collections.Allocator.Temp);
            read[0].GetVertices(points);
            var local=hull.worldToLocalMatrix*part.transform.localToWorldMatrix;
            int missed=0;
            var example=Vector3.zero;
            for(int j=0;j<points.Length;j++)
            {
                var p=local.MultiplyPoint3x4(points[j]);
                bool covered=false;
                foreach(var band in CoopSession.PelicanVolumes)
                    if((p-(Vector3)band).sqrMagnitude<=band.w*band.w){covered=true;break;}
                if(!covered){example=p;missed++;}
            }
            Check(missed==0,$"hull coverage {part.name}, {missed}/{points.Length} missed incl. {example}");
        }
        var start=hull.position+Vector3.up*453;
        var end=start+Vector3.forward*.64f;
        var probe=new GameObject("Steel messenger wire");
        var hit=probe.AddComponent<SphereCollider>();
        hit.radius=.011f;
        probe.transform.position=start+new Vector3(3.065f,0,-1.58f);
        Physics.SyncTransforms();
        Check(CoopSession.SweepPelican(start,0,start,0) && CoopSession.SweepPelican(end,0,end,0),"clear at either end");
        Check(!CoopSession.SweepPelican(start,0,end,0),"swept plane clips thin wire");
        hit.isTrigger=true;
        Check(CoopSession.SweepPelican(start,0,end,0),"ignore trigger zone");
        hit.isTrigger=false;
        probe.transform.position=start+new Vector3(0,.84f,-4.31f);
        Physics.SyncTransforms();
        Check(!CoopSession.SweepPelican(start,0,start,4.3f),"screw guard in turn");
        probe.transform.position=start+new Vector3(0,2.61f,-2.24f);
        Physics.SyncTransforms();
        Check(!CoopSession.SweepPelican(start,0,start,0),"antenna clearance");
        probe.SetActive(false);
        Destroy(probe);
    }

    // Stage the two earlier exposures in the game's own dive scene. Only the
    // scratch editor renders these plates. No live player or album is sampled.
    void Negative(Vector3 origin,bool cart)
    {
        if(!Environment.GetCommandLineArgs().Contains("-printNegatives"))return;
        var actor=new GameObject("Oilskin on the earlier roll").transform;
        var camera=Get(Get(session,cart?"cut":"wreckArt"),"camera");
        var device=(Transform)Get(camera,"body");
        var deck=(Transform)Get(camera,"receiver");
        var surfaces=deck.GetComponentsInChildren<MeshRenderer>(true);
        var saved=new MaterialPropertyBlock[surfaces.Length];
        bool wasLive=device.gameObject.activeSelf;
        device.gameObject.SetActive(false);
        try
        {
            var load=typeof(CoopSession).GetMethod("Haven",BindingFlags.NonPublic|BindingFlags.Static);
            Transform Part(string name,Vector3 pos)
            {
                var art=(Transform)load.Invoke(null,new object[]{"MarineMorrow"+name,actor,pos,1f,false});
                var props=new MaterialPropertyBlock();
                foreach(var mesh in art.GetComponentsInChildren<MeshRenderer>())
                {
                    mesh.GetPropertyBlock(props);
                    props.SetVector("_Petrel",new Vector4(origin.x,origin.y,origin.z,14));
                    mesh.SetPropertyBlock(props);
                }
                return art;
            }
            Part("Suit",Vector3.zero);
            var hood=Part("Hood",new Vector3(.038f,.76f,-.17f));
            hood.localRotation=Quaternion.Euler(-17,164,14);
            Part("Hose",new Vector3(.26f,.92f,-.13f));
            Vector3 hip=origin+(cart?new Vector3(7.843f,-.007f,-.22f):new Vector3(.94f,-.115f,-.514f));
            actor.SetPositionAndRotation(hip,Quaternion.Euler(cart?0:7.3f,cart?105:119,0));
            var spot=new GameObject("Last flash").AddComponent<Light>();
            spot.transform.SetParent(actor,false);
            spot.transform.position=hip+(cart?new Vector3(-.177f,1.52f,-.967f):new Vector3(.088f,1.46f,.418f));
            spot.color=new Color(1,.519f,.236f);
            spot.range=2.28f;spot.intensity=1.31f;
            for(int i=0;i<surfaces.Length;i++)
            {
                var r=surfaces[i];
                r.GetPropertyBlock(saved[i]=new MaterialPropertyBlock());
                var mask=new MaterialPropertyBlock();
                r.GetPropertyBlock(mask);
                mask.SetVector("_BTS_CameraSeat",new Vector4(hip.x-.147f,hip.y+.067f,hip.z,2.17f));
                r.SetPropertyBlock(mask);
            }
            if(cart)
            {
                VaultFrame("Gannet08",origin+new Vector3(5.91f,.91f,.62f),origin+new Vector3(8.16f,.862f,-.34f),52);
            }
            else
            {
                VaultFrame("Petrel12",origin+new Vector3(-.734f,.43f,-2.32f),origin+new Vector3(.315f,.878f,-.12f),53);
            }
        }
        finally
        {
            device.gameObject.SetActive(wasLive);
            for(int i=0;i<surfaces.Length;i++)if(saved[i]!=null)surfaces[i].SetPropertyBlock(saved[i]);
            actor.gameObject.SetActive(false);
            Destroy(actor.gameObject);
        }
    }

    void VaultFrame(string label,Vector3 from,Vector3 to,float fov=63)
    {
        var old=cam.transform;
        var pose=(old.position,old.rotation,cam.fieldOfView,cam.aspect,cam.targetTexture);
        cam.targetTexture=rt;
        cam.aspect=16f/9;
        old.position=from;
        old.LookAt(to);
        cam.fieldOfView=fov;
        var water=FindAnyObjectByType<UnderwaterEnvironment>();
        if(water)Call(water,"LateUpdate");
        var bottom=FindAnyObjectByType<Seafloor>();
        if(bottom)Call(bottom,"LateUpdate");
        var live=Get(session,"surveyView");
        if(live!=null && book.petrel?.survey!=null)Call(live,"Update",book.petrel.survey,old,true);
        cam.Render();
        var prev=RenderTexture.active;
        RenderTexture.active=rt;
        var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
        System.IO.File.WriteAllBytes("Vault"+label+".png",tex.EncodeToPNG());
        RenderTexture.active=prev;Destroy(tex);
        old.SetPositionAndRotation(pose.position,pose.rotation);
        cam.fieldOfView=pose.fieldOfView;cam.aspect=pose.aspect;cam.targetTexture=pose.targetTexture;
    }

    // Pose the local diver as a spectator would see it, with both helmet and chest visible.
    void ReviewDiver(BoatTestPlayer h)
    {
        var rig=h.GetComponent<FirstPersonBodyVisuals>();
        var old=rig.ThirdPerson;
        rig.ThirdPerson=true;
        var lens=Camera.main;
        bool managed=lens && lens.enabled;
        if(managed)lens.enabled=false;
        Set(rig,"swim",h.RaftSeat?0f:1f);
        Call(rig,"LateUpdate");
        foreach(var r in (Renderer[])Get(rig,"suitRenderers"))
        {
            r.enabled=true;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
            r.sharedMaterial=(Material)Get(rig,"bodyFinish");
        }
        if(managed)lens.enabled=true;
        rig.ThirdPerson=old;
    }
    void EquipmentIcon()
    {
        var holder=new GameObject("Item photography");
        holder.transform.position=new Vector3(0,850,0);
        CoopSession.SoundingPart("Pod",holder.transform,Vector3.zero);
        CoopSession.SoundingPart("Rotor",holder.transform,new Vector3(0,0,-.039f));
        CoopSession.SoundingPart("Needle",holder.transform,new Vector3(0,.159f,-.087f)).localScale=Vector3.one*.65f;
        var camera=new GameObject("Pack").AddComponent<Camera>();
        camera.transform.position=holder.transform.position+new Vector3(.67f,.54f,-.86f);
        camera.transform.LookAt(holder.transform.position+Vector3.forward*.04f);
        camera.orthographic=true;camera.orthographicSize=.29f;
        camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.clear;
        camera.nearClipPlane=.05f;camera.farClipPlane=2;
        camera.allowHDR=false;
        var image=RenderTexture.GetTemporary(384,384,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);
        var previous=RenderTexture.active;
        camera.targetTexture=image;
        camera.Render();
        RenderTexture.active=image;
        var pixels=new Texture2D(384,384,TextureFormat.RGBA32,false);
        pixels.ReadPixels(new Rect(0,0,384,384),0,0);pixels.Apply();
        System.IO.File.WriteAllBytes("Breakwater.png",pixels.EncodeToPNG());
        camera.targetTexture=null;
        RenderTexture.active=previous;
        RenderTexture.ReleaseTemporary(image);
        Destroy(pixels);Destroy(camera.gameObject);Destroy(holder);
    }

    void PassageTrials(OceanRenderer sea,Vector3 center)
    {
        var catalog=OceanEvents.Load();
        center.y=sea.Settings.waterLevel-3.8f;
        var rust=catalog.Find(Passages.Bloom);
        var e=new OceanEvent{id=rust.id,serial=15,band=0,season=2,center=center,start=100,seconds=rust.duration,sites=Array.Empty<Vector3>()};
        Check(catalog.passages.Length==3 && rust.fish==12 && !Passages.Swimming(e,108) && Passages.Swimming(e,110),"warning before rust swimmers");
        var f=new FishCatch{price=500,length=.65f};
        Check(!Passages.Stamp(ref f,e,rust,108,center,1) && !Passages.Stamp(ref f,e,rust,118,center,0)
            && !Passages.Stamp(ref f,e,rust,118,center+Vector3.forward*17,1) && f.price==500,"no bonus early, ordinary or out of bounds");
        Check(Passages.Stamp(ref f,e,rust,118,center,1) && f.price==700 && !Passages.Stamp(ref f,e,rust,120,center,1),"one premium per catch");
        var copy=JsonUtility.FromJson<FishCatch>(JsonUtility.ToJson(f));
        Check(copy.SalePrice==700 && copy.passage==2 && copy.fishingSeason==3,"autumn catch retains value");
        p.NoteSpecimen(copy);
        var frame=new WorldState{boatRotation=Quaternion.identity,tide=e,dive=new CoopSession.DiveState{pearls=Array.Empty<Vector3>()},
            divers=new[]{new DiverPose{id=1,health=100,oxygen=85}},fish=Array.Empty<FishSchool.FishPose>(),drops=Array.Empty<FishSchool.DropPose>()};
        byte[] bytes=SteamWorld.Encode(frame);
        var late=SteamWorld.Decode(bytes,bytes.Length).tide;
        Check(late.id==e.id && late.season==e.season && late.start==100 && late.center==center,"late join retains autumn");
        frame.tide.season=4;
        bool rejected=false;
        try{bytes=SteamWorld.Encode(frame);SteamWorld.Decode(bytes,bytes.Length);}catch(System.IO.InvalidDataException){rejected=true;}
        Check(rejected,"invalid season rejected");
        var summer=new PelagicClimate(sea.FloorSeed,0,.3f,810);
        var autumn=new PelagicClimate(sea.FloorSeed,summer.remaining+.25f,.3f,810);
        Check(summer.season==1 && autumn.season==2 && autumn.remaining>809 && autumn.autumn<.01f,"gradual seasonal switch");
        var points=Enumerable.Range(0,4).Select(i=>Passages.Trail(i,1,1,8)).ToArray();
        Check(points.Distinct().Count()==4 && points.All(pt=>pt.magnitude<12),"four compact routes");
        var crown=catalog.Find(Passages.Eclipse);
        var pale=e;pale.id=crown.id;pale.seconds=crown.duration;
        var halo=new FishCatch{price=200};
        Check(!Passages.Stamp(ref halo,pale,crown,123,center,1),"crown needs moonlight");
        halo.bloodMoon=true;
        Check(Passages.Stamp(ref halo,pale,crown,123,center,1) && halo.passage==3 && halo.price==220,"unique crown");
        p.NoteSpecimen(halo);
        Check((book.tideStamps&52)==52,"three almanac entries");
        var swirl=catalog.Find(Passages.Spiral);
        var eddy=e;eddy.id=swirl.id;eddy.seconds=swirl.duration;
        var at=center+Vector3.right*9;
        var pull=Passages.Stream(eddy,swirl,124,at);
        Check(pull.z>1 && pull.x<0 && pull.magnitude<1.21f && pull.y==0,"capped horizontal whirl");
        Check(Passages.Stream(eddy,swirl,107,at)==Vector3.zero && Passages.Stream(eddy,swirl,172,at)==Vector3.zero &&
            Passages.Stream(eddy,swirl,123,center)==Vector3.zero && Passages.Stream(eddy,swirl,123,at-Vector3.up*9)==Vector3.zero,"no force before, after, at core or deep");
        sea.eddy=eddy;sea.eddySize=swirl.radius;
        Check(sea.HullFactor(at,-Vector3.forward,124) is >=.76f and <.95f && sea.HullFactor(at,Vector3.forward,124)==1 &&
            sea.HullFactor(at,-Vector3.forward,172)==1,"hull only slows underway and recovers");
        sea.eddy=default;
        Check(Passages.Turn(-Vector3.forward,Vector3.forward)=="swim straight" &&
            Passages.Turn(Vector3.right,Vector3.forward)=="swim left","escape directions");
        for(int i=0;i<12;i++)at+=(Vector3.right*2+Passages.Stream(eddy,swirl,124+i,at))*.5f;
        Check((at-center).magnitude>swirl.radius,"swimmer escapes");
        var view=center+new Vector3(1,14,-23);
        var ice=new Vector3(center.x,14,center.z);
        frame.tide=default;
        frame.packIce=ice;
        bytes=SteamWorld.Encode(frame);
        Check(SteamWorld.Decode(bytes,bytes.Length).packIce==ice && !WinterLead.Valid(ice+Vector3.up),"ice for joining diver and invalid size rejected");
        bool leads=true;
        int blocked=0;
        for(int x=-15;x<=15;x++)
            for(int z=-15;z<=15;z++)
            {
                var position=center+new Vector3(x,0,z);
                if(WinterLead.Edge(ice,position)>=0)continue;
                blocked++;
                var exit=WinterLead.Opening(ice,position);
                if(WinterLead.Edge(ice,exit)<=0 || (exit-position).magnitude>9.4f)leads=false;
            }
        Check(leads && blocked>450,"safe ice exits across plate");
        Check(WinterLead.Edge(ice,center)>0 && WinterLead.Edge(ice,center+new Vector3(8,0,2))>0 &&
            WinterLead.Edge(ice,center+new Vector3(-8,0,2))>0 && WinterLead.Edge(ice,center-Vector3.forward*13)>0,"three open leads and south channel");
        var inside=center+Vector3.forward*7;
        Check(WinterLead.Limit(ice,inside,Vector3.up*6,center.y+1).y is >.73f and <.75f &&
            WinterLead.Limit(ice,center,Vector3.up*6,center.y+1).y==6,"stops under plate and surfaces in hole");
        Check(WinterLead.Limit(ice,center+Vector3.forward*2.7f,Vector3.forward*.94f,center.y).z==0 &&
            WinterLead.Limit(ice,center+Vector3.forward*3,Vector3.forward*.5f,center.y+1).z>.48f,"dive beneath ice lip");
        sea.packIce=ice;
        byte weather=sea.ClimateOverrides;
        sea.ClimateOverrides=68;
        Call(sea,"PublishClimate");
        Call(sea,"LateUpdate");
        VaultFrame("Winter",view,center+Vector3.up*3,55);
        VaultFrame("Lead",center+new Vector3(.35f,-1.64f,-.9f),center+new Vector3(1.3f,3.58f,4.61f),72);
        var anchor=p.Boat.transform.position;
        Check(!(bool)Call(session,"CanFreeze",sea,anchor,true),"never form ice around a work boat");
        sea.packIce=new Vector3(anchor.x,14,anchor.z);
        Call(session,"SimulatePackIce");
        Check(sea.packIce==default,"vessel displaces plate");
        sea.packIce=ice;
        sea.ClimateOverrides=66;
        Call(session,"SimulatePackIce");
        Check(sea.packIce==default,"plate thaws");
        sea.ClimateOverrides=weather;
        Call(sea,"PublishClimate");
        Call(sea,"LateUpdate");
        using(var visual=new TideVisual())
        {
            visual.Sample(e,rust,125,view);VaultFrame("Rust",view,center+Vector3.up*3,59);
            eddy.center.y=sea.Settings.waterLevel-.52f;
            visual.Sample(eddy,swirl,125,view);VaultFrame("Spiral",view,eddy.center,59);
        }
        Check(Shader.GetGlobalVector("_BTS_Passage")==Vector4.zero && !ShaderUtil.ShaderHasError(Shader.Find("BelowTheSurface/StylizedOcean")) &&
              !ShaderUtil.ShaderHasError(Resources.Load<Shader>("Pelagic")),"event shaders compile and clear");
    }

    void WatchTrials(Vector3 origin)
    {
        var hull=p.Boat;
        var start=hull.transform.position;
        var roll=new NightWatch{sign=NightWatch.Sign.Roll,version=101,tier=hull.HullTier,crew=1,aboard=1,start=30,finish=39};
        Check(roll.Dial(30,1)==1 && roll.Dial(33,1)==2 && roll.Dial(33,2)==2 && roll.Dial(39,1)==1,"physical count starts and ends true, newcomer cancels trick");
        Call(session,"CountHands",hull,1,roll,30f);
        for(int i=0;i<205;i++)Call(session,"CountHands",hull,1,roll,33f);
        var dial=(Transform)Get(session,"tallyBase");
        Check(dial && dial.parent==hull.transform && !dial.GetComponentInChildren<Collider>() && (int)Get(session,"lastHands")==2,"tally visual only");
        VaultFrame("Tally",dial.position+new Vector3(.14f,.21f,-.44f),dial.position,51);
        VaultFrame("Bow",dial.position+new Vector3(.36f,1.31f,-1.76f),dial.position,64);
        Call(session,"CountHands",hull,1,roll,39f);
        Check((int)Get(session,"lastHands")==1,"tally settles back to real count");
        var anchor=start+new Vector3(-9,0,17);
        anchor.y=p.SeaLevel;
        int serial=101;
        foreach(var kind in new[]{NightWatch.Sign.Underpass,NightWatch.Sign.Beacon,NightWatch.Sign.Twin,NightWatch.Sign.Pearl})
        {
            var w=new NightWatch{sign=kind,version=++serial,tier=hull.HullTier,start=40,finish=58,point=anchor,escape=new Vector3(2,0,1)};
            if(kind==NightWatch.Sign.Pearl)w.point=origin+new Vector3(1.52f,1.4f,-9.38f);
            var remote=JsonUtility.FromJson<CoopSession.Berth>(ExpeditionArchive.Decode(ExpeditionArchive.Pack(
                JsonUtility.ToJson(new CoopSession.Berth{id=1,watch=w})),256*1024)).watch;
            float clock=45.5f;
            var to=w.Course(clock);
            Check(remote.version==w.version && remote.sign==kind && (remote.Course(clock)-to).sqrMagnitude<.0001f,"reliable observer clock "+kind);
            Call(session,"DrawWatch",w,hull,clock);
            var rig=(Transform)Get(session,"mirage");
            Check(rig && !rig.GetComponentInChildren<Collider>() && !rig.GetComponentInChildren<Rigidbody>() &&
                !rig.GetComponentInChildren<MonoBehaviour>() && rig.GetComponentsInChildren<MeshRenderer>().Length>0,"no interaction or copied behaviors "+kind);
            if(kind==NightWatch.Sign.Twin)
            {
                Check(hull.RiggingSource && rig.GetComponentInChildren<MeshFilter>().sharedMesh==
                    hull.RiggingSource.GetComponent<MeshFilter>().sharedMesh,"twin uses equipped vessel");
                VaultFrame("Twin",to+new Vector3(-7,1.61f,-8),to+Vector3.up,44);
                w.reveal=45.5f;
                Check(w.Course(49.5f).y<to.y-4,"copy submerges");
            }
            if(kind==NightWatch.Sign.Beacon)
            {
                Call(session,"DrawWatch",w,hull,43f);
                VaultFrame("DarkSignal",to+new Vector3(-4,1.73f,-21),to+Vector3.up*4,44);
                Call(session,"DrawWatch",w,hull,clock);
                Check(w.Signal(clock)>.96f && w.Signal(43)<.04f,"second lamp follows inverted signal");
                VaultFrame("Beacon",to+new Vector3(-4,1.73f,-21),to+Vector3.up*4,44);
            }
            if(kind==NightWatch.Sign.Underpass)
            {
                Check(w.Course(40).x>anchor.x && w.Course(52).x<anchor.x && to.y<anchor.y-4 &&
                    w.Course(52).y<to.y-4,"gill route crosses below hull then dives");
                VaultFrame("Keel",to+new Vector3(-11,-1.8f,-4.6f),to,61);
            }
            if(kind==NightWatch.Sign.Pearl)
            {
                var pov=to+new Vector3(.41f,.64f,-1.3f);
                VaultFrame("Shut",pov,to,53);
                w.reveal=clock;
                Call(session,"DrawWatch",w,hull,clock+1.14f);
                Check(w.Opening(clock)==0 && w.Opening(clock+1)>.99f && (w.Course(clock+4.1f)-to).magnitude>2,"salvage animal opens before fleeing");
                VaultFrame("Unfold",pov,w.Course(clock+1.14f),65);
            }
            Call(session,"DrawWatch",w,hull,59f);
            Check(!rig.gameObject.activeSelf && (int)Get(session,"watchShown")==0,"cleared "+kind);
        }
        bool seat=CoopSession.LimpetSeat(hull,out var holdFast);
        Check(seat,"underwater starboard shell attachment "+holdFast);
        if(seat)
        {
            var w=new NightWatch{sign=NightWatch.Sign.Limpet,version=110,point=holdFast,start=20,finish=51};
            Call(session,"DrawWatch",w,hull,27f);
            var q=hull.transform.TransformPoint(w.point);
            VaultFrame("Limpet",q+new Vector3(1.84f,-.71f,.71f),q,51);
            Check(!((Transform)Get(session,"mirage")).GetComponentInChildren<Collider>(),"grip without collision");
        }
        Call(session,"EndWatchView",true);
    }

    void AfterwordTrial(SteamDiveLobby testLobby,TideVault vault,object sailor)
    {
        var vit=motor.GetComponent<PlayerVitals>();
        var movie=JsonUtility.FromJson<CoopSession.SignalScript>(Resources.Load<TextAsset>("LastSignal/Script").text);
        var log=new CoopSession.Journal();
        Check(log.Next(movie)==0 && !log.Wind(),"chapter order, no fresh ending");
        var proof=new HarborLog{returnPlan=true};
        Check(log.Remember(proof) && log.regatta==1 && !log.Remember(proof),"one real site receipt");
        proof.returnPlan=false;proof.litany=3;proof.morrowRecords=7;
        Check(log.Remember(proof) && log.regatta==7 && !log.Wind(),"pre-finale lock");
        for(int i=0;i<6;i++)
        {
            Check(log.Next(movie)==i,"preserve film "+i);
            log.completed.Add(movie.scenes[i].id);
        }
        log.storyComplete=true;
        Check(log.Next(movie)==-1 && log.Windable,"ordinary finale ends normally");
        string save=JsonUtility.ToJson(log);
        var history=JsonUtility.FromJson<CoopSession.Journal>(save);
        var scene=movie.scenes[6];
        Check(history.Wind() && !history.Wind() && history.Next(movie)==6 && history.CanScreen(scene,1),"optional playback after return");
        history.completed.Add(scene.id);history.recovered="";
        Check(history.Next(movie)==-1 && history.Finished && history.Wind() && history.Next(movie)==6 &&
            history.CanScreen(scene,1) && history.storyComplete && history.completed.Count==7,"replay without resetting story");
        var prior=Get(session,"steam");
        var oldIndex=(int)Get(session,"chapterIndex");
        var oldLog=Get(session,"journal");
        var oldKey=Get(session,"storyKey");
        var oldScript=Get(session,"screenplay");
        string trial="QA-"+Guid.NewGuid()+".mission";
        Set(session,"storyKey",trial);
        Set(session,"chapterIndex",-1);Set(session,"journal",log);Set(session,"screenplay",movie);
        Set(session,"steam",testLobby);Set(testLobby,"<Hosting>k__BackingField",true);
        void WindBoats(int id)=>Call(session,"PortOrder",id,sailor,new CoopInput{slot=10,specimen=33,revision=(int)Get(session,"signalRevision")});
        var point=vault.sound.quay+Charter.Hall+new Vector3(0,1.413f,3.557f);
        var hero=motor.GetComponent<CharacterController>();
        hero.enabled=false;
        motor.transform.position+=point+new Vector3(.188f,.329f,-1.97f)-motor.View.position;
        hero.enabled=true;motor.View.LookAt(point);
        motor.SetNetworkState(false,true,0);vit.ApplyNetworkState(80,0);
        Physics.SyncTransforms();
        WindBoats(1);
        Check(log.Windable && (int)Call(session,"QuayFocus",Get(sailor,"Diver"),vault.sound)!=33,"other mode has no epilogue");
        string Byline()=>(string)session.GetType().GetProperty("ChartAuthor",flags).GetValue(session);
        Check(Byline()=="Pilot","atlas without story spoilers");
        testLobby.Mode=SteamDiveLobby.Voyage.Story;
        Check(Byline()=="Dad","atlas after story finale");
        if(Get(session,"quay") is object port)Call(port,"Remove");
        Set(session,"quay",null);Call(session,"ChartSound",vault);
        Physics.SyncTransforms();
        WindBoats(2);
        Check(log.Windable,"guest cannot force host playback");
        WindBoats(1);WindBoats(1);
        Check(log.recovered==scene.id && (int)Get(session,"chapterIndex")==6 && PlayerPrefs.HasKey(trial+".signal"),"physical choice queues memory");
        Call(session,"ChartSound",vault);
        VaultFrame("Pond",point+new Vector3(.31f,.988f,-1.436f),point,47);
        PlayerPrefs.DeleteKey(trial+".signal");
        Set(session,"steam",prior);Set(session,"journal",oldLog);Set(session,"chapterIndex",oldIndex);Set(session,"storyKey",oldKey);
        Set(session,"screenplay",oldScript);
        testLobby.Mode=SteamDiveLobby.Voyage.Cooperative;
        Set(testLobby,"<Hosting>k__BackingField",false);
        using(var after=new MeridianStage())
        {
            after.Load(null,6,null,null);
            foreach(int t in new[]{2,10,18,26})
            {
                after.Draw(6,t,false,0);
                var camera=(Camera)Get(after,"lens");
                camera.Render();
                var prev=RenderTexture.active;
                RenderTexture.active=after.Frame;
                var tex=new Texture2D(after.Frame.width,after.Frame.height,TextureFormat.RGB24,false);
                tex.ReadPixels(new Rect(0,0,tex.width,tex.height),0,0);tex.Apply();
                System.IO.File.WriteAllBytes("VaultFilm"+t+".png",tex.EncodeToPNG());
                RenderTexture.active=prev;Destroy(tex);
                var model=(PondYachts)Get(after,"diorama");
                Vector3 locked=model.red.position;
                after.Draw(6,t,true,0);
                Check(model.red.position==locked && after.Exposure>0 && Vector3.Distance(locked,model.green.position)>.34f,"pause and yacht poses "+t);
            }
        }
    }

    sealed class DockFixture:IHarborPass
    {
        internal ulong account=7412;
        public ulong Observer=>account;
        internal DockRight allowed=DockRight.Active;
        public DockRight Read(int pack,out ulong user){user=account;return allowed;}
    }
    internal static int NextStep(PackRun r)
    {
        switch(r.game)
        {
            case 0:return r.phase==2?0:r.phase==1?4:r.second==0?1:r.List!=0?0:r.third!=r.Channel?2:3;
            case 1:return r.Nature!=0 && r.phase==0?3:r.first!=r.Good?r.Good:r.Nature==0?3:4;
            case 2:return r.phase switch
            {
                0=>r.first!=r.Approach?0:r.second!=r.TrimKey?1:r.Mooring==r.Vortex?2:3,
                1=>3,
                2=>r.first!=r.FallLine?r.FallLine:4,
                3=>r.first!=r.CoreLane?r.first<r.CoreLane?1:0:r.second!=r.CoreDepth?(r.second<r.CoreDepth?2:3):4,
                _=>3
            };
            case 3:return r.phase switch
            {
                0=>r.first!=r.Good?r.Good:r.second==0 || r.third!=r.leg%3?4:3,
                1=>r.Meeting?(r.plan==1?0:1):r.first,2=>0,_=>2
            };
            case 4:return r.phase switch
            {
                0=>r.first!=r.Signal?0:r.second==0?1:2+r.Channel,
                1=>r.first!=r.ProbeLane?r.first<r.ProbeLane?1:0:r.second!=r.ProbeHeight?r.second<r.ProbeHeight?2:3:4,
                2=>r.Remedy,3=>r.ExitLane,
                5=>r.first!=r.JetLane?r.first<r.JetLane?1:0:r.second!=r.JetLevel?r.second<r.JetLevel?2:3:4,
                _=>2
            };
            case 5:return r.phase switch
            {
                0=>!r.Repaired?1:!r.Interviewed?2:r.first!=r.Dial?0:4,
                1=>r.FalseAlarm?r.Mismatch:3,
                2=>r.first==r.Buoy(r.second)?3:r.Buoy(r.second),
                3=>r.first!=r.EchoLane?r.first<r.EchoLane?1:0:r.second!=r.EchoDepth?r.second<r.EchoDepth?2:3:4,
                _=>3
            };
            case 6:return r.phase switch
            {
                0=>r.first!=r.Signal?0:r.Gallery(r.first)!=r.VisitorRequest?1:3,
                3=>r.third!=r.Flow?0:1,
                _=>!r.CheckedRoom?2:r.second!=r.Channel?0:r.phase==1?1:3
            };
            case 7:return r.phase switch
            {
                0=>r.leg%2==1 && !r.split?4:3,
                1=>r.Keel,2=>r.Signal,3=>r.NextSeam,4=>r.Orders,
                7=>r.YardHull==1?r.Bypass:r.PawlReady?2:1,
                5=>r.leg%2==0?3:4,6=>r.second==r.leg%3?3:0,_=>3
            };
            case 8:return r.Casting?3:r.phase==2?4:r.first!=r.Good?0:r.second!=r.Signal?1:r.phase==0?2:3;
            default:return r.phase switch
            {
                0=>r.repairs!=7?2:r.first!=r.HeadCar?0:!r.InOrder?1:3,
                1=>r.choice==7?3:r.CheckedSeat(r.Cabin)?0:1,
                2=>r.second!=r.RailPlatform?0:3,
                3=>r.Missing,
                4=>r.repairs==7?4:r.Fitted(r.Cabin)?2:3,
                _=>3
            };
        }
    }
    IEnumerator ExpansionTrial(object sailor,CoopSession.Berth b,FishingProfile captain)
    {
        VerifyOwnership();
        VerifyCareerCrew();
        VerifyRegionCrew();
        VerifyCanopyCampaigns();
        VerifySoundingCampaigns();
        VerifyPelagicCampaigns();
        VerifySaltglassMaterials();
        VerifyQuaysideCrew();
        VerifyHauntingCrew();
        VerifySignalCrew();
        VerifyFerryCrew();
        var fieldBook=new HarborLog();
        fieldBook.Rails.Fit(1,98,0);
        fieldBook.Rails.Survey.testing=true;
        var crewDeck=fieldBook.ForNetwork(false).rails;
        Check(crewDeck?.Read(1)!=null && crewDeck.revision==fieldBook.rails.revision && crewDeck.survey==null &&
            fieldBook.ForNetwork(true).rails.survey.testing,"visitor sees rail layout without private survey answers");
        VerifyWildCrew();
        VerifyKeeperCrew();
        VerifyFilmCrew();
        VerifyCityCrew();
        VerifyParkCrew();
        VerifyRailCrew();
        VerifyTownCrew();
        VerifyTownTidesCrew();
        VerifyLakeCrew();
        VerifyHatchCrew();
        VerifyWreckCrew();
        VerifyOffingCrew();
        VerifyLongVoyageCrew();
        VerifyExhibitionCrew();
        VerifyDraftCrew();
        VerifySideCurrents();
        VerifyRelayCrew();
        VerifyLegendCrew();
        VerifyRewildingCrew();
        VerifyCradleCrew();
        VerifyChapelCrew();
        VerifyBasinCrew();
        VerifySpratCrew();
        VerifyReefCrew();
        VerifyReceiptCrew();
        VerifyCastawayCrew();
        VerifyGuidanceCrew();
        VerifyOcclusionCrew();
        VerifyArchiveCrew();
        var mock=new DockFixture();
        var shelf=new TidalShelf(mock);
        var dark=new TidalShelf(null);
        // Every independent fixture starts a new career. Keep the permanent
        // notes and designs for this mock account, but do not try to replace
        // a later checkpoint from a prior case with a lower revision.
        PackRun FreshCareer(int game,int design,out ulong id)
        {
            if(Application.companyName!="UnchartedIsolatedQA" || mock.account!=7412)
                throw new Exception("Expected isolated mock campaign");
            string key=TidalShelf.Root(mock.account,game)+"voyage";
            PlayerPrefs.DeleteKey(key);
            PlayerPrefs.DeleteKey(key+".previous");
            return shelf.Begin(game,false,design,out id);
        }
        var sample=dark.Begin(0,true,1,out _);
        Check(sample!=null && !dark.Save(sample,0) && dark.Begin(0,false,0,out _)==null && !dark.Permit(sample,0)==false,"unconfigured access permits a local trial only");
        for(int i=0;i<10;i++)
        {
            bool ok=true;
            for(int j=0;j<27;j++)
            {
                if(!TidalShelf.Import(i,TidalShelf.Export(i,j),out int decoded) || decoded!=j)ok=false;
                var run=shelf.Begin(i,false,j,out var owner);
                for(int k=0;k<(i==4?260:120) && !run.done;k++)if(!run.Act(NextStep(run),true)){ok=false;break;}
                if(i==4 && (!run.SeenFold(2) || !run.SeenFold(6) || !run.SeenFold(11)))ok=false;
                if(!run.done || run.leg!=6 || run.score<60 || !run.Sane || !shelf.Permit(run,owner))ok=false;
            }
            Check(ok,"six stops for all 27 designs in pack "+(171+i));
        }
        for(int gear=0;gear<3;gear++)
        {
            var sky=FreshCareer(2,gear*9,out var flyer);
            for(int i=0;i<3 && sky.Mooring!=sky.Vortex;i++)sky.Act(2,false);
            Check(sky.Act(3,false) && sky.phase==0 && sky.misses==1,"spout blocks the approach "+gear);
            for(int i=0;i<10 && sky.phase==0;i++)sky.Act(NextStep(sky),false);
            Check(sky.phase==1 && sky.Act(4,false) && sky.phase==1 && sky.Act(3,false) && sky.phase==2,"sound first "+gear);
            Check(sky.Act((sky.FallLine+1)%3,false) && sky.Act(4,false) && sky.phase==2,"reject cliff "+gear);
            Check(sky.Act(sky.FallLine,false) && sky.Act(4,false) && sky.phase==3 && shelf.Save(sky,flyer),"basket clears cliffs "+gear);
            sky=shelf.Restore(2,out flyer);
            int sampleId=sky.CoreIndex;
            for(int i=0;i<7 && sky.phase==3;i++)sky.Act(NextStep(sky),false);
            int stamp=sky.version;
            Check(sky.phase==4 && sky.strata==1<<sampleId && !sky.Act(0,false) && !sky.Act(3,false) && sky.version==stamp,
                "guest recovers sample but captain sets camp "+gear);
            Check(!sky.Act(4,false) && sky.Act(4,true) && sky.inspectRig==1 && !sky.Act(2,false) && !sky.Act(3,false),
                "refits require the captain "+gear);
            Check(sky.Act(2,true) && sky.ShownRig==2 && sky.Airframe==0 && sky.Act(4,true) && sky.inspectRig==0 && sky.Airframe==0,
                "cancelling an engine order preserves the hull "+gear);
            Check(sky.Act(4,true) && sky.Act(gear,true) && shelf.Save(sky,flyer),"camp during refit "+gear);
            sky=shelf.Restore(2,out flyer);
            Check(sky.ShownRig==gear && sky.Airframe==0 && sky.Act(3,true) && sky.Airframe==gear && sky.inspectRig==0 && sky.phase==4,
                "refit retains cargo and camp "+gear);
            Check(sky.Act(gear,true) && sky.Act(3,true) && sky.outpost==gear+1 && sky.leg==1 && shelf.Save(sky,flyer),
                "save and refit "+gear);
            sky=shelf.Restore(2,out flyer);
            Check(sky.strata==1<<sampleId && sky.outpost==gear+1 && (gear==0?sky.Crosswind==0:gear==1?sky.Approach==1:sky.outpost==3),
                "next crossing remembers the camp "+gear);
            for(int i=0;i<10 && sky.phase==0;i++)sky.Act(NextStep(sky),false);
            Check(sky.Airframe==gear && sky.phase==(gear>0?2:1),"rig and camp alter sounding "+gear);
            sky.inspectRig=2;
            Check(!sky.Sane && !shelf.Save(sky,flyer),"refit outside camp rejected "+gear);
            sky.inspectRig=0;
            sky.flightRig=4;
            Check(!sky.Sane && !shelf.Save(sky,flyer),"unknown hull rejected "+gear);
            sky.flightRig=gear+1;
            sky.strata=512;
            Check(!sky.Sane && !shelf.Save(sky,flyer),"reject corrupt core collection "+gear);
        }
        var ward=FreshCareer(4,13,out var vet);
        for(int specimen=0;specimen<6;specimen++)
        {
            Check(ward.Act(2,false) && ward.phase==0,"unbraced pilot holds "+specimen);
            for(int i=0;i<6 && ward.phase==0;i++)ward.Act(NextStep(ward),false);
            Check(ward.phase==1 && ward.Act(ward.ProbeLane==0?1:0,false) && ward.Act(4,false) && ward.phase==1,
                "listen off axis "+specimen);
            for(int i=0;i<8 && ward.phase==1;i++)ward.Act(NextStep(ward),false);
            Check(ward.phase==2 && ward.Act((ward.Remedy+1)%3,false) && ward.phase==2 && ward.Act(ward.Remedy,false) &&
                ward.phase==3 && ward.Act((ward.ExitLane+1)%3,false) && ward.phase==3,"response and inward current "+specimen);
            Check(ward.Act(ward.ExitLane,false) && ward.Escort && ward.FoldCount==3+ward.Patient,"escort begins "+specimen);
            int previous=ward.clinic;
            for(int step=0;step<5 && ward.Escort;step++)
            {
                var id=ward.FoldId;
                int at=ward.foldIndex;
                bool side=specimen<3 && ward.HasAlcove;
                Check(!ward.HasAlcove || ward.JetLane!=ward.CoveLane,"distinct entrances "+specimen+" / "+step);
                for(int i=0;i<3 && (ward.InJet || ward.InCove);i++)ward.Act(ward.second==2?3:2,false);
                Check(ward.Act(4,false) && ward.Escort && ward.foldIndex==at && ward.clinic==previous,"closed wall holds "+id);
                int x=side?ward.CoveLane:ward.JetLane;
                int y=side?ward.CoveLevel:ward.JetLevel;
                for(int i=0;i<5 && (ward.first!=x || ward.second!=y);i++)
                    ward.Act(x!=ward.first?x>ward.first?1:0:y>ward.second?2:3,false);
                Check(shelf.Save(ward,vet),"save under way "+id);
                ward=shelf.Restore(4,out vet);
                Check(ward.Escort && (side?ward.InCove:ward.InJet) && ward.FoldId==id &&
                    ward.clinic==previous,"resume at opening "+id);
                Check(ward.Act(4,false) && (ward.Escort?ward.foldIndex==at+(side || at+2>=ward.FoldCount?1:2):ward.phase==4) &&
                    (!side || ward.SeenFold(id)),"escort crossing "+id);
            }
            Check(ward.phase==4 && ward.Recorded(ward.Diagnosis) && ward.Act(3,false) && ward.foldIndex>0 &&
                ward.Act(1,false) && ward.SeenFold(ward.foldIndex-1) && ward.Act(0,false) && !ward.Act(2,true) &&
                ward.Act(3,false) && ward.foldIndex==0 && ward.Act(0,false) && ward.Recorded(ward.choice) &&
                !ward.Act(2,false) && shelf.Save(ward,vet),"guest can record and read "+specimen);
            ward=shelf.Restore(4,out vet);
            Check(ward.phase==4 && ward.Act(2,true) && ward.leg==specimen+1,"owner continues "+specimen);
        }
        int pages=ward.Records;
        Check(ward.done && pages>=3 && ward.Act(0,true) && ward.Records==pages && shelf.Save(ward,vet),"casebook on next expedition");
        Check(ward.FoldNotes==12,"all twelve atlas observations retained");
        ward.foldIndex=6;
        Check(!ward.Sane && !shelf.Save(ward,vet),"bad current outside the escort refused");
        ward.foldIndex=0;ward.brookNotes|=1<<12;
        Check(!ward.Sane && !shelf.Save(ward,vet),"unknown atlas entry refused");
        ward.brookNotes=4095;
        ward.entry=10;
        Check(!ward.Sane && !shelf.Save(ward,vet),"unknown case refused");
        int seenSignals=0;
        var watch=FreshCareer(5,7,out var keeperId);
        for(int duty=0;duty<12;duty++)
        {
            if(watch.done)watch.Act(0,true);
            Check(watch.Act(4,false) && watch.phase==0 && !watch.Repaired,"salted glass cannot light "+duty);
            for(int i=0;i<6 && watch.phase==0;i++)watch.Act(NextStep(watch),false);
            var marks=watch.Status();
            Check(watch.phase==1 && watch.Act(4,false) && watch.HoldChart && watch.Act(4,false) && !watch.HoldChart &&
                watch.Status()==marks,"freeze and replay the same marks "+duty);
            Check(watch.Act(watch.FalseAlarm?3:0,false) && watch.phase==1 && watch.Act(NextStep(watch),false) &&
                watch.phase==(watch.FalseAlarm?3:2),"false alarm and rescue distinct "+duty);
            seenSignals|=1<<watch.CallCode;
            if(watch.phase==2)Check(watch.Act((watch.Buoy(0)+1)%3,false) && watch.Act(3,false) && watch.second==0,"reef interlock "+duty);
            if(watch.phase==3 && watch.station==3)Check(watch.second==watch.EchoDepth,"line pays out to depth");
            for(int i=0;i<10 && watch.phase!=4;i++)watch.Act(NextStep(watch),false);
            int gear=duty%3;
            Check(watch.phase==4 && !watch.Act(gear,false) && !watch.Act(3,false) && watch.Act(gear,true) &&
                watch.Act(3,true) && watch.station==gear+1 && shelf.Save(watch,keeperId),"station belongs to owner "+duty);
            watch=shelf.Restore(5,out keeperId);
        }
        Check(watch.done && watch.stations==7 && watch.signals==seenSignals && seenSignals==15,"four signal types over two watches "+seenSignals);
        watch.stations=0;
        Check(!watch.Sane && !shelf.Save(watch,keeperId),"reject unowned station fitting");
        var park=FreshCareer(6,5,out var warden);
        var reefFish=PelagicCatalog.All[4];
        var sourcePark=new HarborLog();
        var originalFish=new FishCatch(reefFish,.513f,274){exhibitId=154,mutation=2};
        sourcePark.tank.Add(new Exhibit(reefFish.ItemId,originalFish){replica=true});
        park.Prints(sourcePark,id=>id==reefFish.ItemId?reefFish:null);
        Check(park.Print(0)==((5<<16)|originalFish.Appearance) && sourcePark.tank.Count==1 &&
            sourcePark.tank[0].fish.price==originalFish.price && sourcePark.tank[0].fish.depth==274 && sourcePark.tank[0].fish.exhibitId==154,"display print leaves source and value unchanged");
        Check(!park.Act(1,false) && !park.Act(4,false) && park.Act(4,true) && park.Act(1,false) &&
            park.Gallery(0)==1 && !park.Act(2,false) && shelf.Save(park,warden),"visitor building by invitation only");
        park=shelf.Restore(6,out warden);
        Check(!park.parkCrew && !park.Act(1,false) && park.Gallery(0)==1 && park.Act(4,true) && park.Act(2,true) &&
            !park.parkCrew && park.Gallery(0)==0,"no permission after restore or change of site");
        for(int j=0;j<2;j++)park.Act(1,true);
        park.Act(2,true);
        for(int j=0;j<3;j++)park.Act(1,true);
        Check(park.parkA==1 && park.parkB==2 && park.parkC==3 && shelf.Save(park,warden),"three independent shore plans");
        park.parkA=64;
        Check(!park.Sane && !shelf.Save(park,warden),"reject extra park bit");
        park.parkA=1;park.printC=int.MaxValue;
        Check(!park.Sane && !shelf.Save(park,warden),"reject invented species");
        for(int hull=0;hull<3;hull++)
        {
            var packet=FreshCareer(7,0,out var lineOwner);
            Check(!packet.Act(1,false),"only the foreman selects the ship "+hull);
            for(int i=0;i<hull;i++)packet.Act(1,true);
            Check(packet.YardHull==hull && packet.Act(3,false) && packet.Act(packet.Keel,false),"board and support "+hull);
            if(hull==1)
            {
                Check(packet.phase==7 && packet.Act((packet.Bypass+1)%3,false) && packet.phase==7 &&
                    packet.Act(packet.Bypass,false),"ice belt isolation and wrong branch");
            }
            if(hull==2)
            {
                Check(packet.phase==7 && packet.Act(2,false) && packet.phase==7 && packet.Act(0,false) &&
                    packet.PawlReady && shelf.Save(packet,lineOwner),"wheel brake holds until aligned");
                packet=shelf.Restore(7,out _);
                Check(packet.phase==7 && packet.YardHull==2 && packet.PawlReady && packet.Act(2,false),
                    "wheel alignment survives restart");
            }
            Check(packet.phase==2 && packet.Act(packet.Signal,false) && packet.phase==3,"dry after interlock "+hull);
            packet.hullShift=3;
            Check(!packet.Sane && !shelf.Save(packet,lineOwner),"reject nonexistent ship "+hull);
        }
        var yard=FreshCareer(7,20,out var foreman);
        Check(!yard.Act(4,false) && yard.Act(4,true) && yard.Act(3,false) && yard.split,"foreman picks the mechanism");
        Check(yard.Act((yard.Keel+1)%3,false) && yard.phase==1 && yard.Act(yard.Keel,false) &&
            yard.Act(yard.Signal,false) && yard.Act(yard.Keel,false) && yard.Strakes==0,"no cutting the active brace");
        int rivet=yard.NextSeam;
        Check(yard.Act(rivet,false) && !yard.Act(rivet,false) && yard.Strakes==1 && yard.phase==3 &&
            yard.Act(yard.NextSeam,false) && yard.Strakes==2 && yard.phase==4,"strip two distinct panels");
        Check(yard.Act(2,false) && yard.Act(3,false) && yard.phase==4 && yard.line==0 &&
            yard.Act(0,false) && yard.Act(1,false) && shelf.Save(yard,foreman),"reject lift out of order and store valid queue");
        yard=shelf.Restore(7,out _);
        Check(yard.Orders==2 && yard.Act(2,false) && yard.Act(3,false) && !yard.Act(4,false) && yard.phase==5,"operator can land, only foreman can sell");
        int berthNumber=yard.BerthId;
        Check(yard.Act(3,true) && yard.Act(0,true) && yard.Act(3,true) && yard.tonnage==1 && yard.leg==1 &&
            yard.Plinth(berthNumber)==2 && shelf.Save(yard,foreman) && shelf.Restore(7,out _).wall==yard.wall,"shipyard portfolio persists");
        yard.line=16;
        Check(!yard.Sane && !shelf.Save(yard,foreman),"reject invalid crane program");
        var express=FreshCareer(9,11,out var conductor);
        Check(!express.Act(2,false) && express.Act(3,false) && express.phase==0 && express.Act(2,true) &&
            !express.Act(3,false) && express.Act(0,true) && express.Act(1,true) &&
            express.Act(3,true) && express.Act(3,true) && express.Fabric(0)==1,"only the conductor can change the timetable and trim");
        var sideCar=JsonUtility.FromJson<PackRun>(JsonUtility.ToJson(express));
        Check(!sideCar.Act(13,false) && !sideCar.Act(11,false) && sideCar.Act(14,true) &&
            sideCar.Fitted(sideCar.CarAt(1)) && sideCar.Cabin==express.Cabin && !sideCar.Act(16,true),
            "walkers cannot refit another train or stamp in the workshop");
        for(int i=0;i<24 && express.phase!=1;i++)express.Act(NextStep(express),true);
        Check(express.phase==1 && express.InOrder && express.Act(3,false) && express.phase==1 &&
            express.Act(1,false) && express.Act(1,false) && express.choice==1<<express.Cabin,"bell waits for each ticket, duplicate ignored");
        Check(express.Act(12,false) && !express.Act(12,false) && express.CheckedSeat(express.CarAt(2)) && express.third==0 &&
            !express.Act(15,true),"walker stamps the last seat once without moving the shared view");
        for(int i=0;i<15 && express.phase!=3;i++)express.Act(NextStep(express),false);
        int service=express.Service,suspect=express.Missing;
        Check(express.phase==3 && !express.Act(4,false) && express.Act((suspect+1)%3,false) && express.phase==3 &&
            express.Act(4,true) && express.unanswered==1<<service && shelf.Save(express,conductor),"unresolved passenger listed on the board");
        express=shelf.Restore(9,out _);
        Check(express.repairs==7 && express.Act(4,false) && express.docket==service && express.Act(suspect,false) &&
            express.solved==1<<service && express.unanswered==0 && !express.Act(suspect,false),"resume a case with a guest and close it once");
        express.unanswered=express.solved;
        Check(!express.Sane && !shelf.Save(express,conductor),"contradictory case state rejected");
        var borough=FreshCareer(0,4,out var mayor);
        var friends=0;
        for(int crossing=0;crossing<6;crossing++)
        {
            bool operated=true;
            for(int i=0;i<76 && borough.phase!=2;i++)
                if(!borough.Act(NextStep(borough),false)){operated=false;break;}
            Check(operated && borough.phase==2 && !borough.done,"crew can work all stations "+crossing);
            int festival=borough.Landing*2;
            int pick=crossing%2;
            int serial=borough.version;
            Check(!borough.Act(pick,false) && !borough.Act(4,true) && serial==borough.version &&
                shelf.Save(borough,mayor),"captain reserves civic choice "+crossing);
            borough=shelf.Restore(0,out mayor);
            friends|=1<<(festival+pick);
            Check(borough.Act(pick,true) && borough.done && borough.Rents(festival+pick) &&
                !borough.Rents(festival+1-pick) && borough.visited==friends && borough.Guests.Length>0,"civic charter survives "+crossing);
            var old=borough.model;
            Check(!borough.Act(2,false) && borough.Act(1,true) && borough.Act(2,true) && borough.Act(3,true) &&
                borough.model!=old && shelf.Save(borough,mayor),"captain redesigns three layers "+crossing);
            borough=shelf.Restore(0,out mayor);
            Check(borough.Act(0,true) && borough.leg==0 && borough.round==crossing+1 && borough.visited==friends &&
                borough.Rents(festival+pick),"resident stays for next crossing "+crossing);
        }
        var damaged=JsonUtility.FromJson<PackRun>(JsonUtility.ToJson(borough));
        damaged.charters=3;
        Check(!damaged.Sane && !shelf.Save(damaged,mayor),"reject overbooked berth");
        Check(Application.companyName=="UnchartedIsolatedQA","journals in disposable profile");
        string notesKey=TidalShelf.Root(mock.account,1)+"notes";
        PlayerPrefs.DeleteKey(notesKey);
        var temporaryTrip=shelf.Begin(1,true,0,out _);
        var visitor=new TidalShelf.Watch(shelf,temporaryTrip);
        temporaryTrip.Act(temporaryTrip.Good,true);temporaryTrip.Act(3,true);
        Check(!visitor.Observe(temporaryTrip) && shelf.Pages(mock.account)==0,"trial entries stay in the voyage");
        int cut=0,feed=0,reply=0;
        for(int option=0;option<3;option++)
        {
            var pod=FreshCareer(1,4,out ulong ranger);
            var watcher=new TidalShelf.Watch(shelf,pod);
            for(int i=0;i<option;i++)pod.Act(4,false);
            pod.Act((pod.Good+1)%3,false);pod.Act(3,false);
            Check(pod.misses==1 && pod.leg==0 && pod.visited==0,"wrong skin grants no note "+option);
            pod.Act(pod.Good,false);pod.Act(3,false);
            cut|=pod.visited;
            Check(pod.leg==1 && pod.wakeRoute==option && pod.WildCount==1 && shelf.Save(pod,ranger),"hide and migrate "+option);
            pod=shelf.Restore(1,out ranger);
            Check(watcher.Observe(pod) && !watcher.Observe(pod),"one observation across a save "+option);
            int bank=pod.Good;
            feed|=1<<bank;
            pod.Act(4,false);
            Check(pod.leg==1 && pod.misses==2 && pod.wakeRoute==option,"sweep first after resume "+option);
            pod.Act(3,false);pod.Act(bank,false);pod.Act(4,false);
            Check(pod.shoalWake==bank && pod.WildPage(3+bank) && pod.leg==2,"ray feeding changes the wake "+option);
            Check(watcher.Observe(pod) && pod.LastObservation==3+bank,"second species observed "+option);
            int count=pod.Good;
            mock.account++;
            PlayerPrefs.DeleteKey(TidalShelf.Root(mock.account,1)+"notes");
            var guestBook=new TidalShelf.Watch(shelf,pod);
            Check(!guestBook.Observe(pod) && shelf.Pages(mock.account)==0,"joining never imports prior finds "+option);
            reply|=1<<count;
            pod.Act(3,false);pod.Act(count,false);pod.Act(4,false);
            mock.allowed=DockRight.Absent;
            Check(guestBook.Observe(pod) && shelf.Pages(mock.account)==(1<<(6+count)) &&
                shelf.Pages(ranger)==0 && !shelf.Permit(pod,ranger),"guest sighting without a license "+option);
            PlayerPrefs.DeleteKey(TidalShelf.Root(mock.account,1)+"notes");
            mock.account--;
            mock.allowed=DockRight.Active;
            Check(watcher.Observe(pod) && pod.LastObservation==6+count,"whale observed "+option);
            Check(pod.leg==3 && pod.WildPage(6+count) && pod.WildCount==3 && !pod.done,"whale call replies "+option);
            Check(shelf.Save(pod,ranger) && shelf.Restore(1,out _).visited==pod.visited,"field pages saved "+option);
        }
        Check(shelf.Pages(mock.account)==511 && dark.Pages(mock.account)==0,"personal field guide spans voyages");
        Check(cut==7 && feed==7 && reply==7,"same reef, three different migrations and nine notes");
        var film=FreshCareer(8,20,out var director);
        Check(!film.Act(3,false) && !film.Act(4,false) && film.Act(2,false) && film.doubleAct==1 &&
            film.Act(0,true) && film.Backlot==1,"a guest can stage a double but cannot use a private log");
        var movement=new OffingBook();
        movement.Remember(2,3,1,8,24,125,new[]{new Vector3(291,2,181),new Vector3(294,5,186),new Vector3(306,12,184)});
        film.UseStudy(movement);
        Check(film.doubleAct==3 && film.Gesture(1).y>film.Gesture(0).y && film.Act(3,true) && film.staged &&
            film.Sane && !JsonUtility.ToJson(film).Contains("291.0"),"relative track only");
        var studio=shelf.Begin(8,true,9,out _);
        Check(studio.Act(1,true) && studio.FilmKind==1 && studio.Act(0,false) && studio.Act(2,false) &&
            studio.Act(3,true) && studio.Act(2,false) && !studio.Act(3,false),"pitch and guest camera");
        for(int i=0;i<6;i++)
        {
            while(film.first!=film.Good)film.Act(0,true);
            while(film.second!=film.Signal)film.Act(1,true);
            if(i%2==0)film.Act(4,true);
            for(int p=0;p<=i%3;p++)film.Act(2,true);
            Check(!film.Act(3,false) && film.Act(3,true),"director owns camera "+i);
            int expected=(i+2)%3+3*((film.Shot(i)/3)%3)+9*((i+(i%2==0?1:0))%3)+27*(i%3);
            Check(film.Shot(i)==expected && film.frames==i+1,"set, text and movement "+i);
        }
        int opening=film.Shot(0),closing=film.Shot(5);
        Check(film.Cutting && !film.Act(1,false) && film.Act(1,true) && film.edit==5 && film.Shot(5)==opening &&
            film.Shot(0)==closing && film.Act(2,true) && film.Act(3,true) && film.Shot(5)!=opening &&
            film.frames==6 && film.Sane,"change captions and angles after moving shots");
        Check(film.Act(4,true) && film.HasReel && shelf.Save(film,director),"authorized six-shot film");
        var privateBook=new HarborLog{offing=movement,campaigns=new PackRun[10]};
        privateBook.campaigns[8]=film;
        privateBook.Course.favorite=11202516;
        var coldCopy=new FishCatch(reefFish,.624f,83){mutation=1};
        var storedCopy=new FishCatch(reefFish,.315f,74){mutation=3};
        privateBook.kept.Add(new Exhibit("store-only",storedCopy));
        privateBook.haul.Add(new RecoveredPart{ticket=999});
        privateBook.tank.Add(new Exhibit("public-tank",originalFish));
        privateBook.Kitchen.Cold.Add(new Exhibit("public-tray",coldCopy));
        var ownerBerth=new CoopSession.Berth{dock=1,id=1,book=privateBook,pack=film};
        string publicWire=ownerBerth.Snapshot(false),selfWire=ownerBerth.Snapshot(true);
        var guestBookView=JsonUtility.FromJson<CoopSession.Berth>(publicWire);
        guestBookView.NormalizeExpedition();
        guestBookView.book.Arrange();
        Check(!publicWire.Contains(coldCopy.specimenId) && !publicWire.Contains(storedCopy.specimenId) && !publicWire.Contains("store-only") &&
            guestBookView.book.kept.Count==0 && guestBookView.book.haul.Count==0 &&
            !(guestBookView.book.offing?.track?.Length>0) && guestBookView.book.campaigns?.Length!=10 &&
            guestBookView.pack.HasReel && guestBookView.pack.stripA==film.stripA,"visitors get only the active reel, no raw path, stores or campaign library");
        Check(!publicWire.Contains("11202516") && selfWire.Contains("11202516"),"keep the recipe shelf private");
        var trayView=guestBookView.book.Kitchen.Cold[0];
        Check(guestBookView.book.tank[0].species=="public-tank" && trayView.species=="public-tray" &&
            trayView.replica && trayView.fish.Appearance==coldCopy.Appearance && trayView.fish.SalePrice==0,
            "public displays keep species and tray skin without a price");
        Check(selfWire.Contains(coldCopy.specimenId) && selfWire.Contains("store-only") &&
            JsonUtility.FromJson<CoopSession.Berth>(selfWire).book.Offing.track.Length==3 &&
            ownerBerth.book.campaigns[8]==film && privateBook.kept.Count==1 && !privateBook.Kitchen.Cold[0].replica &&
            publicWire==ownerBerth.Snapshot(false),"separate stable packets leave owner data intact");
        var print=shelf.Restore(8,out _);
        Check(print.HasReel && print.stripA==film.stripA && print.stripB==film.stripB && print.Act(4,true) &&
            print.frames==6 && !print.Act(4,false) && print.Act(0,true) && print.frames==0 && !print.HasReel,"rescreen then clear local edit");
        print.stripA=255;
        Check(!print.Sane && !shelf.Save(print,director),"out of range camera code rejected");
        var demo=FreshCareer(3,8,out var who);
        for(int street=0;street<9;street++)
        {
            if(demo.done)
            {
                int archive=demo.futures;
                Check(demo.Act(0,true) && demo.futures==archive,"owner retains first six city outcomes");
            }
            Check(demo.Act(street/3,false) && demo.Act(3,false) && demo.Act(street/3,false) &&
                demo.phase==1 && demo.Act(3,false),"no bearer without a message "+street);
            for(int i=0;i<=street%3;i++)demo.Act(4,false);
            demo.Act(3,false);
            Check(demo.Act((street/3+1)%3,false) && demo.phase==1 && demo.Act(street/3,false) && demo.phase==2 &&
                demo.CityPage==street && demo.Guide().Length>40,"the arch leads to the right finder "+street);
            int v=demo.version;
            Check(!demo.Act(0,false) && demo.version==v,"guest cannot commit a branch "+street);
            if(street>0)
            {
                Check(demo.Act(2,false) && demo.phase==3 && demo.HasFuture(demo.FutureSeen) && demo.Act(0,false) &&
                    demo.HasFuture(demo.FutureSeen) && shelf.Save(demo,who),"save while comparing "+street);
                demo=shelf.Restore(3,out who);
                Check(demo.Act(2,false) && demo.CityPage==street && demo.phase==2 && demo.SavedStreets==street,"resume proposal "+street);
            }
            Check(demo.Act(0,true) && demo.HasFuture(street) && demo.SavedStreets==street+1,"new timeline "+street);
        }
        demo.Act(3,true);
        var falseArchive=JsonUtility.FromJson<PackRun>(JsonUtility.ToJson(demo));
        falseArchive.futures=512;
        Check(!falseArchive.Sane && !shelf.Save(falseArchive,who),"unknown timeline rejected");
        Check(demo.futures==511 && !demo.Act(5,true) && !shelf.Plan(3,6,out _) &&
            !TidalShelf.Import(3,TidalShelf.Export(2,8),out _) && !TidalShelf.Import(3,"BTS-174-99",out _),"branch owner and design boundary");
        Check(shelf.Plan(3,1,out _,8) && shelf.Save(demo,who),"separate campaign and plan");
        if(Application.companyName!="UnchartedIsolatedQA")throw new Exception("QA namespace required");
        int temporary=-UnityEngine.Random.Range(1100000000,1500000000);
        string scratch=DiveDisplay.SlotKey(temporary);
        Check(temporary!=DiveDisplay.SaveSlot && !DiveDisplay.HasWorld(temporary),"empty disposable expansion slot");
        PlayerPrefs.SetInt(scratch+".inventory.used",1);
        Check(DiveDisplay.HasWorld(temporary),"fresh trial world present");
        PlayerPrefs.SetString(scratch+".profile.owner","vault-qa");
        Check(DiveDisplay.DeleteExpedition(temporary,"vault-qa",scratch),"verified captain can delete");
        PlayerPrefs.DeleteKey(scratch+".profile.owner");
        Check(scratch!=DiveDisplay.SlotKey(temporary) && !DiveDisplay.HasWorld(temporary) &&
            shelf.Plan(3,1,out int preset) && preset==8 && shelf.Restore(8,out _).HasReel,"world erase keeps expansion rights and separate design library");
        PlayerPrefs.SetInt(DiveDisplay.SlotKey(temporary)+".inventory.used",1);
        Check(DiveDisplay.HasWorld(temporary) && shelf.Begin(8,false,6,out _)!=null,"new world after erase, same entitlement");
        scratch=DiveDisplay.SlotKey(temporary);
        PlayerPrefs.SetString(scratch+".profile.owner","vault-qa");
        Check(DiveDisplay.DeleteExpedition(temporary,"vault-qa",scratch),"verified captain can delete replacement");
        PlayerPrefs.DeleteKey(scratch+".profile.owner");
        PlayerPrefs.DeleteKey(DiveDisplay.SlotRoot(temporary)+".generation");
        Check(shelf.Pages(mock.account)==511,"field guide survives expedition erase");
        mock.account++;
        Check(shelf.Pages(mock.account)==0 && shelf.Restore(3,out _)==null && !shelf.Permit(demo,who) && !shelf.Plan(3,1,out _),"account change isolates owner library");
        mock.account--;
        foreach(var reason in new[]{DockRight.Unavailable,DockRight.Install,DockRight.Absent})
        {
            mock.allowed=reason;
            Check(!shelf.Permit(demo,who) && !shelf.Save(demo,who) && shelf.Restore(3,out _)==null,"suspend "+reason);
        }
        mock.allowed=DockRight.Active;
        Check(shelf.Restore(3,out _) is {phase:1,model:8} && shelf.Plan(3,1,out var choice) && choice==8,"restore after reactivation");
        var untouched=captain.Harbor.tank.Count;
        void Command(int key,int page,int offset=0)
        {
            Set(Get(sailor,"Harbor"),"orderAt",0f);
            Call(session,"HarborOrder",1,sailor,new CoopInput{slot=121,specimen=key,aquarium=page,revision=b.packSerial+offset});
        }
        Command(200,0);Command(100,2,-1);Command(100,10);
        Check(b.pack==null,"no production grants or stale crossings");
        Command(100,0);
        Call(session,"OpenChapter",8,0);Set(session,"listingGroup",8);Call(session,"FillLedger");
        Call(session,"BoardPack");
        for(int j=0;j<6;j++)yield return null;
        EndUI("HarborWalk");
        var buttons=(UnityEngine.UIElements.Button[])Get(session,"stationKeys");
        var aisle=(CoopSession.PackVista)Get(session,"production");
        aisle.WalkDeck(true);
        Call(session,"EditionStep");
        Check(buttons[0].enabledInHierarchy && !buttons[1].enabledInHierarchy && buttons[3].enabledInHierarchy,"shared deck controls respect reach");
        for(int j=0;j<4;j++)yield return null;
        EndUI("HarborHelm");
        Check(Get(session,"production")!=null && b.pack is {trial:true},"cooperative trial deck");
        Call(session,"StopViewing");
        Check(Get(session,"packBar")==null && buttons.All(key=>key==null),"cleared station controls");
        for(int j=0;j<40 && b.pack is {done:false};j++)Command(NextStep(b.pack),0);
        Check(b.pack is {done:true,leg:3} && captain.Harbor.campaigns==null && captain.Harbor.tank.Count==untouched,"trial never grants a campaign or specimen");
        Command(-1,0);
        Command(100,1);
        Call(session,"BoardPack");
        var reefView=(CoopSession.PackVista)Get(session,"production");
        reefView.Swim(b.pack,true);
        for(int k=0;k<8;k++)yield return null;
        Call(session,"EditionStep");
        var swim=(UnityEngine.UIElements.Button)Get(session,"swimBar");
        Check(swim!=null && swim.text.Contains("Overview") && !buttons[3].enabledInHierarchy &&
            buttons[4].enabledInHierarchy && buttons[4].worldBound.xMax<=buttons[4].parent.worldBound.xMax+.5f,"lodge swim controls visible and distance checked");
        EndUI("SwimCrew");
        Call(session,"ToggleBook");
        Call(session,"EditionStep");
        int serialBeforeRead=b.packSerial;
        Call(session,"ChooseStation",1);
        Check(reefView.Reading && !reefView.Swimming && reefView.leaf==1 && b.packSerial==serialBeforeRead,"turning a page sends no voyage command");
        Command(b.pack.Good,1);Command(3,1);
        Call(session,"EditionStep");
        Check(b.pack.leg==1 && reefView.Reading && reefView.leaf==1,"stay on this page as the pod advances");
        Call(session,"ToggleBook");Call(session,"EditionStep");
        Check(buttons[3].text.Contains("Sweep") && !reefView.Reading,"return directly to the ray");
        Call(session,"StopViewing");
        Check(Get(session,"swimBar")==null && Get(session,"watchingPod")==null && buttons.All(item=>item==null),"pod controls released on leaving");
        Command(-1,1);
        Command(100,2);
        Call(session,"BoardPack");
        var breeze=(CoopSession.PackVista)Get(session,"production");
        breeze.Helm(b.pack,true);
        for(int k=0;k<8;k++)yield return null;
        Call(session,"EditionStep");
        Check(breeze.Piloting && !buttons[3].enabledInHierarchy && buttons[4].enabledInHierarchy,"lodge pilot cannot jump the route");
        EndUI("FlightCrew");
        for(int i=0;i<10 && !b.pack.SkyReady;i++)Command(NextStep(b.pack),2);
        bool Pilot(float x,float z,int extra=0)=>(bool)Call(session,"SteerAirship",1,sailor,new CoopInput{
            slot=b.pack.leg,rescueTarget=b.id,revision=b.packSerial+extra,specimen=b.pack.seed,x=x,z=z});
        Check(!Pilot(1,0,-1) && !Pilot(float.NaN,0) && !Pilot(0,1.1f) && b.airship==null,
            "reject stale or unbounded helm commands");
        Check(Pilot(0,1) && b.airship is {pilot:1},"captain at the flight controls");
        var crewRoute=b.airship;
        if(crewRoute!=null)
        {
            crewRoute.pilot=481;
            Check(!Pilot(1,0) && crewRoute.steering==Vector2.up,"crew helm is exclusive");
            crewRoute.broadcast=Time.unscaledTime+2;
            Call(session,"FlyTogether",sailor,b);
            Check(crewRoute.pilot==0 && crewRoute.steering==Vector2.zero,"pilot gone releases the helm");
            Check(Pilot(1,0),"regain the wheel");
            crewRoute.renew=Time.unscaledTime-1;
            Call(session,"FlyTogether",sailor,b);
            Check(crewRoute.pilot==0 && crewRoute.steering==Vector2.zero,"lost input times out");
            Check(Pilot(-1,0) && Pilot(0,0) && crewRoute.pilot==0,"yield the helm");
            breeze.Helm(b.pack,false);
            Call(session,"EditionStep");
            int preflight=b.packSerial;
            Command(3,2);
            Check(preflight==b.packSerial && b.pack.phase==0 && !buttons[3].enabledInHierarchy,
                "overview cannot skip an active flight");
            var destination=CoopSession.PackVista.Delta(b.pack,b.pack.Mooring);
            for(int tick=0;tick<180 && Mathf.Abs(crewRoute.ground.x-destination.x)>.25f;tick++)
                crewRoute.Sail(b.pack,new Vector2(destination.x-crewRoute.ground.x,0),.05f);
            for(int tick=0;tick<200 && !crewRoute.Above(b.pack);tick++)
                crewRoute.Sail(b.pack,destination-crewRoute.ground,.05f);
            var echoShip=JsonUtility.FromJson<CoopSession.PackVista.Airship>(JsonUtility.ToJson(crewRoute));
            Check(echoShip.Valid && echoShip.Above(b.pack) && echoShip.steering==Vector2.zero,
                "shared aircraft reaches the ridge without leaking control input");
            breeze.Helm(b.pack,true);
            breeze.FollowAirship(b.pack,echoShip,.1f);
            Check(breeze.OverLake(b.pack),"other helm sees shared altitude and coordinates");
        }
        Command(3,2);
        Call(session,"EditionStep");
        Check(b.airship==null,"mooring retires live steering");
        Check(b.pack is {phase:1} && !breeze.Piloting,"crew mooring releases flight steering");
        Call(session,"StopViewing");
        Command(-1,2);
        Command(100,3);
        Call(session,"BoardPack");
        var arcade=(CoopSession.PackVista)Get(session,"production");
        arcade.Street(b.pack,true);
        for(int i=0;i<13;i++)arcade.Wander(b.pack,Vector2.up,.05f);
        Call(session,"EditionStep");
        Check(buttons[4].enabledInHierarchy && !buttons[0].enabledInHierarchy,"shared bell reach");
        Command(4,3);
        for(int i=0;i<38;i++)arcade.Wander(b.pack,Vector2.left,.05f);
        Call(session,"EditionStep");
        Check(buttons[0].enabledInHierarchy && !buttons[4].enabledInHierarchy,"shared canal reach");
        Command(0,3);Command(3,3);
        for(int i=0;i<19;i++)arcade.Draw(b.pack,.1f);
        for(int i=0;i<6;i++)yield return null;
        EndUI("CityCrew");
        Command(0,3);Call(session,"EditionStep");
        Check(!arcade.WalkingCity && b.pack.phase==2 && buttons[0].enabledInHierarchy,"shared future through the canal");
        Call(session,"StopViewing");
        Command(-1,3);
        Command(100,6);
        Call(session,"BoardPack");
        var patio=(CoopSession.PackVista)Get(session,"production");
        patio.VisitPark(b.pack,true);
        Call(session,"EditionStep");
        Check(!buttons[1].enabledInHierarchy && buttons[0].enabledInHierarchy,"choose wing from the promenade");
        for(int i=0;i<29;i++)patio.PromenadeStep(b.pack,new Vector2(-1,.51f),.065f);
        Call(session,"EditionStep");
        Check(patio.ParkReach(b.pack,1) && buttons[1].enabledInHierarchy,"arrive at first exhibit");
        Command(1,6);
        Command(3,6);
        for(int k=0;k<7;k++)yield return null;
        EndUI("ParkCrew");
        Check(captain.Harbor.tank.Count==untouched && b.pack.phase==1,"crew tour leaves collection alone");
        Call(session,"StopViewing");
        Command(-1,6);
        var original=doc;
        var texture=ui;
        original.panelSettings.targetTexture=null;
        var title=LanternWatchMenu.Create(session.gameObject.scene,"LanternWatch",185,false,out var root);
        BeginUI(root);
        var column=UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.VisualElement>(root,"column");
        var control=UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Button>(root,"expansions");
        for(int k=0;k<5;k++)yield return null;
        Check(control.resolvedStyle.display==UnityEngine.UIElements.DisplayStyle.None,"expansion shelf hidden on the live title");
        // As in TitleCheck, open only the isolated preview to verify its layout.
        control.RemoveFromClassList("hidden");
        for(int k=0;k<5;k++)yield return null;
        EndUI("TitleShelf");
        Check(control.resolvedStyle.display==UnityEngine.UIElements.DisplayStyle.Flex &&
            control.worldBound.yMin>=0 && control.worldBound.yMax<root.worldBound.yMax,"expansion button fits the preview");
        control.AddToClassList("hidden");
        column.style.display=UnityEngine.UIElements.DisplayStyle.None;
        yield return RegionChartFrame(root,title.transform);
        column.style.display=UnityEngine.UIElements.DisplayStyle.None;
        mock.allowed=DockRight.Absent;
        using(var notes=new ExpansionCabin(root,title.transform,mock,null))
        {
            notes.Select(1);
            Call(notes,"ChangeView");
            Call(notes,"Drive",1);
            var album=(CoopSession.PackVista)Get(notes,"scene");
            Check(album.Reading && album.leaf==1 && ((PackRun)Get(notes,"playing")).WildCount==9 &&
                !((UnityEngine.UIElements.Button)Get(notes,"launch")).enabledSelf,"read personal notes without owning the voyage");
            for(int k=0;k<5;k++){notes.Tick();yield return null;}
            EndUI("ChorusNotes");
            mock.account++;
            Set(notes,"next",0f);notes.Tick();
            Check(!(bool)Get(notes,"atlas") && ((PackRun)Get(notes,"playing")).WildCount==0,"hide prior player's notes on switch");
            mock.account--;
        }
        mock.allowed=DockRight.Active;
        var cabin=new ExpansionCabin(root,title.transform,null,null);
        for(int game=0;game<10;game++)
        {
            cabin.Select(game);
            for(int j=0;j<5;j++){cabin.Tick();yield return null;}
            EndUI("Expansion"+game);
            if(game is 1 or 6 or 8 or 9)
            {
                var vista=(CoopSession.PackVista)Get(cabin,"scene");
                var floor=(Mesh)Get(vista,"sandbar");
                var district=(Transform)Get(vista,"blocks");
                var seaFloor=district.Find("Sand and shell grit");
                Check(seaFloor && floor && seaFloor.GetComponent<MeshFilter>().sharedMesh==floor &&
                    floor.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Normal) &&
                    floor.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent) &&
                    floor.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord2),
                    "shelf has relief and an independent lamp channel "+game);
                var sandPaint=new MaterialPropertyBlock();
                var bed=seaFloor.GetComponent<MeshRenderer>();
                bed.GetPropertyBlock(sandPaint);
                Check(bed.sharedMaterial.shader.name=="BelowTheSurface/Saltglass" && sandPaint.GetVector("_Petrel").w==60,
                    "sand uses the channel finish outside the furniture atlas "+game);
                var roots=district.GetComponentsInChildren<Transform>(true)
                    .Where(t=>t.name=="Basalt and sea grass").ToArray();
                Check(roots.Length>0 && roots.All(t=>{
                    var p=t.localPosition;
                    float gap=(float)Call(vista,"SandLevel",p.x,p.z)-p.y;
                    return gap>0 && gap<.15f;
                }),"outcrops seat below the local ripples "+game);
            }
            Call(cabin,"Begin",true);
            var r=(PackRun)Get(cabin,"playing");
            if(game==3)
            {
                var city=(CoopSession.PackVista)Get(cabin,"scene");
                Call(cabin,"ChangeView");
                int old=r.version;
                Call(cabin,"Drive",4);
                Check(city.WalkingCity && old==r.version,"start out of reach of the bell");
                for(int i=0;i<12;i++)city.Wander(r,Vector2.up,.05f);
                for(int i=0;i<5;i++){cabin.Tick();yield return null;}
                EndUI("TowerStreet");
                Check(city.AtStation(r,4) && !city.AtStation(r,0),"tower accepts a keepsake from the landing");
                Call(cabin,"Drive",4);
                Call(cabin,"Drive",1);
                Call(cabin,"Drive",3);
                for(int tick=0;tick<21;tick++)city.Draw(r,.1f);
                for(int i=0;i<5;i++){cabin.Tick();yield return null;}
                EndUI("TowerFlood");
                Check(city.WalkingCity && r.phase==1 && r.second==1 && city.AtStation(r,1),"swim at the same arch after the flood");
                Call(cabin,"Drive",1);
                for(int i=0;i<6;i++){cabin.Tick();yield return null;}
                void ClearStand(int token)
                {
                    var stand=(Transform)Get(city,"plinth");
                    var objects=(Transform[])Get(city,"tokens");
                    float low=objects[token].GetComponentsInChildren<MeshRenderer>().Min(m=>m.bounds.min.y);
                    float high=stand.GetComponentsInChildren<MeshRenderer>().Max(m=>m.bounds.max.y);
                    Check(objects.Count(item=>item.gameObject.activeInHierarchy)==1 && objects[token].gameObject.activeInHierarchy &&
                        low>=high-.018f && low<high+.065f,"visible keepsake above stand "+token+" gap "+(low-high));
                }
                EndUI("TowerHeir");
                ClearStand(0);
                Check(r.phase==2 && !city.WalkingCity && r.CityPage==3,"read the first branch with the chart");
                Call(cabin,"Drive",0);
                for(int n=1;n<3;n++)
                {
                    Call(cabin,"Drive",n-1);
                    for(int step=0;step<=n;step++)Call(cabin,"Drive",4);
                    Call(cabin,"Drive",3);
                    Call(cabin,"Drive",n-1);
                    for(int i=0;i<6;i++){cabin.Tick();yield return null;}
                    EndUI("TowerToken"+n);
                    ClearStand(n);
                    Call(cabin,"Drive",2);
                    for(int i=0;i<4;i++){cabin.Tick();yield return null;}
                    EndUI("TowerArchive");
                    Check(r.phase==3 && r.HasFuture(r.FutureSeen) && r.third==n,"compare two timelines "+n);
                    Call(cabin,"Drive",2);
                    Call(cabin,"Drive",0);
                }
                Check(r.done && r.SavedStreets==3,"three trial histories");
            }
            if(game==2)
            {
                var pilot=(CoopSession.PackVista)Get(cabin,"scene");
                Call(cabin,"ChangeView");
                Check(pilot.Piloting && !pilot.AtStation(r,3),"need to reach crater first");
                int before=r.version;
                Call(cabin,"Drive",3);
                Check(r.version==before,"mooring rejected over open water");
                for(int step=0;step<8 && !r.SkyReady;step++)Call(cabin,"Drive",NextStep(r));
                Check(r.SkyReady,"rigged for crossing");
                var peaks=(Transform[])Get(pilot,"peaks");
                Vector2 Location(int n)=>new(peaks[n].localPosition.x,peaks[n].localPosition.z);
                Vector2 Here()=>pilot.FlightPosition;
                for(int i=0;i<162;i++)pilot.Sail(r,Location(r.Vortex)-Here(),.05f);
                Check(Mathf.Abs((Location(r.Vortex)-Here()).magnitude-4.3f)<.011f,"spout pushes back");
                for(int i=0;i<174;i++)pilot.Sail(r,Vector2.down,.05f);
                Check(Here().y> -5,"storm cuts off Saltglass");
                for(int i=0;i<132 && Mathf.Abs(Here().x-Location(r.Mooring).x)>.3f;i++)
                    pilot.Sail(r,new Vector2(Location(r.Mooring).x-Here().x,0),.05f);
                for(int i=0;i<6;i++){cabin.Tick();yield return null;}
                EndUI("Flight");
                for(int i=0;i<168 && !pilot.OverLake(r);i++)pilot.Sail(r,Location(r.Mooring)-Here(),.05f);
                for(int i=0;i<5;i++){cabin.Tick();yield return null;}
                EndUI("FlightRidge");
                Check(pilot.OverLake(r) && pilot.AtStation(r,3),"wind, ridge and altitude ready");
                if(!pilot.OverLake(r))Call(cabin,"ChangeView");
            }
            if(game==1)
            {
                var podScene=(CoopSession.PackVista)Get(cabin,"scene");
                podScene.Swim(r,true);
                for(int species=0;species<3;species++)
                {
                    if(species!=0)Call(cabin,"Drive",3);
                    Call(cabin,"Drive",r.Good);
                    int advance=species==0?3:4;
                    podScene.Paddle(r,Vector2.zero,.05f);
                    var originalVersion=r.version;
                    Call(cabin,"Drive",advance);
                    Check(r.version==originalVersion && !podScene.AtStation(r,advance),"swim to the signal first "+species);
                    for(int tick=0;tick<5;tick++){cabin.Tick();yield return null;}
                    EndUI("SwimStart"+species);
                    for(int tick=0;tick<92 && !podScene.InReach(r);tick++)
                    {
                        var xy=(Vector2)Get(podScene,"position");
                        float x=species==0?-2.236f:(r.Good-1)*(species==1?1.824f:1.742f);
                        float y=species==0?.621f:species==1?-.47f:1.25f;
                        podScene.Paddle(r,new Vector2(x,y)-xy,.056f);
                        podScene.Draw(r,.056f);
                    }
                    for(int tick=0;tick<8;tick++){cabin.Tick();yield return null;}
                    EndUI("SwimReach"+species);
                    Check(podScene.AtStation(r,advance) && podScene.InReach(r),"reached the signal "+species);
                    Call(cabin,"Drive",advance);
                    Check(r.leg==species+1,"crossing from inside the pod "+species);
                }
                Check(r.done && !podScene.Swimming,"last reply returns controls");
                Call(cabin,"Drive",0);
                podScene.Swim(r,true);
                Call(cabin,"ChangeView");
                Check(podScene.Reading && !podScene.Swimming,"notes release the camera");
                Call(cabin,"ChangeView");
            }
            if(game==0)
            {
                var deck=(CoopSession.PackVista)Get(cabin,"scene");
                deck.WalkDeck(true);
                Check(deck.AtStation(r,2) && deck.AtStation(r,0) && !deck.AtStation(r,1),"telegraph start");
                Call(cabin,"Drive",1);
                Check(r.second==0,"cannot reach canvas from chart desk");
                for(int k=0;k<6;k++){cabin.Tick();yield return null;}
                EndUI("MarketHelm");
                deck.MoveOnDeck(Vector2.zero,180,0,0);
                for(int k=0;k<14;k++)deck.MoveOnDeck(Vector2.up,0,0,.1f);
                Check(!deck.AtStation(r,0) && deck.AtStation(r,1),"walk to awnings");
                Call(cabin,"Drive",1);
                Check(r.second==1,"winch moves canvas");
                deck.MoveOnDeck(Vector2.zero,68,-7,0);
                for(int k=0;k<14;k++){cabin.Tick();yield return null;}
                EndUI("MarketAisle");
                deck.MoveOnDeck(Vector2.zero,-68,7,0);
                for(int k=0;k<36;k++)deck.MoveOnDeck(Vector2.up,0,0,.1f);
                float rail=((Vector3)Get(deck,"stepPoint")).z;
                Check(rail is >3.39f and <3.48f,"cannot fall through bow rail "+rail);
                for(int k=0;k<5;k++)deck.MoveOnDeck(Vector2.down,0,0,.1f);
                for(int k=0;k<6;k++){cabin.Tick();yield return null;}
                EndUI("MarketGate");
                deck.WalkDeck(false);
            }
            if(game==7)
            {
                var hullPreview=(CoopSession.PackVista)Get(cabin,"scene");
                int initialVessel=r.YardHull;
                for(int hull=0;hull<3;hull++)
                {
                    for(int k=0;k<5;k++){cabin.Tick();yield return null;}
                    EndUI("Retired"+r.YardHull);
                    var vessels=(Transform[])Get(hullPreview,"packets");
                    Check(vessels.Count(x=>x && x.gameObject.activeInHierarchy)==1 &&
                        vessels[r.YardHull].gameObject.activeInHierarchy,"one selected vessel "+r.YardHull);
                    if(r.YardHull==2)
                    {
                        var wheels=(Transform[])Get(hullPreview,"paddles");
                        var beforeSpin=wheels[0].localRotation;
                        hullPreview.Draw(r,.1f);
                        Check(Quaternion.Angle(beforeSpin,wheels[0].localRotation)>2 &&
                            Quaternion.Angle(wheels[0].localRotation,wheels[1].localRotation)<.1f,"synchronized paddle wheels");
                    }
                    Call(cabin,"Drive",1);
                }
                Check(r.YardHull==initialVessel,"ship selector wraps without making a sale");
            }
            for(int j=0;j<(game==4?150:66) && !r.done;j++)
            {
                int priorPhase=r.phase;
                Call(cabin,"Drive",NextStep(r));cabin.Tick();
                if(game==9 && r.leg==0 && (priorPhase!=r.phase || r.phase==4 && r.Fitted(r.Cabin)))
                {
                    var trainView=(CoopSession.PackVista)Get(cabin,"scene");
                    for(int i=0;i<14;i++)trainView.Draw(r,.1f);
                    for(int i=0;i<5;i++){cabin.Tick();yield return null;}
                    EndUI("Express"+r.phase+"Car"+r.Cabin);
                    if(r.phase==1 && priorPhase!=1)
                    {
                        Call(cabin,"ChangeView");
                        Check(trainView.InAisle && trainView.NearCar==0 && trainView.AtStation(r,1) && !trainView.AtStation(r,3),"walk to the first ticket");
                        for(int k=0;k<3;k++)
                        {
                            for(int i=0;i<5;i++){cabin.Tick();yield return null;}
                            EndUI("Aisle"+k);
                            Check(trainView.NearCar==k && trainView.AtStation(r,1),"walk to passenger "+k);
                            Call(cabin,"Drive",1);cabin.Tick();
                            Check(r.CheckedSeat(r.CarAt(k)) && !trainView.AtStation(r,1) && r.third==0,"confirm ticket at car "+k);
                            if(k==0)
                            {
                                for(int i=0;i<9;i++)trainView.RailStep(Vector2.right,.1f);
                                Check(!trainView.AtStation(r,1),"cannot stamp through the coupling");
                                for(int i=0;i<3;i++){cabin.Tick();yield return null;}
                                EndUI("AisleJoin");
                                for(int i=0;i<8;i++)trainView.RailStep(Vector2.right,.1f);
                                for(int i=0;i<4;i++)trainView.RailStep(Vector2.zero,.1f);
                            }
                            else if(k==1)
                            {
                                Call(cabin,"Drive",0);
                                for(int i=0;i<45;i++)trainView.RailStep(Vector2.zero,.1f);
                            }
                        }
                        Check(r.choice==7 && trainView.AtStation(r,3),"walker can now ring the bell");
                        Call(cabin,"Drive",3);cabin.Tick();
                        Check(r.phase==2 && !trainView.InAisle,"leave the aisle on departure");
                        for(int i=0;i<3 && r.second!=r.RailPlatform;i++)Call(cabin,"Drive",0);
                        Call(cabin,"Drive",1);
                        for(int i=0;i<6;i++){cabin.Tick();yield return null;}
                        Check(r.Charging && !r.Level && r.Sane,"conductor opens pressure valves at the stamped platform");
                        EndUI("PressureJunction");
                        for(int i=0;i<12 && r.Charging && !r.Level;i++)
                        {
                            int a=r.Gauge(r.CarAt(r.sluice-1)),z=r.Gauge(r.CarAt(r.sluice%3));
                            Call(cabin,"Drive",a>2 && z<2?1:a<2 && z>2?2:0);
                            cabin.Tick();
                        }
                        Check(r.Charging && r.Level && r.Actions()[3]=="Bypass","valves balanced through cabin controls");
                        for(int i=0;i<4;i++){cabin.Tick();yield return null;}
                        EndUI("PressureDoor");
                        Call(cabin,"Drive",4);
                        Check(!r.Charging && r.phase==2 && r.Actions()[3]=="Depart","return to timetable from a balanced siding");
                    }
                }
                if(game==8 && r.Cutting && priorPhase!=2)
                {
                    for(int i=0;i<4;i++){cabin.Tick();yield return null;}
                    EndUI("CinemaEdit");
                    var doubleStage=(CoopSession.PackVista)Get(cabin,"scene");
                    var extra=(Transform)Get(doubleStage,"standIn");
                    var role=new CoopSession.StageRole{actor=2,marks=2<<(3*r.SceneId(r.edit))};
                    doubleStage.LiveStunt(role);
                    for(int i=0;i<6;i++){cabin.Tick();yield return null;}
                    Check(extra.gameObject.activeSelf,"stunt suit in the selected shot");
                    EndUI("GuestDouble");
                    doubleStage.LiveStunt(default);
                    cabin.Tick();
                    Check(extra.gameObject.activeSelf==(r.doubleAct!=0),"suit returns to authored setting");
                }
                if(game==7 && priorPhase!=r.phase && r.phase==1)
                {
                    var deckhand=(CoopSession.PackVista)Get(cabin,"scene");
                    Call(cabin,"ChangeView");
                    for(int k=0;k<6;k++){cabin.Tick();yield return null;}
                    EndUI("YardWalk"+r.YardHull);
                    int revision=r.version;
                    Check(deckhand.OnLiner && deckhand.AtStation(r,1) && !deckhand.AtStation(r,2),"aboard midships "+r.YardHull);
                    Call(cabin,"Drive",2);
                    Check(revision==r.version,"cannot brace the distant station from the deck");
                    for(int k=0;k<36;k++)deckhand.PaceDeck(Vector2.right,.093f);
                    Check(deckhand.AtStation(r,2) && !deckhand.AtStation(r,0) &&
                        ((Vector2)Get(deckhand,"surveyPoint")).x<1.59f,"rail retains inspector at final station");
                    for(int k=0;k<42;k++)deckhand.PaceDeck(Vector2.left,.093f);
                    Check(deckhand.AtStation(r,0),"walk from bow to stern");
                    Call(cabin,"ChangeView");
                    Check(!deckhand.OnLiner && deckhand.AtStation(r,2),"overview restored after inspection");
                }
                if(game==7 && priorPhase!=r.phase && (r.leg==0 || r.leg==1 && r.phase>=4 || r.phase is 7 or 2 or 4))
                {
                    var yardView=(CoopSession.PackVista)Get(cabin,"scene");
                    for(int i=0;i<(r.phase==5?15:12);i++)yardView.Draw(r,.1f);
                    for(int i=0;i<4;i++){cabin.Tick();yield return null;}
                    EndUI("Yard"+r.leg+"Stage"+r.phase);
                    if(r.phase==7)EndUI("YardLock"+r.YardHull);
                    if(r.phase==4)EndUI("YardRig"+r.YardHull);
                }
                if(game==6 && r.leg==0 && r.phase!=priorPhase)
                {
                    var parkView=(CoopSession.PackVista)Get(cabin,"scene");
                    for(int i=0;i<14;i++)parkView.Draw(r,.1f);
                    for(int i=0;i<5;i++){cabin.Tick();yield return null;}
                    EndUI("ParkStage"+r.phase);
                    if(r.phase==2)
                    {
                        float child=((Camera)Get(parkView,"lens")).transform.localPosition.y;
                        Call(cabin,"Drive",1);cabin.Tick();
                        float adult=((Camera)Get(parkView,"lens")).transform.localPosition.y;
                        Check(adult>child+.57f,"child-height view below the guide");
                        Call(cabin,"Drive",1);
                    }
                }
                if(game==5 && !r.done && ((priorPhase!=r.phase && r.phase>0) || (r.phase==0 && r.leg==0 && r.second!=0)))
                {
                    var beacon=(CoopSession.PackVista)Get(cabin,"scene");
                    for(int tick=0;tick<10;tick++)beacon.Draw(r,.11f);
                    if(r.phase==1)
                    {
                        Call(cabin,"Drive",4);
                        float held=beacon.BearingTime;
                        for(int tick=0;tick<11;tick++)beacon.Draw(r,.1f);
                        Check(held==beacon.BearingTime && r.HoldChart,"frozen chart "+r.leg);
                        Call(cabin,"Drive",4);
                        beacon.Draw(r,.1f);
                        Check(beacon.BearingTime<.12f,"flash sequence rewound "+r.leg);
                    }
                    for(int i=0;i<5;i++){cabin.Tick();yield return null;}
                    EndUI(r.phase==0?"WatchDay"+r.second:"Watch"+r.phase);
                }
                if(game==4 && priorPhase!=r.phase && (r.phase==1 || r.phase==4 || r.Escort || r.leg==0))
                {
                    var pulse=(CoopSession.PackVista)Get(cabin,"scene");
                    for(int tick=0;tick<14;tick++)pulse.Draw(r,.081f);
                    for(int i=0;i<6;i++){cabin.Tick();yield return null;}
                    EndUI("Probe"+r.leg+"Phase"+r.phase);
                    var current=(Transform)Get(pulse,"brook");
                    Check(current.gameObject.activeSelf==r.Escort,"visible channel "+r.phase);
                    if(r.Escort)
                    {
                        var jet=(Transform)Get(pulse,"jetRing");
                        var cove=(Transform)Get(pulse,"twinRing");
                        Check((jet.position-cove.position).sqrMagnitude>.23f && cove.gameObject.activeInHierarchy &&
                            !((Transform)Get(pulse,"listener")).gameObject.activeSelf,"escort routes visible and separated "+r.Patient);
                    }
                    if(r.phase==1)
                    {
                        var tissues=(Transform[])Get(pulse,"halls");
                        Check(tissues.Count(p=>p.gameObject.activeInHierarchy)==1 && tissues[r.Patient].gameObject.activeInHierarchy,
                            "one anatomy in view "+r.Patient);
                    }
                }
                if(game==2 && ((r.phase!=priorPhase && r.leg==0) || r.done))
                {
                    var view=(CoopSession.PackVista)Get(cabin,"scene");
                    for(int tick=0;tick<18;tick++)view.Draw(r,.1f);
                    for(int k=0;k<6;k++){cabin.Tick();yield return null;}
                    EndUI(r.done?"Bothy":"Crater"+r.phase);
                    if(r.phase==4)
                    {
                        for(int gear=1;gear<=2;gear++)
                        {
                            Call(cabin,"Drive",gear);
                            for(int i=0;i<5;i++){cabin.Tick();yield return null;}
                            EndUI("CampGear"+gear);
                        }
                        int oldHull=r.Airframe;
                        Call(cabin,"Drive",4);
                        for(int rig=0;rig<3;rig++)
                        {
                            Call(cabin,"Drive",rig);
                            for(int i=0;i<7;i++){cabin.Tick();yield return null;}
                            var tools=(Transform[])Get(view,"flightTools");
                            Check(r.ShownRig==rig && r.Airframe==oldHull && tools[rig] && tools[rig].gameObject.activeInHierarchy &&
                                tools.Count(part=>part && part.gameObject.activeInHierarchy)==1,"one installed airship preview "+rig);
                            EndUI("SkyRig"+rig);
                        }
                        var propellers=(Transform[])Get(view,"screws");
                        foreach(var screw in propellers)
                        {
                            // Count imported guard vertices in the spinner's plane.
                            // This catches a mirrored Z attachment even when both shafts turn.
                            int hits=0;
                            foreach(var part in screw.parent.GetComponentsInChildren<MeshFilter>())
                            {
                                if(propellers.Any(p=>part.transform.IsChildOf(p)))continue;
                                using var engineData=MeshUtility.AcquireReadOnlyMeshData(part.sharedMesh);
                                using var guardPoints=new Unity.Collections.NativeArray<Vector3>(part.sharedMesh.vertexCount,Unity.Collections.Allocator.Temp);
                                engineData[0].GetVertices(guardPoints);
                                for(int ix=0;ix<guardPoints.Length;ix++)
                                {
                                    var q=screw.InverseTransformPoint(part.transform.TransformPoint(guardPoints[ix]));
                                    if(Mathf.Abs(q.z)<.031f && Mathf.Abs(new Vector2(q.x,q.y).magnitude-.633f)<.029f)hits++;
                                }
                            }
                            Check(hits>225,"engine shaft centered in the safety ring "+hits);
                        }
                        var previousSpin=propellers[0].localRotation;
                        yield return new WaitForSecondsRealtime(.15f);
                        view.Draw(r,.1f);
                        Check(Quaternion.Angle(propellers[0].localRotation,previousSpin)>.1f &&
                            propellers[0].parent==propellers[1].parent,"independent counter-rotating propellers");
                        Call(cabin,"Drive",3);
                        Check(r.Airframe==2 && r.first==2 && r.phase==4 && r.inspectRig==0,"fitting engine keeps lamp selected");
                    }
                }
                if(game==0 && r.leg==1 && r.second==0)
                {
                    for(int k=0;k<6;k++){cabin.Tick();yield return null;}
                    EndUI("March");
                }
                if(game==1 && r.leg>0 && r.leg<3)
                {
                    for(int k=0;k<4;k++){cabin.Tick();yield return null;}
                    EndUI("Wild"+r.leg);
                }
            }
            Check(r.done && r.leg==3,"trial ready "+game);
            if(game==6)
            {
                Call(cabin,"Drive",0);
                Check(!r.done && r.Park==0 && !r.parkCrew && r.visited==0,"empty lot after trial replay");
            }
            if(game==5)
            {
                Call(cabin,"Drive",0);
                Check(r.signals==0 && r.stations==0 && r.station==0,"temporary station reset");
            }
            if(game==4)
            {
                Check(r.Records==3,"each patient has a distinct case");
                Call(cabin,"Drive",0);
                Check(!r.done && r.Records==0 && r.FoldNotes==0,"temporary case notes cleared");
            }
            if(game==3)
            {
                Call(cabin,"Drive",0);
                Check(r.SavedStreets==0 && !r.done && r.latest==0,"trial does not retain the street archive");
            }
            if(game==2)
            {
                Call(cabin,"Drive",0);
                Check(!r.done && r.strata==0 && r.outpost==0 && r.flightRig==0 && r.inspectRig==0 && r.Airframe==r.Type,
                    "airship trial replay starts clean");
            }
            if(game==0)
            {
                var deck=(CoopSession.PackVista)Get(cabin,"scene");
                for(int tick=0;tick<21;tick++)deck.Draw(r,.1f);
                Check((float)Get(deck,"doors")==1 && ((Transform[])Get(deck,"signs")).Count(s=>s)==1,"gate opens and one shop settles");
                for(int k=0;k<6;k++){cabin.Tick();yield return null;}
                EndUI("MarketCharter");
                Call(cabin,"Drive",0);
                Check(!r.done && r.charters==0 && r.visited==0,"trial replay clears temporary residents");
            }
            if(game==1)
            {
                var wildlife=(CoopSession.PackVista)Get(cabin,"scene");
                var young=(Transform)Get(wildlife,"calf");
                for(int k=0;k<24;k++)wildlife.Draw(r,.1f);
                Check(young.gameObject.activeSelf && young.localPosition.x<2.24f,"calf comes alongside after final reply");
                int initialVersion=r.version;
                string before=JsonUtility.ToJson(r);
                wildlife.Fieldbook(r,true);
                for(int i=0;i<9;i++)
                {
                    Call(cabin,"Drive",1);
                    for(int tick=0;tick<4;tick++){cabin.Tick();yield return null;}
                    EndUI("WildPage"+wildlife.leaf);
                    int page=wildlife.leaf;
                    Check(page is >=0 and <9 && ((Transform[])Get(wildlife,"players"))[page/3].gameObject.activeSelf &&
                        r.WildText(page).StartsWith("Unobserved")==!r.WildPage(page),"illustrated record "+i);
                }
                wildlife.Fieldbook(r,false);Call(cabin,"Refresh",true);
                Check(r.version==initialVersion && before==JsonUtility.ToJson(r) && r.WildCount==3,"local wildlife journal does not mutate trip");
            }
            if(game==8)
            {
                var projector=(CoopSession.PackVista)Get(cabin,"scene");
                for(int shot=0;shot<3;shot++)
                {
                    for(int frame=0;frame<(shot==0?10:37);frame++)projector.Draw(r,.1f);
                    cabin.Tick();yield return null;yield return null;
                    Check(projector.Subtitle.StartsWith((shot+1)+" / 3"),"screen camera "+shot);
                    EndUI("Cinema"+shot);
                }
                Call(cabin,"Drive",4);
                cabin.Tick();
                Check(projector.Subtitle.StartsWith("1 / 3") && r.frames==3,"replay authored captions without extra shots");
                r.premiere=50;projector.SyncFilm(r,58.2f);projector.Draw(r,.1f);
                Check(projector.Subtitle.StartsWith("3 / 3") && r.frames==3,"join a screening eight seconds late");
                projector.SyncFilm(r,51);projector.Draw(r,.1f);
                Check(projector.Subtitle.StartsWith("1 / 3"),"restored clock syncs the screening");
                r.premiere=0;
            }
        }
        yield return PreviewCrewRoutes(cabin);
        cabin.Dispose();cabin.Dispose();
        Check(!cabin.Open && b.pack==null && Get(session,"production")==null,"release two cameras");
        doc.panelSettings.targetTexture=null;
        Destroy(ui);Destroy(title.gameObject);
        doc=original;ui=texture;
        original.panelSettings.targetTexture=texture;
        Call(session,"CloseLedger");
    }

    IEnumerator PreviewCrewRoutes(ExpansionCabin cabin)
    {
        PackRun Tour(int game)
        {
            cabin.Select(game);
            Call(cabin,"Begin",true);
            return (PackRun)Get(cabin,"playing");
        }
        void Push(int n){Call(cabin,"Drive",n);cabin.Tick();}
        IEnumerator Capture(string name)
        {
            var stage=(CoopSession.PackVista)Get(cabin,"scene");
            var run=(PackRun)Get(cabin,"playing");
            for(int i=0;i<15;i++)stage.Draw(run,.064f);
            for(int i=0;i<6;i++){cabin.Tick();yield return null;}
            EndUI("Study"+name);
            Check(run.Sane && ((Camera)Get(stage,"lens")).enabled,"working camera "+name);
        }
        var street=Tour(3);
        Push(1);Push(4);Push(3);Push(4);
        Check(street.Meeting,"find the resident on the proposed branch");
        Push(0);
        yield return Capture("Alley");
        Push(1);
        Check(street.phase==2,"resident clue reaches the landing");
        yield return Capture("Account");
        var light=Tour(5);
        for(int i=0;i<40 && light.phase!=4;i++)Push(NextStep(light));
        Check(light.phase==4,"reach the reef workshop");
        Push(4);Push(light.AnswerPipe);
        Check(light.phase==5,"listen for the return on the selected pipe");
        yield return Capture("Taps");
        Push(3);
        Check(light.phase==6,"open the keeper lift");
        yield return Capture("Sling");
        var wing=Tour(6);
        for(int i=0;i<30 && wing.phase!=3;i++)Push(NextStep(wing));
        Push(2);
        Check(wing.phase==4,"rehearsal behind the glass");
        for(int i=0;i<3 && wing.ReefProfile(wing.first)!=wing.PreferredBed;i++)Push(0);
        for(int i=0;i<3 && wing.Arrangement!=wing.PreferredSeats;i++)Push(1);
        for(int i=0;i<3 && wing.SwimRoute!=wing.PreferredRoute;i++)Push(2);
        Check(wing.Interest==3,"visitors can see the entire route");
        yield return Capture("Guide");
        Push(3);
        Check(wing.phase==3,"return to pumps after placing the new furniture");
        for(int kind=1;kind<=2;kind++)
        {
            var reel=Tour(8);
            for(int k=0;k<kind*3;k++)Push(0);
            Push(1);Push(3);
            for(int k=0;k<=kind*3;k++)Push(2);
            Check(reel.phase==1 && reel.FilmSubject==kind,"new documentary cast "+kind);
            yield return Capture("Subject"+kind);
        }
    }
    IEnumerator OffingTrial(object sailor,CoopSession.Berth b,FishingProfile captain)
    {
        var log=captain.Harbor.Offing;
        var fake=new HarborLog();
        var pass=fake.Offing;
        Check(!pass.Allows(fake,0,0) && !pass.Allows(fake,4,0) && !pass.Allows(fake,8,0),"no invented earlier voyage");
        pass.Remember(3,1,4,18,24,-14,new[]{Vector3.back,Vector3.zero,Vector3.one});
        pass.legacy=135;fake.Pilot.visits=2;
        var safe=new SidePass(6,29,1);
        safe.Move(7);Check(safe.lost && !safe.Move(1),"a noisy promise ends only the rehearsal");
        string Cross(int game,int seed,int kit,int photo)
        {
            var side=new SidePass(game,seed,kit);
            var code=new System.Text.StringBuilder();
            code.Append((char)('0'+kit)).Append(photo.ToString("D6"));
            while(!side.home && !side.lost && side.ticks<360)
            {
                float diff=side.Gate(side.leg)-side.x;
                int key=Mathf.Abs(diff)<.049f?1:diff>0?2:0;
                if(side.Window && Mathf.Abs(side.speed)<.19f)key+=3;
                if(!side.Move(key))break;
                code.Append((char)('0'+key));
            }
            return code.ToString();
        }
        for(int mode=0;mode<8;mode++)
        for(int kit=0;kit<(mode==6?8:3);kit++)
        {
            int photo=mode==7 && kit>0?79451:0;
            var text=mode==0?OffingEscape(pass,kit):Cross(mode,pass.VoyageSeed(mode,271,photo),kit,photo);
            Check(pass.Save(fake,mode,271,text) && !pass.Save(fake,mode,271,text+"0") && pass.Best(mode)>0,"replay side passage "+mode+" / "+kit);
        }
        Check(pass.chart==79451 && pass.terms==255 && pass.taken==255 && pass.wins==29,"eight voyages and all charter combinations");
        int tier=captain.SuitIndex,fleet=captain.Harbor.fleet;
        // Exercise the comparison camera without granting the production profile a near miss.
        captain.Harbor.offing=pass;
        try
        {
            Call(session,"OpenChapter",2,0);Set(session,"listingGroup",8);Call(session,"FillLedger");
            Call(session,"OpenSide",0,0);
            var preview=Get(session,"sideView");
            var exercise=preview!=null?Get(preview,"exercise"):null;
            Check(exercise!=null,"launch from a known low-air observation");
            if(exercise!=null)
            {
                Call(exercise,"Reset",1);
                var path=OffingEscape(pass,1,true);
                for(int j=2;j<path.Length;j++)
                {
                    Call(exercise,"Step",path[j]);
                    if(j==path.Length/2)
                    {
                        for(int n=0;n<4;n++)yield return null;
                        EndUI("OffingVent");
                    }
                }
                for(int n=0;n<4;n++)yield return null;
                Check(((Transform)Get(exercise,"chart")).gameObject.activeInHierarchy &&
                    ((OffingDive)Get(exercise,"run")).home,"vent drill comparison on return");
                EndUI("OffingCompare");
            }
        }
        finally
        {
            Call(session,"StopViewing");Call(session,"CloseLedger");
            captain.Harbor.offing=log;
        }
        // Practice earns a skiff score only. Carry a rig forward by really
        // crossing the sandbar, gathering both pieces and solving the bench.
        var voyage=CastawayEscape(log,b.routeSeed,1,false,true);
        void Send(string tape,int serial)
        {
            Set(Get(sailor,"Harbor"),"orderAt",0f);
            Call(session,"HarborOrder",1,sailor,new CoopInput{slot=120,specimen=1,revision=serial,identity=tape});
        }
        int before=log.revision;
        Send("bad",before);Send(voyage,before-1);
        Check(log.revision==before,"malformed and stale rehearsal ignored");
        Call(session,"OpenChapter",2,0);Set(session,"listingGroup",8);Call(session,"FillLedger");
        Call(session,"OpenSide",1,0);
        var scene=Get(session,"sideView");
        Check(scene!=null,"side voyage stage");
        if(scene!=null)
        {
            for(int i=0;i<7;i++)yield return null;
            EndUI("Offing");
            var beach=Get(scene,"beach");
            int split=voyage.IndexOf('.');
            bool ashore=true;
            foreach(char key in voyage.Substring(1,split-1))ashore&=(bool)Call(beach,"Step",key);
            Check(ashore && ((CastawayRun)Get(beach,"run")).Built,"the beacon is assembled on shore before launching");
            Set(beach,"launched",true);
            Call(scene,"Reset",1);
            foreach(var key in voyage.Skip(split+8))Call(scene,"Step",key-'0');
            Check(Get(scene,"tape").ToString()==voyage && ((SidePass)Get(scene,"run")).home,
                "the visible skiff and the host share the complete shore and sailing record");
            for(int i=0;i<6;i++)yield return null;
            EndUI("Salvage");
        }
        Call(session,"StopViewing");
        for(int mode=2;mode<4;mode++)
        {
            Call(session,"OpenSide",mode,0);
            var passage=Get(session,"sideView");
            for(int rule=0;rule<3;rule++)
            {
                Call(passage,"Reset",rule);
                for(int j=0;j<5;j++)yield return null;
                EndUI((mode==2?"Draft":"WaterRule")+rule);
            }
            Call(session,"StopViewing");
        }
        yield return VerifyLongVoyageView(b);
        Send(voyage,before);Send(voyage,before);
        Call(session,"StopViewing");Call(session,"CloseLedger");
        Check(log.wins==1 && log.escape==2 && log.shoreWins==1 && captain.SuitIndex==tier && captain.Harbor.fleet==fleet && Get(session,"sideView")==null,"one side outcome without touching suit and fleet");
    }

    IEnumerator SignalTrial(object sailor,CoopSession.Berth b,FishingProfile captain)
    {
        var play=captain.Harbor.Theatre;
        var house=new Playbill{ship=106};
        SignalTable Board(int page)
        {
            var g=new SignalTable();
            g.Begin(page,16,0,-174027,3,1000,house);
            return g;
        }
        var t=Board(0);
        for(int i=0;i<5;i++)t.Act(0,t.Safe(i),1210);
        house.File(t);
        Check(t.won && t.route=="" && house.tracing==null,"private parcel leaves no recording");
        t=Board(0);t.Act(0,3,1000);t.Act(1,28,1010);t.Act(1,3,1011);
        for(int i=0;i<5;i++)t.Act(i%2,t.Safe(i),1200);
        house.File(t);
        Check(house.tracing?.Length==5 && !t.Act(1,0,1300),"sealed shared route");
        t=Board(1);t.Act(1,28,1010);
        Check(!t.Act(1,0,1010),"periscope refuses wrong seat");
        for(int i=0;i<4;i++)
        {
            t.Act(t.turn,t.Safe(i),1110);
            t.Act(t.turn,(t.Safe(i)+t.Signal(i))%3,1111);
        }
        Check(t.won && t.score==4,"alternating scope and tube");
        t=Board(2);t.Act(0,(t.layout+1)%3,1111);
        for(int i=0;i<3;i++)t.Act(0,SignalTable.Digit(t.layout,i),1111);
        Check(t.won && t.tilt==1,"inspection after a wrong guess");
        t=Board(3);t.Act(0,0,1001);Check(t.Expire(40000) && !t.Act(0,2,40000),"dummy timed out without a reward");
        t=Board(4);
        for(int i=1;i<6;i++)t.Act(i,28,1211);
        Check(t.Count==6 && !t.Act(6,28,1211),"six rehearsal tokens per chair and six chairs");
        t.Act(0,2,1211);
        Check(!t.Act(0,1,1211) && t.equipment[0]==0 && t.tokens[0]==6,"sealed bids");
        for(int i=1;i<5;i++)t.Act(i,1,1211);
        t.Remove(5);
        Check(t.step==1 && t.equipment[0]==1 && t.tokens[0]==4,"departure releases bid barrier");
        for(int row=1;row<3;row++)for(int i=0;i<5;i++)t.Act(i,i==row?2:0,1312);
        t.Act(0,(t.equipment[0]+t.seed)%3,1500);
        Check(t.won && t.score>0,"assemble a rehearsal drive");
        t=Board(5);for(int i=0;i<3;i++)t.Act(0,t.Safe(i*2),1010);
        Check(t.won && t.route.Length==6 && t.score==6,"solo pilot passes three legs");
        t=Board(6);t.Act(1,28,1001);t.Act(1,23,1002);
        Check(t.marks[1]==0 && !JsonUtility.ToJson(t).Contains("bids"),"routes sealed on wire");
        t.Act(0,17,1003);t.Act(0,1,1004);
        Check(t.won && t.score==t.Rate(23) && t.choice==23,"compare in identical conditions");
        t=Board(7);Check(!t.Act(1,28,1001),"no guests before solo proof");
        for(int i=0;!t.HatchPressure && i<4;i++)t.Act(0,0,1010);
        for(int i=0;t.HatchTilt!=0 && i<4;i++)t.Act(0,1,1020);
        for(int i=0;!t.HatchLit && i<4;i++)t.Act(0,2,1030);
        t.Act(0,3,1040);
        house.File(t);
        Check(t.won && house.best==t.presses && Board(7).Act(1,28,1100),"guest joins proved design");
        void Play(int mode,int n,int offset=0)
        {
            Set(Get(sailor,"Harbor"),"orderAt",0f);
            Call(session,"HarborOrder",1,sailor,new CoopInput{slot=119,specimen=n,aquarium=mode,revision=(b.theatre?.version??0)+offset});
        }
        Play(1,100,-1);Play(5,127);
        Check(b.theatre==null,"stale and out of range table refused");
        for(int i=0;i<8;i++)
        {
            var owned=captain.Harbor.coves;
            if(i==0)captain.Harbor.coves=new(){new DivePlot{kind=1,holes=7,first=2,roll=-88,tint=2,lenses=39,opened=true,flood=7}};
            try { Play(i,116); }
            finally { if(i==0)captain.Harbor.coves=owned; }
            var game=b.theatre;
            Check(game!=null && game.mode==i,"set up table "+i);
            if(game==null)yield break;
            if(i==0){Play(0,4);Play(0,5);Check(game.stage==1 && game.wreckEntry==1 && game.wreckRow==10,"borrowed hull entrance");}
            Call(session,"OpenChapter",8,0);Set(session,"listingGroup",7);Call(session,"FillLedger");
            Call(session,"OpenTable");
            for(int j=0;j<4;j++){Call(session,"TableTick");yield return null;}
            Check(Get(session,"theatreView")!=null && game.Sitting(0),"host remains at table "+i);
            if(i==0 || i==3 || i==7 || i==1)EndUI("Signal"+i);
            if(i==6)
            {
                Play(6,19);
                Check(game.stage==1 && !game.End,"plan and pilot open for comparison");
                Play(6,0);
                Check(game.won && play.Charted && play.plans==20 && play.Prediction==game.score,
                    "owner commits the selected plan on the home signal table");
            }
            if(i==7)Set(Get(sailor,"Harbor"),"orderAt",Time.unscaledTime+1);
            Call(session,"StopViewing");Call(session,"CloseLedger");
            if(i==7)Check(game.lost && !game.Sitting(0),"immediate hatch exit during cooldown");
            Check(Get(session,"theatreView")==null,"camera release "+i);
            if(i==3)for(int j=0;j<7;j++)Play(i,game.Fault(j));
            if(i==3)Check(game.won && play.repairs>0,"dummy repaired on host");
            Play(i,-2);Check(!game.Sitting(0),"leave at any time "+i);
        }
    }

    void PhotographTour(CoopSession.Berth owner)
    {
        var book=new SaltLoft{visit=1,tourArrival=0};
        var survey=typeof(CoopSession).GetMethod("SurveyCircuit",BindingFlags.Static|BindingFlags.NonPublic);
        var trip=(QuayTour)survey.Invoke(null,new object[]{owner,book,true});
        Check(trip!=null && trip.Valid,"find a sheltered route at the actual pier");
        if(trip==null)return;
        var craft=Activator.CreateInstance(typeof(CoopSession).GetNestedType("Launch",BindingFlags.NonPublic),true);
        Set(craft,"id",owner.id);Set(craft,"exhibition",trip);
        var kind=typeof(CoopSession).GetNestedType("CircuitView",BindingFlags.NonPublic);
        var display=Activator.CreateInstance(kind,flags,null,new object[]{session.transform,craft},null);
        var hull=(Transform)Get(Get(display,"exhibit"),"deck");
        var piers=(Transform[])Get(display,"piers");
        try
        {
            int landings=0;
            for(int tick=0;tick<3200 && !trip.Complete;tick++)
            {
                if(trip.stage==4)
                {
                    var spot=trip.start+Quaternion.Euler(0,trip.heading,0)*new Vector3(trip.across,0,trip.distance);
                    Set(craft,"point",spot);
                    Call(display,"Display",craft);
                    var pier=piers[trip.leg];
                    Check(pier && pier.gameObject.activeInHierarchy && hull && hull.gameObject.activeInHierarchy &&
                        Vector3.Distance(pier.position,hull.position)<13,"tender and waiting audience "+trip.leg);
                    if(trip.Plan.Group==1)
                    {
                        var wheel=((Transform[])Get(display,"wheels"))[trip.leg];
                        Check(wheel && Vector3.Dot(wheel.forward,hull.position-wheel.position)>0 &&
                            Vector3.Dot(wheel.forward,wheel.position-wheel.parent.position)>.19f,
                            "spindle projects from the hatch toward the visitor");
                    }
                    float side=trip.leg==1?-1:1;
                    VaultFrame("Landing"+trip.leg,hull.TransformPoint(new Vector3(-6.83f,6.93f,-2.76f*side)),
                        hull.TransformPoint(new Vector3(.4f,.72f,2.2f*side)),61);
                    VaultFrame("Invitation"+trip.leg,hull.position+Vector3.up*2.45f,pier.position+Vector3.up*.91f,63);
                    trip.Press(4);landings++;
                }
                if(trip.Cue){trip.Press(4);if(trip.Requested)trip.Press(trip.DetailKey);}
                if(trip.pilot<0 && trip.stage is 0 or 2)trip.Press(8);
                trip.Advance(.05f,0,0,false);
            }
            Check(landings==3 && trip.Complete,"all three visitors and return on the chosen route");
        }
        finally { Call(display,"Dispose"); }
    }

    void CheckRegatta(object island,SaltLoft office)
    {
        var course=Get(island,"lanterns");
        Check(course!=null,"working regatta on the occupied pier");
        if(course==null)return;
        var root=(Transform)Get(course,"root");
        var lamps=(Transform[])Get(course,"floats");
        var lane=course.GetType().GetMethod("Lane",BindingFlags.Static|BindingFlags.NonPublic);
        float minimum=float.MaxValue;
        float edge=float.MaxValue;
        for(int key=0;key<27;key++)
        for(int step=0;step<=160;step++)
        {
            Vector3 last=default;
            for(int i=0;i<3;i++)
            {
                var p=(Vector3)lane.Invoke(null,new object[]{key,step/160f,i});
                if(i!=0)minimum=Mathf.Min(minimum,Vector3.Distance(p,last));
                if(step>=26)edge=Mathf.Min(edge,Mathf.Min(Mathf.Min(p.z+18.38f,-p.z-11.64f),p.x-1.85f));
                last=p;
            }
        }
        Check(minimum>.88f && edge>.79f,"27 regatta patterns clear the floats, shore and work pier");
        Check(lamps.Length==3 && !root.GetComponentInChildren<Collider>(true),"all three lights are unoccupied water for the swimmer");
        int design=office.regatta;
        Call(course,"Read",design-1,8.7f);
        bool contact=root.gameObject.activeSelf;
        for(int i=0;i<lamps.Length;i++)
        {
            var sample=OceanWaveMath.Sample(OceanRenderer.Active.Settings,lamps[i].position,8.7f);
            contact&=Mathf.Abs(sample.height-lamps[i].position.y-.048f)<.003f && Vector3.Dot(sample.normal,lamps[i].up)>.999f;
        }
        Check(contact && Shader.GetGlobalVector("_BTS_Regatta").w==1,"lanterns follow the moving ocean with active reflections");
        Debug.Log("REGATTA 27 courses • nearest "+minimum.ToString("0.000")+" m • end clearance "+edge.ToString("0.000")+" m");
        // Capture with the current wave clock and full release, no edit to the save.
        Call(course,"Show",design-1,OceanRenderer.Active.WaveTime,.513f);
        VaultFrame("LanternCourse",root.TransformPoint(2.13f,1.65f,-17.07f),lamps[1].position+Vector3.up*.21f,49);
        VaultFrame("LanternRail",root.TransformPoint(5.06f,1.67f,-11.29f),lamps[1].position+Vector3.up*.18f,41);
        VaultFrame("LanternBerth",root.TransformPoint(4.29f,10.51f,-14.78f),root.TransformPoint(4.49f,0,-14.81f),48);
        Call(course,"Read",design-1,0f);
        Check(!root.gameObject.activeSelf,"regatta heat retrieves all three lanterns");
        try
        {
            office.regatta=0;
            Call(session,"HarborArt");
            Check(!root.gameObject.activeSelf && Shader.GetGlobalVector("_BTS_Regatta")==Vector4.zero,"no residual reflections once withdrawn");
        }
        finally{office.regatta=design;Call(session,"HarborArt");}
    }

    IEnumerator LoftTrial(object sailor,CoopSession.Berth b,FishingProfile captain)
    {
        var h=captain.Harbor;
        var office=h.Loft;
        var sample=new HarborLog();
        var f=sample.Loft;
        Check(f.Dispatch(sample,0,0,0,1)==null && f.Dispatch(sample,0,1,0,0)==null &&
            f.Dispatch(sample,0,2,0,0)==null && f.Dispatch(sample,0,3,0,0)==null,"loft refuses invented facts or stock");
        sample.Cabinet.green=1;sample.openings=2;
        Check(f.Dispatch(sample,0,0,6,2)!=null && f.figure==1 && f.Dispatch(sample,0,0,6,2)==null &&
            !f.Mail(0) && f.Mail(1) && !f.Mail(1) && f.delivery==1,"gazette waits for next voyage");
        sample.Tackle.Tie(3,0);
        Check(f.Dispatch(sample,1,1,3,0)!=null && f.Mail(2) && f.fiber==1 && f.gig==1,"chandlery fit and fiber");
        Check(sample.Tackle.Tie(27,0,f.fiber) && f.Dispatch(sample,2,1,27,1)==null && f.Dispatch(sample,2,1,28,0)==null &&
            f.Dispatch(sample,2,1,30,0)==null && f.Dispatch(sample,2,1,27,0)!=null && f.kit==27 && f.Mail(3),
            "only lend an unlocked saved weave from this chandlery");
        Check(f.Dispatch(sample,0,2,13,0)!=null && f.distortion==0 && f.Dispatch(sample,0,2,2,0)!=null &&
            f.distortion>0 && sample.Cabinet.green==1,"glass over reference scale preserves stock");
        Check(f.Dispatch(sample,0,3,6,0)!=null && f.links==2,"dinner matches two clues");
        int[] seating={15,19,5,21,7,11};
        for(int seat=0;seat<6;seat++)
        {
            int wins=0;
            for(int key=0;key<27;key++)
                if(SaltLoft.Seating(key%3,key/3%3,key/9,seat)==3)wins++;
            int menu=seating[seat];
            Check(wins==1 && SaltLoft.Seating(menu%3,menu/3%3,menu/9,seat)==3,"one supper solution for guest arrangement "+seat);
        }
        Check(f.Dispatch(sample,0,3,19,1)==SaltLoft.Stories[1] && f.Dispatch(sample,0,3,7,4)==SaltLoft.Stories[4] &&
            f.Dispatch(sample,0,3,7,4)==SaltLoft.Stories[4] && f.guestBook==18 && f.lastSeat==4 &&
            f.Dispatch(sample,0,3,0,6)==null && f.Project(false).guestBook==0 &&
            JsonUtility.FromJson<SaltLoft>(JsonUtility.ToJson(f)).guestBook==18,"supper stories are private, saved and repeatable");
        int docked=0,working=0;
        for(int i=0;i<27;i++)
        {
            if(SaltLoft.Pass(i%3,i/3%3,i/9))docked++;
            if(f.Dispatch(sample,0,8,i,0)!=null)working++;
            for(int j=0;j<3;j++)if(SaltLoft.Glow(.917f,i%3,i/3%3,i/9,j).magnitude>1.31f)throw new Exception("runaway light");
        }
        Check(docked>0 && docked<27 && working==9,"table harbor and cam combinations "+docked+" / "+working);
        Check(f.Furnish(4,16,false) && !f.Furnish(6,2,false) && f.Furnish(4,0,true) && f.archive==17 &&
            f.Nook(4)==0 && !f.Furnish(4,0,true),"archive and preserve the original");
        void Send(int type,int key,int rev=0,int op=117)
        {
            Set(Get(sailor,"Harbor"),"orderAt",0f);
            Call(session,"HarborOrder",1,sailor,new CoopInput{slot=op,specimen=key,aquarium=type,revision=office.revision+rev});
        }
        Send(7,162);Send(8,0);Send(4,0,-1);
        Check(office.revision==0,"host checks gear, owner and stale recipe");
        Call(session,"OpenChapter",0,0);Set(session,"listingGroup",8);Call(session,"FillLedger");
        for(int mode=0;mode<9;mode++)
        {
            Call(session,"OpenLoft",mode,-1);
            var station=Get(session,"loftScene");
            Check(station!=null,"loft camera "+mode);
            if(station!=null)
            {
                Set(station,"draft",2);Set(station,"elapsed",.69f);
                for(int j=0;j<5;j++){Call(session,"LoftTick");yield return null;}
                EndUI("Loft"+mode);
                if(mode==5)
                {
                    var tour=Get(station,"tour");
                    Call(tour,"Start",0);
                    for(int j=0;j<8;j++){Call(session,"LoftTick");yield return null;}
                    EndUI("TourLaunch");
                }
                if(mode==3)
                {
                    Call(station,"Change",4);Set(station,"draft",21);
                    for(int frame=0;frame<7;frame++){Call(session,"LoftTick");yield return null;}
                    Check((int)Get(station,"guest")==3,"seat the pilot opposite the keeper");
                    EndUI("SupperRivals");
                    Call(station,"Change",3);Set(station,"draft",7);
                    for(int frame=0;frame<5;frame++){Call(session,"LoftTick");yield return null;}
                    EndUI("SupperPilot");
                }
                if(mode==2)
                {
                    var glass=(Material)Get(station,"glass");
                    Check(glass && !ShaderUtil.ShaderHasError(glass.shader) && glass.GetFloat("_ErrorMM")==2,"heated glass perturbs the scale");
                    Set(station,"draft",13);
                    for(int tick=0;tick<5;tick++){Call(session,"LoftTick");yield return null;}
                    Check(glass.GetFloat("_ErrorMM")==0,"clear glass leaves scale true");
                    EndUI("LoftClear");
                }
                Call(session,"StopViewing");Call(session,"FillLedger");
            }
        }
        Call(session,"CloseLedger");
        Send(4,13);Send(5,21);Send(6,18);Send(7,16);Send(8,2);
        Check(office.wharf==14 && office.visit==22 && office.gleam==1<<18 && office.Nook(0)==17 && office.cam==3,"save five working pieces");
        Send(1,0,0,118);
        Check(office.archive==17 && office.Nook(0)==0 && Get(session,"loftScene")==null,"archive and leave");
        var shared=office.Project(false);
        Check(shared.cam==3 && shared.repair==1 && shared.kit==0 && shared.fiber==0,"pier mechanism public, tackle private");
        for(int j=0;j<6;j++){Call(session,"HarborArt");yield return null;}
        var island=((IDictionary)Get(session,"homesArt"))[1];
        Check(shared.regatta==19 && shared.gleam==0,"visitors see the current regatta without its private catalog");
        CheckRegatta(island,office);
        var exhibit=Get(island,"bird");
        Check(exhibit!=null,"wind bird mounted at pier");
        if(exhibit!=null)
        {
            var bird=(Transform)Get(exhibit,"bird");
            var pin=(Transform)Get(exhibit,"pin");
            var wind=OceanRenderer.Active.Settings.waves[0].direction.normalized;
            Check(Vector3.Dot(bird.forward,new Vector3(wind.x,0,wind.y))>.99f,"wind pointer reads actual ocean");
            VaultFrame("Swallow",pin.TransformPoint(.81f,.537f,-.726f),pin.position+Vector3.up*.215f,35);
            float min=1,max=-1;
            for(int tick=0;tick<64;tick++)
            {
                Call(exhibit,"Read",9,tick*.317f);
                min=Mathf.Min(min,bird.forward.y);max=Mathf.Max(max,bird.forward.y);
            }
            Check(max-min>.04f,"tidal cam follows moving swell");
            Call(exhibit,"Read",2,OceanRenderer.Active.WaveTime);
        }
    }

    IEnumerator ChannelTrial(object sailor,CoopSession.Berth b,FishingProfile captain)
    {
        var h=captain.Harbor;
        var ledger=h.Pilot;
        var hoist=h.Crane;
        string ControlRun(bool loaded,int revision)
        {
            var lane=new BellCrane(loaded,revision);
            var keys=new System.Text.StringBuilder();
            while(!lane.snag && !lane.landed && lane.ticks<480)
            {
                float align=lane.Target-lane.Position;
                float rate=lane.Speed;
                float force=4.25f*align-3.22f*rate-lane.Pull+(lane.length>1?.98f:0)*lane.Target;
                int steer=force>.72f?1:force<-.72f?-1:0;
                int motor=lane.Height>1.14f || Mathf.Abs(align)<.159f && Mathf.Abs(rate)<.19f?1:0;
                int key=steer+4+3*motor;
                lane.Tick(key);keys.Append((char)('0'+key));
            }
            Check(lane.landed,"guided landing "+loaded+" "+revision+" "+lane.ticks+" "+lane.Position+" v "+lane.Speed);
            return keys.ToString();
        }
        var tape=ControlRun(false,0);
        void Sling(int load,string course,int old=0)
        {
            Set(Get(sailor,"Harbor"),"orderAt",0f);
            Call(session,"HarborOrder",1,sailor,new CoopInput{slot=116,specimen=load,revision=hoist.revision+old,identity=course});
        }
        Sling(1,tape);Sling(0,tape+"5");Sling(0,tape,-1);Sling(0,"bad");
        Check(hoist.trials==0 && hoist.docked==0,"basket refuses invalid or stale tape, unavailable bell");
        Call(session,"OpenChapter",2,0);Set(session,"listingGroup",7);Call(session,"FillLedger");
        Call(session,"OpenCrane",false);
        var monitor=Get(session,"rigView");
        if(monitor!=null)
        {
            var lane=(BellCrane)Get(monitor,"rig");
            foreach(char key in tape.Take(34))lane.Tick(key-'0');
            for(int j=0;j<6;j++){Call(session,"CraneTick");yield return null;}
            EndUI("Cinch");
        }
        Check(monitor!=null,"pendulum instrument set");
        Call(session,"StopViewing");Call(session,"CloseLedger");
        Sling(0,tape);Sling(1,tape);
        Check(hoist.trials==1 && hoist.docked==0,"practice persists and live run still requires the bell");
        var kit=JsonUtility.FromJson<BellLog>(JsonUtility.ToJson(hoist));
        for(int trial=1;trial<=7;trial++)
        {
            var keys=ControlRun(true,trial);
            Check(kit.File(true,keys,21) && kit.docked==trial,"accepted loaded passage "+trial);
        }
        int prior=h.fleet,moored=h.vessel;
        h.fleet=0;h.vessel=1;
        Check(!ledger.Allows(h,1),"cannot borrow a locked launch");
        h.fleet=31;
        Check(!ledger.Allows(h,3) && !ledger.Allows(h,5),"Nautilus and a complete relay required");
        Check(!ledger.Alter(h,113,1) && ledger.Alter(h,113,2) && !ledger.Alter(h,114,2) && ledger.Alter(h,114,4),"relay reserves two distinct hulls");
        Check(ledger.Alter(h,111,0) && ledger.Alter(h,111,2) && ledger.Digit(2)==1 && ledger.Digit(1)==0,"turn one tube at a time");
        void OrderRadio(int n,int stale=0)
        {
            Set(Get(sailor,"Harbor"),"orderAt",0f);
            Call(session,"HarborOrder",1,sailor,new CoopInput{slot=115,specimen=n,revision=ledger.revision+stale});
        }
        OrderRadio(1,-1);
        Check(!b.pilot,"stale launch request refused");
        Call(session,"OpenChapter",2,0);Set(session,"listingGroup",7);Call(session,"FillLedger");
        for(int j=0;j<5;j++)yield return null;
        EndUI("Courses");Call(session,"CloseLedger");
        for(int k=1;k<=6;k++)
        {
            h.vessel=k==3?5:1;
            OrderRadio(k);
            Check(b.pilot,"home channel available "+k);
            if(!b.pilot)continue;
            var ship=((IDictionary)Get(session,"launches"))[1];
            var run=Get(ship,"test");
            var start=(Vector3)Get(run,"home");
            var yaw=(float)Get(run,"bearing");
            var rot=Quaternion.Euler(0,yaw,0);
            Vector3 World(Vector3 local)=>start+rot*local;
            Vector3 Gate(int ix)=>(Vector3)Call(run,"Gate",ix);
            void Advance(Vector3 at,float speed=0,float offset=0,int key=0,float slope=.28f)
            {
                Set(ship,"point",World(at));Set(ship,"speed",speed);Set(ship,"yaw",yaw+offset);
                if(key!=0)Call(run,"Control",ship,key);
                Call(run,"Step",ship,h,.1f,slope,false);
            }
            int visits=ledger.visits;
            var boat=((IDictionary)Get(session,"homesArt"))[1];
            Call(session,"DisplayHarbor");
            var hull=(Transform)Get(boat,"ship");
            if(hull)
            {
                hull.position=start;hull.rotation=rot*Quaternion.Euler(0,180,0);
                Call(session,"DrawTrial",b,ship,hull);
                if(k==2)VaultFrame("Conservatory",World(new Vector3(4.6f,2.79f,-9.26f)),World(Vector3.back*6.33f+Vector3.up),54);
                if(k==3)VaultFrame("Tunnel",World(Gate(0)+Vector3.back*4.39f),World(Gate(0)),55);
                if(k==6)VaultFrame("ChartTrial",World(new Vector3(-3.7f,10,-9)),World(new Vector3(0,0,11)),54);
                if(k==5)VaultFrame("Mooring",World(new Vector3(-5,7,-6)),World(new Vector3(1,0,11)),53);
            }
            if(k==1)
            {
                Advance(Gate(0),2);
                Check((int)Get(run,"gate")==0,"straight pass earns no breaker");
                for(int j=0;j<3;j++)Advance(Gate(j),4,j==1?-24:24);
                Check((int)Get(run,"boosts")==3,"three diagonal crests");
            }
            if(k==2)
            {
                Call(run,"Control",ship,4);
                Check((bool)Get(run,"drogue"),"drogue deployed");
                for(int i=0;i<300 && !(bool)Get(run,"done") && !(bool)Get(run,"foul");i++)
                {
                    float z=i*.181f;
                    Advance(new Vector3(1.29f*Mathf.Sin(z*.2417f),0,z),1.81f);
                }
                Check(!(bool)Get(run,"foul"),"barge clears three gates "+Get(run,"error")+" at "+Get(run,"barge"));
            }
            if(k==3)
            {
                Advance(Gate(0),0,0,4);
                Check((int)Get(run,"gate")==0,"wrong valve holds gate");
                for(int j=0;j<3;j++)
                {
                    int code=(int)Call(run,"Code",j);
                    for(int u=0;u<code;u++)Call(run,"Control",ship,8);
                    Advance(Gate(j),0,0,4);
                }
            }
            if(k==4)
            {
                Advance(Gate(0)+Vector3.right*1.31f,0,0,4);
                Check((int)Get(run,"error")==7 && (int)Get(run,"gate")==0,"mast clearance refused");
                for(int j=0;j<3;j++)Advance(Gate(j),0,0,4);
                Check(!(bool)Get(run,"done"),"placing buoys does not complete escort");
                for(int j=0;j<150;j++)Advance(Vector3.forward*46);
                Check((int)Get(run,"leg")==3 && ledger.logbook==1,"visitor follows the marked channel");
            }
            if(k==5)
            {
                Advance(Gate(0),3,0,4);
                Check((int)Get(run,"gate")==0,"no handoff while moving");
                for(int j=0;j<3;j++)
                {
                    int active=(int)Call(run,"Boat",ledger);
                    Check(active==(j==0?1:j==1?2:4),"radio leg "+j);
                    Advance(Gate(j),0,0,4);
                    if(hull && j<2)
                    {
                        hull.position=World(Gate(j));
                        Call(session,"DrawTrial",b,ship,hull);
                        var next=Gate(j+1);
                        float side=Mathf.Sign(Gate(1).x);
                        VaultFrame(j==0?"WorkingDeck":"Breakers",World(next+new Vector3(4*side,7,-13)),
                            World(next+Vector3.right*(j==0?3*side:0)),56);
                    }
                }
                Check(h.vessel==1,"relay keeps original hull in home berth");
            }
            if(k==6)
            {
                Check((int)Get(run,"option")==19 && Gate(0).x==0 && Gate(1).x<0 && Gate(2).x>0,
                    "voted headings shape the gates on the water");
                for(int j=0;j<3;j++)Advance(Gate(j)+Vector3.forward*.1f,3,0);
                Check((bool)Get(run,"done") && h.Theatre.planTrips==1 && h.Theatre.planLast>0 &&
                    ledger.visits==visits && ledger.Score(5)>0,"separate sea trial receipt preserves other passage times");
            }
            else
            {
                Advance(Gate(2),0,0,4);
                Check((bool)Get(run,"done") && ledger.visits==visits+1 && ledger.Score(k)>0,"one passage credit "+k);
            }
            Call(session,"ToggleLaunch",b,false);Call(session,"DisplayHarbor");
            yield return null;
        }
        h.fleet=prior;h.vessel=moored;
        Call(session,"DisplayHarbor");
        Call(session,"OpenChapter",2,0);Set(session,"listingGroup",7);Call(session,"FillLedger");
        Call(session,"WakeSheet",ledger);
        for(int j=0;j<5;j++)yield return null;
        EndUI("WakeTrace");Call(session,"CloseLedger");
        captain.SaveHarbor();
    }
    IEnumerator RailTrial(object sailor,CoopSession.Berth card,FishingProfile captain)
    {
        var fittings=captain.Harbor.Rails;
        var ship=captain.Boat;
        int type=ship.HullTier;
        void Fit(int op,int n=0,int stale=0,int mismatch=0)
        {
            Set(Get(sailor,"Harbor"),"orderAt",0f);
            Call(session,"HarborOrder",1,sailor,new CoopInput{slot=op,specimen=n,aquarium=type+mismatch,revision=fittings.revision+stale});
        }
        int legal=0;
        for(int n=0;n<256;n++)
            if(DeckFit.Valid(n))
            {
                legal++;
                for(int j=1;j<4;j++)
                    if(DeckFit.Swap(DeckFit.Swap(n,0,j),0,j)!=n)throw new Exception("broken rail permutation");
            }
        Check(legal==24,"four fittings, 24 non-overlapping layouts");
        Fit(98,0,-1);Fit(98,0,0,1);Fit(99,3);Fit(98,1);
        Check(fittings.Read(type)==null,"no wrong hull, stale, invalid or premature fit");
        Fit(98);
        var fit=fittings.Read(type);
        Check(fit!=null && fit.layout==DeckFit.Initial,"captain can set rail fittings");
        if(fit==null)yield break;
        Fit(99,15);Fit(99,16);Fit(99,-1);
        Check(fit.layout==DeckFit.Initial,"swap rejects same points and invalid index");
        Fit(99,3);Fit(100);
        Check(DeckFit.Slot(fit.layout,0)==3 && fit.favorite==fit.layout,"save winch at port bow");
        Fit(99,1);Fit(102);Fit(101);
        Check(fit.layout==fit.favorite && DeckFit.Slot(fit.layout,3)==0,"favorite restored after stowing");
        Call(session,"RailsAtSea",ship,fittings);
        var posts=(Transform[])Get(session,"stations");
        Check(posts.Count(x=>x)==(ship.HasWorkDeck?4:2),"rail mounts respect hull size");
        var a=ship.transform;
        VaultFrame("Rails",a.TransformPoint(new Vector3(.24f,3.23f,-2.37f)),a.TransformPoint(new Vector3(0,.365f,.55f)),49);
        var primary=posts[0];
        if(primary)VaultFrame("Guillemot",primary.TransformPoint(new Vector3(1.26f,1.42f,-1.232f)),primary.TransformPoint(Vector3.up*.66f),43);
        Call(session,"OpenChapter",2,0);Set(session,"listingGroup",5);Call(session,"FillLedger");
        for(int i=0;i<6;i++)yield return null;
        EndUI("Outfit");Call(session,"CloseLedger");
        Fit(102);
        captain.SaveHarbor();
    }
    IEnumerator TackleTrial(object sailor,CoopSession.Berth card,FishingProfile captain)
    {
        var log=captain.Harbor.Tackle;
        void Submit(int id,int n,int sea,string text=null,int stale=0)
        {
            Set(Get(sailor,"Harbor"),"orderAt",0f);
            Call(session,"HarborOrder",1,sailor,new CoopInput{slot=id,specimen=n,aquarium=sea,revision=log.revision+stale,identity=text});
        }
        Check(TackleBook.Roll(2,2)>1 && TackleBook.Roll(18,0)==0 && TackleBook.Sink(19)>.19f,"weight damps spin in a running tide");
        Submit(90,-1,0);Submit(90,1,3);Submit(90,27,1);Submit(90,0,1,null,-1);
        Check(log.saved==0,"filter malformed or stale rigs");
        for(int thread=0;thread<3;thread++)
        {
            var returned=new TackleBook();
            int number=thread+27;
            Check(!returned.Tie(number,0,7^(1<<thread)) && returned.saved==0,"cannot use a missing fiber "+thread);
            Check(returned.Tie(number,1,1<<thread) && returned.rig==number &&
                JsonUtility.FromJson<TackleBook>(JsonUtility.ToJson(returned)).saved==(1<<number) &&
                TackleBook.Sink(number)!=TackleBook.Sink(TackleBook.Blank(number)),"save a distinct weave "+thread);
        }
        int rig=9;
        for(int j=0;j<3;j++)
        {
            int next=TackleBook.Cycle(rig,j);
            Check(next!=rig && TackleBook.Cycle(TackleBook.Cycle(next,j),j)==rig,"three choices in component "+j);
        }
        Submit(90,1,1);Submit(90,rig,0);
        Check(log.rig==rig && HarborLog.Bits(log.saved)==2,"two rigs saved");
        void Read()
        {
            Call(session,"OpenChapter",2,0);Set(session,"listingGroup",4);Call(session,"FillLedger");
        }
        Read();Call(session,"OpenCast",0);
        for(int i=0;i<7;i++){Call(session,"CastStep");yield return null;}
        EndUI("Fly");
        Call(session,"StopViewing");Call(session,"OpenCast",1);
        var test=Get(session,"tackleView");
        Check(test!=null,"mounted tackle camera");
        var path=new ThreadCast(rig,0);
        var steps=new System.Text.StringBuilder();
        while(!path.landed && !path.snag && path.ticks<320)
        {
            int g=Mathf.Min(2,path.gate);
            float hint=ThreadCast.Gate(g)-path.x-path.side*.162f;
            int pull=Mathf.RoundToInt(Mathf.Clamp((hint*4-path.Current)/1.92f,-1,1));
            int send=4+pull;
            path.Tick(send);steps.Append((char)('0'+send));
        }
        Check(path.landed && path.gate==3,"thread all three turns "+path.gate+" x "+path.x);
        for(int i=0;i<8;i++){Call(session,"CastStep");yield return null;}
        EndUI("Gates");
        Call(session,"StopViewing");
        var report=steps.ToString();
        Submit(91,rig,0,"000000000000");Submit(91,rig,0,report+"4");Submit(91,20,0,report);
        Check(log.success==0,"reject snag, extra tick and unowned rig");
        Submit(91,rig,0,report);Submit(91,rig,0,report,-1);
        Check(log.success==1 && log.track==report && log.fastest==path.ticks,"replay accepted once");
        if(log.fastest>0)
        {
            Call(session,"OpenCast",2);
            var replay=Get(session,"tackleView");
            if(replay!=null)
            {
                Set(replay,"elapsed",33f);
                for(int i=0;i<7;i++){Call(session,"CastStep");yield return null;}
                EndUI("Trace");
                Check(Get(replay,"cast") is ThreadCast restored && restored.landed && restored.x==path.x,"frame independent replay");
            }
        }
        Call(session,"StopViewing");Call(session,"CloseLedger");
        int vessel=card.book.vessel;
        for(int hull=1;hull<=5;hull++)
        {
            card.book.vessel=hull;
            Call(session,"ToggleLaunch",card,true);
            var ship=((IDictionary)Get(session,"launches"))[1];
            Call(session,"DriveLaunch",1,card,new CoopInput{slot=15,specimen=1,z=1});
            Call(session,"DriveLaunch",1,card,new CoopInput{slot=15,specimen=1,z=1});
            Check((bool)Get(ship,"line"),"held cast key does not reel "+hull);
            Call(session,"DriveLaunch",1,card,new CoopInput{slot=15,specimen=2});
            Check((float)Get(ship,"hold")>3 && (float)Get(ship,"throttle")==1,"brief solo course "+hull);
            Set(ship,"speed",4.5f);
            var tick=typeof(CoopSession).GetMethod("TrackWake",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
            for(int j=0;j<115;j++)
            {
                Set(ship,"nudge",Mathf.Clamp(((float)Get(ship,"edge")-(float)Get(ship,"hook"))*1.4f,-1,1));
                tick.Invoke(null,new object[]{ship,hull,rig,.1f});
            }
            Check((float)Get(ship,"bite")==5,"wake trim reaches strike "+hull);
            Call(session,"DriveLaunch",1,card,new CoopInput{slot=15,releaseCarry=true});
            Check(!card.pilot,"course cancelled on recall "+hull);
        }
        card.book.vessel=vessel;
        captain.SaveHarbor();
    }
    IEnumerator NacreTrial(object sailor,CoopSession.Berth card,FishingProfile captain)
    {
        var bag=captain.Harbor;
        var log=bag.Nacre;
        var old=bag.tank;
        var temp=bag.tank=new List<Exhibit>();
        void Submit(int n,int position,string text,int delta=0)
        {
            Set(Get(sailor,"Harbor"),"orderAt",0f);
            Call(session,"HarborOrder",1,sailor,new CoopInput{slot=89,specimen=n,aquarium=position,revision=log.revision+delta,identity=text});
        }
        IEnumerator Watch(int page,string image)
        {
            Call(session,"OpenNacre",page);
            for(int i=0;i<24;i++){Call(session,"StudyFish");yield return null;}
            EndUI(image);
        }
        Call(session,"OpenChapter",1,0);Set(session,"collectionPage",5);Call(session,"FillLedger");
        for(int i=0;i<6;i++)yield return null;
        EndUI("Studies");
        yield return Watch(0,"EmptyGallery");
        Call(session,"StopViewing");
        var known=new List<int>();
        for(int set=0;set<3;set++)
        {
            temp.Clear();
            for(int i=0;i<5;i++)
            {
                var match=PelagicCatalog.All.Where(x=>NacreLog.Group(set,x)==i).Skip(i*7).First();
                var sample=new FishCatch(match,.432f+i*.061f,8){exhibitId=++bag.serial};
                sample.Identify();
                temp.Add(new Exhibit(match.ItemId,sample){aquarium=1});
                if(set==0){known.Add(match.SpeciesNumber);Call(captain,"Record",match,sample);}
            }
            string ids=string.Join(",",temp.Select(e=>e.fish.exhibitId));
            int version=log.revision;
            temp[1].replica=true;Submit(set,0,ids);temp[1].replica=false;
            temp[3].outdoors=true;Submit(set,0,ids);temp[3].outdoors=false;
            Submit(set,0,ids,-1);Submit(set,0,ids+",");Submit(set,0,string.Join(",",temp.Select(e=>temp[1].fish.exhibitId)));
            Check(version==log.revision,"only five valid real indoor residents "+set);
            yield return Watch(set,"Collection"+set);
            Submit(set,0,ids);Submit(set,0,ids,-1);
            Check(log.revision==version+1 && log.Last(set).SequenceEqual(temp.Select(e=>e.fish.exhibitId)) && temp.Count==5,"single framed set "+set);
            Call(session,"StudyFish");
        }
        string pattern=string.Concat(known.Take(3).Select(x=>x.ToString("D4")));
        Submit(4,0,"000000000000");Submit(4,0,"200020002000");Submit(4,0,"bad repeat");
        Check(string.IsNullOrEmpty(log.cloth),"unseen and invalid print refused");
        yield return Watch(4,"Scales");
        Submit(4,0,pattern);
        Check(log.cloth==pattern && NacreLog.ValidCloth(captain,pattern),"journal skin repeat");
        Call(session,"StudyFish");
        Submit(3,-1,null);Submit(3,6,null);Check(log.layout==0,"shelter bounds");
        Submit(3,4,null);
        yield return Watch(3,"Night");
        var view=Get(session,"nacreView");
        Set(view,"moon",false);Set(view,"layout",2);
        for(int i=0;i<28;i++){Call(session,"StudyFish");yield return null;}
        EndUI("Day");
        Check(log.layout==4 && log.seals==7,"layout unsaved until confirmed");
        Call(session,"StopViewing");Call(session,"CloseLedger");
        VerifyMoonTank(card);
        bag.tank=old;
        captain.SaveHarbor();
    }
    IEnumerator CoveTrial(TideVault vault,object sailor,CoopSession.Berth card,FishingProfile captain)
    {
        int before=book.openings;
        book.openings=0;
        bool Site()=> (bool)Call(session,"ChartCove",card,captain,vault,vault.sound.quay);
        Check(!Site(),"no plot before fourth cache");
        book.openings=1;
        Check(Site() && !Site(),"one plot per opening");
        var plot=book.Cove(0);
        if(plot==null)yield break;
        var jacket=captain.Suit.id;
        captain.EquipSuit(captain.Catalog.suits.OrderByDescending(t=>FishingProfile.LimitFor(t)).First().id);
        var eye=motor.View;
        var vit=motor.GetComponent<PlayerVitals>();
        var controller=motor.GetComponent<CharacterController>();
        void Aim(Vector3 mark,Vector3 from)
        {
            controller.enabled=false;
            motor.transform.position+=from-eye.position;
            controller.enabled=true;
            motor.SetNetworkState(true,false,0);
            eye.LookAt(mark);
            vit.ApplyNetworkState(88,captain.SeaLevel-from.y);
            Call(session,"UpdatePlots",vault);
            Physics.SyncTransforms();
        }
        void AtPost()=>Aim(plot.Post,plot.Post+Vector3.back*1.815f+Vector3.up*.181f);
        void Use(int op,int option,int revisionOffset=0,int diver=1)
        {
            Set(sailor,"NextDiveAction",0f);
            Call(session,"PlotOrder",diver,sailor,new CoopInput{slot=op,specimen=option,revision=plot.revision+revisionOffset,
                rescueTarget=1,cargoRevision=plot.seed,aquarium=0});
            Call(session,"UpdatePlots",vault);Physics.SyncTransforms();
        }
        Use(0,1);
        Check(plot.kind==0,"no changes at remote cove");
        AtPost();
        Use(0,2,-1);Use(0,2,0,2);
        Check(plot.kind==0,"stale and visitor construction refused");
        Use(0,2);
        Check(plot.kind==2,"reserve from sign "+Call(session,"FieldFocus",Get(sailor,"Diver"),plot)+" depth "+(captain.SeaLevel-eye.position.y)+" available "+Call(session,"CanVisit",Get(sailor,"Diver"))+" in harbor "+captain.AtHarbor);
        var yard=(IDictionary)Get(session,"plotsAtSea");
        if(plot.kind!=2)yield break;
        var view=yard[(1,0)];
        var fish=(Transform)Get(view,"skate");
        VaultFrame("Skate",fish.TransformPoint(new Vector3(1.38f,1.367f,1.904f)),fish.position,54);
        VaultFrame("Stake",plot.Post+new Vector3(.92f,.48f,-1.5f),plot.Post,67);
        {
            var r=plot.Silver;
            int flank=((plot.seed^1)&1)==0?-1:1;
            Use(62,flank,-1);Use(64,1,0,2);Use(63,3);
            Check(r.shade==0 && r.cover==0 && r.quiet==0,"reserve filters owner, revision and lanes");
            Use(62,flank);Use(63,flank);Use(64,flank);Use(61,flank>0?1:3);Use(60,0);Use(60,0);
            long firstStep=r.start;
            Check(r.season==1 && r.Current(FulmarLine.Clock) && r.branch==flank,"one migration per start");
            var sim=new SilverRun();
            sim.Act(61,flank>0?1:3,7,plot.seed);
            sim.Act(60,0,7,plot.seed);
            var pivot=new Vector3(0,sim.Layer,-8.34f);
            Check(sim.Force(pivot+Vector3.right,7)<0 && sim.Force(pivot+Vector3.left,7)>0,"fish part around divers");
            for(long t=7;t<=18007;t+=120)sim.Step(0,t);
            Check(sim.Whole && sim.west+sim.east==18,"solo sail steers full school");
            sim.turn=0;
            r.turn=flank*3;
            r.start=FulmarLine.Clock-18600;
            Call(session,"UpdatePlots",vault);
            Check(r.Whole && r.passed==18 && r.best==18 && !r.Grown,"covered fork counted once");
            VaultFrame("Fork",plot.bed+new Vector3(5.6f,7.31f,-9.98f),plot.bed+new Vector3(0,2.15f,.849f),59);
            r.start=FulmarLine.Clock-30900;
            var destination=plot.bed+r.Bowl;
            Aim(destination,destination-Vector3.forward*4.7f+Vector3.up*.281f);
            VaultFrame("Silver",eye.position,destination,52);
            Use(66,1);Use(66,0);Use(66,0);
            Check(r.flashes==1 && r.result==1,"school photo once from the bowl");
            r.start=FulmarLine.Clock-48900;
            var froth=plot.bed+r.Bloom(captain.SeaLevel-plot.bed.y,FulmarLine.Clock);
            Aim(froth,froth+new Vector3(1,-1.29f,-5.28f));
            VaultFrame("Feeding",eye.position,froth,60);
            Use(66,2);
            Check(r.flashes==2 && r.Stage(FulmarLine.Clock)==4,"swirling predators reach surface");
            AtPost();
            r.start=FulmarLine.Clock-64500;Use(60,0);
            Check(r.Grown && r.season==2,"mature fish take deeper lane");
            r.turn=2.54f;r.start=FulmarLine.Clock-27600;
            Call(session,"UpdatePlots",vault);
            var lone=plot.bed+r.Track(0,FulmarLine.Clock);
            Aim(lone,lone-Vector3.forward*3.874f);
            Use(66,1);
            Check(r.Marked && r.flashes==3,"red tail separated and framed");
            var scatter=plot.bed+r.Bloom(captain.SeaLevel-plot.bed.y,FulmarLine.Clock);
            Aim(scatter,scatter+Vector3.back*1.63f);Use(67,0);Use(67,0);
            Check(r.choice==2 && r.Stage(r.start+46000)==5,"early interception prevents a frenzy");
            r.start=FulmarLine.Clock-64000;
            AtPost();
            var fryDef=PelagicCatalog.All[9];
            var little=new FishCatch(fryDef,.281f,7){origin=2,exhibitId=++book.serial};little.Identify();
            var child=new Exhibit(fryDef.ItemId,little);
            int beforeChildren=book.kept.Count;
            book.kept.Add(child);
            void Release(string id)
            {
                Set(sailor,"NextDiveAction",0f);
                Call(session,"PlotOrder",1,sailor,new CoopInput{slot=65,specimen=little.exhibitId,revision=plot.revision,
                    rescueTarget=1,cargoRevision=plot.seed,aquarium=0,identity=id});
            }
            Release("wrong");child.replica=true;Release(little.specimenId);child.replica=false;
            Check(r.founder==null && book.kept.Contains(child),"reject impostor and journal release");
            Release(little.specimenId);Release(little.specimenId);
            Check(r.founder==fryDef.ItemId && book.kept.Count==beforeChildren && !r.Grow(r.launched+1),"one nursery release, delay one voyage");
            Check(r.Grow(r.launched+2) && r.offspring==1 && r.Grow(r.launched+4) && !r.Grow(r.launched+12),"bounded return after two voyages");
            var kin=plot.bed+r.Kin(0,captain.SeaLevel-plot.bed.y,Time.time);
            Aim(kin,kin+new Vector3(1.039f,.112f,-1.33f));
            VaultFrame("Kin",eye.position,kin,53);
            Use(68,0);Use(68,0);
            Check(r.notes==1 && book.kept.Count==beforeChildren,"marked descendant sketch, no new exhibits");
            AtPost();
            Call(session,"OpenChapter",3,0);Set(session,"listingGroup",15);Call(session,"FillLedger");
            for(int j=0;j<6;j++)yield return null;
            EndUI("Silver");
            VerifyFamilyCrew();
            Set(session,"listingGroup",17);Call(session,"FillLedger");Call(session,"OpenFamilyPlate",0);
            for(int j=0;j<5;j++)yield return null;
            Check(Get(session,"inspection") is Texture2D,"family page contains the inherited markings");
            EndUI("FamilyPlate");Call(session,"StopViewing");Call(session,"CloseLedger");
            AtPost();
        }
        {
            var hunt=plot.Hunter;
            Use(70,0);
            Check(hunt.open,"tracking permitted at the post");
            void Shell(int slot)
            {
                var mark=hunt.Sign(plot,slot);
                Aim(mark,mark+new Vector3(.26f,1.44f,slot<4?-1.371f:-2.31f));
                Use(71,slot);
            }
            Use(71,hunt.Trail(0));
            Check(hunt.marks==0,"must see a shell");
            Shell(1-hunt.Trail(0));
            Check(hunt.marks==0 && hunt.trips==1,"stale branch rejected");
            Shell(hunt.Trail(0));Shell(2+hunt.Trail(1));
            Check(hunt.marks==2,"fresh shell, fresh hinge");
            Shell(4+hunt.Landing);
            Check(hunt.Waiting && !hunt.Found,"stakeout required");
            AtPost();
            Check(!hunt.Waiting && !hunt.Found,"moving away interrupts stakeout");
            Shell(4+hunt.Landing);
            hunt.sitting-=3200;
            Call(session,"UpdatePlots",vault);
            Check(hunt.Found,"buried broadclub surfaces");
            var platform=SepiaHunt.Bed(plot);
            void Wedge(float age)
            {
                hunt.emerged=FulmarLine.Clock-(long)(age*1000);
                Aim(platform+Vector3.up*.4f,platform+new Vector3(.078f,1.56f,-1.94f));
            }
            Wedge(3.64f);Use(75,hunt.Design);
            Check(hunt.prints==0,"one colour cannot score a split");
            Wedge(1.964f);
            Use(75,hunt.Design);
            VaultFrame("Sepia",eye.position,platform+Vector3.up*.412f,43);
            var ceph=(Transform)Get(view,"cephalopod");
            var feeler=((Transform[])Get(view,"braids"))[0];
            var center=feeler.GetComponentInChildren<MeshRenderer>().bounds.center;
            Debug.Log("CEPH arm "+ceph.InverseTransformPoint(center)+" relative to base "+feeler.localPosition);
            Wedge(1.964f);Use(75,hunt.Design);
            Check(hunt.prints==2,"split print cannot repeat");
            Use(76,0);Check(hunt.began==0,"unmatched control stones");
            Use(73,0);
            Use(76,0);
            Check(hunt.began>0 && hunt.left==0 && hunt.west==hunt.east,"single shade test");
            Use(74,0);
            Check(hunt.west==hunt.east,"no changes during trial");
            void Read()
            {
                hunt.began=FulmarLine.Clock-13000;
                Call(session,"UpdatePlots",vault);
            }
            Read();
            Check(hunt.left>hunt.right && hunt.left+hunt.right==14 && hunt.correct==1 && hunt.papers==0,"14 observed visits");
            Use(76,0);Read();
            Check(hunt.papers==1 && hunt.correct==2,"two consistent trials");
            Use(76,5);Read();
            Check(hunt.right>hunt.left && hunt.repeat==1 && hunt.correct==3 && hunt.papers==1,"current changes preference");
            Call(session,"OpenChapter",3,0);Set(session,"listingGroup",19);Call(session,"FillLedger");
            for(int j=0;j<7;j++)yield return null;
            EndUI("Comparison");Call(session,"CloseLedger");
            AtPost();Use(72,0);
            Check(!hunt.open,"stakeout ended");
        }
        {
            var w=plot.Giants;
            int passage=captain.Expedition.voyages;
            void VisitNo(int when){var value=captain.Expedition;value.voyages=when;captain.SetExpedition(value);}
            Use(90,1,0,2);Use(90,1,-1);Use(90,0);Use(90,3);
            Check(w.watch==0,"giant watch rejects other divers, wrong species and stale commands");
            AtPost();Use(90,1);Use(90,2);Use(0,1);Use(60,0);Use(70,0);
            Check(w.watch==1 && plot.kind==2 && !plot.Hunter.open && !plot.Silver.Current(FulmarLine.Clock),"one quiet watch at a time");
            Use(91,0);
            Check(!w.pending,"no tail photo from the post");
            void AboveTail()
            {
                var tail=plot.bed+w.Flukes;
                Aim(tail,tail+new Vector3(.14f,4.26f,-3.9f));
            }
            AboveTail();
            VaultFrame("Chips",eye.position,plot.bed+w.Flukes,46);
            VaultFrame("Pipit",plot.bed+new Vector3(-11.52f,9.71f,-9.24f),plot.bed+Vector3.up*6.2f,53);
            Check(Call(session,"GiantHint",(1,0),plot,false)!=null,"whale photograph prompt");
            Use(91,0);Use(91,0);
            AtPost();Use(92,(w.mark+1)%3);
            Check(w.pending && !w.Named && w.photographs==1,"one pending photograph and wrong markings");
            Use(92,w.mark);
            Check(w.Named && w.visits==1,"correct whale ID");
            AboveTail();Use(91,0);Check(!w.pending,"one identification per voyage");
            for(int i=0;i<2;i++)
            {
                var patch=plot.bed+w.Aim(i,FulmarLine.Clock);
                Aim(patch,patch+new Vector3(-1.42f,.41f,.151f));
                Use(93,i);
                Check((w.spots&(1<<i))!=0 && w.waiting,"dorsal cleaning "+i);
                if(i==0)VaultFrame("Brush",eye.position,patch,41);
                var center=plot.bed+w.Whale;
                w.brushed-=3000;
                Aim(center,center+Vector3.left*3.66f);Use(98,0);
                Check(w.waiting,"need to give the giant enough space");
                Aim(center,center+Vector3.left*7.81f);Use(98,0);
                Check(!w.waiting,"posture settles again");
            }
            w.rolled-=4610;
            var passenger=plot.bed+w.Passengers(FulmarLine.Clock);
            Aim(passenger,passenger+new Vector3(-2.78f,.18f,-1.38f));
            VaultFrame("Passengers",eye.position,passenger,48);
            Use(99,0);
            Check(w.spots==7 && w.rolled>0,"roll exposes three passengers");
            for(int j=1;j<=2;j++)
            {
                VisitNo(passage+j);
                AboveTail();Use(91,0);AtPost();Use(92,w.mark);
            }
            Check(w.visits==3 && w.Leader,"three voyages grow the calf");
            var calf=plot.bed+w.Calf(FulmarLine.Clock);
            Aim(calf,calf+new Vector3(3.89f,.427f,-1.41f));Use(96,0);Use(96,1);
            Check(w.departed>0 && !w.feeding,"calf leaves before unlock");
            w.departed-=14500;
            Use(96,1);Check(!w.feeding,"must follow to the new ground");
            calf=plot.bed+w.Calf(FulmarLine.Clock);
            Aim(calf,calf+new Vector3(3.29f,.71f,-1.22f));Use(96,1);
            Check(w.feeding,"feeding school discovered");
            AtPost();Use(97,0);Use(90,2);
            Check(w.watch==2,"turtle watch after whales");
            for(int j=0;j<2;j++)
            {
                var mat=plot.bed+w.Bed(j,FulmarLine.Clock);
                Aim(mat,mat+new Vector3(-.321f,2.32f,-.316f));
                Use(95,j);
                Check((w.mats&(1<<j))==0,"photograph first");
                Use(94,j);Use(95,j);Use(95,j);
            }
            Check(w.mats==3 && w.frames==3 && w.ageA==0,"both seed mats aboard");
            AtPost();Use(97,0);
            VisitNo(passage+4);
            Use(90,2);
            Check(w.ageA==2 && w.ageB==2 && w.Garden(0)!=w.Garden(1),"different growth along warm and cool paths");
            for(int j=0;j<12;j++){Call(session,"UpdatePlots",vault);yield return null;}
            var garden=plot.bed+w.Bed(0,FulmarLine.Clock);
            Aim(garden,garden+new Vector3(1.67f,2.64f,-1.83f));
            VaultFrame("Coir",eye.position,garden,49);
            VaultFrame("Overhead",plot.bed+new Vector3(0,12.4f,-1.98f),plot.bed+Vector3.up*5.21f,75);
            VaultFrame("Pair",plot.bed+new Vector3(0,10.61f,-13.31f),plot.bed+Vector3.up*5.21f,55);
            Use(94,0);
            Check((w.frames&64)!=0,"returning garden photographed");
            AtPost();Use(97,0);
            VisitNo(passage);
            Check(w.watch==0,"return cove to service");
        }
        {
            var journal=captain.Harbor.Rails;
            var water=journal.Survey;
            var buoy=plot.bed;buoy.y=captain.SeaLevel;
            VerifyReckoningCrew(buoy,vault.seed);
            long launched=FulmarLine.Clock;
            bool Start(int num)=>water.Act(103,0,num,buoy,launched);
            void Grab(int op,int n=0,int stale=0)
            {
                Set(Get(sailor,"Harbor"),"orderAt",0f);
                Call(session,"HarborOrder",1,sailor,new CoopInput{slot=op,specimen=n,revision=journal.revision+stale});
                Call(session,"ShowTransect");
            }
            void Go(Vector3 destination)
            {
                var from=destination+new Vector3(-1.17f,-1.32f,-.43f);
                Aim(destination,from);
                Call(session,"ShowTransect");
            }
            Check(Start(vault.seed) && !Start(vault.seed),"one current study at a time");
            Call(session,"OpenChapter",2,0);Set(session,"listingGroup",6);Call(session,"FillLedger");
            Call(session,"SeeFix",water);
            for(int frames=0;frames<4;frames++)yield return null;
            EndUI("Reckoning");Call(session,"CloseLedger");
            Check(!water.Act(105,0,vault.seed+1,buoy,launched+20000) && !water.Act(105,-1,vault.seed,buoy,launched+20000),"drifter scope and depth validation");
            Go(water.Path(0,18));Grab(105,0);
            Check(water.known==0,"probe cannot surface early");
            var fix=water.destination;fix.y=buoy.y;
            Go(fix);Grab(104,0,-1);
            Check(!water.revealed,"stale survey pin refused");
            Grab(104);Grab(104);
            Check(water.fixes==1 && water.error<2.1f && water.revealed,"near-surface pin, no second guess");
            water.released-=20400;
            for(int i=0;i<3;i++)
            {
                var endpoint=water.Path(i,18);
                Go(endpoint);
                if(i==1)VaultFrame("Drifter",eye.position,endpoint,41);
                Grab(105,i);Grab(105,i);
            }
            Check(water.known==7 && water.casts==3,"one read per drifter");
            var raft=water.Drift(FulmarLine.Clock);
            Go(raft);
            VaultFrame("Cargo",raft+new Vector3(2.721f,1.317f,-2.116f),raft,44);
            Grab(106);Grab(107,1);
            Check(water.intercepted && water.inTransit==0,"recover instrument and require return to buoy");
            Go(buoy);Grab(107,2);Grab(108);
            Check(water.inTransit>0 && water.cargo==2 && water.sent==0,"capsule sent along selected path");
            water.inTransit-=19300;
            Go(water.Sample(FulmarLine.Clock));Grab(108);Grab(108);
            Check(water.sent==1 && !water.testing,"one instrument returned");
            Call(session,"OpenChapter",2,0);Set(session,"listingGroup",6);Call(session,"FillLedger");
            Call(session,"SeeFix",water);
            for(int j=0;j<6;j++)yield return null;
            EndUI("Transect");Call(session,"CloseLedger");
            var study=JsonUtility.FromJson<CurrentStudy>(JsonUtility.ToJson(water));
            Check(study.Act(103,0,vault.seed,buoy,launched) && (study.Path(1,18)-water.Path(1,18)).magnitude>.02f,"tide changes on next transect");
            AtPost();
        }
        Use(0,1);Use(1,1);Use(1,1);Use(2,1);Use(3,2);Use(3,0);
        Check(plot.Station && plot.holes==2 && plot.flood==5 && !plot.Landed,"twin openings and partial flooding");
        Call(session,"OpenChapter",3,0);Set(session,"listingGroup",4);Call(session,"FillLedger");
        for(int i=0;i<6;i++)yield return null;
        EndUI("Cove");Call(session,"CloseLedger");
        AtPost();
        var hull=(Transform)Get(view,"hull");
        VaultFrame("Plover",hull.TransformPoint(new Vector3(14.12f,2.952f,-15.11f)),hull.position,56);
        Use(3,1);Use(2,0);
        Check(plot.Moving && plot.roll==88 && plot.trim==1,"drop freezes trim");
        plot.dropped-=8;Call(session,"UpdatePlots",vault);
        VaultFrame("Roll",hull.position+new Vector3(5.13f,2.11f,-18.51f),hull.position,49);
        plot.dropped-=11;
        Aim(plot.Pivot+Vector3.forward,plot.Pivot);
        Check(plot.Moving,"no collision around an occupied diver");
        AtPost();
        Check(plot.Landed && hull.GetComponentsInChildren<Collider>().All(c=>c.enabled),"occupancy clear and wreck solid");
        VaultFrame("Packet",plot.Pivot+new Vector3(13.24f,3.257f,15.87f),plot.Pivot,56);
        VaultFrame("Cathedral",plot.Pivot+Vector3.back*9.68f,plot.Pivot,77);
        VaultFrame("BelowDeck",plot.Pivot+Vector3.back*4.88f,plot.Pivot,82);
        if(!plot.Landed)yield break;
        Check(!Physics.SphereCast(plot.Pivot+Vector3.back*8,.42f,Vector3.forward,out var end,16,
            BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore),"stern to bow through wreck "+end.collider?.name);
        Use(6,1);
        int f=0;
        while(plot.tint!=plot.Pigment && ++f<4)Use(5,0);
        for(int i=0;i<3;i++)
        {
            var target=plot.Point(DivePlot.Lights[i]);
            Aim(target,target+Vector3.back*1.604f);
            for(int j=0;j<plot.Required(i);j++)Use(4,i);
            Check(plot.Path==i+1,"turn mirror "+i+" focus "+Call(session,"FieldFocus",Get(sailor,"Diver"),plot));
        }
        AtPost();Use(6,0);Use(7,1);
        Check(!plot.Lit && plot.tint==0,"dusk lens memory");
        Use(7,0);
        Check(plot.Lit,"day lens memory and filter");
        var sun=plot.Point(DivePlot.Panel);
        Aim(sun,sun+Vector3.back*1.814f);
        VaultFrame("Gate",sun+new Vector3(.54f,.48f,-1.786f),sun,68);
        Use(8,0);Use(8,0);
        Check(plot.opened,"open sun seal once "+Call(session,"FieldFocus",Get(sailor,"Diver"),plot));
        VaultFrame("GlassPath",plot.Pivot+Vector3.back*3.883f,plot.Pivot,83);
        AtPost();Use(0,2);Use(0,1);
        Check(plot.opened && plot.Lit && plot.roll==88 && plot.Landed,"reserve round trip preserves wreck");
        {
            var file=plot.Chapel;
            var basePoint=LowChapel.Base(plot);
            int slotBefore=captain.Optic;bool onBefore=captain.OpticOn;
            void Port(int k)
            {
                var mark=basePoint+file.Target(plot.seed,k);
                Aim(mark,mark+new Vector3(.044f,.095f,-1.586f));
                Use(102,k);
            }
            void Leaf(int i)
            {
                AtPost();Use(101,0);Use(100,i);
                Check(file.page==i,"west shelf file "+i);
            }
            void ReadAll(){Port(0);Port(1);Port(2);}
            AtPost();Use(100,1,-1);Use(100,1,0,2);Use(100,10);
            Check(file.page==0,"reserve evidence gate, owner and revision");
            Leaf(1);Use(102,0);Use(103,file.Address(plot.seed));Use(0,2);
            Check(!file.Complete && file.clues==0 && plot.Station,"no remote port or early cabin");
            ReadAll();Use(103,file.Address(plot.seed)^1);
            Check(file.clues==7 && !file.Complete,"read all ports and refuse swapped seam");
            Use(103,file.Address(plot.seed));
            Check(file.Complete && file.Passage,"overlapping decks identified");
            int firstPair=file.RegisterKey(plot.seed);
            var pairs=new System.Collections.Generic.HashSet<int>();
            var combinations=new System.Collections.Generic.HashSet<int>();
            for(int sampleSeed=1;sampleSeed<=4096;sampleSeed++)
            {
                pairs.Add(file.RegisterKey(sampleSeed));
                combinations.Add(file.Address(sampleSeed));
            }
            Check(pairs.Count==30 && pairs.Min()==0 && pairs.Max()==29 && combinations.Count==8,
                "all thirty paired ships and eight seam addresses");
            var archive=new LowChapel();
            Check(archive.NextRegister(-1)==-1 && LowChapel.LastMail.Distinct().Count()==30 &&
                pairs.Select(LowChapel.FromTo).Distinct().Count()==30 &&
                LowChapel.FromTo(firstPair)==LowChapel.Hulls[file.Left(plot.seed)]+" to "+LowChapel.Hulls[file.Right(plot.seed)],
                "thirty unique letter routes, matching names and empty archive");
            archive.registers=(1<<1)|(1<<29);
            Check(archive.NextRegister(-1)==1 && archive.NextRegister(1)==29 && archive.NextRegister(29)==1,
                "only copied letters are readable and wrap");
            var portway=basePoint+file.Gangway(plot.seed);
            var mail=basePoint+file.Desk(plot.seed);
            Use(106,0);
            Check(file.registers==0,"no remote letter through the wall");
            Aim(mail,portway+new Vector3(0,1.566f,-3.94f));
            bool crossed=true;
            for(int step=0;step<91;step++)
            {
                var desired=portway+new Vector3(0,1.566f,-3.94f+.08f*(step+1));
                controller.Move(Vector3.ClampMagnitude(desired-eye.position,.085f));
                if((desired-eye.position).magnitude>.14f){crossed=false;break;}
            }
            Check(crossed,"swim through broken oak gallery to steel cabin "+(eye.position-portway));
            eye.LookAt(mail);
            Physics.SyncTransforms();
            VaultFrame("Mail",portway+new Vector3(-.412f,1.944f,2.876f),mail,51);
            Use(106,0,-1);Use(106,1);Use(106,0,0,2);
            Check(file.registers==0,"only the right diver with a current ticket");
            Use(106,0);
            int copied=plot.revision;
            Use(106,0);
            Check(file.registers==(1<<firstPair) && file.Copied(plot.seed) && plot.revision==copied,
                "one letter per pairing");
            VaultFrame("Passage",portway+new Vector3(-.046f,1.584f,-1.91f),portway+new Vector3(.119f,1.445f,3.188f),68);
            for(int step=0;step<38;step++)controller.Move(Vector3.forward*.082f);
            Check((eye.position-portway).z>6,"open escape past the register");
            for(int step=0;step<130;step++)controller.Move(Vector3.back*.082f);
            Check((eye.position-portway).z< -3.74f,"return through the seam");
            for(int t=0;t<32;t++){Call(session,"UpdatePlots",vault);yield return null;}
            VaultFrame("Vesper",basePoint+new Vector3(1.154f,2.253f,-5.47f),basePoint+new Vector3(0,1.424f,.46f),56);
            Leaf(2);Port(1);
            Check(file.forecast==0,"no blind diversion");
            Port(0);int original=file.Lost(plot.seed);
            Port(1);Port(0);Use(103,file.Lost(plot.seed));
            Check(original!=file.Lost(plot.seed) && file.Complete,"intervene and recheck");
            int outcome=file.Landing;
            Use(106,outcome);
            Check(outcome>0 && !file.HasRecord(false,outcome),"cannot read the slip from the pool");
            Use(101,0);
            var deskPoint=basePoint+file.LogSpot;
            Aim(deskPoint,deskPoint+Vector3.back*1.624f+Vector3.up*.188f);
            VaultFrame("Slip",deskPoint+new Vector3(2.814f,1.62f,-3.6f),deskPoint+new Vector3(-.56f,.29f,1.063f),63);
            Use(106,outcome,0,2);Use(106,outcome,-1);Use(106,outcome%3+1);
            Check(file.landingLog==0 && Get(view,"slip") is Transform,"slip persists on close, reject visitor, stale and different outcome");
            Use(106,outcome);int logged=plot.revision;Use(106,outcome);
            Check(file.HasRecord(false,outcome) && logged==plot.revision,"read slip once after closing");
            for(int j=0;j<3;j++)
            {
                Leaf(2);Port(0);
                Port(1);Use(103,file.Lost(plot.seed));
                Check(file.Landing==outcome,"a changed diversion requires a fresh reading");
                Port(0);Use(103,file.Lost(plot.seed));outcome=file.Landing;
                Aim(deskPoint,deskPoint+Vector3.back*1.624f+Vector3.up*.188f);
                Use(106,outcome);
                var nursery=(Transform)Get(view,"smallWhale");
                Check((nursery && nursery.gameObject.activeInHierarchy)==(outcome!=2),"visible nursery outcome "+outcome);
                VaultFrame("Slip"+outcome,deskPoint+new Vector3(2.9f,2.36f,-4.36f),deskPoint+new Vector3(-.63f,.18f,1.96f),56);
            }
            Check(file.landingLog==7,"all three slip outcomes");
            Check(DiveAudio.KestrelExposure(Vector3.zero,1)>DiveAudio.KestrelExposure(Vector3.zero,0)
                && DiveAudio.KestrelExposure(Vector3.forward*4,1)<DiveAudio.KestrelExposure(Vector3.zero,0)
                && DiveAudio.KestrelExposure(Vector3.right*22,1)==0,"Kestrel wind attenuates indoors and beyond pier");
            foreach(string soundName in new[]{"KestrelWire","KestrelWind"})
            {
                var effect=Resources.Load<AudioClip>("DiveSounds/"+soundName);
                Check(effect && effect.channels==1 && effect.length>2,"Kestrel foley "+soundName);
            }
            captain.SetOptics(captain.LampLevel,captain.VisionLevel,1,false);
            Leaf(3);Port(2);
            for(int i=0;i<5;i++)
            {
                file.lit-=420;
                captain.SetOptics(captain.LampLevel,captain.VisionLevel,1,i%2==0);
                Call(session,"UpdatePlots",vault);
            }
            Check(file.flashes==3 && file.heard && !file.Complete,"three lit transitions");
            file.echo=FulmarLine.Clock-275;Port(2);
            Check(file.repeat && file.Complete,"answering light opens two locks");
            Leaf(3);Check(file.mistakes==1 && file.echo>0,"light initiates a repeat");
            Leaf(4);ReadAll();Use(103,file.Address(plot.seed));
            Check(file.Complete,"three sounding traces");
            for(int frame=0;frame<6;frame++){Call(session,"UpdatePlots",vault);yield return null;}
            VaultFrame("Leadline",basePoint+new Vector3(-.4f,1.66f,-3.55f),basePoint+new Vector3(0,1.22f,0),59);
            Leaf(5);Port(1);Use(103,3);
            Check(file.load==0 && !file.Balanced,"refuse excess mass");
            for(int n=0;n<18;n++){Call(session,"UpdatePlots",vault);yield return null;}
            var rocker=(Transform)Get(view,"balance");
            var floorBlock=rocker.GetComponent<BoxCollider>();
            Check(floorBlock && floorBlock.enabled && rocker.right.y<-.015f &&
                Vector3.Dot(rocker.up,((Transform)Get(view,"fulcrum")).up)>.999f,"rocker, floor collision and port frame tilt together");
            VaultFrame("Balance",basePoint+new Vector3(-.81f,1.83f,-5.45f),basePoint+new Vector3(0,1.14f,.46f),61);
            Use(105,0);Port(0);Port(1);Use(103,3);
            Check(file.Balanced && file.Complete,"one and two replace three");
            for(int side=1;side<=2;side++)
            {
                var pagePoint=basePoint+file.LogSpot;
                Aim(pagePoint,pagePoint+new Vector3(.09f,.125f,-1.316f));
                Use(106,3-side);Use(106,side,0,2);
                Check(file.Alcove==side && !file.HasRecord(true,side),"reject opposite register and bystander");
                Use(106,side);int mark=plot.revision;Use(106,side);
                Check(file.HasRecord(true,side) && mark==plot.revision,"founder record once "+side);
                VaultFrame("Founder"+side,pagePoint+new Vector3(.31f,.51f,-2.633f),pagePoint,58);
                VaultFrame("Passage"+side,basePoint+new Vector3(side==1?-1.65f:1.65f,1.72f,.96f),pagePoint,67);
                Use(105,0);
                Check(!file.Balanced && file.ListDegrees==0 && !((Transform)Get(view,"bankBook")).gameObject.activeSelf,
                    "emergency reset removes the active clue and levels the floor");
                if(side==1){Port(2);Use(103,2);Use(103,1);}
            }
            Check(file.chamberLog==3 && file.Complete,"both weight combinations recorded");
            Leaf(6);ReadAll();
            for(int frame=0;frame<8;frame++){Call(session,"UpdatePlots",vault);yield return null;}
            VaultFrame("LastWatch",basePoint+new Vector3(.3f,2.2f,-4.3f),basePoint+new Vector3(0,1.08f,-.4f),52);
            Use(103,(file.Address(plot.seed)+2)%3);
            Check(!file.Complete,"wrong wreck theory refused");
            Use(103,file.Address(plot.seed));Check(file.Complete,"wreck accident reconstructed");
            Leaf(7);ReadAll();Use(103,file.Address(plot.seed));
            Check(file.heard && file.Complete,"patterned tile with lamp");
            for(int i=0;i<25;i++){Call(session,"UpdatePlots",vault);yield return null;}
            var ribs=(Transform[])Get(view,"shutters");
            Check(Quaternion.Angle(ribs[file.Address(plot.seed)].localRotation,ribs[(file.Address(plot.seed)+1)%3].localRotation)>18,
                "recess and reflected ribs separate without hue");
            VaultFrame("Ribbed",basePoint+new Vector3(-.69f,1.81f,-5.05f),basePoint+new Vector3(0,1.17f,.28f),62);
            captain.SetOptics(captain.LampLevel,captain.VisionLevel,slotBefore,onBefore);
            Leaf(8);
            foreach(var step in new[]{new Vector3(-2,1.9f,-2),new Vector3(-2,2,1),new Vector3(1,2,1),new Vector3(1,2,-2)})
                Aim(basePoint,basePoint+step);
            Use(104,0);Port(2);
            Check(file.swim.Count==4 && !file.recording && file.copyIndex==0,"record real route and reject shortcut");
            ReadAll();Check(file.Complete,"false continuation");
            Leaf(9);ReadAll();Use(103,file.Address(plot.seed));
            Check(file.Complete && file.jets==7 && file.coasts==2,"silt plan from starboard");
            Port(0);Check(file.annex==1,"silt second view");
            for(int frame=0;frame<6;frame++){Call(session,"UpdatePlots",vault);yield return null;}
            VaultFrame("Nave",basePoint+new Vector3(-1.637f,2.846f,-3.08f),basePoint+new Vector3(0,1.817f,2.87f),53);
            Leaf(10);Use(103,2);Use(103,1);
            Check(file.decisions==2 && file.Evidence==9 && file.history==511,"choose silence without overwriting");
            Use(103,0);Use(101,0);
            Check(file.page==0 && file.cycle==1 && file.solved==0 && file.swim==null,"new pair, erased track, old notes");
        }
        var run=book.Course;
        void Bottle(int op,int arg,int diff=0)
        {
            Set(sailor,"NextDiveAction",0f);
            Call(session,"PlotOrder",1,sailor,new CoopInput{slot=op,specimen=arg,revision=plot.revision,quotePlayers=run.revision+diff,
                rescueTarget=1,cargoRevision=plot.seed,aquarium=0});
            Call(session,"UpdatePlots",vault);Physics.SyncTransforms();
        }
        void AimAt(int i)
        {
            var icon=plot.Point(BottleRoute.Mark(i));
            Aim(icon,icon+BottleRoute.Face(i)*1.662f);
        }
        for(int k=0;k<300;k++)
        {
            int r=BottleRoute.Shuffle(k);
            if(!BottleRoute.Correct(r) || !BottleRoute.Fits(plot,BottleRoute.Code(plot,r,k%2==0)))throw new Exception("shuffle "+k);
        }
        int evaluated=0;
        for(int digits=1234;digits<=6543;digits++)
        {
            if(!BottleRoute.Correct(digits))continue;
            for(int lift=0;lift<2;lift++)
            {
                int initial=BottleRoute.Code(plot,digits,lift==1);
                var trials=new System.Collections.Generic.HashSet<int>{initial};
                for(int skip=0;skip<7;skip++)
                {
                    int v=BottleRoute.Variant(initial,skip);
                    if(!trials.Add(v) || v/10000!=initial/10000 || v%10!=initial%10 || !BottleRoute.Fits(plot,v))
                        throw new Exception("Invalid bottle variant "+initial+" -> "+v);
                    evaluated++;
                }
            }
        }
        Check(evaluated==5040 && !BottleRoute.Printable(10812345) && !BottleRoute.Printable(11022345) &&
            BottleRoute.Variant(11012345,7)==0,"seven unique reroutes of all 720 courses retain cargo, layout and destination");
        Check(!BottleRoute.Correct(1233) && !BottleRoute.Fits(plot,43211234),"300 layouts, repeated stamps and invalid recipe");
        AtPost();
        Bottle(23,1234);Bottle(22,7);Bottle(22,4,-1);
        Check(!run.active,"stale and invalid starts");
        Bottle(22,5);Bottle(26,0);
        Check(run.active && run.drafting && run.count==0 && plot.course==0,"no publishing unproven bottle");
        int[] stamps={1,4,0};
        foreach(int stop in stamps)
        {
            AimAt(stop);
            Set(sailor,"NextDiveAction",0f);
            Call(session,"BottlePrompt",(1,0),plot,true);
            Bottle(24,stop);
        }
        Check(run.Ready && run.route==2516 && run.step==0 && Get(session,"lastBottlePrint")!=null,"three photographs, no repeats "+run.route);
        Call(session,"OpenChapter",3,0);Set(session,"listingGroup",5);Call(session,"FillLedger");
        Call(session,"CluePhoto",run,1);
        for(int j=0;j<7;j++)yield return null;
        EndUI("BottlePhoto");Call(session,"StopViewing");Call(session,"CloseLedger");
        void Follow()
        {
            AimAt(4);Bottle(25,4);Check(run.step==0,"shortcut rejected");
            foreach(int stop in stamps){AimAt(stop);Bottle(25,stop);}
            Check(run.step==3,"visited all three stamps");
            if(run.floating)
            {
                run.lifted-=6000;
                var before=run.Goal(plot,run.lifted+5999);
                var after=run.Goal(plot,run.lifted+6001);
                Check(after.y>before.y && after.y-before.y<.002f,"letter crosses the second continuously");
                var top=run.Goal(plot,run.lifted+9100);
                Check(top==run.Goal(plot,run.lifted+19500),"letter stops at the surface of its bag");
            }
            var letter=run.Goal(plot,FulmarLine.Clock);
            Aim(letter,letter+Vector3.forward*1.672f);
            Call(session,"UpdatePlots",vault);
            VaultFrame(run.floating?"LiftBag":"Letter",letter+new Vector3(.466f,.28f,1.414f),letter+Vector3.up*(run.floating?.309f:0),54);
            Aim(run.Goal(plot,FulmarLine.Clock),eye.position);
            Bottle(25,6);
            Check(run.Returning,"retrieved real or floating letter");
            AtPost();Bottle(26,0);Bottle(26,0);
        }
        Follow();
        Check(!run.active && plot.course==BottleRoute.Code(plot,2516,false) && run.proofs==1 && run.clears==0,"seal after proof once");
        Bottle(23,plot.course+10000);
        Follow();
        Check(!run.active && run.clears==1 && run.previous==plot.course+10000 && run.best>=1,"buoyant variation and one finish");
        Set(Get(sailor,"Harbor"),"orderAt",0f);
        Call(session,"HarborOrder",1,sailor,new CoopInput{slot=78,revision=run.revision});
        Check(run.favorite==run.previous && run.favorite!=0,"favorite matches variation");
        int firstCode=run.favorite,oldRevision=run.revision;
        var legacy=JsonUtility.FromJson<BottleRoute>("{\"favorite\":"+firstCode+"}");
        for(int j=0;j<5;j++)
        {
            legacy.previous=BottleRoute.Variant(firstCode,j);
            Check(legacy.Keep() && legacy.Star(j+1)==firstCode && !legacy.Keep(),"carry legacy favorite on insert "+j);
        }
        legacy.previous=BottleRoute.Variant(firstCode,6);
        Check(!legacy.Keep() && legacy.Star(5)==firstCode && !legacy.Forget(8,firstCode) &&
            legacy.Forget(2,legacy.Star(2)) && legacy.Star(4)==firstCode && legacy.Keep(),"full shelf keeps oldest until explicit removal");
        void StarOrder(int idx,int code,int ticket)
        {
            Set(Get(sailor,"Harbor"),"orderAt",0f);
            Call(session,"HarborOrder",1,sailor,new CoopInput{slot=78,specimen=idx,aquarium=code,revision=ticket});
        }
        StarOrder(0,0,oldRevision);StarOrder(1,firstCode,oldRevision-1);StarOrder(1,firstCode+1,oldRevision);
        Check(run.revision==oldRevision && run.Star(0)==firstCode,"duplicate and stale favorite commands rejected");
        Bottle(23,BottleRoute.Variant(firstCode,2));
        StarOrder(1,firstCode,run.revision);
        Check(run.active && run.floating && run.favorite==firstCode && run.Target!=stamps[0],"reroute preserves favorite mid-run");
        Set(Get(sailor,"Harbor"),"orderAt",0f);
        Call(session,"HarborOrder",1,sailor,new CoopInput{slot=77,revision=run.revision});
        StarOrder(1,firstCode,run.revision);
        Check(!run.active && !run.Saved(firstCode) && run.previous==firstCode && plot.course==firstCode-10000,"explicit removal keeps sealed course");
        StarOrder(0,0,run.revision);
        Check(run.Saved(firstCode),"resave without losing original cargo");
        Call(session,"OpenChapter",3,0);Set(session,"listingGroup",5);Call(session,"FillLedger");
        for(int j=0;j<6;j++)yield return null;
        EndUI("Bottles");Call(session,"CloseLedger");
        AtPost();Use(10,0);Use(10,4);Use(12,6);
        Check(plot.cup==0 && !plot.Named,"no invalid cup or premature name");
        Use(10,1);Use(10,2);
        Check(plot.HasCup && plot.cup==1 && !plot.tenant && !plot.emptyWater,"cup left by the western shelf");
        long setDown=plot.left;
        Aim(plot.Den,plot.Den+Vector3.back*27.4f);
        Check(plot.emptyWater && !plot.tenant,"clear water recorded before return");
        AtPost();plot.left=setDown-69;Call(session,"UpdatePlots",vault);
        Check(!plot.tenant,"do not spawn under the crew");
        Aim(plot.Den,plot.Den+Vector3.back*27.4f);
        Check(plot.tenant,"octopus chooses the cup");
        Vector3 cup=plot.Den,spot=cup+Vector3.up*.298f;
        Aim(spot,spot+Vector3.back*.95f);Use(11,0);
        Check(plot.observed==0,"startled octopus");
        Aim(spot,spot+Vector3.back*2);Use(11,0);
        Check(plot.observed==1,"survey the cup "+Call(session,"FieldFocus",Get(sailor,"Diver"),plot));
        Set(view,"confidence",1f);Call(session,"UpdatePlots",vault);
        VaultFrame("Tenant",cup+new Vector3(.395f,.564f,-.758f),spot,46);
        Check(((Transform[])Get(view,"arms")).All(t=>t && t.childCount>0),"eight articulated arms");
        AtPost();Use(12,0);Use(12,133);Use(12,32,0,2);
        Check(!plot.Named,"invalid and guest names refused");
        Use(12,29);Use(12,18);Use(13,0);
        Check(plot.Named && plot.place==29 && plot.reports==0,"name locked and no remote filing");
        Aim(spot,spot+Vector3.right*2);Use(13,0);
        Check(plot.reports==0,"report must match angle");
        Aim(spot,spot+Vector3.back*2);Use(13,0);Use(13,0);
        Check(plot.reports==1 && !plot.Watch(DateTimeOffset.UtcNow.ToUnixTimeSeconds()),"one request per watch");
        plot.requested-=121;Use(13,0);
        Aim(spot,spot+Vector3.right*2);Use(13,0);
        Check(plot.reports==2,"return request uses a new viewpoint");
        {
            var toys=plot.Puzzle;
            Aim(spot,spot+Vector3.back*1.67f);
            Use(80,0,0,2);Use(80,3);Use(81,0);Use(82,0);
            Check(toys.props==0 && !toys.built,"no guest props or skipped sequence");
            for(int i=0;i<3;i++)Use(80,i);
            toys.moved-=4000;Call(session,"UpdatePlots",vault);
            Check(toys.props==7 && toys.placed==0,"no rearrangement under observation");
            Aim(spot,spot+Vector3.back*16);
            Check(toys.Ready,"quiet water lets the octopus reorganise");
            Aim(spot,spot+Vector3.back*1.68f);
            Use(81,toys.Button(plot.seed,0));Use(81,toys.Button(plot.seed,0));
            Check(toys.shown==0,"wrong step resets that demonstration");
            for(int i=0;i<2;i++)for(int k=0;k<3;k++)Use(81,toys.Button(plot.seed,k));
            Use(82,0);
            Check(toys.built && toys.solution==0 && toys.Learnt,"two demonstrations before assembly");
            for(int step=0;step<3;step++)
            {
                toys.copy-=1300;
                Call(session,"UpdatePlots",vault);
                Check(toys.solution==step+1,"octopus moves latch "+step);
            }
            for(int i=0;i<32;i++){Call(session,"UpdatePlots",vault);yield return null;}
            VaultFrame("Thimble",plot.Den+new Vector3(.279f,.726f,-1.311f),plot.Den+new Vector3(-.086f,.147f,-.153f),47);
            var lensTime=Get(sailor,"Diver");
            Debug.Log("THIMBLE before re-aim "+Call(session,"FieldFocus",lensTime,plot)+" gap "+(spot-eye.position).magnitude+" live "+Call(session,"CanVisit",lensTime));
            Aim(spot,spot+Vector3.back*1.68f);
            Check((int)Call(session,"FieldFocus",lensTime,plot)==5,"watcher faces cup on reset");
            Use(83,0);Use(83,0);
            Check(!toys.built && toys.solves==1 && toys.demonstrations==1,"a familiar puzzle needs one new demonstration");
        }
        AtPost();Use(10,3);
        Check(plot.cup==3 && !plot.tenant && plot.reports==2 && plot.place==29,"relocation preserves history");
        var tinker=plot.Workshop;
        long tideAt=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        int solutions=0;
        for(int n=0;n<64;n++)
        {
            var runA=TideWorks.Flow(n,false);
            var runB=TideWorks.Flow(n,true);
            if(runA is >=9 and <=11 && runB is >=9 and <=11)solutions++;
            if(runA is <0 or >12 || runB is <0 or >12)throw new Exception("Lost flow "+n);
        }
        Check(solutions==8 && TideWorks.Flow(1,false)==9 && TideWorks.Flow(1,true)==3,"64 channel designs in both directions");
        Check(!TideWorks.Unpack(99999999,out _,out _,out _,out _) && !TideWorks.Unpack(779477248,out _,out _,out _,out _) &&
            TideWorks.Unpack(779477247,out var highPlan,out int fullPort,out int highTrim,out int highFirst) &&
            highPlan.Plan(new DivePlot{trim=highTrim,holes=fullPort,first=highFirst})==779477247,"plan boundaries");
        Use(40,0);
        void AtDial()=>Aim(plot.Console,plot.Console+Vector3.back*1.856f+Vector3.up*.237f);
        AtDial();
        Check((int)Call(session,"FieldFocus",Get(sailor,"Diver"),plot)==6,"dials accessible");
        Use(40,0,-1);Use(40,0,0,2);Use(40,3);Use(43,-1);Use(47,4);
        Check(tinker.sluices==0 && tinker.shape==0 && tinker.clutch==0,"owner, proximity, revision, socket bounds");
        Use(40,0);Use(41,0);Use(42,0);Use(41,0);
        Check(tinker.Mill==3 && tinker.inspected==1,"scoop only passes incoming tide");
        Use(40,0);Use(40,0);Use(40,1);Use(40,1);Use(40,2);Use(40,2);Use(40,2);
        Use(41,0);Use(42,0);Use(41,0);
        Check(tinker.Mill==9 && tinker.inspected==3 && tinker.sluices==59,"stable on flood and ebb");
        Use(43,3);Check(!tinker.Running,"stall under load");Use(44,1);
        Check(tinker.Running && tinker.Travel(tideAt+30)==1,"balanced double drive");
        tinker.turned=tideAt-21;Use(42,0);
        Check(tinker.ebb && tinker.Travel(tideAt+29)==0 && tinker.travel==1,"ebb resets winch");
        Use(42,0);
        Use(45,0);Use(45,0);Use(45,1);Use(45,2);Use(45,2);Use(45,2);
        Check(tinker.Signals(tinker.Read(false,0,tideAt))==5 && tinker.Signals(tinker.Read(true,Mathf.PI,tideAt))==6,"overhead and swimmer signals");
        for(int j=0;j<4;j++)
        {
            Use(46,j);
            Check(tinker.Signals(tinker.Read(true,0,tideAt))==(j==0?8:j==1?2:j==2?1:4),"solo sensor "+j);
        }
        Use(47,1);
        long sow=tinker.planted;
        Check(tinker.Calm && tinker.shade==0 && tinker.Growth(sow)==0 &&
            Mathf.Approximately(tinker.Growth(sow+51),.5f) && tinker.Growth(sow+102)==1,"garden starts empty in open sun");
        Use(49,1);
        long shadeAt=tinker.planted;
        float inSun=Mathf.Clamp01((shadeAt-sow)/102f);
        Use(48,2);
        // Each order timestamps the last rate change, including a change of cut.
        float age=Mathf.Clamp01(inSun+(tinker.planted-shadeAt)/72f);
        Check(tinker.shade==1 && tinker.pattern==2 && tinker.Growth(tinker.planted+72)==1 &&
            Mathf.Approximately(tinker.Growth(tinker.planted),age) &&
            Mathf.Approximately(tinker.Growth(tinker.planted+36),Mathf.Clamp01(age+.5f)),"garden grows on calm supply");
        Use(47,0);Use(47,3);Use(48,1);Use(50,0);
        Check(tinker.shape==3 && tinker.preview>tideAt && tinker.Growth(tinker.planted)==0,"removal, tunnel and preview");
        Use(51,0);
        int blueprint=plot.savedLayout;
        var spare=new DivePlot{kind=1,bed=plot.bed+Vector3.forward*2};
        Check(blueprint!=0 && TideWorks.Apply(blueprint,spare,tideAt) && spare.planFirst==3 && spare.flood==0 &&
            spare.holes==2 && spare.trim==1 && spare.Workshop.inspected==0 && !spare.opened && spare.Workshop.tracing==0,"fork layout only");
        spare.holes=7;
        Check(!TideWorks.Apply(blueprint,spare,tideAt),"plan will not fill cut ports");
        Use(52,int.MaxValue);Use(52,blueprint,0,2);Use(52,blueprint,-1);
        Check(plot.Workshop==tinker,"invalid plan ignored");
        Use(40,1);Use(52,blueprint);
        Check(plot.Workshop!=tinker && plot.roll==88 && plot.Lit && plot.Workshop.Plan(plot)==blueprint && plot.reports==2,"fitted to settled site");
        tinker=plot.Workshop;
        Use(41,0);Use(50,0);Use(46,0);
        var worksAt=plot.bed+TideWorks.Offset;
        var reefAt=plot.bed+TideWorks.Reef;
        for(int j=0;j<18;j++){AtDial();yield return null;}
        AtDial();
        Check(((LineRenderer[])Get(view,"lines")).All(x=>x.enabled) && ((ParticleSystem)Get(view,"spray")).isPlaying,"tracer plus aerator enabled");
        Check(OceanRenderer.Active.InsideWorkshop(reefAt,0) && OceanRenderer.Active.InsideWorkshop(worksAt,0) &&
            !OceanRenderer.Active.InsideWorkshop(reefAt+Vector3.forward*14,1),"workshop excludes only local ground cover");
        VaultFrame("Workshop",worksAt+new Vector3(3.831f,3.58f,-4.795f),worksAt+Vector3.up*.973f,52);
        VaultFrame("Wheel",worksAt+new Vector3(-2.621f,1.629f,.292f),worksAt+new Vector3(-.716f,1.338f,1.912f),49);
        VaultFrame("Lacewing",reefAt+new Vector3(-2,1.574f,-6.271f),reefAt+Vector3.up*1.736f,55);
        VaultFrame("Arbor",reefAt+new Vector3(.23f,1.248f,-3.118f),reefAt+Vector3.up*1.566f,67);
        Call(session,"OpenChapter",3,0);Set(session,"listingGroup",8);Call(session,"FillLedger");
        for(int j=0;j<7;j++)yield return null;
        EndUI("Sluice");Set(session,"listingGroup",12);Set(session,"layoutCode",blueprint);Set(session,"layoutSeed",plot.seed);Call(session,"FillLedger");
        for(int j=0;j<7;j++)yield return null;
        EndUI("Plans");Call(session,"ProjectLayout",plot,tinker);
        for(int j=0;j<7;j++)yield return null;
        EndUI("Projection");Call(session,"StopViewing");Call(session,"CloseLedger");
        AtDial();tinker.planted=tideAt-380;Use(45,3);
        VerifyCoveCrew(sailor,plot,view);AtDial();
        Call(session,"ChartSound",vault);
        var ropeway=vault.sound.gorge;
        Check(ropeway is {revision:>0},"canyon located");
        if(ropeway is {revision:>0})
        {
            void Respire()
            {
                Call(session,"DrawGorge",vault,vault.sound);
                Physics.SyncTransforms();
            }
            void Terminal(int port)
            {
                var target=ropeway.Gauge(port);
                Aim(target,target+Vector3.back*1.792f);Respire();
            }
            void Rail(int action,int item=0,int delta=0)
            {
                Set(sailor,"NextDiveAction",0f);
                Call(session,"PortOrder",1,sailor,new CoopInput{slot=action,specimen=item,aquarium=vault.sound.seed,
                    revision=ropeway.revision+delta});
                Respire();
            }
            Rail(28,0);Terminal(0);Rail(28,1);Rail(28,0,-1);
            Check(ropeway.marks==0,"no remote, wrong or late survey");
            Rail(28,0);Rail(29,0);
            Check(ropeway.marks==1 && ropeway.links==0,"anchor survey before cable");
            Terminal(2);Rail(28,2);Terminal(1);Rail(28,1);
            Terminal(0);Rail(29,0);Rail(30,1);
            Check(ropeway.marks==3 && ropeway.links==1 && ropeway.Busy && ropeway.Duration==9200,"first direct cable");
            void TestCarriage(int from)
            {
                long ms=FulmarLine.Clock;
                ropeway.departed=ms-3400;
                var handle=ropeway.Handle(ms);
                bool moving=FulmarLine.Follow(handle-Vector3.up*1.086f-Vector3.forward*.73f,Vector3.forward,.02f,out var shift);
                Check(moving && shift.sqrMagnitude>0 && shift.magnitude<=.074f &&
                    !FulmarLine.Follow(handle,Vector3.zero,.02f,out _),"swept grip and release "+from);
                ropeway.departed=ms-21000;Respire();
                Rail(31);Terminal(from+1);Rail(32);
                Check(ropeway.Snag(ms) && ropeway.Busy,"must clear the first snag "+from);
                var stop=ropeway.Handle(ms);
                Aim(stop,stop+Vector3.back*1.437f);Respire();
                VaultFrame("Carriage"+from,stop+new Vector3(1.525f,.912f,-1.931f),stop+new Vector3(0,.556f,.47f),52);
                Rail(31);Check(ropeway.Cleared && ropeway.arrived==from,"first guide freed "+from);
                // Replay an entire cleared passage through the live movement
                // controller. Advance the departure instant in fixed 30 Hz
                // increments so the fast and gentle grades get the same test.
                ropeway.departed=FulmarLine.Clock;
                Vector3 start=ropeway.Handle(ropeway.departed)+Vector3.back*.73f;
                controller.enabled=false;
                motor.transform.position=start-Vector3.up*1.086f;
                controller.enabled=true;
                motor.SetNetworkState(true,false,0);
                vit.ApplyNetworkState(88,captain.SeaLevel-eye.position.y);
                Physics.SyncTransforms();
                float peakError=0;
                int worstFrame=-1;
                int framesToEnd=ropeway.Duration*30/1000;
                for(int frameNumber=0;frameNumber<framesToEnd;frameNumber++)
                {
                    int elapsed=frameNumber*1000/30;
                    ropeway.departed=FulmarLine.Clock-elapsed;
                    motor.StepNetworkInput(Vector2.up,0,0,0,false,1f/30);
                    var desired=ropeway.Handle(ropeway.departed+elapsed+33)+Vector3.back*.73f;
                    float distanceToGrip=(motor.transform.position+Vector3.up*1.086f-desired).magnitude;
                    if(distanceToGrip>peakError){peakError=distanceToGrip;worstFrame=frameNumber;}
                }
                Check(peakError<.28f && motor.IsSwimming,"ride through cable "+from+" peak deviation "+peakError+" at "+worstFrame+"/"+framesToEnd);
                ropeway.departed=ms-35000;
                Terminal(from+1);Rail(32);Rail(32);
                Check(!ropeway.Busy && ropeway.arrived==(from==0?1:3),"load counted once "+from);
            }
            TestCarriage(0);
            Terminal(2);Rail(28,2);Terminal(1);Rail(29,3);Rail(30,2);
            Check(ropeway.links==3 && ropeway.marks==7 && ropeway.Duration==18700,"extended by switchback");
            TestCarriage(1);
            void LoadAt(int from,int type)
            {
                Terminal(from);Rail(30,type);
                ropeway.departed=FulmarLine.Clock-23000;
                Terminal(from+1);Rail(32);
            }
            LoadAt(0,3);Check(ropeway.specimens==0,"unprotected mount fails");
            LoadAt(1,3);Check(ropeway.specimens==1,"specimen intact by switchback");
            Terminal(0);Rail(37);Rail(38);
            Check(ropeway.proof<0 && !ropeway.open && ropeway.loads==3 && ropeway.mouldings==3,"pressure refusal spends no stock");
            Rail(34,0);Rail(34,2);Rail(34,4);Rail(37);
            Rail(35,1);Rail(38);Check(ropeway.proof==0 && !ropeway.open,"moving window invalidates test");
            Rail(37);Check(ropeway.proof<0,"unsupported panoramic glass");
            Rail(36,1);Rail(37);Check(ropeway.proof==1,"sheltered face supports longer span");
            Rail(36,0);Rail(35,0);Rail(37);Rail(38);
            Check(!ropeway.open && ropeway.Cost==5 && ropeway.proof==1,"missing stock blocks assembly");
            LoadAt(0,1);LoadAt(1,2);Terminal(0);
            Call(session,"OpenChapter",3,0);Set(session,"listingGroup",14);Call(session,"FillLedger");
            for(int j=0;j<7;j++)yield return null;
            EndUI("Glass");Call(session,"CloseLedger");
            Terminal(0);Rail(38);Rail(38);Rail(36,1);
            Check(ropeway.open && ropeway.route==0 && ropeway.loads==1 && ropeway.mouldings==0,"pressure-rated gallery fitted once");
            var aisle=ropeway.Aisle;
            for(int j=0;j<21;j++){Aim(aisle+Vector3.up*1.48f,aisle+new Vector3(-12.3f,1.486f,0));Respire();yield return null;}
            Check(OceanRenderer.Pocket(aisle+Vector3.up*1.4f)==1 && OceanRenderer.Pocket(aisle+Vector3.up*1.4f+Vector3.forward*1.72f)==0 &&
                !FulmarLine.Walk(aisle+new Vector3(18.43f,.82f,0)) && !FulmarLine.Walk(aisle+new Vector3(-18.43f,.82f,0)),"gallery dry, both exits open");
            for(int j=0;j<5;j++)
            {
                var eyePoint=aisle+new Vector3((j-2)*9.38f,1.563f,0);
                Aim(aisle+Vector3.right*24+Vector3.up*1.56f,eyePoint);Call(motor,"UpdateSwimmingState");
                Check(motor.IsSwimming==(j==0 || j==4),"dry walking and wet transitions "+j);
            }
            Respire();
            for(int direction=-1;direction<=1;direction+=2)
            {
                controller.enabled=false;
                motor.transform.position=aisle+new Vector3(-18.85f*direction,.09f,0);
                controller.enabled=true;
                vit.ApplyNetworkState(88,captain.SeaLevel-eye.position.y);
                motor.SetNetworkState(true,false,0);
                Physics.SyncTransforms();
                bool walked=false,emerged=false;
                for(int tick=0;tick<570;tick++)
                {
                    motor.StepNetworkInput(Vector2.up,0,90*direction,0,false,1f/30);
                    var rel=motor.transform.position-aisle;
                    if(!motor.IsSwimming && Mathf.Abs(rel.x)<8 && rel.y>=-.06f && rel.y<.45f)walked=true;
                    if(walked && motor.IsSwimming && direction*rel.x>18.2f){emerged=true;break;}
                }
                Check(walked && emerged,"controller crosses the dry gallery "+direction+" last "+(motor.transform.position-aisle));
            }
            Respire();
            VaultFrame("Kingfisher",aisle+new Vector3(-14.377f,1.584f,0),aisle+new Vector3(-4,1.76f,.18f),72);
            VaultFrame("Glass",aisle+new Vector3(-22.381f,3.654f,6.213f),aisle+new Vector3(-9,1.186f,0),54);
            VaultFrame("Fulmar",ropeway.Anchor(0)+new Vector3(-4,3.454f,-7.82f),ropeway.Anchor(0)+new Vector3(4,-1,0),56);
        }
        book.openings=Math.Max(1,before);
        var pages=book.Atlas;
        var wall=vault.sound.quay+FieldAtlas.Board;
        void Wall()
        {
            Aim(wall,wall+FieldAtlas.Facing*(Vector3.back*2.165f));
            vit.ApplyNetworkState(88,0);
            motor.SetNetworkState(false,true,0);
            Call(session,"ChartSound",vault);Physics.SyncTransforms();
        }
        void Sound(int act,int n=0,int curve=1,int stale=0)
        {
            Set(sailor,"NextDiveAction",0f);
            Call(session,"PortOrder",1,sailor,new CoopInput{slot=act,specimen=n,aquarium=curve,revision=pages.revision+stale});
            Call(session,"ChartSound",vault);Physics.SyncTransforms();
        }
        Sound(11,1);
        Check(!pages.Started,"no remote drafting");
        Wall();
        Check((int)Call(session,"QuayFocus",Get(sailor,"Diver"),vault.sound)==34,"inspect wall map");
        Sound(11,11);Sound(11,1,1,-1);Sound(11,1,4);
        Check(!pages.Started,"reject repeated port, stale and invalid course");
        Sound(11,1);
        Check(pages.Active,"plot Stillwater to Kestrel "+book.commissions+" "+book.recorder+" "+vault.seed);
        if(pages.Active)
        {
            Sound(12,0);
            Check(pages.readings==0,"reject remote depth");
            void MarkFlag()
            {
                var flag=pages.target+Vector3.up*.63f;
                Aim(flag,flag+Vector3.back*2.378f+Vector3.up*.296f);
                motor.SetNetworkState(true,false,0);
                vit.ApplyNetworkState(88,0);
                Call(session,"ChartSound",vault);
                int reading=pages.readings;
                Sound(12,reading+1);Sound(12,reading,1,-1);
                Check(pages.readings==reading,"wrong sounding and replay "+reading);
                if(reading==2)VaultFrame("Pennant",flag+new Vector3(.803f,.421f,-1.85f),flag,56);
                Sound(12,reading);
                Check(reading==10?pages.witnessed:pages.readings==reading+1,"depth mark "+reading);
            }
            for(int i=0;i<5 && pages.Active;i++)MarkFlag();
            Wall();Sound(13);Sound(14);
            Check(pages.readings==5 && pages.Layer(0)>=0 && !pages.seam && !pages.witnessed && pages.bound==0,"one sheet cannot be bound");
            Sound(11,02);Sound(11,10);
            Check(!pages.Active,"no disconnected sheet or mirror course");
            Sound(11,12,2);
            Check(pages.Active,"join the route at Kestrel");
            for(int i=0;i<5 && pages.Active;i++)MarkFlag();
            Wall();Sound(13);Sound(14);
            Check(pages.AtSeam && pages.bound==0 && pages.Layer(5)>=0,"seam and both sections");
            VaultFrame("Sheets",wall+FieldAtlas.Facing*new Vector3(.44f,.118f,-1.867f),wall,52);
            Call(session,"OpenChapter",3,0);Set(session,"listingGroup",6);Call(session,"FillLedger");
            for(int j=0;j<6;j++)yield return null;
            EndUI("Binding");
            Call(session,"SeeSheet",pages);
            for(int j=0;j<6;j++)yield return null;
            EndUI("Sheet");Call(session,"StopViewing");Call(session,"CloseLedger");
            if(pages.AtSeam)MarkFlag();
            Wall();Sound(14);Sound(14);
            Check(pages.bound==1 && !pages.Started && HarborLog.Bits(pages.archive)==2 && pages.reveals>0,"first bound atlas preserved");
            CheckBoundReader(pages);
            Sound(11,21,0);if(pages.Active)MarkFlag();
            Check(pages.Active && pages.readings==1 && pages.bound==1,"return with next volume underway");
        }
        var site=vault.sound;
        var pilot=book.Sketch;
        Check(site.teeth!=default,"western strait charted");
        if(site.teeth!=default)
        {
            void Observe(int pass,Vector3 pos)
            {
                Aim(site.Keyhole(pass),pos);
                motor.SetNetworkState(false,true,0);
                vit.ApplyNetworkState(88,0);
                Call(session,"ChartSound",vault);
                Physics.SyncTransforms();
            }
            void Sight(int op,int n,int angle=0,int diff=0)
            {
                Set(sailor,"NextDiveAction",0f);
                Call(session,"PortOrder",1,sailor,new CoopInput{slot=op,specimen=n,aquarium=angle,revision=pilot.revision+diff});
            }
            Sight(20,0);
            Observe(1,site.MarkEye(1));Sight(21,1);
            Check(pilot.found==0 && book.passagePin==11,"first crossing required");
            Observe(0,site.MarkEye(0));Sight(21,0,12);Sight(21,0,0,-1);
            Check(pilot.found==0,"tilted sketch and stale bearing");
            Set(sailor,"NextDiveAction",0f);
            Call(session,"SightPrompt",site,true);
            Call(session,"SightPrompt",site,true);Call(session,"SightPrompt",site,true);Call(session,"SightPrompt",site,true);
            Check(pilot.found==1 && pilot.heading==1,"through ring "+PilotSketch.Through(site,eye.position,eye.forward)+" eye "+(eye.position-site.quay));
            VaultFrame("Lookout",site.MarkEye(0),site.Keyhole(0),46);
            VaultFrame("Teeth",site.teeth-site.Sightline*38+Vector3.up*6,site.teeth+Vector3.up*2,52);
            var deck=Get(motor,"groundPlatform");
            void Transit(int index,int x,bool riding)
            {
                Vector3 point=site.Gap(index)+site.Sightline*x+Vector3.up*1.73f;
                Aim(point+site.Sightline,point);
                Set(motor,"groundPlatform",riding?captain.Boat.GetComponentInParent<Rigidbody>():null);
                motor.SetNetworkState(false,true,0);
                Call(session,"ChartSound",vault);
            }
            Transit(0,-2,false);Transit(0,2,false);
            Check(pilot.sailed==0,"swimming does not certify sailing");
            Transit(0,-2,true);Transit(0,2,true);
            Check(pilot.sailed==1 && pilot.heading==0,"first passage "+motor.Aboard);
            Set(motor,"groundPlatform",deck);
            Observe(1,site.MarkEye(1));Sight(21,1);
            Check(pilot.found==3,"second angle on return");
            Transit(1,-2,true);Transit(1,2,true);Set(motor,"groundPlatform",deck);
            Check(pilot.sailed==3 && !pilot.Cross(site,1,site.Gap(1)-site.Sightline*28,site.Gap(1)+site.Sightline,true),"second gap and no long jump");
            var remembered=site.quay+new Vector3(-10.382f,1.614f,-2.281f);
            Observe(0,remembered);Sight(22,0);Sight(23,0);
            Check(pilot.custom && !pilot.leftPier && pilot.views==0,"remembered perspective needs a return");
            Wall();Observe(0,site.MarkEye(0));Sight(23,0);
            Check(pilot.custom && pilot.leftPier && pilot.views==0,"triangulate saved lookout");
            Observe(0,remembered);Sight(23,0);
            Check(!pilot.custom && pilot.views==1,"recognise personal drawing");
            void FindCall(Vector3 target,bool dive)
            {
                var stand=target-site.Sightline*2.332f+Vector3.up*(dive?.14f:.724f);
                Aim(target,stand);
                motor.SetNetworkState(dive,!dive,0);
                vit.ApplyNetworkState(80,dive?1.51f:0);
                Call(session,"ChartSound",vault);Physics.SyncTransforms();
            }
            void CallAt(int option,int stage)
            {
                FindCall(pilot.Job(site,option,stage),option==2);
                Sight(25,option,stage);
                Call(session,"ChartSound",vault);
            }
            Sight(24,13);Sight(25,1,0);
            Check(!pilot.Helping && pilot.first==0,"a distant captain cannot take the fork");
            CallAt(1,0);
            Check(pilot.Escort && pilot.leg==1,"first convoy signal");
            CallAt(2,1);
            Check(pilot.Escort && pilot.leg==1,"fork choice held");
            CallAt(1,1);CallAt(1,2);
            Check(!pilot.Helping && pilot.safe==1 && !pilot.Available(2,DateTimeOffset.UtcNow.ToUnixTimeSeconds()),"ferry crossing complete");
            if(Get(session,"packet") is object vessel)
            {
                var boat=(Transform)Get(vessel,"packet");
                VaultFrame("Oystercatcher",boat.TransformPoint(new Vector3(5.16f,2.703f,4.256f)),boat.position+Vector3.up,43);
            }
            Wall();pilot.turn-=48;
            Check(pilot.returning==1 && pilot.Available(2,DateTimeOffset.UtcNow.ToUnixTimeSeconds()),"new route for the animal on return");
            CallAt(2,0);CallAt(2,1);CallAt(2,2);
            Check(pilot.safe==3 && !pilot.Helping && pilot.first==1,"second outcome preserves the first");
            {
                Vector3 FerryMark(int side,Vector3 offset)
                {
                    var p=PilotSketch.Wharf(site,side);
                    p.y=WaterHeightSampler.Sample(p).height+.264f;
                    return p+Quaternion.LookRotation(site.Sightline)*offset;
                }
                Sight(24,16);
                Check(book.passagePin==16,"track the new ferry");
                Wall();Sight(25,6);
                Check(pilot.ferryPhase==0,"remote bell rejected");
                FindCall(FerryMark(0,new Vector3(0,.319f,0)),false);
                Sight(25,6,0,-1);
                Check(pilot.ferryPhase==0,"stale bell rejected");
                Sight(25,6);
                Check(pilot.ferryPhase==1,"ring the quay bell in person");
                pilot.ferryStart-=13000;
                Call(session,"ChartSound",vault);
                Check(pilot.ferryPhase==2,"arrived for passenger");
                var landing=FerryMark(0,Vector3.zero);
                VaultFrame("FerryCall",landing+site.Beam*5.26f+Vector3.up*2.96f+site.Sightline*4.23f,landing-site.Beam*1.733f+Vector3.up*.68f,54);
                FindCall(FerryMark(0,new Vector3(0,1.09f,-.878f)),false);
                Sight(25,8,2);
                Check(pilot.ferryPhase==3&&pilot.ferryLoad<3,"passenger aboard");
                pilot.ferryStart-=8000;
                pilot.ferryTime-=8;
                Call(session,"ChartSound",vault);
                var centre=Vector3.Lerp(PilotSketch.Landing(site,0),PilotSketch.Landing(site,1),.5f);
                VaultFrame("FerryTransit",centre+site.Beam*5.31f+Vector3.up*2.8f+site.Sightline*5.35f,centre+Vector3.up*1.11f,49);
                pilot.ferryStart-=8500;
                Call(session,"ChartSound",vault);
                Check(pilot.ferryPhase==4&&pilot.ferryCount==0,"signature waits at the far landing");
                int stamp=pilot.ferryLoad%3;
                Sight(25,10+stamp,4);
                Check(pilot.ferryCount==0,"remote seal rejected");
                FindCall(FerryMark(1,new Vector3(-.322f,.329f,(stamp-1)*1.199f)),false);
                Sight(25,10+stamp,4);
                Check(pilot.Stamps==1&&pilot.ferryCount==1&&pilot.ferryPhase==2&&pilot.safe==3,"sign and unlock the return");
                Sight(24,16);
            }
            var reverse=new PilotSketch{world=site.seed,sailed=1};
            Check(reverse.Answer(site,2,0,111) && reverse.Answer(site,2,1,112) && reverse.Answer(site,2,2,113) &&
                !reverse.Answer(site,1,0,181) && reverse.first==2 && reverse.safe==2,"alternate first choice");
            reverse.returning=1;
            Check(reverse.Answer(site,1,0,181) && reverse.Revisit && reverse.Instruction.Contains("tow"),"alternate rescue job");
            var sea=OceanRenderer.Active;
            var began=sea.WeatherStart;
            float strength=sea.StormStrength;
            sea.StormStrength=1;
            void ClockAt(float seconds)
            {
                sea.WeatherStart=sea.WaveTime-(float)Get(sea,"calmSeconds")-seconds;
                Call(session,"ChartSound",vault);
            }
            ClockAt(132+sea.SquallDuration);ClockAt(-25);
            Sight(24,12);
            int serial=site.galeSerial;
            var title=site.StormName;
            var mooring=site.FrontPoint(1,-25,sea.SquallDuration,false);
            FindCall(mooring,false);
            Sight(25,3,serial-1);Sight(25,4,serial);
            Check(pilot.InStorm(site)==0,"different forecast and late data refused");
            Sight(25,3,serial);Sight(25,3,serial);
            Check(pilot.Secured(site) && pilot.fronts==1 && pilot.InStorm(site)==1,"secure the load once");
            ClockAt(sea.SquallDuration*.62f);
            var center=site.FrontPoint(2,sea.SquallTime,sea.SquallDuration,false);
            FindCall(center,false);
            Sight(25,4,serial);
            Check(pilot.InStorm(site)==3 && site.StormName==title && (center-mooring).magnitude>12,"same front and moving eye");
            ClockAt(9+sea.SquallDuration);
            FindCall(site.FrontPoint(3,sea.SquallTime,sea.SquallDuration,false),true);Sight(25,5,serial);
            Check(pilot.InStorm(site)==3,"secured cargo changes the wake");
            FindCall(site.FrontPoint(3,sea.SquallTime,sea.SquallDuration,true),true);Sight(25,5,serial);
            Check(pilot.InStorm(site)==7 && pilot.fronts==1,"named storm followed to shelter");
            ClockAt(78+sea.SquallDuration);
            Check((int)typeof(CoopSession).GetMethod("PhaseOfFront",flags|BindingFlags.Static).Invoke(null,null)==0,"storm watch ended");
            sea.StormStrength=strength;sea.WeatherStart=began;
            Sight(24,12);
        }
        var trip=book.Keepsakes;
        book.Pin(14);
        void Field(int n)
        {
            Set(sailor,"NextDiveAction",0f);
            Call(session,"PortOrder",1,sailor,new CoopInput{slot=26,specimen=n,revision=trip.revision,aquarium=trip.step});
            Call(session,"CheckTrips",vault);
        }
        void Approach()
        {
            var goal=trip.Aim(vault,captain.SeaLevel,Time.time);
            var direction=trip.Task<3?Vector3.Cross(trip.Tangent(Time.time),Vector3.up).normalized:Vector3.back;
            Aim(goal,goal+direction*(trip.Task<3?3.2f:1.97f));
            Call(session,"CheckTrips",vault);
        }
        Field(3);
        Check(trip.step==0,"cannot take bell from quay");
        Approach();Field(2);Field(3);
        Check(trip.Loaded && trip.Task==4,"pick up bell");
        card.spinning=true;Call(session,"CheckTrips",vault);card.spinning=false;
        Check(trip.step==0,"motor noise resets only the bell");
        Approach();Field(3);Approach();Field(4);
        Check(trip.step==2 && trip.Task==1,"quiet crossing");
        Approach();Field(1);
        Check(trip.step==3 && trip.Task==2,"broadside pass");
        // Simulated trip jumps from the storm area in one tick. Give the
        // normal budget of 2–3 terrain tiles per frame time to fill the view.
        for(int j=0;j<26;j++){Approach();yield return null;}
        Approach();
        var ink=Get(session,"juvenile");
        if(ink!=null)
        {
            var animal=(Transform)Get(ink,"root");
            var skins=animal.GetComponentsInChildren<SkinnedMeshRenderer>();
            Check(skins.Length==2 && skins.All(r=>r.bones.Length==8),"blacktip eight-bone motion");
            VaultFrame("Juvenile",animal.TransformPoint(new Vector3(1.756f,.492f,1.531f)),animal.position,49);
            VaultFrame("Fin",animal.TransformPoint(new Vector3(-.868f,.224f,1.322f)),animal.TransformPoint(Vector3.forward*.813f),45);
        }
        Set(sailor,"NextDiveAction",0f);
        Call(session,"TripPrompt",true);
        Field(2);
        Check(!trip.underway && trip.completed==16 && trip.visits==1 && Get(session,"proof")!=null,"one field exposure");
        var print=Get(session,"proof") as Texture2D;
        if(print)System.IO.File.WriteAllBytes("VaultMatchbook.png",print.EncodeToPNG());
        captain.EquipSuit(jacket);captain.SaveHarbor();
    }

    // Keep the lens and both vessel transforms fixed while the weather rolls in.
    IEnumerator QuayStudy()
    {
        var sky=FindAnyObjectByType<UnderwaterEnvironment>();
        var ocean=OceanRenderer.Active;
        ocean.SolarFrozen=true;
        sky.SetHour(ocean,18.9f);
        ocean.SetGale(false);
        b.book.decor|=12;
        for(int j=0;j<18;j++)
        {
            var specimen=Catch(j);
            specimen.exhibitId=771+j;
            specimen.Identify();
            b.book.tank.Add(new Exhibit(species[j%6].ItemId,specimen){aquarium=j/6+1,replica=j==7});
        }
        var original=b.book.tank.Select(e=>JsonUtility.ToJson(e.fish)).ToArray();
        bool Recovered(HarborLog h)=>h.Plan.tanks.Length==1 && h.capacity==18 && h.Count(1)==18 &&
            h.Available()==0 && h.Available(2)==0 && h.tank[7].replica &&
            h.tank.Select(e=>JsonUtility.ToJson(e.fish)).SequenceEqual(original);
        var packet=JsonUtility.ToJson(b);
        var reload=JsonUtility.FromJson<CoopSession.Berth>(packet).book;
        reload.Arrange();
        Check(Recovered(reload),"legacy fish keep IDs, data and replica in the rear lagoon");
        reload=JsonUtility.FromJson<HarborLog>(JsonUtility.ToJson(reload));
        reload.Arrange();
        Check(Recovered(reload),"second load stable without additional fish");
        Call(session,"ReadHarbor","!"+ExpeditionArchive.Pack(packet));
        var seats=(IDictionary)Get(session,"berths");
        Check(Recovered(((CoopSession.Berth)seats[b.id]).book),"guest decodes both old side banks");
        seats[b.id]=b;
        b.book.Arrange();
        Call(session,"BuildHome",b);
        var home=((IDictionary)Get(session,"homesArt"))[1];
        var island=(Transform)Get(home,"root");
        Vector3 At(float x,float y,float z)=>b.World(new Vector3(x,y,z));
        for(int j=0;j<8;j++)yield return null;
        // The host periodically resizes the pier to the active boat.
        void Fit()
        {
            b.pierWidth=12;
            b.pierDepth=5;
            Call(session,"FitWharf",home,b);
            Check(((Transform)Get(home,"wharf")).gameObject.activeInHierarchy,"test pier active");
        }
        Fit();
        var posts=island.GetComponentsInChildren<Transform>().Where(o=>o.name=="WharfLight(Clone)").ToArray();
        Check(posts.Length==4,"four work lights");
        PhotographTour(b);
        Check(!island.GetComponentsInChildren<Transform>(true).Any(o=>o.name=="Annex(Clone)"),"both side tanks retired");
        Physics.SyncTransforms();
        foreach(int side in new[]{-1,1})
            Check(!Physics.CheckCapsule(At(side*4.91f,.86f,.21f),At(side*4.91f,1.68f,.21f),.31f,
                BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore),"side walkway clear "+side);
        var display=(IList)Get(home,"fish");
        Check(display.Count==18,"all 18 fish rendered in one lagoon");
        var swim=typeof(CoopSession).GetMethod("SwimTank",BindingFlags.Static|BindingFlags.NonPublic);
        var glassBox=b.book.Plan.tanks[0];
        bool safe=true;
        for(int i=0;i<48;i++)
        {
            swim.Invoke(null,new object[]{home,i*.86f});
            foreach(var item in display)
            {
                var model=(Transform)Get(item,"Item1");
                var size=(float)Get(item,"Item3");
                var p=model.localPosition-glassBox.Centre;
                var extent=glassBox.Size*.5f-Vector3.one*size*.5f;
                safe&=Mathf.Abs(p.x)<=extent.x && Mathf.Abs(p.y)<=extent.y && Mathf.Abs(p.z)<=extent.z;
            }
        }
        Check(safe,"all legacy swimmers inside rear glass through 48 samples");
        foreach(var fitting in posts)
        {
            var lamp=fitting.Find("Lantern glow");
            Check(lamp && lamp.GetComponent<MeshFilter>().sharedMesh.vertexCount==4,"one burner "+fitting.name);
            var glass=fitting.GetComponentsInChildren<MeshRenderer>().SelectMany(x=>x.sharedMaterials).ToArray();
            Check(glass.Any(m=>m.name=="Saltglass"),"lamp materials "+fitting.name);
        }
        var post=posts.OrderBy(t=>(t.position-At(5.82f,0,-23.2f)).sqrMagnitude).First();
        var burner=post.position+Vector3.up*1.02f;
        var eye=At(4.6f,1.77f,-22.3f);
        var view=At(4.6f,.8f,-136);
        var across=(At(1,0,0)-At(0,0,0)).normalized;
        var vessels=new List<GameObject>();
        for(int i=0;i<2;i++)
        {
            string id=PassingFleet.Hulls[i];
            var hull=Instantiate(Resources.Load<GameObject>("Fleet/"+id).transform.Find(id+"_LOD0").gameObject);
            hull.transform.position=At(i==0?-16:28,.12f,i==0?-132:-174);
            hull.transform.rotation=Quaternion.LookRotation(across*(i==0?-1:1));
            hull.transform.localScale=Vector3.one*1.3f;
            var props=new MaterialPropertyBlock();
            props.SetFloat("_Power",1);
            props.SetColor("_Signal",new Color(1,.58f,.21f));
            props.SetColor("_Paint",new Color(.135f,.348f,.54f));
            props.SetColor("_Brightwork",new Color(.92f,.63f,.31f));
            hull.GetComponent<MeshRenderer>().SetPropertyBlock(props);
            vessels.Add(hull);
        }
        VaultFrame("PierClear",eye,view,36);
        VaultFrame("QuayBlue",burner+At(-.42f,.29f,1.14f)-At(0,0,0),burner,52);
        ocean.SetGale(true);
        for(int j=0;j<15;j++)yield return null;
        Fit();
        Check(OceanRenderer.Storm>.9f,"storm underway on the pier");
        VaultFrame("PierGale",eye,view,36);
        VaultFrame("QuayRain",burner+At(-.42f,.29f,1.14f)-At(0,0,0),burner,52);
        Check(RenderSettings.fogMode==FogMode.ExponentialSquared && Shader.GetGlobalVector("_BTS_WeatherAir").w>0,"storm in scene and custom materials");
        VaultFrame("BelowQuay",At(3,-3,-24),At(3,-3,-31),55);
        Check(Shader.GetGlobalVector("_BTS_WeatherAir").w==0,"surface fog clears under water");
        foreach(var vessel in vessels)Destroy(vessel);
        ocean.SetGale(false);
        sky.SetHour(ocean,11);
        for(int j=0;j<9;j++)yield return null;
        Fit();
        VaultFrame("QuayDay",burner+At(-.42f,.29f,1.14f)-At(0,0,0),burner,52);
        var baseRock=island.GetComponentsInChildren<MeshFilter>().Single(o=>o.name=="SkirtSolid");
        var beds=island.GetComponentsInChildren<MeshFilter>().Single(o=>o.name=="SkirtTrim");
        Check(baseRock.GetComponent<MeshCollider>().sharedMesh==baseRock.sharedMesh &&
            baseRock.sharedMesh.triangles.Length==1648*3,"original island collider");
        Check(beds.sharedMesh.vertexCount>0 && !beds.GetComponent<Collider>(),"basalt ledges outside collision");
        var piles=island.GetComponentsInChildren<PierFootings>();
        Check(piles.Length>=2 && piles.All(p=>p.Count>0 && p.GetComponent<MeshRenderer>().sharedMaterial &&
            !p.GetComponent<Collider>()),"landing and work pier seated");
        Check(baseRock.GetComponent<MeshRenderer>().sharedMaterial==Seafloor.BedMaterial &&
            beds.GetComponent<MeshRenderer>().sharedMaterial==Seafloor.BedMaterial,"island uses seabed strata");
        VaultFrame("ShoreWide",At(-7.2f,-5.21f,-25.3f),At(-2.1f,-4.9f,-16.74f),65);
        VaultFrame("ShoreRock",At(4.3f,-5.4f,-19.7f),At(1.4f,-5.28f,-12.3f),66);
        VaultFrame("SideAfter",At(.22f,1.815f,.812f),At(-3.91f,2.605f,.21f),71);
        VaultFrame("SideRight",At(-.22f,1.815f,.812f),At(3.91f,2.605f,.21f),71);
        // The sign faces the player's camera, not this secondary QA lens.
        var label=(RectTransform)Get(home,"collection");
        bool active=label && label.gameObject.activeSelf;
        if(label)label.gameObject.SetActive(false);
        VaultFrame("School",At(0,1.81f,.55f),At(0,2.15f,5.38f),72);
        if(label)label.gameObject.SetActive(active);
        VaultFrame("QuayWalk",At(2.14f,1.67f,-19.42f),At(5.41f,1,-22.71f),61);
        Check(Shader.GetGlobalVector("_BTS_WeatherAir").w==0,"clear air after surfacing");
        Call(session,"BuildBridge",home,b,b.seat+1);
        var bridge=(Transform)Get(home,"bridge");
        var linked=bridge.GetComponentInChildren<PierFootings>();
        Check(linked && linked.Count>10 && !linked.GetComponent<Collider>(),"bridge piles seated");
        var wreck=bridge.GetComponentsInChildren<Transform>().First(t=>t.name=="Breakwater(Clone)");
        var rockFeet=bridge.GetComponentsInChildren<Transform>().Where(t=>t.name=="Reef foot").ToArray();
        Check(rockFeet.Length==4 && wreck.Find("Reef foot") && rockFeet.All(t=>!t.GetComponent<Collider>() &&
            t.TransformPoint(0,-1,0).y<Seafloor.Height(t.position)),"skerries and keel reach seabed");
        VaultFrame("KeelStone",wreck.TransformPoint(-4,-3.46f,-8.52f),wreck.TransformPoint(0,-1.77f,0),59);
        VaultFrame("BridgeLook",bridge.TransformPoint(24,1.79f,0),wreck.position+Vector3.up*1.23f,63);
        var islet=bridge.GetComponentsInChildren<Transform>().First(t=>t.name=="TideKey(Clone)");
        VaultFrame("LampKey",islet.TransformPoint(-4,-4.44f,-10.78f),islet.TransformPoint(0,-3.14f,0),61);
        var channel=bridge.TransformPoint(32,-4.7f,-7.2f);
        VaultFrame("Piling",channel,bridge.TransformPoint(39,-4.2f,0),59);
        foreach(int tier in new[]{2,3,4})
        {
            b.book.house=tier;
            Call(session,"BuildHome",b);
            home=((IDictionary)Get(session,"homesArt"))[1];
            var larger=(Transform)Get(home,"root");
            Check(larger!=island && larger.GetComponentsInChildren<PierFootings>().Any(o=>o.transform.parent==larger &&
                o.Count>0 && o.GetComponent<MeshFilter>().sharedMesh.bounds.size.y>0),"supported residence "+tier);
        }
    }

    IEnumerator RegattaGale(OceanRenderer ocean)
    {
        ocean.SetGale(true);
        for(int j=0;j<18;j++)yield return null;
        Check(OceanRenderer.Storm>.9f,"gale on the lantern course");
        var hits=new Collider[16];
        Transform prior=null;
        for(int tier=1;tier<=4;tier++)
        {
            b.book.house=tier;
            for(int j=0;j<5;j++){Call(session,"HarborArt");yield return null;}
            var home=((IDictionary)Get(session,"homesArt"))[b.id];
            var pier=(Transform)Get(home,"root");
            var race=Get(home,"lanterns");
            var lamps=(Transform[])Get(race,"floats");
            Check(b.book.Plan.tier==tier && (tier==1 || !prior) && lamps.All(t=>t.IsChildOf(pier)) &&
                pier.GetComponentsInChildren<Transform>(true).Count(t=>t.name=="Lantern regatta")==1,
                "one lantern course after fitting residence "+tier);
            Physics.SyncTransforms();
            string blocked=null;
            float error=0,tilt=1;
            float start=ocean.WaveTime;
            for(int key=0;key<27;key++)
            for(int tick=4;tick<=24;tick++)
            {
                float phase=tick/24f;
                float time=start+phase*(13+key/9);
                Call(race,"Show",key,time,phase);
                foreach(var lamp in lamps)
                {
                    var sample=OceanWaveMath.Sample(ocean.Settings,lamp.position,time);
                    error=Mathf.Max(error,Mathf.Abs(lamp.position.y+.048f-sample.height));
                    tilt=Mathf.Min(tilt,Vector3.Dot(lamp.up,sample.normal));
                    int found=Physics.OverlapSphereNonAlloc(lamp.position+lamp.up*.15f,.29f,hits,
                        Physics.AllLayers,QueryTriggerInteraction.Ignore);
                    for(int i=0;i<found && blocked==null;i++)
                        if(hits[i].transform.IsChildOf(pier))
                            blocked=hits[i].name+" in pattern "+key+" at "+tick;
                }
            }
            if(blocked!=null)Debug.Log("REGATTA obstruction "+tier+" "+blocked);
            Check(blocked==null,"gale leaves the swim lane clear at residence "+tier);
            Check(tilt>.999f && error<.003f,"all 27 designs ride the storm at residence "+tier);
            Call(race,"Show",22,ocean.WaveTime,.9f);
            VaultFrame("GaleLodge"+tier,pier.TransformPoint(4.08f,1.72f,-11.09f),
                lamps[1].position+pier.forward*1.3f,61);
            prior=pier;
        }
    }

    IEnumerator VaultRun()
    {
        if(DiveDisplay.SaveSlot>=-999999 || Application.companyName!="UnchartedIsolatedQA")
            throw new InvalidOperationException("Run only in an isolated copy with a valid negative test slot.");
        if(Environment.GetCommandLineArgs().Contains("-lanternStudy"))
        {
            Move(new Vector3(3.76f,.19f,-10.92f));
            book.Loft.regatta=19;
            for(int n=0;n<6;n++){Call(session,"HarborArt");yield return null;}
            var entry=((IDictionary)Get(session,"homesArt"))[1];
            CheckRegatta(entry,book.Loft);
            var course=Get(entry,"lanterns");
            var pier=(Transform)Get(entry,"root");
            var regattaSea=OceanRenderer.Active;
            regattaSea.SolarFrozen=true;
            FindAnyObjectByType<UnderwaterEnvironment>().SetHour(regattaSea,20.2f);
            for(int n=0;n<6;n++)yield return null;
            for(int fin=0;fin<3;fin++)
            {
                Call(course,"Show",21+fin,regattaSea.WaveTime,.9f);
                var lamps=(Transform[])Get(course,"floats");
                var centre=lamps[1].position+pier.forward*1.46f;
                var area=Shader.GetGlobalVector("_BTS_Regatta");
                Check(area.w==1 && area.z==fin+1 && Shader.GetGlobalVectorArray("_BTS_RegattaLight")[1].w>.99f,
                    "lantern picture at the turn "+fin);
                VaultFrame("LanternTurn"+fin,pier.TransformPoint(5.01f,3.53f,-10.88f),centre,39);
                VaultFrame("LanternPier"+fin,pier.TransformPoint(2.16f,1.66f,-16.04f),centre,53);
            }
            var gale=RegattaGale(regattaSea);
            while(gale.MoveNext())yield return gale.Current;
            yield break;
        }
        if(Environment.GetCommandLineArgs().Contains("-nightStudy"))
        {
            var study=NightStudy();
            while(study.MoveNext())yield return study.Current;
            yield break;
        }
        if(Environment.GetCommandLineArgs().Contains("-cleanupStudy"))
        {
            var study=CleanupStudy();
            while(study.MoveNext())yield return study.Current;
            yield break;
        }
        if(Environment.GetCommandLineArgs().Contains("-whirlpoolStudy"))
        {
            var study=WhirlpoolStudy();
            while(study.MoveNext())yield return study.Current;
            yield break;
        }
        if(Environment.GetCommandLineArgs().Contains("-coralStudy"))
        {
            var study=CoralStudy();
            while(study.MoveNext())yield return study.Current;
            yield break;
        }
        if(Environment.GetCommandLineArgs().Contains("-seasonsStudy"))
        {
            var study=SeasonsStudy();
            while(study.MoveNext())yield return study.Current;
            yield break;
        }
        if(Environment.GetCommandLineArgs().Contains("-salvageStudy"))
        {
            var salvage=SalvageStudy(); while(salvage.MoveNext())yield return salvage.Current;
            yield break;
        }
        if(Environment.GetCommandLineArgs().Contains("-exhibitStudy"))
        {
            var exhibit=ExhibitStudy();
            while(exhibit.MoveNext())yield return exhibit.Current;
            yield break;
        }
        if(Environment.GetCommandLineArgs().Contains("-screeningStudy"))
        {
            var screening=ScreeningStudy();
            while(screening.MoveNext())yield return screening.Current;
            yield break;
        }
        if(Environment.GetCommandLineArgs().Contains("-kitchenStudy"))
        {
            var twoCooks=KitchenStudy();
            while(twoCooks.MoveNext())yield return twoCooks.Current;
            yield break;
        }
        if(Environment.GetCommandLineArgs().Contains("-porchStudy"))
        {
            var porch=PorchStudy();
            while(porch.MoveNext())yield return porch.Current;
            yield break;
        }
        if(Environment.GetCommandLineArgs().Contains("-quayStudy"))
        {
            var quay=QuayStudy();
            while(quay.MoveNext())yield return quay.Current;
            yield break;
        }
        if(Environment.GetCommandLineArgs().Contains("-terrainStudy"))
        {
            CheckCutBanks();
            yield break;
        }
        if(Environment.GetCommandLineArgs().Contains("-harborStudy"))
        {
            var harbor=HarborStudy();
            while(harbor.MoveNext())yield return harbor.Current;
            yield break;
        }
        if(Environment.GetCommandLineArgs().Contains("-journeyStudy"))
        {
            VerifyCanopyCampaigns();
            VerifySoundingCampaigns();
            VerifyPelagicCampaigns();
            var journey=LanternWatchMenu.Create(session.gameObject.scene,"LanternWatch",185,false,out var stagePanel);
            BeginUI(stagePanel);
            UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.VisualElement>(stagePanel,"column").style.display=
                UnityEngine.UIElements.DisplayStyle.None;
            yield return SoundingFrames(stagePanel,journey.transform);
            yield return PelagicFrames(stagePanel,journey.transform);
            yield return CanopyFrames(stagePanel,journey.transform);
            doc.panelSettings.targetTexture=null;
            Destroy(ui);Destroy(journey.gameObject);
            doc=null;ui=null;
            yield break;
        }
        if(Environment.GetCommandLineArgs().Contains("-reachStudy"))
        {
            VerifyReachCrew();
            yield break;
        }
        if(Environment.GetCommandLineArgs().Contains("-regionStudy"))
        {
            VerifySaltglassMaterials();
            var title=LanternWatchMenu.Create(session.gameObject.scene,"LanternWatch",185,false,out var regionPanel);
            BeginUI(regionPanel);
            UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.VisualElement>(regionPanel,"column").style.display=
                UnityEngine.UIElements.DisplayStyle.None;
            yield return RegionChartFrame(regionPanel,title.transform);
            doc.panelSettings.targetTexture=null;
            Destroy(ui);Destroy(title.gameObject);
            doc=null;ui=null;
            yield return null;
            if(!Environment.GetCommandLineArgs().Contains("-inlayStudy"))yield break;
        }
        if(Environment.GetCommandLineArgs().Contains("-inlayStudy"))
        {
            var proof=PaintStudy();
            while(proof.MoveNext())yield return proof.Current;
            yield break;
        }
        var sea=OceanRenderer.Active;
        var vit=motor.GetComponent<PlayerVitals>();
        var school=(FishSchool)Get(session,"school");
        IEnumerator InspectPhoto(bool restart)
        {
            var hud=p.GetComponent<FishingHUD>();
            hud.Show(false);
            Set(hud,"showingClues",true);
            Set(hud,"showingMap",false);
            Call(hud,"Refresh");
            var picture=(UnityEngine.UIElements.Image)Get(hud,"exposure");
            int row=0;
            foreach(var plate in new[]{(5,"Gannet08"),(6,"Petrel12"),(2,"Morrow17")})
            {
                Check((int)Call(hud,"PlateAt",row++)==plate.Item1,"chronological frame "+plate.Item2);
                Call(hud,"InspectPlate",plate.Item1);
                Check(hud.Open && picture.image && picture.image.width>=1024 && picture.image.name==plate.Item2 &&
                    picture.style.display.value!=UnityEngine.UIElements.DisplayStyle.None,
                    "journal photograph "+plate.Item2+(restart?" on restart":""));
                Call(hud,"InspectPlate",-1);
            }
            Check((int)Call(hud,"PlateAt",999)==-1 && (int)Get(hud,"darkroom")==-1,"return from archived images");
            var panel=(UnityEngine.UIElements.VisualElement)Get(hud,"view");
            BeginUI(FindObjectsByType<UnityEngine.UIElements.UIDocument>().First(x=>x.rootVisualElement==panel ||
                x.rootVisualElement.Contains(panel)).rootVisualElement);
            for(int frameIdx=0;frameIdx<8;frameIdx++)yield return null;
            EndUI(restart?"RollRestored":"Roll");
            foreach(var id in new[]{5,6,2})
            {
                Call(hud,"InspectPlate",id);
                for(int frameIdx=0;frameIdx<5;frameIdx++)yield return null;
                EndUI((id==5?"GannetFilm":id==6?"PetrelFilm":"Morrow")+(restart?"Restored":""));
            }
            hud.Close();
        }
        if(Environment.GetCommandLineArgs().Contains("-restoreVault"))
        {
            var receipt=System.IO.File.ReadAllLines("Library/Vault.receipt");
            Check(receipt[1]==sea.FloorSeed.ToString(),"same world restored");
            Check(book.petrel!=null && book.petrel.open && book.petrel.Read()==receipt[2],"same hatch and dial positions after restart");
            Check(book.Charted(book.petrel) && book.returnPlan && book.returnComputer,"map, blueprint and installation after restart");
            Check(book.petrel!=null && (Get(session,"wreckArt")!=null || (motor.transform.position-book.petrel.origin).sqrMagnitude>6400),"restored streaming gate");
            Check(book.Cabinet.installed==7 && book.Cabinet.pattern==1 && book.Cabinet.Available(1)==0,"mount and glass after restart");
            Check(book.longCoil && book.haul.Count==1 && book.petrel.survey.depleted==7,"salvage and range after restart");
            Check(p.Expedition.scooter && book.battery==90 && bag.Slots.Count(x=>!x.IsEmpty && x.Item.IsScooter)==1,"scooter, charge and permanent slot after restart");
            Check(book.Kitchen.Cold.Count==1 && book.Kitchen.pan==2 && book.Kitchen.deliveries==1,"chilled catch, pan and fulfilled ticket after restart");
            Check(book.museum==2 && book.showFish==species[0].ItemId && book.tank.Count==4,"museum position and replica restored without extra fish");
            Check(book.jacket && !book.cartridge && !b.lifting,"spent cartridge stays spent after restart");
            Check(!book.petrel.survey.heater || book.springVisit>0,"spring visit receipt after restart");
            Check(book.stationStage==2,"windwatch rebuilt on restart");
            Check(book.recoveredFilm==3,"both earlier negatives persisted");
            Check(book.morrowRecords==7 && book.petrel.morrow is {revision:>0,seat:1},"Morrow seat and clues after restart");
            Check((book.watches&160)==160 && b.watch==null,"mason and louse records without temporary locks");
            Check((book.tideStamps&52)==52,"almanac restored");
            Check(book.reefRead && book.petrel.reef is {revision:>0,landed:7,fractured:true} && book.petrel.reef.Stage(1)==3,"restored arch, reef and field note");
            Check(p.Optic==-1 && p.OwnsOptic(-1) && !b.locker,"optic persists and doors close on restart");
            Check(book.pet==2 && book.hermit=="Pip" && book.fiddler=="Kip" && b.greetUntil==0,"both pet names persist and no stale greeting");
            Check(book.Cabinet.wrack==1 && !book.Cabinet.Stranded(0,2) && book.Cabinet.Stranded(2,2),"shore collection persists across restart");
            Check(book.poolStage==2 && book.Outside==3 && book.tank.Exists(e=>e.fish.specimenId==receipt[3] && e.outdoors && e.fish.gale && e.fish.stormTint==3),"pool, unique identity and storm after restart");
            Check(book.petrel.gannet is {stage:3} && book.haul.Count==1 && book.haul[0].grade==100,"mine completion and load after restart");
            Check(book.SprintTime(17,0)>0 && book.SprintTime(17)>book.SprintTime(17,0),"reopen deep sprint splits");
            Check(book.swimBest>0 && book.spratBest==1 && book.bellBest>0 && b.swimId==0,"pier bests without live round after restart");
            var framed=FieldAlbum.Read(FieldAlbum.Framed);
            Check(framed && framed.width==768 && framed.height==432 && FieldAlbum.Framed==0 && !b.portrait,"local photo and default privacy after restart");
            if(framed)Destroy(framed);
            Check(book.petrel.sound is {revision:>0} && book.wick==4 && book.commissions==1,"Stillwater job and chart after restart");
            Check(book.petrel.sound.derrick!=default && book.recorder==3,"Kestrel restored");
            Check(book.petrel.sound.lifted && book.railPass==4,"railway lifted and receipt saved");
            Check(book.petrel.sound.strip!=default && book.mail==4,"Halcyon delivery restored");
            Check(book.petrel.sound.oriel!=default && book.petrel.sound.scripts==7 && book.litany==3 && book.rubbings==7,"Oriel personal record and crew rubbings");
            Check(book.petrel.sound.throat!=default && book.sounding==127,"sun glass and ledges on reload");
            Check(book.Service.paid && book.Service.path==1 && book.petrel.sound.board==12 &&
                book.Service.Pending(2)<0,"specialty, crew service and wages on reload");
            Check(book.Cove(0) is {opened:true,kind:1,holes:2,flood:7,roll:88} stored && stored.day>0 && stored.dusk>0 &&
                stored.Lit,"saved scuttle, settings and gate");
            Check(book.Course.clears==1 && book.Course.proofs==1 && BottleRoute.Fits(book.Cove(0),book.Course.favorite) &&
                book.Cove(0).course>0 && !book.Course.active,"proof, published recipe and favorite restored");
            Check(book.Cove(0) is {cup:3,reports:2,place:29,observed:0},"moved cup, name and watch count preserved");
            Check(book.Atlas is {bound:1,readings:1,Active:true,cover:>0} atlas && atlas.depths[0]>0 && atlas.target!=default &&
                HarborLog.Bits(atlas.archive)==2,"bound and unfinished volumes retained");
            Check(book.Sketch is {sailed:3,found:3,views:1} && book.petrel.sound.teeth!=default,"two passages and custom sketch on restart");
            Check(book.Sketch is {weather:7,fronts:1,first:1,safe:3},"ferry, skate and storm report retained");
            Check(book.Keepsakes is {completed:16,visits:1,underway:false,recipe:4},"matchbook order and record on restart");
            Check(book.Cove(0).savedLayout>0 && book.Cove(0).Workshop is {shape:3,pattern:1,shade:1,clutch:3,sluices:59,wires:118} savedWorks &&
                savedWorks.Growth(DateTimeOffset.UtcNow.ToUnixTimeSeconds())==1,"workshop rig, plan and reef on restart");
            Check(book.petrel.sound.gorge is {open:true,links:3,loads:1,mouldings:0,specimens:1,arrived:3,safe:2},"gorge crossings and glass on reload");
            Check(book.Yard.At(0).visits==1 && book.Yard.At(1).visits==1 && book.Yard.At(0).stored==9 && book.Yard.At(1).stored==16,"distinct pontoons on reload");
            Check(!book.Passenger.Riding && book.Passenger.inspected==book.Passenger.reunited &&
                HarborLog.Bits(book.Passenger.reunited)==1,"ribbon and host on reload");
            Check(book.Nacre.seals==7 && book.Nacre.layout==4 && NacreLog.ValidCloth(p,book.Nacre.cloth),"seals, shelter and pattern survive removal and restart");
            Check(book.Cove(0).run is {flashes:3,choice:2,notes:1,offspring:3,best:18},"migration, genealogy and intervention on restart");
            Check(book.Cove(0).sepia is {prints:2,papers:1,correct:3,sightings:1,open:false},"disguise photo and reef paper on reload");
            Check(book.Crane is {trials:1,docked:0},"practice remains separate from live docking");
            Check(book.Theatre.Charted && book.Theatre.planTrips==1 && book.Theatre.planBest==book.Theatre.planLast &&
                book.Theatre.plans==20,"route and fuel comparison retained on restart");
            Check(book.Pilot is {visits:5,logbook:1,second:2,third:4} && book.Pilot.trace?.Length>0,"pilot records retained on restart");
            Check(book.Rails.cards!=null && book.Rails.cards.Any(x=>x.layout==0 && DeckFit.Valid(x.favorite)),"stowed layout and favorite after restart");
            Check(book.Rails.Survey is {known:7,fixes:1,sent:1,testing:false},"capsule and fix after restart");
            var rights=new TidalShelf(new DockFixture());
            Check(rights.Restore(6,out _) is {parkA:1,parkB:2,parkC:3,parkCrew:false,printA:>0},"park library and print after cold restart");
            Check(rights.Restore(5,out _) is {done:true,stations:7,station:3,signals:15},"keeper history after cold restart");
            Check(rights.Restore(4,out _) is {round:1,leg:0,Records:>=3},"casebook survives cold restart");
            Check(rights.Restore(2,out _) is {leg:1,phase:0,outpost:3,strata:>0},"camp lamp and core after restart");
            Check(rights.Restore(8,out _) is {HasReel:true,frames:6} reel && reel.Shot(2)>=0 && reel.Shot(5)>=0,"authored shot list and film after restart");
            Check(rights.Restore(3,out _) is {phase:1,model:8,futures:511,latest:9} && rights.Plan(3,1,out var design) && design==8,"test owner library after cold process");
            Check(book.offing is {wins:1,escape:2},"side voyage after restart");
            Check(book.stageBook is {repairs:>0},"crew table best after restart");
            Check(book.loft is {wharf:14,visit:22,regatta:19,cam:3,archive:17},"loft work and archive after restart");
            Check(book.Cove(0).chapel is {cycle:1,history:511,notes:4,page:0},"closed investigation after restart");
            Check(book.Cove(0).chapel is {landing:>0,landingLog:7,chamberLog:3},"nursery and both keeper records after restart");
            Check(HarborLog.Bits(book.Cove(0).chapel.registers)==1,"letter survives case change and restart");
            Check(book.Cove(0).giants is {spots:7,visits:3,feeding:true,mats:3,watch:0},"whale history and turtle mats after restart");
            Check(book.Cove(0).puzzle is {placed:7,solves:1,demonstrations:1},"puzzle memory moved with den");
            Check(book.Tackle.Landed(1)==1,"wake record after restart");
            Check(book.Tackle is {rig:9,success:1,fastest:>0} && book.Tackle.track.Length==book.Tackle.fastest,"stored rigs, cast and trace on restart");
            Check(book.Office.Equipped,"Starling ownership on reload");
            var unsealedPart=book.haul[0];
            var circuit=book.Office;
            Check(circuit.licensed && circuit.fullReturns==1 && circuit.returns==2 &&
                circuit.Match(unsealedPart) && circuit.stops==1 && circuit.insured,"reconnect to one covered expedition");
            int finalSignature=circuit.revision;
            long amount=p.Balance;
            p.ReviewCharter(book.petrel.sound,circuit.deadline-1,false,7,31,finalSignature);
            p.ReviewCharter(book.petrel.sound,circuit.deadline,false,7,31,finalSignature);
            Check(!circuit.Underway && book.haul.Single()==unsealedPart && p.Balance==amount+390,"cold return without repeat");
            yield return InspectPhoto(true);
            yield break;
        }
        var empty=JsonUtility.FromJson<HarborLog>("{}");
        Check(!empty.returnComputer && !empty.returnPlan && !empty.petrelChart,"old save defaults");
        var tunnel=new FulmarLine{open=true,at=Vector3.right*44};
        var sharedAir=new TideVault{sound=new FarSound{gorge=tunnel}};
        Check(sharedAir.Air(tunnel.Aisle)==1 && sharedAir.Bell(tunnel.Aisle)==0,"gorge offers air without disclosing the Petrel");
        tunnel.open=false;
        Check(sharedAir.Air(tunnel.Aisle)==0,"no air in a sealed tunnel");
        for(int k=0;k<125;k++)
        {
            var sample=new TideVault{combination=k,revision=1};
            for(int i=0;i<3;i++)
            {
                for(int n=0;n<5 && sample.Digit(i)!=sample.Digit(i,true);n++)
                    if(!sample.Turn(i,sample.revision))throw new Exception("dial");
            }
            int r=sample.revision;
            if(!sample.Turn(3,r) || sample.Turn(3,r) || sample.Turn(2,r+1))throw new Exception("double open "+k);
        }
        Check(true,"125 combinations including stale and duplicate requests");
        Act(41);
        Check(!book.returnComputer,"no craft from an unknown plan");
        Call(session,"LeavePier",Call(session,"CrewFor",0));
        Call(session,"SetSail",peer);
        Call(session,"ShowPlots",false);
        for(int i=0;i<6;i++)yield return null;
        Call(session,"SurveyPetrel",sea);
        Call(session,"UpdateTideVault");
        var v=book.petrel;
        for(int tick=0;tick<10 && v!=null && v.sound==null;tick++)yield return null;
        Check(v?.sound is {revision:>0},"near sets and far chart prepared within ten updates");
        Debug.Log("SITE seed "+sea.FloorSeed+" ship "+p.Boat.transform.position+" limit "+p.DepthLimit+" origin "+v?.origin);
        Check(v!=null && v.revision>0,"starter site in a normal voyage");
        if(v==null || v.revision<=0)yield break;
        Vector3 o=v.origin;
        Check(p.SeaLevel-o.y<p.DepthLimit,"within starter depth");
        Check(!MidnightShoal.Window(.52f) && MidnightShoal.Window(.99f) && MidnightShoal.Window(1.01f),"night window straddles midnight");
        float priorSolar=sea.SolarOffset;
        sea.SolarOffset+=(1-MidnightShoal.Day(sea))*sea.solarPeriod;
        Set(session,"nextPass",0f);
        Call(session,"SimulateMigration");
        var run=(Migration)Get(session,"migration");
        Check(run.id==MidnightShoal.Id,"night pass starts");
        if(run.id==MidnightShoal.Id)
        {
            Check(((IList)Get(school,"escorts")).Count==3,"three real catch slots");
            var frame=new WorldState{boatRotation=Quaternion.identity,migration=run,dive=new CoopSession.DiveState{pearls=Array.Empty<Vector3>()},
                divers=new[]{new DiverPose{id=1,health=100,oxygen=85}},fish=Array.Empty<FishSchool.FishPose>(),drops=Array.Empty<FishSchool.DropPose>()};
            byte[] bytes=SteamWorld.Encode(frame);
            var copy=SteamWorld.Decode(bytes,bytes.Length).migration;
            Check(copy.id==run.id && copy.bearing==run.bearing && copy.center==run.center && copy.start==run.start,"binary migration packet");
            var crest=MidnightShoal.Water(run,.48f);
            Check(crest.y>MidnightShoal.Water(run,0).y+1 && crest.y>MidnightShoal.Water(run,1).y,"ascent and descent");
            Check((MidnightShoal.Water(run,1)-o-TideVault.Entry).sqrMagnitude<10,"follows route to arch");
            run.start=Time.time-42;
            Set(session,"migration",run);
            Call(session,"DisplayMigration");
            var glow=Shader.GetGlobalVector("_BTS_LanternWake");
            Check(glow.w>.3f && MidnightShoal.LightAt(crest,1)==0 && MidnightShoal.LightAt(crest,0)==0,"surface glints only during ascent");
            VaultFrame("Lights",crest+new Vector3(-3.25f,.96f,-6.91f),crest,64);
            run.start=Time.time-85;
            Set(session,"migration",run);
            Call(session,"SimulateMigration");
            Set(session,"nextPass",0f);
            Call(session,"SimulateMigration");
            Check(string.IsNullOrEmpty(((Migration)Get(session,"migration")).id),"no second spawn on same night");
            Call(session,"DisplayMigration");
            Check(Shader.GetGlobalVector("_BTS_LanternWake")==Vector4.zero &&
                Shader.GetGlobalVector("_BTS_LanternTail")==Vector4.zero,"water clears after the migration");
        }
        sea.SolarOffset=priorSolar;
        WatchTrials(o);
        PassageTrials(sea,o+new Vector3(20,0,24));
        Check(v.Read(true)==TideVault.Survey(sea,p.Boat.transform.position).Read(true),"stable clue");
        var art=Get(session,"wreckArt");
        var root=(Transform)Get(art,"root");
        for(int wait=0;wait<10 && !root.gameObject.activeInHierarchy;wait++)yield return null;
        Check(root.gameObject.activeInHierarchy && Get(Get(art,"work"),"building")==null,
            "complete wreck before presentation, including the cooked grotto");
        var models=root.GetComponentsInChildren<MeshFilter>();
        foreach(var mesh in models.Where(x=>!x.name.Contains("Stud") && !x.name.Contains("Dial")))
            Debug.Log("MODEL "+mesh.name+" "+(mesh.GetComponent<MeshRenderer>().bounds.center-o)+" size "+mesh.GetComponent<MeshRenderer>().bounds.size);
        Check(models.Length>=20 && models.All(x=>x.sharedMesh!=null && x.sharedMesh.vertexCount>0),"physical mesh set");
        Check(root.GetComponentsInChildren<MeshCollider>().Length>=3,"solid hull and undercut");
        Check(root.GetComponentsInChildren<MeshRenderer>().All(x=>x.sharedMaterial && x.sharedMaterial.shader.isSupported),"render materials");
        var finishes=Resources.Load<Material>("Haven/Saltglass");
        var normal=finishes.GetTexture("_PetrelRelief");
        var orm=finishes.GetTexture("_PetrelSurface");
        Check(normal && normal.width==512 && normal.wrapMode==TextureWrapMode.Repeat &&
            (AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(normal)) as TextureImporter).textureType==TextureImporterType.NormalMap,"linear hardware normal tiled");
        Check(orm && !orm.isDataSRGB && orm.mipmapCount>1 && orm.wrapMode==TextureWrapMode.Repeat,"surface pack stays linear with mipmaps");
        Physics.SyncTransforms();
        Check(!Physics.SphereCast(o+TideVault.Entry,.41f,Vector3.forward,out var rock,4.2f,BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore),
            "entry swim line "+rock.collider?.name);
        var center=o+TideVault.Center;
        Check(!Physics.SphereCast(center+1.6f*Vector3.up,.37f,Vector3.up,out rock,1.98f,BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore),
            "air access "+rock.collider?.name);
        Check(!Physics.SphereCast(center+1.6f*Vector3.up,.41f,Vector3.back,out rock,4.6f,BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore),
            "return swim line "+rock.collider?.name);
        void Dive(BoatTestPlayer body,Vector3 pos,Vector3 target)
        {
            var cc=body.GetComponent<CharacterController>();
            if(cc)cc.enabled=false;
            body.transform.position+=o+pos-body.View.position;
            if(cc)cc.enabled=true;
            body.SetNetworkState(true,false,0);
            body.View.LookAt(o+target);
            body.GetComponent<PlayerVitals>().ApplyNetworkState(31,p.SeaLevel-body.View.position.y);
            Physics.SyncTransforms();
        }
        void TryLens(int reel,Vector3 point,Vector3 station)
        {
            Vector3 from=motor.View.position-o,aim=from+motor.View.forward;
            int before=book.recoveredFilm;
            var unit=Get(Get(session,reel==1?"cut":"wreckArt"),"camera");
            var model=(Transform)Get(unit,"body");
            Check(model.gameObject.activeInHierarchy && (model.position-o-point).sqrMagnitude<.00001f,"lens matches the reach test "+reel);
            void Claim(int bit,int seed)
            {
                Set(peer,"NextDiveAction",0f);
                Call(session,"RecoverFilm",1,peer,new CoopInput{slot=bit,revision=seed});
            }
            var delta=(station-point).normalized;
            Dive(motor,point+delta*3.07f,point);
            Claim(reel,v.seed);
            Dive(motor,station,station+delta);
            Claim(reel,v.seed);
            Check(before==book.recoveredFilm,"film rejects distance and wrong direction "+reel);
            Dive(motor,station,point);
            var screen=new GameObject("Temporary shutter").AddComponent<BoxCollider>();
            screen.transform.position=o+Vector3.Lerp(station,point,.5f);
            screen.size=Vector3.one*.24f;
            Physics.SyncTransforms();
            Claim(reel,v.seed);
            Check(before==book.recoveredFilm,"film cannot pass through rock "+reel);
            screen.enabled=false;Destroy(screen.gameObject);Physics.SyncTransforms();
            Claim(0,v.seed);Claim(3,v.seed);Claim(3-reel,v.seed);Claim(reel,v.seed+1);
            Check(before==book.recoveredFilm,"bad packet cannot take film "+reel);
            Check(((string)Call(session,"FilmPrompt",false))?.Contains("camera")==true,"visible camera prompt "+reel);
            Claim(reel,v.seed);
            Check(book.recoveredFilm==(before|reel) && before!=book.recoveredFilm,"recovered just this frame "+reel);
            Check(Call(session,"FilmPrompt",false)==null,"no duplicate prompt "+reel);
            Claim(reel,v.seed);
            Check((float)Get(peer,"NextDiveAction")==0,"replayed camera request rejected "+reel);
            Call(unit,"Refresh",motor.View,true,1f);
            Check(model.gameObject.activeSelf && (float)Get(unit,"lift")>=0,"camera starts the lift "+reel);
            Call(unit,"Refresh",motor.View,true,1.28f);
            Check(model.gameObject.activeSelf && (model.position-o-point).sqrMagnitude>.015f,"camera in hand "+reel);
            Call(unit,"Refresh",motor.View,true,1.7f);
            Check(!model.gameObject.activeSelf && model.position==o+point,"recovered body stowed "+reel);
            Dive(motor,from,aim);
        }
        Vector3 air=TideVault.Center+Vector3.up*3.36f;
        Vector3 dryFace=new(0,3.34f,-.57f);
        Vector3 view=new(0,1.46f,-1.86f);
        // Move the actual capsule all the way through the arch from both sides.
        var diverController=motor.GetComponent<CharacterController>();
        var priorIce=sea.packIce;
        var beneath=new Vector3(o.x+27,p.SeaLevel-3.5f,o.z+31);
        sea.packIce=new Vector3(beneath.x-8,WinterLead.Radius,beneath.z-7);
        Vector3 escape=WinterLead.Opening(sea.packIce,beneath);
        Dive(motor,beneath-o,escape-o);
        string underIce=DiveReturn.Read(motor,vit,p,school,null);
        Check(WinterLead.Overhead(motor.View.position) && underIce!=null && underIce.Contains("swim straight") &&
            underIce.Contains(" air"),"computer uses both legs under the winter ledge "+underIce);
        var lip=new GameObject("Test ice outlet").AddComponent<BoxCollider>();
        lip.size=new Vector3(1.8f,.28f,1.8f);
        lip.transform.position=escape+Vector3.up*1.47f;
        Physics.SyncTransforms();
        Check(DiveReturn.Read(motor,vit,p,school,null)?.Contains("uncertain")==true,"do not ascend through a blocked lead");
        lip.enabled=false;Destroy(lip.gameObject);
        sea.packIce=priorIce;
        Check(DiveReturn.Read(motor,vit,p,school,null)?.Contains("Surface")==true,"thaw restores the direct swim");
        {
            var here=motor.View.position;
            var wake=new DiveReturn.Trail();
            for(int i=22;i>=0;i--)wake.Record(here+Vector3.left*(i*2),true);
            wake.Record(here+Vector3.left*.2f,true);
            Check(wake.Count==23 && wake.Recent(0)==here && wake.Recent(22)==here+Vector3.left*44,"extended swim track ignores drift");
            var roof=new GameObject("Uncharted overhang").AddComponent<BoxCollider>();
            roof.size=new Vector3(5.8f,.2f,4);
            roof.transform.position=here+Vector3.up*1.2f;
            Physics.SyncTransforms();
            string fallback=DiveReturn.Read(motor,vit,p,school,null,wake);
            float retrace=DiveReturn.Retrace(wake,motor.View,school,Vector3.zero,2,out var step);
            Check(fallback?.Contains("Retrace")==true && fallback.Contains(" air") && step==Vector3.left*2 &&
                retrace>4 && retrace<8,"recheck the last two strokes and ascent "+fallback+" "+retrace);
            Check(DiveReturn.Retrace(wake,motor.View,school,Vector3.right,2,out _)>retrace &&
                float.IsPositiveInfinity(DiveReturn.Retrace(wake,motor.View,school,Vector3.forward*3,2,out _)),
                "return track allows for changes in the current");
            var block=new GameObject("Closed passage").AddComponent<BoxCollider>();
            block.size=new Vector3(.1f,1,3);
            block.transform.position=here+Vector3.left*3;
            Physics.SyncTransforms();
            Check(DiveReturn.Read(motor,vit,p,school,null,wake)?.Contains("uncertain")==true,"never skip a blocked turn");
            block.transform.position=here+Vector3.left*4+Vector3.up*1.25f;
            block.size=new Vector3(2.5f,.15f,3);
            Physics.SyncTransforms();
            var shortTrack=new DiveReturn.Trail();
            shortTrack.Record(here+Vector3.left*4,true);shortTrack.Record(here+Vector3.left*2,true);shortTrack.Record(here,true);
            Check(DiveReturn.Read(motor,vit,p,school,null,shortTrack)?.Contains("uncertain")==true &&
                DiveReturn.Retrace(wake,motor.View,school,Vector3.zero,2,out _)>retrace,
                "recheck a changed ceiling and only extend along recorded water");
            wake.Record(here+Vector3.forward*8,true);
            Check(wake.Count==1,"drop the track on teleport");
            wake.Record(here,false);
            Check(wake.Count==0,"new dive has no inherited bearing");
            block.enabled=roof.enabled=false;
            Destroy(block.gameObject);Destroy(roof.gameObject);
            Check(DiveReturn.Read(motor,vit,p,school,null,shortTrack)?.Contains("Surface")==true,"clear surface beats retracing");
        }
        VerifyReturnCrew(motor,vit,p,school);
        Dive(motor,TideVault.Entry,TideVault.Wheel);
        var headStart=motor.View.position;
        Check(DiveReturn.Transit(2,Vector3.forward,Vector3.forward*8)==4 &&
            DiveReturn.Transit(2,Vector3.back,Vector3.forward*8)==8 &&
            DiveReturn.Transit(2,Vector3.right,Vector3.forward*8)>4 &&
            float.IsPositiveInfinity(DiveReturn.Transit(2,Vector3.right*2,Vector3.forward*8)) &&
            float.IsPositiveInfinity(DiveReturn.Transit(float.NaN,Vector3.zero,Vector3.forward)),"head, cross and following currents");
        // Simulate a charted approach with a low lip obstructing the diagonal.
        var archTest=new GameObject("Test overhang").AddComponent<BoxCollider>();
        archTest.size=new Vector3(3.6f,.27f,3.8f);
        archTest.transform.position=headStart+new Vector3(0,.935f,1.24f);
        Physics.SyncTransforms();
        var routeRead=DiveReturn.Read(motor,vit,p,school,v);
        Check(routeRead!=null && routeRead.Contains("via arch"),"swim first, then rise "+routeRead);
        Check(DiveReturn.Read(motor,vit,p,school,null)?.Contains("uncertain")==true,"unknown arch stays off display");
        var barrier=new GameObject("Test blocked ascent").AddComponent<BoxCollider>();
        barrier.size=new Vector3(2.6f,.2f,1.28f);
        barrier.transform.position=center+Vector3.up*2.55f;
        Physics.SyncTransforms();
        Check(DiveReturn.Read(motor,vit,p,school,v)?.Contains("uncertain")==true,"both legs must be clear");
        archTest.enabled=barrier.enabled=false;
        Destroy(archTest.gameObject);Destroy(barrier.gameObject);
        Physics.SyncTransforms();
        for(int n=0;n<44;n++)diverController.Move(Vector3.forward*.1f);
        Check(motor.View.position.z-headStart.z>4.23f,"capsule under the kelp arch");
        for(int n=0;n<18;n++)diverController.Move(Vector3.up*.1f);
        Check(v.Bell(motor.View.position)>.8f,"surface under the arch");
        for(int n=0;n<18;n++)diverController.Move(Vector3.down*.1f);
        for(int n=0;n<44;n++)diverController.Move(Vector3.back*.1f);
        Check(Vector3.Distance(motor.View.position,headStart)<.25f,"physical exit south through the same arch");
        Dive(motor,view,TideVault.Wheel);
        Check(CoopSession.ThinAir(.58f,1)==0 && CoopSession.ThinAir(.043f,1)==0 &&
            CoopSession.ThinAir(.1f,1.17f)>CoopSession.ThinAir(.23f,1.17f) && CoopSession.ThinAir(.15f,0)==0,"peripheral pulse only in low air window");
        Check(Resources.Load<AudioClip>("DiveSounds/RimTap") && !ShaderUtil.ShaderHasError(Resources.Load<Shader>("Abyss/AnglerWater")),"rim contact and visor resources");
        // The display bootstrap skips batch mode.
        var waterSound=FindAnyObjectByType<DiveAudio>() ?? new GameObject("QA mix").AddComponent<DiveAudio>();
        DiveAudio.Follow(motor);
        float effects=DiveAudio.Effects,voice=DiveAudio.Voice;
        vit.ApplyNetworkState(vit.MaximumOxygen,p.SeaLevel-motor.View.position.y);
        Call(session,"StartRim",motor.View,120f);
        Check((bool)Call(session,"ListenAtRim",motor.View,true,122.31f) && (int)Get(session,"rimCount")==1 &&
            waterSound && waterSound.SeaGain<.12f,"ambience falls for first contact");
        Call(session,"ListenAtRim",motor.View,true,123.66f);
        Check((int)Get(session,"rimCount")==2,"second contact ends the pattern");
        Call(session,"ListenAtRim",motor.View,false,124f);
        Check(waterSound && waterSound.SeaGain==1 && DiveAudio.Voice==voice && DiveAudio.Effects==effects && (float)Get(session,"rimAt")<0,
            "interruption restores ambience without changing preferences");
        Check(vit.HeadUnderwater && v.Air(o+air)>.95f && v.Air(o+air+Vector3.right*2.2f)==0,"pocket volume sides");
        Check(v.Air(center+Vector3.up*TideVault.Waterline)==0 && v.Air(center+Vector3.up*4.8f)==0,"exact surface and ceiling");
        VaultFrame("Approach",o+new Vector3(-.81f,1.48f,-9.42f),o+new Vector3(0,1.73f,-3.9f));
        Call(session,"UpdateTideVault");
        Check(((Transform)Get(Get(art,"camera"),"body")).gameObject.activeInHierarchy,"visible Petrel camera on the deck");
        VaultFrame("PetrelLens",o+new Vector3(.482f,.528f,-1.235f),o+CoopSession.PetrelLens,53);
        VaultFrame("PetrelRoom",o+new Vector3(.17f,1.147f,-2.62f),o+new Vector3(.42f,.697f,-.29f),58);
        Negative(o,false);
        TryLens(2,CoopSession.PetrelLens,new Vector3(.34f,.894f,-1.56f));
        VaultFrame("Face",o+view,o+new Vector3(0,.91f,0),61);
        var keyLight=new GameObject("QA rake").AddComponent<Light>();
        keyLight.type=LightType.Point;keyLight.range=2.5f;keyLight.intensity=1.11f;
        keyLight.transform.position=o+new Vector3(-.86f,.84f,-.52f);
        VaultFrame("RakeLeft",o+view,o+new Vector3(0,.91f,0),61);
        keyLight.transform.position=o+new Vector3(.86f,1.19f,-.52f);
        VaultFrame("RakeRight",o+view,o+new Vector3(0,.91f,0),61);
        keyLight.enabled=false;Destroy(keyLight.gameObject);
        VaultFrame("Detail",o+new Vector3(.65f,1.14f,-1.16f),o+new Vector3(-.14f,.98f,-.13f),58);
        VaultFrame("Pocket",o+new Vector3(-.11f,3.29f,-2.37f),o+dryFace);
        Dive(motor,air,dryFace);
        Check(!vit.HeadUnderwater && vit.DepthMeters>1,"dry head preserves pressure depth");
        Call(vit,"Update");
        Check(vit.Oxygen>31,"dry head refills air");
        Call(session,"UpdateTideVault");
        Check(book.Charted(v) && p.PetrelTarget?.Invoke()!=null,"discoverer gets chart");
        Check(!book.HasTracing(v),"closed wreck has no duplicate tracing");
        {
            var oldChart=p.Expedition;
            var doubled=oldChart;
            doubled.chartSeed=v.seed;doubled.chartValue=150;
            doubled.chartPoint=o+new Vector3(40,0,32);
            p.SetExpedition(doubled);
            var atlas=p.GetComponent<FishingHUD>();
            atlas.Show(false);
            Set(atlas,"showingMap",true);
            Call(atlas,"Refresh");
            var chartLegend=(UnityEngine.UIElements.Label)Get(Get(atlas,"chart"),"caption");
            Check(chartLegend.text.Contains("Royal chest"),"treasure chart visible alongside Petrel");
            Call(atlas,"CycleCharts");
            Check(chartLegend.text.Contains("Petrel entrance"),"switch to wreck during active treasure route");
            Call(atlas,"CycleCharts");
            Check(chartLegend.text.Contains("Royal chest") && p.Expedition.chartValue==150,"both charts keep state");
            Set(atlas,"showingMap",false);
            atlas.Close();
            p.SetExpedition(oldChart);
        }
        Dive(motor,view,TideVault.Wheel);
        vit.ApplyNetworkState(4,6);
        Check(vit.HeadUnderwater && vit.Oxygen==4,"exit on low air");
        string read=DiveReturn.Read(motor,vit,p,school,v);
        Check(read!=null && read.Contains("Petrel") && read.Contains("LOW"),"advisory "+read);
        Check(DiveReturn.Read(motor,vit,p,school,null)?.Contains("uncertain")==true,"no routing through ceiling");
        void SendTurn(int i,int rev,object who=null,int id=1)
        {
            Set(who??peer,"NextDiveAction",0f);
            Call(session,"HandleVault",id,who??peer,new CoopInput{slot=i,revision=rev});
        }
        int original=v.revision;
        SendTurn(3,original);SendTurn(-1,original);SendTurn(4,original);SendTurn(0,original);
        Check(!v.open && v.revision==original,"wrong combination, bad action, premature plan and off-target input");
        for(int i=0;i<3;i++)
        {
            Dive(motor,view,TideVault.Dial(i));
            int selected=(int)Call(session,"VaultTarget",Get(peer,"Diver"),v);
            Check(selected==i,"target dial "+i+" selected "+selected);
            for(int n=0;n<5 && v.Digit(i)!=v.Digit(i,true);n++)SendTurn(i,v.revision);
        }
        Check(v.Read()==v.Read(true),"real dial inputs reach transcription");
        var previous=Get(session,"steam");
        var lobby=new GameObject("Test crew").AddComponent<SteamDiveLobby>();
        lobby.enabled=false;
        lobby.Mode=SteamDiveLobby.Voyage.Cooperative;
        Set(session,"steam",lobby);
        var players=(IDictionary)Get(session,"peers");
        var helper=Activator.CreateInstance(peer.GetType(),true);
        var friend=Call(session,"SpawnDiver",1,true);
        var other=(FishingProfile)Get(friend,"<Profile>k__BackingField");
        other.Load("petrel-guest-"+Guid.NewGuid().ToString("N"));
        var guest=other.GetComponent<BoatTestPlayer>();
        var avatar=guest.GetComponent<FirstPersonBodyVisuals>();
        // Simulated peers in a batch host skip the presentation rig in Awake.
        if(avatar.SuppressBody)
        {
            avatar.SuppressBody=false;avatar.ThirdPerson=true;
            Call(avatar,"Awake");
        }
        other.GuideRequest(FishingProfile.Lesson.Skip);
        p.GuideRequest(FishingProfile.Lesson.Skip);
        Set(helper,"Diver",friend);Set(helper,"Seat",1);Set(helper,"Id",2);
        players.Add(2,helper);
        Dive(guest,air,dryFace);
        Check(vit.HeadUnderwater && !guest.GetComponent<PlayerVitals>().HeadUnderwater,"two divers on opposite sides");
        Check(!other.Harbor.Charted(v),"no leaked discovery");
        Dive(motor,view,TideVault.Wheel);Dive(guest,view,TideVault.Wheel);
        int before=v.revision;
        SendTurn(3,before);SendTurn(3,before,helper,2);
        Check(v.open && v.revision==before+1,"simultaneous unlock only once");
        SendTurn(4,v.revision);
        Check(!book.returnPlan,"no extraction through moving hatch");
        Set(session,"openingUntil",0f);
        Set(art,"stroke",1.8f);
        Call(art,"Pose");
        Dive(motor,view,TideVault.Scroll);
        Dive(guest,view,TideVault.Scroll);
        foreach(var r in guest.GetComponentsInChildren<Renderer>(true))r.forceRenderingOff=true;
        VaultFrame("Open",o+new Vector3(.32f,1.25f,-1.68f),o+new Vector3(-.03f,1.01f,0),58);
        SendTurn(4,v.revision,helper,2);
        Check(other.Harbor.returnPlan && !book.returnPlan,"guest learns separately");
        SendTurn(4,v.revision);SendTurn(4,v.revision);
        Check(book.returnPlan && !book.returnComputer && !other.Harbor.returnComputer,"learn once before fitting");
        {
            Dive(motor,new Vector3(1,1.61f,-9),new Vector3(1,1.61f,-4));
            var sleeve=motor.View.position+motor.transform.forward*.29f-motor.transform.right*.18f-Vector3.up*.34f;
            Dive(guest,sleeve-o+Vector3.right*.83f,sleeve-o);
            var pack=guest.GetComponent<PlayerInventory>();
            if(pack.SelectedIndex>=0)pack.ToggleSlot(pack.SelectedIndex);
            if(bag.SelectedIndex>=0)bag.ToggleSlot(bag.SelectedIndex);
            Set(Get(helper,"Harbor"),"arrived",true);
            vit.ApplyNetworkState(vit.MaximumOxygen,6);
            var w=b.watch=new NightWatch{sign=NightWatch.Sign.Louse,version=117,observer=1,tier=p.Boat.HullTier,
                start=Time.time,finish=Time.time+21};
            Call(session,"DrawWatch",w,p.Boat,Time.time);
            void RenderHuman(BoatTestPlayer h,bool show)
            {
                foreach(var r in h.GetComponentsInChildren<Renderer>(true))r.forceRenderingOff=!show;
                if(show)ReviewDiver(h);
            }
            RenderHuman(motor,true);
            Call(session,"DrawWatch",w,p.Boat,Time.time);
            var shell=(Transform)Get(session,"carapace");
            if(shell && shell.gameObject.activeSelf)
            {
                var arm=shell.position;
                VaultFrame("Louse",arm+shell.up*.3f+shell.right*.14f,arm,47);
            }
            RenderHuman(motor,false);
            Check(shell && shell.gameObject.activeSelf && !shell.GetComponentInChildren<Collider>(),"forearm attachment");
            void Brush(int diver,int phase,int version=117)=>Call(session,"HandleHitch",diver,diver==1?peer:helper,new CoopInput{revision=version,slot=phase});
            Brush(1,1,116);Check(w.helper==0,"stale removal ignored");
            Brush(2,1);Brush(2,2);
            Check(w.helper==2 && w.reveal==0,"buddy begins real timed grip");
            Brush(2,0);Brush(2,2);
            Check(w.helper==0 && w.reveal==0,"released helper cannot finish");
            float airStart=vit.Oxygen;
            Call(session,"TendHitch",b,w,p.Boat,w.start+5.8f);
            Check(vit.Oxygen==airStart,"no air loss during grace");
            for(int k=6;k<19;k++)Call(session,"TendHitch",b,w,p.Boat,w.start+k);
            Check(w.drained==4 && vit.Oxygen==airStart-4,"louse cannot drain over four units");
            Brush(1,1);Brush(1,2);Check(w.helper==1 && w.reveal==0,"instant solo grip refused");
            w.brushAt-=2;
            Brush(1,2);Check(w.reveal>0 && (book.watches&32)!=0,"solo clearance and observation");
            Call(session,"CloseWatch",b,Time.time);
            Call(session,"EndWatchView",true);
            var second=Get(helper,"Harbor");
            var first=Get(peer,"Harbor");
            var guestCard=(CoopSession.Berth)Get(second,"card");
            guestCard.id=2;guestCard.name="Crew two";guestCard.book=other.Harbor;
            var team=(IDictionary)Get(session,"berths");
            team[2]=guestCard;
            var reserve=guest.GetComponent<PlayerVitals>();
            void Cmd(int id,int action,int target=0,int ticket=0)=>Call(session,"PartnerOrder",id,id==1?peer:helper,
                new CoopInput{slot=action,revision=ticket,specimen=target});
            void Begin(int mode)
            {
                Set(first,"offerAfter",0f);
                Cmd(1,mode,2);
            }
            void StepPair()=>Call(session,"AdvancePartners",.1f);
            Cmd(1,10,9);Check(b.duty==0,"invalid duty blocked");
            Cmd(1,10,2);Cmd(1,10,3);Check(b.duty==2,"single assignment and cooldown");
            vit.ApplyNetworkState(40,6);reserve.ApplyNetworkState(34,6);
            Begin(3);
            Check(b.link?.kind==CoopSession.PairKind.Air && b.link==guestCard.link && !b.link.agreed,"give air offer and no implied consent");
            if(b.link!=null)
            {
                int token=b.link.ticket;
                Cmd(1,5,0,token);Cmd(2,5,0,token-1);StepPair();
                Check(b.link!=null && !b.link.agreed && vit.Oxygen==40 && reserve.Oxygen==34,"donor and stale packets cannot accept");
                Cmd(2,5,0,token);StepPair();
                Check(b.link?.agreed==true && vit.Oxygen<40 && Mathf.Abs(vit.Oxygen+reserve.Oxygen-74)<.0001f,"accepted tank conservation");
                motor.transform.rotation=Quaternion.Euler(0,142,0);
                guest.transform.rotation=Quaternion.Euler(0,211,0);
                RenderHuman(motor,true);RenderHuman(guest,true);
                Call(session,"ViewPartners");
                Check(((IDictionary)Get(session,"pairRigs")).Count==1,"only one hose");
                var hoseMid=(motor.transform.position+guest.transform.position)*.5f+Vector3.up;
                VaultFrame("Line",hoseMid+new Vector3(.04f,-.37f,-2.35f),hoseMid,51);
                RenderHuman(motor,false);RenderHuman(guest,false);
                motor.transform.rotation=guest.transform.rotation=Quaternion.identity;
                for(int i=0;i<22;i++)StepPair();
                Check(b.link==null && guestCard.link==null && vit.Oxygen==30 && reserve.Oxygen==44,"safe donor cutoff and exact return");
                Call(session,"ViewPartners");
                Check(((IDictionary)Get(session,"pairRigs")).Count==0,"hose disposed");
            }
            Begin(2);
            if(b.link!=null)
            {
                int token=b.link.ticket;
                Cmd(2,5,0,token);
                Set(motor,"movementVelocity",Vector3.forward);Set(guest,"movementVelocity",Vector3.forward);
                StepPair();Check(vit.InStep && reserve.InStep,"swimming parallel earns efficiency");
                Set(guest,"movementVelocity",Vector3.back);
                StepPair();Check(!vit.InStep && !reserve.InStep,"opposite directions lose benefit");
                Dive(guest,motor.View.position-o+Vector3.right*4.31f,motor.View.position-o);
                StepPair();
                Check(motor.BuddyOut.magnitude is >0 and <=.39f && Vector3.Dot(motor.BuddyOut,guest.BuddyOut)<0,"soft limit resists outward input");
                Cmd(2,6,0,token);StepPair();
                Check(b.link==null && guestCard.link==null && motor.BuddyOut==Vector3.zero,"either endpoint cancels");
            }
            else Check(false,"tether invitation");
            Dive(guest,sleeve-o+Vector3.right*.8f,sleeve-o);
            Begin(1);Cmd(2,5,0,b.link?.ticket??0);
            Dive(guest,air,dryFace);StepPair();
            Check(b.link==null && !vit.InStep,"air pocket breaks the pair");
            Dive(guest,sleeve-o+Vector3.right*.8f,sleeve-o);
            Begin(1);Cmd(2,5,0,b.link?.ticket??0);players.Remove(2);StepPair();
            Check(b.link==null && !vit.InStep,"disconnect clears pair");
            players[2]=helper;guestCard.link=null;
            Begin(1);
            if(b.link!=null)b.link.until=Time.time-.1f;
            StepPair();Check(b.link==null,"offer timeout");
            var hand=new CoopSession.Pairing{from=1,to=2,shown=1,a=1,b=3};
            Check(hand.Outcome(1).EndsWith("You win") && hand.Outcome(2).EndsWith("They win"),"hand order");
            hand.b=1;Check(hand.Outcome(1).EndsWith("Tie"),"tie");
            int xpBefore=p.FishingExperience,fishBefore=p.TotalCaught;
            bool docked=p.AtHarbor,visitorDock=other.AtHarbor;
            p.AtHarbor=other.AtHarbor=false;
            var one=new FishCatch(species[0],.44f,6);
            void Land(FishingProfile who,int k,FishCatch fish)=>Call(session,"LandedForCrew",who,species[k],fish);
            Land(p,0,one);Land(p,0,one);
            Check(b.runCount==1,"duplicate catch blocked "+p.Learning+" "+Get(first,"arrived"));
            Land(other,1,new FishCatch(species[1],.42f,6));
            Land(p,0,new FishCatch(species[0],.6f,5));
            Check(b.runCount==3 && p.FishingExperience==xpBefore+1 && p.TotalCaught==fishBefore && other.Harbor.crewXp==1,"both contributors get XP, never fish");
            Land(p,0,new FishCatch(species[0],.51f,5){origin=1});
            Land(other,1,new FishCatch(species[1],.42f,6));
            Check(b.runCount==4 && p.FishingExperience==xpBefore+1,"origin restriction and award cooldown");
            void Risk(float dt)=>Call(session,"ResolveRescues",Time.time+dt);
            void Tow()=>Call(session,"CreditEffort",helper,peer,.15f);
            int returns=other.Harbor.safeReturns;
            vit.ApplyNetworkState(5,6);Risk(0);
            for(int i=0;i<10;i++)Tow();
            Check(other.Harbor.safeReturns==returns,"winch alone earns nothing");
            VerifySurfaceTransfer(peer,helper,other,vit);
            motor.SetNetworkState(false,true,0);guest.SetNetworkState(false,true,0);
            motor.AcceptReplicaPose(motor.transform.position,Vector3.zero,0,p.Boat.GetComponent<Rigidbody>());
            vit.ApplyNetworkState(8,0);reserve.ApplyNetworkState(45,0);Risk(2);Risk(3);
            Check(other.Harbor.safeReturns==returns,"deck stability required");
            Risk(4);Risk(6);
            Check(other.Harbor.safeReturns==returns+1,"safe handoff exactly once");
            motor.AcceptReplicaPose(motor.transform.position,Vector3.zero,0,null);
            Begin(4);
            int round=b.link?.ticket??0;
            Cmd(2,5,0,round);Cmd(1,7,0,round);Cmd(1,8,0,round);
            Check(b.link?.agreed==true && b.link.a==0 && b.link.b==0,"unrevealed choices");
            Cmd(2,9,0,round);
            Check(b.link?.a==1 && b.link.b==3 && b.link.shown>0,"locked throw and joint reveal");
            Cmd(2,6,0,round);
            var hull=Get(session,"primary");
            p.AtHarbor=other.AtHarbor=true;
            void Tally(float when)=>Call(session,"CountCourses",hull,when);
            var originalHull=p.Boat.transform.position;
            Cmd(1,11,2);Tally(Time.time);
            int ballot=b.pollSerial;
            Check(ballot>0 && b.vote==2 && b.closing>Time.time && guestCard.nominated==2,"proposal opens for same crew");
            Cmd(2,12,1,ballot-1);
            Check(guestCard.vote==0,"expired vote refused");
            Cmd(2,12,1,ballot);Cmd(2,12,0,ballot);
            Check(guestCard.vote==0,"voluntary abstention");
            Cmd(2,12,1,ballot);
            Tally(Time.time+32);
            Check(b.course==2 && b.closing==0 && guestCard.course==2 && p.Boat.transform.position==originalHull && other.AtHarbor,
                "tie favors proposal without boarding");
            Cmd(1,11,1,ballot);
            Check(b.pollSerial==ballot && b.closing==0,"no immediate restart");
            Set(Get(hull,"poll"),"again",0f);
            Cmd(2,11,2,ballot);Tally(Time.time);
            Cmd(1,12,1,b.pollSerial);
            players.Remove(2);Tally(Time.time+32);
            Check(b.course==1 && b.shipmates==1,"departed votes do not count");
            players[2]=helper;
            // The second diver can reach their own rack and case from the shared house.
            var beforeVisit=guest.transform.position;
            var beforeDock=guestCard.dock;
            var guestLog=other.Harbor;
            void AtTable(int order,int argument=0,int revision=0)
            {
                Set(second,"orderAt",0f);
                Call(session,"HarborOrder",2,helper,new CoopInput{slot=order,specimen=argument,revision=revision});
            }
            guestCard.dock=1;
            guest.SetNetworkState(false,true,0);
            guest.AcceptReplicaPose(b.World(new Vector3(0,book.Plan.floor,-3)),Vector3.zero,0,null);
            Check(!guestCard.planted && b.planted && (bool)Call(session,"CanStudy",guestCard,guest.transform.position),"guest present in shared study");
            VerifyLockerCrew(b,guestCard,p,other,AtTable);
            AtTable(41);AtTable(41);
            Check(guestLog.returnComputer && !book.returnComputer,"shared bench, personal computer");
            guestLog.haul.Add(new RecoveredPart{ticket=61,part=1,grade=79});
            guestLog.haul.Add(new RecoveredPart{ticket=62,part=0,grade=84});
            AtTable(44,0,60);AtTable(44,0,61);AtTable(44,0,61);
            Check(guestLog.longCoil && !book.longCoil && guestLog.haul.Count==1,"guest coil consumes exactly one part");
            AtTable(45,0,62);
            Check(guestLog.fineCoil && !book.fineCoil && guestLog.haul.Count==0,"shared bench, private sensitivity");
            var personal=guestLog.Cabinet;
            personal.bones=7;personal.green=personal.opal=personal.amber=1;
            AtTable(47,2,personal.revision);AtTable(47,0,personal.revision);AtTable(47,1,personal.revision);
            AtTable(48,1,personal.revision);
            Check(personal.installed==7 && personal.pattern==1 && book.Cabinet.installed==0 && book.Cabinet.pattern==0,
                "guest mount and glass stay out of owner's case");
            guestCard.dock=beforeDock;
            guest.AcceptReplicaPose(beforeVisit,Vector3.zero,0,null);
            p.AtHarbor=docked;other.AtHarbor=visitorDock;
            team.Remove(2);
            b.duty=0;
            Set(motor,"movementVelocity",Vector3.zero);
            Set(guest,"movementVelocity",Vector3.zero);
        }
        Check(v.morrow is {revision:>0},"Morrow salt cave placed");
        if(v.morrow is {revision:>0} throat)
        {
            var mouth=throat.center;
            var aisle=mouth+new Vector3(0,1.46f,-8.07f);
            void Gaze(BoatTestPlayer body,Vector3 direction)
            {
                Dive(body,aisle-o,direction-o);
                Set(helper,"LastMoveAt",Time.unscaledTime);
            }
            var coat=throat.Suit(0)+Vector3.up*.71f;
            var next=throat.Suit(1)+Vector3.up*.71f;
            var outward=aisle-Vector3.forward*3;
            aisle-=Vector3.forward*2.6f;
            outward=aisle-Vector3.forward*3;
            Gaze(motor,coat);Gaze(guest,outward);
            Check(!(bool)Call(session,"Alone",motor.View),"rim taps suppressed with a buddy");
            Check((bool)Call(session,"get_InCut"),"guest event zone owns the atmosphere");
            Call(session,"UpdateMorrow",v);
            var location=Get(session,"morrowView");
            var caveRoot=(Transform)Get(location,"root");
            var walls=caveRoot.GetComponentsInChildren<MeshCollider>(true);
            Check(Get(Get(location,"work"),"building")==null && caveRoot.gameObject.activeInHierarchy &&
                walls.Length>=2 && walls.All(c=>c.enabled && c.sharedMesh && c.sharedMesh.vertexCount>0),
                "direct cavern arrival finishes the cut and the bank before first interaction");
            Call(location,"Sleep");
            Check(walls.All(c=>!c.gameObject.activeInHierarchy),"sleeping cavern has no active colliders");
            Call(session,"UpdateMorrow",v);
            Check(Get(session,"morrowView")==location && walls.All(c=>c.gameObject.activeInHierarchy),
                "re-entering the cavern reuses both cooked surfaces");
            void TickSuit(){for(int i=0;i<14;i++)Call(session,"ShiftSuit",throat,.15f);}
            TickSuit();
            Check(throat.seat==0,"host observing holds the suit");
            Gaze(guest,next);Gaze(motor,outward);
            TickSuit();
            Check(throat.seat==0,"second diver watching destination holds the suit");
            Gaze(guest,outward);Set(helper,"LastMoveAt",Time.unscaledTime-2f);
            TickSuit();
            Check(throat.seat==0,"stale view freezes suit");
            Check(!Physics.SphereCast(mouth+new Vector3(0,1.32f,-7),.39f,Vector3.forward,out _,14,BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore),
                "fixed swim lane open");
            Call(location,"Refresh",throat,motor.View,1f,false,0);
            VaultFrame("MorrowMouth",mouth+new Vector3(1.76f,1.99f,-14.33f),mouth+Vector3.up*1.37f,61);
            VaultFrame("Oilskin",coat+new Vector3(1.26f,.41f,-1.58f),coat-Vector3.up*.205f,52);
            VaultFrame("Plate",mouth+new Vector3(1.05f,1.44f,1.13f),mouth+new Vector3(-1.47f,1.03f,-5f),48);
            VaultFrame("PlateFront",mouth+new Vector3(.92f,1.44f,-4.86f),mouth+new Vector3(-.91f,1.4f,-2.2f),55);
            VaultFrame("Ribs",mouth+new Vector3(.28f,1.37f,-4.34f),mouth+new Vector3(-.42f,1.47f,.68f),68);
            Call(location,"Refresh",throat,motor.View,7.5f,false,0);
            Check(!Physics.SphereCast(mouth+new Vector3(0,1.32f,7),.39f,Vector3.back,out _,14,BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore) &&
                MorrowCut.Breath(7.5f)>.95f && MorrowCut.Breath(1)==0,"escape during full contraction");
            Gaze(guest,outward);TickSuit();
            Check(throat.seat==1 && throat.revision==2,"both looking away allow one move");
            Call(session,"UpdateMorrow",v);
            void Study(int item,int revision)
            {
                Set(peer,"NextDiveAction",0f);
                Call(session,"StudyMorrow",1,peer,new CoopInput{slot=item,revision=revision});
            }
            Study(1,throat.revision);
            Check(book.morrowRecords==0,"no clue across cave");
            Dive(motor,next-o+new Vector3(-.31f,.31f,-1.47f),next-o);
            Study(0,1);
            Check(book.morrowRecords==0,"old suit position rejected");
            Study(0,2);Study(0,2);
            Check(book.morrowRecords==1,"cuff only once");
            var cluster=mouth+new Vector3(-1.51f,1.56f,-2.84f);
            var gaze=cluster+new Vector3(1.22f,.07f,-.41f);
            Dive(motor,gaze-o,cluster-o);
            VaultFrame("Cluster",gaze,cluster,49);
            Study(1,2);
            Check(book.morrowRecords==3,"three pupils");
            var cameraAt=mouth+MorrowCut.Witness;
            Dive(motor,cameraAt-o+new Vector3(-1.08f,.26f,-.56f),cameraAt-o);
            VaultFrame("LostCamera",motor.View.position,cameraAt,49);
            if(MorrowCut.Breath(Time.time)>.31f)
            {
                Study(2,2);Check(book.morrowRecords==3,"camera held by ribs");
            }
            int safety=0;
            while(MorrowCut.Breath(Time.time)>.22f && safety++<850)yield return null;
            Dive(motor,cameraAt-o+new Vector3(-1.08f,.26f,-.56f),cameraAt-o);
            Study(2,throat.revision);
            Check(book.morrowRecords==7 && other.Harbor.morrowRecords==0,"frame recovered personally");
            Call(session,"UpdateMorrow",v);
            Call(location,"Refresh",throat,motor.View,Time.time+1.4f,false,7);
            Check(!((Transform)Get(location,"device")).gameObject.activeSelf,"finished camera lift");
            int priorOptic=p.Optic;
            bool priorLight=p.OpticOn;
            void SwitchEye(int pupil,int serial,float fill=.84f)
            {
                Dive(motor,gaze-o,throat.EyePoint(pupil)-o);
                vit.ApplyNetworkState(vit.MaximumOxygen*fill,p.SeaLevel-motor.View.position.y);
                Set(peer,"NextDiveAction",0f);
                Call(session,"StudyMorrow",1,peer,new CoopInput{slot=1,specimen=pupil+1,revision=serial});
            }
            try
            {
                int serial=throat.revision;
                p.SetOptics(p.LampLevel,p.VisionLevel,1,false);
                SwitchEye(0,serial);
                Check(throat.revision==serial,"ambient light alone leaves the watching reef undisturbed");
                p.SetOptics(p.LampLevel,p.VisionLevel,1,true);
                SwitchEye(0,serial,.30f);
                Check(throat.revision==serial,"the watching reef leaves low-air divers alone");
                SwitchEye(0,serial);
                Check(throat.EyeGroup==0 && throat.revision==serial+1,"headlamp focuses the left pupil");
                SwitchEye(2,serial);
                Check(!throat.EyeAnswer && throat.eyeTurns==0,"stale pupil press ignored");
                SwitchEye(2,throat.revision);
                int pageBit=1<<(throat.eyePage-1);
                Check(throat.EyeAnswer && throat.eyeTurns==1 && throat.eyePerfect==pageBit && throat.eyeStories==pageBit &&
                    book.morrowRecords==7 && other.Harbor.morrowRecords==0,"shared iris opens, records stay personal");
                Call(session,"UpdateMorrow",v);
                Call(location,"Refresh",throat,motor.View,Time.time+1.65f,false,7);
                VaultFrame("FourthEye",gaze,cluster,49);
            }
            finally { p.SetOptics(p.LampLevel,p.VisionLevel,priorOptic,priorLight); }
        }
        {
            var hull=p.Boat;
            bool sailing=hull.Underway;
            float anchor=hull.AnchorDown;
            hull.Underway=false;hull.AnchorDown=1;
            motor.Board(hull.PlayerSpawns[0]);
            motor.SetNetworkState(false,true,0);
            motor.AcceptReplicaPose(motor.transform.position,Vector3.zero,0,hull.GetComponent<Rigidbody>());
            var slip=(Vector3)typeof(CoopSession).GetMethod("WrenDock",flags|BindingFlags.Static).Invoke(null,new object[]{hull});
            var right=Quaternion.Euler(0,hull.transform.eulerAngles.y,0)*Vector3.right;
            var ahead=Quaternion.Euler(0,hull.transform.eulerAngles.y,0)*Vector3.forward;
            var shipCrew=(IDictionary)Get(session,"berths");
            shipCrew[2]=(CoopSession.Berth)Get(Get(helper,"Harbor"),"card");
            var diverAir=guest.GetComponent<PlayerVitals>();
            void Boat(int id,int action,int ticket=0,float thrust=0)=>Call(session,"WrenOrder",id,id==1?peer:helper,
                new CoopInput{slot=action,revision=ticket,specimen=2,z=thrust});
            void Helm()=>Call(session,"StepWren",.1f);
            object Craft()=>Get(session,"rescueBoat");
            int hold=book.haul.Count;
            Dive(guest,slip+right*8-o,slip-o);
            diverAir.ApplyNetworkState(90,1);
            Boat(1,1);Check(Craft()==null,"lifeboat rejects a healthy diver");
            diverAir.ApplyNetworkState(6,3);Boat(1,1);
            var boatTest=Craft();
            Check(boatTest!=null,"lifeboat released for genuine distress "+motor.DeckFrame+" "+guest.IsSwimming+" "+p.AtHarbor+" "+other.AtHarbor);
            if(boatTest!=null)
            {
                int serial=(int)Get(boatTest,"serial");
                Boat(1,1);Check(boatTest==Craft(),"one active boat only");
                Set(boatTest,"released",Time.time-3);
                Boat(1,2,serial-1,1);Helm();
                Check((float)Get(boatTest,"speed")==0 && motor.RaftSeat,"stale helm input refused");
                Boat(1,2,serial,1);Helm();Helm();Helm();
                Check((float)Get(boatTest,"speed")>.3f,"steerable lifeboat");
                Boat(1,2,serial,0);Helm();Helm();Helm();
                Boat(2,3,serial);Check((int)Get(boatTest,"rider")==0,"cannot board from afar");
                var skiff=(Vector3)Get(boatTest,"point");
                Dive(guest,skiff-o+right*1.35f,skiff-o);
                diverAir.ApplyNetworkState(5,1);
                Boat(2,3,serial);
                Check((int)Get(boatTest,"rider")==0,"pickup requires surface");
                diverAir.ApplyNetworkState(6,0);
                Boat(2,3,serial);Helm();
                Check((int)Get(boatTest,"rider")==2 && guest.RaftSeat,"consenting surface pickup");
                Call(session,"RenderWren");
                VaultFrame("Wren",skiff+right*3.54f+ahead*2.28f+Vector3.up*1.94f,skiff+Vector3.up*.28f,50);
                ReviewDiver(motor);ReviewDiver(guest);
                foreach(var human in new[]{motor,guest})foreach(var r in human.GetComponentsInChildren<Renderer>(true))r.forceRenderingOff=false;
                VaultFrame("Crew",skiff+right*3.34f-ahead*2.77f+Vector3.up*1.52f,skiff+Vector3.up*.31f,49);
                foreach(var human in new[]{motor,guest})foreach(var r in human.GetComponentsInChildren<Renderer>(true))r.forceRenderingOff=true;
                Boat(2,5,serial);Check(Craft()!=null,"passenger cannot retrieve");
                Boat(1,5,serial);
                Check(!guest.RaftSeat && !motor.RaftSeat && Craft()==null && book.haul.Count==hold && !guest.IsSwimming,"both aboard without cargo change");
                Call(session,"RenderWren");
                Check(!(Transform)Get(session,"wrenRoot"),"lifeboat reclaimed");
                Set(session,"nextLaunchAt",0f);
                Set(session,"rescueBoat",boatTest);
                Set(boatTest,"rider",2);Set(boatTest,"pilot",1);
                players.Remove(1);
                Helm();
                Check(Craft()!=null && (int)Get(boatTest,"pilot")==2 && (int)Get(boatTest,"rider")==0,"passenger takes helm after pilot leaves");
                players[1]=peer;
                Boat(2,5,serial);
                Check(Craft()==null && !guest.RaftSeat,"replacement pilot retrieves");
                Call(session,"RenderWren");
            }
            {
                object Sub()=>Get(session,"capsule");
                void HelmSub(int who,int op,int arg=0,float speed=0,float dive=0,int? serial=null)
                {
                    int key=serial??(int)Get(session,"pressureNumber");
                    Call(session,"PressureOrder",who,who==1?peer:helper,new CoopInput{
                        slot=op,revision=key,specimen=arg,z=speed,vertical=dive});
                }
                void AdvanceSub(int count)
                {
                    for(int i=0;i<count;i++)Call(session,"StepPressure",.1f);
                }
                void OnBoard(BoatTestPlayer human)
                {
                    human.Board(hull.PlayerSpawns[0]);
                    human.SetNetworkState(false,true,0);
                    human.AcceptReplicaPose(human.transform.position,Vector3.zero,0,hull.GetComponent<Rigidbody>());
                    human.GetComponent<PlayerVitals>().ApplyNetworkState(80,0);
                }
                OnBoard(motor);OnBoard(guest);p.AtHarbor=false;other.AtHarbor=false;
                {
                    var hostCard=(CoopSession.Berth)shipCrew[1];
                    var guestCard=(CoopSession.Berth)shipCrew[2];
                    void Market(int id,int code,int mode=0,int adjust=0)
                    {
                        var user=id==1?peer:helper;
                        Set(Get(user,"Harbor"),"orderAt",0f);
                        Call(session,"HarborOrder",id,user,new CoopInput{slot=121,specimen=code,aquarium=mode,revision=hostCard.packSerial+adjust});
                    }
                    // The market needs an open 8-56 m shelf. The berth in some
                    // generated worlds is shallower or contains a lodge pier.
                    var testDeck=hull.transform;
                    var from=testDeck.position;
                    var fits=typeof(CoopSession).GetMethod("TrySounding",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
                    bool clear=false;
                    for(int k=0;k<8 && !clear;k++)
                    {
                        testDeck.position=from+Vector3.forward*(k*11);
                        Physics.SyncTransforms();
                        clear=(bool)fits.Invoke(null,new object[]{testDeck.position,testDeck.eulerAngles.y,default(Vector3),0f});
                    }
                    Check(clear,"open shelf for Walking Harbor");
                    OnBoard(motor);OnBoard(guest);
                    // Departure is represented by Underway with winches disabled.
                    hull.Underway=true;Market(1,100);hull.Underway=false;
                    Market(2,100);Market(1,100,1);Market(1,200);
                    Check(hostCard.pack==null,"no market from guest, travel, wrong pack or unlicensed captain");
                    Market(1,100);
                    Check(hostCard.pack is {game:0,trial:true} && hostCard.offshoreMarket,"anchored market from helm "+
                        hostCard.dock+" "+motor.DeckFrame+" "+hull.Bell.Out+" "+hostCard.id+" "+guestCard.dock);
                    if(hostCard.pack is PackRun town)
                    {
                        Call(session,"RenderMarket");
                        Physics.SyncTransforms();
                        var frame=(Transform)Get(session,"marketFrame");
                        var kit=(CoopSession.PackVista)Get(session,"seaMarket");
                        var initial=frame.position;
                        var feet=(Transform[])Get(kit,"toe");
                        Check(frame.GetComponent<Rigidbody>().isKinematic && frame.GetComponentsInChildren<Collider>().Length>30 &&
                            feet.All(t=>Mathf.Abs(t.position.y-Seafloor.Height(t.position)-.226f*1.41f)<.003f),"kinematic town follows the floor");
                        VaultFrame("WalkingHarbor",frame.TransformPoint(-8.14f,2.77f,-9.83f),frame.TransformPoint(0,.32f,0),42);
                        Market(2,1);Market(2,1,0,-1);
                        Check(town.second==1 && town.version==2,"guest canvas and stale input "+guestCard.id+" "+guestCard.dock+" "+guest.DeckFrame);
                        for(int tick=0;tick<12 && town.leg==0;tick++)Market(1,NextStep(town));
                        int serial=hostCard.packSerial;
                        Market(1,1);Market(2,0);
                        Check(town.leg==1 && hostCard.stepUntil>Time.time && hostCard.packSerial==serial,"footfall locks moving drivetrain");
                        hostCard.stepUntil=Time.time+.93f;
                        Call(session,"RenderMarket");
                        Check(feet.Count(t=>t.position.y-Seafloor.Height(t.position)>.45f)==3,"alternating tripod gait");
                        VaultFrame("WalkingStride",frame.TransformPoint(9.93f,.45f,-4.76f),frame.TransformPoint(.5f,.12f,0),51);
                        hostCard.stepUntil=0;
                        Call(session,"RenderMarket");
                        Check(Mathf.Abs(Vector3.Distance(initial,frame.position)-1.097f*1.41f)<.004f &&
                            feet.All(t=>Mathf.Abs(t.position.y-Seafloor.Height(t.position)-.226f*1.41f)<.003f),"six planted shoes after stride");
                        Call(session,"ScuttleMarket");Call(session,"RenderMarket");
                        var rebuilt=(Transform)Get(session,"marketFrame");
                        Check(rebuilt && Vector3.Distance(rebuilt.position,initial)>1.54f && !frame.gameObject.activeSelf,"late view resumes at current step");
                        hull.Underway=true;
                        Call(session,"CheckPack",peer,hostCard);Call(session,"RenderMarket");
                        Check(hostCard.pack==null && !hostCard.offshoreMarket && Get(session,"marketFrame")==null &&
                            !rebuilt.gameObject.activeSelf,"sailing away clears the expedition");
                        var closed=JsonUtility.FromJson<CoopSession.Berth>(JsonUtility.ToJson(hostCard));
                        Debug.Log("MARKET dormant pack "+(closed.pack==null?"null":"present version "+closed.pack.version));
                        closed.NormalizeExpedition();
                        Check(closed.pack==null && !closed.offshoreMarket && closed.stepUntil==0 && closed.marketPoint==default,"dormant market after transport");
                        hull.Underway=false;
                    }
                    testDeck.position=from;
                    Physics.SyncTransforms();
                    OnBoard(motor);OnBoard(guest);
                }
                int savedFleet=book.fleet;
                HelmSub(1,1);Check(Sub()==null,"Pelican requires certification");
                book.fleet|=16;book.recorder=3;book.railPass=4;
                HelmSub(1,1);
                var craft=Sub();
                Check(craft!=null && motor.Pressurized && !guest.Pressurized,"Pelican launch "+motor.DeckFrame+" "+p.AtHarbor);
                if(craft!=null)
                {
                    var start=(Vector3)Get(craft,"center");
                    int rev=(int)Get(craft,"serial");
                    Check((start-slip).magnitude>3,"launch clear of rail");
                    HelmSub(2,3,2);AdvanceSub(15);
                    Check(guest.Pressurized && (int)Get(craft,"navigator")==2,"navigator aboard");
                    HelmSub(1,2,0,1,0,rev);HelmSub(2,2,0,1);AdvanceSub(1);
                    Check((float)Get(craft,"speed")==0,"reject stale or passenger input");
                    HelmSub(2,7,2);Check((Vector3)Get(craft,"mark")==v.sound.quay,"navigator sets shared bearing");
                    HelmSub(1,6);Check((int)Get(craft,"pilot")==2,"pass helm at rest");
                    HelmSub(2,6);Check((int)Get(craft,"pilot")==1,"return helm");
                    HelmSub(1,2,0,.7f,1);AdvanceSub(9);
                    Check((float)Get(craft,"depth")>.87f && (float)Get(craft,"speed")>.45f,"pilot dive and accelerate");
                    HelmSub(1,4);Check((int)Get(craft,"cycling")==0,"no exit in motion");
                    HelmSub(1,2);AdvanceSub(15);
                    Call(vit,"Update");Call(session,"RenderWren");Call(session,"RenderPressure");
                    Check(!vit.HeadUnderwater && p.PressureDepth==0 && motor.Pressurized && guest.Pressurized,"air and pressure isolated to seated crew");
                    var pose=(Vector3)Get(craft,"center");
                    var subHull=(Transform)Get(session,"pressureRoot");
                    CheckPelicanShell(subHull);
                    CheckPanel(craft,subHull);
                    var beam=new GameObject("Crossbeam above the hatch");
                    beam.transform.position=pose+subHull.rotation*new Vector3(1.043f,3.02f,-1.34f);
                    beam.AddComponent<BoxCollider>().size=new Vector3(.095f,.134f,.088f);
                    Physics.SyncTransforms();
                    HelmSub(2,4);
                    Check((int)Get(craft,"cycling")==0 && guest.Pressurized,"top seal cannot open through obstruction beside exit");
                    beam.SetActive(false);
                    Destroy(beam);
                    VaultFrame("Pelican",pose+ahead*5.83f+right*5.89f+Vector3.up*2.24f,pose-ahead*.76f,47);
                    VaultFrame("Station",pose+ahead*.123f+Vector3.up*.619f,pose+ahead*2.12f-Vector3.up*.133f,73);
                    VaultFrame("Turbine",pose-ahead*8.94f-right*3.57f+Vector3.up*1.44f,pose-ahead*1.71f,46);
                    Check(!ShaderUtil.ShaderHasError(Resources.Load<Shader>("Haven/Glazing")),"curved cockpit glazing");
                    HelmSub(2,4);AdvanceSub(19);
                    Check(!guest.Pressurized && (int)Get(craft,"navigator")==0 && motor.Pressurized,"crew lock release");
                    Dive(guest,pose-o-ahead*1.338f+Vector3.up*2.244f,pose-o);
                    HelmSub(2,3,1);AdvanceSub(15);
                    Check(guest.Pressurized && (int)Get(craft,"observer")==2,"hatch re-entry");
                    Set(craft,"pingAt",0f);
                    float initial=(float)Get(craft,"battery");HelmSub(2,8);
                    Check((float)Get(craft,"battery")<initial,"observer reading");
                    // Place only the surface start. Run the production helm,
                    // collision, ballast and seat code down to the third drop.
                    Vector3 column=default;
                    float direction=(float)Get(craft,"yaw");
                    float water=OceanRenderer.Active.Settings.waterLevel;
                    for(int probe=0;probe<90 && column==default;probe++)
                    {
                        var x=start.x+(probe%2==0?1:-1)*6*(probe/2);
                        var top=new Vector3(x,water-.69f,Seafloor.ShelfCenter(v.seed,3,x));
                        if(Vector3.Distance(top,start)>339 || Seafloor.Height(top)>water-52)continue;
                        bool clear=true;
                        for(float t=0;t<=48 && clear;t+=1.5f)
                        {
                            var here=top-Vector3.up*t;
                            clear=CoopSession.SweepPelican(here,direction,here,direction);
                        }
                        if(clear)column=top;
                    }
                    Check(column!=default,"charted deep water within tender range "+start);
                    if(column!=default)
                    {
                        Set(craft,"center",column);Set(craft,"depth",.69f);
                        float beforeDive=(float)Get(craft,"battery");
                        float damage=(float)Get(craft,"integrity");
                        bool steady=true;
                        for(int i=0;i<189;i++)
                        {
                            HelmSub(1,2,0,0,1);AdvanceSub(1);
                            float next=(float)Get(craft,"depth");
                            steady&=Mathf.Abs(next+((Vector3)Get(craft,"center")).y-water)<.001f && next<=48 &&
                                motor.Pressurized && guest.Pressurized && !((bool)Get(craft,"tow"));
                        }
                        Call(vit,"Update");Call(session,"RenderPressure");
                        Check(steady && (float)Get(craft,"depth")==48 && (float)Get(craft,"vertical")==0,
                            "rated stop under sustained dive input "+Get(craft,"depth"));
                        Check(!vit.HeadUnderwater && p.PressureDepth==0 && (float)Get(craft,"integrity")==damage &&
                            (float)Get(craft,"battery")<beforeDive,"crew protected at 48 m and battery draws");
                        Check(Quaternion.Angle(((Transform)Get(session,"depthNeedle")).localRotation,Quaternion.Euler(0,0,-135))<.08f,
                            "live pointer at 48 m");
                        for(int i=0;i<185;i++){HelmSub(1,2,0,0,-1);AdvanceSub(1);}
                        Check((float)Get(craft,"depth")==.69f && Vector3.Distance((Vector3)Get(craft,"center"),column)<.001f &&
                            (float)Get(craft,"vertical")==0,"ascent beside the drop");
                        HelmSub(1,2);
                    }
                    // Find a turning circle free of pillars in this seed.
                    float course=0;
                    Vector3 limit=default;
                    for(int j=0;j<16 && limit==default;j++)
                    {
                        course=j*6;
                        var point=start+Quaternion.Euler(0,course,0)*Vector3.forward*339.995f;
                        bool corridor=true;
                        for(int k=0;k<6 && corridor;k++)
                            corridor=CoopSession.SweepPelican(point-Vector3.up*(.1f*k),course+3*k,point-Vector3.up*(.1f*k+.1f),course+3*k+3);
                        if(corridor)limit=point;
                    }
                    Check(limit!=default,"open water at tether boundary");
                    Set(craft,"center",limit);Set(craft,"depth",.69f);Set(craft,"yaw",course);
                    Call(session,"PressureOrder",1,peer,new CoopInput{slot=2,revision=(int)Get(craft,"serial"),z=1,x=1,vertical=1});
                    AdvanceSub(6);
                    var edgePos=(Vector3)Get(craft,"center");
                    Check(Vector3.ProjectOnPlane(edgePos-limit,Vector3.up).sqrMagnitude<.000001f && edgePos.y<limit.y-.1f &&
                        Mathf.DeltaAngle(course,(float)Get(craft,"yaw"))>2,"tether limits thrust but allows steering and dive "+
                        limit+" to "+edgePos+" from "+course+" deg, "+JsonUtility.ToJson(craft));
                    Set(craft,"yaw",direction);Set(craft,"rate",0f);Set(craft,"vertical",0f);HelmSub(1,2);
                    Set(craft,"depth",Mathf.Max(30,p.DepthLimit+1));HelmSub(1,4);
                    Check((int)Get(craft,"cycling")==0,"unsafe depth exit denied");
                    Set(craft,"depth",.69f);Set(craft,"center",start);
                    HelmSub(2,5);Check(Sub()!=null,"observer cannot dock");
                    players.Remove(1);AdvanceSub(1);
                    Check((int)Get(craft,"pilot")==2,"helm survives disconnect");
                    players[1]=peer;OnBoard(motor);
                    HelmSub(2,5);
                    Check(Sub()==null && !guest.Pressurized && !guest.RaftSeat,"recovery leaves deck usable");
                    Set(session,"recharge",0f);
                    OnBoard(motor);HelmSub(1,1);
                    if(Sub()!=null)Set(Sub(),"battery",0f);
                    AdvanceSub(2);
                    Check(Sub()==null && !motor.Pressurized && !motor.RaftSeat && (float)Get(session,"recharge")>=Time.time+70,"reserve recovery on depletion");
                    Call(session,"RenderPressure");
                }
                book.fleet=savedFleet;book.recorder=book.railPass=0;
            }
            hull.Underway=sailing;hull.AnchorDown=anchor;
            shipCrew.Remove(2);
        }
        players.Remove(2);
        Set(session,"steam",previous);
        // Disposing the lobby resets the slot. Keep it alive until the receipt is written.
        guest.gameObject.SetActive(false);
        Check(v.sound is {revision:>0},"Stillwater berth");
        if(v.sound is {revision:>0} portSite)
        {
            var port=portSite.quay;
            void Range(Vector3 mark,float distance)
            {
                Dive(motor,mark-o+new Vector3(0,2.2f,-distance),mark-o);
                Call(session,"ChartSound",v);
                Physics.SyncTransforms();
            }
            int oldMarket=portSite.market;
            bool shipHere=portSite.alongside;
            portSite.market=int.MaxValue;
            portSite.alongside=true;
            Range(port,135);
            var merged=Get(session,"distantQuay") as Transform;
            Check(merged && Get(session,"quay")==null && merged.GetComponentsInChildren<MeshRenderer>().Length==2 &&
                merged.GetComponentsInChildren<Collider>().Length==0,"joined horizon at Stillwater");
            var distant=Get(session,"distantVisitor") as Transform;
            Check(distant && Vector3.Distance(distant.position,port+FarSound.Fox)<.01f,"visiting ship from offshore");
            var watchFrom=port+new Vector3(35,8,-68);
            VaultFrame("QuayFar",watchFrom,port+Vector3.up*2,26);
            portSite.alongside=false;
            Range(port,118);
            Range(port,80);
            var hiddenHall=Get(session,"hallAhead");
            Check(hiddenHall!=null && !((Transform)Get(hiddenHall,"root")).gameObject.activeInHierarchy &&
                Get(session,"quay")==null,"prebuilt hall hidden with no colliders at sea");
            Range(port,105);
            Check(Get(session,"hallAhead")==null,"turning away discards the waiting hall");
            Range(port,80);
            hiddenHall=Get(session,"hallAhead");
            Check(Get(session,"distantQuay") as Transform==merged && !distant.gameObject.activeSelf &&
                Get(session,"distantVisitor")==null,"ship sails without replacing visible town");
            portSite.alongside=true;
            Range(port,66);
            var settled=Get(session,"quay");
            Check(Get(session,"hallAhead")==null && hiddenHall!=null && Get(settled,"archive")==Get(hiddenHall,"archive") &&
                ((Transform)Get(hiddenHall,"root")).gameObject.activeInHierarchy,"same hall becomes walkable at arrival");
            Check(settled!=null && !merged.gameObject.activeSelf && Get(session,"distantQuay")==null &&
                Get(session,"distantVisitor")==null,"solid village before arrival");
            Range(port,80);
            Check(Get(session,"quay")==settled && Get(session,"distantQuay")==null,"no swap when bobbing on approach");
            VaultFrame("QuayNear",watchFrom,port+Vector3.up*2,26);
            portSite.market=oldMarket;
            portSite.alongside=shipHere;
            Dive(motor,port-o+new Vector3(0,1.78f,-2.65f),port-o+new Vector3(0,1.78f,7));
            vit.ApplyNetworkState(80,0);motor.SetNetworkState(false,true,0);
            Call(session,"ChartSound",v);
            var town=Get(session,"quay");
            Physics.SyncTransforms();
            Check(town!=null,"load far side of bay");
            for(int walk=0;walk<88;walk++)motor.StepNetworkInput(Vector2.up,0,0,0,false,1f/30);
            Vector3 end=motor.transform.position-port;
            Check(end.z>6 && Mathf.Abs(end.y)<.38f,"cross footbridge "+end);
            VaultFrame("Quay",port+new Vector3(14,8,-19.6f),port+new Vector3(0,1,3),58);
            VaultFrame("Keeper",port+new Vector3(-8.14f,1.48f,-3.6f),port+new Vector3(-9,1.34f,.32f),47);
            long priorMoney=p.Balance;
            for(int step=0;step<5;step++)
            {
                var target=port+FarSound.Stops[step];
                if(step==4)
                {
                    portSite.alongside=true;
                    Set(town,"open",1f);
                    Call(town,"Show",portSite,4f,motor.View,4,Time.time);
                    VaultFrame("Visitor",port+new Vector3(10.54f,3.98f,6.45f),port+FarSound.Fox+Vector3.up*.53f,58);
                }
                Dive(motor,target-o+(step==4?new Vector3(-.559f,1.55f,-1.07f):Vector3.back*(step is 0 or 2?2.2f:1.34f)),target-o);
                if(step!=1){vit.ApplyNetworkState(80,0);motor.SetNetworkState(false,true,0);}
                int focus=(int)Call(session,"QuayFocus",Get(peer,"Diver"),portSite);
                Check(focus==step,"dock interaction "+step+" from "+(motor.View.position-port)+" saw "+focus);
                if(step==4)break;
                int r=book.quayRevision;
                for(int attempt=0;attempt<2;attempt++)
                {
                    Set(peer,"NextDiveAction",0f);
                    Call(session,"PortOrder",1,peer,new CoopInput{slot=1,specimen=step,revision=r});
                }
                Check(book.wick==step+1 && book.quayRevision==r+1,"job step "+step);
            }
            Check(book.commissions==1 && p.Balance==priorMoney+280 && book.WickStep(book.lightsOut)==0,"job once, next maintenance");
            var kiosk=JsonUtility.FromJson<FarSound>(JsonUtility.ToJson(portSite));
            kiosk.sold=0;kiosk.alongside=true;
            long clock=(long)kiosk.market*FarSound.Period+80;
            int figure=kiosk.serial,slipNumber=other.Harbor.quayRevision;
            bool Buy(int slip,long when,bool traveling=true)=>other.QuaySupplies(kiosk,traveling,when,slip,kiosk.market);
            other.Harbor.haul.Clear();other.PearlReward(3000);
            Check(!Buy(figure,clock),"visiting sub requires lit tower");
            other.Harbor.commissions=1;
            long cash=other.Balance;
            Check(!Buy(figure-1,clock) && !Buy(figure,clock+400) && other.Balance==cash,"stale price and sailing hour refused");
            Check(CheckQuayPurchase(p,other,kiosk,clock) && kiosk.Stock==1 && !Buy(figure,clock) && !Buy(kiosk.serial,clock) &&
                other.Balance==cash-kiosk.Cost,"visiting stock and duplicate");
            Check(!Buy(slipNumber,clock,false) && Buy(++slipNumber,clock,false) && !Buy(slipNumber,clock,false),"counter replay rejected");
            kiosk.sold=2;
            Check(kiosk.Clock(clock+400) && !kiosk.alongside && kiosk.Clock(clock+600) && kiosk.Stock==2 && kiosk.alongside,"next visit refresh");
            portSite.Clock(clock-80+DateTimeOffset.UtcNow.ToUnixTimeSeconds()%600);
        }
        if(v.sound is {revision:>0} banks)
        {
            var rig=banks.derrick;
            Check(rig!=default,"drilling platform");
            if(rig!=default)
            {
                void TestDial(int n)
                {
                    var mark=rig+FarSound.PumpTargets[n];
                    Dive(motor,mark-o+new Vector3(.04f,.31f,-1.51f),mark-o);
                    if(n>1){vit.ApplyNetworkState(80,0);motor.SetNetworkState(false,true,0);}
                    int dial=(int)Call(session,"QuayFocus",Get(peer,"Diver"),banks);
                    Check(dial==5+n,"rig focus "+n+" saw "+dial);
                    Set(peer,"NextDiveAction",0f);
                    Call(session,"PortOrder",1,peer,new CoopInput{slot=1,specimen=5+n,revision=book.quayRevision});
                }
                var towerView=rig+new Vector3(-39,3,-81);
                Dive(motor,rig-o+Vector3.back*124,rig-o);
                Call(session,"ChartSound",v);
                var distant=Get(session,"distantRig") as Transform;
                Check(distant && Get(session,"derrickView")==null && distant.GetComponentsInChildren<Collider>().Length==0,"distant Kestrel");
                VaultFrame("RigFar",towerView,rig+Vector3.up*3.4f,24);
                Dive(motor,rig-o+Vector3.back*78,rig-o);
                Call(session,"ChartSound",v);
                Check(Get(session,"derrickView")!=null && !distant.gameObject.activeSelf && Get(session,"distantRig")==null,"full leg depth before arrival");
                VaultFrame("RigNear",towerView,rig+Vector3.up*3.4f,24);
                Dive(motor,rig-o+Vector3.forward*9,rig-o);
                Call(session,"ChartSound",v);
                Physics.SyncTransforms();
                VaultFrame("Kestrel",rig+new Vector3(-17,5,-26),rig+Vector3.up*2.6f,54);
                VaultFrame("Recorder",rig+new Vector3(.41f,1.58f,1.05f),rig+new Vector3(0,1.25f,4.224f),54);
                VaultFrame("Pump",rig+new Vector3(-2.52f,-7.94f,-7.59f),rig+new Vector3(-4,-8.51f,-3.72f),47);
                TestDial(3);Check(book.recorder==0,"needs a pump");
                TestDial(0);Check(book.plateRead==1,"west plate copied");
                for(int s=-1;s<=1;s+=2)
                {
                    Dive(motor,rig-o+FarSound.Ladder(s)+Vector3.up*.07f,rig-o+Vector3.down*6);
                    for(int i=0;i<119;i++)motor.StepNetworkInput(Vector2.up,0,0,0,false,1f/30);
                    var landing=motor.transform.position-rig;
                    Check(landing.z> -6.92f && Mathf.Abs(landing.y)<.4f,"climb "+s+" to "+landing);
                }
                long beforeRig=p.Balance;
                TestDial(4);TestDial(3);
                Check(book.recorder==0,"wrong bank trips breaker");
                TestDial(4);TestDial(2);TestDial(3);TestDial(3);
                Check(book.recorder==3 && p.Balance==beforeRig+660,"recorder latch and payout once");
                other.ReadRecorder(1);other.ReadRecorder(3);other.ReadRecorder(4);other.ReadRecorder(2);
                Check(other.Harbor.recorder==3,"east route");
            }
        }
        if(v.sound is {revision:>0} transit)
        {
            var hub=transit.railway;
            Check(hub!=default,"railway charted");
            if(hub!=default)
            {
                Dive(motor,hub-o+Vector3.forward*12,hub-o);
                Call(session,"ChartSound",v);Physics.SyncTransforms();
                var depot=Get(session,"brineView");
                void Rail(int n)
                {
                    var target=hub+FarSound.SaltStops[n];
                    var start=target+(n==0?Vector3.back*1.74f:Vector3.right*1.47f);
                    Dive(motor,start-o,target-o);
                    int saw=(int)Call(session,"QuayFocus",Get(peer,"Diver"),transit);
                    Check(saw==n+10,"train stop "+n+" saw "+saw+" depth "+(p.SeaLevel-target.y));
                    Set(peer,"NextDiveAction",0f);
                    Call(session,"PortOrder",1,peer,new CoopInput{slot=1,specimen=10+n,revision=book.quayRevision});
                }
                bool PassageClear(float start,float length,int sign=1)=>!Physics.SphereCast(hub+new Vector3(0,2.23f,start),
                    .468f,Vector3.forward*sign,out _,length,BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore);
                VaultFrame("Brine",hub+new Vector3(8.74f,5.973f,-16.74f),hub+new Vector3(1,1.93f,-6),57);
                VaultFrame("Coach",hub+new Vector3(.195f,2.36f,-12.37f),hub+new Vector3(0,2.307f,-3),74);
                VaultFrame("Clock",hub+new Vector3(3.34f,2.944f,-7.72f),hub+FarSound.SaltStops[0],49);
                VaultFrame("Tunnel",hub+new Vector3(.51f,2.29f,2.87f),hub+new Vector3(0,2.052f,9),63);
                Check(PassageClear(-14,21) && !PassageClear(6,5) && !PassageClear(13,8,-1),"coach clearance, closed grille from both sides");
                long originalMoney=p.Balance;
                var railClothes=p.Suit.id;
                var faceClock=hub+FarSound.SaltStops[0];
                Dive(motor,faceClock-o-Vector3.forward,faceClock-o);
                Check(!p.OverLimit || (int)Call(session,"QuayFocus",Get(peer,"Diver"),transit)==-1,"respect pressure at platform "+p.OverLimit);
                p.EquipSuit(p.Catalog.suits.First(x=>FishingProfile.LimitFor(x)>p.SeaLevel-hub.y+2).id);
                Rail(3);Rail(1);Check(book.railPass==0 && !transit.lifted,"closed maintenance route");
                Rail(0);Rail(2);Check(book.railPass==1,"wrong punch");
                Rail(1);Rail(2);Check(book.railPass==3 && transit.lifted,"register opens route");
                Call(depot,"Show",transit,2f,4f);Physics.SyncTransforms();
                Check(PassageClear(-14,30) && PassageClear(16,30,-1),"open both ways");
                Rail(3);Rail(3);Check(book.railPass==4 && originalMoney+420==p.Balance,"wage packet once");
                var later=JsonUtility.FromJson<FarSound>(JsonUtility.ToJson(transit));
                Check(later.lifted && later.railway==hub,"late chart state");
                for(int sign=-1;sign<=1;sign+=2)
                {
                    Dive(motor,hub-o+new Vector3(0,2.81f,sign>0?-13.372f:15.9f),hub-o+new Vector3(0,2.81f,0));
                    for(int k=0;k<395;k++)motor.StepNetworkInput(Vector2.up,0,sign<0?180:0,0,false,1f/30);
                    var dest=motor.transform.position-hub;
                    Check(sign*dest.z>(sign>0?14:12.6f),"two coaches and bore by controller "+sign+" "+dest);
                }
                p.EquipSuit(railClothes);
            }
        }
        if(v.sound is {revision:>0} airport)
        {
            var field=airport.strip;
            Check(field!=default,"mail runway");
            if(field!=default)
            {
                var overalls=p.Suit.id;
                p.EquipSuit(p.Catalog.suits.First(x=>FishingProfile.LimitFor(x)>p.SeaLevel-field.y+3).id);
                Dive(motor,field-o+Vector3.forward*11,field-o);Call(session,"ChartSound",v);Physics.SyncTransforms();
                var runwayView=Get(session,"airfield");
                var runwayRoot=(Transform)Get(runwayView,"root");
                Check(Get(runwayView,"building")==null && runwayRoot.gameObject.activeInHierarchy &&
                    runwayRoot.GetComponentsInChildren<Collider>().Length>70,"direct runway arrival has complete collision");
                Check((bool)Call(runwayView,"WithinRange",108f*108) &&
                    !(bool)Call(runwayView,"WithinRange",110f*110) && !runwayRoot.gameObject.activeSelf &&
                    !(bool)Call(runwayView,"WithinRange",104f*104) &&
                    (bool)Call(runwayView,"WithinRange",103f*103),"runway sleeps and returns at its original distances");
                Physics.SyncTransforms();
                VaultFrame("Halcyon",field+new Vector3(11.5f,10.75f,17.8f),field+new Vector3(-2,2,.369f),57);
                VaultFrame("Boarding",field+new Vector3(-7.3f,3.91f,-10.31f),field+new Vector3(-13,2.45f,-5.97f),52);
                VaultFrame("Rows",field+new Vector3(0,3.09f,-7.7f),field+new Vector3(0,2.78f,4.1f),68);
                void Deliver(int station)
                {
                    var tag=field+FarSound.Mail[station];
                    var from=tag+(station==1?new Vector3(-1.028f,1.091f,-.164f):new Vector3(0,.516f,-1.772f));
                    Dive(motor,from-o,tag-o);
                    int focus=(int)Call(session,"QuayFocus",Get(peer,"Diver"),airport);
                    Check(focus==14+station,"mail focus "+station+" saw "+focus);
                    Set(peer,"NextDiveAction",0f);
                    Call(session,"PortOrder",1,peer,new CoopInput{slot=1,specimen=14+station,revision=book.quayRevision});
                }
                long wage=p.Balance;
                Deliver(2);Deliver(3);
                Check(book.mail==0,"flight desk before delivery");
                Deliver(0);Deliver(1);Deliver(2);Deliver(3);Deliver(3);
                Check(book.mail==4 && p.Balance==wage+825,"recorded mail paid once");
                void Fly(Vector3 begin,float yaw,int n)
                {
                    Dive(motor,begin+field-o,field-o);
                    for(int j=0;j<n;j++)motor.StepNetworkInput(Vector2.up,0,yaw,0,false,1f/30);
                }
                Fly(new Vector3(0,3.572f,-8.993f),0,147);
                var aisle=motor.transform.position-field;
                Check(aisle.z>4.61f,"cross entire cabin "+aisle);
                Fly(new Vector3(-3.982f,3.491f,5.258f),90,74);
                var door=motor.transform.position-field;
                Check(door.x>2.8f,"across both doors "+door);
                p.EquipSuit(overalls);
            }
        }
        if(v.sound is {revision:>0} stone)
        {
            var court=stone.oriel;
            Check(court!=default,"Oriel coordinates");
            if(court!=default)
            {
                var jacketId=p.Suit.id;
                p.EquipSuit(p.Catalog.suits.First(x=>FishingProfile.LimitFor(x)>p.SeaLevel-court.y+2).id);
                Dive(motor,court-o+Vector3.back*9,court-o);Call(session,"ChartSound",v);Physics.SyncTransforms();
                void PressSeal(int mark)
                {
                    var target=court+FarSound.Inscription[mark];
                    Dive(motor,target-o+new Vector3(.06f,.159f,-1.583f),target-o);
                    int focus=(int)Call(session,"QuayFocus",Get(peer,"Diver"),stone);
                    Check(focus==18+mark,"archive touch "+mark+" saw "+focus);
                    Set(peer,"NextDiveAction",0f);
                    Call(session,"PortOrder",1,peer,new CoopInput{slot=1,specimen=18+mark,revision=book.quayRevision});
                }
                long moneyIn=p.Balance;
                int originalCrowns=book.crowns;
                var wasCourt=book.royalCourt;
                PressSeal(5);Check(book.litany==0,"need observations first");
                PressSeal(0);PressSeal(1);
                other.ReadOriel(stone,2);
                Check(stone.scripts==7 && book.rubbings==3,"shared archive, individual copies");
                PressSeal(5);Check(book.litany==0,"guardian validation");
                book.crowns|=1;
                PressSeal(5);Check(book.litany==0,"Siren court still required");
                book.royalCourt=true;
                PressSeal(5);PressSeal(4);Check(book.litany==0,"wrong order resets");
                PressSeal(5);PressSeal(3);PressSeal(4);PressSeal(4);
                Check(book.litany==3 && p.Balance==moneyIn+1160,"shared order and single payment");
                Call(session,"ChartSound",v);
                VaultFrame("Oriel",court+new Vector3(-6,5.84f,-19),court+new Vector3(0,3.76f,-2),55);
                VaultFrame("Relief",court+new Vector3(6.37f,2.89f,-3.08f),court+FarSound.Inscription[1],48);
                VaultFrame("Seal",court+new Vector3(-.06f,2.62f,-7.51f),court+FarSound.Inscription[4],49);
                book.crowns=originalCrowns;book.royalCourt=wasCourt;
                p.EquipSuit(jacketId);
            }
        }
        if(v.sound is {revision:>0} sound)
        {
            var shaft=sound.throat;
            Check(shaft!=default && Seafloor.Height(shaft)<shaft.y-FarSound.Span,"pit clear of sea bed");
            if(shaft!=default)
            {
                var suitKey=p.Suit.id;
                Dive(motor,shaft-o+Vector3.up*4,shaft-o+Vector3.down);
                Call(session,"ChartSound",v);Physics.SyncTransforms();
                VaultFrame("Mouth",shaft+new Vector3(4,9,1),shaft+Vector3.down*5,78);
                var pit=Get(session,"chimes");
                p.EquipSuit(p.Catalog.suits.First(x=>FishingProfile.LimitFor(x)>380).id);
                long balanceBefore=p.Balance;
                void BreatheAt(int i)
                {
                    var target=shaft+FarSound.Rest(i);
                    var from=target+(i==6?new Vector3(.26f,1.66f,-.55f):Quaternion.Euler(0,i*60,0)*new Vector3(0,.39f,-1.367f));
                    Dive(motor,from-o,target-o);
                    Call(pit,"Show",motor.View.position,Time.time);
                    Physics.SyncTransforms();
                    int seen=(int)Call(session,"QuayFocus",Get(peer,"Diver"),sound);
                    Check(seen==24+i,"valve "+i+" saw "+seen);
                    Set(peer,"NextDiveAction",0f);
                    Call(session,"PortOrder",1,peer,new CoopInput{slot=1,specimen=i+24,revision=book.quayRevision});
                    if(i<6)Check(vit.OxygenNormalized>.99f && (book.sounding&(1<<i))!=0,"air supply "+i);
                    if(i==1)VaultFrame("AirStation",from,target,77);
                    if(i==6)VaultFrame("SunGlass",shaft+new Vector3(1.17f,-355.41f,-4.11f),target,57);
                }
                BreatheAt(6);
                Check(book.sounding==0,"no premature find");
                for(int i=0;i<6;i++)BreatheAt(i);
                BreatheAt(6);BreatheAt(6);
                Check(book.sounding==127 && p.Balance==balanceBefore+2300,"sun glass once");
                var downStart=shaft+Vector3.right*1.2f;
                Dive(motor,downStart-o+Vector3.up*2,downStart-o+Vector3.down*4);
                // Dive moves the eye. Begin a vertical swim without the previous aircraft's lateral momentum.
                motor.AcceptReplicaPose(motor.transform.position,Vector3.zero,0,null);
                motor.Current=motor.LegendFlow=Vector3.zero;
                for(int i=0;i<4810 && (motor.transform.position-shaft).y> -359.65f;i++)
                    motor.StepNetworkInput(Vector2.zero,-1,0,0,false,1f/30);
                for(int i=0;i<9;i++)motor.StepNetworkInput(Vector2.zero,-1,0,0,false,1f/30);
                Check(!ShaderUtil.ShaderHasError(Resources.Load<Shader>("Haven/ShaftMist")),"silt shader");
                Vector3 maximum=motor.transform.position-shaft;
                Check(maximum.y< -359.11f && maximum.y> -360.13f && Mathf.Abs(maximum.x-1.2f)<.12f,"finite descent "+maximum);
                var off=shaft+FarSound.Rest(5)-Vector3.forward;
                var winch=FarSound.Tow(off,shaft+Vector3.forward*164);
                Check(winch.y>off.y && SeaRangeTest(winch,shaft)<1,"pulled off shelf before rising");
                float SeaRangeTest(Vector3 a,Vector3 b)=>Vector3.ProjectOnPlane(a-b,Vector3.up).magnitude;
                for(int i=0;i<1680 && (motor.transform.position-shaft).y<5;i++)
                    motor.StepNetworkInput(Vector2.zero,1,0,0,false,1f/30);
                Check((motor.transform.position-shaft).y>4,"unobstructed centre lift "+(motor.transform.position-shaft));
                p.EquipSuit(suitKey);
                Dive(motor,view,TideVault.Wheel);
                Call(session,"ChartSound",v);
                Check(Get(session,"chimes")==null,"deep well released");
            }
        }
        Act(41);Check(!book.returnComputer,"no fitting at sea");
        Check(v.reef is {revision:>0},"reef located");
        if(v.reef is {revision:>0} rr)
        {
            var a=rr.origin;
            Debug.Log("HARP position "+a);
            bool Gate()=>Physics.SphereCast(a+new Vector3(0,1.38f,-3),.29f,Vector3.forward,out _,6,BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore);
            void Clean(int i,int revision)
            {
                Set(peer,"NextDiveAction",0f);
                Call(session,"WorkReef",1,peer,new CoopInput{slot=i,revision=revision});
            }
            void Approach(int i)
            {
                var target=rr.Target(i,Time.time);
                Dive(motor,target-o+new Vector3(.13f,.78f,-1.55f),target-o);
                Call(session,"UpdateReef",v);
            }
            Clean(0,rr.revision);
            Check(b.litter==0 && rr.landed==0 && !rr.Advance(1,true),"no distant pickup or unattended growth");
            Approach(0);
            Check(Gate(),"unbroken stone blocks arch");
            VaultFrame("Snag",rr.Target(0,0)+new Vector3(1.07f,.74f,-1.67f),rr.Target(0,0),59);
            Clean(0,rr.revision);
            Check(b.litter==1 && rr.landed==0,"net recovered but not delivered");
            Dive(motor,view,TideVault.Wheel);
            Call(session,"UpdateReef",v);
            Check(b.litter==0 && rr.landed==0,"strayed carrier returns litter");
            for(int i=0;i<3;i++)
            {
                Approach(i);
                int seen=rr.revision;
                Clean(i,seen-1);Check(b.litter==0,"stale pickup "+i);
                Clean(i,seen);
                Check(b.litter==i+1,"pickup "+i);
                Approach(3);
                Clean(3,rr.revision);
                int rev=rr.revision;
                Clean(3,rev);
                Check(rr.revision==rev && rr.landed==(2<<i)-1 && b.litter==0,"delivered exactly once "+i);
            }
            Check(rr.Stage(0)==1 && rr.Stage(1)==1 && !rr.Recover(2),"no instant growth or second payment");
            Approach(4);Clean(4,rr.revision);
            Check(rr.tended==1 && rr.Stage(0)==2 && rr.Stage(1)==1 && !rr.Tend(0),"pruning advances fan once");
            Approach(5);Clean(5,rr.revision);
            Check(rr.tended==3,"second colony brushed");
            Dive(motor,a-o+new Vector3(0,1.42f,-2.57f),a-o+Vector3.up);
            for(int n=0;n<56;n++)rr.Advance(1,false);
            Call(session,"UpdateReef",v);
            Check(rr.Warning && !rr.fractured && Gate(),"tremor held around diver");
            Approach(3);
            Physics.SyncTransforms();
            Check(rr.fractured && !Gate(),"fault opens an empty lane");
            for(int n=0;n<120;n++)rr.Advance(1,true);
            Check(rr.Stage(0)==3 && rr.Stage(1)==3 && rr.age==160,"two mature colonies bounded");
            var garden=Get(session,"reefView");
            foreach(var bed in (Transform[])Get(garden,"beds"))bed.localScale=Vector3.one*.99f;
            Call(garden,"Refresh",rr,0,Time.time+8,motor.View);
            VaultFrame("Harp",a+new Vector3(0,2.3f,-10.74f),a+Vector3.up*1.18f,64);
            VaultFrame("Flutes",rr.Target(5,0)+new Vector3(-.58f,.86f,-2.12f),rr.Target(5,0),54);
            VaultFrame("Fans",rr.Target(4,0)+new Vector3(.24f,.93f,-2.28f),rr.Target(4,0)+Vector3.up*.48f,55);
            Approach(6);Clean(6,rr.revision);
            Check(book.reefRead && book.reefSeed==v.seed,"discovery beyond opened route");
            var test=JsonUtility.FromJson<HarpReef>(JsonUtility.ToJson(rr));
            Check(test.fractured && test.landed==7 && test.origin==a && test.Stage(1)==3,"reef round trip");
        }
        motor.SetNetworkState(false,true,0);
        Call(session,"DockAt",peer,peer);
        Move(new Vector3(0,book.Plan.floor,-3));
        // Simulate a partial discovery restored from an older chart.
        void CopyTracing(int edition)
        {
            Set(m,"orderAt",0f);
            Call(session,"HarborOrder",1,peer,new CoopInput{slot=41,specimen=1,revision=edition});
        }
        book.returnPlan=false;
        book.petrelSeed=v.seed^4;
        CopyTracing(v.revision);
        Check(!book.returnPlan,"other world cannot trace");
        book.petrelSeed=v.seed;
        CopyTracing(v.revision-1);
        Check(!book.returnPlan,"changed chart refuses old tracing");
        CopyTracing(v.revision);CopyTracing(v.revision);
        Check(book.returnPlan && !book.returnComputer,"tracing learns without installing");
        Act(41);Act(41);
        Check(book.returnComputer,"home installation is idempotent");
        book.returnPlan=false;
        Check(p.Harbor.returnPlan && p.Harbor.returnComputer,"old installed gauge restores known plan");
        var loaded=JsonUtility.FromJson<HarborLog>(JsonUtility.ToJson(book));
        Check(loaded.petrel.open && loaded.Charted(v) && loaded.returnComputer && loaded.petrel.Read()==v.Read(true),"round trip");
        foreach(string shader in new[]{"Saltglass","VaultFoam","VaultWater","Apparition"})
            Check(!ShaderUtil.ShaderHasError(Resources.Load<Shader>("Haven/"+shader)),"compiled shader "+shader);
        var survey=v.survey;
        Check(survey!=null && survey.marks.Length==6 && survey.heater,"survey around the shelf");
        if(survey!=null)
        {
            Act(42);
            Check(book.coil,"detector unlocked by fitted plan");
            Call(session,"LeavePier",Call(session,"CrewFor",0));
            Call(session,"SetSail",peer);
            Call(session,"ShowPlots",false);
            if(bag.SelectedIndex>=0)bag.ToggleSlot(bag.SelectedIndex);
            var area=survey.spring;
            if(survey.heater)
            {
                var hp=motor.GetComponent<PlayerHealth>();
                hp.ApplyNetworkState(70);
                Dive(motor,area-o+new Vector3(0,1.84f,-2.86f),area-o+Vector3.up);
                var actual=Get(peer,"Diver");
                var partition=new GameObject("Spring test bulkhead").AddComponent<BoxCollider>();
                partition.size=new Vector3(1.25f,.9f,.09f);
                partition.transform.position=area+new Vector3(0,2.12f,-.49f);
                Physics.SyncTransforms();
                Call(session,"SpringBath",actual,m,survey);
                Check(hp.CurrentHealth==70 && book.springVisit==0,"warm seep cannot cross a bulkhead");
                partition.enabled=false;
                Physics.SyncTransforms();
                for(int k=0;k<9;k++)Call(session,"SpringBath",actual,m,survey);
                Check(hp.CurrentHealth==79 && vit.Oxygen==31,"warm ring recovery capped independently of air");
                var visit=book.springVisit;
                Set(m,"restTicks",0);
                Set(m,"restVisit",0L);
                Call(session,"SpringBath",actual,m,survey);
                Check(visit>0 && book.springVisit==visit && hp.CurrentHealth==79 && book.ForNetwork(false).springVisit==0,
                    "fresh peer cannot repeat a spring visit and bystanders see no timestamp");
                var rest=typeof(CoopSession).GetMethod("RestSeconds",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
                int Seconds(long clock)=>(int)rest.Invoke(null,new object[]{book,clock});
                Check(Seconds(visit-1)==0 && Seconds(visit)==45 && Seconds(visit+44999)==1 && Seconds(visit+45000)==0,
                    "spring visit resets after 45 seconds and handles clock rollback");
                VaultFrame("Spring",area+new Vector3(.77f,1.68f,-3.75f),area+Vector3.up*.98f,55);
                Dive(motor,area-o+new Vector3(0,2.41f,-.97f),area-o+Vector3.up);
                Call(session,"SpringBath",actual,m,survey);
                Check(hp.CurrentHealth==76,"marked hot core damages");
                partition.enabled=true;
                Physics.SyncTransforms();
                Call(session,"SpringBath",actual,m,survey);
                Check(hp.CurrentHealth==76,"sealed hot core cannot scald through a bulkhead");
                partition.enabled=false;
                UnityEngine.Object.Destroy(partition.gameObject);
            }
            var hostDiver=Get(peer,"Diver");
            Act(49);
            Check(b.staging,"reserve preparation");
            bool suitable=false;
            var spot=Vector3.zero;
            for(int j=0;j<24 && !suitable;j++)
            {
                var target=o+new Vector3((j%6-3)*.78f,0,-8.1f-j/6);
                target.y=Seafloor.Height(target);
                Dive(motor,target-o+new Vector3(0,1.46f,-1.6f),target-o);
                vit.ApplyNetworkState(94,p.SeaLevel-motor.View.position.y);
                var args=new object[]{hostDiver,Vector3.zero};
                suitable=(bool)Call(session,"CacheFloor",args);
                spot=(Vector3)args[1];
            }
            Check(suitable,"cache placement on clear sand");
            if(suitable)
            {
                string Place(int ticket)=>(string)Call(session,"LeavePart",1,hostDiver,ticket);
                var sample=new RecoveredPart{ticket=9500,part=0,grade=100};
                book.haul.Add(sample);
                Place(9500);
                Check(b.watch==null,"no perfect delivery on the line");
                sample.grade=77;
                Place(9499);
                Check(b.watch==null,"no stale rack reservation");
                string started=Place(9500);
                Check(b.watch is {ticket:9500},"mason starts with exact rack ticket "+started);
                if(b.watch is {ticket:9500} crab)
                {
                    var start=crab.start;
                    Call(session,"TendMidden",b,crab,start+1);
                    Check(crab.brushAt==0,"nearby diver prevents theft");
                    Dive(motor,spot-o+new Vector3(0,1.37f,-5.32f),spot-o);
                    vit.ApplyNetworkState(94,6);
                    Call(session,"TendMidden",b,crab,start+2);
                    Call(session,"TendMidden",b,crab,start+31);
                    Check(crab.reveal==0 && crab.brushAt>0,"30 second unobserved grace");
                    Call(session,"TendMidden",b,crab,start+33);
                    Check(crab.reveal>0 && book.haul.Count==1 && book.haul[0]==sample,"crab takes the same part");
                    Call(session,"DrawWatch",crab,p.Boat,crab.reveal+14);
                    var shell=(Transform)Get(session,"carapace");
                    var camSpot=shell.position+shell.forward*.89f+Vector3.up*.81f-shell.right*.716f;
                    VaultFrame("Mason",camSpot,shell.position+Vector3.up*.2f,48);
                    Call(session,"TendMidden",b,crab,crab.reveal+21);
                    Check(crab.nested,"collector released cargo");
                    Call(session,"DrawWatch",crab,p.Boat,crab.reveal+21);
                    VaultFrame("Nest",crab.escape+new Vector3(.94f,1.34f,-1.65f),crab.escape,57);
                    var tile=crab.escape+Vector3.up*.14f-Vector3.forward*.264f;
                    Dive(motor,tile-o+new Vector3(0,1.34f,-.9f),tile-o);
                    Set(peer,"NextDiveAction",0f);
                    Check((bool)Call(session,"CanRecoverPart",crab,hostDiver),"nest visual and physical reach");
                    Call(session,"HandleHitch",1,peer,new CoopInput{revision=crab.version,slot=3});
                    Call(session,"HandleHitch",1,peer,new CoopInput{revision=crab.version,slot=3});
                    Check(b.watch==null && book.haul.Single()==sample && (book.watches&128)!=0,"nest recovery without duplication");
                    b.watch=crab;crab.finish=Time.time-.1f;
                    Call(session,"TendMidden",b,crab,Time.time);
                    Check(b.watch==null && book.haul.Single()==sample,"expired line returns the ticket");
                    Set(session,"watchProbe",0f);
                    Call(session,"EndWatchView",true);
                }
                book.haul.Remove(sample);
                Dive(motor,spot-o+new Vector3(0,1.45f,-1.6f),spot-o);
                void UseBottle(int code,int revision)
                {
                    Set(peer,"NextDiveAction",0f);
                    Call(session,"UseReserve",1,peer,new CoopInput{slot=code,revision=revision});
                }
                vit.ApplyNetworkState(69,6);
                UseBottle(0,b.canRevision);
                Check(b.reserve==0 && vit.Oxygen==69,"reserve threshold");
                vit.ApplyNetworkState(94,6);
                UseBottle(0,b.canRevision);
                Check(b.reserve==40 && vit.Oxygen==54 && !b.staging,"air transferred once from diver");
                Call(session,"ShowReserves");
                VaultFrame("Bottle",spot+new Vector3(.34f,.52f,-.86f),spot+Vector3.up*.243f,49);
                Dive(motor,spot-o+new Vector3(0,1.73f,-1.15f),spot-o+Vector3.up*.397f);
                vit.ApplyNetworkState(vit.MaximumOxygen-4,6);
                int prior=b.canRevision;
                UseBottle(1,prior);UseBottle(1,prior);
                Check(b.reserve==36 && vit.Oxygen==vit.MaximumOxygen,"partial refill bounded by tank");
                vit.ApplyNetworkState(16,6);
                UseBottle(1,prior);
                Check(b.reserve==36 && vit.Oxygen==16,"stale withdrawal rejected");
                UseBottle(1,b.canRevision);
                Check(b.reserve==16 && vit.Oxygen==36,"draw capped per use");
                UseBottle(1,b.canRevision);
                Call(session,"ShowReserves");
                Check(b.reserve==0 && vit.Oxygen==52 && ((IDictionary)Get(session,"canisters")).Count==0,"empty cache removed");
            }
            var cab=book.Cabinet;
            void Shelf(int i)
            {
                Set(peer,"NextDiveAction",0f);
                Call(session,"CollectCurio",1,peer,new CoopInput{slot=i,revision=survey.pass});
            }
            Shelf(0);
            Check(cab.bones==0,"no pickup by distance");
            foreach(int i in new[]{2,5,1,0,3,4})
            {
                var at=PetrelCabinet.Spot(survey,i);
                var from=at+new Vector3(0,.81f,-1.33f);
                Dive(motor,from-o,at-o);
                Call(session,"UpdateTideVault");
                if(i==0 || i==4)VaultFrame(i==0?"Skull":"Glass",at+new Vector3(.16f,.36f,-.42f),at,45);
                int rev=cab.revision;
                Shelf(i);Shelf(i);
                Check(cab.revision==rev+1 && !cab.Visible(v,i),"one curio "+i);
            }
            Check(cab.bones==7 && cab.CanFit(1) && !cab.CanFit(2),"out-of-order skeleton, material counts");
            void Dig(int i,int stage)
            {
                Call(session,"SurveyWork",1,peer,new CoopInput{slot=i,specimen=stage,revision=survey.pass});
            }
            for(int i=0;i<3;i++)
            {
                var target=survey.marks[i];
                var pos=target+new Vector3(0,1.17f,-1.28f);
                Dive(motor,pos-o,target-o);
                Call(session,"UpdateTideVault");
                int choice=survey.Signal(motor.View,school,false,false,out var force);
                Check(choice==i && force>.49f,"detector pulse "+i+" signal "+force);
                if(i==0)
                {
                    var visuals=motor.GetComponent<FirstPersonBodyVisuals>();
                    foreach(var r in motor.GetComponentsInChildren<Renderer>(true))r.forceRenderingOff=false;
                    Call(visuals,"LateUpdate");
                    visuals.Sweep(true,force);
                    Set(visuals,"needle",force);
                    Set(visuals,"swing",1f);
                    Call(visuals,"CoilPose",pos,motor.View.rotation,false);
                    foreach(var r in (Renderer[])Get(visuals,"suitRenderers"))
                        if(r.name=="Hood")r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                    VaultFrame("Coil",pos,target,68);
                    visuals.Sweep(true,force,true);
                    Call(visuals,"CoilPose",pos,motor.View.rotation,false);
                    VaultFrame("Starling",pos,target,68);
                    var focused=new PetrelSurvey{marks=new Vector3[6],depleted=62};
                    focused.marks[0]=pos+motor.View.forward*3+motor.View.right*2.24f;
                    Check(focused.Signal(motor.View,school,true,true,out _,2,true)<0,"Starling rejects oblique signal");
                    focused.marks[0]=target;
                    Check(focused.Signal(motor.View,school,true,true,out _,2,true)==0,"Starling accepts straight signal");
                    visuals.Sweep(true,force,false);
                    foreach(var r in motor.GetComponentsInChildren<Renderer>(true))r.forceRenderingOff=true;
                    Call(visuals,"CoilPose",pos,motor.View.rotation,true);
                    VaultFrame("Valve",target+new Vector3(.23f,.28f,-.32f),target+Vector3.up*.05f,58);
                }
                // The close-up render moves the actual gameplay camera and
                // advances the first-person rig. Reacquire the detector point
                // before sending any input, just as on the following marks.
                Dive(motor,pos-o,survey.PickupPoint(i)-o);
                Dig(i,1);Dig(i,2);
                Check(survey.Live(i),"instant request blocked "+i);
                Dig(i,0);
                Set(m,"started",Time.time-1.2f);
                Dig(i,2);
                Check(survey.Live(i),"cancelled hold blocked "+i);
                Dig(i,1);
                var delta=survey.PickupPoint(i)-motor.View.position;
                var ready=typeof(CoopSession).GetMethod("SweepReady",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
                Check((int)Get(m,"dig")==i,$"authoritative detector hold {i} wet {vit.HeadUnderwater} ready {ready.Invoke(null,new[]{hostDiver})} reach {p.CanReach(survey.PickupPoint(i))} alignment {Vector3.Dot(delta.normalized,motor.View.forward)} blocked {school.Obstructed(motor.View,delta)}");
                Set(m,"started",Time.time-1.2f);
                Dig(i,2);Dig(i,2);
                Check(!survey.Live(i) && book.haul.Count==i+1,$"single recovery {i} live {survey.Live(i)} parts {book.haul.Count}");
                Check(survey.Signal(motor.View,school,false,false,out _)!=i,"no signal after pickup "+i);
            }
            motor.SetNetworkState(false,true,0);
            Call(session,"DockAt",peer,peer);
            Call(session,"ShowPlots",true);
            Move(new Vector3(0,book.Plan.floor,-3));
            void Cabinet(int op,int item,int rev)
            {
                Set(m,"orderAt",0f);
                Call(session,"HarborOrder",1,peer,new CoopInput{slot=op,specimen=item,revision=rev});
            }
            Cabinet(47,2,cab.revision);
            Cabinet(47,0,cab.revision);
            Cabinet(47,1,cab.revision);
            int complete=cab.revision;
            Cabinet(47,1,cab.revision);
            Check(cab.installed==7 && cab.revision==complete,"three mounted only once");
            Cabinet(48,2,cab.revision);
            Check(cab.pattern==0,"not enough opal");
            var collection=new PetrelCabinet{green=3,opal=3,amber=3};
            var designs=new System.Collections.Generic.HashSet<int>();
            int[] legacy={21,16,3,20};
            for(int n=1;n<=PetrelCabinet.Patterns.Length;n++)
            {
                int code=0;
                bool wrap=true;
                for(int place=2;place>=0;place--)
                {
                    int trial=n;
                    for(int j=0;j<3;j++)trial=PetrelCabinet.Recut(trial,place);
                    wrap&=trial==n;
                    code=code*3+PetrelCabinet.ColorAt(n,place);
                }
                int glassRevision=collection.revision;
                Check(wrap && designs.Add(code) && (n>4 || code==legacy[n-1]) &&
                    collection.Arrange(n,glassRevision) && !collection.Arrange(0,glassRevision) &&
                    collection.Available(0)+collection.Available(1)+collection.Available(2)==6 &&
                    JsonUtility.FromJson<PetrelCabinet>(JsonUtility.ToJson(collection)).pattern==n,"distinct reversible inlay "+n);
            }
            Check(designs.Count==27 && !collection.Arrange(28,collection.revision) &&
                collection.Arrange(0,collection.revision) && collection.Available(2)==3,"remove custom glass without loss");
            Cabinet(48,1,cab.revision);
            Check(cab.pattern==1 && cab.Available(0)==0,"set glass");
            Cabinet(48,0,cab.revision);
            Check(cab.pattern==0 && cab.Available(0)==1,"glass removable without loss");
            Cabinet(48,1,cab.revision);
            Call(session,"BuildHome",b);
            if(book.haul.Count>=2)
            {
                int ticket=book.haul[0].ticket;
                void Fit()
                {
                    Set(m,"orderAt",0f);
                    Call(session,"HarborOrder",1,peer,new CoopInput{slot=44,revision=ticket});
                }
                Fit();Fit();
                Check(book.haul.Count==2 && book.longCoil,"one material spent once");
                if(book.haul.Count>=2)
                {
                    int first=book.haul[0].ticket;
                    Cabinet(50,0,first);Cabinet(50,0,first);
                    Check(p.Expedition.scooter && book.battery==90 && book.haul.Count==1,"build scooter once");
                    Cabinet(51,0,book.haul[0].ticket);
                    Check(book.jacket && book.cartridge && book.haul.Count==0,"fit single charge");
                    EquipmentIcon();
                    int location=bag.Slots.ToList().FindIndex(slot=>!slot.IsEmpty && slot.Item.IsScooter);
                    Check(location>=0 && ItemDefinition.Scooter.Permanent && !bag.ReconcileWeapons(p.Expedition.knife,p.Expedition.spear,true),"permanent slot, idempotent load");
                    if(location>=0)
                    {
                        bag.SwapSlots(location,1);
                        bag.ToggleSlot(1);
                        Call(session,"LeavePier",Call(session,"CrewFor",0));
                        Call(session,"SetSail",peer);
                        Call(session,"ShowPlots",false);
                        var pos=survey.marks[0]+new Vector3(0,2.75f,-1.28f);
                        Dive(motor,pos-o,pos-o+Vector3.forward);
                        var visuals=motor.GetComponent<FirstPersonBodyVisuals>();
                        foreach(var r in motor.GetComponentsInChildren<Renderer>(true))r.forceRenderingOff=false;
                        Call(visuals,"LateUpdate");
                        visuals.DisplayHeld(ItemDefinition.Scooter);
                        Set(visuals,"scooterDraw",1f);
                        Call(session,"UpdatePropulsion");
                        Call(visuals,"ScooterPose",pos,motor.View.rotation,false);
                        VaultFrame("Pod",pos,pos+Vector3.forward,70);
                        foreach(var r in motor.GetComponentsInChildren<Renderer>(true))r.forceRenderingOff=true;
                        Check(motor.PoweredGrip && motor.AuxiliaryStroke(Vector3.forward,1,.1f).z>.2f,"forward scooter stroke");
                        Check(motor.AuxiliaryStroke(Vector3.forward,0,.1f)==Vector3.zero && motor.AuxiliaryStroke(Vector3.forward,-1,.1f)==Vector3.zero,"release and reverse unpowered");
                        motor.Hooked=true;
                        Check(motor.AuxiliaryStroke(Vector3.forward,1,.1f)==Vector3.zero,"rescue overrides motor");
                        motor.Hooked=false;
                        motor.PoweredStroke=90;
                        Call(session,"PropulsionFor",1,peer);
                        Check(!motor.PoweredGrip && book.battery==0,"battery depleted");
                        Cabinet(52,0,0);Check(book.battery==0,"no recharge at sea");
                        void Wing(int option,int stale=0)=>Call(session,"OpenFoil",1,peer,new CoopInput{slot=option,revision=b.wingRevision+stale});
                        Wing(1);
                        Check(!b.flying && !motor.SailOpen,"cannot carry a scooter with the wing");
                        bag.ToggleSlot(1);
                        Wing(1,-1);Wing(-2);
                        Check(!b.flying,"stale and invalid wing commands");
                        Wing(1);
                        Check(motor.Soaring && b.flying,"wing deployed at depth");
                        var plunge=Thermocline.Cruise(Vector3.forward,pos,0,0,0,1);
                        var flare=Thermocline.Cruise(Vector3.forward,pos,0,0,0,-1);
                        Check(plunge.z>flare.z && plunge.y<flare.y,"convert descent into speed");
                        var cross=Thermocline.Cruise(Vector3.forward,pos,0,0,1,0);
                        var cargo=Thermocline.Cruise(Vector3.forward,pos,0,.4f,1,0);
                        Check(cargo.x<cross.x && cargo.y<=cross.y,"pack limits turn rate");
                        Check(Thermocline.Sample(new Vector3(0,-6,0),0).x>0 && Thermocline.Sample(new Vector3(0,-18,0),0).x<0 &&
                            Thermocline.Cruise(Vector3.forward,new Vector3(7.14f,-14,0),0,0,0,0).y>0,"opposing layers and a rising plume");
                        visuals.WingPose(true,.46f,1);
                        var foil=(Transform)Get(visuals,"hydroplane");
                        if(foil)
                        {
                            VaultFrame("Wing",motor.View.position,motor.View.position+motor.View.forward,69);
                            var mountBefore=foil.parent;
                            foil.SetParent(null,true);
                            VaultFrame("Plane",foil.position+new Vector3(.418f,1.734f,-1.124f),foil.position,51);
                            foil.SetParent(mountBefore,true);
                        }
                        Check(foil && foil.gameObject.activeInHierarchy,"wing visible");
                        motor.Hooked=true;Call(session,"PropulsionFor",1,peer);motor.Hooked=false;
                        Check(!b.flying && !motor.SailOpen,"rescue overrides wing");
                        visuals.WingPose(false,0,1);
                        void Tab(int slot,int revision=0)=>Call(session,"PullTab",1,peer,new CoopInput{slot=slot,revision=revision});
                        var blocker=new GameObject("Overhead test");
                        blocker.transform.position=pos+Vector3.up*.81f;
                        blocker.AddComponent<BoxCollider>().size=new Vector3(3,.19f,3);
                        Physics.SyncTransforms();
                        Tab(1);Set(m,"pullingTab",Time.time-.78f);Tab(2);
                        Check(book.cartridge && !b.lifting && !motor.ClearAbove(1.3f),"no inflation under ceiling");
                        blocker.SetActive(false);Physics.SyncTransforms();
                        sea.packIce=new Vector3(motor.View.position.x,14,motor.View.position.z-7);
                        Tab(1);Set(m,"pullingTab",Time.time-.78f);Tab(2);
                        Check(book.cartridge && !b.lifting && !motor.ClearAbove(1.3f),"ice preserves the cartridge");
                        var oldWeather=sea.ClimateOverrides;
                        sea.ClimateOverrides=68;
                        motor.SetRescue(p.Boat,1,0,true);
                        Call(session,"SimulatePackIce");
                        Check(sea.packIce==default && motor.Pulling,"emergency pull clears ice");
                        motor.SetRescue(p.Boat,0,0,false);
                        sea.ClimateOverrides=oldWeather;
                        sea.packIce=default;
                        Tab(1);Tab(2);
                        Check(book.cartridge && !b.lifting,"short pull ignored");
                        Set(m,"pullingTab",Mathf.Max(0,Time.time-.75f));Tab(2);Tab(2);
                        Call(session,"PropulsionFor",1,peer);
                        Check(!book.cartridge && b.lifting && motor.AuxiliaryStroke(Vector3.forward,0,.1f).y>.1f,"deliberate pull produces buoyancy once");
                        Tab(0);Check(b.lifting,"old vent request ignored");
                        Tab(0,b.jacketRevision);Check(!b.lifting && !motor.LifeVest,"manual vent");
                        b.lifting=true;Set(m,"ventAt",Time.time+12);
                        blocker.SetActive(true);Physics.SyncTransforms();
                        Call(session,"PropulsionFor",1,peer);
                        Check(!b.lifting && !motor.LifeVest,"automatic overhead vent");
                        Destroy(blocker);
                        Check(ItemDefinition.Scooter.Icon,"inventory icon from actual mesh");
                        var mine=v.gannet;
                        Check(mine!=null && mine.revision>0,"mine survey");
                        if(mine is {revision:>0})
                        {
                            var junction=mine.crossing;
                            Debug.Log("GANNET "+junction+" level "+p.SeaLevel+" max "+p.DepthLimit);
                            void SwimTo(Vector3 eye,Vector3 target)=>Dive(motor,junction-o+eye,junction-o+target);
                            SwimTo(GannetCut.Mouth,Vector3.up*1.74f);
                            Call(session,"UpdateMine",v);
                            Physics.SyncTransforms();
                            bool Clear(Vector3 start,Vector3 stop)
                            {
                                var ray=stop-start;
                                if(!Physics.SphereCast(junction+start,.42f,ray.normalized,out var wall,ray.magnitude,BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore))return true;
                                Debug.Log("GANNET blocked "+wall.collider.name+" at "+(wall.point-junction));
                                return false;
                            }
                            foreach(float offset in new[]{-.59f,.59f})
                            {
                                Vector3 path=new(offset,1.57f,0);
                                Vector3 path2=new(0,1.57f,offset);
                                Check(Clear(path-Vector3.forward*14,path),"mine swim lane "+offset);
                                Check(Clear(path2-Vector3.right*14,path2+Vector3.right*8),"return lane "+offset);
                            }
                            Check(!Clear(Vector3.up*1.57f,Vector3.up*1.57f+Vector3.forward*5),"collapsed passage closed");
                            Check(Clear(Vector3.up*1.71f,Vector3.up*1.71f+Vector3.forward*1.13f),"approach to brake clear");
                            VaultFrame("Gannet",junction+new Vector3(.74f,2.17f,-16.21f),junction+Vector3.up*1.82f,62);
                            VaultFrame("GannetCliff",junction+new Vector3(6,4,-23),junction+new Vector3(0,2,-7),69);
                            VaultFrame("GannetWest",junction+new Vector3(-22,3.86f,-4.85f),junction+new Vector3(-9,1.87f,0),68);
                            VaultFrame("Switch",junction+new Vector3(.05f,1.71f,-4.78f),junction+new Vector3(0,1.62f,1.16f),68);
                            bool Navigate(Vector3 target)
                            {
                                for(int i=0;i<330;i++)
                                {
                                    var delta=junction+target-motor.View.position;
                                    if(delta.sqrMagnitude<.35f)return true;
                                    float yaw=Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg;
                                    motor.StepNetworkInput(Vector2.up,Mathf.Clamp(delta.y,-.35f,.35f),yaw,0,false,1f/30);
                                }
                                Debug.Log("GANNET stopped at "+(motor.View.position-junction)+" goal "+target+" swimming "+motor.IsSwimming);
                                return false;
                            }
                            SwimTo(new Vector3(0,2.32f,-13.81f),Vector3.up*2.32f);
                            Check(Navigate(Vector3.up*2.32f),"character controller traverses mine");
                            Check(Navigate(new Vector3(7.4f,2.32f,0)),"character turns into cart chamber");
                            Check(Navigate(new Vector3(-13.94f,2.32f,0)),"player exits via cross track");
                            SwimTo(new Vector3(0,2.05f,-7),GannetCut.Mouth);
                            string pathOut=DiveReturn.Read(motor,vit,p,school,v);
                            Check(pathOut!=null && pathOut.Contains("South exit") && pathOut.Contains("swim straight"),"shorter air route south "+pathOut);
                            var southGate=new GameObject("Test south collapse").AddComponent<BoxCollider>();
                            southGate.size=new Vector3(4.42f,4.4f,.18f);
                            southGate.transform.position=junction+new Vector3(0,1.85f,-10.4f);
                            Physics.SyncTransforms();
                            pathOut=DiveReturn.Read(motor,vit,p,school,v);
                            Check(pathOut!=null && pathOut.Contains("Junction") && pathOut.Contains("turn around"),"detour past the valve "+pathOut);
                            var westGate=new GameObject("Test west collapse").AddComponent<BoxCollider>();
                            westGate.size=new Vector3(.18f,4.4f,4.42f);
                            westGate.transform.position=junction+new Vector3(-10.4f,1.85f,0);
                            Physics.SyncTransforms();
                            Check(DiveReturn.Read(motor,vit,p,school,v)?.Contains("uncertain")==true,"no false ascent through the tunnel roof");
                            southGate.enabled=westGate.enabled=false;
                            Destroy(southGate.gameObject);Destroy(westGate.gameObject);
                            SwimTo(new Vector3(7.2f,2.05f,0),GannetCut.Out);
                            pathOut=DiveReturn.Read(motor,vit,p,school,v);
                            Check(pathOut!=null && pathOut.Contains("West exit") && pathOut.Contains("air"),"clear west route from cart "+pathOut);
                            void Work(int slot,int revision)
                            {
                                Set(peer,"NextDiveAction",0f);
                                Call(session,"WorkMine",1,peer,new CoopInput{slot=slot,revision=revision});
                            }
                            int revision=mine.revision;
                            Work(0,revision);
                            Check(mine.stage==0,"no brake release from exit");
                            SwimTo(new Vector3(.11f,1.72f,-.47f),mine.Find-junction);
                            Check(!motor.ClearAbove(4),"roof prevents assisted ascent");
                            Work(0,revision);Work(0,revision);
                            Check(mine.stage==1 && mine.revision==revision+1,"one brake release");
                            SwimTo(new Vector3(7.71f,1.93f,.34f),mine.Find-junction);
                            Call(session,"UpdateMine",v);
                            Check(((Transform)Get(Get(Get(session,"cut"),"camera"),"body")).gameObject.activeInHierarchy,
                                "visible Gannet camera by the rail");
                            VaultFrame("GannetLens",junction+new Vector3(7.059f,.62f,-.071f),junction+CoopSession.GannetLens,51);
                            VaultFrame("GannetRoom",junction+new Vector3(5.833f,1.31f,.531f),junction+new Vector3(8.241f,.623f,-.142f),57);
                            Negative(junction,true);
                            TryLens(1,junction-o+CoopSession.GannetLens,junction-o+new Vector3(6.83f,1.11f,.07f));
                            Check(other.Harbor.recoveredFilm==0 && book.recoveredFilm==3 && book.morrowRecords==7,
                                "independent film and unchanged Morrow puzzle");
                            VaultFrame("Cart",junction+new Vector3(6.72f,1.94f,.87f),junction+GannetCut.Cart+Vector3.up,59);
                            Work(1,mine.revision);
                            Check(b.carryingPump && motor.HaulingRam,"ram is carried");
                            Set(session,"steam",lobby);
                            guest.gameObject.SetActive(true);
                            players[2]=helper;
                            var friendCard=(CoopSession.Berth)Get(Get(helper,"Harbor"),"card");
                            ((IDictionary)Get(session,"berths"))[2]=friendCard;
                            motor.transform.rotation=Quaternion.Euler(0,90,0);
                            SwimTo(new Vector3(3.5f,1.73f,.34f),new Vector3(6.5f,1.45f,.34f));
                            guest.transform.rotation=Quaternion.Euler(0,-105,0);
                            var bar=FirstPersonBodyVisuals.RamCenter(motor.View)+motor.View.forward*.196f;
                            Dive(guest,bar-o+new Vector3(.54f,.17f,.24f),bar-o);
                            other.AtHarbor=false;
                            void Assist(int action,int rev)
                            {
                                Set(helper,"NextDiveAction",0f);
                                Call(session,"WorkMine",2,helper,new CoopInput{slot=action,revision=rev});
                            }
                            int claim=mine.revision;
                            Assist(1,claim-1);Assist(1,claim);
                            Check(b.carryingPump && !friendCard.carryingPump && !friendCard.supportsPump,"second grip cannot claim the item");
                            Assist(5,claim-1);
                            Check(!motor.BracedRam,"stale assist refused");
                            Assist(5,claim);
                            Check(motor.BracedRam && guest.HaulingRam && friendCard.supportsPump,"buddy braces the orange grip");
                            Call(session,"UpdateMine",v);
                            foreach(var human in new[]{motor,guest})
                            {
                                foreach(var r in human.GetComponentsInChildren<Renderer>(true))r.forceRenderingOff=false;
                                ReviewDiver(human);
                            }
                            var load=(Transform)Get(motor.GetComponent<FirstPersonBodyVisuals>(),"pump");
                            Check(load && load.gameObject.activeSelf && Vector3.Distance(load.position,bar)<.36f,"hand held cylinder");
                            VaultFrame("Carry",bar+new Vector3(-.07f,.34f,-1.39f),bar,56);
                            foreach(var human in new[]{motor,guest})foreach(var r in human.GetComponentsInChildren<Renderer>(true))r.forceRenderingOff=true;
                            Dive(guest,junction-o+Vector3.up*1.57f,bar-o);
                            Call(session,"UpdateMine",v);
                            Check(!guest.HaulingRam && motor.HaulingRam && !motor.BracedRam,"release off target without loss");
                            players.Remove(2);((IDictionary)Get(session,"berths")).Remove(2);
                            Destroy(guest.gameObject);
                            Set(session,"steam",previous);
                            SwimTo(new Vector3(3,1.64f,0),Vector3.up*1.64f);
                            Work(4,mine.revision);
                            Check(mine.stage==2 && !b.carryingPump && mine.drop.y>0,"set down on dry rail shoulder");
                            SwimTo(mine.drop+new Vector3(-1.03f,1.37f,0),mine.Find-junction);
                            Work(2,mine.revision);
                            Check(b.carryingPump,"recover dropped ram");
                            SwimTo(new Vector3(-13.6f,1.71f,0),Vector3.up*1.72f);
                            Call(session,"UpdateMine",v);Call(session,"UpdateMine",v);
                            var shoe=junction+GannetCut.LeftSaddle;
                            VaultFrame("Saddle",shoe+new Vector3(-1.3f,1.02f,-.62f),shoe+Vector3.up*.53f,54);
                            Check(mine.stage==3 && mine.deliveredLeft && !b.carryingPump && book.haul.Count==1 && !motor.HaulingRam,"deliver at second exit once");
                        }
                        motor.SetNetworkState(false,true,0);
                        Call(session,"DockAt",peer,peer);Call(session,"ShowPlots",true);
                        Move(new Vector3(0,book.Plan.floor,-3));
                        Cabinet(52,0,0);Check(book.battery==90,"docked recharge");
                    }
                }
            }
        }
        Call(session,"OpenChapter",3,0);
        var panel=(UnityEngine.UIElements.VisualElement)Get(session,"ledger");
        BeginUI(FindObjectsByType<UnityEngine.UIElements.UIDocument>().First(x=>x.rootVisualElement==panel ||
            x.rootVisualElement.Contains(panel)).rootVisualElement);
        Call(session,"CurioPreview",b,-1);
        for(int i=0;i<16;i++)yield return null;
        EndUI("Fossil");
        var beforeEditing=JsonUtility.ToJson(book.Cabinet);
        int priorSetting=(int)Get(session,"cabinetStyle");
        Call(session,"EditSetting",0);
        Call(session,"EditSetting",3);
        for(int i=0;i<7;i++)yield return null;
        EndUI("GlassDetail");
        Check((int)Get(session,"detailStone")==0 && (int)Get(session,"previewedStyle")==PetrelCabinet.Recut(priorSetting,0) &&
            beforeEditing==JsonUtility.ToJson(book.Cabinet),"preview a stone without consuming it");
        Call(session,"EditSetting",2);
        Call(session,"EditSetting",3);
        for(int i=0;i<7;i++)yield return null;
        EndUI("GlassDesign");
        Check((int)Get(session,"detailStone")==-1 && beforeEditing==JsonUtility.ToJson(book.Cabinet),"two independent settings on the whole mount");
        Call(session,"StopViewing");
        Check(Get(session,"settingBar")==null && !((Transform)Get(session,"curioTurntable")),"release setting buttons and turntable");
        Call(session,"FillLedger");
        for(int i=0;i<12;i++)yield return null;
        EndUI("Petrel");
        yield return FieldbookTrial(panel);
        Call(session,"CloseLedger");
        {
            var trip=book.Keepsakes;
            void PlanVisit(int op,int order=0,int old=0)
            {
                Set(m,"orderAt",0f);Call(session,"HarborOrder",1,peer,new CoopInput{slot=op,specimen=order,revision=trip.revision+old});
            }
            int variants=0;
            foreach(int code in Enumerable.Range(0,6))
            {
                var sim=new Matchbook{recipe=code,underway=true};
                while(sim.underway)
                {
                    int stage=sim.Task;
                    if(!sim.Count(stage) || sim.step>4)throw new Exception("matchbox stage");
                }
                variants|=sim.completed;
            }
            Check(variants==63,"six physical arrangements solve");
            var area=book.Plan.Desk;area.y=book.Plan.floor;
            Move(area+Quaternion.Euler(0,45,0)*new Vector3(.474f,0,1.2f));
            var cabin=((IDictionary)Get(session,"homesArt"))[1];
            var caseTray=Get(cabin,"box");
            var tray=(Transform)Get(caseTray,"tray");
            motor.View.LookAt(tray.position+Vector3.up*.049f);
            Check((int)Call(session,"HarborPoint",b,motor.transform.position)==-7,"focus on the matchbox "+Call(session,"HarborPoint",b,motor.transform.position));
            PlanVisit(79,2);PlanVisit(79,1,-1);
            Check(trip.recipe==0,"stale and invalid order");
            PlanVisit(79,1);PlanVisit(79,0);
            Check(trip.List.StartsWith("Bell") && trip.Item(1)==1,"lodge arrangement "+trip.List);
            Call(caseTray,"Sort",trip);
            Call(session,"OpenChapter",3,0);Set(session,"listingGroup",7);Call(session,"FillLedger");
            for(int j=0;j<6;j++)yield return null;
            EndUI("Matchbook");
            Call(session,"StudyTray",b);
            for(int j=0;j<6;j++)yield return null;
            EndUI("Keepsakes");Call(session,"StopViewing");Call(session,"CloseLedger");
            PlanVisit(80);PlanVisit(79,0);
            Check(trip.underway && trip.Carry && trip.step==0,"plan route before sailing");
        }
        for(int yardIndex=0;yardIndex<2;yardIndex++)
        {
            var plan=book.Yard.At(yardIndex);
            void Bay(int action,int arg=0,int stale=0)
            {
                Set(m,"orderAt",0f);Call(session,"HarborOrder",1,peer,new CoopInput{slot=82+action,specimen=arg,
                    aquarium=yardIndex,revision=book.Yard.revision+stale});
            }
            Bay(5,1);
            Check(plan.Freight && !plan.hoisted,"switch to loaded pontoon bench "+yardIndex);
            Bay(0,1);
            Call(session,"OpenChapter",2,0);Set(session,"listingGroup",3);Call(session,"FillLedger");
            Call(session,"EnterBench",yardIndex);
            for(int j=0;j<10;j++){Call(session,"RunBench");yield return null;}
            EndUI("Loaded"+yardIndex);
            Call(session,"StopViewing");Call(session,"CloseLedger");
            Bay(1,1);Bay(5,1);
            Check(!plan.Freight && plan.trim==12 && !plan.hoisted,"loaded practice preserves the empty hull "+yardIndex);
            Bay(0,0,-1);Bay(3);Bay(2);Bay(4);
            Check(!plan.hoisted && plan.stored==0 && plan.trim==12 && plan.serviced==0,"off trim and stale lift denied "+yardIndex);
            for(int station=0;station<25 && !plan.Level(yardIndex);station++)
            {
                Bay(0);
                if(station%5==4)Bay(1);
            }
            Bay(2);Bay(1);
            Check(!plan.Level(yardIndex) && plan.stored>0,"balanced layout saved "+yardIndex);
            Bay(5);Bay(3);Bay(3);Bay(0);
            Check(plan.Level(yardIndex) && plan.hoisted && plan.Height(plan.began+1200)==.5f,"lifting inhibits changes "+yardIndex);
            plan.began-=3000;
            Call(session,"OpenChapter",2,0);Set(session,"listingGroup",3);Call(session,"FillLedger");
            for(int j=0;j<7;j++)yield return null;
            EndUI("Yard");Call(session,"EnterBench",yardIndex);
            var apparatus=Get(session,"tern");
            Check(apparatus!=null,"bench displayed "+yardIndex);
            if(apparatus!=null)
            {
                for(int j=0;j<6;j++){Call(session,"RunBench");yield return null;}
                EndUI("Lift"+yardIndex);
                Set(apparatus,"detail",1);
                for(int j=0;j<6;j++){Call(session,"RunBench");yield return null;}
                EndUI("Fitting"+yardIndex);
            }
            Call(session,"StopViewing");Call(session,"CloseLedger");
            Bay(4,(plan.Target(yardIndex,0)+1)%4);
            Check(plan.serviced==0,"wrong head rejected "+yardIndex);
            for(int j=0;j<3;j++)Bay(4,j*4+plan.Target(yardIndex,j));
            Bay(3);Bay(3);
            Check(plan.serviced==0 && plan.visits==1 && !plan.hoisted && Get(session,"tern")==null,"service credited once "+yardIndex);
        }
        yield return LoftTrial(peer,b,p);
        yield return SignalTrial(peer,b,p);
        yield return OffingTrial(peer,b,p);
        yield return ExpansionTrial(peer,b,p);
        yield return ChannelTrial(peer,b,p);
        yield return RailTrial(peer,b,p);
        yield return TackleTrial(peer,b,p);
        var desk=b.World(book.Plan.Desk+Vector3.up*.79f);
        VaultFrame("Museum",desk+b.Rotation*new Vector3(1.73f,.45f,1.56f),desk,52);
        void CaseOrder(int op,int value,int revision,string fish=null)
        {
            Set(m,"orderAt",0f);
            Call(session,"HarborOrder",1,peer,new CoopInput{slot=op,specimen=value,revision=revision,identity=fish});
        }
        Check(!ShaderUtil.ShaderHasError(Resources.Load<Shader>("Haven/Glazing")),"glazing compiled");
        Move(new Vector3(0,book.Plan.floor,-3));
        CaseOrder(55,0,0,species[0].ItemId);
        Check(book.museumRevision==0,"undiscovered copy rejected");
        CaseOrder(54,3,0);
        Check(book.museumRevision==0,"invalid layout rejected");
        book.cups=1;
        Call(session,"OpenChapter",0,0);
        Set(session,"listingGroup",2);Call(session,"FillLedger");
        Call(session,"ViewMuseum",b,1,-1);
        Check((int)Get(session,"observing")==6 && book.museum==0,"preview keeps curio arrangement intact");
        for(int i=0;i<12;i++)yield return null;
        EndUI("Cabinet");
        Call(session,"StopViewing");
        CaseOrder(54,1,0);
        CaseOrder(54,2,0);
        Check(book.museum==1 && book.museumRevision==1,"place and reject stale move");
        Call(session,"BuildHome",b);
        var plot=((IDictionary)Get(session,"homesArt"))[1];
        var caseFrame=(Transform)Get(plot,"museum");
        if(caseFrame)
        {
            VaultFrame("Case",caseFrame.TransformPoint(new Vector3(.68f,1.48f,-2.94f)),caseFrame.TransformPoint(Vector3.up*.92f),44);
            Move(caseFrame.localPosition+Vector3.back*2);
            motor.View.LookAt(caseFrame.TransformPoint(Vector3.up*1.23f));
            Check(((string)Call(session,"MuseumFocus",motor.View))?.Contains("Originals")==true,"originals have inspection label");
            Call(session,"ViewMuseum",b,1,1);
            for(int i=0;i<9;i++)yield return null;
            EndUI("Exhibit");
            Call(session,"StopViewing");
        }
        else Check(false,"physical museum");
        Call(session,"CloseLedger");
        var journal=(IList<FishingProfile.Discovery>)p.Journal;
        journal.Add(new FishingProfile.Discovery{speciesId=species[0].ItemId,caught=1,longest=.43f});
        CaseOrder(55,0,book.museumRevision,species[0].ItemId);
        Check(book.showFish==species[0].ItemId && book.tank.Count==0 && book.kept.Count==0,"journal replica consumes no real fish");
        Move(new Vector3(0,book.Plan.floor,-3));
        CaseOrder(54,2,book.museumRevision);
        Check(book.museum==2 && book.Cabinet.installed==7 && book.Cabinet.pattern==1 && book.cups==1,"move full case");
        CaseOrder(54,0,book.museumRevision);
        Check(book.museum==0 && book.Cabinet.installed==7 && book.Cabinet.pattern==1 && book.cups==1,"pack up without loss");
        CaseOrder(54,2,book.museumRevision);
        Call(session,"BuildHome",b);
        var hero=(Transform)Get(plot,"museum");
        if(hero)VaultFrame("Journal",hero.TransformPoint(new Vector3(-.1f,1.61f,-1.86f)),hero.TransformPoint(Vector3.up*1.32f),46);
        // Take the same approach to the counter as the co-op kitchen check.
        Move(new Vector3(3.6f,book.Plan.floor,-3));
        var kitchen=book.Kitchen;
        long stamp=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        int window=GalleyLog.Window(stamp);
        string Chill(int speciesNo,bool protect=false)
        {
            var value=new FishCatch(species[speciesNo],.51f,8);
            if(protect)value.mutation=3;
            int priorCount=bag.FishCount;
            if(!bag.RecoverFish(species[speciesNo],value))throw new Exception("sample unavailable");
            int slot=bag.Slots.ToList().FindIndex(x=>!x.IsEmpty && x.Catches.Any(f=>f.specimenId==value.specimenId));
            int which=bag.Slots[slot].Catches.ToList().FindIndex(f=>f.specimenId==value.specimenId);
            int rev=kitchen.revision;
            Cook(56,slot,which,rev,value.specimenId);Cook(56,slot,which,rev,value.specimenId);
            Check(bag.FishCount==(protect?priorCount+1:priorCount) && kitchen.revision==rev+(protect?0:1),"chill or reject protected fish "+speciesNo+" "+protect);
            return value.specimenId;
        }
        void Cook(int code,int idx,int option,int state,string identity)
        {
            Set(m,"orderAt",0f);
            Call(session,"HarborOrder",1,peer,new CoopInput{slot=code,specimen=idx,aquarium=option,revision=state,identity=identity});
        }
        Chill(0,true);
        string amber=Chill(0),silver=Chill(1),third=Chill(0),lastFish=Chill(1);
        Check(kitchen.Cold.Count==4 && b.icebox,"four shelves full");
        var furniture=Get(plot,"kitchen");
        var galleyRoot=(Transform)Get(furniture,"root");
        for(int i=0;i<80;i++)Call(furniture,"Pose",b,Time.time,1f/80);
        Call(furniture,"Stock",b,session);
        Check(((Transform)Get(furniture,"hatch")).localEulerAngles.y>99,"icebox opens on hinge");
        var lookAt=galleyRoot.TransformPoint(new Vector3(.39f,.91f,0));
        VaultFrame("Galley",galleyRoot.TransformPoint(new Vector3(-.07f,1.54f,-2.58f)),lookAt,49);
        Call(session,"OpenChapter",0,0);
        Set(session,"listingGroup",4);Call(session,"FillLedger");
        for(int i=0;i<12;i++)yield return null;
        EndUI("Orders");
        Call(session,"CloseLedger");
        if(kitchen.Cold.Count==4)
        {
            long money=p.Balance;
            var firstCold=kitchen.Cold[0];var nextCold=kitchen.Cold[1];
            for(int orderTest=9;orderTest<18;orderTest++)
            {
                var rejectedServing=JsonUtility.FromJson<Exhibit>(JsonUtility.ToJson(nextCold));
                rejectedServing.fish.condition=1;
                Check(GalleyLog.Qualify(firstCold,nextCold,orderTest) && !GalleyLog.Qualify(firstCold,rejectedServing,orderTest) &&
                    !GalleyLog.Qualify(firstCold,firstCold,orderTest),"ticket "+orderTest+" checks condition and duplicate identity");
            }
            var lowFish=JsonUtility.FromJson<Exhibit>(JsonUtility.ToJson(nextCold));
            lowFish.fish.length=.22f;lowFish.fish.depth=3;
            Check(!GalleyLog.Qualify(firstCold,lowFish,13) && !GalleyLog.Qualify(firstCold,lowFish,14) &&
                !GalleyLog.Qualify(firstCold,lowFish,15) && !GalleyLog.Qualify(firstCold,lowFish,17) &&
                GalleyLog.Qualify(firstCold,lowFish,16),"length, combined depth and upper limits independent");
            Check(GalleyLog.Market(firstCold,nextCold,new Buyer(book,0))==(long)firstCold.fish.SalePrice+nextCold.fish.SalePrice &&
                kitchen.Cold.Count==4 && p.Balance==money,"pair market preview reserves nothing");
            int quote=GalleyLog.Price(kitchen.Cold[0],kitchen.Cold[1]);
            int beforeOrder=kitchen.revision;
            byte natural=sea.ClimateOverrides;
            sea.ClimateOverrides=2;
            Cook(60,0,window-1,beforeOrder,amber+"|"+silver);
            Cook(60,0,window,beforeOrder,amber+"|"+third);
            Check(kitchen.Cold.Count==4 && p.Balance==money,"expired ticket and same species rejected");
            Cook(60,0,window,beforeOrder,amber+"|"+silver);
            Cook(60,0,window,beforeOrder,amber+"|"+silver);
            Cook(60,0,window,kitchen.revision,third+"|"+lastFish);
            Check(kitchen.deliveries==1 && p.Balance==money+quote && kitchen.Cold.Count==2,"quoted payout once");
            Check(kitchen.specials==2,"summer pairing earns one seal");
            sea.ClimateOverrides=natural;
            Cook(58,0,1,kitchen.revision,amber);
            Check(kitchen.pan==0,"changed ingredient rejected");
            Cook(58,0,1,kitchen.revision,third);
            Cook(59,0,1,kitchen.revision,null);
            Check(kitchen.pan==1 && kitchen.meal==0 && kitchen.Cold.Count==1,"simmer before eating");
            kitchen.ready=stamp-1;
            Cook(59,0,1,kitchen.revision,null);
            Check(kitchen.pan==0 && kitchen.meal==1 && kitchen.Nourished(stamp+75) && !kitchen.Nourished(stamp+115),"meal duration bounded");
            Cook(58,0,2,kitchen.revision,lastFish);
            kitchen.ready=stamp-1;
            Cook(59,0,2,kitchen.revision,null);
            Check(kitchen.pan==2 && kitchen.meal==1,"active benefit cannot stack");
            string sample=Chill(1);
            int beforeBack=bag.FishCount;
            Cook(57,0,0,kitchen.revision,sample);
            Check(bag.FishCount==beforeBack+1 && bag.Slots.Any(x=>x.Catches.Any(y=>y.specimenId==sample)),"take back exact fish");
            string safe=Chill(0);
            for(int i=0;i<16 && bag.CanFitFish;i++)bag.RecoverFish(species[0],new FishCatch(species[0],.31f,4));
            Cook(57,0,0,kitchen.revision,safe);
            Check(kitchen.Cold.Count==1 && kitchen.Cold[0].fish.specimenId==safe,"full pack leaves chilled catch intact");
            Cook(62,0,0,0,null);
            for(int i=0;i<30;i++)Call(furniture,"Pose",b,Time.time,1f/30);
            Check(((Transform)Get(furniture,"hatch")).localEulerAngles.y<.01f,"icebox shuts");
        }
        void PoolView(string suffix)
        {
            Call(session,"BuildHome",b);
            var pool=((Transform)Get(plot,"props")).Find("Breakwater tidepool");
            if(!pool)throw new Exception("Garden missing");
            VaultFrame(suffix,pool.TransformPoint(new Vector3(-1.34f,2.48f,-2.41f)),pool.TransformPoint(Vector3.up*.49f),51);
        }
        PoolView("Ruin");
        {
            var shore=book.Cabinet;
            var priorKey=shore.DisplayKey;
            var masks=new System.Collections.Generic.HashSet<int>();
            for(int boneSet=0;boneSet<8;boneSet++)
                for(int styleId=0;styleId<=PetrelCabinet.Patterns.Length;styleId++)
                    masks.Add(new PetrelCabinet{installed=boneSet,pattern=styleId}.DisplayKey);
            Check(masks.Count==224,"unique display keys for every arrangement");
            int initial=shore.green,ticket=shore.revision;
            Cook(122,0,b.dock,ticket,null);
            Check(shore.green==initial && shore.wrack==0 && !shore.Stranded(1,0) && !shore.Stranded(2,1),"tidepool needs proximity and a repaired wall");
            var shoreSpot=CoopSession.WashPoint(book.Plan,0,0);
            Move(shoreSpot+new Vector3(-.879f,-.47f,.184f));
            motor.View.LookAt(b.World(shoreSpot));Physics.SyncTransforms();
            string hint=(string)Call(session,"ShowWash",b);
            Check(hint!=null && hint.Contains("Bottle green"),"glass on an intact stone "+hint);
            VaultFrame("Wrack",b.World(shoreSpot+new Vector3(-.798f,.658f,.342f)),b.World(shoreSpot),44);
            Cook(122,0,b.dock,ticket-1,null);
            Cook(122,0,b.dock+1,ticket,null);
            Check(shore.green==initial,"foreign shore and old ticket rejected");
            Set(m,"orderAt",0f);
            Call(session,"UseHarborPoint");
            Cook(122,0,b.dock,ticket,null);
            Cook(122,0,b.dock,shore.revision,null);
            Check(shore.green==initial+1 && shore.wrack==1 && shore.DisplayKey==priorKey &&
                Call(session,"ShowWash",b)==null,"first find only once and no change to the installed setting");
            var visitorCase=new PetrelCabinet();
            Check(visitorCase.Beachcomb(0,0,0) && visitorCase.Beachcomb(1,1,1) &&
                visitorCase.Beachcomb(2,2,2) && !visitorCase.Beachcomb(0,2,3) && shore.wrack==1,"personal visitor claim through all three stages");
            Move(new Vector3(0,book.Plan.floor,-3));
        }
        book.haul.Insert(0,new RecoveredPart{part=1,grade=81,ticket=240});
        book.haul.Insert(0,new RecoveredPart{part=0,grade=84,ticket=239});
        Cook(63,1,0,240,null);
        Check(book.poolStage==0 && book.haul.Count==3,"changed repair cost refused");
        Cook(63,1,0,239,null);Cook(63,1,0,239,null);
        Check(book.poolStage==1 && book.haul.Count==2,"repair exact material once");
        PoolView("Frame");
        Cook(63,1,1,240,null);
        Check(book.poolStage==2 && book.haul.Count==1,"water service available");
        for(int i=0;i<4;i++)
        {
            var kind=species[i%species.Length];
            var catchData=new FishCatch(kind,.48f+.04f*i,9){gale=i==0,stormTint=3,exhibitId=++book.serial};
            book.tank.Add(new Exhibit(kind.ItemId,catchData){aquarium=1});
        }
        var resident=book.tank[0].fish;
        int oldDisplays=b.tankRevision;
        Cook(64,resident.exhibitId,1,oldDisplays,"wrong");
        Cook(64,resident.exhibitId,1,oldDisplays,resident.specimenId);
        Check(book.Outside==0,"pond stale request and identity refused");
        var invalid=book.tank[3];
        invalid.replica=true;
        Cook(64,invalid.fish.exhibitId,1,b.tankRevision,invalid.fish.specimenId);
        invalid.replica=false;invalid.fish.length=.81f;
        Cook(64,invalid.fish.exhibitId,1,b.tankRevision,invalid.fish.specimenId);
        Check(book.Outside==0,"journal and oversize pool fish refused");
        invalid.fish.length=.54f;
        foreach(var exhibit in book.tank)Cook(64,exhibit.fish.exhibitId,1,b.tankRevision,exhibit.fish.specimenId);
        Check(book.Outside==3 && !invalid.outdoors && book.tank.Count==4,"three outdoor fish with reserved places");
        Cook(64,resident.exhibitId,0,b.tankRevision,resident.specimenId);
        Check(book.Outside==2 && book.tank[0].fish.Appearance==resident.Appearance && book.tank[0].fish.specimenId==resident.specimenId,"return keeps storm and identity");
        Cook(64,resident.exhibitId,1,b.tankRevision,resident.specimenId);
        Cook(3,resident.exhibitId,0,b.tankRevision,null);
        Check(book.Outside==3,"full pack keeps pond fish");
        book.haul.Insert(0,new RecoveredPart{part=1,grade=84,ticket=243});
        book.haul.Insert(0,new RecoveredPart{part=4,grade=74,ticket=242});
        Cook(63,2,1,242,null);
        Check(book.stationStage==0 && book.haul.Count==3,"cannot skip weather mast");
        Cook(63,2,0,242,null);
        Cook(63,2,1,243,null);
        Check(book.stationStage==2 && book.haul.Count==1,"weather station restored independently");
        var startWeather=sea.WeatherStart;
        sea.SetGale(false);
        Check(!sea.Report.underWay && sea.Report.title=="Calm" && Mathf.Abs(sea.Report.untilFront-sea.GaleCountdown)<.01f,"receiver schedule in calm water");
        sea.WeatherStart-=sea.GaleCountdown-21;
        Check(sea.Report.incoming && sea.Report.title=="Calm" && sea.Report.pressure<.2f,"warning shared with deck");
        sea.SetGale(true);
        Check(sea.Report.underWay && !sea.Report.incoming && sea.Report.title==sea.StormTitle && sea.Report.untilClear>0,"actual front and end time");
        sea.WeatherStart=startWeather;
        PoolView("Garden");
        Check(!book.Cabinet.Stranded(0,2) && book.Cabinet.Stranded(1,2) && book.Cabinet.Stranded(2,2),
            "repair exposes the next two finds without respawning the first");
        var mast=(Transform)Get(Get(plot,"weather"),"stand");
        var rotor=(Transform)Get(Get(plot,"weather"),"cups");
        var pose24=rotor.localRotation;
        Call(Get(plot,"weather"),"Read",Time.time+.2f);
        Check(Quaternion.Angle(pose24,rotor.localRotation)>3,"rotor spinning");
        VaultFrame("Mast",mast.TransformPoint(new Vector3(.49f,1.74f,-2.13f)),mast.TransformPoint(Vector3.up*1.41f),57);
        Call(session,"OpenChapter",5,0);Set(session,"listingGroup",1);Call(session,"FillLedger");
        for(int i=0;i<12;i++)yield return null;
        EndUI("Windwatch");Call(session,"CloseLedger");
        VaultFrame("Apron",b.World(new Vector3(0,12,-10)),b.World(new Vector3(0,0,-6)),75);
        Call(session,"OpenChapter",0,0);Set(session,"listingGroup",5);Call(session,"FillLedger");
        for(int i=0;i<16;i++)yield return null;
        EndUI("Garden");Call(session,"CloseLedger");
        Cook(65,3,0,0,null);
        Check(book.pet==0,"invalid companion denied");
        Cook(65,1,0,0,null);
        Cook(66,1,0,book.petRevision,"P<i>p");
        Cook(65,0,0,0,null);
        Check(book.pet==1 && book.hermit=="Pip","valid pet name characters and stale request rejected");
        Call(session,"BuildHome",b);
        void PetFrame(string label)
        {
            var shelter=Get(plot,"shelter");
            var bed=(Transform)Get(shelter,"bed");
            var animal=(Transform)Get(shelter,"pet");
            Check(bed.GetComponentsInChildren<Collider>().Length==0,"companion has no collisions "+label);
            Call(shelter,"Act",64f,bed.position+Vector3.right*34,0f);
            Check(!animal.gameObject.activeSelf,"cull distant crab "+label);
            Call(shelter,"Act",65f,bed.position,0f);
            Check((string)Get(shelter,"mood")=="Greeting" && animal.gameObject.activeSelf,"react to approach "+label);
            Call(shelter,"Act",68f,bed.position,69f);
            Check((string)Get(shelter,"mood")=="Playing","wave back "+label);
            Call(shelter,"Act",book.pet==1?95f:84f,bed.position,0f);
            Check((string)Get(shelter,"mood")=="Resting","curl up "+label);
            var shell=animal.position+b.Rotation*Vector3.up*.061f;
            VaultFrame(label,shell+bed.rotation*new Vector3(-.19f,.221f,-.652f),shell,34);
            // Check the whole ellipse. At the far end of the walk the crab
            // crosses the centre line, then visits the other half of the bed.
            bool safe=true;
            float left=0,right=0;
            for(int step=-11;step<=11;step++)
            {
                Call(shelter,"Act",(book.pet==1?112f:101f)+step,bed.position,0f);
                var track=animal.localPosition;
                left=Mathf.Min(left,track.x);
                right=Mathf.Max(right,track.x);
                safe&=(string)Get(shelter,"mood")=="Exploring" && Mathf.Abs(track.x)<.17f &&
                    track.z>-.15f && track.z<0 && track.y>.08f && track.y<.11f;
            }
            Check(safe && left<-.14f && right>.14f,"explore raised sand bed "+label);
        }
        PetFrame("Hermit");
        Cook(65,2,0,book.petRevision,null);
        Cook(66,2,0,book.petRevision,"Kip");
        Call(session,"BuildHome",b);
        PetFrame("Fiddler");
        Cook(67,2,0,book.petRevision,null);
        Check(b.greetUntil>sea.WaveTime && book.pet==2,"greet current companion");
        Call(session,"OpenChapter",0,0);Set(session,"listingGroup",6);Call(session,"FillLedger");
        for(int i=0;i<8;i++)yield return null;
        EndUI("Pets");
        Call(session,"VisitDrifter",b);
        for(int i=0;i<9;i++)yield return null;
        EndUI("Wave");Call(session,"StopViewing");Call(session,"CloseLedger");
        p.SetOptics(1,1,1,true);
        long startingFunds=p.Balance;
        Cook(69,-1,0,1,null);
        Check(p.Optic==1,"cannot equip from closed stand");
        Cook(68,1,0,1,null);
        Cook(69,-2,0,1,null);
        Cook(69,2,0,1,null);
        Cook(69,-1,0,0,null);
        Check(b.locker && p.Optic==1 && p.OpticOn,"unowned gear and stale request cannot displace lamp");
        Cook(69,-1,0,1,null);
        Cook(69,0,0,1,null);
        Check(p.Optic==-1 && !p.OpticOn && b.dressLens==-1 && p.Balance==startingFunds && p.LampLevel==1 && p.VisionLevel==1,"exclusive passive optic with no new purchase or duplicate");
        var closet=Get(plot,"wardrobe");
        var wardrobeRoot=(Transform)Get(closet,"root");
        Call(closet,"Show",session,b,1f);
        var dummy=(Transform)Get(closet,"suit");
        Check(dummy && dummy.Find("Fitted optic") && ((Transform)Get(closet,"left")).localEulerAngles.y>90,"both doors and fitted stand");
        VaultFrame("Locker",wardrobeRoot.TransformPoint(new Vector3(-.15f,1.584f,-1.997f)),wardrobeRoot.TransformPoint(Vector3.up*1.34f),67);
        Call(session,"OpenChapter",0,0);Set(session,"listingGroup",7);Call(session,"FillLedger");
        for(int i=0;i<8;i++)yield return null;
        EndUI("Locker");
        Call(session,"LockerPreview",b,1);
        for(int i=0;i<9;i++)yield return null;
        EndUI("TryOn");Call(session,"StopViewing");
        Call(session,"OpenChapter",8,0);Set(session,"listingGroup",1);Call(session,"FillLedger");
        for(int i=0;i<9;i++)yield return null;
        EndUI("Partners");
        Set(session,"listingGroup",3);Call(session,"FillLedger");
        for(int i=0;i<7;i++)yield return null;
        EndUI("Ballot");
        Check(p.Optic==-1,"preview leaves optics intact");
        Cook(68,0,0,0,null);
        Call(closet,"Show",session,b,1f);
        Check(!b.locker && !dummy.gameObject.activeSelf,"doors close and suit sleeps");
        Move(new Vector3(0,.16f,-15.54f));
        Set(session,"listingGroup",2);Call(session,"FillLedger");
        for(int i=0;i<6;i++)yield return null;
        EndUI("Sports");
        Set(session,"listingGroup",5);Call(session,"FillLedger");
        for(int i=0;i<6;i++)yield return null;
        EndUI("Rescue");Call(session,"CloseLedger");
        Call(session,"OpenChapter",3,0);Set(session,"listingGroup",1);Call(session,"FillLedger");
        for(int i=0;i<6;i++)yield return null;
        EndUI("Offshore");Call(session,"CloseLedger");
        {
            var record=book.Service;
            var office=v.sound;
            Check(record.survey>=1 && record.salvage>=3,"credit from real work "+record.survey+" / "+record.salvage);
            int serviceStamp=record.revision;
            Cook(73,3,0,serviceStamp,null);
            Check(record.path==0,"untrained role unavailable");
            Cook(73,1,0,serviceStamp,null);
            Cook(73,2,0,serviceStamp,null);
            Check(record.path==1 && record.Reach(0)==2 && record.ExtraDig(0)==.2f && record.Specialty(2)==0,"single trained path and crew priority");
            Cook(73,2,0,record.revision,null);
            Check(record.Reach(0)==-1 && record.Finish(81,0)==86 && record.Finish(98,0)==100,"salvage perk and cap");
            Cook(73,0,0,record.revision,null);
            Check(record.Reach(0)==0 && record.Finish(81,0)==81,"free return to generalist");
            Cook(73,1,0,record.revision,null);
            Check(p.InstituteOrder(office,75,0,record.revision)==null,"no premature wages");
            for(int step=0;step<14;step++)record.Record(2,"Study",office);
            long priorPay=p.Balance;
            for(int tier=0;tier<3;tier++)
            {
                serviceStamp=record.revision;
                Check(record.Pending(2)==tier,"new member reward "+tier);
                Cook(74,2,0,serviceStamp,null);Cook(74,2,0,serviceStamp,null);
            }
            Cook(74,2,0,record.revision,null);
            Check(record.Pending(2)<0 && p.Balance==priorPay+1375,"no duplicate rank payouts");
            Check(office.board==12 && record.share==12 && p.InstituteOrder(new FarSound{board=12,seed=office.seed^1},75,0,record.revision)==null,"crew work bound to world");
            Cook(75,0,0,record.revision,null);Cook(75,0,0,record.revision,null);
            Check(record.paid && p.Balance==priorPay+2275,"one shared objective stipend");
            p.SaveHarbor();
            Call(session,"OpenChapter",3,0);Set(session,"listingGroup",2);Call(session,"FillLedger");
            for(int i=0;i<6;i++)yield return null;
            EndUI("Societies");
            int jobsBefore=record.revision;
            Call(session,"SeeMedals",0);
            Check((int)Get(session,"observing")==21,"open society case");
            for(int badge=0;badge<3;badge++)
            {
                Call(session,"SelectSeal",badge);
                for(int k=0;k<7;k++)yield return null;
                var medals=(Transform)Get(session,"rankBoard");
                Check(medals && medals.childCount==4+record.Rank(0)+record.Rank(1)+record.Rank(2) &&
                    ((UnityEngine.UIElements.Label)Get(session,"benchHelp")).text.Contains(FieldService.Tasks[badge]) &&
                    UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Label>(panel,"inhabitant").text.Contains(FieldService.Titles[record.Rank(badge)]),
                    "matching insignia, pins, station and next task "+badge);
                EndUI("Society"+badge);
            }
            Call(session,"StopViewing");
            Check(record.revision==jobsBefore && Get(session,"societyTabs")==null && Get(session,"benchHelp")==null,"inspection neither pays nor promotes");
            Set(session,"listPage",1);
            Call(session,"FillLedger");
            for(int k=0;k<5;k++)yield return null;
            EndUI("Grants");Call(session,"CloseLedger");
            Call(session,"BuildHome",b);
            var galleryStand=(Transform)Get(plot,"museum");
            if(galleryStand)
            {
                var medals=galleryStand.Find("Society honors");
                Check(medals && medals.childCount>1,"promotions displayed below the vitrine");
                if(medals)VaultFrame("Honors",medals.TransformPoint(new Vector3(-.103f,.082f,-.998f)),medals.position,49);
            }
        }
        yield return InspectPhoto(false);
        BeginUI(FindObjectsByType<UnityEngine.UIElements.UIDocument>().First(x=>x.rootVisualElement==panel ||
            x.rootVisualElement.Contains(panel)).rootVisualElement);
        {
            int catches=p.TotalCaught,carried=bag.FishCount;
            var shore=new Vector3(0,.16f,-15.54f);
            if(bag.SelectedIndex>=0)bag.ToggleSlot(bag.SelectedIndex);
            void Game(int op,int n=0,int stale=0)=>Call(session,"PartnerOrder",1,peer,new CoopInput{slot=op,specimen=n,revision=(b.meet?.ticket??0)+stale});
            void Cycle(float t)=>Call(session,"SwimMeet",Time.time+t);
            void Court()=>Call(session,"ShowSprat",b);
            void Reset(int n)
            {
                Move(shore);vit.ApplyNetworkState(92,0);
                if(b.meet!=null)b.meet.end=Time.time-2;
                Game(13,n);
                SpratCourse.Select(n,out int picked,out int track);
                Check(b.meet?.game==picked && b.meet.Course==track && b.swimId==b.meet.ticket && b.meet.go>Time.time,"countdown "+n+" "+p.cupMode+" "+p.AtHarbor+" "+b.dock);
                if(b.meet==null)throw new Exception("round failed to start");
                b.meet.go=Time.time-.01f;
                Set(Get(peer,"length"),"gateAt",Time.time-.01f);
                Court();
            }
            Move(new Vector3(0,.18f,-5f));Game(13,1);
            Check(b.meet==null,"no match from house");
            Reset(1);
            var fake=new CastSprat();
            var pos=b.Local(motor.View.position);
            for(int i=0;i<92;i++)
            {
                var dir=Quaternion.Euler(0,0,i*.5f)*Vector3.right;
                fake.Aim(pos,dir);
                if(!fake.netted)continue;
                motor.View.rotation=Quaternion.LookRotation(b.Rotation*dir);break;
            }
            Check(fake.netted,"practice throw reaches basket");
            Game(15,0,-1);Check(b.shot==null,"stale throw blocked");
            Game(15);Game(15);
            Check(b.shot is {netted:true,sequence:1},"accepted once");
            if(b.shot!=null)
            {
                b.shot.released-=.281f;
                Court();
                var savedPose=(cam.transform.position,cam.transform.rotation);
                cam.transform.position=b.World(new Vector3(.62f,1.73f,-13.66f));
                cam.transform.LookAt(b.World(SpratCourse.Hoop));
                var firstPrint=(Texture2D)Call(session,"Expose",cam);
                cam.transform.SetPositionAndRotation(savedPose.position,savedPose.rotation);
                Check(firstPrint && firstPrint.isReadable && firstPrint.GetPixels32().Select(x=>x.r).Distinct().Count()>28,"field print has rendered pixels");
                if(firstPrint)
                {
                    var old=firstPrint.GetPixels32();
                    var pen=System.Activator.CreateInstance(session.GetType().GetNestedType("LampStroke",System.Reflection.BindingFlags.NonPublic),true);
                    for(int k=-10;k<=10;k++)
                        Call(pen,"Ink",cam.transform.TransformPoint(new Vector3(k*.057f,.154f*Mathf.Sin(k*.54f),4)));
                    Set(session,"currentStroke",pen);
                    Call(session,"DevelopLights",firstPrint,cam);
                    Check(!old.SequenceEqual(firstPrint.GetPixels32()) && Get(session,"currentStroke")==null && Get(session,"previousStroke")==pen,"compose a lamp stroke and retain only personal replay");
                    System.IO.File.WriteAllBytes("VaultExposure.png",firstPrint.EncodeToPNG());
                    Set(session,"proof",firstPrint);
                    Call(session,"StorePlate",0);
                    var kept=FieldAlbum.Read(0);
                    Check(kept && FieldAlbum.Framed==0 && FieldAlbum.Condition(0)>0 && !FieldAlbum.Keep(4,firstPrint),"bounded local album");
                    Check(PlayerPrefs.HasKey(DiveDisplay.SlotKey(DiveDisplay.SaveSlot)+".plates.coast0") &&
                        PlayerPrefs.GetInt(DiveDisplay.SlotKey(DiveDisplay.SaveSlot)+".plates.coast0")==OceanRenderer.Active.FloorSeed,
                        "journal print retained the photographed skyline");
                    if(kept)Destroy(kept);
                }
                VaultFrame("Hoop",b.World(new Vector3(.7f,1.97f,-13.74f)),b.World(new Vector3(4.98f,.62f,-15.51f)),53);
                var sample=b.World(b.shot.Position(.281f));
                VaultFrame("Sprat",sample+b.Rotation*new Vector3(-.35f,.14f,.57f),sample,43);
                Cycle(2);Cycle(3);
                Check(b.swimScore==1,"award only once");
            }
            Cycle(65);Court();
            Check(book.spratBest==1 && b.meet.closed && p.TotalCaught==catches && bag.FishCount==carried,"loan fish leaves inventory untouched");
            void Wet(Vector3 x,Vector3 y)
            {
                Dive(motor,b.World(x)-o,b.World(y)-o);
                vit.ApplyNetworkState(89,2);
            }
            Reset(2);
            var gates=SpratCourse.Gates;
            VaultFrame("Slalom",b.World(new Vector3(3,-2.84f,-15.58f)),b.World(gates[1]),67);
            Wet(gates[1],gates[2]);Cycle(.06f);
            Check(b.swimId==0 && !vit.PoolAir,"reject impossible teleport");
            Reset(2);
            Check(!SpratCourse.Cross(gates[2],gates[3],0),"wrong gate rejected");
            float split=0;
            for(int i=0;i<gates.Length;i++)
            {
                var start=b.Local(motor.View.position);
                var aim=gates[i]+SpratCourse.Axis(i)*.31f;
                for(int j=1;j<=7;j++)
                {
                    Wet(Vector3.Lerp(start,aim,j/7f),aim+SpratCourse.Axis(i));
                    Cycle(split+=.37f);
                }
                Check(b.lap==i+1,"valid split "+i);
            }
            Cycle(split+.31f);
            Check(book.swimBest>0 && !motor.PoolPace && !vit.PoolAir,"course complete and returned safely");
            int classic=book.swimBest;
            Court();Reset(SpratCourse.Custom+17);
            var sprint=b.meet;
            Court();
            VaultFrame("DeepSlalom",b.World(new Vector3(3,-2.73f,-15.72f)),b.World(sprint.Gate(1)),67);
            float clockSplit=0;
            for(int i=0;i<5;i++)
            {
                var start=b.Local(motor.View.position);
                var axis=sprint.Travel(i);
                var through=sprint.Gate(i)+axis*.21f;
                for(int j=1;j<=12;j++)
                {
                    Wet(Vector3.Lerp(start,through,j/12f),through+axis);
                    Cycle(clockSplit+=.29f);
                }
                Check(b.lap==i+1,"return hairpin split "+i);
            }
            Cycle(clockSplit+.31f);
            Check(book.swimBest==classic && book.SprintTime(17)>book.SprintTime(17,0) && book.SprintTime(17,0)>0 &&
                !motor.PoolPace && !vit.PoolAir,"deep sprint saved separately and gear restored");
            Court();Reset(3);
            var entry=SpratCourse.Entry;
            var medal=SpratCourse.Token;
            var diveFrom=b.Local(motor.View.position);
            for(int i=1;i<=6;i++)
            {
                var step=Vector3.Lerp(diveFrom,entry,i/6f);
                Wet(step,medal);
                if(i<6)motor.SetNetworkState(false,false,0);
                Cycle(.17f*i);
            }
            Check(b.lap==1 && b.swimScore>=70,"precision entry recorded");
            b.meet.go=Time.time-4;
            Game(15);Check(b.lap==1,"distant bell refused");
            for(int j=1;j<=6;j++)
            {
                Wet(Vector3.Lerp(entry,medal-Vector3.right*.98f,j/6f),medal);
                Cycle(1+j*.36f);
            }
            Game(15);Cycle(4);
            Check(b.lap==2 && book.bellBest>70 && b.meet.closed,"touch bell and score entry");
            Court();Reset(4);
            VaultFrame("Screens",b.World(new Vector3(3.58f,-2.36f,-15.8f)),b.World(SpratCourse.Kelp[2]),68);
            Cycle(.05f);Court();
            Check(b.meet.closed && b.meet.winner==0 && !vit.PoolAir,"cannot play tag alone");
            // Walk and jump off the real pier using the motor, without teleporting to a gate.
            Reset(3);
            bool enteredWater=false;
            for(int j=0;j<91;j++)
            {
                motor.StepNetworkInput(Vector2.up,0,b.heading+90,0,j==9,1f/30);
                Cycle((j+1)/30f);
                if(motor.IsSwimming && b.lap==1){enteredWater=true;break;}
            }
            Check(enteredWater,"character reaches entry pool "+b.Local(motor.View.position));
            Game(14);Cycle(4);Court();
            Set(session,"steam",lobby);
            var diver2=Call(session,"SpawnDiver",1,true);
            var player2=(FishingProfile)Get(diver2,"<Profile>k__BackingField");
            player2.Load("tag-guest-"+Guid.NewGuid().ToString("N"));
            player2.GuideRequest(FishingProfile.Lesson.Skip);
            var buddy=player2.GetComponent<BoatTestPlayer>();
            var gear2=player2.GetComponent<PlayerInventory>();
            if(gear2.SelectedIndex>=0)gear2.ToggleSlot(gear2.SelectedIndex);
            Set(helper,"Diver",diver2);
            players.Add(2,helper);
            var card2=(CoopSession.Berth)Get(Get(helper,"Harbor"),"card");
            card2.dock=1;card2.id=2;card2.book=player2.Harbor;player2.AtHarbor=true;
            ((IDictionary)Get(session,"berths"))[2]=card2;
            buddy.transform.position=b.World(shore+Vector3.right);
            buddy.SetNetworkState(false,true,0);
            buddy.GetComponent<PlayerVitals>().ApplyNetworkState(92,0);
            Reset(4);b.meet.go=Time.time+4;
            Call(session,"PartnerOrder",2,helper,new CoopInput{slot=13,specimen=4,revision=b.meet.ticket});
            Check(card2.swimId==b.meet.ticket && b.meet.joined==2,"two entrants");
            b.meet.go=Time.time-2;
            var find=new Vector3(7,-2.9f,-15.4f);
            var seekerAt=find-Vector3.right;
            void HideAt(Vector3 q)
            {
                Dive(buddy,b.World(q)-o,b.World(seekerAt)-o);
                buddy.GetComponent<PlayerVitals>().ApplyNetworkState(75,2);
            }
            HideAt(find);
            Wet(seekerAt,find);
            Check((bool)Call(session,"HideOpponent",diver2),"hidden indicators during play");
            Game(15);
            Check(!card2.back,"head start prevents tagging");
            b.meet.go=Time.time-13;
            HideAt(find+Vector3.right*2);Game(15);
            Check(!card2.back,"tag range checked");
            HideAt(find);Game(15);
            Check(card2.back && b.swimScore==1,"one close aimed tag");
            Set(Get(peer,"length"),"last",b.Local(motor.View.position));
            Cycle(.1f);Court();
            Check(b.meet.closed && b.meet.winner==1 && !(bool)Call(session,"HideOpponent",diver2) && !vit.PoolAir,"restored indicators and seeker win");
            players.Remove(2);((IDictionary)Get(session,"berths")).Remove(2);
            Set(session,"steam",previous);
            Destroy(buddy.gameObject);
            Check(!b.portrait,"photos are private by default");
            Game(16,1);Check(b.portrait,"portrait opt in");
            Game(16,0);Check(!b.portrait,"portrait privacy restored");
            Call(session,"DisplayPlate",b);
            var frame=(Transform)Get(session,"pictureStand");
            Check(frame && frame.GetComponentInChildren<UnityEngine.UI.RawImage>().texture,"local print on the desk");
            if(frame)VaultFrame("Print",frame.TransformPoint(new Vector3(.08f,.257f,-.593f)),frame.TransformPoint(Vector3.up*.13f),46);
            VerifyPhotoCrew(b);
            Check(p.TotalCaught==catches && bag.FishCount==carried && p.cupMode<0,"no loss or cup side effects");
        }
        p.SaveHarbor();
        if(v.sound is {revision:>0} archive)
        {
            var chart=archive.quay+Charter.Table;
            var officeRun=book.Office;
            Call(session,"LeavePier",Call(session,"CrewFor",0));
            Call(session,"SetSail",peer);
            var ownerCoat=p.Suit.id;
            int savedHouse=book.house;
            p.EquipSuit(p.Catalog.suits.OrderByDescending(x=>FishingProfile.LimitFor(x)).First().id);
            p.SetAdminBalance(17000);
            void LookAtChart()
            {
                Dive(motor,chart-o+new Vector3(.13f,.317f,-2.106f),chart-o);
                vit.ApplyNetworkState(80,0);motor.SetNetworkState(false,true,0);
                Call(session,"ChartSound",v);Physics.SyncTransforms();
            }
            void Sign(int op,int station=31,int token=0,int offset=0)
            {
                Set(peer,"NextDiveAction",0f);
                Call(session,"PortOrder",1,peer,new CoopInput{slot=op,specimen=station,
                    revision=officeRun.revision+offset,aquarium=token});
            }
            LookAtChart();
            var hall=archive.quay+Charter.Hall;
            VaultFrame("Headquarters",hall+new Vector3(10.4f,5.264f,-10.263f),hall+Vector3.up*2.337f,58);
            VaultFrame("Archive",hall+new Vector3(.97f,1.811f,-3.841f),hall+new Vector3(-.57f,1.312f,.098f),72);
            VaultFrame("Armillary",hall+new Vector3(.541f,1.764f,-1.382f),chart-Vector3.up*.243f,52);
            Check(!Physics.SphereCast(archive.quay+new Vector3(0,.87f,10.42f),.411f,Vector3.forward,out var obstruction,
                7.34f,BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore),"clear entry past tower "+obstruction.collider?.name);
            Check((int)Call(session,"QuayFocus",Get(peer,"Diver"),archive)==31,"aim at map table");
            book.house=1;Sign(3);Check(!officeRun.licensed,"house prerequisite");
            book.house=2;
            b.book=other.Harbor;Sign(3);b.book=book;
            Check(!officeRun.licensed && p.Balance==17000,"cannot sign another diver’s charter");
            Sign(3);Sign(3);
            Check(officeRun.licensed && p.Balance==10600,"single personal charter "+Charter.Need(book));
            book.house=savedHouse;
            var originalPart=book.haul[0];
            int serialNumber=originalPart.ticket;
            Sign(4,31,serialNumber+1);Sign(4,31,serialNumber,-1);
            Check(!officeRun.Underway,"no stale or changed stake");
            Sign(4,31,serialNumber);
            Check(officeRun.Match(originalPart) && !officeRun.insured,"uninsured departure");
            p.UsePart(43,serialNumber);
            Check(book.haul.Count==1 && p.Balance==10600,"cannot sell bond");
            void Trace(int stop)
            {
                var at=Charter.Fix(archive,stop);
                var delta=stop==5?new Vector3(.04f,.31f,-1.51f):stop==10?Vector3.back*1.74f:new Vector3(0,.516f,-1.772f);
                Dive(motor,at-o+delta,at-o);
                Call(session,"ChartSound",v);Physics.SyncTransforms();
                Sign(6,stop);Sign(6,stop);
            }
            Trace(10);Check(officeRun.stops==0,"skip trace rejected");
            Trace(5);Sign(7);Check(officeRun.stops==1 && officeRun.Underway,"trace once, no remote payment");
            LookAtChart();Sign(7);Sign(7);
            Check(!officeRun.Underway && officeRun.returns==1 && book.haul.Single()==originalPart && p.Balance==10990,"early award once");
            Sign(4,31,serialNumber);
            Trace(5);Trace(10);Trace(16);
            Check(officeRun.stops==3,"three instruments recorded");
            LookAtChart();Sign(7);
            Check(officeRun.fullReturns==1 && p.Balance==13390,"full run once");
            for(int loss=0;loss<4;loss++)
            {
                var doomed=new RecoveredPart{ticket=++book.haulSerial,part=2,grade=100};
                book.haul.Insert(0,doomed);
                long cashBefore=p.Balance;
                Sign(loss==0?4:5,31,doomed.ticket);
                long expiredAt=officeRun.deadline;
                if(loss==3)Sign(8);
                else p.ReviewCharter(archive,loss==1?expiredAt-1:expiredAt,loss==1);
                p.ReviewCharter(archive,expiredAt,true);
                Check(!officeRun.Underway && book.haul.Single()==originalPart && p.Balance==cashBefore+
                    (loss==0?0:loss==3?-65:195),"single exact loss, exclusion and cap "+loss);
            }
            var rigPoint=archive.quay+Charter.Hall+new Vector3(3.442f,1.102f,-.377f);
            Dive(motor,rigPoint-o+new Vector3(-1.486f,.578f,.217f),rigPoint-o);
            vit.ApplyNetworkState(80,0);motor.SetNetworkState(false,true,0);
            VaultFrame("Prize",rigPoint+new Vector3(-1.166f,.549f,.659f),rigPoint,46);
            book.sounding=63;
            Sign(9,32);
            Check(!officeRun.starling,"locked instrument");
            book.sounding=127;
            Sign(9,32);Sign(9,32);
            Check(officeRun.Equipped,"pickup once at the instrument "+Call(session,"QuayFocus",Get(peer,"Diver"),archive));
            Cook(76,0,0,officeRun.revision,null);Check(!officeRun.Equipped,"standard coil retained");
            Cook(76,0,0,officeRun.revision,null);Check(officeRun.Equipped,"re-equip special coil");
            Call(session,"OpenChapter",3,0);Set(session,"listingGroup",3);Call(session,"FillLedger");
            Call(session,"InspectStarling");
            var inspectLens=(Camera)Get(session,"researchLens");
            if(inspectLens)
            {
                var staging=inspectLens.transform.parent;
                var display=(StarlingRig)Get(session,"turnMeter");
                display.root.localRotation=Quaternion.Euler(-21,43,-32);
                display.root.localPosition=display.root.localRotation*new Vector3(0,.022f,-.294f);
                display.Pose(1,.72f);
                var crop=new RenderTexture(384,384,24);
                var previousImage=inspectLens.targetTexture;
                float previousFov=inspectLens.fieldOfView;
                inspectLens.fieldOfView=43;
                inspectLens.targetTexture=crop;inspectLens.Render();
                var restore=RenderTexture.active;
                RenderTexture.active=crop;
                var picture=new Texture2D(384,384,TextureFormat.RGB24,false);
                picture.ReadPixels(new Rect(0,0,384,384),0,0);picture.Apply();
                System.IO.File.WriteAllBytes("Starling.png",picture.EncodeToPNG());
                RenderTexture.active=restore;inspectLens.targetTexture=previousImage;inspectLens.fieldOfView=previousFov;
                Destroy(picture);crop.Release();Destroy(crop);
            }
            for(int frameTime=0;frameTime<8;frameTime++)yield return null;
            EndUI("Inspection");Call(session,"StopViewing");Call(session,"CloseLedger");
            LookAtChart();
            Sign(5,31,serialNumber);Trace(5);LookAtChart();
            Call(session,"OpenChapter",3,0);Set(session,"listingGroup",3);Call(session,"FillLedger");
            for(int i=0;i<7;i++)yield return null;
            EndUI("Charter");Call(session,"CloseLedger");
            Check(officeRun.insured && officeRun.stops==1,"save active voyage");
            p.EquipSuit(ownerCoat);
            p.SaveHarbor();
        }
        AfterwordTrial(lobby,v,peer);
        yield return CoveTrial(v,peer,b,p);
        {
            var marker=Vector3.forward*2;
            var right=Vector3.right;
            var course=Vector3.forward;
            var originPoint=Vector3.zero;
            Check(!FishSchool.Lead(marker,right,.611f,originPoint,course) &&
                FishSchool.Lead(marker,right,.611f,originPoint,(marker+right*.201f).normalized) &&
                !FishSchool.Lead(marker,right,.611f,originPoint,(marker-right*.201f).normalized) &&
                !FishSchool.Lead(marker,course,.611f,originPoint,course),"only ahead on a broadside counts");
            Check(FishSchool.Dodge(1,1,false,course,right).sqrMagnitude>.12f &&
                FishSchool.Dodge(2,1,false,course,right)==default && FishSchool.Dodge(2,1,true,course,right)!=default &&
                FishSchool.Dodge(2,24,true,course,right)==default && FishSchool.Dodge(1,4,true,course*14,right)==default,
                "hook turn, lamp and timeout");
            var fish=(IList)Get(school,"school");
            var finger=motor.GetComponent<DiveInteraction>();
            var inventory=motor.GetComponent<PlayerInventory>();
            int net=inventory.Slots.ToList().FindIndex(z=>!z.IsEmpty && z.Item.IsNet);
            if(net>=0 && inventory.SelectedIndex!=net)inventory.ToggleSlot(net);
            int guideBefore=p.Guide;
            p.ReceiveGuide(p.Guide|1024);
            school.netTrials=true;
            int chosen=-1;
            for(int j=0;j<fish.Count;j++)
                if(FishSchool.Temper(j)!=0 && !(bool)Get(fish[j],"escort") && !(bool)Get(fish[j],"prize") &&
                    (int)Get(fish[j],"tideSlot")==0 && (float)Get(Get(fish[j],"zone"),"startsAt")<4f &&
                    school.Resistance(j,p,false,false)==null && school.SpeciesAt(j)){chosen=j;break;}
            Check(chosen>=0 && net>=0,"ordinary moving fish and real net");
            if(chosen>=0 && net>=0)
            {
                var donor=fish[chosen];
                var spring=(Transform)Get(donor,"body");
                spring.gameObject.SetActive(true);Set(donor,"summonedUntil",0f);
                var sight=motor.View;
                var forward=Vector3.ProjectOnPlane(sight.forward,Vector3.up).normalized;
                var along=Vector3.Cross(Vector3.up,forward);
                var point=sight.position+forward*1.68f;
                spring.SetPositionAndRotation(point,Quaternion.LookRotation(along));
                float ahead=Mathf.Clamp(school.LengthAt(chosen)*.328f,.116f,.442f);
                sight.LookAt(point+along*ahead);
                Check(school.Fold(chosen,sight,p),"live clean fold");
                sight.LookAt(point+along*.814f);
                int nervous=school.NearMiss(sight,p,2.7f,.935f);
                Check(nervous==chosen && object.ReferenceEquals(Get(donor,"wary"),p),"near miss records diver "+nervous+" expected "+chosen);
                sight.LookAt(point+along*ahead);
                if(!inventory.CanFitFish)
                {
                    Set(finger,"nextCatch",0f);
                    Check((string)Call(finger,"TakeFish",chosen)=="Inventory full" && spring.gameObject.activeSelf,
                        "full pack refuses clean scoop without removing fish");
                    int oldSlot=inventory.SelectedIndex;
                    int fishToDrop=inventory.Slots.ToList().FindIndex(z=>z.Catches.Count>0);
                    inventory.ToggleSlot(fishToDrop);inventory.DropOneFish();inventory.ToggleSlot(oldSlot);
                }
                Check(inventory.CanFitFish && inventory.NetEquipped,"pack space restored for timing trial");
                int quantity=inventory.FishCount;
                Set(finger,"nextCatch",0f);
                var receiptText=(string)Call(finger,"TakeFish",chosen);
                Check(receiptText!=null && receiptText.StartsWith("Clean fold") && inventory.FishCount==quantity+1 &&
                    !spring.gameObject.activeSelf && Get(donor,"wary")==null,"single confirmed catch "+receiptText);
                finger.ReceiveFeedback(receiptText);
                Check(Get(finger,"catchArc") is LineRenderer path && path.positionCount==21,"timed fold arc");
                Call(finger,"FinishStitch");
                var ticket=book.Passenger;
                Check(ticket.Riding && !ticket.Find(1,true,70),"one passenger until inspection");
                for(int tier=0;tier<4;tier++)
                {
                    var probe=new PassengerLog();
                    Check(!probe.Find(tier,false,1) && probe.Find(tier,false,70) && probe.kind==1+tier &&
                        probe.Accept(probe.angle,0) && probe.inspected==(1<<tier) && probe.reunited==0,"material "+tier+" and shell study");
                }
                int ticketNo=ticket.revision;
                void SignOff(int face,int pick,int receipt)
                {
                    Set(Get(peer,"Harbor"),"orderAt",0f);
                    Call(session,"HarborOrder",1,peer,new CoopInput{slot=88,specimen=face,aquarium=pick,revision=receipt});
                }
                SignOff(1,1,ticketNo);SignOff(ticket.angle,0,ticketNo-1);SignOff(ticket.angle,2,ticketNo);
                Check(ticket.Riding,"face, choice and sequence checked");
                Call(session,"OpenChapter",1,0);Set(session,"collectionPage",4);Call(session,"FillLedger");
                for(int i=0;i<6;i++)yield return null;
                EndUI("Rim");
                Call(session,"InspectNet");
                var loupe=Get(session,"weave");
                Check(loupe!=null,"rim model available");
                if(loupe!=null)
                {
                    for(int i=0;i<6;i++){Call(session,"RollNet");yield return null;}
                    EndUI("Knot");
                    Set(loupe,"dial",ticket.angle);Set(loupe,"roll",ticket.angle*30f);
                    for(int i=0;i<6;i++){Call(session,"RollNet");yield return null;}
                    EndUI("Ribbon");
                    Set(loupe,"choice",0);
                    for(int i=0;i<6;i++){Call(session,"RollNet");yield return null;}
                    EndUI("Shell");
                    Set(loupe,"choice",1);Set(loupe,"since",Time.unscaledTime-4);
                    for(int i=0;i<6;i++){Call(session,"RollNet");yield return null;}
                    EndUI("Anemone");
                }
                SignOff(ticket.angle,1,ticketNo);SignOff(ticket.angle,1,ticketNo);
                Check(ticket.revision==ticketNo+1 && ticket.inspected!=0 && !ticket.Riding,"one reunion and receipt");
                Call(session,"RollNet");Call(session,"CloseLedger");
                Check(Get(finger,"catchArc") is LineRenderer ribbon && !ribbon.enabled,"fold arc clears");
            }
            p.ReceiveGuide(guideBefore);
        }
        yield return NacreTrial(peer,b,p);
        {
            var pack=motor.GetComponent<PlayerInventory>();
            int oldVessel=b.book.vessel;
            b.book.vessel=1;
            Call(session,"ToggleLaunch",b,true);
            var ship=((IDictionary)Get(session,"launches"))[1];
            void Strike()
            {
                Set(ship,"line",true);Set(ship,"hook",2.113f);Set(ship,"speed",4.5f);
                Set(ship,"bite",5f);Set(ship,"rolling",9f);
                Call(session,"TendFly",peer,ship,.001f);
            }
            if(!pack.CanFitFish)
            {
                Strike();
                Check(b.book.Tackle.Landed(1)==0 && !(bool)Get(ship,"line"),"full pack releases the wake catch");
                int index=pack.Slots.ToList().FindIndex(x=>x.Catches.Count>0);
                if(pack.SelectedIndex!=index)pack.ToggleSlot(index);
                pack.DropOneFish();
            }
            int prior=pack.FishCount;
            Strike();
            Call(session,"TendFly",peer,ship,.001f);
            Check(b.book.Tackle.Landed(1)==1 && !(bool)Get(ship,"line") && pack.FishCount==prior+1,"one catch per wake strike");
            Call(session,"ToggleLaunch",b,false);
            b.book.vessel=oldVessel;
            p.SaveHarbor();
        }
        string key=(string)Get(p,"saveKey");
        string written=PlayerPrefs.GetString(key);
        Check(written.Contains("petrelSeed") && written.Contains("returnComputer") && written.Contains("returnPlan"),"PlayerPrefs voyage includes plan and chart");
        System.IO.File.WriteAllLines("Library/Vault.receipt",new[]{DiveDisplay.SaveSlot.ToString(),v.seed.ToString(),v.Read(true),resident.specimenId});
        Debug.Log("PETREL LOG "+JsonUtility.ToJson(v));
        Destroy(lobby.gameObject);
    }
}
#endif

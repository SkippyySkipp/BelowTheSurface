#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using BelowTheSurface.Player;
using BelowTheSurface.Ocean;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;

// Copy into Assets in a disposable editor project. Run with -diveStudy and GPU enabled.
public class HarborCheck:MonoBehaviour
{
    const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static object Get(object o,string f)=>o.GetType().GetField(f,flags).GetValue(o);
    static void Set(object o,string f,object v)=>o.GetType().GetField(f,flags).SetValue(o,v);
    static object Call(object o,string f,params object[] args)=>o.GetType().GetMethod(f,flags).Invoke(o,args);
    public static void Run()
    {
        SessionState.SetBool("checkHarbor",true);
        EditorSceneManager.OpenScene("Assets/BelowTheSurface/Scenes/OceanTest.unity");
        EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Isolate()
    {
        if(SessionState.GetBool("checkHarbor",false))
            DiveDisplay.SaveSlot=-UnityEngine.Random.Range(1000000,1000000000);
    }
    [RuntimeInitializeOnLoadMethod]
    static void Spawn()
    {
        if(!SessionState.GetBool("checkHarbor",false))return;
        SessionState.EraseBool("checkHarbor");
        new GameObject("Harbor QA").AddComponent<HarborCheck>();
    }
    static void Check(bool ok,string msg)
    {
        if(!ok)throw new Exception(msg);
        Debug.Log("HARBOR OK "+msg);
    }
    IEnumerator Start()
    {
        for(int j=0;j<17;j++)yield return null;
        var view=Camera.main;
        var original=view.targetTexture;
        var arrival=new RenderTexture(1536,864,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        view.targetTexture=arrival;
        view.Render();
        Save(arrival,"Spawn");
        view.targetTexture=original;
        Destroy(arrival);
        try{Exercise();}
        catch(Exception ex){Debug.LogError("HARBOR FAIL "+ex);EditorApplication.Exit(1);yield break;}
        for(int j=0;j<9;j++)yield return null;
        try
        {
            Save(ui,"Log");
            Call(session,"CloseLedger");
            // Detached review cameras should not include the first-person arms.
            foreach(var mesh in FindAnyObjectByType<BoatTestPlayer>().GetComponentsInChildren<Renderer>(true))
                mesh.forceRenderingOff=true;
            Portraits();
            WeatherPhotos();
            Call(session,"ShowLedger");
            Call(session,"Order",14,0,0,0,null);
            Call(session,"DisplayHelm");
            Check(home.pilot && (bool)Get(session,"piloting"),"launch controls connected");
            var launch=((IDictionary)Get(session,"launches"))[1];
            float before=(float)Get(launch,"yaw");
            Call(session,"HandleInput",1,new CoopInput{type="harbor",slot=15,x=1,z=1,vertical=1},null);
            Call(session,"TickLaunches");
            float dt=Mathf.Min(Time.deltaTime,.1f);
            float initialTurn=Mathf.DeltaAngle(before,(float)Get(launch,"yaw"));
            Check(initialTurn>0 && Mathf.Abs(initialTurn-17*dt*dt/.8f)<.0001f &&
                (float)Get(launch,"speed")>4*dt,"collector launch responds to rudder and throttle");
            Call(session,"HandleInput",1,new CoopInput{type="harbor",slot=15,z=1,vertical=1},null);
            for(int j=1;j<10;j++)Call(session,"TickLaunches");
            Check((float)Get(launch,"depth")>0,"submersible depth control");
            FindAnyObjectByType<UnderwaterEnvironment>().SetHour(OceanRenderer.Active,23);
        }
        catch(Exception ex){Debug.LogError("HARBOR FAIL "+ex);EditorApplication.Exit(1);yield break;}
        for(int j=0;j<10;j++)yield return null;
        try
        {
            Save(ui,"Helm");
            Call(session,"PilotKeys",null,true);
            Check(!home.pilot,"recall boat");
            Call(session,"ReleaseHelm");
            Portraits(true);
            FindAnyObjectByType<UnderwaterEnvironment>().SetHour(OceanRenderer.Active,13);
        }
        catch(Exception ex){Debug.LogError("HARBOR FAIL "+ex);EditorApplication.Exit(1);yield break;}
        for(int j=0;j<12;j++)yield return null;
        try
        {
            CheckFleet();
            Debug.Log("HARBOR PASS");EditorApplication.Exit(0);
        }
        catch(Exception ex){Debug.LogError("HARBOR FAIL "+ex);EditorApplication.Exit(1);}
    }
    CoopSession session;
    CoopSession.Berth home;
    RenderTexture ui;
    static void Save(RenderTexture rt,string name)
    {
        var prev=RenderTexture.active;
        RenderTexture.active=rt;
        var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGBA32,false);
        tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
        System.IO.File.WriteAllBytes("Harbor"+name+".png",tex.EncodeToPNG());
        RenderTexture.active=prev;Destroy(tex);
    }
    void CheckFleet()
    {
        var peer=((IDictionary)Get(session,"peers"))[1];
        var crew=Get(session,"primary");
        var boat=(BelowTheSurface.Boats.BoatPrefab)Get(crew,"boat");
        var body=boat.GetComponent<Rigidbody>();
        Call(session,"LeavePier",crew);
        string key="qa.harbor."+Guid.NewGuid().ToString("N");
        boat.LoadHold(key,457f);
        var diver=Get(peer,"Diver");
        var motor=FindAnyObjectByType<BoatTestPlayer>();
        float oldWidth=0,oldDepth=0;
        var camera=Camera.main;
        var rt=new RenderTexture(1536,864,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        camera.targetTexture=rt;
        camera.aspect=16/9f;
        void Frame(string label,Vector3 at,Vector3 target)
        {
            camera.transform.position=home.World(at);
            camera.transform.LookAt(home.World(target));
            camera.fieldOfView=54;
            Call(crew,"Display",Get(session,"local"),false,true);
            Call(OceanRenderer.Active,"LateUpdate");
            camera.Render();
            Save(rt,label);
        }
        for(int tier=1;tier<=BelowTheSurface.Boats.BoatPrefab.HullCount;tier++)
        {
            if(tier>1)Check(boat.TryUpgradeHull(tier),"upgrade hull "+tier);
            Call(session,"MoorFishingBoat",peer);
            var offset=home.Local(boat.transform.position);
            Call(session,"HarborArt");
            Physics.SyncTransforms();
            float clearance=-offset.z-18.38f-home.pierDepth-(boat.HasWorkDeck?boat.HalfBeam:.94f)*boat.transform.lossyScale.x;
            Check(boat.HasWorkDeck?home.pierWidth>oldWidth && home.pierDepth>=oldDepth:home.pierWidth==0 && home.pierDepth==0,
                $"tier {tier} pier {home.pierWidth:F1} x {home.pierDepth:F1}");
            oldWidth=home.pierWidth;oldDepth=home.pierDepth;
            if(boat.HasWorkDeck)
            {
                // In Competitive the nearest channel prop can reach 25 m from
                // the pier axis. Reserve a further metre for the moored hull.
                float extent=Mathf.Max(boat.BowLength,boat.SternLength)*boat.transform.lossyScale.z;
                Check(extent<24,$"clear of channel decor {tier} / {extent:F2} m");
                float end=18.38f+home.pierDepth;
                var replica=JsonUtility.FromJson<CoopSession.Berth>(JsonUtility.ToJson(home));
                Check(replica.pierWidth==home.pierWidth && replica.pierDepth==home.pierDepth,"guest pier footprint "+tier);
                foreach(int s in new[]{-1,1})
                {
                    var q=home.World(new Vector3((home.pierWidth*.5f-.45f)*s,1,-end+.7f));
                    Check(Physics.Raycast(q,Vector3.down,out var hit,1.3f,BoatTestPlayer.EnvironmentMask) &&
                        hit.collider.name=="Work pier","walkable wing "+tier+" / "+s);
                }
                motor.SetNetworkState(false,true,0);
                motor.AcceptReplicaPose(home.World(new Vector3(0,.18f,-17)),Vector3.zero,0,null);
                Check(!(bool)Call(session,"AtPier",home,diver),"old boarding point disabled "+tier);
                for(int k=0;k<150 && home.Local(motor.transform.position).z> -end+1;k++)
                    motor.StepNetworkInput(Vector2.up,0,180+home.heading,7,false,1f/30);
                Check((bool)Call(session,"AtPier",home,diver),"walk extension to boarding point "+tier);
                if(tier==3)
                {
                    var wide=new RenderTexture(1774,887,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                    camera.targetTexture=wide;camera.aspect=2;
                    void LookBack(string key,Vector3 at,Vector3 target,float fov)
                    {
                        camera.transform.position=home.World(at);
                        camera.transform.LookAt(home.World(target));
                        camera.fieldOfView=fov;
                        Call(crew,"Display",Get(session,"local"),false,true);
                        Call(OceanRenderer.Active,"LateUpdate");
                        camera.Render();
                        Save(wide,key);
                    }
                    LookBack("Cove",new Vector3(-1.26f,2.01f,-19.67f),new Vector3(-1.194f,1.928f,-6.65f),40.62f);
                    LookBack("Saltglass",new Vector3(-1.05f,2.04f,-19.85f),new Vector3(-1.163f,1.935f,-6.65f),39.62f);
                    LookBack("Lodge",new Vector3(-1.68f,2.1f,-20.51f),new Vector3(-1.02f,1.89f,-6.65f),36.63f);
                    LookBack("Porch",new Vector3(-1.11f,1.77f,-17.04f),new Vector3(-.98f,1.969f,-6.65f),48.9f);
                    camera.targetTexture=rt;camera.aspect=16/9f;Destroy(wide);
                }
                if(tier is 3 or 13 or 18)
                {
                    float size=home.pierWidth;
                    Frame("Wharf"+tier,new Vector3(-size*.97f,8+size*.57f,-11f+.55f*size),
                        new Vector3(0,1,-end-.8f));
                    Frame("Approach"+tier,new Vector3(0,1.82f,-11.3f),new Vector3(0,1.95f,-end));
                }
            }
            Check(boat.PassagePoint.HasValue && clearance>1.81f && clearance<1.87f &&
                Mathf.Abs(offset.x+(boat.HasWorkDeck?0:.79f))<.05f,"berthed tier "+tier);
            boat.SaveHold();
            boat.CheckpointRoute(body.position.z);
            Check(boat.Storage.routeZ==457f,"cargo and route checkpoint at pier "+tier);
            Call(session,"DisplayMoorings");
            Call(session,"LeavePier",crew);
            Check(body.position.z==457f && !boat.PassagePoint.HasValue,"release tier "+tier);
        }
        camera.targetTexture=null;
        Destroy(rt);
        PlayerPrefs.DeleteKey(key+".cargo");
    }
    void WeatherPhotos()
    {
        var env=FindAnyObjectByType<UnderwaterEnvironment>();
        var ocean=OceanRenderer.Active;
        var cam=Camera.main;
        var oldPose=(cam.transform.position,cam.transform.rotation,cam.fieldOfView);
        var oldSeason=ocean.ClimateOverrides;
        var oldClock=ocean.WeatherStart;
        var rt=new RenderTexture(1536,864,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        cam.targetTexture=rt;
        cam.aspect=16/9f;
        cam.fieldOfView=66;
        ocean.SetGale(true);
        foreach(bool snow in new[]{false,true})
        {
            string key=snow?"Snow":"Rain";
            ocean.ClimateOverrides=(byte)(snow?68:66);
            cam.transform.position=home.World(new Vector3(0,1.83f,-1.86f));
            cam.transform.LookAt(home.World(new Vector3(0,1.52f,-12)));
            Call(env,"LateUpdate");
            var particles=(ParticleSystem)Get(env,snow?"flurries":"rain");
            var mat=particles.GetComponent<ParticleSystemRenderer>().sharedMaterial;
            Check(mat && mat.shader.isSupported && mat.GetVector("_HarborShelter").w==1,key+" uses active roof from inside");
            particles.Simulate(snow?5:.72f,true,true,true);
            Check(particles.particleCount>0,key+" still falls outside");
            cam.Render();Save(rt,key+"Window");
            cam.transform.position=home.World(new Vector3(0,1.85f,-12.8f));
            cam.transform.LookAt(home.World(new Vector3(0,2.28f,-4.8f)));
            Call(env,"LateUpdate");
            particles.Simulate(snow?5:.72f,true,true,true);
            cam.Render();Save(rt,key+"Porch");
            Check(mat.GetVector("_HarborShelter").w==1,key+" uses active roof from outside");
            WeatherPixels(mat,key);
        }
        Call(env,"UpdateGale",true);
        Check(((ParticleSystem)Get(env,"flurries")).particleCount==0 && ((ParticleSystem)Get(env,"rain")).particleCount==0,
            "all weather clears between scenes even after paused simulation");
        ocean.ClimateOverrides=oldSeason;
        ocean.WeatherStart=oldClock;
        cam.targetTexture=null;
        cam.transform.SetPositionAndRotation(oldPose.position,oldPose.rotation);
        cam.fieldOfView=oldPose.fieldOfView;
        Destroy(rt);
    }

    // Probe the live rain and snow shaders with a known white particle. Each
    // sample compares the shaded centre pixel against an empty black frame.
    void WeatherPixels(Material mat,string label)
    {
        var particle=GameObject.CreatePrimitive(PrimitiveType.Quad);
        particle.layer=31;
        particle.GetComponent<Collider>().enabled=false;
        var draw=particle.GetComponent<Renderer>();
        draw.sharedMaterial=mat;
        var probe=new GameObject("Weather QA").AddComponent<Camera>();
        probe.enabled=false;
        probe.clearFlags=CameraClearFlags.SolidColor;
        probe.backgroundColor=Color.black;
        probe.cullingMask=1<<31;
        probe.farClipPlane=4;
        var rt=probe.targetTexture=new RenderTexture(48,48,24);
        var tex=new Texture2D(1,1,TextureFormat.RGBA32,false);
        var previous=RenderTexture.active;
        void Spot(float x,float y,float z,bool visible)
        {
            particle.transform.position=home.World(new Vector3(x,y,z));
            probe.transform.position=particle.transform.position+Vector3.back*2;
            probe.Render();
            RenderTexture.active=rt;
            tex.ReadPixels(new Rect(24,24,1,1),0,0);tex.Apply();
            float value=tex.GetPixel(0,0).maxColorComponent;
            Check((value>.035f)==visible,$"{label} particle at {x} {y} {z} brightness {value}");
        }
        Spot(0,1.8f,-12,true);
        Spot(0,1.8f,-6.6f,false);
        Spot(0,2.2f,-1.4f,false);
        Spot(2,4,.5f,false);
        Spot(0,3.1f,6,false);
        Spot(-5,2.9f,2,false);
        Spot(5,2.3f,-8.4f,false);
        Spot(-4,1.5f,-9,false);
        Spot(0,6.8f,-1,true);
        Spot(8,1.9f,-2,true);
        var saved=mat.GetVector("_HarborShelter");
        for(int level=2;level<=4;level++)
        {
            var plan=HousePlan.Get(level);
            mat.SetVector("_HarborShelter",new Vector4(saved.x,saved.y,saved.z,level));
            Spot(0,1.8f,-12,true);
            Spot(0,plan.floor+2.3f,plan.face-1,false);
            Spot(plan.width-1,plan.floor+1.6f,plan.back-1,false);
            Spot(-plan.width+1,plan.floor+1.6f,4,false);
            if(level==4)Spot(14,plan.floor+plan.upper+1.8f,9,false);
        }
        mat.SetVector("_HarborShelter",saved);
        RenderTexture.active=previous;
        probe.targetTexture=null;
        particle.SetActive(false);
        Destroy(particle);Destroy(probe.gameObject);Destroy(tex);Destroy(rt);
    }

    void Portraits(bool night=false)
    {
        var cam=Camera.main;
        var rt=new RenderTexture(1536,864,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        cam.targetTexture=rt;cam.aspect=16/9f;
        void Shot(string key,Vector3 at,Vector3 focus,float fov=55)
        {
            cam.transform.position=home.World(at);
            cam.transform.LookAt(home.World(focus));
            cam.fieldOfView=fov;
            cam.Render();
            Save(rt,key+(night?"Night":""));
        }
        var aspect=cam.aspect;
        var wide=new RenderTexture(1774,887,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        var standard=rt;
        cam.targetTexture=rt=wide;cam.aspect=2;
        Shot("Veranda",new Vector3(-1.55f,1.9f,-17.36f),new Vector3(-.822f,1.985f,-6.65f),46);
        Shot("Quarter",new Vector3(-4.86f,2.11f,-23.6f),new Vector3(-1.45f,2.03f,-6.65f),34);
        Shot("Jetty",new Vector3(-.89f,1.84f,-18.66f),new Vector3(-.753f,2.01f,-6.65f),42);
        Shot("Front",new Vector3(0,1.79f,-16.67f),new Vector3(0,2.64f,-6.65f),48);
        cam.targetTexture=rt=standard;cam.aspect=aspect;Destroy(wide);
        Shot("Pier",new Vector3(-11.5f,3.8f,-21.8f),new Vector3(-2.5f,.12f,-16.5f),58);
        Shot("Walk",new Vector3(0,1.79f,-13.6f),new Vector3(-2.8f,-.21f,-17.4f),65);
        Shot("Coast",new Vector3(18,11,-31),new Vector3(0,1.45f,-1.92f),50);
        Shot("Landing",new Vector3(0,1.72f,-10.6f),new Vector3(0,2.37f,4.5f),50);
        Shot("Room",new Vector3(0,1.86f,-5.21f),new Vector3(0,1.57f,3.77f),68);
        Shot("Salon",new Vector3(-.3f,2.71f,-5.36f),new Vector3(0,.78f,-.27f),68);
        Shot("CabinetFull",new Vector3(-1.87f,1.82f,-4.48f),new Vector3(-5.66f,1.23f,-3.2f),57);
        Shot("Lounge",new Vector3(.32f,1.91f,2.65f),new Vector3(1.01f,1.86f,-4.61f),72);
        Shot("Gallery",new Vector3(.14f,1.8f,.23f),new Vector3(0,2.14f,5),61);
        Shot("Sub",new Vector3(22,1.28f,-11f),new Vector3(16.8f,-.78f,-6.5f),54);
        cam.targetTexture=null;
    }
    void StarterLounge()
    {
        var camera=Camera.main;
        var old=camera.transform;
        var pose=(old.position,old.rotation,camera.fieldOfView,camera.aspect,camera.targetTexture);
        var frame=new RenderTexture(1536,864,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        camera.targetTexture=frame;camera.aspect=16/9f;
        void View(string label,Vector3 eye,Vector3 focus,float fov)
        {
            old.position=home.World(eye);
            old.LookAt(home.World(focus));
            camera.fieldOfView=fov;
            camera.Render();
            Save(frame,label);
        }
        View("Starter",new Vector3(0,1.84f,-5.54f),new Vector3(0,1.49f,.5f),70);
        View("Seating",new Vector3(.04f,2.94f,-5.16f),new Vector3(0,.59f,-.35f),66);
        View("Cabinet",new Vector3(.35f,1.94f,-4.93f),new Vector3(-4.08f,1.35f,-2.21f),68);
        View("WindowLounge",new Vector3(1.65f,2.42f,-4.99f),new Vector3(-1.33f,1.04f,-.97f),75);
        View("Aisle",new Vector3(1.78f,1.85f,-4.92f),new Vector3(-1.35f,1.22f,-1.05f),74);
        old.SetPositionAndRotation(pose.position,pose.rotation);
        camera.fieldOfView=pose.fieldOfView;
        camera.aspect=pose.aspect;
        camera.targetTexture=pose.targetTexture;
        Destroy(frame);
    }
    void Exercise()
    {
        session=FindAnyObjectByType<CoopSession>();
        var motor=FindAnyObjectByType<BoatTestPlayer>();
        var p=motor.GetComponent<FishingProfile>();
        var bag=motor.GetComponent<PlayerInventory>();
        var school=FindAnyObjectByType<FishSchool>();
        Check(p.AtHarbor && !motor.IsSwimming && !motor.Aboard,"new diver begins ashore before training");
        void Sync()
        {
            Set(session,"nextHarbor",0f);
            Call(session,"SimulateHarbor");
        }
        Sync();
        var peers=(IDictionary)Get(session,"peers");
        var peer=peers[1];
        var m=Get(peer,"Harbor");
        home=(CoopSession.Berth)Get(m,"card");
        var h=p.Harbor;
        void Act(int code,int n=0)
        {
            Set(m,"orderAt",0f);
            Call(session,"HarborOrder",1,peer,new CoopInput{slot=code,specimen=code==3?h.tank[n].fish.exhibitId:n,
                revision=home.tankRevision,identity=code==2?CoopSession.SpecimenKey(bag.SelectedSlot):null});
            Sync();
        }
        void Deck()
        {
            motor.SetNetworkState(false,true,0);
            motor.AcceptReplicaPose(p.Boat.PlayerSpawns[0].position,Vector3.zero,0,p.Boat.GetComponent<Rigidbody>());
        }
        var pier=motor.transform.position;
        var rig=motor.GetComponent<DiveInteraction>();
        var tutor=(FirstDive)Get(rig,"firstDive");
        var art=(IDictionary)Get(session,"homesArt");
        Transform Plot(int id)=>(Transform)Get(art[id],"root");
        void Guide()
        {
            Call(session,"DisplayHarbor");
            tutor.Tick(true,p,bag,motor.GetComponent<PlayerVitals>(),school,motor.View,
                UnityEngine.InputSystem.Key.E,UnityEngine.InputSystem.Key.J,
                rig.DeparturePier,rig.BoardingPoint,rig.DepartureAction);
        }
        void DockByHelm()
        {
            motor.SetNetworkState(false,true,0);
            motor.AcceptReplicaPose(p.Boat.transform.TransformPoint(p.Boat.HelmSeat),Vector3.zero,0,p.Boat.GetComponent<Rigidbody>());
            if(p.Boat.Driver==0)Call(session,"PilotCommand",1,peer,new CoopInput{slot=0});
            Call(session,"UpdateWinch");
            Call(session,"PilotCommand",1,peer,new CoopInput{slot=4});
            var sailing=Get(session,"primary");
            int dockFrames=Mathf.CeilToInt((float)Get(sailing,"approachDuration")*60)+3;
            for(int frame=0;frame<dockFrames && (float)Get(sailing,"approachDuration")>0;frame++)Call(session,"DockingStep",sailing,1f/60);
            // A synthetic late joiner has no transport. Inspect both local
            // berths here, then broadcast after removing it. PassagePair covers
            // the same docking transition with a connected guest.
            if(peers.Count==1)Sync();
            else Check(((CoopSession.Berth)Get(Get(peers[2],"Harbor"),"card")).dock==1,
                "docking returns the guest to the shared pier");
            Check(p.AtHarbor && home.shipDock==1 && p.Boat.Driver==0,"docking hands the ship back to the pier");
        }
        bool LogVisible()=>(bool)Get(session,"ledgerOpen");
        void Coast(string label)
        {
            // These three camera renders happen in one simulation tick. Apply the
            // normal LateUpdate water masks after each teleport before rendering.
            Call(OceanRenderer.Active,"ApplySettings");
            var view=Camera.main;
            var t=view.transform;
            var pose=(t.position,t.rotation,view.targetTexture,view.aspect,view.fieldOfView);
            var frame=new RenderTexture(1536,864,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            view.targetTexture=frame;view.aspect=16f/9;view.fieldOfView=51;
            t.position=home.World(new Vector3(-8,2.32f,-43));
            t.LookAt(home.World(new Vector3(0,1.57f,-5)));
            view.Render();Save(frame,label);
            t.SetPositionAndRotation(pose.position,pose.rotation);
            view.targetTexture=pose.targetTexture;view.aspect=pose.aspect;view.fieldOfView=pose.fieldOfView;
            Destroy(frame);
        }
        void Walk()
        {
            Physics.SyncTransforms();
            for(int step=0;step<180 && home.Local(motor.transform.position).z> -16.9f;step++)
                motor.StepNetworkInput(Vector2.up,0,180+home.heading,7,false,1f/30);
            Call(session,"DisplayHarbor");
            Check(rig.PierAction=="Set Sail","walk to fishing boat "+(home.Local(motor.transform.position))+" grounded "+motor.IsGrounded);
            Set(m,"orderAt",0f);
        }
        Guide();
        Check(p.Learning && (bool)Get(tutor,"visible") && (string)Get(tutor,"header")=="GET ON YOUR BOAT" &&
            (string)Get(tutor,"counter")=="1 / 2" && (string)Get(tutor,"title")=="Walk to the pier" &&
            (Transform)Get(tutor,"markerParent")==Plot(1),"first dive starts with a marker on the pier");
        Check(Mathf.Abs(home.Local(rig.BoardingPoint).z+17.34f)<.05f,"tutorial targets boarding point");
        Coast("BeforeSail");
        Check(home.planted && home.dock==1 && rig.PierAction==null && rig.SetSail!=null,"no departure prompt at lodge");
        StarterLounge();
        var boat=p.Boat;
        var slip=boat.transform.position;
        Check(home.shipDock==home.id && boat.PassagePoint.HasValue &&
            Mathf.Abs(home.Local(slip).x+.79f)<.05f && Mathf.Abs(home.Local(slip).z+21.44f)<.1f,"actual fishing hull across pier head");
        Check(Vector3.Dot(home.Rotation*Vector3.back,Vector3.ProjectOnPlane(boat.PassagePoint.Value-home.coast,Vector3.up).normalized)>.999f,"entrance faces sailing route");
        Check(Vector3.Dot(motor.View.forward,(slip-pier).normalized)>.9f,"arrive facing boat");
        Act(1);
        Check(p.AtHarbor && home.dock==1,"host rejects distant launch");
        Check(p.Boat.Uncrewed && p.Boat.AtRest,"boat waits while crew ashore");
        motor.SetNetworkState(true,false,0);
        Sync();
        Check(!motor.IsSwimming && home.dock==1 && Vector3.Distance(pier,motor.transform.position)<1,"missed pier returns diver to shore");
        Walk();
        Guide();
        Check((string)Get(tutor,"title")=="Set Sail" && (string)Get(tutor,"counter")=="2 / 2" &&
            (string)Get(tutor,"copy")=="Press [E] to start rowing.","one action at the end of the pier");
        rig.SetSail();
        Guide();
        Check(!(bool)Get(tutor,"atPierLesson") && rig.DeparturePier==null && p.Learning &&
            (string)Get(tutor,"header")=="FIRST DIVE","the dive has a separate heading from boarding");
        Check(Plot(1).gameObject.activeSelf,"the house is visible when sailing nearby");
        Coast("AfterSail");
        Check(!p.AtHarbor && home.dock==0 && Vector3.Distance(p.Boat.transform.position,motor.transform.position)<10,"pier interaction launches crew member");
        p.GuideRequest(FishingProfile.Lesson.Skip);
        Deck();
        Sync();
        Check(!p.AtHarbor,"harbor simulation does not repeat arrival");
        var firstCoast=home.coast;
        var shipPos=boat.transform.position;
        Call(session,"OpenHarborMenu",home);
        var travel=((VisualElement)Get(session,"ledger")).Q<Button>("travel");
        Check(LogVisible() && home.dock==0 && !(bool)Get(session,"passagePrompt") && travel.text=="Home bearing",
            "K opens the harbor ledger at sea without a teleport option");
        Call(session,"Travel");
        Check(!LogVisible() && !p.AtHarbor && Vector3.Distance(shipPos,boat.transform.position)<.01f,
            "home bearing closes the ledger without changing vessel location");
        motor.SetNetworkState(true,false,0);
        Act(0,1);
        Check(home.dock==0 && motor.IsSwimming,"obsolete return order cannot escape a dive");
        DockByHelm();
        Guide();
        Check(Plot(1).gameObject.activeSelf && !(bool)Get(tutor,"visible"),"moored home and skipped tutorial");
        Coast("Returned");
        Check(home.dock==1 && home.coast==firstCoast && p.Boat==boat && boat.PassagePoint.HasValue && Vector3.Distance(slip,boat.transform.position)<.5f,"return re-docks same hull and retains passage");
        motor.AcceptReplicaPose(pier,Vector3.zero,0,null);
        Call(session,"ShowLedger");
        travel=((VisualElement)Get(session,"ledger")).Q<Button>("travel");
        Check(!travel.enabledSelf && travel.text=="Walk to the pier","no menu departure away from fishing boat");
        Call(session,"Travel");
        Check(p.AtHarbor,"menu cannot bypass walk");
        Call(session,"CloseLedger");
        Walk();
        Call(session,"ShowLedger");
        Check(travel.enabledSelf && travel.text=="Set Sail","pier menu shows launch");
        Call(session,"Travel");
        Check(home.dock==0 && !p.AtHarbor && Vector3.Distance(shipPos,boat.transform.position)<.2f && !boat.PassagePoint.HasValue,"sail departs from the live slip");
        Deck();
        // Exercise the same authority path as a late join without a live Steam socket.
        var visitor=Activator.CreateInstance(peer.GetType(),true);
        var guest=Call(session,"SpawnDiver",1,true);
        var guestProfile=(FishingProfile)Get(guest,"<Profile>k__BackingField");
        guestProfile.Load("harbor-guest-"+Guid.NewGuid().ToString("N"));
        Set(visitor,"Diver",guest);Set(visitor,"Seat",1);Set(visitor,"Id",2);
        peers.Add(2,visitor);
        Call(session,"ArriveAtHarbor",2,visitor);
        var guestCard=(CoopSession.Berth)Get(Get(visitor,"Harbor"),"card");
        var guestMotor=guestProfile.GetComponent<BoatTestPlayer>();
        Check(!guestProfile.AtHarbor && guestCard.dock==0 && !p.AtHarbor && !guestCard.planted && art.Count==1 &&
            guestMotor.DeckFrame==boat.transform,"late join boards the active vessel without moving its pilot");
        Call(session,"UpdateWinch");
        Check(p.Boat.AllAboard && !p.Boat.Uncrewed,"late crew member already counted aboard");
        Call(session,"HarborArt");
        Check(Plot(1).gameObject.activeInHierarchy && Plot(1).GetComponentsInChildren<Collider>().Length>0 &&
            Plot(1).GetComponentsInChildren<Renderer>().Any(x=>!x.forceRenderingOff),"nearby helm keeps lodge and guest floor visible");
        Check(guestCard.shipDock==0 && !boat.PassagePoint.HasValue,"late join leaves active fishing boat at sea");
        Call(session,"BoardAtPier",visitor);
        Check(!guestProfile.AtHarbor && guestCard.dock==0 && boat.Driver==1,
            "late join cannot create another ship or claim the boat at sea");
        DockByHelm();
        var sharedPoint=home.World(home.book.Plan.Desk-Vector3.up*.95f+Vector3.forward*.91f);
        Check((int)Call(session,"HarborPoint",guestCard,sharedPoint)==-1 &&
            (bool)Call(session,"CanStudy",guestCard,sharedPoint),"shared desk opens the full lodge menu on return");
        motor.AcceptReplicaPose(pier,Vector3.zero,0,null);
        peers.Remove(2);
        guestProfile.gameObject.SetActive(false);
        Destroy(guestProfile.gameObject);
        Sync();
        Check(home.dock==1 && Vector3.Distance(motor.transform.position,pier)<1,"shared pier remains and boat redocks when last sailor disconnects");
        Walk();Act(1);
        Deck();
        var species=new[]{"Goldfin","EmberPerch","LanternJaw","ReefRunner","Sailfin","TwilightRay"}
            .Select(x=>AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/BelowTheSurface/Items/"+x+".asset")).ToArray();
        int[] odds={176,76,36,16,6,2,0};
        var histogram=new int[8];
        for(int n=0;n<10000;n++){FishCatch f=default;f.RollMutation(n);histogram[f.mutation]++;}
        Check(histogram.SequenceEqual(new[]{9823,100,40,20,10,4,2,1}),"all mutation intervals");
        // Size and capacity are independent. A 1.22 m specimen exceeds
        // the 1.20 m starter lagoon even with all six spaces empty.
        var oversized=new FishCatch(species[5],1.22f,5);
        bag.ApplyNetworkSlots(new[]{new InventorySlot(species[5],1,oversized)},0);
        Act(2,0);
        Check(h.tank.Count==0 && bag.FishCount==1 && bag.SelectedSlot.HeldLength==oversized.length,
            "oversized starter fish stays in the pack");
        for(int j=0;j<7;j++)
        {
            var fish=new FishCatch(species[j%6],.75f+.07f*j,5){iced=j==2,gale=j==6,stormTint=2};
            fish.RollMutation(odds[j]);
            bag.ApplyNetworkSlots(new[]{new InventorySlot(species[j%6],1,fish)},0);
            Act(2,0);
            if(j<6)Check(h.tank.Count==j+1 && bag.FishCount==0 && h.tank[j].fish.Appearance==fish.Appearance,"deposit "+j);
            else Check(h.tank.Count==6 && bag.FishCount==1,"full tank preserves held fish");
        }
        var before=p.TotalCaught;
        bag.ApplyNetworkSlots(Array.Empty<InventorySlot>(),-1);
        Act(3,0);
        Check(bag.FishCount==1 && h.tank.Count==5 && p.TotalCaught==before,"withdraw without new XP");
        var key=Get(p,"saveKey").ToString();
        var dataBefore=PlayerPrefs.GetString(key);
        object restored=JsonUtility.FromJson(dataBefore,Get(p,"data").GetType());
        Check(((HarborLog)Get(restored,"harbor")).tank.Count==5,"island survives profile round trip");
        Check(PlayerPrefs.GetString(key).Contains("mutation"),"save contains variants");
        var mirror=JsonUtility.FromJson<CoopSession.Berth>(JsonUtility.ToJson(home));
        Check(mirror.book.tank.Count==5 && mirror.book.tank[1].fish.iced,"co-op island serialization");
        mirror.id=42;mirror.name="Visitor";
        Call(session,"ReadHarbor",JsonUtility.ToJson(mirror));
        var islands=(IDictionary)Get(session,"berths");
        Check(((CoopSession.Berth)islands[42]).book.tank[1].fish.iced,"receive guest collection");
        Call(session,"ReadHarbor",JsonUtility.ToJson(new CoopSession.Berth{id=42}));
        Check(!islands.Contains(42),"remove guest on disconnect");
        p.PearlReward(800000);
        for(int n=0;n<11;n++)
        {
            long bal=p.Balance;
            Act(4,n);Act(4,n);
            Check(h.Owns(n) && bal-p.Balance==HarborLog.costs[n],"purchase once "+n);
        }
        for(int n=1;n<=5;n++)
        {
            Act(5,n);Check(h.vessel==n,"change vessel "+n);
        }
        Act(6,3);
        Check(h.paint==3 && h.vessel==5,"livery and fleet");
        Act(7,8);Check(h.title==0,"locked title denied");
        Act(10,0);p.NoteSpecimen(new FishCatch(species[0],1.22f,4));
        Call(session,"SettleCup");
        Check(h.cups==1 && p.cupScore==122,"settle catch cup");
        Act(7,9);Check(h.title==9,"winner title");
        p.EquipSuit(p.Catalog.suits[^1].id);Sync();Act(11);
        Check(home.active>0,"seeded uncharted route "+Get(session,"telegram")+" limit "+p.DepthLimit);
        Call(session,"HarborArt");
        Act(12);Check(home.active==0,"cancel route");
        var d=Get(peer,"Diver");
        var wet=motor.GetComponent<PlayerVitals>();
        int prior=h.charts;
        h.pages=63;
        Deck();
        Act(11);
        for(int idx=0;idx<4;idx++)
        {
            Check(home.active>0,"route station placed "+idx);
            Call(session,"HarborArt");
            var point=(Vector3)typeof(CoopSession).GetMethod("RelicAt",BindingFlags.Static|BindingFlags.NonPublic)
                .Invoke(null,new object[]{home})+Vector3.up*.55f;
            var away=Vector3.ProjectOnPlane(point-home.goal,Vector3.up).normalized;
            motor.SetNetworkState(true,false,0);
            motor.RestoreLook(Quaternion.LookRotation(-away),0);
            motor.AcceptReplicaPose(motor.transform.position+point+away*1.35f-motor.View.position,Vector3.zero,0,null);
            wet.ApplyNetworkState(98,home.depth);
            Physics.SyncTransforms();
            Sync();
            Check(home.node==idx+1,"route cache recovered "+idx);
        }
        Check(h.openings==1 && h.charts==prior+1 && h.pages==127 && home.active==0,"drowned signal and final chamber");
        var origin=p.Boat.transform.position+Vector3.right*15;origin.y=p.SeaLevel-4;
        motor.SetNetworkState(true,false,0);
        motor.AcceptReplicaPose(origin,Vector3.zero,0,null);
        motor.RestoreLook(Quaternion.LookRotation(Vector3.right),0);
        wet.ApplyNetworkState(98,4);
        var original=new FishCatch(species[0],.57f,4){mutation=3,iced=true};
        bag.ApplyNetworkSlots(new[]{new InventorySlot(species[0],1,original)},0);
        Act(8);
        Check(h.tag?.original==original.length && bag.FishCount==0,"tagged release removes one");
        var last=school.CaptureDrops()[^1];
        Check(last.appearance==original.Appearance && last.swimming,"tag preserves weather and mutation");
        Check(h.tag.Grown(h.tag.released+86400*7).length>original.length,"offline tag growth");
        Check(school.FindDrop(motor.View,3,.55f,out int drop,p,last.id)==species[0] && school.PickUp(drop,bag) &&
            h.tag==null && bag.FishCount==1 && p.TotalCaught==before,"pickup cancels tracker without a duplicate");
        var grounds=(LegendGrounds[])Get(session,"grounds");
        var hunt=LegendHunt.All[0];
        long initial=p.Relics;
        p.ReceiveRelics(initial|hunt.Bit(0)|hunt.Bit(1)|hunt.Bit(2));
        motor.AcceptReplicaPose(grounds[0].center+Vector3.up,Vector3.zero,0,null);
        Act(9,0);
        Check(p.trial && p.HuntBits(hunt)==0,"mastery starts with separate seals");
        for(int j=0;j<5;j++)Check((bool)Call(session,"TakeSeal",d,hunt,j),"mastery seal "+j);
        Check(!p.trial && h.crowns==1 && h.perfect==1 && hunt.Count(p.Relics)>=3,"trial complete keeps relic progress");
        p.ReceiveRelics(initial);
        wet.ApplyNetworkState(98,0);Deck();
        h.crowns=127;h.events=127;
        bag.ApplyNetworkSlots(new[]{new InventorySlot(species[5],1,new FishCatch(species[5],1.20f,6){mutation=7,gale=true,stormTint=2})},0);
        Act(2,0);
        for(int j=0;j<12;j++)
            h.tank.Add(new Exhibit(species[j%6].ItemId,new FishCatch(species[j%6],.83f+.06f*(j%4),10){mutation=(byte)(j%8)}));
        DockByHelm();
        motor.AcceptReplicaPose(pier,Vector3.zero,0,null);
        Check(home.planted && Vector3.Distance(home.coast,motor.transform.position)<12,"board island");
        // Apply the twelve newly seeded display specimens before inspecting
        // the gallery. This whole exercise runs within one player frame.
        Call(session,"HarborArt");
        Physics.SyncTransforms();
        var gallery=GameObject.Find("Gallery(Clone)");
        var finish=Resources.Load<Material>("Haven/Saltglass");
        var fleet=Resources.Load<Material>("Fleet/FleetLacquer");
        Check(gallery && gallery.GetComponentsInChildren<MeshRenderer>().All(x=>x.sharedMaterials.All(y=>y==finish)) &&
            finish.GetTexture("_BaseMap")==fleet.GetTexture("_BaseMap") && finish.GetTexture("_BumpMap")==fleet.GetTexture("_BumpMap"),
            "gallery shares fleet wood and relief on the lodge shader");
        Check(gallery.GetComponentsInChildren<MeshFilter>().All(x=>x.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord2)),
            "lamp bake survived import");
        var island=((IDictionary)Get(session,"homesArt"))[1];
        var display=(IList)Get(island,"fish");
        Check(display.Count==18 && h.Count(1)==18 && h.Plan.tanks.Length==1,
            $"rear lagoon fully populated (models {display.Count}, assigned {h.Count(1)}, stored {h.tank.Count}, rooms {h.Plan.tanks.Length})");
        var lodge=(Transform)Get(island,"root");
        var desk=lodge.Find("Harbor desk");
        // The keepsake tray and the service seal have their own materials.
        var timber=desk?desk.Find("HarborDesk(Clone)"):null;
        Check(timber && desk.localPosition.x< -3 && desk.localPosition.z< -3 &&
            desk.GetComponent<BoxCollider>() && timber.GetComponentsInChildren<MeshRenderer>().Length==2 &&
            timber.GetComponentsInChildren<MeshRenderer>().All(x=>x.sharedMaterials.All(y=>y==finish)),
            "solid harbor desk in left corner uses lodge timbers");
        var coral=lodge.Find("Coral vivarium");
        Check(coral && coral.localPosition.x< -5.5f && coral.localPosition.z< -3.5f,"blue aquarium against left window bay");
        foreach(var side in new[]{-1,1})
        {
            var edge=home.World(new Vector3(0,.519f,-.58f));
            Check(Physics.Raycast(edge,home.Rotation*Vector3.right*side,out var hit,2.44f,BoatTestPlayer.EnvironmentMask)
                && hit.collider.name=="GallerySolid","curved settee on side "+side);
            Check(!Physics.CheckCapsule(home.World(new Vector3(2.98f*side,.65f,-.58f)),
                home.World(new Vector3(2.98f*side,1.58f,-.58f)),.36f,BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore),
                "open side aisle at window "+side);
        }
        var swim=typeof(CoopSession).GetMethod("SwimTank",BindingFlags.Static|BindingFlags.NonPublic);
        bool withinGlass=true;
        for(int sample=0;sample<24;sample++)
        {
            swim.Invoke(null,new object[]{island,sample*1.25f});
            for(int j=0;j<display.Count;j++)
            {
                var fish=(Transform)Get(display[j],"Item1");
                var length=(float)Get(display[j],"Item3");
                var point=fish.localPosition;
                var tank=h.Plan.tanks[0];
                var delta=point-tank.Centre;
                var margin=tank.Size*.5f-Vector3.one*length*.5f;
                withinGlass &= Mathf.Abs(delta.x)<=margin.x && Mathf.Abs(delta.y)<=margin.y && Mathf.Abs(delta.z)<=margin.z;
            }
        }
        Check(withinGlass,"eighteen swimmers stay inside rear lagoon over a full cycle");
        var target=(Transform)Get(display[0],"Item1");
        var lens=new GameObject("QA sightline").transform;
        lens.position=home.World(Vector3.up*1.8f+Vector3.forward*2.4f);
        lens.LookAt(target);
        Check(((string)Call(session,"FocusedExhibit",lens))?.EndsWith(" cm")==true,"read exhibit label");
        lens.forward=home.Rotation*Vector3.back;
        Check(Call(session,"FocusedExhibit",lens)==null,"clear label on looking away");
        Destroy(lens.gameObject);
        var top=GameObject.Find("Skirt(Clone)").GetComponentsInChildren<MeshRenderer>().Max(x=>x.bounds.max.y);
        Check(top<home.coast.y-1,"shelf stays below ocean");
        Check(Physics.Raycast(motor.transform.position+Vector3.up,Vector3.down,2,BoatTestPlayer.EnvironmentMask),"walkable landing");
        Walk();Act(1);
        Check(Vector3.Distance(motor.transform.position,p.Boat.transform.position)<10,"board home boat");
        Deck();DockByHelm();
        // Reposition the local controller before walking, including the physics
        // pose. AcceptReplicaPose only sets a remote avatar's transform.
        motor.RestoreMotion(pier,Vector3.zero,0,0,10,null);
        motor.SetNetworkState(false,true,0);
        Physics.SyncTransforms();
        for(int step=0;step<150 && home.Local(motor.transform.position).z<1.6f;step++)
            motor.StepNetworkInput(Vector2.up,0,home.heading,0,false,1f/30);
        Check(motor.IsGrounded && home.Local(motor.transform.position).z>=1.6f,$"walk between the curved couches to the rear aquarium, feet {home.Local(motor.transform.position)}, grounded {motor.IsGrounded}, menu {motor.MenuOpen}");
        for(int step=0;step<150 && home.Local(motor.transform.position).z> -7.6f;step++)
            motor.StepNetworkInput(Vector2.up,0,180+home.heading,0,false,1f/30);
        Check(motor.IsGrounded && home.Local(motor.transform.position).z<= -7.6f,"walk back through arch to the pier");
        Check((Vector3)session.WeatherShelter(home.coast+Vector3.up*2)==home.coast &&
            (Vector3)session.WeatherShelter(home.coast+Vector3.back*16)==home.coast,"roof masks weather from both inside and outside");
        Check(session.WeatherShelter(home.coast+Vector3.up*60).w==0,"no weather clipping offshore");
        Check(Resources.Load<Material>("Haven/Saltglass").shader.isSupported,"lodge finish available");
        foreach(float x in new[]{-5f,-2.21f,0f,2.21f,5f})
            foreach(float z in new[]{-4.2f,1.26f,4.1f})
                Check(Physics.Raycast(home.World(new Vector3(x,2.41f,z)),Vector3.up,4.1f,BoatTestPlayer.EnvironmentMask),
                    $"roof closed over {x} {z}");
        foreach(int id in new[]{3,4,6})
        {
            var preview=new CoopSession.Berth{book=new HarborLog(),front=id,contact=home.coast+Vector3.right*43};
            Call(session,"WatchScenery",preview);
            Check((UnityEngine.Object)Get(session,"watchArt"),"signal scenery "+id);
        }
        Call(session,"WatchScenery",home);
        Call(session,"ShowLedger");
        var ledger=(VisualElement)Get(session,"ledger");
        for(int j=7;j>=0;j--)
        {
            Set(session,"chapter",j);Call(session,"FillLedger");
            Check(ledger.Q("entries").childCount>0,"menu page "+j);
        }
        Set(session,"noticeUntil",0f);Call(session,"FillLedger");
        var doc=FindObjectsByType<UIDocument>().First(x=>x.rootVisualElement==ledger);
        ui=new RenderTexture(1536,864,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        ui.Create();doc.panelSettings.targetTexture=ui;
    }
}
#endif

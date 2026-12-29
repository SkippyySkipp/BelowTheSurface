#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;

// Two independent Play Mode sessions. The rendezvous file contains only an
// ephemeral TCP port and the disposable session code. All game state and
// requests go through the game's LAN stream and its normal message handlers.
[DefaultExecutionOrder(45)]
public sealed partial class PassagePair : MonoBehaviour
{
    const string Host="UnchartedIsolatedQA",Guest="UnchartedGuestQA",Flag="Petrel.Pair";
    const BindingFlags Any=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    const int Key=-1499002291;
    static object Get(object o,string name)
    {
        var type=o.GetType();
        var field=type.GetField(name,Any);
        if(field!=null)return field.GetValue(o);
        var prop=type.GetProperty(name,Any);
        if(prop==null)throw new MissingFieldException(type.Name,name);
        return prop.GetValue(o);
    }
    static void Set(object o,string name,object value)=>o.GetType().GetField(name,Any).SetValue(o,value);
    object Craft=>Get(s,"capsule");
    int Aboard(string seat)=>Craft==null?0:(int)Get(Craft,seat);
    static object Call(object o,string name,params object[] args)=>o.GetType().GetMethod(name,Any).Invoke(o,args);
    static string Arg(string key)
    {
        var a=Environment.GetCommandLineArgs();
        int n=Array.IndexOf(a,key);
        if(n<0 || n+1>=a.Length)throw new ArgumentException(key);
        return a[n+1];
    }
    static int Stage=>int.Parse(Arg("-pairPass"));
    static string Beacon=>Arg("-pairBeacon");
    static void Require(bool ok,string why)
    {
        if(!ok)throw new InvalidOperationException(why);
    }
    static void Guard()
    {
        Require(Application.isBatchMode && (Stage==0?Application.companyName==Host:Application.companyName==Guest)
            && Stage>=0 && Stage<=5,"Use the isolated host and guest projects");
        Require(Path.GetFileName(Beacon).StartsWith("PassagePair-") && Path.GetExtension(Beacon)==".ready" &&
            Directory.GetParent(Beacon)?.Name=="Library","Invalid rendezvous path");
        string network=File.ReadAllText("Assets/BelowTheSurface/Runtime/Multiplayer/LocalDiveNetwork.cs");
        Require(network.Contains("listener=new(IPAddress.Loopback,0)") &&
            network.Contains("discovery=new UdpClient(new IPEndPoint(IPAddress.Loopback,0))"),
            "Only run from the isolated loopback copies");
    }
    public static void Run()
    {
        Guard();
        // Finish startup search callbacks before reloading the script domain.
        EditorApplication.delayCall+=()=>EditorApplication.delayCall+=StartScene;
    }
    static void StartScene()
    {
        EditorSceneManager.OpenScene("Assets/BelowTheSurface/Scenes/OceanTest.unity");
        // The 84-second shoal should be timed against a real connection,
        // never against a cold editor import. Prepare the first observer in
        // Edit mode, then enter Play mode only once the captain is underway.
        if(Stage==1)
        {
            string file=Beacon;
            double deadline=EditorApplication.timeSinceStartup+610, next=0;
            void JoinWhenReady()
            {
                double now=EditorApplication.timeSinceStartup;
                if(now<next)return;
                next=now+.15;
                if(!File.Exists(file))
                {
                    if(now<deadline)return;
                    EditorApplication.update-=JoinWhenReady;
                    Debug.LogError("PAIR TIMEOUT 1 awaiting captain admission");
                    EditorApplication.Exit(4);
                    return;
                }
                EditorApplication.update-=JoinWhenReady;
                EnterDive();
            }
            EditorApplication.update+=JoinWhenReady;
            Debug.Log("PAIR READY 1");
            return;
        }
        EnterDive();
    }
    static void EnterDive()
    {
        SessionState.SetBool(Flag,true);
        EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Prepare()
    {
        if(!SessionState.GetBool(Flag,false))return;
        try
        {
            Guard();
            // DiveDisplay.Install skips batch runs. Pause UI uses its pipeline
            // and audio settings on both host and guest, as in an actual game.
            if(!DiveDisplay.Active)new GameObject("Pair display").AddComponent<DiveDisplay>();
            if(Stage==0)
            {
                Require(!File.Exists(Beacon),"Stale session");
                int slot=UnityEngine.Random.Range(1500000000,1800000000);
                Require(!DiveDisplay.HasWorld(slot),"Occupied host slot");
                DiveDisplay.SaveSlot=slot;
                PlayerPrefs.SetInt(DiveDisplay.SlotKey(slot)+".shelfSeed",Key);
            }
            else
            {
                DiveDisplay.SaveSlot=-UnityEngine.Random.Range(1100000000,1400000000);
                Require(!DiveDisplay.HasWorld(DiveDisplay.SaveSlot),"Occupied guest slot");
                var lines=File.ReadAllLines(Beacon);
                var tcp=new TcpClient();
                tcp.Connect(IPAddress.Loopback,int.Parse(lines[0]));
                DiveDisplay.SessionCode=lines[1];
                DiveDisplay.GuestConnection=new DiveStream(tcp);
            }
        }
        catch(Exception e){Debug.LogError("PAIR SETUP "+e);EditorApplication.Exit(3);}
    }
    [RuntimeInitializeOnLoadMethod]
    static void Begin()
    {
        if(!SessionState.GetBool(Flag,false))return;
        SessionState.EraseBool(Flag);
        var guard=new GameObject("Two-process crossing");
        DontDestroyOnLoad(guard);
        guard.AddComponent<PassagePair>();
    }

    CoopSession s;
    BoatTestPlayer skipper,visitor;
    TideVault Wreck=>Get(s,"Wreck") as TideVault;
    HarborLog Mine=>Get(s,"OwnBerth") is object b?Get(b,"book") as HarborLog:null;
    static BoatTestPlayer Motor(object peer)=>(BoatTestPlayer)Get(Get(peer,"Diver"),"Motor");
    string phase;
    float limit;
    bool stagePoses;
    bool archRun,wetCaptain;
    Vector3 archTarget;
    int archFrames;
    float worstFrame;
    DivePlot sharedWreck;
    bool springStop,tankStop,filmStop,netStop;
    Vector3 supply;
    static void AtTap(BoatTestPlayer body,Vector3 site,float side)
    {
        var aim=site+Vector3.up*.397f;
        var offset=new Vector3(side,.95f,-1.36f);
        body.RestoreLook(Quaternion.LookRotation(new Vector3(-side,0,1.36f)),
            Mathf.Asin(.95f/offset.magnitude)*Mathf.Rad2Deg);
        Pose(body,aim+offset,aim,true);
    }
    void AtSign(BoatTestPlayer body,HarborLog log,float side)
    {
        if(!body)return;
        var course=log.Course;
        var point=sharedWreck.Post;
        var offset=new Vector3(side,0,-1.91f);
        if(course.active && !course.Returning)
        {
            int sign=course.Target;
            point=course.step==3?course.Goal(sharedWreck,FulmarLine.Clock):sharedWreck.Point(BottleRoute.Mark(sign));
            offset=BottleRoute.Face(sign)*1.661f;
        }
        // Steer the body as well as the child view on both copies. The
        // regular owner input contains the motor yaw, not a camera transform.
        body.RestoreLook(Quaternion.LookRotation(-offset),0);
        Pose(body,point+offset,point);
    }
    int checks;
    void Step(string label,float seconds=30)
    {
        phase=label;
        limit=Time.realtimeSinceStartup+seconds;
        Debug.Log("PAIR "+Stage+" "+phase);
    }
    void Check(bool ok,string why){Require(ok,why);checks++;}
    // Report the same observed public fields on both sides, without account IDs
    // or the private chart. The test runner compares the two independent logs.
    static void PierSnapshot(CoopSession.Berth berth)
    {
        Debug.Log(FormattableString.Invariant($"PAIR DOCK {berth.seat} {berth.book.Lab.Broods.Count} {berth.book.Loft.regatta} {berth.coast.x:R} {berth.coast.y:R} {berth.coast.z:R}"));
    }
    static void TankSnapshot(CoopSession.Berth house,Exhibit display)
    {
        Debug.Log(FormattableString.Invariant($"PAIR TANK {house.tankRevision} {display.aquarium} {display.fish.exhibitId} {display.species} {display.fish.length:F3} {display.fish.mutation}"));
    }
    static void Choose(Button button)
    {
        Require(button!=null && button.enabledInHierarchy,"Expected an enabled crew aquarium control");
        button.Focus();
        using var evt=NavigationSubmitEvent.GetPooled();
        evt.target=button;
        button.SendEvent(evt);
    }
    static void Pose(BoatTestPlayer body,Vector3 point,Vector3 aim,bool keepAir=false)
    {
        var cc=body.GetComponent<CharacterController>();
        if(cc)cc.enabled=false;
        body.transform.position+=point-body.View.position;
        if(cc)cc.enabled=true;
        body.SetNetworkState(true,false,0);
        body.View.LookAt(aim);
        var air=body.GetComponent<PlayerVitals>();
        air.ApplyNetworkState(keepAir?air.Oxygen:31,body.GetComponent<FishingProfile>().SeaLevel-point.y);
    }
    void Update()
    {
        if(fleetRun && s)ObserveFleet();
        if(limit>0 && (!s || !s.enabled || !string.IsNullOrEmpty(DiveDisplay.SessionError)))
        {
            Debug.LogError("PAIR DISCONNECTED "+Stage+" "+phase+" "+DiveDisplay.SessionError);
            limit=0;EditorApplication.Exit(6);return;
        }
        if(limit>0 && Time.realtimeSinceStartup>limit)
        {
            Debug.LogError("PAIR TIMEOUT "+Stage+" "+phase+" "+DiveDisplay.SessionError);
            var who=skipper?visitor:s?(BoatTestPlayer)Get(Get(s,"local"),"Motor"):null;
            if(who && Wreck is TideVault site)
            {
                var breath=who.GetComponent<PlayerVitals>();
                var log=skipper?who.GetComponent<FishingProfile>().Harbor:Mine;
                Debug.Log($"PAIR eye={who.View.position-site.origin} goal={archTarget-site.origin} wet={breath.HeadUnderwater} depth={breath.DepthMeters:F2} oxygen={breath.Oxygen:F2} charted={log?.Charted(site)} pin={log?.trackPetrel}");
            }
            limit=0;EditorApplication.Exit(4);return;
        }
        if(filmStop || springStop || tankStop || netStop)
        {
            var guestBody=skipper?visitor:(BoatTestPlayer)Get(Get(s,"local"),"Motor");
            if(!guestBody)return;
            if(netStop)
            {
                var point=Wreck.reef.Target(0,0);
                var offset=new Vector3(.13f,.78f,-1.55f);
                guestBody.RestoreLook(Quaternion.LookRotation(new Vector3(-offset.x,0,-offset.z)),
                    Mathf.Asin(offset.y/offset.magnitude)*Mathf.Rad2Deg);
                Pose(guestBody,point+offset,point);
            }
            else if(filmStop)
            {
                var point=Wreck.origin+CoopSession.PetrelLens;
                var offset=new Vector3(-.606f,.757f,-1.082f);
                guestBody.RestoreLook(Quaternion.LookRotation(new Vector3(-offset.x,0,-offset.z)),
                    Mathf.Asin(offset.y/offset.magnitude)*Mathf.Rad2Deg);
                Pose(guestBody,point+offset,point);
            }
            else if(springStop)
            {
                var vent=Wreck.survey.spring;
                Pose(guestBody,vent+new Vector3(0,1.84f,-2.86f),vent+Vector3.up);
            }
            else
            {
                AtTap(guestBody,supply,.84f);
                if(skipper)AtTap(skipper,supply,-.84f);
            }
            Physics.SyncTransforms();
            return;
        }
        if(sharedWreck!=null && !skipper && Mine is HarborLog replica)
        {
            AtSign((BoatTestPlayer)Get(Get(s,"local"),"Motor"),replica,.65f);
            Physics.SyncTransforms();
            return;
        }
        if(sharedWreck!=null && skipper && visitor)
        {
            AtSign(skipper,skipper.GetComponent<FishingProfile>().Harbor,-.65f);
            AtSign(visitor,visitor.GetComponent<FishingProfile>().Harbor,.65f);
            Physics.SyncTransforms();
            return;
        }
        if(!stagePoses || !s || Wreck is not TideVault v)return;
        var o=v.origin;
        if(archRun && visitor)
        {
            // Only the skipper is stationed. Let the visitor's live
            // CharacterController meet the arch on every stroke. Do not
            // write their vitals or the guest's replicated pose.
            Pose(skipper,o+TideVault.Center+new Vector3(-1.04f,wetCaptain?2.44f:3.36f,0),o+Vector3.up*3.34f,true);
            var cc=visitor.GetComponent<CharacterController>();
            var travel=archTarget-visitor.View.position;
            cc.Move(Vector3.ClampMagnitude(travel,Mathf.Min(.14f,Time.deltaTime*2.78f)));
            archFrames++;
            worstFrame=Mathf.Max(worstFrame,Time.unscaledDeltaTime);
            return;
        }
        Pose(skipper,o+TideVault.Center+3.36f*Vector3.up,o+Vector3.up*3.34f);
        if(visitor)Pose(visitor,o+new Vector3(0,1.46f,-1.86f),o+(v.open?TideVault.Scroll:TideVault.Wheel));
        Physics.SyncTransforms();
    }
    IEnumerator SwimArch(HarborLog guest,HarborLog captain,TideVault site)
    {
        // Rendezvous at each end through the normal tracking control. No
        // state or additional test channel is shared between processes.
        Step("waiting for the guest at the Petrel");
        while(!guest.trackPetrel)yield return null;
        Check(captain.Charted(site) && !guest.Charted(site) && !site.open,"late guest did not inherit the captain's clue");
        var outside=site.origin+TideVault.Entry;
        var chamber=site.origin+TideVault.Center;
        var inside=chamber+Vector3.up*TideVault.Entry.y;
        var air=visitor.GetComponent<PlayerVitals>();
        var suit=visitor.GetComponent<FishingProfile>();
        var other=skipper.GetComponent<PlayerVitals>();
        Check(air.enabled && !air.GodMode && !air.UnlimitedOxygen,"live authoritative breathing");
        float begin=Time.realtimeSinceStartup;
        Pose(visitor,outside,inside);
        air.ApplyNetworkState(64,suit.SeaLevel-outside.y);
        archRun=true;
        archTarget=outside;
        Step("visitor reads the entrance lamp");
        while(guest.trackPetrel || air.Oxygen>62)yield return null;
        Check(air.HeadUnderwater && other.HeadUnderwater==false && !guest.Charted(site) && !site.open &&
            !suit.OverLimit,"underwater drain, no distant wheel or chart");
        Step("swim in under the lip");
        archTarget=inside;
        while((visitor.View.position-archTarget).sqrMagnitude>.0144f)yield return null;
        Check(air.HeadUnderwater && !guest.Charted(site),"inside the arch below the pool");
        archTarget=chamber+Vector3.up*(TideVault.Waterline-.18f);
        while((visitor.View.position-archTarget).sqrMagnitude>.0064f)yield return null;
        Check(!guest.Charted(site) && site.Bell(visitor.View.position)==0 && air.HeadUnderwater,
            "the guest has not learned the columns below the meniscus");
        float wet=air.Oxygen;
        wetCaptain=true;
        archTarget=chamber+Vector3.up*(TideVault.Waterline+.48f);
        Step("visitor surfaces while skipper dives");
        while(!guest.trackPetrel || air.Oxygen<wet+11)yield return null;
        Check(site.Bell(visitor.View.position)>.9f && !air.HeadUnderwater && other.HeadUnderwater &&
            air.DepthMeters>1 && suit.PressureDepth>1 && !suit.OverLimit && guest.Charted(site) &&
            captain.Charted(site) && !guest.HasTracing(site) && !guest.returnPlan,
            "breath restored under pressure, only a chart learned");
        float dry=air.Oxygen;
        wetCaptain=false;
        Step("swim out the same passage");
        archTarget=inside;
        while((visitor.View.position-archTarget).sqrMagnitude>.0144f)yield return null;
        archTarget=outside;
        while((visitor.View.position-outside).sqrMagnitude>.0144f || guest.trackPetrel)yield return null;
        Check(air.HeadUnderwater && !other.HeadUnderwater && guest.Charted(site) && !site.open,
            "both independent waterlines restored at the exit");
        Debug.Log($"PAIR ARCH host elapsed={Time.realtimeSinceStartup-begin:F2}s frames={archFrames} peakFrame={worstFrame*1000:F1}ms wet={wet:F2} dry={dry:F2}");
        archRun=false;
        Step("waiting on the final wheel");
    }
    IEnumerator WatchArch()
    {
        var site=Wreck;
        var motor=(BoatTestPlayer)Get(Get(s,"local"),"Motor");
        var air=motor.GetComponent<PlayerVitals>();
        var visitors=(IDictionary)Get(s,"avatars");
        var origin=site.origin;
        var entry=origin+TideVault.Entry;
        var art=(Transform)Get(Get(s,"wreckArt"),"root");
        void Pin()=>Call(s,"Send",new CoopInput{type="harbor",slot=40});
        HarborLog Captain()=>((CoopSession.Berth)((IDictionary)Get(s,"berths"))[1]).book;
        bool CaptainWet()=>visitors.Contains(1) && ((PlayerVitals)Get(visitors[1],"Vitals")).HeadUnderwater;
        Step("cold arrival under the occupied Petrel arch");
        while(!Captain().Charted(site) || !visitors.Contains(1) || CaptainWet() || !air.HeadUnderwater ||
            (motor.View.position-origin).sqrMagnitude>16)yield return null;
        Check(!Mine.Charted(site) && !Mine.trackPetrel && !Mine.HasTracing(site) && !Mine.returnPlan &&
            !Mine.returnComputer && !air.enabled,"personal chart, gear and replicated breathing");
        float begin=Time.realtimeSinceStartup;
        Pin();
        Step("observe the kelp lamp from the water");
        while((motor.View.position-entry).sqrMagnitude>.25f || !Mine.trackPetrel || air.Oxygen<45)yield return null;
        var trim=art.GetComponentsInChildren<MeshRenderer>().FirstOrDefault(r=>r.name=="MarineVaultGrottoTrim");
        var props=new MaterialPropertyBlock();
        if(trim)trim.GetPropertyBlock(props);
        var meniscus=art.Find("Meniscus");
        Check(trim && trim.enabled && props.GetFloat("_Power")>0 && meniscus &&
            Mathf.Abs(meniscus.position.y-origin.y-TideVault.Waterline)<.001f &&
            art.GetComponentsInChildren<ParticleSystem>().Length>=3,"kelp lamp trim, breath streams and correct water plane");
        Check(air.HeadUnderwater && air.DepthMeters>1 && !Mine.Charted(site),"entry is below the waterline");
        float wet=air.Oxygen;
        Call(s,"Send",new CoopInput{type="tidevault",slot=3,revision=site.revision});
        yield return new WaitForSecondsRealtime(.37f);
        Pin();
        Step("follow the entrance to the air bell");
        while(!Mine.Charted(site) || Mine.trackPetrel || air.HeadUnderwater || air.Oxygen<wet+5 ||
            !CaptainWet() || site.Bell(motor.View.position)<.9f)yield return null;
        var hint=(string)Call(s,"VaultReading");
        Check(hint!=null && hint.Contains("Breathing") && hint.Contains(site.Read(true)) &&
            !Mine.HasTracing(Wreck) && !Mine.returnPlan && !Wreck.open && air.DepthMeters>1,
            "breath and readable columns without an unlock");
        int studs=0;
        for(int n=0;n<art.childCount;n++)
            if(art.GetChild(n).name.StartsWith("MarineVaultStud",StringComparison.Ordinal))studs++;
        Check(studs==site.Digit(0,true)+site.Digit(1,true)+site.Digit(2,true),"real tally matches the shared clue");
        float dry=air.Oxygen;
        Pin();
        Step("observe return to open water");
        while(!Mine.trackPetrel || (motor.View.position-entry).sqrMagnitude>.25f || !air.HeadUnderwater || CaptainWet())yield return null;
        Check(Mine.Charted(site) && !Wreck.open && !Mine.returnPlan && !Captain().returnPlan,
            "the chart survives the swim back through the arch");
        Pin();
        while(Mine.trackPetrel || (motor.View.position-origin).sqrMagnitude>16)yield return null;
        Debug.Log($"PAIR ARCH guest elapsed={Time.realtimeSinceStartup-begin:F2}s wet={wet:F2} dry={dry:F2}");
    }
    IEnumerator Start()
    {
        Step("loading OceanTest",75);
        s=FindAnyObjectByType<CoopSession>();
        fleetRun=Environment.GetCommandLineArgs().Contains("-pairFleet");
        var test=fleetRun?FleetSteps():Stage==0?HostRoute():GuestRoute();
        while(true)
        {
            bool more;
            try { more=test.MoveNext(); }
            catch(Exception e){Debug.LogError("PAIR FAIL "+Stage+" "+phase+" "+e);EditorApplication.Exit(5);yield break;}
            if(!more)break;
            yield return test.Current;
        }
        Debug.Log($"PAIR PASS {Stage} checks={checks}");
        EditorApplication.Exit(0);
    }
    IEnumerator HostRoute()
    {
        var network=(LocalDiveNetwork)Get(s,"lan");
        Check(network!=null,"No LAN host");
        var listener=(TcpListener)Get(network,"listener");
        var endpoint=(IPEndPoint)listener.LocalEndpoint;
        Check(endpoint.Address.Equals(IPAddress.Loopback),"Nonlocal listener");
        var peers=(IDictionary)Get(s,"peers");
        skipper=Motor(peers[1]);
        var profile=skipper.GetComponent<FishingProfile>();
        while(!profile.AtHarbor)yield return null;
        profile.GuideRequest(FishingProfile.Lesson.Skip);
        Check(OceanRenderer.Active.FloorSeed==Key,"Unexpected floor");
        FleetPaint.Refresh();
        FleetPaint.Load("captain",Path.Combine("Library","Keel"+System.Guid.NewGuid().ToString("N")+".json"));
        Check(FleetPaint.Save(new FleetPaint.Record{owner="captain",designs={823}}) && FleetPaint.Equip(823),"Captain equips private collection");
        while(((CoopSession.Berth)((IDictionary)Get(s,"berths"))[1]).keelDesign!=823)yield return null;
        Call(s,"LeavePier",Get(s,"primary"));
        Call(s,"SetSail",peers[1]);
        while(Wreck==null)yield return null;
        var v=Wreck;
        for(int i=0;i<3;i++)for(int n=0;n<5 && v.Digit(i)!=v.Digit(i,true);n++)
            Check(v.Turn(i,v.revision),"Dial");
        int before=v.revision;
        Check(!v.open && v.tumblers==v.combination,"Final wheel prepared");
        profile.SaveHarbor();
        stagePoses=true;
        Step("captain reaches the air pocket ahead of the first guest");
        while(!profile.Harbor.Charted(v) || Get(s,"wreckArt")==null)yield return null;
        Check(!profile.Harbor.returnPlan && !profile.Harbor.HasTracing(v),"a closed latch cannot issue a tracing");
        // Start a real pass before admitting the late observer. Restore the
        // ordinary sun immediately, leaving the passage's own clock running.
        var ocean=OceanRenderer.Active;
        float oldSun=ocean.SolarOffset;
        ocean.SolarOffset+=(1-MidnightShoal.Day(ocean))*ocean.solarPeriod;
        Set(s,"nextPass",0f);
        Call(s,"SimulateMigration");
        ocean.SolarOffset=oldSun;
        var shoal=(Migration)Get(s,"migration");
        Check(shoal.id==MidnightShoal.Id && ((IList)Get(Get(s,"school"),"escorts")).Count==3,
            "midnight school and its three real escorts precede the first guest");
        Debug.Log($"PAIR LIGHTS host start={shoal.start:F3} crest={MidnightShoal.Water(shoal,.48f)}");
        File.WriteAllLines(Beacon+".tmp",new[]{endpoint.Port.ToString(),network.Code});
        File.Move(Beacon+".tmp",Beacon);
        string identity=null;
        for(int visit=1;visit<=5;visit++)
        {
            // A new Unity process must finish its package scan before joining.
            // Once admitted, each action retains its own gameplay deadline.
            Step("waiting for guest "+visit,610);
            int id=visit+1;
            int pending=0;
            while(!peers.Contains(id))
            {
                if(pending!=network.Guests.Count)
                {
                    pending=network.Guests.Count;
                    Debug.Log("PAIR pending "+pending+" for "+visit);
                }
                yield return null;
            }
            var peer=peers[id];
            string current=(string)Get(peer,"Identity");
            identity??=current;
            Check(current==identity,"Returning guest identity");
            visitor=Motor(peer);
            var guest=visitor.GetComponent<FishingProfile>();
            var record=guest.Harbor;
            guest.GuideRequest(FishingProfile.Lesson.Skip);
            Check(guest.Harbor.returnPlan==(visit>=3),"Guest plan before visit "+visit);
            Check(!profile.Harbor.returnPlan,"Plan leaked to skipper");
            Check(record.returnComputer==(visit==5),"Private gauge before visit "+visit);
            Check(record.Charted(v)==(visit>1),"private air chart before visit "+visit);
            Check(v.open==(visit!=1),"Latch before visit "+visit);
            Step("guest alongside "+visit);
            Call(s,"SetSail",peer);
            yield return null;
            if(visit<=3)
            {
                Update();
                Check(!skipper.GetComponent<PlayerVitals>().HeadUnderwater &&
                    visitor.GetComponent<PlayerVitals>().HeadUnderwater,"Independent air");
                int target=(int)Call(s,"VaultTarget",Get(peer,"Diver"),v);
                Check(target==(v.open?4:3),"Server target "+target);
            }
            if(visit==1)
            {
                var route=SwimArch(record,profile.Harbor,v);
                while(route.MoveNext())yield return route.Current;
            }
            void Helm(int op)=>Call(s,"PressureOrder",1,peers[1],new CoopInput{
                slot=op,revision=(int)Get(s,"pressureNumber")});
            if(visit==3)
            {
                Step("launch survey tender");
                yield return new WaitForSecondsRealtime(.94f);
                stagePoses=false;
                var hull=profile.Boat;
                hull.AnchorDown=1;hull.Underway=false;
                void Board(BoatTestPlayer who,int seat)
                {
                    who.Board(hull.PlayerSpawns[seat]);
                    who.SetNetworkState(false,true,0);
                    who.AcceptReplicaPose(who.transform.position,Vector3.zero,0,hull.GetComponent<Rigidbody>());
                    who.GetComponent<PlayerVitals>().ApplyNetworkState(80,0);
                }
                Board(skipper,0);Board(visitor,1);visitor.CorrectOwner();
                Physics.SyncTransforms();
                Step("market at anchor");
                var chart=(CoopSession.Berth)((IDictionary)Get(s,"berths"))[1];
                void Market(int operation)=>Call(s,"HarborOrder",1,peers[1],new CoopInput{
                    slot=121,specimen=operation,aquarium=0,revision=chart.packSerial});
                Market(100);
                Check(chart.offshoreMarket && chart.pack is {trial:true},"call market at anchor");
                float diagnose=Time.realtimeSinceStartup+3;
                while(chart.pack.second==0)
                {
                    if(Time.realtimeSinceStartup>diagnose)
                    {
                        diagnose+=6;
                        Check(peers.Contains(id),"visitor disconnected at anchor");
                        Debug.Log($"PAIR market seat={visitor.Aboard} deck={visitor.DeckFrame==hull.transform} helm={Call(s,"AtChartDesk",Get(peers[1],"Diver"))} guest={Call(s,"AtChartDesk",Get(peer,"Diver"))} dock={record!=null} stamp={chart.packSerial}");
                    }
                    yield return null;
                }
                Check(chart.pack.version==2 && chart.pack.second==1,"guest winch received exactly once");
                Step("pilot selects footing");
                IEnumerator Press(int key)
                {
                    yield return new WaitForSecondsRealtime(.24f);
                    Market(key);
                }
                for(int i=0;i<4 && chart.pack.List!=0;i++)yield return Press(0);
                for(int i=0;i<4 && chart.pack.Channel!=chart.pack.third;i++)yield return Press(2);
                yield return Press(3);
                Check(chart.pack.leg==1 && chart.stepUntil>Time.time,"planted first stride on authority");
                yield return new WaitForSecondsRealtime(2.6f);
                Step("guest acknowledges footing");
                while(chart.pack.second==0)yield return null;
                Market(-1);
                Check(!chart.offshoreMarket && chart.pack==null,"retire market before tender");
                Board(skipper,0);Board(visitor,1);visitor.CorrectOwner();
                profile.Harbor.fleet|=16;profile.Harbor.recorder=3;profile.Harbor.railPass=4;
                Physics.SyncTransforms();
                Helm(1);
                Check(Craft!=null && skipper.Pressurized && Aboard("pilot")==1,"Launched Pelican");
                Step("waiting for guest to board");
                while(Aboard("navigator")!=id)yield return null;
                Check(visitor.Pressurized,"Navigator seated on authority");
                // Wait for the navigator to acknowledge the seat and mark the wreck.
                // A wall-clock delay can expire before the other editor handles the seat packet.
                Step("waiting for navigator bearing");
                while(Craft!=null && Aboard("navigator")==id && (Vector3)Get(Craft,"mark")==default)yield return null;
                Check(Craft!=null && Aboard("navigator")==id && (Vector3)Get(Craft,"mark")==Wreck.origin,
                    "Navigator bearing, docked "+guest.AtHarbor+" dead "+visitor.GetComponent<PlayerHealth>().IsDead+
                    " guest "+peers.Contains(id)+" craft "+JsonUtility.ToJson(Craft));
                yield return new WaitForSecondsRealtime(.41f);
                Check(Aboard("pilot")==1 && Mathf.Abs((float)Get(Craft,"speed"))<.01f &&
                    Mathf.Abs((float)Get(Craft,"vertical"))<.01f,"Navigator cannot move craft");
                Helm(6);
                Check(Aboard("pilot")==id && Aboard("navigator")==1,"Delegated helm "+JsonUtility.ToJson(Craft));
                Step("guest in command");
            }
            if(visit==4)
            {
                Check(Aboard("pilot")==1 && !visitor.Pressurized,"Rejoin does not take back helm");
                Step("late observer",45);
                bool arrivalPin=record.trackPetrel;
                while(peers.Contains(id) && record.trackPetrel==arrivalPin)yield return null;
                Check(peers.Contains(id) && visitor,"guest acknowledged the live craft before recovery");
                Set(Craft,"battery",0f);
                while(Craft!=null)yield return null;
                Check(!skipper.Pressurized && !skipper.RaftSeat && !visitor.Pressurized,"Recovery clears seats on authority");
                profile.Harbor.house=3;
                profile.Harbor.Arrange();
                Set(s,"nextHarbor",0f);
                Step("guest helms the final approach");
                Check(peers.Contains(id) && visitor,"guest still connected after recovery");
                var hull=profile.Boat;
                var port=(CoopSession.Berth)((IDictionary)Get(s,"berths"))[1];
                var berth=(Vector3)typeof(CoopSession).GetMethod("Slip",BindingFlags.Static|BindingFlags.NonPublic)
                    .Invoke(null,new object[]{port,hull});
                var steering=hull.GetComponent<BelowTheSurface.Boats.BoatController>();
                // Stage the last three metres in open water. The guest must
                // claim the wheel and request docking on the real connection.
                steering.PlaceMoored(berth+port.Rotation*Vector3.back*3,port.Rotation*Quaternion.Euler(0,90,0));
                hull.Manual=true;
                hull.AutoDrop=false;
                hull.WinchDirection=0;
                hull.AnchorDown=0;
                hull.Underway=true;
                void AtStation(BoatTestPlayer actor,Vector3 feet)
                {
                    actor.RestoreMotion(feet,Vector3.zero,0,0,10,hull.GetComponent<Rigidbody>());
                    actor.SetNetworkState(false,true,0);
                    actor.RestoreLook(Quaternion.Euler(0,hull.transform.eulerAngles.y,0),8);
                    actor.CorrectOwner();
                }
                AtStation(skipper,hull.PlayerSpawns[0].position);
                AtStation(visitor,hull.transform.TransformPoint(hull.HelmSeat));
                while(hull.Driver!=id)
                {
                    if(!peers.Contains(id))throw new InvalidOperationException("connection closed before taking the helm");
                    yield return null;
                }
                Check(visitor.HelmBoat==hull && skipper.HelmBoat==null,"only the requesting guest is piloting");
                while(hull.Driver==id)yield return null;
                Check(hull.Driver==0 && !visitor.HelmBoat && !hull.AutoDrop && hull.WinchDirection==0 &&
                    hull.AnchorDown==0 && hull.Underway,"guest release leaves the host's anchor up");
                while(hull.Driver!=id)yield return null;
                Check(!skipper.HelmInput && visitor.HelmBoat==hull,"guest retakes the helm without locking the host");
                var card=(CoopSession.Berth)Get(Get(peer,"Harbor"),"card");
                while(!guest.AtHarbor || card.dock==0)
                {
                    if(!peers.Contains(id))throw new InvalidOperationException("connection closed before pier request");
                    yield return null;
                }
                Check(card.dock==1 && !card.planted && hull.Driver==0 && profile.AtHarbor &&
                    Vector3.Distance(hull.transform.position,berth)<.08f,"crew docked at one aligned, shared pier");
                Debug.Log("PAIR MOOR host");
                var home=(CoopSession.Berth)((IDictionary)Get(s,"berths"))[card.dock];
                bool pin=record.trackPetrel;
                while(record.trackPetrel==pin)yield return null;
                Check(!record.returnComputer,"No fitting at the pier");
                Step("fitting inside the shared lodge");
                var bench=home.World(new Vector3(0,home.book.Plan.floor+.05f,-3));
                visitor.SetNetworkState(false,true,0);
                visitor.AcceptReplicaPose(bench,Vector3.zero,0,null);
                visitor.CorrectOwner();
                while(!record.returnComputer)yield return null;
                Check(!profile.Harbor.returnComputer,"Personal fit leaves lodge owner untouched");
                Step("visitor equips a personal optic");
                int skipperLens=profile.Optic,visitorLens=guest.Optic;
                while(!card.locker && peers.Contains(id))yield return null;
                Check(card.locker && card.dressLens==visitorLens && !home.locker,"only the guest opens a locker");
                while(guest.Optic==visitorLens && card.locker && peers.Contains(id))yield return null;
                Check(card.locker && card.dressLens==guest.Optic && guest.Optic==(visitorLens==0?1:0) &&
                    !home.locker && profile.Optic==skipperLens,"visitor changes only their own optic");
                while(card.locker && peers.Contains(id))yield return null;
                Check(peers.Contains(id) && guest.Optic==visitorLens && profile.Optic==skipperLens &&
                    !home.locker && !card.locker,"both loadouts retained");
                Step("teammate lends an aquarium display",52);
                int savedReefs=record.reefOwned;
                {
                    // Seed only the visitor's private reserve. Both orders must come
                    // from the other editor via the ordinary UI and network path.
                    var kind=AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/BelowTheSurface/Items/EmberPerch.asset");
                    var sample=new FishCatch(kind,.73f,7){mutation=3,exhibitId=++record.serial};
                    var source=new Exhibit(kind.ItemId,sample);
                    int previous=home.book.tank.Count;
                    record.kept.Insert(0,source);
                    record.reefOwned|=1<<1;
                    card.tankRevision++;card.revision++;Set(s,"nextHarbor",0f);
                    Check((bool)Call(s,"LightningShelter",Get(peer,"Diver")),"shared lodge shelters the network guest while the owner is offshore");
                    while(peers.Contains(id) && home.book.tank.Count==previous)yield return null;
                    Check(peers.Contains(id) && home.book.tank.Count==previous+1 && record.kept.Contains(source) &&
                        sample.Equals(source.fish),"only a display copy crosses accounts");
                    var display=home.book.tank.Last();
                    Check(display.replica && display.lender==identity && display.aquarium==3 && display.species==kind.ItemId &&
                        display.fish.SalePrice==0 && display.fish.mutation==sample.mutation,"authenticated display entered the requested gallery");
                    TankSnapshot(home,display);
                    while(peers.Contains(id) && home.book.tank.Contains(display))yield return null;
                    Check(peers.Contains(id) && home.book.tank.Count==previous && record.kept.Remove(source) &&
                        sample.Equals(source.fish),"visitor takes down the display with the original intact");
                    while(peers.Contains(id) && home.Sponsor(3)==0)yield return null;
                    Check(peers.Contains(id) && home.Sponsor(3)==id && home.ReefStyle(3)==1 &&
                        home.book.ReefAt(3)==0 && !home.book.UnlockedReef(1),"borrowed pearl arrives without changing the captain’s save");
                    Debug.Log($"PAIR REEF {home.id} 3 {home.Sponsor(3)} {home.ReefStyle(3)}");
                    while(peers.Contains(id) && home.Sponsor(3)!=0)yield return null;
                    Check(peers.Contains(id) && home.ReefStyle(3)==0 && record.UnlockedReef(1),"loan returned to guest");
                }
                Step("personal grants at shared table");
                // Isolate the last contribution on a nearly complete crew ledger.
                // No test fixture can grant a payment directly.
                var ledger=v.sound;
                Check(ledger!=null && ledger.revision>0,"crew board active");
                ledger.board=FieldService.Target-1;
                var guestAccount=record.Service;
                long guestCash=guest.Balance,skipperCash=profile.Balance;
                int guestPoints=record.Lab.points,captainPoints=profile.Harbor.Lab.points;
                Call(s,"ServiceCredit",Get(peer,"Diver"),1,"Recovered mine pump");
                Check(ledger.board==FieldService.Target && guestAccount.share>0 && !guestAccount.paid,
                    "guest finishes a shared target, no automatic claim");
                while((guestAccount.claimed&8)==0 && peers.Contains(id))yield return null;
                Check(peers.Contains(id) && guest.Balance==guestCash+125,"visitor receives only their first tier");
                // The guest sends this claim only after checking its returned loan.
                // Earlier cleanup could revoke the test fixture in the return snapshot.
                record.reefOwned=savedReefs;
                card.tankRevision++;card.revision++;Set(s,"nextHarbor",0f);
                while(!guestAccount.paid && peers.Contains(id))yield return null;
                while(guestAccount.path!=2 && peers.Contains(id))yield return null;
                Check(guest.Balance==guestCash+1025 && record.Lab.points==guestPoints+5 && guestAccount.paid,
                    "two grants, one research payment");
                Check(profile.Balance==skipperCash && profile.Harbor.Lab.points==captainPoints &&
                    !profile.Harbor.Service.paid && profile.Harbor.Service.path==0,"owner account unchanged");
                Step("join the lodge trials",62);
                Check((bool)Call(s,"DockAt",peers[1],peers[1]),"keeper lands at home");
                // The first gallery view loads the tank, glass and both
                // parent models on the guest. Keep a bounded cold-start budget.
                Step("nursery belongs to the skipper",95);
                skipper.RestoreMotion(bench+Vector3.right*.44f,Vector3.zero,0,1,1,null);
                skipper.SetNetworkState(false,true,0);
                Physics.SyncTransforms();
                var adult=AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/BelowTheSurface/Items/Goldfin.asset");
                var dam=new Exhibit(adult.ItemId,new FishCatch(adult,.41f,10)){aquarium=1};
                var sire=new Exhibit(adult.ItemId,new FishCatch(adult,.43f,9)){aquarium=1};
                var nursery=profile.Harbor;
                // Save a public light show beside the private family tank. The
                // guest learns the current pattern, never the collection mask.
                Check(nursery.Loft.Dispatch(nursery,0,6,22,0)!=null && nursery.Loft.regatta==23 &&
                    (nursery.Loft.gleam&(1<<22))!=0,"host registers compass fins");
                nursery.tank.Add(dam);
                nursery.tank.Add(sire);
                nursery.Arrange();
                nursery.Lab.habitat=MarineLog.HomeZone(dam.fish);
                int guestCount=record.kept.Count,keptCount=nursery.kept.Count;
                var nurseryPeer=network.Guests[id];
                bool waiting=record.trackPetrel;
                yield return new WaitForSecondsRealtime(.34f);
                void Study(int slot,int a=0,int b=0)=>Call(s,"HarborOrder",1,peers[1],
                    new CoopInput{slot=slot,specimen=a,aquarium=b,revision=nursery.Lab.revision});
                Study(30,dam.fish.exhibitId,sire.fish.exhibitId);
                Check(nursery.Lab.Broods.Count==1 && nursery.Lab.Broods[0].Matches(nursery),"owner confirms the pair from inside the shared lodge");
                var cradle=nursery.Lab.Broods[0];
                string hatch=cradle.fry.fish.specimenId;
                // Advance only this synthetic fixture to the collection boundary.
                cradle.seconds=0;home.revision++;Set(s,"nextHarbor",0f);
                PierSnapshot(home);
                Debug.Log("PAIR nursery ready, shared bytes "+System.Text.Encoding.UTF8.GetByteCount(home.Snapshot(false)));
                while(record.trackPetrel==waiting && peers.Contains(id))yield return null;
                Check(peers.Contains(id) && record.trackPetrel!=waiting,"owner waits for the observer before collecting. "+nurseryPeer.Error);
                Step("captain collects the ready fry");
                Check(record.kept.Count==guestCount && nursery.Lab.Broods.Count==1 && nursery.kept.Count==keptCount &&
                    cradle.fry.fish.specimenId==hatch,"visitor cannot take or reroll the ready fry");
                Study(31);
                yield return new WaitForSecondsRealtime(.357f);
                Study(31);
                Check(nursery.Lab.hatched==1 && nursery.Lab.Broods.Count==0 && nursery.kept.Count==keptCount+1 &&
                    nursery.kept.Last().fish.specimenId==hatch,"captain receives the recorded fish exactly once");
                Step("collecting two sealed routes",45);
                void Charts(int action)=>Call(s,"HarborOrder",1,peers[1],new CoopInput{
                    slot=119,aquarium=6,specimen=action,revision=home.theatre?.version??0});
                yield return new WaitForSecondsRealtime(.4f);
                Charts(116);
                Check(home.theatre is { mode:6, stage:0 },"captain prepares the chart comparison");
                int proposer=card.seat;
                Step("waiting for a withdrawn chart and a fresh seat",85);
                while(!home.theatre.Sealed(proposer) && peers.Contains(id))yield return null;
                var rehearsal=home.theatre;
                string oldVisit=rehearsal.Visit(proposer);
                Check(peers.Contains(id) && oldVisit!=null && rehearsal.marks[proposer]==0 &&
                    !home.Snapshot(false).Contains("\"bids\""),"unrevealed plan stays off the public card");
                int sealedAt=rehearsal.version;
                Charts(27);
                Check(rehearsal.version==sealedAt && rehearsal.Sealed(proposer),"owner cannot withdraw another person's envelope");
                while(rehearsal.Sealed(proposer) && peers.Contains(id))yield return null;
                Check(peers.Contains(id) && rehearsal.stage==0 && rehearsal.Sitting(proposer) &&
                    rehearsal.version==sealedAt+1 && rehearsal.submitted==0,"visitor withdraws and keeps the seat");
                while(rehearsal.Sitting(proposer) && peers.Contains(id))yield return null;
                Check(peers.Contains(id) && rehearsal.Count==1 && rehearsal.Sitting(home.seat) &&
                    rehearsal.version==sealedAt+3 && rehearsal.submitted==0 && rehearsal.marks[proposer]==0 &&
                    !rehearsal.End,"closing the visitor's camera releases even a newly sealed entry");
                while(!rehearsal.Sitting(proposer) && peers.Contains(id))yield return null;
                Check(peers.Contains(id) && rehearsal.Visit(proposer)!=oldVisit && rehearsal.submitted==0,
                    "a rejoined chair gets a fresh visit without the abandoned entry");
                while(home.theatre.submitted==0 && peers.Contains(id))yield return null;
                Check(peers.Contains(id) && home.theatre.submitted==(1<<proposer) && home.theatre.marks[proposer]==0,
                    "guest route received without revealing its headings");
                Charts(7);
                Check(home.theatre.stage==1 && home.theatre.marks[proposer]==19 &&
                    home.theatre.marks[home.seat]==7,"both plans revealed against the same conditions");
                yield return new WaitForSecondsRealtime(.56f);
                Charts(proposer);
                Check(home.theatre.won && nursery.Theatre.Charted && nursery.Theatre.plans==20 &&
                    nursery.Theatre.Prediction==home.theatre.Rate(19) && !record.Theatre.Charted,
                    "captain files the guest route without overwriting a guest log");
                Debug.Log("PAIR SIGNAL 0 chart");
                Step("crew ready for trial");
                void Choose(int title,int key)
                {
                    int old=home.packSerial;
                    Call(s,"HarborOrder",1,peers[1],new CoopInput{slot=121,specimen=key,aquarium=title,revision=old});
                    Check(home.packSerial>old,"captain "+title+" command "+key);
                }
                yield return new WaitForSecondsRealtime(1.3f);
                Choose(2,100);
                Step("guest steers the airship",48);
                for(int n=0;n<12 && !home.pack.SkyReady;n++)
                {
                    yield return new WaitForSecondsRealtime(.33f);
                    Choose(2,HousingCheck.NextStep(home.pack));
                }
                while(home.airship==null && peers.Contains(id))yield return null;
                var flight=home.airship;
                Check(flight!=null && flight.pilot==id && !flight.Above(home.pack),"shared course starts over water");
                var takeover=new CoopInput{revision=home.packSerial,slot=home.pack.leg,specimen=home.pack.seed,rescueTarget=home.id,x=1};
                Check(!(bool)Call(s,"SteerAirship",1,peers[1],takeover) && flight.pilot==id,"captain cannot displace a steering guest");
                while(home.pack.phase==0 && peers.Contains(id))yield return null;
                Check(home.pack.phase==1 && home.pack.misses==0 && home.airship==null && flight.Valid &&
                    (flight.ground-CoopSession.PackVista.Delta(home.pack,home.pack.crater)).sqrMagnitude<4.71f,
                    "crew reached the actual ridge and moored once");
                Check(!(bool)Call(s,"SteerAirship",1,peers[1],takeover) && home.airship==null,"late steering stays retired");
                yield return new WaitForSecondsRealtime(.91f);
                Step("a guest works the receiver and guides a calf",64);
                Choose(4,100);
                while(home.pack.phase!=4 && peers.Contains(id))yield return null;
                var caseRun=home.pack;
                int start=caseRun.Patient==0?0:caseRun.Patient==1?3:7;
                Check(caseRun.phase==4 && caseRun.Records==1 && caseRun.SeenFold(start) &&
                    caseRun.SeenFold(start+caseRun.FoldCount-1) && caseRun.misses==0,
                    $"sheltered inlet and calf reached open sea, phase {caseRun.phase}, species {caseRun.Patient}, records {caseRun.Records}, notes {caseRun.brookNotes}, misses {caseRun.misses}");
                while(home.pack.foldIndex==0 && peers.Contains(id))yield return null;
                Check(home.pack.leg==0 && home.pack.SeenFold(home.pack.foldIndex-1),"guest reviewed an observation without closing the case");
                while(home.pack.foldIndex!=0 && peers.Contains(id))yield return null;
                yield return new WaitForSecondsRealtime(.79f);
                Check(home.pack.phase==4 && home.pack.leg==0,"guest cannot sign off on the case");
                Choose(4,2);
                yield return new WaitForSecondsRealtime(.88f);
                Step("crew at gallery");
                Choose(6,100);
                while(home.pack.first==0)yield return null;
                Check(home.pack.Park==0 && home.pack.version==2,"guest cannot install without invitation");
                yield return new WaitForSecondsRealtime(.33f);
                Choose(6,4);
                while(home.pack.Park==0)yield return null;
                yield return new WaitForSecondsRealtime(.54f);
                Check(home.pack.Gallery(1)==1 && home.pack.version==4,"one change from two copies of an authorized packet");
                Step("guest crane crew");
                Choose(7,100);
                while(home.pack.phase!=5)yield return null;
                yield return new WaitForSecondsRealtime(.94f);
                Check(home.pack.leg==0 && home.pack.tonnage==0,"crane operator has no sale authority");
                Choose(7,4);
                yield return new WaitForSecondsRealtime(.69f);
                Step("host directs a screening");
                Choose(8,100);
                while(home.pack.doubleAct!=1 || home.stunt.Cue(0)!=2)yield return null;
                Check(home.pack.Casting && home.stunt.actor==id && home.stunt.Matches(id,(CoopSession.Berth)Get(Get(peer,"Harbor"),"card")),
                    "guest directs the live double with their own berth");
                for(int k=0;!home.pack.done && k<42;k++)
                {
                    yield return new WaitForSecondsRealtime(.28f);
                    Choose(8,HousingCheck.NextStep(home.pack));
                }
                Check(home.pack.HasReel && home.pack.premiere>0,"first screening on the server clock");
                bool confirmed=record.trackPetrel;
                while(record.trackPetrel==confirmed)yield return null;
                Check(Time.time-home.pack.premiere>=4,"acknowledged after the first shot");
                Check(home.stunt.actor==0 && home.stunt.marks==0 && home.pack.HasReel && home.pack.doubleAct==1,
                    "guest withdrew all cues while the base reel kept playing");
                Step("first night service");
                Choose(9,100);
                for(int k=0;home.pack.phase!=1 && k<16;k++)
                {
                    yield return new WaitForSecondsRealtime(.28f);
                    Choose(9,HousingCheck.NextStep(home.pack));
                }
                while(home.pack.phase!=2 || home.pack.second!=home.pack.RailPlatform)yield return null;
                yield return new WaitForSecondsRealtime(.31f);
                Choose(9,1);
                while(!home.pack.Level)yield return null;
                yield return new WaitForSecondsRealtime(.48f);
                Check(home.pack.Charging && home.pack.phase==2,"guest operates valves but cannot change timetable");
                Choose(9,3);
                while(home.pack.leg==0)yield return null;
                Check(home.pack.solved==1 && home.pack.unanswered==0 && home.pack.misses==0 &&
                    home.pack.spurs==1 && home.pack.Service==4,"crew solved the case and rerouted to the glass works");
                Choose(9,-1);
                Check(home.pack==null && !home.offshoreMarket && (record.campaigns?.Length!=10 || record.campaigns[9] is not {Sane:true}),"trial leaves no guest campaign");
                Step("disconnect with a pending salvage envelope",45);
                yield return new WaitForSecondsRealtime(.52f);
                Call(s,"Order",119,110,4,home.theatre.version,null);
                Check(home.theatre is {mode:4,stage:0} && home.theatre.Count==1,"new practice auction at the lodge");
                while(!home.theatre.Sealed(proposer) && peers.Contains(id))yield return null;
                Check(peers.Contains(id) && home.theatre.step==0 && home.theatre.tokens[proposer]==6 &&
                    home.theatre.equipment[proposer]==0,"a submitted but unrevealed bid spends nothing");
            }
            if(visit==5)
            {
                Check(record.Service.paid && record.Service.path==2 && (record.Service.claimed&8)!=0 &&
                    v.sound.board==FieldService.Target,"guest payment and world tally survive rejoin");
                Step("same packet, two different courses");
                while(!record.coil)yield return null;
                Call(s,"LeavePier",Get(s,"primary"));Call(s,"SetSail",peers[1]);Call(s,"SetSail",peer);
                var book=profile.Harbor;
                var chart=(CoopSession.Berth)((IDictionary)Get(s,"berths"))[1];
                foreach(var player in new[]{profile,guest})player.EquipSuit(player.Catalog.suits.OrderByDescending(t=>FishingProfile.LimitFor(t)).First().id);
                book.openings=1;
                Check((bool)Call(s,"ChartCove",chart,profile,v,v.sound.quay),"shared working cove");
                sharedWreck=book.Cove(0);
                sharedWreck.kind=1;sharedWreck.flood=7;sharedWreck.holes=2;sharedWreck.revision++;
                sharedWreck.course=BottleRoute.Code(sharedWreck,2516,false);
                Update();visitor.CorrectOwner();
                yield return new WaitForSecondsRealtime(.61f);
                var solo=book.Course;
                var other=record.Course;
                void Claim(int slot,int arg)=>Call(s,"PlotOrder",1,peers[1],new CoopInput{slot=slot,specimen=arg,revision=sharedWreck.revision,
                    quotePlayers=solo.revision,rescueTarget=1,cargoRevision=sharedWreck.seed,aquarium=0});
                Claim(21,0);
                Check(solo.active && !solo.floating && solo.route==2516,"captain starts sealed letter");
                while(!other.active && peers.Contains(id))yield return null;
                Check(other.floating && other.route==4251 && solo.active && solo.step==0,"separate guest cargo at same post");
                for(int j=0;j<5;j++)
                {
                    yield return new WaitForSecondsRealtime(.37f);
                    Claim(j==4?26:25,j==3?6:j==4?0:solo.Target);
                    Check(j==4?solo.clears==1:solo.step==j+1,"captain stamp "+j);
                }
                int last=-1;
                while(other.clears!=1 && peers.Contains(id))
                {
                    if(last!=other.step)
                    {
                        last=other.step;
                        var eye=visitor.View;
                        var point=other.Returning?sharedWreck.Post:other.step==3?other.Goal(sharedWreck,FulmarLine.Clock):
                            sharedWreck.Point(BottleRoute.Mark(other.Target));
                        var ray=point-eye.position;
                        var water=(FishSchool)Get(s,"school");
                        Debug.Log($"PAIR checkpoint {last} canVisit={Call(s,"CanVisit",Get(peer,"Diver"))} range={ray.magnitude:F2} aim={Vector3.Dot(eye.forward,ray.normalized):F3} blocked={water.Obstructed(eye,ray*.84f)}");
                    }
                    yield return null;
                }
                Check(other.clears==1 && solo.previous==sharedWreck.course && other.previous==BottleRoute.Code(sharedWreck,4251,true),
                    "completed both cargo types once");
                while(other.favorite==0 && peers.Contains(id))yield return null;
                Check(other.favorite==other.previous && solo.favorite==0 && sharedWreck.course==solo.previous,"private favorite, unchanged sealed course");
                sharedWreck=null;
                var gear=(CoopSession.Berth)Get(Get(peer,"Harbor"),"card");
                var patient=visitor.GetComponent<PlayerHealth>();
                var breathing=visitor.GetComponent<PlayerVitals>();
                var captainAir=skipper.GetComponent<PlayerVitals>();
                Step("visitor recovers the Petrel camera");
                Check(record.recoveredFilm==0 && book.recoveredFilm==0,"separate fresh film rolls");
                filmStop=true;
                Update();visitor.CorrectOwner();
                while(record.recoveredFilm==0 && peers.Contains(id))yield return null;
                Check(record.recoveredFilm==2 && book.recoveredFilm==0,"guest keeps Frame 12, captain still has a camera");
                filmStop=false;
                Step("healing across the spring boundary");
                Check(v.survey.heater && record.springVisit==0,"unclaimed geothermal shelf");
                patient.ApplyNetworkState(70);
                springStop=true;
                Update();visitor.CorrectOwner();
                while(!gear.staging && peers.Contains(id))yield return null;
                Check(patient.CurrentHealth==79 && record.springVisit>0 && gear.staging,"six pulses and guest requested a cache");
                springStop=false;
                Step("deposit and contested draw");
                yield return new WaitForSecondsRealtime(.54f);
                var diver=Get(peer,"Diver");
                bool clear=false;
                for(int i=0;i<24 && !clear;i++)
                {
                    var at=v.origin+new Vector3((i%6-3)*.78f,0,-8.1f-i/6);
                    at.y=Seafloor.Height(at);
                    Pose(visitor,at+new Vector3(0,1.46f,-1.6f),at);
                    breathing.ApplyNetworkState(94,guest.SeaLevel-visitor.View.position.y);
                    Physics.SyncTransforms();
                    clear=(bool)Call(s,"CacheFloor",new object[]{diver,Vector3.zero});
                }
                Check(clear,"safe sand for the guest's cache");
                Call(s,"UseReserve",id,peer,new CoopInput{slot=0,revision=gear.canRevision});
                Check(gear.reserve==40 && !gear.staging && breathing.Oxygen==54,"guest deposited 40, kept 54");
                int both=gear.canRevision;
                supply=gear.container;
                tankStop=true;
                captainAir.ApplyNetworkState(31,profile.SeaLevel-supply.y);
                Update();visitor.CorrectOwner();
                while(gear.canRevision==both && peers.Contains(id))yield return null;
                Debug.Log($"PAIR host sees cache revision={gear.canRevision} from={both} oxygen={breathing.Oxygen:F2}");
                Check(gear.reserve==20 && breathing.Oxygen>54 && breathing.Oxygen<=74.01f,"visitor drew exactly once");
                var contested=new CoopInput{slot=id,revision=both};
                float beforeDraw=captainAir.Oxygen;
                Call(s,"UseReserve",1,peers[1],contested);
                Check(gear.reserve==20 && captainAir.Oxygen==beforeDraw,"competing request for the same air refused");
                contested.revision=gear.canRevision;
                Call(s,"UseReserve",1,peers[1],contested);
                Check(gear.reserve==0 && Mathf.Approximately(captainAir.Oxygen,beforeDraw+20) &&
                    gear.canRevision==both+2,"host drew last 20 and retired cache");
                Step("remote jacket");
                Check((bool)Call(s,"ClearAscent",diver,1.32f),"clear for the guest to rise");
                record.jacket=record.cartridge=true;
                int jacket=gear.jacketRevision;
                Set(s,"nextHarbor",0f);
                while(!gear.lifting && peers.Contains(id))yield return null;
                Check(peers.Contains(id),"guest still connected for the vest check");
                Check(gear.lifting && gear.jacketRevision==jacket+1 && !record.cartridge,"remote pull spent one guest charge");
                while(gear.lifting && peers.Contains(id))yield return null;
                Check(gear.jacketRevision==jacket+2 && !gear.lifting && !record.cartridge,"guest vented once");
                Step("air hose and buddy line");
                yield return new WaitForSecondsRealtime(.58f);
                void Partner(int op,int ticket=0)=>Call(s,"PartnerOrder",1,peers[1],
                    new CoopInput{slot=op,specimen=id,revision=ticket});
                captainAir.ApplyNetworkState(61,profile.SeaLevel-skipper.View.position.y);
                breathing.ApplyNetworkState(28,guest.SeaLevel-visitor.View.position.y);
                Partner(3);
                var offer=chart.link;
                Check(offer is {kind:CoopSession.PairKind.Air,agreed:false} && offer==gear.link,"hose invitation uses real suit ports");
                Partner(5,offer.ticket);
                Check(!offer.agreed,"source cannot accept on guest's behalf");
                while(!offer.agreed && peers.Contains(id))yield return null;
                while(chart.link==offer && offer.litres<3 && peers.Contains(id))yield return null;
                Check(offer.litres>=3 && captainAir.Oxygen>=30 && breathing.Oxygen>28,"host observes air flow and donor reserve");
                while(chart.link==offer && peers.Contains(id))yield return null;
                while(chart.link?.kind!=CoopSession.PairKind.Line && peers.Contains(id))yield return null;
                Check(chart.link is {agreed:false,kind:CoopSession.PairKind.Line},"diver invites the captain to link up");
                int lineTicket=chart.link.ticket;
                Partner(5,lineTicket);
                Check(gear.link.agreed && chart.link.agreed,"captain accepted the new line");
                while(chart.link!=null && peers.Contains(id))yield return null;
                Check(chart.link==null && gear.link==null && visitor.BuddyOut==Vector3.zero && skipper.BuddyOut==Vector3.zero,
                    "guest detached the line at both ends");
                Step("guest recovers drift net before leaving");
                tankStop=false;
                Check(v.reef is {revision:>0,landed:0} && gear.litter==0,"Harp Reef is untouched");
                int shoreline=v.reef.revision;
                netStop=true;
                Update();visitor.CorrectOwner();
                while(gear.litter==0 && peers.Contains(id))yield return null;
                Check(gear.litter==1 && (int)Call(s,"Gathered")==1 && v.reef.revision==shoreline+1,
                    "only the guest holds the drift net after a duplicate packet");
                while(peers.Contains(id))yield return null;
                netStop=false;
                Check(gear.litter==0 && (int)Call(s,"Gathered")==0 &&
                    v.reef.revision==shoreline+2 && v.reef.landed==0,"departure returned the snag without a delivery");
                Debug.Log("PAIR HARP 0 returned");
            }
            while(peers.Contains(id))yield return null;
            if(visit==4)
            {
                Step("removing the disconnected bidder");
                var board=((CoopSession.Berth)((IDictionary)Get(s,"berths"))[1]).theatre;
                int vacant=(int)Get(peer,"Seat");
                while(board.Sitting(vacant))yield return null;
                Check(board.mode==4 && !board.End && board.Count==1 && board.submitted==0 && board.step==0 &&
                    board.tokens[vacant]==6 && board.equipment[vacant]==0 && board.Visit(vacant)==null &&
                    profile.Harbor.Theatre.plans==20,"disconnect retracts the pending bid and keeps the earlier winning chart");
                Debug.Log("PAIR SIGNAL 0 disconnect");
            }
            if(visit==3)
            {
                yield return null;
                Check(Aboard("pilot")==1 && Aboard("navigator")==0 && skipper.Pressurized,"Steer after pilot loss");
                Check((float)Get(Craft,"depth")>1.7f,"Disconnected at depth");
            }
            visitor=null;
            Check(v.open && v.revision==before+1,"Exactly one unlock");
            Check(record.Charted(v) && profile.Harbor.HasTracing(v) && record.HasTracing(v)==(visit==1),
                "one tracing per eligible explorer");
            Check(record.returnPlan==(visit!=1),"Plan at disconnect "+visit);
            Check(!profile.Harbor.returnPlan && !profile.Harbor.returnComputer,"Private plan retained");
            if(visit==5)Check(record.coil && !profile.Harbor.coil,"Only guest can use their detector");
            Check(peers.Count==1,"Peer cleanup");
            Step("guest gone "+visit);
            yield return new WaitForSecondsRealtime(.8f);
            Check(((IDictionary)Get(s,"berths")).Count==1,"Berth cleanup");
        }
        // Only after all five visits proved the guest's copy is private,
        // independently trace and fit the same plan in the owner's lodge.
        Step("captain's backup tracing");
        var own=(CoopSession.Berth)((IDictionary)Get(s,"berths"))[1];
        Check(profile.Harbor.HasTracing(v) && (bool)Call(s,"DockAt",peers[1],peers[1]),"captain returns with an unopened tracing");
        var desk=own.World(new Vector3(0,own.book.Plan.floor+.05f,-3));
        skipper.SetNetworkState(false,true,0);
        skipper.AcceptReplicaPose(desk,Vector3.zero,0,null);
        Physics.SyncTransforms();
        void Fit(int action,int revision)=>Call(s,"HarborOrder",1,peers[1],
            new CoopInput{slot=41,specimen=action,revision=revision});
        yield return new WaitForSecondsRealtime(.37f);
        Check((bool)Call(s,"CanStudy",own,skipper.transform.position),"captain reaches their own chart table");
        Fit(0,0);
        yield return new WaitForSecondsRealtime(.37f);
        Fit(1,v.revision-1);
        yield return new WaitForSecondsRealtime(.37f);
        Check(!own.book.returnPlan && !own.book.returnComputer && own.book.HasTracing(v),"cannot fit early or use a stale tracing");
        Fit(1,v.revision);
        Check(own.book.returnPlan && !own.book.returnComputer && !own.book.HasTracing(v),"captain traces without fitting");
        yield return new WaitForSecondsRealtime(.37f);
        Fit(0,0);
        Check(own.book.returnComputer && !own.book.coil && v.revision==before+1,"independent captain fit without another unlock");
        Debug.Log("PAIR ARCH host traced and fitted separately");
    }
    IEnumerator GuestRoute()
    {
        Step("awaiting peer and shelf",65);
        while(Mine==null || Wreck==null || Get(s,"world")==null || (int)Get(s,"myId")==0)yield return null;
        Check((int)Get(s,"myId")==Stage+1,"Fresh peer ID");
        Call(s,"OpenPanel");
        var pause=Get(s,"pauseRoot") as VisualElement;
        Check(pause!=null && pause.Q<Slider>("dialogue")!=null && pause.Q<Toggle>("subtitles")!=null &&
            pause.Q<Toggle>("instant")!=null && pause.Q<DropdownField>("quality")?.choices?.Count==3,"Guest settings");
        Call(s,"ClosePanel");
        Check(!(bool)Get(s,"panel") && !(bool)Get(Get(Get(s,"local"),"Motor"),"MenuOpen"),"Guest controls restored");
        Check(Wreck.seed==Key && OceanRenderer.Active.FloorSeed==Key,"Same shelf");
        Check(Mine.returnPlan==(Stage>=3),"Guest snapshot");
        Check(Mine.returnComputer==(Stage==5),"Guest gauge on fresh session");
        Check(Mine.Charted(Wreck)==(Stage>1),"guest chart survives reconnect, separate from a fitted gauge");
        Check(Wreck.open==(Stage>1),"Latch snapshot");
        Step("waiting for replica berth");
        while((int)Get(Get(s,"OwnBerth"),"dock")!=0 || Get(s,"wreckArt")==null)yield return null;
        Check(Get(s,"wreckArt")!=null,"Client site");
        Check(((IDictionary)Get(s,"berths")).Count==2,"Two cards");
        var captainCard=(CoopSession.Berth)((IDictionary)Get(s,"berths"))[1];
        Check(captainCard.keelDesign==823 && !FleetPaint.Own(823),"Borrowed hull finish without local ownership");
        if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
        {
            var rendered=new MaterialPropertyBlock();
            var rig=s.SharedHull(0).GetComponent<BelowTheSurface.Boats.BoatPrefab>().RiggingSource;
            rig.GetPropertyBlock(rendered);
            Check(rendered.GetVector("_Register").x>0 && rendered.GetTexture("_Inlay")?.name=="Plate22",
                "Guest sees the captain’s selected plate");
        }
        if(Stage==1)
        {
            Step("late arrival during the midnight run");
            var shoal=(Migration)Get(s,"Passage");
            float age=(float)Get(s,"TideClock")-shoal.start;
            Check(shoal.id==MidnightShoal.Id && age>0 && age<MidnightShoal.Duration &&
                (MidnightShoal.Water(shoal,1)-Wreck.origin-TideVault.Entry).sqrMagnitude<10,
                $"late guest received the underway school, id={shoal.id} age={age:F2}");
            Debug.Log($"PAIR LIGHTS guest start={shoal.start:F3} crest={MidnightShoal.Water(shoal,.48f)} age={age:F2}s");
            var route=WatchArch();
            while(route.MoveNext())yield return route.Current;
            Step("turning the wheel");
            int rev=Wreck.revision;
            Call(s,"Send",new CoopInput{type="tidevault",slot=3,revision=rev-1});
            yield return new WaitForSecondsRealtime(.4f);
            Check(!Wreck.open && Wreck.revision==rev,"Stale request");
            var wheel=new CoopInput{type="tidevault",slot=3,revision=rev};
            Call(s,"Send",wheel);Call(s,"Send",wheel);
            while(!Wreck.open)yield return null;
            Check(Wreck.revision==rev+1 && !Mine.returnPlan,"Wheel snapshot");
            float stroke=(float)Get(Get(s,"wreckArt"),"stroke");
            Check(stroke<1.55f,"Disconnect during opening");
        }
        if(Stage==2)
        {
            Step("copying plan after rejoin");
            var art=Get(s,"wreckArt");
            var planModel=(Transform)Get(art,"plan");
            Check(Mine.HasTracing(Wreck) && planModel.gameObject.activeInHierarchy,"charted guest sees an unclaimed scroll");
            yield return new WaitForSecondsRealtime(2.15f);
            var plan=new CoopInput{type="tidevault",slot=4,revision=Wreck.revision};
            Call(s,"Send",plan);Call(s,"Send",plan);
            while(!Mine.returnPlan)yield return null;
            Check(Wreck.open && Mine.returnPlan,"Guest claim");
            while(planModel.gameObject.activeSelf)yield return null;
            Check(!Mine.HasTracing(Wreck) && !Mine.returnComputer && captainCard.book.HasTracing(Wreck),
                "copying the plan leaves the host scroll available");
        }
        if(Stage==3)
        {
            Step("checking saved plan");
            Check(Mine.returnPlan && !Mine.returnComputer,"Saved separately from installation");
            var host=((IDictionary)Get(s,"berths"))[1];
            Check(!((HarborLog)Get(host,"book")).returnPlan,"Host copy still available");
        }
        if(Stage==3)
        {
            var motor=(BoatTestPlayer)Get(Get(s,"local"),"Motor");
            void Order(int op,int choice=0,float down=0,float thrust=0)=>Call(s,"Send",new CoopInput{
                type="pelican",slot=op,specimen=choice,vertical=down,z=thrust,revision=(int)Get(s,"pressureNumber")});
            Step("watching market");
            CoopSession.Berth Chart()=>((IDictionary)Get(s,"berths"))[1] as CoopSession.Berth;
            while(Chart()?.pack==null || Get(s,"marketFrame")==null || !motor.DeckFrame)yield return null;
            var town=(Transform)Get(s,"marketFrame");
            var mooring=town.position;
            Check(Chart().pack is {game:0,trial:true} && Vector3.Distance(mooring,Chart().marketPoint)<.005f,"market chart and placement arrived");
            void Canvas(int serial)=>Call(s,"Send",new CoopInput{type="harbor",slot=121,specimen=1,aquarium=0,revision=serial});
            int first=Chart().packSerial;
            yield return new WaitForSecondsRealtime(.52f);
            Canvas(first);Canvas(first);
            Step("guest waits for first step");
            // A late correction may put the guest on deck one replication
            // frame after the chart arrives. Retry only an unacknowledged turn
            // on the same revision, just as pressing the winch again would.
            float retryAt=Time.realtimeSinceStartup+1;
            int retries=0;
            while(Chart().pack.leg!=1)
            {
                if(Chart().packSerial==first && Time.realtimeSinceStartup>=retryAt && retries<3)
                {
                    Debug.Log("PAIR retry winch on original ticket "+first+" deck="+motor.Aboard);
                    retryAt+=1;retries++;Canvas(first);
                }
                yield return null;
            }
            Check(Chart().pack.misses==0,"one successful crossing");
            float longest=0;
            var lastPoint=town.position;
            int frames=0;
            while(Vector3.Distance(mooring,town.position)<1.54f)
            {
                longest=Mathf.Max(longest,Vector3.Distance(lastPoint,town.position));
                lastPoint=town.position;frames++;yield return null;
            }
            Check(frames>10 && longest<.46f,"smooth market stride "+frames+" frames "+longest+" m");
            Debug.Log("PAIR STRIDE frames="+frames+" peak="+longest);
            yield return new WaitForSecondsRealtime(.53f);
            Canvas(Chart().packSerial);
            Step("awaiting Pelican launch");
            while(Craft==null || Get(s,"pressureRoot")==null)yield return null;
            Check(Aboard("pilot")==1 && !motor.Pressurized,"No automatic guest boarding");
            while(Get(s,"marketFrame")!=null)yield return null;
            Check(Chart().pack==null && !Chart().offshoreMarket,"market removed from guest before Pelican boarding "+
                Chart().packSerial+" "+Chart().pack?.version+" "+Chart().offshoreMarket);
            Order(3,2);Order(3,2);
            while(Aboard("navigator")!=4 || !motor.Pressurized)yield return null;
            Check(Aboard("observer")==0 && Aboard("pilot")==1 && motor.RaftSeat,"Guest assigned exactly once");
            yield return new WaitForSecondsRealtime(1.34f);
            Order(2,0,1,1);
            Order(7,1);
            Step("waiting for the helm");
            while(Aboard("pilot")!=4)yield return null;
            Check(Aboard("navigator")==1 && motor.Pressurized,"Seat swap replicated");
            // Disable unattended keyboard polling only. Issue ordinary helm intents.
            Set(s,"helmTime",float.MaxValue);
            Step("descending");
            int samples=0;
            float worst=0;
            var root=(Transform)Get(s,"pressureRoot");
            var last=root.position;
            float next=0;
            while((float)Get(Craft,"depth")<2.1f)
            {
                if(Time.unscaledTime>=next){Order(2,0,1,.22f);next=Time.unscaledTime+.089f;}
                yield return null;
                worst=Mathf.Max(worst,(root.position-last).magnitude);
                last=root.position;samples++;
            }
            Debug.Log($"PAIR flight frames={samples} peakStep={worst:F3}m");
            Check(samples>2 && worst<.6f && motor.Pressurized,"Guest motion and pressure");
        }
        if(Stage==4)
        {
            var motor=(BoatTestPlayer)Get(Get(s,"local"),"Motor");
            Step("late survey tender snapshot");
            while(Craft==null || Get(s,"pressureRoot")==null)yield return null;
            Check(Aboard("pilot")==1 && Aboard("navigator")==0 && Aboard("observer")==0 &&
                (float)Get(Craft,"depth")>1.7f && !motor.Pressurized,"Late join at depth with restored pilot");
            Step("watching reserve recovery");
            yield return new WaitForSecondsRealtime(.39f);
            Call(s,"Send",new CoopInput{type="harbor",slot=40});
            while(Craft!=null || Get(s,"pressureRoot")!=null)yield return null;
            Check(!motor.Pressurized && !motor.RaftSeat,"Recovery clears passenger on guest");
            Step("boarding after rescue");
            while(!motor.Aboard)yield return null;
            yield return new WaitForSecondsRealtime(.64f);
            while(!motor.HelmBoat)
            {
                Call(s,"Send",new CoopInput{type="steerBoat",slot=0});
                yield return new WaitForSecondsRealtime(.21f);
            }
            Check(motor.HelmBoat.Driver==(int)Get(s,"myId"),"guest receives helm authority");
            var steeringBoat=motor.HelmBoat;
            var gameplay=(Canvas)Get(motor.GetComponent<PlayerInventory>().HUD,"canvas");
            Check(!gameplay.enabled && motor.HelmInput,"only the remote pilot's helm controls are visible");
            Call(s,"SteeringAction",true);
            while(motor.HelmBoat)yield return null;
            yield return new WaitForSecondsRealtime(.33f);
            Check(gameplay.enabled && !motor.HelmInput && steeringBoat.AnchorDown==0 &&
                steeringBoat.WinchDirection==0 && !steeringBoat.AutoDrop,"guest HUD restored with no anchor drop");
            while(!motor.HelmBoat)
            {
                Call(s,"Send",new CoopInput{type="steerBoat",slot=0});
                yield return new WaitForSecondsRealtime(.21f);
            }
            Call(s,"Send",new CoopInput{type="steerBoat",slot=4});
            Step("arrive at shared pier");
            CoopSession.Berth Own()=>(CoopSession.Berth)Get(s,"OwnBerth");
            while(Own().dock==0)yield return null;
            Check(Own().dock==1 && !Own().planted && !motor.HelmBoat,"shared lodge and released helm on guest");
            Debug.Log("PAIR MOOR guest");
            yield return new WaitForSecondsRealtime(.45f);
            Call(s,"Send",new CoopInput{type="harbor",slot=41});
            yield return new WaitForSecondsRealtime(.5f);
            Check(!Mine.returnComputer,"Guest cannot fit at pier");
            void LockerAction(int slot,int item,int revision=0)=>Call(s,"Send",
                new CoopInput{type="harbor",slot=slot,specimen=item,revision=revision});
            LockerAction(68,1);
            yield return new WaitForSecondsRealtime(.49f);
            Check(!Own().locker,"wardrobe unavailable on pier");
            Check(!(bool)Call(s,"PersonalDesk",Own(),motor.transform.position),"shared pier alone cannot claim grants");
            // An ordinary tracking change signals that the pier request has passed.
            Call(s,"Send",new CoopInput{type="harbor",slot=40});
            Step("arrive at shared chart table");
            while(!(bool)Call(s,"CanStudy",Own(),motor.transform.position))yield return null;
            yield return new WaitForSecondsRealtime(.45f);
            Call(s,"Send",new CoopInput{type="harbor",slot=41});
            while(!Mine.returnComputer)yield return null;
            yield return new WaitForSecondsRealtime(.35f);
            Call(s,"Send",new CoopInput{type="harbor",slot=41});
            yield return new WaitForSecondsRealtime(.55f);
            Check(Mine.returnComputer && Mine.returnPlan,"Guest keeps their fit on repeat");
            Step("trying a spare lamp at the wardrobe");
            LockerAction(68,1);
            while(!Own().locker)yield return null;
            int worn=Own().dressLens,change=worn==0?1:0;
            yield return new WaitForSecondsRealtime(.4f);
            LockerAction(69,change,worn+99);
            yield return new WaitForSecondsRealtime(.43f);
            LockerAction(69,99,worn);
            yield return new WaitForSecondsRealtime(.43f);
            Check(Own().locker && Own().dressLens==worn,"stale or unknown guest lamp refused");
            LockerAction(69,change,worn);
            while(Own().dressLens!=change)yield return null;
            yield return new WaitForSecondsRealtime(.49f);
            LockerAction(69,worn,change);
            while(Own().dressLens!=worn)yield return null;
            yield return new WaitForSecondsRealtime(.49f);
            LockerAction(68,0);
            while(Own().locker)yield return null;
            Check(Own().dressLens==worn,"restore initial lamp before claiming field grants");
            Step("sharing a display at the crew desk",52);
            {
                while(Mine.kept.Count==0 || Mine.kept[0].fish.mutation!=3)yield return null;
                var source=Mine.kept[0];
                Check(House().book.Tier==3 && Mine.Tier==1 && (bool)Call(s,"LightningShelter",Get(s,"local")),
                    "guest uses the captain’s roof and larger tanks");
                Call(s,"OpenChapter",-1,0);
                yield return null;
                var desk=(VisualElement)Get(s,"ledger");
                Check(desk.Q<Label>("desk-add").text=="Crew aquarium","the full desk opens in the guest editor");
                Choose(desk.Q<Button>("desk-fish"));
                for(int i=0;i<3;i++)Choose(desk.Q<Button>(className:"tank-filter"));
                Check((int)Get(s,"viewTank")==3,"visitor can select the captain's third tank");
                yield return new WaitForSecondsRealtime(.38f);
                Choose(desk.Q("entries").Query<Button>().ToList().First(button=>button.text=="Share copy" &&
                    button.parent.Query<Label>().ToList().Any(label=>label.text?.StartsWith("Kept")==true)));
                while(Own().crewDisplays?.Length!=1 || !House().book.tank.Any(e=>e.fish.exhibitId==Own().crewDisplays[0]))
                    yield return null;
                int handle=Own().crewDisplays[0];
                var display=House().book.tank.Single(e=>e.fish.exhibitId==handle);
                Check(display.replica && display.aquarium==3 && display.species==source.species &&
                    string.IsNullOrEmpty(display.lender) && Mine.kept[0].fish.specimenId==source.fish.specimenId,
                    "guest sees the replica without a private account key and retains the kept specimen");
                TankSnapshot(House(),display);
                var models=(IDictionary)Get(((IDictionary)Get(s,"homesArt"))[1],"models");
                while(!models.Contains(handle))yield return null;
                Choose(desk.Q("collection-tools").Query<Button>().ToList().First(button=>button.text=="On display"));
                yield return new WaitForSecondsRealtime(.38f);
                Choose(desk.Q("entries").Query<Button>().ToList().First(button=>button.text=="Remove"));
                while(House().book.tank.Any(e=>e.fish.exhibitId==handle) || Own().crewDisplays?.Length>0 || models.Contains(handle))
                    yield return null;
                Choose(desk.Q("collection-tools").Query<Button>().ToList().First(button=>button.text=="Tank decor"));
                yield return new WaitForSecondsRealtime(.39f);
                Check((int)Get(s,"viewTank")==3 && Mine.UnlockedReef(1),"guest can furnish the larger house’s third tank");
                Choose(desk.Q("entries").Query<Button>().ToList().First(button=>button.text=="Lend"));
                while(House().Sponsor(3)==0)yield return null;
                var loan=House();
                Check(loan.ReefStyle(3)==1 && loan.Sponsor(3)==Own().id && !loan.book.UnlockedReef(1),"guest sees their loan on the shared gallery");
                Debug.Log($"PAIR REEF {loan.id} 3 {loan.Sponsor(3)} {loan.ReefStyle(3)}");
                var gallery=((IDictionary)Get(s,"homesArt"))[1];
                while(!((Transform)Get(gallery,"props")).Find("LagoonPearl(Clone)"))yield return null;
                Debug.Log($"PAIR LOAN ready tank={Get(s,"viewTank")} page={Get(s,"collectionPage")} open={Get(s,"ledgerOpen")} actions={string.Join(",",desk.Q("entries").Query<Button>().ToList().Select(v=>v.text+"="+v.enabledInHierarchy))}");
                // The replica and menu can refresh on different frames. Wait for
                // the actual control within the current step's timeout.
                Button removeLoan;
                while ((removeLoan = desk.Q("entries").Query<Button>().ToList()
                        .FirstOrDefault(button => button.text=="Remove" && button.enabledInHierarchy)) == null)
                    yield return null;
                Choose(removeLoan);
                Debug.Log("PAIR LOAN sent removal");
                while(House().Sponsor(3)!=0)yield return null;
                Check(Mine.UnlockedReef(1) && House().ReefStyle(3)==0,"putting away a loan keeps the decoration");
                Call(s,"CloseLedger");
            }
            Step("claiming private grants at the shared lodge");
            while(Mine.Service.salvage<1 || Wreck.sound?.board!=FieldService.Target)yield return null;
            Check((bool)Call(s,"PersonalDesk",Own(),motor.transform.position) && !Mine.Service.paid,"guest inside the lodge is eligible");
            void ClaimGrant(int command,int option,int revision)=>Call(s,"Send",new CoopInput{type="harbor",
                slot=command,specimen=option,revision=revision});
            int tag=Mine.Service.revision;
            ClaimGrant(74,1,tag-1);
            yield return new WaitForSecondsRealtime(.45f);
            Check((Mine.Service.claimed&8)==0,"bad rank receipt refused");
            ClaimGrant(74,1,tag);
            while((Mine.Service.claimed&8)==0)yield return null;
            yield return new WaitForSecondsRealtime(.38f);
            ClaimGrant(74,1,tag);
            yield return new WaitForSecondsRealtime(.38f);
            int beforePayment=Mine.Service.revision;
            ClaimGrant(75,0,beforePayment);
            while(!Mine.Service.paid)yield return null;
            yield return new WaitForSecondsRealtime(.41f);
            ClaimGrant(75,0,Mine.Service.revision);
            yield return new WaitForSecondsRealtime(.39f);
            Check(Mine.Service.revision==beforePayment+1,"second payment denied even with a fresh receipt");
            ClaimGrant(73,2,Mine.Service.revision);
            while(Mine.Service.path!=2)yield return null;
            Check(Mine.Service.paid && (Mine.Service.claimed&8)!=0,"visitor claims own grants and chooses a specialty");
            CoopSession.Berth House()=>((IDictionary)Get(s,"berths"))[1] as CoopSession.Berth;
            void Button(int key,int revision)=>Call(s,"Send",new CoopInput{type="harbor",slot=121,specimen=key,aquarium=House().pack.game,revision=revision});
            Step("observe the host nursery",54);
            while(House()?.book?.Lab?.Broods.Count!=1 || House().book.Lab.Broods[0].seconds!=0)yield return null;
            Step("ready brood received at guest desk");
            Check(House().book.loft is {regatta:23,gleam:0} && ((Mine.loft?.gleam??0)&(1<<22))==0,
                "the guest can watch the launch without acquiring the host's pattern");
            var island=((IDictionary)Get(s,"homesArt"))[1];
            var show=Get(island,"lanterns");
            for(int n=0;n<180 && (show==null || Shader.GetGlobalVector("_BTS_Regatta").w==0);n++)
            {
                yield return null;
                show=Get(island,"lanterns");
            }
            Check(show!=null && ((Transform[])Get(show,"floats")).All(t=>t && t.gameObject.activeInHierarchy) &&
                Shader.GetGlobalVector("_BTS_Regatta").z==2,"visiting diver sees three lamps and the compass");
            PierSnapshot(House());
            Debug.Log("PAIR REGATTA 4 compass");
            int stock=Mine.kept.Count;
            Call(s,"OpenChapter",9,0);
            Set(s,"listingGroup",5);
            Call(s,"FillLedger");
            yield return null;
            var nurseryMenu=(VisualElement)Get(s,"ledger");
            Check(nurseryMenu.Query<Label>().ToList().Any(label=>label.text!=null && label.text.Contains("Host nursery")),
                "host nursery available on guest lab tab");
            Step("guest looks at both parents",85);
            float galleryStart=Time.realtimeSinceStartup;
            Call(s,"InspectPool",1,2);
            Debug.Log($"PAIR gallery setup {Time.realtimeSinceStartup-galleryStart:F2}s");
            yield return new WaitForSecondsRealtime(.47f);
            Debug.Log($"PAIR gallery first frames {Time.realtimeSinceStartup-galleryStart:F2}s");
            Check((int)Get(s,"observing")==2 && ((Transform[])Get(s,"pairModels")).All(t=>t && t.gameObject.activeInHierarchy),
                "guest sees both parents in the captain's tank");
            Step("visitor cannot claim the fry");
            Call(s,"Send",new CoopInput{type="harbor",slot=31,specimen=0,aquarium=1,revision=House().book.Lab.revision});
            yield return new WaitForSecondsRealtime(.57f);
            Check(Mine.kept.Count==stock && House().book.Lab.Broods.Count==1,"no guest claim");
            Call(s,"Send",new CoopInput{type="harbor",slot=40});
            Step("wait for captain collection");
            while(House().book.Lab.Broods.Count!=0)yield return null;
            yield return new WaitForSecondsRealtime(.39f);
            Check((int)Get(s,"observing")!=2 && Mine.kept.Count==stock && House().book.Lab.hatched==1,"owner collection closes guest inspection");
            Call(s,"CloseLedger");
            Step("a sealed route from the visitor",75);
            while(House()?.theatre is not {mode:6})yield return null;
            int guestSeat=Own().seat;
            void Submit(int value,string visitStamp=null)
            {
                var table=House().theatre;
                Call(s,"Order",119,value,table.mode,table.version,visitStamp??table.Visit(guestSeat));
            }
            Submit(28);
            while(!House().theatre.Sitting(guestSeat))yield return null;
            Check(House().theatre.Count==2 && House().theatre.stage==0,"visitor shares the table before either vote");
            string priorVisit=House().theatre.Visit(guestSeat);
            yield return new WaitForSecondsRealtime(.41f);
            Submit(26);
            while(!House().theatre.Sealed(guestSeat))yield return null;
            Check(House().theatre.marks.All(x=>x==0) && House().theatre.stage==0 && !Mine.Theatre.Charted,
                "a pending envelope exposes only the seal on the replica");
            yield return new WaitForSecondsRealtime(.58f);
            Submit(27);
            while(House().theatre.Sealed(guestSeat))yield return null;
            Check(House().theatre.Sitting(guestSeat) && House().theatre.stage==0,"take back the first route");
            yield return new WaitForSecondsRealtime(.41f);
            Submit(14);
            while(!House().theatre.Sealed(guestSeat))yield return null;
            float chartStart=Time.realtimeSinceStartup;
            Call(s,"OpenChapter",8,0);
            Call(s,"OpenTable");
            Debug.Log($"PAIR chart setup {Time.realtimeSinceStartup-chartStart:F2}s");
            Check(Get(s,"theatreView")!=null,"guest opens the actual chart camera");
            Call(s,"CloseLedger");
            while(House().theatre.Sitting(guestSeat))yield return null;
            Check(Get(s,"theatreView")==null && House().theatre.submitted==0 && !House().theatre.End,
                "closing the ledger removes both the camera and the private entry");
            yield return new WaitForSecondsRealtime(.49f);
            Submit(28);
            while(!House().theatre.Sitting(guestSeat))yield return null;
            var secondSeat=House().theatre;
            Check(secondSeat.Visit(guestSeat)!=priorVisit && secondSeat.submitted==0,"fresh visit to the same chair");
            // Use the current board revision but the old visit, as if an
            // earlier exit retry had arrived after the guest sat down again.
            Submit(-2,priorVisit);
            yield return new WaitForSecondsRealtime(.44f);
            Check(House().theatre.Sitting(guestSeat) && House().theatre.version==secondSeat.version,
                "late exit cannot remove a new visit");
            yield return new WaitForSecondsRealtime(.41f);
            Submit(19);
            while(!House().theatre.won)yield return null;
            var ballot=House().theatre;
            Check(ballot.choice==19 && ballot.marks[guestSeat]==19 && ballot.marks[ballot.starter]==7 &&
                ballot.score==ballot.Rate(19),"guest sees the captain select the right channel and fuel forecast");
            Check(!Mine.Theatre.Charted && !House().book.Theatre.Charted,"visitor retains a private log and only sees the shared result");
            Debug.Log("PAIR SIGNAL 4 chart");
            Step("steering from the guest desk",48);
            while(House()?.pack is not {game:2,SkyReady:true})yield return null;
            var rigged=House().pack;
            int rigSerial=House().packSerial;
            void Steer(Vector2 along)=>Call(s,"Send",new CoopInput{type="skyHelm",x=along.x,z=along.y,
                revision=rigSerial,specimen=rigged.seed,slot=rigged.leg,rescueTarget=1});
            Steer(Vector2.up);
            while(House().airship==null)yield return null;
            var dock=CoopSession.PackVista.Delta(rigged,rigged.Mooring);
            Button(3,rigSerial);
            float start=Time.realtimeSinceStartup;
            int courseSamples=0;
            float moved=0;
            var lastSky=House().airship;
            bool reached=false;
            while(House().pack.phase==0 && Time.realtimeSinceStartup-start<25)
            {
                var current=House().airship;
                if(current!=null)
                {
                    if(current!=lastSky)
                    {
                        courseSamples++;
                        moved+=(current.ground-lastSky.ground).magnitude;
                        lastSky=current;
                    }
                    var delta=dock-current.ground;
                    if(delta.magnitude<.71f && current.Above(rigged))
                    {
                        Steer(Vector2.zero);
                        reached=true;
                        break;
                    }
                    var axis=Mathf.Abs(delta.x)>.85f?new Vector2(delta.x,0):delta;
                    Steer(Vector2.ClampMagnitude(axis*.55f,1));
                }
                yield return new WaitForSecondsRealtime(.112f);
            }
            Check(reached && House().packSerial==rigSerial && moved>8 && courseSamples>5,
                $"crew flew to the lake and rejected early mooring samples={courseSamples} travelled={moved}");
            yield return new WaitForSecondsRealtime(.41f);
            Check(House().airship.Above(rigged),"airship holds at the ridge");
            Button(3,rigSerial);
            while(House().pack.phase==0)yield return null;
            Check(House().pack.phase==1 && House().airship==null,"guest sees mooring and relinquishes helm");
            Step("helping a calf out of a fold",64);
            while(House()?.pack?.game!=4)yield return null;
            bool sawChannel=false,turned=false;
            for(int k=0;k<48 && House().pack.phase!=4;k++)
            {
                yield return new WaitForSecondsRealtime(.284f);
                int old=House().packSerial;
                var run=House().pack;
                int key=HousingCheck.NextStep(run);
                if(run.Escort)
                {
                    sawChannel=true;
                    if(!turned)
                    {
                        key=run.first!=run.CoveLane?run.first<run.CoveLane?1:0:
                            run.second!=run.CoveLevel?run.second<run.CoveLevel?2:3:4;
                    }
                }
                Button(key,old);
                while(House().packSerial==old)yield return null;
                if(run.Escort && key==4 && !turned)
                {
                    turned=true;
                    yield return new WaitForSecondsRealtime(.28f);
                    Button(key,old);
                    yield return new WaitForSecondsRealtime(.28f);
                    Check(House().pack.foldIndex==1 && House().pack.FoldNotes==1 &&
                        House().packSerial==old+1,"stale crossing cannot skip a chamber or create a second observation");
                }
            }
            Check(sawChannel && turned && House().pack.phase==4 && House().pack.Records==1,"remote diagnostics and escort");
            yield return new WaitForSecondsRealtime(.287f);
            Button(3,House().packSerial);
            while(House().pack.foldIndex==0)yield return null;
            Check(House().pack.SeenFold(House().pack.foldIndex-1),"guest can revisit the atlas");
            yield return new WaitForSecondsRealtime(.287f);
            Button(3,House().packSerial);
            while(House().pack.foldIndex!=0)yield return null;
            yield return new WaitForSecondsRealtime(.27f);
            Button(2,House().packSerial);
            while(House().pack.leg==0)yield return null;
            Check(House().pack.game==4 && House().pack.leg==1 && House().pack.FoldNotes>=2,"next patient after the captain signs");
            Step("waiting for a public gallery");
            while(House()?.pack?.game!=6)yield return null;
            Check(!House().pack.parkCrew,"gallery guest begins without build access");
            Button(1,House().packSerial);
            yield return new WaitForSecondsRealtime(.4f);
            Check(House().pack.version==1 && House().pack.Park==0,"no unauthorized habitat");
            Button(0,House().packSerial);
            while(!House().pack.parkCrew)yield return null;
            int grant=House().packSerial;
            Button(1,grant);
            while(House().pack.Park==0)yield return null;
            yield return new WaitForSecondsRealtime(.263f);
            Button(1,grant);
            Check(House().pack.Gallery(1)==1,"installed habitat appears on guest");
            Step("running the crane");
            while(House().pack?.game!=7)yield return null;
            for(int k=0;k<16 && House().pack.phase!=5;k++)
            {
                yield return new WaitForSecondsRealtime(.28f);
                int old=House().packSerial;
                Button(HousingCheck.NextStep(House().pack),old);
                while(House().packSerial==old)yield return null;
            }
            Check(House().pack.phase==5 && House().pack.misses==0,"guest completed loading");
            yield return new WaitForSecondsRealtime(.29f);
            Button(4,House().packSerial);
            while(House().pack.leg==0)yield return null;
            Check(House().pack.leg==1 && House().pack.tonnage>0,"guest sees keeper's delivery");
            Step("watching a premiere");
            while(House().pack?.game!=8)yield return null;
            yield return new WaitForSecondsRealtime(.28f);
            Button(2,House().packSerial);
            while(House().pack.doubleAct!=1)yield return null;
            yield return new WaitForSecondsRealtime(.31f);
            int enlist=House().packSerial;
            Button(CoopSession.StageRole.Join,enlist);
            while(House().stunt.actor==0)yield return null;
            Check(House().stunt.Cue(0)==1 && House().stunt.source==null,"joined live cast without source or track");
            yield return new WaitForSecondsRealtime(.31f);
            Button(CoopSession.StageRole.Change,House().packSerial);
            while(!House().pack.HasReel)yield return null;
            while((float)Get(s,"TideClock")-House().pack.premiere<4.25f)yield return null;
            var screening=House().pack;
            Check(screening.Sane && screening.frames==3 && screening.doubleAct==1 && screening.Shot(1)>=0 &&
                House().stunt.Cue(0)==2,"cinema and guest cue synced");
            Button(CoopSession.StageRole.Stop,enlist); // deliberately stale
            while(House().stunt.actor!=0)yield return null;
            Check(House().pack.HasReel && House().stunt.marks==0,"can leave mid-screening on a stale card");
            Call(s,"Send",new CoopInput{type="harbor",slot=40});
            Step("riding the train");
            while(House().pack?.game!=9 || House().pack.phase!=1)yield return null;
            Check(House().pack.InOrder && House().pack.repairs==7,"three restored cars in order");
            int seat=House().packSerial;
            yield return new WaitForSecondsRealtime(.33f);
            Button(12,seat);
            while(House().packSerial==seat)yield return null;
            Check(House().pack.CheckedSeat(House().pack.CarAt(2)) && House().pack.third==0,"walker punches an independent rear ticket");
            Button(12,seat);
            for(int k=0;k<30 && House().pack is {leg:0};k++)
            {
                yield return new WaitForSecondsRealtime(.28f);
                int old=House().packSerial;
                var line=House().pack;
                int key=HousingCheck.NextStep(line);
                if(line.phase==2 && line.second==line.RailPlatform)
                {
                    if(!line.Charging)continue;
                    if(line.Level)
                    {
                        Button(3,old);
                        while(House().pack.phase==2)yield return null;
                        Check(House().pack.sluice==4,"conductor latched the pressure door");
                        continue;
                    }
                    int a=line.Gauge(line.CarAt(line.sluice-1)),b=line.Gauge(line.CarAt(line.sluice%3));
                    key=a>2 && b<2?1:a<2 && b>2?2:0;
                }
                Button(key,old);
                while(House().packSerial==old)yield return null;
            }
            while(House().pack!=null)yield return null;
            Check((Mine.campaigns?.Length!=10 || Mine.campaigns[9] is not {Sane:true}) && Mine.returnComputer,"no host campaign on guest");
            Step("sealing a bid before disconnect");
            while(House()?.theatre is not {mode:4})yield return null;
            Submit(28);
            while(!House().theatre.Sitting(guestSeat))yield return null;
            yield return new WaitForSecondsRealtime(.43f);
            Submit(2);
            while(!House().theatre.Sealed(guestSeat))yield return null;
            var lot=House().theatre;
            Check(lot.submitted==1<<guestSeat && lot.step==0 && lot.tokens.All(x=>x==6) && lot.equipment.All(x=>x==0),
                "sealed bid arrives on both machines without awarding a part or charging practice tokens");
            Debug.Log("PAIR SIGNAL 4 sealed");
            yield return new WaitForSecondsRealtime(.49f);
        }
        if(Stage==5)
        {
            Step("using the detector after returning");
            Check(captainCard.book.loft is {regatta:23,gleam:0} && ((Mine.loft?.gleam??0)&(1<<22))==0 &&
                Shader.GetGlobalVector("_BTS_Regatta")==Vector4.zero,
                "a fresh connection retains the public pattern and clears the offshore reflection");
            Debug.Log("PAIR REGATTA 5 offshore");
            int returningSeat=((CoopSession.Berth)Get(s,"OwnBerth")).seat;
            var auction=captainCard.theatre;
            Check(auction is {mode:4,stage:0,step:0,submitted:0} && auction.Count==1 &&
                auction.Sitting(captainCard.seat) && !auction.Sitting(returningSeat) && auction.Visit(returningSeat)==null &&
                auction.tokens[returningSeat]==6 && auction.equipment[returningSeat]==0 && !Mine.Theatre.Charted,
                "reconnecting on the same account never inherits the abandoned chair or another owner's chart");
            Debug.Log("PAIR SIGNAL 5 clean");
            Check(!Mine.coil && Mine.returnComputer,"Fitted computer, stowed coil");
            Check(Mine.Service.paid && Mine.Service.path==2 && (Mine.Service.claimed&8)!=0,
                "guest receipt and chosen specialty restored");
            yield return new WaitForSecondsRealtime(.45f);
            Call(s,"Send",new CoopInput{type="harbor",slot=42});
            while(!Mine.coil)yield return null;
            Check(Mine.returnComputer && Mine.returnPlan,"Plan and fitted gauge on fresh connection");
            Step("shared wreck with private cargo");
            CoopSession.Berth Captain()=>((IDictionary)Get(s,"berths"))[1] as CoopSession.Berth;
            while(Captain()?.book?.Cove(0) is not {course:>0})yield return null;
            var site=Captain().book.Cove(0);
            sharedWreck=site;
            int code=BottleRoute.Code(site,4251,true);
            yield return new WaitForSecondsRealtime(1.18f);
            void Stamp(int op,int n)
            {
                var input=new CoopInput{type="cove",rescueTarget=1,aquarium=0,cargoRevision=site.seed,revision=site.revision,
                    quotePlayers=Mine.Course.revision,slot=op,specimen=n};
                Call(s,"Send",input);Call(s,"Send",input);
            }
            Stamp(23,code);
            while(!Mine.Course.active)yield return null;
            Check(Mine.Course.route==4251 && Mine.Course.floating && Captain().book.bottle?.active!=true,
                "host route remains private on guest");
            for(int k=0;k<5;k++)
            {
                Step("guest checkpoint "+k);
                yield return new WaitForSecondsRealtime(k==3?1.37f:.46f);
                var run=Mine.Course;
                Check(run.step==k && run.active,"guest stamp order "+k);
                if(k==3)Check(run.Goal(site,FulmarLine.Clock).y>site.Point(BottleRoute.Letter(run.Target)).y+.32f,
                    "rising bottle moves on guest");
                int old=run.revision;
                int op=k==4?26:25;
                int target=k==3?6:k==4?0:run.Target;
                Stamp(op,target);
                int attempts=0;
                float sent=Time.realtimeSinceStartup;
                while(Mine.Course.revision==old)
                {
                    if(attempts<2 && Time.realtimeSinceStartup-sent>1.12f)
                    {
                        Debug.Log("PAIR unacknowledged stamp "+k+" retry "+(++attempts));
                        sent=Time.realtimeSinceStartup;
                        Stamp(op,target);
                    }
                    yield return null;
                }
            }
            Check(Mine.Course.clears==1 && Mine.Course.previous==code && Captain().book.Cove(0).course==site.course,
                "guest's cargo delivered once");
            var star=new CoopInput{type="harbor",slot=78,revision=Mine.Course.revision};
            Call(s,"Send",star);Call(s,"Send",star);
            while(Mine.Course.favorite==0)yield return null;
            Check(Mine.Course.favorite==code && Mine.Course.Star(1)==0,"single favorite after duplicate");
            sharedWreck=null;
            Step("guest aims at the cracked camera");
            filmStop=true;
            Update();
            yield return new WaitForSecondsRealtime(.91f);
            while(Call(s,"FilmPrompt",false)==null)yield return null;
            Check(Mine.recoveredFilm==0,"fresh camera still in place");
            Call(s,"FilmPrompt",true);
            Call(s,"Send",new CoopInput{type="film",revision=Wreck.seed,slot=2});
            while(Mine.recoveredFilm==0)yield return null;
            Check(Mine.recoveredFilm==2 && Captain().book.recoveredFilm==0,"replica received only its own picture");
            filmStop=false;
            Step("checking the spring allowance on the replica");
            var body=(BoatTestPlayer)Get(Get(s,"local"),"Motor");
            var patient=body.GetComponent<PlayerHealth>();
            CoopSession.Berth Gear()=>(CoopSession.Berth)Get(s,"OwnBerth");
            springStop=true;
            while(Mine.springVisit==0 || patient.CurrentHealth!=79)yield return null;
            Check(Captain().book.springVisit==0 && patient.CurrentHealth==79,"guest sees the actual recovery");
            yield return new WaitForSecondsRealtime(.58f);
            Check(patient.CurrentHealth==79,"guest sees no seventh heal");
            Step("draw together");
            Call(s,"Send",new CoopInput{type="harbor",slot=49,revision=Gear().canRevision});
            while(Gear().reserve!=40)yield return null;
            supply=Gear().container;
            springStop=false;tankStop=true;
            Update();
            var draw=new CoopInput{type="reserveAir",slot=Gear().id,revision=Gear().canRevision};
            yield return new WaitForSecondsRealtime(.83f);
            Check(!Gear().staging && Gear().reserve==40 && draw.slot!=1,"crew cache confirmed on replica");
            Call(s,"Send",draw);Call(s,"Send",draw);
            while(Gear().reserve!=0 || !Mine.cartridge)yield return null;
            // Berth receipts and the swimmer's authoritative vitals are sent
            // separately. Check the revision now, then wait for the matching pose.
            var air=body.GetComponent<PlayerVitals>();
            Debug.Log($"PAIR guest sees cache revision={Gear().canRevision} from={draw.revision} oxygen={air.Oxygen:F2}");
            Check(Gear().canRevision==draw.revision+2,"one draw per client");
            float poseDeadline=Time.realtimeSinceStartup+2.5f;
            while(air.Oxygen<=54 && Time.realtimeSinceStartup<poseDeadline)yield return null;
            Check(air.Oxygen>54 && air.Oxygen<=74.01f,"two draws shared one tank, guest air "+air.Oxygen);
            Step("pull and vent");
            void Pull(int mode,int version)=>Call(s,"Send",new CoopInput{type="ascentVest",slot=mode,revision=version});
            int jacket=Gear().jacketRevision;
            Pull(1,jacket);
            yield return new WaitForSecondsRealtime(.98f);
            Pull(2,jacket);Pull(2,jacket);
            while(!Gear().lifting)yield return null;
            Check(!Mine.cartridge && Gear().jacketRevision==jacket+1,"guest sees one inflation");
            Pull(0,jacket);
            yield return new WaitForSecondsRealtime(.43f);
            Check(Gear().lifting,"stale vent rejected");
            Pull(0,jacket+1);
            while(Gear().lifting)yield return null;
            Check(!Mine.cartridge && Gear().jacketRevision==jacket+2,"guest sees one vent");
            Step("accepting donor air");
            void Partner(int op,int ticket=0)=>Call(s,"Send",new CoopInput{type="partner",slot=op,revision=ticket,specimen=1});
            while(Gear().link is not {kind:CoopSession.PairKind.Air,ticket:>0})yield return null;
            int hose=Gear().link.ticket;
            Partner(5,hose-1);
            yield return new WaitForSecondsRealtime(.38f);
            Check(!Gear().link.agreed && Gear().link.litres==0,"old consent rejected");
            Partner(5,hose);
            var rigs=(IDictionary)Get(s,"pairRigs");
            while(Gear().link is not {agreed:true,litres:>=4} || !rigs.Contains(hose))yield return null;
            Check(air.Oxygen>28 && rigs.Count==1,"real guest sees the transfer and one hose");
            Partner(6,hose);
            while(Gear().link?.Active==true || rigs.Count>0)yield return null;
            Step("inviting a tether");
            Partner(2);
            while(Gear().link is not {kind:CoopSession.PairKind.Line,agreed:true})yield return null;
            int lineTicket=Gear().link.ticket;
            while(!rigs.Contains(lineTicket))yield return null;
            Check(rigs.Count==1 && lineTicket!=hose,"new line replaces a disconnected hose");
            Partner(6,hose);
            yield return new WaitForSecondsRealtime(.3f);
            Check(Gear().link?.ticket==lineTicket,"stale release cannot cut the next link");
            Partner(6,lineTicket);
            while(Gear().link?.Active==true || rigs.Count>0)yield return null;
            Check(body.BuddyOut==Vector3.zero && !air.InStep,"guest immediately regains free movement");
            Step("return the snag by leaving");
            tankStop=false;
            Check(Wreck.reef is {revision:>0,landed:0} && Gear().litter==0,"guest sees a fresh reef");
            netStop=true;
            Update();
            yield return new WaitForSecondsRealtime(.91f);
            while(Call(s,"ReefPrompt",false)==null)yield return null;
            int coast=Wreck.reef.revision;
            var snag=new CoopInput{type="harp",slot=0,revision=coast};
            Call(s,"Send",snag);Call(s,"Send",snag);
            while(Gear().litter!=1 || Wreck.reef.revision==coast)yield return null;
            Check(Wreck.reef.revision==coast+1 && Wreck.reef.landed==0 && (int)Call(s,"Gathered")==1,
                "guest sees one net on their card and none landed");
            Debug.Log("PAIR HARP 5 carried");
            yield return new WaitForSecondsRealtime(.39f);
        }
        ((DiveStream)Get(s,"socket")).Dispose();
    }
}
#endif

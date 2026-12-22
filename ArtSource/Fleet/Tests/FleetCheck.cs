#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.Collections;
using System.Reflection;
using System.IO;
using System.Linq;
using BelowTheSurface.Inventory;
using BelowTheSurface.Boats;
using BelowTheSurface.Player;
using BelowTheSurface.Ocean;
using BelowTheSurface.Multiplayer;
using Station = BelowTheSurface.Inventory.FishingProfile.Station;
using UnityEngine.UIElements;
[DefaultExecutionOrder(31900)]
public class FleetCheck : MonoBehaviour
{
    int fails,checks;
    int tick;
    public static void RunCrews()
    {
        SessionState.SetBool("crewsOnly",true);
        Run();
    }

    public static void Run()
    {
        SessionState.SetBool("fleetCheck",true);
        EditorSceneManager.OpenScene("Assets/BelowTheSurface/Scenes/OceanTest.unity");
        EditorApplication.EnterPlaymode();
    }

    [RuntimeInitializeOnLoadMethod]
    static void Init()
    {
        if (!SessionState.GetBool("fleetCheck",false)) return;
        SessionState.EraseBool("fleetCheck");
        new GameObject("Fleet QA").AddComponent<FleetCheck>();
    }

    const BindingFlags F = BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public;
    static object Read(object o,string field) => o.GetType().GetField(field,F).GetValue(o);
    static void Write(object o,string field,object value) => o.GetType().GetField(field,F).SetValue(o,value);
    static object Call(object o,string method,params object[] args) => o.GetType().GetMethod(method,F).Invoke(o,args);
    void Check(bool ok,string what)
    {
        checks++;
        if (!ok) { fails++; Debug.LogError("FLEET FAIL "+what); }
    }
    void Update(){ if(++tick>3700)EditorApplication.Exit(3); }

    sealed class Loopback : IDiveChannel
    {
        public bool Connected => true;
        public bool Finished => false;
        public string Error => null;
        public bool Read(out string message) { message=null; return false; }
        public void Dispose() {}
        public CoopState last, fourth;
        public string raw;
        public void Send(string text)
        {
            var envelope=JsonUtility.FromJson<CoopEnvelope>(text);
            raw=envelope.message;
            last=JsonUtility.FromJson<CoopState>(raw);
            if (last.type=="joined" && envelope.peer==4) fourth=last;
        }
    }

    void TestCrews(CoopSession session,FishingProfile host,FishSchool school)
    {
        var wire = new Loopback();
        Write(session,"socket",wire);
        var roster=(IDictionary)Read(session,"peers");
        var main=host.Boat;
        int baseHull=main.HullCost(2),personal=main.Cost(1,host.Cargo);
        int baseFish=((IList)Read(school,"school")).Count;
        int version=(int)session.GetType().GetProperty("Version",F).GetValue(session);
        void Join(int id,int key) => Call(session,"HandleInput",id,new CoopInput{type="join",version=version,nickname="QA"+key},"fleet-qa-"+key);
        Check(roster.Count==1 && main.Divers==1 && Read(session,"secondary")==null,"solo");
        for(int id=2;id<=6;id++)
        {
            Join(id,id);
            Check(roster.Count==id && main.Divers==id,"roster "+id);
            Check((Read(session,"secondary")!=null)==(id>3),"second launch "+id);
            Check(main.HullCost(2)==Mathf.CeilToInt(baseHull*(100+15*(id-1))/100f) && main.Cost(1,host.Cargo)==personal,"only shared costs "+id);
            Check(((IList)Read(school,"school")).Count>baseFish,"fish growth "+id);
            baseFish=((IList)Read(school,"school")).Count;
        }
        var second=(BoatPrefab)Read(Read(session,"secondary"),"boat");
        Check(second && second!=main && second.gameObject.activeInHierarchy && second.Divers==6,"second vessel");
        Check(Seafloor.ShelfIndex(OceanRenderer.Active.FloorSeed,second.transform.position.x,second.transform.position.z)==0,"second launch shelf");
        Check((float)session.GetType().GetProperty("HuntRate",F).GetValue(session)==2,"scaled hunts");
        for(int id=2;id<=6;id++)
        {
            var diver=Read(roster[id],"Diver");
            var p=(FishingProfile)diver.GetType().GetProperty("Profile",F).GetValue(diver);
            var target=id<=3?main:second;
            Check(p.Boat==target && Read(p,"sellingStation")==target.transform.Find("FishMarket"),"crew stores "+id);
            Check(Vector3.Distance(p.transform.position,target.PlayerSpawns[(id-1)%3].position)<1,"spawn "+id);
            Check(p.Cargo!=host.Cargo && p.Cargo!=target.Storage,"personal cargo "+id);
        }
        Join(7,7);
        Check(roster.Count==6 && wire.last.type=="rejected","reject seventh");
        Call(session,"RemovePeer",5);
        Join(8,4);
        Check(roster.Count==5 && wire.last.type=="rejected","reject duplicate");
        Join(8,5);
        Check(roster.Count==6 && (int)Read(roster[8],"Seat")==4,"reclaim empty seat");
        Call(session,"UpdateCrews");
        Check(((IDictionary)Read(Read(session,"primary"),"members")).Count==3 &&
            ((IDictionary)Read(Read(session,"secondary"),"members")).Count==3,"two crews");
        var observers=school.OnlineObservers;
        school.OnlineObservers=new Transform[]{main.transform,second.transform};
        Call(school,"Update");
        var slots=(IList)Read(school,"school");
        var extra=school.CaptureFish().Where(p=>(int)Read(slots[p.index],"minPlayers")>1).ToArray();
        Check(extra.Length>0,"extra fish spawned");
        foreach(var deck in school.OnlineObservers)
            Check(extra.Any(p=>Vector3.Distance((Vector3)Call(school,"ClosestObserver",slots[p.index],0f),deck.position)<.01f),"fish for "+deck.name);
        school.OnlineObservers=observers;
        int quote=second.Storage.revision;
        int charge=second.Cost(3);
        foreach(int id in new[]{4,6})
        {
            var diver=Read(roster[id],"Diver");
            var p=(FishingProfile)diver.GetType().GetProperty("Profile",F).GetValue(diver);
            p.Load(null);
            p.SetAdminBalance(50000);
            var motor=p.GetComponent<BoatTestPlayer>();
            motor.RestoreMotion(second.transform.TransformPoint(.48f,.113f,-1.88f),Vector3.zero,0,1,1,second.GetComponent<Rigidbody>());
            motor.SetNetworkState(false,true,0);
            Check(p.Near(Station.Gear),"second deck shop "+id);
            var order=new CoopInput{type="pump",slot=3,quotePlayers=6,boatRevision=quote,
                revision=(int)Read(roster[id],"Revision"),cargoRevision=p.Cargo.revision};
            Call(session,"HandleInput",id,order,"fleet-qa-"+id);
            Check(p.Balance==50000-(id==4?charge:0),"simultaneous shared order "+id);
        }
        Check(second.Storage.revision==quote+1 && second.Level(3)==1 && main.Level(3)==0,"one charge on correct boat");
        main.AnchorDown=.1f;
        second.AnchorDown=.87f;
        Call(session,"LateUpdate");
        Call(session,"PublishWorld");
        var snapshot=wire.last;
        Check(snapshot.twoBoats && snapshot.divers.Count(d=>d.crew==1)==3 && snapshot.second.anchorDown==.87f &&
            snapshot.anchorDown==.1f,"two independent anchor poses");
        Check(!wire.raw.Contains("\"cargo\"") && !wire.raw.Contains("\"slots\"") && !wire.raw.Contains("\"balance\"") &&
            !wire.raw.Contains("\"fishLedger\""),"public packet excludes all private fields");
        Debug.Log("FLEET SIX "+wire.raw.Length+" JSON "+SteamWorld.Encode(snapshot).Length+" Steam");
        Call(session,"HandleInput",4,new CoopInput{type="pump",slot=3,quotePlayers=5},"fleet-qa-4");
        Check(wire.last.type=="purchase_feedback" && wire.last.feedback.StartsWith("Crew"),"stale quote rejected");
        foreach(int id in new[]{2,3,4,6,8}) Call(session,"RemovePeer",id);
        Check(main.Divers==1 && main.HullCost(2)==baseHull,"restore solo prices");
        Call(session,"Receive",wire.fourth);
        Call(session,"Receive",snapshot);
        Check(host.Boat==second && ((IDictionary)Read(session,"avatars")).Count==5,"second crew guest");
        var pose=snapshot.divers.Single(d=>d.id==4);
        Check(Vector3.Distance(host.transform.position,pose.point)<1 && second.Divers==6,"guest reconciliation");
    }

    void TestGuide(FishingProfile p)
    {
        var tracker = new FirstDive();
        Check(!tracker.SkipHeld(true,1.99f) && !tracker.SkipHeld(false,.1f) && !tracker.SkipHeld(true,.2f),"skip cancellation");
        Check(tracker.SkipHeld(true,1.81f) && !tracker.SkipHeld(true,.2f),"two second skip fires once");
        string qa = "test."+System.Guid.NewGuid().ToString("N");
        string prefix = DiveDisplay.SlotKey(DiveDisplay.SaveSlot)+".profile."+qa;
        p.Load(qa);
        Check(p.Learning && p.Guide==0,"new guide");
        p.Boat.AnchorDown = 1;
        Call(p,"TrackDive");
        Check(!p.Unseen(FishingProfile.Lesson.Anchor),"anchor already down");
        p.Boat.AnchorDown = 0;
        p.GuideRequest(FishingProfile.Lesson.Restart);
        p.WalkDeck(1.5f);
        p.GuideRequest(FishingProfile.Lesson.Fish);
        Check(p.Unseen(FishingProfile.Lesson.Fish),"reject spoofed catches");
        p.LessonDone(FishingProfile.Lesson.Fish);
        p.GuideRequest(FishingProfile.Lesson.Journal);
        p.Load(qa+"2");
        Check(p.Guide==0,"new peer");
        p.GuideRequest(FishingProfile.Lesson.Skip);
        p.Load(qa);
        Check(p.QuarterMetres==6 && p.Learning && !p.Unseen(FishingProfile.Lesson.Fish),"resume player");
        p.WalkDeck(1.51f);
        Check(p.NextLesson==FishingProfile.Lesson.Anchor,"self walk");
        for(int i=1;i<9;i++) if(i!=5)p.LessonDone((FishingProfile.Lesson)i);
        Check(!p.Learning && p.CelebrateDive,"out of order completion");
        p.GuideRequest(FishingProfile.Lesson.Storm);
        p.Load(qa);
        Check(!p.Learning && !p.CelebrateDive && !p.Unseen(FishingProfile.Lesson.Storm),"completed, tip saved");
        p.GuideRequest(FishingProfile.Lesson.TipsOff);
        long balance = p.Balance;
        p.GuideRequest(FishingProfile.Lesson.Restart);
        Check(p.Learning && p.NextLesson==FishingProfile.Lesson.Walk && p.Balance==balance && !p.TipsEnabled,"restart");
        p.Load(qa+"2");
        Check(!p.Learning && p.TipsEnabled,"skip persists independently");
        p.Load(null);
        PlayerPrefs.DeleteKey(prefix);
        PlayerPrefs.DeleteKey(prefix+"2");
        var root = Resources.Load<VisualTreeAsset>("LanternWatch").CloneTree();
        FirstDive.BindSettings(root.Q("graphics"),p);
        Check(root.Query<Button>().ToList().Any(b=>b.text=="Restart Tutorial"),"tutorial settings");
    }

    IEnumerator Start()
    {
        if(!DiveDisplay.Active)new GameObject("QA").AddComponent<DiveDisplay>();
        for(int i=0;i<9;i++)yield return null;
        Time.captureDeltaTime=1f/30;
        var profile=FindAnyObjectByType<FishingProfile>();
        var motor=profile.GetComponent<BoatTestPlayer>();
        var interaction=profile.GetComponent<DiveInteraction>();
        var boat=profile.Boat;
        var hull=boat.transform;
        var body=boat.GetComponent<Rigidbody>();
        var session=FindAnyObjectByType<CoopSession>();
        var env=FindAnyObjectByType<UnderwaterEnvironment>();
        env.SetHour(OceanRenderer.Active,15.65f);
        motor.ServerControlled=true;
        profile.Load(null);
        if (SessionState.GetBool("crewsOnly",false))
        {
            SessionState.EraseBool("crewsOnly");
            TestCrews(session,profile,FindAnyObjectByType<FishSchool>());
            Debug.Log("CREWS DONE "+checks+" checks, "+fails+" failed.");
            EditorApplication.Exit(fails==0?0:1);
            yield break;
        }
        TestGuide(profile);
        int worldSeed=OceanRenderer.Active.FloorSeed;
        float Shelf(int n,float x=0) => Seafloor.ShelfCenter(worldSeed,n,x);
        Check(Seafloor.ShelfIndex(worldSeed,hull.position.x,hull.position.z)==0,"launch shelf");
        for(int stage=0;stage<16;stage++)
        {
            var at=new Vector3(0,0,Shelf(stage));
            float bed=Seafloor.Height(at);
            Check(Seafloor.ShelfIndex(worldSeed,0,at.z)==stage && bed==Seafloor.Height(at+Vector3.down*1500),"open floor "+stage);
            float fall=bed-Seafloor.Height(new Vector3(0,0,Shelf(stage+1)));
            Check(fall>5 && (stage<3 ? fall<30 : fall>32),"step "+stage+" drop "+fall);
        }
        string worldKey="TestShelf."+System.Guid.NewGuid().ToString("N");
        int firstSeed=Seafloor.WorldSeed(worldKey);
        Check(firstSeed==Seafloor.WorldSeed(worldKey) && firstSeed!=Seafloor.WorldSeed(worldKey+"2"),"save seed");
        PlayerPrefs.DeleteKey(worldKey+".shelfSeed");PlayerPrefs.DeleteKey(worldKey+"2.shelfSeed");
        profile.AdjustDevCash(850000);
        profile.AdjustDevCash(250000);
        var cam=Camera.main;
        var rt=new RenderTexture(1360,800,24,RenderTextureFormat.DefaultHDR);
        void Picture(string file,Vector3 position,Vector3 aim,float fov)
        {
            var r=cam.transform.rotation;var p=cam.transform.position;float angle=cam.fieldOfView;
            var renderers=profile.GetComponentsInChildren<Renderer>().Where(x=>x.enabled).ToArray();
            Canvas.ForceUpdateCanvases();
            var signs=hull.GetComponentsInChildren<Canvas>().Where(x=>x.enabled && x.name!="Depth telemetry").ToArray();
            if(!file.EndsWith("Dock"))foreach(var sign in signs)sign.enabled=false;
            foreach(var part in renderers)part.enabled=false;
            cam.targetTexture=rt;cam.fieldOfView=fov;
            cam.transform.position=hull.TransformPoint(position);
            cam.transform.LookAt(hull.TransformPoint(aim),hull.up);
            if(file.StartsWith("Encounter"))Call(env,"LateUpdate");
            cam.Render();
            RenderTexture.active=rt;
            var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGBA32,false);
            tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
            File.WriteAllBytes("Logs/"+file+".png",tex.EncodeToPNG());Destroy(tex);
            RenderTexture.active=null;cam.targetTexture=null;
            cam.transform.SetPositionAndRotation(p,r);cam.fieldOfView=angle;
            foreach(var part in renderers)part.enabled=true; foreach(var sign in signs)sign.enabled=true;
        }
        void Move(Vector2 dir){motor.StepNetworkInput(dir,0,hull.eulerAngles.y,0,false,1f/30);}
        void Stand(float x,float z)
        {
            motor.RestoreMotion(hull.TransformPoint(new Vector3(x,.113f,z)),Vector3.zero,0,1,1,body);
            motor.SetNetworkState(false,true,0);
            for(int j=0;j<5;j++) Move(Vector2.zero);
        }
        void Aim(Station station)
        {
            motor.View.LookAt(profile.StationPoint(station)+motor.View.position-motor.StationEye);
            Check(profile.Near(station)&&profile.Focus==station,boat.HullTier+" "+station+" found "+profile.Focus+" from "+hull.InverseTransformPoint(motor.transform.position));
        }
        var peers=(IDictionary)Read(session,"peers");
        var peer=System.Activator.CreateInstance(typeof(CoopSession).GetNestedType("Peer",BindingFlags.NonPublic));
        Write(peer,"Diver",Read(session,"local"));
        const int total = 18;
        Check((float)Read(boat,"bowReach")>0 && boat.pumpSeconds==5 && boat.unzipSeconds>0,"winch and lock settings");
        Check(BoatPrefab.HullCount==total,"18 hulls");
        foreach(int i in new[]{3,4,15})
        {
            boat.ReceiveHold(new BoatPrefab.Hold{hullTier=i,legacyCount=90});
            Check(boat.HullTier==2&&boat.Storage.legacyCount==90,"early save "+i);
        }
        foreach(int i in new[]{3,4})
        {
            boat.ReceiveHold(new BoatPrefab.Hold{windward=true,undertow=i==4,legacyCount=87,rescueLevel=2});
            Check(boat.HullTier==i&&boat.Storage.legacyCount==87&&boat.Storage.rescueLevel==2,"legacy ownership "+i);
        }
        boat.ReceiveHold(new BoatPrefab.Hold{rescueLevel=1});
        profile.Cargo.legacyCount=3;
        foreach(var old in new[]{(11,"Iceblink",13),(12,"Starveil",11),(13,"Redshift",12)})
        {
            boat.ReceiveHold(new BoatPrefab.Hold{fleetTier=old.Item1,crownfin=true});
            Check(boat.HullTier==old.Item3&&BoatPrefab.HullName(boat.HullTier)==old.Item2,"preserve "+old.Item2);
        }
        boat.ReceiveHold(new BoatPrefab.Hold{rescueLevel=1});
        float lastSpan=0, lastBeam=0;
        for(int n=1;n<=total;n++)
        {
            var tag=BoatPrefab.HullName(n);
            Physics.SyncTransforms();
            if(n>1)
            {
                if(n<=3)Stand(0,-1.42f);else Stand(.55f,-1.904f);
                Aim(Station.Gear);
                if(n==2)
                {
                    var shop=profile.GetComponent<FishingHUD>();
                    shop.Show(true);
                    var root=(VisualElement)Read(shop,"view");
                    var section=Read(shop,"section");
                    Write(shop,"section",System.Enum.Parse(section.GetType(),"Hull"));
                    for(int page=1;page<=total;page++)
                    {
                        Write(shop,"page",page-1);
                        Call(shop,"Refresh");
                        Check(root.Q<Label>("page").text==page+" / "+total&&root.Q<Button>("next").enabledSelf==(page<total)&&root.Q<Button>("prev").enabledSelf==(page>1),"navigation "+page);
                        Check(root.Q<Label>("product").text==BoatPrefab.HullName(page),"label "+page);
                        Check(root.Q<UnityEngine.UIElements.Image>("portrait").image==boat.HullPreview(page),"picture "+page);
                    }
                    Check(!profile.CargoAction("bellBuy",0),"bell locked on Tidefin");
                    shop.Close();
                    Aim(Station.Gear);
                }
                long previous=profile.Balance;
                Check(!profile.CargoAction("hull",n+1),"skip "+n);
                bool bought=profile.CargoAction("hull",n);
                Check(bought&&profile.Balance==previous-boat.HullCost(n),"buy "+tag);
                if(!bought)boat.ReceiveHold(new BoatPrefab.Hold{crownfin=true,fleetTier=n>=3?n:0,rescueLevel=1});
            }
            if(n==2)
            {
                Stand(0,-1.42f); Aim(Station.Gear);
                var shop=profile.GetComponent<FishingHUD>();
                shop.Show(true);
                Write(shop,"section",System.Enum.Parse(Read(shop,"section").GetType(),"BoatGear"));
                Write(shop,"page",1);
                Call(shop,"Refresh");
                Check(((VisualElement)Read(shop,"view")).Q<Label>("page").text=="2 / 2","boat gear bell page");
                long beforeBell=profile.Balance;
                Check(profile.CargoAction("bellBuy",0)&&boat.HasBell&&profile.Balance==beforeBell-boat.bellPrice,"bell purchase");
                Check(!profile.CargoAction("bellBuy",0),"bell already owned");
                Call(shop,"Refresh");
                shop.Close();
                boat.Bell.Display(boat);
                Check(Read(boat.Bell,"model") is GameObject bellModel && bellModel && bellModel.transform.Find("GEO-OuterZip"),"Nautilus model");
                body.interpolation=RigidbodyInterpolation.None;
                Check(!profile.CargoAction("bellUpgrade",2),"cannot skip pressure upgrades");
                for(int track=0;track<3;track++)for(int tier=1;tier<4;tier++){
                    long balance=profile.Balance;
                    Check(profile.CargoAction("bellUpgrade",track*10+tier)&&profile.Balance==balance-boat.HabitatStep(track,tier+1).price,"upgrade "+track+" "+tier);
                    Check(!profile.CargoAction("bellUpgrade",track*10+tier),"no duplicate sale");
                }
                profile.AdjustDevCash(26000);
                for(int stepIndex=0;stepIndex<4;stepIndex++)Check(profile.CargoAction("supply",stepIndex),"repair supplies "+stepIndex);
                for(int step=0;step<3;step++)
                {
                    Check(profile.CargoAction("bellOptics",step),"underglow "+step);
                    Check(profile.CargoAction("bellOptics",10+step),"optics "+step);
                }
                Check(boat.CameraCount==6 && boat.UnderLevel==3 && !profile.CargoAction("bellOptics",13),"security limit");
                Check(boat.PressureRating==250 && boat.LowerSpeed==12 && boat.ReturnSpeed==10,"maximum rating");
                var previousPosition = body.position;
                body.position = hull.position = new Vector3(0,previousPosition.y,Shelf(4));
                Physics.SyncTransforms();
                var b = boat.Bell;
                void Pose(float depth)
                {
                    b.Depth=depth;
                    b.Display(boat);
                    Physics.SyncTransforms();
                }
                void Shot(string title,Vector3 from,Vector3 to,float degrees)
                    => Picture("Nautilus"+title,hull.InverseTransformPoint(b.Point(boat,from)),hull.InverseTransformPoint(b.Point(boat,to)),degrees);
                Pose(5);
                var deploymentSleeve=(Transform)Read(b,"sleeve");
                Check(deploymentSleeve.localScale.y>.99f,"cinched deployment sleeve");
                Pose(5.91f);
                Check(deploymentSleeve.localScale.y>.28f && deploymentSleeve.localScale.y<.68f,"sleeve clip in transit");
                Pose(5);
                Shot("Stowed",new(6,0,9),new(0,1,0),46);
                var console=(Transform)Read(b,"station");
                var center=hull.InverseTransformPoint(console.position);
                Picture("NautilusConsole",center+new Vector3(-.53f,.42f,1.16f),center,44);
                Pose(15);
                Shot("Rig",new(14,0,20),new(0,5,0),52);
                var runner=(Transform)Read(b,"innerPull");
                var outerRunner=(Transform)Read(b,"outerPull");
                Check((runner.localPosition-new Vector3(-.88f,-1.19f,CabinLock.Inner)).magnitude<.01f &&
                    Mathf.Abs(outerRunner.localPosition.z-CabinLock.Outer)<.01f,"closed zipper clips");
                b.Lock.inner=.5f;
                for(int k=0;k<12;k++)b.Display(boat);
                Check((runner.localPosition-new Vector3(0,1.05f,CabinLock.Inner)).magnitude<.01f &&
                    Vector3.Dot(runner.localRotation*Vector3.up,Vector3.right)>.99f,"runner follows crown");
                b.Lock.inner=0;
                for(int k=0;k<12;k++)b.Display(boat);
                Shot("Closed",new(2,0,11),new(0,-.12f,6),55);
                Shot("Room",new(0,.28f,3.45f),new(0,-.15f,-2),80);
                var outside=new Vector3(0,-.38f,8.3f);
                var lockPos=new Vector3(0,-.42f,5.8f);
                void Advance(Vector3 pos,bool held,int frames,int who=1)
                {
                    for(int j=0;j<frames;j++) {
                        b.Lock.Advance(1/30f,5,1.55f,who,pos,held);
                        b.Display(boat);
                        if(b.Lock.inner*b.Lock.outer>0 || b.Lock.water>0 && b.Lock.inner>0 || b.Lock.water<1 && b.Lock.outer>0) Check(false,"pressure seal");
                    }
                    Physics.SyncTransforms();
                }
                Advance(outside,true,55);
                Check(b.Lock.outer==1 && !((Collider)Read(b,"outerDoor")).enabled,"open entrance");
                Shot("Open",new(0,-.18f,10),new(0,-.12f,5),53);
                motor.CabinSeat=1;
                void Place(Vector3 waist)
                {
                    motor.RestoreMotion(b.Point(boat,waist-Vector3.up*.8f),Vector3.zero,0,1,1,null);
                    motor.SetNetworkState(true,false,0);
                }
                Place(outside);
                for(int j=0;j<20;j++){
                    Move(Vector2.down);
                }
                var inside=b.Local(boat,motor.transform.position);
                Debug.Log("BELL crossing "+inside);
                Check(CabinLock.InLock(inside),"swim through open zip "+inside);
                Check(DivingBell.Passage(b.Point(boat,outside),-hull.forward,2).magnitude<.9f,"only owner crosses");
                Advance(lockPos,true,117);
                Shot("Drain",new(0,.33f,6.88f),new(.32f,-.41f,4.7f),81);
                Advance(lockPos,false,95);
                Check(b.Lock.water==0 && b.Lock.pump==0 && b.Lock.outer==0,"dry lock");
                Place(lockPos);
                for(int j=0;j<9;j++)Move(Vector2.zero);
                Check(!motor.IsSwimming && motor.IsGrounded && profile.PressureDepth==0,"safe air pocket");
                Advance(lockPos,true,55);
                for(int j=0;j<20;j++)Move(Vector2.down);
                var room=b.Local(boat,motor.transform.position);
                Check(DivingBell.Room(room) && !motor.IsSwimming,"walk into cabin "+room);
                Advance(new(0,-.5f,3.1f),false,55);
                foreach(var place in new[]{(1.39f,Station.Market),(-1.39f,Station.Storage),(-.63f,Station.Gear)})
                {
                    Place(new Vector3(Mathf.Sin(place.Item1)*2.19f,-.43f,Mathf.Cos(place.Item1)*2.19f));
                    for(int j=0;j<9;j++)Move(Vector2.zero);
                    Aim(place.Item2);
                }
                Check(!b.Lock.Busy,"release after entry");
                Place(new Vector3(.64f,-.43f,-2.27f));
                for(int j=0;j<10;j++)Move(Vector2.zero);
                motor.View.LookAt(b.Point(boat,new(.86f,.245f,-3.43f))+motor.View.position-motor.StationEye);
                Check(profile.AtComputer&&profile.CargoAction("screen",1),"access security");
                Check(!b.Control(boat,2,"screen",1)&&!b.Control(boat,2,"relay",1),"exclusive control");
                Check(profile.CargoAction("relay",1)&&profile.CargoAction("relay",2)&&profile.CargoAction("aim",6120070),"operate lights");
                b.Display(boat);
                var bag=profile.GetComponent<PlayerInventory>();
                var hp=profile.GetComponent<PlayerHealth>();
                b.Monitor(profile,motor,bag,hp);
                Check(b.Watching&&Read(b,"feed") is RenderTexture rt1 && rt1.IsCreated(),"local CCTV");
                Check(profile.CargoAction("screen",0),"release CCTV");
                b.Monitor(profile,motor,bag,hp);
                Check(!motor.MenuOpen&&!bag.MenuOpen,"return cursor");
                Place(new Vector3(-1.37f,-.43f,-1.54f));
                for(int j=0;j<10;j++)Move(Vector2.zero);
                motor.View.LookAt(b.Point(boat,new(-2.24f,-.35f,-2.30f))+motor.View.position-motor.StationEye);
                var patient=profile.GetComponent<PlayerHealth>();
                patient.ApplyDamage(76);
                Check(patient.Critical && motor.Injured && !patient.IsDead,"critical injury");
                Check(profile.CargoAction("treat",1)&&patient.CurrentHealth==74&&!patient.Critical,"medical bed");
                Check(!profile.CargoAction("treat",1),"treatment cooldown");
                patient.RestoreHealth(100);
                Advance(new(0,-.5f,3.1f),true,55);
                Advance(lockPos,true,85);
                Advance(lockPos,false,130);
                Check(b.Lock.water==1 && b.Lock.inner==0,"reflood");
                Advance(lockPos,true,55);
                Check(b.Lock.outer==1,"exit");
                Advance(default,false,55,0);
                Check(!b.Lock.Busy,"disconnect cleanup");
                var vitals=profile.GetComponent<PlayerVitals>();
                profile.SetGear(0,true);
                foreach(bool rope in new[]{false,true})
                {
                    Place(new Vector3(rope ? 1.72f : -1.72f,-.44f,5.61f));
                    motor.View.LookAt(b.Socket(boat,rope)+motor.View.position-motor.StationEye);
                    Check(profile.AtSocket(rope)&&profile.CargoAction(rope?"habitatRope":"habitatHose",1),"connect "+rope);
                    if (!rope)Check(Vector3.Distance(profile.Outlet,b.Socket(boat,false))<.04f,"vacuum origin");
                    if (!rope)Check(profile.CargoAction("habitatHose",0),"detach hose");
                }
                profile.SetGear(0,false);
                profile.SetDiveOptions(0,false,0,true);
                Place(new Vector3(0,-.38f,11.8f));
                vitals.ApplyNetworkState(37,15);
                var original=peers[1];
                peers[1]=peer;
                Call(session,"UpdateRescue");
                Check(!motor.ChamberEmergency,"no premature emergency pull");
                vitals.ApplyNetworkState(11*vitals.DrainRate,15);
                for(int j=0;j<345;j++)
                {
                    Call(session,"UpdateRescue");
                    b.Display(boat);
                    Physics.SyncTransforms();
                    Move(Vector2.zero);
                }
                var rescued=b.Local(boat,motor.transform.position);
                Check(CabinLock.InLock(rescued)&&b.Lock.water==0&&!motor.IsSwimming,"dry rescue "+rescued+" water "+b.Lock.water+" owner "+b.Lock.owner);
                Call(vitals,"Update");
                Check(vitals.Oxygen>11*vitals.DrainRate&&!vitals.HeadUnderwater,"replenish in airlock");
                motor.ChamberLine=motor.Hooked=motor.ChamberEmergency=false;
                motor.SetRescue(boat,0,0,false);
                profile.SetDiveOptions(0,false,0);
                vitals.RefillOxygen();
                if(original!=null)peers[1]=original;else peers.Remove(1);
                b.Lock=CabinLock.Standby;
                b.Tick(boat,false);
                var remote=Call(session,"SpawnDiver",1,true);
                var passenger=(BoatTestPlayer)remote.GetType().GetProperty("Motor").GetValue(remote);
                var helperPeer=System.Activator.CreateInstance(peer.GetType());
                Write(helperPeer,"Diver",remote);
                peers[1]=peer;
                peers[2]=helperPeer;
                Place(outside);
                passenger.GetComponent<PlayerHealth>().ApplyDamage(75);
                passenger.RestoreMotion(b.Point(boat,new(0,-1.18f,9.49f)),Vector3.zero,0,1,1,null);
                passenger.SetNetworkState(true,false,0);
                motor.View.LookAt(passenger.transform.position+Vector3.up+motor.View.position-motor.StationEye);
                Write(peer,"ZipUntil",Time.unscaledTime+3);
                for(int j=0;j<32;j++) Call(session,"Assist");
                Check(motor.Carrying&&passenger.Carried,"pickup teammate");
                Write(peer,"ZipUntil",0f);
                Call(session,"Assist");
                Write(peer,"ZipUntil",Time.unscaledTime+3);
                for(int j=0;j<448;j++)
                {
                    if(j==24)Write(peer,"ZipUntil",0f);
                    Call(session,"Assist");
                    Call(session,"UpdateHabitat");
                    b.Display(boat);
                    Physics.SyncTransforms();
                }
                var delivered=b.Local(boat,passenger.transform.position);
                Check(!motor.Carrying&&!passenger.Carried&&DivingBell.Room(delivered)&&b.Lock.water==0,"handoff "+delivered+" lock "+b.Lock.owner);
                Check(!CabinLock.InLock(b.Local(boat,motor.transform.position)),"rescuer outside lock");
                peers.Remove(2);
                passenger.gameObject.SetActive(false);
                Destroy(passenger.gameObject);
                if(original!=null)peers[1]=original;else peers.Remove(1);
                b.Lock=CabinLock.Standby;
                b.Tick(boat,false);
                int wallet=profile.CargoCount;
                peers[1]=peer;
                var predator=(CoopSession.DiveState)Read(session,"dive");
                predator.target=1;
                predator.shark=b.Point(boat,new(.07f,-.13f,10));
                predator.direction=(b.Point(boat,Vector3.zero)-predator.shark).normalized;
                predator.phase=CoopSession.Hunt.Rush;
                Place(lockPos);
                Check(!(bool)Call(session,"WitnessedEntry",Read(session,"local")),"sealed door hides divers");
                Advance(outside,true,55);
                Check((bool)Call(session,"WitnessedEntry",Read(session,"local")),"witnessed entry");
                for(int j=0;j<170;j++)Call(session,"SwimPredator");
                Check(boat.Condition.Worst==boat.impactDamage,"predator impact");
                predator.phase=CoopSession.Hunt.Away;
                b.Lock=CabinLock.Standby;
                if(original!=null)peers[1]=original;else peers.Remove(1);
                int first=boat.Condition.loss[0]>0?0:3;
                var pane=b.Window(boat,first);
                var nrm=(pane-b.Point(boat,Vector3.zero)).normalized;
                motor.RestoreMotion(pane+nrm*1.1f-Vector3.up,Vector3.zero,0,1,1,null);
                motor.SetNetworkState(true,false,0);
                motor.View.LookAt(pane+motor.View.position-motor.StationEye);
                Check(b.RepairSite(boat,motor)==first,"target damaged pane");
                peers[1]=peer;
                Write(peer,"ZipUntil",Time.unscaledTime+2);
                for(int j=0;j<140;j++)Call(session,"UpdateMaintenance");
                Write(peer,"ZipUntil",0f);
                if(original!=null)peers[1]=original;else peers.Remove(1);
                Check(boat.Condition.Worst==0&&boat.Condition.stock[0]==0,"patched witnessed strike");
                for(int stepIndex=0;stepIndex<3;stepIndex++)Check(!b.Impact(boat,0),"gradual damage");
                Check(boat.Condition.loss[0]==81 && boat.Condition.loss[1]==0,"independent panels");
                b.Display(boat);
                Shot("Cracks",new(1.44f,.02f,.56f),new(4.02f,0,1.67f),61);
                Check(b.Impact(boat,0)&&b.Wreck&&!b.Ready,"breach");
                b.Display(boat);
                Check(!DivingBell.Dry(b.Point(boat,Vector3.zero))&&!b.Command(boat,-1),"flood disabled");
                boat.ReceiveHold(JsonUtility.FromJson<BoatPrefab.Hold>(JsonUtility.ToJson(boat.Storage)));
                Check(boat.Condition.stage==1 && boat.Condition.loss[0]==100 && boat.CameraCount==6,"damage saved");
                for(int j=0;j<70;j++)b.Service(boat,0,-1,null,.05f);
                Check(b.Ingress==1,"flood reaches ceiling");
                boat.Condition.stock[2]=0;
                for(int stage=1;stage<=5;stage++)
                {
                    for(int j=0;j<260 && boat.Condition.stage==stage&&!b.Pumping;j++) b.Service(boat,1,0,motor,.05f);
                    Check(boat.Condition.stage==stage+1||b.Pumping,"repair stage "+stage);
                }
                for(int j=0;j<182;j++)b.Service(boat,0,-1,null,.05f);
                Check(!b.Wreck&&b.Ready&&boat.Condition.Worst==0&&profile.CargoCount==wallet&&boat.PressureRating==250,"crew recovery");
                b.Tick(boat,false);
                Pose(5);
                boat.AnchorDown=0;
                body.position = hull.position = previousPosition; Physics.SyncTransforms();
                Stand(0,-1.42f);
            }
            boat.ReceiveHold(JsonUtility.FromJson<BoatPrefab.Hold>(JsonUtility.ToJson(boat.Storage)));
            Check(boat.HasBell==(n>=2),"bell ownership "+tag);
            Check(boat.HullTier==n&&boat.Storage.hullTier==n&&boat.Storage.rescueLevel==1&&profile.Cargo.legacyCount==3,"save "+tag);
            Check(boat.HullPreview(n),"preview "+tag);
            Check(profile.CargoLimit==(n==1?35:40+10*(n-2)),"hold "+tag+" "+profile.CargoLimit);
            Physics.SyncTransforms();
            for(int k=0;k<12;k++){yield return null;Move(Vector2.zero);}
            var dock=boat.GetComponentInChildren<VacuumDock>();
            Check(dock && Vector3.Distance(dock.transform.position,profile.Outlet)<.01f &&
                dock.GetComponent<MeshRenderer>().sharedMaterials[1].color==boat.DockPaint,"vacuum fitting "+tag);
            int i=0;
            foreach(var lod in boat.GetComponentInChildren<LODGroup>().GetLODs())
            {
                var r=lod.renderers[0];var m=r.GetComponent<MeshFilter>().sharedMesh;
                Check(m.name.Contains(tag+"_LOD"+i)&&m.subMeshCount==2&&r.sharedMaterials.All(x=>x&&x.shader.isSupported),"mesh "+tag+" "+i+" "+m.name);
                if(n>=3)Check(r.sharedMaterials[0].name=="FleetLacquer"&&r.sharedMaterials[1].name=="FleetGlass","materials "+tag+" "+i);
                i++;
            }
            Check(i==3,"three LODs");
            var controllers=hull.GetComponentsInChildren<MarineFixture>().Where(x=>x.name=="Breaker lever").Count();
            Check(controllers==(n>=3?2:0),"breakers "+tag);
            Debug.Log("FLEET "+n+" "+tag+" / "+boat.RiggingSource.bounds.size+" / "+profile.Balance+" / winch "+hull.InverseTransformPoint(boat.Windlass.position).ToString("F3"));
            if(n<3){
                if(n==2)Picture("Crownfin",new(-10.5f,5.18f,6.33f),new(0,1.07f,.09f),27);
                continue;
            }
            float w=boat.HalfBeam;
            if(n>=13)
            {
                float length=boat.BowLength+boat.SternLength;
                Check(length>lastSpan&&w>lastBeam,"longer and wider "+tag);
                lastSpan=length;
                lastBeam=w;
            }
            foreach(int sign in new[]{-1,1})
            {
                void Swim(float z)
                {
                    motor.RestoreMotion(hull.TransformPoint(new Vector3(sign*(w+.61f),-1.19f,z)),Vector3.zero,0,1,1,null);
                    motor.SetNetworkState(true,false,0);
                }
                Swim(1.61f);
                Check(!motor.BeginClimb(hull),"blocked rail "+tag);
                Swim(.06f);
                Check(interaction.CanBoard(),"grip "+tag);
                Check(motor.BeginClimb(hull),"enter "+tag);
                motor.DropFromRail();
                Check(!motor.Climbing,"cancel "+tag);
                Swim(-.06f);
                Check(motor.BeginClimb(hull),"resume "+tag);
                motor.HoldClimb(true);Write(motor,"climbTime",Time.time-7);Call(motor,"AdvanceClimb");
                for(int k=0;k<8;k++)Move(Vector2.zero);
                Check(motor.OnDeck&&Mathf.Abs(hull.InverseTransformPoint(motor.transform.position).x)<w-.45f,"landing "+tag+" "+sign);
            }
            foreach(var sp in boat.PlayerSpawns)
            {
                motor.Board(sp);
                for(int k=0;k<12;k++)Move(Vector2.zero);
                Check(motor.OnDeck&&Vector3.Distance(sp.position,motor.transform.position)<.33f,"spawn "+tag+" "+sp.name);
            }
            Stand(0,-1.34f);
            for(int k=0;k<(boat.HasAftDeck?Mathf.CeilToInt((boat.BowLength+1.65f)*10.8f):68);k++)Move(Vector2.up);
            var fore=hull.InverseTransformPoint(motor.transform.position);
            Check(fore.z>boat.BowLength-1.84f&&fore.y<.195f,"walk "+tag+" "+fore);
            if(boat.HasAftDeck)
            {
                Check(Mathf.Abs(boat.transform.lossyScale.y-1.3f)<.001f,"unchanged height scale");
                Check(w>2.95f && boat.BowLength+boat.SternLength>18,"extended hull dimensions");
                foreach(int side in new[]{-1,1})
                {
                    float lane=n==13?1.814f:w-1.077f;
                    Stand(side*lane,0);
                    for(int k=0;k<Mathf.RoundToInt((boat.SternLength-1.32f)*9.72f);k++)Move(Vector2.down);
                    var aft=hull.InverseTransformPoint(motor.transform.position);
                    Check(motor.OnDeck && aft.z < 2.45f-boat.SternLength && aft.y < .195f,"walk to stern "+tag+side+" "+aft);
                    Stand(0,2.01f-boat.SternLength);
                    for(int k=0;k<16;k++)Move(Vector2.right*side);
                    var across=hull.InverseTransformPoint(motor.transform.position);
                    Check(motor.OnDeck && across.x*side>1.19f && across.y<.195f,"walk across stern "+tag+side+" "+across);
                }
            }
            Stand(w-.85f,-1.565f); Aim(Station.Rope);
            Stand(.48f,-1.88f); Aim(Station.Gear);
            Check(!profile.CargoAction("bellMove",1),"anchor required for bell "+tag);
            Stand(-.435f,-1.871f); Aim(Station.Storage);
            Stand(-.194f,-1.85f); Aim(Station.Vacuum);
            if(n==18 || n==13)
            {
                var eye=profile.Outlet+hull.forward*1.49f+hull.up*.334f;
                var view=motor.View.rotation;
                motor.View.rotation=Quaternion.LookRotation(-hull.forward,hull.up);
                Call(profile.GetComponent<FishingHUD>(),"UpdateSigns");
                Picture(tag+"Dock",hull.InverseTransformPoint(eye),new(-.72f,.837f,-2.54f),62);
                motor.View.rotation=view;
            }
            Stand(w-1.157f,1.52f); Aim(Station.Market);
            Stand(1.529f-w,-1.51f); Aim(Station.DeckLight);
            Check(profile.CargoAction("deckLight",1),"lamp "+tag);
            Aim(Station.Floodlight);
            Check(profile.CargoAction("floodlight",1),"flood "+tag);
            Stand(.931f-w,1.62f); Aim(Station.Anchor);
            Check(Vector3.Distance(boat.Windlass.position,boat.Bow(false))<.08f,"anchor position "+tag);
            peers[77]=peer;
            Write(peer,"WinchUntil",Time.unscaledTime+9);
            for(int cycle=0;cycle<2;cycle++)
            {
                Write(peer,"FinishedStroke",false);
                for(int j=0;j<213;j++)Call(session,"UpdateWinch");
                Check(boat.AnchorDown==(cycle==0?1:0),"windlass stroke "+cycle+" "+tag);
                if(cycle==0 && (n==3 || n>=14))
                {
                    Stand(.48f,-1.88f); Aim(Station.Gear);
                    var returnTo=body.position;
                    body.position=hull.position=new Vector3(0,returnTo.y,Shelf(4));
                    Physics.SyncTransforms();
                    Stand(.48f,-1.88f);
                    Check(profile.CargoAction("bellMove",1),"lower Nautilus "+tag);
                    boat.Bell.Tick(boat,false);
                    Check(boat.Bell.Depth>DivingBell.Dock && boat.Bell.Out,"bell deployed "+tag);
                    boat.Bell.Tick(boat,true);
                    Check(boat.Bell.Blocked && boat.Bell.Direction==0,"bell obstruction "+tag);
                    Stand(.931f-w,1.62f); Aim(Station.Anchor);
                    Write(peer,"FinishedStroke",false);
                    Call(session,"UpdateWinch");
                    Check(boat.AnchorDown==1 && boat.WinchDirection==0,"anchor interlock "+tag);
                    boat.Bell.Tick(boat,false);
                    Write(boat.Bell,"nextCommand",0f);
                    Stand(.48f,-1.88f); Aim(Station.Gear);
                    Check(profile.CargoAction("bellMove",-1),"retrieve Nautilus "+tag);
                    for(int k=0;k<8;k++)boat.Bell.Tick(boat,false);
                    Check(!boat.Bell.Out,"bell docked "+tag);
                    body.position=hull.position=returnTo; Physics.SyncTransforms();
                    Stand(.931f-w,1.62f); Aim(Station.Anchor);
                }
            }
            peers.Remove(77);
            float mean=0,low=100,high=-100;
            int count=0;
            for(int j=0;j<(n==12||boat.HasAftDeck?129:23);j++){
                yield return null;Move(Vector2.zero);
                foreach(int side in new[]{1,-1})
                {
                    var sill=hull.TransformPoint(new Vector3(side*w,.06f,0));
                    if (WaterHeightSampler.TrySample(sill,out var wave)){
                        float air=sill.y-wave.height;
                        mean+=air;count++;low=Mathf.Min(low,air);high=Mathf.Max(high,air);
                    }
                }
            }
            Debug.Log($"AIR {n} min {low:F3} mean {mean/count:F3} max {high:F3}");
            Check(count>0&&mean/count>0&&mean/count<.91f,"low waterline "+tag);
            var finish=new MaterialPropertyBlock();
            boat.RiggingSource.GetPropertyBlock(finish);
            Check(finish.GetVector("_Dynamo").z==1&&finish.GetFloat("_Power")==1,"loaded generator "+tag);
            {
                if(boat.HasAftDeck)
                {
                    // Diver eye height, looking aft across the working deck.
                    Picture(tag+"Aboard",new(0,1.39f,4.41f),new(0,n==15?2.97f:1.72f,-3.1f),n==15?71:61);
                }
                if(n>=14)
                {
                    Check(finish.GetFloat("_Astral")==((n>=17)?1:0),"finish "+tag);
                    Check((finish.GetVector("_Reactor").w>0)==(n>=17),"core "+tag);
                    float span=boat.BowLength+boat.SternLength;
                    // Account for swept wings and overhanging ornaments in the close views.
                    // The Line view uses one lens, distance and aim point across all six hulls.
                    var eye=new Vector3(-span*1.249f,span*(n==16?.776f:.397f),span*.536f);
                    float height=n==15?4.41f:n>=17?2.18f:1.56f;
                    float lead=n switch {14=>.035f,15=>.061f,16=>.073f,_=>.019f};
                    Picture(tag,eye,new(0,height,lead*span),n>=17?33:n==14?30:32);
                    Picture(tag+"Deck",new(-span*.24f,span*1.202f,span*.034f),
                        new(0,.75f,span*(n>=17?-.057f:n==15?.011f:lead-.023f)),n>=17?40:n==15?37:34);
                    Picture(tag+"Line",new(-45.6f,7.8f,1.02f),new(0,2.76f,-.4f),31);
                    env.SetHour(OceanRenderer.Active,18.26f);
                    for(int j=0;j<8;j++){yield return null;Move(Vector2.zero);}
                    Picture(tag+"Dusk",new(-1.192f*span,.318f*span,-.624f*span),
                        new(0,height,span*(n>=17?-.115f:n==16?-.028f:-.065f)),n>=17?34:32);
                    env.SetHour(OceanRenderer.Active,15.65f);
                }
                else if(boat.HasAftDeck)
                {
                    Picture("IceblinkLine",new(-45.6f,7.8f,1.02f),new(0,2.76f,-.4f),31);
                    Picture(tag,new(-22.51f,9.52f,11.26f),new(0,1.11f,.19f),29);
                    Picture("IceblinkDeck",new(-10.9f,15.63f,3.6f),new(0,.35f,.01f),42);
                    Picture("IceblinkStern",new(4.25f,5.17f,-15.89f),new(0,1.692f,-5.86f),41);
                    Picture("IceblinkSteps",new(-24.35f,2.35f,-.398f),new(0,1.573f,-.398f),33);
                    env.SetHour(OceanRenderer.Active,18.93f);
                    for(int j=0;j<9;j++){yield return null;Move(Vector2.zero);}
                    Picture("IceblinkDusk",new(-20.76f,5.93f,-12.46f),new(0,1.201f,-.63f),31);
                    env.SetHour(OceanRenderer.Active,15.65f);
                }
                else Picture(tag,new(-17.7f,5.73f,8.8f),new(0,1.56f,.09f),n<7?23:n<11?26:28);
                if(n==6){
                    Picture("Rescue",new(.12f,1.431f,-.937f),new(w-.16f,.69f,-1.71f),49);
                    Picture("Dynamo",new(.39f,1.286f,-.934f),new(.423f-w,.81f,-1.49f),53);
                    Picture("Walkway",new(-5.35f,7.331f,1.388f),new(0,.26f,.28f),48);
                    Picture("Anchor",new(.465f-w+1.16f,1.585f,1.086f),new(.16f-w,.81f,1.73f),52);
                }
            }
            Stand(1.529f-w,-1.51f); Aim(Station.DeckLight);
            Check(profile.CargoAction("deckLight",0)&&!boat.Storage.deckLit&&boat.Storage.floodLit,"lamp off "+tag);
            Aim(Station.Floodlight);
            Check(profile.CargoAction("floodlight",0)&&!boat.Storage.floodLit,"flood off "+tag);
            yield return null;
            boat.RiggingSource.GetPropertyBlock(finish);
            Check(finish.GetVector("_Dynamo").z==0&&finish.GetFloat("_Power")==0,"generator at rest "+tag);
            if(n==6){
                for(int k=0;k<14;k++)yield return null;
                Picture("Idle",new(.39f,1.286f,-.934f),new(.423f-w,.81f,-1.49f),53);
            }
            if(n==12||boat.HasAftDeck)
            {
                OceanRenderer.Active.SetGale(true);
                for(int k=0;k<25;k++)yield return null;
                Check(OceanRenderer.Gale,"gale active");
                foreach(int sign in new[]{-1,1})
                {
                    motor.RestoreMotion(hull.TransformPoint(new Vector3(sign*(w+.61f),-1.19f,0)),Vector3.zero,0,1,1,null);
                    motor.SetNetworkState(true,false,0);
                    Check(motor.BeginClimb(hull),"begin gale climb "+sign);
                    for(int k=0;k<90&&motor.Climbing;k++){
                        motor.HoldClimb(true);
                        Call(motor,"AdvanceClimb");
                        yield return null;
                    }
                    for(int k=0;k<12;k++){Move(Vector2.zero);yield return null;}
                    Check(!motor.Climbing&&motor.OnDeck,"land in gale "+tag+" "+sign);
                }
                OceanRenderer.Active.SetGale(false);
            }
        }
        Check(!boat.TryUpgradeHull(total+1),"end of shop");
        var save="FleetProbe."+System.Guid.NewGuid().ToString("N");
        Write(boat,"holdKey",save+".cargo");boat.SaveHold();
        boat.ReceiveHold(new BoatPrefab.Hold());
        Check(boat.HullTier==1 && !boat.HasWorkDeck,"restore");
        boat.LoadHold(save);
        Check(boat.HullTier==total&&boat.HasBell,"reload final ship with Nautilus");
        boat.ReceiveHold(new BoatPrefab.Hold());
        PlayerPrefs.DeleteKey(save+".cargo");PlayerPrefs.Save();
        var catalog=ColossusCatalog.Load();
        Check(catalog && catalog.entries.Length>=3,"migration catalog");
        profile.Load(save);
        var surveyEye=motor.View;
        var originalEye=surveyEye.position;
        var originalView=surveyEye.rotation;
        var surveySchool=FindAnyObjectByType<FishSchool>();
        foreach(var spec in catalog.entries)
        {
            Check(!spec.Eligible(0),"surface excluded "+spec.id);
            bool started=false;
            for(int attempt=0;attempt<16 && !started;attempt++)
            {
                float testDepth=spec.id=="Reef"?6.4f:spec.id=="Veil"?131:168;
                surveyEye.SetPositionAndRotation(new Vector3(48+attempt*17,-testDepth,Shelf(spec.id=="Reef"?1:6)),Quaternion.Euler(0,attempt*55,0));
                started=(bool)Call(session,"StartMigration",spec,surveyEye,Time.time);
            }
            Check(started,"valid underwater course "+spec.id);
            if(started)
            {
                var active=(Migration)Read(session,"migration");
                var packet=JsonUtility.FromJson<CoopState>(JsonUtility.ToJson(new CoopState{migration=active}));
                Check((packet.migration.Point(spec,.41f)-active.Point(spec,.41f)).sqrMagnitude<.001f,"late join course "+spec.id);
                var delta=active.Point(spec,0)-surveyEye.position;
                Check(delta.magnitude>14 && (delta.magnitude>=55 || Vector3.Dot(surveyEye.forward,delta.normalized)<=.48f),"concealed arrival "+spec.id);
                if(spec.companions>0)
                    Check(surveySchool.CaptureFish().Count(pose=>Vector3.Distance(pose.point,active.Point(spec,0))<5 &&
                        pose.speciesNumber>0 && PelagicCatalog.All[pose.speciesNumber-1].Rarity==FishRarity.Rare)>=3,"three rare passengers");
                Write(session,"migration",default(Migration));
            }
            surveyEye.SetPositionAndRotation(new Vector3(48,-7,0),Quaternion.identity);
            profile.GetComponent<PlayerVitals>().ApplyNetworkState(100,7);
            var seenAt=surveyEye.position+Vector3.forward*4;
            long beforeSight=profile.Balance;
            for(int i=0;i<7;i++)Call(session,"Observe",1,peer,spec,surveyEye.position-Vector3.forward*4);
            Check(!profile.HasSeen(spec.id),"no credit facing away "+spec.id);
            for(int i=0;i<9;i++)Call(session,"Observe",1,peer,spec,seenAt);
            Check(profile.HasSeen(spec.id) && profile.Balance==beforeSight+spec.reward && !profile.Sight(spec),"once per profile "+spec.id);
            surveyEye.SetPositionAndRotation(originalEye,originalView);
            var visual=new ColossusVisual(spec);
            var origin=new Vector3(160,spec.id=="Reef"?-8:spec.id=="Veil"?-29:-167,Shelf(spec.id=="Reef"?1:6));
            var course=new Migration{id=spec.id,start=0,center=origin,bearing=0,curl=1};
            Vector3 camOffset=spec.id switch { "Reef"=>new(10,4.6f,9),"Veil"=>new(13,-3,10),_=>new(20,6,6) };
            Vector3 target=origin+(spec.id=="Veil"?Vector3.down*3:spec.id=="Trench"?Vector3.back*2:Vector3.forward);
            Check(spec.Portrait && spec.Eligible(spec.minDepth),"portrait and range "+spec.id);
            Check(visual.root.GetComponent<AudioSource>().clip && visual.root.GetComponent<Collider>().isTrigger,"audio and trigger "+spec.id);
            for(int frame=0;frame<64;frame++)visual.Sample(course,spec.duration*.5f,origin+camOffset,true);
            var skins=visual.root.GetComponentsInChildren<SkinnedMeshRenderer>();
            Check(skins.Length==2 && skins.Count(x=>x.enabled)==1,"LOD "+spec.id);
            var close=skins.Single(x=>x.enabled);
            Debug.Log("MIGRATION "+spec.id+" "+close.name+" "+close.bounds+" "+close.bones.Length+" "+close.sharedMaterials.Length+" "+close.bones.Last().position);
            Check(close.bones.Length>=10 && close.sharedMesh.vertexCount>5000 && close.sharedMaterial.shader.isSupported,"skinned "+spec.id);
            var captured=new Mesh();
            close.BakeMesh(captured);
            var pose=captured.vertices;
            yield return null;
            Picture("Encounter"+spec.id,hull.InverseTransformPoint(origin+camOffset),hull.InverseTransformPoint(target),spec.id=="Trench"?62:spec.id=="Veil"?68:47);
            visual.Sample(course,spec.duration*.5f+2,origin+camOffset,true);
            close.BakeMesh(captured);
            Check(captured.vertices.Where((v,k)=>(v-pose[k]).sqrMagnitude>.000001f).Count()>50,"skin motion "+spec.id);
            Destroy(captured);
            visual.Sample(course,spec.duration*.5f,origin+Vector3.right*45,true);
            Check(!close.enabled && skins.Count(x=>x.enabled)==1,"distance switch "+spec.id);
            visual.Sample(course,spec.duration+1,origin,true);
            Check(!visual.root.gameObject.activeSelf,"despawn "+spec.id);
            visual.Dispose();
            yield return null;
        }
        profile.Load(save);
        Check(profile.Giants.Count==catalog.entries.Length,"giants reload");
        var book=profile.GetComponent<FishingHUD>();
        book.Show(false);
        Write(book,"showingGiants",true);
        Call(book,"RefreshJournal");
        var rows=(System.Array)Read(book,"listings");
        var firstTitle=(Label)Read(rows.GetValue(0),"name");
        Check(book.Open && firstTitle.text==catalog.entries[0].title,"journal giant entry");
        book.Close();
        profile.Load(null);
        PlayerPrefs.DeleteKey(DiveDisplay.SlotKey(DiveDisplay.SaveSlot)+".profile."+save);
        TestCrews(session,profile,surveySchool);
        Debug.Log("FLEET DONE "+checks+" checks, "+fails+" failed.");
        EditorApplication.Exit(fails==0?0:1);
    }
}
#endif

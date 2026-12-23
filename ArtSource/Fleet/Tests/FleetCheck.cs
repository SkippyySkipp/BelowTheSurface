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

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Isolate()
    {
        if(!SessionState.GetBool("fleetCheck",false)) return;
        // Keep scripted trades, death drops and reconnects away from real saves.
        DiveDisplay.SaveSlot=-Mathf.Max(1,System.Guid.NewGuid().GetHashCode()&0x3fffffff);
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
    System.Action inspectRide;
    void LateUpdate() => inspectRide?.Invoke();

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
        var inactive=(Transform)Read(session,"inactiveRoot");
        var spareBoat=Instantiate((BoatPrefab)Read(session,"reserve"),inactive,true);
        var wire = new Loopback();
        Write(session,"socket",wire);
        var roster=(IDictionary)Read(session,"peers");
        if(roster.Count==0) Call(session,"RegisterLocalHost","host");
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
            if(id==4)
            {
                Call(session,"UpdateCrews");
                Call(session,"PublishWorld");
                var packet=SteamWorld.Encode(wire.last);
                var state=SteamWorld.Decode(packet,packet.Length);
                Check(state.twoBoats && state.divers.Length==4 && state.divers.Count(d=>d.crew==1)==1,
                    "four-player round trip across both vessels");
            }
        }
        var second=(BoatPrefab)Read(Read(session,"secondary"),"boat");
        float launchX=spareBoat.transform.position.x;
        Check(Mathf.Abs(second.transform.position.x-launchX-20f)<.01f,"nearby second crew");
        Check(second && second!=main && second.gameObject.activeInHierarchy && second.Divers==6,"second vessel");
        Check(Seafloor.ShelfIndex(OceanRenderer.Active.FloorSeed,second.transform.position.x,second.transform.position.z)==0,"second launch shelf");
        Check((float)session.GetType().GetProperty("HuntRate",F).GetValue(session)==2,"scaled hunts");
        for(int id=2;id<=6;id++)
        {
            var diver=Read(roster[id],"Diver");
            var p=(FishingProfile)diver.GetType().GetProperty("Profile",F).GetValue(diver);
            var target=id<=3?main:second;
            Check(p.Boat==target && (Transform)Read(p,"sellingStation")==target.transform.Find("FishMarket"),"crew stores "+id);
            Check(Vector3.Distance(p.transform.position,target.PlayerSpawns[(id-1)%3].position)<1,"spawn "+id);
            Check(p.Cargo!=host.Cargo && p.Cargo!=target.Storage,"personal cargo "+id);
        }
        var partner=Read(roster[5],"Diver");
        var diverProfile=(FishingProfile)partner.GetType().GetProperty("Profile",F).GetValue(partner);
        var diverPack=diverProfile.GetComponent<PlayerInventory>();
        diverProfile.SetExpedition(new ExpeditionProgress{knife=2,spear=3});
        Call(diverProfile,"Save");
        diverPack.ReconcileWeapons(2,3);
        void Swap(int weapon,int to)
        {
            int at=diverPack.Slots.ToList().FindIndex(s=>!s.IsEmpty && s.Item.Weapon==weapon);
            if(at!=to) Call(session,"HandleInput",5,new CoopInput{type="swap",slot=at,specimen=to,revision=(int)Read(roster[5],"Revision")},"fleet-qa-5");
        }
        Swap(2,0);
        Swap(1,2);
        Call(session,"HandleInput",5,new CoopInput{type="select",slot=0},"fleet-qa-5");
        Call(session,"SimulateTools");
        Check(diverPack.EquippedWeapon==2 && (byte)Read(partner,"tool")==2,"guest equips spear via input");
        Check(host.GetComponent<PlayerInventory>().Slots.All(s=>s.IsEmpty || s.Item.Weapon==0),"guest purchase stays private");
        Join(7,7);
        Check(roster.Count==6 && wire.last.type=="rejected","reject seventh");
        Call(session,"RemovePeer",5);
        Join(8,4);
        Check(roster.Count==5 && wire.last.type=="rejected","reject duplicate");
        Join(8,5);
        Check(roster.Count==6 && (int)Read(roster[8],"Seat")==4,"reclaim empty seat");
        var returning=Read(roster[8],"Diver");
        var restored=(PlayerInventory)returning.GetType().GetProperty("Inventory",F).GetValue(returning);
        Check(restored.EquippedWeapon==2 && restored.SelectedIndex==0 && restored.Slots[2].Item?.Weapon==1 &&
            restored.Slots.Count(s=>!s.IsEmpty && s.Item.Weapon!=0)==2,"guest hotbar persists once on reconnect");
        Call(session,"SimulateTools");
        Call(session,"UpdateCrews");
        Check(((IDictionary)Read(Read(session,"primary"),"members")).Count==3 &&
            ((IDictionary)Read(Read(session,"secondary"),"members")).Count==3,"two crews");
        var observers=school.OnlineObservers;
        school.OnlineObservers=new Transform[]{main.transform,second.transform};
        Call(school,"Update");
        var slots=(IList)Read(school,"school");
        var stillFish=slots[0];
        var fishBody=(Transform)Read(stillFish,"body");
        var oldRotation=fishBody.rotation;
        fishBody.rotation=Quaternion.Euler(0,70,0);
        typeof(FishSchool).GetMethod("SwimTo",BindingFlags.NonPublic|BindingFlags.Static)
            .Invoke(null,new object[]{stillFish,fishBody.position,Vector3.zero,0f});
        Check(Vector3.Dot(fishBody.forward,Quaternion.Euler(0,70,0)*Vector3.forward)>.999f,"stationary fish retains heading");
        fishBody.rotation=oldRotation;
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
        int sharedCost=second.DrivePrice;
        var participant=Read(roster[4],"Diver");
        var buyer=(FishingProfile)participant.GetType().GetProperty("Profile",F).GetValue(participant);
        long gold=buyer.Balance;
        var driveOrder=new CoopInput {type="propeller",slot=0,quotePlayers=6,boatRevision=second.Storage.revision,
            revision=(int)Read(roster[4],"Revision"),cargoRevision=buyer.Cargo.revision};
        Call(session,"HandleInput",4,driveOrder,"fleet-qa-4");
        Call(session,"HandleInput",4,driveOrder,"fleet-qa-4");
        Check(second.Installed==1 && main.Installed==0 && buyer.Balance==gold-sharedCost,"one shared propeller per crew");
        main.AnchorDown=.1f;
        second.AnchorDown=.87f;
        Call(session,"LateUpdate");
        Call(session,"PublishWorld");
        var snapshot=wire.last;
        var encoded=SteamWorld.Encode(snapshot);
        var decoded=SteamWorld.Decode(encoded,encoded.Length);
        Check(decoded.divers.Any(p=>p.id==8 && p.heldItem==ItemDefinition.SpearId && p.armament==2),"guest spear pose in Steam packet");
        Check(snapshot.twoBoats && snapshot.divers.Count(d=>d.crew==1)==3 && snapshot.second.anchorDown==.87f &&
            snapshot.anchorDown==.1f,"two independent anchor poses");
        Check(!wire.raw.Contains("\"cargo\"") && !wire.raw.Contains("\"slots\"") && !wire.raw.Contains("\"balance\"") &&
            !wire.raw.Contains("\"fishLedger\""),"public packet excludes all private fields");
        Debug.Log("FLEET SIX "+wire.raw.Length+" JSON "+SteamWorld.Encode(snapshot).Length+" Steam");
        var probe=SteamWorld.Decode(encoded,encoded.Length);
        probe.guardians=new[]{new GuardianPose{index=6,phase=2,position=Vector3.back*12,forward=Vector3.right}};
        probe.divers[2].alarm=255;
        probe.additionalBoats=2;
        probe.third=new VesselState{boatPoint=Vector3.forward*230,boatRotation=Quaternion.identity,anchorDown=.29f};
        probe.fourth=new VesselState{boatPoint=Vector3.right*126,boatRotation=Quaternion.identity,anchorDown=.51f};
        probe.divers[2].crew=2;
        probe.divers[3].crew=3;
        var fourBytes=SteamWorld.Encode(probe);
        var four=SteamWorld.Decode(fourBytes,fourBytes.Length);
        Check(four.guardians.Length==1 && four.guardians[0].position==Vector3.back*12 &&
            four.guardians[0].index==6 && four.guardians[0].phase==2 && four.divers[2].alarm==255,"Steam legend state");
        Check(four.LastBoat==3 && four.divers[2].crew==2 && four.divers[3].crew==3 &&
            four.third.anchorDown==.29f && four.fourth.anchorDown==.51f && four.third.boatPoint.z==230 &&
            four.fourth.boatPoint.x==126,"four independent Steam vessels");
        Debug.Log("FLEET FOUR "+fourBytes.Length+" bytes");
        Call(session,"HandleInput",4,new CoopInput{type="pump",slot=3,quotePlayers=5},"fleet-qa-4");
        Check(wire.last.type=="purchase_feedback" && wire.last.feedback.StartsWith("Crew"),"stale quote rejected");
        foreach(int id in new[]{2,3,4,6,8}) Call(session,"RemovePeer",id);
        Check(main.Divers==1 && main.HullCost(2)==baseHull,"restore solo prices");
        Call(session,"Receive",wire.fourth);
        Call(session,"Receive",snapshot);
        Check(host.Boat==second && ((IDictionary)Read(session,"avatars")).Count==5,"second crew guest");
        var pose=snapshot.divers.Single(d=>d.id==4);
        Check(Vector3.Distance(host.transform.position,pose.point)<1 && second.Divers==6,"guest reconciliation");

        // Real boat templates and assignments without opening Steam or contacting any accounts.
        var mode=inactive.gameObject.AddComponent<SteamDiveLobby>();
        mode.Mode=SteamDiveLobby.Voyage.Competitive;
        Write(session,"steam",mode);
        Write(session,"extraTemplate",spareBoat);
        Write(session,"current",Read(session,"primary"));
        host.AssignVessel(main);
        version=(int)session.GetType().GetProperty("Version",F).GetValue(session);
        for(int id=2;id<=4;id++)Join(id,100+id);
        Call(session,"UpdateCrews");
        var ships=new[]{main,second,(BoatPrefab)Read(Read(session,"third"),"boat"),(BoatPrefab)Read(Read(session,"fourth"),"boat")};
        var lanes=new[]{0f,20f,-20f,40f};
        for(int i=1;i<ships.Length;i++)
        {
            var pos=ships[i].transform.position;
            Check(Mathf.Abs(pos.x-launchX-lanes[i])<.01f && Seafloor.ShelfIndex(OceanRenderer.Active.FloorSeed,pos.x,pos.z)==0,
                "nearby race lane on starter shelf "+i);
        }
        Check(ships.Distinct().Count()==4 && ships.All(b=>b.gameObject.activeInHierarchy && b.Divers==1),"competition four single-owner hulls");
        for(int id=2;id<=4;id++)
        {
            var unit=Read(roster[id],"Diver");
            var account=(FishingProfile)unit.GetType().GetProperty("Profile",F).GetValue(unit);
            Check(account.Boat==ships[id-1] && account.Boat.Storage!=main.Storage && account.Boat.AnchorDown==1,"isolated guest boat "+id);
        }
        var score=(string)Call(session,"Standings",new RaceRules(),true);
        Check(score.Contains("QA102") && score.Contains("QA104"),"host competition standings");
        var hud=Resources.Load<VisualTreeAsset>("DiverPack").CloneTree().Q("dive-hud");
        var table=new RaceStandings(hud);
        var board=hud.Q("standings");
        var goals=new[]{"EARNINGS","WEALTH","WEALTH","BEST CATCH","DEPTH"};
        for(int win=0;win<goals.Length;win++)
        {
            bool teams=win%2==1;
            var rules=new RaceRules{win=win,teams=teams};
            var tableText=(string)Call(session,"Standings",rules,false);
            table.Show(tableText,true,true);
            var names=board.Query<Label>(className:"score-value").ToList();
            Check(!board.ClassListContains("hidden") && board.Q<Label>("race-goal").text==goals[win] &&
                names.Count==16 && names.Any(label=>label.text=="QA102") && names.Any(label=>label.text=="QA104") &&
                board.Q("race-teams").ClassListContains("hidden")!=teams,"standings goal and rows "+win);
        }
        table.Show(score,true,false);
        Check(board.ClassListContains("hidden") && !hud.Q("race-hint").ClassListContains("hidden"),"standings release Tab");
        table.Show(score,false,true);
        Check(board.ClassListContains("hidden") && hud.Q("race-hint").ClassListContains("hidden"),"standings hidden for menus");
        Write(session,"steam",null);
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
        var options=LanternWatchMenu.Create(p.gameObject.scene,"LanternWatch",0,false,out var root);
        LanternWatchMenu.BindGraphics(root.Q("graphics"));
        var lens=root.Q<SliderInt>("field-of-view");
        int original=lens.value;
        var diverView=p.GetComponent<BoatTestPlayer>();
        var rig=p.GetComponent<FirstPersonBodyVisuals>();
        var camera=diverView.View.GetComponent<Camera>();
        diverView.ServerControlled=false;
        lens.value=120;
        Call(rig,"LateUpdate");
        Check(camera.fieldOfView==120 && (float)Read(rig,"handFraming")>1,"wide camera and grip");
        Check(lens.lowValue==60 && lens.highValue==120 && LanternWatchMenu.FieldOfView==120 && lens.label.Contains("120"),"wide field of view");
        lens.value=60;
        Call(rig,"LateUpdate");
        Check(camera.fieldOfView==60 && (float)Read(rig,"handFraming")<1,"narrow camera and grip");
        Check(PlayerPrefs.GetInt("BTS.FieldOfView")==60 && LanternWatchMenu.DefaultFov==85,"narrow and default FOV");
        lens.value=original;
        Call(rig,"LateUpdate");
        diverView.ServerControlled=true;
        Destroy(options.gameObject);
        FirstDive.BindSettings(root.Q("graphics"),p);
        Check(root.Query<Button>().ToList().Any(b=>b.text=="Restart Tutorial"),"tutorial settings");
    }

    void CheckRope(BoatPrefab boat, int tier)
    {
        var bell=boat.Bell;
        var rig=new RescueLine(transform);
        var path=(System.Collections.Generic.List<Vector3>)Read(rig,"path");
        void Verify(Vector3 end,string test)
        {
            Check(path.Count>=2 && path.Count<=192 && Vector3.Distance(path.Last(),end)<.02f,"return to reel "+test);
            for(int i=1;i<path.Count;i++)
            {
                int intervals=1+(int)((path[i]-path[i-1]).magnitude*22);
                for(int j=0;j<=intervals;j++)
                {
                    var world=Vector3.Lerp(path[i-1],path[i],j/(float)intervals);
                    var p=bell.Local(boat,world-Vector3.up*.8f);
                    if(p.sqrMagnitude<4.5f*4.5f || (p.z>=3.9f && p.z<=7.32f && Mathf.Abs(p.x)<1.27f && Mathf.Abs(p.y)<1.43f))
                    {
                        Check(false,"rope pierced "+test+" at "+p+" segment "+i+"/"+path.Count);
                        return;
                    }
                }
            }
        }
        foreach(bool chamber in new[]{false,true})
        {
            Vector3 end=chamber ? bell.Socket(boat,true) : RescueLine.Lead(boat);
            foreach(Vector3 pos in new Vector3[]{new(0,0,8.15f), new(-9,.02f,5.4f),new(0,0,-11),new(-5,-8,-8),new(0,-130,0)})
            {
                rig.Tether(boat,bell.Point(boat,pos),Quaternion.identity,true,true,chamber);
                Verify(end,$"tier {tier} socket {chamber} from {pos}");
                var span=path[0];
                rig.Retract();
                Check(path.Count>1 && (path[0]-span).sqrMagnitude>0,"reel takes up slack");
                Verify(end,"retract "+pos);
            }
        }
        rig.Dispose();
    }

    IEnumerator CheckGuidance(PlayerInventory inventory)
    {
        var ui=inventory.HUD;
        Check(ui,"runtime inventory HUD");
        if(!ui) yield break;
        var doc=((LanternWatchMenu)Read(ui,"menu")).GetComponent<UIDocument>();
        var bar=doc.rootVisualElement.Q("quick");
        var guide=bar.Q("hotbar-guides");
        var field=guide.Q<Label>("field-controls");
        var items=guide.Q<Label>("item-controls");
        bool menuOpen=inventory.MenuOpen;
        inventory.MenuOpen=false;
        var settings=doc.panelSettings;
        var oldTarget=settings.targetTexture;
        var previous=RenderTexture.active;
        var start=inventory.Slots.ToArray();
        int selected=inventory.SelectedIndex;
        inventory.ReconcileWeapons(1,1);
        inventory.SwapSlots(inventory.Slots.ToList().FindIndex(s=>s.Item?.Weapon==1),0);
        inventory.SwapSlots(inventory.Slots.ToList().FindIndex(s=>s.Item?.Weapon==2),2);
        if (inventory.SelectedIndex!=0) inventory.ToggleSlot(0);
        var rows=Enumerable.Range(1,4).Select(i=>$"Diver {i} \u00b7 $465 \u00b7 +$80 \u00b7 2 fish \u00b7 Rare \u00b7 $75 best \u00b7 80m \u00b7 0 lost \u00b7 Hull 2");
        var raceText="Earnings    /    Unlimited\nCoral   160        Tide   160\n"+string.Join("\n",rows.Select((line,i)=>(i%2==0?"Coral   ":"Tide   ")+line));
        ui.ShowStandings(raceText,true,true);
        bool trackHunt=false;
        inspectRide=()=>{
            if(trackHunt)ui.ShowHunt("Scylla & Charybdis  ·  Oath rings 2/4","Gold relic  ·  8 m left / down",121);
            ui.Guidance("[Shift] Weights     [N] Night Vision","[LMB] Slash     [H] Heal ×2");
            ui.Instruments.Depth(true,174,230,0,false);
            ui.Instruments.Locate(true);
            ui.Instruments.Position("Crystal Abyss","Starlit Arcade","Next drop 73m ahead  ·  275m deep",false);
        };
        foreach(var size in new[]{(1280,720),(1366,768),(1920,1080),(2560,1440),(3840,2160),(3440,1440),(2560,720),(1083,757)})
        {
            var rt=new RenderTexture(size.Item1,size.Item2,24);
            rt.Create();
            settings.targetTexture=rt;
            for(int i=0;i<5;i++) yield return null;
            float scale=size.Item2/doc.rootVisualElement.panel.visualTree.layout.height;
            var hud=doc.rootVisualElement.Q("dive-hud");
            var wallet=hud.Q("wallet").worldBound;
            var nav=ui.Instruments.NavigationBounds(new Vector2(size.Item1,size.Item2));
            Check(nav.height>0 && nav.height<=54*scale, "two-line navigation with depth "+size);
            Check(nav.width>0 && Mathf.Abs(nav.center.x-size.Item1*.5f)<2 &&
                !nav.Overlaps(new Rect(wallet.position*scale,wallet.size*scale)), "centered navigation clear of wallet "+size);
            foreach (float tutorialScale in new[]{1f,1.4f})
            {
                float unit=Mathf.Min(size.Item1/1380f,size.Item2/870f)*tutorialScale;
                var viewport=new Vector2(size.Item1/unit,size.Item2/unit);
                var readout=ui.Instruments.NavigationBounds(viewport);
                var card=new Rect(new FirstDive().CardOrigin(viewport.x,readout),new Vector2(356,225));
                Check(!card.Overlaps(readout),"First Dive clear of navigation "+size+" at "+tutorialScale);
            }
            Rect dial=hud.Q("bathymeter").worldBound;
            Check(dial.width>0 && !dial.Overlaps(hud.Q("wallet").worldBound) &&
                !dial.Overlaps(hud.Q("position").worldBound),"depth clear of wallet and biome "+size);
            Rect support=hud.Q("life-support").worldBound;
            Check(support.width>0 && support.xMin>bar.worldBound.xMax &&
                support.xMax<=hud.worldBound.xMax && support.yMax<=hud.worldBound.yMax,
                "vitals clear the quick slots "+size);
            var scores=hud.Q("standings").worldBound;
            Debug.Log("STANDINGS "+size+" "+scores);
            Check(ui.ViewingStandings && scores.width>0 && scores.width<=hud.worldBound.width*.55f &&
                Mathf.Abs(scores.center.x-hud.worldBound.center.x)<2 && scores.yMax<field.worldBound.yMin &&
                !scores.Overlaps(wallet) && !scores.Overlaps(support) && !scores.Overlaps(hud.Q("navigation").worldBound),"compact centered standings "+size);
            Rect first=items.worldBound, second=field.worldBound;
            float pixels=(bar.worldBound.yMin-first.yMax)*scale;
            float x=Mathf.Abs(bar.worldBound.center.x-first.center.x)*scale;
            Debug.Log($"HOTBAR {size} {scale} bar={bar.worldBound} gap={pixels} offset={x} rows={first} {second}");
            Check(first.height>1 && second.height>1 && second.yMax<=first.yMin+.1f && first.yMax<bar.worldBound.yMin,"prompts clear slots "+size);
            Check(x<3 && Mathf.Abs(second.center.x-bar.worldBound.center.x)*scale<3,"centered controls "+size);
            Check(pixels>=8*scale && pixels<=13.5f*scale && (size.Item2!=1080 || pixels>=12 && pixels<=20),"scaled hotbar gap "+size);
            if(size.Item1==1920)
            {
                RenderTexture.active=rt;
                var tex=new Texture2D(850,280,TextureFormat.RGBA32,false);
                tex.ReadPixels(new Rect(535,0,850,280),0,0);tex.Apply();
                File.WriteAllBytes("Logs/Hotbar.png",tex.EncodeToPNG());Destroy(tex);
                RenderTexture.active=previous;
            }
            ui.ShowStandings(raceText,false,false);
            trackHunt=true;
            for(int i=0;i<4;i++)yield return null;
            var hunt=hud.Q("hunt").worldBound;
            Check(hunt.width>0 && hunt.yMin>=hud.Q("navigation").worldBound.yMax &&
                Mathf.Abs(hunt.center.x-hud.worldBound.center.x)<2 && !hunt.Overlaps(wallet),"hunt tracker clears navigation "+size);
            if(size.Item1==1920)
            {
                RenderTexture.active=rt;
                var tray=new Texture2D(760,320,TextureFormat.RGBA32,false);
                tray.ReadPixels(new Rect(580,760,760,320),0,0);tray.Apply();
                File.WriteAllBytes("Logs/HuntTracker.png",tray.EncodeToPNG());Destroy(tray);
                RenderTexture.active=previous;
            }
            trackHunt=false;
            ui.ShowHunt(null,null,0);
            ui.ShowStandings(raceText,true,true);
            settings.targetTexture=oldTarget;
            Destroy(rt);
        }
        var inset=InventoryHUD.Insets(new Rect(45,25,1840,1030),new(1920,1080),new(1280,720));
        Check(Mathf.Abs(inset.x-30)<.02f && Mathf.Abs(inset.z-16.667f)<.02f && inset.y>23,"asymmetric safe area");
        ui.ShowStandings(raceText,false,false);
        inspectRide=null;
        inventory.SetOpen(true);
        for(int i=0;i<4;i++) yield return null;
        Check(bar.worldBound.height>0 && bar.parent.ClassListContains("strip") && guide.resolvedStyle.display==DisplayStyle.None,
            "open pack exposes draggable quick bar");
        // Send input through the actual slot callbacks, including pointer capture
        // and converting from panel coordinates back into the hotbar.
        var cell=doc.rootVisualElement.Q("grid")[2];
        var dest=bar.Query<VisualElement>(className:"slot").ToList()[0];
        using(var ev=PointerDownEvent.GetPooled(new Event{type=EventType.MouseDown,button=0,mousePosition=cell.worldBound.center}))
            cell.SendEvent(ev);
        using(var ev=PointerMoveEvent.GetPooled(new Event{type=EventType.MouseDrag,button=0,mousePosition=dest.worldBound.center}))
            cell.SendEvent(ev);
        using(var ev=PointerUpEvent.GetPooled(new Event{type=EventType.MouseUp,button=0,mousePosition=dest.worldBound.center}))
            cell.SendEvent(ev);
        Check(inventory.Slots[0].Item.Weapon==2 && inventory.Slots[2].Item.Weapon==1,"pointer moves spear to first hotbar slot");
        inventory.SetOpen(false);
        inventory.MenuOpen=menuOpen;
        inventory.ApplyNetworkSlots(start,selected);
        inventory.ReconcileWeapons(0,0);
        for(int i=0;i<3;i++) yield return null;
    }

    void LegendReview()
    {
        var shader=Resources.Load<Shader>("Legends");
        Check(shader && shader.isSupported && !ShaderUtil.ShaderHasError(shader),"legend skin compiles");
        if(!shader)return;
        var skin=new Material(shader);
        skin.SetFloat("_Preview",1);
        var rig=new GameObject("Legend turntable",typeof(MeshFilter),typeof(MeshRenderer));
        rig.layer=31;
        rig.transform.position=Vector3.up*1800;
        rig.GetComponent<MeshRenderer>().sharedMaterial=skin;
        var cam=new GameObject("Legend portrait").AddComponent<Camera>();
        cam.enabled=false;
        cam.orthographic=true;
        cam.cullingMask=1<<31;
        cam.clearFlags=CameraClearFlags.SolidColor;
        cam.backgroundColor=new Color(.034f,.083f,.12f);
        const int w=424,h=308;
        var rt=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        var sheet=new Texture2D(w*2,h*5,TextureFormat.RGB24,false);
        using var study=new LegendArt();
        bool record=System.Environment.GetEnvironmentVariable("BTS_LEGEND_REEL")=="1";
        const int frames=144;
        var movement=new Texture2D(w*3,h*8,TextureFormat.RGB24,false);
        var reel=record?new Texture2D[frames]:null;
        if(record)Directory.CreateDirectory("Logs/LegendReel");
        var jaws=new Texture2D(w*3,h*8,TextureFormat.RGB24,false);
        var gardens=new Texture2D(w*2,h*4,TextureFormat.RGB24,false);
        var motion=new Texture2D(w*3,h*8,TextureFormat.RGB24,false);
        var prev=RenderTexture.active;
        cam.targetTexture=rt;
        for(int id=0;id<LegendSculpt.Forms;id++)
        {
            bool habitat=id>=LegendSculpt.Cliff;
            var mesh=habitat?LegendSculpt.Habitat(id):LegendSculpt.Make(id);
            if(id<7)
            {
                var hinges=new System.Collections.Generic.List<Vector4>();
                mesh.GetUVs(1,hinges);
                var sweep=GuardianPatrol.Shapes[id];
                Check(mesh.bounds.Contains(new Vector3(sweep.span,0,0)) &&
                    mesh.bounds.Contains(new Vector3(-sweep.span,0,0)),"animated culling bounds "+mesh.name);
                Check(hinges.Count==mesh.vertexCount && hinges.Any(v=>v.w>0) && hinges.Any(v=>v.w<0),"moving jaw pairs "+mesh.name);
            }
            rig.GetComponent<MeshFilter>().sharedMesh=mesh;
            Check(mesh.vertexCount>100 && mesh.vertexCount<128000 && mesh.uv2.Length==mesh.vertexCount && mesh.normals.All(n=>n.sqrMagnitude>.97f) &&
                mesh.vertices.All(v=>float.IsFinite(v.sqrMagnitude)),"legend geometry "+mesh.name);
            Debug.Log("LEGEND "+mesh.name+" "+mesh.triangles.Length/3+" tris");
            skin.SetFloat("_Species",id);
            skin.SetFloat("_Lunge",0);
            skin.SetVector("_Swim",Vector4.zero);
            for(int frame=0;frame<(id<8?4:1);frame++)
            {
                float beat=frame*.74f;
                skin.SetFloat("_Beat",beat);
                skin.SetFloat("_Phase",0);
                skin.SetFloat("_Gape",frame==0?.68f:frame==1?0:frame==2?.48f:1);
                rig.transform.rotation=Quaternion.Euler(0,id==7?beat*81:0,0);
                float yaw=id switch {0=>48,1=>17,2=>18,3=>-17,4=>21,5=>38,6=>9,7=>19,8=>21,_=>17};
                float pitch=id switch {3=>35,7=>57,8=>20,0=>12,5=>16,_=>6};
                cam.transform.rotation=Quaternion.Euler(pitch,yaw+180,0);
                var transformToCamera=Quaternion.Inverse(cam.transform.rotation)*rig.transform.rotation;
                var box=new Bounds(transformToCamera*mesh.vertices[0],Vector3.zero);
                foreach(var v in mesh.vertices)box.Encapsulate(transformToCamera*v);
                cam.orthographicSize=Mathf.Max(box.extents.y,box.extents.x*h/w)*1.17f;
                cam.transform.position=rig.transform.position+cam.transform.rotation*(box.center-Vector3.forward*50);
                cam.Render();
                RenderTexture.active=rt;
                if(habitat)
                {
                    int n=id-LegendSculpt.Cliff;
                    gardens.ReadPixels(new Rect(0,0,w,h),w*(n%2),h*(3-n/2),false);
                }
                else if(frame==0)
                {
                    sheet.ReadPixels(new Rect(0,0,w,h),w*(id%2),h*(4-id/2),false);
                    var portrait=new Texture2D(w,h,TextureFormat.RGB24,false);
                    portrait.ReadPixels(new Rect(0,0,w,h),0,0);
                    portrait.Apply();
                    File.WriteAllBytes("Logs/Guardian"+id+".png",portrait.EncodeToPNG());
                    Destroy(portrait);
                }
                else
                {
                    motion.ReadPixels(new Rect(0,0,w,h),w*(frame-1),h*(7-id),false);
                    var center=id switch {1=>new Vector3(0,-.3f,1),2=>new Vector3(1.27f,3,-.4f),
                        4=>new Vector3(0,4.68f,0),6=>new Vector3(0,1.66f,.9f),_=>new Vector3(0,-.45f,0)};
                    skin.SetFloat("_Beat",.7f);
                    rig.transform.rotation=Quaternion.identity;
                    cam.transform.rotation=Quaternion.Euler(id==7?68:2,180+(id==0?52:id==2?12:24),0);
                    cam.orthographicSize=id switch {1=>2.37f,2=>2.4f,4=>3.2f,5=>4.3f,6=>3.4f,7=>5,_=>3};
                    cam.transform.position=rig.transform.position+center-cam.transform.forward*50;
                    cam.Render();
                    RenderTexture.active=rt;
                    jaws.ReadPixels(new Rect(0,0,w,h),w*(frame-1),h*(7-id),false);
                }
            }
            if(id<8)
            {
                skin.SetFloat("_Gape",-1);
                var center=id switch {0=>new Vector3(0,0,-5.8f),1=>new Vector3(0,0,0),2=>new Vector3(0,.4f,-2f),
                    3=>new Vector3(-3,0,-8.5f),4=>new Vector3(0,0,-1.8f),5=>new Vector3(0,.8f,-10.6f),
                    6=>new Vector3(0,.5f,-3),_=>Vector3.zero};
                cam.transform.rotation=Quaternion.Euler(id==7?65:id==3?26:7,
                    180+(id==0?57:id==3?-16:id==5?48:17),0);
                cam.orthographicSize=id switch {0=>9.65f,1=>10.7f,2=>8.9f,3=>14.2f,4=>10.8f,5=>14.25f,6=>13.8f,_=>5.6f};
                cam.transform.position=rig.transform.position+center-cam.transform.forward*50;
                for(int j=0;j<frames;j++)
                {
                    int phase=j<68?0:j<87?1:j<113?2:3;
                    float beat=j/24f;
                    var pose=study.Pose(id,beat,phase);
                    if(j==112)Check(pose.x>.99f && pose.y<0,"windup "+mesh.name);
                    if(j==117)Check(pose.x<.01f && pose.y>0,"recovery "+mesh.name);
                    if(id!=7)
                    {
                        float nod=32*Mathf.Sin(beat*1.32f);
                        float turn=21*Mathf.Sin(beat*1.1f);
                        var g=new GuardianPose{index=(byte)id,phase=(byte)phase,
                            forward=Quaternion.Euler(-nod,turn,0)*Vector3.forward};
                        rig.transform.rotation=study.Track(g,beat,out var swim);
                        skin.SetVector("_Swim",swim);
                    }
                    else rig.transform.rotation=Quaternion.Euler(0,beat*46,0);
                    int sample=j==31?0:j==63?1:j==91?2:-1;
                    if(!record && sample<0)continue;
                    skin.SetFloat("_Phase",phase);
                    skin.SetFloat("_Strike",pose.x);
                    skin.SetFloat("_Lunge",pose.y);
                    skin.SetFloat("_Beat",beat);
                    cam.Render();
                    RenderTexture.active=rt;
                    if(sample>=0)movement.ReadPixels(new Rect(0,0,w,h),w*sample,h*(7-id),false);
                    if(!record)continue;
                    reel[j]??=new Texture2D(w*2,h*2,TextureFormat.RGB24,false);
                    reel[j].ReadPixels(new Rect(0,0,w,h),w*(id%2),h*(1-id%4/2),false);
                    if(id%4==3)
                    {
                        reel[j].Apply();
                        File.WriteAllBytes($"Logs/LegendReel/{j+frames*(id/4):000}.jpg",reel[j].EncodeToJPG(96));
                    }
                }
            }
            rig.GetComponent<MeshFilter>().sharedMesh=null;
            Destroy(mesh);
        }
        if(record)foreach(var sample in reel)Destroy(sample);
        RenderTexture.active=prev;
        movement.Apply();
        File.WriteAllBytes("Logs/PatrolStudy.png",movement.EncodeToPNG());
        Destroy(movement);
        sheet.Apply();motion.Apply();
        jaws.Apply();gardens.Apply();
        File.WriteAllBytes("Logs/LegendJaws.png",jaws.EncodeToPNG());
        File.WriteAllBytes("Logs/LegendHabitats.png",gardens.EncodeToPNG());
        Destroy(jaws);Destroy(gardens);
        File.WriteAllBytes("Logs/LegendSheet.png",sheet.EncodeToPNG());
        File.WriteAllBytes("Logs/LegendMotion.png",motion.EncodeToPNG());
        cam.targetTexture=null;
        Destroy(cam.gameObject);Destroy(rt);Destroy(motion);Destroy(sheet);Destroy(skin);Destroy(rig);
    }

    void TestGuardianSwim(LegendGrounds site)
    {
        var pilot=new GuardianPatrol(site);
        var pose=pilot.Spawn();
        float dt=1/30f;
        var shape=GuardianPatrol.Shapes[pose.index];
        float turn=0,step=0,travel=0,margin=1000,up=-1,down=1;
        for(int tick=0;tick<900;tick++)
        {
            var old=pose;
            Vector3? target=tick switch
            {
                >=360 and <457=>pose.position+Vector3.up*10,
                >=457 and <579=>pose.position-Vector3.up*10,
                >=579 and <735=>site.prizes[1],
                _=>null
            };
            pose.phase=target.HasValue?(byte)1:(byte)0;
            pilot.Step(ref pose,target,dt);
            step=Mathf.Max(step,Vector3.Distance(pose.position,old.position));
            if(tick<360)travel+=Vector3.Distance(pose.position,old.position);
            turn=Mathf.Max(turn,Vector3.Angle(old.forward,pose.forward));
            up=Mathf.Max(up,pose.forward.y);
            down=Mathf.Min(down,pose.forward.y);
            if(tick%5!=0)continue;
            for(int k=0;k<=16;k++)
            {
                var p=pose.position+LegendGrounds.Radial(k*2.4f)*(shape.span*k/16);
                margin=Mathf.Min(margin,p.y-shape.below-Seafloor.Height(p));
            }
        }
        Debug.Log($"GUARD {site.hunt.name} patrol {travel:F1}m floor {margin:F2}m step {step:F3} turn {turn:F2}");
        Check(up>.87f && down<-.87f && turn<3.1f && travel>9 && step<.29f &&
            margin>=-.01f && Mathf.Abs(pose.forward.magnitude-1)<.001f,"patrol and vertical tracking "+site.hunt.name);
    }

    void TestLegends(CoopSession session,FishingProfile profile,BoatTestPlayer motor)
    {
        Check((bool)Call(session,"InitGrounds"),"legend route created on playable sea");
        var sites=(LegendGrounds[])Read(session,"grounds");
        var sea=OceanRenderer.Active;
        var diver=Read(session,"local");
        var vitals=motor.GetComponent<PlayerVitals>();
        var health=motor.GetComponent<PlayerHealth>();
        var before=motor.transform.position;
        var oldAir=vitals.Oxygen;
        var oldDepth=vitals.DepthMeters;
        var oldSwim=motor.IsSwimming;
        string save="legends."+System.Guid.NewGuid().ToString("N");
        profile.Load(save);
        Check(sites.Length==7 && profile.RelicHunt==null,"first upgrade stays free of legend gates");
        long ledger=0;
        for(int i=0;i<sites.Length;i++)
        {
            var site=sites[i];
            var h=site.hunt;
            profile.EquipSuit(profile.Catalog.suits[h.tier-2].id);
            Check(profile.NeedsRelics && profile.RelicHunt==h && !profile.Recover(sites[(i+1)%7].hunt,0) &&
                !profile.Recover(h,-1) && !profile.Recover(h,5),"relic tier / bounds "+h.name);
            Check(site.prizes.All(p=>p.y>Seafloor.Height(p)+1 && sea.Settings.waterLevel-p.y<profile.Suit.safeDepth) &&
                site.shelters.All(p=>p.y>Seafloor.Height(p)+2.4f && (bool)Call(session,"InKelp",i,p,Vector3.zero)),
                "reachable relics and refuges "+h.name);
            Check(site.prizes.All(p=>site.shelters.Min(s=>(s-p).magnitude)<12),"escape route "+h.name);
            TestGuardianSwim(site);
            var repeat=new LegendGrounds(sea,h);
            Check(site.center==repeat.center && site.prizes.SequenceEqual(repeat.prizes) &&
                site.reefs.SequenceEqual(repeat.reefs),"repeatable "+h.name);
            foreach(var reef in site.reefs)
            {
                var crown=reef.crown;
                bool found=sea.ReefAt(crown,0,out var rock);
                Check(reef.drift?!found:found && rock.crown==crown && DeepWater.Surface(crown)==crown.y &&
                    DeepWater.Slide(crown+Vector3.up,Vector3.down*2).y>=-.87f &&
                    reef.Push(crown-Vector3.up,.5f).y>=crown.y+.5f,"solid rock or floating kelp "+h.name);
            }
            for(int j=0;j<h.required;j++)
            {
                long bit=h.Bit(j);
                Check((bit&ledger)==0,"unique slot "+h.name+" "+j);
                ledger|=bit;
                if(i==0 && j==0)
                {
                    var w=((System.Array)Read(session,"watches")).GetValue(0);
                    void Swim(Vector3 p)
                    {
                        motor.transform.position+=p-motor.View.position;
                        motor.SetNetworkState(true,false,.3f);
                        vitals.ApplyNetworkState(oldAir,11);
                        Physics.SyncTransforms();
                    }
                    var prize=site.prizes[j];
                    Swim(prize);
                    Write(w,"pose",new GuardianPose{position=prize-Vector3.forward*2,forward=Vector3.forward});
                    Call(session,"Sense",diver,0,false,4f);
                    Check((byte)Read(diver,"alarm")==255 && profile.Relics==0,"spotted diver cannot retrieve");
                    Call(session,"AdvanceGuardian",0,1f,.03f);
                    Check(((GuardianPose)Read(w,"pose")).phase==2,"committed attack tell");
                    float hp=health.CurrentHealth;
                    Swim(site.shelters[0]);
                    Call(session,"Sense",diver,0,true,.2f);
                    Call(session,"AdvanceGuardian",0,2.5f,.03f);
                    Check((byte)Read(diver,"alarm")==254 && health.CurrentHealth==hp,"cover cancels committed attack");
                    Call(session,"Sense",diver,0,true,1.6f);
                    Check((byte)Read(diver,"alarm")==253 && (float)Read(diver,"suspicion")==0,"lose pursuit after hiding");
                    Swim(prize);
                    Write(w,"pose",new GuardianPose{position=prize+Vector3.right*10,forward=Vector3.right});
                    Call(session,"Sense",diver,0,false,.18f);
                    Check(profile.Relics==0,"no drive-by grab");
                    Call(session,"Sense",diver,0,false,.35f);
                    Check(profile.Relics==bit,"server recovers a relic");
                    Call(session,"Sense",diver,-1,false,.1f);
                }
                else Check(profile.Recover(h,j),"recover "+h.name+" "+j);
                Check(!profile.Recover(h,j) && h.Count(profile.Relics)==j+1,"no double claim "+h.name);
            }
            Check(!profile.NeedsRelics && !profile.Recover(h,4),"quota enforced "+h.name);
        }
        profile.Load(save);
        Check(profile.Relics==ledger && !profile.NeedsRelics && profile.Suit.tier==11,"35-bit ledger persists per save");
        PlayerPrefs.DeleteKey((string)Read(profile,"saveKey"));
        profile.Load(null);
        Check(profile.Relics==0,"new diver has independent hunt ledger");
        profile.EquipSuit(profile.Catalog.suits[profile.Catalog.suits.Length-1].id);
        Check(!profile.NeedsRelics && profile.Recover(sites[0].hunt,1) && profile.NextSuit==null,"veteran can revisit without equipment loss");
        profile.Load(null);
        var grove=LegendGrounds.Grove(sea,new Vector2Int(-8,112));
        Check((bool)Call(session,"InKelp",-1,grove,grove),"kelp refuge beyond final shelf");
        Check(((Vector3)Call(session,"Undertow",sites[2].vortex+Vector3.right)).x<0 &&
            ((Vector3)Call(session,"Undertow",sites[2].vortex+Vector3.right*9))==Vector3.zero,"Charybdis has local undertow");
        motor.transform.position=before;
        motor.SetNetworkState(oldSwim,true,0);
        vitals.ApplyNetworkState(oldAir,oldDepth);
        Physics.SyncTransforms();
        int seed=sea.FloorSeed;
        for(int n=0;n<80;n++)
        {
            sea.FloorSeed=unchecked(85942+n*97872093);
            foreach(var h in LegendHunt.All)
            {
                var site=new LegendGrounds(sea,h);
                if(n is 0 or 17 or 47)TestGuardianSwim(site);
                Check(site.reefs.Length>0 && site.reefs.All(r=>r.down>0 &&
                    site.prizes.Concat(site.shelters).All(p=>new Vector2(p.x-r.crown.x,p.z-r.crown.z).magnitude>=r.radius+4.49f)),
                    "seed "+n+" clear habitat "+h.name);
                float safe=profile.Catalog.suits[h.tier-2].safeDepth;
                Check(site.prizes.All(p=>sea.Settings.waterLevel-p.y<safe && p.y>Seafloor.Height(p)+1 &&
                    (site.center-p).magnitude<25 && site.shelters.Any(s=>(s-p).magnitude<11 && LegendGrounds.OpenWater(p,s)) &&
                    site.shelters.All(s=>(s-p).magnitude>2.46f)),"seed "+n+" navigable "+h.name);
            }
        }
        sea.FloorSeed=seed;
        LegendReview();
    }

    IEnumerator Start()
    {
        if(!DiveDisplay.Active)new GameObject("QA").AddComponent<DiveDisplay>();
        for(int i=0;i<9;i++)yield return null;
        Time.captureDeltaTime=1f/30;
        var profile=FindAnyObjectByType<FishingProfile>();
        var motor=profile.GetComponent<BoatTestPlayer>();
        var interaction=profile.GetComponent<DiveInteraction>();
        Check((string)Read(interaction,"boardHint")=="[E] Board boat" && (string)Read(interaction,"stepHint")=="[E] Climb aboard",
            "boarding prompts use interact");
        var promptLabel=(UnityEngine.UI.Text)Read(interaction,"prompt");
        Check(promptLabel.font==Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") &&
              promptLabel.fontStyle==FontStyle.Bold && promptLabel.resizeTextForBestFit,"bold HUD interaction font");
        var boat=profile.Boat;
        var hull=boat.transform;
        var body=boat.GetComponent<Rigidbody>();
        var session=FindAnyObjectByType<CoopSession>();
        var env=FindAnyObjectByType<UnderwaterEnvironment>();
        env.SetHour(OceanRenderer.Active,15.65f);
        motor.ServerControlled=true;
        profile.Load(null);
        Check(boat.AnchorDown==1 && !boat.TransitGuard && !boat.Underway,"moored at launch");
        TestLegends(session,profile,motor);
        Check(FirstPersonBodyVisuals.Exposure(955,.5f)*955<.5f && FirstPersonBodyVisuals.Exposure(955,40)==1,"near and far lamp");
        Check(CoopSession.BrokePursuit(CoopSession.Hunter.Eel,Vector3.right*3.3f,Vector3.right) &&
            !CoopSession.BrokePursuit(CoopSession.Hunter.Eel,Vector3.left*4,Vector3.right),"swim away from eel");
        Check(CoopSession.AnglerImpact(1)>.90f && CoopSession.AnglerImpact(3)>.78f && CoopSession.AnglerImpact(3.5f)==0,"angler blast edge");
        for(int tier=2;tier<=8;tier++)
        {
            Call(profile,"ChartPassage",tier);
            Check(profile.TryPassage(out var goal,out int meters) && meters>FishingProfile.DropLead &&
                Seafloor.ShelfIndex(OceanRenderer.Active.FloorSeed,goal.x,goal.z)==profile.Destination,"buoys over new shelf "+tier);
            Check(profile.Destination==(tier==2?1:tier==3?3:tier+1) && profile.DistanceToShelf>0 && profile.QuarterMetres==0,"course "+tier);
        }
        profile.Load(null);
        if (SessionState.GetBool("crewsOnly",false))
        {
            SessionState.EraseBool("crewsOnly");
            TestCrews(session,profile,FindAnyObjectByType<FishSchool>());
            Debug.Log("CREWS DONE "+checks+" checks, "+fails+" failed.");
            EditorApplication.Exit(fails==0?0:1);
            yield break;
        }
        yield return CheckGuidance(profile.GetComponent<PlayerInventory>());
        TestGuide(profile);
        int worldSeed=OceanRenderer.Active.FloorSeed;
        float Shelf(int n,float x=0) => Seafloor.ShelfCenter(worldSeed,n,x);
        Check(Seafloor.ShelfIndex(worldSeed,hull.position.x,hull.position.z)==0,"launch shelf");
        var surfaceBiomes=new System.Collections.Generic.HashSet<string>();
        for(int stage=0;stage<16;stage++)
        {
            var at=new Vector3(0,0,Shelf(stage));
            Seafloor.Location(at+Vector3.up*2,out string title,out string area);
            Seafloor.Location(at+Vector3.down*550,out string below,out string submergedArea);
            Check(!string.IsNullOrEmpty(title) && title==below && area==submergedArea,
                "same location on deck and at depth "+stage);
            surfaceBiomes.Add(title);
            float bed=Seafloor.Height(at);
            Check(Seafloor.ShelfIndex(worldSeed,0,at.z)==stage && bed==Seafloor.Height(at+Vector3.down*1500),"open floor "+stage);
            float fall=bed-Seafloor.Height(new Vector3(0,0,Shelf(stage+1)));
            Check(fall>5 && (stage<3 ? fall<30 : fall>32),"step "+stage+" drop "+fall);
        }
        Check(surfaceBiomes.Count>=8,"sailing at the surface reveals all eight biomes");
        string worldKey="TestShelf."+System.Guid.NewGuid().ToString("N");
        int firstSeed=Seafloor.WorldSeed(worldKey);
        Check(firstSeed==Seafloor.WorldSeed(worldKey) && firstSeed!=Seafloor.WorldSeed(worldKey+"2"),"save seed");
        PlayerPrefs.DeleteKey(worldKey+".shelfSeed");PlayerPrefs.DeleteKey(worldKey+"2.shelfSeed");
        var cam=Camera.main;
        // Render the daylight and dusk review PNGs in display space.
        var rt=new RenderTexture(1360,800,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        PassageBuoys passagePreview=null;
        void Picture(string file,Vector3 position,Vector3 aim,float fov)
        {
            var r=cam.transform.rotation;var p=cam.transform.position;float angle=cam.fieldOfView;
            var renderers=profile.GetComponentsInChildren<Renderer>().Where(x=>x.enabled).ToArray();
            Canvas.ForceUpdateCanvases();
            var signs=hull.GetComponentsInChildren<Canvas>().Where(x=>x.enabled && x.name!="Depth telemetry").ToArray();
            if(!file.EndsWith("Dock"))foreach(var sign in signs)sign.enabled=false;
            if(!file.StartsWith("Lamp"))foreach(var part in renderers)part.enabled=false;
            cam.targetTexture=rt;cam.fieldOfView=fov;
            cam.transform.position=hull.TransformPoint(position);
            cam.transform.LookAt(hull.TransformPoint(aim),file.StartsWith("Vista")?Vector3.up:hull.up);
            if(file.StartsWith("Passage")) passagePreview.Chart(cam,boat,OceanRenderer.Active,profile.Destination);
            if(file.StartsWith("Vista") || file.StartsWith("Nautilus"))
            {
                Call(OceanRenderer.Active,"LateUpdate");
                Call(env,"LateUpdate");
            }
            if(file.StartsWith("Descent"))
            {
                Call(OceanRenderer.Active,"LateUpdate");
                Call(env,"LateUpdate");
                for(int stream=0;stream<(file=="DescentVillage"?6:1);stream++)Call(OceanRenderer.Active.GetComponent<Seafloor>(),"LateUpdate");
            }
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
        var previewSite=new LegendGrounds(OceanRenderer.Active,LegendHunt.All[0]);
        var lookout=previewSite.center+new Vector3(1,.37f,-12);
        using(var art=new LegendArt())
        {
            art.Territory(previewSite,lookout,2.2f);
            art.Guardian(new GuardianPose {position=previewSite.center,forward=new Vector3(.79f,0,-.61f).normalized},
                previewSite,lookout,2.2f);
            art.Kelp(previewSite.center+new Vector3(-6,0,-5),lookout,2.2f);
            art.Relic(previewSite.center+new Vector3(3,0,-6),lookout,2.2f,0);
            Picture("EncounterHunt",hull.InverseTransformPoint(lookout),hull.InverseTransformPoint(previewSite.center),63);
            var ventSite=new LegendGrounds(OceanRenderer.Active,LegendHunt.All[(int)Legend.Leviathan]);
            if(ventSite.reefs.Length>0)
            {
                var peak=ventSite.reefs[0].crown;
                var dir=ventSite.center-peak;
                dir.y=0;
                var lens=peak+dir.normalized*10+Vector3.up*3.9f;
                art.Territory(ventSite,lens,4);
                Picture("EncounterSmoker",hull.InverseTransformPoint(lens),hull.InverseTransformPoint(peak+Vector3.up*1.82f),60);
            }
        }
        var waterScene=OceanRenderer.Active;
        var oldSeed=waterScene.FloorSeed;
        waterScene.FloorSeed=44927;
        var villageAt=new Vector3(0,0,Seafloor.ShelfCenter(44927,6,0)); villageAt.y=Seafloor.Height(villageAt);
        var ruin=new AbyssFigure(null,OceanSign.Village,72,villageAt);
        ruin.root.position=villageAt;ruin.Draw(1,1,1);
        Picture("DescentVillage",hull.InverseTransformPoint(villageAt+new Vector3(-1,2.32f,-15)),hull.InverseTransformPoint(villageAt+new Vector3(3,1,-7)),66);
        ruin.Dispose();
        for(int fright=0;fright<50;fright++)
        {
            var apparition=new AbyssFigure(null,OceanSign.Brood,fright);
            var shape=apparition.root.GetComponentInChildren<MeshFilter>().sharedMesh;
            Check(shape.vertexCount>200 && (shape.bounds.size-Vector3.one*5).sqrMagnitude<130 && (shape.bounds.size-Vector3.one*5).sqrMagnitude>2,"apparition "+fright);
            apparition.Dispose();
        }
        var records=ColossusCatalog.Load().Journal;
        Check(records.Length==103 && records.Select(x=>x.id).Distinct().Count()==103,"103 distinct giant discoveries");
        Check(profile.Catalog.suits.Length>=38,"suit progression");
        var resume=new ExpeditionArchive.Snapshot{world=System.Guid.NewGuid().ToString("N"),owner="offline-qa",app=480,
            profile="{\"balance\":482,\"guideWorld\":\"qa\",\"journal\":[]}",slot=DiveDisplay.SaveSlot-1,
            inventory="{\"selected\":0,\"slots\":[{\"item\":\"sea1999\",\"count\":1}]}",seed=7291,mode=2};
        string stamp=Hash128.Compute(JsonUtility.ToJson(resume)).ToString();
        Check(!ExpeditionArchive.RestoreEmpty(resume,"someone-else",480,resume.slot,stamp) &&
            !ExpeditionArchive.RestoreEmpty(resume,resume.owner,480,resume.slot,"wrong") &&
            !ExpeditionArchive.RestoreEmpty(resume,resume.owner,5215,resume.slot,stamp),"reject wrong identity, checksum or game");
        Check(ExpeditionArchive.RestoreEmpty(resume,resume.owner,480,resume.slot,stamp) &&
            PlayerPrefs.GetInt(DiveDisplay.SlotKey(resume.slot)+".shelfSeed")==7291 &&
            !ExpeditionArchive.RestoreEmpty(resume,resume.owner,480,resume.slot,stamp),"recover once and refuse occupied slot");
        Check(PelagicCatalog.All.Count==2000 && PelagicCatalog.All.Select(i=>i.ItemId).Distinct().Count()==2000 &&
            PelagicCatalog.Icon(1999) && FishSchool.RequiredNet(2000)>0 && FishSchool.RequiredNet(1000)==0,"complete pelagic roster");
        for(int rank=1;rank<profile.Catalog.suits.Length;rank++)
        {
            var equipment=profile.Catalog.suits[rank];
            Check(profile.Catalog.ValidUpgrade(rank) && (rank<8 || equipment.finish && equipment.model),
                "suit is reachable with bindings "+equipment.id);
        }
        Check(!SteamDiveLobby.LostOwner(101,101) && SteamDiveLobby.LostOwner(101,102) &&
            SteamDiveLobby.LostOwner(101,0),"ordinary Steam lobby updates keep guests connected");
        var noticeTime=System.DateTimeOffset.UtcNow;
        var details=new System.Collections.Generic.Dictionary<string,System.Collections.Generic.List<string>>{
            {"Session test 192.0.2.1",new(){noticeTime.AddMinutes(12).ToString("O")}}
        };
        string notice=ExpeditionArchive.SuspensionText(details,noticeTime);
        Check(notice.Contains("12 min") && !notice.Contains("192.0.2.1") &&
            ExpeditionArchive.SuspensionText(null,noticeTime).Contains("Contact"),"private expiring account notice");
        var sampleWarning=new PlayFab.ClientModels.UserDataRecord{Value="Test",LastUpdated=noticeTime.UtcDateTime};
        string receipt=ExpeditionArchive.WarningReceipt(sampleWarning);
        sampleWarning.LastUpdated=noticeTime.UtcDateTime.AddSeconds(30);
        Check(!string.IsNullOrEmpty(receipt) && ExpeditionArchive.WarningReceipt(sampleWarning)!=receipt &&
            ExpeditionArchive.WarningReceipt(null)==null,"new warning requires another receipt");
        void CheckGearArt(GameObject obj,Sprite icon,string expectedName)
        {
            var mesh=obj ? obj.GetComponentInChildren<MeshFilter>(true) : null;
            var surface=obj ? obj.GetComponentInChildren<MeshRenderer>(true) : null;
            Check(obj && obj.name==expectedName && icon && icon.texture.name==expectedName &&
                mesh && mesh.sharedMesh && mesh.sharedMesh.vertexCount>1000 && surface &&
                surface.sharedMaterial && surface.sharedMaterial.mainTexture, "equipped art "+expectedName);
        }
        foreach(var kind in new[]{Gear.Net,Gear.Fins})
            for(int rank=6;rank<=15;rank++)
            {
                var gear=EquipmentCatalog.Get(kind).At(rank);
                CheckGearArt(gear.model,gear.icon,kind.ToString()+rank);
            }
        var tackle=TackleCatalog.Current;
        Check(tackle.intakes.Length==23 && tackle.lights.Length==23 && tackle.finishes.Length==23,
            "intake finish, light and nozzle counts");
        for(int index=7;index<tackle.intakes.Length;index++)
            CheckGearArt(tackle.intakes[index].model,tackle.intakes[index].icon,"Intake"+(index+1));
        var campaign=Resources.Load<StoryCampaign>("StoryCampaign");
        Check(campaign && campaign.Next(null,out var firstGoal) &&
            campaign.Next(firstGoal.id,out var secondGoal) && campaign.Next(secondGoal.id,out var thirdGoal) &&
            !thirdGoal.finale && !campaign.Next(thirdGoal.id,out _) && !campaign.Next("unknown-goal",out _),"campaign keeps finale reserved");
        var longReel=new BoatPrefab.Hold{lengthLevel=boat.MaxLevel(1)};
        Check(boat.ExtraLength(longReel)>3400 && boat.ExtraLength(new BoatPrefab.Hold{lengthLevel=2})==100,"deep reels and legacy upgrades");
        var timed=RaceRules.Read(JsonUtility.ToJson(new RaceRules{minutes=15,win=3,cash=500,teams=true}));
        Check(timed.minutes==15 && timed.cash==500 && timed.Required==4 && timed.TeamScore(28,36)==36 &&
            timed.Score(9,2,75,137)==75 && RaceRules.Read("{\"cash\":-100}").cash==0,"competition rules and validation");
        var testPack=profile.GetComponent<PlayerInventory>();
        float baseSpeed=profile.VacuumSpeed;
        profile.StoryRewards=true;
        foreach(int ordinary in new[]{5,10,15,20,25,30})
            Check(testPack.WithStoryBonus(ordinary)==Mathf.CeilToInt(ordinary*1.1f),"reinforced backpack "+ordinary);
        Check(Mathf.Approximately(profile.VacuumSpeed,baseSpeed*1.1f),"individual vacuum motor");
        profile.StoryRewards=false;
        var localCheckpoint=new ExpeditionArchive.Snapshot{world=System.Guid.NewGuid().ToString("N"),owner="offline-qa",profile=JsonUtility.ToJson(profile.Expedition),slot=2};
        string testBlob=ExpeditionArchive.Pack(JsonUtility.ToJson(localCheckpoint));
        Check(JsonUtility.ToJson(localCheckpoint)==JsonUtility.ToJson(ExpeditionArchive.Unpack(testBlob)),"local backup round trip");
        Debug.Log("FLEET ARCHIVE "+testBlob.Length+" base64 bytes for test profile");
        int tallCount=0,shortCount=0;
        for(int x=-5;x<=5;x++)
        for(int z=30;z<=45;z++)
        {
            if(!DeepWater.Tower(waterScene,x,z,out var spire)) continue;
            float depth=waterScene.Settings.waterLevel-spire.Top;
            if(depth>18.01f) { shortCount++; continue; }
            var tip=new Vector3(spire.root.x,spire.Top-2,spire.root.z);
            Check(depth>=9.99f && DeepWater.Surface(tip)==spire.Top &&
                DeepWater.Limit(waterScene,tip,tip+Vector3.forward*8,1,600)<=depth-5 &&
                DeepWater.Slide(tip+Vector3.right*4.2f,Vector3.left*.25f).x>-.1f &&
                DeepWater.ClearStone(tip,.8f).y>spire.Top,"sunlit rock clearance");
            if(tallCount++==0)
                Picture("DescentSun",hull.InverseTransformPoint(tip+new Vector3(9,-4,-13)),hull.InverseTransformPoint(tip+Vector3.down*2),60);
        }
        Check(tallCount>0 && shortCount>tallCount,"mixed shallow crowns and deep cliffs");
        int rockCount=0;
        for(int j=28;j<44 && rockCount<3;j++)
        {
            if(!DeepWater.Tower(waterScene,0,j,out var stone) || stone.layers<6) continue;
            var mid=stone.root+Vector3.up*(stone.layers/2*14+4);
            float cap=DeepWater.Limit(waterScene,mid,mid+Vector3.forward*8,1,600);
            Check(cap<=waterScene.Settings.waterLevel-stone.Top-5 && cap>3.9f,"rock blocks lift at crown");
            Check(DeepWater.Tower(waterScene,0,j,out var repeat) && repeat.root==stone.root && repeat.style==stone.style,"same stone on both peers");
            Check(DeepWater.Slide(mid+Vector3.right*4.2f,Vector3.left*.25f).x>-.1f,"slide along basalt");
            Check(DeepWater.Surface(mid)==stone.Top && (DeepWater.FreeWater(mid,.86f)-mid).magnitude>4.7f,
                "anchor lands and pickups clear the new rock core");
            Picture("Descent"+rockCount,hull.InverseTransformPoint(mid+new Vector3(-9,3.5f,-10)),hull.InverseTransformPoint(mid+new Vector3(3.5f,-3,0)),69);
            Picture("DescentUp"+rockCount,hull.InverseTransformPoint(mid+new Vector3(6,-6.8f,-7.5f)),hull.InverseTransformPoint(mid+new Vector3(-4,1,0)),71);
            rockCount++;
        }
        Check(rockCount>=2,"deep passage populated");
        waterScene.FloorSeed=oldSeed;
        Call(env,"LateUpdate");
        Check(OuterIsles.Passage(0)==0 && OuterIsles.Passage(580)>.25f &&
            OuterIsles.Passage(1200)>.9f && OuterIsles.Passage(10000)==1,"horizon progression");
        // Compare the open channel at deck height to the inlet with nearer cliffs.
        foreach(var vista in new[]{("Aft",5f,11f),("Inlet",36f,11.5f),("Channel",8f,11.5f),("Approach",178f,11.5f),
            ("Light",550f,14f),("Beacon",550f,18.47f),
            ("Starboard",12f,14f),("Port",32f,14f),("Divide",825f,13f),("Summits",1460f,13f),
            ("Launch",32f,14f),("Arches",540f,15.4f),("Alpine",1320f,14f),
            ("Sunset",1810f,17.87f),("Ice",2850f,13f),("Polar",2850f,23.5f)})
        {
            yield return null;
            bool deck=vista.Item1 is "Aft" or "Inlet" or "Channel" or "Approach" or "Port" or "Starboard" or "Divide" or "Summits";
            var from=new Vector3(0,deck?2.05f:3.8f,vista.Item2);
            Vector3 direction=vista.Item1 switch
            {
                "Aft" => new Vector3(0,-.038f,-1),
                "Inlet" => new Vector3(0,-.038f,1),
                "Channel" or "Approach" => Vector3.forward,
                "Starboard" => new Vector3(1,.043f,-.18f),
                "Port" => new Vector3(-1,.055f,-.79f),
                "Divide" => new Vector3(1,.12f,.24f),
                "Summits" => new Vector3(-1,.19f,.48f),
                "Light" or "Beacon" => new Vector3(-1,.145f,.34f),
                _ => new Vector3(0,.077f,1)
            };
            env.SetHour(OceanRenderer.Active,vista.Item3);
            bool open=vista.Item1 is "Channel" or "Approach";
            waterScene.FloorSeed=open?461:44927;
            try
            {
                Picture("Vista"+vista.Item1,hull.InverseTransformPoint(from),
                    hull.InverseTransformPoint(from+direction),open?64:deck?72:55);
            }
            finally { waterScene.FloorSeed=oldSeed; }
        }
        var isles=Read(env,"isles");
        var ridges=(Mesh[])Read(isles,"mountains");
        var shores=(Mesh[])Read(isles,"shores");
        var menuPass=(Mesh)Read(isles,"menuPass");
        var islands=ridges.Append(menuPass).Concat(shores).ToArray();
        Check(menuPass && menuPass.GetIndexCount(0)<4000,"menu mountain pass uses a simplified mesh");
        Check(ridges.Length==6 && shores.Length==8 && islands.All(m=>m && m.subMeshCount==1 &&
            m.vertexCount>0 && m.GetIndexCount(0)>0 && !m.isReadable),"coastline uses shared, single-surface GPU meshes");
        Check(islands.All(m=>m.GetIndexCount(0)<=48000 && m.vertexCount<=12000),"island mesh budgets");
        Debug.Log($"ISLES {islands.Length} meshes, largest {islands.Max(m=>m.vertexCount)} vertices, {islands.Max(m=>m.GetIndexCount(0))/3} triangles, lighthouse {shores[0].GetIndexCount(0)/3} triangles");
        env.SetHour(OceanRenderer.Active,15.65f);
        Call(OceanRenderer.Active,"LateUpdate");
        Call(env,"LateUpdate");
        foreach(var label in new[]{"TradeSky","OuterIsles"})
        {
            var shader=Resources.Load<Shader>(label);
            Check(shader && shader.isSupported && !ShaderUtil.ShaderHasError(shader),"surface shader "+label);
        }
        var seaShader=Shader.Find("BelowTheSurface/StylizedOcean");
        Check(seaShader && seaShader.isSupported && !ShaderUtil.ShaderHasError(seaShader),"aurora reflections");
        yield return null;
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
        // Exercise the actual server hit path, including the one-shot scare flag.
        var predatorState=(CoopSession.DiveState)Read(session,"dive");
        var diverHealth=profile.GetComponent<PlayerHealth>();
        motor.RestoreMotion(hull.position+new Vector3(10,5,10),Vector3.zero,0,1,1,null);
        foreach(float gap in new[]{4f,2.7f,.2f})
        {
            var toEye=new Vector3(gap,0,.12f);
            predatorState.shark=motor.View.position-toEye;
            predatorState.direction=Vector3.forward;
            predatorState.hunter=CoopSession.Hunter.Angler;
            predatorState.phase=CoopSession.Hunt.Rush;
            predatorState.anglerHit=false;
            Write(session,"phaseUntil",Time.time+.1f);
            Call(session,"HuntDiver",Read(session,"local"),toEye,1f/30);
            Check(predatorState.phase==CoopSession.Hunt.Retreat && predatorState.anglerHit==(gap<3.45f) &&
                Mathf.Abs(diverHealth.CurrentHealth-diverHealth.MaximumHealth*(1-CoopSession.AnglerImpact(gap)))<1,"angler pass "+gap);
            diverHealth.RestoreHealth(diverHealth.MaximumHealth);
        }
        predatorState.phase=CoopSession.Hunt.Away;
        predatorState.anglerHit=false;
        predatorState.hunter=CoopSession.Hunter.Blacktip;
        Stand(0,-1.42f);
        Aim(Station.Gear);
        profile.EquipSuit(profile.Catalog.suits[1].id);
        profile.SetDevLevel(9);
        var tierThree=profile.NextSuit;
        profile.SetAdminBalance(tierThree.price);
        Check(!profile.CargoAction("suit",3) && profile.Balance==tierThree.price,"unearned suit blocked even with full funds");
        for(int claim=0;claim<3;claim++)profile.Recover(profile.RelicHunt,claim);
        Check(profile.CargoAction("suit",3) && profile.Balance==0 && profile.Suit.tier==3,"earned relics unlock purchase");
        profile.Load(null);
        Stand(0,-1.42f);
        Aim(Station.Gear);
        profile.SetAdminBalance(140);
        Check(!profile.CargoAction("suit",2) && profile.CatchesToLevel(4)==30,"Sovereign level lock");
        profile.SetDevLevel(4);
        profile.SetAdminBalance(139);
        Check(!profile.CargoAction("suit",2),"Sovereign funds lock");
        profile.SetAdminBalance(140);
        Check(profile.CargoAction("suit",2) && profile.Balance==0 && profile.Destination==1,"Sovereign sets course");
        var launch=body.position;
        Check(profile.CargoAction("appearance",0) && profile.SuitIndex==1 && profile.Appearance==profile.Catalog.suits[0],"appearance does not downgrade");
        Check(!profile.CargoAction("appearance",2) && profile.CargoAction("appearance",-1),"wardrobe ownership");
        profile.SetAdminBalance(20000);
        Check(!profile.CargoAction("field",5) && !profile.CargoAction("field",6),"blade prerequisites");
        Check(profile.CargoAction("field",4) && !profile.CargoAction("field",4) && profile.CargoAction("field",5),"one knife and unsharpened spear");
        Check(profile.CargoAction("field",7) && profile.CargoAction("field",17) && !profile.CargoAction("field",27),"recall gates");
        Check(profile.CargoAction("field",0) && profile.CargoAction("field",3) && !profile.CargoAction("field",2) &&
            profile.Balance==16150 && !profile.HealKit(diverHealth),"personal med kit capacity, price and full health");
        diverHealth.ApplyDamage(7);
        Check(profile.HealKit(diverHealth) && diverHealth.CurrentHealth==100 && profile.Kits==1,"kit clamp");
        diverHealth.PlayfulHit(1000);
        Check(!diverHealth.Critical,"crew hit has no mobility penalty");
        diverHealth.ApplyDamage(1);
        diverHealth.PlayfulHit(1000);
        Check(!diverHealth.IsDead && diverHealth.CurrentHealth==1,"crew damage floor");
        diverHealth.RestoreHealth(100);
        Call(session,"Shock",1,Read(session,"local"));
        Check(diverHealth.CurrentHealth==35,"lightning damage");
        diverHealth.RestoreHealth(100);
        var shockCatch=new FishCatch{price=100,gale=true};
        Check(shockCatch.Charge() && !shockCatch.Charge() && shockCatch.price==135 &&
            JsonUtility.FromJson<FishCatch>(JsonUtility.ToJson(shockCatch)).electrified,"one enchantment and persistence");
        profile.SetAdminBalance(0);
        var navigator=new FirstDive();
        void CheckRoute(string expected)
        {
            navigator.Tick(true,profile,profile.GetComponent<PlayerInventory>(),profile.GetComponent<PlayerVitals>(),
                FindAnyObjectByType<FishSchool>(),motor.View,UnityEngine.InputSystem.Key.E,UnityEngine.InputSystem.Key.J);
            Check((string)Read(navigator,"header")==expected,
                $"passage {expected} vs {Read(navigator,"header")} on deck {motor.OnDeck}");
        }
        boat.AnchorDown=1;
        CheckRoute("SAIL TO DEEPER WATER");
        profile.GuideRequest(FishingProfile.Lesson.Restart);
        Check(profile.Destination==1,"tutorial restart preserves marked site");
        float dockZ=Shelf(1,launch.x);
        var targetPoint=new Vector3(launch.x,launch.y,dockZ);
        passagePreview=(PassageBuoys)Read(navigator,"buoys");
        Picture("PassageApproach",hull.InverseTransformPoint(targetPoint+new Vector3(0,2.1f,-48)),
            hull.InverseTransformPoint(targetPoint+Vector3.up*1.25f),58);
        Picture("PassageBuoys",hull.InverseTransformPoint(targetPoint+new Vector3(0,2.1f,-18)),
            hull.InverseTransformPoint(targetPoint+Vector3.up*1.25f),58);
        var nearBuoy=targetPoint+Vector3.left*PassageBuoys.Clearance(boat);
        // Put an opaque wall halfway between the camera and the port buoy.
        var screenWall=GameObject.CreatePrimitive(PrimitiveType.Cube);
        screenWall.transform.position=targetPoint+new Vector3(-PassageBuoys.Clearance(boat)*.5f,1.5f,-9);
        screenWall.transform.localScale=new Vector3(2.5f,5,.2f);
        Picture("PassageOcclusion",hull.InverseTransformPoint(targetPoint+new Vector3(0,2.1f,-18)),
            hull.InverseTransformPoint(targetPoint+Vector3.up*1.25f),58);
        screenWall.SetActive(false);
        Destroy(screenWall);
        // Camera.Render consumes the render-only submission. Submit the same buoy for the detail view.
        CheckRoute("SAIL TO DEEPER WATER");
        var markers=Read(navigator,"buoys");
        var beaconMesh=(Mesh)Read(markers,"buoy");
        Check(beaconMesh.vertexCount<20000 && beaconMesh.subMeshCount==1 &&
            ((Material)Read(markers,"enamel")).shader.isSupported,"shared buoy mesh and shader");
        Debug.Log($"BUOY {beaconMesh.vertexCount} vertices, {beaconMesh.GetIndexCount(0)/3} triangles");
        Picture("PassageDetail",hull.InverseTransformPoint(nearBuoy+new Vector3(1.55f,2.38f,-4.3f)),
            hull.InverseTransformPoint(nearBuoy+Vector3.up*1.39f),54);
        Check(!ShaderUtil.ShaderHasError(((Material)Read(markers,"enamel")).shader),"buoy shader compiled");
        env.SetHour(OceanRenderer.Active,18.26f);
        Call(env,"LateUpdate");
        CheckRoute("SAIL TO DEEPER WATER");
        Picture("PassageDusk",hull.InverseTransformPoint(nearBuoy+new Vector3(-2,2.72f,-5.1f)),
            hull.InverseTransformPoint(nearBuoy+Vector3.up*1.44f),49);
        env.SetHour(OceanRenderer.Active,15.65f);
        Call(env,"LateUpdate");
        boat.AnchorDown=0;
        boat.WinchLock=BoatPrefab.CrewLock;
        CheckRoute("WAITING FOR CREW");
        boat.WinchLock=null;
        CheckRoute("UNDER WAY");
        Check(!((string)Read(navigator,"copy")).Contains("Anchor in"),"no distant countdown");
        body.position=hull.position=targetPoint-Vector3.forward*(FishingProfile.DropLead+3);
        Stand(0,-1.42f);
        CheckRoute("APPROACHING BUOY");
        Check(((string)Read(navigator,"copy")).Contains("Automatic stop in about 3 m"),"countdown to drop cue");
        boat.AnchorDown=1;
        Call(profile,"TrackDive");
        Check(profile.Destination==1,"stopping early keeps the course");
        boat.AnchorDown=0;
        body.position=hull.position=targetPoint-Vector3.forward*(FishingProfile.DropLead-.1f);
        Stand(0,-1.42f);
        CheckRoute("AUTO ANCHOR");
        Picture("VistaRail",new Vector3(-.49f,1.45f,.39f),new Vector3(.51f,1.36f,.16f),66);
        Picture("VistaBow",new Vector3(0,1.76f,.6f),new Vector3(-1,1.72f,.87f),63);
        Picture("PassageAboard",hull.InverseTransformPoint(motor.View.position),
            hull.InverseTransformPoint(targetPoint+Vector3.up*1.64f),63);
        Destroy(rt);
        rt=new RenderTexture(1360,800,24,RenderTextureFormat.DefaultHDR);
        Check((int)Read(navigator,"soundedFor")==1,"arrival bell");
        boat.WinchDirection=1;
        boat.AnchorDown=.4f;
        CheckRoute("LOWERING ANCHOR");
        Call(profile,"TrackDive");
        Check(profile.Destination==1,"buoys stay until anchor is down");
        boat.WinchDirection=0;
        navigator.Dispose();
        body.position=hull.position=targetPoint;
        boat.AnchorDown=1;
        Call(profile,"TrackDive");
        Check(profile.Destination==0,"mooring completes course");
        body.position=hull.position=launch;
        Physics.SyncTransforms();
        Check(!motor.DeckFrame && motor.PhysicsPoint==motor.transform.position,"hull warp does not drag the view");
        profile.Load(null);
        profile.AdjustDevCash(850000);
        profile.AdjustDevCash(250000);
        var visuals=profile.GetComponent<FirstPersonBodyVisuals>();
        for(int tier=1;tier<=21;tier++)
            Check(CoopSession.FearStage(tier)==Mathf.Min(4,(tier-1)/4),"horror progression "+tier);
        var sites=new System.Collections.Generic.HashSet<OceanSign>();
        for(int layer=6;layer<=9;layer++)
        {
            var kind=CoopSession.LocateSite(worldSeed,layer,0,out var spot,out int siteId);
            Check(kind!=OceanSign.None && sites.Add(kind) &&
                CoopSession.LocateSite(worldSeed,layer,0,out var repeat,out int repeatKey)==kind && repeat==spot && repeatKey==siteId &&
                Seafloor.ShelfIndex(worldSeed,spot.x,spot.z)==layer,"seeded site "+kind);
        }
        Check(CoopSession.LocateSite(worldSeed,5,0,out _,out _)==OceanSign.None,"no shallow site");
        foreach(string cue in new[]{"KeelKnock","VisorKnock","Undertone","DeadChannel","ShelfSong","OtherBreath"})
            Check(Resources.Load<AudioClip>("DiveSounds/"+cue),"sound "+cue);
        var offshore=new Vector3(18,-42,Shelf(5,18));
        foreach(var sound in new[]{"SurfThunder","FalseVoice","VeilSong","VeilCry","Edge","ReelSteel","Patch"})
            Check(Resources.Load<AudioClip>("DiveSounds/"+sound),"storm sound "+sound);
        for(int i=0;i<8;i++) Check(Resources.Load<Texture2D>("Abyss/Kit"+i),"field icon "+i);
        var singer=new SirenVisual(session.transform);
        singer.Pose(offshore,Vector3.forward,5,1,false,true);
        var sirenSkins=singer.root.GetComponentsInChildren<SkinnedMeshRenderer>();
        Check(sirenSkins.Length==2 && sirenSkins.Count(m=>m.enabled)==1 && sirenSkins.All(m=>m.bones.Length>=16 && m.sharedMaterials.Length==2 && m.sharedMaterial.shader.isSupported),"Siren rig");
        Picture("EncounterSiren",hull.InverseTransformPoint(offshore+new Vector3(4,.77f,2.15f)),hull.InverseTransformPoint(offshore+new Vector3(0,.09f,-.63f)),43);
        Picture("SirenClose",hull.InverseTransformPoint(offshore+new Vector3(.47f,.57f,2.36f)),hull.InverseTransformPoint(offshore+new Vector3(0,.52f,.88f)),34);
        var sirenMesh=new Mesh();
        var closeSiren=sirenSkins.Single(m=>m.enabled);
        closeSiren.BakeMesh(sirenMesh);
        var restPose=sirenMesh.vertices;
        for(int k=0;k<28;k++) singer.Pose(offshore,Vector3.forward,4,1,true,true,1f/60);
        // Let Unity refresh the skinned vertex buffer after the swim portrait.
        yield return null;
        foreach(var claw in closeSiren.bones.Where(t=>t.name=="ClawsL" || t.name=="ClawsR"))
            Check(singer.root.InverseTransformPoint(claw.position).z>.68f,"siren reaches forward with "+claw.name+" "+singer.root.InverseTransformPoint(claw.position));
        Picture("SirenLunge",hull.InverseTransformPoint(offshore+new Vector3(2.06f,.37f,3.28f)),hull.InverseTransformPoint(offshore+new Vector3(0,.18f,.39f)),45);
        Check(sirenSkins.All(m=>m.bones.Any(t=>t.name=="ClawsL") && m.bones.Any(t=>t.name=="ClawsR")),"articulated claws on both meshes");
        closeSiren.BakeMesh(sirenMesh);
        Check(sirenMesh.vertices.Where((v,j)=>(v-restPose[j]).sqrMagnitude>.000001f).Count()>50,"siren attack deformation");
        Destroy(sirenMesh);
        singer.Pose(offshore,Vector3.back,20,1,true,false);
        Check(sirenSkins.Count(m=>m.enabled && m.name.EndsWith("Distant"))==1,"Siren distant mesh");
        singer.Dispose();
        Check(new[]{1,2,3,4}.Select(CoopSession.MimicLimit).SequenceEqual(new[]{5,7,10,12}),"eligible storm limits");
        foreach(OceanSign kind in System.Enum.GetValues(typeof(OceanSign)))
        {
            if(kind==OceanSign.None)continue;
            var spot=offshore;
            if(kind is OceanSign.Forest or OceanSign.Village or OceanSign.Door)spot.y=Seafloor.Height(spot);
            var fig=new AbyssFigure(session.transform,kind,123,spot);
            fig.root.position=spot;
            if(kind is OceanSign.Reflection or OceanSign.EmptySuit)fig.Mirror(visuals,false);
            fig.Draw(7,1,1);
            var parts=fig.root.GetComponentsInChildren<MeshRenderer>();
            Check(parts.Length>0 && parts.All(m=>m.sharedMaterial.shader.isSupported && m.bounds.size.sqrMagnitude>0) &&
                !fig.root.GetComponentInChildren<Collider>(),"atmospheric model "+kind);
            if(kind is OceanSign.Iris or OceanSign.Door or OceanSign.Ray or OceanSign.Reflection or OceanSign.Village or OceanSign.Wake)
            {
                float range=kind switch {OceanSign.Ray=>4,OceanSign.Reflection=>3,OceanSign.Door=>6,OceanSign.Wake=>23,_=>14};
                var aim=spot+Vector3.up*(kind is OceanSign.Door or OceanSign.Village?1.7f:kind==OceanSign.Reflection?.9f:0);
                var from=aim+new Vector3(kind==OceanSign.Wake?range:1,range*.19f,range);
                Picture("Encounter"+kind,hull.InverseTransformPoint(from),hull.InverseTransformPoint(aim),65);
            }
            fig.Dispose();
        }
        Call(env,"LateUpdate");
        var testVitals=profile.GetComponent<PlayerVitals>();
        peers[77]=peer;
        for(int mode=0;mode<3;mode++)
        {
            motor.RestoreMotion(offshore,Vector3.up*2,0,1,1,null);
            motor.SetNetworkState(true,false,1);
            testVitals.ApplyNetworkState(100,42);
            Physics.SyncTransforms();
            Check((bool)Call(session,"BeginAscent",77,Read(session,"local")),"clear water ascent "+mode);
            Call(session,"FollowAscent",.1f);
            Check(predatorState.phase==CoopSession.Hunt.Rise && predatorState.shark.y<motor.View.position.y-8,"tracking "+mode);
            if(mode==0)motor.RestoreMotion(offshore,Vector3.zero,0,1,1,null);
            if(mode==1)motor.RestoreMotion(offshore+Vector3.right*5,Vector3.up*2,0,1,1,null);
            if(mode==2)
            {
                Write(session,"trackingSince",Time.time-7.1f);
                predatorState.shark=motor.View.position-Vector3.up*1.3f;
            }
            for(int j=0;j<10 && predatorState.phase==CoopSession.Hunt.Rise;j++)Call(session,"FollowAscent",.1f);
            Check(predatorState.phase==CoopSession.Hunt.Retreat &&
                Mathf.Abs(diverHealth.CurrentHealth-diverHealth.MaximumHealth*(mode==2?.64f:1))<1,"ascent outcome "+mode);
            diverHealth.RestoreHealth(diverHealth.MaximumHealth);
        }
        {
            var sea=OceanRenderer.Active;
            var gear=profile.Expedition;
            var saved=sea.WeatherStart;
            var host=Read(session,"local");
            motor.RestoreMotion(offshore,Vector3.zero,0,1,1,null);
            motor.SetNetworkState(true,false,1);
            testVitals.ApplyNetworkState(100,42);
            motor.View.rotation=Quaternion.identity;
            Physics.SyncTransforms();
            sea.SetGale(true);
            Check(OceanRenderer.Gale,"storm onset");
            for(byte index=0;index<5;index++)
            {
                sea.Front=index;
                Check(sea.StormTitle.Length>0 && sea.WaveForce>=.5f && sea.WaveForce<=1.01f,"front "+index);
            }
            predatorState.phase=CoopSession.Hunt.Away;
            profile.SetExpedition(new ExpeditionProgress{storms=12,knife=1,spear=1});
            Call(session,"StormSearch");
            Check(predatorState.hunter==CoopSession.Hunter.Mimic && predatorState.phase==CoopSession.Hunt.Circle,
                $"eligible mimic, storms {profile.Expedition.storms}   phase {predatorState.phase}   depth {testVitals.DepthMeters}   due {Read(host,"due")}");
            Write(session,"phaseStart",Time.time-2);
            Call(session,"StormPursuit",.05f);
            Check(profile.Expedition.mimicSeen,"mimic completion");
            var copyDiver=new FalseDiver(session.transform,visuals,profile.Appearance);
            copyDiver.Pose(offshore,Vector3.forward,0,1,false,false);
            Check(copyDiver.root.GetComponentsInChildren<MeshFilter>().Length>8 && !copyDiver.root.Find("LeftGlove") &&
                !copyDiver.root.GetComponentInChildren<ParticleSystem>(),"mimic missing hand and no breath");
            copyDiver.Pose(offshore,Vector3.forward,3,1,true,false);
            copyDiver.Dispose();
            predatorState.shark=motor.View.position+Vector3.forward*2;
            Call(session,"StormPursuit",.05f);
            Check(predatorState.phase==CoopSession.Hunt.Retreat,"starter mimic harmless");
            predatorState.phase=CoopSession.Hunt.Away;
            Write(session,"nextStalker",0f);
            Write(session,"checkWaterAt",0f);
            Write(host,"due",true);
            Call(session,"StormSearch");
            Check(predatorState.phase==CoopSession.Hunt.Away,"completed mimic cannot target again");
            predatorState.hunter=CoopSession.Hunter.Siren;
            predatorState.shark=motor.View.position+Vector3.forward*1.8f;
            Call(session,"BeginSnare",Read(session,"local"));
            Check(motor.Struggling && predatorState.required==11,"siren grip");
            sea.SetGale(false);
            Call(session,"StormPursuit",.05f);
            Check(!motor.Struggling && predatorState.phase==CoopSession.Hunt.Retreat,"calm releases grip");
            predatorState.hunter=CoopSession.Hunter.Eel;
            Call(session,"Seize",host);
            Check(predatorState.required==2,"shorter jaw escape");
            Call(session,"Struggle",predatorState.target,host,-3);
            Write(session,"nextStruggle",0f);
            Call(session,"Struggle",predatorState.target,host,-3);
            Check(!motor.Struggling && predatorState.phase==CoopSession.Hunt.Retreat,"solo jaw release");
            predatorState.phase=CoopSession.Hunt.Circle;
            predatorState.shark=motor.View.position+motor.View.forward;
            Write(session,"wounds",0f);
            var equipment=profile.GetComponent<PlayerInventory>();
            var kitStart=equipment.Slots.ToArray();
            int startSlot=equipment.SelectedIndex;
            equipment.ReconcileWeapons(1,1);
            equipment.ReconcileWeapons(3,4);
            int WeaponIndex(int code)=>equipment.Slots.ToList().FindIndex(s=>s.Item && s.Item.Weapon==code);
            Check(equipment.Slots.Count(s=>s.Item && s.Item.Weapon>0)==2 &&
                ItemDefinition.FieldWeapon(0).Icon && ItemDefinition.FieldWeapon(1).Icon,"migrate once with icons");
            Check(equipment.AddItem(ItemDefinition.FieldWeapon(0))==1,"reject duplicate equipment");
            equipment.SwapSlots(WeaponIndex(1),0);
            equipment.SwapSlots(WeaponIndex(2),1);
            if(equipment.SelectedIndex!=0) equipment.ToggleSlot(0);
            Call(session,"SimulateTools");
            Check((byte)Read(host,"tool")==1,"hotbar knife");
            Call(session,"UseTool",77,host,2);
            Check((byte)Read(host,"tool")==1,"reject obsolete equip message");
            Call(session,"UseTool",77,host,3);
            Call(session,"UseTool",77,host,3);
            Check((float)Read(session,"wounds")==22,"host damage and attack cooldown");
            Write(host,"nextSwing",0f);
            Call(session,"UseTool",77,host,3);
            Check(predatorState.phase==CoopSession.Hunt.Retreat,"knife repels predator");
            Write(host,"nextSwing",0f);
            Write(host,"swing",(byte)0);
            equipment.ToggleSlot(1);
            Call(session,"SimulateTools");
            Call(session,"UseTool",77,host,4);
            Check((byte)Read(host,"tool")==3,"spear launch");
            Call(session,"UseTool",77,host,4);
            Check((byte)Read(host,"swing")==1,"single spear");
            Write(host,"tool",(byte)4);
            Write(host,"tip",motor.View.position+Vector3.forward);
            Call(session,"UseTool",77,host,3);
            Check((byte)Read(host,"tool")==2,"manual recovery");
            Write(host,"tool",(byte)4);
            profile.SetExpedition(new ExpeditionProgress{knife=1,spear=1,recall=1});
            Call(session,"SimulateTools");
            Check((byte)Read(host,"tool")==5,"automatic return");
            Write(host,"tip",motor.View.TransformPoint(.24f,-.27f,.48f));
            Call(session,"SimulateTools");
            Check((byte)Read(host,"tool")==2,"returned to hand");
            foreach(byte item in new byte[]{1,2})
            {
                visuals.SetField(item,0,Vector3.zero,Vector3.forward);
                Call(visuals,"FieldPose",motor.View.position,motor.View.rotation,false);
                Check(visuals.CarriedModel && visuals.CarriedModel.GetComponent<MeshFilter>().sharedMesh.vertexCount>200,"forged tool "+item);
                var weapon=visuals.CarriedModel;
                var forged=weapon.GetComponent<MeshFilter>().sharedMesh;
                Check(forged.uv.Length==forged.vertexCount && weapon.GetComponent<MeshRenderer>().sharedMaterials.All(m=>m.mainTexture),"weapon UV and finishes "+item);
                var sample=Instantiate(weapon);
                sample.gameObject.SetActive(true);
                Vector3 center=new(0,40,0);
                var rotation=hull.rotation*Quaternion.Euler(0,0,22)*Quaternion.Euler(0,90,0)*Quaternion.Euler(0,0,76);
                sample.SetPositionAndRotation(hull.TransformPoint(center)-rotation*Vector3.forward*(item==1?.15f:.22f),rotation);
                Picture(item==1?"ReefKnife":"TideSpear",center-Vector3.forward*(item==1?.52f:1.31f),center,44);
                sample.gameObject.SetActive(false);
                Destroy(sample.gameObject);
            }
            visuals.SetField(0,0,Vector3.zero,Vector3.forward);
            equipment.ToggleSlot(1);
            Call(session,"SimulateTools");
            Check((byte)Read(host,"tool")==0,"hotbar unequip");
            Check(!equipment.TakeCarriedItems().Any(s=>s.Item.Permanent) && WeaponIndex(1)==0 && WeaponIndex(2)==1,"permanent equipment survives death");
            equipment.ApplyNetworkSlots(kitStart,startSlot);
            equipment.ReconcileWeapons(gear.knife,gear.spear);
            sea.WeatherStart=saved;
            sea.Front=0;
            profile.SetExpedition(gear);
        }
        peers.Remove(77);
        predatorState.phase=CoopSession.Hunt.Away;
        predatorState.hunter=CoopSession.Hunter.Blacktip;
        predatorState.target=0;
        testVitals.ApplyNetworkState(100,0);
        int oldGuide=profile.Guide;
        profile.ReceiveGuide(1024);
        motor.RestoreMotion(offshore,Vector3.zero,0,1,1,null);
        motor.SetNetworkState(true,false,1);
        testVitals.ApplyNetworkState(100,42);
        Call(session,"BeginSign",OceanSign.Reflection,motor.View);
        Call(session,"AnimateSign",motor.View,true,.1f,7f);
        Check(Read(session,"apparition")!=null && predatorState.phase==CoopSession.Hunt.Away,"private sighting independent of predator");
        Call(session,"AnimateSign",motor.View,false,.1f,7.1f);
        Check((bool)Read(session,"surfaced") && (float)Read(session,"duration")<=10.3f,"reflection waits underwater");
        profile.PredatorNearby=true;
        Call(session,"ObserveOcean");
        Check(Read(session,"apparition")==null,"real predator preempts apparition");
        profile.PredatorNearby=false;
        for(int layer=6;layer<=9;layer++)
        {
            if(CoopSession.LocateSite(worldSeed,layer,0,out var sitePoint,out _)!=OceanSign.Void)continue;
            motor.RestoreMotion(sitePoint,Vector3.zero,0,1,1,null);
            testVitals.ApplyNetworkState(91,-sitePoint.y);
            Write(session,"nextSiteScan",0f);
            Write(session,"quietUntil",-1f);
            Call(session,"ObserveOcean");
            Check(profile.VoidWeight>.95f && !profile.DepthEcho && motor.SuitStress>.01f,"real pressure warning suppresses false reading");
            var initialSuit=profile.Suit.id;
            profile.EquipSuit(profile.Catalog.suits.Last().id);
            Call(session,"ObserveOcean");
            Check(profile.VoidWeight>.95f && profile.DepthEcho &&
                Mathf.Abs(testVitals.DepthMeters+sitePoint.y)<.01f && testVitals.Oxygen==91,$"Void keeps vital data {profile.VoidWeight} echo {profile.DepthEcho} stress {motor.SuitStress}");
            profile.EquipSuit(initialSuit);
            profile.PredatorNearby=true;
            Call(session,"ObserveOcean");
            Check(profile.VoidWeight==0 && !profile.DepthEcho,"Void recedes for real threats");
            profile.PredatorNearby=false;
            motor.RestoreMotion(offshore,Vector3.zero,0,1,1,null);
            Write(session,"nextSiteScan",0f);
            Call(session,"ObserveOcean");
            Check(Read(session,"landmark")==null && profile.VoidWeight==0 && !profile.DepthEcho,"leave site");
        }
        profile.ReceiveGuide(oldGuide);
        testVitals.ApplyNetworkState(100,0);
        var fishingNet=profile.GetComponent<PlayerInventory>().StarterDefinitions.First(item=>item && item.IsNet);
        Stand(0,0);
        profile.SetOptics(6,0,6,true);
        visuals.DisplayHeld(fishingNet,5);
        for(int frame=0;frame<19;frame++){yield return null; Move(Vector2.zero);}
        var held=(Transform)Read(visuals,"held");
        var reflected=(Light)Read(visuals,"instrumentLight");
        var lamp=((DiveBeam)Read(visuals,"mainBeam")).GetComponent<Light>();
        Check(reflected && reflected.enabled && reflected.renderingLayerMask==2 && lamp.enabled &&
            (lamp.renderingLayerMask & 2)==0 && held && held.GetComponentsInChildren<Renderer>(true).All(m=>m.renderingLayerMask==2),"light layer isolation");
        Picture("LampNet",hull.InverseTransformPoint(cam.transform.position),hull.InverseTransformPoint(cam.transform.position+cam.transform.forward),cam.fieldOfView);
        motor.RestoreMotion(launch+new Vector3(5,-5,5),Vector3.zero,0,1,1,null);
        motor.SetNetworkState(true,false,0);
        for(int frame=0;frame<18;frame++){yield return null; Move(Vector2.zero);}
        Check(lamp.isActiveAndEnabled && reflected.isActiveAndEnabled && motor.IsSwimming,"lamp on while submerged");
        Picture("LampDive",hull.InverseTransformPoint(cam.transform.position),hull.InverseTransformPoint(cam.transform.position+cam.transform.forward),cam.fieldOfView);
        profile.EquipSuit(profile.Catalog.suits[3].id);
        profile.SetOptics(6,2,-2,true);
        motor.RestoreMotion(new Vector3(0,-170,Shelf(5)),Vector3.zero,0,1,1,null);
        motor.SetNetworkState(true,false,1);
        for(int frame=0;frame<42;frame++)
        {
            motor.StepNetworkInput(Vector2.zero,1,0,frame<18 ? 72 : frame<30 ? 0 : -72,false,1f/30);
            yield return null;
            if (frame==17 || frame==29 || frame==41)
            {
                Picture("LampAscend"+frame,hull.InverseTransformPoint(cam.transform.position),hull.InverseTransformPoint(cam.transform.position+cam.transform.forward),cam.fieldOfView);
            }
        }
        var torso=(Renderer)Read(visuals,"chest");
        foreach(var suit in profile.Catalog.suits)
        {
            profile.EquipSuit(suit.id);
            motor.RestoreMotion(launch+new Vector3(5,-5,5),Vector3.zero,0,1,1,null);
            motor.SetNetworkState(true,false,1);
            motor.StepNetworkInput(Vector2.up,1,0,-80,false,1f/30);
            yield return null;
            Check(motor.IsSwimming && (!torso.enabled || torso.shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly)
                && held.gameObject.activeInHierarchy,"clear ascent "+suit.displayName);
        }
        profile.EquipSuit(profile.Catalog.suits[0].id);
        profile.SetOptics(1,0,1,false);
        Call(visuals,"Equip");
        yield return null;
        Check(!reflected.enabled,"reflected light switches off");

        // A sustained swim stroke must not launch the player or keep acting on deck.
        var surf=launch+new Vector3(5,0,5);
        surf.y=WaterHeightSampler.Sample(surf).height;
        float oldFins=motor.FinMultiplier;
        foreach(float fins in new[]{1f,3f})
        {
            motor.FinMultiplier=fins;
            motor.RestoreMotion(surf-Vector3.up*3,Vector3.zero,0,1,1,null);
            motor.SetNetworkState(true,false,0);
            int airborne=0;
            for(int k=0;k<150;k++)
            {
                motor.StepNetworkInput(Vector2.zero,1,0,0,false,1f/30);
                if(!motor.IsSwimming)airborne++;
            }
            float depth=surf.y-motor.transform.position.y;
            Debug.Log("SURFACE fins "+fins+" airborne ticks "+airborne+" depth "+depth);
            Check(airborne==0 && depth>.4f && depth<1.33f,"surface hold stays swimming "+fins);
            motor.StepNetworkInput(Vector2.zero,-1,0,0,false,1f/30);
            Check(motor.Velocity.y<0,"can dive immediately "+fins);
        }
        motor.FinMultiplier=oldFins;
        motor.RestoreMotion(hull.TransformPoint(0,.113f,0),Vector3.up*6,0,1,1,body);
        motor.SetNetworkState(false,true,0);
        for(int k=0;k<100;k++)Move(Vector2.zero);
        Check(motor.OnDeck && Mathf.Abs(motor.Velocity.y)<.001f && hull.InverseTransformPoint(motor.transform.position).y<.3f,"no swim thrust on deck");

        Stand(-.24f,1.19f);
        Aim(Station.Anchor);
        profile.EquipSuit(profile.Catalog.suits[5].id);
        peers[77]=peer;
        Write(peer,"WinchUntil",Time.unscaledTime+1);
        Write(peer,"FinishedStroke",false);
        boat.AnchorDown=.008f;
        boat.Underway=boat.AutoDrop=false;
        boat.WinchDirection=-1;
        Call(session,"UpdateWinch");
        Write(peer,"WinchUntil",0f);
        Call(session,"UpdateWinch");
        var controller=boat.GetComponent<BoatController>();
        Call(controller,"UpdatePassageSpeed",.02f);
        Debug.Log($"DEPART chain {boat.AnchorDown}, direction {boat.WinchDirection}, sailing {boat.Underway}, aboard {boat.AllAboard}");
        Check(boat.AnchorDown==0 && boat.Underway && boat.WinchDirection==0 && (float)Read(controller,"forwardSpeed")>0,"drive starts on last visible link");
        // Losing sight of the handle for a frame with E still down must not
        // reverse a completed stroke when the same hold comes back into focus.
        Write(peer,"ZipUntil",Time.unscaledTime+1);
        Write(peer,"FinishedStroke",true);
        Call(session,"UpdateWinch");
        Write(peer,"WinchUntil",Time.unscaledTime+1);
        Call(session,"UpdateWinch");
        Check(boat.AnchorDown==0 && boat.WinchDirection==0,"no winch reversal on focus jitter");
        Write(peer,"ZipUntil",0f);
        Write(peer,"WinchUntil",0f);
        Call(session,"UpdateWinch");
        Check(!(bool)Read(peer,"FinishedStroke"),"winch rearms after E release");
        Write(peer,"WinchUntil",Time.unscaledTime+1);
        Call(session,"UpdateWinch");
        Check(boat.WinchDirection==1 && boat.AnchorDown>0 && boat.AnchorDown<1,"fresh E press starts lowering");
        Write(peer,"WinchUntil",0f);
        boat.AnchorDown=0;
        boat.WinchDirection=0;
        peers.Remove(77);
        Stand(0,0);
        boat.AnchorDown=0;
        boat.Underway=true;
        boat.Storage.propellers=1;
        int takeoffs=0;
        for(int k=0;k<110;k++)
        {
            bool grounded=motor.OnDeck;
            motor.StepNetworkInput(Vector2.zero,1,hull.eulerAngles.y,0,true,1f/30);
            if(grounded && motor.FallSpeed>0)takeoffs++;
        }
        Check(takeoffs==1 && motor.OnDeck,"one held jump, one landing on deck");
        Move(Vector2.zero);
        motor.StepNetworkInput(Vector2.zero,1,hull.eulerAngles.y,0,true,1f/30);
        Check(motor.FallSpeed>0,"next jump after releasing Space");
        Stand(0,0);
        bool stayedOnBoard=true;
        for(int frame=0;frame<100;frame++)
        {
            boat.Uncrewed=false;
            boat.AllAboard=motor.Aboard;
            yield return null;
            motor.StepNetworkInput(Vector2.right,0,hull.eulerAngles.y,0,frame==12,1f/30);
            if(!motor.Aboard && stayedOnBoard)
            {
                Debug.Log("Lost ride "+frame+" "+hull.InverseTransformPoint(motor.transform.position)+" fall "+motor.FallSpeed);
                stayedOnBoard=false;
            }
        }
        Check((float)Read(boat.GetComponent<BoatController>(),"forwardSpeed")>6.9f &&
            (float)Read(boat,"spin")>.2f,"powered travel and wash");
        // Sample the actual camera after animation, including frames between movement inputs.
        Time.captureDeltaTime=1f/90;
        motor.RestoreMotion(body.position+body.rotation*Vector3.up*.113f,Vector3.zero,0,1,1,body);
        motor.SetNetworkState(false,true,0);
        Move(Vector2.zero);
        var eyeRest=(Vector3)Read(visuals,"cameraRest");
        var planted=motor.RiderPoint;
        float eyeSlip=0, capsuleLag=0, snapshotSlip=0;
        int rideSamples=0;
        inspectRide=()=>
        {
            Vector3 foot=motor.View.position-motor.transform.TransformVector(eyeRest);
            Vector3 expected=hull.position+hull.rotation*planted;
            eyeSlip=Mathf.Max(eyeSlip,Vector3.ProjectOnPlane(foot-expected,Vector3.up).magnitude);
            capsuleLag=Mathf.Max(capsuleLag,Vector3.Distance(motor.transform.position,expected));
            snapshotSlip=Mathf.Max(snapshotSlip,Vector3.ProjectOnPlane(motor.PhysicsPoint-(body.position+body.rotation*planted),Vector3.up).magnitude);
            rideSamples++;
        };
        for(int frame=0;frame<72;frame++)
        {
            boat.Uncrewed=false;
            boat.AllAboard=true;
            yield return null;
            if(frame%3==2) Move(Vector2.zero);
        }
        inspectRide=null;
        Time.captureDeltaTime=1f/30;
        Debug.Log($"RIDE {rideSamples} samples, raw {capsuleLag:F4}m eye {eyeSlip:F4}m snapshot {snapshotSlip:F4}m");
        Check(rideSamples>=70 && motor.OnDeck && eyeSlip<.025f && snapshotSlip<.025f,"stable ride between simulation steps");
        var drive=boat.GetComponent<BoatController>();
        float CruiseSpeed() => (float)Read(drive,"forwardSpeed");
        // Jump once at cruising speed and once while the anchor is slowing the hull.
        float cruiseZ=body.position.z;
        float peakJump=0, slipJump=0;
        bool coasted=true, keptRider=true;
        float beforeDrop=0;
        for(int frame=0;frame<150;frame++)
        {
            boat.Uncrewed=false;
            boat.AllAboard=motor.Aboard;
            if(frame>=30)
            {
                if(frame==30) beforeDrop=body.position.z;
                boat.WinchDirection=1;
                boat.AnchorDown=(frame-29)/121f;
            }
            yield return null;
            motor.StepNetworkInput(Vector2.zero,0,hull.eulerAngles.y,0,frame==0 || frame==36,1f/30);
            if(frame==0 || frame==36)
                Check(!motor.IsGrounded && motor.Aboard && motor.FallSpeed>0,"deck jump starts "+frame);
            if(frame==7)
            {
                // Replay the same airborne reference frame a guest receives.
                var airPoint=motor.PhysicsPoint;
                motor.RestoreMotion(airPoint,motor.Velocity,motor.FallSpeed,motor.GroundedAge,motor.JumpAge,body);
                motor.SetNetworkState(false,false,0);
            }
            if(frame==29 || frame==65) Check(motor.OnDeck,"lands back on deck "+frame);
            peakJump=Mathf.Max(peakJump,motor.RiderPoint.y-planted.y);
            slipJump=Mathf.Max(slipJump,Vector3.ProjectOnPlane(motor.RiderPoint-planted,Vector3.up).magnitude);
            keptRider &= motor.Aboard && !motor.IsSwimming;
            if(frame>=30) coasted &= CruiseSpeed()>0;
        }
        Debug.Log($"SAILING jump height {peakJump:F3}, deck slip {slipJump:F3}, cruise {beforeDrop-cruiseZ:F3}, coast {body.position.z-beforeDrop:F3}");
        Check(keptRider && peakJump>.8f && peakJump<1.4f && slipJump<.12f && beforeDrop-cruiseZ>6,"jump travels with hull");
        Check(coasted && CruiseSpeed()<.2f && body.position.z-beforeDrop>3 && body.position.z-beforeDrop<FishingProfile.DropLead,"coast through last anchor link");
        boat.Storage.propellers=0;
        Check(torso.enabled && torso.shadowCastingMode!=UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly,"chest restored on deck");
        Check(body.position.z-launch.z>11 && stayedOnBoard && motor.OnDeck,"sail under load "+(body.position.z-launch.z)+" aboard "+motor.OnDeck);
        boat.AnchorDown=1;
        boat.Underway=false;
        boat.WinchDirection=0;
        yield return null;
        float mooredZ=body.position.z;
        Check(CruiseSpeed()==0,"stopped at full drop");
        boat.WinchDirection=-1;
        for(int frame=1;frame<=20;frame++)
        {
            boat.AnchorDown=1-frame/21f;
            boat.Uncrewed=false;
            boat.AllAboard=true;
            yield return null;
            Move(Vector2.zero);
        }
        Check(CruiseSpeed()==0 && Mathf.Abs(body.position.z-mooredZ)<.001f,"stationary through last reel stroke");
        boat.AnchorDown=0;
        boat.WinchDirection=0;
        boat.Underway=boat.AllAboard=true;
        boat.Uncrewed=false;
        yield return null;
        Check(CruiseSpeed()>0,"drive resumes at full raise");
        boat.Underway=false;
        boat.AnchorDown=1;
        yield return null;
        body.position=hull.position=launch;
        Physics.SyncTransforms();
        Stand(0,0);
        boat.AnchorDown=0;
        const int total = 18;
        Check((float)Read(boat,"bowReach")>0 && boat.pumpSeconds==5 && Mathf.Abs(boat.unzipSeconds*1.5f-1.55f)<.001f,"winch and lock settings");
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
                    Write(shop,"section",System.Enum.Parse(section.GetType(),"Field"));
                    Call(shop,"Refresh");
                    Check(root.Q<Button>("next").enabledSelf,"medical shelf");
                    Write(shop,"section",System.Enum.Parse(section.GetType(),"Suits"));
                    Call(shop,"Refresh");
                    Check(root.Q<UnityEngine.UIElements.Image>("portrait").image is RenderTexture,"wardrobe camera");
                    Call(shop,"EndPreview");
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
            if(n<=2) Stand(0,-1.42f); else Stand(.55f,-1.904f);
            Aim(Station.Gear);
            int cap=n>=13?6:Mathf.Min(n,5);
            Check((FishSchool.ClearWater(hull.position,.6f)-hull.position).magnitude>.7f,"hull exclusion "+tag);
            var under=hull.position+Vector3.down*3;
            Check(FishSchool.ClearWater(under,.6f)==under,"clear below "+tag);
            Check(boat.DriveLimit==cap,"drive slots "+tag);
            if(boat.Installed<cap)
            {
                int old=boat.Installed;
                long funds=profile.Balance;
                int price=boat.DrivePrice;
                Check(profile.CargoAction("propeller",old) && profile.Balance==funds-price &&
                    !profile.CargoAction("propeller",old),"purchase once "+tag);
            }
            Call(boat,"LateUpdate");
            Check(boat.Installed==cap && !profile.CargoAction("propeller",cap) &&
                Mathf.Abs(boat.SpeedAt(cap)-(6.2f+.8f*cap))<.01f,"drive speed and cap "+tag);
            var drives=(Transform)Read(boat,"bank");
            Check(drives && drives.childCount==cap+1 && drives.GetChild(0).Find("Rotor") &&
                drives.GetComponent<AudioSource>().clip,"stern model and audio "+tag);
            if(n==1 || n==5 || n==13) Picture("Drives"+n,
                new Vector3(1.2f,-1.78f,drives.localPosition.z-2.6f),drives.localPosition,63);
            if(n==2)
            {
                Stand(0,-1.42f); Aim(Station.Gear);
                var shop=profile.GetComponent<FishingHUD>();
                shop.Show(true);
                Write(shop,"section",System.Enum.Parse(Read(shop,"section").GetType(),"BoatGear"));
                Write(shop,"page",1);
                Call(shop,"Refresh");
                Check(((VisualElement)Read(shop,"view")).Q<Label>("page").text=="2 / 3","boat gear bell page");
                profile.GuideRequest(FishingProfile.Lesson.Restart);
                profile.GuideRequest(FishingProfile.Lesson.TipsOn);
                Check(profile.ShowRanks,"rank replay");
                var sheet=(VisualElement)Read(shop,"view");
                Check(sheet.Q<Button>("drives").style.display.value==DisplayStyle.Flex,"propellers shortcut");
                Write(shop,"page",2);
                Call(shop,"Refresh");
                Check(sheet.Q<Label>("page").text=="3 / 3" && sheet.Q<Button>("drives").style.display.value==DisplayStyle.None,
                    "propeller page");
                Write(shop,"page",1);
                profile.GuideRequest(FishingProfile.Lesson.Ranks);
                Check(!profile.ShowRanks && profile.Learning,"rank once independent of milestones");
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
                }
                Check(boat.LightingPrice()==0 && boat.UnderLevel==3 && !profile.CargoAction("bellOptics",13),"lighting limit");
                Check(boat.PressureRating==250 && boat.LowerSpeed==12 && boat.ReturnSpeed==10,"maximum rating");
                var previousPosition = body.position;
                body.position = hull.position = new Vector3(0,previousPosition.y,Shelf(4));
                Physics.SyncTransforms();
                var previousTexture=rt;
                rt=new RenderTexture(1500,900,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                var b = boat.Bell;
                void Pose(float depth)
                {
                    b.Depth=depth;
                    b.Display(boat);
                    Physics.SyncTransforms();
                }
                void Shot(string title,Vector3 from,Vector3 to,float degrees)
                    => Picture("Nautilus"+title,hull.InverseTransformPoint(b.Point(boat,from)),hull.InverseTransformPoint(b.Point(boat,to)),degrees);
                var art=((GameObject)Read(b,"model")).transform;
                var ironRope=(AnchorRope)Read(Read(session,"primary"),"anchorRope");
                var linePoints=(System.Collections.Generic.List<Vector3>)Read(ironRope,"path");
                foreach(float testDepth in new[]{5f,8.5f,12f,29f})
                {
                    Pose(testDepth);
                    var iron=DivingBell.PortSide(boat,hull.position)-Vector3.up*(testDepth+12);
                    ironRope.Update(1,0,iron);
                    bool clear=true;
                    float kink=0;
                    for(int knot=1;knot<linePoints.Count-1;knot++)
                    {
                        var world=hull.TransformPoint(linePoints[knot]);
                        if(DivingBell.Intersects(world,.05f))clear=false;
                        if(world.y<hull.position.y-1 && world.y>iron.y+1)
                            kink=Mathf.Max(kink,Vector3.Angle(linePoints[knot]-linePoints[knot-1],linePoints[knot+1]-linePoints[knot]));
                    }
                    Check(clear && kink<14,"anchor sweep "+testDepth+" clear "+clear+" angle "+kink);
                }
                Pose(5);
                float lastWidth=0;
                for(int mk=1;mk<=4;mk++)
                {
                    boat.Storage.bellPressure=boat.Storage.bellLowering=boat.Storage.bellRetrieval=mk-1;
                    boat.Storage.bellGlow=mk-1;
                    Pose(15);
                    Check(art.localScale.x>lastWidth && art.localScale.y==1 && art.localScale.z==art.localScale.x,"wider pressure shell "+mk);
                    lastWidth=art.localScale.x;
                    Check(art.Find("GEO-Belt").gameObject.activeSelf==(mk>=2) &&
                        art.Find("GEO-Ballast").gameObject.activeSelf==(mk>=3) &&
                        art.Find("GEO-Crown").gameObject.activeSelf==(mk==4),"pressure fittings "+mk);
                    Check(Mathf.Abs(b.Local(boat,b.Window(boat,0)-Vector3.up*.8f).magnitude-4.49f)<.01f,"scaled port "+mk);
                    Check(art.Find("GEO-Optic2").gameObject.activeSelf==(mk>=3) &&
                        art.Find("GEO-Reel1").gameObject.activeSelf==(mk>=2) &&
                        art.Find("GEO-Pump3").gameObject.activeSelf==(mk==4),"rig fittings "+mk);
                    if(mk<4)
                    {
                        long beforeRefit=profile.Balance;
                        Check(!profile.CargoAction("bellUpgrade",mk) && beforeRefit==profile.Balance,"no resizing in water "+mk);
                    }
                    Check(DivingBell.Dry(b.Point(boat,new(3.7f,.05f,0))),"dry tier "+mk);
                    foreach(float reach in new[]{.4f,2.65f,4.8f})
                    {
                        foreach(float z in new[]{-2,0,4.2f,5.8f,7.1f})
                        {
                            var forbidden=b.Point(boat,new(0,0,z));
                            var safePoint=DivingBell.Outside(forbidden,reach);
                            Check(Vector3.Distance(safePoint,forbidden)>reach && !DivingBell.Intersects(safePoint,reach-.01f),"full swept body "+mk+" "+reach+" "+z);
                        }
                    }
                    var portLanding=DivingBell.PortSide(boat,b.Point(boat,Vector3.zero));
                    Check(!DivingBell.Intersects(portLanding,1.2f),"anchor clearance "+mk);
                    CheckRope(boat,mk);
                    Picture("NautilusMk"+mk,hull.InverseTransformPoint(b.Point(boat,Vector3.zero)+Quaternion.Euler(0,hull.eulerAngles.y,0)*new Vector3(15,2.71f,6.66f)),
                        hull.InverseTransformPoint(b.Point(boat,new(0,.42f,.93f))),48);
                    Pose(5);
                    Check(art.localScale==Vector3.one,"stowed size "+mk);
                    var collar=new MaterialPropertyBlock();
                    art.Find("GEO-Sleeve").GetComponent<Renderer>().GetPropertyBlock(collar);
                    Check(collar.GetFloat("_Grade")==mk,"sleeve rating "+mk);
                }
                var skins=art.Find("GEO-Interior").GetComponent<Renderer>().sharedMaterials;
                Check(skins.Any(x=>x.GetFloat("_Timber")==1 && x.GetTexture("_BaseMap") && x.GetTexture("_BumpMap")),"fleet relief maps");
                Pose(5);
                var deploymentSleeve=(Transform)Read(b,"sleeve");
                Check(deploymentSleeve.localScale.y>.99f,"cinched deployment sleeve");
                foreach(int dir in new[]{1,-1})
                {
                    b.Direction=dir;
                    foreach(float depth in new[]{5.2f,7.2f,10f,12.5f,51f,123f,248f})
                    {
                        b.Depth=depth;
                        Write(b,"displayedDepth",depth-dir*.37f);
                        foreach(var localPoint in new Vector3[]{new(0,0,0),new(.25f,.03f,.52f)})
                        {
                            var origin=b.Point(boat,localPoint);
                            var result=DivingBell.Outside(origin,2.8f);
                            Check(!DivingBell.Intersects(result,2.79f) && (result-origin).magnitude>2.5f,
                                "moving shell clearance "+dir+" depth "+depth);
                        }
                    }
                }
                b.Direction=0;
                Pose(5.91f);
                Check(deploymentSleeve.localScale.y>.28f && deploymentSleeve.localScale.y<.68f,"sleeve clip in transit");
                Pose(5);
                Shot("Stowed",new(3f,.52f,4.3f),new(0,.2f,0),36);
                var console=(Transform)Read(b,"station");
                var center=hull.InverseTransformPoint(console.position);
                Check(((UnityEngine.UI.Text)Read(b,"statusLabel")).text==b.Status(boat) && ((UnityEngine.UI.Text)Read(b,"depthLabel")).text.Contains("5"),
                    "console telemetry");
                Check(console.GetComponentsInChildren<MeshRenderer>().Length==3 && !console.GetComponentInChildren<Collider>(),
                    "console batched without physics");
                Picture("NautilusConsole",center+new Vector3(-.53f,.42f,1.16f),center,44);
                Stand(0,-1.42f);
                Aim(Station.Gear);
                Check(!b.AtPanel(boat,motor),"upgrade crate separate from lift");
                foreach(var onFace in new[]{new Vector3(.279f,.06f,-.12f),new Vector3(.337f,-.119f,-.12f)})
                {
                    motor.View.rotation=Quaternion.LookRotation(console.TransformPoint(onFace)-motor.StationEye);
                    Check(b.AtPanel(boat,motor),"gauge and key focus "+onFace);
                }
                float savedTarget=b.Target;
                b.Target=185;
                void TestShell(float depth)
                {
                    Pose(depth);
                    var shell=(MeshCollider)Read(b,"envelope");
                    foreach(var sector in new[]{3,6,10,13,8,-1,-2})
                    {
                        Vector3 axis = sector==-1 ? Vector3.up : sector==-2 ? Vector3.down :
                            Quaternion.Euler(0,sector*22.5f,0)*Vector3.forward;
                        Vector3 origin=b.Point(boat,Vector3.zero);
                        Vector3 ray=b.Point(boat,axis)-origin;
                        Check(shell.Raycast(new Ray(origin+ray*6,-ray),out var hit,3) &&
                            Mathf.Abs(hit.distance-1.515f*ray.magnitude)<.072f,"outside shell "+sector+" at "+depth);
                        Check(shell.Raycast(new Ray(origin,ray),out hit,5*ray.magnitude),"inside shell "+sector);
                        var start=origin+ray*6-Vector3.up*.8f;
                        var finish=origin+ray*3-Vector3.up*.8f;
                        Check(DivingBell.Reconcile(start,finish,2)==start && DivingBell.Reconcile(finish,start,1)==finish,
                            "two-way shell reconciliation "+sector);
                    }
                }
                TestShell(15);
                TestShell(200);
                Write(b,"nextRefresh",0f);
                b.Display(boat);
                Check(((UnityEngine.UI.Text)Read(b,"targetLabel")).text=="185 m" &&
                    ((UnityEngine.UI.Text)Read(b,"limitLabel")).text=="250 m","console rating and target");
                var digits=(UnityEngine.UI.Text)Read(b,"depthLabel");
                Check(digits.preferredWidth<digits.rectTransform.rect.width,"three-digit depth fits display");
                Picture("NautilusDeep",center+new Vector3(-.65f,.13f,1.15f),center,38);
                b.Target=savedTarget;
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
                Shot("Market",new(2.18f,.22f,-.29f),new(3.4f,.136f,-.55f),51);
                Shot("Medical",new(-.17f,.42f,-.52f),new(.125f,-.025f,-3.62f),59);
                var turtle=ColossusCatalog.Load().Find("Reef");
                var column=b.Point(boat,new(0,0,1.31f));
                var reefCourse=new Migration{id=turtle.id,center=column,start=0,curl=1};
                foreach(float bearing in new[]{0f,67.5f,180f,236f})
                {
                    reefCourse.bearing=bearing;
                    float closest=float.PositiveInfinity;
                    for(int j=0;j<=80;j++)
                    {
                        var pos=reefCourse.Point(turtle,j/80f);
                        closest=Mathf.Min(closest,Vector3.Distance(pos,column));
                    }
                    Check(closest>14.8f,"reef migration clears full bell and hatch "+bearing+" at "+closest);
                }
                reefCourse.bearing=hull.eulerAngles.y-22.5f;
                reefCourse.center=b.Point(boat,new(14.65f,-.8f,6.063f));
                using(var visiting=new ColossusVisual(turtle))
                {
                    for(int frame=0;frame<135;frame++) visiting.Sample(reefCourse,turtle.duration*.5f,b.Window(boat,0),false);
                    Shot("Lookout",new(2.135f,.17f,.233f),new(5.9f,.055f,2.33f),72);
                    Shot("Glass",new(2.62f,.125f,1.072f),new(6,.18f,2.48f),65);
                    var waterFog=RenderSettings.fogColor;
                    float extinction=RenderSettings.fogDensity;
                    Check(Shader.GetGlobalFloat("_BTS_Underwater")==1 && Shader.GetGlobalVector("_BTS_Air").x==1,"submerged dry view");
                    Shot("Sea",new(4.92f,.125f,2.032f),new(8.3f,.18f,3.44f),65);
                    Check(Shader.GetGlobalVector("_BTS_Air").w==CabinLock.Outer,"plankton mask retained outside the glass");
                    Check(Shader.GetGlobalVector("_BTS_Air").x==0 && Mathf.Abs(extinction-RenderSettings.fogDensity)<.002f &&
                        Vector4.Distance(waterFog,RenderSettings.fogColor)<.04f,"window matches ocean");
                }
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
                foreach(var place in new[]{(1.73f,Station.Market),(-1.73f,Station.Storage),(-.63f,Station.Gear)})
                {
                    Place(new Vector3(Mathf.Sin(place.Item1)*2.19f,-.43f,Mathf.Cos(place.Item1)*2.19f));
                    for(int j=0;j<9;j++)Move(Vector2.zero);
                    Aim(place.Item2);
                }
                Check(!b.Lock.Busy,"release after entry");
                var shell=((GameObject)Read(b,"model")).GetComponentInChildren<MeshCollider>();
                Check(shell && shell.sharedMesh.isReadable && shell.enabled,"readable expanded shell");
                Check(DivingBell.Sheltered(b.Point(boat,lockPos)) && DivingBell.Dry(b.Point(boat,Vector3.zero)),"weather shelter");
                Check((FishSchool.ClearWater(b.Point(boat,Vector3.zero),.5f)-b.Point(boat,Vector3.zero)).magnitude>5,"relocate cabin swimmer");
                for(int port=0;port<4;port++)
                {
                    var axis=b.Local(boat,b.Window(boat,port)-Vector3.up*.8f).normalized;
                    Place(axis*2.4f-Vector3.up*.47f);
                    for(int j=0;j<7;j++)Move(Vector2.zero);
                    var travel=new Vector2(axis.x,axis.z);
                    for(int j=0;j<32;j++)Move(travel);
                    var exit=b.Local(boat,motor.transform.position);
                    Check(!motor.IsSwimming && exit.magnitude<4.25f && exit.magnitude>3.6f,"blocked exit port "+port+" "+exit);
                    Place(axis*5.8f-Vector3.up*.16f);
                    for(int j=0;j<30;j++)Move(-travel);
                    var entry=b.Local(boat,motor.transform.position);
                    Check(motor.IsSwimming && entry.magnitude>4.65f && entry.magnitude<5.2f,"blocked entry port "+port+" "+entry);
                }

                Place(new Vector3(.64f,-.43f,-2.27f));
                for(int j=0;j<10;j++)Move(Vector2.zero);
                motor.View.LookAt(b.Point(boat,new(.86f,.245f,-3.43f))+motor.View.position-motor.StationEye);
                Check(profile.AtLights && profile.CargoAction("relay",1) && profile.CargoAction("relay",2) &&
                    profile.CargoAction("relay",10) && b.Lights.under && b.Lights.beam[0]==1 && b.Lights.aim[0]==110070,"switchboard");
                b.Display(boat);
                var litSpots=(DiveBeam[])Read(b,"spots");
                Check(litSpots[0].isActiveAndEnabled && !litSpots[2].isActiveAndEnabled && ((DiveBeam)Read(b,"below")).isActiveAndEnabled,"independent lamps");
                Check(b.SetLight(boat,0),"toggle cabin lights");
                b.Display(boat);
                Check(!((Light)Read(b,"warm")).enabled && litSpots[0].isActiveAndEnabled,"independent room breaker");
                Shot("Night",new(0,.28f,3.45f),new(0,-.15f,-2),80);
                b.SetLight(boat,0);
                b.Display(boat);
                Check(art.GetComponentsInChildren<DiveBeam>(true).Length==6,"no duplicated searchlight cones");
                Shot("Lit",new(11.61f,1.94f,6.42f),new(0,.36f,1.1f),45);
                Shot("Entry",new(7.41f,2.38f,11.75f),new(0,.46f,2.25f),46);
                Shot("Sockets",new(-2.54f,.032f,7.01f),new(-1.62f,-.21f,4.45f),36);
                for(int circuit=0;circuit<4;circuit++)
                {
                    for(int pass=0;pass<3;pass++)
                    {
                        int next=(b.Lights.beam[circuit]+1)%3;
                        bool toggled=b.SetLight(boat,2+circuit);
                        b.Display(boat);
                        var searchUnit=litSpots[circuit].GetComponent<Light>();
                        Check(toggled && litSpots[circuit].isActiveAndEnabled==(next!=0) &&
                            (next==0 || Mathf.Abs(searchUnit.spotAngle-(next==2 ? 24 : 47))<.1f),
                            "searchlight "+circuit+" mode "+next);
                    }
                }
                Pose(34);
                Shot("Keel",new(-10f,-1.39f,7.61f),new(0,.31f,1.21f),43);
                Pose(63);
                Shot("Midnight",new(10.35f,1.41f,5.43f),new(0,.21f,1.69f),54);
                Shot("Bridge",new(-1.26f,.276f,2.47f),new(.97f,-.16f,-2.27f),78);
                Pose(15);
                Shot("Switches",new(.51f,.22f,-2.09f),new(.83f,.29f,-3.31f),53);
                Place(new Vector3(-.36f,-.43f,-1.63f));
                for(int j=0;j<10;j++)Move(Vector2.zero);
                motor.View.LookAt(b.Point(boat,new(-.64f,-.35f,-3.14f))+motor.View.position-motor.StationEye);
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
                Check(!motor.Hooked && !motor.ChamberLine && !motor.Pulling && motor.Helpers==0,"line released on entry");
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
                Check(boat.Condition.stage==1 && boat.Condition.loss[0]==100 && boat.LightingPrice()==0,"damage saved");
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
                Destroy(rt);
                rt=previousTexture;
                Call(env,"LateUpdate");
                Stand(0,-1.42f);
            }
            boat.ReceiveHold(JsonUtility.FromJson<BoatPrefab.Hold>(JsonUtility.ToJson(boat.Storage)));
            Check(boat.HasBell==(n>=2),"bell ownership "+tag);
            Check(PassageBuoys.Clearance(boat) > boat.KeelClearance+1.05f,"buoy clearance "+tag);
            Check(boat.HullTier==n&&boat.Storage.hullTier==n&&boat.Storage.rescueLevel==1&&profile.Cargo.legacyCount==3,"save "+tag);
            Check(boat.HullPreview(n),"preview "+tag);
            Check(profile.CargoLimit==(n==1?35:40+10*(n-2)),"hold "+tag+" "+profile.CargoLimit);
            Physics.SyncTransforms();
            for(int k=0;k<12;k++){yield return null;Move(Vector2.zero);}
            float savedAnchor=boat.AnchorDown;
            boat.AnchorDown=0;
            foreach(int edge in new[]{-1,1})
            {
                Stand(0,0);
                for(int j=0;j<50;j++)Move(Vector2.right*edge);
                Check(motor.OnDeck && Mathf.Abs(hull.InverseTransformPoint(motor.transform.position).x)<(boat.HasWorkDeck?boat.HalfBeam:.7f),"underway rail "+tag+" "+edge);
            }
            boat.AnchorDown=savedAnchor;
            Stand(0,0);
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
            Check(boat.RiggingSource.bounds.size.x<20f,"model fits parallel launch lanes "+tag);
            Debug.Log("FLEET "+n+" "+tag+" / "+boat.RiggingSource.bounds.size+" / "+profile.Balance+" / winch "+hull.InverseTransformPoint(boat.Windlass.position).ToString("F3"));
            if(n<3){
                if(n==2)Picture("Crownfin",new(-10.5f,5.18f,6.33f),new(0,1.07f,.09f),27);
                foreach(int side in new[]{-1,1})
                {
                    motor.RestoreMotion(hull.TransformPoint(side*1.32f,-1.17f,0),Vector3.zero,0,1,1,null);
                    motor.SetNetworkState(true,false,0);
                    interaction.Climb();
                    Check(motor.Climbing,"gunwale boarding "+tag+" "+side);
                    motor.DropFromRail();
                }
                Stand(0,0);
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
                interaction.Climb();
                Check(motor.Climbing && interaction.LastMotion==DiveInteraction.Motion.Climb,"enter "+tag);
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
            profile.EquipSuit(profile.Catalog.suits[5].id);
            peers[77]=peer;
            Write(peer,"WinchUntil",Time.unscaledTime+9);
            for(int cycle=0;cycle<2;cycle++)
            {
                Write(peer,"FinishedStroke",false);
                if(cycle==1 && n==3)
                {
                    profile.EquipSuit(profile.Catalog.suits[0].id);
                    Call(session,"UpdateWinch");
                    Check(boat.AnchorDown==1 && boat.WinchDirection==0 && boat.WinchLock!=null,"starter cannot raise anchor");
                    profile.EquipSuit(profile.Catalog.suits[5].id);
                }
                for(int j=0;j<213;j++)Call(session,"UpdateWinch");
                Check(boat.AnchorDown==(cycle==0?1:0),"windlass stroke "+cycle+" "+tag);
                if(cycle==0 && (n==3 || n>=14))
                {
                    Stand(.48f,-1.88f); Aim(Station.Gear);
                    var returnTo=body.position;
                    body.position=hull.position=new Vector3(0,returnTo.y,Shelf(4));
                    Physics.SyncTransforms();
                    Stand(.48f,-1.88f);
                    if(n==3)
                    {
                        var blocker=GameObject.CreatePrimitive(PrimitiveType.Cube);
                        blocker.transform.position=boat.Bell.Point(boat,new Vector3(0,-6,6));
                        Physics.SyncTransforms();
                        Check(!boat.Bell.Command(boat,1) && boat.Bell.Direction==0,"reject obstructed airlock deployment");
                        blocker.GetComponent<Collider>().enabled=false;
                        Destroy(blocker);
                        Physics.SyncTransforms();
                    }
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
            visual.root.gameObject.SetActive(false);
            var descendant=catalog.Journal[3+30+3+(int)spec.motion];
            using(var variant=new ColossusVisual(descendant))
            {
                for(int frame=0;frame<64;frame++)variant.Sample(course,descendant.duration*.5f,origin+camOffset,true);
                var crest=variant.root.GetComponentsInChildren<MeshFilter>().First(x=>x.name=="Crown fronds");
                Check(crest.sharedMesh.vertexCount>1200 && crest.GetComponent<Renderer>().sharedMaterial.shader.isSupported,
                    "lineage anatomy "+spec.id);
                Picture("EncounterCrown"+spec.id,hull.InverseTransformPoint(origin+camOffset),hull.InverseTransformPoint(target),spec.id=="Trench"?62:spec.id=="Veil"?68:47);
                variant.root.gameObject.SetActive(false);
            }
            visual.root.gameObject.SetActive(true);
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
        Write(book,"showingGiants",false);
        Write(book,"showingHunts",true);
        Call(book,"RefreshJournal");
        Check(firstTitle.text.Contains("Megalodon") && LegendHunt.All.All(h=>h.Portrait),"illustrated hunt journal");
        Write(book,"showingHunts",false);
        book.Close();
        profile.SetExpedition(new ExpeditionProgress{knife=2,spear=3,cast=1,recall=3,elite=1,basic=1,costume=1});
        profile.RecordStorm(true);
        profile.Load(save);
        Check(profile.Expedition.knife==2 && profile.Expedition.spear==3 && profile.Expedition.cast==1 &&
            profile.Expedition.recall==3 && profile.Kits==2 && profile.Expedition.costume==1 && profile.Expedition.mimicSeen,"persistent personal kit and encounter");
        profile.Load(null);
        Check(profile.Kits==0 && !profile.Expedition.mimicSeen,"independent profile");
        PlayerPrefs.DeleteKey(DiveDisplay.SlotKey(DiveDisplay.SaveSlot)+".profile."+save);
        var pack=profile.GetComponent<PlayerInventory>();
        var species=surveySchool.SpeciesAt(0);
        var previousSlots=pack.Slots.ToArray();
        int previousSlot=pack.SelectedIndex;
        pack.ApplyNetworkSlots(new[]{new InventorySlot(species,1,new FishCatch(species,.4f,2)),
            new InventorySlot(fishingNet,1),new InventorySlot(species,1,new FishCatch(species,.4f,2))},0);
        Check(pack.FishCount==2,"stock drops");
        Check(pack.Electrify(12)==2 && pack.Electrify(12)==0 && pack.Slots[0].Catches[0].electrified &&
            pack.Slots[2].Catches[0].electrified,"partial lightning inventory without stacking");
        int loose=surveySchool.CaptureDrops().Length;
        interaction.ExecuteNetworkAction(true);
        interaction.ExecuteNetworkAction(true);
        Check(pack.FishCount==1 && surveySchool.CaptureDrops().Length==loose+1 &&
            Mathf.Abs((float)Read(interaction,"nextDrop")-Time.time-.2f)<.001f,"one physical fish per drop interval");
        Write(interaction,"nextDrop",0f);
        Check(pack.SelectedIndex==2,"skip net to next catch");
        interaction.ExecuteNetworkAction(true);
        Check(pack.FishCount==0 && surveySchool.CaptureDrops().Length==loose+2,"repeat until empty");
        pack.RestoreNet();
        pack.ToggleSlot(pack.Slots.ToList().FindIndex(s=>s.Item && s.Item.IsNet));
        Write(interaction,"nextDrop",0f);
        interaction.ExecuteNetworkAction(true);
        Check(pack.NetEquipped && surveySchool.CaptureDrops().Length==loose+2,"drop cannot discard net");
        pack.ToggleSlot(pack.SelectedIndex);
        profile.SetGear(0,true);
        profile.VacuumTaken=true;
        motor.RestoreMotion(boat.transform.position+new Vector3(13,-4,0),Vector3.zero,0,1,1,null);
        motor.SetNetworkState(true,false,0);
        motor.View.rotation=Quaternion.LookRotation(Vector3.right);
        profile.GetComponent<PlayerVitals>().ApplyNetworkState(100,3);
        Physics.SyncTransforms();
        Check(profile.UsingVacuum && surveySchool.Summon(species,motor.View) &&
            surveySchool.Summon(species,motor.View),"prime suction");
        int stock=profile.VacuumCount;
        interaction.ExecuteNetworkAction(false,true);
        interaction.ExecuteNetworkAction(false,true);
        Check(profile.VacuumCount==stock+1 && interaction.LastMotion==DiveInteraction.Motion.Vacuum,"no double suction");
        Write(interaction,"nextCatch",0f);
        interaction.ExecuteNetworkAction(false,true);
        Check(profile.VacuumCount==stock+2,"next suction target");
        profile.Cargo.legacyCount=profile.VacuumLimit;
        Write(interaction,"nextCatch",0f);
        surveySchool.Summon(species,motor.View);
        int seq=interaction.ActionSequence;
        interaction.ExecuteNetworkAction(false,true);
        Check(interaction.ActionSequence==seq,"full vacuum stops");
        profile.Cargo.legacyCount=0;
        profile.VacuumTaken=false;
        profile.Load(null);
        pack.ApplyNetworkSlots(previousSlots,previousSlot);
        var key="fleetPropQA"+System.Guid.NewGuid().ToString("N");
        var shipCopy=Instantiate(boat);
        shipCopy.gameObject.SetActive(false);
        shipCopy.LoadHold(key);
        shipCopy.Storage.propellers=1;
        shipCopy.SaveHold();
        shipCopy.LoadHold(key+"2");
        Check(shipCopy.Installed==0,"different world has no propellers");
        shipCopy.LoadHold(key);
        Check(shipCopy.Installed==1,"propellers survive reload");
        PlayerPrefs.DeleteKey(key+".cargo");
        Destroy(shipCopy.gameObject);
        // Exercise catalog extensions, catches and one-time claims using a transient profile.
        profile.Load(null);
        profile.SetDevLevel(50);
        profile.EquipSuit(profile.Catalog.suits.Last().id);
        motor.SetNetworkState(true,false,0);
        var diverTide=Read(session,"local");
        var events=OceanEvents.Load();
        var tideRandom=UnityEngine.Random.state;
        UnityEngine.Random.InitState(4451);
        var emptyGuide=new FirstDive();
        emptyGuide.Tick(true,profile,pack,profile.GetComponent<PlayerVitals>(),surveySchool,motor.View,
            UnityEngine.InputSystem.Key.E,UnityEngine.InputSystem.Key.J);
        var localBuoys=(PassageBuoys)Read(emptyGuide,"buoys");
        var savedEye=cam.transform.position;
        var seaForBuoys=OceanRenderer.Active;
        // Look from a later shelf even with no route or matching suit selected.
        foreach(int level in new[]{1,8,26})
        {
            float x=hull.position.x;
            var stop=new Vector3(x,seaForBuoys.Settings.waterLevel,Seafloor.ShelfCenter(seaForBuoys.FloorSeed,level,x));
            cam.transform.position=stop+Vector3.up*2;
            Check(profile.Destination==0 && localBuoys.Chart(cam,boat,seaForBuoys,0)==1,
                "one nearby buoy without a destination "+level);
            cam.transform.position=stop+Vector3.down*37;
            Check(localBuoys.Chart(cam,boat,seaForBuoys,0)==0,"no distant underwater beacons "+level);
            cam.transform.position=stop-Vector3.forward*52+Vector3.up*2;
            Check(localBuoys.Chart(cam,boat,seaForBuoys,0)==1,"early buoy sighting from the deck "+level);
            Check(localBuoys.Chart(cam,boat,seaForBuoys,level)==1,"one buoy with an active route "+level);
            cam.transform.position=stop-Vector3.forward*65;
            Check(localBuoys.Chart(cam,boat,seaForBuoys,level)==0,"no distant route buoys "+level);
        }
        cam.transform.position=savedEye;
        Check(PassageBuoys.ModelOpacity(64)==0 && PassageBuoys.ModelOpacity(56)==.5f &&
            PassageBuoys.ModelOpacity(48)==1,"early surface buoy fade");
        Check(PassageBuoys.ModelOpacity(36,10)==0 && PassageBuoys.ModelOpacity(30,10)==.5f &&
            PassageBuoys.ModelOpacity(24,10)==1,"short underwater buoy fade");
        emptyGuide.Dispose();
        var finds=Resources.Load<GameObject>("Tides/Relics").GetComponentsInChildren<MeshFilter>().ToDictionary(x=>x.name,x=>x.sharedMesh);
        foreach(string name in new[]{"Freight","Cask","Wreckage","Geode","Colony"})
        {
            var near=finds[name];
            var far=finds[name+"Far"];
            Check(far.GetIndexCount(0)*3<near.GetIndexCount(0),"reduced distant geometry "+name);
            foreach(var mesh in new[]{near,far})
            {
                Check(mesh.subMeshCount==1 && mesh.bounds.size.y>.45f && mesh.bounds.size.y<2 &&
                    mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color) &&
                    mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent) &&
                    mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0),"event art "+mesh.name);
            }
        }
        foreach(string map in new[]{"Pigment","Relief","Surface"})
            Check(Resources.Load<Texture2D>("Discoveries/"+map)!=null,"event texture "+map);
        foreach(string name in new[]{"Plume","Salvage"})
            Check(Resources.Load<Shader>("Tides/"+name).isSupported,"event shader "+name);
        // Capture all five with the runtime material, away from earlier submissions this frame.
        using(var showcase=new TideVisual())
        {
            var origin=hull.position+new Vector3(0,-37,-81);
            var material=(Material)Read(showcase,"paint");
            material.SetColor("_Tint",new Color(.47f,.91f,1));
            var properties=new MaterialPropertyBlock();
            var render=new RenderParams(material){matProps=properties};
            void Show(string model,float x,float z,float yaw)
            {
                properties.SetVector("_Find",new Vector4(model=="Colony"?1:0,model=="Geode"?1:0,1,0));
                var matrix=Matrix4x4.TRS(origin+new Vector3(x,0,z),Quaternion.Euler(0,yaw,0),Vector3.one);
                Graphics.RenderMesh(render,finds[model],0,matrix);
            }
            Show("Freight",-1.25f,1.27f,195);
            Show("Cask",-1.65f,-1.08f,17);
            Show("Wreckage",-.09f,-.94f,192);
            Show("Geode",1.45f,1.12f,8);
            Show("Colony",1.46f,-.94f,201);
            Picture("TidalFinds",hull.InverseTransformPoint(origin+new Vector3(0,4.7f,-8)),hull.InverseTransformPoint(origin+Vector3.up*.51f),22);
        }
        Write(session,"migration",default(Migration));
        ((IDictionary)Read(session,"returns")).Clear();
        var tidePool=(int)Read(surveySchool,"tideOffset");
        foreach(var def in events.entries)
        {
            bool ran=false;
            for(int attempt=0;attempt<18 && !ran;attempt++)
            {
                float tx=60+19*attempt;
                int layer=def.giant?1:5;
                var pos=new Vector3(tx,0,Shelf(layer,tx));
                pos.y=def.giant?-6.4f:Seafloor.Height(pos)+6;
                surveyEye.SetPositionAndRotation(pos,Quaternion.Euler(0,attempt*29,0));
                profile.GetComponent<PlayerVitals>().ApplyNetworkState(100,-pos.y);
                Write(session,"checkMigration",0f);
                ran=(bool)Call(session,"BeginTide",def,diverTide,Time.time-4);
            }
            Check(ran,"start event "+def.id);
            if(!ran) continue;
            var sample=(OceanEvent)Read(session,"tide");
            var echo=JsonUtility.FromJson<CoopState>(JsonUtility.ToJson(new CoopState{tide=sample})).tide;
            Check(echo.id==def.id && echo.sites.Length==def.nodes && echo.Active(Time.time) &&
                !(bool)Call(session,"BeginTide",def,diverTide,Time.time),"replication and exclusion "+def.id);
            if(def.giant) Check(!string.IsNullOrEmpty(((Migration)Read(session,"migration")).id),"giant sighting");
            Call(surveySchool,"Update");
            Check(surveySchool.CaptureFish().Count(x=>x.index>=tidePool && x.index<tidePool+24)==def.fish,"tide fish "+def.id);
            if(def.flow>0)
            {
                Check(sample.Current(sample.center,def).magnitude>.5f &&
                    sample.Current(sample.center+Vector3.right*(def.radius+2),def)==Vector3.zero &&
                    Vector3.Distance(sample.Site(0,def,Time.time),sample.Site(0,def,Time.time+1))>.1f,"current drift");
            }
            if(def.fish>0)
            {
                pack.ApplyNetworkSlots(System.Array.Empty<InventorySlot>(),-1);
                int xp=profile.TotalCaught;
                var live=surveySchool.CaptureFish().First(x=>x.index==tidePool);
                float depth=WaterHeightSampler.Sample(live.point).height-live.point.y;
                var ordinary=new FishCatch(surveySchool.SpeciesAt(tidePool),live.length,depth);
                bool landed=surveySchool.Catch(tidePool,pack);
                Check(landed && profile.TotalCaught==xp+1 && pack.Slots[0].Catches[0].price==Mathf.RoundToInt(ordinary.price*def.reward) &&
                    !surveySchool.Catch(tidePool,pack),"tide catch once at adjusted value "+def.id);
                pack.ApplyNetworkSlots(previousSlots,previousSlot);
            }
            using(var art=new TideVisual())
            {
                var target=def.nodes==0?sample.center:sample.Site(0,def,Time.time);
                var cameraSpot=target+new Vector3(1.88f,1.4f,-3.02f);
                art.Sample(sample,def,Time.time,cameraSpot);
                Picture("Tide"+def.id,hull.InverseTransformPoint(cameraSpot),hull.InverseTransformPoint(target),44);
            }
            if(def.coins>0)
            {
                var spot=sample.Site(0,def,Time.time);
                long money=profile.Balance;
                surveyEye.position=spot+Vector3.up*8;
                surveyEye.LookAt(spot);
                Call(session,"TryDiveAction",1,diverTide,sample.Token(0));
                surveyEye.position=spot+Vector3.up*1.75f;
                surveyEye.LookAt(spot);
                Call(session,"TryDiveAction",1,diverTide,sample.Token(0)+16);
                Check(profile.Balance==money,"remote or stale claim rejected "+def.id);
                for(int tries=0;tries<2;tries++)Call(session,"TryDiveAction",1,diverTide,sample.Token(0));
                Check(profile.Balance==money+def.Value(sample.band) && !((OceanEvent)Read(session,"tide")).Available(0),"one payout "+def.id);
            }
            sample.start=Time.time-sample.seconds-1;
            Write(session,"tide",sample);
            Call(session,"SimulateTides");
            Check(((OceanEvent)Read(session,"tide")).serial==0 &&
                ((IDictionary)Read(session,"tideCooldown")).Contains(def.id) &&
                !surveySchool.CaptureFish().Any(x=>x.index>=tidePool && x.index<tidePool+24),"cleanup "+def.id);
            Write(session,"migration",default(Migration));
        }
        // Drive the production scheduler without relying on the current weather or the system clock.
        var savedWeather=OceanRenderer.Active.WeatherStart;
        OceanRenderer.Active.WeatherStart=OceanRenderer.Active.WaveTime;
        var testCatalog=OceanEvents.Load();
        var run=testCatalog.Find("run");
        run.probability=1;
        testCatalog.entries=new[]{run};
        Write(session,"tides",testCatalog);
        peers[77]=peer;
        surveyEye.SetPositionAndRotation(new Vector3(47,-6,Shelf(1,47)),Quaternion.identity);
        profile.GetComponent<PlayerVitals>().ApplyNetworkState(100,6);
        Write(session,"nextTide",0f);
        Call(session,"SimulateTides");
        Check(((OceanEvent)Read(session,"tide")).serial==0,"cooldown prevents repeat");
        ((IDictionary)Read(session,"tideCooldown")).Clear();
        Write(session,"nextTide",0f);
        Call(session,"SimulateTides");
        Check(((OceanEvent)Read(session,"tide")).id=="run","host clock schedules eligible school");
        Write(session,"tides",events);
        Write(session,"tide",default(OceanEvent));
        surveySchool.SetTide(default,null);
        OceanRenderer.Active.WeatherStart=savedWeather;
        peers.Remove(77);
        UnityEngine.Random.state=tideRandom;
        surveyEye.SetPositionAndRotation(originalEye,originalView);
        profile.Load(null);
        TestCrews(session,profile,surveySchool);
        Debug.Log("FLEET DONE "+checks+" checks, "+fails+" failed.");
        EditorApplication.Exit(fails==0?0:1);
    }
}
#endif

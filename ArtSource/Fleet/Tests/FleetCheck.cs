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
    // Add -marigold to FleetCheck.Run to replay the Ship's Teeth collision.
    const int MarigoldSeed=-619020383;
    static bool MarigoldReplay=>System.Environment.GetCommandLineArgs().Contains("-marigold");
    public static void RunRejoin()
    {
        SessionState.SetBool("fleetRejoin",true);
        Run();
    }

    public static void RunCrews()
    {
        SessionState.SetBool("crewsOnly",true);
        Run();
    }

    public static void Run()
    {
        // Let the editor finish initializing its search indexes before switching scenes.
        if (Application.isBatchMode)
            EditorApplication.delayCall += () => EditorApplication.delayCall += OpenTestScene;
        else OpenTestScene();
    }
    static void OpenTestScene()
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
        int probe=Mathf.Max(1,System.Guid.NewGuid().GetHashCode()&0x3fffffff);
        // Positive IDs exercise the saved local host path. Stay outside every player slot.
        DiveDisplay.SaveSlot=SessionState.GetBool("fleetRejoin",false) ? 1000000+probe : -probe;
        if(MarigoldReplay)
            PlayerPrefs.SetInt(DiveDisplay.SlotKey(DiveDisplay.SaveSlot)+".shelfSeed",MarigoldSeed);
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
    System.Action holdScores;
    void Update()
    {
        if(++tick>3700)EditorApplication.Exit(3);
        // Run after the session polls Tab and before a yielded layout check resumes.
        holdScores?.Invoke();
    }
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

    sealed class TestPipe : IRelayPipe
    {
        public System.Action<System.ArraySegment<byte>> NetReceive { get; set; }
        public TestPipe peer;
        public bool lose;
        public int Ping()=>36;
        public void Dispose() => NetReceive=null;
        public void SendNet(System.ArraySegment<byte> bytes,bool unreliable)
        {
            if(lose && unreliable){lose=false;return;}
            peer.NetReceive?.Invoke(bytes);
        }
    }

    IEnumerator CheckNetcode(CoopSession session)
    {
        Debug.Log("FLEET NGO starting");
        // Independent of scene waves, inject a choppy cross-swell at three
        // render rates. The long hull must suppress it without any unstable tilt.
        float previousHeight=0;
        foreach(int fps in new[]{30,60,144})
        {
            var response=new HullSwell();
            float y=0, peak=0;
            var up=Vector3.up;
            for(int n=0;n<fps*6;n++)
            {
                float now=n/(float)fps;
                response.Follow(ref y,ref up, .18f*Mathf.Sin(now*23)+.23f*Mathf.Sin(now*1.1f),
                    new Vector3(.3f*Mathf.Cos(now*18),1,.06f),.55f,2.1f,1f/fps);
                peak=Mathf.Max(peak,Vector3.Angle(Vector3.up,up));
            }
            Check(peak<2.3f && Mathf.Abs(y)<.3f && (fps==30 || Mathf.Abs(previousHeight-y)<.015f),
                "stable large hull response at "+fps+" fps");
            previousHeight=y;
        }
        // NGO and the transport schedule on real elapsed time. Rendering a
        // fixed capture frame in a few milliseconds would advance boat physics
        // several times faster than the packet clock.
        Time.captureDeltaTime=0;
        session.enabled=false;
        var upstream=new TestPipe();
        var downstream=new TestPipe { peer=upstream };
        upstream.peer=downstream;
        var server=SteamLobbyManager.StartSession(session);
        Check(server && server.Net.IsHost,"NGO host");
        if(!server)yield break;
        server.AddPeer(2,downstream);
        // Give the second NetworkManager a distinct scene hull. Keep its
        // session inactive to avoid another scene bootstrap or Steam account.
        var guestRoot=new GameObject("Guest binding");
        guestRoot.SetActive(false);
        var remoteSession=guestRoot.AddComponent<CoopSession>();
        Write(remoteSession,"primary",Read(session,"secondary"));
        var guestBoat=remoteSession.SharedHull(0).GetComponent<BoatPrefab>();
        guestBoat.GetComponent<BoatController>().SetSimulation(false,0);
        var guest=SteamLobbyManager.StartSession(remoteSession,upstream);
        Check(guest && guest.Net.IsClient,"NGO guest");
        if(!guest){server.StopSession();yield break;}
        for(int n=0;n<100 && !guest.Player;n++)yield return null;
        Check(guest.Player && guest.Player.IsOwner && server.IsReady(2) && server.PeerId(guest.Net.LocalClientId)==2,
            "NGO transport handshake, mapping and local player");
        if(guest.Player)
        {
            var p=((IDictionary)Read(session,"peers"))[2];
            var diver=Read(p,"Diver");
            var m=(BoatTestPlayer)diver.GetType().GetProperty("Motor",F).GetValue(diver);
            m.Replica=true;
            var origin=m.PhysicsPoint;
            var pose=new ClientAuthPlayerController.Frame {
                sequence=1, point=origin+Vector3.right*.25f,revision=m.BoardingRevision };
            Check(pose.Valid,"owner pose");
            var view=new DirectView();
            var packet=new byte[DirectView.Size];
            DirectView.Pack(packet,pose);
            view.Receive(new System.ArraySegment<byte>(packet));
            var shared=new DiverPose {health=1,boardingRevision=pose.revision};
            Check(view.Sample(shared,null,origin,out var sample) && sample.point==pose.point &&
                !view.Sample(shared,null,origin+Vector3.up*50,out _),"direct visual stream and distance guard");
            upstream.lose=true;
            guest.Player.SendPose(pose);
            yield return new WaitForSecondsRealtime(.05f);
            guest.Player.SendPose(pose);
            for(int n=0;n<6;n++)yield return null;
            Check((m.PhysicsPoint-pose.point).sqrMagnitude<.001f && (int)Read(p,"Acknowledged")==2,
                "owner resumes on next pose after loss");
            session.AcceptOwnerPose(2,new ClientAuthPlayerController.Frame{sequence=1,revision=m.BoardingRevision,point=origin});
            Check((m.PhysicsPoint-pose.point).sqrMagnitude<.001f,"old pose ignored");
            float expireAt=Time.unscaledTime+.21f;
            while(Time.unscaledTime<expireAt)yield return null;
            Check(!view.Sample(shared,null,origin,out _),"expired direct pose falls back to snapshot");
            pose.point.x=float.NaN;
            Check(!pose.Valid,"reject non-finite owner frame");
            pose.sequence=3;pose.point=origin+Vector3.forward*500;
            session.AcceptOwnerPose(2,pose);
            Check(m.BoardingRevision!=pose.revision,"out-of-budget correction");
            var boat=session.SharedHull(0).GetComponent<BoatPrefab>();
            // Reproduce a completed dismount from the water with no climbing sample.
            var guestProfile=m.GetComponent<FishingProfile>();
            int oldGuide=guestProfile.Guide;
            guestProfile.ReceiveGuide(63);
            // The race fixture leaves the diver on a private boat. This transport
            // fixture runs co-op again, so seat 1 is back on the primary hull.
            var crewHull=session.SharedHull(0);
            guestProfile.AssignVessel(boat);
            var localDeck=new Vector3(.21f,.1f,0);
            m.SetNetworkState(true,false,0);
            m.AcceptReplicaPose(crewHull.position+crewHull.rotation*new Vector3(1.2f,-.65f,0),Vector3.zero,0,null);
            session.AcceptOwnerPose(2,new ClientAuthPlayerController.Frame {
                sequence=4,revision=m.BoardingRevision,point=localDeck,
                flags=ClientAuthPlayerController.Riding|ClientAuthPlayerController.Grounded });
            Check((int)Read(p,"Acknowledged")==4 && m.OnDeck && guestProfile.NextLesson==FishingProfile.Lesson.Sell,
                $"guest landing without climb frame · ack={Read(p,"Acknowledged")} seat={Read(p,"Seat")} grounded={m.OnDeck} remote={m.RemoteAvatar} bits={guestProfile.Guide}");
            guestProfile.ReceiveGuide(oldGuide);
            var otherHull=session.SharedHull(1);

            m.SetNetworkState(true,false,0);
            m.AcceptReplicaPose(otherHull.position+otherHull.rotation*new Vector3(1.2f,-.65f,0),Vector3.zero,0,null);
            Write(p,"OwnerDistance",3f);
            var guestLanding=new ClientAuthPlayerController.Frame {
                sequence=5,revision=m.BoardingRevision,point=localDeck,visitSlot=2,
                flags=ClientAuthPlayerController.Riding|ClientAuthPlayerController.Grounded };
            session.AcceptOwnerPose(2,guestLanding);
            Check((int)Read(p,"Acknowledged")!=5,"co-op rejects other decks");
            // The rejected co-op pose invalidates the old motion revision.
            guestLanding.revision=m.BoardingRevision;
            DirectView.Pack(packet,guestLanding);
            view.Receive(new System.ArraySegment<byte>(packet));
            var visitor=new DiverPose{health=1,onDeck=true,visitSlot=2,boardingRevision=m.BoardingRevision};
            Check(view.Sample(visitor,otherHull,otherHull.position+otherHull.rotation*localDeck,out var aboard) &&
                (aboard.point-otherHull.position-otherHull.rotation*localDeck).sqrMagnitude<.001f,"direct visitor follows other hull");
            visitor.visitSlot=0;
            Check(!view.Sample(visitor,otherHull,m.PhysicsPoint,out _),"ignore visitor sample on home hull");
            m.SetNetworkState(false,true,0);
            m.AcceptReplicaPose(crewHull.position+crewHull.rotation*localDeck,Vector3.zero,0,crewHull);
            boat.Underway=guestBoat.Underway=true;
            boat.AllAboard=guestBoat.AllAboard=true;
            boat.Uncrewed=guestBoat.Uncrewed=false;
            boat.AnchorDown=guestBoat.AnchorDown=0;
            boat.WinchDirection=guestBoat.WinchDirection=0;
            var motor=boat.GetComponent<BoatController>();
            motor.SetSimulation(true,0);
            float startZ=session.SharedHull(0).position.z;
            server.HandOver(0,2);
            yield return new WaitForSecondsRealtime(.65f);
            var unit=server.Vehicles[0];
            Check(unit && !motor.enabled && unit.Driver==2 && unit.OwnerClientId==guest.Net.LocalClientId &&
                guest.Net.SpawnManager.SpawnedObjects.TryGetValue(unit.NetworkObjectId,out var remote) && remote.IsOwner,
                "vehicle ownership and server suspension");
            Debug.Log($"FLEET drive host {startZ} to {session.SharedHull(0).position.z}, guest {remoteSession.SharedHull(0).position.z}, speed {guestBoat.GetComponent<BoatController>().TransitSpeed} driver {guest.Vehicles[0]?.Driver} local {guest.Vehicles[0]?.Driving} last {Read(unit,"last")} underway {guestBoat.Underway} bell {guestBoat.Bell.Out} crew {guestBoat.AllAboard}");
            Check(guest.Vehicles[0] && guest.Vehicles[0].Driving && (int)Read(unit,"last")>1 &&
                session.SharedHull(0).position.z>startZ,"owner simulated, host interpolated moving hull");
            Check(!DynamicOwnershipInteractable.Allowed(origin,origin+Vector3.forward*200,Quaternion.identity,0,20,2) &&
                !DynamicOwnershipInteractable.Allowed(origin,origin,default,0,20,2),"bad vehicle updates");
            server.RemovePeer(2);
            Check(unit && unit.Driver==0 && motor.enabled,"vehicle reclaimed on disconnect");
        }
        guest.StopSession();
        server.StopSession();
        Destroy(guestRoot);
        yield return null;
        Debug.Log("FLEET NGO finished");
    }

    static void Departure(BoatPrefab ship,bool leaving)
    {
        if(BoatPrefab.AnchorsEnabled)ship.WinchDirection=leaving?-1:0;
        else ship.Underway=leaving;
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
        void Join(int id,int key)
        {
            Call(session,"HandleInput",id,new CoopInput{type="join",version=version,nickname="QA"+key},"fleet-qa-"+key);
            if(!roster.Contains(id))return;
            var peer=roster[id];
            var diver=Read(peer,"Diver");
            var profile=(FishingProfile)diver.GetType().GetProperty("Profile",F).GetValue(diver);
            if(!profile.AtHarbor)return;
            int slot=modeRace()?(int)Read(peer,"Seat"):0;
            Call(session,"LeavePier",Call(session,"CrewFor",slot));
            Call(session,"SetSail",peer);
            Physics.SyncTransforms();
        }
        bool modeRace()=>(bool)session.GetType().GetProperty("Race",F).GetValue(session);
        Check(roster.Count==1 && main.Divers==1 && Read(session,"secondary")==null,"solo");
        for(int id=2;id<=6;id++)
        {
            Join(id,id);
            Check(roster.Count==id && main.Divers==id,"roster "+id);
            Check(Read(session,"secondary")==null,"single launch "+id);
            Check(main.HullCost(2)==Mathf.CeilToInt(baseHull*(100+15*(id-1))/100f) && main.Cost(1,host.Cargo)==personal,"only shared costs "+id);
            var swimmers = (IList)Read(school,"school");
            Check(swimmers.Count>baseFish,"fish growth "+id);
            for (int n = baseFish; n < swimmers.Count; n++)
                Check((float)Read(swimmers[n],"orbit") > 0, "new multiplayer swimmer has a valid orbit");
            baseFish=swimmers.Count;
            if(id==4)
            {
                Call(session,"UpdateCrews");
                Call(session,"PublishWorld");
                var packet=SteamWorld.Encode(wire.last);
                var state=SteamWorld.Decode(packet,packet.Length);
                Check(!state.twoBoats && state.divers.Length==4 && state.divers.All(d=>d.crew==0),
                    "four-player round trip on one vessel");
            }
        }
        float launchX=spareBoat.transform.position.x;
        var spawnPoints=new System.Collections.Generic.List<Vector3>{main.PlayerSpawns[0].position};
        Check((float)session.GetType().GetProperty("HuntRate",F).GetValue(session)==2,"scaled hunts");
        for(int id=2;id<=6;id++)
        {
            var diver=Read(roster[id],"Diver");
            var p=(FishingProfile)diver.GetType().GetProperty("Profile",F).GetValue(diver);
            int expectedSeat=id-1;
            Check((int)Read(roster[id],"Seat")==expectedSeat,"balanced berth "+id);
            var target=main;
            Check(p.Boat==target && (Transform)Read(p,"sellingStation")==target.transform.Find("FishMarket"),"crew stores "+id);
            Check(spawnPoints.All(pos=>Vector3.Distance(pos,p.transform.position)>.6f),"distinct berth "+id);
            spawnPoints.Add(p.transform.position);
            Check(p.Cargo!=host.Cargo && p.Cargo!=target.Storage,"personal cargo "+id);
        }
        var partner=Read(roster[5],"Diver");
        var diverProfile=(FishingProfile)partner.GetType().GetProperty("Profile",F).GetValue(partner);
        var diverPack=diverProfile.GetComponent<PlayerInventory>();
        diverProfile.SetExpedition(new ExpeditionProgress{knife=2,spear=3,airLeaf=4,shadeBud=3});
        Call(diverProfile,"Save");
        diverPack.ReconcileWeapons(2,3,false);
        var guestMotor=diverProfile.GetComponent<BoatTestPlayer>();
        guestMotor.SetNetworkState(false,true,0);
        guestMotor.RestoreMotion(diverProfile.StationPoint(Station.Storage),Vector3.zero,0,1,1,diverProfile.Boat.GetComponent<Rigidbody>());
        var forgeOrder=new CoopInput{type="craft",slot=1,revision=(int)Read(roster[5],"Revision"),cargoRevision=diverProfile.Cargo.revision};
        Call(session,"HandleInput",5,forgeOrder,"fleet-qa-5");
        Call(session,"HandleInput",5,forgeOrder,"fleet-qa-5");
        Check(diverProfile.Crafted(1) && diverProfile.Expedition.spear==3 && diverProfile.Expedition.shadeBud==0 &&
            !host.Crafted(1) && diverPack.Slots.Count(s=>!s.IsEmpty && s.Item.Weapon==2)==1,"guest forge is personal and replay safe");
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
        main.AnchorDown=BoatPrefab.AnchorsEnabled ? 1 : 0;
        main.WinchDirection=0;
        main.Underway=false;
        void PlaceAtBerth(int id,BoatPrefab vessel,int berth)
        {
            var person=Read(roster[id],"Diver");
            var motor=(BoatTestPlayer)person.GetType().GetProperty("Motor",F).GetValue(person);
            motor.Board(vessel.PlayerSpawns[berth]);
            motor.SetNetworkState(false,true,0);
            var vitals=motor.GetComponent<PlayerVitals>();
            vitals.ApplyNetworkState(vitals.MaximumOxygen,0);
            motor.GetComponent<PlayerHealth>().Revive();
        }
        Physics.SyncTransforms();
        void CrossDeck(int id,BoatPrefab home,BoatPrefab visit)
        {
            var person=Read(roster[id],"Diver");
            var m=(BoatTestPlayer)person.GetType().GetProperty("Motor",F).GetValue(person);
            PlaceAtBerth(id,visit,0);
            m.SetNetworkState(true,false,0);
            m.transform.position=visit.transform.TransformPoint(new Vector3(1.5f,-.8f,0));
            Check(!m.GetComponent<DiveInteraction>().AtHomeRail(),"other rail is not a home rescue "+id);
            m.GetComponent<DiveInteraction>().Climb();
            Check(m.VisitingDeck && m.Climbing && m.GetComponent<FishingProfile>().Boat==home,"climb other deck "+id);
            PlaceAtBerth(id,visit,0);
            m.AcceptReplicaPose(m.transform.position,Vector3.zero,0,visit.GetComponent<Rigidbody>());
            var data=SteamWorld.Encode((WorldState)Call(session,"CaptureWorld"));
            var rider=SteamWorld.Decode(data,data.Length).divers.Single(d=>d.id==id);
            Check(rider.onDeck && rider.visiting && rider.crew==id-1 && rider.Deck!=rider.crew,"visiting rider "+id);
            PlaceAtBerth(id,home,(int)Read(roster[id],"Seat")%3);
        }
        // A free cooperative berth must not enable invitations, even via a direct input.
        Call(session,"HandleInput",2,new CoopInput{type="boatInvite",slot=3},"fleet-qa-2");
        var invites=(IDictionary)Read(session,"boatInvitations");
        Check(invites.Count==0 && (int)Read(roster[3],"Seat")==2,"no boat invitations outside competition");
        Physics.SyncTransforms();
        PlaceAtBerth(4,main,0);
        PlaceAtBerth(6,main,2);
        var ocean=OceanRenderer.Active;
        Check(ocean.BirdClearance(main.transform.position,Time.time)>main.transform.position.y+3,
            "bird clears player rig");
        for (int side=-1;side<=1;side+=2)
        {
            for(int block=-3;block<=3;block++)
            {
                if (!PassingFleet.TryPassage(ocean,block,side,Time.time,1000,800,out var firstTraffic) ||
                    !PassingFleet.TryPassage(ocean,block+1,side,Time.time,1000,800,out var nextTraffic)) continue;
                Check(Mathf.Abs(firstTraffic.point.x-nextTraffic.point.x)>20,"NPC tracks separated");
                Check(ocean.BirdClearance(firstTraffic.point,Time.time)>ocean.Settings.waterLevel+10,
                    "bird clearance over NPC ship");
            }
        }
        FishingProfile CrewProfile(int id)
        {
            var diver=Read(roster[id],"Diver");
            return (FishingProfile)diver.GetType().GetProperty("Profile",F).GetValue(diver);
        }
        foreach(int id in roster.Keys)CrewProfile(id).EquipSuit(null);
        var purchaser=CrewProfile(4);
        purchaser.SetAdminBalance(12000);
        purchaser.SetDiveOptions(0,false,12);
        var customer=purchaser.GetComponent<BoatTestPlayer>();
        customer.RestoreMotion(purchaser.StationPoint(Station.Gear),Vector3.zero,0,1,1,main.GetComponent<Rigidbody>());
        customer.SetNetworkState(false,true,0);
        long fund=host.Balance;
        var suitOrder=new CoopInput{type="suit",slot=2,revision=(int)Read(roster[4],"Revision"),cargoRevision=purchaser.Cargo.revision};
        Call(session,"HandleInput",4,suitOrder,"fleet-qa-4");
        Call(session,"HandleInput",4,suitOrder,"fleet-qa-4");
        Check(roster.Keys.Cast<int>().All(id=>CrewProfile(id).Suit.tier==2) && host.Balance==fund &&
            purchaser.Balance==12000-purchaser.Catalog.suits[1].price,"one guest suit charge upgrades all");
        Join(8,5);
        Check(CrewProfile(8).Suit.tier==host.Suit.tier,"late player gets suit");
        Check(roster.Count==6 && (int)Read(roster[8],"Seat")==4,"reclaim empty seat");
        var returning=Read(roster[8],"Diver");
        var restored=(PlayerInventory)returning.GetType().GetProperty("Inventory",F).GetValue(returning);
        Check(restored.EquippedWeapon==2 && restored.SelectedIndex==0 && restored.Slots[2].Item?.Weapon==1 &&
            restored.Slots.Count(s=>!s.IsEmpty && s.Item.Weapon!=0)==2,"guest hotbar persists once on reconnect");
        Call(session,"SimulateTools");
        Call(session,"UpdateCrews");
        Check(roster.Count==6 && Read(session,"secondary")==null,"one crew");
        {
            var mock=inactive.gameObject.AddComponent<SteamDiveLobby>();
            mock.Mode=SteamDiveLobby.Voyage.Cooperative;
            Write(mock,"<Hosting>k__BackingField",true);
            Write(session,"steam",mock);
            string key="FleetCheck."+System.Guid.NewGuid().ToString("N");
            Write(session,"storyKey",key);
            var script=JsonUtility.FromJson<CoopSession.SignalScript>(Resources.Load<TextAsset>("LastSignal/Script").text);
            var book=new CoopSession.Journal();
            book.completed.Add("intro");
            var scene=script.scenes[1];
            Write(session,"screenplay",script);
            Write(session,"journal",book);
            Write(session,"chapterIndex",1);
            int guide=purchaser.Guide;
            purchaser.ReceiveGuide(1024);
            string suit=purchaser.Suit.id;
            host.EquipSuit(host.Catalog.suits.Single(s=>s.tier==scene.tier).id);
            purchaser.EquipSuit(host.Suit.id);
            PlaceAtBerth(4,main,0);
            customer.RestoreMotion(customer.transform.position,Vector3.zero,0,0,1,main.GetComponent<Rigidbody>());
            void Intent(int slot,int rev)=>Call(session,"HandleInput",4,new CoopInput{type="signal",specimen=1,slot=slot,revision=rev},"fleet-qa-4");
            var originalId=(int)Read(session,"myId");
            var storyPacket=new CoopState { type="expedition",feedback=JsonUtility.ToJson(
                new CoopSession.ExpeditionState { book=book, watching=true, revision=1 }) };
            foreach(var otherVoyage in new[]{SteamDiveLobby.Voyage.Cooperative,SteamDiveLobby.Voyage.Competitive,SteamDiveLobby.Voyage.Legacy})
            {
                mock.Mode=otherVoyage;
                Check(!(bool)typeof(CoopSession).GetProperty("ExpeditionMode",F).GetValue(session),
                    otherVoyage+" excludes story prompts and screenings");
                Intent(-1,0);
                Check(book.tuned=="" && (int)Read(session,"signalRevision")==0,otherVoyage+" ignores deck radio input");
                Write(mock,"<Hosting>k__BackingField",false);
                Write(session,"myId",4);
                Call(session,"Receive",storyPacket);
                Check(!(bool)Read(session,"guestScreen") && (int)Read(session,"signalRevision")==0,
                    otherVoyage+" ignores a story playback packet");
                Write(session,"myId",originalId);
                Write(mock,"<Hosting>k__BackingField",true);
            }
            mock.Mode=SteamDiveLobby.Voyage.Story;
            Intent(-1,0);
            Check(book.tuned==scene.id,$"guest tunes on deck {purchaser.OnDeck} learning {purchaser.Learning} tier {purchaser.Suit.tier}");
            var previousLook=customer.View.localRotation;
            for(int step=0;step<=2;step++)
            {
                Call(session,"PlotRoute");
                var mark=(Vector3)Read(session,"signalMark");
                var vitals=purchaser.GetComponent<PlayerVitals>();
                customer.RestoreMotion(mark-Vector3.forward*1.6f-Vector3.up*1.55f,Vector3.zero,0,1,1,null);
                customer.SetNetworkState(true,false,0);
                vitals.ApplyNetworkState(vitals.MaximumOxygen,5);
                customer.View.rotation=Quaternion.LookRotation(customer.View.position-mark);
                Intent(step,step+1);
                Check((int)Read(session,"signalRevision")==step+1,"guest must face target "+step);
                customer.View.rotation=Quaternion.LookRotation(mark-customer.View.position);
                Intent(step,step+1);
                Intent(step,step+1);
                Check((int)Read(session,"signalRevision")==step+2,$"one guest receipt {step} eye={customer.View.position} mark={mark} submerged={vitals.HeadUnderwater} accessible={purchaser.CanReach(mark)} obstructed={school.Obstructed(customer.View,mark-customer.View.position)}");
                Call(session,"PlotRoute");
                var record=JsonUtility.FromJson<CoopSession.ExpeditionState>(JsonUtility.ToJson(Call(session,"CrewRecord",8)));
                Check(record.crew==6 && record.book.Found(scene)==Mathf.Min(step+1,2) &&
                    (record.book.recovered==scene.id)==(step==2),"late crew evidence "+step);
            }
            customer.View.localRotation=previousLook;
            PlaceAtBerth(4,main,0);
            customer.RestoreMotion(customer.transform.position,Vector3.zero,0,0,1,main.GetComponent<Rigidbody>());
            Intent(-2,4);
            var view=(CoopSession.ExpeditionState)Call(session,"CrewRecord",4);
            Check(view.ready==1 && view.mine && !view.watching,"one diver cannot force playback");
            Intent(-4,4);
            Check(((CoopSession.ExpeditionState)Call(session,"CrewRecord",4)).ready==0,"cancel crew screening");
            Write(mock,"<Hosting>k__BackingField",false);
            view.watching=true;
            view.seconds=12.5f;
            view.paused=true;
            Call(session,"ReceiveSignal",JsonUtility.FromJson<CoopSession.ExpeditionState>(JsonUtility.ToJson(view)));
            Check((float)Read(session,"remoteSeconds")==12.5f && (bool)Read(session,"cinemaPaused") &&
                (bool)Read(session,"guestScreen"),"join paused screening");
            view.watching=false;
            view.book.completed.Add(scene.id);
            view.book.recovered=view.book.tuned="";
            view.revision++;
            Call(session,"ReceiveSignal",view);
            Check((int)Read(session,"chapterIndex")==2 && !(bool)Read(session,"guestScreen"),"shared next chapter");
            Call(session,"ClearTransmission");
            Write(session,"steam",null);
            Write(session,"storyKey",null);
            Write(session,"screenplay",null);
            Write(session,"journal",null);
            Write(session,"chapterIndex",-1);
            Write(session,"signalRevision",0);
            purchaser.ReceiveGuide(guide);
            purchaser.EquipSuit(suit);
            host.EquipSuit(suit);
            PlayerPrefs.DeleteKey(key+".signal");
            DestroyImmediate(mock);
        }
        var observers=school.OnlineObservers;
        school.OnlineObservers=new Transform[]{main.transform};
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
        int quote=main.Storage.revision;
        int charge=main.Cost(3);
        foreach(int id in new[]{4,6})
        {
            var diver=Read(roster[id],"Diver");
            var p=(FishingProfile)diver.GetType().GetProperty("Profile",F).GetValue(diver);
            p.Load(null);
            p.SetAdminBalance(50000);
            var motor=p.GetComponent<BoatTestPlayer>();
            motor.RestoreMotion(main.transform.TransformPoint(.48f,.113f,-1.88f),Vector3.zero,0,1,1,main.GetComponent<Rigidbody>());
            motor.SetNetworkState(false,true,0);
            Check(p.Near(Station.Gear),"shared deck shop "+id);
            var order=new CoopInput{type="pump",slot=3,quotePlayers=6,boatRevision=quote,
                revision=(int)Read(roster[id],"Revision"),cargoRevision=p.Cargo.revision};
            Call(session,"HandleInput",id,order,"fleet-qa-"+id);
            Check(p.Balance==50000-(id==4?charge:0),"simultaneous shared order "+id);
        }
        Check(main.Storage.revision==quote+1 && main.Level(3)==1,"one charge on correct boat");
        int sharedCost=main.DrivePrice;
        var participant=Read(roster[4],"Diver");
        var buyer=(FishingProfile)participant.GetType().GetProperty("Profile",F).GetValue(participant);
        long gold=buyer.Balance;
        var driveOrder=new CoopInput {type="propeller",slot=0,quotePlayers=6,boatRevision=main.Storage.revision,
            revision=(int)Read(roster[4],"Revision"),cargoRevision=buyer.Cargo.revision};
        Call(session,"HandleInput",4,driveOrder,"fleet-qa-4");
        Call(session,"HandleInput",4,driveOrder,"fleet-qa-4");
        Check(main.Installed==1 && buyer.Balance==gold-sharedCost,"one shared propeller per crew");
        main.AnchorDown=.1f;

        Call(session,"LateUpdate");
        Call(session,"PublishWorld");
        var snapshot=wire.last;
        Check(snapshot.fish.All(f => WorldState.ValidPoint(f.point)), "multiplayer fish positions are finite");
        var encoded=SteamWorld.Encode(snapshot);
        var decoded=SteamWorld.Decode(encoded,encoded.Length);
        var invalid=SteamWorld.Decode(encoded,encoded.Length);
        invalid.dive.shark=new Vector3(float.NaN,0,0);
        bool rejectedBounds=false;
        try
        {
            var packet=SteamWorld.Encode(invalid);
            SteamWorld.Decode(packet,packet.Length);
        }
        catch(System.IO.InvalidDataException){rejectedBounds=true;}
        Check(rejectedBounds,"non-finite predator position rejected before rendering");
        foreach (var corrupt in new System.Action<CoopState>[] {
            s => s.boatPoint = Vector3.forward * 1e15f,
            s => s.boatRotation = new Quaternion(0, 0, 0, 0),
            s => s.bellDepth = float.PositiveInfinity,
            s => s.anchorDown = float.NaN,
            s => s.fish = new[] { new FishSchool.FishPose { point = new Vector3(float.NaN, 0, 0), length = .5f } },
            s => s.fish = new[] { new FishSchool.FishPose { length = 1e12f } },
            s => s.drops = new[] { new FishSchool.DropPose { species = "", length = 1e12f, rotation = Quaternion.identity } }
        })
        {
            invalid = SteamWorld.Decode(encoded, encoded.Length);
            corrupt(invalid);
            Check(!invalid.HasValidGeometry(), "invalid world geometry rejected on JSON path");
            rejectedBounds = false;
            try
            {
                var packet = SteamWorld.Encode(invalid);
                SteamWorld.Decode(packet, packet.Length);
            }
            catch (System.IO.InvalidDataException) { rejectedBounds = true; }
            Check(rejectedBounds, "invalid world geometry rejected on binary path");
        }
        var compressed=SteamWorld.Pack(encoded);
        Debug.Log("FLEET compressed "+encoded.Length+" to "+compressed.Length);
        var unpacked=SteamWorld.Decode(compressed,compressed.Length);
        Check(compressed.Length<encoded.Length && unpacked.snapshotId==decoded.snapshotId &&
            SteamWorld.Encode(unpacked).SequenceEqual(SteamWorld.Encode(decoded)),"compressed snapshot equivalence");
        Check(decoded.divers.Any(p=>p.id==8 && p.heldItem==ItemDefinition.SpearId && p.armament==2 && p.forgeMask==2),"guest spear pose in Steam packet");
        Check(!snapshot.twoBoats && snapshot.divers.All(d=>d.crew==0) && snapshot.anchorDown==.1f,"one anchor pose");
        Check(!wire.raw.Contains("\"cargo\"") && !wire.raw.Contains("\"slots\"") && !wire.raw.Contains("\"balance\"") &&
            !wire.raw.Contains("\"fishLedger\""),"public packet excludes all private fields");
        Debug.Log("FLEET SIX "+wire.raw.Length+" JSON "+SteamWorld.Encode(snapshot).Length+" Steam");
        foreach(var hunter in new[]{CoopSession.Hunter.Mimic,CoopSession.Hunter.Listener,
            CoopSession.Hunter.Dynamo,CoopSession.Hunter.Sentry,CoopSession.Hunter.Lure})
        {
            decoded.dive.hunter=hunter;
            var packet=SteamWorld.Encode(decoded);
            Check(SteamWorld.Decode(packet,packet.Length).dive.hunter==hunter,"Steam hunter "+hunter);
        }
        var probe=SteamWorld.Decode(encoded,encoded.Length);
        probe.guardians=new[]{new GuardianPose{index=6,phase=GuardianAttack.Thrash,victim=2,progress=.432f,grip=Vector3.back*10,position=Vector3.back*12,forward=Vector3.right}};
        probe.divers[2].alarm=255;
        probe.divers[2].lunarBite=true;
        probe.twoBoats=true;
        probe.second=new VesselState{boatRotation=Quaternion.identity,anchorDown=1};
        probe.additionalBoats=2;
        probe.third=new VesselState{boatPoint=Vector3.forward*230,boatRotation=Quaternion.identity,anchorDown=.29f};
        probe.fourth=new VesselState{boatPoint=Vector3.right*126,boatRotation=Quaternion.identity,anchorDown=.51f};
        probe.divers[2].crew=2;
        probe.divers[3].crew=3;
        var fourBytes=SteamWorld.Encode(probe);
        var four=SteamWorld.Decode(fourBytes,fourBytes.Length);
        Check(four.guardians.Length==1 && four.guardians[0].position==Vector3.back*12 &&
            four.guardians[0].index==6 && four.guardians[0].phase==GuardianAttack.Thrash && four.guardians[0].victim==2 && four.guardians[0].progress==.432f && four.guardians[0].grip==Vector3.back*10 && four.divers[2].alarm==255,"Steam legend state");
        Check(four.divers[2].lunarBite && !four.divers[3].lunarBite,"Steam nip only cues the bitten diver");
        Check(four.LastBoat==3 && four.divers[2].crew==2 && four.divers[3].crew==3 &&
            four.third.anchorDown==.29f && four.fourth.anchorDown==.51f && four.third.boatPoint.z==230 &&
            four.fourth.boatPoint.x==126,"four independent Steam vessels");
        Debug.Log("FLEET FOUR "+fourBytes.Length+" bytes");
        probe.additionalBoats=4;
        probe.fifth=new VesselState{boatPoint=Vector3.left*40,boatRotation=Quaternion.identity};
        probe.sixth=new VesselState{boatPoint=Vector3.right*60,boatRotation=Quaternion.identity};
        for(int seat=0;seat<6;seat++)probe.divers[seat].crew=seat;
        probe.climate=4+8+32;
        probe.visitor=2;
        probe.visitCenter=new Vector3(8,-29,45);
        probe.guardians=new[]{new GuardianPose{index=(byte)LegendHunt.All.Length,phase=1,position=probe.visitCenter,forward=Vector3.right}};
        probe.breaches=new[]{
            new BreachOrder{target=5,species=1,impact=84},
            new BreachOrder{target=-20,traffic=true,trip=4,impact=85}
        };
        probe.bird=new Swoop{id=-81,point=Vector3.left*47,contact=45};
        var sixBytes=SteamWorld.Encode(probe);
        var six=SteamWorld.Decode(sixBytes,sixBytes.Length);
        Check(six.climate==44 && six.visitor==2 && six.visitCenter==probe.visitCenter &&
            six.guardians[0].index==LegendHunt.All.Length && six.breaches.Length==2 &&
            six.breaches[0].target==5 && six.breaches[0].species==1 && six.breaches[1].target==-20 &&
            six.breaches[1].traffic && six.breaches[1].trip==4,"admin effects round trip in six-player Steam world");
        Check(six.bird.id==-81 && six.bird.contact==45 && six.LastBoat==5 && six.divers.Select(d=>d.crew).SequenceEqual(Enumerable.Range(0,6)) &&
            six.fifth.boatPoint.x==-40 && six.sixth.boatPoint.x==60,"six independent Steam vessels");
        Call(session,"HandleInput",4,new CoopInput{type="pump",slot=3,quotePlayers=5},"fleet-qa-4");
        Check(wire.last.type=="purchase_feedback" && wire.last.feedback=="Your crew or gear changed. Check the new price.","stale quote rejected");
        long beforeGift=buyer.Balance;
        int oldLevel=buyer.Level, oldCaught=buyer.TotalCaught;
        long hostBefore=host.Balance;
        Call(session,"HandleInput",4,new CoopInput{type="dev.grantCash",slot=4,rescueTarget=4,specimen=43},"fleet-qa-4");
        Check(buyer.Balance==beforeGift,"unauthenticated admin command ignored");
        int priorSuit=buyer.Suit.tier,priorHouse=buyer.Harbor.Tier,priorTitles=buyer.Harbor.adminTitles;long priorRelics=buyer.Relics;
        foreach(var command in new[]{"suitTier","houseTier","relicGrant","titleGrant"})
            Call(session,"HandleInput",4,new CoopInput{type="dev."+command,slot=4,specimen=3,joinCode="3"},"fleet-qa-4");
        Check(buyer.Suit.tier==priorSuit && buyer.Harbor.Tier==priorHouse && buyer.Harbor.adminTitles==priorTitles && buyer.Relics==priorRelics,"all targeted grants reject unauthenticated requests");
        Call(session,"GrantDiver",4,43,false);
        Call(session,"GrantDiver",4,2,true);
        Check(buyer.Balance==beforeGift+43 && buyer.Level==oldLevel+2 && buyer.TotalCaught==oldCaught &&
            host.Balance==hostBefore,"remote gifts additive and private");
        Call(session,"GrantDiver",4,-1,false);
        Call(session,"GrantDiver",4,9999,true);
        Call(session,"GrantDiver",999,1,true);
        Check(buyer.Balance==beforeGift+43 && buyer.Level==oldLevel+2,"invalid and stale grants ignored");
        foreach(int id in new[]{2,8}) Call(session,"RemovePeer",id);
        Check(roster.Count==4 && Read(session,"secondary")==null,"keep shared deck after two departures");
        foreach(int id in new[]{3,4,6}) Call(session,"RemovePeer",id);
        Check(main.Divers==1 && main.HullCost(2)==baseHull,"restore solo prices");
        Call(session,"Receive",wire.fourth);
        Call(session,"Receive",snapshot);
        Check(host.Boat==main && ((IDictionary)Read(session,"avatars")).Count==5,"shared guest");
        var pose=snapshot.divers.Single(d=>d.id==4);
        Check(Vector3.Distance(host.transform.position,pose.point)<1 && main.Divers==6,"guest reconciliation");
        // Real boat templates and assignments without opening Steam or contacting any accounts.
        var mode=inactive.gameObject.AddComponent<SteamDiveLobby>();
        Write(session,"steam",mode);
        var priorActions=Read(session,"actions");
        var priorGraphics=Read(session,"graphics");
        // Pause now also lays out the shade and the page containing the actions.
        // Exercise the same UXML hierarchy rather than detached controls.
        var priorPause=Read(session,"pauseRoot");
        var pauseTree=Resources.Load<VisualTreeAsset>("LanternWatch").CloneTree();
        var pauseActions=pauseTree.Q("home");
        Write(session,"pauseRoot",pauseTree);
        Write(session,"actions",pauseActions);
        Write(session,"graphics",pauseTree.Q("graphics"));
        foreach (SteamDiveLobby.Voyage voyage in System.Enum.GetValues(typeof(SteamDiveLobby.Voyage)))
        {
            mode.Mode=voyage;
            Check(mode.Limit==6,"six-player Steam limit "+voyage);
            Call(session,"ShowPauseHome");
            bool competitive=voyage==SteamDiveLobby.Voyage.Competitive;
            Check(pauseActions.Children().OfType<Button>().Any(b=>b.text.StartsWith("Boat Invitations"))==competitive,
                "boat invitation menu visibility "+voyage);
            if(!competitive)
            {
                Call(session,"Receive",new CoopState{type="boatInvite",guide=123,feedback="QA"});
                Check((int)Read(session,"receivedBoatToken")==0,"ignore out-of-mode boat invitation "+voyage);
            }
        }
        Write(session,"actions",priorActions);
        Write(session,"graphics",priorGraphics);
        Write(session,"pauseRoot",priorPause);
        mode.Mode=SteamDiveLobby.Voyage.Competitive;
        Write(session,"extraTemplate",spareBoat);
        Write(session,"current",Read(session,"primary"));
        host.AssignVessel(main);
        version=(int)session.GetType().GetProperty("Version",F).GetValue(session);
        for(int id=2;id<=6;id++)Join(id,100+id);
        Call(session,"UpdateCrews");
        var ships=new[]{main,(BoatPrefab)Read(Read(session,"secondary"),"boat"),(BoatPrefab)Read(Read(session,"third"),"boat"),(BoatPrefab)Read(Read(session,"fourth"),"boat"),(BoatPrefab)Read(Read(session,"fifth"),"boat"),(BoatPrefab)Read(Read(session,"sixth"),"boat")};
        var lanes=new[]{0f,20f,-20f,40f,-40f,60f};
        for(int i=1;i<ships.Length;i++)
        {
            var pos=ships[i].transform.position;
            Check(Mathf.Abs(pos.x-launchX-lanes[i])<.01f && Seafloor.ShelfIndex(OceanRenderer.Active.FloorSeed,pos.x,pos.z)==0,
                "nearby race lane on starter shelf "+i);
        }
        Check(mode.Limit==6 && ships.Distinct().Count()==6 && ships.All(b=>b.gameObject.activeInHierarchy && b.Divers==1),"competition six single-owner hulls");
        for(int id=2;id<=6;id++)
        {
            var unit=Read(roster[id],"Diver");
            var account=(FishingProfile)unit.GetType().GetProperty("Profile",F).GetValue(unit);
            Check(account.Boat==ships[id-1] && account.Boat.Storage!=main.Storage && account.Boat.AtRest,"isolated guest boat "+id);
        }
        Physics.SyncTransforms();
        Check(ocean.BirdClearance(ships[1].transform.position,Time.time)>ships[1].transform.position.y+3,"bird clears race rig");
        var rival=CrewProfile(2);
        int initialRank=CrewProfile(3).Suit.tier;
        rival.EquipSuit(rival.Catalog.suits[4].id);
        rival.SuitPurchased();
        Check(CrewProfile(3).Suit.tier==initialRank,"race suits stay personal");
        var visitorMotor=rival.GetComponent<BoatTestPlayer>();
        visitorMotor.Replica=true;
        var hull6=ships[5].GetComponent<Rigidbody>();
        var landing=new Vector3(.18f,.16f,.1f);
        visitorMotor.SetNetworkState(true,false,0);
        visitorMotor.AcceptReplicaPose(hull6.position+Vector3.right*1.2f,Vector3.zero,0,null);
        Write(roster[2],"OwnerDistance",3f);
        int ack=(int)Read(roster[2],"Acknowledged");
        var landingFrame=new ClientAuthPlayerController.Frame {
            sequence=ack+1, revision=visitorMotor.BoardingRevision, point=landing, visitSlot=6,
            flags=ClientAuthPlayerController.Riding|ClientAuthPlayerController.Grounded };
        session.AcceptOwnerPose(2,landingFrame);
        Check(visitorMotor.VisitSlot==6 && visitorMotor.DeckFrame==hull6.transform,"owner boards sixth race boat");
        Departure(ships[5],true);
        Call(session,"ReturnVisitors");
        landingFrame.sequence++;
        session.AcceptOwnerPose(2,landingFrame);
        Check(!visitorMotor.VisitingDeck && visitorMotor.BoardingRevision!=landingFrame.revision &&
            Vector3.Distance(visitorMotor.PhysicsPoint,ships[1].PlayerSpawns[0].position)<.3f,"reject stale ride after departure");
        Departure(ships[5],false);
        visitorMotor.Replica=false;
        CrossDeck(2,ships[1],ships[5]);
        CrossDeck(4,ships[3],ships[2]);
        PlaceAtBerth(2,ships[1],0);
        PlaceAtBerth(4,ships[3],0);
        Call(session,"HandleInput",4,new CoopInput{type="boatInvite",slot=2},"fleet-qa-104");
        Check(invites.Contains(2),"competitive boat invitation recorded");
        if(invites.Contains(2))
        {
            int token=(int)Read(invites[2],"token");
            Call(session,"HandleInput",2,new CoopInput{type="boatAccept",revision=token+1},"fleet-qa-102");
            Check(invites.Contains(2),"reject forged invite response");
            Call(session,"HandleInput",2,new CoopInput{type="boatAccept",revision=token},"fleet-qa-102");
            var guest=Read(roster[2],"Diver");
            var profile=(FishingProfile)guest.GetType().GetProperty("Profile",F).GetValue(guest);
            var motor=(BoatTestPlayer)guest.GetType().GetProperty("Motor",F).GetValue(guest);
            Check(!invites.Contains(2) && profile.Boat==ships[1] && (int)Read(roster[2],"Seat")==1 &&
                Vector3.Distance(motor.PhysicsPoint,ships[3].PlayerSpawns[1].position)<2,
                "competitive visitor boards and keeps their own boat");
            Departure(ships[3],true);
            Call(session,"ReturnVisitors");
            Check(!motor.VisitingDeck && Vector3.Distance(motor.PhysicsPoint,ships[1].PlayerSpawns[0].position)<.3f,
                "departure returns visiting player");
            Departure(ships[3],false);
            PlaceAtBerth(2,ships[1],0);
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
                names.Count==24 && names.Any(label=>label.text=="QA106") && names.Any(label=>label.text=="QA102") && names.Any(label=>label.text=="QA104") &&
                board.Q("race-teams").ClassListContains("hidden")!=teams,"standings goal and rows "+win);
        }
        table.Show(score,true,false);
        Check(board.ClassListContains("hidden") && !hud.Q("race-hint").ClassListContains("hidden"),"standings release Tab");
        table.Show(score,false,true);
        Check(board.ClassListContains("hidden") && hud.Q("race-hint").ClassListContains("hidden"),"standings hidden for menus");
        TestAdmin(session,ships);
        Write(session,"steam",null);
    }

    void TestAdmin(CoopSession session,BoatPrefab[] ships)
    {
        var ocean=OceanRenderer.Active;
        for(int viewer=0;viewer<6;viewer++)
        {
            string field=new[]{"primary","secondary","third","fourth","fifth","sixth"}[viewer];
            Write(session,"current",Read(session,field));
            Call(session,"RegisterViews");
            for(int target=0;target<6;target++)
                Check(ocean.BreachHull(target)==ships[target],"breach for hull "+target+" viewed from "+viewer);
        }
        Write(session,"current",Read(session,"primary"));
        Call(session,"RegisterViews");
        ocean.Breaches=null;
        for(int i=0;i<6;i++) Call(session,"BreachBoat",i%2,i,null);
        Call(session,"BreachBoat",1,5,null);
        Call(session,"BreachBoat",1,6,null);
        Call(session,"BreachBoat",0,1,"-42");
        var original=ships[5].transform.position;
        // A sunlit spire can rise directly under the patrol centre on a random world.
        // Check the refusal there and exercise the sixth boat in open water as well.
        var kraken=GuardianPatrol.Shapes[(int)Legend.Kraken];
        float clearance=kraken.below+kraken.above+1;
        for(int candidate=0;candidate<12;candidate++)
        {
            float x=80+candidate*32;
            ships[5].transform.position=new Vector3(x,0,Seafloor.ShelfCenter(ocean.FloorSeed,6,x));
            var center=ships[5].transform.position+ships[5].transform.forward*10;
            if(ocean.Settings.waterLevel-DeepWater.Surface(center)>=clearance)break;
            Check(((string)Call(session,"PatrolBoat",1,5)).StartsWith("Too shallow"),"Kraken cannot spawn on a spire");
        }
        var patrolResult=(string)Call(session,"PatrolBoat",1,5);
        var visit=(LegendGrounds[])Read(session,"grounds");
        Check(visit.Length==LegendHunt.All.Length+1 && visit.Last().hunt.kind==Legend.Kraken &&
            Mathf.Abs(visit.Last().center.x-ships[5].transform.position.x)<11,"submerged Kraken patrol sent to sixth boat "+patrolResult+" seed "+ocean.FloorSeed);
        ships[5].transform.position=original;
        Call(session,"SetVisitor",(byte)0,Vector3.zero);
        Check(ocean.Breaches?.Length==6 && ocean.Breaches[5].target==5 && ocean.Breaches[5].species==1,
            "independent breaches reject duplicate, invalid and stale boat targets");
        for(int i=0;i<6;i++) ocean.Breaches[i].impact=ocean.WaveTime-6;
        Check(ocean.ActiveBreaches().Length==0,"expire breaches");
        for(int i=0;i<5;i++)
        {
            Call(session,"ApplyWeather",i);
            Call(session,"SimulateWeather");
            Check(ocean.GaleCountdown<0 && ocean.Front==i,"admin weather front "+i);
        }
        Call(session,"ApplyWeather",5);
        Check(ocean.GaleCountdown>0,"stop storm");
        for(int season=0;season<4;season++)
        {
            Call(session,"ApplyWeather",season+8);
            Check(ocean.Climate.season==season,"force season "+season);
        }
        Call(session,"ApplyWeather",6);
        Call(session,"ApplyWeather",12);
        Check(ocean.Climate.winter==1 && ocean.Climate.mist==1 && OceanRenderer.BloodMoon,"foggy winter blood moon");
        Call(session,"ApplyWeather",7);
        Check(ocean.Climate.mist==0 && OceanRenderer.BloodMoon,"independent fog");
        Call(session,"ApplyWeather",13);
        Check(!OceanRenderer.BloodMoon,"stop moon");
        Call(session,"ApplyWeather",14);
        Check(ocean.ClimateOverrides==0,"restore climate");

        var ui=new VisualElement();
        var root=FindAnyObjectByType<UIDocument>().rootVisualElement;
        root.Add(ui);
        var env=new VisualElement(); var crew=new VisualElement(); var spawn=new VisualElement(); var boats=new VisualElement();
        ui.Add(env); ui.Add(crew); ui.Add(spawn); ui.Add(boats);
        Call(session,"OceanTools",env,crew,spawn,boats);
        Check(env.Q<DropdownField>().choices.Count==15 && boats.Q<DropdownField>().choices.Count>=6,"admin weather and fleet choices");
        var menus=spawn.Query<DropdownField>().ToList();
        var category=menus[1]; var options=menus[2];
        var search=spawn.Q<TextField>();
        search.value="Kraken";
        Check(options.choices.Any(n=>n.Contains("Kraken")),"global guardian search");
        category.index=0;
        Check(options.choices.Count==10,"all ten hunter choices");
        search.value="mermaid";
        Check(options.choices.Count==1 && options.value.Contains("Siren"),"mermaid search");
        for(int i=1;i<6;i++)
        {
            category.index=i;
            Debug.Log("FLEET ADMIN "+category.value+" "+spawn.Query<Label>().ToList().FirstOrDefault(l=>l.text.Contains(" of "))?.text);
            Check(options.enabledSelf && options.choices.Count<=12 && options.value!="No matches","available spawns "+category.value);
        }
        ui.RemoveFromHierarchy();
        var hunter=(CoopSession.DiveState)Read(session,"dive");
        hunter.phase=CoopSession.Hunt.Away;
        string reply=(string)Call(session,"SpawnAt",2,"dev.hunter",(int)CoopSession.Hunter.Siren,null);
        Check(hunter.hunter==CoopSession.Hunter.Siren && hunter.target==2 && hunter.phase==CoopSession.Hunt.Circle,
            "siren summon near remote without storm "+reply);
        Call(session,"SwimPredator");
        Check(hunter.phase==CoopSession.Hunt.Circle,"summoned siren waits off deck");
        Call(session,"Retreat",Vector3.down);
        Check(!(bool)Read(session,"forcedHunt"),"hunt restores normal restrictions");
        var sites=ocean.HuntingGrounds;
        for(int i=0;i<LegendHunt.All.Length;i++)
        {
            var at=new Vector3(42,-21,Seafloor.ShelfCenter(ocean.FloorSeed,4,42));
            Call(session,"SetVisitor",(byte)(i+1),at);
            Call(session,"AdvanceGuardian",LegendHunt.All.Length,Time.time,.016f);
            var visiting=((GuardianPose[])Call(session,"GuardianSnapshot")).Last();
            Check(visiting.index==LegendHunt.All.Length && float.IsFinite(visiting.position.sqrMagnitude) &&
                ocean.HuntingGrounds==sites && sites.Length==LegendHunt.All.Length,"visiting guardian separate from quests "+i);
        }
        Call(session,"SetVisitor",(byte)0,Vector3.zero);
        Check(((LegendGrounds[])Read(session,"grounds")).Length==sites.Length,"dismiss visiting guardian");
    }

    void TestMilestones(FishingProfile p)
    {
        var tracker = new FirstDive();
        Check(!tracker.SkipHeld(true,1.99f) && !tracker.SkipHeld(false,.1f) && !tracker.SkipHeld(true,.2f),"skip cancellation");
        Check(tracker.SkipHeld(true,1.81f) && !tracker.SkipHeld(true,.2f),"two second skip fires once");
        string qa = "test."+System.Guid.NewGuid().ToString("N");
        string prefix = DiveDisplay.SlotKey(DiveDisplay.SaveSlot)+".profile."+qa;
        p.Load(qa);
        Check(p.Learning && p.Guide==0,"new guide");
        p.Boat.AnchorDown = BoatPrefab.AnchorsEnabled ? 1 : 0;
        Call(p,"TrackDive");
        Check(!p.Unseen(FishingProfile.Lesson.Anchor),"already stopped");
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
    }

    void TestGuide(FishingProfile p)
    {
        TestMilestones(p);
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
        Check(root.Query<Button>().ToList().Any(b=>b.text=="Restart First Dive"),"tutorial settings");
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

    void CheckPouch(FishingProfile profile)
    {
        var bag=profile.GetComponent<PlayerInventory>();
        var health=profile.GetComponent<PlayerHealth>();
        var old=bag.Slots.ToArray();
        int selected=bag.SelectedIndex, balance=checked((int)profile.Balance);
        profile.SetAdminBalance(25000);
        var net=bag.StarterDefinitions.First(x=>x.IsNet);
        var starter=bag.StarterDefinitions.First(x=>x.ItemId=="first_aid_kit");
        var pack=new[]{new InventorySlot(starter,2),new InventorySlot(net,1),new InventorySlot(ItemDefinition.Food(1),1)};
        bag.ApplyNetworkSlots(pack,1);
        for(int tier=0;tier<4;tier++)
        {
            Check(profile.CargoAction("field",tier) && profile.CargoAction("field",10+tier),"buy two kits "+tier);
            var slot=bag.Slots.Take(3).FirstOrDefault(x=>x.Item && x.Item.KitTier==tier);
            Check(slot!=null && slot.Quantity==2 && slot.Item.Icon && slot.Item.HasModel &&
                bag.NetEquipped && bag.Slots.Any(s=>s.Item==starter && s.Quantity==2),"starter and purchased kit coexist "+tier);
            if(slot==null)break;
            var index=bag.Slots.ToList().IndexOf(slot);
            var bar=(System.Array)Read(bag.HUD,"quick");
            var cell=bar.GetValue(index);
            Check(((Image)Read(cell,"icon")).sprite==slot.Item.Icon &&
                ((Label)Read(cell,"stack")).text=="×2","hotbar displays tier and count "+tier);
            bag.ToggleSlot(index);
            Check(!bag.UseSelectedItem() && profile.Kits==2,"no kit wasted at full HP");
            health.ApplyDamage(57);
            Write(profile,"kitReadyAt",0f);
            Check(bag.UseSelectedItem() && health.CurrentHealth==43+FishingProfile.Recovery[tier] &&
                bag.SelectedSlot?.Quantity==1 && profile.Kits==1 && !profile.HealKit(health),"selected tier heals once "+tier);
            int bagIndex=bag.Slots.Count;
            bag.SwapSlots(index,bagIndex);
            bag.ReconcileKits(profile);
            Check(bag.SelectedIndex==bagIndex && bag.SelectedSlot?.Item?.KitTier==tier,
                "kit stays in manually assigned inventory slot");
            bag.ApplyNetworkSlots(pack,1);
            bag.ReconcileKits(profile);
            bag.ReconcileKits(profile);
            Check(bag.Slots.Count(x=>x.Item && x.Item.KitTier==tier)==1 && bag.Slots.Take(3).Any(x=>x.Item && x.Item.KitTier==tier),
                "restore missing kit once");
            var lost=bag.TakeCarriedItems();
            Check(!lost.Any(x=>x.Item.KitTier>=0) && bag.Slots.Any(x=>x.Item && x.Item.KitTier==tier),
                "pouch survives death without dropping duplicates");
            bag.ApplyNetworkSlots(pack,1);
            bag.ReconcileKits(profile);
            Write(profile,"kitReadyAt",0f);
            Check(profile.HealKit(health) && profile.Kits==0 && !bag.Slots.Any(x=>x.Item && x.Item.KitTier>=0),"H consumes visible kit");
            health.RestoreHealth(100);
        }
        bag.ApplyNetworkSlots(pack,1);
        Check(profile.CargoAction("field",0) && profile.CargoAction("field",3) &&
            bag.Slots.Take(3).Count(s=>s.Item && s.Item.KitTier>=0)==2 && bag.NetEquipped,
            "two separate kit tiers and a net on one full bar");
        health.ApplyDamage(65);
        int elite=bag.Slots.ToList().FindIndex(s=>s.Item && s.Item.KitTier==3);
        bag.ToggleSlot(elite);
        Write(profile,"kitReadyAt",0f);
        Check(bag.UseSelectedItem() && health.CurrentHealth==85 && profile.FieldRank(0)==1 &&
              profile.FieldRank(3)==0,"click consumes equipped tier");
        Write(profile,"kitReadyAt",0f);
        Check(profile.HealKit(health) && health.CurrentHealth==95 && profile.Kits==0,"H consumes remaining tier");
        health.RestoreHealth(100);
        bag.ApplyNetworkSlots(new[]{pack[0],new InventorySlot(null,0,System.Array.Empty<FishCatch>()),pack[1]},-1);
        bag.CycleHotbar(-1);Check(bag.SelectedIndex==2,"wheel up starts at last item");
        bag.CycleHotbar(1);Check(bag.SelectedIndex==0,"wheel wraps");
        bag.CycleHotbar(1);Check(bag.SelectedIndex==1 && bag.SelectedSlot.IsEmpty,"wheel selects empty middle slot");
        bag.CycleHotbar(1);Check(bag.SelectedIndex==2,"wheel continues past empty slot");
        bag.CycleHotbar(-1);Check(bag.SelectedIndex==1,"wheel goes back through empty slot");
        bag.ApplyNetworkSlots(new[]{pack[0]},-1);
        bag.CycleHotbar(-1);Check(bag.SelectedIndex==2 && bag.SelectedSlot==null,"wheel selects an unallocated hotbar slot");
        int oldFoodCapacity=bag.FoodCapacity;
        bag.FoodCapacity=9;
        var bait=ItemDefinition.Food(1);
        var otherBait=ItemDefinition.Food(2);
        bag.ApplyNetworkSlots(new[]{new InventorySlot(bait,3),new InventorySlot(otherBait,1),new InventorySlot(bait,3)},2);
        Check(bag.SelectedIndex==2 && bag.SelectedSlot.Quantity==6 && bag.Slots[0].IsEmpty &&
            bag.Slots[1].Quantity==1 && bag.FoodCount==7,"legacy bait merges in selected slot without moving other bait");
        Check(bag.AddItem(bait,3)==1 && bag.SelectedSlot.Quantity==8 && bag.FoodCount==9,
            "bait stacks to owned total capacity without adding extra portions");
        Check(bag.Slots.Count(x=>!x.IsEmpty && x.Item==bait)==1,"identical bait remains one stack");
        bag.FoodCapacity=oldFoodCapacity;
        bag.ApplyNetworkSlots(old,selected);
        profile.SetAdminBalance(balance);
        Write(profile,"kitReadyAt",0f);
    }

    IEnumerator CheckSuitHints(FishingProfile profile,BoatTestPlayer motor)
    {
        var shop=profile.GetComponent<FishingHUD>();
        var boat=profile.Boat;
        profile.Load(null);
        profile.ReceiveGuide(1023 | (1 << (int)FishingProfile.Lesson.Ranks));
        profile.EquipSuit(profile.Catalog.suits[1].id);
        motor.RestoreMotion(profile.StationPoint(Station.Gear)+boat.transform.forward*.75f,Vector3.zero,0,1,1,boat.GetComponent<Rigidbody>());
        motor.SetNetworkState(false,true,0);
        motor.View.LookAt(profile.StationPoint(Station.Gear)+motor.View.position-motor.StationEye);
        CheckPouch(profile);
        shop.Show(true);
        var root=(VisualElement)Read(shop,"view");
        var menu=(LanternWatchMenu)Read(shop,"stationMenu");
        var settings=menu.GetComponent<UIDocument>().panelSettings;
        var rt=new RenderTexture(1280,720,24);
        rt.Create();
        settings.targetTexture=rt;
        Write(shop,"section",System.Enum.Parse(Read(shop,"section").GetType(),"Suits"));
        Write(shop,"page",1+profile.SuitIndex);
        Call(shop,"Refresh");
        for(int i=0;i<6;i++)yield return null;
        var hint=root.Q("hunt-hints").worldBound;
        var card=root.Q("suit-relic").worldBound;
        var requirements=root.Q("suit-requirements").worldBound;
        Check(shop.Open && hint.width>130 && card.Contains(hint.center) &&
            requirements.Contains(card.center) && requirements.yMin>=root.Q("description").worldBound.yMax &&
            requirements.yMax<=root.Q("purchase").worldBound.yMin &&
            root.Q("purchase").worldBound.yMax<=root.Q("pages").worldBound.yMin,
            $"suit requirements fit between stats and purchase {requirements} {card} {hint}");
        var originalRelics=profile.Relics;
        var originalLevel=profile.Level;
        var originalBalance=(int)profile.Balance;
        var nextSuit=profile.NextSuit;
        var hunt=profile.RelicHunt;
        long teeth=0;
        for(int i=0;i<hunt.required;i++)teeth|=hunt.Bit(i);
        profile.ReceiveRelics(teeth);
        profile.SetAdminBalance(nextSuit.price);
        profile.SetDevLevel(nextSuit.requiredLevel-1);
        Call(shop,"Refresh");
        Check(root.Q<Label>("relic-reason").text=="READY" &&
            root.Q<Label>("required-funds-status").text=="READY" &&
            root.Q<Label>("required-hull-status").text=="READY" &&
            root.Q<Label>("required-level-status").text=="MISSING" &&
            root.Q<Label>("required-level").text.Contains("catch") &&
            !root.Q<Button>("purchase").enabledSelf, "enough cash and relics but level explicitly blocks suit");
        for(int i=0;i<6;i++)yield return null;
        var prior=RenderTexture.active;
        RenderTexture.active=rt;
        var shot=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        shot.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
        File.WriteAllBytes("Logs/SuitRequirements.png",shot.EncodeToPNG());
        RenderTexture.active=prior;
        profile.SetDevLevel(nextSuit.requiredLevel);
        Call(shop,"Refresh");
        Check(root.Q<Label>("required-level-status").text=="READY" &&
            root.Q<Button>("purchase").enabledSelf, "all requirements met enables suit exactly as before");
        Write(shop,"page",profile.SuitIndex+2);
        Call(shop,"Refresh");
        Check(root.Q("required-previous-row").style.display.value==DisplayStyle.Flex &&
            root.Q<Label>("required-previous-status").text=="MISSING" &&
            !root.Q<Button>("purchase").enabledSelf &&
            root.Q("hunt-hints").style.display.value==DisplayStyle.None,
            "future suit shows previous-suit gate without allowing purchase or hints");
        Write(shop,"page",profile.SuitIndex);
        Call(shop,"Refresh");
        Check(root.Q("suit-requirements").style.display.value==DisplayStyle.None,
            "owned suit has no upgrade requirements");
        profile.ReceiveRelics(originalRelics);
        profile.SetAdminBalance(originalBalance);
        profile.SetDevLevel(originalLevel);
        Write(shop,"page",profile.SuitIndex+1);
        Call(shop,"Refresh");
        for(int i=0;i<6;i++)yield return null;
        RenderTexture.active=rt;
        shot.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
        File.WriteAllBytes("Logs/SuitHints.png",shot.EncodeToPNG());
        RenderTexture.active=prior;
        shop.Close();
        var priorKit=profile.Expedition;
        var kit=priorKit;
        kit.chartValue=20;
        kit.chartSeed=OceanRenderer.Active.FloorSeed;
        kit.chartPoint=motor.transform.position+new Vector3(28,-11,13);
        profile.SetExpedition(kit);
        shop.Show(false);
        Write(shop,"showingMap",true);
        Call(shop,"Refresh");
        for(int i=0;i<5;i++)yield return null;
        RenderTexture.active=rt;
        shot.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
        File.WriteAllBytes("Logs/TreasureMap.png",shot.EncodeToPNG());
        RenderTexture.active=prior;
        Write(shop,"showingMap",false);
        shop.Close();
        kit.airLeaf=2;
        kit.shadeBud=1;
        profile.SetExpedition(kit);
        var at=profile.StationPoint(Station.Storage);
        motor.RestoreMotion(at+boat.transform.forward*.75f,Vector3.zero,0,1,1,boat.GetComponent<Rigidbody>());
        // The deck updates the camera between layout frames. Keep the storage
        // sightline in the motor's yaw and pitch just like real mouse input.
        var aim=Quaternion.LookRotation(at-motor.StationEye).eulerAngles;
        motor.RestoreLook(Quaternion.Euler(0,aim.y,0),Mathf.DeltaAngle(0,aim.x));
        shop.Show(true);
        Write(shop,"section",System.Enum.Parse(Read(shop,"section").GetType(),"Brew"));
        Call(shop,"Refresh");
        for(int i=0;i<5;i++)yield return null;
        Check(shop.Open && (bool)Read(shop,"market") && profile.Focus==Station.Storage &&
            root.Query<Label>().ToList().Any(label=>label.text=="Second wind" && label.worldBound.height>0),
            $"brew list visible in storage, open={shop.Open}, station={profile.Focus}");
        RenderTexture.active=rt;
        shot.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
        File.WriteAllBytes("Logs/BoatBrews.png",shot.EncodeToPNG());
        RenderTexture.active=prior;
        kit.airLeaf=6;
        kit.shadeBud=5;
        kit.hoards=2;
        profile.SetExpedition(kit);
        foreach(string tab in new[]{"Craft","Treasures"})
        {
            Write(shop,"section",System.Enum.Parse(Read(shop,"section").GetType(),tab));
            Call(shop,"Refresh");
            for(int i=0;i<5;i++)yield return null;
            Check(root.Query<Label>().ToList().Any(label=>label.text==(tab=="Craft"?"Shadethorn knife":"Harvest ring") &&
                label.worldBound.height>0),"storage "+tab+" is visible");
            RenderTexture.active=rt;
            shot.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
            File.WriteAllBytes("Logs/Boat"+tab+".png",shot.EncodeToPNG());
            RenderTexture.active=prior;
        }
        profile.SetExpedition(priorKit);
        settings.targetTexture=null;
        Destroy(shot);
        Destroy(rt);
        shop.Close();
        profile.Load(null);
    }

    void TestTargetedGrants(FishingProfile profile)
    {
        string qa="test.admin."+System.Guid.NewGuid().ToString("N");
        string key=DiveDisplay.SlotKey(DiveDisplay.SaveSlot)+".profile."+qa;
        try
        {
            profile.Load(qa);
            long money=profile.Balance;
            int tank=profile.TankLevel;
            Check(profile.GrantDevSuit(3) && profile.Suit.tier==3 &&
                !profile.GrantDevSuit(2) && !profile.GrantDevSuit(999) && profile.TankLevel==tank &&
                profile.Balance==money,"targeted suit changes only requested higher tier");
            Check(profile.GrantDevRelics(-1,1)==0 && profile.GrantDevRelics(0,0)==0 &&
                profile.GrantDevRelics(0,2)==2 && profile.GrantDevRelics(0,5)==1 &&
                profile.GrantDevRelics(0,1)==0 && LegendHunt.All[0].Count(profile.Relics)==3 &&
                LegendHunt.All[1].Count(profile.Relics)==0,"targeted relic caps at its requirement");
            Check(profile.GrantDevTitle(3) && !profile.GrantDevTitle(3) && !profile.GrantDevTitle(999) &&
                profile.Harbor.AdminTitle(3) && !profile.Harbor.AdminTitle(4) && profile.Harbor.treasures==0 &&
                profile.Harbor.Progress(3,0,1)==0,"admin title award does not fabricate earned counters");
            Check(profile.GrantDevHouse(HousePlan.Get(3)) && profile.Harbor.Tier==3 &&
                !profile.GrantDevHouse(HousePlan.Get(2)) && !profile.GrantDevHouse(HousePlan.Get(99)) &&
                profile.Balance==money,"targeted house only upgrades and does not charge money");
            profile.Load(qa);
            Check(profile.Suit.tier==3 && profile.Harbor.Tier==3 && profile.Harbor.AdminTitle(3) &&
                LegendHunt.All[0].Count(profile.Relics)==3,"targeted grants persist separately across restart");
        }
        finally
        {
            profile.Load(null);
            PlayerPrefs.DeleteKey(key);
        }
    }
    IEnumerator CheckAdminLayout(CoopSession session)
    {
        var menu=LanternWatchMenu.Create(gameObject.scene,"LanternWatch",100,false,out var root);
        var settings=menu.GetComponent<UIDocument>().panelSettings;
        var rt=new RenderTexture(1280,720,24);
        rt.Create();
        settings.targetTexture=rt;
        var home=root.Q("home");
        var prior=Read(session,"actions");
        var target=(int)Read(session,"devTarget");
        Write(session,"devTarget",1);
        Write(session,"actions",home);
        home.parent.AddToClassList("admin-panel");
        home.style.marginTop=12;
        var feedback=new Label("Hunter nearby · Dive within 25 s to engage");
        feedback.AddToClassList("error");
        home.parent.Insert(home.parent.IndexOf(home),feedback);
        Call(session,"ShowDevTools");
        ((Label)Read(session,"devStats")).text="Lv 175    $167,025    Swim 1×    Storm 100%";
        ((Button)Read(session,"freezeButton")).text="Freeze clock";
        var pages=home.Query<VisualElement>(className:"dev-page").ToList();
        var tabs=home.Q(className:"dev-tabs");
        Check(pages.Count==8 && tabs.childCount==8 && pages[6].Q<DropdownField>("voyage-destination").choices.Count==Soundings.Count,"admin voyage covers current dive chart destinations");
        Check(!pages[6].Q<Button>("voyage-track").enabledSelf && !pages[6].Q<Button>("voyage-harbor").enabledSelf,
            "voyage shortcuts disabled without an authenticated admin panel");
        Check(pages[7].Q<DropdownField>("grant-relic").choices.Count==LegendHunt.All.Length &&
            pages[7].Q<DropdownField>("grant-title").choices.Count==HarborLog.titles.Length-1 &&
            !pages[7].Q<Button>("grant-confirm").enabledSelf && !pages[7].Q<DropdownField>("grant-suit").enabledInHierarchy,
            "targeted grant catalog and disabled confirmation without admin authorization");
        for(int tab=2;tab<pages.Count;tab++)
        {
            for(int i=0;i<pages.Count;i++)
            {
                pages[i].style.display=i==tab?DisplayStyle.Flex:DisplayStyle.None;
                tabs[i].EnableInClassList("selected",tab==i);
            }
            for(int i=0;i<4;i++) yield return null;
            var box=home.Q(className:"settings-card").worldBound;
            Check(box.yMax<root.worldBound.yMax && box.width>480 && pages[tab].worldBound.height>=249,
                "admin layout "+tab+" "+box);
            if(tab==6)Check(pages[tab].Query<Button>().ToList().All(b=>pages[tab].worldBound.Contains(b.worldBound.min) && pages[tab].worldBound.Contains(b.worldBound.max)) &&
                pages[tab].Q<Label>("voyage-status").text.Contains("Pelican"),"admin voyage snapshot and actions fit");
            if(tab==7)Check(pages[tab].Query<Button>().ToList().All(b=>pages[tab].worldBound.Contains(b.worldBound.min) && pages[tab].worldBound.Contains(b.worldBound.max)),"admin grants fit");
            var previous=RenderTexture.active;
            RenderTexture.active=rt;
            var tex=new Texture2D(640,720,TextureFormat.RGB24,false);
            tex.ReadPixels(new Rect(0,0,640,720),0,0);
            tex.Apply();
            File.WriteAllBytes("Logs/Admin"+tab+".png",tex.EncodeToPNG());
            RenderTexture.active=previous;
            Destroy(tex);
        }
        Write(session,"actions",prior);
        Write(session,"devTarget",target);
        foreach(var field in new[]{"devStats","godButton","airButton","freezeButton","resetConfirm"}) Write(session,field,null);
        settings.targetTexture=null;
        Destroy(rt);
        Destroy(menu.gameObject);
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
        inventory.ReconcileWeapons(1,1,false);
        inventory.SwapSlots(inventory.Slots.ToList().FindIndex(s=>s.Item?.Weapon==1),0);
        inventory.SwapSlots(inventory.Slots.ToList().FindIndex(s=>s.Item?.Weapon==2),2);
        if (inventory.SelectedIndex!=0) inventory.ToggleSlot(0);
        var rows=Enumerable.Range(1,4).Select(i=>$"Diver {i} \u00b7 $465 \u00b7 +$80 \u00b7 2 fish \u00b7 Rare \u00b7 $75 best \u00b7 80m \u00b7 0 lost \u00b7 Hull 2");
        var raceText="Earnings    /    Unlimited\nCoral   160        Tide   160\n"+string.Join("\n",rows.Select((line,i)=>(i%2==0?"Coral   ":"Tide   ")+line));
        ui.ShowStandings(raceText,true,true);
        bool trackHunt=false;
        holdScores=()=>ui.ShowStandings(raceText,!trackHunt,!trackHunt);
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
                Vector2 pin=FirstDive.MarkerPosition(new Vector3(.67f,.42f,5),viewport,out var arrow);
                Check((pin-Vector2.Scale(viewport,new Vector2(.67f,.58f))).sqrMagnitude<.0001f &&
                    arrow==Vector2.zero,"tutorial centered on projection "+size+" at "+tutorialScale);
                for(int corner=0;corner<4;corner++)
                {
                    Rect a=FirstDive.MarkerBar(pin,17,corner,false),b=FirstDive.MarkerBar(pin,17,corner,true);
                    var elbow=pin+new Vector2((corner&1)==0?-16:16,(corner&2)==0?-16:16);
                    Check(a.Contains(elbow) && b.Contains(elbow),"tutorial joined corner "+corner+" "+size+" at "+tutorialScale);
                }
                Vector2 off=FirstDive.MarkerPosition(new Vector3(2,.5f,1),viewport,out arrow);
                Check(arrow.x>.99f && Mathf.Abs(off.x-viewport.x+43)<.01f,"tutorial right arrow "+size);
                Vector2 behind=FirstDive.MarkerPosition(new Vector3(.5f,.5f,-1),viewport,out arrow);
                Check(arrow.y>.99f && behind.y<viewport.y-46,"directly behind arrow "+size);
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
            Debug.Log($"STANDINGS {size} {scores} held={ui.ViewingStandings} hud={hud.worldBound} field={field.worldBound}");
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
        holdScores=null;
        ui.ShowStandings(raceText,false,false);
        Check(!ui.ViewingStandings,"release Tab restores ordinary HUD");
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
        inventory.ReconcileWeapons(0,0,false);
        for(int i=0;i<3;i++) yield return null;
    }

    void CheckIceWake()
    {
        using var trail=new IceWake();
        var block=new MaterialPropertyBlock();
        var boats=Enumerable.Range(0,6).Select(_=>new object()).ToArray();
        Vector4 Hull(int i,float z)=>new Vector4(20*i,1.3f+i*.12f,z,z+6);
        Texture2D Stamp()
        {
            trail.Bind(block,32);
            return (Texture2D)block.GetTexture("_IceCrossings");
        }
        for(int i=0;i<6;i++)trail.Track(i,boats[i],Hull(i,-3),120);
        Check(Stamp().GetPixels().All(p=>p.g==0),"a new winter starts without lanes");
        for(int i=0;i<6;i++)
        {
            trail.Track(i,boats[i],Hull(i,-3),121);
            trail.Track(i,boats[i],Hull(i,5),122);
        }
        var marks=Stamp();
        for(int i=0;i<6;i++)
        {
            var start=marks.GetPixel(IceWake.Samples-6,i);
            var end=marks.GetPixel(9,i);
            Check(start.r==i*20 && start.b==-6 && start.a>121 && start.a<end.a &&
                end.b==9 && end.a==122 && marks.GetPixel(10,i).g==0 &&
                marks.GetPixel(IceWake.Samples-7,i).g==0,"bounded stern sweep, lane "+i);
        }
        trail.Track(0,boats[0],Hull(0,5),123);
        trail.Track(0,boats[0],Hull(0,105),123.04f);
        Check(Stamp().GetPixel(9,0).a==122 && marks.GetPixel(75,0).g==0,
            "mooring and teleport cannot refresh or extend old crossings");
        trail.Track(0,new object(),Hull(0,105),124);
        Check(Stamp().GetPixel(9,0).g==0 && marks.GetPixel(9,1).g>0,"hull replacement clears only its own trail");
    }

    void CheckSoundings(CoopSession session,BoatTestPlayer motor,FishingProfile p,Vector3 point)
    {
        var school=FindAnyObjectByType<FishSchool>();
        var local=Read(session,"local");
        var state=(CoopSession.DiveState)Read(session,"dive");
        var pack=motor.GetComponent<PlayerInventory>();
        var tank=motor.GetComponent<PlayerVitals>();
        var hp=motor.GetComponent<PlayerHealth>();
        var view=motor.View;
        string suit=p.Suit.id;
        int guide=p.Guide, net=p.NetLevel;
        var alarm=Read(local,"alarm");
        var concealed=Read(local,"concealed");
        var savedLamp=(p.LampLevel,p.VisionLevel,p.Optic,p.OpticOn);
        var health=hp.CurrentHealth;
        try
        {
            Write(local,"concealed",false);
            Write(local,"alarm",(byte)0);
            p.ReceiveGuide(1024);
            p.EquipSuit(p.Catalog.suits[1].id);
            p.SetOptics(2,0,1,false);
            p.SetTools(p.NetLimit,p.WeightLevel);
            hp.ApplyNetworkState(100);
            motor.RestoreMotion(new Vector3(point.x,p.SeaLevel-p.DepthLimit+3,point.z),Vector3.zero,0,1,1,null);
            motor.SetNetworkState(true,false,0);
            view.rotation=Quaternion.identity;
            tank.ApplyNetworkState(100,35);
            Physics.SyncTransforms();
            state.phase=CoopSession.Hunt.Away;
            Write(session,"listenAfter",0f);
            Call(session,"RequestSounding",1,local);
            Check(state.hunter==CoopSession.Hunter.Listener && state.phase==CoopSession.Hunt.Circle &&
                Vector3.Distance((Vector3)Read(session,"heardPoint"),view.position)<.01f && p.nextPing>Time.time,
                "manual pulse originates at the host eye");
            float ping=p.nextPing;
            for(int i=0;i<28;i++)Call(session,"SoundPursuit",.1f);
            Check(state.phase==CoopSession.Hunt.Retreat,"lights out and motionless defeats listening hunter");
            Call(session,"RequestSounding",1,local);
            Check(p.nextPing==ping && state.phase==CoopSession.Hunt.Retreat,"sonar cannot be spammed");
            void StartEnemy(CoopSession.Hunter hunter)
            {
                Call(session,"StartSoundHunter",1,local,hunter,view.position+view.forward*10);
            }
            p.ReceiveOptic(1,true);
            StartEnemy(CoopSession.Hunter.Sentry);
            var pos=state.shark;
            for(int i=0;i<6;i++) Call(session,"SoundPursuit",.1f);
            Check((pos-state.shark).sqrMagnitude<.00001f && state.phase==CoopSession.Hunt.Circle,"sentry stops in direct light");
            p.ReceiveOptic(1,false);
            Call(session,"SoundPursuit",.1f);
            Check((pos-state.shark).magnitude>.1f,"sentry resumes in darkness");
            StartEnemy(CoopSession.Hunter.Dynamo);
            p.ReceiveOptic(1,true);
            for(int i=0;i<18 && state.phase!=CoopSession.Hunt.Retreat;i++) Call(session,"SoundPursuit",.1f);
            Check(p.Jammed && !p.OpticOn && state.phase==CoopSession.Hunt.Retreat,"sustained beam triggers EMP");
            p.empUntil=Time.time-.1f;
            Check(p.OpticOn,"lamp restored after EMP");
            p.nextPing=0;
            state.phase=CoopSession.Hunt.Away;
            p.ReceiveOptic(1,false);
            Write(session,"listenAfter",0f);
            float time=Time.time;
            bool placed=school.OfferPrize(p,view,time);
            Check(placed,"rare swimmer inside suit boundary at "+p.DepthLimit);
            var pool=(IList)Read(school,"school");
            var prize=pool.Cast<object>().FirstOrDefault(f=>(bool)Read(f,"prize") && ((Transform)Read(f,"body")).gameObject.activeSelf);
            if(placed && prize!=null)
            {
                int index=pool.IndexOf(prize);
                var fish=(Transform)Read(prize,"body");
                Check(p.CanReach(fish.position) && p.SeaLevel-fish.position.y>=p.DepthLimit-1.5f &&
                    (int)school.SpeciesAt(index).Rarity>=(int)FishRarity.Rare,"edge is reachable and valuable");
                Write(prize,"falseBait",true);
                int count=pack.FishCount;
                Check(!school.Catch(index,pack) && school.LureSprung && state.hunter==CoopSession.Hunter.Lure &&
                    hp.CurrentHealth==100 && !fish.gameObject.activeSelf && pack.FishCount==count,"ambush telegraphs before damage with no free fish");
                Check(!school.Catch(index,pack) && hp.CurrentHealth==100,"no duplicate grab");
                state.phase=CoopSession.Hunt.Away;
                Write(prize,"returnAt",0f);
                Write(prize,"falseBait",false);
                fish.gameObject.SetActive(true);
                Check(school.Catch(index,pack) && p.CatchDrag>0 && p.Tainted>0 &&
                    state.hunter==CoopSession.Hunter.Listener && state.phase==CoopSession.Hunt.Circle,
                    "true catch screams, adds weight and attracts listener");
                p.Nerves(true,false,false,13);
                Check(p.Panic>.2f,"corruption alone builds panic");
                var slot=pack.Slots.FirstOrDefault(s=>s.Item==school.SpeciesAt(index) && s.Catches.Count>0);
                if(slot!=null)
                {
                    Check(JsonUtility.FromJson<FishCatch>(JsonUtility.ToJson(slot.Catches.Last())).corrupted,"tainted grade survives save");
                    if(slot!=pack.SelectedSlot) pack.ToggleSlot(pack.Slots.ToList().IndexOf(slot));
                    pack.DropOneFish();
                    Check(p.CatchDrag==0 && p.Tainted==0,"dropping prize removes weight and curse");
                }
            }
            p.Nerves(false,false,false,.1f);
            p.Nerves(true,true,false,32);
            float nerve=p.Panic;
            motor.RestoreMotion(point+Vector3.up*10,Vector3.up*2,0,1,1,null);
            p.Nerves(true,true,false,4);
            Check(nerve>.7f && p.Panic<nerve,"panic builds in darkness and abates on ascent");
            Check(tank.CrushLoss(0)>tank.DrainRate && tank.CrushLoss(1)>tank.CrushLoss(0),"crush leak accelerates");
            motor.RestoreMotion(point-Vector3.up*4,Vector3.zero,0,1,1,null);
            tank.ApplyNetworkState(81,45);
            float circuit=tank.ClosedCircuitDepth;
            tank.ClosedCircuitDepth=1;
            p.TickPressure(.75f);
            Call(tank,"Update");
            Check(p.OverLimit && p.Fracture>0 && tank.Oxygen<81,"pressure overrides closed circuit and cracks glass");
            tank.ClosedCircuitDepth=circuit;
            motor.RestoreMotion(point+Vector3.up*8,Vector3.zero,0,1,1,null);
            p.TickPressure(.1f);
            Check(!p.OverLimit && p.Fracture==0,"ascent ends leak and pressure cracks");
        }
        finally
        {
            p.Nerves(false,false,false,0);
            p.ReceiveGuide(guide);
            p.EquipSuit(suit);
            p.SetTools(net,p.WeightLevel);
            p.SetOptics(savedLamp.Item1,savedLamp.Item2,savedLamp.Item3,savedLamp.Item4);
            p.empUntil=p.nextPing=0;
            Write(local,"alarm",alarm);
            Write(local,"concealed",concealed);
            Write(session,"scanStart",-10f);
            hp.ApplyNetworkState(health);
            state.phase=CoopSession.Hunt.Away;
        }
    }

    void CheckMoonSequence(CoopSession session,Vector3 offshore)
    {
        var listener=new GameObject("Lunar listener").transform;
        listener.position=offshore;
        const string setting="BTS.Steady";
        bool hadSetting=PlayerPrefs.HasKey(setting);
        int steady=PlayerPrefs.GetInt(setting);
        var chance=Read(session,"lunarRushChance");
        var pause=Read(session,"moonWait");
        var sounds=Read(session,"soundAfter");
        var next=Read(session,"nextSign");
        bool Visible() => Read(session,"afterimage") is DeepPredatorVisual ghost && ghost.gameObject.activeSelf;
        void Tick(bool available=true) => Call(session,"ListenForMoon",listener,available,.1f);
        try
        {
            Write(session,"soundAfter",0f);
            for(int scenario=0;scenario<3;scenario++)
            {
                PlayerPrefs.SetInt(setting,scenario==2?1:0);
                Write(session,"lunarRushChance",scenario==1?0f:1f);
                Write(session,"moonWait",0f);
                listener.rotation=Quaternion.identity;
                for(int i=0;i<9;i++) Tick();
                Check((bool)Read(session,"moonListening") && !(bool)Read(session,"moonAnswered"),"taps precede breath");
                listener.forward=Vector3.back;
                Tick();
                Check((bool)Read(session,"moonAnswered"),"turning brings the breath forward");
                listener.forward=Vector3.forward;
                for(int i=0;i<20;i++) Tick();
                Check((bool)Read(session,"moonRushing") && Visible()==(scenario==0),
                    "rush, false alarm, reduced motion scenario "+scenario);
                Tick(false);
                Tick();
                Check(!Visible() && !(bool)Read(session,"moonListening") && (float)Read(session,"moonWait")>14,
                    "safety cancels scare and prevents immediate repeat");
            }
        }
        finally
        {
            Tick(false);
            if(hadSetting) PlayerPrefs.SetInt(setting,steady); else PlayerPrefs.DeleteKey(setting);
            Write(session,"lunarRushChance",chance);
            Write(session,"moonWait",pause);
            Write(session,"soundAfter",sounds);
            Write(session,"nextSign",next);
            Destroy(listener.gameObject);
        }
    }

    void CheckLunarPass(CoopSession session,FishSchool school,Transform eye,Vector3 offshore)
    {
        var sea=OceanRenderer.Active;
        var old=sea.SolarOffset;
        var slot=((IList)Read(school,"school"))[0];
        var fish=(Transform)Read(slot,"body");
        bool active=fish.gameObject.activeSelf;
        var previous=Read(slot,"returning");
        var dazed=Read(slot,"dazed");
        var dart=Read(slot,"dart");
        var local=Read(session,"local");
        var hidden=Read(local,"concealed");
        try
        {
            for(int j=0;j<=4;j++)
            {
                sea.SolarOffset=(j+.625f)*1200-sea.WaveTime;
                if(sea.Climate.moon>.9f)break;
            }
            Write(local,"concealed",true);
            Call(session,"RefreshLunarDivers");
            Check(!school.LunarDivers.Contains(eye.position),"concealed diver excluded from Blood Moon passes");
            Write(local,"concealed",false);
            Call(session,"RefreshLunarDivers");
            Check(school.LunarDivers.Contains(eye.position) && Mathf.Approximately(school.LunarHuntFactor,1.08f),
                "exposed diver attracts lunar school and slightly faster predator hunts");
            fish.gameObject.SetActive(true);
            Write(slot,"returning",false);
            Write(slot,"dazed",0f);
            Write(slot,"dart",Vector3.zero);
            Vector3 Sample(float phase,float range=4)
            {
                Vector3 origin=eye.position-Vector3.right*range;
                var args=new object[]{slot,phase,1/60f,origin,Vector3.forward};
                Call(school,"LunarPass",args);
                return (Vector3)args[3]-origin;
            }
            Check(Sample(1,8)==Vector3.zero && Sample(1,.8f)==Vector3.zero,"school respects range and personal space");
            Write(slot,"returning",true);
            Check(Sample(1)==Vector3.zero,"bait and scatter take priority");
            Write(slot,"returning",false);
            Write(slot,"dazed",3f);
            Check(Sample(1)==Vector3.zero,"stun prevents lunar dart");
            Write(slot,"dazed",0f);
            float peak=0,side=0,speed=0;
            Vector3 last=Vector3.zero;
            for(int i=0;i<=180;i++)
            {
                var position=Sample(i/60f);
                peak=Mathf.Max(peak,position.x);
                side=Mathf.Max(side,Mathf.Abs(position.z));
                speed=Mathf.Max(speed,(position-last).magnitude*60);
                last=position;
            }
            Check(peak>1.4f && peak<1.7f && side>.25f && speed<3.12f && last==Vector3.zero,
                $"lunar dart and return, peak {peak}, turn {side}, speed {speed}");
            var profile=eye.GetComponentInParent<FishingProfile>();
            var health=profile.GetComponent<PlayerHealth>();
            int guide=profile.Guide;
            float hp=health.CurrentHealth;
            var phase=((CoopSession.DiveState)Read(session,"dive")).phase;
            var fishPoint=fish.position;
            var rotation=fish.rotation;
            var nextCheck=Read(local,"checkBiteAt");
            var earlierBite=Read(local,"biteUntil");
            var priorAlarm=Read(local,"alarm");
            var prevFood=Read(slot,"food");
            var prevSpeed=Read(slot,"foodSpeed");
            var prevUntil=Read(slot,"feedingUntil");
            try
            {
                profile.ReceiveGuide(1024);
                health.ApplyNetworkState(100);
                ((CoopSession.DiveState)Read(session,"dive")).phase=CoopSession.Hunt.Away;
                Write(local,"alarm",(byte)0);
                Write(local,"checkBiteAt",0f);
                Write(local,"biteUntil",0f);
                CheckMoonSequence(session,offshore);
                // Slot zero feints in the first pass of each 36 s cycle and
                // commits on the second. Simulate the actual approach at 60 Hz.
                const float cycle=36*100, contact=cycle+12+.93f;
                Vector3 approach=Vector3.zero;
                for(int frame=0;frame<=56;frame++) approach=Sample(cycle+12+frame/60f,2);
                fish.SetPositionAndRotation(eye.position-Vector3.right*2+approach,Quaternion.LookRotation(Vector3.right));
                Check(!school.TryLunarNip(eye,contact-12),"ordinary feint causes no damage");
                Write(slot,"dazed",contact+1);
                Check(!school.TryLunarNip(eye,contact),"stun prevents bite");
                Write(slot,"dazed",0f);
                Call(session,"CheckLunarBite",local,contact);
                Check(health.CurrentHealth==96 && (bool)Read(slot,"returning"),
                    $"committed bite disengages, health {health.CurrentHealth}, approach {approach}, reach {Read(slot,"length")}");
                Write(slot,"dart",approach);
                Write(slot,"returning",false);
                Call(session,"CheckLunarBite",local,contact+.21f);
                Check(health.CurrentHealth==96,"no stacked school damage");
                health.ApplyNetworkState(31);
                Call(session,"CheckLunarBite",local,contact+36);
                Check(health.CurrentHealth==30,"school damage stops before critical injury");
            }
            finally
            {
                profile.ReceiveGuide(guide);
                health.ApplyNetworkState(hp);
                ((CoopSession.DiveState)Read(session,"dive")).phase=phase;
                fish.SetPositionAndRotation(fishPoint,rotation);
                Write(slot,"food",prevFood);Write(slot,"foodSpeed",prevSpeed);Write(slot,"feedingUntil",prevUntil);
                Write(local,"checkBiteAt",nextCheck);Write(local,"biteUntil",earlierBite);
                Write(local,"alarm",priorAlarm);
                Write(slot,"dart",Vector3.zero);
                Write(slot,"returning",false);
            }
            sea.SolarOffset=-sea.WaveTime;
            Call(session,"RefreshLunarDivers");
            Check(school.LunarDivers.Count==0 && Sample(1)==Vector3.zero && school.LunarHuntFactor==1,
                "dawn restores normal hunts and school route");
        }
        finally
        {
            sea.SolarOffset=old;
            Write(local,"concealed",hidden);
            Write(slot,"returning",previous);
            Write(slot,"dazed",dazed);
            Write(slot,"dart",dart);
            fish.gameObject.SetActive(active);
            Call(session,"RefreshLunarDivers");
        }
    }

    void CheckExpansion(FishSchool school)
    {
        var sea=OceanRenderer.Active;
        var seal=Resources.Load<Texture2D>("LunarSeal");
        Check(seal && seal.width==640 && seal.height==885 && seal.mipmapCount>1 &&
            seal.wrapMode==TextureWrapMode.Clamp && !seal.isDataSRGB &&
            Shader.GetGlobalTexture("_LunarSeal")==seal,"lunar marking loaded at original aspect with filtered edges");
        foreach(var name in new[]{"MarineEnamel","OuterIsles","TradeSky","Pelagic","Shoal","GreenGale","Abyss/Angler","Abyss/AnglerWater","Abyss/Penumbra","Abyss/Mimic","Abyss/Siren",
            "Colossi/Mantle","Tides/Salvage","Seafloor/Garden","Seafloor/Descent"})
        {
            var program=Resources.Load<Shader>(name);
            Check(program && program.isSupported && !ShaderUtil.ShaderHasError(program),"expansion shader "+name);
        }
        using var garden=new AbyssGarden();
        Check(garden.records.Length==50000*24,"all specimen recipes");
        var codes=new System.Collections.Generic.HashSet<(ulong,ulong)>();
        for(int k=0;k<garden.records.Length;k+=24)
            codes.Add((System.BitConverter.ToUInt64(garden.records,k),System.BitConverter.ToUInt64(garden.records,k+8)));
        Check(codes.Count==50000,"distinct geometry parameters independent of colors");
        bool red=false,clear=false,bank=false,ordinary=false;
        int seasons=0,daylight=0;
        for(int j=0;j<1440;j++)
        {
            float clock=j*45;
            var c=new PelagicClimate(491,clock,.375f+clock/1200,810);
            seasons|=1<<c.season;
            float hour=Mathf.Repeat(9+clock/50,24);
            if(hour>10 && hour<14 && c.mist<.1f)daylight|=1<<c.season;
            if(c.moon>.99f){red=true;clear|=c.mist<.001f;bank|=c.mist>.99f;}
            else if(!c.Red && c.mist>.98f)ordinary=true;
        }
        Check(seasons==15 && daylight==15 && red && clear && bank && ordinary,"seasons and both blood moon skies");
        var species=school.Zones[0].populations.First(p=>p.species && p.species.HasModel).species;
        var old=sea.SolarOffset;
        var basePrice=species.Price(.47f,4);
        for(int j=0;j<=4;j++)
        {
            sea.SolarOffset=(j+.625f)*1200-sea.WaveTime;
            if(sea.Climate.moon>.9f)break;
        }
        var catchRed=new FishCatch(species,.47f,4);
        sea.SolarOffset=old;
        Check(catchRed.bloodMoon && catchRed.price==(int)((basePrice*185L+99)/100) &&
            JsonUtility.FromJson<FishCatch>(JsonUtility.ToJson(catchRed)).bloodMoon,"stored blood moon premium");
        var open=new Vector3(-29,sea.Settings.waterLevel+.5f,22);
        Call(school,"SpawnDrop",new InventorySlot(species,1,catchRed),open,Quaternion.identity,school.transform);
        var id=school.CaptureDrops().Last().id;
        school.raid=new Swoop{id=id,contact=Time.time+9,point=open};
        school.HostBird(Time.time+8.9f,sea.Settings.waterLevel);
        Check(school.CaptureDrops().Any(d=>d.id==id),"gull grace period");
        school.HostBird(Time.time+9.1f,sea.Settings.waterLevel);
        Check(!school.CaptureDrops().Any(d=>d.id==id) && school.raid.id==-id,"host gull takes one exposed catch");
        school.HostBird(Time.time+15,sea.Settings.waterLevel);
        Check(school.raid.id==0 && !(bool)Call(school,"Exposed",open-Vector3.up*3,sea.Settings.waterLevel),"gull recovery and submerged exclusion");
        int wrecks=0,day=0;
        for(uint i=0;i<120;i++){if(PassingFleet.Fate(i,true)!=0)wrecks++;if(PassingFleet.Fate(i,false)!=0)day++;}
        Check(wrecks>day && day>0,"attacks favour thunderstorms");
        foreach(var ship in PassingFleet.Hulls)
        {
            var src=Resources.Load<GameObject>("Fleet/"+ship).transform.Find(ship+"_LOD0");
            Check(src.GetComponent<MeshFilter>().sharedMesh.vertexCount>2000 && src.GetComponent<MeshRenderer>().sharedMaterials.Length==2,
                "detailed merchant vessel "+ship);
        }
        var deep=Soundings.Position(8)+new Vector3(25,0,45);
        deep.y=Seafloor.Height(deep)+4;
        int Stream(Vector3 eye,bool anchoredLayer)
        {
            // This test runs inside one frame. Give each worker a bounded
            // chance to complete, then exercise the normal Draw upload path.
            for(int n=0;n<10;n++)
            {
                garden.Draw(sea,eye);
                if(Read(garden,"sculpting") is System.Threading.Tasks.Task job && !job.Wait(2000))
                    throw new System.TimeoutException("Abyss sculpt stalled at "+eye);
            }
            var pool=(System.Collections.IDictionary)Read(garden,"pool");
            // A steep slope may have midwater growth over the adjacent
            // trench even when the sampled point is just above the sand.
            int count=0;
            foreach(Vector3Int cell in pool.Keys)
            {
                var site=Read(pool[cell],"site");
                if(((Vector3)Read(site,"p")-eye).sqrMagnitude>44*44)
                    throw new System.InvalidOperationException("Stale abyss specimen "+cell);
                if((cell.y==0)==anchoredLayer)count++;
            }
            return count;
        }
        int anchored=Stream(deep,true);
        deep.y=-380;
        int drifting=Stream(deep,false);
        Check(anchored>0 && drifting>0,"late game seabed and midwater populations "+anchored+" / "+drifting);
        var rig=new GameObject("Specimens",typeof(MeshFilter),typeof(MeshRenderer));rig.layer=31;
        var material=new Material(Resources.Load<Shader>("MarineEnamel"));
        rig.GetComponent<MeshRenderer>().sharedMaterial=material;
        rig.transform.position=new Vector3(0,1700,0);
        var cam=new GameObject("Abyss review").AddComponent<Camera>();
        cam.enabled=false;cam.cullingMask=1<<31;cam.clearFlags=CameraClearFlags.SolidColor;
        cam.backgroundColor=new Color(.033f,.097f,.13f);
        cam.orthographic=true;
        const int w=300;
        var target=new RenderTexture(w,w,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        var sheet=new Texture2D(w*5,w*6,TextureFormat.RGB24,false);
        var prev=RenderTexture.active;
        cam.targetTexture=target;
        int tris=0;
        var bird=Kittiwake.Sculpt();
        for(int i=0;i<30;i++)
        {
            var model=i<25?garden.Grow(i*2000+734):bird;
            var box=model.bounds;
            var v=model.vertices;
            Check(v.All(x=>float.IsFinite(x.sqrMagnitude)) && model.GetIndexCount(0)>5000 && box.size.y<30,
                "detailed finite mesh "+model.name);
            tris+=(int)model.GetIndexCount(0)/3;
            rig.GetComponent<MeshFilter>().sharedMesh=model;
            float a=(i-25)*1.49f;
            material.SetVector("_Flight",new Vector4(.49f*Mathf.Sin(a),.24f*Mathf.Sin(a-.92f),i==29?.79f:.08f,.01f));
            cam.transform.rotation=Quaternion.Euler(i<25?22:i==29?57:14,180+(i<25?38:18+(i-25)*11),0);
            cam.transform.position=rig.transform.position+box.center-cam.transform.forward*25;
            cam.orthographicSize=i<25?Mathf.Max(box.size.y,Mathf.Max(box.size.x,box.size.z))*.54f:1.12f;
            cam.Render();RenderTexture.active=target;
            sheet.ReadPixels(new Rect(0,0,w,w),w*(i%5),w*(5-i/5),false);
            if(i<25)Destroy(model);
        }
        sheet.Apply();
        File.WriteAllBytes("Logs/AbyssStudy.png",sheet.EncodeToPNG());
        Debug.Log("GARDEN samples "+tris+" triangles, gull "+bird.GetIndexCount(0)/3);
        RenderTexture.active=prev;cam.targetTexture=null;
        Destroy(sheet);Destroy(target);Destroy(bird);Destroy(material);Destroy(rig);Destroy(cam.gameObject);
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
            if(id==0 || id==1)
            {
                int species=id;
                var prepared=System.Threading.Tasks.Task.Run(()=>LegendSculpt.Sculpt(species))
                    .GetAwaiter().GetResult().FinishAnimal(species);
                Check(prepared.bounds.Equals(mesh.bounds) && prepared.vertices.SequenceEqual(mesh.vertices) &&
                    prepared.normals.SequenceEqual(mesh.normals) && prepared.colors32.SequenceEqual(mesh.colors32) &&
                    prepared.triangles.SequenceEqual(mesh.triangles),"passing creature surface "+mesh.name);
                for(int channel=0;channel<3;channel++)
                {
                    var expected=new System.Collections.Generic.List<Vector4>();
                    var actual=new System.Collections.Generic.List<Vector4>();
                    mesh.GetUVs(channel,expected);
                    prepared.GetUVs(channel,actual);
                    Check(actual.SequenceEqual(expected),"passing creature animation "+mesh.name+" channel "+channel);
                }
                UnityEngine.Object.Destroy(prepared);
            }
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
                if (id == 0 && frame == 0)
                {
                    var column=Shader.GetGlobalVector("_BTS_WaterColumn");
                    var torch=Shader.GetGlobalVector("_BTS_DiverLight");
                    var tint=Shader.GetGlobalVector("_BTS_DiverLightColor");
                    var fog=RenderSettings.fogColor;
                    var bg=cam.backgroundColor;
                    var position=cam.transform.position;
                    var view=new Texture2D(w,h,TextureFormat.RGB24,false);
                    skin.SetFloat("_Preview",0);
                    cam.transform.position+=cam.transform.forward*34;
                    cam.backgroundColor=RenderSettings.fogColor=new Color(.01f,.07f,.087f);
                    float ReadLight(string name,float sunlight,float fill)
                    {
                        Shader.SetGlobalVector("_BTS_WaterColumn",new Vector4(sunlight,.039f,27,1));
                        var p=cam.transform.position;
                        Shader.SetGlobalVector("_BTS_DiverLight",new Vector4(p.x,p.y,p.z,.036f));
                        Shader.SetGlobalVector("_BTS_DiverLightColor",new Vector4(.68f,.9f,1,0)*fill);
                        cam.Render();
                        RenderTexture.active=rt;
                        view.ReadPixels(new Rect(0,0,w,h),0,0);
                        view.Apply();
                        File.WriteAllBytes("Logs/GuardianWater"+name+".png",view.EncodeToPNG());
                        return view.GetPixels32().Average(pixel=>(float)pixel.g);
                    }
                    float day=ReadLight("Day",.83f,0);
                    float night=ReadLight("Night",.024f,0);
                    float lamp=ReadLight("Lamp",.024f,.84f);
                    Debug.Log($"FLEET water response day {day} dark {night} lamp {lamp}");
                    Check(day>night+1 && lamp>night+1,"guardian responds to darkness and nearby lamps");
                    Destroy(view);
                    cam.transform.position=position;
                    cam.backgroundColor=bg;
                    RenderSettings.fogColor=fog;
                    Shader.SetGlobalVector("_BTS_WaterColumn",column);
                    Shader.SetGlobalVector("_BTS_DiverLight",torch);
                    Shader.SetGlobalVector("_BTS_DiverLightColor",tint);
                    skin.SetFloat("_Preview",1);
                    cam.Render();RenderTexture.active=rt;
                }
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

    void TestExpedition(FishingProfile profile)
    {
        var script=JsonUtility.FromJson<CoopSession.SignalScript>(Resources.Load<TextAsset>("LastSignal/Script").text);
        var journal=JsonUtility.FromJson<CoopSession.Journal>(
            "{\"pending\":[\"signal\",\"wreckage\",\"truth\",\"finale\"],\"completed\":[\"intro\"]}");
        int[] tiers={1,4,19,28,34,38};
        var sea=OceanRenderer.Active;
        var deck=new Vector3(-17,sea.Settings.waterLevel,20);
        var props=Resources.Load<TextAsset>("LastSignal/Frequency/Sites").bytes;
        var filmData=Resources.Load<TextAsset>("LastSignal/Meridian").bytes;
        var wardrobe=profile.GetComponent<FirstPersonBodyVisuals>();
        var writer=new MeridianTypewriter();
        var key=Resources.Load<AudioClip>("LastSignal/Frequency/KeyTap");
        Check(key && key.channels==1 && key.length>.03f && key.length<.068f,"short mono key tap");
        Check(writer.Sample("ABC DEF",0,4,false,out bool click).StartsWith("A<color=") && click,"type a letter");
        Check(writer.Sample("ABC DEF",0,4,false,out click).StartsWith("A<color=") && !click,"no repeat on repaint");
        Check(writer.Sample("ABC DEF",.105f,4,true,out click).StartsWith("ABC<color=") && !click,"paused subtitles");
        Check(writer.Sample("ABC DEF",.16f,4,false,out click).StartsWith("ABC <color=") && !click,"silent space");
        Check(writer.Sample("ABC DEF",2,4,false,out click)=="ABC DEF" && !click,"no late taps after seek");
        Check(script.scenes.Take(tiers.Length).Sum(s=>s.duration) is >=360 and <=450,"campaign viewing time");
        float[] cues={91,18,40,53,14,52,8};
        int[] masters={150,90,120,105,120,195,32};
        for(int i=0;i<cues.Length;i++)
        {
            var chapter=script.scenes[i];
            Check(chapter.shots[0].at==0 && chapter.cues[0].at<=2 &&
                (i==CoopSession.RegattaChapter ? chapter.cues.Last().until<chapter.duration : chapter.cues.Last().until==chapter.duration),"open and close "+chapter.id);
            for(int j=0;j<chapter.shots.Length;j++)
            {
                var shot=chapter.shots[j];
                float end=j+1<chapter.shots.Length ? chapter.shots[j+1].at : chapter.duration;
                Check(end>shot.at && chapter.SourceTime(shot.at)==shot.source &&
                    chapter.SourceTime(end-.01f)<masters[i],"valid camera cut "+chapter.id);
            }
            Check(chapter.NextLine(chapter.cues.Last().at)==chapter.duration,"advance past last caption");
            float previousEnd=0;
            foreach(var cue in chapter.cues)
            {
                float span=cue.until-cue.at;
                // Short interjections now alternate speakers. The pond scene
                // pauses for the boats to reach each end of the pool.
                Check(cue.at>=previousEnd && cue.at-previousEnd<=(i==CoopSession.RegattaChapter?4:2) &&
                    span>=1.39f && cue.text.Length<=span*11 && chapter.NextLine(cue.at-.1f)==cue.at,
                    "readable and seekable "+chapter.id+" "+cue.text);
                writer.Reset();
                Check(writer.Sample(cue.text,span*.5f,span,false,out click)==cue.text && !click,
                    "reading hold "+chapter.id);
                previousEnd=cue.until;
            }
            if(i==5)
            {
                var reunion=chapter.cues.Single(c=>c.text.Contains("knot backwards"));
                var reply=chapter.cues.Single(c=>c.text=="You said it was fine.");
                Check(chapter.SourceTime(reunion.at)==51 && chapter.SourceTime(reply.until-.01f)>60.98f &&
                    reply.until-reunion.at==10 && reply.at>=reunion.until && reply.speaker!=reunion.speaker,
                    "reunion exchange in real time");
            }
            using var film=new MeridianStage();
            film.Load(filmData,i,wardrobe,profile.Catalog);
            foreach(var shot in chapter.shots)film.Draw(i,chapter.SourceTime(shot.at+.2f),false,0);
            film.Draw(i,cues[i],false,0);
            film.Draw(i,cues[i],true,0);
            var source=(AudioSource)Read(film,"fx");
            Check(film.Frame && (i is 0 or 1 or 4 ? source.clip && source.clip.name=="Squelch" :
                    !source.clip || !source.clip.name.StartsWith("Call")),
                "film props, pause and transmission "+i);
        }
        Check(script.scenes.Length==tiers.Length+1 && script.scenes[CoopSession.RegattaChapter].id=="regatta" &&
            script.fragments.Length==16,"expedition route and optional memory");
        var beats=tiers.Concat(script.fragments.Select(f=>f.tier)).OrderBy(t=>t).ToArray();
        for(int j=1;j<beats.Length;j++)
            Check(beats[j]>beats[j-1] && beats[j]-beats[j-1]<=3,"story beat spacing "+beats[j]);
        float previous=0;
        for(int i=1;i<tiers.Length;i++)
        {
            var scene=script.scenes[i];
            var suit=profile.Catalog.suits.Single(s=>s.tier==tiers[i]);
            Check(journal.Next(script)==i && scene.tier==tiers[i] &&
                !journal.CanScreen(scene,38),"old deck queue cannot bypass "+scene.id);
            journal.Tune(scene);
            Check(!journal.CanScreen(scene,38),"tuning alone cannot screen "+scene.id);
            float limit=FishingProfile.LimitFor(suit);
            var origin=CoopSession.LocateSignal(i,scene,deck,limit);
            var mark=origin+MeridianStage.SiteFocus(i);
            float depth=deck.y-mark.y;
            Debug.Log($"EXPEDITION {scene.id} {suit.displayName} tier {suit.tier} depth {depth} limit {limit} at {mark}");
            Check(depth>previous && depth<limit && mark.y>Seafloor.Height(mark) &&
                DeepWater.FreeWater(mark,.5f)==mark,"reachable "+scene.id);
            previous=depth;
            var legacy=CoopSession.LocateSignal(i,scene,deck+Vector3.forward*9600,limit);
            Check(legacy==origin && ReturnCurrent.Radius(legacy)<ReturnCurrent.Warning && deck.y-legacy.y<limit,
                "fixed chart bearing after sailing past "+scene.id);
            for(int clue=0;clue<scene.clues.Length;clue++)
            {
                var sample=CoopSession.CluePoint(origin,deck.y,clue);
                Check(sample.y>Seafloor.Height(sample)+1 && sample.y<deck.y-1 && deck.y-sample.y<limit &&
                    DeepWater.FreeWater(sample,.5f)==sample,"reachable clue "+scene.id+" "+clue);
            }
            using(var set=new MeridianStage(true))
            {
                set.Deploy(props,i,origin);
                set.Illuminate(i,2,.5f);
                var go=GameObject.Find("Meridian dive site");
                Check(go && go.GetComponentsInChildren<MeshRenderer>().Length>5 &&
                    go.GetComponentsInChildren<MeshRenderer>().Any(r=>r.bounds.SqrDistance(mark)<1.1f),"live prop "+scene.id);
            }
            Check(scene.clues.Length==2 && !journal.Recover(scene) && !journal.Collect(scene,1),"require clues "+i);
            for(int step=0;step<scene.clues.Length;step++)
            {
                var markPoint=CoopSession.CluePoint(origin,deck.y,step);
                int model=step==0?MeridianStage.Tag:MeridianStage.Log;
                using var piece=new MeridianStage(true);
                piece.Deploy(props,model,markPoint-MeridianStage.SiteFocus(model));
                piece.Illuminate(model,1,0);
                Check(markPoint.y>mark.y && markPoint.y<deck.y && markPoint.y>Seafloor.Height(markPoint) &&
                    journal.Collect(scene,step) && !journal.Collect(scene,step),"clue order "+i+" / "+step);
                journal=JsonUtility.FromJson<CoopSession.Journal>(JsonUtility.ToJson(journal));
                Check(journal.Found(scene)==step+1,"clue reload "+i);
            }
            Check(journal.Recover(scene) && !journal.Recover(scene),"monument only once "+i);
            journal=JsonUtility.FromJson<CoopSession.Journal>(JsonUtility.ToJson(journal));
            Check(journal.CanScreen(scene,38) && !journal.CanScreen(scene,tiers[i]-1),"receipt reload "+scene.id);
            journal.completed.Add(scene.id);
            Check(!journal.CanScreen(scene,38),"no duplicate "+scene.id);
        }
        Check(journal.Next(script)<0 && !script.scenes.Last().cues.Zip(script.scenes.Last().cues.Skip(1),
            (a,b)=>a.until>b.at+.001f).Any(b=>b),"end and reunion timing");
        var fwd=Vector3.forward;
        Check(CoopSession.WithinSignal(fwd*4,fwd,true,true) && !CoopSession.WithinSignal(fwd*5,fwd,true,true) &&
            !CoopSession.WithinSignal(fwd,-fwd,true,true) && !CoopSession.WithinSignal(fwd,fwd,true,false) &&
            !CoopSession.WithinSignal(fwd,fwd,false,true),"dive interaction distance, facing, cover and water");
        for(int i=1;i<=6;i++)
            Check(Resources.Load<AudioClip>("LastSignal/Frequency/Call"+i)?.length>9,"voice "+i);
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

    void TestReturnAndHuntHints(FishingProfile profile,BoatTestPlayer motor,LegendGrounds[] sites)
    {
        int saved=profile.Guide;
        bool wet=motor.IsSwimming, grounded=motor.IsGrounded;
        var platform=Read(motor,"groundPlatform");
        profile.ReceiveGuide(63);
        Write(motor,"groundPlatform",profile.Boat.GetComponent<Rigidbody>());
        motor.SetNetworkState(true,false,0);
        profile.CheckBoarding();
        Check(profile.NextLesson==FishingProfile.Lesson.Board,"swimming alongside is not boarding");
        motor.SetNetworkState(false,false,0);
        profile.CheckBoarding();
        Check(profile.NextLesson==FishingProfile.Lesson.Board,"airborne is not boarding");
        motor.SetNetworkState(false,true,0);
        profile.CheckBoarding();
        Check(profile.NextLesson==FishingProfile.Lesson.Sell,"landed on deck with no climb packet");
        profile.ReceiveGuide(7);
        Call(profile,"TrackDive");
        Check(profile.Unseen(FishingProfile.Lesson.Board),"spawn on deck gives no return credit");
        motor.SetNetworkState(wet,grounded,0);
        Write(motor,"groundPlatform",platform);
        profile.GuideRequest(FishingProfile.Lesson.TipsOff);
        profile.GuideRequest(FishingProfile.Lesson.Skip);
        var guide=new FirstDive();
        Write(guide,"camera",motor.GetComponentInChildren<Camera>(true));
        bool Step() => (bool)Call(guide,"GuardianLesson",profile,OceanRenderer.Active,motor.View,.1f);
        profile.GuideRequest(FishingProfile.Lesson.HuntOn);
        Check(!Step() && !profile.HuntHints,"no automatic hunt on starter or skipped tutorial");
        profile.EquipSuit(profile.Catalog.suits[1].id);
        profile.ReceiveGuide(1023|(1<<29));
        Check(!Step() && !profile.HuntHints,"legacy briefing and eligible suit do not imply consent");
        var shop=profile.GetComponent<FishingHUD>();
        shop.Show(false);
        var root=(VisualElement)Read(shop,"view");
        Write(shop,"market",true);
        Write(shop,"station",Station.Gear);
        Write(shop,"section",System.Enum.Parse(Read(shop,"section").GetType(),"Suits"));
        Write(shop,"page",profile.SuitIndex+1);
        Call(shop,"RefreshSuit");
        var hints=root.Q<Button>("hunt-hints");
        Check(hints.text=="Show hints" && root.Q<Label>("relic-count").text.Contains("Fossil teeth") &&
            root.Q<Label>("relic-reason").text=="MISSING" && root.Q<Image>("relic-image").image,
            "shop shows why the first item is needed");
        Call(shop,"ToggleHuntHints");
        Check(profile.HuntHints && hints.text=="Hide hints" && profile.Relics==0,"opt in without granting loot");
        Call(shop,"ToggleHuntHints");
        Check(!profile.HuntHints && !Step(),"turn off the marker");
        profile.ReceiveGuide(7);
        var lesson=profile.NextLesson;
        Write(motor,"groundPlatform",null);
        void Frame() => guide.Tick(true,profile,motor.GetComponent<PlayerInventory>(),motor.GetComponent<PlayerVitals>(),
            null,motor.View,UnityEngine.InputSystem.Key.E,UnityEngine.InputSystem.Key.J);
        Call(shop,"ToggleHuntHints");
        Frame();
        Check(profile.Learning && profile.HuntHints && root.Q<Label>("relic-site").text.StartsWith("Tracking") &&
            (Vector3?)Read(guide,"mark")==sites[0].shelters[5],"First Dive permits opted-in hunt markers");
        profile.InCover=true;
        Frame();
        Check(sites[0].prizes.Contains((Vector3)Read(guide,"mark")),"active lesson can track the actual tooth");
        profile.InCover=false;
        Call(shop,"ToggleHuntHints");
        Frame();
        Check(!profile.HuntHints && profile.NextLesson==lesson && Read(guide,"specimen")==null,"resume same lesson after hunt");
        profile.ReceiveGuide(1023|(1<<29));
        Call(shop,"ToggleHuntHints");
        Write(shop,"page",profile.SuitIndex);
        Call(shop,"RefreshSuit");
        Check(root.Q("suit-relic").style.display.value==DisplayStyle.None,"owned suits have no relic request");
        shop.Close();
        Write(motor,"groundPlatform",null);
        Check(Step() && (bool)Read(guide,"kelpMarker") && (Vector3)Read(guide,"mark")==sites[0].shelters[5],
            "first hunt teaches hiding before marking the teeth");
        profile.EvadingGuardian=true;
        profile.EscapePoint=sites[0].shelters[0];
        Check(Step() && (Vector3)Read(guide,"mark")==profile.EscapePoint.Value,"pursuit points to safe cover");
        profile.EvadingGuardian=false;
        profile.EscapePoint=null;
        profile.InCover=true;
        Check(Step() && sites[0].prizes.Contains((Vector3)Read(guide,"mark")),"concealment returns to the actual item");
        profile.InCover=false;
        Call(profile,"ChartPassage",3);
        Check(!profile.HuntHints && !Step(),"a new suit does not inherit the hunt");
        foreach (var site in sites.Skip(1))
        {
            profile.EquipSuit(profile.Catalog.suits[site.hunt.tier-2].id);
            profile.GuideRequest(FishingProfile.Lesson.HuntOn);
            bool LootOnly() => Step() && !(bool)Read(guide,"kelpMarker") &&
                (string)Read(guide,"markerLabel")==site.hunt.relic &&
                site.prizes.Contains((Vector3)Read(guide,"mark"));
            Check(!site.hunt.TeachesCover && LootOnly(),"direct to loot "+site.hunt.name);
            profile.EvadingGuardian=true;
            profile.EscapePoint=sites[0].shelters[0]; // stale alarm during a suit change
            Check(LootOnly(),"pursuit keeps loot marker "+site.hunt.name);
            profile.EvadingGuardian=false;
            profile.EscapePoint=null;
            profile.LosingGuardian=true;
            Check(LootOnly(),"concealment keeps loot marker "+site.hunt.name);
            profile.LosingGuardian=false;
            profile.GuideRequest(FishingProfile.Lesson.HuntOff);
        }
        Write(motor,"groundPlatform",platform);
        profile.EquipSuit(profile.Catalog.suits[0].id);
        profile.ReceiveGuide(saved);
        profile.CelebrateDive=false;
        guide.Dispose();
        var shader=Resources.Load<Shader>("GuardianLoot/Relic");
        Check(shader && shader.isSupported && !ShaderUtil.ShaderHasError(shader),"guardian material compiles");
        var review=new GameObject("Relic review").AddComponent<Camera>();
        review.enabled=false;
        review.orthographic=true;
        review.orthographicSize=.63f;
        review.cullingMask=1<<31;
        review.clearFlags=CameraClearFlags.SolidColor;
        review.backgroundColor=new Color(.03f,.08f,.12f);
        review.transform.position=Vector3.up*1800;
        var rt=new RenderTexture(1680,240,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        review.targetTexture=rt;
        var oldColumn=Shader.GetGlobalVector("_BTS_WaterColumn");
        Shader.SetGlobalVector("_BTS_WaterColumn",new Vector4(.89f,.05f,11,1));
        var samples=new GuardianRelic[sites.Length];
        Check(sites.Select(g=>g.hunt.Art).Distinct().Count()==7,"seven distinct relic assets");
        foreach(var site in sites)
        {
            var h=site.hunt;
            var mesh=GuardianRelic.LoadMesh(h);
            Check(mesh.vertexCount>3000 && mesh.normals.All(n=>n.sqrMagnitude>.98f) &&
                mesh.tangents.All(t=>float.IsFinite(t.sqrMagnitude)) && mesh.uv.All(uv=>uv.x>0&&uv.x<1&&uv.y>0&&uv.y<1),
                "detailed UV mesh "+h.relic);
            Destroy(mesh);
            var art=samples[(int)h.kind]=new GuardianRelic(h);
            var prop=new GameObject(h.relic,typeof(MeshRenderer),typeof(MeshFilter));
            prop.layer=31;
            prop.transform.SetParent(review.transform,false);
            prop.transform.localPosition=new Vector3(((int)h.kind-3)*1.26f,0,2);
            prop.transform.rotation=Quaternion.Euler(5,185,0);
            prop.GetComponent<MeshRenderer>().sharedMaterial=art.material;
            prop.GetComponent<MeshFilter>().sharedMesh=art.mesh;
            var color=art.material.GetTexture("_Pigment");
            var detail=art.material.GetTexture("_Relief");
            var finish=art.material.GetTexture("_Finish");
            Check(h.Specimen && color.width==1024 && detail.width==1024 && finish.width==1024 &&
                color.isDataSRGB && !detail.isDataSRGB && !finish.isDataSRGB,"relic icon and linear surface maps "+h.relic);
            int slot=FirstDive.NextSocket(site,0,site.prizes[0],-1);
            Check(slot==0 && FirstDive.NextSocket(site,h.Bit(0),site.prizes[0],slot)!=0 &&
                FirstDive.NextSocket(site,0,site.prizes[1],slot)==1,"skip claimed, respect player choice "+h.name);
        }
        var oldTarget=RenderTexture.active;
        review.Render();
        var sheet=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        RenderTexture.active=rt;
        sheet.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
        File.WriteAllBytes("Logs/GuardianSpecimens.png",sheet.EncodeToPNG());
        RenderTexture.active=oldTarget;
        Shader.SetGlobalVector("_BTS_WaterColumn",oldColumn);
        review.targetTexture=null;
        Destroy(review.gameObject);
        Destroy(sheet);
        Destroy(rt);
        foreach(var art in samples)art.Dispose();
    }

    void CheckPodFormation()
    {
        for(int seed=0;seed<12;seed++)
        for(int visit=0;visit<3;visit++)
        {
            int count=4+seed%3;
            int pairs=0,followers=0,solo=0;
            for(int burst=0;burst<4;burst++)
            {
                var jumps=Enumerable.Range(0,count)
                    .Select(i=>(i,at:Cetaceans.JumpTime(seed,visit,burst,i,out _)))
                    .Where(j=>j.at>=0).OrderBy(j=>j.at).ToArray();
                Check(jumps.Length is 1 or 2,"some dolphins remain submerged");
                if(jumps.Length==1){solo++;continue;}
                float gap=jumps[1].at-jumps[0].at;
                if(jumps[1].i>=3)
                {
                    followers++;
                    Check(gap>.6f && gap<1.1f,"trailing jump");
                }
                else
                {
                    pairs++;
                    float t=jumps[0].at;
                    var a=Cetaceans.PodTrack(t,1,0,jumps[0].i,0);
                    var b=Cetaceans.PodTrack(t,1,0,jumps[1].i,1);
                    Check(gap>.08f && gap<.33f && Mathf.Abs(a.x-b.x)>2 && Mathf.Abs(a.z-b.z)<1.2f,
                        "abreast pair with staggered takeoff");
                }
            }
            Check(pairs==2 && followers==1 && solo==1,"varied jumps across both passes");
            float separation=float.MaxValue,followingGap=float.MaxValue;
            var points=new Vector3[count];
            for(int circling=0;circling<=1;circling++)
            for(int frame=0;frame<=530;frame++)
            {
                float t=frame*.1f;
                for(int i=0;i<count;i++)
                {
                    float jitter=(PelagicClimate.Hash(seed+i,visit)&1023)*.00614f;
                    points[i]=Cetaceans.PodTrack(t,1,circling*Cetaceans.SocialWeight(t),i,jitter);
                    if(i>=3)followingGap=Mathf.Min(followingGap,(points[i]-points[i-3]).magnitude);
                    for(int j=0;j<i;j++)separation=Mathf.Min(separation,(points[i]-points[j]).magnitude);
                }
            }
            Check(separation>2,"pod tracks stay separated through turns");
            Check(followingGap>3,"rear dolphins stay a body length behind");
        }
    }

    void CheckOpenWater(CoopSession session,BoatTestPlayer motor)
    {
        foreach(var kind in new[]{"Skin","Spray"})
        {
            var s=Resources.Load<Shader>("Cetaceans/"+kind);
            Check(s && s.isSupported && !ShaderUtil.ShaderHasError(s),"cetacean shader "+kind);
        }
        foreach(var name in new[]{"Humpback","Bottlenose"})
        {
            var mesh=Cetaceans.Read(name,name=="Humpback"?14:2.85f);
            Check(mesh.vertexCount>12000 && mesh.vertices.All(v=>float.IsFinite(v.sqrMagnitude)) &&
                  mesh.uv2.Any(w=>w.x>.9f) && mesh.uv2.Any(w=>w.y>.9f),"jaw and flipper weights "+name);
            foreach(string map in new[]{"Skin","Normal","Finish"})
            {
                var tex=Resources.Load<Texture2D>("Cetaceans/"+name+map);
                Check(tex && tex.width==2048 && tex.isDataSRGB==(map=="Skin"),"cetacean map "+name+map);
            }
            var far=Cetaceans.Read(name+"Far",name=="Humpback"?14:2.85f);
            Check(far.vertexCount<mesh.vertexCount/3 && far.vertices.All(v=>float.IsFinite(v.sqrMagnitude)) &&
                  far.uv2.Any(w=>w.x>.9f) && far.uv2.Any(w=>w.y>.9f),"distant swimming mesh "+name);
            Destroy(far);
            Destroy(mesh);
        }
        int podCycle=Cetaceans.PodInterval, whaleCycle=Cetaceans.WhaleInterval;
        Check(podCycle is >56 and <103 && whaleCycle is >68 and <147,"wildlife downtime");
        {
            int headings=0, formations=0;
            bool smooth=true,repeatable=true;
            for(int i=0;i<256;i++)
            {
                var flight=new FishSchool.GullPass(4018,i%7,i%3,i%2,i*19.3f);
                var replay=new FishSchool.GullPass(4018,i%7,i%3,i%2,i*19.3f);
                repeatable&=flight.Position(flight.time)==replay.Position(replay.time);
                int sector=Mathf.FloorToInt(Mathf.Repeat(Mathf.Atan2(flight.forward.x,flight.forward.z)*Mathf.Rad2Deg,360)/45);
                headings|=1<<sector;
                formations|=flight.paired?1:2;
                for(float t=-flight.half;t<flight.half;t+=.2f)
                {
                    Vector3 velocity=(flight.Position(t+.02f)-flight.Position(t-.02f))/.04f;
                    smooth&=Vector3.Dot(velocity,flight.forward)>7 &&
                        Vector3.Dot(velocity.normalized,flight.Facing(t)*Vector3.forward)>.999f;
                }
                smooth&=flight.Visibility(FishSchool.GullPass.Radius)==0;
            }
            Check(headings==255 && formations==3,"all compass sectors and both solo and paired gulls");
            Check(smooth && repeatable,"gulls face along non-orbiting routes and replay on peers");
        }
        Check(FishSchool.PlungeHeight(-3.25f,14)==14 && FishSchool.PlungeHeight(0,14)<-.6f &&
            FishSchool.PlungeHeight(2,14)>3,"gull enters and leaves water");
        Check(Vector3.Distance(FishSchool.Bill(Vector3.zero,Quaternion.identity,1),new Vector3(0,.063f,.40f))<.01f,
            "fish held in bill");
        Check(Cetaceans.Leap(0)>1.6f && Cetaceans.Leap(.7f)<0 &&
            Mathf.Abs(Cetaceans.Leap(.66f)-Cetaceans.Leap(.659f))<.012f,"continuous breach");
        CheckPodFormation();
        float last=0;
        for(int i=0;i<8;i++)
        {
            int species=PelagicCatalog.Edition+i*PelagicCatalog.PerBand+25;
            float size=FishSchool.AdultLength(.45f,i,species);
            Check(size>last && size<5.5f,"growing fish "+i);
            if(i>0)Check(size>FishSchool.AdultLength(.55f,i,species-10)*1.65f,"trophy silhouette "+i);
            last=size;
        }
        Check(FishSchool.UpgradeHint(6,true,2).Contains("power 6") &&
            FishSchool.UpgradeHint(6,false,1).Contains("Net 4"),"gear requirements");
        var profile=motor.GetComponent<FishingProfile>();
        var school=FindAnyObjectByType<FishSchool>();
        var fish=((IList)Read(school,"school"))[0];
        var original=Read(fish,"species");
        var dazed=Read(fish,"dazed");
        int speed=profile.Cargo.speedLevel, net=profile.NetLevel;
        try
        {
            Write(fish,"species",PelagicCatalog.All[2*PelagicCatalog.Edition-1]);
            Write(fish,"dazed",0f);
            profile.Cargo.speedLevel=8;
            profile.SetTools(6,profile.WeightLevel);
            string vacuumWarning=school.Resistance(0,profile,true,true);
            string netWarning=school.Resistance(0,profile,false,true);
            Check(vacuumWarning?.StartsWith("Requires bigger vacuum")==true && vacuumWarning.Contains("power 9") &&
                netWarning?.StartsWith("Requires bigger net")==true && netWarning.Contains("Net 7"),
                "locked trophy names the active tool and the minimum upgrade");
            profile.SetTools(7,profile.WeightLevel);
            Check(school.Resistance(0,profile,false,false)?.Contains("Scoop twice")==true &&
                school.Resistance(0,profile,false,true)?.Contains("Scoop again")==true &&
                school.Resistance(0,profile,false,true)==null &&
                school.Resistance(0,profile,true,true)!=null,"stun opens a net scoop only");
            Write(fish,"dazed",Time.time-1);
            Check(school.Resistance(0,profile,false,false)!=null,"expired stun");
            profile.Cargo.speedLevel=9;
            profile.SetTools(9,profile.WeightLevel);
            Check(school.Resistance(0,profile,true,false)==null &&
                school.Resistance(0,profile,false,false)==null,"both top trophy ranks reachable");
        }
        finally
        {
            Write(fish,"species",original);
            Write(fish,"dazed",dazed);
            profile.Cargo.speedLevel=speed;
            profile.SetTools(net,profile.WeightLevel);
        }
        var d=Read(session,"local");
        var state=(CoopSession.DiveState)Read(session,"dive");
        // No roof, island or hull between the swimmer and the synthetic target.
        var savedView=motor.View.position;
        motor.View.position=profile.Boat.transform.position+Vector3.right*12+Vector3.down*3;
        Physics.SyncTransforms();
        var origin=motor.View.position;
        Check(!school.Obstructed(motor.View,Vector3.up),"open one-metre spear test lane");
        float thrust=(float)Read(session,"spearDamage");
        foreach(CoopSession.Hunter type in System.Enum.GetValues(typeof(CoopSession.Hunter)))
        {
            state.hunter=type;
            state.phase=CoopSession.Hunt.Rush;
            state.shark=origin+Vector3.up;
            Write(session,"wounds",0f);
            int strikes=0;
            while(state.phase!=CoopSession.Hunt.Away && strikes<5)
            {
                if(!(bool)Call(session,"Hit",d,origin,Vector3.up,3f,thrust,false))break;
                strikes++;
            }
            Check(strikes>=2 && state.phase==CoopSession.Hunt.Away,"starter spear "+type);
        }
        var watches=(System.Array)Read(session,"watches");
        for(int i=0;i<LegendHunt.All.Length;i++)
        {
            object watch=watches.GetValue(i);
            var old=Read(watch,"pose");
            Write(watch,"awake",true);
            Write(watch,"pose",new GuardianPose{position=origin+Vector3.up,forward=Vector3.forward,index=(byte)i});
            float thrown=(float)Read(session,"throwDamage");
            int casts=0;
            while((bool)Read(watch,"awake") && casts<14)
            {
                if(!(bool)Call(session,"Hit",d,origin,Vector3.up,3f,thrown,true))break;
                casts++;
            }
            Check(casts>=2 && !(bool)Read(watch,"awake") &&
                (float)Read(watch,"defeatedUntil")>Time.time,"guardian defeat "+i);
            Write(watch,"pose",old);
            Write(watch,"defeatedUntil",0f);
        }
        motor.View.position=savedView;
        Physics.SyncTransforms();
    }

    void TestMermaidCourts(CoopSession session,FishingProfile profile,BoatTestPlayer motor)
    {
        var sea=OceanRenderer.Active;
        var diver=Read(session,"local");
        var vitals=motor.GetComponent<PlayerVitals>();
        var oldPos=motor.transform.position;
        var oldRot=motor.View.rotation;
        var platform=Read(motor,"groundPlatform") as Rigidbody;
        bool wet=motor.IsSwimming,grounded=motor.IsGrounded;
        float oxygen=vitals.Oxygen,depth=vitals.DepthMeters;
        var save="reef."+System.Guid.NewGuid().ToString("N");
        profile.Load(save);
        profile.EquipSuit(profile.Catalog.suits.Last().id);
        var sites=new System.Collections.Generic.List<Seafloor.Site>();
        Seafloor.Nearby(sea,Vector3.zero,480,sites);
        var castles=sites.Where(MermaidCourt.IsCastle).OrderBy(x=>x.depth).ToArray();
        Check(castles.Length>0,"seed has mermaid castles");
        if(castles.Length==0)return;
        var site=castles[0];
        var vault=site.Point(0);
        void Move(Vector3 eye,Vector3 target)
        {
            motor.transform.position+=eye-motor.View.position;
            motor.SetNetworkState(true,false,.1f);
            motor.View.LookAt(target);
            vitals.ApplyNetworkState(oxygen,12);
            Physics.SyncTransforms();
        }
        void Stream()
        {
            Write(session,"nextStream",0f);
            Call(session,"StreamDiscoveries");
            Physics.SyncTransforms();
        }
        Move(vault+Vector3.up*1.4f+site.rotation*Vector3.forward,vault+Vector3.up*.46f);
        Stream();
        var marks=(IDictionary)Read(session,"landmarks");
        var mark=marks[site.cell];
        var watch=Read(mark,"court");
        var order=(CoopSession.CourtOrder)Read(watch,"order");
        var obj=(GameObject)Read(mark,"root");
        var solid=obj.GetComponentInChildren<MeshCollider>();
        Check(solid && solid.sharedMesh && solid.bounds.size.y>26 && solid.bounds.size.x>40,"castle has metre-scale solids");
        Check(castles.All(c=>c.depth>=MermaidCourt.MinimumDepth && c.Radius>=27),"spires submerged and foundation reserved");
        var outside=site.position+site.rotation*Vector3.back*18.2f+Vector3.up;
        var inward=site.rotation*Vector3.forward*.4f;
        var roof=site.position+Vector3.up*20.2f;
        Check(MermaidCourt.Passage(profile,roof,Vector3.down*.4f).y>-.21f,"sealed against entry from above");
        Check(profile.SurveySite(site)==null,"castle cannot be surveyed before the pearl seal");
        Call(session,"TryDiveAction",1,diver,-7);
        Check(!profile.Surveyed(MermaidCourt.PearlKey(site.Key,0)),"no remote pearl pickup");
        for(int i=0;i<MermaidCourt.PearlCount;i++)
        {
            string jewelKey=MermaidCourt.PearlKey(site.Key,i);
            var gem=MermaidCourt.Gem(MermaidCourt.Shell(site,i));
            Move(gem+(gem-site.position).normalized*1.8f+Vector3.up*.4f,gem);
            Stream();
            if(i==0 && site.tier>profile.Catalog.suits[0].tier)
            {
                profile.EquipSuit(profile.Catalog.suits[0].id);
                Call(session,"TryDiveAction",1,diver,-7);
                Check(!profile.Surveyed(jewelKey),"starter suit cannot claim a deeper pearl");
                profile.EquipSuit(profile.Catalog.suits.Last().id);
            }
            Check(!profile.CourtOpen(site.Key) && MermaidCourt.Passage(profile,outside,inward).magnitude<.16f,"gate locked before pearl "+(i+1));
            Call(session,"TryDiveAction",1,diver,-7);
            Check(profile.Surveyed(jewelKey) && !profile.TakeSirenPearl(site,i),"personal pearl claimed once "+i);
        }
        Stream();
        Check(profile.CourtOpen(site.Key) && MermaidCourt.Passage(profile,outside,inward)==inward,"all five open passage");
        profile.Load(save+".second");
        Stream();
        Check(!profile.CourtOpen(site.Key) && !profile.Surveyed(MermaidCourt.PearlKey(site.Key,0)),"other diver keeps personal pearls");
        profile.EquipSuit(profile.Catalog.suits.Last().id);
        Call(session,"TryDiveAction",1,diver,-7);
        Check(profile.Surveyed(MermaidCourt.PearlKey(site.Key,4)) && !profile.CourtOpen(site.Key),"second diver can take the same pearl");
        profile.Load(save);
        profile.EquipSuit(profile.Catalog.suits.Last().id);
        Stream();
        Check(profile.CourtOpen(site.Key),"castle stays open on reload");
        Check(order.Remaining==6,"two gate guards and four interior patrols");
        foreach(var axis in new[]{Vector3.forward,Vector3.back,Vector3.left,Vector3.right})
        {
            var path=site.rotation*axis;
            // Only the masonry stays level. The sand beyond the curtain now follows the shelf.
            var foundation=site.position+path*17.32f;
            Check(Seafloor.Reserved(sea,foundation.x,foundation.z,0,1) &&
                Mathf.Abs(Seafloor.Height(foundation)-site.position.y)<.05f,"cross-tile foundation "+axis);
            var spire=site.position+axis*34;
            Check(Seafloor.Reserved(sea,spire.x,spire.z,0,7),"spire cannot graze castle "+axis);
            for(int storey=0;storey<2;storey++)
            {
                var origin=site.position+Vector3.up*(1.5f+storey*MermaidCourt.FloorHeight);
                var hits=Physics.CapsuleCastAll(origin,origin+Vector3.up,.5f,path,storey==0?21:13,
                    BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore);
                Check(!hits.Any(hit=>hit.collider==solid),"open lower halls "+axis+" floor "+storey);
            }
            bool middle=axis.x!=0;
            var shaft=site.position+path*(middle?8:6.12f)+Vector3.up*(1.5f+(middle?0:MermaidCourt.FloorHeight));
            var climb=Physics.CapsuleCastAll(shaft,shaft+Vector3.up,.5f,Vector3.up,MermaidCourt.FloorHeight,
                BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore);
            Check(!climb.Any(hit=>hit.collider==solid),"open vertical shaft "+axis);
            var a=vault+Vector3.up*1.5f;
            var b=a+Vector3.up;
            var block=Physics.CapsuleCastAll(a,b,.5f,path,11.4f,BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore);
            Check(!block.Any(hit=>hit.collider==solid),"two metre diver can traverse both arches "+axis);
            Check(solid.Raycast(new Ray(a+path*6,site.rotation*Vector3.Cross(Vector3.up,axis)),out var wall,4.2f),
                "gallery has solid side wall "+axis);
        }
        for(int guard=0;guard<6;guard++)
        {
            var lane=guard is 0 or 2 ? Vector3.back : guard is 1 or 3 ? Vector3.forward : guard==4 ? Vector3.left : Vector3.right;
            float height=guard<2?0:guard<4?MermaidCourt.VaultY:MermaidCourt.FloorHeight;
            var chamber=site.position+site.rotation*lane*(guard<2?13.4f:guard<4?5.02f:6.8f)+Vector3.up*(height+2);
            Move(chamber,site.position);
            order.start=-100;
            Write(watch,"check",0f);
            Call(session,"SimulateReef");
            Check(order.start>=0 && order.attacker==guard && (order.target-chamber).sqrMagnitude<.01f,
                "interior sentry has clear attack in its own gallery "+guard);
            var replica=JsonUtility.FromJson<CoopState>(JsonUtility.ToJson(new CoopState{type="court",court=order})).court;
            Check(replica.attacker==guard && replica.Remaining==6 && replica.target==order.target,
                "gallery lunge message round trip "+guard);
            order.start=-100;
        }
        Move(vault+Vector3.up*1.4f+site.rotation*Vector3.forward,vault+Vector3.up*.46f);
        var mat=obj.GetComponentInChildren<MeshRenderer>().sharedMaterial;
        Check(mat.GetTexture("_BumpMap") && mat.GetTexture("_MetallicGlossMap") && mat.GetTexture("_OcclusionMap") &&
            mat.GetTexture("_EmissionMap") && mat.GetTexture("_BaseMap"),"court surface maps survive import");
        Call(session,"TryDiveAction",1,diver,-2);
        Check(!profile.Surveyed(site.Key) && !order.Cleared,"sealed chest denies a dive request");
        var sprig=(GameObject)Read(mark,"herb");
        var tip=sprig.transform.position+Vector3.up*.46f;
        Call(session,"TryDiveAction",1,diver,-5);
        Check(!profile.Surveyed(site.Key+".herb"),"cannot harvest across court");
        Move(tip+Vector3.up*1.15f,tip);
        Call(session,"TryDiveAction",1,diver,-5);
        Call(session,"TryDiveAction",1,diver,-5);
        Check(profile.Surveyed(site.Key+".herb") && profile.Expedition.airLeaf+profile.Expedition.shadeBud==1,
            "aimed plant harvest uses one personal receipt");
        Move(vault+Vector3.up*1.4f+site.rotation*Vector3.forward,vault+Vector3.up*.46f);
        var sentryTest=new System.Func<Vector3,float,bool>((p,r)=>(p-site.position).sqrMagnitude<380);
        for(int i=0;i<6;i++)
        {
            Check((bool)Call(session,"HitSentry",diver,300f,sentryTest) && order.Remaining==5-i,"hit court guard "+i);
            if(i==1 || i==4)
            {
                Call(session,"TryDiveAction",1,diver,-2);
                Check(!profile.Surveyed(site.Key),"interior patrol still seals treasury");
            }
        }
        Check(order.Cleared && JsonUtility.FromJson<CoopState>(JsonUtility.ToJson(new CoopState{type="court",court=order})).court.Cleared,
            "court clear replicated");
        Call(session,"TryDiveAction",1,diver,-2);
        Check(profile.Surveyed(site.Key) && profile.ChartActive(sea.FloorSeed),"clear six guards and open map");
        var point=profile.Expedition.chartPoint;
        var earned=profile.Balance;
        Call(session,"TryDiveAction",1,diver,-2);
        Call(session,"TryDiveAction",1,diver,-6);
        Check(profile.Balance==earned && profile.Expedition.hoards==0,"deny chest replay and distant treasure");
        profile.Load(save);
        Check(profile.ChartActive(sea.FloorSeed) && !profile.ChartActive(sea.FloorSeed+1) &&
            (point-site.position).magnitude>20 && Mathf.Abs(point.y-Seafloor.Height(point))<.05f,"map survives reload on the right seabed");
        if(profile.ChartActive(sea.FloorSeed))
        {
            var journal=profile.GetComponent<FishingHUD>();
            journal.Show(false);
            Write(journal,"showingMap",true);
            Call(journal,"Refresh");
            var chart=((VisualElement)Read(journal,"view")).Q("treasure-chart");
            Check(chart!=null && chart.style.display.value==DisplayStyle.Flex,"chart visible in journal");
            Write(journal,"showingMap",false);
            journal.Close();
            Move(point+Vector3.up*1.4f+Vector3.back,point+Vector3.up*.53f);
            Stream();
            Call(session,"DisplayReef");
            Check((GameObject)Read(session,"treasure"),"mapped chest exists");
            Call(session,"TryDiveAction",1,diver,-6);
            Call(session,"TryDiveAction",1,diver,-6);
            Check(profile.Expedition.hoards==1 && profile.Balance==earned+site.catchValue*3 &&
                !profile.ChartActive(sea.FloorSeed),"one mapped payout with whetstone");
        }
        Check(profile.Harvest("plant",true) && !profile.Harvest("plant",true),"one harvest per sprig");
        Check(!profile.CargoAction("brew",1),"no brewing underwater");
        Check(!profile.CargoAction("craft",0) && !profile.Crafted(0),"no forging underwater");
        motor.SetNetworkState(false,true,0);
        motor.RestoreMotion(profile.StationPoint(Station.Storage),Vector3.zero,0,1,1,profile.Boat.GetComponent<Rigidbody>());
        Check(profile.CargoAction("brew",1) && profile.CargoAction("brew",0) && !profile.CargoAction("brew",1),
            "brew both recipes at storage without stacking");
        vitals.ApplyNetworkState(vitals.MaximumOxygen*.2f,10);
        Check(profile.UseDose(false) && !profile.UseDose(false) && profile.UseDose(true) && !profile.UseDose(true),"single-use potions");
        var supplies=profile.Expedition;
        supplies.airLeaf=6; supplies.shadeBud=5;
        profile.SetExpedition(supplies);
        var bag=profile.GetComponent<PlayerInventory>();
        Check(!profile.CargoAction("craft",1) && !profile.CargoAction("craft",-1) &&
            !profile.CargoAction("craft",2),"spear requires knife and valid recipe");
        Check(profile.CargoAction("craft",0) && !profile.CargoAction("craft",0) &&
            profile.Expedition.airLeaf==4 && profile.Expedition.shadeBud==3 &&
            Mathf.Approximately(profile.WeaponDamage(22,true,false),30.8f),"knife cost and whetstone stacking");
        Check(profile.CargoAction("craft",1) && !profile.CargoAction("craft",1) && profile.ThrowRange==29 &&
            profile.Expedition.airLeaf==0 && profile.Expedition.shadeBud==0 &&
            Mathf.Approximately(profile.WeaponDamage(46,false,true),61.6f) &&
            Mathf.Approximately(profile.WeaponDamage(32,false,false),35.2f),"spear throw bonus excludes thrust");
        for(int itemIndex=0;itemIndex<2;itemIndex++)
        {
            var definition=ItemDefinition.FieldWeapon(itemIndex);
            var forgedIcon=definition.IconAt(0,profile);
            Check(forgedIcon && forgedIcon!=definition.Icon && definition.IconAt(0)==definition.Icon,
                "crafted hotbar icon is personal "+itemIndex);
        }
        float detection=profile.DetectionFactor;
        for(int n=1;n<=FishingProfile.Treasures.Length;n++)
        {
            var found=profile.Expedition;
            found.chartSeed=sea.FloorSeed;
            found.chartValue=10;
            profile.SetExpedition(found);
            string name=n<FishingProfile.Treasures.Length ? FishingProfile.Treasures[n].title : "Royal chest";
            Check(profile.OpenHoard(sea.FloorSeed).StartsWith(name) && profile.OpenHoard(sea.FloorSeed)==null,
                "one treasure per chart "+name);
        }
        var leaves=profile.Expedition.airLeaf;
        Check(profile.Harvest("bonus",false) && profile.Expedition.airLeaf==leaves+2 &&
            Mathf.Approximately(profile.SpearSpeed,1.2f) && Mathf.Approximately(profile.DetectionFactor,.85f*detection),
            "permanent harvest, cast and stealth perks");
        vitals.ApplyNetworkState(vitals.MaximumOxygen*.2f,10);
        Check(profile.CargoAction("brew",0) && profile.UseDose(false) && Mathf.Abs(vitals.OxygenNormalized-.7f)<.01f,
            "diver bell improves second wind");
        profile.Load(save);
        Check(profile.Expedition.ForgeMask==3 && profile.Expedition.hoards==6 &&
            bag.Slots.Count(s=>!s.IsEmpty && s.Item.Weapon!=0)==2,"crafted equipment and treasures survive rejoin");
        Check(FishSchool.GuardRisk(FishRarity.Exceptional,120,100,false)>FishSchool.GuardRisk(FishRarity.Rare,105,100,false)
            && CoopSession.ExposureRisk(false,0,false)==0 && CoopSession.ExposureRisk(true,4,true)>.95f,"value and hiding risk");
        var cave=sites.FirstOrDefault(s=>s.entry.id=="geode");
        if(cave.entry!=null)
        {
            Move(cave.position+Vector3.up*1.5f,cave.position);
            Stream();
            Check((bool)Call(session,"RockCover",motor.View.position),"real grotto roof grants cover");
        }
        motor.SetNetworkState(wet,grounded,0);
        motor.RestoreMotion(oldPos,Vector3.zero,0,1,1,platform);
        motor.View.rotation=oldRot;
        vitals.ApplyNetworkState(oxygen,depth);
        Stream();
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
        TestMermaidCourts(session,profile,motor);
        profile.Load(save);
        TestReturnAndHuntHints(profile,motor,sites);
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
                if(j==0)
                {
                    var w=((System.Array)Read(session,"watches")).GetValue(i);
                    void Swim(Vector3 p)
                    {
                        motor.transform.position+=p-motor.View.position;
                        motor.SetNetworkState(true,false,.3f);
                        vitals.ApplyNetworkState(oldAir,11);
                        Physics.SyncTransforms();
                    }
                    var prize=site.prizes[j];
                    Swim(prize);
                    // Follow a continuous chase from the patrol with the diver exposed.
                    // Skip the detection delay, but exercise steering and the full windup.
                    var rig=GuardianAttack.For(h.kind);
                    Check(rig && rig.call && rig.catchSound && rig.stress && rig.impact &&
                        rig.warning==1.5f && rig.thrash==3 && rig.damage==.5f && rig.cooldown==15 &&
                        rig.protection==8,"guardian configuration "+h.name);
                    void ResetStrike()
                    {
                        Call(session,"ClearAttacks");
                        health.Revive();
                        Write(w,"ready",0f);
                        Write(diver,"concealed",false);
                        Write(diver,"unseenFor",0f);
                    }
                    ResetStrike();
                    float priorHealth=health.CurrentHealth;
                    void Pursuit(int trial)
                    {
                        ResetStrike();
                        Swim(site.prizes[trial]);
                        int steps=0, tells=0;
                        int phases=0;
                        byte beforeRecovery=255;
                        var pilot=new GuardianPatrol(site);
                        Write(w,"pilot",pilot);
                        var current=pilot.Spawn();
                        Write(w,"pose",current);
                        Write(diver,"zone",i);
                        Write(diver,"suspicion",1f);
                        for(;steps<360 && health.CurrentHealth>=priorHealth;steps++)
                        {
                            // Measure steering on every socket without collecting
                            // the whole hunt before the interaction checks below.
                            Call(session,"ObserveGuardian",diver,i,false,.05f);
                            Call(session,"AdvanceGuardian",i,steps*.05f,.05f);
                            var prior=current.phase;
                            current=(GuardianPose)Read(w,"pose");
                            phases|=1<<current.phase;
                            if(current.phase==GuardianAttack.Telegraph)tells++;
                            if(current.phase==GuardianAttack.Recover && prior!=current.phase)beforeRecovery=prior;
                        }
                        var endPose=(GuardianPose)Read(w,"pose");
                        var offset=site.prizes[trial]-endPose.position;
                        Debug.Log($"PURSUIT {h.name} {trial} {steps*.05f:F1}s {priorHealth-health.CurrentHealth} damage, tell {tells} range {offset.magnitude:F1} aim {Vector3.Dot(endPose.forward,offset.normalized):F2} state {Read(diver,"alarm")} seed {site.seed} phases {phases:X} recovery from {beforeRecovery} relic {site.prizes[trial]}");
                        Check(steps<360 && tells>=29 && health.CurrentHealth==priorHealth*.5f,
                            "patrol reaches exposed diver "+h.name+" / "+trial);
                        health.ApplyNetworkState(priorHealth);
                    }
                    for(int trial=0;trial<site.prizes.Length;trial++)Pursuit(trial);
                    if(h.kind is Legend.Kraken or Legend.Megalodon)
                    {
                        // The current chart still generates the shark's old collision.
                        // The wreck landmark replaced the other court, so install a
                        // locked portico in this isolated map for the vertical sweep.
                        bool shark=h.kind==Legend.Megalodon;
                        int slot=shark ? 3 : 4;
                        var original=site;
                        var habitat=sea.HuntingGrounds;
                        int originalSeed=sea.FloorSeed;
                        try
                        {
                            sea.FloorSeed=shark ? 82407982 : 1404509632;
                            if(!shark)
                            {
                                var bare=new LegendGrounds(sea,h);
                                var footprint=bare.prizes[slot];
                                float unraised=sea.Settings.waterLevel-h.depth+footprint.y-bare.center.y;
                                float headroom=motor.View.position.y-motor.transform.position.y;
                                var cell=new Vector3Int(Mathf.FloorToInt(footprint.x/24),0,Mathf.FloorToInt(footprint.z/24));
                                var portico=new Seafloor.Site {
                                    cell=cell,seed=sea.FloorSeed,entry=DiscoveryCatalog.Current.entries.First(x=>x.id=="portico"),
                                    position=new Vector3(footprint.x,unraised-headroom-20.15f,footprint.z),rotation=Quaternion.identity
                                };
                                Call(sea.Discoveries,"Reset",sea);
                                ((IDictionary)Read(sea.Discoveries,"candidates"))[cell]=portico;
                                ((IDictionary)Read(sea.Discoveries,"resolved"))[cell]=portico;
                            }
                            sea.HuntingGrounds=LegendHunt.All.Select(hunt=>new LegendGrounds(sea,hunt)).ToArray();
                            sites[i]=site=sea.HuntingGrounds[i];
                            var point=site.prizes[slot];
                            var ruin=Seafloor.At(sea,point.x,point.z,0);
                            var oldFeet=point-Vector3.up*(site.center.y-sea.Settings.waterLevel+h.depth+
                                motor.View.position.y-motor.transform.position.y);
                            // The portico interrupts a sideways sweep at the tower,
                            // while the Kraken's longer vertical swing hits the roof.
                            var down=Vector3.down*rig.sweep.y;
                            var planar=Vector3.ProjectOnPlane(oldFeet-ruin.position,Vector3.up);
                            Check(MermaidCourt.IsCastle(ruin) && (shark
                                    ? planar.magnitude<MermaidCourt.Radius && oldFeet.y<ruin.position.y+MermaidCourt.Roof
                                    : (MermaidCourt.Passage(profile,oldFeet,down)-down).sqrMagnitude>=.49f),
                                h.name+" unraised trajectory conflicts with a locked court");
                            Check(point.y>ruin.position.y+MermaidCourt.Roof+2.9f,
                                h.name+" relic keeps a held diver above the closed court");
                            Pursuit(slot);
                        }
                        finally
                        {
                            sea.FloorSeed=originalSeed;
                            Call(sea.Discoveries,"Reset",sea);
                            sea.HuntingGrounds=habitat;
                            sites[i]=site=original;
                            Write(w,"pilot",new GuardianPatrol(site));
                        }
                    }
                    Swim(prize);
                    Write(diver,"zone",-1);
                    GuardianPose State() => (GuardianPose)Read(w,"pose");
                    void Tick(float time) => Call(session,"AdvanceGuardian",i,time,.05f);
                    void Windup()
                    {
                        ResetStrike();
                        Swim(prize);
                        Write(w,"pose",new GuardianPose{index=(byte)i,position=motor.transform.position+Vector3.up-Vector3.forward*4,forward=Vector3.forward});
                        long beforeHold=profile.Relics;
                        Call(session,"ObserveGuardian",diver,i,false,4f);
                        Call(session,"Sense",diver,i,false,.2f);
                        Check((byte)Read(diver,"alarm")==255 && profile.Relics==beforeHold,
                            "spotted diver must still complete the hold "+h.name);
                        Tick(1f);
                        Check(State().phase==2,"committed attack tell "+h.name);
                        Call(session,"Sense",diver,i,false,.3f);
                        Check((byte)Read(diver,"alarm")==255 && profile.Relics==ledger && State().phase==2,
                            "spotted diver retrieves exactly once during windup "+h.name);
                    }
                    Windup();
                    float hp=health.CurrentHealth;
                    for(int k=1;k<=44;k++)Tick(1+k*.05f);
                    Check(motor.InGuardianAttack && health.CurrentHealth==hp,"grab holds without damage "+h.name);
                    var start=motor.transform.position;
                    motor.StepNetworkInput(Vector2.up,1,0,0,true,.05f);
                    Check(motor.transform.position==start,"input blocked while held");
                    int releaseFrame=45;
                    while(releaseFrame<=115 && State().phase!=GuardianAttack.Throw)
                        Tick(1+releaseFrame++*.05f);
                    float expected=rig.warning+rig.lunge+rig.clasp+rig.thrash;
                    Check((releaseFrame-1)*.05f>=expected-.001f && (releaseFrame-1)*.05f<=expected+.16f,
                        "release follows configured animation "+h.name);
                    Check(State().phase==GuardianAttack.Throw && health.CurrentHealth==hp*.5f &&
                        health.GuardianShield,"release event pays once "+h.name);
                    Check(Mathf.Abs(health.GuardianShieldUntil-Time.time-8)<.01f &&
                        Mathf.Abs((float)Read(w,"ready")-(1+(releaseFrame-1)*.05f)-15)<.01f,
                        "eight seconds protected and fifteen seconds before rearming "+h.name);
                    health.ApplyDamage(25);
                    for(int k=releaseFrame;k<139;k++)Tick(1+k*.05f);
                    Check(!motor.InGuardianAttack && health.CurrentHealth==hp*.5f && motor.SwimControl<1 &&
                        State().phase==GuardianAttack.Recover,"shield, recovery and control blend "+h.name);
                    Windup();
                    Swim(prize+Vector3.right*3.1f);
                    Tick(2.5f);
                    Tick(3.5f);
                    Check(health.CurrentHealth==hp && State().phase==GuardianAttack.Recover &&
                        !motor.InGuardianAttack,"sidestep dodges a committed bite "+h.name);
                    {
                        Check((float)Read(w,"ready")<7f,"quick retry on a miss "+h.name);
                        ResetStrike();
                        Swim(prize);
                        Write(w,"pose",new GuardianPose{index=(byte)i,position=motor.transform.position+Vector3.up-Vector3.forward*4,forward=Vector3.forward});
                        Write(diver,"suspicion",0f);
                        Write(diver,"grace",0f);
                        for(int step=0;step<7;step++)
                        {
                            Call(session,"Sense",diver,i,false,.05f);
                            Tick(1+step*.05f);
                        }
                        Check(State().phase==GuardianAttack.Telegraph,"front detection within .35 seconds "+h.name);
                        Windup();
                        for(int frame=1;frame<=40;frame++)
                        {
                            float seconds=frame*.05f;
                            if (!motor.InGuardianAttack) Swim(prize+Vector3.right*((seconds-.95f)*3.2f));
                            Tick(1+seconds);
                        }
                        Check(motor.InGuardianAttack,"intercept a steady swimmer "+h.name);
                        Windup();
                        // A 144 Hz host receives an 18 Hz guest's movement in steps.
                        for (int frame=1;frame<=288;frame++)
                        {
                            if (!motor.InGuardianAttack && frame%8==0)
                                Swim(prize+Vector3.right*((frame/144f-.95f)*3.2f));
                            Call(session,"AdvanceGuardian",i,1+frame/144f,1/144f);
                        }
                        Check(motor.InGuardianAttack,"intercept a guest between owner packets "+h.name);
                        Windup();
                        for (int frame=1;frame<=40;frame++)
                        {
                            float seconds=frame*.05f;
                            Swim(prize+Vector3.right*(Mathf.Max(0,seconds-1)*3.2f));
                            Tick(1+seconds);
                        }
                        Check(!motor.InGuardianAttack && State().phase==GuardianAttack.Recover,
                            "commits before a late sidestep "+h.name);
                    }
                    Windup();
                    Tick(2.5f);
                    Tick(3.5f);
                    Check(motor.InGuardianAttack,"interrupt test in jaws");
                    if(i==0)
                    {
                        var rival=((System.Array)Read(session,"watches")).GetValue(1);
                        Write(rival,"pose",new GuardianPose{index=1,position=prize-Vector3.forward*4,forward=Vector3.forward});
                        Write(diver,"zone",1);
                        Call(session,"AdvanceGuardian",1,4f,.05f);
                        Check(((GuardianPose)Read(rival,"pose")).phase!=GuardianAttack.Telegraph && motor.InGuardianAttack,
                            "another guardian cannot acquire a captive");
                        Write(diver,"zone",0);
                    }
                    Call(session,"ClearAttacks");
                    Check(!motor.InGuardianAttack && health.CurrentHealth==hp,"interruption releases without damage");
                    if(i==0)
                    {
                        // Use a disposable health component to avoid invoking the
                        // live player's death drops or changing a saved inventory.
                        var dummy=new GameObject("Low health attack check").AddComponent<PlayerHealth>();
                        dummy.ApplyNetworkState(24);
                        int deaths=0;
                        dummy.Died+=()=>deaths++;
                        dummy.GuardianHit(.5f,8);
                        dummy.GuardianHit(.5f,8);
                        Check(deaths==1 && dummy.IsDead && dummy.CurrentHealth==0,"lethal throw exactly once");
                        Destroy(dummy.gameObject);
                        var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);
                        wall.transform.position=motor.transform.position+Vector3.up+Vector3.forward*1.6f;
                        wall.transform.localScale=new Vector3(4,4,.14f);
                        Physics.SyncTransforms();
                        var from=motor.transform.position;
                        Check(!motor.SweepGuardian(from+Vector3.forward*3,.1f) &&
                            motor.transform.position.z<from.z+1.6f,"thin barrier stops a throw");
                        wall.SetActive(false);
                        Destroy(wall);
                        var bed=from;
                        bed.y=Seafloor.Height(from)+.12f;
                        Check(Seafloor.SwimMotion(bed,Vector3.down*.18f,1.8f).y>=-.001f,"cast stops above seabed");
                        var line=new Vector3(0,-49.8f,0);
                        Check((line+BoatTestPlayer.LimitCast(line,Vector3.down*3,0,50,1.8f)).y>=-50 &&
                            BoatTestPlayer.LimitCast(Vector3.down*51,Vector3.up,0,50,1.8f).y>0,"density limit allows escape only");
                    }
                    Windup();
                    Swim(site.shelters[0]);
                    Call(session,"Sense",diver,i,true,.2f);
                    Tick(2.5f);
                    Check((byte)Read(diver,"alarm")==254 && health.CurrentHealth==hp && !motor.InGuardianAttack,"cover cancels committed attack "+h.name);
                    Call(session,"Sense",diver,i,true,1.6f);
                    Check((byte)Read(diver,"alarm")==253 && (float)Read(diver,"suspicion")==0,"lose pursuit after hiding "+h.name);
                    Swim(prize);
                    Write(w,"pose",new GuardianPose{position=prize+Vector3.right*10,forward=Vector3.right});
                    Call(session,"Sense",diver,i,false,.55f);
                    Check(profile.Relics==ledger,"leaving cover cannot grant a spent relic again "+h.name);
                    Call(session,"Sense",diver,-1,false,.1f);
                }
                else if(j==1)
                {
                    var prize=site.prizes[j];
                    var watch=((System.Array)Read(session,"watches")).GetValue(i);
                    motor.transform.position+=prize-motor.View.position;
                    Physics.SyncTransforms();
                    Write(watch,"pose",new GuardianPose{position=prize+Vector3.right*31,forward=Vector3.right});
                    Call(session,"Sense",diver,i,false,.18f);
                    Check(profile.Relics==ledger-bit,"no drive-by grab "+h.name);
                    Call(session,"Sense",diver,i,false,.35f);
                    Check(profile.Relics==ledger,"server recovers a relic "+h.name);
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
                Check(site.prizes.All(p=>LegendGrounds.OpenWater(site.center,p)),
                    "seed "+n+" visible relic circuit "+h.name);
                float safe=profile.Catalog.suits[h.tier-2].safeDepth;
                Check(site.prizes.All(p=>sea.Settings.waterLevel-p.y<safe && p.y>Seafloor.Height(p)+1 &&
                    (site.center-p).magnitude<25 && site.shelters.Any(s=>(s-p).magnitude<11 && LegendGrounds.OpenWater(p,s)) &&
                    site.shelters.All(s=>(s-p).magnitude>2.46f)),"seed "+n+" navigable "+h.name);
            }
        }
        sea.FloorSeed=seed;
        LegendReview();
    }

    // Every connection now starts on land. The moored hull is a projection of
    // the saved passage. Launch it before measuring or changing its world pose.
    void CheckOldStrait(CoopSession session,Vector3 launch)
    {
        var sea=OceanRenderer.Active;
        var vault=sea.vault;
        var site=vault?.sound;
        Check(sea.FloorSeed==MarigoldSeed && site!=null && site.teeth!=default,"Marigold chart generated");
        if(site==null || site.teeth==default)return;
        bool Clear()=>site.teeth!=default && !FarSound.BlocksLane(site.teeth,site.Sightline,launch.x,10);
        Check(Clear(),"new chart keeps every stack out of the launch lane");

        // The old generator selected the 64 m, 30 degree candidate. Its
        // left stack was on deck at spawn 3. Simulate a previously saved chart.
        var quay=site.quay;
        site.teeth=site.Rim+Quaternion.Euler(0,30,0)*Vector3.left*64;
        // A changed coastline may put the same seed's quay farther down the
        // lane. Keep the saved left stack on the launch line in that case.
        if(Mathf.Abs(site.Stack(0).x-launch.x)>=2.1f)
        {
            float dx=launch.x-site.Rim.x;
            float span=FarSound.StackSpacing;
            float radius=Mathf.Max(64,Mathf.Abs(dx));
            float theta=Mathf.Atan2(span,radius)+Mathf.Asin(dx/Mathf.Sqrt(radius*radius+span*span));
            site.teeth=site.Rim+new Vector3(Mathf.Sin(theta),0,Mathf.Cos(theta))*radius;
        }
        Check(!Clear() && Mathf.Abs(site.Stack(0).x-launch.x)<2.1f,"legacy outer stack intersects course");
        int revision=site.revision;
        Call(session,"ShipTeeth",vault,site);
        Check(Clear() && site.quay==quay && site.revision==revision+1,"repair obstructed chart without moving quay");
        var repaired=site.teeth;
        Call(session,"ShipTeeth",vault,site);
        Check(site.teeth==repaired && site.revision==revision+1,"clear chart stays put on next update");
        Physics.SyncTransforms();
    }

    void Sail(CoopSession session,BoatTestPlayer motor)
    {
        var p=motor.GetComponent<FishingProfile>();
        var peer=((IDictionary)Read(session,"peers"))[1];
        Check(p.AtHarbor && p.Boat.PassagePoint.HasValue,"harbor keeps passage position");
        Call(session,"LeavePier",Call(session,"CrewFor",0));
        Call(session,"SetSail",peer);
        Physics.SyncTransforms();
        Check(!p.AtHarbor && !p.Boat.PassagePoint.HasValue,"left pier for open water");
    }

    IEnumerator VerifyRejoin()
    {
        DontDestroyOnLoad(gameObject);
        int slot=DiveDisplay.SaveSlot;
        string key=DiveDisplay.SlotKey(slot);
        Check(slot>1000000 && !DiveDisplay.WorldSlots.Contains(slot),"isolated host save");
        if(fails!=0){EditorApplication.Exit(1); yield break;}
        for(int k=0;k<2;k++)
        {
            for(int f=0;f<14;f++)yield return null;
            var session=FindAnyObjectByType<CoopSession>();
            var motor=FindAnyObjectByType<BoatTestPlayer>();
            var vessel=GameObject.Find("Boat").GetComponent<BoatPrefab>();
            var body=vessel.GetComponent<Rigidbody>();
            Check(Read(session,"secondary")==null,"no extra hull after co-op reload");
            Sail(session,motor);
            for(int f=0;f<4;f++)yield return null;
            if(k==0)
            {
                body.position=new Vector3(body.position.x,body.position.y,542.75f);
                // Simulate leaving mid-passage, between autosaves.
                vessel.AnchorDown=0;
                vessel.Underway=true;
                session.enabled=false;
                yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("OceanTest");
                continue;
            }
            Check(Mathf.Abs(body.position.z-542.75f)<.02f && vessel.ResumedRoute,"primary route survives scene reload");
            Check(!vessel.Underway && vessel.AtRest,"rejoin moored");
            Check(motor.DeckFrame==vessel.transform && !motor.IsSwimming,"host on restored deck");
            Debug.Log($"REJOIN primary {body.position:F2} diver {motor.transform.position:F2}");
            session.enabled=false;
        }
        foreach(string suffix in new[]{".inventory.cargo",".inventory.second.cargo",".shelfSeed",".inventory",".profile.solo"})
            PlayerPrefs.DeleteKey(key+suffix);
        PlayerPrefs.Save();
        Debug.Log("REJOIN DONE "+checks+" checks, "+fails+" failed.");
        EditorApplication.Exit(fails==0?0:1);
    }

    IEnumerator Start()
    {
        if(SessionState.GetBool("fleetRejoin",false))
        {
            SessionState.EraseBool("fleetRejoin");
            yield return VerifyRejoin();
            yield break;
        }
        if(!DiveDisplay.Active)new GameObject("QA").AddComponent<DiveDisplay>();
        for(int i=0;i<9;i++)yield return null;
        Time.captureDeltaTime=1f/30;
        var profile=FindAnyObjectByType<FishingProfile>();
        var motor=profile.GetComponent<BoatTestPlayer>();
        var interaction=profile.GetComponent<DiveInteraction>();
        bool hadHold=PlayerPrefs.HasKey(DiveBindings.HoldBoardPreference);
        int originalHold=PlayerPrefs.GetInt(DiveBindings.HoldBoardPreference,1);
        DiveBindings.SetHoldToBoard(true);
        Check(DiveBindings.BoardHint(interaction.InteractKey)=="Press or hold [E] to board","hold boarding prompt uses interact");
        var boardPress=new BoardPressLatch();
        boardPress.Observe(true,true,true,true);
        Check(boardPress.Take(false) && !boardPress.Take(false),"arriving at valid board range sends one held request");
        boardPress.Observe(true,true,false,false);
        boardPress.Observe(true,true,true,true);
        Check(boardPress.Take(false),"release rearms held boarding");
        boardPress.Observe(true,false,true,true);
        boardPress.Observe(true,true,true,false);
        Check(!boardPress.Take(false),"menu or interrupted hold cannot board");
        DiveBindings.SetHoldToBoard(false);
        boardPress.Observe(false,true,true,true);
        Check(!boardPress.Take(false) && boardPress.Take(true) && DiveBindings.BoardHint(interaction.InteractKey)=="Press [E] to board",
            "disabled hold preserves fresh press boarding and prompt");
        if(hadHold)PlayerPrefs.SetInt(DiveBindings.HoldBoardPreference,originalHold);
        else PlayerPrefs.DeleteKey(DiveBindings.HoldBoardPreference);
        PlayerPrefs.Save();
        DiveBindings.Load();
        var promptLabel=(UnityEngine.UI.Text)Read(interaction,"prompt");
        Check(promptLabel.font==Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") &&
              promptLabel.fontStyle==FontStyle.Bold && promptLabel.resizeTextForBestFit,"bold HUD interaction font");
        var boat=profile.Boat;
        var hull=boat.transform;
        var body=boat.GetComponent<Rigidbody>();
        var session=FindAnyObjectByType<CoopSession>();
        var env=FindAnyObjectByType<UnderwaterEnvironment>();
        Sail(session,motor);
        for(int f=0;f<4;f++)yield return null;
        env.SetHour(OceanRenderer.Active,15.65f);
        motor.ServerControlled=true;
        profile.Load(null);
        Check(boat.AtRest && !boat.TransitGuard && !boat.Underway,"moored at launch");
        CheckIceWake();
        CheckExpansion(FindAnyObjectByType<FishSchool>());
        TestLegends(session,profile,motor);
        CheckOpenWater(session,motor);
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
            TestMilestones(profile);
            yield return CheckSuitHints(profile,motor);
            TestCrews(session,profile,FindAnyObjectByType<FishSchool>());
            yield return CheckNetcode(session);
            Debug.Log("CREWS DONE "+checks+" checks, "+fails+" failed.");
            EditorApplication.Exit(fails==0?0:1);
            yield break;
        }
        TestTargetedGrants(profile);
        yield return CheckAdminLayout(session);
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
            // Only the nursery is a descending staircase on the finite chart.
            // The central approach crosses beaches and rises out of trenches.
            if(stage<2)
            {
                float fall=bed-Seafloor.Height(new Vector3(0,0,Shelf(stage+1)));
                Check(fall>5 && fall<30,"nursery drop "+stage+" / "+fall);
            }
            Check(float.IsFinite(bed),"finite seabed "+stage);
        }
        for(int id=1;id<Soundings.Count;id++)
        {
            var point=Soundings.Position(id);
            float depth=OceanRenderer.Active.Settings.waterLevel-Seafloor.Height(point);
            Check(Mathf.Abs(depth-Soundings.TargetDepth(id))<2,"mapped depth "+Soundings.Name(id)+" / "+depth);
        }
        Check(Seafloor.Height(new Vector3(0,0,2850))>Seafloor.Height(Soundings.Position(8))+1200,
            "shallow water beyond the rift");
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
                // A teleport only fetches two or three tiles on its first frame.
                // Let the camera straddle tile boundaries with a fully loaded neighbourhood.
                int frames=file=="DescentSounding"?9:(file=="DescentVillage" || file=="DescentCourt")?9:1;
                for(int stream=0;stream<frames;stream++)Call(OceanRenderer.Active.GetComponent<Seafloor>(),"LateUpdate");
            }
            if(file.StartsWith("Encounter"))Call(env,"LateUpdate");
            cam.Render();
            RenderTexture.active=rt;
            var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGBA32,false);
            tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
            if(file=="EncounterBelljaw")
            {
                var sample=tex.GetPixels32();
                Check(sample.Count(c=>c.r>134 && c.g>60 && c.b<c.r*.67f)>120 &&
                    sample.Count(c=>c.b>52 && c.g>38 && c.r<c.b*.68f)>1300 &&
                    sample.Count(c=>c.r>130 && c.b>130 && c.g<15)<100,"mimic pigment and light organs");
            }
            if(file=="DescentSounding")
            {
                var scan=tex.GetPixels32();
                int returns=scan.Count(c=>c.g>62 && c.b>62 && c.r<c.g*.63f);
                int gold=scan.Count(c=>c.r>171 && c.r>c.g*1.18f && c.b<c.g*.76f);
                Check(returns>scan.Length*.012f && gold>60,"sonar terrain "+returns+" and specimen "+gold);
            }
            if(file is "VistaLunarCatch" or "VistaLunarDeep" or "VistaOrdinaryCatch" or "VistaLunarFace" or "VistaLunarFlank"
                or "VistaLunarIce" or "VistaLunarIceDeep")
            {
                // Test the rendered fish too. A mask imported from the wrong
                // channel binds successfully but produces no luminous marks.
                var pixels=tex.GetPixels32();
                int red=0;
                for(int y=tex.height/3;y<tex.height*2/3;y++)
                for(int x=tex.width/3;x<tex.width*2/3;x++)
                {
                    var c=pixels[y*tex.width+x];
                    if(c.r>185 && c.g<75 && c.b<90)red++;
                }
                int limit=tex.width*tex.height/2000;
                if(file=="VistaLunarFlank")
                {
                    int cheek=0, tail=0;
                    for(int y=tex.height*2/5;y<tex.height*3/5;y++)
                    for(int x=0;x<tex.width;x++)
                    {
                        var pixel=pixels[y*tex.width+x];
                        if(pixel.r<185 || pixel.g>75 || pixel.b>90) continue;
                        if(x>tex.width*.715f)cheek++;
                        if(x<tex.width*.28f)tail++;
                    }
                    Check(cheek>limit && tail>limit,"lunar markings reach cheek and tail");
                }
                Check(file=="VistaOrdinaryCatch" ? red<limit : red>limit && red<tex.width*tex.height/14,
                    file+" Blood Moon markings, red pixels "+red);
            }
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
        {
            var locations=new System.Collections.Generic.List<Seafloor.Site>();
            Seafloor.Nearby(waterScene,Vector3.zero,480,locations);
            var site=locations.Where(MermaidCourt.IsCastle).OrderBy(o=>Mathf.Abs(o.depth-38)).FirstOrDefault();
            if(site.entry!=null)
            {
                var hall=MermaidCourt.Create("Court",null);
                hall.transform.position=site.position;
                var casket=MermaidCourt.Create("Hoard",hall.transform);
                casket.transform.localPosition=site.CacheOffset(0);
                var sentry=new SirenVisual(hall.transform);
                sentry.Pose(site.position+new Vector3(1.35f,2,20),Vector3.back,9,1,false,false);
                var lens=site.position+new Vector3(-7,16,38);
                Picture("DescentCourt",hull.InverseTransformPoint(lens),hull.InverseTransformPoint(site.position+Vector3.up*9.4f),68);
                sentry.Pose(site.Point(0)+new Vector3(-1.3f,1.97f,-.42f),Vector3.back,6,1,false,false);
                Picture("DescentVault",hull.InverseTransformPoint(site.Point(0)+new Vector3(.64f,2.05f,-7.59f)),
                    hull.InverseTransformPoint(site.Point(0)+Vector3.up*2.12f),69);
                sentry.Dispose();
                hall.SetActive(false);
                Destroy(hall);
            }
        }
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
        TestExpedition(profile);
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
        float priorSolar=waterScene.SolarOffset;
        foreach(string name in new[]{"Winter","Autumn","Blood","Fog"})
        {
            for(int j=0;j<1800;j++)
            {
                float shift=j*13f;waterScene.SolarOffset=shift-waterScene.WaveTime;
                var c=waterScene.Climate;
                float hour=Mathf.Repeat(9+shift/50,24);
                bool match=name=="Blood"?c.moon>.97f && c.mist<.05f && hour>20 && hour<22:
                    hour>9 && hour<15 && (name=="Fog"?c.mist>.96f:(name=="Winter"?c.winter:c.autumn)>.98f && c.mist<.05f);
                if(!match)continue;
                var from=new Vector3(0,2.87f,13);
                var aim=name=="Blood"?Quaternion.Euler(hour*15-90,((Quaternion)Read(env,"sunRotation")).eulerAngles.y,0)*Vector3.forward: new Vector3(1,-.047f,.12f);
                Picture("Vista"+name,hull.InverseTransformPoint(from),hull.InverseTransformPoint(from+aim),68);
                if(name=="Winter")
                {
                    var origin=hull.position;
                    var previousTime=waterScene.NetworkTimeOffset;
                    float tripStart=waterScene.WaveTime;
                    void WakePicture(string label,Vector3 eye,Vector3 target)
                    {
                        Picture("VistaWake"+label,hull.InverseTransformPoint(origin+eye),hull.InverseTransformPoint(origin+target),56);
                    }
                    var look=new Vector3(6,10,8);
                    var aft=new Vector3(0,0,-10);
                    WakePicture("Bow",new Vector3(0,2,-.25f),new Vector3(0,1,10));
                    WakePicture("Still",look,aft);
                    try
                    {
                        // Travel with the boat, then stop. Keep the sun and lens fixed.
                        for(int step=0;step<=8;step++)
                        {
                            hull.position=origin+Vector3.forward*((step-8)*6);
                            waterScene.NetworkTimeOffset=previousTime+step;
                            waterScene.SolarOffset=shift-waterScene.WaveTime;
                            Call(waterScene,"PublishClimate");
                        }
                        foreach(int wait in new[]{0,16,34})
                        {
                            waterScene.NetworkTimeOffset=previousTime+8+wait;
                            waterScene.SolarOffset=shift-waterScene.WaveTime;
                            WakePicture(wait.ToString(),look,aft);
                        }
                        var draw=(MaterialPropertyBlock)Read(waterScene,"properties");
                        var wakeMap=(Texture2D)draw.GetTexture("_IceCrossings");
                        var cut=wakeMap.GetPixels().Where(p=>p.g>0).ToArray();
                        Check(cut.Length>=95 && cut.Length<=97 && cut.All(p=>p.b<origin.z*2 &&
                            p.a<=tripStart+8.01f && p.a>tripStart && waterScene.WaveTime-p.a>32),
                            "only sailed water marked, expires at anchor");
                    }
                    finally
                    {
                        hull.position=origin;
                        waterScene.NetworkTimeOffset=previousTime;
                        waterScene.SolarOffset=shift-waterScene.WaveTime;
                    }
                }
                if(name=="Blood")
                {
                    var shoal=FindAnyObjectByType<FishSchool>();
                    var at=new Vector3(6,-4,19);
                    var models=shoal.Zones.SelectMany(z=>z.populations).Where(p=>p.species && p.species.HasModel)
                        .Select(p=>p.species).Distinct().ToArray();
                    foreach(bool deep in new[]{false,true})
                    {
                        var display=new GameObject("Lunar school");
                        for(int row=0;row<5;row++)
                        {
                            var model=deep ? PelagicCatalog.All[6+row*37] : models[(row*7)%models.Length];
                            var specimen=(Transform)Call(shoal,"CreateDropBody",model,row==0?1.7f:.79f);
                            specimen.SetParent(display.transform);
                            specimen.SetPositionAndRotation(at+new Vector3(row==0?0:row%2==0?1.17f:-1.17f,
                                row==0?0:row<3?.52f:-.52f,row==0?0:.61f),Quaternion.Euler(0,(deep?-1:1)*(row%2==0?75:-95),0));
                        }
                        Picture(deep?"VistaLunarDeep":"VistaLunarCatch",hull.InverseTransformPoint(at-Vector3.forward*2.13f),
                            hull.InverseTransformPoint(at),43);
                        if(!deep)
                        {
                            // Inspect the snout and both transitions without changing the swim pose.
                            var lead=display.transform.GetChild(0);
                            var facing=lead.rotation;
                            for(int i=1;i<display.transform.childCount;i++)display.transform.GetChild(i).gameObject.SetActive(false);
                            foreach(var shot in new[]{("Face",180f),("Cheek",130f),("Flank",90f)})
                            {
                                lead.rotation=Quaternion.Euler(0,shot.Item2,0);
                                var focus=at+lead.forward*(shot.Item1=="Flank"?0f:.41f);
                                Picture("VistaLunar"+shot.Item1,hull.InverseTransformPoint(focus-Vector3.forward*(shot.Item1=="Face"?1.6f:1.94f)),
                                    hull.InverseTransformPoint(focus),43);
                            }
                            lead.rotation=facing;
                            for(int i=1;i<display.transform.childCount;i++)display.transform.GetChild(i).gameObject.SetActive(true);
                            waterScene.SolarOffset=-waterScene.WaveTime;
                            Picture("VistaOrdinaryCatch",hull.InverseTransformPoint(at-Vector3.forward*2.13f),
                                hull.InverseTransformPoint(at),43);
                            waterScene.SolarOffset=shift-waterScene.WaveTime;
                        }
                        // Exercise both catch flags together on every seed. Waiting
                        // for a natural lunar event can miss its winter overlap.
                        var frost=new MaterialPropertyBlock();
                        foreach(var skin in display.GetComponentsInChildren<Renderer>())
                        {
                            skin.GetPropertyBlock(frost);
                            frost.SetVector("_PelagicWeather",new Vector4(1,0,0,1));
                            skin.SetPropertyBlock(frost);
                            frost.Clear();
                        }
                        Picture(deep?"VistaLunarIceDeep":"VistaLunarIce",hull.InverseTransformPoint(at-Vector3.forward*2.13f),
                            hull.InverseTransformPoint(at),43);
                        display.SetActive(false);
                        Destroy(display);
                    }
                    Check(Shader.GetGlobalVector("_PelagicWeather").w>.95f,"lunar pattern active during Blood Moon");
                }
                break;
            }
            yield return null;
        }
        float priorOffset=waterScene.NetworkTimeOffset;
        float priorWeather=waterScene.WeatherStart;
        // Aim a review camera across the trade lane at the moment of contact.
        foreach(int fate in new[]{2,3})
        {
            const int lane=-1;
            int trip=1;
            while(trip<512 && PassingFleet.Fate(PelagicClimate.Hash(waterScene.FloorSeed^lane*577,trip),false)!=fate)trip++;
            Check(trip<512,"reachable merchant attack "+fate);
            var hash=PelagicClimate.Hash(waterScene.FloorSeed^lane*577,trip);
            float now=128*trip+63.62f-PelagicClimate.Hash(waterScene.FloorSeed,lane)%127;
            waterScene.NetworkTimeOffset=now-Time.time;
            waterScene.WeatherStart=now-12;
            for(int day=0;day<20;day++)
            {
                waterScene.SolarOffset=day*1200+146-now;
                if(waterScene.Climate.mist<.1f && waterScene.Climate.winter<.1f)break;
            }
            var contact=new Vector3(-69+Mathf.Sin(-1.068f)*7,1.7f,43+((hash&256)==0?-1:1)*12.72f);
            Picture(fate==2?"VistaShark":"VistaKraken",hull.InverseTransformPoint(contact+new Vector3(23,2,-9)),
                hull.InverseTransformPoint(contact),43);
            waterScene.NetworkTimeOffset=priorOffset;
            waterScene.WeatherStart=priorWeather;
            waterScene.SolarOffset=priorSolar;
            yield return null;
        }
        var isles=Read(env,"isles");
        var loadedRidges=(CoastTiles[])Read(isles,"ridges");
        Check(loadedRidges.Length==PassageAtlas.Islands.Length,"one lazy slot per chart island");
        var shores=(CoastTiles[])Read(isles,"shores");
        var menuPass=CoastTiles.Load("TarnPass");
        var coastModels=PassageAtlas.Islands.Select(isle=>isle.Summit).Concat(PassageAtlas.Summits)
            .Concat(new[]{"Divide1","Divide4","TarnPass"})
            .Concat(Enumerable.Range(0,PassageAtlas.BankOffset+OffshoreBank.Shapes).Select(i=>"Cay"+i.ToString("00")))
            .Concat(Enumerable.Range(0,OffshoreBank.Shapes).Select(i=>"Skerry"+i)).Distinct().ToArray();
        // Apply both original budgets to every actual draw mesh. Also prove
        // the renderer submitted the complete authored triangle count.
        var islands=coastModels.SelectMany(name=>CoastTiles.Load(name).parts).ToArray();
        Check(menuPass.parts.Length>0 && menuPass.parts.All(m=>m && m.GetIndexCount(0)<4000),"menu mountain pass mesh budgets");
        Check(coastModels.Length>=6 && shores.Length==8 && islands.All(m=>m && m.subMeshCount==1 &&
            m.vertexCount>0 && m.GetIndexCount(0)>0),"coastline uses shared, single-surface meshes");
        Check(islands.All(m=>m.GetIndexCount(0)<=48000 && m.vertexCount<=12000),"island mesh budgets");
        Check(coastModels.All(name=>CoastTiles.Load(name).parts.Sum(m=>(long)m.GetIndexCount(0))==
            CoastMesh.Load(name).GetIndexCount(0)),"all coastline triangles remain in draw meshes");
        Debug.Log($"ISLES {coastModels.Length} models, {islands.Length} draw meshes, largest {islands.Max(m=>m.vertexCount)} vertices, {islands.Max(m=>m.GetIndexCount(0))/3} triangles, menu {menuPass.parts.Max(m=>m.GetIndexCount(0))} indices");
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
        profile.SetAdminBalance(profile.NextSuit.price);
        Check(!profile.CargoAction("suit",2) && profile.CatchesToLevel(4)==30,"Sovereign level lock");
        profile.SetDevLevel(4);
        profile.SetAdminBalance(profile.NextSuit.price - 1);
        Check(!profile.CargoAction("suit",2),"Sovereign funds lock");
        profile.SetAdminBalance(profile.NextSuit.price);
        Check(profile.CargoAction("suit",2) && profile.Balance==0 && profile.Destination==1,"Sovereign sets course");
        var launch=body.position;
        Check(profile.CargoAction("appearance",0) && profile.SuitIndex==1 && profile.Appearance==profile.Catalog.suits[0],"appearance does not downgrade");
        Check(!profile.CargoAction("appearance",2) && !profile.CargoAction("appearance",-1) &&
            profile.Appearance==profile.Catalog.suits[0],"reject locked suits and old random requests without changing the outfit");
        Check(profile.CargoAction("appearance",1) && profile.Appearance==profile.Suit,"equip a chosen unlocked suit");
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
        void PassageStop(bool stopped)
        {
            boat.AnchorDown=BoatPrefab.AnchorsEnabled && stopped ? 1 : 0;
            boat.Underway=!stopped;
            if(!BoatPrefab.AnchorsEnabled)boat.Driver=stopped?0:77;
        }
        PassageStop(true);
        profile.GuideRequest(FishingProfile.Lesson.Skip);
        CheckRoute(BoatPrefab.AnchorsEnabled?"SAIL TO DEEPER WATER":"STEER YOUR BOAT");
        profile.GuideRequest(FishingProfile.Lesson.Restart);
        Check(profile.Destination==1,"tutorial restart preserves marked site");
        CheckRoute("FIRST DIVE");
        profile.GuideRequest(FishingProfile.Lesson.Skip);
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
        CheckRoute(BoatPrefab.AnchorsEnabled?"SAIL TO DEEPER WATER":"STEER YOUR BOAT");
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
        CheckRoute(BoatPrefab.AnchorsEnabled?"SAIL TO DEEPER WATER":"STEER YOUR BOAT");
        Picture("PassageDusk",hull.InverseTransformPoint(nearBuoy+new Vector3(-2,2.72f,-5.1f)),
            hull.InverseTransformPoint(nearBuoy+Vector3.up*1.44f),49);
        env.SetHour(OceanRenderer.Active,15.65f);
        Call(env,"LateUpdate");
        PassageStop(false);
        if(BoatPrefab.AnchorsEnabled)
        {
            boat.WinchLock=BoatPrefab.CrewLock;
            CheckRoute("WAITING FOR CREW");
            boat.WinchLock=null;
        }
        CheckRoute("UNDER WAY");
        Check(!((string)Read(navigator,"copy")).Contains("Anchor in"),"no distant countdown");
        body.position=hull.position=targetPoint-Vector3.forward*(FishingProfile.DropLead+3);
        Stand(0,-1.42f);
        CheckRoute(BoatPrefab.AnchorsEnabled?"APPROACHING BUOY":"UNDER WAY");
        Check(((string)Read(navigator,"copy")).Contains(BoatPrefab.AnchorsEnabled?
            "The boat stops in about 3 m.":"let go to stop"),"stop cue");
        PassageStop(true);
        Call(profile,"TrackDive");
        Check(profile.Destination==1,"stopping early keeps the course");
        PassageStop(false);
        body.position=hull.position=targetPoint-Vector3.forward*(FishingProfile.DropLead-.1f);
        Stand(0,-1.42f);
        CheckRoute(BoatPrefab.AnchorsEnabled?"AUTO ANCHOR":"AT THE BUOY");
        Picture("VistaRail",new Vector3(-.49f,1.45f,.39f),new Vector3(.51f,1.36f,.16f),66);
        Picture("VistaBow",new Vector3(0,1.76f,.6f),new Vector3(-1,1.72f,.87f),63);
        Picture("PassageAboard",hull.InverseTransformPoint(motor.View.position),
            hull.InverseTransformPoint(targetPoint+Vector3.up*1.64f),63);
        Destroy(rt);
        rt=new RenderTexture(1360,800,24,RenderTextureFormat.DefaultHDR);
        Check((int)Read(navigator,"soundedFor")==1,"arrival bell");
        if(BoatPrefab.AnchorsEnabled)
        {
            boat.WinchDirection=1;
            boat.AnchorDown=.4f;
            CheckRoute("LOWERING ANCHOR");
        }
        else
        {
            boat.Driver=0;
            CheckRoute("STOPPING");
        }
        Call(profile,"TrackDive");
        Check(profile.Destination==1,"buoys stay until stopped");
        boat.WinchDirection=0;
        navigator.Dispose();
        body.position=hull.position=targetPoint;
        PassageStop(true);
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
        foreach(string cue in new[]{"KeelKnock","VisorKnock","Undertone","DeadChannel","ShelfSong","OtherBreath","LunarTaps","LunarInhale","LunarNip","LunarRush","GlassCraze","GlassSplit","GlassFail","Regulator","HullStress","CrushAlarm","DeepCall","Distress","Sounding","EchoBlip","Whisper","ShortCircuit"})
            Check(Resources.Load<AudioClip>("DiveSounds/"+cue),"sound "+cue);
        // Open-water portraits and ascent tests must stay clear of the procedural
        // pillar centres at the middle of each 34 m cell.
        var offshore=new Vector3(0,-42,Shelf(5,0));
        foreach(var sound in new[]{"SurfThunder","FalseVoice","VeilSong","VeilCry","Edge","ReelSteel","Patch"})
            Check(Resources.Load<AudioClip>("DiveSounds/"+sound),"storm sound "+sound);
        for(int i=0;i<8;i++) Check(Resources.Load<Texture2D>("Abyss/Kit"+i),"field icon "+i);
        var moonEye=new GameObject("Lunar test eye").transform;
        moonEye.position=offshore;
        Write(session,"moonBearing",Vector3.forward);
        Write(session,"moonSide",1f);
        for (int i=0;i<=40;i++) Call(session,"ShowMoonRush",moonEye,i/60f);
        var mirage=(DeepPredatorVisual)Read(session,"afterimage");
        Check(mirage && mirage.isActiveAndEnabled && !mirage.GetComponentInChildren<Collider>() &&
            !mirage.GetComponentInChildren<Light>().enabled,"lunar apparition has no hitbox or physical light");
        Picture("VistaLunarRush",hull.InverseTransformPoint(offshore),hull.InverseTransformPoint(offshore+Vector3.forward),73);
        Call(session,"ShowMoonRush",moonEye,1.05f);
        Check(mirage && !mirage.gameObject.activeSelf,"lunar rush dissolves");
        Call(session,"EndMoon");
        Destroy(moonEye.gameObject);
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
        singer.root.gameObject.SetActive(false);
        singer.Dispose();
        {
            // Exercise sonar and peripheral distortion on the actual dive camera.
            // Test an unobstructed return. A generated pillar can occupy the
            // same x/z as the open-water camera several hundred metres above.
            var origin=offshore;
            for(int j=0;j<24;j++)
            {
                origin.x=(j%2==0?1:-1)*Mathf.Floor(j*.5f)*5;
                origin.y=Seafloor.Height(origin)+7;
                var sample=origin+Vector3.forward*2;
                if((DeepWater.FreeWater(origin,4)-origin).sqrMagnitude<.001f &&
                    (DeepWater.FreeWater(sample,4)-sample).sqrMagnitude<.001f &&
                    DeepWater.Surface(sample)<origin.y-4)break;
            }
            var aim=origin+new Vector3(0,-7,3);
            var screen=new GameObject("Sounding test");
            var filter=screen.AddComponent<MeshFilter>();
            filter.sharedMesh=Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var veil=new Material(Resources.Load<Shader>("Abyss/AnglerWater"));
            screen.AddComponent<MeshRenderer>().sharedMaterial=veil;
            screen.transform.position=origin+(aim-origin).normalized;
            veil.SetFloat("_Depth",8);
            veil.SetFloat("_Dest",10);
            veil.SetVector("_Perception",new Vector4(.53f,1,0,1));
            Shader.SetGlobalVector("_BTS_EchoOrigin",origin);
            Shader.SetGlobalVector("_BTS_EchoWave",new Vector4(11,13,1,1));
            var pearlFish=PelagicCatalog.All[99];
            var prize=pearlFish.SpawnModel(null);
            prize.transform.SetPositionAndRotation(Vector3.Lerp(origin,aim,.28f),Quaternion.Euler(0,76,0));
            typeof(FishSchool).GetMethod("Soundable",BindingFlags.NonPublic|BindingFlags.Static)
                .Invoke(null,new object[]{prize.GetComponentInChildren<Renderer>(),pearlFish,true});
            Picture("DescentSounding",hull.InverseTransformPoint(origin),hull.InverseTransformPoint(aim),64);
            Shader.SetGlobalVector("_BTS_EchoWave",Vector4.zero);
            screen.SetActive(false);prize.SetActive(false);
            Destroy(veil);Destroy(screen);Destroy(prize);
        }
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
            if(kind is OceanSign.Iris or OceanSign.Door or OceanSign.Ray or OceanSign.Reflection or OceanSign.Village or OceanSign.Wake || (int)kind>=(int)OceanSign.Listener)
            {
                float range=(int)kind>=(int)OceanSign.Listener?2.1f:kind switch {OceanSign.Ray=>4,OceanSign.Reflection=>3,OceanSign.Door=>6,OceanSign.Wake=>23,_=>14};
                var aim=spot+Vector3.up*(kind is OceanSign.Door or OceanSign.Village?1.7f:kind==OceanSign.Reflection?.9f:0);
                var from=aim+new Vector3(kind==OceanSign.Wake?range:1,range*.19f,range);
                Picture("Encounter"+kind,hull.InverseTransformPoint(from),hull.InverseTransformPoint(aim),65);
                if(kind==OceanSign.Lure)
                {
                    var mesh=fig.root.GetComponent<MeshFilter>().sharedMesh;
                    var skin=parts.Single().sharedMaterial;
                    Check(mesh.vertexCount>20000 && mesh.bounds.size.z>2.9f && mesh.bounds.center.z<0 &&
                        mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent) &&
                        mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord1) &&
                        skin.GetTexture("_Paint").width==4096 && skin.GetTexture("_NormalMap").width==4096 &&
                        skin.GetTexture("_Surface").width==2048,"baked mimic, normal basis and jaw weights");
                    void Portrait(string name,Vector3 at,Vector3 target,float fov)
                    {
                        Picture("Encounter"+name,hull.InverseTransformPoint(spot+at),hull.InverseTransformPoint(spot+target),fov);
                    }
                    Portrait("Fangs",new Vector3(.05f,.025f,2.46f),new Vector3(0,.023f,.52f),51);
                    fig.Draw(3,1,.26f);
                    Portrait("Belljaw",new Vector3(2.98f,.56f,2.42f),new Vector3(0,.09f,-.23f),36);
                    Portrait("Profile",new Vector3(3.71f,.22f,.41f),new Vector3(0,.14f,-.32f),35);
                    Portrait("Lurking",new Vector3(-.9f,.2f,6.6f),Vector3.zero,48);
                }
            }
            fig.Dispose();
        }
        Call(env,"LateUpdate");
        var testVitals=profile.GetComponent<PlayerVitals>();
        var savedPeer=peers[1];
        peers[1]=peer;
        CheckSoundings(session,motor,profile,offshore);
        if(savedPeer!=null) peers[1]=savedPeer; else peers.Remove(1);
        peers[77]=peer;
        for(int mode=0;mode<3;mode++)
        {
            motor.RestoreMotion(offshore,Vector3.up*2,0,1,1,null);
            motor.SetNetworkState(true,false,1);
            testVitals.ApplyNetworkState(100,42);
            Physics.SyncTransforms();
            if(mode==0) CheckLunarPass(session,FindAnyObjectByType<FishSchool>(),motor.View,offshore);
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
            // The prior combat test may have imposed a stalker cooldown.
            Write(session,"nextStalker",0f);
            Write(session,"checkWaterAt",0f);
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
            equipment.ReconcileWeapons(1,1,false);
            equipment.ReconcileWeapons(3,4,false);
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
            Check(predatorState.phase==CoopSession.Hunt.Away,"knife defeats predator");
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
                visuals.SetField(item,0,Vector3.zero,Vector3.forward,false,3);
                Call(visuals,"FieldPose",motor.View.position,motor.View.rotation,false);
                var crafted=weapon.GetComponent<MeshFilter>().sharedMesh;
                Check(crafted.vertexCount>forged.vertexCount && crafted.bounds.size.x>forged.bounds.size.x &&
                    crafted.uv.Length==crafted.vertexCount && crafted.triangles.Length-forged.triangles.Length<5400,
                    "crafted blade has shaped guard, UVs and bounded geometry "+item);
                sample.GetComponent<MeshFilter>().sharedMesh=crafted;
                sample.GetComponent<MeshRenderer>().sharedMaterials=weapon.GetComponent<MeshRenderer>().sharedMaterials;
                Picture(item==1?"Shadethorn":"AirleafSpear",center-Vector3.forward*(item==1?.52f:1.31f),center,44);
                // Author the two transparent inventory sprites from the actual game meshes.
                var iconCam=new GameObject("Forge portrait").AddComponent<Camera>();
                iconCam.enabled=false;
                iconCam.orthographic=true;
                iconCam.clearFlags=CameraClearFlags.SolidColor;
                iconCam.backgroundColor=Color.clear;
                iconCam.transform.position=new Vector3(0,850,0);
                iconCam.cullingMask=1<<30;
                iconCam.farClipPlane=4;
                iconCam.nearClipPlane=.1f;
                var finish=sample.GetComponent<MeshRenderer>();
                finish.renderingLayerMask=1;
                sample.gameObject.layer=30;
                sample.rotation=Quaternion.Euler(0,0,45)*Quaternion.Euler(0,90,0)*Quaternion.Euler(0,0,82);
                sample.position+=iconCam.transform.position+Vector3.forward*1.5f-finish.bounds.center;
                iconCam.orthographicSize=Mathf.Max(finish.bounds.extents.x,finish.bounds.extents.y)*1.08f;
                var soft=iconCam.gameObject.AddComponent<Light>();
                soft.type=LightType.Point;
                soft.cullingMask=1<<30;
                soft.range=3.5f;
                soft.intensity=7;
                var portrait=new RenderTexture(256,256,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                portrait.antiAliasing=4;
                iconCam.targetTexture=portrait;
                var activeBefore=RenderTexture.active;
                bool fog=RenderSettings.fog;
                RenderSettings.fog=false;
                iconCam.Render();
                RenderSettings.fog=fog;
                RenderTexture.active=portrait;
                var thumb=new Texture2D(256,256,TextureFormat.RGBA32,false);
                thumb.ReadPixels(new Rect(0,0,256,256),0,0);
                thumb.Apply();
                File.WriteAllBytes("Logs/"+(item==1?"Shadethorn":"AirleafSpear")+"Icon.png",thumb.EncodeToPNG());
                RenderTexture.active=activeBefore;
                iconCam.targetTexture=null;
                portrait.Release();
                Destroy(portrait);
                Destroy(thumb);
                Destroy(iconCam.gameObject);
                sample.gameObject.SetActive(false);
                Destroy(sample.gameObject);
            }
            visuals.SetField(0,0,Vector3.zero,Vector3.forward);
            equipment.ToggleSlot(1);
            Call(session,"SimulateTools");
            Check((byte)Read(host,"tool")==0,"hotbar unequip");
            Check(!equipment.TakeCarriedItems().Any(s=>s.Item.Permanent) && WeaponIndex(1)==0 && WeaponIndex(2)==1,"permanent equipment survives death");
            equipment.ApplyNetworkSlots(kitStart,startSlot);
            equipment.ReconcileWeapons(gear.knife,gear.spear,gear.scooter);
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
        if(BoatPrefab.AnchorsEnabled)Aim(Station.Anchor);
        profile.EquipSuit(profile.Catalog.suits[5].id);
        peers[77]=peer;
        Write(peer,"WinchUntil",Time.unscaledTime+1);
        Write(peer,"FinishedStroke",false);
        var controller=boat.GetComponent<BoatController>();
        if(BoatPrefab.AnchorsEnabled)
        {
            boat.AnchorDown=.008f;
            boat.Underway=boat.AutoDrop=false;
            boat.WinchDirection=-1;
            Call(session,"UpdateWinch");
            Write(peer,"WinchUntil",0f);
            Call(session,"UpdateWinch");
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
        }
        else
        {
            Call(session,"UpdateWinch");
            Check(boat.AtRest && boat.WinchDirection==0 && boat.AnchorDown==0 && !boat.Windlass,
                "hand input ignored at the empty bow");
            // Supply a pilot while the local fixture exercises passenger movement.
            boat.Manual=true;
            boat.Driver=77;
            boat.Throttle=1;
            Write(Read(session,"primary"),"lastHelmInput",Time.unscaledTime+60);
        }
        Write(peer,"WinchUntil",0f);
        boat.AnchorDown=0;
        boat.WinchDirection=0;
        if(BoatPrefab.AnchorsEnabled)peers.Remove(77);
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
        // Jump once at cruising speed and once during braking.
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
                if(BoatPrefab.AnchorsEnabled)
                {
                    boat.WinchDirection=1;
                    boat.AnchorDown=(frame-29)/121f;
                }
                else if(frame==30)
                {
                    boat.Throttle=0;
                    boat.Driver=0;
                }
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
        if(BoatPrefab.AnchorsEnabled)
            Check(coasted && CruiseSpeed()<.2f && body.position.z-beforeDrop>3 && body.position.z-beforeDrop<FishingProfile.DropLead,"coast through last anchor link");
        else
            Check(CruiseSpeed()==0 && body.position.z>beforeDrop && body.position.z-beforeDrop<FishingProfile.DropLead,
                "pilot release brakes within the approach zone");
        boat.Storage.propellers=0;
        Check(torso.enabled && torso.shadowCastingMode!=UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly,"chest restored on deck");
        Check(body.position.z-launch.z>11 && stayedOnBoard && motor.OnDeck,"sail under load "+(body.position.z-launch.z)+" aboard "+motor.OnDeck);
        boat.AnchorDown=BoatPrefab.AnchorsEnabled ? 1 : 0;
        boat.Underway=false;
        boat.WinchDirection=0;
        yield return null;
        float mooredZ=body.position.z;
        Check(CruiseSpeed()==0,"stopped after braking");
        if(BoatPrefab.AnchorsEnabled)boat.WinchDirection=-1;
        for(int frame=1;frame<=20;frame++)
        {
            if(BoatPrefab.AnchorsEnabled)boat.AnchorDown=1-frame/21f;
            boat.Uncrewed=false;
            boat.AllAboard=true;
            yield return null;
            Move(Vector2.zero);
        }
        Check(CruiseSpeed()==0 && Mathf.Abs(body.position.z-mooredZ)<.001f,"hull stays still before restart");
        if(!BoatPrefab.AnchorsEnabled)
        {
            boat.Driver=77;
            boat.Throttle=1;
        }
        boat.AnchorDown=0;
        boat.WinchDirection=0;
        boat.Underway=boat.AllAboard=true;
        boat.Uncrewed=false;
        yield return null;
        Check(CruiseSpeed()>0,"drive resumes");
        if(!BoatPrefab.AnchorsEnabled)
        {
            boat.Manual=false;
            boat.Throttle=0;
            boat.Driver=0;
            peers.Remove(77);
        }
        PassageStop(true);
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
                if(BoatPrefab.AnchorsEnabled)
                {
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
                }
                else Check(ironRope==null,"no anchor line alongside the bell");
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
                var swimmer=b.Point(boat,lockPos);
                Check(b.Lock.pump<0 && DivingBell.AirAbove(swimmer,1,out var breath) &&
                    breath.y>swimmer.y && DivingBell.Dry(breath),"return computer finds descending waterline");
                Check(!DivingBell.AirAbove(swimmer,2,out _) && !DivingBell.AirAbove(swimmer,0,out _) &&
                    !DivingBell.AirAbove(b.Point(boat,outside),1,out _),"no crossing a sealed or another diver's hatch");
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
                profile.SurfaceRecovery(10);
                Check(patient.CurrentHealth==24 && !profile.CargoAction("treat",1) && !profile.CargoAction("treat",0),
                    "submerged cabin blocks automatic recovery and retired treatment commands");
                patient.RestoreHealth(100);
                Advance(new(0,-.5f,3.1f),true,55);
                Advance(lockPos,true,85);
                Check(b.Lock.pump>0 && b.Lock.Surface<.75f &&
                    !DivingBell.AirAbove(b.Point(boat,new(0,-1.11f,5.8f)),1,out _),"no advisory leading into rising water");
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
            bool sailing=boat.Underway;
            boat.AnchorDown=0;
            boat.Underway=true;
            foreach(int edge in new[]{-1,1})
            {
                Stand(0,0);
                for(int j=0;j<50;j++)Move(Vector2.right*edge);
                Check(motor.OnDeck && Mathf.Abs(hull.InverseTransformPoint(motor.transform.position).x)<(boat.HasWorkDeck?boat.HalfBeam:.7f),"underway rail "+tag+" "+edge);
            }
            boat.AnchorDown=savedAnchor;
            boat.Underway=sailing;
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
            var controllers=hull.GetComponentsInChildren<LODGroup>().Count(x=>x.name=="Rocker");
            Check(controllers==(n>=3?2:1),"breakers "+tag);
            Check(boat.RiggingSource.bounds.size.x<20f,"model fits parallel launch lanes "+tag);
            string rigPoint=boat.Windlass ? hull.InverseTransformPoint(boat.Windlass.position).ToString("F3") : "hidden";
            Debug.Log("FLEET "+n+" "+tag+" / "+boat.RiggingSource.bounds.size+" / "+profile.Balance+" / winch "+rigPoint);
            if(!BoatPrefab.AnchorsEnabled)
                Check(!boat.Windlass && !hull.Find("Port anchor").gameObject.activeInHierarchy,"anchor stowed "+tag);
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
                Check(interaction.AtHomeRail(),"grip "+tag);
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
            if(n==7 && MarigoldReplay)CheckOldStrait(session,launch);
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
            boat.Underway=true;
            Check(!profile.CargoAction("bellMove",1),"stationary hull required for bell "+tag);
            boat.Underway=sailing;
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
            Stand(.931f-w,1.62f); if(BoatPrefab.AnchorsEnabled)Aim(Station.Anchor);
            if(BoatPrefab.AnchorsEnabled)Check(Vector3.Distance(boat.Windlass.position,boat.Bow(false))<.08f,"anchor position "+tag);
            profile.EquipSuit(profile.Catalog.suits[5].id);
            peers[77]=peer;
            Write(peer,"WinchUntil",Time.unscaledTime+9);
            for(int cycle=0;cycle<(BoatPrefab.AnchorsEnabled?2:1);cycle++)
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
                if(BoatPrefab.AnchorsEnabled)Check(boat.AnchorDown==(cycle==0?1:0),"windlass stroke "+cycle+" "+tag);
                else Check(boat.AtRest && boat.AnchorDown==0 && boat.WinchDirection==0,"unavailable windlass "+tag);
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
                    Stand(.931f-w,1.62f); if(BoatPrefab.AnchorsEnabled)Aim(Station.Anchor);
                    Write(peer,"FinishedStroke",false);
                    Call(session,"UpdateWinch");
                    Check(boat.AtRest && boat.WinchDirection==0,"bell interlock "+tag);
                    boat.Bell.Tick(boat,false);
                    Write(boat.Bell,"nextCommand",0f);
                    Stand(.48f,-1.88f); Aim(Station.Gear);
                    Check(profile.CargoAction("bellMove",-1),"retrieve Nautilus "+tag);
                    for(int k=0;k<8;k++)boat.Bell.Tick(boat,false);
                    Check(!boat.Bell.Out,"bell docked "+tag);
                    body.position=hull.position=returnTo; Physics.SyncTransforms();
                    Stand(.931f-w,1.62f); if(BoatPrefab.AnchorsEnabled)Aim(Station.Anchor);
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
            Check(boat.Storage.floodLit&&finish.GetFloat("_Power")==1,"both breakers on "+tag);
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
                    Picture("LightControls",new(.39f,1.286f,-.934f),new(.423f-w,.81f,-1.49f),53);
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
            Check(!boat.Storage.floodLit&&finish.GetFloat("_Power")==0,"both breakers off "+tag);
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
        var story=JsonUtility.FromJson<CoopSession.SignalScript>(Resources.Load<TextAsset>("LastSignal/Script").text);
        var diary=new CoopSession.Journal();
        diary.Tune(story.scenes[1]);
        diary.Collect(story.scenes[1],0);
        book.SetStoryClues(story,JsonUtility.FromJson<CoopSession.Journal>(JsonUtility.ToJson(diary)));
        Write(book,"showingClues",true);
        Call(book,"RefreshJournal");
        Check(firstTitle.text.StartsWith("Practice knot") && ((Label)Read(rows.GetValue(1),"name")).text=="Hull tag" &&
            ((Label)Read(rows.GetValue(1),"detail")).text==story.scenes[1].clues[0].text && ((IList)Read(book,"evidence")).Count==2,
            "reread collected clue without revealing later logs");
        Write(book,"showingClues",false);
        Write(book,"totalClues",0);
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
        var revision=shipCopy.Storage.revision;
        shipCopy.CheckpointRoute(542.75f);
        shipCopy.CheckpointRoute(float.NaN);
        shipCopy.CheckpointRoute(float.PositiveInfinity);
        Check(shipCopy.Storage.revision==revision,"travel does not force cargo replication");
        shipCopy.LoadHold(key+"2",0);
        Check(shipCopy.Installed==0 && !shipCopy.ResumedRoute && shipCopy.transform.position.z==0,
            "different world starts at launch without propellers");
        var rejoinLane=shipCopy.transform.position;
        rejoinLane.x+=20;
        shipCopy.transform.position=rejoinLane;
        shipCopy.LoadHold(key);
        shipCopy.gameObject.SetActive(true);
        Physics.SyncTransforms();
        Debug.Log($"REJOIN prop {shipCopy.Installed} restored {shipCopy.ResumedRoute} body {shipCopy.GetComponent<Rigidbody>().position:F2} hull {shipCopy.transform.position:F2} lane {rejoinLane.x:F2}");
        Check(shipCopy.Installed==1 && shipCopy.ResumedRoute &&
            Mathf.Abs(shipCopy.GetComponent<Rigidbody>().position.z-542.75f)<.01f &&
            Mathf.Abs(shipCopy.transform.position.x-rejoinLane.x)<.01f,"passage and propellers survive reload in new lane");
        shipCopy.gameObject.SetActive(false);
        shipCopy.ReceiveHold(new BoatPrefab.Hold());
        shipCopy.CheckpointRoute(789);
        shipCopy.LoadHold(key);
        Check(shipCopy.Storage.routeZ==542.75f,"replica cannot overwrite host passage");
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
            Check(profile.Destination==0 && localBuoys.Chart(cam,boat,seaForBuoys,0)>1,
                "multiple shelf buoys without a destination "+level);
            cam.transform.position=stop+Vector3.down*37;
            Check(localBuoys.Chart(cam,boat,seaForBuoys,0)==0,"no distant underwater beacons "+level);
            cam.transform.position=stop-Vector3.forward*52+Vector3.up*2;
            int visible=localBuoys.Chart(cam,boat,seaForBuoys,0);
            Check(visible>1 && localBuoys.Chart(cam,boat,seaForBuoys,level)==visible,
                "selecting a route preserves other lights "+level);
            cam.transform.position=stop-Vector3.forward*165;
            Check(localBuoys.Chart(cam,boat,seaForBuoys,level)>1,"distant route buoys "+level);
        }
        cam.transform.position=savedEye;
        Check(PassageBuoys.ModelOpacity(64)==1 && PassageBuoys.ModelOpacity(196)==1 &&
            PassageBuoys.ModelOpacity(520)==1,"surface beacons stay visible to the horizon");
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
                // Sample the volcanic basin floor, not the old shelf lane
                // through the twin peaks or an uphill ray into the basin wall.
                var pos=def.id=="crystal" ? Soundings.Position(5)+new Vector3(attempt%3*4-4,0,attempt/3*3) :
                    new Vector3(tx,0,Shelf(layer,tx));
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
                Call(session,"TryDiveAction",1,diverTide,sample.Token(0));
                var after=(profile.Balance,profile.Kits,profile.GetComponent<PlayerVitals>().Oxygen);
                Call(session,"TryDiveAction",1,diverTide,sample.Token(0));
                Check((def.supplies || profile.Balance==money+def.Value(sample.band)) &&
                    after==(profile.Balance,profile.Kits,profile.GetComponent<PlayerVitals>().Oxygen) &&
                    !((OceanEvent)Read(session,"tide")).Available(0),"one claim "+def.id);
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
        yield return CheckNetcode(session);
        Debug.Log("FLEET DONE "+checks+" checks, "+fails+" failed.");
        EditorApplication.Exit(fails==0?0:1);
    }
}
#endif

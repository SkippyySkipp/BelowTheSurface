#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Player;

// HousingCheck.Run -neighbors. Use real diver motors, cards, moorings and
// placement, with six local actors in place of the Steam transport.
public partial class HousingCheck
{
    void Neighbors()
    {
        var peers=(IDictionary)Get(session,"peers");
        var cards=(Dictionary<int,CoopSession.Berth>)Get(session,"berths");
        var art=(IDictionary)Get(session,"homesArt");
        var players=new[]{"Austin","Marina","Captain Kai","Finn","Skye","TheLongestPlayerName"};
        var lobby=new GameObject("Test voyage").AddComponent<SteamDiveLobby>();
        lobby.enabled=false;
        lobby.Mode=SteamDiveLobby.Voyage.Competitive;
        Set(session,"steam",lobby);
        Set(Get(peer,"Diver"),"Nickname",players[0]);
        Call(session,"LeavePier",Get(session,"primary"));
        ((Transform)Get(art[1],"root")).gameObject.SetActive(false);
        art.Clear();cards.Clear();
        b.planted=false;
        Set(m,"arrived",false);
        Call(session,"EnterRace",peer);
        p.SetAdminBalance(175000);
        Call(session,"ArriveAtHarbor",1,peer);
        Check(b.planted && b.shipDock==1 && b.dock==1,"competitive host settled "+b.coast+" bearing "+b.heading);
        var origin=b.coast;
        object Join(int id,int slot,int tier)
        {
            Call(session,"EnsureFleet",slot,false);
            var guest=Call(session,"SpawnDiver",slot,true);
            Set(guest,"Nickname",players[slot]);
            var visitor=Activator.CreateInstance(peer.GetType(),true);
            var gp=(FishingProfile)Get(guest,"<Profile>k__BackingField");
            gp.Load("housing-neighbor-"+Guid.NewGuid().ToString("N"));
            Set(visitor,"Diver",guest);Set(visitor,"Seat",slot);Set(visitor,"Id",id);
            peers.Add(id,visitor);
            Call(session,"EnterRace",visitor);
            gp.SetAdminBalance(175000);
            gp.Harbor.house=tier;
            gp.Harbor.tank.Add(new Exhibit(species[slot].ItemId,Catch(slot)));
            gp.Harbor.Arrange();
            Call(session,"ArriveAtHarbor",id,visitor);
            var address=cards[id];
            Check(address.id==id && address.shipDock==id && address.dock==id && gp.AtHarbor && address.planted &&
                address.book!=b.book && address.book.Tier==tier && address.name==players[slot],"dedicated home and ship "+id);
            Check(address.heading==b.heading && Mathf.Abs(b.Local(address.coast).z)<.01f &&
                Mathf.Abs(b.Local(address.coast).x-74*slot)<.01f,"aligned plot "+id);
            return visitor;
        }
        void Refresh()
        {
            Call(session,"HarborArt");
            Call(BelowTheSurface.Ocean.OceanRenderer.Active,"ApplySettings");
            Physics.SyncTransforms();
        }
        int Bridges()=>cards.Keys.Count(k=>(Transform)Get(art[k],"bridge"));
        var guest2=Join(2,1,2);
        Move(new Vector3(0,.12f,-13.58f));
        Refresh();
        Check(Bridges()==1,"two houses connected");
        Frame("Neighbors",new Vector3(37,12,-83),new Vector3(37,3.1f,-3),43);
        Frame("PierView",new Vector3(1.15f,1.76f,-13.55f),new Vector3(34,2.12f,-9),65);
        var bridge=(Transform)Get(art[1],"bridge");
        string Layout(Transform channel)=>string.Join("|",channel.Cast<Transform>().Select(o=>
            o.name+o.localPosition.ToString("F4")+o.localEulerAngles.ToString("F4")+o.localScale.ToString("F4")));
        var first=bridge.Find("Channel 0");
        string layout=Layout(first);
        Check(first.Find("Breakwater(Clone)") && first.Find("OldLight(Clone)") && first.Find("SeaPalm(Clone)"),"islet, light and wreck");
        var echo=JsonUtility.FromJson<CoopSession.Berth>(JsonUtility.ToJson(b));
        var temporary=new GameObject("Replica test").transform;
        temporary.SetParent(bridge,false);
        Call(session,"DressChannel",temporary,echo.shoreSeed,0,first.localPosition.x);
        Check(layout==Layout(temporary.GetChild(0)),"same scenery for joining client");
        temporary.gameObject.SetActive(false);
        Destroy(temporary.gameObject);
        Frame("Crossing",new Vector3(8,1.83f,-13.58f),new Vector3(34,2.57f,-13.58f),64);
        Frame("Reverse",new Vector3(71,1.79f,-13.58f),new Vector3(34,2.61f,-13.58f),68);
        foreach(string landmark in new[]{"Breakwater","OldLight"})
        {
            var point=b.Local(first.Find(landmark+"(Clone)").position);
            Frame(landmark,new Vector3(26,2.16f,-13.58f),
                point+Vector3.up*(landmark=="Breakwater"?2.98f:4.58f),43);
        }
        first.gameObject.SetActive(false);
        var other=new GameObject("Second voyage").transform;
        other.SetParent(bridge,false);
        int alt=b.shoreSeed^0x26651b;
        // Capture the other orientation as well as the live, randomly drawn one.
        int side=new System.Random(b.shoreSeed).Next(2);
        while(new System.Random(alt).Next(2)==side)alt=unchecked(alt+1);
        Call(session,"DressChannel",other,alt,0,first.localPosition.x);
        Check(layout!=Layout(other.GetChild(0)),"new voyage changes scenery");
        Frame("Alternate",new Vector3(8,1.83f,-13.58f),new Vector3(34,2.57f,-13.58f),64);
        other.gameObject.SetActive(false);Destroy(other.gameObject);
        first.gameObject.SetActive(true);
        foreach(int slot in new[]{3,5,4,2})Join(slot+1,slot,slot==2?4:slot==3?3:1);
        Refresh();
        Check(Bridges()==5 && art.Count==6 && b.coast==origin,"six occupied houses, five bridges, no relocation");
        void CheckPassage(Transform channel,string label)
        {
            var bounds=channel.GetComponentsInChildren<Renderer>().Select(r=>r.bounds);
            float width=0,clearance=float.PositiveInfinity;
            foreach(var box in bounds)
            {
                var center=channel.InverseTransformPoint(box.center);
                // The competitive row faces +/-90 degrees from the world axes.
                width=Mathf.Max(width,Mathf.Abs(center.x)+box.extents.z);
                clearance=Mathf.Min(clearance,Mathf.Abs(center.z)-box.extents.x);
            }
            Check(width<12 && width>2 && clearance>1.86f,
                $"{label} water clear to hulls {37-width:F2} m and walkway axis {clearance:F2} m");
        }
        // Exercise different island scales and bearings regardless of which
        // five gaps appeared on this visit. Leave the actual row untouched.
        for(int sample=0;sample<32;sample++)
        {
            int seed=unchecked(84761+sample*168139),gap=sample%5;
            var bay=new GameObject("Sounding").transform;
            bay.SetPositionAndRotation(bridge.position,bridge.rotation);
            Call(session,"DressChannel",bay,seed,gap,first.localPosition.x);
            CheckPassage(bay.Find("Channel "+gap),"seed "+seed);
            bay.gameObject.SetActive(false);
            Destroy(bay.gameObject);
        }
        for(int n=1;n<6;n++)
        {
            var channel=((Transform)Get(art[n],"bridge")).Find("Channel "+(n-1));
            CheckPassage(channel,"channel "+n);
            Check(cards[n+1].shoreSeed==b.shoreSeed,"shared voyage scenery seed "+n);
        }
        Frame("Row",new Vector3(185,29,-214),new Vector3(185,5,-4),60,2304,1296);
        Check(cards.Keys.All(id=>((Transform)Get(art[id],"ownerSign")).gameObject.activeSelf),"six names visible from open water");
        Frame("Along",new Vector3(1.15f,1.76f,-13.55f),new Vector3(34,2.12f,-9),65);
        Check(((Transform)Get(art[2],"ownerSign")).gameObject.activeSelf &&
            !((Transform)Get(art[3],"ownerSign")).gameObject.activeSelf,"clear view of nearest neighbor along bridge");
        foreach(var card in cards.Values)
        {
            var name=(UnityEngine.UI.Text)Get(art[card.id],"ownerName");
            var address=JsonUtility.FromJson<CoopSession.Berth>(JsonUtility.ToJson(card));
            Check(address.name==players[card.seat] && address.coast==card.coast && address.book.Tier==card.book.Tier,
                "replicated name, plot and tier "+card.id);
            Check(name && name.text==card.name && !name.supportRichText,"plain owner label "+card.id);
        }
        float water=b.coast.y-1.32f;
        void Cross(int from,int to)
        {
            float end=b.Local(cards[to].coast).x;
            int dir=cards[to].seat>cards[from].seat?1:-1;
            var start=b.Local(cards[from].coast);
            Move(start+new Vector3(0,.12f,-13.58f));
            bool dry=true;
            for(int j=0;j<2000 && dir*(end-b.Local(motor.transform.position).x)>.11f;j++)
            {
                motor.StepNetworkInput(Vector2.up,0,b.heading+90*dir,0,false,1f/30);
                if(motor.IsSwimming || motor.transform.position.y<water+.95f){dry=false;break;}
                Call(session,"TrackVisit",peer);
            }
            var feet=cards[to].Local(motor.transform.position);
            Check(dry && Mathf.Abs(feet.x)<.22f && Mathf.Abs(feet.z+13.58f)<.25f &&
                b.dock==to && b.shipDock==1 && p.AtHarbor,"walk "+from+" to "+to+" feet "+feet+" dock "+b.dock);
        }
        for(int k=1;k<6;k++)Cross(k,k+1);
        for(int k=6;k>1;k--)Cross(k,k-1);
        Move(new Vector3(0,.12f,-13.58f));
        Act(0,2);
        Check(b.dock==1,"visits by bridge");
        Cross(1,2);
        var remote=cards[2];
        var homeHull=p.Boat.transform.position;
        Act(1);
        Check(b.dock==2 && b.shipDock==1,"bridge crossing alone cannot request a return");
        Move(b.Local(remote.coast)+new Vector3(0,.12f,-17.48f-remote.pierDepth));
        Act(1);
        Check(b.dock==1 && b.shipDock==1 && remote.shipDock==2 && p.AtHarbor &&
            p.Boat.transform.position==homeHull && Mathf.Abs(b.Local(motor.transform.position).x)<2,
            "visitor pier returns home without sailing");
        Cross(1,2);
        for(int j=0;j<230 && remote.Local(motor.transform.position).z< -1;j++)
            motor.StepNetworkInput(Vector2.up,0,b.heading,0,false,1f/30);
        Check(remote.Local(motor.transform.position).z>=-1.1f && b.dock==2,"walk into guest house");
        Check((int)Call(session,"HarborPoint",b,remote.World(remote.book.Plan.Desk))==0,"no visitor desk prompt");
        Act(16,2);Act(3,remote.book.tank[0].fish.exhibitId);Act(4,2);
        Check(book.Tier==1 && !book.Owns(2) && p.Balance==175000 && remote.book.Tier==2 && remote.book.tank.Count==1,
            "visitor cannot change either property");
        var guestProfile=(FishingProfile)Get(Get(guest2,"Diver"),"<Profile>k__BackingField");
        var guestMotor=guestProfile.GetComponent<BoatTestPlayer>();
        var cc=guestMotor.GetComponent<CharacterController>();
        cc.enabled=false;guestMotor.transform.position=remote.World(new Vector3(0,remote.book.Plan.floor,-2.81f));cc.enabled=true;
        Set(Get(guest2,"Harbor"),"orderAt",0f);
        Call(session,"HarborOrder",2,guest2,new CoopInput{slot=16,specimen=3});
        Refresh();
        Check(remote.book.Tier==3 && guestProfile.Balance==150000 && remote.book.tank.Count==1 &&
            remote.Local(motor.transform.position).z< -6 && b.shipDock==1 && Bridges()==5,"owner upgrade moves visitor to safe landing");
        Call(session,"RemovePeer",2);
        Call(session,"SimulateHarbor");
        Refresh();
        Check(b.dock==1 && b.shipDock==1 && !cards.ContainsKey(2) && Bridges()==4,"disconnect returns visitor and spans empty berth");
        Check(Layout(((Transform)Get(art[1],"bridge")).Find("Channel 0"))==layout,"same rocks after bridge reconnects");
        Cross(1,3);
        Join(7,1,2);
        Refresh();
        Check(Bridges()==5 && b.dock==3 && b.coast==origin,"rejoin fills gap without moving visitors");
        Cross(3,7);
        Cross(7,1);
        Move(new Vector3(0,.18f,-3));
        Act(16,2);
        Call(p,"Record",species[0],Catch(0));
        Act(19);
        Act(4,2);
        Refresh();
        Check(book.Tier==2 && book.tank.Count==1 && book.Owns(2) && Bridges()==5,"owner upgrade, journal addition and decor");
        Move(new Vector3(0,.12f,-17.48f));
        Act(1);
        Physics.SyncTransforms();
        // Board clears contact until the motor settles on the deck.
        for(int tick=0;tick<20 && !motor.Aboard;tick++)
            motor.StepNetworkInput(Vector2.zero,0,0,0,false,1f/30);
        Debug.Log($"NEIGHBOR sailing dock {b.dock} ship {b.shipDock} guest {cards[7].shipDock} aboard {motor.Aboard} at {motor.transform.position} boat {p.Boat.transform.position}");
        Check(b.dock==0 && b.shipDock==0 && motor.Aboard && cards[7].shipDock==7,"player sails only own boat");
        Refresh();
        bool Hidden(int id)=>((Transform)Get(art[id],"root")).GetComponentsInChildren<Renderer>().All(x=>x.forceRenderingOff);
        Check(!cards.Keys.Any(Hidden) && BelowTheSurface.Ocean.OceanRenderer.Active.PierRow!=Vector4.zero,
            "nearby captain still sees the six lodges and bridge alignment");
        Check(Bridges()==5 && ((Transform)Get(art[7],"root")).GetComponentInChildren<Collider>(),
            "guest bridge and house collision still live while host sails");
        // The competitive server distributes all connected peers among their
        // vessels before it evaluates each winch and the all-aboard rule.
        Call(session,"UpdateCrews");
        Check(p.Boat.AllAboard && p.Boat.Driver==1,"owner aboard with every rival still ashore");
        Call(session,"PilotCommand",1,peer,new CoopInput{slot=4});
        var pilotCrew=Get(session,"primary");
        int dockFrames=Mathf.CeilToInt((float)Get(pilotCrew,"approachDuration")*60)+3;
        for(int step=0;step<dockFrames && (float)Get(pilotCrew,"approachDuration")>0;step++)
            Call(session,"DockingStep",pilotCrew,1f/60);
        Refresh();
        Check(!cards.Keys.Any(Hidden) && BelowTheSurface.Ocean.OceanRenderer.Active.PierRow!=Vector4.zero,"six houses and bridges visible on return");
        Check(b.dock==1 && b.shipDock==1 && b.coast==origin,"return to same competitive pier");
    }
}
#endif

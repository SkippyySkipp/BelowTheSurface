#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Ocean;
using UnityEngine;

public partial class HousingCheck
{
    void VerifyDiveTools()
    {
        foreach(float floor in new[]{-3f,-11.7f,-37.1f,-96f,-184.6f,-511f})
        {
            var cave=new TideVault{origin=new Vector3(14,floor,-117)};
            var centre=cave.origin+TideVault.Center;
            var line=centre+Vector3.up*TideVault.Waterline;
            var cap=centre+Vector3.up*TideVault.BellRoof;
            var head=line+Vector3.up*.3f;
            bool boundary=cave.Bell(line)==0 && cave.Bell(line-Vector3.up*.01f)==0 &&
                cave.Bell(line+Vector3.up*.01f)>0 && cave.Bell(head)==1 &&
                cave.Bell(cap-Vector3.up*.025f)>0 && cave.Bell(cap)==0 && cave.Bell(cap+Vector3.up*.1f)==0 &&
                cave.Bell(head+Vector3.right*(TideVault.BellRadius+.01f))==0;
            Check(boundary,"only the dry side of the actual water plane supplies air, below the rock ceiling at "+floor);
            if(!boundary)Debug.Log("Pocket "+floor+" plane "+cave.Bell(line)+" head "+cave.Bell(head)+
                " roof "+cave.Bell(cap)+" above "+cave.Bell(line+Vector3.up*.01f)+
                " below roof "+cave.Bell(cap-Vector3.up*.025f));
        }
        var berth=new CoopSession.Berth();
        Check(CoopSession.VestUnbound(berth),"untethered diver can start a vest pull");
        berth.link=new CoopSession.Pairing{kind=CoopSession.PairKind.Line,ticket=1,from=1,to=2};
        Check(CoopSession.VestUnbound(berth),"an unsolicited buddy offer cannot withhold an emergency ascent");
        berth.link.agreed=true;
        Check(!CoopSession.VestUnbound(berth),"an accepted tether must release before spending a cartridge");
        berth.link=null;berth.flying=true;
        Check(!CoopSession.VestUnbound(berth),"a deployed wing blocks the vest");
        Check(CoopSession.CachePortion(40,10,100)==20 && CoopSession.CachePortion(40,98.25f,100)==1.75f &&
            CoopSession.CachePortion(2.25f,11,100)==2.25f && CoopSession.CachePortion(0,12,100)==0 &&
            CoopSession.CachePortion(40,100,100)==0 && CoopSession.CachePortion(40,float.NaN,100)==0 &&
            CoopSession.CachePortion(41,2,100)==0,"reserve transfer respects available air, capacity and per-use limit");
        var isolated=new Vector3(172,5117,-322);
        var lip=new GameObject("QA reserve footing");
        try
        {
            lip.transform.position=isolated+new Vector3(.176f,.034f,0);
            var obstacle=lip.AddComponent<BoxCollider>();
            obstacle.size=new Vector3(.035f,.05f,.06f);
            Physics.SyncTransforms();
            Check(!CoopSession.CacheRoom(isolated) && CoopSession.CacheRoom(isolated+Vector3.forward),
                "reject a low solid touching the cache foot but allow the adjacent clear patch");
            obstacle.isTrigger=true;
            Physics.SyncTransforms();
            Check(CoopSession.CacheRoom(isolated),"a nonphysical trigger does not obstruct the supply");
        }
        finally { lip.SetActive(false);UnityEngine.Object.Destroy(lip); }
    }

    void VerifySignalCrew()
    {
        VerifyDiveTools();
        var play=new Playbill();
        SignalTable Open(int mode)
        {
            var t=new SignalTable();
            t.Begin(mode,12,0,123,2,1000,play);
            t.Act(1,28,1010);
            return t;
        }
        var wreck=Open(0);
        Check(wreck.Act(0,3,1020) && !wreck.copy && wreck.Act(0,wreck.Safe(0),1030) &&
            !wreck.Act(1,3,1040) && wreck.route=="","one person's consent cannot record the crew's table course");
        wreck=Open(0);
        Check(wreck.Act(1,3,1020) && wreck.Act(0,3,1030) && wreck.copy && wreck.Act(0,wreck.Safe(0),1040) &&
            wreck.route.Length==1 && wreck.Act(0,3,1050) && !wreck.copy && wreck.route=="" &&
            !wreck.Act(0,3,1060),"a non-carrier can erase the trace and nobody can restart midway");
        for(int i=1;i<5;i++)wreck.Act(wreck.turn,wreck.Safe(i),1100+i);
        play.File(wreck);
        Check(wreck.won && string.IsNullOrEmpty(play.tracing),"finish a private course after cancelling");
        var swim=Open(0);
        swim.Act(0,4,1020);swim.Act(0,3,1030);swim.Act(1,3,1040);
        if(swim.Safe(0)!=1)swim.Act(0,swim.Safe(0)==0?8:9,1050);
        Check(swim.Act(0,11,1060) && swim.route.Length==5 && swim.Remove(1) && swim.turn==0 &&
            !swim.copy && swim.wreckVotes==0 && swim.route=="" && !swim.Act(0,3,1061),
            "swim carrier leaving erases every unfinished trace, with a turn for the survivor");

        var scope=Open(1);
        string first=scope.Visit(1);
        Check(scope.Act(0,scope.Safe(0),1020) && scope.turn==1 && scope.Remove(1) && scope.mark<0 &&
            scope.turn==0 && scope.Act(1,28,1021) && scope.Visit(1)!=first && !scope.Act(1,1,1022),
            "the new tube operator cannot inherit a half-mark or a delayed exit");
        for(int leg=0;leg<4;leg++)
        {
            scope.Act(scope.turn,scope.Safe(leg),1030);
            scope.Act(scope.turn,(scope.Safe(leg)+scope.Signal(leg))%3,1040);
        }
        Check(scope.won && scope.score==4,"the reassembled periscope pair can finish");

        var bids=Open(4);
        Check(bids.Act(1,2,1020) && !bids.Act(0,27,1021) && !bids.Act(2,28,1022) &&
            bids.Act(1,27,1023) && bids.tokens[1]==6 && !bids.Sealed(1) && !bids.Act(1,27,1024),
            "only the author can withdraw a sealed bid before reveal");
        for(int i=0;i<3;i++){bids.Act(0,0,1030);bids.Act(1,2,1040);}
        Check(bids.stage==1 && bids.Builder==1 && bids.tokens[1]==0 && !bids.Act(1,27,1050) &&
            bids.Remove(1) && bids.lost,"a departing sole builder cannot strand the other bidders");
        var ties=Open(4);
        int winners=0;
        bool fair=ties.Act(4,28,1012);
        for(int lot=0;lot<3;lot++)
        {
            int priority=ties.TieSeat;
            foreach(int bidder in new[]{4,1,0})fair&=ties.Act(bidder,1,1020+lot);
            fair&=ties.selected==priority;
            winners|=1<<priority;
        }
        Check(fair && winners==19 && ties.tokens[0]==3 && ties.tokens[1]==3 && ties.tokens[4]==3,
            "all three tied lots rotate across occupied chairs even with identical arrival order");

        var haunting=Open(2);
        var ballots=Open(6);
        var permission=Open(0);
        bool changed=true;
        for(int i=0;i<80;i++)
        {
            long tick=1020+2*i;
            changed&=haunting.Act(0,4,tick) && haunting.Act(0,6,tick+1);
            changed&=ballots.Act(1,15,tick) && ballots.Act(1,27,tick+1);
            changed&=permission.Act(0,3,tick) && permission.Act(0,3,tick+1);
        }
        Check(changed && !haunting.End && !permission.End && !ballots.End && haunting.hauntVotes==0 &&
            ballots.submitted==0 && permission.wreckVotes==0 && haunting.presses+ballots.presses+permission.presses==0,
            "revising consent or withdrawing a secret plan cannot spend the crew's turn budget");

        var plans=Open(6);
        Check(plans.Act(1,26,1020) && !JsonUtility.ToJson(plans.ForVisitor()).Contains("bids") &&
            plans.marks[1]==0 && plans.Act(1,27,1021) && plans.Act(1,19,1022) && plans.Remove(0) &&
            plans.starter==1 && plans.stage==1 && plans.marks[1]==19 && !plans.Act(1,0,1023) &&
            plans.Act(1,1,1024) && plans.won && plans.choice==19,
            "an amended plan stays private until the last seal, then only the new captain can choose");
        var saved=new Playbill{plans=9,planLee=3,planTrips=11,planLast=37,planBest=29};
        string prior=JsonUtility.ToJson(saved);
        saved.File(plans);
        Check(plans.GuestChart && JsonUtility.ToJson(saved)==prior,
            "choosing a practice chart after the captain leaves cannot erase a saved course or its records");
        var leader=Open(6);
        leader.Act(1,12,1050);leader.Act(0,15,1051);leader.Act(0,1,1052);
        saved.File(leader);
        Check(!leader.GuestChart && saved.plans==13 && saved.planTrips==0,
            "the original captain may still adopt a crew member's plan and start a new record");
        var relay=Open(5);
        relay.Act(0,2,1020);relay.Act(1,0,1021);relay.Act(0,1,1022);
        Check(relay.Remove(1) && relay.turn==0 && relay.ForVisitor().route=="002" && relay.ForVisitor().samples==0 &&
            relay.Act(0,0,1030) && relay.step==5 && relay.Act(0,1,1040) && relay.won && relay.route.Length==6,
            "withdrawal hands only the last sounding to the remaining seat and solo mate");

        var hand=new CoopSession.Pairing{kind=CoopSession.PairKind.Hands,ticket=9,from=1,to=2,
            agreed=true,a=1,b=2,shown=10,until=14};
        Check(!hand.AskAgain(2,9) && !hand.AskAgain(3,11) && hand.AskAgain(1,11) &&
            !hand.AskAgain(1,12) && hand.again!=3 && hand.AskAgain(2,15) && hand.again==3 &&
            !hand.AskAgain(2,18),"no early, outsider or unilateral rematch, with time for the second reply");
        var heat=new SpratCourse{ticket=27,game=SpratCourse.Hide,go=10,end=40,seeker=1};
        var diver=new CoopSession.Berth{id=2,swimId=26};
        bool InPool(float now)=>CoopSession.PoolOpenFor(diver,heat,now);
        Check(!InPool(12),"an old entry has no pool privileges");
        diver.swimId=27;
        Check(!InPool(9) && InPool(10) && !InPool(40),"hiders can enter only while the clock runs");
        diver.id=1;
        Check(!InPool(19.99f) && InPool(20),"the seeker waits the full head start on every peer");
        diver.back=true;
        Check(!InPool(21),"finished swimmers have no pool privileges");
        diver.back=false;heat.game=SpratCourse.Basket;
        Check(!InPool(21),"a dockside game cannot grant pool air");

        // Construct only transient host records. No live peers or saves are touched.
        const BindingFlags nested=BindingFlags.NonPublic;
        const BindingFlags methods=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
        object Record(string name)=>Activator.CreateInstance(typeof(CoopSession).GetNestedType(name,nested),true);
        object Invoke(object record,string method,params object[] args)=>
            record.GetType().GetMethod(method,methods).Invoke(record,args);
        var original=Record("Peer");
        var replacement=Record("Peer");
        var poll=Record("Ballot");
        Invoke(poll,"Cast",original,2);
        Check((int)Invoke(poll,"Read",original)==2 && (int)Invoke(poll,"Read",replacement)==0,
            "a replacement in the same chair does not inherit a course vote");
        Invoke(poll,"Retire",0);
        Check((int)Invoke(poll,"Read",original)==0,"a departed voter must cast again");
        var catches=Record("CatchRun");
        Check((bool)Invoke(catches,"Add",original,"sprat","practice-fish",false,1f,false) &&
            (bool)Invoke(catches,"Contributed",original) && !(bool)Invoke(catches,"Contributed",replacement) &&
            !(bool)Invoke(catches,"Add",replacement,"sprat","practice-fish",false,2f,false),
            "crew credit follows the contributor, and duplicate fish stay excluded");
        var pen=Record("LampStroke");
        for(int i=0;i<127;i++)Invoke(pen,"Ink",Vector3.zero);
        Invoke(pen,"Leave");Invoke(pen,"Ink",Vector3.zero);
        var points=(System.Collections.ICollection)pen.GetType().GetField("points",methods).GetValue(pen);
        Check(points.Count<=128,"the last stroke break also fits the exposure budget");

        var fleet=Record("FishingCrews");
        var reserve=Get(session,"reserve");
        var one=Invoke(fleet,"Aboard",p.Boat);
        var two=Invoke(fleet,"Aboard",reserve);
        bool Land(object run,object actor,string species,string key,bool expectedPrize)
        {
            object[] args={actor,species,key,true,50f,false};
            return (bool)Invoke(run,"Add",args) && (bool)args[5]==expectedPrize;
        }
        Check(one!=two && one==Invoke(fleet,"Aboard",p.Boat) &&
            Land(one,original,"sprat","one",false) && !Land(two,replacement,"sprat","one",false) &&
            Land(two,replacement,"sprat","two",false) && Land(one,original,"eel","three",false) &&
            Land(two,replacement,"eel","four",false) && Land(two,replacement,"cod","five",true) &&
            Land(one,original,"cod","six",true) && (int)Get(two,"count")==3 && (int)Get(one,"count")==3,
            "two hulls can earn a mixed catch simultaneously while a specimen still counts only once");

        var roster=typeof(CoopSession).GetNestedType("Crew",nested);
        object Hull()=>Activator.CreateInstance(roster,methods,null,new[]{reserve},null);
        object a=Hull(),c=Hull();
        object counter=Get(session,"courseTicket");
        try
        {
            Call(session,"CountCourses",a,Time.time);
            Call(session,"CountCourses",c,Time.time);
            int ticket=(int)Get(Get(a,"poll"),"serial");
            Call(session,"CountCourses",a,Time.time);
            Check(ticket>0 && ticket!=(int)Get(Get(c,"poll"),"serial") && ticket==(int)Get(Get(a,"poll"),"serial"),
                "idle course tickets identify a hull and stay stable through the next roster update");
        }
        finally{Set(session,"courseTicket",counter);}

        // Transient guest identities share the test motor for one synchronous
        // frame. No photos are taken and no peer packets are sent.
        var peers=(IDictionary)Get(session,"peers");
        var cards=(IDictionary)Get(session,"berths");
        var lines=(IDictionary)Get(session,"partnerStrokes");
        const int guest=9001;
        var activeWren=Get(session,"rescueBoat");
        var activePump=Get(session,"pumpCarrier");
        var courier=Get(session,"courier");
        bool pressure=motor.Pressurized,raft=motor.RaftSeat;
        if(peers.Contains(guest) || cards.Contains(guest) || (bool)Get(session,"timedExposure") || lines.Count>0)
            throw new InvalidOperationException("Signal crew fixture requires an idle shutter and a free test seat.");
        object Seat(object who)
        {
            var diver=Activator.CreateInstance(Get(session,"local").GetType(),new object[]{motor});
            Set(who,"Id",guest);Set(who,"Diver",diver);
            var harbor=Get(who,"Harbor");
            Set(harbor,"arrived",true);
            var card=(CoopSession.Berth)Get(harbor,"card");
            card.id=guest;card.portrait=card.carryingPump=true;
            cards[guest]=card;peers[guest]=who;
            return diver;
        }
        bool Allowed(object actor)=>(bool)Call(session,"CanPrint",guest,actor);
        try
        {
            motor.Pressurized=true;
            Check(CoopSession.PairStationBusy(motor),"a pressure transfer must break a buddy attachment");
            motor.Pressurized=pressure;
            var actor=Seat(original);
            Set(session,"courier",guest);Set(session,"pumpCarrier",original);
            var skiff=Record("Wren");
            Set(skiff,"serial",17);Set(skiff,"pilot",guest);Set(skiff,"helm",original);
            Check((bool)Invoke(skiff,"Current",16,true) && !(bool)Invoke(skiff,"Current",17,true) &&
                (bool)Invoke(skiff,"Current",17,false) && !(bool)Invoke(skiff,"Current",18,false) &&
                !JsonUtility.ToJson(skiff).Contains("\"helm\""),
                "a delayed skiff update cannot relaunch a stowed boat or serialize the helm connection");
            Check((bool)Call(session,"HoldsPump",original,false) && (bool)Invoke(skiff,"Assigned",guest,original),
                "the live connection can hold a ram and owns its assigned rescue seat");
            Call(session,"StartExposure");
            Check(Allowed(actor),"a willing diver can join a timed exposure");
            lines[guest]=Record("LampStroke");
            var card=(CoopSession.Berth)cards[guest];
            card.portrait=false;Call(session,"ReviewExposure");card.portrait=true;
            Check(!Allowed(actor) && !lines.Contains(guest),"withdrawing portrait permission erases the stroke for this whole shot");
            Call(session,"CancelLight");
            Call(session,"StartExposure");
            Check(Allowed(actor),"a new exposure honors fresh portrait permission");
            var substitute=Seat(replacement);
            Call(session,"ReviewExposure");
            Check(!Allowed(actor) && !Allowed(substitute),"a replacement cannot inherit a timed portrait invitation");
            Check(!(bool)Call(session,"HoldsPump",original,false) && !(bool)Call(session,"HoldsPump",replacement,false),
                "a stale carrier or replacement cannot claim the previous connection's ram");
            Set(session,"rescueBoat",skiff);
            motor.RaftSeat=true;
            Call(session,"WrenOrder",guest,replacement,new CoopInput{slot=2,revision=17,z=1});
            Call(session,"FreeWrenSeat",guest,false);
            Check(!(bool)Invoke(skiff,"Assigned",guest,replacement) && (float)Get(skiff,"power")==0 && motor.RaftSeat,
                "a replacement helmsman cannot steer or be moved by another diver's launch");
        }
        finally
        {
            Call(session,"CancelLight");
            motor.Pressurized=pressure;motor.RaftSeat=raft;
            Set(session,"rescueBoat",activeWren);Set(session,"courier",courier);Set(session,"pumpCarrier",activePump);
            cards.Remove(guest);peers.Remove(guest);
        }
    }
}
#endif

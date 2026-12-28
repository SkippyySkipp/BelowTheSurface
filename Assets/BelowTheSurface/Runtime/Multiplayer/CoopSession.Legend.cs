using System;
using BelowTheSurface.Inventory;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        int LegendState()
        {
            var state=new HashCode();
            state.Add(OwnBerth?.book?.offing?.revision);
            foreach(var card in berths.Values)if(!string.IsNullOrEmpty(card.loanChart))
                state.Add(HashCode.Combine(card.id,card.dock,card.loanChart));
            return state.ToHashCode();
        }
        static string Replica(Berth shelf,Berth reader)
        {
            if(shelf==null || reader==null || reader.dock<=0 || shelf.dock!=reader.dock)return null;
            if(shelf==reader)return shelf.book?.offing?.flagship?.route;
            var offer=shelf.loanChart;
            return offer?.Length==LegendRun.Length+32?offer:null;
        }
        void LegendLines(Berth b,bool atHome,Action<string,string,string,Action,bool> line)
        {
            var log=b.book.Offing;
            var chart=log.flagship?.route;
            if(LegendRun.Read(log.lastMilestone,out var latest) && chart!=latest.chart)
                line(latest.Name,chart==null?"Pin this crossing. Keep your boat.":"Replaces your two pages and recalls the loan.",
                    chart==null?"Retire":"Replace",()=>Order(120,4,-1,log.revision,latest.chart),atHome);
            if(LegendRun.Read(chart,out var pinned))
            {
                line(pinned.Name,log.flagship.Summary(),"Relive",()=>OpenLegend(b,b),atHome);
                bool shared=!string.IsNullOrEmpty(b.loanChart);
                line("Training replica",shared?"Available to this crew at the pier. Recall ends active runs.":
                    "Share only this route and its limits with this crew.",shared?"Recall":"Lend",
                    ()=>Order(120,4,shared?-3:-2,log.revision,chart),atHome);
            }
            foreach(var shelf in berths.Values)
            {
                if(shelf==b || Replica(shelf,b) is not string loan ||
                    !LegendRun.Read(loan.Substring(0,LegendRun.Length),out var copy))continue;
                line(copy.Name,"From "+shelf.name+"   ·   "+LegendRun.Line(copy.original)+"   ·   Your log only.",
                    "Borrow",()=>OpenLegend(shelf,b),atHome);
            }
            if(LegendRun.Read(log.borrowed?.route,out var visit))
                line("Last loan   ·   "+visit.Name,log.borrowed.Summary(),null,null,false);
        }

        // Called after HarborOrder has checked revision, dock, diver and room.
        // Never import a course from the caller. Replay the exact current offer
        // with a fresh nonce on every loan, including a recall and immediate relend.
        bool LegendOrder(Peer peer,Berth b,CoopInput input,out string result)
        {
            result=null;
            var p=peer.Diver.Profile;
            var log=p.Harbor.Offing;
            int lender=input.aquarium;
            if(!peer.Harbor.arrived || b!=peer.Harbor.card || input.identity==null ||
                input.revision!=log.revision || input.identity.Length>367)return false;
            if(lender==-1)
            {
                if(!log.Retire(input.identity))return false;
                b.loanChart=null;
                result="Legend pinned. The original vessel is still in your fleet.";
            }
            else if(lender is -2 or -3)
            {
                if(input.identity!=log.flagship?.route || !LegendRun.Read(input.identity,out _) ||
                    (lender==-2)!=string.IsNullOrEmpty(b.loanChart))return false;
                b.loanChart=lender==-2?input.identity+Guid.NewGuid().ToString("N"):null;
                result=lender==-2?"Training replica at the pier.":"Training replica recalled.";
                log.revision++;
            }
            else
            {
                if(lender<=0 || !peers.TryGetValue(lender,out var keeper) || !keeper.Harbor.arrived ||
                    !berths.TryGetValue(lender,out var shelf) || shelf!=keeper.Harbor.card ||
                    shelf.id!=lender || shelf.book!=keeper.Diver.Profile.Harbor ||
                    Replica(shelf,b) is not string offer || !AtHomePier(shelf,keeper.Diver.Body.position) ||
                    input.identity.Length!=offer.Length+LegendRun.Frames ||
                    !input.identity.StartsWith(offer,StringComparison.Ordinal))return false;
                string chart=keeper.Diver.Profile.Harbor.Offing.flagship?.route;
                if(chart?.Length!=LegendRun.Length || !offer.StartsWith(chart,StringComparison.Ordinal) ||
                    !log.Rehearse(chart,input.identity.Substring(offer.Length),keeper!=peer,input.revision))return false;
                result=keeper==peer?log.flagship.Summary():"Your loan log   ·   "+log.borrowed.Summary();
            }
            p.SaveHarbor();
            return true;
        }
        void OpenLegend(Berth shelf,Berth reader)
        {
            // Guest cards are replaced on a reliable refresh, even when the
            // visible row did not change. Rebind by seat owner and exact offer.
            if(!ledgerOpen || Race || reader.id!=MyBerth || OwnBerth is not Berth current ||
                !berths.TryGetValue(shelf.id,out var live) || !AtHomePier(current,local.Body.position) ||
                Replica(live,current) is not string offer || Replica(shelf,reader)!=offer || offer.Length<LegendRun.Length ||
                !LegendRun.Read(offer.Substring(0,LegendRun.Length),out var run))return;
            OpenStudy(19,"Ship’s legend","Return to shipwright",new Color(.05f,.23f,.28f),28);
            sideView=new Offshore(this,researchRoom,researchLens,current.book.Offing,4,current.routeSeed,0);
            sideView.FitReplica(run,shelf.id,offer);
            SideTick();
        }
        void LegendTick(Offshore s,Berth reader,VoyageInput keys)
        {
            if(!berths.TryGetValue(s.lender,out var shelf) || Replica(shelf,reader)!=s.offer)
            {CloseStudy();return;}
            if(s.SailReplica(keys,ledger.Q<Label>("inhabitant"),benchHelp))
                Order(120,4,s.lender,s.revision,s.offer+s.tape.ToString());
        }
        sealed partial class Offshore
        {
            internal LegendRun legend;
            internal int lender;
            internal string offer;
            readonly Transform[] replica=new Transform[3],beacons=new Transform[3];
            Transform tow;
            internal void FitReplica(LegendRun voyage,int id,string seal)
            {
                lender=id;offer=seal;legend=voyage;
                skiff.gameObject.SetActive(false);
                tape.Clear();
                for(int i=0;i<3;i++)
                {
                    meals[i].gameObject.SetActive(false);
                    replica[i]=Haven(HarborLog.fleetNames[voyage.Hull(i)-1],skiff.parent,Vector3.zero,.129f);
                    var marker=beacons[i]=FoundryPart("ChorusRipple",coast,Vector3.zero);
                    marker.localScale=Vector3.one*.146f;
                    TintStudy(marker,40);
                    foreach(var side in new[]{0,1})
                        buoys[2*i+side].localPosition=new Vector3((side==0?voyage.Left(i):voyage.Right(i))*.00156f,
                            -.02f,(i+1)*3.41f);
                }
                if(voyage.course==2)tow=FoundryPart("WayfarerSkiff",skiff.parent,Vector3.zero);
                if(tow)tow.localScale=Vector3.one*.312f;
            }
            internal bool SailReplica(VoyageInput keys,Label title,Label help)
            {
                if(keys.retry)
                {
                    LegendRun.Read(legend.chart,out var replay);legend=replay;
                    delta=0;tape.Clear();playing=pulse=buffered=false;
                }
                var a=legend;
                if(keys.available && !a.Home && a.fault==null)
                {
                    if(keys.start)
                    {
                        playing=!playing;
                        if(!playing)pulse=buffered=false;
                    }
                    if(playing)
                    {
                        if(a.course==3 && keys.pulse)pulse=true;
                        buffered|=keys.pressed;
                        delta+=Mathf.Min(.32f,Time.unscaledDeltaTime);
                        while(delta>=.1f && playing)
                        {
                            int key=1+keys.x+(keys.action || buffered?3:0)+(pulse?6:0);
                            delta-=.1f;pulse=buffered=false;
                            if(!a.Move(key)){playing=false;break;}
                            tape.Append((char)('0'+key));
                            if(a.ticks%LegendRun.Leg==0)DiveAudio.Play(a.fault!=null?"HullStress":"Click",.3f);
                            if(a.Home || a.fault!=null)playing=false;
                        }
                    }
                }
                int k=a.Current;
                float time=Time.unscaledTime;
                coast.localPosition=Vector3.back*(a.ticks*3.41f/LegendRun.Leg);
                for(int i=0;i<3;i++)
                {
                    replica[i].gameObject.SetActive(i==k);
                    beacons[i].localPosition=new Vector3(a.Target(i,(a.original&(1<<i))!=0)*.00156f,
                        .066f+.013f*Mathf.Sin(3*time),3.41f*(i+1));
                }
                var ship=replica[k];
                ship.localPosition=new Vector3(a.x*.00156f,.011f*Mathf.Sin(2*time),0);
                ship.localRotation=Quaternion.Euler(0,180+a.speed*.052f,-a.speed*.034f);
                if(tow)tow.localPosition=new Vector3(a.tow*.00156f,0,-.82f);
                camera.transform.localPosition=new Vector3(ship.localPosition.x*.56f,1.67f,-2.37f);
                camera.transform.LookAt(skiff.parent.position+new Vector3(ship.localPosition.x*.55f,0,1.32f));
                string original=LegendRun.Line(a.original);
                string side=a.x<a.Gate(k)?"L":"R";
                string task=a.course switch{
                    1=>"Release F at the crest",2=>"Keep tow inside",
                    3=>"Q   "+PilotBook.Symbols[a.symbol]+" → "+PilotBook.Symbols[a.Code(k)]+"   ·   Hold F",
                    4 when a.rig==0=>"Low mast arm to right",4 when a.rig==1=>"Keel ledge to left",
                    _=>"Hold F before the post"};
                title.text=a.Home?"Captain   "+original+"    /    You   "+LegendRun.Line(a.turns)+"   ·   "+a.Score:
                    a.fault??(HarborLog.fleetNames[a.Hull(k)-1]+"   ·   "+(k+1)+"/3   ·   "+task+
                    "   ·   "+side+(a.CurrentDrift>0?"  →":"  ←")+"   ·   "+((LegendRun.Leg-a.ticks%LegendRun.Leg)*.1f).ToString("0.0")+" s");
                help.text=a.Home?(a.turns==a.original?"Matched the captain":"New second page")+"   ·   E   File in your log   ·   R   Replay":
                    a.fault!=null?"R   Retry from the first post. No loss.":
                    "Captain’s rings   "+original+"   ·   Space   Sail / pause   ·   A D   Steer   ·   F   Slow   ·   R   Retry";
                return a.Home && keys.save;
            }
        }
    }
}

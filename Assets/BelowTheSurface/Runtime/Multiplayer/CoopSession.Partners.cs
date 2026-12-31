using System;
using System.Collections.Generic;
using BelowTheSurface.Boats;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // Card fields contain only what both endpoints may see. Guesses are private to the host
        // until both have committed. Links and assignments expire with the connection.
        internal enum PairKind { Off, Swim, Line, Air, Hands }
        [Serializable] internal sealed class Pairing
        {
            public PairKind kind;
            public int ticket,from,to,a,b,litres,again,round;
            public float until,shown;
            public bool agreed,drafting;
            internal int Other(int id)=>id==from?to:id==to?from:0;
            internal bool Active=>ticket>0 && kind!=PairKind.Off;
            int Side(int id)=>id==from?1:id==to?2:0;
            internal bool ReadyAgain(int id)=>(again&Side(id))!=0;
            internal bool AskAgain(int id,float now)
            {
                if(!Active || kind!=PairKind.Hands || !agreed || Side(id)==0 || ReadyAgain(id) ||
                    shown<=0 || now<shown || now>=until || a==0 || b==0)return false;
                again|=Side(id);
                // Give the other player a few seconds to open M. A duplicate
                // request cannot keep someone in the challenge indefinitely.
                if(again!=3)until=Max(until,now+6);
                return true;
            }
            internal string Name=>kind switch
            {
                PairKind.Swim=>"Swim together",PairKind.Line=>"Buddy tether",
                PairKind.Air=>"Share air",PairKind.Hands=>"Rock paper scissors",_=>""
            };
            internal string Outcome(int id)
            {
                if(a==0 || b==0 || shown<=0)return "";
                int x=id==from?a:b,y=id==from?b:a;
                return Throws[x]+" / "+Throws[y]+"   ·   "+(x==y?"Tie":(x-y+3)%3==1?"You win":"They win");
            }
        }

        static readonly string[] Throws={"","Rock","Paper","Scissors"};
        static readonly string[] Roles={"Deckhand","Captain","Medic","Mechanic","Explorer"};
        static readonly string[] Jobs={"Standard duties. Everyone keeps all controls.","Get a second gale warning on deck.",
            "Give air 25% faster. The same reserve stays in your tank.","Use 10% less scooter charge.",
            "Recognise faint detector signals."};
        int pairTicket,localPick,pickTicket,releasedTicket;
        float deckWarning;
        static bool Linked(Berth b)=>b?.link?.Active==true;
        internal static bool PairStationBusy(BoatTestPlayer motor)=>!motor || motor.RaftSeat || motor.Seating ||
            motor.Pressurized || motor.ChamberLine || motor.ChamberEmergency || motor.HasPanel;
        static bool CanPair(Diver d,PairKind kind)
        {
            if(PairStationBusy(d.Motor) || d.Health.IsDead || d.Health.Critical || d.Motor.LifeVest || d.Motor.InGuardianAttack ||
                d.Motor.Struggling || d.Motor.Carried || d.Motor.Carrying || d.Motor.Climbing || d.Motor.Pulling ||
                d.Motor.Hooked || d.Motor.HaulingRam || d.Profile.InCabin || d.Profile.OverLimit || d.Profile.PredatorNearby)return false;
            if(kind==PairKind.Hands)return EmptyGrip(d) && !d.Motor.IsSwimming && !d.Profile.Learning;
            if(!CanClean(d) || DivingBell.Sheltered(d.Motor.View.position))return false;
            return kind!=PairKind.Air || !d.Vitals.UnlimitedOxygen && !d.Vitals.GodMode &&
                d.Vitals.DepthMeters<d.Vitals.ClosedCircuitDepth && d.Vitals.Oxygen>0;
        }
        internal static float PartnerRange(PairKind kind)=>kind switch
        {
            PairKind.Swim=>6f,PairKind.Line=>5.2f,PairKind.Air=>2.75f,_=>3.7f
        };
        bool Compatible(Diver a,Diver b,PairKind kind,bool offering)
        {
            if(a==b || !a.Profile.Boat || a.Profile.Boat!=b.Profile.Boat || !CanPair(a,kind) || !CanPair(b,kind))return false;
            float reach=PartnerRange(kind);
            if(offering)reach=Min(reach,3.35f);
            Vector3 delta=b.Motor.View.position-a.Motor.View.position;
            if(delta.sqrMagnitude>reach*reach || school.Obstructed(a.Motor.View,delta))return false;
            return kind!=PairKind.Air || !offering || a.Vitals.Oxygen>31 &&
                b.Vitals.MaximumOxygen-b.Vitals.Oxygen>.1f;
        }
        void Detach(Pairing link)
        {
            if(link==null || !link.Active)return;
            void Unpair(int id)
            {
                if(!peers.TryGetValue(id,out var p))return;
                var moor=p.Harbor;
                if(moor.card.link!=link)return;
                moor.card.link=null;
                moor.guess=0;
                moor.airGiven=0;
                p.Diver.Vitals.InStep=false;
                p.Diver.Motor.BuddyOut=Vector3.zero;
            }
            Unpair(link.from);Unpair(link.to);
            nextHarbor=0;
        }
        void PartnerOrder(int id,Peer peer,CoopInput input)
        {
            var m=peer.Harbor;
            var b=m.card;
            var link=b.link;
            if(b.id!=id || !peers.TryGetValue(id,out var current) || current!=peer)return;
            if(input.slot==6)
            {
                if(Linked(b) && link.ticket==input.revision && link.Other(id)!=0)Detach(link);
                return;
            }
            if(Race || !m.arrived)return;
            float now=Time.time;
            if(input.slot==16)
            {
                b.portrait=input.specimen==1;
                nextHarbor=0;
                return;
            }
            if(input.slot is >=13 and <=15){SpratOrder(id,peer,input);return;}
            if(peer.TransferStage!=0 || Training(b,AtMeet(b)))return;
            if(input.slot==11 || input.slot==12){CourseOrder(id,peer,input);return;}
            if(input.slot==10)
            {
                if((uint)input.specimen>=Roles.Length || Linked(b) || now<m.dutyAfter || peer.Diver.Health.IsDead)return;
                b.duty=input.specimen;
                m.dutyAfter=now+5;
                nextHarbor=0;
                return;
            }
            if(input.slot is >=1 and <=4)
            {
                if(Linked(b) || id==input.specimen || now<m.offerAfter || !peers.TryGetValue(input.specimen,out var other) ||
                    !other.Harbor.arrived || other.TransferStage!=0 || Linked(other.Harbor.card) ||
                    Training(other.Harbor.card,AtMeet(other.Harbor.card)))return;
                var kind=(PairKind)input.slot;
                if(!Compatible(peer.Diver,other.Diver,kind,true))
                {Tell(id,kind==PairKind.Hands?"Stand nearby with empty hands.":"Dive closer and check both tanks and lines.",null);return;}
                m.offerAfter=now+4;
                var offer=new Pairing{kind=kind,from=id,to=input.specimen,ticket=++pairTicket,until=now+14};
                b.link=other.Harbor.card.link=offer;
                m.guess=other.Harbor.guess=0;
                m.airGiven=0;
                nextHarbor=0;
                Tell(offer.to,offer.Name+"?   [Y] Accept   [M] Crew   ·   Expires in 14 s",null);
                return;
            }
            if(!Linked(b) || link.ticket!=input.revision || now>=link.until ||
                !peers.TryGetValue(link.Other(id),out var partner) || partner.Harbor.card.link!=link ||
                !partner.Harbor.arrived || partner.TransferStage!=0 || Training(partner.Harbor.card,AtMeet(partner.Harbor.card)))return;
            if(input.slot==5 && id==link.to && !link.agreed)
            {
                if(!Compatible(partner.Diver,peer.Diver,link.kind,true)){Detach(link);return;}
                link.agreed=true;
                link.until=now+(link.kind==PairKind.Hands?19:link.kind==PairKind.Air?9:3600);
                nextHarbor=0;
                if(link.kind==PairKind.Hands)
                {
                    Tell(link.from,"Choose a hand under M   ·   Crew games",null);
                    Tell(link.to,"Choose a hand under M   ·   Crew games",null);
                }
                return;
            }
            if(!link.agreed || link.kind!=PairKind.Hands)return;
            if(input.slot==17)
            {
                if(!link.AskAgain(id,now))return;
                if(!Compatible(peer.Diver,partner.Diver,PairKind.Hands,true)){Detach(link);return;}
                if(link.again==3)
                {
                    m.guess=partner.Harbor.guess=0;
                    b.link=partner.Harbor.card.link=new Pairing{kind=PairKind.Hands,from=link.from,to=link.to,
                        ticket=++pairTicket,agreed=true,until=now+19,round=Min(999,link.round+1)};
                }
                else Tell(link.Other(id),"Rematch? Open M and press R. Y to end.",null);
                nextHarbor=0;
                return;
            }
            if(m.guess!=0 || input.slot is <7 or >9 || link.shown>0)return;
            m.guess=input.slot-6;
            if(partner.Harbor.guess==0)return;
            link.a=peers[link.from].Harbor.guess;
            link.b=peers[link.to].Harbor.guess;
            link.shown=now+.52f;link.until=link.shown+4.15f;
            nextHarbor=0;
        }

        static bool InFormation(Diver a,Diver b)
        {
            var v=a.Motor.Velocity;var u=b.Motor.Velocity;
            return (a.Body.position-b.Body.position).sqrMagnitude<=3.5f*3.5f &&
                v.sqrMagnitude>.34f && u.sqrMagnitude>.34f && Vector3.Dot(v.normalized,u.normalized)>.71f;
        }
        static void SoftLimit(Diver a,Diver b)
        {
            var delta=a.Body.position-b.Body.position;
            var direction=delta.normalized*SmoothStep(0,.39f,InverseLerp(3.55f,5.15f,delta.magnitude));
            a.Motor.BuddyOut=direction;
            b.Motor.BuddyOut=-direction;
        }
        static float AirStep(PlayerVitals source,PlayerVitals sink,float amount)
        {
            if(source==sink || !source || !sink || !source.HeadUnderwater || !sink.HeadUnderwater ||
                source.GodMode || source.UnlimitedOxygen || sink.GodMode || sink.UnlimitedOxygen ||
                source.DepthMeters>=source.ClosedCircuitDepth || sink.DepthMeters>=sink.ClosedCircuitDepth ||
                !float.IsFinite(amount) || amount<=0)return 0;
            amount=Min(amount,Min(source.Oxygen-LeaveAir,sink.MaximumOxygen-sink.Oxygen));
            if(amount<.001f || !source.Decant(amount,LeaveAir))return 0;
            if(sink.RestoreOxygen(amount))return amount;
            source.RestoreOxygen(amount);
            return 0;
        }
        void AdvancePartners(float dt)
        {
            float now=Time.time;
            foreach(var pair in peers)
            {
                var a=pair.Value;
                var deck=a.Harbor.card;
                if(!Linked(deck))continue;
                var link=deck.link;
                if(Race || now>=link.until || !a.Harbor.arrived || a.TransferStage!=0 || Training(deck,AtMeet(deck)) ||
                    !peers.TryGetValue(link.Other(pair.Key),out var other) || !other.Harbor.arrived ||
                    other.TransferStage!=0 || other.Harbor.card.link!=link || Training(other.Harbor.card,AtMeet(other.Harbor.card))){Detach(link);continue;}
                if(pair.Key!=link.from)continue;
                if(!Compatible(a.Diver,other.Diver,link.kind,!link.agreed)){Detach(link);continue;}
                if(!link.agreed)continue;
                if(link.kind==PairKind.Swim || link.kind==PairKind.Line)
                {
                    link.drafting=InFormation(a.Diver,other.Diver);
                    a.Diver.Vitals.InStep=other.Diver.Vitals.InStep=link.drafting;
                    if(link.kind==PairKind.Line)SoftLimit(a.Diver,other.Diver);
                }
                else if(link.kind==PairKind.Air)
                {
                    float rate=deck.duty==2?6.25f:5;
                    float moved=AirStep(a.Diver.Vitals,other.Diver.Vitals,Min(rate*Clamp(dt,0,.15f),24-a.Harbor.airGiven));
                    if(moved<=0 && dt>.001f){Detach(link);continue;}
                    a.Harbor.airGiven+=moved;
                    link.litres=FloorToInt(a.Harbor.airGiven);
                    if(a.Harbor.airGiven>=23.999f)Detach(link);
                }
            }
        }
        void TeamInput(int action,int arg=0,int ticket=0)
        {
            var input=new CoopInput{type="partner",slot=action,specimen=arg,revision=ticket};
            if(school.Replica)Send(input);
            else if(peers.TryGetValue(MyBerth,out var host))PartnerOrder(MyBerth,host,input);
            if(action>=7 && action<=9){localPick=action-6;pickTicket=ticket;}
            if(action==6 && local!=null && (OwnBerth?.link==null || OwnBerth.link.ticket==ticket))
            {
                releasedTicket=ticket;
                local.Vitals.InStep=false;
                local.Motor.BuddyOut=Vector3.zero;
            }
        }
        bool CrewKeys(Keyboard kb)
        {
            if(kb==null || !Application.isFocused || NamingCrab || panel || stage!=null || Race ||
                local.Health.IsDead || OwnBerth==null || local.Inventory.IsOpen || !local.Motor.enabled)return false;
            if(!ledgerOpen && (local.Inventory.MenuOpen || local.Motor.MenuOpen))return false;
            if(kb.mKey.wasPressedThisFrame)
            {
                if(shutter>0){shutter=0;CancelLight();HarborNotice("Timer cancelled");return true;}
                if(ledgerOpen && chapter==CrewPage){CloseLedger();return true;}
                passagePrompt=false;crewShortcut=true;OpenChapter(CrewPage);return true;
            }
            if(!Linked(OwnBerth))return false;
            var link=OwnBerth.link;
            if(ledgerOpen && chapter==CrewPage && kb.rKey.wasPressedThisFrame && !kb.yKey.wasPressedThisFrame &&
                link.kind==PairKind.Hands && link.shown>0 && TideClock>=link.shown && !link.ReadyAgain(MyBerth))
            {
                TeamInput(17,0,link.ticket);
                return true;
            }
            if(!kb.yKey.wasPressedThisFrame)return false;
            TeamInput(link.agreed || link.from==MyBerth?6:5,0,link.ticket);
            return true;
        }
        string PartnerReadout(Berth b)
        {
            var link=b.link;
            if(!Linked(b))return "";
            bool donor=link.from==b.id;
            if(!link.agreed)return link.Name+(donor?"   ·   Waiting   [Y] Cancel":"   ·   [Y] Accept   [M] Crew");
            if(link.kind==PairKind.Hands)
            {
                if(link.shown>0 && TideClock>=link.shown)
                    return link.Outcome(b.id)+(link.ReadyAgain(b.id)?"   ·   Rematch offered":"   ·   M then R to replay");
                return "Round "+(link.round+1)+(link.shown>0?"   ·   Reveal":pickTicket==link.ticket?
                    "   ·   Hand locked":"   ·   Choose in M");
            }
            var mate=Source(link.Other(b.id));
            if(mate==null)return "Link interrupted   ·   [Y] Release";
            float gap=(mate.Motor.View.position-local.Motor.View.position).magnitude;
            string range=$"{gap:0.0} m";
            if(link.kind==PairKind.Air)
            {
                // Guests receive each diver's live tank reading with their pose.
                float theirs=mate.Vitals.Oxygen,mine=local.Vitals.Oxygen;
                return $"Air   {(donor?mine:theirs):0} → {(donor?theirs:mine):0}   ·   {link.litres} sent   ·   {range}   [Y] Release";
            }
            bool tether=link.kind==PairKind.Line;
            string motion=link.drafting?"In step   −8% air":tether && gap>3.55f?"Line tight":"Swim alongside";
            if(gap>PartnerRange(link.kind)-.73f)motion="Close up or link will release";
            return motion+"   ·   "+range+"   [Y] Release";
        }
    }
}

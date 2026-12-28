using BelowTheSurface.Ocean;
using UnityEngine;
using static BelowTheSurface.Ocean.SpratCourse;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        int heatTicket;
        sealed class LengthLog
        {
            internal SpratCourse course;
            internal Vector3 last,through;
            internal float sampled,gateAt;
            internal bool submerged;
            internal int[] splits;
        }
        SpratCourse AtMeet(Berth b)=>b!=null && b.dock>0 && berths.TryGetValue(b.dock,out var port)?port.meet:null;
        static bool Entered(Berth b,SpratCourse c)=>b!=null && c!=null && c.ticket>0 && c.game>0 && b.swimId==c.ticket;
        static bool Training(Berth b,SpratCourse c)=>Entered(b,c) && c.Running && !b.back;
        // The seeker's ten-second wait is on dry land, including on replicas.
        internal static bool PoolOpenFor(Berth b,SpratCourse c,float now)=>Training(b,c) &&
            c.game!=Basket && now>=c.go+(c.game==Hide && b.id==c.seeker?10:0) && now<c.end;
        static bool InHeat(Peer p,SpratCourse c)=>Training(p.Harbor.card,c) && p.length?.course==c;
        static void SwimPermit(Diver d,bool allowed)
        {
            if(!d.Motor || !d.Vitals)return;
            d.Motor.PoolPace=allowed;
            d.Vitals.PoolAir=allowed;
        }
        bool WithinLane(Peer p)
        {
            var b=p.Harbor.card;
            var heat=AtMeet(b);
            return PoolOpenFor(b,heat,Time.time) && p.length?.course==heat &&
                Pool(berths[b.dock].Local(p.Diver.Motor.View.position));
        }
        void ReturnToPier(Peer p,bool abandon)
        {
            var b=p.Harbor.card;
            SwimPermit(p.Diver,false);
            b.back=true;
            if(abandon){b.swimId=0;b.shot=null;p.length=null;}
            if(!p.Diver.Health.IsDead && p.Diver.Profile.AtHarbor && peers.TryGetValue(b.dock,out var home) &&
                (p.Diver.Motor.IsSwimming || !p.Diver.Motor.IsGrounded))
                DockAt(p,home);
            nextHarbor=0;
        }

        void SpratOrder(int id,Peer peer,CoopInput input)
        {
            var b=peer.Harbor.card;
            var d=peer.Diver;
            if(!berths.TryGetValue(b.dock,out var port) || !port.planted || !d.Profile.AtHarbor || Race ||
                b.id!=id || !peer.Harbor.arrived || d.Health.IsDead)return;
            var c=port.meet;
            if((c?.ticket??0)!=input.revision)return;
            var eye=d.Motor.View;
            var position=port.Local(eye.position);
            var feet=port.Local(d.Body.position);
            float now=Time.time;
            if(input.slot==14)
            {
                // A completed entry remains on the scorecard until the next
                // meet. It is never another trip back to the pier.
                if(InHeat(peer,c))ReturnToPier(peer,true);
                return;
            }
            if(input.slot==13)
            {
                if(!SpratCourse.Select(input.specimen,out int game,out int course))return;
                if(d.Health.Critical || Linked(b) || d.Motor.RaftSeat || d.Motor.LifeVest || d.Motor.PoweredGrip ||
                    d.Motor.Pulling || d.Motor.Aboard || !EmptyGrip(d) || !StartLine(feet) ||
                    !d.Motor.IsGrounded || d.Motor.IsSwimming || d.Motor.Climbing || d.Motor.Hooked ||
                    d.Motor.Carried || d.Motor.Carrying || d.Profile.trial || d.Profile.cupMode>=0 || b.pilot ||
                    d.Vitals.OxygenNormalized<.4f || d.Profile.OverLimit)
                {
                    Tell(id,"Stand midway along the pier with empty hands, clear of the boarding point.",null);return;
                }
                if(c==null || !c.Running)
                {
                    if(c!=null && now<c.end+1)return;
                    int count=0;
                    foreach(var participant in peers.Values)
                        if(participant.Harbor.arrived && participant.Harbor.card.dock==port.id)count++;
                    float go=now+(count>1 || game==Hide?12f:3.5f);
                    c=port.meet=new SpratCourse{game=game,route=course,ticket=++heatTicket,go=go,
                        end=go+(game==Basket?45:game==Medal?32:60),seeker=game==Hide?id:0};
                    foreach(var pair in peers)
                        if(pair.Key!=id && pair.Value.Harbor.card.dock==port.id)
                            Tell(pair.Key,c.Title+"   ·   Join on the pier under M or watch.",null);
                }
                // A plain Join adopts the starter's choice. Nobody can
                // substitute another route after the countdown has begun.
                if(now>=c.go || game!=c.game || course!=0 && c.Course!=course || Entered(b,c))return;
                b.swimId=c.ticket;
                b.back=false;b.swimScore=b.lap=b.split=0;
                b.shot=null;
                c.joined++;
                peer.length=new LengthLog{course=c,last=position,sampled=now,gateAt=c.go,through=Entry,
                    splits=game==Relay?new int[Gates.Length]:null};
                nextHarbor=0;
                return;
            }
            if(input.slot!=15 || !InHeat(peer,c) || now<c.go || now>=c.end || !EmptyGrip(d))return;
            if(c.game==Basket)
            {
                var last=b.shot;
                if(!StartLine(feet) || !d.Motor.IsGrounded || (last?.sequence??0)!=input.specimen ||
                    last!=null && (!last.settled || now<last.released+last.lands+.34f))return;
                var forward=Quaternion.Inverse(port.Rotation)*eye.forward;
                if(forward.x<.48f || position.y is <.35f or >2.5f)return;
                var shot=new CastSprat{released=now,sequence=input.specimen+1};
                shot.Aim(position,forward);
                b.shot=shot;
                nextHarbor=0;
                return;
            }
            if(!Diving(d))return;
            bool Aim(Vector3 q,float distance)
            {
                Vector3 delta=q-eye.position;
                return delta.sqrMagnitude<distance*distance && Vector3.Dot(eye.forward,delta.normalized)>.76f &&
                    !school.Obstructed(eye,delta);
            }
            if(c.game==Medal && b.lap==1 && now-c.go>1.8f && Aim(port.World(Token),1.48f))
            {
                b.swimScore+=Mathf.RoundToInt(25*Mathf.Clamp01((c.end-now)/29f));
                b.lap++;
                ReturnToPier(peer,false);
            }
            if(c.game!=Hide || c.seeker!=id || now<c.go+10 || !Lane(position))return;
            Peer mark=null;
            float reach=1.56f;
            foreach(var pair in peers)
            {
                var p=pair.Value;
                if(pair.Key==id || !InHeat(p,c) || !p.Harbor.arrived || p.Harbor.card.dock!=port.id ||
                    !p.Diver.Profile.AtHarbor || !Diving(p.Diver))continue;
                var contact=p.Diver.Motor.View.position;
                if(!Aim(contact,reach))continue;
                mark=p;reach=Vector3.Distance(eye.position,contact);
            }
            if(mark==null)return;
            b.swimScore++;
            ReturnToPier(mark,false);
            Tell(mark.Id,"Tagged   ·   You can watch from shore.",null);
        }

        void SwimMeet(float now)
        {
            // Closing/removing the host's pier can also remove the course
            // from the loop below. Clear only the affected swimmer's permit.
            foreach(var p in peers.Values)
            {
                var b=p.Harbor.card;
                if(b.swimId==0)continue;
                var heat=AtMeet(b);
                if(!Race && Entered(b,heat) && (b.back || InHeat(p,heat)))continue;
                b.swimId=0;b.back=true;b.shot=null;p.length=null;
                SwimPermit(p.Diver,false);
                nextHarbor=0;
            }
            if(Race)return;
            foreach(var port in berths.Values)
            {
                var c=port.meet;
                if(c==null || !c.Running)continue;
                int entered=0,live=0,escaping=0;
                bool seeker=false;
                foreach(var pair in peers)
                {
                    var p=pair.Value;
                    var b=p.Harbor.card;
                    if(!Entered(b,c))continue;
                    var d=p.Diver;
                    if(b.dock!=port.id || !d.Profile.AtHarbor || !p.Harbor.arrived || d.Health.IsDead)
                    {b.swimId=0;b.back=true;b.shot=null;p.length=null;SwimPermit(d,false);nextHarbor=0;continue;}
                    if(b.back){entered++;continue;}
                    var log=p.length;
                    Vector3 pos=port.Local(d.Motor.View.position);
                    bool deck=c.game==Basket || now<c.go || pair.Key==c.seeker && now<c.go+10;
                    bool swimming=d.Motor.IsSwimming;
                    float elapsed=now-log.sampled;
                    float jump=Vector3.Distance(pos,log.last);
                    bool lost=log.sampled>now || jump>2.3f+Mathf.Min(.55f,elapsed)*7.5f ||
                        !EmptyGrip(d) || d.Health.Critical || d.Motor.LifeVest || d.Motor.PoweredGrip ||
                        d.Motor.Hooked || d.Motor.Pulling || d.Motor.Carrying || d.Motor.Carried || d.Motor.Aboard ||
                        d.Profile.trial || d.Profile.cupMode>=0 || d.Profile.OverLimit || d.Vitals.OxygenNormalized<.26f ||
                        !Pool(pos) || deck && (swimming || !StartLine(port.Local(d.Body.position))) ||
                        !deck && now>c.go+(pair.Key==c.seeker?16:6) && !Lane(pos);
                    if(lost)
                    {
                        ReturnToPier(p,true);
                        Tell(pair.Key,"Practice ended   ·   Course boundary, false start or gear change.",null);
                        continue;
                    }
                    entered++;
                    SwimPermit(d,PoolOpenFor(b,c,now));
                    if(pair.Key==c.seeker)seeker=true;
                    if(c.game==Basket && b.shot!=null && b.shot.Award(Mathf.Min(now,c.end)))
                    {
                        b.swimScore++;
                        nextHarbor=0;
                    }
                    if(c.game==Medal && swimming && now>=c.go && now<c.end && !log.submerged)
                    {
                        log.submerged=true;
                        b.swimScore=Precision(pos);
                        b.lap=1;nextHarbor=0;
                    }
                    if(c.game==Relay && swimming && d.Vitals.HeadUnderwater && now>=c.go && now<c.end && now>log.gateAt+.5f &&
                        c.Pass(log.last,pos,b.lap,out var crossingPoint))
                    {
                        // A swimmer may clip the inside of a turn legally.
                        // Compare their actual intersections to the pace cap.
                        float meters=Vector3.Distance(log.through,crossingPoint);
                        if(now-log.gateAt<meters/5.25f)
                        {ReturnToPier(p,true);continue;}
                        b.split=Mathf.RoundToInt(100*(now-c.go));
                        log.through=crossingPoint;
                        log.splits[b.lap]=b.split;
                        b.lap++;
                        log.gateAt=now;
                        nextHarbor=0;
                        if(b.lap>=Gates.Length){b.swimScore=b.split;ReturnToPier(p,false);}
                    }
                    log.sampled=now;log.last=pos;
                    if(!b.back)
                    {
                        live++;
                        if(c.game==Hide && pair.Key!=c.seeker)escaping++;
                    }
                }
                c.joined=entered;
                bool cancelled=c.game==Hide && (!seeker || now>=c.go && entered<2);
                if(entered>0 && !cancelled && now<c.end && live>0 && (c.game!=Hide || now<c.go || escaping>0))continue;
                c.closed=true;c.end=now;
                foreach(var pair in peers)
                {
                    var p=pair.Value;
                    var b=p.Harbor.card;
                    if(!Entered(b,c))continue;
                    if(c.game==Hide)b.swimScore=cancelled?0:(pair.Key==c.seeker?escaping==0:!b.back)?1:0;
                    bool result=!cancelled && (c.game==Basket || c.game==Hide && b.swimScore>0 ||
                        c.game==Medal && b.lap==2 || c.game==Relay && b.lap==Gates.Length);
                    ReturnToPier(p,false);
                    if(!result)continue;
                    if(c.winner==0 || c.Better(b.swimScore,c.winning))
                    {
                        c.winner=pair.Key;c.winning=b.swimScore;c.tied=1;
                    }
                    else if(b.swimScore==c.winning)c.tied++;
                    var h=p.Diver.Profile.Harbor;
                    if(c.game==Hide)continue;
                    if(c.game==Relay)
                    {
                        if(!h.RecordSprint(c.Course,p.length?.splits))continue;
                    }
                    else
                    {
                        if(!c.Better(b.swimScore,c.game==Basket?h.spratBest:h.bellBest))continue;
                        if(c.game==Basket)h.spratBest=b.swimScore;
                        else h.bellBest=b.swimScore;
                    }
                    p.Diver.Profile.SaveHarbor();
                }
                foreach(var pair in peers)
                    if(Entered(pair.Value.Harbor.card,c))
                        Tell(pair.Key,cancelled?"Hide and seek needs a seeker and a hider.":
                            c.Title+"   ·   "+RaceResult(c)+"   ·   M for another round",null);
                nextHarbor=0;
            }
        }
        string RaceResult(SpratCourse c)
        {
            if(c.winner==0)return "No finish";
            string first=berths.TryGetValue(c.winner,out var b)?b.name:"Guest";
            if(c.game==Hide)return c.winner==c.seeker?"Seeker won":"Hiders won";
            return (c.tied>1?$"{c.tied} tied":first)+"   ·   "+c.Unit(c.winning);
        }
        bool HideOpponent(Diver other)
        {
            var b=OwnBerth;
            var c=AtMeet(b);
            if(!Training(b,c) || c.game!=Hide || TideClock<c.go)return false;
            foreach(var member in berths.Values)
                if(Training(member,c) && Source(member.id)==other)return true;
            return false;
        }
    }
}

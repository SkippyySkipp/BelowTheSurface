using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // Votes belong to this hull and voyage. A result can suggest one marker.
        // It never calls the helm, mooring or player relocation routines.
        sealed class Ballot
        {
            internal int serial,proposal,winner;
            internal float deadline,again;
            internal readonly int[] tally=new int[5];
            readonly Peer[] voters=new Peer[Capacity];
            readonly int[] slips=new int[Capacity];
            internal void Cast(Peer peer,int choice)
            {
                voters[peer.Seat]=peer;
                slips[peer.Seat]=choice;
            }
            internal int Read(Peer peer)=>voters[peer.Seat]==peer?slips[peer.Seat]:0;
            internal void Retire(int present)
            {
                for(int i=0;i<Capacity;i++)if((present&(1<<i))==0){voters[i]=null;slips[i]=0;}
            }
            internal int Result()
            {
                int best=proposal;
                for(int i=1;i<=4;i++)
                    if(tally[i]>tally[best])best=i;
                return tally[best]==0?0:best;
            }
        }
        // Cards use the ticket as the public poll identifier. Two boats
        // opening their first vote must not share either a tally or a command.
        int courseTicket;
        int NextCourseTicket()=>courseTicket=courseTicket==int.MaxValue?1:courseTicket+1;
        static readonly string[] Courses={"No preference","The Petrel","Gannet Cut","Harp Reef","Morrow Cut"};
        static readonly string[] Cautions={"","Hatch and overhead beams","Flooded passages","Aftershocks at the arch","Moving walls"};
        static bool RouteMark(TideVault v,int n,out Vector3 point)
        {
            point=default;
            if(v==null)return false;
            switch(n)
            {
                case 1:point=v.origin+TideVault.Entry;return true;
                case 2 when v.gannet is {revision:>0}:point=v.gannet.crossing+GannetCut.Mouth;return true;
                case 3 when v.reef is {revision:>0}:point=v.reef.origin;return true;
                case 4 when v.morrow is {revision:>0}:point=v.morrow.center+new Vector3(0,1.54f,-6.33f);return true;
                default:return false;
            }
        }
        bool CanPlan(Peer p)
        {
            var d=p.Diver;
            return p.Harbor.arrived && !Training(p.Harbor.card,AtMeet(p.Harbor.card)) &&
                d.Profile.Boat && !d.Health.IsDead && !d.Health.Critical && !d.Motor.RaftSeat &&
                !d.Motor.Carried && !d.Motor.Carrying && !d.Motor.Struggling && !d.Motor.InGuardianAttack &&
                !d.Motor.IsSwimming && !d.Motor.Hooked && !d.Motor.Pulling && !d.Motor.Climbing &&
                (d.Profile.AtHarbor || d.Motor.DeckFrame==d.Profile.Boat.transform);
        }
        void CourseOrder(int id,Peer peer,CoopInput input)
        {
            if(Race || peer.Seat is <0 or >=Capacity || !peers.TryGetValue(id,out var active) ||
                active!=peer || !CanPlan(peer))return;
            var crew=CrewFor(peer.Seat/Seats);
            var b=peer.Harbor.card;
            if(crew==null || peer.Diver.Profile.Boat!=crew.boat || b.id!=id)return;
            var poll=crew.poll;
            float now=Time.time;
            int n=input.specimen;
            if(input.revision!=poll.serial || n<0 || n>4 || n>0 && !RouteMark(Wreck,n,out _))return;
            if(input.slot==11)
            {
                if(n==0 || poll.deadline>0 || now<poll.again)return;
                poll.Retire(0);
                poll.serial=NextCourseTicket();poll.proposal=n;
                poll.deadline=now+30;poll.winner=0;
                foreach(var entry in peers)
                {
                    var p=entry.Value;
                    if(!p.Harbor.arrived || p.Diver.Profile.Boat!=crew.boat)continue;
                    p.Harbor.card.vote=0;
                    if(p!=peer)Tell(entry.Key,"M   ·   Vote on "+Courses[n]+". Your boat stays put.",null);
                }
            }
            else if(input.slot!=12 || poll.deadline<=now || b.pollSerial!=poll.serial)return;
            poll.Cast(peer,n);
            b.vote=n;
            nextHarbor=0;
        }
        void CountCourses(Crew crew,float now)
        {
            if(Race || crew==null || !crew.boat)return;
            var poll=crew.poll;
            if(poll.serial==0 && crew!=primary)poll.serial=NextCourseTicket();
            bool live=poll.deadline>0;
            System.Array.Clear(poll.tally,0,poll.tally.Length);
            int ready=0,total=0,present=0;
            foreach(var peer in peers.Values)
            {
                if(!peer.Harbor.arrived || peer.Seat is <0 or >=Capacity || peer.Diver.Profile.Boat!=crew.boat)continue;
                present|=1<<peer.Seat;
                total++;
                var b=peer.Harbor.card;
                b.readyToSail=CanPlan(peer) && (!peer.Diver.Profile.AtHarbor || AtPier(b,peer.Diver));
                if(b.readyToSail)ready++;
                // A card reports a selection. Only a vote cast by this
                // connection on this hull is counted, even after seat reuse.
                b.vote=live?poll.Read(peer):0;
                if(live && RouteMark(Wreck,b.vote,out _))poll.tally[b.vote]++;
            }
            bool finished=live && now>=poll.deadline;
            poll.Retire(live && !finished?present:0);
            if(finished)
            {
                poll.winner=poll.Result();
                poll.deadline=0;poll.again=now+15;
            }
            foreach(var entry in peers)
            {
                var peer=entry.Value;
                if(!peer.Harbor.arrived || peer.Diver.Profile.Boat!=crew.boat)continue;
                var b=peer.Harbor.card;
                b.pollSerial=poll.serial;
                b.course=poll.winner;
                b.closing=poll.deadline;
                b.reopen=poll.again;
                b.nominated=poll.proposal;
                b.waiting=total-ready;
                b.shipmates=total;
                b.routeFrom=crew.boat.PassagePoint??Vector3.zero;
                if(finished)Tell(entry.Key,poll.winner==0?"Crew abstained. No change to plans.":
                    "Crew chose "+Courses[poll.winner]+". Pin it in M. Set sail at the pier.",null);
            }
        }
        string VoyageNote(Berth b,int n)
        {
            if(!RouteMark(Wreck,n,out var site))return "No fix yet";
            var start=b.routeFrom==Vector3.zero && local.Profile.Boat?local.Profile.Boat.transform.position:b.routeFrom;
            float meters=Vector3.ProjectOnPlane(site-start,Vector3.up).magnitude;
            return $"{meters:0} m   /   {Mathf.Max(0,local.Profile.SeaLevel-site.y):0} m deep   ·   {Cautions[n]}";
        }
    }
}

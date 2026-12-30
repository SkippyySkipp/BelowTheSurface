using System.Collections.Generic;
using BelowTheSurface.Inventory;
using BelowTheSurface.Boats;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // Count exactly the anglers whose catches can extend this boat's run.
        static bool CanJoinCatch(Peer peer,BoatPrefab vessel) =>
            peer.Harbor.arrived && peer.Diver.Profile.Boat==vessel &&
            !peer.Diver.Profile.AtHarbor && !peer.Diver.Profile.Learning && !peer.Diver.Health.IsDead;

        // The caller is a successful host-side wild catch, never a transfer or an inventory event.
        sealed class CatchReceipts
        {
            readonly HashSet<string> specimens=new();
            readonly Queue<string> landed=new();
            internal bool First(string key)
            {
                if(string.IsNullOrEmpty(key) || !specimens.Add(key))return false;
                landed.Enqueue(key);
                if(landed.Count>256)specimens.Remove(landed.Dequeue());
                return true;
            }
        }
        sealed class CatchRun
        {
            readonly HashSet<string> species=new();
            readonly CatchReceipts receipts;
            internal CatchRun():this(new CatchReceipts()){}
            internal CatchRun(CatchReceipts shared){receipts=shared;}
            readonly System.WeakReference<Peer>[] hands=new System.WeakReference<Peer>[Capacity];
            internal bool Contributed(Peer p)=>p.Seat is >=0 and <Capacity && hands[p.Seat]!=null &&
                hands[p.Seat].TryGetTarget(out var contributor) && contributor==p;
            // The seat index and network ID can both be reused. Never give
            // credit for someone else's fish to the new occupant.
            internal void CheckCrew(Dictionary<int,Peer> crew,BoatPrefab boat)
            {
                foreach(var hand in hands)
                {
                    if(hand==null)continue;
                    if(hand.TryGetTarget(out var p) && crew.TryGetValue(p.Harbor.card.id,out var current) &&
                        current==p && CanJoinCatch(p,boat))continue;
                    ClearRun();
                    return;
                }
            }
            void ClearRun()
            {
                System.Array.Clear(hands,0,hands.Length);
                species.Clear();count=contributors=0;
            }
            int contributors;
            internal int count;
            internal float ends,awardAfter;
            internal bool Add(Peer angler,string kind,string key,bool solo,float clock,out bool prize)
            {
                prize=false;
                if(angler.Seat is <0 or >=Capacity || string.IsNullOrEmpty(kind) || !receipts.First(key))return false;
                if(clock>=ends || count>=6)ClearRun();
                if(!Contributed(angler))
                {
                    hands[angler.Seat]=new System.WeakReference<Peer>(angler);
                    contributors++;
                }
                species.Add(kind);
                count++;
                ends=clock+(solo?31:21);
                if(count>=3 && species.Count>=(solo?3:2) && (solo || contributors>1) && clock>=awardAfter)
                {
                    awardAfter=clock+84;
                    prize=true;
                }
                return true;
            }
        }
        // The same specimen cannot count on a second hull, but its crew's
        // streak, time window and award cooldown belong to that hull alone.
        sealed class FishingCrews
        {
            readonly CatchReceipts receipts=new();
            readonly System.Runtime.CompilerServices.ConditionalWeakTable<BoatPrefab,CatchRun> runs=new();
            internal CatchRun Aboard(BoatPrefab boat)
            {
                if(runs.TryGetValue(boat,out var run))return run;
                runs.Add(boat,run=new CatchRun(receipts));
                return run;
            }
        }
        readonly FishingCrews fishingCrews=new();
        void LandedForCrew(FishingProfile p,ItemDefinition item,FishCatch fish)
        {
            if(Race || !p || !item || !school || school.Replica || fish.origin!=0 || fish.exhibitId!=0 ||
                fish.parent || !p.Boat)return;
            int id=0,active=0;
            foreach(var pair in peers)
            {
                if(!CanJoinCatch(pair.Value,p.Boat))continue;
                if(pair.Value.Diver.Profile==p)id=pair.Key;
                active++;
            }
            if(id==0)return;
            var streak=fishingCrews.Aboard(p.Boat);
            streak.CheckCrew(peers,p.Boat);
            if(!streak.Add(peers[id],item.ItemId,fish.specimenId,active==1,Time.time,out var prize))return;
            foreach(var pair in peers)
            {
                if(!CanJoinCatch(pair.Value,p.Boat))continue;
                var b=pair.Value.Harbor.card;
                b.runCount=streak.count;
                b.runUntil=streak.ends;
                if(!prize || !streak.Contributed(pair.Value) || !pair.Value.Diver.Profile.CrewPoint())continue;
                Tell(pair.Key,"Mixed catch   ·   +1 XP for your crew run",null);
            }
            nextHarbor=0;
        }
        // A point of contact is only evidence of assistance. Credit requires a dangerous
        // start underwater and a later, stable arrival on deck or inside a dry habitat.
        sealed class RescueRecord
        {
            internal bool atRisk;
            internal float safeSince,repeatAfter,started,handoffUntil;
            internal BoatPrefab vessel;
            internal readonly Dictionary<Peer,float> assistance=new();
        }
        // A new connection has a new Peer. Keep only the two time limits,
        // never a departed helper's effort or a reference to their avatar.
        readonly Dictionary<string,(float thanks,float risk)> rescueLimits=new();
        bool RecentRescue(Peer peer,bool helper,float clock)
        {
            if(string.IsNullOrEmpty(peer.Identity) || !rescueLimits.TryGetValue(peer.Identity,out var limit))return false;
            if(clock>=limit.thanks && clock>=limit.risk)rescueLimits.Remove(peer.Identity);
            return clock<(helper?limit.thanks:limit.risk);
        }
        void RememberRescue(Peer peer)
        {
            string key=peer.Identity;
            if(string.IsNullOrEmpty(key))return;
            if(!rescueLimits.TryGetValue(key,out var limit) && rescueLimits.Count>=Capacity*8)
            {
                string oldest=null;float expires=float.MaxValue;
                foreach(var row in rescueLimits)
                {
                    float until=Mathf.Max(row.Value.thanks,row.Value.risk);
                    if(until<expires){oldest=row.Key;expires=until;}
                }
                if(oldest!=null)rescueLimits.Remove(oldest);
            }
            rescueLimits[key]=(Mathf.Max(limit.thanks,peer.nextThanks),Mathf.Max(limit.risk,peer.rescue.repeatAfter));
        }
        void CreditEffort(Peer helper,Peer target,float dt)
        {
            if(Race || target==null || helper==null || helper==target || !target.rescue.atRisk ||
                !peers.TryGetValue(helper.Harbor.card.id,out var activeHelper) || activeHelper!=helper ||
                !peers.TryGetValue(target.Harbor.card.id,out var patient) || patient!=target ||
                target.rescue.vessel!=target.Diver.Profile.Boat || helper.Diver.Health.IsDead ||
                helper.Diver.Profile.AtHarbor || target.Diver.Profile.Boat!=helper.Diver.Profile.Boat ||
                !helper.Harbor.arrived || !target.Harbor.arrived || !float.IsFinite(dt) || dt<=0)return;
            var log=target.rescue.assistance;
            log.TryGetValue(helper,out var time);
            log[helper]=Mathf.Min(2,time+Mathf.Min(dt,.15f));
        }
        void ResolveRescues(float clock)
        {
            foreach(var entry in peers)
            {
                var p=entry.Value;
                var d=p.Diver;
                var r=p.rescue;
                bool cancel=Race || !d.Profile.Boat || d.Health.IsDead || d.Profile.AtHarbor || !p.Harbor.arrived ||
                    r.atRisk && r.vessel!=d.Profile.Boat;
                if(!r.atRisk)
                {
                    if(cancel || !Diving(d) || d.Vitals.DepthMeters<3 || clock<r.repeatAfter ||
                        d.Vitals.GodMode || !d.Health.Critical && d.Vitals.OxygenNormalized>.17f ||
                        RecentRescue(p,false,clock))continue;
                    r.atRisk=true;r.started=clock;r.safeSince=r.handoffUntil=0;
                    r.vessel=d.Profile.Boat;
                }
                if(!cancel && clock-r.started<125 && (r.handoffUntil<=0 || clock<=r.handoffUntil))
                {
                    // A replacement connection cannot inherit a disconnected
                    // helper's contribution, even if the seat number matches.
                    if(r.assistance.Count>0)
                    {
                        List<Peer> departed=null;
                        foreach(var member in r.assistance.Keys)
                            if(!peers.ContainsValue(member) || !member.Harbor.arrived || member.Diver.Health.IsDead ||
                                member.Diver.Profile.AtHarbor || member.Diver.Profile.Boat!=r.vessel)
                                (departed??=new List<Peer>()).Add(member);
                        if(departed!=null)foreach(var member in departed)r.assistance.Remove(member);
                    }
                    bool returned=!d.Vitals.HeadUnderwater && !d.Motor.Pulling &&
                        (d.Motor.DeckFrame==d.Profile.Boat.transform || d.Profile.InCabin && DivingBell.Dry(d.Motor.View.position));
                    if(!returned)
                    {
                        r.safeSince=0;
                        if(d.Vitals.HeadUnderwater || d.Health.Critical || d.Motor.RaftSeat || d.Motor.Pulling ||
                            d.Motor.Carried || p.TransferStage!=0 || rescueBoat?.distress==entry.Key)
                        {r.handoffUntil=0;continue;}
                        // The head clears the water before the feet touch the
                        // deck. Allow a short transfer only after actual help.
                        if(r.assistance.Count>0)
                        {
                            if(r.handoffUntil<=0)r.handoffUntil=clock+12;
                            continue;
                        }
                    }
                    else
                    {
                        r.handoffUntil=0;
                        if(r.safeSince<=0)r.safeSince=clock;
                        if(clock-r.safeSince<1.8f)continue;
                        foreach(var pair in peers)
                        {
                            var helper=pair.Value;
                            if(helper==p || helper.Diver.Health.IsDead || !helper.Harbor.arrived ||
                                !r.assistance.TryGetValue(helper,out float time) || time<1.27f ||
                                helper.Diver.Profile.Boat!=d.Profile.Boat || clock<helper.nextThanks || RecentRescue(helper,true,clock))continue;
                            helper.nextThanks=clock+180;
                            RememberRescue(helper);
                            var h=helper.Diver.Profile.Harbor;
                            h.safeReturns=Mathf.Min(9999,h.safeReturns+1);
                            helper.Diver.Profile.SaveHarbor();
                            Tell(pair.Key,"Safe return   ·   Crew rescue logged. Thank you.",null);
                            nextHarbor=0;
                        }
                    }
                }
                r.assistance.Clear();r.atRisk=false;r.safeSince=r.handoffUntil=0;r.vessel=null;
                r.repeatAfter=clock+180;
                RememberRescue(p);
            }
        }
    }
}

using BelowTheSurface.Boats;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using NightSign=BelowTheSurface.Ocean.NightWatch.Sign;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        int watchNumber,rosterStamp;
        float watchAfter,watchProbe;
        NightSign previousWatch;
        NightWatch ActiveWatch=>!Race && berths.TryGetValue(1,out var b) && b.watch!=null &&
            b.watch.Live(TideClock)?b.watch:null;
        bool AtWatch=>ActiveWatch!=null;

        static int WatchRoster(BoatPrefab vessel,System.Collections.Generic.Dictionary<int,Peer> group,out int aboard)
        {
            aboard=0;
            int roster=0;
            foreach(var pair in group)
            {
                var d=pair.Value.Diver;
                if(!d.Profile || d.Profile.Boat!=vessel)continue;
                roster^=unchecked(pair.Key*1597+pair.Value.GetHashCode()*929);
                if(!d.Health.IsDead && !d.Profile.AtHarbor && d.Motor.DeckFrame==vessel.transform)aboard++;
            }
            return roster;
        }
        static bool ClearWatch(Vector3 pos,float radius)
        {
            float bottom=DeepWater.Surface(pos);
            if(!float.IsFinite(bottom) || bottom>=pos.y-radius || DivingBell.Intersects(pos,radius+1) ||
                OceanRenderer.Active.ReefAt(pos,radius,out _) || OceanRenderer.Pocket(pos)>0 ||
                (DeepWater.ClearStone(pos,radius)-pos).sqrMagnitude>.01f)return false;
            return !Physics.CheckSphere(pos,radius,BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore);
        }
        bool OpenRun(Vector3 pos,float range)
        {
            if(!ClearWatch(pos,range) || OnIsland(pos))return false;
            foreach(var b in berths.Values)
                if(b.planted && Vector3.ProjectOnPlane(pos-b.coast,Vector3.up).sqrMagnitude<75*75)return false;
            foreach(var craft in launches.Values)if((craft.point-pos).sqrMagnitude<30*30)return false;
            return true;
        }
        static bool SafeWatch(Diver d)
        {
            var m=d.Motor;
            return m && m.View && !m.Struggling && !m.Carried && !m.Carrying && !m.Pulling &&
                !m.InGuardianAttack && !m.Hooked && !d.Health.Critical && !d.Health.IsDead && d.alarm==0 &&
                !d.Profile.Learning && !d.Profile.PredatorNearby && !d.Profile.OverLimit && !d.Profile.Jammed &&
                !d.Profile.AtHarbor && !d.Profile.UsingVacuum && !m.MenuOpen && !d.Inventory.IsOpen &&
                d.Vitals.OxygenNormalized>.39f;
        }
        bool ClearTransit(NightWatch w,float now)
        {
            var p=w.Course(now);
            var z=(w.Course(now+.09f)-p).normalized;
            for(int i=-2;i<=2;i++)
                if(!ClearWatch(p+z*(4*i),i==0?3.12f:2.51f))return false;
            return true;
        }
        bool PlaceWatch(NightWatch w,BoatPrefab vessel,Diver lead,float now)
        {
            var v=vessel.transform;
            float side=impressions.Next(2)==0?1:-1;
            w.point=v.position;
            w.point.y=lead.Profile.SeaLevel;
            switch(w.sign)
            {
                case NightSign.Louse:
                    if(!CanClean(lead) || !InOpenWater(lead) || lead.Vitals.GodMode || lead.Vitals.UnlimitedOxygen ||
                        lead.Vitals.DepthMeters<6 || lead.Vitals.OxygenNormalized<.68f || !EmptyGrip(lead))return false;
                    foreach(var pair in peers)if(pair.Value.Diver==lead)w.observer=pair.Key;
                    w.finish=now+21;
                    return w.observer>0;
                case NightSign.Limpet:
                    if(vessel.Underway || vessel.AnchorDown<.98f || vessel.Bell.Out || !CanClean(lead) ||
                        !LimpetSeat(vessel,out w.point))return false;
                    w.finish=now+47;
                    return true;
                case NightSign.Roll:
                    if(w.aboard==0 || w.aboard!=w.crew)return false;
                    w.finish=now+9;
                    return true;
                case NightSign.Underpass:
                    var drive=vessel.GetComponent<BoatController>();
                    if(!drive || !vessel.Underway || vessel.AnchorDown>.01f || (w.speed=drive.TransitSpeed)<1.2f)return false;
                    // Check the swept length too on faster hulls. The last point of the
                    // dive used to sit outside the sampled interval.
                    int steps=CeilToInt(12*Max(1.5f,(w.speed+3.55f)/2.4f));
                    for(int i=0;i<=steps;i++)
                        if(!ClearTransit(w,now+12f*i/steps))return false;
                    w.finish=now+12;
                    return true;
                case NightSign.Beacon:
                case NightSign.Twin:
                    if(w.aboard==0 || !vessel.Underway || !vessel.AllAboard || vessel.AnchorDown>.01f)return false;
                    bool tower=w.sign==NightSign.Beacon;
                    float beam=vessel.HasWorkDeck?vessel.HalfBeam:1.1f;
                    float breadth=Max(1.2f,beam*v.lossyScale.x);
                    w.point+=new Vector3(side*((tower?7.3f:11.4f)+2*breadth),0,tower?66:57);
                    w.escape=new Vector3(side*16,0,7);
                    if(!OpenRun(w.point,tower?5.45f:8) || school.Obstructed(lead.Motor.View,w.point+Vector3.up*3-lead.Motor.View.position))return false;
                    if(!tower)
                    {
                        float half=Max(3,vessel.HasWorkDeck?Max(vessel.BowLength,vessel.SternLength)*v.lossyScale.z:4);
                        for(int i=0;i<=4;i++)
                            for(float z=-half;z<=half;z+=3)
                                if(!OpenRun(w.point+w.escape*(i*.25f)+Vector3.forward*z,Max(4,breadth+2)))return false;
                    }
                    w.finish=now+38;
                    return true;
                case NightSign.Pearl:
                    if(!CanClean(lead) || lead.Vitals.DepthMeters<5 || !InOpenWater(lead))return false;
                    var eye=lead.Motor.View;
                    for(int i=0;i<7;i++)
                    {
                        var forward=Quaternion.Euler(0,eye.eulerAngles.y+side*(i%2==0?1:-1)*(18+i*8),0)*Vector3.forward;
                        var p=eye.position+forward*7.35f;
                        float bed=DeepWater.Surface(p);
                        if(!float.IsFinite(bed) || bed>p.y || bed<p.y-6 || !lead.Profile.CanReach(p))continue;
                        p.y=bed+.31f;
                        if(!lead.Profile.CanReach(p) || !ClearWatch(p,.22f) || !ClearWatch(p+Vector3.up*.62f,.8f) ||
                            school.Obstructed(eye,p-eye.position) || OnIsland(p))continue;
                        w.point=p;
                        w.escape=forward*6.8f+Vector3.up*3.1f;
                        bool exit=true;
                        for(int k=1;k<=6;k++)if(!ClearWatch(p+Vector3.up*.35f+w.escape*(k/6f),.84f)){exit=false;break;}
                        if(!exit)continue;
                        w.finish=now+52;
                        return true;
                    }
                    return false;
            }
            return false;
        }
        void CloseWatch(Berth b,float now)
        {
            if(b==null || b.watch==null || b.watch.sign==NightSign.Quiet)return;
            b.watch=null;
            watchAfter=now+Between(112,207);
            nextHarbor=0;
        }
        void RunWatch()
        {
            if(!berths.TryGetValue(1,out var b))return;
            float now=Time.time;
            if(b.watch is {sign:NightSign.Mason} job){TendMidden(b,job,now);return;}
            if(watchAfter<=0)watchAfter=now+Between(55,105);
            if(b.watch is not {sign:not NightSign.Quiet} && now<watchAfter)return;
            if(!peers.TryGetValue(1,out var host) || Race || !OceanRenderer.Active || !OceanRenderer.Active.HasFloor ||
                dive.phase!=Hunt.Away || tide.serial!=0 || !string.IsNullOrEmpty(migration.id) ||
                OceanRenderer.Gale || OceanRenderer.BloodMoon || !host.Harbor.arrived ||
                !server && (InCut || Interrupted || moonListening || rimAt>=0 || apparition!=null || landmark!=null))
            {CloseWatch(b,now);return;}
            var vessel=host.Diver.Profile.Boat;
            if(!vessel || vessel.Bell.Out || host.Diver.Profile.AtHarbor)
            {CloseWatch(b,now);return;}
            int roster=WatchRoster(vessel,peers,out int aboard);
            Diver scout=null;
            foreach(var pair in peers)
            {
                var d=pair.Value.Diver;
                if(d.Profile.Boat!=vessel)continue;
                if(Linked(pair.Value.Harbor.card) || !SafeWatch(d) || Wreck?.morrow is {revision:>0} cut && cut.Within(d.Body.position,5))
                {CloseWatch(b,now);watchAfter=Max(watchAfter,now+6);return;}
                if(CanClean(d))scout=d;
            }
            var w=b.watch;
            if(w==null || w.sign==NightSign.Quiet)
            {
                watchAfter=now+Between(13,26);
                var kind=scout!=null?(NightSign)impressions.Next(5,8):(NightSign)impressions.Next(1,5);
                if(kind==previousWatch && scout!=null)kind=kind==NightSign.Pearl?NightSign.Limpet:NightSign.Pearl;
                if(kind==previousWatch && scout==null)kind=kind==NightSign.Roll?NightSign.Twin:NightSign.Underpass;
                if(kind==NightSign.Roll && impressions.Next(3)!=0)return;
                var next=new NightWatch{sign=kind,version=watchNumber+1,tier=vessel.HullTier,aboard=aboard,crew=peers.Count,start=now};
                if(!PlaceWatch(next,vessel,scout??host.Diver,now))return;
                rosterStamp=roster;
                b.watch=next;
                watchNumber=next.version;previousWatch=kind;
                if(kind==NightSign.Louse)Tell(next.observer,"Salt louse on your left sleeve   ·   Air leak in 6 s. Hold interact or ask a buddy.",null);
                if(kind==NightSign.Limpet)foreach(var pair in peers)Tell(pair.Key,"Scraping below the starboard rail   ·   Inspect it underwater.",null);
                nextHarbor=0;
                return;
            }
            if(!w.Live(now) || w.tier!=vessel.HullTier || w.crew!=peers.Count || roster!=rosterStamp ||
                w.sign==NightSign.Roll && aboard!=w.aboard)
            {CloseWatch(b,now);return;}
            if(w.sign is NightSign.Louse or NightSign.Limpet)
            {
                TendHitch(b,w,vessel,now);
                return;
            }
            if(now<watchProbe)return;
            watchProbe=now+.17f;
            if(w.sign==NightSign.Underpass && !ClearTransit(w,now) || w.sign==NightSign.Pearl && !ClearWatch(w.Course(now),.19f))
            {CloseWatch(b,now);return;}
            var pos=w.Course(now);
            bool passing=w.sign is NightSign.Twin or NightSign.Beacon;
            if(passing && w.reveal==0 && vessel.transform.position.z>=w.point.z-17)
            {
                w.reveal=now;
                w.finish=now+4.4f;
                nextHarbor=0;
            }
            if(w.reveal>0 && !passing)return;
            foreach(var pair in peers)
            {
                var d=pair.Value.Diver;
                if(d.Profile.Boat!=vessel)continue;
                var eye=d.Motor.View;
                var target=w.sign==NightSign.Roll?DialPosition(vessel):pos+Vector3.up*(w.sign==NightSign.Beacon?6:0);
                if(w.sign==NightSign.Pearl)
                {
                    if((pos-eye.position).sqrMagnitude<1.82f*1.82f && CanClean(d) && !school.Obstructed(eye,pos-eye.position))
                    {RevealPearl(w,pair.Key,d,false);break;}
                    continue;
                }
                if(w.sign==NightSign.Roll && w.Dial(now,aboard)==aboard || passing && w.reveal<=0)continue;
                if(Aimed(eye,target,w.sign==NightSign.Roll?4:38,w.sign==NightSign.Roll?.93f:.74f) &&
                    !school.Obstructed(eye,target-eye.position))NoteWatch(pair.Key,d,w.sign);
            }
        }
        void NoteWatch(int id,Diver d,NightSign kind)
        {
            var book=d.Profile.Harbor;
            int mask=1<<((int)kind-1);
            if((book.watches&mask)!=0)return;
            book.watches|=mask;
            d.Profile.SaveHarbor();
            nextHarbor=0;
            Tell(id,NightWatch.Entry(kind)+"   ·   K / Uncharted Waters");
        }
        bool CanReadPearl(Diver d,NightWatch w,float reach)
        {
            if(w==null || !w.Live(TideClock) || w.sign!=NightSign.Pearl || w.reveal>0 ||
                !CanClean(d) || !SafeWatch(d))return false;
            var eye=d.Motor.View;
            var p=w.Course(TideClock);
            return d.Profile.CanReach(p) && Aimed(eye,p,reach,.96f) && !school.Obstructed(eye,p-eye.position);
        }
        void RevealPearl(NightWatch w,int id,Diver d,bool recognised)
        {
            if(w.reveal>0)return;
            w.reveal=Time.time;
            w.finish=w.reveal+4.16f;
            w.observer=id;
            if(recognised)NoteWatch(id,d,NightSign.Pearl);
            else Tell(id,"The float is opening   ·   Give it room to swim.");
            nextHarbor=0;
        }
        void ReadPearl(int id,Peer peer,CoopInput message)
        {
            var w=ActiveWatch;
            if(w==null || message.revision!=w.version || !peer.Harbor.arrived ||
                Time.unscaledTime<peer.NextDiveAction || !CanReadPearl(peer.Diver,w,5.85f))return;
            peer.NextDiveAction=Time.unscaledTime+.42f;
            RevealPearl(w,id,peer.Diver,true);
        }
        string PearlHint(bool pressed)
        {
            var w=ActiveWatch;
            if(!CanReadPearl(local,w,5.85f))return null;
            if(pressed)
            {
                var action=new CoopInput{type="readPearl",revision=w.version};
                if(school.Replica)Send(action);
                else if(peers.TryGetValue(1,out var host))ReadPearl(1,host,action);
            }
            return $"[{local.Interaction.InteractKey}]   Check the moving seam";
        }
    }
}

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
        // A reservation against the first rack ticket. The object never becomes
        // another inventory entry. A disconnect or save reload releases the lock.
        static bool EligibleForMason(RecoveredPart part,int ticket)=>part!=null && ticket>0 &&
            part.ticket==ticket && (uint)part.part<PetrelSurvey.Parts.Length && part.grade is >=55 and <100;
        static bool ReservedForMason(NightWatch watch,int id)=>watch is {sign:NightSign.Mason} && watch.observer==id;

        bool MiddenSite(Vector3 point,int salt,out Vector3 nest)
        {
            nest=default;
            for(int n=0;n<21;n++)
            {
                Vector3 exit=point+Quaternion.Euler(0,(salt%360)+n*137.51f,0)*Vector3.forward*(6.4f+1.13f*(n%4));
                exit.y=Seafloor.Height(exit);
                if(!float.IsFinite(exit.y) || Abs(exit.y-point.y)>1.25f || OnIsland(exit))continue;
                bool valid=true;
                for(int k=0;k<9;k++)
                {
                    var q=exit+Quaternion.Euler(0,k*40,0)*Vector3.forward*.8f;
                    if(Abs(DeepWater.Surface(q)-exit.y)>.18f)valid=false;
                }
                for(int k=0;k<=20 && valid;k++)
                {
                    var spot=Vector3.Lerp(point,exit,k/20f);
                    if(Abs(DeepWater.Surface(spot)-spot.y)>.23f ||
                        !ClearWatch(spot+Vector3.up*.7f,.455f) || OceanRenderer.Pocket(spot)>0)valid=false;
                }
                if(!valid || Physics.CheckSphere(exit+Vector3.up*.9f,.84f,BoatTestPlayer.EnvironmentMask,
                    QueryTriggerInteraction.Ignore))continue;
                nest=exit;
                return true;
            }
            return false;
        }
        string LeavePart(int id,Diver d,int ticket)
        {
            if(!berths.TryGetValue(1,out var ledger) || Race || AtWatch || !d.Profile.Boat ||
                !CanClean(d) || OceanRenderer.Gale || OceanRenderer.BloodMoon || tide.serial!=0 ||
                !string.IsNullOrEmpty(migration.id) || dive.phase!=Hunt.Away || d.Vitals.OxygenNormalized<.43f)
                return "Wait for quiet water before setting down a part.";
            var h=d.Profile.Harbor;
            if(h.haul.Count<1 || h.Bound(ticket) || !h.returnComputer || !EligibleForMason(h.haul[0],ticket))
                return "Only an ordinary surveyed part can go on the sand.";
            if(!SandyBottom(d,out var sand,false) || !MiddenSite(sand,ticket,out var nest) || !d.Profile.CanReach(nest))
                return "Aim at a patch of level sand with open space around it.";
            ledger.watch=new NightWatch{sign=NightSign.Mason,version=++watchNumber,observer=id,part=h.haul[0].part,
                point=sand,escape=nest,start=Time.time,finish=Time.time+96,ticket=ticket,tier=d.Profile.Boat.HullTier};
            nextHarbor=0;
            return "Rack slot reserved. Move 4 m away for 30 seconds. The line returns your part after 96 s.";
        }
        static Vector3 Crawl(NightWatch w,float now)
        {
            if(w.reveal<=0)return w.escape;
            float n=(now-w.reveal)/9;
            float f=n<1?1-SmoothStep(0,1,n):SmoothStep(0,1,n-1.16f);
            return Vector3.Lerp(w.point,w.escape,f);
        }
        static Vector3 MasonPart(NightWatch w,float now)
        {
            float t=now-w.reveal;
            var target=Vector3.up*.14f;
            if(w.nested)return w.escape+target-Vector3.forward*.264f;
            if(w.reveal<=0 || t<9)return w.point+target;
            float lift=SmoothStep(0,1,(t-9)/1.4f)*SmoothStep(0,1,(20-t)/.83f);
            var forward=(w.escape-w.point).normalized;
            return Crawl(w,now)+target+(forward*.38f+Vector3.up*.119f)*lift;
        }
        void TendMidden(Berth b,NightWatch w,float now)
        {
            if(!peers.TryGetValue(w.observer,out var owner)){CloseWatch(b,now);return;}
            var d=owner.Diver;
            var h=d.Profile.Harbor;
            if(!w.Live(now) || Race || !d.Profile.Boat || d.Health.IsDead || d.Profile.AtHarbor || !Diving(d) ||
                h.haul.Count==0 || !EligibleForMason(h.haul[0],w.ticket) || h.haul[0].part!=w.part ||
                (d.Body.position-w.point).sqrMagnitude>36*36 || d.Vitals.OxygenNormalized<.31f || d.Profile.OverLimit ||
                !OceanRenderer.Active || !OceanRenderer.Active.HasFloor || OceanRenderer.BloodMoon || OceanRenderer.Gale ||
                d.Motor.InGuardianAttack || d.Motor.Struggling || dive.phase!=Hunt.Away || tide.serial!=0)
            {
                CloseWatch(b,now);
                if(!d.Health.IsDead)Tell(w.observer,"Retrieval line   ·   Your part is back on the rack.",null);
                return;
            }
            if(now<watchProbe)return;
            watchProbe=now+.22f;
            if(!ClearWatch(Crawl(w,now)+Vector3.up*.7f,.39f))
            {CloseWatch(b,now);return;}
            if(w.reveal>0)
            {
                if(now-w.reveal>=20 && !w.nested){w.nested=true;nextHarbor=0;}
                return;
            }
            foreach(var pair in peers)
                if((pair.Value.Diver.Body.position-w.point).sqrMagnitude<16)
                {
                    if(w.brushAt!=0){w.brushAt=0;nextHarbor=0;}
                    return;
                }
            if(w.brushAt==0){w.brushAt=now;nextHarbor=0;}
            if(now-w.brushAt<30 || w.finish-now<24)return;
            w.reveal=now;
            nextHarbor=0;
            Tell(w.observer,"Something is following the line. Watch for a shell mound.",null);
        }
        bool CanRecoverPart(NightWatch w,Diver d)
        {
            if(!CanClean(d) || !w.nested && w.reveal>0 && TideClock-w.reveal>=9)return false;
            var at=MasonPart(w,TideClock);
            var eye=d.Motor.View;
            return d.Profile.CanReach(at) && Aimed(eye,at,2.53f,.91f) && !school.Obstructed(eye,at-eye.position);
        }
        void RetrieveMason(NightWatch w,int id,Peer peer)
        {
            if(!ReservedForMason(w,id) || !berths.TryGetValue(1,out var b) || !CanRecoverPart(w,peer.Diver) ||
                Time.unscaledTime<peer.NextDiveAction)return;
            var h=peer.Diver.Profile.Harbor;
            if(h.haul.Count==0 || !EligibleForMason(h.haul[0],w.ticket))return;
            peer.NextDiveAction=Time.unscaledTime+.39f;
            if(w.nested)NoteWatch(id,peer.Diver,NightSign.Mason);
            CloseWatch(b,Time.time);
            Tell(id,h.haul[0].Name+"   ·   Retrieved",null);
        }
        string MasonHint(NightWatch w,bool pressed)
        {
            if(!ReservedForMason(w,MyBerth) || !CanRecoverPart(w,local))return null;
            if(pressed)
            {
                SendHitch(w.version,3);
                local.Interaction.PlayDiveAction(true);
            }
            return $"[{local.Interaction.InteractKey}]   Retrieve {PetrelSurvey.Names[w.part]}";
        }
        string MasonLine(NightWatch w)
        {
            if(!ReservedForMason(w,MyBerth))return null;
            string phase=w.reveal>0?"Follow the line":w.brushAt<=0?"Move 4 m away":$"Waiting   {CeilToInt(Max(0,30+w.brushAt-TideClock))} s";
            return phase+"   ·   "+Bearing(local.Motor.View,MasonPart(w,TideClock))+"   ·   Returns in "+CeilToInt(w.finish-TideClock)+" s";
        }
    }
}

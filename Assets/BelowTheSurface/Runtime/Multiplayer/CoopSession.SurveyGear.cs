using System.Collections.Generic;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // A reserve belongs to the live berth. Closing the voyage retires the
        // canister alongside the tank from which it was filled.
        const float CacheFill=40,LeaveAir=30,CacheSip=20;
        readonly Dictionary<int,Transform> canisters=new();
        readonly List<int> retiredCans=new();
        Transform reserveGhost;
        float previewAt;
        bool previewReady;
        Vector3 previewSpot;

        static bool ReserveDiver(Diver d)=>Diving(d) && !d.Profile.OverLimit && !d.Profile.AtHarbor &&
            !d.Motor.Carried && !d.Motor.Carrying && !d.Motor.Struggling && !d.Motor.InGuardianAttack &&
            !d.Motor.Hooked && !Boats.DivingBell.Sheltered(d.Motor.View.position);

        bool CacheFloor(Diver d,out Vector3 spot)=>SandyBottom(d,out spot,true);
        // The bottle has a 20 cm foot and two guard rails up to 54 cm.
        // A capsule alone tapers away at the foot and misses low hull lips.
        internal static bool CacheRoom(Vector3 basePoint)=>float.IsFinite(basePoint.sqrMagnitude) &&
            !Physics.CheckBox(basePoint+Vector3.up*.287f,new Vector3(.202f,.282f,.202f),
                Quaternion.identity,BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore);
        internal static bool CacheEnvelope(Vector3 p)=>float.IsFinite(p.sqrMagnitude) &&
            OceanRenderer.Pocket(p)<=0 && OceanRenderer.Pocket(p+Vector3.up*.397f)<=0 &&
            OceanRenderer.Pocket(p+Vector3.up*.57f)<=0 && !Boats.DivingBell.Intersects(p+Vector3.up*.287f,.407f);
        internal static bool CacheSlope(float height,float sample)=>float.IsFinite(height+sample) && Mathf.Abs(height-sample)<=.066f;
        static bool CacheHands(Diver d)=>OceanRenderer.Pocket(d.Motor.View.position)<=0 &&
            !d.Motor.RaftSeat && !d.Motor.ChamberLine && !d.Motor.LifeVest &&
            !d.Motor.Pulling && !d.Motor.HaulingRam && !d.Motor.Seating && !d.Vitals.UnlimitedOxygen && !d.Vitals.GodMode;
        bool SandyBottom(Diver d,out Vector3 spot,bool reserve)
        {
            spot=default;
            if(!ReserveDiver(d) || reserve && (!CacheHands(d) || !float.IsFinite(d.Vitals.Oxygen) || d.Vitals.Oxygen<CacheFill+LeaveAir))return false;
            var eye=d.Motor.View;
            var ray=eye.forward;
            if(ray.y>-.38f)return false;
            for(float s=.64f;s<3.61f;s+=.13f)
            {
                var p=eye.position+ray*s;
                float height=Seafloor.Height(p);
                if(!float.IsFinite(height) || p.y-height>.075f)continue;
                if(p.y-height<-.26f || s<.84f || p.y>d.Profile.SeaLevel-2.4f || !d.Profile.CanReach(p))return false;
                p.y=height;
                if(reserve && (height>d.Profile.SeaLevel-2.4f || !d.Profile.CanReach(p)))return false;
                var sea=OceanRenderer.Active;
                if(sea.ReefAt(p,.32f,out _) || DeepWater.ClearStone(p+Vector3.up*.32f,.32f)!=p+Vector3.up*.32f ||
                    Boats.DivingBell.Sheltered(p) || OceanRenderer.Pocket(p)>0 || OnIsland(p) ||
                    school.Obstructed(eye,p+Vector3.up*.18f-eye.position))return false;
                if(Physics.CheckCapsule(p+Vector3.up*.26f,p+Vector3.up*.45f,.219f,BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore))return false;
                if(reserve && (!CacheRoom(p) || !CacheEnvelope(p)))return false;
                for(int i=0;i<(reserve?8:4);i++)
                {
                    float adjacent=Seafloor.Height(p+Quaternion.Euler(0,i*(reserve?45:90),0)*Vector3.forward*.22f);
                    if(!CacheSlope(height,adjacent))return false;
                }
                foreach(var berth in berths.Values)
                    if(berth.reserve>0 && (berth.container-p).sqrMagnitude<1.55f)return false;
                spot=p;
                return true;
            }
            return false;
        }

        internal static float CachePortion(float stock,float oxygen,float capacity)
        {
            if(!float.IsFinite(stock+oxygen+capacity) || stock<=0 || stock>CacheFill || oxygen<0 || oxygen>=capacity)return 0;
            return Mathf.Min(CacheSip,Mathf.Min(stock,capacity-oxygen));
        }

        bool CanShareReserve(Diver d,Berth source)
        {
            if(source.reserve<=0 || source.reserve>CacheFill || !float.IsFinite(source.reserve) ||
                !CacheEnvelope(source.container) || !d.Profile.CanReach(source.container+Vector3.up*.397f))return false;
            // Client replicas can be outside avatar streaming range. The host
            // always checks the live owner and vessel again before any draw.
            if(school.Replica)return true;
            return d.Profile.Boat && peers.TryGetValue(source.id,out var keeper) && keeper.Harbor.arrived &&
                keeper.Harbor.card==source && keeper.Diver.Profile.Boat==d.Profile.Boat;
        }

        Berth CanisterTarget(Diver d)
        {
            if(Race || !ReserveDiver(d) || !CacheHands(d))return null;
            var eye=d.Motor.View;
            float nearest=float.PositiveInfinity;
            Berth selected=null;
            foreach(var b in berths.Values)
            {
                if(!CanShareReserve(d,b))continue;
                var tap=b.container+Vector3.up*.397f;
                var delta=tap-eye.position;
                if(delta.sqrMagnitude>=nearest || !Aimed(eye,tap,2.4f,.977f) || school.Obstructed(eye,delta))continue;
                selected=b;nearest=delta.sqrMagnitude;
            }
            return selected;
        }

        void UseReserve(int id,Peer peer,CoopInput input)
        {
            var d=peer.Diver;
            var vit=d.Vitals;
            var b=peer.Harbor.card;
            if(Race || !peer.Harbor.arrived || b.id!=id || !peers.TryGetValue(id,out var actor) || actor!=peer ||
                !berths.TryGetValue(id,out var live) || live!=b || b.book==null || b.book!=d.Profile.Harbor ||
                !d.Profile.Boat || !ReserveDiver(d) || !CacheHands(d) || Time.unscaledTime<peer.NextDiveAction)return;
            if(input.slot==0)
            {
                if(!b.staging || b.reserve>0 || !b.book.returnComputer || b.canRevision!=input.revision ||
                    !CacheFloor(d,out var p) || !vit.Decant(CacheFill,LeaveAir))return;
                b.container=p;
                b.reserve=CacheFill;
                b.staging=false;
                b.canRevision++;
                Tell(id,"Crew cache placed   ·   40 air transferred from your tank",null);
            }
            else
            {
                var source=CanisterTarget(d);
                if(source==null || source.id!=input.slot || source.canRevision!=input.revision)return;
                float draw=CachePortion(source.reserve,vit.Oxygen,vit.MaximumOxygen);
                if(draw<=0 || !vit.RestoreOxygen(draw))return;
                source.reserve=Mathf.Max(0,source.reserve-draw);
                source.canRevision++;
                Tell(id,$"+{draw:0.#} air    /    {source.reserve:0.#} left in cache",null);
            }
            nextHarbor=0;
            peer.NextDiveAction=Time.unscaledTime+.37f;
            if(d==local)d.Interaction.PlayDiveAction(false);
        }

        string ReservePrompt(bool pressed)
        {
            if(Race || OwnBerth==null || !ReserveDiver(local) || !CacheHands(local))return null;
            var cache=CanisterTarget(local);
            var key=local.Interaction.InteractKey;
            string prompt;
            if(cache!=null)
            {
                if(local.Vitals.Oxygen>=local.Vitals.MaximumOxygen-.001f)return $"Tank full   /   Cache {cache.reserve:0.#}";
                float draw=CachePortion(cache.reserve,local.Vitals.Oxygen,local.Vitals.MaximumOxygen);
                prompt=$"[{key}] Draw {draw:0.#} air   ·   Cache {cache.reserve:0.#}";
            }
            else
            {
                if(!OwnBerth.staging)return null;
                if(local.Vitals.Oxygen<CacheFill+LeaveAir)return "Cache   ·   Need 70 air to leave 40";
                if(!previewReady)return "Cache   ·   Aim down at a clear, level patch of sand";
                prompt=$"[{key}] Leave 40 air for the crew   ·   K to cancel";
            }
            if(pressed)
            {
                var input=new CoopInput{type="reserveAir",slot=cache?.id??0,revision=(cache??OwnBerth).canRevision};
                if(school.Replica)Send(input);
                else if(peers.TryGetValue(1,out var host))UseReserve(1,host,input);
            }
            return prompt;
        }

        string CacheReading()
        {
            if(Race || !ReserveDiver(local) || !CacheHands(local))return null;
            var eye=local.Motor.View;
            bool urgent=local.Vitals.OxygenNormalized<=.35f;
            float nearest=urgent?4*4:16*16;
            Berth found=null;
            foreach(var b in berths.Values)
            {
                if(!CanShareReserve(local,b))continue;
                var delta=b.container+Vector3.up*.397f-eye.position;
                if(delta.sqrMagnitude>=nearest || urgent && school.Obstructed(eye,delta))continue;
                nearest=delta.sqrMagnitude;found=b;
            }
            if(found==null)return null;
            string direction=Bearing(eye,found.container+Vector3.up*.397f);
            return urgent?"Cache "+direction:$"Cache {found.reserve:0.#}   ·   {direction}";
        }

        void ShowReserves()
        {
            if(server || Race || local==null || !school)return;
            bool preview=OwnBerth?.staging==true && !local.Motor.MenuOpen && Diving(local);
            if(!preview)previewReady=false;
            else if(Time.time>=previewAt)
            {
                previewAt=Time.time+.06f;
                previewReady=CacheFloor(local,out previewSpot);
            }
            if(previewReady)
            {
                if(!reserveGhost)reserveGhost=SoundingPart("Reserve",transform,Vector3.zero);
                reserveGhost.position=previewSpot;
                reserveGhost.localScale=Vector3.one*(.965f+.035f*Mathf.Sin(Time.time*3));
            }
            if(reserveGhost && reserveGhost.gameObject.activeSelf!=previewReady)reserveGhost.gameObject.SetActive(previewReady);
            retiredCans.Clear();
            foreach(var pair in canisters)
                if(!berths.TryGetValue(pair.Key,out var b) || b.reserve<=0)retiredCans.Add(pair.Key);
            foreach(int id in retiredCans)
            {
                var old=canisters[id];
                if(old)Destroy(old.gameObject);
                canisters.Remove(id);
            }
            foreach(var b in berths.Values)
            {
                if(b.reserve<=0)continue;
                bool close=(local.Body.position-b.container).sqrMagnitude<900;
                if(!canisters.TryGetValue(b.id,out var art))
                {
                    if(!close)continue;
                    canisters[b.id]=art=SoundingPart("Reserve",transform,Vector3.zero);
                    art.position=b.container;
                    DiveAudio.Play("PressureVent",.19f,b.container);
                }
                if(close!=art.gameObject.activeSelf)art.gameObject.SetActive(close);
                if(close)art.position=b.container;
            }
        }

        void RetireReserves()
        {
            foreach(var art in canisters.Values)if(art)Destroy(art.gameObject);
            canisters.Clear();
            if(reserveGhost)Destroy(reserveGhost.gameObject);
        }
    }
}

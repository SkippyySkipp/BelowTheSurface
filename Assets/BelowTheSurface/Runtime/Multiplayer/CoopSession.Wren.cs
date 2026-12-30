using System;
using BelowTheSurface.Boats;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // Cooperative voyages have a single home vessel. Competitive fleets cannot deploy a Wren.
        // Seat requests use the ordinary reliable control channel. Nothing is written to a boat save.
        [Serializable] sealed class Wren
        {
            public int serial,pilot,rider,distress;
            public Vector3 point;
            public float yaw,speed,rudder,released;
            [NonSerialized] internal float lastInput,nextSend,turn,power;
            // Seat numbers are public for rendering. On the host a seat
            // belongs to the same live connection for the entire rescue.
            [NonSerialized] internal Peer helm,swimmer;
            internal bool Assigned(int id,Peer peer)=>peer!=null && id>0 &&
                (pilot==id?helm==peer:(rider==id || distress==id) && swimmer==peer);
            internal bool Current(int previous,bool stowed)=>serial>0 && serial>=previous &&
                !(stowed && pilot>0 && serial==previous) && float.IsFinite(point.sqrMagnitude+speed+yaw+rudder+released);
            internal bool Occupied(int id)=>id>0 && (id==pilot || id==rider);
            internal bool Active=>serial>0;
            internal Vector3 Heading=>Quaternion.Euler(0,yaw,0)*Vector3.forward;
        }
        Wren rescueBoat;
        Transform wrenRoot,wrenMotor,wrenMount;
        float nextLaunchAt,nextTiller,skiffAt;
        int launchNumber,visibleSkiff;
        bool InWren=>rescueBoat?.Occupied(MyBerth)==true;
        static Vector3 WrenDock(BoatPrefab hull)
        {
            float width=(hull.HasWorkDeck?hull.HalfBeam:1.23f)*hull.transform.lossyScale.x;
            var heading=Quaternion.Euler(0,hull.transform.eulerAngles.y,0);
            var p=hull.transform.position+heading*new Vector3(width+1.79f,0,0);
            p.y=WaterHeightSampler.Sample(p).height;
            return p;
        }
        static float SeaRange(Vector3 a,Vector3 b)=>Vector3.ProjectOnPlane(a-b,Vector3.up).magnitude;
        static bool NeedsWren(Diver d)=>d.Motor.IsSwimming && !d.Health.IsDead && !d.Profile.AtHarbor &&
            !d.Motor.InGuardianAttack && !d.Motor.Climbing && !d.Profile.InCabin &&
            (d.Health.Critical || d.Vitals.OxygenNormalized<.25f || d.Motor.EmergencyPull);
        static bool WrenClear(Vector3 p)
        {
            var sea=OceanRenderer.Active;
            return sea && float.IsFinite(p.sqrMagnitude) && !WinterLead.Overhead(p) &&
                Seafloor.Height(p)<p.y-1.35f && !sea.ReefAt(p,1.3f,out _) &&
                !Physics.CheckSphere(p,.91f,BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore);
        }
        static bool CanTakeSeat(Diver d)=>!d.Health.IsDead && !d.Profile.InCabin && !d.Profile.AtHarbor &&
            !d.Motor.Carried && !d.Motor.Carrying && !d.Motor.InGuardianAttack && !d.Motor.Climbing &&
            !d.Motor.HaulingRam && !d.Motor.Struggling && !d.Motor.Hooked && !d.Motor.Pulling &&
            !d.Motor.Pressurized && !d.Motor.Seating && !d.Motor.ChamberLine && !d.Motor.ChamberEmergency;
        // Coordinates are only accepted from the authoritative simulation, never from the helm.
        void WrenOrder(int id,Peer p,CoopInput input)
        {
            if(Race || !peers.TryGetValue(id,out var sender) || sender!=p || !p.Harbor.arrived ||
                p.Harbor.card.id!=id || primary==null || !primary.boat ||
                p.Diver.Profile.Boat!=primary.boat || school.Replica)return;
            var homeBoat=primary.boat;
            var d=p.Diver;
            var boatNow=rescueBoat;
            if(input.slot==1)
            {
                if(capsule!=null || boatNow!=null || Time.time<nextLaunchAt ||
                    primary.mooredAt!=0 || !homeBoat.AtRest || homeBoat.Underway ||
                    d.Motor.DeckFrame!=homeBoat.transform || !CanTakeSeat(d) || d.Health.Critical ||
                    Linked(p.Harbor.card) || !peers.TryGetValue(input.specimen,out var distress) ||
                    !distress.Harbor.arrived || distress.Diver.Profile.Boat!=homeBoat || !NeedsWren(distress.Diver))
                {Tell(id,"Wren   ·   Stop the boat and stand aboard. A swimmer must need help.",null);return;}
                var slip=WrenDock(homeBoat);
                float meters=SeaRange(slip,distress.Diver.Body.position);
                if(meters>105 || meters<2 || !WrenClear(slip) || !WrenClear(slip+homeBoat.transform.forward*1.26f))
                {Tell(id,"Wren   ·   Need open water and a diver 2–105 m from the cradle.",null);return;}
                rescueBoat=boatNow=new Wren{serial=++launchNumber,pilot=id,distress=input.specimen,helm=p,swimmer=distress,
                    point=slip,yaw=homeBoat.transform.eulerAngles.y,released=Time.time,lastInput=Time.unscaledTime};
                d.Motor.CorrectOwner();
                Tell(input.specimen,"The Wren is coming. Surface and open M to board when alongside.",null);
                PublishWren(boatNow);
                return;
            }
            if(boatNow==null || input.revision!=boatNow.serial || !boatNow.Assigned(id,p))return;
            if(input.slot==2 && id==boatNow.pilot && float.IsFinite(input.x+input.z))
            {
                boatNow.turn=Mathf.Clamp(input.x,-1,1);
                boatNow.power=Mathf.Clamp(input.z,-.41f,1);
                boatNow.lastInput=Time.unscaledTime;
                return;
            }
            if(input.slot==3 && id==boatNow.distress && boatNow.rider==0 && CanTakeSeat(d) && d.Motor.IsSwimming &&
                Mathf.Abs(boatNow.speed)<1.3f && !Linked(p.Harbor.card) && !d.Vitals.HeadUnderwater)
            {
                var delta=boatNow.point+Vector3.up*.22f-d.Motor.View.position;
                if(delta.sqrMagnitude>2.55f*2.55f || school.Obstructed(d.Motor.View,delta))
                {Tell(id,"Surface beside the stopped Wren to take the front seat.",null);return;}
                boatNow.rider=id;
                d.Motor.CorrectOwner();
                PublishWren(boatNow);
                return;
            }
            if(input.slot==4 && boatNow.rider==id)
            {
                FreeWrenSeat(id,false);boatNow.rider=0;PublishWren(boatNow);return;
            }
            if(input.slot==5 && boatNow.pilot==id)
            {
                if(SeaRange(boatNow.point,WrenDock(homeBoat))>3.6f || Mathf.Abs(boatNow.speed)>1.3f)
                {Tell(id,"Slow down alongside the cradle before retrieval.",null);return;}
                StowWren(true);
            }
        }
        void PublishWren(Wren craft)
        {
            craft.nextSend=Time.time+.14f;
            if(peers.Count==1 && !server)return;
            var msg=new CoopState{type="wren",feedback=JsonUtility.ToJson(craft)};
            foreach(var pair in peers)if(server || pair.Value.Diver!=local)SendTo(pair.Key,msg);
        }
        void ReceiveWren(string data)
        {
            if(Race || !school.Replica || string.IsNullOrEmpty(data))return;
            var w=JsonUtility.FromJson<Wren>(data);
            if(w==null || !w.Current(launchNumber,rescueBoat==null))return;
            launchNumber=w.serial;skiffAt=Time.unscaledTime;
            rescueBoat=w.pilot>0?w:null;
        }
        void FreeWrenSeat(int id,bool aboard)
        {
            if(id==0 || !peers.TryGetValue(id,out var peer) || rescueBoat?.Assigned(id,peer)!=true)return;
            var d=peer.Diver;
            d.Motor.RaftSeat=false;
            if(!d.Health.IsDead && !d.Profile.AtHarbor && !d.Profile.InCabin)
            {
                if(aboard && d.Profile.Boat==primary.boat)
                    MoveDiver(peer,CrewSpawn(primary.boat,peer.Seat%Seats),false);
                else
                {
                    d.Motor.ReleaseRaft();
                    d.Motor.CorrectOwner();
                }
            }
        }
        void StowWren(bool aboard)
        {
            var w=rescueBoat;
            if(w==null)return;
            FreeWrenSeat(w.pilot,aboard);
            FreeWrenSeat(w.rider,aboard);
            rescueBoat=null;
            nextLaunchAt=Time.time+20;
            PublishWren(new Wren{serial=w.serial});
            if(aboard && peers.TryGetValue(w.pilot,out var pilot) && w.Assigned(w.pilot,pilot))
                Tell(w.pilot,"Wren aboard   ·   Allow 20 s to reset the cradle.",null);
        }
        void StepWren(float dt)
        {
            var w=rescueBoat;
            if(w==null)return;
            var hull=primary.boat;
            if(Race || !hull || primary.mooredAt!=0)
            {StowWren(false);return;}
            bool Present(int id,out Peer who)=>peers.TryGetValue(id,out who) && w.Assigned(id,who) &&
                who.Harbor.arrived && who.Diver.Profile.Boat==hull;
            if(w.distress!=0 && !Present(w.distress,out _))
            {
                FreeWrenSeat(w.rider,false);
                w.rider=w.distress=0;w.swimmer=null;w.nextSend=0;
            }
            if(!Present(w.pilot,out var helm) || !CanTakeSeat(helm.Diver) || helm.Diver.Health.Critical && w.distress!=0)
            {
                if(w.rider==0 || !Present(w.rider,out var replacement) || !CanTakeSeat(replacement.Diver))
                {StowWren(false);return;}
                if(helm!=null)FreeWrenSeat(w.pilot,false);
                w.helm=replacement;w.swimmer=null;
                w.pilot=w.rider;w.rider=0;w.distress=0;w.speed=w.power=w.turn=w.rudder=0;w.nextSend=0;
                w.lastInput=Time.unscaledTime;
                Tell(w.pilot,"You have the helm. Return to the lit cradle.",null);
            }
            if(w.rider>0 && (!Present(w.rider,out var guest) || !CanTakeSeat(guest.Diver)))
            {FreeWrenSeat(w.rider,false);w.rider=0;w.nextSend=0;}
            var home=WrenDock(hull);
            float range=SeaRange(home,w.point);
            if(range>138 || Time.time>w.released+210 || Time.unscaledTime-w.lastInput>15)
            {StowWren(range<3.6f);return;}
            dt=Mathf.Min(dt,.1f);
            if(Time.unscaledTime-w.lastInput>.65f || Time.time<w.released+1)w.power=w.turn=0;
            float yawStep=BoatController.HelmStep(ref w.rudder,w.turn,Mathf.Abs(w.speed)/6.7f,36,22,.34f,dt);
            w.speed=Mathf.MoveTowards(w.speed,w.power*6.7f,dt*(Mathf.Abs(w.power)<.04f?5:3.24f));
            w.yaw=Mathf.Repeat(w.yaw+yawStep,360);
            var goal=w.point+w.Heading*(w.speed*dt);
            var nose=goal+w.Heading*(w.speed<0?-1.21f:1.21f);
            float r=SeaRange(goal,home);
            var from=Quaternion.Inverse(Quaternion.Euler(0,hull.transform.eulerAngles.y,0))*(goal-hull.transform.position);
            float half=(hull.HasWorkDeck?hull.HalfBeam:1.23f)*hull.transform.lossyScale.x;
            float length=(hull.HasWorkDeck?Mathf.Max(hull.BowLength,hull.SternLength):2.61f)*hull.transform.lossyScale.z;
            if(r>112 && r>range || Mathf.Abs(from.x)<half+1.39f && Mathf.Abs(from.z)<length+1.32f ||
                !WrenClear(nose) || !WrenClear(goal))w.speed=0;
            else w.point=goal;
            w.point.y=WaterHeightSampler.Sample(w.point).height;
            if(w.rider>0 && peers.TryGetValue(w.rider,out var injured) && peers.TryGetValue(w.pilot,out var medic))
                CreditEffort(medic,injured,dt);
            if(Time.time>=w.nextSend)PublishWren(w);
            RideWren(w,false);
        }
        void RideWren(Wren w,bool visual)
        {
            bool aboard=w!=null;
            void Seat(int id,Diver d)
            {
                if(d?.Motor==null)return;
                if(!aboard || !w.Occupied(id))
                {
                    if(d.Motor.RaftSeat && !d.Motor.Pressurized)d.Motor.ReleaseRaft();
                    return;
                }
                var point=visual && wrenRoot?wrenRoot.position:w.point;
                var heading=visual && wrenRoot?wrenRoot.forward:w.Heading;
                if(w.pilot==id)d.Body.rotation=Quaternion.Euler(0,w.yaw,0);
                d.Motor.RideRaft(point+heading*(id==w.pilot?-.51f:.47f)-Vector3.up*.58f);
            }
            if(visual)
            {
                Seat(MyBerth,local);
                foreach(var pair in avatars)if(pair.Value!=local)Seat(pair.Key,pair.Value);
            }
            else foreach(var pair in peers)Seat(pair.Key,pair.Value.Diver);
        }
    }
}

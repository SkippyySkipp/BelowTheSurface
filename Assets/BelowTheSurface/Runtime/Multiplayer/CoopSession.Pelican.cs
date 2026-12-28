using System;
using BelowTheSurface.Boats;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // Crew expedition tender. The harbor model remains available for remote handling practice.
        [Serializable] sealed class Pelican
        {
            public int serial,frame,owner,pilot,observer,navigator,cycling;
            public Vector3 center,mark;
            public float yaw,rate,speed,vertical,depth,battery=100,integrity=100,hatch;
            public bool tow;
            [NonSerialized] internal float drive,planes,turn,heard,report,impact,wait,hold,cycleTime,pingAt;
            public int Count=>(pilot>0?1:0)+(observer>0?1:0)+(navigator>0?1:0);
            internal int Seat(int id)=>id<=0?-1:id==pilot?0:id==observer?1:id==navigator?2:-1;
            internal Quaternion Spin=>Quaternion.Euler(0,yaw,0);
            internal Vector3 Lock=>center+Spin*new Vector3(0,2.12f,-1.338f);
            internal Vector3 Feet(int seat)=>center+Spin*Chair(seat);
            internal static Vector3 Chair(int seat)=>new(seat==0?0:seat==1?-.712f:.712f,-.953f,seat==0?.123f:-.971f);
            internal bool Stopped=>Mathf.Abs(speed)<.45f && Mathf.Abs(vertical)<.27f && Mathf.Abs(rate)<4;
            internal bool Fault=>battery<=0 || integrity<=0;
            internal const float Rating=48;
            internal bool Sane()
            {
                if(serial<1 || frame<1 || owner<0 || pilot<0 || observer<0 || navigator<0 || cycling<0 ||
                    !float.IsFinite(center.sqrMagnitude+mark.sqrMagnitude+yaw+rate+speed+vertical+depth+battery+integrity+hatch) ||
                    hatch is <0 or >1 || battery is <0 or >100 || integrity is <0 or >100)return false;
                if(owner==0)return Count==0 && cycling==0;
                return depth is >=.69f and <=Rating && (pilot!=0 || Count==0) &&
                    (observer==0 || observer!=pilot) && (navigator==0 || navigator!=pilot && navigator!=observer) &&
                    (cycling==0 || Seat(cycling)>=0);
            }
            internal void Remove(int id)
            {
                if(id==observer)observer=0;
                if(id==navigator)navigator=0;
                if(id==cycling)cycling=0;
                if(id==pilot)
                {
                    if(navigator>0){pilot=navigator;navigator=0;}
                    else {pilot=observer;observer=0;}
                    turn=planes=drive=0;
                    heard=Time.unscaledTime;
                }
                report=0;
            }
        }

        Pelican capsule;
        int pressureNumber,pressureFrame;
        float recharge,receivedPressure;
        bool placedPressureCrew;
        readonly System.Collections.Generic.List<Peer> dockWitnesses=new();
        static Vector3 BerthPoint(BoatPrefab hull)
        {
            var p=WrenDock(hull)+Quaternion.Euler(0,hull.transform.eulerAngles.y,0)*Vector3.right*3.34f;
            p.y=OceanRenderer.Active.Settings.waterLevel-.69f;
            return p;
        }
        // Metres from the same pivots as PelicanView. A local sphere moves
        // along a chord when yaw changes. At the maximum 4.3 degree step,
        // even the screw's arc lies within 3 mm of that chord.
        internal static readonly Vector4[] PelicanVolumes=
        {
            // Main shell and screw duct.
            new(0,0,0.41f,1.916f),
            new(0,0,-0.799f,1.916f),
            new(0,0,-2.008f,1.916f),
            new(0,0,-3.217f,1.153f),
            new(0,0,-4.111f,1.006f),
            // Upper collar, antenna and full rudder deflection.
            new(0,1.78f,-1.338f,0.952f),
            new(0,2.27f,-2.286f,0.51f),
            new(0,1.48f,-3.373f,0.683f),
            new(0,1.24f,-2.67f,0.63f),
            // Port guard, plane, float, skids and bow strut.
            new(-0.88f,1.72f,-1.36f,0.658f),
            new(-2.01f,0,-1.46f,0.667f),
            new(-2.55f,0,-1.9f,0.515f),
            new(-1.554f,-0.15f,-0.738f,0.692f),
            new(-0.917f,-1.521f,1.138f,0.616f),
            new(-0.917f,-1.521f,0.003f,0.697f),
            new(-0.917f,-1.521f,-1.183f,0.722f),
            new(-0.917f,-1.497f,-2.172f,0.616f),
            new(-0.803f,-0.882f,1.85f,0.55f),
            // Starboard guard, plane, float, skids and bow strut.
            new(0.88f,1.72f,-1.36f,0.658f),
            new(2.01f,0,-1.46f,0.667f),
            new(2.55f,0,-1.9f,0.515f),
            new(1.554f,-0.15f,-0.738f,0.692f),
            new(0.917f,-1.521f,1.138f,0.616f),
            new(0.917f,-1.521f,0.003f,0.697f),
            new(0.917f,-1.521f,-1.183f,0.722f),
            new(0.917f,-1.497f,-2.172f,0.616f),
            new(0.803f,-0.882f,1.85f,0.55f),
        };
        static bool SubClear(Vector3 p,float yaw)=>SweepPelican(p,yaw,p,yaw);

        internal static bool SweepPelican(Vector3 from,float heading,Vector3 to,float yaw)
        {
            var sea=OceanRenderer.Active;
            if(!sea || !float.IsFinite(from.sqrMagnitude+heading+to.sqrMagnitude+yaw))return false;
            int mask=BoatTestPlayer.EnvironmentMask;
            var first=Quaternion.Euler(0,heading,0);
            var last=Quaternion.Euler(0,yaw,0);
            foreach(var volume in PelicanVolumes)
            {
                Vector3 offset=volume;
                var a=from+first*offset;
                var b=to+last*offset;
                float radius=volume.w+.005f;
                if(WinterLead.Edge(sea.packIce,b)<radius ||
                    Seafloor.Height(b)>b.y-radius-.18f || sea.ReefAt(b,radius,out _))return false;
                bool blocked=(a-b).sqrMagnitude<1e-8f?
                    Physics.CheckSphere(b,radius,mask,QueryTriggerInteraction.Ignore):
                    Physics.CheckCapsule(a,b,radius,mask,QueryTriggerInteraction.Ignore);
                if(blocked)return false;
            }
            return true;
        }
        static bool LidClear(Vector3 center,Quaternion spin)
        {
            // The starboard hinge swings through the space beside the exit.
            var point=center+spin*new Vector3(.28f,2.785f,-1.338f);
            return !Physics.CheckBox(point,new Vector3(.953f,.729f,.66f),spin,
                BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore);
        }
        static bool SafeLock(Pelican craft,Diver diver,out Vector3 feet)
        {
            feet=craft.Lock+Vector3.up*.207f;
            if(!craft.Stopped || craft.tow || craft.Fault || !OceanRenderer.Active || !diver.Profile ||
                craft.depth>diver.Profile.DepthLimit-.5f || WinterLead.Overhead(feet) || !LidClear(craft.center,craft.Spin) ||
                Physics.CheckCapsule(feet,feet+Vector3.up*1.74f,.48f,BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore))return false;
            return Seafloor.Height(feet)<feet.y-.41f;
        }
        static bool Alongside(Pelican craft,BoatPrefab boat)=>boat && craft.depth<1.5f &&
            craft.Stopped && SeaRange(craft.center,BerthPoint(boat))<4.18f;
        static bool Certified(Inventory.HarborLog book)=>book!=null && book.Owns(10) && book.recorder>=3 && book.railPass>=4;
        void PressureOrder(int id,Peer peer,CoopInput input)
        {
            if(Race || school.Replica || !peer.Harbor.arrived || peer.Harbor.card.id!=id ||
                primary==null || !primary.boat || peer.Diver.Profile.Boat!=primary.boat ||
                peer.Diver.Health.IsDead || !OceanRenderer.Active)return;
            var hull=primary.boat;
            var diver=peer.Diver;
            var c=capsule;
            bool onDeck=diver.Motor.DeckFrame==hull.transform && !diver.Motor.RaftSeat && CanTakeSeat(diver);
            if(input.slot==1)
            {
                if(c!=null || input.revision!=pressureNumber || !Certified(diver.Profile.Harbor) ||
                    Time.time<recharge || !onDeck || Linked(peer.Harbor.card) || rescueBoat!=null || diver.Health.Critical ||
                    primary.mooredAt!=0 || hull.Underway || hull.AnchorDown<.99f)
                {Tell(id,"Pelican   ·   Check certification, deck, anchor and launch cradle.",null);return;}
                Vector3 dock=BerthPoint(hull);
                if(!SubClear(dock,hull.transform.eulerAngles.y) || !LidClear(dock,Quaternion.Euler(0,hull.transform.eulerAngles.y,0)))
                {Tell(id,"Pelican   ·   Clear the starboard quarter. Look for deeper water.",null);return;}
                capsule=c=new Pelican{serial=++pressureNumber,owner=id,pilot=id,center=dock,
                    yaw=hull.transform.eulerAngles.y,heard=Time.unscaledTime,hatch=1,hold=1.1f,depth=.69f};
                diver.Motor.CorrectOwner();
                RidePressure(c,false);
                BroadcastPressure(c);
                return;
            }
            if(c==null || input.revision!=c.serial || c.tow || c.Fault)return;
            bool pilot=id==c.pilot;
            if(input.slot==2 && pilot && float.IsFinite(input.x+input.z+input.vertical))
            {
                c.heard=Time.unscaledTime;
                if(c.cycling!=0 || c.hold>0)return;
                c.drive=Mathf.Clamp(input.z,-.44f,1);c.planes=Mathf.Clamp(input.vertical,-1,1);
                c.turn=Mathf.Clamp(input.x,-1,1);
                return;
            }
            if(!c.Stopped || c.cycling!=0)return;
            int seat=c.Seat(id);
            if(input.slot==3 && seat<0 && c.Count<3 && CanTakeSeat(diver) && !diver.Motor.RaftSeat &&
                !Linked(peer.Harbor.card) && !diver.Health.Critical)
            {
                var delta=c.Lock-diver.Motor.View.position;
                if(!(onDeck && Alongside(c,hull)) &&
                    (!diver.Motor.IsSwimming || diver.Profile.OverLimit || delta.sqrMagnitude>3.72f*3.72f ||
                     school.Obstructed(diver.Motor.View,delta)))
                {Tell(id,"Swim to the top hatch or board from deck when docked.",null);return;}
                if(!LidClear(c.center,c.Spin))
                {Tell(id,"Clear the space above the top hatch.",null);return;}
                if(c.pilot==0){c.pilot=id;c.heard=Time.unscaledTime;}
                else if(input.specimen==1 && c.observer==0)c.observer=id;
                else if(input.specimen==2 && c.navigator==0)c.navigator=id;
                else return;
                c.hatch=1;c.hold=1.14f;
                c.serial=++pressureNumber;
                diver.Motor.CorrectOwner();RidePressure(c,false);BroadcastPressure(c);
                return;
            }
            if(input.slot==4 && seat>=0)
            {
                if(!SafeLock(c,diver,out _)){Tell(id,"Hatch locked. Stop in clear water within suit depth.",null);return;}
                c.cycling=id;c.cycleTime=1.64f;
                c.turn=c.drive=c.planes=0;
                c.serial=++pressureNumber;
                BroadcastPressure(c);return;
            }
            if(input.slot==5 && (pilot && Alongside(c,hull) || c.Count==0 && onDeck)){DockPressure(true);return;}
            if(input.slot==6 && pilot && (c.navigator!=0 || c.observer!=0))
            {
                if(c.navigator!=0)(c.pilot,c.navigator)=(c.navigator,c.pilot);
                else (c.pilot,c.observer)=(c.observer,c.pilot);
                c.turn=c.drive=c.planes=0;c.heard=Time.unscaledTime;
                c.serial=++pressureNumber;BroadcastPressure(c);return;
            }
            if(input.slot==7 && (pilot || seat==2) && Time.time>=c.pingAt)
            {
                c.pingAt=Time.time+2;
                c.mark=input.specimen switch
                {
                    1=>Wreck?.origin??default,2=>Wreck?.sound?.quay??default,3=>Wreck?.sound?.derrick??default,
                    4=>Wreck?.sound?.railway??default,_=>default
                };
                BroadcastPressure(c);
            }
            if(input.slot==8 && (pilot || seat==1) && Time.time>=c.pingAt)
            {
                c.pingAt=Time.time+4;
                c.battery=Mathf.Max(0,c.battery-.27f);
                var sample=c.center+c.Spin*Vector3.forward*12;
                float gap=sample.y-Seafloor.Height(sample);
                var output=$"Echo   ·   12 m ahead, {Mathf.Max(0,gap):0.0} m to bed. "+
                    (SubClear(sample,c.yaw)?"Sample clear.":"Obstruction.");
                foreach(var member in peers)if(c.Seat(member.Key)>=0)Tell(member.Key,output,null);
                BroadcastPressure(c);
            }
        }
        void BroadcastPressure(Pelican c)
        {
            c.frame=++pressureFrame;c.report=Time.time+.111f;
            dockWitnesses.Clear();
            if(!server && peers.Count<2)return;
            var msg=new CoopState{type="pelican",feedback=JsonUtility.ToJson(c)};
            foreach(var pair in peers)if(server || pair.Value.Diver!=local)
            {
                SendTo(pair.Key,msg);
                if(c.owner==0 && pair.Value.Harbor.arrived)dockWitnesses.Add(pair.Value);
            }
        }
        // A diver connecting after a retrieval missed its final frame. Send
        // the current empty cradle once to each new connection so the very
        // first launch uses the right revision, even on a reused berth.
        void SyncEmptyCradle()
        {
            if(pressureNumber==0)return;
            for(int i=dockWitnesses.Count-1;i>=0;i--)
                if(!dockWitnesses[i].Harbor.arrived || !peers.ContainsValue(dockWitnesses[i]))dockWitnesses.RemoveAt(i);
            if(!steam && lan==null && socket==null)return;
            foreach(var pair in peers)
            {
                if(!server && pair.Value.Diver==local)continue;
                if(ArrivalCradle(pair.Value) is string frame)
                    SendTo(pair.Key,new CoopState{type="pelican",feedback=frame});
            }
        }
        string ArrivalCradle(Peer member)
        {
            if(capsule!=null || pressureNumber==0 || !member.Harbor.arrived || dockWitnesses.Contains(member))return null;
            dockWitnesses.Add(member);
            return JsonUtility.ToJson(new Pelican{serial=pressureNumber,frame=++pressureFrame});
        }
        void AcceptPressure(string data)
        {
            if(!school.Replica || Race || string.IsNullOrEmpty(data))return;
            Pelican c;
            try{c=JsonUtility.FromJson<Pelican>(data);}
            catch(ArgumentException){return;}
            if(c==null || c.serial<pressureNumber || c.frame<=pressureFrame || !c.Sane())return;
            pressureNumber=c.serial;pressureFrame=c.frame;receivedPressure=Time.unscaledTime;
            capsule=c.owner!=0?c:null;
        }
        void LeavePressure(Pelican c,int id,bool onDeck,Vector3 exit=default)
        {
            if(id==0)return;
            c.Remove(id);c.serial=++pressureNumber;
            if(!peers.TryGetValue(id,out var p))return;
            var d=p.Diver;
            d.Motor.Pressurized=false;
            d.Motor.ReleaseRaft();d.Motor.CorrectOwner();
            if(!d.Health.IsDead && !d.Profile.AtHarbor)
            {
                if(onDeck && primary.boat)MoveDiver(p,CrewSpawn(primary.boat,p.Seat%Seats),false);
                else if(exit!=default)
                {
                    d.Motor.AcceptReplicaPose(exit,Vector3.zero,0,null);
                    d.Motor.SetNetworkState(true,false,0);
                }
            }
        }
        void DockPressure(bool deck)
        {
            var c=capsule;
            if(c==null)return;
            LeavePressure(c,c.observer,deck);LeavePressure(c,c.navigator,deck);LeavePressure(c,c.pilot,deck);
            capsule=null;recharge=Time.time+(c.Fault?90:15);
            BroadcastPressure(new Pelican{serial=++pressureNumber});
        }
        void StepPressure(float delta)
        {
            var c=capsule;
            if(c==null){SyncEmptyCradle();return;}
            var boat=primary.boat;
            if(!boat || Race || primary.mooredAt!=0 || !OceanRenderer.Active){DockPressure(boat);return;}
            void Validate(int id)
            {
                if(id!=0 && (!peers.TryGetValue(id,out var p) || p.Diver.Health.IsDead ||
                    p.Diver.Profile.AtHarbor || p.Diver.Profile.Boat!=boat))LeavePressure(c,id,false);
            }
            Validate(c.navigator);Validate(c.observer);Validate(c.pilot);
            float dt=Mathf.Clamp(delta,0,.1f);
            if(c.cycling!=0)
            {
                c.cycleTime-=dt;
                if(c.cycleTime<=0 && peers.TryGetValue(c.cycling,out var passenger))
                {
                    if(SafeLock(c,passenger.Diver,out var exit))LeavePressure(c,c.cycling,false,exit);
                    else
                    {
                        c.serial=++pressureNumber;c.report=0;
                        Tell(c.cycling,"Hatch obstructed. Cycle cancelled.",null);
                    }
                    c.cycling=0;
                }
            }
            c.hold=Mathf.Max(0,c.hold-dt);
            c.hatch=Mathf.MoveTowards(c.hatch,c.cycling>0 || c.hold>.68f?1:0,1.68f*dt);
            float quiet=Time.unscaledTime-c.heard;
            if(c.pilot==0 || quiet>.66f || c.hatch>0 || c.cycling!=0)c.turn=c.drive=c.planes=0;
            var home=BerthPoint(boat);
            if(c.Fault || boat.Underway || boat.AnchorDown<.99f || c.pilot>0 && quiet>21 ||
                SeaRange(home,c.center)>360)c.tow=true;
            if(c.tow)
            {
                c.turn=c.drive=0;c.planes=-1;c.wait+=dt;
                if(c.depth<1.37f || c.wait>24){DockPressure(true);return;}
            }
            else c.battery=Mathf.Max(0,c.battery-dt*(c.Count==0?.016f:.065f+Mathf.Abs(c.speed)*.043f+Mathf.Abs(c.vertical)*.069f));
            c.rate=Mathf.MoveTowards(c.rate,c.turn*43,dt*66);
            c.speed=Mathf.MoveTowards(c.speed,c.drive*6.4f,dt*(Mathf.Abs(c.drive)<.02f?3.19f:2.04f));
            c.vertical=Mathf.MoveTowards(c.vertical,c.planes*2.98f,dt*2.37f);
            float yaw=Mathf.Repeat(c.yaw+c.rate*dt,360);
            float depth=Mathf.Clamp(c.depth+c.vertical*dt,.69f,Pelican.Rating);
            if(depth<=.69f || depth>=Pelican.Rating)c.vertical=0;
            var goal=c.center+Quaternion.Euler(0,yaw,0)*Vector3.forward*(c.speed*dt);
            goal.y=OceanRenderer.Active.Settings.waterLevel-depth;
            // The tether limits outward travel only. Keep the planes and
            // rudder responsive while the pilot turns back or surfaces.
            if(SeaRange(home,goal)>340 && SeaRange(home,goal)>SeaRange(home,c.center))
            {
                goal.x=c.center.x;goal.z=c.center.z;c.speed=0;
            }
            if((goal==c.center && yaw==c.yaw) || SweepPelican(c.center,c.yaw,goal,yaw))
            {
                c.center=goal;c.yaw=yaw;c.depth=depth;
            }
            else
            {
                float impact=Mathf.Abs(c.speed)+Mathf.Abs(c.vertical);
                if(impact>2.23f && Time.time>=c.impact)
                {
                    c.integrity=Mathf.Max(0,c.integrity-impact*3.69f);c.impact=Time.time+2;
                    Tell(c.pilot,$"Pelican   ·   Contact. Hull {c.integrity:0}%",null);
                }
                c.speed=c.vertical=c.rate=0;
            }
            RidePressure(c,false);
            if(Time.time>=c.report)BroadcastPressure(c);
        }
        void RidePressure(Pelican c,bool visual)
        {
            void Place(int id,Diver d)
            {
                if(d?.Motor==null)return;
                int seat=c?.Seat(id)??-1;
                if(seat<0)
                {
                    if(d.Motor.Pressurized){d.Motor.Pressurized=false;d.Motor.ReleaseRaft();}
                    return;
                }
                if(!d.Motor.Pressurized)d.Motor.RestoreLook(c.Spin,5);
                if(seat==0)d.Body.rotation=c.Spin;
                d.Motor.Pressurized=true;
                d.Motor.RideRaft(visual && pressureRoot?pressureRoot.TransformPoint(Pelican.Chair(seat)):c.Feet(seat));
            }
            if(visual)
            {
                placedPressureCrew=c!=null && c.Count>0;
                Place(MyBerth,local);
                foreach(var pair in avatars)if(pair.Value!=local)Place(pair.Key,pair.Value);
            }
            else foreach(var pair in peers)Place(pair.Key,pair.Value.Diver);
        }
    }
}

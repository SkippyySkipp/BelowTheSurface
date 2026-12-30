using System;
using System.Collections.Generic;
using BelowTheSurface.Boats;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        [Serializable] sealed class Launch
        {
            public int id;
            public float yaw,depth,edge,hook,bite,hold;
            public bool line;
            public Channel test;
            public QuayTour exhibition;
            internal bool OnCircuit=>exhibition is {dock:>0};
            [NonSerialized] internal Berth keeper;
            [NonSerialized] internal bool brake;
            [NonSerialized] internal float nudge,bias,rolling,course,angle,helm;
            [NonSerialized] internal int keys;
            public Vector3 point;
            [NonSerialized] internal float throttle,rudder,dive,heartbeat,speed,send;
        }
        readonly Dictionary<int,Launch> launches=new();
        readonly Dictionary<BoatPrefab,(int tier,Transform crest)> prows=new();
        bool piloting;
        Camera helmCamera;
        RenderTexture monitor;
        float controlTime;
        VisualElement screen;
        Label instruments;

        readonly Dictionary<BoatPrefab,Transform> pennants = new();
        void SetWayfinder(BoatPrefab boat, bool show)
        {
            pennants.TryGetValue(boat, out var flag);
            if (!show)
            {
                if (flag) Destroy(flag.gameObject);
                pennants.Remove(boat);
                return;
            }
            if (!flag) pennants[boat] = flag = Haven("WayfinderJack",boat.transform,Vector3.zero);
            // The lamp and stem are fixed to the centre line even on a wide skiff.
            flag.localPosition = boat.HasWorkDeck
                ? new Vector3(0,boat.MetalHull ? .774f : .994f,boat.BowLength-.06f)
                : new Vector3(0,1.93f,2.757f);
            flag.localRotation = Quaternion.Euler(0,boat.HasWorkDeck ? 128 : 156,0);
        }

        void SetProw(BoatPrefab boat,bool show)
        {
            if(prows.TryGetValue(boat,out var old))
            {
                if(show && old.tier==boat.HullTier && old.crest)return;
                if(old.crest)Destroy(old.crest.gameObject);
                prows.Remove(boat);
            }
            if(!show)return;
            float bow=boat.HasWorkDeck?boat.BowLength:2.56f;
            var crest=Haven("Cup",boat.transform,new Vector3(0,boat.HasWorkDeck?.39f:.22f,bow),.58f);
            crest.localRotation=Quaternion.identity;
            prows.Add(boat,(boat.HullTier,crest));
        }
        static Vector3 Dock(Berth card)=>card.World(new Vector3(Mathf.Max(16.8f,(card.book?.Plan.width??7)+5.4f),-1.32f,-6.5f));
        void ToggleLaunch(Berth b,bool launch)
        {
            b.pilot=launch;
            if(launch)launches[b.id]=new Launch{id=b.id,keeper=b,point=Dock(b),yaw=b.heading+110,heartbeat=Time.unscaledTime};
            else launches.Remove(b.id);
            nextHarbor=0;
        }
        bool OwnsLaunch(int id,Berth card,Launch launch)=>launch!=null && id==launch.id && card!=null &&
            launch.keeper==card && card.id==id && card.pilot && peers.TryGetValue(id,out var skipper) &&
            skipper.Harbor.arrived && skipper.Harbor.card==card;
        void DriveLaunch(int id,Berth b,CoopInput input)
        {
            if(!launches.TryGetValue(id,out var l) || !OwnsLaunch(id,b,l))return;
            if(input.releaseCarry){ToggleLaunch(b,false);return;}
            if(!float.IsFinite(input.x+input.z+input.vertical))return;
            l.brake=(input.specimen&32)!=0 && !Race;
            if(l.OnCircuit)
            {
                int buttons=input.specimen&28;
                l.exhibition.Press(buttons&~l.keys);
                l.keys=buttons;l.throttle=Mathf.Clamp(input.z,-1,1);l.rudder=Mathf.Clamp(input.x,-1,1);
                l.heartbeat=Time.unscaledTime;
                return;
            }
            int keys=Race?0:l.test!=null?input.specimen&28:b.book.Tackle.saved==0?0:(input.specimen&3);
            int down=keys&~l.keys;l.keys=keys;
            if(l.test!=null)l.test.Control(l,down);
            if((down&1)!=0)
            {
                l.line=!l.line;l.bite=l.rolling=l.hook=l.bias=0;
                if(!l.line)l.hold=0;
            }
            l.nudge=Mathf.Clamp(input.aquarium,-1,1);
            if(l.line && (down&2)!=0)
            {
                l.hold=3.5f;l.course=l.throttle;l.angle=l.rudder;
            }
            if(!l.line || input.z<0 || Mathf.Abs(input.x)>.1f && (down&2)==0)l.hold=0;
            l.rudder=Mathf.Clamp(input.x,-1,1);
            l.throttle=Mathf.Clamp(input.z,-1,1);
            l.dive=b.book.vessel==5 && l.test?.course is not (5 or 6)?Mathf.Clamp(input.vertical,-1,1):0;
            if(l.hold>0){l.throttle=l.course;l.rudder=l.angle;}
            l.heartbeat=Time.unscaledTime;
        }
        void TickLaunches()
        {
            foreach(var pair in peers)
            {
                var p=pair.Value;
                var b=p.Harbor.card;
                if(!b.pilot || !launches.TryGetValue(pair.Key,out var l))continue;
                float quiet=Time.unscaledTime-l.heartbeat;
                if(!OwnsLaunch(pair.Key,b,l) || quiet>6 || p.Diver.Health.IsDead || p.Diver.Motor.IsSwimming ||
                    p.TransferStage!=0 || PairStationBusy(p.Diver.Motor) ||
                    (l.OnCircuit?!CircuitCrew(b,p,l.exhibition):!OnShore(b,p.Diver.Body.position)))
                {ToggleLaunch(b,false);continue;}
                float dt=Mathf.Min(Time.deltaTime,.1f);
                if(l.OnCircuit)
                {
                    if(quiet<=.5f)CircuitStep(p,l,dt);
                    SendTender(l);
                    continue;
                }
                // Free sailing responds like the wheel on deck. Timed courses
                // keep their authored turning circles and braking distances.
                int effective=l.test?.Boat(b.book.Pilot)??b.book.vessel;
                float top=effective switch{1=>8.8f,2=>6.2f,3=>7,4=>5.7f,_=>5.2f};
                float input=quiet>.5f ? 0 : l.rudder;
                if(l.test!=null)l.helm=0;
                float yawStep=l.test!=null ? input*47*dt :
                    BoatController.HelmStep(ref l.helm,input,Mathf.Abs(l.speed)/top,30,17,.4f,dt);
                l.yaw=Mathf.Repeat(l.yaw+yawStep,360);
                if(l.test?.course==3)top=2.62f;
                if(l.test?.course==5)top=l.test.RelayLimit(top);
                if(l.test?.course==2 && l.test.drogue)top=Mathf.Min(3.77f,top);
                if(quiet>.5f)
                {
                    // Drop queued movement without retriggering held switches.
                    l.brake=false;
                    if(l.test!=null){l.test.rush=0;l.test.armed=false;}
                }
                float response=l.test==null ? top/(l.brake || quiet>.5f ? .65f : 1.2f) : 3.5f;
                l.speed=Mathf.MoveTowards(l.speed,quiet>.5f || l.brake?0:top*Mathf.Max(-.5f,l.throttle),response*dt);
                var heading=Quaternion.Euler(0,l.yaw,0)*Vector3.forward;
                var q=l.point+heading*(l.speed*dt);
                if(quiet<=.5f && l.test!=null)q+=l.test.Boost(l,heading,dt);
                var sea=OceanRenderer.Active;
                if(tide.id==Passages.Spiral && quiet<.5f && !l.brake && Mathf.Abs(l.speed)>.05f)
                {
                    var turn=Passages.LaunchDrift(tide,tides.Find(tide.id),Time.time,l.point,l.speed,l.brake)*dt;
                    var candidate=q+turn;
                    var path=candidate-l.point;
                    if(turn.sqrMagnitude>0 && Seafloor.Height(candidate)<candidate.y-1.3f &&
                        !sea.ReefAt(candidate,1.3f,out _) && !DivingBell.Intersects(candidate,1.3f) &&
                        !Physics.SphereCast(l.point,1.3f,path.normalized,out _,path.magnitude,
                            Player.BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore))q=candidate;
                }
                float floor=Seafloor.Height(q);
                float limit=Mathf.Clamp(sea.Settings.waterLevel-floor-2.3f,0,36);
                l.depth=Mathf.Clamp(l.depth+(quiet>.5f?0:l.dive)*3*dt,0,limit);
                q.y=sea.Settings.waterLevel-l.depth;
                var check=q+heading*(l.speed>=0?3:-3);
                if(l.test?.course==5 && l.test.RelayContact(l,q) ||
                    (q-b.coast).sqrMagnitude>108*108 || Seafloor.Height(check)>q.y-1.1f ||
                    sea.ReefAt(check,1.6f,out _) || Physics.CheckSphere(check,1.26f,Player.BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore))
                    l.speed=0;
                else l.point=q;
                if((l.point-b.coast).sqrMagnitude>107*107)l.point=Vector3.MoveTowards(l.point,b.coast,.2f);
                l.hold=Mathf.Max(0,l.hold-dt);
                if(quiet>.5f){l.hold=0;l.line=false;}
                if(!Race && l.test!=null)ChannelStep(p,l,dt);
                if(!Race)TendFly(p,l,dt);
                SendTender(l);
            }
        }
        void SendTender(Launch l)
        {
            if(Time.time<l.send || !server && peers.Count<2)return;
            l.send=Time.time+.125f;
            var msg=new CoopState{type="tender",feedback=JsonUtility.ToJson(l)};
            foreach(var viewer in peers)if(server || viewer.Value.Diver!=local)SendTo(viewer.Key,msg);
        }
        void ReceiveLaunch(string json)
        {
            var l=JsonUtility.FromJson<Launch>(json);
            launches[l.id]=l;
        }
        void AnimateLaunch(Berth b,Transform ship,float t)
        {
            var l=b.pilot?launches.GetValueOrDefault(b.id):null;
            if(l?.OnCircuit==true)l=null; // The collector vessel stays in its berth.
            var pos=l?.point??Dock(b);
            float surface=WaterHeightSampler.Sample(pos).height;
            float depth=l?.depth??0;
            float afloat=Mathf.Clamp01(1-depth/2);
            var relay=l?.test?.course==5?l.test:null;
            bool sub=(relay?.Boat(b.book.Pilot)??b.book.vessel)==5;
            pos.y=Mathf.Lerp(pos.y,surface-depth,afloat)+(sub?.24f:-.08f);
            var turn=Quaternion.Euler(afloat*1.45f*Mathf.Sin(t),(l?.yaw??b.heading+110)+180,afloat*2.1f*Mathf.Sin(t*.63f)+(relay?.Roll(l.point)??0));
            float blend=b.pilot?1-Mathf.Exp(-14*Time.deltaTime):1;
            ship.SetPositionAndRotation(Vector3.Lerp(ship.position,pos,blend),Quaternion.Slerp(ship.rotation,turn,blend));
            DrawTrial(b,l,ship);
        }
        int lastPilotButtons;
        Vector3 lastPilotAxes;
        void PilotKeys(Keyboard kb,bool end)
        {
            // Transmit both edges immediately. Two short Q taps otherwise
            // look like a single held switch at the 10 Hz steering cadence.
            bool focused=kb!=null && Application.isFocused && !end;
            int buttons=focused?(kb.gKey.isPressed?1:0)+(kb.hKey.isPressed?2:0)+(kb.eKey.isPressed?4:0)+
                (kb.qKey.isPressed?8:0)+(kb.rKey.isPressed?16:0)+(kb.bKey.isPressed?32:0):0;
            var axes=focused?new Vector3(kb.dKey.ReadValue()-kb.aKey.ReadValue(),
                kb.leftCtrlKey.ReadValue()-kb.spaceKey.ReadValue(),kb.wKey.ReadValue()-kb.sKey.ReadValue()):Vector3.zero;
            if(!end && buttons==lastPilotButtons && axes==lastPilotAxes && controlTime>Time.unscaledTime)return;
            lastPilotButtons=buttons;
            lastPilotAxes=axes;
            controlTime=Time.unscaledTime+.1f;
            var input=new CoopInput{type="harbor",slot=15,releaseCarry=end,specimen=buttons};
            if(focused)
            {
                input.aquarium=(kb.eKey.isPressed?1:0)-(kb.qKey.isPressed?1:0);
                input.x=axes.x;
                input.z=axes.z;
                input.vertical=axes.y;
            }
            if(!school.Replica && peers.TryGetValue(MyBerth,out var peer))HarborOrder(MyBerth,peer,input);
            else Send(input);
        }
        void DisplayHelm()
        {
            TrimTrials();
            var b=OwnBerth;
            var active=b!=null && b.pilot?launches.GetValueOrDefault(b.id):null;
            var ship=active?.OnCircuit==true?CircuitDeck(b.id):b!=null && homesArt.TryGetValue(b.id,out var a)?a.ship:null;
            if(b==null || !b.pilot || !ship || local.Health.IsDead)
            {
                if(piloting)ReleaseHelm();
                return;
            }
            if(!piloting)
            {
                if(ledger==null || !Camera.main)return;
                piloting=true;
                local.Motor.SetMenuOpen(true);
                local.Inventory.MenuOpen=true;
                local.Interaction.enabled=false;
                helmCamera=NewPart("Launch camera",transform,Vector3.zero).gameObject.AddComponent<Camera>();
                helmCamera.CopyFrom(Camera.main);
                helmCamera.fieldOfView=58;
                helmCamera.farClipPlane=380;
                monitor=new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32);
                monitor.Create();
                helmCamera.targetTexture=monitor;
                helmCamera.enabled=true;
                ledger.style.display=DisplayStyle.Flex;
                ledger.Q("harbor").style.display=DisplayStyle.None;
                screen=new VisualElement();
                screen.AddToClassList("stations");
                screen.style.backgroundColor=new Color(.02f,.07f,.11f,.96f);
                screen.Add(new Image{image=monitor,scaleMode=ScaleMode.ScaleToFit,style={width=1112,height=626}});
                instruments=new Label();
                instruments.style.color=new Color(1,.81f,.51f);
                instruments.style.fontSize=18;
                instruments.style.marginTop=12;
                screen.Add(instruments);
                ledger.Add(screen);
            }
            if(active?.OnCircuit==true){CircuitCamera(active);return;}
            var focus=ship.position+Vector3.up*(b.book.vessel==2?2.8f:1.1f);
            var desired=ship.position+ship.forward*9+Vector3.up*5.7f+ship.right*5.5f;
            if(Physics.Linecast(focus,desired,out var hit,Player.BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore))
            {
                desired=ship.position+ship.right*8+Vector3.up*5.8f;
                if(Physics.Linecast(focus,desired,Player.BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore))
                    desired=ship.position+Vector3.up*11+ship.forward*2.2f;
            }
            helmCamera.transform.position=desired;
            if(launches.TryGetValue(b.id,out var launch) && launch.line)
            {
                var aft=ship.position+ship.forward*2.81f-ship.right*1.33f;
                var above=aft+ship.forward*7.41f+Vector3.up*7.97f;
                if(!Physics.Linecast(aft,above,Player.BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore))
                {helmCamera.transform.position=above;focus=aft;}
            }
            if(launch?.test is {course:3})
            {
                focus=ship.position-ship.forward*3;
                helmCamera.transform.position=ship.position-ship.forward*.974f+Vector3.up*.19f;
            }
            if(launch?.test is {course:2 or 4})
            {
                focus=ship.position+ship.forward*2;
                helmCamera.transform.position=ship.position+ship.forward*11.2f+ship.right*3.3f+Vector3.up*14.2f;
            }
            if(launch?.test is {course:5 or 6})
            {
                var bow=Vector3.ProjectOnPlane(-ship.forward,Vector3.up).normalized;
                focus=ship.position+bow*2.7f;
                helmCamera.transform.position=ship.position-bow*10.3f+Vector3.up*11.6f;
            }
            helmCamera.transform.LookAt(focus);
            float depth=Mathf.Max(0,local.Profile.SeaLevel-ship.position.y);
            helmCamera.backgroundColor=Color.Lerp(Camera.main.backgroundColor,new Color(.015f,.12f,.2f),Mathf.Clamp01(depth*.15f));
            int distance=Mathf.RoundToInt(Vector3.Distance(ship.position,b.coast));
            instruments.text=$"WASD   Steer      {(b.book.vessel==5?"Ctrl / Space   Dive / rise      ":"")}{distance} / 108 m     {depth:0} m deep      K   Recall";
            if(launch?.test is {course:>=1 and <=6} test)instruments.text=Instructions(test);
            DisplayWake(b,ship);
        }
        void ReleaseHelm()
        {
            if(!piloting)return;
            FinishWake();
            piloting=false;
            lastPilotButtons=0;controlTime=0;
            if(helmCamera)Destroy(helmCamera.gameObject);
            if(monitor){monitor.Release();Destroy(monitor);}
            screen?.RemoveFromHierarchy();
            if(ledger!=null){ledger.Q("harbor").style.display=DisplayStyle.Flex;ledger.style.display=DisplayStyle.None;}
            if(!panel && local?.Motor)
            {
                local.Inventory.MenuOpen=false;
                local.Motor.SetMenuOpen(false);
                local.Interaction.enabled=true;
            }
        }
    }
}

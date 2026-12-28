using System;
using System.Collections.Generic;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        [Serializable] sealed partial class Channel
        {
            public int course,gate,option,first,symbol,boosts,hitch,error,leg;
            public Vector3 home,barge,heading,guest;
            public Vector3 buoy0,buoy1,buoy2;
            public int manifest;
            public int lee,freight;
            public float fuel;
            internal int Forecast=>SignalTable.Forecast(option,lee,freight);
            internal int Used=>Mathf.Max(1,Mathf.RoundToInt(fuel));
            internal Vector3 Buoy(int index)=>index==0?buoy0:index==1?buoy1:buoy2;
            public float bearing,timer,drift,rush,visitorYaw;
            public bool drogue,done,foul,armed;
            [NonSerialized] internal float stamp,trailAt;
            [NonSerialized] internal Vector3 inertial;
            [NonSerialized] internal List<Vector2> path;
            [NonSerialized] int legendTurns;
            internal Quaternion Frame=>Quaternion.Euler(0,bearing,0);
            internal Vector3 Spot(Vector3 world)=>Quaternion.Inverse(Frame)*(world-home);
            internal Vector3 World(Vector3 along)=>home+Frame*along;
            internal int Part(int k)=>option/(k==0?1:k==1?3:9)%3;
            internal int Code(int k)=>(Part(k)+2*k+1)%3;
            internal int Side(int k)=>k==1?-1:1;
            internal Vector3 Gate(int k)
            {
                int x=Side(k);
                return course switch
                {
                    1=>new Vector3(x*3.18f,0,10+14*k),
                    2=>new Vector3(x*1.8f,0,12+13*k),
                    3=>new Vector3((Part(k)-1)*1.93f,-2.71f-.81f*Code(k),8.4f+9.7f*k),
                    4=>new Vector3((option==0?-1:option==1?1:x)*3.816f,0,11+12*k),
                    6=>new Vector3((Part(k)-1)*2.72f,0,14*(k+1)),
                    _=>RelayGate(k)
                };
            }
            internal float Width=>course switch {1=>4.21f,2=>option==2?3.53f:3.97f,3=>1.786f,4=>2.91f,6=>2.37f,_=>3.3f};
            internal void Start(int mode,HarborLog book,Vector3 from,float yaw)
            {
                home=from;bearing=yaw;course=mode;first=book.vessel;
                option=mode==2?book.Pilot.rig:mode==3?book.Pilot.tunnel:mode==4?book.Pilot.visitor:0;
                manifest=mode==5?1+(book.Pilot.visits*71+book.vessel*173+book.Pilot.third*23)%9999:0;
                if(mode==5)LoadRelay(book.Pilot);
                if(mode==6)
                {
                    var chart=book.Theatre;
                    option=chart.plans-1;
                    lee=chart.planLee-1;
                    freight=chart.planLoad;
                }
                heading=Vector3.forward;barge=Vector3.back*6.47f;guest=Vector3.back*6;
                path=mode==1?new List<Vector2>(120):null;
            }
            internal int Boat(PilotBook book)=>course!=5 || gate==0?first:gate==1?middleHull:lastHull;
            internal void Fail(int reason){foul=true;error=reason;}
            internal void Control(Launch l,int keys)
            {
                if(done || foul)return;
                if(course==2)
                {
                    if((keys&4)!=0)drogue=!drogue;
                    if((keys&8)!=0)hitch=Mathf.Max(-1,hitch-1);
                    if((keys&16)!=0)hitch=Mathf.Min(1,hitch+1);
                }
                else if(course==3)
                {
                    if((keys&8)!=0)symbol=(symbol+1)%3;
                    if((keys&4)!=0)armed=true;
                }
                else if(course==4 || course==5)
                {
                    if((keys&4)!=0)armed=true;
                    if(course==5)RelayKeys(keys);
                }
            }
            internal Vector3 Boost(Launch l,Vector3 bow,float dt)
            {
                // A crest supplies forward travel independently of throttle.
                // Braking releases it, including after the player lets go.
                if(course==1 && l.brake){rush=0;return Vector3.zero;}
                if(course==5 && !done && !foul)return RelayCurrent(l,dt);
                if(course==6 && !done && !foul && !l.brake)
                {
                    // The sheltered lane has no cross-current. The other
                    // lanes are pushed toward the exposed side of the gate.
                    float offset=Spot(l.point).x/2.72f+1-SignalTable.Digit(lee,gate);
                    float sweep=Mathf.Clamp(offset,-2,2)*(.31f+.047f*freight);
                    return Frame*Vector3.right*(sweep*dt);
                }
                if(foul || done || course!=1 || rush<=0)return Vector3.zero;
                rush=Mathf.Max(0,rush-dt);
                return bow*(Mathf.Min(1,rush)*4.27f*dt);
            }
            internal void Tow(Vector3 at,float yaw,float dt,bool assist)
            {
                // Tow eye follows the yaw of the trailing hull. The line pulls, never pushes.
                var hitchPoint=at-Quaternion.Euler(0,yaw-bearing,0)*Vector3.forward*2;
                var cross=Vector3.Cross(Vector3.up,heading);
                var nose=barge+heading*2.9f+cross*(hitch*.57f);
                var line=hitchPoint-nose;
                float stretch=Mathf.Max(0,line.magnitude-1.54f);
                Vector3 pull=Vector3.ClampMagnitude(line.normalized*(stretch*14.2f),35);
                float bias=option==1?.271f:option==2?.47f:.052f;
                float torque=Vector3.Cross(nose-barge,pull).y*.091f;
                drift=(drift+dt*(torque+bias))*Mathf.Exp(-dt*(drogue?3.6f:1.91f));
                heading=Quaternion.AngleAxis(Mathf.Clamp(drift,-1.4f,1.4f)*Mathf.Rad2Deg*dt,Vector3.up)*heading;
                inertial+=(pull-cross*Vector3.Dot(inertial,cross)*2.3f+cross*bias)*dt;
                inertial*=Mathf.Exp(-dt*(assist?3.15f:drogue?1.89f:.921f));
                barge+=inertial*dt;
                if(stretch>4.87f)Fail(1);
            }
            internal bool Step(Launch l,HarborLog h,float dt,float slope,bool assist)
            {
                if(done || foul || !(dt>0) || dt>.101f)return false;
                timer+=dt;
                var at=Spot(l.point);
                if(timer>224 || at.z< -12 || Mathf.Abs(at.x)>21 || at.z>57){Fail(1);return false;}
                int i=Mathf.Min(2,gate);
                var goal=Gate(i);
                bool use=armed;armed=false;
                if(course==1)
                {
                    if(timer>=trailAt && path.Count<300){trailAt=timer+.232f;path.Add(new Vector2(at.x,at.z));}
                    float turn=Mathf.DeltaAngle(bearing,l.yaw);
                    float angle=turn*(i==0?1:Side(i));
                    if(!l.brake && Mathf.Abs(at.z-goal.z)<3.31f && Mathf.Abs(at.x-goal.x)<Width && (l.speed>1.34f || rush>.16f) &&
                        Mathf.Abs(turn)>10 && Mathf.Abs(turn)<58 && (slope>.003f || angle>13 && Mathf.Abs(l.rudder)>.21f))
                    {
                        rush=4.85f;boosts++;gate++;
                    }
                    else if(at.z>goal.z+3.4f)Fail(2);
                }
                else if(course==2)
                {
                    Tow(at,l.yaw,dt,assist);
                    if(foul)return false;
                    for(int post=0;post<3;post++)
                    {
                        var p=Gate(post);
                        for(int k=-1;k<=1;k++)
                        {
                            var hull=barge+heading*(k*2.63f);
                            if(Mathf.Abs(hull.z-p.z)<1.44f && Mathf.Abs(hull.x-p.x)>Width-1.1f){Fail(3);return false;}
                        }
                        if(Mathf.Abs(at.z-p.z)<1.26f && Mathf.Abs(at.x-p.x)>Width-.68f){Fail(3);return false;}
                    }
                    if(barge.z-2.7f>goal.z)gate++;
                }
                else if(course==3)
                {
                    var ray=goal-at;
                    float offset=new Vector2(ray.x,ray.y).magnitude;
                    if(Mathf.Abs(ray.z)<1.6f && offset>1.34f){Fail(4);return false;}
                    if(use && Mathf.Abs(ray.z)<2.1f && offset<1.23f && Mathf.Abs(l.speed)<1.18f)
                    {
                        if(symbol==Code(i)){gate++;symbol=0;}
                        else error=5;
                    }
                    else if(use)error=Mathf.Abs(l.speed)>=1.18f?6:9;
                    if(gate==i && at.z>goal.z+2.03f)Fail(4);
                }
                else if(course==4)
                {
                    if(gate<3 && use && (at-goal).sqrMagnitude<Width*Width)
                    {
                        if(option==2 && Mathf.Abs(l.speed)>1.17f){error=6;return false;}
                        // Never steer a mast under the low arm, or a keel across the submerged ledge.
                        if(option==0 && at.x>goal.x+.624f || option==1 && at.x<goal.x-.624f){error=7;return false;}
                        Vector3 turnAt=new Vector3(at.x,0,at.z);
                        if(gate==0)buoy0=turnAt;
                        else if(gate==1)buoy1=turnAt;
                        else buoy2=turnAt;
                        gate++;error=0;
                    }
                    else if(gate<3 && use)error=9;
                    if(leg<gate)
                    {
                        var dest=Buoy(leg);
                        var ray=dest-guest;
                        visitorYaw=Vector3.SignedAngle(Vector3.forward,ray,Vector3.up);
                        var step=Vector3.MoveTowards(guest,dest,dt*(option==2?2.03f:3.74f));
                        if((at-step).sqrMagnitude>10.2f)guest=step;
                        if((guest-dest).sqrMagnitude<.003f)leg++;
                    }
                    if(leg<3)return false;
                }
                else if(course==5)RelayStep(l,at,goal,use,dt,slope);
                else if(course==6)
                {
                    // Measure the voyage as sailed. Flat water at cruising
                    // speed costs 12 per leg. Corrections and chop cost extra.
                    float speed=Mathf.Abs(l.speed);
                    float load=1+freight;
                    float excess=Mathf.Max(0,speed-4.75f);
                    fuel+=dt*(.19f+speed*(.805f+.61f*Mathf.Abs(slope))+
                        .054f*excess*excess+.68f*load*Mathf.Abs(l.rudder));
                    if(at.z>=goal.z)
                    {
                        float miss=Mathf.Abs(at.x-goal.x);
                        if(miss>Width || at.z>goal.z+2.1f || l.speed<=0){Fail(8);return false;}
                        float lane=at.x/2.72f+1;
                        fuel+=Mathf.Abs(lane-SignalTable.Digit(lee,i))*7;
                        gate++;
                    }
                }
                if(gate!=i)
                {
                    error=0;
                    if(at.x>=goal.x)legendTurns|=1<<i;
                }
                if(gate<3 || foul)return false;
                done=true;
                if(course==6)
                {
                    var log=h.Theatre;
                    if(log.plans==option+1 && log.planLee==lee+1 && log.planLoad==freight)
                        log.Land(Used);
                    h.Pilot.revision++;
                    return true;
                }
                if(course==5)Deliver(h.Pilot);
                h.Pilot.Finish(course,course==5?RelayTime:timer,path?.ToArray());
                h.Offing.legacy=1+h.vessel*103+course*11+option+Mathf.RoundToInt(timer*10);
                // Harbor pilot can place all three buoys before the visitor catches up.
                if(course==4)
                {
                    legendTurns=0;
                    for(int k=0;k<3;k++)if(Buoy(k).x>=Gate(k).x)legendTurns|=1<<k;
                }
                h.Offing.Milestone(first,course,option,timer,legendTurns,Gate(0).x,Gate(1).x,Gate(2).x,
                    Width,course==5?middleHull:first,course==5?lastHull:first);
                h.Offing.revision++;
                return true;
            }
        }

        bool ChannelStart(Berth b,int mode)
        {
            if(b.pilot || !b.book.Pilot.Allows(b.book,mode))return false;
            var sea=OceanRenderer.Active;
            if(!sea)return false;
            var slip=Dock(b);
            slip.y=sea.Settings.waterLevel;
            for(int k=0;k<13;k++)
            {
                float direction=b.heading+110+(k%2==1?-1:1)*((k+1)/2)*12;
                var turn=Quaternion.Euler(0,direction,0);
                var start=slip+turn*Vector3.forward*(mode==3?4.7f:16.8f);
                bool clear=true;
                for(int z=mode is 2 or 4?-10:0;z<(mode==3?34:54) && clear;z+=3)for(int x=-6;x<=6;x+=3)
                {
                    var site=start+turn*new Vector3(x,0,z);
                    if(mode is 2 or 4 && z<0 && ((site-b.coast).sqrMagnitude<18*18 ||
                        Physics.CheckSphere(site+Vector3.up*.56f,1.27f,Player.BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore)) ||
                        Seafloor.Height(site)>site.y-(mode==3?7:2.42f) || sea.ReefAt(site,1.6f,out _) || (site-b.coast).sqrMagnitude>105*105)
                    {clear=false;break;}
                }
                if(!clear)continue;
                ToggleLaunch(b,true);
                var l=launches[b.id];
                l.yaw=direction;l.point=start;
                l.test=new Channel();
                l.test.Start(mode,b.book,start,direction);
                return true;
            }
            return false;
        }
        bool TenderBraking(Launch partner,Vector3 stern,float now)
        {
            if(partner==null || partner.OnCircuit || partner.test!=null || !partner.brake ||
                partner.depth>=.46f || Mathf.Abs(partner.speed)>=1.36f || now-partner.heartbeat>.5f ||
                (partner.point-stern).sqrMagnitude>=4.51f*4.51f ||
                !OwnsLaunch(partner.id,partner.keeper,partner))return false;
            var pilot=peers[partner.id];
            return !pilot.Diver.Health.IsDead && !pilot.Diver.Motor.IsSwimming && pilot.TransferStage==0 &&
                !PairStationBusy(pilot.Diver.Motor) && OnShore(partner.keeper,pilot.Diver.Body.position);
        }
        void ChannelStep(Peer peer,Launch l,float dt)
        {
            var r=l.test;
            if(r==null || r.foul || r.done)return;
            bool assist=false;
            if(r.course==2)
            {
                Vector3 stern=r.World(r.barge-r.heading*2.71f);
                foreach(var partner in launches.Values)
                    if(partner!=l && TenderBraking(partner,stern,Time.unscaledTime)){assist=true;break;}
            }
            var sea=WaterHeightSampler.Sample(l.point);
            float slope=Vector3.Dot(sea.normal,CurrentStudy.Radial(l.yaw));
            if(!r.Step(l,peer.Diver.Profile.Harbor,dt,slope,assist))return;
            peer.Diver.Profile.SaveHarbor();nextHarbor=0;
            Tell(l.id,r.course==6?Instructions(r):r.course==5?r.RelayNote():PilotBook.Titles[r.course]+"   ·   "+r.timer.ToString("0.0")+" s");
        }
    }
}

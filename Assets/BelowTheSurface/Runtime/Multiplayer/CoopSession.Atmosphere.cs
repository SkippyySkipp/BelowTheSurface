using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // Life-threatening events belong to SimulateDive. These impressions exist only for the listener.
        readonly System.Random impressions=new();
        AbyssFigure apparition,landmark;
        OceanSign sign,previousSign,site;
        Vector3 startPoint,course,reflectionOffset;
        float nextSign=45, nextSiteScan, awakeFor, soundAfter, quietUntil, signAge, duration, echoUntil;
        float reactionAt, nextKnock, cabinAfter, transmissionAfter, turnAway;
        int dives, followDive, siteKey, fright;
        bool wasDiving, answered, looked, surfaced;
        FirstPersonBodyVisuals doubleOf;

        static Vector3 Bearing(Vector3 v) => Vector3.ProjectOnPlane(v,Vector3.up).normalized;
        float Between(float a,float b)=>Lerp(a,b,(float)impressions.NextDouble());

        void ClearAtmosphere()
        {
            EndRim();
            EndWatchView(true);
            if (moonListening) EndMoon();
            if (afterimage) Destroy(afterimage.gameObject);
            apparition?.Dispose();
            landmark?.Dispose();
            riser?.Dispose();
            if(local?.Profile)
            {
                local.Profile.VoidWeight=0;
                local.Profile.StrangeEcho=null;
                local.Profile.DepthEcho=false;
            }
        }

        void ObserveOcean()
        {
            var ocean=OceanRenderer.Active;
            if(local==null || !local.Profile || !local.Profile.Boat || !ocean || !ocean.HasFloor)
            {
                if(moonListening) EndMoon();
                EndRim();
                return;
            }
            var p=local.Profile;
            var eye=local.Motor.View;
            bool wet=Diving(local);
            float now=Time.time;
            float dt=Min(.15f,Time.deltaTime);
            var route=school.Replica ? world?.migration ?? default : migration;
            bool busy=Interrupted || AtWatch || InCut || LocalTide.Active(TideClock) || p.PredatorNearby || !string.IsNullOrEmpty(route.id) || local.Health.IsDead ||
                local.Health.Critical || local.Motor.Pulling || local.Motor.Carrying || local.Motor.Carried;
            p.DepthEcho=false;
            p.StrangeEcho=null;
            p.VoidWeight=0;
            if(busy || p.Learning || !p.GuideReady || wet && local.Vitals.OxygenNormalized<.29f)
            {
                if(busy || p.Learning || !p.GuideReady)quietUntil=now+6;
                if(apparition!=null) EndSign();
            }
            if(!local.Motor.enabled || local.Health.IsDead)
            {
                if(moonListening) EndMoon();
                EndRim();
                return;
            }
            if(wet && !wasDiving)
            {
                dives++;
                awakeFor=0;
                nextSign=Max(nextSign,now+Between(11,22));
            }
            if(wet || local.Motor.OnDeck)wasDiving=wet;
            if(wet)awakeFor+=dt;

            int stage=FearStage(p.Boat.HullTier);
            float depth=local.Vitals.DepthMeters;
            bool calm=!busy && !p.Learning && p.GuideReady && now>quietUntil;
            VisitSite(ocean,eye.position,wet,calm);
            bool available=calm && !local.Motor.MenuOpen && !local.Inventory.IsOpen && !panel;
            ListenForMoon(eye,available && wet && depth>=3 && awakeFor>=4 && apparition==null &&
                p.PressureDepth<=p.DepthLimit,dt);
            bool quietDive=available && !Race && wet && !moonListening && !OceanRenderer.BloodMoon &&
                !OceanRenderer.Gale && !local.Motor.Struggling && !local.Motor.Hooked && local.alarm==0 &&
                !p.OverLimit && !p.Jammed && !p.AtHarbor && !Boats.DivingBell.Sheltered(eye.position) &&
                apparition==null && landmark==null && OceanRenderer.Pocket(eye.position)==0;
            if(rimAt>=0 && ListenAtRim(eye,quietDive,now))return;
            if(!available || moonListening || now<quietUntil || wet && local.Vitals.OxygenNormalized<.29f)return;

            if(apparition!=null)
            {
                AnimateSign(eye,wet,dt,ocean.WaveTime);
                return;
            }
            if(now<nextSign || now<soundAfter) return;
            if(quietDive && now>=nextKnock && depth>5 && awakeFor>16 && local.Vitals.OxygenNormalized>.5f)
            {
                nextKnock=now+Between(57,94);
                if(Alone(eye) && impressions.NextDouble()<.32)
                {
                    StartRim(eye,now);
                    return;
                }
            }
            if(local.Motor.OnDeck && stage>=1 && !answered && now>nextKnock && p.Boat.AnchorDown>=1)
            {
                DiveAudio.Play("KeelKnock",.62f,p.Boat.transform.position-Vector3.up);
                answered=true;
                nextKnock=now+Between(300,650);
                soundAfter=now+12;
                return;
            }
            if(!wet && stage>=1 && p.Boat.HasBell && p.Boat.Bell.Ready &&
                Boats.DivingBell.Dry(eye.position) && now>cabinAfter)
            {
                cabinAfter=now+Between(130,320);
                if(impressions.NextDouble()<.46)
                {
                    DiveAudio.Play("OtherBreath",.4f,p.Boat.Bell.Point(p.Boat,new(-.64f,-.37f,-3.14f)));
                    nextSign=now+quietSeconds;
                }
                return;
            }
            if(!wet || depth<12 || awakeFor<10 || p.PressureDepth>p.DepthLimit || landmark!=null)return;
            if(answered && depth>19)
            {
                DiveAudio.Play("VisorKnock",.43f);
                answered=false;
                nextSign=now+Between(26,48);
                return;
            }
            if(stage==0 && depth<35)return;
            // A recurring outline remembers a diver across surfacings, without altering save data.
            if(followDive>0 && dives>=followDive)
            {
                followDive=0;
                BeginSign(OceanSign.Watcher,eye);
                return;
            }
            nextSign=now+Between(14,24);
            if(stage>=2 && now>transmissionAfter && impressions.NextDouble()<.115)
            {
                DiveAudio.Play("DeadChannel",.31f);
                transmissionAfter=now+240;
                nextSign=now+quietSeconds;
                return;
            }
            if(impressions.NextDouble()>.18+.077*stage+Min(.18f,depth/1800))return;
            OceanSign pick=ChooseSign(stage,depth);
            if(pick!=previousSign && pick!=OceanSign.None)BeginSign(pick,eye);
        }

        OceanSign ChooseSign(int stage,float depth)
        {
            var p=local.Profile;
            if(stage>=4 && depth>=290 && impressions.NextDouble()<.029)return OceanSign.Unnamed;
            if(stage>=1 && depth>35 && impressions.NextDouble()<.29)return OceanSign.Brood;
            if(stage>=3 && (school.Replica ? avatars.Count : peers.Count-1)>0 && impressions.NextDouble()<.24)
                return OceanSign.Reflection;
            if(stage>=2 && p.OpticOn && p.Optic<0 && impressions.NextDouble()<.27)return OceanSign.Veil;
            if(stage>=1 && p.OpticOn && p.Optic>=3 && impressions.NextDouble()<.29)return OceanSign.Watcher;
            switch(impressions.Next(stage+3))
            {
                case 0: return OceanSign.Wake;
                case 1: return stage>=1 ? OceanSign.Beacon : OceanSign.None;
                case 2: return stage>=1 ? OceanSign.EmptySuit : OceanSign.None;
                case 3: return depth>60 ? OceanSign.Arch : OceanSign.Wake;
                case 4: return OceanSign.Crag;
                case 5: return OceanSign.Iris;
                default:return OceanSign.Wake;
            }
        }

        void BeginSign(OceanSign kind,Transform eye)
        {
            var flat=Bearing(eye.forward);
            if(flat.sqrMagnitude<.01f)flat=local.Body.forward;
            float side=impressions.Next(2)==0 ? 1 : -1;
            var cross=Vector3.Cross(Vector3.up,flat)*side;
            var origin=eye.position;
            course=flat;
            duration=Between(13,22);
            reflectionOffset=cross*Between(3.5f,5.6f)+flat*2;
            startPoint=origin+flat*11+cross*4;
            switch(kind)
            {
                case OceanSign.Brood:
                    fright=impressions.Next(50);
                    startPoint=origin+flat*12;
                    reflectionOffset=cross;
                    duration=Between(10,18);
                    break;
                case OceanSign.Reflection:
                    doubleOf=local.Visuals;
                    if(school.Replica)
                    {
                        foreach(var other in avatars.Values)
                            if(other.Visuals && (other.Body.position-origin).sqrMagnitude<20*20){doubleOf=other.Visuals;break;}
                    }
                    else foreach(var other in peers.Values)
                        if(other.Diver!=local && other.Diver.Visuals && (other.Diver.Body.position-origin).sqrMagnitude<20*20)
                        {doubleOf=other.Diver.Visuals;break;}
                    startPoint=origin+reflectionOffset-Vector3.up;
                    duration=Between(35,58);
                    break;
                case OceanSign.Keel:
                    startPoint=origin+flat*9-cross*8;
                    startPoint.y=-1.8f;
                    course=cross;
                    duration=22;
                    break;
                case OceanSign.Wake:
                    startPoint=origin+flat*26-cross*32+Vector3.up*(origin.y< -26 && side<0 ? 9:-10);
                    course=(cross+Vector3.up*.22f).normalized;
                    duration=32;
                    break;
                case OceanSign.Iris:
                    startPoint=origin+Vector3.down*16+flat*5;
                    break;
                case OceanSign.Unnamed:
                    startPoint=origin+Quaternion.Euler(0,Between(-75,75),0)*flat*23+Vector3.down*7;
                    course=(cross*Between(-.6f,.6f)+Vector3.up*Between(-.35f,.48f)).normalized;
                    duration=Between(19,43);
                    break;
                case OceanSign.Arch:
                case OceanSign.EmptySuit:
                    startPoint.y=Seafloor.Height(startPoint)+.14f;
                    if(Abs(startPoint.y-origin.y)>12) {nextSign=Time.time+12;return;}
                    duration=Between(21,34);
                    break;
                case OceanSign.Crag:
                    startPoint=origin+flat*(local.Profile.Panic>.5f ? 13 : 22)+Vector3.down*4;
                    duration=local.Profile.Panic>.5f ? 8 : 39;
                    break;
                case OceanSign.Watcher:
                    startPoint=origin+(local.Profile.OpticOn ? flat*16 : reflectionOffset*2);
                    if(impressions.NextDouble()<.54)followDive=dives+1;
                    break;
            }
            if(kind!=OceanSign.EmptySuit && kind!=OceanSign.Arch && kind!=OceanSign.Wake &&
                startPoint.y<Seafloor.Height(startPoint)+1)startPoint.y=origin.y+1;
            if(kind==OceanSign.Iris && startPoint.y>=origin.y-7) {nextSign=Time.time+10;return;}
            if(kind==OceanSign.Wake)startPoint.y=Min(-9,Max(startPoint.y,Seafloor.Height(startPoint)+5));
            sign=previousSign=kind;
            signAge=0;
            looked=surfaced=false;
            turnAway=0;
            echoUntil=0;
            apparition=new AbyssFigure(transform,kind,kind==OceanSign.Brood?fright:impressions.Next());
            apparition.root.SetPositionAndRotation(startPoint,Quaternion.LookRotation(flat));
            if(kind is OceanSign.Brood or OceanSign.Iris or OceanSign.Crag or OceanSign.Wake or OceanSign.Unnamed)
                DiveAudio.Play("ShelfSong",.37f);
        }

        void AnimateSign(Transform eye,bool wet,float dt,float clock)
        {
            var p=local.Profile;
            var t=apparition.root;
            if(!wet && (sign!=OceanSign.Reflection || Boats.DivingBell.Dry(eye.position))) { EndSign();return; }
            signAge+=dt;
            float a=signAge;
            float fade=SmoothStep(0,1,InverseLerp(0,3,a))*SmoothStep(0,1,InverseLerp(0,3,duration-a));
            float glow=1;
            Vector3 toward=eye.position-t.position;
            var facing=toward.sqrMagnitude>.01f ? Quaternion.LookRotation(toward) : t.rotation;
            switch(sign)
            {
                case OceanSign.Brood:
                {
                    float phase=a/duration;
                    Vector3 lateral=reflectionOffset;
                    t.position=startPoint+((fright/10) switch
                    {
                        0=>lateral*Lerp(-14,14,phase)+Vector3.up*Sin(a),
                        1=>Vector3.up*Lerp(-9,12,phase)-course*(6*Sin(PI*phase)),
                        2=>lateral*(5*Cos(a))+Vector3.up*(3*Sin(a))-course*(6*phase),
                        3=>-course*(8*SmoothStep(0,1,InverseLerp(.44f,.6f,phase))),
                        _=>lateral*Sin(a*.48f)*4-course*Min(7,a*.68f)
                    });
                    t.position=new Vector3(t.position.x,Max(Seafloor.Height(t.position)+4,t.position.y),t.position.z);
                    if(t.position.y>-4){EndSign();return;}
                    t.rotation=facing*Quaternion.Euler(0,0,9*Sin(a*.61f));
                    if(fright/10==4)fade*=1-SmoothStep(0,1,InverseLerp(.956f,.998f,Vector3.Dot(eye.forward,-toward.normalized)));
                    glow=.68f+.28f*Cos(a*2.3f);
                    break;
                }
                case OceanSign.Reflection:
                    if(!wet && !surfaced) {surfaced=true;duration=Min(duration,a+10);}
                    apparition.Mirror(doubleOf,surfaced);
                    if(!surfaced)
                    {
                        var target=(doubleOf ? doubleOf.transform.position : local.Body.position)+reflectionOffset;
                        target.y=Min(target.y,-2.4f);
                        t.position=Vector3.Lerp(t.position,target,1-Exp(-dt*3));
                    }
                    t.rotation=Quaternion.Slerp(t.rotation,surfaced ? facing : doubleOf ? doubleOf.transform.rotation : facing,dt*3);
                    break;
                case OceanSign.EmptySuit:
                    apparition.Mirror(local.Visuals,true);
                    if(toward.sqrMagnitude<9*9 || a>9)looked=true;
                    if(looked)t.rotation=Quaternion.Slerp(t.rotation,Quaternion.LookRotation(Bearing(toward)+Vector3.up*.001f),dt*.52f);
                    break;
                case OceanSign.Keel:
                    t.SetPositionAndRotation(startPoint+course*(a*.72f),Quaternion.LookRotation(course));
                    break;
                case OceanSign.Wake:
                    t.SetPositionAndRotation(startPoint+course*(2*a),Quaternion.LookRotation(course));
                    break;
                case OceanSign.Iris:
                    t.rotation=facing;
                    glow=SmoothStep(0,1,InverseLerp(2,8,a))*InverseLerp(0,3,duration-a);
                    break;
                case OceanSign.Arch:
                case OceanSign.Crag:
                    float lift=SmoothStep(0,1,InverseLerp(8,duration-2,a));
                    t.position=startPoint+Vector3.up*(lift*(sign==OceanSign.Arch?4:11));
                    t.rotation=Quaternion.LookRotation(-course)*Quaternion.Euler(lift*18,lift*27,0);
                    break;
                case OceanSign.Unnamed:
                    t.position=startPoint+course*(Sin(a*.22f)*5);
                    t.rotation=Quaternion.Euler(a*2,a*1.7f,a*.61f);
                    glow=.45f+.27f*Sin(a*.73f);
                    break;
                default:
                    t.rotation=facing;
                    t.position=startPoint+Vector3.up*Sin(a*.58f)*.64f-course*(a*.18f);
                    if(sign==OceanSign.Watcher)
                    {
                        float beam=Vector3.Dot(eye.forward,-toward.normalized);
                        bool lit=p.Optic>=3 && p.OpticOn && beam>.81f;
                        turnAway=MoveTowards(turnAway,lit?1:0,dt*1.6f);
                        if(lit && !looked) {looked=true;reactionAt=a;}
                        glow=Lerp(.16f,1,turnAway);
                        if(looked)t.position+=course*((a-reactionAt)*.62f);
                    }
                    if(sign==OceanSign.Veil && (!p.OpticOn || p.Optic>=0))fade=0;
                    break;
            }
            float clearance=sign switch
            {
                OceanSign.Arch or OceanSign.Crag or OceanSign.Keel or OceanSign.Wake or OceanSign.Unnamed => 14f,
                OceanSign.Reflection or OceanSign.EmptySuit => 1.75f,
                _ => 5f
            };
            if (Boats.DivingBell.Intersects(t.position,clearance)) { EndSign(); return; }
            float distance=toward.magnitude;
            if(distance>74 || a>=duration){EndSign();return;}
            if(p.Expedition.sonar>=2 && sign is OceanSign.Crag or OceanSign.Iris or OceanSign.Wake && a>2)
                p.StrangeEcho="SONAR    /    Return exceeds scale";
            else if(p.Expedition.sonar>0 && Vector3.Dot(eye.forward,toward.normalized)>.51f && distance<14)
            {
                if(echoUntil==0)echoUntil=Time.time+2.6f;
                if(Time.time<echoUntil)p.StrangeEcho="MOTION    /    Behind you";
            }
            apparition.Draw(clock,fade*InverseLerp(1.4f,3.2f,distance),glow);
        }

        void EndSign()
        {
            apparition.Dispose();
            apparition=null;
            doubleOf=null;
            sign=OceanSign.None;
            nextSign=Time.time+quietSeconds*Between(.86f,1.85f);
        }
    }
}

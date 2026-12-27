using UnityEngine;
using System.Collections.Generic;
using BelowTheSurface.Boats;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        Vector3 schoolCenter;
        float shoalRisk, nextSchoolCheck;
        [SerializeField,Range(.5f,1)] float guardThreshold=.61f;
        [SerializeField,Range(6,24)] float patrolSeconds=14;

        internal static float ExposureRisk(bool lamp,float speed,bool suction) =>
            Mathf.Clamp01((lamp?.27f:0)+(suction?.52f:0)+.4f*Mathf.InverseLerp(.95f,4,speed));

        bool RockCover(Vector3 eye)
        {
            if(OceanRenderer.Active.UnderArch(eye))return true;
            if(!Physics.Raycast(eye,Vector3.up,out var hit,4.8f,BoatTestPlayer.EnvironmentMask,
                QueryTriggerInteraction.Ignore))return false;
            foreach(var m in landmarks.Values)
                if(m.court==null && hit.transform.IsChildOf(m.root.transform))return true;
            return false;
        }

        bool GuardShoal()
        {
            if(!OceanRenderer.Active || Time.time<nextSchoolCheck)return false;
            nextSchoolCheck=Time.time+5;
            float best=0;
            int target=0;
            foreach(var pair in peers)
            {
                var d=pair.Value.Diver;
                if(!InOpenWater(d) || d.zone>=0 || !CanHunt(d,Hunter.Blacktip))continue;
                float risk=school.RichShoal(d.Profile,d.Motor.View.position,out var center);
                if(risk<guardThreshold || risk<=best)continue;
                target=pair.Key;
                schoolCenter=center;
                best=risk;
            }
            if(target==0 || Random.value>Mathf.Lerp(.36f,.94f,Mathf.InverseLerp(guardThreshold,1,best)))return false;
            var eye=peers[target].Diver.Motor.View;
            Vector3 away=Vector3.ProjectOnPlane(schoolCenter-eye.position,Vector3.up).normalized;
            if(away.sqrMagnitude<.1f)away=Vector3.forward;
            var spot=schoolCenter+away*7+Vector3.up*1.7f;
            spot.y=Mathf.Max(spot.y,Seafloor.Height(spot)+2);
            if(spot.y>=OceanRenderer.Active.Settings.waterLevel-3 || school.Obstructed(eye,spot-eye.position) ||
                DivingBell.Intersects(spot,3))return false;
            dive.target=target;
            turn=Random.value<.5f?-1:1;
            flank=away;
            StartPredator(Hunter.Blacktip,eye,spot);
            dive.phase=Hunt.Guard;
            shoalRisk=best;
            phaseUntil=Time.time+patrolSeconds;
            return true;
        }

        void BeginShoalChase(Vector3 eye)
        {
            dive.phase=Hunt.Circle;
            pursuitStart=eye;
            escapeAxis=(eye-dive.shark).normalized;
            flank=-escapeAxis;
            phaseUntil=Time.time+Mathf.Lerp(1.5f,.62f,shoalRisk);
        }

        void PatrolShoal(float dt)
        {
            if(Time.time>=phaseUntil || !peers.TryGetValue(dive.target,out var peer) || !Diving(peer.Diver) ||
                peer.Diver.zone>=0 || (peer.Diver.Motor.View.position-schoolCenter).sqrMagnitude>22*22)
            {
                Retreat(dive.direction);
                return;
            }
            flank=Quaternion.AngleAxis(turn*32*dt,Vector3.up)*flank;
            var path=schoolCenter+flank*6+Vector3.up-dive.shark;
            dive.direction=Vector3.RotateTowards(dive.direction,path.normalized,2.25f*dt,0);
            dive.shark+=dive.direction*3.75f*dt;
            if(Time.time<nextSightCheck)return;
            nextSightCheck=Time.time+.24f;
            var d=peer.Diver;
            if(!InOpenWater(d))return;
            var view=d.Motor.View;
            float radius=Mathf.Lerp(6,12,shoalRisk)*d.Profile.DetectionFactor;
            if((view.position-dive.shark).sqrMagnitude<radius*radius && !school.Obstructed(view,dive.shark-view.position))
                BeginShoalChase(view.position);
        }

        const int HarvestAction=-5, HoardAction=-6;
        [Header("Mermaid courts")]
        [SerializeField,Min(1)] float sentryHealth=64;
        [SerializeField,Range(1,40)] float sentryDamage=18;
        [SerializeField,Range(1,3)] float sentryWarning=1.35f;
        internal const int GuardCount=6;
        [System.Serializable]
        internal sealed class CourtOrder
        {
            public string key;
            public float[] health;
            public float start=-100;
            public int attacker;
            public Vector3 target,origin;
            public float HP(int index)=>health[index];
            public int Remaining
            {
                get
                {
                    int count=0;
                    foreach(float hp in health)if(hp>0)count++;
                    return count;
                }
            }
            public bool Cleared=>Remaining==0;
        }

        // Only strikes and wounds travel over the wire. Both peers animate on ocean time.
        sealed class CourtWatch
        {
            internal CourtOrder order;
            internal int revision;
            internal float check,heard=-100;
            internal bool hit;
            internal readonly SirenVisual[] actors=new SirenVisual[GuardCount];
            internal float nextHint;
            internal string hint;
        }

        readonly Dictionary<string,CourtWatch> courts=new();
        readonly Stack<SirenVisual> idleSentries=new();
        GameObject treasure;
        int courtRevision;

        void PrepareReef(Landmark mark,bool castle)
        {
            var site=mark.site;
            mark.court=null;
            if(castle)
            {
                if(!courts.TryGetValue(mark.key,out mark.court))
                {
                    float hp=site.entry.id=="sanctum"?sentryHealth*1.45f:sentryHealth;
                    var order=new CourtOrder {key=mark.key,health=new float[GuardCount]};
                    System.Array.Fill(order.health,hp);
                    courts[mark.key]=mark.court=new CourtWatch { revision=++courtRevision,order=order };
                }
            }
            mark.herbKey=mark.key+".herb";
            mark.shade=site.loot<.5f;
            if(mark.herb && mark.herb.name.StartsWith("Shadebud")!=mark.shade)
            {
                mark.herb.SetActive(false);
                Destroy(mark.herb);
                mark.herb=null;
            }
            if(!mark.herb) mark.herb=MermaidCourt.Create(mark.shade?"Shadebud":"Airleaf",mark.root.transform);
            var p=site.position+site.rotation*(Vector3.right*(castle ? 21.8f : site.Radius+.55f));
            p.y=Seafloor.Height(p);
            mark.herb.transform.position=p;
        }

        void ReceiveCourt(CourtOrder order)
        {
            if(order==null || string.IsNullOrEmpty(order.key) || order.key.Length>120 ||
                order.health==null || order.health.Length!=GuardCount || (uint)order.attacker>=GuardCount ||
                !float.IsFinite(order.start+order.target.sqrMagnitude+order.origin.sqrMagnitude))return;
            foreach(float hp in order.health)if(!float.IsFinite(hp) || hp<0)return;
            if(!courts.TryGetValue(order.key,out var watch))courts[order.key]=watch=new CourtWatch();
            watch.order=order;
            watch.nextHint=0;
        }

        void ReleaseSentries(CourtWatch w)
        {
            void Release(ref SirenVisual actor)
            {
                if(actor==null)return;
                actor.root.gameObject.SetActive(false);
                if(idleSentries.Count<GuardCount)idleSentries.Push(actor);
                else actor.Dispose();
                actor=null;
            }
            for(int i=0;i<GuardCount;i++)Release(ref w.actors[i]);
        }

        void DisposeReef()
        {
            if(pearlLustre)Destroy(pearlLustre);
            if(courtMist)Destroy(courtMist);
            foreach(var w in courts.Values)ReleaseSentries(w);
            while(idleSentries.TryPop(out var actor))actor.Dispose();
            courts.Clear();
        }

        static int GuardFloor(int side) => side < 2 ? 0 : side < 4 ? 2 : 1;

        static string CourtRoute(Seafloor.Site site,Transform view,int targetFloor,Vector3 target,string label)
        {
            Vector3 relative=Quaternion.Inverse(site.rotation)*(view.position-site.position);
            int floor=Mathf.Clamp(Mathf.FloorToInt(relative.y/MermaidCourt.FloorHeight),0,2);
            if(floor==targetFloor || Mathf.Max(Mathf.Abs(relative.x),Mathf.Abs(relative.z))>12)
                return label+"  "+Bearing(view,target);

            // The shafts alternate axes. Give directions one opening at a time.
            int landing=Mathf.Min(floor,targetFloor);
            Vector3 hatch=landing==0 ? Vector3.right*(relative.x<0 ? -8 : 8) :
                Vector3.forward*(relative.z<0 ? -6.12f : 6.12f);
            hatch.y=(landing+1)*MermaidCourt.FloorHeight + (floor<targetFloor ? 1.2f : -1.2f);
            return (floor<targetFloor ? "Swim up" : "Swim down")+" through gold rim  "+
                Bearing(view,site.position+site.rotation*hatch);
        }

        Vector3 SentryPoint(Landmark mark,int side,float now,out Vector3 facing)
        {
            var site=mark.site;
            var order=mark.court.order;
            // Gate court, upper vault and middle galleries each have two patrols.
            bool gate=side<2;
            var outward=side switch {
                0 or 2 => Vector3.back, 1 or 3 => Vector3.forward, 4 => Vector3.left, _ => Vector3.right };
            var across=Vector3.Cross(Vector3.up,outward);
            float t=now*.69f+site.loot*6.28f+side*2.17f;
            float radius=gate?14.42f:side<4?6.13f:8f;
            float level=GuardFloor(side)*MermaidCourt.FloorHeight;
            var offset=outward*(radius+.42f*Mathf.Cos(t))+
                across*((gate?1.81f:1.19f)*Mathf.Sin(t))+Vector3.up*(level+2.11f+.38f*Mathf.Sin(t*2));
            var patrol=site.position+site.rotation*offset;
            facing=site.rotation*(outward+across*(.61f*Mathf.Cos(t))+Vector3.up*(.16f*Mathf.Cos(t*2)));
            float age=now-order.start;
            if(side!=order.attacker || age<0 || age>sentryWarning+2.15f)return patrol;
            var aim=order.target-order.origin;
            if(aim.sqrMagnitude>.01f)facing=aim.normalized;
            if(age<sentryWarning)return order.origin+Vector3.up*(.28f*Mathf.Sin(age*Mathf.PI/sentryWarning));
            float rush=age-sentryWarning;
            if(rush<.64f)return Vector3.Lerp(order.origin,order.target,Mathf.SmoothStep(0,1,rush/.64f));
            // Retrace the clear lunge before resuming the patrol, even at a doorway.
            if(rush<1.52f)return Vector3.Lerp(order.target,order.origin,Mathf.SmoothStep(0,1,(rush-.64f)/.88f));
            return Vector3.Lerp(order.origin,patrol,Mathf.SmoothStep(0,1,(rush-1.52f)/.63f));
        }

        void SimulateReef()
        {
            var ocean=OceanRenderer.Active;
            if(!ocean || !ocean.HasFloor)return;
            float now=ocean.WaveTime;
            foreach(var pair in peers)
            {
                var d=pair.Value.Diver;
                if(Diving(d) && d.Profile.Expedition.airDose && d.Profile.UseDose(false))
                    Tell(pair.Key,$"Second wind  ·  +{d.Profile.AirRestorePercent}% air");
            }
            foreach(var mark in landmarks.Values)
            {
                var w=mark.court;
                if(w==null || w.order.Cleared)continue;
                var order=w.order;
                float age=now-order.start;
                if(!w.hit && age>=sentryWarning+.58f)
                {
                    w.hit=true;
                    if(age<sentryWarning+1 && order.HP(order.attacker)>0)
                        foreach(var pair in peers)
                        {
                            var d=pair.Value.Diver;
                            var eye=d.Motor.View;
                            if(!Diving(d) || Protected(d) || DivingBell.Sheltered(eye.position) ||
                                (eye.position-order.target).sqrMagnitude>1.65f*1.65f ||
                                !mark.seal.Open(d.Profile,mark.key) || school.Obstructed(eye,order.origin-eye.position))continue;
                            d.Health.ApplyDamage(sentryDamage);
                        }
                }
                if(age<sentryWarning+2.4f || now<w.check)continue;
                w.check=now+.22f;
                float best=9*9;
                int side=-1;
                Vector3 origin=default, target=default;
                foreach(var pair in peers)
                {
                    var d=pair.Value.Diver;
                    var eye=d.Motor.View;
                    if(!Diving(d) || Protected(d) || (eye.position-mark.site.position).sqrMagnitude>26*26 ||
                        DivingBell.Sheltered(eye.position) || d.Profile.Surveyed(mark.key) || !mark.seal.Open(d.Profile,mark.key))continue;
                    for(int s=0;s<GuardCount;s++)
                    {
                        if(order.HP(s)<=0)continue;
                        var p=SentryPoint(mark,s,now,out _);
                        float sq=(eye.position-p).sqrMagnitude;
                        if(sq>=best || school.Obstructed(eye,p-eye.position))continue;
                        var toEye=eye.position-p;
                        if(Physics.SphereCast(p,.41f,toEye.normalized,out _,toEye.magnitude,
                            BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore))continue;
                        side=s; best=sq; origin=p; target=eye.position;
                    }
                }
                if(side<0)continue;
                order.attacker=side;
                order.origin=origin;
                order.target=target;
                order.start=now;
                w.hit=false;
                w.revision=++courtRevision;
            }
        }

        bool HitSentry(Diver d,float damage,System.Func<Vector3,float,bool> reachable)
        {
            if(!OceanRenderer.Active)return false;
            foreach(var mark in landmarks.Values)
            {
                var w=mark.court;
                if(w==null || w.order.Cleared || !mark.seal.Open(d.Profile,mark.key))continue;
                var order=w.order;
                for(int side=0;side<GuardCount;side++)
                {
                    if(order.HP(side)<=0)continue;
                    var p=SentryPoint(mark,side,OceanRenderer.Active.WaveTime,out var face);
                    if(!reachable(p,.91f) && !reachable(p-face.normalized,.64f))continue;
                    float hp=Mathf.Max(0,order.HP(side)-damage);
                    order.health[side]=hp;
                    w.nextHint=0;
                    w.revision=++courtRevision;
                    CombatNotice(d,order.Cleared?"You won! Open the chest at the top":
                        hp>0?$"Mermaid guard  ·  {hp:0} HP":$"Mermaid defeated  ·  {order.Remaining} left");
                    return true;
                }
            }
            return false;
        }

        float nextBearing;
        string treasureHint;

        void DisplayReef()
        {
            local.Interaction.ReefHint=null;
            var ocean=OceanRenderer.Active;
            if(!ocean || !ocean.HasFloor)return;
            var view=local.Motor.View;
            float now=ocean.WaveTime;
            bool wet=Diving(local);
            string hint=null;
            foreach(var mark in landmarks.Values)
            {
                var w=mark.court;
                if(w==null)continue;
                float dist=(mark.site.position-view.position).sqrMagnitude;
                var order=w.order;
                if(wet && dist<52*52)DrawCourtMist(mark);
                if(dist>38*38) { ReleaseSentries(w); continue; }
                if(mark.seal.gates.activeSelf)
                {
                    ReleaseSentries(w);
                    if(wet)hint=SealHint(mark,view);
                    continue;
                }
                if(order.Cleared)
                {
                    ReleaseSentries(w);
                    if(wet && dist<26*26 && !local.Profile.Surveyed(mark.key))
                    {
                        if(Time.time>=w.nextHint || w.hint==null)
                        {
                            w.nextHint=Time.time+.24f;
                            w.hint=CourtRoute(mark.site,view,2,mark.site.Point(0),"Treasury chest");
                        }
                        hint=w.hint;
                    }
                    continue;
                }
                float nearest=float.MaxValue;
                Vector3 marker=default;
                int nearestFloor=0;
                float age=now-order.start;
                bool warning=age>=0 && age<sentryWarning+.6f && order.HP(order.attacker)>0;
                for(int s=0;s<GuardCount;s++)
                {
                    ref var actor=ref w.actors[s];
                    if(order.HP(s)<=0) { if(actor!=null)actor.root.gameObject.SetActive(false); continue; }
                    Vector3 p=SentryPoint(mark,s,now,out var facing);
                    float distance=Vector3.Distance(p,view.position);
                    float score=distance+Mathf.Abs(p.y-view.position.y);
                    if(score<nearest){nearest=score;marker=p;nearestFloor=GuardFloor(s);}
                    if(distance>18)
                    {
                        if(actor!=null && actor.root.gameObject.activeSelf)actor.root.gameObject.SetActive(false);
                        continue;
                    }
                    if(actor==null)actor=idleSentries.TryPop(out var reuse)?reuse:new SirenVisual(transform);
                    actor.Pose(p,facing,distance,Mathf.InverseLerp(18,13,distance),warning && s==order.attacker,false);
                }
                if(!wet || dist>26*26 || local.Profile.Surveyed(mark.key))continue;
                if(warning && w.heard!=order.start)
                {
                    w.heard=order.start;
                    DiveAudio.Play("VeilCry",.42f,order.origin);
                }
                if(Time.time>=w.nextHint || w.hint==null)
                {
                    w.nextHint=Time.time+.24f;
                    w.hint=$"Mermaids left  {order.Remaining}/{GuardCount}  ·  "+
                        CourtRoute(mark.site,view,nearestFloor,marker,
                            nearestFloor==0?"Gate court":nearestFloor==1?"Middle gallery":"Upper vault");
                }
                hint=warning && (view.position-order.target).sqrMagnitude<6.25f ? "Mermaid strike  ·  Dodge sideways!" : w.hint;
            }
            var e=local.Profile.Expedition;
            bool chart=local.Profile.ChartActive(ocean.FloorSeed);
            bool show=chart && (view.position-e.chartPoint).sqrMagnitude<38*38;
            if(show)
            {
                if(!treasure)treasure=MermaidCourt.Create("Hoard",transform);
                treasure.transform.position=e.chartPoint;
                treasure.transform.localScale=Vector3.one*1.24f;
            }
            if(treasure && treasure.activeSelf!=show)treasure.SetActive(show);
            if(wet && chart && hint==null)
            {
                if(Time.time>=nextBearing || treasureHint==null)
                {
                    nextBearing=Time.time+.2f;
                    treasureHint="[J] Map  ·  Treasure  "+Bearing(view,e.chartPoint);
                }
                hint=treasureHint;
            }
            else treasureHint=null;
            if(wet)local.Interaction.ReefHint=hint;
        }

        Landmark HerbTarget(Diver d)
        {
            foreach(var mark in landmarks.Values)
            {
                if(!mark.herb || (mark.herb.transform.position-d.Motor.View.position).sqrMagnitude>16 ||
                    d.Profile.Surveyed(mark.herbKey))continue;
                var at=mark.herb.transform.position+Vector3.up*.46f;
                if(CanSalvage(d,at,2.7f,.8f) && !school.Obstructed(d.Motor.View,at-d.Motor.View.position))return mark;
            }
            return null;
        }

        bool AtHoard(Diver d)
        {
            if(!OceanRenderer.Active || !d.Profile.ChartActive(OceanRenderer.Active.FloorSeed))return false;
            var p=d.Profile.Expedition.chartPoint+Vector3.up*.53f;
            return CanSalvage(d,p,3,.77f) && !school.Obstructed(d.Motor.View,p-d.Motor.View.position);
        }

        internal static Vector3? ChartDestination(Seafloor.Site site,float limit)
        {
            var ocean=OceanRenderer.Active;
            for(int i=0;i<48;i++)
            {
                float a=site.rank*6.28f+i*2.4f;
                var p=site.position+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*(MermaidCourt.Skirt+i%6*4);
                p.y=Seafloor.Height(p);
                if(!float.IsFinite(p.y) || ocean.Settings.waterLevel-p.y>limit-.5f ||
                    Seafloor.Reserved(ocean,p.x,p.z,0,2) || ocean.ReefAt(p,1,out _) ||
                    DivingBell.Intersects(p,1.5f) || DeepWater.ClearStone(p+Vector3.up,1)!=p+Vector3.up)continue;
                bool flat=true;
                for(int j=0;j<8;j++)
                {
                    var edge=p+Quaternion.Euler(0,45*j,0)*Vector3.right;
                    if(Mathf.Abs(Seafloor.Height(edge)-p.y)>.22f)flat=false;
                }
                if(flat && !Physics.CheckBox(p+Vector3.up*.64f,new Vector3(.92f,.6f,.72f),
                    Quaternion.identity,BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore))return p;
            }
            return null;
        }
    }
}

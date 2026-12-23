using System;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using BelowTheSurface.Boats;
using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        const byte Hidden=253, Hiding=254, Pursued=255;
        const float LoseTrack=1.25f, TakeTime=.48f;
        const float Territory=36f;
        sealed class Watch
        {
            internal GuardianPose pose;
            internal Diver prey;
            internal float until,searchUntil;
            internal Vector3 search, strikeOrigin;
            internal GuardianPatrol pilot;
            internal bool awake;
        }

        LegendGrounds[] grounds;
        Watch[] watches;
        LegendArt legendArt;
        int legendSeed;
        float legendHudAt,legendPulseAt;
        long? seenRelics;
        byte lastAlarm, lastStrike;
        int lastLair=-1;
        Vector3[] forest;
        Vector2Int forestCell;
        bool InitGrounds()
        {
            var sea=OceanRenderer.Active;
            if(!sea || !sea.HasFloor) return false;
            if(grounds!=null && legendSeed==sea.FloorSeed) return true;
            legendSeed=sea.FloorSeed;
            forest=null;
            seenRelics=null;
            grounds=new LegendGrounds[LegendHunt.All.Length];
            watches=new Watch[grounds.Length];
            for(int i=0;i<grounds.Length;i++)
            {
                var site=grounds[i]=new LegendGrounds(sea,LegendHunt.All[i]);
                var w=watches[i]=new Watch {pilot=new GuardianPatrol(site)};
                w.pose=w.pilot.Spawn();
            }
            sea.HuntingGrounds=grounds;
            return true;
        }

        static int Visiting => LegendHunt.All.Length;
        float visitEnd;
        byte VisitingKind => grounds!=null && grounds.Length>Visiting ? (byte)(1+(int)grounds[Visiting].hunt.kind) : (byte)0;

        void SetVisitor(byte kind, Vector3 center)
        {
            if(kind>Visiting || !InitGrounds())return;
            if(VisitingKind==kind && (kind==0 || grounds[Visiting].center==center))return;
            // Resize our own list only. The seafloor retains its original permanent sites.
            Array.Resize(ref grounds,Visiting+(kind==0?0:1));
            Array.Resize(ref watches,grounds.Length);
            if(kind==0)return;
            var site=grounds[Visiting]=new LegendGrounds(LegendHunt.All[kind-1],center);
            var watch=watches[Visiting]=new Watch {pilot=new GuardianPatrol(site),awake=true};
            watch.pose=watch.pilot.Spawn();
        }

        GuardianPose[] GuardianSnapshot()
        {
            int n=0;
            if(watches!=null) foreach(var w in watches) if(w.awake)n++;
            if(n==0)return Array.Empty<GuardianPose>();
            var poses=new GuardianPose[n];
            int i=0;
            foreach(var w in watches)if(w.awake)
            {
                poses[i]=w.pose;
                if(watches.Length>Visiting && w==watches[Visiting])poses[i].index=(byte)Visiting;
                i++;
            }
            return poses;
        }

        void BlendGuardians(WorldState older,WorldState newer,float t)
        {
            if(!InitGrounds())return;
            SetVisitor(newer.visitor,newer.visitCenter);
            foreach(var w in watches)w.awake=false;
            if(newer.guardians==null)return;
            foreach(var next in newer.guardians)
            {
                if(next.index>=watches.Length)continue;
                var w=watches[next.index];
                w.awake=true;
                w.pose=next;
                if(next.index==Visiting)
                {
                    w.pose.index=(byte)(newer.visitor-1);
                    if(older==null || older.visitor!=newer.visitor || older.visitCenter!=newer.visitCenter)continue;
                }
                if(older?.guardians==null) continue;
                foreach(var prev in older.guardians)
                {
                    if(prev.index!=next.index)continue;
                    w.pose.position=Vector3.Lerp(prev.position,next.position,t);
                    w.pose.forward=Vector3.Slerp(prev.forward,next.forward,t);
                    break;
                }
            }
        }

        int LairAt(Vector3 eye,float radius)
        {
            int nearest=-1;
            float best=radius*radius;
            for(int i=0;i<grounds.Length;i++)
            {
                float sq=(grounds[i].center-eye).sqrMagnitude;
                if(sq<best){nearest=i;best=sq;}
            }
            return nearest;
        }

        void SimulateLegends()
        {
            if(!InitGrounds())return;
            if(VisitingKind!=0 && Time.time>=visitEnd)SetVisitor(0,default);
            foreach(var w in watches)w.awake=false;
            foreach(var peer in peers.Values)
            {
                var d=peer.Diver;
                if(d==null)continue;
                var eye=d.Motor.View.position;
                int zone=LairAt(eye,62);
                if(zone>=0)watches[zone].awake=true;
                bool wet=Diving(d) && !d.Motor.Pulling && !d.Motor.Carried && !DivingBell.Sheltered(eye);
                int inside=wet ? LairAt(eye,Territory) : -1;
                if(inside==0 && OceanRenderer.Active.Settings.waterLevel-eye.y<10)inside=-1;
                bool covered=false;
                if(wet)
                {
                    var cell=LegendGrounds.CellOf(eye);
                    if(d.kelpSeed!=legendSeed || d.kelpCell!=cell)
                    {
                        d.kelpSeed=legendSeed;
                        d.kelpCell=cell;
                        d.kelpPoint=LegendGrounds.Grove(OceanRenderer.Active,cell);
                    }
                    covered=InCanopy(inside,eye,d.kelpPoint,d.concealed);
                }
                d.Motor.LegendFlow=wet && !covered ? Undertow(eye) : Vector3.zero;
                Sense(d,inside,covered,Time.deltaTime);
            }
            for(int i=0;i<watches.Length;i++)
            {
                if(watches[i].awake)AdvanceGuardian(i,Time.time,Time.deltaTime);
                else { watches[i].prey=null; watches[i].pose.phase=0; }
            }
        }

        Vector3 Undertow(Vector3 eye)
        {
            Vector3 delta=grounds[(int)Legend.Twins].vortex-eye;
            if(VisitingKind==(int)Legend.Twins+1 && (grounds[Visiting].vortex-eye).sqrMagnitude<delta.sqrMagnitude)
                delta=grounds[Visiting].vortex-eye;
            if(delta.sqrMagnitude>49)return Vector3.zero;
            return (delta.normalized*1.45f+Vector3.Cross(delta.normalized,Vector3.up)*1.7f)*Clamp01(1-delta.magnitude/7);
        }

        // Match the upright canopy. Briefly keep cover at its edges so a
        // swimming stroke or a small correction from the host won't expose you.
        bool InKelp(int zone,Vector3 eye,Vector3 grove) => InCanopy(zone,eye,grove,false);
        bool InCanopy(int zone,Vector3 eye,Vector3 grove,bool alreadyHidden)
        {
            float r=LegendGrounds.ShelterRadius+(alreadyHidden?.38f:0);
            bool Inside(Vector3 p)
            {
                var delta=eye-p;
                return Abs(delta.y)<r && delta.x*delta.x+delta.z*delta.z<r*r;
            }
            if(zone>=0) foreach(var p in grounds[zone].shelters)
                if(Inside(p))return true;
            return Inside(grove);
        }

        void Sense(Diver d,int zone,bool cover,float dt)
        {
            if(zone!=d.zone || zone<0)
            {
                d.zone=zone;
                d.grace=d.unseenFor=d.suspicion=d.claimTime=d.hiddenTime=0;
                d.claim=-1;
            }
            d.concealed=cover;
            d.alarm=cover ? Hidden : (byte)0;
            if(zone<0)return;
            var site=grounds[zone];
            var h=site.hunt;
            var eye=d.Motor.View;
            if(cover)
            {
                if(d.hiddenTime==0 && d.suspicion>=1)
                {
                    // Search where the diver disappeared. Never follow them through cover.
                    var guard=watches[zone];
                    guard.search=d.lastSeen;
                    guard.searchUntil=Time.time+2.9f;
                }
                d.hiddenTime+=dt;
                if(d.suspicion>=1 && d.hiddenTime<LoseTrack)
                {
                    d.claimTime=0;
                    d.alarm=Hiding;
                    return;
                }
                d.suspicion=d.unseenFor=0;
                d.grace=.8f;
                GatherRelic(d,site,dt);
                return;
            }
            d.hiddenTime=0;
            var g=watches[zone].pose;
            Vector3 offset=eye.position-g.position;
            float dist=offset.magnitude;
            bool lit=d.Profile.OpticOn && d.Profile.Optic>0;
            float noise=Clamp01(d.Motor.Velocity.magnitude/4)*(1-Min(.6f,.09f*d.Profile.ActiveSilent));
            bool gaze=h.kind==Legend.Dreamer && Vector3.Dot(eye.forward,-offset.normalized)>.83f;
            bool whirl=h.kind==Legend.Twins && (site.vortex-eye.position).sqrMagnitude<13;
            bool heard=h.kind==Legend.Monk && (noise>.48f || lit);
            bool nearRelic=d.claimTime>0;
            bool signal=whirl || dist<h.range*(lit?1.62f:1.37f) && (gaze || heard || nearRelic ||
                noise>.67f || dist<h.reach+4.6f ||
                Vector3.Dot(g.forward,offset.normalized)>(h.kind==Legend.Twins ? -.62f : -.12f));
            bool visible=whirl || ((signal || d.suspicion>=1) && !school.Obstructed(eye,-offset));
            d.grace=Max(0,d.grace-dt);
            if(visible)
            {
                d.lastSeen=eye.position;
                d.unseenFor=0;
            }
            else d.unseenFor+=dt;
            if(d.suspicion>=1 && d.unseenFor>2.4f)d.suspicion=.4f;
            if(d.suspicion<1)
            {
                float gain=whirl || gaze ? 2.45f : 1.14f+.62f*noise+(lit?.58f:0)+(dist<h.reach+2?.76f:0);
                if(signal && visible && d.grace<=0)
                    d.suspicion=Min(1,d.suspicion+dt/h.notice*gain);
                else d.suspicion=Max(0,d.suspicion-dt*.34f);
            }
            d.alarm=d.suspicion>=1 ? Pursued : (byte)RoundToInt(d.suspicion*252);
            GatherRelic(d,site,dt);
        }

        void GatherRelic(Diver d,LegendGrounds site,float dt)
        {
            var h=site.hunt;
            var eye=d.Motor.View;
            if(d.zone==Visiting || d.alarm==Pursued || d.Motor.Struggling || !d.Profile.CanHunt(h))
            {
                d.claimTime=0;
                return;
            }
            int slot=site.Closest(d.Profile.Relics,eye.position);
            if(slot!=d.claim){d.claim=slot;d.claimTime=0;}
            if(slot<0)return;
            Vector3 prize=site.prizes[slot];
            if((prize-eye.position).sqrMagnitude>LegendGrounds.Grab*LegendGrounds.Grab ||
                !d.Profile.CanReach(prize) || school.Obstructed(eye,prize-eye.position))
            { d.claimTime=0;return; }
            d.claimTime+=dt;
            if(d.claimTime<TakeTime)return;
            d.claimTime=0;
            if(d.Profile.Recover(h,slot))
            {
                var watch=watches[(int)h.kind];
                watch.search=prize;
                watch.searchUntil=Time.time+4.8f;
                d.suspicion=Max(.56f,d.suspicion);
            }
        }

        void AdvanceGuardian(int index,float now,float dt)
        {
            var site=grounds[index];
            var h=site.hunt;
            var w=watches[index];
            ref var g=ref w.pose;
            // Commit to the marked diver during the tell. A nearby teammate can't
            // inherit the hit, and hiding even at the last moment evades it.
            if(g.phase==2)
            {
                if(now<w.until)
                {
                    w.pilot.Step(ref g,g.position+g.forward,dt);
                    return;
                }
                var victim=w.prey;
                if(victim!=null && victim.Motor && victim.zone==index && victim.alarm==Pursued &&
                    Diving(victim) && !Protected(victim) && !DivingBell.Sheltered(victim.Motor.View.position))
                {
                    var view=victim.Motor.View;
                    // Measure from the start of the windup. Recoil deliberately moves
                    // the jaws backwards and must not make a stationary target miss.
                    var delta=view.position-w.strikeOrigin;
                    float aim=Vector3.Dot(delta.normalized,g.forward);
                    bool fire=h.kind==Legend.Leviathan && delta.magnitude<10 && aim>.87f;
                    bool bite=delta.magnitude<h.reach+1.2f && (delta.sqrMagnitude<1 || aim>.67f);
                    bool vortex=h.kind==Legend.Twins && (view.position-site.vortex).sqrMagnitude<10;
                    if(vortex || ((fire || bite) && !school.Obstructed(view,g.position-view.position)))
                        victim.Health.ApplyDamage(Round(victim.Health.MaximumHealth*(fire?.46f:.63f)));
                }
                g.phase=3;
                w.until=now+3.2f;
                w.prey=null;
            }
            if(g.phase==3 && now>=w.until)g.phase=0;
            Diver target=null;
            float best=float.PositiveInfinity;
            if(g.phase!=3)foreach(var peer in peers.Values)
            {
                var d=peer.Diver;
                if(d.zone!=index || d.alarm!=Pursued)continue;
                float sq=(d.Motor.View.position-g.position).sqrMagnitude;
                if(sq<best){best=sq;target=d;}
            }
            Vector3? goal=null;
            if(target!=null)
            {
                // One coordinated flight at the start of pursuit warns divers
                // even when the guardian is obscured by the reef.
                if(g.phase!=1)school.ScatterFrom(g.position,15,Vector3.zero);
                g.phase=1;
                var point=target.unseenFor>0 ? target.lastSeen : target.Motor.View.position;
                goal=point;
                bool fire=h.kind==Legend.Leviathan && best<90;
                bool vortex=h.kind==Legend.Twins && (point-site.vortex).sqrMagnitude<9;
                bool faces=best<1 || Vector3.Dot(g.forward,(point-g.position).normalized)>=.92f;
                float commit=h.reach+1.05f;
                if(vortex || (target.unseenFor==0 && faces && (best<commit*commit || fire)))
                {
                    g.phase=2;
                    w.strikeOrigin=g.position;
                    w.prey=target;
                    w.until=now+(fire?1.13f:.86f);
                }
            }
            else if(g.phase!=3)
            {
                g.phase=0;
                if(now<w.searchUntil && (w.search-g.position).sqrMagnitude>8)goal=w.search;
                else foreach(var peer in peers.Values)
                {
                    var d=peer.Diver;
                    if(d.zone!=index || d.concealed || d.suspicion<.32f || d.unseenFor>.7f)continue;
                    goal=d.lastSeen;
                    break;
                }
            }
            w.pilot.Step(ref g,goal,dt);
        }

        void DisplayLegends()
        {
            if(!InitGrounds() || !local.Inventory.HUD)return;
            var profile=local.Profile;
            var sea=OceanRenderer.Active;
            var view=local.Motor.View;
            Vector3 eye=view.position;
            float clock=TideClock;
            if(school.Replica)local.Motor.LegendFlow=Diving(local) && !DivingBell.Sheltered(eye) &&
                local.alarm!=Hiding && local.alarm!=Hidden ? Undertow(eye) : Vector3.zero;
            legendArt??=new LegendArt();
            var cell=LegendGrounds.CellOf(eye);
            if(forest==null || cell!=forestCell)
            {
                forest??=new Vector3[9];
                forestCell=cell;
                int n=0;
                for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++)
                    forest[n++]=LegendGrounds.Grove(sea,cell+new Vector2Int(x,z));
            }
            foreach(var p in forest)legendArt.Kelp(p,eye,clock);
            int near=LairAt(eye,62);
            if(sea.NearbyReef(eye) is LegendGrounds terrain)legendArt.Territory(terrain,eye,clock);
            var quest=profile.RelicHunt;
            if(near>=0)
            {
                var site=grounds[near];
                var w=watches[near];
                if(w.awake)legendArt.Guardian(w.pose,site,eye,clock);
                foreach(var p in site.shelters)legendArt.Kelp(p,eye,clock);
                if(near!=Visiting && profile.CanHunt(site.hunt))
                    for(int j=0;j<site.prizes.Length;j++)
                        if((profile.Relics&site.hunt.Bit(j))==0)legendArt.Relic(site.prizes[j],eye,clock,j);
            }
            bool exposed=near>=0 && Diving(local) && !local.Health.IsDead && !DivingBell.Sheltered(eye)
                && (near!=0 || sea.Settings.waterLevel-eye.y>=10);
            float fear=0;
            profile.guardianShock=Max(0,profile.guardianShock-2.8f*Time.deltaTime);
            if(exposed && watches[near].awake)
            {
                var threat=watches[near].pose;
                float close=InverseLerp(31,4,(threat.position-eye).magnitude);
                fear=local.alarm==Hidden?.09f:local.alarm==Hiding?.52f:local.alarm==Pursued?
                    (threat.phase==2?1:.66f+.22f*close):close*.41f+.31f*local.alarm/252f;
                if(threat.phase==2 && local.alarm==Pursued)profile.guardianShock=Max(profile.guardianShock,.24f);
            }
            profile.guardianFear=Lerp(profile.guardianFear,fear,1-Exp(-Time.deltaTime*(fear>profile.guardianFear?4.3f:1.35f)));
            if(Time.time<legendHudAt)return;
            legendHudAt=Time.time+.1f;
            byte alarm=local.alarm;
            if(school.Replica && seenRelics.HasValue && (profile.Relics & ~seenRelics.Value)!=0)
                DiveAudio.Play("Bell",.53f);
            int lair=exposed ? LairAt(eye,Territory) : -1;
            if(lair!=lastLair)
            {
                lastLair=lair;
                lastStrike=0;
                if(lair>=0)DiveAudio.Play(lair switch
                {
                    (int)Legend.Monk=>"VeilSong", (int)Legend.Dreamer=>"DeadChannel",
                    (int)Legend.Twins=>"VeilCry", (int)Legend.Kraken=>"KeelKnock",
                    _=>"Undertone"
                },.42f);
            }
            if(lair>=0)
            {
                var pose=watches[lair].pose;
                if(pose.phase==2 && lastStrike!=2)DiveAudio.Play("KeelKnock",.61f,pose.position);
                if(pose.phase==3 && lastStrike==2)
                {
                    DiveAudio.Play("JawClap",.78f,pose.position);
                    if(alarm!=Hidden && alarm!=Hiding)profile.guardianShock=InverseLerp(14,3,(eye-pose.position).magnitude);
                }
                lastStrike=pose.phase;
            }
            seenRelics=profile.Relics;
            if(alarm!=lastAlarm)
            {
                if(alarm==Pursued)DiveAudio.Play(near==(int)Legend.Dreamer?"VeilCry":"AnglerCall",.68f);
                if(alarm==Hiding && near>=0)
                    DiveAudio.Play("OtherBreath",.52f,Vector3.MoveTowards(eye,watches[near].pose.position,4));
                if(alarm==Hidden)DiveAudio.Play("Undertone",.28f);
            }
            lastAlarm=alarm;
            if((alarm==Pursued || alarm is >90 and <Hidden) && Time.time>=legendPulseAt)
            {
                legendPulseAt=Time.time+(alarm==Pursued?.45f:.9f);
                DiveAudio.Play("Pulse",alarm==Pursued?.39f:.22f);
            }
            bool inside=lair>=0;
            var active=inside ? grounds[near].hunt : quest;
            bool collecting=near!=Visiting && profile.CanHunt(active);
            string title=null,guide=null;
            if(!local.Health.IsDead && (inside || collecting || alarm==Hidden))
            {
                if(alarm==Hidden || alarm==Hiding)
                {
                    title=alarm==Hidden?"HIDDEN":"LOSING THE TRAIL";
                    guide=alarm==Hidden ? "Blue kelp  ·  Safe to slip away" : "Stay in the blue kelp";
                }
                else if(inside && alarm==Pursued)
                {
                    title=watches[near].pose.phase==2 ? "STRIKE  ·  DODGE NOW" : active.name+"  ·  SPOTTED";
                    guide="Hide in blue kelp  ·  "+Bearing(view,LegendGrounds.Refuge(sea,grounds[near],eye));
                }
                else if(inside || collecting)
                {
                    var site=grounds[(int)active.kind];
                    title=inside ? active.name : active.Territory;
                    if(near!=Visiting && (active==quest || collecting))title+=$"  ·  {active.relic} {active.Count(profile.Relics)}/{active.required}";
                    if(inside && alarm>65)guide="Being watched  ·  "+active.warning;
                    else if(!collecting)guide=near!=Visiting && active==quest?"Relics complete  ·  Return to upgrades":active.warning;
                    else if(inside)
                    {
                        int slot=site.Closest(profile.Relics,eye);
                        guide=slot<0?"Return to upgrades":(site.prizes[slot]-eye).sqrMagnitude<=LegendGrounds.Grab*LegendGrounds.Grab ?
                            "Stay close to recover" : "Gold relic  ·  "+Bearing(view,site.prizes[slot]);
                    }
                    else
                    {
                        var delta=site.center-eye;
                        var flat=new Vector3(delta.x,0,delta.z);
                        bool atLimit=profile.Boat && profile.Boat.WinchLock==BoatPrefab.SuitLock;
                        guide=flat.magnitude>70 && delta.z>55 && !Diving(local) && !atLimit ?
                            $"Sail forward  ·  {delta.z:0} m to hunting grounds" :
                            $"Dive to {sea.Settings.waterLevel-site.center.y:0} m  ·  "+Bearing(view,site.center);
                    }
                }
            }
            local.Inventory.HUD.ShowHunt(title,guide,alarm);
        }

        static string Bearing(Transform view,Vector3 point)
        {
            Vector3 v=point-view.position;
            float yaw=Atan2(v.x,v.z)*Rad2Deg;
            float turn=DeltaAngle(view.eulerAngles.y,yaw);
            string bearing=Abs(turn)>145?"behind":turn>17?"right":turn< -17?"left":"ahead";
            if(v.x*v.x+v.z*v.z<4)bearing="here";
            if(Abs(v.y)>2)bearing+=v.y>0?" / up":" / down";
            return $"{v.magnitude:0} m {bearing}";
        }
    }
}

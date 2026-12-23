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
        const float LoseTrack=1.65f, TakeTime=.48f;
        const float Territory=36f;
        sealed class Watch
        {
            internal GuardianPose pose;
            internal Diver prey;
            internal float until;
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

        GuardianPose[] GuardianSnapshot()
        {
            int n=0;
            if(watches!=null) foreach(var w in watches) if(w.awake)n++;
            if(n==0)return Array.Empty<GuardianPose>();
            var poses=new GuardianPose[n];
            int i=0;
            foreach(var w in watches)if(w.awake)poses[i++]=w.pose;
            return poses;
        }

        void BlendGuardians(WorldState older,WorldState newer,float t)
        {
            if(!InitGrounds())return;
            foreach(var w in watches)w.awake=false;
            if(newer.guardians==null)return;
            foreach(var next in newer.guardians)
            {
                if(next.index>=watches.Length)continue;
                var w=watches[next.index];
                w.awake=true;
                w.pose=next;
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
            for(int i=0;i<grounds.Length;i++)
                if((grounds[i].center-eye).sqrMagnitude<radius*radius)return i;
            return -1;
        }

        void SimulateLegends()
        {
            if(!InitGrounds())return;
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
                    covered=InKelp(inside,eye,d.kelpPoint);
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
            if(delta.sqrMagnitude>49)return Vector3.zero;
            return (delta.normalized*1.45f+Vector3.Cross(delta.normalized,Vector3.up)*1.7f)*Clamp01(1-delta.magnitude/7);
        }

        bool InKelp(int zone,Vector3 eye,Vector3 grove)
        {
            const float r=LegendGrounds.ShelterRadius;
            if(zone>=0) foreach(var p in grounds[zone].shelters)
                if((eye-p).sqrMagnitude<=r*r)return true;
            // Groves stay well within their own cells.
            return (grove-eye).sqrMagnitude<=r*r;
        }

        void Sense(Diver d,int zone,bool cover,float dt)
        {
            if(zone!=d.zone || zone<0)
            {
                d.zone=zone;
                d.suspicion=d.claimTime=d.hiddenTime=0;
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
                d.hiddenTime+=dt;
                if(d.suspicion>=1 && d.hiddenTime<LoseTrack)
                {
                    d.claimTime=0;
                    d.alarm=Hiding;
                    return;
                }
                d.suspicion=0;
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
            bool seen=dist<h.range*(lit?1.13f:1) && (gaze || heard || dist<h.reach+2 ||
                Vector3.Dot(g.forward,offset.normalized)>(h.kind==Legend.Twins ? -.52f : .17f));
            if(d.suspicion<1)
            {
                if(whirl || (seen && !school.Obstructed(eye,-offset)))
                    d.suspicion=Min(1,d.suspicion+dt/h.notice*(whirl || gaze ? 2.25f :
                        (.61f+.42f*noise+(lit?.32f:0))*(dist<h.reach?1.65f:1)));
                else d.suspicion=Max(0,d.suspicion-dt*.52f);
            }
            d.alarm=d.suspicion>=1 ? Pursued : (byte)RoundToInt(d.suspicion*252);
            GatherRelic(d,site,dt);
        }

        void GatherRelic(Diver d,LegendGrounds site,float dt)
        {
            var h=site.hunt;
            var eye=d.Motor.View;
            if(d.alarm==Pursued || d.Motor.Struggling || !d.Profile.CanHunt(h))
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
            d.Profile.Recover(h,slot);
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
                    var delta=view.position-g.position;
                    bool fire=h.kind==Legend.Leviathan && delta.magnitude<10 && Vector3.Dot(delta.normalized,g.forward)>.87f;
                    bool vortex=h.kind==Legend.Twins && (view.position-site.vortex).sqrMagnitude<10;
                    if(vortex || ((fire || delta.magnitude<h.reach+1.2f) && !school.Obstructed(view,-delta)))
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
                g.phase=1;
                var point=target.Motor.View.position;
                goal=point;
                bool fire=h.kind==Legend.Leviathan && best<81;
                bool vortex=h.kind==Legend.Twins && (point-site.vortex).sqrMagnitude<9;
                bool faces=best<.001f || Vector3.Dot(g.forward,(point-g.position).normalized)>=.92f;
                if(vortex || (faces && (best<h.reach*h.reach || fire)))
                {
                    g.phase=2;
                    w.prey=target;
                    w.until=now+(fire?1.38f:1.05f);
                }
            }
            else if(g.phase!=3)g.phase=0;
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
                if(profile.CanHunt(site.hunt))
                    for(int j=0;j<site.prizes.Length;j++)
                        if((profile.Relics&site.hunt.Bit(j))==0)legendArt.Relic(site.prizes[j],eye,clock,j);
            }
            if(Time.time<legendHudAt)return;
            legendHudAt=Time.time+.1f;
            byte alarm=local.alarm;
            if(school.Replica && seenRelics.HasValue && (profile.Relics & ~seenRelics.Value)!=0)
                DiveAudio.Play("Bell",.53f);
            int lair=Diving(local) ? LairAt(eye,Territory) : -1;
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
                if(pose.phase==3 && lastStrike==2)DiveAudio.Play("JawClap",.78f,pose.position);
                lastStrike=pose.phase;
            }
            seenRelics=profile.Relics;
            if(alarm!=lastAlarm)
            {
                if(alarm==Pursued)DiveAudio.Play(near==(int)Legend.Dreamer?"VeilCry":"AnglerCall",.68f);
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
            bool collecting=profile.CanHunt(active);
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
                    if(active==quest || collecting)title+=$"  ·  {active.relic} {active.Count(profile.Relics)}/{active.required}";
                    if(inside && alarm>65)guide="Being watched  ·  "+active.warning;
                    else if(!collecting)guide=active==quest?"Relics complete  ·  Return to upgrades":active.warning;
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
                        guide=flat.magnitude>70 && delta.z>55 && !Diving(local) ?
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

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
            internal float until,searchUntil,wounds,defeatedUntil;
            internal Vector3 search,source,aim,touch,velocity;
            internal float ready,started,drawBack,lastTrack;
            internal GuardianAttack rig;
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
            ClearAttacks();
            legendSeed=sea.FloorSeed;
            forest=null;
            seenRelics=null;
            grounds=new LegendGrounds[LegendHunt.All.Length];
            watches=new Watch[grounds.Length];
            for(int i=0;i<grounds.Length;i++)
            {
                var site=grounds[i]=new LegendGrounds(sea,LegendHunt.All[i]);
                var w=watches[i]=new Watch {rig=GuardianAttack.For(site.hunt.kind),pilot=new GuardianPatrol(site)};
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
            if(watches.Length>Visiting)CancelAttack(watches[Visiting]);
            Array.Resize(ref grounds,Visiting+(kind==0?0:1));
            Array.Resize(ref watches,grounds.Length);
            if(kind==0)return;
            var site=grounds[Visiting]=new LegendGrounds(LegendHunt.All[kind-1],center);
            var watch=watches[Visiting]=new Watch {rig=GuardianAttack.For(site.hunt.kind),pilot=new GuardianPatrol(site),awake=true};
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
                    if(prev.phase==next.phase)w.pose.progress=Lerp(prev.progress,next.progress,t);
                    if(GuardianAttack.Active(prev.phase) && GuardianAttack.Active(next.phase))
                        w.pose.grip=Vector3.Lerp(prev.grip,next.grip,t);
                    w.pose.position=Vector3.Lerp(prev.position,next.position,t);
                    w.pose.forward=Vector3.Slerp(prev.forward,next.forward,t);
                    break;
                }
            }
        }

        int LairAt(Vector3 eye,float radius,bool permanentOnly=false)
        {
            int nearest=-1;
            float best=radius*radius;
            int count=permanentOnly ? Visiting : grounds.Length;
            for(int i=0;i<count;i++)
            {
                float sq=(grounds[i].center-eye).sqrMagnitude;
                if(sq<best){nearest=i;best=sq;}
            }
            return nearest;
        }

        // Other guardians may pursue above their territories. Megalodon permits an upward retreat.
        // The downward approach and relic pickup remain dangerous.
        bool AboveLair(int index,Vector3 eye)
        {
            if(index<0 || index>=grounds.Length)return false;
            var delta=eye-grounds[index].center;
            return delta.y>0 && delta.x*delta.x+delta.z*delta.z<Territory*Territory;
        }

        int HuntZone(Diver d,Vector3 eye)
        {
            // Leave the Megalodon's hunt zone on a genuine ascent away from its relic bed.
            // A descending diver is still subject to the original territory and pursuit rules.
            int meg=(int)Legend.Megalodon;
            if(AboveLair(meg,eye) && eye.y-grounds[meg].center.y>=8f &&
                d.Motor.Velocity.y>.35f && (d.zone==meg || d.zone<0 && LairAt(eye,Territory)==meg))
                return -1;
            if(d.suspicion>=1 && AboveLair(d.zone,eye))return d.zone;
            int zone=LairAt(eye,Territory);
            return zone==0 && OceanRenderer.Active.Settings.waterLevel-eye.y<10 ? -1 : zone;
        }

        int PursuingLair(Vector3 eye)
        {
            if(local.alarm!=Pursued && local.alarm!=Hiding)return -1;
            // Replicas receive the alarm and guardian poses, not the host's diver zone.
            int known=school.Replica ? lastLair : local.zone;
            if(AboveLair(known,eye) && watches[known].awake)return known;
            for(int i=0;i<watches.Length;i++)
                if(watches[i].awake && AboveLair(i,eye))return i;
            return -1;
        }

        void SimulateLegends()
        {
            if(!InitGrounds())return;
            if(VisitingKind!=0 && Time.time>=visitEnd)SetVisitor(0,default);
            // Let an elevated guardian swim home even if the last diver surfaces
            // outside the usual 62 m simulation radius.
            for(int i=0;i<watches.Length;i++)
            {
                var w=watches[i];
                w.awake=w.awake && w.defeatedUntil<=0 && w.pose.position.y>grounds[i].center.y+Territory*.5f;
            }
            foreach(var peer in peers.Values)
            {
                var d=peer.Diver;
                if(d==null)continue;
                var eye=d.Motor.View.position;
                bool wet=Diving(d) && !d.Motor.Pulling && !d.Motor.Carried && !DivingBell.Sheltered(eye);
                int inside=wet ? HuntZone(d,eye) : -1;
                int zone=inside>=0 ? inside : LairAt(eye,62);
                if(zone>=0)
                {
                    var watch=watches[zone];
                    // Do not respawn a guardian on top of the crew recovering its relics.
                    if(watch.defeatedUntil>0 && (eye-watch.pose.position).sqrMagnitude<18*18)
                        watch.defeatedUntil=Max(watch.defeatedUntil,Time.time+2);
                    if(Time.time>=watch.defeatedUntil)
                    {
                        watch.defeatedUntil=0;
                        watch.awake=true;
                    }
                }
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
                    if(Time.time>=d.coverCheck)
                    {
                        d.coverCheck=Time.time+.15f;
                        d.underRock=RockCover(eye);
                    }
                    covered=InCanopy(inside,eye,d.kelpPoint,d.concealed) || d.underRock;
                    if(covered && dive.hunter==Hunter.Blacktip && peers.TryGetValue(dive.target,out var hunted) && hunted==peer &&
                        dive.phase is Hunt.Guard or Hunt.Circle or Hunt.Warn)
                    {
                        if(Time.time>=d.noiseCheck)
                        {
                            d.noiseCheck=Time.time+1.25f;
                            if(UnityEngine.Random.value<ExposureRisk(Shining(d),d.Motor.Velocity.magnitude,
                                d.Interaction && d.Interaction.SuctionNoise))
                                d.flushedUntil=Time.time+2.8f;
                        }
                        if(Time.time<d.flushedUntil)covered=false;
                    }
                }
                d.Motor.LegendFlow=wet && !covered ? Undertow(eye) : Vector3.zero;
                if(d.Motor.InGuardianAttack) { d.claimTime=0; d.Motor.LegendFlow=Vector3.zero; }
                else Sense(d,inside,covered,Time.deltaTime);
            }
            for(int i=0;i<watches.Length;i++)
            {
                if(watches[i].awake)AdvanceGuardian(i,Time.time,Time.deltaTime);
                else CancelAttack(watches[i]);
            }
        }

        Vector3 Undertow(Vector3 eye)
        {
            Vector3 delta=grounds[(int)Legend.Twins].vortex-eye;
            var twins=watches[(int)Legend.Twins];
            if (Time.time<twins.defeatedUntil || school.Replica && !twins.awake) delta=Vector3.up*100;
            if(VisitingKind==(int)Legend.Twins+1 && Time.time>=watches[Visiting].defeatedUntil && (!school.Replica || watches[Visiting].awake) && (grounds[Visiting].vortex-eye).sqrMagnitude<delta.sqrMagnitude)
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
            // A pursuer can follow the diver above its own territory. A visiting
            // guardian can even cross a permanent hunt. Neither owns the pickup.
            ObserveGuardian(d,zone,cover,dt);
            if(zone<0 || d.Health.IsDead || d.Motor.Struggling || d.Motor.MenuOpen)
            {
                d.claimTime=0;
                return;
            }
            int nearby=LairAt(d.Motor.View.position,Territory,permanentOnly:true);
            if(nearby<0){d.claimTime=0;return;}
            GatherRelic(d,grounds[nearby],dt);
        }

        bool Pacified(Diver d,int index) => index>=0 && index<Visiting && d?.Profile!=null && d.Profile.GuardianPacified(grounds[index].hunt);

        void ObserveGuardian(Diver d,int zone,bool cover,float dt)
        {
            if(zone!=d.zone || zone<0)
            {
                d.zone=zone;
                d.grace=d.unseenFor=d.suspicion=d.hiddenTime=0;
            }
            d.concealed=cover;
            d.alarm=cover && !Pacified(d,zone) ? Hidden : (byte)0;
            if(zone<0)return;
            var site=grounds[zone];
            if (Pacified(d,zone) || Time.time < watches[zone].defeatedUntil)
            {
                d.suspicion=d.hiddenTime=0;
                return;
            }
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
                    d.alarm=Hiding;
                    return;
                }
                d.suspicion=d.unseenFor=0;
                d.grace=.8f;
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
            bool megalodon=h.kind==Legend.Megalodon;
            float facing=Vector3.Dot(g.forward,offset.normalized);
            bool signal=whirl || dist<h.range*(lit?1.62f:1.37f) && (gaze || heard || nearRelic ||
                noise>.67f || dist<h.reach+4.6f ||
                Vector3.Dot(g.forward,offset.normalized)>(h.kind==Legend.Twins ? -.62f : -.12f));
            if(megalodon)
            {
                // Sight has a frontal cone, not a sphere around the whole shark.
                // An obvious drop from above or collision with its head can still alert it.
                bool dropping=d.Motor.Velocity.y<-.8f && offset.y>0 && dist<h.reach+5f;
                bool inFront=facing>.2f;
                float range=h.range*(lit?1.42f:1.12f);
                signal=dist<range && (inFront || dropping || dist<1.2f);
            }
            bool visible=whirl || ((signal || !megalodon && d.suspicion>=1) && !school.Obstructed(eye,-offset));
            d.grace=Max(0,d.grace-dt);
            if(visible)
            {
                d.lastSeen=eye.position;
                d.unseenFor=0;
            }
            else d.unseenFor+=dt;
            if(d.suspicion>=1 && d.unseenFor>(megalodon?1.4f:2.4f))d.suspicion=.4f;
            if(d.suspicion<1)
            {
                float gain=whirl || gaze ? 2.45f : 1.14f+.62f*noise+(lit?.58f:0)+(dist<h.reach+2?.76f:0);
                if(signal && visible && d.grace<=0)
                {
                    var rig=watches[zone].rig;
                    bool close=rig && dist<=rig.reach &&
                        (dist<=4 || Vector3.Dot(g.forward,offset.normalized)>=.45f);
                    // An exposed diver in striking range should get the warning
                    // promptly, even when hovering silently in front of the face.
                    float rate=close ? Max(megalodon?2.4f:3.4f,gain/h.notice) : 1.35f*gain/h.notice;
                    if(megalodon && !close)rate*=.72f;
                    d.suspicion=Min(1,d.suspicion+dt*(d.Profile.trial?1.48f:1f)*rate);
                }
                else d.suspicion=Max(0,d.suspicion-dt*(megalodon?.60f:.34f));
            }
            d.alarm=d.suspicion>=1 ? Pursued : (byte)RoundToInt(d.suspicion*252);
        }

        void GatherRelic(Diver d,LegendGrounds site,float dt)
        {
            var h=site.hunt;
            var eye=d.Motor.View;
            if(!d.Profile.CanHunt(h))
            {
                d.claimTime=0;
                return;
            }
            int slot=site.Closest(d.Profile.HuntBits(h),eye.position);
            if(slot<0){d.claimTime=0;return;}
            // Hold progress belongs to this diver's exact socket, independent
            // of which guardian is currently watching or searching for them.
            int socket=(int)h.kind*5+slot;
            if(socket!=d.claim){d.claim=socket;d.claimTime=0;}
            Vector3 prize=site.prizes[slot];
            if((prize-eye.position).sqrMagnitude>LegendGrounds.Grab*LegendGrounds.Grab ||
                !d.Profile.CanReach(prize) || school.Obstructed(eye,prize-eye.position))
            { d.claimTime=0;return; }
            d.claimTime+=dt;
            if(d.claimTime<TakeTime)return;
            d.claimTime=0;
            if(d.Profile.trial && d.Profile.trialHunt==h ? TakeSeal(d,h,slot) : d.Profile.Recover(h,slot))
            {
                var watch=watches[(int)h.kind];
                watch.search=prize;
                watch.searchUntil=Time.time+4.8f;
                d.suspicion=Max(.56f,d.suspicion);
            }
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
            // Visibility follows the animal. Relics and kelp stay at the hunt site.
            for(int i=0;i<watches.Length;i++)
            {
                var w=watches[i];
                if(w.awake)
                    legendArt.Guardian(w.pose,grounds[i],eye,clock,w.rig);
            }
            if(sea.NearbyReef(eye) is LegendGrounds terrain)legendArt.Territory(terrain,eye,clock);
            if(near>=0)
                foreach(var p in grounds[near].shelters)legendArt.Kelp(p,eye,clock);
            int lootSite=near==Visiting ? LairAt(eye,62,permanentOnly:true) : near;
            bool hasLoot=lootSite>=0 && profile.CanHunt(grounds[lootSite].hunt);
            if(hasLoot)
            {
                var site=grounds[lootSite];
                for(int j=0;j<site.prizes.Length;j++)
                    if((profile.HuntBits(site.hunt)&site.hunt.Bit(j))==0)legendArt.Relic(site.prizes[j],eye,clock,j,site.hunt.kind);
            }
            int pursuit=PursuingLair(eye);
            if(pursuit>=0)near=pursuit;
            bool exposed=near>=0 && !Pacified(local,near) && Diving(local) && !local.Health.IsDead && !DivingBell.Sheltered(eye)
                && (pursuit>=0 || near!=0 || sea.Settings.waterLevel-eye.y>=10);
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
            int lair=exposed && watches[near].awake ? (pursuit>=0 ? pursuit : LairAt(eye,Territory)) : -1;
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
                var rig=watches[lair].rig;
                if(rig && lastStrike!=pose.phase)
                {
                    var at=pose.position;
                    if(pose.phase==GuardianAttack.Telegraph)DiveAudio.Play(rig.call,rig.volume,at);
                    if(pose.phase==GuardianAttack.Lunge)DiveAudio.Play("AnglerRush",rig.volume*.67f,at);
                    if(pose.phase==GuardianAttack.Grab)DiveAudio.Play(rig.catchSound,rig.volume,pose.grip);
                    if(pose.phase==GuardianAttack.Thrash && local.Motor.InGuardianAttack)
                        DiveAudio.Play(rig.stress,rig.volume*.73f);
                    if(pose.phase==GuardianAttack.Throw)DiveAudio.Play(rig.impact,rig.volume,pose.grip);
                }
                lastStrike=pose.phase;
            }
            seenRelics=profile.Relics;
            if(alarm!=lastAlarm)
            {
                if(alarm==Pursued)DiveAudio.Play(near==(int)Legend.Dreamer?"VeilCry":"Undertone",.68f);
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
            var active=inside ? grounds[lair].hunt : null;
            profile.EvadingGuardian=inside && alarm==Pursued;
            profile.LosingGuardian=alarm==Hiding;
            profile.InCover=alarm==Hidden;
            // Only the introductory hunt gives away the location of a hiding place.
            profile.EscapePoint=profile.EvadingGuardian && active.TeachesCover &&
                active==profile.RelicHunt && profile.HuntHints
                ? LegendGrounds.Refuge(sea,grounds[lair],eye) : null;

            // The side card owns navigation. Keep the threat meter for danger,
            // concealment, visiting guardians and optional hunts in older saves.
            string title=null,guide=null;
            if(!local.Health.IsDead && (inside || alarm==Hidden || alarm==Hiding))
            {
                if(alarm==Hidden || alarm==Hiding)
                {
                    title=alarm==Hidden?"HIDDEN":"LOSING THE TRAIL";
                    guide=alarm==Hidden ? "Stay still! Turn off lights and vacuum" : "Stay hidden";
                }
                else if(profile.EvadingGuardian)
                {
                    var watch=watches[lair];
                    var attack=watch.pose;
                    bool warning=attack.phase==GuardianAttack.Telegraph && attack.victim==(school.Replica ? myId : 1);
                    bool liningUp=warning && watch.rig && attack.progress*watch.rig.warning<watch.rig.tracking;
                    title=warning ? (liningUp ? active.name+"  ·  LINING UP" : "STRIKE  ·  DODGE NOW") :
                        active.name+(attack.phase==GuardianAttack.Recover ? "  ·  RECOVERING" : "  ·  SPOTTED");
                    guide=warning && !liningUp ? "Swim sideways" :
                        profile.EscapePoint is Vector3 refuge ? "Blue kelp  ·  "+Bearing(view,refuge) :
                        hasLoot ? "Hide or risk a pickup" : "Hide now";
                }
                else
                {
                    title=active.name;
                    guide=alarm>65 ? "Being watched  ·  "+active.warning : active.warning;
                    if(lair==Visiting)guide="Visiting guardian  ·  "+active.warning;
                }
            }
            if(title==null && SeenDive is { hunter:Hunter.Blacktip, phase:Hunt.Guard or Hunt.Circle } shark &&
                IsPrey(shark) && Diving(local) && !local.Health.IsDead)
            {
                title=shark.phase==Hunt.Guard?"GUARDED SHOAL":"SHARK CLOSING IN";
                guide="Hide in kelp or a cave  ·  Slow down, lights and vacuum off";
            }
            if(local.Motor.InGuardianAttack)
            {
                bool cast=local.Motor.BitePose.phase==GuardianAttack.Throw;
                title=cast ? "Released" : "Caught";
                guide=cast ? "Getting back up" : "Brace for the throw";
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

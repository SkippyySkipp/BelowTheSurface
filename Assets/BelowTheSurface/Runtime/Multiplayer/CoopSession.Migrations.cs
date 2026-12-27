using System.Collections.Generic;
using BelowTheSurface.Ocean;
using UnityEngine;
using Species = BelowTheSurface.Ocean.ColossusCatalog.Species;
using Random = UnityEngine.Random;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        private ColossusCatalog migrations;
        private Migration migration;
        private ColossusVisual giant;
        private readonly Dictionary<string,float> returns = new();
        private readonly Dictionary<int,int> watching = new();
        private float checkMigration=32, observeAt, restAfterMigration;
        private int migrationSeat;

        readonly MidnightShoal lanternRun=new();
        int lastPass=int.MinValue;
        float nextPass,lookAtRun;
        Migration Passage=>school.Replica?world?.migration??default:migration;
        string MidnightForecast()
        {
            if(Passage.id==MidnightShoal.Id)return "Under way   /   Watch for a trail of lights off the deck.";
            float day=MidnightShoal.Day(OceanRenderer.Active);
            if(MidnightShoal.Window(day) && lastPass!=Mathf.RoundToInt(day))return "Midnight tide   /   Set sail and watch the water.";
            return "Near midnight, lantern jellies rise behind a school of rare fish.";
        }

        bool NightPass(float now)
        {
            if(migration.id==MidnightShoal.Id)
            {
                float t=(now-migration.start)/MidnightShoal.Duration;
                if(t>=1)
                {
                    migration=default;
                    restAfterMigration=checkMigration=now+migrations.rest;
                    return true;
                }
                var at=MidnightShoal.Water(migration,t);
                school.FollowReef(at,MidnightShoal.Heading(migration,t),true);
                if(now<lookAtRun)return true;
                lookAtRun=now+.3f;
                foreach(var pair in peers)
                {
                    var d=pair.Value.Diver;
                    if(d.Health.IsDead || d.Profile.AtHarbor || d.Profile.Harbor.sawMidnight)continue;
                    var eye=d.Motor.View;
                    bool Sight(Vector3 target)=>Aimed(eye,target,22,.72f) && !school.Obstructed(eye,target-eye.position);
                    if(!Sight(at))
                    {
                        if(d.Vitals.HeadUnderwater || MidnightShoal.LightAt(at,t)<.37f)continue;
                        var glint=at;
                        glint.y=WaterHeightSampler.Sample(at).height;
                        if(!Sight(glint))continue;
                    }
                    d.Profile.Harbor.sawMidnight=true;
                    d.Profile.SaveHarbor();
                    nextHarbor=0;
                    Tell(pair.Key,"Midnight Migration logged   ·   Watch for rare fish among the lanterns.",null);
                }
                return true;
            }
            if(Race || !string.IsNullOrEmpty(migration.id) || tide.serial!=0 || now<nextPass || OceanRenderer.Gale)return false;
            nextPass=now+3;
            var sea=OceanRenderer.Active;
            float day=MidnightShoal.Day(sea);
            if(!MidnightShoal.Window(day) || lastPass==Mathf.RoundToInt(day) || Wreck==null ||
                !peers.TryGetValue(1,out var host) || host.Diver.Profile.AtHarbor)return false;
            var boat=host.Diver.Profile.Boat;
            if(!boat || !MidnightShoal.Plot(boat.transform.position,Wreck,now,out var route))return false;
            migration=route;
            lastPass=Mathf.RoundToInt(day);
            school.ReefSchool(MidnightShoal.Water(route,0),MidnightShoal.Heading(route,0),3,now+MidnightShoal.Duration,true);
            return true;
        }

        private void SimulateMigration()
        {
            if (!migrations) migrations=ColossusCatalog.Load();
            if (!migrations || !BiomeCatalog.Current || !OceanRenderer.Active) return;
            float now=Time.time;
            if(AtWatch || NightPass(now))return;
            if (!string.IsNullOrEmpty(migration.id))
            {
                var s=migrations.Find(migration.id);
                float t=(now-migration.start)/s.duration;
                if (t>=1)
                {
                    migration=default;
                    watching.Clear();
                    restAfterMigration=checkMigration=now+migrations.rest;
                    return;
                }
                var point=migration.Point(s,t);
                if (s.companions>0) school.FollowReef(point,migration.Facing(s,t));
                if (t>.11f && t<.89f && now>=observeAt)
                {
                    observeAt=now+.25f;
                    foreach (var pair in peers) Observe(pair.Key,pair.Value,s,point);
                }
                return;
            }
            if (tide.serial!=0 || now<checkMigration || peers.Count==0) return;
            checkMigration=now+migrations.interval;
            // Rotate who gets the next pass even when divers explore different layers.
            int seat=migrationSeat++%peers.Count;
            Diver lead=null;
            foreach(var pair in peers)
            {
                var candidate=pair.Value.Diver;
                if (!candidate.Vitals.HeadUnderwater || candidate.Health.IsDead) continue;
                if (lead==null || pair.Value.Seat==seat) lead=candidate;
            }
            if (lead==null) return;
            var species=migrations.entries;
            int first=Random.Range(0,species.Length);
            for(int k=0;k<species.Length;k++)
            {
                var s=species[(first+k)%species.Length];
                if (returns.TryGetValue(s.id,out float time) && now<time ||
                    !s.Eligible(lead.Vitals.DepthMeters) || Random.value>=s.probability) continue;
                if (StartMigration(migrations.Select(s),lead.Motor.View,now)) break;
            }
        }

        private bool StartMigration(Species s,Transform viewer,float now) => RouteMigration(s,viewer,now,false);

        private bool RouteMigration(Species s,Transform viewer,float now,bool manual)
        {
            Vector3 eye=viewer.position;
            float depth=OceanRenderer.Active.Settings.waterLevel-eye.y;
            if (!manual && !s.Eligible(depth)) return false;
            for(int attempt=0;attempt<7;attempt++)
            {
                float bearing=viewer.eulerAngles.y+Random.Range(33f,87f)*(attempt%2==0 ? 1:-1);
                var course=new Migration { id=s.id,start=now,bearing=bearing,curl=Random.value<.5f?1:-1,
                    center=eye+Quaternion.Euler(0,viewer.eulerAngles.y,0)*Vector3.forward*Mathf.Min(10,s.sightRange*.53f) };
                // Validate the detour against the bed before sharing the route.
                course.center=course.SafeCenter(s);
                if (!Seafloor.FitCourse(ref course,s,depth,manual)) continue;
                Vector3 entry=course.Point(s,0);
                bool exposed=false;
                foreach(var pair in peers)
                {
                    var view=pair.Value.Diver.Motor.View;
                    var offset=entry-view.position;
                    if (offset.magnitude<14+s.body.z*.5f ||
                        (offset.magnitude<55 && Vector3.Dot(offset.normalized,view.forward)>.48f))
                    { exposed=true; break; }
                }
                if (!manual && exposed) continue;
                migration=course;
                returns[s.Rig]=now+s.duration+s.cooldown;
                if (s.companions>0) school.ReefSchool(entry,course.Facing(s,0),s.companions,now+s.duration);
                return true;
            }
            return false;
        }

        private void Observe(int id, Peer peer, Species s, Vector3 point)
        {
            var d=peer.Diver;
            var eye=d.Motor.View;
            Vector3 delta=point-eye.position;
            if (d.Health.IsDead || !d.Vitals.HeadUnderwater || delta.magnitude>s.sightRange ||
                Vector3.Dot(eye.forward,delta.normalized)<.54f || d.Profile.HasSeen(s.id) || school.Obstructed(eye,delta))
            {
                watching.Remove(id);
                return;
            }
            watching.TryGetValue(id,out int ticks);
            watching[id]=ticks+1;
            float reward=tide.serial!=0 && tides.Find(tide.id).giant ? tides.Find(tide.id).reward : 1;
            if (ticks<(s.pattern>0 ? 4*(2+(s.pattern-1)%5) : 5) || !d.Profile.Sight(s,reward)) return;
            string message=$"{s.title}   +${Mathf.RoundToInt(s.reward*reward):N0}   ·   Journal";
            if (d==local) d.Interaction.ReceiveFeedback(message);
            else SendTo(id,new CoopState {type="feedback",feedback=message});
        }

        private void DisplayMigration()
        {
            var route=school.Replica ? world?.migration ?? default : migration;
            if(route.id!=MidnightShoal.Id)lanternRun.Dim();
            if (giant!=null && giant.species.id!=route.id) { giant.Dispose(); giant=null; }
            if (string.IsNullOrEmpty(route.id)) return;
            if(route.id==MidnightShoal.Id)
            {
                lanternRun.Draw(route,TideClock,local.Motor.View.position);
                return;
            }
            if (!migrations) migrations=ColossusCatalog.Load();
            var s=migrations.Find(route.id);
            if (s==null) return;
            var eye=local.Motor.View.position;
            float clock=school.Replica ? playback : Time.time;
            if (giant==null)
            {
                if ((eye-route.center).sqrMagnitude>Mathf.Pow(75+s.run,2)) return;
                giant=new ColossusVisual(s);
            }
            giant.Sample(route,clock,eye,local.Vitals.HeadUnderwater);
        }
    }
}

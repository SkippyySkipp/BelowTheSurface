using System.Collections.Generic;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        OceanEvents tides;
        OceanEvent tide;
        readonly Dictionary<string,float> tideCooldown=new();
        float nextTide, nextReading;
        int serial, lastPing;
        TideVisual tideArt;
        OceanEvent LocalTide => school.Replica ? world?.tide ?? default : tide;
        float TideClock => school.Replica ? playback : Time.time;

        void SimulateTides()
        {
            float now=Time.time;
            if(tide.serial!=0)
            {
                var effect=tides.Find(tide.id);
                bool flowing=tide.Active(now) && !ShouldEnd(tide,OceanRenderer.Active);
                if(effect.flow>0)
                    foreach(var peer in peers.Values)
                    {
                        var motor=peer.Diver.Motor;
                        motor.Current=flowing ? TidePush(tide,effect,now,peer.Diver) : Vector3.zero;
                    }
                if(flowing) return;
                tideCooldown[tide.id]=now+tides.Find(tide.id).cooldown;
                if(tide.id==Passages.Spiral && OceanRenderer.Active)OceanRenderer.Active.TrackEddy(default,null,now,now);
                tide=default;
                school.SetTide(default,null);
                nextTide=now+tides.rest;
            }
            if(AtWatch || now<nextTide || !BiomeCatalog.Current || !OceanRenderer.Active || !OceanRenderer.Active.HasFloor) return;
            nextTide=now+tides.interval;
            // One regional event at a time. Existing wildlife routes get right of way.
            if(!string.IsNullOrEmpty(migration.id) || OceanRenderer.Gale) return;
            Diver lead=null;
            int count=0;
            foreach(var pair in peers)
            {
                var d=pair.Value.Diver;
                if(Diving(d) && !d.Motor.Struggling && d.Profile.CanReach(d.Motor.View.position) &&
                    !Boats.DivingBell.Sheltered(d.Motor.View.position) && Random.Range(0,++count)==0)
                    lead=d;
            }
            if(lead==null) return;
            int offset=Random.Range(0,tides.passages.Length);
            for(int i=0;i<tides.passages.Length;i++)
            {
                var d=tides.passages[(offset+i)%tides.passages.Length];
                if(Random.value>=d.probability || tideCooldown.TryGetValue(d.id,out float wait) && now<wait)continue;
                if(BeginTide(d,lead,now))return;
            }
            int first=Random.Range(0,tides.entries.Length);
            for(int i=0;i<tides.entries.Length;i++)
            {
                var def=tides.entries[(i+first)%tides.entries.Length];
                if(Random.value>=def.probability || tideCooldown.TryGetValue(def.id,out float until) && now<until) continue;
                if(BeginTide(def,lead,now)) return;
            }
        }

        bool BeginTide(OceanEvents.Definition def,Diver lead,float now) => PlaceTide(def,lead,now,false);

        // Keep unrelated finds out of the survey lanes. The padded footprint
        // protects an entire orbit, including positions beyond the initial spawn.
        bool OverDiveSite(Vector3 spot,float travel)
        {
            var site=Wreck;
            if(site==null)return false;
            float span=13+travel;
            return (spot-site.origin).sqrMagnitude<span*span ||
                site.reef is {revision:>0} reef && reef.UnderReef(spot,4.5f+travel) ||
                site.gannet is {revision:>0} mine && mine.UnderTrack(spot,3+travel) ||
                site.morrow is {revision:>0} cut && cut.Within(spot,3+travel);
        }

        bool PlaceTide(OceanEvents.Definition def,Diver lead,float now,bool manual)
        {
            if(!NaturalPassage(def,lead))return false;
            var eye=lead.Motor.View;
            float sea=OceanRenderer.Active.Settings.waterLevel;
            var catalog=BiomeCatalog.Current;
            var biome=catalog.At(sea-eye.position.y);
            if(!manual && !def.Eligible(biome.title,lead.Profile.Level) || tide.serial!=0 || !string.IsNullOrEmpty(migration.id)) return false;
            if(!manual && def.nodes>0 && OverDiveSite(eye.position,1.5f))return false;
            float yaw=eye.eulerAngles.y+Random.Range(-45f,45f);
            var state=new OceanEvent{id=def.id,start=now,season=OceanRenderer.Active.Climate.season,seconds=def.duration,
                band=System.Array.IndexOf(catalog.levels,biome),yaw=yaw,sites=new Vector3[def.nodes]};
            state.center=eye.position+state.Course*Random.Range(6f,11f);
            if(Passages.Warned(def.id) && !OpenPatch(ref state,def,sea))return false;
            if(def.giant)
            {
                if(!migrations) migrations=ColossusCatalog.Load();
                if(!migrations || !manual && now<restAfterMigration) return false;
                foreach(var animal in migrations.entries)
                {
                    if(!manual && returns.TryGetValue(animal.id,out float until) && until>now ||
                       animal.duration>def.duration || !RouteMigration(animal,eye,now,manual)) continue;
                    state.center=migration.center;
                    state.seconds=animal.duration;
                    break;
                }
                if(string.IsNullOrEmpty(migration.id)) return false;
            }
            else
            {
                float bottom=Seafloor.Height(state.center);
                if(!float.IsFinite(bottom) || bottom>state.center.y-1.1f) return false;
                if(def.nodes>0 && def.flow==0)
                {
                    if(bottom<eye.position.y-def.radius || !lead.Profile.CanReach(state.center+Vector3.up*(bottom-state.center.y+.5f)) ||
                        catalog.At(sea-bottom-.5f)!=biome) return false;
                    state.center.y=bottom+1.75f;
                }
                for(int i=0;i<def.nodes;i++)
                {
                    bool placed=false;
                    for(int trial=0;trial<18;trial++)
                    {
                        var p=state.center+Quaternion.Euler(0,yaw+137.5f*i+Random.Range(-36,36),0)*
                            Vector3.forward*Random.Range(2.4f,def.radius*(def.flow>0?.46f:.68f));
                        if(OverDiveSite(p,def.flow>0?OceanEvent.DriftRadius:0))continue;
                        float ground=Seafloor.Height(p);
                        if(!float.IsFinite(ground)) continue;
                        p.y=def.flow>0 ? Mathf.Max(ground+.8f,p.y) : ground+.45f;
                        if(p.y>sea-1 || catalog.At(sea-p.y)!=biome || !lead.Profile.CanReach(p) ||
                           (p-state.center).sqrMagnitude>def.radius*def.radius || Boats.DivingBell.Intersects(p,2.5f) ||
                           Physics.CheckSphere(p,.33f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                        bool clear=true;
                        for(int j=0;j<i;j++) if((state.sites[j]-p).sqrMagnitude<5) clear=false;
                        foreach(var peer in peers)
                            if((peer.Value.Diver.Motor.View.position-p).sqrMagnitude<12) clear=false;
                        if(!clear) continue;
                        state.sites[i]=p;
                        placed=true;
                        break;
                    }
                    if(!placed) return false;
                }
            }
            state.serial=serial=serial%100000000+1;
            tide=state;
            OceanRenderer.Active.TrackEddy(state,def,now,now);
            school.SetTide(tide,def);
            return true;
        }

        string TidePrompt(out int token)
        {
            token=0;
            var e=LocalTide;
            if(!e.Active(TideClock)) return null;
            var def=tides.Find(e.id);
            if(def==null || def.coins<=0 || local.Profile.Level<def.level) return null;
            for(int i=0;i<e.sites.Length;i++)
                if(e.Available(i) && CanSalvage(local,e.Site(i,def,TideClock),3.1f,.78f))
                {
                    token=e.Token(i);
                    if(def.supplies)return "[E] Open supply crate  ·  50% loot chance";
                    return def.models[i%def.models.Length]=="Geode" ? "[E]  Harvest crystal" : "[E]  Recover cargo";
                }
            return null;
        }

        void TakeFind(int id,Diver d,int token)
        {
            int i=token%16;
            if(!tide.Active(Time.time) || !tide.Available(i) || tide.Token(i)!=token ||
                !Diving(d) || d.Motor.Struggling) return;
            var def=tides.Find(tide.id);
            if(def==null || def.coins<=0 || d.Profile.Level<def.level ||
               !CanSalvage(d,tide.Site(i,def,Time.time),3.35f,.7f)) return;
            tide.taken|=1<<i;
            int amount=def.Value(tide.band);
            d.Interaction.PlayDiveAction(false);
            if(def.supplies)
            {
                // The host consumes the crate before rolling, including empty finds.
                Tell(id,d.Profile.SupplyCrate(Random.Range(0,6),amount));
            }
            else
            {
                d.Profile.PearlReward(amount);
                Tell(id,$"{def.title}   +${amount:N0}");
            }
        }

        void DisplayTide()
        {
            var e=LocalTide;
            var def=tides.Find(e.id);
            if(school.Replica)
            {
                if(OceanRenderer.Active)OceanRenderer.Active.TrackEddy(e,def,TideClock,Time.time);
                local.Motor.Current=e.Active(TideClock) ? TidePush(e,def,TideClock,local) : Vector3.zero;
            }
            if(def==null || !e.Active(TideClock))
            {
                if(tideArt!=null) { tideArt.Dispose(); tideArt=null; }
                local.Profile.TideReading=null;
                return;
            }
            var eye=local.Motor.View;
            tideArt??=new TideVisual();
            tideArt.Sample(e,def,TideClock,eye.position);
            if(Time.time<nextReading) return;
            nextReading=Time.time+.33f;
            var delta=e.center-eye.position;
            if(!def.notify || delta.magnitude>def.radius*2.7f || !Diving(local) && !(Passages.Warned(e.id) && local.Motor.Aboard))
            {
                local.Profile.TideReading=null;
                return;
            }
            if(lastPing!=e.serial)
            {
                lastPing=e.serial;
                DiveAudio.Play(def.audio,.32f);
                local.Interaction.ReceiveFeedback(def.description);
            }
            if(Passages.Warned(e.id))
            {
                local.Profile.TideReading=e.id==Passages.Spiral && local.Motor.Aboard?
                    HullAdvice(e,def,TideClock,delta,local.Profile.Boat):PassageAdvice(e,def,TideClock,delta,eye.forward);
                return;
            }
            float angle=Vector3.SignedAngle(Vector3.ProjectOnPlane(eye.forward,Vector3.up),
                Vector3.ProjectOnPlane(delta,Vector3.up),Vector3.up);
            string where=delta.magnitude<6 ? "Here" : Mathf.Abs(delta.y)>delta.magnitude*.72f ?
                delta.y>0?"Above":"Below" : Mathf.Abs(angle)>130?"Behind":angle>32?"Right":angle< -32?"Left":"Ahead";
            local.Profile.TideReading=$"{def.title}   ·   {where} {delta.magnitude:0} m   ·   {Mathf.CeilToInt(e.start+e.seconds-TideClock)} s";
        }
    }
}

using BelowTheSurface.Inventory;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    public sealed partial class FishSchool
    {
        [Header("Pelagic species")]
        [SerializeField, Range(6,32)] private int roamingPerZone = 18;
        [SerializeField, Range(0,1)] private float startleStrength = .74f;
        [SerializeField, Min(8)] private float startleInterval = 19;
        private float nextStartle, nextLook;

        [Header("Blood Moon behaviour")]
        [SerializeField, Range(0,3)] private float lunarDartMetres = 1.65f;
        [SerializeField, Range(0,.25f)] private float lunarHuntBoost = .08f;
        [SerializeField, Range(0,10)] internal float lunarBiteDamage = 4;
        [SerializeField, Min(6)] internal float lunarBiteInterval = 18;
        internal float LunarHuntFactor => OceanRenderer.BloodMoon ? 1+lunarHuntBoost : 1;
        // The host supplies only exposed, submerged divers. Replicas already
        // receive the resulting positions in the usual school snapshots.
        internal readonly System.Collections.Generic.List<Vector3> LunarDivers = new(6);

        // Use a short offset from the normal path so fish keep their territory.
        // Each slot turns in at a different time, even within a migration.
        internal bool StrikeLunarFish(Transform eye, Vector3 origin, Vector3 direction, float reach)
        {
            if (Replica || !OceanRenderer.BloodMoon) return false;
            Fish victim=null;
            float nearest=reach;
            foreach (var f in school)
            {
                if (!f.body.gameObject.activeSelf || f.dart.sqrMagnitude<.001f || f.returning) continue;
                Vector3 delta=f.body.position-origin;
                float along=Mathf.Clamp(Vector3.Dot(delta,direction),0,nearest);
                float radius=Mathf.Clamp(.29f*f.length,.23f,1.15f);
                if ((delta-direction*along).sqrMagnitude>radius*radius ||
                    Obstructed(eye,f.body.position-eye.position)) continue;
                victim=f;
                nearest=along;
            }
            if (victim==null) return false;
            victim.dart=Vector3.zero;
            victim.summonedUntil=0;
            victim.body.gameObject.SetActive(false);
            victim.returnAt=victim.prize ? Time.time+prizeRespawn :
                victim.tideSlot>0 ? regional.start+regional.seconds : Time.time+victim.zone.respawnSeconds;
            return true;
        }

        private void LunarPass(Fish fish, float now, float dt, ref Vector3 point, ref Vector3 heading)
        {
            if (LunarDivers.Count==0 && fish.dart==Vector3.zero) return;
            if (fish.returning || fish.dazed>now || !fish.body.gameObject.activeSelf)
            {
                fish.dart=Vector3.zero;
                return;
            }

            float clock=now+fish.shoalSlot*7.73f;
            float phase=Mathf.Repeat(clock,12);
            Vector3 offset=Vector3.zero;
            if (phase<2.6f && LunarDivers.Count>0)
            {
                float nearest=6.5f*6.5f;
                Vector3 toDiver=Vector3.zero;
                foreach (var eye in LunarDivers)
                {
                    var delta=eye-point;
                    float d=delta.sqrMagnitude;
                    if (d>=nearest) continue;
                    nearest=d;
                    toDiver=delta;
                }
                float gap=toDiver==Vector3.zero ? 0 : Mathf.Sqrt(nearest);
                // Some passes commit to a nip. The others turn short of the diver.
                bool snap=Commits(fish,clock);
                float room=gap-(snap ? .31f+fish.length*.43f : Mathf.Max(1.15f,.75f+fish.length*.6f));
                if (room>0)
                {
                    var aim=toDiver/gap;
                    float dart=Mathf.SmoothStep(0,1,phase/1.05f)*(1-Mathf.SmoothStep(0,1,(phase-1.05f)/1.55f));
                    float reach=Mathf.Min(room,lunarDartMetres)*(1-Mathf.SmoothStep(0,1,(gap-4.5f)/2));
                    // Break to one side before rejoining the normal orbit.
                    var across=Vector3.Cross(Vector3.up,aim)*((fish.shoalSlot&1)==0 ? .52f : -.52f);
                    offset=(aim+across*Mathf.SmoothStep(0,1,phase-.65f)).normalized*(reach*dart);
                }
            }
            var previous=fish.dart;
            fish.dart=Vector3.MoveTowards(previous,offset,dt*3.1f);
            point+=fish.dart;
            if (dt>0) heading+=(fish.dart-previous)/dt;
        }

        static bool Commits(Fish f,float clock) => (f.shoalSlot+Mathf.FloorToInt(clock/12))%3==1;

        // Check the actual swimmer after avoidance, never a predicted point or a dropped fish.
        // One successful nip scatters that fish and consumes the diver's shared cooldown.
        internal bool TryLunarNip(Transform eye,float now)
        {
            if (Replica || !OceanRenderer.BloodMoon) return false;
            foreach (var f in school)
            {
                if (f.dart.sqrMagnitude<.032f || f.returning || f.dazed>now || f.returnAt>now ||
                    f.summonedUntil>now || f.tideSlot!=0 || !f.body.gameObject.activeInHierarchy) continue;
                float clock=now+f.shoalSlot*7.73f;
                float phase=Mathf.Repeat(clock,12);
                if (!Commits(f,clock) || phase<.4f || phase>1.38f) continue;
                var delta=eye.position-f.body.position;
                float reach=.48f+.48f*f.length;
                if (delta.sqrMagnitude>reach*reach || Vector3.Dot(f.dart,delta)<=0 ||
                    Vector3.Dot(f.body.forward,delta.normalized)<.32f || Obstructed(eye,-delta)) continue;
                f.food=f.body.position-delta.normalized*2.3f;
                f.reefMeal=0;
                f.foodSpeed=1.7f;
                f.feedingUntil=now+1.35f;
                f.returning=true;
                f.dart=Vector3.zero;
                return true;
            }
            return false;
        }

        // Append to the original network slots. A dormant slot has no renderer or model.
        private int extraBands;
        private int population = 1;

        // Append in join order on host and replica so existing net IDs never move.
        internal void SetPopulation(int count)
        {
            population = Mathf.Clamp(count,1,Multiplayer.CoopSession.Capacity);
            while (extraBands < population - 1)
            {
                extraBands++;
                int first = school.Count;
                AddPelagicSlots(extraBands+1);
                // Joining players append swimmers after Awake's habitat assignment.
                // Give those slots a nonzero orbit before the first swimming update.
                AssignHabitats(first);
            }
            if (!Replica)
                foreach (var fish in school)
                    if (fish.minPlayers > population && fish.body.gameObject.activeSelf)
                        fish.body.gameObject.SetActive(false);
        }

        private void AddPelagicSlots(int minPlayers = 1)
        {
            int slots = minPlayers == 1 ? roamingPerZone : Mathf.CeilToInt(roamingPerZone * .25f);
            var levels = BiomeCatalog.Current;
            for (int i=0; i<zones.Length; i++)
            {
                var zone = zones[i];
                int band = levels ? System.Array.IndexOf(levels.levels, levels.At(zone.startsAt)) : i;
                float end = i+1 < zones.Length ? zones[i+1].startsAt : float.PositiveInfinity;
                for (int j=0; j<slots; j++)
                {
                    var root = new GameObject("Roaming fish").transform;
                    root.SetParent(transform,false);
                    root.gameObject.SetActive(false);
                    var fish = new Fish
                    {
                        body=root, minPlayers=minPlayers, zone=zone, zoneEnd=end, shoalSlot=school.Count,
                        pelagicBand=Mathf.Clamp(band,0,7), angle=school.Count*2.39996f,
                        depth=Mathf.Lerp(zone.startsAt+1.1f,Mathf.Min(zone.startsAt+31,end-.8f),
                            (j+Range(.12f,.88f))/slots),
                        response=Mathf.Repeat(school.Count*.618034f+.17f,1f),
                        speed=cruiseSpeed*Range(.55f,1.14f)*(j%2==0 ? 1 : -1),
                        centre=transform.position
                    };
                    Resize(fish);
                    school.Add(fish);
                }
            }
        }

        private static void BindSpecies(Fish fish, ItemDefinition species)
        {
            fish.reroll = false;
            if (fish.species == species && fish.model) return;
            fish.species = species;
            fish.dazed = 0;
            if (fish.rolledLength > 0) ApplyLength(fish);
            fish.lastScare = -100;
            if (!fish.model)
            {
                var model = species.SpawnModel(fish.body);
                fish.model = model.GetComponent<PelagicBody>();
            }
            else fish.model.Bind(species.SpeciesNumber);
            Soundable(fish.model.GetComponent<Renderer>(),species,fish.prize);
        }

        private static bool Frightening(Fish fish) => fish.pelagicBand >= 0 && fish.species &&
            PelagicCatalog.Families[(fish.species.SpeciesNumber-1)/PelagicCatalog.Variants].Horror;

        // Briefly break orbit to investigate the nearest diver. No changes to attack
        // authority or catch rules. Food and predator scatter take precedence.
        private void Approach(Fish fish, Vector3 eye, ref Vector3 point, ref Vector3 heading, float now, float sea)
        {
            if (!Frightening(fish) || fish.returning) return;
            float t = Mathf.Repeat(now+fish.shoalSlot*7.73f,17);
            if (t>=5) return;
            Vector3 toEye = eye-point;
            float distance = toEye.magnitude;
            if (distance < .5f || distance>9) return;
            float weight = Mathf.SmoothStep(0,1,t/2.4f)*(1-Mathf.SmoothStep(0,1,(t-3)/2))*
                (1-Mathf.SmoothStep(0,1,(distance-6)/3));
            float step = weight*Mathf.Clamp(distance-1.25f,0,3.8f);
            var direction = toEye/distance;
            if (step>0)
            {
                var dest = point+direction*step;
                float bottom = Mathf.Max(Seafloor.Height(dest)+fish.length*.55f,sea-fish.zoneEnd+.5f);
                if (bottom > sea-fish.zone.startsAt-.5f) return;
                dest.y = Mathf.Clamp(dest.y,bottom,sea-fish.zone.startsAt-.5f);
                point = dest;
            }
            heading = Vector3.Slerp(heading,direction,weight);
        }

        internal bool Startle(Transform eye, AnglerScare effect)
        {
            if (Time.time < nextStartle || Time.time < nextLook || startleStrength<=0) return false;
            nextLook = Time.time+.12f;
            foreach (var fish in school)
            {
                if (!fish.body.gameObject.activeInHierarchy || !Frightening(fish) ||
                    Time.time-fish.lastScare < startleInterval*3) continue;
                var delta = fish.body.position-eye.position;
                if (delta.sqrMagnitude>8.41f || Vector3.Dot(eye.forward,delta.normalized)<.81f ||
                    Obstructed(eye,delta)) continue;
                int id = fish.species.SpeciesNumber-1;
                fish.lastScare = Time.time;
                nextStartle = Time.time+startleInterval;
                DiveAudio.Play("Dread"+(id%5),.72f*startleStrength,fish.body.position);
                effect.Startle(startleStrength*Mathf.Lerp(1,.52f,delta.magnitude/3));
                return true;
            }
            return false;
        }
    }
}

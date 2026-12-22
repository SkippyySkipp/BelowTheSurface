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
                AddPelagicSlots(extraBands+1);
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
            fish.lastScare = -100;
            if (!fish.model)
            {
                var model = species.SpawnModel(fish.body);
                fish.model = model.GetComponent<PelagicBody>();
                fish.meshes = new Renderer[]{ model.GetComponent<MeshRenderer>() };
                fish.outlineMeshes = new[]{ model.GetComponent<MeshFilter>().sharedMesh };
            }
            else fish.model.Bind(species.SpeciesNumber);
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

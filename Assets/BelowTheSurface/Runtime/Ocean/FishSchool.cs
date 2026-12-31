using System.Collections.Generic;
using BelowTheSurface.Inventory;
using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Ocean
{
    /// <summary>Each zone starts at its threshold and ends at the next. The last has no floor.</summary>
    public sealed partial class FishSchool : MonoBehaviour
    {
        [System.Serializable]
        public struct Population
        {
            public ItemDefinition species;
            [Range(0, 40)] public int count;
        }

        [System.Serializable]
        public class Zone
        {
            public string name;
            [Min(0)] public float startsAt;
            [Tooltip("Minimum and maximum length in metres. All species share this range.")]
            public Vector2 length = new(.28f, .55f);
            [Min(1)] public float respawnSeconds = 32;
            public Population[] populations;
            [Header("Treasure spawn")]
            [Range(0,1)] public float pearlDepthFraction = .48f;
            [Min(0)] public int pearlValue = 35;
            [Min(5)] public float pearlCooldown = 75;
        }

        [SerializeField] private Transform observer;
        [SerializeField] private Zone[] zones;
        [SerializeField, Min(.1f)] private float cruiseSpeed = .85f;
        [SerializeField, Min(6)] private float radius = 11f;
        [UnityEngine.Serialization.FormerlySerializedAs("kelpFishPerZone")]
        [SerializeField, Range(0, 10)] private int bonusFishPerZone = 7;
        [SerializeField, Range(0, 1)] private float kelpShare = .5f;

        [Header("Dive encounters")]
        [SerializeField, Min(8)] internal float sharkDepth = 18;
        [SerializeField, Min(10)] internal float sharkInterval = 36;
        [SerializeField, Min(5)] internal float eelDepth = 10;
        [SerializeField, Min(10)] internal float anglerDepth = 40;
        [SerializeField, Min(10)] internal float predatorInterval = 26;
        [SerializeField, Range(0, 50)] internal float pearlOxygen = 18;
        [Header("Abyssal angler")]
        [SerializeField, Range(8,16)] internal float anglerDetection = 11;
        [SerializeField, Range(1,8)] internal float anglerStalk = 3.7f;
        [SerializeField, Range(.8f,4)] internal float anglerWarning = 1.6f;
        [SerializeField, Range(.35f,1.5f)] internal float anglerLock = .6f;
        [SerializeField, Range(.8f,3)] internal float anglerDashSeconds = 1.4f;
        [SerializeField, Range(8,18)] internal float anglerSpeed = 13;
        [SerializeField, Range(0,3)] internal float anglerDamageMultiplier = 1.3f;
        [SerializeField, Range(0,1)] internal float anglerShake = .85f;
        [SerializeField, Range(0,1)] internal float anglerDarkness = .94f;
        public IReadOnlyList<Zone> Zones => zones;
        public IReadOnlyList<Transform> OnlineObservers { get; set; }
        public bool Replica { get; private set; }

        [System.Serializable]
        public struct FishPose
        {
            public int index, speciesNumber;
            public Vector3 point;
            public float yaw, length;
        }

        [System.Serializable]
        public struct DropPose
        {
            public int id;
            public string species;
            public Vector3 point;
            public Quaternion rotation;
            public float length;
            public ushort appearance;
            public bool swimming;
        }

        private sealed class Fish
        {
            public int minPlayers, tideSlot;
            public float dazed,surprised;
            public FishingProfile wary;
            public Transform body, tail;
            public GameObject ice;
            public ItemDefinition species;
            public Zone zone;
            public Vector3 centre, food, dart;
            public float feedingUntil, foodSpeed;
            public int reefMeal;
            public float reefUntil;
            public bool returning;
            // Better bait extends attraction, while the bite and the photo
            // sequence still use the same short window as an ordinary throw.
            public bool ReefActive(float now) =>
                reefMeal>0 && returning && now<reefUntil && now<feedingUntil;
            public Vector3 FeedingTarget(Vector3 radial,float bob,float now,float seconds)
            {
                float bite=ReefActive(now)?ReefSequence.Bite(1-(reefUntil-now)/seconds):0;
                return food+radial*(.65f-.42f*bite)+Vector3.up*((.28f-.21f*bite)*bob);
            }
            public float response, zoneEnd;
            public int shoalSlot;
            public int pelagicBand = -1;
            public PelagicBody model;
            public bool reroll;
            public float lastScare;
            public float angle, orbit, speed, depth, length, rolledLength, returnAt;
            public bool visible, prize, falseBait;
            public bool kelp, assigned, escort;
            public float retryAt, entryAt;
            public float summonedUntil;
            public Vector3 summonPoint;
        }

        [Header("Fish food")]
        [SerializeField, Min(1)] private float feedingRadius = 10f;
        [SerializeField, Min(1)] private float feedingSeconds = 10f;
        [SerializeField, Min(.1f)] private float feedingSpeed = 2f;
        private readonly List<Fish> school = new();
        private readonly List<(Vector3 point, float range, int level)> attractors = new(4);

        private float AddAttractor(Transform eye)
        {
            if (!eye) return 0;
            var profile = eye.GetComponentInParent<FishingProfile>();
            if (!profile || profile.ActiveAttractor == 0) return 0;
            attractors.Add((eye.position, profile.AttractorRange, profile.ActiveAttractor));
            return profile.AttractorRange;
        }

        // A stable fraction of each population responds. Overlapping pulses never stack.
        private int Attract(Fish fish, float sea, Vector3 radial, float bob, ref Vector3 destination)
        {
            int level = 0;
            float nearest = float.PositiveInfinity;
            foreach (var pulse in attractors)
            {
                if (fish.response > .2f + .07f * pulse.level) continue;
                float distance = (fish.body.position - pulse.point).sqrMagnitude;
                if (distance >= nearest || distance > pulse.range * pulse.range) continue;
                float depth = sea - pulse.point.y;
                if (depth < fish.zone.startsAt || depth > fish.zoneEnd) continue;
                nearest = distance;
                level = pulse.level;
                destination = pulse.point + radial * (2.35f - .16f * level + .28f * bob);
                destination.y = Mathf.Min(sea - fish.zone.startsAt - .45f, pulse.point.y + bob * .5f);
            }
            return level;
        }

        // Only the host redirects fish. Their normal snapshots carry the result.
        internal System.Action<Vector3> FoodScattered;
        int reefSerial;
        float reefEnd;
        internal bool ReefFeeding=>!Replica && Time.time<reefEnd;

        // Host eyes use the same swimmer and food point that drive the visible bite.
        // Predator dispersal and other redirects also set feedingUntil, but are not meals.
        internal void FollowReef(Transform eye,float sea,ReefSequence series)
        {
            int locked=series.Subject;
            int end=locked<0?school.Count:Mathf.Min(school.Count,locked+1);
            int found=-1;
            float aim=locked<0?.972f:.93f;
            float now=Time.time;
            for(int i=Mathf.Max(0,locked);i<end;i++)
            {
                var f=school[i];
                if(!f.ReefActive(now) || f.returnAt>0 || f.dazed>now || f.summonedUntil>now ||
                    !f.body.gameObject.activeSelf || !f.species || f.falseBait ||
                    locked<0 && (f.reefMeal==series.Meal || f.reefUntil-now<=feedingSeconds*.6f))continue;
                var pos=f.body.position;
                if(sea-pos.y<0 || sea-pos.y>=f.zoneEnd || sea-f.food.y<0 || sea-f.food.y>=f.zoneEnd)continue;
                var delta=pos-eye.position;
                if(delta.sqrMagnitude<1 || delta.sqrMagnitude>6.5f*6.5f)continue;
                float dot=Vector3.Dot(eye.forward,delta.normalized);
                if(dot<aim || Obstructed(eye,delta))continue;
                found=i;aim=dot;
            }
            if(found<0){series.Break();return;}
            var fish=school[found];
            var target=fish.body.position;
            series.Observe(found,fish.reefMeal,1-(fish.reefUntil-now)/feedingSeconds,now,eye.position,
                aim,(target-eye.position).magnitude,(target-fish.food).magnitude);
        }

        // A passing predator scatters the shoal before the diver sees it.
        internal void ScatterFrom(Vector3 predator) => ScatterFrom(predator,4.5f,Vector3.zero);
        internal void ScatterFrom(Vector3 predator,float radius,Vector3 beam)
        {
            foreach (var fish in school)
            {
                if (!fish.body.gameObject.activeSelf || fish.returnAt > 0) continue;
                var away = fish.body.position - predator;
                if (away.sqrMagnitude > radius*radius || fish.summonedUntil>Time.time) continue;
                if(beam!=Vector3.zero && Vector3.Dot(away.normalized,beam)<.945f) continue;
                fish.food = fish.body.position + Vector3.ProjectOnPlane(away, Vector3.up).normalized * 3f;
                fish.reefMeal = 0;
                fish.foodSpeed = radius>10 ? 4.7f : 2.1f;
                fish.feedingUntil = Time.time + (radius>10 ? 1.8f : .85f);
                fish.returning = true;
            }
        }
        internal Vector3 ScatterFood(Transform eye, float speed, int tier = 0)
        {
            if (Replica) return eye.position;
            var point = eye.position + eye.forward * 1.9f;
            point.y = Mathf.Min(point.y, WaterHeightSampler.Sample(point).height - .9f);
            FoodScattered?.Invoke(point);
            float radius = feedingRadius * ItemDefinition.FeedRadius(tier);
            float until = Time.time + feedingSeconds * ItemDefinition.FeedDuration(tier);
            reefSerial=reefSerial==int.MaxValue?1:reefSerial+1;
            foreach (var fish in school)
            {
                if (!fish.body.gameObject.activeSelf || fish.returnAt > 0 ||
                    (fish.body.position - point).sqrMagnitude > radius * radius) continue;
                fish.food = point;
                fish.foodSpeed = speed;
                // A fresh throw replaces the target and timer, including when another diver fed the fish.
                fish.feedingUntil = until;
                fish.returning = true;
                fish.reefMeal=0;
                if(fish.zone==zones[0] && !fish.prize && !fish.escort && fish.tideSlot==0 && !fish.falseBait)
                {
                    fish.reefMeal=reefSerial;
                    // Keep the timed reef challenge identical for every bait.
                    fish.reefUntil=reefEnd=Time.time + feedingSeconds;
                }
            }
            return point;
        }
        private readonly System.Random random = new();
        private float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

        private void OnValidate()
        {
            if (zones == null) return;
            for (int i = 0; i < zones.Length; i++)
            {
                Zone z = zones[i];
                z.startsAt = i == 0 ? 0 : Mathf.Max(z.startsAt, zones[i - 1].startsAt + 2);
                z.length.x = Mathf.Max(.1f, z.length.x);
                z.length.y = Mathf.Max(z.length.x, z.length.y);
            }
        }

        public Zone ZoneAt(float depth)
        {
            for (int i = zones.Length - 1; i > 0; i--)
                if (depth >= zones[i].startsAt) return zones[i];
            return zones[0];
        }

        private void Awake()
        {
            if (BiomeCatalog.Current) zones = BiomeCatalog.Current.Schools();
            if (zones == null || zones.Length == 0) return;
            for (int i = 0; i < zones.Length; i++)
            {
                Zone zone = zones[i];
                float end = i + 1 < zones.Length ? zones[i + 1].startsAt : zone.startsAt + 32;
                foreach (var population in zone.populations)
                {
                    var item = population.species;
                    if (!item || !item.IsFish || !item.HeldModel) continue;
                    for (int j = 0; j < population.count; j++)
                    {
                        // Stratify the shoal so even low-density species cover the vertical range.
                        float t = (j + Range(.2f, .8f)) / population.count;
                        float depth = Mathf.Lerp(zone.startsAt + (i == 0 ? 1.8f : .9f), end - .9f, t);
                        CreateFish(item, zone, depth, j);
                    }
                }
            }

            // Network poses use the fish index. Append new swimmers after the original three per band.
            int original = Mathf.Min(3, bonusFishPerZone);
            AddBonusFish(0, original);
            AddBonusFish(original, bonusFishPerZone - original);
            AddPelagicSlots();
            AssignHabitats();
            StageShallows();
            // Append reserved slots so existing pose indices and normal populations stay intact.
            for (int i=0;i<3;i++)
            {
                var body=new GameObject("Reef passenger").transform;
                body.SetParent(transform,false);
                body.gameObject.SetActive(false);
                var fish=new Fish { body=body,zone=zones[0],pelagicBand=0,escort=true,angle=i*2.1f,shoalSlot=school.Count };
                Resize(fish);
                school.Add(fish);
            }
            ReserveTide();
            ReservePrizes();
        }

        // Reuse existing slots so every observer sees the same catchable fish.
        void StageShallows()
        {
            int near = 0, deep = 0;
            foreach (var f in school)
            {
                if (f.zone != zones[0] || f.pelagicBand >= 0 || !f.species) continue;
                if (f.depth < 4 && near < 4)
                {
                    f.kelp = false;
                    f.angle = .85f + near * .32f;
                    f.orbit = 1.15f + near * .16f;
                    f.depth = 1.55f + near * .43f;
                    f.speed = Mathf.Abs(f.speed);
                    near++;
                }
                else if (f.depth >= 6.5f && f.depth <= 10 && deep < 4)
                {
                    f.kelp = false;
                    f.depth = 7.1f + .18f * deep++;
                    f.rolledLength = f.zone.length.y;
                    ApplyLength(f);
                }
            }
        }

        private void AddBonusFish(int offset, int count)
        {
            if (count <= 0) return;
            for (int i = 0; i < zones.Length; i++)
            {
                Zone zone = zones[i];
                float end = i + 1 < zones.Length ? zones[i + 1].startsAt : zone.startsAt + 32;
                var eligible = new List<ItemDefinition>();
                foreach (var population in zone.populations)
                    if (population.species && population.species.IsFish && population.species.HeldModel && population.count > 0)
                        eligible.Add(population.species);
                if (eligible.Count == 0) continue;

                for (int j = 0; j < count; j++)
                {
                    float t = (j + Range(.25f, .75f)) / count;
                    float depth = Mathf.Lerp(zone.startsAt + (i == 0 ? 4.4f : .9f), end - .9f, t);
                    CreateFish(eligible[(offset + j) % eligible.Count], zone, depth, offset + j);
                }
            }
        }

        private void AssignHabitats(int first = 0)
        {
            // Carry fractional quotas across zones. Odd counts alternate the extra fish.
            float quota = 0;
            foreach (var zone in zones)
                for (int i = first; i < school.Count; i++)
                {
                    var fish = school[i];
                    if (fish.zone != zone) continue;
                    quota += kelpShare;
                    fish.kelp = quota >= 1;
                    if (fish.kelp)
                    {
                        quota--;
                        // Keep the uppermost kelp swimmers below the shallow canopy.
                        fish.depth = Mathf.Max(fish.depth, 4.4f);
                    }
                    fish.orbit = fish.kelp ? Range(1.35f, 2.45f) : Range(2.6f, 3.9f);
                }
        }

        private void CreateFish(ItemDefinition item, Zone zone, float depth, int index)
        {
            Transform body = Instantiate(item.HeldModel, transform, false).transform;
            var meshes = body.GetComponentsInChildren<Renderer>(true);
            foreach (var mesh in meshes)
            {
                mesh.shadowCastingMode = ShadowCastingMode.Off;
                ShadeFish(mesh);
                Soundable(mesh,item);
            }
            var fish = new Fish
            {
                shoalSlot = school.Count,
                response = Mathf.Repeat(school.Count * .618034f + .17f, 1f),
                zoneEnd = zone == zones[zones.Length - 1] ? float.PositiveInfinity :
                    zones[System.Array.IndexOf(zones, zone) + 1].startsAt,
                body = body, tail = body.Find("Tail"), species = item, zone = zone,
                depth = depth, angle = school.Count * 2.39996f,
                speed = cruiseSpeed * Range(.65f, 1.23f) * (index % 2 == 0 ? 1 : -1),
                centre = transform.position
            };
            Resize(fish);
            school.Add(fish);
            body.gameObject.SetActive(false);
        }

        private void Resize(Fish fish)
        {
            fish.rolledLength = Range(fish.zone.length.x, fish.zone.length.y);
            ApplyLength(fish);
        }

        // One physical length for the whole crew. Power-gated species occupy a
        // larger size band even when a veteran and a beginner see the same fish.
        internal static float AdultLength(float roll, int band, int number)
        {
            int power = RequiredNet(number);
            float common = Mathf.Clamp(roll * (1.24f + .075f*Mathf.Max(0,band)), .32f, 1.2f + .14f*Mathf.Max(0,band));
            if (power == 0) return common;
            return Mathf.Min(5.4f, 1.25f + power*.38f + common*.31f);
        }

        private static void ApplyLength(Fish fish)
        {
            fish.length = AdultLength(fish.rolledLength,fish.pelagicBand,fish.species ? fish.species.SpeciesNumber : 0);
            fish.body.localScale = Vector3.one * ModelScale(fish.length);
        }

        // Keep the fractures in the animated skin pass, including procedural fish.
        private void LateUpdate()
        {
            // Dedicated Linux players strip graphics shaders. The server still
            // simulates HostBird in Update and replicates the resulting swoop.
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            DrawBirds();
            bool snowing = OceanRenderer.Snowing;
            if (snowing || snowyLastFrame)
            {
                var sea=OceanRenderer.Active;
                foreach (var fish in school)
                {
                    if (!fish.body || snowing && !fish.body.gameObject.activeInHierarchy) continue;
                    ReefIce.Display(fish.body,ref fish.ice,snowing);
                    if (snowing) SnowFish(sea,fish.body,fish.length);
                }
                if (snowing)
                    foreach (var drop in drops)
                    {
                        if (!drop.body || !drop.body.gameObject.activeInHierarchy) continue;
                        if (drop.stack.Item.IsFish) SnowFish(sea,drop.body,Replica?drop.displayLength:DropLength(drop.stack));
                        else sea.TouchSnow(drop.body,drop.body.position,.22f,.14f);
                    }
            }
            snowyLastFrame = snowing;
            Shader.SetGlobalColor("_StormVeins",OceanRenderer.Gale && OceanRenderer.Active ?
                OceanRenderer.Active.FrontColor : Color.clear);
        }

        static void SnowFish(OceanRenderer sea,Transform body,float length)
        {
            float half=Mathf.Clamp(length*.21f,.08f,.88f);
            sea.TouchSnow(body,body.position,Mathf.Clamp(length*.39f+.12f,.21f,1.42f),half);
        }

        // The fish share palette materials with deck equipment. Only replace them
        // on swimmers and loose fish, once per source material per school.
        private readonly Dictionary<Material, Material> scales = new();
        private Shader shoalShader;
        private bool snowyLastFrame;

        private void ShadeFish(Renderer mesh)
        {
            Material source = mesh.sharedMaterial;
            if (!source || !source.HasProperty("_BaseMap")) return;
            if (!scales.TryGetValue(source, out var finish))
            {
                if (!shoalShader) shoalShader = Resources.Load<Shader>("Shoal");
                if (!shoalShader || !shoalShader.isSupported) return;
                finish = new Material(shoalShader) { name = source.name + " scales", enableInstancing = true };
                finish.SetTexture("_BaseMap",source.GetTexture("_BaseMap"));
                if ((source.name == "Twilight" || source.IsKeywordEnabled("_EMISSION")) && source.HasProperty("_EmissionColor"))
                    finish.SetColor("_EmissionColor",source.GetColor("_EmissionColor"));
                scales.Add(source,finish);
            }
            mesh.sharedMaterial = finish;
        }

        private void OnDestroy()
        {
            flock?.Dispose();
            foreach (var finish in scales.Values) Destroy(finish);
            Shader.SetGlobalColor("_StormVeins",Color.clear);
        }

        // Wild fish and released catches share the same hull and terrain clearance.
        internal static Vector3 ClearWater(Vector3 point,float length)
        {
            var ocean=OceanRenderer.Active;
            if (!ocean) return point;
            float pad=.14f+length*.62f;
            point=DeepWater.ClearStone(point,pad);
            Avoid(ocean.Vessel,ref point,pad);
            Avoid(ocean.OtherVessel,ref point,pad);
            Avoid(ocean.ThirdVessel,ref point,pad);
            Avoid(ocean.FourthVessel,ref point,pad);
            Avoid(ocean.FifthVessel,ref point,pad);
            Avoid(ocean.SixthVessel,ref point,pad);
            return point;
        }

        static void Avoid(Boats.BoatPrefab boat,ref Vector3 point,float pad)
        {
            if (!boat) return;
            var root=boat.transform;
            float hullScale=Mathf.Abs(root.lossyScale.x);
            if(!float.IsFinite(hullScale) || hullScale<.0001f)return;
            var offset=point-root.position;
            if (Mathf.Abs(offset.x)>28+pad || Mathf.Abs(offset.z)>28+pad) return;
            // Include the complete tail stroke and dorsal fins, even on player-sized catches.
            Boats.DivingBell.KeepClear(boat,ref point,Mathf.Max(.38f,pad*1.53f));
            if(offset.y < -2.4f-pad) return;
            var local=root.InverseTransformPoint(point);
            float margin=pad/hullScale;
            float width=(boat.HasWorkDeck ? boat.HalfBeam : .9f)+margin;
            float bottom=(boat.HasWorkDeck ? -1.02f : -.73f)-margin;
            if(local.y<bottom || Mathf.Abs(local.x)>width ||
                local.z>(boat.HasWorkDeck ? boat.BowLength : 2.65f)+margin ||
                local.z<-(boat.HasWorkDeck ? boat.SternLength : 2.65f)-margin) return;
            if(width-Mathf.Abs(local.x)<local.y-bottom) local.x=Mathf.Sign(local.x)*width;
            else local.y=bottom;
            point=root.TransformPoint(local);
            float floor=Seafloor.Height(point)+pad;
            if(point.y<floor)
            {
                local.x=Mathf.Sign(local.x)*width;
                point=root.TransformPoint(local);
                point.y=Mathf.Max(point.y,Seafloor.Height(point)+pad);
            }
        }

        static void SwimTo(Fish f,Vector3 goal,Vector3 facing,float speed)
        {
            if (f.body.gameObject.activeSelf && (goal-f.body.position).sqrMagnitude<1024)
                goal=Boats.DivingBell.Swim(f.body.position,goal,.24f+f.length,
                    Mathf.Max(speed,Mathf.Abs(f.speed))*Time.deltaTime,ref facing);
            // Feeding, stuns and current reversals can cancel the heading.
            // Keep the last facing until the school has a direction again.
            var orientation = facing.sqrMagnitude > .000001f ? Quaternion.LookRotation(facing) : f.body.rotation;
            f.body.SetPositionAndRotation(ClearWater(goal,f.length),orientation);
        }

        // Keep the original specimen while it escapes. A second pickup or a
        // predator bite resolves the moving drop ID, never a new wild catch.
        bool SwimAway(LooseDrop drop,float dt)
        {
            drop.age+=dt;
            var body=drop.body;
            var start=body.position;
            if(drop.age>8)
            {
                bool nearby=OnlineObservers==null && observer && (observer.position-start).sqrMagnitude<24*24;
                if(OnlineObservers!=null)
                    foreach(var eye in OnlineObservers)
                        if(eye && (eye.position-start).sqrMagnitude<24*24){nearby=true;break;}
                if(!nearby)return false;
            }

            float length=DropLength(drop.stack);
            float pad=Mathf.Max(.19f,length*.32f);
            float t=drop.age;
            float phase=t*1.6f+drop.id;
            float speed=Mathf.Clamp(1.15f+length*.58f,1.35f,3.2f);
            float burst=Mathf.SmoothStep(0,1,(t-.16f)/.42f)*(1+.72f*Mathf.Clamp01(1-t/3));
            float stride=speed*burst*dt;
            var heading=Quaternion.Euler(0,14*Mathf.Sin(phase),0)*drop.course;
            float surface=WaterHeightSampler.Sample(start).height-pad;
            float floor=Seafloor.Height(start+heading*(.8f+stride))+pad;
            if(floor>surface || Physics.SphereCast(start,Mathf.Min(.38f,pad),heading,out _,
                .52f+stride,Player.BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore))
            {
                drop.course=Quaternion.Euler(0,drop.id%2==0?90:-90,0)*drop.course;
                heading=drop.course;
                stride=0;
            }
            // Dip beneath wave troughs at release, then cruise with a gentle rise and fall.
            heading.y=Mathf.Clamp(.14f*Mathf.Sin(phase*.61f)-.31f*Mathf.Clamp01(1-t/2)
                +Mathf.Min(0,surface-start.y-.65f)+Mathf.Max(0,floor-start.y+.24f),-.72f,.72f);
            var rotation=Quaternion.RotateTowards(body.rotation,Quaternion.LookRotation(heading),dt*310);
            var goal=start+heading.normalized*stride;
            goal.y=Mathf.Max(Seafloor.Height(goal)+pad,Mathf.Min(goal.y,surface));
            goal=Boats.DivingBell.Swim(start,goal,.24f+length,stride,ref heading);
            goal=DeepWater.FreeWater(ClearWater(goal,length),length+.45f);
            body.SetPositionAndRotation(goal,rotation);
            return true;
        }

        private void UpdateDrops(float dt)
        {
            bool animate = SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
            for(int i=drops.Count-1;i>=0;i--)
            {
                var drop=drops[i];
                if (!drop.body) { drops.RemoveAt(i); continue; }
                if(drop.swimming)
                {
                    if(!Replica && !SwimAway(drop,dt))
                    {
                        drops.RemoveAt(i);
                        Destroy(drop.body.gameObject);
                        continue;
                    }
                    if(animate)
                    {
                        float stroke=Time.time*11+drop.id;
                        drop.body.GetChild(0).localRotation=Quaternion.Euler(0,6*Mathf.Sin(stroke),0);
                        if(drop.tail)drop.tail.localRotation=Quaternion.Euler(0,29*Mathf.Sin(stroke-.85f),0);
                    }
                    continue;
                }
                if (!Replica)
                {
                    var safe=DeepWater.FreeWater(drop.body.position,DropLength(drop.stack)+.45f);
                    if (safe!=drop.body.position)
                    {
                        drop.body.SetParent(transform,true);
                        drop.body.position=safe;
                    }
                }
                if (!animate || !drop.stack.Item.IsFish) continue;
                float angle = Time.time * 6f + drop.id;
                float beat = Mathf.Max(0f, Mathf.Sin(angle));
                if (beat == 0 && Mathf.Sin(angle - Time.deltaTime * 6f) > 0)
                    Player.DiveAudio.Play("Flop", .36f, drop.body.position);
                var model = drop.body.GetChild(0);
                model.localPosition = Vector3.up * (.06f * beat * beat);
                model.localRotation = Quaternion.Euler(0, 0, 26f * beat * Mathf.Sin(Time.time * 14f + drop.id));
            }
        }

        private void Update()
        {
            UpdateDrops(Time.deltaTime);
            bool animate = SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
            if (Replica)
            {
                foreach (var fish in school)
                {
                    if (!fish.visible) continue;
                    if (fish.tail) fish.tail.localRotation = Quaternion.Euler(0, 26 * Mathf.Sin(Time.time * 9 + fish.angle), 0);
                }
                return;
            }
            float time = Time.time;
            var ocean = OceanRenderer.Active;
            float sea = ocean && ocean.Settings ? ocean.Settings.waterLevel : 0;
            HostBird(time,sea);
            float lunarSpeed=OceanRenderer.BloodMoon?1.25f:1;
            attractors.Clear();
            float band = 16f;
            if (OnlineObservers == null) band = Mathf.Max(band, AddAttractor(observer));
            else foreach (var viewer in OnlineObservers) band = Mathf.Max(band, AddAttractor(viewer));
            foreach (var f in school)
            {
                if (f.minPlayers > population) continue;
                if(f.prize) { DriftPrize(f,time); continue; }
                if(f.tideSlot!=0) { SwimTide(f,time,sea); continue; }
                if (time < f.summonedUntil)
                {
                    f.angle += Time.deltaTime * 1.2f;
                    var radialOffset = new Vector3(Mathf.Sin(f.angle), 0, Mathf.Cos(f.angle));
                    var spot = f.summonPoint + radialOffset * .65f;
                    var course = Vector3.Cross(Vector3.up, radialOffset);
                    LunarPass(f,time,Time.deltaTime,ref spot,ref course);
                    spot.y = Mathf.Max(spot.y, Seafloor.Height(spot) + f.length * .55f);
                    SwimTo(f,spot,course,4);
                    if (animate && f.tail) f.tail.localRotation = Quaternion.Euler(0, 26 * Mathf.Sin(time * 9 + f.angle), 0);
                    continue;
                }
                if (f.summonedUntil > 0)
                {
                    f.summonedUntil = 0;
                    f.reroll = true;
                }
                if (f.escort)
                {
                    if(f.body.gameObject.activeSelf) f.body.gameObject.SetActive(false);
                    continue;
                }
                Vector3 eye = ClosestObserver(f, sea);
                float depth = sea - eye.y;
                if (time < f.returnAt) continue;
                if (f.returnAt > 0)
                {
                    f.returnAt = 0;
                    f.reroll = true;
                    f.angle += Mathf.PI;
                    f.assigned = false;
                    Resize(f);
                }
                // Never recycle a swimmer while any crew member can still see it.
                bool active = f.body.gameObject.activeSelf;
                bool watched = active && InObserverView(f.body.position,f.length);
                // Recycle only distant bands to populate arbitrarily deep water with a bounded pool.
                if (!watched && f.zoneEnd - f.zone.startsAt > 34)
                {
                    float start = Mathf.Clamp(depth - 16, f.zone.startsAt + .6f, f.zoneEnd - 32.6f);
                    if (f.depth < start || f.depth >= start + 32)
                    {
                        f.depth = start + Mathf.Repeat(f.depth - start, 32);
                        f.reroll = true;
                        f.assigned = false;
                        f.returning = false;
                    }
                }
                if (Mathf.Abs(depth - f.depth) > band && !watched)
                {
                    if (f.body.gameObject.activeSelf)
                    {
                        f.body.gameObject.SetActive(false);
                        f.reroll = true;
                    }
                    continue;
                }
                Vector3 drift = eye - f.centre;
                drift.y = 0;
                if (!f.assigned || drift.sqrMagnitude > radius * radius)
                {
                    // Search only on relocation. In shallow or bare water retry occasionally.
                    if (time >= f.retryAt)
                    {
                        if (!active && drift.sqrMagnitude > radius * radius) f.reroll = true;
                        Vector2 origin = new(eye.x, eye.z);
                        Vector2 anchor;
                        float canopy = f.zone == zones[0] ? Mathf.Max(f.depth, 6.5f) : f.depth;
                        if (f.kelp && KelpHabitat.TryFindColumn(origin, canopy, f.angle, out var column))
                        {
                            anchor = column.centre;
                            f.depth = Mathf.Max(f.depth, column.topDepth + .65f);
                            f.assigned = true;
                        }
                        else
                        {
                            anchor = Clearing(origin, f.angle);
                            f.assigned = !f.kelp;
                        }
                        var center = new Vector3(anchor.x, 0, anchor.y);
                        // A moving observer changes the orbit, not the fish's current position.
                        if (active && (center-f.centre).sqrMagnitude>.01f) f.returning=true;
                        f.centre = center;
                        f.retryAt = time + 2;
                    }
                }
                f.angle += Time.deltaTime * f.speed * lunarSpeed * Mathf.Lerp(1f, deepSpeedMultiplier, Mathf.Clamp01(f.depth / 100f)) / f.orbit;
                float a = f.angle;
                float bob = Mathf.Sin(time * .8f + a * 3);
                Vector3 radial = new(Mathf.Sin(a), 0, Mathf.Cos(a));
                Vector3 position = f.centre + radial * (f.orbit + .36f * bob);
                position.y = sea + .34f * bob - f.depth;
                Vector3 tangent = Vector3.Cross(Vector3.up, radial) * Mathf.Sign(f.speed);
                if(modifiers!=null && modifiers.flow>0)
                {
                    if(regional.id==Passages.Spiral)
                    {
                        // Bend the orbit, not the persistent school center. Both
                        // position and heading ease back when the foam clears.
                        Vector3 driftFlow=Passages.Stream(regional,modifiers,time,position);
                        position+=driftFlow*1.75f;
                        tangent+=driftFlow*.49f;
                    }
                    else
                    {
                        Vector3 flow=regional.Current(position,modifiers);
                        position+=flow*(3.3f*Mathf.Sin((time-regional.start)*.32f));
                        tangent+=flow*(.54f*Mathf.Cos((time-regional.start)*.32f));
                    }
                }
                bool feeding = f.returning && time < f.feedingUntil;
                int pull = !feeding && f.body.gameObject.activeSelf && attractors.Count > 0
                    ? Attract(f, sea, radial, bob, ref position) : 0;
                if (pull > 0) f.returning = true;
                if (f.returning && f.body.gameObject.activeSelf)
                {
                    if (feeding) position=f.FeedingTarget(radial,bob,time,feedingSeconds);
                    var delta = position - f.body.position;
                    if (delta.sqrMagnitude > .001f) tangent = delta.normalized;
                    float step = Mathf.Max(feedingSpeed, Mathf.Abs(f.speed) * 1.5f) * Time.deltaTime;
                    if (feeding) step *= f.foodSpeed;
                    else if (pull > 0) step *= .45f + .12f * pull;
                    else if (delta.sqrMagnitude <= step * step) f.returning = false;
                    position = Vector3.MoveTowards(f.body.position, position, step);
                }
                else f.returning = false;
                if(f.wary && f.body.gameObject.activeSelf)Remember(f,time,ref position,ref tangent);
                if(f.dazed>time && f.body.gameObject.activeSelf)
                {
                    position=f.body.position;
                    f.returning=true;
                }
                if (f.pelagicBand>=0 && (f.reroll || !f.model))
                    BindSpecies(f, PelagicCatalog.Roll(f.pelagicBand, random));
                float bottom = Seafloor.Height(position) + f.length * .55f;
                if (bottom > sea - f.zone.startsAt - .4f)
                {
                    f.assigned = false;
                    if (f.body.gameObject.activeSelf) f.body.gameObject.SetActive(false);
                    continue;
                }
                position.y = Mathf.Max(position.y, bottom);
                if (f.pelagicBand >= 0)
                {
                    Approach(f, eye, ref position, ref tangent, time, sea);
                }
                LunarPass(f,time,Time.deltaTime,ref position,ref tangent);
                if (f.dart!=Vector3.zero)
                {
                    float floor=Mathf.Max(Seafloor.Height(position)+f.length*.55f,sea-f.zoneEnd+.4f);
                    float ceiling=sea-f.zone.startsAt-.4f;
                    if (floor>ceiling) { position-=f.dart; f.dart=Vector3.zero; }
                    else position.y=Mathf.Clamp(position.y,floor,ceiling);
                }
                if (!active)
                {
                    // Stagger recycled slots and enter from outside every observer's view.
                    // The host retains the same catchable fish index and sends its real pose.
                    if (f.entryAt<=0) f.entryAt=time+.1f+.85f*Mathf.Repeat(f.shoalSlot*.618034f,1);
                    if (time<f.entryAt) continue;
                    if (!TrySchoolEntry(f,eye,position,sea,out var entry))
                    {
                        f.entryAt=time+.35f;
                        continue;
                    }
                    f.entryAt=0;
                    f.returning=(entry-position).sqrMagnitude>.01f;
                    f.feedingUntil=0;
                    f.reefMeal=0;
                    if (f.returning) tangent=(position-entry).normalized;
                    position=entry;
                }
                else if (f.returning && !feeding && pull==0)
                {
                    // Keep the final approach/current offsets from jumping a returning fish.
                    position=Vector3.MoveTowards(f.body.position,position,
                        Mathf.Max(feedingSpeed,Mathf.Abs(f.speed)*1.5f)*Time.deltaTime);
                }
                SwimTo(f,position,tangent+Vector3.up*(.15f*Mathf.Cos(time*.8f+a*3)),f.returning ? feedingSpeed : 2);
                if(netTrials && Wild(f) && Temper(f.shoalSlot)>0)
                    f.body.rotation*=Quaternion.Euler(0,0,(f.speed<0?-1:1)*Mathf.Sin(f.angle*3+.27f)*10.1f);
                if (animate && f.tail) f.tail.localRotation = Quaternion.Euler(0, 26 * Mathf.Sin(time * 9 + a), 0);
                if (!f.body.gameObject.activeSelf) f.body.gameObject.SetActive(true);
            }
        }

        // Wide cone deliberately includes peripheral vision and large silhouettes.
        // Heading comes from the actual diver view, including remote observers.
        internal static bool ObserverCanSee(Vector3 eye,Vector3 forward,Vector3 point,float length)
        {
            var delta=point-eye;
            float distance=delta.magnitude;
            return distance<=Mathf.Max(1.5f,length) ||
                distance<30+length && Vector3.Dot(forward,delta/distance)>-.12f-length/Mathf.Max(1,distance);
        }

        private bool InObserverView(Vector3 point,float length)
        {
            if (OnlineObservers==null)
                return observer && ObserverCanSee(observer.position,observer.forward,point,length);
            foreach(var view in OnlineObservers)
                if(view && ObserverCanSee(view.position,view.forward,point,length)) return true;
            return false;
        }

        private bool TrySchoolEntry(Fish fish,Vector3 eye,Vector3 goal,float sea,out Vector3 point)
        {
            // Prefer the normal habitat whenever it is outside the visible cone.
            point=ClearWater(goal,fish.length);
            if (!InObserverView(point,fish.length)) return true;
            // Otherwise choose a water-clear approach around the diver. Keep the
            // assigned habitat as the goal so kelp fish still swim back to kelp.
            for(int i=0;i<16;i++)
            {
                float phase=fish.angle+i*2.39996f;
                float radius=i<12 ? Mathf.Max(7,fish.length*2+2)+(i%3)*2 : 34+fish.length;
                var candidate=eye+new Vector3(Mathf.Sin(phase)*radius,0,Mathf.Cos(phase)*radius);
                float bottom=Mathf.Max(Seafloor.Height(candidate)+fish.length*.55f,sea-fish.zoneEnd+.4f);
                float ceiling=sea-fish.zone.startsAt-.4f;
                if(bottom>ceiling)continue;
                candidate.y=Mathf.Clamp(goal.y,bottom,ceiling);
                candidate=ClearWater(candidate,fish.length);
                if(candidate.y>ceiling || candidate.y<Mathf.Max(Seafloor.Height(candidate)+fish.length*.55f,sea-fish.zoneEnd+.4f) || InObserverView(candidate,fish.length))continue;
                point=candidate;
                return true;
            }
            // Opposite-facing crews can cover every candidate; retry rather than
            // popping a school into view. No new slots or network messages needed.
            return false;
        }

        private static Vector2 Clearing(Vector2 eye, float phase)
        {
            var ideal = eye + new Vector2(Mathf.Sin(phase), Mathf.Cos(phase)) * 5;
            var cell = KelpHabitat.Cell(eye);
            float size = KelpHabitat.CellSize;
            var best = ideal;
            float nearest = 81;
            for (int z = cell.y - 1; z <= cell.y + 1; z++)
                for (int x = cell.x - 1; x <= cell.x + 1; x++)
                {
                    if (KelpHabitat.ColumnCount(x, z) != 0) continue;
                    Vector2 point = new((x + .5f) * size, (z + .5f) * size);
                    float score = (point - ideal).sqrMagnitude;
                    if (score >= nearest || (point - eye).sqrMagnitude > 100) continue;
                    nearest = score;
                    best = Vector2.Lerp(point, ideal, .2f);
                }
            return best;
        }

        private Vector3 ClosestObserver(Fish fish, float sea)
        {
            if (OnlineObservers == null) return observer ? observer.position : transform.position;
            // Share extra slots even on the nursery shelf, where both crews may be
            // at the same depth but hundreds of metres apart.
            if (!fish.prize && (fish.minPlayers > 1 || fish.zoneEnd - fish.zone.startsAt > 34) && OnlineObservers.Count > 1)
            {
                int viewers = 0;
                for (int i = 0; i < OnlineObservers.Count; i++)
                {
                    Vector3 point = OnlineObservers[i].position;
                    float depth = sea - point.y;
                    if (depth < fish.zone.startsAt-12 || depth > fish.zoneEnd+12) continue;
                    viewers++;
                }
                if (viewers > 0)
                {
                    int index = fish.shoalSlot % viewers;
                    for (int i = 0; i < OnlineObservers.Count; i++)
                    {
                        Vector3 point = OnlineObservers[i].position;
                        float depth = sea - point.y;
                        if (depth < fish.zone.startsAt-12 || depth > fish.zoneEnd+12) continue;
                        if (index-- == 0) return point;
                    }
                }
            }
            Vector3 centre = new(fish.centre.x, sea - fish.depth, fish.centre.z);
            Vector3 nearest = transform.position;
            float shortest = float.PositiveInfinity;
            for (int i = 0; i < OnlineObservers.Count; i++)
            {
                var point = OnlineObservers[i].position;
                float distance = (point - centre).sqrMagnitude;
                if (distance >= shortest) continue;
                shortest = distance;
                nearest = point;
            }
            return nearest;
        }

        private readonly List<FishPose> fishBuffer = new();
        private readonly List<DropPose> dropBuffer = new();

        public FishPose[] CaptureFish()
        {
            var poses = fishBuffer;
            poses.Clear();
            for (int i = 0; i < school.Count; i++)
            {
                var fish = school[i];
                if (!fish.body.gameObject.activeSelf) continue;
                poses.Add(new FishPose { index = i, speciesNumber = fish.species.SpeciesNumber, point = fish.body.position, yaw = fish.body.eulerAngles.y, length = fish.length });
            }
            return poses.ToArray();
        }

        public void ApplyFish(FishPose[] poses)
        {
            foreach (var fish in school) fish.visible = false;
            foreach (var pose in poses)
            {
                if (pose.index < 0 || pose.index >= school.Count) continue;
                var fish = school[pose.index];
                if (fish.pelagicBand >= 0)
                {
                    if (pose.speciesNumber < 1 || pose.speciesNumber > PelagicCatalog.All.Count) continue;
                    BindSpecies(fish, PelagicCatalog.All[pose.speciesNumber-1]);
                }
                fish.visible = true;
                if (fish.length != pose.length)
                {
                    fish.length = pose.length;
                    fish.body.localScale = Vector3.one * ModelScale(pose.length);
                }
            }
            foreach (var fish in school)
                if (fish.body.gameObject.activeSelf != fish.visible) fish.body.gameObject.SetActive(fish.visible);
        }

        // CaptureFish emits ascending pool indices. Match adjacent frames in one pass,
        // without sliding a newly spawned fish across the map from its last location.
        internal void InterpolateFish(FishPose[] from, FishPose[] to, float t)
        {
            int cursor = 0;
            foreach (var pose in to)
            {
                if ((uint)pose.index >= school.Count || !school[pose.index].visible) continue;
                while (cursor < from.Length && from[cursor].index < pose.index) cursor++;
                var start = cursor < from.Length ? from[cursor] : pose;
                if (start.index != pose.index || start.speciesNumber != pose.speciesNumber ||
                    (start.point - pose.point).sqrMagnitude > 25f) start = pose;
                school[pose.index].body.SetPositionAndRotation(ClearWater(Vector3.Lerp(start.point, pose.point, t),pose.length),
                    Quaternion.Euler(0, Mathf.LerpAngle(start.yaw, pose.yaw, t), 0));
            }
        }

        // Loose catches are separate from the population pool. Keep deck drops in boat space.
        // Reserve room above the voluntary drop limit for full packs spilled on death.
        internal const int WorldDropLimit = 256;
        const int VoluntaryDropLimit = 96;
        [SerializeField, Min(10)] private float droppedLifetime = 180f;
        sealed class LooseDrop
        {
            public Transform body,tail;
            public InventorySlot stack;
            public int id;
            public bool swimming;
            internal System.Action<PlayerInventory> tagged;
            public float age,displayLength;
            public Vector3 course;
        }
        private readonly List<LooseDrop> drops = new();
        private readonly Dictionary<int, LooseDrop> mirroredDrops = new();
        private readonly HashSet<int> activeDrops = new();
        private readonly List<int> expiredDrops = new();
        private int nextDropId;

        private Transform CreateDropBody(ItemDefinition species, float length)
        {
            var anchor = new GameObject("Dropped " + species.DisplayName).transform;
            var model = species.HasModel
                ? species.SpawnModel(anchor)
                : GameObject.CreatePrimitive(PrimitiveType.Cube);
            model.transform.SetParent(anchor, false);
            if (species.IsFish)
                foreach (var mesh in model.GetComponentsInChildren<Renderer>(true)) ShadeFish(mesh);
            model.transform.localScale = Vector3.one * (species.IsFish ? ModelScale(length) :
                species.HasModel ? species.HeldScale : .22f);
            foreach (var collider in model.GetComponentsInChildren<Collider>()) collider.enabled = false;
            return anchor;
        }

        private Transform CreateCaughtDrop(ItemDefinition species, float length, ushort appearance)
        {
            var anchor = CreateDropBody(species, length);
            if (species.IsFish) CatchAppearance.Apply(anchor.GetChild(0), appearance);
            return anchor;
        }

        public void StartReplica()
        {
            Replica = true;
            foreach (var drop in drops) if (drop.body) Destroy(drop.body.gameObject);
            drops.Clear();
        }

        public DropPose[] CaptureDrops()
        {
            var poses = dropBuffer;
            poses.Clear();
            foreach (var drop in drops)
                if (drop.body) poses.Add(new DropPose { id = drop.id, species = drop.stack.Item.ItemId,
                    point = drop.body.position, rotation = drop.body.rotation, length = DropLength(drop.stack),
                    appearance = drop.stack.HeldCatch.Appearance, swimming=drop.swimming });
            return poses.ToArray();
        }

        public void ApplyDrops(DropPose[] poses, System.Func<string, ItemDefinition> resolve)
        {
            var active = activeDrops;
            active.Clear();
            drops.Clear();
            foreach (var pose in poses)
            {
                var kind = resolve(pose.species);
                if (!kind) continue;
                active.Add(pose.id);
                if (!mirroredDrops.TryGetValue(pose.id, out var drop))
                {
                    var body = CreateCaughtDrop(kind, pose.length, pose.appearance);
                    body.SetParent(transform, true);
                    drop = new LooseDrop {body=body, id=pose.id, displayLength=pose.length, stack=new InventorySlot(kind, 1, System.Array.Empty<FishCatch>()),
                        swimming=pose.swimming && kind.IsFish, tail=body.GetChild(0).Find("Tail")};
                    mirroredDrops.Add(pose.id, drop);
                }
                drops.Add(drop);
            }
            var removed = expiredDrops;
            removed.Clear();
            foreach (var entry in mirroredDrops)
                if (!active.Contains(entry.Key)) { Destroy(entry.Value.body.gameObject); removed.Add(entry.Key); }
            foreach (int id in removed) mirroredDrops.Remove(id);
        }

        // Drop IDs increase in spawn order; interpolate deck cargo along with the hull.
        internal void InterpolateDrops(DropPose[] from, DropPose[] to, float t)
        {
            int cursor = 0;
            foreach (var pose in to)
            {
                if (!mirroredDrops.TryGetValue(pose.id, out var drop)) continue;
                while (cursor < from.Length && from[cursor].id < pose.id) cursor++;
                var start = cursor < from.Length && from[cursor].id == pose.id ? from[cursor] : pose;
                drop.body.SetPositionAndRotation(DeepWater.FreeWater(Vector3.Lerp(start.point, pose.point, t),pose.length+.45f),
                    Quaternion.Slerp(start.rotation, pose.rotation, t));
            }
        }

        public bool Drop(PlayerInventory inventory, Transform eye, bool swimming)
        {
            if (Replica) return false;
            var slot = inventory.SelectedSlot;
            if (slot == null || slot.Catches.Count == 0 || !slot.Item.HasModel) return false;
            if (drops.Count >= (OnlineObservers != null ? VoluntaryDropLimit : WorldDropLimit)) return false;
            FishCatch fish = slot.HeldCatch;
            Vector3 forward = inventory.transform.forward;
            Vector3 point = eye.position + (swimming ? eye.forward * 1.2f : forward * .8f);
            Transform parent = transform;
            Quaternion rotation = Quaternion.LookRotation(inventory.transform.right);
            if (!swimming)
            {
                if (Physics.Raycast(point, Vector3.down, out var floor, 3f, Player.BoatTestPlayer.EnvironmentMask, QueryTriggerInteraction.Ignore)
                    && (floor.collider.GetComponentInParent<Boats.BoatPrefab>() || floor.point.y>=WaterHeightSampler.Sample(floor.point).height))
                {
                    parent = floor.transform;
                    point = floor.point + floor.normal * (.1f * fish.length);
                    rotation = Quaternion.FromToRotation(Vector3.up, floor.normal) * rotation * Quaternion.Euler(0, 0, 90);
                }
            }
            bool release=swimming || parent==transform;
            if(release)
            {
                float surface=WaterHeightSampler.Sample(point).height;
                float ceiling=surface-Mathf.Max(.28f,fish.length*.32f);
                point.y=swimming ? Mathf.Min(point.y,ceiling) : ceiling;
            }
            if (Boats.DivingBell.Sheltered(eye.position) || Boats.DivingBell.Intersects(point,fish.length+.45f)) return false;
            if(release)point=ClearWater(point,fish.length);
            var dropped=SpawnDrop(new InventorySlot(slot.Item, 1, fish), point, rotation, parent);
            if(release)
            {
                dropped.swimming=true;
                dropped.tail=dropped.body.GetChild(0).Find("Tail");
                // Fan out consecutive releases even when holding the drop key.
                float turn=Mathf.Sin(dropped.id*2.4f)*32;
                var away=Vector3.ProjectOnPlane(point-eye.position,Vector3.up);
                dropped.course=Quaternion.Euler(0,turn,0)*(away.sqrMagnitude>.01f?away.normalized:forward);
            }
            // Only deliberate, single-item drops out under open sky are bait.
            var ocean=OceanRenderer.Active;
            if(!release && ocean && raid.id==0 && Time.time>=nextGull && Exposed(point,ocean.Settings.waterLevel))
            {
                raid=new Swoop{id=nextDropId,point=point,contact=Time.time+Mathf.Max(4,gullDelay)};
                nextGull=raid.contact+8;
            }
            inventory.DropOneFish();
            return true;
        }

        internal void DropCarried(PlayerInventory inventory, bool swimming)
        {
            if (Replica) return;
            Vector3 origin = inventory.transform.position;
            // Leave overflow in the diver's pack. A stack that cannot be
            // represented in the world snapshot must never leave its owner.
            var stacks = inventory.TakeCarriedItems(WorldDropLimit - drops.Count);
            for (int i = 0; i < stacks.Length; i++)
            {
                float angle = i * 2.4f;
                Vector3 point = origin + new Vector3(Mathf.Cos(angle) * .45f, .3f, Mathf.Sin(angle) * .45f);
                Transform parent = transform;
                if (!swimming && Physics.Raycast(point, Vector3.down, out var floor, 1f, Player.BoatTestPlayer.EnvironmentMask, QueryTriggerInteraction.Ignore))
                {
                    point = floor.point + floor.normal * .13f;
                    parent = floor.transform;
                }
                SpawnDrop(stacks[i], point, Quaternion.Euler(0, i * 35, 0), parent);
            }
        }

        // Fish models use metres as their scale. Even the largest catch is well below
        // this bound; a corrupt saved length must never create an enormous renderer.
        internal static bool ValidLength(float length) => length is > 0 and <= 100;
        // Both the imported and procedural fish are authored at 45 cm.
        internal static float ModelScale(float length) => ValidLength(length) ? length / .45f : 1f;

        private static float DropLength(InventorySlot stack)
        {
            if (stack.Catches.Count == 0) return 0;
            float length = stack.Catches[0].length;
            return ValidLength(length) ? length : .45f;
        }

        private LooseDrop SpawnDrop(InventorySlot stack, Vector3 point, Quaternion rotation, Transform parent)
        {
            point.y = Mathf.Max(point.y, Seafloor.Height(point) + .16f);
            Vector3 clear=DeepWater.FreeWater(point,DropLength(stack)+.45f);
            if (clear!=point) { point=clear; parent=transform; }
            var body = CreateCaughtDrop(stack.Item, DropLength(stack), stack.HeldCatch.Appearance);
            body.SetPositionAndRotation(point, rotation);
            body.SetParent(parent, true);
            var drop=new LooseDrop {body=body,stack=stack,id=++nextDropId};
            drops.Add(drop);
            Destroy(body.gameObject, droppedLifetime);
            return drop;
        }

        // A downward ray from the camera can clip the top of the player's own capsule.
        // Ignore that capsule while keeping the hull and other obstacles solid.
        private readonly RaycastHit[] blockers = new RaycastHit[8];
        internal bool Obstructed(Transform eye, Vector3 delta)=>ObstructedFrom(eye,eye.position,delta);
        internal bool ObstructedFrom(Transform eye,Vector3 origin,Vector3 delta)
        {
            var sea=OceanRenderer.Active;
            float length=delta.magnitude;
            var direction=delta.normalized;
            for (float d = 1; d < length; d += 1)
            {
                Vector3 sample = origin + direction*d;
                if (sample.y < Seafloor.Height(sample)) return true;
                if(sea && sea.ReefAt(sample,0,out var cliff) && sample.y<cliff.crown.y)return true;
                if (sea && sea.HasFloor && sample.y<sea.Settings.waterLevel-2 &&
                    DeepWater.ClearStone(sample,0)!=sample) return true;
            }
            int count = Physics.RaycastNonAlloc(origin, direction, blockers, length,
                Player.BoatTestPlayer.EnvironmentMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!eye.IsChildOf(blockers[i].collider.transform)) return true;
            return false;
        }

        internal int DropId(int index) => drops[index].id;
        internal Vector3 TargetCrown(int index)
        {
            var f=school[index];
            return f.body.position + Vector3.up*(f.length*.25f+.08f);
        }

        internal int TargetSpecies(int index) => school[index].species.SpeciesNumber;

        public ItemDefinition FindDrop(Transform eye, float reach, float minDot, out int index, FishingProfile diver = null, int requested = 0)
        {
            index = -1;
            for (int i = drops.Count - 1; i >= 0; i--)
            {
                if (requested != 0 && drops[i].id != requested) continue;
                var body = drops[i].body;
                if (!body) continue;
                if (diver && !diver.CanReach(body.position)) continue;
                Vector3 delta = body.position - eye.position;
                if (delta.sqrMagnitude > reach * reach) continue;
                float dot = Vector3.Dot(eye.forward, delta.normalized);
                if (dot < minDot || Obstructed(eye, delta)) continue;
                index = i;
                minDot = dot;
            }
            return index >= 0 ? drops[index].stack.Item : null;
        }

        public bool PickUp(int index, PlayerInventory inventory) => PickUp(index, inventory, out _, out _, out _);

        internal bool PickUp(int index, PlayerInventory inventory, out Vector3 point, out ItemDefinition lifted, out FishCatch specimen)
        {
            point = default;
            lifted = null;
            specimen = default;
            if (Replica || index < 0 || index >= drops.Count) return false;
            var drop = drops[index];
            if (!drop.body) return false;
            point = drop.body.position;
            if (inventory.TryGetComponent<FishingProfile>(out var diver) && !diver.CanReach(drop.body.position)) return false;
            var stack = drop.stack;
            var original = stack.HeldCatch;
            int recovered = 0;
            if (stack.Item.IsFish)
            {
                while (stack.Catches.Count > 0 &&
                    inventory.RecoverFish(stack.Item, stack.HeldCatch))
                {
                    stack.Remove(1);
                    recovered++;
                }
            }
            else
            {
                recovered = stack.Quantity - inventory.AddItem(stack.Item, stack.Quantity);
                stack.Remove(recovered);
            }
            if (stack.IsEmpty)
            {
                drop.tagged?.Invoke(inventory);
                lifted = stack.Item;
                specimen = original;
                drops.RemoveAt(index);
                Destroy(drop.body.gameObject);
            }
            return recovered > 0;
        }

        [SerializeField, Range(1, 4)] private float deepSpeedMultiplier = 2.25f;
        [SerializeField, Range(.4f, 1)] private float deepReachFraction = .73f;

        public int FindTarget(Transform eye, float reach, float minDot, FishingProfile diver = null, int requested = -1, bool forGuide = false)
        {
            float difficulty = Mathf.Clamp01((WaterHeightSampler.Sample(eye.position).height - eye.position.y) / 100f);
            reach *= Mathf.Lerp(1, deepReachFraction, difficulty)*(OceanRenderer.BloodMoon?.87f:1);
            minDot = Mathf.Lerp(minDot, 1f, difficulty * .55f);
            int target = -1;
            if (requested >= school.Count || requested < -1) return -1;
            int end = requested < 0 ? school.Count : requested + 1;
            for (int i = Mathf.Max(0, requested); i < end; i++)
            {
                var fish = school[i];
                if (!fish.body.gameObject.activeSelf) continue;
                if (diver && (fish.zone.startsAt >= diver.DepthLimit || !diver.CanReach(fish.body.position))) continue;
                if (forGuide && (fish.falseBait || Resistance(i,diver,false,false)!=null)) continue;
                Vector3 delta = fish.body.position - eye.position;
                // Aim along the flank, including when the centre of a trophy is out of reach.
                if (fish.length > 1)
                {
                    var axis=fish.body.forward;
                    float projection=Vector3.Dot(axis,eye.forward);
                    float offset=(projection*Vector3.Dot(delta,eye.forward)-Vector3.Dot(axis,delta)) /
                        Mathf.Max(.001f,1-projection*projection);
                    delta+=axis*Mathf.Clamp(offset,-fish.length*.35f,fish.length*.35f);
                }
                if (delta.sqrMagnitude > reach * reach) continue;
                float dot = Vector3.Dot(eye.forward, delta.normalized);
                if (dot < minDot || Obstructed(eye, delta)) continue;
                target = i;
                minDot = dot;
            }
            return target;
        }

        internal bool BigQuestTarget(int index, FishingProfile diver)
        {
            if (!diver.LookingForBigFish || diver.UsingVacuum) return false;
            var fish = school[index];
            if (RequiredNet(fish.species.SpeciesNumber) > diver.NetLevel + 2) return false;
            var point = fish.body.position;
            return diver.CountsAsBig(fish.length, WaterHeightSampler.Sample(point).height - point.y);
        }

        internal bool BroadbackAt(int index)
        {
            var f = school[index];
            return FishCatch.Broadback(f.length, WaterHeightSampler.Sample(f.body.position).height - f.body.position.y);
        }

        internal float LengthAt(int index) => school[index].length;
        internal Vector3 PositionAt(int index) => school[index].body.position;

        internal Transform GuideFish(Transform eye, FishingProfile diver, ref int previous)
        {
            // Keep a near, visible fish through small head movements. Deliberately
            // aiming at another fish takes priority. Never track a lost pool slot
            // through a wall or beyond the player's suit and net limits.
            int index = FindTarget(eye, 6, -.3f, diver, forGuide:true);
            if (previous >= 0 && index != previous &&
                FindTarget(eye, 7, .55f, diver, previous, forGuide:true) >= 0)
            {
                float Aim(int i) => Vector3.Dot(eye.forward,(school[i].body.position-eye.position).normalized);
                if (index < 0 || Aim(index) < Aim(previous) + .045f) index = previous;
            }
            if (index < 0) index = FindTarget(eye, 15, -1, diver, forGuide:true);
            previous = index;
            return index < 0 ? null : school[index].body;
        }

        public ItemDefinition SpeciesAt(int index) => school[index].species;

        private readonly List<Fish> escorts = new();

        internal void ReefSchool(Vector3 point, Quaternion heading, int count, float until,bool midnight=false)
        {
            escorts.Clear();
            var levels = BiomeCatalog.Current;
            int band = System.Array.IndexOf(levels.levels, levels.At(OceanRenderer.Active.Settings.waterLevel-point.y));
            if(midnight)band=Mathf.Min(1,levels.levels.Length-1);
            foreach (var fish in school)
            {
                if (escorts.Count>=count) break;
                if (!fish.escort || fish.body.gameObject.activeSelf ||
                    fish.summonedUntil>Time.time || fish.returnAt>Time.time) continue;
                int family = escorts.Count%5;
                BindSpecies(fish,PelagicCatalog.All[band*PelagicCatalog.PerBand+(family+1)*PelagicCatalog.Variants-1]);
                fish.summonedUntil=until;
                fish.assigned=fish.returning=false;
                fish.retryAt=0;
                escorts.Add(fish);
            }
            FollowReef(point,heading,midnight);
            foreach (var fish in escorts)
            {
                fish.body.position=ClearWater(fish.summonPoint,fish.length);
                fish.body.gameObject.SetActive(true);
            }
        }

        internal void FollowReef(Vector3 point, Quaternion heading,bool midnight=false)
        {
            for(int i=0;i<escorts.Count;i++)
            {
                var fish=escorts[i];
                if(fish.summonedUntil<=Time.time) continue;
                if(midnight)
                {
                    var target=point+heading*new Vector3((i-1)*1.38f,.34f,.59f-i*.88f);
                    target.y=Mathf.Max(target.y,Seafloor.Height(target)+1.06f);
                    fish.summonPoint=Boats.DivingBell.Outside(target,1.4f);
                }
                else fish.summonPoint=point+heading*new Vector3((i%2==0 ? 1:-1)*3.62f,1.44f,1.62f-i*1.67f);
            }
        }

        // Reuse a networked fish slot so the test fish can be caught and replicated normally.
        internal bool PlaceSupply(ItemDefinition item,Transform eye)
        {
            if(Replica || !item || !item.Consumable || !item.CanLeavePack || !item.HasModel || item.IsFish ||
                drops.Count>=VoluntaryDropLimit)return false;
            Vector3 point=eye.position+eye.forward*1.35f;
            if(Boats.DivingBell.Intersects(point,1) || Obstructed(eye,point-eye.position))return false;
            SpawnDrop(new InventorySlot(item,1),point,Quaternion.LookRotation(eye.right),transform);
            return true;
        }

        internal bool Summon(ItemDefinition species, Transform eye)
        {
            if (Replica || !species || !species.IsFish) return false;
            Fish chosen = null;
            float farthest = -1;
            foreach (var fish in school)
            {
                bool matches = species.SpeciesNumber > 0
                    ? fish.pelagicBand == PelagicCatalog.Band(species.SpeciesNumber-1)
                    : fish.species == species;
                if (fish.prize || fish.tideSlot!=0 || fish.minPlayers > population || fish.escort || !matches || fish.summonedUntil > Time.time) continue;
                if (!fish.body.gameObject.activeSelf) { chosen = fish; break; }
                float distance = (fish.body.position - eye.position).sqrMagnitude;
                if (distance <= farthest) continue;
                chosen = fish;
                farthest = distance;
            }
            if (chosen == null) return false;
            Vector3 spot = eye.position + eye.forward * 2.2f;
            float sea = WaterHeightSampler.Sample(spot).height;
            spot.y = Mathf.Clamp(spot.y, Seafloor.Height(spot) + chosen.length * .55f, sea - 1.2f);
            if (spot.y < Seafloor.Height(spot) + chosen.length * .55f || Obstructed(eye, spot - eye.position)) return false;
            if (species.SpeciesNumber > 0) BindSpecies(chosen, species);
            chosen.summonPoint = spot;
            chosen.summonedUntil = Time.time + 30;
            chosen.retryAt = chosen.returnAt = 0;
            chosen.assigned = chosen.returning = false;
            chosen.body.position = ClearWater(spot,chosen.length);
            chosen.body.gameObject.SetActive(true);
            return true;
        }

        [SerializeField, Min(.1f)] private float netRadius = 4f;
        internal float NetRadius => netRadius;

        // Only the authority sweeps, after a successful aimed catch. Each accepted fish
        // leaves the active pool immediately, so it cannot be taken twice.
        internal int SweepNet(Transform eye, PlayerInventory inventory, FishingProfile diver)
        {
            if (Replica || !inventory.NetEquipped) return 0;
            int extra = 0;
            while (extra + 1 < diver.NetCatchLimit && inventory.CanFitFish)
            {
                int nearest = -1;
                float best = netRadius * netRadius*(OceanRenderer.BloodMoon?.76f:1);
                for (int i = 0; i < school.Count; i++)
                {
                    var fish = school[i];
                    if (!fish.body.gameObject.activeSelf || fish.prize || fish.zone.startsAt >= diver.DepthLimit) continue;
                    Vector3 delta = fish.body.position - eye.position;
                    if (delta.sqrMagnitude > best || !diver.CanReach(fish.body.position) || Obstructed(eye, delta)) continue;
                    if (Resistance(i,diver,false,false)!=null) continue;
                    nearest = i;
                    best = delta.sqrMagnitude;
                }
                if (nearest < 0 || !Catch(nearest, inventory)) break;
                extra++;
            }
            return extra;
        }

        internal static int RequiredNet(int number)
        {
            if(number<=PelagicCatalog.Edition || (number-1)%PelagicCatalog.Variants<17) return 0;
            int band=PelagicCatalog.Band(number-1);
            return band<1 ? 0 : band+((number-1)%25>=23 ? 2 : 0);
        }
        internal static float GuardRisk(FishRarity rarity,int value,int typical,bool prize)
        {
            float premium=Mathf.InverseLerp(.91f,1.26f,(float)value/Mathf.Max(1,typical));
            return Mathf.Clamp01(.56f*premium+.14f*(int)rarity+(prize?.33f:0));
        }

        internal float RichShoal(FishingProfile diver,Vector3 eye,out Vector3 center)
        {
            float best=0;
            center=default;
            float level=OceanRenderer.Active.Settings.waterLevel;
            foreach(var f in school)
            {
                if(!f.body || !f.body.gameObject.activeSelf || f.falseBait)continue;
                var p=f.body.position;
                if((p-eye).sqrMagnitude>13*13 || !diver.CanReach(p))continue;
                float depth=level-p.y;
                int value=f.species.Price(f.length,depth);
                float risk=GuardRisk(f.species.Rarity,value,BiomeCatalog.Current.At(depth).catchValue,f.prize);
                if(risk<=best)continue;
                center=p;
                best=risk;
            }
            return best;
        }

        // Both the reticle and the server must agree when even a fully
        // ranked net needs a second stroke. The fish can cross 18 m in view.
        internal bool DeepTrophy(int index,FishingProfile diver,bool pump)
        {
            if(pump || !diver || diver.Learning || index<0 || index>=school.Count)return false;
            var f=school[index];
            return f.species.Rarity==FishRarity.Exceptional && OceanRenderer.Active &&
                OceanRenderer.Active.Settings.waterLevel-f.body.position.y>=18;
        }

        internal string Resistance(int index,FishingProfile diver,bool pump,bool strike)
        {
            if(index<0 || index>=school.Count || !diver)return null;
            var f=school[index];
            int rank=RequiredNet(f.species.SpeciesNumber);
            bool trophy=DeepTrophy(index,diver,pump);
            if(!trophy && (rank==0 || (pump ? diver.Cargo.speedLevel : diver.NetLevel)>=rank))return null;
            if(!pump && diver.NetLevel+2>=rank)
            {
                if(f.dazed>Time.time) return null;
                if(strike && !Replica){f.dazed=Time.time+3;return "Quick! Scoop again in 3 seconds";}
                return "Scoop twice in 3 seconds";
            }
            int owned=pump ? diver.Cargo.speedLevel : diver.NetLevel;
            return $"{UpgradeWarning(pump)}   ·   {UpgradeHint(rank,pump,owned,trophy)}";
        }

        internal static string UpgradeWarning(bool pump) =>
            pump ? "Requires bigger vacuum" : "Requires bigger net";

        internal static string UpgradeHint(int rank,bool pump,int owned,bool trophy=false)
        {
            if(trophy && !pump)return $"Net {rank-2}+   /   Scoop twice in 3 s   /   Yours {owned}";
            return pump ? $"Vacuum power {rank}   ·   You have {owned}" :
                $"Net {rank-2} for 2 scoops or {rank} for 1   ·   Yours {owned}";
        }

        public bool Catch(int index, PlayerInventory inventory, FishingProfile vacuum = null) =>
            Catch(index, inventory, vacuum, out _);

        internal bool Catch(int index, PlayerInventory inventory, FishingProfile vacuum, out FishCatch specimen)
        {
            LureSprung=false;
            specimen=default;
            if (Replica || index < 0 || index >= school.Count) return false;
            Fish fish = school[index];
            if (!fish.body.gameObject.activeSelf) return false;
            if (inventory.TryGetComponent<FishingProfile>(out var diver) &&
                (fish.zone.startsAt >= diver.DepthLimit || !diver.CanReach(fish.body.position))) return false;
            float surface = WaterHeightSampler.Sample(fish.body.position).height;
            float depth = Mathf.Max(0, surface - fish.body.position.y);
            if (diver) diver.CatchPoint = fish.body.position + Vector3.up * (fish.length * .25f + .09f);
            if(Resistance(index,diver,vacuum,false)!=null)return false;
            specimen=new FishCatch(fish.species,fish.length,depth);
            if(fish.prize)
            {
                if(!diver) return false;
                if(fish.falseBait && BiteLure?.Invoke(diver,fish.body.position)==true)
                {
                    fish.body.gameObject.SetActive(false);
                    fish.returnAt=Time.time+prizeRespawn;
                    LureSprung=true;
                    return false;
                }
                specimen.corrupted=depth>=30;
                specimen.price=(int)System.Math.Min(int.MaxValue,(specimen.price*135L+99)/100);
            }
            if(fish.tideSlot>0)
            {
                if(Replica || !regional.Active(Time.time) || !diver || diver.Level<modifiers.level) return false;
                if(!Passages.Stamp(ref specimen,regional,modifiers,Time.time,fish.body.position,fish.tideSlot))return false;
            }
            specimen.RollMutation(UnityEngine.Random.Range(0,10000));
            bool caught=vacuum ? vacuum.StoreCatch(fish.species,specimen) : inventory.AddSpecimen(fish.species,specimen);
            if (!caught) return false;
            fish.dazed=0;fish.wary=null;
            fish.summonedUntil = 0;
            fish.body.gameObject.SetActive(false);
            fish.returning = false;
            if(diver)Landing?.Invoke(diver,fish.species,specimen);
            if (diver && !diver.Learning && specimen.Heavy(fish.species)) Distress?.Invoke(diver,fish.body.position);
            fish.returnAt = fish.prize ? Time.time+prizeRespawn : fish.tideSlot>0 ? regional.start+regional.seconds : Time.time + fish.zone.respawnSeconds;
            return true;
        }
    }
}

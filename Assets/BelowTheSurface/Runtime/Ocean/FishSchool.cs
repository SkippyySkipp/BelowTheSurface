using System.Collections.Generic;
using BelowTheSurface.Inventory;
using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Ocean
{
    /// <summary>Each zone starts at its threshold and ends at the next. The last has no floor.</summary>
    public sealed class FishSchool : MonoBehaviour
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
        }

        [SerializeField] private Transform observer;
        [SerializeField] private Zone[] zones;
        [SerializeField, Min(.1f)] private float cruiseSpeed = .85f;
        [SerializeField, Min(6)] private float radius = 11f;
        [SerializeField, Range(0, 5)] private int kelpFishPerZone = 3;
        public IReadOnlyList<Zone> Zones => zones;
        public IReadOnlyList<Transform> OnlineObservers { get; set; }
        public bool Replica { get; private set; }

        [System.Serializable]
        public struct FishPose
        {
            public int index;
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
        }

        private sealed class Fish
        {
            public Transform body, tail;
            public ItemDefinition species;
            public Zone zone;
            public Vector3 centre;
            public float angle, orbit, speed, depth, length, returnAt;
            public Vector3 nextPoint;
            public float nextYaw;
            public bool visible;
            public bool kelp, kelpAssigned;
        }

        private readonly List<Fish> school = new();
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
                        CreateFish(item, zone, depth, j, false);
                    }
                }
            }

            // Append the kelp fish after all original indices so existing co-op
            // fish snapshots still refer to the same species.
            for (int i = 0; i < zones.Length; i++)
            {
                Zone zone = zones[i];
                float end = i + 1 < zones.Length ? zones[i + 1].startsAt : zone.startsAt + 32;
                var eligible = new List<ItemDefinition>();
                foreach (var population in zone.populations)
                    if (population.species && population.species.IsFish && population.species.HeldModel && population.count > 0)
                        eligible.Add(population.species);
                if (eligible.Count == 0) continue;

                for (int j = 0; j < kelpFishPerZone; j++)
                {
                    float t = (j + Range(.25f, .75f)) / kelpFishPerZone;
                    float depth = Mathf.Lerp(zone.startsAt + (i == 0 ? 4.4f : .9f), end - .9f, t);
                    CreateFish(eligible[j % eligible.Count], zone, depth, j, true);
                }
            }
        }

        private void CreateFish(ItemDefinition item, Zone zone, float depth, int index, bool kelp)
        {
            Transform body = Instantiate(item.HeldModel, transform, false).transform;
            foreach (var mesh in body.GetComponentsInChildren<Renderer>())
                mesh.shadowCastingMode = ShadowCastingMode.Off;
            var fish = new Fish
            {
                body = body, tail = body.Find("Tail"), species = item, zone = zone,
                depth = depth, angle = school.Count * 2.39996f,
                orbit = kelp ? Range(2.2f, 3.5f) : Range(3.4f, radius),
                speed = cruiseSpeed * Range(.65f, 1.23f) * (index % 2 == 0 ? 1 : -1),
                centre = transform.position, kelp = kelp
            };
            Resize(fish);
            school.Add(fish);
            body.gameObject.SetActive(false);
        }

        private void Resize(Fish fish)
        {
            fish.length = Range(fish.zone.length.x, fish.zone.length.y);
            fish.body.localScale = Vector3.one * (fish.length / .45f);
        }

        private void Update()
        {
            foreach (var drop in drops)
            {
                if (!drop.body || !drop.stack.Item.IsFish) continue;
                float angle = Time.time * 6f + drop.id;
                float beat = Mathf.Max(0f, Mathf.Sin(angle));
                if (beat == 0 && Mathf.Sin(angle - Time.deltaTime * 6f) > 0)
                    Player.DiveAudio.Play("Flop", .36f, drop.body.position);
                var model = drop.body.GetChild(0);
                model.localPosition = Vector3.up * (.06f * beat * beat);
                model.localRotation = Quaternion.Euler(0, 0, 26f * beat * Mathf.Sin(Time.time * 14f + drop.id));
            }
            if (Replica)
            {
                float blend = 1 - Mathf.Exp(-Time.deltaTime * 15);
                foreach (var fish in school)
                {
                    if (!fish.visible) continue;
                    fish.body.position = Vector3.Lerp(fish.body.position, fish.nextPoint, blend);
                    fish.body.rotation = Quaternion.Slerp(fish.body.rotation, Quaternion.Euler(0, fish.nextYaw, 0), blend);
                    if (fish.tail) fish.tail.localRotation = Quaternion.Euler(0, 26 * Mathf.Sin(Time.time * 9 + fish.angle), 0);
                }
                return;
            }
            for (int i = drops.Count - 1; i >= 0; i--)
                if (!drops[i].body) drops.RemoveAt(i);
            float time = Time.time;
            var ocean = OceanRenderer.Active;
            float sea = ocean && ocean.Settings ? ocean.Settings.waterLevel : 0;
            foreach (var f in school)
            {
                Vector3 eye = ClosestObserver(f, sea);
                float depth = sea - eye.y;
                if (time < f.returnAt) continue;
                if (f.returnAt > 0)
                {
                    f.returnAt = 0;
                    f.angle += Mathf.PI;
                    Resize(f);
                }
                // Recycle only distant bands to populate arbitrarily deep water with a bounded pool.
                if (f.zone == zones[zones.Length - 1])
                {
                    float start = Mathf.Max(f.zone.startsAt, depth - 16);
                    if (f.depth < start || f.depth >= start + 32)
                        f.depth = start + Mathf.Repeat(f.depth - start, 32);
                }
                if (Mathf.Abs(depth - f.depth) > 16)
                {
                    if (f.body.gameObject.activeSelf) f.body.gameObject.SetActive(false);
                    continue;
                }
                Vector3 drift = eye - f.centre;
                drift.y = 0;
                if (f.kelp && (!f.kelpAssigned || drift.sqrMagnitude > radius * radius))
                {
                    if (KelpHabitat.TryFindColumn(new Vector2(eye.x, eye.z), f.depth, f.angle, out var column))
                    {
                        f.centre = new Vector3(column.centre.x, f.centre.y, column.centre.y);
                        f.kelpAssigned = true;
                    }
                    else
                    {
                        f.centre += drift;
                        f.kelpAssigned = false;
                    }
                }
                else if (drift.sqrMagnitude > radius * radius * 2.25f) f.centre += drift;
                f.angle += Time.deltaTime * f.speed * Mathf.Lerp(1f, deepSpeedMultiplier, Mathf.Clamp01(f.depth / 100f)) / f.orbit;
                float a = f.angle;
                float bob = Mathf.Sin(time * .8f + a * 3);
                Vector3 radial = new(Mathf.Sin(a), 0, Mathf.Cos(a));
                Vector3 position = f.centre + radial * (f.orbit + .36f * bob);
                position.y = sea + .34f * bob - f.depth;
                Vector3 tangent = Vector3.Cross(Vector3.up, radial) * Mathf.Sign(f.speed);
                f.body.SetPositionAndRotation(position, Quaternion.LookRotation(tangent + Vector3.up * (.15f * Mathf.Cos(time * .8f + a * 3))));
                if (f.tail) f.tail.localRotation = Quaternion.Euler(0, 26 * Mathf.Sin(time * 9 + a), 0);
                if (!f.body.gameObject.activeSelf) f.body.gameObject.SetActive(true);
            }
        }

        private Vector3 ClosestObserver(Fish fish, float sea)
        {
            if (OnlineObservers == null) return observer ? observer.position : transform.position;
            Vector3 centre = new(fish.centre.x, sea - fish.depth, fish.centre.z);
            Vector3 nearest = transform.position;
            float shortest = float.PositiveInfinity;
            foreach (var eye in OnlineObservers)
            {
                float distance = (eye.position - centre).sqrMagnitude;
                if (distance >= shortest) continue;
                shortest = distance;
                nearest = eye.position;
            }
            return nearest;
        }

        public FishPose[] CaptureFish()
        {
            var poses = new List<FishPose>();
            for (int i = 0; i < school.Count; i++)
            {
                var fish = school[i];
                if (!fish.body.gameObject.activeSelf) continue;
                poses.Add(new FishPose { index = i, point = fish.body.position, yaw = fish.body.eulerAngles.y, length = fish.length });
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
                fish.visible = true;
                fish.nextPoint = pose.point;
                fish.nextYaw = pose.yaw;
                if (fish.length != pose.length)
                {
                    fish.length = pose.length;
                    fish.body.localScale = Vector3.one * (pose.length / .45f);
                }
                if (!fish.body.gameObject.activeSelf || Vector3.Distance(fish.body.position, pose.point) > 5f)
                    fish.body.SetPositionAndRotation(pose.point, Quaternion.Euler(0, pose.yaw, 0));
            }
            foreach (var fish in school)
                if (fish.body.gameObject.activeSelf != fish.visible) fish.body.gameObject.SetActive(fish.visible);
        }

        // Loose catches are separate from the population pool. Keep deck drops in boat space.
        [SerializeField, Min(10)] private float droppedLifetime = 180f;
        private readonly List<(Transform body, InventorySlot stack, int id)> drops = new();
        private readonly Dictionary<int, Transform> mirroredDrops = new();
        private int nextDropId;

        private static Transform CreateDropBody(ItemDefinition species, float length)
        {
            var anchor = new GameObject("Dropped " + species.DisplayName).transform;
            var model = species.HeldModel
                ? Instantiate(species.HeldModel, anchor, false)
                : GameObject.CreatePrimitive(PrimitiveType.Cube);
            model.transform.SetParent(anchor, false);
            model.transform.localScale = Vector3.one * (species.IsFish && length > 0 ? length / .45f :
                species.HeldModel ? species.HeldScale : .22f);
            foreach (var collider in model.GetComponentsInChildren<Collider>()) collider.enabled = false;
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
            var poses = new List<DropPose>();
            foreach (var drop in drops)
                if (drop.body) poses.Add(new DropPose { id = drop.id, species = drop.stack.Item.ItemId,
                    point = drop.body.position, rotation = drop.body.rotation, length = DropLength(drop.stack) });
            return poses.ToArray();
        }

        public void ApplyDrops(DropPose[] poses, System.Func<string, ItemDefinition> resolve)
        {
            var active = new HashSet<int>();
            drops.Clear();
            foreach (var pose in poses)
            {
                var kind = resolve(pose.species);
                if (!kind) continue;
                active.Add(pose.id);
                if (!mirroredDrops.TryGetValue(pose.id, out var body))
                {
                    body = CreateDropBody(kind, pose.length);
                    body.SetParent(transform, true);
                    mirroredDrops.Add(pose.id, body);
                }
                body.SetPositionAndRotation(pose.point, pose.rotation);
                drops.Add((body, new InventorySlot(kind, 1, System.Array.Empty<FishCatch>()), pose.id));
            }
            var removed = new List<int>();
            foreach (var entry in mirroredDrops)
                if (!active.Contains(entry.Key)) { Destroy(entry.Value.gameObject); removed.Add(entry.Key); }
            foreach (int id in removed) mirroredDrops.Remove(id);
        }

        public bool Drop(PlayerInventory inventory, Transform eye, bool swimming)
        {
            var slot = inventory.SelectedSlot;
            if (slot == null || slot.Catches.Count == 0 || !slot.Item.HeldModel) return false;
            if (OnlineObservers != null && drops.Count >= 96) return false;
            FishCatch fish = slot.Catches[slot.Catches.Count - 1];
            Vector3 forward = inventory.transform.forward;
            Vector3 point = eye.position + (swimming ? eye.forward * 1.2f : forward * .8f);
            Transform parent = transform;
            Quaternion rotation = Quaternion.LookRotation(inventory.transform.right);
            if (!swimming)
            {
                if (Physics.Raycast(point, Vector3.down, out var floor, 3f, ~0, QueryTriggerInteraction.Ignore))
                {
                    parent = floor.transform;
                    point = floor.point + floor.normal * (.1f * fish.length);
                    rotation = Quaternion.FromToRotation(Vector3.up, floor.normal) * rotation * Quaternion.Euler(0, 0, 90);
                }
                else point.y = WaterHeightSampler.Sample(point).height - .18f;
            }
            SpawnDrop(new InventorySlot(slot.Item, 1, fish), point, rotation, parent);
            inventory.DropOneFish();
            return true;
        }

        internal void DropCarried(PlayerInventory inventory, bool swimming)
        {
            if (Replica) return;
            Vector3 origin = inventory.transform.position;
            var stacks = inventory.TakeCarriedItems();
            for (int i = 0; i < stacks.Length; i++)
            {
                float angle = i * 2.4f;
                Vector3 point = origin + new Vector3(Mathf.Cos(angle) * .45f, .3f, Mathf.Sin(angle) * .45f);
                Transform parent = transform;
                if (!swimming && Physics.Raycast(point, Vector3.down, out var floor, 1f, ~0, QueryTriggerInteraction.Ignore))
                {
                    point = floor.point + floor.normal * .13f;
                    parent = floor.transform;
                }
                SpawnDrop(stacks[i], point, Quaternion.Euler(0, i * 35, 0), parent);
            }
        }

        private static float DropLength(InventorySlot stack) =>
            stack.Catches.Count > 0 ? stack.Catches[0].length : 0;

        private void SpawnDrop(InventorySlot stack, Vector3 point, Quaternion rotation, Transform parent)
        {
            var body = CreateDropBody(stack.Item, DropLength(stack));
            body.SetPositionAndRotation(point, rotation);
            body.SetParent(parent, true);
            drops.Add((body, stack, ++nextDropId));
            Destroy(body.gameObject, droppedLifetime);
        }

        // A downward ray from the camera can clip the top of the player's own capsule.
        // Ignore that capsule while keeping the hull and other obstacles solid.
        private readonly RaycastHit[] blockers = new RaycastHit[8];
        private bool Obstructed(Transform eye, Vector3 delta)
        {
            int count = Physics.RaycastNonAlloc(eye.position, delta.normalized, blockers, delta.magnitude,
                ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!eye.IsChildOf(blockers[i].collider.transform)) return true;
            return false;
        }

        public ItemDefinition FindDrop(Transform eye, float reach, float minDot, out int index)
        {
            index = -1;
            for (int i = drops.Count - 1; i >= 0; i--)
            {
                var body = drops[i].body;
                if (!body) continue;
                Vector3 delta = body.position - eye.position;
                if (delta.sqrMagnitude > reach * reach) continue;
                float dot = Vector3.Dot(eye.forward, delta.normalized);
                if (dot < minDot || Obstructed(eye, delta)) continue;
                index = i;
                minDot = dot;
            }
            return index >= 0 ? drops[index].stack.Item : null;
        }

        public bool PickUp(int index, PlayerInventory inventory)
        {
            var drop = drops[index];
            if (Replica || !drop.body) return false;
            var stack = drop.stack;
            int recovered = 0;
            if (stack.Item.IsFish)
            {
                while (stack.Catches.Count > 0 &&
                    inventory.RecoverFish(stack.Item, stack.Catches[stack.Catches.Count - 1]))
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
                drops.RemoveAt(index);
                Destroy(drop.body.gameObject);
            }
            return recovered > 0;
        }

        [SerializeField, Range(1, 4)] private float deepSpeedMultiplier = 2.25f;
        [SerializeField, Range(.4f, 1)] private float deepReachFraction = .73f;

        public int FindTarget(Transform eye, float reach, float minDot)
        {
            float difficulty = Mathf.Clamp01((WaterHeightSampler.Sample(eye.position).height - eye.position.y) / 100f);
            reach *= Mathf.Lerp(1, deepReachFraction, difficulty);
            minDot = Mathf.Lerp(minDot, 1f, difficulty * .55f);
            int target = -1;
            for (int i = 0; i < school.Count; i++)
            {
                var fish = school[i];
                if (!fish.body.gameObject.activeSelf) continue;
                Vector3 delta = fish.body.position - eye.position;
                if (delta.sqrMagnitude > reach * reach) continue;
                float dot = Vector3.Dot(eye.forward, delta.normalized);
                if (dot < minDot || Obstructed(eye, delta)) continue;
                target = i;
                minDot = dot;
            }
            return target;
        }

        public ItemDefinition SpeciesAt(int index) => school[index].species;

        public bool Catch(int index, PlayerInventory inventory, FishingProfile vacuum = null)
        {
            if (index < 0 || index >= school.Count) return false;
            Fish fish = school[index];
            if (!fish.body.gameObject.activeSelf) return false;
            float surface = WaterHeightSampler.Sample(fish.body.position).height;
            float depth = Mathf.Max(0, surface - fish.body.position.y);
            bool caught = vacuum ? vacuum.StoreCatch(fish.species, new FishCatch(fish.species, fish.length, depth))
                : inventory.AddFish(fish.species, fish.length, depth);
            if (!caught) return false;
            fish.body.gameObject.SetActive(false);
            fish.returnAt = Time.time + fish.zone.respawnSeconds;
            return true;
        }
    }
}

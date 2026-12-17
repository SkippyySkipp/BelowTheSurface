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
        public IReadOnlyList<Zone> Zones => zones;

        private sealed class Fish
        {
            public Transform body, tail;
            public ItemDefinition species;
            public Zone zone;
            public Vector3 centre;
            public float angle, orbit, speed, depth, length, returnAt;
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
                        Transform body = Instantiate(item.HeldModel, transform, false).transform;
                        foreach (var mesh in body.GetComponentsInChildren<Renderer>())
                            mesh.shadowCastingMode = ShadowCastingMode.Off;
                        // Stratify the shoal so even low-density species cover the vertical range.
                        float t = (j + Range(.2f, .8f)) / population.count;
                        var fish = new Fish {
                            body = body, tail = body.Find("Tail"), species = item, zone = zone,
                            depth = Mathf.Lerp(zone.startsAt + (i == 0 ? 1.8f : .9f), end - .9f, t),
                            angle = school.Count * 2.39996f, orbit = Range(3.4f, radius),
                            speed = cruiseSpeed * Range(.65f, 1.23f) * (j % 2 == 0 ? 1 : -1),
                            centre = transform.position
                        };
                        Resize(fish);
                        school.Add(fish);
                        body.gameObject.SetActive(false);
                    }
                }
            }
        }

        private void Resize(Fish fish)
        {
            fish.length = Range(fish.zone.length.x, fish.zone.length.y);
            fish.body.localScale = Vector3.one * (fish.length / .45f);
        }

        private void Update()
        {
            for (int i = drops.Count - 1; i >= 0; i--)
                if (!drops[i].body) drops.RemoveAt(i);
            float time = Time.time;
            var ocean = OceanRenderer.Active;
            float sea = ocean && ocean.Settings ? ocean.Settings.waterLevel : 0;
            Vector3 eye = observer ? observer.position : transform.position;
            float depth = sea - eye.y;
            foreach (var f in school)
            {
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
                if (drift.sqrMagnitude > radius * radius * 2.25f) f.centre += drift;
                f.angle += Time.deltaTime * f.speed / f.orbit;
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

        // Loose catches are separate from the population pool. Keep deck drops in boat space.
        [SerializeField, Min(10)] private float droppedLifetime = 180f;
        private readonly List<(Transform body, ItemDefinition species, FishCatch fish)> drops = new();

        public bool Drop(PlayerInventory inventory, Transform eye, bool swimming)
        {
            var slot = inventory.SelectedSlot;
            if (slot == null || slot.Catches.Count == 0 || !slot.Item.HeldModel) return false;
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
            var body = Instantiate(slot.Item.HeldModel, point, rotation).transform;
            body.localScale = Vector3.one * (fish.length / .45f);
            body.SetParent(parent, true);
            drops.Add((body, slot.Item, fish));
            Destroy(body.gameObject, droppedLifetime);
            inventory.DropOneFish();
            return true;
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
            return index >= 0 ? drops[index].species : null;
        }

        public bool PickUp(int index, PlayerInventory inventory)
        {
            var drop = drops[index];
            if (!drop.body || !inventory.RecoverFish(drop.species, drop.fish)) return false;
            drops.RemoveAt(index);
            Destroy(drop.body.gameObject);
            return true;
        }

        public int FindTarget(Transform eye, float reach, float minDot)
        {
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

        public bool Catch(int index, PlayerInventory inventory)
        {
            if (index < 0 || index >= school.Count) return false;
            Fish fish = school[index];
            if (!fish.body.gameObject.activeSelf) return false;
            float surface = WaterHeightSampler.Sample(fish.body.position).height;
            float depth = Mathf.Max(0, surface - fish.body.position.y);
            if (!inventory.AddFish(fish.species, fish.length, depth)) return false;
            fish.body.gameObject.SetActive(false);
            fish.returnAt = Time.time + fish.zone.respawnSeconds;
            return true;
        }
    }
}

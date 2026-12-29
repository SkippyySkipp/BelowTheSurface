using System;
using System.Collections.Generic;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    // A player boat uses its fleet slot. Traffic also carries a voyage number
    // so an order can't jump to the next vessel that uses the same lane.
    [Serializable]
    internal struct BreachOrder
    {
        public const int Limit = 12;
        public bool traffic;
        public int target, trip;
        public byte species;
        public float impact;

        internal bool Valid => species < 2 && float.IsFinite(impact) &&
            (traffic ? Math.Abs(target % 19) is 1 or 18 : target is >= 0 and < 6);
        internal bool SameBoat(BreachOrder other) => target == other.target &&
            traffic == other.traffic && (!traffic || trip == other.trip);
    }

    public sealed partial class OceanRenderer
    {
        internal BreachOrder[] Breaches;
        internal readonly List<(string label, int lane, int trip)> Traffic = new(6);

        internal BreachOrder[] ActiveBreaches()
        {
            if (Breaches == null || Breaches.Length == 0) return null;
            float cutoff = WaveTime - 4.2f;
            if (Breaches[0].impact <= cutoff)
                Breaches = Array.FindAll(Breaches, order => order.impact > cutoff);
            return Breaches;
        }

        internal bool OrderBreach(BreachOrder order)
        {
            float now = WaveTime;
            order.impact = now + 3.8f;
            if (!order.Valid) return false;
            if (order.traffic)
            {
                float clock = now + PelagicClimate.Hash(FloorSeed, order.target) % 127;
                int trip = Mathf.FloorToInt(clock / 128);
                float t = clock - trip * 128 - 64;
                if (trip != order.trip || t < -61 || t > 53) return false;
                uint rng = PelagicClimate.Hash(FloorSeed ^ order.target * 577, trip);
                bool storm = StormStrength > .01f && Mathf.Repeat(now-t-WeatherStart, calmSeconds+galeSeconds)>calmSeconds;
                if (PassingFleet.Fate(rng, storm) != 0 && t > -12) return false;
            }
            var pending = ActiveBreaches();
            int count = pending?.Length ?? 0;
            if (count >= BreachOrder.Limit) return false;
            for (int i=0;i<count;i++) if (order.SameBoat(pending[i])) return false;
            Array.Resize(ref Breaches, count+1);
            Breaches[count] = order;
            return true;
        }

        // Use planted berths, including those whose meshes are culled. Hosts
        // and guests must agree even if the centre of the flock is off screen.
        struct Lodge
        {
            internal Vector3 origin;
            internal Quaternion toLocal;
            internal float halfWidth, rear, height;
        }
        readonly Lodge[] lodges = new Lodge[Multiplayer.CoopSession.Capacity];
        int lodgeCount;
        internal void ClearLodges() => lodgeCount = 0;
        internal void RegisterLodge(Multiplayer.CoopSession.Berth berth)
        {
            if (lodgeCount >= lodges.Length || berth.book?.Plan is not { } plan) return;
            // Include the forward portico, eaves, roof lanterns and their finials.
            lodges[lodgeCount++] = new Lodge
            {
                origin = berth.coast, toLocal = Quaternion.Inverse(berth.Rotation),
                halfWidth = plan.width + 1, rear = plan.back + 1,
                height = berth.coast.y + (plan.tier switch { 4 => 20.5f, 3 => 17.5f, 2 => 13.5f, _ => 9.5f })
            };
        }

        // Conservative clearances protect bird wings from rigging and decking.
        // They use deterministic traffic routes, including on a headless host.
        internal float BirdClearance(Vector3 point, float clock, float approach = 14f)
        {
            float height = settings.waterLevel;
            for (int i = 0; i < lodgeCount; ++i)
            {
                ref readonly Lodge lodge = ref lodges[i];
                Vector3 offset = point - lodge.origin;
                if (Mathf.Abs(offset.x) > 78 || Mathf.Abs(offset.z) > 78) continue;
                Vector3 local = lodge.toLocal * offset;
                float gap = Mathf.Max(Mathf.Abs(local.x) - lodge.halfWidth, Mathf.Max(-9f - local.z, local.z - lodge.rear));
                // Wings and beak must clear the gable before a dive can begin.
                float blend = Mathf.InverseLerp(2.5f, Mathf.Max(22f, approach), gap);
                height = Mathf.Max(height, Mathf.SmoothStep(lodge.height, settings.waterLevel, blend));
            }
            for (int n = 0; n < Multiplayer.CoopSession.Capacity; n++)
            {
                var boat = BreachHull(n);
                if (!boat) continue;
                Vector3 local = boat.transform.InverseTransformPoint(point);
                float beam = boat.HasWorkDeck ? boat.HalfBeam : 1.6f;
                float bow = boat.HasWorkDeck ? boat.BowLength : 3.5f;
                float stern = boat.HasWorkDeck ? boat.SternLength : 3.5f;
                float horizontalGap = Mathf.Max(Mathf.Max(Mathf.Abs(local.x) - beam, local.z - bow), -local.z - stern);
                float weight = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(2f, approach, horizontalGap));
                float top = boat.transform.position.y + (boat.HasWorkDeck ? 20f : 6f);
                height = Mathf.Max(height, Mathf.Lerp(settings.waterLevel, top, weight));
            }
            int block = Mathf.FloorToInt(point.z / 185);
            for (int b = block - 2; b <= block + 2; b++)
                for (int side = -1; side <= 1; side += 2)
                {
                    if (!PassingFleet.TryPassage(this, b, side, clock, calmSeconds + galeSeconds, calmSeconds, out var traffic)) continue;
                    Vector3 delta = point - traffic.point;
                    float gap = Mathf.Max(Mathf.Abs(delta.x) - 10f, Mathf.Abs(delta.z) - 24f);
                    float weight = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(2f, Mathf.Min(12f, approach), gap));
                    height = Mathf.Max(height, settings.waterLevel + weight * 22f);
                }
            return height;
        }

        // Ocean shading always puts the local hull first. Network addresses use
        // the original crew order, even when a guest is on the sixth boat.
        internal int ViewCrew;
        internal Boats.BoatPrefab BreachHull(int index) =>
            (index==ViewCrew ? 0 : index<ViewCrew ? index+1 : index) switch
        {
            0 => Vessel, 1 => OtherVessel, 2 => ThirdVessel,
            3 => FourthVessel, 4 => FifthVessel, 5 => SixthVessel, _ => null
        };
    }
}

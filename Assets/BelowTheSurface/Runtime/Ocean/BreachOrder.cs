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

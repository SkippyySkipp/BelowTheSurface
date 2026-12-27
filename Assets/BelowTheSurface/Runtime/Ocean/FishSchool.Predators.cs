using UnityEngine;

namespace BelowTheSurface.Ocean
{
    public sealed partial class FishSchool
    {
        [Header("Blacktip grab")]
        [SerializeField, Range(6,20)] internal float sharkDetection = 14;
        [SerializeField, Range(0,3)] internal float sharkDamageMultiplier = 1;
        [SerializeField, Range(3,16)] internal float holdDuration = 8;
        [SerializeField, Range(2,24)] internal int escapePresses = 8;
        [SerializeField, Range(.5f,4)] internal float towSpeed = 2.25f;
        [SerializeField, Range(2,7)] internal float netRescueReach = 4.5f;

        [Header("Rattlejaw latch")]
        [SerializeField, Range(6,18)] internal float eelDetection = 10;
        [SerializeField, Range(3,12)] internal float eelSpeed = 7;
        [SerializeField, Range(0,3)] internal float eelDamageMultiplier = .8f;
        [SerializeField, Range(.5f,4)] internal float latchDuration = 2;
        [SerializeField, Range(.15f,.8f)] internal float latchMobility = .38f;

        [Header("Dropped fish")]
        [SerializeField, Range(3,30)] internal float attractionDistance = 15;
        [SerializeField, Range(.5f,6)] internal float feedSeconds = 2.1f;
        [SerializeField, Range(0,1)] internal float distractionChance = .85f;

        internal int NearestMeal(Vector3 predator, System.Collections.Generic.HashSet<int> except)
        {
            if (Replica) return 0;
            int candidate = 0;
            float best = attractionDistance * attractionDistance;
            foreach (var drop in drops)
            {
                if (!drop.body || except.Contains(drop.id) || !drop.stack.Item.IsFish || drop.stack.Catches.Count == 0) continue;
                var point = drop.body.position;
                float distance = (point-predator).sqrMagnitude;
                if (distance >= best || point.y >= (OceanRenderer.Active ? OceanRenderer.Active.Settings.waterLevel : 0) - .08f || Obstructed(drop.body,predator-point)) continue;
                candidate = drop.id;
                best = distance;
            }
            return candidate;
        }

        // Resolve a stable server ID again at bite time. Recovery may have removed
        // the drop or only part of a stack while the predator was approaching.
        internal bool Meal(int id, out Vector3 point, bool consume = false)
        {
            point = default;
            if (Replica || id == 0) return false;
            for (int i=0; i<drops.Count; i++)
            {
                var drop = drops[i];
                if (drop.id != id || !drop.body || !drop.stack.Item.IsFish || drop.stack.Catches.Count == 0) continue;
                point = drop.body.position;
                if (consume)
                {
                    drop.stack.Remove(1);
                    if (drop.stack.IsEmpty)
                    {
                        drop.tagged?.Invoke(null);
                        drops.RemoveAt(i);
                        Destroy(drop.body.gameObject);
                    }
                }
                return true;
            }
            return false;
        }
    }
}

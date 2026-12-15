using UnityEngine;

namespace BelowTheSurface.Boats
{
    [CreateAssetMenu(menuName = "Below The Surface/Boat Profile", fileName = "BoatProfile")]
    public sealed class BoatProfile : ScriptableObject
    {
        public string displayName;
        [TextArea] public string description;
        [Min(1)] public int playerCapacity = 4;
        [Min(1f)] public float mass = 850f;
        [Min(0f)] public float buoyancy = 20000f;
        [Min(0f)] public float waterDrag = 5200f;
        [Min(0f)] public float angularDamping = 750f;
        [Min(0f)] public float targetSubmersion = 0.42f;
        public Vector3[] buoyancyPoints;
        public string[] supportedUpgradeSlots = { "Engine", "Hull", "Storage", "Navigation" };
    }
}

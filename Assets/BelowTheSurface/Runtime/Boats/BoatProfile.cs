using UnityEngine;

namespace BelowTheSurface.Boats
{
    [CreateAssetMenu(menuName = "Below The Surface/Boat Profile", fileName = "BoatProfile")]
    public sealed class BoatProfile : ScriptableObject
    {
        [Header("Identity")]
        public string displayName;
        [TextArea] public string description;
        [Min(1)] public int playerCapacity = 4;

        [Header("Rigidbody")]
        [Min(1f)] public float mass = 850f;
        [Tooltip("Local center of mass. Lower Y values make the boat more resistant to rolling.")]
        public Vector3 centerOfMass = new Vector3(0f, -0.55f, 0f);
        [Min(0f)] public float airDrag = 0.08f;
        [Min(0f)] public float rigidbodyAngularDrag = 0.65f;

        [Header("Buoyancy")]
        [Tooltip("1 supports exactly the configured mass at Target Submersion.")]
        [Range(0.25f, 3f)] public float buoyancyMultiplier = 1f;
        [Tooltip("Desired depth of each buoyancy point below the sampled water surface.")]
        [Min(0f)] public float targetSubmersion = 0.42f;
        [Tooltip("0 is undamped; 1 is close to critical damping and is a good starting point.")]
        [Range(0f, 2f)] public float verticalDamping = 0.85f;
        [Tooltip("How much buoyancy follows the local wave normal instead of world up.")]
        [Range(0f, 0.5f)] public float waveNormalInfluence = 0.12f;
        [Tooltip("Additional torque that aligns the deck with the average wave surface.")]
        [Range(0f, 2f)] public float angularStability = 0.45f;
        [Tooltip("Safety clamp expressed as a multiple of the force needed to support the boat.")]
        [Range(1f, 6f)] public float maximumForceMultiplier = 3f;
        [Tooltip("Local points around the hull. Keep them broad and near the intended waterline.")]
        public Vector3[] buoyancyPoints;

        [Header("Future Systems")]
        public string[] supportedUpgradeSlots = { "Engine", "Hull", "Storage", "Navigation" };
    }
}

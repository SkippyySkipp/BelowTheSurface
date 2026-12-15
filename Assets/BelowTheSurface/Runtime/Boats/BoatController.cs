using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Boats
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    public sealed class BoatController : MonoBehaviour
    {
        [SerializeField] private BoatProfile profile;
        [SerializeField] private bool lockHorizontalMovement = true;
        [SerializeField] private bool allowDriving;
        [SerializeField, Range(0f, 1f)] private float throttleInput;
        [SerializeField, Range(-1f, 1f)] private float steeringInput;
        [SerializeField, Min(0)] private int upgradeLevel;

        private Rigidbody body;
        private Vector3[] buoyancyPoints;

        public BoatProfile Profile => profile;
        public int UpgradeLevel => upgradeLevel;
        public bool DrivingEnabled => allowDriving;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            ApplyProfile();
        }

        private void OnValidate()
        {
            if (body == null)
                body = GetComponent<Rigidbody>();
            if (body != null && profile != null)
                body.mass = profile.mass;
        }

        public void Configure(BoatProfile newProfile, bool freezeHorizontal = true)
        {
            profile = newProfile;
            lockHorizontalMovement = freezeHorizontal;
            if (body == null)
                body = GetComponent<Rigidbody>();
            ApplyProfile();
        }

        public void SetDriveInput(float throttle, float steering)
        {
            throttleInput = Mathf.Clamp(throttle, -1f, 1f);
            steeringInput = Mathf.Clamp(steering, -1f, 1f);
        }

        public void SetDrivingEnabled(bool enabled)
        {
            allowDriving = enabled;
        }

        public void SetUpgradeLevel(int level)
        {
            upgradeLevel = Mathf.Max(0, level);
        }

        private void ApplyProfile()
        {
            if (body == null || profile == null)
                return;

            body.mass = profile.mass;
            body.linearDamping = 0.12f;
            body.angularDamping = 0.9f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.centerOfMass = new Vector3(0f, -0.45f, 0f);
            body.constraints = lockHorizontalMovement
                ? RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotationY
                : RigidbodyConstraints.None;
            buoyancyPoints = profile.buoyancyPoints;
        }

        private void FixedUpdate()
        {
            if (profile == null || buoyancyPoints == null || buoyancyPoints.Length == 0)
                return;

            float forcePerPoint = profile.buoyancy / buoyancyPoints.Length;
            for (int i = 0; i < buoyancyPoints.Length; i++)
            {
                Vector3 worldPoint = transform.TransformPoint(buoyancyPoints[i]);
                if (!WaterHeightSampler.TrySample(worldPoint, out WaterSample water))
                    continue;

                float submersion = water.height - worldPoint.y + profile.targetSubmersion;
                if (submersion <= 0f)
                    continue;

                Vector3 pointVelocity = body.GetPointVelocity(worldPoint);
                float relativeVerticalVelocity = pointVelocity.y - water.velocity.y;
                float upwardForce = submersion * forcePerPoint - relativeVerticalVelocity * profile.waterDrag / buoyancyPoints.Length;
                body.AddForceAtPosition(Vector3.up * Mathf.Max(0f, upwardForce), worldPoint, ForceMode.Force);
            }

            Vector3 localAngular = transform.InverseTransformDirection(body.angularVelocity);
            body.AddRelativeTorque(new Vector3(-localAngular.x, 0f, -localAngular.z) * profile.angularDamping, ForceMode.Force);

            if (allowDriving)
            {
                body.AddForce(transform.forward * (throttleInput * profile.mass * 0.8f), ForceMode.Force);
                body.AddTorque(Vector3.up * (steeringInput * profile.mass * 0.25f), ForceMode.Force);
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (profile == null || profile.buoyancyPoints == null)
                return;
            Gizmos.color = Color.cyan;
            foreach (Vector3 point in profile.buoyancyPoints)
                Gizmos.DrawWireSphere(transform.TransformPoint(point), 0.18f);
        }
    }
}

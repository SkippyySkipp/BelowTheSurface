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

        [SerializeField, Min(0)] private float driftSpeed = .2f;
        private BoatPrefab expedition;
        internal void EnableDrift(BoatPrefab boat)
        {
            expedition = boat;
            if (Anchored) body.constraints = RigidbodyConstraints.FreezeRotationY;
        }
        private Rigidbody body;
        private Quaternion restRotation;
        private bool Anchored => (expedition && expedition.AnchorDown >= 1) ||
            (lockHorizontalMovement && !allowDriving);
        private Vector3[] buoyancyPoints;

        public BoatProfile Profile => profile;
        public int UpgradeLevel => upgradeLevel;
        public bool DrivingEnabled => allowDriving && !Anchored;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            restRotation = body.rotation;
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
            body.isKinematic = Anchored;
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
            body.isKinematic = Anchored;
            body.linearDamping = profile.airDrag;
            body.angularDamping = profile.rigidbodyAngularDrag;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.centerOfMass = profile.centerOfMass;
            body.maxAngularVelocity = 2.5f;
            body.constraints = lockHorizontalMovement
                ? RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotationY
                : RigidbodyConstraints.None;
            buoyancyPoints = profile.buoyancyPoints;
        }

        // A kinematic deck carries characters but never receives collision impulses.
        private void FollowWater()
        {
            float height = 0;
            Vector3 normal = Vector3.zero;
            int count = 0;
            foreach (Vector3 point in buoyancyPoints)
            {
                Vector3 offset = restRotation * point;
                if (!WaterHeightSampler.TrySample(body.position + offset, out WaterSample water)) continue;
                height += water.height - offset.y - profile.targetSubmersion / Mathf.Max(.1f, profile.buoyancyMultiplier);
                normal += water.normal;
                count++;
            }
            if (count == 0) return;
            Vector3 target = body.position;
            target.y = height / count;
            Vector3 up = Vector3.RotateTowards(Vector3.up, normal.normalized, Mathf.Lerp(7, 21, OceanRenderer.Storm) * Mathf.Deg2Rad, 0);
            if (OceanRenderer.Storm > 0)
            {
                float t = OceanRenderer.Active.WaveTime;
                up = Quaternion.AngleAxis(OceanRenderer.Storm * (7 * Mathf.Sin(t * 2.6f) + 3 * Mathf.Sin(t * 4.1f)),
                    body.rotation * Vector3.forward) * up;
            }
            float blend = 1f - Mathf.Exp(-4f * Time.fixedDeltaTime);
            Vector3 next = Vector3.Lerp(body.position, target, blend);
            if (expedition && expedition.AnchorDown < 1)
                next += new Vector3(.8f, 0, .6f) * (driftSpeed * Time.fixedDeltaTime);
            body.MovePosition(next);
            body.MoveRotation(Quaternion.Slerp(body.rotation, Quaternion.FromToRotation(Vector3.up, up) * restRotation, blend));
        }

        private void FixedUpdate()
        {
            if (profile == null || buoyancyPoints == null || buoyancyPoints.Length == 0)
                return;

            if (body.isKinematic != Anchored)
            {
                if (Anchored) restRotation = Quaternion.Euler(0, body.rotation.eulerAngles.y, 0);
                body.isKinematic = Anchored;
            }
            if (Anchored)
            {
                FollowWater();
                return;
            }

            // Each point is a damped spring sized from the actual rigidbody mass.
            // This keeps identical tuning stable across differently sized boats.
            float gravity = Mathf.Max(0.01f, Physics.gravity.magnitude);
            float pointMass = body.mass / buoyancyPoints.Length;
            float supportForce = pointMass * gravity;
            float targetDepth = Mathf.Max(0.05f, profile.targetSubmersion);
            float spring = supportForce / targetDepth * profile.buoyancyMultiplier;
            float criticalDamping = 2f * Mathf.Sqrt(pointMass * spring) * profile.verticalDamping;
            float maximumForce = supportForce * profile.maximumForceMultiplier;
            Vector3 averageNormal = Vector3.zero;
            int wetPointCount = 0;

            for (int i = 0; i < buoyancyPoints.Length; i++)
            {
                Vector3 worldPoint = transform.TransformPoint(buoyancyPoints[i]);
                if (!WaterHeightSampler.TrySample(worldPoint, out WaterSample water))
                    continue;

                float submersion = water.height - worldPoint.y;
                if (submersion <= 0f)
                    continue;

                Vector3 pointVelocity = body.GetPointVelocity(worldPoint);
                float relativeVerticalVelocity = pointVelocity.y - water.velocity.y;
                float upwardForce = submersion * spring - relativeVerticalVelocity * criticalDamping;
                upwardForce = Mathf.Clamp(upwardForce, 0f, maximumForce);
                Vector3 forceDirection = Vector3.Slerp(Vector3.up, water.normal, profile.waveNormalInfluence).normalized;
                body.AddForceAtPosition(forceDirection * upwardForce, worldPoint, ForceMode.Force);
                averageNormal += water.normal;
                wetPointCount++;
            }

            if (wetPointCount > 0)
            {
                averageNormal.Normalize();
                Vector3 alignmentAxis = Vector3.Cross(transform.up, averageNormal);
                Vector3 restoringTorque = alignmentAxis * (body.mass * gravity * profile.angularStability);
                Vector3 dampingTorque = -body.angularVelocity * (body.mass * profile.angularStability * 0.8f);
                body.AddTorque(restoringTorque + dampingTorque, ForceMode.Force);
            }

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

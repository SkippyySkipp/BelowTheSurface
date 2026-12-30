using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Boats
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    public sealed partial class BoatController : MonoBehaviour
    {
        [SerializeField] private BoatProfile profile;
        [SerializeField] private bool lockHorizontalMovement = true;
        [SerializeField] private bool allowDriving;
        [SerializeField, Range(0f, 1f)] private float throttleInput;
        [SerializeField, Range(-1f, 1f)] private float steeringInput;
        [SerializeField, Min(0)] private int upgradeLevel;

        private BoatPrefab expedition;
        [SerializeField, Min(0)] private float passageSpeed = 6.2f;
        internal float PassageSpeed => passageSpeed;
        [SerializeField, Min(.1f)] float acceleration=3.1f, deceleration=7;
        [Header("Work deck buoyancy")]
        [SerializeField, Range(.18f,1.2f)] float swellResponse = .55f;
        [SerializeField, Range(1f,5f)] float fairWeatherTilt = 2.1f;
        [SerializeField, Range(3f,10f)] float stormTilt = 5.4f;
        HullSwell swell;
        private float forwardSpeed;
        private float helmTurn;
        private float dropSpeed = -1f;
        private bool coasting;
        internal void EnableDrift(BoatPrefab boat)
        {
            expedition = boat;
            if (Anchored) body.constraints = RigidbodyConstraints.FreezeRotationY;
        }
        internal BoatPrefab Expedition => expedition;
        internal float TransitSpeed => forwardSpeed;

        internal void PlaceMoored(Vector3 point,Quaternion heading)
        {
            // Reset interpolation and swell together so the deck never sweeps across the ocean.
            var mode=body.interpolation;
            body.interpolation=RigidbodyInterpolation.None;
            forwardSpeed=helmTurn=0;
            ResetContact();
            dropSpeed=-1;
            coasting=false;
            swell=default;
            restRotation=heading;
            body.position=point;
            body.rotation=heading;
            transform.SetPositionAndRotation(point,heading);
            body.interpolation=mode;
        }

        internal void SetSimulation(bool simulate, float speed)
        {
            if (!body) body = GetComponent<Rigidbody>();
            if (!expedition) EnableDrift(GetComponent<BoatPrefab>());
            helmTurn=0;
            ResetContact();
            if (simulate)
            {
                restRotation = Quaternion.Euler(0, body.rotation.eulerAngles.y, 0);
                swell = default;
                forwardSpeed = expedition.Manual ? speed : Mathf.Max(0, speed);
                dropSpeed = -1f;
                coasting=false;
            }
            body.isKinematic = !simulate || Anchored;
            body.interpolation = simulate ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
            enabled = simulate;
        }

        private Rigidbody body;
        private Quaternion restRotation;
        private bool Anchored => (expedition && expedition.AtRest) ||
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

        // Kinematic samples are in world metres, spring samples are in hull space.
        // In either mode keep the flat sole .32 local units above still water.
        private Vector3 FloatPoint(Vector3 point, bool world)
        {
            if (!expedition || !expedition.HasWorkDeck) return point;
            float scale = transform.lossyScale.y;
            var sample = new Vector3(point.x * expedition.HalfBeam, -.26f -
                profile.targetSubmersion / (Mathf.Max(.1f,profile.buoyancyMultiplier)*scale),
                point.z * (point.z > 0 ? expedition.BowLength : expedition.SternLength) * .37f);
            return world ? Vector3.Scale(transform.lossyScale,sample) : sample;
        }

        private void FollowWater()
        {
            float height = 0, heave = 0;
            Vector3 normal = Vector3.zero;
            int count = 0;
            bool wide = expedition && expedition.HasWorkDeck;
            foreach (Vector3 point in buoyancyPoints)
            {
                var sample = FloatPoint(point,true);
                Vector3 offset = restRotation * sample;
                if (!WaterHeightSampler.TrySample(body.position + offset, out WaterSample water)) continue;
                height += water.height - offset.y - profile.targetSubmersion / Mathf.Max(.1f, profile.buoyancyMultiplier);
                heave += water.velocity.y;
                normal += water.normal;
                count++;
            }
            if (count == 0) return;
            var next = body.position;
            if (expedition && expedition.Manual)
                next += PassageMotion(next,Time.fixedDeltaTime,Time.time);
            Quaternion rotation;
            if (wide)
            {
                // A long hull rides the averaged swell. Leading a crest by its
                // instantaneous vertical velocity amplified short, choppy waves.
                Vector3 up = body.rotation * Vector3.up;
                float tilt = Mathf.Lerp(fairWeatherTilt, stormTilt, OceanRenderer.Storm);
                float weight = Mathf.InverseLerp(12, 36, expedition.BowLength + expedition.SternLength);
                swell.Follow(ref next.y, ref up, height / count, normal,
                    swellResponse * (1 + .33f * weight), tilt * (1 - .31f * weight), Time.fixedDeltaTime);
                rotation = Quaternion.FromToRotation(Vector3.up, up) * restRotation;
            }
            else
            {
                swell = default;
                float blend = 1f - Mathf.Exp(-4f * Time.fixedDeltaTime);
                next.y = Mathf.Lerp(next.y, height / count + Mathf.Clamp(heave / count * .12f, -.19f, .19f), blend);
                Vector3 up = Vector3.RotateTowards(Vector3.up, normal.normalized,
                    Mathf.Lerp(7, 21, OceanRenderer.Storm) * Mathf.Deg2Rad, 0);
                // Filter wave tilt without lagging behind the direction of travel.
                // Smoothing the entire rotation made a skiff keep turning after key-up.
                if (expedition && expedition.Manual)
                {
                    up = Vector3.Slerp(body.rotation * Vector3.up, up, blend);
                    rotation = Quaternion.FromToRotation(Vector3.up, up) * restRotation;
                }
                else rotation = Quaternion.Slerp(body.rotation, Quaternion.FromToRotation(Vector3.up, up) * restRotation, blend);
            }
            if (expedition && !expedition.Manual) next+=PassageMotion(next,Time.fixedDeltaTime,Time.time);
            body.MovePosition(next);
            body.MoveRotation(rotation);
        }

        float HullWeight => expedition.HasWorkDeck ?
            Mathf.InverseLerp(10,36,expedition.BowLength+expedition.SternLength) : 0;

        internal bool ClearOfStacks(Vector3 from,Vector3 at,Quaternion heading)
            =>ClearOfStacks(from,at,heading,out _);

        bool ClearOfStacks(Vector3 from,Vector3 at,Quaternion heading,out Vector3 normal)
        {
            normal=default;
            var sea=OceanRenderer.Active;
            var chart=sea ? sea.vault?.sound : null;
            if(chart==null || chart.teeth==default)return true;
            var along=chart.Sightline;
            const float buffer=.32f;
            if(!FarSound.BlocksHull(chart.teeth,along,expedition,at,heading,out normal,buffer))return true;
            // A restore or refit can leave a hull just inside the safety margin.
            // Let it manoeuvre free, but never through the rock itself.
            return FarSound.BlocksHull(chart.teeth,along,expedition,from,restRotation,buffer) &&
                !FarSound.BlocksHull(chart.teeth,along,expedition,at,heading);
        }

        // Integrate the rudder over a physics tick, including the fraction
        // after it reaches the requested angle. A short tap stays precise at
        // low frame rates. Releasing the helm cannot turn a vacant vessel.
        internal static float HelmStep(ref float rudder,float command,float speedFraction,
            float fullRate,float idleRate,float lockTime,float dt)
        {
            if(command==0 || dt<=0){rudder=0;return 0;}
            if(command*rudder<0)rudder=0;
            float before=rudder;
            float ramp=Mathf.Min(dt,Mathf.Abs(command-before)*lockTime);
            rudder=Mathf.MoveTowards(before,command,dt/lockTime);
            float integral=(before+rudder)*.5f*ramp+rudder*(dt-ramp);
            float flow=Mathf.Clamp01(speedFraction);
            // Prop wash or opposing oars still permit slow turns at the pier.
            float rate=Mathf.Lerp(idleRate,fullRate,flow*(2-flow));
            return rate*integral;
        }

        // Keep engine speed independent of the local resistance. The next
        // driver receives that speed and applies the current exactly once.
        internal Vector3 PassageMotion(Vector3 point,float dt,float now)
        {
            if(!enabled || !expedition || dt<=0)return Vector3.zero;
            if (expedition.Manual)
            {
                bool ready=expedition.Driver>0 && !expedition.Uncrewed && expedition.AllAboard &&
                    !expedition.Bell.Out && expedition.Underway && expedition.AnchorDown==0;
                float drive=ready ? expedition.Throttle : 0;
                float turn=ready ? expedition.Rudder : 0;
                float effort=Mathf.Max(Mathf.Abs(turn),Mathf.Abs(drive));
                expedition.Stroke=Mathf.Repeat(expedition.Stroke+dt*effort*.86f,1);
                var pivot=Vector3.zero;
                if(turn==0)helmTurn=0;
                else
                {
                    float top=Mathf.Max(.01f,expedition.SpeedAt(expedition.Installed));
                    bool work=expedition.HasWorkDeck;
                    float length=work ? expedition.BowLength+expedition.SternLength : 4.4f;
                    // Longer hulls take a wider arc. More propellers increase
                    // the distance covered in a turn without raising its cap.
                    float rate=work ? 34f*Mathf.Pow(4.4f/length,.66f)
                        : expedition.HasCrownfin ? 32f : 34f;
                    float lockTime=work ? Mathf.Lerp(.46f,.86f,Mathf.InverseLerp(8,31,length)) : .36f;
                    float angle=HelmStep(ref helmTurn,turn,Mathf.Abs(forwardSpeed)/top,
                        rate,rate*(work?.56f:.75f),lockTime,dt);
                    pivot=TurnHull(point,angle,drive,top,dt);
                }
                UpdatePassageSpeed(dt);
                Vector3 axis=restRotation*Vector3.forward*Mathf.Sign(forwardSpeed);
                float resistance=OceanRenderer.Active ? OceanRenderer.Active.HullFactor(point,axis,now) : 1;
                return pivot+Sail(point+pivot,axis*(Mathf.Abs(forwardSpeed)*resistance),dt);
            }
            UpdatePassageSpeed(dt);
            float current=OceanRenderer.Active && !expedition.Uncrewed && expedition.AllAboard &&
                !expedition.Bell.Out && expedition.Underway && expedition.AnchorDown==0 ?
                OceanRenderer.Active.HullFactor(point,Vector3.forward,now):1;
            var travel=Vector3.forward*(forwardSpeed*current*dt);
            if(forwardSpeed==0 || ClearOfStacks(point,point+travel,restRotation))return travel;
            forwardSpeed=0;
            return Vector3.zero;
        }

        private void UpdatePassageSpeed(float dt)
        {
            float down = expedition.AnchorDown;
            bool dropping = expedition.Underway && down > 0 && down < 1 && expedition.WinchDirection > 0;
            if (!dropping) coasting=false;
            if (expedition.Uncrewed || down >= 1 || expedition.WinchDirection < 0 || (down > 0 && !dropping))
            {
                forwardSpeed = 0;
                return;
            }

            if (!expedition.AllAboard || expedition.Bell.Out || !expedition.Underway)
            {
                forwardSpeed = Mathf.MoveTowards(forwardSpeed,0,deceleration*dt);
                return;
            }
            if (dropping)
            {
                // Brake hardest at first, then coast until the last link pays out.
                // The curve averages 20% of entry speed over a complete stroke.
                if (!coasting){dropSpeed=forwardSpeed; coasting=true;}
                float left = 1-down;
                float squared = left*left;
                float coast = dropSpeed * left * (.1f + .9f*squared*squared);
                forwardSpeed = Mathf.Sign(coast)*Mathf.Min(Mathf.Abs(forwardSpeed),Mathf.Abs(coast));
                return;
            }
            float throttle=expedition.Manual ? (expedition.Driver>0 ? expedition.Throttle : 0) : 1;
            float top=expedition.SpeedAt(expedition.Installed);
            float target=top*throttle*(throttle<0 ? .58f : 1);
            bool braking=Mathf.Abs(target)<Mathf.Abs(forwardSpeed) || target*forwardSpeed<0;
            float rate=braking ? deceleration : acceleration;
            if(expedition.Manual)
            {
                // A propeller upgrade should not mean waiting longer to get moving.
                // Workboats carry more momentum, especially the longest hulls.
                float seconds=expedition.HasWorkDeck ? Mathf.Lerp(1.25f,1.65f,HullWeight) : .95f;
                rate=Mathf.Max(rate,top/(braking ? seconds*.52f : seconds));
            }
            forwardSpeed=Mathf.MoveTowards(forwardSpeed,target,rate*dt);
        }

        private void FixedUpdate()
        {
            if (profile == null || buoyancyPoints == null || buoyancyPoints.Length == 0)
                return;

            // The authoritative harbor approach owns every berthing pose.
            // Do not add swell/contact motion or re-enable physics between its frames.
            if (expedition && expedition.Berthing)
            {
                if (!body.isKinematic) body.isKinematic=true;
                return;
            }

            if (body.isKinematic != Anchored)
            {
                if (Anchored) restRotation = Quaternion.Euler(0, body.rotation.eulerAngles.y, 0);
                body.isKinematic = Anchored;
            }
            if (Anchored)
            {
                // The shore gangway is fixed to the pier. Only ride the swell
                // when the hull is back on its voyage, including at anchor.
                if (expedition && expedition.PassagePoint.HasValue) return;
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
                Vector3 point = FloatPoint(buoyancyPoints[i],false);
                Vector3 worldPoint = transform.TransformPoint(point);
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
                Gizmos.DrawWireSphere(transform.TransformPoint(FloatPoint(point, false)), 0.18f);
        }
    }
}

using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BelowTheSurface.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public sealed partial class BoatTestPlayer : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform view;
        [SerializeField] private SwimAnimationController swimAnimation;

        [Header("Boarding")]
        [SerializeField, Range(1f, 3f)] private float climbSeconds = 1.85f;
        private Transform climbBoat;
        private bool lowStep;
        internal float ClimbSeconds => BoardingTime(lowStep);
        internal float BoardingTime(bool step) => (step ? Mathf.Min(1.35f,climbSeconds) : climbSeconds) *
            Mathf.Lerp(1,step ? 1.35f : 2.2f,OceanRenderer.Storm);
        private float railDuration;
        private float holdDeadline;
        private bool completedHold;

        internal void HoldClimb(bool complete)
        {
            if (!Climbing) return;
            holdDeadline = Time.unscaledTime + .75f;
            completedHold |= complete;
        }

        internal void DropFromRail()
        {
            if (!Climbing || Replica) return;
            // Clear the rail even if the legs have already swung over it.
            Vector3 outside = Grip + climbBoat.TransformDirection(outward) * .75f;
            outside.y = lowStep ? Mathf.Min(transform.position.y, Grip.y - .94f) : Mathf.Max(transform.position.y, Grip.y - 1.45f);
            transform.position = outside;
            climbBoat = null;
            controller.enabled = true;
            verticalVelocity = -2;
            BoardingRevision++;
        }
        private Vector3 approach, landing, outward;
        private float climbTime, initialYaw, initialPitch;
        public Vector3 GripLocal { get; private set; }
        public Vector3 Grip => climbBoat.TransformPoint(GripLocal);
        public float ClimbPhase { get; private set; }
        public bool Climbing => climbBoat != null;

        [Header("Walking")]
        [SerializeField, Min(0f)] private float moveSpeed = 4.2f;
        [SerializeField, Min(0f)] private float groundAcceleration = 20f;
        [SerializeField, Min(0f)] private float airAcceleration = 6f;
        [SerializeField, Min(0f)] private float gravity = 22f;
        [SerializeField, Min(0f)] private float jumpHeight = 1.15f;
        [SerializeField, Min(0f)] private float coyoteTime = 0.12f;
        [SerializeField, Min(0f)] private float jumpBufferTime = 0.12f;
        [SerializeField, Min(0.05f)] private float groundProbeDistance = 0.32f;

        [Header("Swimming")]
        [SerializeField, Min(0f)] private float swimSpeed = 3.2f;
        internal float DriveBonus { get; set; }
        internal bool RaftSeat,Pressurized;
        internal void RideRaft(Vector3 feet)
        {
            RaftSeat=true;
            AcceptReplicaPose(feet,Vector3.zero,0,null);
            SetNetworkState(false,true,0);
        }
        internal void ReleaseRaft()
        {
            RaftSeat=false;
            movementVelocity=Vector3.zero;
            verticalVelocity=0;
            UpdateSwimmingState();
        }
        internal bool PoolPace;
        internal bool PoweredGrip,LifeVest,HaulingRam,BracedRam,Roast;
        // Measured in simulation seconds. Prediction replays cannot bill the owner's tank.
        internal float PoweredStroke;
        internal bool ScooterObstructed,CollarObstructed;
        internal float ScooterPoseUntil;
        internal bool ClearAbove(float distance)
        {
            if(!float.IsFinite(distance) || distance<=0)return false;
            return ClearCollar(Vector3.up*distance);
        }
        bool ClearCollar(Vector3 motion)
        {
            if(!controller || !view || !float.IsFinite(motion.sqrMagnitude) ||
                WinterLead.Overhead(view.position) || WinterLead.Overhead(view.position+motion))return false;
            float r=Mathf.Max(.3f,controller.radius-.015f);
            var centre=transform.TransformPoint(controller.center)+Vector3.up*(controller.height*.5f-r-.025f);
            return !Physics.CheckSphere(centre,r,EnvironmentMask,QueryTriggerInteraction.Ignore) &&
                !Physics.SphereCast(centre,r,motion.normalized,out _,motion.magnitude,EnvironmentMask,QueryTriggerInteraction.Ignore) &&
                !Boats.DivingBell.Intersects(centre+motion,r);
        }
        // Sweep the guard ahead of the hands. The swimmer's capsule does
        // not extend far enough to cover the nose of the Breakwater.
        internal bool ScooterClear(Vector3 forward,float travel)
        {
            if(!view || !float.IsFinite(forward.sqrMagnitude+travel) || forward.sqrMagnitude<.01f || travel<0)return false;
            var origin=view.position-view.up*.274f;
            var axis=forward.normalized;
            float reach=.58f+travel;
            const float radius=.235f;
            return !Physics.CheckSphere(origin,radius,EnvironmentMask,QueryTriggerInteraction.Ignore) &&
                !Physics.SphereCast(origin,radius,axis,out _,reach,EnvironmentMask,QueryTriggerInteraction.Ignore) &&
                !Boats.DivingBell.Intersects(origin+axis*reach,radius);
        }
        internal Vector3 AuxiliaryStroke(Vector3 forward,float throttle,float seconds)=>
            DeviceStroke(forward,throttle,seconds,Vector3.zero);
        Vector3 DeviceStroke(Vector3 forward,float throttle,float seconds,Vector3 ordinary)
        {
            ScooterObstructed=false;
            if(!IsSwimming || menuOpen || Climbing || Hooked || Pulling || Seating || Struggling ||
                Carrying || Carried || InGuardianAttack || HasPanel || ChamberLine || RaftSeat || Pressurized ||
                HaulingRam || SailOpen || !float.IsFinite(seconds+throttle) || seconds<=0)return Vector3.zero;
            float drag=pressure?1-Mathf.Clamp01(pressure.CatchDrag):1;
            if(LifeVest)
            {
                // Test the actual diagonal this frame, including drift and
                // fin input. The vertical check alone misses a passing lip.
                var rise=Vector3.up*(2.85f*seconds*drag*SwimControl);
                if(!ClearAbove(.46f+rise.y) || ordinary.sqrMagnitude>1e-7f &&
                    !ClearCollar(ordinary+rise+Vector3.up*.46f))CollarObstructed=true;
                return CollarObstructed?Vector3.zero:rise;
            }
            if(!PoweredGrip || throttle<=.08f)return Vector3.zero;
            float impulse=seconds*Mathf.Clamp01(throttle);
            if(!ScooterClear(forward,2.45f*impulse*SwimControl+Mathf.Max(0,Vector3.Dot(ordinary,forward))))
            {
                ScooterObstructed=true;
                return Vector3.zero;
            }
            if(!Replica)PoweredStroke+=impulse;
            if(forward.y>0)forward.y*=drag;
            return forward*(2.45f*impulse*SwimControl);
        }
        internal float FinMultiplier { get; set; } = 1f;
        // Estimate a sustained stroke with the same controls as MoveSwimming.
        // Do not depend on assist throttle, food, powered grip or a vest lasting.
        internal DiveReturn.Pace ReturnPace
        {
            get
            {
                float factor=FinMultiplier*SwimControl*(Injured?injury.injuredSpeed:1)*
                    (1+.03f*(pressure?pressure.Research(2):0));
                factor*=DiveReturn.Load(HasPanel,Carrying,HaulingRam,BracedRam);
                float level=swimSpeed*factor;
                float rise=Mathf.Max(swimSpeed,verticalSwimSpeed)*factor*(1-(pressure?pressure.CatchDrag:0));
                float ballast=pressure && pressure.Catalog?Mathf.Min(3,1+.5f*(pressure.Suit.tier-1)):1;
                return new DiveReturn.Pace(level,rise,ballast,BuddyOut);
            }
        }
        internal Vector3 Current, LegendFlow, BuddyOut;
        internal int DevSwimStep { get; set; }
        [SerializeField, Min(0f)] private float swimAcceleration = 8f;
        [SerializeField, Min(0f)] private float verticalSwimSpeed = 2.5f;
        [SerializeField, Min(0f)] private float waterDrag = 3.5f;
        [Tooltip("Water depth above the player's feet required to enter swimming.")]
        [SerializeField, Min(0f)] private float swimEnterDepth = 0.62f;
        [Tooltip("Smaller than Enter Depth to prevent rapid state switching at the surface.")]
        [SerializeField, Min(0f)] private float swimExitDepth = 0.36f;
        [SerializeField] private bool swimInViewDirection = true;
        [Tooltip("Depth of the swimmer's feet when holding the ascend control at the surface.")]
        [SerializeField, Min(.1f)] private float surfaceSwimDepth = .95f;
        private float surfaceRise;

        [Header("Camera and Cursor")]
        [SerializeField, Min(0.01f)] private float mouseSensitivity = 0.12f;
        [SerializeField] private Vector2 pitchLimits = new Vector2(-82f, 82f);
        [SerializeField] private bool lockCursorOnStart = true;

        internal bool Carrying, Carried, HasPanel;
        internal void AssistedStep(Vector3 goal,float speed)
        {
            if (!controller || !controller.enabled) return;
            movementVelocity = Vector3.zero;
            verticalVelocity = 0;
            Vector3 step = Vector3.ClampMagnitude(goal-transform.position,Mathf.Min(.2f,speed*Time.deltaTime));
            MoveThroughPassage(step);
            UpdateSwimmingState();
        }
        internal int CabinSeat;
        private CharacterController controller;
        private Inventory.FishingProfile pressure;
        private PlayerHealth injury;
        internal bool Injured => injury && injury.Critical;
        internal float SuitStress => pressure && pressure.Catalog ? pressure.Stress : 0;

        internal static int EnvironmentMask => ~LayerMask.GetMask("Divers");
        // A listen server can be diving while other players walk the pier.
        // Ignore their harbor floors in both character motion and ground probes.
        private int harborMask;
        int HarborExclusion => pressure && !pressure.AtHarbor ? harborMask : 0;
        private Vector3 movementVelocity;
        private float verticalVelocity;
        private float pitch;
        private float lastGroundedTime = float.NegativeInfinity;
        private float lastJumpPressedTime = float.NegativeInfinity;
        private bool jumpHeld;

        private void ReadJump(bool pressed, bool held)
        {
            if (pressed && !jumpHeld && !IsSwimming && !Carried)
                lastJumpPressedTime = simulationTime;
            jumpHeld = held;
        }
        private Rigidbody groundPlatform;
        private Vector3 platformDelta;
        private float deckCorrection;
        private bool bootsPlanted;
        private Vector3 stance;
        // A guarded jump keeps its platform for motion and replication, but never
        // grants a second jump or grounded interaction while the boots are in the air.
        internal bool Aboard => groundPlatform && !IsSwimming && !Climbing;
        public bool OnDeck => Aboard && IsGrounded;
        private Vector3 previousPlatformPosition;
        private Quaternion previousPlatformRotation;

        // The controller moves on simulation ticks. Keep the feet relative to the hull pose
        // used for that step, so later draws and snapshots can follow the same plank.
        // A vessel reset can move the hull before the player is placed. Never apply
        // a teleport as camera motion while the old ground contact is still cached.
        private bool Riding => Aboard &&
            (groundPlatform.position - previousPlatformPosition).sqrMagnitude < 8f*8f;
        internal Transform DeckFrame => Riding ? groundPlatform.transform : null;
        // The capsule follows the rigidbody on simulation ticks. The rendered
        // deck is between ticks. Account for only that difference, so mouse
        // look stays immediate and wave roll never rotates the horizon.
        internal float DeckViewYaw => Riding
            ? Mathf.DeltaAngle(previousPlatformRotation.eulerAngles.y,groundPlatform.transform.eulerAngles.y)
            : 0;
        internal Vector3 RiderPoint => Riding
            ? Quaternion.Inverse(previousPlatformRotation) * (transform.position - previousPlatformPosition)
            : transform.position;
        internal Vector3 PhysicsPoint => Riding
            ? groundPlatform.position + groundPlatform.rotation * RiderPoint
            : transform.position;
        // RestoreMotion rebases the feet to the current physics pose. Preserve
        // the same relative heading even on frames between movement commands.
        internal Quaternion PhysicsFacing => Riding
            ? Quaternion.AngleAxis(Mathf.DeltaAngle(previousPlatformRotation.eulerAngles.y,
                groundPlatform.rotation.eulerAngles.y),Vector3.up) * transform.rotation
            : transform.rotation;
        // Compare points from the same pose. Simulation may be several
        // fixed steps ahead of the rendered store after a purchase hitch.
        internal bool NearStation(Transform deck,Vector3 station,float reach)
        {
            Vector3 delta=DeckFrame==deck ?
                RiderPoint-Quaternion.Inverse(deck.rotation)*(station-deck.position) :
                transform.position-station;
            return delta.sqrMagnitude<=reach*reach;
        }
        private int cursorLockFrame = -1;
        private bool menuOpen;
        internal Boats.BoatPrefab HelmBoat { get; set; }
        // A pilot's interact press belongs to the helm through key-up, even if
        // the host confirms release while the button is still down.
        internal bool HelmKeyHeld { get; set; }
        internal bool HelmInput => HelmBoat || HelmKeyHeld;

        // Do not sweep a stationary capsule along a moving deck. A long
        // purchase frame can already have moved the rail past the player.
        // Preserve an exact hull-space stance while the menu or helm owns input.
        private bool StandFast(bool held)
        {
            if (!OnDeck || Carried || !held && !HelmBoat && !(pressure && pressure.Boat && pressure.Boat.Berthing))
                return false;
            var rotation=groundPlatform.rotation;
            if (!bootsPlanted)
            {
                stance=Quaternion.Inverse(previousPlatformRotation)*(transform.position-previousPlatformPosition);
                bootsPlanted=true;
            }
            if (HelmBoat && HelmBoat.transform==groundPlatform.transform)
                stance=Vector3.Scale(HelmBoat.HelmSeat,groundPlatform.transform.lossyScale);
            float yaw=transform.eulerAngles.y+Mathf.DeltaAngle(previousPlatformRotation.eulerAngles.y,rotation.eulerAngles.y);
            previousPlatformPosition=groundPlatform.position;
            previousPlatformRotation=rotation;
            transform.SetPositionAndRotation(previousPlatformPosition+rotation*stance,Quaternion.Euler(0,yaw,0));
            MovementAmount=verticalVelocity=0;
            movementVelocity=platformDelta=Vector3.zero;
            lastGroundedTime=simulationTime;
            lastJumpPressedTime=float.NegativeInfinity;
            return true;
        }
        internal void HoldWheel() => StandFast(false);
        internal void HoldDockingPose() => StandFast(true);
        internal void InvalidateBoardingRails()
        {
            cachedRailBoat=spareRailBoat=null;
            boardingRails=spareRails=null;
        }
        private bool wantsCursorLock;
#if UNITY_EDITOR
        private bool restoreGameView;
#endif
        private float simulationTime, stepSeconds;
        public int BoardingRevision { get; private set; }
        public Vector3 Velocity => movementVelocity;
        public float FallSpeed => verticalVelocity;
        public float GroundedAge => Mathf.Min(10, simulationTime - lastGroundedTime);
        public float JumpAge => Mathf.Min(10, simulationTime - lastJumpPressedTime);

        internal void CorrectOwner()
        {
            if (Climbing) SetReplicaClimb(null, default, 1);
            BoardingRevision++;
        }

        // A remote Steam diver is a pose for interactions and visuals. No input
        // integration, replay or per-packet CharacterController recreation.
        internal void AcceptReplicaPose(Vector3 point, Vector3 velocity, float fall, Rigidbody platform)
        {
            simulationTime = Time.time;
            transform.position = point;
            movementVelocity = velocity;
            verticalVelocity = fall;
            groundPlatform = platform;
            if (platform)
            {
                previousPlatformPosition = platform.position;
                previousPlatformRotation = platform.rotation;
            }
            if (IsGrounded) lastGroundedTime = simulationTime;
        }

        public void RestoreMotion(Vector3 point, Vector3 velocity, float fallSpeed, float groundedAge, float jumpAge, Rigidbody platform)
        {
            controller.enabled = false;
            if (view && groundPlatform && !platform) view.localPosition = neutralEye;
            transform.position = point;
            controller.enabled = true;
            movementVelocity = velocity;
            verticalVelocity = fallSpeed;
            lastGroundedTime = simulationTime - groundedAge;
            lastJumpPressedTime = simulationTime - jumpAge;
            // The client will replay unacknowledged input from this snapshot.
            jumpHeld = false;
            bootsPlanted = false;
            groundPlatform = platform;
            if (platform)
            {
                previousPlatformPosition = platform.position;
                previousPlatformRotation = platform.rotation;
            }
        }

        public bool ServerControlled { get; set; }
        public bool Replica { get; set; }
        public bool RemoteAvatar { get; set; }
        public bool MenuOpen => menuOpen;
        internal bool HasGameplayPointer => isActiveAndEnabled && !ServerControlled && !RemoteAvatar &&
            !menuOpen && !Climbing && Application.isFocused && Cursor.lockState == CursorLockMode.Locked &&
            cursorLockFrame != Time.frameCount;
        public Transform View => view;
        internal void SnareRoll(float roll)
        {
            if(view) view.localRotation=Quaternion.Euler(pitch,0,roll);
        }
        // A visual lean must not change which station a held interaction is targeting.
        private Vector3 neutralEye;
        internal Vector3 StationEye => view.parent ? view.parent.TransformPoint(neutralEye) : view.position;
        public float Pitch => pitch;

        public bool IsSwimming { get; private set; }
        public bool IsGrounded { get; private set; }
        public float MovementAmount { get; private set; }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            pressure = GetComponent<Inventory.FishingProfile>();
            injury = GetComponent<PlayerHealth>();
            harborMask = LayerMask.GetMask("Harbor");
            int diverLayer = LayerMask.NameToLayer("Divers");
            if (diverLayer >= 0)
            {
                gameObject.layer = diverLayer;
                // A layer rule survives respawn and climbing, which toggle the capsule.
                Physics.IgnoreLayerCollision(diverLayer, diverLayer);
            }
            if (view == null && Camera.main != null)
                view = Camera.main.transform;
            if (view) neutralEye = view.localPosition;
            if (swimAnimation == null)
                swimAnimation = GetComponentInChildren<SwimAnimationController>(true);
        }

        private void Start()
        {
            if (view != null) pitch = Mathf.DeltaAngle(0f, view.localEulerAngles.x);
            if (!ServerControlled && !Replica && !menuOpen)
            {
                wantsCursorLock = lockCursorOnStart;
                SetCursorLocked(wantsCursorLock);
            }
        }

        private void Update()
        {
            if (Climbing)
            {
                if (!Replica) AdvanceClimb();
                return;
            }
            if (!ServerControlled && !RemoteAvatar && !menuOpen)
            {
                HandleCursor();
                HandleLook();
            }
            if (Replica || ServerControlled || InGuardianAttack || RaftSeat) return;
            simulationTime = Time.time;
            stepSeconds = Time.deltaTime;
            if (!StandFast(menuOpen))
            {
                PrepareMovement();
                HandleMovement();
            }

            swimAnimation?.SetMovementState(IsSwimming, MovementAmount);
        }

        public void Configure(Transform cameraTransform, SwimAnimationController animation = null)
        {
            view = cameraTransform;
            swimAnimation = animation;
        }

        private Transform cachedRailBoat, spareRailBoat;
        private BoxCollider[] boardingRails, spareRails;

        // Use the same swim step or gunwale check for
        // the HUD, local climb start and host validation.
        internal bool FindBoardingGrip(Transform boat, out Vector3 grip, out Vector3 side)
        {
            grip = side = Vector3.zero;
            if (!boat) return false;
            if (boat.TryGetComponent<Boats.BoatPrefab>(out var vessel) && vessel.HasWorkDeck)
                return vessel.SwimStep(transform.position, out grip, out side);
            if (cachedRailBoat != boat)
            {
                // Checking both co-op hulls every swim tick must not rescan their hierarchies.
                var rails = spareRailBoat == boat ? spareRails :
                    System.Array.FindAll(boat.GetComponentsInChildren<BoxCollider>(), rail => rail.name == "Gunwale");
                spareRailBoat = cachedRailBoat;
                spareRails = boardingRails;
                cachedRailBoat = boat;
                boardingRails = rails;
            }

            Vector3 swimmer = boat.InverseTransformPoint(transform.position);
            float nearest = 1.95f * 1.95f;
            foreach (var rail in boardingRails)
            {
                if (!rail || !rail.enabled || !rail.gameObject.activeInHierarchy) continue;
                Vector3 local = rail.transform.InverseTransformPoint(transform.position) - rail.center;
                float length = rail.size.z * .5f;
                if (Mathf.Abs(local.z) > length + .15f) continue;

                Vector3 top = new(0, rail.size.y * .5f, Mathf.Clamp(local.z, -length + .2f, length - .2f));
                Vector3 worldGrip = rail.transform.TransformPoint(rail.center + top);
                Vector3 localGrip = boat.InverseTransformPoint(worldGrip);
                Vector3 railSide = Vector3.right * Mathf.Sign(localGrip.x);
                if (Vector3.Dot(swimmer - localGrip, railSide) < -.12f) continue;
                Vector3 offset = worldGrip - transform.position;
                float horizontal = Vector3.ProjectOnPlane(offset, Vector3.up).sqrMagnitude;
                if (offset.y < -.5f || offset.y > 2.5f || horizontal >= nearest) continue;
                nearest = horizontal;
                grip = localGrip;
                side = railSide;
            }
            return side != Vector3.zero;
        }

        public bool BeginClimb(Transform boat)
        {
            if (Carried || Climbing || !FindBoardingGrip(boat, out var grip, out outward)) return false;
            GripLocal = grip;
            climbBoat = boat;
            approach = boat.InverseTransformPoint(transform.position);
            lowStep = boat.TryGetComponent<Boats.BoatPrefab>(out var vessel) && vessel.HasWorkDeck;
            landing = lowStep ? new Vector3(grip.x-outward.x*.71f,.082f,grip.z)
                : new Vector3(Mathf.Clamp(grip.x, -.21f, .21f), .06f, Mathf.Clamp(grip.z, -1.52f, 1.38f));
            initialYaw = transform.eulerAngles.y;
            initialPitch = pitch;
            completedHold = false;
            railDuration = ClimbSeconds;
            climbTime = Time.time;
            ClimbPhase = 0;
            BoardingRevision++;
            controller.enabled = false;
            groundPlatform = null;
            IsSwimming = IsGrounded = false;
            MovementAmount = verticalVelocity = 0;
            movementVelocity = Vector3.zero;
            lastJumpPressedTime = lastGroundedTime = float.NegativeInfinity;
            return true;
        }

        private void AdvanceClimb()
        {
            if (ServerControlled ? !completedHold && Time.unscaledTime > holdDeadline :
                menuOpen || !Application.isFocused)
            {
                DropFromRail();
                return;
            }
            float t = ClimbPhase = Mathf.Clamp01((Time.time - climbTime) / railDuration);
            if (ServerControlled && !completedHold && t >= 1) return;
            float Ease(float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));
            Vector3 normal = climbBoat.TransformDirection(outward);
            float yaw = Quaternion.LookRotation(-normal).eulerAngles.y;
            Vector3 hang = Grip + normal * .41f - Vector3.up * 1.42f;
            Vector3 point = Vector3.Lerp(climbBoat.TransformPoint(approach), hang, Ease(0, .28f));
            // Pull close, press down on the rim, then swing the legs across.
            point += (Vector3.up * .83f - normal * .23f) * Ease(.28f, .59f);
            point += Vector3.up * .68f * Ease(.55f, .78f);
            Vector3 deck = climbBoat.TransformPoint(landing);
            float height = Mathf.Lerp(point.y, deck.y, Ease(.8f, 1));
            point = Vector3.Lerp(point, deck, Ease(.59f, .93f));
            point.y = height;
            transform.position = point;
            RestoreLook(Quaternion.Euler(0, Mathf.LerpAngle(initialYaw, yaw, Ease(0, .26f)), 0),
                Mathf.Lerp(initialPitch, 32, Ease(0, .28f)) + 22 * Ease(.3f, .6f) - 36 * Ease(.65f, 1));
            if (t < 1) return;
            if (pressure) pressure.LessonDone(Inventory.FishingProfile.Lesson.Board);
            // A completed hold always lands on deck, even during a gale.
            climbBoat = null;
            controller.enabled = true;
            verticalVelocity = -1;
        }

        public void SetReplicaClimb(Transform boat, Vector3 grip, float phase)
        {
            climbBoat = boat;
            lowStep = boat && boat.TryGetComponent<Boats.BoatPrefab>(out var vessel) && vessel.HasWorkDeck;
            GripLocal = grip;
            ClimbPhase = phase;
            if (!RemoteAvatar) controller.enabled = !boat;
        }

        // Boarding should not carry underwater momentum or the old ground contact onto the deck.
        public void Board(Transform entry)
        {
            RaftSeat=Pressurized=false;
            climbBoat = null;
            BoardingRevision++;
            controller.enabled = false;
            transform.SetPositionAndRotation(entry.position, Quaternion.Euler(0, entry.eulerAngles.y, 0));
            controller.enabled = true;
            movementVelocity = Vector3.zero;
            verticalVelocity = 0;
            groundPlatform = null;
            IsSwimming = false;
            IsGrounded = false;
            lastJumpPressedTime = lastGroundedTime = float.NegativeInfinity;
            pitch = 18f;
            if (view != null) view.SetLocalPositionAndRotation(neutralEye, Quaternion.Euler(pitch, 0, 0));
        }

        public void SetMenuOpen(bool open)
        {
            if (open && !menuOpen) bootsPlanted=false;
            menuOpen = open;
            if (ServerControlled || RemoteAvatar) return;
            wantsCursorLock = !open;
#if UNITY_EDITOR
            restoreGameView = !open;
#endif
            SetCursorLocked(wantsCursorLock && isActiveAndEnabled && Application.isFocused);
        }

        public void StepNetworkInput(Vector2 move, float vertical, float yaw, float lookPitch, bool jump, float seconds, bool weights = false, bool holdingMenu = false)
        {
            if (Climbing || InGuardianAttack || RaftSeat) return;
            stepSeconds = seconds;
            simulationTime += seconds;
            if (!holdingMenu && !menuOpen) transform.rotation = Quaternion.Euler(0, yaw, 0);
            pitch = Mathf.Clamp(lookPitch, pitchLimits.x, pitchLimits.y);
            view.localRotation = Quaternion.Euler(pitch, 0, 0);
            if (StandFast(menuOpen || holdingMenu)) return;
            PrepareMovement();
            ReadJump(jump, jump || vertical > 0);
            MoveWithInput(Vector2.ClampMagnitude(move, 1), Mathf.Clamp(vertical, -1, 1), weights);
        }

        public void RestoreLook(Quaternion facing, float look)
        {
            transform.rotation = facing;
            pitch = look;
            view.localRotation = Quaternion.Euler(pitch, 0, 0);
        }

        public void SetNetworkState(bool swimming, bool grounded, float movement)
        {
            IsSwimming = swimming;
            IsGrounded = grounded;
            MovementAmount = movement;
        }

        private void LateUpdate()
        {
#if UNITY_EDITOR
            // GameView disables cursor capture on Escape until its next mouse-down.
            if (restoreGameView && Keyboard.current?.escapeKey.isPressed != true)
            {
                restoreGameView = false;
                var window = UnityEditor.EditorWindow.focusedWindow;
                if (window && window.GetType().Name == "GameView" && isActiveAndEnabled && !menuOpen)
                {
                    var allow = window.GetType().GetMethod("AllowCursorLockAndHide",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
                        null, new[] { typeof(bool) }, null);
                    allow?.Invoke(window, new object[] { true });
                    SetCursorLocked(true);
                }
            }
#endif
            if (wantsCursorLock && !menuOpen && !ServerControlled && !RemoteAvatar && Application.isFocused &&
                (Cursor.lockState != CursorLockMode.Locked || Cursor.visible))
                SetCursorLocked(true);
        }

        private void HandleCursor()
        {
            Mouse mouse = Mouse.current;
            // A click reaches this component only while the game window has focus.
            if (Application.isFocused && mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            {
                wantsCursorLock = true;
                SetCursorLocked(true);
            }
        }

        private void SetCursorLocked(bool locked)
        {
            // Closing a menu or recapturing the cursor must not also use the held item.
            if (locked) cursorLockFrame = Time.frameCount;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void HandleLook()
        {
            if (cursorLockFrame == Time.frameCount || view == null || Mouse.current == null || Cursor.lockState != CursorLockMode.Locked)
                return;

            Vector2 look = Mouse.current.delta.ReadValue() * mouseSensitivity;
            transform.Rotate(Vector3.up, look.x, Space.World);
            pitch = Mathf.Clamp(pitch - look.y, pitchLimits.x, pitchLimits.y);
            view.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        private void PrepareMovement()
        {
            platformDelta = Vector3.zero;
            if (groundPlatform) ApplyPlatformMotion();
            if (OceanRenderer.Active is { HasFloor: true } coast)
            {
                var feet = coast.TouchLand(transform.position);
                if (feet != transform.position)
                    RestoreMotion(feet, Vector3.zero, 0, 10, 10, null);
            }
            ProbeGround();
            UpdateSwimmingState();
        }

        private void UpdateSwimmingState()
        {
            // Waves can wash over the landing. Keep dry feet planted until
            // the player actually steps off the boarding surface.
            if (pressure && pressure.AtHarbor && IsGrounded && transform.position.y >= pressure.SeaLevel)
            {
                IsSwimming = false;
                return;
            }
            if (FulmarLine.Walk(transform.position + Vector3.up * .82f) || Boats.DivingBell.Dry(transform.position + Vector3.up * .82f) || !WaterHeightSampler.TrySample(transform.position, out WaterSample water))
            {
                IsSwimming = false;
                return;
            }

            float feetDepth = water.height - transform.position.y;
            // Leave the head in air and the feet in water, even with powered fins.
            surfaceRise = Mathf.Max(0, feetDepth - Mathf.Max(swimEnterDepth + .15f, surfaceSwimDepth));
            IsSwimming = !groundPlatform && (IsSwimming ? feetDepth > swimExitDepth : feetDepth > swimEnterDepth);
            if (IsSwimming)
            {
                groundPlatform = null;
                IsGrounded = false;
            }
        }

        // Keep analog input normalized; Shift is interpreted by the same motor
        // on the host and client as a dry-land sprint or an underwater ballast stroke.
        internal Vector2 Pace(Vector2 input, bool shift) => Vector2.ClampMagnitude(input, 1f);

        // Local play and client prediction send the same vertical input to the motor.
        internal static float SwimAxis(Keyboard keyboard) =>
            (DiveBindings.Held(keyboard,DiveBindings.Binding.Jump) ? 1f : 0f) -
            (keyboard.shiftKey.isPressed || keyboard.cKey.isPressed ? 1f : 0f);

        private void HandleMovement()
        {
            Keyboard keyboard = ServerControlled || !Application.isFocused ? null : Keyboard.current;
            Vector2 input = Vector2.zero;
            float vertical = 0f;
            if (!menuOpen && keyboard != null)
            {
                input = DiveBindings.Movement(keyboard);
                input = Pace(input, keyboard.shiftKey.isPressed);
                vertical = SwimAxis(keyboard);
                ReadJump(DiveBindings.Pressed(keyboard,DiveBindings.Binding.Jump),DiveBindings.Held(keyboard,DiveBindings.Binding.Jump));
            }
            else
            {
                jumpHeld = DiveBindings.Held(keyboard,DiveBindings.Binding.Jump);
                lastJumpPressedTime = float.NegativeInfinity;
            }

            MoveWithInput(input, vertical, !menuOpen && keyboard != null && keyboard.shiftKey.isPressed);
        }

        private void MoveWithInput(Vector2 input, float vertical, bool weights)
        {
            if (Carried) { MovementAmount = 0; return; }
            if (HasPanel) { input *= .79f; vertical *= .79f; }
            if (Carrying) { input *= .61f; vertical *= .61f; }

            MovementAmount = input.magnitude;
            if(!HasPanel && !Carrying && !Pulling && !Struggling && !InGuardianAttack && controller.enabled &&
                (FarSound.Climb(transform.position,transform.forward*input.y+transform.right*input.x,stepSeconds,out var step) ||
                IsSwimming && vertical==0 && FulmarLine.Follow(transform.position,transform.forward*input.y+transform.right*input.x,stepSeconds,out step)))
            {
                groundPlatform=null;
                lastJumpPressedTime=float.NegativeInfinity;
                verticalVelocity=0;
                movementVelocity=Vector3.zero;
                controller.Move(step);
                return;
            }
            if (IsSwimming)
            {
                lastJumpPressedTime = float.NegativeInfinity;
                MoveSwimming(input, vertical, weights);
            }
            else
                MoveWalking(input,weights);
        }

        internal Boats.BoatPrefab[] VisitableBoats;
        internal static bool AcceptsVisitors(Boats.BoatPrefab boat) =>
            boat && boat.isActiveAndEnabled && !boat.Uncrewed && !boat.Underway &&
            boat.AtRest && boat.WinchDirection==0;

        // Zero is home or open water. Visiting slots are one-based in all three pose streams.
        internal byte VisitSlot
        {
            get
            {
                if(VisitableBoats==null)return 0;
                var deck=Climbing ? climbBoat : DeckFrame;
                if(!deck || (jumpBoat && deck==jumpBoat.transform))return 0;
                for(int i=0;i<VisitableBoats.Length;i++)
                    if(VisitableBoats[i] && VisitableBoats[i].transform==deck)return (byte)(i+1);
                return 0;
            }
        }
        internal bool VisitingDeck => VisitSlot!=0;
        private Boats.BoatPrefab WalkingDeck
        {
            get
            {
                int visit=VisitSlot;
                return visit!=0 ? VisitableBoats[visit-1] : pressure ? pressure.Boat : null;
            }
        }
        private Boats.BoatPrefab jumpBoat;
        internal void AssignVessel(Boats.BoatPrefab vessel) => jumpBoat = vessel;
        private bool IsNearBoat()
        {
            if (!jumpBoat) jumpBoat = GetComponent<Inventory.FishingProfile>()?.Boat;
            if(NearHull(jumpBoat))return true;
            if(VisitableBoats!=null)foreach(var hull in VisitableBoats)
                if(hull!=jumpBoat && AcceptsVisitors(hull) && NearHull(hull))return true;
            return false;
        }

        private bool NearHull(Boats.BoatPrefab vessel)
        {
            if (!vessel) return false;
            Vector3 point = vessel.transform.InverseTransformPoint(transform.position);
            if (vessel.HasWorkDeck)
                return Mathf.Abs(point.x) < vessel.HalfBeam + 1.48f && point.z < vessel.BowLength + .81f &&
                    point.z > -vessel.SternLength - .85f && point.y > -2.05f && point.y < 2.54f;
            return Mathf.Abs(point.x) < 2.65f && Mathf.Abs(point.z) < 3.7f &&
                point.y > -1.65f && point.y < 2.4f;
        }

        private void MoveWalking(Vector2 input,bool sprint)
        {
            float pace = sprint ? 1.15f : 1f;
            Vector3 desired = (transform.right * input.x + transform.forward * input.y) * (moveSpeed*pace);
            float acceleration = IsGrounded ? groundAcceleration : airAcceleration;
            Vector3 planar = new Vector3(movementVelocity.x, 0f, movementVelocity.z);
            planar = Vector3.MoveTowards(planar, desired, acceleration * stepSeconds);
            // Swimming uses a 3D velocity. Gravity and jumps own vertical movement
            // on foot, including when a network correction puts us back on deck.
            movementVelocity = planar;

            bool bufferedJump = simulationTime - lastJumpPressedTime <= jumpBufferTime;
            bool canJump = simulationTime - lastGroundedTime <= coyoteTime;
            // A dock, gangway and moored deck all use shore movement, so OnDeck
            // is false even with solid footing. Only discard an airborne press
            // outside the normal grace window to prevent a bounce on landing.
            if (bufferedJump && !canJump && IsNearBoat()) lastJumpPressedTime = float.NegativeInfinity;
            var vessel = Aboard ? WalkingDeck : null;
            bool guarded = vessel && vessel.TransitGuard && groundPlatform.transform == vessel.transform;
            if (bufferedJump && canJump)
            {
                verticalVelocity = Mathf.Sqrt(jumpHeight * 2f * gravity);
                // ApplyPlatformMotion carries the full change of hull pose each tick,
                // including acceleration and braking. Air control stays deck-relative.
                if (!guarded) groundPlatform = null;
                lastJumpPressedTime = float.NegativeInfinity;
                lastGroundedTime = float.NegativeInfinity;
                IsGrounded = false;
            }
            else if (IsGrounded && verticalVelocity < 0f)
            {
                verticalVelocity = -2f;
            }

            verticalVelocity -= gravity * stepSeconds;
            Vector3 motion = platformDelta + movementVelocity * stepSeconds;
            float fall = verticalVelocity * stepSeconds;
            if (OnDeck && planar.sqrMagnitude < .000001f)
            {
                // Keep a stationary pair of boots over the same plank. A rolling hull can
                // otherwise nudge the capsule downhill a few millimetres every frame.
                var rotation = groundPlatform.rotation;
                var local = Quaternion.Inverse(rotation) * (transform.position + platformDelta - groundPlatform.position);
                if (!bootsPlanted) stance = local;
                bootsPlanted = true;
                Vector3 correction = stance - local;
                correction.y = 0;
                motion += rotation * Vector3.ClampMagnitude(correction, .8f * stepSeconds);
                fall = Mathf.Max(deckCorrection, fall);
            }
            else bootsPlanted = false;
            if (guarded)
            {
                Quaternion inverse = Quaternion.Inverse(groundPlatform.rotation);
                Vector3 local = inverse * (transform.position + motion - groundPlatform.position);
                // Hull contours are authored before the prefab's uniform scale.
                float scale = groundPlatform.transform.lossyScale.x;
                Vector3 safe = vessel.SafeDeckPoint(local/scale,controller.radius/scale);
                Vector3 inward = safe*scale-local;
                if (inward.sqrMagnitude > .00000001f)
                {
                    motion += groundPlatform.rotation * inward;
                    Vector3 normal = Vector3.ProjectOnPlane(groundPlatform.rotation * inward,Vector3.up).normalized;
                    movementVelocity -= normal * Mathf.Min(0, Vector3.Dot(movementVelocity,normal));
                }
            }
            Vector3 riding = transform.position + platformDelta;
            // Rise and fall along the same deck normal as the rotating platform.
            var jumpAxis = Aboard && !IsGrounded ? groundPlatform.rotation * Vector3.up : Vector3.up;
            CollisionFlags flags = MoveThroughPassage(motion + jumpAxis * fall);
            if (OnDeck && pressure && !Carried && input.sqrMagnitude > .001f)
                pressure.WalkDeck(Mathf.Min(planar.magnitude * stepSeconds, Vector3.Dot(transform.position-riding, desired.normalized)));
            if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
                verticalVelocity = 0f;
            if ((flags & CollisionFlags.Below) != 0 && verticalVelocity < 0f)
                verticalVelocity = -2f;
        }

        [Header("Rescue line")]
        [SerializeField, Min(1)] private float pullSpeed = 4.5f;
        [SerializeField, Min(.1f)] private float perHelper = 2f;
        [SerializeField, Min(0)] private float rescueMarginSeconds = 5;
        [SerializeField, Min(0)] private float rescueMinimumOxygen = 10;
        internal bool EmergencyPull { get; private set; }
        internal bool Pulling => EmergencyPull || Helpers > 0;
        private Vector3 tow;
        private float contactUntil, latchSpeed;
        internal bool Struggling => InGuardianAttack || Time.time < contactUntil && !Climbing && !Pulling && IsSwimming;

        // Short lease renewed by host simulation or fresh snapshots. A lost release
        // packet can never leave a diver stuck after the connection closes.
        internal void PredatorContact(bool held, Vector3 pull = default, float mobility = 0)
        {
            contactUntil = held ? Time.time + .65f : 0;
            tow = pull;
            latchSpeed = mobility;
        }

        internal float RescueMargin => rescueMarginSeconds;
        internal float RetrievalSpeed(Boats.BoatPrefab boat, int hands) =>
            (pullSpeed + perHelper * Mathf.Max(0, hands - 1)) * Boats.BoatPrefab.Factor(boat.Storage.rescueLevel);

        internal bool NeedsRescue(Boats.BoatPrefab boat, PlayerVitals vitals, int side)
        {
            if (vitals.UnlimitedOxygen) return false;
            // Stay latched through swells until we reach the boarding side.
            if (EmergencyPull) return true;
            if (!vitals.HeadUnderwater || vitals.DrainRate <= 0) return false;
            Vector3 delta = boat.RescuePoint(side) - transform.position;
            delta.y = vitals.DepthMeters;
            // Only the part above the suit's closed-circuit depth consumes tank oxygen.
            float openFraction = Mathf.Clamp01(vitals.ClosedCircuitDepth / Mathf.Max(.1f, vitals.DepthMeters));
            float seconds = delta.magnitude * openFraction / RetrievalSpeed(boat, 1);
            return vitals.Oxygen <= Mathf.Max(rescueMinimumOxygen, (seconds + rescueMarginSeconds) * vitals.DrainRate);
        }
        internal bool Hooked, ChamberLine, ChamberEmergency, Seating;
        internal int DeckWork;
        private Boats.BoatPrefab rescueBoat;
        internal int RopeSide { get; private set; }
        internal int Helpers { get; private set; }
        internal Vector3 RopeAnchor => rescueBoat.Bow(true);
        internal void SetRescue(Boats.BoatPrefab boat, int side, int helpers, bool automatic)
        {
            EmergencyPull = side != 0 && automatic;
            rescueBoat = boat;
            RopeSide = side;
            Helpers = side == 0 ? 0 : Mathf.Clamp(helpers, 0, 3);
        }

        private void MoveSwimming(Vector2 input, float verticalInput, bool weights)
        {
            Vector3 forward = swimInViewDirection && view != null ? view.forward : transform.forward;
            Vector3 desiredDirection = forward * input.y + transform.right * input.x + Vector3.up * verticalInput;
            if (desiredDirection.sqrMagnitude > 1f)
                desiredDirection.Normalize();

            Vector3 desiredVelocity = desiredDirection * swimSpeed;
            desiredVelocity.y += verticalInput * Mathf.Max(0f, verticalSwimSpeed - swimSpeed);
            // Powered ballast on the deep rigs. Keep horizontal steering and fine positioning unchanged.
            float thrust = pressure && pressure.Catalog ? Mathf.Lerp(1, Mathf.Min(3, 1 + .5f*(pressure.Suit.tier-1)),
                Mathf.InverseLerp(35, 135, pressure.PressureDepth)) : 1;
            desiredVelocity.y *= thrust;
            // Thrust follows forward input. Backpedalling and fine lateral steering remain unpowered.
            float assist = !Pulling && !Hooked && !Struggling ? DriveBonus * Mathf.Clamp01(input.y) : 0;
            desiredVelocity += forward * (swimSpeed * assist);
            if (pressure && desiredVelocity.y>0 && !Pulling && !Carried)
                desiredVelocity.y *= 1-pressure.CatchDrag;
            float swimFactor = FinMultiplier * (1+.03f*(pressure?pressure.Research(2):0)) * (1 + DevSwimStep * .25f) * (Injured ? injury.injuredSpeed : 1);
            if(PoolPace && pressure && pressure.AtHarbor)
            {
                // Practice pace excludes purchased fins, gear, research, food and loadout drag.
                desiredVelocity=desiredDirection*swimSpeed;
                desiredVelocity.y+=verticalInput*Mathf.Max(0f,verticalSwimSpeed-swimSpeed);
                swimFactor=thrust=1;
            }
            if(Soaring)
            {
                desiredVelocity=FoilMotion(forward,input,stepSeconds);
                swimFactor=1;
                thrust=1;
            }
            else Incidence=0;
            // A slack line has no effect. Resistance affects outward input only, never current, rescue or inertia.
            if(BuddyOut.sqrMagnitude>.0001f && !Pulling && !Hooked && !Carried)
                desiredVelocity-=BuddyOut*Mathf.Max(0,Vector3.Dot(desiredVelocity,BuddyOut.normalized));
            if(!PoolPace || !pressure || !pressure.AtHarbor)desiredVelocity *= SwimControl*(HaulingRam?(BracedRam?.946f:.73f):1)*(Roast?1.08f:1);
            movementVelocity = Vector3.MoveTowards(movementVelocity, desiredVelocity * swimFactor,
                swimAcceleration * swimFactor * thrust * stepSeconds);
            movementVelocity = Vector3.MoveTowards(movementVelocity, Vector3.zero, waterDrag * 0.15f * stepSeconds);
            verticalVelocity = 0f;
            if (Seating && !Hooked && rescueBoat && rescueBoat.Bell.Ready && rescueBoat.Bell.Lock.owner==CabinSeat)
            {
                // Clear the flap before automatic equalisation. No line force or
                // helper input is applied to a swimmer inside the vestibule.
                var waist=rescueBoat.Bell.Local(rescueBoat,transform.position);
                if (Boats.CabinLock.InLock(waist) && waist.z>5.82f)
                {
                    movementVelocity=Vector3.zero;
                    SwimStep(Vector3.ClampMagnitude(rescueBoat.Bell.Point(rescueBoat,new(0,-1.18f,5.79f))-transform.position,3.6f*stepSeconds));
                    return;
                }
            }
            if (Pulling && rescueBoat)
            {
                if (ChamberLine && rescueBoat.Bell.Ready && (!EmergencyPull || ChamberEmergency))
                {
                    movementVelocity = Vector3.zero;
                    SwimStep(Vector3.ClampMagnitude(rescueBoat.Bell.RescueWaypoint(rescueBoat, transform.position, CabinSeat, ChamberEmergency) - transform.position,
                        RetrievalSpeed(rescueBoat, Helpers) * stepSeconds));
                    return;
                }
                // Approach outside the gunwale so the capsule clears the keel. Stop at swimming height.
                var target = rescueBoat.RescuePoint(RopeSide);
                target.y = WaterHeightSampler.TrySample(target, out WaterSample surface)
                    ? surface.height - 1.05f : rescueBoat.transform.position.y - 1.05f;
                var delta = target - transform.position;
                if (delta.y > 0 && (Mathf.Abs(rescueBoat.transform.InverseTransformPoint(transform.position).x) < rescueBoat.KeelClearance ||
                    Vector3.ProjectOnPlane(delta, Vector3.up).sqrMagnitude > 1f))
                    delta.y = Mathf.Max(0, delta.y - 1.5f);
                movementVelocity = Vector3.zero;
                delta=FarSound.Tow(transform.position,transform.position+delta)-transform.position;
                SwimStep(Vector3.ClampMagnitude(delta, RetrievalSpeed(rescueBoat, Helpers) * stepSeconds));
                return;
            }
            if (Struggling)
            {
                movementVelocity = tow + desiredVelocity * (swimFactor * latchSpeed);
                SwimStep(movementVelocity * stepSeconds);
                return;
            }
            // Scale only the active downward stroke, before terrain and pressure checks.
            // Keeping the bonus out of velocity prevents residual boost on release.
            Vector3 motion = movementVelocity * stepSeconds;
            // Riding a stream requires an active stroke. Idle divers, rescues and grabs never drift.
            var flow=Current+LegendFlow;
            if (flow.sqrMagnitude>0 && desiredVelocity.sqrMagnitude>.01f &&
                !Boats.DivingBell.Sheltered(transform.position+Vector3.up*.8f))
                motion+=flow*stepSeconds;
            // Both assists share the ordinary pressure, capsule, hull and surface constraints.
            // They add displacement only during the stroke, never stored velocity.
            motion+=DeviceStroke(forward,input.y,stepSeconds,motion);
            if(verticalInput>.48f && !Carried && !Hooked && FarSound.Shaft(transform.position,2.65f,out _))
                motion.y+=5.6f*stepSeconds;
            if (motion.y > surfaceRise)
            {
                motion.y = surfaceRise;
                movementVelocity.y = Mathf.Min(0, movementVelocity.y);
            }
            if (weights && desiredVelocity.y < 0 && motion.y < 0 && pressure)
                motion.y *= 1 + pressure.DescentBonus(pressure.ActiveWeights);
            if(!Hooked && !Carried && ReturnCurrent.Radius(transform.position)>ReturnCurrent.Start)
                motion=ReturnCurrent.Swim(transform.position,motion,stepSeconds);
            SwimStep(motion);
        }

        // The host also simulates divers beyond the local rendered tiles.
        private void SwimStep(Vector3 motion)
        {
            // Resistance slows the dive but leaves the escape stroke unrestricted.
            if (pressure && motion.y < 0)
                motion.y *= Mathf.Lerp(1, .5f, pressure.Stress);
            // A powered ascent during a long frame can cross several metres.
            // Sample inside each grid cell before advancing the capsule.
            int steps = Mathf.Max(1,Mathf.CeilToInt(motion.magnitude / .5f));
            Vector3 step = motion / steps;
            for (int i = 0; i < steps; i++)
            {
                var legal=Seafloor.SwimMotion(transform.position,step,controller.height);
                var water=OceanRenderer.Active;
                if(water && water.packIce.y>0 && view && !Pulling && !Hooked && !Carried && !Carrying &&
                    !InGuardianAttack && !ChamberLine && !Struggling)
                    legal=WinterLead.Limit(water.packIce,view.position,legal,WaterHeightSampler.Sample(view.position+legal).height);
                MoveThroughPassage(legal);
            }
        }

        CollisionFlags MoveThroughPassage(Vector3 motion)
        {
            var feet=transform.position;
            int exclude = (controller.excludeLayers.value & ~harborMask) | HarborExclusion;
            if (controller.excludeLayers.value != exclude) controller.excludeLayers = exclude;
            var step=Boats.DivingBell.Passage(feet,motion,CabinSeat);
            return controller.Move(IsSwimming ? MermaidCourt.Passage(pressure,feet,step) : step);
        }

        private void ProbeGround()
        {
            // Start above the deck. Sphere casts ignore colliders they overlap at the origin.
            float radius = Mathf.Max(0.08f, controller.radius * 0.8f);
            const float lift = .23f;
            // Probe the new contact point, not the previous frame's deck height.
            bool deckJump = Aboard && !IsGrounded;
            Vector3 origin = transform.position + platformDelta + Vector3.up * (radius + lift);
            bool hitGround = Physics.SphereCast(origin, radius, Vector3.down, out RaycastHit hit,
                groundProbeDistance + lift, EnvironmentMask & ~HarborExclusion, QueryTriggerInteraction.Ignore);
            hitGround &= hit.normal.y >= Mathf.Cos(controller.slopeLimit * Mathf.Deg2Rad) && verticalVelocity <= 0f;
            if (deckJump)
            {
                // The normal ground probe and the seam fallback reach too high for
                // landing. Keep the frame until real contact or a fall below deck.
                hitGround &= hit.distance <= lift + controller.skinWidth + .035f;
                if (!hitGround && (verticalVelocity > 0 || !controller.isGrounded))
                {
                    var feet = transform.position + platformDelta - groundPlatform.position;
                    if (Vector3.Dot(feet,groundPlatform.rotation * Vector3.up) > -.25f) return;
                }
            }
            IsGrounded = verticalVelocity <= 0f && (controller.isGrounded || hitGround);
            if (IsGrounded)
                lastGroundedTime = simulationTime;

            // A berthed hull is a stationary harbor floor. Keep shore poses
            // in world space so a teammate casting off cannot move our feet.
            Rigidbody candidate = hitGround && (!pressure || !pressure.AtHarbor) && hit.rigidbody &&
                hit.rigidbody.TryGetComponent<Boats.BoatController>(out _) ? hit.rigidbody : null;
            if (candidate)
            {
                // Convert the smaller probe sphere to capsule clearance on a pitched hull.
                float up = hit.normal.y;
                deckCorrection = lift - hit.distance + (controller.skinWidth + .005f +
                    (controller.radius - radius) * (1 - up)) / up;
            }
            else if (groundPlatform && WalkingDeck is Boats.BoatPrefab ridingBoat && ridingBoat &&
                (ridingBoat.TransitGuard || bootsPlanted && (!pressure || !pressure.AtHarbor)) &&
                groundPlatform.transform == ridingBoat.transform)
            {
                // A pitching gunwale can obscure the ground probe for a step. Preserve the
                // existing ride across that seam, never attach a swimmer or a boarding diver.
                // At anchor only stationary feet get this grace. Walking and jumping
                // still let a player leave, including through the boarding notches.
                float scale = groundPlatform.transform.lossyScale.x;
                Vector3 local = Quaternion.Inverse(groundPlatform.rotation) *
                    (transform.position + platformDelta - groundPlatform.position) / scale;
                if (local.y > -.2f && local.y < .8f &&
                    (ridingBoat.SafeDeckPoint(local,controller.radius/scale)-local).sqrMagnitude < .25f)
                {
                    deckCorrection = Mathf.Min(0,(.1f-local.y)*scale);
                    IsGrounded = true;
                    lastGroundedTime = simulationTime;
                    return;
                }
            }
            if (candidate == groundPlatform)
                return;

            bootsPlanted = false;
            groundPlatform = candidate;
            if (groundPlatform != null)
            {
                previousPlatformPosition = groundPlatform.position;
                previousPlatformRotation = groundPlatform.rotation;
            }
        }

        private void ApplyPlatformMotion()
        {
            if (groundPlatform == null)
                return;

            Quaternion rotationDelta = groundPlatform.rotation * Quaternion.Inverse(previousPlatformRotation);
            Vector3 relative = transform.position - previousPlatformPosition;
            Vector3 target = groundPlatform.position + rotationDelta * relative;
            platformDelta = target - transform.position;
            transform.Rotate(Vector3.up, Mathf.DeltaAngle(previousPlatformRotation.eulerAngles.y,groundPlatform.rotation.eulerAngles.y), Space.World);
            // While walking across a fast turning deck, separate the rigid
            // change of reference frame from the capsule's own collision sweep.
            if (OnDeck && platformDelta.sqrMagnitude > .09f)
            {
                transform.position=target;
                platformDelta=Vector3.zero;
            }
            previousPlatformPosition = groundPlatform.position;
            previousPlatformRotation = groundPlatform.rotation;
        }
    }
}

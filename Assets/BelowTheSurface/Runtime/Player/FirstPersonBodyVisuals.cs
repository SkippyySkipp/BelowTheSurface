using BelowTheSurface.Inventory;
using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Player
{
    /// <summary>Poses the joint-centred suit meshes. The motor still owns all collision and input.</summary>
    [DisallowMultipleComponent]
    public sealed class FirstPersonBodyVisuals : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private BoatTestPlayer movement;
        [SerializeField] private Transform view;
        [SerializeField] private GameObject diverModel;

        [Header("Appearance")]
        [SerializeField] private Color suitColor = new Color32(17, 85, 106, 255);
        [SerializeField] private Color accentColor = new Color32(255, 103, 36, 255);
        [SerializeField] private Color gloveColor = new Color32(36, 53, 73, 255);
        [SerializeField] private Color bootColor = new Color32(24, 37, 52, 255);
        [SerializeField, Range(.9f, 1.05f)] private float bodyScale = 1f;
        [SerializeField] private bool showLegs = true;
        [SerializeField] private bool castShadows = true;

        [Header("Animation")]
        [SerializeField, Range(-15, 15)] private float handHeight;
        [SerializeField, Min(0f)] private float walkSwing = 16f;
        [SerializeField, Min(0f)] private float walkFrequency = 7f;
        [SerializeField, Min(0f)] private float swimSwing = 42f;
        [SerializeField, Min(0f)] private float swimFrequency = 4.4f;
        [SerializeField, Range(0, 80)] private float swimLean = 62;
        [SerializeField] private Vector3 offhandGrip = new(-.035f, -.055f, .015f);
        [SerializeField] private Vector3 intakeAngles = new(180, 0, 0);
        [SerializeField, Min(0f)] private float bodyBob = .018f;

        private Transform body, harness;
        private Side left, right;
        private float phase, stride, swim;
        private Texture2D palette;
        private Material finish, overlapFinish;
        private Renderer[] suitRenderers;
        private bool fading;
        private PlayerInventory inventory;
        private ItemDefinition equipped;
        private Transform held;
        [SerializeField] private Material hoseMaterial, nozzleMaterial;
        private FishingProfile profile;
        private DiveInteraction interaction;
        private LineRenderer hose;
        private Transform nozzle;
        private int actionSequence;
        private float actionStart = -10f;
        private DiveInteraction.Motion motion;
        private Vector3 cameraRest;
        private Quaternion netAlignment;
        public void SetInitialAction(int sequence) => actionSequence = sequence;

        internal Material DeckMaterial => nozzleMaterial;
        public bool NetworkVacuum { get; set; }
        internal float NetworkVacuumSpeed { get; set; } = 1;
        internal int NetworkAttractor { get; set; }
        private LineRenderer ripple;
        private AudioSource buzz;

        public void ObserveAction(int sequence, DiveInteraction.Motion next, ItemDefinition fish = null)
        {
            if (sequence == actionSequence) return;
            actionSequence = sequence;
            motion = next;
            if (next == DiveInteraction.Motion.Vacuum && fish && fish.HeldModel) SendFish(fish);
            actionStart = Time.time;
            DiveAudio.Play(next switch
            {
                DiveInteraction.Motion.Climb => "Timber",
                DiveInteraction.Motion.Grab => "Flop",
                DiveInteraction.Motion.Vacuum or DiveInteraction.Motion.Pearl => "Bubbles",
                _ => "Splash"
            }, .36f, transform.position);
        }
        public bool ThirdPerson { get; set; }
        public bool SuppressBody { get; set; }

        private sealed class Side
        {
            public readonly Transform sleeve, forearm, glove, thigh, shin, boot;

            public Side(Transform root, string side)
            {
                sleeve = root.Find(side + "Sleeve");
                forearm = root.Find(side + "Forearm");
                glove = root.Find(side + "Glove");
                thigh = root.Find(side + "Thigh");
                shin = root.Find(side + "Shin");
                boot = root.Find(side + "Boot");
                // The FBX is flat so it can be edited in Blender without a rig.
                glove.SetParent(forearm);
                forearm.SetParent(sleeve);
                boot.SetParent(shin);
                shin.SetParent(thigh);
            }
        }

        public void Configure(BoatTestPlayer playerMovement, Transform cameraTransform)
        {
            movement = playerMovement;
            view = cameraTransform;
        }

        private void Awake()
        {
#if UNITY_SERVER && !UNITY_EDITOR
            SuppressBody = true;
#endif
            if (SuppressBody) { enabled = false; return; }
            if (movement == null) movement = GetComponent<BoatTestPlayer>();
            if (view == null && Camera.main != null) view = Camera.main.transform;
            if (diverModel == null || movement == null || view == null)
            {
                Debug.LogError("Assign the diver model, player motor and player camera.", this);
                enabled = false;
                return;
            }

            foreach (var arms in GetComponentsInChildren<SwimAnimationController>(true))
                if (arms.transform != transform) arms.gameObject.SetActive(false);

            cameraRest = view.localPosition;
            body = Instantiate(diverModel, transform, false).transform;
            body.name = "First Person Body";
            harness = body.Find("Harness");
            left = new Side(body, "Left");
            right = new Side(body, "Right");
            left.sleeve.SetParent(harness);
            right.sleeve.SetParent(harness);
            body.Find("Hood").SetParent(harness);
            left.thigh.gameObject.SetActive(showLegs);
            right.thigh.gameObject.SetActive(showLegs);

            // A single 16-swatch texture supplies every part, including the gloss in alpha.
            finish = new Material(harness.GetComponent<Renderer>().sharedMaterial);
            palette = Instantiate((Texture2D)finish.GetTexture("_BaseMap"));
            Tint(3, suitColor);
            Tint(5, accentColor);
            Tint(15, gloveColor);
            Tint(14, bootColor);
            palette.Apply(false, true);
            finish.SetTexture("_BaseMap", palette);
            suitRenderers = body.GetComponentsInChildren<Renderer>(true);
            foreach (var part in suitRenderers)
            {
                part.sharedMaterial = finish;
                part.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }

            // Keep the mask and hose out of the local camera, including at extreme pitch.
            Renderer hood = harness.Find("Hood").GetComponent<Renderer>();
            if (!ThirdPerson)
            {
                hood.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                hood.enabled = castShadows;
            }
            inventory = GetComponent<PlayerInventory>();
            profile = GetComponent<FishingProfile>();
            interaction = GetComponent<DiveInteraction>();
        }

        private void OnEnable()
        {
            if (inventory == null) return;
            inventory.Changed += Equip;
            Equip();
        }

        private void OnDisable()
        {
            if (ripple) ripple.gameObject.SetActive(false);
            if (body && !ThirdPerson && view) view.localPosition = cameraRest;
            if (inventory != null) inventory.Changed -= Equip;
        }

        private void Equip()
        {
            InventorySlot slot = inventory.SelectedSlot;
            if (!ThirdPerson) DisplayHeld(slot == null || slot.IsEmpty ? null : slot.Item);
        }

        public void DisplayHeld(ItemDefinition next)
        {
            if (equipped == next) return;
            if (held != null)
            {
                held.gameObject.SetActive(false);
                Destroy(held.gameObject);
                held = null;
            }
            equipped = next;
            if (equipped == null || equipped.HeldModel == null) return;
            held = Instantiate(equipped.HeldModel, right.glove, false).transform;
            held.localScale = Vector3.one * equipped.HeldScale;
            held.localPosition = equipped.GripOffset;
            if (next.ItemId == "fishing_net")
            {
                // Fit the imported handle-to-rim axis independently of FBX units.
                held.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                Bounds bounds = new Bounds(Vector3.zero, Vector3.zero);
                foreach (var part in held.GetComponentsInChildren<Renderer>())
                    bounds.Encapsulate(part.bounds);
                netAlignment = Quaternion.FromToRotation(bounds.center.normalized, Vector3.forward);
                float netScale = .85f / Mathf.Max(.001f, bounds.size.x, bounds.size.y, bounds.size.z);
                held.localScale *= netScale;
                held.localPosition = Vector3.zero;
            }
        }

        private void Tint(int index, Color color)
        {
            color.a = palette.GetPixel(index, 0).a;
            palette.SetPixel(index, 0, color);
        }

        internal Vector3 RenderOffset;
        private Vector3 renderedPosition;
        private bool smoothingGuest;

        private SuitCatalog.Suit worn;
        private Renderer[] plates = System.Array.Empty<Renderer>();

        // Brassfin uses rigid parts. Attach each shell at its original joint pivot.
        internal static Renderer[] AttachSuit(Transform rig, SuitCatalog.Suit suit, bool firstPerson)
        {
            if (!suit.model) return System.Array.Empty<Renderer>();
            var joints = rig.GetComponentsInChildren<Transform>(true);
            var pieces = suit.model.GetComponentsInChildren<MeshFilter>(true);
            var result = new System.Collections.Generic.List<Renderer>(pieces.Length);
            foreach (var piece in pieces)
            {
                string jointName = piece.name.Substring(piece.name.LastIndexOf('-')+1);
                if (firstPerson && jointName == "Hood") continue;
                var joint = System.Array.Find(joints, bone => bone.name == jointName);
                if (!joint) continue;
                var plate = new GameObject(piece.name);
                plate.transform.SetParent(joint, false);
                plate.AddComponent<MeshFilter>().sharedMesh = piece.sharedMesh;
                var renderer = plate.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = suit.finish;
                result.Add(renderer);
            }
            return result.ToArray();
        }

        private void UpdateSuit()
        {
            if (!profile || profile.Suit == worn) return;
            foreach (var plate in plates) Destroy(plate.gameObject);
            worn = profile.Suit;
            plates = AttachSuit(body, worn, !ThirdPerson);
            foreach (var plate in plates) plate.enabled = !fading;
        }

        private void UpdateOverlapFade()
        {
            if (!ThirdPerson || suitRenderers == null || !Camera.main) return;
            Vector3 offset = Camera.main.transform.position - body.position;
            float height = Mathf.Clamp(offset.y, .25f, movement.IsSwimming ? 1.05f : 1.75f);
            float distance = (offset - Vector3.up * height).magnitude;
            float opacity = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.48f, 1.35f, distance));
            bool fade = opacity < .999f;
            if (fade != fading)
            {
                if (fade && !overlapFinish)
                {
                    overlapFinish = new Material(finish) { renderQueue = 3000 };
                    overlapFinish.SetOverrideTag("RenderType", "Transparent");
                    overlapFinish.SetFloat("_Surface", 1);
                    overlapFinish.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    overlapFinish.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    overlapFinish.SetFloat("_ZWrite", 0);
                    overlapFinish.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    overlapFinish.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                }
                fading = fade;
                foreach (var plate in plates) plate.enabled = !fade;
                foreach (var renderer in suitRenderers)
                {
                    renderer.sharedMaterial = fade ? overlapFinish : finish;
                    renderer.shadowCastingMode = !fade && castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                }
            }
            if (fade) overlapFinish.SetColor("_BaseColor", new Color(1, 1, 1, opacity));
            if (held) held.gameObject.SetActive(!movement.Climbing && opacity > .12f);
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            // On a player host, remote motors advance only when input arrives.
            if (ThirdPerson && movement.ServerControlled)
            {
                if (!smoothingGuest || movement.Climbing || (renderedPosition - transform.position).sqrMagnitude > 1)
                    renderedPosition = transform.position;
                smoothingGuest = true;
                renderedPosition = Vector3.Lerp(renderedPosition, transform.position, 1 - Mathf.Exp(-26 * dt));
                RenderOffset = renderedPosition - transform.position;
            }
            stride = Mathf.MoveTowards(stride, movement.enabled ? movement.MovementAmount : 0f, 6f * dt);
            swim = Mathf.MoveTowards(swim, movement.IsSwimming ? 1f : 0f, 4f * dt);
            phase = Mathf.Repeat(phase + dt * Mathf.Lerp(walkFrequency, swimFrequency, swim), 2 * Mathf.PI);

            // Lean back as the camera looks down so the chest doesn't obscure the boots.
            float pitch = Mathf.DeltaAngle(0, view.localEulerAngles.x);
            float down = Mathf.InverseLerp(0, 81, pitch);
            float breath = Mathf.Sin(Time.time * 1.9f);
            float lift = Mathf.Lerp(Mathf.Abs(Mathf.Sin(phase)) * stride, breath, swim);
            body.localScale = Vector3.one * bodyScale;
            body.localPosition = new Vector3(0, lift * bodyBob, -.063f - .10f * down);
            // Pitch around the shoulders so the legs trail behind without moving the camera.
            float lean = swim * (ThirdPerson ? 68f : Mathf.Lerp(28f, swimLean, stride));
            body.localRotation = Quaternion.Euler(lean, 0, 0);
            if (!ThirdPerson)
            {
                Vector3 pivot = Vector3.up * (1.36f * bodyScale);
                body.localPosition += pivot - body.localRotation * pivot;
            }
            harness.localRotation = Quaternion.Euler(-13f * down + breath * .55f, 0, 0);

            Pose(left, -1, down, breath);
            Pose(right, 1, down, breath);
            if (!movement.Replica) ObserveAction(interaction.ActionSequence, interaction.LastMotion, interaction.Intake);
            UpdateRescueLine();
            const float duration = .68f;
            float t = Mathf.Clamp01((Time.time - actionStart) / duration);
            float reach = t < 1 ? Mathf.Sin(Mathf.PI * t) : 0;
            Vector3 eyeOffset = Vector3.zero;
            float sweep = 0;
            bool handsBusy = movement.Climbing || movement.DeckWork != 0;
            if (held && held.gameObject.activeSelf == handsBusy)
                held.gameObject.SetActive(!handsBusy);
            if (movement.Climbing)
            {
                float p = movement.ClimbPhase;
                float Ease(float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, p));
                float brace = Ease(.27f, .55f) * (1 - Ease(.7f, .97f));
                float knee = Ease(.42f, .72f) * (1 - Ease(.78f, 1));
                harness.Rotate(32 * brace, 0, 0);
                left.thigh.Rotate(-105 * knee, 0, 0);
                left.shin.Rotate(95 * knee, 0, 0);
                right.thigh.Rotate(-48 * brace, 0, 0);
                right.shin.Rotate(70 * brace, 0, 0);
                PlantHand(left, -1, Ease(.02f, .26f) * (1 - Ease(.52f, .73f)));
                PlantHand(right, 1, Ease(.08f, .3f) * (1 - Ease(.56f, .8f)));
                eyeOffset = Vector3.forward * (.13f * brace) - Vector3.up * (.24f * knee);
            }
            else if (reach > 0 && motion == DiveInteraction.Motion.Pearl)
            {
                // Reach with the free glove without dipping the swimming camera.
                var hand = (ThirdPerson ? NetworkVacuum : profile.VacuumInHand) ? right : left;
                hand.sleeve.localRotation = Quaternion.Slerp(hand.sleeve.localRotation,
                    Quaternion.Euler(pitch - lean - 78, 0, 0), reach);
                hand.forearm.localRotation = Quaternion.Slerp(hand.forearm.localRotation,
                    Quaternion.Euler(-18, 0, 0), reach);
            }
            else if (reach > 0 && motion == DiveInteraction.Motion.Grab)
            {
                eyeOffset = new Vector3(0, -.42f, .14f) * reach;
                body.localPosition += Vector3.down * (.28f * reach);
                harness.Rotate(48 * reach, 0, 0);
                left.thigh.Rotate(-46 * reach, 0, 0);
                right.thigh.Rotate(-46 * reach, 0, 0);
                left.shin.Rotate(70 * reach, 0, 0);
                right.shin.Rotate(70 * reach, 0, 0);
                right.forearm.localRotation = Quaternion.Slerp(right.forearm.localRotation, Quaternion.identity, reach);
            }
            else if (motion == DiveInteraction.Motion.Scoop)
            {
                sweep = Mathf.Sin(t * 2 * Mathf.PI) * reach;
                right.sleeve.Rotate(24 * sweep, -35 * reach, 0);
                right.forearm.Rotate(45 * reach, 0, 0);
            }
            if ((movement.DeckWork == 1 || movement.DeckWork == -1) && !movement.Climbing && profile.Boat)
            {
                // Follow the same stroke as the crank, including reverse rotation when reeling.
                float crankPhase = profile.Boat.AnchorDown * 8 * Mathf.PI;
                float stroke = Mathf.Sin(crankPhase);
                float extension = Mathf.Cos(crankPhase);
                bool payingOut = movement.DeckWork > 0;
                harness.Rotate(payingOut ? 9 : 17, 0, 0);
                left.sleeve.localRotation = Quaternion.Euler(-62, 12, -15);
                left.forearm.localRotation = Quaternion.Euler(-51, 0, 0);
                right.sleeve.localRotation = Quaternion.Euler(-76 + 23 * stroke, 0, 12 + 9 * extension);
                right.forearm.localRotation = Quaternion.Euler(-40 + 22 * extension, 0, 0);
            }
            else if (movement.DeckWork == 2 && !movement.Climbing)
            {
                float stroke = Mathf.Sin(Time.time * 6f * Mathf.Sign(movement.DeckWork));
                float liftAngle = movement.DeckWork == 2 ? 38 : 26;
                left.sleeve.localRotation = Quaternion.Euler(-75 + liftAngle * stroke, 0, -8);
                right.sleeve.localRotation = Quaternion.Euler(-75 - liftAngle * stroke, 0, 8);
                left.forearm.localRotation = Quaternion.Euler(-40 - stroke * 30, 0, 0);
                right.forearm.localRotation = Quaternion.Euler(-40 + stroke * 30, 0, 0);
            }
            body.position += RenderOffset;
            UpdateAttractor(movement.RemoteAvatar ? NetworkAttractor : profile.ActiveAttractor);
            UpdateSuit();
            UpdateOverlapFade();
            if (!ThirdPerson)
            {
                float amplitude = movement.SuitStress * profile.Catalog.vibrationMillimeters * .001f;
                Vector3 shake = new(Mathf.Sin(Time.time*43), Mathf.Sin(Time.time*57), 0);
                view.localPosition = cameraRest + eyeOffset + transform.InverseTransformVector(RenderOffset) + shake*amplitude;
            }
            UpdateHose(!handsBusy && (ThirdPerson ? NetworkVacuum : profile.VacuumInHand));
            if (held != null)
            {
                if (equipped.ItemId == "fishing_net")
                {
                    held.rotation = transform.rotation * Quaternion.Euler(pitch - 14 + 30 * sweep, -10 - 32 * reach, 0) * netAlignment;
                    return;
                }
                // Keep the label facing the diver while the palm carries the item.
                held.rotation = transform.rotation * Quaternion.Euler(down * 69f, 0, 2f * breath)
                    * equipped.GripRotation;
            }
        }

        // Solve shoulder and elbow against a grip that moves with the hull.
        private void PlantHand(Side arm, int side, float weight)
        {
            Vector3 shoulder = arm.sleeve.position;
            Vector3 target = movement.Grip + transform.right * (.24f * side) + Vector3.up * .035f;
            target = Vector3.Lerp(arm.glove.position, target, weight);
            Vector3 upper = arm.forearm.position - shoulder;
            float a = upper.magnitude;
            float b = Vector3.Distance(arm.forearm.position, arm.glove.position);
            Vector3 axis = (target - shoulder).normalized;
            float d = Mathf.Clamp(Vector3.Distance(target, shoulder), Mathf.Abs(a - b) + .001f, a + b);
            float along = (a * a - b * b + d * d) / (2 * d);
            Vector3 pole = Vector3.ProjectOnPlane(transform.right * side - transform.up, axis).normalized;
            Vector3 elbow = axis * along + pole * Mathf.Sqrt(Mathf.Max(0, a * a - along * along));
            arm.sleeve.rotation = Quaternion.FromToRotation(upper, elbow) * arm.sleeve.rotation;
            arm.forearm.rotation = Quaternion.FromToRotation(arm.glove.position - arm.forearm.position,
                target - arm.forearm.position) * arm.forearm.rotation;
        }

        private void UpdateAttractor(int level)
        {
            if (level <= 0)
            {
                if (ripple && ripple.gameObject.activeSelf) ripple.gameObject.SetActive(false);
                return;
            }
            if (!ripple)
            {
                var emitter = new GameObject("Attractor pulse");
                emitter.transform.SetParent(body, false);
                ripple = emitter.AddComponent<LineRenderer>();
                ripple.sharedMaterial = hoseMaterial;
                ripple.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ripple.useWorldSpace = false;
                ripple.loop = true;
                ripple.positionCount = 32;
                for (int i = 0; i < ripple.positionCount; i++)
                {
                    float angle = i * 2 * Mathf.PI / ripple.positionCount;
                    ripple.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0));
                }
                buzz = emitter.AddComponent<AudioSource>();
                buzz.clip = Resources.Load<AudioClip>("DiveSounds/AttractorBuzz");
                buzz.loop = true;
                buzz.playOnAwake = false;
                buzz.spatialBlend = ThirdPerson ? 1 : 0;
                buzz.dopplerLevel = 0;
                buzz.minDistance = 1;
                buzz.maxDistance = 8;
                buzz.rolloffMode = AudioRolloffMode.Linear;
            }
            if (!ripple.gameObject.activeSelf) ripple.gameObject.SetActive(true);
            float pulse = Mathf.Repeat(Time.time * (.8f + level * .1f), 1f);
            ripple.transform.SetPositionAndRotation(view.position - transform.forward * (.45f + pulse * .55f)
                - Vector3.up * .24f + RenderOffset, transform.rotation);
            ripple.transform.localScale = Vector3.one * (.09f + .52f * pulse);
            ripple.widthMultiplier = .014f * (1 - pulse);
            ripple.startColor = ripple.endColor = new Color(.5f, .95f, 1, 1 - pulse);
            buzz.volume = DiveAudio.Effects * (.055f + level * .035f);
            if (!buzz.isPlaying && buzz.clip) buzz.Play();
        }

        private LineRenderer rescueLine;
        private Material ropeFinish;
        private void UpdateRescueLine()
        {
            if (!movement.Hooked || !movement.IsSwimming)
            {
                if (rescueLine) rescueLine.enabled = false;
                return;
            }
            if (!rescueLine)
            {
                rescueLine = new GameObject("Rescue line").AddComponent<LineRenderer>();
                rescueLine.transform.SetParent(body, false);
                ropeFinish = new Material(nozzleMaterial) { color = new Color(1f, .47f, .05f) };
                rescueLine.sharedMaterial = ropeFinish;
                rescueLine.generateLightingData = true;
                rescueLine.shadowCastingMode = ShadowCastingMode.Off;
                rescueLine.widthMultiplier = .035f;
                rescueLine.positionCount = 3;
            }
            rescueLine.enabled = true;
            Vector3 anchor = profile.Boat.Bow(true);
            Vector3 chest = transform.position + Vector3.up * 1.1f + transform.right * .22f;
            rescueLine.SetPosition(0, anchor);
            rescueLine.SetPosition(1, (anchor + chest) * .5f + Vector3.down * (movement.Helpers > 0 ? .04f : .5f));
            rescueLine.SetPosition(2, chest);
        }

        // Only the catch event is networked. Follow the moving hose locally.
        private readonly System.Collections.Generic.List<(Transform model, float start, float duration)> transit = new();
        private void SendFish(ItemDefinition fish)
        {
            if (!body || !profile || !profile.Boat) return;
            var model = Instantiate(fish.HeldModel, body, false).transform;
            var parts = model.GetComponentsInChildren<Renderer>();
            if (parts.Length == 0) { Destroy(model.gameObject); return; }
            var bounds = parts[0].bounds;
            foreach (var part in parts) bounds.Encapsulate(part.bounds);
            model.localScale *= .2f / Mathf.Max(.001f, bounds.size.magnitude);
            float distance = Vector3.Distance(transform.position, profile.Outlet);
            transit.Add((model, Time.time, Mathf.Clamp(distance / 22f, .85f, 5) / Mathf.Max(1, movement.RemoteAvatar ? NetworkVacuumSpeed : profile.VacuumSpeed)));
        }

        private void UpdateHose(bool active)
        {
            if ((!active && transit.Count == 0) || !profile.HoseAnchor)
            {
                if (nozzle && nozzle.gameObject.activeSelf) nozzle.gameObject.SetActive(false);
                return;
            }
            if (!nozzle)
            {
                var tool = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                tool.name = "Vacuum intake";
                var collider = tool.GetComponent<Collider>();
                collider.enabled = false;
                Destroy(collider);
                nozzle = tool.transform;
                nozzle.SetParent(left.glove, false);
                nozzle.localPosition = offhandGrip;
                nozzle.localRotation = Quaternion.Euler(intakeAngles);
                nozzle.localScale = new Vector3(.115f, .16f, .115f);
                tool.GetComponent<Renderer>().sharedMaterial = nozzleMaterial;
                var tube = new GameObject("Supply hose");
                tube.transform.SetParent(nozzle, false);
                hose = tube.AddComponent<LineRenderer>();
                hose.generateLightingData = true;
                hose.sharedMaterial = hoseMaterial;
                hose.widthMultiplier = .12f;
                hose.positionCount = 9;
                hose.shadowCastingMode = ShadowCastingMode.Off;
            }
            if (!nozzle.gameObject.activeSelf) nozzle.gameObject.SetActive(true);
            Vector3 end = nozzle.position - nozzle.up * .15f;
            Vector3 start = profile.Outlet;
            float sag = Mathf.Min(2f, Vector3.Distance(start, end) * .09f);
            for (int i = 0; i < hose.positionCount; i++)
            {
                float t = i / (float)(hose.positionCount - 1);
                hose.SetPosition(i, Vector3.Lerp(start, end, t) + Vector3.down * (4 * t * (1 - t) * sag));
            }
            for (int i = transit.Count - 1; i >= 0; i--)
            {
                var flight = transit[i];
                float remaining = 1 - (Time.time - flight.start) / flight.duration;
                if (remaining <= 0)
                {
                    Destroy(flight.model.gameObject);
                    transit.RemoveAt(i);
                    continue;
                }
                float segment = remaining * (hose.positionCount - 1);
                int n = Mathf.Min((int)segment, hose.positionCount - 2);
                Vector3 a = hose.GetPosition(n), b = hose.GetPosition(n + 1);
                flight.model.position = Vector3.Lerp(a, b, segment - n);
                if ((a - b).sqrMagnitude > .0001f) flight.model.forward = a - b;
            }
        }

        private void Pose(Side limb, float side, float down, float breath)
        {
            float beat = side * Mathf.Sin(phase);
            float recovery = side * Mathf.Cos(phase);
            float walk = walkSwing * stride * (1f - swim);
            float stroke = swimSwing * swim * (.16f + .84f * stride);

            // Raise the forearm independently of the shoulder, then sweep out on the return stroke.
            float shoulder = -59f + 44f * down - handHeight - 9f * swim + breath * 1.25f;
            shoulder += side * 3.2f * (1f - swim);
            shoulder += beat * (walk * .45f + stroke * .46f);
            float elbow = -58f + 14f * down + 17f * swim + recovery * stroke * .44f;
            float sweep = 8f - 4f * down + (1f + recovery) * stroke * .30f;
            bool carrying = side > 0 && held != null;
            if (carrying)
            {
                shoulder = -56f + down * 39f + breath + beat * stride * 2f - handHeight;
                elbow = -58f + down * 12f;
                sweep = 11f;
            }
            if (carrying && equipped.ItemId == "fishing_net")
            {
                shoulder = -52 + Mathf.DeltaAngle(0, view.localEulerAngles.x) * .75f;
                elbow = -52;
                sweep = 6;
            }
            else if (!ThirdPerson)
            {
                float idle = (1f - swim) * (1f - stride);
                shoulder += idle * (carrying ? 12f : 28f);
                elbow += idle * 14f;
            }
            if (!ThirdPerson && swim > 0)
            {
                // Alternate a forward reach with a wide pull and a bent elbow recovery.
                float power = Mathf.Lerp(.25f, 1f, stride);
                if (!carrying)
                {
                    shoulder = Mathf.Lerp(shoulder, -64 + Mathf.DeltaAngle(0, view.localEulerAngles.x) * .72f + beat * swimSwing * power * .63f, swim);
                    elbow = Mathf.Lerp(elbow, -31 - 23 * recovery * power, swim);
                    sweep = Mathf.Lerp(sweep, 18 + 16 * recovery * power, swim);
                }
                shoulder -= swim * Mathf.Lerp(28f, swimLean, stride);
            }
            limb.sleeve.localRotation = Quaternion.Inverse(harness.localRotation) *
                Quaternion.Euler(shoulder, side * sweep, side * 3f);
            limb.forearm.localRotation = Quaternion.Euler(elbow, -side * (16f + 5f * down), 0);
            limb.glove.localRotation = carrying ? Quaternion.Euler(19f, 8f, -10f) * Quaternion.Euler(0, 163f, 0)
                : Quaternion.Euler(8f + 5f * beat * stride, -side * 5f, -side * 14f);

            float kick = beat * (walk + stroke * .48f);
            float bend = Mathf.Max(0, -recovery) * (walk * 1.35f + stroke * .6f);
            limb.thigh.localRotation = Quaternion.Euler(-kick - .45f * bend - 4f * down + 16f * swim, 0, 0);
            limb.shin.localRotation = Quaternion.Euler(bend + 14f * swim, 0, 0);
            limb.boot.localRotation = Quaternion.Euler(kick - .55f * bend + 4f * down + 22f * swim, side * 6f, 0);
        }

        private void OnDestroy()
        {
            if (overlapFinish) Destroy(overlapFinish);
            if (body != null) Destroy(body.gameObject);
            if (ropeFinish) Destroy(ropeFinish);
            if (finish != null) Destroy(finish);
            if (palette != null) Destroy(palette);
        }
    }
}

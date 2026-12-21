using BelowTheSurface.Inventory;
using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Player
{
    /// <summary>Poses the joint-centred suit meshes. The motor still owns all collision and input.</summary>
    [DefaultExecutionOrder(80)] // Pose after the boat updates its windlass and replicas.
    [DisallowMultipleComponent]
    public sealed partial class FirstPersonBodyVisuals : MonoBehaviour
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
        private Mesh[] originalMeshes;
        private Material bodyFinish;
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
        private float draw;
        public void SetInitialAction(int sequence) => actionSequence = sequence;

        internal Material DeckMaterial => nozzleMaterial;
        public bool NetworkVacuum { get; set; }
        internal float NetworkVacuumSpeed { get; set; } = 1;
        internal int NetworkAttractor { get; set; }
        private LineRenderer ripple;
        private AudioSource buzz;

        public void ObserveAction(int sequence, DiveInteraction.Motion next, ItemDefinition item = null, Vector3 grip = default)
        {
            if (sequence == actionSequence) return;
            actionSequence = sequence;
            motion = next;
            if (next == DiveInteraction.Motion.Vacuum && item && item.HasModel) SendFish(item);
            if (next == DiveInteraction.Motion.Treat) BeginTreatment(item);
            if (next == DiveInteraction.Motion.Grab) BeginLift(item, grip);
            actionStart = Time.time;
            if (next == DiveInteraction.Motion.Treat) return;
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
            public readonly FingerCurl fingers = new();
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
            lensCenter = harness.Find("Hood").InverseTransformPoint(body.TransformPoint(new Vector3(0,1.609f,0)));
            chestCenter = harness.InverseTransformPoint(body.TransformPoint(new Vector3(0,1.33f,0)));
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
            originalMeshes = System.Array.ConvertAll(suitRenderers, r => r.GetComponent<MeshFilter>().sharedMesh);
            bodyFinish = finish;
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
            if (profile) profile.NetChanged += Equip;
            Equip();
        }

        private void OnDisable()
        {
            if (mainBeam) mainBeam.gameObject.SetActive(false);
            if (fillBeam) fillBeam.gameObject.SetActive(false);
            if (ripple) ripple.gameObject.SetActive(false);
            if (rescueLine) rescueLine.enabled = false;
            if (body && !ThirdPerson && view) view.localPosition = cameraRest;
            if (inventory != null) inventory.Changed -= Equip;
            if (profile) profile.NetChanged -= Equip;
        }

        private void Equip()
        {
            InventorySlot slot = inventory.SelectedSlot;
            if (!ThirdPerson) DisplayHeld(slot == null || slot.IsEmpty ? null : slot.Item, profile ? profile.NetLevel : 0);
        }

        private int heldNetLevel;

        public void DisplayHeld(ItemDefinition next, int netLevel = 0)
        {
            int level = next && next.IsNet ? netLevel : 0;
            if (equipped == next && heldNetLevel == level) return;
            heldNetLevel = level;
            if (held != null)
            {
                held.gameObject.SetActive(false);
                Destroy(held.gameObject);
                held = null;
            }
            equipped = next;
            draw = 0;
            if (equipped == null || !equipped.HasModel) return;
            held = equipped.SpawnModel(right.glove, heldNetLevel).transform;
            held.localScale = Vector3.one * equipped.HeldScale;
            held.localPosition = equipped.GripOffset;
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
            foreach (var plate in plates)
            {
                plate.enabled = false;
                Destroy(plate.gameObject);
            }
            worn = profile.Suit;
            // Keep the animated transforms, grip points and local helmet shadow rules.
            // Changing back to an overlay restores the original body under its plates.
            bool replace = worn.replacesBody && worn.model && worn.finish;
            var pieces = replace ? worn.model.GetComponentsInChildren<MeshFilter>(true) : null;
            bodyFinish = replace ? worn.finish : finish;
            if (overlapFinish) Destroy(overlapFinish);
            overlapFinish = null;
            fading = false;
            for (int i = 0; i < suitRenderers.Length; i++)
            {
                var joint = suitRenderers[i];
                string suffix = "-" + joint.name;
                var piece = replace ? System.Array.Find(pieces, p => p.name.EndsWith(suffix, System.StringComparison.Ordinal)) : null;
                joint.GetComponent<MeshFilter>().sharedMesh = piece ? piece.sharedMesh : originalMeshes[i];
                joint.sharedMaterial = piece ? bodyFinish : finish;
                if (ThirdPerson) joint.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            plates = replace ? System.Array.Empty<Renderer>() : AttachSuit(body, worn, !ThirdPerson);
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
                    overlapFinish = new Material(bodyFinish) { renderQueue = 3000 };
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
                    renderer.sharedMaterial = fade ? overlapFinish : bodyFinish;
                    renderer.shadowCastingMode = !fade && castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                }
            }
            if (fade) overlapFinish.SetColor("_BaseColor", new Color(1, 1, 1, opacity));
            occluded = opacity <= .12f;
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
            if (!movement.Replica && interaction)
                ObserveAction(interaction.ActionSequence, interaction.LastMotion, interaction.Intake, interaction.PickUpLocal);
            UpdateSuit();
            UpdateOverlapFade();
            AnimateDiver(dt);
            UpdateOptic();
            UpdateRescueLine();
            UpdateAttractor(movement.RemoteAvatar ? NetworkAttractor : profile.ActiveAttractor);
            UpdateHose(!HandsBusy && (ThirdPerson ? NetworkVacuum : profile.VacuumInHand));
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
            // A helper and the swimmer each render their own section up to the same fairlead.
            if (pullingLine) return;
            if (!movement.Hooked || !movement.IsSwimming)
            {
                if (rescueLine) rescueLine.enabled = false;
                return;
            }
            PrepareRescueLine(3);
            Vector3 anchor = profile.Boat.Bow(true);
            Vector3 attachment = transform.position + Vector3.up * 1.1f + transform.right * .22f;
            rescueLine.SetPosition(0, anchor);
            rescueLine.SetPosition(1, (anchor + attachment) * .5f + Vector3.down * (movement.Pulling ? .04f : .5f));
            rescueLine.SetPosition(2, attachment);
        }

        private void PrepareRescueLine(int points)
        {
            if (!rescueLine)
            {
                rescueLine = new GameObject("Rescue line").AddComponent<LineRenderer>();
                rescueLine.transform.SetParent(body, false);
                ropeFinish = new Material(nozzleMaterial) { color = new Color(1f, .47f, .05f) };
                rescueLine.sharedMaterial = ropeFinish;
                rescueLine.generateLightingData = true;
                rescueLine.shadowCastingMode = ShadowCastingMode.Off;
                rescueLine.widthMultiplier = .035f;
                rescueLine.numCornerVertices = 3;
            }
            rescueLine.positionCount = points;
            rescueLine.enabled = true;
        }

        // Only the catch event is networked. Follow the moving hose locally.
        private readonly System.Collections.Generic.List<(Transform model, float start, float duration)> transit = new();
        private void SendFish(ItemDefinition fish)
        {
            if (!body || !profile || !profile.Boat) return;
            var model = fish.SpawnModel(body).transform;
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

        private void OnDestroy()
        {
            if (overlapFinish) Destroy(overlapFinish);
            left?.fingers.Dispose();
            right?.fingers.Dispose();
            if (dressings) Destroy(dressings);
            if (rollMesh) Destroy(rollMesh);
            if (wrapMesh) Destroy(wrapMesh);
            if (weave) Destroy(weave);
            if (body != null) Destroy(body.gameObject);
            if (ropeFinish) Destroy(ropeFinish);
            if (finish != null) Destroy(finish);
            if (palette != null) Destroy(palette);
        }
    }
}

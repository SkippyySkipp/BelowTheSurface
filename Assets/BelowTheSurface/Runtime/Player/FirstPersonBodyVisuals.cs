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

        public void ObserveAction(int sequence, DiveInteraction.Motion next, ItemDefinition item = null,
            Vector3 grip = default, float length = 0, ushort appearance = 0)
        {
            if (sequence == actionSequence) return;
            actionSequence = sequence;
            motion = next;
            if (next == DiveInteraction.Motion.Vacuum && item && item.HasModel) SendFish(item, grip, length, appearance);
            if (next == DiveInteraction.Motion.Cast && item && item.IsFood)
                StartCoroutine(ScatterBait(item, transform.TransformPoint(grip)));
            if (next == DiveInteraction.Motion.Treat) BeginTreatment(item);
            if (next is DiveInteraction.Motion.Grab or DiveInteraction.Motion.Scoop) BeginLift(item, grip, length, appearance);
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
        internal Transform PreviewRig(Transform parent,SuitCatalog.Suit suit)
        {
            var rig=Instantiate(diverModel,parent,false).transform;
            bool replace=suit.replacesBody && suit.model && suit.finish;
            var parts=replace?suit.model.GetComponentsInChildren<MeshFilter>(true):null;
            foreach(var joint in rig.GetComponentsInChildren<MeshFilter>())
            {
                var part=replace?System.Array.Find(parts,m=>m.name.EndsWith("-"+joint.name,System.StringComparison.Ordinal)):null;
                if(part) joint.sharedMesh=part.sharedMesh;
                joint.GetComponent<Renderer>().sharedMaterial=part?suit.finish:finish;
            }
            if(!replace) AttachSuit(rig,suit,false);
            PressureTrim.Bottles(rig.Find("Harness"),chestCenter,suit);
            return rig;
        }
        internal Renderer[] SilhouetteParts => suitRenderers;
        public bool ThirdPerson { get; set; }
        public bool SuppressBody { get; set; }

        private sealed class Side : SuitSide
        {
            public readonly FingerCurl fingers = new();
            public Side(Transform root, string side) : base(root, side) { }
        }

        // The same joint hierarchy drives the equipped suit and the story actor.
        internal class SuitSide
        {
            public readonly Transform sleeve, forearm, glove, thigh, shin, boot;

            public SuitSide(Transform root, string side)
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
            playerLens=null;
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
                if (!ThirdPerson) part.renderingLayerMask = InstrumentLayer;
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
            ClearHose();
            SetInstrumentLight(false);
            if (mainBeam) mainBeam.gameObject.SetActive(false);
            if (fillBeam) fillBeam.gameObject.SetActive(false);
            if (ripple) ripple.gameObject.SetActive(false);
            rescueLine?.Hide();
            if (body && !ThirdPerson && view)
            {
                view.localPosition = cameraRest;
                if (rideYaw!=0 && movement) view.localRotation=Quaternion.Euler(movement.Pitch,0,0);
                rideYaw=0;
            }
            if (inventory != null) inventory.Changed -= Equip;
            if (profile) profile.NetChanged -= Equip;
        }

        private void Equip()
        {
            if (!ThirdPerson) DisplaySlot(inventory.SelectedSlot, profile ? profile.NetLevel : 0);
        }

        internal void DisplaySlot(InventorySlot slot, int netLevel) =>
            DisplayHeld(slot is { IsEmpty: false } ? slot.Item : null, netLevel,
                slot?.HeldLength ?? 0, slot?.HeldCatch.Appearance ?? 0);

        private int heldNetLevel,netSleeve;
        private GameObject heldIce;
        private ushort heldAppearance;

        public void DisplayHeld(ItemDefinition next, int netLevel = 0, float length = 0, ushort appearance = 0)
        {
            int level = next && next.IsNet ? netLevel : 0;
            int sleeve=next && next.IsNet && profile && profile.Study.uses>0 ? (profile.Study.uses<=2?2:1) : 0;
            if (equipped == next && heldNetLevel == level && netSleeve==sleeve)
            {
                // Switching between two fish of the same species reuses the mesh.
                if (held && next.IsFish)
                {
                    if (heldFish.length != length) heldFish = FitFish(held, next, length);
                    if (heldAppearance != appearance)
                    {
                        heldAppearance = appearance;
                        Ocean.CatchAppearance.Apply(held, appearance, !ThirdPerson, ref heldIce);
                    }
                }
                return;
            }
            heldNetLevel = level;
            netSleeve=sleeve;
            if (held != null)
            {
                held.gameObject.SetActive(false);
                Destroy(held.gameObject);
                held = null;
            }
            equipped = next;
            heldFish = default;
            heldIce = null;
            heldAppearance = appearance;
            draw = 0;
            if (equipped == null || !equipped.HasModel) return;
            held = equipped.SpawnModel(right.glove, heldNetLevel).transform;
            if(sleeve!=0)
            {
                var braid=Resources.Load<GameObject>("Haven/MarineBraid"+Mathf.Clamp(level,0,3));
                var mesh=held.GetComponentInChildren<MeshRenderer>();
                if(braid && mesh)
                {
                    var trim=Instantiate(braid,held,false);
                    foreach(var part in trim.GetComponentsInChildren<MeshRenderer>())
                    {
                        part.sharedMaterial=mesh.sharedMaterial;
                        if(sleeve==2)
                        {
                            var fade=new MaterialPropertyBlock();
                            fade.SetColor("_BaseColor",new Color(.55f,.43f,.27f));
                            part.SetPropertyBlock(fade);
                        }
                    }
                }
            }
            if (!ThirdPerson) ShadeGear(held);
            if (equipped.IsFish)
            {
                heldFish = FitFish(held, equipped, length);
                Ocean.CatchAppearance.Apply(held, appearance, !ThirdPerson, ref heldIce);
            }
            else held.localScale = Vector3.one * equipped.HeldScale;
            held.localPosition = equipped.GripOffset;
        }

        private void Tint(int index, Color color)
        {
            color.a = palette.GetPixel(index, 0).a;
            palette.SetPixel(index, 0, color);
        }

        internal Vector3 PredictionOffset;
        private Vector3 RenderOffset;
        private Vector3 renderedPosition;
        private Transform smoothingDeck;
        private bool smoothingGuest;

        private SuitCatalog.Suit worn;
        private GameObject manifold;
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
                if (firstPerson) renderer.renderingLayerMask = InstrumentLayer;
                renderer.sharedMaterial = suit.finish;
                result.Add(renderer);
            }
            return result.ToArray();
        }

        private void UpdateSuit()
        {
            if (!profile || profile.Appearance == worn) return;
            foreach (var plate in plates)
            {
                plate.enabled = false;
                Destroy(plate.gameObject);
            }
            worn = profile.Appearance;
            if(manifold) Destroy(manifold);
            if(ThirdPerson) manifold=PressureTrim.Bottles(harness,chestCenter,worn);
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

        Camera playerLens;
        int appliedFov;
        float handFraming=1;
        float rideYaw;

        private void UpdateRide(float dt)
        {
            var deck = movement.DeckFrame;
            Vector3 point = movement.RiderPoint;
            // Host-side guests move on receipt of input. Filter their walking in deck
            // metres, never the motion of the boat or a transition between platforms.
            if (ThirdPerson && movement.ServerControlled)
            {
                if (!smoothingGuest || smoothingDeck != deck || movement.Climbing ||
                    (renderedPosition - point).sqrMagnitude > 1)
                    renderedPosition = point;
                smoothingGuest = true;
                smoothingDeck = deck;
                point = renderedPosition = Vector3.Lerp(renderedPosition,point,1 - Mathf.Exp(-26 * dt));
            }
            else smoothingGuest = false;
            if (deck) point = deck.position + deck.rotation * point;
            RenderOffset = point - transform.position + PredictionOffset;
            if (!ThirdPerson)
            {
                float yaw=deck && !movement.InGuardianAttack ? movement.DeckViewYaw : 0;
                if (yaw!=0 || rideYaw!=0) view.localRotation=Quaternion.Euler(movement.Pitch,yaw,0);
                rideYaw=yaw;
            }
        }

        private void LateUpdate()
        {
            if(DiveDisplay.BeforeReveal(2))return;
            if(!ThirdPerson && !movement.RemoteAvatar && !movement.ServerControlled && view &&
               (appliedFov!=LanternWatchMenu.FieldOfView || !playerLens))
            {
                if (view.TryGetComponent(out playerLens))
                {
                    appliedFov=LanternWatchMenu.FieldOfView;
                    playerLens.fieldOfView=appliedFov;
                    handFraming=Mathf.Clamp(Mathf.Tan(appliedFov*Mathf.Deg2Rad*.5f) /
                        Mathf.Tan(LanternWatchMenu.DefaultFov*Mathf.Deg2Rad*.5f),.66f,1.18f);
                }
            }
            float dt = Time.deltaTime;
            UpdateRide(dt);
            // Network actions arrive with the shared action sequence even when
            // travel is simulated locally. Never alternate the two counters.
            if (interaction && !movement.RemoteAvatar && (movement.ServerControlled || interaction.OnlineAction == null))
                ObserveAction(interaction.ActionSequence, interaction.LastMotion, interaction.Intake, interaction.PickUpLocal,
                    interaction.IntakeLength, interaction.IntakeAppearance);
            UpdateSuit();
            UpdateOverlapFade();
            AnimateDiver(dt);
            UpdateEquipment();
            UpdateOptic();
            UpdateRescueLine();
            if (movement.HasPanel && profile.Boat)
            {
                if (!replacement)
                {
                    replacement=profile.Boat.Bell.PanelGlass(body);
                    if (replacement && !ThirdPerson) ShadeGear(replacement);
                }
                if (replacement)
                {
                    replacement.localScale=Vector3.one*.36f;
                    var rotation = transform.rotation*Quaternion.Euler(0,-67.5f,0);
                    var at = (left.glove.position+right.glove.position)*.5f+Vector3.down*.19f;
                    replacement.SetPositionAndRotation(at-rotation*Vector3.Scale(replacement.lossyScale,new Vector3(3.98f,0,1.66f)),rotation);
                }
            }
            else if (replacement) Destroy(replacement.gameObject);
            UpdateAttractor(movement.RemoteAvatar ? NetworkAttractor : profile.ActiveAttractor);
            UpdateHose(ShowVacuum);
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

        private Transform replacement;
        private Boats.RescueLine rescueLine;
        private Boats.RescueLine RescueRig => rescueLine ??= new Boats.RescueLine(body);

        private void UpdateRescueLine()
        {
            // The helper and swimmer share a fairlead, but pose their sections independently.
            if (pullingLine) return;
            if (!movement.Hooked && profile.Boat && !occluded)
            {
                rescueLine?.Retract();
                return;
            }
            if (movement.Climbing || occluded || !profile.Boat)
            {
                rescueLine?.Hide();
                return;
            }
            Vector3 belt = harness.TransformPoint(chestCenter + new Vector3(.157f,-.276f,-.134f));
            RescueRig.Tether(profile.Boat, belt, harness.rotation, movement.IsSwimming, movement.Pulling, movement.ChamberLine && (!movement.EmergencyPull || movement.ChamberEmergency));
        }

        private void OnDestroy()
        {
            if(hydroplane)Destroy(hydroplane.gameObject);
            if(wakeMaterial)Destroy(wakeMaterial);
            if (overlapFinish) Destroy(overlapFinish);
            if (hoseMesh) Destroy(hoseMesh);
            if(arcs) Destroy(arcs.GetComponent<ParticleSystemRenderer>().sharedMaterial);
            if(steel!=null) foreach(var m in steel) { Destroy(m.mainTexture); Destroy(m); }
            if(blade) Destroy(blade);
            if(harpoon) Destroy(harpoon);
            if(thornBlade) Destroy(thornBlade);
            if(leafHarpoon) Destroy(leafHarpoon);
            if(thornWrap) Destroy(thornWrap);
            if(leafWrap) Destroy(leafWrap);
            if (sleeve) Destroy(sleeve);
            left?.fingers.Dispose();
            right?.fingers.Dispose();
            if (dressings) Destroy(dressings);
            if (wrapMesh) Destroy(wrapMesh);
            if (weave) Destroy(weave);
            if (body != null) Destroy(body.gameObject);
            rescueLine?.Dispose();
            if (finish != null) Destroy(finish);
            if (palette != null) Destroy(palette);
        }
    }
}

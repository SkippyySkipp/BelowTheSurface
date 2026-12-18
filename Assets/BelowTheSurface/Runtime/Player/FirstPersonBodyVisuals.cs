using BelowTheSurface.Inventory;
using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Player
{
    /// <summary>Poses the joint-centred Pelagic meshes. The motor still owns all collision and input.</summary>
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
        [SerializeField, Min(0f)] private float bodyBob = .018f;

        private Transform body, harness;
        private Side left, right;
        private float phase, stride, swim;
        private Texture2D palette;
        private Material finish;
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
        private bool climbing;
        public bool NetworkVacuum { get; set; }

        public void ObserveAction(int sequence, bool climb)
        {
            if (sequence == actionSequence) return;
            actionSequence = sequence;
            climbing = climb;
            actionStart = Time.time;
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
                Debug.LogError("Assign the Pelagic model, player motor and player camera.", this);
                enabled = false;
                return;
            }

            foreach (var arms in GetComponentsInChildren<SwimAnimationController>(true))
                if (arms.transform != transform) arms.gameObject.SetActive(false);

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
            foreach (var part in body.GetComponentsInChildren<Renderer>(true))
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
        }

        private void Tint(int index, Color color)
        {
            color.a = palette.GetPixel(index, 0).a;
            palette.SetPixel(index, 0, color);
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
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
            body.localRotation = ThirdPerson ? Quaternion.Euler(68f * swim, 0, 0) : Quaternion.identity;
            harness.localRotation = Quaternion.Euler(-13f * down + breath * .55f, 0, 0);

            Pose(left, -1, down, breath);
            Pose(right, 1, down, breath);
            if (!movement.Replica) ObserveAction(interaction.ActionSequence, interaction.LastActionClimb);
            float progress = Mathf.Clamp01((Time.time - actionStart) / (climbing ? .85f : .4f));
            if (progress < 1)
            {
                float reach = Mathf.Sin(Mathf.PI * progress);
                right.sleeve.Rotate(-55f * reach, 0, 0);
                right.forearm.Rotate(36f * reach, 0, 0);
                if (climbing)
                {
                    left.sleeve.Rotate(-68f * Mathf.Sin(Mathf.PI * progress * progress), 0, 0);
                    left.thigh.Rotate(-32f * reach, 0, 0);
                    body.localPosition += Vector3.down * (.38f * (1 - progress));
                }
            }
            UpdateHose(ThirdPerson ? NetworkVacuum : profile.UsingVacuum);
            if (held != null)
            {
                // Keep the label facing the diver while the palm carries the item.
                held.rotation = transform.rotation * Quaternion.Euler(down * 69f, 0, 2f * breath)
                    * equipped.GripRotation;
            }
        }

        private void UpdateHose(bool active)
        {
            if (!active || !profile.HoseAnchor)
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
                nozzle.SetParent(right.glove, false);
                nozzle.localScale = new Vector3(.115f, .16f, .115f);
                tool.GetComponent<Renderer>().sharedMaterial = nozzleMaterial;
                var tube = new GameObject("Supply hose");
                tube.transform.SetParent(nozzle, false);
                hose = tube.AddComponent<LineRenderer>();
                hose.generateLightingData = true;
                hose.sharedMaterial = hoseMaterial;
                hose.widthMultiplier = .043f;
                hose.positionCount = 9;
                hose.shadowCastingMode = ShadowCastingMode.Off;
            }
            if (!nozzle.gameObject.activeSelf) nozzle.gameObject.SetActive(true);
            nozzle.up = ThirdPerson ? transform.forward : view.forward;
            Vector3 end = nozzle.position - nozzle.up * .15f;
            Vector3 start = profile.HoseAnchor.position;
            float sag = Mathf.Min(2f, Vector3.Distance(start, end) * .09f);
            for (int i = 0; i < hose.positionCount; i++)
            {
                float t = i / (float)(hose.positionCount - 1);
                hose.SetPosition(i, Vector3.Lerp(start, end, t) + Vector3.down * (4 * t * (1 - t) * sag));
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
            if (!ThirdPerson)
            {
                float idle = (1f - swim) * (1f - stride);
                shoulder += idle * (carrying ? 12f : 28f);
                elbow += idle * 14f;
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
            if (body != null) Destroy(body.gameObject);
            if (finish != null) Destroy(finish);
            if (palette != null) Destroy(palette);
        }
    }
}

using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Player
{
    /// <summary>
    /// Builds a lightweight stylized first-person body and animates it from the existing player motor.
    /// Replace this component with a rigged character later without changing movement code.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FirstPersonBodyVisuals : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private BoatTestPlayer movement;
        [SerializeField] private Transform view;

        [Header("Appearance")]
        [SerializeField] private Color suitColor = new(0.035f, 0.16f, 0.22f);
        [SerializeField] private Color accentColor = new(0.96f, 0.31f, 0.08f);
        [SerializeField] private Color gloveColor = new(0.08f, 0.095f, 0.11f);
        [SerializeField] private Color bootColor = new(0.025f, 0.03f, 0.035f);
        [SerializeField, Range(0.75f, 1.25f)] private float bodyScale = 1f;
        [SerializeField] private bool showLegs = true;
        [SerializeField] private bool castShadows = true;

        [Header("Animation")]
        [SerializeField, Min(0f)] private float walkSwing = 16f;
        [SerializeField, Min(0f)] private float walkFrequency = 7f;
        [SerializeField, Min(0f)] private float swimSwing = 42f;
        [SerializeField, Min(0f)] private float swimFrequency = 4.4f;
        [SerializeField, Min(0f)] private float bodyBob = 0.018f;

        private Transform visualRoot;
        private Transform leftArm;
        private Transform rightArm;
        private Transform leftLeg;
        private Transform rightLeg;
        private Material suitMaterial;
        private Material accentMaterial;
        private Material gloveMaterial;
        private Material bootMaterial;

        public void Configure(BoatTestPlayer playerMovement, Transform cameraTransform)
        {
            movement = playerMovement;
            view = cameraTransform;
        }

        private void Awake()
        {
            if (movement == null)
                movement = GetComponent<BoatTestPlayer>();
            if (view == null && Camera.main != null)
                view = Camera.main.transform;

            // Replaces the original floating swim capsules with a complete body.
            foreach (SwimAnimationController oldArms in GetComponentsInChildren<SwimAnimationController>(true))
                oldArms.gameObject.SetActive(false);

            BuildBody();
        }

        private void BuildBody()
        {
            Transform existing = transform.Find("First Person Body");
            if (existing != null)
                Destroy(existing.gameObject);

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");
            suitMaterial = CreateMaterial(shader, "FP Suit", suitColor, 0.24f);
            accentMaterial = CreateMaterial(shader, "FP Suit Accent", accentColor, 0.3f);
            gloveMaterial = CreateMaterial(shader, "FP Gloves", gloveColor, 0.2f);
            bootMaterial = CreateMaterial(shader, "FP Boots", bootColor, 0.16f);

            visualRoot = new GameObject("First Person Body").transform;
            visualRoot.SetParent(transform, false);
            visualRoot.localScale = Vector3.one * bodyScale;

            // Torso and waist sit below the camera and become visible when looking down.
            MakePart("Torso", PrimitiveType.Capsule, visualRoot,
                new Vector3(0f, 1.12f, 0.02f), new Vector3(0.34f, 0.34f, 0.25f), Vector3.zero, suitMaterial);
            MakePart("Chest Accent", PrimitiveType.Cube, visualRoot,
                new Vector3(0f, 1.22f, 0.245f), new Vector3(0.42f, 0.24f, 0.035f), new Vector3(-5f, 0f, 0f), accentMaterial);
            MakePart("Utility Belt", PrimitiveType.Cube, visualRoot,
                new Vector3(0f, 0.78f, 0.015f), new Vector3(0.48f, 0.13f, 0.28f), Vector3.zero, gloveMaterial);
            MakePart("Belt Buckle", PrimitiveType.Cube, visualRoot,
                new Vector3(0f, 0.8f, 0.31f), new Vector3(0.14f, 0.1f, 0.035f), Vector3.zero, accentMaterial);

            leftArm = BuildArm("Left Arm", -1f);
            rightArm = BuildArm("Right Arm", 1f);

            if (showLegs)
            {
                leftLeg = BuildLeg("Left Leg", -1f);
                rightLeg = BuildLeg("Right Leg", 1f);
            }
        }

        private Transform BuildArm(string name, float side)
        {
            Transform pivot = new GameObject(name).transform;
            pivot.SetParent(visualRoot, false);
            pivot.localPosition = new Vector3(side * 0.36f, 1.46f, 0.04f);
            pivot.localRotation = Quaternion.Euler(-70f, 0f, side * -7f);

            MakePart("Upper Arm", PrimitiveType.Capsule, pivot,
                new Vector3(0f, -0.22f, 0f), new Vector3(0.11f, 0.24f, 0.11f), Vector3.zero, suitMaterial);
            MakePart("Forearm", PrimitiveType.Capsule, pivot,
                new Vector3(0f, -0.6f, 0.015f), new Vector3(0.095f, 0.22f, 0.095f), Vector3.zero, suitMaterial);
            MakePart("Glove Cuff", PrimitiveType.Cylinder, pivot,
                new Vector3(0f, -0.83f, 0.015f), new Vector3(0.12f, 0.065f, 0.12f), Vector3.zero, accentMaterial);
            MakePart("Hand", PrimitiveType.Sphere, pivot,
                new Vector3(0f, -0.96f, 0.035f), new Vector3(0.13f, 0.18f, 0.11f), new Vector3(12f, 0f, 0f), gloveMaterial);
            return pivot;
        }

        private Transform BuildLeg(string name, float side)
        {
            Transform pivot = new GameObject(name).transform;
            pivot.SetParent(visualRoot, false);
            pivot.localPosition = new Vector3(side * 0.16f, 0.72f, 0f);

            MakePart("Upper Leg", PrimitiveType.Capsule, pivot,
                new Vector3(0f, -0.23f, 0f), new Vector3(0.14f, 0.25f, 0.14f), Vector3.zero, suitMaterial);
            MakePart("Lower Leg", PrimitiveType.Capsule, pivot,
                new Vector3(0f, -0.62f, 0.02f), new Vector3(0.12f, 0.23f, 0.12f), Vector3.zero, suitMaterial);
            MakePart("Boot", PrimitiveType.Cube, pivot,
                new Vector3(0f, -0.91f, 0.12f), new Vector3(0.24f, 0.18f, 0.4f), new Vector3(7f, 0f, 0f), bootMaterial);
            return pivot;
        }

        private GameObject MakePart(string name, PrimitiveType primitive, Transform parent,
            Vector3 localPosition, Vector3 localScale, Vector3 localEuler, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(primitive);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;
            part.transform.localEulerAngles = localEuler;

            Collider partCollider = part.GetComponent<Collider>();
            if (partCollider != null)
                Destroy(partCollider);
            Renderer partRenderer = part.GetComponent<Renderer>();
            partRenderer.sharedMaterial = material;
            partRenderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            partRenderer.receiveShadows = true;
            return part;
        }

        private static Material CreateMaterial(Shader shader, string materialName, Color color, float smoothness)
        {
            Material material = new(shader) { name = materialName };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            else material.color = color;
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            return material;
        }

        private void LateUpdate()
        {
            if (visualRoot == null || movement == null)
                return;

            float move = movement.MovementAmount;
            bool swimming = movement.IsSwimming;
            float frequency = swimming ? swimFrequency : walkFrequency;
            float phase = Time.time * frequency;
            float armAmount = swimming ? swimSwing : walkSwing;
            float armBase = swimming ? -62f : -70f;
            float swing = Mathf.Sin(phase) * armAmount * move;

            if (leftArm != null) leftArm.localRotation = Quaternion.Euler(armBase + swing, 0f, 7f);
            if (rightArm != null) rightArm.localRotation = Quaternion.Euler(armBase - swing, 0f, -7f);
            if (leftLeg != null) leftLeg.localRotation = Quaternion.Euler(-swing * 0.45f, 0f, 0f);
            if (rightLeg != null) rightLeg.localRotation = Quaternion.Euler(swing * 0.45f, 0f, 0f);

            float bob = swimming ? Mathf.Sin(phase * 0.55f) * bodyBob : Mathf.Abs(Mathf.Sin(phase)) * bodyBob * move;
            visualRoot.localPosition = new Vector3(0f, bob, 0f);
        }

        private void OnDestroy()
        {
            if (suitMaterial != null) Destroy(suitMaterial);
            if (accentMaterial != null) Destroy(accentMaterial);
            if (gloveMaterial != null) Destroy(gloveMaterial);
            if (bootMaterial != null) Destroy(bootMaterial);
        }
    }
}

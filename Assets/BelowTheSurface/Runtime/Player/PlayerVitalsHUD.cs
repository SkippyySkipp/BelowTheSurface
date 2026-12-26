using UnityEngine;
using UnityEngine.UI;

namespace BelowTheSurface.Player
{
    public sealed class PlayerVitalsHUD : MonoBehaviour
    {
        [SerializeField] private PlayerVitals vitals;
        [SerializeField] private PlayerHealth health;
        [SerializeField] private PlayerDeathController deathController;
        [SerializeField] private Image healthFill;
        [SerializeField] private Image oxygenFill;
        [SerializeField] private bool hideFullMeterValues;

        [Header("Damage vignette")]
        [SerializeField, Range(0f, 1f)] private float damageOpacity = .66f;
        [SerializeField, Range(.2f, 2f)] private float damageFadeSeconds = .95f;

        [Header("Depth")]
        [SerializeField] private GameObject depthBar;
        [SerializeField] private Image depthLeft;
        [SerializeField] private Image depthRight;
        [Tooltip("Depth that fills the gauge. The readout continues beyond this value.")]
        [SerializeField, Min(1f)] private float fullScaleDepthMeters = 100f;
        [Tooltip("Hide on land and on deck. Show while swimming, even at the surface.")]
        [UnityEngine.Serialization.FormerlySerializedAs("hideDepthAtSurface")]
        [SerializeField] private bool hideDepthOutsideWater;
        [SerializeField] private BoatTestPlayer movement;
        [Header("Labels")]
        [SerializeField] private Text healthText;
        [SerializeField] private Text oxygenText;
        [SerializeField] private Text depthText;
        [SerializeField] private Text deathText;
        [SerializeField] private Color normalColor = Color.white;
        [SerializeField] private Color warningColor = new Color(1f, 0.32f, 0.18f);
        [SerializeField, Range(0f, 1f)] private float warningThreshold = 0.25f;

        public void Configure(PlayerVitals newVitals, Text newOxygenText, Text newDepthText)
        {
            vitals = newVitals;
            oxygenText = newOxygenText;
            depthText = newDepthText;
        }

        public void Configure(PlayerVitals newVitals, PlayerHealth newHealth, PlayerDeathController newDeathController,
            Text newHealthText, Text newOxygenText, Text newDepthText, Text newDeathText)
        {
            vitals = newVitals;
            health = newHealth;
            deathController = newDeathController;
            healthText = newHealthText;
            oxygenText = newOxygenText;
            depthText = newDepthText;
            deathText = newDeathText;
        }

        private VisorFracture visor;
        private RawImage damageEdges;
        private Texture2D edgeMask;
        private float lastHealth, flashStart = float.NegativeInfinity;
        private GameObject blackout;
        private int crackStage;
        private Inventory.FishingProfile diver;
        private DiveInstruments instruments;

        internal void Bind(DiveInstruments panel)
        {
            if (!healthFill || !oxygenFill || !depthBar || !health || !vitals || !movement) return;
            instruments = panel;
            // This behaviour lives on the original health bar. Keep its damage and death effects running.
            foreach (Transform child in healthFill.transform.parent) child.gameObject.SetActive(false);
            oxygenFill.transform.parent.gameObject.SetActive(false);
            depthBar.SetActive(false);
        }

        private void Start()
        {
            if (!movement || !movement.TryGetComponent(out diver)) return;
            var canvas = GetComponentInParent<Canvas>();
            if (!canvas) return;
            if (health) CreateDamageEdges(canvas.rootCanvas.transform);
            visor = new GameObject("Pressure fractures", typeof(RectTransform), typeof(CanvasRenderer),
                typeof(VisorFracture)).GetComponent<VisorFracture>();
            visor.enabled = false;
            visor.raycastTarget = false;
            var frame = visor.rectTransform;
            frame.SetParent(canvas.rootCanvas.transform, false);
            frame.SetAsFirstSibling();
            if (damageEdges) damageEdges.rectTransform.SetAsFirstSibling();
            frame.anchorMin = frame.offsetMin = frame.offsetMax = Vector2.zero;
            frame.anchorMax = Vector2.one;

            blackout = new GameObject("Death screen", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            blackout.SetActive(false);
            var overlay = blackout.GetComponent<Canvas>();
            overlay.renderMode = RenderMode.ScreenSpaceOverlay;
            overlay.sortingOrder = 1000;
            var scaler = blackout.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var background = new GameObject("Black", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            background.color = Color.black;
            var message = new GameObject("You died", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            message.font = deathText && deathText.font ? deathText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            message.fontSize = 72;
            message.fontStyle = FontStyle.Bold;
            message.color = new Color32(239, 49, 55, 255);
            message.alignment = TextAnchor.MiddleCenter;
            message.text = "YOU DIED";
            foreach (var rect in new[] { background.rectTransform, message.rectTransform })
            {
                rect.SetParent(blackout.transform, false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
            }
            if (deathText) deathText.gameObject.SetActive(false);
        }

        private void CreateDamageEdges(Transform root)
        {
            // Stretch one soft radial mask to the viewport, underneath the visor and HUD.
            const int size = 128;
            edgeMask = new Texture2D(size, size, TextureFormat.RGBA32, false)
                { name = "Damage falloff", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = 2f * x / (size - 1) - 1;
                float v = 2f * y / (size - 1) - 1;
                float alpha = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.32f, 1.36f, u * u + v * v));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * alpha));
            }
            edgeMask.SetPixels32(pixels);
            edgeMask.Apply(false, true);
            damageEdges = new GameObject("Damage vignette", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            damageEdges.enabled = false;
            damageEdges.raycastTarget = false;
            damageEdges.texture = edgeMask;
            var rect = damageEdges.rectTransform;
            rect.SetParent(root, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            lastHealth = health.CurrentHealth;
        }

        private void UpdateDamageEdges(bool dead)
        {
            // Read the local meter after both solo damage and replicated health updates.
            float lost = lastHealth - health.CurrentHealth;
            lastHealth = health.CurrentHealth;
            float now = Time.unscaledTime;
            if (dead) flashStart = float.NegativeInfinity;
            else if (lost > 0 && (lost >= 2 || now - flashStart >= damageFadeSeconds + .2f))
                flashStart = now; // Continuous oxygen loss must not restart the flash every frame.
            float t = (now - flashStart) / damageFadeSeconds;
            float wound = health.Critical ? .16f + .035f*Mathf.Sin(now*4.6f) : 0;
            damageEdges.enabled = (t < 1 || wound > 0) && damageOpacity > 0;
            if (damageEdges.enabled)
                damageEdges.color = new Color(.94f, .025f, .045f, Mathf.Max(wound,Mathf.SmoothStep(damageOpacity, 0, t)));
        }

        private void OnEnable()
        {
            if (health) lastHealth = health.CurrentHealth;
        }

        private void OnDisable()
        {
            flashStart = float.NegativeInfinity;
            if (damageEdges) damageEdges.enabled = false;
            if (visor) visor.Show(0);
            if (blackout) blackout.SetActive(false);
        }

        private void OnDestroy()
        {
            if (damageEdges) Destroy(damageEdges.gameObject);
            if (edgeMask) Destroy(edgeMask);
            if (visor) Destroy(visor.gameObject);
            if (blackout) Destroy(blackout);
        }

        private int previousHealth = -1, previousOxygen = -1, previousDepth = -1;

        // Read after gameplay updates so damage, healing and respawns appear in the same frame.
        private void LateUpdate()
        {
            bool dead = health != null ? health.IsDead : deathController != null && deathController.IsDead;
            if (damageEdges && health) UpdateDamageEdges(dead);
            if (visor)
            {
                float fracture = diver && diver.OverLimit && !dead ? Mathf.Max(.01f, diver.Fracture) : 0;
                visor.Show(fracture);
                int stage = Mathf.CeilToInt(fracture * 5);
                if (stage > crackStage) DiveAudio.Play(stage<3?"GlassCraze":stage<5?"GlassSplit":"GlassFail", .59f + stage * .049f);
                crackStage = stage;
                if (blackout.activeSelf != dead)
                {
                    blackout.SetActive(dead);
                    if (dead) DiveAudio.Play("Implosion", .82f);
                }
            }
            if (instruments != null)
            {
                instruments.Vitals(health, vitals, warningThreshold, diver && diver.Jammed);
                bool visible = !hideDepthOutsideWater || vitals.HeadUnderwater || movement.IsSwimming;
                float stress = movement.SuitStress;
                float range = diver && diver.Catalog ? diver.DepthLimit : fullScaleDepthMeters;
                instruments.Depth(visible && !(diver && diver.Jammed), diver ? diver.PressureDepth : vitals.DepthMeters,
                    float.IsFinite(range) ? range : fullScaleDepthMeters, stress,
                    diver && diver.DepthEcho && stress < .01f);
                return;
            }
            if (health != null)
                DrawMeter(healthFill, healthText, health.CurrentHealth, health.HealthNormalized, "HEALTH", ref previousHealth);

            if (vitals != null)
            {
                DrawMeter(oxygenFill, oxygenText, vitals.Oxygen, vitals.OxygenNormalized, "OXYGEN", ref previousOxygen);
                DrawDepth();
            }

            if (!blackout && deathText != null)
            {
                if (dead != deathText.gameObject.activeSelf) deathText.gameObject.SetActive(dead);
                if (dead && string.IsNullOrEmpty(deathText.text)) deathText.text = "YOU DIED";
            }
        }

        private void DrawDepth()
        {
            if (depthText == null) return;
            bool visible = !hideDepthOutsideWater || vitals.HeadUnderwater || (movement != null && movement.IsSwimming);
            GameObject root = depthBar != null ? depthBar : depthText.gameObject;
            if (root.activeSelf != visible) root.SetActive(visible);
            if (!visible) return;

            // The two fill images face opposite directions behind the central badge.
            // Match the suit's datum so the warning and gauge agree even in waves.
            float depth = diver ? diver.PressureDepth : vitals.DepthMeters;
            float fill = Mathf.Clamp01(depth / Mathf.Max(1f, fullScaleDepthMeters));
            float stress = movement ? movement.SuitStress : 0;
            depthText.color = Color.Lerp(normalColor, warningColor, stress);
            if (depthLeft != null) depthLeft.fillAmount = fill;
            if (depthRight != null) depthRight.fillAmount = fill;

            bool compact = depthBar != null;
            if(diver && diver.DepthEcho && stress<.01f)
            {
                int whole=Mathf.RoundToInt(depth);
                if(previousDepth==-whole-2)return;
                previousDepth=-whole-2;
                depthText.text=compact ? $"{whole}m\n-9999" : $"DEPTH   {whole} m    /    ECHO   -9999";
                return;
            }
            int reading = Mathf.RoundToInt(depth * (compact ? 1f : 10f));
            if (reading == previousDepth) return;
            previousDepth = reading;
            depthText.text = compact ? $"{reading}m\nDEEP" : $"{reading / 10f:0.0} m DEEP";
        }

        private void DrawMeter(Image fill, Text label, float value, float fraction, string title, ref int previous)
        {
            if (fill != null) fill.fillAmount = Mathf.Clamp01(fraction);
            if (label == null) return;
            bool showValue = !hideFullMeterValues || fraction < 1f;
            if (label.enabled != showValue) label.enabled = showValue;
            label.color = fraction <= warningThreshold ? warningColor : normalColor;
            int amount = Mathf.CeilToInt(value);
            if (amount == previous) return;
            previous = amount;
            // Keep text-only HUDs usable in scenes created with the original builder.
            label.text = fill != null ? amount.ToString() : $"{title}  {amount:000}";
        }
    }
}

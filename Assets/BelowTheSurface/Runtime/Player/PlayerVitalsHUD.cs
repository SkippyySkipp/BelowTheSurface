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

        private int previousHealth = -1, previousOxygen = -1, previousDepth = -1;

        // Read after gameplay updates so damage, healing and respawns appear in the same frame.
        private void LateUpdate()
        {
            if (health != null)
                DrawMeter(healthFill, healthText, health.CurrentHealth, health.HealthNormalized, "HEALTH", ref previousHealth);

            if (vitals != null)
            {
                DrawMeter(oxygenFill, oxygenText, vitals.Oxygen, vitals.OxygenNormalized, "OXYGEN", ref previousOxygen);
                DrawDepth();
            }

            if (deathText != null)
            {
                bool dead = health != null ? health.IsDead : deathController != null && deathController.IsDead;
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
            float fill = Mathf.Clamp01(vitals.DepthMeters / Mathf.Max(1f, fullScaleDepthMeters));
            float stress = movement ? movement.SuitStress : 0;
            depthText.color = Color.Lerp(normalColor, warningColor, stress);
            if (depthLeft != null) depthLeft.fillAmount = fill;
            if (depthRight != null) depthRight.fillAmount = fill;

            bool compact = depthBar != null;
            int reading = Mathf.RoundToInt(vitals.DepthMeters * (compact ? 1f : 10f));
            if (reading == previousDepth) return;
            previousDepth = reading;
            depthText.text = compact ? $"{reading}m" : $"DEPTH   {reading / 10f:0.0} m";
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

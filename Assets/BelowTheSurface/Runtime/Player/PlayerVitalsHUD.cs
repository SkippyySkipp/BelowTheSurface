using UnityEngine;
using UnityEngine.UI;

namespace BelowTheSurface.Player
{
    public sealed class PlayerVitalsHUD : MonoBehaviour
    {
        [SerializeField] private PlayerVitals vitals;
        [SerializeField] private PlayerHealth health;
        [SerializeField] private PlayerDeathController deathController;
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

        private void Update()
        {
            if (vitals == null)
                return;
            if (healthText != null && health != null)
            {
                healthText.text = $"HEALTH  {Mathf.CeilToInt(health.CurrentHealth):000}";
                healthText.color = health.HealthNormalized <= warningThreshold ? warningColor : normalColor;
            }
            if (oxygenText != null)
            {
                oxygenText.text = $"OXYGEN  {Mathf.CeilToInt(vitals.Oxygen):000}";
                oxygenText.color = vitals.OxygenNormalized <= warningThreshold ? warningColor : normalColor;
            }
            if (depthText != null)
                depthText.text = $"DEPTH   {vitals.DepthMeters:0.0} m";
            if (deathText != null)
            {
                bool dead = deathController != null && deathController.IsDead;
                deathText.gameObject.SetActive(dead);
                if (dead)
                    deathText.text = "YOU DROWNED\nRespawning...";
            }
        }
    }
}

using UnityEngine;
using UnityEngine.UI;

namespace BelowTheSurface.Player
{
    public sealed class PlayerVitalsHUD : MonoBehaviour
    {
        [SerializeField] private PlayerVitals vitals;
        [SerializeField] private Text oxygenText;
        [SerializeField] private Text depthText;
        [SerializeField] private Color normalColor = Color.white;
        [SerializeField] private Color warningColor = new Color(1f, 0.32f, 0.18f);
        [SerializeField, Range(0f, 1f)] private float warningThreshold = 0.25f;

        public void Configure(PlayerVitals newVitals, Text newOxygenText, Text newDepthText)
        {
            vitals = newVitals;
            oxygenText = newOxygenText;
            depthText = newDepthText;
        }

        private void Update()
        {
            if (vitals == null)
                return;
            if (oxygenText != null)
            {
                oxygenText.text = $"OXYGEN  {Mathf.CeilToInt(vitals.Oxygen):000}";
                oxygenText.color = vitals.OxygenNormalized <= warningThreshold ? warningColor : normalColor;
            }
            if (depthText != null)
                depthText.text = $"DEPTH   {vitals.DepthMeters:0.0} m";
        }
    }
}

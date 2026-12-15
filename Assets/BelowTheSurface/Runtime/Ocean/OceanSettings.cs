using System;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    [CreateAssetMenu(menuName = "Below The Surface/Ocean Settings", fileName = "OceanSettings")]
    public sealed class OceanSettings : ScriptableObject
    {
        [Serializable]
        public struct Wave
        {
            [Tooltip("XZ travel direction. It is normalized at runtime.")]
            public Vector2 direction;
            [Min(0f)] public float amplitude;
            [Min(0.1f)] public float wavelength;
            public float speed;
            [Range(0f, 1f)] public float steepness;

            public Wave(Vector2 direction, float amplitude, float wavelength, float speed, float steepness)
            {
                this.direction = direction;
                this.amplitude = amplitude;
                this.wavelength = wavelength;
                this.speed = speed;
                this.steepness = steepness;
            }
        }

        [Header("Region")]
        public string regionName = "Coastal Shelf";
        public float waterLevel;

        [Header("Wave Controls")]
        [Min(0f)] public float waveHeightMultiplier = 1f;
        [Min(0.01f)] public float waveFrequencyMultiplier = 1f;
        [Min(0f)] public float waveSpeedMultiplier = 1f;
        public Wave[] waves =
        {
            new Wave(new Vector2(1f, 0.18f), 0.24f, 14f, 0.85f, 0.45f),
            new Wave(new Vector2(-0.2f, 1f), 0.12f, 7f, 1.15f, 0.35f),
            new Wave(new Vector2(0.7f, 0.7f), 0.07f, 3.5f, 1.5f, 0.25f),
            new Wave(new Vector2(-0.8f, 0.35f), 0.035f, 1.8f, 2f, 0.2f)
        };

        [Header("Surface")]
        public Color shallowColor = new Color(0.035f, 0.48f, 0.66f, 1f);
        public Color deepColor = new Color(0.008f, 0.12f, 0.28f, 1f);
        public Color foamColor = new Color(0.75f, 0.95f, 1f, 1f);
        [Range(0.05f, 1f)] public float opacity = 0.72f;
        [Range(0f, 1f)] public float smoothness = 0.78f;
        [Range(0f, 2f)] public float reflectionStrength = 0.7f;
        [Min(0.01f)] public float intersectionFoamDistance = 0.65f;
        [Range(0f, 2f)] public float crestFoamStrength = 0.5f;
        [Tooltip("Wave height in metres where crest foam begins. Higher values produce less foam.")]
        [Range(0.05f, 1f)] public float crestFoamThreshold = 0.32f;
        [Tooltip("Small fragment-level ripples. Kept subtle for a clean stylized surface.")]
        [Range(0f, 0.5f)] public float detailNormalStrength = 0.1f;
        [Min(0.01f)] public float detailScale = 0.42f;
        public float detailSpeed = 0.32f;

        [Header("Underwater")]
        public Color shallowFogColor = new Color(0.025f, 0.32f, 0.42f, 1f);
        public Color deepFogColor = new Color(0.003f, 0.055f, 0.11f, 1f);
        [Min(0f)] public float fogDensityAtSurface = 0.012f;
        [Min(0f)] public float fogDensityPerMeter = 0.0025f;
        [Min(1f)] public float fullDepth = 80f;
        public Color underwaterAmbient = new Color(0.06f, 0.28f, 0.33f, 1f);

        public Wave GetWave(int index)
        {
            if (waves == null || waves.Length == 0)
                return default;
            return waves[Mathf.Clamp(index, 0, waves.Length - 1)];
        }
    }
}

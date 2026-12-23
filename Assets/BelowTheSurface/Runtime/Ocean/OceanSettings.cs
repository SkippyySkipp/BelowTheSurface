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
            [Tooltip("Angular speed in radians per second. Positive values follow the travel direction.")]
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

        [Header("Seafloor")]
        public int seabedSeed = 7619;
        [Tooltip("Fraction of suitable deep shelf cells occupied by rock pillars.")]
        [Range(0,1)] public float spireCoverage = .69f;
        [Tooltip("Fraction of deep rock pillars that reach the sunlit water, 10 to 18 metres below the surface.")]
        [Range(0,1)] public float sunlitSpireChance = .22f;
        [Tooltip("Fraction of open-water cells with a drifting plant or colony.")]
        [Range(0,1)] public float driftCoverage = .54f;
        [Min(40)] public float basinSpacing = 105;
        [Min(85)] public float trenchDepth = 124;
        [Min(0)] public float riftDrop = 130;

        [Header("Wave Controls")]
        [Min(0f)] public float waveHeightMultiplier = 1f;
        [Min(0.01f)] public float waveFrequencyMultiplier = 1f;
        [Min(0f)] public float waveSpeedMultiplier = 1f;
        public Wave[] waves = CoastalWaves();

        // The swell and wind sea travel together, with shorter crossing chop.
        // Angular speeds use the deep-water dispersion relation sqrt(g * 2 pi / wavelength).
        public static Wave[] CoastalWaves() => new[]
        {
            new Wave(new Vector2(0.92f, 0.39f), 0.127f, 33f, 1.3667f, 0.87f),
            new Wave(new Vector2(0.77f, 0.64f), 0.163f, 19.4f, 1.7825f, 0.93f),
            new Wave(new Vector2(1f, 0.07f), 0.121f, 14.2f, 2.0834f, 0.92f),
            new Wave(new Vector2(0.43f, 0.9f), 0.081f, 10.1f, 2.4704f, 0.93f),
            new Wave(new Vector2(0.97f, 0.24f), 0.057f, 7.3f, 2.9058f, 0.88f),
            new Wave(new Vector2(0.92f, -0.38f), 0.036f, 5.1f, 3.4765f, 0.87f),
            new Wave(new Vector2(0.65f, 0.76f), 0.023f, 3.65f, 4.1094f, 0.85f),
            new Wave(new Vector2(-0.38f, 0.92f), 0.014f, 2.4f, 5.0678f, 0.78f)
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
            // Unused shader slots must be silent for shorter profiles.
            return waves != null && index >= 0 && index < waves.Length ? waves[index] : default;
        }
    }
}

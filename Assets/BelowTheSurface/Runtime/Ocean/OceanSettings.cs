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

        public enum Colony { Strata, Rose, Flute, Beacon }

        [Serializable]
        public struct GardenBand
        {
            public Colony species;
            [Range(0, 1)] public float rockChance;
            [Range(.25f, 2)] public float scale;

            public GardenBand(Colony species, float rockChance, float scale)
            {
                this.species = species;
                this.rockChance = rockChance;
                this.scale = scale;
            }
        }

        [Header("Seafloor")]
        public int seabedSeed = 7619;
        [Min(40)] public float basinSpacing = 105;
        [Min(85)] public float trenchDepth = 124;
        [Range(0, 1)] public float gardenDensity = .68f;
        [Tooltip("One garden per Fish School zone, from the surface down.")]
        public GardenBand[] gardens =
        {
            new(Colony.Rose, .54f, .72f),
            new(Colony.Rose, .08f, 1.12f),
            new(Colony.Flute, .19f, 1.35f),
            new(Colony.Beacon, .14f, 1.5f)
        };
        public Gradient sediment = new Gradient
        {
            colorKeys = new[]
            {
                new GradientColorKey(new Color(.96f,.83f,.58f), 0),
                new GradientColorKey(new Color(.32f,.77f,.67f), .24f),
                new GradientColorKey(new Color(.42f,.34f,.64f), .55f),
                new GradientColorKey(new Color(.12f,.25f,.42f), 1)
            }
        };

        [Header("Wave Controls")]
        [Min(0f)] public float waveHeightMultiplier = 1f;
        [Min(0.01f)] public float waveFrequencyMultiplier = 1f;
        [Min(0f)] public float waveSpeedMultiplier = 1f;
        public Wave[] waves = CoastalWaves();

        // Distinct prime wavelengths (metres) prevent short waves stacking on every swell.
        public static Wave[] CoastalWaves() => new[]
        {
            new Wave(new Vector2(0.981f, 0.194f), 0.23f, 13f, 0.89f, 0.72f),
            new Wave(new Vector2(0.245f, 0.97f), 0.166f, 7f, 1.17f, 0.64f),
            new Wave(new Vector2(-0.687f, 0.727f), 0.109f, 5f, 1.54f, 0.53f),
            new Wave(new Vector2(-0.582f, -0.813f), 0.064f, 3f, 1.93f, 0.41f)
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
            // Unused shader slots must be silent for profiles with fewer than four waves.
            return waves != null && index >= 0 && index < waves.Length ? waves[index] : default;
        }
    }
}

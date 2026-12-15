using UnityEngine;

namespace BelowTheSurface.Ocean
{
    public readonly struct WaterSample
    {
        public readonly float height;
        public readonly Vector3 normal;
        public readonly Vector3 velocity;

        public WaterSample(float height, Vector3 normal, Vector3 velocity)
        {
            this.height = height;
            this.normal = normal;
            this.velocity = velocity;
        }
    }

    public static class OceanWaveMath
    {
        public const int ShaderWaveCount = 4;

        public static WaterSample Sample(OceanSettings settings, Vector3 worldPosition, float time)
        {
            if (settings == null)
                return new WaterSample(0f, Vector3.up, Vector3.zero);

            float height = settings.waterLevel;
            float derivativeX = 0f;
            float derivativeZ = 0f;
            float verticalVelocity = 0f;
            int count = settings.waves == null ? 0 : Mathf.Min(ShaderWaveCount, settings.waves.Length);

            for (int i = 0; i < count; i++)
            {
                OceanSettings.Wave wave = settings.waves[i];
                Vector2 direction = wave.direction.sqrMagnitude > 0.0001f ? wave.direction.normalized : Vector2.right;
                float frequency = (Mathf.PI * 2f / Mathf.Max(0.1f, wave.wavelength)) * settings.waveFrequencyMultiplier;
                float speed = wave.speed * settings.waveSpeedMultiplier;
                float amplitude = wave.amplitude * settings.waveHeightMultiplier;
                float phase = (direction.x * worldPosition.x + direction.y * worldPosition.z) * frequency + time * speed;
                float sin = Mathf.Sin(phase);
                float cos = Mathf.Cos(phase);
                height += amplitude * sin;
                derivativeX += amplitude * frequency * direction.x * cos;
                derivativeZ += amplitude * frequency * direction.y * cos;
                verticalVelocity += amplitude * speed * cos;
            }

            Vector3 normal = new Vector3(-derivativeX, 1f, -derivativeZ).normalized;
            return new WaterSample(height, normal, new Vector3(0f, verticalVelocity, 0f));
        }
    }

    public static class WaterHeightSampler
    {
        public static bool TrySample(Vector3 worldPosition, out WaterSample sample)
        {
            if (OceanRenderer.Active == null || OceanRenderer.Active.Settings == null)
            {
                sample = default;
                return false;
            }

            sample = OceanWaveMath.Sample(OceanRenderer.Active.Settings, worldPosition, OceanRenderer.Active.WaveTime);
            return true;
        }

        public static WaterSample Sample(Vector3 worldPosition)
        {
            return TrySample(worldPosition, out WaterSample sample)
                ? sample
                : new WaterSample(0f, Vector3.up, Vector3.zero);
        }
    }
}

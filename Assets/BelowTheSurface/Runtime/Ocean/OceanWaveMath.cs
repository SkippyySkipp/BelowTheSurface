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
        public const int ShaderWaveCount = 8;

        // Shared by the renderer and the CPU sampler. Limit each horizontal derivative
        // so even aligned waves keep a positive horizontal Jacobian (no folded crests).
        internal readonly struct GerstnerWave
        {
            public readonly Vector2 direction;
            public readonly float amplitude, frequency, speed, horizontal, phase;

            public GerstnerWave(OceanSettings settings, int index, float time, float scale)
            {
                var wave = settings.GetWave(index);
                direction = wave.direction.sqrMagnitude > 0.0001f ? wave.direction.normalized : Vector2.right;
                amplitude = wave.amplitude * scale;
                frequency = (2f * Mathf.PI / Mathf.Max(0.1f, wave.wavelength)) * settings.waveFrequencyMultiplier;
                speed = wave.speed * settings.waveSpeedMultiplier;
                // Offset the trains so a new session doesn't start with all crests aligned.
                // Keep phase continuous across weather ramps and send it directly to the GPU.
                phase = index * 2.399963f - time * speed;
                horizontal = Mathf.Min(amplitude * Mathf.Clamp01(wave.steepness),
                    0.8f / (ShaderWaveCount * Mathf.Max(0.0001f, frequency)));
            }
        }

        internal static int Prepare(OceanSettings settings, float time, System.Span<GerstnerWave> waves, float? strength = null)
        {
            int count = Mathf.Min(ShaderWaveCount, settings.waves?.Length ?? 0);
            float scale = settings.waveHeightMultiplier * (strength ?? OceanRenderer.WaveScale);
            for (int i = 0; i < count; i++)
                waves[i] = new GerstnerWave(settings, i, time, scale);
            return count;
        }

        public static WaterSample Sample(OceanSettings settings, Vector3 worldPosition, float time, float? strength = null)
        {
            if (settings == null)
                return new WaterSample(0f, Vector3.up, Vector3.zero);

            System.Span<GerstnerWave> waves = stackalloc GerstnerWave[ShaderWaveCount];
            int count = Prepare(settings, time, waves, strength);

            // Gerstner moves vertices sideways. Invert that map at the requested world
            // XZ, then evaluate the normal and fixed-point speed. In heavy seas one
            // more correction keeps the boat on top of the compressed crest.
            Vector2 target = new Vector2(worldPosition.x, worldPosition.z);
            var ocean=OceanRenderer.Active;
            float shelter=ocean && ocean.Settings==settings ? ocean.WaveExposure(target) : 1;
            Vector2 origin = target;
            int steps = OceanRenderer.Storm > 0.4f ? 3 : 2;
            for (int pass = 0; ; pass++)
            {
                Vector2 offset = default, gradient = default, horizontalVelocity = default;
                float xx = 1f, xz = 0f, zz = 1f;
                float height = settings.waterLevel, verticalVelocity = 0f;

                for (int i = 0; i < count; i++)
                {
                    var wave = waves[i];
                    Vector2 d = wave.direction;
                    float phase = Vector2.Dot(d, origin) * wave.frequency + wave.phase;
                    float sin = Mathf.Sin(phase), cos = Mathf.Cos(phase);
                    float compression = shelter * wave.horizontal * wave.frequency * sin;
                    xx -= compression * d.x * d.x;
                    xz -= compression * d.x * d.y;
                    zz -= compression * d.y * d.y;
                    if (pass < steps)
                    {
                        offset += d * (shelter * wave.horizontal * cos);
                        continue;
                    }
                    height += shelter * wave.amplitude * sin;
                    gradient += d * (shelter * wave.amplitude * wave.frequency * cos);
                    verticalVelocity -= wave.amplitude * wave.speed * cos;
                    horizontalVelocity += d * (wave.horizontal * wave.speed * sin);
                }

                float determinant = xx * zz - xz * xz;
                Vector2 value = pass < steps ? origin - target + offset : gradient;
                var corrected = new Vector2(zz * value.x - xz * value.y, xx * value.y - xz * value.x) / determinant;
                if (pass == steps)
                {
                    verticalVelocity = shelter * (verticalVelocity - Vector2.Dot(corrected, horizontalVelocity));
                    var normal = new Vector3(-corrected.x, 1f, -corrected.y).normalized;
                    return new WaterSample(height, normal, Vector3.up * verticalVelocity);
                }
                origin -= corrected;
            }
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

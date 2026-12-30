using UnityEngine;
using UnityEngine.Rendering;
using Wave = BelowTheSurface.Ocean.OceanWaveMath.GerstnerWave;

namespace BelowTheSurface.Ocean
{
    // The sampled water stays single-valued for swimming and buoyancy. Only the
    // detached lip and spray fly above it. All active breaks share one draw.
    internal sealed class OceanBreakers
    {
        const int Capacity = 32;
        const int VerticesPerBreak = (16 * 5 + 80 + 48) * 6; // WaveBreak.shader
        const float Lifetime = 1.32f;
        readonly Vector4[] origins = new Vector4[Capacity];
        readonly Vector4[] flows = new Vector4[Capacity];
        readonly Vector4[] edges = new Vector4[Capacity];
        readonly Vector4[] impacts = new Vector4[Capacity];
        readonly float[] born = new float[Capacity];
        readonly Material material;
        int count;
        float nextSearch, nextCrash, lastTime;

        public OceanBreakers(Texture2D foam)
        {
            var shader = Resources.Load<Shader>("WaveBreak");
            if (shader && shader.isSupported)
            {
                material = new Material(shader) { hideFlags = HideFlags.DontSave };
                material.SetTexture("_BreakerFoam", foam);
            }
        }

        public void Dispose()
        {
            if (material) Object.Destroy(material);
        }

        public void Clear()
        {
            count = 0;
            nextSearch = nextCrash = lastTime = 0;
        }

        struct Crest
        {
            public Vector2 rest, heading;
            public Vector3 position;
            public float compression, speed;
        }

        // Evaluate the forward Gerstner map at a water parcel. The trace of
        // horizontal compression is also the whitewater source in StylizedOcean.
        static Crest Evaluate(Wave[] waves, Vector2 rest)
        {
            var crest = new Crest { rest = rest };
            Vector2 xz = rest;
            float weight = 0;
            foreach (var w in waves)
            {
                float phase = Vector2.Dot(rest, w.direction) * w.frequency + w.phase;
                float s = Mathf.Sin(phase);
                xz += w.direction * (w.horizontal * Mathf.Cos(phase));
                crest.position.y += w.amplitude * s;
                float strain = w.horizontal * w.frequency * s;
                crest.compression += strain;
                if (strain <= 0 || w.speed == 0) continue;
                crest.heading += w.direction * (strain * Mathf.Sign(w.speed));
                crest.speed += strain * Mathf.Abs(w.speed) / w.frequency;
                weight += strain;
            }
            crest.position.x = xz.x;
            crest.position.z = xz.y;
            crest.speed /= Mathf.Max(.001f, weight);
            return crest;
        }

        bool TooClose(Vector3 p)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 delta = new(p.x - origins[i].x, p.z - origins[i].z);
                if (delta.sqrMagnitude < 20) return true;
            }
            return false;
        }

        // Follow the centre of the leading edge until it hits the moving wave
        // face. Sample only on the way down and interpolate the crossing time.
        static Vector4 FindImpact(OceanSettings settings, Vector3 p, Vector2 dir, float speed,
            float power, float seed, float time)
        {
            float tear = .45f * Mathf.Sin(seed);
            float delay = .025f * (1.6f + tear);
            float launch = 1.36f + power * 1.48f + tear * .24f;
            Vector4 previous = default;
            float gap = 0;
            for (int i = 0; i < 7; i++)
            {
                float age = launch / 9.81f + i * .105f;
                if (age > .86f) break;
                float advance = speed * delay + age * (speed * 1.04f + 1.18f - 1.65f * age);
                Vector3 point = p + new Vector3(dir.x, 0, dir.y) * advance;
                float surface = OceanWaveMath.Sample(settings, point, time + delay + age).height;
                float separation = point.y + .025f + age * (launch - 4.905f * age) - surface;
                Vector4 hit = new(point.x, surface, point.z, delay + age);
                if (separation <= 0)
                    return i == 0 ? default : Vector4.Lerp(previous, hit, gap / (gap - separation));
                previous = hit;
                gap = separation;
            }
            return default;
        }

        void FindCrests(OceanRenderer ocean, Vector3 eye, Wave[] waves, int quality, float time)
        {
            // Stagger the search across a world-anchored lattice. Reserve a slot
            // near the player even when a large offshore set is breaking.
            System.Span<Crest> best = stackalloc Crest[3];
            best.Clear();
            int rings = quality + 1;
            float radius = rings * 13;
            const float step = 2.5f;
            int cells = Mathf.CeilToInt(radius / step);
            int cx = Mathf.RoundToInt(eye.x / step), cz = Mathf.RoundToInt(eye.z / step);
            int phase = Mathf.FloorToInt(time * 10);
            var settings = ocean.Settings;
            for (int z = cz - cells; z <= cz + cells; z++)
            for (int x = cx - cells; x <= cx + cells; x++)
            {
                if (((x + z + phase) & 1) != 0) continue;
                Vector2 rest = new(x * step + (z & 1) * 1.25f, z * step);
                float d2 = (rest - new Vector2(eye.x, eye.z)).sqrMagnitude;
                if (d2 > radius * radius || d2 < 3) continue;
                int band = d2 < 13 * 13 ? 0 : d2 < 26 * 26 ? 1 : 2;
                if(ocean.WaveExposure(rest)<.68f)continue;
                Crest peak = Evaluate(waves, rest);
                if (peak.compression < .32f || peak.compression <= best[band].compression ||
                    peak.position.y < settings.crestFoamThreshold || peak.heading.sqrMagnitude < .01f) continue;
                if (!TooClose(peak.position)) best[band] = peak;
            }

            for (int b = 0; b < rings && count < Capacity; b++)
            {
                Crest peak = best[b];
                if (peak.compression <= 0 || TooClose(peak.position)) continue;
                float power = Mathf.InverseLerp(.3f, .57f, peak.compression);
                Vector2 dir = peak.heading.normalized;
                float width = .85f + 1.32f * power;
                Vector2 side = new Vector2(-dir.y, dir.x) * width;
                float left = Evaluate(waves, peak.rest - side).position.y - peak.position.y;
                float right = Evaluate(waves, peak.rest + side).position.y - peak.position.y;
                Vector3 p = peak.position + Vector3.up * settings.waterLevel;
                born[count] = time;
                origins[count] = new Vector4(p.x, p.y, p.z, 0);
                flows[count] = new Vector4(dir.x, dir.y, width, power);
                float speed = Mathf.Min(6, peak.speed);
                float seed = Mathf.Repeat(time * 17.7f, 1) * 51;
                edges[count] = new Vector4(left, right, speed, seed);
                impacts[count] = FindImpact(settings, p, dir, speed, power, seed, time);
                count++;
                if (b == 0 && power > .32f && time >= nextCrash)
                {
                    Player.DiveAudio.Play("Breaker", (.29f + .34f * power) * OceanRenderer.Storm, p);
                    nextCrash = time + 1.15f;
                }
            }
        }

        public void Update(OceanRenderer ocean, Vector3 eye, Wave[] waves, int quality)
        {
            float time = ocean.WaveTime;
            if (!material || Boats.DivingBell.Sheltered(eye) || eye.y < ocean.Settings.waterLevel - 2 || OceanRenderer.Storm < .28f)
            {
                Clear();
                return;
            }
            if (time < lastTime - .25f || time > lastTime + Lifetime) Clear();
            lastTime = time;
            for (int i = count - 1; i >= 0; i--)
            {
                origins[i].w = Mathf.Max(0, time - born[i]);
                if (origins[i].w < Lifetime) continue;
                count--;
                born[i] = born[count];
                origins[i] = origins[count];
                edges[i] = edges[count];
                flows[i] = flows[count];
                impacts[i] = impacts[count];
            }
            if (time >= nextSearch)
            {
                FindCrests(ocean, eye, waves, Mathf.Clamp(quality, 0, 2), time);
                nextSearch = time + .095f;
            }
            if (count == 0) return;
            material.SetVectorArray("_BreakOrigin", origins);
            material.SetVectorArray("_BreakFlow", flows);
            material.SetVectorArray("_BreakEdges", edges);
            material.SetVectorArray("_BreakImpact", impacts);
            Color tint = ocean.Settings.foamColor;
            tint.a *= Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.28f, .72f, OceanRenderer.Storm));
            material.SetColor("_Tint", tint);
            var draw = new RenderParams(material)
            {
                camera = Camera.main,
                worldBounds = new Bounds(eye, Vector3.one * 112),
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false
            };
            Graphics.RenderPrimitives(draw, MeshTopology.Triangles, VerticesPerBreak * count);
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Ocean
{
    [System.Serializable]
    internal sealed class BeamSettings
    {
        [Min(1)] public float range;
        [Range(10, 155)] public float angle;
        [Min(0)] public float brightness;
        public Color color;

        public BeamSettings(float reach, float width, float intensity, Color tint)
        {
            range = reach;
            angle = width;
            brightness = intensity;
            color = tint;
        }
    }

    // URP lights illuminate standard materials. Pass the same cones to the painted
    // terrain and kelp, bounded by four divers and the three hull lamps.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    internal sealed partial class DiveBeam : MonoBehaviour
    {
        private const int Capacity = 7;
        private static readonly List<DiveBeam> active = new(Capacity);
        private static readonly Vector4[] origins = new Vector4[Capacity], axes = new Vector4[Capacity], colors = new Vector4[Capacity];
        private static readonly int Origin = Shader.PropertyToID("_DiveOrigin"), Axis = Shader.PropertyToID("_DiveAxis"),
            Tint = Shader.PropertyToID("_DiveTint"), Count = Shader.PropertyToID("_DiveCount");
        private Light spot;
        private MeshRenderer mist;
        private Material vapor;
        private Mesh cone;
        private float gain;
        private bool terrain;
        private bool scattering;

        internal static DiveBeam Mount(Transform parent, string label, bool scatter, bool terrain = true)
        {
            var go = new GameObject(label);
            go.transform.SetParent(parent, false);
            var beam = go.AddComponent<DiveBeam>();
            beam.terrain = terrain;
            beam.spot = go.AddComponent<Light>();
            beam.spot.type = LightType.Spot;
            beam.spot.shadows = LightShadows.None;
            if (scatter) beam.AddMist();
            go.SetActive(false);
            return beam;
        }

        internal void Aim(BeamSettings settings, bool on, float power = 1)
        {
            if (gameObject.activeSelf != on) gameObject.SetActive(on);
            if (!on) return;
            bool high = OceanRenderer.SceneryQuality > 0;
            float nextGain = settings.brightness * power;
            if (gain == nextGain && spot.range == settings.range && spot.spotAngle == settings.angle &&
                spot.color == settings.color && high == scattering) return;
            gain = nextGain;
            scattering = high;
            spot.range = settings.range;
            spot.intensity = gain;
            spot.color = settings.color;
            spot.spotAngle = settings.angle;
            spot.innerSpotAngle = settings.angle * .53f;
            if (!mist) return;
            mist.enabled = scattering;
            if (!mist.enabled) return;
            float length = Mathf.Min(10, settings.range * .47f);
            float radius = length * Mathf.Tan(settings.angle * Mathf.Deg2Rad * .47f);
            mist.transform.localScale = new Vector3(radius, radius, length);
            vapor.SetColor("_Tint", settings.color * Mathf.Clamp01(gain / 24));
        }

        private void OnEnable() => active.Add(this);
        private void OnDisable()
        {
            active.Remove(this);
            if (active.Count == 0) Shader.SetGlobalFloat(Count, 0);
        }

        internal static void Publish()
        {
            int count = 0;
            foreach (var b in active)
            {
                if (count == Capacity) break;
                if (!b.terrain) continue;
                var source = b.spot;
                Vector3 p = b.transform.position, axis = b.transform.forward;
                origins[count] = new Vector4(p.x, p.y, p.z, 1 / source.range);
                axes[count] = new Vector4(axis.x, axis.y, axis.z, Mathf.Cos(source.spotAngle * Mathf.Deg2Rad * .5f));
                colors[count++] = source.color.linear * (b.gain / (source.range * source.range) * 8);
            }
            Shader.SetGlobalFloat(Count, count);
            if (count == 0) return;
            Shader.SetGlobalVectorArray(Origin, origins);
            Shader.SetGlobalVectorArray(Axis, axes);
            Shader.SetGlobalVectorArray(Tint, colors);
        }

        private void AddMist()
        {
            var child = new GameObject("Suspended light");
            child.transform.SetParent(transform, false);
            const int sides = 20;
            var verts = new Vector3[sides + 1];
            var faces = new int[3 * sides];
            for (int i = 0; i < sides; i++)
            {
                float angle = i * Mathf.PI * 2 / sides;
                verts[i + 1] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 1);
                faces[3*i+1] = i+1;
                faces[3*i+2] = (i+1)%sides + 1;
            }
            cone = new Mesh { name = "Beam scatter", vertices = verts, triangles = faces };
            child.AddComponent<MeshFilter>().sharedMesh = cone;
            mist = child.AddComponent<MeshRenderer>();
            mist.shadowCastingMode = ShadowCastingMode.Off;
            mist.sharedMaterial = vapor = new Material(Resources.Load<Shader>("DiveMist"));
        }

        private void OnDestroy()
        {
            if (vapor) Destroy(vapor);
            if (cone) Destroy(cone);
        }
    }
}

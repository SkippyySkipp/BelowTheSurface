using UnityEngine;
using Unity.Scripting.LifecycleManagement;

namespace BelowTheSurface.Ocean
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    [NoAutoStaticsCleanup]
    public sealed class OceanRenderer : MonoBehaviour
    {
        private static readonly int ShallowColorId = Shader.PropertyToID("_ShallowColor");
        private static readonly int DeepColorId = Shader.PropertyToID("_DeepColor");
        private static readonly int FoamColorId = Shader.PropertyToID("_FoamColor");
        private static readonly int SurfaceParamsId = Shader.PropertyToID("_SurfaceParams");
        private static readonly int FoamParamsId = Shader.PropertyToID("_FoamParams");
        private static readonly int DetailParamsId = Shader.PropertyToID("_DetailParams");
        private static readonly int[] WaveIds = { Shader.PropertyToID("_Wave0"), Shader.PropertyToID("_Wave1"), Shader.PropertyToID("_Wave2"), Shader.PropertyToID("_Wave3") };
        private static readonly int[] SpeedIds = { Shader.PropertyToID("_WaveSpeed0"), Shader.PropertyToID("_WaveSpeed1"), Shader.PropertyToID("_WaveSpeed2"), Shader.PropertyToID("_WaveSpeed3") };
        private static readonly int WaveTimeId = Shader.PropertyToID("_OceanTime");

        [field: NoAutoStaticsCleanup]
        public static OceanRenderer Active { get; private set; }

        [SerializeField] private OceanSettings settings;
        [SerializeField] private Material oceanMaterial;
        [SerializeField, Min(33)] private int gridResolution = 129;
        [SerializeField, Min(100f)] private float oceanExtent = 2400f;
        [SerializeField, Range(1.2f, 4f)] private float distanceExponent = 2.15f;
        [SerializeField, Min(1f)] private float followSnap = 8f;
        [SerializeField] private Transform followTarget;

        private Mesh generatedMesh;
        private MeshRenderer meshRenderer;
        private MaterialPropertyBlock properties;

        public OceanSettings Settings => settings;
        public float NetworkTimeOffset { get; set; }
        public float WaveTime => Time.time + NetworkTimeOffset;

        private void OnEnable()
        {
            Active = this;
#if UNITY_EDITOR || !UNITY_SERVER
            meshRenderer = GetComponent<MeshRenderer>();
            properties = new MaterialPropertyBlock();
            BuildMesh();
            ApplySettings();
#endif
        }

        private void OnDisable()
        {
            if (Active == this)
                Active = null;
        }

        private void OnValidate()
        {
            gridResolution = Mathf.Clamp(gridResolution | 1, 33, 257);
            if (isActiveAndEnabled)
            {
                // Mesh replacement from OnValidate can run during rendering or physics
                // callbacks in the editor. Defer topology changes until the component
                // is re-enabled; material/region edits still update immediately.
                if (generatedMesh == null)
                    BuildMesh();
                ApplySettings();
            }
        }

        private void LateUpdate()
        {
#if UNITY_EDITOR || !UNITY_SERVER
            if (followTarget == null && Camera.main != null)
                followTarget = Camera.main.transform;

            if (followTarget != null)
            {
                Vector3 p = followTarget.position;
                transform.position = new Vector3(
                    Mathf.Round(p.x / followSnap) * followSnap,
                    settings != null ? settings.waterLevel : 0f,
                    Mathf.Round(p.z / followSnap) * followSnap);
            }

            ApplySettings();
#endif
        }

        public void Configure(OceanSettings newSettings, Material material, Transform target = null)
        {
            settings = newSettings;
            oceanMaterial = material;
            followTarget = target;
            ApplySettings();
        }

        private void ApplySettings()
        {
            if (meshRenderer == null)
                meshRenderer = GetComponent<MeshRenderer>();
            if (oceanMaterial != null && meshRenderer.sharedMaterial != oceanMaterial)
                meshRenderer.sharedMaterial = oceanMaterial;
            if (settings == null || meshRenderer == null)
                return;

            properties ??= new MaterialPropertyBlock();
            properties.Clear();
            properties.SetColor(ShallowColorId, settings.shallowColor);
            properties.SetColor(DeepColorId, settings.deepColor);
            properties.SetColor(FoamColorId, settings.foamColor);
            properties.SetVector(SurfaceParamsId, new Vector4(settings.opacity, settings.smoothness, settings.reflectionStrength, settings.waterLevel));
            properties.SetVector(FoamParamsId, new Vector4(settings.intersectionFoamDistance, settings.crestFoamStrength, settings.crestFoamThreshold, 0f));
            properties.SetVector(DetailParamsId, new Vector4(settings.detailNormalStrength, settings.detailScale, settings.detailSpeed, 0f));
            properties.SetFloat(WaveTimeId, WaveTime);

            for (int i = 0; i < OceanWaveMath.ShaderWaveCount; i++)
            {
                OceanSettings.Wave wave = settings.GetWave(i);
                Vector2 direction = wave.direction.sqrMagnitude > 0.0001f ? wave.direction.normalized : Vector2.right;
                float amplitude = wave.amplitude * settings.waveHeightMultiplier;
                float frequency = (Mathf.PI * 2f / Mathf.Max(0.1f, wave.wavelength)) * settings.waveFrequencyMultiplier;
                float speed = wave.speed * settings.waveSpeedMultiplier;
                properties.SetVector(WaveIds[i], new Vector4(direction.x, direction.y, amplitude, frequency));
                properties.SetFloat(SpeedIds[i], speed);
            }

            meshRenderer.SetPropertyBlock(properties);
        }

        // Keep a regular, snap-aligned patch around the player. Expand only the outer
        // rings so nearby waves stay aligned with the height sampler as the grid moves.
        private float GridOffset(float coordinate)
        {
            float outer = Mathf.Max(0f, Mathf.Abs(coordinate) * 2f - 1f);
            float step = followSnap / Mathf.Ceil(followSnap / 0.35f);
            float innerSpan = Mathf.Min(oceanExtent, (gridResolution - 1) * step * 0.5f);
            return coordinate * innerSpan + Mathf.Sign(coordinate) *
                Mathf.Pow(outer, distanceExponent) * (oceanExtent - innerSpan);
        }

        private void BuildMesh()
        {
            MeshFilter filter = GetComponent<MeshFilter>();
            if (generatedMesh != null)
            {
                if (Application.isPlaying)
                    Destroy(generatedMesh);
                else
                    DestroyImmediate(generatedMesh);
            }

            int resolution = gridResolution;
            Vector3[] vertices = new Vector3[resolution * resolution];
            Vector2[] uv = new Vector2[vertices.Length];
            int[] triangles = new int[(resolution - 1) * (resolution - 1) * 6];
            int v = 0;
            for (int z = 0; z < resolution; z++)
            {
                float nz = z / (float)(resolution - 1) * 2f - 1f;
                float pz = GridOffset(nz);
                for (int x = 0; x < resolution; x++, v++)
                {
                    float nx = x / (float)(resolution - 1) * 2f - 1f;
                    float px = GridOffset(nx);
                    vertices[v] = new Vector3(px, 0f, pz);
                    uv[v] = new Vector2(x / (float)(resolution - 1), z / (float)(resolution - 1));
                }
            }

            int t = 0;
            for (int z = 0; z < resolution - 1; z++)
            {
                for (int x = 0; x < resolution - 1; x++)
                {
                    int a = z * resolution + x;
                    int b = a + 1;
                    int c = a + resolution;
                    int d = c + 1;
                    triangles[t++] = a; triangles[t++] = c; triangles[t++] = b;
                    triangles[t++] = b; triangles[t++] = c; triangles[t++] = d;
                }
            }

            generatedMesh = new Mesh { name = "Runtime Ocean Grid" };
            generatedMesh.hideFlags = HideFlags.DontSave;
            generatedMesh.indexFormat = vertices.Length > 65535
                ? UnityEngine.Rendering.IndexFormat.UInt32
                : UnityEngine.Rendering.IndexFormat.UInt16;
            generatedMesh.vertices = vertices;
            generatedMesh.uv = uv;
            generatedMesh.triangles = triangles;
            generatedMesh.bounds = new Bounds(Vector3.zero, new Vector3(oceanExtent * 2f, 40f, oceanExtent * 2f));
            filter.sharedMesh = generatedMesh;
        }
    }
}

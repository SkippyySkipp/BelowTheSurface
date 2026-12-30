using UnityEngine;
using Unity.Scripting.LifecycleManagement;

namespace BelowTheSurface.Ocean
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    [NoAutoStaticsCleanup]
    public sealed partial class OceanRenderer : MonoBehaviour
    {
        private static readonly int ShallowColorId = Shader.PropertyToID("_ShallowColor");
        private static readonly int DeepColorId = Shader.PropertyToID("_DeepColor");
        private static readonly int FoamColorId = Shader.PropertyToID("_FoamColor");
        private static readonly int SurfaceParamsId = Shader.PropertyToID("_SurfaceParams");
        private static readonly int FoamParamsId = Shader.PropertyToID("_FoamParams");
        private static readonly int DetailParamsId = Shader.PropertyToID("_DetailParams");
        private static readonly int WavesId = Shader.PropertyToID("_WaveShape");
        private static readonly int MotionId = Shader.PropertyToID("_WaveMotion");
        private static readonly int WaveTimeId = Shader.PropertyToID("_OceanTime");

        [field: NoAutoStaticsCleanup]
        public static OceanRenderer Active { get; private set; }

        [SerializeField] private OceanSettings settings;
        [SerializeField] private Material oceanMaterial;
        [SerializeField, Min(33)] private int gridResolution = 129;
        [SerializeField, Range(193, 385)] private int highResolution = 321;
        [SerializeField, Min(100f)] private float oceanExtent = 2400f;
        [SerializeField, Range(1.2f, 4f)] private float distanceExponent = 2.15f;
        [SerializeField, Min(1f)] private float followSnap = 8f;
        [SerializeField] private Transform followTarget;

        private Mesh generatedMesh;
        private bool highDetail;
        // Local visibility only. Simulation, seed and floor sampling never depend on the preset.
        internal static int SceneryQuality => Player.DiveDisplay.Active ? Player.DiveDisplay.Active.GraphicsQuality : 2;
        private static bool UseHighDetail => Player.DiveDisplay.Active != null && Player.DiveDisplay.Active.HighOcean;
        private MeshRenderer meshRenderer;
        private MaterialPropertyBlock properties;
        private Texture2D foamTexture;
        private Texture2D lunarSeal;
        private readonly OceanWaveMath.GerstnerWave[] waves = new OceanWaveMath.GerstnerWave[OceanWaveMath.ShaderWaveCount];
        private readonly Vector4[] shapes = new Vector4[OceanWaveMath.ShaderWaveCount];
        private readonly Vector4[] motion = new Vector4[OceanWaveMath.ShaderWaveCount];
        private OceanBreakers breakers;
        internal Boats.BoatPrefab Vessel, OtherVessel, ThirdVessel, FourthVessel, FifthVessel, SixthVessel;
        internal Vector4 PierRow;

        internal Vector4 BuoyImpact;
        public OceanSettings Settings => settings;
        public float NetworkTimeOffset { get; set; }
        public float WaveTime => Time.time + NetworkTimeOffset;

        [Header("Weather (gameplay only)")]
        [SerializeField, Min(1)] private float calmSeconds = 300;
        [SerializeField, Min(15)] private float galeSeconds = 90;
        [SerializeField, Range(1, 4)] private float stormWaveScale = 2.65f;
        internal float WeatherStart;
        internal float StormStrength = 1;
        // The loading scene owns these fields. Never select them in a voyage.
        internal PelagicClimate TitleClimate;
        internal float TitleStorm;
        internal void SetTitleAtmosphere(float fog,bool crimson,float storm,byte front)
        {
            if(gameObject.scene.name!="LoadingScreen")return;
            TitleClimate=new PelagicClimate(fog,crimson);
            TitleStorm=Mathf.Clamp01(storm);
            Front=front;
        }
        // Solar time is separate from waves, weather and the network simulation clock.
        internal float SolarOffset;
        internal bool SolarFrozen;
        internal float SolarSeconds => SolarOffset + (SolarFrozen ? 0 : WaveTime);
        internal void FreezeSun(bool freeze)
        {
            float current = SolarSeconds;
            SolarFrozen = freeze;
            SolarOffset = current - (freeze ? 0 : WaveTime);
        }
        internal void SetGale(bool start)
        {
            // Shift the replicated clock so the ordinary weather cycle takes over.
            WeatherStart = WaveTime - (start ? calmSeconds + Mathf.Min(15, galeSeconds * .3f) : 0);
        }
        AbyssGarden garden;
        PassingFleet traders;
        private bool gameplay;
        int floorSeed;
        internal int FloorSeed
        {
            get=>floorSeed;
            set { if(floorSeed!=value)TrimLand(true); floorSeed=value; }
        }
        internal readonly Seafloor.DiscoveryMap Discoveries = new();
        internal BiomeCatalog Biomes { get; private set; }
        internal bool HasFloor => gameplay && settings && Biomes;
        private Seafloor floor;
        internal bool UnderArch(Vector3 eye)=>floor && floor.UnderArch(eye);
        internal static float Storm => Active ? Active.gameplay ? Mathf.Clamp01(Active.Intensity * Active.StormStrength) : Active.gameObject.scene.name=="LoadingScreen" ? Active.TitleStorm : 0 : 0;
        internal void CompetitionWeather(int cadence)
        {
            calmSeconds*=cadence==1?2:cadence==2?.5f:1;
        }
        internal float GaleCountdown => calmSeconds - Mathf.Repeat(WaveTime - WeatherStart, calmSeconds + galeSeconds);
        internal static bool Gale => Active && Active.gameplay && Active.Intensity >= .5f;
        private float Intensity
        {
            get
            {
                float phase = Mathf.Repeat(WaveTime - WeatherStart, calmSeconds + galeSeconds) - calmSeconds;
                float ramp = Mathf.Min(15, galeSeconds * .3f);
                return Mathf.SmoothStep(0, 1, Mathf.Clamp01(Mathf.Min(phase, galeSeconds - phase) / ramp));
            }
        }
        internal static float WaveScale => Active ? Mathf.Lerp(1, Active.stormWaveScale, Storm * Active.WaveForce) : 1;

        private void Start()
        {
            // Menu time and previous voyages must not advance a new ocean.
            // Joining clients receive the host's solar offset in the world state.
            if (gameplay) SolarOffset = -WaveTime;
        }

        private void OnEnable()
        {
            Active = this;
            gameplay = gameObject.scene.name == "OceanTest";
            WeatherStart = Time.time;
            if (gameplay) Biomes = BiomeCatalog.Current;
            if (HasFloor)
            {
                FloorSeed = settings.seabedSeed;
#if UNITY_EDITOR || !UNITY_SERVER
                lunarSeal = Resources.Load<Texture2D>("LunarSeal");
                Shader.SetGlobalTexture("_LunarSeal", lunarSeal);
                if (!floor) floor = gameObject.AddComponent<Seafloor>();
                floor.enabled = true;
#endif
            }
#if UNITY_EDITOR || !UNITY_SERVER
            meshRenderer = GetComponent<MeshRenderer>();
            foamTexture = Resources.Load<Texture2D>("BreakerFoam");
            properties = new MaterialPropertyBlock();
            BuildMesh();
            ApplySettings();
#endif
        }

        private void OnDisable()
        {
            TrimLand(true);
            if (lunarSeal && Shader.GetGlobalTexture("_LunarSeal") == lunarSeal)
                Shader.SetGlobalTexture("_LunarSeal", null);
            lunarSeal = null;
            Shader.SetGlobalVector(SkyWeather,Vector4.zero);
            DeckWeather=Vector4.zero;
            ReleaseRailIce();
            Shader.SetGlobalVector(BoatWeather,Vector4.zero);
            Shader.SetGlobalFloat(Spring,0);
            iceWake?.Dispose();iceWake=null;
            garden?.Dispose();garden=null;
            traders?.Dispose();traders=null;
            breakers?.Dispose();
            breakers = null;
            if (floor) floor.enabled = false;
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
            if (highDetail != UseHighDetail)
                BuildMesh();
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

            TrimLand(false);
            PublishClimate();
            if(HasFloor && followTarget)
            {
                var eye=followTarget.position;
                if(eye.y<settings.waterLevel-32)
                {
                    garden??=new AbyssGarden();
                    garden.Draw(this,eye);
                }
                if(eye.y>settings.waterLevel-11)
                {
                    traders??=new PassingFleet();
                    traders.Draw(this,eye,calmSeconds+galeSeconds,calmSeconds);
                }
            }
            ApplySettings();
            if (settings && Storm > .1f && followTarget)
            {
                breakers ??= new OceanBreakers(foamTexture);
                breakers.Update(this, followTarget.position, waves, SceneryQuality);
            }
            else breakers?.Clear();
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
            properties.SetVector("_BTS_Lead",LeadUniform);
            iceWake?.Bind(properties,iceRefreezeSeconds);
            if (iceWake != null && followTarget) iceWake.imprints.Bind(properties, followTarget.position, WaveTime);
            if (foamTexture) properties.SetTexture("_BreakerFoam", foamTexture);
            if (Vessel) properties.SetMatrix("_CockpitWorldToLocal", Vessel.WaterToHull);
            properties.SetVector("_FleetHull", Vessel ? Vessel.OceanFootprint : Vector4.zero);
            properties.SetVector("_PierRow", PierRow);
            if (OtherVessel)
            {
                properties.SetMatrix("_OtherWorldToLocal", OtherVessel.WaterToHull);
                properties.SetVector("_OtherHull", OtherVessel.OceanFootprint);
                properties.SetFloat("_TwoVessels", SixthVessel ? 5 : FifthVessel ? 4 : FourthVessel ? 3 : ThirdVessel ? 2 : 1);
            }
            else properties.SetFloat("_TwoVessels",0);
            if(ThirdVessel)
            {
                properties.SetMatrix("_ThirdWorldToLocal",ThirdVessel.WaterToHull);
                properties.SetVector("_ThirdHull",ThirdVessel.OceanFootprint);
            }
            if(FourthVessel)
            {
                properties.SetMatrix("_FourthWorldToLocal",FourthVessel.WaterToHull);
                properties.SetVector("_FourthHull",FourthVessel.OceanFootprint);
            }
            if(FifthVessel)
            {
                properties.SetMatrix("_FifthWorldToLocal",FifthVessel.WaterToHull);
                properties.SetVector("_FifthHull",FifthVessel.OceanFootprint);
            }
            if(SixthVessel)
            {
                properties.SetMatrix("_SixthWorldToLocal",SixthVessel.WaterToHull);
                properties.SetVector("_SixthHull",SixthVessel.OceanFootprint);
            }
            properties.SetVector("_BuoyImpact", BuoyImpact);
            BindSurface(settings, properties, highDetail, WaveTime, Storm, waves, shapes, motion);
            meshRenderer.SetPropertyBlock(properties);
        }

        // The live sea and the cutscene camera use identical wave uniforms and grid topology.
        internal static void BindSurface(OceanSettings settings, MaterialPropertyBlock properties,
            bool highDetail, float clock, float storm, OceanWaveMath.GerstnerWave[] waves,
            Vector4[] shapes, Vector4[] motion, float? strength = null)
        {
            properties.SetColor(ShallowColorId, settings.shallowColor);
            properties.SetColor(DeepColorId, settings.deepColor);
            properties.SetColor(FoamColorId, settings.foamColor);
            properties.SetVector(SurfaceParamsId, new Vector4(settings.opacity, settings.smoothness, settings.reflectionStrength, settings.waterLevel));
            properties.SetVector(FoamParamsId, new Vector4(settings.intersectionFoamDistance, settings.crestFoamStrength, settings.crestFoamThreshold, storm));
            properties.SetVector(DetailParamsId, new Vector4(settings.detailNormalStrength, settings.detailScale, settings.detailSpeed, highDetail ? 1f : 0f));
            properties.SetFloat(WaveTimeId, clock);

            int count = OceanWaveMath.Prepare(settings, clock, waves, strength);
            Vector2 wind = count > 0 ? waves[0].direction : Vector2.right;
            for (int i = 0; i < OceanWaveMath.ShaderWaveCount; i++)
            {
                if (i >= count) waves[i] = default;
                var wave = waves[i];
                shapes[i] = new Vector4(wave.direction.x, wave.direction.y, wave.amplitude, wave.frequency);
                // Reconstruct earlier compression in the shader without sampling a
                // history texture. Broken foam drifts downwind more slowly than the crest.
                float lag = (wave.speed - .55f * wave.frequency * Vector2.Dot(wind, wave.direction)) * .38f;
                motion[i] = new Vector4(wave.phase, wave.horizontal, Mathf.Cos(lag), Mathf.Sin(lag));
            }
            properties.SetVectorArray(WavesId, shapes);
            properties.SetVectorArray(MotionId, motion);
        }

        // Keep a regular, snap-aligned patch around the player. Expand only the outer
        // rings so nearby waves stay aligned with the height sampler as the grid moves.
        private static float GridOffset(int index, int radius, float followSnap, bool highDetail, float distanceExponent, float oceanExtent)
        {
            float step = followSnap / Mathf.Ceil(followSnap / (highDetail ? 0.25f : 0.35f));
            int inner = Mathf.Min(32, radius / 4);
            float u = Mathf.Max(0, Mathf.Abs(index) - inner) / (float)(radius - inner);
            // Start with zero extra slope at the join, then expand toward the far clip.
            float k = 7f + distanceExponent;
            float expansion = (Mathf.Exp(k * u) - 1f - k * u) / (Mathf.Exp(k) - 1f - k);
            return index * step + Mathf.Sign(index) * expansion * (oceanExtent - radius * step);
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

            highDetail = UseHighDetail;
            int resolution = highDetail ? Mathf.Max(gridResolution, highResolution | 1) : gridResolution;
            generatedMesh = SurfaceMesh(resolution, highDetail, followSnap, distanceExponent, oceanExtent);
            filter.sharedMesh = generatedMesh;
        }

        internal static Mesh SurfaceMesh(int resolution, bool highDetail, float followSnap, float distanceExponent, float oceanExtent)
        {
            int radius = resolution / 2;
            var offsets = new float[resolution];
            var spacing = new float[resolution];
            for (int i = 0; i < resolution; i++)
                offsets[i] = GridOffset(i - radius, radius, followSnap, highDetail, distanceExponent, oceanExtent);
            for (int i = 0; i < resolution; i++)
                spacing[i] = Mathf.Max(offsets[i] - offsets[Mathf.Max(i - 1, 0)],
                    offsets[Mathf.Min(i + 1, resolution - 1)] - offsets[i]);
            Vector3[] vertices = new Vector3[resolution * resolution];
            Vector2[] uv = new Vector2[vertices.Length];
            int[] triangles = new int[(resolution - 1) * (resolution - 1) * 6];
            int v = 0;
            for (int z = 0; z < resolution; z++)
            {
                for (int x = 0; x < resolution; x++, v++)
                {
                    vertices[v] = new Vector3(offsets[x], 0f, offsets[z]);
                    uv[v] = new Vector2(spacing[x], spacing[z]);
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

            var generatedMesh = new Mesh { name = "Runtime Ocean Grid" };
            generatedMesh.hideFlags = HideFlags.DontSave;
            generatedMesh.indexFormat = vertices.Length > 65535
                ? UnityEngine.Rendering.IndexFormat.UInt32
                : UnityEngine.Rendering.IndexFormat.UInt16;
            generatedMesh.vertices = vertices;
            generatedMesh.uv = uv;
            generatedMesh.triangles = triangles;
            generatedMesh.bounds = new Bounds(Vector3.zero, new Vector3(oceanExtent * 2f, 40f, oceanExtent * 2f));
            return generatedMesh;
        }
    }
}

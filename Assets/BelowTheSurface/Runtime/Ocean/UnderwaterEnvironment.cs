using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Ocean
{
    [DisallowMultipleComponent]
    public sealed class UnderwaterEnvironment : MonoBehaviour
    {
        [SerializeField] private OceanSettings settings;
        [SerializeField] private Transform viewer;
        [SerializeField] private Light sun;
        [SerializeField] private Light causticLight;
        [SerializeField] private float causticRotationSpeed = 7f;

        [SerializeField] private Material underwaterSky;
        [SerializeField] private ParticleSystem marineSnow;
        [SerializeField, Range(0, .25f)] private float maximumFog = .105f;
        private Material surfaceSky;
        private UnityEngine.Rendering.AmbientMode initialAmbientMode;
        private bool wasUnderwater;
        private bool initialFog;
        private FogMode initialFogMode;
        private Color initialFogColor;
        private float initialFogDensity;
        private Color initialAmbient;
        private Color initialSunColor;
        private float initialSunIntensity;

        [Header("Day and night (OceanTest)")]
        [SerializeField, Min(.1f)] private float dayMinutes = 20;
        [SerializeField, Range(0, 24)] private float startHour = 9;
        private Material cycleSky, originalSky;
        private float exposure, ambientIntensity;
        private Quaternion sunRotation;
        private bool cycle;

        private void OnEnable()
        {
            cycle = gameObject.scene.name == "OceanTest" && sun;
            if (!cycle) return;
            sunRotation = sun.transform.rotation;
            ambientIntensity = RenderSettings.ambientIntensity;
            originalSky = RenderSettings.skybox;
            if (originalSky && originalSky.HasProperty("_Exposure"))
            {
                cycleSky = new Material(originalSky);
                exposure = cycleSky.GetFloat("_Exposure");
                RenderSettings.skybox = cycleSky;
            }
        }

        private void UpdateDay(float seconds, bool submerged, float depth, int quality)
        {
            float angle = Mathf.Repeat(startHour / 24f + seconds / (60f * Mathf.Max(.1f, dayMinutes)), 1f) * 360 - 90;
            float altitude = Mathf.Sin(angle * Mathf.Deg2Rad);
            float light = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.12f, .45f, altitude));
            float brightness = Mathf.Lerp(.12f, 1, light) * Mathf.Lerp(1, .38f, OceanRenderer.Storm);
            sun.transform.rotation = Quaternion.Euler(angle < 0 || angle > 180 ? angle + 180 : angle, sunRotation.eulerAngles.y, 0);
            if (!submerged)
            {
                Color dusk = Color.Lerp(new Color(.42f,.59f,1), new Color(1,.52f,.27f),
                    Mathf.InverseLerp(-.12f, .04f, altitude));
                sun.color = Color.Lerp(dusk, initialSunColor, Mathf.InverseLerp(.04f, .48f, altitude));
                sun.intensity = initialSunIntensity * brightness;
            }
            else
            {
                float visibility = Mathf.Lerp(.23f, 1, brightness);
                Shader.SetGlobalFloat(DiveLight, visibility);
                RenderSettings.fogColor *= Mathf.Sqrt(visibility);
                UpdateDive(seconds, depth, brightness, altitude, quality);
                sun.intensity *= brightness;
                RenderSettings.ambientLight *= brightness;
                if (causticLight) causticLight.intensity *= brightness;
            }
            RenderSettings.ambientIntensity = ambientIntensity * brightness;
            if (cycleSky) cycleSky.SetFloat("_Exposure", exposure * brightness);
        }

        private void Awake()
        {
            initialAmbientMode = RenderSettings.ambientMode;
            initialFog = RenderSettings.fog;
            initialFogMode = RenderSettings.fogMode;
            initialFogColor = RenderSettings.fogColor;
            initialFogDensity = RenderSettings.fogDensity;
            initialAmbient = RenderSettings.ambientLight;
            if (sun != null)
            {
                initialSunColor = sun.color;
                initialSunIntensity = sun.intensity;
            }
        }

        private GameObject clouds;
        private ParticleSystem rain;
        private Material cloudMaterial, rainMaterial;

        [Header("Underwater scattering")]
        [SerializeField, Range(0, 1)] private float shaftStrength = .74f;
        [SerializeField, Range(0, 2)] private float planktonDensity = 1;
        private Material shafts;
        private bool snowConfigured;
        private Camera diveCamera;
        private static readonly int DiveSun = Shader.PropertyToID("_DiveSun");
        private static readonly int DiveLight = Shader.PropertyToID("_BTS_DiveLight");
        private static readonly int DiveTime = Shader.PropertyToID("_DiveTime");

        private void PrepareDive()
        {
            if (!shafts && viewer.TryGetComponent(out diveCamera))
            {
                var shader = Resources.Load<Shader>("SunShafts");
                if (shader && shader.isSupported) shafts = new Material(shader);
            }
            if (!marineSnow || snowConfigured) return;
            snowConfigured = true;
            marineSnow.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = marineSnow.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1400;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.018f, .105f);
            main.startSize = new ParticleSystem.MinMaxCurve(.018f, .068f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(.38f,.87f,1,.47f), new Color(1,.97f,.75f,.93f));
            var shape = marineSnow.shape;
            shape.radius = 8f;
            var velocity = marineSnow.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = .065f;
            velocity.y = -.042f;
            velocity.z = .026f;
            var noise = marineSnow.noise;
            noise.enabled = true;
            noise.quality = ParticleSystemNoiseQuality.Low;
            noise.strength = .14f;
            noise.frequency = .38f;
            noise.scrollSpeed = .12f;
            var fade = marineSnow.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .12f),
                        new GradientAlphaKey(1, .7f), new GradientAlphaKey(0, 1) });
            fade.color = gradient;
        }

        private void UpdateDive(float seconds, float depth, float brightness, float altitude, int quality)
        {
            if (!wasUnderwater) PrepareDive();
            Vector3 direction = sun ? -sun.transform.forward : Vector3.up;
            // Refraction compresses the sky into a cone above the swimmer.
            direction.x *= .75f;
            direction.z *= .75f;
            direction.y = Mathf.Sqrt(1 - direction.x*direction.x - direction.z*direction.z);
            float amount = (sun ? shaftStrength : 0f) * Mathf.Exp(-depth * .046f) * Mathf.InverseLerp(68, 32, depth) * brightness *
                Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.04f,.27f, altitude)) *
                Mathf.InverseLerp(.06f, 1.3f, depth);
            Shader.SetGlobalVector(DiveSun, new Vector4(direction.x, direction.y, direction.z, amount));
            if (shafts && diveCamera && amount > .009f)
            {
                shafts.SetFloat(DiveTime, seconds);
                var draw = new RenderParams(shafts)
                {
                    camera = diveCamera,
                    worldBounds = new Bounds(viewer.position, Vector3.one * 10),
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = false
                };
                Graphics.RenderPrimitives(draw, MeshTopology.Triangles, 3);
            }
            if (marineSnow)
            {
                marineSnow.transform.position = viewer.position + viewer.forward * 1.6f;
                var emission = marineSnow.emission;
                emission.rateOverTime = planktonDensity * (quality == 0 ? 102 : 256);
                if (!marineSnow.isPlaying && planktonDensity > 0)
                {
                    // Seed the water immediately on entry without simulating several seconds of noise.
                    marineSnow.Emit(quality == 0 ? 100 : 240);
                    marineSnow.Play();
                }
            }
        }

        private void UpdateGale(float time, bool submerged)
        {
            float strength = OceanRenderer.Storm;
            if (submerged || strength <= .01f || Application.isBatchMode)
            {
                if (clouds && clouds.activeSelf) clouds.SetActive(false);
                return;
            }
            if (!clouds)
            {
                var shader = Resources.Load<Shader>("GreenGale");
                if (!shader) return;
                cloudMaterial = new Material(shader) { renderQueue = 2950 };
                rainMaterial = new Material(shader) { renderQueue = 3010 };
                rainMaterial.SetFloat("_Rain", 1);
                clouds = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                clouds.name = "Green Gale clouds";
                clouds.GetComponent<Collider>().enabled = false;
                Destroy(clouds.GetComponent<Collider>());
                clouds.transform.localScale = Vector3.one * 300;
                var dome = clouds.GetComponent<MeshRenderer>();
                dome.sharedMaterial = cloudMaterial;
                dome.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var drops = new GameObject("Green Gale rain");
                drops.transform.SetParent(clouds.transform, false);
                drops.transform.localScale = Vector3.one / 300;
                drops.transform.localPosition = new Vector3(-2, 7, 0) / 300;
                rain = drops.AddComponent<ParticleSystem>();
                rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = rain.main;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.scalingMode = ParticleSystemScalingMode.Shape;
                main.maxParticles = 900;
                main.startLifetime = .75f;
                main.startSpeed = 0;
                main.startSize = new ParticleSystem.MinMaxCurve(.018f, .045f);
                var shape = rain.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(18, .5f, 18);
                var velocity = rain.velocityOverLifetime;
                velocity.enabled = true;
                velocity.space = ParticleSystemSimulationSpace.World;
                velocity.x = 4;
                velocity.y = -17;
                velocity.z = 1;
                var emission = rain.emission;
                emission.rateOverTime = 1100;
                var streaks = rain.GetComponent<ParticleSystemRenderer>();
                streaks.sharedMaterial = rainMaterial;
                streaks.renderMode = ParticleSystemRenderMode.Stretch;
                streaks.velocityScale = .027f;
                streaks.lengthScale = 2;
                streaks.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            clouds.transform.position = viewer.position;
            if (!clouds.activeSelf) clouds.SetActive(true);
            if (!rain.isPlaying) rain.Play();
            cloudMaterial.SetFloat("_GaleTime", time);
            cloudMaterial.SetFloat("_GaleStrength", strength);
            rainMaterial.SetFloat("_GaleStrength", strength);
        }

        private void LateUpdate()
        {
            if (viewer == null && Camera.main != null)
                viewer = Camera.main.transform;
            if (settings == null || viewer == null)
                return;

            var ocean = OceanRenderer.Active;
            float waveTime = ocean && ocean.Settings == settings ? ocean.WaveTime : Time.time;
            WaterSample sample = OceanWaveMath.Sample(settings, viewer.position, waveTime);
            float depth = sample.height - viewer.position.y;
            bool underwater = depth > 0.05f;

            if (underwater)
            {
                float depth01 = Mathf.Clamp01(depth / settings.fullDepth);
                // The regular sky ignores fog, so swap it only when crossing the surface.
                if (!wasUnderwater)
                {
                    surfaceSky = RenderSettings.skybox;
                    if (underwaterSky != null) RenderSettings.skybox = underwaterSky;
                }
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = Color.Lerp(settings.shallowFogColor, settings.deepFogColor, depth01);
                // Cap extinction so nearby creatures remain visible on deep dives.
                RenderSettings.fogDensity = Mathf.Min(maximumFog, settings.fogDensityAtSurface + depth * settings.fogDensityPerMeter);
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = Color.Lerp(settings.underwaterAmbient, settings.deepFogColor, depth01);
                if (sun != null)
                {
                    sun.color = Color.Lerp(new Color(0.45f, 0.82f, 0.88f), new Color(0.08f, 0.24f, 0.33f), depth01);
                    sun.intensity = Mathf.Lerp(initialSunIntensity * 0.65f, initialSunIntensity * 0.08f, depth01);
                }
            }
            else if (wasUnderwater)
            {
                RestoreSurfaceLighting();
            }

            if (causticLight != null)
            {
                causticLight.enabled = underwater || depth > -18f;
                causticLight.transform.Rotate(Vector3.forward, causticRotationSpeed * Time.deltaTime, Space.Self);
                float nearSurface = Mathf.Clamp01(1f - Mathf.Max(0f, depth) / 35f);
                causticLight.intensity = 1.25f * nearSurface;
            }

            Shader.SetGlobalFloat("_BTS_Underwater", underwater ? 1f : 0f);
            Shader.SetGlobalFloat("_BTS_ViewerDepth", Mathf.Max(0f, depth));
            var display = Player.DiveDisplay.Active;
            int quality = display ? display.GraphicsQuality : 2;
            if (cycle)
            {
                UpdateDay(waveTime, underwater, depth, quality);
                UpdateGale(waveTime, underwater);
            }
            else if (underwater)
            {
                Shader.SetGlobalFloat(DiveLight, 1f);
                float altitude = sun ? -sun.transform.forward.y : 0f;
                UpdateDive(waveTime, depth, 1f, altitude, quality);
            }
            wasUnderwater = underwater;
        }

        private void OnDisable()
        {
            if (shafts) Destroy(shafts);
            if (clouds) Destroy(clouds);
            if (cloudMaterial) Destroy(cloudMaterial);
            if (rainMaterial) Destroy(rainMaterial);
            if (wasUnderwater) RestoreSurfaceLighting();
            if (cycle)
            {
                if (sun)
                {
                    sun.transform.rotation = sunRotation;
                    sun.color = initialSunColor;
                    sun.intensity = initialSunIntensity;
                }
                RenderSettings.ambientIntensity = ambientIntensity;
                if (cycleSky)
                {
                    RenderSettings.skybox = originalSky;
                    Destroy(cycleSky);
                }
            }
            wasUnderwater = false;
            Shader.SetGlobalFloat("_BTS_Underwater", 0f);
            Shader.SetGlobalFloat("_BTS_ViewerDepth", 0f);
        }

        public void Configure(OceanSettings newSettings, Transform newViewer, Light newSun, Light newCausticLight)
        {
            settings = newSettings;
            viewer = newViewer;
            sun = newSun;
            causticLight = newCausticLight;
        }

        private void RestoreSurfaceLighting()
        {
            Shader.SetGlobalVector(DiveSun, Vector4.zero);
            Shader.SetGlobalFloat(DiveLight, 0);
            if (marineSnow) marineSnow.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (RenderSettings.skybox == underwaterSky) RenderSettings.skybox = surfaceSky;
            RenderSettings.ambientMode = initialAmbientMode;
            RenderSettings.fog = initialFog;
            RenderSettings.fogMode = initialFogMode;
            RenderSettings.fogColor = initialFogColor;
            RenderSettings.fogDensity = initialFogDensity;
            RenderSettings.ambientLight = initialAmbient;
            if (sun != null)
            {
                sun.color = initialSunColor;
                sun.intensity = initialSunIntensity;
            }
        }
    }
}

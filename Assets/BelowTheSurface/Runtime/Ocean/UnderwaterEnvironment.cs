using UnityEngine;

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

        private void UpdateDay(float seconds, bool submerged)
        {
            float angle = Mathf.Repeat(startHour / 24f + seconds / (60f * Mathf.Max(.1f, dayMinutes)), 1f) * 360 - 90;
            float altitude = Mathf.Sin(angle * Mathf.Deg2Rad);
            float light = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.12f, .45f, altitude));
            float brightness = Mathf.Lerp(.12f, 1, light);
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
                if (marineSnow)
                {
                    var emission = marineSnow.emission;
                    emission.rateOverTime = Mathf.Lerp(6, 34, depth01);
                    marineSnow.transform.position = viewer.position;
                    if (!marineSnow.isPlaying) marineSnow.Play();
                }
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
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
            if (cycle) UpdateDay(waveTime, underwater);
            wasUnderwater = underwater;
        }

        private void OnDisable()
        {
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

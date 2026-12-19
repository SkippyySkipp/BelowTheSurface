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
            wasUnderwater = underwater;
        }

        private void OnDisable()
        {
            if (wasUnderwater) RestoreSurfaceLighting();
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

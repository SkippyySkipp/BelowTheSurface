using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace BelowTheSurface.Player
{
    // Own the runtime pipeline copy so changing quality never edits project assets.
    internal sealed partial class DiveDisplay : MonoBehaviour
    {
        internal static int SaveSlot { get; set; }
        internal static string SessionCode { get; set; }
        internal static string SessionError { get; set; }
        internal static string PendingBetaCode { get; set; }
        internal static string SlotKey(int slot) => "BelowTheSurface.Expedition.v1." + slot;
        private const string QualityKey = "BelowTheSurface.Display.Quality";
        private const string ShadowsKey = "BelowTheSurface.Display.Shadows";
        private static readonly string[] Presets = { "Low", "Medium", "High" };
        internal static DiveDisplay Active { get; private set; }
        private UniversalRenderPipelineAsset pipeline;
        private RenderPipelineAsset previous;
        private float shadowDistance;
        private int quality;
        internal bool HighOcean => quality == 2;
        private bool shadows, loading;
        private AsyncOperation operation;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (Application.isBatchMode || Active != null) return;
            new GameObject("Dive display").AddComponent<DiveDisplay>();
        }

        private void Awake()
        {
            Active = this;
            DontDestroyOnLoad(gameObject);
            previous = QualitySettings.renderPipeline;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset source)
            {
                pipeline = Instantiate(source);
                shadowDistance = source.shadowDistance;
                quality = Mathf.Clamp(PlayerPrefs.GetInt(QualityKey, 2), 0, 2);
                shadows = PlayerPrefs.GetInt(ShadowsKey, 1) != 0;
                Apply();
                QualitySettings.renderPipeline = pipeline;
            }
            SceneManager.sceneLoaded += OnLoaded;
        }

        private void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.path == "Assets/Scenes/SampleScene.unity" && mode == LoadSceneMode.Single)
                LoadDive();
        }

        internal void LoadDive()
        {
            if (!loading) StartCoroutine(Load());
        }

        private IEnumerator Load()
        {
            loading = true;
            yield return null;
            operation = SceneManager.LoadSceneAsync("OceanTest");
            yield return operation;
            yield return null;
            loading = false;
            operation = null;
        }

        internal void SettingsControls()
        {
            GUILayout.Label("Graphics");
            int selected = GUILayout.Toolbar(quality, Presets);
            bool selectedShadows = GUILayout.Toggle(shadows, "Shadows");
            if (selected == quality && selectedShadows == shadows) return;
            quality = selected;
            shadows = selectedShadows;
            Apply();
            PlayerPrefs.SetInt(QualityKey, quality);
            PlayerPrefs.SetInt(ShadowsKey, shadows ? 1 : 0);
            PlayerPrefs.Save();
        }

        private void Apply()
        {
            if (!pipeline) return;
            pipeline.renderScale = quality == 0 ? .7f : quality == 1 ? .85f : 1f;
            pipeline.shadowDistance = shadows ? Mathf.Min(shadowDistance, quality == 0 ? 18 : quality == 1 ? 32 : 60) : 0f;
        }

        private void OnGUI()
        {
            if (!loading) return;
            GUI.depth = -100;
            var old = GUI.color;
            GUI.color = new Color(.025f, .11f, .16f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;
            float progress = operation == null ? 0 : Mathf.Clamp01(operation.progress / .9f);
            var area = new Rect((Screen.width - 260) * .5f, Screen.height * .5f, 260, 30);
            GUI.Label(area, $"Loading ocean    {progress:P0}");
            area.y += 32;
            area.height = 3;
            area.width *= progress;
            GUI.DrawTexture(area, Texture2D.whiteTexture);
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            if (pipeline)
            {
                if (QualitySettings.renderPipeline == pipeline) QualitySettings.renderPipeline = previous;
                Destroy(pipeline);
            }
            Active = null;
        }
    }
}

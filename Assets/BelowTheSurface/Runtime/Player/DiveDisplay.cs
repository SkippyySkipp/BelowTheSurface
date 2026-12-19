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
        internal static BelowTheSurface.Multiplayer.DiveStream GuestConnection;

        internal static void Fill(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        internal static void Caption(Rect rect, string value, int size, Color color, bool bold = false)
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = TextAnchor.MiddleLeft,
                fontStyle = bold ? FontStyle.Bold : FontStyle.Normal, clipping = TextClipping.Clip };
            style.normal.textColor = color;
            GUI.Label(rect, value, style);
        }

        internal static readonly Color Ink = new Color32(9, 30, 43, 255);
        internal static readonly Color Mint = new Color32(126, 234, 206, 255);
        internal static bool ActionButton(Rect rect, string label, bool primary = false)
        {
            bool hover = GUI.enabled && rect.Contains(Event.current.mousePosition);
            Fill(rect, primary ? Mint : hover ? new Color32(49, 94, 103, 255) : new Color32(30, 62, 74, 255));
            Caption(new Rect(rect.x + 14, rect.y, rect.width - 20, rect.height), label, 16, primary ? Ink : Color.white, true);
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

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
        internal bool IsLoading => loading;
        private bool shadows, loading;
        private Scene menuScene;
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

        private void Start()
        {
            OpenTitleMenu(SceneManager.GetActiveScene());
        }

        private void OpenTitleMenu(Scene scene)
        {
            if (scene.name == "LoadingScreen" && menuScene != scene)
            {
                menuScene = scene;
                LanternWatchMenu.Open(scene);
            }
        }

        private void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single)
                OpenTitleMenu(scene);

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
            SetGraphics(selected, selectedShadows);
        }

        internal int GraphicsQuality => quality;
        internal bool GraphicsShadows => shadows;

        internal void SetGraphics(int selected, bool selectedShadows)
        {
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

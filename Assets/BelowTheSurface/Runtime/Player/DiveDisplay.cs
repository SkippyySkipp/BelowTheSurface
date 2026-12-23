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

        internal static string SessionCode { get; set; }
        internal static string SessionError { get; set; }
        internal static string PendingBetaCode { get; set; }
        internal static string SlotRoot(int slot) => "BelowTheSurface.Expedition.v1." + slot;
        internal static string SlotKey(int slot) => SlotRoot(slot) + PlayerPrefs.GetString(SlotRoot(slot) + ".generation", "");

        // The first three IDs shipped before modes. They can contain any saved mode.
        // Give new voyages permanent, non-overlapping IDs without moving old records.
        internal static readonly int[] WorldSlots = { 0,101,102, 111,112,113, 121,122,123, 131,132,133 };
        internal static bool HasWorld(int slot)
        {
            string key = SlotKey(slot);
            return PlayerPrefs.HasKey(key+".inventory.used") || PlayerPrefs.HasKey(key+".profile.steam.host") ||
                   PlayerPrefs.HasKey(key+".inventory.steam.host") || PlayerPrefs.HasKey(key+".profile.owner") ||
                   PlayerPrefs.HasKey(key+".worldId");
        }
        internal static int SavedMode(int slot) => PlayerPrefs.GetInt(SlotKey(slot)+".mode",0);
        internal static bool SupportsMode(int slot,int mode)
        {
            int index=System.Array.IndexOf(WorldSlots,slot);
            return index>=0 && mode>=0 && mode<=3 && (index<3 || index/3==mode);
        }
        internal static int SlotForMode(int mode,int row)
        {
            int original=WorldSlots[row];
            if(HasWorld(original) && SavedMode(original)==mode)return original;
            return WorldSlots[3*mode+row];
        }

        internal static void DeleteExpedition(int slot)
        {
            string key = SlotKey(slot);
            foreach (string suffix in new[] { ".inventory.used", ".profile.steam.host", ".inventory.steam.host",
                         ".inventory", ".inventory.cargo", ".inventory.count", ".inventory.value" })
                PlayerPrefs.DeleteKey(key + suffix);
            // Older saves have no guest index. Never allow their progress to reappear in a new expedition.
            PlayerPrefs.SetString(SlotRoot(slot) + ".generation", "." + System.Guid.NewGuid().ToString("N"));
            PlayerPrefs.Save();
        }
        private const string QualityKey = "BelowTheSurface.Display.Quality";
        private const string ShadowsKey = "BelowTheSurface.Display.Shadows";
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
            gameObject.AddComponent<DiveAudio>();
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

        GUIStyle loadFace;
        private void OnGUI()
        {
            if (!loading) return;
            GUI.depth = -100;
            var old = GUI.color;
            GUI.color = new Color(.025f, .11f, .16f,SceneManager.GetActiveScene()==menuScene ? .16f : 1);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;
            float progress = operation == null ? 0 : Mathf.Clamp01(operation.progress / .9f);
            Rect safe=Screen.safeArea;
            float unit=Mathf.Min(safe.width/1280,safe.height/720);
            var plate=new Rect(safe.center.x-155*unit,Screen.height-safe.yMin-104*unit,310*unit,64*unit);
            GUI.color=new Color(.025f,.09f,.14f,.9f);
            GUI.DrawTexture(plate,Texture2D.whiteTexture);
            loadFace??=new GUIStyle(GUI.skin.label) {
                alignment=TextAnchor.MiddleCenter,font=Resources.Load<Font>("FredokaOne-Regular") };
            loadFace.fontSize=Mathf.RoundToInt(unit*19);
            GUI.color=Color.white;
            GUI.Label(new Rect(plate.x,plate.y+2*unit,plate.width,39*unit),$"Loading ocean    {progress:P0}",loadFace);
            var track=new Rect(plate.x+18*unit,plate.y+45*unit,274*unit,4*unit);
            GUI.color=new Color(.14f,.27f,.32f);
            GUI.DrawTexture(track,Texture2D.whiteTexture);
            GUI.color=new Color(.44f,.92f,.86f);
            track.width*=progress;
            GUI.DrawTexture(track,Texture2D.whiteTexture);
            GUI.color=old;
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

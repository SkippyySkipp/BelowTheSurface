using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace BelowTheSurface.Player
{
    // Own the runtime pipeline copy so changing quality never edits project assets.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    internal sealed partial class DiveDisplay : MonoBehaviour
    {
        internal static int SaveSlot { get; set; }
        internal static BelowTheSurface.Multiplayer.DiveStream GuestConnection;

        internal static string SessionCode { get; set; }
        internal static string SessionError { get; set; }
        internal static string PendingBetaCode { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSessionState()
        {
            SaveSlot = 0;
            GuestConnection = null;
            SessionCode = null;
            SessionError = null;
            PendingBetaCode = null;
            Active = null;
        }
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
                   PlayerPrefs.HasKey(key+".worldId") || PlayerPrefs.HasKey(key+".origin") ||
                   PlayerPrefs.HasKey(key+".cloudRevision") || PlayerPrefs.HasKey(key+".mission") ||
                   PlayerPrefs.HasKey(key+".mission.signal") || PlayerPrefs.HasKey(key+".competition") ||
                   PlayerPrefs.HasKey(key+".competition.final") || PlayerPrefs.HasKey(key+".inventory.cargo") ||
                   PlayerPrefs.HasKey(key+".inventory.second.cargo");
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

        internal static bool OwnsExpedition(int slot,string account,string expectedKey)
        {
            return !string.IsNullOrWhiteSpace(account) && account!="0" && expectedKey==SlotKey(slot) &&
                PlayerPrefs.GetString(expectedKey+".profile.owner")==account;
        }

        internal static bool DeleteExpedition(int slot,string account,string key)
        {
            // Recheck the active user and generation at confirmation. A stale
            // dialog must never erase a replacement world, even for its owner.
            if(!OwnsExpedition(slot,account,key))return false;
            FieldAlbum.Clear(slot);
            Fieldbook.Clear(slot);
            foreach (string suffix in new[] { ".inventory.used", ".profile.steam.host", ".inventory.steam.host",
                         ".inventory", ".inventory.cargo", ".inventory.count", ".inventory.value" })
                PlayerPrefs.DeleteKey(key + suffix);
            // Older saves have no guest index. Never allow their progress to reappear in a new expedition.
            PlayerPrefs.SetString(SlotRoot(slot) + ".generation", "." + System.Guid.NewGuid().ToString("N"));
            PlayerPrefs.Save();
            return true;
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
        // Only presentation work is staggered behind the opaque loading panel.
        // Direct scene entry, dedicated servers and simulation never wait for it.
        int installStep;
        internal static bool BeforeReveal(int step) =>
            Active && Active.loading && Active.launch!=null && Active.installStep<step;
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
            RestoreMonitor();
            if(CanChangeWindowMode && PlayerPrefs.HasKey(WindowModePreference))
            {
                var saved=(FullScreenMode)PlayerPrefs.GetInt(WindowModePreference);
                if(ValidWindowMode(saved))restoreWindowMode=saved;
            }
            else if(CanChangeWindowMode && PlayerPrefs.HasKey(LegacyFullscreenPreference))
                restoreWindowMode=PlayerPrefs.GetInt(LegacyFullscreenPreference)!=0
                    ? FullScreenMode.FullScreenWindow:FullScreenMode.Windowed;
        }

        internal const string WindowModePreference="BTS.WindowMode";
        const string LegacyFullscreenPreference="BTS.Fullscreen";
        const string LastFullscreenModePreference="BTS.LastFullscreenMode";
        internal static bool CanChangeWindowMode=>CanMoveMonitor;
        static bool ValidWindowMode(FullScreenMode mode) =>
            mode is FullScreenMode.ExclusiveFullScreen or FullScreenMode.FullScreenWindow or FullScreenMode.Windowed;
        internal static string WindowModeName(FullScreenMode mode)=>mode switch
        {
            FullScreenMode.ExclusiveFullScreen=>"Fullscreen",
            FullScreenMode.Windowed=>"Windowed",
            _=>"Borderless Windowed"
        };
        static FullScreenMode NativeWindowMode=>ValidWindowMode(Screen.fullScreenMode)
            ?Screen.fullScreenMode:FullScreenMode.FullScreenWindow;
        FullScreenMode? requestedWindowMode,restoreWindowMode;
        FullScreenMode lastWindowMode;
        bool windowModeObserved;
        float windowModeDeadline;
        bool fallingBack;
        internal FullScreenMode WindowMode=>requestedWindowMode??NativeWindowMode;
        internal bool WindowModeChanging=>requestedWindowMode.HasValue;
        internal string WindowModeNotice {get;private set;}
        internal event System.Action WindowModeChanged;

        static void RememberWindowMode(FullScreenMode actual)
        {
            PlayerPrefs.SetInt(WindowModePreference,(int)actual);
            if(actual!=FullScreenMode.Windowed)PlayerPrefs.SetInt(LastFullscreenModePreference,(int)actual);
            PlayerPrefs.DeleteKey(LegacyFullscreenPreference);
            PlayerPrefs.Save();
        }
        static FullScreenMode LastFullscreenMode()
        {
            var saved=(FullScreenMode)PlayerPrefs.GetInt(LastFullscreenModePreference,(int)FullScreenMode.FullScreenWindow);
            return saved==FullScreenMode.ExclusiveFullScreen?saved:FullScreenMode.FullScreenWindow;
        }

        // The selector and F11 use the same real Windows player window. Never
        // force resolution or move the Editor. F11 toggles the last fullscreen
        // style versus Windowed; Alt+Enter remains tracked when Unity uses it.
        internal bool SetWindowMode(FullScreenMode desired)
        {
            if(!CanChangeWindowMode || !ValidWindowMode(desired) || MonitorMoving || WindowModeChanging)return false;
            restoreWindowMode=null;
            WindowModeNotice=null;
            fallingBack=false;
            if(NativeWindowMode==desired)
            {
                RememberWindowMode(desired);
                WindowModeChanged?.Invoke();
                return true;
            }
            if(!BeginWindowMode(desired))
            {
                if(desired==FullScreenMode.ExclusiveFullScreen && NativeWindowMode!=FullScreenMode.FullScreenWindow &&
                    BeginWindowMode(FullScreenMode.FullScreenWindow))
                {
                    fallingBack=true;
                    WindowModeNotice="Exclusive fullscreen unavailable. Trying borderless.";
                    WindowModeChanged?.Invoke();
                    return true;
                }
                WindowModeNotice="Could not change display mode.";
                RememberWindowMode(NativeWindowMode);
                WindowModeChanged?.Invoke();
                return false;
            }
            WindowModeChanged?.Invoke();
            return true;
        }
        bool BeginWindowMode(FullScreenMode desired)
        {
            requestedWindowMode=desired;
            windowModeDeadline=Time.unscaledTime+3f;
            try { Screen.fullScreenMode=desired;return true; }
            catch(System.Exception){requestedWindowMode=null;return false;}
        }
        void UpdateWindowMode()
        {
            if(!CanChangeWindowMode)return;
            var actual=NativeWindowMode;
            if(!windowModeObserved)
            {
                windowModeObserved=true;
                lastWindowMode=actual;
            }
            if(requestedWindowMode.HasValue &&
                (requestedWindowMode.Value==actual || Time.unscaledTime>=windowModeDeadline))
            {
                var desired=requestedWindowMode.Value;
                bool success=desired==actual;
                requestedWindowMode=null;
                lastWindowMode=actual;
                if(!success && desired==FullScreenMode.ExclusiveFullScreen &&
                    actual!=FullScreenMode.FullScreenWindow && BeginWindowMode(FullScreenMode.FullScreenWindow))
                {
                    fallingBack=true;
                    WindowModeNotice="Exclusive fullscreen unavailable. Trying borderless.";
                    WindowModeChanged?.Invoke();
                    return;
                }
                RememberWindowMode(actual);
                WindowModeNotice=success
                    ?fallingBack?"Exclusive fullscreen unavailable. Using Borderless Windowed.":null
                    :$"Selected mode unavailable. Using {WindowModeName(actual)}.";
                fallingBack=false;
                WindowModeChanged?.Invoke();
            }
            if(!WindowModeChanging && !MonitorMoving && !restoreWindowMode.HasValue && actual!=lastWindowMode)
            {
                lastWindowMode=actual;
                RememberWindowMode(actual);
                WindowModeNotice=null;
                WindowModeChanged?.Invoke();
            }
            if(restoreWindowMode.HasValue && !MonitorMoving && !WindowModeChanging)
            {
                var saved=restoreWindowMode.Value;
                restoreWindowMode=null;
                SetWindowMode(saved);
            }
            if(Application.isFocused && Keyboard.current?.f11Key.wasPressedThisFrame==true)
                SetWindowMode(WindowMode==FullScreenMode.Windowed?LastFullscreenMode():FullScreenMode.Windowed);
        }

        const string MonitorPreference="BTS.Monitor";
        // The native desktop API moves the single player window. Never try to
        // move the Editor itself or silently activate a second game display.
        internal static bool CanMoveMonitor =>
            !Application.isEditor && !Application.isBatchMode &&
            Application.platform==RuntimePlatform.WindowsPlayer;
        internal bool MonitorMoving { get; private set; }
        internal static List<DisplayInfo> Monitors()
        {
            var displays=new List<DisplayInfo>();
            if(CanMoveMonitor)
                try { Screen.GetDisplayLayout(displays); }
                catch(System.Exception) { displays.Clear(); }
            return displays;
        }
        static string MonitorIdentity(DisplayInfo display) => $"{display.name}|{display.width}x{display.height}";
        internal static int CurrentMonitor(List<DisplayInfo> displays)
        {
            if(!CanMoveMonitor || displays.Count==0)return -1;
            var current=Screen.mainWindowDisplayInfo;
            int exact=displays.FindIndex(d=>d.Equals(current));
            if(exact>=0)return exact;
            // A fullscreen move can change the reported resolution. Only use
            // the name fallback when it uniquely identifies a connected display.
            return displays.FindAll(d=>d.name==current.name).Count==1
                ? displays.FindIndex(d=>d.name==current.name) : -1;
        }
        void RestoreMonitor()
        {
            var wanted=PlayerPrefs.GetString(MonitorPreference,"");
            if(wanted.Length==0)return;
            var matches=Monitors().FindAll(d=>MonitorIdentity(d)==wanted);
            if(matches.Count==1)ChooseMonitor(matches[0],null);
        }
        internal bool ChooseMonitor(DisplayInfo target,System.Action<bool> completed)
        {
            var displays=Monitors();
            int index=displays.FindIndex(d=>d.Equals(target));
            if(MonitorMoving || WindowModeChanging || index<0)return false;
            if(CurrentMonitor(displays)==index)
            {
                RememberMonitor(displays,target);
                completed?.Invoke(true);
                return true;
            }
            StartCoroutine(MoveMonitor(target,completed));
            return true;
        }
        static void RememberMonitor(List<DisplayInfo> displays,DisplayInfo target)
        {
            var identity=MonitorIdentity(target);
            // Reordering identical monitors must not unexpectedly move the
            // next launch. Only restore a uniquely identifiable display.
            if(displays.FindAll(d=>MonitorIdentity(d)==identity).Count==1)
                PlayerPrefs.SetString(MonitorPreference,identity);
            else PlayerPrefs.DeleteKey(MonitorPreference);
            PlayerPrefs.Save();
        }
        IEnumerator MoveMonitor(DisplayInfo target,System.Action<bool> completed)
        {
            MonitorMoving=true;
            AsyncOperation movement=null;
            try
            {
                var position=new Vector2Int(target.workArea.xMin+Mathf.Max(0,(target.workArea.width-Screen.width)/2),
                    target.workArea.yMin+Mathf.Max(0,(target.workArea.height-Screen.height)/2));
                movement=Screen.MoveMainWindowTo(target,position);
            }
            catch(System.Exception) { }
            if(movement!=null)yield return movement;
            var displays=Monitors();
            int index=CurrentMonitor(displays);
            bool moved=movement!=null && index>=0 &&
                (displays[index].Equals(target) ||
                displays.FindAll(d=>d.name==target.name).Count==1 && displays[index].name==target.name);
            if(moved)RememberMonitor(displays,displays[index]);
            MonitorMoving=false;
            completed?.Invoke(moved);
        }

        private void OpenTitleMenu(Scene scene)
        {
            if (scene.name == "LoadingScreen" && menuScene != scene)
            {
                menuScene = scene;
                LanternWatchMenu.Open(scene);
                // These four catalogues are required on every voyage. Let Unity
                // deserialize their referenced assets while the player chooses
                // a slot, without running any profile, save or network logic.
                ReadAhead<Inventory.SuitCatalog>("Pressure/Suits");
                ReadAhead<Inventory.EquipmentCatalog>("ExpeditionGear");
                ReadAhead<Inventory.TackleCatalog>("Tackle");
                ReadAhead<Ocean.DiscoveryCatalog>("Discoveries/Atlas");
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

        // Hold completed reads across the scene swap. Normal Resources.Load
        // consumers still work for direct scene entry and dedicated servers.
        readonly List<Object> arriving = new();
        void ReadAhead<T>(string path) where T : Object
        {
            var request=Resources.LoadAsync<T>(path);
            request.completed+=_=>{
                if(this && (loading || SceneManager.GetActiveScene()==menuScene))
                {
                    var asset=request.asset;
                    if(asset)arriving.Add(asset);
                }
            };
        }

        private IEnumerator Load()
        {
            installStep=0;
            loading = true;
            ShowLaunch();
            yield return null;
            // Queue the shared seabed before the scene integration step. Leave
            // seed-specific coastlines and optional interiors demand-loaded.
            foreach(string kit in new[]{"Seafloor","Shoals","Abyss"})
            {
                ReadAhead<GameObject>(kit+"/Outer");
                ReadAhead<GameObject>(kit+"/Midwater");
                ReadAhead<Material>(kit+"/Colony");
            }
            ReadAhead<Texture2D>("Shoals/Brushwork");
            ReadAhead<Texture2D>("Haven/Soundings/LittoralSand");
            ReadAhead<Texture2D>("Haven/Soundings/FoldedSlate");
            ReadAhead<Texture2D>("Haven/Soundings/Estuary");
            Ocean.OuterIsles.WarmHome(ReadAhead<Ocean.CoastTiles>);
            ReadAhead<Shader>("Haven/Littoral");
            ReadAhead<Shader>("MarineEnamel");
            // Background vessels cross the horizon in mid-voyage. Schedule
            // their full hulls alongside the coast instead of blocking a swim.
            foreach(string ship in Ocean.PassingFleet.Hulls)
                ReadAhead<GameObject>("Fleet/"+ship);
            ReadAhead<TextAsset>("AbyssGarden");
            ReadAhead<UnityEngine.UIElements.VisualTreeAsset>("Haven/Log");
            foreach(string model in new[]{"Hemlock","Spruce","Juniper","Schist","Gneiss","Granite","SeaAster"})
                ReadAhead<Mesh>("Haven/Soundings/"+model);
            foreach(string part in new[]{"Cove","Gallery","Skirt"})
                ReadAhead<GameObject>("Haven/Marine"+part);
            foreach(string animal in new[]{"Humpback","Bottlenose"})
            {
                string path="Cetaceans/"+animal;
                ReadAhead<TextAsset>(path);
                ReadAhead<TextAsset>(path+"Far");
                ReadAhead<Texture2D>(path+"Skin");
                ReadAhead<Texture2D>(path+"Normal");
                ReadAhead<Texture2D>(path+"Finish");
            }
            operation = SceneManager.LoadSceneAsync("OceanTest");
            // Prime the existing dynamic HUD font while the async reads run.
            DiveInteraction.PreparePrompt(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),30,FontStyle.Bold);
            yield return operation;
            // Run the beach dressing, larger animated models and first layout
            // on separate frames before the panel fades. Never wait on a peer.
            int steps=launch!=null ? 6 : 1;
            for(int i=1;i<=steps;++i)
            {
                yield return null;
                installStep=i;
            }
            arriving.Clear();
            loading = false;
            operation = null;
            if (launch != null)
            {
                // Reveal the ready scene without holding up player input.
                launch.Finish();
                launch = null;
            }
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

        private OceanLaunch launch;

        private void ShowLaunch()
        {
            launch ??= OceanLaunch.Open(SceneManager.GetActiveScene());
        }

        private void Update()
        {
            UpdateWindowMode();
            var steam = Multiplayer.SteamDiveLobby.Active;
            if (loading || (steam && steam.Entering && menuScene == SceneManager.GetActiveScene()))
            {
                ShowLaunch();
                launch?.Refresh(loading, operation);
            }
            else if (launch != null)
            {
                // A cancelled, failed or expired lobby request must leave the menu accessible.
                launch.Close();
                launch = null;
            }
        }

        private void OnDestroy()
        {
            launch?.Close();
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

using System.Collections.Generic;
using System.Text.RegularExpressions;
using BelowTheSurface.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace BelowTheSurface.Player
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    internal sealed class LanternWatchMenu : MonoBehaviour
    {
        private PanelSettings panel;
        private Texture2D shade;
        private VisualElement home, saves, deleteSave;
        private VisualElement connection;
        private VisualElement graphics;
        private TextField code;
        private Label error;
        private Label steamStatus;
        private Button hostButton, joinButton, renderButton;
        private SteamDiveLobby steam;
        private string returnMessage;

        internal static void Open(Scene scene, System.Action<VisualElement> bindPause = null)
        {
            var controller = Create(scene, "LanternWatch", bindPause == null ? 0 : 100, false, out var root);
            if (!controller) return;
            if (bindPause == null) controller.Bind(root);
            else bindPause(root);
        }

        // The station menus share the same theme, scaling and fade as the title and pause screens.
        internal static LanternWatchMenu Create(Scene scene, string resource, int order, bool centered, out VisualElement root)
        {
            root = null;
            var layout = Resources.Load<VisualTreeAsset>(resource);
            if (!layout)
            {
                Debug.LogError($"The {resource} menu layout is missing.");
                return null;
            }

            var menu = new GameObject(centered ? "Boat stations" : "Lantern Watch");
            SceneManager.MoveGameObjectToScene(menu, scene);
            menu.SetActive(false);
            var controller = menu.AddComponent<LanternWatchMenu>();
            controller.panel = ScriptableObject.CreateInstance<PanelSettings>();
            controller.panel.themeStyleSheet = Resources.Load<ThemeStyleSheet>("LanternWatchTheme");
            controller.panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            controller.panel.referenceResolution = new Vector2Int(1280, 720);
            controller.panel.screenMatchMode = PanelScreenMatchMode.Shrink;
            controller.panel.sortingOrder = order;
            var document = menu.AddComponent<UIDocument>();
            document.panelSettings = controller.panel;
            document.visualTreeAsset = layout;
            menu.SetActive(true);
            root = document.rootVisualElement;
            controller.ApplyShade(root, centered);
            return controller;
        }

        private void ApplyShade(VisualElement root, bool centered)
        {
            shade = new Texture2D(64, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < shade.width; x++)
            {
                float t = x / (shade.width - 1f);
                // Carry the station fade past both edges, a little farther on the right.
                float distance = Mathf.Abs(t - .52f);
                float alpha = centered
                    ? Mathf.SmoothStep(.84f, .22f, Mathf.InverseLerp(.32f, .56f, distance))
                    : .87f * (1f - Mathf.SmoothStep(0f, 1f, t));
                shade.SetPixel(x, 0, new Color(0.018f, 0.05f, 0.085f, alpha));
            }
            shade.Apply(false, true);
            root.Q("shade").style.backgroundImage = new StyleBackground(shade);
        }

        private void Bind(VisualElement root)
        {
            home = root.Q("home");
            connection = root.Q("connection");
            graphics = root.Q("graphics");
            code = root.Q<TextField>("code");
            error = root.Q<Label>("error");

            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
            steamStatus = root.Q<Label>("steam-status");
            hostButton = root.Q<Button>("host");
            joinButton = root.Q<Button>("join");
            renderButton = root.Q<Button>("render");
            returnMessage = DiveDisplay.SessionError;
            DiveDisplay.SessionError = null;
            steam = SteamDiveLobby.Get();
            saves = root.Q("saves");
            deleteSave = root.Q("delete-save");
            int pendingSlot = -1;
            System.Action refreshSlot = null;
            root.Q<Button>("cancel-delete").clicked += () => { pendingSlot = -1; Show(saves); };
            root.Q<Button>("confirm-delete").clicked += () =>
            {
                if (pendingSlot < 0 || steam.Busy || steam.HasLobby) return;
                DiveDisplay.DeleteExpedition(pendingSlot);
                refreshSlot();
                pendingSlot = -1;
                Show(saves);
            };
            hostButton.clicked += () => Show(saves);
            root.Q<Button>("save-back").clicked += () => Show(home);
            for (int i = 0; i < 3; i++)
            {
                int slot = i == 0 ? 0 : 100 + i;
                var button = saves.Q<Button>("slot" + i);
                int number = i + 1;
                bool Used()
                {
                    string key = DiveDisplay.SlotKey(slot);
                    return PlayerPrefs.HasKey(key + ".inventory.used") ||
                        PlayerPrefs.HasKey(key + ".profile.steam.host") || PlayerPrefs.HasKey(key + ".inventory.steam.host");
                }
                void UpdateLabel() => button.text = $"Save {number}   ·   {(Used() ? "Continue" : "Empty")}";
                UpdateLabel();
                button.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.button != 1 || steam.Busy || steam.HasLobby || !Used()) return;
                    evt.StopPropagation();
                    pendingSlot = slot;
                    refreshSlot = UpdateLabel;
                    deleteSave.Q<Label>("delete-title").text = $"Delete Save {number}?";
                    Show(deleteSave);
                }, TrickleDown.TrickleDown);
                button.clicked += () =>
                {
                    Show(home);
                    returnMessage = null;
                    steam.SelectedSlot = slot;
                    steam.Host();
                };
            }
            var username = graphics.Q<TextField>("username");
            username.value = steam.DisplayName;
            username.RegisterValueChangedCallback(evt =>
            {
                if (string.IsNullOrWhiteSpace(evt.newValue)) PlayerPrefs.DeleteKey(SteamDiveLobby.NameKey);
                else PlayerPrefs.SetString(SteamDiveLobby.NameKey, SteamDiveLobby.CleanName(evt.newValue));
            });
            username.RegisterCallback<FocusOutEvent>(_ =>
            {
                username.SetValueWithoutNotify(steam.DisplayName);
                PlayerPrefs.Save();
            });
            joinButton.clicked += () => { returnMessage = null; steam.JoinInvitation(); };
            renderButton.clicked += () => OpenConnection(root, "Render Beta");
            root.Q<Button>("settings").clicked += () => Show(graphics);
            root.Q<Button>("quit").clicked += Quit;
            root.Q<Button>("connect").clicked += Connect;
            root.Q<Button>("connection-back").clicked += () => Show(home);
            root.Q<Button>("graphics-back").clicked += () => Show(home);
            code.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
                    Connect();
            }, TrickleDown.TrickleDown);

            BindGraphics(root);
        }

        const string FovPreference="BTS.FieldOfView";
        internal const int DefaultFov=85;
        internal static int FieldOfView { get; private set; }=DefaultFov;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ReadFov() => FieldOfView=Mathf.Clamp(PlayerPrefs.GetInt(FovPreference,DefaultFov),60,120);

        internal static void BindGraphics(VisualElement root)
        {
            root.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.target is Button) DiveAudio.Play("Click", .25f);
            }, TrickleDown.TrickleDown);
            var displayTab = root.Q<Button>("display-tab");
            var audioTab = root.Q<Button>("audio-tab");
            var displayOptions=root.Q("display-options");
            var fov=new SliderInt(60,120) { name="field-of-view", value=FieldOfView };
            void Number() => fov.label=$"Field of view  {fov.value}°";
            Number();
            fov.RegisterValueChangedCallback(e =>
            {
                FieldOfView=e.newValue;
                Number();
                PlayerPrefs.SetInt(FovPreference,FieldOfView);
            });
            fov.RegisterCallback<DetachFromPanelEvent>(_=>PlayerPrefs.Save());
            displayOptions.Add(fov);
            displayOptions.Add(new Button(()=>fov.value=DefaultFov) { text="Reset FOV to default  ·  85°" });
            var master = root.Q<Slider>("master");
            var effects = root.Q<Slider>("effects");
            var voice = root.Q<Slider>("voice");
            var chat = root.Q<Toggle>("chat");
            var mic = root.Q<DropdownField>("mic");
            master.value = AudioListener.volume;
            effects.value = DiveAudio.Effects;
            voice.value = DiveAudio.Voice;
            chat.value = DiveAudio.Chat;
            void SelectTab(bool audio)
            {
                displayTab.EnableInClassList("selected", !audio);
                audioTab.EnableInClassList("selected", audio);
                root.Q("audio-options").EnableInClassList("hidden", !audio);
                root.Q("display-options").EnableInClassList("hidden", audio);
                if (!audio) return;
                var devices = new List<string> { "System default" };
                devices.AddRange(Microphone.devices);
                if (DiveAudio.InputDevice != "" && !devices.Contains(DiveAudio.InputDevice))
                    devices.Add(DiveAudio.InputDevice);
                mic.choices = devices;
                mic.SetValueWithoutNotify(DiveAudio.InputDevice == "" ? devices[0] : DiveAudio.InputDevice);
            }
            displayTab.clicked += () => SelectTab(false);
            audioTab.clicked += () => SelectTab(true);
            SelectTab(false);
            void SaveAudio()
            {
                DiveAudio.Save(master.value, effects.value, voice.value, chat.value, mic.index > 0 ? mic.value : "");
            }
            master.RegisterValueChangedCallback(_ => SaveAudio());
            effects.RegisterValueChangedCallback(_ => SaveAudio());
            voice.RegisterValueChangedCallback(_ => SaveAudio());
            chat.RegisterValueChangedCallback(_ => SaveAudio());
            mic.RegisterValueChangedCallback(_ => SaveAudio());
            root.Q("graphics").RegisterCallback<DetachFromPanelEvent>(_ => PlayerPrefs.Save());
            var output = root.Q<Button>("output");
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            output.text = "Output  ·  Windows sound settings  ↗";
            output.clicked += () => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:sound") { UseShellExecute = true });
#else
            output.SetEnabled(false);
#endif
            var quality = root.Q<DropdownField>("quality");
            var shadows = root.Q<Toggle>("shadows");
            var display = DiveDisplay.Active;
            quality.choices = new List<string> { "Low", "Medium", "High" };
            quality.index = display.GraphicsQuality;
            shadows.value = display.GraphicsShadows;
            quality.RegisterValueChangedCallback(_ => display.SetGraphics(quality.index, shadows.value));
            shadows.RegisterValueChangedCallback(_ => display.SetGraphics(quality.index, shadows.value));

        }

        private void Update()
        {
            if (!steam || steamStatus == null) return;
            steamStatus.text = returnMessage ?? steam.Status;
            hostButton.SetEnabled(!steam.Busy);
            joinButton.SetEnabled(!steam.Busy);
            renderButton.SetEnabled(!steam.HasLobby);
            joinButton.text = steam.HasInvite ? "Accept Steam Invitation" : "Join Steam Game";
        }

        private void Show(VisualElement page)
        {
            saves.EnableInClassList("hidden", page != saves);
            deleteSave.EnableInClassList("hidden", page != deleteSave);
            home.EnableInClassList("hidden", page != home);
            connection.EnableInClassList("hidden", page != connection);
            graphics.EnableInClassList("hidden", page != graphics);
            page.Q<Button>()?.Focus();
        }

        private void OpenConnection(VisualElement root, string title)
        {
            root.Q<Label>("connection-title").text = title;
            root.Q<Button>("connect").text = "Enter Beta Session";
            error.text = "";
            Show(connection);
            code.Focus();
        }

        private void Connect()
        {
            if (steam.HasLobby) return;
            string value = code.value.Trim();
            if (!Regex.IsMatch(value, @"\A[A-Za-z0-9_-]{12,96}\z"))
            {
                error.text = "Enter the shared beta code (12–96 characters).";
                return;
            }

            code.value = "";
            DiveDisplay.SaveSlot = 0;
            DiveDisplay.SessionError = null;
            DiveDisplay.PendingBetaCode = value;
            gameObject.SetActive(false);
            DiveDisplay.Active.LoadDive();
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void OnDestroy()
        {
            Destroy(panel);
            Destroy(shade);
        }
    }
}

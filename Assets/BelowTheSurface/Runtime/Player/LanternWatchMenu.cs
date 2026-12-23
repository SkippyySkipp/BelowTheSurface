using System.Collections.Generic;
using System.Text.RegularExpressions;
using BelowTheSurface.Multiplayer;
using Voyage = BelowTheSurface.Multiplayer.SteamDiveLobby.Voyage;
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
        private Button hostButton, joinButton, renderButton, acknowledge;
        private SteamDiveLobby steam;
        private VisualElement modes,freeMenu,credits,racePage,conditions;
        private Label slotStatus;
        private bool launching, restoring;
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
            steamStatus.enableRichText=false;
            acknowledge=root.Q<Button>("acknowledge");
            acknowledge.clicked+=()=>steam.Archive?.Acknowledge();
            hostButton = root.Q<Button>("host");
            joinButton = root.Q<Button>("join");
            renderButton = root.Q<Button>("render");
            returnMessage = DiveDisplay.SessionError;
            DiveDisplay.SessionError = null;
            steam = SteamDiveLobby.Get();
            saves = root.Q("saves");
            deleteSave = root.Q("delete-save");
            slotStatus=saves.Q<Label>("slot-status");
            slotStatus.enableRichText=false;
            var title=saves.Q<Label>("slot-title");
            var more=saves.Q<Button>("more-saves");
            var back=saves.Q<Button>("save-back");
            var rows=new[]{saves.Q<Button>("slot0"),saves.Q<Button>("slot1"),saves.Q<Button>("slot2")};
            var slots=new List<int>(DiveDisplay.WorldSlots.Length);
            int page=0,pendingSlot=-1;
            bool recovering=false;
            Voyage? selection=null;

            static string Caption(Voyage mode) => mode switch
            {
                Voyage.Story=>"Story Mode", Voyage.Cooperative=>"Cooperative",
                Voyage.Competitive=>"Competitive", Voyage.Legacy=>"Legacy", _=>"Unknown mode"
            };
            string SlotName(int slot)
            {
                int index=System.Array.IndexOf(DiveDisplay.WorldSlots,slot);
                var mode=DiveDisplay.HasWorld(slot)?(Voyage)DiveDisplay.SavedMode(slot):(Voyage)(index/3);
                return $"Save {index%3+1}   ·   {Caption(mode)}";
            }
            void RefreshSaves()
            {
                slots.Clear();
                if(selection.HasValue)
                {
                    for(int i=0;i<3;i++)slots.Add(DiveDisplay.SlotForMode((int)selection.Value,i));
                }
                else
                {
                    foreach(int slot in DiveDisplay.WorldSlots)
                        if(recovering || DiveDisplay.HasWorld(slot))slots.Add(slot);
                }
                if(page*3>=slots.Count)page=0;
                int pages=(slots.Count+2)/3;
                title.text=recovering?"Recover host save":selection.HasValue?Caption(selection.Value):"Continue a save";
                more.EnableInClassList("hidden",pages<2);
                more.text=$"More saves   ·   {page+1} / {pages}";
                for(int i=0;i<rows.Length;i++)
                {
                    int index=page*3+i;
                    var button=rows[i];
                    button.EnableInClassList("hidden",index>=slots.Count);
                    if(index>=slots.Count)continue;
                    int slot=slots[index];
                    bool used=DiveDisplay.HasWorld(slot);
                    button.text=recovering ? SlotName(slot)+(used?"   ·   In use":"") :
                        used ? SlotName(slot) : $"New game   ·   Save {i+1}";
                    button.SetEnabled(!recovering || !used);
                }
                slotStatus.text=recovering?"Choose an empty slot matching the backup.":
                    slots.Count==0?"No saved games yet. Choose Story Mode to start.":
                    selection.HasValue?"Each mode has its own saves. Find older worlds under Continue a save.":
                    "Right-click a saved expedition to delete it.";
            }
            VisualElement saveOrigin=null;
            void Choose(Voyage? mode,VisualElement origin,bool restore=false)
            {
                saveOrigin=origin;
                selection=mode;
                recovering=restore;
                page=0;
                RefreshSaves();
                Show(saves);
            }
            more.clicked+=()=>{page++;RefreshSaves();};
            back.clicked+=()=>Show(saveOrigin);
            root.Q<Button>("cancel-delete").clicked += () => { pendingSlot = -1; Show(saves); };
            root.Q<Button>("confirm-delete").clicked += () =>
            {
                if (pendingSlot < 0 || steam.Busy || restoring || launching) return;
                DiveDisplay.DeleteExpedition(pendingSlot);
                pendingSlot = -1;
                RefreshSaves();
                Show(saves);
            };
            modes=root.Q("modes");
            credits=root.Q("credits");
            freeMenu=root.Q("free-menu");
            hostButton.clicked += () => Show(modes);
            root.Q<Button>("credits-button").clicked+=()=>Show(credits);
            root.Q<Button>("credits-back").clicked+=()=>Show(home);
            root.Q<Button>("mode-back").clicked+=()=>Show(home);
            root.Q<Button>("free-back").clicked+=()=>Show(modes);
            root.Q<Button>("free").clicked+=()=>Show(freeMenu);
            root.Q<Button>("recover").clicked+=()=>Choose(null,modes,true);
            root.Q<Button>("continue").clicked+=()=>Choose(null,modes);
            root.Q<Button>("story").clicked+=()=>Choose(Voyage.Story,modes);
            root.Q<Button>("cooperative").clicked+=()=>Choose(Voyage.Cooperative,freeMenu);
            racePage=root.Q("race");
            conditions=root.Q("conditions-page");
            root.Q<Button>("competitive").clicked+=()=>Show(racePage);
            root.Q<Button>("conditions").clicked+=()=>Show(conditions);
            root.Q<Button>("conditions-back").clicked+=()=>Show(racePage);
            root.Q<Button>("race-back").clicked+=()=>Show(freeMenu);
            var rules=new RaceRules();
            void Cycle(string id,string[] captions,System.Action<int> set)
            {
                var b=root.Q<Button>(id);
                int index=0;
                b.text=captions[0];
                b.clicked+=()=>{index=(index+1)%captions.Length;set(index);b.text=captions[index];};
            }
            Cycle("score-rule",RaceRules.Titles,i=>rules.win=i);
            Cycle("timer",new[]{"Unlimited","15 minutes","30 minutes","60 minutes"},i=>rules.minutes=new[]{0,15,30,60}[i]);
            Cycle("cash",new[]{"Start with $0","Start with $500","Start with $2,500","Start with $10,000"},i=>rules.cash=new[]{0,500,2500,10000}[i]);
            Cycle("teams",new[]{"Individual","Teams (up to 3 vs 3)"},i=>rules.teams=i==1);
            Cycle("storms",new[]{"Storms · Regular","Storms · Occasional","Storms · Frequent"},i=>rules.storms=i);
            Cycle("contact",new[]{"Friendly fire · Off","Friendly fire · On"},i=>rules.contact=i==1);
            Cycle("rewards",new[]{"Story bonuses · Off","Story bonuses · On"},i=>rules.rewards=i==1);
            root.Q<Button>("race-start").clicked+=()=>Choose(Voyage.Competitive,racePage);
            root.Q<Button>("race-save").clicked+=()=>Choose(Voyage.Competitive,conditions);
            for (int i = 0; i < rows.Length; i++)
            {
                int row=i;
                var button=rows[i];
                button.RegisterCallback<PointerDownEvent>(evt =>
                {
                    int index=page*3+row;
                    if(recovering || restoring || launching || evt.button!=1 || steam.Busy || index>=slots.Count)return;
                    int slot=slots[index];
                    if(!DiveDisplay.HasWorld(slot))return;
                    evt.StopPropagation();
                    pendingSlot=slot;
                    deleteSave.Q<Label>("delete-title").text=$"Delete {SlotName(slot)}?";
                    Show(deleteSave);
                }, TrickleDown.TrickleDown);
                button.clicked += () =>
                {
                    int index=page*3+row;
                    if(steam.Busy || launching || restoring || index>=slots.Count)return;
                    int slot=slots[index];
                    bool used=DiveDisplay.HasWorld(slot);
                    returnMessage=null;
                    if(recovering)
                    {
                        if(used || !steam.Archive || !steam.Archive.CanRecover)
                        {slotStatus.text="Recovery unavailable for this slot.";return;}
                        restoring=true;
                        saves.SetEnabled(false);
                        slotStatus.text="Checking cloud backup…";
                        steam.Archive.Recover(slot,result=>
                        {
                            if(!this)return;
                            restoring=false;
                            saves.SetEnabled(true);
                            RefreshSaves();
                            slotStatus.text=result;
                        });
                        return;
                    }
                    var chosen=used ? (Voyage?)DiveDisplay.SavedMode(slot) : selection;
                    if(!chosen.HasValue || selection.HasValue && chosen!=selection ||
                        !DiveDisplay.SupportsMode(slot,(int)chosen.Value))
                    {
                        RefreshSaves();
                        slotStatus.text="Save unavailable. Check Continue a save.";
                        return;
                    }
                    steam.Mode=chosen.Value;
                    if(steam.Mode==Voyage.Competitive)
                        steam.Rules=used?RaceRules.Read(PlayerPrefs.GetString(DiveDisplay.SlotKey(slot)+".rules")):rules;
                    steam.SelectedSlot=slot;
                    SteamLobbyManager.CreateLobby(steam);
                    launching=steam.Busy;
                    saves.SetEnabled(!launching);
                    slotStatus.text=steam.AdmissionPending?steam.Archive.Status:steam.Status;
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
            joinButton.clicked += () => { returnMessage = null; SteamLobbyManager.JoinLobby(steam); };
            renderButton.clicked += () => OpenConnection(root, "Dedicated Multiplayer");
            root.Q<Button>("dedicated").clicked += () => OpenConnection(root, "Dedicated Multiplayer");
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
            if(launching)
            {
                slotStatus.text=steam.Hosting?"Loading ocean…":steam.AdmissionPending?steam.Archive.Status:steam.Status;
                if(!steam.Busy)
                {
                    launching=false;
                    saves.SetEnabled(true);
                }
            }
            var archive=steam.Archive;
            bool warning=archive && archive.Notice!=null;
            acknowledge.EnableInClassList("hidden",!warning);
            if(warning)acknowledge.SetEnabled(!archive.SendingReceipt);
            steamStatus.text = warning ? "Account notice · "+archive.Notice+
                (archive.Status=="Receipt unavailable · Try again" ? "\n"+archive.Status : "") :
                steam.AdmissionPending ? archive.Status :
                returnMessage ?? (string.IsNullOrEmpty(steam.Status) ? archive?.Status : steam.Status);
            hostButton.SetEnabled(!steam.Busy && !steam.AdmissionPending);
            if(modes!=null && !modes.ClassListContains("hidden"))
            {
                modes.Q<Button>("recover").EnableInClassList("hidden",!steam.Archive || !steam.Archive.CanRecover);
                modes.Q<Button>("free").SetEnabled(steam.CanHostFree);
                modes.Q<Label>("unlock").text=steam.CanHostFree ? (steam.Archive && steam.Archive.FreeSeas ?
                    "Multiplayer hosting unlocked" : "Editor preview · Local saves only") : "Finish Story Mode to host. Anyone can join.";
            }
            joinButton.SetEnabled(!steam.Busy && !steam.AdmissionPending);
            renderButton.SetEnabled(!steam.HasLobby);
            joinButton.text = steam.HasInvite ? "Accept Steam Invitation" : "Join Steam Game";
        }

        private void Show(VisualElement page)
        {
            racePage?.EnableInClassList("hidden",page!=racePage);
            conditions?.EnableInClassList("hidden",page!=conditions);
            modes?.EnableInClassList("hidden",page!=modes);
            credits?.EnableInClassList("hidden",page!=credits);
            freeMenu?.EnableInClassList("hidden",page!=freeMenu);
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
            root.Q<Button>("connect").text = "Join Dedicated Server";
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
                error.text = "Enter the shared server code (12–96 characters).";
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

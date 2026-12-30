using System.Collections.Generic;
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
        private VisualElement graphics;
        private Label steamStatus;
        private Button hostButton, joinButton, acknowledge;
        private SteamDiveLobby steam;
        private ExpansionCabin cabin;
        private VisualElement modes,freeMenu,credits;
        private Label slotStatus;
        private bool launching, restoring;
        private System.Action goBack;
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
            // Keep ICU data in player builds while giving each menu its own disposable panel.
            var template = Resources.Load<PanelSettings>("LanternWatchPanel");
            controller.panel = template ? Instantiate(template) : ScriptableObject.CreateInstance<PanelSettings>();
            controller.panel.themeStyleSheet = Resources.Load<ThemeStyleSheet>("LanternWatchTheme");
            controller.panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            controller.panel.referenceResolution = new Vector2Int(1280, 720);
            // Title, accessibility settings and standalone voyages share a
            // 1280 x 720 minimum layout, including on ultrawide screens.
            controller.panel.screenMatchMode = resource=="LanternWatch" ? PanelScreenMatchMode.Expand : PanelScreenMatchMode.Shrink;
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
            graphics = root.Q("graphics");

            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
            steamStatus = root.Q<Label>("steam-status");
            steamStatus.enableRichText=false;
            acknowledge=root.Q<Button>("acknowledge");
            acknowledge.clicked+=()=>steam.Archive?.Acknowledge();
            hostButton = root.Q<Button>("host");
            joinButton = root.Q<Button>("join");
            returnMessage = DiveDisplay.SessionError;
            DiveDisplay.SessionError = null;
            steam = SteamDiveLobby.Get();
            saves = root.Q("saves");
            deleteSave = root.Q("delete-save");
            slotStatus=saves.Q<Label>("slot-status");
            slotStatus.enableRichText=false;
            var title=saves.Q<Label>("slot-title");
            var start=saves.Q<Button>("new-competition");
            var worldsHeading=saves.Q<Label>("worlds-heading");
            var more=saves.Q<Button>("more-saves");
            var back=saves.Q<Button>("save-back");
            var rows=new[]{saves.Q<Button>("slot0"),saves.Q<Button>("slot1"),saves.Q<Button>("slot2")};
            var slots=new List<int>(DiveDisplay.WorldSlots.Length);
            int page=0,pendingSlot=-1;
            string pendingKey=null,pendingOwner=null;
            const string denied="Sign in as the original Steam host to delete this world.";
            int newCompetitionSlot=-1;
            string competitionLabel=start.text;
            int selectedPrint=0,availablePrint=0;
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
                bool competition=selection==Voyage.Competitive && !recovering;
                newCompetitionSlot=-1;
                if(competition)
                {
                    foreach(int slot in DiveDisplay.WorldSlots)
                        if(DiveDisplay.HasWorld(slot) && DiveDisplay.SavedMode(slot)==(int)Voyage.Competitive &&
                            DiveDisplay.SupportsMode(slot,(int)Voyage.Competitive))slots.Add(slot);
                    for(int i=0;i<3;i++)
                    {
                        int slot=DiveDisplay.SlotForMode((int)Voyage.Competitive,i);
                        if(!DiveDisplay.HasWorld(slot)){newCompetitionSlot=slot;break;}
                    }
                }
                else if(selection.HasValue)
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
                title.text=recovering?"Restore host save":selection.HasValue?Caption(selection.Value):"Keep playing";
                bool bay=!recovering && (selection is Voyage.Story or Voyage.Cooperative) &&
                    slots.Exists(s=>SteamDiveLobby.FreshBay(s,selection.Value)) && FieldAlbum.AccountPlate(out availablePrint);
                if(!bay || selectedPrint!=availablePrint)selectedPrint=0;
                if(!bay)availablePrint=0;
                start.text=bay?(selectedPrint==0?"New bay  ·  Fresh":"New bay  ·  Postcard"):competitionLabel;
                start.EnableInClassList("hidden",!competition && !bay);
                start.SetEnabled(bay || newCompetitionSlot>=0);
                worldsHeading.EnableInClassList("hidden",!competition);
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
                    int worldIndex=System.Array.IndexOf(DiveDisplay.WorldSlots,slot);
                    button.text=competition ? $"World {worldIndex%3+1}"+(worldIndex<3?"   ·   Original save":"") :
                        recovering ? SlotName(slot)+(used?"   ·   In use":"") :
                        used ? SlotName(slot) : $"New game   ·   Save {i+1}";
                    button.SetEnabled(!recovering || !used);
                }
                if(competition)
                {
                    slotStatus.text=newCompetitionSlot<0?"All world slots are used. Right-click a world to delete it.":
                        slots.Count==0?"No saved worlds yet.":"Right-click a world to delete it.";
                    return;
                }
                slotStatus.text=recovering?"Pick an empty space for this backup.":
                    slots.Count==0?"No saved games yet. Choose Story Mode or Multiplayer to start.":
                    bay?(selectedPrint==0?"Click New bay to start from your postcard. Existing saves stay the same.":
                        "New games echo your photo. All gear and discoveries start fresh."):
                    selection.HasValue?"Each mode has its own saves. Find older worlds under Keep playing.":
                    "Right-click a world to delete it.";
            }
            VisualElement saveOrigin=null;
            void Choose(Voyage? mode,VisualElement origin,bool restore=false)
            {
                saveOrigin=origin;
                selection=mode;
                recovering=restore;
                selectedPrint=0;
                page=0;
                RefreshSaves();
                Show(saves);
            }
            more.clicked+=()=>{page++;RefreshSaves();};
            back.clicked+=()=>Show(saveOrigin);
            void CancelDelete() { pendingSlot = -1;pendingKey=pendingOwner=null;Show(saves); }
            root.Q<Button>("cancel-delete").clicked += CancelDelete;
            root.Q<Button>("confirm-delete").clicked += () =>
            {
                if (pendingSlot < 0 || steam.Busy || restoring || launching) return;
                bool removed=steam.Ready && steam.Account==pendingOwner &&
                    DiveDisplay.DeleteExpedition(pendingSlot,pendingOwner,pendingKey);
                CancelDelete();
                RefreshSaves();
                if(!removed)slotStatus.text=denied;
            };
            modes=root.Q("modes");
            credits=root.Q("credits");
            freeMenu=root.Q("free-menu");
            goBack=()=>
            {
                if(launching || restoring || steam.Busy || steam.AdmissionPending)return;
                if(cabin!=null){cabin.Back();return;}
                if(!deleteSave.ClassListContains("hidden"))CancelDelete();
                else if(!saves.ClassListContains("hidden"))Show(saveOrigin);
                else if(!freeMenu.ClassListContains("hidden"))Show(modes);
                else if(home.ClassListContains("hidden"))Show(home);
            };
            hostButton.clicked += () => Show(modes);
            root.Q<Button>("expansions").clicked+=()=>
            {
                if(steam.Busy || launching || restoring || cabin!=null)return;
                var column=root.Q("column");
                column.style.display=DisplayStyle.None;
                cabin=new ExpansionCabin(root,transform,steam,()=>
                {
                    cabin?.Dispose();cabin=null;
                    column.style.display=DisplayStyle.Flex;Show(home);
                });
            };
            root.Q<Button>("credits-button").clicked+=()=>Show(credits);
            root.Q<Button>("credits-back").clicked+=()=>Show(home);
            root.Q<Button>("mode-back").clicked+=()=>Show(home);
            root.Q<Button>("free-back").clicked+=()=>Show(modes);
            root.Q<Button>("free").clicked+=()=>Show(freeMenu);
            root.Q<Button>("recover").clicked+=()=>Choose(null,modes,true);
            root.Q<Button>("continue").clicked+=()=>Choose(null,modes);
            root.Q<Button>("story").clicked+=()=>Choose(Voyage.Story,modes);
            root.Q<Button>("cooperative").clicked+=()=>Choose(Voyage.Cooperative,freeMenu);
            root.Q<Button>("competitive").clicked+=()=>Choose(Voyage.Competitive,freeMenu);
            start.clicked+=()=>
            {
                if(availablePrint!=0)
                {
                    selectedPrint=selectedPrint==0?availablePrint:0;
                    RefreshSaves();
                    return;
                }
                if(selection!=Voyage.Competitive || newCompetitionSlot<0 || DiveDisplay.HasWorld(newCompetitionSlot))return;
                OpenSlot(newCompetitionSlot);
            };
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
                    string account=steam.Ready?steam.Account:null;
                    string key=DiveDisplay.SlotKey(slot);
                    if(!DiveDisplay.OwnsExpedition(slot,account,key)){slotStatus.text=denied;return;}
                    pendingKey=key;
                    pendingOwner=account;
                    pendingSlot=slot;
                    deleteSave.Q<Label>("delete-title").text=$"Delete {SlotName(slot)}?";
                    Show(deleteSave);
                }, TrickleDown.TrickleDown);
                button.clicked += () =>
                {
                    int index=page*3+row;
                    if(index<slots.Count)OpenSlot(slots[index]);
                };
            }
            void OpenSlot(int slot)
            {
                if(steam.Busy || launching || restoring)return;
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
                    slotStatus.text="Save unavailable. Check Keep playing.";
                    return;
                }
                steam.Mode=chosen.Value;
                if(steam.Mode==Voyage.Competitive)
                    steam.Rules=used?RaceRules.Read(PlayerPrefs.GetString(DiveDisplay.SlotKey(slot)+".rules")):new RaceRules();
                steam.SelectedSlot=slot;
                SteamLobbyManager.CreateLobby(steam,used?0:selectedPrint);
                launching=steam.Busy;
                saves.SetEnabled(!launching);
                slotStatus.text=steam.AdmissionPending?steam.Archive.Status:steam.Status;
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
            root.Q<Button>("settings").clicked += () => Show(graphics);
            root.Q<Button>("quit").clicked += Quit;
            root.Q<Button>("graphics-back").clicked += () => Show(home);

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
            displayOptions.Add(new Button(()=>fov.value=DefaultFov) { text="Reset view  ·  85°" });
            var master = root.Q<Slider>("master");
            var effects = root.Q<Slider>("effects");
            var voice = root.Q<Slider>("voice");
            var chat = root.Q<Toggle>("chat");
            var mic = root.Q<DropdownField>("mic");
            var audioOptions=root.Q("audio-options");
            var dialogue=new Slider("Story dialogue",0,1){name="dialogue",value=MeridianDialogue.Volume};
            var muteDialogue=new Toggle("Mute story dialogue"){name="mute-dialogue",value=MeridianDialogue.Muted};
            var subtitles=new Toggle("Story subtitles"){name="subtitles",value=MeridianDialogue.Subtitles};
            var instant=new Toggle("Instant captions"){name="instant",value=MeridianDialogue.Instant};
            audioOptions.Insert(2,dialogue);
            audioOptions.Insert(3,muteDialogue);
            audioOptions.Insert(4,subtitles);
            audioOptions.Insert(5,instant);
            muteDialogue.RegisterValueChangedCallback(e=>PlayerPrefs.SetInt(MeridianDialogue.MuteKey,e.newValue?1:0));
            dialogue.RegisterValueChangedCallback(e=>PlayerPrefs.SetFloat(MeridianDialogue.VolumeKey,e.newValue));
            subtitles.RegisterValueChangedCallback(e=>PlayerPrefs.SetInt(MeridianDialogue.TextKey,e.newValue?1:0));
            instant.RegisterValueChangedCallback(e=>PlayerPrefs.SetInt(MeridianDialogue.InstantKey,e.newValue?1:0));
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
            if(UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame==true)
                goBack?.Invoke();
            else cabin?.Tick();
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
                modes.Q<Button>("recover").EnableInClassList("hidden",!steam.Archive || !steam.Archive.CanRecover);
            joinButton.SetEnabled(!steam.Busy && !steam.AdmissionPending);
            joinButton.text = steam.HasInvite ? "Accept Steam Invitation" : "Join Steam Game";
        }

        private void Show(VisualElement page)
        {
            modes?.EnableInClassList("hidden",page!=modes);
            credits?.EnableInClassList("hidden",page!=credits);
            freeMenu?.EnableInClassList("hidden",page!=freeMenu);
            saves.EnableInClassList("hidden", page != saves);
            deleteSave.EnableInClassList("hidden", page != deleteSave);
            home.EnableInClassList("hidden", page != home);
            graphics.EnableInClassList("hidden", page != graphics);
            page.Q<Button>()?.Focus();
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
            cabin?.Dispose();cabin=null;
            Destroy(panel);
            Destroy(shade);
        }
    }
}

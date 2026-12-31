using System.Collections.Generic;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Inventory;
using Voyage = BelowTheSurface.Multiplayer.SteamDiveLobby.Voyage;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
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
        private VisualElement titleFade;
        private Ocean.UnderwaterEnvironment titleEnvironment;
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
            // Draw only the background fade under the existing title UI.
            if(gameObject.scene.name=="LoadingScreen")
            {
                titleEnvironment=Object.FindAnyObjectByType<Ocean.UnderwaterEnvironment>();
                titleFade=new VisualElement {pickingMode=PickingMode.Ignore};
                titleFade.style.position=Position.Absolute;
                titleFade.style.left=titleFade.style.right=titleFade.style.top=titleFade.style.bottom=0;
                titleFade.style.backgroundColor=Color.clear;
                root.Insert(0,titleFade);
            }
            home = root.Q("home");
            var version = home.Q<Label>("release-version");
            version.text = BuildDisplayVersion.Display;
            version.RemoveFromClassList("hidden");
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
        internal static int SnapFov(int raw) => raw >=84 && raw <=86 ? DefaultFov : Mathf.Clamp(raw,60,120);
        internal static int FieldOfView { get; private set; }=DefaultFov;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ReadFov() => FieldOfView=Mathf.Clamp(PlayerPrefs.GetInt(FovPreference,DefaultFov),60,120);

        internal static void SelectSettingsTab(VisualElement root,string section)
        {
            var settings=root.name=="graphics" ? root : root.Q("graphics");
            foreach(string name in new[]{"display","audio","controls","tutorial"})
            {
                settings.Q(name+"-options")?.EnableInClassList("hidden",name!=section);
                settings.Q<Button>(name+"-tab")?.EnableInClassList("selected",name==section);
            }
            settings.Q<ScrollView>("settings-scroll").scrollOffset=Vector2.zero;
        }

        internal static void BindGraphics(VisualElement root)
        {
            var settings=root.name=="graphics" ? root : root.Q("graphics");
            root.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.target is Button) DiveAudio.Play("Click", .25f);
            }, TrickleDown.TrickleDown);
            var scrolling=settings.Q<ScrollView>("settings-scroll");
            // Scrollbars are intentionally hidden, not scrolling itself.
            // Page Up/Down also work when a settings control has keyboard focus.
            scrolling.RegisterCallback<KeyDownEvent>(evt=>
            {
                int direction=evt.keyCode==KeyCode.PageDown?1:evt.keyCode==KeyCode.PageUp?-1:0;
                if(direction==0)return;
                float viewHeight=scrolling.contentViewport.layout.height;
                float maximum=Mathf.Max(0,scrolling.contentContainer.layout.height-viewHeight);
                scrolling.scrollOffset=new Vector2(0,Mathf.Clamp(scrolling.scrollOffset.y+direction*viewHeight*.85f,0,maximum));
                evt.StopPropagation();
            });
            var displayTab=settings.Q<Button>("display-tab");
            var audioTab=settings.Q<Button>("audio-tab");
            var controlsTab=settings.Q<Button>("controls-tab");
            var displayOptions=settings.Q("display-options");
            var fov=new SliderInt(60,120) { name="field-of-view", value=FieldOfView };
            int pointer=-1;
            float grabOffset=0;
            fov.tooltip="Drag to set field of view. Hold Shift or use arrow keys for precise adjustments.";
            void Number() => fov.label=$"Field of view  {FieldOfView}\u00b0";
            void SetFov(int value)
            {
                FieldOfView=Mathf.Clamp(value,60,120);
                fov.SetValueWithoutNotify(FieldOfView);
                Number();
                PlayerPrefs.SetInt(FovPreference,FieldOfView);
            }
            Number();
            fov.RegisterValueChangedCallback(e=>SetFov(e.newValue));
            // Map each pointer position independently of the snapped thumb so
            // it visibly clicks into 85 and can still be dragged through it.
            var dragger=fov.Q(className:"unity-base-slider__dragger");
            bool DragTo(float x,bool precise)
            {
                if(dragger?.parent==null)return false;
                var area=dragger.parent.worldBound;
                float half=dragger.worldBound.width*.5f;
                if(area.width<=half*2)return false;
                float ratio=Mathf.InverseLerp(area.xMin+half,area.xMax-half,x-grabOffset);
                int raw=Mathf.RoundToInt(Mathf.Lerp(60,120,ratio));
                SetFov(precise?raw:SnapFov(raw));
                return true;
            }
            fov.RegisterCallback<PointerDownEvent>(evt=>
            {
                if(evt.button!=0 || pointer!=-1 || dragger?.parent==null ||
                    !dragger.parent.worldBound.Contains(new Vector2(evt.position.x,evt.position.y)))return;
                grabOffset=dragger.worldBound.Contains(new Vector2(evt.position.x,evt.position.y)) ?
                    evt.position.x-dragger.worldBound.center.x : 0;
                if(!DragTo(evt.position.x,evt.shiftKey))return;
                pointer=evt.pointerId;
                fov.Focus();
                fov.CapturePointer(pointer);
                evt.StopImmediatePropagation();
            },TrickleDown.TrickleDown);
            fov.RegisterCallback<PointerMoveEvent>(evt=>
            {
                if(evt.pointerId!=pointer)return;
                DragTo(evt.position.x,evt.shiftKey);
                evt.StopImmediatePropagation();
            },TrickleDown.TrickleDown);
            void FinishDrag(int id)
            {
                if(pointer!=id)return;
                pointer=-1;
                if(fov.HasPointerCapture(id))fov.ReleasePointer(id);
                PlayerPrefs.Save();
            }
            fov.RegisterCallback<PointerUpEvent>(evt=>
            {
                if(evt.pointerId!=pointer)return;
                FinishDrag(evt.pointerId);
                evt.StopImmediatePropagation();
            },TrickleDown.TrickleDown);
            fov.RegisterCallback<PointerCancelEvent>(evt=>FinishDrag(evt.pointerId),TrickleDown.TrickleDown);
            fov.RegisterCallback<PointerCaptureOutEvent>(evt=>FinishDrag(evt.pointerId));
            fov.RegisterCallback<NavigationMoveEvent>(evt=>
            {
                int dir=evt.direction==NavigationMoveEvent.Direction.Left?-1:
                    evt.direction==NavigationMoveEvent.Direction.Right?1:0;
                if(dir==0)return;
                // Keyboard navigation is always precise, even around the detent.
                SetFov(FieldOfView+dir);
                evt.StopImmediatePropagation();
                evt.PreventDefault();
            },TrickleDown.TrickleDown);
            fov.RegisterCallback<DetachFromPanelEvent>(_=>PlayerPrefs.Save());
            displayOptions.Add(fov);
            var master=settings.Q<Slider>("master");
            var effects=settings.Q<Slider>("effects");
            var voice=settings.Q<Slider>("voice");
            var chat=settings.Q<Toggle>("chat");
            var mic=settings.Q<DropdownField>("mic");
            var audioOptions=settings.Q("audio-options");
            var dialogue=new Slider("Story dialogue",0,1){name="dialogue",value=MeridianDialogue.Volume};
            var muteDialogue=new Toggle("Mute story dialogue"){name="mute-dialogue",value=MeridianDialogue.Muted};
            var subtitles=new Toggle("Story subtitles"){name="subtitles",value=MeridianDialogue.Subtitles};
            var instant=new Toggle("Instant captions"){name="instant",value=MeridianDialogue.Instant};
            audioOptions.Insert(4,dialogue);
            audioOptions.Insert(5,muteDialogue);
            audioOptions.Insert(6,subtitles);
            audioOptions.Insert(7,instant);
            muteDialogue.RegisterValueChangedCallback(e=>PlayerPrefs.SetInt(MeridianDialogue.MuteKey,e.newValue?1:0));
            dialogue.RegisterValueChangedCallback(e=>PlayerPrefs.SetFloat(MeridianDialogue.VolumeKey,e.newValue));
            subtitles.RegisterValueChangedCallback(e=>PlayerPrefs.SetInt(MeridianDialogue.TextKey,e.newValue?1:0));
            instant.RegisterValueChangedCallback(e=>PlayerPrefs.SetInt(MeridianDialogue.InstantKey,e.newValue?1:0));
            master.value=AudioListener.volume;
            effects.value=DiveAudio.Effects;
            voice.value=DiveAudio.Voice;
            chat.value=DiveAudio.Chat;
            void RefreshDevices()
            {
                var devices=new List<string>{"System default"};
                devices.AddRange(Microphone.devices);
                if(DiveAudio.InputDevice!="" && !devices.Contains(DiveAudio.InputDevice))
                    devices.Add(DiveAudio.InputDevice);
                mic.choices=devices;
                mic.SetValueWithoutNotify(DiveAudio.InputDevice==""?devices[0]:DiveAudio.InputDevice);
            }
            void SaveAudio() => DiveAudio.Save(master.value,effects.value,voice.value,chat.value,mic.index>0?mic.value:"");
            master.RegisterValueChangedCallback(_=>SaveAudio());
            effects.RegisterValueChangedCallback(_=>SaveAudio());
            voice.RegisterValueChangedCallback(_=>SaveAudio());
            chat.RegisterValueChangedCallback(_=>SaveAudio());
            mic.RegisterValueChangedCallback(_=>SaveAudio());
            settings.RegisterCallback<DetachFromPanelEvent>(_=>PlayerPrefs.Save());
            var output=settings.Q<Button>("output");
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            output.text="Output  \u00b7  Windows sound settings  >";
            output.clicked+=()=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:sound"){UseShellExecute=true});
#else
            output.SetEnabled(false);
#endif
            var quality=settings.Q<DropdownField>("quality");
            var shadows=settings.Q<Toggle>("shadows");
            var display=DiveDisplay.Active;
            quality.choices=new List<string>{"Low","Medium","High"};
            quality.index=display?display.GraphicsQuality:2;
            shadows.value=display?display.GraphicsShadows:true;
            quality.SetEnabled(display!=null);
            shadows.SetEnabled(display!=null);
            quality.RegisterValueChangedCallback(_=>{if(display)display.SetGraphics(quality.index,shadows.value);});
            shadows.RegisterValueChangedCallback(_=>{if(display)display.SetGraphics(quality.index,shadows.value);});

            var displayMode=settings.Q<DropdownField>("display-mode");
            var displayModeStatus=settings.Q<Label>("display-mode-status");
            FullScreenMode[] modes={FullScreenMode.ExclusiveFullScreen,FullScreenMode.Windowed,FullScreenMode.FullScreenWindow};
            displayMode.choices=new List<string>{"Fullscreen","Windowed","Borderless Windowed"};
            void RefreshWindowMode()
            {
                var mode=display?display.WindowMode:Screen.fullScreenMode;
                displayMode.SetValueWithoutNotify(DiveDisplay.WindowModeName(mode));
                bool available=display && DiveDisplay.CanChangeWindowMode;
                displayMode.SetEnabled(available && !display.MonitorMoving && !display.WindowModeChanging);
                displayModeStatus.text=!available?"Available in the Windows desktop game."
                    :display.MonitorMoving?"Wait for the monitor move to finish."
                    :display.WindowModeChanging?"Changing display mode..."
                    :display.WindowModeNotice??"";
                displayModeStatus.EnableInClassList("hidden",string.IsNullOrEmpty(displayModeStatus.text));
            }
            displayMode.RegisterValueChangedCallback(_=>
            {
                int selected=displayMode.index;
                if(display && selected>=0 && selected<modes.Length)display.SetWindowMode(modes[selected]);
                RefreshWindowMode();
            });

            var monitor=settings.Q<DropdownField>("monitor");
            var monitorStatus=settings.Q<Label>("monitor-status");
            List<DisplayInfo> displays=null;
            void RefreshMonitors(string notice=null)
            {
                displays=DiveDisplay.Monitors();
                var choices=new List<string>{"Keep current display"};
                for(int i=0;i<displays.Count;i++)
                {
                    var d=displays[i];
                    choices.Add($"Monitor {i+1}  \u00b7  {d.name}  ({d.width} x {d.height})");
                }
                monitor.choices=choices;
                int current=DiveDisplay.CurrentMonitor(displays);
                monitor.SetValueWithoutNotify(choices[current+1]);
                monitor.SetEnabled(display && !display.MonitorMoving && !display.WindowModeChanging && displays.Count>1);
                monitorStatus.text=notice??(!DiveDisplay.CanMoveMonitor
                    ?"Available in the Windows desktop game."
                    :displays.Count==0?"No connected display information available."
                    :displays.Count==1?"Only one display detected."
                    :display && display.MonitorMoving?"Moving game window...":"Moves the existing game window.");
                RefreshWindowMode();
            }
            // Both visible controls stay in sync with the global F11 shortcut
            // and the native window's own mode changes.
            void WindowModeChanged()
            {
                if(settings.panel!=null)RefreshMonitors();
            }
            if(display)
            {
                display.WindowModeChanged+=WindowModeChanged;
                settings.RegisterCallback<DetachFromPanelEvent>(_=>
                {
                    if(display)display.WindowModeChanged-=WindowModeChanged;
                });
            }
            // A saved monitor may have been restored after the title menu was
            // bound. Re-read the layout when Settings actually becomes visible.
            settings.RegisterCallback<GeometryChangedEvent>(_=>
            {
                if(!settings.ClassListContains("hidden") && (!display || !display.MonitorMoving))RefreshMonitors();
            });
            monitor.RegisterValueChangedCallback(_=>
            {
                int selected=monitor.index-1;
                if(!display || selected<0 || selected>=displays.Count){RefreshMonitors();return;}
                var target=displays[selected];
                monitor.SetEnabled(false);
                monitorStatus.text="Moving game window...";
                if(!display.ChooseMonitor(target,success=>
                {
                    if(settings.panel!=null)RefreshMonitors(success?"Monitor changed.":"Could not move the game window.");
                }))RefreshMonitors("Monitor is unavailable. Choose a connected display.");
                else RefreshWindowMode();
            });

            var shortcuts=new[] {
                (settings.Q<Button>("forward-key"),DiveBindings.Binding.Forward),
                (settings.Q<Button>("left-key"),DiveBindings.Binding.Left),
                (settings.Q<Button>("back-key"),DiveBindings.Binding.Back),
                (settings.Q<Button>("right-key"),DiveBindings.Binding.Right),
                (settings.Q<Button>("jump-key"),DiveBindings.Binding.Jump),
                (settings.Q<Button>("inventory-key"),DiveBindings.Binding.Inventory),
                (settings.Q<Button>("use-key"),DiveBindings.Binding.UseItem)
            };
            var holdBoard=settings.Q<Toggle>("hold-board");
            var controlStatus=settings.Q<Label>("controls-status");
            Button listeningButton=null;
            DiveBindings.Binding? listening=null;
            void RefreshBindings(string notice=null)
            {
                listening=null;
                listeningButton=null;
                foreach(var (field,binding) in shortcuts)
                {
                    field.RemoveFromClassList("capturing");
                    field.text=DiveBindings.Current(binding).ToString();
                }
                holdBoard.SetValueWithoutNotify(DiveBindings.HoldToBoard);
                controlStatus.text=notice??"Click a shortcut, then press a key. Fixed game shortcuts stay reserved.";
            }
            void BindShortcut(Button field,DiveBindings.Binding binding)
            {
                field.clicked+=()=>
                {
                    if(listeningButton==field){RefreshBindings("Rebinding canceled.");return;}
                    RefreshBindings();
                    listening=binding;
                    listeningButton=field;
                    field.text="Press a key...";
                    field.AddToClassList("capturing");
                    controlStatus.text="Press a key. Click again to cancel.";
                    field.Focus();
                };
                field.RegisterCallback<FocusOutEvent>(_=>{if(listeningButton==field)RefreshBindings();});
            }
            foreach(var (field,binding) in shortcuts)BindShortcut(field,binding);
            settings.RegisterCallback<KeyDownEvent>(evt=>
            {
                if(!listening.HasValue || settings.ClassListContains("hidden"))return;
                string name=evt.keyCode.ToString();
                if(name.StartsWith("Alpha"))name="Digit"+name.Substring(5);
                else if(name.StartsWith("Keypad"))name="Numpad"+name.Substring(6);
                else if(name=="Return")name="Enter";
                var raw=Key.None;
                System.Enum.TryParse<Key>(name,true,out raw);
                if(raw==Key.None && Keyboard.current!=null)
                    foreach(var key in Keyboard.current.allKeys)
                        if(key.wasPressedThisFrame){raw=key.keyCode;break;}
                evt.StopImmediatePropagation();
                evt.PreventDefault();
                if(raw==Key.Escape){RefreshBindings("Rebinding canceled.");return;}
                if(raw==Key.None || !DiveBindings.TrySet(listening.Value,raw))
                {controlStatus.text="That key is assigned or reserved. Try another.";return;}
                RefreshBindings("Shortcut saved.");
            },TrickleDown.TrickleDown);
            holdBoard.RegisterValueChangedCallback(evt=>DiveBindings.SetHoldToBoard(evt.newValue));
            settings.Q<Button>("reset-bindings").clicked+=()=>
            {
                DiveBindings.Reset();
                RefreshBindings("Default shortcuts restored.");
            };
            displayTab.clicked+=()=>{RefreshBindings();SelectSettingsTab(settings,"display");RefreshMonitors();};
            audioTab.clicked+=()=>{RefreshBindings();SelectSettingsTab(settings,"audio");RefreshDevices();};
            controlsTab.clicked+=()=>{SelectSettingsTab(settings,"controls");RefreshBindings();};
            SelectSettingsTab(settings,"display");
            RefreshMonitors();
            RefreshBindings();
        }

        private void Update()
        {
            if(titleFade!=null && titleEnvironment)titleFade.style.backgroundColor=new Color(0,0,0,titleEnvironment.TitleFade);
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
            home.parent.style.display = page==graphics?DisplayStyle.None:DisplayStyle.Flex;
            graphics.parent.Q("shade").style.width=page==graphics?new StyleLength(Length.Percent(100)):new StyleLength(StyleKeyword.Null);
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

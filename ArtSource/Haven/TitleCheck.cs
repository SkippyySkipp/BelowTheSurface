#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

// Start on the real loading scene with an inactive Steam component. Never call
// Host, Join or Initialize. This fixture belongs in a disposable Assets folder.
public sealed class TitleCheck : MonoBehaviour
{
    const string RunKey="Uncharted.Shelf.TitleTest";
    const string Isolated="UnchartedIsolatedQA";
    public static void Run()
    {
        if(!Application.isBatchMode || PlayerSettings.companyName!=Isolated)
            throw new InvalidOperationException("Requires the isolated project");
        // Finish startup search callbacks before reloading the script domain.
        EditorApplication.delayCall+=()=>EditorApplication.delayCall+=StartScene;
    }
    static void StartScene()
    {
        SessionState.SetBool(RunKey,true);
        EditorSceneManager.OpenScene("Assets/Scenes/LoadingScreen.unity");
        EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Prepare()
    {
        if(!SessionState.GetBool(RunKey,false))return;
        SessionState.EraseBool(RunKey);
        if(!Application.isBatchMode || Application.companyName!=Isolated || SteamDiveLobby.Active)
            throw new InvalidOperationException("Expected isolated batch process before service setup");
        var go=new GameObject("Offline title");
        DontDestroyOnLoad(go);
        var offline=go.AddComponent<SteamDiveLobby>();
        offline.enabled=false;
        typeof(SteamDiveLobby).GetProperty("Active",BindingFlags.NonPublic|BindingFlags.Static).SetValue(null,offline);
        go.AddComponent<DiveDisplay>();
        go.AddComponent<TitleCheck>();
    }

    UIDocument panel;
    VisualElement Root=>panel.rootVisualElement;
    int count,failed;
    float deadline;
    void Check(bool ok,string what)
    {
        count++;
        if(!ok){Debug.LogError("TITLE FAIL "+what);failed++;}
        else Debug.Log("TITLE OK "+what);
    }
    static bool Inside(VisualElement button, VisualElement scope)
    {
        var a=button.worldBound;
        var b=scope.worldBound;
        return a.width>1 && a.height>1 && a.yMin>=b.yMin-.5f && a.xMin>=b.xMin-.5f &&
            a.yMax<=b.yMax+.5f && a.xMax<=b.xMax+.5f && button.resolvedStyle.display==DisplayStyle.Flex;
    }
    Button Named(string title)
    {
        var matches=Root.Q("expansion-shelf").Query<Button>().ToList().Where(b=>
            (b.Q<Label>(className:"pass-action-label")?.text??b.text)==title).ToArray();
        if(matches.Length==1)return matches[0];
        Debug.LogError($"TITLE FAIL {matches.Length} controls named {title}");
        EditorApplication.Exit(2);
        return null;
    }
    static bool Readable(Button button,int slot,VisualElement page)
    {
        if(button.style.display.value!=DisplayStyle.Flex)return true;
        var number=button.Q<Label>(className:"pass-number");
        var caption=button.Q<Label>(className:"pass-action-label");
        if(number==null || caption==null || string.IsNullOrWhiteSpace(caption.text))return false;
        var size=caption.MeasureTextSize(caption.text,0,VisualElement.MeasureMode.Undefined,0,VisualElement.MeasureMode.Undefined);
        return Inside(button,page) && Inside(number,button) && Inside(caption,button) &&
            number.text==(slot+1).ToString() && number.pickingMode==PickingMode.Ignore &&
            caption.pickingMode==PickingMode.Ignore && number.worldBound.xMax<caption.worldBound.xMin &&
            caption.layout.width+1>=size.x && caption.layout.height+1>=size.y;
    }
    IEnumerator Click(Button button)
    {
        if(button==null || !button.enabledInHierarchy || !Inside(button,Root))
        {
            Debug.LogError("TITLE FAIL unavailable "+button?.text+" at "+button?.worldBound);
            EditorApplication.Exit(2);yield break;
        }
        var field=typeof(Clickable).GetField("clicked",BindingFlags.NonPublic|BindingFlags.Instance);
        ((Action)field.GetValue(button.clickable)).Invoke();
        for(int i=0;i<4;i++)yield return null;
    }
    void Update()
    {
        if(deadline>0 && Time.realtimeSinceStartup>deadline)
        {
            Debug.LogError("TITLE FAIL timeout");EditorApplication.Exit(3);
        }
    }
    static void Capture(RenderTexture target,string name)
    {
        var old=RenderTexture.active;
        var copy=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
        RenderTexture.active=target;
        copy.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
        copy.Apply();
        System.IO.File.WriteAllBytes("House"+name+".png",copy.EncodeToPNG());
        RenderTexture.active=old;
        Destroy(copy);
    }
    static int Live()=>Resources.FindObjectsOfTypeAll<RenderTexture>().Count(t=>t.name=="Expansion preview" && t.IsCreated());
    IEnumerator Start()
    {
        deadline=Time.realtimeSinceStartup+160;
        for(int i=0;i<12;i++)yield return null;
        panel=GameObject.Find("Lantern Watch").GetComponent<UIDocument>();
        var menu=panel.GetComponent<LanternWatchMenu>();
        const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
        var backStep=(Action)typeof(LanternWatchMenu).GetField("goBack",flags).GetValue(menu);
        var inactive=SteamDiveLobby.Active;
        var field=typeof(SteamDiveLobby).GetField("initialized",BindingFlags.Instance|BindingFlags.NonPublic);
        Check(!inactive.enabled && !(bool)field.GetValue(inactive),"no service initialization");
        int cameras=Camera.allCamerasCount;
        int starting=Live();
        int visit=0;
        foreach(var (w,h) in new[]{(1280,720),(1024,768),(1920,1080),(2560,1080)})
        {
            var output=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            output.Create();panel.panelSettings.targetTexture=output;
            for(int i=0;i<6;i++)yield return null;
            Capture(output,"Start"+w);
            Check(Inside(Root.Q<Button>("expansions"),Root) && Inside(Root.Q<Button>("quit"),Root),"all home choices "+w);
            yield return Click(Root.Q<Button>("host"));
            Capture(output,"FirstMode"+w);
            yield return Click(Root.Q<Button>("story"));
            Check(Inside(Root.Q<Button>("slot0"),Root) && Root.Q<Label>("slot-title").text=="Story Mode",
                "story opens its own save slots "+w);
            backStep();
            for(int k=0;k<4;k++)yield return null;
            Check(Inside(Root.Q<Button>("story"),Root),"back from Story Mode "+w);
            yield return Click(Root.Q<Button>("free"));
            yield return Click(Root.Q<Button>("cooperative"));
            backStep();
            Check(!Root.Q("free-menu").ClassListContains("hidden"),"back from slots returns to mode choice "+w);
            backStep();
            Check(!Root.Q("modes").ClassListContains("hidden"),"back from multiplayer "+w);
            backStep();
            for(int k=0;k<3;k++)yield return null;
            Check(Inside(Root.Q<Button>("host"),Root),"back to title "+w);
            yield return Click(Root.Q<Button>("settings"));
            yield return Click(Root.Q<Button>("audio-tab"));
            var mute=Root.Q<Toggle>("mute-dialogue");
            var story=Root.Q<Slider>("dialogue");
            var crew=Root.Q<Slider>("voice");
            var microphone=Root.Q<DropdownField>("mic");
            var back=Root.Q<Button>("graphics-back");
            Check(Inside(mute,Root) && Inside(story,Root) && Inside(microphone,Root) &&
                Inside(back,Root) && Root.Q<Button>("output").worldBound.yMax<=back.worldBound.yMin,"story and chat controls "+w);
            float storyLevel=story.value,chatLevel=crew.value;
            bool before=mute.value;
            mute.value=!before;
            Check(MeridianDialogue.Muted!=before && story.value==storyLevel && crew.value==chatLevel,
                "narration mute independent of chat "+w);
            for(int k=0;k<3;k++)yield return null;
            var device=microphone.Q(className:"unity-base-popup-field__text");
            Check(device!=null && device.worldBound.height>=18 && Inside(device,microphone),"microphone label height "+w);
            Capture(output,"Audio"+w);
            mute.value=before;
            yield return Click(back);
            for(int j=0;j<3;j++)
            {
                yield return Click(Root.Q<Button>("expansions"));
                var page=Root.Q("expansion-shelf");
                Check(page!=null && Root.Q("column").resolvedStyle.display==DisplayStyle.None && Live()==starting+1,$"one open preview {visit}, active {Live()}, baseline {starting}");
                int game=visit%10;
                yield return Click(Named(TidalShelf.Titles[game]));
                yield return Click(Named("Restore access"));
                Check(!Named("Start").enabledInHierarchy && !Named("Save plan").enabledInHierarchy &&
                    page.Query<Label>().ToList().Any(l=>l.text.Contains("Local preview only")),"unconfigured license "+visit);
                Check(page.Query<Button>().ToList().Where(b=>b.enabledInHierarchy && b.worldBound.width>0).All(b=>Inside(b,page)),"button bounds "+visit);
                if(j==0)Capture(output,"Browse"+w);
                yield return Click(Named("Try voyage"));
                var cabin=(ExpansionCabin)typeof(LanternWatchMenu).GetField("cabin",flags).GetValue(menu);
                var run=(PackRun)typeof(ExpansionCabin).GetField("playing",flags).GetValue(cabin);
                int previous=run.version;
                backStep();
                for(int k=0;k<4;k++)yield return null;
                Check(Inside(Named("Resume"),page) && Inside(Named("Return to shelf"),page) &&
                    !Named("End voyage").enabledInHierarchy,"pause blocks voyage inputs "+visit);
                if(j==0)Capture(output,"Pause"+w);
                if(j==1)backStep();
                else yield return Click(Named("Resume"));
                yield return null;
                Check(Named("End voyage").enabledInHierarchy && run.version==previous &&
                    page.focusController.focusedElement!=Named("End voyage") &&
                    ReferenceEquals(run,typeof(ExpansionCabin).GetField("playing",flags).GetValue(cabin)),
                    "resume keeps the exact trial "+visit);
                var options=(Button[])typeof(ExpansionCabin).GetField("actions",flags).GetValue(cabin);
                Check(options.Select((b,n)=>Readable(b,n,page)).All(ok=>ok),
                    "visible actions have readable text, shortcuts and clickable bounds "+visit);
                if(game==0)
                {
                    yield return Click(Named("Walk deck"));
                    Check(!Named("Canvas").enabledInHierarchy && Named("Step").enabledInHierarchy &&
                        Named("Ballast").enabledInHierarchy,"deck station buttons "+w);
                    Capture(output,"Telegraph"+w);
                    yield return Click(Named("Set span"));
                    yield return Click(Named("Overview"));
                    Check(Named("Canvas").enabledInHierarchy,"restore overview "+w);
                    // A batch editor has no foreground Game view. Route this virtual
                    // keyboard through the same input updates as a focused player.
                    var local=InputSystem.settings;
                    var previousRouting=local.editorInputBehaviorInPlayMode;
                    var previousFocus=local.backgroundBehavior;
                    local.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                    local.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
                    var keys=InputSystem.AddDevice<Keyboard>();
                    try
                    {
                        int index=Array.IndexOf(options,Named("Canvas"));
                        int beforeShortcut=run.version;
                        var shortcut=typeof(ExpansionCabin).GetMethod("Shortcut",flags);
                        // Observe a neutral frame first. Let the player loop advance the
                        // device so the control has real previous and current states.
                        InputSystem.QueueStateEvent(keys,new KeyboardState());
                        yield return null;
                        Check(!(bool)shortcut.Invoke(cabin,new object[]{keys}) && run.version==beforeShortcut,
                            "idle keyboard leaves the voyage alone "+w);
                        InputSystem.QueueStateEvent(keys,new KeyboardState(Key.Digit1+index));
                        yield return null;
                        // A focused game view already dispatched this key during Update.
                        if(run.version==beforeShortcut)shortcut.Invoke(cabin,new object[]{keys});
                        Check(keys[Key.Digit1+index].wasPressedThisFrame && run.version==beforeShortcut+1,
                            "one number press operates one displayed station "+w);
                        yield return null;
                        Check(keys[Key.Digit1+index].isPressed && !(bool)shortcut.Invoke(cabin,new object[]{keys}) &&
                            run.version==beforeShortcut+1,"holding the number does not repeat the action "+w);
                    }
                    finally
                    {
                        InputSystem.RemoveDevice(keys);
                        local.editorInputBehaviorInPlayMode=previousRouting;
                        local.backgroundBehavior=previousFocus;
                    }
                }
                if(game==1)
                {
                    var skins=new[]{"Spots","Bars","Sand"};
                    string Hint(string prefix)=>page.Query<Label>().ToList().Single(l=>l.text!=null && l.text.StartsWith(prefix)).text;
                    yield return Click(Named("Swim"));
                    Check(!Named("Slip past").enabledInHierarchy && Inside(Named("Overview"),page),"control the cuttlefish "+w);
                    Capture(output,"Animal"+w);
                    yield return Click(Named("Overview"));
                    Check(Named("Slip past").enabledInHierarchy,"return to shared course "+w);
                    yield return Click(Named("Change path"));
                    yield return Click(Named("Change path"));
                    yield return Click(Named("Change path"));
                    string target=skins.Single(x=>Hint("Match ").StartsWith("Match "+x+" "));
                    yield return Click(Named(target));
                    Capture(output,"WildHide"+w);
                    yield return Click(Named("Slip past"));
                    yield return new WaitForSecondsRealtime(.78f);
                    Capture(output,"WildPass"+w);
                    yield return Click(Named("Sweep"));
                    string bank=new[]{"Port","Centre","Starboard"}.Single(x=>Hint("Pressure lifts").EndsWith(" "+x+"."));
                    yield return Click(Named(bank));
                    yield return new WaitForSecondsRealtime(1.06f);
                    Capture(output,"WildBank"+w);
                    yield return Click(Named("Dig"));
                    yield return Click(Named("Call"));
                    string echo=Hint("The echo returns");
                    int count=Enumerable.Range(1,3).Single(n=>echo.EndsWith(" "+n+(n==1?" beat.":" beats.")));
                    yield return Click(Named(count==1?"1 beat":count+" beats"));
                    yield return new WaitForSecondsRealtime(1.13f);
                    Capture(output,"WildCall"+w);
                    yield return Click(Named("Reply"));
                    yield return Click(Named("Field notes"));
                    Check(Hint("Cuttlefish").Contains("3 seen"),"three notes after migration "+w);
                    yield return Click(Named("Previous"));
                    yield return Click(Named("Next"));
                    Capture(output,"WildRead"+w);
                    yield return Click(Named("Back to pod"));
                    Check(Named("Replay").enabledInHierarchy,"journal returns to the same trip "+w);
                }
                yield return Click(Named("Rotate"));
                yield return Click(Named("End voyage"));
                yield return Click(Named("Back to title"));
                Check(Root.Q("expansion-shelf")==null && Inside(Root.Q<Button>("expansions"),Root) &&
                    Camera.allCamerasCount==cameras && Live()==starting && !GameObject.Find("Expansion studio"),$"camera and target released {visit}, targets {Live()}, cameras {Camera.allCamerasCount}/{cameras}");
                visit++;
            }
            yield return Click(Root.Q<Button>("settings"));
            Check(Inside(Root.Q<Button>("graphics-back"),Root),"settings after preview "+w);
            yield return Click(Root.Q<Button>("graphics-back"));
            panel.panelSettings.targetTexture=null;
            output.Release();Destroy(output);
        }
        Check(!(bool)field.GetValue(inactive) && !inactive.Busy,"offline at exit");
        Debug.Log("TITLE DONE "+count+" checks, "+failed+" failed.");
        EditorApplication.Exit(failed==0?0:1);
    }
}
#endif

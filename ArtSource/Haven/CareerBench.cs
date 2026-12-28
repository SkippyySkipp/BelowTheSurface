#if UNITY_EDITOR
// Copy into a disposable QA project's Assets folder alongside the runtime,
// outside Editor. Launch with -careerBench, open an empty unsaved scene and
// enter Play mode. Tools > Below The Surface > Offline careers.
// No platform identity, license, world slot, purchase or PlayerPrefs writes.
using System;
using BelowTheSurface.Multiplayer;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

public sealed class CareerBench : EditorWindow
{
    const string Menu="Tools/Below The Surface/Offline careers";
    const string Isolated="UnchartedIsolatedQA";
    const string Prefix="UnchartedIsolatedQA.CareerBench.v1.";
    static bool Requested=>Application.isEditor && PlayerSettings.companyName==Isolated &&
        Application.companyName==Isolated && Array.IndexOf(Environment.GetCommandLineArgs(),"-careerBench")>=0;
    static bool Offline=>Requested && Application.isPlaying && EditorApplication.isPlaying &&
        SceneManager.sceneCount==1 && string.IsNullOrEmpty(SceneManager.GetActiveScene().path) &&
        !SteamDiveLobby.Active && !Object.FindAnyObjectByType<SteamDiveLobby>(FindObjectsInactive.Include) &&
        !Object.FindAnyObjectByType<CoopSession>(FindObjectsInactive.Include);

    [MenuItem(Menu,true)] static bool Visible()=>Requested;
    [MenuItem(Menu)] static void Open()
    {
        if(!Requested)return;
        var window=GetWindow<CareerBench>("Offline careers");
        window.minSize=new Vector2(730,500);
    }
    int game,model;
    [NonSerialized] PackRun run;
    [NonSerialized] CoopSession.PackVista view;
    [NonSerialized] GameObject room;
    [NonSerialized] Camera lens;
    [NonSerialized] RenderTexture target;
    double tick;
    bool asGuest;
    string Key=>Prefix+game;
    void OnEnable()=>EditorApplication.playModeStateChanged+=ChangeMode;
    void OnDisable()
    {
        EditorApplication.playModeStateChanged-=ChangeMode;
        CloseRoom();
    }
    void ChangeMode(PlayModeStateChange state)
    {
        if(state==PlayModeStateChange.ExitingPlayMode)CloseRoom();
    }
    void CloseRoom()
    {
        if(lens){lens.enabled=false;lens.targetTexture=null;}
        if(room)
        {
            room.SetActive(false);
            view?.Dispose();
            Destroy(room);
        }
        if(target){target.Release();DestroyImmediate(target);}
        view=null;run=null;room=null;lens=null;target=null;
    }
    void Stage(PackRun next)
    {
        if(!Offline || next==null || next.game!=game || next.trial || !next.Sane || next.done!=(next.leg==6))return;
        CloseRoom();
        run=next;
        run.OpenPark();
        room=new GameObject("Offline career preview"){hideFlags=HideFlags.DontSave};
        room.transform.position=Vector3.up*4860;
        lens=new GameObject("Studio camera").AddComponent<Camera>();
        lens.transform.SetParent(room.transform,false);
        lens.clearFlags=CameraClearFlags.SolidColor;
        lens.backgroundColor=new Color(.027f,.121f,.158f);
        lens.nearClipPlane=.023f;
        target=new RenderTexture(1464,608,24){hideFlags=HideFlags.DontSave};
        target.Create();
        lens.targetTexture=target;
        tick=EditorApplication.timeSinceStartup;
        view=new CoopSession.PackVista(room.transform,lens,run);
        Checkpoint();
    }
    void Checkpoint()
    {
        if(!Offline || run==null || run.game!=game || run.trial || !run.Sane)return;
        SessionState.SetString(Key,JsonUtility.ToJson(run));
    }
    void Update()
    {
        if(run==null)return;
        if(!room || !lens || !Offline){CloseRoom();Repaint();return;}
        double now=EditorApplication.timeSinceStartup;
        view.Draw(run,Mathf.Clamp((float)(now-tick),0,.1f));
        tick=now;
        Repaint();
    }
    void OnGUI()
    {
        EditorGUILayout.HelpBox("Offline simulation only. Each pack resumes in this Editor session. Closing the Editor clears all test progress.",MessageType.Info);
        if(!Offline)
        {
            EditorGUILayout.HelpBox("Use -careerBench in UnchartedIsolatedQA, open an empty unsaved scene and enter Play mode. No Steam or multiplayer component may be present.",MessageType.Warning);
            return;
        }
        int pick=EditorGUILayout.Popup("Expansion",game,TidalShelf.Titles);
        if(pick!=game){CloseRoom();game=pick;asGuest=false;return;}
        if(run==null)
        {
            string saved=SessionState.GetString(Key,"");
            if(saved.Length==0)
            {
                model=EditorGUILayout.IntSlider("Design",model,0,26);
                if(GUILayout.Button("Start offline simulation"))
                    Stage(new PackRun{game=game,model=model,version=1,seed=31+83*game+7*model});
            }
            else
            {
                if(GUILayout.Button("Resume this test voyage"))Stage(JsonUtility.FromJson<PackRun>(saved));
                if(GUILayout.Button("Discard this test voyage"))SessionState.EraseString(Key);
            }
            return;
        }
        var size=GUILayoutUtility.GetAspectRect(1464f/608f,GUILayout.MaxHeight(Mathf.Max(180,position.height-285)));
        GUI.DrawTexture(size,target,ScaleMode.ScaleToFit,false);
        GUILayout.Label(run.Status(),EditorStyles.boldLabel);
        GUILayout.Label(run.Guide(),EditorStyles.wordWrappedLabel);
        GUILayout.Label(run.Charting?run.ChartHelp:run.passage!=0?run.RouteNote:run.Place,EditorStyles.wordWrappedLabel);
        GUILayout.Label(view.Subtitle??(run.Report.Length>0?run.Report:run.Details),EditorStyles.wordWrappedLabel);
        int key=-1;
        using(new EditorGUILayout.HorizontalScope())
        {
            var options=run.Actions();
            for(int i=0;i<options.Length;i++)
                if(options[i].Length>0 && GUILayout.Button((i+1)+"   "+options[i]))key=i;
        }
        using(new EditorGUILayout.HorizontalScope())
        {
            asGuest=GUILayout.Toggle(asGuest,"Use guest permissions");
            if(GUILayout.Button("Orbit"))view.Orbit(.52f);
            if(GUILayout.Button("Leave preview")){CloseRoom();return;}
        }
        if(key<0 || !Offline)return;
        if(!run.Act(key,!asGuest)){ShowNotification(new GUIContent("This action is unavailable."));return;}
        if(view.design!=run.model)Stage(run);
        else Checkpoint();
    }
}
#endif

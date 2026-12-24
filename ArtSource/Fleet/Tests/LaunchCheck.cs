#if UNITY_EDITOR
using System.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using BelowTheSurface.Player;
using BelowTheSurface.Ocean;
using BelowTheSurface.Multiplayer;
using Voyage = BelowTheSurface.Multiplayer.SteamDiveLobby.Voyage;

public sealed class LaunchCheck : MonoBehaviour
{
    public static void Run()
    {
        if(PlayerSettings.companyName!="BTSIsolatedQA" || !Application.isBatchMode)
            throw new System.InvalidOperationException("Only use an isolated batch test project.");
        SessionState.SetBool("launchCheck",true);
        EditorSceneManager.OpenScene("Assets/Scenes/LoadingScreen.unity");
        EditorApplication.EnterPlaymode();
    }

    [RuntimeInitializeOnLoadMethod]
    static void Setup()
    {
        if(!SessionState.GetBool("launchCheck",false))return;
        SessionState.EraseBool("launchCheck");
        if(Application.companyName!="BTSIsolatedQA" || !Application.isBatchMode ||
            !Resources.Load<TextAsset>("SteamMultiplayer").text.Contains("\"appId\": 480"))
            throw new System.InvalidOperationException("Requires Steam test app and isolated saves.");
        string generation=".launch"+System.Guid.NewGuid().ToString("N");
        foreach(int slot in new[]{0,101,102,111,112,113,121,122,123,131,132,133})
        {
            PlayerPrefs.SetString(DiveDisplay.SlotRoot(slot)+".generation",generation);
            if(slot<=102)PlayerPrefs.SetInt(DiveDisplay.SlotKey(slot)+".inventory.used",1);
        }
        var runner=new GameObject("Launch check");
        DontDestroyOnLoad(runner);
        runner.AddComponent<DiveDisplay>();
        runner.AddComponent<LaunchCheck>();
    }

    float timeout;
    void Update()
    {
        if(timeout>0 && Time.realtimeSinceStartup>timeout)
        {
            Debug.LogError("LAUNCH timeout");
            EditorApplication.Exit(4);
        }
    }

    VisualElement Menu=>GameObject.Find("Lantern Watch").GetComponent<UIDocument>().rootVisualElement;
    IEnumerator Press(string id)
    {
        var button=Menu.Q<Button>(id);
        Debug.Log("LAUNCH click "+id+" "+button.text+" enabled="+button.enabledInHierarchy);
        if(button.parent.ClassListContains("hidden") || !button.enabledInHierarchy)
            throw new System.InvalidOperationException("No available button "+id);
        // Invoke the registered UI Toolkit callback directly in a batch player without focus.
        var field=typeof(Clickable).GetField("clicked",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
        ((System.Action)field.GetValue(button.clickable)).Invoke();
        yield return null;
        yield return null;
    }

    IEnumerator Start()
    {
        timeout=Time.realtimeSinceStartup+120;
        for(int i=0;i<12;i++)yield return null;
        for(int seed=-128;seed<128;seed++)
        {
            const float season=810;
            for(int second=0;second<=300;second++)
                if(new PelagicClimate(seed,second,.375f+second/1200f,season).mist!=0)
                    throw new System.InvalidOperationException("Early fog for seed "+seed+" at "+second);
            var summer=new PelagicClimate(seed,0,.375f,season);
            var autumn=new PelagicClimate(seed,season,1,season);
            var winter=new PelagicClimate(seed,2*season,2,season);
            var thaw=new PelagicClimate(seed,3*season,3,season);
            if(summer.season!=1 || summer.winter!=0 || autumn.season!=2 || autumn.winter!=0 ||
                winter.winter<.99f || thaw.season!=0 || thaw.winter!=0)
                throw new System.InvalidOperationException("Unexpected season progression for seed "+seed);
        }
        Debug.Log("LAUNCH fog-free first five minutes, summer start, winter and thaw passed for 256 seeds");
        // Launch both multiplayer modes with untouched Story slots and no completion reward.
        yield return Load(Voyage.Cooperative,121,"host","free","cooperative","slot0");
        string cooperative=PlayerPrefs.GetString(DiveDisplay.SlotKey(121)+".worldId");
        yield return Back();
        yield return Load(Voyage.Cooperative,121,"host","free","cooperative","slot0");
        if(cooperative.Length!=32 || cooperative!=PlayerPrefs.GetString(DiveDisplay.SlotKey(121)+".worldId"))
            throw new System.InvalidOperationException("Cooperative world was replaced");
        yield return Back();
        yield return Press("host");
        yield return Press("free");
        yield return Press("competitive");
        var start=Menu.Q("saves").Q<Button>();
        if(start.name!="new-competition" || start.text!="Start Game")
            throw new System.InvalidOperationException("Start Game must be first in Competitive");
        if(!Menu.Q<Button>("slot0").ClassListContains("hidden"))
            throw new System.InvalidOperationException("Empty slots should not appear under Your Worlds");
        yield return Load(Voyage.Competitive,131,"new-competition");
        string competition=PlayerPrefs.GetString(DiveDisplay.SlotKey(131)+".worldId");
        yield return Back();
        yield return Load(Voyage.Competitive,131,"host","free","competitive","slot0");
        if(competition.Length!=32 || competition!=PlayerPrefs.GetString(DiveDisplay.SlotKey(131)+".worldId"))
            throw new System.InvalidOperationException("Competitive world was replaced");
        yield return Back();
        if(DiveDisplay.HasWorld(111) || DiveDisplay.HasWorld(112) || DiveDisplay.HasWorld(113))
            throw new System.InvalidOperationException("Multiplayer modified a Story slot");
        yield return Load(Voyage.Story,111,"host","story","slot0");
        string first=PlayerPrefs.GetString(DiveDisplay.SlotKey(111)+".worldId");
        yield return Back();
        yield return Load(Voyage.Story,111,"host","continue","more-saves","slot0");
        if(first.Length!=32 || first!=PlayerPrefs.GetString(DiveDisplay.SlotKey(111)+".worldId"))
            throw new System.InvalidOperationException("Continue replaced the world");
        yield return Back();
        if(PlayerPrefs.HasKey(DiveDisplay.SlotKey(0)+".mode"))
            throw new System.InvalidOperationException("An unrelated save was modified");
        yield return Load(Voyage.Legacy,0,"host","continue","slot0");
        Debug.Log("LAUNCH all routes passed");
        EditorApplication.Exit(0);
    }

    IEnumerator Back()
    {
        var session=FindAnyObjectByType<CoopSession>();
        typeof(CoopSession).GetMethod("ReturnToMenu",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
            .Invoke(session,null);
        while(SceneManager.GetActiveScene().name!="LoadingScreen")yield return null;
        for(int n=0;n<12;n++)yield return null;
    }

    IEnumerator Load(Voyage mode,int expected,params string[] actions)
    {
        foreach(var action in actions)yield return Press(action);
        for(int i=0;i<220;i++)
        {
            yield return new WaitForSecondsRealtime(.1f);
            if(SceneManager.GetActiveScene().name=="OceanTest")break;
            if(!SteamDiveLobby.Active.Busy && !DiveDisplay.Active.IsLoading)break;
        }
        for(int i=0;i<75;i++)yield return null;
        var steam=SteamDiveLobby.Active;
        Debug.Log("LAUNCH scene="+SceneManager.GetActiveScene().name+" hosting="+steam.Hosting+
            " slot="+DiveDisplay.SaveSlot+" mode="+steam.Mode+" status="+steam.Status);
        if(SceneManager.GetActiveScene().name!="OceanTest")
        {
            Debug.LogError("LAUNCH home message "+Menu.Q<Label>("steam-status").text+" / "+Menu.Q<Label>("slot-status")?.text);
            EditorApplication.Exit(2);
            yield break;
        }
        var ocean=OceanRenderer.Active;
        if(!ocean || !ocean.HasFloor || ocean.Climate.season!=1 || ocean.Climate.winter!=0 || ocean.Climate.mist!=0 ||
            ocean.SolarSeconds<0 || ocean.SolarSeconds>Time.timeSinceLevelLoad+.1f)
            throw new System.InvalidOperationException("Voyage did not start in clear summer weather "+mode);
        var session=FindAnyObjectByType<CoopSession>();
        bool loaded=steam.Hosting && steam.Mode==mode && DiveDisplay.SaveSlot==expected &&
            session && session.isActiveAndEnabled && FindAnyObjectByType<BoatTestPlayer>() &&
            PlayerPrefs.HasKey(DiveDisplay.SlotKey(expected)+".inventory.steam.host") &&
            DiveDisplay.SavedMode(expected)==(int)mode;
        Debug.Log("LAUNCH result="+loaded);
        if(!loaded) throw new System.InvalidOperationException("Could not load "+mode);
        if(mode is Voyage.Cooperative or Voyage.Competitive)
        {
            if(!steam.HasLobby || steam.Archive.FreeSeas)
                throw new System.InvalidOperationException("Expected a private lobby without story rewards");
            const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            typeof(CoopSession).GetMethod("OpenPanel",flags).Invoke(session,null);
            var pause=(VisualElement)typeof(CoopSession).GetField("actions",flags).GetValue(session);
            var invite=pause.Query<Button>().Where(b=>b.text=="Invite Steam Friend").First();
            if(invite==null || !invite.enabledInHierarchy)
                throw new System.InvalidOperationException("Steam friend invitation unavailable in "+mode);
            // Open the picker only. Never activate a friend's row during automation.
            var clicked=typeof(Clickable).GetField("clicked",flags);
            ((System.Action)clicked.GetValue(invite.clickable)).Invoke();
            if(pause.Q<ScrollView>()==null)
                throw new System.InvalidOperationException("Steam friend list did not open");
            typeof(CoopSession).GetMethod("ClosePanel",flags).Invoke(session,null);
            Debug.Log("LAUNCH friend picker opened without Story completion in "+mode);
        }
    }
}
#endif

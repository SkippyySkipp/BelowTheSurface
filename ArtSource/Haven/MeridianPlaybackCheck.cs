#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Real asynchronous Resources loads and AudioSource scheduling. Run only in the offline QA copy.
public sealed class MeridianPlaybackCheck : MonoBehaviour
{
    const string Key="Uncharted.Check.Playback",Company="UnchartedIsolatedQA";
    public static void Run()
    {
        if(!Application.isBatchMode || PlayerSettings.companyName!=Company)
            throw new InvalidOperationException("Use an isolated captain project.");
        EditorApplication.delayCall+=()=>EditorApplication.delayCall+=()=>
        {
            SessionState.SetBool(Key,true);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            EditorApplication.EnterPlaymode();
        };
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Prepare()
    {
        if(!SessionState.GetBool(Key,false))return;
        SessionState.EraseBool(Key);
        if(!Application.isBatchMode || Application.companyName!=Company)return;
        var obj=new GameObject("Private dialogue test",typeof(AudioListener),typeof(MeridianPlaybackCheck));
        DontDestroyOnLoad(obj);
    }

    readonly MeridianDialogue bus=new();
    int count;
    void Expect(bool ok,string label)
    {
        if(!ok)throw new InvalidOperationException(label);
        count++;
    }
    IEnumerator Start()
    {
        float initial=AudioListener.volume;
        var data=new[]{MeridianDialogue.MuteKey,MeridianDialogue.TextKey};
        int[] prefs=data.Select(k=>PlayerPrefs.GetInt(k,-1)).ToArray();
        bool existed=PlayerPrefs.HasKey(MeridianDialogue.VolumeKey);
        float vol=MeridianDialogue.Volume;
        var run=Study();
        int code=0;
        while(true)
        {
            try{if(!run.MoveNext())break;}
            catch(Exception e){Debug.LogException(e);code=2;break;}
            yield return run.Current;
        }
        bus.Release();
        AudioListener.volume=initial;
        if(existed)PlayerPrefs.SetFloat(MeridianDialogue.VolumeKey,vol);
        else PlayerPrefs.DeleteKey(MeridianDialogue.VolumeKey);
        for(int i=0;i<prefs.Length;i++)
            if(prefs[i]<0)PlayerPrefs.DeleteKey(data[i]);else PlayerPrefs.SetInt(data[i],prefs[i]);
        PlayerPrefs.Save();
        yield return null;
        if(code==0)Debug.Log("MERIDIAN PLAYBACK PASS "+count);
        EditorApplication.Exit(code);
    }

    IEnumerator Study()
    {
        // Keep the test quiet while exercising the real bus in Play Mode.
        AudioListener.volume=.001f;
        PlayerPrefs.SetFloat(MeridianDialogue.VolumeKey,.63f);
        PlayerPrefs.SetInt(MeridianDialogue.MuteKey,0);
        PlayerPrefs.SetInt(MeridianDialogue.TextKey,0);
        var cast=MeridianCast.Read().entries;
        var story=JsonUtility.FromJson<CoopSession.SignalScript>(Resources.Load<TextAsset>("LastSignal/Script").text);
        var movie=story.scenes[0];
        bus.Prepare(movie,0);
        foreach(var t in cast)
        {
            var scene=Array.Find(story.scenes,c=>c.id==t.chapter);
            var cue=Array.Find(scene.cues,c=>c.voice==t.id);
            void At(float elapsed,bool pause=false)=>bus.Tick(transform,t.id,t.text,elapsed,pause,cue);
            if(!t.imported)
            {
                At(.25f);
                Expect(bus.ShowText && !bus.Speaking && bus.Jaw==0 && !bus.HasNarration,"missing "+t.id);
                continue;
            }
            bus.Warm(t.id);
            float limit=Time.realtimeSinceStartup+8;
            do
            {
                yield return null;
                At(0);
            }while(!bus.HasNarration && Time.realtimeSinceStartup<limit);
            var src=GetComponentInChildren<AudioSource>();
            Expect(src && src.clip && bus.HasNarration && !bus.ShowText,"async lead "+t.id);
            if(t.offset>0)Expect(!bus.Speaking && bus.Jaw==0,"scheduled silence "+t.id);
            At(0,true);
            Expect(!src.isPlaying && !bus.Speaking && !bus.ShowText,"cancel schedule "+t.id);
            At(t.offset+.35f*t.duration);
            Expect(bus.Speaking && Mathf.Abs(src.volume-.63f)<.001f && !bus.ShowText,"seek "+t.id);
            Expect(src.GetComponent<AudioLowPassFilter>().enabled==(t.mix!="room") &&
                src.GetComponent<AudioEchoFilter>().enabled==(t.mix=="room"),"perspective "+t.id);
            At(t.offset+.35f*t.duration,true);
            Expect(!src.isPlaying && !bus.Speaking,"pause "+t.id);
            At(t.offset+.6f*t.duration);
            Expect(bus.Speaking && DiveAudio.DialogueBed<1,"resume "+t.id);
            PlayerPrefs.SetInt(MeridianDialogue.MuteKey,1);
            At(t.offset+.65f*t.duration);
            Expect(src.volume==0 && !bus.Speaking && bus.ShowText && MeridianDialogue.Volume==.63f,"mute "+t.id);
            PlayerPrefs.SetInt(MeridianDialogue.MuteKey,0);
            AudioListener.volume=0;
            At(t.offset+.7f*t.duration);
            Expect(bus.ShowText && !bus.Speaking,"master mute "+t.id);
            AudioListener.volume=.001f;
            PlayerPrefs.SetInt(MeridianDialogue.TextKey,1);
            At(t.offset+.75f*t.duration);
            Expect(src.volume>0 && bus.ShowText && bus.Speaking,"captions "+t.id);
            PlayerPrefs.SetInt(MeridianDialogue.TextKey,0);
            if(t.duration+t.offset+.01f<t.end-t.start)
            {
                At(t.duration+t.offset+.01f);
                Expect(!src.clip && !bus.Speaking && !bus.ShowText && bus.Jaw==0,"tail "+t.id);
            }
            At(t.end-t.start);
            Expect(!src.clip && !bus.Speaking && bus.ShowText,"finished "+t.id);
            if(cue!=null)
            {
                var stale=new CoopSession.Caption{speaker=cue.speaker,voice=cue.voice,text=cue.text,at=cue.at,until=cue.until+.01f};
                bus.Tick(transform,t.id,t.text,.35f,false,stale);
                Expect(!src.clip && bus.ShowText,"changed edit "+t.id);
            }
        }
        var first=cast.FirstOrDefault(c=>c.imported && c.offset>.1f);
        if(first!=null)
        {
            bus.Warm(first.id);
            float until=Time.realtimeSinceStartup+8;
            do
            {
                yield return null;
                bus.Tick(transform,first.id,first.text,0,false);
            }while(!bus.HasNarration && Time.realtimeSinceStartup<until);
            Expect(bus.HasNarration,"reload after eviction");
            float start=Time.unscaledTime;
            while(Time.unscaledTime-start<first.offset+.18f)
            {
                bus.Tick(transform,first.id,first.text,Time.unscaledTime-start,false);
                yield return null;
            }
            Expect(bus.Speaking && !bus.ShowText,"scheduled lead into speech");
            var player=GetComponentInChildren<AudioSource>();
            Expect(player.isPlaying && player.timeSamples>0 && player.timeSamples<first.duration*48000,"PCM clock advances");
            Debug.Log("MERIDIAN playback output frames "+player.timeSamples);
        }
        bus.Silence();
        Expect(bus.Jaw==0 && !bus.Speaking && bus.ShowText && DiveAudio.DialogueBed==1,"skip and mix reset");
    }
}
#endif

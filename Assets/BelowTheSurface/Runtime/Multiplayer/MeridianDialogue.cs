using System;
using System.Collections.Generic;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    // One local voice bus. Its clock comes from the screening or receiver, never from a peer's clip.
    [Serializable] public sealed class MeridianTake
    {
        public string chapter, id, role, actor, text, previous, direction, stem, revision, mix;
        public bool cleared, imported;
        public float start, end, offset, duration;
        public float[] jaw;
        public bool Approved(string expected) => cleared && imported && text==expected && duration>0 &&
            offset>=0 && duration+offset<=end-start+.001f && stem==id+"_en" &&
            actor==(role=="Son"?"Son":"Dad");
        public float Pose(float elapsed)
        {
            if(actor!="Dad" || jaw==null || jaw.Length==0 || elapsed<0 || elapsed>=duration)return 0;
            float sample=elapsed*40;
            int i=Mathf.Min(jaw.Length-1,(int)sample);
            return Mathf.Clamp01(Mathf.Lerp(jaw[i],jaw[Mathf.Min(i+1,jaw.Length-1)],sample-i));
        }
    }

    [Serializable] public sealed class MeridianCast
    {
        public MeridianTake[] entries;
        public static MeridianCast Read()
        {
            var data=Resources.Load<TextAsset>("LastSignal/Dialogue");
            return data ? JsonUtility.FromJson<MeridianCast>(data.text) : null;
        }
    }

    internal sealed class MeridianDialogue
    {
        internal const string VolumeKey="BTS.StoryDialogue", TextKey="BTS.StoryCaptions", InstantKey="BTS.InstantDialogue";
        internal static float Volume=>Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey,.9f));
        internal static bool Subtitles=>PlayerPrefs.GetInt(TextKey,1)!=0;
        internal static bool Instant=>PlayerPrefs.GetInt(InstantKey,1)!=0;
        readonly Dictionary<string,MeridianTake> lines=new();
        readonly Dictionary<string,ResourceRequest> pending=new();
        readonly Dictionary<string,AudioClip> ready=new();
        AudioSource voice;
        AudioLowPassFilter low;
        AudioHighPassFilter high;
        string current;
        bool paused;
        bool loaded;
        float blend;
        internal float Jaw {get;private set;}
        internal bool Speaking {get;private set;}

        void Load()
        {
            if(loaded)return;
            loaded=true;
            var all=MeridianCast.Read();
            if(all?.entries==null)return;
            foreach(var line in all.entries)
                if(!string.IsNullOrEmpty(line.id) && line.Approved(line.text))lines.TryAdd(line.id,line);
        }
        internal void Warm(string id)
        {
            if(string.IsNullOrEmpty(id))return;
            Load();
            if(!lines.TryGetValue(id,out var line) || ready.ContainsKey(id) || pending.ContainsKey(id))return;
            pending[id]=Resources.LoadAsync<AudioClip>("LastSignal/Performances/"+line.stem);
        }
        internal static int Sample(float elapsed,int frequency,int samples)
        {
            if(elapsed<0 || frequency<=0 || elapsed>=samples/(float)frequency)return -1;
            return Mathf.FloorToInt(elapsed*frequency);
        }
        internal void Tick(Transform owner,string id,string text,float elapsed,bool pause)
        {
            Warm(id);
            if(id!=null && pending.TryGetValue(id,out var r) && r.isDone)
            {
                ready[id]=r.asset as AudioClip;
                pending.Remove(id);
            }
            if(id==null || !lines.TryGetValue(id,out var line) || !line.Approved(text) ||
                !ready.TryGetValue(id,out var clip) || !clip || Mathf.Abs(clip.length-line.duration)>.025f)
            {
                Silence(false);
                return;
            }
            float at=elapsed-line.offset;
            int frame=Sample(at,clip.frequency,clip.samples);
            if(frame<0){Silence(false);return;}
            if(!voice)
            {
                var go=new GameObject("Meridian • dialogue");
                go.transform.SetParent(owner,false);
                voice=go.AddComponent<AudioSource>();
                voice.playOnAwake=false;
                voice.spatialBlend=0;
                voice.priority=8;
                low=go.AddComponent<AudioLowPassFilter>();
                high=go.AddComponent<AudioHighPassFilter>();
            }
            if(current!=id)
            {
                voice.Stop();
                voice.clip=clip;
                current=id;
                low.enabled=high.enabled=line.mix!="room";
                low.cutoffFrequency=line.mix=="radio"?4700:7400;
                high.cutoffFrequency=line.mix=="radio"?190:100;
            }
            voice.volume=Volume;
            Jaw=line.Pose(at);
            Speaking=!pause && voice.volume>0 && AudioListener.volume>0;
            if(pause)
            {
                if(!paused)voice.Pause();
                paused=true;
            }
            else
            {
                if(paused){voice.UnPause();paused=false;}
                if(!voice.isPlaying || Mathf.Abs(voice.timeSamples-frame)>.115f*clip.frequency)
                {
                    voice.timeSamples=frame;
                    if(!voice.isPlaying)voice.Play();
                }
            }
            Mix(false);
        }
        void Mix(bool reset)
        {
            blend=reset?0:Mathf.MoveTowards(blend,Speaking?1:0,Time.unscaledDeltaTime*(Speaking?10:5));
            DiveAudio.DialogueBed=1-.52f*blend;
        }
        internal void Silence(bool reset=true)
        {
            if(voice && current!=null){voice.Stop();voice.clip=null;}
            current=null;
            Speaking=paused=false;
            Jaw=0;
            Mix(reset);
        }
        internal void Release()
        {
            Silence();
            if(voice)UnityEngine.Object.Destroy(voice.gameObject);
            pending.Clear();
            ready.Clear();
        }
#if UNITY_EDITOR
        internal void Fixture(MeridianTake take,AudioClip clip)
        {
            loaded=true; lines[take.id]=take;ready[take.id]=clip;
        }
#endif
    }
}

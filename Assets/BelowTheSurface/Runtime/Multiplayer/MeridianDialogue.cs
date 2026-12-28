using System;
using System.Collections.Generic;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    // One local voice bus. Its clock comes from the screening or receiver, never from a peer's clip.
    [Serializable] public sealed class MeridianTake
    {
        public string chapter, id, role, actor, text, previous, direction, stem, revision, mix, source, selected, qa;
        public bool cleared, imported;
        public float start, end, offset, duration;
        public float[] jaw;
        // Cleared tracks are human. A reviewed generated edit is playable without setting that flag.
        public bool Approved(string expected) => imported && !string.IsNullOrEmpty(expected) && text==expected &&
            (source=="generated" ? !cleared && selected=="generated" && qa=="Generated audio reviewed" :
                cleared && (string.IsNullOrEmpty(source) || source=="human" && qa=="Listening approved")) &&
            float.IsFinite(start+end+offset+duration) && start>=0 && duration>0 && offset>=0 &&
            duration+offset<=end-start+.001f && !string.IsNullOrEmpty(id) && stem==id+"_en" &&
            actor==(role=="Son"?"Son":"Dad") && (actor=="Son")==id.Contains("_SON_");
        public float Pose(float elapsed)
        {
            if(actor!="Dad" || !float.IsFinite(elapsed) || jaw==null || jaw.Length==0 || elapsed<0 || elapsed>=duration)return 0;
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
        internal const string MuteKey="BTS.StoryMute", VolumeKey="BTS.StoryDialogue", TextKey="BTS.StoryCaptions", InstantKey="BTS.InstantDialogue";
        internal static float Volume=>Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey,.9f));
        internal static bool Muted=>PlayerPrefs.GetInt(MuteKey,0)!=0;
        internal static bool Subtitles=>PlayerPrefs.GetInt(TextKey,1)!=0;
        internal static bool Instant=>PlayerPrefs.GetInt(InstantKey,1)!=0;
        readonly Dictionary<string,MeridianTake> lines=new();
        readonly Dictionary<string,ResourceRequest> pending=new();
        readonly Dictionary<string,AudioClip> ready=new();
        AudioSource voice;
        AudioLowPassFilter low;
        AudioHighPassFilter high;
        AudioEchoFilter room;
        string current;
        // Main thread handles at most the current cue plus a short look-ahead.
        const int CacheSize=5;
        readonly Queue<string> order=new();
        double? scheduled;
        bool paused;
        bool loaded;
        float blend;
        internal float Jaw {get;private set;}
        internal bool Speaking {get;private set;}
        internal bool HasNarration {get;private set;}
        internal bool ShowText=>Subtitles || !HasNarration;

        void Load()
        {
            if(loaded)return;
            loaded=true;
            var all=MeridianCast.Read();
            if(all?.entries==null)return;
            var seen=new HashSet<string>();
            foreach(var line in all.entries)
            {
                if(line==null || string.IsNullOrEmpty(line.id))continue;
                if(!seen.Add(line.id)){lines.Remove(line.id);continue;}
                if(line.Approved(line.text))lines.Add(line.id,line);
            }
        }
        internal void Prepare(CoopSession.Chapter scene,float time)
        {
            int remaining=3;
            foreach(var cue in scene.cues)
                if(cue.until>time && Warm(cue.voice) && --remaining==0)break;
        }
        internal bool Warm(string id)
        {
            if(string.IsNullOrEmpty(id))return false;
            Load();
            if(!lines.TryGetValue(id,out var line))return false;
            if(ready.ContainsKey(id))return true;
            if(!pending.TryGetValue(id,out var request))
            {
                if(order.Count>=CacheSize)
                {
                    string oldest=order.Dequeue();
                    if(oldest==current){order.Enqueue(oldest);oldest=order.Dequeue();}
                    ready.Remove(oldest);
                    pending.Remove(oldest);
                }
                order.Enqueue(id);
                pending[id]=request=Resources.LoadAsync<AudioClip>("LastSignal/Performances/"+line.stem);
            }
            if(request.isDone)
            {
                ready[id]=request.asset as AudioClip;
                pending.Remove(id);
            }
            return true;
        }
        internal static int Sample(float elapsed,int frequency,int samples)
        {
            if(!float.IsFinite(elapsed) || elapsed<0 || frequency<=0 || elapsed>=samples/(float)frequency)return -1;
            return Mathf.FloorToInt(elapsed*frequency);
        }
        internal void Tick(Transform owner,string id,string text,float elapsed,bool pause,CoopSession.Caption cue=null)
        {
            if(!Warm(id) || !lines.TryGetValue(id,out var line) || !line.Approved(text) ||
                !float.IsFinite(elapsed) || elapsed<0 || elapsed>=line.end-line.start ||
                (cue!=null && (cue.voice!=id || cue.speaker!=line.role || cue.at!=line.start || cue.until!=line.end)) ||
                !ready.TryGetValue(id,out var clip) || !clip || clip.channels!=1 || clip.frequency!=48000 ||
                clip.loadState!=AudioDataLoadState.Loaded || Mathf.Abs(clip.length-line.duration)>.001f)
            {
                Silence(false);
                return;
            }
            // Keep subtitles stable for the whole edit, including the breaths before and after the WAV.
            float volume=Muted?0:Volume;
            HasNarration=volume>0 && AudioListener.volume>0;
            float at=elapsed-line.offset;
            int frame=Sample(at,clip.frequency,clip.samples);
            if(at>=0 && frame<0)
            {
                StopClip();
                Mix(false);
                return;
            }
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
                // A single quiet early reflection. Radio and recorder keep a dry, narrow perspective.
                room=go.AddComponent<AudioEchoFilter>();
                room.delay=23;
                room.decayRatio=.055f;
                room.wetMix=.038f;
                room.dryMix=1;
            }
            if(current!=id)
            {
                voice.Stop();
                voice.clip=clip;
                current=id;
                scheduled=null;
                paused=false;
                room.enabled=line.mix=="room";
                low.enabled=high.enabled=!room.enabled;
                low.cutoffFrequency=line.mix=="radio"?4700:7400;
                high.cutoffFrequency=line.mix=="radio"?190:100;
            }
            voice.volume=volume;
            Jaw=line.Pose(at);
            Speaking=HasNarration && !pause && frame>=0;
            if(pause)
            {
                if(!paused)voice.Stop();
                paused=true;
                scheduled=null;
            }
            else if(at<0)
            {
                // Schedule before the first phoneme. A backwards seek must cancel the old start.
                double target=AudioSettings.dspTime-at;
                if(!scheduled.HasValue || Math.Abs(scheduled.Value-target)>.075)
                {
                    voice.Stop();
                    if(Application.isPlaying)voice.PlayScheduled(target);
                    scheduled=target;
                }
                paused=false;
            }
            else
            {
                bool waiting=scheduled.HasValue && AudioSettings.dspTime<scheduled.Value &&
                    scheduled.Value-AudioSettings.dspTime<.075 && at<.075f;
                if(!waiting)
                {
                    if(scheduled.HasValue && scheduled.Value>AudioSettings.dspTime)voice.Stop();
                    scheduled=null;
                    if(paused || !voice.isPlaying || Mathf.Abs(voice.timeSamples-frame)>.115f*clip.frequency)
                    {
                        voice.timeSamples=frame;
                        if(!voice.isPlaying)voice.Play();
                    }
                    paused=false;
                }
            }
            Mix(false);
        }
        void Mix(bool reset)
        {
            blend=reset?0:Mathf.MoveTowards(blend,Speaking?1:0,Time.unscaledDeltaTime*(Speaking?10:5));
            DiveAudio.DialogueBed=1-.52f*blend;
        }
        void StopClip()
        {
            if(voice && current!=null){voice.Stop();voice.clip=null;}
            current=null;
            scheduled=null;
            Speaking=paused=false;
            Jaw=0;
        }
        internal void Silence(bool reset=true)
        {
            StopClip();
            HasNarration=false;
            if(reset){pending.Clear();ready.Clear();order.Clear();}
            Mix(reset);
        }
        internal void Release()
        {
            Silence();
            if(voice)UnityEngine.Object.Destroy(voice.gameObject);
            lines.Clear();
            loaded=false;
        }
#if UNITY_EDITOR
        internal void Fixture(MeridianTake take,AudioClip clip)
        {
            loaded=true; lines[take.id]=take;ready[take.id]=clip;
        }
#endif
    }
}

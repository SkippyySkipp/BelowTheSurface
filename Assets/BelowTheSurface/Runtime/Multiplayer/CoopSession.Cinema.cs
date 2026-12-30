using System;
using System.Collections.Generic;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        internal const int RegattaChapter=6;
        internal const string RegattaId="regatta";
        [Serializable] internal sealed class SignalScript
        {
            public Chapter[] scenes=Array.Empty<Chapter>();
            public Fragment[] fragments=Array.Empty<Fragment>();
        }
        [Serializable] internal sealed class Fragment
        {
            public int tier=0;
            public string text="";
        }
        [Serializable] internal sealed class Clue
        {
            public string name="",text="";
        }
        [Serializable] internal sealed class Chapter
        {
            public string id="",site="",action="",transmission="";
            public int tier=1, duration=0;
            public Clue[] clues=Array.Empty<Clue>();
            public Caption[] cues=Array.Empty<Caption>();
            public Shot[] shots=Array.Empty<Shot>();

            internal float SourceTime(float seconds)
            {
                for(int i=shots.Length-1;i>=0;i--)
                    if(seconds>=shots[i].at)return shots[i].source+(seconds-shots[i].at);
                return seconds;
            }

            internal float NextLine(float seconds)
            {
                foreach(var cue in cues)if(cue.at>seconds)return cue.at;
                return duration;
            }
        }
        [Serializable] internal sealed class Shot
        {
            public float at=0,source=0;
        }
        [Serializable] internal sealed class Caption
        {
            public string text="",speaker="",voice="";
            public float at=0,until=0;
        }
        [Serializable] internal sealed class Journal
        {
            public List<string> completed=new();
            public string tuned="",recovered="";
            public int lastFragment;
            public List<int> recordings=new();
            public List<string> evidence=new();

            internal Fragment NextRecording(SignalScript script,int chapter,int suit)
            {
                if(chapter<=0 || chapter>=script.scenes.Length || suit>=script.scenes[chapter].tier)return null;
                int previous=script.scenes[chapter-1].tier;
                Fragment next=null;
                foreach(var f in script.fragments)
                    if(f.tier>previous && f.tier<=suit && recordings?.Contains(f.tier)!=true &&
                        (next==null || f.tier<next.tier))next=f;
                return next;
            }

            // Tuning a main signal should never require playing every optional
            // message first. Keep missed logs in Clues, including on old saves.
            internal void ArchiveRecordings(SignalScript script)
            {
                recordings??=new();
                if(lastFragment>0 && !recordings.Contains(lastFragment))recordings.Add(lastFragment);
                int through=0;
                foreach(var scene in script.scenes)
                    if(completed.Contains(scene.id) || scene.id==tuned || scene.id==recovered)
                        through=Math.Max(through,scene.tier);
                foreach(var f in script.fragments)
                    if(f.tier<through && !recordings.Contains(f.tier))recordings.Add(f.tier);
            }

            internal void Tune(Chapter scene)
            {
                tuned=scene.id;
            }
            internal int Found(Chapter scene)
            {
                int count=0;
                if(evidence!=null)
                    while(count<scene.clues.Length && evidence.Contains(scene.id+"/"+count))count++;
                return count;
            }
            internal bool Collect(Chapter scene,int index)
            {
                if(tuned!=scene.id || recovered==scene.id || Found(scene)!=index || index>=scene.clues.Length)return false;
                evidence??=new List<string>();
                evidence.Add(scene.id+"/"+index);
                return true;
            }

            internal bool Recover(Chapter scene)
            {
                if(tuned!=scene.id || recovered==scene.id || Found(scene)!=scene.clues.Length)return false;
                recovered=scene.id;
                return true;
            }

            // Older saves can contain a whole queue of unvisited scenes from suit purchases.
            // Only a completed film or an actual dive receipt advances the story.
            internal int Next(SignalScript script) =>
                Array.FindIndex(script.scenes,c=>c.id==RegattaId?
                    storyComplete && regatta==7 && recovered==RegattaId:!completed.Contains(c.id));
            internal bool CanScreen(Chapter chapter,int tier) =>
                tier>=chapter.tier && (chapter.id=="intro" || recovered==chapter.id) &&
                (chapter.id==RegattaId?storyComplete && regatta==7:!completed.Contains(chapter.id));
            public bool storyComplete;
            public int regatta;
            internal bool Finished=>completed.Contains(RegattaId);
            internal bool Windable=>regatta==7 && storyComplete && completed.Contains("finale") && string.IsNullOrEmpty(recovered);
            internal bool Remember(Inventory.HarborLog h)
            {
                if(h==null)return false;
                int old=regatta;
                if(h.returnPlan)regatta|=1;
                if(h.morrowRecords==7)regatta|=2;
                if(h.litany==3)regatta|=4;
                return old!=regatta;
            }
            internal string Hint=>(regatta&1)==0?"A red thread on the Petrel safe. Dad taught me that knot.":
                (regatta&2)==0?"In Morrow’s photographs, look for the same red loop.":
                (regatta&4)==0?"Two small boats beneath the three lights at Oriel.":
                !storyComplete?"The knot is mine. I need to find Dad first.":
                recovered==RegattaId?"Both lights are on. Stop the boat to watch the film.":
                "Stillwater, north hall. Two little boats by the rail.";
            internal bool Wind()
            {
                if(!Windable)return false;
                recovered=RegattaId;
                return true;
            }
        }
        SignalScript screenplay;
        Journal journal;
        MeridianStage stage;
        MeridianOverlay cinemaUI;
        readonly MeridianTypewriter typewriter=new();
        readonly MeridianDialogue dialogue=new();
        bool CanStepFilm=>steam.Hosting && peers.Count==1 && !cinemaPaused;
        MeridianOverlay.Input hintDevice;
        float hintLife;
        ResourceRequest signalLoad;
        int chapterIndex=-1;
        bool cinemaPaused,protectedBefore,oxygenBefore;
        float filmTime,skipHeld,readyAt;
        string SignalKey=>storyKey+".signal";

        bool SafeDeck()=> !leaving && !panel && ExpeditionMode &&
            local!=null && local.Motor && local.Motor.enabled && OnSafeDeck(local) &&
            (!DiveDisplay.Active || !DiveDisplay.Active.IsLoading);

        bool LoadScript()
        {
            if(screenplay!=null)return true;
            var script=Resources.Load<TextAsset>("LastSignal/Script");
            if(!script)return false;
            screenplay=JsonUtility.FromJson<SignalScript>(script.text);
            return screenplay?.scenes?.Length>0;
        }

        void CheckSignal()
        {
            if(stage!=null || signalLoad!=null || Time.unscaledTime<readyAt)return;
            if(journal==null)
            {
                if(!LoadScript())return;
                signalDirty=true;
                journal=JsonUtility.FromJson<Journal>(PlayerPrefs.GetString(SignalKey,"{}"))??new Journal();
                journal.completed??=new List<string>();
                journal.ArchiveRecordings(screenplay);
                IndexClues();
                readyAt=Time.unscaledTime+2;
            }
            if(ExpeditionMode && steam.Hosting)
            {
                bool discovered=false;
                foreach(var pair in peers)
                    if(pair.Value.Harbor.arrived)discovered|=journal.Remember(pair.Value.Diver.Profile.Harbor);
                if(discovered)SaveSignal();
            }
            chapterIndex=journal.Next(screenplay);
            if(chapterIndex==0 && peers.Count==1 && steam.Mode==SteamDiveLobby.Voyage.Story && Time.unscaledTime>=readyAt && SafeDeck() && RadioAvailable())
                StartFilm();
        }

        void StartFilm()
        {
            if(!SafeDeck() || chapterIndex<0 ||
                !journal.CanScreen(screenplay.scenes[chapterIndex],local.Profile.Suit.tier))return;
            ClearTransmission();
            dialogue.Prepare(screenplay.scenes[chapterIndex],0);
            signalLoad=preload??Resources.LoadAsync<TextAsset>("LastSignal/Meridian");
            preload=null;
        }

        void IndexClues()
        {
            var hud=local.Profile.GetComponent<Inventory.FishingHUD>();
            if(hud)hud.SetStoryClues(screenplay,journal,ReplayLog);
        }

        void SaveSignal()
        {
            signalRevision++;
            signalDirty=true;
            journal.ArchiveRecordings(screenplay);
            IndexClues();
            PlayerPrefs.SetString(SignalKey,JsonUtility.ToJson(journal));
            PlayerPrefs.Save();
        }

        void AdvanceSignal()
        {
            if(airing!=null)
            {
                if(!ExpeditionMode || Time.unscaledTime>=captionUntil || leaving || panel ||
                    local==null || local.Health.IsDead || (replaying && !replaying.Open))
                    StopAiring();
                else dialogue.Tick(transform,airing,radioWords,Time.unscaledTime-captionStart,false);
            }
            if(signalLoad==null && stage==null)
            {
                if(chapterIndex>=0 && Time.unscaledTime>=readyAt && ExpeditionMode)
                {
                    PrepareScreening();
                    if(guestScreen && !steam.Hosting)
                    {
                        if(SafeDeck() && RadioAvailable())StartFilm();
                    }
                    else UpdateTransmission();
                }
                return;
            }
            try
            {
                if(!SafeDeck()){EndSignal(false);return;}
                if(signalLoad!=null)
                {
                    if(!signalLoad.isDone)return;
                    var file=signalLoad.asset as TextAsset;
                    signalLoad=null;
                    if(!file || local.Motor.MenuOpen || local.Inventory.MenuOpen || local.Inventory.IsOpen ||
                        !local.Interaction.enabled){EndSignal(false);return;}
                    protectedBefore=local.Health.GodMode;
                    oxygenBefore=local.Vitals.UnlimitedOxygen;
                    stage=new MeridianStage();
                    stage.Load(file.bytes,chapterIndex,local.Visuals,local.Profile.Catalog);
                    local.Health.GodMode=true;
                    local.Vitals.UnlimitedOxygen=true;
                    local.Inventory.MenuOpen=true;
                    local.Interaction.enabled=false;
                    local.Motor.SetMenuOpen(true);
                    cinemaUI=new MeridianOverlay();
                    hintDevice=Keyboard.current!=null ? MeridianOverlay.Input.Keyboard :
                        Gamepad.current!=null ? MeridianOverlay.Input.Gamepad : MeridianOverlay.Input.Touch;
                    hintLife=5;
                    filmTime=skipHeld=0;
                    if(steam.Hosting){cinemaPaused=false;signalDirty=true;}
                }
                var keys=Keyboard.current;
                var pad=Gamepad.current;
                if(steam.Hosting && (keys?.escapeKey.wasPressedThisFrame==true || pad?.startButton.wasPressedThisFrame==true))
                {
                    cinemaPaused=!cinemaPaused;
                    nextSync=0;
                }
                float dt=Mathf.Min(.1f,Time.unscaledDeltaTime);
                hintLife=Mathf.Max(0,hintLife-dt);
                bool touch=Touchscreen.current?.primaryTouch.press.isPressed==true;
                if(touch)
                {
                    hintDevice=MeridianOverlay.Input.Touch;
                    hintLife=3;
                }
                else if(pad!=null && (pad.startButton.wasPressedThisFrame || pad.buttonSouth.isPressed ||
                    pad.leftStick.ReadValue().sqrMagnitude>.25f || pad.rightStick.ReadValue().sqrMagnitude>.25f))
                {
                    hintDevice=MeridianOverlay.Input.Gamepad;
                    hintLife=3;
                }
                else if(keys?.anyKey.wasPressedThisFrame==true || Mouse.current?.delta.ReadValue().sqrMagnitude>4 ||
                    Mouse.current?.leftButton.wasPressedThisFrame==true)
                {
                    hintDevice=MeridianOverlay.Input.Keyboard;
                    hintLife=3;
                }
                bool skip=keys?.spaceKey.isPressed==true || pad?.buttonSouth.isPressed==true || touch;
                var chapter=screenplay.scenes[chapterIndex];
                if(!steam.Hosting)
                {
                    // Sample the latest host clock even if loading this film took several seconds.
                    float target=Mathf.Min(screenplay.scenes[chapterIndex].duration,remoteSeconds+
                        (cinemaPaused?0:Time.unscaledTime-remoteAt));
                    float error=target-filmTime;
                    filmTime=cinemaPaused || Mathf.Abs(error)>.32f ? target :
                        filmTime+dt*Mathf.Clamp(1+2*(error-dt),.92f,1.08f);
                }
                else
                {
                    if(!skip && skipHeld>0 && skipHeld<.4f && CanStepFilm)
                        filmTime=chapter.NextLine(filmTime);
                    skipHeld=skip?skipHeld+dt:0;
                    if(!cinemaPaused)filmTime+=dt;
                    if(skipHeld>=MeridianOverlay.SkipDuration || filmTime>=chapter.duration){EndSignal(true);return;}
                }
                // Network time and subtitles use the short edit. The stage still
                // samples the full performance at real speed between camera cuts.
                Caption current=null;
                foreach(var cue in chapter.cues)
                    if(filmTime>=cue.at && filmTime<cue.until){current=cue;break;}
                dialogue.Prepare(chapter,filmTime);
                dialogue.Tick(transform,current?.voice,current?.text,filmTime-(current?.at??0),cinemaPaused,current);
                stage.Speech=dialogue.Jaw;
                stage.Draw(chapterIndex,chapter.SourceTime(filmTime),cinemaPaused,DiveAudio.Effects*DiveAudio.DialogueBed);
            }
            catch(Exception e){EndSignal(false);Debug.LogException(e);}
        }

        void EndSignal(bool complete)
        {
            dialogue.Silence();
            preload=null;
            screening.Clear();
            signalDirty=true;
            signalLoad=null;
            var current=stage;
            stage=null;
            typewriter.Reset();
            cinemaUI?.Release();
            cinemaUI=null;
            readyAt=Time.unscaledTime+3;
            if(current==null)return;
            if(local!=null)
            {
                if(local.Health)local.Health.GodMode=protectedBefore;
                if(local.Vitals)local.Vitals.UnlimitedOxygen=oxygenBefore;
                if(local.Inventory)local.Inventory.MenuOpen=panel;
                if(local.Interaction)local.Interaction.enabled=!panel;
                if(local.Motor)local.Motor.SetMenuOpen(panel);
            }
            current.Dispose();
            if(!complete || !steam || !steam.Hosting)return;
            var id=screenplay.scenes[chapterIndex].id;
            journal.recovered=journal.tuned="";
            chapterIndex=-1;
            if(!journal.completed.Contains(id))journal.completed.Add(id);
            journal.storyComplete=journal.completed.Contains("finale");
            if (id=="finale" && WayfinderOwned())
                Tell(1,"Story complete   ·   Wayfinder pennant unlocked on your boats");
            SaveSignal();
            chapterIndex=journal.Next(screenplay);
        }

        void ShowSignal()
        {
            if(Event.current.type!=EventType.Repaint || cinemaUI==null)return;
            var scene=screenplay.scenes[chapterIndex];
            Caption cue=null;
            foreach(var c in scene.cues)
                if(filmTime>=c.at && filmTime<c.until){cue=c;break;}
            var safe=Screen.safeArea;
            safe.y=Screen.height-safe.yMax;
            float brightness=stage.Exposure*Mathf.Clamp01(Mathf.Min(filmTime,scene.duration-filmTime));
            float source=scene.SourceTime(filmTime);
            if(cue!=null && !dialogue.ShowText)cue=null;
            string speaker=cue?.speaker switch
            {
                "Father" when chapterIndex==RegattaChapter=>"Dad  /  Memory",
                "Son" when chapterIndex!=0=>"Son  /  Memory",
                "Father"=>"Dad", _=>cue?.speaker
            };
            string line=cue==null ? null : MeridianDialogue.Instant || dialogue.HasNarration ? cue.text :
                typewriter.Reveal(cue.text,filmTime-cue.at,cue.until-cue.at,cinemaPaused,false);
            cinemaUI.Draw(new Rect(0,0,Screen.width,Screen.height),safe,stage.Frame,brightness,
                chapterIndex,source,cinemaPaused,skipHeld,Mathf.Clamp01(hintLife*2),hintDevice,speaker,cue?.text,steam.Hosting,line,CanStepFilm);
        }
    }
}

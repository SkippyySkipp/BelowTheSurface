using System;
using System.Collections.Generic;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        [Serializable] sealed class SignalScript { public Chapter[] scenes=Array.Empty<Chapter>(); }
        [Serializable] sealed class Chapter
        {
            public string id="";
            public int tier=1, duration=0;
            public Caption[] cues=Array.Empty<Caption>();
        }
        [Serializable] sealed class Caption
        {
            public string text="",speaker="";
            public float at=0,until=0;
        }
        [Serializable] sealed class Journal
        {
            public List<string> pending=new(), completed=new();
            public bool storyComplete;
        }
        SignalScript screenplay;
        Journal journal;
        MeridianStage stage;
        MeridianOverlay cinemaUI;
        MeridianOverlay.Input hintDevice;
        float hintLife;
        ResourceRequest signalLoad;
        int chapterIndex,lastSuit;
        bool visitedDeck,cinemaPaused,protectedBefore,oxygenBefore;
        float filmTime,skipHeld,readyAt;
        string SignalKey=>storyKey+".signal";

        bool SafeDeck()=> !leaving && !panel && steam && steam.Hosting && steam.Mode==SteamDiveLobby.Voyage.Story &&
            local!=null && local.Motor && local.Motor.enabled && local.Motor.OnDeck && !local.Health.IsDead &&
            !local.Vitals.HeadUnderwater && local.Profile.Boat && local.Profile.Boat.AnchorDown>=1 &&
            (!DiveDisplay.Active || !DiveDisplay.Active.IsLoading);

        void CheckSignal()
        {
            if(stage!=null || signalLoad!=null || Time.unscaledTime<readyAt)return;
            if(screenplay==null)
            {
                var script=Resources.Load<TextAsset>("LastSignal/Script");
                if(!script)return;
                screenplay=JsonUtility.FromJson<SignalScript>(script.text);
                journal=JsonUtility.FromJson<Journal>(PlayerPrefs.GetString(SignalKey,"{}"))??new Journal();
                journal.completed??=new List<string>();
                journal.pending??=new List<string>();
                readyAt=Time.unscaledTime+2;
                return;
            }
            int tier=local.Profile.Suit.tier;
            if(tier!=lastSuit)
            {
                lastSuit=tier;
                visitedDeck=false;
                bool changed=false;
                foreach(var scene in screenplay.scenes)
                    if(scene.tier<=tier && !journal.completed.Contains(scene.id) && !journal.pending.Contains(scene.id))
                    {journal.pending.Add(scene.id);changed=true;}
                if(changed)SaveSignal();
            }
            if(!local.Motor.Aboard){visitedDeck=false;return;}
            if(visitedDeck || !SafeDeck() || local.Inventory.MenuOpen || local.Inventory.IsOpen ||
                local.Motor.MenuOpen || !local.Interaction.enabled)return;
            chapterIndex=Array.FindIndex(screenplay.scenes,c=>journal.pending.Contains(c.id) && !journal.completed.Contains(c.id));
            if(chapterIndex<0)return;
            visitedDeck=true;
            signalLoad=Resources.LoadAsync<TextAsset>("LastSignal/Meridian");
        }

        void SaveSignal()
        {
            PlayerPrefs.SetString(SignalKey,JsonUtility.ToJson(journal));
            PlayerPrefs.Save();
        }

        void AdvanceSignal()
        {
            if(signalLoad==null && stage==null)return;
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
                    cinemaPaused=false;
                }
                var keys=Keyboard.current;
                var pad=Gamepad.current;
                if(keys?.escapeKey.wasPressedThisFrame==true || pad?.startButton.wasPressedThisFrame==true)
                    cinemaPaused=!cinemaPaused;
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
                skipHeld=skip?skipHeld+dt:0;
                if(!cinemaPaused)filmTime+=dt;
                if(skipHeld>=MeridianOverlay.SkipDuration || filmTime>=screenplay.scenes[chapterIndex].duration){EndSignal(true);return;}
                stage.Draw(chapterIndex,filmTime,cinemaPaused,DiveAudio.Effects);
            }
            catch(Exception e){EndSignal(false);Debug.LogException(e);}
        }

        void EndSignal(bool complete)
        {
            signalLoad=null;
            var current=stage;
            stage=null;
            cinemaUI?.Release();
            cinemaUI=null;
            if(!complete)visitedDeck=false;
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
            if(!complete)return;
            var id=screenplay.scenes[chapterIndex].id;
            journal.pending.Remove(id);
            if(!journal.completed.Contains(id))journal.completed.Add(id);
            journal.storyComplete=journal.completed.Contains("finale");
            SaveSignal();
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
            cinemaUI.Draw(new Rect(0,0,Screen.width,Screen.height),safe,stage.Frame,brightness,
                chapterIndex,filmTime,cinemaPaused,skipHeld,Mathf.Clamp01(hintLife*2),hintDevice,cue?.speaker,cue?.text);
        }
    }
}

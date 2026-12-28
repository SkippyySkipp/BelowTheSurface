#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Player;
using UnityEngine;

// Use the real local diver, journal, film controls, stage and receiver.
// The lobby object is never activated, initialized or connected. We advance
// the disabled session explicitly so the network code never sees this fixture.
public partial class HousingCheck
{
    IEnumerator ScreeningStudy()
    {
        if(!Application.isBatchMode || SteamDiveLobby.Active || Get(session,"steam")!=null)
            throw new InvalidOperationException("Expected offline scene");
        var service=new GameObject("Offline screening");
        service.SetActive(false);
        var lobby=service.AddComponent<SteamDiveLobby>();
        typeof(SteamDiveLobby).GetProperty("Hosting",flags).SetValue(lobby,true);
        session.enabled=false;
        Set(session,"steam",lobby);
        Set(session,"readyAt",float.PositiveInfinity);
        Set(session,"panel",false);
        var dialogue=(MeridianDialogue)Get(session,"dialogue");
        var journal=new CoopSession.Journal();
        Set(session,"journal",journal);
        Check((bool)Call(session,"LoadScript"),"screenplay loads");
        var script=(CoopSession.SignalScript)Get(session,"screenplay");
        string original=p.Suit.id;
        p.EquipSuit(p.Catalog.suits.OrderByDescending(x=>x.tier).First().id);
        var body=p.Boat.GetComponentInParent<Rigidbody>();
        var cast=MeridianCast.Read().entries;
        var initial=AudioListener.volume;
        var hud=p.GetComponent<FishingHUD>();
        var local=Get(session,"local");
        object DiverPart(string key)=>local.GetType().GetProperty(key,flags).GetValue(local);
        var interaction=(Behaviour)DiverPart("Interaction");
        var health=DiverPart("Health");
        var vitals=DiverPart("Vitals");
        bool Flag(object obj,string key)=>(bool)obj.GetType().GetProperty(key,flags).GetValue(obj);
        bool protection=Flag(health,"GodMode"),oxygen=Flag(vitals,"UnlimitedOxygen");
        void Pad()
        {
            Set(motor,"groundPlatform",body);
            Set(motor,"<IsGrounded>k__BackingField",true);
            Set(motor,"<IsSwimming>k__BackingField",false);
            p.Boat.AnchorDown=1;
            p.Boat.WinchDirection=0;
        }
        void Advance()
        {
            Pad();
            Call(session,"AdvanceSignal");
        }
        try
        {
            AudioListener.volume=.001f;
            foreach(var other in new[]{SteamDiveLobby.Voyage.Legacy,SteamDiveLobby.Voyage.Cooperative,SteamDiveLobby.Voyage.Competitive})
            {
                lobby.Mode=other;
                Call(session,"ReceiveRadio","MER_log_T03","Text",8f);
                Check(Get(session,"airing")==null && Get(session,"receiver")==null && !(bool)Call(session,"SafeDeck"),"silent outside story "+other);
            }
            lobby.Mode=SteamDiveLobby.Voyage.Story;
            for(int i=0;i<script.scenes.Length;i++)
            {
                var scene=script.scenes[i];
                Set(session,"chapterIndex",i);
                journal.recovered=scene.id;
                journal.storyComplete=i==CoopSession.RegattaChapter;
                journal.regatta=journal.storyComplete?7:0;
                Pad();
                if(!(bool)Call(session,"SafeDeck") || !journal.CanScreen(scene,p.Suit.tier))
                    throw new InvalidOperationException($"Screening preconditions {scene.id} deck {p.OnDeck} tier {p.Suit.tier} boat {body} motor {motor.enabled} loading {DiveDisplay.Active && DiveDisplay.Active.IsLoading}");
                Call(session,"StartFilm");
                var load=(ResourceRequest)Get(session,"signalLoad");
                if(load==null)throw new InvalidOperationException("No request "+scene.id);
                if(!load.isDone)yield return load;
                Advance();
                var stage=(MeridianStage)Get(session,"stage");
                if(stage==null)throw new InvalidOperationException("No stage "+scene.id);
                Check(bag.MenuOpen && !interaction.enabled && Flag(health,"GodMode") && Flag(vitals,"UnlimitedOxygen"),"screening locks "+scene.id);
                Call(session,"ReceiveRadio","MER_log_T03","Interruption",8f);
                Check(Get(session,"airing")==null && Get(session,"receiver")==null,"no overlapping radio "+scene.id);
                foreach(var cue in scene.cues)
                {
                    var take=Array.Find(cast,t=>t.id==cue.voice);
                    bool voiced=take!=null && take.Approved(cue.text);
                    float at=cue.at+(voiced?take.offset+.35f*take.duration:.1f);
                    Set(session,"cinemaPaused",true);
                    Set(session,"filmTime",at);
                    float timeout=Time.realtimeSinceStartup+6;
                    do
                    {
                        Advance();
                        if(!voiced || dialogue.HasNarration)break;
                        yield return null;
                    }while(Time.realtimeSinceStartup<timeout);
                    Check(!dialogue.Speaking && (float)Get(session,"filmTime")==at &&
                        (voiced?Mathf.Abs(dialogue.Jaw-take.Pose(at-cue.at-take.offset))<.001f:dialogue.Jaw==0 && dialogue.ShowText),
                        "pause and jaw "+scene.id+" "+cue.at);
                    Set(session,"cinemaPaused",false);
                    Advance();
                    Check(dialogue.Speaking==voiced && (voiced || dialogue.ShowText),"screening resume "+scene.id+" "+cue.at);
                    if(voiced)
                    {
                        Set(session,"cinemaPaused",true);
                        Set(session,"filmTime",cue.at);
                        Advance();
                        Check(!dialogue.Speaking,"reverse seek "+cue.voice);
                    }
                    yield return null;
                }
                Set(session,"cinemaPaused",false);
                Call(session,"EndSignal",false);
                Check(Get(session,"stage")==null && Get(session,"cinemaUI")==null && !dialogue.Speaking &&
                    !bag.MenuOpen && interaction.enabled && Flag(health,"GodMode")==protection &&
                    Flag(vitals,"UnlimitedOxygen")==oxygen && DiveAudio.DialogueBed==1 && journal.completed.Count==0,
                    "skip restores diver without claiming "+scene.id);
                yield return null;
            }
            Set(session,"chapterIndex",-1);
            foreach(var chapter in script.scenes.Where(c=>!string.IsNullOrEmpty(c.transmission)))
            {
                string id="MER_radio_"+chapter.id;
                Call(session,"ReceiveRadio",id,"Dad  /  "+chapter.transmission,9.6f);
                float from=(float)Get(session,"captionStart");
                yield return null;
                Call(session,"ReceiveRadio",id,"Repeat",9.6f);
                Check(Get(session,"airing") as string==id && Get(session,"radioWords") as string==chapter.transmission &&
                    (float)Get(session,"captionStart")==from && Mathf.Abs((float)Get(session,"captionUntil")-from-9.6f)<.01f,
                    "tuning is idempotent "+id);
                Set(session,"captionUntil",0f);
                Advance();
                Check(Get(session,"airing")==null && Get(session,"radioCaption")==null && DiveAudio.DialogueBed==1,"radio expiry "+id);
            }
            foreach(var fragment in script.fragments)
            {
                journal.recordings.Add(fragment.tier);
                Set(session,"lastPlay",-10f);
                Set(hud,"<Open>k__BackingField",true);
                Call(session,"ReplayLog",fragment.tier);
                string id=$"MER_log_T{fragment.tier:00}";
                Check(Get(session,"airing") as string==id && Get(session,"radioWords") as string==fragment.text &&
                    Mathf.Abs((float)Get(session,"captionUntil")-(float)Get(session,"captionStart")-8)<.01f,"replay "+id);
                Set(hud,"<Open>k__BackingField",false);
                Advance();
                Check(Get(session,"airing")==null && !(bool)Get(session,"voicedRadio") &&
                    Get(session,"radioCaption")==null && !((AudioSource)Get(session,"receiver")).isPlaying &&
                    !dialogue.Speaking && DiveAudio.DialogueBed==1,"journal closes "+id);
            }
            var previous=(AudioSource)Get(session,"receiver");
            Call(session,"ClearTransmission");
            Check(Get(session,"receiver")==null && previous && !previous.isPlaying,"receiver immediately detached");
            Call(session,"ReceiveRadio","Squelch","Tuning",3f);
            var next=(AudioSource)Get(session,"receiver");
            Check(next && next!=previous,"same-frame retune has a fresh receiver");
            yield return null;
            Check(!previous && next,"old receiver cannot destroy a new cue");
            Call(session,"ClearTransmission");
            Check(Get(session,"receiver")==null && !lobby.Ready && !SteamDiveLobby.Active,"local cleanup");
            Debug.Log("MERIDIAN SCREENINGS "+script.scenes.Length+" scenes, "+script.fragments.Length+" replays");
        }
        finally
        {
            AudioListener.volume=initial;
            Call(session,"EndSignal",false);
            Call(session,"ClearTransmission");
            Set(session,"steam",null);
            Set(hud,"<Open>k__BackingField",false);
            p.EquipSuit(original);
            Destroy(service);
        }
    }
}
#endif

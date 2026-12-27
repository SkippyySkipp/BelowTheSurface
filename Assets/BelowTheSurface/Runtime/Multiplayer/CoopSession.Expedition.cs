using System;
using System.Collections.Generic;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // Only the world owner writes the journal. Clients send an intent against the
        // exact chapter and evidence index they saw, never a position or a receipt.
        [Serializable] internal sealed class ExpeditionState
        {
            public Journal book;
            public Vector3 mark;
            public float route;
            public int revision, ready, crew;
            public bool unlocked, watching, paused, mine;
            public float seconds;
        }

        const int TuneRadio=-1, ReadyFilm=-2, FragmentRadio=-3, CancelFilm=-4;
        ResourceRequest preload;
        bool Preparing => preload!=null && !preload.isDone;
        bool ScreeningAvailable => chapterIndex==0 || chapterIndex>0 && journal.recovered==screenplay.scenes[chapterIndex].id;

        void ReadyForFilm()
        {
            if(readySelf || preload!=null)
            {
                preload=null;
                SignalIntent(CancelFilm);
                return;
            }
            // Load the 42 MiB local stage before announcing readiness to the crew.
            pendingUntil=0;
            preload=Resources.LoadAsync<TextAsset>("LastSignal/Meridian");
        }

        void PrepareScreening()
        {
            if(guestScreen)return;
            if(!ScreeningAvailable || !SafeDeck() || !RadioAvailable())
            {
                preload=null;
                if(readySelf)
                {
                    readySelf=false;
                    SignalIntent(CancelFilm);
                }
                return;
            }
            if(preload==null || Preparing || readySelf || Time.unscaledTime<pendingUntil)return;
            if(!preload.asset)
            {
                preload=null;
                return;
            }
            SignalIntent(ReadyFilm);
            pendingUntil=Time.unscaledTime+2;
        }
        float pendingUntil;
        bool ExpeditionMode => steam && steam.Mode==SteamDiveLobby.Voyage.Story;
        readonly HashSet<int> screening = new();
        int signalRevision, readyCrew, signalCrew=1;
        bool readySelf, guestScreen, guestUnlocked, signalDirty;
        float nextSync, remoteSeconds, remoteAt;
        bool RouteOpen => steam.Hosting ? !campaign || !campaign.Next(previousMission,out _) : guestUnlocked;

        static bool OnSafeDeck(Diver d) => d.Profile.OnDeck && !d.Health.IsDead &&
            !d.Vitals.HeadUnderwater && d.Profile.Boat && d.Profile.Boat.AnchorDown>=1 &&
            d.Profile.Boat.WinchDirection>=0 && !d.Motor.InGuardianAttack;

        void SignalIntent(int action)
        {
            var request=new CoopInput {type="signal",slot=action,specimen=chapterIndex,revision=signalRevision};
            if(steam.Hosting)HandleSignal(1,request);
            else Send(request);
        }

        void HandleSignal(int id,CoopInput input)
        {
            if(!ExpeditionMode || !steam.Hosting || chapterIndex<0 || stage!=null || signalLoad!=null ||
                input.specimen!=chapterIndex || input.revision!=signalRevision || !peers.TryGetValue(id,out var peer))return;
            var d=peer.Diver;
            var scene=screenplay.scenes[chapterIndex];
            if(input.slot==CancelFilm)
            {
                signalDirty|=screening.Remove(id);
                return;
            }
            if(d.Health.IsDead || d.Motor.InGuardianAttack ||
                chapterIndex>0 && (!RouteOpen || d.Profile.Learning && input.slot!=ReadyFilm))return;
            if(input.slot==FragmentRadio)
            {
                if(!OnSafeDeck(d) || chapterIndex==0 || d.Profile.Suit.tier>=scene.tier)return;
                Fragment log=null;
                foreach(var f in screenplay.fragments)
                    if(f.tier>journal.lastFragment && f.tier<=d.Profile.Suit.tier && f.tier>screenplay.scenes[chapterIndex-1].tier)log=f;
                if(log==null)return;
                journal.lastFragment=log.tier;
                journal.recordings??=new();
                if(!journal.recordings.Contains(log.tier))journal.recordings.Add(log.tier);
                SaveSignal();
                ReceiveRadio($"MER_log_T{log.tier:00}","Dad  /  "+log.text,8);
                return;
            }
            if(d.Profile.Suit.tier<scene.tier)return;
            if(input.slot==ReadyFilm)
            {
                if(!OnSafeDeck(d) || !journal.CanScreen(scene,d.Profile.Suit.tier))return;
                signalDirty|=screening.Add(id);
                return;
            }
            if(chapterIndex==0 || journal.recovered==scene.id)return;
            if(input.slot==TuneRadio)
            {
                if(!OnSafeDeck(d) || journal.tuned==scene.id)return;
                journal.Tune(scene);
                SaveSignal();
                ReceiveRadio("MER_radio_"+scene.id,"Dad  /  "+scene.transmission,9.6f);
                return;
            }
            int n=journal.Found(scene);
            if(input.slot!=n || plotted!=chapterIndex || journal.tuned!=scene.id || d.Profile.OnDeck ||
                !CanInvestigate(d,signalMark))return;
            if(n<scene.clues.Length)
            {
                if(!journal.Collect(scene,n))return;
                var clue=scene.clues[n];
                ResetSite();
                ReceiveRadio("Squelch",clue.name+"  /  "+clue.text,8);
            }
            else
            {
                if(!journal.Recover(scene))return;
                SiteRecovered();
            }
            SaveSignal();
        }

        bool CanInvestigate(Diver d,Vector3 mark)
        {
            var eye=d.Motor.View;
            var delta=mark-eye.position;
            return WithinSignal(delta,eye.forward,d.Vitals.HeadUnderwater,true) && d.Profile.CanReach(mark) &&
                !Boats.DivingBell.Dry(eye.position) && !school.Obstructed(eye,delta);
        }

        void ResetSite()
        {
            diveSite?.Dispose();
            diveSite=null;
            showMark=false;
            plotted=0;
            nextRadioReading=0;
        }

        void PlotRoute()
        {
            if(chapterIndex<=0 || !RouteOpen || !OceanRenderer.Active || !OceanRenderer.Active.HasFloor)return;
            var scene=screenplay.scenes[chapterIndex];
            if(journal.tuned!=scene.id || journal.recovered==scene.id)return;
            var boat=local.Profile.Boat;
            if(!boat)return;
            var deck=boat.PassagePoint??boat.transform.position;
            if(plotted==chapterIndex && (boat.AnchorDown<1 || deck.z<=routeZ+24))return;
            ResetSite();
            var origin=LocateSignal(chapterIndex,scene,deck,local.Profile.DepthLimit);
            routeZ=Mathf.Max(deck.z,origin.z);
            int n=journal.Found(scene);
            var mark=n==scene.clues.Length ? origin+MeridianStage.SiteFocus(chapterIndex) :
                CluePoint(origin,OceanRenderer.Active.Settings.waterLevel,n);
            SetMark(scene,mark);
            signalDirty=true;
        }

        void SetMark(Chapter scene,Vector3 mark)
        {
            plotted=chapterIndex;
            int n=journal.Found(scene);
            siteModel=n==scene.clues.Length ? chapterIndex : n==0 ? MeridianStage.Tag : MeridianStage.Log;
            signalMark=mark;
            signalOrigin=mark-MeridianStage.SiteFocus(siteModel);
        }

        ExpeditionState CrewRecord(int id) => new ExpeditionState {
            book=journal, mark=signalMark, route=routeZ, revision=signalRevision, unlocked=RouteOpen,
            ready=screening.Count, crew=peers.Count, mine=screening.Contains(id),
            watching=stage!=null, seconds=filmTime, paused=cinemaPaused
        };

        void PublishSignal()
        {
            if(!ExpeditionMode || !steam.Hosting || journal==null)return;
            if(stage==null && signalLoad==null)
            {
                PlotRoute();
                if(screening.Count>0)
                {
                    foreach(var pair in peers)
                        if(!OnSafeDeck(pair.Value.Diver) || pair.Key==1 && !RadioAvailable())
                            signalDirty|=screening.Remove(pair.Key);
                    if(screening.Count==peers.Count && screening.Count>0 && RadioAvailable())StartFilm();
                }
            }
            if(signalCrew!=peers.Count || guestUnlocked!=RouteOpen)signalDirty=true;
            if(signalDirty)
            {
                signalDirty=false;
                guestUnlocked=RouteOpen;
                readySelf=screening.Contains(1);
                readyCrew=screening.Count;
                signalCrew=peers.Count;
                foreach(int id in peers.Keys)if(id!=1)
                    SendTo(id,new CoopState{type="expedition",feedback=JsonUtility.ToJson(CrewRecord(id))});
                nextSync=Time.unscaledTime+1;
            }
            if(stage==null || Time.unscaledTime<nextSync)return;
            nextSync=Time.unscaledTime+1;
            foreach(int id in peers.Keys)if(id!=1)
                SendTo(id,new CoopState {type="playhead",guide=chapterIndex,time=filmTime,seat=cinemaPaused?1:0});
        }

        void SetPlayhead(float seconds,bool paused)
        {
            if(!float.IsFinite(seconds))return;
            remoteSeconds=Mathf.Clamp(seconds,0,screenplay.scenes[chapterIndex].duration);
            remoteAt=Time.unscaledTime;
            cinemaPaused=paused;
        }

        void ReceiveSignal(ExpeditionState state)
        {
            if(state?.book?.completed==null || state.revision<signalRevision || !LoadScript())return;
            var next=state.book.Next(screenplay);
            if((stage!=null || signalLoad!=null) && (!state.watching || next!=chapterIndex))EndSignal(false);
            var before=journal;
            if(next!=chapterIndex){preload=null;ClearTransmission();}
            chapterIndex=next;
            signalRevision=state.revision;
            guestUnlocked=state.unlocked;
            readyCrew=state.ready;
            signalCrew=state.crew;
            readySelf=state.mine;
            journal=state.book;
            IndexClues();
            nextRadioReading=0;
            guestScreen=state.watching && next>=0;
            if(guestScreen)SetPlayhead(state.seconds,state.paused);
            if(next<=0 || guestScreen)return;
            var scene=screenplay.scenes[next];
            routeZ=state.route;
            if(journal.tuned==scene.id && journal.recovered!=scene.id)
            {
                if(plotted!=next || signalMark!=state.mark || before?.Found(scene)!=journal.Found(scene))ResetSite();
                SetMark(scene,state.mark);
            }
            if(before==null)return;
            if(next==RegattaChapter)return;
            if(journal.recovered==scene.id && before.recovered!=scene.id)SiteRecovered();
            else if(journal.Found(scene)>before.Found(scene))
            {
                var clue=scene.clues[journal.Found(scene)-1];
                ReceiveRadio("Squelch",clue.name+"  /  "+clue.text,8);
            }
            else if(journal.tuned==scene.id && before.tuned!=scene.id)
                ReceiveRadio("MER_radio_"+scene.id,"Dad  /  "+scene.transmission,9.6f);
            else if(journal.lastFragment>before.lastFragment)
                foreach(var f in screenplay.fragments)if(f.tier==journal.lastFragment)ReceiveRadio($"MER_log_T{f.tier:00}","Dad  /  "+f.text,8);
        }
    }
}

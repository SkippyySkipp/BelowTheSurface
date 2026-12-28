using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        PackVista production;
        TidalShelf.Watch watchingPod;
        int packDesign;
        VisualElement packBar;
        Button walkBar,swimBar;
        readonly Button[] stationKeys=new Button[6];

        void ClosePackBar()
        {
            HideRegion();
            LeaveRole();
            packBar?.RemoveFromHierarchy();
            packBar=null;walkBar=swimBar=null;watchingPod=null;
            System.Array.Clear(stationKeys,0,stationKeys.Length);
        }
        void ToggleBook()
        {
            if(production==null || !MarketDesk(OwnBerth,local,out var home) || home.pack is not {game:1,Sane:true} run)return;
            production.Fieldbook(run,!production.Reading);
        }
        void CreatePackBar(PackRun r)
        {
            packBar=new VisualElement{name="crossing-stations"};
            Button Add(System.Action action)
            {
                var button=new Button(action);
                button.AddToClassList("action");
                packBar.Add(button);
                return button;
            }
            if(r.game==1)
            {
                walkBar=Add(ToggleBook);
                swimBar=Add(()=>
                {
                    if(production!=null && MarketDesk(OwnBerth,local,out var h) && h.pack is {game:1} pod)
                        production.Swim(pod,!production.Swimming);
                });
            }
            if(r.game==8)
            {
                walkBar=Add(()=>StageChoice(false));
                swimBar=Add(()=>StageChoice(true));
            }
            if(r.game==7)walkBar=Add(()=>
            {
                if(production!=null && MarketDesk(OwnBerth,local,out var home) && home.pack is {game:7} run)
                    production.InspectBay(run,!production.OnLiner);
            });
            if(r.game==9)walkBar=Add(()=>
            {
                if(production!=null && MarketDesk(OwnBerth,local,out var home) && home.pack is {game:9} run)
                    production.WalkRail(run,!production.InAisle);
            });
            if(r.game==6)walkBar=Add(()=>
            {
                if(production!=null && MarketDesk(OwnBerth,local,out var home) && home.pack is {game:6} run)
                    production.VisitPark(run,!production.Touring);
            });
            if(r.game==3)walkBar=Add(()=>
            {
                if(production!=null && MarketDesk(OwnBerth,local,out var home) && home.pack is {game:3} run)
                    production.Street(run,!production.WalkingCity);
            });
            if(r.game==2)walkBar=Add(()=>
            {
                if(production!=null && MarketDesk(OwnBerth,local,out var home) && home.pack is {game:2} run)
                    production.Helm(run,!production.Piloting);
            });
            if(r.game==0)walkBar=Add(()=>production?.WalkDeck(!production.Walking));
            for(int i=0;i<stationKeys.Length;i++)
            {
                int action=i;
                var station=Add(()=>ChooseStation(action));
                stationKeys[i]=station;
            }
            districtToggle=Add(ChangeDistrictCamera);
            districtToggle.style.display=DisplayStyle.None;
            var panel=benchHelp.parent;
            panel.Insert(panel.IndexOf(benchHelp)+1,packBar);
        }
        void ChooseStation(int n)
        {
            if(observing!=20 || !ledgerOpen || production==null || !MarketDesk(OwnBerth,local,out var harbor) ||
                harbor.pack is not {Sane:true} play || play.game!=production.game || (uint)n>=stationKeys.Length ||
                harbor.offshoreMarket && harbor.stepUntil>TideClock || !play.InRegion && n<5 && !production.AtStation(play,n) ||
                !stationKeys[n].enabledInHierarchy || stationKeys[n].userData is not int ticket || ticket!=harbor.packSerial)return;
            if(play.InRegion || n==5)
            {
                if(play.CanExplore && (play.InRegion || !production.Reading))Order(121,n,play.game,ticket);
                return;
            }
            if(production.Reading){production.Page(n==0?-1:1);return;}
            n=production.RailKey(play,n);
            if(n>=0)Order(121,n,play.game,ticket);
        }
        void BindStations(PackRun play,Berth harbor,bool owner)
        {
            string[] actions=production.Reading?new[]{"Previous","Next","","",""}:play.Actions();
            bool waiting=harbor.offshoreMarket && harbor.stepUntil>TideClock;
            if(play.game==1)
            {
                walkBar.text=production.Reading?"Back to pod":"Field notes";
                swimBar.style.display=production.Reading || play.done?DisplayStyle.None:DisplayStyle.Flex;
                swimBar.text=production.Swimming?"O  Overview":"O  Swim";
            }
            else if(play.game==8)BindRole(play,harbor,owner);
            else if(play.game==7)
            {
                walkBar.text=production.OnLiner?"O  Overview":"O  Walk deck";
                walkBar.style.display=PackVista.MayInspect(play)?DisplayStyle.Flex:DisplayStyle.None;
            }
            else if(play.game==9)
            {
                walkBar.text=production.InAisle?"O  Overview":"O  Walk";
                walkBar.style.display=PackVista.CanWalkRail(play)?DisplayStyle.Flex:DisplayStyle.None;
            }
            else if(play.game==6)
            {
                walkBar.text=production.Touring?"O  Overview":"O  Walk";
                walkBar.style.display=play.done?DisplayStyle.None:DisplayStyle.Flex;
            }
            else if(play.game==3)
            {
                walkBar.text=production.WalkingCity?"O  Overview":play.phase==0?"O  Walk":"O  Swim";
                walkBar.style.display=play.phase<2 && !play.done?DisplayStyle.Flex:DisplayStyle.None;
            }
            else if(play.game==2)
            {
                walkBar.text=production.Piloting?"O  Overview":"O  Fly";
                walkBar.style.display=play.phase==0 && !play.done?DisplayStyle.Flex:DisplayStyle.None;
            }
            else if(walkBar!=null)walkBar.text=production.Walking?"O  Overview":"O  Walk deck";
            var expedition=stationKeys[5];
            expedition.userData=harbor.packSerial;
            expedition.SetEnabled(actions.Length==6 && owner && !waiting);
            expedition.style.display=actions.Length==6?DisplayStyle.Flex:DisplayStyle.None;
            if(actions.Length==6)expedition.text="6  "+actions[5];
            for(int i=0;i<5;i++)
            {
                var key=stationKeys[i];
                key.userData=harbor.packSerial;
                bool active=!waiting && play.SkyPermit(i,owner) && play.TidePermit(i,owner) && play.ClinicPermit(i,owner) && play.StationPermit(owner) && production.AtStation(play,i) && (production.Reading || owner || !play.done &&
                    !(!play.TownPermit(i,owner) ||
                    !play.YardPermit(i,owner) || !play.ParkPermit(i,owner) || !play.FilmPermit(i,owner) || !play.RailPermit(i,owner)));
                if(i==3 && harbor.airship is { } route && route.Matches(play) && !route.Above(play))active=false;
                key.SetEnabled(active && actions[i].Length>0);
                key.text=(i+1)+"  "+production.RailLabel(play,i,actions[i]);
                key.style.display=actions[i].Length>0?DisplayStyle.Flex:DisplayStyle.None;
            }
        }
        bool StartPack(Peer caller,Berth card,CoopInput input)
        {
            int game=input.aquarium,n=input.specimen;
            bool atSea=card.dock==0;
            if(game is <0 or >=TidalShelf.Count || atSea && game!=0 || !MarketDesk(card,caller.Diver,out var lodge) ||
                !peers.TryGetValue(lodge.id,out var keeper) || !keeper.Harbor.arrived ||
                (atSea?caller.Diver.Profile.Boat!=keeper.Diver.Profile.Boat:lodge.dock!=lodge.id) ||
                input.revision!=lodge.packSerial)return false;
            bool owner=caller==keeper;
            bool completedFilm=lodge.pack is {game:8,done:true};
            var m=keeper.Harbor;
            if(owner && n==-1)
            {
                lodge.pack=null;lodge.offshoreMarket=false;lodge.stepUntil=0;
                m.packOwner=0;
            }
            else if(owner && (n is >=100 and <127 or >=200 and <227))
            {
                bool trial=n<200;
                if(!trial && (server || caller.Diver!=local))return false;
                var rights=new TidalShelf(SteamDiveLobby.Active);
                var run=rights.Begin(game,trial,n%100,out ulong user);
                if(run==null)return false;
                if(!trial && !rights.ResumeWorld(keeper.Diver.Profile.Harbor.campaigns,user,ref run))
                {
                    Tell(lodge.id,"Campaign unavailable. Check access or resume a trial. Your world record is preserved.",null);
                    return false;
                }
                if(atSea)
                {
                    var deck=keeper.Diver.Profile.Boat.transform;
                    if(!TrySounding(deck.position,deck.eulerAngles.y,out var point,out float yaw))
                    {
                        Tell(lodge.id,"Walking Harbor   ·   Anchor above an open shelf, 8 to 56 m deep.",null);
                        return false;
                    }
                    lodge.marketPoint=point;lodge.marketYaw=yaw;
                }
                if(game==1 && run.leg==0 && run.phase==0)run.UseReef(keeper.Diver.Profile.Harbor);
                if(game==6)
                {
                    run.OpenPark();
                    run.Prints(keeper.Diver.Profile.Harbor,Resolve);
                }
                if(run.HasReel)run.premiere=Time.time;
                lodge.stepUntil=0;lodge.offshoreMarket=atSea;
                lodge.pack=run;m.packOwner=user;
            }
            else
            {
                if(lodge.pack is not PackRun run || run.game!=game || lodge.offshoreMarket!=atSea ||
                    (atSea?Time.time<lodge.stepUntil || !AtChartDesk(keeper.Diver):!AtHomePier(lodge,keeper.Diver.Body.position)))return false;
                if(!run.trial && !new TidalShelf(SteamDiveLobby.Active).Permit(run,m.packOwner))return false;
                if(game==8 && n is StageRole.Join or StageRole.Change)
                {
                    if(owner || !lodge.stunt.SetCue(run,card,n))return false;
                    lodge.revision++;lodge.packSerial++;nextHarbor=0;
                    return true;
                }
                if(!run.trial)run=run.CopyRun();
                int footprint=run.leg+(run.phase>0?1:0);
                // The overview cannot bypass a crossing the crew already started.
                if(game==2 && n==3 && lodge.airship is { } route && route.Matches(run) && !route.Above(run))return false;
                if(!run.Act(n,owner))return false;
                if(game==8)
                {
                    if(owner && run.Casting && n==4)
                    {
                        run.UseStudy(keeper.Diver.Profile.Harbor.offing);
                        if(run.doubleAct==3)run.Report="Staged the director’s approach using a game double.";
                    }
                    if(run.HasReel)run.premiere=Time.time;
                }
                if(!run.trial)
                {
                    var book=keeper.Diver.Profile.Harbor;
                    var saved=run.WorldCheckpoint();
                    if(saved==null || !new TidalShelf(SteamDiveLobby.Active).Permit(run,m.packOwner))return false;
                    var previous=book.campaigns;
                    var records=new PackRun[System.Math.Max(TidalShelf.Count,previous?.Length??0)];
                    if(previous!=null)System.Array.Copy(previous,records,previous.Length);
                    records[game]=saved;
                    book.campaigns=records;
                    try{keeper.Diver.Profile.SaveHarbor();}
                    catch(PlayerPrefsException)
                    {
                        book.campaigns=previous;
                        Tell(lodge.id,"Could not save the voyage. Check local storage and try the action again.",null);
                        return false;
                    }
                    lodge.pack=run;
                }
                if(atSea && run.leg+(run.phase>0?1:0)>footprint)lodge.stepUntil=Time.time+StrideTime;
            }
            if(n>=100 || lodge.pack is not {game:8} movie || completedFilm && !movie.done)
                lodge.stunt=default;
            if(n>=100 || lodge.airship?.Matches(lodge.pack)!=true)lodge.airship=null;
            lodge.revision++;lodge.packSerial++;
            nextHarbor=0;
            return true;
        }
        void CheckPack(Peer keeper,Berth card)
        {
            if(card.stunt.actor!=0 && !OnSet(card))ClearRole(card);
            if(card.pack==null)return;
            bool present=card.offshoreMarket ? card.id==1 && card.dock==0 && !Race &&
                !keeper.Diver.Health.IsDead && keeper.Diver.Profile.Boat &&
                !keeper.Diver.Profile.Boat.Underway && keeper.Diver.Profile.Boat.AnchorDown>=.99f &&
                SeaRange(keeper.Diver.Profile.Boat.transform.position,card.marketPoint)<47 :
                AtHomePier(card,keeper.Diver.Body.position) && card.dock==card.id;
            if(present &&
                (card.pack.trial || new TidalShelf(SteamDiveLobby.Active).Permit(card.pack,keeper.Harbor.packOwner)))return;
            card.stunt=default;
            card.pack=null;card.airship=null;card.packSerial++;card.stepUntil=0;card.offshoreMarket=false;
            keeper.Harbor.packOwner=0;
        }
        void BoardPack()
        {
            if(!ledgerOpen || !MarketDesk(OwnBerth,local,out var host) || host.offshoreMarket!=(OwnBerth.dock==0) ||
                host.pack is not {Sane:true} play)return;
            OpenStudy(20,TidalShelf.Titles[play.game],"Leave voyage",new Color(.027f,.121f,.158f),90);
            production=new PackVista(researchRoom,researchLens,play);
            CreatePackBar(play);
            if(play.game==1 && !play.trial)watchingPod=new TidalShelf.Watch(new TidalShelf(SteamDiveLobby.Active),play);
            EditionStep();
        }
        void EditionStep()
        {
            if(!ledgerOpen || Race || production==null || OwnBerth is not Berth b || b.dock!=observedPlot ||
                !MarketDesk(b,local,out var home) || home.offshoreMarket!=(b.dock==0) ||
                home.pack is not {Sane:true} play || play.game!=production.game)
            {CloseStudy();return;}
            if(production.design!=play.model){BoardPack();return;}
            if(play.InRegion){RegionStep(play,home,b.id==home.id);return;}
            if(regionOverlay!=null)HideRegion();
            watchingPod?.Observe(play);
            production.ReadWalk(Mathf.Min(.1f,Time.unscaledDeltaTime));
            production.ReadYard(play,Mathf.Min(.1f,Time.unscaledDeltaTime));
            production.ReadRail(play,Mathf.Min(.1f,Time.unscaledDeltaTime));
            production.ReadPark(play,Mathf.Min(.1f,Time.unscaledDeltaTime));
            production.ReadStreet(play,Mathf.Min(.1f,Time.unscaledDeltaTime));
            if(play.game==2)CrewHelm(play,home,b);
            production.ReadPod(play,Mathf.Min(.1f,Time.unscaledDeltaTime));
            var keys=Application.isFocused?Keyboard.current:null;
            int n=keys?.digit1Key.wasPressedThisFrame==true?0:keys?.digit2Key.wasPressedThisFrame==true?1:
                keys?.digit3Key.wasPressedThisFrame==true?2:keys?.digit4Key.wasPressedThisFrame==true?3:keys?.digit5Key.wasPressedThisFrame==true?4:
                keys?.digit6Key.wasPressedThisFrame==true?5:-1;
            if(!play.Escort && !production.OnLiner && !production.Piloting && !production.WalkingCity && !production.Touring && !production.InAisle && keys?.qKey.wasPressedThisFrame==true)production.Orbit(.419f);
            BindStations(play,home,b.id==home.id);
            if(n<0)n=PackVista.ProbeKey(play);
            if(n>=0)ChooseStation(n);
            if(play.game==8)
            {
                production.LiveStunt(home.stunt);
                production.SyncFilm(play,TideClock);
            }
            production.Draw(play,Mathf.Min(.123f,Time.unscaledDeltaTime));
            if(production.Reading)
            {
                ledger.Q<Label>("inhabitant").text=play.WildTitle(production.leaf);
                benchHelp.text=play.WildText(production.leaf);
                return;
            }
            ledger.Q<Label>("inhabitant").text=production.InAisle?production.RailLocation(play):play.Status();
            string info=production.Subtitle??(play.Report.Length>0?play.Report:play.Details);
            if(play.game==1 && play.Report.Length==0)info=play.Guide();
            if(play.game==9 && !play.done)info=production.InAisle?"WASD   ·   "+production.RailHint(play):play.Guide();
            if(play.game==8 && !play.done)
            {
                info=play.Cutting?play.Details:play.Guide();
                if(home.stunt.actor>0 && !play.Cutting)
                    info+="  ·  Live double · "+StageRole.Name(home.stunt.Cue(play.leg));
                else if(play.Casting && b.id!=home.id && home.stunt.actor==0)
                    info="Act live controls a game double. Leave the cast to clear your cues. No recording.";
            }
            if(play.game==7)info=play.YardPermit(3,b.id==home.id)?play.Guide():"The foreman places the load.";
            if(play.game==6)info=production.Touring?production.ParkGuide(play):play.Guide();
            if(play.game==7 && production.OnLiner)info="WASD   ·   Arrows to look   ·   "+production.SurveyHint(play);
            if(play.game==5)info=play.phase==0 && play.second==2?play.Details:play.Guide();
            if(play.game==4)info=play.Guide();
            if(play.game==3)info=production.WalkingCity?"WASD   ·   "+production.StreetGuide(play):play.Guide();
            if(play.game==2)info=play.phase==4 && b.id!=home.id?"The captain outfits the next crossing.":
                play.inspectRig>0?play.Details:
                production.Piloting?(home.airship is {pilot:>0} flight && flight.pilot!=b.id?"Crew at helm":"WASD")+"   ·   "+production.WindGuide(play):
                home.airship!=null?"Flight underway   ·   O to join the crossing":play.Guide();
            if(production.Swimming)info="WASD   ·   "+production.Guidance(play);
            if(play.game==0)
            {
                if(home.offshoreMarket && home.stepUntil>TideClock)info="Footfall in progress   ·   Wait for the shoes to plant";
                else if(play.phase==2)info=b.id!=home.id?"The captain chooses the lease.":play.Guide();
                else if(production.Walking)info="WASD   ·   Arrows to look   ·   "+production.Wayfinding(play);
            }
            if(play.Charting)info=play.ChartTask+"\n"+(b.id==home.id?"":"Captain chooses   ·   ")+play.ChartHelp;
            else if(play.OnCourse)info+="\n"+play.RouteNote;
            else if(play.done && production.Subtitle==null)
                info=b.id==home.id?play.Guide():"The captain sets the next course.";
            benchHelp.text=info;
        }
    }
}
namespace BelowTheSurface.Inventory
{
    internal sealed partial class HarborLog
    {
        public Multiplayer.PackRun[] campaigns;
    }
}

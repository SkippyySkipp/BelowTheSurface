using System;
using System.Linq;
using System.Collections.Generic;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        int mailLeaf=-1;
        static readonly string[] chapters={"Visits & decor","Fish collection","Shipwright","Exploration","Bosses","Ocean events","Leaderboard","Titles","Crew"};
        static readonly string[] titleTasks={"Available to all divers","Storm or electrified catches","Bosses","Recovered caches","Species recorded","Trials without taking damage","Catch a golden fish","Fragments of the drowned signal","All trials, fragments, species, mutations, events and the hidden chamber","Win a weekly event","Open the drowned city"};
        const int DeskPage=-1,HousePage=-2,CrewPage=8,LabPage=9;
        int houseTier,parentId,mateId,album=-1;
        bool houseFromDesk,harborMore;
        VisualElement ledger;
        VisualElement rows,collectionTools;
        bool ledgerOpen,showFeedback,passagePrompt;
        int confirmPart,confirmTicket;
        int chapter,displayedState,reviewTier,viewTank,collectionPage,listPage,listPages,listingGroup;
        void OpenChapter(int index,int tank=0)
        {
            repairTicket=checkFood=0;
            bool shared=TryCrewLodge(OwnBerth,out var crewHome);
            var home=shared?crewHome.book:OwnBerth?.book;
            if(home==null)return;
            bool fromDesk=ledgerOpen && chapter==DeskPage;
            if(!ledgerOpen || index==DeskPage)houseFromDesk=index==DeskPage;
            reviewTier=0;
            if(index==HousePage)
            {
                if(houseTier==0 || fromDesk)houseTier=Math.Min(4,home.Tier+1);
                var plan=HousePlan.Get(houseTier);
                if(fromDesk && CanBuyHouse(home,plan))reviewTier=houseTier;
            }
            confirmPart=confirmTicket=releasePermit=0;
            priceSlip=0;
            chapter=index;harborMore=index is >=3 and <=CrewPage;parentId=mateId=0;album=-1;
            listPage=0;
            listingGroup=Race && index==0 && OwnBerth.dock!=0 && OwnBerth.dock!=MyBerth?1:0;
            if(index==CrewPage && InPelican)listingGroup=6;
            showFeedback=false;
            viewTank=tank;
            collectionPage=shared && index==1?CrewTankPage:fromDesk && !CanAddFish(home) ? 2 :
                OwnBerth.book.kept.Count>0 || local.Inventory.SelectedSlot?.Catches.Count>0 ? 0 :
                !fromDesk && home.tank.Count>0 ? 2 : 1;
            if(!ledgerOpen)ShowLedger();
            else FillLedger();
        }
        internal static string SpecimenKey(InventorySlot slot)=>slot.Item.ItemId+"|"+JsonUtility.ToJson(slot.HeldCatch);
        void UseHarborPoint()
        {
            var b=OwnBerth;
            var heat=AtMeet(b);
            if(Training(b,heat)){TeamInput(15,b.shot?.sequence??0,heat.ticket);return;}
            if(AtPier(b,local)){Order(1);return;}
            if(!ledgerOpen && CourierPrompt(b)!=null){Order(123,b.book.loft.pressSeen,b.book.loft.pressIssue,b.book.loft.revision);return;}
            int shard=WashFocus(b,local);
            if(!ledgerOpen && shard>=0){Order(122,shard,b.dock,b.book.Cabinet.revision);return;}
            int point=HarborPoint(b,local.Body.position);
            if(point==0 || ledgerOpen)return;
            if(point==-7){OpenChapter(3);listingGroup=7;FirstListing();return;}
            if(point is -5 or -6){OpenChapter(0);listingGroup=point==-5?6:7;FirstListing();return;}
            OpenChapter(point==-4?LabPage:point==-1?DeskPage:1,Math.Max(0,point));
        }
        float nextRefresh,noticeUntil;
        string telegram,waypoint;
        void HarborNotice(string text)
        {
            telegram=text;noticeUntil=Time.time+6;
            nextRefresh=0;
            if(ledgerOpen)
            {
                showFeedback=true;
                var note=ledger.Q<Label>("note");
                note.text=text;
                note.AddToClassList("feedback");
            }
        }
        bool HarborKeys(Keyboard kb,bool escape)
        {
            if(local.Motor.HelmInput && !ledgerOpen)return false;
            bool key=kb?.kKey.wasPressedThisFrame==true;
            if(piloting){PilotKeys(kb,escape||key);return true;}
            if(ledgerOpen && readingBook)
            {
                if(local.Health.IsDead || panel || stage!=null || OwnBerth==null)CloseLedger();
                else if(escape || key)BackFromBook();
                return true;
            }
            if(CrewKeys(kb))return true;
            if(!ledgerOpen && kb?.periodKey.wasPressedThisFrame==true && RailShortcut())return true;
            if(ledgerOpen)
            {
                if(ProtectPetEntry(escape))return true;
                if(key && !NamingCrab||escape||local.Health.IsDead||panel||stage!=null)CloseLedger();
                return true;
            }
            var berth=OwnBerth;
            if (!key || escape || berth==null || panel || stage!=null || local.Health.IsDead ||
                local.Inventory.IsOpen || local.Motor.MenuOpen || local.Inventory.MenuOpen || !local.Motor.enabled)
                return false;
            OpenHarborMenu(berth);
            return true;
        }

        void OpenHarborMenu(Berth berth)
        {
            passagePrompt=false;
            OpenChapter(InsideHome(berth,local.Body.position)?HousePage:
                CanStudy(berth,local.Body.position)?DeskPage:
                Race && berth.dock!=0 && berth.dock!=MyBerth?0:chapter);
        }

        void ShowLedger()
        {
            if(ledger==null)
            {
                if(!LanternWatchMenu.Create(gameObject.scene,"Haven/Log",97,true,out ledger))return;

                ledger.Q<Button>("leave-pool").clicked+=()=>{StopViewing();FillLedger();};
                ledger.Q<Button>("return-now").clicked+=Travel;
                ledger.Q<Button>("stay").clicked+=CloseLedger;
                ledger.Q<Button>("activities").clicked+=()=>{passagePrompt=false;OpenChapter(chapter);};
                rows=ledger.Q("entries");
                collectionTools=ledger.Q("collection-tools");
                ledger.Q<Button>("desk-fish").clicked+=()=>OpenChapter(1);
                ledger.Q<Button>("desk-plans").clicked+=()=>OpenChapter(HousePage);
                ledger.Q<Button>("house-start").clicked+=()=>OpenChapter(HousePage);
                ledger.Q<Button>("house-fish").clicked+=()=>OpenChapter(1);
                ledger.Q<Button>("house-decor").clicked+=()=>OpenChapter(0);
                ledger.Q<Button>("marine").clicked+=()=>OpenChapter(LabPage);
                ledger.Q<Button>("house-ships").clicked+=()=>OpenChapter(2);
                ledger.Q<Button>("field-open").clicked+=OpenFieldbook;
                ledger.Q<Button>("house-more").clicked+=()=>SwitchHarborTabs(true);
                ledger.Q<Button>("harbor-home").clicked+=()=>SwitchHarborTabs(false);
                ledger.Q("field-open").style.display=Race?DisplayStyle.None:DisplayStyle.Flex;
                ledger.Q<Button>("prev").clicked+=()=>TurnPage(-1);
                ledger.Q<Button>("next").clicked+=()=>TurnPage(1);
                ledger.Q<Button>("purchase").clicked+=BuyHousePlan;
                ledger.Q<Button>("cancel-plan").clicked+=()=>BrowseHouse(houseTier);
                ledger.Q<Button>("house-back").clicked+=()=>OpenChapter(DeskPage);
                ledger.Q<Button>("close").clicked+=CloseLedger;
                ledger.Q<Button>("travel").clicked+=Travel;
                for(int j=3;j<chapters.Length;j++)
                {
                    int k=j;
                    var tab=new Button(()=>OpenChapter(k)){text=chapters[j]};
                    tab.AddToClassList("action");
                    ledger.Q("harbor-tabs").Insert(j-3,tab);
                }
            }
            ledgerOpen=true;
            local.Inventory.MenuOpen=true;
            local.Motor.SetMenuOpen(true);
            local.Interaction.enabled=false;
            ledger.style.display=DisplayStyle.Flex;
            FillLedger();
        }
        void CloseLedger()
        {
            PutBookAway();
            CloseShipwright();
            bottlePad=false;bottleRemove=0;signOp=0;tearAt=-1;
            StopViewing();
            ledgerOpen=passagePrompt=false;
            if(chapter<0)chapter=0;
            houseFromDesk=showFeedback=harborMore=false;
            houseTier=reviewTier=viewTank=listPage=listingGroup=0;
            ledger.style.display=DisplayStyle.None;
            if(panel)return;
            local.Inventory.MenuOpen=false;
            local.Motor.SetMenuOpen(false);
            local.Interaction.enabled=true;
        }
        string PierAction(Berth b)
        {
            if(Race && b.dock!=b.id)return "Return to your pier";
            if(b.shipDock==0)return CanJoinVoyage(b)?"Join Crew":null;
            return b.shipDock!=b.dock?"Crew pier":"Set Sail";
        }
        bool OnOwnBoat=>local.Motor.Aboard && !local.Motor.VisitingDeck;
        void Travel()
        {
            var b=OwnBerth;
            if(b==null)return;
            if(b.dock!=0)
            {
                if(AtPier(b,local))Order(1);

                return;
            }
            CloseLedger();
            HarborNotice(HomeBearing(current));
        }
        void OpenHarborRefit()
        {
            if(!local.Profile.CanRefit)return;
            CloseLedger();
            local.Profile.GetComponent<FishingHUD>().ShowShipyard();
        }
        void Order(int code,int arg=0,int tank=0,int revision=0,string specimen=null)
        {
            var input=new CoopInput{type="harbor",slot=code,specimen=arg,aquarium=tank,revision=revision,identity=specimen};
            if(!school.Replica && peers.TryGetValue(MyBerth,out var peer))HarborOrder(MyBerth,peer,input);
            else Send(input);
            if(code is 0 or 1 or 8 or 9 or 11 or 14 && ledgerOpen)CloseLedger();
            nextRefresh=Time.time+.27f;
        }
        bool CanAddFish(HarborLog home)=>home.Available()!=0;
        string DeskAction(HarborLog home)
        {
            bool add=CanAddFish(home);
            if(home.Tier>=4)return add?"Harbor desk · Add fish":"Harbor desk · Manage fish";
            return add?"Harbor desk · Add fish or upgrade house":"Harbor desk · Manage fish or upgrade house";
        }
        void DisplayHarbor()
        {
            if(!OceanRenderer.Active || school==null)return;
            var own=OwnBerth;
            RememberSwim(own);
            int point=HarborPoint(own,local.Body.position);
            var boarding=AtPier(own,local)?PierAction(own):null;
            ShowSprat(own);
            var washed=ShowWash(own);
            local.Interaction.PierAction=PlayCue(own)??boarding??CourierPrompt(own)??washed??(point==-7?"Voyage in a matchbox":point==-6?"Diving locker":point==-5?"Shore companions":point==-4?"Lab":
                point==-1?own.dock==own.id?DeskAction(own.book):"Crew desk · Fish, research and house plans":
                point==-2?"Fish collection · All tanks":
                point>0?"Fish collection · "+berths[own.dock].book.Plan.tanks[point-1].name+" aquarium":null);
            HarborArt();
            ShowQuayside(own);
            ShowTransect();
            var interaction=local.Interaction;
            interaction.DeparturePier=null;
            interaction.DepartureAction=boarding;
            if(own!=null && own.dock!=0 && berths.TryGetValue(own.dock,out var shore) &&
                homesArt.TryGetValue(own.dock,out var plot))
            {
                interaction.DeparturePier=plot.root;
                interaction.BoardingPoint=shore.World(new Vector3(0,.54f,-PierEnd-shore.pierDepth+1.04f));
            }
            WatchScenery(OwnBerth);
            AnimatePool();
            if(!Race)DisplayPlate(own);
            DisplayHelm();
            if(Time.time<nextRefresh)return;
            nextRefresh=Time.time+.75f;
            if(ledgerOpen && !readingBook && !NamingCrab && displayedState!=LedgerState() && Mouse.current?.leftButton.isPressed!=true)FillLedger();
            var b=OwnBerth;
            waypoint=null;
            if(b==null)return;
            if(b.contact!=Vector3.zero && (b.book.events&(1<<b.front))==0)
            {
                var delta=b.contact-local.Motor.View.position;
                float bearing=Vector3.SignedAngle(Vector3.ProjectOnPlane(local.Motor.View.forward,Vector3.up),Vector3.ProjectOnPlane(delta,Vector3.up),Vector3.up);
                if(delta.magnitude<110)
                    waypoint=$"{forecasts[b.front]}   {delta.magnitude:0} m   {Mathf.Abs(bearing):0}° {(bearing>0?"right":"left")}   ·   {(b.front==6?"Upper vault":"Dive to 4 m")}";
            }
            if(b.active>0)
            {
                var delta=RelicAt(b)-local.Motor.View.position;
                float angle=Vector3.SignedAngle(Vector3.ProjectOnPlane(local.Motor.View.forward,Vector3.up),Vector3.ProjectOnPlane(delta,Vector3.up),Vector3.up);
                string dir=Mathf.Abs(angle)<10?"ahead":$"{Mathf.Abs(angle):0}° "+(angle>0?"right":"left");
                waypoint=$"{Ruin(b).title}    {delta.magnitude:0} m {dir}    {b.depth:0} m deep";
                if(delta.magnitude<4)waypoint="Look at the brass chest within 2.8 m";
            }
            if(b.trial>=0)waypoint=$"{LegendHunt.All[b.trial].name}    {HarborLog.Bits((int)(b.seals>>(5*b.trial)))}/5 seals    {b.trialTime}s";
            if(b.cup>=0 && waypoint==null)waypoint=$"Leaderboard    {races[b.cup]}    {b.points}    {b.remaining/60}:{b.remaining%60:00}";
        }
        void DrawHarbor()
        {
            if(ledgerOpen || local.Motor.MenuOpen || local.Inventory.IsOpen || piloting || OwnBerth==null)return;
            bool shore=OwnBerth.dock!=0;
            var line=PressureHint()??WrenHint()??PoolNote(OwnBerth)??MuseumFocus(local.Motor.View) ?? FocusedExhibit(local.Motor.View) ?? (Time.time<noticeUntil?telegram:shore || local.Profile.Learning?null:waypoint);
            if(line!=null)InteractionText.Draw(new Rect(16,Screen.height*.29f,Screen.width-32,28),line,true);
            var hint=CanStudy(OwnBerth,local.Body.position) ?
                "[K] Harbor · Desk left of entrance" : shore ? local.Interaction.PierAction!=null?"[K] Saltglass Harbor":"[K] Harbor · Walk to the pier" :
                OnOwnBoat?"[K] Harbor   ·   "+HomeBearing(current):"[K] Harbor menu";
            if(RailFocus() is int pad && pad>=0)hint="[.]   "+DeckFit.Kit[pad]+"   ·   [K] Harbor";
            if(Race && shore && berths.Count>1 && berths.TryGetValue(OwnBerth.dock,out var island))
            {
                if(island.id!=MyBerth)hint=$"[K] Visiting {island.name}  ·  Return across the bridge";
                else if(Mathf.Abs(island.Local(local.Body.position).z-Crossing)<2.1f)hint="[K] Harbor  ·  Cross a bridge to visit";
            }
            InteractionText.Draw(new Rect(16,Screen.height-94,Mathf.Min(Screen.width-32,520),26),hint,true);
        }
        // Keep focused buttons and scroll position stable between network updates.
        int LedgerState()
        {
            var state=new HashCode();
            state.Add(HashCode.Combine(chapter,listingGroup,collectionPage,viewTank,listPage));
            if(InShipwright)state.Add(HashCode.Combine(FleetPaint.Revision,KeelInventory.Revision,local.Profile.Boat?.HullTier));
            if(chapter==2 && listingGroup==8)state.Add(LegendState());
            state.Add(OwnBerth!=null && OnShore(OwnBerth,local.Body.position));
            state.Add(OwnBerth?.book.Tier??0);
            if(chapter==0 && listingGroup==8 && OwnBerth is Berth resident && berths.TryGetValue(resident.dock,out var homeCard))
                state.Add(HashCode.Combine(resident.book.loft?.revision,homeCard.book.loft?.revision,homeCard.nookInvites,resident.nookSlot));
            if(chapter==0 && listingGroup==7)state.Add(HashCode.Combine(OwnBerth?.locker,local.Profile.Optic,
                local.Profile.LampLevel,local.Profile.VisionLevel,CanUseLocker(OwnBerth,local.Body.position)));
            if(chapter==0 && listingGroup is 3 or 4 && OwnBerth is Berth host)
            {
                state.Add(HashCode.Combine(host.book.Kitchen.revision,host.icebox,host.orderWindow,host.simmering,host.fed,
                    CanUseGalley(host,local.Body.position),local.Inventory.FishCount,inventoryRevision));
                state.Add(host.locker);
                state.Add(HashCode.Combine(host.marketWindow,host.book.bidRevision,OceanRenderer.Active?OceanRenderer.Active.Climate.season:1));
            }
            if(chapter==0)state.Add(HashCode.Combine(OwnBerth?.book?.museumRevision,proposedCase,examinedRevision,examinedCase,OwnBerth?.book?.Cabinet.revision));
            if(chapter==3 && listingGroup is 20 or 21 or 22)state.Add(OwnBerth?.book?.Cove(yardRow)?.revision);
            if(chapter==3 && listingGroup is >=15 and <=19)state.Add(HashCode.Combine(OwnBerth?.book?.Cove(yardRow)?.revision,releasePermit,releaseChoice));
            if(chapter==3 && listingGroup==7)state.Add(HashCode.Combine(OwnBerth?.book?.Keepsakes.revision,AllowTray(local,OwnBerth)));
            if(chapter==3 && listingGroup==6)state.Add(HashCode.Combine(OwnBerth?.book?.Atlas.revision,
                QuayFocus(local,Wreck?.sound),OwnBerth?.book?.Sketch.revision,PhaseOfFront(),chartStart,chartEnd,chartArc,tearAt));
            if(chapter==3 && listingGroup==5)state.Add(HashCode.Combine(OwnBerth?.book?.Course.revision,
                bottleStop,FindBottle(out var fieldKey, out var courseOwner)?.revision,fieldKey,courseOwner));
            if(chapter==1)state.Add(HashCode.Combine(OwnBerth?.book?.Passenger.revision,OwnBerth?.book?.Nacre.revision));
            if(chapter==2 && listingGroup==8)state.Add(OwnBerth?.book?.offing?.revision);
            if(chapter==2 && listingGroup==7)state.Add(HashCode.Combine(OwnBerth?.book?.pilot?.revision,OwnBerth?.book?.derrick?.revision,AtBellControls(local)));
            if(chapter==2 && listingGroup is 5 or 6)
                state.Add(HashCode.Combine(OwnBerth?.book?.rails?.revision,selectedPad,local.Profile.Boat?.HullTier,listingGroup==6?Now:0));
            if(chapter==2 && listingGroup==4)state.Add(OwnBerth?.book?.Tackle.revision);
            if(chapter==2 && listingGroup==3)state.Add(OwnBerth?.book?.Yard.revision);
            if(chapter==3 && listingGroup is 13 or 14)state.Add(HashCode.Combine(Wreck?.sound?.gorge?.revision,Lever(local,Wreck?.sound?.gorge),Now));
            if(chapter==3 && (listingGroup==4 || listingGroup>=8 && !enteringPlan))state.Add(HashCode.Combine(yardRow,OwnBerth?.book?.Cove(yardRow)?.revision,
                OwnBerth?.book?.coves?.Count,FieldFocus(local,OwnBerth?.book?.Cove(yardRow)),Now/2));
            if(chapter==3 && listingGroup==3)state.Add(HashCode.Combine(OwnBerth?.book?.Office.revision,signOp,
                OwnBerth?.book?.quayRevision,QuayFocus(local,Wreck?.sound),Now/2));
            if(chapter==3 && listingGroup is 2 or 3 && OwnBerth!=null)state.Add(PersonalDesk(OwnBerth,local.Body.position));
            if(chapter==3 && listingGroup==2)state.Add(HashCode.Combine(OwnBerth?.book?.Service.revision,Wreck?.sound?.board,OwnBerth?.duty));
            if(chapter==3 && listingGroup==1)state.Add(HashCode.Combine(OwnBerth?.book?.quayRevision,Wreck?.sound?.serial,
                Wreck?.sound?.alongside,priceSlip,Now/2,QuayFocus(local,Wreck?.sound)));
            if(chapter==3 && OwnBerth?.book is HarborLog log)
                state.Add(HashCode.Combine(log.trackPetrel,log.returnPlan,log.returnComputer,log.Charted(Wreck),Wreck?.revision??0,log.sawMidnight,Passage.id));
            state.Add(InsideHome(OwnBerth,local.Body.position));
            state.Add(CanStudy(OwnBerth,local.Body.position));
            if(chapter==1 && OwnBerth?.crewDisplays is int[] handles)
                foreach(int handle in handles)state.Add(handle);
            if(chapter==3)state.Add(CanStudy(OwnBerth,local.Body.position));
            if(chapter==3 && OwnBerth?.book is HarborLog refit)
                state.Add(HashCode.Combine(refit.coil,refit.longCoil,refit.fineCoil,refit.haul.Count,refit.haulSerial,Wreck?.survey?.depleted,confirmPart));
            if(chapter==3)state.Add(HashCode.Combine(OwnBerth?.book?.recoveredFilm,OwnBerth?.book?.morrowRecords,OwnBerth?.book?.trackMorrow,Wreck?.morrow?.revision,OwnBerth?.book?.watches,ActiveWatch?.version,ActiveWatch?.sign));
            if(chapter==3)state.Add(HashCode.Combine(OwnBerth?.book?.Cabinet.revision??0,Wreck?.gannet?.revision,OwnBerth?.book?.trackMine,Wreck?.reef?.revision,OwnBerth?.book?.trackReef,OwnBerth?.book?.reefRead));
            if(chapter==3)state.Add(HashCode.Combine(OwnBerth?.canRevision??0,OwnBerth?.book?.battery,OwnBerth?.book?.cartridge,local.Profile.Expedition.scooter));
            state.Add(local.Profile.CanRefit);
            state.Add(OwnBerth?.book.kept.Count??0);
            if(chapter==LabPage && OwnBerth?.book!=null)
            {
                var lab=OwnBerth.book.Lab;
                state.Add(HashCode.Combine(lab.points,lab.revision,lab.settled));
            }
            state.Add(local.Profile.Journal.Count);
            state.Add(OnOwnBoat);
            if(chapter==CrewPage && listingGroup==8)state.Add(AtChartDesk(local));
            if(chapter==0 && listingGroup==4 && OceanRenderer.Active)state.Add(OceanRenderer.Active.Climate.season);
            if(chapter==5 && listingGroup==2 && OceanRenderer.Active)
                state.Add(HashCode.Combine(Mathf.FloorToInt(OceanRenderer.Active.SolarSeconds/5),OwnBerth?.book?.tideStamps,
                    OceanRenderer.Active.StationStamp));
            if(chapter==5 && listingGroup==1 && OceanRenderer.Active)
                state.Add(HashCode.Combine(OceanRenderer.Active.StationStamp,OwnBerth?.book?.stationStage));
            state.Add(OwnBerth?.dock??0);
            state.Add(OwnBerth?.shipDock??0);
            state.Add(AtPier(OwnBerth,local));
            state.Add(HarborPoint(OwnBerth,local.Body.position));
            state.Add(Time.time<noticeUntil);
            state.Add(local.Profile.Balance);
            state.Add(local.Inventory.SelectedIndex);
            state.Add(local.Inventory.SelectedSlot?.Catches.Count??0);
            foreach(var b in berths.Values)
            {
                var h=b.book;
                state.Add(HashCode.Combine(b.id,b.name,b.revision,b.tankRevision,h.title,h.cups,h.tank.Count));
                if(chapter==1 && collectionPage==6)
                    state.Add(HashCode.Combine(b.loanLayout,b.reefTurn,h.reefRevision,b.Sponsor(Mathf.Max(viewTank,1))));
                if(chapter==CrewPage)
                {
                    if(listingGroup==7)state.Add(b.theatre?.version);
                    if(listingGroup==8)state.Add(b.packSerial);
                    state.Add(HashCode.Combine(b.runCount,b.runUntil,h.crewXp,h.safeReturns,b.portrait));
                    if(listingGroup==6)state.Add(HashCode.Combine(capsule?.serial,capsule?.cycling,capsule?.Stopped,capsule?.tow,(int)TideClock));
                    if(listingGroup==5)state.Add(HashCode.Combine(rescueBoat?.serial,rescueBoat?.rider,rescueBoat?.pilot,(int)TideClock));
                    if(listingGroup==2)state.Add(HashCode.Combine(b.swimId,b.swimScore,b.lap,b.back,b.meet?.ticket,b.meet?.closed,
                        b.meet?.Running==true?(int)TideClock:0));
                    if(listingGroup==3)state.Add(HashCode.Combine(b.pollSerial,b.vote,b.waiting,b.closing,b.course,b.readyToSail,
                        b.closing>0 || b.reopen>TideClock?(int)TideClock:0));
                    state.Add(HashCode.Combine(b.duty,b.link?.ticket,b.link?.agreed,b.link?.a,b.link?.b,
                        b.link?.litres,Linked(b)?(int)TideClock:0,localPick));
                }
                if(chapter==6)state.Add(HashCode.Combine(b.cup,b.points,b.remaining,h.weekWins));
                if(b.id!=MyBerth)continue;
                state.Add(HashCode.Combine(b.known,h.news,h.morphs,h.events,h.crowns,h.perfect,h.pages,h.openings));
                state.Add(HashCode.Combine(b.active,b.node,b.eligible,b.atSea,b.front,b.progress,b.trial,b.trialTime));
                if(chapter==3)state.Add(waypoint);
            }
            return state.ToHashCode();
        }
        void SwitchHarborTabs(bool more)
        {
            harborMore=more;
            RefreshHarborTabs();
            ledger.Q<Button>(more?"harbor-home":"house-more").Focus();
        }
        void RefreshHarborTabs()
        {
            ledger.Q("house-tabs").style.display=harborMore?DisplayStyle.None:DisplayStyle.Flex;
            var tabs=ledger.Q("harbor-tabs");
            tabs.style.display=harborMore?DisplayStyle.Flex:DisplayStyle.None;
            for(int j=0;j<chapters.Length-3;j++)tabs[j].EnableInClassList("active",chapter==j+3);
        }
        void FillDesk(HarborLog home)
        {
            var plan=home.Plan;
            var next=HousePlan.Get(home.Tier+1);
            ledger.Q("desk-aquarium").style.backgroundImage=Resources.Load<Texture2D>("Haven/CollectionView");
            ledger.Q("desk-house").style.backgroundImage=Resources.Load<Texture2D>((next??plan).Preview);
            ledger.Q<Label>("desk-add").text=CanAddFish(home)?"Add fish":"Manage fish";
            ledger.Q<Label>("desk-count").text=$"{OwnBerth.book.kept.Count} kept    ·    {home.Room(0)}/{home.capacity} slots free";
            ledger.Q<Label>("desk-upgrade").text=next==null?"House details":"Upgrade house";
            ledger.Q<Label>("desk-price").text=next!=null?$"{next.name}    ·    ${next.price:N0}":
                home.Tier>=4?"Fully upgraded":"Plans unavailable";
            if(TryCrewLodge(OwnBerth,out _))
            {
                ledger.Q<Label>("desk-add").text="Crew aquarium";
                ledger.Q<Label>("desk-count").text=$"{home.Room(0)} free    ·    Share a fish copy";
                ledger.Q<Label>("desk-upgrade").text="View house plans";
                ledger.Q<Label>("desk-price").text=home.Plan.name+"    ·    Owner upgrades";
            }
        }
        void BrowseHouse(int tier)
        {
            showFeedback=false;
            reviewTier=0;
            houseTier=Mathf.Clamp(tier,1,4);
            FillLedger();
        }
        bool CanBuyHouse(HarborLog home,HousePlan plan)=>plan!=null && plan.tier==home.Tier+1 &&
            OwnBerth?.dock==MyBerth && InsideHome(OwnBerth,local.Body.position) && local.Profile.Balance>=plan.price;
        void BuyHousePlan()
        {
            var home=OwnBerth?.book;
            if(chapter!=HousePage || home==null)return;
            var plan=HousePlan.Get(houseTier);
            if(!CanBuyHouse(home,plan)){BrowseHouse(houseTier);return;}
            if(reviewTier==houseTier)
            {
                reviewTier=0;
                Order(16,houseTier);
            }
            else reviewTier=houseTier;
            FillLedger();
        }
        void FillHouseShop(HarborLog home)
        {
            var plan=HousePlan.Get(houseTier,home.Owns(3));
            long cash=local.Profile.Balance;
            bool buy=CanBuyHouse(home,plan);
            if(!buy)reviewTier=0;
            bool confirm=reviewTier==houseTier;
            bool current=houseTier==home.Tier;
            bool locked=houseTier>home.Tier+1;
            var image=ledger.Q<Image>("portrait");
            image.image=plan==null?null:Resources.Load<Texture2D>(plan.Preview);
            image.scaleMode=ScaleMode.ScaleToFit;
            bool shared=TryCrewLodge(OwnBerth,out _);
            ledger.Q<Label>("equipped").text=(shared?"Crew: ":"Owned: ")+home.Plan.name;
            ledger.Q<Label>("product").text=plan?.name??"Plans unavailable";
            Pager(houseTier-1,4);
            string detail="",action="Unavailable",note="No house preview.";
            if(plan!=null)
            {
                int count=plan.tanks.Length;
                int gain=plan.Capacity-home.capacity;
                ledger.Q<Label>("plan-tanks").text=count.ToString();
                ledger.Q<Label>("plan-spaces").text=plan.Capacity.ToString();
                ledger.Q<Label>("plan-length").text=$"{HarborLog.Limit(plan,0):0.00} m";
                ledger.Q<Label>("plan-gain").text=gain>0?$"+{gain}":"—";
                action=current?(home.Tier==4?"Fully upgraded":"Current house"):houseTier<home.Tier?"Owned":
                    locked?$"Locked    ${plan.price:N0}":confirm?$"Confirm    ${plan.price:N0}":$"Upgrade    ${plan.price:N0}";
                note=shared?"Owner upgrades only. Your money stays yours.":
                    current && Time.time<noticeUntil && !InsideHome(OwnBerth,local.Body.position)?telegram:
                    current && home.Tier==4?"Fully upgraded.":
                    houseTier<=home.Tier?"Next to browse houses.":
                    locked?$"Upgrade to {HousePlan.Get(houseTier-1)?.name} first.":
                    !InsideHome(OwnBerth,local.Body.position)?"Upgrade inside your house.":
                    cash<plan.price?$"You need ${plan.price-cash:N0} more.":
                    confirm?$"You’ll have ${cash-plan.price:N0} left. Fish and trophies stay.":
                    "Keeps your fish and trophies.";
            }
            ledger.Q("house-stats").style.display=plan!=null?DisplayStyle.Flex:DisplayStyle.None;
            ledger.Q<Label>("upgrade-kicker").text=plan==null?"":houseTier>home.Tier?"UPGRADE INCLUDES":"HOUSE INCLUDES";
            if(plan!=null)detail=plan.tier switch{2=>"Office, habitats & research requests",3=>"Lab, predator tank & nursery",4=>"Upper gallery, 2 tanks & 2 nurseries",_=>"Basic marine research"};
            ledger.Q<Label>("description").text=detail;
            var purchase=ledger.Q<Button>("purchase");
            purchase.SetEnabled(buy);
            purchase.text=action;
            ledger.Q<Button>("cancel-plan").style.display=confirm?DisplayStyle.Flex:DisplayStyle.None;
            Guide(note);
        }
        void Guide(string help)
        {
            bool feedback=showFeedback && Time.time<noticeUntil;
            var note=ledger.Q<Label>("note");
            note.enableRichText=false;
            note.text=feedback?telegram:help;
            note.EnableInClassList("feedback",feedback);
        }
        void Pager(int page,int count)
        {
            listPages=count;
            ledger.Q("pages").style.display=count>1?DisplayStyle.Flex:DisplayStyle.None;
            ledger.Q<Label>("page").text=$"{page+1} / {count}";
            ledger.Q<Button>("prev").SetEnabled(page>0);
            ledger.Q<Button>("next").SetEnabled(page+1<count);
        }
        void TurnPage(int direction)
        {
            showFeedback=false;
            if(chapter==HousePage)BrowseHouse(houseTier+direction);
            else
            {
                listPage=Mathf.Clamp(listPage+direction,0,listPages-1);
                FillLedger();
            }
        }

        // The same station sheet stays mounted for the desk, tanks and keyboard shortcut.
        void FillLedger()
        {
            if(observing>=0 || readingBook)return;
            var b=OwnBerth;
            if(b==null)return;
            var h=b.book;
            ledger.Q("return-sheet").style.display=DisplayStyle.None;
            ledger.Q("house-shop").style.display=DisplayStyle.Flex;
            var title=ledger.Q<Label>("section-title");
            string heading=chapter==0 && !Race?"Decor":chapter==LabPage?"Lab":chapter==HousePage?"House upgrades":chapter==DeskPage?"Harbor desk":chapters[chapter];
            title.text=heading;
            title.EnableInClassList("wide",heading.Length>14);
            var shown=TryCrewLodge(b,out var crewHome)?crewHome.book:h;
            ledger.Q<Label>("house-level").text=shown.Tier.ToString();
            ledger.Q<Label>("house-money").text=$"${local.Profile.Balance:N0}";
            ledger.Q("house-start").EnableInClassList("active",chapter==HousePage);
            ledger.Q("house-fish").EnableInClassList("active",chapter==1);
            ledger.Q<Button>("house-decor").text=Race?"Visits & decor":"Decor";
            ledger.Q("house-decor").EnableInClassList("active",chapter==0);
            ledger.Q("marine").EnableInClassList("active",chapter==LabPage);
            ledger.Q("house-ships").EnableInClassList("active",chapter==2);
            RefreshHarborTabs();
            var travel=ledger.Q<Button>("travel");
            bool nearPier=AtPier(b,local);
            travel.text=b.dock==0?"Home bearing":nearPier?PierAction(b)??"Boat at sea":"Walk to the pier";
            travel.SetEnabled(b.dock!=0?nearPier && (b.shipDock==b.dock || CanJoinVoyage(b)):OnOwnBoat);
            bool back=houseFromDesk && chapter!=DeskPage;
            travel.style.display=houseFromDesk?DisplayStyle.None:DisplayStyle.Flex;
            ledger.Q("house-back").style.display=back?DisplayStyle.Flex:DisplayStyle.None;
            ledger.Q("house-shop").EnableInClassList("plan-preview",chapter==HousePage);
            ledger.Q("preview").style.display=chapter==HousePage?DisplayStyle.Flex:DisplayStyle.None;
            ledger.Q("desk-sheet").style.display=chapter==DeskPage?DisplayStyle.Flex:DisplayStyle.None;
            ledger.Q("directory").style.display=chapter>=0?DisplayStyle.Flex:DisplayStyle.None;
            rows.Clear();
            collectionTools.Clear();
            if(!InShipwright)CloseShipwright();
            if(chapter==DeskPage)
            {
                FillDesk(shown);
                Pager(0,1);
                Guide(shown.Plan.name+"    ·    Lab: study fish or collect earnings.");
            }
            else if(chapter==HousePage)FillHouseShop(shown);
            else FillListings(b);
            RefreshPageIntro(heading);
            displayedState=LedgerState();
        }

        void RefreshPageIntro(string heading)
        {
            var filter=collectionTools.Children().OfType<Button>().FirstOrDefault(x=>x.ClassListContains("page-filter") && x.ClassListContains("active"));
            string sub=filter?.text;
            if(chapter==2 && listingGroup==1)sub="Paint shop";
            if(chapter==HousePage)sub=$"Plan {houseTier} / 4";
            var caption=ledger.Q<Label>("page-heading");
            caption.text=string.IsNullOrWhiteSpace(sub) || sub==heading?heading:heading+" / "+sub;
            ledger.Q<Label>("page-summary").text=PageHint(chapter,chapter==1?collectionPage:listingGroup);
        }
        static string PageHint(int page,int group)=> (page,group) switch
        {
            (DeskPage,_)=>"Manage fish or upgrade your home.",
            (HousePage,_)=>"Compare houses, tanks and upgrade prices.",
            (0,0)=>"Decorate your home and island.", (0,1)=>"Visit other harbors.",
            (0,2)=>"Display your discoveries.",(0,3)=>"Store fish and cook meals.",
            (0,4)=>"Fill kitchen orders.",(0,5)=>"Restore island facilities.",
            (0,6)=>"Care for shore companions.",(0,7)=>"Manage your diving gear.",(0,8)=>"Read and publish harbor stories.",
            (1,0)=>"Choose the fish to add to your tanks.",(1,1)=>"Browse species you have discovered.",
            (1,2)=>"Manage fish already on display.",(1,3)=>"Track tagging and rare markings.",
            (1,4)=>"Manage the hitchhiking fish.",(1,5)=>"Review field studies.",
            (1,6)=>"Style your aquariums.",(1,_)=>"Manage the shared crew aquarium.",
            (2,0)=>"Refit your boat or browse collector vessels.",(2,1)=>"Choose boat paint and finishes.",
            (2,2)=>"Choose a bow decoration.",(2,3)=>"Repair and refit dock equipment.",
            (2,4)=>"Manage tackle and rigging.",(2,5)=>"Fit equipment to the deck.",
            (2,6)=>"Plan a survey.",(2,7)=>"Practice piloting courses.",(2,8)=>"Choose a voyage.",
            (3,0)=>"Find wrecks and research sites.",(3,1)=>"Find offshore destinations.",
            (3,2)=>"Choose a diving society.",(3,3)=>"Manage society work.",
            (3,4)=>"Explore and study coves.",(3,5)=>"Follow messages in bottles.",
            (3,6)=>"Record discoveries in your atlas.",(3,7)=>"Review voyage keepsakes.",
            (3,_)=>"Explore discoveries and field challenges.",
            (4,_)=>"Choose a guardian trial and track your progress.",
            (5,0)=>"Find active ocean events.",(5,1)=>"Check the marine forecast.",(5,2)=>"Track seasons and rare catches.",
            (6,_)=>"Compare scores and event records.",(7,_)=>"See earned titles and unlock new ones.",
            (CrewPage,0)=>"Pair up for a dive.",(CrewPage,1)=>"Choose your crew role.",
            (CrewPage,2) or (CrewPage,9)=>"Play games with your crew.",(CrewPage,3)=>"Plan the next crew dive.",
            (CrewPage,4)=>"Take and share expedition photos.",(CrewPage,5)=>"Find and help crewmates.",
            (CrewPage,6)=>"Launch or manage the Pelican.",(CrewPage,7)=>"Gather around the signal table.",(CrewPage,8)=>"Browse trial expansions.",
            (LabPage,0)=>"Collect income from your aquarium.",(LabPage,1)=>"Spend points on research upgrades.",
            (LabPage,2)=>"Study the fish in your tanks.",(LabPage,3)=>"Capture and study large predators.",
            (LabPage,4)=>"Choose aquarium habitats.",(LabPage,5)=>"Breed and raise fish.",
            (LabPage,6)=>"Review survey goals.",(LabPage,7)=>"Complete research requests.",(LabPage,8)=>"Display research trophies.",
            _=>"Choose an activity."
        };
        void Tool(string label,Action action,bool active=false,bool enabled=true,string style=null)
        {
            var button=new Button(action){text=label};
            button.AddToClassList("action");
            if(active)button.AddToClassList("active");
            if(style!=null)button.AddToClassList(style);
            if(style=="fill-tanks")button.AddToClassList("gold");
            button.SetEnabled(enabled);
            collectionTools.Add(button);
        }
        void Filter(string label,int group)
        {
            Tool(label,()=>{
                repairTicket=checkFood=0;
                parentId=mateId=0;album=-1;
                if(chapter==1)collectionPage=group;
                else listingGroup=group;
                FirstListing();
            },(chapter==1?collectionPage:listingGroup)==group,style:"page-filter");
        }
        void FirstListing()
        {
            listPage=0;
            showFeedback=false;
            FillLedger();
        }
        void EmptyCollection(string title,string help)
        {
            var view=new VisualElement();
            view.AddToClassList("empty-view");
            var art=new Image{image=Resources.Load<Texture2D>("Haven/CollectionView"),scaleMode=ScaleMode.ScaleAndCrop};
            art.AddToClassList("empty-scene");
            view.Add(art);
            var copy=new VisualElement();
            copy.AddToClassList("specs");
            var heading=new Label(title);
            heading.AddToClassList("empty-heading");
            copy.Add(heading);
            var detail=new Label(help);
            detail.AddToClassList("detail");
            copy.Add(detail);
            view.Add(copy);
            rows.Add(view);
        }

        void FillListings(Berth b)
        {
            var h=b.book;
            var bag=local.Inventory;
            bool atHome=AtHomePier(b,local.Body.position);
            bool canManage=atHome || OnOwnBoat;
            int perPage=chapter is 0 or 2 || chapter==1 && collectionPage is 4 or 5?5:4;
            rows.EnableInClassList("compact",perPage==5);
            collectionTools.EnableInClassList("fish-tools",chapter==1);
            if(InShipwright){FillShipwright(b,canManage);return;}
            int count=0;
            // Count every listing but resolve artwork and create elements only for this page.
            void Line(string title,string note,string button=null,Action click=null,Func<Sprite> portrait=null,
                int model=-1,Action takeBack=null,string house=null,bool enabled=true,bool shadow=false,string alternate="Take back")
            {
                if(count++/perPage!=listPage)return;
                var row=new VisualElement();row.AddToClassList("line");
                Image image=null;
                if(model>=0)
                {
                    string atlas=chapter==LabPage?"Haven/MarineCatalog":"Haven/Catalog";
                    image=new Image{image=Resources.Load<Texture2D>(atlas),
                        uv=new Rect(model%4*.25f,model/4/3f,.25f,1f/3),scaleMode=ScaleMode.StretchToFill};
                }
                else if(house!=null)image=new Image{image=Resources.Load<Texture2D>(house),scaleMode=ScaleMode.ScaleToFit};
                else if(portrait!=null)image=new Image{sprite=portrait(),scaleMode=ScaleMode.ScaleToFit};
                if(image!=null){if(shadow)image.tintColor=new Color(.095f,.24f,.31f);image.AddToClassList("icon");row.Add(image);}
                var copy=new VisualElement();copy.AddToClassList("item-copy");
                var name=new Label(title){enableRichText=false};
                name.AddToClassList("item-name");copy.Add(name);
                if(!string.IsNullOrEmpty(note))
                {
                    var label=new Label(note){enableRichText=false};
                    label.AddToClassList("detail");copy.Add(label);
                }
                row.Add(copy);
                if(takeBack!=null)
                {
                    var back=new Button(takeBack){text=alternate};
                    back.AddToClassList("action");back.AddToClassList("secondary");row.Add(back);
                }
                if(click!=null)
                {
                    var action=new Button(click){text=button};
                    action.AddToClassList("action");action.AddToClassList("gold");
                    action.SetEnabled(enabled);row.Add(action);
                }
                else if(button!=null){var badge=new Label(button);badge.AddToClassList("price");row.Add(badge);}
                rows.Add(row);
            }
            void Shop(int n)
            {
                bool owned=h.Owns(n);
                bool chosen=n>=6 && h.vessel==n-5;
                string name=n<6?HarborLog.styleNames[n]:HarborLog.fleetNames[n-6];
                string note=n switch{0=>"Striped stone tower and copper lantern",1=>"Palms and flowering shrubs",2=>"Warm lights along the pier",3=>"6 to 18 spaces    ·    Same length limit",4=>"Chart table and a model ship",5=>"Shell crest at the bow",6=>"Ivory yacht",7=>"Square-rigged pirate ship",8=>"Ocean research tender",9=>"Reinforced icebreaker",_=>"Brass exploration submersible"};
                Line(name,note,!owned?$"Buy   ${HarborLog.costs[n]:N0}":n<6?"Built":chosen?"Moored":"Moor",
                    !owned?()=>Order(4,n):n>=6 && !chosen?()=>Order(5,n):null,model:n,
                    enabled:canManage && (n<5 || !Race) && (owned || local.Profile.Balance>=HarborLog.costs[n]));
            }
            void Repair(int site,string title,int stage,string first,string last)
            {
                bool permit=atHome && b.id==MyBerth && CanStudy(b,local.Body.position);
                var part=h.haul.Count>0?h.haul[0]:null;
                int ticket=part?.ticket??0;
                bool accept=repairSite==site && repairTicket==ticket && ticket>0 && repairStage==stage;
                string next=stage==0?first:last;
                string price=part==null?"Needs one salvage part":$"1 {part.Name}  ·  {part.grade}%";
                Line($"{title}    ·    {stage} / 2",stage==2?"Restored":next+"    /    "+price,
                    stage==2?null:accept?"Confirm":"Repair",stage==2?null:()=>{
                        if(accept){repairTicket=0;Order(63,site,stage,ticket);}
                        else{repairTicket=ticket;repairSite=site;repairStage=stage;FillLedger();}
                    },enabled:permit && ticket>0,takeBack:accept?()=>{repairTicket=0;FillLedger();}:null,alternate:"Cancel");
            }
            void KitchenRows()
            {
                var galley=h.Kitchen;
                var shelf=galley.Cold;
                int version=galley.revision;
                bool inside=b.id==MyBerth && CanUseGalley(b,local.Body.position);
                if(!inside){checkFood=0;serveId=null;showFeedback=false;}
                bool orders=listingGroup==4;
                int seasonId=OceanRenderer.Active?OceanRenderer.Active.Climate.season:1;
                var counter=(b.marketWindow,h.bidRevision,seasonId);
                // Update only the visible label. Rebuilding all buttons every second
                // would cancel a cook's keyboard selection or a held click.
                void Clock(int before,Func<long,string> format)
                {
                    if(rows.childCount<=before)return;
                    var label=rows[before].Q<Label>(className:"detail");
                    long shown=-1;
                    void Tick()
                    {
                        long now=Now;
                        if(now==shown)return;
                        shown=now;
                        label.text=format(now);
                    }
                    Tick();
                    label.schedule.Execute(Tick).Every(200).Until(()=>!ledgerOpen);
                }
                string Left(long now)
                {
                    long duration=Math.Max(0,(b.orderWindow+1L)*GalleyLog.Period-now);
                    return duration<=GalleyLog.Period && duration>0?$"{duration/60}:{duration%60:00}":"Updating…";
                }
                void Spend(int code,int row,int option,string identity,string caption,string details,string action,Sprite icon,bool allow,Action take=null)
                {
                    bool review=checkFood==code && serveId==identity && foodRevision==version &&
                        (code==58?chosenDish==option:chosenWindow==option && reviewedCounter==counter);
                    int before=rows.childCount;
                    Line(caption,review?"Confirm use   ·   "+details:details,review?"Confirm":action,()=>
                    {
                        if(review)
                        {
                            checkFood=0;serveId=null;
                            Order(code,row,option,version,identity);
                        }
                        else
                        {
                            checkFood=code;serveId=identity;foodRevision=version;
                            if(code==58)chosenDish=option;
                            else {chosenWindow=option;reviewedCounter=counter;}
                            FillLedger();
                        }
                    },icon?()=>icon:null,takeBack:review?()=>{checkFood=0;serveId=null;FillLedger();}:take,
                        enabled:inside && allow,alternate:review?"Cancel":"Take back");
                    if(review && code==60)
                    {
                        int left=shelf.Count-2;
                        Clock(before,now=>$"{Left(now)}   ·   {details}   ·   {left} left");
                    }
                }
                if(orders)
                {
                    int window=b.orderWindow;
                    if(window<=0){Line("Checking today’s ticket","Waiting for the harbor kitchen.");return;}
                    bool filled=(galley.specials&(1<<seasonId))!=0;
                    Line(Passages.Name(seasonId)+"   /   "+(filled?"Seal earned":"Optional chef’s seal")+"   ·   "+HarborLog.Bits(galley.specials&15)+" / 4",GalleyLog.Special(seasonId));
                    Guide(inside?"Two healthy species from your icebox. Confirm to deliver. Each cook has a separate ticket.":KitchenHelp(b));
                    int before=rows.childCount;
                    Line(GalleyLog.Order(window),"Ticket");
                    Clock(before,now=>$"Ticket changes in {Left(now)}   ·   Chilled {shelf.Count} / 4   ·   Delivered {galley.deliveries}");
                    if(galley.lastOrder>=window){Line("Delivered",$"{shelf.Count} fish still chilled. The next ticket opens when the timer ends.","Galley",()=>{listingGroup=3;FirstListing();});return;}
                    int matches=0;
                    string reject=null;
                    var quoteBuyer=new Buyer(h,b.marketWindow);
                    for(int i=0;i<shelf.Count;i++)
                        for(int j=i+1;j<shelf.Count;j++)
                        {
                            var a=shelf[i];var other=shelf[j];
                            if(GalleyLog.Reject(a,other,window) is string why)
                            {
                                if(reject==null || a?.species!=other?.species)reject=why;
                                continue;
                            }
                            var l=Resolve(a.species);var r=Resolve(other.species);
                            if(!GalleyLog.Food(l,a.fish) || !GalleyLog.Food(r,other.fish))
                            {reject="Rare and protected fish stay out of the kitchen.";continue;}
                            matches++;
                            Spend(60,i,window,a.fish.specimenId+"|"+other.fish.specimenId,
                                $"{l.DisplayName} + {r.DisplayName}   ·   {a.fish.length*100:0} + {other.fish.length*100:0} cm"+(!filled && GalleyLog.Pair(a.fish,other.fish,seasonId)?"   ·   Special":""),
                                $"Shelves {i+1} + {j+1}   ·   Kitchen ${GalleyLog.Price(a,other):N0}   /   Market now ~${GalleyLog.Market(a,other,quoteBuyer):N0}",
                                "Deliver",l.Icon,true);
                        }
                    if(matches==0)Line("No matching pair",reject??"Chill two different healthy catches. Rare and protected fish stay out of the kitchen.",
                        "Galley",()=>{listingGroup=3;FirstListing();});
                    return;
                }
                Guide(inside?"Your own shelves and stove. Other cooks and the market cannot use your chilled fish.":KitchenHelp(b));
                Line($"Icebox   ·   {shelf.Count} / 4","To the right of the front door. Returning a fish requires pack space.",
                    b.icebox?"Close":"Open",()=>Order(62,b.icebox?0:1),enabled:inside);
                if(b.fed && galley.meal is 1 or 2)
                {
                    int before=rows.childCount;
                    int eaten=galley.meal;
                    Line(GalleyLog.Recipes[eaten],GalleyLog.Effect[eaten]);
                    Clock(before,now=>GalleyLog.Effect[eaten]+$"   ·   {Math.Max(0,galley.until-now)} s left");
                }
                if(galley.pan is 1 or 2)
                {
                    int before=rows.childCount;
                    int plated=galley.pan;
                    Line(GalleyLog.Recipes[plated],b.simmering?"Simmering on the stove…":b.fed?"Wait until the current meal wears off.":GalleyLog.Effect[plated],
                        "Eat",()=>Order(59,0,plated,version),enabled:inside && !b.simmering && !b.fed);
                    if(b.simmering)Clock(before,now=>$"Simmering on the stove   ·   {Math.Max(0,galley.ready-now)} s");
                }
                else Line(GalleyLog.Recipes[dish],GalleyLog.Effect[dish]+(dish==2?"   ·   From 5 m down":"   ·   One chilled fish"),"Recipe",
                    ()=>{dish=3-dish;checkFood=0;FillLedger();});
                for(int i=0;i<shelf.Count;i++)
                {
                    var item=shelf[i];var model=item==null?null:Resolve(item.species);
                    if(!model)continue;
                    int slot=i;
                    bool depth=dish==1 || item.fish.depth>=5;
                    string details=$"{item.fish.length*100:0} cm   ·   {item.fish.depth:0.#} m   ·   ";
                    details+=!depth?"Too shallow for this recipe":galley.pan!=0?"Stove busy":"Use one for "+GalleyLog.Recipes[dish];
                    Spend(58,i,dish,item.fish.specimenId,$"Shelf {i+1}   ·   "+model.DisplayName,details,"Cook",model.Icon,
                        depth && galley.pan==0,inside?()=>Order(57,slot,0,version,item.fish.specimenId):null);
                }
                int eligible=0;
                for(int s=0;s<bag.Slots.Count;s++)
                {
                    var pack=bag.Slots[s];
                    if(pack.IsEmpty || !pack.Item.IsFish)continue;
                    for(int i=0;i<pack.Catches.Count;i++)
                    {
                        var fish=pack.Catches[i];
                        if(!GalleyLog.Food(pack.Item,fish))continue;
                        eligible++;
                        int slot=s,which=i;
                        Line(pack.Item.DisplayName,$"Pack   ·   {fish.length*100:0} cm   ·   {fish.depth:0.#} m   ·   Worth ${fish.SalePrice:N0}",
                            "Chill",()=>Order(56,slot,which,version,fish.specimenId),()=>pack.Item.Icon,enabled:inside && shelf.Count<GalleyLog.Capacity);
                    }
                }
                if(eligible==0)Line("No eligible fish in your pack","Bring healthy common or uncommon wild catches. Special, tagged and previously displayed fish are excluded.");
            }
            switch(chapter)
            {
                case CrewPage:
                {
                    if(Race){Guide("Crew links are disabled in Competitive.");break;}
                    Filter("Dive buddies",0);Filter("Duties",1);Filter("Crew games",listingGroup==9?9:2);Filter("Routes",3);Filter("Camera",4);Filter("Rescue",5);Filter("Pelican Submarine",6);Filter("Signal Room",7);
                    if(listingGroup==8)
                    {
                        Filter("Expansions",8);
                        if(!MarketDesk(b,local,out var port))
                        {Guide("Use the lodge or stop above a level shelf. Stand aboard with the bell raised.");break;}
                        bool atSea=b.dock==0;
                        int serial=port.packSerial;
                        bool owner=b.id==port.id;
                        Guide(atSea?"The captain can call a market to a clear shelf. Sailing ends the visit.":
                            "No purchases here. The keeper opens a trial and up to five guests can join.");
                        if(port.offshoreMarket==atSea && port.pack is {Sane:true} play)Line(play.Place,play.Guide(),"Board",BoardPack,
                            takeBack:owner?()=>Order(121,-1,play.game,serial):null,alternate:"End");
                        if(!owner)break;
                        Line("Design "+(packDesign+1),TidalShelf.Export(0,packDesign)+"   ·   Choose a model before opening the deck.","Change",()=>{packDesign=(packDesign+1)%27;FillLedger();});
                        for(int i=0;i<(atSea?1:10);i++)
                        {
                            int pack=i;
                            bool available=new TidalShelf(SteamDiveLobby.Active).Check(i,out _)==DockRight.Active;
                            Line(TidalShelf.Titles[i],TidalShelf.Roles[i],"Trial",()=>Order(121,100+packDesign,pack,serial),
                                takeBack:available?()=>Order(121,200+packDesign,pack,serial):null,alternate:"Host");
                        }
                        break;
                    }
                    if(listingGroup==7)
                    {
                        Line("Signal Room","Set up a game at the lodge table. Friends can take a seat or watch the round.");
                        Line("Shared expedition deck",atHome?"Try the ten expansion crossings together.":"Stop the boat to call the Walking Harbor.","Expansions",()=>{listingGroup=8;FirstListing();});
                        if(!atHome || !berths.TryGetValue(b.dock,out var host))
                        {Guide("Return to a lodge to gather around the table.");break;}
                        var game=host.theatre;
                        int version=game?.version??0;
                        bool own=host.id==MyBerth;
                        if(game!=null)
                        {
                            bool playing=game.Sitting(b.seat);
                            Line(SignalTable.Names[game.mode]+"   ·   "+game.Count+" aboard",game.End?game.won?"Round complete.":"Round ended.":SignalTable.Brief[game.mode],
                                playing?"View":"Sit",()=>{if(playing)OpenTable();else Order(119,28,game.mode,version);},
                                takeBack:playing?()=>Order(119,-2,game.mode,version):null,alternate:"Leave",enabled:playing || !game.End);
                        }
                        if(!own){Guide("Join the keeper’s round. Leaving always returns you to the island.");break;}
                        Guide("Set up to three stations. Each new game replaces the rehearsal on this table.");
                        Line("Setup   ·   "+CodeWord(tableSetup),"Change station "+(tablePart+1)+" or skip to the next one.","Turn",()=>{tableSetup=SignalTable.Cycle(tableSetup,tablePart);FillLedger();},
                            takeBack:()=>{tablePart=(tablePart+1)%3;FillLedger();},alternate:"Next");
                        for(int i=0;i<8;i++)
                        {
                            int gameID=i;
                            string bestTricks=i==2 && host.book.Theatre.bestIllusions>0?"   ·   Fooled "+host.book.Theatre.bestIllusions+"/3":"";
                            Line(SignalTable.Names[i]+((host.book.Theatre.clear&(1<<i))!=0?"   ·   Solved":"")+bestTricks,SignalTable.Brief[i],"Set up",
                                ()=>Order(119,100+tableSetup,gameID,version),enabled:game==null || game.End || game.Count<=1);
                        }
                        break;
                    }
                    if(listingGroup==6)
                    {
                        var craft=capsule;
                        if(craft==null)
                        {
                            Guide("Stop in open water, clear the starboard side and launch from deck. Your main boat stays put.");
                            Line("Pelican Submarine   ·   3 seats","Dive to 48 m. WASD to steer, Ctrl to dive, Space to rise.",
                                "Launch",()=>PressureInput(1),enabled:Certified(h) && OnOwnBoat && !local.Motor.RaftSeat);
                            Line("Shipwright",h.Owns(10)?"Nautilus hull owned.":"Buy the Nautilus collector hull at the shipwright.");
                            Line("Kestrel",h.recorder==3?"Black box recovered.":"Recover the rig recorder.");
                            Line("Brine End",h.railPass==4?"Maintenance route logged.":"Recover the wage packet beyond the grille.");
                            break;
                        }
                        int chair=craft.Seat(b.id);
                        bool steady=craft.Stopped && craft.cycling==0 && !craft.Fault && !craft.tow;
                        bool moored=Alongside(craft,local.Profile.Boat);
                        Guide("Stop to board, scan, set a fix or use the airlock. M closes this panel. Retrieve near the stopped ship.");
                        string stats=$"{craft.yaw:000}°   ·   {craft.depth:0.0} / 48 m   ·   {craft.battery:0}% cell   ·   {craft.integrity:0}% hull   ·   {craft.Count}/3 aboard";
                        if(chair<0)
                        {
                            Line("Pelican Submarine   ·   "+Bearing(local.Motor.View,craft.Lock),stats);
                            if(craft.Count==0)
                            {
                                Line("Helm","Swim to the upper hatch.","Take helm",()=>PressureInput(3),enabled:steady);
                                Line("Empty launch","Retrieve from aboard the stopped boat.","Recall",()=>PressureInput(5),enabled:OnOwnBoat);
                            }
                            else
                            {
                                Line("Observation","Read depth and obstructions ahead.","Board",()=>PressureInput(3,1),enabled:steady && craft.observer==0);
                                Line("Navigation","Set the next fix for the pilot.","Board",()=>PressureInput(3,2),enabled:steady && craft.navigator==0);
                            }
                            break;
                        }
                        Line(SeaRole(chair)+"   ·   "+(craft.tow?"Recovery":"Pelican"),stats,
                            "Exit",()=>PressureInput(4),enabled:steady && SafeLock(craft,local,out _));
                        if(chair==0)
                        {
                            Line("WASD   /   Ctrl dive   /   Space rise","Stop within 4 m of the original slip to return everyone to deck.","Retrieve",()=>PressureInput(5),enabled:steady && moored);
                            if(craft.Count>1)Line("Transfer helm","Navigator first, then observer. You take their seat.","Switch",()=>PressureInput(6),enabled:steady);
                        }
                        if(chair!=2)Line("Sound ahead","Read the seabed 12 m off the bow. Allow four seconds to reset.","Sound",()=>PressureInput(8),enabled:steady);
                        if(chair!=1)
                        {
                            void Fix(int n,string name)=>Line(name,"Share bearing and distance on every station.","Set fix",()=>PressureInput(7,n),enabled:steady);
                            Fix(0,"Mother ship");Fix(1,"The Petrel");
                            if(Wreck?.sound is {revision:>0}){Fix(2,"Stillwater");Fix(3,"Kestrel");Fix(4,"Brine End");}
                        }
                        break;
                    }
                    if(listingGroup==5)
                    {
                        var boatNow=rescueBoat;
                        if(boatNow!=null)
                        {
                            Guide("Slow below 1.3 m/s to board or retrieve. Return within 3½ minutes. The cradle resets in 20 seconds.");
                            Line("Wren   /   "+(boatNow.rider>0?"Two aboard":"One aboard"),$"{Mathf.CeilToInt(210-TideClock+boatNow.released)} s remaining   ·   {Mathf.Abs(boatNow.speed):0.0} m/s");
                            if(boatNow.pilot==b.id)
                                Line("Helm   ·   WASD","Recover the boat within 3.6 m of the lit cradle. Both divers return to deck.","Retrieve",()=>WrenInput(5));
                            else if(boatNow.rider==b.id)
                                Line("Forward seat","Remain seated to return to deck, or leave here in the water.","Leave seat",()=>WrenInput(4));
                            else if(boatNow.distress==b.id)
                                Line("Board at the surface","Release lines first. Swim within 2.5 m of the stopped boat.","Board",()=>WrenInput(3));
                            break;
                        }
                        Guide("Emergency use only. One Wren per boat. A single recovery, then a 20 second reset.");
                        Line("Rescue boat   /   Wren","Stop in open water. A swimmer with low oxygen or critical health can board.");
                        foreach(var mate in berths.Values.OrderBy(x=>x.seat))
                        {
                            if(mate.id==b.id)continue;
                            var target=Source(mate.id);
                            if(target==null || !target.Motor || !target.Motor.IsSwimming)continue;
                            int rescueId=mate.id;
                            Line(mate.name,Bearing(local.Motor.View,target.Body.position)+"   ·   Stay aboard to launch.","Launch",()=>WrenInput(1,rescueId),enabled:OnOwnBoat);
                        }
                        break;
                    }
                    if(listingGroup==4)
                    {
                        Guide("Only opted-in crew appear. Stored on this device with the voyage. No uploads. M cancels the timer.");
                        Line(crop?"Close framing   ·   1.64×":"Wide framing   ·   16:9","Aim after the panel closes. Your unsaved print lasts until the next shot.",
                            proof?"Retake":"3 s timer",()=>ArmCamera(3),takeBack:()=>ArmCamera(8),alternate:"8 s timer",enabled:!Training(b,AtMeet(b)));
                        Line("Long exposure","Aim a lit headlamp for six seconds. Frame the subject again at the end.","Draw",()=>PaintLight(false),
                            takeBack:previousStroke==null?null:()=>PaintLight(true),alternate:"Layer",enabled:!Training(b,AtMeet(b)));
                        Line("Field camera","A new photo replaces the unsaved preview only.",crop?"Go wide":"Crop",()=>{crop=!crop;FillLedger();},
                            takeBack:proof?()=>PreviewPlate(-1):null,alternate:"Preview");
                        Line("My diver   /   "+(b.portrait?"Visible":"Private"),"Allow new crew pictures for this session. Existing prints stay saved.",
                            b.portrait?"Hide me":"Opt in",()=>TeamInput(16,b.portrait?0:1));
                        for(int i=0;i<FieldAlbum.Capacity;i++)
                        {
                            int index=i;
                            bool filled=FieldAlbum.Exists(i);
                            bool onDesk=FieldAlbum.Framed==i;
                            string label="Plate "+(i+1)+(onDesk?"   ·   On desk":"");
                            if(proof)
                                Line(label,filled?"View before replacing a print.":"Empty",!filled?"Keep":confirmPrint==i?"Replace?":"Replace",
                                    ()=>StorePlate(index),takeBack:filled?()=>PreviewPlate(index):null,alternate:"View");
                            else if(filled)
                                Line(label,"Select a photo for your desk.", "View",()=>PreviewPlate(index),
                                    takeBack:()=>{ClearStand();FieldAlbum.Framed=onDesk?-1:index;FillLedger();},alternate:onDesk?"Pack":"Display");
                            else Line(label,"Empty");
                        }
                        if(FieldAlbum.Framed>=0 && FieldAlbum.Condition(FieldAlbum.Framed)>0 && FieldAlbum.HasAccount)
                        {
                            int selectedPlate=FieldAlbum.Framed;
                            Line("Postcard from plate "+(selectedPlate+1),"Replace your account postcard on this PC. It survives deleting a world.",confirmPrint==-30?"Confirm":"Copy",()=>
                            {
                                if(confirmPrint!=-30){confirmPrint=-30;FillLedger();return;}
                                bool ok=FieldAlbum.Promote(selectedPlate);
                                confirmPrint=-1;
                                HarborNotice(ok?"Postcard saved for new games and Shipwright voyages.":"Unable to save this postcard.");
                            });
                        }
                        if(proof)Line("Unsaved print","Keep on a plate above or discard.","Discard",()=>{Destroy(proof);proof=null;confirmPrint=-1;FillLedger();});
                        for(int i=0;i<FieldAlbum.Capacity;i++)
                            if(FieldAlbum.Exists(i))
                            {
                                int index=i;
                                int confirm=-10-index;
                                Line("Remove plate "+(index+1),"Deletes this local print only.",confirmPrint==confirm?"Confirm":"Remove",()=>{
                                    if(confirmPrint!=confirm){confirmPrint=confirm;FillLedger();return;}
                                    ClearStand();FieldAlbum.Remove(index);confirmPrint=-1;FillLedger();
                                });
                            }
                        break;
                    }
                    if(listingGroup==3)
                    {
                        if(Wreck==null)
                        {
                            Guide("Take your first voyage to plot the near shelf.");
                            Line("Chart pending","Set sail at the end of the pier. Return here on deck to plan your trip.");
                            break;
                        }
                        int ticket=b.pollSerial;
                        bool live=b.closing>0;
                        int seconds=Mathf.Max(0,Mathf.CeilToInt(b.closing-TideClock));
                        bool available=local.Profile.AtHarbor || OnOwnBoat;
                        string sky=OceanRenderer.Gale?"Gale":"Calm";
                        string ready=$"{b.shipmates-b.waiting}/{b.shipmates} at pier or aboard   ·   {sky}";
                        string text=live?$"Vote   /   {seconds} s   ·   {Courses[b.nominated]} proposed":
                            b.course>0?"Crew pick   /   "+Courses[b.course]:"Plan your next dive";
                        Guide(live?"Ties favor the proposal, then chart order. A new vote replaces your old one.":
                            "Pin a bearing to your display. Board at the pier as usual. Everyone travels separately.");
                        bool pinned=b.course switch {1=>h.trackPetrel,2=>h.trackMine,3=>h.trackReef,4=>h.trackMorrow,_=>false};
                        int courseOrder=b.course switch {1=>40,2=>53,3=>70,_=>71};
                        Line(text,ready,live?"Abstain":pinned?"Pinned":b.course>0?"Pin":null,
                            live?()=>TeamInput(12,0,ticket):b.course>0 && !pinned?()=>Order(courseOrder):null,enabled:live?available && b.vote>0:!pinned);
                        for(int route=1;route<=4;route++)
                        {
                            int mark=route;
                            if(!RouteMark(Wreck,mark,out _))continue;
                            int votes=berths.Values.Count(x=>x.pollSerial==ticket && x.vote==mark);
                            Line(Courses[mark]+(live?$"   ·   {votes} votes":""),VoyageNote(b,mark),
                                live?(mark==b.vote?"Your vote":"Vote"):b.reopen>TideClock?"Wait":"Propose",
                                ()=>TeamInput(live?12:11,mark,ticket),enabled:available && (live?mark!=b.vote:b.reopen<=TideClock));
                        }
                        foreach(var mate in berths.Values.Where(x=>x.pollSerial==ticket).OrderBy(x=>x.seat))
                            Line(mate.name,mate.readyToSail?"At the pier or aboard":"Away from the pier",live?Courses[mate.vote]:null);
                        break;
                    }
                    var link=b.link;
                    if(listingGroup==1)
                    {
                        Guide("One duty per diver   /   Changing duty replaces the previous perk. Teammates may choose the same one.");
                        Line("Logbook   /   "+h.safeReturns+" safe returns",h.crewXp+" mixed catch XP. Up to five bonus XP per day.");
                        for(int i=0;i<Roles.Length;i++)
                        {
                            int job=i;
                            Line(Roles[i],Jobs[i],b.duty==i?"On duty":"Choose",b.duty==i?null:()=>TeamInput(10,job),enabled:!Linked(b));
                        }
                        break;
                    }
                    if(Linked(b))
                    {
                        bool sender=link.from==b.id;
                        var partner=berths.GetValueOrDefault(link.Other(b.id));
                        Guide("With "+(partner?.name??"your crewmate")+"   /   "+link.Name);
                        if(!link.agreed)
                        {
                            Action cancel=()=>TeamInput(6,0,link.ticket);
                            string offerText=link.kind switch
                            {
                                PairKind.Air=>sender?"Give up to 24 air. Your tank keeps 30.":"Receive up to 24 air from your crewmate.",
                                PairKind.Line=>"A 5.2 m tether. Swim close together to save air.",
                                PairKind.Hands=>"Choose in secret. No stakes. Both hands reveal together.",
                                _=>"Swim in the same direction within 3.5 m to save 8% air."
                            };
                            Line(sender?"Offer sent":"Invitation",offerText,sender?"Cancel":"Accept",sender?cancel:()=>TeamInput(5,0,link.ticket),
                                takeBack:sender?null:cancel,alternate:"Decline");
                            break;
                        }
                        Line(link.Name,PartnerReadout(b),"End",()=>TeamInput(6,0,link.ticket));
                        if(link.kind==PairKind.Hands && link.shown<=0)
                        {
                            for(int j=1;j<=3;j++)
                            {
                                int move=j;
                                bool locked=pickTicket==link.ticket;
                                Line(Throws[j],locked?"Waiting for the other hand":"Lock your choice",locked && localPick==j?"Chosen":"Play",
                                    ()=>TeamInput(6+move,0,link.ticket),enabled:!locked);
                            }
                        }
                        break;
                    }
                    bool games=listingGroup is 2 or 9;
                    if(games)
                    {
                        bool hands = listingGroup == 9;
                        Line(hands ? "Hand games" : "Pier races", hands ?
                            "Choose a nearby diver and play rock paper scissors." :
                            "Pick a course at the pier. Other divers can join before the start.",
                            hands ? "Pier races" : "Hand games", () => {listingGroup = hands ? 2 : 9; FirstListing();});
                        if(!hands && b.dock==0)
                        {
                            Guide("Dock at a house to start a race. Hand games work on deck, too.");
                            break;
                        }
                    }
                    if(listingGroup==2 && b.dock!=0)
                    {
                        var race=AtMeet(b);
                        bool open=race?.Running==true;
                        int code=race?.ticket??0;
                        void Enrol(int mode){TeamInput(13,mode,code);CloseLedger();}
                        if(open)
                        {
                            bool running=Training(b,race);
                            bool late=TideClock>=race.go;
                            Guide("Practice has no entry fee or stakes. Finish or leave to restore normal swimming.");
                            Line(SpratCourse.Names[race.game]+"    /    "+race.joined+" entered",SpratCourse.Rules[race.game],
                                running?"Leave":late?"Spectate":"Join",running?()=>{TeamInput(14,0,code);CloseLedger();}:
                                late?()=>CloseLedger():()=>Enrol(race.game));
                            foreach(var mate in berths.Values.Where(x=>Entered(x,race)))
                                Line(mate.name,mate.back?"Back on shore":race.game==4?mate.id==race.seeker?"Seeker":"Hider":
                                    race.game==2?mate.lap+" of 5 gates":mate.swimScore+" points");
                            break;
                        }
                        if(race?.closed==true)Line("Last round   /   "+SpratCourse.Names[race.game],RaceResult(race));
                        bool poised=berths.TryGetValue(b.dock,out var wharf) && SpratCourse.StartLine(wharf.Local(local.Body.position));
                        for(int i=1;i<=4;i++)
                        {
                            int mode=i;
                            int best=i==1?h.spratBest:i==2?h.swimBest:i==3?h.bellBest:0;
                            string record=best<=0?"":i==2?$"   /   Best {best*.01f:0.00} s":$"   /   Best {best}";
                            Line(SpratCourse.Names[i]+record,SpratCourse.Rules[i],poised?"Play":"At pier",()=>Enrol(mode),enabled:poised);
                        }
                        CourseOptions(h,poised,code,(title,note,button,click,enabled)=>Line(title,note,button,click,enabled:enabled));
                        Guide("Stand halfway down the pier with empty hands to start.");
                        break;
                    }
                    if(!games)Line("Mixed catch   /   "+(b.runUntil>TideClock?b.runCount:0)+" in a row",
                        "Only divers past the tutorial count. Land three fish across two species together, or three species solo.");
                    Guide(games?"Challenge a nearby crewmate on land or deck with empty hands.":"Dive together   /   Y accepts or releases a link. M opens this panel.");
                    if(berths.Count<2)Line("Sailing solo",games?"Meet a crewmate at the pier for hand games.":"Invite a crewmate on your next voyage. You can still select a duty.");
                    foreach(var mate in berths.Values.OrderBy(x=>x.seat))
                    {
                        if(mate.id==b.id)continue;
                        int guest=mate.id;
                        string headingName=mate.name+"   ·   "+Roles[Mathf.Clamp(mate.duty,0,4)];
                        if(Linked(mate)){Line(headingName,"Already paired");continue;}
                        if(games)Line(headingName,"Rock paper scissors   ·   Stand within 3 m","Challenge",()=>TeamInput(4,guest));
                        else
                        {
                            Line(headingName,"Swim in step for 8% less air use. A tether releases at 5.2 m.","Swim",()=>TeamInput(1,guest),
                                takeBack:()=>TeamInput(2,guest),alternate:"Tether");
                            Line("Give air to "+mate.name,"Offer up to 24. You keep at least 30. Stay within 2.75 m.","Offer",()=>TeamInput(3,guest));
                        }
                    }
                    break;
                }
                case LabPage:
                {
                    var log=h.Lab;
                    var rate=log.Income(h,Resolve);
                    bool canStudy=CanStudy(b,local.Body.position);
                    bool inside=canStudy;
                    int rev=log.revision;
                    Action SendLab(int op,int arg=0,int target=0)=>()=>Order(op,arg,target,rev);
                    Filter("Earnings",0);
                    Filter("Research",1);
                    Filter("Study",2);
                    Filter("Predators",3);
                    Filter("Habitat",4);
                    Filter("Nursery",5);
                    Filter("Surveys",6);
                    Filter("Requests",7);
                    Filter("Trophies",8);
                    switch(listingGroup)
                    {
                        case 0:
                        {
                            int available=(int)log.bank;
                            string time=available>=rate.limit?"Full":rate.hourly<.001?"Add a live fish":
                                rate.limit-log.bank>=rate.hourly?$"Full in {(rate.limit-log.bank)/rate.hourly:0.#} h":
                                $"Full in {Math.Ceiling((rate.limit-log.bank)*60/rate.hourly):N0} min";
                            Line($"Exhibition income    ${available:N0} / ${rate.limit:N0}",$"${rate.hourly:0.0} per hour    ·    {time}",
                                "Collect",SendLab(21),model:0,enabled:canStudy && available>0);
                            Line("Top exhibit    ·    "+rate.best,$"{rate.unique} species    ·    House +{(h.Tier-1)*12}%    ·    Collections +{Math.Min(6,HarborLog.Bits(log.awards))*2.5:0.#}%",house:"Haven/CollectionView");
                            Line($"Research    ·    {log.points} RP",$"{log.studies} specimens studied    ·    {rate.research*60/MarineRules.Current.passiveMinutes:0.#} RP per hour","View tree",()=>{listingGroup=1;FirstListing();},model:1);
                            Line("While you’re away",$"Up to {MarineRules.Current.offlineHours[h.Tier-1]} h of earnings. Journal copies earn nothing.");
                            break;
                        }
                        case 1:
                            if(!Race && h.coves?.Exists(x=>x?.kind==2)==true)
                                Line("Paired reef trial","Match two stones in a wild reserve. Change just one condition.","Field notes",()=>{
                                    OpenChapter(3);yardRow=h.coves.FindIndex(x=>x?.kind==2);listingGroup=19;FirstListing();
                                });
                            var branches=MarineRules.Current.research;
                            for(int k=0;k<branches.Length;k++)
                            {
                                int j=k;
                                var line=branches[j];
                                string gate=log.Lock(j,h.Tier);
                                Line($"{line.name}    {log.Rank(j)} / {line.max}",gate??line.benefit,
                                    gate!=null?"Locked":$"{log.Cost(j)} RP",SendLab(22,j),model:new[]{11,2,10,7,3,9,1}[j],
                                    enabled:canStudy && gate==null && log.points>=log.Cost(j));
                            }
                            break;
                        case 2:
                            foreach(var e in h.tank)
                            {
                                if(e.replica)continue;
                                var kind=Resolve(e.species);
                                if(!kind)continue;
                                var f=e.fish;
                                Line($"{kind.DisplayName}   ·   {f.length*100:0} cm",f.Grade(kind),f.studied?"Recorded":"Study",
                                    SendLab(23,f.exhibitId),()=>f.Portrait(kind),enabled:canStudy && !f.studied);
                            }
                            if(count==0)Line("Bring a live specimen home","Choose Keep at the market, then add it to a tank.","Add fish",()=>OpenChapter(1));
                            break;
                        case 3:
                            var rules=MarineRules.Current;
                            if(log.landed>0)
                            {
                                var kind=rules.predators[log.landed-1];
                                Line(kind.name,log.aboard?"Secured alongside":"Swim back and board your boat.",$"Sell  ${kind.price}",SendLab(26),model:3,enabled:log.aboard && canManage);
                                Line("Conservation",$"Return this specimen to the ocean for {kind.research} RP.","Release",SendLab(26,1),model:8,enabled:log.aboard && canManage);
                                Line("Long-term study",h.Tier<3?"Requires Captain’s Manor":"Use a dedicated research tank at home.","Study",SendLab(26,2),model:1,enabled:inside && h.Tier>=3 && log.aboard);
                            }
                            else Line("Predator capture","Dodge a rush. Equip your net and press E to clip the line. Stay within 5 m.");
                            Line($"Restraint lines   {log.lines} / 3","One per capture. A friend can clip a second line to help.",$"Buy  ${rules.linePrice}",SendLab(27),model:3,enabled:canStudy && log.lines<3 && local.Profile.Balance>=rules.linePrice);
                            if(log.sanctuary!=null)
                            for(int k=0;k<log.sanctuary.Count;k++)
                            {
                                var exhibit=log.sanctuary[k];
                                int enclosure=k;
                                int release=log.rehearsal?.Find(exhibit)?.site??0;
                                string region=release is >=1 and <=3?Rehearsal.Habitats[release-1]:"Under study";
                                Line("Sanctuary   ·   "+exhibit.species,$"{exhibit.fish.length:0.0} m   ·   "+region,"Release",SendLab(28,k),
                                    takeBack:!Race && inside?()=>Rehearse(enclosure):null,alternate:"Rehearse",enabled:inside);
                            }
                            if(!Race && log.rehearsal is {site:>0} trail)
                                Line("Transmitter   ·   "+trail.species,trail.Telemetry(local.Profile.Expedition.voyages));
                            break;
                        case 4:
                            if(berths.TryGetValue(b.dock,out var view))
                            for(int k=0;k<view.book.Tier-2;k++)
                            {
                                int slot=k;
                                var tank=view.book.Lab.sanctuary;
                                Line($"Sanctuary {slot+1}",tank!=null && slot<tank.Count?tank[slot].species:"Reinforced predator tank","View",()=>InspectPool(view.id,slot),model:9);
                            }
                            for(int k=0;k<waters.Length;k++)
                            {
                                bool selected=log.habitat==k;
                                int unlock=k<2?2:3;
                                string band=k switch{0=>"Above 12 m",1=>"12–29 m",2=>"30–59 m",_=>"60 m or deeper"};
                                Line(waters[k],band+"   ·   Matching fish earn 25% extra",selected?"Active":h.Tier<unlock?$"Level {unlock}":"Use",SendLab(29,k),model:k+4,enabled:inside && !selected && h.Tier>=unlock);
                            }
                            break;
                        case 5:
                            if(b.dock!=0 && b.dock!=b.id && berths.TryGetValue(b.dock,out var hostTank) &&
                                hostTank.book!=null && hostTank.book.Tier>=3)
                            {
                                var family=hostTank.book.Lab.Broods;
                                for(int k=0;k<family.Count && k<hostTank.book.Tier-2;k++)
                                {
                                    int cradle=k;
                                    var brood=family[k];
                                    var kind=Resolve(brood.fry.species);
                                    var status=brood.seconds<=0?"Ready for the owner":$"{Math.Ceiling(brood.seconds/60.0)} min";
                                    Line($"Host nursery {k+1}   ·   {kind?.DisplayName}",
                                        $"#{brood.first} + #{brood.second}   ·   {status}   ·   View only","View",
                                        ()=>InspectPool(hostTank.id,2+cradle),()=>kind?.Icon,enabled:canStudy);
                                }
                            }
                            if(h.Tier<3){Line("Your nursery","Upgrade to Captain’s Manor to raise fish.");break;}
                            for(int j=0;j<log.Broods.Count;j++)
                            {
                                var bed=log.Broods[j];
                                var kind=Resolve(bed.fry.species);
                                int slot=j;
                                bool hatchReady=bed.seconds==0;
                                bool room=h.kept.Count<HarborLog.KeepLimit;
                                var child=bed.fry.fish;
                                string result=hatchReady?$"{MarineLog.Trait(child)}   ·   {child.length*100:0.#} cm":
                                    $"Hatching in {Math.Ceiling(bed.seconds/60.0)} min";
                                if(hatchReady && !room)result+="   ·   Free a Kept slot. Your fish is safe.";
                                Line(kind?.DisplayName+$"   ·   #{bed.first} + #{bed.second}",result,
                                    hatchReady && room?"Collect":"View",hatchReady && room?SendLab(31,j):()=>InspectPool(b.id,2+slot),()=>kind?.Icon,enabled:inside);
                            }
                            if(log.Broods.Count>=h.Tier-2)break;
                            if(log.cooldown>0){Line("Nursery resting",$"Ready in {Math.Ceiling(log.cooldown/60.0)} min.");break;}
                            var first=h.tank.Find(e=>e.fish.exhibitId==parentId);
                            if(first==null || !log.Suitable(first,Resolve(first.species)))first=null;
                            var second=h.tank.Find(e=>e.fish.exhibitId==mateId);
                            var hatchRules=MarineRules.Current;
                            int free=Math.Max(0,HarborLog.KeepLimit-h.kept.Count);
                            if(first!=null && second!=null && first!=second && first.species==second.species && log.Suitable(second,Resolve(second.species)))
                            {
                                var x=first.fish;
                                var y=second.fish;
                                Line(Resolve(first.species).DisplayName+"   ·   Review pair",$"#{parentId}   {MarineLog.Trait(x)} + #{mateId}   {MarineLog.Trait(y)}",
                                    "Change",()=>{mateId=0;FirstListing();});
                                Line("One young fish",MarineLog.OffspringSize(x,y)+$"   ·   {hatchRules.mutate:P0} new color roll. Otherwise a parent’s color may carry over.");
                                Line("Nursery care",$"Both stay in care for {hatchRules.broodMinutes} min. Each adult breeds once. Rest time {hatchRules.restMinutes} min.");
                                Line("Kept   ·   "+free+" open",free>0?"The young fish waits safely if the last slot fills.":"Make room before collecting. The nursery holds the young fish.",
                                    "Pair",SendLab(30,x.exhibitId,y.exhibitId),enabled:inside);
                                break;
                            }
                            Line(first==null?"Choose a wild pair":"Mate for #"+parentId+"   ·   "+Resolve(first.species).DisplayName,
                                $"Same species and habitat. {log.Broods.Count} / {h.Tier-2} nurseries in use. Each adult breeds once.",
                                first==null?"Habitat":"Reset",()=>{parentId=mateId=0;if(first==null)listingGroup=4;FirstListing();});
                            foreach(var e in h.tank)
                            {
                                var kind=Resolve(e.species);
                                if(!log.Suitable(e,kind) || first!=null && first.species!=e.species)continue;
                                if(e==first)continue;
                                int id=e.fish.exhibitId;
                                Line(kind.DisplayName+"   ·   #"+id,$"{e.fish.length*100:0} cm   ·   {e.fish.State}   ·   {MarineLog.Trait(e.fish)}",first==null?"Choose":"Review",
                                    first==null?()=>{parentId=id;mateId=0;FirstListing();}:()=>{mateId=id;FirstListing();},()=>kind.Icon,enabled:inside);
                            }
                            break;
                        case 6:
                            if(album>=0)
                            {
                                Line(MarineLog.collections[album],"First recorded species and undiscovered examples.","Back",()=>{album=-1;FirstListing();});
                                var seen=new HashSet<string>();
                                foreach(var rec in local.Profile.Journal)
                                {
                                    var kind=Resolve(rec.speciesId);
                                    if(!kind || rec.caught<1)continue;
                                    seen.Add(rec.speciesId);
                                    if(MarineLog.Zone(rec.firstDepth)!=album)continue;
                                    Line(kind.DisplayName,$"{rec.caught} caught    ·    Best {rec.longest*100:0} cm",portrait:()=>kind.Icon);
                                }
                                foreach(var kind in PelagicCatalog.All.Where(k=>PelagicCatalog.Band(k.SpeciesNumber-1)/2==album && !seen.Contains(k.ItemId)).Take(4))
                                    Line("Undiscovered",waters[album],portrait:()=>kind.Icon,shadow:true);
                                break;
                            }
                            for(int k=0;k<MarineLog.collections.Length;k++)
                            {
                                int j=k;
                                bool claimed=(log.awards&(1<<k))!=0;
                                bool complete=log.CanClaim(k,h,local.Profile.Journal);
                                int progress=log.Count(k,h,local.Profile.Journal);
                                string item=MarineLog.collections[k]+$"    {progress} / {MarineRules.Current.goals[k]}";
                                string reward=HarborLog.Bits(log.awards)>=6?"Sponsorship at 15% cap":"+2.5% sponsorship";
                                Line(item,claimed?"Awarded    ·    "+reward:$"Reward   ·   {MarineRules.Current.awardRP} RP    ·    "+reward,
                                    complete?"Claim":j<4?"View":"Recorded",complete?SendLab(32,k):()=>{album=j;FirstListing();},model:k<4?k+4:k==4?2:k==5?9:8,enabled:complete?inside:j<4);
                            }
                            break;
                        case 7:
                            if(h.Tier<2){Line("Research requests","Upgrade to Harbor Pavilion to unlock requests.");break;}
                            int done=Math.Max(0,log.Progress(log.requestIndex,local.Profile.Journal)-log.baseline);
                            bool ready=log.goal>0 && done>=log.goal;
                            Line(MarineLog.tasks[log.requestIndex]+(log.goal==0?"":$"    {done} / {log.goal}"),
                                $"No deadline    ·    Reward {MarineRules.Current.requestRP*h.Tier} RP",log.goal==0?"Accept":"Claim",SendLab(33),model:0,enabled:inside && (ready || log.goal==0));
                            if(!ready)Line("Choose another request","Replaces this task and its progress.","Replace",SendLab(33,1),model:10,enabled:inside);
                            Line("Completed requests",log.contracts+" delivered");
                            break;
                        case 8:
                            void Trophy(int key,string name,string goal)
                            {
                                bool active=log.honor==key,owned=log.Earned(key);
                                Line(name,active?"On your writing desk":owned?"Ready to display":goal,
                                    active?"Remove":owned?"Display":"Locked",SendLab(34,active?0:key),model:7+key,enabled:inside && owned);
                            }
                            Trophy(1,"Pearl of mercy","Free a trapped fish or release a predator.");
                            Trophy(2,"Hunter’s tooth","Secure your first predator.");
                            Trophy(3,"Navigator’s star","Complete a survey or research request.");
                            break;
                    }
                    Guide(!canStudy?"Visit your home desk to collect income and conduct research.":
                        b.dock!=b.id?"Crew lodge    ·    Your research and rewards are personal.":$"{log.points} research points    ·    {h.Plan.name}");
                    break;
                }
                case 0:
                    Filter("Decor",0);
                    if(Race)Filter($"Visit homes ({berths.Count})",1);
                    else
                    {
                        Filter("Museum",2);
                        Filter("Galley",3);
                        Filter("Orders",4);
                        Filter("Restore",5);
                        Filter("Pets",6);
                        Filter("Locker",7);Filter("Loft",8);
                        if(listingGroup is not (2 or 3 or 4 or 5 or 6 or 7 or 8))listingGroup=0;
                    }
                    if(!Race && listingGroup==8)
                    {
                        var loft=h.Loft;
                        Guide(atHome?"Choose a station. Number keys adjust your work.":"Return to the island to use the loft.");
                        if(loft.edition>0 && loft.lead is >=0 and <3)
                            Line("Gazette   ·   No. "+loft.edition+"   ·   "+SaltLoft.Leads[loft.lead],
                                loft.edition>loft.delivery?"A reply will reach the pier after your next voyage.":loft.HasCourier?
                                "A reader came by boat. Find the amber lamp on the left as you walk out.":SaltLoft.Response[loft.lead]);
                        if(loft.HasCourier)Line(SaltLoft.GuestsBySea[loft.pressLead]+"   ·   No. "+loft.pressIssue,
                            loft.pressSeen==0?"Face the visitor halfway along the pier and interact.":"Inspect the "+SaltLoft.CargoBySea[loft.pressLead]+" beside the visitor.");
                        int clipping=loft.PressPage(pressPage);
                        if(clipping>=0)Line("Correspondence   ·   "+HarborLog.Bits(loft.pressArchive&511)+"/9   ·   "+SaltLoft.GuestsBySea[clipping/3],
                            SaltLoft.PressNotes[clipping],HarborLog.Bits(loft.pressArchive&511)>1?"Next":null,
                            HarborLog.Bits(loft.pressArchive&511)>1?()=>{pressPage=loft.PressPage(clipping+1);FillLedger();}:null);
                        if(loft.fiber>0 || loft.loaned>0)Line("The return boat",loft.loaned>0?"Waiting for a captain.":"Rigging fibers received   ·   "+HarborLog.Bits(loft.fiber)+" of 3   ·   Shipwright → Tackle");
                        if(loft.guestBook!=0)
                            for(int seat=0;seat<SaltLoft.Stories.Length;seat++)
                                if((loft.guestBook&(1<<seat))!=0)Line("Supper log   ·   "+SaltLoft.Dishes[seat%3],SaltLoft.Stories[seat]);
                        if(loft.cam!=0)Line("Pier display   ·   Mechanical swallow",loft.repair==1?
                            "The beak points downwind. Look on the middle post as you walk out.":
                            "The beak taps as the swell lifts. Look on the middle post as you walk out.");
                        if(loft.visit is >0 and <=27)
                        {
                            int group=(loft.visit-1)%3;
                            bool canStartShow=atHome && local.Motor.IsGrounded && !local.Motor.IsSwimming;
                            Line("Outdoor tour   ·   "+ExhibitionPlan.Piers[group],
                                canStartShow?"Radio helm visits one pier. Three piers lets you redesign between stops.":"Step ashore to take your display on tour.",
                                "Radio helm",()=>{CloseLedger();Order(123,2,b.dock,loft.revision);},enabled:canStartShow,
                                takeBack:canStartShow?()=>{CloseLedger();Order(123,3,b.dock,loft.revision);}:null,alternate:"Three piers");
                            if(loft.circuitJourneys>0)
                            {
                                int groupPage=journeyPage%3;
                                int response=(loft.circuitLast>>(groupPage*3))&7;
                                int slot=response==1?0:response==2?1:2;
                                int collection=HarborLog.Bits((loft.circuitGifts>>(groupPage*3))&7);
                                Line(ExhibitionPlan.Piers[groupPage]+"   ·   "+collection+"/3 souvenirs"+(collection==3?"   ·   Lights hung":""),
                                    ExhibitionPlan.Read(groupPage*3+slot),"Next pier",()=>{journeyPage=(groupPage+1)%3;FillLedger();});
                            }
                            if(loft.circuitCount>0)Line("Return log   ·   "+loft.circuitCount+" tours   ·   Best "+loft.circuitBest,
                                HarborLog.Bits(loft.circuitAudience&7)+"/3 piers   ·   "+HarborLog.Bits(loft.circuitLights&511)+"/9 live demonstrations");
                        }
                        int reaction=loft.TourNote(exhibitionNote);
                        if(reaction>=0)
                        {
                            Line(SaltLoft.Audience[reaction/3]+"   ·   "+SaltLoft.Models[reaction%3]+"   ·   "+loft.TourCount+"/9",
                                ExhibitionPlan.Read(reaction),"Redesign",()=>OpenLoft(5),enabled:atHome,
                                takeBack:loft.TourCount>1?()=>{exhibitionNote=loft.TourNote(reaction+1);FillLedger();}:null,alternate:"Next note");
                            Line("Exhibition log   ·   Best "+loft.tourRecord,
                                HarborLog.Bits(loft.tourLayouts)+" / 27 layouts. Earn more by meeting the request and keeping every stop visible.");
                        }
                        for(int i=0;i<9;i++)
                        {
                            int station=i;
                            Line(SaltLoft.Titles[i],SaltLoft.Tasks[i],"Enter",()=>OpenLoft(station),enabled:atHome);
                        }
                        if(atHome && berths.TryGetValue(b.dock,out var lodge))
                        {
                            var board=lodge.book.Loft;
                            for(int i=0;i<Capacity;i++)
                            {
                                int ix=i;
                                var sitter=berths.Values.FirstOrDefault(t=>t.seat==ix && t.dock==b.dock);
                                int work=board.Nook(i);
                                bool active=(lodge.nookInvites&(1<<i))!=0;
                                if(b==lodge && sitter!=null && sitter!=b)Line("Invite   ·   "+sitter.name,"This visit only. Returning guests keep their nook.",active?"Revoke":"Invite",()=>Order(118,ix,0,board.revision));
                                bool myNook=b.nookSlot==ix+1 && (b==lodge || (lodge.nookInvites&1<<b.seat)!=0);
                                if(work!=0)Line((myNook?"Your nook ":"Nook ")+(i+1)+"   ·   "+SaltLoft.Models[(work-1)%3],"Arrange matching light and key to solve.","View",()=>OpenLoft(7,ix),
                                    takeBack:b==lodge || myNook?()=>Order(118,ix,1,board.revision):null,alternate:"Archive");
                            }
                        }
                        break;
                    }
                    if(!Race && listingGroup==7)
                    {
                        bool home=CanUseLocker(b,local.Body.position);
                        var profile=local.Profile;
                        int current=profile.Optic;
                        Line(profile.Suit.displayName+"    /    "+OpticLabel(current),
                            OpticStats(current)+"    ·    One helmet mount",b.locker?"Shut":"Open",()=>Order(68,b.locker?0:1),enabled:home);
                        var lamps=EquipmentCatalog.Get(Gear.Lamp);
                        void Mount(int slot)
                        {
                            if(!profile.OwnsOptic(slot))return;
                            bool worn=slot==current;
                            var icon=slot<0?TackleCatalog.Tier(TackleCatalog.Current.optics,-slot).icon:
                                slot==1?EquipmentCatalog.Current.starterLampIcon:lamps.At(slot-1)?.icon;
                            string change=worn?"Fitted   ·   "+OpticStats(slot):OpticStats(current)+"   →   "+OpticStats(slot);
                            Line(OpticLabel(slot),change,worn?"Unclip":"Equip",()=>Order(69,worn?0:slot,0,current),()=>icon,
                                takeBack:home?()=>LockerPreview(b,slot):null,alternate:"Preview",enabled:home && b.locker);
                        }
                        for(int i=1;i<=profile.LampLevel;i++)Mount(i);
                        for(int i=1;i<=profile.VisionLevel;i++)Mount(-i);
                        Guide(home?"Your gear only. Open to change the mount. F for lamps, N for night vision.":"Step inside your crew’s lodge to try on your gear.");
                        break;
                    }
                    if(!Race && listingGroup==6)
                    {
                        bool home=atHome && CanStudy(b,local.Body.position);
                        int revision=h.petRevision;
                        for(int i=1;i<=2;i++)
                        {
                            int crab=i;
                            bool here=h.pet==i;
                            Line(PetName(h,i)+(here?"    ·    At home":""),
                                i==1?"Reef hermit    /    Tucks into a striped whelk.":"Blue fiddler    /    Waves with one large claw.",
                                here?"View":"Invite",()=>{if(here)VisitDrifter(b);else Order(65,crab,0,revision);},enabled:home,
                                takeBack:here && home?()=>Order(65,0,0,revision):null,alternate:"Let out");
                        }
                        if(home && h.pet is 1 or 2)
                        {
                            int pet=h.pet;
                            Line("Say hello","Watch your friend answer from the shelter.","Wave",()=>{Order(67,pet,0,revision);VisitDrifter(b);});
                            var row=new VisualElement();
                            row.AddToClassList("line");
                            var field=petName=new TextField(){maxLength=20,value=PetName(h,pet)};
                            field.style.flexGrow=1;
                            field.style.height=38;
                            field.style.fontSize=19;
                            var inputBox=field.Q("unity-text-input");
                            if(inputBox!=null)
                            {
                                inputBox.style.backgroundColor=new Color(.039f,.141f,.184f);
                                inputBox.style.color=new Color(1,.916f,.79f);
                                inputBox.style.paddingLeft=12;
                            }
                            field.style.marginRight=18;
                            row.Add(field);
                            var save=BindPetEntry(field,pet,revision);
                            save.AddToClassList("action");save.AddToClassList("gold");row.Add(save);
                            rows.Add(row);
                        }
                        Guide(home?"Choose one visitor. Names stay with your home. Your friends are safe while you’re away.":"Visit your home to invite or name a companion.");
                        break;
                    }
                    if(!Race && listingGroup==5)
                    {
                        Repair(1,"Saltwater garden",h.poolStage,"Rivet the frame","Install reed filter");
                        Repair(2,"Windwatch",h.stationStage,"Raise mast","Fit instruments");
                        if(h.stationStage==2)Tool("Weather",()=>{OpenChapter(5);listingGroup=1;FirstListing();});
                        Line($"Your tidepool    ·    {h.Outside} / {HarborLog.PoolLimit}",
                            "Real fish up to 68 cm. Each keeps an indoor place.",
                            "In tanks",()=>{OpenChapter(1);collectionPage=2;FirstListing();},enabled:h.poolStage==2);
                        foreach(var jar in h.tank.Where(e=>e.outdoors))
                        {
                            var kind=Resolve(jar.species);
                            int version=b.tankRevision;
                            if(kind)Line(kind.DisplayName,$"{jar.fish.length*100:0} cm   ·   {jar.fish.Grade(kind)}",
                                "Indoors",()=>Order(64,jar.fish.exhibitId,0,version,jar.fish.specimenId),()=>jar.fish.Portrait(kind),enabled:atHome);
                        }
                        Guide("At your home desk, review and confirm one part per repair. Salvage at the Petrel.");
                        break;
                    }
                    if(!Race && listingGroup is 3 or 4)
                    {
                        KitchenRows();
                        break;
                    }
                    if(!Race && listingGroup==2)
                    {
                        var gallery=berths.GetValueOrDefault(b.dock)??b;
                        var owner=gallery.book;
                        bool inside=InsideHome(gallery,local.Body.position);
                        bool edit=inside && gallery.id==MyBerth;
                        int current=owner.museumRevision;
                        bool reviewed=ReviewedMuseum(owner);
                        Guide(!inside?"Go inside a house to inspect its museum.":!edit?"Visiting "+gallery.name+"   ·   Inspect the exhibits.":
                            "A free display near your first tank. Bones and inlays move with the case. Your catches stay put.");
                        if(gallery.id==MyBerth)
                        {
                            Line("Personal museum",proposedCase==1?"By the aquarium   ·   Port side":"Reading aisle   ·   Port side",
                                "Move preview",()=>{proposedCase=3-proposedCase;examinedCase=0;FillLedger();});
                            bool place=reviewed && proposedCase!=owner.museum;
                            Line(owner.museum==0?"Set up the case":"Move the collection",HasContents(owner)?
                                "Inspect before placing. Packing returns the pike to your desk.":"Collect a fossil, discover the Petrel or choose a journal fish below.",
                                place?"Place":"Preview",place?()=>Order(54,proposedCase,revision:current):()=>ViewMuseum(gallery,proposedCase,-1),
                                enabled:edit && HasContents(owner),takeBack:edit && owner.museum!=0?()=>Order(54,0,revision:current):null,alternate:"Pack up");
                        }
                        if(owner.museum!=0)
                            for(int i=0;i<(owner.Service.Honors!=0?4:3);i++)
                            {
                                int index=i;
                                Line(MuseumLabel(owner,index),MuseumDescription(owner,index),"Inspect",()=>ViewMuseum(gallery,owner.museum,index),enabled:inside);
                            }
                        if(!edit)break;
                        if(!string.IsNullOrEmpty(h.showFish))Line("Return to the Petrel helm","Remove only the display copy.","Remove",()=>Order(55,revision:current));
                        foreach(var record in local.Profile.Journal)
                        {
                            var fish=Resolve(record.speciesId);
                            if(record.caught<=0 || record.longest<=0 || !fish || !fish.IsFish || !fish.HasModel)continue;
                            bool chosen=h.showFish==record.speciesId;
                            Line(fish.DisplayName,$"Journal replica   ·   Best catch {record.longest*100:0} cm",chosen?"Selected":"Choose",
                                ()=>Order(55,revision:current,specimen:record.speciesId),()=>fish.Icon,enabled:!chosen);
                        }
                        break;
                    }
                    if(listingGroup==0)
                    {
                        Guide(!canManage?"Go home or board your boat to buy decor.":"Buy a decoration to place it on your island. Each purchase stays with this voyage.");
                        for(int i=0;i<5;i++)if(i!=3 || h.Tier==1)Shop(i);
                        break;
                    }
                    Guide(b.dock==0?"Take the helm and sail back to your pier.":
                        "Walk across the bridges to visit friends. Only the owner can change a house.");
                    foreach(var card in berths.Values.OrderBy(x=>x.seat))
                    {
                        bool here=b.dock==card.id;
                        Line(card.name+(card.id==MyBerth?"   ·   Your island":""),$"Level {card.book.Tier}  ·  {card.book.Plan.name}    /    {card.book.tank.Count(e=>e.aquarium>0)} fish    /    {card.book.cups} {(card.book.cups==1?"cup":"cups")}",
                            here?"You’re here":"Via bridge",null,house:card.book.Plan.Preview);
                    }
                    break;
                case 1:
                {
                    bool withCrew=TryCrewLodge(b,out var crewHome);
                    if(collectionPage is CrewTankPage or CrewResidentsPage)
                    {
                        if(withCrew)
                        {
                            CrewTankRows(b,crewHome,(title,note,button,click,portrait)=>Line(title,note,button,click,portrait));
                            if(count==0)EmptyCollection(collectionPage==CrewResidentsPage?"Room to grow":"Share a favorite catch",
                                collectionPage==CrewResidentsPage?"Share a copy from Crew tank or switch aquariums.":
                                "Catch a fish first. You can share a copy from your hand, kept fish or journal.");
                            break;
                        }
                        collectionPage=viewTank=0;
                    }
                    // A guest can furnish a gallery that does not exist at home.
                    // Use one book for the selected tank and all of its capacity checks.
                    var tankBook=withCrew && collectionPage==6?crewHome.book:h;
                    var plan=tankBook.Plan;
                    int revision=b.tankRevision;
                    if((uint)viewTank>plan.tanks.Length)viewTank=0;
                    int target=viewTank;
                    bool space=tankBook.Available(target)>0;
                    var records=local.Profile.Journal.Where(r=>r.caught>0 && r.longest>0).ToList();
                    var displayed=h.PersonalSpecies();
                    int slots=target==0?tankBook.capacity:plan.tanks[target-1].slots;
                    int used=slots-tankBook.Room(target);
                    if(withCrew)Filter("Crew tank",CrewTankPage);
                    Filter(withCrew?"Kept":$"Kept ({h.kept.Count})",0);
                    Filter(withCrew?"Unlocked":$"Unlocked ({records.Count})",1);
                    Filter(withCrew?"My tanks":$"In tanks ({used}/{slots})",2);
                    Filter("Tagging",3);
                    if(!Race)
                    {
                        var hitch=h.Passenger;
                        Filter(hitch.Riding?"Net •":"Net",4);
                        Filter("Studies",5);
                        Filter("Tank decor",6);
                        if(collectionPage==6)
                        {
                            var destination=withCrew?crewHome:b;
                            var tanks=plan.tanks;
                            int number=Mathf.Max(1,target),ticket=h.reefRevision,turn=destination.reefTurn;
                            int showing=destination.ReefStyle(number);
                            bool taken=withCrew && showing!=0 && destination.Sponsor(number)!=b.id;
                            bool editable=withCrew?CanStudy(b,local.Body.position):canManage;
                            void PlaceStyle(int style)
                            {
                                var order=new CoopInput{type="harbor",slot=withCrew?CrewReef:124,specimen=style,
                                    aquarium=number,rescueTarget=destination.id,revision=ticket,cargoRevision=turn};
                                if(!school.Replica && peers.TryGetValue(MyBerth,out var buyer))HarborOrder(MyBerth,buyer,order);
                                else Send(order);
                                nextRefresh=Time.time+.27f;
                            }
                            Tool(tanks[number-1].name+(tanks.Length>1?"  ›":""),()=>{
                                viewTank=number%tanks.Length+1;
                                FirstListing();
                            },false,tanks.Length>1,"tank-filter");
                            Guide(!editable?"Visit the lodge to decorate.":
                                taken?"Another crewmate decorated this tank. Choose an empty one or ask them to clear it.":
                                withCrew?"You keep what you buy. Lend it to the crew’s tank until you leave the session.":
                                "Buy once with fishing earnings. Place in any of your tanks for free. Fish keep all their swimming space.");
                            for(int k=1;k<HarborLog.ReefNames.Length;k++)
                            {
                                int style=k;
                                bool installed=showing==style,owned=h.UnlockedReef(style);
                                int price=HarborLog.ReefPrices[style];
                                string description=style switch
                                {
                                    1=>"A fluted shell cradles a pearl among sea grasses.",
                                    2=>"A working harbor light above a tiny timber landing.",
                                    3=>"A copper-trimmed sailing ship on a bed of sea grass.",
                                    _=>"A drowned portico with a golden scallop over the arch."
                                };
                                Line(HarborLog.ReefNames[style],description,
                                    installed?(taken?"Placed":"Remove"):owned?(withCrew?"Lend":"Place"):$"Buy  ${price:N0}",
                                    taken?null:()=>PlaceStyle(installed?0:style),
                                    house:"Haven/"+ReefArt[style]+"View",enabled:editable && !taken && (installed || owned || local.Profile.Balance>=price));
                            }
                            break;
                        }
                        if(collectionPage==5)
                        {
                            Guide("Indoor fish fill the silhouettes. Journal displays, tidepool fish and nursing parents stay out.");
                            for(int i=0;i<3;i++)
                            {
                                int which=i;
                                bool complete=(h.Nacre.seals&(1<<i))!=0;
                                Line(NacreLog.Title(i)+(complete?"   ·   Framed":""),string.Join("   ·   ",NacreLog.Hints[i]),"Arrange",()=>OpenNacre(which));
                            }
                            Line("Night shift","Move a shelter and watch your indoor catches change places.","Light tank",()=>OpenNacre(3));
                            if(TryLodge(b,out var moonHome) && homesArt.ContainsKey(moonHome.id))
                            {
                                var banks=moonHome.book.Plan.tanks;
                                int basin=moonSelection=Mathf.Clamp(moonSelection,0,banks.Length-1);
                                var live=moonTank;
                                Line((withCrew?"Crew lodge   ·   ":"In your lodge   ·   ")+banks[basin].name,
                                    live==null?"Walk up to the real tank. Use [ for light, ] to move the arch and backslash for size.":live.Board,
                                    live?.moon==true?"Daylight":"Moonlight",()=>ViewMoonTank(basin),
                                    takeBack:banks.Length>1?()=>{EndMoonTank();moonSelection=(basin+1)%banks.Length;FillLedger();}:null,
                                    alternate:"Next tank");
                                if(live!=null)
                                {
                                    int stamp=h.Nacre.revision;
                                    Line(live.Arrangement,"Save the shelter layout or end this local viewing cycle.",
                                        "Save",()=>Order(89,3,live.layout,stamp),enabled:live.layout!=h.Nacre.layout,
                                        takeBack:()=>{EndMoonTank();FillLedger();},alternate:"End study");
                                }
                            }
                            Line("Living palette","Sample three fish from your journal for a patterned tank lining.","Weave",()=>OpenNacre(4));
                            break;
                        }
                        if(collectionPage==4)
                        {
                            Guide("Look on the rim after a scoop. Different weaves attract different ribbon shrimp.");
                            Line(hitch.Riding?"Something on the rim":"No passengers",
                                hitch.Riding?"Roll the frame until the shrimp faces you.":"Try leading a fish into a clean fold.",
                                "Inspect",InspectNet,enabled:hitch.Riding);
                            for(int i=1;i<=4;i++)
                            {
                                int mask=1<<(i-1);
                                bool known=(hitch.inspected&mask)!=0;
                                Line(known?PassengerLog.Name(i):"Unknown ribbon",(i==1?"First net":i==4?"Fourth weave and up":"Weave "+i)+
                                    ((hitch.reunited&mask)!=0?"   ·   Anemone found":known?"   ·   Seen on a shell":"   ·   Look between the knots"));
                            }
                            break;
                        }
                    }
                    if(collectionPage!=3)
                    {
                        string filter=target==0?"All tanks":plan.tanks[target-1].name;
                        Tool(filter+(plan.tanks.Length>1?"  ›":""),()=>{
                            viewTank=(target+1)%(plan.tanks.Length+1);
                            FirstListing();
                        },false,plan.tanks.Length>1,"tank-filter");
                        bool pending=h.kept.Any(e=>h.Fitting(target,e.fish.length)!=0) ||
                            records.Any(e=>!displayed.Contains(e.speciesId) && h.Fitting(target,e.longest)!=0);
                        Tool(space?"Add all":"Full",()=>Order(19,0,target,revision),false,space && pending && canManage,"fill-tanks");
                    }
                    Guide(collectionPage==3?"Look for rare markings on your catches. Equip a fish at sea to tag it.":
                        !canManage?"Go home or board your boat to manage fish.":
                        collectionPage==2?"Take back returns a catch to your pack. Off-display catches wait safely for a larger tank.":
                        !space?"No space left. Open In tanks to take a fish back.":
                        $"Up to {h.TankLimit(target):0.00} m per fish. Large catches need more space. Add all skips fish that won’t fit.");
                    var held=bag.SelectedSlot;
                    int slot=bag.SelectedIndex;
                    bool equipped=held?.Item && held.Catches.Count>0;
                    bool tag=b.atSea && !Race;
                    if(equipped && (collectionPage==0 || collectionPage==3 && tag))
                    {
                        string key=SpecimenKey(held);
                        bool fits=h.Fitting(target,held.HeldLength)>0;
                        Line(held.Item.DisplayName,tag || fits?$"In hand   ·   {held.HeldLength*100:0} cm   ·   {HarborLog.SpaceText(held.HeldLength)}":
                            h.TankHint(target,held.HeldLength),tag?"Tag & release":fits?"Add to tank":space?"Won’t fit":"Full",
                            tag?()=>Order(8,slot):fits && canManage?()=>Order(2,slot,target,revision,key):null,()=>held.Portrait(0,local.Profile));
                    }
                    if(collectionPage==0)
                    {
                        foreach(var entry in h.kept)
                        {
                            var item=Resolve(entry.species);
                            if(!item){Line("Species unavailable","Saved in your collection.");continue;}
                            int id=entry.fish.exhibitId;
                            bool fits=h.Fitting(target,entry.fish.length)>0;
                            Line(item.DisplayName,fits?$"{entry.fish.length*100:0} cm   ·   {entry.fish.Grade(item)}   ·   {HarborLog.SpaceText(entry.fish.length)}":
                                h.TankHint(target,entry.fish.length),
                                fits?"Add to tank":"Take back",!canManage?null:fits?()=>Order(17,id,target,revision):()=>Order(20,id,0,revision),
                                ()=>entry.fish.Portrait(item),takeBack:canManage && fits?()=>Order(20,id,0,revision):null);
                        }
                        if(count==0)EmptyCollection("Keep your favorite catches","Choose Keep or Keep all at the fish market. Your catches will appear here, ready for the aquarium.");
                    }
                    else if(collectionPage==1)
                    {
                        foreach(var record in records.OrderBy(e=>displayed.Contains(e.speciesId)))
                        {
                            var item=Resolve(record.speciesId);
                            if(!item)continue;
                            bool shown=displayed.Contains(record.speciesId);
                            bool fits=h.Fitting(target,record.longest)>0;
                            Line(item.DisplayName,shown || fits?$"Best catch {record.longest*100:0} cm   ·   {HarborLog.SpaceText(record.longest)}":
                                h.TankHint(target,record.longest),
                                shown?"On display":fits?"Add to tank":space?"Won’t fit":"Full",!shown && fits && canManage?
                                ()=>Order(18,0,target,revision,record.speciesId):null,()=>item.Icon);
                        }
                        if(count==0)EmptyCollection("Catch your first fish","Catch a species once to unlock a display copy. You can put it in your tank even if you sell the catch.");
                    }
                    else if(collectionPage==2)
                    {
                        for(int j=1;j<=plan.tanks.Length;j++)
                        {
                            if(target!=0 && target!=j)continue;
                            var bank=plan.tanks[j-1];
                            int number=j;
                            bool multi=plan.tanks.Length>1;
                            Line(bank.name,$"{h.Room(j)} / {bank.slots} spaces free    ·    Up to {h.TankLimit(j):0.00} m",
                                !multi?null:target==0?"View":"All tanks",multi?()=>{viewTank=target==0?number:0;FirstListing();}:null,model:3);
                            foreach(var jar in h.tank.Where(e=>e.aquarium==number))
                            {
                                var item=Resolve(jar.species);
                                if(!item){Line("Unavailable species","Catch safely stored.");continue;}
                                string type=jar.DisplayType(item);
                                bool offer=!Race && atHome && (jar.outdoors || h.Outside<HarborLog.PoolLimit && h.PondCandidate(jar,item));
                                string place=jar.outdoors?$"Pool {h.Outside}/3":bank.name;
                                Line(item.DisplayName,$"{jar.fish.length*100:0} cm   ·   {type}   ·   {place}",jar.replica?"Remove":"Take back",
                                    canManage?()=>Order(3,jar.fish.exhibitId,0,revision):null,()=>jar.fish.Portrait(item),
                                    takeBack:offer?()=>Order(64,jar.fish.exhibitId,jar.outdoors?0:1,revision,jar.fish.specimenId):null,
                                    alternate:jar.outdoors?"Indoors":"Pond");
                            }
                        }
                        foreach(var jar in h.tank.Where(e=>e.aquarium==0))
                        {
                            var item=Resolve(jar.species);
                            if(item)Line(item.DisplayName,"Off display   ·   "+h.TankHint(0,jar.fish.length),jar.replica?"Remove":"Take back",
                                canManage?()=>Order(3,jar.fish.exhibitId,0,revision):null,()=>item.Icon);
                        }
                        if(used==0)Guide("Choose a fish from Kept or Unlocked, or select Add all to fill the tank.");
                    }
                    else
                    {
                        Line(h.tag?.original>0?"Transmitter active":"Tagging station",Race?"Tagging is unavailable in Competitive.":string.IsNullOrEmpty(h.news)?"Equip a fish while swimming to tag and release it.":h.news);
                        for(int j=1;j<FishCatch.Morphs.Length;j++)Line(FishCatch.Morphs[j],"Rare marking",(h.morphs&(1<<(j-1)))!=0?"Discovered":"Unknown");
                    }
                    break;
                }
                case 2:
                    Filter("Fleet",0);
                    Filter("Paint shop",1);
                    Filter("Figurehead",2);
                    if(!Race){Filter("Dry dock",3);Filter("Tackle",4);Filter("Deck",5);Filter("Survey",6);Filter("Courses",7);Filter("Voyages",8);}
                    if(h.vessel>0)Tool("Launch "+HarborLog.fleetNames[h.vessel-1],()=>Order(14),false,!Race && atHome,"gold");
                    Guide(Race?"Shipwright changes are unavailable in Competitive.":
                        !canManage?"Go home or board your boat to use the shipwright.":
                        listingGroup==0?"Moor a collector vessel in the side berth. Launch it from your island.":
                        "A figurehead decorates the bow of your boat.");
                    if(listingGroup==0)
                    {
                        Line("Boat outfitter","Upgrade your main boat and diving gear.","Refit",OpenHarborRefit,enabled:local.Profile.CanRefit);
                        for(int j=6;j<11;j++)Shop(j);
                    }
                    else if(listingGroup==2)Shop(5);
                    else if(!Race && listingGroup==8)
                    {
                        var book=h.Offing;
                        Guide("Personal side ocean. Try a law in Strange waters. Set it here for skiffs and field sites until changed.");
                        int lawRevision=book.revision;
                        Line("Side ocean   ·   "+book.SeaName,
                            $"Field studies {HarborLog.Bits(book.lawStudies)}/9   ·   Voyages {HarborLog.Bits(book.lawVoyages)}/18",
                            "Reset",()=>Order(120,3,1,lawRevision),enabled:atHome && book.ActiveLaw>0);
                        for(int rule=1;rule<=3;rule++)
                        {
                            int choice=rule;
                            Line(SidePass.Laws[rule-1],OffingBook.Outlook[rule-1],
                                book.ActiveLaw==rule?"Active":"Set law",()=>Order(120,3,choice+1,lawRevision),enabled:atHome && book.ActiveLaw!=rule);
                        }
                        if(book.ActiveLaw>0)
                        {
                            Line("At any permit site","Find the ring beside the south post. "+book.GearHint+". "+book.StudyHint+".");
                            Line("Survey winch","Stop over 18 m of clear water. Choose Field cast and steer a capsule to a school.");
                            Line("At sea","Line up with all three fish and press F at each gate. Each of the six skiff routes counts once per law.");
                        }
                        LongVoyageLines(b,atHome,(title,note,label,run,enabled)=>Line(title,note,label,run,enabled:enabled));
                        for(int i=0;i<8;i++)
                        {
                            int trip=i;
                            var info=!book.Allows(h,i,0)?i==0?"Appears after a close call. Always surface before running low.":"Complete a shipwright course first.":SidePass.Brief[i];
                            if(i==2 && book.drafts>0)info=$"Crossing {book.draftRuns+1}   ·   {HarborLog.Bits(book.drafts)}/27 combinations. Keep or swap each tool.";
                            if(i==6 && book.terms>0)info=$"Charter {book.contracts+1}   ·   {HarborLog.Bits(book.terms)}/8 promise sets. New water on each delivery.";
                            if(i==3 && book.experiments>0)info=HarborLog.Bits(book.experiments)+" of 9 observations logged. "+info;
                            if(i==4 && book.Allows(h,i,0))info="Practice skiff. Retire or borrow the actual three-gate route on the next page.";
                            Line(SidePass.Names[i]+(book.Best(i)>0?"   ·   "+book.Best(i):""),info,"Sail",()=>OpenSide(trip,0),
                                enabled:atHome && book.Allows(h,i,0));
                        }
                        LegendLines(b,atHome,(title,note,label,run,enabled)=>Line(title,note,label,run,enabled:enabled));
                        if(book.near>0)Line("Last rehearsal",book.depth+" m   ·   "+book.air+"% air   ·   Suit "+(book.suit+1)+"   ·   Weather "+book.front);
                        if(FieldAlbum.AccountPlate(out int stamp))Line("Postcard bay","Reconstruct your account print as a new route.","Sail",()=>OpenSide(7,stamp),enabled:atHome);
                    }
                    else if(!Race && listingGroup==7)
                    {
                        var card=h.Pilot;
                        Guide(!atHome?"Start at your own lodge.":h.vessel==0?"Moor a collector from Fleet.":"WASD pilots the launch. K recalls it. A nearby second launch can hold B to brake a tow.");
                        void PlanRadio(int code,int which)=>Order(code,which,0,card.revision);
                        for(int i=1;i<=5;i++)
                        {
                            int course=i;
                            string goal=i switch
                            {
                                1=>"Turn diagonally across three crests.",
                                2=>PilotBook.Freight[card.rig]+"    ·    Keep the stern clear of the spires.",
                                3=>h.vessel!=5?"Moor Nautilus.":"Stop in each ring and match the signal count.",
                                4=>PilotBook.Arrivals[card.visitor]+"    ·    Mark the turns and lead the ship.",
                                _=>card.Allows(h,5)?"Mangroves → working deck → breakers. B brake, E moor.":"Moor one boat. Assign two different reserves below."
                            };
                            if(card.Score(i)>0)goal+=$"   ·   {card.Score(i)*.1f:0.0} s";
                            Line(PilotBook.Titles[i],goal,"Pilot",()=>PlanRadio(115,course),enabled:atHome && card.Allows(h,course));
                        }
                        var chart=h.Theatre;
                        string forecast=chart.Charted?
                            PilotBook.Loads[chart.planLoad]+"   ·   Route "+CodeWord(chart.plans-1)+"   ·   Expected fuel "+chart.Prediction:
                            "Choose a route at the Signal Room table first.";
                        Line("Six plans",forecast,"Sail",()=>PlanRadio(115,6),enabled:atHome && card.Allows(h,6));
                        if(chart.Charted && chart.planTrips>0)
                            Line("Sea trial   ·   "+chart.planTrips+" complete",
                                "Last fuel "+chart.planLast+"   ·   Best "+chart.planBest+"   ·   Predicted "+chart.Prediction);
                        Line("Relay   ·   "+PilotBook.Loads[card.Load],PilotBook.Care[card.Load]+"   Q lash. +8 s per loss.",
                            "Load",()=>PlanRadio(110,3+(card.Load+1)%3),enabled:atHome);
                        if(card.lastManifest>0)Line($"Freight #{card.lastManifest:0000}   ·   {PilotBook.Loads[Mathf.Clamp(card.lastCargo,0,2)]}",
                            $"{card.lastIntact}/3 delivered   ·   Clean runs {card.cleanLoads}");
                        var train=h.Crane;
                        Line("Bell pendulum   ·   "+train.trials+" trials","Hold the basket within 16 cm and below 0.21 m/s.","Practice",()=>OpenCrane(false),enabled:canManage);
                        Line("Loaded docking   ·   "+train.docked,train.best==0?"Practice first, then lower your diving bell.":$"Best {train.best*.1f:0.0} s   ·   Last depth {train.depth:0.0} m",
                            "Lower",()=>OpenCrane(true),enabled:train.trials>0 && AtBellControls(local));
                        if(card.trace?.Length>1)Line("Breakers","Study the last successful wake.","Trace",()=>WakeSheet(card));
                        Line("Conservatory",PilotBook.Freight[card.rig],"Load",()=>PlanRadio(110,(card.rig+1)%3),enabled:atHome);
                        Line("Pilot’s book",PilotBook.Arrivals[card.visitor]+"   ·   "+HarborLog.Bits(card.logbook)+" of 3 arrived","Next",()=>PlanRadio(112,(card.visitor+1)%3),enabled:atHome);
                        for(int k=0;k<3;k++)
                        {
                            int joint=k;
                            Line("Tunnel "+(k+1),card.Digit(k)==0?"Port":card.Digit(k)==1?"Mid channel":"Starboard","Turn",()=>PlanRadio(111,joint),enabled:atHome);
                        }
                        for(int k=1;k<=5;k++)
                        {
                            int craft=k;
                            if(h.Owns(k+5) && h.vessel!=k)Line(HarborLog.fleetNames[k-1],card.second==k?"Second leg":card.third==k?"Final leg":"Reserve",
                                "Leg 2",()=>PlanRadio(113,craft),enabled:atHome,takeBack:atHome && card.second!=k?()=>PlanRadio(114,craft):null,alternate:"Leg 3");
                        }
                    }
                    else if(!Race && listingGroup==5 && local.Profile.Boat)
                    {
                        var ship=local.Profile.Boat;
                        int hull=ship.HullTier;
                        var log=h.Rails;
                        var fit=log.Read(hull);
                        bool valid=DeckFit.Valid(fit?.layout??0);
                        bool change=b.seat==0 && canManage && (atHome || ship.AtRest);
                        Guide(b.seat!=0?"The captain sets the rail layout. Face a station and press period to use it.":
                            !change?"Stop or return home to refit.":!valid?"Fit four stations. Small hulls stow two below.":
                            "Pick two positions to swap. On deck, face a station and press period.");
                        void Alter(int op,int arg=0){selectedPad=-1;Order(op,arg,hull,log.revision);}
                        if(!valid)Line("Clip-on stations","Net, specimens, tackle and survey.","Install",()=>Alter(98),enabled:change);
                        else
                        {
                            for(int k=0;k<4;k++)
                            {
                                int slot=k;
                                string position=hull<=2?k<2?k==0?"Port":"Starboard":"Stowed "+(k-1):DeckFit.Marks[k];
                                Line(position,DeckFit.Kit[DeckFit.Slot(fit.layout,k)],selectedPad<0?"Select":selectedPad==slot?"Cancel":"Swap",()=>
                                {
                                    if(selectedPad<0 || selectedPad==slot){selectedPad=selectedPad<0?slot:-1;FillLedger();}
                                    else Alter(99,selectedPad*4+slot);
                                },enabled:change && (hull>2 || selectedPad<2 || selectedPad==slot || slot<2));
                            }
                            Line("Deck plan","Keep a favorite for each hull.","Save",()=>Alter(100),enabled:change,
                                takeBack:change?()=>Alter(102):null,alternate:"Stow all");
                        }
                        if(DeckFit.Valid(fit?.favorite??0))Line("Saved layout","Refit the last saved arrangement.","Restore",()=>Alter(101),enabled:change);
                    }
                    else if(!Race && listingGroup==6)
                    {
                        var entry=h.Rails;
                        var s=entry.Survey;
                        var at=local.Body.position;
                        bool field=Wreck!=null && !local.Profile.AtHarbor && (local.Motor.OnDeck || local.Motor.IsSwimming) && !local.Motor.VisitingDeck;
                        bool live=s.testing && Wreck!=null && Wreck.seed==s.seed;
                        long ms=FulmarLine.Clock;
                        void Sound(int op,int layer=0)=>Order(op,layer,0,entry.revision);
                        bool ready=field && local.Motor.OnDeck && local.Profile.Boat && local.Profile.Boat.AtRest;
                        bool sending=live && s.Rule!=0 && s.intercepted && s.inTransit==0;
                        Guide(sending?"Release within 6 m of the buoy. Compare each landing to the school. A miss can be recast.":
                            !live?"Stop with the port side clear. Sight an island from the buoy and swim the measured line.":
                            !s.revealed?"From buoy   ·   "+s.Instructions():s.shoal?"Red marks your fix, blue the post. Return to the boat for a new bearing.":
                            "North is 000°. Probe depths are 2, 8 and 14 m. The red line traces the middle current.");
                        if(!live || s.shoal && s.revealed)
                        {
                            Line("Dead reckoning","Stop in 3.5 m or deeper. One near-surface fix.","Shore fix",()=>Sound(103,1),enabled:ready);
                            Line("New transect","18 m or deeper. Includes the fix and three probes.","Deploy",()=>Sound(103),enabled:ready);
                            int cast=h.offing?.ActiveLaw??0;
                            if(cast>0)Line("Field cast   ·   "+SidePass.Laws[cast-1],
                                "Deep transect. Read the probes, recover the raft and time the release to reach a school.",
                                "Deploy",()=>Sound(103,cast+1),enabled:ready);
                        }
                        if(sending)
                        {
                            // Keep the target, timing and all three forecasts on one page.
                            Line("School from buoy   ·   "+CurrentStudy.Distance(s.Rendezvous-s.origin),
                                "Reach within 0.92 m. To buoy   ·   "+CurrentStudy.Distance(s.origin-at));
                            int timing=releasePlan;
                            Line(s.Tool+" at "+CurrentStudy.TripTime(timing)+" s","Earlier or later changes each landing.",
                                "Timing",()=>{releasePlan=(timing+1)%3;FillLedger();});
                            for(int i=0;i<3;i++)
                            {
                                int n=timing*3+i;
                                Line(CurrentStudy.Soundings[i]+" m   ·   Landing from buoy",
                                    CurrentStudy.Distance(s.Passage(i,18,timing)-s.origin),"Send",
                                    ()=>Sound(107,n),enabled:field && (at-s.origin).sqrMagnitude<36);
                            }
                        }
                        if(live && !s.revealed)
                        {
                            var eye=local.Motor.View;
                            string look=s.Sight(eye.position,out var shore)?
                                $"   ·   {CurrentStudy.Silhouette(shore.style)} now {CurrentStudy.Compass(shore.position-eye.position):000}°":"";
                            Line("To buoy   ·   "+CurrentStudy.Distance(s.origin-at),$"Facing {CurrentStudy.Compass(eye.forward):000}°"+look);
                            bool level=Mathf.Abs(at.y-s.origin.y)<=4.35f && (at-s.origin).sqrMagnitude<65*65;
                            Line("From buoy   ·   "+CurrentStudy.Distance(at-s.origin),level?"One mark only. Open the sketch to check your sight.":
                                "Stay near the surface within 65 m of the buoy.","Drop fix",()=>Sound(104),
                                takeBack:()=>SeeFix(s),alternate:"Sketch",enabled:field && level);
                        }
                        if(live && !s.shoal && !sending)
                        {
                            if(s.Rule!=0)Line("School from buoy   ·   "+CurrentStudy.Distance(s.Rendezvous-s.origin),
                                s.inTransit==0?s.Tool+" after 5 s on each probe. Match the school within 0.92 m on your return.":
                                s.Tool+" at "+CurrentStudy.TripTime(s.trigger)+" s. Release depth   ·   "+CurrentStudy.Soundings[s.cargo]+" m");
                            if(s.known!=7)
                            {
                                for(int i=0;i<3;i++)
                                {
                                    int n=i;
                                    var probe=s.Path(i,18);
                                    bool up=ms-s.released>=18000;
                                    if((s.known&(1<<i))==0)Line("Probe   ·   "+CurrentStudy.Soundings[i]+" m",up?CurrentStudy.Distance(probe-at):
                                        $"Surfaces in {Mathf.CeilToInt(18-(ms-s.released)*.001f)} s","Read",()=>Sound(105,n),enabled:field && up && (probe-at).sqrMagnitude<19);
                                }
                            }
                            else if(!s.intercepted)Line("Cargo raft",CurrentStudy.Distance(s.Drift(ms)-at),"Recover",()=>Sound(106),enabled:field && (at-s.Drift(ms)).sqrMagnitude<19);
                            else if(s.inTransit==0)
                            {
                                for(int i=0;i<3;i++)
                                {
                                    int n=i;
                                    Line("Instrument   ·   "+CurrentStudy.Soundings[i]+" m","Release within six metres of the start buoy.","Send",()=>Sound(107,n),enabled:field && (at-s.origin).sqrMagnitude<36);
                                }
                            }
                            else
                            {
                                bool up=ms-s.inTransit>=18000;
                                bool retry=s.Rule!=0 && up && !s.MetSchool;
                                bool close=field && up && (at-s.Sample(ms)).sqrMagnitude<19;
                                Line("Return capsule",CurrentStudy.Distance(s.Sample(ms)-at)+(retry?$"   ·   Missed by {s.Miss:0.0} m":""),"Retrieve",()=>Sound(108),
                                    enabled:close,takeBack:retry && close?()=>Sound(108,1):null,alternate:"Recast");
                            }
                        }
                        if(s.known!=0 || s.revealed)Line("Survey chart",s.revealed?$"Error {s.error:0.0} m   ·   Best {s.best:0.0} m":"Collected paths","Open",()=>SeeFix(s));
                        Line("Field book",s.fixes+" fixes   ·   "+s.casts+" probes   ·   "+s.sent+" sealed returns");
                        if(s.Rule!=0 || s.schools!=0)Line("Schools reached   ·   "+HarborLog.Bits(s.schools)+" / 27",
                            "Nine crossings per law. Recast a miss at the capsule or retrieve it to finish.");
                        if(live)Line("Recover the gear","End this survey early.","Recall",()=>Sound(109),enabled:field);
                    }
                    else if(!Race && listingGroup==4)
                    {
                        var book=h.Tackle;
                        Guide("Tied lures work on collector launches. At the radio helm hold G to cast, Q / E trim the line, H holds a turn.");
                        Line("Tying bench   ·   "+HarborLog.Bits(book.saved)+" of 30","Combine shell, tail and weight. Test in three currents.","Tie",()=>OpenCast(0),enabled:canManage);
                        Line("Kelp arch   ·   "+book.success+" clear runs",book.saved==0?"First save a lure.":TackleBook.Description(book.rig),"Cast",()=>OpenCast(1),enabled:canManage && book.saved!=0);
                        Line("Best line",book.fastest==0?"Finish the course to see your trace.":$"{book.fastest*.1f:0.0} s   ·   "+TackleBook.Description(book.lead),
                            "Replay",()=>OpenCast(2),enabled:book.fastest>0 && canManage);
                        Line("Wake fishing",h.vessel==0?"Moor a collector ship from Fleet.":HarborLog.fleetNames[h.vessel-1]+"   ·   "+book.Landed(h.vessel)+" caught. Hold the wake for five seconds.");
                        for(int i=0;i<TackleBook.Weaves.Length;i++)
                        {
                            int rig=TackleBook.Basic+i;
                            if(((h.loft?.fiber??0)&(1<<i))==0)continue;
                            bool tied=(book.saved&(1<<rig))!=0;
                            Line(TackleBook.Weaves[i],TackleBook.WeaveNotes[i],book.rig==rig?"Fitted":tied?"Fit":"Weave",
                                ()=>Order(90,rig,book.flow,book.revision),enabled:canManage && book.rig!=rig);
                        }
                        for(int i=0;i<TackleBook.Basic;i++)
                        {
                            int rig=i;
                            if((book.saved&(1<<i))!=0)Line("Recipe "+(i+1),TackleBook.Description(i),book.rig==i?"Fitted":"Fit",()=>Order(90,rig,book.flow,book.revision),enabled:canManage && book.rig!=i);
                        }
                    }
                    else if(!Race && listingGroup==3)
                    {
                        Guide("Balance both angles at zero. Save each layout separately. These yard hulls stay at the dock.");
                        for(int k=0;k<2;k++)
                        {
                            int model=k;
                            var jig=h.Yard.At(k);
                            Line(Models[k]+"   /   "+(k==0?"Skiff":"Flagship"),(jig.stored>0?"Layout saved":"No saved layout")+
                                "   ·   "+jig.visits+" complete refits",atHome?"Refit":"Go home",()=>EnterBench(model),enabled:atHome);
                        }
                        Line("Pontoons","Q shifts side to side. R slides fore and aft. Each track has five positions.");
                        Line("Hydraulics","Space lifts a level hull. Inspect all three fittings and lower to finish.");
                    }
                    break;
                case 3:
                    Guide(Race?"Expeditions are unavailable in Competitive.":$"{h.charts} charts completed    /    {HarborLog.Bits(h.pages)} of 7 fragments    /    {h.openings} chambers opened");
                    if(!Race)
                    {
                        var wreck=Wreck;
                        if(listingGroup==22)
                        {
                            Filter("Coves",4);Filter("Cases",22);
                            if(h.Cove(yardRow) is not {Station:true, Landed:true, opened:true} bay){Line("No access","Open the wreck first.");break;}
                            var file=bay.Chapel;
                            int number=file.page;
                            int salt=bay.seed;
                            bool desk=FieldFocus(local,bay)==0;
                            bool here=desk || (local.Motor.View.position-LowChapel.Base(bay)).sqrMagnitude<=100;
                            void Study(int op,int n=0)=>PlotCommand(yardRow,bay,op,n);
                            Guide(LowChapel.Hulls[file.Left(salt)]+"   /   "+LowChapel.Hulls[file.Right(salt)]+"   ·   "+file.Evidence+" of 9   ·   "+(file.cycle+1));
                            if((number==0 || number==1) && file.registers>0)
                            {
                                if((uint)mailLeaf>=30 || (file.registers&(1<<mailLeaf))==0)
                                    mailLeaf=file.NextRegister(-1);
                                int letters=HarborLog.Bits(file.registers);
                                if(mailLeaf>=0)
                                    Line("Mail   ·   "+LowChapel.FromTo(mailLeaf)+"   ·   "+letters+" / 30",
                                        LowChapel.LastMail[mailLeaf],"Next letter",()=>{
                                            mailLeaf=file.NextRegister(mailLeaf);FillLedger();
                                        },enabled:letters>1);
                            }
                            if(number==0)
                            {
                                Guide(desk?"The shelf is eight metres west and four north of the hull centre.":"Face the lit post to begin.");
                                for(int i=1;i<=10;i++)
                                {
                                    int item=i;
                                    Line(LowChapel.Files[i],i==10?"File a theory with three pieces of evidence.":LowChapel.Instructions[i],
                                        file.Done(i)?"Revisit":"Open",()=>Study(100,item),enabled:desk && (i<10 || file.Evidence>=3));
                                }
                                break;
                            }
                            Guide(LowChapel.Instructions[number]);
                            Line(LowChapel.Files[number],file.Complete?"Recorded   ·   revisit whenever you like.":"Leave immediately and keep completed findings.","Close",()=>Study(101));
                            if(number<10)Line("Clear the instruments","Keep the case open. Clears the recorded path in Stolen course.","Reset",()=>Study(105));
                            if(number==10)
                            {
                                if(file.decisions==0)
                                {
                                    Line("Publish locally","Invite a survey crew to light the threshold.","Publish",()=>Study(103,1),enabled:here);
                                    Line("Stay quiet","Follow the sheltering school in peace.","Observe",()=>Study(103,2),enabled:here);
                                }
                                else Line(file.decisions==1?"Survey crew":"Silent watch","Visit the threshold first. New evidence starts another cycle.","Reopen",()=>Study(103),
                                    enabled:here && (file.Evidence>file.reason || file.annex>0 || file.mistakes>0));
                                break;
                            }
                            if(number==8)
                            {
                                Line("Swim log",file.EvidenceLine(salt,0),"Turn back",()=>Study(104),enabled:here && file.recording && file.swim?.Count>=4);
                                Line("Withdraw the route","Erase the markers and stop recording. Keep filed evidence.","Erase & close",()=>Study(101,1));
                                break;
                            }
                            if(number==3){Line("The reply",file.EvidenceLine(salt,0));break;}
                            if(number==1)
                            {
                                string heading="A  "+LowChapel.Hulls[file.Left(salt)]+"     B  "+LowChapel.Hulls[file.Right(salt)];
                                Line(heading,file.Passage?file.PassageHint(salt)+"   ·   Follow the lamps to the letter":"Match the ports from west to east.");
                            }
                            if(number==5)Guide(file.Weight+" kg lifted   ·   "+file.load+" kg returned   ·   "+
                                (file.Alcove==1?"Port register":file.Alcove==2?"Starboard register":"Both exits clear")+
                                "   ·   "+HarborLog.Bits(file.chamberLog&3)+"/2 read");
                            if(number==2)Guide((file.Landing>0?"At the slip   ·   "+LowChapel.Futures[file.Landing-1]:"No forecast filed")+
                                "   ·   "+HarborLog.Bits(file.landingLog&7)+"/3 read");
                            if(number==9)Guide(file.EvidenceLine(salt,0)+(file.annex>0?"   ·   Hidden annex":""));
                            for(int i=0;i<3;i++)
                            {
                                int index=i;
                                if(number is 1 or 4 or 6 or 7)
                                {
                                    string note=file.Read(i)?file.EvidenceLine(salt,i):"Unexamined";
                                    if(number==1)note+="   ·   A "+LowChapel.Marks[(file.Key(salt)%3+i)%3]+"   B "+LowChapel.Marks[(file.Key(salt)%3+i+1)%3];
                                    Line("Window "+(i+1),note);
                                }
                                if(number==1)continue;
                                string answer=number switch
                                {
                                    2=>LowChapel.Futures[i],4=>LowChapel.Depths[i],5=>(i+1)+" kg",6=>LowChapel.Causes[i],
                                    7=>LowChapel.Patterns[i],_=>LowChapel.Marks[i]
                                };
                                Line(answer,here?"Test at this wreck.":"Swim closer.","Try",()=>Study(103,number==5?index+1:index),enabled:here);
                            }
                            if(number==1 && !file.Passage)for(int i=0;i<8;i++)
                            {
                                int mask=i;
                                Line(LowChapel.Code(i),"Match ports from west to east.","Align",()=>Study(103,mask),enabled:here && file.clues==7);
                            }
                            break;
                        }
                        if(listingGroup==21)
                        {
                            Filter("Coves",4);Filter("Giants",21);
                            if(h.Cove(yardRow) is not {kind:2} bay){Line("Quiet water","Restore a reserve first.");break;}
                            var watch=bay.Giants;
                            bool post=FieldFocus(local,bay)==0;
                            void Visit(int op,int value)=>PlotCommand(yardRow,bay,op,value);
                            if(watch.watch==0)
                            {
                                bool clear=bay.sepia?.open!=true && bay.run?.Current(FulmarLine.Clock)!=true;
                                Guide(!clear?"Finish the reef study or wait for the school to pass.":post?"Choose a visitor. Return to this post to end a watch.":"Face the lit post to begin a watch.");
                                Line(watch.Animal+"   ·   "+watch.visits+" sightings","Look down on the tail from behind. Count the white nicks.","Whales",()=>Visit(90,1),enabled:post && clear);
                                Line("Rill and Drum","Photograph each shell, tend it and compare the growth.","Turtles",()=>Visit(90,2),enabled:post && clear);
                            }
                            else if(watch.watch==1)
                            {
                                Guide(watch.pending?"Face the post. Name her by the trailing edge, looking down from behind.":!watch.Named?"Swim up and behind the tail. Face the flukes from three metres away.":
                                    watch.waiting?"Retreat six metres, then face her again.":watch.spots<3?"Look where the cleaner fish stop. Brush the two pale patches on her left cheek.":watch.spots<7?"Watch her roll, then photograph the passengers.":"Return after another voyage to study the calf.");
                                if(watch.pending)
                                {
                                    for(int ix=0;ix<3;ix++)
                                    {
                                        int answer=ix;
                                        Line(FlukeBook.Names[ix],FlukeBook.Keys[ix],"Match",()=>Visit(92,answer),enabled:post);
                                    }
                                }
                                if(watch.Named)
                                {
                                    Line(watch.Animal+"   ·   "+watch.visits+" sightings",FlukeBook.Reach[watch.Channel]+"   →   "+FlukeBook.Reach[(watch.Channel+1)%3]);
                                    Line("Calf",watch.feeding?"New feeding ground recorded.":watch.Leader?"Approach the calf, follow and mark the new ground.":"Identify her on three different voyages.");
                                }
                            }
                            if(watch.watch==2 || watch.watch==0)
                            {
                                if(watch.watch==2)Guide("Look down at the shell from two metres above. Rill circles west. Drum circles east.");
                                for(int i=0;i<2;i++)Line((i==0?"Rill":"Drum")+(watch.Warm(i)?"   ·   Warm current":"   ·   Cold current"),watch.Garden(i));
                            }
                            if(watch.watch!=0)Line("Leave the water quiet","End the watch at the post before changing sites.","Finish",()=>Visit(97,0),enabled:post);
                            break;
                        }
                        if(listingGroup==20)
                        {
                            Filter("Coves",4);Filter("Octopus",20);
                            if(h.Cove(yardRow) is not {Named:true} pool){Line("Quiet cup","Name the den before bringing the puzzle.");break;}
                            var puzzle=pool.Puzzle;
                            bool near=AtCup(local,pool) && FieldFocus(local,pool)==5;
                            void Demo(int op,int n=0)=>PlotCommand(yardRow,pool,op,n);
                            Guide(!near?"Face the cup from two metres away.":puzzle.placed!=puzzle.props?"Leave eleven metres clear, then return to the den.":
                                !puzzle.Ready?"Arrange all three objects to uncover the tabs.":"Show the sequence twice, build the drum, then watch the arms.");
                            Line(pool.Caption+"   ·   "+DenPuzzle.Habits[puzzle.Preference(pool.seed)],
                                puzzle.built?"Latches opened   ·   "+puzzle.solution+" of 3":"Sequences demonstrated   ·   "+puzzle.demonstrations+" of 2");
                            if(!puzzle.Ready)
                            {
                                for(int k=0;k<3;k++)
                                {
                                    int piece=k;
                                    Line(DenPuzzle.Items[k],(puzzle.placed&(1<<k))!=0?"Rearranged":(puzzle.props&(1<<k))!=0?"Waiting for quiet":"From the puzzle tray",
                                        "Place",()=>Demo(80,piece),enabled:near && (puzzle.props&(1<<k))==0);
                                }
                            }
                            else if(!puzzle.Learnt)
                            {
                                int next=puzzle.Button(pool.seed,puzzle.shown);
                                for(int j=0;j<3;j++)
                                {
                                    int tab=j;
                                    Line("Latch "+(j+1),j==next?"Show this one next.":"Wait for the next step.","Press",()=>Demo(81,tab),enabled:near);
                                }
                            }
                            else if(!puzzle.built)Line("Foraging drum","Join the hinge and fit the tab collar.","Build",()=>Demo(82),enabled:near);
                            else Line("Solve "+(puzzle.solves+1),puzzle.solution<3?"Close the book and watch the cup.":"The lid is open.","Reset",()=>Demo(83),enabled:near && puzzle.solution==3);
                            break;
                        }
                        if(listingGroup is 18 or 19)
                        {
                            Filter("Coves",4);Filter("Shell game",18);Filter("Paired reef",19);Filter("Silver wall",15);
                            var cove=h.Cove(yardRow);
                            if(cove==null || cove.kind!=2){Line("Wild reserve","Choose Reserve at the post.");break;}
                            var hunt=cove.Hunter;
                            bool desk=FieldFocus(local,cove)==0;
                            long clock=FulmarLine.Clock;
                            bool busy=hunt.Running(clock);
                            bool close=CanVisit(local) && (local.Motor.View.position-SepiaHunt.Bed(cove)).sqrMagnitude<5.84f*5.84f;
                            bool equal=hunt.west==hunt.east;
                            void Survey(int op,int n=0)=>PlotCommand(yardRow,cove,op,n);
                            Guide(!hunt.open?"Start at the lit post. Migrations and stakeouts use the same water.":
                                !hunt.Found?"Follow the freshest trail north. Watch from two to four metres for three seconds.":
                                !close?"Swim to the two stones northwest of the post.":"Change a tile here. Return to the post to end the watch.");
                            if(listingGroup==18)
                            {
                                Line("Buried hunter   ·   "+hunt.sightings+" sightings",!hunt.open?"Find the shell pair northwest of the post.":
                                    hunt.Found?"Watch the mantle at the join. Photograph with interact.":
                                    hunt.marks==2?"Watch the "+(hunt.Landing==0?"west":"east")+" stone.":hunt.marks==1?"Follow the fresh hinge north.":"Look for fresh chips in the sand.",
                                    hunt.open?"End watch":"Track",()=>Survey(hunt.open?72:70),enabled:desk && !busy && cove.run?.Current(clock)!=true);
                                Line("West stone   ·   "+SepiaHunt.Stone(hunt.west),"Pick a contrasting pair for your contact sheet.","Turn",()=>Survey(73),enabled:hunt.Found && close && !busy);
                                Line("East stone   ·   "+SepiaHunt.Stone(hunt.east),"Match the stones to run a controlled trial.","Turn",()=>Survey(74),enabled:hunt.Found && close && !busy);
                                Line("Disguises   ·   "+HarborLog.Bits(hunt.prints)+" / 12",equal?"Matching tones. Open Paired reef.":(hunt.prints&(1<<hunt.Design))!=0?"Photo filed.":"Wait for the split.","Study",()=>{listingGroup=19;FirstListing();});
                            }
                            else
                            {
                                Line("Prediction   ·   "+(testSide==0?"West":"East"),"Predict which stone attracts more visits.","Switch",()=>{testSide=1-testSide;FillLedger();});
                                Line(TrialName(hunt.factor)+"   ·   "+hunt.repeat+" trials",busy?"Counting fourteen visits. A second diver can witness.":
                                    "West "+hunt.left+"   ·   East "+hunt.right+"   ·   Correct "+hunt.correct+"   ·   Witnesses "+hunt.replications);
                                for(int j=0;j<4;j++)
                                {
                                    int k=j;
                                    Line(TrialName(k),(hunt.papers&(1<<k))!=0?k<2?"Field tip   ·   The hunter seeks overhead cover.":"Field tip   ·   Strong flow drives it to the quiet side.":
                                        !hunt.Found?"Complete a stakeout in Shell game.":!equal?"Match the stones in Shell game.":"Repeat twice for a field tip.","Test",()=>Survey(76,k*2+testSide),enabled:close && hunt.Found && equal && !busy);
                                }
                            }
                            break;
                        }
                        if(listingGroup is 15 or 16 or 17)
                        {
                            Filter("Coves",4);Filter("Silver wall",15);Filter("Corridor",16);Filter("Families",17);Filter("Shell game",18);Filter("Paired reef",19);
                            var site=h.Cove(yardRow);
                            if(site==null || site.kind!=2){Line("Wild reserve","Choose Reserve from the survey post in Coves.");break;}
                            var run=site.Silver;
                            bool desk=FieldFocus(local,site)==0;
                            var stamp=FulmarLine.Clock;
                            float secs=run.Age(stamp);
                            bool running=run.Current(stamp);
                            void Send(int op,int n=0)=>PlotCommand(yardRow,site,op,n);
                            int NextBank(int bank)=>bank<1?bank+1:-1;
                            Guide(desk?"The rock splits the school. Follow the fish north, away from the post.":"Face the lit post to change the route. Swim near the school to steer it.");
                            if(listingGroup==15)
                            {
                                string phase=run.Stage(stamp) switch {1=>"Plankton",2=>"Grazers",3=>"Bait",4=>"Surface feeding",5=>"Quiet water",_=>"Ready"};
                                Line(phase+(running?"   ·   "+Mathf.CeilToInt(62-secs)+" s":"   ·   Migration "+(run.season+1)),
                                    running?"Try the "+BankName(run.branch)+" bowl. Leave the bloom alone for a feeding frenzy.":
                                    "Group all 18 in the chosen bowl, or split off a red tail.","Begin",()=>Send(60),enabled:desk && !running);
                                Line("Sail   ·   "+(run.sail==0?"Down":run.sail==2?"Middle":BankName(run.sail-2)),
                                    "The shadow pushes fish away. Help it by swimming on that side.","Move",()=>Send(61,(run.sail+1)%4),
                                    enabled:desk && (!running || run.Flow(stamp)<.48f));
                                Line("West "+run.west+"   /   East "+run.east+"   ·   "+run.flashes+" photos",
                                    "Frame the bowl after 29 s. Swim 2–10 m back and press interact.");
                                Line("Follow the bloom","At the bowl, disperse the food or let nine safe fish draw hunters.","Corridor",()=>{listingGroup=16;FirstListing();});
                            }
                            else if(listingGroup==16)
                            {
                                bool older=running?run.Grown:(run.season+1)%4>=2;
                                Line((older?"Deep route":"Young school")+"   ·   "+run.passed+" safe   /   Best "+run.best,
                                    older?"Adults aim low. Set the ceramic nursery beside the rock.":"Juveniles stay high. Set the awning over the fork.");
                                Line("Awning   ·   "+BankName(run.shade),"Protect small fish from overhead hunters.","Shift",()=>Send(62,NextBank(run.shade)),enabled:desk && !running);
                                Line("Quiet water   ·   "+BankName(run.quiet),"A signal pennant keeps motors off this fork.","Shift",()=>Send(63,NextBank(run.quiet)),enabled:desk && !running);
                                Line("Ceramic cover   ·   "+BankName(run.cover),"Older fish shelter behind the open tubes.","Shift",()=>Send(64,NextBank(run.cover)),enabled:desk && !running);
                            }
                            else if(string.IsNullOrEmpty(run.founder))
                            {
                                int depth=MarineLog.Zone(local.Profile.SeaLevel-site.bed.y-1);
                                var fry=h.kept.Where(SilverRun.Fry).ToList();
                                if(fry.Count==0){Line("A new family","Hatch a nursery fish and leave it in Kept.");break;}
                                var young=fry[releaseChoice%fry.Count];
                                int id=young.fish.exhibitId;
                                bool ready=releasePermit==id;
                                bool fits=MarineLog.HomeZone(young.fish)<=depth;
                                Line("Nursery   ·   "+Resolve(young.species)?.DisplayName,
                                    !fits?"Find a deeper reserve.":ready?"Permanent release. This fish leaves Kept. No sale or breeding.":"One family per cove. Confirm twice to release.",
                                    ready?"Release":"Review",()=>{
                                        if(!ready){releasePermit=id;FillLedger();return;}
                                        releasePermit=0;PlotCommand(yardRow,site,65,id,0,young.fish.specimenId);
                                    },enabled:desk && fits,takeBack:()=>{releaseChoice=(releaseChoice+1)%fry.Count;releasePermit=0;FillLedger();},alternate:ready?"Cancel":"Next fry");
                            }
                            else
                            {
                                int drawn=HarborLog.Bits(FamilySheet.Sightings(run));
                                var species=Resolve(run.founder);
                                Guide("Follow the gold bands southwest of the post. Face each fish within four metres to sketch it.");
                                Line((species?.DisplayName??"Nursery fish")+"   ·   Family "+run.skin,
                                    drawn==3?"Three returns. Compare their lengths and paths on one sheet.":drawn+" / 3 sketches   ·   Complete the set to compare sizes.",
                                    "Compare",()=>OpenFamilyPlate(3),portrait:()=>species?.Icon,enabled:drawn==3 && species);
                                for(int j=0;j<3;j++)
                                {
                                    int page=j;
                                    float z=local.Profile.SeaLevel-site.bed.y;
                                    float depthHere=z-run.Kin(j,z,0).y;
                                    bool filed=FamilySheet.Unlocked(run,j);
                                    Line("Generation "+(j+1)+"   ·   "+Mathf.RoundToInt(depthHere)+" m",
                                        filed?FamilySheet.LengthCm(j)+" cm   ·   "+FamilySheet.Study(j):
                                        j<run.offspring?FamilySheet.Location(j):"First return after "+(j+2)+" voyages from release.",
                                        filed?"Sketch":null,filed?()=>OpenFamilyPlate(page):null);
                                }
                            }
                            break;
                        }
                        if(listingGroup is 13 or 14)
                        {
                            Filter("Coves",4);Filter("Railway",13);Filter("Glass Mile",14);
                            if(wreck?.sound?.gorge is not {revision:>0} wireway)
                            {Line("Fulmar Sound","Set sail to survey the gorge.");break;}
                            void Haul(int op,int value=0)=>PortCommand(op,value,wireway.revision,wreck.sound.seed);
                            int handle=Lever(local,wireway);
                            bool besideOffice=handle==0;
                            if(listingGroup==13)
                            {
                                int depot=handle is >=0 and <3?handle:lineStop;
                                long clock=FulmarLine.Clock;
                                Guide(wireway.Busy?"Hold W at the south handle to ride. If it snags, face the grip and press interact.":
                                    "Survey the gauges at both ends. String the cable at the western end of each crossing.");
                                Line("Fulmar Sound   ·   "+HarborLog.Bits(wireway.marks)+" of 3 anchors",
                                    "Two ravines   ·   "+HarborLog.Bits(wireway.arrived)+" deliveries made to new towers",
                                    h.passagePin==15?"Unpin":"Track",()=>Haul(27));
                                if(wireway.Busy)
                                {
                                    bool waiting=wireway.Fraction(clock)>=1;
                                    Line(FulmarLine.Haul[wireway.freight]+"   ·   "+Mathf.RoundToInt(wireway.Fraction(clock)*100)+"%",
                                        wireway.Snag(clock)?"Clear the snag at the carriage.":waiting?"Unload at "+FulmarLine.Ridge[wireway.leg+1]:"Follow the carriage.",
                                        "Unload",()=>Haul(32),enabled:waiting && handle==wireway.leg+1,
                                        takeBack:handle==wireway.leg?()=>Haul(33):null,alternate:"Recall");
                                }
                                else if(depot<2)
                                {
                                    bool ready=handle==depot && wireway.Surveyed(depot) && wireway.Surveyed(depot+1);
                                    bool built=wireway.Installed(depot);
                                    bool gentle=wireway.Gentle(depot);
                                    Line(FulmarLine.Ridge[depot]+"   →   "+FulmarLine.Ridge[depot+1],
                                        !ready?"Find both gauges first.":!built?"Choose a route.":gentle?"Switchback   ·   19 s":"Direct   ·   9 s",
                                        gentle?"Direct":"Switchback",()=>Haul(29,depot*2+(gentle?0:1)),enabled:ready,
                                        takeBack:ready && !built?()=>Haul(29,depot*2):null,alternate:"Direct");
                                    if(built)
                                    {
                                        Line(wireway.loads+" ribs   ·   "+wireway.mouldings+" panels","Transport three pieces per load.","Ribs",()=>Haul(30,1),
                                            enabled:ready,takeBack:ready?()=>Haul(30,2):null,alternate:"Panels");
                                        Line("Coral mounts   ·   "+wireway.specimens,"Fragile. Only the longer route protects the exhibit.",
                                            "Send",()=>Haul(30,3),enabled:ready);
                                    }
                                }
                                else Line("Terminus","Return to the saddle to send a new load.");
                                break;
                            }
                            bool readyToPlan=besideOffice && wireway.links==3;
                            Guide(wireway.open?"Enter the glass from either end. Walk through the opposite curtain to resume swimming.":
                                "Plan at West head after linking both cables. Test pressure after every change. Cargo is spent on installation.");
                            if(wireway.open)
                            {
                                Line("Glass Mile   ·   Open",wireway.route==0?"Follow the blacktips above the viewing bay.":"Find the coral colonies below the cliff.");
                                Line("West entrance",SignalBearing(local.Motor.View,wireway.Aisle+Vector3.left*18));
                                Line("East entrance",SignalBearing(local.Motor.View,wireway.Aisle+Vector3.right*18));break;
                            }
                            Line(wireway.route==0?"Migration path":"Cliff face",wireway.route==0?"Two spans per brace. Wide glass counts twice.":"Three spans per brace. Wide glass counts twice.",
                                "Change",()=>Haul(36,1-wireway.route),enabled:readyToPlan);
                            Line("Pier "+(braceIndex+1)+"   ·   "+(wireway.Support(braceIndex+1)?"Fitted":"Empty"),
                                string.Join("   ",Enumerable.Range(1,5).Select(k=>k+(wireway.Support(k)?" ●":" ○"))),"Toggle",()=>Haul(34,braceIndex),
                                enabled:readyToPlan,takeBack:()=>{braceIndex=(braceIndex+1)%5;FirstListing();},alternate:"Next");
                            Line("Wide bay   ·   "+(wireway.bay+1),wireway.proof==1?"Passed pressure test.":wireway.proof==0?"Unproven span.":"Brace near span "+(-wireway.proof)+".",
                                "Test",()=>Haul(37),enabled:readyToPlan,takeBack:readyToPlan?()=>Haul(35,(wireway.bay+1)%6):null,alternate:"Move");
                            Line("Assembly   ·   Permanent","Ribs "+wireway.loads+"/"+wireway.Cost+"   ·   Panels "+wireway.mouldings+"/6",
                                "Install",()=>Haul(38),enabled:readyToPlan && wireway.proof==1 && wireway.loads>=wireway.Cost && wireway.mouldings>=6);
                            break;
                        }
                        if(listingGroup>=8)
                        {
                            Filter("Coves",4);Filter("Channel",8);Filter("Drive",9);Filter("Sensors",10);Filter("Garden",11);Filter("Plans",12);
                            var station=h.Cove(yardRow);
                            if(station==null || !station.Station){Line("No workshop","Choose a field station in Coves.");break;}
                            int workFace=FieldFocus(local,station);
                            bool atDial=workFace==6;
                            var works=station.Workshop;
                            void Turn(int op,int n=0)=>PlotCommand(yardRow,station,op,n);
                            string direction=works.ebb?"Ebb":"Flood";
                            int feed=works.Mill;
                            string balance=direction+"   ·   Mill "+feed+"   /   Nursery "+(12-feed);
                            if(listingGroup==12)
                            {
                                bool inReach=(atDial || workFace==0) && !station.Moving;
                                Guide("Share nine digits privately. Project a friend’s plan, then fit it locally. Growth starts fresh.");
                                Line("Plan   ·   "+(station.savedLayout==0?"Empty":station.savedLayout.ToString()),
                                    "Bottle this layout at the post or console. A new plan replaces your last.",
                                    "Bottle",()=>Turn(51),enabled:station.Landed && inReach,
                                    takeBack:station.savedLayout>0?()=>{layoutCode=station.savedLayout;layoutSeed=station.seed;enteringPlan=false;FirstListing();}:null,alternate:"Load");
                                if(enteringPlan)
                                {
                                    Line("Enter nine digits","A projection leaves your site unchanged.","Cancel",()=>{enteringPlan=false;FirstListing();});
                                    PlanField(station);break;
                                }
                                Line("Project at this site","On a settled hull, only the workshop and garden change.","New code",()=>{enteringPlan=true;FirstListing();});
                                if(layoutSeed==station.seed && TideWorks.Unpack(layoutCode,out var draft,out int ports,out int angle,out int firstBay))
                                {
                                    bool sound=TideWorks.Fits(station,draft);
                                    bool compatible=station.Landed || station.flood==0 && (station.holes&~ports)==0;
                                    Line(TideWorks.Beds[draft.shape]+"   ·   "+TideWorks.Drive[draft.clutch]+"   ·   "+HarborLog.Bits(ports)+(HarborLog.Bits(ports)==1?" cut":" cuts"),
                                        "Drop "+TideWorks.Drop(station).ToString("0.0")+" m   ·   Trim "+angle+"   ·   First valve "+DivePlot.Bays[firstBay],
                                        "Inspect",()=>ProjectLayout(station,draft));
                                    Line("Fit   ·   "+layoutCode,!sound?"Supports too short. Change the stair to an arch.":!compatible?
                                        "Finish the current hull first. Open ports stay open.":station.Landed?"Replace machine and frames. Keep the current hull.":"Cut the marked ports. Flood the bays by hand.",
                                        "Apply",()=>{Turn(52,layoutCode);layoutCode=0;FirstListing();},enabled:sound && compatible && inReach,
                                        takeBack:!sound?()=>{draft.shape=1;layoutCode-=256*3*4*64;FirstListing();}:()=>{layoutCode=0;FirstListing();},alternate:!sound?"Use arch":"Cancel");
                                }
                                break;
                            }
                            if(!station.Landed){Line("Dry hull","Settle the wreck before starting the channel.");break;}
                            Guide(!atDial?"Face the pair of dials on the east side of the wreck to adjust the workshop.":
                                listingGroup==8?"Feed 9–11 streams to the wheel on both tides. Scoops reverse on ebb. Mesh always slows the nursery.":
                                listingGroup==9?"Balance the tray with one weight. Incoming water lifts the basket, ebb lowers it.":
                                listingGroup==10?"Route each output to an input. Test isolates that input for eight seconds.":
                                "The frames grow west of the hull. Leave 1–3 streams in the nursery. Dappled light grows fastest.");
                            if(listingGroup==8)
                            {
                                Line(balance,works.tracing>Now?"Dye flowing   ·   "+(works.tracing-Now)+" s":"Balanced tests   ·   "+HarborLog.Bits(works.inspected)+" of 2",
                                    "Dye",()=>Turn(41),enabled:atDial,takeBack:atDial?()=>Turn(42):null,alternate:"Reverse");
                                for(int j=0;j<3;j++)
                                {
                                    int socket=j;
                                    int stateOfGate=works.Gate(j);
                                    Line((j==0?"South":j==1?"Middle":"North")+"   ·   "+TideWorks.Vane[stateOfGate],
                                        "Next   ·   "+TideWorks.Vane[(stateOfGate+1)&3],"Change",()=>Turn(40,socket),enabled:atDial);
                                }
                            }
                            else if(listingGroup==9)
                            {
                                Line(balance,"Requires "+works.Load+" streams   ·   "+(works.Running?"Engaged":works.clutch==0?"Neutral":"Stalled"),
                                    "Reverse",()=>Turn(42),enabled:atDial);
                                Line("Clutch   ·   "+TideWorks.Drive[works.clutch],"A coupled shutter needs both flood power and a signal.",
                                    "Shift",()=>Turn(43,(works.clutch+1)%4),enabled:atDial);
                                Line("Counterweight   ·   "+works.extra,"Extra weight beyond balance takes more power.","Change",()=>Turn(44,(works.extra+1)%3),enabled:atDial);
                                Line("Basket height   ·   "+Mathf.RoundToInt(works.Travel(Now)*100)+"%","A test cargo of coral fragments. No automatic sales.");
                            }
                            else if(listingGroup==10)
                            {
                                for(int j=0;j<4;j++)
                                {
                                    int outlet=j,wire=works.Lead(j);
                                    string hint=wire switch{1=>"Come within 3 m of the bridge",2=>"Wait for the ray above the bridge",3=>"Mill needs 9 streams",_=>"Press Test to trigger by hand"};
                                    Line(TideWorks.Output[j]+"   ·   "+TideWorks.Input[wire],works.testing>Now?
                                        "Testing "+TideWorks.Input[works.trial]+"   ·   "+(works.testing-Now)+" s":hint,
                                        "Wire",()=>Turn(45,outlet),enabled:atDial,takeBack:atDial?()=>Turn(46,wire):null,alternate:"Test");
                                }
                            }
                            else
                            {
                                bool stair=works.shape==1 && TideWorks.Drop(station)>2.65f;
                                int nextForm=stair?3:(works.shape+1)%4;
                                bool plant=atDial && works.shape!=0;
                                Line("Frame   ·   "+TideWorks.Beds[works.shape],stair?"Stair too short here. Next is a tunnel.":"Next   ·   "+TideWorks.Beds[nextForm]+"   /   Changing the frame resets growth.",
                                    "Change",()=>Turn(47,nextForm),enabled:atDial);
                                Line("Coral   ·   "+TideWorks.Cut[works.pattern],"Train the branches away from the centre.","Prune",()=>Turn(48,(works.pattern+1)%4),enabled:plant);
                                Line("Shade   ·   "+TideWorks.Cover[works.shade],"Raised cloth shelters the top branches.","Change",()=>Turn(49,(works.shade+1)%3),enabled:plant);
                                Line("Growth   ·   "+Mathf.FloorToInt(100*works.Growth(Now))+"%",works.Mill==12?"Dry nursery. Divert some water.":works.Calm?"Flow is calm.":"Strong current slows growth.",
                                    "Preview",()=>{Turn(50);CloseLedger();},enabled:plant,takeBack:works.shape>0?()=>ProjectLayout(station,works):null,alternate:"View");
                            }
                            break;
                        }
                        Filter("Petrel shelf",0);Filter("Offshore",1);Filter("Societies",2);Filter("HQ",3);Filter("Coves",4);Filter("Bottles",5);Filter("Atlas",6);Filter("Matchbox",7);
                        if(listingGroup==7)
                        {
                            var outing=h.Keepsakes;
                            bool beside=AllowTray(local,OwnBerth);
                            void Plan(int op,int arg=0)=>Order(op,arg,0,outing.revision);
                            Guide(outing.underway?"Aim and press interact. Stay near the site with the bell. Avoid scooter noise.":
                                "Matchbox plans a photo trip. Arrange three keepsakes at the lodge desk to choose a route.");
                            Line(outing.List,"Three keepsakes   /   "+HarborLog.Bits(outing.completed)+" of 6 routes",
                                "Inspect",()=>StudyTray(OwnBerth),enabled:beside);
                            if(outing.underway)
                            {
                                Line("Petrel   ·   South approach",outing.Hint,"Track",()=>Plan(81,1),takeBack:()=>Plan(81),alternate:"Leave");
                                Line("Camera","Review the most recent exposure in Crew / Camera.");
                            }
                            else
                            {
                                Line("Set the order","Swap the first pair or the last pair.","2 ↔ 3",()=>Plan(79,1),
                                    enabled:beside,takeBack:beside?()=>Plan(79):null,alternate:"1 ↔ 2");
                                Line("Petrel   ·   Preview",Matchbook.Outings[outing.recipe],"Plan trip",()=>Plan(80),enabled:beside);
                            }
                            Line("Log   ·   "+outing.visits+" voyages",(outing.completed&(1<<outing.recipe))==0?"This arrangement is new.":"Repeat with a different lead.");
                            break;
                        }
                        if(listingGroup==6)
                        {
                            var fieldBook=h.Atlas;
                            bool wall=QuayFocus(local,wreck?.sound)==34;
                            bool known(int shore)=>FieldAtlas.Known(wreck,h,shore);
                            void ActionAt(int key,int n=0,int bend=0)=>PortCommand(key,n,fieldBook.revision,bend);
                            Guide(wall?"Atlas maps a route. Record five flags, then join two maps to survey where they meet.":
                                "Atlas maps routes between ports. Start at the northwest wall of Stillwater HQ.");
                            Line("Volume "+(fieldBook.bound+1)+"   ·   "+HarborLog.Bits(fieldBook.archive)+" lines",
                                fieldBook.Started?fieldBook.Leg+"   /   "+fieldBook.readings+" marks":"Sound the blank water between two familiar places.",
                                "Inspect",()=>SeeSheet(fieldBook),takeBack:()=>ActionAt(16),alternate:h.passagePin==10?"Unpin":"Track");
                            if(fieldBook.Active)
                            {
                                Line(ChartAuthor+"’s sketch   ·   "+FieldAtlas.Ports[fieldBook.Start],"Head for pennant "+(1+fieldBook.readings%5)+" of 5. Stay within 6 m of the surface.");
                                int readingCount=fieldBook.readings%5;
                                if(readingCount>0)Line("Last depth",$"{fieldBook.depths[fieldBook.readings-1]*.1f:0.0} m below the waterline.");
                            }
                            else if(!fieldBook.Joined)
                            {
                                int start=fieldBook.Started?fieldBook.middle:chartStart;
                                bool ok=known(start) && known(chartEnd) && start!=chartEnd && (!fieldBook.Started || chartEnd!=fieldBook.first);
                                Line("From   ·   "+FieldAtlas.Ports[start],fieldBook.Started?"Join the next sheet at this port.":
                                    known(start)?"Recorded":"Visit this landmark and work on its local task.","Next",()=>{chartStart=(chartStart+1)%6;FillLedger();},enabled:!fieldBook.Started);
                                Line("To   ·   "+FieldAtlas.Ports[chartEnd],known(chartEnd)?"Choose a different port for each end.":"No survey on file.",
                                    "Next",()=>{chartEnd=(chartEnd+1)%6;FillLedger();});
                                Line(FieldAtlas.Lines[chartArc],!wall?"Face the wall chart at HQ.":ok?"Share the sketch and trace this course.":"Choose two distinct known places.",
                                    "Plot",()=>ActionAt(11,10*start+chartEnd,chartArc),enabled:wall && ok,takeBack:()=>{chartArc=(chartArc+1)%3;FillLedger();},alternate:"Redraw");
                            }
                            else
                            {
                                Line("Seam   ·   "+FieldAtlas.Beds[fieldBook.Layer(0)]+" / "+FieldAtlas.Beds[fieldBook.Layer(5)],
                                    fieldBook.witnessed?"Outer mark verified. Bind these sheets to start another volume.":fieldBook.seam?
                                    "Find the last pennant between the first and last ports.":"Overlap the two depth profiles at the middle port.",
                                    fieldBook.witnessed?"Bind":"Join",()=>ActionAt(fieldBook.witnessed?14:13),enabled:wall && (!fieldBook.seam || fieldBook.witnessed));
                                if(fieldBook.seam)Line("Old shore   ·   "+FieldAtlas.Beds[fieldBook.plate],fieldBook.witnessed?"Confirmed on site.":"An unmarked contour continues beyond the fold.");
                            }
                            if(fieldBook.readings<5 && wreck!=null && fieldBook.Afterword(wreck.seed) is string lastNote)
                                Line(ChartAuthor+"’s note from the last voyage",lastNote);
                            if(fieldBook.readings>=5)Line(ChartAuthor+"’s margin   ·   "+FieldAtlas.Beds[fieldBook.Layer(0)],fieldBook.Margin(false));
                            if(fieldBook.readings==10)Line(ChartAuthor+"’s return note",fieldBook.Margin(true));
                            if(fieldBook.Started)Line("Discard draft","Keep every finished line. Unbound pages will be lost.",
                                tearAt==fieldBook.revision?"Confirm":"Remove",()=>{if(tearAt==fieldBook.revision)ActionAt(15);else{tearAt=fieldBook.revision;FillLedger();}});
                            var pilot=h.Sketch;
                            if(wreck?.sound is {revision:>0} navigation && navigation.teeth!=default)
                            {
                                bool onRail=CanSight(local,navigation);
                                int passage=pilot.heading-1;
                                Line("Ship’s Teeth   ·   "+HarborLog.Bits(pilot.sailed)+" of 2",passage is 0 or 1?
                                    "Sail through "+PilotSketch.Passes[passage]+" from the pier.":"Use the sighting ring at Tess’s west rail.",
                                    h.passagePin==11?"Unpin":"Track",()=>PortCommand(20,0,pilot.revision));
                                if(pilot.sailed>0)
                                {
                                    Line("On the shoal   ·   "+HarborLog.Bits(pilot.safe)+" of 2",pilot.Helping?pilot.Instruction:
                                        pilot.safe==3?"The packet runs again. A skate feeds in the lee.":pilot.first==0?
                                        "Choose a ferry signal above or a ray below.":"Leave by 42 m. Return after 45 seconds to help the other.",
                                        h.passagePin==13?"Unpin":"Track",()=>PortCommand(24,13,pilot.revision));
                                    if(pilot.FerryOpen(navigation))
                                        Line("Oystercatcher   ·   "+pilot.Stamps+"/12 seals   ·   "+pilot.ferryCount+" trips",
                                            FerryTask(pilot,navigation)+"   ·   "+pilot.ferryClean+" first tries",
                                            h.passagePin==16?"Unpin":"Track ferry",()=>PortCommand(24,16,pilot.revision));
                                }
                                int frontLeg=PhaseOfFront();
                                if(pilot.sailed>0)Line((frontLeg==0?"Storm track":navigation.StormName)+"   ·   "+pilot.fronts+" fronts",
                                    frontLeg==0?"Follow the next storm through the strait.":StageLabel(frontLeg,pilot.Secured(navigation))+
                                    "   /   "+HarborLog.Bits(pilot.InStorm(navigation))+" of 3",h.passagePin==12?"Unpin":"Track",()=>PortCommand(24,12,pilot.revision));
                                for(int step=0;step<2;step++)
                                {
                                    int gate=step;
                                    if(!pilot.Allowed(gate))continue;
                                    bool saved=pilot.custom && pilot.landmark==gate;
                                    Line(PilotSketch.Passes[gate],saved?"Recreate your drawing after leaving by 6 m.":pilot.Known(gate)?
                                        "Choose a new view of the arch from the west rail.":"Sight the "+(gate==0?"split mast.":"opening right of the mast."),
                                        saved?"Recall":pilot.Known(gate)?"Draw":"Sight",()=>Trace(saved?2:pilot.Known(gate)?3:1,gate),
                                        enabled:onRail && (!saved || pilot.leftPier));
                                }
                            }
                            void BoundSheet(bool older)
                            {
                                int title=older?fieldBook.previous:fieldBook.cover;
                                if(title<=0)return;
                                var sheet=fieldBook.Volume(older);
                                string head=older?"Previous volume":"Last volume";
                                if(sheet==null)Line(head,FieldAtlas.Title(title)+"   ·   Title only");
                                else Line(head+"   ·   "+FieldAtlas.Title(title),sheet.Profile,"Read",()=>SeeSheet(sheet));
                            }
                            BoundSheet(false);
                            BoundSheet(true);
                            break;
                        }
                        if(listingGroup==5)
                        {
                            var bay=FindBottle(out var ordinal,out var captain);
                            var course=h.Course;
                            if(course.active)
                            {
                                string stageName=course.Handling && course.Kelp?course.CargoHint:course.Handling?$"{course.CargoHint}   ·   {course.stop}/3":!course.Ready?$"Photographs   ·   {course.count}/3":
                                    course.Returning?"Deliver the bottle":course.step==3?"Find the message":"Trace the marks   ·   "+course.step+"/3";
                                Line(stageName,course.Handling?course.Approach:!course.Ready?"Press interact at three different stamps on the bow or stern.":
                                    course.Returning?"Press interact at the south post.":course.step==3?BottleRoute.Marks[course.Target]+
                                    (course.floating?"   ·   Follow the lift bag up.":"   ·   Look below the stamp."):"Inspect the photograph. Find that sign and press interact.",
                                    course.Ready && course.step<3?"Photo":null,course.Ready && course.step<3?()=>CluePhoto(course,course.Target):null);
                                if(course.Ready)
                                    for(int j=0;j<3;j++)
                                    {
                                        int k=j;
                                        Line("Print "+(j+1),k<course.step?"Recorded":"Find the same stamp on the wreck.","View",()=>CluePhoto(course,BottleRoute.Digit(course.route,k)));
                                    }
                                Guide("Each print uses a fixed local view of a game object. Cancel anytime to keep the last sealed course.");
                                Line("Leave this course","No loss of gear or fish.","Cancel",()=>Order(77,0,0,course.revision));
                                break;
                            }
                            void Flask(int op,int arg=0)=>PlotCommand(ordinal,bay,op,arg,captain);
                            int bottleTicket=course.revision;
                            void Shelf()
                            {
                                for(int i=0;i<BottleRoute.Limit;i++)
                                {
                                    int idx=i,code=course.Star(i);
                                    if(code==0)continue;
                                    bool match=bay!=null && BottleRoute.Fits(bay,code);
                                    if(code==bottleRemove)
                                        Line("Remove   ·   "+code,"Keep a copy of the digits to play it again.","Remove",
                                            ()=>{bottleRemove=0;Order(78,idx+1,code,bottleTicket);},
                                            takeBack:()=>{bottleRemove=0;FillLedger();},alternate:"Keep");
                                    else Line("Favorite "+(idx+1)+"   ·   "+code,BottleRoute.Preview(code),
                                        match?"Play":"Other hull",()=>Flask(23,code),enabled:match,
                                        takeBack:()=>{bottleRemove=code;FillLedger();},alternate:"Remove");
                                }
                            }
                            if(bay==null)
                            {
                                Line("Visit a sunken packet","Face the survey post at your own station or a crew member’s wreck.");
                                Shelf();
                                break;
                            }
                            bool creator=captain==MyBerth;
                            Guide("Start from the post. Inspect the prints, find three stamps, then return with the message. No gear is consumed.");
                            Line("Plover   ·   "+DivePlot.Names[ordinal],"A fresh three-stop bottle on this wreck. "+course.clears+" solved.","Shuffle",()=>Flask(20));
                            Line("Sealed by the owner",BottleRoute.Fits(bay,bay.course)?"Recipe "+bay.course:"No proof run for this layout yet.","Play",
                                ()=>Flask(21),enabled:BottleRoute.Fits(bay,bay.course));
                            if(creator)
                            {
                                int endMark=bottleStop;
                                Line("Hide by   ·   "+BottleRoute.Marks[endMark],"Place the bottle, photograph three other signs and prove your route.",
                                    "Place",()=>Flask(22,endMark),takeBack:()=>{bottleStop=(bottleStop+1)%6;FillLedger();},alternate:"Next mark");
                            }
                            if(BottleRoute.Printable(course.previous))
                            {
                                int prior=course.previous;
                                bool fits=BottleRoute.Fits(bay,prior);
                                bool floating=BottleRoute.IsRising(prior);
                                bool saved=course.Saved(prior),full=course.Star(BottleRoute.Limit-1)!=0;
                                Line("Last bottle   ·   "+prior, !fits?"Needs the same roll and openings.":saved?"In favorites.":
                                    full?"Six favorites. Remove one to save this.":BottleRoute.Preview(prior),
                                    "Replay",()=>Flask(23,prior),takeBack:saved || full?null:()=>Order(78,0,0,bottleTicket),alternate:"Favorite",enabled:fits);
                                Line("Keep the route   ·   Change the cargo",floating?"The letter stays at the last stamp.":
                                    "Buoyant cargo rises up to 5.3 m after the third checkpoint.","Try",()=>Flask(23,BottleRoute.Swap(prior)),enabled:fits);
                                int law=h.offing?.ActiveLaw??0;
                                int salvage=BottleRoute.Adapt(prior,1,law),escort=BottleRoute.Adapt(prior,2,law);
                                if(prior!=salvage)Line(BottleRoute.TaskName(salvage),"Same stamps. Rig the case below, steady it in the hatch and release it above the roof.",
                                    "Try",()=>Flask(23,salvage),enabled:fits);
                                if(prior!=escort)Line(BottleRoute.TaskName(escort),"Same stamps. Lead the school across the middle deck. Slow down ahead of them.",
                                    "Try",()=>Flask(23,escort),enabled:fits);
                                int kelp=BottleRoute.Adapt(prior,3,law);
                                if(prior!=kelp)Line(BottleRoute.TaskName(kelp),
                                    "Same school, outside the wreck. Hover in each ring and face the fish to steer them through the kelp.",
                                    "Try",()=>Flask(23,kelp),enabled:fits);
                                if(prior>=20000000)Line("Letter only","Keep the four marks and skip the rescue.","Try",
                                    ()=>Flask(23,BottleRoute.Layout(prior)),enabled:fits);
                                int change=BottleRoute.Variant(prior,bottleVariant);
                                Line("Same cargo   ·   Route "+(bottleVariant+1)+" / 7",BottleRoute.Preview(change),
                                    "Try",()=>Flask(23,change),takeBack:()=>{bottleVariant=(bottleVariant+1)%7;FillLedger();},alternate:"Skip",enabled:fits);
                            }
                            Shelf();
                            Line("Enter a recipe","Eight digits. Use the code from a matching layout.","Enter",()=>{bottlePad=true;FillLedger();});
                            if(bottlePad)BottleInput(bay,ordinal,captain);
                            break;
                        }
                        if(listingGroup==4)
                        {
                            Line("Fulmar Sound   ·   Glass Mile","String a cargo railway and build an observation tunnel.","Railway",()=>{listingGroup=13;lineStop=0;FirstListing();});
                            if(h.coves==null || h.coves.Count==0)
                            {
                                Line("Permit   ·   The fourth stop",h.Permits>0?"Set sail. Surveyors are finding a safe plot.":
                                    "Collect seven fragments from the charts, then visit the fourth cache.");
                                break;
                            }
                            int siteIndex=yardRow=Mathf.Clamp(yardRow,0,h.coves.Count-1);
                            var plot=h.Cove(siteIndex);
                            if(plot==null)break;
                            bool post=FieldFocus(local,plot)==0;
                            bool editing=post && !plot.Moving;
                            void SendPlot(int action,int selection=0)=>PlotCommand(siteIndex,plot,action,selection);
                            Guide(!post?"Face the lit survey post on the south side to change your plot.":
                                plot.Moving?"Stand outside the hull until the keel settles.":plot.Landed?"Keep the open ends clear. Press interact on each mirror.":"Cut exits and choose ballast before opening the final valve.");
                            string placeName=DivePlot.Names[siteIndex];
                            bool follows=h.coveIndex==siteIndex && h.passagePin==9;
                            Line(placeName+"   ·   "+Mathf.CeilToInt(local.Profile.SeaLevel-plot.Post.y)+" m",
                                plot.Station?"Field station   ·   Plover packet":plot.kind==2?"Wild reserve   ·   Thornback feeding grounds":"New permit   ·   Survey before choosing",
                                follows?"Unpin":"Track",()=>SendPlot(9),takeBack:h.coves.Count>1?()=>{yardRow=(yardRow+1)%h.coves.Count;FirstListing();}:null,alternate:"Next site");
                            Line("Station","Set a stripped hull on the bed. Keep the ends open.",plot.Station?"In use":"Build",()=>SendPlot(0,1),enabled:editing && !plot.Station);
                            Line("Reserve","Watch the skate hunt. Your previous layout is kept.",plot.kind==2?"In use":"Restore",()=>SendPlot(0,2),enabled:editing && plot.kind!=2);
                            if(plot.kind==2)
                                Line("Silver wall   ·   Nursery reef","Steer a school and watch for returning families.","Study",()=>{listingGroup=15;FirstListing();});
                            if(plot.kind==2)
                                Line("Giants","Identify a whale and tend two wandering gardens.","Watch",()=>{listingGroup=21;FirstListing();});
                            if(plot.kind==2)
                                Line("The shell game","Track a buried hunter and test two reefs.","Follow",()=>{listingGroup=18;FirstListing();});
                            if(!plot.Station)break;
                            if(plot.Landed && plot.opened)Line("West shelf","Optional investigations at an opened wreck.","Cases",()=>{listingGroup=22;FirstListing();});
                            Line("Current workshop",plot.Landed?"Face the two dials east of the hull.":"Fit a construction plan before you start flooding.",
                                plot.Landed?"Open":"Plans",()=>{listingGroup=plot.Landed?8:12;enteringPlan=false;FirstListing();});
                            if(plot.planFirst is >=1 and <=3 && plot.flood==0)Line("Plan   ·   First valve",DivePlot.Bays[plot.planFirst-1]);
                            string side=plot.trim==0?"Centre":plot.trim>0?"Port":"Starboard";
                            Line("Ballast   ·   "+side,plot.Landed?$"Settled at {plot.roll}°. Both ends stay open.":
                                "Centre stays upright. Shift for a steep roll. First flooded bay changes the angle.",
                                plot.flood==7?"Sealed":"Shift",()=>SendPlot(2,plot.trim==1?-1:plot.trim+1),enabled:editing && plot.flood!=7);
                            for(int j=0;j<3;j++)
                            {
                                int k=j;
                                bool cut=(plot.holes&(1<<k))!=0;
                                bool flooded=(plot.flood&(1<<k))!=0;
                                Line(DivePlot.Bays[k]+(flooded?"   ·   Full":"   ·   Dry"),cut?"Both ports open":"Cutting opens both sides permanently.",
                                    cut?"Open":"Cut",()=>SendPlot(1,k),enabled:editing && !cut,
                                    takeBack:!flooded && editing?()=>SendPlot(3,k):null,alternate:HarborLog.Bits(plot.flood)==2?"Sink hull":"Flood");
                            }
                            if(!plot.Landed)
                            {
                                Line("Launch   ·   "+HarborLog.Bits(plot.flood)+" of 3 valves",plot.Moving?
                                    "Keep the dive lane clear. Collision engages once all divers leave.":"Flood all three bays to lower the ship. The final angle is permanent.");
                                break;
                            }
                            if(plot.opened)
                            {
                                int choice=1+(plot.cup%3);
                                Line("Leave a cup   ·   "+DivePlot.Banks[choice-1],!plot.HasCup?"An old cup from the galley. No sale value.":
                                    plot.observed>0?"Move it after a sighting. Your records stay here.":"Check the cup before moving it.",
                                    plot.HasCup?"Move":"Leave",()=>SendPlot(10,choice),enabled:post && (!plot.HasCup || plot.observed>0));
                                if(plot.HasCup)
                                {
                                    if(plot.Named)Line("Foraging drum","Discover how this octopus arranges the tray.","Visit",()=>{listingGroup=20;FirstListing();});
                                    string details=plot.observed>0?plot.Named?plot.Watch(Now)?plot.Request+"   ·   1.4–3.3 m":
                                        $"Next watch in {plot.requested-Now} s   ·   {plot.reports} filed":"Name the shelter at the post.":
                                        plot.tenant?"Take a look from two metres away.":!plot.emptyWater?"Leave at least 26 m of quiet water.":
                                        $"Come back in {Math.Max(0,plot.left+DivePlot.Settle-Now)} s. Keep the water clear.";
                                    Line(DivePlot.Banks[plot.cup-1]+"   ·   "+plot.Caption,details);
                                    if(plot.observed>0 && !plot.Named)
                                    {
                                        int suggestion=1+nameWheel;
                                        Line(DivePlot.Label(suggestion),"Choose a name for future requests. This is permanent.","Name",()=>SendPlot(12,suggestion),
                                            enabled:post,takeBack:()=>{nameWheel=(nameWheel+1)%DivePlot.Combinations;FillLedger();},alternate:"Next");
                                        Line("Last word","Keep the first word, change the second one.","Change",()=>{nameWheel=(nameWheel+12)%DivePlot.Combinations;FillLedger();});
                                    }
                                }
                            }
                            Line("Beam filter   ·   "+DivePlot.Glass[plot.tint],"From top deck to keel   ·   "+plot.Prints,"Change",()=>SendPlot(5),enabled:post);
                            Line("Sun gate   ·   "+plot.Path+" of 3",plot.opened?"The mural passage is open.":plot.Lit?"Open the sun on the lower deck.":"Turn the mirrors by hand to connect the beam.");
                            for(int j=0;j<2;j++)
                            {
                                int k=j;
                                bool known=(j==0?plot.day:plot.dusk)>0;
                                Line(j==0?"Day settings":"Dusk settings",known?"Stored at this station. Restore manually.":"Save the current settings.",
                                    "Save",()=>SendPlot(6,k),enabled:post,takeBack:known && post?()=>SendPlot(7,k):null,alternate:"Recall");
                            }
                            break;
                        }
                        if(listingGroup==3)
                        {
                            if(wreck?.sound is not {revision:>0} bank)
                            {
                                Line("Deep Current Headquarters","Set sail and chart Stillwater Quay.");
                                break;
                            }
                            var desk=h.Office;
                            int signature=desk.revision;
                            bool present=QuayFocus(local,bank)==31;
                            int pinStamp=h.quayRevision;
                            bool homeward=h.passagePin==8;
                            void Approve(int op,int ticket)
                            {
                                if(signOp==op && signRevision==signature && signTicket==ticket)
                                {
                                    signOp=0;
                                    PortCommand(op,31,signature,ticket);
                                }
                                else{signOp=op;signTicket=ticket;signRevision=signature;}
                                FillLedger();
                            }
                            string Choice(int op,int ticket=0)=>signOp==op && signTicket==ticket && signRevision==signature?"Confirm":
                                op switch{3=>"Buy",4=>"Start",5=>"Insure & go",_=>"Abandon"};
                            void InstrumentRow()
                            {
                                int gearStamp=desk.revision;
                                string needMeter=!h.coil?"Fit a Breakwater detector first.":h.sounding!=127?"Recover the sun glass at the bottom of the pit.":
                                    desk.fullReturns<1?"Bring all three traces back to HQ.":"Press interact at the east shelf.";
                                Line("Starling   ·   "+(desk.Equipped?"Fitted":"Survey instrument"),
                                    desk.starling?"See condition before digging. Narrow beam. Keeps both coil refits.":needMeter,
                                    !desk.starling?null:desk.Equipped?"Stow":"Fit",desk.starling?()=>Order(76,0,0,gearStamp):null,
                                    house:"Haven/Starling",takeBack:InspectStarling,alternate:"Inspect",enabled:PersonalDesk(b,local.Body.position) || present || QuayFocus(local,bank)==32);
                            }
                            if(desk.Underway)
                            {
                                Guide("A late return or death costs the sealed part. Abandoning forfeits it without payment.");
                                int stake=PetrelSurvey.Value(desk.grade,desk.part);
                                Line($"{desk.Clock(Now)}   ·   {desk.stops}/3 traces   ·   {desk.Job}",
                                    "Change bearing between the next trace and the chart table.",homeward?"Next trace":"Head back",
                                    ()=>PortCommand(0,homeward?0:8,pinStamp),enabled:desk.stops<3);
                                Line($"Return now   ·   +${desk.Earned}","Recover the sealed part. Face the sphere to settle.",
                                    "Return",()=>PortCommand(7,31,signature),enabled:present);
                                Line($"{PetrelSurvey.Names[desk.part]} #{desk.ticket}   ·   {desk.grade}%",
                                    desk.insured?$"Death or timeout pays ${Charter.Cover(stake)}. No replacement item.":"Uninsured. Only this part is at risk.");
                                Line("Leave the expedition","Lose this part and all traces. No insurance claim.",Choice(8),()=>Approve(8,0));
                                InstrumentRow();
                                break;
                            }
                            if(!desk.licensed)
                            {
                                Guide("Cross the bridge north of Stillwater’s lantern tower. Face the brass sphere.");
                                string need=Charter.Need(h);
                                Line("Deep Current Headquarters","Your research charter and a personal fossil display.",homeward?"Unpin":"Track",
                                    ()=>PortCommand(0,homeward?0:8,pinStamp));
                                Line($"Research charter   ·   ${Charter.Lease:N0}",need??(!present?"Visit the table to sign.":"Your own charter. Visitors keep their funds."),
                                    Choice(3),()=>Approve(3,0),enabled:present && need==null && Charter.Mapped(bank) && local.Profile.Balance>=Charter.Lease);
                                InstrumentRow();
                                Line("Red line   ·   12 minutes","Trace the Kestrel, Brine End and Halcyon instruments. Return after any stop.");
                                break;
                            }
                            Guide("12 real minutes, including offline time. Return to this desk after any stop. Death, timeout or abandonment loses the sealed part.");
                            var bond=h.haul.Count>0?h.haul[0]:null;
                            bool sail=present && local.Profile.CanSailCircuit(bank);
                            Line("Kestrel → Brine End → Halcyon","Bring back 1, 2 or 3 traces for $390, $1050 or $2400.",homeward?"Unpin":"Track",
                                ()=>PortCommand(0,homeward?0:8,pinStamp));
                            if(bond!=null)
                            {
                                int slip=bond.ticket;
                                Line($"{bond.Name} #{slip}   ·   {bond.grade}%   ·   ${bond.Price}",
                                    !present?"Face the chart table.":!sail?"Check suit rating and charts.":"Only this part at risk. No coverage.",Choice(4,slip),
                                    ()=>Approve(4,slip),enabled:sail);
                                int fee=Charter.Cost(bond.Price);
                                Line($"Optional cover   ·   ${fee} now", $"Death or timeout pays ${Charter.Cover(bond.Price)}. No cover if abandoned.",
                                    Choice(5,slip),()=>Approve(5,slip),enabled:sail && local.Profile.Balance>=fee);
                            }
                            else Line("Empty rack","Recover one part first. Only the first part on the rack is at risk.");
                            InstrumentRow();
                            Line($"Returned surveys   ·   {desk.returns}    /    Full routes   ·   {desk.fullReturns}",desk.receipt);
                            break;
                        }
                        if(listingGroup==2)
                        {
                            var f=h.Service;
                            var shared=wreck?.sound;
                            int rev=f.revision;
                            int effective=f.Specialty(b.duty);
                            bool personal=PersonalDesk(b,local.Body.position);
                            Guide(personal?"Grants are personal. Crew duties temporarily replace field bonuses.":"Step inside the lodge to claim your grants or change specialties.");
                            Line("Field notes   ·   "+FieldService.Roles[effective],
                                effective!=f.path?"Crew duty active. Your specialty resumes when you stand down.":FieldService.Perks[effective],
                                "Clear",()=>Order(73,0,0,rev),enabled:personal && f.path!=0,
                                takeBack:()=>SeeMedals(effective>0?effective-1:0),alternate:"Insignia");
                            for(int i=0;i<3;i++)
                            {
                                int k=i+1;
                                bool qualified=f.Count(i)>0;
                                Line(FieldService.Roles[k],qualified?FieldService.Perks[k]:"First job   ·   "+FieldService.Tasks[i],
                                    f.path==k?"Chosen":"Choose",()=>Order(73,k,0,rev),enabled:personal && qualified && k!=f.path);
                            }
                            for(int j=0;j<3;j++)
                            {
                                int k=j;
                                int claim=f.Pending(k);
                                Line(FieldService.Clubs[k]+"   ·   "+FieldService.Titles[f.Rank(k)]+"   /   "+f.Count(k),
                                    FieldService.Stations[k]+"   ·   "+FieldService.Tasks[k],claim<0?"Recorded":"+$"+FieldService.Stipend(claim),
                                    ()=>Order(74,k,0,rev),enabled:personal && claim>=0,takeBack:()=>SeeMedals(k),alternate:"Inspect");
                            }
                            Line("Field record   ·   Grants at 1, 4 and 9",string.IsNullOrEmpty(f.entry)?"Complete a society job first.":f.entry);
                            int contribution=shared!=null && f.workedOn==shared.seed?f.share:0;
                            bool finished=shared!=null && shared.board>=FieldService.Target;
                            Line("Sounding ledger   ·   Crew only",shared==null?"Set sail to start a crew ledger.":
                                $"{shared.board} / {FieldService.Target} jobs   ·   Your share {contribution}   ·   +$900 and 5 RP once per save",
                                f.paid?"Claimed":"Claim",()=>Order(75,0,0,rev),enabled:personal && !f.paid && contribution>0 && finished);
                            break;
                        }
                        if(listingGroup==1)
                        {
                            if(wreck?.sound is not {revision:>0} waters)
                            {
                                Line("Stillwater Quay","Set sail to chart the outer moorings.");
                                break;
                            }
                            int step=h.WickStep(Now);
                            int turn=h.quayRevision;
                            int focus=QuayFocus(local,waters);
                            int slip=waters.serial,market=waters.market;
                            string trip=step<4?FarSound.Work[step]:$"Lamp lit. Next maintenance in {Math.Max(0,h.lightsOut-Now)} s.";
                            Guide("Moor south of the lantern tower. Swim up the low ramp. Shop prices use voyage money.");
                            void Route(string label,string instruction,int mark)
                            {
                                bool pinned=h.passagePin==mark;
                                Line(label,instruction,pinned?"Unpin":"Track",()=>PortCommand(0,pinned?0:mark,turn));
                            }
                            Route("Stillwater Quay   ·   "+h.commissions+(h.commissions==1?" lamp lit":" lamps lit"),trip,1);
                            if(waters.derrick!=default)Route("Kestrel   ·   No. 9 rig",h.RigTask,3);
                            if(waters.railway!=default)
                            {
                                int bed=Mathf.CeilToInt(local.Profile.SeaLevel-waters.railway.y);
                                Route($"Brine End   ·   {bed} m",
                                    local.Profile.DepthLimit<bed?"Upgrade your suit for the rail bed.":
                                    waters.lifted && h.railPass<4?"Grille open. Take the tunnel to the left handle.":h.RailTask,4);
                            }
                            if(waters.strip!=default)
                            {
                                int runway=Mathf.CeilToInt(local.Profile.SeaLevel-waters.strip.y);
                                Route($"Halcyon   ·   {runway} m",local.Profile.DepthLimit<runway?"Raise your suit rating first.":h.MailJob,5);
                            }
                            if(waters.oriel!=default)
                            {
                                int marks=(waters.scripts|h.rubbings)&7;
                                int depth=Mathf.CeilToInt(local.Profile.SeaLevel-waters.oriel.y);
                                string guide=h.litany==3?"Beacon lit   ·   Read the note in J.":marks!=7?
                                    $"Record the three tide tablets.   {HarborLog.Bits(marks)} / 3":local.Profile.OrielLock()??h.Inlay(marks);
                                Route($"Oriel   ·   {depth} m",guide,6);
                            }
                            if(waters.throat!=default)Route("Bottomless Pit   ·   14 to 374 m",h.sounding==127?
                                "Sun glass recorded. Air stations remain usable.":$"{HarborLog.Bits(h.sounding&63)} / 6 ledges   ·   Check your rating. Space to ride the centre lift.",7);
                            int remaining=FarSound.Period-(int)(Now%FarSound.Period);
                            Route("Foxglove   ·   Visiting sub",waters.alongside?
                                $"Twin lamps on the east float   ·   {Math.Max(0,remaining-FarSound.Period+FarSound.Trading)} s to cast off":
                                $"Docking in {remaining} s. Complete a lamp job to buy aboard.",2);
                            void ShopStock(int stop,string item,string text,int cost,bool allowed)
                            {
                                int stamp=stop==4?slip:turn;
                                bool confirm=priceSlip==stamp+1 && quotedPart==stop;
                                Line(item+"   ·   $"+cost,text,focus!=stop?"At stall":confirm?"Confirm":"Buy",()=>{
                                    if(confirm){PortCommand(2,stop,stamp,market);priceSlip=0;}
                                    else{priceSlip=stamp+1;quotedPart=stop;}
                                    FillLedger();
                                },enabled:allowed && focus==stop && h.haul.Count<6 && local.Profile.Balance>=cost);
                            }
                            ShopStock(2,"Bronze valve","Oren’s stall   /   70% condition   ·   one rack space",270,true);
                            if(waters.alongside)
                                ShopStock(4,PetrelSurvey.Names[waters.Part],h.commissions<1?"Light the tower first.":
                                    h.orderSlip==market?"Already bought this visit.":$"Foxglove   /   Pristine   ·   {waters.Stock} left. One per diver.",
                                    waters.Cost,waters.Stock>0 && h.commissions>0 && h.orderSlip!=market);
                            break;
                        }
                        Line("The Petrel",wreck==null?"Set sail. Look for lights beneath the shelf.":h.Charted(wreck)?
                            $"Air bell recorded in J   /   Port to starboard   {wreck.Read(true)}":
                            "Follow the bubbles past the hanging light. Count the brass studs above the water.",
                            h.trackPetrel?"Unpin":"Track",()=>Order(40));
                        if(wreck?.gannet is {revision:>0} mine)
                            Line("Gannet Cut   ·   Flooded mine",mine.stage==3?"Load recovered. A new survey resets the line.":mine.stage==0?
                                "Two blue lamps lead out. Find the valve at the collapse.":
                                "Follow gold to the cart. Carry the ram through either exit.",
                                h.trackMine?"Unpin":"Track",()=>Order(53));
                        if(wreck?.reef is {revision:>0} reef)
                        {
                            bool read=h.reefRead && h.reefSeed==wreck.seed;
                            Line($"Harp Reef   /   {HarborLog.Bits(reef.landed)} of 3 returns",read?"Field note   ·   The tidal arch was once a river.":
                                reef.landed!=7?"Return two snags and a flask to the blue pot. Stay nearby until delivered.":
                                reef.Stage(0)==3 && reef.Stage(1)==3?"Read the fault line beyond the arch.":$"Fan {reef.Stage(0)}/3   ·   Flutes {reef.Stage(1)}/3   ·   Tend each bed to help it grow.",
                                h.trackReef?"Unpin":"Track",()=>Order(70));
                        }
                        if(wreck?.morrow is {revision:>0})
                            Line($"Morrow Cut   /   {HarborLog.Bits(h.morrowRecords&7)} of 3 clues",
                                (h.morrowRecords&4)!=0?"Open the photograph in J under Clues.":"Find the weighted suit. Stay in the middle of the breathing passage.",
                                h.trackMorrow?"Unpin":"Track",()=>Order(71));
                        if(wreck!=null || h.LostFrames>0)
                            Line($"The last photograph   /   {h.LostFrames} of 3",h.CameraHint);
                        for(int n=1;n<=8;n++)
                            if((h.watches&(1<<(n-1)))!=0)Line("Night watch   /   "+n,
                                Ocean.NightWatch.Entry((Ocean.NightWatch.Sign)n));
                        Line(h.sawMidnight?"Midnight Migration   /   Logged":"Midnight Migration",MidnightForecast());
                        bool fit=atHome && CanStudy(b,local.Body.position);
                        if(h.HasTracing(wreck))
                        {
                            int edition=wreck.revision;
                            Line("Return-air plan","Safe opened. Trace a spare from your chart inside the lodge, or copy the original in the wreck.",
                                fit?"Trace plan":"Go inside",()=>Order(41,1,0,edition),enabled:fit);
                        }
                        else Line("Return-air computer",h.returnComputer?"Fitted   /   Checks the arch and recent turns. Currents can change.":h.returnPlan?
                            "Plan copied. Fit inside the lodge. Uses the existing gauge, no parts needed.":
                            "Plan missing   /   Look inside the Petrel safe. Every crew member can make a copy.",
                            h.returnComputer?"Fitted":h.returnPlan?fit?"Fit free":"Go inside":"Plan needed",
                            ()=>Order(41),enabled:h.returnPlan && !h.returnComputer && fit);
                    }
                    if(!Race && h.returnComputer)
                    {
                        var area=Wreck?.survey;
                        bool work=atHome && CanStudy(b,local.Body.position);
                        int left=PetrelSurvey.Count-HarborLog.Bits(area?.depleted??0);
                        Line("Breakwater detector",h.coil?$"Empty your hand near the wreck. {left} signals left. Aim down and hold interact.":"Free coil for your new gauge. Search the shelf with an empty hand.",
                            h.coil?"Stow":"Equip",()=>Order(42));
                        if(b.reserve>0)Line($"Crew cache   ·   {b.reserve:0.#} air",Bearing(local.Motor.View,b.container)+"   /   Shared for this session.");
                        else Line("Crew oxygen cache","Share 40 air from your tank. Aim at sand with at least 70 air. Lasts until you leave.",
                            b.staging?"Cancel":"Prepare",()=>Order(49,revision:b.canRevision));
                        if(area?.heater==true)
                            Line("Amber spring",Bearing(local.Motor.View,area.spring+Vector3.up*1.8f)+"   /   Rest outside the orange rim. The core burns.");
                        if(left==0)Line("Revisit the Petrel","Host can chart six more finds from home.","New survey",
                            ()=>Order(46,revision:area.pass),enabled:MyBerth==1 && atHome);
                        if(local.Profile.Expedition.scooter)
                            Line("Scooter dock",$"{h.battery} s of thrust. Move it to slots 1–3. Swim forward to use. Noise scatters fish.",
                                "Recharge",()=>Order(52),enabled:work && h.battery<HarborLog.FullBattery);
                        else if(h.haul.Count==0)Line("Breakwater scooter","Recover one part with the detector to build a scooter at home.");
                        if(h.cartridge)Line("Ascent vest   ·   Ready","Hold L underwater to pull. Tap L again to vent. Use only with a clear route.");
                        else if(h.haul.Count==0)Line("Ascent vest","One recovered part fits a single charge. Refill at home.");
                        if(h.haul.Count==0)Line("Salvage rack    0 / 6","Recover a part to increase range, improve sensitivity or sell it at home.");
                        else
                        {
                            var first=h.haul[0];
                            int ticket=first.ticket;
                            if(MasonLine(ActiveWatch) is string trail)Line("Mason crab",trail);
                            else if(CanClean(local) && EligibleForMason(first,ticket))
                                Line("Set down "+first.Name,"Aim at sand. Move 4 m away for 30 s to attract a crab. Rack slot reserved. Auto-return in 96 s.",
                                    "Set down",()=>Order(72,revision:ticket),enabled:!AtWatch);
                            void Use(int op,string title,string note,string button)
                            {
                                bool confirm=confirmPart==op && confirmTicket==ticket;
                                Line(title,work?confirm?"Use one "+first.Name+"   /   "+note:note:"Go inside the lodge. "+note,
                                    confirm?"Confirm":button,()=>
                                {
                                    if(confirm){confirmPart=confirmTicket=0;Order(op,revision:ticket);}
                                    else{confirmPart=op;confirmTicket=ticket;FillLedger();}
                                },enabled:work);
                            }
                            Use(43,$"{first.Name}    {h.haul.Count} / 6",$"{first.grade}%   ·   {PetrelSurvey.Grams[first.part]*.001f:0.00} kg   ·   Sell for ${first.Price}","Sell one");
                            if(!h.longCoil)Use(44,"Long coil","10 m → 16 m   ·   Uses "+first.Name,"Refit");
                            if(!h.fineCoil)Use(45,"Sensitivity","Broader sweep and identification   ·   Uses "+first.Name,"Refit");
                            if(!local.Profile.Expedition.scooter)Use(50,"Breakwater scooter","90 s dock battery   ·   Uses "+first.Name,"Build");
                            if(!h.cartridge)Use(51,"Ascent vest","One charge   ·   Uses "+first.Name,h.jacket?"Refill":"Fit");
                            if(confirmPart!=0)Line("Keep the part","Cancel the pending selection.","Cancel",()=>{confirmPart=confirmTicket=0;FillLedger();});
                        }
                    }
                    if(!Race)
                    {
                        var cabinet=h.Cabinet;
                        bool desk=atHome && CanStudy(b,local.Body.position);
                        int revision=cabinet.revision;
                        Line($"Lantern pike    {HarborLog.Bits(cabinet.installed)} / 3",!desk?"Look for three pale fossils around the wreck. Assemble them inside the lodge.":
                            b.dock!=b.id?"Fit your discoveries here. Your case stays separate from the captain’s.":
                            h.museum>0?"Snap pieces into your museum display near the first tank.":
                            "Inspect each fossil, then snap it into the brass cradle above your desk.",
                            "Case",()=>CurioPreview(b,-2),enabled:desk && (cabinet.installed!=0 || cabinet.pattern!=0));
                        for(int i=0;i<3;i++)
                        {
                            int slot=i;
                            bool found=(cabinet.bones&(1<<i))!=0;
                            bool mounted=(cabinet.installed&(1<<i))!=0;
                            Line(PetrelCabinet.Names[i],mounted?"On display":found?"Collected":"Still on the shelf",
                                mounted?"Mounted":"Snap in",()=>Order(47,slot,revision:revision),enabled:desk && found && !mounted,
                                takeBack:found && desk?()=>CurioPreview(b,slot):null,alternate:"Inspect");
                        }
                        int style=cabinetStyle;
                        bool reviewed=previewedStyle==style;
                        Line("Sea glass   /   "+PetrelCabinet.Patterns[style-1],cabinet.Materials(style),
                            "Next preset",()=>{cabinetStyle=style>=PetrelCabinet.Presets?1:style+1;previewedStyle=-1;FillLedger();});
                        Line("Brass inlay",!desk?"Preview at home.":cabinet.pattern==style?"On display":!reviewed?"Preview to change individual stones.":
                            !cabinet.CanFit(style)?"Find the missing glass.":"Unused stones return to your collection.",
                            reviewed?"Fit glass":"Preview",reviewed?()=>Order(48,style,revision:revision):()=>CurioPreview(b,-1),
                            enabled:desk && (!reviewed || cabinet.CanFit(style)),takeBack:desk && reviewed?()=>CurioPreview(b,-1):null,alternate:"Inspect");
                        if(cabinet.wrack!=7)Line("On the tide line",
                            cabinet.Stranded(0,0)?"Search the stones on the breakwater tidepool.":"Restore the tidepool and check its rim for more glass.");
                        if(cabinet.pattern!=0)Line(cabinet.DisplayName,"Remove all three stones and keep them.",
                            "Remove",()=>Order(48,0,revision:revision),enabled:desk);
                    }
                    if(!b.eligible)Line("The drowned signal","Finish the story or earn the final suit to unlock expeditions.");
                    else if(b.active>0)Line(Ruin(b).title,waypoint??"Swim toward the chest.","Abandon chart",()=>Order(12),enabled:!Race);
                    else Line("Draw a new chart","Recover three caches. Look at each chest from within 2.8 m.","Set course",()=>Order(11),enabled:!Race && canManage);
                    for(int j=0;j<clues.Length;j++)Line($"Transmission 0{j+1}",(h.pages&(1<<j))==0?"No signal":clues[j]);
                    break;
                case 4:
                    Guide(Race?"Bosses are unavailable in Competitive.":"Finish a guardian’s relic hunt, then start within 55 m of its lair. Collect five seals in 180 seconds.");
                    for(int j=0;j<7;j++)
                    {
                        int n=j;var hunt=LegendHunt.All[n];
                        bool running=b.trial==j;
                        Line(hunt.name,hunt.Territory+"    ·    "+((h.perfect&(1<<n))!=0?"Flawless":(h.crowns&(1<<n))!=0?"Mastered":hunt.warning),
                            running?$"Stop · {b.trialTime}s":"Begin",()=>Order(running?13:9,n),()=>hunt.Portrait,enabled:!Race);
                    }
                    break;
                case 5:
                    if(!Race)
                    {
                        Filter("Calls",0);
                        Filter("Weather",1);
                        Filter("Almanac",2);
                        if(listingGroup==2)
                        {
                            var ocean=OceanRenderer.Active;
                            bool forecastReady=ocean && (OnOwnBoat || atHome && h.stationStage==2);
                            Guide(forecastReady?Passages.Name(ocean.Climate.season)+"   ·   "+ocean.NextSeason()+"   ·   "+ocean.MoonWatch():
                                "Catch a migrating fish in each season. The boat receiver and Windwatch predict the next change.");
                            for(int n=0;n<4;n++)
                                Line(Passages.Name(n)+"   /   "+((h.tideStamps&(1<<n))!=0?"Collected":"Unmarked"),Passages.Route(n));
                            Line("Seasonal kitchen   /   "+HarborLog.Bits(h.Kitchen.specials&15)+" of 4 seals",
                                "Meet the optional seasonal pairing while delivering an order.","Orders",()=>{OpenChapter(0);listingGroup=4;FirstListing();});
                            Line("Rust scale   /   "+((h.tideStamps&32)!=0?"Collected":"Unmarked"),
                                "Follow a red tide. The rust shoal pays 40% extra even after the water clears.");
                            Line("Pale crown   /   "+((h.tideStamps&16)!=0?"Collected":"Unmarked"),
                                "In red moonlight, watch for one silver swimmer closest to the surface.");
                            break;
                        }
                        if(listingGroup==1)
                        {
                            var sea=OceanRenderer.Active;
                            bool linked=OnOwnBoat || atHome && h.stationStage==2;
                            if(!linked || !sea)
                            {
                                Guide("Use the receiver on your boat, or rebuild Windwatch at home.");
                                Line("Weather service","Return to your boat or island to read the forecast.","Restore",
                                    ()=>{OpenChapter(0);listingGroup=5;FirstListing();},enabled:atHome);
                                break;
                            }
                            var forecast=sea.Report;
                            var climate=sea.Climate;
                            string season=climate.season switch{0=>"Spring",1=>"Summer",2=>"Autumn",_=>"Winter"};
                            Guide((OnOwnBoat?"Deck receiver":"Windwatch")+"   ·   "+sea.StationClock+"   ·   Forecast every 5 seconds");
                            Line(forecast.title+"    /    "+forecast.Next,
                                forecast.underWay?"High confidence   ·   Stay off exposed decks.":"High confidence on timing. Front type unknown until arrival.");
                            Line(season+(climate.mist>.35f?"   ·   Mist":"   ·   Visibility fair")+(climate.Red?"   ·   Blood moon":""),
                                sea.IceBulletin.Length>0?sea.IceBulletin:climate.winter>.45f?"Watch for ice. Check ice orders.":forecast.underWay || forecast.incoming?
                                "Secure your catch. Check storm orders at the market.":"Allow time to resurface and return to the ladder.");
                            Line("Lantern passage    /    "+sea.NextSeason(),sea.MidnightOutlook());
                            Line("Weather window",forecast.underWay?"Wait for the swell to settle before the next crossing.":
                                "Calm expected again in "+OceanRenderer.WeatherReport.Clock(forecast.untilClear)+". Leave a margin.");
                            break;
                        }
                    }
                    Guide(Race?"Ocean event rewards are unavailable in Competitive.":"Finish the active task for a bounty and trophy. Events change with the weather and time.");
                    for(int j=0;j<7;j++)
                    {
                        int n=(j+Math.Max(0,b.front))%7;
                        Line(forecasts[n],tasks[n]+(b.front==n && b.contact!=default?" or reach the signal chest":""),(h.events&(1<<n))!=0?"Completed":n==b.front?$"Active   {b.progress}/{goals[n]}":"Locked");
                    }
                    break;
                case 6:
                    Guide(Race?"Weekly scores are off in Competitive.":$"Weekly pick   ·   {races[Week%races.Length]}     /     {h.weekWins} wins this week");
                    if(!Race && b.dock!=0)Line("Pier series   /   Bell dive","Practice for entry accuracy and retrieval time. Separate from weekly scores.",
                        "Pier games",()=>{OpenChapter(CrewPage);listingGroup=2;FirstListing();});
                    if(b.cup>=0)Line(races[b.cup],"Open to everyone aboard when the host started.",$"{b.remaining/60}:{b.remaining%60:00}");
                    foreach(var card in berths.Values.OrderByDescending(x=>x.points))Line(card.name,HarborLog.titles[card.book.title],card.points+" pts");
                    if(b.cup<0)for(int j=0;j<races.Length;j++){int n=j;Line(races[j],j==6?"30 minutes":"10 minutes",MyBerth==1?"Start":"Host only",MyBerth==1?()=>Order(10,n):null,enabled:!Race);}
                    break;
                case 7:
                    Guide("Choose a title to wear at home and on the leaderboard.");
                    for(int j=0;j<HarborLog.titles.Length;j++)
                    {
                        int n=j,goal=h.Need(j,b.catalog),score=h.Progress(j,b.known,b.catalog);
                        bool awarded=!Race && h.AdminTitle(j), ready=score>=goal || awarded;
                        Line(HarborLog.titles[j],awarded?"Admin award":titleTasks[j],j==h.title?"Equipped":ready?"Equip":$"{score} / {goal}",ready && n!=h.title?()=>Order(7,n):null);
                    }
                    break;
            }
            collectionTools.style.display=collectionTools.childCount==0?DisplayStyle.None:DisplayStyle.Flex;
            int pages=Math.Max(1,(count+perPage-1)/perPage);
            if(listPage>=pages)
            {
                // A sale, retrieval or network update removed the last item on this page.
                listPage=pages-1;
                rows.Clear();
                collectionTools.Clear();
                FillListings(b);
                return;
            }
            Pager(listPage,pages);
        }
    }
}

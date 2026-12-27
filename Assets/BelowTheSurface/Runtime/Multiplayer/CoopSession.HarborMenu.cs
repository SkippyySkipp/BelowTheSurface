using System;
using System.Linq;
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
        static readonly string[] chapters={"Visits & decor","Fish collection","Shipwright","Uncharted Waters","Guardian trials","Ocean events","Harbor Cup","Titles"};
        static readonly string[] titleTasks={"Available to all divers","Storm or electrified catches","Guardian trials","Recovered caches","Species recorded","Trials without taking damage","Catch a golden fish","Fragments of the drowned signal","All trials, fragments, species, mutations, events and the hidden chamber","Win a Harbor Cup","Open the drowned city"};
        const int DeskPage=-1,HousePage=-2;
        int houseTier;
        bool houseFromDesk;
        VisualElement ledger;
        VisualElement rows,collectionTools;
        bool ledgerOpen,showFeedback;
        int chapter,displayedState,reviewTier,viewTank,collectionPage,listPage,listPages,listingGroup;
        void OpenChapter(int index,int tank=0)
        {
            var home=OwnBerth?.book;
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
            chapter=index;
            listPage=0;
            listingGroup=index==0 && OwnBerth.dock!=0 && OwnBerth.dock!=MyBerth?1:0;
            showFeedback=false;
            viewTank=tank;
            collectionPage=fromDesk && home.tank.Count>=home.capacity ? 2 :
                home.kept.Count>0 || local.Inventory.SelectedSlot?.Catches.Count>0 ? 0 :
                !fromDesk && home.tank.Count>0 ? 2 : 1;
            if(!ledgerOpen)ShowLedger();
            else FillLedger();
        }
        internal static string SpecimenKey(InventorySlot slot)=>slot.Item.ItemId+"|"+JsonUtility.ToJson(slot.HeldCatch);
        void UseHarborPoint()
        {
            var b=OwnBerth;
            if(AtPier(b,local)){Order(1);return;}
            int point=HarborPoint(b,local.Body.position);
            if(point==0 || ledgerOpen)return;
            OpenChapter(point==-1?DeskPage:1,Math.Max(0,point));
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
        const float ReturnHold=.85f,ReturnFade=.27f,MenuTap=.32f;
        enum CrossingState { Idle, Holding, Waiting, Reveal }
        CrossingState returningHome;
        float crossingStart;
        bool HarborKeys(Keyboard kb,bool escape)
        {
            bool key=kb?.kKey.wasPressedThisFrame==true;
            if(piloting){PilotKeys(kb,escape||key);return true;}
            if(ledgerOpen)
            {
                if(key||escape||local.Health.IsDead||panel||stage!=null)CloseLedger();
                return true;
            }
            return HarborGesture(key,kb?.kKey.isPressed==true,kb?.kKey.wasReleasedThisFrame==true,
                escape || kb==null || !Application.isFocused,Time.unscaledTime);
        }

        bool HarborGesture(bool pressed,bool held,bool released,bool cancel,float now)
        {
            var berth=OwnBerth;
            float elapsed=now-crossingStart;
            if(berth==null || panel || stage!=null || local.Health.IsDead || local.Inventory.IsOpen ||
                local.Motor.MenuOpen || local.Inventory.MenuOpen || !local.Motor.enabled)
            {
                returningHome=CrossingState.Idle;
                return false;
            }
            // Wait for both the host's acknowledgment and the arriving character pose.
            // A refused or lost request must never strand a player behind the fade.
            if(returningHome==CrossingState.Waiting)
            {
                if((berth.dock==berth.id && OnShore(berth,local.Body.position)) || elapsed>=2.5f)
                {
                    returningHome=CrossingState.Reveal;
                    crossingStart=now;
                    if(berth.dock==0 && Time.time>=noticeUntil)HarborNotice("Couldn’t return. Hold K on your boat to try again.");
                }
                return true;
            }
            if(returningHome==CrossingState.Reveal)
            {
                if(elapsed<ReturnFade)return true;
                returningHome=CrossingState.Idle;
            }
            if(cancel)
            {
                returningHome=CrossingState.Idle;
                return false;
            }
            if(returningHome==CrossingState.Idle)
            {
                if(!pressed)return false;
                if(berth.dock!=0)
                {
                    OpenChapter(InsideHome(berth,local.Body.position)?HousePage:
                        Race && berth.dock!=MyBerth?0:chapter);
                    return true;
                }
                returningHome=CrossingState.Holding;
                crossingStart=now;
                elapsed=0;
            }
            if(berth.dock!=0 || (!held && !released))
            {
                returningHome=CrossingState.Idle;
                return false;
            }
            if(elapsed>=ReturnHold)
            {
                returningHome=CrossingState.Idle;
                if(!OnOwnBoat)HarborNotice("Board your own boat to return to harbor.");
                else if(local.Profile.Boat.Bell.Out && !local.Profile.Boat.Bell.Wreck)
                    HarborNotice("Raise the diving bell before returning to harbor.");
                else
                {
                    crossingStart=now;
                    returningHome=CrossingState.Waiting;
                    noticeUntil=0;
                    Order(0,berth.id);
                }
            }
            else if(released)
            {
                returningHome=CrossingState.Idle;
                if(elapsed<MenuTap)OpenChapter(chapter);
            }
            return true;
        }

        void DrawPassage()
        {
            if(returningHome==CrossingState.Idle || Event.current.type!=EventType.Repaint)return;
            float elapsed=Time.unscaledTime-crossingStart;
            int depth=GUI.depth;
            GUI.depth=-10000;
            float width=Mathf.Min(280,Screen.width*.46f);
            float x=(Screen.width-width)*.5f,y=Screen.height*.62f;
            bool holding=returningHome==CrossingState.Holding;
            bool ready=OnOwnBoat && (!local.Profile.Boat.Bell.Out || local.Profile.Boat.Bell.Wreck);
            float fade=holding ? (ready ? (elapsed-ReturnHold+ReturnFade)/ReturnFade : 0) :
                returningHome==CrossingState.Waiting ? 1 : 1-elapsed/ReturnFade;
            if(fade>0)VoyageOverlay.Fill(new Rect(0,0,Screen.width,Screen.height),
                new Color(.018f,.056f,.092f,Mathf.SmoothStep(0,1,fade)));
            if(holding && elapsed>.1f)
            {
                InteractionText.Draw(new Rect(x-64,y-38,width+128,31),!OnOwnBoat?"Board your boat to return":
                    !ready?"Raise the diving bell":"Hold [K] to return home");
                VoyageOverlay.Fill(new Rect(x,y,width,7),new Color(.03f,.09f,.14f,.88f),3);
                if(ready)VoyageOverlay.Fill(new Rect(x,y,width*Mathf.Clamp01(elapsed/ReturnHold),7),VoyageOverlay.Rim,3);
            }
            else if(returningHome==CrossingState.Waiting)
                InteractionText.Draw(new Rect(x,Screen.height*.5f-18,width,36),"Returning to harbor…");
            GUI.depth=depth;
        }
        void ShowLedger()
        {
            if(ledger==null)
            {
                if(!LanternWatchMenu.Create(gameObject.scene,"Haven/Log",97,true,out ledger))return;
                rows=ledger.Q("entries");
                collectionTools=ledger.Q("collection-tools");
                ledger.Q<Button>("desk-fish").clicked+=()=>OpenChapter(1);
                ledger.Q<Button>("desk-plans").clicked+=()=>OpenChapter(HousePage);
                ledger.Q<Button>("house-start").clicked+=()=>OpenChapter(HousePage);
                ledger.Q<Button>("house-fish").clicked+=()=>OpenChapter(1);
                ledger.Q<Button>("house-decor").clicked+=()=>OpenChapter(0);
                ledger.Q<Button>("house-ships").clicked+=()=>OpenChapter(2);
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
                    ledger.Q("harbor-tabs").Add(tab);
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
            ledgerOpen=false;
            if(chapter<0)chapter=0;
            houseFromDesk=showFeedback=false;
            houseTier=reviewTier=viewTank=listPage=listingGroup=0;
            ledger.style.display=DisplayStyle.None;
            if(panel)return;
            local.Inventory.MenuOpen=false;
            local.Motor.SetMenuOpen(false);
            local.Interaction.enabled=true;
        }
        string PierAction(Berth b)=>Race && b.dock!=b.id?"Return to your pier":b.shipDock==0?"Join Crew":b.shipDock!=b.dock?"Go to Crew Pier":"Set Sail";
        bool OnOwnBoat=>local.Motor.Aboard && !local.Motor.VisitingDeck;
        void Travel()
        {
            var b=OwnBerth;
            if(b==null)return;
            if(b.dock!=0 && AtPier(b,local))Order(1);
            else if(OnOwnBoat)Order(0,b.id);
        }
        void Order(int code,int arg=0,int tank=0,int revision=0,string specimen=null)
        {
            var input=new CoopInput{type="harbor",slot=code,specimen=arg,aquarium=tank,revision=revision,identity=specimen};
            if(!school.Replica && peers.TryGetValue(MyBerth,out var peer))HarborOrder(MyBerth,peer,input);
            else Send(input);
            if(code is 0 or 1 or 8 or 9 or 11 or 14 && ledgerOpen)CloseLedger();
            nextRefresh=Time.time+.27f;
        }
        bool CanAddFish(HarborLog home)=>home.tank.Count<home.capacity;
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
            int point=HarborPoint(own,local.Body.position);
            var boarding=AtPier(own,local)?PierAction(own):null;
            local.Interaction.PierAction=boarding??(point==-1?DeskAction(own.book):
                point==-2?"Fish collection · All tanks":
                point>0?"Fish collection · "+own.book.Plan.tanks[point-1].name+" aquarium":null);
            HarborArt();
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
            DisplayHelm();
            if(Time.time<nextRefresh)return;
            nextRefresh=Time.time+.75f;
            if(ledgerOpen && displayedState!=LedgerState() && Mouse.current?.leftButton.isPressed!=true)FillLedger();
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
            if(b.cup>=0 && waypoint==null)waypoint=$"Harbor Cup    {races[b.cup]}    {b.points}    {b.remaining/60}:{b.remaining%60:00}";
        }
        void DrawHarbor()
        {
            if(ledgerOpen || local.Motor.MenuOpen || local.Inventory.IsOpen || piloting || OwnBerth==null)return;
            bool shore=OwnBerth.dock!=0;
            var line=FocusedExhibit(local.Motor.View) ?? (Time.time<noticeUntil?telegram:shore || local.Profile.Learning?null:waypoint);
            if(line!=null)InteractionText.Draw(new Rect(16,Screen.height*.29f,Screen.width-32,28),line,true);
            var hint=InsideHome(OwnBerth,local.Body.position) ?
                "[K] Harbor · Desk left of entrance" : shore ? local.Interaction.PierAction!=null?"[K] Saltglass Harbor":"[K] Harbor · Walk to the pier" :
                OnOwnBoat?"[K] Menu  ·  Hold [K] to return home":"[K] Harbor menu";
            if(Race && shore && berths.Count>1 && berths.TryGetValue(OwnBerth.dock,out var island))
            {
                if(island.id!=MyBerth)hint=$"[K] Visiting {island.name}  ·  Go home";
                else if(Mathf.Abs(island.Local(local.Body.position).z-Crossing)<2.1f)hint="[K] Harbor  ·  Cross a bridge to visit";
            }
            InteractionText.Draw(new Rect(16,Screen.height-94,380,26),hint,true);
        }
        // Keep focused buttons and scroll position stable between network updates.
        int LedgerState()
        {
            var state=new HashCode();
            state.Add(HashCode.Combine(chapter,listingGroup,collectionPage,viewTank,listPage));
            state.Add(OwnBerth!=null && OnShore(OwnBerth,local.Body.position));
            state.Add(OwnBerth?.book.Tier??0);
            state.Add(InsideHome(OwnBerth,local.Body.position));
            state.Add(OwnBerth?.book.kept.Count??0);
            state.Add(local.Profile.Journal.Count);
            state.Add(OnOwnBoat);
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
                if(chapter==6)state.Add(HashCode.Combine(b.cup,b.points,b.remaining,h.weekWins));
                if(b.id!=MyBerth)continue;
                state.Add(HashCode.Combine(b.known,h.news,h.morphs,h.events,h.crowns,h.perfect,h.pages,h.openings));
                state.Add(HashCode.Combine(b.active,b.node,b.eligible,b.atSea,b.front,b.progress,b.trial,b.trialTime));
                if(chapter==3)state.Add(waypoint);
            }
            return state.ToHashCode();
        }
        void FillDesk(HarborLog home)
        {
            var plan=home.Plan;
            var next=HousePlan.Get(home.Tier+1);
            ledger.Q("desk-aquarium").style.backgroundImage=Resources.Load<Texture2D>("Haven/CollectionView");
            ledger.Q("desk-house").style.backgroundImage=Resources.Load<Texture2D>((next??plan).Preview);
            ledger.Q<Label>("desk-add").text=CanAddFish(home)?"Add fish":"Manage fish";
            ledger.Q<Label>("desk-count").text=$"{home.kept.Count} kept    ·    {home.tank.Count} / {home.capacity} on display";
            ledger.Q<Label>("desk-upgrade").text=next==null?"House details":"Upgrade house";
            ledger.Q<Label>("desk-price").text=next!=null?$"{next.name}    ·    ${next.price:N0}":
                home.Tier>=4?"Fully upgraded":"Plans unavailable";
        }
        void BrowseHouse(int tier)
        {
            showFeedback=false;
            reviewTier=0;
            houseTier=Mathf.Clamp(tier,1,4);
            FillLedger();
        }
        bool CanBuyHouse(HarborLog home,HousePlan plan)=>plan!=null && plan.tier==home.Tier+1 &&
            InsideHome(OwnBerth,local.Body.position) && local.Profile.Balance>=plan.price;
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
            ledger.Q<Label>("equipped").text="Your house    ·    "+home.Plan.name;
            ledger.Q<Label>("product").text=plan?.name??"Plans unavailable";
            Pager(houseTier-1,4);
            string detail="",action="Unavailable",note="This house preview is unavailable.";
            if(plan!=null)
            {
                int count=plan.tanks.Length;
                int gain=plan.Capacity-home.capacity;
                detail=$"{count} {(count==1?"tank":"tanks")}    ·    Room for {plan.Capacity} fish";
                detail+=gain>0?$"\n{gain} more fish than your current house":$"\nMain tank width    {plan.tanks[0].Size.x:0.#} m";
                action=current?(home.Tier==4?"Fully upgraded":"Current house"):houseTier<home.Tier?"Owned":
                    locked?$"Locked    ${plan.price:N0}":confirm?$"Confirm    ${plan.price:N0}":$"Upgrade    ${plan.price:N0}";
                note=current && Time.time<noticeUntil && !InsideHome(OwnBerth,local.Body.position)?telegram:
                    current && home.Tier==4?"Your house is fully upgraded.":
                    houseTier<=home.Tier?"Select Next to see the next house.":
                    locked?$"Upgrade to {HousePlan.Get(houseTier-1)?.name} first.":
                    !InsideHome(OwnBerth,local.Body.position)?"Go inside your own house to upgrade.":
                    cash<plan.price?$"You need ${plan.price-cash:N0} more.":
                    confirm?$"You’ll have ${cash-plan.price:N0} left. Your fish and trophies move with you.":
                    "Your fish and trophies move with you.";
            }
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
            var b=OwnBerth;
            if(b==null)return;
            var h=b.book;
            var title=ledger.Q<Label>("section-title");
            string heading=(chapter==HousePage?"House upgrades":chapter==DeskPage?"Harbor desk":chapters[chapter]).ToUpperInvariant();
            int split=heading.IndexOf(' ')+1;
            title.text=heading.Substring(0,split)+"<color=#FFC375>"+heading.Substring(split)+"</color>";
            title.EnableInClassList("wide",heading.Length>14);
            ledger.Q<Label>("house-level").text=h.Tier.ToString();
            ledger.Q<Label>("house-money").text=$"${local.Profile.Balance:N0}";
            ledger.Q("house-start").EnableInClassList("active",chapter==HousePage);
            ledger.Q("house-fish").EnableInClassList("active",chapter==1);
            ledger.Q("house-decor").EnableInClassList("active",chapter==0);
            ledger.Q("house-ships").EnableInClassList("active",chapter==2);
            var tabs=ledger.Q("harbor-tabs");
            for(int j=0;j<tabs.childCount;j++)tabs[j].EnableInClassList("active",chapter==j+3);
            var travel=ledger.Q<Button>("travel");
            bool nearPier=AtPier(b,local);
            travel.text=b.dock==0?"Return to Harbor":nearPier?PierAction(b):"Walk to the pier";
            travel.SetEnabled(b.dock!=0?nearPier:OnOwnBoat);
            travel.style.display=houseFromDesk?DisplayStyle.None:DisplayStyle.Flex;
            ledger.Q("house-back").style.display=houseFromDesk && chapter!=DeskPage?DisplayStyle.Flex:DisplayStyle.None;
            ledger.Q("preview").style.display=chapter==HousePage?DisplayStyle.Flex:DisplayStyle.None;
            ledger.Q("desk-sheet").style.display=chapter==DeskPage?DisplayStyle.Flex:DisplayStyle.None;
            ledger.Q("directory").style.display=chapter>=0?DisplayStyle.Flex:DisplayStyle.None;
            rows.Clear();
            collectionTools.Clear();
            if(chapter==DeskPage)
            {
                FillDesk(h);
                Pager(0,1);
                Guide(h.Plan.name+"    ·    Select a picture or choose a section above.");
            }
            else if(chapter==HousePage)FillHouseShop(h);
            else FillListings(b);
            displayedState=LedgerState();
        }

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
                if(chapter==1)collectionPage=group;
                else listingGroup=group;
                FirstListing();
            },(chapter==1?collectionPage:listingGroup)==group);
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
            bool atHome=b.dock==b.id && OnShore(b,local.Body.position);
            bool canManage=atHome || OnOwnBoat;
            int perPage=chapter is 0 or 2?5:4;
            rows.EnableInClassList("compact",perPage==5);
            collectionTools.EnableInClassList("fish-tools",chapter==1);
            int count=0;
            // Count every listing but resolve artwork and create elements only for this page.
            void Line(string title,string note,string button=null,Action click=null,Func<Sprite> portrait=null,
                int model=-1,Action takeBack=null,string house=null,bool enabled=true)
            {
                if(count++/perPage!=listPage)return;
                var row=new VisualElement();row.AddToClassList("line");
                Image image=null;
                if(model>=0)
                {
                    image=new Image{image=Resources.Load<Texture2D>("Haven/Catalog"),
                        uv=new Rect(model%4*.25f,model/4/3f,.25f,1f/3),scaleMode=ScaleMode.StretchToFill};
                }
                else if(house!=null)image=new Image{image=Resources.Load<Texture2D>(house),scaleMode=ScaleMode.ScaleToFit};
                else if(portrait!=null)image=new Image{sprite=portrait(),scaleMode=ScaleMode.ScaleToFit};
                if(image!=null){image.AddToClassList("icon");row.Add(image);}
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
                    var back=new Button(takeBack){text="Take back"};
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
                string note=n switch{0=>"Striped stone tower and copper lantern",1=>"Palms and flowering shrubs",2=>"Warm lights along the pier",3=>"Expand from 6 to 18 fish",4=>"Chart table and a model ship",5=>"Shell crest at the bow",6=>"Ivory yacht",7=>"Square-rigged pirate ship",8=>"Ocean research tender",9=>"Reinforced icebreaker",_=>"Brass exploration submersible"};
                Line(name,note,!owned?$"Buy   ${HarborLog.costs[n]:N0}":n<6?"Built":chosen?"Moored":"Moor",
                    !owned?()=>Order(4,n):n>=6 && !chosen?()=>Order(5,n):null,model:n,
                    enabled:canManage && (n<5 || !Race) && (owned || local.Profile.Balance>=HarborLog.costs[n]));
            }
            switch(chapter)
            {
                case 0:
                    Filter("Decor",0);
                    Filter($"Visit homes ({berths.Count})",1);
                    if(listingGroup==0)
                    {
                        Guide(!canManage?"Go home or board your boat to buy decor.":"Buy a decoration to place it on your island. Each purchase stays with this voyage.");
                        for(int i=0;i<5;i++)if(i!=3 || h.Tier==1)Shop(i);
                        break;
                    }
                    Guide(b.dock==0?"Board your boat to return to harbor.":
                        Race?"Walk across the bridges to visit friends. Only the owner can change a house.":
                        b.shipDock==0?"Your crew is at sea. Walk to the end of the pier to join them.":
                        b.shipDock!=b.dock?"Walk to the end of this pier to travel to your crew’s boat.":
                        "Friends can visit while the host is playing.");
                    foreach(var card in berths.Values.OrderBy(x=>x.seat))
                    {
                        bool here=b.dock==card.id;
                        bool visit=!here && (!Race || card.id==MyBerth) && (b.dock!=0 || OnOwnBoat) && (card.id!=MyBerth || b.dock!=0);
                        Line(card.name+(card.id==MyBerth?"   ·   Your island":""),(Race?$"Level {card.book.Tier}  ·  {card.book.Plan.name}":HarborLog.titles[card.book.title])+$"    /    {card.book.tank.Count} fish    /    {card.book.cups} {(card.book.cups==1?"cup":"cups")}",
                            here?"You’re here":visit?(Race?"Go home":"Visit"):Race?"Via bridge":null,visit?()=>Order(0,card.id):null,house:card.book.Plan.Preview);
                    }
                    break;
                case 1:
                {
                    var plan=h.Plan;
                    int revision=b.tankRevision;
                    if(viewTank>plan.tanks.Length)viewTank=0;
                    int target=viewTank;
                    bool space=h.tank.Count<h.capacity && h.Available(target)>0;
                    var records=local.Profile.Journal.Where(r=>r.caught>0 && r.longest>0).ToList();
                    var displayed=h.tank.Select(e=>e.species).ToHashSet();
                    int slots=target==0?h.capacity:plan.tanks[target-1].slots;
                    int used=target==0?h.tank.Count:h.Count(target);
                    Filter($"Kept ({h.kept.Count})",0);
                    Filter($"Unlocked ({records.Count})",1);
                    Filter($"In tanks ({used}/{slots})",2);
                    Filter("Tagging",3);
                    if(collectionPage!=3)
                    {
                        string filter=target==0?"All tanks":plan.tanks[target-1].name;
                        Tool(filter+(plan.tanks.Length>1?"  ›":""),()=>{
                            viewTank=(target+1)%(plan.tanks.Length+1);
                            FirstListing();
                        },false,plan.tanks.Length>1,"tank-filter");
                        bool pending=h.kept.Count>0 || records.Any(e=>!displayed.Contains(e.speciesId));
                        Tool(space?"Add all":"Full",()=>Order(19,0,target,revision),false,space && pending && canManage,"fill-tanks");
                    }
                    Guide(collectionPage==3?"Look for rare markings on your catches. Equip a fish at sea to tag it.":
                        !canManage?"Go home or board your boat to manage fish.":
                        collectionPage==2?"Take back returns a real catch to your pack. Removed journal fish can be displayed again.":
                        !space?"No space left. Open In tanks to take a fish back.":
                        collectionPage==0?$"You can keep {HarborLog.KeepLimit} catches safe from Sell All. Add all places kept fish first.":
                        "Add all fills empty spaces with kept catches first, then one of each missing species.");
                    var held=bag.SelectedSlot;
                    int slot=bag.SelectedIndex;
                    bool equipped=held?.Item && held.Catches.Count>0;
                    bool tag=b.atSea && !Race;
                    if(equipped && (collectionPage==0 || collectionPage==3 && tag))
                    {
                        string key=SpecimenKey(held);
                        Line(held.Item.DisplayName,$"In hand   ·   {held.HeldCatch.Grade(held.Item)}   ·   {held.HeldLength*100:0} cm",
                            tag?"Tag & release":space?"Add to tank":"Full",tag?()=>Order(8,slot):
                            space && canManage?()=>Order(2,slot,target,revision,key):null,()=>held.Portrait(0,local.Profile));
                    }
                    if(collectionPage==0)
                    {
                        foreach(var entry in h.kept)
                        {
                            var item=Resolve(entry.species);
                            if(!item){Line("Species unavailable","Saved in your collection.");continue;}
                            int id=entry.fish.exhibitId;
                            Line(item.DisplayName,$"{entry.fish.length*100:0} cm   ·   {entry.fish.Grade(item)}   ·   {entry.fish.depth:0.#} m deep",
                                space?"Add to tank":"Take back",!canManage?null:space?()=>Order(17,id,target,revision):()=>Order(20,id,0,revision),
                                ()=>entry.fish.Portrait(item),takeBack:canManage && space?()=>Order(20,id,0,revision):null);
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
                            Line(item.DisplayName,$"Journal display   ·   Best catch {record.longest*100:0} cm",
                                shown?"On display":space?"Add to tank":"Full",!shown && space && canManage?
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
                            Line(bank.name,$"{h.Count(j)} / {bank.slots} fish    ·    Full size up to {(plan.tier==1?(j==1?2.55f:1.84f):bank.Fit):0.00} m",
                                !multi?null:target==0?"View":"All tanks",multi?()=>{viewTank=target==0?number:0;FirstListing();}:null,model:3);
                            foreach(var jar in h.tank.Where(e=>e.aquarium==number))
                            {
                                var item=Resolve(jar.species);
                                if(!item){Line("Unavailable species","Catch safely stored.");continue;}
                                string type=jar.replica?"Journal display":jar.fish.Grade(item);
                                Line(item.DisplayName,$"{jar.fish.length*100:0} cm   ·   {type}   ·   {bank.name}",jar.replica?"Remove":"Take back",
                                    canManage?()=>Order(3,jar.fish.exhibitId,0,revision):null,()=>jar.fish.Portrait(item));
                            }
                        }
                        foreach(var jar in h.tank.Where(e=>e.aquarium==0))
                        {
                            var item=Resolve(jar.species);
                            if(item)Line(item.DisplayName,"Saved outside the full tanks","Take back",canManage?()=>Order(3,jar.fish.exhibitId,0,revision):null,()=>item.Icon);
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
                    Filter("Hull paint",1);
                    Filter("Figurehead",2);
                    if(h.vessel>0)Tool("Launch "+HarborLog.fleetNames[h.vessel-1],()=>Order(14),false,!Race && atHome,"gold");
                    Guide(Race?"Shipwright changes are unavailable in Competitive.":
                        !canManage?"Go home or board your boat to use the shipwright.":
                        listingGroup==0?"Moor a collector vessel in the side berth. Launch it from your island.":
                        listingGroup==1?"The captain’s paint applies to work-deck hulls.":"A figurehead decorates the bow of your boat.");
                    if(listingGroup==0)for(int j=6;j<11;j++)Shop(j);
                    else if(listingGroup==2)Shop(5);
                    else
                    {
                        string[] paints={"Original","Lagoon","Vermilion","Midnight","Ivory"};
                        for(int j=0;j<paints.Length;j++)
                        {
                            int n=j;
                            Line(paints[j],"Hull finish",h.paint==j?"Applied":"Paint",h.paint==j?null:()=>Order(6,n),enabled:!Race && canManage);
                        }
                    }
                    break;
                case 3:
                    Guide(Race?"Expeditions are unavailable in Competitive.":$"{h.charts} charts completed    /    {HarborLog.Bits(h.pages)} of 7 fragments    /    {h.openings} chambers opened");
                    if(!b.eligible)Line("The drowned signal","Finish the story or earn the final suit to unlock expeditions.");
                    else if(b.active>0)Line(Ruin(b).title,waypoint??"Swim toward the chest.","Abandon chart",()=>Order(12),enabled:!Race);
                    else Line("Draw a new chart","Recover three caches. Look at each chest from within 2.8 m.","Set course",()=>Order(11),enabled:!Race && canManage);
                    for(int j=0;j<clues.Length;j++)Line($"Transmission 0{j+1}",(h.pages&(1<<j))==0?"No signal":clues[j]);
                    break;
                case 4:
                    Guide(Race?"Guardian trials are unavailable in Competitive.":"Finish a guardian’s relic hunt, then start within 55 m of its lair. Collect five seals in 180 seconds.");
                    for(int j=0;j<7;j++)
                    {
                        int n=j;var hunt=LegendHunt.All[n];
                        bool running=b.trial==j;
                        Line(hunt.name,hunt.Territory+"    ·    "+((h.perfect&(1<<n))!=0?"Flawless":(h.crowns&(1<<n))!=0?"Mastered":hunt.warning),
                            running?$"Stop · {b.trialTime}s":"Begin",()=>Order(running?13:9,n),()=>hunt.Portrait,enabled:!Race);
                    }
                    break;
                case 5:
                    Guide(Race?"Ocean event rewards are unavailable in Competitive.":"Signals change with the weather and time. Complete each call for a bounty and an island trophy.");
                    for(int j=0;j<7;j++)
                    {
                        int n=(j+Math.Max(0,b.front))%7;
                        Line(forecasts[n],tasks[n]+(b.front==n && b.contact!=default?" or reach the signal chest":""),(h.events&(1<<n))!=0?"Completed":n==b.front?$"Live   {b.progress}/{goals[n]}":"Standby");
                    }
                    break;
                case 6:
                    Guide(Race?"The Harbor Cup is unavailable in Competitive.":$"Weekly pick   ·   {races[Week%races.Length]}     /     {h.weekWins} wins this week");
                    if(b.cup>=0)Line(races[b.cup],"Open to everyone aboard when the host started.",$"{b.remaining/60}:{b.remaining%60:00}");
                    foreach(var card in berths.Values.OrderByDescending(x=>x.points))Line(card.name,HarborLog.titles[card.book.title],card.points+" pts");
                    if(b.cup<0)for(int j=0;j<races.Length;j++){int n=j;Line(races[j],j==6?"30 minutes":"10 minutes",MyBerth==1?"Start":"Host only",MyBerth==1?()=>Order(10,n):null,enabled:!Race);}
                    break;
                case 7:
                    Guide("Choose a title to wear on your island and in the Harbor Cup.");
                    for(int j=0;j<HarborLog.titles.Length;j++)
                    {
                        int n=j,goal=h.Need(j,b.catalog),score=h.Progress(j,b.known,b.catalog);
                        Line(HarborLog.titles[j],titleTasks[j],j==h.title?"Equipped":score>=goal?"Equip":$"{score} / {goal}",score>=goal && n!=h.title?()=>Order(7,n):null);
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

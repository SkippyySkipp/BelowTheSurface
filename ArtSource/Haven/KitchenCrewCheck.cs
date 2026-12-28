#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Player;

// Run with -vault -kitchenStudy in the disposable editor copy only.
public partial class HousingCheck
{
    IEnumerator KitchenStudy()
    {
        if(Application.companyName!="UnchartedIsolatedQA" || DiveDisplay.SaveSlot>=-999999)
            throw new InvalidOperationException("Isolated kitchen fixture only");
        p.GuideRequest(FishingProfile.Lesson.Skip);
        Move(new Vector3(3.61f,book.Plan.floor,-3));
        // Don't straddle a real buyer change in the live countdown assertion.
        // Expiry of the actual order is checked separately below.
        while(DateTimeOffset.UtcNow.ToUnixTimeSeconds()%600>590)yield return null;

        var players=(IDictionary)Get(session,"peers");
        var cards=(IDictionary)Get(session,"berths");
        if(players.Contains(2) || cards.Contains(2))throw new InvalidOperationException("Free crew seat required");
        var first=Get(session,"local");
        int originalId=(int)Get(session,"myId");
        var mate=Activator.CreateInstance(peer.GetType(),true);
        var second=Call(session,"SpawnDiver",1,true);
        var gp=(FishingProfile)Get(second,"<Profile>k__BackingField");
        var guest=gp.GetComponent<BoatTestPlayer>();
        var guestBag=gp.GetComponent<PlayerInventory>();
        var station=Get(mate,"Harbor");
        var card=(CoopSession.Berth)Get(station,"card");
        var hostKitchen=book.Kitchen;
        VisualElement panel=null;
        bool visiting=false;
        // Switch only the local viewer and input route. Both real peer profiles
        // remain registered on the same authority. No network transport needed.
        void View(bool other)
        {
            visiting=other;
            Set(session,"local",other?second:first);
            Set(session,"myId",other?2:originalId);
        }
        GalleyLog Current()=>visiting?gp.Harbor.Kitchen:hostKitchen;
        PlayerInventory Pack()=>visiting?guestBag:bag;
        void Order(int code,int index=0,int choice=0,string key=null,int revision=-1)
        {
            Set(visiting?station:m,"orderAt",0f);
            Call(session,"Order",code,index,choice,revision<0?Current().revision:revision,key);
        }
        void Store(string key)
        {
            var slots=Pack().Slots.ToList();
            int slot=slots.FindIndex(s=>s.Catches.Any(c=>c.specimenId==key));
            if(slot<0)throw new InvalidOperationException("Missing kitchen test ingredient");
            Order(56,slot,slots[slot].Catches.ToList().FindIndex(c=>c.specimenId==key),key);
        }
        FishCatch Chill(int type)
        {
            var fish=new FishCatch(species[type],visiting?.48f:.51f,8);
            int n=Current().Cold.Count;
            if(!Pack().RecoverFish(species[type],fish))throw new InvalidOperationException("No test pack space");
            Store(fish.specimenId);
            Check(Current().Cold.Count==n+1 && Current().Cold[n].fish.specimenId==fish.specimenId &&
                !Pack().Slots.Any(s=>s.Catches.Any(c=>c.specimenId==fish.specimenId)),
                "kitchen exact chill "+(visiting?"crew":"captain")+" shelf "+(n+1));
            return fish;
        }
        string PairKey(GalleyLog k)=>k.Cold[0].fish.specimenId+"|"+k.Cold[1].fish.specimenId;
        Button Control(string text)=>panel.Query<Button>().ToList().First(x=>x.text==text);
        Label Ticket()=>panel.Query<Label>().ToList().First(x=>x.text.StartsWith("Ticket changes in "));
        void Show(int group)
        {
            Set(session,"listingGroup",group);
            Call(session,"FirstListing");
        }
        void CheckSaved(FishingProfile who,GalleyLog live)
        {
            var data=JsonUtility.FromJson(PlayerPrefs.GetString((string)Get(who,"saveKey")),Get(who,"data").GetType());
            var cold=((HarborLog)Get(data,"harbor")).Kitchen;
            Check((long)Get(data,"balance")==who.Balance && cold.lastOrder==live.lastOrder && cold.deliveries==1 &&
                cold.Cold.Select(x=>x.fish.specimenId).SequenceEqual(live.Cold.Select(x=>x.fish.specimenId)),
                "kitchen saved delivery, full balance and remaining shelf order for "+(who==p?"captain":"crew"));
        }
        int Review(CoopSession.Berth cook)
        {
            var k=Current();
            var a=k.Cold[0];var c=k.Cold[1];
            var bid=new Buyer(cook.book,cook.marketWindow);
            long basePay=a.fish.SalePrice+(long)c.fish.SalePrice;
            int price=(int)(basePay*115/100+24);
            long market=basePay+bid.Value(a.species,a.fish.SalePrice)+bid.Value(c.species,c.fish.SalePrice);
            int revision=k.revision;
            Show(4);
            var button=Control("Deliver");
            Check(button.enabledInHierarchy && Ticket().text.Contains("Chilled 4 / 4"),"kitchen counter enabled inside shared lodge");
            Submit(button);
            var row=Control("Confirm").parent;
            string copy=row.Q<Label>(className:"detail").text;
            Check(copy.Contains($"Kitchen ${price:N0}") && copy.Contains($"Market now ~${market:N0}") &&
                copy.Contains("2 left") && k.revision==revision && k.Cold.Count==4,
                "kitchen price, live market comparison and remaining stock before confirmation");
            return price;
        }
        long start=p.Balance;
        int originalQuota=p.Bid.remaining;
        try
        {
            gp.Load("cook-qa-"+Guid.NewGuid().ToString("N"));
            gp.GuideRequest(FishingProfile.Lesson.Skip);
            Set(mate,"Diver",second);Set(mate,"Seat",1);Set(mate,"Id",2);
            players.Add(2,mate);
            Call(session,"ArriveAtHarbor",2,mate);
            Call(session,"OpenChapter",0,0);
            panel=(VisualElement)Get(session,"rows");
            Check(b.planted && b.dock==1 && card.dock==1 && !card.planted && card.book==gp.Harbor,
                "kitchen two cooks, one planted lodge, separate saved profiles");
            var k=gp.Harbor.Kitchen;
            View(true);
            Order(62,1);
            Check(!card.icebox,"kitchen pier cannot operate indoor shelves");
            var cc=guest.GetComponent<CharacterController>();
            void Stand(float x,float z)
            {
                cc.enabled=false;
                guest.transform.position=b.World(new Vector3(x,book.Plan.floor+.09f,z));
                cc.enabled=true;Physics.SyncTransforms();
                guest.SetNetworkState(false,true,0);
            }
            Stand(0,-3);Order(62,1);
            Check(!card.icebox,"kitchen cannot operate from the middle of the lodge");
            Stand(book.Plan.Desk.x,book.Plan.Desk.z+1);
            Order(62,1);
            Check(card.icebox,"kitchen accessible from physical clerk desk");
            Order(68,1);Order(62,1);
            Check(card.locker && !card.icebox,"kitchen locked while fitting a suit at this desk");
            Order(68,0);
            Stand(3.6f,-2.1f);
            long guestStart=gp.Balance;
            for(int j=0;j<4;j++)
            {
                View(false);Chill(j%2);
                View(true);Chill(1-j%2);
            }
            b.marketWindow=p.Bid.window;card.marketWindow=gp.Bid.window;
            Check(card.icebox && b.icebox && card.orderWindow==b.orderWindow && card.orderWindow>0 &&
                Call(session,"GalleyView",b)==card,"kitchen guest sees own working icebox on shared counter");
            var tray1=JsonUtility.FromJson<CoopSession.Berth>(b.Snapshot(false));
            var tray2=JsonUtility.FromJson<CoopSession.Berth>(card.Snapshot(false));
            var art=Get(((IDictionary)Get(session,"homesArt"))[1],"kitchen");
            Transform Stock(CoopSession.Berth view)
            {
                Call(art,"Pose",view,Time.time,1f);
                Call(art,"Stock",view,session);
                var shelf=((Transform[])Get(art,"servings"))[0];
                return shelf.Cast<Transform>().Single(t=>t.gameObject.activeSelf);
            }
            var old=Stock(tray1);
            var next=Stock(tray2);
            Check(tray1.book.Kitchen.Cold[0].fish.specimenId==tray2.book.Kitchen.Cold[0].fish.specimenId &&
                tray2.book.Kitchen.Cold.All(e=>e.replica && e.fish.SalePrice==0) &&
                !old.gameObject.activeSelf && next!=old && next.gameObject.activeSelf,
                "kitchen public trays with identical revision keys swap actual models without leaking value");
            int before=k.revision;
            Order(57,0,0,hostKitchen.Cold[0].fish.specimenId);
            Order(60,0,card.orderWindow,PairKey(hostKitchen));
            Order(60,0,card.orderWindow-1,PairKey(k));
            Check(k.revision==before && gp.Balance==guestStart && p.Balance==start && hostKitchen.Cold.Count==4,
                "kitchen owner IDs and expired deliveries refused without side effects");
            Review(card);
            Stand(0,-3);
            Call(session,"FillLedger");
            Check(!panel.Query<Button>().ToList().Any(t=>t.text=="Confirm") && !Control("Deliver").enabledInHierarchy &&
                ((VisualElement)Get(session,"ledger")).Q<Label>("note").text.Contains("Stand by the icebox"),
                "kitchen moving away cancels confirmation and restores location help");
            Stand(3.6f,-2.1f);
            Review(card);
            var stale=Control("Confirm");
            string moved=k.Cold[0].fish.specimenId;
            Order(57,0,0,moved);
            Set(station,"orderAt",0f);Submit(stale);
            Check(k.Cold.Count==3 && k.deliveries==0 && gp.Balance==guestStart && guestBag.FishCount==1,
                "kitchen review reserves nothing and a stale button cannot consume replacements");
            Store(moved);
            var after=k.Cold.Skip(2).Select(x=>x.fish.specimenId).ToArray();
            int price=Review(card);
            Set(station,"orderAt",0f);Submit(Control("Confirm"));
            Check(k.deliveries==1 && gp.Balance==guestStart+price &&
                k.Cold.Select(x=>x.fish.specimenId).SequenceEqual(after) &&
                p.Balance==start && hostKitchen.Cold.Count==4 && gp.Bid.remaining==Buyer.Limit,
                "kitchen guest paid exactly once, no captain stock or market quota consumed");
            if(k.Cold.Count!=2)throw new InvalidOperationException("Guest delivery did not settle");
            Order(60,0,card.orderWindow,PairKey(k));
            Check(k.deliveries==1 && gp.Balance==guestStart+price && k.Cold.Count==2,
                "kitchen second valid pair cannot repeat this ticket");
            CheckSaved(gp,k);
            var visible=JsonUtility.FromJson<CoopSession.Berth>(card.Snapshot(false));
            Stock(visible);
            Check(((Transform[])Get(art,"servings")).Count(t=>t && t.gameObject.activeSelf)==2 &&
                visible.book.Kitchen.Cold.Count==2,"kitchen exactly two visible trays after delivery");
            Order(58,0,2,after[0]);
            Order(59,0,2);
            Check(card.simmering && k.pan==2 && k.meal==0 && k.Cold.Single().fish.specimenId==after[1] &&
                !b.simmering && hostKitchen.pan==0,"kitchen guest pan and simmer lock independent of captain");
            View(false);
            Check(Call(session,"GalleyView",b)==b && Stock(b)!=next,"kitchen captain view preserves own four shelves");
        }
        finally
        {
            View(false);
            players.Remove(2);cards.Remove(2);
            guest.gameObject.SetActive(false);
            Destroy(guest.gameObject);
        }
        // Capture the settled owner view after destroying the temporary
        // second player. A clock tick alone doesn't guarantee a rendered frame.
        Show(4);
        yield return null;
        BeginUI((VisualElement)Get(session,"ledger"));
        for(int i=0;i<12;i++)yield return null;
        EndUI("KitchenBoard");
        int captainPrice=Review(b);
        var timer=Ticket();var confirm=Control("Confirm");
        string shown=timer.text;
        float end=Time.realtimeSinceStartup+4;
        while(shown==timer.text && Time.realtimeSinceStartup<end)yield return null;
        Check(timer.text!=shown && Ticket()==timer && Control("Confirm")==confirm,
            "kitchen live countdown keeps confirm button mounted");
        for(int i=0;i<12;i++)yield return null;
        var cancel=Control("Cancel");
        var copy=confirm.parent.Q<Label>(className:"detail");
        Check(copy.worldBound.width>0 && copy.worldBound.xMax<=cancel.worldBound.xMin+1 &&
            cancel.worldBound.xMax<=confirm.worldBound.xMin+1 && confirm.worldBound.xMax<=panel.worldBound.xMax+1,
            "kitchen review details and both actions fit the counter row");
        EndUI("KitchenReview");
        Set(m,"orderAt",0f);Submit(Control("Confirm"));
        Show(4);
        Check(hostKitchen.deliveries==1 && hostKitchen.Cold.Count==2 && p.Balance==start+captainPrice &&
            Ticket().text.Contains("Chilled 2 / 4") && p.Bid.remaining==originalQuota,
            "kitchen captain paid independently in same ticket, exact post-delivery stock");
        CheckSaved(p,hostKitchen);
        Call(session,"CloseLedger");
        var held=hostKitchen.Cold[0];
        var kind=species.First(s=>s.ItemId==held.species);
        Check(p.Boat.Store(p.Cargo,kind,held.fish),"kitchen simulate duplicate in vacuum hold");
        int revision=hostKitchen.revision;
        Order(57,0,0,held.fish.specimenId);
        Order(58,0,1,held.fish.specimenId);
        Check(hostKitchen.revision==revision && hostKitchen.Cold.Count==2 && p.Quote(-1,-1).invalid,
            "kitchen and market both quarantine duplicate specimen identity");
        p.Cargo.contents.RemoveAt(p.Cargo.contents.Count-1);p.Cargo.revision++;
        var saved=new HarborLog{lastBuyer=b.marketWindow,fulfilled=3};
        Check(new Buyer(saved,b.marketWindow-1).remaining==0 && new Buyer(saved,b.marketWindow).remaining==1 &&
            new Buyer(saved,b.marketWindow+1).remaining==Buyer.Limit,"kitchen buyer allowance cannot reopen on clock rollback");

        Order(57,0,0,held.fish.specimenId);
        var bulk=p.Quote(-1,-1);
        Store(held.fish.specimenId);
        Check(bulk.ticket!=null && p.Quote(-1,-1).ticket==null && hostKitchen.Cold.Count==2,
            "kitchen chilling removes fish from market basket");
        Move(new Vector3(0,.19f,-17.51f));Set(m,"orderAt",0f);Act(1);
        var stationPoint=p.StationPoint(FishingProfile.Station.Market);
        motor.SetNetworkState(false,true,0);
        motor.AcceptReplicaPose(stationPoint+p.Boat.transform.forward*.647f,Vector3.zero,0,p.Boat.GetComponent<Rigidbody>());
        motor.View.LookAt(stationPoint);
        Check(b.dock==0 && p.Near(FishingProfile.Station.Market) && p.SettleQuote(-1,-1,bulk.ticket)==0 &&
            hostKitchen.Cold.Count==2,"kitchen stale market offer cannot sell chilled stock on deck");
        var buyer=p.Bid;
        var requested=species.First(s=>s.ItemId==buyer.Species);
        var legacy=new FishCatch(requested,.47f,7){specimenId="",iced=true};
        Check(p.Boat.Store(p.Cargo,requested,legacy),"kitchen pre-ID vacuum catch in market");
        var earlier=p.Quote(FishingProfile.HoldSlot,0);
        p.Cargo.contents.RemoveAt(0);
        legacy.length=.49f;
        Check(p.Boat.Store(p.Cargo,requested,legacy),"kitchen replace old vacuum catch at equal price");
        var later=p.Quote(FishingProfile.HoldSlot,0);
        int amount=p.Boat.ChilledValue(legacy.SalePrice)+buyer.Value(requested.ItemId,legacy.SalePrice);
        long money=p.Balance;
        Check(earlier.Total(p.Boat.ChillLevel)==amount && later.Total(p.Boat.ChillLevel)==amount &&
            earlier.ticket!=later.ticket && p.SettleQuote(FishingProfile.HoldSlot,0,earlier.ticket)==0 &&
            p.Balance==money && p.Bid.remaining==buyer.remaining && p.Cargo.contents.Single().fish.length==.49f,
            "kitchen equal-price replacement invalidates pre-ID single sale without consuming quota");
        Check(p.SettleQuote(FishingProfile.HoldSlot,0,later.ticket)==amount && p.Balance==money+amount &&
            p.Bid.remaining==buyer.remaining-1 && p.Cargo.contents.Count==0 && hostKitchen.Cold.Count==2,
            "kitchen fresh vacuum quote pays once, only market sale uses buyer quota");
    }
}
#endif

using System;
using System.Collections.Generic;
using BelowTheSurface.Boats;
using BelowTheSurface.Inventory;
using UnityEngine;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        enum PaintPage { Cases, Locker, Rates, Wallet, Stock }
        PaintPage paintPage;
        ShipwrightStudio paintStudio;
        int proofId=1,proofTier,proofSide,paintPending,paintRevision,paintResult;
        ulong paintOwner;
        float paintSync;
        bool proofDetail;
        string paintMessage;
        bool InShipwright=>chapter==2 && listingGroup==1;
        int trialLight;
        float trialAt,trialTime,trialFrame;
        bool holdTrial;
        static readonly string[] TrialWeather={"Daylight","Lanterns","Squall"};
        void ShipTrial(bool open)
        {
            if(open)
            {
                trialLight=1;proofDetail=false;
                holdTrial=PlayerPrefs.GetInt("BTS.Steady")!=0;
                trialAt=trialFrame=Time.unscaledTime;trialTime=0;
            }
            else {trialLight=0;paintStudio?.EndTrial();}
            RedrawPaint();
        }
        void FrameTrial()
        {
            if(trialLight==0 || paintStudio==null || !ledgerOpen || !InShipwright ||
               readingBook || observing>=0 || holdTrial || Time.unscaledTime<trialFrame)return;
            float now=Time.unscaledTime;
            trialTime+=Mathf.Min(.12f,now-trialAt);
            trialAt=now;trialFrame=now+1f/30;
            paintStudio.Pose(trialTime);
        }
        void DrawShipTrial(VisualElement root,string hull)
        {
            var body=PaintBox(root,"ink-split");
            var picture=PaintBox(body,"ink-bay");
            var view=paintStudio.Show(local.Profile.Boat,proofId,proofTier,proofSide,false,trialLight);
            paintStudio.Pose(trialTime);
            var photo=new Image{image=view,scaleMode=ScaleMode.ScaleToFit};
            photo.AddToClassList("ink-image");picture.Add(photo);
            var actions=PaintBox(body,"ink-choice");
            actions.AddToClassList("ink-trial-choices");
            PaintCopy(actions,FleetPaint.Label(proofId),"ink-title");
            PaintCopy(actions,$"#{proofId:0000}   /   "+TrialWeather[trialLight-1],"ink-caption");
            var sky=PaintBox(actions,"ink-row");
            PaintKey(sky,"Light",()=>{trialLight=trialLight%3+1;RedrawPaint();});
            PaintKey(sky,holdTrial?"Play":"Pause",()=>{holdTrial=!holdTrial;trialAt=Time.unscaledTime;RedrawPaint();});
            PaintKey(sky,"Turn",()=>{proofSide=(proofSide+1)%8;RedrawPaint();});
            var deck=PaintBox(actions,"ink-row");
            void NextBoat(int step)
            {
                int count=BoatPrefab.HullCount+5;
                proofTier=1+(proofTier-1+step+count)%count;
                RedrawPaint();
            }
            PaintKey(deck,"‹",()=>NextBoat(-1),true,"ink-step");
            PaintCopy(deck,hull,"ink-boat");
            PaintKey(deck,"›",()=>NextBoat(1),true,"ink-step");
            var ink=PaintBox(actions,"ink-row");
            PaintKey(ink,"Previous",()=>BrowsePaint(-1));
            PaintKey(ink,"Next finish",()=>BrowsePaint(1));
            PaintKey(actions,"Back to finishes",()=>ShipTrial(false),true,"ink-wear");
        }
        void TickShipwright()
        {
            FrameTrial();
            if(Time.unscaledTime<paintSync)return;
            paintSync=Time.unscaledTime+(ledgerOpen && InShipwright?.15f:1f);
            ulong owner=FleetPaint.Account;
            KeelInventory.Tick(owner);
            FleetPaint.Refresh();
            if(owner!=paintOwner){paintOwner=owner;CloseShipwright();proofId=1;paintResult=0;}
            if(FleetPaint.Collected>0 && !ledgerOpen && Time.time>=noticeUntil && OwnBerth!=null)
                HarborNotice("+"+FleetPaint.TakeNotification()+" Keelmark   /   K → Shipwright → Paint shop");
            if(paintRevision!=KeelInventory.Revision)
            {
                paintRevision=KeelInventory.Revision;
                if(KeelInventory.LastReward!=paintResult)
                {
                    paintResult=KeelInventory.LastReward;
                    if(FleetPaint.Valid(paintResult))
                    {
                        proofId=paintResult;paintPending=0;paintPage=PaintPage.Locker;
                        paintMessage="Steam delivery    /    "+FleetPaint.Cases[FleetPaint.Chest(proofId)];
                    }
                }
            }
        }
        void CloseShipwright()
        {
            trialLight=0;
            paintStudio?.Dispose();paintStudio=null;paintPending=proofTier=proofSide=0;
            paintPage=PaintPage.Cases;proofDetail=false;paintMessage=null;
        }
        void RedrawPaint(string message=null)
        {
            paintPending=0;paintMessage=message;
            if(ledgerOpen && InShipwright)FirstListing();
        }
        void PaintTab(PaintPage tab)
        {
            trialLight=0;paintStudio?.EndTrial();
            paintPage=tab;
            if(tab==PaintPage.Locker && !FleetPaint.Own(proofId))
            {
                int chosen=FleetPaint.Equipped;
                if(chosen==0)for(int id=1;id<=FleetPaint.Count;id++)if(FleetPaint.Own(id)){chosen=id;break;}
                if(chosen!=0)proofId=chosen;
            }
            RedrawPaint();
        }
        void BrowsePaint(int delta)
        {
            if(paintPage==PaintPage.Locker)
            {
                for(int i=1;i<=1000;i++)
                {
                    int next=(proofId-1+i*delta+1000)%1000+1;
                    if(FleetPaint.Own(next)){proofId=next;break;}
                }
            }
            else
            {
                int start=FleetPaint.Chest(proofId)*100;
                proofId=start+(proofId-start-1+delta+100)%100+1;
            }
            RedrawPaint();
        }
        void ConfirmPaint(int action,Action work)
        {
            if(paintPending!=action)
            {
                paintPending=action;
                paintMessage="Review the cost and confirm, or cancel.";
                FillLedger();return;
            }
            paintPending=0;
            if(paintOwner!=FleetPaint.Account){RedrawPaint("Account changed. Reopen the shop.");return;}
            work();
        }
        void RollPaint(int chest,bool paid)
        {
            if(chest!=FleetPaint.Chest(proofId) || FleetPaint.InCase(chest)==100)return;
            if(paid)
            {
                bool accepted=KeelInventory.Open(chest);
                RedrawPaint(accepted?null:KeelInventory.Status);return;
            }
            int id=FleetPaint.Open(chest,out bool spare);
            if(id==0){RedrawPaint(FleetPaint.Receipt);return;}
            proofId=id;proofDetail=false;
            RedrawPaint(spare?"Duplicate    /    Your earned mark was returned":"New finish    /    "+FleetPaint.Label(id));
        }
        static Label PaintCopy(VisualElement root,string text,string style)
        {
            var label=new Label(text){enableRichText=false};
            label.AddToClassList(style);root.Add(label);return label;
        }
        static VisualElement PaintBox(VisualElement root,string style)
        {
            var panel=new VisualElement();panel.AddToClassList(style);root.Add(panel);return panel;
        }
        static Button PaintKey(VisualElement root,string text,Action action,bool enabled=true,string style=null)
        {
            var key=new Button(action){text=text};key.AddToClassList("ink-key");
            if(style!=null)key.AddToClassList(style);
            key.SetEnabled(enabled);root.Add(key);return key;
        }
        void ApplyPaint(Berth b,int id)
        {
            if(b!=OwnBerth || !CanPaint(b) || paintOwner!=FleetPaint.Account)return;
            if(!FleetPaint.Equip(id)){RedrawPaint(FleetPaint.Receipt);return;}
            b.keelDesign=id;
            nextHarbor=0;
            RedrawPaint(id>0?"Equipped across your fleet.":"Restored shipyard finishes.");
        }
        bool CanPaint(Berth b)=>!Race && !school.Replica && b.seat%Seats==0 &&
            (AtHomePier(b,local.Body.position) || OnOwnBoat) && !b.pilot && !local.Health.IsDead;
        void FillShipwright(Berth b,bool canManage)
        {
            FleetPaint.Refresh();
            if(paintStudio==null)
            {
                paintStudio=new ShipwrightStudio();
                if(FleetPaint.Equipped>0)proofId=FleetPaint.Equipped;
                proofTier=local.Profile.Boat?local.Profile.Boat.HullTier:1;
            }
            bool captain=canManage && CanPaint(b);
            int chest=FleetPaint.Chest(proofId);
            collectionTools.style.display=DisplayStyle.Flex;
            Tool("Shipwright",()=>{listingGroup=0;FirstListing();});
            void Nav(string name,PaintPage tab)=>Tool(name,()=>PaintTab(tab),paintPage==tab);
            Nav("Cases",PaintPage.Cases);Nav("My finishes",PaintPage.Locker);Nav("Odds & jobs",PaintPage.Rates);
            Nav("Keelmarks",PaintPage.Wallet);Nav("Standard paint",PaintPage.Stock);
            Pager(0,1);
            var root=PaintBox(rows,"shipwright");
            var header=PaintBox(root,"ink-top");
            PaintCopy(header,trialLight>0?"SALTGLASS   /   SEA TRIAL":"SALTGLASS   /   FLEET FINISHES","ink-label");
            if(trialLight==0 && paintPage is PaintPage.Cases or PaintPage.Locker)
                PaintKey(header,"Sea trial",()=>ShipTrial(true),true,"ink-sea");
            PaintCopy(header,$"EARNED   {FleetPaint.Balance}      /      STEAM   {KeelInventory.Balance}     KEELMARKS","ink-credit");
            string note=paintMessage??(KeelInventory.Configured?KeelInventory.Status:FleetPaint.Receipt);
            if(trialLight>0 && paintPage is PaintPage.Cases or PaintPage.Locker)
            {
                string model=proofTier>BoatPrefab.HullCount?HarborLog.fleetNames[proofTier-BoatPrefab.HullCount-1]:BoatPrefab.HullName(proofTier);
                DrawShipTrial(root,model);
                Guide("Preview only    /    Light changes the weather. Turn shows eight angles.");
                return;
            }
            if(paintPage==PaintPage.Rates)
            {
                var columns=PaintBox(root,"ink-split");
                var a=PaintBox(columns,"ink-list");var c=PaintBox(columns,"ink-list");
                PaintCopy(a,"One mark buys one random finish","ink-title");
                PaintCopy(c,"Earn a Keelmark","ink-title");
                string[] rates={"Deck   ·   40 finishes     /     56% total     /     1.4% each",
                    "Coastal   ·   28     /     28% total     /     1% each",
                    "Deep   ·   20     /     12% total     /     0.6% each",
                    "Abyssal   ·   8     /     3% total     /     0.375% each",
                    "Legendary   ·   4     /     1% total     /     0.25% each"};
                foreach(var rate in rates)PaintCopy(a,rate,"ink-body");
                PaintCopy(c,"5%   /   Early dive, light repair or research","ink-body");
                PaintCopy(c,"12%   /   Dive quest from the 25 m band","ink-body");
                PaintCopy(c,"18%   /   Complete a three-trace charter, open the","ink-body");
                PaintCopy(c,"drowned city or earn a first guardian crest.","ink-body");
                PaintCopy(c,"One chance per qualifying completion.","ink-body");
                PaintCopy(root,"Earned repeats return the mark. Two Steam copies can be recycled into one copy and one Steam mark.","ink-foot");
                note="All ten cases use the same odds. Finishes are cosmetic. Marks never expire.";
            }
            else if(paintPage==PaintPage.Wallet)
            {
                var shelf=PaintBox(root,"ink-packs");
                for(int i=0;i<FleetPaint.Marks.Length;i++)
                {
                    int pack=i,action=20+i;
                    string price=KeelInventory.Price(pack);
                    var bin=PaintBox(shelf,"ink-pack");
                    PaintCopy(bin,FleetPaint.Marks[i].ToString(),"ink-amount");
                    PaintCopy(bin,"Keelmarks","ink-body");
                    PaintCopy(bin,price??"$"+FleetPaint.Dollars[i],"ink-credit");
                    PaintKey(bin,paintPending==action?"Confirm":price==null?"Preview":"Buy",()=>ConfirmPaint(action,()=>{
                        if(!FleetPaint.Available){RedrawPaint(FleetPaint.Receipt);return;}
                        if(price!=KeelInventory.Price(pack)){RedrawPaint("Price changed. Check the new price.");return;}
                        RedrawPaint(KeelInventory.Buy(pack)?null:KeelInventory.Status);
                    }),price!=null && FleetPaint.Available && KeelInventory.Ready && !KeelInventory.Busy,"ink-buy");
                }
                PaintCopy(root,"Each Keelmark opens one random case. No gameplay advantage. Check Odds & jobs before spending.","ink-foot");
                note=paintMessage??(FleetPaint.Available?KeelInventory.Status:FleetPaint.Receipt);
                if(paintPending!=0)PaintKey(root,"Cancel",()=>RedrawPaint());
            }
            else if(paintPage==PaintPage.Stock)
            {
                string[] names={"Original","Lagoon","Vermilion","Midnight","Ivory"};
                var shelf=PaintBox(root,"ink-packs");
                for(int j=0;j<names.Length;j++)
                {
                    int index=j;
                    var bin=PaintBox(shelf,"ink-pack");
                    PaintCopy(bin,names[j],"ink-title");
                    PaintCopy(bin,"Work deck","ink-body");
                    bool active=b.book.paint==index && b.keelDesign==0;
                    PaintKey(bin,active?"Applied":"Apply",()=>{
                        if(b.keelDesign!=0){ApplyPaint(b,0);if(b.keelDesign!=0)return;}
                        Order(6,index);
                    },!active && canManage && !Race && (b.keelDesign==0 || captain));
                }
                PaintCopy(root,"Your original five paint options remain free. These colors apply to work-deck hulls.","ink-foot");
                note="Applying a standard color removes the equipped case finish. Your collection stays intact.";
            }
            else
            {
                bool locker=paintPage==PaintPage.Locker;
                bool owned=FleetPaint.Own(proofId);
                int collected=FleetPaint.InCase(chest);
                var body=PaintBox(root,"ink-split");
                var preview=PaintBox(body,"ink-view");
                var photo=new Image{image=paintStudio.Show(local.Profile.Boat,proofId,proofTier,proofSide,proofDetail),scaleMode=ScaleMode.ScaleToFit};
                photo.AddToClassList("ink-image");preview.Add(photo);
                var under=PaintBox(preview,"ink-row");
                int max=BoatPrefab.HullCount+5;
                string hull=proofTier>BoatPrefab.HullCount?HarborLog.fleetNames[proofTier-BoatPrefab.HullCount-1]:BoatPrefab.HullName(proofTier);
                PaintKey(under,"‹",()=>{proofTier=proofTier==1?max:proofTier-1;proofDetail=false;RedrawPaint();},true,"ink-step");
                PaintCopy(under,hull,"ink-boat");
                PaintKey(under,"›",()=>{proofTier=proofTier%max+1;proofDetail=false;RedrawPaint();},true,"ink-step");
                PaintKey(under,proofDetail?"Hull":"Detail",()=>{proofDetail=!proofDetail;RedrawPaint();});
                PaintKey(under,"Turn",()=>{proofSide=(proofSide+1)%8;proofDetail=false;RedrawPaint();});
                var choices=PaintBox(body,"ink-choice");
                var group=PaintBox(choices,"ink-row");
                if(!locker)PaintKey(group,"‹",()=>{proofId=1+((chest+9)%10)*100+FleetPaint.Plate(proofId);RedrawPaint();},true,"ink-step");
                PaintCopy(group,FleetPaint.Cases[chest]+"   /   "+collected+" of 100","ink-caption");
                if(!locker)PaintKey(group,"›",()=>{proofId=1+((chest+1)%10)*100+FleetPaint.Plate(proofId);RedrawPaint();},true,"ink-step");
                PaintCopy(choices,locker && !owned?"No finishes yet":FleetPaint.Label(proofId),"ink-title");
                PaintCopy(choices,locker && !owned?"Open a case with your first mark.":$"#{proofId:0000}   ·   {FleetPaint.Grades[FleetPaint.Grade(proofId)]}   ·   {FleetPaint.Odds(proofId)} per roll   ·   "+(owned?"Owned":"Preview"),"ink-body");
                var browse=PaintBox(choices,"ink-row");
                PaintKey(browse,"Previous",()=>BrowsePaint(-1),!locker || owned);
                PaintKey(browse,"Next",()=>BrowsePaint(1),!locker || owned);
                if(!locker)PaintKey(browse,"+10",()=>BrowsePaint(10));
                bool equipped=FleetPaint.Equipped==proofId;
                PaintKey(browse,equipped?"Remove":"Equip",()=>ApplyPaint(b,equipped?0:proofId),owned && captain,"ink-wear");
                var actionRow=PaintBox(choices,"ink-row");
                if(locker)
                {
                    if(KeelInventory.CanRecycle(proofId))
                        PaintKey(actionRow,paintPending==3?"Confirm recycling":"Recycle spare  ·  +1",()=>ConfirmPaint(3,()=>{
                            KeelInventory.Recycle(proofId);RedrawPaint();
                        }));
                    else PaintCopy(actionRow,captain?"One finish fits your entire fleet.":"Only the captain can paint a shared hull.","ink-body");
                }
                else
                {
                    bool canRoll=FleetPaint.Available && collected<100 && !KeelInventory.Busy;
                    PaintKey(actionRow,paintPending==1?"Confirm  ·  1 earned":"Roll  ·  1 earned",
                        ()=>ConfirmPaint(1,()=>RollPaint(chest,false)),canRoll && FleetPaint.Balance>0,"ink-open");
                    if(KeelInventory.Configured && paintPending!=1)
                        PaintKey(actionRow,paintPending==2?"Confirm  ·  1 Steam":"Roll  ·  1 Steam",
                            ()=>ConfirmPaint(2,()=>RollPaint(chest,true)),canRoll && KeelInventory.Ready && KeelInventory.Balance>0);
                    else if(paintPending==0)PaintKey(actionRow,"Get marks",()=>PaintTab(PaintPage.Wallet));
                }
                if(paintPending!=0)PaintKey(actionRow,"Cancel",()=>RedrawPaint());
                PaintCopy(root,locker?"Saved independently of your voyage. A new save keeps your finishes.":"One random finish from this case. Previewing a design does not select your reward. See Odds & jobs for all rates.","ink-foot");
            }
            Guide(note);
        }
    }
}

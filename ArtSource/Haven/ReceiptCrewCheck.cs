#if UNITY_EDITOR
using System;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;

public partial class HousingCheck
{
    [Serializable] sealed class ReceiptProfile
    {
        public long balance;
        public string guideWorld;
        public HarborLog harbor=new();
    }

    bool CheckQuayPurchase(FishingProfile captain,FishingProfile shopper, BelowTheSurface.Ocean.FarSound shop,long clock)
    {
        if(!Application.isBatchMode || Application.companyName!="UnchartedIsolatedQA")
            throw new InvalidOperationException("Disposable host only");
        int slot=BelowTheSurface.Player.DiveDisplay.SaveSlot;
        string prefix=BelowTheSurface.Player.DiveDisplay.SlotKey(slot);
        string stem=prefix+".profile."+Guid.NewGuid().ToString("N");
        string hostKey=stem+".captain",guestKey=stem+".buyer";
        var savedHost=Get(captain,"saveKey");
        var savedBuyer=Get(shopper,"saveKey");
        var previous=captain.Harbor.petrel.sound;
        int serial=shop.serial;
        long balance=shopper.Balance;
        try
        {
            Set(captain,"saveKey",hostKey);
            Set(shopper,"saveKey",hostKey);
            captain.Harbor.petrel.sound=shop;
            bool Order()=>shopper.QuaySupplies(shop,true,clock,serial,shop.market,captain);
            Check(!Order() && shop.serial==serial && shop.Stock==2 && shopper.Harbor.haul.Count==0 &&
                shopper.Balance==balance,"conflicting save identity rolls back supply and payment");
            Set(shopper,"saveKey",guestKey);
            if(!Order())return false;
            var captainCopy=JsonUtility.FromJson<ReceiptProfile>(PlayerPrefs.GetString(hostKey));
            var buyerCopy=JsonUtility.FromJson<ReceiptProfile>(PlayerPrefs.GetString(guestKey));
            Check(captainCopy.harbor.petrel.sound.Stock==1 && captainCopy.harbor.petrel.sound.serial==serial+1 &&
                buyerCopy.harbor.haul.Count==1 && buyerCopy.balance==balance-shop.Cost &&
                !Order(),"paired shop record and guest debit persist exactly once");
            VerifyLastSupply(captain,shop,hostKey);
            return true;
        }
        finally
        {
            captain.Harbor.petrel.sound=previous;
            Set(captain,"saveKey",savedHost);
            Set(shopper,"saveKey",savedBuyer);
            PlayerPrefs.DeleteKey(hostKey);
            PlayerPrefs.DeleteKey(guestKey);
            PlayerPrefs.Save();
        }
    }
    void VerifyLastSupply(FishingProfile captain,FarSound shop,string hostKey)
    {
        var buyers=new FishingProfile[2];
        var keys=new string[2];
        string id="last-supply-"+Guid.NewGuid().ToString("N");
        try
        {
            for(int seat=0;seat<2;seat++)
            {
                var diver=Call(session,"SpawnDiver",seat+2,true);
                var profile=buyers[seat]=(FishingProfile)Get(diver,"<Profile>k__BackingField");
                profile.Load(id+seat);keys[seat]=(string)Get(profile,"saveKey");
                profile.SetAdminBalance(10000);profile.Harbor.commissions=1;
                profile.SaveHarbor();
            }
            var desk=JsonUtility.FromJson<FarSound>(JsonUtility.ToJson(shop));
            for(int winner=0;winner<2;winner++)
            {
                long when=(long)(shop.market+winner+1)*FarSound.Period;
                desk.Clock(when);desk.sold=1;
                var a=buyers[winner];var b=buyers[1-winner];
                int qa=desk.serial,market=desk.market,remaining=b.Harbor.haul.Count;
                long first=a.Balance,second=b.Balance;
                bool Order(FishingProfile buyer,int ticket)=>buyer.QuaySupplies(desk,true,when,ticket,market,captain);
                captain.Harbor.petrel.sound=shop;
                Check(!Order(a,qa) && a.Balance==first && desk.Stock==1,"a detached quote cannot bill without saving actual stock");
                captain.Harbor.petrel.sound=desk;
                Check(Order(a,qa) && !Order(b,qa) && !Order(b,desk.serial) && desk.Stock==0 && desk.serial==qa+1 &&
                    a.Balance==first-desk.Cost && b.Balance==second && b.Harbor.haul.Count==remaining,
                    "first valid buyer wins the last unit in arrival order "+winner);
                var record=JsonUtility.FromJson<ReceiptProfile>(PlayerPrefs.GetString(hostKey));
                a.Load(id+winner);b.Load(id+(1-winner));
                desk=record.harbor.petrel.sound;captain.Harbor.petrel.sound=desk;
                Check(desk.Stock==0 && a.Harbor.orderSlip==market && a.Balance==first-desk.Cost && b.Balance==second &&
                    !Order(b,qa) && !Order(a,desk.serial),"both buyer saves and empty rack survive a reconnect "+winner);
                Check(desk.Clock(when+FarSound.Trading) && !desk.Clock(when+1) && !desk.alongside &&
                    !desk.Clock(when-1) && desk.Stock==0,"a departed merchant stays gone on clock rollback "+winner);
            }
            VerifyOuterBanks(buyers[0],id+"0");
        }
        finally
        {
            captain.Harbor.petrel.sound=shop;
            foreach(var guest in buyers)if(guest){guest.gameObject.SetActive(false);Destroy(guest.gameObject);}
            foreach(var key in keys)if(key!=null)PlayerPrefs.DeleteKey(key);
        }
    }
    void VerifyOuterBanks(FishingProfile guest,string name)
    {
        Vector3 hub=new Vector3(525,211,525);
        var site=new FarSound{seed=303,revision=1,railway=hub};
        string closed=JsonUtility.ToJson(site);
        long before=guest.Balance;
        foreach(int stop in new[]{0,1,2})guest.SaltLine(site,stop);
        long start=site.raisedAt;
        Check(start>0 && site.LiftAt(start)==0 && Mathf.Abs(site.LiftAt(start+725)-.5f)<.002f &&
            site.LiftAt(start+1450)==1 && guest.Harbor.railPass==3,"clock and both punches start one shared lift");
        // Simulate power loss after saving the diver but before saving the host chart.
        guest.Load(name);
        site=JsonUtility.FromJson<FarSound>(closed);
        guest.SaltLine(site,0);
        Check(site.lifted && guest.Harbor.railPass==3 && site.revision==2 && guest.Balance==before,
            "re-present a punched register after an interrupted host save");
        guest.SaltLine(site,3);
        guest.Load(name);
        var later=JsonUtility.FromJson<FarSound>(closed);
        guest.SaltLine(later,0);guest.SaltLine(later,3);
        Check(later.lifted && guest.Harbor.railPass==4 && guest.Balance==before+420,
            "a completed ticket can restore the grille without another wage packet");
        object Build(string view,object at)=>Activator.CreateInstance(session.GetType().GetNestedType(view,flags),
            flags,null,new object[]{at,session.transform,true},null);
        bool Clear(Vector3 pt,Vector3 direction,float distance)=>!Physics.SphereCast(pt,.46f,direction,out _,distance,
            BelowTheSurface.Player.BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore);
        foreach(bool legacy in new[]{false,true})
        {
            later.raisedAt=legacy?0:FulmarLine.Clock-3500;
            var joined=JsonUtility.FromJson<FarSound>(JsonUtility.ToJson(later));
            var depot=Build("BrineView",joined);
            try
            {
                Physics.SyncTransforms();
                Check(Clear(hub+new Vector3(0,2.25f,-13),Vector3.forward,29),"late railway collider is clear before first tick "+legacy);
                Call(depot,"Show",JsonUtility.FromJson<FarSound>(closed),3f,0f);
                Physics.SyncTransforms();
                Check(Clear(hub+new Vector3(0,2.25f,16),Vector3.back,29),"delayed closed frame cannot trap the returning diver "+legacy);
            }
            finally{Call(depot,"Remove");}
        }
        var runway=Build("HalcyonView",hub);
        try
        {
            Physics.SyncTransforms();
            var entry=FarSound.MailApproach(FarSound.Mail[0],1,out _);
            var aisle=FarSound.MailApproach(FarSound.Mail[2],3,out _);
            var exit=FarSound.MailApproach(aisle,3,out _);
            Check(entry.z< -7.6f && Mathf.Abs(entry.x)<.6f && exit.x< -2 &&
                Clear(hub+entry,Vector3.forward,aisle.z-entry.z) &&
                Clear(hub+aisle,Vector3.left,3) && Clear(hub+aisle,Vector3.right,3) &&
                FarSound.MailApproach(exit,3,out _)==FarSound.Mail[3],
                "the pinned Halcyon route enters the broken rear and uses both clear side exits");
        }
        finally{Call(runway,"Remove");}
        var rig=Build("KestrelView",hub);
        try
        {
            Physics.SyncTransforms();
            int legs=0,contact=0;
            foreach(var leg in ((Transform)Get(rig,"root")).GetComponentsInChildren<CapsuleCollider>())
            {
                if(leg.name!="Standpipe")continue;
                legs++;
                if(leg.bounds.min.y<=Seafloor.Height(leg.transform.position))contact++;
            }
            Check(legs==4 && contact==4,"Kestrel keeps four solid legs in contact on deep shelves");
        }
        finally{Call(rig,"Remove");}
        var plates=new FarSound{revision=1,scripts=7};
        Check(guest.OrielLock()!=null,"a complete crew transcription does not substitute for guardian clearance");
        guest.Harbor.crowns|=1;
        guest.Harbor.royalCourt=false;
        guest.ReadOriel(plates,5);
        Check(guest.Harbor.litany==0,"an unvisited Siren court still blocks a borrowed set of tablets");
        var oldChart=guest.Expedition;
        oldChart.chartValue=150;oldChart.chartSeed=303;
        guest.SetExpedition(oldChart);guest.SaveHarbor();guest.Load(name);
        guest.ReadOriel(plates,5);
        Check(!guest.Harbor.royalCourt && guest.Harbor.litany==1 && guest.Harbor.rubbings==7,
            "a legacy sealed Siren chart qualifies and saves all three borrowed rubbings");
        oldChart.chartValue=0;oldChart.hoards=1;
        guest.SetExpedition(oldChart);guest.SaveHarbor();guest.Load(name);
        var emptyArchive=new FarSound{revision=1};
        before=guest.Balance;
        guest.ReadOriel(emptyArchive,3);guest.ReadOriel(emptyArchive,4);guest.ReadOriel(emptyArchive,4);
        Check(!guest.Harbor.royalCourt && guest.Harbor.litany==3 && guest.Balance==before+1160,
            "a legacy opened chest and personal copies finish Oriel after reconnect exactly once");
        int Air(Vector3 q,float limit)=>BelowTheSurface.Multiplayer.CoopSession.AirStation(q,14,limit);
        var nearSecond=FarSound.Rest(1)+Vector3.up*21;
        Check(Air(nearSecond,74)==0 && Air(nearSecond,100)==1 && Air(Vector3.zero,400)==-1 &&
            Air(FarSound.Rest(6),400)==5,"low-air guidance respects suit rating, the open mouth and the final turnaround");
    }
    void VerifyPressureArrival()
    {
        var guests=(System.Collections.IDictionary)Get(session,"avatars");
        var seen=(System.Collections.IList)Get(session,"dockWitnesses");
        var school=(FishSchool)Get(session,"school");
        int serial=(int)Get(session,"pressureNumber"),frame=(int)Get(session,"pressureFrame");
        float received=(float)Get(session,"receivedPressure");
        // The integrated suite docks with another crew before this test.
        // Preserve its connection ledger while rehearsing a fresh connection.
        int known=seen.Count;
        var previousGuests=new System.Collections.Hashtable(guests);
        object prior=Get(session,"capsule"),berth=Get(session,"myId"),placed=Get(session,"placedPressureCrew");
        bool replica=school.Replica;
        var remote=Call(session,"SpawnDiver",1,false);
        var guest=((FishingProfile)Get(remote,"<Profile>k__BackingField")).GetComponent<BelowTheSurface.Player.BoatTestPlayer>();
        object Connection()
        {
            var connection=Activator.CreateInstance(session.GetType().GetNestedType("Peer",flags),true);
            Set(connection,"Id",2);Set(Get(connection,"Harbor"),"arrived",true);
            return connection;
        }
        try
        {
            guests.Clear();
            Set(session,"myId",1);Set(session,"capsule",null);
            var arrival=Connection();
            Set(session,"pressureNumber",9);Set(session,"pressureFrame",15);
            string empty=(string)Call(session,"ArrivalCradle",arrival);
            Check(empty!=null && Call(session,"ArrivalCradle",arrival)==null &&
                Call(session,"ArrivalCradle",Connection())!=null,"one empty cradle update for each new and reused berth");
            guests.Add(2,remote);
            Set(session,"pressureNumber",0);Set(session,"pressureFrame",0);
            Set(school,"<Replica>k__BackingField",true);
            void Receive(string data)=>Call(session,"AcceptPressure",data);
            Receive(empty);
            Check(Get(session,"capsule")==null && (int)Get(session,"pressureNumber")==9 &&
                (int)Get(session,"pressureFrame")==16,"a late joiner can quote the current launch revision after docking");
            var sub=Activator.CreateInstance(session.GetType().GetNestedType("Pelican",flags),true);
            Set(sub,"center",motor.transform.position+Vector3.right*230);
            Set(sub,"depth",4f);Set(sub,"owner",2);Set(sub,"pilot",2);Set(sub,"serial",10);
            void Report(int sequence)
            {
                Set(sub,"frame",sequence);Receive(JsonUtility.ToJson(sub));
            }
            Set(sub,"observer",2);Report(25);
            Set(sub,"observer",0);Set(sub,"cycling",3);Report(26);
            Set(sub,"cycling",0);Set(sub,"depth",78f);Report(27);
            Check(Get(session,"capsule")==null && (int)Get(session,"pressureFrame")==16,
                "duplicate seats, foreign hatch rider and unsafe depth cannot advance the frame");
            Set(sub,"depth",4f);Report(18);Call(session,"RenderPressure");
            Check(Shader.GetGlobalVector("_BTS_PelicanAir")==Vector4.zero,"offscreen Pelican cannot leave a water cutout behind");
            Check(guest.Pressurized && guest.RaftSeat && !motor.Pressurized && Get(session,"pressureRoot")==null,
                "a distant guest stays on the Pelican without streaming its shell");
            Set(session,"receivedPressure",Time.unscaledTime-5);
            Call(session,"RenderPressure");
            Check(!guest.Pressurized && !guest.RaftSeat && Get(session,"capsule")==null,
                "lost Pelican signal releases even an offscreen passenger");
            Report(19);Call(session,"RenderPressure");
            Check(guest.Pressurized && guest.RaftSeat,"newer live signal recovers a distant occupant");
            Set(sub,"owner",0);Set(sub,"pilot",0);Set(sub,"serial",11);
            Report(20);Call(session,"RenderPressure");
            Set(sub,"owner",2);Set(sub,"pilot",2);Set(sub,"serial",10);Report(21);
            Check(Get(session,"capsule")==null && !guest.Pressurized && !guest.RaftSeat &&
                (int)Get(session,"pressureNumber")==11,"late pre-dock pose cannot restore a phantom seat");
        }
        finally
        {
            Set(school,"<Replica>k__BackingField",replica);
            Set(session,"pressureNumber",serial);Set(session,"pressureFrame",frame);Set(session,"receivedPressure",received);
            Set(session,"myId",berth);Set(session,"capsule",prior);Set(session,"placedPressureCrew",placed);
            while(seen.Count>known)seen.RemoveAt(seen.Count-1);
            guests.Remove(2);
            foreach(System.Collections.DictionaryEntry pair in previousGuests)guests.Add(pair.Key,pair.Value);
            guest.gameObject.SetActive(false);Destroy(guest.gameObject);
        }
    }
    void VerifyVoyageRecovery()
    {
        string diverId="recovery-qa-"+Guid.NewGuid().ToString("N");
        var diver=Call(session,"SpawnDiver",1,true);
        var profile=(FishingProfile)Get(diver,"<Profile>k__BackingField");
        string key=null;
        int payouts=0;
        void Paid()=>payouts++;
        try
        {
            profile.Load(diverId);
            key=(string)Get(profile,"saveKey");
            profile.AtHarbor=false;
            profile.GuideRequest(FishingProfile.Lesson.Skip);
            profile.SetAdminBalance(10000);
            profile.Sold+=Paid;
            var home=profile.Harbor;
            var board=new FarSound{seed=2071,revision=1,derrick=new Vector3(1,100,1),
                railway=new Vector3(9,100,1),strip=new Vector3(18,100,1)};
            var duty=home.Service;
            var office=home.Office;
            var lab=home.Lab;
            for(int k=0;k<FieldService.Target;k++)duty.Record(0,"Survey",board);
            office.licensed=true;
            home.coil=true;home.sounding=127;
            var part=new RecoveredPart{part=2,grade=100,ticket=71};
            home.haul.Add(part);
            profile.SaveHarbor();

            // Fail before staging and again after staging. No sale callbacks,
            // changed role, rewards or checkpoints may escape either attempt.
            void Interrupt(string label,Func<string> order)
            {
                string file=PlayerPrefs.GetString(key);
                string state=JsonUtility.ToJson(Get(profile,"data"));
                int paid=payouts;
                foreach(bool after in new[]{false,true})
                {
                    profile.VoyageWriteBoundary=staged=>
                    {
                        if(after==staged)throw new PlayerPrefsException("Simulated interruption");
                    };
                    string result;
                    try{result=order();}
                    finally{profile.VoyageWriteBoundary=null;}
                    Check(result?.Contains("Check storage")==true && paid==payouts &&
                        PlayerPrefs.GetString(key)==file && JsonUtility.ToJson(Get(profile,"data"))==state,
                        label+" restores profile, receipt and cash "+(after?"after":"before")+" staging");
                }
            }

            int revision=duty.revision;
            Interrupt("field specialty",()=>profile.InstituteOrder(board,73,1,revision));
            Interrupt("field rank",()=>profile.InstituteOrder(board,74,0,revision));
            Check(profile.InstituteOrder(board,74,0,revision)!=null &&
                profile.InstituteOrder(board,74,0,revision)==null && payouts==1 &&
                profile.Balance==10125 && duty.Pending(0)==1,"rank pays once after both interrupted attempts");
            int points=lab.points;
            Interrupt("expedition stipend",()=>profile.InstituteOrder(board,75,0,duty.revision));
            Check(profile.InstituteOrder(board,75,0,duty.revision)!=null && duty.paid &&
                profile.InstituteOrder(board,75,0,duty.revision)==null && payouts==2 &&
                profile.Balance==11025 && lab.points==points+5,"expedition wages and research post together once");

            const long start=215400;
            string Sign()=>profile.SignCharter(board,office.revision,5,part.ticket,start);
            Interrupt("insured charter",Sign);
            Check(Sign()!=null && office.Underway && profile.Balance==10960,"only a committed premium debits the charter");
            int first=office.revision;
            Check(profile.ReviewCharter(board,start-1,false,6,5,first)!=null && office.stops==0 &&
                office.revision==first,"a clock behind departure cannot add a trace");
            Interrupt("first trace",()=>profile.ReviewCharter(board,start+1,false,6,5,first));
            foreach(int stop in new[]{5,10,16})profile.ReviewCharter(board,start+10,false,6,stop,office.revision);
            int last=office.revision;
            string Return()=>profile.ReviewCharter(board,start+20,false,7,31,last);
            Interrupt("three-trace return",Return);
            Check(Return()!=null && Return()==null && office.fullReturns==1 && payouts==3 &&
                profile.Balance==13360 && home.haul.Count==1,"interrupted return retries once with the original stake");
            Interrupt("Starling fitting",()=>profile.FitMeter(office.revision,true));
            Check(Sign()!=null && office.insured && profile.Balance==13295,"second stake insured");
            int death=office.revision;
            bool firstLoss=true;
            Interrupt("insured death",()=>
            {
                if(firstLoss)
                {
                    firstLoss=false;
                    return profile.ReviewCharter(board,start+10,true);
                }
                Check(profile.ReviewCharter(board,start+10,true)==null && office.Underway,
                    "after a failed death payment the next simulation tick waits before retrying");
                // A real input after respawning bypasses the automatic retry
                // cooldown, but is still a loss even if the flush fails again.
                return profile.ReviewCharter(board,start+11,false,7,31,death);
            });
            Check(profile.ReviewCharter(board,start+11,false,7,31,death)!=null &&
                profile.ReviewCharter(board,start+11,true)==null && home.haul.Count==0 &&
                profile.Balance==13555 && profile.Earnings==3425 && payouts==4,
                "retry after respawn consumes the insured loss once without ranking the insurance payment");
            home.haul.Add(part);
            Check(Sign()!=null && office.insured,"seal the final test stake");
            home.haul.Add(new RecoveredPart{ticket=part.ticket,part=1,grade=70});
            Check(profile.ReviewCharter(board,office.deadline,true)!=null && home.haul.Count==2 &&
                !office.Underway && profile.Balance==13555 && Sign()==null,
                "an ambiguous seal releases both items and refunds only the premium");

            const int place=83614;
            var book=home.Offing;
            string Act(int action,string tape=null)
            {
                profile.FileVoyage(place,action,book.revision,tape,out string report);
                return report;
            }
            Check(Act(0)!=null && book.ActivePassage!=null,"file a four-crossing route in the disposable slot");
            for(int k=0;k<3;k++)
                Check(Act(13,LongCrossing(book.passage,2,17,7,true))!=null && book.passage.stage==k+1,
                    "persistent voyage arrival "+(k+1));
            string finish=LongCrossing(book.passage,2,17,7,true);
            int ticket=book.revision;
            Interrupt("last crossing",()=>Act(13,finish));
            profile.Load(diverId);
            home=profile.Harbor;
            book=home.Offing;
            Check(book.ActivePassage is {stage:3} && book.revision==ticket && book.passages==0 &&
                home.Service.paid && home.Office.fullReturns==1 && profile.Balance==13555 &&
                profile.FileVoyage(place,13,ticket,finish,out _) && !profile.FileVoyage(place,13,ticket,finish,out _) &&
                book.passages==1,"resume the saved last crossing and file the original proof once");
            Interrupt("favorite",()=>Act(8));
            Check(Act(8)!=null && book.Pinned,"retry pinning after a failed write");
            profile.Load(diverId);
            Check(profile.Harbor.Offing.Pinned && profile.Harbor.Offing.ActivePassage==null,
                "favorite survives another reload with no unfinished chart");
        }
        finally
        {
            profile.VoyageWriteBoundary=null;
            profile.Sold-=Paid;
            profile.gameObject.SetActive(false);
            Destroy(profile.gameObject);
            if(key!=null){PlayerPrefs.DeleteKey(key);PlayerPrefs.Save();}
        }
    }

    void VerifyReceiptCrew()
    {
        if(!Application.isBatchMode || Application.companyName!="UnchartedIsolatedQA")
            throw new InvalidOperationException("Disposable host only");
        VerifyPressureArrival();
        VerifyVoyageRecovery();
        string prefix="ReceiptFixture."+Guid.NewGuid().ToString("N");
        string owner=prefix+".profile.captain",guest=prefix+".profile.diver";
        string pending=FishingProfile.HarborReceipt.Key(prefix);
        var captain=new ReceiptProfile{balance=810,guideWorld=prefix};
        var diver=new ReceiptProfile{balance=900,guideWorld=prefix};
        string oldCaptain=JsonUtility.ToJson(captain);
        string oldDiver=JsonUtility.ToJson(diver);
        captain.harbor.quayRevision++;
        diver.balance-=270;
        diver.harbor.haul.Add(new RecoveredPart{part=1,grade=100,ticket=1});
        diver.harbor.Service.Record(1,"Recovered mine pump",null);
        string sold=JsonUtility.ToJson(captain),bought=JsonUtility.ToJson(diver);
        void Before()
        {
            PlayerPrefs.SetString(owner,oldCaptain);
            PlayerPrefs.SetString(guest,oldDiver);
        }
        try
        {
            Before();
            var receipt=FishingProfile.HarborReceipt.Capture(owner,guest,sold,bought);
            Check(receipt.Commit(prefix) && PlayerPrefs.GetString(owner)==sold &&
                PlayerPrefs.GetString(guest)==bought && !PlayerPrefs.HasKey(pending),"both halves of guest supply commit");
            Before();
            void FailSecond(string key,string value)
            {
                if(key==guest)throw new PlayerPrefsException("Synthetic second-write failure");
                PlayerPrefs.SetString(key,value);
            }
            Check(!receipt.Commit(prefix,FailSecond) && !PlayerPrefs.HasKey(pending) &&
                PlayerPrefs.GetString(owner)==oldCaptain && PlayerPrefs.GetString(guest)==oldDiver,
                "second write failure rolls back the captain");
            PlayerPrefs.DeleteKey(guest);
            var first=FishingProfile.HarborReceipt.Capture(owner,guest,sold,bought);
            Check(!first.Commit(prefix,FailSecond) && !PlayerPrefs.HasKey(guest) &&
                PlayerPrefs.GetString(owner)==oldCaptain,"no empty replacement profile after first purchase failed");
            PlayerPrefs.SetString(pending,JsonUtility.ToJson(first));
            PlayerPrefs.SetString(owner,sold);
            Check(FishingProfile.HarborReceipt.Recover(prefix) && PlayerPrefs.GetString(guest)==bought &&
                PlayerPrefs.GetString(owner)==sold,"a new guest recovers after a one-sided write");
            const string other=".new";
            for(int mask=0;mask<4;mask++)
            {
                Before();
                PlayerPrefs.SetString(pending,JsonUtility.ToJson(receipt));
                if((mask&1)!=0)PlayerPrefs.SetString(owner,sold);
                if((mask&2)!=0)PlayerPrefs.SetString(guest,bought);
                PlayerPrefs.Save();
                Check(FishingProfile.HarborReceipt.Recover(prefix+other) && PlayerPrefs.HasKey(pending),
                    "generation isolates an interrupted transaction "+mask);
                Check(FishingProfile.HarborReceipt.Recover(prefix) && FishingProfile.HarborReceipt.Recover(prefix) &&
                    !PlayerPrefs.HasKey(pending) && PlayerPrefs.GetString(owner)==sold && PlayerPrefs.GetString(guest)==bought,
                    "idempotent recovery from partial pair "+mask);
                var saved=JsonUtility.FromJson<ReceiptProfile>(PlayerPrefs.GetString(guest));
                Check(saved.balance==630 && saved.harbor.haul.Count==1 && saved.harbor.Service.salvage==1,
                    "only one debit, ram and service credit "+mask);
            }
            Before();
            PlayerPrefs.SetString(pending,JsonUtility.ToJson(receipt));
            diver.balance=721;
            string newer=JsonUtility.ToJson(diver);
            PlayerPrefs.SetString(guest,newer);
            Check(!FishingProfile.HarborReceipt.Recover(prefix) && PlayerPrefs.GetString(guest)==newer &&
                PlayerPrefs.GetString(owner)==oldCaptain,"a later save wins over an interrupted receipt");
            Check(!PlayerPrefs.HasKey(pending) && PlayerPrefs.HasKey(pending+".conflict"),
                "quarantine a mismatched receipt without blocking a fresh transaction");
            Before();
            Check(receipt.Commit(prefix),"a new matched pair can commit after quarantine");
            Before();
            PlayerPrefs.SetString(guest,newer);
            receipt.guest=owner;
            PlayerPrefs.SetString(pending,JsonUtility.ToJson(receipt));
            Check(!FishingProfile.HarborReceipt.Recover(prefix),"cannot pay the same identity twice");
            receipt.guest=prefix+other+".profile.diver";
            PlayerPrefs.SetString(pending,JsonUtility.ToJson(receipt));
            Check(!FishingProfile.HarborReceipt.Recover(prefix) && !PlayerPrefs.HasKey(receipt.guest),
                "cannot write a different generation");
            PlayerPrefs.SetString(pending,"{}");
            Check(!FishingProfile.HarborReceipt.Recover(prefix) && PlayerPrefs.GetString(guest)==newer,
                "empty receipt cannot replace either save");
        }
        finally
        {
            PlayerPrefs.DeleteKey(pending);
            PlayerPrefs.DeleteKey(pending+".conflict");
            PlayerPrefs.DeleteKey(owner);
            PlayerPrefs.DeleteKey(guest);
            PlayerPrefs.Save();
        }
    }
}
#endif

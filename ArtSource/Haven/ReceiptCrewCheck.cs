#if UNITY_EDITOR
using System;
using BelowTheSurface.Inventory;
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
    void VerifyReceiptCrew()
    {
        if(!Application.isBatchMode || Application.companyName!="UnchartedIsolatedQA")
            throw new InvalidOperationException("Disposable host only");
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

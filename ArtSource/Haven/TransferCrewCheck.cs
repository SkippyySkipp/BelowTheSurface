#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Player;
using UnityEngine;

public partial class HousingCheck
{
    // Called in the disposable market run, between the vacuum and pack sales.
    void VerifyBulkTransfer(ItemDefinition kind,FishCatch[] school)
    {
        if(Application.companyName!="UnchartedIsolatedQA")throw new Exception("Disposable QA profile required");
        void Stack(FishCatch[] fish)=>bag.ApplyNetworkSlots(fish.Select(f=>new InventorySlot(kind,1,f)),0);
        var before=p.Quote(-1,-1);
        string first=p.Quote(0,0).ticket;
        int revision=p.Cargo.revision,stored=p.Cargo.contents.Count;
        long funds=p.Balance;
        int quota=p.Bid.remaining;
        var next=school.ToArray();
        try
        {
            next[1].specimenId=Guid.NewGuid().ToString("N");
            Stack(next);
            var after=p.Quote(-1,-1);
            Check(before.ticket!=null && after.ticket!=null && before.ticket!=after.ticket &&
                before.Total(p.Boat.ChillLevel)==after.Total(p.Boat.ChillLevel) && p.Quote(0,0).ticket==first,
                "an equal-price replacement invalidates only the affected market quote");
            // Updated inventory envelope, old panel receipt. No payout or transfer.
            Call(session,"HandleInput",1,new CoopInput{type="sell",slot=-1,specimen=-1,
                revision=(int)Get(peer,"Revision"),cargoRevision=p.Cargo.revision,identity=before.ticket},null);
            Check(p.Balance==funds && p.Bid.remaining==quota && bag.FishCount==school.Length &&
                p.SettleQuote(-1,-1,before.ticket)==0,"delayed bulk receipt cannot consume a replacement specimen");
            Stack(school.Reverse().ToArray());
            Check(p.Quote(-1,-1).ticket!=before.ticket,"a different slot order invalidates the earlier basket");
            Stack(school);
            Check(p.Quote(-1,-1).ticket==before.ticket,"recreated unchanged pack yields the same ticket");
            p.Cargo.revision++;
            Check(p.Quote(-1,-1).ticket!=before.ticket && p.Quote(0,0).ticket==first,
                "a hold revision invalidates bulk without changing an individual pack sale");
            p.Cargo.revision=revision;
            var held=school[0];
            held.specimenId=Guid.NewGuid().ToString("N");
            Check(p.Boat.Store(p.Cargo,kind,held),"test basket includes a held specimen");
            var heldTicket=p.Quote(-1,-1).ticket;
            p.Cargo.contents.RemoveAt(stored);
            held.specimenId=Guid.NewGuid().ToString("N");
            Check(p.Boat.Store(p.Cargo,kind,held) && p.Quote(-1,-1).ticket!=heldTicket &&
                p.SettleQuote(-1,-1,heldTicket)==0 && p.Balance==funds && p.Bid.remaining==quota,
                "a replacement in vacuum cargo also rejects an equal-price receipt");
        }
        finally
        {
            if(p.Cargo.contents.Count>stored)p.Cargo.contents.RemoveRange(stored,p.Cargo.contents.Count-stored);
            p.Cargo.revision=revision;
            Stack(school);
        }
    }

    // The main fixture continues this same handoff through a stable deck return.
    void VerifySurfaceTransfer(object patient,object helper,FishingProfile helperProfile,PlayerVitals vitals)
    {
        var risk=Get(patient,"rescue");
        var effort=(IDictionary)Get(risk,"assistance");
        int before=helperProfile.Harbor.safeReturns;
        float now=Time.time;
        var peers=(IDictionary)Get(session,"peers");
        try
        {
            peers.Remove(2);
            Call(session,"ResolveRescues",now+.1f);
            Call(session,"CreditEffort",helper,patient,.15f);
            Check((bool)Get(risk,"atRisk") && !effort.Contains(helper),
                "a late rescue tick cannot restore disconnected helper credit on a reused seat");
        }
        finally{peers[2]=helper;}
        for(int i=0;i<10;i++)Call(session,"CreditEffort",helper,patient,.15f);
        vitals.ApplyNetworkState(8,0);
        Call(session,"ResolveRescues",now+.5f);
        Call(session,"ResolveRescues",now+1.6f);
        Check((bool)Get(risk,"atRisk") && effort.Contains(helper) && helperProfile.Harbor.safeReturns==before &&
            (float)Get(risk,"safeSince")==0,"a supported surface transfer remains pending until the deck is stable");
        var original=Activator.CreateInstance(helper.GetType(),true);
        var reconnect=Activator.CreateInstance(helper.GetType(),true);
        string key=Guid.NewGuid().ToString("N");
        Set(original,"Identity",key);Set(reconnect,"Identity",key);
        Set(original,"nextThanks",now+180);
        Set(Get(original,"rescue"),"repeatAfter",now+180);
        Call(session,"RememberRescue",original);
        Check((bool)Call(session,"RecentRescue",reconnect,true,now+1) &&
            (bool)Call(session,"RecentRescue",reconnect,false,now+1) &&
            !(bool)Call(session,"RecentRescue",reconnect,true,now+181),
            "a reconnected diver keeps both time limits until the original deadline");
    }
}
#endif

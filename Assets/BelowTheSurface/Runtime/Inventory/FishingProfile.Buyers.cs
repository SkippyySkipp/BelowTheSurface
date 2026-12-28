using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    internal sealed partial class HarborLog
    {
        public int lastBuyer,fulfilled,bidRevision;
    }

    // This order belongs to one diver in one saved voyage. Deck hands have independent holds.
    internal readonly struct Buyer
    {
        const int Period=600;
        internal const int Limit=4;
        internal readonly int window,remaining,revision;
        internal static int Rotation(long utc)=>(int)(utc/Period);
        internal Buyer(HarborLog log,int ticket)
        {
            window=ticket;
            // A machine clock going backwards must not open a past allowance
            // and overwrite the most recent buyer's count. Base sales stay open.
            remaining=ticket<=0 || ticket<log.lastBuyer?0:ticket>log.lastBuyer?Limit:Limit-Mathf.Clamp(log.fulfilled,0,Limit);
            revision=log.bidRevision;
        }
        internal int Bonus=>window%2==0?25:30;
        internal string Species=>(window%4) switch {0=>"goldfin",1=>"reefrunner",2=>"emberperch",_=>"sailfin"};
        internal string Name=>(window%4) switch {0=>"Goldfin",1=>"Reef Runner",2=>"Ember Perch",_=>"Sailfin"};
        internal string Notice=>window<=0?"Ordinary prices. Kept fish stay home.":
            remaining==0?"Buyer filled. Ordinary prices continue. New demand every 10 minutes.":
            $"{Name}   +{Bonus}% for {remaining} more   ·   Changes every 10 minutes   ·   Kept fish stay home.";
        internal int Value(string item,int price,int allocated=0)=>remaining>allocated && price>0 && Species==item?
            (int)((price*(long)Bonus+99)/100):0;
    }

    internal sealed class FishQuote
    {
        internal readonly List<(InventorySlot pack,int index)> pack=new();
        internal readonly List<int> storage=new();
        internal long packValue,holdValue,bonus;
        internal int allocated,legacyCount;
        internal bool legacy,invalid;
        internal string ticket;
        internal int Count=>pack.Count+storage.Count+legacyCount;
        internal long Chilled(int level)=>holdValue+holdValue*level/20;
        internal int Total(int level)
        {
            long due=packValue+Chilled(level)+bonus;
            return !invalid && due is >0 and <=int.MaxValue?(int)due:0;
        }
    }

    public sealed partial class FishingProfile
    {
        internal bool FixedMarket;
        internal HarborLog marketReplica;
        internal int replicaWindow;
        bool writingSale;
        internal Buyer Bid=>OnlineCargo!=null?new Buyer(marketReplica??Harbor,replicaWindow):
            new Buyer(Harbor,FixedMarket?0:Buyer.Rotation(DateTimeOffset.UtcNow.ToUnixTimeSeconds()));

        internal FishQuote Quote(int source,int index)
        {
            var offer=new FishQuote();
            var h=OnlineCargo==null?Harbor:marketReplica??Harbor;
            var bid=Bid;
            bool all=source==-1 && index==-1;
            if(!Boat || source<HoldSlot || !all && index<0)return offer;
            var occupied=new HashSet<string>(StringComparer.Ordinal);
            void Reserve(Exhibit jar)
            {
                if(jar!=null && !jar.replica && !string.IsNullOrEmpty(jar.fish.specimenId))occupied.Add(jar.fish.specimenId);
            }
            foreach(var e in h.kept)Reserve(e);
            foreach(var e in h.tank)Reserve(e);
            if(h.galley?.chilled!=null)foreach(var e in h.galley.chilled)Reserve(e);
            if(h.marine?.sanctuary!=null)foreach(var e in h.marine.sanctuary)Reserve(e);
            Reserve(h.tag?.catchData);
            string identity="";
            // Bind the displayed bulk offer to its actual fish. A co-op
            // request may be sent with a newer inventory revision than the
            // open market panel, even when the amount on the receipt matches.
            var basket=all?new StringBuilder():null;
            void Include(int s,int i,InventorySlot pack,ItemDefinition item,FishCatch fish)
            {
                bool selected=all || s==source && i==index;
                if(!item || !item.IsFish || fish.SalePrice<=0)return;
                if(!string.IsNullOrEmpty(fish.specimenId) && !occupied.Add(fish.specimenId))
                {
                    // Quarantine duplicate identities. Never sell the second copy of a home specimen.
                    offer.invalid=true;
                    return;
                }
                if(!selected)return;
                if(!all)
                {
                    // Older vacuum catches have no ID. Still bind the price
                    // to the exact displayed record, just as in a bulk sale.
                    identity=string.IsNullOrEmpty(fish.specimenId)?
                        Hash128.Compute(item.ItemId+"|"+JsonUtility.ToJson(fish)).ToString():fish.specimenId;
                }
                else
                {
                    // Length prefixes keep custom item keys unambiguous.
                    // Pre-ID fish use the original record without mutating it.
                    string key=item.ItemId??"";
                    bool identified=!string.IsNullOrEmpty(fish.specimenId);
                    string fishId=identified?fish.specimenId:JsonUtility.ToJson(fish);
                    basket.Append(s==HoldSlot?'H':'P').Append(s==HoldSlot?0:s).Append('/').Append(i)
                        .Append('/').Append(fish.SalePrice).Append('/').Append(key.Length).Append(':').Append(key)
                        .Append(identified?'I':'L').Append(fishId.Length).Append(':').Append(fishId);
                }
                if(s==HoldSlot){offer.holdValue+=fish.SalePrice;offer.storage.Add(i);}
                else{offer.packValue+=fish.SalePrice;offer.pack.Add((pack,i));}
                int plus=bid.Value(item.ItemId,fish.SalePrice,offer.allocated);
                if(plus>0){offer.allocated++;offer.bonus+=plus;}
            }
            for(int s=0;s<inventory.Slots.Count;s++)
            {
                var stack=inventory.Slots[s];
                if(stack.IsEmpty || !stack.Item.IsFish)continue;
                for(int j=0;j<stack.Catches.Count;j++)Include(s,j,stack,stack.Item,stack.Catches[j]);
            }
            for(int i=0;i<Cargo.contents.Count;i++)
            {
                var entry=Cargo.contents[i];
                if(entry.fish.SalePrice>0)Include(HoldSlot,i,null,Boat.Resolve(entry.item),entry.fish);
            }
            if(all && Cargo.legacyValue>0)
            {
                offer.legacy=true;
                offer.holdValue+=Cargo.legacyValue;
                offer.legacyCount=Math.Max(0,Cargo.legacyCount);
            }
            int total=offer.Total(Boat.ChillLevel);
            if(all && total>0)
            {
                basket.Append('/').Append(Cargo.revision).Append('/').Append(Cargo.legacyCount)
                    .Append('/').Append(Cargo.legacyValue).Append('/').Append(Boat.ChillLevel);
                // A compact change detector only. The host still derives
                // eligibility, allowance and payment from its own inventory.
                identity=Hash128.Compute(basket.ToString()).ToString();
            }
            if(total>0)offer.ticket=$"{bid.window}/{bid.revision}/{source}/{index}/{offer.Count}/{offer.allocated}/{total}/{identity}";
            return offer;
        }

        internal int SettleQuote(int source,int index,string expected)
        {
            if(OnlineCargo!=null || StagingExhibit || string.IsNullOrEmpty(expected) || !Near(Station.Market) || health.IsDead)return 0;
            var bid=Bid;
            var sale=Quote(source,index);
            if(sale.ticket!=expected || Bid.window!=bid.window)return 0;
            var h=Harbor;
            int total=sale.Total(Boat.ChillLevel);
            if(total<=0 || data.balance>long.MaxValue-total || data.earned>long.MaxValue-total)return 0;
            var credit=(data.balance,data.earned,data.sales,data.reefRun,data.guide,data.expedition,MarksEarned);
            var lease=(h.lastBuyer,h.fulfilled,h.bidRevision,Cargo.legacyCount,Cargo.legacyValue);
            var dive=(Run,RunCount,reefTag,CelebrateDive);
            void Rollback()
            {
                (data.balance,data.earned,data.sales,data.reefRun,data.guide,data.expedition,MarksEarned)=credit;
                (h.lastBuyer,h.fulfilled,h.bidRevision,Cargo.legacyCount,Cargo.legacyValue)=lease;
                (Run,RunCount,reefTag,CelebrateDive)=dive;
            }
            bool hold=sale.storage.Count>0 || sale.legacy;
            bool saved=CommitExhibit(()=>
            {
                writingSale=true;
                try
                {
                    if(sale.legacy)Cargo.legacyCount=Cargo.legacyValue=0;
                    for(int i=sale.storage.Count-1;i>=0;i--)Cargo.contents.RemoveAt(sale.storage[i]);
                    if(hold)Cargo.revision++;
                    if(sale.allocated>0)
                    {
                        h.lastBuyer=bid.window;
                        h.fulfilled=Buyer.Limit-bid.remaining+sale.allocated;
                    }
                    h.bidRevision++;
                    sale.pack.Reverse();
                    inventory.MoveToCollection(sale.pack);
                    BookSale(total,sale.Count);
                    return true;
                }
                finally{writingSale=false;}
            },hold,onRevert:Rollback);
            if(!saved)return 0;
            Sold?.Invoke();
            return total;
        }
        public int Sell(InventorySlot slot=null,int index=-1)
        {
            int source=slot==null?-1:inventory.Slots.ToList().IndexOf(slot);
            if(slot!=null && source<0)return 0;
            return SettleQuote(source,index,Quote(source,index).ticket);
        }
        internal int SellStored(int index)=>SettleQuote(HoldSlot,index,Quote(HoldSlot,index).ticket);
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    [Serializable] internal sealed class GalleyLog
    {
        internal const int Capacity=4,Period=1200;
        public int revision,lastOrder,deliveries,pan,meal,specials;
        public long ready,until,nextTick;
        public List<Exhibit> chilled;
        public List<Exhibit> Cold=>chilled??=new();
        internal static readonly string[] Recipes={"","Reef chowder","Pepper roast"};
        internal static readonly string[] Effect={"","Recover 1 HP every 10 s for 100 s","Swim 8% faster for 2 min"};
        internal GalleyLog ForDisplay()
        {
            var outward=new GalleyLog{revision=revision,pan=pan,meal=meal,ready=ready,until=until};
            if(chilled==null || chilled.Count==0)return outward;
            // Tray art needs a stable local rebuild key and the skin. A
            // display copy cannot be identified as a real catch or priced.
            foreach(var source in chilled)
            {
                if(source==null)continue;
                var fish=source.fish;
                var skin=new FishCatch
                {
                    specimenId="tray-"+revision+"-"+outward.Cold.Count,
                    condition=fish.condition,mutation=fish.mutation,scarred=fish.scarred,
                    stormTint=fish.stormTint,gale=fish.gale,iced=fish.iced,
                    bloodMoon=fish.bloodMoon,electrified=fish.electrified
                };
                outward.Cold.Add(new Exhibit(source.species,skin){replica=true});
                if(outward.Cold.Count==Capacity)break;
            }
            return outward;
        }
        internal static int Window(long stamp)=>(int)(stamp/Period);
        // Keep the two-catch price formula and one delivery per window.
        // Vary the brief independently of seasonal seals and market bids.
        internal const int Menus=9;
        static readonly string[] Calls={"Watch change","Pier supper","Skipper’s plate","School lunch",
            "Twin plates","Lookout lunch","Net menders","Early crew","Sailmaker’s table"};
        static readonly string[] Rules={"At least 60 cm total length","One catch from 5 m or deeper","One fish over 40 cm",
            "Both caught in the top 10 m","Lengths within 12 cm","One at least 45 cm and one at least 25 cm",
            "At least 12 m combined depth","Both 55 cm or shorter","Both caught between 4 and 14 m"};
        internal static string Order(int window)
        {
            int menu=Math.Max(0,window)%Menus;
            return Calls[menu]+"   ·   "+Rules[menu];
        }
        internal static string Special(int season)=>season switch
        {
            0=>"Sprout salad   ·   Both from the top 10 m",
            1=>"Citrus platter   ·   Both at least 30 cm",
            2=>"Copper pot   ·   Depths at least 3 m apart",
            _=>"Cold smoke   ·   At least one iced fish"
        };
        internal static bool Pair(FishCatch a,FishCatch b,int season)=>season switch
        {
            0=>a.depth<=10 && b.depth<=10,
            1=>Mathf.Min(a.length,b.length)>=.3f,
            2=>Mathf.Abs(a.depth-b.depth)>=3,
            3=>a.iced || b.iced,
            _=>false
        };
        internal static bool Food(ItemDefinition item,FishCatch f)=>item && item.IsFish &&
            (int)item.Rarity<(int)FishRarity.Rare && f.origin==0 && f.exhibitId==0 && !f.parent && !f.studied &&
            f.mutation==0 && !f.scarred && !f.electrified && !f.corrupted && f.reefTag==0 && f.condition is 0 or 3 &&
            !string.IsNullOrEmpty(f.specimenId) && float.IsFinite(f.length) && f.length>0 && float.IsFinite(f.depth) && f.depth>=0 && f.SalePrice>0;
        internal static string Reject(Exhibit a,Exhibit b,int window)
        {
            if(a==null || b==null || window<=0)return "The ticket or shelf changed. Check the icebox.";
            if(a.replica || b.replica)return "Replicas stay on display.";
            if(string.IsNullOrEmpty(a.fish.specimenId) || string.IsNullOrEmpty(b.fish.specimenId) ||
                a.fish.specimenId==b.fish.specimenId)return "The same catch cannot fill both places.";
            if(a.species==b.species)return "The chef needs two different species.";
            if(a.fish.condition is not (0 or 3) || b.fish.condition is not (0 or 3))
                return "Only healthy catches can go to the kitchen.";
            var x=a.fish;var y=b.fish;
            bool matches=(window%Menus) switch
            {
                1=>Mathf.Max(x.depth,y.depth)>=5,
                2=>Mathf.Max(x.length,y.length)>.4f,
                3=>Mathf.Max(x.depth,y.depth)<=10,
                4=>Mathf.Abs(x.length-y.length)<=.120001f,
                5=>Mathf.Max(x.length,y.length)>=.45f && Mathf.Min(x.length,y.length)>=.25f,
                6=>x.depth+y.depth>=12,
                7=>Mathf.Max(x.length,y.length)<=.55f,
                8=>Mathf.Min(x.depth,y.depth)>=4 && Mathf.Max(x.depth,y.depth)<=14,
                _=>x.length+y.length>=.6f
            };
            return matches?null:"Needed for this ticket   ·   "+Rules[window%Menus]+".";
        }
        internal static bool Qualify(Exhibit a,Exhibit b,int window)=>Reject(a,b,window)==null;
        internal static long Market(Exhibit a,Exhibit b,Buyer bid)
        {
            int first=a.fish.SalePrice,other=b.fish.SalePrice;
            int plus=bid.Value(a.species,first);
            return (long)first+other+plus+bid.Value(b.species,other,plus>0?1:0);
        }
        internal static int Price(Exhibit a,Exhibit b)=>(int)Math.Min(int.MaxValue,
            (a.fish.SalePrice+(long)b.fish.SalePrice)*115/100+24);
        internal bool Simmering(long now)=>pan>0 && ready>now;
        internal bool Nourished(long now)=>meal>0 && until>now;
        internal GalleyLog Copy()
        {
            var state=(GalleyLog)MemberwiseClone();
            state.chilled=Cold.ToList();
            return state;
        }
    }

    public sealed partial class FishingProfile
    {
        // All transfers name the exact specimen displayed. The ordinary market,
        // vacuum, Kept, nursery, exhibits and journal replicas stay independent.
        internal string GalleyAction(int code,int index,int choice,string identity,int expected,long now,Func<string,ItemDefinition> resolve)
        {
            var h=Harbor;
            var kitchen=h.Kitchen;
            const string stale="The contents changed. Check the icebox again.";
            if(kitchen.revision!=expected || OnlineCargo!=null || StagingExhibit)return stale;
            var shelf=kitchen.Cold;
            const string conflict="Duplicate catch record. Your stock has not changed.";
            // Never launder a protected or duplicated record through the icebox.
            // One real fish must exist across pack and shelves combined.
            bool Unique(string key)
            {
                if(string.IsNullOrEmpty(key))return false;
                bool Same(Exhibit e)=>e!=null && !e.replica && e.fish.specimenId==key;
                if(h.kept.Exists(Same) || h.tank.Exists(Same) || Same(h.tag?.catchData) ||
                    h.marine?.sanctuary?.Exists(Same)==true || Cargo.contents.Exists(x=>x.fish.specimenId==key))return false;
                int count=shelf.Count(Same);
                foreach(var stack in inventory.Slots)
                    if(!stack.IsEmpty && stack.Item.IsFish)
                        foreach(var fish in stack.Catches)
                            if(fish.specimenId==key && ++count>1)return false;
                return count==1;
            }
            bool SaveMeal(Func<bool> apply,Action rollback=null)=>CommitExhibit(()=>
            {
                if(!apply())return false;
                kitchen.revision++;
                return true;
            },galley:true,onRevert:rollback);
            if(code==56)
            {
                if(shelf.Count>=GalleyLog.Capacity)return "All four shelves are full.";
                if((uint)index>=inventory.Slots.Count)return stale;
                var stack=inventory.Slots[index];
                if(stack.IsEmpty || (uint)choice>=stack.Catches.Count)return stale;
                var f=stack.Catches[choice];
                if(f.specimenId!=identity)return stale;
                if(!GalleyLog.Food(stack.Item,f))return "Only healthy, unprotected wild fish can be chilled.";
                if(!Unique(identity))return conflict;
                return SaveMeal(()=>
                {
                    shelf.Add(new Exhibit(stack.Item.ItemId,f));
                    inventory.MoveToCollection(new[]{(stack,choice)});
                    return true;
                })?"Chilled. The original catch can be taken back.":"Could not move this catch.";
            }
            if(code==59)
            {
                if(kitchen.pan is <1 or >2 || kitchen.pan!=choice || kitchen.Simmering(now))return "No finished dish.";
                if(kitchen.Nourished(now))return "Finish the current meal effect first.";
                return SaveMeal(()=>
                {
                    kitchen.meal=kitchen.pan;
                    kitchen.pan=0;
                    kitchen.until=now+(kitchen.meal==1?100:120);
                    kitchen.nextTick=now+10;
                    return true;
                })?GalleyLog.Effect[choice]:"Your meal is still on the stove.";
            }
            if((uint)index>=shelf.Count)return stale;
            var entry=shelf[index];
            if(entry==null)return stale;
            var kind=resolve(entry.species);
            if(!kind || !kind.IsFish || entry.replica)return "Cannot identify this catch. It is still chilled.";
            if(!Unique(entry.fish.specimenId))return conflict;
            if(code==57 && entry.fish.specimenId==identity)
            {
                return SaveMeal(()=>
                {
                    if(!inventory.RecoverFish(kind,entry.fish))return false;
                    shelf.RemoveAt(index);
                    return true;
                })?"Returned to your pack.":"Make room in your pack. The fish is still chilled.";
            }
            if(!GalleyLog.Food(kind,entry.fish))return "Protected catch. Take it back instead.";
            if(code==58 && choice is 1 or 2 && entry.fish.specimenId==identity)
            {
                if(kitchen.pan!=0)return "The stove is occupied.";
                if(choice==2 && entry.fish.depth<5)return "Use a fish from at least 5 m down.";
                return SaveMeal(()=>
                {
                    shelf.RemoveAt(index);
                    kitchen.pan=choice;
                    kitchen.ready=now+5;
                    return true;
                })?"Cooking "+GalleyLog.Recipes[choice]+"   ·   5 seconds":"Could not prepare the meal.";
            }
            if(code==60)
            {
                int order=GalleyLog.Window(now);
                if(order!=choice)return "The kitchen has a new order. The fish are still yours.";
                if(kitchen.lastOrder>=order)return "Order already delivered.";
                if(string.IsNullOrEmpty(identity) || identity.Length>96)return stale;
                var other=shelf.Find(x=>x!=null && x!=entry && entry.fish.specimenId+"|"+x.fish.specimenId==identity);
                if(GalleyLog.Reject(entry,other,order) is string reason)return reason;
                if(!GalleyLog.Food(resolve(other.species),other.fish))return "Protected catch. Take it back instead.";
                if(!Unique(other.fish.specimenId))return conflict;
                int price=GalleyLog.Price(entry,other);
                if(price<=0 || data.balance>long.MaxValue-price || data.earned>long.MaxValue-price ||
                    kitchen.deliveries==int.MaxValue)return "Delivery paused. Both catches are still chilled.";
                int season=OceanRenderer.Active?OceanRenderer.Active.Climate.season:-1;
                bool special=GalleyLog.Pair(entry.fish,other.fish,season) && (kitchen.specials&(1<<season))==0;
                var progress=(data.expedition,MarksEarned);
                if(!SaveMeal(()=>
                {
                    shelf.Remove(other);shelf.Remove(entry);
                    kitchen.lastOrder=order;
                    if(special)kitchen.specials|=1<<season;
                    kitchen.deliveries++;
                    Credit(price);
                    CountSales(2,OceanRenderer.Gale,OceanRenderer.BloodMoon);
                    return true;
                },()=>(data.expedition,MarksEarned)=progress))return "Could not deliver. Both fish are still chilled.";
                Sold?.Invoke();
                return $"Kitchen delivery   ·   +${price:N0}"+(special?"   ·   "+Passages.Name(season)+" chef’s seal":"");
            }
            return stale;
        }
    }
}

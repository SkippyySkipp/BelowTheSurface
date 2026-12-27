using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    public sealed partial class FishingProfile
    {
        // A kept specimen leaves the sale list immediately. Sell All never visits
        // the personal reserve or the tank list, even after reconnecting.
        internal string KeepCatch(int slot,int index)
        {
            const string changed="That catch changed. Choose a fish again.";
            if(OnlineCargo!=null || !Near(Station.Market))return "Visit the fish market on your boat.";
            var h=Harbor;
            int space=HarborLog.KeepLimit-h.kept.Count;
            if(space<=0)return "Collection full. Move a kept fish to a tank or take one back first.";
            bool all=slot==-1 && index==-1;
            var batch=new List<(InventorySlot pack,int index,ItemDefinition item,FishCatch fish)>();
            int remaining=0;
            void Add(int source,InventorySlot pack,int n,ItemDefinition kind,FishCatch fish)
            {
                if(!all && (source!=slot || n!=index))return;
                if(!kind || !kind.IsFish || fish.SalePrice<=0 || !float.IsFinite(fish.length) || fish.length<=0)return;
                if(batch.Count<space)batch.Add((pack,n,kind,fish));
                else remaining++;
            }
            // Match the order on the market, including catches on later pages.
            for(int s=0;s<inventory.Slots.Count;s++)
            {
                var pack=inventory.Slots[s];
                if(pack.IsEmpty || !pack.Item.IsFish)continue;
                for(int n=0;n<pack.Catches.Count;n++)Add(s,pack,n,pack.Item,pack.Catches[n]);
            }
            for(int n=0;n<Cargo.contents.Count;n++)
            {
                var entry=Cargo.contents[n];
                Add(HoldSlot,null,n,Boat.Resolve(entry.item),entry.fish);
            }
            if(batch.Count==0)return changed;
            bool fromHold=batch.Any(e=>e.pack==null);
            bool moved=CommitExhibit(()=>{
                var ids=new HashSet<int>(h.tank.Concat(h.kept).Select(e=>e.fish.exhibitId));
                foreach(var entry in batch)
                {
                    var fish=entry.fish;
                    if(fish.exhibitId<=0 || !ids.Add(fish.exhibitId))
                    {
                        while(!ids.Add(++h.serial)){}
                        fish.exhibitId=h.serial;
                    }
                    h.serial=Math.Max(h.serial,fish.exhibitId);
                    h.kept.Add(new Exhibit(entry.item.ItemId,fish));
                }
                // Remove backwards so stacked legacy fish and mixed cargo retain
                // their original indices. Publish one change per source.
                for(int j=batch.Count-1;j>=0;j--)
                    if(batch[j].pack==null)Cargo.contents.RemoveAt(batch[j].index);
                if(fromHold)Cargo.revision++;
                inventory.MoveToCollection(batch.Where(e=>e.pack!=null).Select(e=>(e.pack,e.index)).Reverse());
                return true;
            },fromHold);
            if(!moved)return "Could not save. Your fish are still aboard.";
            if(remaining>0)return $"Kept {batch.Count} fish. Collection full. {remaining} left in your pack or boat.";
            string what=all?$"{batch.Count} fish":batch[0].item.DisplayName;
            return $"Kept {what}. Open Fish collection at home to add them to a tank.";
        }

        internal bool TakeKept(int id,ItemDefinition kind)
        {
            var entry=Harbor.kept.Find(e=>e.fish.exhibitId==id);
            if(entry==null || entry.replica || !kind || entry.species!=kind.ItemId)return false;
            return CommitExhibit(()=>{
                if(!inventory.RecoverFish(kind,entry.fish))return false;
                Harbor.kept.Remove(entry);
                return true;
            });
        }

        // A journal record unlocks one decorative display per species, including
        // catches sold before housing existed. Never turn that display into loot.
        internal int DisplayCollection(int target,Func<string,ItemDefinition> resolve,
            int keptId=0,string unlocked=null,bool fill=false)
        {
            var h=Harbor;
            if(target<0 || h.Tier!=h.Plan.tier || h.tank.Count>=h.capacity || h.Available(target)==0)return 0;
            int added=0;
            bool Displayable(string species)
            {
                var item=resolve(species);
                return item && item.IsFish && item.HasModel;
            }
            bool saved=CommitExhibit(()=>{
                if(fill || keptId>0)
                {
                    foreach(var entry in h.kept.ToArray())
                    {
                        int tank=h.Available(target);
                        if(tank==0 || h.tank.Count>=h.capacity)break;
                        if(!fill && entry.fish.exhibitId!=keptId || entry.replica || !Displayable(entry.species))continue;
                        h.tank.Add(new Exhibit(entry.species,entry.fish){aquarium=tank});
                        h.kept.Remove(entry);
                        added++;
                        if(!fill)break;
                    }
                }
                if(fill || !string.IsNullOrEmpty(unlocked))
                {
                    var seen=new HashSet<string>(h.tank.Select(e=>e.species));
                    foreach(var record in Journal)
                    {
                        int tank=h.Available(target);
                        if(tank==0 || h.tank.Count>=h.capacity)break;
                        if(!fill && record.speciesId!=unlocked || record.caught<1 ||
                            !float.IsFinite(record.longest) || record.longest<=0 || !seen.Add(record.speciesId) ||
                            !Displayable(record.speciesId))continue;
                        var display=new FishCatch{length=record.longest,exhibitId=++h.serial};
                        h.tank.Add(new Exhibit(record.speciesId,display){aquarium=tank,replica=true});
                        added++;
                    }
                }
                return added>0;
            });
            return saved?added:0;
        }
    }
}

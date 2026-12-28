using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    public sealed partial class FishingProfile
    {
        // A newborn is assigned its specimen ID at pairing time. Reuse
        // the exact brood on an interrupted collection, including its traits.
        internal string NurseryOrder(int command,int first,int second,Func<string,ItemDefinition> resolve,out bool stored)
        {
            stored=false;
            const string retry="Nursery could not save. Your fish are safe. Try again.";
            if(writingSale || command is not (30 or 31))return retry;
            var h=Harbor;
            var lab=h.Lab;
            var beds=lab.Broods;
            int count=beds.Count,serial=h.serial,morphs=h.morphs,version=lab.artVersion;
            int cooldown=lab.cooldown,hatched=lab.hatched,revision=lab.revision;
            var bed=command==31 && (uint)first<count?beds[first]:null;
            var before=bed?.fry?.fish??default;
            var result=ResearchOrder(command,first,resolve,second);
            lab.revision++;
            if(SaveWithCaptain(null)){stored=true;return result;}
            if(beds.Count>count)
            {
                var added=beds[count];
                foreach(var jar in h.tank)
                    if(jar.fish.specimenId==added.firstFish || jar.fish.specimenId==added.secondFish)
                        jar.fish.parent=false;
                beds.RemoveAt(count);
            }
            else if(beds.Count<count)
            {
                h.kept.Remove(bed.fry);
                bed.fry.fish=before;
                beds.Insert(first,bed);
            }
            h.serial=serial;h.morphs=morphs;
            lab.artVersion=version;lab.hatched=hatched;lab.cooldown=cooldown;lab.revision=revision;
            // A failed flush may have updated the in-memory preference.
            SaveWithCaptain(null);
            return retry;
        }
    }

    [Serializable] internal sealed class Brood
    {
        public int first,second,seconds,zone;
        public Exhibit fry;
        // Parents keep their original exhibit numbers across housing changes.
        // The independent specimen IDs also protect against slot reuse.
        public string firstFish,secondFish;
        public bool Matches(HarborLog home)
        {
            bool Same(int index,string identity)=>home.tank.Exists(e=>!e.replica && e.fish.exhibitId==index &&
                e.species==fry.species && e.fish.parent && (string.IsNullOrEmpty(identity) || identity==e.fish.specimenId));
            return fry!=null && first!=second && Same(first,firstFish) && Same(second,secondFish);
        }
        public bool Has(int id)=>id==first || id==second;
    }

    internal sealed partial class MarineLog
    {
        public List<Brood> nursery=new();
        public int cooldown,hatched,contracts,requestIndex,baseline,goal;
        public List<Brood> Broods=>nursery??=new List<Brood>();
        public bool Nursing(int id)
        {
            foreach(var b in Broods)if(b.Has(id))return true;
            return false;
        }
        internal static string Trait(FishCatch f)=>f.mutation>0 && f.mutation<FishCatch.Morphs.Length?
            FishCatch.Morphs[f.mutation]:"Wild coloration";
        internal static string OffspringSize(FishCatch a,FishCatch b)
        {
            float combined=(a.length+b.length)*100;
            return $"{combined*.29f:0.#}–{combined*.42f:0.#} cm";
        }
        public bool Suitable(Exhibit e,ItemDefinition species)
        {
            var f=e.fish;
            return species && species.IsFish && (int)species.Rarity<(int)FishRarity.Exceptional && !e.replica && !e.outdoors &&
                e.aquarium>0 && f.exhibitId>0 && !string.IsNullOrEmpty(f.specimenId) && f.length>0 && float.IsFinite(f.length) &&
                !f.parent && f.origin!=2 && !f.corrupted && f.condition is 0 or 3 &&
                HomeZone(f)==habitat && !Nursing(f.exhibitId);
        }
        public string Pair(HarborLog h,int a,int b,Func<string,ItemDefinition> resolve)
        {
            if(h.Tier<3 || Broods.Count>=h.Tier-2 || cooldown>0)return "No nursery available.";
            var left=h.tank.Find(x=>x.fish.exhibitId==a);
            var right=h.tank.Find(x=>x.fish.exhibitId==b);
            if(left==null || right==null || left==right || left.species!=right.species)return "Select two different fish of one species.";
            var kind=resolve(left.species);
            if(!Suitable(left,kind) || !Suitable(right,kind))return "Choose two healthy wild adults in the right habitat.";
            var x=left.fish;
            var y=right.fish;
            if(x.specimenId==y.specimenId || h.tank.Count(e=>!e.replica &&
               (e.fish.specimenId==x.specimenId || e.fish.specimenId==y.specimenId))!=2 ||
               h.kept.Exists(e=>e.fish.specimenId==x.specimenId || e.fish.specimenId==y.specimenId))
                return "Distinct parents required.";
            var rules=MarineRules.Current;
            var young=new FishCatch
            {
                origin=2,depth=(x.depth+y.depth)*.5f,length=(x.length+y.length)*UnityEngine.Random.Range(.29f,.42f),
                price=Math.Max(1,Math.Min(x.price,y.price)/5)
            };
            young.Identify();
            if(UnityEngine.Random.value<rules.mutate)young.mutation=(byte)UnityEngine.Random.Range(1,6);
            else if(UnityEngine.Random.value<.4f)young.mutation=UnityEngine.Random.value<.5f?x.mutation:y.mutation;
            Broods.Add(new Brood{first=a,second=b,firstFish=x.specimenId,secondFish=y.specimenId,zone=habitat,seconds=rules.broodMinutes*60,fry=new Exhibit(left.species,young)});
            left.fish.parent=right.fish.parent=true;
            artVersion++;
            return "Pair moved to a nursery. Progress is saved while you’re away.";
        }
        public string FinishBrood(HarborLog h,int index)
        {
            if((uint)index>=Broods.Count || Broods[index].seconds>0)return "Still incubating.";
            if(h.kept.Count>=HarborLog.KeepLimit)return "Free a kept slot. The young fish is safe.";
            var bed=Broods[index];
            if(!bed.Matches(h))return "Parent records changed. The nursery has been kept intact.";
            var young=bed.fry;
            young.fish.Identify();
            if(h.tank.Concat(h.kept).Any(e=>e.fish.specimenId==young.fish.specimenId))return "This fish is already in your collection.";
            young.fish.exhibitId=++h.serial;
            if(young.fish.mutation>0)h.morphs|=1<<(young.fish.mutation-1);
            h.kept.Add(young);
            Broods.RemoveAt(index);
            hatched++;artVersion++;
            cooldown=MarineRules.Current.restMinutes*60;
            return "Young fish added to Kept. Parents returned to their tank.";
        }
        public static readonly string[] collections={"Reef survey","Twilight survey","Volcanic survey","Abyssal survey","Mutations","Predators","Conservation"};
        public static readonly string[] tasks={"Study live specimens","Discover new species","Rescue trapped fish","Recover reinforced mesh","Capture a predator"};
        public int Progress(int index,IReadOnlyList<FishingProfile.Discovery> journal)=>index switch
        {
            0=>studies,1=>journal.Count,2=>rescued,3=>salvaged,_=>encounters
        };
        public int Count(int index,HarborLog home,IReadOnlyList<FishingProfile.Discovery> journal)=>index switch
        {
            4=>HarborLog.Bits(home.morphs),5=>HarborLog.Bits(predatorKinds),6=>rescued+conservation,
            _=>journal.Count(x=>x.caught>0 && Zone(x.firstDepth)==index)
        };
        public static int Zone(float depth)=>depth>=60?3:depth>=30?2:depth>=12?1:0;
        public bool CanClaim(int index,HarborLog h,IReadOnlyList<FishingProfile.Discovery> journal)=>
            (uint)index<collections.Length && (awards&(1<<index))==0 && Count(index,h,journal)>=MarineRules.Current.goals[index];
        public string Commission(bool skip,int tier,float depth,IReadOnlyList<FishingProfile.Discovery> journal)
        {
            if(tier<2)return "Upgrade to the Pavilion first.";
            bool ready=goal>0 && Progress(requestIndex,journal)-baseline>=goal;
            if(!skip && goal>0 && !ready)return "Finish this request first.";
            int grant=0;
            if(ready)
            {
                grant=MarineRules.Current.requestRP*tier;
                Earn(grant);
                contracts++;
            }
            if(goal>0 || skip)requestIndex=(requestIndex+1)%(tier>=3 && depth>=15?5:4);
            baseline=Progress(requestIndex,journal);
            goal=requestIndex>=3?1:Math.Min(4,1+Math.Min(tier-1,(int)(depth/18)));
            return ready?$"Research complete   ·   +{grant} RP. New request posted.":tasks[requestIndex]+"   ·   No deadline";
        }
    }
}

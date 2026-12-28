using System;
using System.Collections.Generic;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    [Serializable] internal sealed class MarineRules
    {
        [Serializable] internal sealed class Branch
        {
            public string name,benefit;
            public int tier,cost,max,requires;
        }
        public int[] storage,offlineHours,hourlyLimit,meshUses,siteWait,meshDepth;
        public float salvageChance,wreckChance,dangerChance,stormChance;
        public float SalvageChance(bool wreck,bool danger,bool storm)=>Mathf.Clamp(
            salvageChance+(wreck?wreckChance:0)+(danger?dangerChance:0)+(storm?stormChance:0),0,.8f);
        public float[] meshBoost;
        public float dollars,mutate;
        public int passiveMinutes,recoveryMinutes,broodMinutes,restMinutes;
        public Branch[] research;
        [Serializable] internal sealed class Predator
        {
            public string name;
            public int price,research;
            public float size;
        }
        public Predator[] predators;
        public int linePrice,awardRP,requestRP;
        public int[] goals;
        public float window,restraint;
        static MarineRules rules;
        public static MarineRules Current=>rules??=JsonUtility.FromJson<MarineRules>(
            Resources.Load<TextAsset>("Haven/MarineRules").text);
    }

    [Serializable] internal sealed partial class MarineLog
    {
        // One-based predator codes. Only landed specimens can be transferred.
        public int lines=1,landed,encounters,predatorKinds,conservation;
        public string towId;
        public bool aboard;
        public List<Exhibit> sanctuary=new();
        public int rescued,salvaged,mesh,uses;
        public int points,revision,awards,studies;
        public int[] ranks=new int[7];
        public long settled;
        public double bank,progress;
        public int Rank(int i)=>ranks!=null && (uint)i<ranks.Length?ranks[i]:0;
        public void Earn(int amount)=>points=(int)Math.Min(int.MaxValue,(long)points+amount);
        public string Lock(int i,int tier)
        {
            var branch=MarineRules.Current.research[i];
            if(tier<branch.tier)return $"House level {branch.tier}";
            if(branch.requires>=0 && Rank(branch.requires)==0)return "First learn "+MarineRules.Current.research[branch.requires].name;
            return Rank(i)>=branch.max?"Fully researched":null;
        }
        public int Cost(int i)=>MarineRules.Current.research[i].cost*(Rank(i)+1);
        public bool Buy(int i,int tier)
        {
            if((uint)i>=MarineRules.Current.research.Length || Lock(i,tier)!=null || points<Cost(i))return false;
            if(ranks==null || ranks.Length<7)Array.Resize(ref ranks,7);
            points-=Cost(i);
            ranks[i]++;
            return true;
        }

        internal readonly struct Rate
        {
            public readonly int limit,unique;
            public readonly float hourly,research;
            public readonly string best;
            public Rate(int cap,int kinds,float cash,float rp,string star)
            {limit=cap;unique=kinds;hourly=cash;research=rp;best=star;}
        }
        public Rate Income(HarborLog h,Func<string,ItemDefinition> resolve)
        {
            var rules=MarineRules.Current;
            int tier=Mathf.Clamp(h.Tier-1,0,3);
            float total=0,peak=0;
            string highest="No live exhibits";
            var count=new Dictionary<string,int>();
            foreach(var e in h.tank)
            {
                if(e.replica || e.aquarium<=0 || Nursing(e.fish.exhibitId))continue;
                var kind=resolve(e.species);
                if(!kind || !kind.IsFish)continue;
                var f=e.fish;
                count.TryGetValue(e.species,out int n);
                count[e.species]=++n;
                float score=(1+.35f*(int)kind.Rarity+.12f*Mathf.Clamp(f.length,0,4)+
                    .003f*Mathf.Min(kind.Price(.45f,0),100))*(f.mutation>0?1.3f:1)*
                    f.ConditionValue*(f.origin==2?.12f:1)*HabitatBonus(e);
                total+=score/n;
                if(score>peak){peak=score;highest=kind.DisplayName;}
            }
            float bonus=(1+.12f*tier)*(1+.025f*Math.Min(6,HarborLog.Bits(awards)));
            if(sanctuary!=null)total+=2*sanctuary.Count;
            return new Rate(rules.storage[tier],count.Count,
                Mathf.Min(rules.hourlyLimit[tier],total*rules.dollars*bonus),
                total>0?Mathf.Min(4,1+.15f*count.Count+.04f*total):0,highest);
        }
        public int habitat;
        internal static int HomeZone(FishCatch f)=>Zone(f.depth);
        float HabitatBonus(Exhibit e)=>HomeZone(e.fish)==habitat?1.25f:1;
        internal bool Settle(HarborLog h,long now,Func<string,ItemDefinition> resolve,bool force=false)
        {
            // This clock only runs on the authority. Rollback never reopens a paid interval.
            long delta=now-settled;
            if(delta<=0 || (!force && delta<30))return false;
            var rules=MarineRules.Current;
            int elapsed=settled<=0?0:(int)Math.Min(delta,3600L*rules.offlineHours[Mathf.Clamp(h.Tier-1,0,3)]);
            settled=now;
            if(elapsed==0)return true;
            var rate=Income(h,resolve);
            bank=Math.Min(rate.limit,bank+rate.hourly*elapsed/3600.0);
            progress+=rate.research*elapsed/(60.0*Math.Max(1,rules.passiveMinutes));
            int rp=(int)progress;
            if(rp>0){Earn(rp);progress-=rp;}
            Advance(h,elapsed);
            return true;
        }
        public int artVersion,honor;
        public bool Earned(int trophy)=>trophy switch
        {
            0=>true,
            1=>rescued>0 || conservation>0,
            2=>encounters>0,
            3=>contracts>0 || awards!=0,
            _=>false
        };
        void Advance(HarborLog h,int elapsed)
        {
            int interval=Math.Max(1,MarineRules.Current.recoveryMinutes*60);
            foreach(var e in h.tank)
            {
                if(e.replica || e.fish.condition is not (1 or 2))continue;
                e.fish.healing+=elapsed;
                while(e.fish.healing>=interval && e.fish.condition>0)
                {
                    e.fish.healing-=interval;
                    e.fish.condition--;
                    artVersion++;
                }
            }
            cooldown=Math.Max(0,cooldown-elapsed);
            foreach(var bed in Broods)bed.seconds=Math.Max(0,bed.seconds-elapsed);
        }
    }

    public partial struct FishCatch
    {
        public int healing;
        public string State=>condition switch {1=>"Injured",2=>"Severely injured",3=>"Perfect",_=>"Healthy"};
        public float ConditionValue=>condition==2?.55f:condition==1?.78f:condition==3?1.1f:1;
    }
    public sealed partial class FishingProfile
    {
        internal MarineLog replicaResearch;
        internal void SyncLab(MarineLog update)
        {
            var prior=replicaResearch;
            replicaResearch=update;
            if(prior?.mesh!=update.mesh || prior?.uses!=update.uses)NetChanged?.Invoke();
        }
        internal void FitMesh(int grade)
        {
            Study.mesh=grade;
            Study.uses=MarineRules.Current.meshUses[grade-1];
            NetChanged?.Invoke();
            Save();
        }
        internal MarineLog Study=>replicaResearch??Harbor.Lab;
        internal void WearMesh()
        {
            if(OnlineCargo!=null || Study.uses<=0)return;
            if(--Study.uses==0)Study.mesh=0;
            NetChanged?.Invoke();
            Save();
        }
        internal int Research(int i)=>(replicaResearch??data?.harbor?.marine)?.Rank(i)??0;
        internal string ResearchOrder(int command,int n,Func<string,ItemDefinition> resolve,int second=0)
        {
            var h=Harbor;
            var log=h.Lab;
            switch(command)
            {
                case 30:
                    return log.Pair(h,n,second,resolve);
                case 31:
                    return log.FinishBrood(h,n);
                case 32:
                    if(!log.CanClaim(n,h,Journal))return "Check your discoveries.";
                    log.awards|=1<<n;
                    log.Earn(MarineRules.Current.awardRP);
                    log.artVersion++;
                    return "Survey completed. Research and sponsor bonus awarded.";
                case 34:
                    if(!log.Earned(n))return "Earn this trophy first.";
                    log.honor=n;log.artVersion++;
                    return n==0?"Trophy stored.":"Trophy displayed on your desk.";
                case 33:
                    return log.Commission(n==1,h.Tier,DepthLimit,Journal);
                case 29:
                    if(h.Tier<2 || n<0 || n>3 || (h.Tier==2 && n>1))return "Upgrade your house to unlock this habitat.";
                    log.habitat=n;log.artVersion++;
                    return "Habitat changed. Compatible species earn 25% extra.";
                case 26:
                    if(log.landed<=0 || !log.aboard)return "Bring your catch aboard first.";
                    var target=MarineRules.Current.predators[log.landed-1];
                    if(n==0)
                    {
                        if(data.balance>long.MaxValue-target.price)return "Wallet full.";
                        Credit(target.price);
                    }
                    else if(n==1){log.conservation++;log.Earn(target.research);}
                    else if(n==2)
                    {
                        log.sanctuary??=new List<Exhibit>();
                        if(h.Tier<3 || log.sanctuary.Count>=(h.Tier==4?2:1))return "Upgrade the house or free a research tank.";
                        log.sanctuary.Add(new Exhibit(target.name,new FishCatch{specimenId=log.towId,length=target.size,origin=3,studied=true})
                            {aquarium=log.landed});
                        log.artVersion++;log.Earn(target.research/2);
                    }
                    else return "Choose a destination.";
                    log.towId=null;log.landed=0;log.aboard=false;
                    return n==0?$"Sold for ${target.price}":n==1?$"Released. +{target.research} RP":"Transferred to the sanctuary.";
                case 27:
                    int price=MarineRules.Current.linePrice;
                    if(log.lines>=3 || Balance<price)return "Check your supplies or balance.";
                    data.balance-=price;log.lines++;
                    return "Restraint line packed.";
                case 28:
                    if(log.sanctuary==null || (uint)n>=log.sanctuary.Count)return "Tank empty.";
                    if(!log.Rehearsal.Return(log.sanctuary[n],Expedition.voyages))
                        return "Reopen Rehearse. Finish the pass or press X to stop it, then check the release site.";
                    log.sanctuary.RemoveAt(n);log.artVersion++;log.conservation++;
                    return "Returned to the ocean.";
                case 21:
                    int cash=(int)log.bank;
                    if(cash<=0 || data.balance>long.MaxValue-cash)return "No whole dollars available yet.";
                    data.balance+=cash;
                    log.bank-=cash;
                    return $"Collected ${cash:N0} from your exhibits.";
                case 22:
                    if(!log.Buy(n,h.Tier))return "Check your research points, house and prerequisites.";
                    return MarineRules.Current.research[n].name+" improved.";
                case 23:
                    var e=h.tank.Find(x=>!x.replica && x.fish.exhibitId==n);
                    if(e==null || e.fish.studied || !resolve(e.species))return "Choose an unstudied live fish.";
                    e.fish.studied=true;
                    int rp=2+(int)resolve(e.species).Rarity+Research(6)+(e.fish.mutation>0?3:0);
                    log.Earn(rp);log.studies++;
                    return $"Specimen recorded. +{rp} RP";
            }
            return "Select a study.";
        }
    }
}

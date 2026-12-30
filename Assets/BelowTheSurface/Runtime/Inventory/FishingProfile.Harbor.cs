using System;
using System.Linq;
using System.Collections.Generic;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    public partial struct FishCatch
    {
        public int exhibitId;
        public byte mutation,passage,fishingSeason;
        public bool scarred;
        internal static readonly string[] Morphs={"","Albino","Melanistic","Golden","Bioluminescent","Crystal","Spectral","Celestial"};
        internal string Prefix => (passage==2?"Rust ":passage==3?"Halo ":"")+(condition!=0?State+" ":"")+(origin==2?"Bred ":"")+(scarred?"Scarred ":"")+(mutation>0 && mutation<Morphs.Length?Morphs[mutation]+" ":"");
        // Disjoint intervals out of 10,000. Only newly landed wild specimens roll.
        internal void RollMutation(int roll)
        {
            mutation=(byte)(roll<1?7:roll<3?6:roll<7?5:roll<17?4:roll<37?3:roll<77?2:roll<177?1:0);
            if(mutation>0)price=(int)Math.Min(int.MaxValue,(long)price*(2+mutation));
        }
    }

    [Serializable] internal sealed class Exhibit
    {
        internal const byte CrewOrigin=4;
        public string species;
        public int aquarium; // One-based, zero in saves from before housing.
        public FishCatch fish;
        public bool outdoors;
        public bool replica; // Journal displays have no inventory or sale value.
        public string lender; // Saved locally for reconnects. Never sent to other players.
        // Origin is public so clients can distinguish copies after lender redaction.
        internal bool CrewDisplay=>replica && fish.origin==CrewOrigin;
        internal string DisplayType(ItemDefinition kind)=>CrewDisplay?"Crew display":replica?"Journal display":fish.Grade(kind);
        internal Exhibit PublicDisplay()
        {
            if(string.IsNullOrEmpty(lender))return this;
            var copy=(Exhibit)MemberwiseClone();
            copy.lender=null;
            return copy;
        }
        internal Exhibit(string key,FishCatch specimen){species=key;fish=specimen;}
    }

    [Serializable] internal sealed class PassageTag
    {
        public Exhibit catchData;
        public string owner;
        public long released;
        public float original;
        public Vector3 origin;
        internal FishCatch Grown(long now)
        {
            var fish=catchData.fish;
            float days=Mathf.Clamp((now-released)/86400f,0,60);
            fish.length=Mathf.Min(100,original*(1+.55f*(1-Mathf.Exp(-days*.16f))));
            fish.scarred|=days>=3 && (released%3)==0;
            return fish;
        }
    }

    [Serializable] internal sealed class RecoveredPart
    {
        public int ticket,part,grade;
        internal string Name=>PetrelSurvey.Names[part];
        internal int Price=>PetrelSurvey.Value(grade,part);
    }

    [Serializable] internal sealed partial class HarborLog
    {
        public int tideStamps,safeReturns,crewXp,crewDay,crewToday;
        public TideVault petrel;
        public int petrelSeed;
        public int spratBest,bellBest,swimBest;
        public bool sawMidnight,trackMine,trackReef,reefRead;
        public int reefSeed,morrowRecords,watches;
        public int recoveredFilm; // Gannet and Petrel. The original Morrow puzzle keeps its own three bits.
        internal int LostFrames=>Bits(recoveredFilm&3)+((morrowRecords&4)!=0?1:0);
        internal string CameraHint=>(recoveredFilm&2)==0?"A lens glints on the Petrel deck, right of the three dials.":
            (recoveredFilm&1)==0?"Follow the gold diamonds. Check the rail just before the ore cart.":
            (morrowRecords&4)==0?"At Morrow, look for a lens wedged behind the last moving rib.":
            "Open J → Clues. Compare the brass helmets in all three exposures.";
        public bool trackMorrow;
        public bool coil,longCoil,fineCoil;
        public const int FullBattery=90;
        public int battery;
        public bool jacket,cartridge;
        // Start of the last 45-second spring visit, in UTC milliseconds.
        // Only the original connection can draw its unused pulses.
        public long springVisit;
        public int haulSerial;
        public GalleyLog galley;
        public GalleyLog Kitchen=>galley??=new GalleyLog();
        public int museum,museumRevision;
        public string showFish;
        public PetrelCabinet cabinet=new();
        public PetrelCabinet Cabinet=>cabinet??=new PetrelCabinet();
        public List<RecoveredPart> recovered=new();
        public List<RecoveredPart> haul=>recovered??=new();
        public bool petrelChart,trackPetrel,returnPlan,returnComputer;
        // Return a projection for immediate serialization. Never edit lists
        // through this copy. Local campaigns stay on the host and only the
        // active PackRun on the berth is used by a visitor.
        internal HarborLog ForNetwork(bool own)
        {
            var view=(HarborLog)MemberwiseClone();
            view.campaigns=null;
            view.loft=loft?.Project(own);
            if(tank!=null && tank.Any(e=>!string.IsNullOrEmpty(e.lender)))
                view.tank=tank.Select(e=>e.PublicDisplay()).ToList();
            if(own)return view;
            // Visitors see solved badges. The host alone replays saved proofs to answer hints.
            view.stageBook=stageBook==null?null:new Playbill{clear=stageBook.clear};
            // Shared charts live on the atlas. The sighting sketch, dispatch
            // times, cargo orders and ferry receipts are the pilot's own.
            view.pilotBook=null;
            // The other diver renders the rack, but the release time,
            // target coordinates and answers belong to the field notebook.
            if(rails?.survey!=null)view.rails=new DeckBook{cards=rails.cards,revision=rails.revision};
            view.springVisit=0;
            view.kept=null;
            view.bottle=null;
            view.recovered=null;
            view.offing=null;
            view.galley=galley?.ForDisplay();
            return view;
        }
        public bool Charted(TideVault v)=>v!=null && petrelChart && petrelSeed==v.seed;
        internal bool HasTracing(TideVault v)=>v is {open:true} && Charted(v) && !returnComputer && !returnPlan;
        public MarineLog marine=new();
        public MarineLog Lab=>marine??=new MarineLog();
        public List<Exhibit> tank=new(),kept=new();
        // A second Estate-sized collection can wait ashore even when every tank is full.
        public const int KeepLimit=100;
        public PassageTag tag;
        public string news="";
        public int decor, fleet, vessel, paint, morphs, electric, treasures, crowns, perfect, cups, title, charts, pages, events, openings;
        public int adminTitles; // Explicit cosmetic admin awards, never fabricated earned counters.
        public long season;
        public int score,weekWins;
        public bool beyond;
        public int house,serial;
        public int Tier=>Math.Max(1,house);
        public HousePlan Plan=>HousePlan.Get(Tier,Owns(3))??HousePlan.Get(1,Owns(3));
        public int capacity=>Plan.Capacity;
        public int Count(int id)=>tank.Count(e=>e.aquarium==id);
        internal HashSet<string> PersonalSpecies()=>tank.Where(e=>e.aquarium>0 && !e.CrewDisplay).Select(e=>e.species).ToHashSet();
        public int Available(int preferred=0)
        {
            return Fitting(preferred,.01f);
        }
        public void Arrange()
        {
            tank??=new List<Exhibit>();
            kept??=new List<Exhibit>();
            if(Plan.tier!=Tier)return; // Leave newer saves intact if an asset is missing.
            var used=new int[Plan.tanks.Length];
            var ids=new HashSet<int>();
            // Preserve every valid existing ID across the display and reserve.
            // The serial is a high-water mark, not another specimen.
            foreach(var e in tank.Concat(kept))serial=Math.Max(serial,e.fish.exhibitId);
            foreach(var e in tank.Concat(kept))
            {
                if(!e.replica)e.fish.Identify();
                if(e.fish.exhibitId>0 && ids.Add(e.fish.exhibitId))continue;
                e.fish.exhibitId=++serial;
            }
            bool Place(Exhibit e,int index)
            {
                float length=e.fish.length;
                if((uint)index>=used.Length || !float.IsFinite(length) || length<=0 ||
                   length>Limit(Plan,index) || used[index]+Spaces(length)>Plan.tanks[index].slots)return false;
                used[index]+=Spaces(length);
                e.aquarium=index+1;
                return true;
            }
            // Honour valid assignments first. Earlier saves may have a giant
            // in a small room. Keep the same exhibit, including its nursery
            // history, accessible off display until a larger tank is available.
            foreach(var e in tank)if(!Place(e,e.aquarium-1))e.aquarium=0;
            foreach(var e in tank)
                if(e.aquarium==0)
                    for(int i=0;i<used.Length;i++)if(Place(e,i))break;
        }
        public static readonly string[] titles={"Diver","Storm Chaser","Guardian Slayer","Treasure Hunter","Marine Biologist","The Untouchable","Golden Hook","King of the Deep","Ocean Legend","Regatta Champion","Keeper of the Signal"};
        public static readonly string[] fleetNames={"Clipper","Corsair","Survey","Icebow","Nautilus"};
        public static readonly string[] styleNames={"Copper lighthouse","Hibiscus gardens","Lantern pier","Lagoon filtration","Captain's table","Pearl figurehead"};
        public static readonly int[] costs={4500,1800,2600,12500,4200,9500,22000,42000,65000,93000,140000};
        public int Progress(int id,int count,int catalog)=>id switch
        {
            1=>electric,2=>Bits(crowns),3=>treasures,4=>count,5=>Bits(perfect),6=>(morphs>>2)&1,
            7=>Bits(pages),8=>(crowns==127 && pages==127 && count>=catalog && morphs==127 && events==127 && openings>0)?1:0,
            9=>cups,10=>openings,_=>1
        };
        public int Need(int id,int catalog)=>id switch {1=>100,2 or 5 or 7=>7,3=>100,4=>Math.Max(1,catalog),_=>1};
        internal bool AdminTitle(int index)=>index>0 && (uint)index<titles.Length && (adminTitles&(1<<index))!=0;
        public static int Bits(int mask){int n=0;for(;mask>0;mask>>=1)n+=mask&1;return n;}
        public bool Owns(int i)=>i<6?(decor&(1<<i))!=0:(fleet&(1<<(i-6)))!=0;
    }

    public sealed partial class FishingProfile
    {
        internal HarborLog Harbor
        {
            get
            {
                var h=data.harbor??=new HarborLog();
                h.tank??=new List<Exhibit>();
                h.kept??=new List<Exhibit>();
                if(h.returnComputer)h.returnPlan=true;
                return h;
            }
        }
        internal string UsePart(int action,int ticket)
        {
            var h=Harbor;
            if(h.haul.Count==0 || h.haul[0].ticket!=ticket)return "The rack changed. Review the next part.";
            if(h.Bound(ticket))return "This part is sealed for your expedition.";
            var item=h.haul[0];
            string result;
            if(action==43)
            {
                if(OnlineGearPurchase!=null)return "Sales are unavailable in this session.";
                Credit(item.Price);
                result=$"Sold {item.Name} for ${item.Price}.";
            }
            else if(action==44 && !h.longCoil)
            {
                h.longCoil=true;
                result="Coil range now 16 m.";
            }
            else if(action==45 && !h.fineCoil)
            {
                h.fineCoil=true;
                result="Wider signal response and material identification fitted.";
            }
            else if(action==50 && !Expedition.scooter && h.returnComputer)
            {
                data.expedition.scooter=true;
                h.battery=HarborLog.FullBattery;
                result="Scooter in pack. Drag it to slots 1–3 and swim forward.";
            }
            else if(action==51 && h.returnComputer && !h.cartridge)
            {
                h.jacket=h.cartridge=true;
                result="One charge fitted. Hold L to inflate, tap L to vent.";
            }
            else return "Already fitted.";
            h.haul.RemoveAt(0);
            if(action==50 && !inventory.ReconcileWeapons(Expedition.knife,Expedition.spear,true))NetChanged?.Invoke();
            Save();
            if(action==43)Sold?.Invoke();
            return result;
        }
        internal Func<string> VaultBearing, IceBearing;
        internal Func<Vector3?> PetrelTarget;
        internal void SaveHarbor()=>Save();
        internal int cupMode=-1, cupScore, eventGoal=-1, eventProgress;
        internal bool trial;
        internal long trialBits;
        internal long HuntBits(LegendHunt hunt)=>trial && trialHunt==hunt ? trialBits : Relics;
        internal LegendHunt trialHunt;
        internal void NoteSpecimen(FishCatch fish)
        {
            var h=Harbor;
            if(fish.fishingSeason is >0 and <=4)h.tideStamps|=1<<(fish.fishingSeason-1);
            if(fish.passage==3)h.tideStamps|=16;
            if(fish.passage==2)h.tideStamps|=32;
            if(fish.electrified||fish.gale)h.electric++;
            if(fish.mutation>0)h.morphs|=1<<(fish.mutation-1);
            int points=cupMode switch
            {
                0=>Mathf.RoundToInt(fish.length*100),1=>fish.SalePrice,2=>Mathf.FloorToInt(fish.depth),
                3=>fish.mutation*10+HarborLog.Bits(fish.WeatherKey)+1,4=>cupScore+1,_=>0
            };
            cupScore=Math.Max(cupScore,points);
            if(eventGoal switch {0=>fish.bloodMoon,1=>fish.depth<15,2=>fish.depth>=30,
                3=>fish.depth>=12,4=>fish.iced,5=>fish.depth>=20,6=>fish.corrupted,_=>false})eventProgress++;
        }
        internal bool BuyHarbor(int id)
        {
            if(id==3 && Harbor.Tier!=1 || (uint)id>=HarborLog.costs.Length || Harbor.Owns(id) || Balance<HarborLog.costs[id] || OnlineCargo!=null)return false;
            data.balance-=HarborLog.costs[id];
            if(id<6)Harbor.decor|=1<<id;
            else {Harbor.fleet|=1<<(id-6);Harbor.vessel=id-5;}
            Save();
            Sold?.Invoke();
            return true;
        }
        // Keep both PlayerPrefs entries in memory until the inventory event has staged
        // its half of the transfer. Save flushes the pack and the profile together.
        internal bool StagingExhibit {get;private set;}
        bool CommitExhibit(Func<bool> change,bool fromHold=false,bool galley=false,Action onRevert=null)
        {
            if(StagingExhibit || OnlineCargo!=null)return false;
            var h=Harbor;
            var oldKitchen=galley?h.Kitchen.Copy():null;
            var wallet=data.balance;
            var earnings=data.earned;
            var before=h.tank.ToList();
            var kept=h.kept.ToList();
            int serial=h.serial;
            var storage=fromHold?Cargo.contents.ToList():null;
            int version=fromHold?Cargo.revision:0;
            int selected=inventory.SelectedIndex;
            var slots=inventory.Slots.Select(s=>new InventorySlot(s.Item,s.Quantity,s.Catches)).ToArray();
            StagingExhibit=true;
            try
            {
                if(!change())return false;
                Save();
                return true;
            }
            catch(Exception e)
            {
                onRevert?.Invoke();
                if(galley){h.galley=oldKitchen;data.balance=wallet;data.earned=earnings;}
                h.tank=before;
                h.kept=kept;
                h.serial=serial;
                if(storage!=null){Cargo.contents=storage;Cargo.revision=version;}
                try{inventory.ApplyNetworkSlots(slots,selected);Save();}
                catch(Exception nested){Debug.LogError(nested);}
                Debug.LogWarning("Exhibit transfer reverted. "+e.Message);
                return false;
            }
            finally{StagingExhibit=false;}
        }
        internal bool ExhibitCatch(int slot,int target)
        {
            var selected=inventory.SelectedSlot;
            var h=Harbor;
            if(slot!=inventory.SelectedIndex || selected==null || selected.Catches.Count==0 ||
                !selected.Item || !selected.Item.IsFish || h.Plan.tier!=h.Tier || target<1 ||
                h.Fitting(target,selected.HeldLength)==0)return false;
            var specimen=selected.HeldCatch;
            if(!float.IsFinite(specimen.length) || specimen.length<=0)return false;
            if(specimen.exhibitId<=0 || h.tank.Concat(h.kept).Any(e=>e.fish.exhibitId==specimen.exhibitId))specimen.exhibitId=++h.serial;
            h.serial=Math.Max(h.serial,specimen.exhibitId);
            return CommitExhibit(()=>{
                h.tank.Add(new Exhibit(selected.Item.ItemId,specimen){aquarium=target});
                inventory.DropOneFish();
                return true;
            });
        }
        // A crewmate lends the appearance only. Nothing crosses inventories,
        // so a disconnect or rollback can never duplicate a sellable catch.
        internal bool DisplayCrewFish(string lender,ItemDefinition species,FishCatch source,int target)
        {
            var h=Harbor;
            if(string.IsNullOrEmpty(lender) || !species || !species.IsFish || !species.HasModel ||
                !float.IsFinite(source.length) || source.length<=0 || target<1 ||
                h.Plan.tier!=h.Tier || h.Fitting(target,source.length)!=target || h.serial==int.MaxValue ||
                h.tank.Any(e=>e.lender==lender && e.species==species.ItemId && e.aquarium>0))return false;
            return CommitExhibit(()=>{
                var fish=new FishCatch
                {
                    exhibitId=++h.serial,origin=Exhibit.CrewOrigin,length=source.length,mutation=source.mutation,scarred=source.scarred,
                    condition=source.condition,stormTint=source.stormTint,iced=source.iced,gale=source.gale,
                    bloodMoon=source.bloodMoon,electrified=source.electrified,corrupted=source.corrupted
                };
                h.tank.Add(new Exhibit(species.ItemId,fish){replica=true,aquarium=target,lender=lender});
                return true;
            });
        }
        internal bool Retrieve(int index,ItemDefinition species)
        {
            var h=Harbor;
            if(!species || (uint)index>=h.tank.Count || h.tank[index].species!=species.ItemId || h.Lab.Nursing(h.tank[index].fish.exhibitId))return false;
            return CommitExhibit(()=>{
                if(!h.tank[index].replica && !inventory.RecoverFish(species,h.tank[index].fish))return false;
                h.tank.RemoveAt(index);
                return true;
            });
        }

        internal bool BuyHouse(HousePlan next)=>ChangeHouse(next,false);
        internal bool GrantDevHouse(HousePlan next)=>CanDevGrant && ChangeHouse(next,true);
        bool ChangeHouse(HousePlan next,bool grant)
        {
            var h=Harbor;
            if(next==null || (grant?next.tier<=h.Tier:next.tier!=h.Tier+1) || next!=HousePlan.Get(next.tier) || OnlineCargo!=null ||
                !grant && next.price>Balance || StagingExhibit)return false;
            int old=h.house;
            var assignments=h.tank.Select(e=>e.aquarium).ToArray();
            var balance=data.balance;
            try
            {
                h.house=next.tier;
                h.Arrange();
                if(!grant)data.balance-=next.price;
                Save();
            }
            catch(Exception e)
            {
                data.balance=balance;
                h.house=old;
                for(int k=0;k<assignments.Length;k++)h.tank[k].aquarium=assignments[k];
                try{Save();}catch(Exception nested){Debug.LogError(nested);}
                Debug.LogWarning("House purchase reverted. "+e.Message);
                return false;
            }
            Sold?.Invoke();
            return true;
        }
    }
}

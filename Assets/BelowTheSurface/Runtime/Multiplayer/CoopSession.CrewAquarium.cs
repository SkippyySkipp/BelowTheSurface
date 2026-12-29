using System;
using System.Linq;
using BelowTheSurface.Inventory;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        const int CrewJournal=125,CrewKept=126,CrewHeld=127,CrewRemove=128,CrewReef=129;
        string LendReef(Peer peer,CoopInput order)
        {
            var actor=peer.Harbor.card;
            int style=order.specimen,number=order.aquarium;
            if(!TryCrewLodge(actor,out var lodge) || order.rescueTarget!=lodge.id ||
                !peer.Diver.Profile.AtHarbor || peer.Diver.Motor.IsSwimming || actor.seat!=peer.Seat ||
                number<1 || number>lodge.book.Plan.tanks.Length || (uint)style>=HarborLog.ReefNames.Length ||
                lodge.reefTurn!=order.cargoRevision || actor.book.reefRevision!=order.revision)
                return "Check the crew tank again.";
            int sponsor=lodge.Sponsor(number);
            if(lodge.book.ReefAt(number)!=0 || (sponsor!=0 && sponsor!=actor.id))
                return "This tank is decorated. Choose an empty one.";
            if(style==0)
            {
                if(sponsor!=actor.id)return "Choose one of your decorations.";
                lodge.SetLoan(number,0,0);
                return "Your decoration is back in your collection.";
            }
            if(!actor.book.UnlockedReef(style))
            {
                string message=peer.Diver.Profile.DressReef(1,style,order.revision,true);
                if(!actor.book.UnlockedReef(style))return message;
            }
            lodge.SetLoan(number,style,actor.id);
            return HarborLog.ReefNames[style]+" on loan until you leave the crew.";
        }
        const int CrewTankPage=7,CrewResidentsPage=8;

        // Only the host knows who contributed each display. Replicate the local
        // handles on the contributor's card, never an account key on the tank.
        void RefreshCrewDisplays(Peer diver)
        {
            var card=diver.Harbor.card;
            if(string.IsNullOrEmpty(diver.Identity) || !TryCrewLodge(card,out var lodge))
            {
                card.crewDisplays=null;
                return;
            }
            card.crewDisplays=lodge.book.tank.Where(e=>e.replica && e.lender==diver.Identity)
                .Select(e=>e.fish.exhibitId).ToArray();
        }

        string CrewAquariumOrder(Peer diver,CoopInput request)
        {
            var card=diver.Harbor.card;
            var actor=diver.Diver;
            var key=diver.Identity;
            if(string.IsNullOrEmpty(key) || !actor.Profile.AtHarbor || actor.Motor.IsSwimming ||
                !TryCrewLodge(card,out var lodge) || !InLodge(lodge,actor.Body.position) ||
                request.rescueTarget!=lodge.id || !peers.TryGetValue(lodge.id,out var owner) ||
                !owner.Harbor.arrived || owner.Harbor.card!=lodge || owner.Diver.Profile.Harbor!=lodge.book ||
                card.seat!=diver.Seat || lodge.seat!=owner.Seat)
                return "Step inside your crew’s lodge to share fish.";
            const string changed="The collection changed. Choose the fish again.";
            var h=lodge.book;
            int id=request.specimen,target=request.aquarium;
            if(request.revision!=lodge.tankRevision || request.cargoRevision!=card.tankRevision ||
                (uint)target>h.Plan.tanks.Length)return changed;

            string message;
            if(request.slot==CrewRemove)
            {
                int index=h.tank.FindIndex(e=>e.replica && e.lender==key && e.fish.exhibitId==id);
                if(index<0 || !owner.Diver.Profile.Retrieve(index,Resolve(h.tank[index].species)))return changed;
                message="Your crew display was taken down.";
            }
            else
            {
                // Resolve all measurements and appearance from the caller's actual
                // catches. The network request only identifies a record to look up.
                FishCatch fish;
                ItemDefinition kind;
                switch(request.slot)
                {
                    case CrewJournal:
                        var record=actor.Profile.Journal.FirstOrDefault(r=>r.speciesId==request.identity && r.caught>0);
                        if(record==null)return changed;
                        kind=Resolve(record.speciesId);
                        fish=new FishCatch{length=record.longest};
                        break;
                    case CrewKept:
                        var entry=card.book.kept.Find(e=>!e.replica && e.fish.exhibitId==id && e.species==request.identity);
                        if(entry==null)return changed;
                        kind=Resolve(entry.species);
                        fish=entry.fish;
                        break;
                    case CrewHeld:
                        var held=actor.Inventory.SelectedSlot;
                        if(held==null || !held.Item || actor.Inventory.SelectedIndex!=id || held.Catches.Count==0 ||
                            request.identity!=SpecimenKey(held))return changed;
                        kind=held.Item;
                        fish=held.HeldCatch;
                        break;
                    default:return changed;
                }
                if(!kind || !kind.IsFish || !kind.HasModel || !float.IsFinite(fish.length) || fish.length<=0)return changed;
                int tank=h.Fitting(target,fish.length);
                if(tank==0)return h.TankHint(target,fish.length);
                if(h.tank.Any(e=>e.lender==key && e.species==kind.ItemId && e.aquarium>0))
                    return "You already have this species on display in the crew tank.";
                if(!owner.Diver.Profile.DisplayCrewFish(key,kind,fish,tank))return "Couldn’t save the display. Your catch is safe.";
                message=kind.DisplayName+" on display in "+h.Plan.tanks[tank-1].name+". Your original stays with you.";
            }
            lodge.tankRevision++;
            lodge.revision++;
            RefreshCrewDisplays(diver);
            return message;
        }

        void CrewTankRows(Berth actor,Berth lodge,Action<string,string,string,Action,Func<Sprite>> line)
        {
            var h=lodge.book;
            var banks=h.Plan.tanks;
            if((uint)viewTank>banks.Length)viewTank=0;
            int target=viewTank,version=lodge.tankRevision,mine=actor.tankRevision;
            string filter=target==0?"All tanks":banks[target-1].name;
            Filter("Crew tank",CrewTankPage);
            Filter("On display",CrewResidentsPage);
            Tool("My fish",()=>{collectionPage=0;viewTank=0;FirstListing();});
            Filter("Tank decor",6);
            Tool(filter+(banks.Length>1?"  ›":""),()=>{
                viewTank=(target+1)%(banks.Length+1);
                FirstListing();
            },false,banks.Length>1,"tank-filter");

            bool inside=CanStudy(actor,local.Body.position);
            void SendChoice(int slot,int id,string species)
            {
                var input=new CoopInput{type="harbor",slot=slot,rescueTarget=lodge.id,revision=version,
                    cargoRevision=mine,aquarium=target,specimen=id,identity=species};
                if(!school.Replica && peers.TryGetValue(MyBerth,out var peer))HarborOrder(MyBerth,peer,input);
                else Send(input);
                nextRefresh=Time.time+.27f;
            }
            bool Yours(Exhibit e)=>e.replica && actor.crewDisplays?.Contains(e.fish.exhibitId)==true;
            if(collectionPage==CrewResidentsPage)
            {
                Guide(inside?"Remove your own display copies. The owner manages the rest of the aquarium.":"Step inside the lodge to change your displays.");
                foreach(var e in h.tank.Where(e=>target==0 || e.aquarium==target).OrderByDescending(Yours))
                {
                    var kind=Resolve(e.species);
                    bool yours=Yours(e);
                    string tank=e.aquarium>0 && e.aquarium<=banks.Length?banks[e.aquarium-1].name:"In reserve";
                    line(kind?kind.DisplayName:"Species unavailable",$"{tank}   ·   {e.fish.length*100:0} cm   ·   {(yours?"Your display":"Crew collection")}",
                        yours?"Remove":"On display",inside && yours?()=>SendChoice(CrewRemove,e.fish.exhibitId,null):null,
                        kind?()=>e.fish.Portrait(kind):null);
                }
                return;
            }

            Guide(!inside?"Step inside the lodge to share fish.":$"{h.Room(target)} spaces free   ·   Share a display copy with your crew. Your catch stays yours.");
            var shared=h.tank.Where(e=>e.aquarium>0 && Yours(e)).Select(e=>e.species).ToHashSet();
            void Offer(ItemDefinition kind,FishCatch fish,string source,int slot,int id,string key)
            {
                if(!kind || !kind.IsFish || !kind.HasModel || !float.IsFinite(fish.length) || fish.length<=0)return;
                bool shown=shared.Contains(kind.ItemId);
                bool fits=h.Fitting(target,fish.length)!=0;
                string detail=$"{source}   ·   {fish.length*100:0} cm   ·   ";
                detail+=fits || shown?HarborLog.SpaceText(fish.length):h.TankHint(target,fish.length);
                line(kind.DisplayName,detail,shown?"On display":fits?"Share copy":"No room",
                    inside && !shown && fits?()=>SendChoice(slot,id,key):null,()=>fish.Portrait(kind));
            }
            var held=local.Inventory.SelectedSlot;
            if(held?.Item && held.Catches.Count>0)
                Offer(held.Item,held.HeldCatch,"In hand",CrewHeld,local.Inventory.SelectedIndex,SpecimenKey(held));
            foreach(var e in actor.book.kept)
                if(!e.replica)Offer(Resolve(e.species),e.fish,"Kept",CrewKept,e.fish.exhibitId,e.species);
            foreach(var record in local.Profile.Journal)
                if(record.caught>0)Offer(Resolve(record.speciesId),new FishCatch{length=record.longest},
                    "Journal",CrewJournal,0,record.speciesId);
        }
    }
}

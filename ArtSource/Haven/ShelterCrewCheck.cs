#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Player;

// Isolated -shelterCrew run. Two real profiles share one host simulation.
public partial class HousingCheck
{
    void VerifyShelterCrew()
    {
        var host=Get(session,"local");
        var originalId=Get(session,"myId");
        var originalMode=Get(session,"steam");
        var players=(IDictionary)Get(session,"peers");
        var cards=(IDictionary)Get(session,"berths");
        var health=motor.GetComponent<PlayerHealth>();
        var starter=book.house;
        float heading=b.heading;
        try
        {
            b.heading=137;
            for(int tier=1;tier<=4;tier++)
            {
                book.house=tier;
                var plan=book.Plan;
                Move(plan.Desk+new Vector3(.76f,-.94f,.88f));
                float before=health.CurrentHealth;
                Call(session,"Shock",1,host);
                Check((bool)Call(session,"LightningShelter",host) && health.CurrentHealth==before,
                    "rotated lodge protects the desk from direct lightning at tier "+tier);
                Move(new Vector3(0,plan.floor+1.3f,1));
                Check((bool)Call(session,"LightningShelter",host),"jumping indoors remains sheltered at tier "+tier);
                if(plan.rooms!=null)
                {
                    foreach(var room in plan.rooms.Where(r=>!r.name.Contains("balcony")))
                    {
                        Move(HousePlan.Point(room.at));
                        Check((bool)Call(session,"LightningShelter",host),"covered room "+tier+" "+room.name);
                    }
                }
                Move(new Vector3(0,plan.floor,-9));
                Check(!(bool)Call(session,"LightningShelter",host),"open pier remains exposed at tier "+tier);
            }
        }
        finally{book.house=starter;b.heading=heading;}

        var visitor=Activator.CreateInstance(peer.GetType(),true);
        var guest=Call(session,"SpawnDiver",1,true);
        var profile=(FishingProfile)Get(guest,"<Profile>k__BackingField");
        var walker=profile.GetComponent<BoatTestPlayer>();
        var pack=profile.GetComponent<PlayerInventory>();
        var body=profile.GetComponent<CharacterController>();
        var mooring=Get(visitor,"Harbor");
        var card=(CoopSession.Berth)Get(mooring,"card");
        var fixture=new GameObject("Shelter crew QA lobby");
        fixture.SetActive(false);
        string identity=Guid.NewGuid().ToString("N");
        Vector3 desk=book.Plan.Desk+new Vector3(.82f,-.94f,.88f);
        void Stand(Vector3 point)
        {
            body.enabled=false;
            walker.transform.position=b.World(point+Vector3.up*.09f);
            body.enabled=true;
            Physics.SyncTransforms();
            walker.SetNetworkState(false,true,0);
            walker.RestoreLook(b.Rotation,0);
        }
        void View(bool visiting)
        {
            Set(session,"local",visiting?guest:host);
            Set(session,"myId",visiting?2:originalId);
        }
        int Point()=>(int)Call(session,"HarborPoint",card,walker.transform.position);
        CoopInput Request(int code,int id=0,string key=null,int target=1)=>new CoopInput
        {
            type="harbor",slot=code,specimen=id,identity=key,aquarium=target,rescueTarget=b.id,
            revision=b.tankRevision,cargoRevision=card.tankRevision
        };
        void Send(CoopInput input)
        {
            Set(mooring,"orderAt",0f);
            Call(session,"HandleInput",2,JsonUtility.FromJson<CoopInput>(JsonUtility.ToJson(input)),null);
        }
        try
        {
            var lobby=fixture.AddComponent<SteamDiveLobby>();
            lobby.enabled=false;
            lobby.Mode=SteamDiveLobby.Voyage.Cooperative;
            Set(session,"steam",lobby);
            profile.Load("shelter-crew-"+identity);
            profile.GuideRequest(FishingProfile.Lesson.Skip);
            profile.SetAdminBalance(250000);
            Set(visitor,"Diver",guest);Set(visitor,"Seat",1);Set(visitor,"Id",2);Set(visitor,"Identity",identity);
            players.Add(2,visitor);
            Call(session,"ArriveAtHarbor",2,visitor);
            View(true);
            Stand(desk);
            long cash=p.Balance,guestCash=profile.Balance;
            Check(card.dock==b.id && !card.planted && Point()==-1 && (bool)Call(session,"CanStudy",card,walker.transform.position),
                "crew uses the same physical desk as the captain");
            CoopInput Loan(int style)=>new CoopInput{type="harbor",slot=129,rescueTarget=b.id,specimen=style,
                aquarium=1,revision=card.book.reefRevision,cargoRevision=b.reefTurn};
            var pearl=Loan(1);
            Send(pearl);Send(pearl);
            guestCash-=HarborLog.ReefPrices[1];
            Check(b.ReefStyle(1)==1 && b.Sponsor(1)==2 && card.book.UnlockedReef(1) && !book.UnlockedReef(1) &&
                card.book.ReefAt(1)==0 && book.ReefAt(1)==0 && p.Balance==cash && profile.Balance==guestCash,
                "guest loan charges the buyer once and leaves both saved layouts alone");
            var view=JsonUtility.FromJson<CoopSession.Berth>(b.Snapshot(false));
            Check(view.ReefStyle(1)==1 && view.Sponsor(1)==2 && view.reefTurn==b.reefTurn,"loan visible to crew");
            // An immediate click on the updated button must survive the
            // general shop cooldown. Replaying it cannot remove the next loan.
            var putAway=Loan(0);
            Set(mooring,"orderAt",Time.unscaledTime+.18f);
            Call(session,"HandleInput",2,putAway,null);
            Check(b.ReefStyle(1)==0 && b.Sponsor(1)==0 && card.book.UnlockedReef(1),"put away loan without losing the purchase");
            Call(session,"HandleInput",2,Loan(1),null);
            Check(b.ReefStyle(1)==0 && profile.Balance==guestCash,"cannot bypass placement throttle");
            Send(Loan(1));
            Send(putAway);
            Check(b.ReefStyle(1)==1 && b.Sponsor(1)==2 && profile.Balance==guestCash,"expired return cannot remove a new loan");
            View(false);
            Set(m,"orderAt",0f);
            Call(session,"HarborOrder",1,peer,new CoopInput{slot=124,specimen=0,aquarium=1,revision=book.reefRevision,cargoRevision=b.reefTurn});
            Check(b.ReefStyle(1)==0 && profile.Balance==guestCash && p.Balance==cash,"captain can clear the borrowed installation without charge");
            View(true);
            var held=new FishCatch(species[0],.53f,4){mutation=3};
            pack.ApplyNetworkSlots(new[]{new InventorySlot(species[0],1,held)},0);
            string heldKey=CoopSession.SpecimenKey(pack.SelectedSlot);
            var hp=profile.GetComponent<PlayerHealth>();
            float before=hp.CurrentHealth;
            Call(session,"Shock",2,guest);
            Check((bool)Call(session,"LightningShelter",guest) && hp.CurrentHealth==before &&
                CoopSession.SpecimenKey(pack.SelectedSlot)==heldKey,"shelter protects guest health and catch from electricity");
            Call(profile,"Record",species[1],new FishCatch(species[1],.44f,6));
            Call(profile,"Record",species[2],new FishCatch(species[2],2.1f,9));
            var kept=new FishCatch(species[3],.72f,7){exhibitId=11};
            card.book.kept.Add(new Exhibit(species[3].ItemId,kept));
            card.book.serial=11;
            Call(session,"UseHarborPoint");
            var panel=(VisualElement)Get(session,"ledger");
            Check((int)Get(session,"chapter")==-1 && panel.Q<Label>("desk-add").text=="Crew aquarium",
                "E opens house choices for a teammate");
            Submit(panel.Q<Button>("desk-plans"));
            Check((int)Get(session,"chapter")==-2 && !panel.Q<Button>("purchase").enabledSelf,
                "teammate can review plans without charging the owner");
            Submit(panel.Q<Button>("house-fish"));
            Check((int)Get(session,"collectionPage")==7 && panel.Query<Button>().ToList().Any(x=>x.text=="Tank decor"),
                "crew aquarium and decor are reachable from house UI");
            var share=panel.Q("entries").Query<Button>().ToList().First(x=>x.text=="Share copy");
            Set(mooring,"orderAt",0f);
            Submit(share);
            Check(book.tank.Count==1 && book.tank[0].species==species[0].ItemId &&
                book.tank[0].fish.mutation==3 && CoopSession.SpecimenKey(pack.SelectedSlot)==heldKey,
                "share button keeps held fish and copies its appearance");
            Call(session,"CloseLedger");
            Stand(new Vector3(0,book.Plan.floor,2.77f));
            Check(Point()==1,"same-team tank glass uses the planted tier");
            Call(session,"UseHarborPoint");
            Check((int)Get(session,"chapter")==1 && (int)Get(session,"viewTank")==1 &&
                (int)Get(session,"collectionPage")==7,"E at tank opens its own crew collection");
            Call(session,"CloseLedger");
            Stand(new Vector3(2.72f,book.Plan.floor,2.32f));
            Check(Point()==-2,"shared collection lectern reachable");
            Stand(desk);
            var first=book.tank.Single();
            Send(Request(127,pack.SelectedIndex,heldKey));
            Send(Request(127,pack.SelectedIndex,"forged"));
            Send(Request(125,key:species[2].ItemId));
            Send(Request(125,key:species[5].ItemId));
            Send(Request(126,11,species[3].ItemId,5));
            var stale=Request(126,11,species[3].ItemId);
            Check(book.tank.Count==1,"duplicate, changed, oversized, unearned and unknown tank submissions refused");
            Send(Request(125,key:species[1].ItemId));
            Send(stale);
            Check(book.tank.Count==2 && book.tank.Last().species==species[1].ItemId,"journal works and simultaneous stale request fails");
            Send(Request(126,11,species[3].ItemId));
            Check(book.tank.Count==3 && book.tank.All(e=>e.replica && e.fish.SalePrice==0 && string.IsNullOrEmpty(e.fish.specimenId)) &&
                card.book.kept.Single().fish.Equals(kept) && pack.FishCount==1 && bag.FishCount==0,
                "zero-value replicas leave both inventories and the reserve unchanged");
            string snapshot=b.Snapshot(false);
            var mirror=JsonUtility.FromJson<CoopSession.Berth>(snapshot);
            var saved=JsonUtility.FromJson(PlayerPrefs.GetString((string)Get(p,"saveKey")),Get(p,"data").GetType());
            var restored=(HarborLog)Get(saved,"harbor");
            Check(!snapshot.Contains(identity) && !b.Snapshot(true).Contains(identity) &&
                restored.tank.All(e=>e.lender==identity) && restored.tank.Count==3 &&
                mirror.tankRevision==b.tankRevision && mirror.book.tank.Select(e=>e.fish.exhibitId)
                    .SequenceEqual(book.tank.Select(e=>e.fish.exhibitId)),"host save retains permissions, network replicas omit account keys");
            mirror.book.tank.Add(new Exhibit(species[5].ItemId,new FishCatch(species[5],5.4f,4)));
            Check(mirror.book.tank[0].DisplayType(species[0])=="Crew display" && mirror.book.PersonalSpecies().Count==0,
                "redacted displays keep their crew label and neither loans nor off-display catches block personal journal fish");
            Check(JsonUtility.FromJson<CoopSession.Berth>(card.Snapshot(true)).crewDisplays.Length==3 &&
                !(JsonUtility.FromJson<CoopSession.Berth>(card.Snapshot(false)).crewDisplays?.Length>0),
                "removal handles sent only to contributor");
            Set(visitor,"Identity",Guid.NewGuid().ToString("N"));
            Send(Request(128,first.fish.exhibitId,identity));
            Set(visitor,"Identity",identity);
            lobby.Mode=SteamDiveLobby.Voyage.Competitive;
            Send(Request(128,first.fish.exhibitId));
            Check(Point()==0 && !(bool)Call(session,"CanStudy",card,walker.transform.position) &&
                (bool)Call(session,"LightningShelter",guest),"opposing visitor has shelter but no house control");
            lobby.Mode=SteamDiveLobby.Voyage.Cooperative;
            Stand(new Vector3(0,book.Plan.floor,-9));
            Send(Request(128,first.fish.exhibitId));
            Check(book.tank.Contains(first),"another identity, competing team or outdoor request cannot remove a display");
            Stand(desk);
            Send(Request(128,first.fish.exhibitId));
            Check(!book.tank.Contains(first) && pack.FishCount==1,"contributor removes only their display copy");
            View(false);Move(desk);
            Act(3,book.tank[0].fish.exhibitId);
            Check(book.tank.Count==1 && bag.FishCount==0 && p.Balance==cash && profile.Balance==guestCash,
                "captain removes a replica without receiving a catch or money");
        }
        finally
        {
            if((bool)Get(session,"ledgerOpen"))Call(session,"CloseLedger");
            View(false);Set(session,"steam",originalMode);
            players.Remove(2);cards.Remove(2);
            profile.gameObject.SetActive(false);
            Destroy(profile.gameObject);Destroy(fixture);
        }
    }
}
#endif

#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using BelowTheSurface.Boats;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

// Run in the disposable Captain project. All writes belong to a new negative slot.
public sealed class CargoRepairCheck : MonoBehaviour
{
    const BindingFlags Fields=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
    static object Get(object target,string name)=>target.GetType().GetField(name,Fields).GetValue(target);
    static void Set(object target,string name,object value)=>target.GetType().GetField(name,Fields).SetValue(target,value);
    static object Call(object target,string name,params object[] args)=>target.GetType().GetMethod(name,Fields).Invoke(target,args);
    static void Check(bool ok,string text)
    {
        if(!ok)throw new Exception(text);
        Debug.Log("CARGO OK "+text);
    }
    public static void Run()
    {
        if(!Application.isBatchMode || Application.companyName!="UnchartedIsolatedQA")
            throw new InvalidOperationException("Disposable Captain project only");
        EditorApplication.delayCall+=()=>EditorApplication.delayCall+=Open;
    }
    static void Open()
    {
        SessionState.SetBool("checkCargoRepair",true);
        EditorSceneManager.OpenScene("Assets/BelowTheSurface/Scenes/OceanTest.unity");
        EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Isolate()
    {
        if(SessionState.GetBool("checkCargoRepair",false))
            DiveDisplay.SaveSlot=-UnityEngine.Random.Range(1000000,1000000000);
    }
    [RuntimeInitializeOnLoadMethod]
    static void Begin()
    {
        if(!SessionState.GetBool("checkCargoRepair",false))return;
        SessionState.EraseBool("checkCargoRepair");
        new GameObject("Cargo QA").AddComponent<CargoRepairCheck>();
    }
    CoopSession session;
    FishingProfile profile;
    PlayerInventory bag;
    FishSchool school;
    BoatPrefab boat;
    string slot,profileKey,bagKey,pending;
    IEnumerator Start()
    {
        for(int n=0;n<10;n++)yield return null;
        try
        {
            Check(DiveDisplay.SaveSlot<=-1000000 && Application.companyName=="UnchartedIsolatedQA","isolated slot");
            session=FindAnyObjectByType<CoopSession>();
            profile=(FishingProfile)Get(Get(session,"local"),"<Profile>k__BackingField");
            bag=profile.GetComponent<PlayerInventory>();
            school=(FishSchool)Get(session,"school");
            boat=profile.Boat;
            slot=DiveDisplay.SlotKey(DiveDisplay.SaveSlot);
            profileKey=slot+".profile.solo";
            bagKey=slot+".inventory";
            pending=FishingProfile.HarborReceipt.Key(slot);
            profile.Load("solo");
            Transfers();
            Kits();
            SharedPrice();
            Previews();
            Drops();
            Debug.Log("CARGO PASS");
            EditorApplication.Exit(0);
        }
        catch(Exception failure){Debug.LogError("CARGO FAIL "+failure);EditorApplication.Exit(1);}
    }
    static void At(FishingProfile p,FishingProfile.Station target)
    {
        var motor=p.GetComponent<BoatTestPlayer>();
        motor.RestoreMotion(p.StationPoint(target),Vector3.zero,0,0,1,null);
        motor.SetNetworkState(false,true,0);
        Check(p.Near(target),"in reach of "+target);
    }
    void Transfers()
    {
        At(profile,FishingProfile.Station.Storage);
        var kind=school.Zones.SelectMany(z=>z.populations).Select(g=>g.species).First(i=>i && i.IsFish);
        var fish=new FishCatch(kind,.73f,14){iced=true,electrified=true};
        bag.ApplyNetworkSlots(new[]{new InventorySlot(kind,1,fish)},0);
        profile.SaveHarbor();
        var before=(profile:PlayerPrefs.GetString(profileKey),bag:PlayerPrefs.GetString(bagKey));
        int version=profile.Cargo.revision,caught=profile.TotalCaught;
        PlayerPrefs.SetString(pending,"busy");
        Check(!profile.CargoAction("deposit",0) && bag.SelectedIndex==0 && bag.SelectedSlot.HeldCatch.Equals(fish) &&
            profile.CargoCount==0 && profile.Cargo.revision==version && PlayerPrefs.GetString(bagKey)==before.bag &&
            PlayerPrefs.GetString(profileKey)==before.profile,"blocked receipt rolls back both live and saved halves");
        PlayerPrefs.DeleteKey(pending);
        Check(profile.CargoAction("deposit",0) && bag.FishCount==0 && profile.Cargo.contents.Single().fish.Equals(fish) &&
            profile.Cargo.revision==version+1 && !profile.CargoAction("deposit",0),"one deposit with identical specimen");
        var stored=(profile:PlayerPrefs.GetString(profileKey),bag:PlayerPrefs.GetString(bagKey));
        Check(profile.CargoAction("withdraw",0) && !profile.CargoAction("withdraw",0) && profile.CargoCount==0 &&
            bag.FishCount==1 && bag.Slots[0].HeldCatch.Equals(fish) && profile.TotalCaught==caught,"withdrawal preserves identity and catch credit");
        var returned=(profile:PlayerPrefs.GetString(profileKey),bag:PlayerPrefs.GetString(bagKey));
        void Replay((string profile,string bag) prior,(string profile,string bag) next,string direction)
        {
            PlayerPrefs.SetString(profileKey,prior.profile);
            PlayerPrefs.SetString(bagKey,prior.bag);
            var receipt=FishingProfile.HarborReceipt.Capture(profileKey,bagKey,next.profile,next.bag);
            receipt.backpack=true;
            Check(!receipt.Commit(slot,(key,value)=>{
                if(key==bagKey)throw new PlayerPrefsException("Injected second write failure");
                PlayerPrefs.SetString(key,value);
            }) && PlayerPrefs.GetString(profileKey)==prior.profile && PlayerPrefs.GetString(bagKey)==prior.bag &&
                !PlayerPrefs.HasKey(pending),direction+" failed second write does not split the save");
            for(int bits=0;bits<4;bits++)
            {
                PlayerPrefs.SetString(pending,JsonUtility.ToJson(receipt));
                PlayerPrefs.SetString(profileKey,(bits&1)==0?prior.profile:next.profile);
                PlayerPrefs.SetString(bagKey,(bits&2)==0?prior.bag:next.bag);
                PlayerPrefs.Save();
                profile.Load("solo");
                var saved=FishingProfile.SavedInventory(PlayerPrefs.GetString(bagKey));
                int count=saved.slots.Sum(s=>s.catches.Count(c=>c.specimenId==fish.specimenId))+
                    profile.Cargo.contents.Count(c=>c.fish.specimenId==fish.specimenId);
                Check(count==1 && FishingProfile.HarborReceipt.Recover(slot) && !PlayerPrefs.HasKey(pending) &&
                    PlayerPrefs.GetString(profileKey)==next.profile && PlayerPrefs.GetString(bagKey)==next.bag,
                    direction+" survives interruption at write mask "+bits);
            }
            receipt.guest=bagKey+"."+Guid.NewGuid().ToString("N");
            Check(!receipt.BelongsTo(slot),direction+" cannot target another diver");
        }
        Replay(before,stored,"deposit");
        Replay(stored,returned,"withdrawal");
    }
    void Kits()
    {
        At(profile,FishingProfile.Station.Storage);
        var starter=bag.StarterDefinitions.First(i=>i.ItemId=="first_aid_kit");
        var gear=profile.Expedition;
        gear.basic=gear.elite=1;
        profile.SetExpedition(gear);
        bag.ApplyNetworkSlots(new[]{new InventorySlot(starter,1)},0);
        bag.ReconcileKits(profile);
        for(int i=0;i<bag.Slots.Count;i++)
            if(bag.Slots[i].Item.KitTier>=0)
                Check(!profile.CargoAction("deposit",i) && profile.Kits==2 && profile.CargoCount==0,"pouch kit stays with diver "+i);
        Check(profile.CargoAction("deposit",bag.Slots.ToList().FindIndex(s=>s.Item==starter)),"ordinary first aid goes into storage");
        for(int tier=0;tier<4;tier++)profile.Cargo.contents.Add(new BoatPrefab.Cargo{item=bag.KitDefinition(tier).ItemId});
        profile.SaveHarbor();
        profile.Load("solo");
        Check(profile.Kits==2 && profile.Cargo.contents.Single().item==starter.ItemId &&
            profile.CargoAction("withdraw",0) && bag.Slots.Count(s=>!s.IsEmpty && s.Item==starter)==1,
            "old pouch copies cleared without granting kits or removing starter first aid");
    }
    static CoopState Decode(WorldState state)
    {
        var bytes=SteamWorld.Pack(SteamWorld.Encode(state));
        return SteamWorld.Decode(bytes,bytes.Length);
    }
    void SharedPrice()
    {
        Check(boat.TryUpgradeHull(2) && boat.TryUpgradeHull(3) && boat.HasWorkDeck,"work deck fitted");
        var peers=(IDictionary)Get(session,"peers");
        if(!peers.Contains(1))Call(session,"RegisterLocalHost","host");
        for(int seat=1;seat<3;seat++)
        {
            var d=Call(session,"SpawnDiver",seat,true);
            var peer=Activator.CreateInstance(peers[1].GetType(),true);
            Set(peer,"Diver",d);
            Set(peer,"Id",seat+1);
            Set(peer,"Seat",seat);
            ((FishingProfile)Get(d,"<Profile>k__BackingField")).Load(null);
            peers.Add(seat+1,peer);
        }
        var frame=Decode((WorldState)Call(session,"CaptureWorld"));
        Call(session,"ApplyWorld",frame);
        Check((frame.winchFlags&128)==0 && boat.Divers==3 && boat.SharedPrice(100)==130,
            "guest sees three people on a deck without the wide-skiff flag");
        var buyer=(FishingProfile)Get(Get(peers[3],"Diver"),"<Profile>k__BackingField");
        buyer.SetAdminBalance(100000);
        At(buyer,FishingProfile.Station.Gear);
        int price=boat.Cost(3);
        Call(session,"HandleInput",3,new CoopInput{type="pump",slot=3,quotePlayers=boat.Divers,
            revision=(int)Get(peers[3],"Revision"),cargoRevision=buyer.Cargo.revision,boatRevision=boat.Storage.revision},null);
        Check(buyer.Balance==100000-price && boat.Level(3)==1,"host accepts the third diver's upgrade and charges the quoted price");
    }
    void Previews()
    {
        var hud=profile.GetComponent<FishingHUD>();
        if(Get(hud,"listings")==null)Check((bool)Call(hud,"CreateStationMenu"),"created shop rows");
        string Preview(Gear kind)
        {
            Call(hud,"EquipmentRow",0,kind);
            var row=((Array)Get(hud,"listings")).GetValue(0);
            return ((Label)Get(row,"detail")).text;
        }
        var kit=profile.Expedition;
        kit.harness=3;
        profile.SetExpedition(kit);
        profile.StoryRewards=true;
        profile.SetPackLevel(1);
        int current=bag.FishCapacity;
        string pack=Preview(Gear.Pack);
        profile.SetPackLevel(2);
        Check(pack.StartsWith($"{current} → {bag.FishCapacity} fish carried"),"backpack quote includes harness and story bonus");
        current=profile.CargoLimit;
        string hold=Preview(Gear.Hold);
        profile.Cargo.crownfinStorageLevel++;
        Check(hold.StartsWith($"{current} → {profile.CargoLimit} boat slots"),"cargo quote includes hull bonus at both levels");
    }
    void Drops()
    {
        var other=new GameObject("Spilled cargo").AddComponent<PlayerInventory>();
        var kind=ScriptableObject.CreateInstance<ItemDefinition>();
        kind.Configure("qa_stack","QA stack","",1,ItemUseEffect.None,0);
        int available=FishSchool.WorldDropLimit-school.CaptureDrops().Length;
        other.ApplyNetworkSlots(Enumerable.Range(0,available+3).Select(_=>new InventorySlot(kind,1)),0);
        school.DropCarried(other,true);
        var captured=(WorldState)Call(session,"CaptureWorld");
        var decoded=Decode(captured);
        Check(decoded.drops.Length==256 && other.Slots.Count(s=>!s.IsEmpty)==3,
            "full world snapshot decodes and unrepresented stacks stay in the pack");
        school.DropCarried(other,true);
        Check(other.Slots.Count(s=>!s.IsEmpty)==3 && school.CaptureDrops().Length==256,
            "spilling again at capacity cannot consume more items");
        var receiver=new GameObject("Receiver").AddComponent<PlayerInventory>();
        Check(school.PickUp(255,receiver) && receiver.Slots.Single().Item==kind,"dropped stack remains recoverable");
        school.DropCarried(other,true);
        Check(other.Slots.Count(s=>!s.IsEmpty)==2 && school.CaptureDrops().Length==256,"freed drop slot can be reused");
    }
}
#endif

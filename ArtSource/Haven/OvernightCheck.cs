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
public sealed class OvernightCheck : MonoBehaviour
{
    const BindingFlags Fields=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
    static object Get(object target,string name)=>target.GetType().GetField(name,Fields).GetValue(target);
    static void Set(object target,string name,object value)=>target.GetType().GetField(name,Fields).SetValue(target,value);
    static object Call(object target,string name,params object[] args)=>target.GetType().GetMethod(name,Fields).Invoke(target,args);
    static void Check(bool ok,string text)
    {
        if(!ok)throw new Exception(text);
        Debug.Log("NIGHT OK "+text);
    }
    public static void Run()
    {
        if(!Application.isBatchMode || Application.companyName!="UnchartedIsolatedQA")
            throw new InvalidOperationException("Disposable Captain project only");
        EditorApplication.delayCall+=()=>EditorApplication.delayCall+=Open;
    }
    static void Open()
    {
        SessionState.SetBool("checkOvernight",true);
        EditorSceneManager.OpenScene("Assets/BelowTheSurface/Scenes/OceanTest.unity");
        EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Isolate()
    {
        if(!SessionState.GetBool("checkOvernight",false))return;
        DiveDisplay.SaveSlot=Reload ? int.Parse(System.IO.File.ReadAllLines(Receipt)[0]) :
            -UnityEngine.Random.Range(1000000,1000000000);
        if(DiveDisplay.SaveSlot> -1000000)throw new InvalidOperationException("Invalid test slot");
    }
    [RuntimeInitializeOnLoadMethod]
    static void Begin()
    {
        if(!SessionState.GetBool("checkOvernight",false))return;
        SessionState.EraseBool("checkOvernight");
        new GameObject("Journey QA").AddComponent<OvernightCheck>();
    }
    CoopSession session;
    FishingProfile profile;
    PlayerInventory bag;
    FishSchool school;
    BoatPrefab boat;
    const string Receipt="Library/Overnight.receipt";
    static bool Reload=>Environment.GetCommandLineArgs().Contains("-nightReload");
    string slot,bagKey;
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
            bagKey=slot+".inventory";
            profile.Load("solo");
            // Negative slots deliberately skip LAN and its inventory subscription.
            Call(session,"RestoreLocalInventory");
            if(Environment.GetCommandLineArgs().Contains("-nightGates"))CheckGates();
            else
            {
                Journey();
                CheckChart();
            }
            Debug.Log("NIGHT PASS");
            EditorApplication.Exit(0);
        }
        catch(Exception failure){Debug.LogError("NIGHT FAIL "+failure);EditorApplication.Exit(1);}
    }
    static void At(FishingProfile p,FishingProfile.Station target)
    {
        var motor=p.GetComponent<BoatTestPlayer>();
        motor.RestoreMotion(p.StationPoint(target),Vector3.zero,0,0,1,null);
        motor.SetNetworkState(false,true,0);
        Check(p.Near(target),"in reach of "+target);
    }

    // The voyage between checkpoints is accelerated. Use real targeting, grant,
    // ladder, money and save paths. Do not add fish slots or credit by hand.
    void Journey()
    {
        var motor=profile.GetComponent<BoatTestPlayer>();
        var use=motor.GetComponent<DiveInteraction>();
        var sea=OceanRenderer.Active;
        var fish=(IList)Get(school,"school");
        if(Reload)
        {
            string[] saved=System.IO.File.ReadAllLines(Receipt);
            Check(profile.TotalCaught==int.Parse(saved[1]) && profile.Balance==long.Parse(saved[2]) &&
                bag.FishCapacity==int.Parse(saved[3]) && bag.FishCount==1 && !profile.SaveUnavailable &&
                bag.Slots.Any(s=>s.Catches!=null && s.Catches.Any(c=>c.specimenId.ToString()==saved[4])),
                "new editor process restores the exact specimen, gear, balance and progress");
            At(profile,FishingProfile.Station.Market);
            Check(profile.Sell()>0 && bag.FishCount==0,"sell persisted catch");
        }
        else
        {
            Check(profile.Balance==0 && bag.FishCount==0 && profile.TotalCaught==0 && !profile.SaveUnavailable,"fresh account");
            Check(FirstDive.GearTip(profile,UnityEngine.InputSystem.Key.E).Contains("$35"),"actual pack price at zero balance");
        }
        var oceanSeed=sea.FloorSeed;
        Debug.Log($"NIGHT START seed {oceanSeed} capacity {bag.FishCapacity} pack {profile.Cost(Gear.Pack)} tank {profile.Cost(Gear.Tank)} fish {fish.Count}");
        var bought=false;
        int collected=profile.TotalCaught;
        for(int trip=0;trip<(Reload?1:3);trip++)
        {
            int netted=0;
            var feet=new Vector3(0,profile.SeaLevel-6,38);
            motor.RestoreMotion(feet,Vector3.zero,0,0,1,null);
            motor.SetNetworkState(true,false,0);
            Physics.SyncTransforms();
            motor.StepNetworkInput(Vector2.up,0,0,0,false,1f/60);
            Check(motor.IsSwimming && motor.View.position.y<profile.SeaLevel-2,"left the boat and submerged");
            int limit=bag.FishCapacity;
            var before=profile.Balance;
            var target=fish.Cast<object>().First(f=>Get(f,"species") is ItemDefinition i && i.IsFish &&
                i.ItemId=="goldfin" && (int)Get(f,"tideSlot")==0 && !(bool)Get(f,"prize"));
            int index=fish.IndexOf(target);
            var body=(Transform)Get(target,"body");
            for(int n=0;n<=limit;n++)
            {
                // Reuse the school's pooled specimen after each simulated respawn.
                body.position=motor.View.position+motor.View.forward*1.25f;
                body.gameObject.SetActive(true);
                Check(school.FindTarget(motor.View,3,.5f,profile,index)==index,"target visible to the net");
                if(n==limit)
                {
                    Check(!school.Catch(index,bag) && body.gameObject.activeSelf && bag.FishCount==limit,"full bag preserves world fish");
                    break;
                }
                Check(school.Catch(index,bag) && !school.Catch(index,bag) && !body.gameObject.activeSelf,"catch is consumed once");
                netted++;
            }
            collected+=netted;
            Check(bag.FishCount==netted && profile.TotalCaught==collected,"one catch credit each");
            var start=boat.RescuePoint(1);
            start.y=profile.SeaLevel-1.1f;
            motor.RestoreMotion(start,Vector3.zero,0,10,1,null);
            motor.SetNetworkState(true,false,0);
            Physics.SyncTransforms();
            motor.StepNetworkInput(Vector2.zero,0,boat.transform.eulerAngles.y,0,false,1f/60);
            use.Climb();
            Check(motor.Climbing,"water grip after haul");
            bool driver=motor.ServerControlled;
            try
            {
                motor.ServerControlled=true;
                motor.HoldClimb(true);
                for(int i=1;i<=20;i++)
                {
                    Set(motor,"climbTime",Time.time-motor.ClimbSeconds*i/20f-.001f);
                    Call(motor,"AdvanceClimb");
                }
            }
            finally{motor.ServerControlled=driver;}
            // The landing motor resolves deck contact on the next simulation ticks.
            for(int j=0;j<60;j++)motor.StepNetworkInput(Vector2.zero,0,boat.transform.eulerAngles.y,0,false,1f/60);
            Check(!motor.Climbing && !motor.IsSwimming && motor.IsGrounded,"dry and grounded on deck");
            At(profile,FishingProfile.Station.Market);
            var sale=profile.Quote(-1,-1);
            int expected=sale.Total(boat.ChillLevel);
            Check(expected>0 && profile.SettleQuote(-1,-1,"stale")==0 && bag.FishCount==netted && profile.Balance==before,"bad quote does not consume catch");
            int paid=profile.SettleQuote(-1,-1,sale.ticket);
            Check(paid==expected && profile.SettleQuote(-1,-1,sale.ticket)==0 && bag.FishCount==0 &&
                profile.Balance==before+paid,"market grants the quote once");
            At(profile,FishingProfile.Station.Gear);
            if(!Reload && trip==0 && profile.Balance>=profile.Cost(Gear.Tank))
                Check(FirstDive.GearTip(profile,UnityEngine.InputSystem.Key.E).Contains("air"),"tank offered at actual threshold");
            int owned=profile.Owned(Gear.Pack);
            int cost=profile.Cost(Gear.Pack);
            if(Reload)
            {
                var air=profile.GetComponent<PlayerVitals>();
                var baseline=air.MaximumOxygen;
                int quote=profile.Cost(Gear.Tank);
                Check(profile.BuyEquipment(Gear.Tank,0) && !profile.BuyEquipment(Gear.Tank,0) &&
                    air.MaximumOxygen>baseline && profile.Balance==before+paid-quote,"returning player buys air once");
                bought=true;
            }
            else if(!bought && profile.Balance>=cost)
            {
                Check(profile.BuyEquipment(Gear.Pack,owned) && !profile.BuyEquipment(Gear.Pack,owned) &&
                    profile.Balance==before+paid-cost && bag.FishCapacity>limit,"one purchase and one debit, capacity raised");
                bought=true;
            }
            else if(profile.Balance<cost)
                Check(!profile.BuyEquipment(Gear.Pack,owned) && profile.Balance==before+paid,"unaffordable purchase declined");
            long cash=profile.Balance;
            int capacity=bag.FishCapacity;
            profile.SaveHarbor();
            profile.Load("solo");
            var stored=FishingProfile.SavedInventory(PlayerPrefs.GetString(bagKey));
            Check(!profile.SaveUnavailable && cash==profile.Balance && collected==profile.TotalCaught &&
                bag.FishCapacity==capacity && stored!=null && !stored.slots.Any(s=>s.catches?.Length>0),"reload currency, progression, capacity and empty catch slots");
            Debug.Log($"NIGHT HAUL {trip+1} sold {netted} paid {paid} remaining {cash} capacity {capacity}");
        }
        Check(bought,"upgrade with earned funds");
        if(!Reload)
        {
            var kind=school.Zones.SelectMany(z=>z.populations).Select(g=>g.species).First(i=>i && i.IsFish);
            Check(bag.AddSpecimen(kind,new FishCatch(kind,.62f,6)),"save one specimen across process exit");
            var held=bag.Slots.First(s=>s.Item==kind && s.Catches.Count>0).Catches[0];
            profile.SaveHarbor();
            PlayerPrefs.Save();
            System.IO.File.WriteAllLines(Receipt,new[]{DiveDisplay.SaveSlot.ToString(),profile.TotalCaught.ToString(),
                profile.Balance.ToString(),bag.FishCapacity.ToString(),held.specimenId.ToString()});
        }
    }

    // Stage equipment in a separate negative slot. Never contaminate the
    // earned-upgrades route, its receipt or a returning player's inventory.
    void CheckGates()
    {
        var motor=profile.GetComponent<BoatTestPlayer>();
        var vitals=profile.GetComponent<PlayerVitals>();
        Vector3 AtDepth(float depth)=>new Vector3(-492,profile.SeaLevel-depth,708);
        int rated=0,circuit=0;
        float previous=0;
        float priorAir=float.PositiveInfinity, priorDrain=float.PositiveInfinity;
        foreach(var suit in profile.Catalog.suits)
        {
            profile.EquipSuit(suit.id);
            float limit=profile.DepthLimit;
            motor.RestoreMotion(AtDepth(6),Vector3.zero,0,0,1,null);
            motor.SetNetworkState(true,false,0);
            if(float.IsFinite(previous) && previous>0)
                Check(profile.CanReach(AtDepth(previous+.2f)),"prior boundary unlocked by "+suit.displayName);
            if(float.IsFinite(limit))
            {
                Check(profile.CanReach(AtDepth(limit-.2f)) && !profile.CanReach(AtDepth(limit+.2f)),
                    suit.displayName+" target gate "+limit);
                motor.RestoreMotion(AtDepth(limit+.25f),Vector3.zero,0,0,1,null);
                profile.TickPressure(.2f);
                Check(profile.OverLimit && profile.Fracture>0 && !profile.CanReach(AtDepth(limit-1)),
                    suit.displayName+" pressure warning and no over-limit grabs");
                motor.RestoreMotion(AtDepth(limit-.25f),Vector3.zero,0,0,1,null);
                profile.TickPressure(.2f);
                Check(!profile.OverLimit && profile.Fracture==0 && profile.CanReach(AtDepth(limit-.2f)),
                    suit.displayName+" recovers after ascent");
                rated++;
            }
            else
            {
                Check(profile.CanReach(AtDepth(3000)) && suit.pressureBalanced &&
                    vitals.ClosedCircuitDepth==suit.safeDepth && vitals.ClosedCircuitDepth<=priorAir &&
                    vitals.DrainRate<priorDrain,
                    suit.displayName+" unlimited pressure, closed circuit from "+vitals.ClosedCircuitDepth);
                priorAir=vitals.ClosedCircuitDepth;
                priorDrain=vitals.DrainRate;
                circuit++;
            }
            previous=limit;
        }
        Check(rated>0 && circuit>0 && rated+circuit==38,$"checked {rated} finite suits, {circuit} closed circuits");
        var pool=(IList)Get(school,"school");
        // A shallow school need not roll any late fish on this frame.
        // Bind a real catalog entry to a pooled body for the threshold check.
        const int index=0;
        var trophy=pool[index];
        var body=(Transform)Get(trophy,"body");
        var original=school.SpeciesAt(index);
        var position=body.position;
        var dazed=Get(trophy,"dazed");
        int guide=profile.Guide,net=profile.NetLevel;
        try
        {
            var species=PelagicCatalog.All.First(it=>it.Rarity==FishRarity.Exceptional &&
                FishSchool.RequiredNet(it.SpeciesNumber)>2 && FishSchool.RequiredNet(it.SpeciesNumber)<=profile.NetLimit);
            Set(trophy,"species",species);
            Set(trophy,"dazed",0f);
            body.position=AtDepth(18);
            profile.SetTools(profile.NetLimit,profile.WeightLevel);
            profile.ReceiveGuide(0);
            Check(profile.Learning && school.Resistance(index,profile,false,false)==null,"training exemption at 18 m");
            profile.ReceiveGuide(1024);
            body.position=AtDepth(17.9f);
            Check(!profile.Learning && school.Resistance(index,profile,false,false)==null,"full power at 17.9 m");
            body.position=AtDepth(18);
            profile.SetTools(0,profile.WeightLevel);
            var blocked=school.Resistance(index,profile,false,true);
            Check(blocked.Contains("twice") && !blocked.Contains("for 1") && !school.DeepTrophy(index,profile,true),
                "blocked net cannot promise a single scoop, vacuum exempt");
            profile.SetTools(profile.NetLimit,profile.WeightLevel);
            Check(school.Resistance(index,profile,false,false).Contains("twice") &&
                school.Resistance(index,profile,false,true).Contains("again") &&
                school.Resistance(index,profile,false,true)==null,"two strokes at 18 m even at full power");
            Set(trophy,"dazed",Time.time-.01f);
            Check(school.Resistance(index,profile,false,true).Contains("again"),"expired stroke must be earned again");
        }
        finally
        {
            Set(trophy,"species",original);
            Set(trophy,"dazed",dazed);
            body.position=position;
            profile.ReceiveGuide(guide);
            profile.SetTools(net,profile.WeightLevel);
        }
    }

    void CheckChart()
    {
        var sea=OceanRenderer.Active;
        int prior=sea.FloorSeed,failures=0;
        bool mode=boat.Manual;
        int guide=profile.Guide;
        var script=JsonUtility.FromJson<CoopSession.SignalScript>(Resources.Load<TextAsset>("LastSignal/Script").text);
        try
        {
            boat.Manual=false;
            Call(profile,"ReceiveGuide",guide | (15<<24));
            Check(profile.Destination>0,"legacy automatic passage available");
            boat.Manual=true;
            Check(profile.Destination==0 && !profile.TryPassage(out _,out _),"manual helm ignores legacy shelf marker");
            Check(FishSchool.UpgradeHint(5,false,0,true).Contains("twice") &&
                !FishSchool.UpgradeHint(5,false,0,true).Contains("for 1") &&
                FishSchool.UpgradeHint(5,false,0,false).Contains("for 1"),"two-stroke trophies and normal rank text");
            for(int seed=0;seed<80;seed++)
            {
                sea.FloorSeed=unchecked(85942+seed*97872093);
                var pit=FarSound.Sounding(sea);
                if(pit==default || Seafloor.Height(pit)>pit.y-FarSound.Span)
                { Debug.LogError($"NIGHT BAD PIT seed {seed}");failures++; }
                float previous=0;
                for(int i=1;i<=5;i++)
                {
                    var chapter=script.scenes[i];
                    float limit=FishingProfile.LimitFor(profile.Catalog.suits[chapter.tier-1]);
                    var origin=CoopSession.LocateSignal(i,chapter,Vector3.zero,limit);
                    var focus=origin+MeridianStage.SiteFocus(i);
                    float depth=sea.Settings.waterLevel-focus.y;
                    bool Water(Vector3 mark)=>mark.y>Seafloor.Height(mark) && DeepWater.FreeWater(mark,.5f)==mark &&
                        mark.y<sea.Settings.waterLevel-1 && sea.Settings.waterLevel-mark.y<limit;
                    bool ok=ReturnCurrent.Radius(origin)<ReturnCurrent.Warning && depth>previous && Water(focus)
                        && Water(CoopSession.CluePoint(origin,sea.Settings.waterLevel,0))
                        && Water(CoopSession.CluePoint(origin,sea.Settings.waterLevel,1));
                    if(!ok){ Debug.LogError($"NIGHT BAD SIGNAL seed {seed} chapter {i} focus {focus} previous {previous}");failures++; }
                    previous=depth;
                }
            }
        }
        finally { boat.Manual=mode;profile.ReceiveGuide(guide);sea.FloorSeed=prior; }
        Check(failures==0,"80 shafts, 400 story sites and 800 clues, errors "+failures);
    }
}
#endif

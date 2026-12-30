#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using BelowTheSurface.Player;
using BelowTheSurface.Ocean;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;

// Editor-only. Install in Assets of an isolated test project. No real voyage is loaded.
public partial class HousingCheck:MonoBehaviour
{
    const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static string ActionCaption(Button action)=>action.Q<Label>(className:"pass-action-label")?.text??"";
    static object Get(object o,string f)=>o.GetType().GetField(f,flags).GetValue(o);
    static void Set(object o,string f,object v)=>o.GetType().GetField(f,flags).SetValue(o,v);
    static object Call(object o,string f,params object[] args)=>o.GetType().GetMethod(f,flags).Invoke(o,args);
    public static void Run()
    {
        // Let startup callbacks finish enumerating the editor search indexes
        // before the scene and script domain reload in batch mode.
        if(Application.isBatchMode && Environment.GetCommandLineArgs().Contains("-settleEditor"))
        {
            EditorApplication.delayCall+=()=>EditorApplication.delayCall+=StartScene;
            return;
        }
        StartScene();
    }
    static void StartScene()
    {
        SessionState.SetBool("housingRun",true);
        EditorSceneManager.OpenScene("Assets/BelowTheSurface/Scenes/OceanTest.unity");
        EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Isolate()
    {
        if(!SessionState.GetBool("housingRun",false))return;
        DiveDisplay.SaveSlot=-UnityEngine.Random.Range(1000000,1000000000);
        if(Application.companyName=="UnchartedIsolatedQA" && Environment.GetCommandLineArgs().Contains("-quayRoute"))
            SeedQuayRoute();
        if(Application.companyName=="UnchartedIsolatedQA" && Environment.GetCommandLineArgs().Contains("-coveShelf"))
            PlayerPrefs.SetInt(DiveDisplay.SlotKey(DiveDisplay.SaveSlot)+".shelfSeed",204576388);
        if(Application.companyName=="UnchartedIsolatedQA" && Environment.GetCommandLineArgs().Contains("-blockedShelf"))
            PlayerPrefs.SetInt(DiveDisplay.SlotKey(DiveDisplay.SaveSlot)+".shelfSeed",-1499002291);
        if(Environment.GetCommandLineArgs().Contains("-restoreVault") && System.IO.File.Exists("Library/Vault.receipt"))
        {
            var saved=System.IO.File.ReadAllLines("Library/Vault.receipt");
            if(int.TryParse(saved[0],out int slot) && slot<=-1000000)DiveDisplay.SaveSlot=slot;
        }
        if(Environment.GetCommandLineArgs().Contains("-restoreMarine") && System.IO.File.Exists(marineReceipt))
        {
            var lines=System.IO.File.ReadAllLines(marineReceipt);
            if(int.TryParse(lines[0],out int sample) && sample<=-1000000)DiveDisplay.SaveSlot=sample;
        }
    }
    [RuntimeInitializeOnLoadMethod]
    static void Begin()
    {
        if(!SessionState.GetBool("housingRun",false))return;
        SessionState.EraseBool("housingRun");
        new GameObject("Housing QA").AddComponent<HousingCheck>();
    }
    int failures;
    void Check(bool ok,string msg)
    {
        if(!ok){failures++;Debug.LogError("HOME MISS "+msg);}
        else Debug.Log("HOME OK "+msg);
    }
    CoopSession session;
    CoopSession.Berth b;
    FishingProfile p;
    PlayerInventory bag;
    BoatTestPlayer motor;
    object m,peer;
    Camera cam;
    RenderTexture rt;
    ItemDefinition[] species;
    HarborLog book=>p.Harbor;
    void Act(int code,int arg=0,int tank=0)
    {
        Set(m,"orderAt",0f);
        Call(session,"HarborOrder",1,peer,new CoopInput{slot=code,specimen=arg,aquarium=tank,revision=b.tankRevision,
            identity=code==2?CoopSession.SpecimenKey(bag.SelectedSlot):null});
    }
    void Move(Vector3 local)
    {
        var cc=motor.GetComponent<CharacterController>();
        cc.enabled=false;
        motor.transform.position=b.World(local)+Vector3.up*.09f;
        cc.enabled=true;
        Physics.SyncTransforms();
        motor.SetNetworkState(false,true,0);
        motor.RestoreLook(b.Rotation,0);
    }
    void Frame(string label,Vector3 at,Vector3 point,float fov=64,int w=1536,int h=864)
    {
        var old=cam.transform;
        var pose=(old.position,old.rotation,cam.fieldOfView,cam.aspect,cam.targetTexture);
        var frame=w==1536?rt:new RenderTexture(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        cam.targetTexture=frame;
        cam.aspect=(float)w/h;
        old.position=b.World(at);
        old.LookAt(b.World(point));
        cam.fieldOfView=fov;
        var home=((IDictionary)Get(session,"homesArt"))[1];
        if(Environment.GetCommandLineArgs().Contains("-neighbors"))Call(session,"HarborArt");
        else Call(session,"ShowHomeMarkers",b,home);
        if(label=="CollectionCard" && Get(home,"collection") is RectTransform marker)marker.gameObject.SetActive(false);
        cam.Render();
        var prev=RenderTexture.active;
        RenderTexture.active=frame;
        var tex=new Texture2D(w,h,TextureFormat.RGB24,false);
        tex.ReadPixels(new Rect(0,0,w,h),0,0);tex.Apply();
        System.IO.File.WriteAllBytes("House"+book.Tier+label+".png",tex.EncodeToPNG());
        RenderTexture.active=prev;Destroy(tex);
        old.SetPositionAndRotation(pose.position,pose.rotation);
        Call(session,"ShowHomeMarkers",b,home);
        cam.fieldOfView=pose.fieldOfView;cam.aspect=pose.aspect;cam.targetTexture=pose.targetTexture;
        if(frame!=rt)Destroy(frame);
    }
    void BeginUI(VisualElement root)
    {
        if(ui && doc && doc.rootVisualElement==root)return;
        doc=FindObjectsByType<UIDocument>().First(x=>x.rootVisualElement==root);
        ui=new RenderTexture(1536,864,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        ui.Create();
        doc.panelSettings.targetTexture=ui;
    }
    void EndUI(string name)
    {
        var prev=RenderTexture.active;
        RenderTexture.active=ui;
        var tex=new Texture2D(ui.width,ui.height,TextureFormat.RGBA32,false);
        tex.ReadPixels(new Rect(0,0,ui.width,ui.height),0,0);tex.Apply();
        System.IO.File.WriteAllBytes("House"+name+".png",tex.EncodeToPNG());
        RenderTexture.active=prev;Destroy(tex);
        // Reuse the same panel and atlas while visiting tabs, as in a real session.
        if(name is "OnDisplay" or "KeepAll")
        {
            doc.panelSettings.targetTexture=null;
            Destroy(ui);
            ui=null;
        }
    }

    // A separate test save starts with the same species in the pack and vacuum.
    void MarketQuotes()
    {
        var bid=p.Bid;
        var kind=species.First(t=>t.ItemId==bid.Species);
        Check(bid.remaining==4 && new Buyer(book,bid.window+1).Species!=bid.Species,"rotating buyer and fresh allowance");
        var sample=new FishCatch(kind,.71f,9){iced=true,stormTint=3,gale=true};
        int capture=sample.price;
        Check(p.Boat.Store(p.Cargo,kind,sample),"vacuum stores market specimen");
        p.Cargo.revision++;
        long balance=p.Balance;
        var offer=p.Quote(FishingProfile.HoldSlot,0);
        int basePay=p.Boat.ChilledValue(sample.SalePrice);
        int bonus=(sample.SalePrice*bid.Bonus+99)/100;
        Check(offer.bonus==bonus && offer.Total(p.Boat.ChillLevel)==basePay+bonus && p.Cargo.contents[0].fish.price==capture,"ice and demand preserve price");
        Check(p.SettleQuote(FishingProfile.HoldSlot,0,offer.ticket+"x")==0 && p.Balance==balance && p.CargoCount==1,"tampered quote refused");
        var input=new CoopInput{type="sell",specimen=0,slot=FishingProfile.HoldSlot,revision=(int)Get(peer,"Revision"),identity=offer.ticket,cargoRevision=p.Cargo.revision};
        Call(session,"HandleInput",1,input,null);
        Call(session,"HandleInput",1,input,null);
        Check(p.CargoCount==0 && p.Balance==balance+basePay+bonus && p.Bid.remaining==3,"competing vacuum tickets pay once");
        var school=Enumerable.Range(0,4).Select(i=>new FishCatch(kind,.39f,6)).ToArray();
        bag.ApplyNetworkSlots(school.Select(f=>new InventorySlot(kind,1,f)).ToArray(),0);
        VerifyBulkTransfer(kind,school);
        var order=p.Quote(-1,-1);
        var one=p.Quote(0,0);
        int price=school[0].SalePrice;
        int premium=(price*bid.Bonus+99)/100;
        Check(order.allocated==3 && order.Total(p.Boat.ChillLevel)==4*price+3*premium,"bulk quote respects remaining demand");
        Check(p.SettleQuote(0,0,one.ticket)==price+premium && p.Bid.remaining==2 && bag.FishCount==3,"sell one exact amount");
        Check(p.SettleQuote(-1,-1,order.ticket)==0 && bag.FishCount==3,"pack quote invalidated after a different sale");
        p.Cargo.legacyCount=2;p.Cargo.legacyValue=79;
        int legacy=p.Boat.ChilledValue(79);
        Check(p.Sell()==3*price+2*premium+legacy && p.Bid.remaining==0 && bag.FishCount==0 && p.CargoCount==0,"legacy cargo, exact quota, bulk sale");
        var restored=JsonUtility.FromJson<HarborLog>(JsonUtility.ToJson(book));
        Check(new Buyer(restored,bid.window).remaining==0 && new Buyer(restored,bid.window+1).remaining==4,"saved quota and rotation");
        bag.ApplyNetworkSlots(new[]{new InventorySlot(kind,1,sample)},0);
        book.kept.Add(new Exhibit(kind.ItemId,sample));
        Check(p.Sell()==0 && bag.FishCount==1 && book.kept.Count==1,"duplicate of protected fish quarantined");
        book.kept.Clear();
        Check(p.Sell()==sample.SalePrice,"ordinary payout continues after limit");
    }
    IEnumerator CollectionRun()
    {
        var hud=p.GetComponent<FishingHUD>();
        var large=Catch(2);large.length=1.19f;large.mutation=5;
        var little=Catch(8);little.length=.31f;
        var behind=Catch(1);
        var ice=Catch(3);ice.iced=true;
        var aboard=p.Boat.GetComponent<Rigidbody>();
        void Market()
        {
            var market=p.StationPoint(FishingProfile.Station.Market);
            motor.SetNetworkState(false,true,0);
            motor.AcceptReplicaPose(market+p.Boat.transform.forward*.647f,Vector3.zero,0,aboard);
            motor.View.LookAt(market);
        }
        void Display(string speciesId,int tank=0)
        {
            Set(m,"orderAt",0f);
            Call(session,"HarborOrder",1,peer,new CoopInput{slot=18,identity=speciesId,aquarium=tank,revision=b.tankRevision});
        }
        try
        {
            p.GuideRequest(FishingProfile.Lesson.Skip);
            Move(new Vector3(0,.19f,-17.51f));Act(1);
            Call(session,"PilotCommand",1,peer,new CoopInput{slot=2});
            Market();
            Check(b.dock==0 && motor.Aboard && p.Near(FishingProfile.Station.Market) && p.Focus==FishingProfile.Station.Market,"sail to boat market");
            MarketQuotes();
            bag.ApplyNetworkSlots(new[]{new InventorySlot(species[2],1,large),new InventorySlot(species[2],1,little)},0);
            p.Boat.Store(p.Cargo,species[1],behind);
            p.Boat.Store(p.Cargo,species[3],ice);
            for(int k=0;k<6;k++)Call(p,"Record",species[k],k==2?large:Catch(k));
            Check(p.Journal.Count==6 && p.TotalCaught==6,"journal has six unlocks");
            hud.Show(true);
            var root=(VisualElement)Get(hud,"view");
            Check(hud.Open && root.Query<Button>().ToList().Count(btn=>btn.text=="Keep" && btn.style.display.value!=DisplayStyle.None)==4,"four visible Keep controls");
            BeginUI(root);
        }
        catch(Exception ex){Fail(ex);yield break;}
        for(int k=0;k<6;k++){Market();yield return null;}
        try
        {
            EndUI("Market");
            Market();
            var previous=p.Balance;
            Call(hud,"Keep",0);
            Check(book.kept.Count==1 && book.kept[0].fish.length==large.length && book.kept[0].fish.Appearance==large.Appearance &&
                bag.FishCount==1 && p.Balance==previous,"Keep moves the exact larger storm specimen without a sale");
            Call(hud,"Keep",2);
            Check(book.kept.Count==2 && book.kept[1].fish.iced && p.Cargo.contents.Count==1 && p.Cargo.contents[0].item==species[1].ItemId,"Keep works on vacuum storage");
            var kept=book.kept.ToArray();
            var cargoIndex=p.Cargo.revision;
            Call(session,"HandleInput",1,new CoopInput{type="keep",slot=FishingProfile.HoldSlot,specimen=0,cargoRevision=cargoIndex-1,revision=(int)Get(peer,"Revision")},null);
            Check(book.kept.Count==2 && p.Cargo.contents.Count==1,"stale Keep cannot move the next specimen");
            int expected=little.SalePrice+p.Boat.ChilledValue(behind.SalePrice)+p.Bid.Value(species[1].ItemId,behind.SalePrice);
            Call(hud,"Sell",-1);
            Check(p.Balance==previous+expected && bag.FishCount+p.CargoCount==0 && book.kept.Count==2,"Sell All pays only for remaining fish");
            var saved=JsonUtility.FromJson(PlayerPrefs.GetString(Get(p,"saveKey").ToString()),Get(p,"data").GetType());
            var copy=(HarborLog)Get(saved,"harbor");
            copy.Arrange();
            Check(copy.kept.Count==2 && JsonUtility.ToJson(copy.kept[0])==JsonUtility.ToJson(kept[0]) &&
                JsonUtility.ToJson(copy.kept[1])==JsonUtility.ToJson(kept[1]),"kept fish survive save and reload");
            p.Boat.Store(p.Cargo,species[1],behind);p.Cargo.revision++;
            int singleBonus=p.Bid.Value(species[1].ItemId,behind.SalePrice);
            Call(hud,"Refresh");Call(hud,"Sell",0);
            Check(p.CargoCount==0 && p.Balance==previous+expected+p.Boat.ChilledValue(behind.SalePrice)+singleBonus,"sell a single fish from boat");
            bag.ApplyNetworkSlots(Enumerable.Range(0,4).Select(k=>new InventorySlot(species[k],1,Catch(k))).ToArray(),0);
            p.Boat.Store(p.Cargo,species[2],large);
            p.Boat.Store(p.Cargo,species[2],little);p.Cargo.revision++;
            Call(hud,"Refresh");
            var view=(VisualElement)Get(hud,"view");
            Check(view.Q<Button>("keep-all").enabledSelf && view.Q<Button>("keep-all").style.display.value==DisplayStyle.Flex,"Keep All available for mixed pack and vacuum");
            BeginUI(view);
        }
        catch(Exception ex){Fail(ex);yield break;}
        long wallet=p.Balance;
        for(int k=0;k<7;k++){Market();yield return null;}
        try
        {
            Market();
            var controls=(VisualElement)Get(hud,"view");
            var keepAll=controls.Q<Button>("keep-all");
            var sellAll=controls.Q<Button>("sell-all");
            Check(controls.Q<Button>("next").worldBound.xMax<keepAll.worldBound.xMin &&
                keepAll.worldBound.xMax<sellAll.worldBound.xMin,"paging, Keep All and Sell All have separate hit boxes");
            Check(keepAll.panel.Pick(keepAll.worldBound.center)==keepAll,"Keep All receives pointer input");
            EndUI("KeepAll");
            keepAll.Focus();
            using(var submit=NavigationSubmitEvent.GetPooled())
            {
                submit.target=keepAll;
                keepAll.SendEvent(submit);
            }
        }
        catch(Exception ex){Fail(ex);yield break;}
        for(int k=0;k<8;k++){Market();yield return null;}
        try
        {
            Market();
            Check(book.kept.Count==8 && book.kept.Skip(2).Select(e=>e.fish.exhibitId).Distinct().Count()==6 &&
                book.kept[6].fish.length==large.length && book.kept[7].fish.length==little.length &&
                bag.FishCount+p.CargoCount==0 && p.Balance==wallet,"Keep All includes later pages, both sizes and both sources, no sale");
            Call(hud,"Keep",-1);
            Call(hud,"Sell",-1);
            Check(p.Balance==wallet && book.kept.Count==8 && !((VisualElement)Get(hud,"view")).Q<Button>("keep-all").enabledSelf,
                "repeat Keep All and Sell All leave all kept fish safe");
            var saved=JsonUtility.FromJson(PlayerPrefs.GetString(Get(p,"saveKey").ToString()),Get(p,"data").GetType());
            var copy=(HarborLog)Get(saved,"harbor");
            copy.Arrange();
            Check(copy.kept.Count==8 && copy.kept.Select(e=>JsonUtility.ToJson(e)).SequenceEqual(book.kept.Select(e=>JsonUtility.ToJson(e))),
                "Keep All reload keeps every specimen and ID");
            book.kept.RemoveRange(2,6);
            for(int j=2;j<HarborLog.KeepLimit-1;j++)
                book.kept.Add(new Exhibit(species[3].ItemId,ice));
            book.Arrange();
            bag.ApplyNetworkSlots(new[]{new InventorySlot(species[2],1,little)},0);
            p.Boat.Store(p.Cargo,species[1],behind);p.Cargo.revision++;
            Call(hud,"Refresh");Call(hud,"Keep",-1);
            Check(book.kept.Count==HarborLog.KeepLimit && bag.FishCount==0 && p.CargoCount==1 && p.Balance==wallet &&
                ((Label)Get(hud,"note")).text.Contains("1 left"),"overflow stays aboard with clear feedback");
            Call(hud,"Keep",-1);
            Check(book.kept.Count==HarborLog.KeepLimit && p.CargoCount==1 && p.Balance==wallet,"full collection keeps cargo safe");
            book.kept.RemoveRange(2,book.kept.Count-2);
            var request=new CoopInput{type="keep",slot=-1,specimen=-1,cargoRevision=p.Cargo.revision,revision=(int)Get(peer,"Revision")};
            Call(session,"HandleInput",1,request,null);
            Call(session,"HandleInput",1,request,null);
            Check(p.CargoCount==0 && book.kept.Count==3 && p.Balance==wallet,"host validates Keep All once");
            Act(20,book.kept.Last().fish.exhibitId);
            Check(bag.FishCount==1 && book.kept.Count==2 && bag.Slots.Any(e=>e.HeldLength==behind.length),"take a kept fish back to pack");
            bag.ApplyNetworkSlots(Array.Empty<InventorySlot>(),-1);
            hud.Close();
            hud.Show(false);
            Check(((VisualElement)Get(hud,"view")).Q<Button>("keep-all").style.display.value==DisplayStyle.None,"bulk actions hidden from journal");
            hud.Close();
            motor.SetNetworkState(false,true,0);
            motor.AcceptReplicaPose(p.Boat.transform.TransformPoint(p.Boat.HelmSeat),Vector3.zero,0,aboard);
            Call(session,"PilotCommand",1,peer,new CoopInput{slot=0});
            Call(session,"UpdateWinch");
            Call(session,"PilotCommand",1,peer,new CoopInput{slot=4});
            var crew=Get(session,"primary");
            int dockFrames=Mathf.CeilToInt((float)Get(crew,"approachDuration")*60)+3;
            for(int i=0;i<dockFrames && (float)Get(crew,"approachDuration")>0;i++)
                Call(session,"DockingStep",crew,1f/60);
            Check(b.dock==1,"return with collection");
            Move(new Vector3(0,.19f,-4.38f));
            Call(session,"DisplayHarbor");
        }
        catch(Exception ex){Fail(ex);yield break;}
        for(int k=0;k<4;k++)yield return null;
        try
        {
            var at=b.Local(cam.transform.position);
            Frame("UpgradeSpot",book.Plan.Desk+new Vector3(1.64f,.82f,1.32f),book.Plan.Desk,61);
            Frame("EntryDesk",new Vector3(-.07f,1.84f,-4.9f),new Vector3(-3.92f,1.22f,-3.36f),69);
            motor.RestoreLook(b.Rotation,0);
            Call(session,"DisplayHarbor");
            Frame("Wayfinding",at,at+new Vector3(0,-.08f,1),77);
            var desk=ApproachDesk();
            BeginUI(desk);
        }
        catch(Exception ex){Fail(ex);yield break;}
        for(int k=0;k<7;k++)yield return null;
        try
        {
            EndUI("DeskOptions");
            var panel=(VisualElement)Get(session,"ledger");
            var add=panel.Q<Button>("desk-fish");
            var upgrade=panel.Q<Button>("desk-plans");
            Check(add.worldBound.width>260 && !add.worldBound.Overlaps(upgrade.worldBound) &&
                panel.panel.Pick(add.worldBound.center)==add && panel.panel.Pick(upgrade.worldBound.center)==upgrade,"both full desk cards respond to clicks");
            Submit(add);
            Check((int)Get(session,"chapter")==1 && (int)Get(session,"viewTank")==0 && (int)Get(session,"collectionPage")==0,
                "desk opens kept fish across all tanks");
            Call(session,"CloseLedger");
            Move(new Vector3(0,.19f,2.5f));
            Call(session,"DisplayHarbor");
            motor.GetComponent<DiveInteraction>().SetSail();
            var ledger=(VisualElement)Get(session,"ledger");
            Check((bool)Get(session,"ledgerOpen") && (int)Get(session,"chapter")==1 && (int)Get(session,"viewTank")==1,"E at the lagoon opens collection");
            Check(ledger.Query<Button>().ToList().Any(btn=>btn.text=="Add all" && btn.enabledSelf),"Add all available with free slots");
            BeginUI(ledger);
        }
        catch(Exception ex){Fail(ex);yield break;}
        for(int k=0;k<7;k++)yield return null;
        try
        {
            EndUI("Kept");
            var ledger=(VisualElement)Get(session,"ledger");
            int id=book.kept[0].fish.exhibitId;
            Act(17,id,1);
            Check(book.tank.Count==1 && book.kept.Count==1 && book.tank[0].fish.exhibitId==id,"individual display from kept");
            Display("not-unlocked");
            Check(book.tank.Count==1,"unearned species denied");
            Display(species[0].ItemId);
            Display(species[0].ItemId);
            Check(book.tank.Count==2 && book.tank[1].replica,"one display per unlocked species");
            Call(session,"CloseLedger");
            Submit(ApproachDesk().Q<Button>("desk-fish"));
            Check((int)Get(session,"chapter")==1 && (int)Get(session,"viewTank")==0,"return to desk after using tank");
            Set(session,"collectionPage",1);
            Set(session,"noticeUntil",0f);
            Call(session,"FillLedger");
            BeginUI(ledger);
        }
        catch(Exception ex){Fail(ex);yield break;}
        for(int k=0;k<7;k++)yield return null;
        try
        {
            EndUI("Unlocked");
            Set(m,"orderAt",0f);
            var fill=((VisualElement)Get(session,"ledger")).Query<Button>().ToList().First(btn=>btn.text=="Add all");
            fill.Focus();
            using(var submit=NavigationSubmitEvent.GetPooled())
            {
                submit.target=fill;
                fill.SendEvent(submit);
            }
            Check(book.tank.Count==6 && book.kept.Count==0 && book.tank.Select(e=>e.species).Distinct().Count()==6 &&
                book.tank.Count(e=>e.replica)==4,"Add all fills free slots with kept fish first");
            Act(19,0,1);
            Check(book.tank.Count==6 && p.TotalCaught==6,"repeat Add all respects capacity and XP");
            Call(session,"BuildHome",b);
            Call(session,"OpenChapter",1,1);
            BeginUI((VisualElement)Get(session,"ledger"));
        }
        catch(Exception ex){Fail(ex);yield break;}
        for(int k=0;k<7;k++)yield return null;
        try
        {
            EndUI("OnDisplay");
            Call(session,"CloseLedger");
            var full=ApproachDesk();
            Check(full.Q<Label>("desk-add").text=="Manage fish","manage fish at capacity");
            Submit(full.Q<Button>("desk-fish"));
            Check((int)Get(session,"collectionPage")==2,"open displayed fish when full");
            Call(session,"CloseLedger");
            Act(3,book.tank.First(e=>e.replica).fish.exhibitId);
            Check(book.tank.Count==5 && bag.FishCount==0 && p.TotalCaught==6,"remove display without minting a fish");
            Submit(ApproachDesk().Q<Button>("desk-fish"));
            Check((int)Get(session,"collectionPage")==1,"show unlocked fish when there is space and no kept fish");
            Call(session,"CloseLedger");
            Act(3,book.tank.First(e=>e.species==species[2].ItemId).fish.exhibitId);
            Check(bag.FishCount==1 && bag.Slots.Any(e=>e.HeldLength==large.length && e.HeldCatch.Appearance==large.Appearance),"real trophy returned with weather and size");
            Move(new Vector3(0,.19f,-1.68f));
            p.SetAdminBalance(5000);
            Check((bool)typeof(CoopSession).GetMethod("InsideHome",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{b,motor.transform.position}),"inside room away from desk");
            Act(16,2);
            Check(book.Tier==2 && p.Balance==0 && book.tank.Count==4 && book.tank.Count(e=>e.replica)==3,"upgrade from inside keeps specimens and journal displays");
            Act(19);
            Check(book.tank.Count==6 && book.tank.Select(e=>e.species).Distinct().Count()==6,"refill only missing species");
            for(int k=0;k<23;k++)book.kept.Add(new Exhibit(species[k%6].ItemId,Catch(k)));
            book.Arrange();
            Act(19,0,2);
            Check(book.Count(2)==10 && book.Count(1)==6 && book.kept.Count==13,"target one side tank without filling the main tank");
            Act(19);
            Check(book.Count(1)==15 && book.kept.Count==4 && book.tank.Count==25,"all tanks mode stops at total capacity");
            var saved=JsonUtility.FromJson(PlayerPrefs.GetString(Get(p,"saveKey").ToString()),Get(p,"data").GetType());
            var copy=(HarborLog)Get(saved,"harbor");
            copy.Arrange();
            var all=copy.kept.Concat(copy.tank).ToList();
            Check(all.Count==29 && all.Select(e=>e.fish.exhibitId).Distinct().Count()==29 &&
                copy.tank.Count(e=>e.replica)==book.tank.Count(e=>e.replica),"stable IDs and replica flags across multiple tanks and the reserve");
            long money=p.Balance;
            p.KeepCatch(-1,-1);
            Check(bag.FishCount==1 && book.kept.Count==4 && money==p.Balance,"Keep All outside the market blocked");
            var id=book.kept[0].fish.exhibitId;
            bag.ApplyNetworkSlots(Enumerable.Range(0,bag.FishCapacity).Select(j=>new InventorySlot(species[1],1,behind)).ToArray(),0);
            Act(20,id);
            Check(book.kept.Any(e=>e.fish.exhibitId==id) && bag.FishCount==bag.FishCapacity,"full backpack cannot lose a kept fish");
        }
        catch(Exception ex){Fail(ex);yield break;}
        Debug.Log("COLLECTION "+(failures==0?"PASS":"FAIL")+" issues "+failures);
        EditorApplication.Exit(failures>0?1:0);
    }

    IEnumerator Start()
    {
        for(int j=0;j<20;j++)yield return null;
        try
        {
            session=FindAnyObjectByType<CoopSession>();
            motor=FindAnyObjectByType<BoatTestPlayer>();
            p=motor.GetComponent<FishingProfile>();
            bag=motor.GetComponent<PlayerInventory>();
            peer=((IDictionary)Get(session,"peers"))[1];
            m=Get(peer,"Harbor");
            b=(CoopSession.Berth)Get(m,"card");
            cam=Camera.main;
            rt=new RenderTexture(1536,864,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            foreach(var mesh in motor.GetComponentsInChildren<Renderer>(true))mesh.forceRenderingOff=true;
            species=new[]{"Goldfin","EmberPerch","LanternJaw","ReefRunner","Sailfin","TwilightRay"}
                .Select(x=>AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/BelowTheSurface/Items/"+x+".asset")).ToArray();
            if(Environment.GetCommandLineArgs().Contains("-restoreMarine"))
            {
                VerifyRestart();
                Debug.Log("RESTORE "+(failures==0?"PASS":"FAIL")+" issues "+failures);
                EditorApplication.Exit(failures>0?1:0);
                yield break;
            }
            Check(book.Tier==1 && book.capacity==6 && p.AtHarbor,"starter lodge");
            if(Environment.GetCommandLineArgs().Contains("-soundings")){VerifySoundings();yield break;}
            var mode=Environment.GetCommandLineArgs().FirstOrDefault(x=>x is "-mooringCrew" or "-quayRoute" or "-shelterCrew" or "-rafters" or "-snowCrew");
            if(mode!=null)
            {
                if(mode is "-mooringCrew" or "-quayRoute")VerifyMooringCrew();
                if(mode=="-shelterCrew")VerifyShelterCrew();
                if(mode=="-rafters")VerifyRafters();
                if(Environment.GetCommandLineArgs().Contains("-snowCrew"))VerifySnow();
                Debug.Log(mode+" "+(failures==0?"PASS":"FAIL")+" issues "+failures);
                EditorApplication.Exit(failures>0?1:0);
                yield break;
            }
        }
        catch(Exception ex){Fail(ex);yield break;}
        bool vault=Environment.GetCommandLineArgs().Contains("-vault") || Environment.GetCommandLineArgs().Contains("-restoreVault");
        if(vault || Environment.GetCommandLineArgs().Contains("-marine"))
        {
            var phases=vault?VaultRun():MarineRun();
            while(true)
            {
                try{if(!phases.MoveNext())break;}
                catch(Exception ex){Fail(ex);yield break;}
                yield return phases.Current;
            }
            Debug.Log((vault?"PETREL ":"MARINE ")+(failures==0?"PASS":"FAIL")+" issues "+failures);
            EditorApplication.Exit(failures>0?1:0);
            yield break;
        }
        if(Environment.GetCommandLineArgs().Contains("-menus") || Environment.GetCommandLineArgs().Contains("-compass"))
        {
            bool compass = Environment.GetCommandLineArgs().Contains("-compass");
            var sequence=compass ? CompassRun() : Menus();
            while(true)
            {
                try{if(!sequence.MoveNext())break;}
                catch(Exception ex){Fail(ex);yield break;}
                yield return sequence.Current;
            }
            Debug.Log((compass ? "COMPASS " : "MENUS ")+(failures==0?"PASS":"FAIL")+" issues "+failures);
            EditorApplication.Exit(failures>0?1:0);
            yield break;
        }
        if(Environment.GetCommandLineArgs().Contains("-catalog"))
        {
            try{Catalog();}
            catch(Exception ex){Fail(ex);yield break;}
            Debug.Log("CATALOG PASS");
            EditorApplication.Exit(0);
            yield break;
        }
        if(Environment.GetCommandLineArgs().Contains("-neighbors"))
        {
            try{Neighbors();}
            catch(Exception ex){Fail(ex);yield break;}
            Debug.Log("NEIGHBORS "+(failures==0?"PASS":"FAIL")+" issues "+failures);
            EditorApplication.Exit(failures>0?1:0);
            yield break;
        }
        if(Environment.GetCommandLineArgs().Contains("-lagoonCrew"))
        {
            var lagoon=LagoonRun();
            while(true)
            {
                try{if(!lagoon.MoveNext())break;}
                catch(Exception ex){Fail(ex);yield break;}
                yield return lagoon.Current;
            }
            Debug.Log("LAGOON "+(failures==0?"PASS":"FAIL")+" issues "+failures);
            EditorApplication.Exit(failures>0?1:0);
            yield break;
        }
        if(Environment.GetCommandLineArgs().Contains("-collection"))
        {
            yield return CollectionRun();
            yield break;
        }
        try
        {
            Move(new Vector3(3.75f,.19f,-2.98f));Act(16,2);
            Check(book.Tier==1 && p.Balance==0,"insufficient funds");
            p.SetAdminBalance(175000);
            Act(16,4);Check(book.Tier==1 && p.Balance==175000,"no skipping");
            Move(new Vector3(0,.19f,-7.43f));Act(16,2);
            Check(book.Tier==1 && p.Balance==175000,"off station denied");
            Move(new Vector3(3.75f,.19f,-2.98f));
            var draft=HousePlan.Get(2);
            string asset=draft.asset;
            draft.asset="Unavailable";
            Act(16,2);
            draft.asset=asset;
            Check(p.Balance==175000 && book.Tier==1 && GameObject.Find("Gallery(Clone)"),"missing model keeps home and money");
            VisitorChecks();
            book.pet=1;book.hermit="Coral";book.poolStage=book.stationStage=book.museum=2;
            book.decor=31;
            for(int j=0;j<18;j++)book.tank.Add(new Exhibit(species[j%6].ItemId,Catch(j)));
            book.Arrange();
            Check(book.capacity==18 && book.Count(1)==18 && book.Plan.tanks.Length==1 && book.tank.Select(e=>e.fish.exhibitId).Distinct().Count()==18,"full lagoon recovered");
            Call(session,"BuildHome",b);
            HarborFit();
            Frame("Back",new Vector3(5,2.44f,23),new Vector3(0,2.31f,6.73f),54);
            Frame("Sailing",b.Local(p.Boat.PassagePoint.Value)+Vector3.up*2.8f,new Vector3(0,1.42f,0),32);
            Frame("Starter",new Vector3(0,1.84f,-5.54f),new Vector3(0,1.49f,.5f),70);
            CheckBook();
            Frame("Sofa",new Vector3(0,1.85f,-4.11f),new Vector3(0,.65f,-.58f),62);
            Frame("Compass",new Vector3(0,2,-1.09f),new Vector3(0,.13f,-.58f),75);
            Frame("Desk",book.Plan.Desk+new Vector3(1.7f,.84f,1.27f),book.Plan.Desk,59);
        }
        catch(Exception ex){Fail(ex);yield break;}
        for(int tier=2;tier<=4;tier++)
        {
            // Render the upgrade station in the actual HUD with confirmation and the next preview.
            try{ShowPlans(tier);}
            catch(Exception ex){Fail(ex);yield break;}
            for(int frame=0;frame<5;frame++)yield return null;
            doc.panelSettings.targetTexture=ui;
            for(int frame=0;frame<7;frame++)yield return null;
            try{CaptureUI(tier);Upgrade(tier);}
            catch(Exception ex){Fail(ex);yield break;}
            for(int f=0;f<3;f++)yield return null;
            try{HarborFit();Photos();Walk();Swimmers();if(Environment.GetCommandLineArgs().Contains("-houseTour"))Tour();}
            catch(Exception ex){Fail(ex);yield break;}
        }
        try
        {
            long wallet=p.Balance;
            Move(new Vector3(-2.32f,book.Plan.floor,-3.29f));Act(16,5);
            Check(book.Tier==4 && wallet==p.Balance,"max tier");
            var body=JsonUtility.ToJson(b);
            var wire="!"+ExpeditionArchive.Pack(body);
            Check(wire.Length+2000<16384,"full card compressed "+body.Length+" to "+wire.Length);
            Call(session,"ReadHarbor",wire);
            var mirror=(CoopSession.Berth)((IDictionary)Get(session,"berths"))[1];
            Check(mirror.book.Tier==4 && mirror.book.tank.Count==100 && mirror.book.tank[98].aquarium==5,"guest sees estate and exhibits");
            ((IDictionary)Get(session,"berths"))[1]=b;
            var desk=ApproachDesk();
            Check(desk.Q<Label>("desk-upgrade").text=="House details","no upgrade offered at max level");
            Submit(desk.Q<Button>("desk-plans"));
            Check(!desk.Q<Button>("purchase").enabledSelf && desk.Q<Button>("purchase").text=="Fully upgraded","max level shop");
            Submit(desk.Q<Button>("house-back"));
            Submit(desk.Q<Button>("desk-fish"));
            Check((int)Get(session,"chapter")==1 && (int)Get(session,"viewTank")==0,"all tanks at estate desk");
        }
        catch(Exception ex){Fail(ex);yield break;}
        for(int j=0;j<6;j++)yield return null;
        Call(session,"CloseLedger");
        Debug.Log("HOUSING "+(failures==0?"PASS":"FAIL")+" issues "+failures);
        EditorApplication.Exit(failures>0?1:0);
    }
    void VisitorChecks()
    {
        var peers=(IDictionary)Get(session,"peers");
        var visitor=Activator.CreateInstance(peer.GetType(),true);
        var guest=Call(session,"SpawnDiver",1,true);
        var gp=(FishingProfile)Get(guest,"<Profile>k__BackingField");
        gp.Load("housing-guest-"+Guid.NewGuid().ToString("N"));
        gp.SetAdminBalance(250000);
        Set(visitor,"Diver",guest);Set(visitor,"Seat",1);Set(visitor,"Id",2);
        peers.Add(2,visitor);
        Call(session,"ArriveAtHarbor",2,visitor);
        Call(session,"DockAt",visitor,peer);
        var guestMotor=gp.GetComponent<BoatTestPlayer>();
        var cc=guestMotor.GetComponent<CharacterController>();
        cc.enabled=false;
        guestMotor.transform.position=b.World(new Vector3(-2.63f,.26f,-3.03f));
        cc.enabled=true;
        var mooring=Get(visitor,"Harbor");
        // Route the simulated visitor's rejection notice to the local UI, without a live relay.
        var host=Get(session,"local");
        Set(session,"local",guest);
        foreach(int code in new[]{16,3})
        {
            Set(mooring,"orderAt",0f);
            Call(session,"HarborOrder",2,visitor,new CoopInput{slot=code,specimen=2});
        }
        Set(session,"local",host);
        Check(gp.Balance==250000 && gp.Harbor.Tier==1 && book.Tier==1 && p.Balance==175000,"visitor denied at owner's desk");
        peers.Remove(2);
        ((IDictionary)Get(session,"berths")).Remove(2);
        gp.gameObject.SetActive(false);
        Destroy(gp.gameObject);
        Call(session,"HarborArt");
    }
    UIDocument doc;
    RenderTexture ui;
    static void Submit(Button button)
    {
        button.Focus();
        using var evt=NavigationSubmitEvent.GetPooled();
        evt.target=button;
        button.SendEvent(evt);
    }
    VisualElement ApproachDesk()
    {
        var plan=book.Plan;
        Move(new Vector3(0,plan.floor,plan.Desk.z+1.04f));
        var interact=motor.GetComponent<DiveInteraction>();
        Call(session,"DisplayHarbor");
        Check(interact.PierAction==null,"no desk prompt in the doorway "+plan.tier);
        for(int j=0;j<52 && b.Local(motor.transform.position).x>plan.Desk.x+1.13f;j++)
            motor.StepNetworkInput(Vector2.up,0,b.heading-90,0,false,1f/30);
        motor.View.LookAt(b.World(plan.Desk));
        Call(session,"DisplayHarbor");
        var pos=b.Local(motor.transform.position);
        var root=(Transform)Get(((IDictionary)Get(session,"homesArt"))[1],"root");
        var desk=root.Find("Harbor desk");
        Check(desk && desk.GetComponent<BoxCollider>() && desk.Find("HarborDesk(Clone)") &&
            root.GetComponentsInChildren<Transform>().Count(t=>t.name=="HarborDesk(Clone)")==1,"one solid writing desk "+plan.tier);
        Check(interact.PierAction?.Contains("Harbor desk")==true && pos.x< -2,"walk to the desk "+plan.tier+" "+pos+" "+interact.PierAction);
        if(plan.tier==1)
            Check(plan.tanks.Length==1 && !root.GetComponentsInChildren<Transform>(true).Any(t=>t.name=="Annex(Clone)"),
                "unobstructed window bays on both sides of the lodge");
        interact.SetSail();
        var ledger=(VisualElement)Get(session,"ledger");
        Check((bool)Get(session,"ledgerOpen") && ledger.Q("desk-sheet").style.display.value==DisplayStyle.Flex &&
            ledger.Q("directory").style.display.value==DisplayStyle.None,"desk choices "+plan.tier);
        return ledger;
    }
    void ShowPlans(int tier)
    {
        var prev=book.Plan;
        var ledger=ApproachDesk();
        Submit(ledger.Q<Button>("desk-plans"));
        Check(ledger.Q("preview").style.display.value==DisplayStyle.Flex && (int)Get(session,"reviewTier")==tier,"desk opens plans "+tier);
        Check(ledger.Q("house-shop").Q<ScrollView>()==null && ledger.Q("directory").style.display.value==DisplayStyle.None,"no scroller on plans");
        if(tier==2)
        {
            var price=ledger.Q<Button>("purchase");
            long wallet=p.Balance;
            Submit(ledger.Q<Button>("prev"));
            Check(!price.enabledSelf && ledger.Q<Label>("product").text==prev.name && ledger.Q<Image>("portrait").image,"owned lodge");
            Submit(ledger.Q<Button>("next"));Submit(ledger.Q<Button>("next"));
            Check(!price.enabledSelf && price.text.Contains("Locked") && ledger.Q<Label>("note").text.Contains("Pavilion"),"no tier skipping");
            Submit(ledger.Q<Button>("prev"));
            p.SetAdminBalance(2000);Call(session,"FillLedger");
            Check(!price.enabledSelf && ledger.Q<Label>("note").text.Contains("$3,000"),"shortfall stated");
            p.SetAdminBalance((int)wallet);Call(session,"FillLedger");
            Submit(ledger.Q<Button>("purchase"));
            Submit(ledger.Q<Button>("cancel-plan"));
            Check(p.Balance==wallet && book.Tier==1 && (int)Get(session,"reviewTier")==0,"cancel spends nothing");
            Submit(ledger.Q<Button>("house-decor"));
            Check(ledger.Q("directory").style.display.value==DisplayStyle.Flex,"visits and decor still available");
            Submit(ledger.Q<Button>("house-start"));
            Check(price.enabledSelf && price.text.Contains("Upgrade"),"return from harbor");
            Submit(price);
        }
        Set(session,"noticeUntil",0f);
        Call(session,"FillLedger");
        Check(ledger.Q<Button>("purchase").text.Contains("Confirm") && prev.tier==book.Tier,"confirmation before spending");
        doc=FindObjectsByType<UIDocument>().First(x=>x.rootVisualElement==ledger);
        int width=tier==2?1536:tier==3?1024:2560;
        ui=new RenderTexture(width,tier==2?864:tier==3?768:1080,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        ui.Create();
    }
    void CaptureUI(int tier)
    {
        var root=doc.rootVisualElement;
        var shop=root.Q("house-shop");
        Check(shop.Q<Button>("travel").style.display.value==DisplayStyle.None,"no stray travel or refit on desk plan");
        foreach(var key in new[]{"prev","next","purchase","cancel-plan","page","portrait","product","description","note","close","house-back","page-heading","page-summary"})
        {
            var element=shop.Q(key);
            var rect=element.worldBound;
            Check(rect.height>5 && rect.width>5 && root.worldBound.Contains(rect.min) && root.worldBound.Contains(rect.max) &&
                (element is not Button button || !button.enabledSelf || root.panel.Pick(rect.center)==button),
                "visible "+key+" "+ui.width+" x "+ui.height);
        }
        var prev=RenderTexture.active;
        RenderTexture.active=ui;
        var tex=new Texture2D(ui.width,ui.height,TextureFormat.RGBA32,false);
        tex.ReadPixels(new Rect(0,0,ui.width,ui.height),0,0);tex.Apply();
        System.IO.File.WriteAllBytes("House"+tier+"Plans.png",tex.EncodeToPNG());
        RenderTexture.active=prev;Destroy(tex);
        doc.panelSettings.targetTexture=null;
        Destroy(ui);
    }
    void Fail(Exception ex){Debug.LogError("HOUSING FAIL "+ex);EditorApplication.Exit(1);}
    FishCatch Catch(int j)=>new(species[j%6],.47f+(j*371%89)*.008f,3.24f+j*.661f)
        {mutation=(byte)(j%8),gale=j%9==2,iced=j%11==0,electrified=j%9==2};
    void Select(int j)
    {
        bag.ApplyNetworkSlots(new[]{new InventorySlot(species[j%6],1,Catch(j))},0);
    }
    void Upgrade(int tier)
    {
        var prev=book.Plan;
        var price=new[]{0,0,5000,25000,100000}[tier];
        long wallet=p.Balance;
        var lengths=book.tank.ToDictionary(e=>e.fish.exhibitId,e=>e.fish.length);
        var ids=book.tank.ToDictionary(e=>e.fish.exhibitId,e=>e.aquarium);
        Set(m,"orderAt",0f);
        var ledger=(VisualElement)Get(session,"ledger");
        Submit(ledger.Q<Button>("purchase"));
        Check(book.Tier==tier && wallet-p.Balance==price,"buy from the desk confirmation "+tier);
        Call(session,"CloseLedger");
        Act(16,tier);
        var plan=book.Plan;
        Check(plan.tier==tier && wallet-p.Balance==price,"buy once "+tier+" "+Get(session,"telegram"));
        if(tier!=plan.tier)throw new Exception("purchase stopped");
        // A full 18-slot starter lagoon becomes a 15-place panorama and
        // a separate ten-place reef. Keep all occupied slots that still fit.
        var seen=new int[plan.tanks.Length];
        bool retained=true;
        foreach(var e in book.tank)
        {
            int originalIndex=ids[e.fish.exhibitId]-1;
            if((uint)originalIndex<seen.Length && ++seen[originalIndex]<=plan.tanks[originalIndex].slots)
                retained &= e.aquarium==originalIndex+1;
            retained &= e.aquarium>0 && e.aquarium<=plan.tanks.Length;
        }
        Check(retained && book.tank.Select(e=>e.fish.exhibitId).Distinct().Count()==ids.Count &&
            plan.tanks.Select((tank,k)=>book.Count(k+1)<=tank.slots).All(ok=>ok),"keep every specimen and every slot that still fits");
        if(tier==2)Check(book.Count(1)==15 && book.Count(2)==3,"only the lagoon overflow moves to the west reef");
        Check(book.tank.Count==lengths.Count && book.tank.All(e=>lengths[e.fish.exhibitId]==e.fish.length),"all fish kept");
        Check(GameObject.Find(plan.asset+"(Clone)") && !GameObject.Find(prev.asset+"(Clone)"),"only purchased house active");
        Check(book.capacity==new[]{0,0,25,50,100}[tier] && plan.tanks.Length==new[]{0,0,2,3,5}[tier],"capacity "+tier);
        Check(plan.tanks.Length>=prev.tanks.Length && prev.tanks.Select((before,k)=>plan.tanks[k].Fit>before.Fit).All(ok=>ok),
            "larger exhibits at each existing tank");
        for(int t=1;t<=plan.tanks.Length;t++)
        {
            while(book.Count(t)<plan.tanks[t-1].slots)
            {
                int j=book.tank.Count;Select(j);Act(2,0,t);
                if(book.tank.Count!=j+1)throw new Exception("Failed deposit "+j+" "+Get(session,"telegram"));
            }
            Select(121);Act(2,0,t);
            Check(bag.FishCount==1 && book.Count(t)==plan.tanks[t-1].slots,"full "+plan.tanks[t-1].name);
        }
        var original=book.tank[1];
        // Replaying a stale request cannot remove the next fish or reuse a moved slot.
        var stale=new CoopInput{slot=3,specimen=original.fish.exhibitId,revision=b.tankRevision};
        var pack=Enumerable.Range(0,bag.FishCapacity).Select(n=>new InventorySlot(species[0],1,Catch(0))).ToArray();
        bag.ApplyNetworkSlots(pack,0);
        Act(3,original.fish.exhibitId);
        Check(book.tank.Contains(original),"full pack refusal");
        Set(m,"orderAt",0f);
        Call(session,"HarborOrder",1,peer,stale);
        Check(book.tank.Contains(original) && Get(session,"telegram").ToString().Contains("changed"),"outdated inventory operation rejected");
        bag.ApplyNetworkSlots(Array.Empty<InventorySlot>(),-1);
        Act(3,original.fish.exhibitId);
        Check(!book.tank.Contains(original) && bag.FishCount==1 && bag.Slots.Any(s=>s.Catches.Any(f=>f.Equals(original.fish))),"withdraw same specimen");
        int idx=bag.Slots.ToList().FindIndex(s=>s.Catches.Count>0);
        bag.ApplyNetworkSlots(bag.Slots.ToArray(),idx);
        Act(2,idx,original.aquarium);
        Check(book.tank.Count==plan.Capacity && book.tank.Last().fish.exhibitId==original.fish.exhibitId,"return same ID");
        var last=book.tank.Last();
        var visuals=((IDictionary)Get(session,"homesArt"))[1];
        Call(session,"BuildHome",b);
        var oldModel=(Transform)Get(((IList)Get(visuals,"fish"))[0],"Item1");
        b.tankRevision++;
        Call(session,"BuildHome",b);
        Check(oldModel==(Transform)Get(((IList)Get(visuals,"fish"))[0],"Item1"),"display models reused");
        string key=last.species;
        last.species="Unavailable";Act(3,last.fish.exhibitId);
        Check(book.tank.Contains(last),"missing definition retained");
        last.species=key;
        var saved=JsonUtility.FromJson(PlayerPrefs.GetString(Get(p,"saveKey").ToString()),Get(p,"data").GetType());
        var copy=(HarborLog)Get(saved,"harbor");
        Check(copy.Tier==tier && JsonUtility.ToJson(copy.tank.Last())==JsonUtility.ToJson(last) &&
            (long)Get(saved,"balance")==p.Balance,"save round trip "+tier);
        Call(session,"BuildHome",b);
        Physics.SyncTransforms();
    }

    void Photos()
    {
        var plan=book.Plan;
        float z=plan.floor;
        float d=plan.tier==4?30:plan.tier==3?26:23;
        var front=new Vector3(-4.81f,2.51f,-d);
        // The moored skiff can obscure the station when shooting from beyond the pier.
        var boat=p.Boat.transform;
        var moored=boat.position;
        var surface=OceanRenderer.Active.GetComponent<MeshRenderer>();
        var original=new MaterialPropertyBlock();
        surface.GetPropertyBlock(original);
        var port=new MaterialPropertyBlock();
        surface.GetPropertyBlock(port);
        boat.position=moored+Vector3.back*100;
        port.SetMatrix("_CockpitWorldToLocal",boat.worldToLocalMatrix);
        surface.SetPropertyBlock(port);
        var focus=new Vector3(.61f,z+(plan.tier==4?3.76f:2.51f),-5.5f);
        Frame("Front",front,focus,54);
        Frame("View",front,focus,54,640,360);
        Frame("Approach",new Vector3(-d*.352f,3.4f,-d-.76f),new Vector3(.61f,z+(plan.tier==4?3.73f:2.53f),-5.24f),plan.tier==4?58:55);
        Frame("Port",new Vector3(-d*.544f,4.06f,-d-5.24f),new Vector3(.34f,z+(plan.tier==4?3.85f:2.53f),-4.28f),51);
        Frame("Preview",new Vector3(-d*.353f,3.24f,-d-2.72f),focus,54,640,360);
        Frame("Quay",new Vector3(-1.84f,1.91f,-d+2.91f),new Vector3(.23f,z+(plan.tier==4?3.67f:2.62f),-6.22f),63,1774,887);
        Frame("Hero",new Vector3(-4.46f,2.36f,-d-2.67f),new Vector3(.232f,z+(plan.tier==4?3.33f:2.04f),-6.29f),54,1774,887);
        Frame("Card",new Vector3(-4.46f,2.36f,-d-2.67f),new Vector3(.232f,z+(plan.tier==4?3.33f:2.04f),-6.29f),54,840,420);
        boat.position=moored;
        surface.SetPropertyBlock(original);
        Frame("Rear",new Vector3(7,z+2.4f,plan.back+plan.width*1.51f),new Vector3(0,z+3.89f,plan.back),62);
        Frame("Pier",new Vector3(-1.31f,1.72f,-17.86f),new Vector3(.1f,z+2.11f,-6.4f),71);
        Frame("Facade",new Vector3(-5.1f,2.64f,-d-6),focus,53);
        Frame("Atrium",new Vector3(.11f,z+1.7f,-4.39f),new Vector3(0,z+1.62f,5),73);
        Frame("Hall",new Vector3(.47f,z+2.78f,-2.27f),new Vector3(0,z+1.51f,5),73);
        Frame("Panorama",new Vector3(0,z+1.79f,plan.face-6.39f),plan.tanks[0].Centre,65);
        Frame("Lounge",plan.tanks[1].Centre+new Vector3(-3.07f,.219f,-.17f),plan.tanks[1].Centre,78);
        Frame("East",new Vector3(plan.width-5.1f,z+1.738f,1.62f),new Vector3(plan.width-8.43f,z+1.179f,5.94f),77);
        Frame("High",new Vector3(-23,z+18.02f,-36),new Vector3(0,z+2.73f,1.33f),53);
        Frame("Desk",plan.Desk+new Vector3(1.91f,.86f,1.52f),plan.Desk,57);
        float rackX=plan.rooms.First(room=>room.name=="Equipment").at[0];
        Frame("Rack",new Vector3(rackX+.38f,z+1.65f,plan.back-3.61f),new Vector3(rackX,z+1.611f,plan.back-.91f),76);
        float centre=(plan.tier==2?7.4f:plan.tier==3?8.62f:9.97f)*.544f;
        Frame("Inlay",new Vector3(.04f,z+2.1f,centre-4.62f),new Vector3(0,z,centre-4.34f),81);
        Frame("Settee",new Vector3(.12f,z+1.64f,centre-3.37f),new Vector3(0,z+.39f,centre),60);
        if(plan.tier==2)
        {
            var home=((IDictionary)Get(session,"homesArt"))[1];
            var swim=typeof(CoopSession).GetMethod("SwimTank",BindingFlags.Static|BindingFlags.NonPublic);
            // Freeze the school at the same point for the menu illustration.
            swim.Invoke(null,new object[]{home,0f});
            Frame("CollectionCard",new Vector3(.1f,z+2.07f,plan.face-3.99f),plan.tanks[0].Centre-Vector3.up*.34f,46,840,420);
        }
        var berth=plan.rooms.First(r=>r.name=="Cabin 1");
        var v=HousePlan.Point(berth.at);
        Frame("Cabin",v+new Vector3(1,1.63f,-.544f),v+new Vector3(-1.43f,.856f,1.48f),69);
        var office=HousePlan.Point(plan.rooms.First(r=>r.name=="Office").at);
        Frame("Office",office+new Vector3(-1.67f,1.793f,-.866f),office+new Vector3(.34f,1,1.55f),68);
        if(plan.tier==4)
        {
            Frame("Upper",new Vector3(15.06f,z+5.77f,8.59f),plan.tanks[4].Centre,63);
            Frame("Balcony",new Vector3(9.66f,z+5.68f,-6.61f),new Vector3(21,z+4.97f,-8.46f),75);
            Frame("Stair",new Vector3(5.88f,z+1.71f,-3.21f),new Vector3(6.9f,z+3.68f,7.99f),73);
        }
    }
    void HarborFit()
    {
        Call(session,"BuildHome",b);
        var plan=book.Plan;
        var home=((IDictionary)Get(session,"homesArt"))[1];
        var frame=(Transform)Get(home,"props");
        var shelter=Get(home,"shelter");
        Check((int)Get(shelter,"kind")==1 && book.hermit=="Coral" && ((Transform)Get(shelter,"pet")).gameObject,"pet survives move "+book.Tier);
        var locker=(Transform)Get(Get(home,"wardrobe"),"root");
        var kitchen=(Transform)Get(Get(home,"kitchen"),"root");
        var basin=frame.Find("Breakwater tidepool");
        var mast=frame.Find("Windwatch");
        var display=(Transform)Get(home,"museum");
        Physics.SyncTransforms();
        var parts=new[]{locker,kitchen,basin,mast,display};
        foreach(var part in parts)
        {
            bool fits=true;
            foreach(var box in part.GetComponents<BoxCollider>())
            {
                var localCentre=b.Local(box.transform.TransformPoint(box.center));
                var width=Vector3.Scale(box.size,box.transform.lossyScale);
                if(Mathf.Abs(Vector3.Dot(part.forward,b.Rotation*Vector3.right))>.9f)width=new Vector3(width.z,width.y,width.x);
                var bounds=new Bounds(localCentre,width-Vector3.one*.025f);
                if(plan.blocks!=null)foreach(var block in plan.blocks)
                {
                    if(!bounds.Intersects(new Bounds(block.Centre,block.Size)))continue;
                    Debug.Log("FIT "+part.name+" "+localCentre+" intersects "+block.Centre+" "+block.Size);fits=false;
                }
                foreach(var tank in plan.tanks)if(bounds.Intersects(tank.Bounds))fits=false;
                foreach(var other in parts)
                    if(other!=part && other.GetComponents<BoxCollider>().Any(c=>c.bounds.Intersects(box.bounds)))fits=false;
            }
            Check(fits,part.name+" clearance tier "+book.Tier);
            if(book.Tier==1)
            {
                var ctr=new Vector3(0,plan.floor+.43f,-.58f);
                var foot=part.GetComponent<BoxCollider>().ClosestPoint(b.World(ctr));
                Check((b.Local(foot)-ctr).magnitude>2.42f,part.name+" outside curved starter seats");
            }
        }
        Frame("Quarters",new Vector3(0,plan.floor+4.5f,-2.2f),new Vector3(0,plan.floor,-1.5f),81);
        Frame("Pool",basin.localPosition+new Vector3(-1,2.9f,-1.32f),basin.localPosition+Vector3.up*.38f,51);
    }
    void Walk()
    {
        CheckBook();
        var plan=book.Plan;
        Move(new Vector3(0,.12f,-14.63f));
        void Step(float facing=0)=>motor.StepNetworkInput(Vector2.up,0,facing+b.heading,0,false,1f/30);
        Vector3 Pos()=>b.Local(motor.transform.position);
        for(int i=0;i<315 && Pos().z<plan.face-1.45f;i++)Step();
        Check(Pos().z>plan.face-2.14f && Mathf.Abs(Pos().y-plan.floor)<.42f,"pier to aquarium "+Pos());
        Call(session,"DisplayHarbor");
        Check(motor.GetComponent<DiveInteraction>().PierAction?.Contains("aquarium")==true,"interact aquarium");
        if(plan.tier==4)
        foreach(int side in new[]{-1,1})
        {
            Move(new Vector3(6.62f*side,plan.floor,-1.59f));
            for(int i=0;i<174 && Pos().z<9.63f;i++)Step();
            Check(Pos().z>9 && Mathf.Abs(Pos().y-plan.floor-4.11f)<.35f,"climb stairs "+Pos());
            for(int i=0;i<190 && Pos().z> -1.03f;i++)Step(180);
            Check(Pos().z<-.6f && Mathf.Abs(Pos().y-plan.floor)<.35f,"descend stairs "+Pos());
        }
        // Flood fill standing capsules from the entry and the two stair landings.
        foreach(var floor in plan.tier==4?new[]{plan.floor,plan.floor+plan.upper}:new[]{plan.floor})
        {
            var reached=new HashSet<Vector2Int>();
            var seen=new HashSet<Vector2Int>();
            var queue=new Queue<Vector2Int>();
            var dirs=new[]{Vector2Int.down,Vector2Int.up,Vector2Int.left,Vector2Int.right};
            if(floor==plan.floor)queue.Enqueue(new Vector2Int(0,-22));
            else foreach(int sign in new[]{-1,1})queue.Enqueue(new Vector2Int(sign*26,37));
            while(queue.Count!=0)
            {
                var v=queue.Dequeue();
                if(!seen.Add(v) || Mathf.Abs(v.x*.25f)>plan.width || v.y*.25f>plan.back || v.y< -30)continue;
                var pos=b.World(new Vector3(v.x*.25f,floor,v.y*.25f));
                if(Physics.CheckCapsule(pos+Vector3.up*.408f,pos+Vector3.up*1.481f,.345f,BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore) ||
                    !Physics.Raycast(pos+Vector3.up*.185f,Vector3.down,.31f,BoatTestPlayer.EnvironmentMask))continue;
                reached.Add(v);
                foreach(var d in dirs)queue.Enqueue(v+d);
            }
            foreach(var room in plan.rooms)
            {
                var v=HousePlan.Point(room.at);
                if(Math.Abs(v.y-floor)>.25f)continue;
                Check(reached.Any(point=>Vector2.Distance(new Vector2(v.x,v.z),(Vector2)point*.25f)<.64f),plan.name+" path "+room.name+" "+v);
            }
        }
    }
    // Optional 24 fps tour. Stream bottom-up RGB24 frames for the offline encoder.
    void Tour()
    {
        var plan=book.Plan;
        var island=((IDictionary)Get(session,"homesArt"))[1];
        var swim=typeof(CoopSession).GetMethod("SwimTank",BindingFlags.Static|BindingFlags.NonPublic);
        var old=cam.transform;
        var pose=(old.position,old.rotation,cam.fieldOfView,cam.aspect,cam.targetTexture,RenderTexture.active);
        var frame=new RenderTexture(1152,648,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        var tex=new Texture2D(1152,648,TextureFormat.RGB24,false);
        using var output=System.IO.File.Create("House"+book.Tier+".rgb");
        cam.targetTexture=frame;
        cam.aspect=16/9f;
        int j=0;
        float z=plan.floor;
        void Shot(int frames,Func<float,Vector3> at,Func<float,Vector3> focus,float angle)
        {
            for(int k=0;k<frames;k++)
            {
                float t=Mathf.SmoothStep(0,1,(float)k/(frames-1));
                old.position=b.World(at(t));
                old.LookAt(b.World(focus(t)));
                cam.fieldOfView=angle;
                swim.Invoke(null,new object[]{island,j++/24f});
                cam.Render();
                RenderTexture.active=frame;
                tex.ReadPixels(new Rect(0,0,1152,648),0,0,false);
                var rgb=tex.GetRawTextureData();
                output.Write(rgb,0,rgb.Length);
            }
        }
        Shot(84,t=>new Vector3(3.15f-4.35f*t,2.63f-.7f*t,-27+10*t),
            t=>new Vector3(0,z+(book.Tier==4?3.54f:2.54f)-t,-5.8f),62);
        Shot(126,t=>new Vector3(0,1.772f+Mathf.Clamp01((t*16-3)/3)*z,-13.12f+16*t),
            t=>new Vector3(0,z+1.73f,4+8*t),71);
        Shot(84,t=>new Vector3(-1.8f+3.6f*t,z+1.71f,plan.face-6.17f+t),
            t=>plan.tanks[0].Centre,67);
        var cabin=HousePlan.Point(plan.rooms.First(r=>r.name=="Cabin 1").at);
        Shot(48,t=>cabin+new Vector3(1.06f-t,1.73f,-.65f),t=>cabin+new Vector3(-1.4f,.88f,1.35f),71);
        var office=HousePlan.Point(plan.rooms.First(r=>r.name=="Office").at);
        Shot(48,t=>office+new Vector3(-1.67f+t,1.74f,-.92f),t=>office+new Vector3(.33f,1,1.29f),68);
        if(plan.tier==4)
        {
            Shot(88,t=>new Vector3(6.62f,z+1.77f+4.11f*Mathf.Clamp01((10.7f*t-1.21f)/7.92f),-1.09f+10.7f*t),
                t=>new Vector3(6.62f+t*t*2.23f,z+5.69f,10.6f+t*4),72);
            Shot(72,t=>new Vector3(11.65f+t*4.21f,z+5.89f,11.18f+3*t),t=>plan.tanks[4].Centre,72);
        }
        cam.targetTexture=pose.targetTexture;cam.fieldOfView=pose.fieldOfView;cam.aspect=pose.aspect;
        old.SetPositionAndRotation(pose.position,pose.rotation);RenderTexture.active=pose.active;
        Destroy(tex);Destroy(frame);
        Debug.Log("HOME FRAMES "+j);
    }
    void Swimmers()
    {
        var a=((IDictionary)Get(session,"homesArt"))[1];
        var display=(IList)Get(a,"fish");
        Check(display.Count==book.capacity,"all "+display.Count+" visible");
        var swim=typeof(CoopSession).GetMethod("SwimTank",BindingFlags.Static|BindingFlags.NonPublic);
        bool inside=true;
        float largest=0;
        for(int j=0;j<72;j++)
        {
            swim.Invoke(null,new object[]{a,j*.625f});
            foreach(var item in display)
            {
                var t=(Transform)Get(item,"Item1");
                var len=(float)Get(item,"Item3");
                var tank=book.Plan.tanks[(int)Get(item,"Item5")];
                var bounds=tank.Bounds;
                bounds.Expand(-len);
                inside&=bounds.Contains(t.localPosition);
                largest=Mathf.Max(largest,len);
            }
        }
        Check(inside,"swim bounds "+book.Plan.name+" max "+largest);
        var timer=System.Diagnostics.Stopwatch.StartNew();
        var args=new object[]{a,0f};
        for(int j=0;j<300;j++)swim.Invoke(null,args);
        Debug.Log("HOME PERF "+display.Count+" swimmers "+timer.Elapsed.TotalMilliseconds/300+" ms per step");
        if(book.Tier==4)
        {
            var tr=cam.transform;
            var saved=(tr.position,tr.rotation,cam.targetTexture,cam.fieldOfView,cam.aspect,RenderTexture.active);
            cam.targetTexture=rt;
            cam.fieldOfView=72;cam.aspect=16f/9;
            tr.position=b.World(new Vector3(0,book.Plan.floor+1.75f,-4.43f));
            tr.LookAt(b.World(book.Plan.tanks[0].Centre));
            var sync=new Texture2D(1,1,TextureFormat.RGB24,false);
            var times=new List<double>();
            for(int frame=0;frame<29;frame++)
            {
                timer.Restart();
                args[1]=frame/30f;
                swim.Invoke(null,args);
                cam.Render();
                RenderTexture.active=rt;
                sync.ReadPixels(new Rect(760,410,1,1),0,0,false);
                timer.Stop();
                if(frame>=4)times.Add(timer.Elapsed.TotalMilliseconds);
            }
            times.Sort();
            Debug.Log("HOME PERF 1536x864 stocked Estate through camera render and readback "+times[12]+" ms median, "+times[23]+" ms p95 on "+SystemInfo.graphicsDeviceName);
            cam.targetTexture=saved.targetTexture;cam.fieldOfView=saved.fieldOfView;cam.aspect=saved.aspect;
            tr.SetPositionAndRotation(saved.position,saved.rotation);
            RenderTexture.active=saved.active;
            Destroy(sync);
        }
    }
}
#endif

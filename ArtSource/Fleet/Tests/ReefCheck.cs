#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.Collections;
using System.Reflection;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Player;
using BelowTheSurface.Ocean;
using Stage = BelowTheSurface.Inventory.FishingProfile.ReefRun;

// Copy to Assets/ in a disposable QA project, then run -batchmode -executeMethod ReefCheck.Run -diveStudy
public class ReefCheck : MonoBehaviour
{
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static object Read(object o,string name)=>o.GetType().GetField(name,Flags).GetValue(o);
    static void Set(object o,string name,object value)=>o.GetType().GetField(name,Flags).SetValue(o,value);
    static object Call(object o,string name,params object[] args)=>o.GetType().GetMethod(name,Flags).Invoke(o,args);
    public static void Run()
    {
        // Let the editor finish initializing its search indexes before switching scenes.
        if (Application.isBatchMode)
            EditorApplication.delayCall += () => EditorApplication.delayCall += OpenTestScene;
        else OpenTestScene();
    }
    static void OpenTestScene()
    {
        SessionState.SetBool("testReef",true);
        EditorSceneManager.OpenScene("Assets/BelowTheSurface/Scenes/OceanTest.unity");
        EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Isolate()
    {
        if(SessionState.GetBool("testReef",false))
            DiveDisplay.SaveSlot=-UnityEngine.Random.Range(1000000,1000000000);
    }
    [RuntimeInitializeOnLoadMethod]
    static void Init()
    {
        if (!SessionState.GetBool("testReef",false)) return;
        SessionState.EraseBool("testReef");
        new GameObject("Reef check").AddComponent<ReefCheck>();
    }
    IEnumerator Start()
    {
        for(int n=0;n<12;n++)yield return null;
        var rig=FindAnyObjectByType<BoatTestPlayer>().GetComponent<DiveInteraction>();
        var motor=rig.GetComponent<BoatTestPlayer>();
        var session=FindAnyObjectByType<CoopSession>();
        // The shore faces the particular route. Other interactions along the
        // way (including the desk) no longer mean the diver can board.
        var berth=(CoopSession.Berth)((IDictionary)Read(session,"berths"))[1];
        for(int n=0;n<210 && rig.DepartureAction==null;n++)
        {
            motor.StepNetworkInput(Vector2.up,0,180+berth.heading,7,false,1f/30);
            Call(session,"DisplayHarbor");
        }
        if(rig.DepartureAction!="Set Sail" || rig.SetSail==null)
        {
            Debug.LogError("REEF FAIL cannot reach pier "+berth.Local(motor.transform.position));
            EditorApplication.Exit(1);yield break;
        }
        rig.SetSail.Invoke();
        for(int n=0;n<15;n++)yield return null;
        // Casting off directly from the pier assigns the pilot. Release with the
        // same host command as E before presenting specimens to the diver.
        if(motor.HelmBoat)
        {
            var peer=((IDictionary)Read(session,"peers"))[1];
            Call(session,"PilotCommand",1,peer,new CoopInput{slot=2});
            yield return null;
        }
        try
        {
            Check(!motor.GetComponent<FishingProfile>().AtHarbor,"departed from pier");
            Check(!motor.HelmBoat,"released paddles to handle fish");
            Exercise();
            Debug.Log("REEF PASS");
            EditorApplication.Exit(0);
        }
        catch(System.Exception ex) { Debug.LogError("REEF FAIL "+ex); EditorApplication.Exit(1); }
    }
    static void Check(bool ok,string label)
    {
        if(!ok) throw new System.Exception(label);
        Debug.Log("REEF OK "+label);
    }
    static void Move(FishingProfile p,bool wet)
    {
        var m=p.GetComponent<BoatTestPlayer>();
        m.SetNetworkState(wet,!wet,0);
        p.GetComponent<PlayerVitals>().ApplyNetworkState(80,wet ? 3 : 0);
        m.AcceptReplicaPose(wet?p.Boat.transform.position+Vector3.down*4:p.StationPoint(FishingProfile.Station.Market),
            Vector3.zero,0,wet?null:p.Boat.GetComponent<Rigidbody>());
        Call(p,"TrackDive");
    }
    static void RenderIce(ItemDefinition item,int angle)
    {
        var root=new GameObject("Study").transform;
        root.position=new Vector3(0,500,0);
        var obj=item.SpawnModel(root);
        GameObject ice=null;
        ReefIce.Display(obj.transform,ref ice,true);
        var cam=new GameObject("Portrait").AddComponent<Camera>();
        cam.orthographic=true;cam.orthographicSize=.19f;
        cam.backgroundColor=new Color(.028f,.1f,.16f);
        cam.clearFlags=CameraClearFlags.SolidColor;
        cam.transform.position=root.position+new Vector3(1,.03f,angle*.6f);
        cam.transform.LookAt(root.position+Vector3.down*.03f);
        var rt=new RenderTexture(640,400,24);
        cam.targetTexture=rt;
        Shader.SetGlobalVector("_PelagicWeather",new Vector4(1,0,0,0));
        cam.Render();
        RenderTexture.active=rt;
        var tex=new Texture2D(640,400,TextureFormat.RGB24,false);
        tex.ReadPixels(new Rect(0,0,640,400),0,0);tex.Apply();
        System.IO.File.WriteAllBytes("ice"+angle+".png",tex.EncodeToPNG());
        RenderTexture.active=null;
        root.gameObject.SetActive(false);
        cam.enabled=false;
    }

    static void CheckFishGrip(PlayerInventory bag, ItemDefinition fish)
    {
        var motor=bag.GetComponent<BoatTestPlayer>();
        var visuals=bag.GetComponent<FirstPersonBodyVisuals>();
        motor.SetNetworkState(false,true,0);
        motor.RestoreLook(motor.transform.rotation,0);
        var sea=OceanRenderer.Active;
        sea.ClimateOverrides=66;
        sea.SetGale(false);
        bag.ApplyNetworkSlots(System.Array.Empty<InventorySlot>(),-1);
        Check(bag.AddFish(fish,.92f,7),"first large specimen accepted");
        bag.ToggleSlot(0);
        var model=visuals.CarriedModel;
        bool Fits(float metres, bool both)
        {
            Call(visuals,"AnimateDiver",.4f);
            var grip=Read(visuals,"heldFish");
            bool OnFish(string side)
            {
                var glove=((FirstPersonBodyVisuals.SuitSide)Read(visuals,side)).glove;
                var point=model.position+model.rotation*(Vector3)Read(grip,side);
                return Vector3.Distance(glove.position,point)<.15f;
            }
            return model && model.gameObject.activeSelf && Mathf.Abs(model.lossyScale.x*.45f-metres)<.001f &&
                OnFish("right") && OnFish("left")==both;
        }
        Check(Fits(.92f,true),"large catch uses both hands");
        Check(bag.AddFish(fish,.61f,7) && bag.Slots.Count==2 && bag.FishCount==2 &&
            bag.Slots[0].Quantity==1 && bag.Slots[1].Quantity==1 && bag.SelectedIndex==0 && Fits(.92f,true),
            "catching a smaller fish of the same species keeps the selected large one");
        var large=bag.SelectedSlot.HeldCatch;
        bag.ToggleSlot(1);
        Check(Fits(.61f,false),"the smaller fish is independently selectable on one glove");
        bag.ToggleSlot(0);
        Check(visuals.CarriedModel==model && Fits(.92f,true),"reselecting the large fish restores both grips");
        bag.DropOneFish();
        Check(bag.FishCount==1 && bag.SelectedIndex==1 && Fits(.61f,false),"drop removes only the selected specimen");
        Check(bag.RecoverFish(fish,large) && bag.Slots[0].HeldLength==.92f && Fits(.61f,false),
            "recovering a dropped fish reuses a free slot without overwriting its neighbour");
        Check(bag.AddFish(fish,.62f,7),"another specimen fits");
        bag.ToggleSlot(2);
        Check(Fits(.62f,true),"two-hand grip starts at 62 cm");

        var block=new MaterialPropertyBlock();
        Vector4 Skin(string property)
        {
            model.GetComponentInChildren<Renderer>().GetPropertyBlock(block);
            return block.GetVector(property);
        }
        var normal=bag.SelectedSlot.HeldCatch;
        sea.Front=2;
        sea.SetGale(true);
        Call(FindAnyObjectByType<FishSchool>(),"LateUpdate");
        Check(Shader.GetGlobalVector("_StormVeins").sqrMagnitude>0 && Skin("_StormVeins")==Vector4.zero &&
            !bag.SelectedSlot.HeldCatch.gale && bag.SelectedSlot.HeldCatch.SalePrice==normal.SalePrice,
            "ordinary fish stays normal when a storm starts");
        Check(bag.AddFish(fish,.62f,7) && bag.Slots[3].HeldCatch.gale && Fits(.62f,true),
            "equal-sized storm and normal fish have separate slots");
        bag.ToggleSlot(3);
        var storm=bag.SelectedSlot.HeldCatch;
        var colour=(Vector4)sea.FrontColor;
        Check(Skin("_StormVeins")==colour && storm.Portrait(fish)!=normal.Portrait(fish),
            "same-size selection changes the held skin and inventory portrait");
        sea.SetGale(false);
        sea.Front=4;
        Call(FindAnyObjectByType<FishSchool>(),"LateUpdate");
        Check(Shader.GetGlobalVector("_StormVeins")==Vector4.zero && Skin("_StormVeins")==colour &&
            bag.SelectedSlot.HeldCatch.SalePrice==storm.SalePrice,"storm markings and value survive clear skies");
        bag.ToggleSlot(2);
        Check(Skin("_StormVeins")==Vector4.zero,"returning to an identical normal fish clears the effect");
        bag.ToggleSlot(3);
        Check(Skin("_StormVeins")==colour,"re-equipping a storm fish restores its original lightning");

        int credits=0;
        void CountCatch(ItemDefinition _,FishCatch __)=>credits++;
        bag.FishCaught+=CountCatch;
        var net=AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/BelowTheSurface/Items/FishingNet.asset");
        var restored=JsonUtility.FromJson<FishCatch>(JsonUtility.ToJson(storm));
        var oldStack=new InventorySlot(fish,3,new[]{large,normal,restored});
        bag.ApplyNetworkSlots(new[]{new InventorySlot(net,1),oldStack,new InventorySlot(null,0,System.Array.Empty<FishCatch>())},1);
        bag.FishCaught-=CountCatch;
        Check(credits==0 && bag.FishCount==3 && bag.Slots.Count==4 && bag.Slots[0].Item==net &&
            bag.SelectedIndex==1 && bag.SelectedSlot.Quantity==1 && Skin("_StormVeins")==colour &&
            bag.Slots[2].HeldLength==large.length && bag.Slots[3].HeldCatch.SalePrice==normal.SalePrice,
            "split legacy catches without new rewards, moved hotkeys or lost measurements");
        bag.SwapSlots(1,2);
        Check(bag.SelectedIndex==2 && bag.SelectedSlot.HeldCatch.Appearance==storm.Appearance,
            "dragging a catch follows the actual specimen");
        int room=bag.FishCapacity-bag.FishCount;
        Check(bag.AddItem(fish,room+1)==1 && bag.FishCount==bag.FishCapacity && !bag.CanFitFish &&
            System.Linq.Enumerable.All(bag.Slots,s=>s.Catches.Count<=1),"duplicates respect pack capacity");
        Check(bag.RemoveCatch(bag.SelectedSlot,0)==storm.SalePrice && bag.Slots[1].HeldLength==large.length &&
            bag.CanFitFish,"selling a single catch leaves other sizes in place");
        var previousStorm=storm;
        previousStorm.stormTint=0;
        var frozenMoon=normal;
        frozenMoon.iced=frozenMoon.bloodMoon=true;
        bag.ApplyNetworkSlots(new[]{new InventorySlot(fish,1,previousStorm),new InventorySlot(fish,1,frozenMoon),
            new InventorySlot(fish,1,normal)},0);
        model=visuals.CarriedModel;
        Check(Skin("_StormVeins").z==1 && bag.SelectedSlot.HeldCatch.SalePrice==storm.SalePrice,
            "storm fish saved before colour tracking keep lightning and sale value");
        bag.ToggleSlot(1);
        Check(Skin("_PelagicWeather")==new Vector4(1,0,0,1) && model.Find("Rime").gameObject.activeSelf,
            "ice and Blood Moon survive a change to clear weather");
        bag.ToggleSlot(2);
        Check(Skin("_PelagicWeather")==Vector4.zero && !model.Find("Rime").gameObject.activeSelf,
            "another slot of the same species has no leftover weather effects");
        Check(bag.Electrify(3)==3 && bag.Electrify(3)==0 && Skin("_StormVeins").z==1 &&
            !bag.SelectedSlot.HeldCatch.gale && bag.SelectedSlot.HeldCatch.electrified &&
            bag.SelectedSlot.HeldCatch.Portrait(fish)!=normal.Portrait(fish),
            "a direct lightning strike charges once without changing the original weather grade");
        var giant=PelagicCatalog.All[999];
        bag.ApplyNetworkSlots(new[]{new InventorySlot(giant,1,new FishCatch(giant,5.4f,250))},0);
        model=visuals.CarriedModel;
        Check(Fits(5.4f,true),"maximum-size procedural fish retains its scale and both contacts");

        storm.mutation=7;
        storm.scarred=true;
        Check(storm.Appearance>255,"rare markings use the extended appearance field");
        var world=new WorldState {boatRotation=Quaternion.identity,
            dive=new CoopSession.DiveState{pearls=System.Array.Empty<Vector3>()},
            fish=System.Array.Empty<FishSchool.FishPose>(),drops=new[]{new FishSchool.DropPose{id=1,species=fish.ItemId,
                rotation=Quaternion.identity,length=storm.length,appearance=storm.Appearance,swimming=true}},
            divers=new[]{new DiverPose{id=1,heldItem=giant.ItemId,heldLength=bag.SelectedSlot.HeldLength,
                heldAppearance=storm.Appearance,intake=fish.ItemId,intakeLength=.64f,intakeAppearance=FishCatch.IceFlag}}};
        var bytes=SteamWorld.Encode(world);
        var binary=SteamWorld.Decode(bytes,bytes.Length);
        var json=JsonUtility.FromJson<WorldState>(JsonUtility.ToJson(world));
        foreach(var state in new WorldState[]{binary,json})
        {
            Check(state.divers[0].heldLength==5.4f && state.divers[0].intakeLength==.64f,
                "independent held and caught sizes survive replication");
            Check(state.divers[0].heldAppearance==storm.Appearance && state.divers[0].intakeAppearance==FishCatch.IceFlag &&
                state.drops[0].appearance==storm.Appearance,"held, lifted and dropped weather survives replication");
            Check(state.drops[0].swimming,"released swimmer flag survives replication");
            state.divers[0].heldLength=float.NaN;
            Check(!state.HasValidGeometry(),"invalid hand scale rejected");
        }
    }

    // Use the guest's live, unobstructed fish. The depth snapshot is intentionally
    // shallow, so the catch prompt has to win over the five-metre objective.
    static void CheckFishingHints(FishingProfile p, FishSchool school, Transform eye, Transform target)
    {
        var lesson=new FirstDive();
        var bag=p.GetComponent<PlayerInventory>();
        var motor=p.GetComponent<BoatTestPlayer>();
        var vitals=p.GetComponent<PlayerVitals>();
        var rig=p.GetComponent<DiveInteraction>();
        int saved=p.Guide,selected=bag.SelectedIndex;
        float air=vitals.Oxygen,depth=vitals.DepthMeters;
        void Show(FishingProfile.Lesson step,bool wet,float metres,FishSchool visibleSchool)
        {
            p.ReceiveGuide((1<<(int)step)-1);
            motor.SetNetworkState(wet,!wet,0);
            vitals.ApplyNetworkState(air,metres);
            Set(lesson,"scan",0f);
            lesson.Tick(true,p,bag,vitals,visibleSchool,eye,rig.InteractKey,rig.JournalKey);
        }
        string Copy()=>(string)Read(lesson,"copy");
        string Title()=>(string)Read(lesson,"title");
        try
        {
            if(bag.NetEquipped)bag.ToggleSlot(selected);
            Show(FishingProfile.Lesson.Depth,true,3,null);
            Check(Copy().Contains("[Shift]") && Copy().Contains("5 m"),"depth goal when no target is available");
            Show(FishingProfile.Lesson.Depth,true,3,school);
            Check((Transform)Read(lesson,"markerParent")==target && Title()=="Catch this fish!" &&
                Copy().Contains("[2]") && Copy().Contains("[E]") && !Copy().Contains("5 m") &&
                !((string)Read(lesson,"progress")).Contains("5 m"),"marked fish takes priority over depth");
            bag.SwapSlots(1,2);
            Show(FishingProfile.Lesson.Depth,true,3,school);
            Check(Copy().Contains("[3]") && !Copy().Contains("[2]"),"lesson follows a moved net");
            bag.SwapSlots(2,1);
            bag.ToggleSlot(1);
            Show(FishingProfile.Lesson.Fish,true,3,school);
            Check(bag.NetEquipped && !Copy().Contains("[2]") && Copy().Contains("[E]"),"skip equipment hint once ready");
            Check(bag.FishCount+p.CargoCount==0,"recovery starts empty");
            Show(FishingProfile.Lesson.Sell,false,0,school);
            Check(Title()=="Catch another fish" && Copy().Contains("jump") && Read(lesson,"mark")==null,
                "empty deck sends player fishing instead of to market");
            Show(FishingProfile.Lesson.Sell,true,0,school);
            Check(Title()=="Catch another fish" && Copy().Contains("[Shift]") && !Copy().Contains("jump"),
                "empty swimmer can dive from the surface");
            Show(FishingProfile.Lesson.Sell,true,3,school);
            Check(Title()=="Catch another fish" && Copy().Contains("[E]") && !Copy().Contains("[Shift]") &&
                (Transform)Read(lesson,"markerParent")==target,"empty diver can aim immediately");
        }
        finally
        {
            if(bag.SelectedIndex!=selected)bag.ToggleSlot(selected<0?bag.SelectedIndex:selected);
            p.ReceiveGuide(saved);
            motor.SetNetworkState(true,false,0);
            vitals.ApplyNetworkState(air,depth);
            lesson.Dispose();
        }
    }

    static void Exercise()
    {
        var session=FindAnyObjectByType<CoopSession>();
        var owner=FindAnyObjectByType<BoatTestPlayer>().GetComponent<FishingProfile>();
        var fish=AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/BelowTheSurface/Items/Goldfin.asset");
        var other=AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/BelowTheSurface/Items/EmberPerch.asset");
        Check(fish && other && owner.Boat,"scene assets");
        var school=FindAnyObjectByType<FishSchool>();
        int shallow=0,heavy=0,heavyIndex=-1,index=-1;
        foreach(var f in (IEnumerable)Read(school,"school"))
        {
            index++;
            if(!(Read(f,"body") is Transform body) || !body.gameObject.activeInHierarchy) continue;
            float d=WaterHeightSampler.Sample(body.position).height-body.position.y;
            if(d<5) shallow++;

            if(school.BroadbackAt(index)) { heavy++; if (heavyIndex<0 && school.SpeciesAt(index).SpeciesNumber==0) heavyIndex=index; }
        }
        Check(shallow>0 && heavyIndex>=0,$"visible shallows {shallow} and heavy {heavy}");
        Check(!FishCatch.Broadback(.61f,9) && !FishCatch.Broadback(.68f,5.9f) &&
            FishCatch.Broadback(.62f,6) && !FishCatch.Broadback(.7f,15),"size and depth boundaries");
        foreach(int size in new[]{8,3})
        {
            var rng=new System.Random(314159);
            int[] last=null;
            var distinct=new System.Collections.Generic.HashSet<string>();
            for(int round=0;round<1000;round++)
            {
                var deck=FishingProfile.ShuffleOrders(rng,size,last);
                int seen=0;
                for(int k=0;k<size;k++)
                {
                    int prior=k>0?deck[k-1]:last==null?-1:last[size-1];
                    if(deck[k]==prior || size==8 && prior>=0 && deck[k]%2==prior%2)
                        throw new System.Exception("back-to-back assignment");
                    seen|=1<<deck[k];
                }
                if(seen!=(1<<size)-1 || last!=null && last[0]==deck[0])
                    throw new System.Exception("incomplete or repeated shuffle");
                distinct.Add(string.Join(",",deck));
                last=deck;
            }
            Check(distinct.Count>=(size==8?100:6),$"{size} orders: 1000 complete shuffles, no consecutive repeats");
        }
        // Pin known assignments for the individual objective and reward tests.
        void Fixture(FishingProfile p)
        {
            var e=p.Expedition;
            e.regularDeck=new[]{0,1,2,3,4,5,6,7};
            e.weatherDeck=new[]{0,1,2};
            e.regularIndex=e.weatherIndex=e.weatherOrder=0;
            p.SetExpedition(e);
        }
        void FirstSale(FishingProfile p)
        {
            Fixture(p);
            // Isolate base and weather payouts from the ten-minute buyer rotation.
            p.FixedMarket=true;
            var bag=p.GetComponent<PlayerInventory>();
            Move(p,true);
            Check(bag.AddFish(fish,.4f,3),"first catch");
            Call(p,"TrackDive");
            Check(!p.Unseen(FishingProfile.Lesson.Depth),"shallow catch completes descent");
            Move(p,false);
            Check(p.Sell()>0 && !p.ShowOrders,"orders hidden during tutorial");
            p.GuideRequest(FishingProfile.Lesson.Skip);
            Check(p.ShowOrders && p.Run==Stage.Open && !p.WeatherUnlocked,"first quest always regular");
        }
        string key="reef."+System.Guid.NewGuid().ToString("N");
        owner.Load(key);
        FirstSale(owner);
        var guest=(FishingProfile)Read(Call(session,"SpawnDiver",1,true),"<Profile>k__BackingField");
        guest.Load(key+".guest");
        Check(guest.Run==Stage.None && owner.Run==Stage.Open,"separate crew progress");
        FirstSale(guest);
        var a=owner.GetComponent<PlayerInventory>();
        var b=guest.GetComponent<PlayerInventory>();
        long start=owner.Balance;
        long visitorStart=guest.Balance;
        void Ledger(string point)
        {
            Debug.Log($"REEF LEDGER {point} {owner.Balance-start} {guest.Balance-visitorStart} "+
                      $"{a.FishCount} {b.FishCount} {owner.Expedition.voyages} {guest.Expedition.voyages}");
        }
        Ledger("start");
        Move(owner,true);
        a.AddFish(fish,.44f,3);
        Check(owner.Run==Stage.One && owner.RunTask=="Catch two fish","one catch advances simple Reef run");
        a.AddFish(fish,.42f,4);
        Check(owner.Run==Stage.Pair && owner.RunCash==25 && owner.RunMarks==2,"two of the same fish complete Reef run");
        Ledger("pair");
        var simpleCard=new FirstDive();
        Call(simpleCard,"ReefCard",owner,.1f);
        Check(Read(simpleCard,"weatherCopy")==null,"first quest has no bonus card");
        Check(((string)Read(simpleCard,"copy")).StartsWith("Go back to your boat."),"clear return instruction");
        Move(guest,true);
        var interaction=guest.GetComponent<DiveInteraction>();
        var eye=(Transform)Read(interaction,"eye");
        // A spawned broadback can be behind reef geometry. Establish a clear shot
        // before filling the vacuum, since the full prompt bypasses targeting.
        var liveSchool=(IList)Read(school,"school");
        Transform mark=null;
        int firstHeavy=heavyIndex;
        heavyIndex=-1;
        for(int n=firstHeavy;n<liveSchool.Count;n++)
        {
            mark=(Transform)Read(liveSchool[n],"body");
            if(!mark || !mark.gameObject.activeInHierarchy || school.SpeciesAt(n).SpeciesNumber!=0 || !school.BroadbackAt(n)) continue;
            guest.transform.position += mark.position + Vector3.up*1.4f - eye.position;
            eye.LookAt(mark);
            if(school.FindTarget(eye,2.2f,.9f,guest)!=n) continue;
            heavyIndex=n;
            break;
        }
        Check(heavyIndex>=0,"guest can target a live heavy fish through clear water");
        CheckFishingHints(guest,school,eye,mark);
        var big=school.SpeciesAt(heavyIndex);
        if(!b.NetEquipped)
            for(int n=0;n<b.Slots.Count;n++) if(b.Slots[n].Item?.IsNet==true){b.ToggleSlot(n);break;}
        Check(b.NetEquipped && guest.GetComponent<PlayerVitals>().HeadUnderwater,"guest net ready");
        var heldCount=guest.Cargo.legacyCount;
        int netKey=b.SelectedIndex;
        bool ownedVacuum=guest.HasVacuum, hadVacuum=guest.VacuumTaken;
        guest.SetGear(guest.TankLevel,true);
        guest.VacuumTaken=true;
        b.ToggleSlot(netKey);
        guest.Cargo.legacyCount=guest.VacuumLimit;
        var promptText=(UnityEngine.UI.Text)Read(interaction,"prompt");
        Call(interaction,"LateUpdate");
        var promptPanel=promptText.transform.parent.gameObject;
        Check(guest.UsingVacuum && promptPanel.activeSelf && promptText.text=="Vacuum full" && interaction.AimedTarget==0,
            "vacuum capacity takes priority over the hold action");
        guest.Cargo.legacyCount=heldCount;
        Call(interaction,"LateUpdate");
        Check(guest.VacuumCount<guest.VacuumLimit && promptPanel.activeSelf && interaction.AimedTarget==heavyIndex+1 &&
            promptText.text.Contains("Vacuum ") && promptText.text.Contains("Hold "),
            $"vacuum prompt returns after emptying, visible={promptPanel.activeSelf} target={interaction.AimedTarget} count={guest.VacuumCount} text={promptText.text}");
        b.ToggleSlot(netKey);
        guest.VacuumTaken=hadVacuum;
        guest.SetGear(guest.TankLevel,ownedVacuum);
        // Exercise a two-scoop fish at the same unobstructed point, then put
        // the real specimen back for the network and payout assertions below.
        int previous=heavyIndex;
        Check(school.GuideFish(eye,guest,ref previous)==mark,"guide keeps a clear target through a small aim change");
        var resistant=Instantiate(big);
        resistant.SetSpecies(PelagicCatalog.Edition+PelagicCatalog.PerBand+18,big.Rarity,1);
        var sample=liveSchool[heavyIndex];
        float delay=(float)Read(interaction,"nextCatch");
        int motion=interaction.ActionSequence,carried=b.FishCount;
        Set(sample,"species",resistant);
        try
        {
            Check(school.GuideFish(eye,guest,ref previous)!=mark,"starter marker releases a resistant target");
            var strike=(string)Call(interaction,"TakeFish",heavyIndex);
            Check(strike!=null && strike.Contains("again") && interaction.ActionSequence==motion+1 &&
                interaction.LastMotion==DiveInteraction.Motion.Scoop && !interaction.Intake && b.FishCount==carried,
                "first scoop animates without claiming the fish");
            interaction.ReceiveFeedback(strike);
            interaction.ReceiveFeedback((string)Call(interaction,"TakeFish",heavyIndex));
            Check((string)Read(interaction,"feedback")==strike && interaction.ActionSequence==motion+1 &&
                b.FishCount==carried,"recovery press keeps the second scoop cue and cannot double-catch");
        }
        finally
        {
            Set(sample,"species",big);
            Set(sample,"dazed",0f);
            Set(interaction,"nextCatch",delay);
            Destroy(resistant);
        }
        var result=interaction.ExecuteNetworkAction(false,false,heavyIndex+1,school.TargetSpecies(heavyIndex));
        Check(result!=null && result.Contains("Heavy"),"server validates aim and nets live heavy: "+result);
        Check(!school.Catch(heavyIndex,a),"second diver cannot double catch");
        Check(guest.Run==Stage.One && guest.CatchDrag>0 && owner.Run==Stage.Pair,"heavy fish counts once and keeps drag");
        var state=JsonUtility.FromJson<CoopState>(JsonUtility.ToJson(new CoopState{type="guide",reefRun=guest.Run}));
        Check(state.reefRun==Stage.One,"private guide serialization");
        var slot=System.Linq.Enumerable.First(b.Slots,s=>s.Item==big);
        var specimen=slot.Catches[0];
        Check(interaction.Intake==big && interaction.IntakeLength==specimen.length,
            "net lift uses the size of the actual catch regardless of rarity");
        b.RemoveOne(slot);
        Check(guest.Run==Stage.Open && guest.CatchDrag==0,"drop releases weight and eligibility");
        a.RecoverFish(big,specimen);
        Check(owner.Run==Stage.Pair,"no borrowed credit");
        b.AddFish(other,.62f,9);
        Check(guest.Run==Stage.One,"one heavy fish does not skip second catch");
        b.AddFish(fish,.44f,3);
        long guestStart=guest.Balance;
        guest.GetComponent<BoatTestPlayer>().Carried=true;
        Move(guest,false);
        Check(guest.Balance==guestStart,"carried diver waits for handoff");
        Ledger("carried");
        guest.GetComponent<BoatTestPlayer>().Carried=false;
        Move(guest,false);
        Move(guest,false);
        Check(guest.Balance==guestStart+25 && guest.Run==Stage.Open && guest.Expedition.voyages==1 && b.FishCount==2,"mixed pair pays once, keeps both fish");
        Check(owner.Balance==start,"guest payout isolated");
        Ledger("guest");
        Move(owner,false);
        Check(owner.Balance==start+25 && owner.Run==Stage.Open && owner.Expedition.voyages==1,"pair payout");
        Ledger("owner");
        owner.GuideRequest(FishingProfile.Lesson.Restart);
        owner.Load(key);
        Check(owner.Run==Stage.Open && owner.Expedition.voyages==1 && owner.Balance==start+25,"restart and reload preserve award");
        guest.Load(key+".guest");
        Check(guest.Run==Stage.Open && guest.Expedition.voyages==1 && guest.Balance==guestStart+25,"guest rejoin preserves award");
        Ledger("reload");
        guest.Load(key+".retry");
        foreach (var lesson in new[]{FishingProfile.Lesson.Walk,FishingProfile.Lesson.Anchor,FishingProfile.Lesson.Rope,
            FishingProfile.Lesson.Swim,FishingProfile.Lesson.Depth,FishingProfile.Lesson.Fish,FishingProfile.Lesson.Board,
            FishingProfile.Lesson.Sell,FishingProfile.Lesson.Gear,FishingProfile.Lesson.Journal}) guest.LessonDone(lesson);
        Check(!guest.Learning && guest.ShowOrders && !guest.WeatherUnlocked,"tutorial completion starts regular orders");
        guest.Load(key+".skip");
        var shuffled=guest.Expedition;
        guest.GuideRequest(FishingProfile.Lesson.Skip);
        guest.Load(key+".skip");
        Check(guest.Contract==shuffled.regularDeck[0] &&
            System.Linq.Enumerable.SequenceEqual(shuffled.regularDeck,guest.Expedition.regularDeck) &&
            System.Linq.Enumerable.SequenceEqual(shuffled.weatherDeck,guest.Expedition.weatherDeck),"saved randomized orders survive rejoin");
        Fixture(guest);
        guest.GuideRequest(FishingProfile.Lesson.Skip);
        Check(guest.ShowOrders && guest.Run==Stage.Open && !guest.WeatherUnlocked,"skip without a sale starts regular quests");
        Move(guest,true);
        b.AddFish(other,.65f,7);
        Check(guest.Run==Stage.One,"fresh challenge");
        Call(guest,"ResetReefPack");
        Call(guest,"WeighPack");
        Check(guest.Run==Stage.Open,"lost dive clears catch eligibility");
        owner.GuideRequest(FishingProfile.Lesson.Skip);
        var sea=OceanRenderer.Active;
        sea.ClimateOverrides=66;
        sea.SetGale(false);
        Move(owner,false);
        owner.Sell();
        Check(owner.Expedition.stormSales==0 && owner.Expedition.moonSales==0,"calm sale excluded");
        Check(owner.WeatherUnlocked && owner.WeatherOrder.StartsWith("Wait for a storm"),"storm order before weather");
        var card=new FirstDive();
        Call(card,"ReefCard",owner,.1f);
        Check(((string)Read(card,"copy")).StartsWith("Dive to 3 m or deeper") && !((string)Read(card,"copy")).Contains("Wait for") &&
              (string)Read(card,"weatherCopy")==owner.WeatherOrder,"main quest and waiting weather bonus use separate cards");
        var previousSuit=owner.Suit.id;
        owner.EquipSuit(owner.Catalog.suits[1].id);
        owner.GuideRequest(FishingProfile.Lesson.HuntOn);
        Check(owner.TrackingHunt && !owner.ShowOrders,"Megalodon loot tracking hides ordinary and weather quests");
        owner.GuideRequest(FishingProfile.Lesson.HuntOff);
        Check(owner.ShowOrders && owner.WeatherOrder.StartsWith("Wait for a storm"),"stopping tracking restores waiting order");
        owner.EquipSuit(previousSuit);
        Move(owner,true);
        for(int j=0;j<3;j++) a.AddFish(fish,.4f,2);
        Check(owner.OrderStep=="Swim straight ahead for 12 m" && owner.RunProgress=="0/12 m","swim instruction follows dive");
        Check(owner.RunCount==0 && owner.Contract==1,"fish alone cannot complete crossing");
        owner.transform.position+=Vector3.right*13;
        Call(owner,"TrackDive");
        Check(owner.RunReady && owner.RunCount==12 && owner.RunCash==35,"crossing measured horizontally");
        Move(owner,false);
        var m=owner.GetComponent<BoatTestPlayer>();
        m.SetNetworkState(false,false,0);
        Check(owner.DeckDisplay && !owner.OnDeck,"airborne deck HUD remains visible");
        Move(owner,false);
        sea.SetGale(true);
        owner.Sell();
        Check(owner.Expedition.stormSales==3 && owner.Expedition.moonSales==0,"only storm sales");
        Check(owner.WeatherOrder.Contains("Sell 2 fish"),"storm shows fish still needed");
        Call(card,"ReefCard",owner,.1f);
        Check((string)Read(card,"weatherCopy")==owner.WeatherOrder && !((string)Read(card,"copy")).Contains("Sell 2 fish"),
            "storm progress stays on bonus card");
        sea.SetGale(false);
        sea.ClimateOverrides=36;
        Check(OceanRenderer.BloodMoon && OceanRenderer.Snowing,"moon and snow active");
        Move(owner,true);
        int marks=owner.Expedition.marks;
        for(int j=0;j<4;j++) a.AddFish(other,.64f,7);
        Check(owner.Expedition.iceFish==0 && owner.Expedition.marks==marks,"snow cannot replace the assigned storm order");
        var stack=System.Linq.Enumerable.First(a.Slots,x=>x.Item==other);
        Check(stack.Catches[0].iced,"ice persists in pack");
        Move(owner,false);
        marks=owner.Expedition.marks;
        var frozen=stack.Catches[0];
        var plain=frozen;
        plain.iced=false;
        int quote=(plain.price*3+1)/2;
        Check(plain.SalePrice==plain.price && frozen.SalePrice==quote,"ice premium over equivalent normal fish");
        var iceSlot=new InventorySlot(other,1,frozen);
        var regular=plain;
        regular.bloodMoon=false;
        Check(iceSlot.Add(1,regular)==1 && iceSlot.Quantity==1,"single fish slot refuses a second catch");
        var cell=typeof(InventoryHUD).GetNestedType("Slot",BindingFlags.NonPublic)
            .GetConstructors(Flags)[0].Invoke(new object[]{new UnityEngine.UIElements.VisualElement(),0,false});
        Call(cell,"Draw",iceSlot,false,1,owner);
        var portrait=((UnityEngine.UIElements.Image)Read(cell,"icon")).sprite;
        Check(portrait && portrait!=other.Icon && portrait==frozen.Portrait(other) &&
            ((UnityEngine.UIElements.Label)Read(cell,"detail")).text.Contains("Ice Blood Moon") &&
            ((UnityEngine.UIElements.Label)Read(cell,"stack")).text=="64 cm","individual frozen portrait, grade and length");
        var oldTarget=RenderTexture.active;
        var preview=RenderTexture.GetTemporary(128,128,0);
        var pixels=new Texture2D(128,128,TextureFormat.RGBA32,false);
        sea.ClimateOverrides=66;
        sea.SetGale(true);
        var stormFish=new FishCatch(fish,.5f,5);
        sea.ClimateOverrides=34;
        var doubleFish=new FishCatch(fish,.5f,5);
        sea.SetGale(false);
        var moonFish=new FishCatch(fish,.5f,5);
        sea.ClimateOverrides=36;
        int raw=fish.Price(.5f,5);
        foreach(var eventCatch in new[]{stormFish,moonFish,doubleFish})
        {
            int rate=eventCatch.gale ? (eventCatch.bloodMoon ? 240 : 175) : 185;
            Check(eventCatch.SalePrice==(raw*rate+99)/100 && eventCatch.MarketGrade(fish).Contains("+"+(rate-100)+"%"),
                eventCatch.WeatherName+" premium matches capture");
            Call(cell,"Draw",new InventorySlot(fish,1,eventCatch),false,1,owner);
            Check(((UnityEngine.UIElements.Image)Read(cell,"icon")).sprite==eventCatch.Portrait(fish)
                && eventCatch.Portrait(fish)!=fish.Icon,"inventory "+eventCatch.WeatherName);
        }
        foreach (var art in new[]{portrait,stormFish.Portrait(fish),moonFish.Portrait(fish),doubleFish.Portrait(fish)})
        {
            Graphics.Blit(art.texture,preview);
            RenderTexture.active=preview;
            pixels.ReadPixels(new Rect(0,0,128,128),0,0);
            System.IO.File.WriteAllBytes(art.texture.name+".png",pixels.EncodeToPNG());
        }
        RenderTexture.active=oldTarget;
        RenderTexture.ReleaseTemporary(preview);
        Destroy(pixels);
        Call(cell,"Draw",new InventorySlot(other,1,regular),false,1,owner);
        Check(((UnityEngine.UIElements.Image)Read(cell,"icon")).sprite==other.Icon,"ordinary specimen keeps its own portrait");
        var market=owner.GetComponent<FishingHUD>();
        market.Show(true);
        Call(market,"RefreshMarket");
        var listing=((System.Array)Read(market,"listings")).GetValue(0);
        Check(((UnityEngine.UIElements.Image)Read(listing,"icon")).sprite==portrait &&
            ((UnityEngine.UIElements.Label)Read(listing,"price")).text==$"${quote:N0}" &&
            ((UnityEngine.UIElements.Label)Read(listing,"detail")).text.Contains("+177.5%"),"market shows ice, premium and exact quote");
        market.Close();
        var cash=owner.Balance;
        Check(owner.Sell(stack,0)==quote && owner.Balance==cash+quote,"single ice sale matches quote");
        Check(owner.Expedition.moonSales==0,"unassigned moon sale excluded");
        Check(owner.Sell()==quote*3,"bulk ice sale pays premium once");
        Check(owner.Expedition.marks==marks && owner.Expedition.moonSales==0 && owner.Expedition.stormSales==3,"storm progress retained in other events");
        sea.ClimateOverrides=66;
        Check(!OceanRenderer.Snowing,"thaw");
        int capacity=a.FishCapacity;
        m.transform.position=owner.StationPoint(FishingProfile.Station.Gear);
        Check(owner.CargoAction("liftHarness",0) && a.FishCapacity==capacity+2,"harness capacity");
        Check(!owner.CargoAction("liftHarness",0),"stale purchase refused");
        owner.Load(key);
        Check(owner.Expedition.harness==1 && owner.Expedition.stormSales==3,"upgrade and counters persist");
        Move(owner,true);
        a.AddFish(other,.64f,7);
        Check(Mathf.Abs(owner.CatchDrag-(.64f*.09f+.04f)*.8f)<.001f,"harness reduces drag");
        Move(owner,false);
        owner.Sell();
        Check(owner.Contract==3 && owner.RunCount==0,"unrelated catch cannot complete wreck search");
        Move(owner,true);
        Call(owner,"FieldFind",3,2f);
        Check(!owner.RunReady,"shallow recovery excluded");
        Call(owner,"FieldFind",3,5f);
        Check(owner.RunReady,"recovery completes wreck search");
        Move(owner,false);
        Check(owner.Contract==4 && owner.RunTask=="Catch 2 fish marked BIG","simple big fish goal");
        Move(owner,true);
        Check(school.BigQuestTarget(heavyIndex,owner),"live qualifying fish gets BIG marker");
        Check(a.AddFish(other,.44f,4) && owner.RunCount==0,"small fish excluded");
        a.RemoveOne(System.Linq.Enumerable.First(a.Slots,x=>x.Item==other));
        Check(a.AddFish(other,.53f,4) && owner.RunCount==1,"first BIG catch advances once");
        Check(owner.CountsAsBig(.45f,3) && a.AddFish(fish,.45f,3),"exact cutoff accepted");
        Check(owner.RunReady && !school.BigQuestTarget(heavyIndex,owner),"BIG marker clears on second catch");
        Move(owner,false);
        Check(owner.Contract==5 && owner.RunCount==0,"length order banks once");
        sea.SetGale(true);
        marks=owner.Expedition.marks;
        owner.Sell();
        Check(owner.Expedition.marks==marks+4 && owner.Expedition.stormSales==0,"storm counter resumes and pays");
        sea.SetGale(false);
        Move(owner,true);
        Call(owner,"TrackDive");
        Check(owner.RunCount==1 && !owner.RunReady,"single dive cannot double count");
        Check(owner.OrderStep=="Swim back up to the surface","surface cue between dives");
        Move(owner,false);
        Move(owner,true);
        Move(owner,false);
        Check(owner.Contract==6,"two dives separated by surfacing");
        Move(owner,true);
        for(int n=0;n<4;n++) a.AddFish(fish,.43f,3);
        Move(owner,false);
        Check(owner.Contract==7 && owner.Expedition.voyages==7,"field research follows full haul");
        Check(owner.WeatherOrder.StartsWith("Wait for a Blood Moon"),"moon assigned before event");
        sea.ClimateOverrides=34;
        marks=owner.Expedition.marks;
        owner.Sell();
        Check(owner.Expedition.marks==marks+5,"moon order pays once");
        marks=owner.Expedition.marks;
        Check(owner.WeatherOrder.StartsWith("Wait for snow") && owner.Expedition.weatherOrder==2,"moon completed and snow assigned");
        sea.ClimateOverrides=68;
        Move(owner,true);
        for(int n=0;n<3;n++) a.AddFish(other,.43f,3);
        Check(owner.Expedition.marks==marks+3 && owner.Expedition.weatherOrder!=2 && owner.Expedition.weatherIndex==0,"snow reward then fresh weather shuffle");
        Check(owner.Harvest(key+".plant",false) && owner.RunReady,"fresh plant completes field research");
        Move(owner,false);
        Check(owner.Contract!=7 && owner.Expedition.regularIndex==0 && owner.Expedition.voyages==8,"regular shuffle avoids boundary repeat");
        Check(FishingProfile.BandFor(300,11)==0 && FishingProfile.BandFor(10,300)==0 &&
            FishingProfile.BandFor(53,120)==3 && FishingProfile.BandFor(300,300)==6,"depth capped by suit and shelf");
        marks=owner.Expedition.marks;
        for(int n=0;n<30;n++) Call(owner,"CountCatch",false);
        Check(owner.Expedition.marks==marks+1,"ordinary fishing earns one mark per 30");
        var wire=JsonUtility.FromJson<CoopState>(JsonUtility.ToJson(new CoopState{expedition=owner.Expedition}));
        Check(wire.expedition.regularDeck[wire.expedition.regularIndex]==owner.Contract && wire.expedition.weatherOrder==owner.Expedition.weatherOrder && wire.expedition.voyages==8 && wire.expedition.harness==1 && wire.expedition.marks==owner.Expedition.marks,
            "owner ledger replicated");
        // Simulate a separate high-tier player's replicated order and depth readings.
        Move(guest,false);
        guest.Sell();
        Check(b.FishCount==0,"clear previous guest catches before depth tests");
        var ledger=guest.Expedition;
        guest.EquipSuit(guest.Catalog.suits[5].id);
        var diverVitals=guest.GetComponent<PlayerVitals>();
        void DeepOrder(int order,int band,float depth)
        {
            ledger.voyages=order;
            ledger.regularIndex=order;
            guest.SetExpedition(ledger);
            Call(guest,"ResetReefPack");
            Move(guest,true);
            var guide=JsonUtility.FromJson<CoopState>(JsonUtility.ToJson(new CoopState{
                type="guide",reefBand=band,reefRun=Stage.Open,reefCount=0}));
            guest.ReceiveReef(guide.reefRun,guide.reefCount,guide.reefBand,guide.reefStep);
            diverVitals.ApplyNetworkState(80,depth);
        }
        DeepOrder(2,0,5);
        Check(guest.RunTask=="Catch 2 fish at 5 m or deeper","first depth quest describes a minimum");
        b.AddFish(fish,.42f,4.99f);
        Check(guest.RunCount==0,"fish above 5 m excluded");
        b.AddFish(fish,.42f,5);
        Check(guest.RunCount==1,"fish at 5 m counts");
        b.AddFish(fish,.42f,9);
        Check(guest.RunReady,"fish deeper than 5 m counts");
        b.RemoveCatch(null,0);
        DeepOrder(4,3,51);
        Check(guest.RunTask=="Catch 3 fish marked BIG at 50 m or deeper","both fish size and minimum depth shown");
        Check(!guest.CountsAsBig(.54f,49) && !guest.CountsAsBig(.53f,51) && guest.CountsAsBig(.54f,50),
            "deep BIG label checks size and depth together");
        DeepOrder(2,3,51);
        b.AddFish(fish,.7f,7);
        Check(guest.RunCount==0 && guest.RunGoal==3,"deep fishing excludes shallow catches");
        for(int j=0;j<3;j++) Check(b.AddFish(other,.72f,51),"deep specimen accepted");
        Check(guest.RunReady && guest.RunCash==130 && guest.RunMarks==5,"50 m survey quote and qualifying fish");
        var beforeDeep=guest.Balance;
        int originalMarks=guest.Expedition.marks;
        Move(guest,false);
        Move(guest,false);
        Check(guest.Balance==beforeDeep+130 && guest.Expedition.marks==originalMarks+5,"deep reward paid once on deck");
        DeepOrder(3,2,26);
        for(int j=0;j<8;j++) Call(guest,"TrackFieldWork",.25f);
        Check(guest.RunCount==2,"continuous depth hold counts seconds");
        diverVitals.ApplyNetworkState(80,28);
        Call(guest,"TrackFieldWork",.25f);
        Check(guest.RunCount==0,"leaving target range resets hold");
        diverVitals.ApplyNetworkState(80,26);
        for(int j=0;j<28;j++) Call(guest,"TrackFieldWork",.25f);
        Check(guest.RunReady,"depth hold works without an unlooted site");
        DeepOrder(5,1,13);
        guest.FieldPing();
        guest.FieldPing();
        Check(guest.RunCount==1,"stationary sonar spam ignored");
        Check(guest.OrderStep.Contains("8 m"),"move cue after sonar");
        guest.transform.position+=Vector3.right*9;
        Check(guest.OrderStep.Contains("[Z]"),"sonar cue after moving");
        guest.FieldPing();
        Check(guest.RunReady,"two separate sounding positions");
        DeepOrder(7,6,241);
        Check(guest.RunGoal==12 && guest.RunCash==335 && guest.RunMarks==8,"240 m research scales difficulty and reward");
        for(int j=0;j<48;j++) Call(guest,"TrackFieldWork",.25f);
        Check(guest.RunReady,"stationary research alternative");
        sea.ClimateOverrides=4;
        Call(school,"LateUpdate");
        int iceCount=0;
        foreach(var f in (IEnumerable)Read(school,"school"))
            if(Read(f,"ice") is GameObject ice && ice.activeInHierarchy)iceCount++;
        Check(iceCount>0,"snow dresses the live school");
        sea.ClimateOverrides=66;
        Call(school,"LateUpdate");
        foreach(var f in (IEnumerable)Read(school,"school"))
            if(Read(f,"ice") is GameObject ice && ice.activeInHierarchy)throw new System.Exception("thaw left ice active");
        Check(true,"school thaws");
        sea.ClimateOverrides=4;
        Check(mark!=null && Resources.Load<Shader>("ReefIce").isSupported,"ice shader available");
        var env=FindAnyObjectByType<UnderwaterEnvironment>();
        var weatherEye=(Transform)Read(env,"viewer");
        var originalEye=weatherEye.position;
        weatherEye.position=owner.Boat.transform.position+Vector3.down*6;
        sea.ClimateOverrides=66;
        Call(env,"LateUpdate");
        Color normalFog=RenderSettings.fogColor;
        float normalDensity=RenderSettings.fogDensity;
        sea.ClimateOverrides=68;
        Call(env,"LateUpdate");
        Check(RenderSettings.fogColor.b>normalFog.b && Mathf.Approximately(normalDensity,RenderSettings.fogDensity),
            "snow cools water without extra fog density");
        sea.ClimateOverrides=66;
        Call(env,"LateUpdate");
        Check(RenderSettings.fogColor==normalFog,"thaw restores water palette");
        weatherEye.position=owner.Boat.transform.position+Vector3.up*4;
        Call(env,"LateUpdate");
        var weatherSun=(Light)Read(env,"sun");
        float clearSun=weatherSun.intensity;
        Check(Shader.GetGlobalFloat("_BTS_SnowCloud")==0,"summer sky is clear of snow clouds");
        sea.ClimateOverrides=68;
        Call(env,"LateUpdate");
        Check(Shader.GetGlobalFloat("_BTS_SnowCloud")==1 && weatherSun.intensity<clearSun*.6f,
            "snow clouds soften direct light at the surface");
        bool preceding=false,following=false,inSnow=false,covered=true;
        for(int tick=0;tick<4000;tick++)
        {
            var climate=new PelagicClimate(17,tick,0,900);
            if(climate.winter>.01f)
            {
                inSnow=true;
                covered &= climate.snowCloud==1;
            }
            else if(climate.snowCloud>0 && climate.snowCloud<1)
            {
                if(inSnow)following=true;
                else preceding=true;
            }
        }
        Check(preceding && inSnow && covered && following,"clouds roll in before natural snowfall and clear after it");
        weatherEye.position=originalEye;
        sea.ClimateOverrides=4;
        Call(sea,"LateUpdate");
        Check(Resources.Load<Shader>("DeckGlaze").isSupported,"deck fitting shader available");
        sea.UpdateBoatWeather(0,0,60);
        sea.UpdateBoatWeather(1,0,3);
        Check(sea.RailIce==0,"light snowfall leaves rails free of ice");
        Check(sea.DeckWeather.x>0 && sea.DeckWeather.x<.5f && sea.DeckWeather.z==0,
            "snow builds up gradually without rain splashes");
        sea.UpdateBoatWeather(1,0,15);
        Check(sea.RailIce==1,"heavy snow freezes rails");
        Check(Resources.Load<Shader>("RailIce").isSupported,"rail ice shader available");
        for(int tier=1;tier<=BelowTheSurface.Boats.BoatPrefab.HullCount;tier++)
        {
            var ice=BelowTheSurface.Boats.BoatPrefab.FreezeRails(tier);
            Check(ice.vertexCount>100 && ice.bounds.min.x<-.5f && ice.bounds.max.x>.5f &&
                ice.bounds.min.z< -1 && ice.bounds.max.z>1,"ice along both rails on tier "+tier);
            Destroy(ice);
        }
        Check(sea.DeckWeather.x==1 && sea.DeckWeather.w==sea.Settings.waterLevel,
            "full snow cover uses the current sea level");
        sea.UpdateBoatWeather(0,1,5);
        Check(sea.RailIce==0,"rain melts rail ice");
        Check(sea.DeckWeather.x==0 && sea.DeckWeather.y==1 && sea.DeckWeather.z==1,
            "rain washes away snow and soaks the hull");
        sea.UpdateBoatWeather(0,0,2);
        Check(sea.DeckWeather.y>0 && sea.DeckWeather.y<1 && sea.DeckWeather.z==0,
            "splashes stop before the boat dries");
        sea.UpdateBoatWeather(0,0,30);
        Check(sea.DeckWeather.y==0,"dry boat clears wet finish");
        Check(!System.Array.Exists(Resources.FindObjectsOfTypeAll<Mesh>(), mesh=>mesh.name=="Broken blue ice"),
            "snow creates no ice chunks around hulls");
        Check(!GameObject.Find("Winter archipelago") && !GameObject.Find("Winter floe"),"winter surface stays open");
        var openWater=owner.Boat.transform.position+Vector3.right*14;
        openWater.y=sea.Settings.waterLevel+1.3f;
        m.RestoreMotion(openWater,Vector3.zero,0,10,10,null);
        m.SetNetworkState(false,false,0);
        for(int tick=0;tick<50;tick++) m.StepNetworkInput(Vector2.zero,-1,0,0,false,.02f);
        Check(m.IsSwimming && m.transform.position.y<sea.Settings.waterLevel-.6f,"dive through snowy water");
        RenderIce(fish,0);
        RenderIce(PelagicCatalog.All[1],1);
        CheckFishGrip(a,fish);
        var diver=Read(session,"local");
        Check((bool)Call(session,"InitGrounds"),"guardian sites ready");
        var sites=(LegendGrounds[])Read(session,"grounds");
        for(int i=0;i<sites.Length;i++)
        {
            var high=sites[i].center;
            high.y=sea.Settings.waterLevel-1.6f;
            Set(diver,"zone",i);
            Set(diver,"suspicion",1f);
            Check((int)Call(session,"HuntZone",diver,high)==i &&
                (int)Call(session,"HuntZone",diver,high+Vector3.right*38)!=i,
                "upward pursuit stays within the lateral territory of "+sites[i].hunt.name);
            Set(diver,"suspicion",0f);
            if(i==0 || high.y-sites[i].center.y>36)
                Check((int)Call(session,"HuntZone",diver,high)!=i,"no new detection from far above "+sites[i].hunt.name);
        }
        CheckFloatingSupplies(session,owner);
        CheckRelease(owner,fish);
    }

    static void CheckRelease(FishingProfile profile,ItemDefinition fish)
    {
        var school=FindAnyObjectByType<FishSchool>();
        var bag=profile.GetComponent<PlayerInventory>();
        var eye=new GameObject("Release test").transform;
        var origin=profile.Boat.transform.position+Vector3.right*14;
        origin.y=profile.SeaLevel-3;
        eye.SetPositionAndRotation(origin,Quaternion.LookRotation(Vector3.right));
        var catchData=new FishCatch(fish,.88f,8){iced=true};
        void Stock()=>bag.ApplyNetworkSlots(new[]{new InventorySlot(fish,1,catchData)},0);
        Stock();
        int total=profile.TotalCaught;
        Check(school.Drop(bag,eye,true) && bag.FishCount==0,"release one fish underwater");
        var first=school.CaptureDrops()[^1];
        Check(first.swimming && first.appearance==catchData.Appearance && first.length==catchData.length,"swimming release keeps catch identity");
        for(int i=0;i<8;i++)Call(school,"UpdateDrops",1f/30);
        Check(school.FindDrop(eye,3,.7f,out int loose,profile,first.id)==fish && school.PickUp(loose,bag) &&
            bag.Slots[0].HeldCatch.Appearance==catchData.Appearance && profile.TotalCaught==total,"immediate recovery without duplicate credit");
        Stock();
        Check(school.Drop(bag,eye,true),"repeat release");
        first=school.CaptureDrops()[^1];
        for(int i=0;i<90;i++)Call(school,"UpdateDrops",1f/30);
        var last=school.CaptureDrops()[^1];
        Check(last.id==first.id && last.point.x-first.point.x>3 && last.point.y<profile.SeaLevel &&
            last.point.y>Seafloor.Height(last.point),"fish swims away below surface and above seabed");
        Check(!school.FindDrop(eye,3,.7f,out _,profile,first.id),"escaped fish leaves pickup range");
        Check(school.Meal(last.id,out var meal) && meal==last.point && school.Meal(last.id,out _,true),
            "predators track released fish by moving id");
        Stock();
        eye.position=origin+Vector3.up*4;
        Check(school.Drop(bag,eye,false) && school.CaptureDrops()[^1].swimming,"overboard fish swims");
        Stock();
        eye.position=profile.Boat.transform.TransformPoint(0,1.5f,0)-bag.transform.forward*.8f;
        Physics.SyncTransforms();
        Check(school.Drop(bag,eye,false) && !school.CaptureDrops()[^1].swimming,"deck fish stays aboard");
        Destroy(eye.gameObject);
    }

    static void CheckFloatingSupplies(CoopSession session,FishingProfile profile)
    {
        var catalog=OceanEvents.Load();
        var def=catalog.Find("jet");
        Check(def.supplies && !catalog.Find("salvage").supplies && !catalog.Find("crystal").supplies,
            "only drifting supplies roll for loot");
        var save="supply-"+System.Guid.NewGuid().ToString("N");
        profile.Load(save);
        var motor=profile.GetComponent<BoatTestPlayer>();
        var air=profile.GetComponent<PlayerVitals>();
        var pack=profile.GetComponent<PlayerInventory>();
        int coins=def.Value(0);
        var money=profile.Balance;
        float low=air.MaximumOxygen*.2f;
        air.ApplyNetworkState(low,4);
        for(int roll=0;roll<3;roll++)
            Check(profile.SupplyCrate(roll,coins)=="Empty supply crate" && profile.Balance==money &&
                profile.Kits==0 && air.Oxygen==low,"empty crate face "+roll);
        profile.SupplyCrate(3,coins);
        bool carried=false;
        foreach(var slot in pack.Slots)if(slot.Item && slot.Item.KitTier==0 && slot.Quantity==1)carried=true;
        Check(carried && profile.Kits==1,"kit goes to pouch and inventory");
        profile.SupplyCrate(4,coins);
        Check(Mathf.Approximately(air.OxygenNormalized,.55f),"crate restores 35 percent of tank capacity");
        profile.SupplyCrate(5,coins);
        Check(profile.Balance==money+coins,"cash uses local cargo value");
        profile.Load(save);
        Check(profile.Kits==1 && profile.Balance==money+coins,"crate kit and cash survive reload");
        profile.SupplyCrate(3,coins);
        profile.SupplyCrate(3,coins);
        air.ApplyNetworkState(.94f*air.MaximumOxygen,4);
        profile.SupplyCrate(4,coins);
        Check(air.Oxygen==air.MaximumOxygen,"oxygen caps at full");
        profile.SupplyCrate(4,coins);
        Check(profile.Kits==2 && profile.Balance==money+3*coins,"full pouch and tank pay cash instead");
        var center=profile.Boat.transform.position+Vector3.right*14;
        center.y=profile.SeaLevel-4;
        var e=new OceanEvent {id=def.id,serial=8,seconds=86,start=Time.time,center=center,sites=new[]{center}};
        var spot=e.Site(0,def,Time.time);
        var echo=JsonUtility.FromJson<OceanEvent>(JsonUtility.ToJson(e));
        Check(e.Current(center,def).magnitude>0 && echo.DiverCurrent(center,def)==Vector3.zero &&
            Vector3.Distance(spot,e.Site(0,def,Time.time+1))>.1f,"crate drifts without pushing a replica");
        motor.transform.position+=spot+Vector3.up*1.5f-motor.View.position;
        motor.SetNetworkState(true,false,.1f);
        motor.View.LookAt(spot);
        air.ApplyNetworkState(air.MaximumOxygen,4);
        Physics.SyncTransforms();
        Set(session,"tide",e);
        Call(session,"SimulateTides");
        Check(motor.Current==Vector3.zero,"host has no supply current");
        var d=Read(session,"local");
        Call(session,"TryDiveAction",1,d,e.Token(0)+16);
        Check(((OceanEvent)Read(session,"tide")).Available(0),"stale token cannot consume crate");
        Call(session,"TryDiveAction",1,d,e.Token(0));
        money=profile.Balance;
        Call(session,"TryDiveAction",1,d,e.Token(0));
        Check(!((OceanEvent)Read(session,"tide")).Available(0) && profile.Balance==money,"host consumes each crate once");
    }
}
#endif

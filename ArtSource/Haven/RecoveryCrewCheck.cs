#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using BelowTheSurface.Boats;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using Steamworks;
using UnityEngine;
using Object=UnityEngine.Object;

// Copy into Assets in an isolated project. Use -executeMethod RecoveryCrewCheck.Run -quit.
// Inactive fixtures only. No player profile is loaded or bound to PlayerPrefs.
public static class RecoveryCrewCheck
{
    const BindingFlags Fields=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance;
    static object Get(object o,string name)=>o.GetType().GetField(name,Fields).GetValue(o);
    static void Set(object o,string name,object value)=>o.GetType().GetField(name,Fields).SetValue(o,value);
    static object Call(object o,string name,params object[] args)=>o.GetType().GetMethod(name,Fields).Invoke(o,args);
    static object Record(Type parent,string name,params object[] args)=>
        Activator.CreateInstance(parent.GetNestedType(name,BindingFlags.NonPublic),Fields,null,args,null);
    static GameObject Child(Transform parent,string name)
    {
        var go=new GameObject(name);
        go.transform.SetParent(parent,false);
        return go;
    }
    static void Check(bool pass,string description)
    {
        if(!pass)throw new InvalidOperationException("RECOVERY CREW FAIL "+description);
    }
    public static void Run()
    {
        var root=new GameObject("Offline crew recovery");
        root.SetActive(false);
        var specimen=ScriptableObject.CreateInstance<ItemDefinition>();
        try
        {
            var lobby=root.AddComponent<SteamDiveLobby>();
            Lobby(lobby);
            Signal(Child(root.transform,"Lookout").transform);
            Recordings();
            var school=root.AddComponent<FishSchool>();
            Reef(school,specimen);
            Crew(root,lobby,school,specimen);
            HullFinishes(root.transform);
        }
        finally
        {
            Object.DestroyImmediate(specimen);
            Object.DestroyImmediate(root);
        }
        Debug.Log("RECOVERY CREW PASS");
    }

    static void HullFinishes(Transform parent)
    {
        if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)return;
        var prefab=UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BelowTheSurface/Prefabs/Boats/Tidefin.prefab");
        var lacquer=Resources.Load<Material>("Fleet/FleetLacquer");
        var glass=Resources.Load<Material>("Fleet/FleetGlass");
        var white=new Material(lacquer);
        var block=new MaterialPropertyBlock();
        try
        {
            // An imported slot can be non-null and still have no actual paint atlas.
            white.SetTexture("_BaseMap",Texture2D.whiteTexture);
            var placeholder=Child(parent,"Lost remap").AddComponent<MeshRenderer>();
            placeholder.sharedMaterials=new[]{white,null};
            var repaired=BoatPrefab.HullSkin(placeholder,3);
            Check(repaired[0]==lacquer && repaired[1]==glass && placeholder.sharedMaterial==white,
                "missing workboat finishes resolve without modifying the imported model");
            white.SetFloat("_Fleet",0);
            // Receive a remote hold after the skipper's paint message. Include each
            // saved hull and both expanded skiffs, using fresh inactive instances.
            for(int variant=1;variant<=BoatPrefab.HullCount+2;variant++)
            {
                bool wide=variant>BoatPrefab.HullCount;
                int id=wide?variant-BoatPrefab.HullCount:variant;
                var instance=Object.Instantiate(prefab,parent,false);
                var boat=instance.GetComponentInChildren<BoatPrefab>(true);
                if(wide)Set(boat,"wideCrew",true);
                var visual=boat.RiggingSource.transform.parent;
                var glassSlot=boat.RiggingSource.sharedMaterials[1];
                for(int k=0;k<3;k++)
                {
                    var surface=visual.Find("Tidefin_LOD"+k).GetComponent<MeshRenderer>();
                    surface.sharedMaterials=new[]{white,surface.sharedMaterials[1]};
                }
                boat.HarborPaint(2,1000);
                boat.ReceiveHold(new BoatPrefab.Hold{crownfin=id==2,fleetTier=id>2?id:0});
                int tier=boat.HullTier;
                Check(boat.PlateModel(tier,out var mesh,out var preview,out _) && mesh,"preview "+tier);
                for(int k=0;k<3;k++)
                {
                    var surface=visual.Find("Tidefin_LOD"+k).GetComponent<MeshRenderer>();
                    var slots=surface.sharedMaterials;
                    string tag="hull "+tier+" LOD "+k+(wide?" wide":"");
                    Check(slots.Length==2 && slots[0]==preview[0] && slots[0]!=white &&
                        slots[0].GetTexture("_BaseMap") && slots[0].GetTexture("_BumpMap") &&
                        slots[0].GetTexture("_BaseMap").name==(tier==2?"Crownfin_Color":"Tidefin_Color") &&
                        slots[1]==(tier<3?glassSlot:glass),tag+" material bindings");
                    surface.GetPropertyBlock(block);
                    Check(block.GetVector("_Register").x>0 && block.GetTexture("_Inlay"),tag+" engraving");
                    var paint=block.GetColor("_Paint");
                    if(tier>=3)Check(paint.r>paint.g && paint.g>paint.b,tag+" custom paint");
                }
                Object.DestroyImmediate(instance);
            }
        }
        finally{Object.DestroyImmediate(white);}
        Debug.Log("HULL FINISH PASS");
    }

    static void Lobby(SteamDiveLobby lobby)
    {
        // Steamworks.NET's managed result dispatcher works without SteamAPI.Init.
        // Deliver simulated results directly. Never run Steam callbacks or join a lobby.
        int delivered=0;
        var target=new CSteamID(new AccountID_t(42),(uint)EChatSteamIDInstanceFlags.k_EChatInstanceFlagLobby,
            EUniverse.k_EUniversePublic,EAccountType.k_EAccountTypeChat);
        var begin=typeof(SteamDiveLobby).GetMethod("Begin",Fields).MakeGenericMethod(typeof(LobbyEnter_t));
        CallResult<LobbyEnter_t>.APIDispatchDelegate accept=(reply,failed)=>delivered++;
        Func<LobbyEnter_t,ulong> id=reply=>reply.m_ulSteamIDLobby;
        CallResult<LobbyEnter_t>.APIDispatchDelegate Start(ulong handle)
        {
            begin.Invoke(lobby,new object[]{new SteamAPICall_t(handle),"Joining",accept,id,target});
            return (CallResult<LobbyEnter_t>.APIDispatchDelegate)Get(Get(lobby,"pending"),"m_Func");
        }
        try
        {
            var first=Start(ulong.MaxValue-1);
            Set(lobby,"requestedBay",("world","owner",1,2));
            float deadline=(float)Get(lobby,"deadline");
            Call(lobby,"CheckDeadline",deadline-1);
            Check(lobby.Busy && lobby.Entering,"request retains the menu during the connection window");
            Call(lobby,"CheckDeadline",deadline);
            Check(!lobby.Busy && !lobby.Entering && lobby.HasInvite && Get(lobby,"requestedBay")==null &&
                lobby.Status.Contains("try again"),"timeout enables retry and clears pending world selection");
            var retry=Start(ulong.MaxValue-2);
            first(new LobbyEnter_t{m_ulSteamIDLobby=target.m_SteamID},false);
            Check(lobby.Busy && delivered==0 && lobby.Status=="Joining","late success cannot steal a retry to the same lobby");
            retry(default,true);
            Check(!lobby.Busy && delivered==1 && !lobby.Ready,"only the current callback completes the request");
        }
        finally
        {
            (Get(lobby,"pending") as IDisposable)?.Dispose();
            (Get(lobby,"expired") as IDisposable)?.Dispose();
        }
    }

    static void Signal(Transform eye)
    {
        var deck=new Vector3(15,1,90);
        eye.position=deck+new Vector3(3,2,2);
        string Course(float x,float z,bool stopped=true)=>
            CoopSession.SignalCourse(eye,deck,deck+new Vector3(x,-210,z),stopped);
        Check(Course(75,0).Contains("75 m right") && Course(-75,0).Contains("75 m left"),
            "same latitude on the wrong side of the shelf");
        Check(Course(0,-60).Contains("behind") && Course(30,40,false).Contains("50 m"),
            "overshoot and diagonal distance use the plotted mark");
        Check(Course(42,0)==null && Course(42,0,false).Contains("stops") && Course(42,1)!=null,
            "only a stopped boat in horizontal range receives dive guidance");
    }

    static void Recordings()
    {
        var script=JsonUtility.FromJson<CoopSession.SignalScript>(Resources.Load<TextAsset>("LastSignal/Script").text);
        var book=new CoopSession.Journal{completed={"intro","signal"},recordings=null,lastFragment=9};
        book.ArchiveRecordings(script);
        Check(book.recordings.Contains(3) && book.recordings.Contains(9) && !book.recordings.Contains(20),
            "legacy journal recovers earlier chapters without revealing later logs");
        foreach(int tier in new[]{5,7,11,13,15,17})
        {
            var next=book.NextRecording(script,2,17);
            Check(next?.tier==tier,"oldest unheard recording after a suit upgrade "+tier);
            book.lastFragment=next.tier;
            book.ArchiveRecordings(script);
        }
        Check(book.NextRecording(script,2,17)==null && book.NextRecording(script,3,19)==null,
            "no duplicate or over-tier recordings");
        book.completed.Add("wreckage");
        book.Tune(script.scenes[3]);
        book.ArchiveRecordings(script);
        Check(book.recordings.Contains(20) && book.recordings.Contains(27) && !book.recordings.Contains(29),
            "skipping straight to the main signal preserves optional logs in Clues");
        book.completed.Add("finale");
        book.ArchiveRecordings(script);
        var loaded=JsonUtility.FromJson<CoopSession.Journal>(JsonUtility.ToJson(book));
        loaded.ArchiveRecordings(script);
        Check(loaded.recordings.Count==script.fragments.Length,"every log is accessible once after the finale and reload");
    }

    static void Reef(FishSchool school,ItemDefinition item)
    {
        var zone=new FishSchool.Zone();
        Set(school,"zones",new[]{zone});
        var eye=Child(school.transform,"Eye").transform;
        eye.position=new Vector3(2000,-3,-640);
        var fish=Record(typeof(FishSchool),"Fish");
        var body=Child(school.transform,"Subject").transform;
        body.position=eye.position+eye.forward*2.2f;
        Set(fish,"zone",zone);
        Set(fish,"zoneEnd",12f);
        Set(fish,"species",item);
        Set(fish,"body",body);
        ((IList)Get(school,"school")).Add(fish);
        foreach(int tier in new[]{0,3,4,5})
        {
            school.ScatterFood(eye,1,tier);
            float end=(float)Get(fish,"reefUntil");
            float attracted=(float)Get(fish,"feedingUntil");
            var sequence=new ReefSequence();
            school.FollowReef(eye,0,sequence);
            Check(sequence.Tracking && sequence.Meal==(int)Get(fish,"reefMeal"),"track a real throw at tier "+tier);
            Check(Mathf.Abs(attracted-end-10*(ItemDefinition.FeedDuration(tier)-1))<.01f &&
                (bool)Call(fish,"ReefActive",end-5) && !(bool)Call(fish,"ReefActive",end),
                "premium attraction never extends the bite timer "+tier);
            var full=new ReefSequence();
            var food=(Vector3)Get(fish,"food");
            for(int second=0;second<=8;second++)
            {
                var target=(Vector3)Call(fish,"FeedingTarget",Vector3.forward,0f,end-10+second,10f);
                full.Observe(0,sequence.Meal,second*.1f,second,eye.position,1,(target-eye.position).magnitude,
                    (target-food).magnitude);
            }
            Check(full.Develop(out int score) && score>=ReefSequence.BaseScore && !full.Develop(out _),
                "a complete bite and turn scores exactly once at tier "+tier);
            school.ScatterFrom(body.position+Vector3.right);
            school.FollowReef(eye,0,sequence);
            Check(!sequence.Tracking && !(bool)Call(fish,"ReefActive",Time.time),
                "predator interrupts feeding "+tier);
        }
    }

    static void Crew(GameObject root,SteamDiveLobby lobby,FishSchool school,ItemDefinition item)
    {
        var session=root.AddComponent<CoopSession>();
        Set(session,"server",true);
        Set(session,"steam",lobby);
        Set(session,"school",school);
        lobby.Mode=SteamDiveLobby.Voyage.Cooperative;
        var hull=Child(root.transform,"Ship");
        hull.transform.position=new Vector3(50,0,121);
        hull.AddComponent<Rigidbody>();
        var boat=hull.AddComponent<BoatPrefab>();
        var seat=Child(hull.transform,"Passenger").transform;
        seat.localPosition=new Vector3(1,1,1);
        Set(boat,"playerSpawns",new[]{hull.transform,seat});
        var crew=Record(typeof(CoopSession),"Crew",boat);
        Set(session,"primary",crew);
        Set(session,"current",crew);
        var peers=(IDictionary)Get(session,"peers");
        var cards=(IDictionary)Get(session,"berths");
        FishingProfile Add(int id)
        {
            var actor=Child(root.transform,"Diver "+id);
            var motor=actor.AddComponent<BoatTestPlayer>();
            Set(motor,"controller",actor.GetComponent<CharacterController>());
            Set(motor,"view",Child(actor.transform,"View").transform);
            actor.AddComponent<PlayerHealth>();
            var profile=actor.AddComponent<FishingProfile>();
            Set(profile,"data",Record(typeof(FishingProfile),"SaveData"));
            profile.AssignVessel(boat);
            profile.ReceiveGuide(id==1?1024:0);
            var peer=Record(typeof(CoopSession),"Peer");
            Set(peer,"Diver",Record(typeof(CoopSession),"Diver",motor));
            Set(peer,"Id",id);
            Set(peer,"Seat",id-1);
            var mooring=Get(peer,"Harbor");
            Set(mooring,"arrived",true);
            var b=(CoopSession.Berth)Get(mooring,"card");
            b.id=id;b.seat=id-1;b.book=profile.Harbor;b.planted=id==1;
            peers.Add(id,peer);
            cards.Add(id,b);
            return profile;
        }
        var captain=Add(1);
        var guest=Add(2);
        var card=(CoopSession.Berth)cards[2];
        var motor=guest.GetComponent<BoatTestPlayer>();
        card.dock=1;
        guest.AtHarbor=true;
        boat.Driver=1;
        motor.SetNetworkState(false,true,0);
        var origin=boat.transform.position;
        Call(session,"BoardAtPier",peers[2]);
        Check(guest.AtHarbor && card.dock==1,"no remote boarding from the lodge");
        motor.transform.position=Vector3.back*17.4f;
        lobby.Mode=SteamDiveLobby.Voyage.Competitive;
        Check(!(bool)Call(session,"CanJoinVoyage",card),"no competitive transfer");
        lobby.Mode=SteamDiveLobby.Voyage.Cooperative;
        Check((string)Call(session,"PierAction",card)=="Join Crew","crew can board at an empty pier");
        motor.SetNetworkState(true,false,0);
        Call(session,"BoardAtPier",peers[2]);
        Check(guest.AtHarbor,"swimming past the pier cannot trigger a transfer");
        motor.SetNetworkState(false,true,0);
        Call(session,"BoardAtPier",peers[2]);
        Check(guest.Learning && !guest.AtHarbor && card.dock==0 && motor.DeckFrame==boat.transform &&
            motor.transform.position==seat.position && boat.Driver==1 && boat.transform.position==origin,
            "beginner reaches the assigned seat without moving the ship or taking the wheel");

        void Catch(FishingProfile profile,string kind,string key)
        {
            Set(item,"itemId",kind);
            Call(session,"LandedForCrew",profile,item,new FishCatch{specimenId=key});
        }
        Catch(guest,"sprat","practice");
        Catch(captain,"sprat","a");
        Catch(captain,"sprat","a");
        Catch(captain,"cod","b");
        Check(((CoopSession.Berth)cards[1]).runCount==2 && card.runCount==0,"tutorial and duplicate catches are excluded");
        Catch(captain,"eel","c");
        Check(captain.Harbor.crewXp==1 && guest.Harbor.crewXp==0,"one eligible angler can earn solo XP in a mixed crew");
        guest.ReceiveGuide(1024);
        var run=Call(Get(session,"fishingCrews"),"Aboard",boat);
        Set(run,"ends",float.NegativeInfinity);
        Set(run,"awardAfter",float.NegativeInfinity);
        Catch(captain,"sprat","d");
        Catch(captain,"cod","e");
        Catch(captain,"eel","f");
        Check(captain.Harbor.crewXp==1,"two eligible anglers require two contributors");
        Catch(guest,"cod","g");
        Check(captain.Harbor.crewXp==2 && guest.Harbor.crewXp==1,"both contributors earn the next crew point");
    }
}
#endif

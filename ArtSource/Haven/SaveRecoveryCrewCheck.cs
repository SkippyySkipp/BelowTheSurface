#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

// Batch edit-mode fixture. No scene, Steam session, network or live world.
public static class SaveRecoveryCrewCheck
{
    const BindingFlags All=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static void Call(object target,string method,params object[] args)=>
        target.GetType().GetMethod(method,All).Invoke(target,args);

    public static void Run()
    {
        if(Application.companyName!="UnchartedIsolatedQA" || !Application.isBatchMode || Application.isPlaying)
            throw new InvalidOperationException("Run only in an isolated UnchartedIsolatedQA batch copy.");
        int count=0;
        void Check(bool ok,string label)
        {
            if(!ok)throw new InvalidOperationException("Recovery failed at "+label);
            count++;
        }
        const string captain="synthetic-host",id="coop.steam."+captain;
        const string minimal="{\"balance\":482,\"guideWorld\":\"before\",\"journal\":[],\"guide\":1024,\"reefRun\":1}";
        const string bag="{\"selected\":-1,\"slots\":[{\"item\":\"fishing_net\",\"count\":1}]}";
        int previous=DiveDisplay.SaveSlot;
        int slot=-UnityEngine.Random.Range(1100000000,1500000000);
        string root=DiveDisplay.SlotRoot(slot),generation=root+".generation";
        string Key()=>DiveDisplay.SlotKey(slot);
        string Profile()=>Key()+".profile."+id;
        string Stamp(ExpeditionArchive.Snapshot data)=>Hash128.Compute(JsonUtility.ToJson(data)).ToString();
        Check(Key()==root && !DiveDisplay.HasWorld(slot) && !PlayerPrefs.HasKey(Profile()),"fresh namespace");
        var scratch=new HashSet<string>{root};
        DiveDisplay.SaveSlot=slot;
        var actor=new GameObject("Recovery diver");
        actor.SetActive(false);
        var fish=ScriptableObject.CreateInstance<ItemDefinition>();
        var old=new Seafloor.Site{seed=73,cell=new Vector3Int(1,0,2),entry=new DiscoveryCatalog.Entry{id="skiff"},
            position=Vector3.forward*52};
        var newer=old;
        newer.cell=new Vector3Int(2,0,3);
        var court=old;
        court.entry=new DiscoveryCatalog.Entry{id="portico"};
        string pearl=MermaidCourt.PearlKey(court.Key,1);
        try
        {
            actor.AddComponent<PlayerVitals>();
            actor.AddComponent<PlayerHealth>();
            var p=actor.AddComponent<FishingProfile>();
            var inventory=actor.GetComponent<PlayerInventory>();
            Call(p,"Awake");
            Call(p,"OnEnable");
            foreach(string invalid in new[]{"{}","null","{\"balance\":9,\"journal\":["})
            {
                PlayerPrefs.SetString(Profile(),invalid);
                p.Load(id);
                p.PearlReward(100);
                p.CheckpointIfNew();
                Check(p.SaveUnavailable && PlayerPrefs.GetString(Profile())==invalid,"corrupt record preserved");
            }
            PlayerPrefs.DeleteKey(Profile());
            Check(FishingProfile.SavedInventory(bag)!=null &&
                FishingProfile.SavedInventory("{\"selected\":7,\"slots\":[]}")!=null,"empty and vacant hotkeys");
            Check(FishingProfile.SavedInventory("{}")==null && FishingProfile.SavedInventory("{\"selected\":-2,\"slots\":[]}")==null &&
                FishingProfile.SavedInventory("{\"selected\":2048,\"slots\":[]}")==null,"invalid bags rejected");
            var backup=new ExpeditionArchive.SnapshotV2{version=2,owner=captain,slot=slot,world=Guid.NewGuid().ToString("N"),
                app=480,seed=73,mode=2,profile=minimal,inventory=bag,fieldbook=513,story="opening",
                signal="{\"completed\":[\"opening\"]}",cargo="{\"contents\":[],\"routeZ\":92}"};
            var packed=ExpeditionArchive.Pack(JsonUtility.ToJson(backup));
            var record=ExpeditionArchive.Unpack(packed);
            string stamp=Stamp(backup);
            Check(Stamp(record)==stamp && record is ExpeditionArchive.SnapshotV2,"v2 envelope round trip");
            Check(!ExpeditionArchive.RestoreEmpty(record,"other",480,slot,stamp) &&
                !ExpeditionArchive.RestoreEmpty(record,captain,480,slot,"bad") && Key()==root,"invalid backups stay unpublished");
            PlayerPrefs.SetString(root+".inventory.second.cargo","damaged");
            Check(!ExpeditionArchive.RestoreEmpty(record,captain,480,slot,stamp) && Key()==root,"partial world protected");
            PlayerPrefs.DeleteKey(root+".inventory.second.cargo");
            Check(ExpeditionArchive.RestoreEmpty(record,captain,480,slot,stamp),"recover with no hotkey selected");
            string recovered=Key();
            scratch.Add(recovered);
            Check(root!=recovered && PlayerPrefs.GetString(recovered+".inventory.steam.host")==bag &&
                PlayerPrefs.GetInt(recovered+".fieldbook")==513 && PlayerPrefs.GetString(recovered+".mission.signal")==backup.signal &&
                PlayerPrefs.GetString(recovered+".inventory.cargo")==backup.cargo &&
                !ExpeditionArchive.RestoreEmpty(record,captain,480,slot,stamp),"world progress and occupied slot");
            Check(SteamDiveLobby.HostConflict(slot,captain)==null && SteamDiveLobby.HostConflict(slot,"other")!=null,
                "only the owner can resume");
            Check(!DiveDisplay.DeleteExpedition(slot,null,recovered) && !DiveDisplay.DeleteExpedition(slot,"other",recovered) &&
                !DiveDisplay.DeleteExpedition(slot,captain,root) && Key()==recovered &&
                PlayerPrefs.GetInt(recovered+".fieldbook")==513,"offline, foreign and stale confirmations rejected");
            p.Load(id);
            Check(!p.SaveUnavailable && p.Balance==482 && !p.Learning,"recovered tutorial and wallet");
            PlayerPrefs.SetInt(Profile()+".site."+old.Key,1);
            PlayerPrefs.SetInt(Profile()+".site."+pearl,1);
            p.Surveys.Add(new FishingProfile.Survey{id="skiff",count=2,lastKey=newer.Key});
            var sent=new HashSet<string>();
            var replies=new List<string>();
            var sites=new List<Seafloor.Site>{old,newer,court};
            CoopSession.SurveyReceipts(p,sites,sent,replies.Add);
            CoopSession.SurveyReceipts(p,sites,sent,replies.Add);
            Check(replies.Count==2 && replies.Contains(old.Key) && replies.Contains(pearl),"old receipt and pearl beyond 26 m sent once");
            p.SaveHarbor();
            p.Load(null);
            foreach(var key in replies)p.ConfirmSurvey(key);
            Check(p.Surveyed(old.Key) && p.Surveyed(pearl) && !p.Surveyed(court.Key),"guest sonar excludes completed targets");
            p.Load(id);
            var expedition=p.Expedition;
            expedition.regularDeck=new[]{3,0,1,2,4,5,6,7};
            expedition.regularIndex=0;
            p.SetExpedition(expedition);
            Call(p,"ResetReefPack");
            typeof(FishingProfile).GetProperty("RunBand",All).SetValue(p,2);
            Call(p,"FieldProgress",2);
            Call(p,"FieldProgress",3);
            Call(p,"OnDisable");
            p.Load(id);
            Call(p,"OnEnable");
            Call(p,"TrackReefRun");
            Check(p.Contract==3 && p.RunBand==2 && p.RunCount==3 && p.Balance==482,
                "disconnect flush and deck spawn preserve unfinished hold");
            Call(p,"LoseReefPack");
            p.Load(id);
            Check(p.RunCount==0,"death resets a pending order");
            expedition=p.Expedition;
            expedition.regularIndex=1;
            p.SetExpedition(expedition);
            Call(p,"ResetReefPack");
            fish.Configure("qa-fish","Fish","",1,default,0);
            typeof(ItemDefinition).GetField("baseFishPrice",All).SetValue(fish,10);
            int tag=(int)typeof(FishingProfile).GetField("reefTag",All).GetValue(p);
            var eligible=new FishCatch{length=.5f,depth=4,price=20,reefTag=tag,specimenId=Guid.NewGuid().ToString("N")};
            inventory.ApplyNetworkSlots(new[]{new InventorySlot(fish,1,eligible)},-1);
            Check(p.RunCount==1,"eligible catch before disconnect");
            p.SaveHarbor();
            p.Load(id);
            eligible.reefTag=0;
            var borrowed=eligible;
            borrowed.specimenId=Guid.NewGuid().ToString("N");
            var slots=new[]{new CoopSlot{item="qa-fish",count=3,catches=new[]{eligible,borrowed,eligible}}};
            p.ResumeReefPack(slots);
            inventory.ApplyNetworkSlots(new[]{new InventorySlot(fish,3,slots[0].catches)},-1);
            Check(p.RunCount==1 && !p.RunReady,"only original specimen counted once after reconnect");
            backup.profile=PlayerPrefs.GetString(Profile());
            Check(DiveDisplay.DeleteExpedition(slot,captain,recovered) && !DiveDisplay.HasWorld(slot),"owner delete");
            scratch.Add(Key());
            Check(ExpeditionArchive.RestoreEmpty(backup,captain,480,slot,Stamp(backup)),"second generation restore");
            scratch.Add(Key());
            p.Load(id);
            Check(p.Surveyed(old.Key) && p.Surveyed(newer.Key) && p.Surveyed(pearl),"portable receipt ledger restored");
            var previousFormat=new ExpeditionArchive.Snapshot{world=Guid.NewGuid().ToString("N"),owner=captain,app=480,
                slot=slot,profile=minimal,inventory="{\"selected\":6,\"slots\":[]}"};
            var v1=ExpeditionArchive.Unpack(ExpeditionArchive.Pack(JsonUtility.ToJson(previousFormat)));
            Check(Stamp(v1)==Stamp(previousFormat) && DiveDisplay.DeleteExpedition(slot,captain,Key()) &&
                ExpeditionArchive.RestoreEmpty(v1,captain,480,slot,Stamp(previousFormat)),"v1 revision and vacant slot restore");
            scratch.Add(Key());
            PlayerPrefs.SetString(Profile(),"{}");
            Check(SteamDiveLobby.HostConflict(slot,captain)!=null && PlayerPrefs.GetString(Profile())=="{}","damaged world blocked");
            Call(p,"OnDisable");
        }
        finally
        {
            scratch.Add(Key());
            UnityEngine.Object.DestroyImmediate(actor);
            UnityEngine.Object.DestroyImmediate(fish);
            foreach(string key in scratch)
                foreach(string suffix in new[]{".profile.owner",".profile."+id,".profile."+id+".site."+old.Key,
                    ".profile."+id+".site."+pearl,".inventory.steam.host",".inventory.used",".inventory.cargo",
                    ".inventory.second.cargo",".fieldbook",".worldId",".origin",".cloudRevision",".shelfSeed",
                    ".mode",".competition",".mission",".mission.signal"})
                    PlayerPrefs.DeleteKey(key+suffix);
            PlayerPrefs.DeleteKey(generation);
            PlayerPrefs.Save();
            DiveDisplay.SaveSlot=previous;
        }
        Debug.Log("SAVE RECOVERY PASS "+count);
    }
}
#endif

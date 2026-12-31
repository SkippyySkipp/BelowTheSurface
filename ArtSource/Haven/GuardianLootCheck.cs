#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Place this file in Assets of the disposable project, outside Editor.
// -batchmode -executeMethod GuardianLootCheck.Run (no -quit).
public sealed class GuardianLootCheck : MonoBehaviour
{
    const string Key="GuardianLootCheck";
    public static void Run()
    {
        if(!Application.isBatchMode || Application.companyName!="UnchartedIsolatedQA")
            throw new InvalidOperationException("Disposable QA project only");
        EditorApplication.delayCall+=()=>EditorApplication.delayCall+=()=>
        {
            SessionState.SetBool(Key,true);
            EditorSceneManager.OpenScene("Assets/BelowTheSurface/Scenes/OceanTest.unity");
            EditorApplication.EnterPlaymode();
        };
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Isolate()
    {
        if(!SessionState.GetBool(Key,false))return;
        DiveDisplay.SaveSlot=-UnityEngine.Random.Range(1000000,1000000000);
        PlayerPrefs.SetInt(DiveDisplay.SlotKey(DiveDisplay.SaveSlot)+".shelfSeed",1891032173);
    }

    [RuntimeInitializeOnLoadMethod]
    static void Begin()
    {
        if(!SessionState.GetBool(Key,false))return;
        SessionState.EraseBool(Key);
        new GameObject(Key).AddComponent<GuardianLootCheck>();
    }

    IEnumerator Start()
    {
        for(int i=0;i<24;i++)yield return null;
        int misses=0;
        void Check(bool ok,string label)
        {
            if(ok)Debug.Log("LOOT OK "+label);
            else { misses++; Debug.LogError("LOOT MISS "+label); }
        }
        try
        {
            if(DiveDisplay.SaveSlot > -1000000)throw new InvalidOperationException("Missing isolated slot");
            FindAnyObjectByType<CoopSession>().VerifyGuardianLoot(Check);
        }
        catch(Exception ex){misses++;Debug.LogException(ex);}
        Debug.Log("LOOT "+(misses==0?"PASS":"FAIL")+" issues "+misses);
        EditorApplication.Exit(misses==0?0:1);
    }
}

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        sealed class LootReceipts : IDiveChannel
        {
            public bool Connected=>true;
            public bool Finished=>false;
            public string Error=>null;
            public bool Read(out string message){message=null;return false;}
            public void Send(string message){}
            public void Dispose(){}
        }

        // Exercise the production host methods and a server-simulated second seat.
        // Run all inputs in a single frame so hold times and hit order are explicit.
        internal void VerifyGuardianLoot(Action<bool,string> check)
        {
            if(!InitGrounds() || school.Replica || peers.Count!=1 || peers[1].Diver!=local)
                throw new InvalidOperationException("Expected a fresh host world");
            // Explicit waterline regression: the host must reject a stale submerged state
            // at an above-water head and both animal pivots must remain below the waves.
            var waterPoint=OceanRenderer.Active.transform.position;
            var sample=WaterHeightSampler.Sample(waterPoint);
            var above=new Vector3(waterPoint.x,sample.height+2,waterPoint.z);
            var below=above-Vector3.up*4;
            check(!WetHead(above) && WetHead(below),"physical waterline rejects a dry head");
            check(SubmergeEel(above,Vector3.down).y<=sample.height-5.6f,"eel descending tail stays submerged");
            check(GuardianPatrol.KrakenCeiling(above)<=sample.height-11.7f,"Kraken upper body remains below the wave");
            var site=grounds[0];
            var h=site.hunt;
            var watch=watches[0];
            var p=local.Profile;
            var id="loot-"+Guid.NewGuid().ToString("N");
            void Prepare(Diver d,string name)
            {
                d.Profile.Load(name);
                d.Profile.EquipSuit(d.Profile.Catalog.suits[h.tier-2].id);
                d.Motor.SetMenuOpen(false);
                d.Health.Revive();
                d.zone=0;
                d.suspicion=d.grace=d.unseenFor=d.claimTime=0;
            }
            void Swim(Diver d,Vector3 eye)
            {
                d.Body.position+=eye-d.Motor.View.position;
                d.Motor.SetNetworkState(true,false,.3f);
                d.Vitals.ApplyNetworkState(d.Vitals.Oxygen,p.SeaLevel-eye.y);
                Physics.SyncTransforms();
            }
            void SenseFor(Diver d,float seconds,bool cover=false) => Sense(d,HuntZone(d,d.Motor.View.position),cover,seconds);
            Prepare(local,id);
            Vector3 first=site.prizes[0];
            watch.pose=new GuardianPose{position=first+Vector3.right*31,forward=Vector3.right};
            Swim(local,first+Vector3.up*(LegendGrounds.Grab+.2f));
            SenseFor(local,.6f);
            check(Diving(local) && p.CanHunt(h) && p.Relics==0,"out of range");
            Swim(local,first+Vector3.up*1.6f);
            var wall=new GameObject("Opaque barrier").AddComponent<BoxCollider>();
            wall.size=new Vector3(2,.1f,2);
            wall.transform.position=first+Vector3.up*.8f;
            Physics.SyncTransforms();
            SenseFor(local,.6f);
            check(school.Obstructed(local.Motor.View,first-local.Motor.View.position) && p.Relics==0,"solid surface blocks pickup");
            wall.enabled=false;
            Destroy(wall.gameObject);
            Physics.SyncTransforms();
            SenseFor(local,.25f);
            check(p.Relics==0 && local.claimTime>0 && local.alarm==0,"idle hold starts only after wall is gone");
            SenseFor(local,.24f);
            check(p.Relics==h.Bit(0),"idle grant");

            Swim(local,site.prizes[1]);
            watch.pose=new GuardianPose{position=site.prizes[1]+Vector3.right*31,forward=Vector3.right};
            SenseFor(local,.25f);
            check(local.claimTime>0 && local.alarm!=Pursued && p.Relics==h.Bit(0),"second hold starts undetected");
            watch.pose=new GuardianPose{position=local.Body.position+Vector3.up-Vector3.forward*3,forward=Vector3.forward};
            local.suspicion=.99f;
            SenseFor(local,.1f);
            AdvanceGuardian(0,Time.time,.1f);
            check(local.alarm==Pursued && watch.pose.phase==GuardianAttack.Telegraph && local.claimTime>=.34f,
                "detection and attack windup keep partial hold");
            SenseFor(local,.15f);
            long two=h.Bit(0)|h.Bit(1);
            check(p.Relics==two && watch.pose.phase==GuardianAttack.Telegraph && local.alarm==Pursued,
                "grant during attack windup without cancelling attack");
            for(int i=0;i<12;i++)SenseFor(local,.12f);
            check(p.Relics==two && !p.Recover(h,1),"rapid retries cannot grant the same relic twice");
            ClearAttacks();
            Swim(local,site.prizes[2]);
            local.suspicion=1;
            watch.pose=new GuardianPose{position=site.prizes[2]-Vector3.forward*12,forward=Vector3.forward};
            AdvanceGuardian(0,Time.time,.05f);
            SenseFor(local,.5f);
            long completed=two|h.Bit(2);
            check(local.alarm==Pursued && watch.pose.phase==GuardianAttack.Pursue && p.Relics==completed,"already pursued");
            // Keep subsequent trial tests independent even against unfixed code.
            if(p.Relics!=completed)p.ReceiveRelics(completed);
            SenseFor(local,.1f);
            check(p.GuardianPacified(h) && !p.GuardianPacified(grounds[1].hunt) && local.alarm!=Pursued,"finished permanent guardian stops pursuing only that diver");
            Trial(peers[1],0);
            check(p.trial && p.trialBits==0 && !p.GuardianPacified(h),"mastery trial starts with an independent ledger and remains dangerous");
            for(int slot=0;slot<5;slot++)
            {
                Swim(local,site.prizes[slot]);
                local.suspicion=1;
                SenseFor(local,.25f);
                SenseFor(local,.25f,slot==1);
                if(slot==0)
                {
                    check(!TakeSeal(local,h,0),"duplicate trial seal refused");
                    local.Health.GuardianHit(.5f,8);
                    check(local.Health.HealthNormalized==.5f && p.trialBits==h.Bit(0),"same-frame guardian hit preserves seal");
                }
                if(slot<4)check(h.Count(p.trialBits)==slot+1 && p.Relics==completed,
                    "pursuit trial seal "+(slot+1)+(slot==1?" while losing pursuit":""));
            }
            check(!p.trial && (p.Harbor.crowns&1)!=0 && (p.Harbor.perfect&1)==0 && p.Relics==completed,
                "five seals grant one crest and damage prevents perfect credit");
            p.Load(id);
            check(p.Relics==completed && (p.Harbor.crowns&1)!=0 && !p.Recover(h,1),"host profile reload preserves crest and relics");

            socket=new LootReceipts();
            var guest=SpawnDiver(1,true);
            peers.Add(2,new Peer{Id=2,Seat=1,Diver=guest});
            var guestId=id+"-guest";
            Prepare(guest,guestId);
            Swim(guest,first);
            guest.suspicion=1;
            SenseFor(guest,.5f);
            check(guest.alarm==Pursued && guest.Profile.Relics==h.Bit(0) && p.Relics==completed,
                "second seat receives its own copy of the same socket");

            // The claim radius follows the equipped claw. The crew bonus radius
            // stays at 8 m, even when the claimant can personally reach farther.
            int band=Enumerable.Range(0,dive.pearls.Length).First(i=>school.Zones[i].pearlValue>0);
            int value=school.Zones[band].pearlValue;
            var hand=guest.Motor.View;
            hand.rotation=Quaternion.identity;
            var point=hand.position+hand.forward*8.25f;
            Swim(local,point+Vector3.left*9);
            dive.pearls[band]=point;
            pearlReady[band]=0;
            var initial=p.Balance;
            var diver=guest.Profile;
            long wallet=diver.Balance;
            TryDiveAction(2,guest,band);
            check(dive.pearls[band]==point && diver.Balance==wallet,"starter claw cannot take a distant pearl");
            var settings=diver.Expedition;
            settings.recovery=EquipmentCatalog.Get(Gear.Recovery).Count;
            diver.SetExpedition(settings);
            check(CanSalvage(guest,point,diver.Stat(Gear.Recovery),.73f),"upgraded claw legitimately reaches 8.25 m");
            diver.OnlineGearPurchase=_=>{};
            TryDiveAction(2,guest,band);
            check(dive.pearls[band]==point && diver.Balance==wallet,"a replica cannot consume an unawarded pearl");
            diver.OnlineGearPurchase=null;
            dive.pearls[band]=point;
            pearlReady[band]=0;
            TryDiveAction(1,guest,band);
            check(dive.pearls[band]==point && diver.Balance==wallet,"a mismatched seat cannot collect for the owner");
            dive.pearls[band]=point;
            pearlReady[band]=0;
            int callbacks=0;
            void Retry()
            {
                if(++callbacks==1)TryDiveAction(2,guest,band);
            }
            diver.Sold+=Retry;
            TryDiveAction(2,guest,band);
            TryDiveAction(2,guest,band);
            diver.Sold-=Retry;
            check(callbacks==1 && dive.pearls[band]==Vector3.zero && diver.Balance==wallet+value && p.Balance==initial,
                "pursued claimant beyond 8 m paid once and distant teammate excluded");
            point=hand.position+hand.forward*1.5f;
            Swim(local,point+Vector3.right*3);
            dive.pearls[band]=point;
            pearlReady[band]=0;
            wallet=diver.Balance;
            TryDiveAction(2,guest,band);
            TryDiveAction(1,local,band);
            check(guest.alarm==Pursued && diver.Balance==wallet+value && p.Balance==initial+value &&
                dive.pearls[band]==Vector3.zero,"nearby helper and claimant paid exactly once");

            // A real catalog coffer with an interaction at the current eye line.
            var cache=new Seafloor.Site
            {
                entry=DiscoveryCatalog.Current.entries.First(e=>e.id!="portico" && e.id!="sanctum" &&
                    e.interactions.Length>0 && e.loot.Length>0),
                cell=new Vector3Int(37,0,18),seed=OceanRenderer.Active.FloorSeed,rotation=Quaternion.identity,
                loot=.93f,tier=1,depth=18,catchValue=55
            };
            cache.position=point-Vector3.up*.46f-cache.CacheOffset(0);
            landmarks.Add(cache.cell,new Landmark{site=cache,key=cache.Key});
            wallet=diver.Balance;
            TryDiveAction(2,guest,SurveyAction);
            long proceeds=diver.Balance;
            TryDiveAction(2,guest,SurveyAction);
            check(guest.alarm==Pursued && diver.Surveyed(cache.Key) && proceeds>wallet && diver.Balance==proceeds,
                "pursued guest opens an aimed salvage cache once");
            landmarks.Remove(cache.cell);

            var bag=guest.Inventory;
            var fish=AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/BelowTheSurface/Items/Goldfin.asset");
            bool AddFish()=>bag.AddFish(fish,.4f,18);
            if(!AddFish())throw new InvalidOperationException("Could not stock test catch");
            int index=Enumerable.Range(0,bag.Slots.Count).First(i=>bag.Slots[i].Item==fish);
            if(bag.SelectedIndex!=index)bag.ToggleSlot(index);
            if(!school.Drop(bag,guest.Motor.View,true))throw new InvalidOperationException("No dropped fish");
            int drop=school.CaptureDrops().Last().id;
            while(bag.CanFitFish && AddFish()){}
            int full=bag.FishCount;
            string Lift()=>guest.Interaction.ExecuteNetworkAction(false,false,-drop);
            check(!bag.CanFitFish && Lift()=="Inventory full" && bag.FishCount==full &&
                school.CaptureDrops().Any(x=>x.id==drop),"full pack keeps the original world drop");
            Swim(guest,site.prizes[1]);
            guest.suspicion=1;
            SenseFor(guest,.25f);
            SetVisitor(2,guest.Motor.View.position-Vector3.up);
            guest.suspicion=0;
            SenseFor(guest,.1f);
            guest.suspicion=1;
            SenseFor(guest,.15f);
            check(guest.zone==Visiting && guest.alarm==Pursued && guest.Profile.Relics==two,
                "a visiting guardian crossing a permanent hunt cannot interrupt its hold");
            SetVisitor(0,default);
            check(guest.Profile.Relics==two && bag.FishCount==full,"personal relics consume no backpack slots");
            Swim(guest,first);
            if(bag.SelectedIndex!=index)bag.ToggleSlot(index);
            bag.DropOneFish();
            check(Lift()=="Items recovered" && bag.FishCount==full && !school.CaptureDrops().Any(x=>x.id==drop) &&
                Lift()!="Items recovered" && bag.FishCount==full,"free space permits exactly one recovery by drop ID");

            Swim(guest,site.prizes[2]);
            guest.zone=0;
            guest.suspicion=1;
            SenseFor(guest,.32f);
            guest.Health.ApplyNetworkState(20);
            guest.Health.GuardianHit(.5f,8);
            Sense(guest,0,false,.3f);
            check(guest.Health.IsDead && guest.Profile.Relics==two && guest.claimTime==0,
                "lethal damage before grant cancels the unfinished hold");
            guest.Profile.Load(guestId);
            check(guest.Profile.Relics==two && p.Relics==completed,"guest reload retains prior rewards only");
            check(guest.Profile.Balance==proceeds && guest.Profile.Surveyed(cache.Key),"pearl payout and coffer receipt survive reload");
            socket=null;
        }
    }
}
#endif

using System;
using System.Collections.Generic;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    public sealed partial class FishingProfile
    {
        // A durable receipt precedes both writes. The two records can be the
        // captain and buyer profiles, or one diver's profile and backpack.
        // Replay replaces whole snapshots, never a second debit or award.
        [Serializable] internal sealed class HarborReceipt
        {
            public string host,guest,priorHost,priorGuest,nextHost,nextGuest;
            public bool hadHost,hadGuest,backpack;
            internal static string Key(string prefix)=>prefix+".harbor.pending";
            internal static HarborReceipt Capture(string ownerKey,string buyerKey,string owner,string buyer)
            {
                return new HarborReceipt{
                    host=ownerKey,guest=buyerKey,nextHost=owner,nextGuest=buyer,
                    hadHost=PlayerPrefs.HasKey(ownerKey),hadGuest=PlayerPrefs.HasKey(buyerKey),
                    priorHost=PlayerPrefs.GetString(ownerKey),priorGuest=PlayerPrefs.GetString(buyerKey)
                };
            }
            static bool ProfileKey(string prefix,string key)
            {
                var start=prefix+".profile.";
                if(string.IsNullOrEmpty(key) || !key.StartsWith(start,StringComparison.Ordinal) ||
                    key.Length==start.Length || key==start+"owner")return false;
                return !key.Contains(".site.") && !key.Contains(".inventory.");
            }
            static bool Matches(string key,bool existed,string before,string after)
            {
                if(!PlayerPrefs.HasKey(key))return !existed;
                string value=PlayerPrefs.GetString(key);
                return value==after || existed && value==before;
            }
            static bool Profile(string prefix,string json)
            {
                if(string.IsNullOrEmpty(json))return false;
                var state=JsonUtility.FromJson<SaveData>(json);
                return state?.harbor!=null && state.guideWorld==prefix && state.balance>=0;
            }
            // A LAN captain retains the long-standing local solo key even
            // when the co-op slot has rotated. Only this exact slot's host
            // gets the exception. The guest and receipt always use the generation.
            internal bool BelongsTo(string prefix)
            {
                bool local=prefix==DiveDisplay.SlotKey(DiveDisplay.SaveSlot) &&
                    host==DiveDisplay.SlotRoot(DiveDisplay.SaveSlot)+".profile.solo";
                if(backpack)
                {
                    string bag=prefix+".inventory";
                    if(local)return guest==bag;
                    string start=prefix+".profile.coop.";
                    if(!ProfileKey(prefix,host) || !host.StartsWith(start,StringComparison.Ordinal))return false;
                    string id=host.Substring(start.Length);
                    if(Guid.TryParseExact(id,"N",out var guid))return guid!=Guid.Empty && guest==bag+"."+id;
                    if(!id.StartsWith("steam.",StringComparison.Ordinal) ||
                        !ulong.TryParse(id.Substring(6),out var user) || user==0)return false;
                    bool captain=id=="steam."+PlayerPrefs.GetString(prefix+".profile.owner","");
                    return guest==bag+"."+(captain?"steam.host":id);
                }
                return host!=guest && (local || ProfileKey(prefix,host)) && ProfileKey(prefix,guest);
            }
            bool ValidSnapshots(string prefix)
            {
                if(!backpack)return Profile(prefix,nextHost) && Profile(prefix,nextGuest);
                var profile=ReadProfile(nextHost);
                return profile?.cargo?.contents!=null && profile.guideWorld==prefix && SavedInventory(nextGuest)!=null;
            }
            static void Restore(string key,bool had,string prior)
            {
                if(had)PlayerPrefs.SetString(key,prior);
                else PlayerPrefs.DeleteKey(key);
            }
            static bool Clear(string key)
            {
                try
                {
                    PlayerPrefs.DeleteKey(key);
                    PlayerPrefs.Save();
                    return true;
                }
                catch(PlayerPrefsException){return false;}
            }
            // Keep the receipt on disk through both the update and the
            // rollback flush. Reopening a newer save must never pay it again.
            bool Apply(string key,Action<string,string> write)
            {
                try
                {
                    write(host,nextHost);
                    write(guest,nextGuest);
                    PlayerPrefs.Save();
                }
                catch(PlayerPrefsException)
                {
                    try
                    {
                        Restore(host,hadHost,priorHost);
                        Restore(guest,hadGuest,priorGuest);
                        PlayerPrefs.Save();
                        Clear(key);
                    }
                    catch(PlayerPrefsException)
                    {
                        // Leave the durable record for recovery at next load.
                        Debug.LogWarning("Could not finish saving the harbor. Reopen this voyage after checking storage.");
                    }
                    return false;
                }
                Clear(key);
                return true;
            }
            internal bool Commit(string prefix,Action<string,string> write=null)
            {
                if(!BelongsTo(prefix))return false;
                string pending=Key(prefix);
                if(PlayerPrefs.HasKey(pending))return false;
                try
                {
                    PlayerPrefs.SetString(pending,JsonUtility.ToJson(this));
                    PlayerPrefs.Save();
                }
                catch(PlayerPrefsException)
                {
                    Clear(pending);
                    return false;
                }
                return Apply(pending,write??PlayerPrefs.SetString);
            }
            internal static bool Recover(string prefix)
            {
                string key=Key(prefix);
                if(!PlayerPrefs.HasKey(key))return true;
                string raw=PlayerPrefs.GetString(key);
                try
                {
                    var t=JsonUtility.FromJson<HarborReceipt>(raw);
                    if(t!=null && t.BelongsTo(prefix) && t.ValidSnapshots(prefix) &&
                        Matches(t.host,t.hadHost,t.priorHost,t.nextHost) && Matches(t.guest,t.hadGuest,t.priorGuest,t.nextGuest))
                        return t.Apply(key,PlayerPrefs.SetString);
                }
                catch(ArgumentException) { }
                // A manually restored or newer profile takes precedence.
                // Retain the rejected record outside the active recovery key.
                try
                {
                    PlayerPrefs.SetString(key+".conflict",raw);
                    PlayerPrefs.Save();
                    Clear(key);
                }
                catch(PlayerPrefsException) { }
                return false;
            }
        }

        // During a transfer the normal inventory listener captures the exact
        // backpack that would have been saved, without touching PlayerPrefs.
        internal Action<string,string> StageCargoPack { get; private set; }
        bool TransferCargo(int index,bool deposit)
        {
            if(OnlineCargo!=null || StagingExhibit || writingSale || StageCargoPack!=null || health.IsDead)return false;
            var hold=Cargo;
            int revision=hold.revision,selected=inventory.SelectedIndex;
            var contents=new List<Boats.BoatPrefab.Cargo>(hold.contents);
            var slots=new InventorySlot[inventory.Slots.Count];
            for(int i=0;i<slots.Length;i++)
            {
                var slot=inventory.Slots[i];
                slots[i]=new InventorySlot(slot.Item,slot.Quantity,slot.Catches);
            }
            string packKey=null,packJson=null;
            bool rollback=true;
            StageCargoPack=(key,json)=>(packKey,packJson)=(key,json);
            try
            {
                if(!Boat.Transfer(hold,inventory,index,deposit))
                {
                    rollback=false;
                    return false;
                }
                hold.revision++;
                if(saveKey!=null)
                {
                    if(packKey==null || data.guideWorld!=DiveDisplay.SlotKey(DiveDisplay.SaveSlot))return false;
                    var receipt=HarborReceipt.Capture(saveKey,packKey,JsonUtility.ToJson(data),packJson);
                    receipt.backpack=true;
                    if(!receipt.Commit(data.guideWorld))return false;
                }
                rollback=false;
                return true;
            }
            catch(PlayerPrefsException){return false;}
            finally
            {
                try
                {
                    if(rollback)
                    {
                        hold.contents=contents;
                        hold.revision=revision;
                        inventory.ApplyNetworkSlots(slots,selected);
                    }
                }
                finally{StageCargoPack=null;}
            }
        }

        internal bool SaveWithCaptain(FishingProfile owner)
        {
            if(writingSale || owner && owner.writingSale)return false;
            if(!owner || owner==this || owner.saveKey==null || saveKey==null)
            {
                // At most one side has a profile on disk.
                var only=owner && owner.saveKey!=null?owner:this;
                if(only.saveKey==null)return true;
                try { only.SaveHarbor();return true; }
                catch(PlayerPrefsException){return false;}
            }
            string slot=DiveDisplay.SlotKey(DiveDisplay.SaveSlot);
            if(data.guideWorld!=slot || owner.data.guideWorld!=slot)return false;
            return HarborReceipt.Capture(owner.saveKey,saveKey,
                JsonUtility.ToJson(owner.data),JsonUtility.ToJson(data)).Commit(slot);
        }
    }
}

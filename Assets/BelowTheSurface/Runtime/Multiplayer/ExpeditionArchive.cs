using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Collections.Generic;
using BelowTheSurface.Player;
using UnityEngine;
using Steamworks;
using PlayFab;
using PlayFab.ClientModels;
using PlayFab.DataModels;

namespace BelowTheSurface.Multiplayer
{
    // Personal host checkpoints only. Never submit remote player records as this account's data.
    internal sealed class ExpeditionArchive : MonoBehaviour
    {
        [Serializable] internal class Snapshot
        {
            public int version=1, slot, seed, mode;
            public string owner, world, profile, inventory, cargo, second, rules, finalBoard, story, signal;
            public float elapsed;
            public uint app;
        }
        // Keep the exact v1 JSON shape for existing envelope checksums.
        [Serializable] internal sealed class SnapshotV2 : Snapshot { public int fieldbook; }
        [Serializable] class Envelope { public string revision, blob; }
        [Min(60)] public float cloudSeconds=300;
        SteamDiveLobby lobby;
        Callback<GetTicketForWebApiResponse_t> ticketCallback;
        HAuthTicket handle=HAuthTicket.Invalid;
        PlayFab.DataModels.EntityKey entity;
        string account, prefix, localRevision, pendingKey;
        int slot;
        bool uploading,privateStorage;
        uint appId;
        internal bool Suspended {get;private set;}
        internal string Notice {get;private set;}
        internal bool SendingReceipt {get;private set;}
        internal bool MayEnter=>appId==0 || appId==480 ||
            entity!=null && !Suspended && Notice==null && SameAccount();
        string receipt;
        internal bool CanRecover=>MayEnter && privateStorage && entity!=null && !uploading && SameAccount() && !lobby.Busy;
        float nextLocal,nextCloud,nextLogin;
        internal string Status { get; private set; }
        internal bool FreeSeas {get;private set;}
        internal int Requests {get;private set;}
        internal int PayloadBytes {get;private set;}
        internal void Connect(SteamDiveLobby steam,uint app,bool enableStorage)
        {
            lobby=steam;
            appId=app;
            privateStorage=enableStorage && app!=480 && app!=0;
            if(app==480 || app==0)
            {
                Status="Local saves · Steam test app";
                return;
            }
            PlayFabSettings.staticSettings.TitleId="11AE47";
            ticketCallback=Callback<GetTicketForWebApiResponse_t>.Create(Authenticate);
        }
        void Cancel()
        {
            if(handle!=HAuthTicket.Invalid) SteamUser.CancelAuthTicket(handle);
            handle=HAuthTicket.Invalid;
        }
        internal void Shutdown()
        {
            Cancel();
            ticketCallback?.Dispose();
            ticketCallback=null;
            entity=null;
        }
        // Show only player-facing notices. Never log details, tokens or identifiers.
        static string PublicReason(string value)
        {
            string s=(value??"").Replace('<','(').Replace('>',')').Replace('\n',' ').Replace('\r',' ').Trim();
            if(s.Length>190)s=s.Substring(0,187)+"…";
            return System.Text.RegularExpressions.Regex.Replace(s,@"(?:\d{1,3}\.){3}\d{1,3}|(?:[a-fA-F0-9]{0,4}:){2,}[a-fA-F0-9:]+","[private]");
        }
        internal static string SuspensionText(Dictionary<string,List<string>> details,DateTimeOffset now)
        {
            const string label="Multiplayer suspended";
            if(details!=null)
                foreach(var entry in details)
                {
                    string reason=PublicReason(entry.Key);
                    string when=entry.Value?.Count>0 ? entry.Value[0] : "";
                    if(DateTimeOffset.TryParse(when,System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.AssumeUniversal,out var end))
                        return $"{label} · {Math.Max(1,Math.Ceiling((end-now).TotalMinutes)):N0} min remaining · {reason}";
                    if(string.Equals(when,"Indefinite",StringComparison.OrdinalIgnoreCase))
                        return $"{label} indefinitely · {reason}";
                    if(reason.Length>0)return label+" · "+reason;
                }
            return label+" · Contact support for details";
        }
        internal static string WarningReceipt(UserDataRecord warning)
            =>string.IsNullOrWhiteSpace(warning?.Value) ? null :
                Hash128.Compute(warning.LastUpdated.ToUniversalTime().Ticks+"|"+warning.Value).ToString();

        internal void Acknowledge()
        {
            if(SendingReceipt || Notice==null || entity==null || !SameAccount() || Suspended)return;
            SendingReceipt=true;
            var target=entity;
            var id=receipt;
            Requests++;
            // A private read receipt only. This value can never grant an entitlement.
            PlayFabClientAPI.UpdateUserData(new UpdateUserDataRequest{
                Permission=UserDataPermission.Private,Data=new Dictionary<string,string>{{"WarningAck",id}}
            },result=>{
                SendingReceipt=false;
                if(target!=entity || receipt!=id || !SameAccount())return;
                Notice=receipt=null;
                Status="Account notice acknowledged";
            },err=>{
                SendingReceipt=false;
                if(target!=entity)return;
                if(err.Error==PlayFabErrorCode.AccountBanned || err.Error==PlayFabErrorCode.NotAuthenticated ||
                    err.Error==PlayFabErrorCode.InvalidSessionTicket)Error(err);
                else Status="Receipt unavailable · Try again";
            });
        }

        void Error(PlayFabError error)
        {
            uploading=false;
            nextCloud=Time.unscaledTime+60;
            Suspended=error.Error==PlayFabErrorCode.AccountBanned;
            Status=Suspended ? SuspensionText(error.ErrorDetails,DateTimeOffset.UtcNow) :
                "Cloud unavailable · Keeping local saves";
            if(Suspended || error.Error==PlayFabErrorCode.NotAuthenticated || error.Error==PlayFabErrorCode.InvalidSessionTicket)
            {
                FreeSeas=false;
                entity=null;
                Notice=receipt=null;
            }
            Debug.LogWarning("Expedition archive · "+error.Error);
        }
        bool SameAccount()=>lobby && lobby.Ready && account==lobby.Account;
        void Authenticate(GetTicketForWebApiResponse_t r)
        {
            if(r.m_hAuthTicket!=handle || handle==HAuthTicket.Invalid) return;
            if(!SameAccount() || r.m_eResult!=EResult.k_EResultOK || r.m_cubTicket<=0)
            { Cancel(); Status="Steam verification unavailable"; return; }
            Requests++;
            var loginTicket=handle;
            PlayFabClientAPI.LoginWithSteam(new LoginWithSteamRequest {
                SteamTicket=BitConverter.ToString(r.m_rgubTicket,0,r.m_cubTicket).Replace("-",""),
                TicketIsServiceSpecific=true, CreateAccount=true,
                InfoRequestParameters=new GetPlayerCombinedInfoRequestParams {
                    GetUserAccountInfo=true,GetUserReadOnlyData=true,GetUserData=true,
                    UserReadOnlyDataKeys=new List<string>{"StoryComplete","Warning"},
                    UserDataKeys=new List<string>{"WarningAck"}
                }
            }, result=>{
                if(loginTicket!=handle) return;
                Cancel();
                var info=result.InfoResultPayload?.AccountInfo;
                if(!SameAccount() || info?.SteamInfo?.SteamId!=account || result.EntityToken?.Entity==null)
                { Status="Steam identity mismatch · Cloud paused"; return; }
                entity=new PlayFab.DataModels.EntityKey{Id=result.EntityToken.Entity.Id,Type=result.EntityToken.Entity.Type};
                Suspended=false;
                Status="PlayFab connected";
                var flags=result.InfoResultPayload.UserReadOnlyData;
                var reads=result.InfoResultPayload.UserData;
                FreeSeas=flags!=null && flags.TryGetValue("StoryComplete",out var done) && done.Value=="1";
                Notice=receipt=null;
                if(flags!=null && flags.TryGetValue("Warning",out var warning) && WarningReceipt(warning) is string id &&
                    (reads==null || !reads.TryGetValue("WarningAck",out var ack) || ack.Value!=id))
                {
                    receipt=id;
                    Notice=PublicReason(warning.Value);
                }
                var name=SteamDiveLobby.CleanName(SteamFriends.GetPersonaName());
                if(name.Length>=3 && name.Length<=25 && name!=info.TitleInfo?.DisplayName)
                {
                    Requests++;
                    PlayFabClientAPI.UpdateUserTitleDisplayName(new UpdateUserTitleDisplayNameRequest{DisplayName=name},
                        _=>{},e=>Debug.LogWarning("Display name unchanged · "+e.Error));
                }
            },e=>{if(handle==loginTicket){Cancel();Error(e);}});
        }
        static bool ValidHold(string json)
        {
            if(string.IsNullOrEmpty(json) || !json.Contains("\"contents\""))return false;
            try { return JsonUtility.FromJson<Boats.BoatPrefab.Hold>(json)?.contents!=null; }
            catch(ArgumentException){return false;}
        }

        internal static bool ReadableHold(string key)=>!PlayerPrefs.HasKey(key) || ValidHold(PlayerPrefs.GetString(key));

        // Restore into a new generation. Publish the pointer only after a complete read-back.
        internal static bool RestoreEmpty(Snapshot data,string owner,uint app,int selected,string revision)
        {
            if(data==null || data.version!=(data is SnapshotV2?2:1) || data.owner!=owner || string.IsNullOrEmpty(owner) ||
                data.app!=app || app==0 || data.slot!=selected || data.mode<0 || data.mode>3 ||
                !float.IsFinite(data.elapsed) || data.elapsed<0 || DiveDisplay.HasWorld(selected) ||
                !Guid.TryParseExact(data.world,"N",out _) || Hash128.Compute(JsonUtility.ToJson(data)).ToString()!=revision)
                return false;
            var old=DiveDisplay.SlotKey(selected);
            foreach(string suffix in new[]{".inventory",".inventory.count",".inventory.value",".fieldbook",
                ".rules",".harbor.pending",".profile.coop.steam."+owner})
                if(PlayerPrefs.HasKey(old+suffix))return false;
            foreach(int n in DiveDisplay.WorldSlots)
                if(PlayerPrefs.GetString(DiveDisplay.SlotKey(n)+".worldId")==data.world)return false;

            var generation="."+Guid.NewGuid().ToString("N");
            var root=DiveDisplay.SlotRoot(selected);
            var key=root+generation;
            var json=Inventory.FishingProfile.RecoveredProfile(data.profile,key);
            if(json==null || Inventory.FishingProfile.SavedInventory(data.inventory)==null)return false;
            foreach(string hold in new[]{data.cargo,data.second})
                if(!string.IsNullOrEmpty(hold) && !ValidHold(hold))return false;

            void Stage(string suffix,string text)
            {
                if(string.IsNullOrEmpty(text))return;
                PlayerPrefs.SetString(key+suffix,text);
                if(PlayerPrefs.GetString(key+suffix)!=text)throw new IOException();
            }
            Stage(".profile.owner",owner);
            Stage(".profile.coop.steam."+owner,json);
            Stage(".inventory.steam.host",data.inventory);
            Stage(".inventory.cargo",data.cargo);
            Stage(".inventory.second.cargo",data.second);
            Stage(".worldId",data.world);
            Stage(".cloudRevision",revision);
            Stage(".origin",app.ToString());
            Stage(".rules",data.rules);
            Stage(".competition.final",data.finalBoard);
            Stage(".mission",data.story);
            Stage(".mission.signal",data.signal);
            if(data is SnapshotV2 current && current.fieldbook!=0)
                PlayerPrefs.SetInt(key+".fieldbook",current.fieldbook);
            PlayerPrefs.SetFloat(key+".competition",data.elapsed);
            PlayerPrefs.SetInt(key+".inventory.used",1);
            PlayerPrefs.SetInt(key+".shelfSeed",data.seed);
            PlayerPrefs.SetInt(key+".mode",data.mode);
            PlayerPrefs.Save();
            if(PlayerPrefs.GetInt(key+".inventory.used")!=1 || PlayerPrefs.GetInt(key+".shelfSeed")!=data.seed ||
                PlayerPrefs.GetInt(key+".mode")!=data.mode || PlayerPrefs.GetFloat(key+".competition")!=data.elapsed ||
                data is SnapshotV2 staged && PlayerPrefs.GetInt(key+".fieldbook")!=staged.fieldbook ||
                DiveDisplay.SlotKey(selected)!=old || DiveDisplay.HasWorld(selected))return false;
            PlayerPrefs.SetString(root+".generation",generation);
            PlayerPrefs.Save();
            return true;
        }

        internal void Recover(int selected,Action<string> finish)
        {
            if(!CanRecover || Array.IndexOf(DiveDisplay.WorldSlots,selected)<0){finish("Cloud recovery unavailable");return;}
            var target=entity;
            string original=DiveDisplay.SlotKey(selected);
            uploading=true;
            Requests++;
            PlayFabDataAPI.GetObjects(new GetObjectsRequest{Entity=target,EscapeObject=true},result=>{
                uploading=false;
                try
                {
                    if(!CanRecover || target!=entity || original!=DiveDisplay.SlotKey(selected))
                    {finish("Account or slot changed. Recovery cancelled.");return;}
                    if(result.Objects==null || !result.Objects.TryGetValue("expedition_"+selected,out var item))
                    {finish("No cloud save in this slot.");return;}
                    var envelope=JsonUtility.FromJson<Envelope>(item.EscapedDataObject);
                    var snapshot=Unpack(envelope.blob);
                    if(!DiveDisplay.SupportsMode(selected,snapshot.mode) ||
                        !RestoreEmpty(snapshot,account,appId,selected,envelope.revision))
                    {finish("Save conflict or invalid backup. Local world preserved.");return;}
                    finish("Recovered host world. Choose Continue to play.");
                }
                catch(Exception){finish("Could not verify this backup. Original slot retained.");}
            },error=>{Error(error);finish("Recovery unavailable. Try again later.");});
        }

        internal void Begin(int selected)
        {
            if(!lobby || !lobby.Ready || !lobby.Hosting) return;
            if(account!=null && account!=lobby.Account) return;
            pendingKey=null;
            string key=DiveDisplay.SlotKey(selected);
            if(PlayerPrefs.GetString(key+".profile.owner")!=lobby.Account) return;
            account=lobby.Account;
            prefix=key;
            slot=selected;
            if(!PlayerPrefs.HasKey(key+".worldId"))
            {
                PlayerPrefs.SetString(key+".worldId",Guid.NewGuid().ToString("N"));
                // Historic worlds were authored against Spacewar. Never assume a production origin.
                bool fresh=!PlayerPrefs.HasKey(key+".inventory.steam.host") &&
                    !PlayerPrefs.HasKey(key+".profile.coop.steam."+account) &&
                    !PlayerPrefs.HasKey(key+".profile.steam.host");
                PlayerPrefs.SetString(key+".origin",fresh?appId.ToString():"480");
                PlayerPrefs.Save();
            }
            localRevision=null;
            nextCloud=nextLocal=Time.unscaledTime+60;
        }
        internal static string Pack(string json)
        {
            using var output=new MemoryStream();
            using(var zip=new GZipStream(output,System.IO.Compression.CompressionLevel.Fastest,true))
            {
                var bytes=Encoding.UTF8.GetBytes(json);
                zip.Write(bytes,0,bytes.Length);
            }
            return Convert.ToBase64String(output.ToArray());
        }
        internal static string Decode(string data,int limit=4194304)
        {
            if(string.IsNullOrEmpty(data) || data.Length>6000000) throw new InvalidDataException();
            using var input=new MemoryStream(Convert.FromBase64String(data));
            using var zip=new GZipStream(input,CompressionMode.Decompress);
            using var decoded=new MemoryStream();
            var buffer=new byte[4096];
            int n;
            while((n=zip.Read(buffer,0,buffer.Length))>0)
            {
                if(decoded.Length+n>limit) throw new InvalidDataException();
                decoded.Write(buffer,0,n);
            }
            return Encoding.UTF8.GetString(decoded.ToArray());
        }
        internal static Snapshot Unpack(string data)
        {
            string json=Decode(data);
            Snapshot snapshot=JsonUtility.FromJson<SnapshotV2>(json);
            if(snapshot?.version==1)snapshot=JsonUtility.FromJson<Snapshot>(json);
            if(snapshot==null || snapshot.version is not (1 or 2) || !Guid.TryParseExact(snapshot.world,"N",out _) ||
                string.IsNullOrEmpty(snapshot.owner) || string.IsNullOrEmpty(snapshot.profile)) throw new InvalidDataException();
            return snapshot;
        }
        internal void Soon()
        {
            // Coalesce purchases and give gameplay a frame to persist the complete transaction.
            float when=Time.unscaledTime+5;
            nextLocal=Mathf.Min(nextLocal,when);
            nextCloud=Mathf.Min(nextCloud,when);
        }
        internal void Flush(bool leaving)
        {
            if(prefix==null) return;
            try
            {
                var key=prefix;
                if(PlayerPrefs.GetString(key+".profile.owner")!=account ||
                    !Guid.TryParseExact(PlayerPrefs.GetString(key+".worldId"),"N",out _)) return;
                uint.TryParse(PlayerPrefs.GetString(key+".origin"),out uint origin);
                var snap=new SnapshotV2 {version=2,owner=account,slot=slot,app=origin,fieldbook=PlayerPrefs.GetInt(key+".fieldbook"),
                    rules=PlayerPrefs.GetString(key+".rules"),elapsed=PlayerPrefs.GetFloat(key+".competition"),
                    signal=PlayerPrefs.GetString(key+".mission.signal"),story=PlayerPrefs.GetString(key+".mission"),finalBoard=PlayerPrefs.GetString(key+".competition.final"),
                    world=PlayerPrefs.GetString(key+".worldId"),
                    seed=PlayerPrefs.GetInt(key+".shelfSeed"),mode=PlayerPrefs.GetInt(key+".mode"),
                    profile=PlayerPrefs.GetString(key+".profile.coop.steam."+account),
                    inventory=PlayerPrefs.GetString(key+".inventory.steam.host"),
                    cargo=PlayerPrefs.GetString(key+".inventory.cargo"),second=PlayerPrefs.GetString(key+".inventory.second.cargo")};
                // A damaged local record must not evict a good backup.
                if(Inventory.FishingProfile.RecoveredProfile(snap.profile,key)==null ||
                    Inventory.FishingProfile.SavedInventory(snap.inventory)==null ||
                    !ReadableHold(key+".inventory.cargo") || !ReadableHold(key+".inventory.second.cargo"))return;
                var json=JsonUtility.ToJson(snap);
                string revision=Hash128.Compute(json).ToString();
                if(localRevision!=revision)
                {
                    var dir=Path.Combine(Application.persistentDataPath,"ExpeditionBackups");
                    Directory.CreateDirectory(dir);
                    var path=Path.Combine(dir,snap.world+".bts");
                    string blob=Pack(json);
                    File.WriteAllText(path+".tmp",blob);
                    if(JsonUtility.ToJson(Unpack(File.ReadAllText(path+".tmp")))!=json) throw new InvalidDataException();
                    if(File.Exists(path)) File.Replace(path+".tmp",path,path+".bak");
                    else File.Move(path+".tmp",path);
                    localRevision=revision;
                    pendingKey=key;
                }
                PlayerPrefs.Save();
                if(leaving || Time.unscaledTime>=nextCloud) Sync();
            }
            catch(Exception e){ Debug.LogWarning("Checkpoint retained · "+e.GetType().Name); }
            finally { if(leaving) prefix=null; }
        }

        void Sync()
        {
            if(!MayEnter || !privateStorage || uploading || pendingKey==null || entity==null || !SameAccount()) return;
            if(PlayerPrefs.GetString(pendingKey+".origin")!=appId.ToString()){pendingKey=null;return;}
            string key=pendingKey, ack=key+".cloudRevision",rev=localRevision;
            if(PlayerPrefs.GetString(ack)==rev){pendingKey=null;return;}
            string name="expedition_"+slot;
            string world=PlayerPrefs.GetString(key+".worldId");
            if(!Guid.TryParseExact(world,"N",out _)) return;
            var blob=File.ReadAllText(Path.Combine(Application.persistentDataPath,"ExpeditionBackups",world+".bts"));
            var snapshot=Unpack(blob);
            if(snapshot.owner!=account || snapshot.app!=appId || snapshot.world!=world ||
                Hash128.Compute(JsonUtility.ToJson(snapshot)).ToString()!=rev)return;
            var payload=JsonUtility.ToJson(new Envelope{revision=rev,blob=blob});
            nextCloud=Time.unscaledTime+Mathf.Max(60,cloudSeconds);
            if(payload.Length>9800){Status="Checkpoint too large · Local backup saved";return;}
            uploading=true;
            Requests++;
            var target=entity;
            PlayFabDataAPI.GetObjects(new GetObjectsRequest{Entity=target,EscapeObject=true},response=>{
                uploading=false;
                if(!SameAccount() || target!=entity) return;
                if(response.Objects!=null && response.Objects.TryGetValue(name,out var obj))
                {
                    Envelope prior;
                    try { prior=JsonUtility.FromJson<Envelope>(obj.EscapedDataObject); }
                    catch(Exception){Status="Cloud backup unreadable · Local copy retained";return;}
                    if(prior?.revision==rev && prior.blob==blob){PlayerPrefs.SetString(ack,rev);return;}
                    if(string.IsNullOrEmpty(prior?.revision) || prior.revision!=PlayerPrefs.GetString(ack))
                    { Status="Cloud conflict · Both copies retained"; return; }
                }
                uploading=true;
                Requests++;
                PayloadBytes+=payload.Length;
                PlayFabDataAPI.SetObjects(new SetObjectsRequest{Entity=target,ExpectedProfileVersion=response.ProfileVersion,
                    Objects=new List<SetObject>{new SetObject{ObjectName=name,EscapedDataObject=payload}}},
                    saved=>{
                        uploading=false;
                        if(!SameAccount() || target!=entity || saved.SetResults==null ||
                            !saved.SetResults.Exists(x=>x.ObjectName==name && x.SetResult==OperationTypes.Created) &&
                            !saved.SetResults.Exists(x=>x.ObjectName==name && x.SetResult==OperationTypes.Updated))
                        {Status="Upload not acknowledged · Local copy retained";return;}
                        PlayerPrefs.SetString(ack,rev);PlayerPrefs.Save();Status="Cloud backup saved";
                    },Error);
            },Error);
        }
        void Update()
        {
            float now=Time.unscaledTime;
            if(ticketCallback!=null && lobby && lobby.Ready && now>=nextLogin && entity==null)
            {
                nextLogin=now+90;
                if(account!=null && account!=lobby.Account){Status="Steam account changed · Restart to connect";return;}
                Cancel();
                account=lobby.Account;
                handle=SteamUser.GetAuthTicketForWebApi("AzurePlayFab");
                if(!Suspended)Status="Verifying Steam account";
            }
            if(prefix!=null && now>=nextLocal){nextLocal=now+60;Flush(false);}
        }
    }
}

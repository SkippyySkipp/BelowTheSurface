using System;
using Steamworks;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    internal enum DockRight { Unconfigured,Unavailable,Absent,Install,Active }
    internal enum CampaignRead { Unavailable,Empty,Current,Previous,Unreadable }
    internal interface IHarborPass
    {
        DockRight Read(int index,out ulong user);
        ulong Observer { get; }
    }
    internal sealed partial class SteamDiveLobby : IHarborPass
    {
        // No commerce or install calls. Populate only from an approved Steam partner configuration.
        static readonly uint[] PackApps=new uint[10];
        ulong IHarborPass.Observer
        {
            get
            {
                try
                {
                    // Steam can supply a valid local identity in offline mode.
                    // Identity alone never permits a campaign.
                    if(!initialized)return 0;
                    var user=SteamUser.GetSteamID();
                    return user.IsValid()?user.m_SteamID:0;
                }
                catch(Exception){return 0;}
            }
        }
        DockRight IHarborPass.Read(int index,out ulong user)
        {
            user=0;
            if(index<0 || index>=PackApps.Length || PackApps[index]==0)return DockRight.Unconfigured;
            if(!initialized)return DockRight.Unavailable;
            try
            {
                if(SteamUtils.GetAppID().m_AppId is 0 or 480)return DockRight.Unconfigured;
                var account=SteamUser.GetSteamID();
                if(!account.IsValid())return DockRight.Unavailable;
                user=account.m_SteamID;
                var app=new AppId_t(PackApps[index]);
                bool owned=SteamApps.BIsSubscribedApp(app);
                if(!owned)return Ready?DockRight.Absent:DockRight.Unavailable;
                return SteamApps.BIsDlcInstalled(app)?DockRight.Active:DockRight.Install;
            }
            catch(Exception){user=0;return DockRight.Unavailable;}
        }
    }

    internal sealed class TidalShelf
    {
        internal const int Count=10;
        internal static readonly string[] Titles={"The Walking Harbor","Wild Hearts of the Deep","Above the Storm","The City at Two Tides","The Leviathan Within","Lantern Keepers","Saltglass Grand Oceanarium","The Breaker’s Yard","Deep Current Pictures","The Midnight Express"};
        internal static readonly int[] Cents={1999,1499,1799,1999,1499,1299,1999,1499,1299,1799};
        internal static readonly string[] Jobs={
            "Plant six feet across a fault. Fold canvas, shift ballast and carry the market to a new reef.",
            "Move with the migration. Hide among coral, feel a buried meal and listen for a passage.",
            "Ride a canvas airship into the crater lakes. Trim for wind, lower your basket and camp.",
            "Move between a busy harbor and its drowned streets. Leave a message in a tower.",
            "Follow the pulse of a living passage. Ease a lost calf past each breath.",
            "Rebuild the beacon. Compare bearings, intervals and reflections before answering a call.",
            "Build a gallery for changing audiences. Check the sightlines at a child’s height.",
            "Lift a ballroom intact or strip it for clockwork. Sell the load or build a monument.",
            "Scout a location, direct a wildlife short and premiere your own cut at the harbor.",
            "Restore three carriages, choose a night service and follow a passenger to a sunken stop."
        };
        internal static readonly string[] Roles={"Footing, market and ballast","Camouflage, sonar and migration","Helm, rigging and basket","Surveyor and timekeeper","Probe and diagnostics","Lookout and rescue","Design and guide","Crane, survey and cutting","Lens, lights and direction","Conductor and passengers"};
        internal static string Label(DockRight state)=>state switch
        {
            DockRight.Active=>"Installed",DockRight.Absent=>"License unavailable",DockRight.Install=>"Install in Steam",
            DockRight.Unconfigured=>"Local preview only",_=>"Verification unavailable"
        };
        readonly IHarborPass authority;
        internal TidalShelf(IHarborPass service){authority=service;}
        internal DockRight Check(int index,out ulong user)
        {
            user=0;
            if(index is <0 or >=Count || authority==null)return DockRight.Unavailable;
            // An identity change while reading the license invalidates the answer.
            // Never let a previous player's response select the next player's files.
            ulong before=Observer;
            var result=authority.Read(index,out ulong account);
            if(result is DockRight.Unavailable or DockRight.Unconfigured)return result;
            if(before==0 || before!=account || before!=Observer)return DockRight.Unavailable;
            if(result==DockRight.Active)user=account;
            return result;
        }
        internal static string Root(ulong user,int index)=>"BelowTheSurface.Archipelago.v1."+user+"."+index+".";
        // A local collection of illustrated sightings. It neither grants
        // access nor depends on the host's world slot or license.
        internal ulong Observer=>authority?.Observer??0;
        internal int Pages(ulong reader)
        {
            if(reader==0 || reader!=Observer)return 0;
            int bits=PlayerPrefs.GetInt(Root(reader,1)+"notes");
            return (bits&~511)==0?bits:0;
        }
        internal int Studies(ulong reader)
        {
            // Keep the original nine page bits readable by older builds.
            int pages=Pages(reader);
            if(pages==0)return 0;
            int bits=PlayerPrefs.GetInt(Root(reader,1)+"sketches");
            return (bits&~511)==0?bits&pages:0;
        }
        internal sealed class Watch
        {
            readonly TidalShelf shelf;
            ulong reader;
            int seed,round,leg,version;
            internal Watch(TidalShelf shelf,PackRun run)
            {
                this.shelf=shelf;
                if(run.game==1 && !run.trial)reader=shelf.Observer;
                Remember(run);
            }
            void Remember(PackRun run){seed=run.seed;round=run.round;leg=run.leg;version=run.version;}
            internal bool Observe(PackRun run)
            {
                if(reader==0 || run==null || version>=run.version)return false;
                if(reader!=shelf.Observer){reader=0;return false;}
                if(run.game!=1 || run.trial || !run.Sane)return false;
                bool saw=run.seed==seed && run.round==round && run.version>version && run.leg==leg+1;
                Remember(run);
                int page=run.LastObservation;
                if(!saw || !run.WildPage(page) || reader!=shelf.Observer)return false;
                int mark=1<<page;
                int saved=shelf.Pages(reader),more=saved|mark;
                // A host's older sketches are visible to the crew, but only
                // the event just witnessed can enter a personal reader.
                int studies=shelf.Studies(reader);
                bool sketch=run.LastStudy && run.HasStudy(page) && (studies&mark)==0;
                if(more==saved && !sketch || reader!=shelf.Observer)return false;
                try
                {
                    string key=Root(reader,1);
                    if(more!=saved)PlayerPrefs.SetInt(key+"notes",more);
                    if(sketch)PlayerPrefs.SetInt(key+"sketches",studies|mark);
                    PlayerPrefs.Save();
                    return true;
                }
                catch(PlayerPrefsException){return false;}
            }
        }
        internal bool Permit(PackRun run,ulong owner)
        {
            if(run==null || run.game is <0 or >=Count)return false;
            return run.trial ? owner==0 && run.Sane :
                owner>0 && Check(run.game,out var account)==DockRight.Active && account==owner;
        }
        internal PackRun Begin(int game,bool trial,int model,out ulong owner)
        {
            owner=0;
            if(game is <0 or >=Count || model is <0 or >26)return null;
            if(!trial && Check(game,out owner)!=DockRight.Active)return null;
            return new PackRun{game=game,trial=trial,model=model,seed=31+game*83+model*7,version=1};
        }
        internal bool ResumeWorld(PackRun[] book,ulong owner,ref PackRun run)
        {
            if(run==null || run.trial || !run.Sane || !Permit(run,owner))return false;
            if(book==null || book.Length<=run.game || book[run.game]==null)return true;
            var saved=book[run.game];
            // Unity can materialize empty inline array slots as zeroed
            // objects. Only the exact empty default is safe to replace.
            if(saved.version==0 && JsonUtility.ToJson(saved)==JsonUtility.ToJson(new PackRun()))return true;
            if(saved.game!=run.game || saved.WorldCheckpoint() is not PackRun restored)return false;
            run=restored;
            return true;
        }
        static PackRun Decode(int game,string text)
        {
            if(text.Length is <2 or >4096)return null;
            try
            {
                var run=JsonUtility.FromJson<PackRun>(text);
                run?.OpenPark();
                return run!=null && !run.trial && run.game==game && run.Sane && run.done==(run.leg==run.Span)?run:null;
            }
            catch(ArgumentException){return null;}
        }
        // The v1 key is still the current campaign. Keep one prior validated
        // checkpoint per pack outside all world slots. Reads never rewrite it.
        static CampaignRead Read(int game,string key,out PackRun run)
        {
            run=Decode(game,PlayerPrefs.GetString(key,""));
            if(run!=null)return CampaignRead.Current;
            run=Decode(game,PlayerPrefs.GetString(key+".previous",""));
            if(run!=null)return CampaignRead.Previous;
            return PlayerPrefs.HasKey(key) || PlayerPrefs.HasKey(key+".previous")?
                CampaignRead.Unreadable:CampaignRead.Empty;
        }
        internal CampaignRead Campaign(int game,out ulong owner,out PackRun run)
        {
            run=null;
            if(Check(game,out owner)!=DockRight.Active)return CampaignRead.Unavailable;
            return Read(game,Root(owner,game)+"voyage",out run);
        }
        internal PackRun Restore(int game,out ulong owner)
        {
            Campaign(game,out owner,out var run);
            return run;
        }
        internal bool Save(PackRun run,ulong owner)
        {
            if(run==null || run.trial || !run.Sane || run.done!=(run.leg==run.Span) || !Permit(run,owner))return false;
            string key=Root(owner,run.game)+"voyage";
            string text=JsonUtility.ToJson(run);
            if(text.Length>4096)return false;
            var state=Read(run.game,key,out var stored);
            if(state==CampaignRead.Unreadable)return false;
            // A stale UI cannot roll back already signed work.
            // Bits 4, 9 and 14 encode the latest lead. The other four
            // marks per page and the six recorded endings are permanent.
            if(stored!=null && (stored.version>run.version || (stored.stamps&~run.stamps)!=0 ||
                (stored.regionBook&~run.regionBook&0x3def)!=0 || (stored.outerBook&~run.outerBook&0x3def)!=0 ||
                (stored.outerLog&~run.outerLog&63)!=0 || stored.driftTrips>run.driftTrips ||
                stored.driftStars>run.driftStars))return false;
            try
            {
                if(state==CampaignRead.Current)
                {
                    string previous=PlayerPrefs.GetString(key);
                    if(previous==text){PlayerPrefs.Save();return true;}
                    PlayerPrefs.SetString(key+".previous",previous);
                }
                PlayerPrefs.SetString(key,text);
                PlayerPrefs.Save();return true;
            }
            catch(PlayerPrefsException){return false;}
        }
        internal bool Plan(int game,int slot,out int design,int value=-1,ulong? displayedAccount=null)
        {
            design=-1;
            if(slot is <0 or >5 || value is < -1 or >26 || Check(game,out var account)!=DockRight.Active ||
                displayedAccount.HasValue && displayedAccount.Value!=account)return false;
            string key=Root(account,game)+"design"+slot;
            if(value>=0)
            {
                try{PlayerPrefs.SetInt(key,value);PlayerPrefs.Save();}
                catch(PlayerPrefsException){return false;}
            }
            design=PlayerPrefs.GetInt(key,-1);
            return design is >=0 and <=26;
        }
        internal static string Export(int game,int model)=>game is >=0 and <Count && model is >=0 and <27?
            "BTS-"+(game+171)+"-"+model.ToString("D2",System.Globalization.CultureInfo.InvariantCulture):"";
        internal static bool Import(int game,string text,out int model)
        {
            model=-1;
            if(game is <0 or >=Count || text==null || text.Length!=10)return false;
            for(int i=0;i<27;i++)if(Export(game,i)==text){model=i;return true;}
            return false;
        }
    }
}

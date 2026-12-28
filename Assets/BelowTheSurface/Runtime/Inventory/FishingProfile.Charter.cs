using System;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    // The voyage owns the chart. The diver owns the instrument, claim and deadline.
    // Keep the staked item in its original rack cell and reject mutations by ticket.
    [Serializable] internal sealed class Charter
    {
        public const int Lease=6400,Seconds=720;
        internal static readonly Vector3 Hall=new(0,0,19.48f);
        internal static readonly Vector3 Table=Hall+Vector3.up*1.42f;
        public bool licensed,insured,starling,usingStarling;
        internal bool Equipped=>starling && usingStarling;
        internal bool Ready(HarborLog h)=>licensed && fullReturns>0 && h.coil && h.sounding==127;
        public int revision,world,ticket,part,grade,stops,fullReturns,returns;
        public long deadline;
        public string receipt;
        internal bool Underway=>ticket>0;
        internal int Earned=>stops switch{1=>390,2=>1050,3=>2400,_=>0};
        internal static int Cover(int worth)=>Math.Min(260,worth*3/4);
        internal static int Cost(int worth)=>Math.Max(1,(Cover(worth)+3)/4);
        internal static string Need(HarborLog h)=>h.Tier<2?"Upgrade to the second home.":
            !h.reefRead?"Record Harp Reef.":h.Cabinet.installed!=7?"Mount the three fossil pieces at home.":
            h.commissions<=0?"Repair the Stillwater light.":h.recorder!=3?"Read the Kestrel recorder.":
            h.railPass!=4?"Finish the Brine End crossing.":h.mail!=4?"Deliver the Halcyon mail.":null;
        internal static bool Mapped(FarSound s)=>s is {revision:>0} && s.derrick!=default && s.railway!=default && s.strip!=default;
        internal int Next=>stops switch{0=>5,1=>10,2=>16,_=>31};
        internal string Job=>stops switch{0=>"Kestrel west pump",1=>"Brine End clock",2=>"Halcyon cockpit",_=>"Chart table"};
        internal static Vector3 Fix(FarSound s,int target)=>target switch
        {
            5=>s.derrick+FarSound.PumpTargets[0],10=>s.railway+FarSound.SaltStops[0],
            16=>s.strip+FarSound.Mail[2],_=>s.quay+Table
        };
        internal string Clock(long now)
        {
            long left=Math.Max(0,deadline-now);
            return $"{left/60}:{left%60:00}";
        }
        internal bool Match(RecoveredPart stake)=>stake!=null && stake.ticket==ticket && stake.part==part && stake.grade==grade;
    }

    internal sealed partial class HarborLog
    {
        public Charter charter;
        internal Charter Office=>charter??=new Charter();
        internal bool Bound(int ticket)=>ticket>0 && charter?.ticket==ticket;
    }

    public sealed partial class FishingProfile
    {
        const string LogUnwritten="Could not save the voyage. Check storage and try again.";
#if UNITY_EDITOR
        // Only the isolated editor fixture interrupts a write at these boundaries.
        internal Action<bool> VoyageWriteBoundary;
#endif
        // A failed flush can leave the new string in PlayerPrefs' in-memory
        // cache. Restore that cache as well as the diver before another save.
        bool CommitVoyage(Action revert)
        {
            if(writingSale || StagingExhibit){revert();return false;}
            if(saveKey==null)return true;
            bool staged=false;
            string prior=null;
            try
            {
                if(PlayerPrefs.HasKey(saveKey))prior=PlayerPrefs.GetString(saveKey);
#if UNITY_EDITOR
                VoyageWriteBoundary?.Invoke(false);
#endif
                PlayerPrefs.SetString(saveKey,JsonUtility.ToJson(data));
                staged=true;
#if UNITY_EDITOR
                VoyageWriteBoundary?.Invoke(true);
#endif
                PlayerPrefs.Save();
                return true;
            }
            catch(Exception failure)
            {
                revert();
                if(staged)
                {
                    try
                    {
                        if(prior==null)PlayerPrefs.DeleteKey(saveKey);
                        else PlayerPrefs.SetString(saveKey,prior);
                        PlayerPrefs.Save();
                    }
                    catch(PlayerPrefsException){Debug.LogWarning("Voyage rollback could not be flushed. Check storage before reopening.");}
                }
                if(failure is not PlayerPrefsException)throw;
                return false;
            }
        }
        Charter pendingClose;
        float retryClose;
        bool pendingLoss;

        internal string FitMeter(int revision,bool unlock)
        {
            var h=Harbor;
            var r=h.Office;
            if(OnlineGearPurchase!=null || FixedMarket || revision!=r.revision || !h.coil || unlock==r.starling)return null;
            if(unlock && !r.Ready(h))return "Record the sun glass and return with all three traces first.";
            var prior=(r.starling,r.usingStarling,r.revision);
            r.starling=true;
            r.usingStarling=unlock || !r.usingStarling;
            r.revision++;
            if(!CommitVoyage(()=>(r.starling,r.usingStarling,r.revision)=prior))return LogUnwritten;
            return r.usingStarling?"Starling fitted. Sight along the dial for a condition reading.":"Standard detector fitted.";
        }

        internal bool CanSailCircuit(FarSound region)=>Charter.Mapped(region) && CanReach(Charter.Fix(region,5)) &&
            CanReach(Charter.Fix(region,10)) && CanReach(Charter.Fix(region,16));
        internal string SignCharter(FarSound region,int rev,int op,int token,long now)
        {
            var h=Harbor;
            var r=h.Office;
            if(r.revision!=rev || FixedMarket || OnlineGearPurchase!=null || OnlineCargo!=null ||
                r.Underway || !Charter.Mapped(region) || health.IsDead || AtHarbor || OverLimit)return null;
            if(op==3)
            {
                if(r.licensed || Charter.Need(h)!=null || Balance<Charter.Lease)return null;
                data.balance-=Charter.Lease;
                r.licensed=true;r.revision++;
                if(!CommitVoyage(()=>{data.balance+=Charter.Lease;r.licensed=false;r.revision--;}))return LogUnwritten;
                return "Charter recorded. Your archive and survey desk are open.";
            }
            if(op is not (4 or 5) || !r.licensed || !CanSailCircuit(region) || token<=0 || h.haul.Count==0 ||
                h.haul[0]?.ticket!=token || h.haul.FindAll(item=>item?.ticket==token).Count!=1)return null;
            var p=h.haul[0];
            if((uint)p.part>=PetrelSurvey.Names.Length || p.grade is <1 or >100)return null;
            int premium=op==5?Charter.Cost(p.Price):0;
            if(Balance<premium || now<=0 || now>long.MaxValue-Charter.Seconds)return null;
            var before=JsonUtility.ToJson(r);
            r.ticket=token;r.part=p.part;r.grade=p.grade;r.insured=op==5;
            r.world=region.seed;r.stops=0;r.deadline=now+Charter.Seconds;r.revision++;
            int priorPin=h.passagePin;
            h.passagePin=0;h.quayRevision++;
            data.balance-=premium;
            if(!CommitVoyage(()=>
            {
                h.passagePin=priorPin;h.quayRevision--;data.balance+=premium;
                JsonUtility.FromJsonOverwrite(before,r);
            }))return LogUnwritten;
            return $"Red line   ·   {p.Name} #{token} sealed. First stop   ·   {r.Job}";
        }
        internal string ReviewCharter(FarSound area,long now,bool dead,int op=0,int target=0,int rev=0)
        {
            var h=Harbor;
            var r=h.Office;
            if(!r.Underway || FixedMarket || OnlineGearPurchase!=null || OnlineCargo!=null)return null;
            if(pendingClose==r)
            {
                dead|=pendingLoss;
                if(op==0 && Time.unscaledTime<retryClose)return null;
            }
            bool due=now>=r.deadline;
            bool wrong=area is {revision:>0} && area.seed!=r.world;
            int index=h.haul.FindIndex(r.Match);
            // A duplicated ticket is ambiguous even if only one of its copies
            // has the original grade. Never pay for a loss and leave its twin.
            bool validPart=(uint)r.part<PetrelSurvey.Names.Length && r.grade is >=1 and <=100;
            bool voided=wrong || index<0 || !validPart || r.stops is <0 or >3 ||
                h.haul.FindIndex(item=>item?.ticket==r.ticket)!=h.haul.FindLastIndex(item=>item?.ticket==r.ticket);
            bool failed=dead || due;
            if(!voided && !failed)
            {
                if(op==0 || r.revision!=rev)return null;
                if(op is 6 or 7 && now<r.deadline-Charter.Seconds)
                    return "The clock is earlier than departure. Check the host clock before tracing or returning.";
                if(op==6)
                {
                    if(r.stops>=3 || target!=r.Next || !Charter.Mapped(area))return null;
                    r.stops++;r.revision++;
                    if(!CommitVoyage(()=>{r.stops--;r.revision--;}))return LogUnwritten;
                    return $"Trace {r.stops}/3   ·   Return for ${r.Earned}"+(r.stops==3?".":" or continue to "+r.Job+".");
                }
                if(op!=8 && !(op==7 && target==31 && Charter.Mapped(area)))return null;
            }
            // A missing record or mismatched world never pays replacement money.
            bool returned=!failed && !voided && op==7;
            bool consume=!voided && !returned;
            var part=index<0?null:h.haul[index];
            int payout=returned?r.Earned:!voided && failed && r.insured?Charter.Cover(part.Price):0;
            int refund=voided && validPart && r.insured?Charter.Cost(PetrelSurvey.Value(r.grade,r.part)):0;
            if(Balance>long.MaxValue-payout-refund || returned && data.earned>long.MaxValue-payout)return null;
            var before=JsonUtility.ToJson(r);
            if(consume)h.haul.RemoveAt(index);
            if(returned && r.stops>0)
            {
                if(r.returns<int.MaxValue)r.returns++;
                if(r.stops==3 && r.fullReturns<int.MaxValue)r.fullReturns++;
            }
            string result=voided?"Route unavailable. Seal released."+(refund>0?" Premium refunded.":""):
                returned?$"Returned #{r.ticket} with {r.stops} traces.":dead?"Diver lost.":due?"Time expired.":"Voyage abandoned.";
            if(consume)result+=$" Lost {part.Name} #{r.ticket}.";
            if(payout>0)result+=$"   +${payout}";
            r.ticket=0;r.deadline=0;r.stops=0;r.insured=false;r.receipt=result;r.revision++;
            data.balance+=payout+refund;
            data.earned+=returned?payout:0;
            if(!CommitVoyage(()=>
            {
                if(consume)h.haul.Insert(index,part);
                data.balance-=payout+refund;data.earned-=returned?payout:0;
                JsonUtility.FromJsonOverwrite(before,r);
            }))
            {
                // A full drive must not trigger a write every frame, or
                // turn an insured death into a successful return on respawn.
                pendingClose=r;pendingLoss=dead;retryClose=Time.unscaledTime+5;
                return LogUnwritten;
            }
            pendingClose=null;pendingLoss=false;
            if(payout+refund>0)Sold?.Invoke();
            return result;
        }
    }
}

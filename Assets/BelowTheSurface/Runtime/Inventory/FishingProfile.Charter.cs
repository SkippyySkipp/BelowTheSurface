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
        internal string FitMeter(int revision,bool unlock)
        {
            var h=Harbor;
            var r=h.Office;
            if(OnlineGearPurchase!=null || FixedMarket || revision!=r.revision || !h.coil || unlock==r.starling)return null;
            if(unlock && !r.Ready(h))return "Record the sun glass and return with all three traces first.";
            r.starling=true;
            r.usingStarling=unlock || !r.usingStarling;
            r.revision++;SaveHarbor();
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
                try{Save();}
                catch{data.balance+=Charter.Lease;r.licensed=false;r.revision--;throw;}
                return "Charter recorded. Your archive and survey desk are open.";
            }
            if(op is not (4 or 5) || !r.licensed || !CanSailCircuit(region) || token<=0 || h.haul.Count==0 ||
                h.haul[0].ticket!=token || h.haul.FindAll(item=>item?.ticket==token).Count!=1)return null;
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
            try{Save();}
            catch{h.passagePin=priorPin;h.quayRevision--;data.balance+=premium;JsonUtility.FromJsonOverwrite(before,r);throw;}
            return $"Red line   ·   {p.Name} #{token} sealed. First stop   ·   {r.Job}";
        }
        internal string ReviewCharter(FarSound area,long now,bool dead,int op=0,int target=0,int rev=0)
        {
            var h=Harbor;
            var r=h.Office;
            if(!r.Underway || FixedMarket || OnlineGearPurchase!=null)return null;
            bool due=now>=r.deadline;
            bool wrong=area is {revision:>0} && area.seed!=r.world;
            int index=h.haul.FindIndex(r.Match);
            bool voided=wrong || index<0;
            bool failed=dead || due;
            if(!voided && !failed)
            {
                if(op==0 || r.revision!=rev)return null;
                if(op==6)
                {
                    if(r.stops>=3 || target!=r.Next || !Charter.Mapped(area))return null;
                    r.stops++;r.revision++;
                    try{Save();}
                    catch{r.stops--;r.revision--;throw;}
                    return $"Trace {r.stops}/3   ·   Return for ${r.Earned}"+(r.stops==3?".":" or continue to "+r.Job+".");
                }
                if(op!=8 && !(op==7 && target==31 && Charter.Mapped(area)))return null;
            }
            // A missing record or mismatched world never pays replacement money.
            bool returned=!failed && !voided && op==7;
            bool consume=!voided && !returned;
            var part=index<0?null:h.haul[index];
            int payout=returned?r.Earned:!voided && failed && r.insured?Charter.Cover(part.Price):0;
            int refund=voided && r.insured?Charter.Cost(PetrelSurvey.Value(r.grade,r.part)):0;
            if(Balance>long.MaxValue-payout-refund)return null;
            var before=JsonUtility.ToJson(r);
            if(consume)h.haul.RemoveAt(index);
            if(returned && r.stops>0){r.returns++;if(r.stops==3)r.fullReturns++;}
            string result=voided?"Route unavailable. Seal released. Premium refunded.":
                returned?$"Returned #{r.ticket} with {r.stops} traces.":dead?"Diver lost.":due?"Time expired.":"Voyage abandoned.";
            if(consume)result+=$" Lost {part.Name} #{r.ticket}.";
            if(payout>0)result+=$"   +${payout}";
            r.ticket=0;r.deadline=0;r.stops=0;r.insured=false;r.receipt=result;r.revision++;
            data.balance+=payout+refund;
            data.earned+=returned?payout:0;
            try{Save();}
            catch
            {
                if(consume)h.haul.Insert(index,part);
                data.balance-=payout+refund;data.earned-=returned?payout:0;
                JsonUtility.FromJsonOverwrite(before,r);
                throw;
            }
            if(payout+refund>0)Sold?.Invoke();
            return result;
        }
    }
}

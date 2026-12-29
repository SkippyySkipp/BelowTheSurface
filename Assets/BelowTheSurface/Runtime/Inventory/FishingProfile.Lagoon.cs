using System;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    internal sealed partial class HarborLog
    {
        // The swimming envelope is measured in metres, using the catch itself.
        // Filtration adds beds for a school. It does not make the glass deeper.
        internal static float Limit(HousePlan plan,int index)
        {
            if(index==0)return plan.tier switch {1=>1.2f,2=>2.3f,3=>3.6f,4=>5.4f,_=>0};
            return Mathf.Floor(plan.tanks[index].Fit*10)*.1f;
        }
        internal float TankLimit(int target)=>target<0 || target>Plan.tanks.Length?0:Limit(Plan,Math.Max(0,target-1));
        internal static int Spaces(float length)=>length<=1.2f?1:length<=2.3f?2:length<=3.6f?4:length<=4.2f?8:16;
        internal int Room(int target)
        {
            if(target<0 || target>Plan.tanks.Length)return 0;
            int free=target==0?capacity:Plan.tanks[target-1].slots;
            foreach(var e in tank)
                if(e.aquarium>0 && (target==0 || target==e.aquarium))free-=Spaces(e.fish.length);
            return Math.Max(0,free);
        }
        internal int Fitting(int preferred,float length)
        {
            if(!float.IsFinite(length) || length<=0 || preferred<0 || preferred>Plan.tanks.Length ||
                tank.Count>=100 || Tier!=Plan.tier)return 0;
            for(int k=1;k<=Plan.tanks.Length;k++)
                if((preferred==0 || preferred==k) && length<=TankLimit(k) && Room(k)>=Spaces(length))return k;
            return 0;
        }
        internal string TankHint(int target,float length)
        {
            if(!float.IsFinite(length) || length<=0 || target<0 || target>Plan.tanks.Length)return "Check the fish and aquarium.";
            if(length>TankLimit(0))
            {
                for(int t=Tier+1;t<=4;t++)
                {
                    var larger=HousePlan.Get(t);
                    if(larger!=null && length<=Limit(larger,0))return $"Needs {larger.name}   ·   {length:0.00} m";
                }
                return "Too long for the available tanks.";
            }
            if(target!=0 && length>TankLimit(target))return $"Choose {Plan.tanks[0].name} for a {length:0.00} m fish.";
            if(target!=0 && Fitting(0,length)>0)return "Choose All tanks to find space.";
            return $"Needs {SpaceText(length)} in one tank. Take a fish back first.";
        }
        internal static string SpaceText(float length)=>Spaces(length)==1?"1 space":Spaces(length)+" spaces";

        // Permanent within this captain's voyage. Zero in earlier saves preserves
        // the original seabed. Tank ordinals survive every house expansion.
        public int reefOwned,reefLayout,reefRevision;
        internal static readonly string[] ReefNames={"Natural sand","Pearl garden","Lantern reef","The lost cutter","Sunken colonnade"};
        internal static readonly int[] ReefPrices={0,650,1450,2600,3800};
        internal bool UnlockedReef(int style)=>style==0 || style>0 && style<ReefNames.Length && (reefOwned&(1<<style))!=0;
        internal int ReefAt(int number)
        {
            if(number<1 || number>Plan.tanks.Length)return 0;
            int style=(reefLayout>>(4*(number-1)))&15;
            return UnlockedReef(style)?style:0;
        }
    }

    public sealed partial class FishingProfile
    {
        internal string DressReef(int number,int style,int revision,bool loan=false)
        {
            var h=Harbor;
            if(OnlineCargo!=null || StagingExhibit || h.Tier!=h.Plan.tier || number<1 || number>h.Plan.tanks.Length ||
               (uint)style>=HarborLog.ReefNames.Length || revision!=h.reefRevision)return "Check the tank again.";
            if(h.ReefAt(number)==style)return "Already on display.";
            int cost=h.UnlockedReef(style)?0:HarborLog.ReefPrices[style];
            if(cost>Balance)return "You need $"+(cost-Balance)+" more.";
            int oldLayout=h.reefLayout,oldOwned=h.reefOwned,shift=4*(number-1);
            var balance=data.balance;
            bool saved=CommitExhibit(()=>{
                if(cost>0)h.reefOwned|=1<<style;
                if(!loan)h.reefLayout=(oldLayout&~(15<<shift))|(style<<shift);
                h.reefRevision++;
                data.balance-=cost;
                return true;
            },onRevert:()=>{
                h.reefOwned=oldOwned;
                h.reefLayout=oldLayout;
                h.reefRevision=revision;
                data.balance=balance;
            });
            if(!saved)return "Could not save the decoration. No charge.";
            if(cost>0)Sold?.Invoke();
            return loan?"Added to your collection.":HarborLog.ReefNames[style]+" installed in "+h.Plan.tanks[number-1].name+".";
        }
    }
}

#if UNITY_EDITOR
using System;
using System.Text;
using BelowTheSurface.Inventory;
using UnityEngine;

public partial class HousingCheck
{
    static string LegendCrossing(string route,int forks)
    {
        if(!LegendRun.Read(route,out var boat))return null;
        var inputs=new StringBuilder();
        while(!boat.Home && boat.fault==null)
        {
            int leg=boat.Current;
            int side=boat.Target(leg,(forks&1<<leg)!=0);
            int error=side-boat.x-boat.speed/6;
            int key=Math.Abs(error)<6?1:error>0?2:0;
            int t=boat.ticks%LegendRun.Leg;
            if(t>=48 && (boat.course!=1 || t<70))key+=3;
            if(boat.course==3 && boat.symbol!=boat.Code(leg))key+=6;
            if(!boat.Move(key))break;
            inputs.Append((char)('0'+key));
        }
        return boat.Home && boat.turns==forks?inputs.ToString():null;
    }
    void VerifyLegendCrew()
    {
        var captain=new HarborLog{vessel=3,fleet=4};
        var learner=new HarborLog();
        var source=captain.Offing;
        var copy=learner.Offing;
        source.Milestone(3,1,0,16,2,3.18f,-3.18f,3.18f,4.21f,3,3);
        string first=source.lastMilestone;
        Check(source.Retire(first) && !source.Retire(first) && captain.vessel==3 && captain.fleet==4,
            "pin one boat without retiring the real launch");
        string original=LegendCrossing(first,2),different=LegendCrossing(first,5);
        Check(!copy.Retire(first) && !copy.Rehearse(first,different,false,0) && !copy.Rehearse(first,different+"1",true,0)
            && !copy.Rehearse(first,new string('9',LegendRun.Frames),true,0) && copy.revision==0,
            "no invented owner, wrong action or trailing frames");
        Check(copy.Rehearse(first,original,true,0) && !copy.Rehearse(first,original,true,0) &&
            copy.borrowed.alternate==null && copy.Rehearse(first,different,true,1) &&
            copy.borrowed.alternate==different && copy.borrowed.seen==((1<<2)|(1<<5)),
            "only a different line adds page two and a repeated packet is rejected");
        var restored=JsonUtility.FromJson<OffingBook>(JsonUtility.ToJson(copy));
        Check(restored.borrowed.Summary().Contains("II") && restored.Rehearse(first,original,true,2) &&
            restored.borrowed.alternate==different && source.flagship.alternate==null && source.revision==1 &&
            learner.ForNetwork(false).offing==null && copy.taken==0 && copy.wins==0 && learner.vessel==0 &&
            learner.fleet==0 && learner.Pilot.visits==0 && copy.flagship==null,
            "guest history reloads privately without a vessel, permit, gear, permanent challenge or owner write");
        bool valid=true;
        for(int course=1;course<=5;course++)
        for(int option=0;option<(course==3?27:course==1?1:3);option++)
        {
            int boat=course==3?5:1;
            float width=course switch{1=>4.21f,2=>option==2?3.53f:3.97f,3=>1.786f,4=>2.91f,_=>3.3f};
            source.Milestone(boat,course,option,133.9f,1,2.50f,-3.54f,4.50f,width,course==5?2:boat,course==5?3:boat);
            string route=source.lastMilestone;
            valid&=LegendRun.Read(route,out var run) && run.course==course && run.rig==option;
            for(int turns=0;turns<8;turns++)valid&=LegendCrossing(route,turns)!=null;
        }
        Check(valid && source.flagship.route==first,"all 37 loadouts permit eight decisions without erasing a pinned crossing");
        var next=source.lastMilestone;
        Check(restored.Rehearse(next,LegendCrossing(next,6),true,3) && restored.borrowed.voyages==1 &&
            restored.borrowed.route==next && restored.borrowed.alternate.Length==LegendRun.Frames,
            "a new visitor story replaces just the one bounded loan history");
    }
}
#endif

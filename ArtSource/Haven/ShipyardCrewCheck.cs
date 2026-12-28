#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;
using BelowTheSurface.Ocean;

// Invoked by the isolated two-controller CoveTrial, never by a live save.
public partial class HousingCheck
{
    void VerifyShipyardCrew(DivePlot r,CharacterController guest,Action<CharacterController,Vector3> place,long start)
    {
        long due=start+DivePlot.Seconds;
        bool Settle(DivePlot site,long now)=>(bool)Call(session,"TryLand",site,now);
        int ticket=r.revision;
        place(guest,r.Pivot+Vector3.up*12);
        bool guarded=!Settle(r,due-1);
        for(int i=0;i<5;i++)
        {
            var point=i<3?r.Point(new Vector3(0,0,(i-1)*3.981f)):r.bed+(i==3?TideWorks.Reef:TideWorks.Offset)+Vector3.up;
            place(guest,point);
            guarded&=!Settle(r,due) && r.Moving && r.revision==ticket && r.Clearance(guest.transform.position,due)!=null;
        }
        var saved=JsonUtility.FromJson<DivePlot>(JsonUtility.ToJson(r));
        saved.dropped=due+3600;
        guarded&=!Settle(saved,due);
        place(guest,r.Pivot+Vector3.up*12);
        Check(guarded && Settle(saved,due) && saved.Landed && saved.roll==r.roll,
            "occupied bays, nursery and channel hold through a reload and clock correction");
        Check(Settle(r,due) && r.Landed && r.revision==ticket+1 && !Settle(r,due+60) && r.revision==ticket+1,
            "clear water settles once on the original heading");
    }
    void VerifyWindowCrew(DivePlot plot,object view)
    {
        VerifyDriveAndCarriage();
        int revision=plot.revision;
        var fish=(Transform[])Get(view,"wrasse");
        bool visible=true;
        // Three instants along the same pass, independent of the fixture seed.
        float start=(Mathf.PI-2.17f+.311f+6*Mathf.PI-plot.seed%19)/.429f;
        Vector3 previous=Vector3.zero;
        for(int i=0;i<3;i++)
        {
            Call(view,"Show",plot,0f,start-1+i);
            visible&=fish.Count(f=>f && f.gameObject.activeInHierarchy)==3 && fish[4] &&
                (i==0 || Vector3.Distance(fish[4].position,previous)>1);
            previous=fish[4].position;
            // Look along the unbroken deck corridor. Looking in through
            // a port foreshortens the wrasse almost to their nose width.
            VaultFrame("PloverWindow"+i,plot.Point(new Vector3(.24f,.03f,-5.211f)),plot.Pivot,69);
        }
        Call(view,"Show",plot,40f*40f,start);
        Check(visible && fish.All(f=>!f || !f.gameObject.activeSelf) && plot.revision==revision,
            "wrasse cross only the cut waist and sleep out of range without changing the owner's record");
        Call(view,"Show",plot,0f,start);
        Call(view,"ShowWorks",plot,70f*70f,0f,session,(1,0));
        Check(((LineRenderer[])Get(view,"lines")).All(l=>!l.enabled) &&
            ((Light)Get(view,"lamp")).intensity==0,"out-of-range dye and test light retire together");
    }
    void VerifyDriveAndCarriage()
    {
        bool drive=true;
        for(int layout=0;layout<64;layout++)
        for(int load=0;load<3;load++)
        for(int gear=0;gear<4;gear++)
        {
            var rig=new TideWorks{sluices=layout,extra=load,clutch=gear,turned=100};
            float rise=(gear&1)!=0 && rig.Mill>=rig.Load?1:0;
            drive&=rig.Travel(125)==rise && rig.Adjust(42,0,125) && rig.travel==rise;
            drive&=rig.Travel(155)==((gear&1)!=0 && rig.Mill>=rig.Load?0:rise);
            if((gear&2)!=0)drive&=(rig.Signals(15)&1)==0;
        }
        Check(drive,"768 channels, counterweights and clutches conserve lift travel and reset the driven gate on ebb");
        var line=new FulmarLine{links=3,marks=7,safe=2};
        bool cargo=true;
        for(int run=0;run<512;run++)
        {
            int leg=run%2;
            long start=30000L*(1+run);
            cargo&=line.Action(30,3,leg,start) && !line.Action(30,1,leg,start+225);
            if(run<2)
            {
                long delayed=start+line.Duration/2+443;
                cargo&=line.Snag(delayed) && line.Action(31,0,3,delayed) && !line.Action(31,0,3,delayed+305);
            }
            long arrival=line.departed+line.Duration;
            cargo&=!line.Action(32,0,leg+1,arrival-1) && !line.Action(32,0,leg,arrival);
            cargo&=line.Action(32,0,leg+1,arrival+171) && !line.Action(32,0,leg+1,arrival+603);
        }
        Check(cargo && line.specimens==256 && line.arrived==3 && !line.Busy,
            "512 direct and switchback shipments with delayed clears, early unloads and duplicate input");
    }
}
#endif

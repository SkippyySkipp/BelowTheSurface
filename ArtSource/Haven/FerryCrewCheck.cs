#if UNITY_EDITOR
using BelowTheSurface.Ocean;
using UnityEngine;

public partial class HousingCheck
{
    void VerifyFerryCrew()
    {
        var s=new FarSound{seed=77821,galeSerial=9,revision=1,quay=new Vector3(12,1,2),teeth=new Vector3(-60,.3f,0)};
        var owner=new BelowTheSurface.Inventory.HarborLog();
        var chart=owner.Atlas;
        var privateLog=owner.Sketch;
        privateLog.ferryCount=27;
        privateLog.custom=true;
        var visitor=owner.ForNetwork(false);
        Check(visitor.pilotBook==null&&visitor.atlas==chart,"Crew retain chart access without another pilot's log");
        Check(owner.ForNetwork(true).pilotBook==privateLog&&owner.Sketch.ferryCount==27&&owner.Sketch.custom,"Owner keeps voyage and sighting state");
        var other=new FarSound{seed=s.seed+1};
        foreach(int first in new[]{1,2})
        {
            var b=new PilotSketch{world=s.seed,sailed=1};
            Check(!b.FerryOpen(s)&&b.CargoAction(s,6,90,10)==null,"No ticket before opening the cut");
            for(int i=0;i<3;i++)Check(b.Answer(s,first,i,105),"Choose the first rescue");
            Check(b.FerryOpen(s)==(first==1)&&!b.FerryOpen(other),"Ferry unlock follows the correct world and rescue");
            b.returning=1;
            for(int i=0;i<3;i++)Check(b.Answer(s,3-first,i,182),"Finish the alternate rescue");
            Check(b.safe==3&&b.FerryOpen(s)&&!b.FerryOpen(other)&&!b.FerryAction(other,6),"Keep both outcomes");
            Check(b.Sample(s,1,9)&&b.Secured(s),"Secure cargo before starting");
            long now=1900000;float t=18;
            Check(b.CargoAction(s,6,now,t)!=null&&b.FerryStage(s)==1,"Ring quay side");
            Check(b.CargoAction(s,9,now,t)==null&&!b.Arrive(s,now+500,t+.5f),"No premature load");
            now+=13000;t+=13;
            Check(b.Arrive(s,now,t)&&!b.Arrive(s,now,t)&&b.FerryStage(s)==2&&b.ferrySide==0,"Shuttle docks once");
            Check(!b.FerryAction(s,6)&&b.FerryAction(s,7)&&b.FerryAction(s,8)&&b.FerryAction(s,9),"Call at opposite bank or load alongside");
            for(int i=0;i<12;i++)
            {
                int from=b.ferrySide;
                int job=i<6?8:9;
                Check(b.CargoAction(s,job,now,t)!=null&&b.FerryStage(s)==3&&b.ferrySide==1-from,"Load and depart");
                Check(b.CargoAction(s,job,now,t)==null&&b.CargoAction(other,10,now,t)==null,"No reloading or foreign claim");
                Check(b.ferryLoad/3==job-8&&b.Course(s,t)==from&&Mathf.Abs(b.Course(s,t+8)-.5f)<.001f,"Actual payload through the middle of the cut");
                b=JsonUtility.FromJson<PilotSketch>(JsonUtility.ToJson(b));
                int seal=10+b.ferryLoad%3;
                Check(!b.Arrive(s,now+15900,t+15.9f)&&!b.FerryAction(s,seal)&&b.Course(s,t+16)==1-from,"No early stamp after restore");
                now+=16000;t+=16;
                Check(b.Arrive(s,now,t)&&b.FerryStage(s)==4&&b.ferryCount==i,"Wait for a signature");
                if(i==0)
                {
                    int bad=10+(b.ferryLoad+1)%3;
                    Check(b.CargoAction(s,bad,now,t)!=null&&!b.FerryAction(s,bad)&&b.ferryCount==0,"Mismatched seal cannot file or repeat");
                    Check(b.Sample(s,2,9)&&b.FerryStage(s)==4,"Eye survey alongside");
                }
                Check(b.CargoAction(s,seal,now,t)!=null&&b.ferryCount==i+1&&b.Stamps==i+1&&b.ferryClean==i,"File a unique signature");
                Check(!b.FerryAction(s,seal)&&b.CargoAction(s,seal,now,t)==null&&b.FerryStage(s)==2,"Do not pay replays");
            }
            Check(b.ferryReceipts==4095&&b.Sample(s,3,9)&&b.InStorm(s)==7&&b.first==first&&b.safe==3,"All twelve outcomes and all three storm stages");
            Check(b.CargoAction(s,7,now,t)!=null&&b.Arrive(s,now+14000,t+14)&&b.ferrySide==1,"Opposite bell can recall an empty boat");
            Check(b.CargoAction(s,8,now+14000,t+14)!=null&&b.Arrive(s,now+36000,2)&&b.FerryStage(s)==4,"Reopen saved crossing after restart");
            Check(b.CargoAction(s,10+b.ferryLoad%3,now+36000,2)!=null&&b.Stamps==12&&b.ferryCount==13,"Return work after the collection is complete");
            b.ferryPhase=4;b.ferryLoad=37;
            Check(b.FerryStage(s)==0&&b.CargoAction(s,10,now+40000,6)==null&&b.FerryAction(s,6),"Invalid load returns to empty shuttle");
        }
    }
}
#endif

#if UNITY_EDITOR
using BelowTheSurface.Ocean;
using UnityEngine;

public partial class HousingCheck
{
    void VerifyFerryCrew()
    {
        var s=new FarSound{seed=77821,galeSerial=9,revision=1,quay=new Vector3(12,1,2),teeth=new Vector3(-60,.3f,0)};
        VerifyPilotContinuity(s);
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

    void VerifyPilotContinuity(FarSound s)
    {
        var track=new BelowTheSurface.Multiplayer.CoopSession.RingCrossings();
        var first=new object();
        var replacement=new object();
        var chart=new PilotSketch{world=s.seed,heading=1,found=1};
        bool Sample(object rider,float t,float d,bool onDeck=true)=>
            track.Sample(2,rider,chart,s,s.Gap(0)+s.Sightline*d,onDeck,t);
        Check(!Sample(first,1,-2) && !Sample(replacement,1.1f,2) && !Sample(replacement,1.15f,-2) &&
            !Sample(replacement,2,2) && !Sample(replacement,2.1f,-2) && !Sample(replacement,2.2f,-1,false) &&
            !Sample(replacement,2.3f,2) && chart.sailed==0,
            "a replacement captain, a stale sample and an interrupted boarding cannot bridge the cut");
        Check(!Sample(replacement,3,-2) && Sample(replacement,3.25f,2) && chart.sailed==1 &&
            !Sample(replacement,3.3f,2),"an uninterrupted captain crosses and charts the pass once");
        var foreign=new FarSound{seed=s.seed+1,teeth=s.teeth,quay=s.quay,galeSerial=s.galeSerial};
        var eye=foreign.MarkEye(0);
        Check(!chart.Copy(foreign,0,eye,(foreign.Keyhole(0)-eye).normalized) &&
            chart.Sample(s,1,s.galeSerial) && !chart.Sample(foreign,2,s.galeSerial) &&
            chart.InStorm(foreign)==0 && chart.Secured(s),"matching serials cannot mix sketches or secure another world's storm");
        chart.safe=1;
        bool loaded=chart.CargoAction(s,6,100000,148)!=null && chart.Arrive(s,113000,161) &&
            chart.CargoAction(s,9,113000,161)!=null;
        int freight=chart.ferryLoad;
        chart=JsonUtility.FromJson<PilotSketch>(JsonUtility.ToJson(chart));
        Check(loaded && chart.ResumeFerry(s,121000,2) && Mathf.Abs(chart.Course(s,2)-.5f)<.001f &&
            !chart.ResumeFerry(s,121100,2.1f) && !chart.Arrive(s,121000,2) &&
            !chart.FerryAction(s,10+freight%3) && chart.ferryLoad==freight && chart.ferryPhase==3,
            "a new simulation epoch preserves the middle of a crossing and its unsigned load");
        Check(!chart.Arrive(s,128999,1000) && chart.Arrive(s,129000,10) &&
            chart.CargoAction(s,10+freight%3,129000,10)!=null &&
            chart.CargoAction(s,10+freight%3,129000,10)==null && chart.Stamps==1,
            "a clock leap cannot file early or double sign a restored manifest");
        Check(chart.CargoAction(s,8,130000,11)!=null && chart.ResumeFerry(s,99000,15) &&
            !chart.Arrive(s,99000,15) && chart.Arrive(s,111000,27),
            "host wall clock rollback retains elapsed progress and finishes on the revised deadline");
        var margins=new System.Collections.Generic.HashSet<string>();
        bool ink=true;
        for(int port=0;port<6;port++)for(int arc=0;arc<3;arc++)
        {
            var pages=new FieldAtlas{first=port,middle=(port+1)%6,last=(port+2)%6,bow=arc,second=arc+1,
                world=s.seed,seam=true,witnessed=true,readings=10,depths=new[]{5,10,20,30,40,200,190,235,170,161}};
            margins.Add(pages.Margin(false));
            string next=pages.Margin(true);
            string end=FieldAtlas.Ports[pages.last];
            ink&=pages.Close(true);
            pages=JsonUtility.FromJson<FieldAtlas>(JsonUtility.ToJson(pages));
            var memo=pages.Afterword(s.seed);
            ink&=memo!=null && memo.Contains(end) && memo.Contains("mark 3") &&
                pages.Afterword(foreign.seed)==null && pages.Volume(false)?.Margin(true)==next;
        }
        Check(margins.Count==18 && ink,"six chart sites and three sweeps leave distinct notes and preserve real casts on return");
    }
}
#endif

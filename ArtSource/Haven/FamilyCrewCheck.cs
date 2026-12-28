#if UNITY_EDITOR
using System;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Ocean;
using UnityEngine;

public partial class HousingCheck
{
    void VerifyFamilyRelease()
    {
        if(!Application.isBatchMode || Application.companyName!="UnchartedIsolatedQA")
            throw new InvalidOperationException("Disposable host only");
        var diver=Call(session,"SpawnDiver",1,true);
        var p=(FishingProfile)Get(diver,"<Profile>k__BackingField");
        string id="nursery-qa-"+Guid.NewGuid().ToString("N"),key=null;
        try
        {
            p.Load(id);
            key=(string)Get(p,"saveKey");
            p.GuideRequest(FishingProfile.Lesson.Skip);
            p.AtHarbor=false;
            var h=p.Harbor;
            var other=(FishingProfile)Get(Get(session,"local"),"<Profile>k__BackingField");
            Check(FishSchool.Recognition(1,p,p,1)=="Circling your net" &&
                FishSchool.Recognition(1,p,other,1)=="Circling another net" &&
                FishSchool.Recognition(2,p,p,24)=="Lamp shy" && FishSchool.Recognition(0,p,other,2)==null,
                "a second diver can distinguish another net without inheriting its near miss");
            var passenger=new PassengerLog{kind=2,angle=14};
            Check(!passenger.Riding && !passenger.Accept(14,1) && passenger.inspected==0 &&
                passenger.Find(2,true,129) && !passenger.Accept((passenger.angle+1)%12,1) &&
                passenger.Accept(passenger.angle,1) && !passenger.Accept(passenger.angle,1) &&
                passenger.inspected==passenger.reunited && passenger.revision==2,
                "an impossible saved rim position can be replaced and the next real handoff records once");
            var overflow=new Exhibit("retained",new FishCatch{exhibitId=98,specimenId="retained"});
            h.tank.Add(overflow);
            Check(!NacreLog.Indoor(h,overflow),"over-capacity legacy fish cannot fill an empty gallery shape");
            overflow.aquarium=1;
            Check(NacreLog.Indoor(h,overflow),"placing the retained fish in an actual tank restores eligibility");
            h.tank.Clear();
            var cove=new DivePlot{revision=8,kind=2,run=new SilverRun()};
            h.coves=new(){cove};
            var child=new Exhibit("fry",new FishCatch{origin=2,exhibitId=42,specimenId="fry-42",
                depth=19,length=.21f,mutation=3,condition=3});
            h.kept.Add(child);
            bool Release(float depth=24)=>p.ReleaseFry(cove,42,"fry-42",depth,out _);
            Check(!Release(float.NaN) && !Release(11) && !p.ReleaseFry(cove,42,"other",24,out _) &&
                !p.ReleaseFry(new DivePlot{kind=2},42,"fry-42",24,out _),
                "a family needs its own reserve, a suitable depth and the exact specimen");
            child.fish.condition=1;
            Check(!Release(),"injured nursery fish stay in Kept");
            child.fish.condition=3;
            h.kept.Add(new Exhibit("other",new FishCatch{exhibitId=42,specimenId="other-42"}));
            Check(!Release() && h.kept.Count==2,"reused exhibit numbers cannot release either fry");
            h.kept.RemoveAt(1);
            h.Lab.Broods.Add(new Brood{first=16,second=17,fry=child});
            Check(!Release(),"a duplicate of an uncollected brood cannot seed the reserve");
            h.Lab.Broods.Clear();
            p.SaveHarbor();
            string before=PlayerPrefs.GetString(key);
            int rev=h.Lab.revision;
            p.VoyageWriteBoundary=staged=>{if(staged)throw new PlayerPrefsException("Simulated interruption");};
            Check(!Release() && h.kept.Count==1 && h.kept[0]==child && cove.revision==8 &&
                h.Lab.revision==rev && cove.run.ancestor==null && PlayerPrefs.GetString(key)==before,
                "interrupted release restores the original individual, tank and cove");
            p.VoyageWriteBoundary=null;
            Check(Release() && !Release() && h.kept.Count==0 && cove.revision==9 && h.Lab.revision==rev+1,
                "retry releases exactly one individual");
            p.Load(id);
            h=p.Harbor;
            var family=h.Cove(0).run;
            h.kept.Add(child);
            Check(family.ancestor=="fry-42" && family.markings==child.fish.Appearance &&
                family.Grow(family.launched+2) && !new SilverRun().Release(h,42,12,1) &&
                h.kept.Count==1 && h.tank.Count==0,"a returning family cannot seed another reserve or restock a tank");

            var lab=h.Lab;
            var animal=new Exhibit("Whitetip",new FishCatch{origin=3,specimenId="rescue"}){aquarium=1};
            lab.sanctuary=new(){animal};
            int credits=lab.conservation;
            var study=lab.Rehearsal;
            Check(study.Conduct(animal,"rescue",2,1,0,100) && p.ResearchOrder(28,0,null).Contains("Rehearse") &&
                lab.sanctuary.Count==1 && lab.conservation==credits && study.Find(animal).Pending,
                "release from the tank cannot discard a live rehearsal or grant conservation credit");
            Check(study.Conduct(animal,"rescue",5,0,1,300) && p.ResearchOrder(28,0,null)=="Returned to the ocean." &&
                p.ResearchOrder(28,0,null)=="Tank empty." && lab.conservation==credits+1 &&
                study.Find(animal)==null,"stopping the rehearsal allows one direct release without a second credit");
        }
        finally
        {
            p.VoyageWriteBoundary=null;
            p.gameObject.SetActive(false);
            Destroy(p.gameObject);
            if(key!=null){PlayerPrefs.DeleteKey(key);PlayerPrefs.Save();}
        }
    }

    void VerifyFamilyCrew()
    {
        VerifyFamilyRelease();
        var study=new SepiaHunt{open=true,emerged=50,west=1,east=1};
        Check(study.BeginTest(0,0,100) && !study.Witness(2,1,99) && !study.Witness(2,3,100) &&
            study.Witness(2,1,250) && study.Witness(3,2,360) && !study.Witness(2,2,370) &&
            study.replications==2,"alternating visitors cannot claim a study twice or revise their guesses");
        study=JsonUtility.FromJson<SepiaHunt>(JsonUtility.ToJson(study));
        Check(study.Prediction(2)==1 && study.Prediction(3)==2 && !study.Witness(3,2,4800) &&
            study.Witness(4,1,5200) && study.Prediction(4)==0 && study.Witness(5,0,6300) &&
            study.Witness(6,0,6400) && !study.Witness(7,0,7100) && study.replications==5 &&
            study.Measure(12600) && !study.Witness(8,0,12600) && study.left>study.right,
            "the visitor snapshot retains independent guesses, late witnesses and a bounded crew");
        Check(study.BeginTest(0,1,12700) && study.Prediction(2)<0 && study.Witness(2,1,12900) &&
            study.BeginTest(2,1,25200) && study.papers==1 && study.repeat==0 && study.replications==6,
            "the same visitor can join a repeat and an immediate next trial preserves the prior results");
        var runout=new SilverRun{best=13,passed=12,west=9,east=9};
        Check(runout.Act(60,0,100,5) && runout.west==0 && runout.east==0 && runout.passed==0 &&
            !runout.Step(float.NaN,220) && !runout.Frame(45000,2) && !runout.Step(0,65000) &&
            !runout.counted && runout.best==13,"a new run cannot inherit yesterday's feeding or score an expired school");
        var run=new SilverRun{founder="test-fry",skin=4,markings=513,launched=8};
        Check(!FamilySheet.Unlocked(run,0) && !FamilySheet.Unlocked(run,-1) &&
            !FamilySheet.Unlocked(run,4) && !FamilySheet.Unlocked(null,3),"family pages start closed");
        run.Grow(10);
        run.notes=1;
        Check(FamilySheet.Unlocked(run,0) && !FamilySheet.Unlocked(run,1) &&
            !FamilySheet.Unlocked(run,3),"a first sighting opens a single profile");
        run.notes=7;
        Check(FamilySheet.Sightings(run)==1,"an unreturned generation cannot be previewed");
        run.Grow(12);run.notes=5;
        Check(FamilySheet.Unlocked(run,2) && !FamilySheet.Unlocked(run,1) &&
            !FamilySheet.Unlocked(run,3),"sightings can be recorded in any order");
        run.notes=7;
        var saved=JsonUtility.FromJson<SilverRun>(JsonUtility.ToJson(run));
        Check(FamilySheet.Unlocked(saved,3) && saved.markings==513 &&
            FamilySheet.LengthCm(0)==42 && FamilySheet.LengthCm(1)==50 && FamilySheet.LengthCm(2)==57,
            "old observation fields restore the comparison at the swimming models' scale");
        var art=new FamilySheet();
        var sample=new Color32[FamilySheet.SourceW*FamilySheet.SourceH];
        Check(art.Draw(sample,saved,13,0)==null,"an empty studio cannot replace a recorded drawing");
        for(int y=160;y<288;y++)for(int x=180;x<588;x++)
            sample[y*FamilySheet.SourceW+x]=new Color32(19,183,167,255);
        var plate=art.Draw(sample,saved,13,0);
        Check(plate?.Length==FamilySheet.W*FamilySheet.H && plate[280*FamilySheet.W+410].g>plate[280*FamilySheet.W+410].r,
            "the field plate carries the specimen pigment");
        var comparison=art.Draw(sample,saved,13,3);
        for(int i=0;i<3;i++)
        {
            var p=comparison[298*FamilySheet.W+212+i*364];
            Check(p.a==255 && p.g>p.r,"all three silhouettes are visible at comparison scale");
        }
        Check(JsonUtility.ToJson(saved)==JsonUtility.ToJson(run),"turning the pages leaves family history untouched");
    }
}
#endif

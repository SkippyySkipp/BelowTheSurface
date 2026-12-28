#if UNITY_EDITOR
using BelowTheSurface.Inventory;
using UnityEngine;

public partial class HousingCheck
{
    void VerifyRewildingCrew()
    {
        DecoyCourse Pass(Rehearsal run,int kind,bool hit=true)
        {
            var course=new DecoyCourse(run,kind);
            foreach(int cue in course.cues)course.Take(hit?cue:(cue+1)%6);
            return course;
        }
        var animal=new Exhibit("Reef shark",new FishCatch{origin=3,specimenId="reef-7"}){aquarium=1};
        var lab=new ReleaseStudy();
        int Revision()=>lab.Find(animal)?.revision??0;
        long clock=2500;
        bool Act(int op,int value)=>lab.Conduct(animal,animal.fish.specimenId,op,value,Revision(),clock);
        Check(Act(0,11) && lab.Find(animal).Arch==1 && lab.Find(animal).Kelp==2 && !Act(0,19),
            "arch and kelp occupy different columns, invalid layout rejected");
        Check(Act(2,1) && !Act(0,12) && !Act(1,2) && !Act(4,0),"habitat stays fixed during a guided crossing");
        var run=lab.Find(animal);
        var first=Pass(run,1);
        Check(!Act(3,first.Tape) && !first.Take(2) && first.Ideal && first.Hits==8 && first.Result==2,
            "a perfect drive still needs eight elapsed turns");
        clock+=DecoyCourse.Duration;
        int serial=Revision();
        Check(!Act(3,0) && !Act(3,first.Tape|7) && !Act(3,int.MaxValue) &&
            !lab.Conduct(animal,"wrong",3,first.Tape,serial,clock) &&
            !lab.Conduct(animal,"reef-7",3,first.Tape,serial-1,clock) && serial==Revision(),
            "wrong species tag, stale commands and malformed decisions cannot record observations");
        Check(Act(3,first.Tape) && !Act(3,first.Tape) && run.feeding==1 && run.flawless==1 &&
            !run.Ready && !Act(4,0),"a hunt alone does not establish tender avoidance");
        Check(Act(0,1) && Act(1,2) && Act(2,1),"start a tender in another habitat");
        clock+=DecoyCourse.Duration;
        Check(Act(3,Pass(run,1).Tape) && run.avoids==2 && !run.Ready && !Act(4,1),
            "two habitats cannot contribute half a release plan each");
        Check(Act(0,0) && Act(2,1) && Act(5,0) && run.attempts==2 && !run.Pending && !run.guiding,
            "stopping a pass leaves the previous observations intact");
        var chase=Pass(run,1,false);
        clock+=DecoyCourse.Duration;
        Check(Act(2,1) && chase.Hits==0 && chase.Result==0,"missed boat cues draw pursuit");
        clock+=DecoyCourse.Duration;
        Check(Act(3,chase.Tape) && !run.Ready && run.avoids==2 && run.response==0,"a pursuit is recorded without clearing the tender");
        var quiet=Pass(run,1);
        bool started=Act(2,1);
        clock+=DecoyCourse.Duration;
        Check(started && Act(3,quiet.Tape) && run.Ready && !Act(4,1) && Act(4,0) && run.site==1,
            "same habitat hunt and avoidance support a trained non-native site");
        var saved=JsonUtility.FromJson<ReleaseStudy>(JsonUtility.ToJson(lab));
        Check(saved.Find(animal) is {layout:1,feeding:1,avoids:3,site:1,attempts:4} &&
            saved.Find(animal).flawless==37,"reload restores per-animal layout, evidence and clean passes");
        var held=saved.Find(animal);
        Check(held.Act(2,1,1,clock) && !saved.Return(animal,12) && saved.Find(animal)==held &&
            held.Pending && held.site==1 && saved.site==0 && held.Act(5,0,1,clock+1),
            "closing a guided rehearsal cannot lose the animal, its release plan or its in-progress pass");
        held.site=2;
        Check(!saved.Return(animal,12) && saved.Find(animal)==held && !held.CanChoose(32) &&
            held.Act(4,0,1,clock+2),"a stale destination cannot borrow evidence from another reef");
        Check(new ReleaseStudy{site=4,kind=2,fieldTested=true}.Telemetry(8)=="No transmitter in the water",
            "an unavailable legacy site cannot fabricate transmitter data");
        saved.Return(animal,12);
        Check(saved.Find(animal)==null && saved.fieldTested && !saved.Telemetry(12).Contains("Independent") &&
            saved.Telemetry(13).Contains("Independent") && saved.Telemetry(14)!=saved.Telemetry(15),
            "a released animal reports independent feeding and new readings after voyages");
        bool all=true;
        for(int kind=1;kind<=3;kind++)
        for(int cover=0;cover<3;cover++)
        for(int decoy=0;decoy<3;decoy++)
        for(int layout=0;layout<9;layout++)
        {
            var exercise=new Rehearsal{tag="rescue",cover=cover,decoy=decoy,layout=layout};
            var good=Pass(exercise,kind);
            var poor=Pass(exercise,kind,false);
            var replay=new DecoyCourse(exercise,kind);
            all&=good.Need is >=5 and <=8 && good.Success && !poor.Success && good.Result!=poor.Result &&
                replay.Replay(good.Tape) && replay.Hits==8 && replay.Result==good.Result;
        }
        Check(all,"both outcomes available across all 243 species, site, lure and cover combinations");
        var automatic=new Rehearsal();
        Check(automatic.Act(1,2,1,1) && automatic.Act(2,0,1,1) && automatic.Act(3,0,1,4901) &&
            automatic.Act(0,1,1,4902) && automatic.Act(1,0,1,4903) && automatic.Act(2,0,1,4904) &&
            automatic.Act(3,0,1,9804) && automatic.Act(4,1,1,9805) &&
            automatic is {observed:5,site:2,attempts:2},"the existing automatic rehearsal and release plan still work");
    }
}
#endif

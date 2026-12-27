#if UNITY_EDITOR
using UnityEngine;
using BelowTheSurface.Ocean;
using BelowTheSurface.Inventory;

public partial class HousingCheck
{
    void VerifySpratCrew()
    {
        var records=new HarborLog{swimBest=2400};
        var classic=new SpratCourse{game=SpratCourse.Relay};
        Check(records.SprintTime(0)==2400 && records.SprintTime(0,2)==0 &&
            !records.PaceAt(classic,1,out _,out _),"legacy ring record has no invented splits");
        Check(!SpratCourse.Select(5,out _,out _) && !SpratCourse.Select(100,out _,out _) &&
            !SpratCourse.Select(118,out _,out _) && !SpratCourse.Select(int.MaxValue,out _,out _) &&
            !SpratCourse.Select(-1,out _,out _),"unknown pier buttons refused");
        for(int i=1;i<=4;i++)
            Check(SpratCourse.Select(i,out int game,out int choice) && game==i && choice==0,
                "legacy pier button "+i);
        int gates=0,segments=0,pacing=0,distinct=0;
        for(int route=0;route<SpratCourse.Variants;route++)
        {
            int button=route==0?SpratCourse.Relay:SpratCourse.Custom+route;
            bool requested=SpratCourse.Select(button,out int mode,out int picked);
            var original=new SpratCourse{game=mode,route=picked,ticket=5,go=7,end=67};
            var race=JsonUtility.FromJson<SpratCourse>(JsonUtility.ToJson(original));
            Check(requested && mode==SpratCourse.Relay && picked==route && race.Course==route &&
                race.ticket==5 && race.Length>20 && race.Length<40,"host and replica agree on course "+route);
            for(int earlier=0;earlier<route;earlier++)
            {
                var other=new SpratCourse{game=mode,route=earlier};
                for(int j=0;j<5;j++)
                    if(Vector3.Distance(other.Gate(j),race.Gate(j))>.02f){distinct++;break;}
            }
            int[] splits=new int[5];
            float seconds=0;
            Vector3 start=SpratCourse.Entry;
            for(int i=0;i<5;i++)
            {
                var center=race.Gate(i);
                var axis=race.Travel(i);
                var forward=center+axis*.37f;
                var behind=race.ReturnPoint(i);
                var across=Vector3.Cross(Vector3.up,axis).normalized;
                var inner=across*(race.Gauge*.925f);
                var outer=across*(race.Gauge*.955f);
                if(SpratCourse.Lane(behind) && SpratCourse.Lane(forward) &&
                    race.Pass(behind,forward,i,out var hit) && Vector3.Distance(hit,center)<.001f &&
                    race.Pass(behind+inner,forward+inner,i,out _) &&
                    !race.Pass(behind+outer,forward+outer,i,out _) && !race.Pass(forward,behind,i,out _) &&
                    race.NeedsTurn(forward,i) && !race.NeedsTurn(behind,i) &&
                    (route!=0 || SpratCourse.Cross(behind,forward,i)))gates++;
                // Swim each straight leg at practice pace, then turn on the
                // far side of the gate. One and only one crossing is counted.
                int crossed=0;
                Vector3 last=start;
                for(int step=1;step<=24;step++)
                {
                    var at=Vector3.Lerp(start,forward,step/24f);
                    if(SpratCourse.Lane(at))segments++;
                    if(race.Pass(last,at,i,out _))crossed++;
                    last=at;
                }
                if(crossed!=1)break;
                seconds+=Vector3.Distance(start,forward)/3.12f;
                splits[i]=Mathf.RoundToInt(seconds*100);
                start=forward;
            }
            Check(!race.Pass(start,SpratCourse.Entry,5,out _) && !race.Pass(start,SpratCourse.Entry,-1,out _) &&
                records.RecordSprint(route,splits) && !records.RecordSprint(route,splits),
                "all gates traversed with a single personal finish "+route);
            for(int i=0;i<5;i++)
            {
                float sec=splits[i]/100f;
                if(records.PaceAt(race,sec-.0001f,out var point,out var tangent) &&
                    Vector3.Distance(point,race.Gate(i))<.003f && Vector3.Dot(tangent,race.Travel(i))>.999f)pacing++;
            }
            int first=splits[0],best=splits[4];
            splits[0]=1;splits[4]++;
            Check(!records.RecordSprint(route,splits) && records.SprintTime(route,0)==first &&
                records.SprintTime(route)==best && !records.PaceAt(race,-1,out _,out _) &&
                !records.PaceAt(race,62,out _,out _),"pace guide uses one whole best lap "+route);
        }
        Check(gates==90 && segments==2160 && distinct==153 && pacing==90,
            "all 18 lines distinct, clearance, directions, legal lane and pace across 90 gates");
        int classicTime=records.swimBest;
        Check(!records.RecordSprint(1,new[]{2,1,3,4,5}) && !records.RecordSprint(1,new[]{2,4,6,8,6001}) &&
            !records.RecordSprint(18,new[]{1,2,3,4,5}) && !records.RecordSprint(1,new[]{1,2}) &&
            !records.RecordSprint(1,null),"bad course, incomplete and invalid times rejected");
        var saved=JsonUtility.FromJson<HarborLog>(JsonUtility.ToJson(records));
        int retained=0;
        for(int n=0;n<SpratCourse.Variants;n++)
        for(int j=0;j<5;j++)if(saved.SprintTime(n,j)>0 && saved.SprintTime(n,j)==records.SprintTime(n,j))retained++;
        Check(retained==90 && saved.swimBest==classicTime && saved.sprintSplits.Length==90,
            "bounded personal times survive reload with classic result intact");
    }
}
#endif

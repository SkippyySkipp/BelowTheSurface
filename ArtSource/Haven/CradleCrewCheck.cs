#if UNITY_EDITOR
using UnityEngine;
using BelowTheSurface.Inventory;

public partial class HousingCheck
{
    void VerifyCradleCrew()
    {
        var yard=new DryDock();
        long time=10000;
        int tried=0,done=0;
        for(int hull=0;hull<2;hull++)
        {
            var w=yard.At(hull);
            bool Order(int action,int n=0)=>w.Act(hull,action,n,time+=3000);
            bool Seal(int i)=>Order(4,i*4+w.Target(hull,i));
            bool MoveTo(int plan)
            {
                for(int i=0;i<4;i++,plan/=5)
                {
                    int delta=plan%5-w.Stop(i);
                    for(int step=0;step<System.Math.Abs(delta);step++)
                        if(!Order(delta<0?0:1,i+1))return false;
                }
                return true;
            }

            for(int n=0;n<25 && !w.Level(hull);n++)
            {
                Order(0);
                if(n%5==4)Order(1);
            }
            int basePlan=hull==0?9:16;
            Check(Order(2) && w.stored==basePlan && !Order(1,4) && !Order(5,2) &&
                Order(5,1) && w.Freight && w.rails==312 && w.ticket==1,"original cradle kept "+hull);
            Check(!Order(0) && !Order(1,5) && !Order(5,3) && !Order(3) && !Order(2) &&
                !Order(5) && Order(0,1) && Order(0,1) && !Order(0,1) && Order(1,1) && Order(1,1) &&
                Order(1,1) && Order(1,1) && !Order(1,1) && Order(0,1) && Order(0,1) && w.effort==8,
                "rail ends, invalid slots, empty recall and off-trim lift refused "+hull);
            Check(Order(0,hull==0?1:3) && w.Access==7 && w.CanLift(hull) && Order(2) &&
                Order(3) && !w.Act(hull,5,1,w.began+2399) && !Order(1,1) && !Order(5,2) &&
                !Order(4,(w.Target(hull,0)+1)%4) && Seal(0) && !Seal(0) && Seal(1) && Seal(2) &&
                Order(3) && w.Best==13 && w.lastCost==13 && w.effort==0 && w.rails==312,
                "one-lift mail run credits only on lowering "+hull);
            Check(Order(5) && w.effort==1 && !Order(5) && Order(3) && Seal(2) && Seal(1) &&
                Seal(0) && Order(3) && w.Best==5 && w.lastCost==5 && w.visits==2,
                "saved setup pays normal travel and improves the old work record "+hull);
            int mail=w.Saved;
            for(int job=0;job<DryDock.Loads.Length;job++)
            {
                int all=0,lifts=0;
                var gauge=new DryDock.Plan{loaded=true,ticket=job+1};
                for(int layout=0;layout<625;layout++)
                {
                    gauge.rails=layout;
                    tried++;
                    if(gauge.Level(hull))all|=gauge.Access;
                }
                Check(w.Job==job && all==7 && (job==0 || w.Saved==0 && w.Best==0),
                    "every fitting reachable, plans isolated "+hull+"/"+job);
                int before=w.visits;
                while(w.visits==before && lifts<3)
                {
                    int choice=-1,score=0;
                    for(int layout=0;layout<625;layout++)
                    {
                        gauge.rails=layout;
                        if(!gauge.Level(hull))continue;
                        int n=HarborLog.Bits(gauge.Access&~w.serviced);
                        if(n<=score)continue;
                        score=n;choice=layout;
                    }
                    if(choice<0 || !MoveTo(choice) || !w.CanLift(hull))break;
                    if(lifts==0 && job>0 && !Order(2))break;
                    if(!Order(3))break;
                    lifts++;
                    for(int i=0;i<3;i++)
                    {
                        bool open=(w.Access&~w.serviced&(1<<i))!=0;
                        if(Seal(i)!=open){lifts=99;break;}
                    }
                    if(!Order(3))break;
                    if(w.visits==before)
                    {
                        int held=w.serviced;
                        if(Order(3) || Order(5,2) || Order(5,1))break;
                        yard=JsonUtility.FromJson<DryDock>(JsonUtility.ToJson(yard));
                        w=yard.At(hull);
                        if(w.serviced!=held || w.Job!=job || w.rails!=choice || !w.Freight)break;
                    }
                }
                int expected=job==0?1:job<4?2:3;
                if(lifts==expected && w.visits==before+1 && w.serviced==0 && w.Best>0 &&
                    w.Saved>0 && w.lastCost>=w.Best && w.effort==0 && Order(5,2))done++;
            }
            Check(w.Completed==6 && w.Best==5 && w.Saved==mail && Order(5,1) && !w.Freight &&
                w.stored==basePlan && Order(1) && Order(5) && w.Level(hull),
                "six records retain first plan and independent training layout "+hull);
        }
        Check(tried==7500 && done==12,"both hulls finish all one, two and three-lift orders");
        var copy=JsonUtility.FromJson<DryDock>(JsonUtility.ToJson(yard));
        Check(copy.At(0).Completed==6 && copy.At(1).Completed==6 && copy.At(0).layouts!=copy.At(1).layouts &&
            copy.At(0).visits==8 && copy.At(1).visits==8,"both loaded refit books persist without sharing stops");
    }
}
#endif

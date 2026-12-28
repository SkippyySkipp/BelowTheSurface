#if UNITY_EDITOR
using System;
using System.Reflection;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using UnityEngine;

public partial class HousingCheck
{
    void VerifyRelayCrew()
    {
        var route=typeof(CoopSession).GetNestedType("Channel",BindingFlags.NonPublic);
        var craft=typeof(CoopSession).GetNestedType("Launch",BindingFlags.NonPublic);
        var launch=Activator.CreateInstance(craft,true);
        var harbor=new HarborLog{vessel=1,fleet=31};
        var log=harbor.Pilot;
        Check(log.Alter(harbor,113,2) && log.Alter(harbor,114,4) && log.Alter(harbor,110,2) &&
            log.Alter(harbor,110,4) && log.rig==2 && log.Load==1 && !log.Alter(harbor,110,6),
            "relay cargo is bounded and leaves the conservatory choices alone");
        object run=null;
        void StartRelay(int cargo)
        {
            log.cargo=cargo;
            run=Activator.CreateInstance(route,true);
            Call(run,"Start",5,harbor,new Vector3(93,4,-53),63f);
        }
        Vector3 Local(int k)=>(Vector3)Call(run,"Gate",k);
        Vector3 World(Vector3 here)=>(Vector3)Call(run,"World",here);
        bool Move(Vector3 local,float speed,int key=0)
        {
            Set(launch,"point",World(local));Set(launch,"speed",speed);
            if(key!=0)Call(run,"Control",launch,key);
            return (bool)Call(run,"Step",launch,harbor,.1f,.17f,false);
        }
        bool Touch(Vector3 local,float speed)
        {
            Set(launch,"speed",speed);
            return (bool)Call(run,"RelayContact",launch,World(local));
        }
        StartRelay(1);
        Vector3 first=Local(0);
        Move(first,3,4);
        var bank=(Vector3)Call(run,"Bank",1);
        Check((int)Get(run,"gate")==0 && !Touch(first,3) && Touch(bank,3) &&
            (int)Get(run,"intact")==2,"gap passes, root collision costs one lamp and fast handoffs fail");
        Move(first,0,4);
        int receipt=(int)Get(run,"manifest");
        log.second=5;
        Check((int)Call(run,"Boat",log)==2,"a run locks its chosen reserve");
        log.second=2;
        Move(Local(1),0,16);
        Check((int)Get(run,"intact")==3 && (bool)Get(run,"serviced"),"one offshore repack on this manifest");
        Move(Local(1),0,4);
        for(int j=0;j<25;j++)Move(Local(2)-Vector3.forward*6,8,j==0?8:0);
        Check((bool)Get(run,"lashed") && (int)Get(run,"intact")==3 &&
            (float)Call(run,"RelayLimit",6f)<4,"lashing trades speed for protected crossings");
        Check(Move(Local(2),0,4) && !Move(Local(2),0,4) && log.visits==1 && log.cleanLoads==1 &&
            log.lastManifest==receipt && log.lastCargo==1 && log.lastIntact==3 && harbor.vessel==1 &&
            log.Score(5)==Mathf.RoundToInt(((float)Get(run,"timer")+4)*10),"single receipt includes deck time");
        StartRelay(2);
        Check(first.x*Local(0).x<0,"next run reverses the approach");
        Set(run,"thaw",.05f);
        Move(Local(0),0,4);Move(Local(1),0,4);
        Check(Move(Local(2),0,4) && log.lastIntact==2 && log.cleanLoads==1 &&
            Mathf.Abs((float)route.GetProperty("RelayTime",flags).GetValue(run)-8.3f)<.01f,
            "melting ice costs eight seconds per lost case");
        var saved=JsonUtility.FromJson<PilotBook>(JsonUtility.ToJson(log));
        Check(saved.cleanLoads==1 && saved.lastIntact==2 && saved.lastManifest==log.lastManifest &&
            saved.lastCargo==2 && saved.Load==2,"pilot book keeps a partial delivery");
        StartRelay(0);
        Move(Local(0),0,4);Move(Local(1),0,4);
        var rough=Local(2)-Vector3.forward*7;
        Set(launch,"brake",true);
        Check(((Vector3)Call(run,"Boost",launch,Vector3.forward,.1f)).sqrMagnitude==0,"B holds against relay current");
        Set(launch,"brake",false);
        for(int i=0;i<120 && !(bool)Get(run,"foul");i++)Move(rough,9);
        Check((bool)Get(run,"foul") && (int)Get(run,"intact")==0 && !Move(Local(2),0,4) &&
            log.visits==2 && log.lastManifest==saved.lastManifest,"losing the entire load pays no credit or replacement receipt");

        var board=new SignalTable();
        var owner=new HarborLog{vessel=1,fleet=31};
        var chart=owner.Theatre;
        Check(!owner.Pilot.Allows(owner,6),"a favorite is required to sail");
        board.Begin(6,7,0,11123,2,900,chart);
        board.Act(2,28,901);board.Act(2,19,902);
        Check(board.stage==0 && board.marks[2]==0 && !board.Act(2,18,905),"a second plan cannot replace a sealed entry");
        board.Act(0,1,906);
        Check(!board.Act(2,2,907) && board.Act(0,2,908),"the captain chooses the guest plan");
        chart.File(board);
        var copy=JsonUtility.FromJson<HarborLog>(JsonUtility.ToJson(owner));
        Check(copy.Pilot.Allows(copy,6) && chart.plans==20 && copy.Theatre.Prediction==board.score &&
            copy.Theatre.planLee==board.Pilot+1 && copy.Theatre.planLoad==board.Load &&
            !owner.ForNetwork(false).Theatre.Charted,"winning chart, cargo and current restore together");
        var previous=new SignalTable();
        previous.Begin(5,1,0,15,1,900,new Playbill());
        previous.Act(1,28,901);previous.Act(0,1,902);previous.Act(1,2,903);
        var partial=previous.ForVisitor();
        Check(partial.route=="03" && partial.samples==0 && partial.score==0 && previous.route=="23",
            "only the previous leg travels in a sealed handoff");
        for(int i=0;i<4;i++)previous.Act(previous.turn,1,904+i);
        Check(previous.ForVisitor().route=="232222","all six headings revealed at the dock");
        for(int mate=0;mate<3;mate++)
        {
            var hand=new SignalTable();
            hand.Begin(5,mate,0,13,1,100,new Playbill());
            for(int i=0;i<3;i++)hand.Act(0,1,101+i);
            bool fits=hand.won;
            for(int i=1;i<6;i+=2)
                fits&=mate==0?hand.route[i]=='2':mate==1?hand.route[i]-'1'==hand.Safe(i):hand.route[i]!='2';
            Check(fits,"pilot preference "+mate);
        }
        int comparisons=0;
        for(int load=0;load<3;load++)for(int wind=0;wind<27;wind++)for(int chosen=0;chosen<27;chosen++)
        {
            int result=SignalTable.Forecast(chosen,wind,load);
            if(result>=36 && result<=96)comparisons++;
        }
        Check(comparisons==2187,"27 charts by 27 currents by three loads");
        void LaunchChart()
        {
            run=Activator.CreateInstance(route,true);
            Call(run,"Start",6,owner,new Vector3(9,0,-11),32f);
            Set(launch,"point",World(Vector3.zero));Set(launch,"speed",0f);Set(launch,"rudder",0f);
        }
        LaunchChart();
        var miss=Local(0)+Vector3.right*4+Vector3.forward*.2f;
        Set(launch,"speed",3f);Set(launch,"point",World(miss));
        Check(!(bool)Call(run,"Step",launch,owner,.1f,0f,false) && (bool)Get(run,"foul") && chart.planTrips==0,
            "a missed gate records no fuel result");
        int finished=0;
        for(int plan=0;plan<27;plan++)
        {
            board.choice=plan;
            chart.File(board);
            LaunchChart();
            var roundtrip=JsonUtility.FromJson(JsonUtility.ToJson(run),route);
            if((int)Get(roundtrip,"option")!=plan || (int)Get(roundtrip,"lee")!=board.Pilot)continue;
            float yaw=0,speed=0;
            Vector3 pos=Vector3.zero;
            for(int tick=0;tick<270;tick++)
            {
                int next=(int)Get(run,"gate");
                Vector3 aim=Local(next)-pos;
                float turn=Mathf.Atan2(aim.x,Mathf.Max(1.35f,aim.z))*Mathf.Rad2Deg;
                float rudder=Mathf.Clamp(Mathf.DeltaAngle(yaw,turn)/4.7f,-1,1);
                yaw+=rudder*4.7f;
                speed=Mathf.MoveTowards(speed,3.45f,.35f);
                var bearing=Quaternion.Euler(0,32+yaw,0)*Vector3.forward;
                var drift=(Vector3)Call(run,"Boost",launch,bearing,.1f);
                Set(launch,"speed",speed);Set(launch,"rudder",rudder);
                var actual=World(pos)+bearing*speed*.1f+drift;
                Set(launch,"point",actual);
                pos=(Vector3)Call(run,"Spot",actual);
                if((bool)Call(run,"Step",launch,owner,.1f,.085f,false))
                {
                    if(chart.planTrips==1 && chart.planLast==chart.planBest && chart.planLast>0 &&
                        !(bool)Call(run,"Step",launch,owner,.1f,0f,false))finished++;
                    break;
                }
                if((bool)Get(run,"foul"))break;
            }
        }
        Check(finished==27 && chart.planTrips==1 && chart.planLast==chart.planBest,"all 27 headings navigable under helm and current, one receipt per arrival");
        LaunchChart();
        board.choice=2;chart.File(board);
        Set(launch,"speed",3f);
        for(int i=0;i<3;i++)
        {
            Set(launch,"point",World(Local(i)+Vector3.forward*.15f));
            Call(run,"Step",launch,owner,.1f,0f,false);
        }
        Check((bool)Get(run,"done") && chart.planTrips==0 && chart.planBest==0,"a new vote cannot inherit the previous trial");
    }
}
#endif

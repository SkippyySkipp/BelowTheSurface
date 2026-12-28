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
    }
}
#endif

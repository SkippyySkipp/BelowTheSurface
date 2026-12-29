#if UNITY_EDITOR || SCRATCH
using System;
using System.Collections.Generic;
using UnityEngine;
using BelowTheSurface.Multiplayer;

public partial class HousingCheck
{
    static void SailCommand(PackRun route,int value,int pact)
    {
        RegionMove(route,value);
        if(value==5)RegionMove(route,1);
        if(route.regionView==5)RegionMove(route,pact-1);
    }
    static PackRun ReachStart(int game)
    {
        var route=RegionVoyage(game);
        RegionMove(route,5);
        if(route.Act(5,true))throw new Exception("Outer atlas opened early");
        for(int i=0;i<3;i++)
        {
            RegionMove(route,0);
            foreach(char cmd in RegionPath(route,1))SailCommand(route,cmd-'0',1);
            if(i<2)RegionMove(route,0);
        }
        RegionMove(route,3);
        return route;
    }
#if UNITY_EDITOR
    System.Collections.IEnumerator OuterPortraits(BelowTheSurface.Player.ExpansionCabin cabin,int game)
    {
        cabin.Select(game);
        var voyage=ReachStart(game);
        for(int district=0;district<=3;district++)
        {
            RegionMove(voyage,0);
            int lead=voyage.Drifting?voyage.RequestedLead:1;
            string path=RegionPath(voyage,lead,1);
            bool taken=false;
            for(int n=0;n<path.Length;n++)
            {
                if(!taken && n>=path.Length/2)
                {
                    Call(cabin,"Show",voyage,true);
                    string saved=JsonUtility.ToJson(voyage);
                    Call(cabin,"ChangeDistrictCamera");
                    var scene=(CoopSession.PackVista)Get(cabin,"scene");
                    var lens=(Camera)Get(cabin,"camera");
                    var stage=Get(scene,"expeditionStage");
                    var group=(Transform)Get(stage,"root");
                    var terrain=(Mesh)Get(stage,"terrain");
                    var bounds=terrain.bounds;
                    bool panels=terrain.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Normal) &&
                        terrain.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent);
                    foreach(var part in group.GetComponentsInChildren<MeshRenderer>(true))
                        foreach(var mat in part.sharedMaterials)
                            panels&=mat && mat.shader && mat.shader.isSupported && !UnityEditor.ShaderUtil.ShaderHasError(mat.shader);
                    for(int k=0;k<8;k++){scene.DrawDistrict(voyage,.07f);yield return null;}
                    float roll=Vector3.Dot(lens.transform.right,group.up);
                    Check(taken=scene.Traversing && Mathf.Abs(roll)<.001f && bounds.size.x>30 &&
                        panels && JsonUtility.ToJson(voyage)==saved,"Outer materials and horizon "+game+" route "+district);
                    EndUI("Outer"+game+"Page"+district);
                    var log=voyage.CopyRun();
                    RegionMove(log,5);scene.SyncDistrict(log);
                    bool readLog=!scene.Traversing && group;
                    RegionMove(log,0);scene.SyncDistrict(log);
                    Check(readLog && scene.Traversing && stage==Get(scene,"expeditionStage"),
                        "Return to 3D after log "+game+" route "+district);
                    if(district==1)
                    {
                        var earlier=ReachStart(game);
                        RegionMove(earlier,0);
                        scene.DrawDistrict(earlier,0);
                        Check(scene.Traversing && stage!=Get(scene,"expeditionStage"),
                            "Remote chart refresh after a missed atlas "+game);
                    }
                    Call(cabin,"ChangeDistrictCamera");
                    yield return null;
                    Check(!scene.Traversing && !group && !terrain,"Outer stage released "+game+" route "+district);
                }
                int key=path[n]-'0';
                RegionMove(voyage,key);
                if(key==5)RegionMove(voyage,1);
                if(voyage.regionView==5)
                {
                    if(district==0)
                    {
                        Call(cabin,"Show",voyage,true);
                        for(int j=0;j<6;j++)yield return null;
                        var buttons=(UnityEngine.UIElements.Button[])Get(cabin,"actions");
                        Check(buttons[0].enabledSelf && ActionCaption(buttons[0]).Contains(voyage.RegionStory.Left) &&
                            buttons[1].enabledSelf && ActionCaption(buttons[1]).Contains(voyage.RegionStory.Right) &&
                            !buttons[2].enabledSelf && buttons[4].enabledSelf,"Decision buttons "+game);
                        EndUI("Dilemma"+game);
                    }
                    RegionMove(voyage,0);
                }
            }
            Check(taken && voyage.regionView==4,"Filed outer portrait "+game+" route "+district);
            if(district==2 || district==3)
            {
                Call(cabin,"Show",voyage,true);
                for(int j=0;j<5;j++)yield return null;
                EndUI((district==2?"Outcome":"OpenDrift")+game);
            }
            RegionMove(voyage,district==2?3:0);
        }
    }
#endif
    void VerifyReachCrew()
    {
        var visits=new HashSet<string>();
        int longest=0,runs=0,charted=0;
        PackRun RestoreRoute(PackRun r)
        {
            var text=JsonUtility.ToJson(r.WorldCheckpoint());
            var loaded=JsonUtility.FromJson<PackRun>(text);
            longest=Math.Max(longest,text.Length);
            if(text.Length>4096 || loaded==null || !loaded.Sane || JsonUtility.ToJson(loaded)!=text ||
                r.RegionMap.Tiles!=loaded.RegionMap.Tiles)throw new Exception("Checkpoint failed at "+r.RegionMap.Name+" bytes "+text.Length);
            for(int n=0;n<6;n++)if(loaded.Act(n,false))throw new Exception("Visitor submitted a course command");
            if(JsonUtility.ToJson(loaded)!=text)throw new Exception("Visitor changed a route");
            return loaded;
        }
        PackRun Complete(PackRun r,int lead,int pact)
        {
            int before=r.outerLog, marks=r.driftStars;
            string route=RegionPath(r,lead,pact);
            int hearings=0;
            foreach(char cmd in route)
            {
                RegionMove(r,cmd-'0');
                if(cmd=='5')RegionMove(r,1);
                if(r.regionView!=5)continue;
                r=RestoreRoute(r);
                if(!r.CanMeet || r.regionCell!=r.RegionGoal('?') || r.regionPact!=0 || r.Act(3,true))
                    throw new Exception("Unexpected meeting");
                var withdrawn=r.CopyRun();
                RegionMove(withdrawn,4);
                if(withdrawn.regionView!=1 || withdrawn.outerLog!=before || withdrawn.regionPact!=0 ||
                    withdrawn.driftStars!=marks)throw new Exception("Meeting granted an early ending");
                int moves=r.regionTurns;
                RegionMove(r,pact-1);
                r=RestoreRoute(r);
                if(r.regionPact!=pact || r.regionTurns!=moves || r.outerLog!=before ||
                    (pact==1?!r.CalmRoute:!r.GateOpen))throw new Exception("Lost meeting choice");
                var restart=r.CopyRun();
                RegionMove(restart,5);RegionMove(restart,2);
                if(restart.regionPact!=0 || restart.regionJobs!=0 || restart.outerLog!=before || restart.regionTurns!=0)
                    throw new Exception("Restart retained a decision");
                hearings++;
            }
            if(hearings!=1 || r.regionView!=4 || r.RegionLead!=lead || r.regionPact!=pact ||
                r.regionTurns!=route.Length || r.driftStars!=marks+(r.Drifting && r.Honoured?1:0))
                throw new Exception("Wrong route result on "+r.RegionMap.Name);
            runs++;
            return RestoreRoute(r);
        }
        void PrintMap(PackRun r)
        {
            var chars=new char[30];
            for(int i=0;i<30;i++)chars[i]=r.RegionTile(i);
            Debug.Log($"REACH MAP {r.game} {r.seed} {r.regionSet} {r.regionPage} {r.DriftIndex} {r.regionReverse} {new string(chars)}");
            charted++;
        }
        for(int game=0;game<10;game++)
        {
            var start=ReachStart(game);
            int baseline=start.regionBook;
            Check(start.Sane && start.Beyond && !start.Drifting && start.regionView==1 && !start.Act(2,true) &&
                !start.Act(3,true),"Outer chart opens after three districts "+game);
            var bad=start.CopyRun();bad.regionPact=1;
            if(bad.Sane)throw new Exception("Pact outside field");
            bad=start.CopyRun();bad.outerLog=1;
            if(bad.Sane)throw new Exception("Orphaned ending");
            bad=start.CopyRun();bad.regionSet=2;
            if(bad.Sane)throw new Exception("Drift before three outer crossings");
            var route=start.CopyRun();
            RegionMove(route,5);
            if(route.Beyond || route.regionPage!=2)throw new Exception("Inner atlas not retained");
            RegionMove(route,5);
            for(int page=0;page<3;page++)
            {
                visits.Add(route.RegionMap.Name);
                if(route.RegionLegacy!=(page==0?0:2))throw new Exception("Pilot did not carry forward");
                for(int reverse=0;reverse<2;reverse++)
                {
                    RegionMove(route,reverse==0?0:2);
                    PrintMap(route);
                    for(int lead=1;lead<=2;lead++)
                    {
                        var copy=Complete(route.CopyRun(),lead,3-lead);
                        if(copy.LastPact(page)!=3-lead || copy.RegionTime(page,reverse==1)==0)
                            throw new Exception("Missing filed chart");
                    }
                    route=Complete(route,2-reverse,reverse+1);
                }
                Check(route.OutcomeAt(page)==3 && route.LastPact(page)==2 && route.regionBook==baseline &&
                    route.ChoiceMarks==2*(page+1),"Two endings and return crossing "+route.RegionMap.Name);
                RegionMove(route,page==2?3:0);
            }
            int log=route.outerLog;
            var beforeDrift=route.CopyRun();
            var repeat=new HashSet<string>();
            for(int serial=0;serial<8;serial++)
            {
                RegionMove(route,0);
                string tiles=route.RegionMap.Tiles;
                if(!repeat.Add(tiles))throw new Exception("Repeated drift");
                PrintMap(route);
                int pact=route.RequestedPact;
                route=Complete(route,route.RequestedLead,(serial&1)==0?pact:3-pact);
                if(route.DriftIndex!=serial || route.driftTrips!=serial+1 || route.RegionMap.Tiles!=tiles)
                    throw new Exception("Drift number changed on arrival");
                RegionMove(route,0);
            }
#if UNITY_EDITOR
            if(Application.companyName!="UnchartedIsolatedQA")throw new Exception("Isolated campaign profile required");
            ulong user=(ulong)UnityEngine.Random.Range(310000000,390000000);
            var source=new ShelfIdentity{current=user,reported=user,allowedPack=game};
            var shelf=new TidalShelf(source);
            string key=TidalShelf.Root(user,game)+"voyage";
            if(PlayerPrefs.HasKey(key) || PlayerPrefs.HasKey(key+".previous"))throw new Exception("Reserved QA slot in use");
            try
            {
                var fresh=route.CopyRun();
                var old=start.CopyRun();old.version=fresh.version+1;
                var stale=beforeDrift.CopyRun();stale.version=fresh.version+1;
                var missing=fresh.CopyRun();missing.driftStars--;
                var lost=fresh.CopyRun();lost.outerLog&=~1;
                Check(old.Sane && stale.Sane && missing.Sane && lost.Sane &&
                    shelf.Save(beforeDrift,user) && shelf.Save(fresh,user) && !shelf.Save(beforeDrift,user) &&
                    !shelf.Save(old,user) && !shelf.Save(stale,user) && !shelf.Save(missing,user) && !shelf.Save(lost,user) &&
                    JsonUtility.ToJson(shelf.Restore(game,out _))==JsonUtility.ToJson(fresh),
                    "Outer campaign retains endings and stars across stale saves "+game);
            }
            finally
            {
                PlayerPrefs.DeleteKey(key);PlayerPrefs.DeleteKey(key+".previous");PlayerPrefs.Save();
            }
#endif
            Check(route.driftStars==4 && route.driftTrips==8 && route.outerLog==log && route.regionBook==baseline &&
                route.score==start.score && route.stamps==start.stamps,"Fresh charts with independent drift records "+game);
            for(int n=0;n<100;n++)
            {
                var seed=route.CopyRun();
                seed.seed=82901+game*100+n;
                RegionMove(seed,0);
                PrintMap(seed);
                var tested=Complete(seed,seed.RequestedLead,seed.RequestedPact);
                if(!tested.Honoured || tested.driftStars!=route.driftStars+1)
                    throw new Exception("Unreachable star "+seed.game+" / "+seed.seed);
            }
            Check(runs==126*(game+1),"Every requested lead and decision earns its star across 100 seeded charts "+game);
            RegionMove(route,1);
            RegionMove(route,4);
            route=RestoreRoute(route);
            RegionMove(route,0);
            Check(!route.InRegion && route.Sane && route.driftTrips==8 && route.ChoiceMarks==6,
                "Original career after returning from the outer atlas "+game);
        }
        Check(visits.Count==30 && runs==1260 && charted==1140,"All outer decisions and drift routes");
        Debug.Log("REACH PASS "+runs+" crossings, "+charted+" charts, longest checkpoint "+longest);
    }
}
#endif

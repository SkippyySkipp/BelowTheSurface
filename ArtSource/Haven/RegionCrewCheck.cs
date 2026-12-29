#if UNITY_EDITOR || SCRATCH
using System;
using System.Collections.Generic;
using UnityEngine;
using BelowTheSurface.Multiplayer;

// Owner journeys in a disposable test project. No account, save slot or
// service is required to exercise the same commands the UI sends.
public partial class HousingCheck
{
    static PackRun RegionVoyage(int game,bool trial=false)
    {
        var run=new PackRun{game=game,model=0,seed=31+83*game,version=1,trial=trial};
        for(int j=0;j<350 && !run.done;j++)
            if(!run.Act(NextStep(run),true))throw new Exception("Failed to reach a region "+game);
        if(!run.done || !run.Sane)throw new Exception("No safe crossing "+game);
        return run;
    }
    static void RegionMove(PackRun run,int key)
    {
        if(!run.Act(key,true) || !run.Sane)throw new Exception("Bad district step "+key+" "+JsonUtility.ToJson(run));
    }
    // Check solvability by searching the actual movement / interaction
    // rules. No step teleports, sets progress or grants a discovery.
    static string RegionPath(PackRun start,int lead,int pact=1)
    {
        int State(PackRun r)=>r.regionCell+30*(r.regionGear+3*(r.RegionTide+3*r.regionJobs));
        var next=new Queue<(PackRun run,string path)>();
        var seen=new HashSet<int>{State(start)};
        next.Enqueue((start,""));
        while(next.Count!=0)
        {
            var current=next.Dequeue();
            for(int n=0;n<6;n++)
            {
                PackRun probe=current.run.CopyRun();
                RegionMove(probe,n);
                if(n==5)RegionMove(probe,1); // One deliberate wait.
                if(probe.regionView==5)RegionMove(probe,pact-1);
                if(probe.RegionLead!=0 && probe.RegionLead!=lead)continue;
                if(probe.regionView==4 && (probe.regionJobs&8)!=0)return current.path+n;
                if(probe.regionView==2 && seen.Add(State(probe)))next.Enqueue((probe,current.path+n));
            }
        }
        throw new Exception("No route to all points "+start.RegionMap.Name+" lead "+lead+" return "+start.regionReverse);
    }
    void VerifyRegionCrew()
    {
        PackRun Restored(PackRun run)
        {
            string text=JsonUtility.ToJson(run);
            var next=JsonUtility.FromJson<PackRun>(text);
            if(text.Length>4096 || !next.Sane || JsonUtility.ToJson(next)!=text || next.WorldCheckpoint()==null)
                throw new Exception("Failed to restore district "+text);
            return next;
        }
        void NoVisitorMove(PackRun run)
        {
            string before=JsonUtility.ToJson(run);
            for(int i=0;i<6;i++)if(run.Act(i,false))throw new Exception("Visitor changed owner chart");
            if(before!=JsonUtility.ToJson(run))throw new Exception("Denied action modified the district");
        }
        var names=new HashSet<string>();
        int completed=0;
        for(int game=0;game<10;game++)
        {
            var preview=RegionVoyage(game,true);
            Check(!preview.Act(5,true) && preview.Actions().Length==5 && preview.regionBook==0,"No chart in trial "+game);
            Check(preview.StartPractice() && preview.regionView==2 && preview.Sane &&
                !preview.StartPractice(),"standalone practice after three stops "+game);
            NoVisitorMove(preview);
            RegionMove(preview,5);
            RegionMove(preview,3);
            Check(!preview.InRegion && preview.OffersPractice && preview.StartPractice(),"withdraw practice "+game);
            foreach(char n in RegionPath(preview,1))
            {
                RegionMove(preview,n-'0');
                if(n=='5')RegionMove(preview,1);
            }
            Check(preview.regionView==4 && preview.regionBook==0 && preview.regionBest==0 &&
                !preview.Act(1,true) && !preview.Act(2,true) && preview.regionPage==0,"practice never files or unlocks "+game);
            RegionMove(preview,0);
            Check(preview.regionView==2 && preview.regionTurns==0,"fresh practice "+game);
            RegionMove(preview,5);
            RegionMove(preview,3);
            Check(preview.Sane && preview.OffersPractice && preview.trial && !preview.CanExplore,"practice returns to trial "+game);
            var finish=RegionVoyage(game);
            NoVisitorMove(finish);
            for(int lead=1;lead<=2;lead++)
            {
                var r=finish.CopyRun();
                Check(r.Actions().Length==6 && r.Actions()[5]=="Expeditions","Owner expedition button "+game);
                RegionMove(r,5);
                Check(r.regionView==1 && !r.Act(2,true) && !r.Act(3,true),"No skipping maps or return run "+game);
                for(int district=0;district<3;district++)
                {
                    Check(r.regionPage==district && r.RegionLegacy==(district==0?0:3-lead),"Approach inherits last crossing "+game);
                    names.Add(r.RegionMap.Name);
                    var cells=r.RegionMap.Tiles;
                    if(cells.Length!=30)throw new Exception("Invalid district width");
                    foreach(char c in "@AB?EG")if(cells.IndexOf(c)<0 || cells.IndexOf(c)!=cells.LastIndexOf(c))
                        throw new Exception("Missing or repeated point "+c+" in "+r.RegionMap.Name);
                    for(int reverse=0;reverse<2;reverse++)
                    {
                        RegionMove(r,reverse==0?0:2);
                        int aim=reverse==0?lead:3-lead;
                        int prior=r.regionBook;
                        RegionMove(r,5);
                        NoVisitorMove(r);
                        r=Restored(r);
                        RegionMove(r,1);
                        RegionMove(r,5);RegionMove(r,2);
                        Check(r.regionTurns==0 && r.regionBook==prior && r.regionReverse==(reverse==1),"Restart keeps earlier work");
                        var path=RegionPath(r,aim);
                        int step=0;
                        foreach(char cmd in path)
                        {
                            if(r.regionBook!=prior)throw new Exception("District stamped before reaching exit");
                            RegionMove(r,cmd-'0');
                            if(cmd=='5')RegionMove(r,1);
                            if(++step==path.Length/2){r=Restored(r);NoVisitorMove(r);}
                        }
                        r=Restored(r);
                        Check(r.regionView==4 && r.RegionLead==aim && (r.RegionRecord(district)&4)!=0 &&
                            r.RegionTime(district,reverse==1)==path.Length && r.regionTurns==path.Length,
                            "Both jobs, discovery and shortest route "+r.RegionMap.Name);
                        completed++;
                    }
                    RegionMove(r,0);
                }
                Check(r.RegionProgress==12 && r.score==finish.score && r.stamps==finish.stamps &&
                    r.stripA==finish.stripA && r.stripB==finish.stripB && r.journal==finish.journal,
                    "Districts never overwrite passage results "+game);
                RegionMove(r,4);
                var broken=r.CopyRun();broken.regionPage=3;Check(!broken.Sane,"Invalid district");
                broken=r.CopyRun();broken.regionBook&=~31;Check(!broken.Sane,"Missing upstream district");
                broken=r.CopyRun();broken.regionTurns=1;Check(!broken.Sane,"No stray step on passage");
                RegionMove(r,5);RegionMove(r,0);
                broken=r.CopyRun();broken.regionTrail=0;Check(!broken.Sane,"Reject missing route");
                broken=r.CopyRun();broken.regionGear=-1;Check(!broken.Sane,"Reject foreign equipment");
                RegionMove(r,5);RegionMove(r,3);RegionMove(r,4);
                RegionMove(r,0);r=Restored(r);
                Check(!r.done && !r.InRegion && r.RegionProgress==12 && !r.Act(5,true),"Resume ordinary career after districts");
            }
        }
        Check(completed==120 && names.Count==30,"All 30 district maps, both leads, both directions");
    }

#if UNITY_EDITOR
    // Called with the test title document already rendering to its own target.
    // Show a completed local run for presentation only. No permits, mock
    // users, save writes or purchases are used in this rendering check.
    System.Collections.IEnumerator RegionChartFrame(UnityEngine.UIElements.VisualElement root,Transform mount)
    {
        using(var cabin=new BelowTheSurface.Player.ExpansionCabin(root,mount,null,null))
        {
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-outerDistricts")>=0)
            {
                for(int game=0;game<10;game++)yield return OuterPortraits(cabin,game);
                yield break;
            }
            var r=RegionVoyage(0);
            Call(cabin,"Show",r,true);
            var buttons=(UnityEngine.UIElements.Button[])Get(cabin,"actions");
            Check(buttons.Length==6 && buttons[5].enabledSelf && ActionCaption(buttons[5]).Contains("Expeditions"),"Title expedition control");
            RegionMove(r,5);RegionMove(r,0);
            foreach(char step in "3332331222")RegionMove(r,step-'0');
            Call(cabin,"Refresh",true);
            for(int i=0;i<7;i++)yield return null;
            var view=(UnityEngine.UIElements.VisualElement)Get(cabin,"expedition");
            Check(view!=null && view.worldBound.width>500 && view.worldBound.height>=210 &&
                ActionCaption(buttons[5]).Contains("Log") && buttons[5].worldBound.xMax<=root.worldBound.xMax,"Rendered district and six choices fit");
            EndUI("RegionChart");
            yield return TraverseDistrict(cabin,0,"33323");
            Call(cabin,"Show",r,true);
            RegionMove(r,5);RegionMove(r,3);RegionMove(r,4);
            Call(cabin,"Refresh",true);
            Check(Get(cabin,"expedition")==null && ((Camera)Get(cabin,"camera")).enabled,"Remove sheet and restore preview");
            cabin.Select(8);
            var film=RegionVoyage(8);
            RegionMove(film,5);RegionMove(film,0);
            foreach(char step in "33333")RegionMove(film,step-'0');
            Call(cabin,"Show",film,true);
            for(int i=0;i<6;i++)yield return null;
            Check(film.RegionShot==1 && film.Guide().Contains("B "),"A camera subject in range and B bearing");
            EndUI("RegionFilm");
            string[] approaches={"","22223313","223333","0110033433","30332222","0","23433","332323342","33333","33210"};
            for(int game=1;game<10;game++)yield return TraverseDistrict(cabin,game,approaches[game]);
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-allDistricts")>=0)
                for(int game=0;game<10;game++)yield return AdditionalDistricts(cabin,game);
            for(int game=0;game<10;game++)
            {
                cabin.Select(game);
                var trial=RegionVoyage(game,true);
                Call(cabin,"Show",trial,true);
                yield return null;
                Check(buttons[5].enabledSelf && ActionCaption(buttons[5]).Contains("Practice"),"trial practice button "+game);
                Call(cabin,"Drive",5);
                Check(trial.InField && trial.trial && trial.regionPage==0 && trial.Sane,"trial through title controls "+game);
                if(!trial.InField)continue;
                Call(cabin,"ChangeDistrictCamera");
                for(int n=0;n<5;n++)yield return null;
                Check(((Camera)Get(cabin,"camera")).enabled,"trial 3D view "+game);
                if(game==9)EndUI("TrialRail");
                Call(cabin,"Drive",5);
                Call(cabin,"Drive",3);
                Check(trial.OffersPractice && trial.regionBook==0 && Get(cabin,"expedition")==null &&
                    ((Camera)Get(cabin,"camera")).enabled,"trial withdrawal restores shelf "+game);
            }
        }
    }
    System.Collections.IEnumerator AdditionalDistricts(BelowTheSurface.Player.ExpansionCabin cabin,int game)
    {
        cabin.Select(game);
        var trip=RegionVoyage(game);
        RegionMove(trip,5);
        for(int page=0;page<3;page++)
        {
            RegionMove(trip,0);
            var path=RegionPath(trip,1);
            for(int j=0;j<path.Length;j++)
            {
                if(page!=0 && j==path.Length/2)
                {
                    var state=JsonUtility.ToJson(trip);
                    Call(cabin,"Show",trip,true);
                    Call(cabin,"ChangeDistrictCamera");
                    var scene=(CoopSession.PackVista)Get(cabin,"scene");
                    var stage=Get(scene,"expeditionStage");
                    var lens=(Camera)Get(cabin,"camera");
                    var map=(Mesh)Get(stage,"terrain");
                    var set=(Transform)Get(stage,"root");
                    for(int n=0;n<8;n++){scene.DrawDistrict(trip,.07f);yield return null;}
                    Check(trip.regionPage==page && lens.enabled && cameraReady(lens,set) && map &&
                        map.vertexCount>20000 && JsonUtility.ToJson(trip)==state,"stable district "+game+" page "+page);
                    EndUI("District"+game+"Page"+page);
                    Call(cabin,"ChangeDistrictCamera");
                    yield return null;
                    Check(!set && !map && !scene.Traversing,"disposed district "+game+" page "+page);
                }
                RegionMove(trip,path[j]-'0');
                if(path[j]=='5')RegionMove(trip,1);
            }
            RegionMove(trip,0);
        }
        bool cameraReady(Camera eye,Transform stage)
        {
            Vector3 p=stage.InverseTransformPoint(eye.transform.position);
            return float.IsFinite(p.sqrMagnitude) && p.y>1 && eye.targetTexture && eye.targetTexture.IsCreated();
        }
    }
    System.Collections.IEnumerator TraverseDistrict(BelowTheSurface.Player.ExpansionCabin cabin,int game,string approach)
    {
        cabin.Select(game);
        var trip=RegionVoyage(game);
        RegionMove(trip,5);RegionMove(trip,0);
        for(int i=0;i<approach.Length-1;i++)RegionMove(trip,approach[i]-'0');
        Call(cabin,"Show",trip,true);
        var scene=(CoopSession.PackVista)Get(cabin,"scene");
        var lens=(Camera)Get(cabin,"camera");
        var before=lens.transform.localPosition;
        var facing=lens.transform.localRotation;
        var target=lens.targetTexture;
        string state=JsonUtility.ToJson(trip);
        Check(!lens.enabled && !scene.Traversing,"Chart opens first "+game);
        Call(cabin,"ChangeDistrictCamera");
        var stage=Get(scene,"expeditionStage");
        var group=(Transform)Get(stage,"root");
        var sheet=(UnityEngine.UIElements.VisualElement)Get(stage,"markers");
        var mesh=(Mesh)Get(stage,"terrain");var water=(Mesh)Get(stage,"waterMesh");
        var material=(Material)Get(stage,"pool");
        var banks=(Texture2D)Get(stage,"shallows");
        bool surface=game is 2 or 5 or 7;
        Check(surface?banks && banks.width==256 && material.GetTexture("_DistrictReefs")==banks &&
            !banks.isReadable && material.GetFloat("_District")==1:!banks,
            "district shore matches actual waterline "+game);
        Check(lens.enabled && scene.Traversing && state==JsonUtility.ToJson(trip) && sheet.parent!=null,"Local camera only "+game);
        var start=lens.transform.localPosition;
        RegionMove(trip,approach[approach.Length-1]-'0');
        Call(cabin,"Refresh",true);
        state=JsonUtility.ToJson(trip);
        for(int n=0;n<12;n++){scene.DrawDistrict(trip,.058f);yield return null;}
        EndUI("Region3D"+game);
        Check(material.shader && material.shader.isSupported && !UnityEditor.ShaderUtil.ShaderHasError(material.shader),
            "District water rendered with a valid shader "+game);
        Check((lens.transform.localPosition-start).sqrMagnitude>.16f && trip.Sane &&
            state==JsonUtility.ToJson(trip),"Follow the moving party without advancing the tide "+game);
        Call(cabin,"ChangeDistrictCamera");
        yield return null;yield return null;
        Check(!lens.enabled && !scene.Traversing && !group && !mesh && !water && !material && !banks && sheet.parent==null &&
            lens.targetTexture==target && lens.transform.localPosition==before && Quaternion.Angle(lens.transform.localRotation,facing)<.1f,
            "Restored chart, camera and targets "+game);
    }
#endif
}
#endif

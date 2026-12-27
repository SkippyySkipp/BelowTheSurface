#if UNITY_EDITOR
using System;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.UIElements;

// Installed with TideVaultCheck in the isolated play-mode project.
public partial class HousingCheck
{
    void VerifyParkCrew()
    {
        if(Application.companyName!="UnchartedIsolatedQA")throw new Exception("Disposable QA profile required");
        var mock=new DockFixture{account=(ulong)UnityEngine.Random.Range(305000000,390000000)};
        var shelf=new TidalShelf(mock);
        string key=TidalShelf.Root(mock.account,6)+"voyage";
        if(PlayerPrefs.HasKey(key) || PlayerPrefs.HasKey(key+".previous"))throw new Exception("Expected a fresh gallery account");
        bool Service(PackRun r)
        {
            for(int i=0;i<18 && r.phase!=3;i++)if(!r.Act(NextStep(r),true))return false;
            return r.phase==3 && r.Sane;
        }
        bool Design(PackRun r,int bed,int chairs,int path,bool owner)
        {
            if(r.phase!=4)return false;
            for(int i=0;i<3 && bed!=r.ReefProfile(r.first);i++)if(!r.Act(0,owner))return false;
            for(int i=0;i<3 && chairs!=r.Arrangement;i++)if(!r.Act(1,owner))return false;
            for(int i=0;i<3 && path!=r.SwimRoute;i++)if(!r.Act(2,owner))return false;
            return r.Sane && r.ReefProfile(r.first)==bed && r.Arrangement==chairs && r.SwimRoute==path;
        }
        try
        {
            var r=shelf.Begin(6,false,8,out var owner);
            Check(Service(r),"optional rehearsal uses the existing backstage door");
            int version=r.version;
            Check(!r.Act(2,false) && r.version==version,"visitor cannot open a private design session");
            Check(r.Act(3,true) && r.Act(4,true) && r.Act(4,true) && r.parkCrew &&
                r.Act(3,false) && r.Act(2,false) && r.Act(2,false) && r.phase==4,
                "invitation covers backstage design as well as a new habitat");
            int wing=r.first;
            int[] totals=new int[4];
            bool valid=true;
            for(int i=0;i<27;i++)
            {
                valid&=Design(r,i%3,i/3%3,i/9,false);
                totals[r.Interest]++;
                valid&=r.journal==0 && r.visited==0 && r.ReefProfile((wing+1)%3)==0;
            }
            Check(valid && totals[0]==8 && totals[1]==12 && totals[2]==6 && totals[3]==1,
                "27 guest previews change interest without committing a design");
            Check(r.Act(4,false) && r.phase==3 && r.plan==0 && r.Arrangement==0 && r.SwimRoute==0 &&
                r.ReefProfile(wing)==0,"discard restores the original layout and water circuit");
            Check(r.Act(2,false) && Design(r,2,1,2,false) && r.Act(3,false) &&
                r.ReefProfile(wing)==2 && r.Arrangement==1 && r.SwimRoute==2,
                "authorized co-designer fits bed and site options");
            Check(r.Act(2,false) && Design(r,r.PreferredBed,r.PreferredSeats,r.PreferredRoute,false) &&
                r.Interest==3 && shelf.Save(r,owner),"suspend a recommendation rehearsal");
            r=shelf.Restore(6,out owner);
            Check(r is {phase:4,parkCrew:false,Interest:3} && !r.Act(3,false) && !r.Act(4,false) &&
                r.Act(3,true) && r.phase==3 && r.plan==0,"resumed proposal stays editable by its owner only");
            int bed=r.ReefProfile(wing),chairs=r.Arrangement,path=r.SwimRoute;
            for(int i=0;i<15 && r.leg==0;i++)r.Act(NextStep(r),false);
            Check(r.leg==1 && r.TourSeals==1 && r.Recommended(wing) && !r.parkCrew,
                "visiting guide finishes the tour and earns one recommendation");
            Check(r.Act(2,true) && r.Park==0 && r.ReefProfile(wing)==0 && r.Arrangement==0 && r.SwimRoute==0 &&
                !r.Recommended(wing) && r.Act(2,true) && r.Act(2,true) &&
                r.ReefProfile(wing)==bed && r.Arrangement==chairs && r.SwimRoute==path && r.Recommended(wing),
                "shore layouts and recommendation histories stay separate");
            for(int i=0;i<100 && !r.done;i++)r.Act(NextStep(r),true);
            Check(r.done && r.Act(0,true) && r.round==1 && r.Recommended(wing) && r.ReefProfile(wing)==bed &&
                r.Arrangement==chairs && r.SwimRoute==path && shelf.Save(r,owner),
                "a new licensed trip keeps the designed park");
            r=shelf.Restore(6,out owner);
            Check(r.round==1 && r.Recommended(wing) && r.ReefProfile(wing)==bed &&
                r.Arrangement==chairs && r.SwimRoute==path,"layout and review restored from the account campaign");
            var invalid=shelf.Begin(6,true,0,out _);
            invalid.visited=3<<25;
            Check(!invalid.Sane,"fourth reef profile rejected");
            invalid.visited=0;invalid.journal=3<<19;
            Check(!invalid.Sane,"fourth fish path rejected");
            invalid.journal=1<<29;
            Check(!invalid.Sane,"cannot recommend an unvisited wing");

            using var cabin=new ExpansionCabin(new VisualElement(),transform,null,null);
            cabin.Select(6);
            Call(cabin,"Begin",true);
            var play=(PackRun)Get(cabin,"playing");
            var scene=(CoopSession.PackVista)Get(cabin,"scene");
            for(int i=0;i<18 && play.phase!=3;i++)Call(cabin,"Drive",NextStep(play));
            Call(cabin,"Drive",2);
            Check(play.phase==4 && play.Actions()[3]=="Fit","title trial opens the rehearsal controls");
            var visitors=(Transform[])Get(scene,"tourGroup");
            var seats=(Transform[])Get(scene,"parkSeats");
            var fronds=(Transform[])Get(scene,"parkFronds");
            int centre=play.first*9+(play.Gallery(play.first)-1)*3+1;
            bool LooksIn(int id)=>Vector3.Dot(visitors[id].localRotation*Vector3.back,Vector3.forward)>.77f;
            int wrongBed=(play.PreferredBed+1)%3,wrongSeats=(play.PreferredSeats+1)%3,wrongRoute=(play.PreferredRoute+1)%3;
            Check(Design(play,wrongBed,wrongSeats,wrongRoute,true),"mismatched plan preview");
            scene.Draw(play,0);
            float seatX=seats[2*play.first].localPosition.x;
            float height=fronds[centre].localScale.y;
            Check(visitors[0].gameObject.activeInHierarchy && visitors[1].gameObject.activeInHierarchy &&
                !LooksIn(0) && !LooksIn(1),"both guests turn away from an unsuitable plan");
            Design(play,play.PreferredBed,wrongSeats,wrongRoute,true);
            scene.Draw(play,0);
            Check(LooksIn(0) && !LooksIn(1) && Mathf.Abs(height-fronds[centre].localScale.y)>.05f,
                "changing reef height attracts the guide first");
            Design(play,play.PreferredBed,play.PreferredSeats,play.PreferredRoute,true);
            scene.Draw(play,0);
            Check(LooksIn(0) && LooksIn(1) && Mathf.Abs(seatX-seats[2*play.first].localPosition.x)>.35f,
                "moving the seats and changing the fish path attracts both visitors");
            Check(play.Act(3,true) && play.phase==3 && !play.CheckedRoom,"verify the water after a layout change");
            for(int i=0;i<90 && !play.done;i++)play.Act(NextStep(play),true);
            Check(play.done && play.TourSeals>0 && play.Act(0,true) && play.visited==0 && play.journal==0 &&
                play.Park==0 && play.Sane,"trial replay clears designs and recommendations");
            bool safe=true;
            for(int route=0;route<3;route++)for(int profile=0;profile<3;profile++)
                for(int i=0;i<12;i++)for(int n=0;n<80;n++)
                {
                    var point=CoopSession.PackVista.ParkSwim(route,profile,i,n*.131f,out float yaw);
                    safe&=float.IsFinite(yaw) && point.y>.6f && point.y<2 &&
                        point.x*point.x+point.z*point.z<1;
                }
            Check(safe,"8640 fish path samples stay inside the rotunda with finite headings");
        }
        finally
        {
            PlayerPrefs.DeleteKey(key);
            PlayerPrefs.DeleteKey(key+".previous");
            PlayerPrefs.Save();
        }
    }
}
#endif

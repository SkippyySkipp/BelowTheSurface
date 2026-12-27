#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using BelowTheSurface.Multiplayer;
using CityView=BelowTheSurface.Multiplayer.CoopSession.PackVista;

public partial class HousingCheck
{
    void VerifyCityCrew()
    {
        var shelf=new TidalShelf(new DockFixture());
        PackRun Copy(PackRun r)=>JsonUtility.FromJson<PackRun>(JsonUtility.ToJson(r));
        bool Cross(PackRun r,int page)
        {
            if(!r.Act(page/3,false))return false;
            for(int i=0;i<=page%3;i++)if(!r.Act(4,false))return false;
            return r.Act(3,false) && r.phase==1 && r.CityPage==page && r.Sane;
        }
        var trial=shelf.Begin(3,true,0,out _);
        Check(Cross(trial,3) && trial.Act(4,false) && trial.Meeting,"a guest can follow Ari into the tower");
        int revision=trial.version;
        Check(!trial.Act(1,false) && revision==trial.version && trial.SavedAccounts==0,
            "the far landing cannot complete a trail without a clue");
        Check(trial.Act(0,false) && trial.Act(2,false) && trial.plan==3 && trial.Act(3,false) &&
            trial.plan==0 && trial.phase==0 && trial.futures==0 && trial.SavedAccounts==0,
            "rewind cancels the proposed alternative without touching the archive");
        Check(trial.Act(3,false) && trial.Act(4,false) && trial.Act(4,false) && !trial.Meeting &&
            trial.Act(1,false) && trial.StreetAccount==0 && trial.Act(0,true),
            "leaving the trail restores the original arch reading");
        for(int s=0;s<2;s++)
            Check(Cross(trial,3) && trial.Act(4,false) && trial.Act(2*s,false) && trial.Act(1,false) && trial.Act(0,true),
                "keep alternative "+s+" for the same district");
        Check(trial.done && trial.SavedStreets==1 && trial.SavedAccounts==2 && trial.Act(0,true) &&
            trial.Sane && trial.visited==0 && trial.futures==0 && trial.plan==0,"replay resets both rows in a trial");

        var city=shelf.Begin(3,false,7,out _);
        var accounts=new HashSet<string>();
        for(int page=0;page<9;page++)
        for(int side=0;side<2;side++)
        {
            int index=page*2+side;
            if(city.done)Check(city.Act(0,true) && city.SavedAccounts==index,"new passage retains lane stories "+index);
            Check(Cross(city,page) && city.Act(4,false) && city.Meeting && city.Act(side*2,false) &&
                city.Sane && city.plan==side+2,"the kept district offers both resident clues "+index);
            city=Copy(city);
            Check(city.Sane && city.Act(1,false) && city.phase==2 && city.StreetAccount==side+1 &&
                city.Guide().Length>45 && accounts.Add(city.Guide()),"distinct resident evidence after reload "+index);
            revision=city.version;
            Check(!city.Act(0,false) && revision==city.version && !city.HasAccount(page,side+1),
                "guest cannot commit a resident's account "+index);
            Check(city.Act(0,true) && city.Sane && city.HasAccount(page,side+1) && city.SavedAccounts==index+1,
                "only owner preserves a new account "+index);
        }
        Check(city.done && city.SavedStreets==9 && city.SavedAccounts==18 && city.Act(0,true) &&
            Cross(city,0) && city.Act(0,false) && city.Act(2,false),"legacy and alternate readings coexist");
        var viewed=new HashSet<string>();
        for(int i=0;i<9;i++)
        {
            int before=city.FutureSeen;
            viewed.Add(city.Guide());
            city.Act(3,false);
            city=Copy(city);
            bool west=city.Sane && city.FutureSeen==before && city.StreetAccount==1 && viewed.Add(city.Guide());
            Check(west && city.Act(4,false) && city.StreetAccount==2 && viewed.Add(city.Guide()) &&
                city.Act(4,false) && city.StreetAccount==0 && city.Act(1,false),"compare west, east and original without editing "+i);
        }
        Check(viewed.Count==27 && city.Act(2,false) && city.CityPage==0 && city.phase==2 &&
            city.Act(0,true) && city.SavedAccounts==18,"27 different readings, one unaltered proposal");
        var bad=Copy(city);
        bad.futures=1;bad.latest=1;
        Check(!bad.Sane,"reject extension without a base page");
        bad=Copy(city);bad.plan=3;
        Check(!bad.Sane,"reject a side quest in a dry, unopened street");

        // Walk the exact same lane on both sides of the tide. These are the
        // production motion and proximity checks used by both studios.
        int walked=0;
        for(int design=0;design<27;design++)
        for(int street=0;street<3;street++)
        for(int side=0;side<2;side++)
        {
            var walk=shelf.Begin(3,true,design,out _);
            float x=(street-1)*4.6f;
            walk.Act(street,false);walk.Act(4,false);
            var start=new Vector2(x,-2.131f);
            var blocked=CityView.AdvanceStreet(walk,new Vector2(street==1?-4.6f:0,-2.131f),Vector2.up*6);
            if(blocked.y> -1.82f || !CityView.StreetSpot(walk,street,start))continue;
            var point=CityView.AdvanceStreet(walk,start,Vector2.up*3.2f);
            if(point.y<1 || !walk.Act(3,false) || !CityView.StreetSpot(walk,4,point) || !walk.Act(4,false))continue;
            float turn=CityView.SideStreet(walk,street,side);
            point=CityView.AdvanceStreet(walk,point,new Vector2(0,turn-point.y));
            point=CityView.AdvanceStreet(walk,point,new Vector2(side==0?-1.38f:1.38f,0));
            if(!CityView.StreetSpot(walk,2*side,point) || CityView.StreetSpot(walk,2-2*side,point) ||
                !walk.Act(2*side,false) || CityView.StreetSpot(walk,1,point))continue;
            var wall=CityView.AdvanceStreet(walk,point,Vector2.up*5);
            if(wall.y-turn>.55f)continue;
            point=CityView.AdvanceStreet(walk,point,new Vector2(x-point.x,0));
            point=CityView.AdvanceStreet(walk,point,Vector2.up*6);
            if(!CityView.StreetSpot(walk,1,point) || !walk.Act(1,false) || walk.StreetAccount!=side+1)continue;
            walked++;
        }
        Check(walked==162,"both alleys and the far landing reachable in every district of all 27 plans");
        var change=shelf.Begin(3,true,12,out _);
        var guest=CityView.AdvanceStreet(change,new Vector2(-4.6f,-2.13f),Vector2.up*6);
        change.Act(2,true);
        guest=CityView.AdvanceStreet(change,guest,Vector2.zero);
        Check(guest.y< -1.84f && CityView.StreetSpot(change,0,guest),"closing a distant guest's gate returns them to the quay");
    }
}
#endif

#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using BelowTheSurface.Multiplayer;

public partial class HousingCheck
{
    void VerifyFilmCrew()
    {
        PackRun Copy(PackRun r)=>JsonUtility.FromJson<PackRun>(JsonUtility.ToJson(r));
        int subjects=0,moves=0;
        var titles=new HashSet<string>();
        for(int i=0;i<9;i++)
        {
            var r=new PackRun{game=8,version=1,seed=695+7*i,model=0,trial=i%2==0};
            for(int j=0;j<i;j++)r.Act(0,false);
            subjects|=1<<(3*r.FilmSubject+r.Backlot);
            Check(r.Sane && r.Casting && !r.Act(3,false) && !r.Act(4,false),"scout without directing "+i);
            for(int genre=0;genre<3;genre++)
            {
                for(int scene=0;scene<6;scene++)titles.Add(r.Intertitle(scene,scene%3));
                r.Act(1,true);
            }
            for(int j=0;j<i%3;j++)r.Act(1,true);
            var live=new CoopSession.StageRole();
            var visitor=new CoopSession.Berth{id=2,dock=1};
            var other=new CoopSession.Berth{id=3,dock=1};
            var stranger=new CoopSession.Berth{id=2,dock=1};
            Check(!live.SetCue(r,new CoopSession.Berth{id=1,dock=1},30) && !live.SetCue(r,visitor,32) &&
                live.SetCue(r,visitor,30) && !live.SetCue(r,other,30) && !live.SetCue(r,other,32) &&
                !live.SetCue(r,stranger,32) && !live.Matches(2,stranger) && live.Matches(2,visitor),
                "only one live actor, never a recycled berth "+i);
            Check(r.Act(3,true) && r.staged && !r.Casting,"director begins shoot "+i);
            for(int shot=0;shot<r.Span;shot++)
            {
                int cue=1+shot%4;
                for(int n=0;n<4 && live.Cue(shot)!=cue;n++)live.SetCue(r,visitor,32);
                var moment=JsonUtility.FromJson<CoopSession.StageRole>(JsonUtility.ToJson(live));
                Check(live.Cue(shot)==cue && moment.Cue(shot)==cue && moment.source==null &&
                    !moment.Matches(2,visitor),"cue replicated without server reference "+i+" / "+shot);
                for(int n=0;n<2 && r.first!=r.Good;n++)r.Act(0,false);
                for(int n=0;n<2 && r.second!=r.Signal;n++)r.Act(1,false);
                int move=(i+shot*3)%9;
                for(int n=0;n<=move;n++)r.Act(2,false);
                Check(r.phase==1 && r.choice==move && !r.Act(4,false) && !r.Act(3,false) &&
                    r.Act(3,true) && r.Sane && r.frames==shot+1 && r.SceneId(shot)==shot &&
                    r.CameraMove(shot)==move,"guest frames and director shoots "+i+" / "+shot);
                if(!r.Sane || r.frames!=shot+1)return;
                moves|=1<<r.CameraMove(shot);
                r=Copy(r);
            }
            Check(r.Cutting && r.FestivalCut && !r.Act(1,false) && !r.Act(4,false),"private cut and three rigs "+i);
            var old=Copy(r);
            old.visited=0;
            Check(old.Sane && old.SceneId(1)==1 && old.CameraMove(0)==old.Shot(0)/27 &&
                old.Act(1,true) && old.SceneId(old.Span-1)==0 && old.Sane,"legacy reel upgrades on edit "+i);
            var bad=Copy(r);
            bad.visited=(bad.visited&~31)|31;
            Check(!bad.Sane,"reject unknown film take "+i);
            bad.visited=(r.visited&~31)|((r.visited>>5)&31);
            Check(!bad.Sane,"reject a duplicated take "+i);
            var caption=r.EditedCaption(0);
            int mark=r.CameraMove(0);
            Check(r.Act(1,true) && r.edit==r.Span-1 && r.EditedCaption(r.edit)==caption &&
                r.CameraMove(r.edit)==mark && r.SceneId(r.edit)==0 && r.Sane,"caption and movement follow swapped cut "+i);
            Check(live.Cue(r.SceneId(r.edit))==1 && live.Cue(r.SceneId(0))==1+(r.Span-1)%4 &&
                !live.SetCue(r,visitor,32),"scene cue survives rearrangement and locks at edit "+i);
            Check(r.Act(2,true) && r.EditedCaption(r.edit)!=caption,"director can change the intertitle "+i);
            for(int n=0;n<9;n++)r.Act(3,true);
            int before=r.score;
            Check(r.Sane && r.CameraMove(r.edit)==mark && r.FestivalCut && r.Act(4,true) && r.HasReel &&
                r.score==before+19,"edit cycles all moves and earns one festival bonus "+i);
            var room=new CoopSession.Berth{id=1,dock=1,stunt=live,pack=r};
            Check(!JsonUtility.ToJson(r).Contains("stunt") && !live.SetCue(r,visitor,32) &&
                JsonUtility.FromJson<CoopSession.Berth>(room.Snapshot(false)).stunt.Cue(r.SceneId(r.edit))==1,
                "performance is live only "+i);
            Call(session,"ClearRole",room);
            Check(room.stunt.actor==0 && room.stunt.marks==0 && room.pack==r && room.packSerial==1 &&
                room.stunt.Cue(0)==0 && room.stunt.source==null,"withdraw without changing reel "+i);
            r=Copy(r);
            Check(r.Sane && r.SceneId(r.edit)==0 && r.Act(4,true) && r.score==before+19 &&
                r.Act(0,true) && r.Casting && r.visited==0 && r.Sane,"screen again cannot duplicate points "+i);
        }
        Check(subjects==511 && moves==511 && titles.Count==54,"nine sets, nine moves and 54 silent captions");
    }
}
#endif

#if UNITY_EDITOR
using System.Collections.Generic;
using BelowTheSurface.Ocean;
using UnityEngine;

public partial class HousingCheck
{
    void VerifyReefCrew()
    {
        const int guest=6,captain=7;
        var c=new MorrowCut{revision=2,seat=1,center=new Vector3(12,-8.6f,56)};
        bool Touch(int i,int records=captain)=>c.TouchEye(i,c.revision,records,true);
        bool Finish()
        {
            // Search subsets of the three visible switches, without assuming
            // any hard-coded order or using extra presses to reset a mistake.
            for(int mask=0;mask<8;mask++)
            {
                int shape=c.eyeMask;
                for(int n=0;n<3;n++)if((mask&(1<<n))!=0)shape^=c.EyeLink(n);
                if(shape!=c.EyeGoal)continue;
                for(int n=0;n<3;n++)if((mask&(1<<n))!=0 && !Touch(n,n==1?guest:captain))return false;
                return c.EyeAnswer;
            }
            return false;
        }
        bool Gaze()
        {
            var from=c.center+MorrowCut.Cluster+new Vector3(1.21f,.06f,-.21f);
            for(int i=0;i<4;i++)
            {
                var aim=(c.EyePoint(i)-from).normalized;
                if(c.SightEye(from,aim)!=(i==3 && !c.EyeAnswer?-1:i) || c.SightEye(from,-aim)!=-1 ||
                    c.SightEye(from-3*aim,aim)!=-1)return false;
            }
            return true;
        }
        Check(!Touch(-1) && !Touch(3) && !Touch(0,3) && !Touch(1,4) && !c.TouchEye(0,2,captain,false) &&
            !c.TouchEye(0,1,captain,true) && c.revision==2 && c.eyePage==0 && Gaze(),
            "reef requires close sight, lamp, photograph and eye record before opening a pattern");
        Check(Touch(0) && c.EyeGroup==0 && c.eyeMask==0 && c.eyeTurns==0 &&
            !c.TouchEye(1,2,guest,true) && !Touch(1,2) && c.revision==3,
            "late observer cannot switch the pattern on another diver's opening gesture");
        Check(Touch(0,guest) && c.eyeMask==3 && !c.EyeAnswer && c.eyeTurns==1,
            "a crew member with the photo can reverse two linked eyelids at once");
        c=JsonUtility.FromJson<MorrowCut>(JsonUtility.ToJson(c));
        Check(c.eyeMask==3 && c.seat==1 && Touch(0) && c.eyeMask==0 && Finish() && Gaze() &&
            c.eyeStories!=0 && c.eyePerfect==0 && c.EyeHint(3)==c.EyeStory,
            "swimming away preserves work, a replay reverses a move and the fourth eye remembers the ending");
        int first=c.eyePage;
        var stories=new HashSet<string>{c.EyeStory};
        bool clean=true;
        for(int group=0;group<3;group++)
        {
            for(int run=0;run<7;run++)
            {
                int old=c.revision;
                clean&=Touch(group) && !c.TouchEye(group,old,captain,true) && c.EyeGroup==group &&
                    !c.EyeAnswer && c.eyeTurns==0 && c.EyeLeast is >=1 and <=3 && Finish() && c.eyeTurns==c.EyeLeast;
                if(group==0 && run==6)clean&=c.eyePage==first;
                stories.Add(c.EyeStory);
            }
            clean&=c.EyeCount(group,true)==7 && c.EyeCount(group,false)==7;
        }
        Check(clean && stories.Count==21 && !stories.Contains(null) && c.eyeStories==(1<<21)-1 &&
            c.eyePerfect==c.eyeStories,"all 21 secrets and shortest paths are attainable including a second chance for a missed perfect");
        int all=c.eyeStories;
        Check(Touch(2) && Finish() && c.eyeStories==all && c.eyePerfect==all && c.seat==1,
            "repeat visits remain playable after a complete book without multiplying credit or moving the suit");
        bool every=true;
        for(int page=1;page<=21;page++)
        for(int mask=0;mask<8;mask++)
        {
            c=new MorrowCut{revision=1,eyePage=page,eyeMask=mask,eyeTurns=9};
            every&=Finish() && c.eyeTurns<=12 && c.EyeStory!=null;
        }
        Check(every,"all 168 eye configurations resolve in at most three additional taps");
    }
}
#endif

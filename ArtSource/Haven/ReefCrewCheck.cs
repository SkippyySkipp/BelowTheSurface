#if UNITY_EDITOR
using BelowTheSurface.Inventory;
using UnityEngine;

public partial class HousingCheck
{
    void VerifyReefCrew()
    {
        ReefSequence Follow(int fish,int meal,float aim)
        {
            var watch=new ReefSequence();
            for(int i=0;i<=12;i++)
            {
                float t=i*.065f;
                watch.Observe(fish,meal,t,i*.65f,Vector3.zero,aim,2.4f,.65f-.42f*ReefSequence.Bite(t));
            }
            return watch;
        }
        var guest=new OffingBook();
        var keeper=new OffingBook();
        var first=Follow(3,1,1);
        Check(first.Frames==3 && first.Score==1500 && guest.FileReef(first) &&
            guest.wins==1 && guest.revision==1 && guest.ReefBest==1500 && guest.taken==(1<<5) &&
            !guest.FileReef(first) && keeper.wins==0,"live feeding records once for the watching diver only");
        var second=Follow(3,1,.98f);
        Check(keeper.FileReef(second) && keeper.ReefBest>=1200 && keeper.ReefBest<guest.ReefBest,
            "the same fish can earn a separate score for a second observer");
        var reloaded=JsonUtility.FromJson<OffingBook>(JsonUtility.ToJson(guest));
        Check(reloaded.FileReef(Follow(1,2,.98f)) && reloaded.ReefBest==1500 && reloaded.wins==2,
            "a later feeding cannot erase an earlier personal best after reload");
        Check(new OffingBook{best=new[]{0,0,0,0,0,1154,0,0}}.ReefBest==0,"a skiff score stays a practice score");
        for(int fault=0;fault<7;fault++)
        {
            var watch=new ReefSequence();
            for(int i=0;i<=12;i++)
            {
                float t=i*.065f;
                bool miss=i==6;
                if(fault==6 && i<7)continue;
                watch.Observe(miss && fault==0?1:3,miss && fault==1?2:1,t,i*.65f+(fault==2 && i>=6?2:0),
                    miss && fault==3?Vector3.forward*2:Vector3.zero,miss && fault==4?.91f:1,2.4f,
                    fault==5?.65f:.65f-.42f*ReefSequence.Bite(t));
            }
            Check(!guest.FileReef(watch) && guest.wins==1,"interrupted feeding or missing phase rejected   "+fault);
        }
    }
}
#endif

#if UNITY_EDITOR
using BelowTheSurface.Inventory;
using System.Text;
using UnityEngine;

public partial class HousingCheck
{
    void VerifyDraftCrew()
    {
        var h=new HarborLog();
        var log=h.Offing;
        for(int recipe=0;recipe<27;recipe++)
        {
            int choice=recipe%3;
            int world=7163+recipe*421;
            var leg=new SidePass(2,log.VoyageSeed(2,world,0),choice);
            var replay=new StringBuilder().Append(choice).Append("000000");
            Check(!leg.Move(7) && !leg.Move(13) && leg.ticks==0,"no late equipment swap "+recipe);
            while(!leg.lost && !leg.home && leg.ticks<360)
            {
                int next=leg.leg==0?choice:leg.leg==1?recipe/3%3:recipe/9;
                int delta=leg.choosing?(next+3-leg.toolbox)%3:0;
                float diff=leg.Gate(leg.leg)-leg.x;
                int key=(Mathf.Abs(diff)<.049f?1:diff>0?2:0)+delta*6+(leg.Window?3:0);
                if(!leg.Move(key))break;
                replay.Append((char)('0'+key));
            }
            Check(leg.home && leg.recipe==recipe && leg.used==7 && log.Save(h,2,world,replay.ToString()) &&
                !log.Save(h,2,world,replay+"0"),"complete and replay tool sequence "+recipe);
        }
        Check(log.drafts==(1<<27)-1 && log.parts==7,"all 27 combinations stay on file");
        for(int rule=0;rule<3;rule++)
        {
            int world=16907+rule;
            var life=new SidePass(3,log.VoyageSeed(3,world,0),rule);
            var replay=new StringBuilder().Append(rule).Append("000000");
            life.Move(7);replay.Append('7');
            Check(rule==2?life.reversed && life.Flow==-life.Eddy:life.trim && (rule==0?life.FishHeight>.17f:life.HavenRadius>.6f),
                "local rule reaches the boat and approaching fish "+rule);
            while(!life.lost && !life.home && life.ticks<360)
            {
                float diff=life.Gate(life.leg)-life.x;
                int key=(Mathf.Abs(diff)<.027f?1:diff>0?2:0)+(life.Window && life.CloseEnough?3:0);
                if(!life.Move(key))break;
                replay.Append((char)('0'+key));
            }
            Check(life.home && life.observed==7 && log.Save(h,3,world,replay.ToString()),"three observation gates "+rule);
        }
        Check(log.experiments==511 && !log.Save(h,3,1,"500000011111"),"all laws recorded and unsupported rules refused");
    }
}
#endif

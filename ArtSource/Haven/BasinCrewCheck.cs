#if UNITY_EDITOR
using System;
using BelowTheSurface.Inventory;
using UnityEngine;

public partial class HousingCheck
{
    void VerifyBasinCrew()
    {
        // A cautious helm keeps the current lantern abeam until the whole obstruction is clear.
        BasinRun Sail(int key,int hull,bool rush=false)
        {
            var boat=new BasinRun(key,hull);
            while(!boat.Done && boat.ticks<BasinRun.MaxSteps)
            {
                int target=boat.x< -462?0:boat.x<100?1:boat.x<561?2:3;
                int lane=target<3?boat.BeaconZ(target):0;
                int correction=lane-boat.z-2*(boat.helm+boat.Drift);
                boat.Step(Math.Abs(correction)<17?0:Math.Sign(correction),rush && boat.x>760?1:-1);
            }
            return boat;
        }
        int clean=0,adrift=0;
        bool repeatable=true;
        for(int key=0;key<27;key++)
        {
            var drift=new BasinRun(key,0);
            while(!drift.Done && drift.ticks<BasinRun.MaxSteps)drift.Step(0,0);
            repeatable&=drift.Done && SaltLoft.Pass(key%3,key/3%3,key/9)==drift.Home;
            if(drift.Home)adrift++;
            for(int hull=0;hull<3;hull++)
            {
                var a=Sail(key,hull);
                var b=Sail(key,hull);
                if(a.Home && a.lights==7 && a.picked[0]>0 && a.picked[0]<a.picked[1] &&
                    a.picked[1]<a.picked[2] && a.picked[2]<a.ticks)clean++;
                repeatable&=a.ticks==b.ticks && a.Score==b.Score && !a.Step(0,0);
                for(int tick=0;tick<=a.ticks;tick++)repeatable&=a.line[tick]==b.line[tick];
            }
        }
        Check(clean==81,"three lanterns and a soft landing with every hull, tide, wall and wind");
        Check(repeatable && adrift>0 && adrift<27,"the automatic crossing uses the same water and every ghost can be reproduced");
        var channel=new BasinRun(13,0);
        Check(!channel.Step(2,1) && !channel.Step(0,-2) && channel.ticks==0,"invalid helm and throttle cannot move the model");
        while(!channel.Done && channel.ticks<BasinRun.MaxSteps)channel.Step(0,0);
        Check(channel.finish==4 && channel.Score==0 && !channel.Step(1,1),"the central wall physically stops an unattended boat");
        var fast=Sail(13,0,true);
        Check(fast.finish==6 && fast.lights==7 && !fast.Home,"a clean course still requires braking at the berth");
        var archive=new HarborLog();
        var loft=archive.Loft;
        Check(loft.Dispatch(archive,0,4,13,0)!=null && loft.wharf==14 && loft.wharfHull==0,
            "a pre-helm loft recipe still restores the clipper");
        int revision=loft.revision;
        Check(loft.Dispatch(archive,0,4,28,0)==null && loft.Dispatch(archive,0,4,10,5)==null &&
            loft.revision==revision && loft.wharf==14,"the basin rejects unavailable hulls and invalid layouts");
        Check(loft.Dispatch(archive,0,4,24,3)!=null && loft.wharfHull==3 && loft.wharf==25,
            "a difficult layout is saveable without a victory");
        var published=JsonUtility.FromJson<SaltLoft>(JsonUtility.ToJson(loft));
        var guest=new HarborLog();
        Check(published.wharf==25 && published.wharfHull==3 && Sail(published.wharf-1,published.wharfHull-1).Home &&
            guest.Loft.Dispatch(guest,0,4,published.wharf-1,1)!=null && guest.Loft.wharfHull==1 &&
            loft.wharfHull==3 && loft.run==2 && loft.revision==revision+1,"visitors can try a different hull without changing the original course");
    }
}
#endif

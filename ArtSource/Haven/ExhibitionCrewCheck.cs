#if UNITY_EDITOR
using BelowTheSurface.Inventory;
using UnityEngine;

public partial class HousingCheck
{
    void VerifyExhibitionCrew()
    {
        var loft=new SaltLoft{scenes=12,visit=22};
        Check(loft.TourNote(0)==-1 && loft.HostTour(-1,0)==null && loft.HostTour(1,6)==null && loft.scenes==12,
            "legacy tours stay intact and invalid setups cannot add notes");
        for(int group=0;group<3;group++)
        {
            for(int side=0;side<2;side++)
            {
                var ferry=new ExhibitionCrossing(group);
                while(!ferry.Done)ferry.Move(0,side);
                Check(ferry.Landed && ferry.Side==side,"both guided approaches dock for every audience");
                var helm=new ExhibitionCrossing(group);
                while(!helm.Done)helm.Move(System.Math.Sign((side==0?-3.6f:3.6f)-helm.x),-1);
                Check(helm.Landed && helm.Side==side,"the player can steer into either berth");
            }
            var adrift=new ExhibitionCrossing(group);
            while(!adrift.Done)adrift.Move(0,-1);
            Check(!adrift.Landed,"an unattended manual crossing misses the pier");
            for(int count=0;count<3;count++)
            {
                int exhibit=loft.TourRequest(group);
                int key=group+9*exhibit;
                var report=new ExhibitionPlan(loft,key,exhibit);
                Check(report.Favorite==exhibit && report.Missed!=exhibit && report.Seconds(exhibit)>report.Seconds(report.Focus(false)),
                    "a clear sightline and matching demonstration meet the request");
                int before=loft.TourCount;
                Check(loft.HostTour(key,exhibit)!=null && loft.TourCount==before+1 &&
                    loft.attention==exhibit && loft.tourRecord>=report.Score,"the host records each audience response once");
            }
        }
        var saved=JsonUtility.FromJson<SaltLoft>(JsonUtility.ToJson(loft));
        Check(saved.TourCount==9 && saved.tourNotes==511 && saved.scenes==21 && saved.TourNote(9)==0 &&
            saved.Project(false).tourNotes==0,"nine revisit notes survive a reload and stay personal");
        int record=saved.tourRecord;
        Check(saved.HostTour(21,3)!=null && saved.TourCount==9 && saved.visit==22 && saved.tourRecord>=record,
            "a redesign improves or preserves the record without duplicating comments");
    }
}
#endif

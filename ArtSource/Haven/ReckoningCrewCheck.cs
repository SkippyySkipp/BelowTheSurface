#if UNITY_EDITOR
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Ocean;
using UnityEngine;

public partial class HousingCheck
{
    void VerifyReckoningCrew(Vector3 buoy,int world)
    {
        var water=OceanRenderer.Active;
        var route=new CurrentStudy();
        int sky=water.FloorSeed;
        const long start=40000;
        Check(!route.Launch(1,world,buoy,start,sky,(_,_)=>false) && route.round==0 && !route.testing,
            "blocked launch consumes neither the course nor the previous chart");
        Check(!CoopSession.ClearFix(buoy,buoy+Vector3.right*12-Vector3.up*1.85f,Vector3.left),
            "a line back under the hull cannot be launched");
        // Find a real shallow shelf far from the player and from the test boat.
        bool ok=false;
        for(int i=0;!ok && i<20;i++)
        {
            Vector3 cast=new(-69+7*i,buoy.y,17);
            float depth=cast.y-Seafloor.Height(cast);
            if(!float.IsFinite(depth) || depth<4 || depth>=18)continue;
            ok=route.Launch(1,world,cast,start,sky,(a,b)=>CoopSession.ClearFix(a,b,Vector3.left));
        }
        Check(ok && route.shoal && route.Sight(route.origin,out _) &&
            Seafloor.Height(route.destination)<route.destination.y-1,
            "real shoal water accepts a short line above the bottom");
        if(!ok)return;
        int band=route.coastBand,side=route.coastSide;
        var at=route.origin;
        var post=route.destination;post.y=at.y;
        Check(route.Sight(at,out var island) && !string.IsNullOrEmpty(route.Instructions()) &&
            route.Instructions().Contains(CurrentStudy.Silhouette(island.style)) &&
            Mathf.Abs(Mathf.DeltaAngle(CurrentStudy.Heading(post-at),route.bearing))<.01f &&
            Mathf.Abs((post-at).magnitude-route.rope)<.01f,"island, compass and measured length agree");
        Check(!route.Act(105,0,world,route.Path(0,18),start+30000) &&
            !route.Act(104,0,world,post-Vector3.up*5,start+30000) &&
            !route.Act(103,1,world,at,start+30000),"no deep gear, submerged mark or redraw before the fix");
        var prior=JsonUtility.FromJson<CurrentStudy>(JsonUtility.ToJson(route));
        Check(prior.Instructions()==route.Instructions() && prior.Act(104,0,world,post,start+31000) &&
            !prior.Act(104,0,world,post,start+31000) && prior.fixes==1 && prior.error<.001f,
            "private sight survives save and resolves exactly once");
        Check(prior.Launch(1,world,at,start+32000,sky,null) && prior.round==2 &&
            (prior.coastBand!=band || prior.coastSide!=side) && !prior.revealed && prior.fixes==1 &&
            prior.best<.001f,"new island after replay preserves a perfect record");
        var old=new CurrentStudy{testing=true,seed=world,origin=at,bearing=165,rope=14,destination=post,released=start};
        Check(!old.Sight(at,out _) && old.Instructions().Contains("165") && old.Act(104,0,world,post,start+1000),
            "legacy open chart retains the original compass aim");
        for(int i=0;i<12;i++)
        {
            // Navigate within sight of the fixed home headlands. A change
            // of bearing must not translate the coastline with the player.
            var point=new Vector3((i%2==0?1:-1)*(80+i*17),at.y,-230+i*105);
            var test=new CurrentStudy();
            Check(test.Launch(1,world,point,start,sky,null) && test.Sight(point,out var shore) && shore.fade>.96f &&
                test.Sight(point+Vector3.right*6,out var moved) &&
                Vector3.Distance(shore.position,moved.position)<.01f &&
                (moved.position-point-Vector3.right*6)!=(shore.position-point),
                "fixed coastline with relative navigation sight "+i);
        }
    }
}
#endif

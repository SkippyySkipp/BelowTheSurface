#if UNITY_EDITOR
using System;
using System.Linq;
using BelowTheSurface.Ocean;
using UnityEngine;

// Test complete, independently surveyed sites. Never run for a real slot.
// Only temporary geometry is installed, for the duration of a single frame.
public partial class HousingCheck
{
    void CheckCutBanks()
    {
        var ocean=OceanRenderer.Active;
        int original=ocean.FloorSeed;
        var previous=ocean.vault;
        int petrels=0,mines=0,arches=0,lanes=0,roofs=0;
        const int samples=24;
        try
        {
            for(int i=0;i<samples;i++)
            {
                ocean.vault=null;
                int seed=ocean.FloorSeed=unchecked(-1499002291+i*73711847);
                var site=TideVault.Survey(ocean,Vector3.zero);
                if(site==null){Debug.LogWarning("BANK no Petrel "+seed);continue;}
                ocean.vault=site;
                petrels++;
                if(i%2==0)site.gannet=GannetCut.Locate(site);
                site.morrow=MorrowCut.Locate(site,_=>false);
                if(i%2==1)site.gannet=GannetCut.Locate(site);
                if(site.gannet!=null){Test(site.gannet.crossing,true,seed);mines++;}
                else Debug.LogWarning("BANK no mine "+seed);
                if(site.morrow!=null){Test(site.morrow.center,false,seed);arches++;}
                else Debug.LogWarning("BANK no arch "+seed);
            }
        }
        finally
        {
            ocean.FloorSeed=original;
            ocean.vault=previous;
            Physics.SyncTransforms();
        }
        Check(petrels==samples && mines==samples && arches==samples,"both cuts located in every survey");
        Debug.Log($"BANK surveys={petrels} mines={mines} arches={arches} laneRays={lanes} roofRays={roofs}");
        void Test(Vector3 origin,bool mine,int seed)
        {
            var group=new GameObject("Bank study");
            group.transform.position=origin;
            Mesh geometry=null;
            try
            {
                geometry=Seafloor.CutBank(group.transform,mine);
                var solid=group.GetComponentInChildren<MeshCollider>();
                // The garden clumps are children too. Inspect the actual
                // collider's renderer, independently of child creation order.
                var art=solid?solid.GetComponent<MeshRenderer>():null;
                string site=(mine?"Gannet ":"Morrow ")+seed;
                Check(solid && solid.enabled && art && art.enabled && geometry && solid.sharedMesh==geometry &&
                    art.GetComponent<MeshFilter>().sharedMesh==geometry && art.sharedMaterial==Seafloor.BedMaterial,
                    site+" shares its visible mesh, collider and bed finish");
                if(!geometry || !solid)return;
                var points=geometry.vertices;
                float highest=points.Max(v=>v.y)+origin.y;
                Check(points.All(v=>float.IsFinite(v.sqrMagnitude)) && highest<ocean.Settings.waterLevel-.03f,
                    site+" finite and below water, peak "+highest);
                // Both rails and both directions along the arch. Test against
                // the new collider alone, not the quest props or moving suit.
                Physics.SyncTransforms();
                foreach(int exit in new[]{0,1})
                {
                    var outward=exit==0?Vector3.back:mine?Vector3.left:Vector3.forward;
                    var side=Vector3.Cross(outward,Vector3.up);
                    float distance=mine?15.3f:8.5f;
                    bool clear=true,covered=true;
                    foreach(float x in new[]{-1.31f,-.56f,0,.56f,1.31f})
                    {
                        foreach(float y in new[]{1.12f,1.82f,2.5f})
                        {
                            var ray=new Ray(origin+outward*distance+side*x+Vector3.up*y,-outward);
                            if(solid.Raycast(ray,out _,distance))clear=false;
                            lanes++;
                        }
                        foreach(float fraction in new[]{.11f,.42f,.84f,.985f})
                        {
                            var above=origin+outward*((mine?12.5f:5)*fraction)+side*x+Vector3.up*10;
                            if(!solid.Raycast(new Ray(above,Vector3.down),out var hit,10) ||
                                hit.point.y<origin.y+3.52f)covered=false;
                            roofs++;
                        }
                    }
                    Check(clear && covered,site+" exit "+exit+" open="+clear+" covered="+covered);
                }
            }
            finally
            {
                group.SetActive(false);
                Destroy(group);
                if(geometry)Destroy(geometry);
            }
        }
    }
}
#endif

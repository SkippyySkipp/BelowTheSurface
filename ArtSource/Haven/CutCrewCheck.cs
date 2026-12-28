#if UNITY_EDITOR
using System;
using System.Linq;
using BelowTheSurface.Ocean;
using BelowTheSurface.Multiplayer;
using UnityEngine;

// Test complete, independently surveyed sites. Never run for a real slot.
// Only temporary geometry is installed, for the duration of a single frame.
public partial class HousingCheck
{
    void CheckSiltLight()
    {
        // Place a vent over the intersection of four cells in negative
        // coordinates, then force the pool to reuse exactly those slots.
        var floor=OceanRenderer.Active.GetComponent<Seafloor>();
        var watchers=(System.Collections.ICollection)Get(floor,"banks");
        int before=watchers.Count;
        var group=new GameObject("Silt study");
        var eye=group.AddComponent<Camera>();
        eye.enabled=false;
        var at=new Vector3(-24,0,-24);
        at.y=Seafloor.Height(at);
        var ledge=new GameObject("Spring at a corner");
        ledge.transform.position=at;
        try
        {
            SeabedApron.Spring(ledge.transform);
            var apron=ledge.GetComponentInChildren<SeabedApron>();
            Check(apron,"raised spring sediment");
            if(!apron)return;
            var mesh=apron.GetComponent<MeshFilter>().sharedMesh;
            var renderer=apron.GetComponent<MeshRenderer>();
            var block=new MaterialPropertyBlock();
            Check(mesh.subMeshCount==4 && watchers.Count==before+4,"four adjoining light maps at a negative corner");
            Texture[] Lights()
            {
                var lights=new Texture[mesh.subMeshCount];
                for(int i=0;i<lights.Length;i++)
                {
                    block.Clear();
                    renderer.GetPropertyBlock(block,i);
                    lights[i]=block.GetTexture("_Footprint");
                }
                return lights;
            }
            void Draw(float x)
            {
                eye.transform.position=at+new Vector3(x,2,0);
                for(int i=0;i<7;i++)floor.DrawFor(eye);
            }
            Draw(0);
            var original=Lights();
            Check(original.All(t=>t && t.width==120) && original.Distinct().Count()==4,"four independent streamed contact maps");
            Draw(7*24);
            Check(Lights().All(t=>!t || !original.Contains(t)),"no remote shadows after slot reuse");
            Draw(0);
            Check(original.SequenceEqual(Lights()),"correct maps restored after return");
            ledge.SetActive(false);
            Check(watchers.Count==before,"hidden deposit releases all light bindings");
            ledge.SetActive(true);
            Check(watchers.Count==before+4 && original.SequenceEqual(Lights()),"reopened deposit renews all light bindings");
        }
        finally
        {
            ledge.SetActive(false);
            Destroy(ledge);
            Destroy(group);
        }
    }

    void CheckCutBanks()
    {
        var ocean=OceanRenderer.Active;
        CheckSiltLight();
        int original=ocean.FloorSeed;
        var previous=ocean.vault;
        var floor=ocean.GetComponent<Seafloor>();
        int petrels=0,mines=0,arches=0,lanes=0,roofs=0,springs=0;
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
                if(i==0)
                {
                    // Regression on the shelf where a spring had landed
                    // 25 cm from the centre of a functioning shelter.
                    var legacy=new Vector3(11.86834f,-9.17783f,16.76191f);
                    Check(floor.OverlapsArch(legacy,2.6f) && floor.UnderArch(legacy+Vector3.up),
                        "recognise the occupied shelf and preserve shelter");
                }
                var survey=PetrelSurvey.Plot(site);
                if(survey is {heater:true})
                {
                    springs++;
                    Check(!floor.OverlapsArch(survey.spring,PetrelSurvey.SpringReach),"clear spring and warm ring "+seed);
                    bool clear=true;
                    for(int ray=0;ray<32;ray++)
                    {
                        var outward=Quaternion.Euler(0,ray*(360f/32),0)*Vector3.forward;
                        clear&=!floor.UnderArch(survey.spring+Vector3.up*1.84f+outward*3.79f);
                    }
                    Check(clear,"outer edge of spring clears the shelter "+seed);
                    if(i==0)
                    {
                        site.survey=survey;
                        Check(PetrelSurvey.Plot(site,1)?.spring==survey.spring,"new salvage pass retains the spring site");
                    }
                }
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
        Check(springs==samples,"all test shelves have an accessible spring");
        Debug.Log($"BANK springs={springs} surveys={petrels} mines={mines} arches={arches} laneRays={lanes} roofRays={roofs}");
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

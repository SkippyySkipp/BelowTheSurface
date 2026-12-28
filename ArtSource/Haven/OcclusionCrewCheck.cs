#if UNITY_EDITOR
using System.Collections.Generic;
using BelowTheSurface.Ocean;
using UnityEngine;

public partial class HousingCheck
{
    void VerifyOcclusionCrew()
    {
        var floor=Vector3.up;
        Check(Seafloor.FitRoots(Vector4.zero,Vector4.zero,1,ref floor)==0 && floor==Vector3.up,
            "flat bedding preserves authored roots");
        var plane=new Vector3(-.35f,1,.18f).normalized;
        var up=plane;
        var gradient=new Vector4(.35f,-.35f,-.18f,.18f);
        var diagonal=new Vector4(.17f,-.53f,.53f,-.17f)*.70710678f;
        Check(Seafloor.FitRoots(gradient,diagonal,1,ref up)<.0001f && Vector3.Dot(plane,up)>.9999f,
            "ground cover follows a continuous inclined shelf without sinking");
        float inset=Seafloor.FitRoots(Vector4.one*-.16f,Vector4.one*-.18f,1,ref floor);
        Check(inset>.14f && inset<.19f && floor==Vector3.up,"loose stones embed into convex ridges");
        inset=Seafloor.FitRoots(new Vector4(0,-20,0,0),Vector4.zero,1,ref floor);
        Check(inset>=0 && inset<=.34f && floor==Vector3.up,"one abyss sample cannot roll or bury a rooted clump");
        // Same spacing and diagonal as Seafloor.BuildIndices. A low shelf with
        // one raised ridge spans the tile. Only the background row is hidden.
        var cull=new Seafloor.BedOcclusion();
        float[] bed=new float[13*13];
        void Fill(bool alongX,bool gap)
        {
            for(int z=0;z<=12;z++)
            for(int x=0;x<=12;x++)
            {
                int a=alongX?x:z,b=alongX?z:x;
                bed[z*13+x]=a>=4 && a<=8 && (!gap || b!=6)?5:-1;
            }
        }
        Vector3 eye=new(12,1.5f,-6);
        void StartView(Vector3 from,Vector3 direction,float clip=.1f,bool perspective=true)
            =>cull.Begin(from,new Plane(direction,from+direction*clip),perspective);
        Fill(false,false);
        StartView(eye,Vector3.forward);
        cull.Submit(0,0,bed);
        var target=eye+Vector3.forward*34;
        Check(cull.Behind(target,.35f) && !cull.Behind(eye+Vector3.forward*5,.35f) &&
            !cull.Behind(target+Vector3.up*15,.35f) && !cull.Behind(target,6),
            "ridge hides only fully covered scenery behind it");
        var mesh=new Mesh{name="Test colony"};
        try
        {
            mesh.vertices=new[]{Vector3.left*.25f,Vector3.right*.25f,Vector3.up*.25f};
            mesh.triangles=new[]{0,2,1};
            var first=Matrix4x4.Translate(eye+Vector3.forward*4);
            var last=Matrix4x4.Translate(target+Vector3.up*15);
            var batch=new List<Matrix4x4>{first};
            for(int i=-8;i<=8;i++)batch.Add(Matrix4x4.Translate(target+Vector3.right*(i*.27f)));
            batch.Add(last);
            cull.Cull(batch,mesh);
            Check(cull.Tested==19 && cull.Hidden==17 && cull.Triangles==17 &&
                batch.Count==2 && batch[0]==first && batch[1]==last,
                "17 hidden submissions removed, visible transforms retain order");
        }
        finally{Destroy(mesh);}
        StartView(eye,Vector3.forward);
        Check(!cull.Behind(target,.2f) && cull.Tested==0 && cull.Hidden==0 && cull.Triangles==0,
            "a new camera starts empty even when a streamed tile is missing");
        Fill(false,true);
        cull.Submit(0,0,bed);
        Check(!cull.Behind(target,.35f),"a notch through the ridge preserves sight");
        Fill(false,false);
        StartView(eye,Vector3.forward,10);
        cull.Submit(0,0,bed);
        Check(!cull.Behind(target,.35f),"near clipping disables an unsafe crossing");
        StartView(eye+Vector3.up*10,Vector3.forward);
        cull.Submit(0,0,bed);
        Check(!cull.Behind(target,.35f),"an elevated lens can see over the ridge");
        StartView(eye,Vector3.forward,.1f,false);
        cull.Submit(0,0,bed);
        Check(!cull.Behind(target,.35f),"unsupported camera modes fail open");
        for(int axis=0;axis<4;axis++)
        {
            var forward=axis==0?Vector3.right:axis==1?Vector3.left:axis==2?Vector3.forward:Vector3.back;
            Fill(axis<2,false);
            var from=new Vector3(-12,1.5f,-12)-forward*18;
            StartView(from,forward);
            cull.Submit(-1,-1,bed);
            Check(cull.Behind(from+forward*34,.3f),"negative coordinates and camera bearing "+axis);
        }
    }
}
#endif

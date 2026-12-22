using System.Collections.Generic;
using UnityEngine;

namespace BelowTheSurface.Boats
{
    // Local origin is the live hose outlet. The sleeve fits over the original
    // through-deck pipe, so all boats can use the same attachment point.
    internal sealed class VacuumDock : MonoBehaviour
    {
        private Mesh mesh;
        private Material[] finishes;

        internal void Fit(BoatPrefab boat, Vector3 outlet)
        {
            transform.SetParent(boat.transform,false);
            transform.position=outlet;
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            Color metal=new Color32(45,54,65,255), gasket=new Color32(16,24,31,255);
            finishes=new Material[6];
            for(int i=0;i<finishes.Length;i++)
            {
                var m=finishes[i]=new Material(shader);
                m.SetFloat("_Metallic",i==3 || i>=4 ? .04f : .57f);
                m.SetFloat("_Smoothness",i==3 ? .29f : .54f);
            }
            finishes[0].color=metal;
            finishes[3].color=gasket;
            finishes[5].color=new Color32(255,236,186,255);
            finishes[4].EnableKeyword("_EMISSION");
            Style(boat);

            var vertices=new List<Vector3>();
            var triangles=new List<int>[finishes.Length];
            for(int i=0;i<triangles.Length;i++) triangles[i]=new List<int>();
            Vector3 up=Vector3.up, front=Vector3.forward, right=Vector3.right;
            // Turn each profile around its own axis. Twin rims form a polished chamfer.
            void Turn(int material, Vector3 center, Vector3 axis, float radius, float depth, int sides=24, float bore=0)
            {
                Vector3 u=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?front:up).normalized;
                Vector3 v=Vector3.Cross(axis,u);
                var tris=triangles[material];
                float h=depth*.5f, b=Mathf.Min(.005f,(radius-bore)*.18f,h*.48f);
                void Ring(float y,float r,float ny,float nr)
                {
                    int start=vertices.Count;
                    for(int j=0;j<sides;j++)
                    {
                        float a=2*Mathf.PI*j/sides;
                        var p=u*Mathf.Cos(a)+v*Mathf.Sin(a);
                        vertices.Add(center+axis*y+p*r);
                        vertices.Add(center+axis*ny+p*nr);
                    }
                    for(int j=0;j<sides;j++)
                    {
                        int k=start+j*2,l=start+(j+1)%sides*2;
                        if(r>0){tris.Add(k);tris.Add(l);tris.Add(k+1);}
                        if(nr>0){tris.Add(k+1);tris.Add(l);tris.Add(l+1);}
                    }
                }
                Ring(-h,bore,-h,radius-b);
                Ring(-h,radius-b,-h+b,radius);
                Ring(-h+b,radius,h-b,radius);
                Ring(h-b,radius,h,radius-b);
                Ring(h,radius-b,h,bore);
                if(bore>0) Ring(h,bore,-h,bore);
            }
            void Pipe(int m,float y,float radius,float h,int n=20) => Turn(m,up*y,up,radius,h,n);
            Pipe(0,-.946f,.137f,.09f,8);
            Pipe(2,-.894f,.125f,.026f);
            Pipe(3,-.553f,.088f,.678f);
            Pipe(1,-.595f,.099f,.456f);
            foreach(float y in new[]{-.84f,-.801f,-.371f,-.327f,-.178f,-.058f})
                Pipe(2,y,.107f,.024f);
            for(int k=0;k<8;k++)
            {
                var radial=Quaternion.AngleAxis(45*k,up)*front;
                Turn(2,radial*.098f-up*.591f,up,.008f,.409f,6);
                Turn(0,radial*.112f-up*.879f,up,.011f,.022f,6);
            }
            // Illuminated sight tube with a graduated scale.
            var tube=front*.104f-up*.59f;
            Turn(0,tube,up,.032f,.415f,12);
            Turn(4,tube+front*.015f,up,.024f,.353f,12);
            for(int i=-3;i<=3;i++)
                Turn(2,tube+front*.039f+up*(i*.044f),right,.004f,i==0?.051f:.031f,6);

            // A guarded return line curls around the inboard side, away from storage.
            Vector3 Return(float t) => right*(.068f+.11f*Mathf.Pow(Mathf.Max(0,Mathf.Sin(Mathf.PI*t)),.64f))
                + up*(-.798f+.705f*t) + front*.018f;
            for(int i=0;i<24;i++)
            {
                var start=Return(i/24f);
                var end=Return((i+1)/24f);
                var axis=(end-start).normalized;
                Turn(3,(start+end)*.5f,axis,.026f,(end-start).magnitude+.013f,10);
                if(i==1 || i==22 || (i>=8 && i<=15))
                    Turn(i==1||i==22?2:0,(start+end)*.5f,axis,.031f,i==1||i==22?.035f:.014f,10);
            }
            Turn(2,right*.134f-up*.44f+front*.018f,right,.018f,.091f,8);
            Turn(1,Return(.5f),up,.038f,.051f,10);
            Turn(2,Return(.5f)+front*.039f,front,.011f,.012f,6);

            // Porcelain pressure dial, recessed bezel, scale and needle.
            var dial=front*.12f-up*.269f;
            Turn(0,dial,front,.093f,.081f);
            Turn(2,dial+front*.039f,front,.088f,.038f,32,.072f);
            Turn(5,dial+front*.043f,front,.073f,.008f);
            for(int j=-6;j<=6;j++)
            {
                var p=Quaternion.AngleAxis(21*j,front)*up;
                Turn(j>3?1:3,dial+p*.058f+front*.048f,p,.003f,j%3==0?.018f:.009f,5);
            }
            var needle=(up+right*.69f).normalized;
            Turn(3,dial+needle*.023f+front*.051f,needle,.004f,.062f,6);
            Turn(2,dial+front*.054f,front,.012f,.012f,8);

            // Keyed bayonet socket and knurled locking ring.
            Pipe(1,-.063f,.107f,.183f);
            Pipe(2,.029f,.115f,.028f);
            Pipe(4,.048f,.097f,.013f);
            Pipe(0,.066f,.103f,.023f,8);
            var hub=front*.116f-up*.054f;
            Turn(0,hub,front,.117f,.113f,12);
            Turn(2,hub+front*.054f,front,.109f,.051f,24,.08f);
            Turn(3,hub+front*.065f,front,.08f,.026f);
            Turn(4,hub+front*.077f,front,.069f,.012f,24,.052f);
            Turn(0,hub+front*.074f,front,.049f,.011f,16);
            for(int i=0;i<8;i++)
            {
                var p=Quaternion.AngleAxis(i*45,front)*up;
                Turn(3,hub+p*.095f+front*.08f,front,.009f,.011f,6);
                Turn(2,hub+p*.035f+front*.08f,front,.006f,.012f,6);
            }
            for(int i=-2;i<=2;i++)
                Turn(3,hub+front*.081f+up*(i*.011f),right,.003f,.047f,5);
            mesh=new Mesh{name="Vacuum • pressure and suction manifold"};
            mesh.SetVertices(vertices);
            mesh.subMeshCount=triangles.Length;
            for(int i=0;i<triangles.Length;i++) mesh.SetTriangles(triangles[i],i);
            mesh.RecalculateNormals();
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            gameObject.AddComponent<MeshRenderer>().sharedMaterials=finishes;
        }

        internal void Style(BoatPrefab boat)
        {
            finishes[1].color=boat.DockPaint;
            finishes[2].color=boat.DockTrim;
            finishes[4].color=boat.DockSignal;
            finishes[4].SetColor("_EmissionColor",boat.DockSignal.linear*1.6f);
        }

        private void OnDestroy()
        {
            if(mesh) Destroy(mesh);
            if(finishes!=null) foreach(var material in finishes) if(material) Destroy(material);
        }
    }
}

using System.Collections.Generic;
using BelowTheSurface.Ocean;
using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Multiplayer
{
    // A visual extension of the streamed sediment. Nothing here moves the source
    // model, its collision, the survey coordinates or the seabed used by divers.
    internal sealed class SeabedApron : MonoBehaviour
    {
        Mesh skin;
        MeshRenderer surface;
        Seafloor floor;
        Vector2Int[] cells;

        void OnEnable()
        {
            if(!surface || !floor)return;
            for(int i=0;i<cells.Length;i++)floor.FollowBed(cells[i],surface,i);
        }

        void OnDisable()
        {
            if(surface && floor)floor.LeaveBed(surface);
        }

        void OnDestroy(){if(skin)Destroy(skin);}

        readonly struct Bank
        {
            internal readonly Vector3 point;
            internal readonly float width,length,lift;
            internal Bank(Vector3 at,float x,float z,float height)
            {point=at;width=x;length=z;lift=height;}
        }

        internal static void Petrel(Transform root)
        {
            var p=root.position+TideVault.Center;
            var banks=new List<Bank>(12);
            for(int side=-1;side<=1;side+=2)
            {
                banks.Add(new Bank(p+new Vector3(side*3.49f,0,.12f),3.16f,5.94f,.32f));
                banks.Add(new Bank(p+new Vector3(side*2.67f,0,-2.86f),2.06f,3.33f,.17f));
                banks.Add(new Bank(p+new Vector3(side*2.73f,0,2.47f),2.38f,3.21f,.23f));
                banks.Add(new Bank(p+new Vector3(side*4.52f,0,side*1.75f),2.31f,2.64f,.084f));
                // The inner bank curls around the stems and outermost flakes.
                banks.Add(new Bank(p+new Vector3(side*2.24f,0,-4.61f),1.46f,1.28f,.154f));
                banks.Add(new Bank(p+new Vector3(side*3.38f,0,-4.08f),1.36f,1.21f,.083f));
            }
            Build(root,p,banks,.25f,1.26f);
        }

        internal static void Harp(Transform root,HarpReef reef)
        {
            var p=reef.origin;
            var banks=new List<Bank>(9);
            for(int side=-1;side<=1;side+=2)
            {
                banks.Add(new Bank(p+new Vector3(side*2.74f,0,.17f),2.84f,3.91f,.32f));
                banks.Add(new Bank(p+new Vector3(side*4.21f,0,-.31f),2.66f,3.23f,.27f));
                banks.Add(new Bank(p+new Vector3(side*5.08f,0,side*1.04f),2.67f,1.96f,.085f));
                var foot=reef.Target(side<0?4:5,0)-Vector3.up*.45f;
                banks.Add(new Bank(foot,2.11f,1.64f,.113f));
            }
            Build(root,p,banks,.25f,1.13f);
            var basket=reef.Target(3,0)-Vector3.up*.7f;
            Build(root,basket,new[]{new Bank(basket,1.15f,.94f,.048f)},.125f,0);
        }

        internal static void Spring(Transform root)
        {
            var p=root.position;
            Build(root,p,new[]{
                new Bank(p,2.8f,2.57f,.19f),
                new Bank(p+new Vector3(-1.15f,0,.54f),2.07f,1.41f,.127f),
                new Bank(p+new Vector3(.72f,0,-1.14f),1.52f,1.75f,.096f)
            },.125f,0);
        }

        internal static SeabedApron Find(Transform parent,Vector3 point)=>
            Build(parent,point,new[]{new Bank(point,.53f,.42f,.025f)},.0625f,0);

        static SeabedApron Build(Transform parent,Vector3 anchor,IList<Bank> banks,float step,float lane)
        {
            if(!float.IsFinite(anchor.sqrMagnitude) || !float.IsFinite(Seafloor.Height(anchor)))return null;
            float left=anchor.x,right=left,back=anchor.z,front=back;
            foreach(var b in banks)
            {
                if(!float.IsFinite(b.point.sqrMagnitude))return null;
                left=Min(left,b.point.x-1.23f*b.width);right=Max(right,b.point.x+1.23f*b.width);
                back=Min(back,b.point.z-1.23f*b.length);front=Max(front,b.point.z+1.23f*b.length);
            }
            if(right-left>28 || front-back>28)return null;
            var child=new GameObject("Silt and exposed shale");
            child.transform.SetParent(parent,false);
            child.transform.SetPositionAndRotation(anchor,Quaternion.identity);
            var renderer=child.AddComponent<MeshRenderer>();
            var water=OceanRenderer.Active;
            if(!water || !water.TryGetComponent<Seafloor>(out var floorOwner) || !Seafloor.UseBedMaterial(renderer))
            {Destroy(child);return null;}

            // Align to the same two-metre grid AND diagonal as Seafloor.Height.
            // Sample each terrain corner just once, even for the little buried finds.
            float startX=Floor(left/2)*2-2,startZ=Floor(back/2)*2-2;
            int nx=CeilToInt((right-startX)/2)+2,nz=CeilToInt((front-startZ)/2)+2;
            var h=new float[nx*nz];
            var tint=new Color[h.Length];
            for(int z=0;z<nz;z++)for(int x=0;x<nx;x++)
            {
                int i=z*nx+x;
                var p=new Vector3(startX+x*2,0,startZ+z*2);
                p.y=h[i]=Seafloor.Height(p);
                if(!float.IsFinite(p.y)){Destroy(child);return null;}
                tint[i]=Seafloor.BedColor(p);
            }
            // Match the native vertex normals on the submerged contact line.
            // A border one terrain sample wide supplies the central differences.
            var bedNormal=new Vector3[h.Length];
            for(int z=1;z<nz-1;z++)for(int x=1;x<nx-1;x++)
            {
                int i=z*nx+x;
                bedNormal[i]=new Vector3(h[i-1]-h[i+1],4,h[i-nx]-h[i+nx]).normalized;
            }
            left=Floor(left/step)*step;back=Floor(back/step)*step;
            int w=CeilToInt((right-left)/step)+1,d=CeilToInt((front-back)/step)+1;
            var points=new Vector3[w*d];
            var colors=new Color[w*d];
            var join=new Vector4[w*d];
            var keep=new bool[w*d];
            var sections=new Dictionary<Vector2Int,List<int>>(4);
            float phase=anchor.x*.61f-anchor.z*.47f;
            for(int row=0;row<d;row++)for(int col=0;col<w;col++)
            {
                int i=row*w+col;
                float x=left+step*col,z=back+step*row;
                float u=(x-startX)*.5f,v=(z-startZ)*.5f;
                int ix=Min(nx-2,FloorToInt(u)),iz=Min(nz-2,FloorToInt(v));
                u-=ix;v-=iz;
                int a=iz*nx+ix,b=a+1,c=a+nx;
                if(u+v>1){a=c+1;(b,c)=(c,b);u=1-u;v=1-v;}
                float floor=h[a]*(1-u-v)+h[b]*u+h[c]*v;
                var color=tint[a]*(1-u-v)+tint[b]*u+tint[c]*v;
                float dx=x-anchor.x,dz=z-anchor.z;
                float swell=Sin(dx*2.27f+dz*.93f+phase)*Cos(dz*2.52f-dx*.76f);
                float ribs=Sin(dx*5.19f+dz*3.87f+1.47f*swell);
                float bank=0,cover=0;
                for(int k=0;k<banks.Count;k++)
                {
                    var l=banks[k];
                    float sx=(x-l.point.x)/l.width,sz=(z-l.point.z)/l.length;
                    float radius=(sx*sx+sz*sz)*(1+.14f*swell+.065f*ribs);
                    if(radius>=1)continue;
                    float blend=SmoothStep(1,0,InverseLerp(.055f,1,radius));
                    float lift=Clamp(l.point.y+l.lift-floor,l.lift*.42f,l.lift+Min(.65f,l.width*.25f));
                    bank=Max(bank,blend*lift*(1+.17f*swell+.086f*ribs));
                    cover=Max(cover,blend);
                }
                // Maintain an unobstructed strip all the way through both arches.
                if(lane>0)
                {
                    float clear=SmoothStep(0,1,InverseLerp(lane,lane+.93f,Abs(dx)));
                    bank*=clear;cover*=clear;
                }
                // The outer edge crosses the native triangles instead of lying on top.
                float rise=bank-.022f*(1-cover);
                points[i]=child.transform.InverseTransformPoint(new Vector3(x,floor+rise,z));
                float fade=SmoothStep(0,1,InverseLerp(.002f,.075f,rise));
                Vector3 normal=bedNormal[a]*(1-u-v)+bedNormal[b]*u+bedNormal[c]*v;
                join[i]=new Vector4(normal.x,normal.y,normal.z,fade);
                color*=1-.135f*cover*fade;
                color.a=1-.81f*SmoothStep(0,1,InverseLerp(.062f,.39f,bank));
                colors[i]=color;
                keep[i]=rise>0;
                if(col==0 || row==0)continue;
                int j=i-w-1;
                if(!keep[i] && !keep[j] && !keep[j+1] && !keep[i-1])continue;
                // Every step is a binary fraction of a metre. This aligns
                // even negative coordinates with the tile boundary.
                var cell=Seafloor.BedCell(x-step*.5f,z-step*.5f);
                if(!sections.TryGetValue(cell,out var faces))
                    sections.Add(cell,faces=new List<int>(w*d));
                faces.Add(j);faces.Add(i-1);faces.Add(j+1);
                faces.Add(j+1);faces.Add(i-1);faces.Add(i);
            }
            if(sections.Count==0){Destroy(child);return null;}
            child.SetActive(false);
            var apron=child.AddComponent<SeabedApron>();
            apron.surface=renderer;
            apron.floor=floorOwner;
            apron.cells=new Vector2Int[sections.Count];
            var materials=new Material[sections.Count];
            var shared=renderer.sharedMaterial;
            var mesh=apron.skin=new Mesh{name="Weathered seabed",vertices=points,colors=colors,
                subMeshCount=sections.Count};
            int section=0;
            foreach(var piece in sections)
            {
                mesh.SetTriangles(piece.Value,section,false);
                materials[section]=shared;
                apron.cells[section++]=piece.Key;
            }
            // Sharing vertices across material boundaries keeps the surface smooth.
            mesh.RecalculateNormals();
            var normals=mesh.normals;
            for(int i=0;i<normals.Length;i++)
                normals[i]=Vector3.Lerp((Vector3)join[i],normals[i],join[i].w).normalized;
            mesh.normals=normals;
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            renderer.sharedMaterials=materials;
            child.AddComponent<MeshFilter>().sharedMesh=mesh;
            child.SetActive(true);
            return apron;
        }
    }
}

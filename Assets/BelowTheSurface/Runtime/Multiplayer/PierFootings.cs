using System.Collections.Generic;
using BelowTheSurface.Ocean;
using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Multiplayer
{
    // A single visual batch per approach, bridge or movable pier. The walking
    // surface and rail colliders remain the source of truth for movement.
    internal sealed class PierFootings : MonoBehaviour
    {
        Mesh wood;
        List<Vector3> points=new();
        List<Vector3> normals=new();
        List<Vector2> uv=new();
        List<Color32> shade=new();
        List<int> indices=new();
        const int Sides=12;
        internal int Count { get; private set; }

        void Post(Vector3 top,float radius,float width=1,float depth=1)
        {
            Vector3 world=transform.TransformPoint(top);
            float y=Seafloor.Height(world);
            if(!float.IsFinite(y) || y>=world.y+.1f)return;
            float length=world.y-y+.71f;
            // Repeat the cedar grain down long piles. Offset its start so
            // adjacent pilings beneath a gangway never show the same knots.
            float seed=Mathf.Repeat(Count*.618034f,1);
            Count++;
            int previous=-1;
            void Ring(float h,float r,float along,float ao,bool ferrule=false)
            {
                int first=points.Count;
                byte k=(byte)(ao*255);
                for(int i=0;i<=Sides;i++)
                {
                    float a=i*(Mathf.PI*2/Sides);
                    float x=Mathf.Cos(a),z=Mathf.Sin(a);
                    points.Add(top+new Vector3(width*x*r*radius,h,depth*z*r*radius));
                    normals.Add(new Vector3(x/width,0,z/depth).normalized);
                    float t=(float)i/Sides;
                    uv.Add(ferrule
                        ? new Vector2((1300+216*t)/2048,(1364+136*along)/2048)
                        : new Vector2(.022f+.427f*seed+.527f*along,(209+155*t)/2048));
                    shade.Add(new Color32(k,k,k,255));
                    if(previous<0 || i==0)continue;
                    int b=previous+i-1,c=first+i-1;
                    indices.Add(b);indices.Add(c);indices.Add(c+1);
                    indices.Add(b);indices.Add(c+1);indices.Add(b+1);
                }
                previous=first;
            }
            int pieces=Mathf.Clamp(Mathf.CeilToInt(length/3.6f),1,12);
            for(int j=0;j<pieces;j++)
            {
                previous=-1;
                Ring(-length*(1-(float)j/pieces),.93f+.063f*j/pieces,.018f,j==0?.59f:.89f);
                Ring(-length*(1-(j+1f)/pieces),.93f+.063f*(j+1)/pieces,.98f,j+1==pieces?.73f:.89f);
            }
            // A tapered iron splice encloses the cut in the original piling.
            previous=-1;
            Ring(-.12f,.95f,.02f,.66f,true);
            Ring(-.097f,1.106f,.15f,.84f,true);
            Ring(.162f,1.106f,.8f,.82f,true);
            Ring(.186f,.935f,.98f,.61f,true);
        }

        void Seal()
        {
            if(points.Count==0){Destroy(gameObject);return;}
            wood=new Mesh{name="Saltglass • tide piles"};
            if(points.Count>65535)wood.indexFormat=IndexFormat.UInt32;
            wood.SetVertices(points);wood.SetNormals(normals);wood.SetUVs(0,uv);
            wood.SetColors(shade);wood.SetTriangles(indices,0);
            wood.RecalculateTangents();
            wood.UploadMeshData(true);
            gameObject.AddComponent<MeshFilter>().sharedMesh=wood;
            var r=gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial=Resources.Load<Material>("Fleet/FleetLacquer");
            r.shadowCastingMode=ShadowCastingMode.Off;
            var wet=new MaterialPropertyBlock();
            wet.SetVector("_BaseColor",new Vector4(.44f,.49f,.54f,1));
            r.SetPropertyBlock(wet);
            points=null;normals=null;uv=null;shade=null;indices=null;
        }
        void OnDestroy(){if(wood)Destroy(wood);}

        static PierFootings Begin(Transform root)
        {
            var t=new GameObject("Tide piles").transform;
            t.SetParent(root,false);
            return t.gameObject.AddComponent<PierFootings>();
        }

        internal static void Approach(Transform root,float width=0)
        {
            var bed=Begin(root);
            // Match the two authoring layouts in veranda.py and residences.py.
            for(int sign=-1;sign<=1;sign+=2)
            {
                void Fit(float x,float z,float y=-3.344f,float r=.158f)=>
                    bed.Post(new Vector3(x*sign,y,z),r);
                if(width==0)
                {
                    Fit(1.71f,-18.13f);Fit(1.71f,-15.134f);Fit(1.71f,-11.768f);
                    for(int j=0;j<3;j++)
                    {
                        Fit(3.48f+1.894f*j,-11.428f);
                        Fit(7.24f,-9.12f+j*2.33f);
                    }
                }
                else
                {
                    Fit(1.69f,-18.13f);Fit(1.69f,-15.112f);Fit(1.69f,-12.064f);Fit(2.98f,-10.92f);
                    for(int j=0;j<6;j++)Fit(3.44f+j*(width-5.04f)/5,-7.74f,-3.76f,.23f);
                }
            }
            bed.Seal();
        }

        internal static void Gangway(Transform root)
        {
            var bed=Begin(root);
            // When a rail upright coincides with the corner of a bay, the
            // two timbers sit in one joint. Never draw two crossing sleeves.
            List<(Vector3 p,float x,float z)> seats=new();
            void Seat(Vector3 p,float x,float z)
            {
                for(int i=seats.Count-1;i>=0;i--)
                {
                    var a=seats[i];
                    float dx=p.x-a.p.x,dz=p.z-a.p.z;
                    if(dx*dx+dz*dz>=.32f*.32f)continue;
                    var mid=(p+a.p)*.5f;
                    mid.y=Mathf.Min(a.p.y,p.y);
                    seats[i]=(mid,Mathf.Max(a.x,x)+Mathf.Abs(dx)*.5f,Mathf.Max(a.z,z)+Mathf.Abs(dz)*.5f);
                    return;
                }
                seats.Add((p,x,z));
            }
            foreach(Transform unit in root)
            {
                if(unit.name is "WharfLight(Clone)" or "WharfPost(Clone)")
                    Seat(unit.localPosition+Vector3.down*3.8f,.155f,.155f);
                else if(unit.name=="WharfDeck(Clone)")
                {
                    bool across=Mathf.Abs(unit.localRotation.y)>.5f && Mathf.Abs(unit.localRotation.w)>.5f;
                    Vector3 scale=unit.localScale;
                    for(int i=-1;i<=1;i+=2)
                    for(int j=-1;j<=1;j+=2)
                    {
                        var p=unit.TransformPoint(i*1.6f,-3.9f,j*1.72f);
                        Seat(root.InverseTransformPoint(p),.15f*(across?scale.z:scale.x),.15f*(across?scale.x:scale.z));
                    }
                }
            }
            foreach(var seat in seats)bed.Post(seat.p,1,seat.x,seat.z);
            bed.Seal();
        }
    }
}

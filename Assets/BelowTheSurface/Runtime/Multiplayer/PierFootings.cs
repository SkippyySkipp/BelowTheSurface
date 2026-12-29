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
        Mesh wood,shore;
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
        void OnDestroy()
        {
            if(wood)Destroy(wood);
            if(shore)Destroy(shore);
        }

        // The deck joists are above the tide mark. Fit submerged side braces
        // to the same piles, leaving both the central swim lane and the gap
        // between the approach and a neighbouring bridge open.
        void Brace(Vector3 a,Vector3 b,float radius)
        {
            Vector3 dir=(b-a).normalized;
            Vector3 side=Vector3.Cross(dir,Vector3.up).normalized;
            Vector3 other=Vector3.Cross(dir,side);
            int first=points.Count;
            const int sides=8;
            for(int end=0;end<2;end++)
            for(int k=0;k<=sides;k++)
            {
                float t=(float)k/sides, angle=t*Mathf.PI*2;
                Vector3 n=side*Mathf.Cos(angle)+other*Mathf.Sin(angle);
                points.Add((end==0?a:b)+n*radius);
                normals.Add(n);
                uv.Add(new Vector2(.08f+end*.54f,(209+155*t)/2048));
                shade.Add(new Color32(182,182,182,255));
                if(end==0 || k==0)continue;
                int i=first+k,j=i+sides+1;
                indices.Add(i-1);indices.Add(i);indices.Add(j);
                indices.Add(i-1);indices.Add(j);indices.Add(j-1);
            }
        }

        // The imported wave-cut columns end at fixed depths. On a sloping
        // seabed those flat cuts can hang in open water, especially at the
        // corners of the larger houses where the round core no longer reaches.
        // Run staggered, overlapping outcrops down to the streamed triangles.
        // This is one visual batch. The original SkirtSolid is untouched.
        void FitShore(float width,float back)
        {
            if(!Seafloor.BedMaterial)return;
            int capacity=width>0 ? 47500 : 9600;
            var v=new List<Vector3>(capacity);
            var tint=new List<Color32>(capacity);
            var finish=new List<Vector2>(capacity);
            var ix=new List<int>(capacity*6);
            var rng=new System.Random(873+(int)(width*71));
            float Range(float lo,float hi)=>Mathf.Lerp(lo,hi,(float)rng.NextDouble());
            float Ground(Vector3 p)=>Seafloor.Height(transform.TransformPoint(p))-transform.position.y;
            void Point(Vector3 p,float exposure,bool leaf=false)
            {
                v.Add(p);
                byte light=(byte)(255*Mathf.Clamp01(exposure));
                tint.Add(new Color32(light,light,light,255));
                finish.Add(leaf ? new Vector2(6,exposure) : Vector2.zero);
            }
            void Face(int i,int j,int k){ix.Add(i);ix.Add(j);ix.Add(k);}
            void Join(int first,int count)
            {
                for(int k=0;k<count;k++)
                {
                    int i=first+k,j=first+(k+1)%count;
                    Face(i-count,i,j-count);Face(j-count,i,j);
                }
            }
            void Tuft(Vector3 root,float size)
            {
                // Folded olive fans emerge from fissures on the shoulder.
                for(int j=0;j<6;j++)
                {
                    float angle=j*2.4f+Range(-.38f,.38f);
                    var d=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    var cross=new Vector3(-d.z,0,d.x);
                    float h=size*Range(.53f,1.08f);
                    for(int k=0;k<=5;k++)
                    {
                        float t=k*.2f;
                        var q=root+h*(Vector3.up*t+d*(.12f+.51f*t*t)+cross*.09f*Mathf.Sin(t*4.5f+j));
                        float w=h*(.013f+.104f*Mathf.Sin(2.93f*t));
                        float light=.37f+t*.53f;
                        int start=v.Count;
                        Point(q+cross*w,light,true);Point(q-d*w*.27f,light-.1f,true);
                        Point(q-cross*w,light,true);Point(q+d*w*.49f,light+.08f,true);
                        if(k>0)Join(start,4);
                        if(k==5){Face(start,start+2,start+1);Face(start,start+3,start+2);}
                    }
                }
            }
            void Crag(Vector3 crown,Vector3 outward,float span,float reach,bool growth,float size=1)
            {
                float floor=Ground(crown);
                if(!float.IsFinite(floor) || floor>=crown.y)return;
                var across=new Vector3(-outward.z,0,outward.x);
                float seed=Range(0,6.28f);
                const int sides=17;
                int cap=v.Count;
                Point(crown,.85f);
                // A rolled upper lip, a recessed seam and a flared buried toe.
                // Keep the small details near the waterline even on deep plots.
                for(int level=0;level<8;level++)
                {
                    float w=level switch{0=>.37f,1=>.71f,2=>.87f,3=>.95f,4=>.88f,5=>1.01f,6=>1.17f,_=>1.22f};
                    float fall=size*(level switch{0=>.07f,1=>.31f,2=>.62f,3=>1.08f,4=>1.38f,5=>1.76f,6=>2.62f,_=>3.57f});
                    float light=level switch{0=>.93f,1=>.79f,2=>.75f,3=>.69f,4=>.43f,5=>.62f,6=>.54f,_=>.32f};
                    int start=v.Count;
                    for(int k=0;k<sides;k++)
                    {
                        float a=k*(Mathf.PI*2/sides)+seed;
                        float r=w*(1+.121f*Mathf.Sin(3*a+seed)+.079f*Mathf.Cos(5*a-seed)+.04f*Mathf.Cos(4*a+level*.5f));
                        var p=crown+across*(span*r*Mathf.Cos(a))+outward*(reach*r*Mathf.Sin(a));
                        p+=outward*(fall*.23f)+across*(fall*.28f*Mathf.Cos(seed));
                        p.y-=fall*(1+.12f*Mathf.Sin(2*a+seed))+.34f*r*size*Mathf.Cos(a+seed);
                        if(level==7)
                        {
                            // Sink every toe past the low side of the bank.
                            float y=Ground(p);
                            p.y=Mathf.Min(p.y,Mathf.Min(floor,float.IsFinite(y)?y:floor)-.69f);
                        }
                        Point(p,light+.053f*Mathf.Sin(4*a+level));
                    }
                    if(level==0)
                        for(int i=0;i<sides;i++)Face(cap,start+i,start+(i+1)%sides);
                    else Join(start,sides);
                }
                if(growth)
                {
                    // Plant at a real vertex on the exposed lip. Keep all
                    // leaf tips under the tide and out of the approach.
                    int lip=cap+1+3*sides,edge=lip;
                    for(int i=1;i<sides;i++)
                        if(Vector3.Dot(v[lip+i]-v[edge],outward)>0)edge=lip+i;
                    var root=v[edge]-outward*.115f-Vector3.up*.1f;
                    float h=Mathf.Min(Range(.58f,1.08f),(-1.58f-root.y)*.89f);
                    if(h>.15f)Tuft(root,h);
                }
            }
            if(width==0)
            {
                // The starter cove has a shortened front arc and two palm
                // ledges clear of the outermost piles on the wide landing.
                for(int k=0;k<30;k++)
                {
                    float a=k*(Mathf.PI*2/30);
                    var d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    var p=d*12.91f;
                    if(p.z<0)p.z*=.736f;
                    p.y=Range(-2.17f,-1.78f);
                    Crag(p,d,Range(2.18f,2.81f),Range(1.41f,1.94f),k%3!=1);
                }
                for(int side=-1;side<=1;side+=2)
                    for(int j=0;j<3;j++)
                        Crag(new Vector3(side*8.63f,-1.02f,-10.56f+1.9f*j),Vector3.right*side,1.64f,1.32f,true);
            }
            else
            {
                void Run(Vector3 from,Vector3 to,Vector3 outward,float depth)
                {
                    int count=Mathf.CeilToInt(Vector3.Distance(from,to)/2.18f);
                    for(int i=0;i<=count;i++)
                    {
                        var p=Vector3.Lerp(from,to,(float)i/count)+outward*Range(-.34f,.22f);
                        p.y=Range(-2.3f,-1.69f);
                        Crag(p,outward,Range(1.84f,2.57f),depth*Range(.82f,1.02f),i%3!=2,Range(.76f,1.38f));
                        // Smaller ledges overlap the downward joints. Their
                        // crowns stagger along the slope instead of forming
                        // a single vertical row of cut column ends.
                        var ledge=p+outward*(depth*Range(.71f,1.01f))+(to-from).normalized*Range(.52f,1.28f);
                        ledge.y-=Range(1.19f,2.38f);
                        Crag(ledge,outward,Range(1.15f,2.17f),Range(.68f,1.13f),i%3!=0,Range(.37f,.72f));
                        ledge+=outward*Range(.38f,.89f)-(to-from).normalized*Range(.46f,1.2f);
                        ledge.y-=Range(.41f,1.14f);
                        Crag(ledge,outward,Range(.59f,1.31f),Range(.43f,.79f),false,Range(.24f,.49f));
                    }
                }
                for(int side=-1;side<=1;side+=2)
                {
                    // The return is recessed to preserve the gap under the
                    // stairs and alongside both sets of corner bollards.
                    Run(new Vector3(side*4.45f,0,-9.59f),new Vector3(side*(width+.71f),0,-9.8f),Vector3.back,2.26f);
                    Run(new Vector3(side*(width+1.07f),0,-7.16f),new Vector3(side*(width+1.2f),0,back-.71f),Vector3.right*side,1.86f);
                }
                Run(new Vector3(-2.41f,0,-7.48f),new Vector3(2.41f,0,-7.48f),Vector3.back,1.76f);
                Run(new Vector3(-width,0,back+1.48f),new Vector3(width,0,back+1.36f),Vector3.forward,2.05f);
            }
            if(v.Count==0)return;
            shore=new Mesh{name="Saltglass • intertidal reef"};
            shore.SetVertices(v);shore.SetColors(tint);shore.SetUVs(1,finish);shore.SetTriangles(ix,0);
            shore.RecalculateNormals();shore.UploadMeshData(true);
            var reefs=new GameObject("Intertidal reef");
            reefs.transform.SetParent(transform,false);
            reefs.AddComponent<MeshFilter>().sharedMesh=shore;
            var r=reefs.AddComponent<MeshRenderer>();
            Seafloor.UseBedMaterial(r);
            var block=new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            var stone=Seafloor.BedColor(transform.position-Vector3.up*3);
            stone.a=2;
            block.SetVector("_BTS_RockTint",stone);
            r.SetPropertyBlock(block);
        }

        static PierFootings Begin(Transform root)
        {
            var t=new GameObject("Tide piles").transform;
            t.SetParent(root,false);
            return t.gameObject.AddComponent<PierFootings>();
        }

        internal static void Approach(Transform root,float width=0,float back=0)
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
                float x=sign*(width==0 ? 1.71f : 1.69f);
                float mid=width==0 ? -15.134f : -15.112f;
                float near=width==0 ? -11.768f : -12.064f;
                bed.Brace(new Vector3(x,-1.86f,-18.13f),new Vector3(x,-1.86f,near),.105f);
                bed.Brace(new Vector3(x,-2.91f,-18.13f),new Vector3(x,-1.86f,-16.94f),.087f);
                bed.Brace(new Vector3(x,-2.91f,mid),new Vector3(x,-1.86f,mid-1.12f),.087f);
                bed.Brace(new Vector3(x,-2.91f,mid),new Vector3(x,-1.86f,mid+1.12f),.087f);
                bed.Brace(new Vector3(x,-2.91f,near),new Vector3(x,-1.86f,near-1.13f),.087f);
                var post=width==0 ? new Vector3(sign*3.48f,-1.86f,-11.428f) : new Vector3(sign*2.98f,-1.86f,-10.92f);
                bed.Brace(new Vector3(x,-1.86f,near),post,.105f);
                bed.Brace(new Vector3(x,-1.86f,near),post-Vector3.up*1.09f,.087f);
            }
            bed.FitShore(width,back);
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

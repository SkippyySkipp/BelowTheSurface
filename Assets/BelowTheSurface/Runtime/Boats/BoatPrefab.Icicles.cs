using System.Collections.Generic;
using UnityEngine;

namespace BelowTheSurface.Boats
{
    public sealed partial class BoatPrefab
    {
        // ArtSource/Tidefin/build.py stations, shared by both open skiffs.
        // Each sample is (station running aft, half beam, height).
        static readonly Vector3[] SkiffRail={
            new(-2.84f,.045f,.946f),new(-2.65f,.257f,.874f),new(-2.35f,.482f,.779f),
            new(-1.97f,.657f,.691f),new(-1.52f,.784f,.626f),new(-1.04f,.867f,.59f),
            new(-.5f,.909f,.574f),new(.06f,.923f,.57f),new(.59f,.92f,.586f),
            new(1.14f,.904f,.61f),new(1.66f,.864f,.654f),new(2.1f,.821f,.71f),
            new(2.47f,.78f,.78f),new(2.71f,.744f,.836f)
        };

        static Vector3 RailPoint(int tier,int side,float z)
        {
            if(tier<3)
            {
                int i=1;
                while(i<SkiffRail.Length-1 && -z>SkiffRail[i].x)i++;
                var a=SkiffRail[i-1];
                var b=SkiffRail[i];
                var rim=Vector3.Lerp(a,b,Mathf.InverseLerp(a.x,b.x,-z));
                return new Vector3(side*(rim.y+.052f),rim.z-.038f,z);
            }

            // Match the main sheer strip in ArtSource/Fleet/flotilla.py. The
            // original design id controls the curve even after a shop reorder.
            var ship=Ships[tier-3];
            int design=SaveId(tier);
            bool tech=design is >=9 and <=11 || ship.style=="foil";
            bool broad=design<=8 || ship.style is "river" or "junk" or "scarlet" or "violet";
            float bow=Mathf.Max(0,(z-2.12f)/(ship.bow-2.12f));
            float aft=Mathf.Max(0,(-z-2.65f)/(ship.stern-2.65f));
            float width=ship.beam-(ship.beam-.098f)*Mathf.Pow(bow,tech?1.55f:2.05f)-(broad?.28f:.19f)*aft*aft;
            float rise=Mathf.Max(0,(z-2)/(ship.bow-2));
            float rake=Mathf.Max(0,(-z-2.34f)/(ship.stern-2.34f));
            float height=.344f+(tech?.43f:.65f)*Mathf.Pow(rise,1.7f)+.26f*rake*rake;
            return new Vector3(side*(width+.066f),height,z);
        }

        internal static Mesh FreezeRails(int tier)
        {
            var vertices=new List<Vector3>();
            var roots=new List<Vector4>();
            var triangles=new List<int>();
            var rng=new System.Random(9043+tier*79);
            float Range(float min,float max)=>Mathf.Lerp(min,max,(float)rng.NextDouble());
            float stern=tier<3?2.71f:Ships[tier-3].stern;
            float bow=tier<3?2.84f:Ships[tier-3].bow;
            for(int side=-1;side<=1;side+=2)
            {
                for(float center=-stern+.34f;center<bow-.33f;center+=Range(.66f,1.39f))
                {
                    int cluster=rng.Next(2,6);
                    float size=Range(.24f,.49f);
                    for(int j=0;j<cluster;j++)
                    {
                        float z=center+(j-cluster*.5f)*.109f+Range(-.018f,.018f);
                        if(Mathf.Abs(z)<(tier<3?.66f:1.34f))continue;
                        var anchor=RailPoint(tier,side,z);
                        float length=size*(j==cluster/2?1:Range(.29f,.86f));
                        float radius=.021f+.082f*length;
                        float phase=Range(0,6.28f);
                        float delay=Range(0,.42f);
                        var lean=new Vector3(side*Range(.008f,.043f),0,Range(-.022f,.022f));
                        Vector3 Ring(int k,float depth,float scale)
                        {
                            float a=phase+k*(Mathf.PI*2/5);
                            return anchor+lean*depth+Vector3.down*(length*depth)+
                                new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*(radius*scale);
                        }
                        void Face(Vector3 a,Vector3 b,Vector3 c)
                        {
                            int start=vertices.Count;
                            vertices.Add(a);vertices.Add(b);vertices.Add(c);
                            var root=new Vector4(anchor.x,anchor.y,anchor.z,delay);
                            for(int n=0;n<3;n++){triangles.Add(start+n);roots.Add(root);}
                        }
                        // A frosted collar, a narrowed neck and a long, faceted tip.
                        for(int k=0;k<5;k++)
                        {
                            var a=Ring(k,0,1.18f);
                            var b=Ring(k+1,0,1.18f);
                            var c=Ring(k,.19f,.75f);
                            var d=Ring(k+1,.19f,.75f);
                            Face(a,b,c);
                            Face(c,b,d);
                            Face(c,d,Ring(0,1,0));
                            Face(anchor,b,a);
                        }
                    }
                }
            }
            var mesh=new Mesh {name=HullName(tier)+" rail ice"};
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,roots);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}

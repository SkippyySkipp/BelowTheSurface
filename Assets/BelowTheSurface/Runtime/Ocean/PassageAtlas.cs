using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    // These coordinates also drive the Blender publisher. Positive Z is north.
    // Each shore has a watertight approach from every direction. Nothing in
    // the navigation data depends on the camera or the render distance.
    internal static class PassageAtlas
    {
        internal const int NewIslands=50, BankOffset=62;
        internal static readonly string[] Summits={"KeeperPoint","WestWood","Cascade","GullArch",
            "LanternArch","HighFalls","Seracs","IceWall"};
        internal readonly struct Isle
        {
            internal readonly int id,model;
            internal readonly Vector3 centre;
            internal readonly float a,b,angle,phase;
            readonly float cos,sin;
            internal Isle(int index,int x,int z,int major,int minor,int yaw,int form)
            {
                id=index;model=form;centre=new Vector3(x,0,z);a=major;b=minor;
                angle=yaw;phase=index*2.399963f;
                cos=Cos(yaw*Deg2Rad);sin=Sin(yaw*Deg2Rad);
            }
            internal bool Ridge=>model is >=8 and <14;
            internal Quaternion Rotation=>Quaternion.Euler(0,angle,0);
            internal bool Northwind => id is >=10 and <20;
            internal string Summit=>model<8?Summits[model]:Ridge
                ?(Northwind?"Crown":"Folded")+(model-8)
                :"Skerry"+(model-14);
            internal Vector3 SummitScale
            {
                get
                {
                    if(Ridge)return new Vector3(a*.33f,b*.79f,b*.47f);
                    if(model>=14)return new Vector3(a/26,b/17,b/26);
                    float w=model switch {0=>115,2=>198,5=>161, _=>139};
                    float h=model switch {0=>72,1=>77,2=>89,3=>51,4=>54,5=>98,_=>99};
                    return new Vector3(a/w,Min(a/w,b/h)*(model==2?.89f:1),b/h);
                }
            }
            // Inverse of the rings in passages.py. The distance is in units
            // along the short axis, conservative at the ends of a long spit.
            internal float Distance(float x,float z)
            {
                x-=centre.x;z-=centre.z;
                float u=(x*cos-z*sin)/a,v=(x*sin+z*cos)/b;
                float r=Sqrt(u*u+v*v);
                if(r>1.29f+72/b)return (r-1.24f)*b;
                float t=Atan2(v,u);
                return (r-Radius(t))*b;
            }
            internal float Radius(float t)=>1+.093f*Sin(3*t+phase)+.071f*Cos(2*t-phase)+
                .049f*Sin(7*t+.7f*phase)+.018f*Cos(13*t+phase);
        }

        // Index, X, Z, radii, yaw, summit. Group members have staggered
        // bearings, with an island crossing each direct deep-water approach.
        internal static readonly Isle[] Islands={
            // Mariana lagoon
            new(0,9,1484,121,67,9,3),
            new(1,-268,1438,81,49,-23,19),
            new(2,-506,1557,134,78,45,1),
            new(3,-704,1840,167,93,79,5),
            new(4,-494,2155,132,71,-51,4),
            new(5,-229,2375,76,54,-35,17),
            new(6,281,1534,91,59,-24,23),
            new(7,534,1672,122,79,-48,2),
            new(8,666,1960,127,78,94,1),
            new(9,432,2260,173,90,41,8),
            // Northwind
            new(10,-3630,4737,196,105,154,7),
            new(11,-4040,4541,139,71,-6,6),
            new(12,-4504,4739,161,114,31,9),
            new(13,-4771,5121,134,77,71,6),
            new(14,-4768,5494,150,93,115,7),
            new(15,-4482,5906,205,130,-35,10),
            new(16,-3975,6098,167,91,-8,7),
            new(17,-3497,5925,139,82,28,6),
            new(18,-3208,5553,184,106,52,11),
            new(19,-3468,5167,99,73,-57,6),
            // Bell Deep
            new(20,3926,3346,193,100,-42,2),
            new(21,4282,3223,112,61,7,16),
            new(22,4560,3381,152,77,29,1),
            new(23,5014,3259,173,117,-29,5),
            new(24,5290,3612,117,71,81,23),
            new(25,5192,4036,169,100,68,4),
            new(26,4904,4523,215,134,23,12),
            new(27,4319,4572,183,114,-18,1),
            new(28,3948,4236,163,110,-64,5),
            new(29,4051,3818,87,60,53,14),
            // Blackwater
            new(30,-3927,-2712,159,84,-26,3),
            new(31,-4430,-2368,209,106,17,4),
            new(32,-4956,-2487,135,87,-34,18),
            new(33,-5240,-2869,191,113,-70,3),
            new(34,-5159,-3319,145,63,37,21),
            new(35,-4876,-3704,172,78,-34,4),
            new(36,-4500,-3923,185,106,19,3),
            new(37,-4092,-3707,99,78,-61,22),
            new(38,-3812,-3364,170,88,62,3),
            new(39,-4050,-3104,95,57,37,24),
            // Southreach
            new(40,4012,-4783,201,110,43,5),
            new(41,4461,-4547,163,98,13,1),
            new(42,4938,-4777,123,80,67,20),
            new(43,5285,-5078,193,105,72,2),
            new(44,5289,-5606,251,152,107,13),
            new(45,4987,-6127,216,120,143,5),
            new(46,4471,-6232,155,99,3,1),
            new(47,4117,-5930,157,72,35,3),
            new(48,3809,-5543,143,92,66,4),
            new(49,3941,-5189,89,48,-26,25),
            // Home waters
            new(50,-546,143,174,87,-69,2),
            new(51,-139,486,100,61,-7,0),
            new(52,373,565,132,73,32,1),
            new(53,404,-38,126,71,-37,3),
            new(54,-1084,76,298,164,83,8),
            new(55,938,173,334,214,-72,12),
            new(56,-147,949,120,69,-23,4),
            new(57,-976,798,295,190,-42,11),
            new(58,1008,1004,275,164,131,9),
            new(59,322,-471,192,90,32,5),
            new(60,-327,-509,184,105,-9,1),
            new(61,-348,1161,113,58,32,17),
        };
        static readonly Dictionary<Vector2Int,List<int>> cells=new();

        static PassageAtlas()
        {
            foreach(var island in Islands)
            {
                float reach=island.a*(1.24f+86/island.b);
                var first=Key(island.centre.x-reach,island.centre.z-reach);
                var last=Key(island.centre.x+reach,island.centre.z+reach);
                for(int x=first.x;x<=last.x;x++)
                for(int z=first.y;z<=last.y;z++)
                {
                    var key=new Vector2Int(x,z);
                    if(!cells.TryGetValue(key,out var refs))cells[key]=refs=new List<int>();
                    refs.Add(island.id);
                }
            }
        }
        static Vector2Int Key(float x,float z)=>new(FloorToInt(x/128),FloorToInt(z/128));
        internal static List<int> Candidates(float x,float z)=>cells.TryGetValue(Key(x,z),out var refs)?refs:null;
        internal static float Distance(float x,float z)
        {
            var candidates=Candidates(x,z);
            float d=float.PositiveInfinity;
            if(candidates!=null)for(int i=0;i<candidates.Count;i++)
                d=Min(d,Islands[candidates[i]].Distance(x,z));
            return d;
        }
        internal static float Distance(Vector3 p)=>Distance(p.x,p.z);
        internal static float BeachDepth(float d)=>.23f+Max(0,d)*.30f;
        internal static float Bed(float x,float z,float sea,float original)
        {
            float d=Distance(x,z);
            if(d>=64)return original;
            // The wet beach rolls through this slope roughly two metres out.
            // Keep the bed unbroken through the buried rim and the surf.
            float ledge=sea-BeachDepth(d);
            return Lerp(ledge,original,SmoothStep(0,1,InverseLerp(12,64,d)));
        }
    }
}

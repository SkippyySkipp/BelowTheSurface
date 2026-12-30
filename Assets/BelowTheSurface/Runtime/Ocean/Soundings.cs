using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    // Soundings use the same metres and coordinates as the streamed bed.
    // A mark is a safe landing on a formation, never the deepest possible dive.
    internal static class Soundings
    {
        internal const int LocalCount=9;
        internal static int Count=>points.Length;
        readonly struct Mark
        {
            internal readonly Vector3 position;
            internal readonly int suit;
            internal readonly float radius,depth;
            internal readonly string name,band,landmark,hint,relic;
            internal Mark(string name,string band,int suit,int x,int z,float depth,float radius,
                string landmark,string hint,string relic)
            {
                position=new Vector3(x,0,z);
                this.name=name;this.band=band;this.suit=suit;this.depth=depth;this.radius=radius;
                this.landmark=landmark;this.hint=hint;this.relic=relic;
            }
        }

        // Centre the landing and the adjacent survey site on separate 24 m tiles.
        // First Light is always relative to the actual home berth.
        static readonly Mark[] points={
            new("Coastal Shallows","0–15 m",0,0,52,8,0,"First Light",
                "Sail to the red buoy. Follow the rippled sand to the first ledge.",null),
            new("Coral Gardens","10–35 m",1,324,180,24,152,"The sun window",
                "Swim through the coral arch. Look for carved stone on the far side.","portico"),
            new("Kelp Forests","20–60 m",2,-324,204,42,151,"Green passage",
                "Follow the open lane through the kelp to the cave on your right.","skiff"),
            new("Shipwreck Graveyard","40–100 m",2,12,300,76,72,"The broken hold",
                "Look between the broken ribs. A second hull lies beyond the sand bar.","galleon"),
            new("Underwater Mountains","15–150 m",3,156,516,112,191,"Twin peaks",
                "Dive into the saddle. Follow the pale crystals between the two peaks.","geode"),
            new("Midnight Basin","100–300 m",4,-492,708,260,205,"The jelly drift",
                "Follow the blue glow down the rim of the bowl to a research station.","habitat"),
            new("Volcanic Fields","150–400 m",5,540,852,365,185,"Sulfur chimneys",
                "Take the dark ash path between the yellow vents. Look for a fossil.","wyrm"),
            new("The Abyss","400–1,000 m",6,276,1212,780,212,"The fallen ring",
                "Follow the broken bronze inlay under the ring to the sunken temple.","sanctum"),
            new("The Mariana Rift","1,000–3,000 m",7,12,2004,2400,405,"Last signal",
                "Find the amber lamps on the lander. The final drop is to the north.","ironclad"),
            new("Northwind","700–1,260 m",7,-4092,5340,1260,395,"Ice saddle",
                "Pass between the blue ice cliffs. Follow the crystal seam past the lost recorder.","ironclad"),
            new("Bell Deep","900–1,850 m",7,4548,3876,1850,412,"Drowned bell",
                "Go around the waterfall into the wooded bay. Dive beneath the bell in the broken ring.","ironclad"),
            new("Blackwater","1,000–2,200 m",7,-4572,-3156,2200,420,"The ember well",
                "Round the golden arches. Swim between the fossil ribs to the smoking vents.","ironclad"),
            new("Southreach","800–1,450 m",7,4500,-5364,1450,375,"The last watch",
                "Sail into the hooked bay. Look for the yellow lights of a sunken research craft.","ironclad")
        };
        internal static Vector3 Position(int id,Vector3? firstLight=null)=>id==0 && firstLight.HasValue?firstLight.Value:points[id].position;
        internal static string Name(int id)=>points[id].name;
        internal static string Band(int id)=>points[id].band;
        internal static string Landmark(int id)=>points[id].landmark;
        internal static string Hint(int id)=>points[id].hint;
        internal static int Suit(int id)=>points[id].suit;
        internal static float TargetDepth(int id)=>points[id].depth;
        internal static string Relic(int id)=>points[id].relic;
        internal static int Formation(int id)=>id switch {9=>4,10=>7,11=>6,12=>8,_=>id};
        internal static bool InTrench(float x,float z)
        {
            for(int i=7;i<Count;i++)
            {
                ref readonly var site=ref points[i];
                float dx=x-site.position.x,dz=z-site.position.z,r=site.radius+45;
                if(dx*dx+dz*dz<r*r)return true;
            }
            return false;
        }
        internal static float DepthAt(OceanRenderer sea,float x,float z)
        {
            if(PassageAtlas.Distance(x,z)<=0)return 0;
            var p=new Vector3(x,0,z);
            var bank=OffshoreBank.At(sea.FloorSeed,p);
            if(bank.Exposed && bank.BeachDistance(p)<=0)return 0;
            return sea.Settings.waterLevel-Seafloor.Bedrock(sea,x,z);
        }

        internal static int Near(float x,float z,float radius)
        {
            for(int id=1;id<Count;id++)
            {
                var p=points[id].position;
                float dx=x-p.x,dz=z-p.z;
                if(dx*dx+dz*dz<radius*radius)return id;
            }
            return -1;
        }


        internal static Vector3 Vent(int j)=>new((j%2==0?1:-1)*(3.81f+1.27f*Sin(j*3.78f)),0,j*1.42f-2.6f);
        internal static float VentHeight(int j)=>3.81f+2.63f*Cos(j*2.57f+.97f);

        // Kinematic divers, including remote players outside the rendering
        // window, collide with the same main volumes. A correction already
        // inside a wall may always move out. Fins and soft fronds stay clear.
        internal static Vector3 Slide(Vector3 feet,Vector3 step,float height,float sea)
        {
            int id=Near(feet.x,feet.z,28);
            if(id<1 || id==5 || Abs(sea-feet.y-TargetDepth(id))>24)return step;
            Vector3 relative=feet-(Position(id)+Vector3.up*(sea-TargetDepth(id)));
            int site=id;
            id=Formation(id);
            void Stone(Vector3 c,Vector3 size)
            {
                var q=relative+step-c;
                q.y+=Clamp(-q.y,.2f,Max(.2f,height-.19f));
                size+=Vector3.one*.21f;
                var n=new Vector3(q.x/size.x,q.y/size.y,q.z/size.z);
                if(n.sqrMagnitude>=1)return;
                n=new Vector3(n.x/size.x,n.y/size.y,n.z/size.z).normalized;
                float dot=Vector3.Dot(step,n);
                if(dot<0)step-=n*dot;
            }
            if(site==9)
            {
                Stone(new Vector3(-2.68f,.74f,-.71f),new Vector3(.53f,.48f,.57f));
                for(int side=-1;side<=1;side+=2)
                for(int j=0;j<11;j++)
                {
                    float h=.78f+2.94f*Pow(.5f+.5f*Cos(j*2.1f+side),2);
                    float x=side*(3.75f+.69f*Sin(.81f*j+side));
                    Stone(new Vector3(x+.115f*h*Cos(j+31*side),.42f*h,j*.85f-.83f),
                        new Vector3(.18f*h,.61f*h,.18f*h));
                }
            }
            if(site==10)
            {
                Stone(new Vector3(1.16f,4.77f,4.26f),new Vector3(1.04f,1.02f,1.04f));
                for(int j=0;j<=7;j++)
                    Stone(Vector3.Lerp(new Vector3(-1.39f,6.6f,4.6f),new Vector3(3.82f,5.81f,3.56f),j/7f),
                        new Vector3(.4f,.21f,.22f));
            }
            if(site==11)
            {
                for(int side=-1;side<=1;side+=2)
                for(int j=0;j<8;j++)
                {
                    float h=(1.5f+.77f*Sin(j*.66f))*(.92f+.23f*Sin(j*5+side));
                    float x=side*(2.74f+.2f*Cos(j));
                    Stone(new Vector3(x,h*.34f,j*1.44f-2.39f),new Vector3(.34f,h*.55f,.18f));
                    Stone(new Vector3(x-side*.69f,h*.79f,j*1.44f-2.17f),new Vector3(.63f,h*.21f,.16f));
                }
            }
            if(site==12)
            {
                Stone(new Vector3(.4f,2.01f,2.01f),new Vector3(.64f,.61f,.53f));
                for(int s=-1;s<=1;s+=2)
                    Stone(new Vector3(.4f+s*1.15f,.91f,2.94f),new Vector3(.36f,.91f,1.62f));
            }
            if(id is 1 or 2)
            {
                float s=id==2?1.32f:1;
                for(int i=0;i<14;i++)
                {
                    float a=PI*i/13;
                    var center=PortalRock(id==2,a);
                    Stone(center+Vector3.forward*(id==2?2.79f:0),
                        new Vector3(s*1.24f,s*(1.03f+.39f*Abs(Cos(a))),id==2?5.12f:1.72f));
                }
            }
            if(id==3)
            {
                // The splintered end and the upper deck stay open to swimmers.
                var pitch=Quaternion.Euler(4,-18,-12);
                for(int j=0;j<11;j++)
                for(int side=-1;side<=1;side+=2)
                {
                    float z=j-3.5f;
                    float w=3.14f-z*z*.034f;
                    var center=pitch*new Vector3(side*w,1.85f,z)+new Vector3(.4f,-.38f,3);
                    Stone(center,new Vector3(.28f,1.86f,.76f));
                }
            }
            if(id==4)
                for(int s=-1;s<=1;s+=2)
                {
                    Stone(new Vector3(s*6,1,4),new Vector3(3.18f,5.1f,4.21f));
                    Stone(new Vector3(s*4.7f,1,7),new Vector3(2.7f,7.68f,4.19f));
                }
            if(id==6)
                for(int j=0;j<9;j++)
                {
                    float h=VentHeight(j);
                    Stone(Vent(j)+Vector3.up*h*.42f,new Vector3(.148f*h,.72f*h,.151f*h));
                }
            if(id==7)
            {
                var tilt=Quaternion.Euler(-12,-12,-18);
                for(int j=0;j<32;j++)
                {
                    if(j is 6 or 7 or 8 or 9 or 21)continue;
                    var a=j*PI/16;
                    var q=tilt*new Vector3(Cos(a),Sin(a),0);
                    Stone(new Vector3(0,3,4)+q*4.21f,new Vector3(.65f,.59f,.96f));
                }
            }
            // Four fractured buttresses flank the two lowest marks. Leave
            // the centre and the actual survey lane open for an ascent.
            if(id is 7 or 8 && Abs(relative.x)>5f)
            {
                int side=relative.x<0?-1:1;
                for(int j=0;j<4;j++)
                {
                    float h=(id==7?8:12)+2*j+3.4f*side*Sin(2.3f*j);
                    var baseAt=new Vector3(side*(9+.91f*Sin(j*1.1f)),0,7+j*4);
                    for(int k=0;k<3;k++)
                    {
                        float y=h*(.12f+.31f*k);
                        Stone(baseAt+new Vector3(side*.067f,1,-.042f)*y,
                            new Vector3(1.87f,h*.24f,3.26f));
                    }
                }
            }
            if(id==8)Stone(new Vector3(.4f,1.97f,3),new Vector3(.95f,.77f,1.01f));
            return step;
        }

        internal static Vector3 PortalRock(bool forest,float angle)=>
            new Vector3(forest?3.3f:0,0,3.5f)+(forest?1.32f:1)*
            new Vector3(4.15f*Cos(angle),4.64f*Sin(angle)-.29f+.53f*Sin(2*angle)+.26f*Sin(5*angle),.6f*Sin(4*angle));

        static float Ease(float a,float b,float x)=>SmoothStep(0,1,InverseLerp(a,b,x));
        static float Peak(float x,float z,float width,float length)
        {
            float t=Max(0,1-x*x/(width*width)-z*z/(length*length));
            return t*t;
        }

        internal static float Shape(float x,float z,float old,float rolls,float ridges,float sand)
        {
            // Retain the seeded tutorial lip, the legacy story corridor and the
            // bearings of old objectives. Beyond it, fold the plain into a basin
            // and rise again on the far side. No unbounded increase with latitude.
            if(z<92 && Abs(x)<145 && z> -130)return old;
            float outer=Max(Ease(145,545,Abs(x)),Ease(1270,1640,z));
            outer=Max(outer,Ease(130,660,-z));
            float d=old;
            if(outer>0)
            {
                // An outer shelf, independent of sailing distance. Crossing a
                // trench always returns to sunlit water on its other side.
                float ridge=Sin(.0061f*x+.0038f*z+rolls*1.4f);
                float scallop=Cos(.0039f*z-.009f*x+ridge);
                float plain=41+14*ridge+11*scallop+29*rolls+9*ridges+3*sand;
                float rim=Ease(ReturnCurrent.Start-650,ReturnCurrent.Start-70,Max(Abs(x),Abs(z)));
                d=Lerp(old,Lerp(Max(11,plain),17+4*rolls,rim),outer);
            }
            for(int id=1;id<Count;id++)
            {
                ref readonly var m=ref points[id];
                float dx=x-m.position.x,dz=z-m.position.z;
                if(Abs(dx)>m.radius || Abs(dz)>m.radius)continue;
                float r=Sqrt(dx*dx+dz*dz);
                if(r>=m.radius)continue;
                float shape=rolls*.68f+ridges*.61f+sand*.18f;
                float w=Ease(m.radius,.48f*m.radius,r+Min(r,12f)*shape);
                float a=Abs(dx);
                float fold=Sin(.087f*dx+.042f*dz+2*rolls);
                float delta=id switch
                {
                    1=>4*fold+10*shape-9*Peak(dx-45,dz-22,25,42),
                    2=>7*fold+13*shape-13*Peak(dx+42,dz-8,27,54),
                    3=>-13*Ease(6,42,a)+6*shape+2*fold,
                    4=>-93*Peak(dx+62+.17f*dz,dz-2,55,80)-82*Peak(dx-59+.21f*dz,dz+17,53,74)+19*shape+7*fold,
                    5=>-135*Ease(14,143,r+rolls*20)+35*shape+6*fold,
                    6=>-98*Peak(dx+69,dz+2,59,89)-144*Peak(dx-73,dz-31,70,64)+52*shape+7*fold,
                    7=>-324*Ease(20,131,Abs(dx+dz*.41f+rolls*17))+117*shape+18*fold,
                    8=>600*Ease(36,104,dz)-1110*Ease(-15,-207,dz)
                        -1280*Ease(17,172,Abs(dx+.26f*dz+rolls*20))+96*shape+22*fold,
                    // Different fall lines create a chasm, a bowl, a diagonal
                    // fault and a crooked canyon. Keep the centre navigable.
                    9=>-760*Ease(26,163,Abs(dx+dz*.54f+rolls*22))+57*shape,
                    10=>-850*Ease(33,191,r+rolls*36)+72*shape+16*fold,
                    11=>-1250*Ease(20,182,Abs(dx-dz*.62f+rolls*35))+87*shape+34*fold,
                    _=>-790*Ease(22,165,Abs(dx+55*Sin(.021f*dz)+rolls*33))+68*shape
                };
                float floor=m.depth+delta*Ease(10,42,r);
                if(id==8)floor=Clamp(floor,890,3000);
                if(id>=LocalCount)floor=Min(m.depth,floor);
                // Leave room for the adjoining survey prop and its approach.
                float lane=Max(a,Abs(dz-10)-14);
                floor=Lerp(m.depth,floor,Ease(11,24,lane));
                d=Lerp(d,Max(8,floor),w);
            }
            return d;
        }
    }
}

using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    internal sealed partial class LegendSculpt
    {
        const int Scent=11, Lining=12;

        // Small individual blades used by the surrounding reef kits.
        void KelpBlade(Vector3 p,Vector3 dir,float size,int tint,int tips)
        {
            Tag(Sail);
            var axis=Vector3.Cross(dir,Vector3.up).normalized;
            Patch(9,3,tint,tips,(u,v)=>{
                float w=(v-.5f)*Pow(Sin(u*3.14f),.63f);
                return p+size*(dir*(.46f*u+.14f*Sin(u*PI))+Vector3.up*(u*.88f+w*.16f*Sin(15*u))+
                    axis*(.064f*Sin(u*6.3f)+w*(.29f+.058f*Sin(22*u))));
            });
        }
        // The mantle wraps the 2.45 m hiding volume. Each blade curls
        // around the cylinder rather than growing edge-on to the approaching diver.
        void VeilLeaf(Vector3 start,Vector3 end,float width,float bow,float lean,float seed,
            int baseColor,int tipColor,float emission)
        {
            Vector3 radial=new Vector3(start.x,0,start.z).normalized;
            Vector3 tangent=Vector3.Cross(Vector3.up,radial);
            Vector3 outward=Vector3.Cross(end-start,tangent).normalized;
            if(Vector3.Dot(outward,radial)<0)outward=-outward;
            Tag(Sail);
            const int rows=10,cols=4;
            int first=detail.Count;
            Patch(rows,cols,baseColor,tipColor,(u,v)=>{
                float s=v*2-1, arc=Sin(PI*u);
                float lobe=.98f+.085f*Sin(21*u+seed+s)+.05f*Cos(36*u-seed);
                float span=width*(.018f+Pow(Max(0,arc),.64f)*(.77f+.46f*u))*lobe;
                float flute=.09f*Sin(16*u+seed+2*s)*s*s-.19f*s*s-.065f*Abs(s);
                return Vector3.Lerp(start,end,u)+tangent*(s*span+arc*lean)+
                    outward*(arc*bow+span*flute)+Vector3.up*(span*.09f*s*Cos(seed+u*5));
            },emission,false,(u,v)=>Clamp01(.06f+.81f*u+.11f*Abs(2*v-1)+.055f*Sin(seed+u*9)));
            // Store signed distance across the blade for painted veins in the shader.
            for(int i=first;i<detail.Count;i++)
            {
                var data=detail[i];
                data.z=(i-first)%(cols+1)*.5f-1;
                detail[i]=data;
            }
        }

        void Refuge()
        {
            const int count=16;
            var up=Vector3.up;
            // The fine inner fronds overlap into a pleated veil. Seal the shoulders
            // and underside too, so gaps between the broad leaves don't expose a swimmer.
            Tag(Lining);
            Patch(16,80,0x0c3945,0x237b86,(u,v)=>{
                float a=v*2*PI, rise=Clamp01((u-.125f)/.75f);
                float radius=Clamp(Min(u,1-u)*8,.002f,1);
                float r=radius*(2.32f+.13f*Sin(rise*PI)+.065f*Cos(16*a+5*u));
                return LegendGrounds.Radial(a)*r+up*((u*2-1)*2.54f+.06f*radius*Sin(a*7));
            },.085f,true);
            for(int k=0;k<count;k++)
            {
                float a=k*2*PI/count,seed=k*2.39996f;
                var dir=LegendGrounds.Radial(a);
                var t=Vector3.Cross(up,dir);
                var foot=dir*2.27f-up*2.32f;
                var path=new[]{At(foot,.119f),At(dir*2.55f-t*.18f-up*1.34f,.088f),
                    At(dir*2.61f+t*.14f,.072f),At(dir*2.52f-t*.12f+up*1.21f,.058f),
                    At(dir*2.29f+t*.21f+up*(1.97f+.20f*Sin(seed)),.04f)};
                Tag(Reef);
                Sweep(0x287e85,1,8,0,.06f,path);
                // A leafy cup underneath, with load-bearing ribs converging on the stipe.
                var hub=-up*2.56f;
                Sweep(0x226571,1,7,0,.035f,At(hub,.18f),At(dir*1.34f-up*2.59f,.12f),At(foot,.11f));
                VeilLeaf(foot,hub,.68f,.19f,.12f,seed,0x115064,0x298d91,.08f);
                // Downturned blades soften the rim where the ribs meet the stalk.
                VeilLeaf(foot,foot+dir*(.82f+.43f*Sin(seed))-t*.51f+up*(.15f+.44f*Cos(seed)),
                    .39f,.24f,.18f,seed,0x123856,0x43bcac,.18f);
                for(int j=0;j<7;j++)
                {
                    float phase=seed+j*1.87f;
                    Vector3 p=Profile(path,.10f+j*.52f+.09f*Sin(phase));
                    float side=((j+k)&1)==0?1:-1;
                    float h=1.39f+.44f*Cos(phase);
                    var tip=p+up*h+t*(side*(.71f+.23f*Sin(phase)))+dir*(.43f+.45f*Cos(phase*2));
                    VeilLeaf(p,tip,.67f+.15f*Sin(phase),.28f+.12f*Cos(seed+j),-.19f*side,phase,
                        j%2==0?0x0d465c:0x13394f,(j+k)%3==0?0x53dbaf:0x289bbb,.19f);
                }
                // Fold a second tier over the roof. The outer fans break up the skyline.
                Vector3 crown=path[4];
                VeilLeaf(crown,up*(2.65f+.18f*Cos(seed))-dir*.17f,.79f,.47f,.32f,seed,
                    0x145a70,0x5eccac,.16f);
                VeilLeaf(crown,crown+dir*(.7f+.42f*Sin(seed))+t*.52f+up*(1.03f+.53f*Cos(seed)),.46f,.21f,-.17f,
                    seed+5,0x165570,0x8deab3,.21f);

                Vector3 rim=Profile(path,3.36f);
                VeilLeaf(rim,rim+dir*1.16f-t*.6f-up*(1.15f+.54f*Cos(seed)),.36f,.69f,.18f,
                    seed+3,0x105069,0x62dbbe,.22f);

                // Scent glands grow in hanging racemes on the outside of the cover.
                for(int j=0;j<2;j++)
                {
                    if((k+3*j)%4==0)continue;
                    Vector3 socket=Profile(path,1.28f+2.04f*j+.56f*Sin(seed+j));
                    var hook=socket+dir*(1.03f+.11f*Cos(seed))+t*(.28f*Sin(seed+j));
                    var drop=hook-up*(.57f+.17f*Sin(seed+2*j))+t*.13f;
                    Tag(Reef);
                    var stalk=new[]{At(socket,.043f),At(hook-dir*.31f+up*.17f,.035f),
                        At(hook,.028f),At(drop,.011f)};
                    Sweep(0x56b99a,1,6,0,.17f,stalk);
                    for(int b=0;b<4;b++)
                    {
                        float u=b/3f;
                        var bud=(Vector3)Profile(stalk,2+u)+t*((b%2==0?1:-1)*.042f);
                        float size=.108f-.053f*u;
                        Tag(Mucosa);
                        Lens(b==0?0xc9f59c:0x66f9da,bud,V(size,size*1.37f,size),.84f,7);
                    }
                    // Small drifting grains carry the scent away from each pod.
                    for(int n=0;n<5;n++)
                    {
                        Tag(Scent,Repeat(seed+j*.36f+n*.2f,1));
                        Lens(0xafffd4,drop,V(.018f,.024f,.018f),.88f,4);
                    }
                    VeilLeaf(hook,hook+t*(.42f+.22f*Sin(seed))+up*(.45f+.28f*Cos(seed))-dir*.14f,.209f,.09f,-.05f,seed,
                        0x208879,0xade998,.34f);
                }
            }
        }

        // Unit drop from the underside of the cup. Stretch only the stem, never the shelter.
        internal static Mesh VeilStem()
        {
            var m=new LegendSculpt();
            m.Tag(Reef,-2); // Holdfast stays pinned in the sway shader.
            m.Sweep(0x226068,1,12,0,.035f,P(0,.05f,0,.43f),P(0,-.19f,0,.31f),
                P(0,-.62f,0,.23f),P(0,-.89f,0,.32f),P(0,-1,0,.59f));
            for(int i=0;i<7;i++)
            {
                float a=i*2*PI/7;
                var d=LegendGrounds.Radial(a);
                var e=LegendGrounds.Radial(a+.82f);
                m.Sweep(i%2==0?0x35877b:0x277678,1,7,0,.065f,At(d*.44f,.115f),
                    At(e*.29f-Vector3.up*.28f,.084f),At(d*.235f-Vector3.up*.63f,.074f),
                    At(e*.36f-Vector3.up*.86f,.13f),At(e*(.86f+.29f*Sin(i*7))-Vector3.up,.035f));
            }
            return m.Finish("Veil kelp holdfast",.1f);
        }
    }
}

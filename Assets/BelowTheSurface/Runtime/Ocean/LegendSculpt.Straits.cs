using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    internal sealed partial class LegendSculpt
    {
        void Hydra()
        {
            Tag(Scale);
            Sweep(0x25474c,.66f,32,0,0,P(0,-5,-5,.1f),P(0,-3.5f,-4.68f,3.62f),
                P(0,-2.06f,-4,4.46f),P(0,-.91f,-4.15f,3.74f),P(0,-.26f,-4.16f,.29f));
            for(int k=0;k<12;k++)
            {
                float a=PI*2*k/12;
                var dir=LegendGrounds.Radial(a);
                var root=V(0,-2.8f,-4.52f);
                Strand(0x39675a,.45f,At(root+dir*2.7f,.74f),At(root+dir*4-Vector3.up,.48f),
                    At(root+dir*5.41f-Vector3.up*(1.86f+.43f*Sin(k)),.34f),At(root+dir*6.77f-Vector3.up*1.3f,0));
                Spine(0xa79a7b,At(root+dir*3.6f,.24f),At(root+dir*4.41f+Vector3.up*.56f,.11f),
                    At(root+dir*4.67f+Vector3.up*1.38f,0));
            }
            for(int i=0;i<6;i++)
            {
                float x=(i-2.5f)*2.54f+.34f*Sin(i*5),y=(i%2==0?.42f:3.36f)+1.07f*Cos(i*2.4f),z=-Abs(x)*.32f-.15f+.61f*Sin(i*4);
                Vector3 head=V(x,y,z);
                surface.x=i+1;
                int skin=i%2==0?0x467464:0x427370;
                Tag(Scale);
                var neck=new[]{P(.44f*x,-2.6f,-4.6f,1.24f),P(x*.71f,-.92f,-5.26f,1.11f),
                    P(x-.63f,y-.67f,-4.67f,.83f),P(x,y+.24f,z-1.1f,.86f),
                    At(head+V(0,.15f,-.14f),.752f),At(head+V(0,.13f,.18f),.08f)};
                Sweep(skin,.97f,24,0,0,neck);
                Jaws(Skull.Moray,head,.754f,2.12f,skin,0xb8a473,Cyan);
                foreach(int s in sides)
                {
                    Fin(skin,0xd3a767,head+V(.47f*s,.41f,.21f),head+V(s*1.3f,1.41f,-.73f),
                        head+V(1.11f*s,1.82f,-1.69f),V(0,-1.27f,-.46f),.152f,5);
                    for(int j=0;j<8;j++)
                    {
                        var q=Profile(neck,1+j*.32f);
                        Lens(0x8adabe,(Vector3)q+Vector3.right*(s*.99f*q.w),Vector3.one*.064f,.44f,8);
                    }
                }
            }
            surface=default;
        }

        void Charybdis()
        {
            // A living siphon. Rotating annular valves contract toward the
            // axis, with teeth and lip moving together at each depth.
            Tag(Mucosa);
            Patch(48,96,0x08081c,0x7e425b,(u,v)=>{
                var d=LegendGrounds.Radial(2*PI*v);
                float r=.16f+2.76f*u+.105f*Sin(v*PI*32+u*9)*u;
                return d*r+Vector3.up*(4.31f*u-3.63f);
            },0,true);
            for(int j=0;j<4;j++)
            {
                float r=2.81f-j*.61f;
                int n=34-j*5;
                Tag(Horn);
                for(int k=0;k<n;k++)
                {
                    float t=k*PI*2/n+j*.33f;
                    var d=LegendGrounds.Radial(t);
                    var p=d*r+Vector3.up*(.44f-.98f*j);
                    float l=.84f-.1f*j+.15f*Cos(k*2.4f);
                    Spine(k%4==0?0x8edbcd:0xd2c693,At(p,.14f),At(p+(Vector3.up*.59f-d*.3f)*l,.1f),
                        At(p+(Vector3.up*.69f-d*.83f)*l,0));
                }
                var loop=new Vector4[65];
                for(int i=0;i<=64;i++)
                {
                    float a=2*PI*i/64;
                    loop[i]=At(LegendGrounds.Radial(a)*r+Vector3.up*(.4f-.98f*j+.073f*Sin(12*a)),.24f-j*.033f);
                }
                Sweep(0x663650,1,16,0,0,loop);
            }
            Lens(0x050710,V(0,-3.39f,0),V(.57f,.22f,.57f),0,24);
            Tag(Sail);
            for(int j=0;j<10;j++)
            {
                float shift=j*PI/5;
                Patch(32,10,0x1a3455,0x439297,(u,v)=>{
                    float a=shift+u*3.78f+v*.58f;
                    return LegendGrounds.Radial(a)*(3.07f+Sin(u*PI)*(.54f+.16f*Sin(v*PI)))+
                        Vector3.up*(-3.35f+4.12f*u+.31f*Sin(v*PI)*u);
                });
                Strand(0x267688,0,At(LegendGrounds.Radial(shift)*3.27f,.56f),
                    At(LegendGrounds.Radial(shift+.47f)*3.88f+Vector3.up*.6f,.43f),
                    At(LegendGrounds.Radial(shift+1.07f)*4.48f+Vector3.up*.99f,.21f),
                    At(LegendGrounds.Radial(shift+1.71f)*4.61f+Vector3.up*1.86f,.002f));
                for(int i=0;i<7;i++)
                    Lens(Cyan,LegendGrounds.Radial(shift+.44f+.118f*i)*(3.88f+.083f*i)+Vector3.up*(1.01f+.038f*i),
                        Vector3.one*(.09f-.006f*i),.77f,8);
            }
        }

        void Monk()
        {
            const int shadow=0x0c1926;
            Tag(Hide);
            Sweep(shadow,.61f,40,0,0,P(0,-7.5f,-3,.1f),P(0,-4,-2.7f,3.74f),P(0,-1,-2.56f,2.77f),
                P(0,1.47f,-2.23f,4.04f),P(0,2.56f,-3.08f,3.25f),P(0,3.51f,-2.41f,1.68f),
                P(0,4.91f,-1.82f,1.89f),P(0,6.3f,-1.64f,1.84f),P(0,7.23f,-1.62f,1.23f),P(0,7.51f,-1.47f,.03f));
            surface.x=1;
            Jaws(Skull.Shade,V(0,4.24f,-1.34f),1.49f,1.86f,0x182936,shadow,0xabcdee);
            foreach(int s in sides)
            {
                surface.x=1;
                var socket=V(.73f*s,5.63f,.14f);
                Lens(0x030710,socket,V(.59f,.35f,.21f),0,26);
                Lens(0xc3f5ff,socket+V(0,0,.191f),V(.092f,.146f,.083f),.78f,20);
                Strand(shadow,0,P(s*.12f,5.71f,.12f,.12f),P(s*.64f,5.91f,.12f,.159f),
                    P(1.21f*s,5.98f,-.32f,.26f),P(1.53f*s,5.52f,-.97f,0));
                for(int i=0;i<4;i++)
                    Spine(0x6e99a9,At(socket+V((i-1.5f)*.12f,-.19f,.14f),.039f),
                        P(s*(.61f+.088f*i),5.03f,.38f,.028f),P(s*(.67f+.06f*i),4.42f+.13f*i,.49f,0));
                surface.x=0;
                Strand(shadow,0,P(2.25f*s,2.03f,-2,1.48f),P(4.36f*s,1.83f,-1.68f,1.38f),
                    P(5.96f*s,-.78f,-.67f,.71f),P(5.56f*s,-1.42f,1.05f,.92f),P(4.89f*s,-2.49f,2.48f,.54f));
                Fingers(V(4.89f*s,-2.49f,2.48f),s,0x172533,1.12f);
                for(int i=0;i<7;i++)
                {
                    float y=2.1f-i*.45f;
                    Strand(0x25384a,0,P(s*.12f,y-.4f,.08f-.22f*i,.024f),P(s*1.14f,y,.21f-i*.18f,.12f),
                        P(s*(3.63f-i*.13f),y-.35f,-1.21f,.084f),P(s*2.17f,y-1.66f,-2,0));
                }
            }
            for(int i=0;i<26;i++)
            {
                float a=i*PI/13;
                var d=LegendGrounds.Radial(a);
                Tag(Sail);
                Patch(23,7,0x162333,0x304352,(u,v)=>{
                    float l=7.63f+1.21f*Sin(a*5)+.62f*Sin(a*3);
                    var dir=LegendGrounds.Radial(a+(v-.5f)*.36f+.34f*u);
                    return V(0,1.56f-u*(l+.72f*Cos(v*PI)+v*.25f),-2.67f)+Vector3.Scale(dir,V(1,1,.67f))*
                        (3.09f-.85f*Sin(PI*u)+u*u*3.95f+.29f*Sin(PI*v+7*u));
                });
                Strand(0x223244,1.18f,At(d*2.44f+V(0,1,-2.71f),.28f),At(d*3.64f+V(0,-2,-2.71f),.21f),
                    At(d*6+V(0,-4,-3),.14f),At(d*7+V(0,-7-i%3,-5),0));
            }
        }
    }
}

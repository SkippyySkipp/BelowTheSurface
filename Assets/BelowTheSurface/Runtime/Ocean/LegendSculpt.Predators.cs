using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    internal sealed partial class LegendSculpt
    {
        // Longitudinal sections encode fore/aft station, centre height, beam and depth.
        void Hull(int back,int belly,params Vector4[] stations)
        {
            Tag(Hide);
            Patch(72,48,back,belly,(u,v)=>{
                var p=Profile(stations,u*(stations.Length-1));
                float a=2*PI*v;
                return V(Max(.001f,p.z)*Sin(a),p.y+Max(.001f,p.w)*Cos(a),p.x);
            },0,true,(u,v)=>SmoothStep(.03f,.97f,InverseLerp(-.28f,-.53f,
                Cos(v*2*PI)+.044f*Sin(32*u)+.023f*Sin(75*u))));
        }

        void Shark()
        {
            const int slate=0x486578,bone=0xd4d5c9;
            Hull(slate,bone,P(-16,.25f,.03f,.1f),P(-14.2f,.2f,.47f,.54f),P(-12.3f,.05f,.65f,.71f),
                P(-9,-.06f,1.48f,1.39f),P(-6.1f,-.1f,2.02f,2.15f),P(-4,.05f,2.1f,2.19f),
                P(-2.6f,.05f,2.02f,2.08f),P(-2.08f,.05f,2f,2.04f));
            Jaws(Skull.Lamnid,V(0,-.44f,-1.36f),1.92f,3.72f,slate,bone,0x423d39);
            Fin(slate,0x849da5,V(0,1.8f,-4.02f),V(0,4.1f,-5.32f),V(0,4.8f,-6.72f),V(0,-.57f,-3.65f),.15f);
            Fin(slate,0x7c8798,V(0,.81f,-10.7f),V(0,1.65f,-11.67f),V(0,1.72f,-12.38f),V(0,-.35f,-1.55f),.09f,5);
            foreach(int s in sides)
            {
                Fin(slate,0x8fa6aa,V(s*1.42f,-.64f,-3.27f),V(s*4.79f,-1.59f,-4.14f),V(s*6.3f,-1.9f,-7.29f),
                    V(-s*.3f,-.27f,-2.77f),.24f);
                Fin(0x6e8490,bone,V(s*.78f,-.76f,-8.52f),V(2.17f*s,-1.16f,-9.58f),V(s*2.32f,-1.46f,-10.77f),
                    V(0,-.32f,-1.8f),.11f,5);
                Fin(slate,0x9bb4bc,V(0,.1f,-13.7f),V(0,s*2.9f,-14.99f),
                    V(0,s*(s==1?5.1f:3.44f),s==1?-17.6f:-16.35f),V(0,0,-2.21f),.14f,12);
                for(int i=0;i<5;i++)
                {
                    float z=-1.98f-i*.346f,x=1.98f+.041f*i;
                    foreach(int k in sides)
                    {
                        float t=z+k*.041f;
                        Strand(k==1?0x19293a:0x6c8793,0,P(s*x*.82f,1.21f,t,0),P(s*x*.996f,.42f,t-.17f,.05f),
                            P(s*x,-.33f,t-.11f,.056f),P(s*x*.85f,-.96f,t+.06f,0));
                    }
                }
                for(int i=0;i<3;i++)
                    Spine(0xd4c3ac,P(1.5f*s,1.46f,-4.4f-i*.28f,0),P(1.96f*s,.94f,-4.89f-i*.28f,.034f),
                        P(2.13f*s,.07f,-5.81f-i*.24f,0));
            }
        }

        void Serpent()
        {
            const int jade=0x185957;
            Vector4[] path={P(0,0,-.8f,.12f),P(0,.29f,-2.12f,1.81f),P(0,.25f,-4,1.67f),
                P(3,1,-9,1.54f),P(3.81f,1.7f,-15,1.43f),P(-2,.19f,-20,1.23f),P(-10,-.42f,-18,1.03f),
                P(-12,.78f,-10,.91f),P(-8,1.3f,-5,.75f),P(-5.27f,1.57f,-8,.57f),P(-7,.47f,-11,.3f),P(-8,.3f,-14,.001f)};
            Tag(Scale);
            Sweep(jade,1,40,0,0,path);
            Jaws(Skull.Viper,V(0,-.21f,-1.67f),1.79f,3.67f,jade,0xc0a978,0xffaf36);
            foreach(int s in sides)
            {
                Tag(Horn);
                Strand(0xb89a5f,0,P(s*.76f,1.2f,-1.41f,.38f),P(s*1.45f,2.03f,-2.36f,.32f),P(s*1.82f,2.94f,-3.8f,.23f),P(s*2.1f,3.03f,-5.41f,0));
                for(int i=0;i<4;i++)
                    Strand(0x8f7b52,0,P(1.6f*s,.87f-i*.42f,-1.49f,.22f),P(2.12f*s,1.26f-i*.48f,-2.6f,.26f),P(2.97f*s,1.6f-i*.57f,-4.1f,0));
                Bind(V(0,-.21f,-1.67f),-13);
                Strand(0xd3ad62,.32f,P(s*.99f,.014f,1.15f,.103f),P(s*3.3f,-.5f,1.1f,.09f),
                    P(s*4.8f,-.86f,-1.65f,.046f),P(s*4.09f,.28f,-3.7f,0));
                joint=default;
            }
            for(int j=0;j<62;j++)
            {
                float t=1.46f+j*.148f;
                Vector4 q=Profile(path,t);
                float r=q.w;
                Vector3 p=q,dir=((Vector3)(Profile(path,t+.01f)-Profile(path,t-.01f))).normalized;
                var axis=Vector3.Cross(dir,Vector3.up).normalized;
                var up=Vector3.Cross(axis,dir).normalized;
                Tag(Scale);
                Patch(6,22,0x1c5654,j%6==0?0xd3a863:0x68ada1,(u,v)=>{
                    float a=(v-.5f)*4.95f;
                    return p+r*((up*Cos(a)+axis*Sin(a))*(1+.13f*Sin(u*PI*.8f))+
                        dir*(.76f*u+.11f*Sin(10*a)-.52f*Abs(Sin(a))));
                },0,false,(u,v)=>.11f+.72f*Pow(u,5));
                Spine(j%6==0?0xd3bc83:0x498a81,At(p+up*r*.89f,.29f*r),At(p+(up*1.38f+dir*.44f)*r,.21f*r),
                    At(p+(up*1.69f+dir*1.1f)*r,0));
                foreach(int s in sides)
                    Lens(0x79ecca,p+(axis*s*.98f+up*.5f)*r,Vector3.one*(r*.053f),.58f,8);
            }
        }

        void Leviathan()
        {
            const int carmine=0x39293d,plate=0x594052;
            Hull(carmine,0x804039,P(-24,.1f,.03f,.04f),P(-21,.28f,.78f,.69f),P(-17,.7f,1.38f,1.26f),
                P(-12,.25f,2.31f,2.24f),P(-8,.21f,3.34f,3.14f),P(-5,.03f,3.63f,3.56f),
                P(-2.8f,.04f,3.19f,3.22f),P(-1.91f,0,2.62f,2.69f),P(-1.62f,0,.72f,.74f));
            Jaws(Skull.Furnace,V(0,-.52f,-2.36f),2.87f,4.1f,carmine,0x734239,Fire);
            for(int j=0;j<17;j++)
            {
                float z=-3.27f-j*1.03f,r=3.51f-.032f*j-.0099f*j*j;
                Tag(Scale);
                Patch(9,32,0x341c2b,0x895755,(u,v)=>{
                    float a=(v-.5f)*4.8f;
                    float b=r*(.9f+.26f*u)+.22f*Cos(a*6)*u;
                    return V(Sin(a)*b,.26f+Cos(a)*b,z-1.48f*u-.61f*Cos(a*3)*u);
                });
                Spine(plate,P(0,r*.83f,z,.25f*r),P(0,r*1.33f,z-.94f,.14f*r),P(0,r*1.76f,z-2.64f,0));
                foreach(int s in sides)
                {
                    Sweep(Fire,1,8,0,.97f,P(.5f*r*s,r,z-.86f,0),P(r*s,r*.59f,z-1.43f,.116f),
                        P(1.15f*r*s,.18f,z-1.55f,.078f),P(.94f*r*s,-.51f*r,z-1.37f,0));
                    if(j%2==0)Spine(plate,P(s*r*.9f,.4f*r,z,.58f),P(s*r*1.34f,.8f*r,z-1.36f,.29f),P(s*r*1.56f,r,z-2.4f,0));
                }
            }
            foreach(int s in sides)
            {
                Tag(Horn);
                for(int j=0;j<3;j++)Strand(j==0?0xb49067:plate,0,P(s*(1.05f+j*.71f),1.63f,-1.84f,.6f),
                    P(s*(1.66f+j*.84f),2.91f,-3.51f,.51f),P(s*(2.13f+j*1.23f),4.66f-j*.85f,-5.94f,.29f),
                    P(s*(1.15f+j*2.16f),6.43f-j*1.82f,-7.26f,0));
                Fin(plate,0xd06e45,V(2.62f*s,-.85f,-4),V(7.67f*s,-2.52f,-5.6f),V(10.16f*s,-.6f,-13.5f),V(0,-.42f,-5),.74f,15);
                Fin(plate,0xc16b3a,V(1.31f*s,-1.26f,-12),V(4*s,-1.52f,-14),V(6.25f*s,-.85f,-18),V(0,0,-3.87f),.31f,9);
                Fin(plate,0xef8e54,V(0,.27f,-20),V(4.63f*s,-.16f,-20.9f),V(7.7f*s,1,-26),V(0,.1f,-3.95f),.41f,12);
            }
        }
    }
}

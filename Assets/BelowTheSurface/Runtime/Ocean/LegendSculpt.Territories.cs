using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    internal sealed partial class LegendSculpt
    {
        internal const int Cliff=10, Crest=11, Forms=Crest+7;
        internal static Mesh Habitat(int id)
        {
            var m=new LegendSculpt();
            m.Tag(Reef);
            if(id==Cliff)
            {
                // A separate skirt reaches the actual floor, keeping all crown
                // decoration in metre space even across kilometre-deep shelves.
                m.Patch(36,32,0x19293c,0x445469,(u,v)=>{
                    float a=v*PI*2;
                    var d=LegendGrounds.Radial(a);
                    float strata=.045f*Sin(13*u+a*2)+.018f*Sin(37*u+Sin(a*7));
                    float ledge=.057f*Cos(3*a-12*u)+.085f*Sin(3*a+u*1.44f);
                    return d*(.94f+strata+.08f*Sin(5*a+u*3)+.08f*Cos(9*a-u)+ledge+.21f*Pow(1-u,2)-
                        .46f*SmoothStep(0,1,InverseLerp(.96f,1,u)))+
                        Vector3.up*(u-1);
                },0,true);
            }
            else m.Crown((Legend)(id-Crest));
            return m.Finish(id==Cliff?"Talus":LegendHunt.All[id-Crest].Territory,1.5f);
        }

        void Crown(Legend kind)
        {
            if(kind==Legend.Monk)
            {
                // Unanchored rafts, with rootlets trailing into the light.
                for(int i=0;i<12;i++)
                {
                    Vector3 p=LegendGrounds.Radial(i*2.4f)*(1.3f+.12f*i);
                    var d=LegendGrounds.Radial(i*3.47f);
                    KelpBlade(p,d,.93f,0x443529,0xab813b);
                    float len=5+4*Cos(i*8.5f);
                    Strand(0x423a32,0,At(p,.075f),At(p+V(.45f,-len*.48f,.54f),.038f),
                        At(p+V(1.1f,-len,.3f),.004f));
                    for(int j=0;j<4;j++)
                    {
                        Vector3 q=p+V(.25f*j,-len*j*.24f,.38f);
                        KelpBlade(q,d,.6f+.18f*j,0x634429,0x938343);
                        Lens(0xcdb376,q,V(.092f,.143f,.091f),.18f,8);
                    }
                }
                for(int i=0;i<3;i++)Nettle(V(-1.4f+i*1.66f,-4.83f-2.56f*i,.77f*i),.41f+.092f*i);
                return;
            }
            int rock=kind switch {Legend.Megalodon=>0x58655b, Legend.Kraken=>0x684457,
                Legend.Leviathan=>0x372534,Legend.Dreamer=>0x30284a,_=>0x35455a};
            int edge=kind switch {Legend.Megalodon=>0x859450, Legend.Kraken=>0xac776c,
                Legend.Leviathan=>0x905939, Legend.Dreamer=>0x5d5775,_=>0x588086};
            Patch(16,36,rock,edge,(u,v)=>{
                float a=PI*2*v;
                var d=LegendGrounds.Radial(a);
                return d*(3.13f*(1+.085f*Sin(5*a)+.059f*Sin(11*a+1.4f*u)+.019f*Cos(46*u+Sin(3*a)))*
                    (1-SmoothStep(0,1,InverseLerp(.88f,1,u))))+Vector3.up*(-3.1f+3.27f*u+.22f*Sin(a*3)*(1-u));
            },0,true);
            // Irregular aprons beneath the lip and eroded ledges stop the
            // interface with the rock shaft reading as a horizontal seam.
            for(int i=0;i<13;i++)
            {
                var dir=LegendGrounds.Radial(i*2.4f);
                var right=Vector3.Cross(dir,Vector3.up);
                float breadth=.64f+.23f*Sin(i*4.3f);
                var basePoint=dir*(2.59f+.19f*Sin(6.81f*i));
                float h=.39f+.62f*Sin(i*1.72f);
                if(kind==Legend.Twins || kind==Legend.Midgard)h+=.76f;
                Sweep(i%3==0?edge:rock,.84f,11,0,0,At(basePoint*.69f-Vector3.up*(4.56f+Sin(i)),breadth*.52f),
                    At(basePoint+right*.47f-Vector3.up*2.7f,breadth*1.24f),
                    At(basePoint-Vector3.up*.8f,breadth),At(basePoint+Vector3.up*h,breadth*.79f),
                    At(basePoint+Vector3.up*(h+.29f)-right*.29f,.01f));
                if(i%2==0 && kind!=Legend.Twins)
                {
                    var q=basePoint+dir*(breadth*.74f)-Vector3.up*.8f;
                    for(int k=0;k<3;k++)
                    {
                        var at=q+Vector3.up*(.14f*k-.82f)+dir*.22f+right*(.24f*k-.31f);
                        Lens(k==1?edge:0xa57669,at,V(.48f,.079f,.44f),0,12);
                    }
                }
            }
            for(int j=0;j<11;j++)
            {
                var dir=LegendGrounds.Radial(j*2.4f);
                Vector3 p=dir*(.32f+.215f*j)-Vector3.up*(.042f+.13f*j/10f);
                float scale=.72f+.22f*Sin(j*51);
                Tag(Reef);
                Lens(rock,p-Vector3.up*.19f,V(1.21f,.73f,1.25f)*scale,0,14);
                switch(kind)
                {
                    case Legend.Megalodon:
                        if(j<6)
                        {
                            var tip=p+Vector3.up*(3.47f+1.5f*Sin(j*17f));
                            Strand(0x47592a,0,At(p,.073f),At(tip,.034f));
                            for(int k=0;k<8;k++)
                            {
                                var basePoint=Vector3.Lerp(p,tip,k/8f);
                                KelpBlade(basePoint,LegendGrounds.Radial(k*2.4f+j),.88f+.37f*Cos(k*j),0x32533c,0xbaad48);
                                Lens(0x998838,basePoint,V(.06f,.11f,.064f),0,8);
                            }
                        }
                        else FanCoral(p,dir,scale*.57f,0xe67049);
                        break;
                    case Legend.Kraken:
                        if(j%3!=0)FanCoral(p,dir,scale*1.56f,0xf37f6c);
                        else Vase(p,scale,0xffb969);
                        break;
                    case Legend.Twins:
                        if(j%2==0)Basalt(p,scale*1.49f,rock,0x758f91);
                        else FanCoral(p,dir,scale,0xdda44a);
                        break;
                    case Legend.Midgard:
                        if(j<4)Basalt(p,scale*2.31f,0x2d5654,0x498c74);
                        else
                        {
                            Strand(0x37706a,0,At(p,.258f),At(p+dir*.42f+Vector3.up*.41f,.18f),
                                At(p+dir*.54f+Vector3.up*.73f,.14f));
                            for(int k=0;k<4;k++)
                            {
                                int n=k;
                                var q=p+dir*(.19f*n)+Vector3.up*(.09f+.22f*n);
                                Patch(5,26,0x326461,n%2==0?0xb4ca86:0x4aaba2,(u,v)=>{
                                    float a=v*PI*2;
                                    return q+LegendGrounds.Radial(a)*(.89f+.064f*Sin(9*a)+.075f*Cos(a*3+n))*u*scale+
                                        Vector3.up*(.069f*Cos(a*3)*u+.085f*u*u);
                                },.1f,true,(u,v)=>u*u);
                            }
                        }
                        break;
                    case Legend.Leviathan:
                        if(j<5)Smoker(p,scale*(j==0?2.4f:1.07f));
                        else for(int k=0;k<7;k++)
                        {
                            Vector3 q=p+LegendGrounds.Radial(2.4f*k)*.25f;
                            var point=q+Vector3.up*(.54f+.23f*Sin(k*4.47f));
                            Strand(0xeee5cd,0,At(q,.042f),At(point,.039f));
                            Lens(0xe24220,point,V(.062f,.15f,.061f),.29f,8);
                        }
                        break;
                    case Legend.Dreamer:
                        if(j%3==0)FanCoral(p,dir,scale*1.97f,0xb886d5);
                        else Vase(p,scale*1.32f,0xcacbec);
                        break;
                }
            }
        }

        void FanCoral(Vector3 p,Vector3 dir,float s,int color)
        {
            Tag(Reef);
            var x=Vector3.Cross(dir,Vector3.up);
            Vector3 Branch(float u,float v)=>p+s*(x*(u*v*1.35f)+Vector3.up*(v*(2.28f-u*u*.78f))
                +dir*(.13f*Sin(u*8+v*4)+v*v*.39f));
            for(int k=-4;k<=4;k++)
            {
                float u=k*.25f;
                Sweep(color,1,7,0,.09f,At(p,s*.085f),At(Branch(u,.55f),s*.039f),At(Branch(u,1),s*.012f));
                for(int j=2;j<6;j++)
                {
                    var end=Branch(u+(j%2==0?.15f:-.18f),j*.16f+.19f);
                    Sweep(color,1,6,0,.13f,At(Branch(u,j*.16f),.031f*s),At(end,.006f));
                }
            }
        }
        void Basalt(Vector3 p,float s,int rock,int rim)
        {
            Tag(Reef);
            Sweep(rock,1,7,0,0,At(p-Vector3.up*.51f,.58f),At(p+Vector3.up*s,.48f),
                At(p+Vector3.up*s*1.49f,.48f),At(p+Vector3.up*s*1.52f,.38f));
            Lens(rim,p+Vector3.up*(s*1.5f),V(.46f,.074f,.47f),0,10);
        }
        void Vase(Vector3 p,float s,int tint)
        {
            Tag(Reef);
            for(int i=0;i<2;i++)
            {
                float h=(i==1?1.61f:2.31f)*s;
                Patch(17,16,0x456478,tint,(u,v)=>{
                    float a=v*PI*2;
                    float r=.094f+.21f*Sin(2.47f*u)+.12f*Pow(u,7)+.027f*Sin(11*a+7*u);
                    return p+V(.36f*i+.29f*u*(2*i-1),u*h+.082f*Sin(a*3)*u*u,.14f*Sin(3*u))+
                        LegendGrounds.Radial(a)*r*s;
                },.18f,true);
            }
        }
        void Smoker(Vector3 p,float s)
        {
            Tag(Reef);
            Patch(25,19,0x36222a,0xb86b36,(u,v)=>{
                float a=v*PI*2;
                return p+s*(LegendGrounds.Radial(a)*(.64f-.39f*u+.079f*Sin(9*a+4*u)+.041f*Sin(u*21+2*Sin(3*a)))+
                    V(.19f*Sin(u*6),u*2.44f+.04f*Sin(a*5),0));
            },0,true);
            Lens(Fire,p+V(-.04f,2.35f,0)*s,V(.2f,.09f,.21f)*s,.91f,14);
            if(s>1.4f)
            {
                Tag(Plume);
                Patch(25,16,0x433039,0x292c3a,(u,v)=>{
                    var d=LegendGrounds.Radial(v*2*PI);
                    return p+s*(V(-.04f+u*u*1.34f,2.4f+u*4.22f,.21f*Sin(u*6))+
                        d*(.09f+.65f*u+.074f*Sin(u*23+v*PI*6)));
                },0,true);
                Tag(Reef);
            }
            for(int j=0;j<4;j++)
            {
                Vector3 d=LegendGrounds.Radial(j*PI*.5f);
                Sweep(0xff7535,1,6,0,.66f,At(p+d*.6f*s,.024f),At(p+(d*.6f+Vector3.up*.94f)*s,.037f),
                    At(p+(d*.41f+Vector3.up*1.49f)*s,0));
            }
        }
        void Nettle(Vector3 p,float r)
        {
            Tag(Sail);
            Patch(12,24,0x969ac3,0xbef7ff,(u,v)=>{
                float a=2*PI*v;
                return p+r*(LegendGrounds.Radial(a)*Sin(1.67f*u)+Vector3.up*(Cos(1.67f*u)+.083f*Sin(9*a)*u));
            },.41f,true);
            for(int k=0;k<10;k++)
            {
                var d=LegendGrounds.Radial(PI*.2f*k)*r;
                Sweep(0x96cedd,1,6,.29f,.23f,At(p+d*.93f,.026f),At(p+d*.64f-Vector3.up*r*2,.023f),
                    At(p+d-Vector3.up*r*(3+Sin(k*7)),.003f));
            }
        }
    }
}

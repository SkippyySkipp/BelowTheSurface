using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace BelowTheSurface.Ocean
{
    internal sealed partial class AbyssFigure
    {
        // Model space faces the observer. Each profile uses a different anatomical focal point.
        void Brood(int seed)
        {
            Color glow=Color.Lerp(frost,flame,(seed/10)*.25f);
            void Pupil(Vector3 p,float r)
            {
                Oval(p,one*r,night,14);
                Oval(p+forward*r*.69f,new(r*.68f,r*.77f,r*.33f),glow,14);
                Oval(p+forward*r,new(r*.17f,r*.63f,r*.12f),night);
            }
            void Lash(Vector3 p,Vector3 reach,float width,int count=9)
            {
                Vector3 last=p;
                float angle=R(0,6);
                for(int i=1;i<=count;i++)
                {
                    float f=i/(float)count;
                    var q=p+reach*f+Rad(angle+f*5)*(.37f*f)-forward*(.48f*Sin(PI*f));
                    Rod(last,q,width*(1-f+1f/count),width*(1-f),i==count?bone:hide,9,.24f*(f-1f/count),.24f*f);
                    last=q;
                }
            }
            void Jaws(Vector3 p,float r,int n)
            {
                Oval(p,new(r,r,.31f*r),night,24);
                for(int i=0;i<n;i++)
                {
                    var dir=Rad(PI*2*i/n);
                    var basePoint=p+dir*r;
                    Rod(basePoint,basePoint-dir*(r*.28f),r*.17f,r*.065f,rust);
                    Rod(basePoint-dir*(r*.18f),basePoint-dir*(r*R(.41f,.73f))+forward*.27f,r*.074f,0,bone);
                }
            }
            switch(seed%10)
            {
                case 0: // A mask borne by the trailing filaments of a siphonophore
                    Oval(zero,new(1,1.6f,.67f),shale,24);
                    for(int i=-4;i<=4;i++)Lash(new(.185f*i,-.8f,0),new(.17f*i,R(-3,-1.6f),-1),.14f);
                    for(int s=-1;s<=1;s+=2)Pupil(new(s*.39f,.39f,.51f),.32f);
                    Jaws(new(0,-.51f,.66f),.42f,15);break;
                case 1: // Broken nautilus
                    for(int j=0;j<44;j++)
                    {
                        float f=j/44f;
                        var p=Rad(10*f)*(.1f+1.75f*f);
                        Oval(p,one*(.17f+.51f*f),j%4==0?bone:shale,10);
                        if(j>30)Lash(p,Rad(10*f)*1.28f,.15f);
                    }
                    Pupil(forward*.34f,.52f);break;
                case 2: // Fan of open palms
                    for(int i=-3;i<=3;i++)
                    {
                        var dir=Rad(PI*.5f+i*.48f);
                        var p=dir*1.81f;
                        Rod(down*.7f,p,.24f,.09f,hide,12);
                        Oval(p,new(.28f,.32f,.15f),shale);
                        for(int j=-2;j<=2;j++)Lash(p,Quaternion.Euler(0,0,17*j)*dir*R(.65f,1.22f),.062f,5);
                        Pupil(p+forward*.13f,.136f);
                    }
                    Jaws(down*.7f,.53f,19);break;
                case 3: // Saw-toothed siphon
                    for(int i=0;i<19;i++)
                    {
                        float r=1.29f-i*.05f;
                        var p=back*(i*.21f)+right*(.92f*Sin(i*.31f));
                        Oval(p,new(r,r,.39f),i%3==0?shale:hide,16);
                        if(i%2==0)Pupil(p+up*r,.13f);
                    }
                    Jaws(forward*.4f,1.17f,29);break;
                case 4: // Spinal harp
                    for(int j=0;j<13;j++)
                    {
                        var p=new Vector3(0,1.76f-.28f*j,.28f*Cos(j*.4f));
                        Oval(p,new(.24f,.19f,.2f),shale);
                        for(int s=-1;s<=1;s+=2)
                        {
                            var q=p+new Vector3(s*(.43f+1.49f*Sin(j*PI/13)),.36f,0);
                            Rod(p,q,.097f,.05f,bone);Rod(q,q+down*.68f+forward*.46f,.05f,0,bone);
                            if(j%3==1)Pupil(q,.118f);
                        }
                    }
                    break;
                case 5: // Bell with an inverted crown
                    Oval(up*.62f,new(1.75f,.8f,.91f),shale,26);
                    for(int j=-6;j<=6;j++)
                    {
                        float x=.25f*j;
                        var p=new Vector3(x,.36f,.78f-.16f*x*x);
                        Lash(p,new(x*.47f,-3.22f+Abs(x),.5f),.102f);
                        Pupil(p,.12f);
                    }
                    break;
                case 6: // Blind hammerhead
                    Oval(zero,new(2.67f,.49f,.82f),hide,24);
                    for(int s=-1;s<=1;s+=2)
                    {
                        Oval(right*(2.4f*s),new(.48f,.81f,.78f),shale,16);
                        Jaws(right*(2.4f*s)+forward*.69f,.4f,15);
                        for(int k=0;k<5;k++)Lash(new(s*(1.9f-k*.26f),0,0),new(s*1.1f,2-k,-1),.09f);
                    }
                    Pupil(forward*.64f,.29f);break;
                case 7: // Anemone
                    for(int i=0;i<21;i++)
                    {
                        var dir=Rad(2*PI*i/21);
                        Lash(dir*.85f,dir*R(1.2f,2.48f),.159f);
                        Pupil(dir*1.23f+forward*.17f,.104f);
                    }
                    Jaws(zero,1.03f,24);break;
                case 8: // Needle crab
                    Oval(zero,new(.89f,.64f,.45f),shale,22);
                    for(int s=-1;s<=1;s+=2)
                    for(int i=0;i<5;i++)
                    {
                        var p=new Vector3(s*.53f,.42f-i*.18f,.26f);
                        var q=new Vector3(s*(1.52f+.24f*i),2-i*.73f,-.73f);
                        Rod(p,q,.15f,.085f,hide);Oval(q,one*.125f,shale);
                        Rod(q,q+new Vector3(.42f*s,-1.5f,1.7f),.089f,0,bone);
                        Pupil(p,.103f);
                    }
                    Jaws(forward*.45f,.31f,13);break;
                default: // Hooded shoal, an eye at the end of each stalk
                    for(int j=0;j<14;j++)
                    {
                        var p=Rad(2.4f*j)*Sqrt(j)*.59f+forward*R(-.82f,.81f);
                        Lash(p,down*R(1.6f,3.1f)+back,.11f);
                        Oval(p,new(.29f,.42f,.24f),hide,14);
                        Pupil(p+forward*.17f,.185f);
                    }
                    break;
            }
        }
    }
}

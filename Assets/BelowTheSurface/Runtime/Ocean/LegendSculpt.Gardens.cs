using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    internal sealed partial class LegendSculpt
    {
        // Alternating strap blades, floats and a forked root mass leave the
        // middle of the grove open to the diver.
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
        void Refuge()
        {
            for(int k=0;k<13;k++)
            {
                float a=k*PI*2/13;
                var dir=LegendGrounds.Radial(a);
                var t=LegendGrounds.Radial(a+PI*.5f);
                var foot=dir*2.17f-Vector3.up*2.77f;
                var path=new[]{At(foot,.086f),At(dir*2.49f-t*.21f-Vector3.up*1.55f,.065f),
                    At(dir*2.46f+t*.17f,.066f),At(dir*2.21f-t*.16f+Vector3.up*1.14f,.042f),
                    At(dir*2.37f+t*.33f+Vector3.up*(1.81f+.61f*Sin(13.8f*k)),.012f)};
                Strand(0x197c79,0,path);
                for(int i=0;i<7;i++)
                {
                    Vector3 p=Profile(path,.61f+i*.46f);
                    float sign=i%2==0?1:-1;
                    KelpBlade(p,(t*sign+dir*.63f).normalized,1.13f+.64f*Cos(i*1.67f+k),
                        i%2==0?0x0e4a60:0x164258,i%3==0?0x3adac1:0x1a8293);
                    if(i%3==0)Lens(Cyan,p+V(0,.05f,0),V(.086f,.142f,.086f),.76f,8);
                }
                Tag(Reef);
                Spine(0x244754,At(foot,.17f),At(dir*1.24f-Vector3.up*2.33f,.15f),P(0,-2.51f,0,.04f));
                Spine(0x163242,At(foot,.13f),At(dir*1.85f-Vector3.up*3.28f,.068f),
                    At(dir*1.67f+t*.32f-Vector3.up*(3.66f+.91f*Sin(k*4)),.002f));
            }
        }
    }
}

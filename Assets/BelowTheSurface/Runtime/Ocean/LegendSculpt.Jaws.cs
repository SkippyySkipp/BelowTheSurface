using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    internal sealed partial class LegendSculpt
    {
        enum Skull { Lamnid, Moray, Viper, Furnace, Shade }
        // Articulate the palate, mandible and branchial folds about the actual
        // joint behind the eye. Local dimensions are half-width and jaw length.
        void Jaws(Skull kind,Vector3 hinge,float w,float length,int skin,int belly,int iris)
        {
            bool shark=kind==Skull.Lamnid, moray=kind==Skull.Moray, snake=kind==Skull.Viper;
            bool shade=kind==Skull.Shade, fire=kind==Skull.Furnace;
            int sections=moray?18:32,columns=moray?16:30;
            float maxOpen=shark?43:moray?54:shade?38:snake?61:47;
            float lift=shark?10:shade?1:13;
            int count=shark?12:shade?9:moray?7:fire?14:11;
            float JawWidth(float u)
            {
                float a=shark?.35f:snake?.17f:moray?.28f:shade?.07f:.16f;
                return w*(1-a*u)*Pow(Max(.00001f,1-u*u),shark?.54f:.31f);
            }
            float Lip(float u)=>w*(.03f+.088f*Sin(u*PI*1.38f)-(shark?.09f:0)*u);
            Vector3 Margin(float u,int side,int half,float inset=1)
                =>hinge+V(JawWidth(u)*side*inset,Lip(u)+half*w*.014f*u,length*u);
            foreach(int half in sides)
            {
                bool top=half>0;
                Bind(hinge,top?-lift:maxOpen);
                float thickness=top?(moray?1.1f:shark?1.24f:shade?1.85f:1.03f):(shade?.69f:shark?.77f:.59f);
                float over=top && shark?.43f:top && snake?.084f:0;
                Tag(snake||fire?Scale:Hide);
                Vector3 Shell(float t,float v)
                {
                    float u=Sin(t*1.567f),a=(v-.5f)*PI;
                    float crown=Cos(a);
                    float h=Pow(Max(.001f,1-u*u),.39f)*thickness;
                    float dome=shark?(top?1-.56f*u:1-.68f*u):1-.16f*u;
                    return hinge+V(JawWidth(u)*Sin(a)*(1+.025f*Sin(t*PI*4)*crown),
                        Lip(u)+w*half*(.014f*u+crown*(h*dome+.012f)),
                        length*(u+over*Pow(u,3)*crown*Pow(Max(.001f,1-u),.22f))-(shark?0:w*.21f*Pow(1-u,3)));
                }
                if(shark)
                {
                    // Join the last trunk section to the jaw root. Opposing
                    // rings share their perimeter even at maximum extension.
                    int start=vertices.Count;
                    float angle=joint.w;
                    Patch(10,columns,skin,belly,(u,v)=>{
                        float a=(v-.5f)*PI;
                        var rear=V(2*Sin(a),.05f+half*2.04f*Cos(a),-2.08f);
                        return Vector3.Lerp(rear,Shell(0,v),u)+V(.026f*Sin(a),0,0)*Sin(u*PI);
                    },0,false,(u,v)=>Lerp(SmoothStep(.03f,.97f,InverseLerp(-.28f,-.53f,half*Cos((v-.5f)*PI))),
                        top?.22f*Pow(Abs(2*v-1),8):1-.15f*Pow(Abs(2*v-1),6),u));
                    for(int n=start;n<vertices.Count;n++)
                        joints[n]=At(hinge,angle*((n-start)/(columns+1))*.1f);
                }
                Patch(sections,columns,top?skin:belly,top?belly:skin,Shell,0,false,
                    (t,v)=>top ? .22f*Pow(Abs(2*v-1),8) : .15f*Pow(Abs(2*v-1),6));
                Tag(Mucosa);
                Patch(sections,columns,0x0d0813,0x822c3a,(t,v)=>{
                    float u=Sin(t*1.567f),x=v*2-1;
                    float ridges=.021f*Sin(44*u+2*Abs(x));
                    return hinge+V(x*JawWidth(u),Lip(u)+w*half*(.014f*u+
                        (.13f+ridges)*(1-x*x)*(1-u*u)),length*u);
                },0,false,(u,v)=>.1f+.64f*u+.25f*Pow(Abs(2*v-1),6));
                foreach(int side in sides)
                {
                    var gums=new Vector4[19];
                    for(int j=0;j<19;j++)
                    {
                        float t=Sin(j*1.569f/18);
                        gums[j]=At(Margin(t,side,half,.964f),w*(.009f+.031f*Sin(PI*t)));
                    }
                    Sweep(shade?0x28132c:0x622c39,1,9,0,0,gums);
                    Tag(Enamel);
                    for(int k=0;k<count;k++)
                    {
                        float t=Sin(.29f+1.262f*(k+(top?.58f:.1f))/count);
                        float r=w*(shark?.078f:.056f)*(1-.24f*t);
                        bool fang=top && ((snake && k==count-4) || (fire && k==count-5) || (moray && k==count-2));
                        float h=w*(.093f+.11f*t+.05f*Cos(4.8f*k+side))*(top?1:.81f);
                        if(fang){h*=snake?3.62f:2.38f;r*=1.6f;}
                        Vector3 root=Margin(t,side,half,top?.89f:.73f)-Vector3.forward*(top?.025f:.071f)*w;
                        Vector3 hook=V(-side*h*.23f,-half*h,-h*(fang?.3f:.22f));
                        Tag(fang?Fang:Enamel,root.z);
                        surface.w=root.y;
                        Sweep(k%4==0?0xddcba4:0xf4e6c9,shark?.47f:.78f,8,0,0,At(root+Vector3.up*(half*r*.32f),r),
                            At(root+hook*.42f+Vector3.forward*.102f*h,r*.66f),At(root+hook,0));
                        surface.z=surface.w=0;
                    }
                    Tag(Mucosa);
                }
                if(top && !shade)
                {
                    float u=shark?.44f:moray?.49f:.33f;
                    foreach(int s in sides)
                    {
                        float x=JawWidth(u)*s;
                        var eye=hinge+V(x*(shark?.917f:.932f),w*(shark?.41f:.47f),length*u);
                        float r=w*(shark?.111f:moray?.144f:.157f);
                        Eye(eye,r,iris,s,shark?.43f:.14f);
                        // Raised orbital rim grows into the cheek and temple.
                        Patch(16,9,skin,skin,(t,v)=>{
                            float a=.11f+t*2.92f;
                            float arch=Sin(a);
                            float forward=1.42f*Cos(a)-.53f*t;
                            return eye+r*V(s*(.96f*arch-.41f*Cos(a)-.48f-1.14f*v*v),
                                (shark?.64f:.82f)*arch+.39f*t-.32f*Cos(a)+.86f*v,forward-.67f*v);
                        });
                        var nostril=Shell(.735f,s==1?.77f:.23f);
                        Lens(Ink,nostril,V(.061f,.041f,.058f)*w,0,12);
                        if(moray)Strand(skin,0,At(nostril,w*.054f),At(nostril+V(s*.085f,.17f,.2f)*w,w*.03f));
                    }
                }
                if(!top)
                {
                    Tag(Mucosa);
                    Lens(shade?0x221629:0x6d2434,hinge+V(0,-.096f*w,.425f*length),V(.41f*w,.162f*w,.33f*length),0,24);
                }
            }
            // Lateral folds seal the hinge while the two halves separate.
            foreach(int s in sides)
            {
                Bind(hinge,0);
                int start=vertices.Count;
                Patch(14,10,0x241928,0x973e46,(t,v)=>{
                    float u=.012f+t*(.32f-.107f*Sin(v*PI));
                    return Margin(u,s,0,.92f-.15f*Sin(v*PI))+Vector3.up*(w*.017f*(1-2*v));
                });
                for(int n=start;n<vertices.Count;n++)
                    joints[n]=At(hinge,Deg2Rad*Lerp(-lift,maxOpen,((n-start)%11)/10f));
            }
            joint=default;
            Tag(Mucosa,moray?1:0);
            Lens(0x100915,hinge+V(0,0,.06f*length),V(w*.85f,w*.5f,.18f*length),0,20);
            if(moray||fire)
            {
                Lens(fire?Fire:0x682136,hinge+V(0,0,.2f*length),V(.49f*w,.34f*w,.13f*length),fire?.86f:0,18);
                for(int i=0;i<14;i++)
                {
                    float a=i*PI/7;
                    var o=V(Cos(a)*.48f*w,Sin(a)*.34f*w,0);
                    Spine(fire?0xf4a969:Pearl,At(hinge+o+Vector3.forward*length*.27f,w*.052f),
                        At(hinge+o*.55f+Vector3.forward*length*.38f,0));
                }
            }
            Tag(Hide);
        }

        void Beak(Vector3 root,float size)
        {
            Tag(Mucosa);
            Lens(0x1a101e,root-Vector3.forward*(size*.24f),V(1.15f,1.26f,.47f)*size,0,32);
            for(int k=0;k<21;k++)
            {
                float a=k*PI*2/21;
                Vector3 offset=V(Cos(a),Sin(a)*1.1f,0)*size;
                Strand(0x732538,0,At(root+offset*1.06f-Vector3.forward*.14f*size,.12f*size),
                    At(root+offset*.82f+Vector3.forward*.25f*size,.093f*size),At(root+offset*.7f,.052f*size));
            }
            Tag(Horn);
            foreach(int s in sides)
            {
                Bind(root,s>0?-22:36);
                float h=s>0?1:1.19f;
                // Thick keratin shell. Both cutting edges meet at rest and
                // the larger lower hook wraps around the tip of the upper.
                Vector3 Hook(float u,float v)
                {
                    float a=2*PI*v;
                    float side=Pow(1-u,.66f);
                    float ridge=Cos(a);
                    float height=.45f-.112f*u-.56f*Pow(u,4);
                    float depth=side*(.436f+.064f*Sin(PI*u));
                    return root+size*V(.77f*side*Sin(a)*h,
                        s*(height+ridge*depth),.03f+h*(u*1.33f+.088f*ridge*side));
                }
                Patch(32,32,0x160f21,0xac623f,Hook,0,true,(u,v)=>
                    .19f+.36f*Pow(Abs(Cos(v*2*PI)),7)+.39f*Pow(u,4)+.063f*Sin(u*43));
                foreach(int k in sides)
                {
                    var rail=new Vector4[15];
                    for(int i=0;i<15;i++)rail[i]=At(Hook(i/14f,.5f+k*.075f),size*(.044f-.043f*i/14f));
                    Sweep(0xd99862,.58f,9,0,0,rail);
                }
            }
            joint=default;
            Tag(Hide);
        }
    }
}

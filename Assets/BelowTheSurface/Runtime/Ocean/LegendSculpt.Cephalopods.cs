using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    internal sealed partial class LegendSculpt
    {
        void Arm(Vector4[] points,int pigmentA,int pigmentB,int cups,float spread)
        {
            Tag(Hide);
            int last=points.Length-1;
            // Consistent inward orientation for the two rows of muscular cups.
            void Section(float t,out Vector3 p,out Vector3 a,out Vector3 b,out float r)
            {
                Vector4 q=Profile(points,t);
                p=q;
                r=Max(.002f,q.w);
                Vector3 along=((Vector3)(Profile(points,t+.015f)-Profile(points,t-.015f))).normalized;
                var outward=V(p.x,p.y,0).normalized;
                a=Vector3.ProjectOnPlane((Vector3.forward*.92f-outward*.38f),along).normalized;
                b=Vector3.Cross(a,along).normalized;
            }
            Patch(48,18,pigmentA,pigmentB,(u,v)=>{
                Section(u*last,out var p,out var a,out var b,out float r);
                float t=(v-.5f)*PI*2;
                return p+(a*Cos(t)+b*Sin(t))*r*(1+.042f*Sin(t*6+2*u));
            },0,true,(u,v)=>SmoothStep(0,1,InverseLerp(.29f,.084f,Abs(v-.5f))));
            for(int k=0;k<cups;k++)
            {
                float t=Lerp(.148f,.86f,k/(float)cups)*last;
                Section(t,out var p,out var a,out var b,out float r);
                var along=Vector3.Cross(b,a).normalized;
                foreach(int s in sides)
                {
                    var normal=(a+b*(s*.42f)).normalized;
                    var side=Vector3.Cross(along,normal);
                    Patch(5,10,0x381d32,pigmentB,(u,v)=>{
                        float d=2*PI*v;
                        var radial=along*Cos(d)+side*Sin(d);
                        return p+r*(normal*(1.024f+.21f*Sin(u*PI)-.13f*Pow(u,5))+radial*(.025f+u*spread));
                    },0,true,(u,v)=>SmoothStep(0,1,u*1.62f));
                }
            }
        }

        void Kraken()
        {
            const int wine=0x853344,coral=0xcf765e;
            Hull(wine,0xca7359,P(-13,3.5f,.08f,.12f),P(-11,3.04f,1.28f,1.41f),P(-7,2.39f,2.73f,2.87f),
                P(-4.6f,1.67f,3.02f,3.16f),P(-3.4f,1.37f,2.5f,2.44f),P(-2,.89f,2.65f,2.52f),
                P(-.94f,.5f,2.27f,2.11f),P(-.19f,0,1.91f,1.75f),P(.04f,0,.17f,.19f));
            foreach(int s in sides)
            {
                Fin(0x692e43,0xeb805a,V(1.34f*s,2.1f,-7.13f),V(6.78f*s,2.33f,-10.88f),V(.15f*s,3.48f,-13.35f),
                    V(-s*1.52f,.23f,-1.46f),.26f,11);
                Eye(V(2.04f*s,1.42f,-.64f),.595f,0xf68e2a,s,.17f);
                Strand(wine,0,P(s*1.32f,1.44f,-.01f,.09f),P(2.16f*s,1.99f,-.44f,.41f),
                    P(s*2.42f,1.74f,-1.27f,.37f),P(s*2.51f,.91f,-2.49f,0));
                for(int k=0;k<9;k++)
                {
                    float y=1.9f+k*.31f,x=(2.98f-.022f*k*k)*s,z=-4.83f-k*.57f;
                    Lens(0xfe8e41,V(x,y,z),Vector3.one*(.085f+.042f*Sin(2*k)),.46f,10);
                }
            }
            Beak(V(0,-.39f,.08f),1.27f);
            for(int j=0;j<8;j++)
            {
                float a=PI*(j+.51f)*.25f;
                var n=V(Sin(a),Cos(a)*.77f,0);
                var b=V(-Cos(a),Sin(a),0);
                float bend=Sin(j*4.5f),h=j%3;
                Vector3 c=V(0,-.44f,0);
                Arm(new[]{At(c+n*1.54f-Vector3.forward*1.61f,1.07f),At(c+n*2.37f,.91f),
                    At(c+n*3.64f+b*(bend*.83f)+Vector3.forward*1.1f,.73f),
                    At(c+n*(5.73f+.32f*h)+b*bend+Vector3.forward*(1.26f+.81f*h),.53f),
                    At(c+n*(7.34f+h)+b*.11f+Vector3.forward*(.54f+h),.34f),
                    At(c+n*(8.58f+h)+b*1.33f-Vector3.forward*1.47f,.23f),
                    At(c+n*(8+h)+b*2.23f-Vector3.forward*2.04f,.11f),
                    At(c+n*(7.44f+h)+b*1.69f-Vector3.forward*1.82f,.003f)},wine,coral,15,.327f);
            }
            foreach(int s in sides)
            {
                Strand(0xb6504a,0,P(s*1.66f,-.73f,-1.82f,.48f),P(s*3.97f,-2.5f,.75f,.36f),
                    P(6*s,-1.84f,3.33f,.27f),P(s*6.22f,-.74f,6.28f,.215f));
                Arm(new[]{P(s*6.22f,-.74f,6.15f,.23f),P(5.7f*s,.02f,7.2f,.51f),P(s*4.5f,.66f,7.82f,.37f),
                    P(s*3.35f,.58f,7.42f,.018f)},0xab4951,coral,7,.32f);
            }
        }

        void Fan(int s)
        {
            Vector3 jointA=V(s*3.1f,2.34f,-4.54f),wrist=V(s*6.21f,7.04f,-5.95f);
            Strand(0x345750,0,At(jointA,.83f),P(s*4.655f,4.69f,-5.245f,.49f),At(wrist,.36f),P(s*6.44f,8.86f,-6.56f,0));
            Vector3 Rib(int n,float t)
            {
                var start=Vector3.Lerp(wrist,jointA,n*.152f);
                return Vector3.Lerp(start,V(s*(9.3f+5.45f*Sin(.53f*n)),10.95f-2.81f*n,-8-n*.83f),t)
                    +V(s*.53f,1.13f,.44f)*Sin(PI*t);
            }
            for(int j=0;j<5;j++)
            {
                Tag(Sail);
                Patch(22,14,0x1d3438,0x7d5174,(u,v)=>{
                    float t=u*(1-.19f*Sin(v*PI)*u);
                    return Vector3.Lerp(Rib(j,t),Rib(j+1,t),v)+V(0,0,Sin(v*PI)*(.82f+.068f*Sin(34*v))*Sin(PI*u));
                });
            }
            Tag(Horn);
            for(int k=0;k<6;k++)
                Strand(0x68907e,0,At(Rib(k,0),.219f),At(Rib(k,.34f),.17f),At(Rib(k,.72f),.082f),At(Rib(k,1),.002f));
        }

        void Dreamer()
        {
            const int jade=0x285651;
            Tag(Scale);
            Sweep(jade,.72f,34,0,0,P(0,-5.82f,-5,0),P(0,-3.21f,-4.72f,2.34f),
                P(0,-.91f,-4,2.67f),P(0,1.04f,-3.92f,4.13f),P(0,2.13f,-3.8f,3.33f),P(0,2.95f,-3.2f,.17f));
            surface.x=2;
            Hull(0x426e63,0x26514d,P(-6,4.56f,.05f,.07f),P(-4.41f,4.37f,2.51f,2.76f),
                P(-2.57f,3.51f,2.76f,2.89f),P(-1.2f,2.93f,2.35f,2.24f),P(-.29f,2.1f,1.54f,1.43f),P(-.07f,2,.13f,.19f));
            Beak(V(0,1.15f,.15f),1.18f);
            foreach(int s in sides)
            {
                surface.x=3;
                Fan(s);
                surface.x=2;
                for(int i=0;i<3;i++)
                {
                    var p=V(s*(1.16f+i*.439f),3.08f+.18f*i,-.38f-.43f*i);
                    Eye(p,.39f-.065f*i,0xd1ee68,s,.15f);
                    Strand(0x234843,0,At(p+V(-s*.5f,.09f,.18f),.1f),At(p+V(s*.17f,.34f,.01f),.23f),
                        At(p+V(.61f*s,1.37f,-1.07f),0));
                }
                for(int i=0;i<4;i++)
                {
                    float x=s*(.44f+i*.44f),z=-i*.14f;
                    surface.x=s;
                    Arm(new[]{P(x,2.83f,z-.85f,.45f),P(1.28f*x,2.09f,z+.27f,.46f),
                        P(x*1.47f,1.1f,z+.84f,.37f),P(x*1.7f,-.68f-.13f*i,z+1.29f,.29f),
                        P(x*2.09f,-1.89f-i*.42f,z+2.24f,.19f),P(x*2.57f,-1.42f-.51f*i,z+3.14f,.1f),
                        P(x*2.11f,-.87f-i*.44f,z+2.91f,.004f)},0x456954,0x659889,10,.27f);
                    surface.x=0;
                    Strand(jade,.53f,P(s*1.21f,-2.33f,-4,.97f),P(s*(2.74f+i*.34f),-4,-3-i,.77f),
                        P(s*(4.09f+i*.66f),-5,-4-i*2,.49f),P(s*3.44f,-7.2f+.37f*i,-9-i,.12f),P(s*(1.58f+i*.5f),-6.1f-i*.72f,-8.2f-1.67f*i,.01f));
                }
                Strand(jade,0,P(2.35f*s,1.52f,-4,1.54f),P(4.21f*s,1.44f,-3.42f,1.49f),
                    P(5.64f*s,-1.31f,-3.12f,.82f),P(5.41f*s,-2.47f,-1.3f,1.01f),P(4.62f*s,-3.27f,.13f,.66f));
                Fingers(V(4.62f*s,-3.32f,.13f),s,0x507260,1);
            }
        }
        void Fingers(Vector3 p,int s,int skin,float size)
        {
            Lens(skin,p,V(.94f,.63f,.76f)*size,0,20);
            for(int j=-2;j<=2;j++)
            {
                float x=j*.39f;
                var finger=p+V(x*s,-.28f,.39f)*size;
                var baseNail=p+V(x*s*1.79f,-1.96f+.15f*Abs(j),1.54f)*size;
                Strand(skin,0,At(finger,.243f*size),At(finger+V(x*s*.64f,-.58f,.77f)*size,.205f*size),
                    At(baseNail,.14f*size));
                Spine(0xabaf94,At(baseNail,.151f*size),At(baseNail+V(-.16f*s,-.43f,-.02f)*size,.08f*size),
                    At(baseNail+V(-.32f*s,-.77f,-.37f)*size,0));
            }
        }
    }
}

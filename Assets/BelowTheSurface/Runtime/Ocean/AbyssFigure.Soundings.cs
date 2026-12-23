using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace BelowTheSurface.Ocean
{
    internal sealed partial class AbyssFigure
    {
        // A single pigmented mesh per animal. Fin rays and terminal streamers
        // share the Penumbra current. The sentry can arrest even the fin motion.
        void SoundBeast(OceanSign kind)
        {
            bool eel=kind==OceanSign.Listener, bell=kind==OceanSign.Dynamo;
            Color glow=eel ? new Color(.83f,.37f,.12f,1.2f) : bell ? frost :
                new Color(.52f,.66f,1,1.35f);
            ink.SetFloat("_Hunter",1);
            float width=eel?.36f:bell?.72f:.48f;
            float height=bell?.78f:eel?.33f:.62f;
            float length=eel?2.46f:1.58f;
            Vector3 Surface(float t,float angle,float lift=1)
            {
                float bulge=Pow(Max(.0001f,Sin(PI*Pow(t,.72f))),.62f);
                if(bell) bulge*=.95f+.105f*Cos(6*angle+.7f*t);
                else if(eel) bulge*=.94f+.075f*Cos(5*angle+t*4);
                else bulge*=.84f+.15f*Sin(angle);
                return new Vector3(Cos(angle)*width*bulge*lift,Sin(angle)*height*bulge*lift+
                    .11f*Sin(t*PI*2),.84f-length*t);
            }
            const int slices=36;
            for(int j=0;j<=36;j++)
            {
                float t=j/36f;
                for(int k=0;k<=slices;k++)
                {
                    float a=k*(2*PI/slices);
                    int n=points.Count;
                    float ripples=Sin(a*8+t*16)+Cos(t*54);
                    var pigment=Color.Lerp(hide,shale,.46f+.24f*Sin(a)+.16f*ripples+.12f*Cos(t*98));
                    if(bell && j is 6 or 16 or 21) pigment=Color.Lerp(pigment,glow,.38f);
                    if(eel && j%5==1 && j>11) pigment=Color.Lerp(pigment,rust,.39f);
                    Vertex(Surface(t,a,1+.025f*Cos(a*8)),pigment,.1f*t*t);
                    if(j>0 && k>0) Face(n-slices-2,n-slices-1,n,n-1);
                }
            }
            for(int side=-1;side<=1;side+=2)
            {
                float edge=side<0?PI:0;
                // Branching sensory fans on the eyeless listener, swept fins on the sentry.
                for(int j=0;j<=20;j++)
                {
                    float u=j/20f;
                    var basePoint=Surface(.18f+.55f*u,edge);
                    float sweep=Pow(Max(0,Sin(PI*u)),.65f)*(bell?.26f:eel?.55f:.94f);
                    for(int k=0;k<=7;k++)
                    {
                        float r=k/7f;
                        var p=basePoint+new Vector3(side*r*sweep,r*sweep*(eel?1.24f-2.55f*u:.56f)-.08f*Sin(PI*r),
                            r*sweep*(eel?.32f-u:-1.15f));
                        int n=points.Count;
                        Vertex(p,k==7 && j<16?glow:j%4==0?shale:hide,.18f*r*r);
                        if(j>0 && k>0) Face(n-9,n-8,n,n-1);
                    }
                }
                if(!eel && !bell)
                {
                    float x=width*.53f;
                    var socket=new Vector3(side*x,height*.44f,.55f);
                    Oval(socket,new(.151f,.134f,.127f),night,22);
                    Oval(socket+forward*.062f,new(.112f,.067f,.102f),glow,20);
                    Oval(socket+forward*.14f,new(.028f,.064f,.025f),night,16);
                    var inner=socket+forward*.11f+up*.034f-right*side*.08f;
                    Rod(inner,socket+right*side*.23f+up*.173f,.026f,.094f,shale,12);
                    Rod(socket+right*side*.23f+up*.173f,socket+new Vector3(side*.44f,.41f,-.43f),.096f,.002f,hide,12);
                }
                // The electric mantle carries branching capacitors. Sentries
                // flare long, rigid quills. Listeners have soft sensory whiskers.
                for(int k=0;k<(bell?11:6);k++)
                {
                    float angle=edge+side*(1.39f-.248f*k);
                    var rootPoint=Surface(.24f,angle);
                    Vector3 tip=rootPoint;
                    int count=bell?14:10;
                    for(int j=1;j<=count;j++)
                    {
                        float u=j/(float)count;
                        var next=bell ? Surface(.24f+.54f*u,angle+side*.16f*Sin(PI*u),1.04f) :
                            rootPoint+Rad(angle)*(.22f+(.52f-.041f*k)*(eel?.68f:1))*Sin(u*1.57f)+
                            forward*(eel?.53f*u:-.91f*u*u);
                        float r=(bell?.023f:eel?.022f:.069f)*(1-u*.92f);
                        Rod(tip,next,r+.004f,r,bell && j%3==0 ? glow : shale,8,u*u*.065f,u*u*.082f);
                        if(j%4==1)
                        {
                            int bulb=points.Count;
                            Oval(next,one*(bell?.035f:.017f),glow,8);
                            for(int v=bulb;v<points.Count;v++) flex[v]=new Vector3(0,u*u*.082f,0);
                        }
                        tip=next;
                    }
                }
                for(int k=0;k<7;k++)
                {
                    float t=.23f+k*.059f;
                    var a=Surface(t,edge+side*.49f,1.046f);
                    var b=Surface(t+.04f,edge-side*.16f,1.06f);
                    Rod(a,b,.016f,.004f,k%3==0?glow:bone);
                }
            }
            int trails=bell?12:eel?4:7;
            for(int k=0;k<trails;k++)
            {
                float a=2*PI*k/trails;
                var prev=Surface(bell?.46f:.65f,a);
                for(int j=1;j<=16;j++)
                {
                    float t=j/16f, wobble=.12f*Sin(7*t+2*a);
                    var p=prev+back*(bell?.122f:.075f)+Rad(a+.52f*t)*((bell?.034f:.021f)*Cos(4*t))+
                        up*(.021f*Sin(7*t+a)-(bell?.034f:0))+right*wobble*.13f;
                    float radius=(bell?.066f:.042f)*(1-t*.94f);
                    Rod(prev,p,radius+.004f,radius,j%5==0?glow:hide,8,t*t*.23f,t*t*.25f);
                    prev=p;
                }
                if(bell)
                {
                    int cap=points.Count;
                    Oval(prev,one*.038f,glow,8);
                    for(int i=cap;i<points.Count;i++) flex[i]=new Vector3(0,.25f,0);
                }
            }
            // Individual lip profiles and unequal, swept teeth around a recessed throat.
            float span=eel?.24f:bell?.32f:.159f;
            float tall=eel?.226f:bell?.095f:.31f;
            var jaw=new Vector3(0,bell?-.135f:eel?.012f:-.069f,1.068f);
            int start=points.Count;
            Vector3 Lip(float a)
            {
                float x=Cos(a),y=Sin(a);
                return new Vector3(span*x,tall*y+(bell?.067f:0)*x*x,
                    -.079f*x*x+.011f*Cos(a*5));
            }
            // A continuous mantle, rolled gum and recessed, pleated palate. The
            // deepest tissue stays dark when the headlamp sweeps across the jaw.
            var gum=new Color(.21f,.051f,.056f,0);
            var throat=new Color(.051f,.007f,.012f,-.24f);
            const int ring=84;
            for(int j=0;j<=22;j++)
            {
                for(int k=0;k<=ring;k++)
                {
                    float a=k*2*PI/ring;
                    var q=Lip(a);
                    Vector3 p;
                    Color color;
                    if(j<=8)
                    {
                        float u=j/8f;
                        var basePoint=Surface(.23f,a,1.025f);
                        var outcrop=new Vector3(.077f*Cos(a),.065f*Sin(a),0);
                        p=Vector3.Lerp(basePoint,jaw+q+outcrop,u)+.056f*Sin(PI*u)*Rad(a);
                        color=Color.Lerp(shale,hide,u*.84f+.155f*Cos(14*a+u));
                    }
                    else if(j<=13)
                    {
                        float u=(j-8)/5f;
                        p=jaw+q+new Vector3(.077f*Cos(a),.065f*Sin(a),0)*(1-u)+forward*.057f*Sin(PI*u);
                        color=Color.Lerp(hide,gum,u*(.86f+.14f*Cos(18*a)));
                    }
                    else
                    {
                        float u=(j-13)/9f;
                        p=jaw+q*(1-u)+back*(.18f*Sin(.5f*PI*u)+.009f*Sin(19*a+u*2)*(1-u));
                        color=Color.Lerp(gum,throat,Min(1,3*u));
                        color.a=-.24f;
                    }
                    int n=points.Count;
                    Vertex(p,color);
                    if(j>0 && k>0) Face(n-ring-2,n-ring-1,n,n-1);
                }
            }
            int teeth=bell?23:eel?39:31;
            for(int j=0;j<teeth;j++)
            {
                float a=(j+.5f)*2*PI/teeth;
                var q=Lip(a);
                var inward=eel ? -Rad(a) : new Vector3(-Cos(a)*.42f,-Sign(Sin(a)),0).normalized;
                var rootPoint=jaw+q-forward*.012f;
                float reach=tall*R(.31f,.92f);
                float radius=R(.013f,.026f)*(j%2==0?1:.71f);
                float hook=R(.072f,.146f);
                for(int layer=0;layer<=7;layer++)
                {
                    float u=layer/7f;
                    var center=rootPoint+forward*(hook*Sin(PI*.88f*u))+inward*(reach*u*u);
                    var along=(forward*(hook*2.765f*Cos(PI*.88f*u))+inward*reach*2*u).normalized;
                    var x=Cross(inward,forward).normalized;
                    var y=Cross(x,along);
                    for(int k=0;k<=8;k++)
                    {
                        int n=points.Count;
                        float phi=k*PI*.25f;
                        Vertex(center+(Cos(phi)*x+Sin(phi)*y)*radius*(1-u*.994f),
                            Color.Lerp(rust,bone,SmoothStep(.18f,1,Min(1,u*2.6f))));
                        if(layer>0 && k>0)Face(n-10,n-9,n,n-1);
                    }
                }
                if(eel)
                {
                    var inner=jaw+.81f*q-back*.06f;
                    Rod(inner,inner+forward*.079f+inward*R(.035f,.106f),.012f,.001f,brass,7);
                }
                if(j%5==0) Oval(jaw+q+Rad(a)*.062f+forward*.035f,one*.016f,glow,8);
            }
            for(int i=start;i<points.Count;i++)
            {
                var v=flex[i];
                v.z=Clamp((points[i].y-jaw.y)/tall,-1,1)*InverseLerp(.55f,.98f,points[i].z);
                flex[i]=v;
            }
        }
    }
}

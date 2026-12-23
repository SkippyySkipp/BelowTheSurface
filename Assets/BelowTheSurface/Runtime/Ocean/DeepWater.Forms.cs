using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace BelowTheSurface.Ocean
{
    internal sealed partial class DeepWater
    {
        // Ten stone communities and ten drifters. Redundant vertices on the
        // blades and mineral seams give the same painted edges as the shelf.
        sealed class FormsKit
        {
            readonly List<Vector3> v=new(5000);
            readonly List<Color> paint=new(5000);
            readonly List<Vector2> motion=new(5000);
            readonly List<int> indices=new(15000);
            System.Random dice;
            float R(float min,float max)=>Mathf.Lerp(min,max,(float)dice.NextDouble());
            static Vector3 Rad(float u)=>new(Cos(u),0,Sin(u));
            const float Tau=PI*2;
            static readonly Color rock=new(.18f,.26f,.35f), shale=new(.29f,.39f,.46f), sand=new(.63f,.61f,.53f),
                kelp=new(.065f,.39f,.31f), mint=new(.29f,.8f,.57f), glow=new(.26f,1,.91f), berry=new(.95f,.43f,.21f),
                plum=new(.47f,.24f,.57f), pearl=new(.81f,.87f,.95f), sun=new(1,.74f,.27f), rose=new(.93f,.29f,.46f);
            static readonly string[] names={
                "Basalt organ pipes","Plate coral balconies","Turquoise crystal seam","Red fan gardens",
                "Hanging ribbon kelp","Tube worm colony","Eroded stone fins","Glass sponge flutes",
                "Amber geodes","Spiral anemone beds","Sargassum float","Grape weed tassels",
                "Spiral sea ribbon","Sail kelp","Lantern chains","Rosette rafts","Moon lace",
                "Golden bladder kelp","Pearl strings","Scarlet feather weed","Pinnacle"};
            void V(Vector3 p,Color c,float flex=0,float glow=0)
            {
                v.Add(p);
                paint.Add(c);
                motion.Add(new Vector2(flex,glow));
            }
            void Join(int start,int n)
            {
                for(int i=0;i<n;i++)
                {
                    int a=start+i,b=start+(i+1)%n;
                    indices.Add(a);indices.Add(a+n);indices.Add(b);
                    indices.Add(b);indices.Add(a+n);indices.Add(b+n);
                }
            }
            void Stem(Vector3 a,Vector3 b,float w,float tip,Color c,Color tint,float flex=0,float light=0,int n=6)
            {
                Vector3 dir=(b-a).normalized;
                Vector3 side=Cross(Abs(dir.y)>.9f?forward:up,dir).normalized;
                Vector3 face=Cross(side,dir);
                int row=v.Count;
                for(int j=0;j<2;j++) for(int i=0;i<n;i++)
                {
                    float t=i*Tau/n;
                    V((j==0?a:b)+(Cos(t)*side+Sin(t)*face)*(j==0?w:tip),j==0?c:tint,flex,light*j);
                }
                Join(row,n);
            }
            void Pod(Vector3 p,Vector3 size,Color hue,float glow=0,float flex=0,int n=8)
            {
                for(int j=0;j<=5;j++)
                {
                    float t=j*PI/5;
                    for(int i=0;i<n;i++)
                        V(p+Scale(Rad(i*Tau/n)*Sin(t)-up*Cos(t),size),hue*(.49f+.125f*j),flex,glow);
                    if(j>0) Join(v.Count-2*n,n);
                }
            }
            void Leaf(Vector3 root,Vector3 axis,float width,float sweep,Color low,Color high,float flex=1)
            {
                // Sculpt a central rib and two scalloped edges, with a curved tip.
                const int segments=11;
                var side=Rad(sweep);
                for(int i=0;i<=segments;i++)
                {
                    float t=i/(float)segments;
                    float envelope=Pow(Max(0,Sin(PI*t)),.65f);
                    float w=width*envelope*(1+.09f*Sin(23*t));
                    var mid=root+axis*t+side*(width*Sin(t*6-.4f)*t)+up*(width*Sin(PI*t));
                    var across=Quaternion.AngleAxis(47*t,axis.normalized)*side;
                    Color c=Color.Lerp(low,high,t);
                    for(int j=-1;j<=1;j++)
                    {
                        var p=mid+w*(across*j+(j==0?Cross(across,axis.normalized)*.33f:zero));
                        V(p,c*(j==0?1.2f:.83f),flex*t,.08f*t*t);
                        if(i>0 && j>-1)
                        {
                            int a=v.Count-5;
                            indices.Add(a); indices.Add(a+3); indices.Add(a+1);
                            indices.Add(a+1); indices.Add(a+3); indices.Add(a+4);
                        }
                    }
                }
            }
            void Crystal(Vector3 a,Vector3 b,float w,Color c)
            {
                var neck=Lerp(a,b,.72f);
                Stem(a,neck,w*.81f,w,rock,c,0,.32f,5);
                Stem(neck,b,w,0,c,pearl,0,.57f,5);
            }
            void Fan(Vector3 root,Vector3 across,Vector3 axis,int levels,Color c)
            {
                var top=root+axis;
                Stem(root,top,.041f*levels,.035f*levels,Color.Lerp(rock,c,.48f),c,.12f,.15f);
                if(levels==1) { Pod(top,one*.066f,sun,.42f,.13f,5); return; }
                for(int side=-1;side<=1;side+=2)
                    Fan(top,across,(axis+across*(side*axis.magnitude*R(.42f,.82f)))*.69f,levels-1,c);
            }
            // A curved scroll of living coral, with a lighter growing lip,
            // shaded underside and fluted folds radiating out from the rock.
            void Shelf(Vector3 root,Vector3 dir,Vector3 side,float r,float tilt,Color hue)
            {
                const int n=28;
                for(int j=0;j<6;j++)
                {
                    float t=j switch {0=>.05f,1=>.41f,2=>.79f,3=>1,4=>.97f,_=>.02f};
                    for(int i=0;i<n;i++)
                    {
                        float a=Tau*i/n;
                        float flute=.084f*Sin(5*a+tilt)+.041f*Sin(8*a);
                        var fan=dir*(Cos(a)*.73f+.24f)+side*Sin(a);
                        float height=.24f*t*t+flute*t+tilt*fan.x*t-(j>3 ? .098f : 0);
                        var p=root+r*(t*(1+flute*.65f)*fan+up*height);
                        Color c=j==3 ? Color.Lerp(hue,pearl,.48f) : hue*(j<3?.51f+.21f*j:j==4?.74f:.31f);
                        V(p,c,0,j==3?.26f:.046f);
                    }
                    if(j>0) Join(v.Count-2*n,n);
                }
            }
            // A broken spur with a tapered foot, a sheared crown and a
            // sun-bleached lip. Varying its rake breaks up the vertical outline.
            void Buttress(Vector3 root,float azimuth,float width,float height,Color tint)
            {
                const int n=9;
                Vector3 axis=Rad(azimuth), side=Rad(azimuth+PI*.5f);
                float tilt=R(-.42f,.42f);
                for(int j=0;j<7;j++)
                {
                    float y=j switch {0=>0,1=>.32f,2=>.69f,3=>.94f,4=>.99f,5=>1,_=>1.02f};
                    float r=j switch {0=>.18f,1=>.65f,2=>1,3=>.92f,4=>.86f,5=>.75f,_=>0};
                    var center=root+axis*(width*(.11f+1.08f*y))+side*(height*tilt*.27f*y)+up*y*height;
                    for(int i=0;i<n;i++)
                    {
                        float a=Tau*i/n;
                        float facet=.91f+.18f*Sin(5*a+azimuth);
                        Vector3 edge=axis*Cos(a)+side*(Sin(a)*.8f)+up*(tilt*Cos(a)+.11f*Sin(2*a));
                        Color c=j<4 ? Color.Lerp(rock,tint,y*.86f)*(facet+.06f) :
                            Color.Lerp(tint,sand,j==4?.31f:.1f);
                        V(center+edge*(facet*width*r),c);
                    }
                    if(j>0) Join(v.Count-2*n,n);
                }
            }
            void Stone(int id)
            {
                const int n=18;
                Color glaze=id==8 ? Color.Lerp(shale,berry,.21f) : id==2 ? Color.Lerp(shale,mint,.22f) : shale;
                for(int j=0;j<=14;j++)
                {
                    float t=j/14f;
                    for(int i=0;i<n;i++)
                    {
                        float a=i*Tau/n;
                        float edge=Sin(PI*t);
                        float r=2.95f+edge*(R(-.26f,.24f)+.41f*Sin(3*a+id+t*3)+.34f*Cos(4*PI*t+id));
                        float y=(t-.5f)*Layer+.28f*Sin(6*a);
                        V(Rad(a)*r+up*(y+.28f*edge*Cos(a*4+id)),Color.Lerp(rock,glaze,j%4==0?.23f:R(.3f,1)));
                    }
                    if(j>0) Join(v.Count-2*n,n);
                }
                // Secondary ledges bind the colonies to the cliff, with alternating
                // runs of pale encrusting growth and hanging current-swept fronds.
                for(int j=0;j<6;j++)
                {
                    float a=j*2.4f+id;
                    var d=Rad(a);
                    var side=Rad(a+PI*.5f);
                    var foot=d*2.6f+up*(j*2.1f-5.3f);
                    float reach=R(.63f,1.12f);
                    Pod(foot,new Vector3(reach,.58f,reach),glaze,0,0,9);
                    for(int k=0;k<5;k++)
                    {
                        var root=foot+side*(k-2)*.24f+d*(reach*(1-.078f*(k-2)*(k-2)));
                        if((id+j)%3==0)
                            Leaf(root,d*R(.42f,1.12f)+down*R(.81f,3.82f),R(.084f,.22f),a+1.41f,kelp,id%2==1?glow:mint);
                        else
                        {
                            var crown=root+up*R(.03f,.19f);
                            Pod(crown,one*R(.087f,.22f),Color.Lerp(sand,glaze,R(.1f,.64f)));
                            Pod(crown+d*.138f,one*.056f,id%2==0?mint:sun,.47f,0,5);
                        }
                    }
                }
                int count=id==3?5:id==9?8:id==1?11:15;
                for(int i=0;i<count;i++)
                {
                    float a=Tau*i/count;
                    var d=Rad(a);
                    var side=Rad(a+PI*.5f);
                    var root=d*2.48f+up*R(-5.9f,4.7f);
                    var lip=root+d*R(.65f,1.15f);
                    Pod(root,new Vector3(1.14f,.87f,1.24f),glaze);
                    switch(id)
                    {
                        case 0:
                            float h=R(1.3f,4.1f);
                            Stem(lip-down*.1f,lip-up*2,.59f,.15f,shale,rock,0,0,7);
                            Stem(lip,lip+up*h,.58f,.44f,rock,shale,0,0,7);
                            Pod(lip+up*h,new(.46f,.12f,.46f),sand);
                            break;
                        case 1:
                            int plates=dice.Next(2,5);
                            Color baseHue=Color.Lerp(rose,berry,R(.04f,.9f));
                            for(int j=0;j<plates;j++)
                                Shelf(lip+up*(j*.39f)-d*(.15f*j)+side*R(-.42f,.42f),d,side,
                                    R(1.1f,1.52f)-j*.18f,R(-.28f,.28f),Color.Lerp(baseHue,sun,j*.21f));
                            break;
                        case 2: case 8:
                            for(int j=-1;j<=1;j++) Crystal(root+up*.38f,lip+up*R(.84f,2.5f)+side*(j*.68f)+d*.48f,
                                R(.16f,.34f),id==2?glow:sun);
                            break;
                        case 3: Fan(lip,side,up*.65f+d*.31f,4,rose); break;
                        case 4:
                            for(int j=0;j<3;j++) Leaf(lip,down*R(3,7)+d*.96f,.25f,a+1.1f+j*.42f,kelp,mint);
                            break;
                        case 5: case 7:
                            for(int j=0;j<5;j++)
                            {
                                var q=lip+side*R(-.45f,.45f)+d*R(-.3f,.36f);
                                var end=q+up*R(.56f,1.44f)+d*.37f;
                                float w=id==5?.067f:.19f;
                                Stem(q,end,w*.73f,w,id==5?sand:plum,id==5?pearl:glow,.08f,.18f);
                                if (id==5) Pod(end,new(w*1.27f,w*.84f,w*1.27f),rose,.31f,.08f,6);
                                else
                                {
                                    Vector3 rim=end+(end-q).normalized*.11f;
                                    Stem(end,rim,w,w*1.22f,glow,pearl,.08f,.53f);
                                    Stem(rim,rim-up*.28f,w*1.16f,.03f,mint,rock,.08f,.02f);
                                }
                            }
                            break;
                        case 6:
                            Stem(root-up*1.8f,lip,.71f,R(.44f,.81f),rock,shale,0,0,5);
                            Stem(lip,lip+up*1.2f-d*.44f,.53f,.17f,shale,sand,0,0,5);
                            break;
                        case 9:
                            for(int j=0;j<12;j++) Leaf(lip,Rad(j*Tau/12)*.62f+up*R(.63f,1.13f),.084f,j,plum,pearl,.55f);
                            Pod(lip+up*.33f,one*.28f,rose,.6f);
                            break;
                    }
                }
                for(int k=0;k<6;k++)
                {
                    float a=k*2.4f+id*.92f;
                    float height=R(4.6f,10.3f);
                    float width=R(.82f,1.24f);
                    Vector3 root=Rad(a)*2.16f+up*R(-6.9f,6.6f-height);
                    Buttress(root,a,width,height,Color.Lerp(glaze,shale,R(.22f,.83f)));
                    if ((k+id)%2!=0) continue;
                    // A curtain of fronds hanging from a mineral seam.
                    var edge=root+Rad(a)*(width*1.36f)+up*(height*.91f);
                    for(int i=-2;i<=2;i++)
                    {
                        var bulb=edge+Rad(a+PI*.5f)*(.16f*i);
                        Leaf(bulb,Rad(a)*.74f+down*R(1.7f,5.25f),R(.085f,.155f),a+PI*.5f,kelp,mint);
                        Pod(bulb,one*R(.08f,.14f),i==0?sun:glow,.48f,0,6);
                    }
                }
            }
            void DriftForm(int id)
            {
                Color dark=id==16 || id==18?plum:kelp;
                Color tip=id==16?pearl:id==17?sun:id==19?rose:mint;
                int count=id==12?2:id==14?3:id==18?4:id==16?10:7;
                if (id is 10 or 11 or 13 or 15 or 17)
                    Pod(zero,new(1,.35f,.95f),dark);
                for(int i=0;i<count;i++)
                {
                    float a=i*Tau/count;
                    Vector3 side=Rad(a);
                    var q=side*R(.34f,.82f);
                    switch(id)
                    {
                        case 10:
                            Leaf(q,side*R(1,1.9f)+up*.47f,.44f,a+PI*.5f,kelp,mint);
                            Leaf(q,down*R(2.4f,5)+side*.8f,.19f,a+PI*.5f,kelp,sun);
                            Pod(q,one*.29f,sun,.11f);
                            break;
                        case 11: case 17:
                            var start=q;
                            for(int j=1;j<=8;j++)
                            {
                                var end=q+side*(.35f*Sin(a+j))+(id==11?down:up)*j*.44f;
                                Stem(start,end,.043f,.043f,dark,tip,.25f);
                                var berrySize=id==11 ? new Vector3(.22f,.29f,.22f) : new Vector3(.16f,.45f,.16f);
                                if(id==11 || j%3==0) Pod(end,berrySize,id==11?mint:sun,.23f,.25f,6);
                                if(j%2==0) Leaf(end,side*.68f+up*.28f,.11f,a+1.37f,dark,tip,.72f);
                                start=end;
                            }
                            break;
                        case 12: case 14: case 18:
                            Vector3 strand=q+up*3.5f;
                            for(int j=1;j<=21;j++)
                            {
                                float f=j/21f;
                                var dir=Rad(a+f*(id==12 ? 4 : 1.7f)*PI);
                                var end=dir*(.58f+Sin(3*f)*.31f)+up*(3.5f-f*7);
                                Stem(strand,end,.045f,.053f,dark,tip,.64f,.24f);
                                if(id==12) Leaf(end,dir*1.24f+down*.47f,.21f,a+j*.35f,kelp,glow,.83f);
                                else if(id==14 && j%3==0)
                                {
                                    Pod(end,new(.24f,.37f,.24f),plum,.19f,.64f);
                                    Pod(end+dir*.16f,one*.14f,glow,.92f,.64f,6);
                                }
                                else if(id==18) Pod(end,one*R(.061f,.159f),j%3==0?pearl:rose,.38f,.64f,6);
                                strand=end;
                            }
                            break;
                        case 13: case 15:
                            var leaf=id==13?up*R(1.5f,3.7f)+side*1.72f:side*R(1.32f,2.63f)+up*.37f;
                            Leaf(q,leaf,id==13?.54f:.78f,a+1.55f,kelp,id==13?sun:mint);
                            Leaf(q,down*R(.93f,2.6f)+side*.92f,.11f,a+1.24f,kelp,glow);
                            if(id==15) Pod(q+up*.34f,one*.26f,rose,.34f,.1f);
                            break;
                        case 16:
                            var b=Rad(a+.52f);
                            Leaf(zero,side*1.97f+up*.11f,.46f,a+1.56f,plum,pearl,.33f);
                            Stem(zero,side*1.8f,.062f,.034f,plum,pearl,.31f,.27f);
                            Stem(side*1.8f,b*1.8f,.04f,.041f,pearl,pearl,.31f,.17f);
                            Leaf(side*1.8f,side*.52f+down*R(1.2f,2.85f),.18f,a+1.52f,plum,glow);
                            break;
                        case 19:
                            var axis=side*.83f+up*R(.74f,1.93f);
                            Stem(zero,axis,.097f,.018f,plum,rose,.12f,.24f);
                            for(int j=0;j<10;j++)
                                Leaf(axis*(j*.1f),Rad(a+(j%2==0?.97f:-.97f))*.63f+up*.52f,.093f,a,rose,sun,.44f);
                            break;
                    }
                }
            }

            internal Mesh Make(int id)
            {
                dice=new System.Random(41273+id*101);
                v.Clear(); paint.Clear(); motion.Clear(); indices.Clear();
                if(id==Forms)
                {
                    Stem(down*.23f,up*.41f,3.03f,2.31f,shale,sand,0,0,18);
                    Pod(zero,new(2.6f,.68f,2.6f),sand,0,0,18);
                    for(int j=0;j<15;j++) Crystal(Rad(j*2.4f)*1.6f,Rad(j*2.4f)*1.92f+up*R(.51f,1.58f),.35f,mint);
                }
                else if(id<10) Stone(id);
                else DriftForm(id);
                var mesh=new Mesh{name=names[id]};
                mesh.SetVertices(v); mesh.SetColors(paint); mesh.SetUVs(0,motion); mesh.SetTriangles(indices,0);
                mesh.RecalculateNormals();
                var bounds=mesh.bounds;
                bounds.Expand(2);
                mesh.bounds=bounds;
                mesh.UploadMeshData(true);
                return mesh;
            }
        }
    }
}

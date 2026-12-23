using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace BelowTheSurface.Ocean
{
    internal sealed partial class AbyssFigure
    {
        void Door()
        {
            // Oxidized frame, stepped lintel, horizontal plank seams and a brass sight glass.
            for(int i=0;i<8;i++)
                Block(new(-1.05f+.3f*i,1.86f,0),new(.293f,3.78f,.21f),i%3==0?hide:shale);
            for(int side=-1;side<2;side+=2)
            {
                Block(new(1.36f*side,1.85f,0),new(.32f,4.8f,.44f),night);
                Block(new(1.24f*side,1.85f,0),new(.055f,4.4f,.46f),brass);
                Block(new(1.36f*side,.19f,0),new(.55f,.78f,.65f),shale);
                for(int j=0;j<4;j++)
                {
                    float y=.62f+.99f*j;
                    Block(new(.98f*side,y,0),new(.57f,.162f,.32f),j%2==0?rust:brass);
                    Block(new(1.37f*side,y,0),new(.386f,.23f,.54f),brass);
                }
                Oval(new(.83f,1.68f,.19f*side),one*.128f,brass);
                Block(new(0,1.86f,.131f*side),new(2.36f,.093f,.04f),night);
                for(int i=0;i<24;i++)
                {
                    Vector3 p=new(0,2.64f,.162f*side);
                    var r=Rad(i*PI/12);
                    Rod(p+r*.39f,p+Rad((i+1)*PI/12)*.39f,.052f,.052f,brass);
                    if(i%4==0)Oval(p+r*.39f+forward*.05f*side,one*.026f,bone,6);
                }
                Oval(new(0,2.64f,.147f*side),new(.36f,.36f,.026f),night);
                for(int j=-1;j<=1;j++)
                    Block(new(.14f*j,2.64f,.187f*side),new(.024f,.68f,.026f),shale);
                for(int j=0;j<4;j++)
                    Oval(new(side*.8f,.62f+.99f*j,.17f*side),one*.041f,bone,6);
                Block(new(.83f,1.68f,.13f*side),new(.19f,.46f,.05f),brass);
                Block(new(0,4.16f,.27f*side),new(2.9f,.022f,.022f),bone);
                for(int j=0;j<9;j++)
                    Block(new(-1.16f+.29f*j,3.67f,.117f*side),new(.016f,.14f+.09f*Cos(j),.021f),brass);
            }
            Block(up*3.94f,new(3.24f,.31f,.58f),shale);
            Block(up*4.13f,new(3.53f,.11f,.69f),brass);
            Block(up*.016f,new(2.37f,.046f,.34f),flame);
            for(int j=0;j<18;j++)
                Oval(new(R(-1.8f,1.8f),0,R(-.6f,.6f)),new(R(.07f,.31f),R(.04f,.17f),.18f),hide,6);
        }

        static Vector3 Ground(Vector3 datum,Vector3 pos)
        {
            float h=Seafloor.Height(datum+pos);
            if(float.IsFinite(h))pos.y=h-datum.y;
            return pos;
        }

        void Forest(Vector3 datum)
        {
            for(int n=0;n<24;n++)
            {
                var p=Ground(datum,Quaternion.Euler(0,n*137.51f,0)*right*Sqrt(n)*3.15f);
                float h=R(5,16);
                var tip=p-down*.1f;
                Rod(p+down*.87f,tip,.94f,.46f,hide);
                for(int k=0;k<6;k++)
                {
                    var axis=Quaternion.Euler(0,k*60+n,0)*right;
                    Rod(p+axis*1.82f+down*.38f,p+up*1.19f,.045f,.35f,hide);
                }
                for(int k=0;k<7;k++)
                {
                    Vector3 next=tip+new Vector3(R(-.53f,.53f),h/7,R(-.42f,.42f));
                    Rod(tip,next,.076f*(7-k),.076f*(6-k),k%2==0?hide:shale);
                    if(k>0)
                    {
                        var axis=Quaternion.Euler(0,n*167+k*111,0)*forward;
                        var elbow=tip+axis*R(.9f,2.7f)+up*R(.03f,1.4f);
                        Rod(tip,elbow,.205f,.105f,hide);
                        for(int j=0;j<3;j++)
                        {
                            var end=elbow+Quaternion.Euler(0,j*55-55,0)*axis*R(.66f,1.76f)+up*R(.46f,1.98f);
                            Rod(elbow,end,.091f,.009f,shale,5);
                            if((n+j+k)%8==0)
                            {
                                var pod=end+down*1.16f;
                                Rod(end,pod,.013f,.009f,bone,4);
                                Oval(pod,new(.052f,.125f,.052f),frost,6);
                            }
                        }
                    }
                    tip=next;
                }
            }
        }

        void Village(Vector3 datum)
        {
            ink.SetFloat("_Wreck",1);
            ink.SetFloat("_Mist",.046f);
            Color cedar=new(.238f,.112f,.061f,0), slate=new(.054f,.112f,.139f,0);
            Color algae=new(.061f,.208f,.147f,0), shell=new(.36f,.352f,.25f,0);
            for(int k=0;k<8;k++)
            {
                int bank=k%2==0 ? 1 : -1;
                var p=Ground(datum,new(bank*R(5.1f,6.8f),0,k/2*6.7f-10));
                float y=R(2.65f,3.65f);
                int first=points.Count;
                Color siding=Color.Lerp(cedar,slate,R(.14f,.92f));
                Block(up*(y*.5f-1),new(4.32f,y+2,3.64f),night);
                for(int j=0;j<15;j++)
                {
                    float h=y-j*.245f;
                    var c=Color.Lerp(siding,algae,Clamp01((1.6f-h)*.6f))*R(.73f,1.16f);
                    Block(up*(h-.12f),new(4.42f,.232f,3.75f),c);
                }
                for(int j=0;j<6;j++)
                    Block(up*(y+j*.215f+.09f),new(4.24f-j*.714f,.205f,3.72f),siding*R(.62f,.93f));
                for(int s=-1;s<=1;s+=2)
                {
                    // Stripped rafters, a windward hole and staggered slate courses.
                    for(int j=0;j<8;j++)
                        Block(new(1.23f*s,y+.57f,j*.62f-2.18f),new(2.96f,.15f,.145f),cedar,-s*30);
                    for(int row=0;row<6;row++)
                    for(int j=0;j<9;j++)
                    {
                        if(s==bank && j>=k%5+1 && j<=k%5+3 && row>k%3 && row<5)continue;
                        float x=.21f+row*.426f;
                        Block(new(x*s,y+1.467f-x*.577f,j*.509f-2.06f+(row%2)*.068f),
                            new(.559f,.087f,.499f),Color.Lerp(slate,algae,R(0,.46f))*R(.68f,1.23f),-s*R(29,34));
                    }
                    for(int j=-1;j<=1;j+=2)
                    {
                        Block(new(2.18f*j,y*.5f-.3f,1.879f*s),new(.203f,y+.74f,.19f),cedar);
                        Block(new(1.22f*j,y+.647f,2.293f*s),new(2.98f,.196f,.143f),cedar,-j*30);
                        var frame=new Vector3(1.28f*j,1.57f,1.914f*s);
                        Block(frame,new(1.01f,1.33f,.14f),night);
                        for(int trim=-1;trim<=1;trim+=2)
                        {
                            Block(frame+right*(.522f*trim)+forward*(.078f*s),new(.088f,1.48f,.125f),cedar);
                            Block(frame+up*(.682f*trim)+forward*(.078f*s),new(1.18f,.083f,.124f),cedar);
                        }
                        Block(frame-up*.654f,new(1.19f,.108f,.36f),cedar);
                        for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)
                            if(R(0,1)>.25f)Block(frame+new Vector3(.206f*x,.27f*z,s*.082f),new(.345f,.47f,.038f),
                                k%3!=2 ? new(.56f,.205f,.037f,3) : new(.015f,.11f,.116f,.26f));
                        Block(frame+forward*(s*.14f),new(1.32f,.17f,.08f),cedar,R(-38,38));
                        var side=new Vector3(2.246f*s,1.58f,j*.92f);
                        Block(side,new(.111f,1.32f,.94f),night);
                        for(int slat=0;slat<5;slat++)
                            if(slat!=k%5)Block(side+new Vector3(.077f*s,.24f*slat-.48f,0),new(.095f,.151f,1),siding*1.4f);
                    }
                    for(int jamb=-1;jamb<=1;jamb+=2)
                        Block(new(.63f*jamb,1.02f,2.013f*s),new(.126f,2.25f,.182f),siding*1.41f);
                    Block(new(0,2.16f,2.04f*s),new(1.5f,.129f,.29f),cedar);
                    var eye=new Vector3(0,y+.41f,1.89f*s);
                    for(int ring=0;ring<12;ring++)
                        Rod(eye+.283f*Rad(PI*ring/6),eye+.283f*Rad(PI*(ring+1)/6),.048f,.048f,brass);
                    Oval(eye,new(.264f,.264f,.044f),night,16);
                    for(int bar=-1;bar<=1;bar++)Block(eye+up*(bar*.117f)+forward*(.058f*s),
                        new(.464f,.04f,.048f),shale);
                    Block(new(0,.93f,1.94f*s),new(1.17f,2.28f,.126f),night);
                    for(int j=0;j<5;j++)
                        Block(new(.197f*(j-2),.91f,2.026f*s),new(.182f,2.04f,.08f),cedar*R(.6f,1.14f));
                    for(int j=0;j<2;j++)Block(new(0,.5f+j*1.18f,2.09f*s),new(1,.117f,.073f),shale);
                    Oval(new(.32f,1,2.147f*s),one*.072f,brass,7);
                    Block(new(0,.14f,2.33f*s),new(1.65f,.28f,.83f),shale);
                }
                for(int j=0;j<10;j++)Block(new(-1.4f,y+.194f*j,-.85f),new(j==9?.75f:.56f,.182f,.65f),Color.Lerp(rust,shale,R(.25f,.87f)));
                // Reef growth follows broken eaves. Shell beds collect at the mud line.
                for(int j=0;j<17;j++)
                {
                    float side=j%2==0?1:-1;
                    var eave=new Vector3(side*2.48f,y+.057f,R(-2,2));
                    Oval(eave,new(.19f,.093f,.29f),algae,6);
                    var tip=eave+new Vector3(side*.18f,-R(.23f,1.18f),.11f);
                    Rod(eave,tip,.069f,.009f,algae,5,0,.084f);
                    var foot=new Vector3(side*R(2.04f,2.48f),R(.22f,.86f),R(-2,2));
                    Oval(foot,new(.47f,.21f,.46f),shale,6);
                    for(int n=0;n<3;n++)
                    {
                        var basePoint=foot+new Vector3(R(-.14f,.14f),.12f,R(-.16f,.16f));
                        Rod(basePoint,basePoint+up*.117f,.082f,.046f,shell,6);
                    }
                    if(j%4==0)
                    {
                        var stem=foot+up*.71f;
                        Rod(foot,stem,.096f,.04f,rust);
                        for(int n=-1;n<=1;n++)
                        {
                            var end=stem+new Vector3(n*.26f,R(.13f,.51f),R(-.19f,.19f));
                            Rod(stem-up*.211f,end,.052f,.019f,new(.54f,.118f,.065f,.38f));
                            Oval(end,one*.046f,flame,6);
                        }
                    }
                }
                for(int slab=0;slab<14;slab++)
                {
                    var skerry=Rad(slab*PI/7)*2.37f;
                    Oval(new(skerry.x,.16f,skerry.y),new(R(.58f,1.04f),R(.31f,.73f),R(.63f,.9f)),Color.Lerp(shale,algae,R(.09f,.52f)),9);
                }
                // Limpets and hanging bladderwrack colonise the broken beams.
                for(int g=0;g<6;g++)
                {
                    int signZ=g<3?1:-1;
                    float run=(g%3-1)*1.54f+.31f*Sin(k*4+g);
                    var hook=new Vector3(run,y+1.31f-Abs(run)*.577f,signZ*2.36f);
                    for(int j=0;j<4;j++)
                    {
                        var a=hook+new Vector3(.092f*Sin(j*1.6f),.056f*Cos(j*1.6f),0);
                        var b=a+forward*(signZ*.061f);
                        Rod(a,b,.058f,.038f,shell,6);
                        Oval(b,new(.029f,.031f,.009f),night,6);
                    }
                    for(int j=0;j<2+(k+g)%3;j++)
                    {
                        var end=hook+new Vector3(.096f*Sin(j*3+g),-.29f,.041f*signZ);
                        Rod(hook,end,.029f,.021f,algae,5,0,.04f);
                        for(int side=-1;side<=1;side+=2)
                        {
                            var leaf=end+new Vector3(.143f*side,-.185f,.025f*signZ);
                            Rod(end,leaf,.067f,.006f,Color.Lerp(algae,shale,.28f),5,.04f,.121f);
                        }
                        hook=end;
                    }
                }
                var tilt=Quaternion.Euler(R(-8,9),R(-22,16)-bank*104,R(4,13)*bank);
                p.y-=R(.32f,.82f);
                for(int i=first;i<points.Count;i++)points[i]=p+tilt*points[i];
            }
        }

        void Reef(bool arch)
        {
            for(int j=0;j<48;j++)
            {
                float a=j*PI/47;
                var p=arch ? new Vector3(Cos(a)*5,Sin(a)*6,R(-.48f,.48f)) :
                    new Vector3(R(-12,12),R(-8,8),R(-4,0));
                float w=arch ? R(.85f,1.92f) : R(1.88f,4.49f);
                Oval(p,new(w,w*1.42f,w),j%4==0?shale:hide,8);
                Rod(p,p+up*R(2,5),.29f,.024f,shale,6);
                if(j%4==0)Oval(p+forward*w,one*.087f,frost,6);
            }
        }

        // Borrow only the original diver's render meshes. No cloned scripts, colliders or network identity.
        readonly List<(Transform source,Transform image)> joints=new();
        Transform copied;
        internal void Mirror(Player.FirstPersonBodyVisuals source,bool freeze)
        {
            if(joints.Count==0)
            {
                if(!source || source.SilhouetteParts==null) return;
                copied=source.transform;
                ink.SetFloat("_Suit",1);
                foreach(var part in source.SilhouetteParts)
                {
                    if(!part || !part.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
                    var image=new GameObject("Outline").transform;
                    image.SetParent(root,false);
                    image.gameObject.AddComponent<MeshFilter>().sharedMesh=filter.sharedMesh;
                    var mr=image.gameObject.AddComponent<MeshRenderer>();
                    mr.sharedMaterial=ink;
                    mr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    joints.Add((part.transform,image));
                }
            }
            else if(freeze || !copied)return;
            var inverse=Quaternion.Inverse(copied.rotation);
            foreach(var (sourcePart,image) in joints)
            {
                if(!sourcePart) continue;
                image.localPosition=inverse*(sourcePart.position-copied.position);
                image.localRotation=inverse*sourcePart.rotation;
                image.localScale=sourcePart.lossyScale;
            }
        }
    }
}

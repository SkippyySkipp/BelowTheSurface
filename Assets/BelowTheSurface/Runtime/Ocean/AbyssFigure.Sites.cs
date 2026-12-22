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
            for(int k=0;k<8;k++)
            {
                var p=Ground(datum,new((k%2==0?1:-1)*R(4.7f,6.4f),0,k/2*6-9));
                float y=R(2.46f,4.1f);
                Block(p+up*(y*.5f-.36f),new(4.46f,y+.72f,3.76f),k%3==0?rust:shale);
                Block(p+up*(y+.22f),new(3.83f,.52f,3.71f),hide);
                Block(p+up*(y+.6f),new(2.21f,.62f,3.71f),hide);
                Block(p+up*(y+.98f),new(1.22f,.34f,3.7f),hide);
                for(int side=-1;side<2;side+=2)
                {
                    Block(p+new Vector3(1.18f*side,y+.57f,0),new(2.96f,.27f,4.57f),night,-side*29);
                    for(int j=-1;j<=1;j+=2)
                    {
                        var frame=p+new Vector3(1.25f*j,1.55f,side*1.9f);
                        Block(frame,new(.96f,1.29f,.14f),night);
                        for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)
                            Block(frame+new Vector3(.2f*x,.26f*z,side*.08f),new(.34f,.47f,.04f),new(.54f,.227f,.046f,3));
                        Block(p+new Vector3(2.24f*side,1.51f,1.11f*j),new(.07f,1,.65f),new(.44f,.184f,.04f,3));
                    }
                    Block(p+new Vector3(0,.94f,1.94f*side),new(.99f,2.04f,.13f),night);
                }
                Block(p+new Vector3(-1.39f,y+1,-.86f),new(.54f,2.12f,.62f),hide);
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

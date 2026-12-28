using UnityEngine;
using BelowTheSurface.Ocean;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        sealed class FulmarView
        {
            internal readonly Vector3 at;
            readonly Transform origin;
            readonly Transform[] flags=new Transform[3],line=new Transform[2];
            readonly int[] fitted={0,0};
            readonly bool headless;
            Transform bogie,fragile,wander,span;
            readonly Transform[] posts=new Transform[5];
            readonly Inkwash[] pack=new Inkwash[3];
            int braced=-1,glassRoute,glassBay,glassPillars;
            Mesh shield;
            Material pane;

            internal FulmarView(Transform root,FulmarLine track,bool server)
            {
                at=track.at;headless=server;
                origin=NewPart("Fulmar Sound",root,Vector3.zero);
                origin.SetPositionAndRotation(at,Quaternion.identity);
                for(int i=0;i<3;i++)
                {
                    var tower=NewPart("Anchor",origin,track.Anchor(i)-at);
                    Tower(tower,i);
                    if(!server)flags[i]=FoundryPart("FulmarFlag",tower,Vector3.up*.207f);
                }
                if(server)return;
                bogie=NewPart("Freight",origin,Vector3.zero);
                FoundryPart("FulmarRunner",bogie,Vector3.zero);
                fragile=FoundryPart("FulmarFragile",bogie,Vector3.down*1.071f);
            }
            void Tower(Transform tower,int type)
            {
                Block(tower,new Vector3(0,-30.321f,0),new Vector3(3.26f,55.73f,3.243f));
                Block(tower,new Vector3(0,-1.188f,0),new Vector3(1.049f,2.488f,.545f));
                if(headless)return;
                FoundryPart("FulmarTower",tower,Vector3.zero);
                FoundryPart("FulmarCrag",tower,Vector3.down*2.424f).localRotation=Quaternion.Euler(0,type*63,0);
                for(int j=0;j<3;j++)
                {
                    var colony=FoundryPart(j==1?"LacewingRose":"LacewingGold",tower,new Vector3(j-.95f,-3.123f-j*.271f,1.681f));
                    colony.localRotation=Quaternion.Euler(44,0,31*(j-1));
                    colony.localScale=Vector3.one*.694f;
                }
            }
            void Cable(FulmarLine lineData,int i)
            {
                int design=!lineData.Installed(i)?0:lineData.Gentle(i)?2:1;
                if(fitted[i]==design)return;
                fitted[i]=design;
                if(line[i])RemoveWatchPart(line[i]);
                if(design==0)return;
                var section=line[i]=NewPart("Wire rope",origin,Vector3.zero);
                if(design==2)
                {
                    var middle=lineData.Cable(i,.5f)-at;
                    Tower(NewPart("Fairlead",section,lineData.Fairlead(i)-at),3+i);
                    if(!headless)FoundryPart("TernGuide",section,middle);
                }
                if(headless)return;
                var start=lineData.Anchor(i);
                for(int j=1;j<=12;j++)
                {
                    var end=lineData.Cable(i,j/12f);
                    var cable=NewPart("Braided steel",section,start-at);
                    cable.localRotation=Quaternion.FromToRotation(Vector3.up,(end-start).normalized);
                    cable.localScale=new Vector3(2,(end-start).magnitude+.01f,2);
                    FoundryPart("SemaphoreCord",cable,Vector3.zero);
                    start=end;
                }
            }
            static Mesh Sleeve()
            {
                // A double-sided hollow tube along X, curved right through the sill.
                const int count=88;
                var points=new Vector3[2*(count+1)];
                var indices=new int[12*count];
                for(int i=0;i<=count;i++)
                {
                    float a=i*2*Mathf.PI/count;
                    var offset=new Vector3(0,1.196f+1.497f*Mathf.Cos(a),1.497f*Mathf.Sin(a));
                    int k=2*i;
                    points[k]=offset+Vector3.left*3;points[k+1]=offset+Vector3.right*3;
                    if(i==count)continue;
                    int j=i*12;
                    indices[j]=indices[j+8]=k;indices[j+1]=indices[j+7]=k+2;indices[j+2]=indices[j+6]=k+1;
                    indices[j+3]=indices[j+11]=k+1;indices[j+4]=indices[j+10]=k+2;indices[j+5]=indices[j+9]=k+3;
                }
                var normals=new Vector3[points.Length];
                for(int i=0;i<normals.Length;i++)normals[i]=new Vector3(0,points[i].y-1.196f,points[i].z).normalized;
                return new Mesh{name="Rolled viewing glass",vertices=points,normals=normals,triangles=indices};
            }
            void Enclose(FulmarLine g)
            {
                glassRoute=g.route;glassBay=g.bay;glassPillars=g.pillars;
                span=NewPart("Glass Mile",origin,g.Aisle-at);
                Block(span,new Vector3(0,-.102f,0),new Vector3(36,.204f,2.612f));
                Block(span,new Vector3(0,2.657f,0),new Vector3(36,.165f,2.531f));
                for(int s=-1;s<=1;s+=2)
                    Block(span,new Vector3(0,1.218f,1.331f*s),new Vector3(36,2.72f,.114f));
                if(headless)return;
                shield=Sleeve();
                pane=new Material(Resources.Load<Shader>("Haven/Glazing"));
                var props=new MaterialPropertyBlock();
                props.SetFloat("_DryGlass",2);
                for(int j=0;j<6;j++)
                {
                    var bay=NewPart("Viewing bay",span,new Vector3(6*j-15,0,0));
                    FoundryPart("KingfisherBed",bay,Vector3.zero);
                    FoundryPart(j==0?"KingfisherLock":"KingfisherRib",bay,Vector3.left*3);
                    if(j==5)FoundryPart("KingfisherLock",bay,Vector3.right*3);
                    if(j!=g.bay)FoundryPart("KingfisherRib",bay,Vector3.zero);
                    bay.gameObject.AddComponent<MeshFilter>().sharedMesh=shield;
                    var glass=bay.gameObject.AddComponent<MeshRenderer>();
                    glass.sharedMaterial=pane;
                    glass.SetPropertyBlock(props);
                    glass.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                for(int j=0;j<7;j++)if(g.Support(j))FoundryPart("KingfisherBrace",span,Vector3.right*(j*6-18));
                wander=NewPart("Passage",span,Vector3.zero);
                if(g.route==0)
                {
                    for(int j=0;j<3;j++)
                    {
                        pack[j]=new Inkwash(wander);
                        pack[j].root.localScale=Vector3.one*(1.195f+.226f*j);
                    }
                }
                else for(int j=0;j<14;j++)
                {
                    float x=j*2.55f-16.43f;
                    var ledge=NewPart("Ledge",wander,new Vector3(x,.398f+Mathf.Sin(j*3.56f)*.241f,-2.066f));
                    FoundryPart("FulmarFragile",ledge,Vector3.zero);
                    FoundryPart(j%2==0?"LacewingRose":"LacewingGold",ledge,Vector3.up*.116f).localRotation=Quaternion.Euler(9,j*31,0);
                    FoundryPart("KingfisherBrace",ledge,Vector3.zero).localScale=new Vector3(.42f,1,.29f);
                }
            }
            internal void Show(FulmarLine g,float range,float time)
            {
                for(int j=0;j<2;j++)Cable(g,j);
                // A rollback or later join can replace the proof at the
                // same canyon anchor. Retire its old dry floor synchronously.
                if(span && (!g.open || glassRoute!=g.route || glassBay!=g.bay || glassPillars!=g.pillars))
                    RemoveGlass();
                if(g.open && !span)Enclose(g);
                if(headless)return;
                for(int j=0;j<3;j++)flags[j].gameObject.SetActive(g.Surveyed(j));
                bogie.gameObject.SetActive(g.Busy);
                if(g.Busy)
                {
                    float t=g.Position(FulmarLine.Clock);
                    var mark=g.Cable(g.leg,t);
                    var tangent=g.Cable(g.leg,Mathf.Min(1,t+.011f))-g.Cable(g.leg,Mathf.Max(0,t-.011f));
                    bogie.position=mark;
                    bogie.rotation=Quaternion.Euler(0,Mathf.Atan2(-tangent.z,tangent.x)*Mathf.Rad2Deg,
                        g.Snag(FulmarLine.Clock)?Mathf.Sin(time*7)*12:Mathf.Sin(time*3.823f)*2.06f);
                    fragile.gameObject.SetActive(g.freight==3);
                }
                int beams=g.open?0:g.pillars+32*g.route;
                if(braced!=beams)
                {
                    braced=beams;
                    for(int j=0;j<5;j++)
                    {
                        if(posts[j])RemoveWatchPart(posts[j]);
                        if(g.open || !g.Support(j+1))continue;
                        posts[j]=FoundryPart("KingfisherBrace",origin,g.Aisle-at+Vector3.right*(6*j-12));
                        foreach(var mesh in posts[j].GetComponentsInChildren<MeshRenderer>())
                        {
                            var props=new MaterialPropertyBlock();
                            mesh.GetPropertyBlock(props);
                            props.SetVector("_Petrel",new Vector4(0,0,0,26));SaltglassFinish.Apply(mesh,props);
                        }
                    }
                }
                if(!wander || range>92*92 || g.route!=0)return;
                for(int i=0;i<3;i++)
                {
                    float a=.157f*time+.596f*i;
                    var q=g.Aisle+new Vector3(20.634f*Mathf.Sin(a),2.921f+.86f*Mathf.Sin(3*a+i),4.86f+1.294f*Mathf.Cos(a));
                    pack[i].Swim(q,new Vector3(20.634f*Mathf.Cos(a),2.58f*Mathf.Cos(3*a+i),-1.294f*Mathf.Sin(a)),time+.629f*i);
                }
            }
            void RemoveGlass()
            {
                for(int i=0;i<pack.Length;i++){pack[i]?.Remove();pack[i]=null;}
                if(shield)Destroy(shield);
                if(pane)Destroy(pane);
                if(span)RemoveWatchPart(span);
                shield=null;pane=null;span=wander=null;
            }
            internal void Remove()
            {
                RemoveGlass();
                RemoveWatchPart(origin);
            }
        }
    }
}

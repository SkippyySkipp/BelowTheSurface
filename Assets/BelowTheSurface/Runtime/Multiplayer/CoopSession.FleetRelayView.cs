using System.Collections.Generic;
using BelowTheSurface.Ocean;
using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        sealed partial class PilotStage
        {
            int bill;
            Mesh banks;
            Material whitecaps,binding;
            LineRenderer[] combers;
            Transform rig,hoist,load,straps;
            Transform[] cases;

            void RigRelay(Channel r)
            {
                bill=r.manifest;
                banks=Mangroves(r);
                rig=NewPart("Offshore transfer",room,r.Deck+Vector3.up*.82f);
                FoundryPart("StillwaterPontoon",rig,Vector3.zero);
                var crane=NewPart("Freight davit",rig,new Vector3(-r.DeckSide*1.93f,0,.82f));
                crane.localRotation=Quaternion.Euler(0,90*r.DeckSide,0);
                FoundryPart("SluiceHoist",crane,Vector3.zero);
                FoundryPart("SluiceReel",crane,Vector3.up*2.253f);
                hoist=FoundryPart("SluiceBasket",crane,new Vector3(0,.2f,-.46f));
                var keeper=NewPart("Deckhand",rig,new Vector3(-r.DeckSide*.82f,0,-.69f));
                keeper.localRotation=Quaternion.Euler(0,-r.DeckSide*68,0);
                FoundryPart("StillwaterKeeper",keeper,Vector3.zero);
                FoundryPart("StillwaterHelmet",keeper,Vector3.up*1.47f);
                FoundryPart("SiskinGuide",keeper,Vector3.zero);
                TintStudy(keeper,51);
                FoundryPart("GuillemotBench",rig,new Vector3(r.DeckSide*1.46f,0,1.1f));
                for(int i=0;i<3;i++)FoundryPart("HalcyonCase",rig,new Vector3(r.DeckSide*(.61f+.78f*(i%2)),.36f*(i/2),-1.58f))
                    .localRotation=Quaternion.Euler(0,93+i*4,0);

                load=NewPart("Stern freight",room,Vector3.zero);
                cases=new Transform[3];
                for(int i=0;i<3;i++)
                {
                    var crate=FoundryPart("HalcyonCase",load,new Vector3((i-1)*.51f,0,0));
                    crate.localScale=Vector3.one*.72f;
                    crate.localRotation=Quaternion.Euler(0,90,0);
                    cases[i]=crate;
                }
                binding=ThreadColor(new Color(1,.59f,.12f,1.41f));
                straps=NewPart("Storm lashings",load,Vector3.zero);
                for(int i=-1;i<=1;i+=2)
                {
                    var strap=FineLine(straps,binding,.056f,4);
                    strap.SetPosition(0,new Vector3(-.85f,-.14f,i*.25f));
                    strap.SetPosition(1,new Vector3(-.69f,.35f,i*.25f));
                    strap.SetPosition(2,new Vector3(.69f,.35f,-i*.25f));
                    strap.SetPosition(3,new Vector3(.85f,-.14f,-i*.25f));
                }
                whitecaps=ThreadColor(new Color(.78f,.947f,.893f,.84f));
                whitecaps.SetFloat("_SeaFoam",1);
                combers=new LineRenderer[3];
                for(int i=0;i<3;i++)
                {
                    var crest=combers[i]=FineLine(room,whitecaps,1.36f,23);
                    crest.alignment=LineAlignment.TransformZ;
                    crest.transform.localRotation=Quaternion.Euler(90,0,0);
                    crest.widthCurve=new AnimationCurve(new Keyframe(0,.03f),new Keyframe(.28f,1),
                        new Keyframe(.53f,.58f),new Keyframe(.78f,.97f),new Keyframe(1,.03f));
                }
            }

            void SampleRelay(Channel r,Transform ship,int hull)
            {
                var spot=r.World(r.Deck);
                var water=WaterHeightSampler.Sample(spot);
                spot.y=water.height+.82f;
                rig.SetPositionAndRotation(spot,Quaternion.FromToRotation(Vector3.up,water.normal)*r.Frame);
                hoist.localPosition=new Vector3(0,r.serviced?1.52f:.54f+.34f*Sin(r.timer*1.78f),-.46f);
                load.SetPositionAndRotation(ship.TransformPoint(new Vector3(0,hull==5?.98f:1.21f,2.49f)),ship.rotation);
                straps.gameObject.SetActive(r.lashed && r.intact>0);
                for(int i=0;i<3;i++)cases[i].gameObject.SetActive(i<r.intact);
                // Crests travel in the very same coordinate frame as the beam current.
                float first=30+Repeat(2-r.WavePhase(Vector3.forward*30),8);
                for(int i=0;i<3;i++)
                {
                    var line=combers[i];
                    float center=first+8*i;
                    float fade=Min(InverseLerp(30,33,center),InverseLerp(54,51,center));
                    line.widthMultiplier=1.41f*fade;
                    for(int j=0;j<23;j++)
                    {
                        float x=(j-11)*.858f;
                        var p=new Vector3(x,0,center-.24f*x*r.Tack+.244f*Sin(x*1.27f+center));
                        p.y=WaterHeightSampler.Sample(r.World(p)).height-r.home.y+.064f+.025f*Sin(4*x+center);
                        line.SetPosition(j,new Vector3(p.x,p.z,-p.y));
                    }
                }
            }

            // One terrain draw for both tidal banks, prop roots, bark and canopies.
            // The submerged skirt meets the local bed even where the shelf falls away.
            Mesh Mangroves(Channel r)
            {
                var points=new List<Vector3>(72000);
                var paint=new List<Color>(72000);
                var tris=new List<int>(217000);
                var random=new System.Random(r.manifest);
                float Range(float a,float b)=>Lerp(a,b,(float)random.NextDouble());
                Vector3 Ray(float a)=>new Vector3(Cos(a),0,Sin(a));
                void Join(int n)
                {
                    int start=points.Count-2*n;
                    for(int k=0;k<n;k++)
                    {
                        int a=start+k,b=start+(k+1)%n;
                        tris.Add(a);tris.Add(a+n);tris.Add(b);
                        tris.Add(b);tris.Add(a+n);tris.Add(b+n);
                    }
                }
                void Ring(Vector3 at,float radius,Color tint,int sides,bool join)
                {
                    for(int i=0;i<sides;i++)
                    {
                        var offset=Ray(i*(2*PI/sides));
                        points.Add(at+offset*(radius*Range(.83f,1.15f)));paint.Add(tint);
                    }
                    if(join)Join(sides);
                }
                void Branch(Vector3 foot,Vector3 bend,Vector3 end,float width)
                {
                    Ring(foot,width,new Color(.125f,.052f,.027f,-1),7,false);
                    Ring(bend,width*.73f,new Color(.253f,.114f,.049f,-1),7,true);
                    Ring(end,width*.53f,new Color(.16f,.061f,.029f,-1),7,true);
                }
                void Leaves(Vector3 center,float radius)
                {
                    var green=Color.Lerp(new Color(.023f,.104f,.043f,-1),new Color(.155f,.338f,.056f,-1),Range(0,1));
                    var up=Vector3.up*radius;
                    Ring(center-up*.44f,.004f,green*.37f+new Color(0,0,0,-1),8,false);
                    Ring(center-up*.16f,radius*.93f,green*.67f,8,true);
                    Ring(center+up*.13f,radius,green,8,true);
                    Ring(center+up*.41f,radius*.67f,green*1.18f,8,true);
                    Ring(center+up*.57f,.004f,green*1.42f,8,true);
                    // Break up the silhouette with sprays of pointed, folded
                    // leaves. Each midrib grows out of the shadowed inner crown.
                    for(int j=0;j<17;j++)
                    {
                        float phase=j*2.39996f+Range(-.14f,.14f);
                        var d=Ray(phase);
                        var v=Ray(phase+PI*.5f);
                        float tier=Range(-.23f,.49f);
                        var b=center+up*tier+d*(radius*(.63f-Abs(tier)*.42f));
                        var leader=d*Range(.43f,.71f)*radius+up*Range(-.14f,.22f);
                        for(int s=-1;s<=1;s++)
                        {
                            var mid=leader*.72f+v*(.146f*radius*s);
                            var width=v*(.103f*radius);
                            int n=points.Count;
                            points.Add(b);points.Add(b+mid*.64f-width);points.Add(b+mid*.64f+up*.082f);
                            points.Add(b+mid*.64f+width);points.Add(b+mid*1.15f+up*Range(-.09f,.079f));
                            float sun=Range(.81f,1.42f);
                            for(int t=0;t<5;t++)
                            {
                                var color=green*((t==0?.44f:t==2?1.3f:t==4?1.16f:.92f)*sun);
                                color.a=-1;paint.Add(color);
                            }
                            // A second set of vertices keeps the normals on
                            // opposite faces from cancelling during smoothing.
                            for(int t=0;t<5;t++)
                            {
                                points.Add(points[n+t]);paint.Add(paint[n+t]*.72f);
                            }
                            for(int t=0;t<2;t++)
                            {
                                int a=n+1+t,c=a+1;
                                tris.Add(n);tris.Add(c);tris.Add(a);
                                tris.Add(a);tris.Add(c);tris.Add(n+4);
                                tris.Add(n+5);tris.Add(a+5);tris.Add(c+5);
                                tris.Add(c+5);tris.Add(a+5);tris.Add(n+9);
                            }
                        }
                    }
                }
                // Group wet shale, mussel stones and salt grass into little
                // crescents in the lee of the roots. Bury the outer row at low tide.
                void Outcrop(Vector3 at,float size,Vector3 drift)
                {
                    float turn=Atan2(drift.z,drift.x);
                    for(int j=0;j<7;j++)
                    {
                        float w=size*(j==0?1:Range(.13f,.6f));
                        var foot=at+drift*(j==0?0:size*Range(-1.45f,1.7f))+Ray(j)*size*.43f;
                        var crest=foot+Vector3.up*w*Range(.51f,1.18f);
                        var tint=Color.Lerp(new Color(.132f,.113f,.094f,.08f),new Color(.078f,.135f,.137f,.1f),Range(0,1));
                        int first=points.Count;
                        Ring(foot-Vector3.up*.27f,w*.77f,tint*.55f,9,false);
                        Ring(foot,w,tint*.81f,9,true);
                        Ring(Vector3.Lerp(foot,crest,.68f)+drift*(.16f*w),w*.78f,tint,9,true);
                        Ring(crest+drift*(.22f*w),w*.51f,tint*1.18f,9,true);
                        Ring(crest+drift*(.23f*w)+Vector3.up*w*.072f,.0001f,tint,9,true);
                        for(int i=first;i<points.Count;i++)
                        {
                            Vector3 p=points[i]-foot;
                            points[i]=foot+drift*(p.x*1.18f)+Vector3.up*p.y+Ray(turn+PI*.5f)*(p.z*.69f);
                        }
                    }
                    for(int j=0;j<33;j++)
                    {
                        float a=j*2.4f+Range(-.2f,.2f);
                        var d=Ray(a);
                        var root=at+drift*Range(-.55f,.55f)+d*Range(.1f,.27f)-Vector3.up*.11f;
                        var along=d*Range(.16f,.49f);
                        var up=Vector3.up*Range(.42f,.84f);
                        var width=Ray(a+PI*.5f)*Range(.018f,.061f);
                        var mid=root+along*.38f+up*.81f;
                        var tip=root+up+along;
                        var color=Color.Lerp(new Color(.066f,.174f,.033f,-1),new Color(.314f,.41f,.087f,-1),Range(0,1));
                        for(int side=-1;side<=1;side+=2)
                        {
                            int n=points.Count;
                            points.Add(root);points.Add(mid-width*side);points.Add(mid+width*side);points.Add(tip);
                            paint.Add(new Color(.031f,.064f,.021f,-1));paint.Add(color);paint.Add(color*.79f);paint.Add(color*1.34f);
                            tris.Add(n);tris.Add(n+1);tris.Add(n+2);
                            tris.Add(n+2);tris.Add(n+1);tris.Add(n+3);
                        }
                    }
                }
                void Tree(Vector3 baseAt,float height)
                {
                    var neck=baseAt+Vector3.up*height*.47f+Ray(Range(0,6))*.26f;
                    var head=baseAt+Vector3.up*height+Ray(Range(0,6))*.42f;
                    Branch(baseAt-Vector3.up*.29f,neck,head,.27f);
                    for(int j=0;j<8;j++)
                    {
                        var toward=Ray(j*PI/4+Range(-.38f,.38f))*Range(.52f,1.7f);
                        var knee=baseAt+toward*.93f+Vector3.up*Range(.43f,.89f);
                        var elbow=baseAt+toward*.68f+Vector3.up*Range(.97f,1.52f)+Ray(j+1)*.19f;
                        var foot=baseAt+toward*1.15f-Vector3.up*.68f;
                        var wood=new Color(.226f,.097f,.039f,-1);
                        float width=Range(.078f,.16f);
                        Ring(foot,width*1.32f,wood*.55f,8,false);
                        Ring(Vector3.Lerp(foot,knee,.77f),width*.82f,wood*.72f,8,true);
                        Ring(knee,width*.64f,wood,8,true);
                        Ring(elbow,width*.86f,wood*1.17f,8,true);
                        Ring(Vector3.Lerp(neck,head,Range(0,.18f)),width*1.1f,wood*.62f,8,true);
                        if(j%3!=1)Branch(foot+Ray(j)*.48f,knee+Ray(j)*.22f,elbow,.077f);
                        var reach=Ray(j*2.4f)*Range(.82f,1.68f);
                        var tip=head+reach+Vector3.up*Range(-.45f,.47f);
                        Branch(neck,head+reach*.72f-Vector3.up*.64f,tip,.115f);
                        Leaves(tip,Range(.76f,1.28f));
                        Leaves(tip+reach*.58f-Vector3.up*.23f,Range(.39f,.76f));
                    }
                    Leaves(head+Vector3.up*.31f,1.49f);
                }
                for(int side=-1;side<=1;side+=2)
                {
                    var center=r.Bank(side);
                    for(int row=0;row<6;row++)
                    {
                        const int count=68;
                        for(int j=0;j<count;j++)
                        {
                            float a=2*PI*j/count;
                            float radius=row switch{0=>5.12f,1=>4.27f,2=>3.18f,3=>2.43f,4=>1.16f,_=>.003f};
                            var offset=Ray(a)*(radius*(1+.083f*Sin(5*a+side)+.049f*Cos(3*a)+.033f*Sin(12*a+side)));
                            offset.z*=1.25f;
                            var p=center+offset;
                            var world=r.World(p);
                            p.y=row==0?Min(-2.34f,Seafloor.Height(world)-r.home.y-.42f):
                                (row switch{1=>-1.86f,2=>-.26f,3=>.19f,4=>.37f,_=>.46f})+.092f*Sin(3*a+row);
                            var mud=Seafloor.BedColor(r.World(p),row<=1?.3f:.87f);
                            float cover=(row<2?1:row==2?.58f:row==3?.45f:.18f)*(.91f+.09f*Cos(9*a));
                            points.Add(p);paint.Add(new Color(mud.r*cover,mud.g*cover,mud.b*cover*.81f,mud.a));
                        }
                        if(row!=0)Join(count);
                    }
                    for(int i=0;i<8;i++)
                    {
                        float a=2.4f*i+Range(-.18f,.18f)+side;
                        var p=Ray(a)*Range(1.78f,2.54f);
                        p.z*=1.25f;
                        p.y=Range(-.065f,.173f);
                        Outcrop(center+p,Range(.18f,.47f),Ray(a+PI*.5f));
                    }
                    Tree(center+new Vector3(-side*.49f,0,-1.74f),Range(3.3f,4.22f));
                    Tree(center+new Vector3(side*1.46f,0,.36f),Range(4.36f,5.13f));
                    Tree(center+new Vector3(-side*.76f,0,1.75f),Range(2.97f,3.95f));
                }
                var mesh=new Mesh{name="Mangrove cut",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
                mesh.SetVertices(points);mesh.SetColors(paint);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();
                var grove=NewPart(mesh.name,room,Vector3.zero).gameObject;
                grove.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=grove.AddComponent<MeshRenderer>();
                renderer.enabled=Seafloor.UseBedMaterial(renderer);
                var tidal=new MaterialPropertyBlock();
                renderer.GetPropertyBlock(tidal);
                tidal.SetVector("_BTS_Mangrove",new Vector4(r.home.y,1,0,0));
                renderer.SetPropertyBlock(tidal);
                return mesh;
            }
        }
    }
}

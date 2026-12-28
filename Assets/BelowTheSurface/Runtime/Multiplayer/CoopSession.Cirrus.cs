using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        internal sealed partial class PackVista
        {
            Transform hero,balloon,boat,lift,blocks,storm,filter,lightRig,gate;
            readonly Transform[] players=new Transform[3],jointed=new Transform[14],halls=new Transform[3];
            readonly Transform[] passengers=new Transform[12],sleeper=new Transform[4];
            Light lamp;
            Material skin,glaze,surge;
            Mesh finback,curtain;
            Light keyLight,rimLight;
            int lastCut=-1,reelVersion=-1;
            float playhead;
            internal string Subtitle { get; private set; }
            void Pane(Transform house)
            {
                if(!curtain)
                {
                    const int count=128;
                    var vertices=new Vector3[2*count];
                    var normals=new Vector3[vertices.Length];
                    var faces=new int[count*6];
                    for(int j=0;j<count;j++)
                    {
                        float turn=2*Mathf.PI*j/count;
                        int a=j*2,b=(a+2)%vertices.Length;
                        var radial=new Vector3(Mathf.Sin(turn),0,Mathf.Cos(turn));
                        normals[a]=normals[a+1]=radial;
                        vertices[a]=radial*1.337f-Vector3.up*.5f;
                        vertices[a+1]=radial*1.337f+Vector3.up*.5f;
                        faces[6*j]=a;faces[6*j+1]=b;faces[6*j+2]=b+1;
                        faces[6*j+3]=b+1;faces[6*j+4]=a+1;faces[6*j+5]=a;
                    }
                    curtain=new Mesh{name="Rotunda bent glass",vertices=vertices,normals=normals,triangles=faces};
                    curtain.RecalculateBounds();curtain.UploadMeshData(true);
                }
                var pane=NewPart("Curved viewing glass",house,Vector3.up*1.248f);
                pane.localScale=new Vector3(1,2.052f,1);
                pane.gameObject.AddComponent<MeshFilter>().sharedMesh=curtain;
                pane.gameObject.AddComponent<MeshRenderer>();
                Window(pane);
                glaze.SetFloat("_ShowBubbles",1);
            }
            float shift;
            void DisposeSet()
            {
                if(sandbar)Destroy(sandbar);
                if(skin)Destroy(skin);
                if(finback)Destroy(finback);
                if(curtain)Destroy(curtain);
                if(surge)Destroy(surge);
                if(glaze)Destroy(glaze);
            }
            void Sea(float height)
            {
                var plane=GameObject.CreatePrimitive(PrimitiveType.Quad);
                plane.GetComponent<Collider>().enabled=false;
                filter=plane.transform;
                filter.SetParent(space,false);filter.localPosition=Vector3.up*height;
                filter.localRotation=Quaternion.Euler(90,0,0);
                filter.localScale=Vector3.one*49;
                surge=new Material(Resources.Load<Shader>("Haven/SlackWater"));
                plane.GetComponent<MeshRenderer>().sharedMaterial=surge;
            }
            void Window(Transform shell)
            {
                if(!glaze)glaze=new Material(Resources.Load<Shader>("Haven/Glazing"));
                foreach(var r in shell.GetComponentsInChildren<MeshRenderer>())
                {
                    var slots=r.sharedMaterials;
                    for(int j=0;j<slots.Length;j++)slots[j]=glaze;
                    r.sharedMaterials=slots;
                }
            }
            Transform Pod(float size)
            {
                if(!finback)
                {
                    finback=Cetaceans.Read("Humpback",14);
                    finback.UploadMeshData(true);
                    skin=new Material(Resources.Load<Shader>("Cetaceans/Skin"));
                    foreach(string map in new[]{"Skin","Normal","Finish"})skin.SetTexture("_"+map,Resources.Load<Texture2D>("Cetaceans/Humpback"+map));
                }
                var t=NewPart("Whale",space,Vector3.zero);
                t.gameObject.AddComponent<MeshFilter>().sharedMesh=finback;
                t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=skin;
                t.localScale=Vector3.one*(size*.411f);
                t.localRotation=Quaternion.Euler(0,112,0);
                return t;
            }
            void Fauna()
            {
                var mantle=players[0]=NewPart("Cuttlefish",space,Vector3.zero);
                Fit("SepiaMantle",mantle,Vector3.zero);
                for(int j=0;j<10;j++)
                {
                    int s=j%2==0?-1:1;
                    int line=j/2%4;
                    var arm=jointed[j]=NewPart("Arm",mantle,new Vector3(s*(.044f+.042f*line),(line-1.5f)*.036f,.342f));
                    arm.localScale=new Vector3(s,1,1);
                    Fit(j<8?"SepiaArm":"SepiaFeeler",arm,Vector3.zero);
                }
                TintStudy(mantle,34);
                mantle.localScale=Vector3.one*1.941f;
                var ray=players[1]=NewPart("Ray",space,Vector3.zero);
                Fit("SkateBody",ray,Vector3.zero);
                for(int j=0;j<2;j++)
                {
                    var wing=jointed[10+2*j]=NewPart("Wing",ray,Vector3.zero);
                    wing.localScale=new Vector3(1-2*j,1,1);
                    Fit("SkateRoot",wing,Vector3.zero);
                    var tip=jointed[11+2*j]=NewPart("Wingtip",wing,Vector3.right*.736f);
                    Fit("SkateTip",tip,Vector3.zero);
                }
                ray.localScale=Vector3.one*1.38f;
                players[2]=Pod(.831f);
            }
            Mesh sandbar;
            // The backlot, migration route and stations use the same floor as
            // their plants. Keep the centre low for the camera and the skiff.
            float SandLevel(float x,float z)
            {
                float depth=game==9?-1.67f:-1.595f;
                float lip=Mathf.SmoothStep(0,1,Mathf.Max(Mathf.Abs(x)*.24f,Mathf.Abs(z)*.33f)-.64f);
                float bank=.168f*Mathf.Sin(.87f*x+.33f*z)+.159f*Mathf.Sin(1.42f*z-.53f*x);
                float ripple=.024f*Mathf.Sin(7.41f*z-1.36f*x+1.04f*Mathf.Cos(x*2.1f+z));
                float outer=Mathf.Max(0,Mathf.Sqrt(x*x+z*z)-8.5f);
                return depth+ripple+.028f*Mathf.Sin(3.62f*x+2.48f*z)+lip*(bank+.081f)-.019f*outer*outer;
            }
            void SandShelf()
            {
                const int nx=152,nz=112;
                var points=new Vector3[(nx+1)*(nz+1)];
                var uv=new Vector2[points.Length];
                var surface=new Vector2[points.Length];
                var color=new Color32[points.Length];
                var faces=new int[nx*nz*6];
                // Put most vertices under the subject. The skirt drops away
                // beyond the station and never exposes the edge of a tile.
                float Edge(float k,float span)
                {
                    float fall=Mathf.Max(0,(Mathf.Abs(k)-.75f)*4);
                    return k*span+Mathf.Sign(k)*fall*fall*15;
                }
                for(int v=0,i=0;v<=nz;v++)
                for(int u=0;u<=nx;u++,i++)
                {
                    float x=Edge(2f*u/nx-1,10.5f),z=Edge(2f*v/nz-1,8.5f);
                    float y=SandLevel(x,z);
                    points[i]=new Vector3(x,y,z);
                    uv[i]=new Vector2(x*.119f,z*.119f);
                    float wash=.5f+.5f*Mathf.Sin(1.28f*x+.75f*z+Mathf.Sin(1.43f*z));
                    surface[i]=new Vector2(4,wash);
                    float shade=game==9?Mathf.Clamp01(1-Mathf.Abs(z+.306f*x)/1.34f):
                        Mathf.Clamp01(1-Mathf.Abs(z-2.6f)/1.43f)*.5f;
                    byte occlusion=(byte)(238+14*wash-91*shade);
                    color[i]=new Color32(occlusion,occlusion,occlusion,255);
                    if(u==nx || v==nz)continue;
                    int k=(v*nx+u)*6,j=i+nx+1;
                    faces[k]=i;faces[k+1]=j;faces[k+2]=i+1;
                    faces[k+3]=i+1;faces[k+4]=j;faces[k+5]=j+1;
                }
                // Saltglass reads baked lamp bounce in TEXCOORD2. An
                // unlit surface needs a separate, explicitly dark stream.
                sandbar=new Mesh{name="Rippled channel",vertices=points,uv=uv,uv2=surface,
                    uv3=new Vector2[points.Length],colors32=color,triangles=faces};
                sandbar.RecalculateNormals();
                sandbar.RecalculateTangents();
                sandbar.RecalculateBounds();
                sandbar.UploadMeshData(true);
                var bottom=NewPart("Sand and shell grit",blocks,Vector3.zero);
                bottom.gameObject.AddComponent<MeshFilter>().sharedMesh=sandbar;
                bottom.gameObject.AddComponent<MeshRenderer>().sharedMaterial=Resources.Load<Material>("Haven/Saltglass");
                TintStudy(bottom,60);
            }
            void Outcrop(Transform parent,float x,float z,float scale,float yaw,bool tall)
            {
                var basePoint=new Vector3(x,SandLevel(x,z)-.055f*scale,z);
                var group=NewPart("Basalt and sea grass",parent,basePoint);
                group.localRotation=Quaternion.Euler(0,yaw,0);
                group.localScale=Vector3.one*scale;
                for(int k=0;k<4;k++)
                {
                    float step=k==0?0:k==1?-.46f:k==2?.48f:.76f;
                    float size=k==0?.96f:k==1?.62f:k==2?.43f:.238f;
                    Vector3 foot=group.localRotation*new Vector3(step,0,k==0?0:k==1?.04f:-.166f)*scale;
                    float h=SandLevel(x+foot.x,z+foot.z)-basePoint.y;
                    var point=Quaternion.Inverse(group.localRotation)*(foot+Vector3.up*h)/scale;
                    var rock=Fit("HarpStone",group,point-Vector3.up*.09f*size,size,73*k+yaw);
                    rock.localScale=new Vector3(size,size*(tall?1.15f:.773f),size*.938f);
                    TintStudy(rock,32);
                }
                var spray=Fit(tall?"CormorantKelp":"HarpFlutes",group,new Vector3(-.09f,.027f,.07f),tall?.91f:.57f,123);
                TintStudy(spray,tall?37:31);
            }
            void ChannelSet()
            {
                SandShelf();
                if(game==8)
                {
                    // Keep the sightline between the dolly and the subject open.
                    Outcrop(blocks,-4.89f,1.23f,1.476f,65,true);
                    Outcrop(blocks,-4.31f,.362f,.812f,127,false);
                    Outcrop(blocks,4.55f,1.724f,.937f,193,true);
                    return;
                }
                bool rail=game==9;
                for(int i=0;i<5;i++)
                {
                    float x=(i-2)*(rail?3.61f:2.56f)+.28f*Mathf.Cos(i*2.8f);
                    float z=rail?4.71f+1.11f*Mathf.Cos(i):3.63f+.627f*Mathf.Sin(i*2.345f);
                    Outcrop(blocks,x,z,.88f+.49f*Mathf.Cos(i*2.54f),33+37*i,i%3!=1);
                    if(i%2==0)
                    {
                        var fan=Fit("NacreFan",blocks,new Vector3(x,SandLevel(x,z)-.04f,z),
                            .944f+.22f*Mathf.Sin(i*2.536f),23*i-37);
                        TintStudy(fan,33);
                    }
                    if(game==1)
                    {
                        z=-3.59f+.353f*Mathf.Sin(i);
                        var plant=Fit(i%2==0?"NacreFan":"CormorantKelp",blocks,new Vector3(x,SandLevel(x,z)-.042f,z),
                            i==2?.367f:.76f+.292f*Mathf.Sin(i*3.41f),39*i+16);
                        foregroundReef[i]=plant;
                        TintStudy(plant,i%2==0?33:37);
                    }
                }
                Outcrop(blocks,-4.78f,-.836f,rail?.868f:1.82f,41,!rail);
                Outcrop(blocks,5.173f,-.438f,1.456f,132,true);
                if(rail)
                {
                    Outcrop(blocks,-4.28f,-2.74f,1.16f,58,false);
                    Outcrop(blocks,2.74f,-3.275f,.925f,111,false);
                }
            }
            void BuildSet(PackRun r)
            {
                hero=NewPart("Hero",space,Vector3.zero);
                blocks=NewPart("District",space,Vector3.zero);
                if(game is 1 or 6 or 8 or 9)ChannelSet();
                switch(game)
                {
                    case 1:Fauna();BuildTrail();break;
                    case 2:BuildSky(r);break;
                    case 3:BuildCity(r);break;
                    case 4:BuildPulse();break;
                    case 5:BuildBlackReef();break;
                    case 6:BuildPark(r);break;
                    case 7:BuildYard();break;
                    case 8:BuildFilm();break;
                    case 9:BuildExpress();break;
                }
            }
            void UpdateSet(PackRun r,float dt)
            {
                float t=Time.unscaledTime;
                if(skin)
                {
                    skin.SetVector("_Pose",new Vector4(14,t*2.315f,.018f,.84f));
                    skin.SetVector("_Bend",new Vector4(.18f*Mathf.Sin(t*.711f),.051f*Mathf.Cos(t*.824f),.25f,1));
                }
                Vector3 eye=new Vector3(2.493f,2.213f,-7.17f),focus=Vector3.zero;
                switch(game)
                {
                    case 1:
                        ShowMigration(r,t,dt,out eye,out focus);
                        break;
                    case 2:ShowSky(r,t,dt,out eye,out focus);break;
                    case 3:ShowCity(r,t,dt,out eye,out focus);break;
                    case 4:ShowPulse(r,t,dt,out eye,out focus);break;
                    case 5:ShowReef(r,t,dt,out eye,out focus);break;
                    case 6:ShowPark(r,t,dt,out eye,out focus);break;
                    case 7:ShowYard(r,t,dt,out eye,out focus);break;
                    case 8:
                        Film(r,dt,out eye,out focus);
                        break;
                    case 9:ShowExpress(r,t,dt,out eye,out focus);break;
                }
                Aim(Swimming || Piloting || WalkingCity || Touring || InAisle || OnLiner?eye:focus+Quaternion.Euler(0,spin*Mathf.Rad2Deg,0)*(eye-focus),focus);
                if(game==8)PositionCurtain();
            }
        }
    }
}

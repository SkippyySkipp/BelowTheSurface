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
            void BuildSet(PackRun r)
            {
                hero=NewPart("Hero",space,Vector3.zero);
                blocks=NewPart("District",space,Vector3.zero);
                if(game is 1 or 6 or 8 or 9)
                {
                    for(int i=0;i<13;i++)
                    {
                        var sand=Fit("CinchWall",blocks,new Vector3((i%5-2)*3.197f,-1.681f,(i/5-1)*3.171f),.989f,23*i);
                        TintStudy(sand,32);
                        if(game==8 && i<10 || game==1 && i==7 || game==6 && i<10 || game==9 && i<5)continue;
                        var plant=Fit(i%2==0?"NacreFan":"CormorantKelp",blocks,new Vector3((i%5-2)*3.328f,-1.688f,(i/5-1)*3.793f),.91f+.551f*Mathf.Sin(i));
                        if(game==1 && i<5)foregroundReef[i]=plant;
                        TintStudy(plant,i%2==0?33:37);
                    }
                }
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

using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        internal sealed partial class PackVista
        {
            readonly Transform[] terrains=new Transform[9],roof=new Transform[3],aquaria=new Transform[3];
            readonly Transform[] parkFronds=new Transform[27],parkSeats=new Transform[6];
            readonly Transform[] tourGroup=new Transform[2],tourHeads=new Transform[2];
            readonly Vector3[] wingAt=new Vector3[3];
            Transform elevator,pavilion,waterWheel,serviceBay,serviceHose,glassRail,parkMark,parkCable;
            Vector2 terrace,stroll;
            int oldGarden=-1,oldSlot=-1,oldWing=-1;
            float stepCycle;
            internal bool Touring {get;private set;}
            static float DeckX(int wing)=>(wing-1)*3.8f;
            internal void VisitPark(PackRun r,bool visit)
            {
                if(r.game!=6)return;
                Touring=visit && !r.done;
                spin=0;stepCycle=0;
                terrace=new Vector2(0,-3.539f);
                stroll=Vector2.zero;
            }
            internal void ReadPark(PackRun r,float dt)
            {
                if(game!=6)return;
                if(r.done){if(Touring)VisitPark(r,false);return;}
                var board=Application.isFocused?Keyboard.current:null;
                if(board==null)return;
                if(board.oKey.wasPressedThisFrame)VisitPark(r,!Touring);
                if(!Touring)return;
                var dir=new Vector2((board.dKey.isPressed || board.rightArrowKey.isPressed?1:0)-
                    (board.aKey.isPressed || board.leftArrowKey.isPressed?1:0),
                    (board.wKey.isPressed || board.upArrowKey.isPressed?1:0)-
                    (board.sKey.isPressed || board.downArrowKey.isPressed?1:0));
                PromenadeStep(r,dir,dt);
            }
            internal void PromenadeStep(PackRun r,Vector2 dir,float dt)
            {
                if(!Touring || r.phase is 3 or 4)return;
                dt=Mathf.Clamp(dt,0,.1f);
                float pace=r.phase==2?1.79f:2.727f;
                stroll=Vector2.MoveTowards(stroll,Vector2.ClampMagnitude(dir,1)*pace,12.78f*dt);
                var next=terrace+stroll*dt;
                next.x=Mathf.Clamp(next.x,-4.71f,4.71f);
                next.y=Mathf.Clamp(next.y,-3.983f,-2.062f);
                stepCycle+=(next-terrace).magnitude*6.48f;
                terrace=next;
            }
            internal bool ParkReach(PackRun r,int key)
            {
                if(!Touring || r.done || r.phase is 3 or 4)return true;
                if(r.phase==0 && key is 0 or 2 or 4 || r.phase>0 && key==4)return true;
                return Mathf.Abs(terrace.x-DeckX(r.first))<.958f && terrace.y> -3.225f;
            }
            internal string ParkGuide(PackRun r)
            {
                if(ParkReach(r,1))return r.Guide();
                string move=Mathf.Abs(terrace.x-DeckX(r.first))<.958f?"forward":terrace.x>DeckX(r.first)?"left":"right";
                return "Walk "+move+" to Wing "+(r.first+1)+"   ·   O returns to the plan";
            }
            void BuildPark(PackRun run)
            {
                pavilion=NewPart("Waterfront",space,Vector3.zero);
                for(int j=0;j<3;j++)
                {
                    var x=DeckX(j);
                    var room=halls[j]=NewPart("Public gallery",pavilion,new Vector3(x,-1.436f,0));
                    var floor=new Vector3(x,-1.435f,-2.906f);
                    Fit("VoluteFloor",pavilion,floor);
                    for(int side=0;side<2;side++)
                    {
                        var chair=parkSeats[2*j+side]=Fit("ShearSeat",pavilion,Vector3.zero,.761f);
                        TintStudy(chair,51+j);
                    }
                    roof[j]=Fit("VoluteAwning",room,Vector3.forward*.253f);
                    var tank=aquaria[j]=NewPart("Display replicas",room,Vector3.zero);
                    Fit("MartenRotunda",tank,Vector3.zero);
                    Pane(tank);
                    for(int habitat=0;habitat<3;habitat++)
                    {
                        var coral=terrains[j*3+habitat]=NewPart("Habitat",tank,Vector3.zero);
                        if(habitat==2)
                        {
                            Fit("VesperArch",coral,new Vector3(-.194f,.256f,.502f),.403f,21);
                            Fit("WayfarerSkiff",coral,new Vector3(.381f,.286f,-.077f),.284f,36);
                        }
                        for(int i=0;i<3;i++)
                        {
                            bool kelp=habitat==1;
                            float h=habitat==2?.346f:.71f+.036f*i;
                            var frond=parkFronds[j*9+habitat*3+i]=Fit(kelp?"CormorantKelp":"NacreFan",coral,
                                new Vector3((i-1)*.533f,.273f,.641f+.164f*Mathf.Sin(i+j)),h,i*83+j*14);
                            TintStudy(frond,kelp?37:33);
                        }
                    }
                    for(int i=0;i<4;i++)
                    {
                        int specimen=i==0?run.Print(j):0;
                        int number=specimen>0?specimen>>16:51+j*4+i+style*7;
                        var p=passengers[j*4+i]=PelagicBody.Create(number,tank).transform;
                        if(specimen>0)CatchAppearance.Apply(p,(ushort)(specimen&65535));
                        p.localScale=Vector3.one*FishSchool.ModelScale(specimen>0?.693f:.38f+i*.033f);
                    }
                }
                for(int i=0;i<2;i++)
                {
                    var guest=tourGroup[i]=NewPart(i==0?"Field guide":"Guest photographer",pavilion,Vector3.zero);
                    FoundryPart("StillwaterKeeper",guest,Vector3.zero);
                    tourHeads[i]=FoundryPart("StillwaterHelmet",guest,Vector3.up*1.47f);
                    FoundryPart(i==0?"SiskinGuide":"SiskinDiver",guest,Vector3.zero);
                }
                parkMark=Fit("ChorusRipple",pavilion,Vector3.zero,.593f);
                TintStudy(parkMark,40);

                elevator=NewPart("Forest lift",space,Vector3.zero);
                Fit("VoluteFrame",elevator,Vector3.zero);
                for(int i=0;i<6;i++)
                {
                    var stem=Fit("CormorantKelp",elevator,new Vector3((i%2==0?1:-1)*(1.092f+.164f*i),-.043f,.35f*i),1.461f+.458f*Mathf.Cos(i*1.31f),i*37);
                    TintStudy(stem,37);
                }
                lift=Fit("VoluteLift",elevator,Vector3.zero);
                var car=NewPart("Curved panels",lift,Vector3.down*.168f);
                car.localScale=new Vector3(.504f,.814f,.504f);
                Pane(car);
                glassRail=Fit("WindwatchClock",lift,new Vector3(.422f,.677f,-.471f),.451f,61);
                parkCable=Fit("CalderaHawser",elevator,Vector3.zero);
                serviceBay=NewPart("Filtration gallery",space,Vector3.zero);
                Fit("VoluteFloor",serviceBay,Vector3.down*.767f);
                var footing=new Vector3(.231f,-.762f,.173f);
                Fit("WindwatchBase",serviceBay,footing,.947f);
                Fit("WindwatchPole",serviceBay,footing,.947f);
                Fit("WindwatchClock",serviceBay,footing+new Vector3(0,1.317f,-.196f),1.128f);
                Fit("GuillemotBench",serviceBay,new Vector3(-1.252f,-.762f,.239f),1.137f,87);
                Fit("GuillemotJar",serviceBay,new Vector3(-.627f,-.762f,.042f),1.362f,91);
                var valveOrigin=footing+Vector3.up*.748f;
                serviceHose=Fit("SoundingCylinder",serviceBay,valveOrigin,1.01f);
                waterWheel=Fit("SoundingValve",serviceBay,valveOrigin+Vector3.back*.37f,1.657f);
                Fit("VoluteAwning",serviceBay,new Vector3(0,-.766f,.378f));
                for(int i=0;i<3;i++)
                {
                    var mount=new Vector3(1.016f+.25f*i,-.762f,.473f);
                    Fit("WindwatchPole",serviceBay,mount,1.243f);
                    Fit("WindwatchBase",serviceBay,mount,1.213f);
                    Fit("SoundingCylinder",serviceBay,mount+Vector3.up*2.132f,1.22f);
                }
            }
            void ArrangeGallery(PackRun r,int j,int kind)
            {
                int mode=r.Arrangement;
                for(int i=0;i<2;i++)
                {
                    var chair=parkSeats[2*j+i];
                    int side=2*i-1;
                    chair.gameObject.SetActive(kind>0);
                    float x=mode==0?.344f:mode==1?.896f:1.369f;
                    chair.localPosition=new Vector3(DeckX(j)+side*x,-1.435f,mode==1?-3.747f:-4.012f);
                    chair.localRotation=Quaternion.Euler(0,180-side*(mode==0?0:mode==1?22:43),0);
                }
                if(kind==0)return;
                int profile=r.ReefProfile(j);
                for(int i=0;i<3;i++)
                {
                    var stem=parkFronds[j*9+(kind-1)*3+i];
                    bool middle=i==1;
                    float size=profile==0?.716f:profile==1?(middle?.412f:1.038f):(middle?1.273f:.924f);
                    stem.localPosition=new Vector3((i-1)*(profile==1?.823f:.513f),.273f,
                        profile==1 && !middle?.139f:.639f+.118f*Mathf.Sin(i+j));
                    stem.localScale=Vector3.one*(size*(kind==3?.543f:1));
                }
            }
            // Each route uses a different curve, with fish facing the tangent
            // and the exhibit replica leading the school. The tank radius is 1.337 m.
            internal static Vector3 ParkSwim(int route,int profile,int i,float time,out float bearing)
            {
                int order=i%4;
                float a=time*(route==1?1.03f:.783f)+i/4*1.59f+(route==1?order*.363f:order*1.667f);
                float sin=Mathf.Sin(a),cos=Mathf.Cos(a);
                float x=sin*(route==1?.867f:.706f);
                float z=route==2?.342f*Mathf.Sin(2*a):cos*(route==1?.354f:.514f);
                float dz=route==2?.684f*Mathf.Cos(2*a):-sin*(route==1?.354f:.514f);
                bearing=Mathf.Atan2(cos*(route==1?.867f:.706f),dz)*Mathf.Rad2Deg;
                float y=.761f+.224f*order+profile*.132f+.064f*Mathf.Sin(2*a);
                return new Vector3(x,y,z-.122f);
            }
            void WatchSchool(PackRun r,float t,float rate)
            {
                int interest=r.InAnnex?2:r.Interest;
                for(int i=0;i<2;i++)
                {
                    int side=i*2-1;
                    var guest=tourGroup[i];
                    var at=new Vector3(DeckX(r.first)+side*1.039f,-1.434f,-1.832f);
                    bool obscures=Touring && r.phase!=4 && Mathf.Abs(terrace.x-at.x)<.443f && terrace.y> -2.529f;
                    bool present=r.phase is 1 or 2 or 4 && !obscures;
                    if(guest.gameObject.activeSelf!=present)guest.gameObject.SetActive(present);
                    if(!present)continue;
                    guest.localPosition=at;
                    float scale=i==0?.653f:r.Signal==1?.621f:.439f;
                    guest.localScale=Vector3.one*scale;
                    // The guide turns to the exhibit first. The photographer
                    // looks for the exit until the layout meets two needs.
                    bool watching=interest>i;
                    float yaw=watching?180-side*29:180+side*62;
                    guest.localRotation=Quaternion.Slerp(guest.localRotation,Quaternion.Euler(0,yaw,0),rate);
                    Vector3 fish=halls[r.first].localPosition+passengers[4*r.first+(interest==3?0:i)].localPosition;
                    Vector3 towards=fish-at-Vector3.up*(1.7f*scale);
                    float turn=watching?Mathf.Clamp(Mathf.Atan2(towards.x,towards.z)*Mathf.Rad2Deg+side*29,-14,14):0;
                    float nod=watching?Mathf.Clamp(towards.y*12,-5,7):0;
                    if(interest==3)nod+=3.4f*Mathf.Sin(4.3f*t+i);
                    var head=tourHeads[i];
                    head.localRotation=Quaternion.Slerp(head.localRotation,Quaternion.Euler(nod,turn,0),rate);
                }
            }
            void ShowPark(PackRun r,float t,float dt,out Vector3 eye,out Vector3 focus)
            {
                if(r.done && Touring)VisitPark(r,false);
                bool service=r.phase==3;
                if(oldGarden!=r.version)
                {
                    if(oldGarden+1==r.version)DiveAudio.Play(service?"Bubbles":r.phase==2?"Bell":"Click",.13f);
                    oldGarden=r.version;
                    for(int j=0;j<3;j++)
                    {
                        int kind=r.Gallery(j);
                        ArrangeGallery(r,j,kind);
                        aquaria[j].gameObject.SetActive(kind!=0);
                        roof[j].gameObject.SetActive(kind!=0);
                        for(int h=0;h<3;h++)terrains[j*3+h].gameObject.SetActive(kind==h+1);
                        float wingZ=r.parkSlot==0?j==1?.61f:0:r.parkSlot==1?.029f:j*.39f;
                        wingAt[j]=new Vector3(DeckX(j),-1.436f,wingZ);
                    }
                    pavilion.gameObject.SetActive(!service);
                    serviceBay.gameObject.SetActive(service);
                    blocks.gameObject.SetActive(!service);
                    elevator.gameObject.SetActive(r.phase is 1 or 2);
                    sky.SetFloat("_Grade",r.parkSlot==1?-.63f:r.parkSlot==2?.491f:0);
                    if(oldSlot!=r.parkSlot || oldWing!=r.first)spin=0;
                    oldSlot=r.parkSlot;oldWing=r.first;
                }
                float rate=dt==0?1:1-Mathf.Exp(-dt*5.1f);
                for(int j=0;j<3;j++)halls[j].localPosition=Vector3.Lerp(halls[j].localPosition,wingAt[j],rate);
                if(service)
                {
                    waterWheel.localRotation=Quaternion.Slerp(waterWheel.localRotation,Quaternion.Euler(0,0,120*r.third)*Quaternion.Euler(-90,0,0),rate);
                    serviceHose.localRotation=Quaternion.Euler(-90,.78f*Mathf.Sin(t*(3+r.third)),0);
                    eye=new Vector3(.612f,.573f,-3.391f);focus=new Vector3(.072f,.046f,0);return;
                }
                // The lift and the central mullion can hide a whole compact
                // school. Let it settle on the sheltered side of the pane.
                float pocket=r.InAnnex && r.HasCover?(r.first==2?.425f:-.425f):0;
                for(int i=0;i<12;i++)
                {
                    if(r.Gallery(i/4)==0)continue;
                    bool following=r.InAnnex && r.first==i/4;
                    int path=following?r.HasCover?0:1:r.SwimRoute;
                    float pace=following?r.HasCover?.62f:1.37f:1;
                    var point=ParkSwim(path,r.ReefProfile(i/4),i,t*pace,out float yaw);
                    if(following && r.HasCover)
                    {
                        point.x=pocket+.323f*point.x;
                        point.z=.53f*point.z-.263f;
                        yaw=Mathf.Atan2(.323f*Mathf.Sin(yaw*Mathf.Deg2Rad),.53f*Mathf.Cos(yaw*Mathf.Deg2Rad))*Mathf.Rad2Deg;
                        point.y-=.091f;
                    }
                    passengers[i].localPosition=point;
                    passengers[i].localRotation=Quaternion.Euler(2.31f,yaw,4);
                }
                WatchSchool(r,t,rate);
                var wing=halls[r.first].localPosition;
                parkMark.localPosition=Vector3.Lerp(parkMark.localPosition,new Vector3(wing.x,-1.37f,-2.142f),rate);
                parkMark.localRotation=Quaternion.Euler(0,t*31,0);
                elevator.localPosition=new Vector3(wing.x+(r.first==2?-1:1)*2.033f,-1.409f,-1.691f);
                elevator.localScale=Vector3.one*.777f;
                lift.localPosition=Vector3.Lerp(lift.localPosition,Vector3.up*(.21f+r.second*1.021f),rate);
                Link(parkCable,lift.localPosition+Vector3.up*2.146f,Vector3.up*4.409f,1);
                eye=new Vector3(.703f,2.024f,-10.761f);
                focus=new Vector3(0,-.261f,-.678f);
                float height=r.phase==2?.641f:1.291f;
                float floorHeight=r.phase is 1 or 2?(lift.localPosition.y-.21f)*.476f:0;
                if(r.phase==4)
                {
                    eye=new Vector3(wing.x+.81f,1.827f,-7.643f);
                    focus=new Vector3(wing.x,-.491f,-1.718f);
                }
                else if(Touring)
                {
                    eye=new Vector3(terrace.x,-1.436f+height+floorHeight+.024f*Mathf.Sin(stepCycle),terrace.y);
                    focus=eye+new Vector3(Mathf.Clamp((wing.x-terrace.x)*.664f,-1.653f,1.653f),.177f-floorHeight*.63f,2.754f);
                }
                else if(r.phase is 1 or 2)
                {
                    eye=new Vector3(wing.x+.074f,-1.436f+height+floorHeight,-4.495f);
                    focus=wing+Vector3.up*(1.182f+floorHeight*.146f);
                }
                if(r.InAnnex)
                {
                    // Keep the school in view from either lift height. Fade
                    // back to the walking direction when leaving this wing.
                    float watch=Touring?Mathf.SmoothStep(1,0,Mathf.InverseLerp(.56f,1.99f,Mathf.Abs(wing.x-terrace.x))):1;
                    var school=wing+new Vector3(pocket,(r.HasCover?1.006f:1.097f)+r.ReefProfile(r.first)*.132f,r.HasCover?-.328f:-.122f);
                    focus=Vector3.Lerp(focus,school,watch);
                }
            }
        }
    }
}

using BelowTheSurface.Player;
using BelowTheSurface.Ocean;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        internal sealed partial class PackVista
        {
            Transform glassView,coaches,interior,terminal,watchHand,suitcase,nightGuest,compartment,railSignal;
            readonly Transform[] ribs=new Transform[11],seats=new Transform[3],markers=new Transform[3];
            int trainVersion=-1,trainPhase=-1,trainRoom=-1;
            float expressTime;
            Transform passage,cutawayClock;
            static readonly string[] Belongings={"SiskinGuide","SiskinCook","SiskinDiver"};
            readonly Transform[] gearRail=new Transform[3];
            readonly Transform[] saloon=new Transform[3],traveller=new Transform[3],slip=new Transform[3];
            readonly Transform[] waxSeals=new Transform[3],railThemes=new Transform[3];
            Transform fourthRoom,gangway,manifest;
            bool atTail;
            Vector2 aislePoint,aisleSpeed;
            float paceRail;
            int railDestination=-1,saloonVersion=-1;
            internal bool InAisle{get;private set;}
            internal static bool CanWalkRail(PackRun r)=>r.game==9 && !r.done && r.phase is 1 or 4 or 6 or 7;
            internal int NearCar=>Mathf.Clamp(1+Mathf.RoundToInt(aislePoint.x/4.4f),0,atTail?3:2);
            static float CentreOfCar(int i)=>(i-1)*4.4f;
            internal void WalkRail(PackRun r,bool walk)
            {
                if(game!=9)return;
                InAisle=walk && CanWalkRail(r);
                if(InAisle && !passage)OpenSaloon();
                if(passage)passage.gameObject.SetActive(InAisle);
                int start=0;
                while(start<2 && r.CarAt(start)!=r.Cabin)start++;
                atTail=InAisle && r.phase==7;
                if(atTail)start=3;
                aislePoint=new Vector2(CentreOfCar(start),-2.722f);
                aisleSpeed=Vector2.zero;
                spin=paceRail=0;railDestination=saloonVersion=trainVersion=-1;
                lens.fieldOfView=InAisle?54:36;
                float h=2.014f*lens.farClipPlane*.8f*Mathf.Tan(lens.fieldOfView*Mathf.Deg2Rad*.5f);
                horizon.localScale=new Vector3(h*lens.aspect,h,1);
            }
            Transform RailSeal(Transform parent,int seal,Vector3 at)
            {
                var badge=Fit(seal==0?"DovecoteChart":seal==1?"MatchbookBell":"SwallowWheel",parent,at,
                    seal==0?.711f:seal==1?4.86f:.563f);
                if(seal!=1)badge.localRotation=Quaternion.Euler(-68,0,0);
                return badge;
            }
            // This same room is shown in the overview and at the end of the
            // walkable corridor. Build it only when a crew finds the gangway.
            void BuildFourthCar()
            {
                fourthRoom=NewPart("The fourth carriage",interior,Vector3.zero);
                Fit("PuffinCabin",fourthRoom,Vector3.zero);
                Fit("WhimbrelAisle",fourthRoom,Vector3.zero);
                gangway=Fit("WhimbrelJoin",fourthRoom,Vector3.left*2.2f);
                manifest=NewPart("Lock and evidence",fourthRoom,Vector3.zero);
                Fit("SwallowBasin",manifest,Vector3.up*.782f,.981f);
                for(int j=0;j<3;j++)
                {
                    RailSeal(manifest,j,new Vector3((j-1)*.687f,j==1?.793f:1.007f,-.327f));
                    railThemes[j]=NewPart("Carriage fittings",fourthRoom,Vector3.zero);
                }
                Fit("SwallowBasin",railThemes[0],Vector3.up*.772f,.981f);
                Fit("DovecoteChart",railThemes[0],new Vector3(-.399f,.814f,-.347f),1.377f,-19);
                Fit("ChartroomSphere",railThemes[0],new Vector3(.566f,1.173f,.052f),.421f);
                Fit("PuffinDining",railThemes[1],new Vector3(0,.023f,-.147f),1.242f);
                Fit("PuffinBed",railThemes[2],new Vector3(-.287f,.03f,-.128f),.961f);
                Fit("OspreyMark",railThemes[2],new Vector3(1.185f,.173f,-.269f),.862f);
                for(int i=0;i<3;i++)
                {
                    var worker=NewPart("Night staff",railThemes[i],new Vector3(.113f,.016f,.938f));
                    worker.localScale=Vector3.one*.822f;
                    FoundryPart("StillwaterKeeper",worker,Vector3.zero);
                    FoundryPart("StillwaterHelmet",worker,Vector3.up*1.47f);
                    FoundryPart(Belongings[i],worker,Vector3.zero);
                }
            }
            void ShowInquiry(PackRun r,int cabin)
            {
                if(r.phase==7 && !fourthRoom)BuildFourthCar();
                if(fourthRoom)
                {
                    fourthRoom.gameObject.SetActive(r.phase==7);
                    fourthRoom.localPosition=Vector3.right*(InAisle?CentreOfCar(3):0);
                    gangway.gameObject.SetActive(InAisle);
                    manifest.gameObject.SetActive(!r.SealOpen);
                    for(int i=0;i<3;i++)railThemes[i].gameObject.SetActive(r.SealOpen && r.choice==i);
                }
                for(int i=0;i<3;i++)
                {
                    if(r.phase==6 && !waxSeals[i])waxSeals[i]=RailSeal(interior,i,Vector3.zero);
                    var badge=waxSeals[i];
                    if(!badge)continue;
                    int car=(i+6-r.TicketSeal(0))%3;
                    bool visible=r.Investigating && r.CheckedSeat(car) && (InAisle || r.phase==6 && cabin==car);
                    badge.gameObject.SetActive(visible);
                    if(!visible)continue;
                    int pos=0;
                    while(pos<2 && r.CarAt(pos)!=car)pos++;
                    badge.localPosition=InAisle?new Vector3(CentreOfCar(pos)-.814f,i==1?1.082f:1.317f,-1.207f):
                        new Vector3(-.489f,i==1?.459f:.703f,-.927f);
                }
            }
            void OpenSaloon()
            {
                passage=NewPart("Through passage",space,Vector3.down*.994f);
                for(int i=0;i<3;i++)
                {
                    var room=saloon[i]=NewPart("Saloon",passage,Vector3.zero);
                    Fit("PuffinCabin",room,Vector3.zero);
                    Fit("WhimbrelAisle",room,Vector3.zero);
                    var fittings=Instantiate(seats[i],room,false);
                    fittings.gameObject.SetActive(true);
                    var equipment=new Vector3(-.814f,.015f,-1.189f);
                    Fit("WhimbrelPunch",room,equipment);
                    slip[i]=Fit("WhimbrelTicket",room,equipment+Vector3.up*1.06f,1.3f);
                    Fit("WindwatchClock",room,new Vector3(-1.187f,1.527f,1.174f));
                    Fit("WindwatchHand",room,new Vector3(-1.187f,1.527f,1.093f));
                    var guest=traveller[i]=NewPart("Ticket holder",room,Vector3.zero);
                    FoundryPart("StillwaterKeeper",guest,Vector3.zero);
                    FoundryPart("StillwaterHelmet",guest,Vector3.up*1.47f);
                    FoundryPart(Belongings[i],guest,Vector3.zero);
                    guest.localScale=Vector3.one*.821f;
                    guest.localPosition=new Vector3(.447f,.017f,-.837f);
                    if(i<2)Fit("WhimbrelJoin",passage,Vector3.right*(i-.5f)*4.4f);
                }
            }
            internal void ReadRail(PackRun r,float dt)
            {
                if(game!=9)return;
                if(!CanWalkRail(r)){if(InAisle)WalkRail(r,false);return;}
                var keys=Application.isFocused?Keyboard.current:null;
                if(keys?.oKey.wasPressedThisFrame==true)WalkRail(r,!InAisle);
                if(!InAisle)return;
                Vector2 axis=keys==null?Vector2.zero:new Vector2(
                    (keys.dKey.isPressed || keys.rightArrowKey.isPressed?1:0)-(keys.aKey.isPressed || keys.leftArrowKey.isPressed?1:0),
                    (keys.wKey.isPressed || keys.upArrowKey.isPressed?1:0)-(keys.sKey.isPressed || keys.downArrowKey.isPressed?1:0));
                RailStep(axis,dt);
            }
            internal void RailStep(Vector2 axis,float dt)
            {
                if(!InAisle)return;
                dt=Mathf.Clamp(dt,0,.1f);
                if(axis.sqrMagnitude>0)railDestination=-1;
                if(railDestination>=0)
                {
                    float gap=CentreOfCar(railDestination)-aislePoint.x;
                    axis=new Vector2(Mathf.Clamp(gap*1.53f,-1,1),0);
                    if(Mathf.Abs(gap)<.025f){railDestination=-1;axis=Vector2.zero;}
                }
                aisleSpeed=Vector2.MoveTowards(aisleSpeed,Vector2.ClampMagnitude(axis,1)*2.532f,13.4f*dt);
                var next=aislePoint+aisleSpeed*dt;
                next.x=Mathf.Clamp(next.x,-5.454f,atTail?9.854f:5.454f);
                next.y=Mathf.Clamp(next.y,-2.915f,-1.937f);
                paceRail+=(next-aislePoint).magnitude*5.1f;
                aislePoint=next;
            }
            internal bool RailReach(PackRun r,int key)
            {
                if(!InAisle || !CanWalkRail(r))return true;
                bool near=Mathf.Abs(aislePoint.x-CentreOfCar(NearCar))<1.142f;
                if(r.phase==7)return NearCar==3 && near || key==(r.SealOpen?4:3);
                if(r.phase==6 && key==2)return r.choice==7;
                if(r.ParcelRun)return key!=1 || near && (r.plan==1?NearCar==0:NearCar>0);
                if(r.phase==1 && key==3)return r.choice==7;
                if(key!=(r.phase==4?3:1))return true;
                return Mathf.Abs(aislePoint.x-CentreOfCar(NearCar))<1.142f &&
                    (r.phase==4 || !r.CheckedSeat(r.CarAt(NearCar)));
            }
            internal string RailLocation(PackRun r)
            {
                int car=r.CarAt(NearCar);
                if(r.phase==7 && NearCar==3)return "Car 4   ·   "+r.FourthLabel;
                if(r.phase==1 && r.plan!=0)return "Car "+(NearCar+1)+"   ·   "+r.SeatName(car)+"   ·   "+r.ParcelStatus;
                if(r.Investigating)return "Car "+(NearCar+1)+"   ·   "+r.CarName(car)+"   ·   "+
                    (r.phase==7?"Gangway to the right":BelowTheSurface.Inventory.HarborLog.Bits(r.choice)+" / 3 seals");
                return "Car "+(NearCar+1)+"   ·   "+r.CarName(car)+"   ·   "+(r.phase==1?
                    r.SeatName(car)+"   ·   "+BelowTheSurface.Inventory.HarborLog.Bits(r.choice)+" / 3":r.Fitted(car)?"Restored":"Needs repair");
            }
            internal string RailHint(PackRun r)
            {
                if(r.phase==7)return Mathf.Abs(aislePoint.x-CentreOfCar(3))<1.142f?r.FourthHint:"Follow the aisle right to the fourth car.";
                if(Mathf.Abs(aislePoint.x-CentreOfCar(NearCar))>=1.142f)return "Walk to the ticket machine in front of a window.";
                int car=r.CarAt(NearCar);
                if(r.phase==1 && r.plan!=0)return r.ParcelGuide(car);
                if(r.phase==6)return r.ClueHint(car);
                if(r.phase==4)return r.Fitted(car)?"Pick a new trim or walk to another car.":"Repair the fittings in this compartment.";
                return r.choice==7?"Ring the departure bell.":r.ServiceNote(car);
            }
            internal string RailLabel(PackRun r,int key,string fallback)
            {
                if(!InAisle || !CanWalkRail(r))return fallback;
                if(r.phase==4 && key==3)return r.Fitted(r.CarAt(NearCar))?"Trim":"Repair";
                if(r.phase==1 && key==1 && !r.ParcelRun && r.CheckedSeat(r.CarAt(NearCar)))return "Punched";
                if(r.phase==6 && key==1 && r.CheckedSeat(r.CarAt(NearCar)))return "Found";
                return fallback;
            }
            internal int RailKey(PackRun r,int key)
            {
                if(!InAisle || !CanWalkRail(r))return key;
                if(r.phase==7)return key;
                if(r.ParcelRun && key==1)return 13+NearCar;
                if(r.phase==6 && key==1)return 13+NearCar;
                if(key==(r.phase==4?2:0)){railDestination=(NearCar+1)%3;return -1;}
                return key==(r.phase==4?3:1)?(r.phase==4?13:10)+NearCar:key;
            }
            void WalkThrough(PackRun r,float t,out Vector3 eye,out Vector3 focus)
            {
                if(saloonVersion!=r.version)
                {
                    saloonVersion=r.version;
                    for(int i=0;i<3;i++)
                    {
                        int car=r.CarAt(i);
                        saloon[car].localPosition=Vector3.right*CentreOfCar(i);
                        traveller[car].gameObject.SetActive(r.phase==1 || r.Investigating && car!=r.Missing);
                        bool mail=r.ParcelRun && (r.plan==1?i==0:r.ParcelFor(car)==r.second);
                        slip[car].gameObject.SetActive(r.phase==1 && (!r.CheckedSeat(car) || mail));
                        TintStudy(saloon[car],51+r.Fabric(car));
                        if(r.phase==1)TintStudy(traveller[car],51+car);
                    }
                }
                for(int i=0;i<3;i++)
                {
                    float cycle=t*1.417f+i*2.07f;
                    float yaw=Mathf.Clamp((aislePoint.x-traveller[i].parent.localPosition.x-.447f)*19,-42,42);
                    traveller[i].localRotation=Quaternion.Euler(1.5f*Mathf.Sin(cycle),-yaw,1.17f*Mathf.Sin(cycle*.771f));
                }
                float head=.319f+.016f*Mathf.Sin(paceRail);
                eye=new Vector3(aislePoint.x,head,aislePoint.y);
                focus=new Vector3(aislePoint.x+.212f*aisleSpeed.x,-.074f,.213f);
            }
            void BuildExpress()
            {
                coaches=NewPart("Night service",hero,Vector3.zero);
                for(int j=0;j<ribs.Length;j++)
                {
                    // Keep the platform open. The running track continues
                    // between the two pressure tunnels.
                    var arch=ribs[j]=Fit("CirrusTube",hero,Vector3.zero);
                    TintStudy(arch,54);
                    arch.localScale=new Vector3(1.038f,1.193f,1);
                }
                for(int j=0;j<9;j++)
                    Fit("BrineTrack",hero,new Vector3(0,-1.197f,(j-4)*4.14f),.69f);
                for(int j=0;j<4;j++)
                {
                    sleeper[j]=Fit("CirrusCoach",coaches,Vector3.zero);
                    if(j==3)TintStudy(sleeper[j],53);
                }
                Fit("PuffinEngine",coaches,new Vector3(0,-.862f,6.474f));
                hero.localRotation=Quaternion.Euler(0,107,0);
                terminal=NewPart("End of the line",space,Vector3.zero);
                for(int i=0;i<3;i++)
                {
                    float x=(i-1)*3.79f;
                    Fit("VoluteFloor",terminal,new Vector3(x,-.873f,2.011f));
                    Fit("VoluteAwning",terminal,new Vector3(x,-.864f,2.316f),1);
                    markers[i]=Fit("NightwatchWick",terminal,new Vector3(x,-.794f,1.561f),.853f);
                    Fit("CirrusTower",terminal,new Vector3(x,-1.786f,5.64f),.931f+.19f*(i%2));
                }
                for(int i=0;i<5;i++)
                {
                    float x=(i-2)*2.566f;
                    Fit("CinchWall",terminal,new Vector3(x,-1.58f,1.993f),1.12f,i*22);
                }
                railSignal=Fit("ChorusRipple",terminal,Vector3.zero,.481f);
                TintStudy(railSignal,40);
                interior=NewPart("Inspection cutaway",space,new Vector3(0,-.994f,0));
                compartment=Fit("PuffinCabin",interior,Vector3.zero);
                glassView=NewPart("Beyond the window",interior,Vector3.zero);
                for(int j=0;j<7;j++)
                {
                    var bed=new Vector3((j-3)*1.276f,-.791f,3.172f+.418f*Mathf.Sin(j*6.245f));
                    var strand=Fit(j%2==0?"CormorantKelp":"NacreFan",glassView,bed,.937f+.228f*Mathf.Cos(1.341f*j),j*123);
                    TintStudy(strand,j%2==0?37:33);
                    if(j%2==1)TintStudy(Fit("CinchWall",glassView,bed,.87f,j*157),32);
                    var local=passengers[j]=PelagicBody.Create(48+j+style*12,glassView).transform;
                    local.localScale=Vector3.one*FishSchool.ModelScale(.613f+j*.026f);
                }
                for(int i=0;i<3;i++)seats[i]=NewPart("Passenger fittings",interior,Vector3.zero);
                for(int i=0;i<3;i++)
                {
                    Fit("ShearSeat",seats[0],new Vector3(-.843f+.851f*i,.016f,.631f),1.095f,180);
                    Fit("PuffinCase",seats[0],new Vector3(-.863f+.821f*i,.013f,1.062f),.776f,i*18);
                }
                Fit("PuffinDining",seats[1],new Vector3(-.316f,.029f,.257f),1.17f);
                Fit("ShearSeat",seats[1],new Vector3(-1.325f,.009f,.495f),.982f,67);
                Fit("ShearSeat",seats[1],new Vector3(.807f,.009f,.394f),.982f,-77);
                Fit("PuffinBed",seats[2],new Vector3(-.319f,.027f,.49f),1.031f);
                Fit("GuillemotJar",seats[2],new Vector3(1.162f,.008f,.534f),1.021f,22);
                var timepiece=new Vector3(-1.187f,1.527f,1.174f);
                cutawayClock=Fit("WindwatchClock",interior,timepiece,1.009f);
                watchHand=Fit("WindwatchHand",interior,timepiece+Vector3.back*.081f);
                nightGuest=NewPart("Ticket holder",interior,Vector3.zero);
                FoundryPart("StillwaterKeeper",nightGuest,Vector3.zero);
                FoundryPart("StillwaterHelmet",nightGuest,Vector3.up*1.47f);
                nightGuest.localScale=Vector3.one*.821f;
                suitcase=Fit("PuffinCase",interior,new Vector3(-.479f,.017f,-.773f),1.202f,-19);
            }
            void ShowExpress(PackRun r,float t,float dt,out Vector3 eye,out Vector3 focus)
            {
                if(InAisle && !CanWalkRail(r))WalkRail(r,false);
                if(InAisle && !atTail && r.phase==7){atTail=true;railDestination=3;}
                bool inRoom=r.phase is 1 or 3 or 4 or 5 or 6 or 7;
                int cabin=r.phase is 3 or 5?r.Missing:r.Cabin;
                if(trainVersion!=r.version)
                {
                    bool switched=trainRoom!=cabin || trainPhase!=r.phase;
                    if(trainVersion+1==r.version)DiveAudio.Play(r.Charging?r.Level?"Bell":"Click":
                        r.phase==2?"Bell":r.phase==3?"KeelKnock":"Click",.161f);
                    if(switched){spin=0;expressTime=0;}
                    trainVersion=r.version;trainPhase=r.phase;trainRoom=cabin;
                    ShowInquiry(r,cabin);
                    int fabric=51+r.Fabric(cabin);
                    // Recolour fitted trim before hiding the inactive furniture.
                    interior.gameObject.SetActive(true);
                    TintStudy(compartment,fabric);
                    for(int j=0;j<3;j++)
                    {
                        bool active=j==cabin && r.phase!=7;
                        seats[j].gameObject.SetActive(active);
                        if(active)TintStudy(seats[j],fabric);
                        markers[j].gameObject.SetActive(j==r.second);
                    }
                    bool attending=(r.phase==1 || r.phase==6 && cabin!=r.Missing) && !InAisle;
                    nightGuest.gameObject.SetActive(attending);
                    if(attending)
                    {
                        for(int j=0;j<3;j++)
                        {
                            if(j==cabin && !gearRail[j])gearRail[j]=FoundryPart(Belongings[j],nightGuest,Vector3.zero);
                            if(gearRail[j])gearRail[j].gameObject.SetActive(j==cabin);
                        }
                        TintStudy(nightGuest,51+cabin);
                    }
                    suitcase.gameObject.SetActive(r.phase!=4 && r.phase!=7);
                    railSignal.localPosition=new Vector3((r.second-1)*3.79f,-.758f,1.36f);
                    hero.gameObject.SetActive(!inRoom);
                    terminal.gameObject.SetActive(!inRoom);
                    interior.gameObject.SetActive(inRoom);
                    blocks.gameObject.SetActive(!inRoom);
                    compartment.gameObject.SetActive(!InAisle && r.phase!=7);
                    if(InAisle)
                    {
                        for(int i=0;i<3;i++)seats[i].gameObject.SetActive(false);
                        nightGuest.gameObject.SetActive(false);
                        suitcase.gameObject.SetActive(false);
                    }
                    cutawayClock.gameObject.SetActive(!InAisle && r.phase!=7);
                    watchHand.gameObject.SetActive(!InAisle && r.phase!=7);
                    sleeper[3].gameObject.SetActive(r.done || r.FourthCar>=0);
                    TintStudy(sleeper[3],r.FourthCar<0?53:51+r.FourthCar);
                    for(int i=0;i<3;i++)TintStudy(sleeper[i],51+r.Fabric(r.CarAt(i)));
                    sky.SetFloat("_Grade",r.hour==0?-.494f:r.hour==1?.756f:.313f);
                }
                expressTime+=dt;
                float blend=dt==0?1:1-Mathf.Exp(-dt*6.3f);
                watchHand.localRotation=Quaternion.Slerp(watchHand.localRotation,Quaternion.Euler(0,180,r.hour==0?240:r.hour==1?30:180),blend);
                if(inRoom)
                {
                    glassView.localPosition=Vector3.right*((InAisle?aislePoint.x:0)-.359f*Mathf.Sin(t*.521f));
                    for(int j=0;j<7;j++)
                    {
                        float x=Mathf.Repeat(t*(.414f+.097f*(j%3))+j*2.278f,8)-4;
                        passengers[j].localPosition=new Vector3(x,1.191f+.227f*(j%3)+.122f*Mathf.Sin(t*1.372f+j*3),2.064f+.127f*(j%4));
                        passengers[j].localRotation=Quaternion.Euler(0,90,3*Mathf.Sin(t*2.42f+j));
                    }
                    if(InAisle){WalkThrough(r,t,out eye,out focus);return;}
                    nightGuest.localPosition=new Vector3(.971f,.032f,-.673f);
                    nightGuest.localRotation=Quaternion.Euler(1.41f*Mathf.Sin(t),-23,1.8f*Mathf.Sin(1.217f*t));
                    if(r.phase==7)
                    {
                        eye=new Vector3(.116f,.539f,-4.341f);
                        focus=new Vector3(0,.031f,-.077f);
                    }
                    else if(r.phase is 3 or 5)
                    {
                        eye=new Vector3(.177f,-.378f,-2.842f);
                        focus=new Vector3(-.457f,-.667f,-.739f);
                    }
                    else
                    {
                        eye=new Vector3(-.241f,.284f,r.phase==1?-4.156f:-3.917f);
                        focus=new Vector3(0,.083f,.199f);
                    }
                    return;
                }
                bool running=r.phase==2 && !r.Charging || r.done;
                float ride=running?2.639f*expressTime:0;
                for(int j=0;j<ribs.Length;j++)
                {
                    float progress=(j-5)*2.608f-Mathf.Repeat(ride,2.608f);
                    ribs[j].gameObject.SetActive(Mathf.Abs(progress)>9.62f);
                    ribs[j].localPosition=new Vector3(0,-.983f,progress);
                }
                for(int j=0;j<4;j++)sleeper[j].localPosition=new Vector3(0,-.862f,(.5f-j)*4.311f);
                coaches.localPosition=Vector3.up*(running?.011f*Mathf.Sin(t*7.76f):0);
                terminal.localPosition=Vector3.left*(running?Mathf.Repeat(ride+7.43f,14.86f)-7.43f:0);
                float push=running?Mathf.SmoothStep(0,1,expressTime*.621f):0;
                eye=r.done?new Vector3(0,2.983f,-18.242f):
                    Vector3.Lerp(new Vector3(2.176f,2.214f,-12.375f),new Vector3(8.467f,1.381f,-8.453f),push);
                focus=r.done?new Vector3(-1.122f,.139f,0):new Vector3(.234f+push*3.618f,.113f,0);
            }
        }
    }
}

using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        internal sealed partial class PackVista
        {
            readonly Transform[] hoists=new Transform[3],plating=new Transform[3],drains=new Transform[3];
            Transform overhead,works,ratchet,dock,quay,brace,mark,strap,fall;
            float hoistTime,slingDrift,slingLift;
            int lastShift=-1,lastDock=-1;
            const float Salon=-.201f;
            static float RailX(int n)=>(n-1)*1.16f;
            readonly Transform[] packets=new Transform[3],paddles=new Transform[2];
            readonly Transform[] interlocks=new Transform[3];
            Transform clutch;
            float brakeAngle,surveyPitch,surveyYaw;
            Vector2 surveyPoint;
            internal bool OnLiner {get;private set;}
            internal static bool MayInspect(PackRun r)=>r.game==7 && !r.done &&
                (r.phase==1 || r.phase==3 && r.Strakes==0);
            int AtBay=>Mathf.Clamp(Mathf.RoundToInt(surveyPoint.x/1.16f)+1,0,2);
            internal bool CloseToBeam(int n)=>n is >=0 and <3 && Mathf.Abs(surveyPoint.x-RailX(n))<.437f;
            internal string SurveyHint(PackRun r)
            {
                int n=r.phase==1?r.Keel:r.NextSeam;
                string verb=r.phase==1?"Brace":r.plan==1?"Pad":"Cut";
                return "Bay "+(AtBay+1)+"   ·   "+(CloseToBeam(n)?verb+" here":
                    (surveyPoint.x<RailX(n)?"Bow":"Stern")+"   ·   "+verb+" at "+(n+1))+"   ·   O for overview";
            }
            internal void InspectBay(PackRun r,bool walk)
            {
                OnLiner=walk && MayInspect(r);
                spin=0;
                surveyPoint=new Vector2(0,-.51f);
                surveyYaw=0;surveyPitch=21;
                lens.fieldOfView=OnLiner?61:36;
                float h=2.014f*lens.farClipPlane*.8f*Mathf.Tan(lens.fieldOfView*Mathf.Deg2Rad*.5f);
                horizon.localScale=new Vector3(h*lens.aspect,h,1);
            }
            internal void ReadYard(PackRun r,float dt)
            {
                if(!MayInspect(r)){if(OnLiner)InspectBay(r,false);return;}
                var keys=Application.isFocused?Keyboard.current:null;
                if(keys==null)return;
                if(keys.oKey.wasPressedThisFrame)InspectBay(r,!OnLiner);
                if(!OnLiner)return;
                dt=Mathf.Clamp(dt,0,.1f);
                surveyYaw=Mathf.Repeat(surveyYaw+104*dt*(keys.rightArrowKey.ReadValue()-keys.leftArrowKey.ReadValue()),360);
                surveyPitch=Mathf.Clamp(surveyPitch+85*dt*(keys.downArrowKey.ReadValue()-keys.upArrowKey.ReadValue()),-59,72);
                PaceDeck(new Vector2(keys.dKey.ReadValue()-keys.aKey.ReadValue(),keys.wKey.ReadValue()-keys.sKey.ReadValue()),dt);
            }
            internal void PaceDeck(Vector2 axis,float dt)
            {
                if(!OnLiner)return;
                var stride=Quaternion.Euler(0,surveyYaw,0)*new Vector3(axis.x,0,axis.y);
                stride=Vector3.ClampMagnitude(stride,1)*(.939f*Mathf.Clamp(dt,0,.1f));
                surveyPoint.x=Mathf.Clamp(surveyPoint.x+stride.x,-1.57f,1.57f);
                surveyPoint.y=Mathf.Clamp(surveyPoint.y+stride.z,-.647f,.593f);
            }
            void PlaceLiner(int family)
            {
                if(!packets[family])
                {
                    var frame=packets[family]=NewPart("Retired vessel",works,Vector3.zero);
                    if(family==0)
                    {
                        Fit("MartenLiner",frame,new Vector3(0,-1.515f,0),1,90);
                        for(int j=-1;j<=1;j+=2)
                            Fit("MartenCabins",frame,new Vector3(j*2.687f,-.397f,0),.513f,90);
                    }
                    else
                    {
                        bool ice=family==1;
                        Fit(ice?"AukIce":"AukRiver",frame,Vector3.down*.426f);
                        Fit(ice?"AukLantern":"AukGallery",frame,new Vector3(2.684f,-.413f,0));
                        if(ice)
                        {
                            Fit("AukBridle",frame,new Vector3(-2.757f,-.411f,0));
                            for(int i=0;i<3;i++)
                            {
                                var pipe=interlocks[i]=NewPart("Crossover",frame,new Vector3(RailX(i)+.359f,-.934f,-1.272f));
                                var valve=Fit("SoundingValve",pipe,Vector3.zero,.914f);
                                valve.localRotation=Quaternion.Euler(-90,0,0);
                                var pin=Fit("SpratStay",pipe,Vector3.forward*.099f);
                                pin.localRotation=Quaternion.Euler(90,0,0);
                                pin.localScale=new Vector3(4.62f,.313f,4.62f);
                            }
                        }
                        else
                        {
                            for(int j=0;j<2;j++)
                            {
                                var hub=new Vector3(-2.736f,-.832f,(2*j-1)*1.367f);
                                paddles[j]=Fit("AukFloat",frame,hub);
                                Fit("AukCap",frame,hub);
                            }
                            clutch=Fit("CurlewWheel",frame,new Vector3(-2.736f,-.832f,-1.743f),.664f);
                        }
                    }
                }
                for(int i=0;i<3;i++)if(packets[i])packets[i].gameObject.SetActive(i==family);
            }
            void BuildYard()
            {
                Sea(-1.326f);
                works=NewPart("Old packet",space,Vector3.zero);
                overhead=Fit("MartenBridge",works,Vector3.zero);
                overhead.localScale=new Vector3(2.156f,1.398f,1.024f);
                dock=NewPart("Fitting pier",space,new Vector3(0,Salon-.206f,-2.841f));
                for(int i=0;i<3;i++)
                    Fit("VoluteFloor",dock,Vector3.right*((i-1)*3.79f));
                for(int j=0;j<6;j++)
                {
                    float x=(j-2.5f)*2.162f;
                    for(int side=0;side<2;side++)
                        Fit("WindwatchPole",dock,new Vector3(x,-2.27f,(side==0?1:-1)*1.234f),1.112f);
                }
                for(int j=0;j<3;j++)
                {
                    float x=RailX(j);
                    plating[j]=NewPart("Riveted bay",hero,Vector3.zero);
                    halls[j]=Fit("CurlewRib",plating[j],Vector3.zero);
                    Fit("CurlewLamp",plating[j],Vector3.up*1.622f,.873f);
                    hoists[j]=Fit("CurlewStrop",hero,Vector3.zero);
                    players[j]=Fit("CalderaHawser",hero,Vector3.zero);
                    drains[j]=Fit("SoundingValve",works,new Vector3(x,-.737f,-1.214f),1.63f);
                    var throat=Fit("SoundingCylinder",works,new Vector3(x,-.737f,-1.026f),.529f);
                    throat.localRotation=Quaternion.Euler(-90,0,0);
                }
                brace=Fit("TrestleRam",works,Vector3.zero);
                mark=Fit("DunlinPulse",works,Vector3.zero,.391f);
                TintStudy(mark,40);
                ratchet=Fit("CurlewWheel",space,Vector3.zero);
                strap=Fit("CurlewStrop",space,Vector3.zero,.477f);
                fall=Fit("CalderaHawser",space,Vector3.zero);
                quay=NewPart("Trophy stand",space,Vector3.zero);
                Fit("WindwatchBase",quay,Vector3.zero,1.28f);
                Fit("WindwatchPole",quay,Vector3.zero,1.251f);
                for(int j=0;j<3;j++)
                {
                    float x=(j-1)*9.631f;
                    float z=10.91f+2.73f*Mathf.Sin(j);
                    Fit("WayfarerIsland",blocks,new Vector3(x,-1.665f,z+1.62f),3.168f,j*61);
                    Fit("MartenBridge",blocks,new Vector3(x,-1.238f,z),.844f,j*17);
                    for(int end=-1;end<=1;end+=2)
                    {
                        var foot=new Vector3(x,-1.093f,z)+Quaternion.Euler(0,j*17,0)*Vector3.right*(end*1.942f);
                        Fit("VoluteFloor",blocks,foot,.604f,j*17);
                        Fit("WindwatchPole",blocks,foot-Vector3.up*1.89f,.944f);
                    }
                }
            }
            void ShowYard(PackRun r,float t,float dt,out Vector3 eye,out Vector3 focus)
            {
                bool sculpture=r.phase==6 || r.done && r.Plinth(r.lastPlinth)!=0;
                bool lifting=r.phase==5;
                bool geared=r.split && r.phase is 4 or 5;
                if(lastDock!=r.version)
                {
                    if(lastDock+1==r.version)DiveAudio.Play(lifting?"Bell":r.phase==2?"Bubbles":r.phase==3?"KeelKnock":"Click",.16f);
                    lastDock=r.version;
                    PlaceLiner(r.YardHull);
                    if(OnLiner && !MayInspect(r))InspectBay(r,false);
                    sky.SetFloat("_Grade",r.Style==0?-.381f:r.Style==1?.212f:.696f);
                    if(lastShift!=r.phase){spin=0;hoistTime=slingDrift=slingLift=0;lastShift=r.phase;}
                    dock.gameObject.SetActive(r.phase is 3 or 4 or 5 or 6 || sculpture);
                    works.gameObject.SetActive(!sculpture);
                    mark.gameObject.SetActive(r.Balancing || r.phase is 1 or 2 or 3 or 7 && !sculpture);
                    brace.gameObject.SetActive(r.phase is 2 or 3 or 7);
                    quay.gameObject.SetActive(sculpture);
                    strap.gameObject.SetActive(geared && !sculpture);
                    fall.gameObject.SetActive(geared && !sculpture);
                    ratchet.gameObject.SetActive(geared || sculpture || r.split && r.Strakes>0);
                }
                hoistTime+=dt;
                float u=Mathf.Clamp01(hoistTime*.299f);
                float height=lifting?1.15f*(Mathf.SmoothStep(0,1,u*3)-Mathf.SmoothStep(0,1,u*3-2)):0;
                float z=lifting?-2.841f*Mathf.SmoothStep(0,1,u*3-1):0;
                float response=dt==0?1:1-Mathf.Exp(-8*dt);
                slingDrift=Mathf.Lerp(slingDrift,r.Balancing?r.SlingOffset*.228f:0,response);
                slingLift=Mathf.Lerp(slingLift,r.Balancing?1:0,response);
                height=Mathf.Lerp(height,.924f,slingLift);
                z=Mathf.Lerp(z,-2.841f,slingLift);
                overhead.localPosition=new Vector3(0,-1.518f,z);
                int seam=r.NextSeam;
                float beam=RailX(r.Keel),flood=RailX(r.Signal);
                Vector3 bottom=new Vector3(beam,Salon,-.943f);
                Link(brace,bottom,bottom+new Vector3(.316f,1.392f,0),2.176f);
                brace.localScale=Vector3.Scale(brace.localScale,new Vector3(.469f,1,.469f));
                mark.localPosition=r.phase==2?new Vector3(flood,-.734f,-1.374f):
                    new Vector3(r.phase==3?RailX(seam):beam,Salon+.026f,-.553f);
                if(r.Balancing)mark.localPosition=new Vector3(geared?beam:0,Salon+.173f,-3.271f);
                if(r.phase==7)
                    mark.localPosition=r.YardHull==1?new Vector3(RailX(r.Bypass)+.359f,-.934f,-1.374f):
                        new Vector3(-2.736f,-.832f,-1.902f);
                mark.localScale=Vector3.one*(r.phase==7?r.YardHull==1?.16f:.43f:r.phase==2?.298f:.339f);
                mark.localRotation=Quaternion.Euler(r.phase is 2 or 7?-90:0,0,0)*Quaternion.Euler(0,18*t,0);
                if(r.YardHull==1)for(int i=0;i<3;i++)
                    interlocks[i].localRotation=Quaternion.Euler(0,0,i==r.Bypass && r.phase is >=2 and <=5?104:0);
                if(r.YardHull==2)
                {
                    float goal=r.phase==7?r.third*120:r.Ratchet*120;
                    if(r.phase<2 && !r.done)brakeAngle=Mathf.Repeat(brakeAngle+dt*33.5f,360);
                    else brakeAngle=Mathf.MoveTowardsAngle(brakeAngle,goal,242*dt);
                    var rotation=Quaternion.Euler(0,0,brakeAngle)*Quaternion.Euler(0,180,0);
                    clutch.localRotation=rotation;
                    foreach(var paddle in paddles)paddle.localRotation=rotation;
                }
                int form=r.TowerStyle;
                float rate=dt==0?1:1-Mathf.Exp(-dt*6);
                for(int j=0;j<3;j++)
                {
                    float x=RailX(j);
                    int side=j-1;
                    drains[j].localRotation=Quaternion.Euler(0,0,j==r.Signal && r.phase is >=3 and <=6?113:0)*Quaternion.Euler(-90,0,0);
                    bool cut=r.split && r.Severed(j);
                    bool showRig=!sculpture && !r.split && r.phase is 4 or 5;
                    hoists[j].gameObject.SetActive(showRig);
                    players[j].gameObject.SetActive(showRig);
                    Vector3 at=new Vector3(x+(r.split?0:slingDrift),Salon+(r.split?0:height),r.split?0:z);
                    float pitch=0,yaw=0;
                    if(sculpture)
                    {
                        at=form==0?new Vector3(x*1.345f,Salon+(j==1?1.764f:0),-2.82f):
                            form==1?new Vector3(0,Salon+1.575f*j,-2.82f):
                            new Vector3(x*1.225f,Salon+(j==1?.612f:0),-2.61f-.453f*side*side);
                        if(form==0)pitch=side*29;
                        if(form==1)yaw=47*j;
                        if(form==2)yaw=-48*side;
                    }
                    else if(cut)at=new Vector3((j<r.Keel?-1:1)*(2.479f+.793f*Mathf.Abs(j-r.Keel)),Salon,-2.737f);
                    plating[j].localPosition=Vector3.Lerp(plating[j].localPosition,at,cut || sculpture?rate:1);
                    plating[j].localRotation=Quaternion.Slerp(plating[j].localRotation,Quaternion.Euler(0,yaw,pitch),rate);
                    if(showRig)
                    {
                        hoists[j].localPosition=at+Vector3.up*1.553f;
                        Link(players[j],at+Vector3.up*2.793f,new Vector3(x,5.263f,z),1);
                    }
                }
                quay.localPosition=new Vector3(0,Salon-.199f,-3.935f);
                Vector3 gear=new Vector3(beam+slingDrift,Salon+.594f+height,z-.442f);
                if(sculpture)gear=new Vector3(0,Salon+1.687f,-4.17f);
                ratchet.localPosition=gear;
                ratchet.localRotation=Quaternion.Euler(0,180,(lifting || sculpture?17.331f:1.62f)*t);
                strap.localPosition=gear+Vector3.up*.317f;
                Link(fall,strap.localPosition+Vector3.up*.59f,new Vector3(beam,5.263f,gear.z),1);
                eye=new Vector3(-4.413f,2.48f,-10.316f);focus=new Vector3(0,1.146f,-.412f);
                if(OnLiner)
                {
                    eye=new Vector3(surveyPoint.x,Salon+.878f,surveyPoint.y);
                    focus=eye+Quaternion.Euler(surveyPitch,surveyYaw,0)*Vector3.forward;
                }
                else if(r.phase==7 && r.YardHull==1){eye=new Vector3(0,-.572f,-3.539f);focus=new Vector3(0,-.819f,-1.176f);}
                else if(r.phase==7){eye=new Vector3(-3.673f,-.041f,-4.317f);focus=new Vector3(-2.719f,-.492f,-1.491f);}
                else if(sculpture){eye=new Vector3(2.723f,2.142f,-11.714f);focus=new Vector3(0,form==1?2.091f:1.181f,-2.972f);}
                else if(r.phase==1){eye=new Vector3(beam*.364f,.895f,-3.768f);focus=new Vector3(beam*.698f,.592f,0);}
                else if(r.phase==2){eye=new Vector3(flood*.138f,-.541f,-3.45f);focus=new Vector3(flood*.106f,-.757f,-1.167f);}
                else if(r.phase==3){eye=new Vector3(-.284f,1.024f,-4.214f);focus=new Vector3(0,.523f,0);}
                else if(r.phase==4){eye=new Vector3(.388f,1.878f,-6.736f);focus=new Vector3(geared?beam:0,1.251f,0);}
                else if(lifting){eye=new Vector3(2.941f,2.873f,-10.325f);focus=new Vector3(geared?beam:0,1.286f+height*.77f,z);}
            }
        }
    }
}

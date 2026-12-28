using UnityEngine;
using BelowTheSurface.Player;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        internal sealed partial class PackVista
        {
            Transform watcher,stationBase,routes,signalLamp,colony,waterProbe,sealLight;
            Transform pipeRoom,pipeFlash,trimRig,returnedKeeper,returnCase,reefPointer;
            readonly Transform[] shorelines=new Transform[3],trimWheel=new Transform[3],trimMark=new Transform[6],slingLoad=new Transform[3];
            int opticFinish=-1;
            readonly Transform[] cutters=new Transform[3];
            Transform convoyLine,convoyMark;
            float replyTime;
            int litRevision=-1;
            readonly Transform[] gaps=new Transform[3],rocksByBuoy=new Transform[6],fittings=new Transform[3];
            int watchRevision=-1,watchPhase=-1;
            float bearingTime;
            bool onAir,wasHeld;
            internal float BearingTime=>bearingTime;
            Transform WatchOfficer(Transform parent,Vector3 at,float scale)
            {
                var keeper=NewPart("Watch officer",parent,at);
                keeper.localScale=Vector3.one*scale;
                FoundryPart("StillwaterKeeper",keeper,Vector3.zero);
                FoundryPart("StillwaterHelmet",keeper,Vector3.up*1.47f);
                return keeper;
            }
            void BuildHeadlands()
            {
                for(int i=0;i<3;i++)shorelines[i]=NewPart("Headland "+i,blocks,Vector3.zero);
                for(int n=0;n<5;n++)
                    Fit("OspreyStack",shorelines[0],new Vector3(-6.46f+3.432f*n,-1.764f,7.916f+n%2),.563f+.347f*Mathf.Sin(n*3.63f));
                // Toll Arch still carries its tide clock over the flooded quay.
                for(int n=0;n<3;n++)
                {
                    var at=new Vector3(-5.64f+n*5.05f,-1.11f,6.71f+.27f*n);
                    Fit("DovecoteQuay",shorelines[1],at,1.094f);
                    Fit(n==1?"DovecoteArch":"VesperArch",shorelines[1],at,n==1?1.28f:.814f);
                }
                Fit("TrestleBellhouse",shorelines[1],new Vector3(-5.35f,-1.103f,-.299f),1.43f);
                Fit("DovecoteQuay",shorelines[1],new Vector3(-5.35f,-1.111f,-.299f),.615f);
                // A second, open-frame leading light distinguishes Needle Point.
                var islet=new Vector3(5.21f,-1.53f,6.72f);
                TintStudy(Fit("ShrikeShoal",shorelines[2],islet,.803f),48);
                Fit("StillwaterTower",shorelines[2],islet+Vector3.up*.59f,.637f);
                for(int n=0;n<4;n++)
                {
                    var spur=Fit("OspreyStack",shorelines[2],new Vector3(-6.8f+n*2.214f,-1.643f,6.192f+n%2),.716f,83*n);
                    spur.localScale=new Vector3(.694f,n%2==0?1.574f:.963f,.739f);
                }
                returnedKeeper=WatchOfficer(stationBase,new Vector3(.974f,.481f,-.943f),.54f);
                returnCase=Fit("DovecoteChart",stationBase,new Vector3(1.069f,.98f,-1.14f),.591f,-16);
            }
            void BuildPipeRoom()
            {
                pipeRoom=NewPart("Listening gallery",bed,Vector3.zero);
                trimRig=NewPart("Recovery manifold",bed,Vector3.zero);
                for(int j=0;j<3;j++)
                {
                    var pipe=new Vector3((j-1)*2.63f,-.139f,.364f);
                    Fit("OspreyTube",pipeRoom,pipe,.581f);
                    Fit("TernValve",pipeRoom,pipe+Vector3.up*1.21f,.952f);
                    var cell=new Vector3((j-1)*1.521f,-.936f,-.581f);
                    Fit("OspreyMark",trimRig,cell,.923f);
                    trimWheel[j]=Fit("TernValve",trimRig,cell+Vector3.back*.346f,1.123f);
                    for(int k=0;k<2;k++)
                    {
                        var light=Fit("ChorusRipple",trimRig,cell+Vector3.up*(.57f+.283f*k),.297f);
                        TintStudy(light,40);
                        trimMark[j*2+k]=light;
                    }
                }
                pipeFlash=Fit("NightwatchWick",pipeRoom,Vector3.zero,1.237f);
                var pulley=new Vector3(0,.774f,.379f);
                Fit("CalderaPulley",trimRig,pulley+Vector3.up*.516f,.871f);
                slingLoad[0]=WatchOfficer(trimRig,pulley+Vector3.down*.485f,.475f);
                slingLoad[1]=Fit("DovecoteChart",trimRig,pulley,1.051f);
                slingLoad[2]=Fit("OspreyMark",trimRig,pulley+Vector3.down*.288f,.554f);
            }
            void BuildBlackReef()
            {
                Sea(-1.421f);
                surge.SetFloat("_Chart",1);
                surge.SetVector("_ReefA",new Vector4(-2.207f,1.916f,2.183f,0));
                stationBase=NewPart("Black Reef",blocks,new Vector3(-2.207f,-1.444f,1.916f));
                TintStudy(Fit("ShrikeShoal",stationBase,Vector3.zero),48);
                Fit("ShrikeTower",stationBase,Vector3.up*.739f);
                lightRig=Fit("ShrikeFresnel",stationBase,Vector3.up*3.566f);
                lamp=NewPart("Beam",lightRig,Vector3.forward*.387f).gameObject.AddComponent<Light>();
                lamp.type=LightType.Spot;lamp.range=24;lamp.spotAngle=31;lamp.intensity=67;
                lamp.color=new Color(1,.813f,.44f);
                watcher=WatchOfficer(stationBase,new Vector3(-.863f,.467f,-1.086f),.569f);
                Fit("CirrusHome",stationBase,new Vector3(1.119f,.391f,.529f),.64f,106);
                boat=Haven("Clipper",hero,new Vector3(2.21f,-1.365f,-.914f),.344f);
                signalLamp=Fit("NightwatchWick",hero,Vector3.zero,.914f);
                routes=NewPart("Safe passage",blocks,Vector3.zero);
                for(int j=0;j<3;j++)
                {
                    gaps[j]=Fit("ChorusRipple",routes,Vector3.zero,.726f);
                    TintStudy(gaps[j],40);
                    for(int side=0;side<2;side++)
                    {
                        var stack=rocksByBuoy[j*2+side]=Fit("ShrikeShoal",routes,Vector3.zero,.391f,j*92+side*137);
                        TintStudy(stack,48);
                    }
                }
                reefPointer=Fit("OspreyMark",routes,Vector3.zero,.541f);
                BuildHeadlands();
                var desk=new Vector3(.366f,.722f,-1.24f);
                fittings[0]=Fit("ShrikeFresnel",stationBase,desk+Vector3.up*.307f,.799f,-11);
                TintStudy(fittings[0],50);
                fittings[1]=Fit("TrestleBellhouse",stationBase,desk,.813f,15);
                fittings[2]=Fit("CalderaPulley",stationBase,desk+Vector3.up*.148f,.807f,169);
                bed=NewPart("Below the beacon",space,Vector3.zero);
                for(int j=0;j<6;j++)
                {
                    var p=new Vector3((j%3-1)*2.84f,-1.744f,(j/3)*3.16f-.284f);
                    TintStudy(Fit("CinchWall",bed,p,.963f,j*61),48);
                    if(j>=3)TintStudy(Fit("CormorantKelp",bed,p,.817f+.328f*Mathf.Cos(j*4.6f)),37);
                }
                colony=Fit("ShrikeColony",bed,Vector3.zero,.651f);
                TintStudy(colony,46);
                waterProbe=Fit("WhorlProbe",bed,Vector3.zero,1.011f,74);
                sealLight=Fit("ChorusRipple",bed,Vector3.zero,.41f);
                TintStudy(sealLight,40);
                BuildPipeRoom();
            }
            void ShowManifold(PackRun r,float rate,float t,out Vector3 eye,out Vector3 focus)
            {
                int load=!r.HasKeeper(r.ReefPost)?0:r.HasLog(r.ReefPost)?2:1;
                for(int i=0;i<3;i++)
                {
                    int air=i==0?r.first:i==1?r.second:r.choice;
                    var valve=trimWheel[i];
                    valve.localRotation=Quaternion.Slerp(valve.localRotation,Quaternion.Euler(-90,0,air*59),rate);
                    for(int k=0;k<2;k++)trimMark[2*i+k].gameObject.SetActive(k<air);
                    slingLoad[i].gameObject.SetActive(i==load);
                }
                var sling=slingLoad[load];
                sling.localRotation=Quaternion.Slerp(sling.localRotation,Quaternion.Euler(load==1?-57:0,load==0?0:180,
                    (r.choice-r.first)*8+Mathf.Sin(t*1.52f)*1.36f),rate);
                focus=new Vector3(0,.087f,-.224f);
                eye=focus+new Vector3(.106f,.375f,-5.839f);
            }
            void ShowConvoy(PackRun r,float t,float dt,out Vector3 eye,out Vector3 focus)
            {
                if(!convoyLine)
                {
                    convoyLine=NewPart("Dusk arrivals",blocks,Vector3.zero);
                    for(int i=0;i<3;i++)
                        cutters[i]=Haven("Clipper",convoyLine,Vector3.zero,.273f);
                    convoyMark=Fit("ChorusRipple",convoyLine,Vector3.zero,.892f);
                    TintStudy(convoyMark,40);
                }
                convoyLine.gameObject.SetActive(true);
                boat.gameObject.SetActive(false);
                sky.SetFloat("_Salt",1);
                keyLight.intensity=24;
                if(litRevision!=r.version){replyTime=0;litRevision=r.version;spin=0;}
                replyTime=(replyTime+dt)%4.6f;
                for(int i=0;i<3;i++)
                {
                    bool docked=r.ConvoyRole(i)==r.LeadBoat;
                    var place=docked?new Vector3(-.17f,-1.37f,.657f):
                        new Vector3((i-1)*3.171f,-1.37f,-3.124f+.087f*Mathf.Sin(t*.473f+i));
                    cutters[i].localPosition=place+Vector3.up*(.031f*Mathf.Sin(t*1.17f+i));
                    cutters[i].localRotation=Quaternion.Euler(0,docked?164:17-i*13,2*Mathf.Sin(t+i));
                }
                var ship=cutters[r.LitBoat].localPosition;
                convoyMark.localPosition=ship+Vector3.up*.083f;
                convoyMark.localRotation=Quaternion.Euler(0,t*27,0);
                var heading=ship-lightRig.localPosition-stationBase.localPosition;
                lightRig.localRotation=Quaternion.LookRotation(heading.normalized,Vector3.up);
                float beat=replyTime%2.3f;
                bool outbound=replyTime<2.3f;
                int count=outbound?r.SendCount(r.LitBoat):r.ReplyCount(r.LitBoat);
                bool blink=beat<count*.56f && beat%.56f<.32f;
                lamp.enabled=outbound && blink;
                signalLamp.gameObject.SetActive(!outbound && blink);
                signalLamp.localPosition=ship+Vector3.up*.85f;
                focus=new Vector3(0,.18f,-1.347f);
                eye=focus+new Vector3(.233f,6.031f,-11.073f);
            }
            void ShowReef(PackRun r,float t,float dt,out Vector3 eye,out Vector3 focus)
            {
                bool day=r.phase==0 && !r.done,night=r.phase==1,rescue=r.phase==2,dive=r.phase==3,refit=r.phase==4 || r.done;
                bool listening=r.phase==5,trim=r.phase==6,under=dive || listening || trim;
                float rate=dt==0 || watchPhase!=r.phase?1:1-Mathf.Exp(-dt*4.14f);
                if(watchRevision!=r.version)
                {
                    if(watchRevision+1==r.version && watchRevision>=0)
                        DiveAudio.Play(dive?"EchoBlip":refit?"Bell":rescue || trim?"KeelKnock":"Click",.153f);
                    if(listening){bearingTime=0;onAir=false;}
                    for(int n=0;n<3;n++)shorelines[n].gameObject.SetActive(r.ReefPost==n);
                    returnedKeeper.gameObject.SetActive(r.HasKeeper(r.ReefPost));
                    returnCase.gameObject.SetActive(r.HasLog(r.ReefPost));
                    watchRevision=r.version;
                }
                if(watchPhase!=r.phase)
                {
                    watchPhase=r.phase;spin=0;
                    blocks.gameObject.SetActive(!under);
                    hero.gameObject.SetActive(!under && !refit);
                    filter.gameObject.SetActive(!under);
                    bed.gameObject.SetActive(under);
                    colony.gameObject.SetActive(dive);
                    waterProbe.gameObject.SetActive(dive || listening);
                    sealLight.gameObject.SetActive(dive || listening);
                    pipeRoom.gameObject.SetActive(listening);
                    trimRig.gameObject.SetActive(trim);
                    routes.gameObject.SetActive(rescue);
                    signalLamp.gameObject.SetActive(night);
                    sky.SetFloat("_Salt",day || refit?2:under?0:1);
                    keyLight.intensity=day?54:refit?42:13;
                    rimLight.intensity=under?41:19;
                    bearingTime=0;onAir=false;
                }
                if(wasHeld && !r.HoldChart){bearingTime=0;onAir=false;}
                wasHeld=r.HoldChart;
                bool answer=listening && r.second!=0;
                if(night && !r.HoldChart || answer)bearingTime=(bearingTime+dt)%6.75f;
                int mark=(int)(bearingTime/2.25f);
                float beat=bearingTime%2.25f;
                int pulses=answer?r.PipeTap(r.first,mark):night?r.Aspect(mark)+1:0;
                bool flash=beat<pulses*.516f && beat%.516f<.282f;
                if(flash && !onAir && !r.HoldChart)DiveAudio.Play("EchoBlip",.145f);
                onAir=flash;
                signalLamp.gameObject.SetActive(night && flash);
                if(trim){ShowManifold(r,rate,t,out eye,out focus);return;}
                if(listening)
                {
                    float x=(r.first-1)*2.63f;
                    pipeFlash.gameObject.SetActive(answer && flash);
                    pipeFlash.localPosition=new Vector3(x,-.116f,-.529f);
                    sealLight.gameObject.SetActive(answer);
                    sealLight.localPosition=new Vector3(x,-.143f,-.552f);
                    sealLight.localRotation=Quaternion.Euler(90,0,46*t);
                    waterProbe.localPosition=Vector3.Lerp(waterProbe.localPosition,new Vector3(x,-.987f,-1.392f),rate);
                    waterProbe.localRotation=Quaternion.Euler(0,212,4*Mathf.Sin(t));
                    eye=new Vector3(0,.094f,-6.382f);focus=Vector3.zero;
                    return;
                }
                int gear=r.done?r.station:r.phase==4?r.first+1:r.station;
                int finish=day && !r.Repaired?49:gear==1?50:3;
                if(opticFinish!=finish)
                {
                    opticFinish=finish;
                    TintStudy(lightRig,finish);
                }
                for(int s=0;s<3;s++)fittings[s].gameObject.SetActive(gear==s+1);
                float roll=Mathf.Sin(t)*1.36f;
                watcher.localRotation=Quaternion.Euler(roll,11+4*Mathf.Sin(t*.61f),0);
                if(r.OnConvoy){ShowConvoy(r,t,dt,out eye,out focus);return;}
                if(convoyLine && convoyLine.gameObject.activeSelf)
                {
                    convoyLine.gameObject.SetActive(false);boat.gameObject.SetActive(true);
                    sky.SetFloat("_Salt",day || refit?2:under?0:1);
                    keyLight.intensity=day?54:refit?42:13;
                }
                lightRig.localRotation=Quaternion.Euler(0,(day?180+(r.first-r.Dial)*27:177+28*Mathf.Sin(bearingTime*1.15f)),0);
                lamp.enabled=night || rescue;
                lamp.color=gear==1?new Color(1,.246f,.127f):new Color(1,.813f,.44f);
                eye=new Vector3(2.84f,2.639f,-10.931f);
                focus=new Vector3(0,.339f,0);
                if(dive)
                {
                    var location=new Vector3((r.EchoLane-1)*1.728f,.978f-r.EchoDepth*.966f,.337f);
                    colony.localPosition=location;
                    colony.localRotation=Quaternion.Euler(11*Mathf.Sin(t*.873f),180,6*t);
                    colony.localScale=Vector3.one*(.598f+.024f*Mathf.Sin(t*3.17f));
                    sealLight.localPosition=location-Vector3.forward*.351f;
                    sealLight.localRotation=Quaternion.Euler(90,0,-47*t);
                    var to=new Vector3((r.first-1)*1.728f,.978f-r.second*.966f,-.646f);
                    waterProbe.localPosition=Vector3.Lerp(waterProbe.localPosition,to,rate);
                    waterProbe.localRotation=Quaternion.Euler(roll,236+roll,roll*3);
                    eye=new Vector3(-.43f,.328f,-6.726f);focus=Vector3.zero;
                    return;
                }
                var destination=new Vector3(2.168f,-1.371f,-1.124f);
                if(rescue)
                {
                    for(int j=0;j<3;j++)
                    {
                        float z=-3.126f+j*2.774f;
                        int slot=r.ReefGap(j);
                        var buoy=gaps[j];
                        buoy.gameObject.SetActive(j==r.second || gear==2 && j==r.second+1);
                        buoy.localPosition=new Vector3(2.68f+(slot-1)*2.233f,-1.299f,z);
                        buoy.localRotation=Quaternion.Euler(0,t*28,0);
                        for(int i=0;i<2;i++)rocksByBuoy[j*2+i].localPosition=new Vector3(2.68f+((slot+i+1)%3-1)*2.233f,-1.352f,z);
                    }
                    reefPointer.localPosition=new Vector3(2.68f+(r.ReefGap(r.second)-1)*2.233f,-1.361f,-3.126f+r.second*2.774f);
                    destination=new Vector3(2.68f+(r.first-1)*2.233f,-1.361f,-5.086f+2.774f*r.second);
                    focus=new Vector3(2.38f,-1.14f,-1.94f);
                    eye=focus+new Vector3(.011f,17.68f,-5.82f);
                }
                boat.localPosition=Vector3.Lerp(boat.localPosition,destination+Vector3.up*.029f*roll,rate);
                boat.localRotation=Quaternion.Euler(roll,rescue?0:81,roll*1.87f);
                signalLamp.localPosition=boat.localPosition+Vector3.up*.92f;
                if(day && r.second==1)
                {
                    focus=stationBase.localPosition+Vector3.up*3.616f;
                    eye=focus+new Vector3(.297f,.146f,-2.177f);
                }
                if(day && r.second==2 || refit)
                {
                    focus=stationBase.localPosition+(refit?new Vector3(.316f,1.028f,-1.259f):new Vector3(-.886f,1.029f,-1.29f));
                    eye=focus+new Vector3(-.43f,.261f,-2.32f);
                }
            }
        }
    }
}

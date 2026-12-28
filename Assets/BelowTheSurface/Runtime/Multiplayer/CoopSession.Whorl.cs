using UnityEngine;
using UnityEngine.InputSystem;
using BelowTheSurface.Player;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        internal sealed partial class PackVista
        {
            Transform listener,iris,reference,flow,screw;
            readonly Transform[] bubbles=new Transform[5];
            int pulseStamp=-1,pulsePhase=-1,oldPatient=-1;
            float reveal;
            internal static int ProbeKey(PackRun r)
            {
                if(r.game!=4 || r.phase!=1 && !r.Escort && !r.InNursery || !Application.isFocused)return -1;
                var k=Keyboard.current;
                if(k==null)return -1;
                if(k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame)return 4;
                if(k.aKey.wasPressedThisFrame || k.leftArrowKey.wasPressedThisFrame)return 0;
                if(k.dKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame)return 1;
                if(k.wKey.wasPressedThisFrame || k.upArrowKey.wasPressedThisFrame)return 2;
                if(k.sKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame)return 3;
                return -1;
            }
            Transform brook,dawn,shoalRing,twinRing,jetRing,calfRing,calfStar,quietGaps;
            readonly Transform[] debris=new Transform[15];
            int lastFold=-1;
            float sweepTime;
            void BuildBrook()
            {
                brook=NewPart("Sheltered channels",space,Vector3.zero);
                dawn=Fit("CirrusPulse",brook,new Vector3(0,0,5.8f));
                TintStudy(dawn,39);
                Transform Ring(int tint)
                {
                    var rim=Fit("DunlinPulse",brook,Vector3.zero);
                    TintStudy(rim,tint);
                    return rim;
                }
                jetRing=Ring(40);
                shoalRing=Ring(55);
                twinRing=Ring(55);
                calfRing=Ring(37);
                calfStar=Fit("NightwatchPearl",brook,Vector3.zero,.116f);
                TintStudy(calfStar,55);
                for(int j=0;j<debris.Length;j++)
                {
                    var seed=Fit("NightwatchPearl",brook,Vector3.zero,.036f+.026f*(j%4));
                    TintStudy(seed,j%3==0?55:40);
                    debris[j]=seed;
                }
                brook.gameObject.SetActive(false);
            }
            void RideBrook(PackRun r,int patient,float t,float dt,float twist,float breath,out Vector3 eye,out Vector3 focus)
            {
                if(lastFold!=r.FoldId)
                {
                    sweepTime=lastFold<0?1:0;
                    lastFold=r.FoldId;
                }
                sweepTime=Mathf.Min(1,sweepTime+dt*1.26f);
                float travel=Mathf.SmoothStep(0,1,sweepTime);
                float surge=1-travel;
                float roll=patient==2?-32*surge:0;
                float speed=1-Mathf.Exp(-dt*7.9f);
                // The gap is projected from the pilot's view. Its axis, the
                // nose of the skiff and the beacons stay aligned at all depths.
                spin=0;
                eye=new Vector3(0,0,-3.781f);
                focus=new Vector3(0,0,1);
                Vector3 Axis(int x,int y,float z)
                {
                    float distance=(z+3.781f)/4.146f;
                    return new Vector3((x-1)*.708f*distance,(y-1)*.494f*distance,z);
                }
                float tempo=patient==1?1.8f:patient==2?.75f:1;
                var ship=Axis(r.first,r.second,-1.064f+.059f*breath+.616f*surge);
                var rate=dt==0?1:speed;
                var drift=ship-hero.localPosition;
                hero.localPosition=Vector3.Lerp(hero.localPosition,ship,rate);
                hero.localRotation=Quaternion.Euler(2*twist-16*drift.y,4*twist+17*drift.x,roll-21*drift.x);
                hero.localScale=Vector3.one*.581f;
                if(r.Remedy!=0)screw.localRotation=Quaternion.Euler(0,180,t*458);
                float open=1.533f+.092f*breath;
                var organ=halls[patient];
                organ.localPosition=new Vector3(.109f*twist,.074f*breath,1.025f+3.032f*surge);
                organ.localRotation=Quaternion.Euler(0,180,r.FoldId*31+twist*6+roll);
                organ.localScale=new Vector3(open,open,1.182f);
                storm.localPosition=new Vector3(0,0,-1.97f*travel);
                storm.localRotation=Quaternion.Euler(0,180,2*twist+roll+r.FoldId*19);
                storm.localScale=new Vector3(1.51f,1.51f,1.623f);
                dawn.localPosition=new Vector3(0,0,7.554f-1.97f*travel);
                dawn.localRotation=Quaternion.Euler(0,180,195-3*twist-roll*.52f);
                dawn.localScale=new Vector3(1.427f,1.427f,1.618f);
                float mouth=.365f+2.077f*surge;
                float scale=(mouth+3.781f)/4.146f;
                void Mark(Transform rim,int x,int y,float radius,float rate)
                {
                    rim.localPosition=Axis(x,y,mouth);
                    rim.localRotation=Quaternion.Euler(90,0,0)*Quaternion.Euler(0,rate*t,0);
                    rim.localScale=Vector3.one*(scale*radius*(.983f+.077f*breath));
                }
                Mark(jetRing,r.JetLane,r.JetLevel,r.InJet?.381f:.267f,34);
                calfRing.gameObject.SetActive(r.QuietRoute);
                calfStar.gameObject.SetActive(r.QuietRoute);
                if(r.QuietRoute)
                {
                    Mark(calfRing,r.QuietRing,r.QuietLevel,r.ByCalf?.39f:.292f,23);
                    calfStar.localPosition=calfRing.localPosition;
                    calfStar.localScale=Vector3.one*(scale*(.112f+.017f*twist));
                }
                shoalRing.gameObject.SetActive(r.HasAlcove);
                twinRing.gameObject.SetActive(r.HasAlcove);
                if(r.HasAlcove)
                {
                    Mark(shoalRing,r.CoveLane,r.CoveLevel,r.InCove?.395f:.281f,-26);
                    Mark(twinRing,r.CoveLane,r.CoveLevel,r.InCove?.32f:.205f,21);
                }
                float direction=r.first==0?1:-1;
                var calf=players[0];
                var tow=ship+new Vector3(direction*(.518f+.077f*twist),.151f*twist,.871f+.196f*breath+.631f*surge);
                calf.localPosition=Vector3.Lerp(calf.localPosition,tow,dt==0?1:1-Mathf.Exp(-dt*3.71f));
                calf.localRotation=Quaternion.Euler(twist*11,-direction*(22+9*breath),roll*.56f+breath*9);
                for(int k=0;k<debris.Length;k++)
                {
                    float f=(.278f*t*tempo+k*.191f+travel*.446f)%1;
                    float angle=k*2.4f+f*(patient==2?1.772f:.48f)+twist*.217f;
                    float d=1.023f+.323f*Mathf.Sin(k*3.81f+f*3.14f);
                    debris[k].localPosition=new Vector3(Mathf.Cos(angle)*d,Mathf.Sin(angle)*d,5.1f-7.361f*f);
                    debris[k].localRotation=Quaternion.Euler(t*49,angle*60,28*k);
                }
                for(int i=0;i<bubbles.Length;i++)
                {
                    bool vent=r.Remedy==2;
                    bubbles[i].gameObject.SetActive(vent);
                    if(!vent)continue;
                    float h=(.69f*t+i*.2f)%1;
                    bubbles[i].localPosition=Vector3.Lerp(ship,tow,h)+new Vector3(.039f*Mathf.Sin(5*h),.112f*Mathf.Sin(h*Mathf.PI),0);
                }
            }
            static Vector3 NurseryPoint(int x,int y,float z)=>new Vector3((x-1)*.21f,(y-1)*.143f,1)*(z+3.72f)-Vector3.forward*3.72f;
            void ShowNursery(PackRun r,float t,float rate,float breath)
            {
                var p=r.CalfPosition;
                spin=0;
                if(!quietGaps)
                {
                    quietGaps=NewPart("The nursery",space,Vector3.zero);
                    for(int y=0;y<3;y++)for(int x=0;x<3;x++)
                        TintStudy(Fit("NightwatchPearl",quietGaps,NurseryPoint(x,y,.086f),.091f),55);
                }
                quietGaps.gameObject.SetActive(true);
                reference.gameObject.SetActive(true);
                reference.localPosition=NurseryPoint(r.QuietLane(p.found),r.QuietDepth(p.found),.03f);
                reference.localRotation=Quaternion.Euler(90,0,0)*Quaternion.Euler(0,t*33,0);
                reference.localScale=Vector3.one*(.331f+.039f*breath);
                listener.gameObject.SetActive(true);
                listener.localPosition=Vector3.Lerp(listener.localPosition,NurseryPoint(p.x,p.y,-.47f),rate);
                listener.localRotation=Quaternion.Euler(5*breath,208,-7*breath);
                iris.localRotation=Quaternion.Euler(0,180,t*(p.strokes%3==2?143:37));
                var calf=players[0];
                calf.localPosition=Vector3.Lerp(calf.localPosition,NurseryPoint(p.x,p.y,1.31f)+
                    new Vector3(p.x==2?-1.097f:1.097f,(p.y==2?-.22f:.22f)+.083f*breath,0),rate*.63f);
                calf.localRotation=Quaternion.Euler(6*breath,p.x==2?80:-80,4*breath);
                hero.localPosition=new Vector3(-1.431f,-.521f,-.354f);
                hero.localScale=Vector3.one*.774f;
                flow.gameObject.SetActive(false);
                foreach(var bubble in bubbles)bubble.gameObject.SetActive(false);
            }
            void BuildPulse()
            {
                BuildBrook();
                storm=Fit("CirrusPulse",blocks,Vector3.zero,1.382f);
                TintStudy(storm,39);
                for(int i=0;i<3;i++)
                {
                    halls[i]=Fit(i==0?"WhorlFringe":i==1?"WhorlPlume":"WhorlCoil",blocks,new Vector3(0,0,.647f),1.11f);
                    TintStudy(halls[i],45+i);
                }
                Fit("PelicanShell",hero,Vector3.zero,.179f);
                Window(Fit("PelicanGlass",hero,Vector3.forward*.076f,.179f));
                screw=Fit("PelicanScrew",hero,Vector3.back*.723f,.179f);
                listener=Fit("WhorlProbe",space,Vector3.zero,.674f);
                iris=Fit("WhorlSensor",listener,new Vector3(0,0,-.198f),type==2?1.248f:.973f);
                if(type==1)Fit("WhorlSensor",listener,new Vector3(0,0,.003f),.854f,180);
                players[0]=Pod(.258f);
                reference=Fit("DunlinPulse",space,Vector3.zero,.398f);
                TintStudy(reference,40);
                flow=Fit("DunlinPulse",space,Vector3.zero,.533f);
                TintStudy(flow,40);
                for(int i=0;i<5;i++)
                {
                    bubbles[i]=Fit("NightwatchPearl",space,Vector3.zero,.19f+i*.023f);
                    TintStudy(bubbles[i],40);
                }
            }
            void ShowPulse(PackRun r,float t,float dt,out Vector3 eye,out Vector3 focus)
            {
                bool file=r.phase==4 || r.done,probe=r.phase==1;
                int patient=file?r.CaseNote/3:r.Patient;
                if(r.phase==4 && r.foldIndex>0)patient=r.foldIndex<=3?0:r.foldIndex<=7?1:2;
                int remedy=file?r.CaseNote%3:r.Remedy;
                if(pulseStamp!=r.version)
                {
                    if(pulseStamp>0 && pulseStamp+1==r.version)
                        DiveAudio.Play(file?"Bubbles":r.phase==2?"EchoBlip":r.phase==0?"Pulse":"Click",.16f);
                    pulseStamp=r.version;
                }
                if(pulsePhase!=r.phase || oldPatient!=patient)
                {
                    spin=0;reveal=0;pulsePhase=r.phase;oldPatient=patient;
                    for(int i=0;i<3;i++)halls[i].gameObject.SetActive(i==patient);
                    sky.SetFloat("_Grade",patient==0?-.48f:patient==1?.56f:0);
                }
                reveal=Mathf.Min(1,reveal+dt*.679f);
                float passage=Mathf.SmoothStep(0,1,reveal);
                float pulse=t*(patient==0?1.792f:patient==1?3.189f:1.241f);
                float breath=(.5f+.5f*Mathf.Sin(pulse))*(r.phase==0 && r.second==1?.224f:1);
                float twist=Mathf.Cos(pulse*.65f);
                float rate=1-Mathf.Exp(-dt*7.27f);
                storm.localScale=Vector3.one*(1.38f+.046f*breath);
                storm.localRotation=Quaternion.Euler(0,180,twist*2.61f);
                var tissue=halls[patient];
                float aperture=Mathf.Lerp(1.197f,1.548f,r.phase>=3 || file?passage:0)+.127f*breath;
                tissue.localScale=new Vector3(aperture,aperture*(.981f+.032f*twist),1.11f);
                tissue.localRotation=Quaternion.Euler(1.6f*twist,180,(patient==2?13:4.76f)*twist);
                bool shade=(r.phase>=3 || file) && remedy==1;
                keyLight.intensity=shade?5:37;
                rimLight.intensity=shade?11:31;
                if(brook.gameObject.activeSelf!=r.Escort)brook.gameObject.SetActive(r.Escort);
                if(r.InNursery)
                {
                    ShowNursery(r,t,dt==0?1:rate,breath);
                    eye=Vector3.back*3.72f;focus=Vector3.zero;
                    return;
                }
                if(quietGaps && quietGaps.gameObject.activeSelf)
                {
                    quietGaps.gameObject.SetActive(false);
                    hero.localScale=Vector3.one;
                }
                if(r.Escort)
                {
                    reference.gameObject.SetActive(false);
                    flow.gameObject.SetActive(false);
                    listener.gameObject.SetActive(false);
                    RideBrook(r,patient,t,dt,twist,breath,out eye,out focus);
                    return;
                }
                if(lastFold>=0)
                {
                    hero.localScale=Vector3.one;
                    storm.localPosition=Vector3.zero;
                    foreach(var wall in halls)wall.localPosition=Vector3.forward*.647f;
                    lastFold=-1;
                }
                var ship=new Vector3(-.718f,-.218f+.042f*twist,-.934f+.089f*breath);
                if(r.phase==0 && !file)ship.x+=(r.first-1)*.17f;
                if(probe || r.phase==2)ship+=new Vector3(-.202f,-.098f,.204f);
                if(file)ship+=new Vector3(.24f,.046f,1.229f*passage);
                hero.localPosition=dt==0?ship:Vector3.Lerp(hero.localPosition,ship,rate);
                hero.localRotation=Quaternion.Euler(7*breath,19+twist*4,-4*twist);
                if(!file || remedy!=0)screw.localRotation=Quaternion.Euler(0,180,t*313);
                var animal=players[0];
                float exitX=.568f*(r.ExitLane-1);
                float toward=file?passage:r.phase==3?.23f*passage:0;
                animal.localPosition=new Vector3(Mathf.Lerp(.278f,exitX,toward)+.132f*twist,.087f+.089f*breath,1.242f+2.056f*toward);
                animal.localRotation=Quaternion.Euler(7*twist,Mathf.Lerp(111,0,toward),8*breath);
                reference.gameObject.SetActive(probe);
                listener.gameObject.SetActive(!file && r.phase!=0);
                if(probe || r.phase==2 || r.phase==3)
                {
                    var mark=new Vector3((r.ProbeLane-1)*.723f,(r.ProbeHeight-1)*.512f,-.147f);
                    reference.localPosition=mark;
                    reference.localRotation=Quaternion.Euler(90,0,0)*Quaternion.Euler(0,t*39,0);
                    float ring=(r.Attuned?.282f:.346f)+.028f*twist;
                    reference.localScale=Vector3.one*ring;
                    var goal=new Vector3((r.first-1)*.723f,(r.second-1)*.512f,-.149f);
                    if(r.phase==2)goal=new Vector3(.691f,-.414f,-.213f);
                    if(r.phase==3)goal=Vector3.Lerp(goal,new Vector3(exitX,-.141f,.691f),passage);
                    listener.localPosition=dt==0?goal:Vector3.Lerp(listener.localPosition,goal,rate);
                    listener.localRotation=Quaternion.Euler(4*twist,180+26+11*breath,-7*twist);
                    iris.localRotation=Quaternion.Euler(0,180,t*51);
                }
                flow.gameObject.SetActive(r.phase==3 || r.phase==0 && !file);
                flow.localPosition=new Vector3(r.phase==3?exitX:(r.Channel-1)*.682f,.218f,.897f+breath*.117f);
                flow.localRotation=Quaternion.Euler(90,0,0)*Quaternion.Euler(0,t*28,0);
                flow.localScale=Vector3.one*(.322f+.043f*twist);
                for(int i=0;i<5;i++)
                {
                    bool vent=remedy==2 && (file || r.phase==3);
                    bubbles[i].gameObject.SetActive(vent);
                    if(!vent)continue;
                    float b=(t*.48f+i*.2f)%1;
                    bubbles[i].localPosition=new Vector3(exitX+.083f*Mathf.Sin(7*b),-.478f+b*1.347f,.654f+1.212f*b);
                }
                focus=new Vector3(0,0,probe?-.047f:.246f);
                eye=probe?new Vector3(.012f,0,-3.724f):new Vector3(.406f,.096f,-3.766f);
            }
        }
    }
}

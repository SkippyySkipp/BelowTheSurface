using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        internal sealed partial class PackVista
        {
            Transform pulley,bothy,weatherCups,bed,glassCore,chime,echo;
            Transform plumb,crag,craterLake,outerIslets;
            int skyCut=-1,mountedRig=-1;
            readonly Transform[] flightTools=new Transform[3],screws=new Transform[2];
            readonly Transform[] lakeFish=new Transform[7],lakeJet=new Transform[7],lakeVortex=new Transform[4];
            Transform fishCloud,lakeTrace;
            Transform fogLine,blindSpot,linePulse;
            Transform[] guideBuoys;
            Light lakeLamp;
            int priorLayer=-1,priorSurvey=-1;
            static readonly string[] FlightTool={"LarkPlanes","LarkGlass","LarkEngine"};
            void FitFlightRig(int slot,float time,bool docked)
            {
                if(slot!=mountedRig)
                {
                    if(mountedRig>=0)flightTools[mountedRig].gameObject.SetActive(false);
                    mountedRig=slot;
                    balloon.localScale=new Vector3(.821f,.821f,.764f+slot*.074f);
                    var rig=flightTools[slot];
                    if(!rig)
                    {
                        // Gear shares the envelope's origin and scale, even during a refit.
                        rig=flightTools[slot]=FoundryPart(FlightTool[slot],balloon,Vector3.zero);
                        // Haven turns a world prop to face out. This part is
                        // already in the envelope's imported local axes.
                        rig.localRotation=Quaternion.identity;
                        if(slot==2)
                            for(int i=0;i<2;i++)screws[i]=FoundryPart("LarkScrew",rig,
                                new Vector3(i==0?-1.522f:1.522f,-1.331f,1.188f));
                    }
                    rig.gameObject.SetActive(true);
                }
                if(slot==2)
                    for(int i=0;i<2;i++)screws[i].localRotation=Quaternion.Euler(0,0,(i==0?1:-1)*time*(docked?28:478));
            }
            void BuildSky(PackRun r)
            {
                Sea(-3.45f);
                surge.SetFloat("_Chart",1);
                surge.SetFloat("_Caldera",1);
                surge.SetVector("_ReefA",new Vector4(0,0,6.16f,6.16f));
                for(int slot=0;slot<3;slot++)
                {
                    var crest=landmarks[slot]=Fit(slot==0?"CalderaFold":slot==1?"CalderaGrove":"CalderaNeedle",blocks,Vector3.zero);
                    TintStudy(crest,slot==1?43:41);
                }
                var basin=craterLake=Instantiate(filter,blocks,false);
                basin.name="Crater lake";
                basin.localPosition=Vector3.zero;
                basin.localScale=Vector3.one*6.56f;
                var splash=new MaterialPropertyBlock();
                splash.SetFloat("_Lake",1);
                basin.GetComponent<MeshRenderer>().SetPropertyBlock(splash);
                crag=Fit("CalderaRim",blocks,Vector3.zero);
                TintStudy(crag,41);
                outerIslets=NewPart("Outlying stacks",blocks,Vector3.zero);
                for(int i=0;i<5;i++)
                {
                    float span=(i-2)*6.37f;
                    Fit("WayfarerIsland",outerIslets,new Vector3(span,-3.65f,9.55f+Mathf.Cos(i)*2),3.15f,i*72);
                    Fit("OspreyStack",outerIslets,new Vector3(span,-3.45f,9.55f+Mathf.Cos(i)*2),.73f+.33f*Mathf.Sin(i*3.45f));
                }
                storm=Fit("CalderaFunnel",blocks,Vector3.zero,1.49f);
                TintStudy(storm,42);
                balloon=Fit("CirrusEnvelope",hero,Vector3.zero,1,68);
                FoundryPart("LarkGondola",balloon,Vector3.zero).localRotation=Quaternion.identity;
                FitFlightRig(r.ShownRig,0,true);
                pulley=Fit("CalderaPulley",hero,new Vector3(0,-1.767f,0),.63f,68);
                lift=Fit("CinchBasket",space,Vector3.zero,.45f,23);
                plumb=Fit("CalderaHawser",space,Vector3.zero);
                echo=Fit("ChorusRipple",blocks,Vector3.zero,.851f);
                TintStudy(echo,40);

                bothy=NewPart("Sheltered ledge",blocks,new Vector3(3.647f,.638f,0));
                Fit("CalderaBothy",bothy,Vector3.zero,1,14);
                Fit("CalderaFlask",bothy,new Vector3(-.574f,.046f,-.633f),.411f,15);
                var gear=new Vector3(.415f,.047f,-.634f);
                halls[0]=NewPart("Wind recorder",bothy,gear);
                halls[0].localScale=Vector3.one*.558f;
                foreach(string part in new[]{"WindwatchBase","WindwatchPole"})FoundryPart(part,halls[0],Vector3.zero);
                FoundryPart("WindwatchClock",halls[0],new Vector3(0,1.337f,-.211f));
                FoundryPart("WindwatchHand",halls[0],new Vector3(0,1.337f,-.292f));
                weatherCups=FoundryPart("WindwatchCups",halls[0],Vector3.up*2.187f);
                halls[1]=Fit("CalderaStove",bothy,gear,.811f,26);
                halls[2]=NewPart("Mineral lamp",bothy,gear);
                Fit("WindwatchBase",halls[2],Vector3.zero,.359f);
                Fit("NightwatchWick",halls[2],Vector3.up*.307f,1.371f);
                Fit("MartenLens",halls[2],new Vector3(0,.321f,-.074f),.269f);
                lamp=NewPart("Wick",bothy,new Vector3(.17f,.41f,-.886f)).gameObject.AddComponent<Light>();
                lamp.color=new Color(1,.474f,.174f);lamp.range=3;

                bed=NewPart("Drowned rim",space,Vector3.zero);
                for(int i=0;i<9;i++)
                {
                    var at=new Vector3((i%3-1)*3.081f,-1.79f+.216f*Mathf.Sin(i),i/3*2.158f-.79f);
                    TintStudy(Fit("CinchWall",bed,at,.95f,i*47),32);
                    if(i<3)continue;
                    TintStudy(Fit(i%2==0?"NacreFan":"CormorantKelp",bed,at,.72f+.401f*Mathf.Cos(i*3.183f),i*91),i%2==0?33:37);
                }
                glassCore=NewPart("Sounding",bed,Vector3.zero);
                Fit("CalderaFlask",glassCore,Vector3.zero,1.141f,19);
                TintStudy(Fit("CinchWall",glassCore,new Vector3(0,-.036f,.715f),.391f,9),41);
                chime=Fit("ChorusRipple",glassCore,Vector3.up*.171f);
                TintStudy(chime,40);
            }
            void BuildLakeLife()
            {
                fishCloud=NewPart("Crater minnows",bed,Vector3.zero);
                for(int i=0;i<lakeFish.Length;i++)
                    lakeFish[i]=Fit("ChorusShoal",fishCloud,Vector3.zero,.306f+.118f*(i%3));
                for(int i=0;i<lakeVortex.Length;i++)
                {
                    lakeVortex[i]=Fit("ChorusRipple",bed,Vector3.zero);
                    TintStudy(lakeVortex[i],40);
                }
                for(int i=0;i<lakeJet.Length;i++)
                {
                    lakeJet[i]=Fit("ChorusRipple",bed,Vector3.zero);
                    TintStudy(lakeJet[i],i<2?55:40);
                }
                lakeTrace=Fit("DunlinPulse",bed,Vector3.zero);
                TintStudy(lakeTrace,55);
                lakeLamp=NewPart("Basket inspection light",bed,Vector3.zero).gameObject.AddComponent<Light>();
                lakeLamp.color=new Color(.988f,.772f,.449f);
                lakeLamp.range=2.01f;
            }
            static Vector3 WaterMark(int lane,int layer)=>new Vector3((lane-1)*1.674f,1.32f-layer*1.106f,.089f);
            // Only the three lanes, depth, tool and accepted observations
            // cross the wire. Direction and the moving signal are derived
            // from that state. There is no frame-accurate input requirement.
            void LakeLife(PackRun r,float t,float rate,ref Vector3 pos,ref Vector3 eye,ref Vector3 focus)
            {
                if(!fishCloud)BuildLakeLife();
                bool notes=r.plan==4;
                int site=notes?r.choice/3:r.crater;
                int layer=notes?r.choice%3:r.second;
                bool dark=r.plan==1 && r.choice==1;
                bool changed=priorLayer!=layer || priorSurvey!=r.plan;
                priorLayer=layer;priorSurvey=r.plan;
                if(changed && skyCut==3 && rate<1 && !notes)BelowTheSurface.Player.DiveAudio.Play("Click",.09f);
                rimLight.color=site==0?new Color(.224f,.825f,1):site==1?new Color(.144f,1,.708f):new Color(.554f,.426f,1);
                keyLight.intensity=dark?12:38-layer*4;
                lakeLamp.enabled=!dark && !notes;
                lakeLamp.intensity=1.31f;
                lakeLamp.transform.localPosition=lift.localPosition+Vector3.up*.353f+Vector3.back*.274f;
                glassCore.gameObject.SetActive(!notes);
                // The base drawing is a horizontal cross-section. In the
                // notebook, isolate a living fragment of the chosen layer.
                bool fish=notes?layer==0:r.plan is 0 or 1;
                fishCloud.gameObject.SetActive(fish);
                var shoal=WaterMark(r.plan==1?r.FishBank:r.LakeBank(0),0);
                if(fish)
                {
                    fishCloud.localPosition=Vector3.Lerp(fishCloud.localPosition,shoal,rate);
                    float speed=dark?.64f:1.48f;
                    for(int i=0;i<lakeFish.Length;i++)
                    {
                        float a=t*speed+i*.672f+site;
                        lakeFish[i].localPosition=new Vector3(.532f*Mathf.Sin(a),.088f*(i%3-1)+.076f*Mathf.Cos(a*2),
                            .316f*Mathf.Cos(a)+i*.049f);
                        lakeFish[i].localRotation=Quaternion.LookRotation(new Vector3(.532f*Mathf.Cos(a),-.152f*Mathf.Sin(a*2),-.316f*Mathf.Sin(a)));
                    }
                }
                var eddy=WaterMark(r.LakeBank(1),1);
                for(int i=0;i<lakeVortex.Length;i++)
                {
                    var vortex=lakeVortex[i];
                    bool running=notes?layer==1:r.plan is 0 or 2;
                    vortex.gameObject.SetActive(running);
                    if(!running)continue;
                    float u=Mathf.Repeat(t*(.514f+.036f*site)+i*.25f,1);
                    vortex.localPosition=eddy+new Vector3((u-.5f)*1.451f*r.EddyPush,.091f*Mathf.Sin(u*6.283f),.093f);
                    vortex.localRotation=Quaternion.Euler(t*48,4*r.EddyPush,56);
                    vortex.localScale=Vector3.one*(.079f+.217f*Mathf.Sin(Mathf.PI*u));
                }
                var vent=WaterMark(r.plan==3?r.PlumeBank(layer):r.LakeBank(2),r.plan==3?layer:2);
                for(int i=0;i<lakeJet.Length;i++)
                {
                    var jet=lakeJet[i];
                    bool rising=notes?layer==2:r.plan is 0 or 3;
                    jet.gameObject.SetActive(rising);
                    if(!rising)continue;
                    float u=Mathf.Repeat(t*(.42f+.038f*site)+i*.143f,1);
                    float bend=.116f*Mathf.Sin(t*2.28f+i);
                    jet.localPosition=vent+new Vector3(bend,u*(r.plan==3?1.416f:.796f)-.332f,.099f+.137f*Mathf.Cos(i));
                    jet.localScale=Vector3.one*(.047f+.142f*u);
                    jet.localRotation=Quaternion.Euler(17+14*Mathf.Sin(t+i),t*47+i*17,5);
                }
                var mark=layer==0?shoal:layer==1?eddy:vent;
                lakeTrace.gameObject.SetActive(!notes && r.frames==0);
                lakeTrace.localPosition=Vector3.Lerp(lakeTrace.localPosition,mark-Vector3.forward*.083f,rate);
                lakeTrace.localRotation=Quaternion.Euler(77,0,0)*Quaternion.Euler(0,t*25,0);
                lakeTrace.localScale=Vector3.one*(.444f+.025f*Mathf.Cos(t*3.84f));
                if(notes)
                {
                    focus=mark+Vector3.up*.064f;
                    eye=focus+new Vector3(.137f,.319f,-3.14f);
                }
                else if(r.plan==2)pos.x+=r.EddyPush*(.073f+.043f*Mathf.Sin(t*4.11f));
                else if(r.plan==3 && r.first==r.PlumeBank(layer))pos.y+=.066f+.051f*Mathf.Sin(t*4.8f);
            }
            // Markers are attached to little iron pontoons inside the lake
            // lip. Leave the opening clear for the basket. Fog hides the
            // unrecovered bearings until the crew asks for a signal.
            void ShowLamps(PackRun r,float t)
            {
                if(!r.OnLine && !(r.lineStage==4 && r.phase==2))
                {
                    if(fogLine && fogLine.gameObject.activeSelf)fogLine.gameObject.SetActive(false);
                    return;
                }
                if(!fogLine)
                {
                    fogLine=NewPart("Storm lamps",blocks,Vector3.zero);
                    guideBuoys=new Transform[3];
                    for(int i=0;i<3;i++)
                    {
                        var buoy=guideBuoys[i]=NewPart("Cable float",fogLine,Vector3.zero);
                        Fit("TrestleFoot",buoy,Vector3.zero,.488f,23*i);
                        Fit("NightwatchWick",buoy,Vector3.up*.311f,1.241f,17*i);
                    }
                    blindSpot=Fit("CalderaFunnel",fogLine,Vector3.zero,.139f);
                    TintStudy(blindSpot,42);
                    linePulse=Fit("ChorusRipple",fogLine,Vector3.zero);
                    TintStudy(linePulse,40);
                }
                if(!fogLine.gameObject.activeSelf)fogLine.gameObject.SetActive(true);
                Vector3 Point(int lane,int row)=>new Vector3((lane-1)*1.326f,.057f,-.717f-.592f*row);
                for(int i=0;i<3;i++)
                {
                    var buoy=guideBuoys[i];
                    bool visible=r.ReturningLine?i>r.LineIndex || i==r.LineIndex && r.lineHint:i<r.lineStage-1;
                    buoy.gameObject.SetActive(visible);
                    if(!visible)continue;
                    float wave=t*2.19f+i*1.39f;
                    buoy.localPosition=Point(r.LineMark(i),i)+Vector3.up*(.023f*Mathf.Cos(wave));
                    buoy.localRotation=Quaternion.Euler(2*Mathf.Cos(wave),0,5*Mathf.Sin(wave));
                }
                blindSpot.gameObject.SetActive(r.SettingLine);
                if(r.SettingLine)
                {
                    blindSpot.localPosition=Point(r.LostBank(r.LineIndex),r.LineIndex)-Vector3.up*.05f;
                    blindSpot.localRotation=Quaternion.Euler(0,-t*112,0);
                }
                linePulse.gameObject.SetActive(r.lineHint);
                if(r.lineHint)
                {
                    linePulse.localPosition=Point(r.LineMark(r.LineIndex),r.LineIndex);
                    linePulse.localScale=Vector3.one*(.432f+.123f*Mathf.Sin(t*3));
                    linePulse.localRotation=Quaternion.Euler(0,t*42,0);
                }
            }
            void ShowSky(PackRun r,float t,float dt,out Vector3 eye,out Vector3 focus)
            {
                bool deep=r.phase==3,camp=r.phase==4 || r.done,flying=r.phase==0 && !r.done;
                FitFlightRig(r.ShownRig,t,!flying);
                var cut=r.inspectRig>0?6:r.done?5:r.phase;
                if(cut!=skyCut)
                {
                    if(!deep)
                    {
                        rimLight.color=new Color(.243f,.801f,1);
                        priorLayer=priorSurvey=-1;
                    }
                    spin=0;
                    blocks.gameObject.SetActive(!deep && cut!=6);
                    filter.gameObject.SetActive(!deep);
                    hero.gameObject.SetActive(!deep);
                    bed.gameObject.SetActive(deep);
                    lift.gameObject.SetActive(!camp);
                    plumb.gameObject.SetActive(!camp);
                    storm.gameObject.SetActive(flying);
                    if(Piloting && !flying)Helm(r,false);
                    bothy.gameObject.SetActive(camp);
                    echo.gameObject.SetActive(cut==2);
                    sky.SetFloat("_Salt",deep?0:camp?1:2);
                    keyLight.intensity=deep?38:cut==6?61:camp?22:94;
                    rimLight.intensity=deep?42:cut==6?25:camp?6:38;
                }
                if(!Piloting)
                {
                    int chosen=flying?r.Mooring:r.crater;
                    for(int j=0;j<3;j++)landmarks[j].gameObject.SetActive(j==chosen);
                }
                float wind=r.Crosswind;
                float drift=Mathf.Sin(t*.776f);
                float rate=skyCut!=cut?1:1-Mathf.Exp(-dt*4.9f);
                skyCut=cut;
                ShowLamps(r,t);
                float side=r.Vortex==0?-1:1;
                storm.localPosition=new Vector3(side*(7.247f+.462f*drift),-3.46f,r.Vortex==1?4.13f:1.031f);
                storm.localRotation=Quaternion.Euler(0,-t*87.3f,0);
                float shiftX=(r.second+wind-1)*.564f+(r.Mooring-1)*1.634f;
                var flight=flying?new Vector3(shiftX,4.28f+.592f*r.first,-2.141f):
                    camp?new Vector3(1.854f,3.03f,2.331f):new Vector3((r.first-1)*1.312f,3.163f,0);
                hero.localPosition=Vector3.Lerp(hero.localPosition,flight+new Vector3(.102f*drift,.077f*Mathf.Sin(t),.054f*drift),rate);
                hero.localRotation=Quaternion.Euler(2*drift,layout*9-9,flying?-wind*4.67f+Mathf.Cos(t):.93f*drift);
                if(Piloting)
                {
                    FlyMap(r,t,drift,out eye,out focus);
                    return;
                }

                eye=new Vector3(1.613f,9.023f,-17.911f);focus=new Vector3(0,1.677f,0);
                if(camp)
                {
                    int fitting=r.done?r.outpost-1:r.first;
                    for(int k=0;k<3;k++)halls[k].gameObject.SetActive(fitting==k);
                    weatherCups.localRotation=Quaternion.Euler(0,t*153.71f,0);
                    lamp.intensity=(fitting==1?1.116f:.478f)+.057f*Mathf.Sin(t*5);
                    if(r.ReturningLine)
                    {
                        focus=new Vector3(0,.24f,-.803f);
                        eye=new Vector3(.39f,5.38f,-6.163f);
                        return;
                    }
                    if(r.inspectRig>0)
                    {
                        var angle=r.ShownRig==1?-1:1;
                        focus=hero.localPosition+balloon.localRotation*new Vector3(0,-.251f,angle*.162f);
                        eye=focus+balloon.localRotation*new Vector3(-5.918f,-.53f,angle*3.61f);
                        return;
                    }
                    focus=bothy.localPosition+new Vector3(-.104f,.461f,0);
                    eye=focus+new Vector3(-1.51f,.839f,-3.29f);
                    return;
                }
                float x=(r.first-1)*(deep?1.674f:1.312f);
                Vector3 take=hero.localPosition+hero.localRotation*pulley.localPosition;
                Vector3 pos=take+new Vector3(.075f*drift,-.767f,0);
                if(deep)
                {
                    glassCore.localPosition=new Vector3((r.CoreLane-1)*1.674f,.881f-r.CoreDepth*1.106f,.294f);
                    chime.localScale=Vector3.one*(.496f+.033f*Mathf.Sin(t*3));
                    chime.localRotation=Quaternion.Euler(0,t*38,0);
                    pos=new Vector3(x,1.121f-r.second*1.106f,-.577f);
                    take=new Vector3(x,4.87f,-.577f);
                    focus=new Vector3(0,.129f,0);
                    eye=new Vector3(.37f,.767f,-7.317f);
                    LakeLife(r,t,rate,ref pos,ref eye,ref focus);
                    lift.gameObject.SetActive(r.plan!=4);
                    plumb.gameObject.SetActive(r.plan!=4);
                }
                else if(!flying)
                {
                    echo.localPosition=new Vector3((r.FallLine-1)*1.312f,.064f,0);
                    echo.localRotation=Quaternion.Euler(0,31*t,0);
                    echo.localScale=Vector3.one*(.587f+.047f*Mathf.Sin(t*3.19f));
                    pos=new Vector3(x,.249f+.031f*drift,0);
                    focus=Vector3.up*.853f;
                    eye=new Vector3(-.718f,5.927f,-6.417f);
                }
                float s=deep?.838f:flying?.438f:.664f;
                lift.localScale=Vector3.one*s;
                lift.localPosition=Vector3.Lerp(lift.localPosition,pos,rate);
                var hitch=lift.localPosition+Vector3.up*(.913f*s);
                Link(plumb,hitch,take,1);
            }
        }
    }
}

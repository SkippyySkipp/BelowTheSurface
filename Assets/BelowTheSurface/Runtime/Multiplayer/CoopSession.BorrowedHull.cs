using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        sealed partial class TableView
        {
            // One full-scale cutaway in the existing research camera. Never
            // instantiate the original site's triggers, prizes or colliders.
            Transform hullCopy,swimmer,swimmerSuit,parcel;
            Transform[] lanes,grilles,clearance,previousPins,routePins,lowPipes;
            Light poolLight,parcelLight;
            Material waterColumn;
            internal void ReleaseWater()
            {
                if(waterColumn)Destroy(waterColumn);
            }
            bool compareWreck=true,panorama;
            int hullCode=-1,hullOptics=-1,oldFrame=-1,oldBank,oldPressure,oldPlan=-1;
            float wakeTime,knock=-1;
            Quaternion swimmerHeading;
            static Vector3 FramePoint(int gate,int lane)=>new Vector3((lane-1)*2.17f,0,gate*2-4);
            static Transform Model(string name,Transform root,Vector3 pos,float scale=1)
            {
                var part=FoundryPart(name,root,pos);
                part.localScale=Vector3.one*scale;
                return part;
            }
            void BuildBorrowed(SignalTable game)
            {
                if(hullCopy){hullCopy.gameObject.SetActive(false);Destroy(hullCopy.gameObject);}
                hullCode=game.fittings;hullOptics=game.wreckGlass;oldFrame=oldPlan=-1;
                hullCopy=NewPart("Borrowed Plover",table.parent,Vector3.zero);
                hullCopy.localRotation=Quaternion.Euler(0,0,game.WreckRoll);
                // Give both gunwales a ground reference when looking down through a cut.
                // Keep this scenery outside the three navigable lanes.
                for(int j=0;j<16;j++)
                {
                    int side=j%2==0?-1:1;
                    float z=-6.54f+1.914f*(j/2)+.37f*Mathf.Sin(j*5);
                    var sand=new Vector3(side*(5.81f+.476f*Mathf.Cos(j*3)),-3.891f,z);
                    var outcrop=Model("CinchWall",hullCopy,sand,.828f+.21f*Mathf.Sin(j*1.39f));
                    outcrop.localRotation=Quaternion.Euler(3+8*Mathf.Sin(j),22*j,side*13);
                    TintStudy(outcrop,32);
                    bool fan=j%5 is 1 or 2;
                    var plant=Model(fan?"NacreFan":"CormorantKelp",hullCopy,
                        sand+new Vector3(-side*.61f,.074f,.181f),.92f+.319f*Mathf.Cos(j));
                    plant.localRotation=Quaternion.Euler(0,37*j,-side*11);
                    TintStudy(plant,fan?33:37);
                }
                foreach(string part in new[]{"PloverMain","PloverKeel","CutwaterProw","CutwaterStern"})
                    Model(part,hullCopy,Vector3.zero);
                for(int i=0;i<3;i++)
                {
                    var at=new Vector3(0,0,(i-1)*3.981f);
                    for(int side=0;side<2;side++)
                    {
                        var shell=NewPart("Strake",hullCopy,at);
                        shell.localRotation=Quaternion.Euler(0,180*side,0);
                        Model("PloverBilge",shell,Vector3.zero);
                        if((game.WreckCuts&(1<<i))==0)Model("PloverBelt",shell,Vector3.zero);
                        else
                        {
                            var guard=Model("ChorusRipple",shell,new Vector3(3.572f,.013f,0),.86f);
                            guard.localRotation=Quaternion.Euler(0,0,90);
                            TintStudy(guard,40);
                        }
                    }
                    var stem=new Vector3(i==1?3.033f:-3.033f,-.321f,(i-1)*3.981f+.528f);
                    Model("PloverStand",hullCopy,stem,.619f);
                    Model("PloverLens",hullCopy,stem,.619f).localRotation=Quaternion.Euler(0,90*game.WreckLight(i),0);
                    Model("PloverValve",hullCopy,new Vector3((i-1)*2.15f,.153f,-5.786f),.73f);
                }
                lanes=new Transform[5];grilles=new Transform[5];clearance=new Transform[5];
                previousPins=new Transform[5];routePins=new Transform[5];lowPipes=new Transform[5];
                for(int g=0;g<5;g++)
                {
                    var gate=lanes[g]=NewPart("Frame "+(g+1),hullCopy,Vector3.zero);
                    var iris=Model("ChorusRipple",gate,Vector3.zero,.759f);
                    iris.localRotation=Quaternion.Euler(77,0,0);
                    TintStudy(iris,55);
                    var stamp=Model("DunlinPulse",gate,Vector3.down*.536f,.532f);
                    TintStudy(stamp,55);
                    grilles[g]=Model("DovecoteGrille",hullCopy,Vector3.zero,1.081f);
                    clearance[g]=Model("DunlinPulse",hullCopy,Vector3.zero,.448f);
                    TintStudy(clearance[g],40);
                    lowPipes[g]=Model("DovecoteGrille",hullCopy,Vector3.zero);
                    previousPins[g]=Model("ChorusRipple",hullCopy,Vector3.zero,.735f);
                    TintStudy(previousPins[g],40);
                    routePins[g]=Model("DunlinPulse",hullCopy,Vector3.zero,.427f);
                    TintStudy(routePins[g],55);
                }
                swimmer=NewPart("Parcel swimmer",hullCopy,Vector3.zero);
                swimmerSuit=NewPart("Standard loan suit",swimmer,Vector3.zero);
                // Rotate the complete hard-hat suit about the midpoint of
                // the torso. Carry the caged specimen between the gloves.
                var body=NewPart("Diver",swimmerSuit,Vector3.zero);
                body.localScale=Vector3.one*.716f;
                body.localRotation=Quaternion.Euler(-71,180,0);
                body.localPosition=-(body.localRotation*Vector3.up*.774f);
                Model("StillwaterKeeper",body,Vector3.zero);
                Model("StillwaterHelmet",body,Vector3.up*1.47f);
                parcel=Model("CalderaFlask",body,new Vector3(0,.789f,-.463f),.716f);
                parcelLight=NewPart("Glass lamp",swimmer,new Vector3(.021f,.44f,.331f)).gameObject.AddComponent<Light>();
                parcelLight.range=2.72f;parcelLight.intensity=3.41f;
                poolLight=NewPart("Glass roof",hullCopy,new Vector3(-1.17f,5.133f,.664f)).gameObject.AddComponent<Light>();
                poolLight.range=14;poolLight.intensity=66;
            }
            void MarkWreck(SignalTable r)
            {
                poolLight.color=r.WreckTint==0?new Color(.995f,.796f,.491f):
                    r.WreckTint==1?new Color(.316f,.932f,1):new Color(.749f,.584f,1);
                for(int g=0;g<5;g++)
                {
                    int safe=r.Safe(g),gap=r.WreckGap(g);
                    var open=FramePoint(g,safe);
                    var under=FramePoint(g,gap);
                    grilles[g].localPosition=FramePoint(g,(safe+2)%3)-Vector3.up*1.214f;
                    lowPipes[g].localPosition=under-Vector3.up*(r.SealedPass?1.214f:.022f);
                    lowPipes[g].localScale=Vector3.one*(r.SealedPass?1.081f:.759f);
                    clearance[g].localPosition=under-Vector3.up*.71f;
                    lanes[g].localPosition=Vector3.up*.331f+open;
                    int best=r.WreckGuide(g);
                    bool alternate=best==gap;
                    lanes[g].gameObject.SetActive(true);
                    clearance[g].gameObject.SetActive(true);
                    TintStudy(lanes[g],alternate?40:55);
                    TintStudy(clearance[g],alternate?55:40);
                    if(r.HasTracing)previousPins[g].localPosition=FramePoint(g,r.TracedLane(g))+Vector3.up*1.285f;
                }
            }
            internal int WreckKey(SignalTable r,int seat,Keyboard keys,int number)
            {
                if(keys==null)return -1;
                if(r.SwimCopy)
                {
                    if(keys.vKey.wasPressedThisFrame)panorama=!panorama;
                    if(keys.cKey.wasPressedThisFrame)compareWreck=!compareWreck;
                }
                if(r.End)return -1;
                if(keys.spaceKey.wasPressedThisFrame && (r.Untouched || r.VotedWreck(seat)))return 3;
                if(keys.oKey.wasPressedThisFrame && seat==r.starter && r.Untouched)return 4;
                if(!r.SwimCopy)return number;
                if(r.Untouched && seat==r.starter)
                {
                    if(keys.eKey.wasPressedThisFrame)return 5;
                    if(keys.rKey.wasPressedThisFrame)return 6;
                }
                if(r.turn!=seat)return -1;
                if(keys.aKey.wasPressedThisFrame || keys.leftArrowKey.wasPressedThisFrame)return 8;
                if(keys.dKey.wasPressedThisFrame || keys.rightArrowKey.wasPressedThisFrame)return 9;
                if(keys.sKey.wasPressedThisFrame || keys.downArrowKey.wasPressedThisFrame)return 10;
                if(keys.wKey.wasPressedThisFrame || keys.upArrowKey.wasPressedThisFrame)return 11;
                if(keys.qKey.wasPressedThisFrame && r.WreckGate<0 && !r.OutsideHull)return 12;
                return -1;
            }
            internal string WreckHelp(SignalTable r,int seat)
            {
                string share=r.Untouched?"   ·   Space   "+(r.VotedWreck(seat)?"Opt out":"Opt in"):
                    r.VotedWreck(seat)?"   ·   Space   Erase trace":"";
                if(!r.SwimCopy)return r.End?"Return to the lodge to set up a fresh copy.":
                    (r.turn==seat?"1–3   Table lanes":"Seat "+(r.turn+1)+" carries the parcel")+
                    (seat==r.starter && r.Untouched?"   ·   O   Swim course":"")+share;
                if(r.End)
                {
                    if(!r.won)return "The parcel cracked. The original ship is safe. Set up again to retry.";
                    if(!r.copy)return "Private dive. No route saved. Space before the first stroke lets each seat opt in.";
                    if(r.RouteDelta<0)return "Route "+r.route+" saved. Replay this layout to compare. V   Overview";
                    return "Now "+r.route+"   ·   "+SignalTable.WreckPorts[r.formerEntry]+" "+r.formerRoute+
                        (r.formerStrokes>0?" in "+r.formerStrokes:"")+"   ·   "+r.RouteDelta+" changed   ·   C   Compare";
                }
                if(r.Untouched)
                    return (seat==r.starter?"E   Entrance   ·   R   Rules   ·   ":"")+
                        "Space   "+(r.VotedWreck(seat)?"Opt out":"Share")+"   ·   "+(r.OutsideHull?"A   Enter cut":r.wreckEntry==1?"S   Swim aft":"WASD   Swim")+"   ·   V   View";
                if(r.turn!=seat)return "Seat "+(r.turn+1)+" carries the parcel   ·   V   View   ·   C   Compare"+share;
                return (r.WreckGate>=0?"W / S   Leave frame   ·   V   View   ·   C   Compare":
                    "WASD   Swim   ·   Q   "+(r.wreckLow?"Rise":"Dive below grate")+"   ·   V   View")+share;
            }
            internal bool ShowWreck(SignalTable r,int seat,Camera camera,out string caption)
            {
                caption=null;
                if(!r.SwimCopy)
                {
                    if(hullCopy && hullCopy.gameObject.activeSelf)
                    {
                        hullCopy.gameObject.SetActive(false);table.gameObject.SetActive(true);
                        camera.fieldOfView=36;camera.farClipPlane=12;
                        camera.transform.localPosition=new Vector3(.116f,2.362f,-1.597f);
                        camera.transform.LookAt(table.parent.position+Vector3.up*.122f);
                        oldPlan=oldFrame=-1;
                    }
                    return false;
                }
                table.gameObject.SetActive(false);
                if(!hullCopy || hullCode!=r.fittings || hullOptics!=r.wreckGlass)BuildBorrowed(r);
                hullCopy.gameObject.SetActive(true);
                int planKey=r.layout+27*r.wreckRule;
                if(oldPlan!=planKey){MarkWreck(r);oldPlan=planKey;}
                float dt=Mathf.Min(Time.unscaledDeltaTime,.1f),t=Time.unscaledTime;
                for(int i=0;i<5;i++)
                {
                    bool touched=r.WreckPassed(i);
                    lanes[i].gameObject.SetActive(!touched);
                    clearance[i].gameObject.SetActive(!touched && !r.SealedPass);
                    previousPins[i].gameObject.SetActive(compareWreck && r.HasTracing);
                    bool recorded=touched && r.copy && r.route?.Length==5;
                    routePins[i].gameObject.SetActive(recorded);
                    if(recorded)routePins[i].localPosition=FramePoint(i,r.route[i]-'1')+Vector3.up*1.294f;
                }
                if(oldFrame!=r.wreckRow || oldBank!=r.wreckLane)
                {
                    if(oldFrame>=0)wakeTime=t;
                    Vector3 heading=new Vector3(r.wreckLane-oldBank,0,r.wreckRow-oldFrame);
                    if(oldFrame<0 || r.Untouched)heading=r.OutsideHull?Vector3.left:r.wreckEntry==1?Vector3.back:Vector3.forward;
                    if(heading.sqrMagnitude>.01f)swimmerHeading=Quaternion.LookRotation(heading);
                }
                swimmer.localRotation=oldFrame<0?swimmerHeading:Quaternion.RotateTowards(swimmer.localRotation,swimmerHeading,dt*574);
                if(oldPressure<r.tilt)knock=t;
                float strike=Mathf.Clamp01(1-(t-knock)*2.4f);
                parcelLight.color=Color.Lerp(new Color(.443f,.918f,1),new Color(1,.186f,.093f),Mathf.Max(strike,r.tilt*.23f));
                var target=new Vector3((r.wreckLane-1)*2.17f,r.wreckLow?-.638f:.423f,r.wreckRow-5);
                var p=oldFrame<0?target:Vector3.Lerp(swimmer.localPosition,target,1-Mathf.Exp(-10.1f*dt));
                swimmer.localPosition=p;
                swimmerSuit.localPosition=Vector3.up*(.054f*Mathf.Sin(t*2.67f));
                swimmerSuit.localRotation=Quaternion.Euler(5*Mathf.Sin(t*4),0,7*Mathf.Sin(t*3)+strike*13*Mathf.Sin(t*35));
                parcel.gameObject.SetActive(!r.lost);
                oldFrame=r.wreckRow;oldBank=r.wreckLane;oldPressure=r.tilt;
                bool overview=panorama || r.End;
                camera.fieldOfView=overview?55:57;
                camera.farClipPlane=39;
                if(!waterColumn)
                {
                    camera.fieldOfView=57;
                    waterColumn=StudioSky(camera,0);
                }
                Vector3 here=overview?new Vector3(0,10.32f,-.271f):
                    new Vector3(p.x*.431f,6.38f+.067f*Mathf.Sin((t-wakeTime)*3),p.z*.637f-2.31f);
                Vector3 look=overview?Vector3.zero:new Vector3(p.x*.512f,0,p.z*.678f);
                camera.transform.position=hullCopy.TransformPoint(here);
                camera.transform.LookAt(hullCopy.TransformPoint(look),hullCopy.TransformDirection(overview?Vector3.left:Vector3.forward));
                string shared=r.WreckSharing;
                if(r.End)caption=r.won?"Intact   ·   "+r.score+"/10   ·   "+r.wreckStrokes+" strokes   ·   "+shared:"Glass lost   ·   "+r.step+"/5 frames";
                else if(r.Untouched)caption=SignalTable.WreckPorts[r.wreckEntry]+"   ·   "+SignalTable.WreckRules[r.wreckRule]+"   ·   "+shared;
                else caption=(r.turn==seat?"Your turn":"Seat "+(r.turn+1))+"   ·   "+r.step+"/5   ·   "+(r.wreckLow?"Low":"High")+
                    "   ·   Glass "+(3-r.tilt)+"/3   ·   "+shared;
                return true;
            }
        }
    }
}

using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        TernBench tern;
        Material slipWater;
        static readonly string[] Models={"Tidefin","Solstice"};
        static readonly string[] Valves={"Intake","Drain","Anode"};
        static readonly string[] Bearings={"North","East","South","West"};
        sealed class TernBench
        {
            internal readonly int index;
            internal int detail=-1,setting,selected;
            internal float yaw=32;
            readonly Transform bed,cradle;
            readonly Transform[] floats=new Transform[4],fittings=new Transform[3];
            readonly Transform[] jacks=new Transform[4],rollers=new Transform[4];
            readonly float keel,beam,length,unit,crown;
            readonly Camera eye;
            readonly Label[] scales=new Label[4],tools=new Label[3];
            Label docket,guide;
            static readonly string[] Ends={"Port stern","Port bow","Starboard stern","Starboard bow"};
            static readonly Color Ink=new Color32(5,27,41,238),Paper=new Color32(206,234,238,255),
                Copper=new Color32(255,193,106,255),Mint=new Color32(120,251,214,255);
            int last=-1,lastSelected=-1;
            bool showing;
            internal TernBench(int hull,Transform room,Camera lens)
            {
                index=hull;eye=lens;
                bed=NewPart("Trim",room,Vector3.zero);
                cradle=NewPart("Hydraulic frame",bed,Vector3.zero);
                bool small=hull==0;
                var source=small?Resources.Load<MeridianHarbor>("LastSignal/Harbor").tidefin:Resources.Load<GameObject>("Fleet/Solstice");
                var craft=Instantiate(source,cradle,false);
                craft.transform.localPosition=Vector3.zero;
                craft.transform.localRotation=Quaternion.identity;
                craft.transform.localScale=Vector3.one;
                foreach(var group in craft.GetComponentsInChildren<LODGroup>())group.ForceLOD(0);
                Bounds box=new Bounds();
                var livery=new MaterialPropertyBlock();
                livery.SetColor("_Paint",new Color32(103,37,182,255));
                livery.SetColor("_Brightwork",new Color32(251,183,115,255));
                livery.SetColor("_Signal",new Color32(198,76,255,255));
                livery.SetVector("_Reactor",new Vector4(0,5.103f,-15.177f,1.213f));
                livery.SetFloat("_Astral",1);livery.SetFloat("_Power",1);
                foreach(var skin in craft.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if(skin.name.Contains("LOD1") || skin.name.Contains("LOD2") || skin.name.Contains("Seal"))
                    {skin.enabled=false;continue;}
                    skin.enabled=true;
                    if(!small)skin.SetPropertyBlock(livery);
                    var ext=skin.bounds;
                    ext.center-=room.position;
                    box.Encapsulate(ext);
                }
                foreach(var hit in craft.GetComponentsInChildren<Collider>())hit.enabled=false;
                beam=box.extents.x+.12f;length=box.extents.z;
                keel=box.min.y;crown=box.max.y;
                unit=small?1f:3.9f;
                for(int j=0;j<4;j++)
                {
                    int side=j<2?-1:1;
                    float z=(j%2==0?-1:1)*length*.456f;
                    var bracket=jacks[j]=NewPart("Lift ram",bed,new Vector3((beam+.38f*unit)*side,0,z));
                    bracket.localScale=new Vector3(side,1,1)*unit;
                    FoundryPart("TernJack",bracket,Vector3.zero);
                    var slide=rollers[j]=NewPart("Roller",cradle,new Vector3(bracket.localPosition.x,keel-.072f*unit,z));
                    slide.localScale=new Vector3(side*(beam+.38f*unit),unit,unit);
                    FoundryPart("TernRoller",slide,Vector3.zero);
                    var f=floats[j]=NewPart("Pontoon",bed,Vector3.zero);
                    FoundryPart("TernFloat",f,Vector3.zero);
                    // Each authored capsule is 3.74 units long. Leave a real
                    // gap between its nose and the next pontoon at stop zero.
                    f.localScale=new Vector3(unit,unit,length*.224f);
                }
                for(int j=0;j<3;j++)
                {
                    var axis=fittings[j]=NewPart(Valves[j],cradle,new Vector3(0,keel-.031f*unit,(j-1)*.322f*length));
                    axis.localScale=Vector3.one*unit;
                    FoundryPart("TernValve",axis,Vector3.zero);
                    var arrow=NewPart("Key mark",axis,new Vector3(0,-.162f,.062f));
                    arrow.localScale=new Vector3(.171f,.091f,.158f);
                    arrow.localRotation=Quaternion.Euler(90,0,0);
                    FoundryPart("FulmarFlag",arrow,Vector3.zero);
                }
            }
            // Keep the overlay under the existing help element so closing
            // the bench removes every tag, including on a network departure.
            internal void Attach(Label help)
            {
                help.style.width=1040;
                help.style.overflow=Overflow.Visible;
                Label Plate(float x,float y,float width,float height)
                {
                    var plate=new Label{pickingMode=PickingMode.Ignore};
                    var s=plate.style;
                    s.position=Position.Absolute;s.left=x;s.top=y;s.width=width;s.height=height;
                    s.fontSize=17;s.color=Paper;s.backgroundColor=Ink;
                    s.unityTextAlign=TextAnchor.MiddleCenter;
                    s.borderTopLeftRadius=s.borderTopRightRadius=s.borderBottomLeftRadius=s.borderBottomRightRadius=8;
                    help.Add(plate);
                    return plate;
                }
                docket=Plate(14,-438,210,168);
                guide=Plate(14,-249,210,168);
                for(int j=0;j<3;j++)tools[j]=Plate(822,-415+j*105,203,90);
                for(int j=0;j<4;j++)scales[j]=Plate(0,0,70,30);
            }
            void Readouts(DryDock.Plan w)
            {
                var job=DryDock.Loads[w.Job];
                string work=w.lastCost>0?"Last   "+w.lastCost:"Work   "+w.effort;
                docket.text=$"LOAD   {w.ticket} / {DryDock.Loads.Length}\n{job.name}\n\n{work}    ·    Best   "+(w.Best>0?w.Best.ToString():"—")+
                    $"\nMove  1    ·    Lift  4\n{w.Completed} loads finished\n"+(w.Saved==0?"No plan saved":w.Saved==w.rails+1?"Using saved plan":w.hoisted?"Plan saved":"L   Recall saved plan");
                if(w.hoisted)
                    guide.text=w.serviced==7?"All fittings sealed\n\nLower to finish\nand log your work.":
                        (w.Access&~w.serviced)==0?"Tools out of reach\n\nLower and adjust\nthe pontoons.\nSeals stay fitted.":
                        "Below the keel\n\nInspect a clear tool.\nAlign its key, seal,\nthen press X.";
                else
                {
                    string Hint(int change)
                    {
                        if(w.Stop(selected)+change is <0 or >4)return "end stop";
                        int roll=w.Roll(index)+(selected<2?-change:change);
                        int pitch=w.Pitch(index)+(selected%2==0?-change:change);
                        return $"{roll:+0;-0;0}   /   {pitch:+0;-0;0}";
                    }
                    string advise=!w.Level(index)?"Aim for 0 / 0":w.CanLift(index)?"Level   ·   Raise":"Level   ·   No access";
                    guide.text=$"{selected+1}    {Ends[selected]}\nStop   {w.Stop(selected)} / 4\n\nNext roll / pitch\nQ     {Hint(-1)}\nR     {Hint(1)}\n{advise}";
                }
                for(int i=0;i<3;i++)
                {
                    bool sealedUp=(w.serviced&(1<<i))!=0,clear=(w.Access&(1<<i))!=0;
                    string gap=i==0?$"Stern   {w.Stern}   (min {job.stern})":i==1?$"Total   {w.Span}   (max {job.reach})":$"Bow   {w.Bow}   (need {job.bow})";
                    string by=i==0?"Rails 1 + 3":i==1?"All four rails":"Rails 2 + 4";
                    tools[i].style.color=sealedUp?Paper:clear?Mint:Copper;
                    tools[i].text=$"{i+1}   {Valves[i]}   ·   "+(sealedUp?"Sealed":clear?"Clear":"Blocked")+"\n"+gap+"\n"+by;
                }
                for(int j=0;j<4;j++)
                {
                    var plate=scales[j];
                    plate.style.backgroundColor=selected==j?Copper:Ink;
                    plate.style.color=selected==j?Ink:Paper;
                    plate.text=$"{j+1}  ·  {w.Stop(j)}";
                }
            }
            void Gauges(DryDock.Plan w,bool show,bool changed)
            {
                if(changed || showing!=show || lastSelected!=selected)
                {
                    lastSelected=selected;
                    showing=show;
                    var display=show?DisplayStyle.Flex:DisplayStyle.None;
                    docket.style.display=guide.style.display=display;
                    foreach(var plate in tools)plate.style.display=display;
                    foreach(var plate in scales)plate.style.display=show && !w.hoisted?DisplayStyle.Flex:DisplayStyle.None;
                    if(show)Readouts(w);
                }
                if(!show || w.hoisted)return;
                // Match the 1536 x 624 image fitted inside the 1040 x 455 pane.
                for(int j=0;j<4;j++)
                {
                    var p=eye.WorldToViewportPoint(floats[j].position+bed.up*.63f*unit);
                    var plate=scales[j];
                    plate.style.left=Mathf.Clamp(1040*p.x-35,231,746);
                    plate.style.top=Mathf.Clamp(-258.5f+(0.5f-p.y)*422.5f,-447,-64);
                }
            }
            internal void Frame(DryDock data,Label title)
            {
                var w=data.At(index);
                float t=Time.unscaledTime;
                float lift=w.Height(FulmarLine.Clock);
                bool changed=last!=data.revision;
                // The host has already credited the last seal. Keep the old
                // supports under the keel until it actually meets the water.
                bool settling=w.Freight && w.lastCost>0 && !w.hoisted && lift>0;
                if(!w.hoisted)detail=-1;
                if(changed)
                {
                    last=data.revision;
                    if(detail>=0 && (w.serviced&(1<<detail))!=0)setting=w.Target(index,detail);
                }
                if(!settling)bed.localRotation=Quaternion.Euler(w.Pitch(index)*1.37f+.35f*Mathf.Sin(t),0,w.Roll(index)*1.51f+.59f*Mathf.Sin(.76f*t));
                cradle.localPosition=Vector3.up*lift*(1.747f*unit-keel);
                for(int j=0;j<4;j++)
                {
                    var f=floats[j];
                    if(settling && f.localPosition!=Vector3.zero)continue;
                    int side=j<2?-1:1,end=j%2==0?-1:1;
                    var goal=w.Freight?
                        new Vector3(side*(beam+(.486f+w.Stop(j)*.195f)*unit),0,end*length*(.456f+w.Stop(j)*.051f)):
                        new Vector3(side*(beam+.593f*unit)+w.Side*.136f*unit,0,end*length*.456f+length*w.Fore*.071f);
                    f.localPosition=f.localPosition==Vector3.zero?goal:Vector3.Lerp(f.localPosition,goal,1-Mathf.Exp(-Time.unscaledDeltaTime*8));
                    float x=w.Freight?f.localPosition.x-side*.173f*unit:side*(beam+.38f*unit);
                    float z=w.Freight?f.localPosition.z:end*length*.456f;
                    jacks[j].localPosition=new Vector3(x,0,z);
                    rollers[j].localPosition=new Vector3(x,keel-.072f*unit,z);
                    rollers[j].localScale=new Vector3(x,unit,unit);
                }
                for(int k=0;k<3;k++)
                    fittings[k].localRotation=Quaternion.Euler(0,90*((w.serviced&(1<<k))!=0?w.Target(index,k):k==detail?setting:0),0);
                if(detail<0)
                {
                    float height=Mathf.Max(crown+cradle.localPosition.y,unit*3.21f);
                    var target=bed.position+Vector3.up*height*.44f;
                    float radius=Mathf.Max(length*2.21f,height*1.61f);
                    var offset=w.Freight?new Vector3(0,radius*1.39f,-radius*.804f):new Vector3(radius,radius*.397f,-radius*.22f);
                    eye.transform.position=target+Quaternion.Euler(0,w.Freight?yaw-32:yaw,0)*offset;
                    eye.transform.LookAt(target);
                    title.text=Models[index]+$"   /   Roll {w.Roll(index):+0;-0;0}°   ·   Pitch {w.Pitch(index):+0;-0;0}°   ·   "+(w.hoisted?
                        $"Lift {Mathf.RoundToInt(100*lift)}%   ·   {HarborLog.Bits(w.serviced)}/3":w.Freight?
                        (w.lastCost>0?"Refit logged":HarborLog.Bits(w.serviced)+" / 3 sealed"):"Pontoons "+(w.Side+3)+" / "+(w.Fore+3));
                    if(settling)title.text=$"{Models[index]}    ·    Refit logged    ·    Work {w.lastCost}    ·    Best {w.Best}";
                }
                else
                {
                    var socket=fittings[detail];
                    eye.transform.position=socket.position+bed.TransformVector(new Vector3(.144f,-.898f,-.329f)*unit);
                    eye.transform.LookAt(socket.position,bed.forward);
                    title.text=Valves[detail]+"   ·   "+((w.serviced&(1<<detail))!=0?"Sealed":Bearings[setting]+"   /   Align "+Bearings[w.Target(index,detail)]+" and press E");
                }
                Gauges(w,w.Freight && detail<0 && !settling,changed);
            }
        }
        Label benchHelp;
        void EnterBench(int model)
        {
            if(!ledgerOpen || Race || model is <0 or >1 || !AtHomePier(OwnBerth,local.Body.position))return;
            StopViewing();
            observing=11;observedPlot=OwnBerth.dock;
            researchRoom=NewPart("Dry dock",transform,Vector3.up*4100);
            researchLens=NewPart("Slipway",researchRoom,Vector3.zero).gameObject.AddComponent<Camera>();
            researchLens.clearFlags=CameraClearFlags.SolidColor;
            researchLens.backgroundColor=new Color(.018f,.066f,.102f);
            researchLens.nearClipPlane=.033f;researchLens.farClipPlane=126;
            researchLens.fieldOfView=41;
            researchImage=new RenderTexture(1536,624,24);
            researchLens.targetTexture=researchImage;
            tern=new TernBench(model,researchRoom,researchLens);
            var water=GameObject.CreatePrimitive(PrimitiveType.Quad);
            water.GetComponent<Collider>().enabled=false;
            water.transform.SetParent(researchRoom,false);
            water.transform.localPosition=Vector3.down*.073f;
            water.transform.localRotation=Quaternion.Euler(90,0,0);
            water.transform.localScale=Vector3.one*(model==0?18:78);
            if(!slipWater)slipWater=new Material(Resources.Load<Shader>("Haven/SlackWater"));
            water.GetComponent<MeshRenderer>().sharedMaterial=slipWater;
            var key=NewPart("Workshop lamp",researchRoom,new Vector3(2.48f,3.813f,-1.47f)*(model==0?1:4)).gameObject.AddComponent<Light>();
            key.range=model==0?9:43;key.intensity=model==0?4.72f:67;
            var pane=ledger.Q<Image>("basin");
            pane.image=researchImage;pane.scaleMode=ScaleMode.ScaleToFit;
            benchHelp=new Label();
            benchHelp.style.color=new Color(1,.846f,.537f);
            benchHelp.style.fontSize=18;benchHelp.style.unityTextAlign=TextAnchor.MiddleCenter;
            tern.Attach(benchHelp);
            pane.parent.Insert(pane.parent.IndexOf(pane)+1,benchHelp);
            ledger.Q("observatory").style.display=DisplayStyle.Flex;
            ledger.Q("house-shop").style.display=DisplayStyle.None;
            ledger.Q<Button>("leave-pool").text="Back to shipwright";
            RunBench();
        }
        void RunBench()
        {
            if(!ledgerOpen || tern==null || OwnBerth?.dock!=observedPlot || !AtHomePier(OwnBerth,local.Body.position))
            {StopViewing();return;}
            var state=OwnBerth.book.Yard;
            var w=state.At(tern.index);
            tern.Frame(state,ledger.Q<Label>("inhabitant"));
            bool inMotion=FulmarLine.Clock-w.began<2400;
            benchHelp.text=inMotion?"Hydraulic lift moving":tern.detail>=0?"A / D   Turn key   ·   E   Seal   ·   X   Overview":
                w.hoisted?"1 / 2 / 3   Inspect fittings   ·   A / D   Orbit   ·   Space   Lower":
                w.Freight?"1–4   Float   ·   Q / R   In / out   ·   A / D   Orbit   ·   Space   Raise   ·   F / L   Save / recall"+
                    (w.serviced==0?"\nC   Next load   ·   B   Training":"\nSeals held   ·   Shift the rails to reach another fitting"):
                "A / D   Orbit   ·   Q   Shift   ·   R   Slide   ·   F   Save   ·   L   Recall   ·   Space   Raise"+(w.serviced==0?"   ·   B   Loaded refits":"");
            var k=Keyboard.current;
            if(k==null || !Application.isFocused || inMotion)return;
            void Set(int act,int n=0)=>Order(82+act,n,tern.index,state.revision);
            if(tern.detail>=0)
            {
                if(k.xKey.wasPressedThisFrame)tern.detail=-1;
                else if(k.dKey.wasPressedThisFrame)tern.setting=(tern.setting+1)%4;
                else if(k.aKey.wasPressedThisFrame)tern.setting=(tern.setting+3)%4;
                else if(k.eKey.wasPressedThisFrame)
                {
                    bool fit=(w.serviced&(1<<tern.detail))==0 && tern.setting==w.Target(tern.index,tern.detail);
                    if(fit)Set(4,tern.detail*4+tern.setting);
                    DiveAudio.Play(fit?"Click":"RimTap",.34f);
                }
                return;
            }
            tern.yaw+=((k.aKey.isPressed?1:0)-(k.dKey.isPressed?1:0))*Time.unscaledDeltaTime*75;
            int target=k.digit1Key.wasPressedThisFrame?0:k.digit2Key.wasPressedThisFrame?1:k.digit3Key.wasPressedThisFrame?2:k.digit4Key.wasPressedThisFrame?3:-1;
            if(k.spaceKey.wasPressedThisFrame)
            {
                if(!w.hoisted && !w.CanLift(tern.index)){DiveAudio.Play("HullStress",.19f);return;}
                Set(3);DiveAudio.Play("LiftRatchet",.32f);
            }
            else if(!w.hoisted)
            {
                if(k.bKey.wasPressedThisFrame && w.serviced==0)Set(5,1);
                else if(k.cKey.wasPressedThisFrame && w.Freight && w.serviced==0)Set(5,2);
                else if(w.Freight && target>=0)tern.selected=target;
                else if(k.qKey.wasPressedThisFrame)Set(0,w.Freight?tern.selected+1:0);
                else if(k.rKey.wasPressedThisFrame)Set(1,w.Freight?tern.selected+1:0);
                else if(k.fKey.wasPressedThisFrame)Set(2);
                else if(k.lKey.wasPressedThisFrame)Set(5);
            }
            else if(target is >=0 and <3)
            {
                if((w.Access&(1<<target))==0){DiveAudio.Play("RimTap",.34f);return;}
                tern.detail=target;
                tern.setting=(w.serviced&(1<<target))==0?0:w.Target(tern.index,target);
            }
        }
    }
}

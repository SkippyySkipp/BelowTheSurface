using System.Linq;
using BelowTheSurface.Inventory;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // The shared ledger closes these cameras on tab change, travel and disconnect.
        void OpenStudy(int page,string title,string back,Color water,float distance=12)
        {
            StopViewing();
            observing=page;observedPlot=OwnBerth.dock;
            researchRoom=NewPart(title,transform,Vector3.up*4200);
            researchLens=NewPart("Glass",researchRoom,Vector3.zero).gameObject.AddComponent<Camera>();
            researchLens.clearFlags=CameraClearFlags.SolidColor;
            researchLens.backgroundColor=water;
            researchLens.nearClipPlane=.014f;researchLens.farClipPlane=distance;
            researchLens.fieldOfView=34;
            researchImage=new RenderTexture(1536,624,24);
            researchLens.targetTexture=researchImage;
            var pane=ledger.Q<Image>("basin");
            pane.image=researchImage;pane.scaleMode=ScaleMode.ScaleToFit;
            benchHelp=new Label();
            benchHelp.style.color=new Color(1,.846f,.537f);
            benchHelp.style.fontSize=18;benchHelp.style.unityTextAlign=TextAnchor.MiddleCenter;
            pane.parent.Insert(pane.parent.IndexOf(pane)+1,benchHelp);
            ledger.Q("observatory").style.display=DisplayStyle.Flex;
            ledger.Q("house-shop").style.display=DisplayStyle.None;
            ledger.Q<Button>("leave-pool").text=back;
        }
        void CloseStudy()
        {
            StopViewing();
            if(ledgerOpen)FillLedger();
        }

        sealed class RimStudy
        {
            internal readonly int version,angle,kind;
            internal int dial,choice=-1;
            internal float since,roll;
            readonly Transform frame,animal,dish,host,room,bottom;
            readonly float radius;
            readonly Vector3 socket;
            readonly Quaternion stance;
            internal RimStudy(Transform space,ItemDefinition tool,PassengerLog ticket)
            {
                room=space;
                frame=NewPart("Frame",space,Vector3.zero);
                version=ticket.revision;angle=ticket.angle;kind=ticket.kind;
                var gear=tool.SpawnModel(frame,ticket.level).transform;
                gear.localRotation=Quaternion.Euler(0,0,90);
                gear.localScale=Vector3.one;
                // Same section and mouth plane as the woven nets in ArtSource/Nets.
                int tier=Mathf.Clamp(ticket.level,0,3);
                float reach=new[]{.202f,.238f,.273f,.316f}[tier];
                float length=new[]{.322f,.361f,.399f,.439f}[tier];
                float pitch=new[]{27,26,24,22}[tier]*Mathf.Deg2Rad;
                radius=new[]{.178f,.216f,.253f,.294f}[tier];
                var fromHandle=new Vector3(Mathf.Cos(pitch),0,Mathf.Sin(pitch));
                gear.localPosition=Vector3.left*length-reach*fromHandle;
                float side=(ticket.angle%2==0?1:-1);
                float offset=side*radius*(tier==3?.942f:1);
                socket=new Vector3(0,offset,0);
                // Stop the animal on one of the twelve faces around the haft.
                frame.localRotation=Quaternion.AngleAxis(side*90-30*angle,Vector3.right);
                stance=Quaternion.LookRotation(fromHandle,side*Vector3.up);
                animal=NewPart("Ribbon",space,Vector3.zero);
                FoundryPart("SaffronShrimp",animal,Vector3.zero);
                animal.localScale=Vector3.one*.122f;
                TintStudy(animal,27+kind-1);
                dish=FoundryPart("SaffronDish",space,new Vector3(-.12f,-.021f,-.094f));
                dish.localScale=Vector3.one*.198f;
                host=FoundryPart("SaffronHost",space,new Vector3(.21f,-.077f,-.022f));
                host.localScale=Vector3.one*.205f;
                TintStudy(host,33);
                TintStudy(dish,31);
                var seabed=FoundryPart("NacreBank",space,new Vector3(0,-.097f,0));
                seabed.localScale=Vector3.one*.316f;
                TintStudy(seabed,32);
                bottom=seabed;
                var lamp=NewPart("Task lamp",room,new Vector3(-.213f,.62f,.428f)).gameObject.AddComponent<Light>();
                lamp.intensity=.83f;lamp.range=1.73f;
            }
            internal bool Aligned=>dial==angle && Mathf.Abs(Mathf.DeltaAngle(roll,30*dial))<2;
            internal void Move(Camera camera,Label header,Label help)
            {
                float t=Time.unscaledTime;
                float drift=.0018f*Mathf.Sin(t*4.7f);
                bool turn=choice<0;
                frame.gameObject.SetActive(turn);
                bottom.gameObject.SetActive(!turn);
                dish.gameObject.SetActive(!turn);
                host.gameObject.SetActive(!turn);
                var eye=camera.transform;
                if(turn)
                {
                    roll=Mathf.MoveTowardsAngle(roll,dial*30,255*Time.unscaledDeltaTime);
                    int side=angle%2==0?1:-1;
                    frame.localRotation=Quaternion.AngleAxis(roll+side*90-30*angle,Vector3.right);
                    animal.localPosition=frame.localRotation*(socket+side*Vector3.up*(.039f+drift));
                    animal.localRotation=frame.localRotation*stance*Quaternion.Euler(0,4*Mathf.Sin(t*2.3f),0);
                    var wide=new Vector3(.145f,.213f,radius*3.91f);
                    float zoom=1-Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Abs(Mathf.DeltaAngle(roll,30*angle))/39f));
                    eye.localPosition=Vector3.Lerp(wide,new Vector3(-.213f,.289f,radius+.354f),zoom);
                    eye.LookAt(room.position+zoom*(Vector3.forward*(radius+.048f)+Vector3.right*.039f));
                    header.text=Aligned?PassengerLog.Name(kind)+"   /   Alive on the rim":"Net inspection   /   "+(dial+1).ToString("00")+" of 12";
                    help.text=Aligned?"E   Coax onto shell   ·   F   Follow to anemone":"A / D   Roll one notch   ·   Bring the shrimp to the front";
                    return;
                }
                float x=Mathf.Clamp01((t-since)/3.6f);
                float path=choice==0?0:x*x*(3-2*x);
                float jump=Mathf.Sin(path*Mathf.PI);
                var point=new Vector3(-.123f,-.005f,-.002f);
                var finish=new Vector3(.214f,.057f,-.028f);
                animal.localPosition=Vector3.Lerp(point,finish,path)+new Vector3(0,drift+jump*.063f,.047f*jump);
                animal.localRotation=Quaternion.Euler(15-25*jump+2*Mathf.Sin(3*t),95-31*path+7*Mathf.Sin(t*1.51f),7*Mathf.Sin(t*3));
                eye.localPosition=new Vector3(.019f,.247f,.379f)+Vector3.right*(-.089f+.203f*path);
                eye.LookAt(room.position+new Vector3(-.096f+.271f*path,.022f,.01f));
                header.text=PassengerLog.Name(kind)+(choice==0?"   /   Shell study":"   /   Home among the tentacles");
                help.text=choice==0?"F   Watch it swim home   ·   E   Finish study":x<1?"Follow the white feelers":"E   Record the host";
            }
        }
        static void TintStudy(Transform obj,int mode)
        {
            var paint=new MaterialPropertyBlock();
            foreach(var part in obj.GetComponentsInChildren<MeshRenderer>())
            {
                part.GetPropertyBlock(paint);
                paint.SetVector("_Petrel",new Vector4(0,0,0,mode));
                SaltglassFinish.Apply(part,paint);
            }
        }
        RimStudy weave;
        void InspectNet()
        {
            if(!ledgerOpen || Race || OwnBerth?.book?.Passenger is not {Riding:true} ticket)return;
            var net=local.Inventory.Slots.FirstOrDefault(x=>!x.IsEmpty && x.Item.IsNet);
            if(net==null)return;
            OpenStudy(12,"Under the loupe","Back to net",new Color(.012f,.059f,.073f));
            weave=new RimStudy(researchRoom,net.Item,ticket);
            RollNet();
        }
        void RollNet()
        {
            var w=weave;
            if(!ledgerOpen || w==null || OwnBerth?.book?.Passenger.revision!=w.version || OwnBerth.dock!=observedPlot)
            {CloseStudy();return;}
            w.Move(researchLens,ledger.Q<Label>("inhabitant"),benchHelp);
            var k=Keyboard.current;
            if(k==null || !Application.isFocused)return;
            if(w.choice<0 && (k.aKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame))
            {
                w.dial=(w.dial+(k.aKey.wasPressedThisFrame?11:1))%12;
                DiveAudio.Play("Click",.17f);
            }
            else if(w.Aligned)
            {
                if(k.fKey.wasPressedThisFrame && w.choice!=1)
                {w.choice=1;w.since=Time.unscaledTime;DiveAudio.Play("Click",.22f);}
                else if(k.eKey.wasPressedThisFrame)
                {
                    if(w.choice<0){w.choice=0;w.since=Time.unscaledTime;}
                    else if(w.choice==0 || Time.unscaledTime-w.since>=3.6f)Order(88,w.dial,w.choice,w.version);
                }
            }
        }
    }
}

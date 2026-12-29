using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        TextField petName;
        Drifter petPortrait;
        int petEditFrame=-1;
        bool ProtectPetEntry(bool escape)
        {
            if(local.Health.IsDead || panel || stage!=null)return false;
            if(petEditFrame==Time.frameCount)return true;
            if(!NamingCrab || petName.name!="companion-name")return false;
            if(escape)
            {
                petEditFrame=Time.frameCount;
                petName.SetValueWithoutNotify(PetName(OwnBerth.book,OwnBerth.book.pet));
                ((VisualElement)petName.panel.focusController.focusedElement).Blur();
            }
            return true;
        }
        Button BindPetEntry(TextField field,int kind,int revision)
        {
            field.name="companion-name";
            field.tooltip="Enter saves the name. Escape cancels the edit.";
            void Save()
            {
                if(field!=petName || field.panel==null || petEditFrame==Time.frameCount)return;
                petEditFrame=Time.frameCount;
                field.Blur();
                Order(66,kind,0,revision,field.value);
            }
            field.RegisterCallback<KeyDownEvent>(evt=>
            {
                if(evt.keyCode!=KeyCode.Return && evt.keyCode!=KeyCode.KeypadEnter)return;
                if(evt.isPropagationStopped)return;
                evt.StopImmediatePropagation();
                Save();
            },TrickleDown.TrickleDown);
            return new Button(Save){text="Name"};
        }
        bool NamingCrab=>petName?.panel!=null && petName.panel.focusController.focusedElement is VisualElement field &&
            (petName==field || petName.Contains(field));
        static string PetName(HarborLog home,int kind)
        {
            string given=kind==1?home.hermit:home.fiddler;
            return string.IsNullOrWhiteSpace(given)?(kind==1?"Juniper":"Skipper"):SteamDiveLobby.CleanName(given);
        }
        static string DrifterOrder(Berth b,FishingProfile p,CoopInput input)
        {
            var h=p.Harbor;
            int n=input.specimen;
            if(input.revision!=h.petRevision)return "Check the shelter again.";
            switch(input.slot)
            {
                case 65 when n is >=0 and <=2 && h.pet!=n:
                    h.pet=n;
                    b.greetUntil=0;
                    break;
                case 66 when n is 1 or 2 && h.pet==n && input.identity is {Length:>0 and <=20}:
                    var name=SteamDiveLobby.CleanName(input.identity);
                    if(name=="Diver" && input.identity.Trim()!="Diver")return "Use letters or numbers in the name.";
                    if(n==1)h.hermit=name;
                    else h.fiddler=name;
                    break;
                case 67 when h.pet==n && n is 1 or 2:
                    float now=OceanRenderer.Active.WaveTime;
                    if(b.greetUntil>now)return "Give your friend a moment.";
                    b.greetUntil=now+4;
                    return PetName(h,n)+(n==1?" peeks out and taps your hand.":" waves the big claw.");
                default:return "Choose a companion first.";
            }
            h.petRevision++;
            p.SaveHarbor();
            return h.pet==0?"The crabs are back on the shore.":PetName(h,h.pet)+" is home.";
        }

        sealed class Drifter
        {
            internal readonly Transform bed,pet;
            internal readonly int kind;
            internal string mood;
            readonly Transform[] legs,claws;
            float hello,notice;
            bool close;
            // Back the cabinet into the starboard window bay. In the larger
            // halls use the solid panel just before the study door, clear of
            // the gallery steps and the kitchen. Bed origin is the sand.
            internal const float Sand=.902f;
            internal static Vector3 Spot(HousePlan plan)
            {
                if(plan.tier==1)return new Vector3(5.773f,plan.floor+Sand,-1.192f);
                float wall=plan.tanks[0].Size.x*.5f+.355f;
                float bay=plan.tanks[1].Centre.z*2;
                return new Vector3(wall-.56f,plan.floor+Sand,bay+2.544f);
            }

            internal Drifter(Transform parent,HousePlan plan,int species)
            {
                bed=NewPart("Shore shelter",parent,Spot(plan));
                bed.localRotation=Quaternion.Euler(0,90,0);
                Haven("LagoonShelter",bed,Vector3.down*Sand);
                kind=species;
                if(kind is not (1 or 2))return;
                pet=NewPart("Shore friend",bed,new Vector3(0,.093f,-.076f));
                Transform Shell(string piece,Transform joint,Vector3 offset)
                {
                    var item=FoundryPart("Drifter"+piece,joint,offset);
                    var block=new MaterialPropertyBlock();
                    foreach(var r in item.GetComponentsInChildren<MeshRenderer>())
                    {
                        r.GetPropertyBlock(block);
                        block.SetVector("_Petrel",new Vector4(0,0,kind,3));
                        r.SetPropertyBlock(block);
                    }
                    return item;
                }
                Shell(kind==1?"Hermit":"Fiddler",pet,Vector3.zero);
                legs=new Transform[kind==1?6:8];
                claws=new Transform[2];
                for(int i=0;i<2;i++)
                {
                    int s=i==0?-1:1;
                    var side=NewPart("Side",pet,Vector3.zero);
                    side.localScale=new Vector3(s,1,1);
                    for(int j=0;j<legs.Length/2;j++)
                    {
                        float row=(float)j/(legs.Length/2-1);
                        var leg=NewPart("Walking leg",side,new Vector3(.074f,-.008f,Mathf.Lerp(-.043f,.049f,row)));
                        Shell("Leg",leg,Vector3.zero);
                        legs[j*2+i]=leg;
                    }
                    var claw=claws[i]=NewPart("Claw",side,new Vector3(.069f,-.012f,-.054f));
                    claw.localScale=Vector3.one*(i==1?(kind==1?1.08f:1.35f):.78f);
                    Shell("Claw",claw,Vector3.zero);
                }
            }
            internal void Act(float time,Vector3 eye,float greeting)
            {
                if(!pet)return;
                float range=(bed.position-eye).sqrMagnitude;
                if(range>21*21)
                {
                    if(pet.gameObject.activeSelf)pet.gameObject.SetActive(false);
                    close=false;
                    return;
                }
                if(!pet.gameObject.activeSelf)pet.gameObject.SetActive(true);
                if(range<2.56f*2.56f && !close){hello=time+3.3f;close=true;}
                if(range>3.5f*3.5f)close=false;
                if(range>8*8 && time<notice)return;
                notice=time+.13f;
                float t=Mathf.Repeat(time+(kind==1?3:14),32);
                bool play=greeting>time;
                float wave=play?1:Mathf.Clamp01(hello-time);
                float walk=Mathf.Clamp01(Mathf.Min(t-7,31-t));
                float arc=Mathf.Clamp01((t-7)/24)*Mathf.PI*2;
                mood=play?"Playing":wave>0?"Greeting":walk>0?"Exploring":"Resting";
                // Skitter between the shells. Keep the walking feet on the
                // sand, clear of the lamp, lip and the mouth of the cave.
                float x=.154f*Mathf.Sin(arc),z=-.076f-.029f*(1-Mathf.Cos(arc));
                float gait=time*10;
                pet.localPosition=new Vector3(x,.093f+.006f*walk*Mathf.Abs(Mathf.Cos(gait))+.003f*Mathf.Sin(time*2.7f),z);
                pet.localRotation=Quaternion.Euler((1-walk)*4-8*wave,19+Mathf.Sin(arc)*42,walk*3*Mathf.Sin(gait));
                for(int i=0;i<legs.Length;i++)
                {
                    float p=gait+Mathf.PI*((i/2+i%2)%2),row=(float)(i/2)/(legs.Length/2-1);
                    legs[i].localRotation=Quaternion.Euler(0,Mathf.Lerp(28,-31,row)+walk*Mathf.Sin(p)*15,
                        Mathf.Max(0,Mathf.Cos(p))*walk*13-1.8f);
                }
                for(int i=0;i<2;i++)
                {
                    float salute=wave*(i==1?1:.31f);
                    claws[i].localRotation=Quaternion.Euler(-9+walk*9+salute*(46+16*Mathf.Sin(time*6+i)),
                        9+Mathf.Sin(time*2+i)*5,10*salute);
                }
            }
        }

        void VisitDrifter(Berth b)
        {
            if(!ledgerOpen || b.id!=MyBerth || b.book.pet is not (1 or 2) || !CanStudy(b,local.Body.position) ||
                !homesArt.TryGetValue(b.dock,out var home) || home.shelter==null)return;
            StopViewing();
            observedPlot=b.dock;
            observing=7;
            researchRoom=NewPart("Drifter view",transform,Vector3.up*3600);
            petPortrait=new Drifter(researchRoom,b.book.Plan,b.book.pet);
            petPortrait.bed.localPosition=Vector3.zero;
            researchLens=NewPart("Basket view",researchRoom,Vector3.zero).gameObject.AddComponent<Camera>();
            researchLens.clearFlags=CameraClearFlags.SolidColor;
            researchLens.backgroundColor=new Color(.019f,.079f,.109f);
            researchLens.fieldOfView=41;
            researchLens.nearClipPlane=.024f;researchLens.farClipPlane=7;
            researchImage=new RenderTexture(1280,560,24);
            researchLens.targetTexture=researchImage;
            ledger.Q<Image>("basin").image=researchImage;
            ledger.Q("observatory").style.display=DisplayStyle.Flex;
            ledger.Q("house-shop").style.display=DisplayStyle.None;
            ledger.Q<Button>("leave-pool").text="Back to shelter";
            FollowDrifter(b);
        }
        void FollowDrifter(Berth b)
        {
            if(!CanStudy(b,local.Body.position) || !homesArt.ContainsKey(b.dock)){StopViewing();return;}
            var pet=petPortrait;
            if(pet==null || pet.kind!=b.book.pet || !pet.pet){StopViewing();return;}
            pet.Act(OceanRenderer.Active.WaveTime,pet.bed.position,b.greetUntil);
            pet.pet.localPosition=new Vector3(0,.093f+.003f*Mathf.Sin(OceanRenderer.Active.WaveTime*2.7f),-.076f);
            var center=pet.pet.position+Vector3.up*.059f;
            researchLens.transform.position=center+pet.bed.rotation*new Vector3(-.31f,.224f,-.692f);
            researchLens.transform.LookAt(center);
            var caption=ledger.Q<Label>("inhabitant");
            if(caption.userData as string!=pet.mood)
            {
                caption.text=PetName(b.book,pet.kind)+"    /    "+pet.mood;
                caption.userData=pet.mood;
            }
        }
    }
}

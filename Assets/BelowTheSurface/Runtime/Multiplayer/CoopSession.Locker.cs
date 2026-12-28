using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // One physical cabinet at the planted lodge. Each diver operates the
        // latch and equips gear on their own card, even when the owner is away.
        bool CanUseLocker(Berth diver,Vector3 position)=>!Race && diver?.book!=null &&
            AtHomePier(diver,position) && CanStudy(diver,position);

        internal static bool FacingLocker(Berth lodge,Vector3 position,Vector3 look,Vector3? eye=null)
        {
            var anchor=LockerAnchor(lodge.book.Plan);
            var feet=lodge.Local(position)-anchor;
            if(feet.x<.377f || (feet-Vector3.right*.72f).sqrMagnitude>=.79f)return false;
            // The doors face east. Use the sightline at the handles, even when
            // a diver leans in or looks down from over one shoulder.
            var from=lodge.Local(eye??(position+Vector3.up*1.52f))-anchor;
            var ray=Quaternion.Inverse(lodge.Rotation)*look;
            if(ray.x>=-.001f || from.x<.49f)return false;
            var hit=from+ray*((.49f-from.x)/ray.x);
            return Mathf.Abs(hit.z)<.63f && hit.y>.33f && hit.y<2.25f;
        }

        static string OpticLabel(int slot)=>slot switch
        {
            0=>"Empty mount",-1=>"Night vision   /   Green",-2=>"Night vision   /   Color",
            _=>EquipmentCatalog.Get(Gear.Lamp).At(slot-1)?.label??"Basic headlamp"
        };
        static string OpticStats(int slot)=>slot switch
        {
            0=>"No light",<0=>"Quiet",
            _=>$"{EquipmentCatalog.Get(Gear.Lamp).Value(slot-1):0.#} m   +{(slot==1?20:slot==2?35:50)}% detection"
        };
        Transform DisplaySuit(Transform parent,int suit,int slot)
        {
            var catalog=local.Profile.Catalog.suits;
            var rig=local.Visuals.PreviewRig(parent,catalog[Mathf.Clamp(suit,0,catalog.Length-1)]);
            rig.localRotation=Quaternion.Euler(0,180,0);
            if(slot!=0)
            {
                GameObject model=slot<0?TackleCatalog.Tier(TackleCatalog.Current.optics,-slot).model:
                    slot==1?EquipmentCatalog.Current.starterLamp:EquipmentCatalog.Get(Gear.Lamp).At(slot-1)?.model;
                if(model)
                {
                    var lens=Instantiate(model,rig,false).transform;
                    lens.name="Fitted optic";
                    lens.localPosition=new Vector3(0,1.609f,0)+(slot>0?new Vector3(0,.145f,.147f):Vector3.forward*.205f);
                    lens.localRotation=Quaternion.Euler(0,180,0);
                    lens.localScale=Vector3.one*(slot>0?.68f:1);
                }
            }
            foreach(var c in rig.GetComponentsInChildren<Collider>(true))c.enabled=false;
            return rig;
        }
        // Both versions of the Dock Lodge leave the west sill open.
        internal static Vector3 LockerAnchor(HousePlan plan)
        {
            if(plan.tier==1)return new Vector3(-5.807f,plan.floor,-1.756f);
            // The Pavilion's turned post stands further into the room
            // than the Manor's. Keep the doors and cap in the lit bay.
            if(plan.tier==2)return new Vector3(-4.815f,plan.floor,-1.13f);
            return new Vector3(-4.756f,plan.floor,-.736f);
        }
        sealed class Locker
        {
            internal readonly Transform root,left,right;
            internal Transform suit;
            readonly Light workLight;
            float open;
            int lastSuit=-1,lastOptic;
            internal Locker(Transform parent,HousePlan plan,bool server)
            {
                root=NewPart("Diving locker",parent,LockerAnchor(plan));
                root.localRotation=Quaternion.Euler(0,-90,0);
                Block(root,new Vector3(0,1.15f,0),new Vector3(1.269f,2.3f,.754f));
                if(server)return;
                FoundryPart("WardrobeCasing",root,Vector3.zero);
                FoundryPart("WardrobeStand",root,Vector3.up*.222f);
                workLight=NewPart("Opal work lamp",root,new Vector3(0,1.954f,-.218f)).gameObject.AddComponent<Light>();
                workLight.range=1.833f;
                workLight.color=new Color(1,.797f,.559f);
                workLight.enabled=false;
                left=NewPart("Port door",root,new Vector3(-.56f,0,-.339f));
                right=NewPart("Starboard door",root,new Vector3(.56f,0,-.339f));
                FoundryPart("WardrobeLeaf",left,Vector3.zero);
                FoundryPart("WardrobeLeaf",right,Vector3.zero);
                right.localScale=new Vector3(-1,1,1);
            }
            internal void Show(CoopSession session,Berth b,float dt)
            {
                if(!left)return;
                if(session.OwnBerth is Berth wearer && wearer.dock==b.id)b=wearer;
                float target=b.locker?1:0;
                if(open!=target)
                {
                    if(open==0 || open==1)DiveAudio.Play("Click",.21f,root.position);
                    open=Mathf.MoveTowards(open,target,dt*1.44f);
                    workLight.enabled=open>.02f;
                    workLight.intensity=1.227f*Mathf.SmoothStep(0,1,open);
                    float yaw=Mathf.SmoothStep(0,112,open);
                    left.localRotation=Quaternion.Euler(0,yaw,0);
                    right.localRotation=Quaternion.Euler(0,-yaw,0);
                }
                if(open==0)
                {
                    if(suit)suit.gameObject.SetActive(false);
                    return;
                }
                if(!suit || b.dressIndex!=lastSuit || b.dressLens!=lastOptic)
                {
                    if(suit){suit.gameObject.SetActive(false);Destroy(suit.gameObject);}
                    lastSuit=b.dressIndex;lastOptic=b.dressLens;
                    suit=session.DisplaySuit(root,lastSuit,lastOptic);
                    suit.localPosition=new Vector3(0,.24f,-.041f);
                    suit.localScale=Vector3.one*.926f;
                }
                if(!suit.gameObject.activeSelf)suit.gameObject.SetActive(true);
            }
        }

        Vector3 fittingPlace;
        int fittingSuit,fittingTier;
        void WatchFitting(Berth lodge)
        {
            if(!researchLens || !CanUseLocker(OwnBerth,local.Body.position) ||
                (local.Body.position-fittingPlace).sqrMagnitude>1.21f ||
                local.Profile.SuitIndex!=fittingSuit || lodge.book?.Tier!=fittingTier)CloseStudy();
        }
        void LockerPreview(Berth b,int slot)
        {
            if(!ledgerOpen || b?.id!=MyBerth || !CanUseLocker(b,local.Body.position) ||
               slot!=0 && !local.Profile.OwnsOptic(slot))return;
            StopViewing();
            observedPlot=b.dock;
            fittingPlace=local.Body.position;
            fittingSuit=local.Profile.SuitIndex;
            fittingTier=berths[b.dock].book.Tier;
            observing=8;
            researchRoom=NewPart("Suit fitting",transform,3600*Vector3.up);
            var rig=DisplaySuit(researchRoom,local.Profile.SuitIndex,slot);
            rig.localRotation=Quaternion.Euler(0,159,0);
            researchLens=NewPart("Fitting mirror",researchRoom,new Vector3(0,1.666f,-1.37f)).gameObject.AddComponent<Camera>();
            researchLens.transform.LookAt(rig.TransformPoint(Vector3.up*1.44f));
            researchLens.fieldOfView=39;
            researchLens.nearClipPlane=.037f;researchLens.farClipPlane=4;
            researchLens.clearFlags=CameraClearFlags.SolidColor;
            researchLens.backgroundColor=new Color(.024f,.075f,.12f);
            researchImage=new RenderTexture(1280,560,24);
            researchLens.targetTexture=researchImage;
            var key=NewPart("Softbox",researchRoom,new Vector3(.44f,1.9f,-1.03f)).gameObject.AddComponent<Light>();
            key.range=2.7f;key.intensity=1.94f;
            ledger.Q<Image>("basin").image=researchImage;
            ledger.Q("observatory").style.display=DisplayStyle.Flex;
            ledger.Q("house-shop").style.display=DisplayStyle.None;
            ledger.Q<Label>("inhabitant").text=local.Profile.Suit.displayName+"   /   "+OpticLabel(slot)+"   /   "+OpticStats(slot);
            ledger.Q<Button>("leave-pool").text="Back to locker";
        }
    }
}

using System.Collections.Generic;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        sealed class PlateClimate {internal int sky,coast;}
        readonly System.Runtime.CompilerServices.ConditionalWeakTable<Texture2D,PlateClimate> printConditions=new();
        Texture2D proof,mountedPrint,inspection;
        Transform pictureStand,printDesk;
        int printSlot,printRevision;
        int mounted=-1,confirmPrint=-1;
        bool crop;
        float shutter;

        void ArmCamera(float delay)
        {
            if(Race || stage!=null || panel || !local.Motor.enabled || local.Health.IsDead ||
                local.Motor.InGuardianAttack || Training(OwnBerth,AtMeet(OwnBerth)))return;
            if(ledgerOpen)CloseLedger();
            CancelLight();
            StartExposure();
            shutter=Time.unscaledTime+Mathf.Clamp(delay,1,9);
            confirmPrint=-1;
        }

        // Hide the local first-person rig and every other avatar whose current berth
        // has not opted in. The temporary render never uses the system display.
        Texture2D Expose(Camera basis)
        {
            if(!basis || local==null)return null;
            var lens=NewPart("Field camera",transform,Vector3.zero).gameObject.AddComponent<Camera>();
            lens.enabled=false;
            var previous=RenderTexture.active;
            var target=RenderTexture.GetTemporary(FieldAlbum.Width,FieldAlbum.Height,24,RenderTextureFormat.ARGB32);
            var hidden=new List<Renderer>();
            var panels=new List<Canvas>();
            Texture2D image=null;
            try
            {
                lens.CopyFrom(basis);
                lens.enabled=false;
                lens.transform.SetPositionAndRotation(basis.transform.position,basis.transform.rotation);
                lens.targetTexture=target;
                lens.aspect=16f/9;
                lens.fieldOfView=PlateFov(basis);
                lens.ResetProjectionMatrix();
                lens.allowHDR=false;
                var permitted=new HashSet<FirstPersonBodyVisuals>();
                foreach(var member in berths.Values)
                {
                    if(!member.portrait || member.id==MyBerth)continue;
                    var avatar=Source(member.id);
                    if(CanPrint(member.id,avatar) && avatar.Visuals)permitted.Add(avatar.Visuals);
                }
                foreach(var rig in FindObjectsByType<FirstPersonBodyVisuals>())
                    if(!permitted.Contains(rig))
                        foreach(var r in rig.GetComponentsInChildren<Renderer>(true))
                            if(r && !r.forceRenderingOff){r.forceRenderingOff=true;hidden.Add(r);}
                // Harbor signs can include player names. Do not photograph UI or saved prints.
                foreach(var plate in FindObjectsByType<Canvas>())
                {
                    if(!plate.enabled || plate.renderMode!=RenderMode.WorldSpace)continue;
                    panels.Add(plate);plate.enabled=false;
                }
                if(basis==Camera.main || basis.name=="Survey glass")
                {
                    var floor=FindAnyObjectByType<Ocean.Seafloor>();
                    if(floor)floor.DrawFor(lens);
                }
                lens.Render();
                RenderTexture.active=target;
                image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false){wrapMode=TextureWrapMode.Clamp};
                image.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);
                image.Apply(false);
                var sea=Ocean.OceanRenderer.Active;
                if(sea)
                {
                    int stamp=1+(int)((uint)sea.FloorSeed%9000)*100+Mathf.Clamp(WeatherTask(sea)+1,0,9)*10+
                        Mathf.Clamp(Mathf.FloorToInt(Mathf.Repeat(Ocean.MidnightShoal.Day(sea),1)*10),0,9);
                    printConditions.Add(image,new PlateClimate{sky=stamp,coast=sea.FloorSeed});
                }
                return image;
            }
            catch(System.Exception error)
            {
                if(image)Destroy(image);
                Debug.LogWarning("Field camera could not render. "+error.Message);
                return null;
            }
            finally
            {
                foreach(var r in hidden)if(r)r.forceRenderingOff=false;
                foreach(var c in panels)if(c)c.enabled=true;
                RenderTexture.active=previous;
                if(lens){lens.targetTexture=null;Destroy(lens.gameObject);}
                RenderTexture.ReleaseTemporary(target);
            }
        }
        float PlateFov(Camera lens)
        {
            float scale=Mathf.Min(1,lens.aspect*9f/16)*(crop?.61f:1f);
            return Mathf.Atan(Mathf.Tan(.5f*lens.fieldOfView*Mathf.Deg2Rad)*scale)*2*Mathf.Rad2Deg;
        }
        void DrawFinder()
        {
            if(shutter<=0 || ledgerOpen)return;
            float width=Mathf.Min(Screen.width,Screen.height*16f/9)*(crop?.61f:1f);
            float height=width*9/16;
            float x=(Screen.width-width)*.5f,y=(Screen.height-height)*.5f;
            for(int i=0;i<4;i++)
            {
                float a=x+((i&1)==0?4:width-6),b=y+(i<2?4:height-6);
                VoyageOverlay.Fill(new Rect(a-((i&1)==0?0:26),b,28,2),VoyageOverlay.Rim,1);
                VoyageOverlay.Fill(new Rect(a,b-(i<2?0:26),2,28),VoyageOverlay.Rim,1);
            }
            int n=Mathf.CeilToInt(Mathf.Max(0,shutter-Time.unscaledTime));
            InteractionText.Draw(new Rect(0,y+34,Screen.width,28),$"Photo in {n}   ·   [M] Cancel");
        }
        void CheckShutter()
        {
            if(shutter<=0)return;
            if(local==null || ledgerOpen || panel || stage!=null || local.Health.IsDead || !local.Motor.enabled ||
                local.Motor.InGuardianAttack || local.Inventory.IsOpen || local.Motor.MenuOpen || local.Vitals.OxygenNormalized<.22f)
            {shutter=0;CancelLight();return;}
            ReviewExposure();
            TraceLamps();
            if(Time.unscaledTime<shutter)return;
            shutter=0;
            var shot=Expose(local.Motor.View.GetComponent<Camera>());
            DevelopLights(shot,local.Motor.View.GetComponent<Camera>());
            if(!shot){HarborNotice("Camera unavailable. Your earlier photo is safe.");return;}
            if(proof)Destroy(proof);
            proof=shot;
            DiveAudio.Play("Click",.5f);
            HarborNotice("Photograph ready   ·   M → Camera to keep or retake");
        }
        void PreviewPlate(int index)
        {
            StopViewing();
            Texture2D preview=index<0?proof:FieldAlbum.Read(index);
            if(!preview){HarborNotice("This print could not be read.");return;}
            if(index>=0)inspection=preview;
            observing=9;
            ledger.Q("observatory").style.display=DisplayStyle.Flex;
            ledger.Q("house-shop").style.display=DisplayStyle.None;
            ledger.Q<Label>("inhabitant").text=index<0?"Contact print   ·   Not yet saved":"Plate "+(index+1);
            ledger.Q<Button>("leave-pool").text="Back to camera";
            var pane=ledger.Q<Image>("basin");
            pane.scaleMode=ScaleMode.ScaleToFit;
            pane.image=preview;
        }
        void StorePlate(int index)
        {
            if(!proof)return;
            if(FieldAlbum.Exists(index) && confirmPrint!=index)
            {confirmPrint=index;FillLedger();return;}
            printConditions.TryGetValue(proof,out var climate);
            if(!FieldAlbum.Keep(index,proof,climate?.sky??0,climate?.coast)){HarborNotice("Unable to keep that photo. The preview is still available.");return;}
            Destroy(proof);proof=null;
            confirmPrint=-1;
            FieldAlbum.Framed=index;
            ClearStand();
            if(ledgerOpen)FillLedger();
        }
        void DisplayPlate(Berth b)
        {
            if(b==null || b.dock<=0 || !homesArt.TryGetValue(b.dock,out var house) || !house.desk)
            {
                if(!ReferenceEquals(printDesk,null))ClearStand();
                return;
            }
            // The harbor ticks every frame. Remember empty and damaged plates too,
            // until the desk, current save or local selection actually changes.
            if(printDesk==house.desk && printSlot==DiveDisplay.SaveSlot && printRevision==FieldAlbum.Revision &&
                (mounted<0 || mountedPrint && pictureStand && pictureStand.parent==house.desk))return;
            ClearStand();
            printDesk=house.desk;
            printSlot=DiveDisplay.SaveSlot;
            printRevision=FieldAlbum.Revision;
            int frame=FieldAlbum.Framed;
            if(frame<0)return;
            mountedPrint=FieldAlbum.Read(frame);
            if(!mountedPrint)return;
            mounted=frame;
            pictureStand=NewPart("Contact print",house.desk,new Vector3(-.665f,.954f,.373f));
            pictureStand.localRotation=Quaternion.Euler(-6,172,0);
            FoundryPart("FolioStand",pictureStand,Vector3.zero);
            var paper=new GameObject("Plate",typeof(RectTransform),typeof(Canvas),typeof(UnityEngine.UI.RawImage));
            var rect=(RectTransform)paper.transform;
            rect.SetParent(pictureStand,false);
            rect.localPosition=new Vector3(0,.135f,-.019f);
            rect.sizeDelta=new Vector2(768,432);
            rect.localScale=Vector3.one*(.34f/768);
            paper.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
            var view=paper.GetComponent<UnityEngine.UI.RawImage>();
            view.texture=mountedPrint;view.raycastTarget=false;
        }
        void ClearStand()
        {
            RemoveWatchPart(pictureStand);
            if(mountedPrint)Destroy(mountedPrint);
            mountedPrint=null;pictureStand=null;printDesk=null;mounted=-1;
        }
        void PackCamera()
        {
            shutter=0;CancelLight();previousStroke=null;
            ClearStand();
            if(proof)Destroy(proof);
            if(inspection)Destroy(inspection);
        }
    }
}

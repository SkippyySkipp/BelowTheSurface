using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        void OpenFamilyPlate(int page)
        {
            if(server || Race || !ledgerOpen || chapter!=3 || listingGroup!=17 ||
                OwnBerth?.book?.Cove(yardRow) is not {kind:2,run:{ } run} site ||
                !FamilySheet.Unlocked(run,page))return;
            var kind=Resolve(run.founder);
            if(!kind || !kind.HasModel)return;
            var drawing=PaintFamily(kind,run,site.seed,page);
            if(!drawing){HarborNotice("Could not open this drawing. Your sighting is still recorded.");return;}
            StopViewing();
            // Inspection pages use the same disposal and navigation as the field atlas.
            inspection=drawing;observing=9;
            ledger.Q("observatory").style.display=DisplayStyle.Flex;
            ledger.Q("house-shop").style.display=DisplayStyle.None;
            ledger.Q<Label>("inhabitant").text=kind.DisplayName+"   /   Family "+run.skin+"   ·   "+
                (page==3?"Three generations at the same scale":
                    "Gen "+(page+1)+"   ·   "+FamilySheet.Study(page)+"   ·   "+FamilySheet.LengthCm(page)+" cm");
            ledger.Q<Button>("leave-pool").text="Back to families";
            var pane=ledger.Q<Image>("basin");
            pane.scaleMode=ScaleMode.ScaleToFit;pane.image=inspection;
        }

        // Only a newly spawned specimen is visible in this tiny studio. No scene camera,
        // diver, player name, screenshot, album or network pixels enter a family drawing.
        internal static Texture2D PaintFamily(ItemDefinition kind,SilverRun run,int reserve,int page)
        {
            if(!kind || !kind.HasModel || kind.ItemId!=run?.founder || !FamilySheet.Unlocked(run,page))return null;
            var stage=new GameObject("Naturalist's easel");
            stage.transform.position=Vector3.up*5300;
            var previous=RenderTexture.active;
            RenderTexture target=null;
            Texture2D paper=null;
            Camera lens=null;
            try
            {
                var model=kind.SpawnModel(stage.transform).transform;
                model.localScale=Vector3.one*FishSchool.ModelScale(.54f);
                model.localRotation=Quaternion.Euler(0,90,0);
                foreach(var c in model.GetComponentsInChildren<Collider>())c.enabled=false;
                CatchAppearance.Apply(model,run.markings);
                var block=new MaterialPropertyBlock();
                Bounds bounds=default;
                bool first=true;
                foreach(var r in model.GetComponentsInChildren<Renderer>())
                {
                    if(!r.enabled)continue;
                    r.gameObject.layer=31;
                    if(first){bounds=r.bounds;first=false;}else bounds.Encapsulate(r.bounds);
                    r.GetPropertyBlock(block);
                    block.SetVector("_Silver",new Vector4(2,run.skin,0,0));
                    block.SetVector("_NacreView",new Vector4(1,0,0,0));
                    r.SetPropertyBlock(block);
                }
                if(first || bounds.size.sqrMagnitude<.00001f)return null;
                lens=NewPart("Specimen lens",stage.transform,Vector3.zero).gameObject.AddComponent<Camera>();
                lens.enabled=false;
                lens.orthographic=true;
                lens.clearFlags=CameraClearFlags.SolidColor;
                lens.backgroundColor=Color.magenta;
                lens.allowHDR=false;lens.allowMSAA=false;lens.cullingMask=1<<31;
                lens.nearClipPlane=.01f;lens.farClipPlane=3;
                lens.transform.position=bounds.center+Vector3.back*1.5f;
                int w=FamilySheet.SourceW,h=FamilySheet.SourceH;
                target=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
                lens.targetTexture=target;
                lens.aspect=(float)w/h;
                lens.orthographicSize=Max(bounds.extents.y,bounds.extents.x/lens.aspect)*1.075f;
                lens.Render();
                RenderTexture.active=target;
                paper=new Texture2D(w,h,TextureFormat.RGBA32,false);
                paper.ReadPixels(new Rect(0,0,w,h),0,0,false);
                var pixels=new FamilySheet().Draw(paper.GetPixels32(),run,reserve,page);
                if(pixels==null)return null;
                var sheet=new Texture2D(FamilySheet.W,FamilySheet.H,TextureFormat.RGBA32,true)
                    {name="Ribbon family field drawing",wrapMode=TextureWrapMode.Clamp};
                sheet.SetPixels32(pixels);sheet.Apply(true,true);
                return sheet;
            }
            finally
            {
                if(lens)lens.targetTexture=null;
                RenderTexture.active=previous;
                if(target)RenderTexture.ReleaseTemporary(target);
                if(paper)Destroy(paper);
                stage.SetActive(false);Destroy(stage);
            }
        }
    }
}

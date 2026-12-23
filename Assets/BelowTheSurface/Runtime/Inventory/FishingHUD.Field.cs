using BelowTheSurface.Player;
using UnityEngine;
using UI=UnityEngine.UIElements;

namespace BelowTheSurface.Inventory
{
    public sealed partial class FishingHUD
    {
        readonly Sprite[] fieldIcons=new Sprite[8];
        UI.Button randomSuit;
        Transform stage,mannequin;
        RenderTexture portraitTarget;
        SuitCatalog.Suit shownSuit;

        void EndPreview()
        {
            if(stage) Destroy(stage.gameObject);
            if(portraitTarget) { portraitTarget.Release(); Destroy(portraitTarget); }
            stage=null;
            shownSuit=null;
        }

        void Turntable(SuitCatalog.Suit suit)
        {
            if(!stage)
            {
                stage=new GameObject("Outfitter").transform;
                stage.position=new Vector3(0,900,0);
                var cam=new GameObject("Suit portrait").AddComponent<Camera>();
                cam.transform.SetParent(stage,false);
                cam.transform.localPosition=new Vector3(0,.95f,-4);
                cam.clearFlags=CameraClearFlags.SolidColor;
                cam.backgroundColor=new Color(.045f,.115f,.16f);
                cam.nearClipPlane=.15f;
                cam.farClipPlane=7;
                cam.orthographic=true;
                cam.orthographicSize=1.17f;
                cam.cullingMask=1<<30;
                portraitTarget=new RenderTexture(508,402,24);
                cam.targetTexture=portraitTarget;
                var key=cam.gameObject.AddComponent<Light>();
                key.type=LightType.Point;
                key.range=7;
                key.intensity=5;
                key.cullingMask=1<<30;
            }
            if(shownSuit!=suit)
            {
                if(mannequin) Destroy(mannequin.gameObject);
                mannequin=motor.GetComponent<FirstPersonBodyVisuals>().PreviewRig(stage,suit);
                mannequin.localRotation=Quaternion.Euler(0,159,0);
                foreach(var t in mannequin.GetComponentsInChildren<Transform>(true)) t.gameObject.layer=30;
                shownSuit=suit;
            }
            Find<UI.Image>("portrait").image=portraitTarget;
        }

        void RefreshField()
        {
            ShowPage(8,"");
            note.text=$"Personal kit   ·   {profile.Kits}/2 medical slots    [H] Heal    Drag weapons to slots 1–3 in inventory";
            for(int i=0;i<listings.Length;i++)
            {
                int slot=page*listings.Length+i;
                if(slot>=8) break;
                if(!fieldIcons[slot])
                {
                    var tex=Resources.Load<Texture2D>("Abyss/Kit"+slot);
                    fieldIcons[slot]=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),Vector2.one*.5f);
                }
                int rank=profile.FieldRank(slot),max=FishingProfile.FieldMax(slot),price=profile.FieldPrice(slot);
                string gate=profile.FieldGate(slot);
                string detail=slot switch {
                    <4=>$"Restore {FishingProfile.Recovery[slot]} HP   ·   {rank} packed",
                    4 or 5=>rank==0?"Permanent   ·   No sharpening required":$"Edge {rank-1}/{max-1}"+(rank<max?"   ·   +10 damage":""),
                    6=>$"Launch   {FishingProfile.CastSpeed[rank]}×"+(rank<max?$"  →  {FishingProfile.CastSpeed[rank+1]}×":""),
                    _=>rank==0?"Manual  →  Automatic return 1×":$"Return   {FishingProfile.ReturnSpeed[rank]}×"+(rank<max?$"  →  {FishingProfile.ReturnSpeed[rank+1]}×":"")
                };
                listings[i].Set(fieldIcons[slot],FishingProfile.FieldNames[slot],gate??detail,
                    price==0?"Max":$"${price:N0}",gate!=null?"Locked":price==0?"Owned":slot<4 || rank==0?"Buy":"Upgrade",
                    gate==null && price>0 && profile.Balance>=price,rank,max);
            }
        }
    }
}

using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        int cabinetStyle=1,previewedStyle=-1;
        Transform curioTurntable;
        VisualElement settingBar;
        Button closeSetting;
        readonly Button[] cuts=new Button[3];
        readonly Transform[] jewels=new Transform[3];
        int detailStone=-1,lastStone=1;
        static readonly string[] Fields={"Left","Centre","Right"};
        void CloseSetting()
        {
            settingBar?.RemoveFromHierarchy();settingBar=null;closeSetting=null;
            for(int i=0;i<3;i++){cuts[i]=null;jewels[i]=null;}
            detailStone=-1;lastStone=1;curioTurntable=null;
        }
        void OpenSetting()
        {
            settingBar=new VisualElement{name="crossing-stations"};
            var panel=ledger.Q("observatory");
            var leave=ledger.Q<Button>("leave-pool");
            panel.Insert(panel.IndexOf(leave),settingBar);
            for(int j=0;j<3;j++)
            {
                int i=j;
                var btn=cuts[i]=new Button(()=>EditSetting(i)){name="recut-"+i};
                btn.AddToClassList("action");
                settingBar.Add(btn);
            }
            closeSetting=new Button(()=>EditSetting(3)){name="glass-detail"};
            closeSetting.AddToClassList("action");
            settingBar.Add(closeSetting);
            ShowSetting();
        }
        void ShowSetting()
        {
            for(int i=0;i<3;i++)cuts[i].text=Fields[i]+"   ·   "+PetrelCabinet.Names[3+PetrelCabinet.ColorAt(cabinetStyle,i)];
            closeSetting.text=detailStone>=0?"Whole mount":"See detail";
            bool close=detailStone>=0;
            if(close)curioTurntable.localRotation=Quaternion.identity;
            var point=close?new Vector3((detailStone-1)*.334f,.027f,-.086f):new Vector3(0,.207f,0);
            researchLens.transform.localPosition=point+Vector3.back*(close?.376f:1.49f);
            researchLens.transform.localRotation=Quaternion.identity;
            var h=OwnBerth.book.Cabinet;
            ledger.Q<Label>("inhabitant").text=PetrelCabinet.Patterns[cabinetStyle-1]+"   ·   "+h.Materials(cabinetStyle);
        }
        void EditSetting(int n)
        {
            var owner=OwnBerth;
            if(settingBar==null || observing!=5 || owner==null || !ledgerOpen || owner.dock!=observedPlot ||
                !CanStudy(owner,local.Body.position) || (uint)n>3)return;
            if(n==3)detailStone=detailStone>=0?-1:lastStone;
            else
            {
                int next=PetrelCabinet.Recut(cabinetStyle,n);
                var current=jewels[n];
                var replacement=CurioPiece(3+PetrelCabinet.ColorAt(next,n),current.parent,current.localPosition,.315f);
                current.gameObject.SetActive(false);Destroy(current.gameObject);
                jewels[n]=replacement;
                previewedStyle=cabinetStyle=next;
                lastStone=n;
                if(detailStone>=0)detailStone=n;
            }
            Player.DiveAudio.Play("Click",.119f);
            ShowSetting();
        }
        readonly Transform[] relics=new Transform[PetrelCabinet.Pieces];
        static Transform CurioPiece(int part,Transform root,Vector3 pos,float scale=1)
        {
            var obj=Haven("MarineCurio"+PetrelCabinet.Models[part],root,pos,scale);
            var block=new MaterialPropertyBlock();
            foreach(var piece in obj.GetComponentsInChildren<MeshRenderer>())
            {
                piece.GetPropertyBlock(block);
                block.SetVector("_Petrel",new Vector4(0,0,0,part<3?7:part+1));
                piece.SetPropertyBlock(block);
            }
            return obj;
        }
        static Transform BuildCabinet(Transform parent,PetrelCabinet cabinet,int style,bool preview,Transform[] settings=null)
        {
            var mount=NewPart("Lantern pike",parent,Vector3.zero);
            Haven(settings!=null?"MarineCurioBezel":"MarineCurioMount",mount,Vector3.zero);
            if(!preview)Haven("MarineCurioStands",mount,Vector3.zero);
            for(int i=0;i<3;i++)
            {
                if((cabinet.installed&(1<<i))!=0)CurioPiece(i,mount,Vector3.zero);
                if(style>0 && style<=PetrelCabinet.Patterns.Length)
                {
                    var gem=CurioPiece(3+PetrelCabinet.ColorAt(style,i),mount,new Vector3((i-1)*.334f,.027f,-.086f),.315f);
                    if(settings!=null)settings[i]=gem;
                }
            }
            return mount;
        }

        void CurioPreview(Berth owner,int single)
        {
            if(!ledgerOpen || !CanStudy(owner,local.Body.position) || owner.id!=MyBerth || single< -2)return;
            var h=owner.book.Cabinet;
            if(single>=0 && (single>=3 || (h.bones&(1<<single))==0))return;
            StopViewing();
            observedPlot=owner.dock;
            observing=5;
            researchRoom=NewPart("Bench inspection",transform,Vector3.up*3600);
            curioTurntable=NewPart("Turntable",researchRoom,Vector3.zero);
            if(single==-2)BuildCabinet(curioTurntable,h,h.pattern,true);
            else if(single==-1)
            {
                previewedStyle=cabinetStyle;
                BuildCabinet(curioTurntable,h,cabinetStyle,true,jewels);
            }
            else CurioPiece(single,curioTurntable,Vector3.up*.218f-PetrelCabinet.Pivot(single)*1.76f,1.76f);
            researchLens=NewPart("Survey lens",researchRoom,new Vector3(0,.207f,-1.49f)).gameObject.AddComponent<Camera>();
            researchLens.clearFlags=CameraClearFlags.SolidColor;
            researchLens.backgroundColor=new Color(.011f,.037f,.054f);
            researchLens.fieldOfView=25.8f;
            researchLens.farClipPlane=4;
            researchLens.allowMSAA=true;
            researchImage=new RenderTexture(1280,560,24);
            researchLens.targetTexture=researchImage;
            var lamp=NewPart("Case light",researchRoom,new Vector3(-.38f,.65f,-.62f)).gameObject.AddComponent<Light>();
            lamp.range=1.89f;lamp.intensity=1.19f;lamp.color=new Color(1,.83f,.66f);
            ledger.Q<Image>("basin").image=researchImage;
            ledger.Q("observatory").style.display=DisplayStyle.Flex;
            ledger.Q("house-shop").style.display=DisplayStyle.None;
            ledger.Q<Label>("inhabitant").text=single==-2?"My case   ·   Lantern pike    "+HarborLog.Bits(h.installed)+" / 3":
                single==-1?PetrelCabinet.Patterns[cabinetStyle-1]+"   ·   "+h.Materials(cabinetStyle):
                "Lantern pike    /    "+PetrelCabinet.Names[single];
            ledger.Q<Button>("leave-pool").text="Back to collection";
            if(single==-1)OpenSetting();
        }

        void PlaceCabinet(Island island,HarborLog h)
        {
            if(server || (h.Cabinet.installed==0 && h.Cabinet.pattern==0))return;
            var cabinet=BuildCabinet(island.props,h.Cabinet,h.Cabinet.pattern,false);
            var p=island.plan.Desk;
            p.y=island.plan.floor+1.903f;
            cabinet.localPosition=p+DeskRotation*Vector3.back*.347f;
            cabinet.localRotation=DeskRotation*Quaternion.Euler(0,180,0);
            cabinet.localScale=Vector3.one*1.11f;
        }

        void ShowFinds(TideVault v,bool near)
        {
            if(server || local==null || OwnBerth?.book==null)return;
            var h=OwnBerth.book.Cabinet;
            for(int i=0;i<relics.Length;i++)
            {
                bool show=near && h.Visible(v,i);
                Vector3 at=default;
                if(show)
                {
                    if((local.Body.position-v.survey.marks[i]).sqrMagnitude>144)show=false;
                    else at=PetrelCabinet.Spot(v.survey,i);
                }
                var root=relics[i];
                if(!root && show)
                {
                    root=relics[i]=NewPart(PetrelCabinet.Names[i],transform,Vector3.zero);
                    CurioPiece(i,root,-PetrelCabinet.Pivot(i));
                    root.rotation=Quaternion.Euler(i<3?58:79,43*i,8);
                }
                if(!root)continue;
                if(show)root.position=at;
                if(root.gameObject.activeSelf!=show)root.gameObject.SetActive(show);
            }
        }
        int CurioTarget(Diver d,TideVault v,PetrelCabinet h)
        {
            if(v?.survey?.marks?.Length!=6 || !Diving(d) || d.Profile.AtHarbor || d.Motor.Carried || d.Motor.Carrying ||
                d.Motor.Struggling || d.Motor.InGuardianAttack)return -1;
            var eye=d.Motor.View;
            float best=.985f;
            int slot=-1;
            for(int i=0;i<6;i++)
            {
                if((v.survey.marks[i]-eye.position).sqrMagnitude>13 || !h.Visible(v,i))continue;
                Vector3 pos=PetrelCabinet.Spot(v.survey,i);
                var delta=pos-eye.position;
                if(delta.sqrMagnitude>5.76f || !d.Profile.CanReach(pos))continue;
                float aim=Vector3.Dot(eye.forward,delta.normalized);
                if(aim<=best || school.Obstructed(eye,delta))continue;
                slot=i;best=aim;
            }
            return slot;
        }
        string FindPrompt(bool pressed)
        {
            var v=Wreck;
            if(OwnBerth?.book==null || v==null || (local.Body.position-v.origin).sqrMagnitude>900)return null;
            int i=CurioTarget(local,v,OwnBerth.book.Cabinet);
            if(i<0)return null;
            if(pressed)
            {
                var input=new CoopInput{type="curio",slot=i,revision=v.survey.pass};
                if(school.Replica)Send(input);
                else if(peers.TryGetValue(1,out var host))CollectCurio(1,host,input);
                local.Interaction.PlayDiveAction(false);
                Player.DiveAudio.Play("Click",.26f);
            }
            return $"[{local.Interaction.InteractKey}]   {PetrelCabinet.Names[i]}   ·   "+(i<3?"Fossil":"Sea glass");
        }
        void CollectCurio(int id,Peer peer,CoopInput input)
        {
            var v=Wreck;
            var d=peer.Diver;
            var h=d.Profile.Harbor.Cabinet;
            if(v?.survey==null || (uint)input.slot>=6 || input.revision!=v.survey.pass ||
                Time.unscaledTime<peer.NextDiveAction || CurioTarget(d,v,h)!=input.slot || !h.Recover(v,input.slot))return;
            peer.NextDiveAction=Time.unscaledTime+.28f;
            d.Profile.SaveHarbor();
            nextHarbor=0;
            Tell(id,PetrelCabinet.Names[input.slot]+"   /   Inspect at home in Uncharted Waters.",null);
        }
    }
}

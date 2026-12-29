using BelowTheSurface.Inventory;
using UnityEngine;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        static readonly string[] waters={"Tropical reef","Twilight","Volcanic","Abyssal"};
        void Garden(Transform parent,Vector3 centre,Vector3 volume,int habitat,bool side)
        {
            float length=side?volume.z:volume.x;
            int count=Mathf.Clamp(Mathf.FloorToInt(length/3),2,6);
            for(int i=0;i<count;i++)
            {
                var p=centre;
                p.y+=.035f-volume.y*.5f;
                // Break up the silhouette without moving growth into a swim lane.
                float phase=i*2.4f+habitat*.83f;
                float along=length*((i+.5f+.19f*Mathf.Sin(phase))/count-.5f);
                if(side) {p.z+=along;p.x-=Mathf.Sign(centre.x)*volume.x*.39f;}
                else {p.x+=along;p.z+=volume.z*.4f;}
                if(!side)p.z-=volume.z*(.045f+.043f*Mathf.Cos(phase));
                float size=Mathf.Min(volume.y*.31f,2.31f)*(.86f+.13f*Mathf.Cos(phase));
                var plant=Haven("MarineGarden"+habitat,parent,p,size);
                plant.localScale=Vector3.Scale(plant.localScale,new Vector3(1,1+.36f*Mathf.Sin(phase+1.2f),1));
                plant.Rotate(0,(side?90:0)+Mathf.Sin(phase)*35,0);
            }
        }
        static void PaintHabitat(Transform parent,int id)
        {
            var block=new MaterialPropertyBlock();
            foreach(var renderer in parent.GetComponentsInChildren<MeshRenderer>(true))
            {
                if(!renderer.sharedMaterial || renderer.sharedMaterial.shader.name!="BelowTheSurface/Saltglass" &&
                    !renderer.sharedMaterial.name.StartsWith("Saltglass"))continue;
                renderer.GetPropertyBlock(block);
                block.SetFloat("_Habitat",1+id);
                renderer.SetPropertyBlock(block);
            }
        }

        // The viewing port is built on demand and released when the desk closes.
        // One camera and one animated animal, even for six fully stocked Estates.
        Transform researchRoom;
        Camera researchLens;
        RenderTexture researchImage;
        Mesh curvedPane;
        LiveAnimal resident;
        readonly Transform[] pairModels=new Transform[2];
        string PoolID(MarineLog lab)
        {
            if(observing>=2)return observing-2<lab.Broods.Count?lab.Broods[observing-2].fry.fish.specimenId:null;
            return lab.sanctuary!=null && observing<lab.sanctuary.Count?lab.sanctuary[observing].fish.specimenId:null;
        }
        int observing=-1,observedPlot;
        string observedId;
        void StopViewing()
        {
            if(observing<0)return;
            if(observing==5)CloseSetting();
            if(observing==6)RestoreCase();
            if(observing==21)StoreMedals();
            if(observing==20){ClosePackBar();production?.Dispose();production=null;benchHelp?.RemoveFromHierarchy();benchHelp=null;}
            if(observing==19){sideView?.Dispose();sideView=null;benchHelp?.RemoveFromHierarchy();benchHelp=null;}
            if(observing==18){LeaveTable();benchHelp?.RemoveFromHierarchy();benchHelp=null;}
            if(observing==17){loftScene?.Dispose();loftScene=null;benchHelp?.RemoveFromHierarchy();benchHelp=null;}
            if(observing==16){rigView?.Dispose();rigView=null;benchHelp?.RemoveFromHierarchy();benchHelp=null;}
            if(observing==15){benchHelp?.RemoveFromHierarchy();benchHelp=null;}
            if(observing==14){tackleView?.Dispose();tackleView=null;benchHelp?.RemoveFromHierarchy();benchHelp=null;}
            if(observing==13){nacreView?.Dispose();nacreView=null;benchHelp?.RemoveFromHierarchy();benchHelp=null;}
            if(observing==12){weave=null;benchHelp?.RemoveFromHierarchy();benchHelp=null;}
            if(observing==11){tern=null;if(slipWater)Destroy(slipWater);benchHelp?.RemoveFromHierarchy();benchHelp=null;}
            if(observing==10)turnMeter=null;
            if(observing==9 && inspection){Destroy(inspection);inspection=null;}
            petPortrait=null;
            if(observing==7 && ledger!=null)ledger.Q<Label>("inhabitant").userData=null;
            observing=-1;
            if(ledger!=null)
            {
                ledger.Q("observatory").style.display=DisplayStyle.None;
                ledger.Q("house-shop").style.display=DisplayStyle.Flex;
                ledger.Q<Image>("basin").image=null;
                ledger.Q<Button>("leave-pool").text="Back to habitats";
            }
            resident?.Dispose();
            resident=null;
            if(researchLens){researchLens.enabled=false;researchLens.targetTexture=null;}
            if(researchRoom){researchRoom.gameObject.SetActive(false);Destroy(researchRoom.gameObject);}
            if(researchImage){researchImage.Release();Destroy(researchImage);}
            if(curvedPane)Destroy(curvedPane);
        }
        // At the crew's house a teammate can preview either the shared display
        // or the brood in their own save. Never resolve an unrelated player.
        bool CanViewPool(int plot)=>TryLodge(OwnBerth,out var lodge) &&
            (plot==lodge.id || plot==MyBerth && InLodge(lodge,local.Body.position));
        void InspectPool(int plot,int slot)
        {
            if(!ledgerOpen || !CanViewPool(plot) || !berths.TryGetValue(plot,out var owner))return;
            int tier=owner.book.Tier;
            if(tier<3 || slot<0 || slot%2>=tier-2 || slot>=4 ||
                slot>=2 && slot-2>=owner.book.Lab.Broods.Count)return;
            StopViewing();
            observedPlot=plot;
            observing=slot;
            var lab=owner.book.Lab;
            var entry=lab.sanctuary!=null && slot<lab.sanctuary.Count?lab.sanctuary[slot]:null;
            observedId=PoolID(lab);
            researchRoom=NewPart("Pressure gallery",transform,Vector3.up*3600);
            Haven("MarineSanctuary",researchRoom,Vector3.zero);
            Garden(researchRoom,new Vector3(0,3.71f,.8f),new Vector3(17,6.64f,6),lab.habitat,false);
            PaintHabitat(researchRoom,lab.habitat);
            // Glass has a shallow bow and closed returns. Normalized coordinates
            // retain the existing waterline, fresnel and bubble shader.
            var window=NewPart("Bowed glass",researchRoom,new Vector3(0,3.81f,0));
            window.localScale=new Vector3(18,6.83f,1);
            const int segments=48;
            var pos=new Vector3[2*(segments+1)];
            var tris=new int[segments*6];
            for(int j=0;j<=segments;j++)
            {
                float x=(float)j/segments-.5f;
                int v=j*2;
                pos[v]=new Vector3(x,-.5f,-.77f+5.2f*x*x);
                pos[v+1]=pos[v]+Vector3.up;
                if(j==segments)break;
                int k=j*6;
                tris[k]=v;tris[k+1]=v+1;tris[k+2]=v+2;
                tris[k+3]=v+1;tris[k+4]=v+3;tris[k+5]=v+2;
            }
            curvedPane=new Mesh{name="Panoramic panel",vertices=pos,triangles=tris};
            curvedPane.RecalculateNormals();
            window.gameObject.AddComponent<MeshFilter>().sharedMesh=curvedPane;
            if(!glass)glass=new Material(Resources.Load<Shader>("Haven/Glazing"));
            var surface=window.gameObject.AddComponent<MeshRenderer>();
            surface.sharedMaterial=glass;
            var pane=new MaterialPropertyBlock();
            pane.SetFloat("_ShowBubbles",1);surface.SetPropertyBlock(pane);
            researchLens=NewPart("Exhibit camera",researchRoom,new Vector3(0,3.77f,-11)).gameObject.AddComponent<Camera>();
            researchLens.clearFlags=CameraClearFlags.SolidColor;
            researchLens.backgroundColor=new Color(.014f,.059f,.084f);
            researchLens.fieldOfView=39.7f;
            researchLens.farClipPlane=26;
            researchImage=new RenderTexture(1280,560,24);
            researchLens.targetTexture=researchImage;
            ledger.Q<Image>("basin").image=researchImage;
            ledger.Q("observatory").style.display=DisplayStyle.Flex;
            ledger.Q("house-shop").style.display=DisplayStyle.None;
            ledger.Q<Label>("inhabitant").text=$"Sanctuary {slot+1}    ·    "+(entry==null?"Ready for a predator":entry.species+$"    {entry.fish.length:0.0} m");
            if(slot>=2)
            {
                var brood=lab.Broods[slot-2];
                var kind=Resolve(brood.fry.species);
                ledger.Q<Label>("inhabitant").text=$"Nursery {slot-1}    ·    {kind?.DisplayName}";
                for(int j=0;j<2;j++)
                {
                    var parent=owner.book.tank.Find(x=>x.fish.exhibitId==(j==0?brood.first:brood.second));
                    if(!kind || parent==null)continue;
                    var fish=pairModels[j]=kind.SpawnModel(researchRoom).transform;
                    fish.localScale=Vector3.one*Ocean.FishSchool.ModelScale(Mathf.Clamp(parent.fish.length*2.7f,1.15f,2.6f));
                    Ocean.CatchAppearance.Apply(fish,parent.fish.Appearance);
                }
            }
            AnimatePool();
        }
        void AnimatePool()
        {
            if(observing==21){MedalsTick();return;}
            if(observing==20){EditionStep();return;}
            if(observing==19){SideTick();return;}
            if(observing==18){TableTick();return;}
            if(observing==17){LoftTick();return;}
            if(observing==16){CraneTick();return;}
            if(observing==15){WatchTraining();return;}
            if(observing==14){CastStep();return;}
            if(observing==13){StudyFish();return;}
            if(observing==12){RollNet();return;}
            if(observing==11){RunBench();return;}
            if(observing==10){ShowStarling();return;}
            if(observing<0 || observing==9)return;
            if(!ledgerOpen || (observing<4?!CanViewPool(observedPlot):OwnBerth?.dock!=observedPlot) ||
                !berths.TryGetValue(observedPlot,out var owner))
            {StopViewing();return;}
            if(observing==7){FollowDrifter(OwnBerth);return;}
            if(observing==6){GalleryTick(owner);return;}
            if(observing==8){WatchFitting(owner);return;}
            if(observing==5)
            {
                if(settingBar!=null && !CanStudy(OwnBerth,local.Body.position)){StopViewing();FillLedger();return;}
                if(curioTurntable)curioTurntable.localRotation=Quaternion.Euler(0,settingBar!=null && detailStone>=0?0:Mathf.Sin(Time.unscaledTime*.83f)*38,0);
                return;
            }
            if(PoolID(owner.book.Lab)!=observedId){StopViewing();FillLedger();return;}
            if(observing>=2)
            {
                for(int j=0;j<2;j++)
                {
                    var fish=pairModels[j];
                    if(!fish)continue;
                    float phase=Time.time*.38f+j*Mathf.PI;
                    fish.localPosition=new Vector3(3.48f*Mathf.Sin(phase),3.21f+j+.24f*Mathf.Cos(phase*2),3+1.46f*Mathf.Cos(phase));
                    fish.localRotation=Quaternion.LookRotation(new Vector3(3.48f*Mathf.Cos(phase),-.48f*Mathf.Sin(phase*2),-1.46f*Mathf.Sin(phase)));
                    if(fish.Find("Tail") is Transform tail)tail.localRotation=Quaternion.Euler(0,20*Mathf.Sin(phase*12),0);
                }
                return;
            }
            var residents=owner.book.Lab.sanctuary;
            var entry=residents!=null && observing<residents.Count?residents[observing]:null;
            if(entry?.fish.specimenId!=observedId){InspectPool(observedPlot,observing);return;}
            if(entry==null)return;
            float t=Time.time*(entry.aquarium==2?.4f:.26f);
            Vector3 point=new(4.4f*Mathf.Sin(t),3.68f+.45f*Mathf.Sin(2*t),3+1.33f*Mathf.Cos(t));
            Vector3 direction=new(4.4f*Mathf.Cos(t),.9f*Mathf.Cos(2*t),-1.33f*Mathf.Sin(t));
            resident??=new LiveAnimal();
            resident.Pose(entry.aquarium,researchRoom,researchRoom.TransformPoint(point),Quaternion.LookRotation(direction),1,false);
        }
    }
}

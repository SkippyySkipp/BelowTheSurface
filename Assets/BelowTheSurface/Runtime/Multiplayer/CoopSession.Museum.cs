using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        static readonly string[] Insignia={"ServiceRose","ServiceGrapnel","ServicePearl"};
        int viewedSociety;
        Transform rankBoard;
        VisualElement societyTabs;
        readonly Button[] tabsSociety=new Button[3];
        static Transform AssembleRanks(Transform parent,FieldService record,bool display)
        {
            var stand=NewPart("Society honors",parent,Vector3.zero);
            FoundryPart("LinnetBoard",stand,Vector3.zero);
            for(int guild=0;guild<3;guild++)
            {
                float x=(guild-1)*.435f;
                int rank=record.Rank(guild);
                if(!display || rank>0)
                {
                    var enamel=FoundryPart(Insignia[guild],stand,new Vector3(x,.017f,-.086f));
                    enamel.localScale=Vector3.one*.521f;
                }
                for(int k=0;k<rank;k++)
                    FoundryPart("LinnetPip",stand,new Vector3(x+(k-1)*.072f,-.198f,-.062f));
            }
            return stand;
        }
        void StoreMedals()
        {
            rankBoard=null;
            societyTabs?.RemoveFromHierarchy();societyTabs=null;
            System.Array.Clear(tabsSociety,0,3);
            benchHelp?.RemoveFromHierarchy();benchHelp=null;
        }
        void SeeMedals(int club)
        {
            if(!ledgerOpen || Race || OwnBerth?.book==null || (uint)club>=3)return;
            OpenStudy(21,"Societies","Back to societies",new Color(.017f,.064f,.081f));
            rankBoard=AssembleRanks(researchRoom,OwnBerth.book.Service,false);
            var spot=NewPart("Lid light",researchRoom,new Vector3(-.471f,.776f,-.79f)).gameObject.AddComponent<Light>();
            spot.color=new Color(1,.849f,.62f);spot.intensity=1.69f;spot.range=2.05f;
            var edge=NewPart("Rim light",researchRoom,new Vector3(.92f,.35f,-.574f)).gameObject.AddComponent<Light>();
            edge.color=new Color(.272f,.783f,.958f);edge.intensity=.71f;edge.range=1.512f;
            societyTabs=new VisualElement{name="emblems"};
            var panel=benchHelp.parent;
            panel.Insert(panel.IndexOf(benchHelp),societyTabs);
            societyTabs.style.flexDirection=FlexDirection.Row;
            societyTabs.style.justifyContent=Justify.Center;
            for(int i=0;i<3;i++)
            {
                int pick=i;
                var tab=tabsSociety[i]=new Button(()=>SelectSeal(pick)){text=FieldService.Clubs[i]};
                tab.AddToClassList("action");societyTabs.Add(tab);
            }
            SelectSeal(club);
            MedalsTick();
        }
        void SelectSeal(int club)
        {
            if(observing!=21 || (uint)club>=3 || OwnBerth?.book==null)return;
            var record=OwnBerth.book.Service;
            viewedSociety=club;
            for(int j=0;j<3;j++)tabsSociety[j].EnableInClassList("gold",j==club);
            int rank=record.Rank(club),count=record.Count(club);
            string next=rank>=3?"Highest rank":count+" / "+FieldService.Marks[rank]+" for "+FieldService.Titles[rank+1];
            string prefix=FieldService.Clubs[club]+"   ·   "+FieldService.Titles[rank];
            ledger.Q<Label>("inhabitant").text=prefix+"   ·   "+next;
            benchHelp.text=FieldService.Stations[club]+"   ·   "+FieldService.Tasks[club];
        }
        void MedalsTick()
        {
            if(!ledgerOpen || Race || !rankBoard || !researchLens || OwnBerth?.dock!=observedPlot){CloseStudy();return;}
            float aim=(viewedSociety-1)*.435f;
            float t=Time.unscaledTime;
            float turn=-aim*9+.99f*Mathf.Sin(1.259f*t);
            rankBoard.localRotation=Quaternion.Euler(.72f*Mathf.Cos(t*1.082f),turn,0);
            researchLens.transform.localPosition=new Vector3(aim*.384f,.073f,-1.214f);
            researchLens.transform.LookAt(researchRoom.TransformPoint(Vector3.right*(aim*.103f)));
        }

        int proposedCase=1,examinedCase,examinedRevision=-1,examinedContents;
        string examinedCatch;
        Transform obscuredCase,viewedCase;
        int viewedContents,viewedSlot;
        Light[] concealedLights;
        Renderer[] concealedParts;
        Canvas[] concealedLabels;
        VisualElement caseTabs;
        readonly Button[] detailButtons=new Button[7];

        // A diver can finish an inlay, earn a medal or upgrade the
        // house without moving the case. Preview the actual collection again.
        static int CaseVersion(HarborLog h)=>System.HashCode.Combine(h.Tier,h.museum,h.museumRevision,
            h.Cabinet.DisplayKey,h.showFish,h.Service.Honors,h.Lab.honor,
            System.HashCode.Combine(HasCup(h),h.returnPlan,h.petrelChart));
        bool ReviewedMuseum(HarborLog h)=>examinedCase==proposedCase && examinedRevision==h.museumRevision &&
            examinedCatch==h.showFish && examinedContents==CaseVersion(h);

        static Vector3 CaseAnchor(HousePlan plan,int position)
        {
            var stand=BookStand(plan);
            if(position==2)
            {
                // Clear the back of the lodge settee. On larger floors give
                // the centre aisle more space as the panorama gets wider.
                float x=Mathf.Clamp(plan.tanks[0].Size.x*.306f,3.32f,4.75f);
                return new Vector3(-x,plan.floor,plan.tier==1?2.225f:stand.z-1.37f);
            }
            return plan.tier==1?new Vector3(-2.413f,plan.floor,2.876f):
                new Vector3(-Mathf.Min(stand.x,3.16f),plan.floor,stand.z-.1f);
        }
        static Quaternion CaseFacing(int layout)=>layout==2?Quaternion.Euler(0,-16,0):Quaternion.identity;
        static bool PikeOnDesk(HarborLog h)=>h.museum==0 && h.Cabinet.DisplayKey!=0;
        static Vector3 DeskHonor(HarborLog h)
        {
            // The brass uprights occupy the rear rail. The front corner
            // has 23 cm of clear wood between the miniature and the edge.
            if(PikeOnDesk(h))return new Vector3(-.703f,.943f,.33f);
            return h.Tier==1?new Vector3(-.48f,.95f,-.369f):new Vector3(0,1.8f,-.369f);
        }
        static bool HasCup(HarborLog h)=>h.openings>0 || h.cups>0 || h.events!=0;
        static bool HasAward(HarborLog h)=>h.Lab.honor is >=1 and <=3;
        static bool HasInlay(PetrelCabinet cabinet)=>cabinet.pattern>0 && cabinet.pattern<=PetrelCabinet.Patterns.Length;
        static bool HasContents(HarborLog h)=>h.petrelChart || h.returnPlan || h.Cabinet.installed!=0 ||
            h.Cabinet.pattern!=0 || h.Service.Honors!=0 || HasCup(h) || HasAward(h) || !string.IsNullOrEmpty(h.showFish);

        string ArrangeMuseum(int id,Diver d,Berth b,CoopInput input)
        {
            var h=b.book;
            int layout=input.specimen;
            if(Race || b.id!=id || b.dock!=id || !InsideHome(b,d.Body.position) || h!=d.Profile.Harbor ||
                input.revision!=h.museumRevision)return "Only the owner can change this display at home.";
            if(input.slot==55)
            {
                string name=input.identity;
                if(!string.IsNullOrEmpty(name))
                {
                    if(name.Length>108 || Resolve(name) is not {IsFish:true,HasModel:true})return "Unknown journal specimen.";
                    bool allowed=false;
                    foreach(var mark in d.Profile.Journal)
                        if(mark.speciesId==name && mark.caught>0 && mark.longest>0){allowed=true;break;}
                    if(!allowed)return "Catch this species before displaying a copy.";
                }
                h.showFish=name;
            }
            else
            {
                if((uint)layout>2 || layout==h.museum)return "Review the position first.";
                if(layout>0)
                {
                    if(!HasContents(h))return "Choose a journal entry or recover an exhibit.";
                    var foot=CaseAnchor(h.Plan,layout);
                    foreach(var actor in peers.Values)
                    {
                        if(actor.Diver==null || !actor.Diver.Motor)continue;
                        var delta=Quaternion.Inverse(CaseFacing(layout))*(b.Local(actor.Diver.Body.position)-foot);
                        if(Mathf.Abs(delta.x)<1.65f && Mathf.Abs(delta.z)<.89f && delta.y> -1.7f && delta.y<1.91f)
                            return "Someone is standing here. Clear the space first.";
                    }
                }
                h.museum=layout;
            }
            h.museumRevision++;
            d.Profile.SaveHarbor();
            return input.slot==55?"Journal display updated.":layout==0?"Case packed. Your collection is safe.":"Museum placed near your first tank.";
        }

        static string TrophyText(HarborLog h)=>HasCup(h)?"Voyage cup":HasAward(h)?
            new[]{"","Pearl of mercy","Hunter’s tooth","Navigator’s star"}[h.Lab.honor]:"Honors";
        string MuseumLabel(HarborLog h,int slot)
        {
            if(slot==3)return "Society medals";
            if(slot==0)return Resolve(h.showFish??"") is ItemDefinition species?species.DisplayName:
                h.returnPlan || h.petrelChart?"Petrel helm":"Journal";
            if(slot==1)return h.Cabinet.installed!=0?"Lantern pike":h.Cabinet.pattern!=0?"Sea glass":"Fossils";
            return TrophyText(h);
        }
        string MuseumDescription(HarborLog h,int slot)
        {
            if(slot==3)return "Display copies   ·   Earned ranks";
            if(slot==0)return !string.IsNullOrEmpty(h.showFish)?"Journal replica   ·   No live fish removed":
                h.returnPlan || h.petrelChart?"Scale replica   ·   Wheel from the Petrel safe":"Reserved for a discovery or journal replica";
            if(slot==1)return h.Cabinet.installed==0 && h.Cabinet.pattern==0?"Find the fossils on the Petrel shelf":
                $"Originals   ·   {HarborLog.Bits(h.Cabinet.installed)} / 3 bones   ·   "+h.Cabinet.DisplayName;
            return HasAward(h) || HasCup(h)?"Display copy   ·   Original in your home":"Win a cup or display a marine honor";
        }

        Transform MuseumAt(Transform parent,HarborLog h,int layout,bool preview)
        {
            var group=NewPart("Personal museum",parent,CaseAnchor(h.Plan,layout));
            group.localRotation=CaseFacing(layout);
            if(!preview)Block(group,new Vector3(0,.87f,0),new Vector3(2.36f,1.74f,.802f));
            if(server)return group;
            var alloy=new MaterialPropertyBlock();
            void Patina(Transform article)
            {
                foreach(var renderer in article.GetComponentsInChildren<MeshRenderer>())
                {
                    renderer.GetPropertyBlock(alloy);
                    alloy.SetVector("_Petrel",new Vector4(0,0,0,3));
                    renderer.SetPropertyBlock(alloy);
                }
            }
            Patina(Haven("MarineCurioVitrine",group,Vector3.zero));
            if(h.Service.Honors!=0)
            {
                var record=AssembleRanks(group,h.Service,true);
                record.localPosition=new Vector3(0,.508f,-.196f);
                record.localScale=Vector3.one*.904f;
            }
            if(!glass)glass=new Material(Resources.Load<Shader>("Haven/Glazing"));
            var pane=Haven("MarineCurioPane",group,Vector3.zero);
            var coating=new MaterialPropertyBlock();
            coating.SetFloat("_DryGlass",1);
            foreach(var r in pane.GetComponentsInChildren<MeshRenderer>()){r.sharedMaterial=glass;r.SetPropertyBlock(coating);}
            if(h.Cabinet.installed!=0 || h.Cabinet.pattern!=0)
            {
                var display=BuildCabinet(group,h.Cabinet,h.Cabinet.pattern,true);
                display.localPosition=Vector3.up*1.101f;
                display.localScale=Vector3.one*.98f;
            }
            Vector3 left=new(-.819f,1.281f,0),right=new(.819f,1.281f,0);
            var fish=string.IsNullOrEmpty(h.showFish)?null:Resolve(h.showFish);
            if(fish && fish.HasModel && fish.IsFish)
            {
                var cast=fish.SpawnModel(group).transform;
                foreach(var c in cast.GetComponentsInChildren<Collider>())c.enabled=false;
                cast.localPosition=left+Vector3.up*.123f;
                // A brass spindle runs up to the replica's centre of mass.
                Patina(Haven("MarineCurioSpindle",group,left));
                cast.localScale=Vector3.one*FishSchool.ModelScale(.356f);
                cast.localRotation=Quaternion.Euler(0,80,0);
            }
            else if(h.returnPlan || h.petrelChart)Patina(Haven("MarineVaultWheel",group,left+Vector3.up*.121f,.355f));
            if(HasCup(h))Haven("Cup",group,right,.318f);
            else if(HasAward(h))Haven("MarineHonor"+(h.Lab.honor-1),group,right,.74f);
            for(int i=0;i<3;i++)
            {
                var label=HomeMarker(group,MuseumLabel(h,i));
                label.localScale=Vector3.one*(i==1?.00158f:.00099f);
                label.localRotation=Quaternion.identity;
                label.localPosition=new Vector3((i-1)*.817f,.914f,-.441f);
                var text=label.GetComponentInChildren<UnityEngine.UI.Text>();
                text.rectTransform.anchoredPosition3D=Vector3.zero;
                text.rectTransform.localRotation=Quaternion.identity;
                text.rectTransform.localScale=Vector3.one;
                text.color=new Color(1,.901f,.663f,1);
                text.resizeTextForBestFit=true;text.resizeTextMinSize=14;text.resizeTextMaxSize=35;
            }
            Canvas.ForceUpdateCanvases();
            var spot=NewPart("Cabinet lamp",group,new Vector3(0,1.612f,-.21f)).gameObject.AddComponent<Light>();
            spot.range=1.52f;spot.intensity=1.13f;spot.color=new Color(1,.8f,.61f);
            return group;
        }

        string MuseumFocus(Transform eye)
        {
            if(!ViewingHarbor || !eye || local==null)return null;
            foreach(var pair in homesArt)
            {
                var holder=pair.Value.museum;
                if(!holder || !holder.gameObject.activeInHierarchy || OwnBerth?.dock!=pair.Key ||
                    !berths.TryGetValue(pair.Key,out var b) || !InsideHome(b,local.Body.position))continue;
                var ray=holder.InverseTransformDirection(eye.forward);
                var origin=holder.InverseTransformPoint(eye.position);
                if(origin.z>-.29f || ray.z<.18f)continue;
                float distance=(-.299f-origin.z)/ray.z;
                if(distance<0 || distance>3.7f)continue;
                if(Physics.Raycast(eye.position,eye.forward,Mathf.Max(0,distance-.44f/ray.z),
                    Player.BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore))continue;
                var aim=origin+ray*distance;
                if(Mathf.Abs(aim.x)>1.19f || aim.y<.228f || aim.y>1.81f)continue;
                if(aim.y<.794f)
                {
                    if(Mathf.Abs(aim.x)>.62f || b.book.Service.Honors==0)continue;
                    return MedalCard(b.book,aim.x<-.202f?0:aim.x>.202f?2:1);
                }
                int slot=aim.x<-.587f?0:aim.x>.587f?2:1;
                var inlay=b.book.Cabinet;
                if(slot==1 && HasInlay(inlay))
                {
                    var at=origin+ray*((-.084f-origin.z)/ray.z);
                    int stone=Mathf.RoundToInt(at.x/.327f);
                    if(Mathf.Abs(stone)<=1 && Mathf.Abs(at.x-.327f*stone)<.074f && Mathf.Abs(at.y-1.127f)<.07f)
                        return StoneCard(inlay,stone+1);
                }
                return MuseumLabel(b.book,slot)+"   /   "+MuseumDescription(b.book,slot);
            }
            return null;
        }
        static string StoneCard(PetrelCabinet h,int slot)=>h.DisplayName+"   ·   "+
            PetrelCabinet.Names[3+PetrelCabinet.ColorAt(h.pattern,slot)]+"   /   Original glass";
        static string MedalCard(HarborLog h,int club)
        {
            int rank=h.Service.Rank(club);
            return FieldService.Clubs[club]+"   /   "+
                (rank==0?"Empty setting":FieldService.Titles[rank]+"   ·   Display copy");
        }
        void ViewMuseum(Berth target,int layout,int item)
        {
            if(!ledgerOpen || Race || layout is <1 or >2 || item is < -1 or >3 || target?.book==null ||
                OwnBerth?.dock!=target.id || !homesArt.TryGetValue(target.id,out var island) ||
                !InsideHome(target,local.Body.position) || island.plan.tier!=target.book.Tier)return;
            if(item<0 ? target.id!=MyBerth || !HasContents(target.book) :
                target.book.museum!=layout || item==3 && target.book.Service.Honors==0)return;
            StopViewing();
            var h=target.book;
            observedPlot=target.id;
            observing=6;
            viewedSlot=item;viewedContents=CaseVersion(h);
            researchRoom=NewPart("Gallery camera",island.root,Vector3.zero);
            Transform frame=island.museum;
            if(item<0)
            {
                obscuredCase=frame;
                if(frame)
                {
                    // The live collision stays where it was. Only this viewer
                    // swaps the visual, including the lamp and the nameplates.
                    concealedParts=System.Array.FindAll(frame.GetComponentsInChildren<Renderer>(),r=>r.enabled);
                    concealedLabels=System.Array.FindAll(frame.GetComponentsInChildren<Canvas>(),r=>r.enabled);
                    concealedLights=System.Array.FindAll(frame.GetComponentsInChildren<Light>(),r=>r.enabled);
                    foreach(var r in concealedParts)r.enabled=false;
                    foreach(var sign in concealedLabels)sign.enabled=false;
                    foreach(var lamp in concealedLights)lamp.enabled=false;
                }
                frame=MuseumAt(researchRoom,h,layout,true);
                examinedCase=layout;
                examinedRevision=h.museumRevision;
                examinedCatch=h.showFish;
                examinedContents=viewedContents;
            }
            if(!frame){StopViewing();return;}
            viewedCase=frame;
            researchLens=NewPart("Cabinet view",researchRoom,Vector3.zero).gameObject.AddComponent<Camera>();
            researchLens.cullingMask=Player.BoatTestPlayer.EnvironmentMask;
            researchLens.nearClipPlane=.045f;researchLens.farClipPlane=19;
            researchImage=new RenderTexture(1280,560,24);
            researchLens.targetTexture=researchImage;
            ledger.Q<Image>("basin").image=researchImage;
            ledger.Q("observatory").style.display=DisplayStyle.Flex;
            ledger.Q("house-shop").style.display=DisplayStyle.None;
            ledger.Q<Button>("leave-pool").text="Back to museum";
            if(item==1 && h.Cabinet.DisplayKey!=0 || item==3)
            {
                var panel=ledger.Q("observatory");
                caseTabs=new VisualElement{name="crossing-stations"};
                panel.Insert(panel.IndexOf(ledger.Q<Button>("leave-pool")),caseTabs);
                void Tab(int index,string title)
                {
                    var button=detailButtons[index]=new Button(()=>CaseDetail(index)){text=title,name="gallery-"+index};
                    button.AddToClassList("action");
                    caseTabs.Add(button);
                }
                Tab(0,item==1?"Whole mount":"All medals");
                for(int i=0;i<3;i++)
                {
                    if(item==3)Tab(i+1,FieldService.Clubs[i]);
                    else if((h.Cabinet.installed&(1<<i))!=0)Tab(i+1,PetrelCabinet.Names[i]);
                }
                if(item==1 && HasInlay(h.Cabinet))
                    for(int i=0;i<3;i++)Tab(i+4,Fields[i]+" glass");
            }
            CaseDetail(0);
        }
        void GalleryTick(Berth owner)
        {
            if(!viewedCase || !viewedCase.gameObject.activeInHierarchy || !researchRoom || owner?.book==null ||
                !InsideHome(owner,local.Body.position) || CaseVersion(owner.book)!=viewedContents ||
                !homesArt.TryGetValue(owner.id,out var island) || island.root!=researchRoom.parent ||
                island.museum!=(viewedSlot<0?obscuredCase:viewedCase))
                CloseStudy();
        }
        void CaseDetail(int index)
        {
            if(observing!=6 || !ledgerOpen || !viewedCase || !researchLens || OwnBerth?.dock!=observedPlot ||
                !berths.TryGetValue(observedPlot,out var owner) || (uint)index>=detailButtons.Length ||
                index>0 && detailButtons[index]==null)return;
            GalleryTick(owner);
            if(observing!=6)return;
            int item=viewedSlot;
            var h=owner.book;
            string caption=item<0?"Placement preview   ·   "+(examinedCase==1?"Tank side":"Reading aisle"):
                MuseumLabel(h,item)+"    /    "+MuseumDescription(h,item);
            var focus=new Vector3((item-1)*.817f,1.408f,0);
            var offset=new Vector3(0,.002f,-1.13f);
            float lens=21;
            if(item<0)
            {
                focus=Vector3.up*.924f;
                offset=new Vector3(.45f,.596f,-2.79f);
                lens=42;
            }
            else if(item==1)
            {
                focus=Vector3.up*1.29f;
                offset=new Vector3(0,.12f,-1.41f);
                lens=25;
                if(index is >=1 and <=3)
                {
                    // These meshes share the mount's origin. Use the same
                    // measured pivots as the fossil inspection at the desk.
                    focus=Vector3.up*1.101f+PetrelCabinet.Pivot(index-1)*.98f;
                    offset=new Vector3(index==1?-.125f:.092f,.061f,-.896f);
                    lens=index==1?17:28;
                    caption="Lantern pike   ·   "+PetrelCabinet.Names[index-1]+"   /   Original fossil";
                }
                else if(index>=4)
                {
                    focus=new Vector3((index-5)*.32732f,1.12746f,-.08428f);
                    offset=new Vector3(.029f,.017f,-.68f);
                    lens=13;
                    caption=StoneCard(h.Cabinet,index-4);
                }
            }
            else if(item==3)
            {
                focus=new Vector3(index==0?0:(index-2)*.393f,.508f,-.266f);
                offset=new Vector3(0,.04f,-1.22f);
                lens=index==0?31:23;
                if(index>0)caption=MedalCard(h,index-1);
            }
            for(int i=0;i<detailButtons.Length;i++)detailButtons[i]?.EnableInClassList("gold",index==i);
            researchLens.transform.position=viewedCase.TransformPoint(focus+offset);
            researchLens.transform.LookAt(viewedCase.TransformPoint(focus));
            researchLens.fieldOfView=lens;
            ledger.Q<Label>("inhabitant").text=caption;
        }
        void RestoreCase()
        {
            if(concealedParts!=null)foreach(var r in concealedParts)if(r)r.enabled=true;
            if(concealedLabels!=null)foreach(var sign in concealedLabels)if(sign)sign.enabled=true;
            if(concealedLights!=null)foreach(var lamp in concealedLights)if(lamp)lamp.enabled=true;
            concealedParts=null;concealedLights=null;concealedLabels=null;
            obscuredCase=viewedCase=null;
            caseTabs?.RemoveFromHierarchy();caseTabs=null;
            System.Array.Clear(detailButtons,0,detailButtons.Length);
        }
    }
}

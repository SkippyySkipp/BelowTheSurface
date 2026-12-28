#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.UIElements;

// HousingCheck.Run -vault -exhibitStudy in a disposable, graphics-enabled copy.
public partial class HousingCheck
{
    IEnumerator ExhibitStudy()
    {
        if(Application.companyName!="UnchartedIsolatedQA" || DiveDisplay.SaveSlot>=-999999)
            throw new InvalidOperationException("Isolated exhibit fixture only");
        p.GuideRequest(FishingProfile.Lesson.Skip);
        p.SetAdminBalance(180000);
        Move(new Vector3(0,book.Plan.floor,-3));
        var homes=(IDictionary)Get(session,"homesArt");
        Transform Case()=>(Transform)Get(homes[1],"museum");
        void Order(int slot,int choice,int revision,string identity=null)
        {
            Set(m,"orderAt",0f);
            Call(session,"HarborOrder",1,peer,new CoopInput
                {slot=slot,specimen=choice,revision=revision,identity=identity});
        }
        void OpenGallery()
        {
            Call(session,"OpenChapter",0,0);
            Set(session,"listingGroup",2);
            Call(session,"FillLedger");
        }
        var cab=book.Cabinet;
        var site=new TideVault{seed=723,survey=new PetrelSurvey{marks=new Vector3[PetrelCabinet.Pieces]}};
        for(int n=0;n<site.survey.marks.Length;n++)site.survey.marks[n]=Vector3.right*(n*9);
        foreach(int part in new[]{2,0,1})
        {
            Check(cab.Recover(site,part) && !cab.Recover(site,part),"single original from shelf "+part);
            Order(47,part,cab.revision);
            int mounted=cab.revision;
            Order(47,part,mounted);
            Check(cab.revision==mounted && (cab.installed&(1<<part))!=0,"snap once "+part);
        }
        for(int day=0;day<3;day++)
        {
            site.survey.pass=day;
            for(int colour=3;colour<6;colour++)
                Check(cab.Recover(site,colour) && !cab.Recover(site,colour),"glass claim "+day+"/"+colour);
        }
        book.petrelChart=true;
        book.Service.survey=4;book.Service.salvage=9;book.Service.care=1;
        book.Lab.honor=2;
        OpenGallery();
        var pane=(VisualElement)Get(session,"ledger");
        BeginUI(FindObjectsByType<UIDocument>().First(x=>x.rootVisualElement==pane ||
            x.rootVisualElement.Contains(pane)).rootVisualElement);
        var stock=JsonUtility.ToJson(cab);
        Set(session,"cabinetStyle",1);
        Call(session,"CurioPreview",b,-1);
        Call(session,"EditSetting",0);
        Call(session,"EditSetting",1);
        int design=(int)Get(session,"previewedStyle");
        Check(design==PetrelCabinet.Recut(PetrelCabinet.Recut(1,0),1) && stock==JsonUtility.ToJson(cab),
            "preview changes the design without spending anything");
        Call(session,"StopViewing");Call(session,"CloseLedger");
        Order(48,design,cab.revision);
        Check(cab.pattern==design && cab.installed==7 && cab.Available(0)+cab.Available(1)+cab.Available(2)==6,
            "three originals fitted, six spare stones");
        Order(55,0,book.museumRevision,species[0].ItemId);
        Check(string.IsNullOrEmpty(book.showFish),"no unearned cast");
        ((IList<FishingProfile.Discovery>)p.Journal).Add(new FishingProfile.Discovery
            {speciesId=species[0].ItemId,longest=.59f,caught=1});
        int stoneKey=cab.DisplayKey;
        var before=JsonUtility.ToJson(cab);
        // Load the former two side banks, then take this very collection
        // through all three upgrades and both display layouts.
        book.decor|=1<<3;
        for(int j=0;j<18;j++)
        {
            var specimen=Catch(j);
            specimen.exhibitId=771+j;
            specimen.Identify();
            book.tank.Add(new Exhibit(species[j%6].ItemId,specimen){aquarium=j/6+1,replica=j==7});
        }
        var saved=book.tank.Select(e=>JsonUtility.ToJson(e.fish)).ToArray();
        book.Arrange();
        b.tankRevision++;
        p.SetOptics(1,1,1,false);
        for(int tier=1;tier<=4;tier++)
        {
            if(tier>1)
            {
                Move(new Vector3(0,book.Plan.floor,-3));
                Act(16,tier);
                if(book.Tier!=tier)throw new InvalidOperationException("Upgrade failed "+tier);
                Check(book.museum==2 && Case() && cab.DisplayKey==stoneKey,"full case survives upgrade "+tier);
                Move(new Vector3(0,book.Plan.floor,-3));
                Order(54,0,book.museumRevision);
            }
            book.cups=tier%2==0?1:0;
            Order(55,0,book.museumRevision,tier<3?null:species[0].ItemId);
            Call(session,"BuildHome",b);
            yield return null;
            var props=(Transform)Get(homes[1],"props");
            Check(!Case() && props.Find("Lantern pike") && cab.DisplayKey==stoneKey,
                "packed originals return to the desk "+tier);
            var desk=book.Plan.Desk;
            Frame("PackedPike",desk+new Vector3(1.45f,.76f,1.57f),desk+Vector3.up*.54f,48);
            var wardrobe=Get(homes[1],"wardrobe");
            var rack=(Transform)Get(wardrobe,"root");
            var handle=rack.TransformPoint(new Vector3(.122f,1.057f,-.512f));
            var approachRack=CoopSession.LockerAnchor(book.Plan)+Vector3.right*1.22f;
            Move(approachRack);
            var atRack=b.World(approachRack);
            Check(!Physics.CheckCapsule(atRack+Vector3.up*.43f,atRack+Vector3.up*1.41f,.31f,
                BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore) &&
                Physics.Raycast(atRack+Vector3.up,b.Rotation*Vector3.left,out var door,1.1f,
                    BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore) && door.collider.transform.IsChildOf(rack),
                "walk up to the fitted cabinet but not through it "+tier);
            motor.View.LookAt(handle);
            int Focus()=>(int)Call(session,"HarborPoint",b,motor.transform.position);
            Check(Focus()==-6,"point straight down at the handle "+tier);
            motor.View.LookAt(motor.View.position+b.Rotation*Vector3.right);
            Check(Focus()!=-6,"look away to release prompt "+tier);
            var eye=b.World(approachRack+new Vector3(-.27f,2.08f,.42f));
            var aim=(handle-eye).normalized;
            Check(CoopSession.FacingLocker(b,atRack,aim,eye) &&
                !CoopSession.FacingLocker(b,b.World(approachRack+Vector3.right*1.4f),aim,eye) &&
                !CoopSession.FacingLocker(b,atRack,Vector3.up,eye),"shoulder view, high eye and reach limit "+tier);
            Order(68,1,0);
            Call(wardrobe,"Show",session,b,.32f);
            var leaf=(Transform)Get(wardrobe,"left");
            Check(b.locker && leaf.localEulerAngles.y>5 && leaf.localEulerAngles.y<105,"hinge travel "+tier);
            Call(wardrobe,"Show",session,b,1f);
            Check(leaf.localEulerAngles.y>100 && ((Transform)Get(wardrobe,"suit")).Find("Fitted optic"),
                "locker opened with equipped headlamp "+tier);
            VaultFrame("Rack"+tier,rack.TransformPoint(new Vector3(-.15f,1.584f,-1.997f)),
                rack.TransformPoint(Vector3.up*1.34f),67);
            Call(session,"OpenChapter",0,0);Set(session,"listingGroup",7);Call(session,"FillLedger");
            Call(session,"LockerPreview",b,-1);
            Call(session,"AnimatePool");
            Check((int)Get(session,"observing")==8 && p.Optic==1,"inspect alternate optic without equipping "+tier);
            Move(new Vector3(0,book.Plan.floor,-3));
            Call(session,"AnimatePool");
            var mirrorCamera=(Camera)Get(session,"researchLens");
            Check((int)Get(session,"observing")==-1 && (!mirrorCamera || !mirrorCamera.enabled && !mirrorCamera.targetTexture) &&
                pane.Q<Image>("basin").image==null && p.Optic==1,
                "walking away releases the mirror and leaves the mount alone "+tier);
            Call(session,"CloseLedger");
            Order(68,0,0);
            Call(wardrobe,"Show",session,b,1f);
            Check(!b.locker && !((Transform)Get(wardrobe,"suit")).gameObject.activeSelf,"empty sightline after closing "+tier);
            CheckGalleryBanks(homes[1]);
            foreach(int layout in new[]{1,2})
            {
                string label=tier+"-"+layout;
                Move(new Vector3(0,book.Plan.floor,-3));
                OpenGallery();
                Set(session,"proposedCase",layout);
                var old=Case();
                int revision=book.museumRevision;
                Call(session,"ViewMuseum",b,layout,-1);
                var preview=(Transform)Get(session,"viewedCase");
                Check(preview && !preview.GetComponent<BoxCollider>() && book.museumRevision==revision &&
                    (bool)Call(session,"ReviewedMuseum",book),"nonsolid preview "+label);
                if(!preview)throw new InvalidOperationException("Preview unavailable "+label);
                if(old)Check(!old.GetComponentInChildren<Light>().enabled && old.GetComponent<BoxCollider>().enabled,
                    "preview hides old light but leaves collision "+label);
                var at=preview.position;
                var turn=preview.rotation;
                for(int f=0;f<4;f++)yield return null;
                EndUI("Preview"+label);
                Call(session,"StopViewing");
                if(old)Check(old.GetComponentInChildren<Light>().enabled,"restored case lamp "+label);
                Call(session,"CloseLedger");
                if(layout==2)
                {
                    Move(b.Local(at));
                    Order(54,layout,revision);
                    Check(book.museum==1 && book.museumRevision==revision,"no placement on a diver "+label);
                    Move(new Vector3(0,book.Plan.floor,-3));
                }
                Order(54,layout,revision);
                Order(54,0,revision);
                Call(session,"BuildHome",b);
                Physics.SyncTransforms();
                yield return null;
                var frame=Case();
                Check(frame && book.museum==layout && book.museumRevision==revision+1 &&
                    (at-frame.position).sqrMagnitude<.0001f && Quaternion.Angle(turn,frame.rotation)<.1f,
                    "preview equals live case, stale packing rejected "+label);
                if(!frame)throw new InvalidOperationException("Case missing "+label);
                var live=(Transform)Get(homes[1],"props");
                Check(frame.GetComponent<BoxCollider>() && !live.Find("Lantern pike") &&
                    frame.Find("Lantern pike") && frame.Find("Society honors") &&
                    frame.GetComponentsInChildren<Canvas>().Length>=3,"one original mount, labels and ranks "+label);
                var approach=frame.TransformPoint(new Vector3(0,0,-1.24f));
                Check(!Physics.CheckCapsule(approach+Vector3.up*.43f,approach+Vector3.up*1.4f,.31f,
                    BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore),"space to walk up "+label);
                Move(b.Local(approach));
                motor.View.LookAt(frame.TransformPoint(new Vector3(0,1.31f,0)));
                Check(((string)Call(session,"MuseumFocus",motor.View))?.Contains("Originals")==true,
                    "identify originals in first person "+label);
                VaultFrame("Exhibits"+label,frame.TransformPoint(new Vector3(.35f,1.51f,-2.89f)),
                    frame.TransformPoint(Vector3.up*.92f),42);
                OpenGallery();
                Call(session,"ViewMuseum",b,layout,1);
                var row=(VisualElement)Get(session,"caseTabs");
                Check(row?.childCount==7,"each fitted bone and stone has a view "+label);
                for(int n=1;n<=6;n++)
                {
                    Submit(row.Q<Button>("gallery-"+n));
                    var title=pane.Q<Label>("inhabitant").text;
                    int piece=n<4?n-1:3+PetrelCabinet.ColorAt(design,n-4);
                    Check(title.Contains(PetrelCabinet.Names[piece]) && title.Contains("Original"),
                        "inspect correct original "+label+" / "+n);
                    if(layout==2 && tier==1)
                    {
                        for(int f=0;f<4;f++)yield return null;
                        EndUI("PikeDetail"+n);
                    }
                }
                Call(session,"StopViewing");
                Check(Get(session,"caseTabs")==null && Get(session,"viewedCase")==null,"inspection cleanup "+label);
                Call(session,"ViewMuseum",b,layout,3);
                Call(session,"CaseDetail",2);
                Check(pane.Q<Label>("inhabitant").text.Contains("Warden"),"earned society rank "+label);
                if(tier==4 && layout==2)
                {
                    for(int f=0;f<4;f++)yield return null;
                    EndUI("ExhibitMedals");
                }
                Call(session,"StopViewing");
                VisitExhibit(layout,frame);
                Call(session,"CloseLedger");
                var mirror=JsonUtility.FromJson<HarborLog>(JsonUtility.ToJson(book.ForNetwork(false)));
                Check(mirror.museum==layout && mirror.Cabinet.DisplayKey==stoneKey &&
                    mirror.Service.Honors==book.Service.Honors,"guest layout, mount and medals "+label);
                // JsonUtility restores an absent optional string as empty.
                // Both states select the Petrel helm in MuseumAt.
                Check((mirror.showFish??"")==(book.showFish??""),"guest journal selection "+label);
                Check(before==JsonUtility.ToJson(cab) && book.kept.Count==0 && book.tank[7].replica &&
                    book.tank.Select(e=>JsonUtility.ToJson(e.fish)).SequenceEqual(saved) &&
                    mirror.tank.Select(e=>e.aquarium).SequenceEqual(book.tank.Select(e=>e.aquarium)) &&
                    mirror.tank.Select(e=>e.fish.exhibitId).SequenceEqual(book.tank.Select(e=>e.fish.exhibitId)),
                    "no duplication or collection loss "+label);
            }
        }
        OpenGallery();
        Call(session,"ViewMuseum",b,2,1);
        Move(new Vector3(0,book.Plan.floor,-3));
        Order(54,0,book.museumRevision);
        Call(session,"AnimatePool");
        Check((int)Get(session,"observing")==-1 && Get(session,"caseTabs")==null,"packing closes stale inspection");
        Call(session,"CloseLedger");
        Order(48,0,cab.revision);
        Check(cab.pattern==0 && cab.installed==7 && cab.Available(0)+cab.Available(1)+cab.Available(2)==9,
            "packing and unsetting return all nine stones and no loose bones");
        Debug.Log("EXHIBIT STUDY   ·   4 homes, 8 placements");
    }

    void CheckGalleryBanks(object home)
    {
        var plan=book.Plan;
        int tier=plan.tier;
        var rear=plan.tanks[0];
        Check(book.Count(1)==(tier==1?18:15) && book.Count(2)==(tier==1?0:3),"original bank assignments "+tier);
        if(tier==1)
        {
            foreach(int side in new[]{-1,1})
            {
                var lane=b.World(new Vector3(side*4.91f,plan.floor,.21f));
                Check(!Physics.CheckCapsule(lane+Vector3.up*.66f,lane+Vector3.up*1.49f,.31f,
                    BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore),"retired side bank clearance "+side);
            }
        }
        var stand=new Vector3(rear.Size.x*.5f-1.98f,plan.floor,rear.Centre.z-rear.Size.z*.5f-.93f);
        Move(stand-Vector3.forward*.92f);
        Check((int)Call(session,"HarborPoint",b,motor.transform.position)==-2,"rear lagoon lectern reachable "+tier);
        var display=(IList)Get(home,"fish");
        var swim=typeof(CoopSession).GetMethod("SwimTank",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
        // Exercise a same-size visitor projection. A change of tank assignment
        // alone must move the existing model, including the outer estate wings.
        var visitor=JsonUtility.FromJson<CoopSession.Berth>(JsonUtility.ToJson(b));
        visitor.book=JsonUtility.FromJson<HarborLog>(JsonUtility.ToJson(book.ForNetwork(false)));
        for(int i=1;i<plan.tanks.Length;i++)visitor.book.tank[i-1].aquarium=i+1;
        visitor.tankRevision++;
        Call(session,"BuildHome",visitor);
        bool safe=display.Count==18;
        for(int k=0;k<48;k++)
        {
            swim.Invoke(null,new object[]{home,k*.86f});
            int index=0;
            foreach(var item in display)
            {
                var model=(Transform)Get(item,"Item1");
                var length=(float)Get(item,"Item3");
                var bank=(int)Get(item,"Item5");
                var box=plan.tanks[bank];
                var delta=model.localPosition-box.Centre;
                var margin=box.Size*.5f-Vector3.one*length*.5f;
                safe&=visitor.book.tank[index++].aquarium==bank+1 && Mathf.Abs(delta.x)<=margin.x &&
                    Mathf.Abs(delta.y)<=margin.y && Mathf.Abs(delta.z)<=margin.z;
            }
        }
        Check(safe,"visitor refresh and 48 swim samples inside every glass bank "+tier);
        Call(session,"BuildHome",b);
        Check(display.Cast<object>().Select(e=>(int)Get(e,"Item5")+1).SequenceEqual(book.tank.Select(e=>e.aquarium)),
            "original observer state restored "+tier);
    }

    void VisitExhibit(int layout,Transform frame)
    {
        var seats=(IDictionary)Get(session,"peers");
        var cards=(IDictionary)Get(session,"berths");
        if(seats.Contains(2) || cards.Contains(2))throw new InvalidOperationException("Spare visitor seat required");
        var visitor=Activator.CreateInstance(peer.GetType(),true);
        var guest=Call(session,"SpawnDiver",1,true);
        var gp=(FishingProfile)Get(guest,"<Profile>k__BackingField");
        var original=Get(session,"local");
        var id=Get(session,"myId");
        try
        {
            gp.Load("exhibit-"+Guid.NewGuid().ToString("N"));
            gp.GuideRequest(FishingProfile.Lesson.Skip);
            Set(visitor,"Diver",guest);Set(visitor,"Seat",1);Set(visitor,"Id",2);
            seats.Add(2,visitor);
            Call(session,"ArriveAtHarbor",2,visitor);
            Call(session,"DockAt",visitor,peer);
            var cc=gp.GetComponent<CharacterController>();
            cc.enabled=false;
            gp.transform.position=frame.TransformPoint(new Vector3(.43f,.1f,-1.47f));
            cc.enabled=true;
            Set(session,"local",guest);Set(session,"myId",2);
            var mine=Get(visitor,"Harbor");
            if(layout==2)
            {
                var guestCard=(CoopSession.Berth)Get(mine,"card");
                void Send(int slot,int choice,int revision)
                {
                    Set(mine,"orderAt",0f);
                    Call(session,"HarborOrder",2,visitor,new CoopInput{slot=slot,specimen=choice,revision=revision});
                }
                var priorLobby=Get(session,"steam");
                var crew=new GameObject("Exhibit fixture crew");
                crew.SetActive(false);
                try
                {
                    var lobby=crew.AddComponent<SteamDiveLobby>();
                    lobby.enabled=false;
                    lobby.Mode=SteamDiveLobby.Voyage.Cooperative;
                    Set(session,"steam",lobby);
                    VerifyLockerCrew(b,guestCard,p,gp,Send);
                }
                finally
                {
                    Set(session,"steam",priorLobby);
                    Destroy(crew);
                }
                var cabinet=Get(((IDictionary)Get(session,"homesArt"))[1],"wardrobe");
                int start=gp.Optic,other=start==1?0:1;
                Send(68,1,0);
                Call(cabinet,"Show",session,b,1f);
                var old=(Transform)Get(cabinet,"suit");
                Send(69,other,start);
                Call(cabinet,"Show",session,b,1f);
                var current=(Transform)Get(cabinet,"suit");
                Check(!old.gameObject.activeSelf && current.gameObject.activeSelf &&
                    (current.Find("Fitted optic")!=null)==(other!=0) && p.Optic==1 && !b.locker,
                    "stand shows only the visitor's current mount "+book.Tier);
                Send(69,start,other);
                Send(68,0,0);
                Call(cabinet,"Show",session,b,1f);
            }
            int version=book.museumRevision;
            Call(session,"ViewMuseum",b,layout,-1);
            Check((int)Get(session,"observing")==-1,"visitor cannot preview a replacement");
            foreach(int item in new[]{0,1,2,3})
            {
                Call(session,"ViewMuseum",b,layout,item);
                if(item==1)Call(session,"CaseDetail",4);
                var title=((VisualElement)Get(session,"ledger")).Q<Label>("inhabitant").text;
                Check((int)Get(session,"observing")==6 && (item==1?title.Contains("Original glass"):
                    item==0?title.Contains("replica"):title.Contains("Display cop")),"visitor inspection "+item+" / "+title);
                Call(session,"StopViewing");
            }
            Set(mine,"orderAt",0f);
            Call(session,"HarborOrder",2,visitor,new CoopInput{slot=54,specimen=0,revision=version});
            Check(book.museum==layout && book.museumRevision==version && gp.Harbor.museum==0,
                "visitor cannot pack the host's case");
        }
        finally
        {
            Call(session,"StopViewing");
            Set(session,"local",original);Set(session,"myId",id);
            seats.Remove(2);cards.Remove(2);
            gp.gameObject.SetActive(false);
            Destroy(gp.gameObject);
        }
    }
}
#endif

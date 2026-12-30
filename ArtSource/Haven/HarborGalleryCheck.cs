#if UNITY_EDITOR
using System;
using System.Reflection;
using System.Collections;
using System.Linq;
using UnityEngine.UIElements;
using BelowTheSurface.Inventory;
using BelowTheSurface.Player;
using UnityEngine;
using BelowTheSurface.Multiplayer;

// Capture the instanced game meshes and their fleet materials to one UI atlas.
// Cell order follows the style and vessel indices in HarborLog, bottom row first.
public partial class HousingCheck
{
    void CheckBook()
    {
        var home=((IDictionary)Get(session,"homesArt"))[1];
        var root=(Transform)Get(home,"root");
        var stand=root.Find("Collection book");
        var tier=book.Tier;
        Check(stand && stand.GetComponent<BoxCollider>() && stand.Find("FishLectern(Clone)") &&
            root.GetComponentsInChildren<Transform>().Count(t=>t.name=="FishLectern(Clone)")==1,"one solid collection stand "+tier);
        var at=stand.localPosition;
        var front=stand.localRotation*Vector3.forward;
        var start=new Vector3(0,book.Plan.floor,tier==1?.99f:book.Plan.face-3.85f);
        Move(start);
        Call(session,"DisplayHarbor");
        var sign=Get(home,"collection") as RectTransform;
        Check(sign && sign.gameObject.activeSelf && sign.GetComponentInChildren<UnityEngine.UI.Text>().color==Color.white &&
            !sign.GetComponentInChildren<UnityEngine.UI.Image>(true),"white collection text without plate "+tier);
        Frame("Aquarium",start+Vector3.up*1.63f,at+Vector3.up*1.21f,67);
        Frame("Book",at+front*1.29f+Vector3.up*1.61f,at+Vector3.up*.88f,58);
        // Cross the open aisle from the front of the glass without teleporting through the couches.
        for(int j=0;j<60 && b.Local(motor.transform.position).z<at.z-.53f;j++)
            motor.StepNetworkInput(Vector2.up,0,b.heading,0,false,1f/30);
        for(int j=0;j<90 && b.Local(motor.transform.position).x<at.x-.88f;j++)
            motor.StepNetworkInput(Vector2.up,0,b.heading+90,0,false,1f/30);
        motor.View.LookAt(stand.position+Vector3.up);
        Call(session,"DisplayHarbor");
        var action=motor.GetComponent<DiveInteraction>();
        var end=b.Local(motor.transform.position);
        Check(action.PierAction?.Contains("All tanks")==true && Mathf.Abs(end.y-book.Plan.floor)<.39f,
            "walk up to collection book "+tier+" "+end+" "+action.PierAction);
        action.SetSail();
        Check((bool)Get(session,"ledgerOpen") && (int)Get(session,"chapter")==1 && (int)Get(session,"viewTank")==0,
            "book opens all tanks "+tier);
        if((bool)Get(session,"ledgerOpen"))Call(session,"CloseLedger");
    }

    // Exercise the actual mounted UI and controls across sections and collection sizes.
    IEnumerator Menus()
    {
        p.GuideRequest(FishingProfile.Lesson.Skip);
        p.SetAdminBalance(185000);
        var panel=ApproachDesk();
        // Let the normal screen panel populate its font atlas before switching
        // the graphics target to a texture for the gallery captures.
        for(int j=0;j<6;j++)yield return null;
        BeginUI(panel);
        var sheet=panel.Q("house-shop");
        var navigation=panel.Q("navigation");
        var tabs=panel.Q("house-tabs");
        var extras=panel.Q("harbor-tabs");
        var controls=panel.Q("collection-tools");
        var entries=panel.Q("entries");
        var next=panel.Q<Button>("next");
        Button Tool(string prefix)=>controls.Query<Button>().ToList().First(x=>x.text.StartsWith(prefix));
        Button RowButton(string text)=>entries.Query<Button>().ToList().First(x=>x.text==text);
        Check(panel.Q<ScrollView>()==null && panel.Q("ledger")==null && extras.childCount==7 &&
            extras.Children().OfType<Button>().Take(6).Select(button=>button.text).SequenceEqual(
                new[]{"Exploration","Bosses","Ocean events","Leaderboard","Titles","Crew"}),
            "single sheet with home and voyage tabs and no scroll view");
        for(int j=0;j<7;j++)yield return null;
        var anchor=navigation.worldBound;
        var foot=panel.Q<Button>("close").worldBound;
        void Inspect(string label)
        {
            Check(panel.Q("house-shop")==sheet && sheet.resolvedStyle.display==DisplayStyle.Flex &&
                navigation.worldBound==anchor && panel.Q<Button>("close").worldBound==foot,label+" fixed header and footer");
            bool home=tabs.resolvedStyle.display==DisplayStyle.Flex;
            bool more=extras.resolvedStyle.display==DisplayStyle.Flex;
            Check(home!=more,label+" only one navigation row");
            var nav=(home?tabs:extras).Children().Cast<Button>().Where(x=>x.resolvedStyle.display==DisplayStyle.Flex);
            Check(nav.All(x=>panel.panel.Pick(x.worldBound.center)==x && !x.isElided),label+" working section buttons");
            var intro=panel.Q("page-intro");
            Check(intro.worldBound.yMin>=navigation.worldBound.yMax-1 &&
                !string.IsNullOrWhiteSpace(panel.Q<Label>("page-heading").text) &&
                !string.IsNullOrWhiteSpace(panel.Q<Label>("page-summary").text),label+" visible page context");
            var visible=controls.Children().Concat(entries.Children()).ToArray();
            Check(visible.All(x=>x.worldBound.yMin>=intro.worldBound.yMax-1 && x.worldBound.yMax<=foot.yMin+1) &&
                !entries.Query<Label>().ToList().Any(x=>x.isElided),label+" fits between navigation and controls");
            Check(controls.Query<Button>().ToList().Concat(entries.Query<Button>().ToList()).Where(x=>x.enabledInHierarchy)
                .All(x=>panel.panel.Pick(x.worldBound.center)==x && !x.isElided),label+" actions reachable");
            EndUI("Menu"+label);
        }
        Inspect("Desk");
        Check(tabs.resolvedStyle.display==DisplayStyle.Flex && extras.resolvedStyle.display==DisplayStyle.None,"desk starts compact");
        Submit(panel.Q<Button>("house-more"));
        for(int j=0;j<4;j++)yield return null;
        Check((int)Get(session,"chapter")==-1 && extras.resolvedStyle.display==DisplayStyle.Flex,"More keeps current desk");
        Inspect("More");
        Submit(panel.Q<Button>("harbor-home"));
        for(int j=0;j<4;j++)yield return null;
        Check((int)Get(session,"chapter")==-1 && tabs.resolvedStyle.display==DisplayStyle.Flex,"Home tabs returns without changing page");
        Submit(panel.Q<Button>("marine"));
        foreach(string key in new[]{"Earnings","Research","Study","Predators","Habitat","Nursery","Surveys","Requests","Trophies"})
        {
            Submit(Tool(key));
            for(int j=0;j<5;j++)yield return null;
            Inspect("Marine"+key);
            var travel=panel.Q<Button>("travel");
            Check(travel.resolvedStyle.display==DisplayStyle.None && travel.text!="Upgrade boat" &&
                panel.Q<Label>("page-heading").text.Contains(key),key+" no stray refit and correct page label");
        }
        Submit(panel.Q<Button>("house-back"));
        Submit(panel.Q<Button>("desk-plans"));
        for(int j=0;j<6;j++)yield return null;
        var offered=HousePlan.Get(2,book.Owns(3));
        int gain=offered.Capacity-book.capacity;
        Check(panel.Q<Label>("plan-tanks").text==offered.tanks.Length.ToString() &&
            panel.Q<Label>("plan-spaces").text==offered.Capacity.ToString() &&
            panel.Q<Label>("plan-length").text==$"{HarborLog.Limit(offered,0):0.00} m" &&
            panel.Q<Label>("plan-gain").text==(gain>0?$"+{gain}":"—"),"house stat grid reflects the actual plan");
        Check(panel.Q("house-stats").worldBound.height>0 && panel.Q<Image>("portrait").worldBound.width>=430 &&
            sheet.worldBound.width>=920,"full-size house panel and visible art");
        var planHeading=panel.Q<Label>("page-heading");
        var picture=panel.Q<Image>("portrait");
        float midpoint=(panel.Q("page-intro").worldBound.center.y+picture.worldBound.yMin)*.5f;
        Check(Mathf.Abs(planHeading.worldBound.center.y-midpoint)<10 && planHeading.worldBound.yMax<picture.worldBound.yMin,
            "house plan context sits midway above its image");
        EndUI("DeskPlan");
        Submit(next);
        Check((int)Get(session,"houseTier")==3,"preview manor");
        Submit(panel.Q<Button>("house-fish"));
        for(int j=0;j<6;j++)yield return null;
        Inspect("Empty");
        Check(entries.Q(className:"empty-view")!=null && !Tool("Add all").enabledSelf,"empty collection explains unlocks");
        Submit(panel.Q<Button>("house-start"));
        Check((int)Get(session,"houseTier")==3 && (int)Get(session,"reviewTier")==0,"preserve plan and clear purchase review");
        Submit(panel.Q<Button>("house-back"));
        Check((int)Get(session,"chapter")==-1,"back to desk");
        for(int k=0;k<9;k++)book.kept.Add(new Exhibit(species[k%3].ItemId,Catch(k)));
        book.Arrange();
        for(int k=0;k<6;k++)Call(p,"Record",species[k],Catch(k));
        Submit(panel.Q<Button>("desk-fish"));
        for(int j=0;j<6;j++)yield return null;
        Inspect("Fish");
        Check(entries.childCount==4 && (int)Get(session,"listPages")==3 && !panel.Q<Button>("prev").enabledSelf,"four kept on first of three pages");
        Submit(next);Submit(next);
        Check(!next.enabledSelf && entries.childCount==1,"last kept catch");
        Set(m,"orderAt",0f);
        int last=book.kept.Last().fish.exhibitId;
        Submit(RowButton("Add to tank"));
        Call(session,"FillLedger");
        Check(book.tank.Count==1 && book.tank[0].fish.exhibitId==last && entries.childCount==4 &&
            (int)Get(session,"listPage")==1,"add precise fish and clamp emptied last page");
        Submit(panel.Q<Button>("prev"));
        Submit(Tool("Unlocked"));
        Check((int)Get(session,"listPage")==0 && entries.childCount==4,"filter starts on page one");
        Submit(Tool("In tanks"));
        Check(entries.childCount==2,"tank header and real fish");
        Set(m,"orderAt",0f);
        Submit(RowButton("Take back"));
        Call(session,"FillLedger");
        Check(book.tank.Count==0 && bag.FishCount==1,"take back from listing");
        Submit(Tool("Tagging"));
        for(int j=0;j<5;j++)yield return null;
        Inspect("Tagging");
        Submit(panel.Q<Button>("house-decor"));
        for(int j=0;j<6;j++)yield return null;
        Inspect("Decor");
        Check(entries.childCount==5 && entries.Query<Image>().ToList().All(x=>x.image),"five illustrated decor items");
        Check(!panel.Query<Button>().ToList().Any(btn=>btn.text?.StartsWith("Visit homes")==true),"one co-op home");
        for(int j=0;j<4;j++)yield return null;
        long beforeBuy=p.Balance;
        Set(m,"orderAt",0f);
        Submit(RowButton("Buy   $4,500"));
        Call(session,"FillLedger");
        Check(book.Owns(0) && p.Balance==beforeBuy-4500 && entries.Query<Label>().ToList().Any(x=>x.text=="Built"),"buy decor once, show installed "+beforeBuy+" -> "+p.Balance+" "+book.decor+" "+Get(session,"telegram"));
        Submit(panel.Q<Button>("house-ships"));
        for(int j=0;j<5;j++)yield return null;
        Inspect("Fleet");
        Submit(Tool("Paint shop"));
        Check(RowButton("Sea trial").enabledInHierarchy,"paint shop sea trial");
        Submit(Tool("Standard paint"));
        Check(entries.Query(className:"ink-pack").ToList().Count==5 &&
            entries.Query<Button>().ToList().Count(x=>x.text is "Applied" or "Apply")==5,"paint choices");
        Submit(Tool("Shipwright"));
        Submit(Tool("Figurehead"));
        Check(entries.childCount==1,"figurehead listing");
        Submit(panel.Q<Button>("house-more"));
        for(int j=0;j<4;j++)yield return null;
        string[] labels={"Charts","Trials","Events","Cup","Titles"};
        for(int i=0;i<5;i++)
        {
            Submit((Button)extras[i]);
            for(int j=0;j<5;j++)yield return null;
            Inspect(labels[i]);
            Check((int)Get(session,"chapter")==i+3 && entries.childCount>0,labels[i]+" listing");
            while(next.enabledSelf)
            {
                int before=(int)Get(session,"listPage");
                Submit(next);
                if((int)Get(session,"listPage")<=before)throw new Exception("paging stalled");
                for(int j=0;j<4;j++)yield return null;
                Inspect(labels[i]+(before+2));
            }
        }
        Submit(panel.Q<Button>("harbor-home"));
        for(int j=0;j<4;j++)yield return null;
        Check(tabs.resolvedStyle.display==DisplayStyle.Flex && (int)Get(session,"chapter")==7,"Home tabs from activities retains page");
        Submit(panel.Q<Button>("house-back"));
        Check((int)Get(session,"chapter")==-1,"return to desk from activities");
        Submit(panel.Q<Button>("close"));
        Check(!(bool)Get(session,"ledgerOpen") && motor.GetComponent<DiveInteraction>().enabled,"close restores interaction");
        Act(16,2);
        Call(session,"BuildHome",b);
        Move(new Vector3(0,book.Plan.floor,book.Plan.face-1.1f));
        Call(session,"DisplayHarbor");
        motor.GetComponent<DiveInteraction>().SetSail();
        Check(book.Tier==2 && (int)Get(session,"viewTank")==1,"open panorama from glass");
        Submit(Tool("Panorama"));
        Check((int)Get(session,"viewTank")==2,"cycle to side tank");
        for(int j=0;j<7;j++)yield return null;
        Inspect("Multi");
        Set(m,"orderAt",0f);
        Submit(Tool("Add all"));
        Check(book.Count(2)==10 && book.Count(1)==0,"fill only selected tank "+book.Count(2)+" "+book.Count(1)+" "+Get(session,"telegram"));
        Submit(panel.Q<Button>("close"));
        var refitDesk=ApproachDesk();
        Check(refitDesk.Q<Button>("travel").style.display.value==DisplayStyle.None,"no desk refit shortcut");
        Submit(refitDesk.Q<Button>("house-ships"));
        var refit=RowButton("Refit");
        Check(refit.enabledInHierarchy && p.CanRefit,"refit accessible in Shipwright");
        Submit(refit);
        var hull=(VisualElement)Get(p.GetComponent<FishingHUD>(),"view");
        for(int j=0;j<6;j++)yield return null;
        BeginUI(hull);
        for(int j=0;j<8;j++)yield return null;
        EndUI("Refit");
        p.GetComponent<FishingHUD>().Close();
    }

    void Catalog()
    {
        const int width=256,height=192;
        bool marine=Environment.GetCommandLineArgs().Contains("-labIcons");
        var names=marine?new[]{"MarineStudy","MarineScope","MarineVials","MarineHarness",
            "MarineGarden0","MarineGarden1","MarineGarden2","MarineGarden3",
            "MarineHonor0","MarineHonor1","MarineHonor2","MarineRoll"}:new[]{"Beacon","Grove","WharfLight","Annex","Table","Cup",
            "Clipper","Corsair","Survey","Icebow","Nautilus","HarborDesk"};
        var camera=new GameObject("Harbor item camera").AddComponent<Camera>();
        camera.enabled=false;
        camera.orthographic=true;
        camera.cullingMask=1<<30;
        camera.clearFlags=CameraClearFlags.SolidColor;
        camera.backgroundColor=Color.clear;
        camera.nearClipPlane=.03f;camera.farClipPlane=100;
        camera.allowHDR=false;
        RenderSettings.fog=false;
        var target=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        target.antiAliasing=4;
        camera.targetTexture=target;
        camera.aspect=(float)width/height;
        var sheet=new Texture2D(4*width,3*height,TextureFormat.RGBA32,false);
        var old=RenderTexture.active;
        for(int j=0;j<names.Length;j++)
        {
            var subject=new GameObject(names[j]).transform;
            var method=typeof(CoopSession).GetMethod("Haven",BindingFlags.Static|BindingFlags.NonPublic);
            void Part(string name,Vector3 at,float scale)=>
                method.Invoke(null,new object[]{name,subject,at,scale,false});
            Part(names[j],Vector3.zero,1);
            if(!marine && j==4)Part("Survey",Vector3.up*.947f,.151f);
            foreach(var child in subject.GetComponentsInChildren<Transform>())child.gameObject.layer=30;
            var from=j is >=6 and <=10?new Vector3(.95f,.41f,.53f):new Vector3(.43f,.29f,1);
            if(j==0)from=new Vector3(.53f,.16f,1);
            if(marine)from=j switch
            {
                0 or 8 or 9 or 10=>new Vector3(.21f,.15f,1),
                1=>new Vector3(-.38f,.43f,-1),
                3=>new Vector3(.75f,.49f,-1),
                4 or 5 or 6 or 7=>new Vector3(.48f,.38f,-1),
                _=>new Vector3(.23f,.19f,-1)
            };
            camera.transform.rotation=Quaternion.LookRotation(-from,Vector3.up);
            var inv=Quaternion.Inverse(camera.transform.rotation);
            bool first=true;
            Bounds bounds=default;
            foreach(var part in subject.GetComponentsInChildren<MeshRenderer>())
            {
                var box=part.localBounds;
                for(int k=0;k<8;k++)
                {
                    var pt=part.transform.TransformPoint(new Vector3((k&1)==0?box.min.x:box.max.x,
                        (k&2)==0?box.min.y:box.max.y,(k&4)==0?box.min.z:box.max.z));
                    if(!marine && j==2)pt.y=Mathf.Max(.14f,pt.y);
                    if(first){bounds=new Bounds(inv*pt,Vector3.zero);first=false;}
                    else bounds.Encapsulate(inv*pt);
                }
            }
            subject.position=Vector3.up*500;
            camera.transform.position=subject.position+camera.transform.rotation*(bounds.center-Vector3.forward*32);
            camera.orthographicSize=Mathf.Max(bounds.extents.y,bounds.extents.x/camera.aspect)*1.03f;
            camera.Render();
            RenderTexture.active=target;
            sheet.ReadPixels(new Rect(0,0,width,height),(j%4)*width,(j/4)*height);
            subject.gameObject.SetActive(false);
            Destroy(subject.gameObject);
        }
        sheet.Apply();
        System.IO.File.WriteAllBytes(marine?"MarineCatalog.png":"Catalog.png",sheet.EncodeToPNG());
        RenderTexture.active=old;
        camera.targetTexture=null;
        Destroy(camera.gameObject);Destroy(target);Destroy(sheet);
    }
}
#endif

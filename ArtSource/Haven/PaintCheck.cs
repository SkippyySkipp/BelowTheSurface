#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BelowTheSurface.Boats;
using BelowTheSurface.Ocean;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

// HousingCheck.Run -settleEditor -vault -inlayStudy in the isolated editor only.
public partial class HousingCheck
{
    IEnumerator HarborStudy()
    {
        var sky=FindAnyObjectByType<UnderwaterEnvironment>();
        var sea=OceanRenderer.Active;
        sea.SolarFrozen=true;
        var home=((IDictionary)Get(session,"homesArt"))[1];
        var locker=Get(home,"wardrobe");
        var cabinet=(Transform)Get(locker,"root");
        string prefix=Environment.GetCommandLineArgs().Contains("-prior")?"Prior":"Review";
        Vector3 At(float x,float y,float z)=>b.World(new Vector3(x,y,z));
        // Re-evaluate both signs from the photographed viewpoint. A manual
        // render between frames otherwise keeps the diver's previous billboards.
        void LodgeFrame(string label,Vector3 from,Vector3 target,float fov)
        {
            var eye=motor.View;
            var prior=eye.position;
            try
            {
                eye.position=from;
                Call(session,"ShowHomeMarkers",b,home);
                foreach(var key in new[]{"deskSign","collection"})
                    if(Get(home,key) is RectTransform sign && sign.gameObject.activeInHierarchy)
                        Check(Vector3.Dot(sign.forward,(sign.position-from).normalized)>.999f,label+" faces "+key);
                VaultFrame(label,from,target,fov);
            }
            finally
            {
                eye.position=prior;
                Call(session,"ShowHomeMarkers",b,home);
            }
        }
        foreach(int hour in new[]{12,18,1})
        {
            sky.SetHour(sea,hour);
            for(int i=0;i<9;i++)yield return null;
            LodgeFrame(prefix+hour,At(-1.3f,1.701f,-3.684f),At(-3.38f,1.281f,-2.235f),67);
            LodgeFrame(prefix+"Hall"+hour,At(.392f,1.704f,-5.28f),At(-3.08f,1.192f,-1.634f),62);
            LodgeFrame(prefix+"Wood"+hour,cabinet.TransformPoint(.26f,1.51f,-1.68f),cabinet.TransformPoint(0,1.398f,0),57);
        }
        sky.SetHour(sea,13);
        for(int j=0;j<7;j++)yield return null;
        b.locker=true;
        Call(locker,"Show",session,b,1f);
        LodgeFrame(prefix+"Doors",cabinet.TransformPoint(-.11f,1.47f,-2.312f),cabinet.TransformPoint(0,1.194f,0),63);
        Check(((Transform)Get(locker,"left")).localEulerAngles.y>90,"full access to the suit");
        Check(Get(locker,"suit") is Transform,"outfit on stand");
        b.locker=false;
        Call(locker,"Show",session,b,1f);
        Check(((Transform)Get(locker,"left")).localEulerAngles.y<.1f,"closed both leaves");
        if(prefix=="Prior")yield break;
        b.book.decor|=8;
        for(int tier=1;tier<=4;tier++)
        {
            b.book.house=tier;
            Call(session,"BuildHome",b);
            for(int wait=0;wait<5;wait++)yield return null;
            home=((IDictionary)Get(session,"homesArt"))[1];
            locker=Get(home,"wardrobe");
            cabinet=(Transform)Get(locker,"root");
            Check(cabinet.localPosition==CoopSession.LockerAnchor(b.book.Plan),"locker at accessible berth "+tier);
            LodgeFrame("AnnexLocker"+tier,cabinet.TransformPoint(1.52f,1.65f,-3.59f),cabinet.TransformPoint(0,1.2f,0),65);
            b.locker=true;
            Call(locker,"Show",session,b,1f);
            LodgeFrame("AnnexOpen"+tier,cabinet.TransformPoint(-.19f,1.55f,-2.57f),cabinet.TransformPoint(0,1.17f,0),61);
            b.locker=false;
            Call(locker,"Show",session,b,1f);
        }
    }
    // Render each working shop preview at its native size. A half-size readback
    // keeps the contact sheets manageable while retaining relief and silhouette.
    // Rows run top to bottom, design IDs increase from left to right.
    IEnumerator AllPaint(BoatPrefab vessel,ShipwrightStudio studio,string folder)
    {
        const int w=384,h=192,side=10;
        if(Application.companyName!="UnchartedIsolatedQA" || !Application.isBatchMode)
            throw new InvalidOperationException("Run only in an isolated study.");
        string output=Path.Combine(folder,"AllHulls");
        Directory.CreateDirectory(output);
        var index=new List<string>();
        var page=new Texture2D(w*side,h*side,TextureFormat.RGBA32,false);
        var tile=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        int count=0;
        try
        {
            for(int tier=1;tier<=BoatPrefab.HullCount+5;tier++)
            {
                string hull=tier<=BoatPrefab.HullCount?BoatPrefab.HullName(tier):
                    BelowTheSurface.Inventory.HarborLog.fleetNames[tier-BoatPrefab.HullCount-1];
                for(int chest=0;chest<FleetPaint.Cases.Length;chest++)
                {
                    for(int pos=0;pos<FleetPaint.PerCase;pos++)
                    {
                        int id=chest*FleetPaint.PerCase+pos+1;
                        var source=studio.Show(vessel,id,tier,0,false) as RenderTexture;
                        if(!source || source.width!=w*2 || source.height!=h*2)
                            throw new InvalidOperationException("No paint preview "+tier+"/"+id);
                        var former=RenderTexture.active;
                        try
                        {
                            Graphics.Blit(source,tile);
                            RenderTexture.active=tile;
                            page.ReadPixels(new Rect(0,0,w,h),pos%side*w,(side-1-pos/side)*h,false);
                        }
                        finally{RenderTexture.active=former;}
                        index.Add(string.Join("\t",tier.ToString(),hull,id.ToString(),FleetPaint.Cases[chest],
                            FleetPaint.Label(id),FleetPaint.Grades[FleetPaint.Grade(id)],FleetPaint.Odds(id)));
                        count++;
                        if(pos%25==24)yield return null;
                    }
                    string name="H"+tier.ToString("00")+"C"+chest.ToString("00")+".png";
                    File.WriteAllBytes(Path.Combine(output,name),page.EncodeToPNG());
                    yield return null;
                }
                Debug.Log("PROOFS "+count+" through "+hull);
            }
            File.WriteAllLines(Path.Combine(output,"Catalog.tsv"),index);
            Check(count==23000,"all 23,000 turntable previews captured");
        }
        finally
        {
            RenderTexture.ReleaseTemporary(tile);
            Destroy(page);
        }
    }
    // Hold the camera and light fixed across the entire catalog on each hull.
    // A changing ocean alone cannot pass the per-pose uniqueness checks.
    IEnumerator MovingPaint(BoatPrefab vessel,ShipwrightStudio studio,string folder)
    {
        if(Application.companyName!="UnchartedIsolatedQA" || !Application.isBatchMode)
            throw new InvalidOperationException("Run only in an isolated study.");
        const int width=192,height=96;
        var tile=RenderTexture.GetTemporary(width,height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        var sample=new Texture2D(width,height,TextureFormat.RGBA32,false);
        var index=new List<string>{"Hull\tDesign\tLight\tCrest\tTrough"};
        ulong Read(RenderTexture source,float time)
        {
            studio.Pose(time);
            var prior=RenderTexture.active;
            try
            {
                Graphics.Blit(source,tile);
                RenderTexture.active=tile;
                sample.ReadPixels(new Rect(0,0,width,height),0,0,false);
            }
            finally{RenderTexture.active=prior;}
            var pixels=sample.GetRawTextureData<Color32>();
            ulong stamp=14695981039346656037UL;
            int invalid=0;
            for(int i=0;i<pixels.Length;i++)
            {
                var p=pixels[i];
                if(p.a<250 || (p.r>248 && p.b>248 && p.g<6))invalid++;
                stamp=unchecked((stamp^(uint)(p.r+p.g*256+p.b*65536))*1099511628211UL);
            }
            if(invalid>2)throw new InvalidOperationException("Missing pixels in sea trial "+index.Count);
            return stamp;
        }
        try
        {
            for(int tier=1;tier<=BoatPrefab.HullCount+5;tier++)
            {
                int light=(tier-1)%3+1;
                var before=new HashSet<ulong>();
                var after=new HashSet<ulong>();
                for(int id=1;id<=1000;id++)
                {
                    var texture=studio.Show(vessel,id,tier,0,false,light) as RenderTexture;
                    if(!texture || texture.width!=768 || texture.height!=384)
                        throw new InvalidOperationException("Missing sea trial "+tier+"/"+id);
                    var a=Read(texture,.68f);
                    var b=Read(texture,2.76f);
                    if(a==b)throw new InvalidOperationException("Frozen sea trial "+tier+"/"+id);
                    before.Add(a);
                    after.Add(b);
                    index.Add(tier+"\t"+id+"\t"+light+"\t"+a.ToString("x16")+"\t"+b.ToString("x16"));
                    if(id%40==0)yield return null;
                }
                studio.EndTrial();
                Check(before.Count==1000 && after.Count==1000,"unique visible finishes at both poses "+tier);
                Debug.Log("TRIAL hull "+tier+" unique "+before.Count+"/"+after.Count);
            }
            File.WriteAllLines(Path.Combine(folder,"SeaTrial.tsv"),index);
            Check(index.Count==23001,"23,000 moving proofs");
            Debug.Log("TRIAL DONE "+(index.Count-1)+" designs at two poses");
        }
        finally
        {
            RenderTexture.ReleaseTemporary(tile);
            Destroy(sample);
        }
    }
    IEnumerator PaintStudy()
    {
        if(Application.companyName!="UnchartedIsolatedQA")throw new InvalidOperationException();
        var account="proof";
        // Verify the launch island silhouettes using the same function used
        // for rendering and dead reckoning. No Steam call or live slot write.
        int matches=0, comparisons=0;
        bool fresh=true;
        foreach(int coast in new[]{0,123456789,-561868,43,int.MinValue,int.MaxValue})
        {
            var seeds=new HashSet<int>();
            for(int n=0;n<4;n++)
            {
                int copy=OuterIsles.BayFromPrint(coast,1837,n*8461);
                fresh &= copy!=coast && seeds.Add(copy);
                for(int side=-1;side<=1;side+=2)
                {
                    bool from=OuterIsles.Shore(coast,0,side,Vector3.zero,out var a);
                    bool to=OuterIsles.Shore(copy,0,side,Vector3.zero,out var b);
                    comparisons++;
                    if(from==to && (!from || a.style==b.style))matches++;
                }
            }
        }
        Check(fresh && matches==comparisons,"24 new seabeds retain "+matches+" of "+comparisons+" launch island silhouettes");
        Check(!SteamDiveLobby.FreshBay(0,SteamDiveLobby.Voyage.Legacy) &&
            !SteamDiveLobby.FreshBay(131,SteamDiveLobby.Voyage.Competitive) &&
            !SteamDiveLobby.FreshBay(121,SteamDiveLobby.Voyage.Story) &&
            !FieldAlbum.StartingBay(0,out _),"postcards reject wrong mode and unavailable account");
        foreach(var mode in new[]{SteamDiveLobby.Voyage.Cooperative,SteamDiveLobby.Voyage.Story})
        {
            int slot=DiveDisplay.WorldSlots.Skip(3*(int)mode).Take(3).First(s=>!DiveDisplay.HasWorld(s) &&
                !PlayerPrefs.HasKey(DiveDisplay.SlotKey(s)+".shelfSeed"));
            string key=DiveDisplay.SlotKey(slot);
            Check(SteamDiveLobby.FreshBay(slot,mode),"available postcard "+mode);
            try
            {
                PlayerPrefs.SetInt(key+".shelfSeed",57);
                Check(!SteamDiveLobby.FreshBay(slot,mode) && Seafloor.WorldSeed(key)==57,"protect original shelf "+mode);
                PlayerPrefs.DeleteKey(key+".shelfSeed");
                PlayerPrefs.SetInt(key+".inventory.used",1);
                Check(!SteamDiveLobby.FreshBay(slot,mode),"protect existing expedition "+mode);
            }
            finally
            {
                PlayerPrefs.DeleteKey(key+".inventory.used");
                PlayerPrefs.DeleteKey(key+".shelfSeed");
                PlayerPrefs.Save();
            }
        }
        var folder=Path.Combine("Library","Shipwright");
        Directory.CreateDirectory(folder);
        string path=Path.Combine(folder,Guid.NewGuid().ToString("N")+".json");
        FleetPaint.Refresh();
        FleetPaint.Load(account,path);
        var found=new HashSet<string>();
        bool correct=true;
        for(int c=0;c<10;c++)
        {
            int[] bins=new int[5];
            for(int k=0;k<4000;k++)
            {
                int id=FleetPaint.Draw(c,k);
                correct &= FleetPaint.Valid(id) && FleetPaint.Chest(id)==c;
                bins[FleetPaint.Grade(id)]++;
                found.Add(FleetPaint.Cases[c]+FleetPaint.Label(id));
            }
            Check(bins.SequenceEqual(new[]{2240,1120,480,120,40}),"exact advertised odds for case "+c);
        }
        Check(correct && found.Count==1000 && FleetPaint.Draw(10,0)==0 && FleetPaint.Draw(-1,4)==0 &&
            FleetPaint.Draw(0,4000)==0 && !FleetPaint.Valid(1001),"40,000 tickets map to 1,000 distinct named finishes");
        var test=new FleetPaint.Record{owner=account};
        Check(test.Award("Pier","sea.123.light.00000001",5,1,5) && test.marks==1 &&
            !test.Award("Pier","sea.123.light.00000001",5,1,0) &&
            test.Award("Pier","sea.123.light.00000002",5,1,4) && test.marks==2,"reward threshold and persist misses");
        Check(test.Open(0,0,out var repeat)==1 && !repeat && test.marks==1 && test.Open(0,0,out repeat)==1 &&
            repeat && test.marks==1 && test.designs.Count==1,"duplicate returns one earned mark");
        Check(test.Open(9,3999,out _)==1000 && test.Open(3,0,out _)==0 && test.marks==0,"final ticket and empty wallet");
        Check(!FleetPaint.Equip(13) && !KeelInventory.Configured && !KeelInventory.Buy(0) && !KeelInventory.Open(0),
            "cannot mount locked design or buy on demo configuration");
        Check(FleetPaint.Save(test) && FleetPaint.Equip(1000),"account can equip earned design");
        FleetPaint.Load("neighbor",Path.ChangeExtension(path,"neighbor"));
        Check(!FleetPaint.Own(1000) && FleetPaint.Balance==1,"separate local identities");
        FleetPaint.Load(account,path);
        Check(FleetPaint.Equipped==1000 && FleetPaint.Balance==0,"independent collection survives reload");
        // Delete a separate disposable voyage through the production delete path.
        // Only the isolated company and a test-only slot are permitted.
        int disposable=-1500000000-UnityEngine.Random.Range(1000,10000000);
        var former=DiveDisplay.SlotKey(disposable);
        PlayerPrefs.SetInt(former+".inventory.used",1);
        PlayerPrefs.SetString(former+".profile.owner","paint-qa");
        Check(DiveDisplay.HasWorld(disposable),"seed a disposable expedition");
        Check(DiveDisplay.DeleteExpedition(disposable,"paint-qa",former),"verified captain can delete");
        PlayerPrefs.DeleteKey(former+".profile.owner");
        FleetPaint.Load(account,path);
        Check(!DiveDisplay.HasWorld(disposable) && DiveDisplay.SlotKey(disposable)!=former &&
            FleetPaint.Equipped==1000 && FleetPaint.Own(1) && FleetPaint.Balance==0,
            "world deletion preserves finishes and cannot regenerate the starter mark");
        File.WriteAllText(path,"{}");
        FleetPaint.Load(account,path);
        Check(FleetPaint.Own(1) && FleetPaint.Own(1000) && FleetPaint.Balance==0,"damaged file falls back without creating currency");
        test.marks=2;test.selected=1000;test.receipt="Shipwright test";
        Check(FleetPaint.Save(test),"record fixture");
        int prize=FleetPaint.Open(1,out _);
        Check(prize>100 && prize<=200 && FleetPaint.Own(prize) && FleetPaint.Balance==1,"real earned case grant");
        var all=new HashSet<Texture2D>();
        var mp=new MaterialPropertyBlock();
        for(int i=1;i<=1000;i++)
        {
            BoatPrefab.Stamp(mp,i,1);
            var t=mp.GetTexture("_Inlay") as Texture2D;
            if(t && t.width==1024 && t.height==512 && t.mipmapCount>1 && !t.isDataSRGB && t.wrapMode==TextureWrapMode.Repeat)all.Add(t);
        }
        Check(all.Count==100,"100 linear engraved plates with mips and relief");
        var vessel=p.Boat;
        var source=vessel.RiggingSource;
        var stock=source.sharedMaterial;
        for(int id=1;id<=1000;id++)
        {
            vessel.HarborPaint(0,id);
            source.GetPropertyBlock(mp);
            if(!mp.GetTexture("_Inlay") || mp.GetVector("_Register").x<=0 || source.sharedMaterial!=stock)
                throw new InvalidOperationException("Hull binding "+id);
        }
        vessel.HarborPaint(0,0);source.GetPropertyBlock(mp);
        Check(mp.GetVector("_Register").x==0 && source.sharedMaterial==stock,"1,000 inlays on one skiff renderer and restore stock");
        using(var studio=new ShipwrightStudio())
        {
            for(int tier=1;tier<=23;tier++)
            {
                bool mesh=vessel.PlateModel(tier,out var hull,out var mats,out var trim);
                Check(mesh && hull && mats.Length>0 && (trim==null?hull.vertexCount:trim.Sum(x=>x.sharedMesh.vertexCount))>300,"model available "+tier);
                if(!mesh)continue;
                for(int designId=1;designId<=1000;designId++)
                {
                    BoatPrefab.Stamp(mp,designId,tier,Math.Max(0,tier-18));
                    var register=mp.GetVector("_Register");
                    if(!mp.GetTexture("_Inlay") || register.x<=0 || (int)register.z!=Math.Max(0,tier-18))
                        throw new InvalidOperationException("Missing transfer "+tier+" "+designId);
                }
                int design=tier==1?1000:tier==2?146:(tier*43)%1000+1;
                var view=(RenderTexture)studio.Show(vessel,design,tier,0,false);
                Check(view && view.width==768,"preview mesh "+tier);
                if(view)Proof(view,"Hull"+tier.ToString("00"));
                if(tier<=5 || tier==18 || tier==23)yield return null;
            }
            Proof((RenderTexture)studio.Show(vessel,1000,18,0,true),"Engraving");
            Check(true,"23,000 material bindings");
            var slate=new Texture2D(768,384,TextureFormat.RGBA32,false);
            ulong Trace(RenderTexture t)
            {
                var savedRT=RenderTexture.active;
                RenderTexture.active=t;
                slate.ReadPixels(new Rect(0,0,768,384),0,0);slate.Apply();
                RenderTexture.active=savedRT;
                var bytes=slate.GetRawTextureData<Color32>();
                ulong sum=0;
                for(int j=0;j<bytes.Length;j+=43)
                {
                    var c=bytes[j];
                    sum+=(ulong)((c.r*13+c.g*17+c.b)*(1+j%499));
                }
                return sum;
            }
            for(int tier=1;tier<=23;tier++)
            {
                int design=1+(tier*79+16)%1000;
                var prints=new HashSet<ulong>();
                for(int lighting=1;lighting<=3;lighting++)
                {
                    var motion=(RenderTexture)studio.Show(vessel,design,tier,lighting==3?5:0,false,lighting);
                    studio.Pose(.68f);
                    var crest=Trace(motion);
                    studio.Pose(2.76f);
                    var trough=Trace(motion);
                    studio.Pose(.68f);
                    Check(crest!=trough && crest==Trace(motion) && prints.Add(crest) && prints.Add(trough),
                        "moving sea, pause and fixed exposure "+tier+"/"+lighting);
                    Proof(motion,"Sea"+tier.ToString("00")+"-"+lighting);
                }
                studio.EndTrial();
                if(tier%4==0)yield return null;
            }
            Destroy(slate);
            Check(FleetPaint.Balance==1 && FleetPaint.Equipped==1000 && source.sharedMaterial==stock,
                "all previews preserve balance, equipment and hull material");
            if(Environment.GetCommandLineArgs().Contains("-seaSweep"))
                yield return MovingPaint(vessel,studio,folder);
            if(Environment.GetCommandLineArgs().Contains("-allFinishes"))
                yield return AllPaint(vessel,studio,folder);
            for(int k=19;k<=23;k++)Proof((RenderTexture)studio.Show(vessel,840+k,k,1,false),"Bow"+k);
        }
        Call(session,"OpenChapter",2,0);Set(session,"listingGroup",1);
        Call(session,"FillLedger");
        var root=(VisualElement)Get(session,"ledger");
        BeginUI(root);
        IEnumerator Snap(string name)
        {
            for(int j=0;j<6;j++)yield return null;
            EndUI("Paint"+name);
            var keys=root.Query<Button>(className:"ink-key").ToList();
            bool ok=keys.Count>0 || name=="Rates";
            foreach(var key in keys)
                if(key.worldBound.width<=0 || key.worldBound.xMax>root.worldBound.xMax+1 || key.worldBound.yMax>root.worldBound.yMax+1)
                    ok=false;
            Check(ok,"visible controls "+name);
        }
        foreach(string tab in new[]{"Cases","Rates","Wallet","Stock","Locker"})
        {
            var kind=Get(session,"paintPage").GetType();
            Call(session,"PaintTab",Enum.Parse(kind,tab));
            var capture=Snap(tab);while(capture.MoveNext())yield return null;
        }
        var page=Get(session,"paintPage").GetType();
        Call(session,"PaintTab",Enum.Parse(page,"Cases"));
        var savedPaint=FleetPaint.Equipped;
        Call(session,"ShipTrial",true);
        foreach(int light in new[]{1,2,3})
        {
            Set(session,"trialLight",light);
            Set(session,"proofTier",light==1?1:light==2?18:22);
            Call(session,"FillLedger");
            var frame=Snap("Weather"+light);while(frame.MoveNext())yield return null;
        }
        Call(session,"ShipTrial",false);
        Check((int)Get(session,"trialLight")==0 && FleetPaint.Equipped==savedPaint && FleetPaint.Balance==1,
            "back from sea trials without applying the preview");
        int chosen=(int)Get(session,"proofId");
        int chest=FleetPaint.Chest(chosen);
        int opens=0;
        Action draw=()=>{opens++;Call(session,"RollPaint",chest,false);};
        Call(session,"ConfirmPaint",1,draw);
        Check(opens==0 && FleetPaint.Balance==1 && (int)Get(session,"paintPending")==1,"confirm before any spend");
        Call(session,"BrowsePaint",1);
        Check((int)Get(session,"paintPending")==0 && FleetPaint.Balance==1,"cancel pending roll when browsing");
        Call(session,"ConfirmPaint",1,draw);
        Call(session,"ConfirmPaint",1,draw);
        int drawId=(int)Get(session,"proofId");
        Check(opens==1 && FleetPaint.Chest(drawId)==chest && FleetPaint.Own(drawId) &&
            FleetPaint.Balance==(drawId==chosen?1:0),"confirmed case awards one owned finish");
        Call(session,"CloseLedger");
        var floor=FindAnyObjectByType<Seafloor>();
        var oldPose=(cam.transform.position,cam.transform.rotation);
        int tested=0,hidden=0,triangles=0;
        // The renderer culls in place. Read the surviving groups here in
        // the editor to measure actual submissions without a runtime counter.
        var close=(Dictionary<BiomeCatalog.Patch,List<Matrix4x4>>)Get(floor,"batches");
        var far=(Dictionary<BiomeCatalog.Patch,List<Matrix4x4>>)Get(floor,"distant");
        var lod=(Dictionary<BiomeCatalog.Patch,Mesh>)Get(floor,"lod");
        var views=new long[96];
        long sent=0,rock=0;
        var rocks=new Dictionary<string,int>();
        void Count(Dictionary<BiomeCatalog.Patch,List<Matrix4x4>> table,bool distant,int shot)
        {
            foreach(var pair in table)
            {
                int count=pair.Value.Count;
                if(count==0)continue;
                var mesh=distant?lod[pair.Key]:pair.Key.mesh;
                long faces=(long)(mesh.GetIndexCount(0)/3)*count;
                views[shot]+=faces;
                sent+=faces;
                if(distant)continue;
                string label=mesh.name;
                if(!label.Contains("Crag") && !label.Contains("Vault"))continue;
                rock+=faces;
                rocks.TryGetValue(label,out int before);
                rocks[label]=before+count;
            }
        }
        for(int shot=0;shot<96;shot++)
        {
            var position=new Vector3((shot/16-3)*12+7,0,40+(shot/48)*23);
            position.y=Seafloor.Height(position)+(shot%2==0?.52f:1.25f);
            cam.transform.SetPositionAndRotation(position,Quaternion.Euler(7.5f,shot*22.5f,0));
            floor.DrawFor(cam);
            Count(close,false,shot);
            Count(far,true,shot);
            tested+=floor.OcclusionTested;
            hidden+=floor.OccludedColonies;
            triangles+=floor.OccludedTriangles;
            if(shot%3==0)yield return null;
        }
        Debug.Log($"PAINT seafloor 96 views tested {tested}, hidden {hidden}, skipped triangles {triangles}");
        Array.Sort(views);
        Debug.Log($"PAINT visible scenery triangles {sent}, median {views[47]}, p95 {views[91]}, peak {views[95]}, near stone {rock}");
        foreach(var pair in rocks)Debug.Log($"PAINT rock {pair.Key} draws {pair.Value}");
        Check(tested>0 && sent>0 && rock>0,"seafloor visibility measured in game");
        cam.transform.SetPositionAndRotation(oldPose.position,oldPose.rotation);
        // The study jumps 17 hulls in one frame. Give the largest vessel open water.
        vessel.transform.position+=vessel.transform.forward*70;
        Physics.SyncTransforms();
        var lights=vessel.GetComponent<BoatLighting>();
        var viewer=(Transform)Get(lights,"viewer");
        var testEye=new GameObject("Deck electrical study").transform;
        testEye.position=vessel.transform.position+Vector3.up*2;
        Set(lights,"viewer",testEye);
        bool switched=vessel.Storage.deckLit;
        int rigs=0;
        for(int tier=1;tier<=18;tier++)
        {
            if(tier>1)Check(vessel.TryUpgradeHull(tier),"live refit "+tier);
            vessel.Storage.deckLit=true;
            Call(lights,"LateUpdate");
            var glow=(MeshRenderer)Get(lights,"glow");
            if(glow)
            {
                rigs++;
                Check(glow.enabled && glow.GetComponent<MeshFilter>().sharedMesh.vertexCount>=4,"deck halo on "+tier);
                vessel.Storage.deckLit=false;
                Call(lights,"LateUpdate");
                Check(!glow.enabled,"deck halo off "+tier);
            }
            vessel.HarborPaint(0,1000);
            foreach(var r in new[]{source,source.transform.parent.Find("Tidefin_LOD1").GetComponent<MeshRenderer>(),
                source.transform.parent.Find("Tidefin_LOD2").GetComponent<MeshRenderer>()})
            {
                r.GetPropertyBlock(mp);
                Check(mp.GetVector("_Register").x>0 && mp.GetTexture("_Inlay"),"retained engraving "+tier+" "+r.name);
            }
            if(tier is 1 or 2 or 10 or 18)
            {
                var t=vessel.transform;
                float len=tier<=2?5.5f:vessel.BowLength+vessel.SternLength;
                VaultFrame("Paint"+tier,t.TransformPoint(len*1.01f,.21f*len,.24f*len),t.TransformPoint(0,.1f*len,0),40);
            }
        }
        foreach(var shader in new[]{stock.shader,Resources.Load<Shader>("Fleet/PrintPlate")})
            Check(shader && shader.isSupported && !ShaderUtil.ShaderHasError(shader),"valid shader "+shader.name);
        Check(rigs==11,"eleven equipped hulls across 18 live refits");
        int fittedBefore=vessel.Storage.propellers;
        vessel.Storage.propellers=2;
        Check(vessel.Installed==2,"paired stern drives supported");
        Call(vessel,"FitDrives",2);
        var rotors=(Transform[])Get(vessel,"screws");
        var fixedMount=rotors[0].parent.Find("Mount");
        var fixedPose=fixedMount.localRotation;
        foreach(var part in new[]{rotors[0],fixedMount})
        {
            var mesh=part.GetComponent<MeshFilter>().sharedMesh;
            Check(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0) &&
                  mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent),"machining coordinates "+part.name);
            var finishes=part.GetComponent<MeshRenderer>().sharedMaterials;
            Check(finishes.Any(m=>m.GetFloat("_Drive")>.5f) &&
                finishes.All(m=>m.shader.isSupported && !ShaderUtil.ShaderHasError(m.shader)),"machined finish "+part.name);
        }
        VaultFrame("Drive",rotors[0].TransformPoint(-.75f,.22f,-1.61f),rotors[0].position,42);
        var left=rotors[0].localRotation;
        var right=rotors[1].localRotation;
        Set(vessel,"spin",.41f);
        Call(vessel,"LateUpdate");
        var da=(Quaternion.Inverse(left)*rotors[0].localRotation)*Vector3.right;
        var db=(Quaternion.Inverse(right)*rotors[1].localRotation)*Vector3.right;
        Check(Mathf.Abs(da.y)>.0001f && Mathf.Abs(da.y+db.y)<.0001f && fixedMount.localRotation==fixedPose,
            "opposed blade rotation with stationary duct");
        vessel.Storage.propellers=fittedBefore;
        Call(vessel,"FitDrives",vessel.Installed);
        vessel.Storage.deckLit=switched;
        Set(lights,"viewer",viewer);
        Destroy(testEye.gameObject);
        Debug.Log("PAINT completed 23 hulls, 69 moving exposures and 8 shop pages, issues "+failures);
        void Proof(RenderTexture view,string file)
        {
            var before=RenderTexture.active;RenderTexture.active=view;
            var img=new Texture2D(view.width,view.height,TextureFormat.RGBA32,false);
            img.ReadPixels(new Rect(0,0,view.width,view.height),0,0);img.Apply();
            var pixels=img.GetPixels32();
            Check(pixels.Count(c=>c.a>128)>500 && pixels.Count(c=>c.r>248 && c.g<5 && c.b>248)<25,"proof pixels "+file);
            File.WriteAllBytes(Path.Combine(folder,file+".png"),img.EncodeToPNG());
            RenderTexture.active=before;Destroy(img);
        }
    }
}
#endif

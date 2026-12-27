#if UNITY_EDITOR
using System;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.UIElements;

// Copy into the disposable HousingCheck project only. No Steam calls, world
// slots, real account IDs or production ownership flags are involved.
public partial class HousingCheck
{
    sealed class ShelfIdentity : IHarborPass
    {
        internal ulong current,reported,switchTo;
        internal DockRight state=DockRight.Active;
        internal int allowedPack;
        public ulong Observer=>current;
        public DockRight Read(int pack,out ulong user)
        {
            user=reported;
            if(switchTo!=0){current=switchTo;switchTo=0;}
            return pack==allowedPack?state:DockRight.Absent;
        }
    }

    void VerifyOwnership()
    {
        if(Application.companyName!="UnchartedIsolatedQA")throw new Exception("Disposable QA profile required");
        ulong first=(ulong)UnityEngine.Random.Range(200000000,300000000),second=first+1;
        var test=new ShelfIdentity{current=first,reported=first};
        var shelf=new TidalShelf(test);
        string key=TidalShelf.Root(first,0)+"voyage";
        string previous=key+".previous";
        string notes=TidalShelf.Root(first,1)+"notes";
        string a=TidalShelf.Root(first,0)+"design0",b=TidalShelf.Root(second,0)+"design0";
        string[] scratch={key,previous,notes,TidalShelf.Root(first,1)+"sketches",a,b};
        foreach(string item in scratch)
            if(PlayerPrefs.HasKey(item))throw new Exception("Expected a fresh synthetic account");
        try
        {
            Check(shelf.Campaign(0,out var firstUser,out _)==CampaignRead.Empty && firstUser==first,
                "verified owner starts with no local campaign");
            Check(shelf.Begin(1,false,0,out var other)==null && other==0 &&
                !shelf.Plan(1,0,out _,14) && shelf.Begin(1,true,0,out _)!=null,
                "owning one expansion leaves the other nine as trials");
            var demo=shelf.Begin(0,true,4,out var guest);
            Check(guest==0 && shelf.Permit(demo,guest) && !shelf.Permit(demo,first) &&
                !shelf.Save(demo,first) && !PlayerPrefs.HasKey(key),"trials never become owner campaigns");
            var voyage=shelf.Begin(0,false,16,out var owner);
            Check(owner==first && voyage.Act(1,true) && shelf.Save(voyage,first) &&
                shelf.Plan(0,0,out _,16,first),"first owner checkpoint and design");
            string valid=PlayerPrefs.GetString(key);
            Check(voyage.Act(0,true) && shelf.Save(voyage,owner) && PlayerPrefs.GetString(previous)==valid &&
                shelf.Save(voyage,owner) && PlayerPrefs.GetString(previous)==valid,
                "repeating a save never evicts the last distinct checkpoint");
            string latest=PlayerPrefs.GetString(key);
            test.switchTo=second;
            Check(shelf.Check(0,out var stale)==DockRight.Unavailable && stale==0 &&
                !shelf.Save(voyage,first) && !shelf.Plan(0,0,out _,3,first) &&
                shelf.Restore(0,out _)==null && PlayerPrefs.GetString(key)==latest,
                "license results spanning account changes cannot read or overwrite either library");
            test.reported=second;
            Check(!shelf.Permit(voyage,first) && !shelf.Plan(0,0,out _,16,first) &&
                !PlayerPrefs.HasKey(b) && shelf.Plan(0,0,out _,21,second),
                "second verified owner cannot save a design from the previous owner's open panel");
            test.current=test.reported=0;
            Check(shelf.Check(0,out _)==DockRight.Unavailable && !shelf.Plan(0,0,out _) &&
                shelf.Restore(0,out _)==null,"an active reply with no account grants nothing");
            test.current=test.reported=first;

            // An unreadable primary must not be mistaken for a fresh campaign.
            PlayerPrefs.SetString(key,new string('x',4097));
            Check(shelf.Campaign(0,out _,out var prior)==CampaignRead.Previous &&
                prior.version==voyage.version-1 && shelf.Restore(0,out _).version==prior.version &&
                PlayerPrefs.GetString(key).Length==4097,"repeated recovery reads leave both copies alone");
            test.state=DockRight.Absent;
            Check(shelf.Restore(0,out _)==null && !shelf.Save(prior,owner) &&
                PlayerPrefs.GetString(previous)==valid,"a backup cannot restore a revoked license");
            test.state=DockRight.Active;
            Check(prior.Act(2,true) && shelf.Save(prior,owner) && shelf.Restore(0,out _).third==1 &&
                PlayerPrefs.GetString(previous)==valid,"a resumed checkpoint can advance after reactivation");

            var root=new VisualElement();
            using(var cabin=new ExpansionCabin(root,transform,test,null))
            {
                var launch=(Button)Get(cabin,"launch");
                var recipe=(TextField)Get(cabin,"recipe");
                Call(cabin,"LoadPlan");
                Check(recipe.value==TidalShelf.Export(0,16) && launch.text=="Continue",
                    "first design slot loads directly alongside its separate campaign");
                Set(cabin,"model",2);
                Call(cabin,"SavePlan");
                Check(PlayerPrefs.GetInt(a)==16,"a replacement waits for explicit confirmation");
                test.current=test.reported=second;
                Call(cabin,"SavePlan");
                Check(PlayerPrefs.GetInt(a)==16 && PlayerPrefs.GetInt(b)==21 && recipe.value==TidalShelf.Export(0,0) &&
                    launch.text=="Start" && (int)Get(cabin,"replacing")==-1,
                    "stale confirmation resets the preview and never writes to the next owner's plan");
                Call(cabin,"LoadPlan");
                Check(recipe.value==TidalShelf.Export(0,21),"second account opens its own first slot");
                test.current=test.reported=first;
                Set(cabin,"next",0f);cabin.Tick();
                Check(recipe.value==TidalShelf.Export(0,0) && (int)Get(cabin,"model")==0 &&
                    launch.text=="Continue","browsing the shelf refreshes account state with no click");
                Call(cabin,"Begin",false);
                Check(Get(cabin,"playing") is PackRun{trial:false,model:16},"owner resumes the recovered campaign");
                test.state=DockRight.Install;
                Set(cabin,"next",0f);cabin.Tick();
                Check(Get(cabin,"playing") is PackRun{trial:true} && launch.text=="Install in Steam" &&
                    !launch.enabledSelf && PlayerPrefs.GetInt(a)==16,"missing installation returns to preview without erasure");
                test.state=DockRight.Active;
                Set(cabin,"next",0f);cabin.Tick();
                Check(launch.enabledSelf && launch.text=="Continue","revalidated ownership updates an open shelf");
                PlayerPrefs.SetString(key,JsonUtility.ToJson(demo));
                PlayerPrefs.SetString(previous,"{}");
                cabin.Select(0);
                Call(cabin,"Begin",false);
                Check(!launch.enabledSelf && launch.text=="Save unavailable" &&
                    Get(cabin,"playing") is PackRun{trial:true} && !shelf.Save(voyage,first) &&
                    PlayerPrefs.GetString(key)==JsonUtility.ToJson(demo) && PlayerPrefs.GetString(previous)=="{}",
                    "two unreadable records disable start and preserve both copies");
                Call(cabin,"Begin",true);
                Check(Get(cabin,"playing") is PackRun{trial:true} &&
                    ((Button)Get(cabin,"trial")).text=="End voyage","damaged campaign leaves the trial playable");
            }

            // A guest can witness an event without receiving the host's rights.
            test.allowedPack=1;
            var migration=shelf.Begin(1,false,4,out _);
            var journal=new TidalShelf.Watch(shelf,migration);
            test.current=test.reported=second;
            migration.Act(migration.Good,false);
            Check(!journal.Observe(migration),"changing accounts ends the previous wildlife observer");
            test.current=test.reported=first;
            migration.Act(3,false);
            Check(migration.leg==1 && !journal.Observe(migration) && !PlayerPrefs.HasKey(notes),
                "returning to that account cannot retroactively claim a different visitor's observation");

            var old=shelf.Begin(1,false,4,out _);
            old.visited=old.wildStudies=1;
            test.state=DockRight.Absent;
            var witness=new TidalShelf.Watch(shelf,migration);
            Check(!witness.Observe(migration) && shelf.Pages(first)==0 && shelf.Studies(first)==0,
                "joining a wildlife campaign never imports the owner's earlier pages");
            migration.Act(3,false);migration.Act(3,false);
            migration.Act(migration.Good,false);migration.Act(4,false);
            int studied=migration.LastObservation;
            int mark=1<<studied;
            Check(migration.leg==2 && migration.LastStudy && witness.Observe(migration) && !witness.Observe(migration) &&
                shelf.Pages(first)==mark && shelf.Studies(first)==mark && !shelf.Permit(migration,first),
                "witnessing the fanned bed adds one page and sketch without granting host rights");
            var older=new TidalShelf.Watch(shelf,old);
            old.Act(old.Good,false);old.Act(3,false);
            Check(old.HasStudy(0) && !old.LastStudy && older.Observe(old) &&
                shelf.Pages(first)==(1|mark) && shelf.Studies(first)==mark,
                "a regular sighting never imports a host's archived behaviour sketch");
            var repeat=new TidalShelf.Watch(shelf,old);
            old.Act(3,false);old.Act(3,false);old.Act(old.Good,false);old.Act(4,false);
            Check(old.LastObservation==studied && !repeat.Observe(old) && shelf.Studies(first)==mark,
                "repeating a study keeps one personal entry");
            using(var fieldGuide=new ExpansionCabin(root,transform,test,null))
            {
                fieldGuide.Select(1);
                Call(fieldGuide,"ChangeView");
                var local=(PackRun)Get(fieldGuide,"playing");
                Check(local.Sane && local.trial && local.HasStudy(studied) && !local.HasStudy(0) &&
                    local.StudyCount==1 && local.WildCount==2 && !((Button)Get(fieldGuide,"launch")).enabledSelf,
                    "unlicensed guest can reopen only their own pages and sketches at the title");
                test.current=test.reported=second;
                Set(fieldGuide,"next",0f);fieldGuide.Tick();
                Check(!(bool)Get(fieldGuide,"atlas") && shelf.Studies(first)==0 &&
                    ((PackRun)Get(fieldGuide,"playing")).StudyCount==0,"switching accounts closes the sketch reader");
            }
        }
        finally
        {
            foreach(string item in scratch)PlayerPrefs.DeleteKey(item);
            PlayerPrefs.Save();
        }
    }
}
#endif

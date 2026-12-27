#if UNITY_EDITOR
using System;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.UIElements;

public partial class HousingCheck
{
    void VerifyTownCrew()
    {
        if(Application.companyName!="UnchartedIsolatedQA")throw new Exception("Disposable QA profile required");
        var account=new DockFixture{account=(ulong)UnityEngine.Random.Range(400000000,457000000)};
        var shelf=new TidalShelf(account);
        string key=TidalShelf.Root(account.account,0)+"voyage";
        if(PlayerPrefs.HasKey(key) || PlayerPrefs.HasKey(key+".previous"))throw new Exception("Expected a fresh town");
        bool Propose(PackRun town,int job)
        {
            if(!town.Act(4,false) || !town.Act(job-1,false))return false;
            int revision=town.version;
            return !town.Act(3,false) && !town.Act(3,false) && town.version==revision && town.Parcel==0 &&
                town.Act(3,true) && town.Parcel==job && !town.Council;
        }
        bool Span(PackRun town,int lane)
        {
            for(int i=0;i<3 && town.third!=lane;i++)if(!town.Act(2,false))return false;
            return town.third==lane;
        }
        bool Prepare(PackRun town)
        {
            if(town.second==0 && !town.Act(1,false))return false;
            for(int i=0;i<3 && town.List!=0;i++)if(!town.Act(0,false))return false;
            return town.List==0 && Span(town,town.Parcel==2?town.RelayLane:town.Channel) &&
                town.Act(4,false) && town.Loaded && town.Sane && town.SafeSpan(town.third);
        }
        bool Settle(PackRun town)
        {
            for(int i=0;i<75 && town.phase!=2;i++)if(!town.Act(NextStep(town),false))return false;
            return town.phase==2 && !town.Act(0,false) && town.Act(0,true) && town.done && town.Sane;
        }
        try
        {
            var civic=shelf.Begin(0,false,0,out var owner);
            Check(civic.Act(4,false) && civic.Act(1,false) && civic.Act(4,true) && !civic.Council &&
                civic.Parcel==0 && civic.journal==0,"cancelling a civic proposal leaves the workshop empty");
            Check(Propose(civic,1),"only the captain can confirm a proposal including repeat attempts by a guest");
            Check(civic.Act(4,false) && !civic.Loaded && civic.misses==1 && civic.SafeSteps==0,
                "watering open trays cannot advance the project");
            Check(Prepare(civic) && civic.RainTank && civic.Act(1,false) && !civic.RainTank && !civic.Loaded,
                "unfurling after watering dries the pending load");
            Check(Prepare(civic) && Span(civic,civic.RelayLane) && civic.Act(3,false) &&
                civic.leg==0 && civic.SafeSteps==0 && civic.Loaded,"failed footfalls do not consume or advance a parcel");
            Check(Span(civic,civic.Channel) && civic.Act(3,false) && civic.SafeSteps==1 &&
                !civic.Loaded && !civic.RainTank && shelf.Save(civic,owner),"safe step banks one tray and consumes its ballast");
            civic=shelf.Restore(0,out owner);
            Check(civic is {Parcel:1,SafeSteps:1,Loaded:false} && Prepare(civic) && civic.Act(3,false) &&
                civic.SafeSteps==2 && !civic.Act(4,false),"work resumes once and cannot exceed two successful steps");
            Check(Settle(civic) && civic.RainTank && civic.Workshop==1 && civic.Deliveries==1 &&
                civic.Parcel==0 && civic.SafeSteps==0,"signing the lease fits the reservoir exactly once");
            Check(civic.Act(0,true) && civic.RainTank && civic.round==1,"workshop travels to the next settlement");
            civic.Act(1,false);
            for(int i=0;i<3 && Math.Abs(civic.List)!=1;i++)civic.Act(0,false);
            Check(Math.Abs(civic.List)==1 && civic.Steady && Span(civic,civic.Channel) &&
                civic.Act(3,false) && civic.leg==1,"the fitted tank steadies an eight-degree list on stilt legs");
            for(int i=0;i<70 && civic.leg<civic.Span-1;i++)civic.Act(NextStep(civic),false);
            Check(civic.leg==civic.Span-1 && Propose(civic,2) && !civic.MailLine && Prepare(civic) &&
                civic.MailLine && civic.third==civic.RelayLane,"the mail beam opens a normally unavailable span");
            Check(civic.Act(3,false) && Settle(civic) && civic.SafeSteps==1 && civic.RainTank &&
                !civic.MailLine && civic.Deliveries==1 && shelf.Save(civic,owner),
                "unfinished mail remains aboard without replacing the old workshop");
            civic=shelf.Restore(0,out owner);
            Check(civic.Act(0,true) && civic.SafeSteps==1 && Prepare(civic) && civic.Act(3,false) &&
                Settle(civic) && civic.Workshop==2 && !civic.RainTank && civic.Deliveries==2,
                "finishing the second project in another crossing replaces the workshop and retains both stamps");
            Check(civic.Act(0,true) && civic.SafeSpan(civic.RelayLane) && civic.MailLine &&
                shelf.Save(civic,owner) && shelf.Restore(0,out _) is {Workshop:2,Deliveries:2},
                "a restored town remembers its new mail line");
            var damaged=shelf.Begin(0,true,1,out _);
            damaged.journal=1<<13;
            Check(!damaged.Sane,"reject a loaded stall with no project");
            damaged.journal=1<<14;
            Check(!damaged.Sane,"reject a workshop without a matching delivery");
            damaged.journal=3<<9;
            Check(!damaged.Sane,"reject unknown cargo");
            bool every=true;
            for(int model=0;model<27;model++)for(int job=1;job<=2;job++)
            {
                var trial=shelf.Begin(0,true,model,out _);
                every&=Propose(trial,job) && Prepare(trial) && trial.Act(3,false) &&
                    Prepare(trial) && trial.Act(3,false) && Settle(trial) && trial.Workshop==job &&
                    trial.Deliveries==1 && trial.Act(0,true) && trial.Workshop==0 && trial.Parcel==0 &&
                    trial.Deliveries==0 && trial.journal==0 && trial.Sane;
            }
            Check(every,"both deliveries work in all 27 trial designs and clear on replay");

            using var cabin=new ExpansionCabin(new VisualElement(),transform,null,null);
            Call(cabin,"Begin",true);
            var play=(PackRun)Get(cabin,"playing");
            var vista=(CoopSession.PackVista)Get(cabin,"scene");
            var trays=(Transform[])Get(vista,"coralTrays");
            var flags=(Transform[])Get(vista,"dispatches");
            var reservoir=(Transform)Get(vista,"rainVessel");
            var relay=(Transform)Get(vista,"relayFlag");
            Call(cabin,"Drive",4);Call(cabin,"Drive",0);vista.Draw(play,0);
            Check(play.Council && trays[0].gameObject.activeInHierarchy && !flags[0].gameObject.activeInHierarchy,
                "proposal shows the two nursery vessels at the fourth stall");
            Call(cabin,"Drive",1);vista.Draw(play,0);
            Check(flags[1].gameObject.activeInHierarchy && !trays[1].gameObject.activeInHierarchy,
                "changing proposal previews the dispatch flags");
            Call(cabin,"Drive",3);vista.Draw(play,0);
            float pending=flags[0].localScale.x;
            vista.WalkDeck(true);
            Check(!vista.AtStation(play,4) && vista.AtStation(play,3),"telegraph cannot remotely operate the dispatch stall");
            for(int i=0;i<7;i++)vista.MoveOnDeck(Vector2.down,0,0,.1f);
            Check(vista.AtStation(play,4) && !vista.AtStation(play,3),"the promenade reaches the project without moving the telegraph");
            vista.WalkDeck(false);
            Check(Prepare(play) && play.Act(3,false),"crew loads and takes the relay span");
            vista.Draw(play,0);
            Check(flags[0].localScale.x>pending && flags[1].localScale.x==pending,
                "one successful delivery step is visible at the physical stall");
            Check(Prepare(play) && play.Act(3,false) && Settle(play),"finish the title trial with the relay");
            vista.Draw(play,0);
            Check(relay.gameObject.activeInHierarchy && !reservoir.gameObject.activeInHierarchy &&
                !flags[0].gameObject.activeInHierarchy,"a completed mail line moves aft and clears the stall");
        }
        finally
        {
            PlayerPrefs.DeleteKey(key);
            PlayerPrefs.DeleteKey(key+".previous");
            PlayerPrefs.Save();
        }
    }
}
#endif

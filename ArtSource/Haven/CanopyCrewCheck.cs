#if UNITY_EDITOR
using System;
using BelowTheSurface.Multiplayer;
using UnityEngine;

public partial class HousingCheck
{
    // Use the actual trip controls throughout. No live shelf or account is
    // needed. Checkpoint halfway through each optional route, then finish
    // on the reconstructed trip with a different crew member at the helm.
    void VerifyCanopyCampaigns()
    {
        PackRun Start(int game,int model,bool trial)=>new PackRun{game=game,model=model,trial=trial,version=1,seed=31+game*83+model*7};
        void Require(PackRun r,bool ok,string action)
        {
            if(!ok)throw new InvalidOperationException("Canopy "+r.game+"/"+r.model+" "+(r.trial?"trial":"career")+
                " leg "+r.leg+", phase "+r.phase+", step "+r.version+" "+action+"   "+r.Report);
        }
        PackRun Reload(PackRun r)
        {
            string save=JsonUtility.ToJson(r);
            var copy=JsonUtility.FromJson<PackRun>(save);
            Require(r,save.Length<=4096 && copy.Sane && JsonUtility.ToJson(copy)==save,"checkpoint");
            if(!r.trial)
            {
                var world=copy.WorldCheckpoint();
                Require(r,world!=null && world.Sane && world!=copy && JsonUtility.ToJson(world)==save,"world checkpoint");
            }
            return copy;
        }
        void Step(PackRun r,int key,bool owner=false)
        {
            int version=r.version;
            Require(r,r.Act(key,owner) && r.Sane && r.version==version+1,"button "+key);
        }
        void Deny(PackRun r,int key)
        {
            string save=JsonUtility.ToJson(r);
            Require(r,!r.Act(key,false) && JsonUtility.ToJson(r)==save,"guest control "+key);
        }
        void Sail(PackRun r,Func<bool> arrived)
        {
            for(int i=0;i<110 && !arrived();i++)Step(r,NextStep(r),true);
            Require(r,arrived(),"ordinary passage stalled");
        }
        int aids=0,paths=0,returns=0;
        for(int design=0;design<54;design++)
        for(int side=0;side<2;side++)
        {
            var r=Start(0,design%27,design>=27);
            Sail(r,()=>r.phase==1);
            int start=r.score,quay=r.Landing,aid=quay*2+side+1;
            Step(r,1-side);Step(r,1);Deny(r,4);Step(r,4,true);
            Require(r,r.boatParty==0 && r.score==start,"recall");
            Step(r,side);
            bool loaded=false;
            for(int i=0;i<25 && r.Rowing;i++)
            {
                if(!loaded && r.boatReach==3){r=Reload(r);loaded=true;}
                if(!r.CanRow)
                {
                    int before=r.boatReach,lost=r.misses;
                    Step(r,3);
                    Require(r,r.boatReach==before && r.misses==lost+1,"through obstruction");
                }
                int target=r.FerryGoal;
                Step(r,target>=0 && r.boatLane!=target?r.boatLane<target?2:0:r.CanRow?3:1,loaded);
            }
            Require(r,loaded && r.AtQuay && r.score==start+(r.boatStrokes<=12?20:12),"six crossings");
            Deny(r,side);Step(r,4);Deny(r,1-side);Step(r,1-side,true);
            Require(r,r.done && r.charters==1<<(quay*2+1-side) && r.shoreHelp==(r.trial?0:aid),"rival lease");
            Step(r,0,true);
            if(r.trial)Require(r,r.shoreHelp==0 && r.charters==0,"trial market reset");
            else
            {
                aids|=1<<(aid-1);
                if(aid==2){Step(r,4);Step(r,0);Step(r,3,true);}
                if(aid==6){Step(r,1);for(int i=0;i<3 && Math.Abs(r.List)!=1;i++)Step(r,0);}
                Require(r,aid switch{1=>r.Sheltered,2=>r.RainTank,3=>r.SafeSpan((r.Channel+1)%3),
                    4=>r.SafeSpan(r.RelayLane),5=>r.LowPass,_=>Math.Abs(r.List)==1 && r.Steady},"next crossing");
                Sail(r,()=>r.done);
                Require(r,r.shoreHelp==0,"expired assistance");
            }
        }
        Check(aids==63,"launch rescue in all three towns, rival leases and six temporary crew benefits");

        for(int design=0;design<54;design++)
        for(int path=0;path<3;path++)
        for(int side=0;side<2;side++)
        {
            var r=Start(1,design%27,design>=27);
            for(int i=0;i<path;i++)Step(r,4);
            Sail(r,()=>r.leg==1);
            Step(r,3);Step(r,3);Step(r,r.Good);Step(r,4);
            Require(r,r.CalfOffer && r.SplitCall,"calf offer");
            int start=r.score;
            Step(r,4);Step(r,3);Step(r,3);
            Require(r,r.CalfOffer && r.score==start,"leave search");
            Step(r,4);
            int a=r.CalfTarget,b;
            void Echo()
            {
                Step(r,3);
                int ledge=r.calfLeg;
                Step(r,(r.CalfTarget+1)%3);Step(r,4);
                Require(r,r.calfLeg==ledge,"missed ledge");
                Step(r,r.CalfTarget);Step(r,4);
            }
            Echo();b=r.CalfTarget;Echo();
            Step(r,2*side);
            r=Reload(r);
            Require(r,r.CalfTarget==(side==0?b:2-b),"far ledge");
            Echo();
            Require(r,r.CalfTarget==(side==0?a:2-a),"near ledge");
            Echo();
            Require(r,r.calfLeg==6 && !r.SplitCall,"clear reply");
            Step(r,r.Good);Step(r,4);
            int receipt=r.trial?0:1<<(path*2+side);
            Require(r,r.leg==3 && r.LastStudy && r.score==start+28 && r.calfBook==receipt,"escort credit");
            paths|=receipt;
            if(!r.trial)
            {
                for(int i=0;i<path;i++)Step(r,4);
                Require(r,r.RimCut==(side==1 && path>0),"wall changes the return");
                Sail(r,()=>r.done);
            }
            Step(r,0,true);
            Require(r,r.calfLeg==0 && r.calfPass==0 && r.calfBook==receipt,"escort replay");
        }
        Check(paths==63,"lost calf, both reflected ledges, six route records and the returning cuttlefish");

        for(int design=0;design<54;design++)
        for(int plan=0;plan<8;plan++)
        {
            var r=Start(2,design%27,design>=27);
            Sail(r,()=>r.phase==2);
            Step(r,3);
            Step(r,r.LostBank(0));
            Require(r,r.lineStage==1 && r.misses==1,"blind lamp");
            Step(r,(r.LostBank(0)+1)%3);Step(r,3);
            Require(r,r.lineStage==1 && r.lineCode==0,"replot");
            int[] route=new int[3];
            for(int i=0;i<3;i++)
            {
                route[i]=(r.LostBank(i)+1+((plan>>i)&1))%3;
                Step(r,route[i]);
            }
            Sail(r,()=>r.phase==4);
            r=Reload(r);
            int cargo=r.strata,before=r.score;
            Require(r,cargo!=0 && r.ReturningLine,"return with core");
            Deny(r,route[2]);Deny(r,4);
            if(plan==0)
            {
                var cut=Reload(r);
                Step(cut,4,true);Step(cut,3,true);
                Require(cut,cut.strata==cargo && cut.lineBook==0 && cut.leg==1,"emergency return");
            }
            Step(r,(route[2]+1)%3,true);Step(r,3,true);
            Require(r,r.lineStage==5 && r.lineHint && r.Guide().Contains(PackRun.Water[route[2]]),"distress signal");
            for(int i=2;i>=0;i--)Step(r,route[i],true);
            int receipt=r.trial?0:1<<(3*r.crater+route[0]);
            Require(r,!r.lineHint && r.lineStage==8 && r.lineBook==receipt && r.score==before+18,"squall credit");
            int now=r.NextSpout;
            Step(r,0,true);int dawn=r.NextSpout;
            Step(r,0,true);int dusk=r.NextSpout;
            Require(r,now!=dawn && now!=dusk && dawn!=dusk,"three forecasts");
            Step(r,3,true);
            Require(r,r.skyShift==2 && r.Vortex==dusk && r.strata==cargo,"dusk departure");
            Sail(r,()=>r.done);
            Step(r,0,true);
            Require(r,r.skyShift==0 && r.lineStage==0 && r.lineCode==0 && r.lineBook==receipt,"storm replay");
            returns++;
        }
        Check(returns==432,"storm lamps across all eight routes and 27 airships, safe cutaway and dusk prediction");

        var damaged=Start(0,0,false);
        damaged.boatParty=1;
        bool guards=!damaged.Sane;
        damaged=Start(1,1,false);
        damaged.calfLeg=4;
        damaged.calfPass=2;
        guards&=!damaged.Sane;
        damaged=Start(2,2,false);
        Sail(damaged,()=>damaged.phase==2);
        Step(damaged,3);
        damaged.lineCode=damaged.LostBank(0);
        damaged.lineStage=2;
        guards&=!damaged.Sane;
        damaged=Start(2,2,true);
        damaged.lineHint=true;
        guards&=!damaged.Sane;
        Check(guards,"reject off-site launches, misplaced escorts, blind lamp records and premature return hints");
    }

    // A separate practice cabin exercises the station checks which Act alone
    // cannot cover. All three runs are trials and use the visible controls.
    System.Collections.IEnumerator CanopyFrames(UnityEngine.UIElements.VisualElement root,Transform mount)
    {
        using var cabin=new BelowTheSurface.Player.ExpansionCabin(root,mount,null,null);
        for(int game=0;game<3;game++)
        {
            cabin.Select(game);
            Call(cabin,"Begin",true);
            var trip=(PackRun)Get(cabin,"playing");
            var stage=(CoopSession.PackVista)Get(cabin,"scene");
            var controls=(UnityEngine.UIElements.Button[])Get(cabin,"actions");
            void Press(int key)
            {
                int old=trip.version;
                Call(cabin,"Drive",key);
                if(!trip.Sane || trip.version!=old+1)
                    throw new InvalidOperationException("Cabin "+game+" rejected "+key+" at "+trip.Status());
            }
            void To(Func<bool> ready)
            {
                for(int i=0;!ready() && i<50;i++)Press(NextStep(trip));
                if(!ready())throw new InvalidOperationException("Cabin stalled at "+trip.Status());
            }
            System.Collections.IEnumerator Frame(string name)
            {
                for(int i=0;i<18;i++)stage.Draw(trip,.1f);
                for(int i=0;i<6;i++){cabin.Tick();yield return null;}
                EndUI(name);
            }
            if(game==0)
            {
                To(()=>trip.phase==1);
                Call(cabin,"ChangeView");
                Check(stage.Walking && !stage.AtStation(trip,0),"launch controls require the bow when walking");
                for(int i=0;i<25;i++)stage.MoveOnDeck(Vector2.up,i==0?180:0,i==0?13:0,.1f);
                Press(1);
                for(int i=0;!trip.CanRow && i<3;i++)Press(1);
                Press(3);
                yield return Frame("LaunchChart");
                Check(trip.boatReach==1 && controls[3].enabledInHierarchy &&
                    ((Transform)Get(stage,"ferryBoard")).gameObject.activeInHierarchy,"working launch chart at the bow");
                Press(4);
                stage.Draw(trip,.1f);
                Check(!((Transform)Get(stage,"ferryBoard")).gameObject.activeSelf,"recalling launch folds its chart");
            }
            else if(game==1)
            {
                To(()=>trip.CalfOffer);
                stage.Swim(trip,true);
                void SwimTo(Vector2 target)
                {
                    for(int i=0;i<90 && !stage.InReach(trip);i++)
                        stage.Paddle(trip,target-(Vector2)Get(stage,"position"),.056f);
                    for(int i=0;i<8;i++)stage.Paddle(trip,Vector2.zero,.056f);
                    Check(stage.InReach(trip) && stage.AtStation(trip,4),"swim to calf signal "+trip.calfLeg);
                }
                SwimTo(new Vector2(0,.16f));Press(4);Press(3);Press(trip.CalfTarget);
                SwimTo(new Vector2((trip.CalfTarget-1)*1.742f,.39f));
                yield return Frame("CalfLedge");
                Press(4);
                stage.Swim(trip,false);
                Press(3);Press(trip.CalfTarget);Press(4);Press(2);Press(3);
                yield return Frame("CalfEscort");
                Check(trip.calfLeg==4 && trip.calfPass==2 && ActionCaption(controls[4])=="Lead","wall escort from the swim view");
            }
            else
            {
                To(()=>trip.phase==2);
                Press(3);
                for(int i=0;i<2;i++)Press((trip.LostBank(i)+i+1)%3);
                yield return Frame("StormLamps");
                var lamps=(Transform[])Get(stage,"guideBuoys");
                Check(lamps[0].gameObject.activeInHierarchy && lamps[1].gameObject.activeInHierarchy &&
                    !lamps[2].gameObject.activeSelf,"outbound storm lamps match plotted route");
                Press((trip.LostBank(2)+1)%3);
                To(()=>trip.ReturningLine);
                stage.Draw(trip,.1f);
                Check(!lamps[0].gameObject.activeSelf && !lamps[1].gameObject.activeSelf &&
                    !lamps[2].gameObject.activeSelf,"storm hides all three bearings");
                Press(trip.LineMark(2));Press(3);
                yield return Frame("SquallReturn");
                Check(!lamps[0].gameObject.activeSelf && lamps[1].gameObject.activeInHierarchy &&
                    lamps[2].gameObject.activeInHierarchy,"signal reveals only the next lamp");
            }
        }
    }
}
#endif

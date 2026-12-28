#if UNITY_EDITOR
using System;
using System.Text;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;

public partial class HousingCheck
{
    void VerifySideCurrents()
    {
        T Reload<T>(T x)=>JsonUtility.FromJson<T>(JsonUtility.ToJson(x));
        var host=new HarborLog();
        var visitor=new HarborLog();
        var plot=new DivePlot{bed=new Vector3(74,-31,344),seed=4473,kind=1,flood=7,revision=89};
        var log=visitor.Offing;
        const long ms=1800000000000L;
        Check(log.ActiveLaw==0 && !log.SetLaw(-1) && !log.SetLaw(4) && !log.SetLaw(0),
            "old worlds default to ordinary water, invalid laws refused");
        for(int law=1;law<=3;law++)
        {
            Check(log.SetLaw(law) && !log.SetLaw(law),"one explicit law");
            for(int site=0;site<3;site++)
            {
                plot.seed=1900+site;
                var approach=law==1?Vector3.down:law==2?Vector3.back:Vector3.left;
                var trace=log.Shoal(Vector3.zero,0);
                Check(log.SampleLaw(plot,site,false,Vector3.left,0,ms) && !log.SampleLaw(plot,site,false,Vector3.left,0,ms),
                    "stale tool switch rejected");
                log=Reload(log);
                Check(log.ActiveLaw==law && log.Studying(plot) && log.Progress(plot,ms+3100)==1 &&
                    log.Shoal(Vector3.zero,1)!=trace && !log.SampleLaw(plot,site,true,approach,0,ms+750) &&
                    !log.SampleLaw(plot,site,true,approach,1.7f,ms+4000) &&
                    !log.SampleLaw(plot,site,true,Vector3.up*5,0,ms+4000) &&
                    log.SampleLaw(plot,site,true,approach,0,ms+4000) &&
                    !log.SampleLaw(plot,site,true,approach,0,ms+4000),"study survives reload, no duplicate");
            }
        }
        Check(log.lawStudies==511 && log.SetLaw(0) && log.ActiveLaw==0 && log.lawStudies==511 &&
            host.Offing.ActiveLaw==0 && host.Offing.lawStudies==0 && plot.revision==89,"private records stay on reset");
        var field=new CurrentStudy();
        int misses=0;
        for(int law=1;law<=3;law++)
        for(int cycle=0;cycle<9;cycle++)
        {
            const int world=4891;
            var buoy=new Vector3(134,0,282);
            Check(field.Launch(0,world,buoy,ms,965,null) && field.Rule==0 && field.trigger==0,
                "a fresh cast never inherits law gear");
            field.fieldLaw=law;
            long now=ms+19400;
            var target=field.Rendezvous;
            var first=field.Path(2,5);
            var second=field.Path(2,7);
            var next=field.Path(2,4);
            Check(law==1?second.y>first.y+1:law==2?second==first:Vector3.Dot(second-first,first-next)<0,
                "the keel lifts, shade stops and bell reverses a live probe");
            for(int i=0;i<3;i++)
                if(!field.Act(105,i,world,field.Path(i,18),now))throw new Exception("unreadable field probe");
            Check(field.Act(106,0,world,field.Drift(now),now) &&
                !field.Act(107,9,world,buoy,now) && !field.Act(107,0,world,buoy+Vector3.forward*7,now),
                "ordinary survey checks apply to the extra timings");
            for(int k=0;k<9;k++)
            {
                var miss=field.Passage(k%3,18,k/3);
                if((miss-target).magnitude<=1)continue;
                int before=field.sent;
                Check(field.Act(107,k,world,buoy,now) && !field.MetSchool &&
                    !field.Act(108,1,world,miss,now+12000) && field.Act(108,1,world,miss,now+19000) &&
                    field.sent==before && field.testing && field.inTransit==0 && field.intercepted,
                    "a missed capsule can be recovered and retried without scoring");
                misses++;now+=23000;break;
            }
            int solution=field.Habitat;
            int mask=field.schools;
            Check(field.Act(107,solution,world,buoy,now),"send timed capsule");
            field=Reload(field);
            now+=19600;
            Check(field.Rule==law && field.MetSchool && (target-field.Sample(now)).magnitude<.01f &&
                !field.Act(108,1,world,target,now) && field.Act(108,0,world,target,now) &&
                !field.Act(108,0,world,target,now) && field.schools==(mask|1<<(9*(law-1)+solution)),
                "trajectory, tool and target survive reload, one crossing recorded");
        }
        Check(field.sent==27 && field.schools==(1<<27)-1 && misses==27 &&
            field.Launch(1,4891,new Vector3(134,0,282),ms,965,null) && field.Rule==0 &&
            !field.Act(107,3,4891,field.origin,ms+30000),"every sight is reachable and ordinary shoal controls remain");
        visitor.offing=log;
        visitor.Pilot.visits=1;log.legacy=340;
        bool Cross(int mode,int kit,int recipe,int seed,bool act=true)
        {
            int basis=log.VoyageSeed(mode,seed,0);
            var state=new SidePass(mode,basis,kit,null,log.ActiveLaw);
            var tape=new StringBuilder().Append((char)('0'+kit)).Append("000000");
            while(!state.home && !state.lost && state.ticks<360)
            {
                int pick=state.leg==1?recipe/3%3:recipe/9;
                int extra=state.choosing?(pick-state.toolbox+3)%3:
                    state.ticks==0 && state.HasLaw && !(mode==6 && (kit&1)!=0 && state.LawIndex==2)?1:0;
                float error=state.Gate(state.leg)-state.x;
                int move=Mathf.Abs(error)<.03f?1:error>0?2:0;
                if(act && state.Window && (!state.HasLaw || state.CloseEnough) &&
                    (mode!=5 || Mathf.Abs(state.speed)<.18f))move+=3;
                move+=6*extra;
                if(!state.Move(move))return false;
                tape.Append((char)('0'+move));
            }
            string text=tape.ToString();
            int before=log.revision;
            if(!state.home || state.lost || mode==2 && state.recipe!=recipe || state.HasLaw && state.observed!=7)
                throw new Exception($"No passage m{mode} law{log.ActiveLaw} kit{kit} route{recipe} seed{seed} leg{state.leg} obs{state.observed} lost{state.lost}");
            if(log.Save(visitor,mode,seed,text+"0") || log.revision!=before)return false;
            return log.Save(visitor,mode,seed,text) && log.revision==before+1 &&
                (mode is not (2 or 6) || log.VoyageSeed(mode,seed,0)!=basis);
        }
        for(int law=0;law<4;law++)
        {
            if(law>0)log.SetLaw(law);
            for(int j=0;j<12;j++)
            {
                for(int recipe=0;recipe<27;recipe++)if(!Cross(2,recipe%3,recipe,654319+j*921))
                    throw new Exception("Draft route replay "+recipe);
                for(int kit=0;kit<8;kit++)if(!Cross(6,kit,0,78077-j*891))throw new Exception("Charter replay "+kit);
            }
            foreach(int mode in new[]{1,4,5,7})Check(Cross(mode,0,0,6633),"shared law across skiffs "+mode);
        }
        Check(log.draftRuns==1296 && log.contracts==384 && log.parts==7 && log.drafts==(1<<27)-1 && log.terms==255 &&
            HarborLog.Bits(log.lawVoyages)==18 && log.ReefBest==0 && log.Best(5)<1200,"complete long series, no false live reef score");
        var quiet=new SidePass(6,27,1);
        Check(quiet.Move(7) && quiet.noisy && quiet.lost && !quiet.Move(1),"broken silence never logs");
        var glide=new SidePass(6,27,4){leg=2};
        Check(glide.Move(13) && glide.lost && glide.startedMotor,"glide forbids motor");
        var live=new SidePass(6,27,2){travel=.999f};
        live.x=live.Gate(0);
        Check(live.Move(1) && live.lost && live.missedLive,"a missed live return breaks the charter");
        Check(!BottleRoute.Printable(10812345) && !BottleRoute.Printable(11022345) &&
            !BottleRoute.Printable(11032345) && !BottleRoute.Printable(31081234) && !BottleRoute.Printable(41001234),
            "legacy invalid tokens stay invalid");
        int routes=0;
        for(int digits=1234;digits<=6543;digits++)
        {
            if(!BottleRoute.Correct(digits))continue;
            for(int rise=0;rise<2;rise++)
            {
                int basic=BottleRoute.Code(plot,digits,rise!=0);
                for(int task=1;task<=3;task++)for(int law=0;law<=3;law++)
                {
                    int v=BottleRoute.Adapt(basic,task,law);
                    if(!BottleRoute.Fits(plot,v) || BottleRoute.Layout(v)!=basic || BottleRoute.Swap(BottleRoute.Swap(v))!=v)
                        throw new Exception("Invalid challenge "+v);
                    for(int page=0;page<7;page++)
                    {
                        int fork=BottleRoute.Variant(v,page);
                        if(fork==v || fork/10000!=v/10000 || fork%10!=v%10 || !BottleRoute.Fits(plot,fork))
                            throw new Exception("Invalid deterministic challenge variant "+fork);
                        routes++;
                    }
                }
            }
        }
        Check(routes==60480,"all new cargo and route combinations preserve flags");
        for(int roll=-1;roll<=1;roll++)for(int law=0;law<=3;law++)
        for(int task=1;task<=3;task++)for(int end=0;end<2;end++)
        {
            plot.roll=roll*24;plot.holes=(law+task)%8;
            int letter=BottleRoute.Code(plot,end==0?2516:6541,roll==0);
            int code=BottleRoute.Adapt(letter,task,law);
            plot.course=letter;
            var run=new BottleRoute();
            Check(run.Begin(plot,code,0,60) && !run.Begin(plot,letter,0,60),"no replacement mid-course");
            if(task==3)
            {
                var other=new BottleRoute();
                Check(run.Kelp && other.Begin(plot,BottleRoute.Adapt(code,2,law),0,60) &&
                    !other.Kelp && other.Species==run.Species && other.route==run.route,
                    "kelp keeps the school and the four stamps from a deck escort");
            }
            for(int k=0;k<4;k++)if(!run.Visit(run.Target,ms))throw new Exception("missed cargo rendezvous");
            Check(run.Handling && !run.Returning && !run.Visit(run.Target,ms) && !run.Finish(plot,90),
                "collecting the letter doesn't skip rescue");
            var old=plot.holes;plot.holes^=1;
            Check(!run.Plays(plot),"changed openings cannot claim a rescue");
            plot.holes=old;
            for(int stop=1;stop<=3;stop++)
            {
                long now=ms+stop*5000;
                var dir=run.Escort?Vector3.forward*run.Direction:stop==1?Vector3.up:stop==2?Vector3.right*run.Direction:Vector3.down;
                var position=run.Goal(plot,now);
                var side=run.Kelp?run.Guard:plot.Angle*dir;
                var eye=position+side*1.55f;
                if(task==3)Check(Mathf.Abs(position.x-plot.bed.x)>6.4f && position.y>plot.bed.y+1.6f &&
                    !run.CanGuide(plot,position,0,now),"outside the listing hull, needs a deliberate approach");
                if(stop==2)run=Reload(run);
                Check(run.Handling && run.stop==stop && run.SeaRule==law && !run.CanGuide(plot,position-side*1.55f,0,now) &&
                    (!run.Escort || !run.CanGuide(plot,eye,3,now)) && run.GuideCargo(plot,eye,.15f,now) &&
                    !run.GuideCargo(plot,eye,.15f,now),"one correct approach per stage after reload");
            }
            Check(run.Returning && run.Finish(plot,152) && !run.Finish(plot,152) && run.clears==1 && plot.course==letter &&
                plot.revision==89 && run.previous==code && run.Keep() && !run.Keep(),"one private favorite, owner route preserved");
            var replay=Reload(run);
            Check(replay.Begin(plot,replay.favorite,0,180) && replay.SeaRule==law && replay.Leave() &&
                replay.previous==code && replay.favorite==code && replay.clears==1,"favorite replays its original law, cancel is harmless");
        }
    }
}
#endif

#if UNITY_EDITOR
using System;
using System.Text;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Ocean;
using UnityEngine;
using UnityEngine.UIElements;

public partial class HousingCheck
{
    System.Collections.IEnumerator VerifyLongVoyageView(CoopSession.Berth b)
    {
        var log=b.book.Offing;
        var original=log.passage;
        int ticket=log.revision;
        try
        {
            // A disposable draft at the moving lanterns. Do not send commands
            // or write this fixture to the player's record.
            var voyage=new LongVoyage{root=4472,stage=1,rig=2,chart=true,hold=true,law=1};
            while(voyage.Front!=2)voyage.ChangeCourse();
            log.passage=voyage;
            Set(session,"listPage",log.ActiveLaw==0?0:1);
            Call(session,"FillLedger");
            for(int frame=0;frame<5;frame++)yield return null;
            EndUI("LongMenu");
            Call(session,"OpenLongVoyage",ticket);
            var theater=Get(session,"sideView");
            Check(theater!=null,"open a saved crossing at the active berth");
            if(theater==null)yield break;
            Call(theater,"Reset",1);
            for(int frame=0;frame<5;frame++)yield return null;
            var camera=(Camera)Get(theater,"camera");
            var brake=((Transform[])Get(theater,"tools"))[1];
            bool visible=brake.gameObject.activeInHierarchy;
            foreach(var part in brake.GetComponentsInChildren<MeshRenderer>())
            {
                var p=camera.WorldToViewportPoint(part.bounds.center);
                visible&=p.x>0 && p.x<1 && p.y>0 && p.y<1 && p.z>0;
            }
            Check(visible,"brake and handle stay within the offing camera");
            EndUI("LongBrake");
            var boat=(SidePass)Get(theater,"run");
            for(int tick=0;tick<58;tick++)
            {
                float error=boat.Gate(0)-boat.x;
                Call(theater,"Step",Mathf.Abs(error)<.03f?1:error<0?0:2);
            }
            for(int frame=0;frame<5;frame++)yield return null;
            var ring=(Transform)Get(theater,"guide");
            Check(!boat.lost && boat.ticks==58 && ring.gameObject.activeInHierarchy &&
                Mathf.Abs(ring.localPosition.x-(boat.Gate(0)+boat.Drift))<.001f &&
                log.revision==ticket,"the paused swell points at the moving target without saving");
            EndUI("LongSwell");
            Check(CoopSession.VoyageInput.Axis(.17f)==0 && CoopSession.VoyageInput.Axis(-.8f)==-1 &&
                CoopSession.VoyageInput.Axis(.8f)==1 && CoopSession.VoyageInput.Walk(-1,0)=='A' &&
                CoopSession.VoyageInput.Walk(0,1)=='W' &&
                CoopSession.VoyageInput.PadHint("Captain’s rings   LRR   ·   R   Retry")=="Captain’s rings   LRR   ·   Y   Retry" &&
                CoopSession.VoyageInput.PadHint("Space  Sail   ·   Q  Bell   ·   F  Use")=="RB  Sail   ·   LB  Bell   ·   RT  Use",
                "neutral sticks, both directions and shoulder prompts");
        }
        finally
        {
            Call(session,"StopViewing");
            log.passage=original;
            Set(session,"listPage",0);
        }
        // Re-watch shade from an unrelated water setting. Use the normal
        // camera and command reader, but never send the cast to a live save.
        var home=b.book;
        var prior=home.tackle;
        try
        {
            var sample=new TackleBook();
            if(!sample.Tie(19,1) || !sample.File(19,7,KelpStudyLine(19,1,2),2))
                throw new Exception("Invalid fixture cast");
            home.tackle=sample;
            Call(session,"OpenCast",1);
            var theater=Get(session,"tackleView");
            Check(theater!=null,"open a field line in the tackle camera");
            if(theater==null)yield break;
            Call(theater,"ReadFieldLine",true);
            Set(theater,"elapsed",6.8f);
            Call(session,"CastStep");
            Set(theater,"running",false);
            for(int frame=0;frame<6;frame++)yield return null;
            var cast=(ThreadCast)Get(theater,"cast");
            var school=(Transform[])Get(theater,"school");
            Check(cast.law==2 && cast.engaged && cast.school==1 && !cast.snag &&
                Array.TrueForAll(school,f=>f && f.gameObject.activeInHierarchy) &&
                sample.revision==2 && sample.success==0 && log.revision==ticket,
                "replay the original shade and school without filing a second run");
            EndUI("LawCast");
        }
        finally
        {
            Call(session,"StopViewing");
            home.tackle=prior;
        }
    }

    void CheckBoundReader(FieldAtlas pages)
    {
        var page=pages.Volume(false);
        Check(page!=null && page.witnessed && page.Joined,"the actual recorded depths survived binding");
        if(page==null)return;
        string before=JsonUtility.ToJson(pages);
        Call(session,"OpenChapter",3,0);Set(session,"listingGroup",6);Call(session,"FillLedger");
        try
        {
            Call(session,"SeeSheet",page);
            var panel=(VisualElement)Get(session,"ledger");
            Check((int)Get(session,"observing")==9 &&
                panel.Q<Image>("basin").image is Texture2D {width:1024,height:512} &&
                panel.Q<Label>("inhabitant").text.Contains(page.Profile) && before==JsonUtility.ToJson(pages),
                "the reader draws both recorded curves without changing the wall chart");
        }
        finally{Call(session,"StopViewing");Call(session,"CloseLedger");}
    }

    void BoundVolumeRoundTrip()
    {
        var shelf=new FieldAtlas();
        void Sample(int site)
        {
            shelf.world=147+site;shelf.first=site;shelf.middle=site+1;shelf.last=site+2;
            shelf.readings=10;shelf.bow=site;shelf.second=3-site;
            shelf.depths=new[]{302,285,176,291,303,473,351,612,370,431+site};
            shelf.seam=shelf.witnessed=true;shelf.plate=(shelf.Layer(0)+shelf.Layer(5)+shelf.middle)%3;
        }
        Sample(0);
        Check(shelf.Close(true) && !shelf.Close(true),"one binding for one witnessed seam");
        Sample(1);
        Check(shelf.Close(true),"a second recorded folio");
        shelf=JsonUtility.FromJson<FieldAtlas>(JsonUtility.ToJson(shelf));
        Sample(2);shelf.readings=3;shelf.seam=shelf.witnessed=false;shelf.second=0;
        string live=JsonUtility.ToJson(shelf);
        var recent=shelf.Volume(false);var prior=shelf.Volume(true);
        Check(recent!=null && prior!=null && recent.world==148 && prior.world==147 &&
            recent.bow==1 && prior.second==3 && recent.depths[9]==432 && prior.depths[9]==431 &&
            recent.Profile!=prior.Profile && recent.Layer(0)==1 && recent.Layer(5)==0,
            "after a reload the two books retain the real profiles, approaches and shoreline interpretations");
        recent.depths[9]=9;
        Check(shelf.Volume(false).depths[9]==432 && live==JsonUtility.ToJson(shelf) &&
            shelf.Close(false) && shelf.Volume(true)!=null,"a reader cannot overwrite a survey or erase a volume");
        shelf.recentInk[0]=0;
        Check(shelf.Volume(false)==null && shelf.Volume(true)!=null &&
            new FieldAtlas{cover=shelf.cover}.Volume(false)==null,
            "a corrupt folio or legacy title never fabricates soundings");
    }

    // Play the same normal actions the skiff receives. The host must reach
    // land independently from every tape. No direct checkpoint advancement.
    static string LongCrossing(LongVoyage r,int escape,int recipe,int terms,bool chart)
    {
        var buffer=new StringBuilder(367);
        int kit=r.stage switch{0=>escape,1=>recipe%3,2=>terms,_=>0};
        CastawayRun beach=null;
        if(r.stage==0)
        {
            // Align the existing salvage solver with this exact island.
            string island=CastawayEscape(new OffingBook{escape=r.opening},r.Basis-31-17*r.opening,kit,false,chart);
            beach=new CastawayRun(r.Basis,r.opening);
            int end=island.IndexOf('.');
            for(int j=1;j<end;j++)
                if(!beach.Act(island[j]))throw new Exception("unreachable salvage tile");
            if(!beach.Built || beach.Chart!=chart)throw new Exception("missing launch");
            buffer.Append(island,0,end+1);
        }
        buffer.Append((char)('0'+kit)).Append(r.Ticket.ToString("D6",System.Globalization.CultureInfo.InvariantCulture));
        var a=new SidePass(r.Mode,r.Basis,kit,beach,r.law,r);
        while(!a.home && !a.lost && a.ticks<360)
        {
            int selected=a.leg==1?recipe/3%3:recipe/9;
            int command=a.choosing?(selected-a.toolbox+3)%3:0;
            float error=a.Gate(a.leg)-a.x;
            int move=Mathf.Abs(error)<.039f?1:error>0?2:0;
            if(!a.fired && a.Window && (a.mode!=5 || Mathf.Abs(a.speed)<.175f))move+=3;
            move+=6*command;
            if(!a.Move(move))throw new Exception("control refused");
            buffer.Append((char)('0'+move));
        }
        if(!a.home || a.lost || buffer.Length>367 || r.stage==1 && a.recipe!=recipe)
            throw new Exception($"Blocked crossing {r.root}, stage {r.stage}, sky {r.Front}, rule {r.law}, kit {kit}, gate {a.leg} at {a.ticks}");
        return buffer.ToString();
    }

    static string KelpStudyLine(int code,int flow,int law)
    {
        var run=new ThreadCast(code,flow,law);
        var tape=new StringBuilder(320);
        while(!run.snag && !run.landed && run.ticks<320)
        {
            int gate=Math.Min(2,run.gate);
            int tension=run.z>7.94f && run.gate==2?-1:0;
            float hint=ThreadCast.Gate(gate)-run.x-run.side*.169f;
            int pull=Mathf.RoundToInt(Mathf.Clamp((hint*5-run.Current*(1-.52f*tension))/1.83f,-1,1));
            int command=4+3*tension+pull+(law>0 && run.ticks==0?9:0);
            if(!run.Tick(command))throw new Exception("Refused kelp move");
            tape.Append((char)('0'+command));
        }
        if(!run.landed || law>0 && run.school!=7)throw new Exception($"Blocked kelp study {code} / {flow} / {law}");
        return tape.ToString();
    }
    void VerifyTackleLaws()
    {
        var owner=new HarborLog();
        var guest=new HarborLog();
        var book=guest.Tackle;
        int trials=0;
        for(int code=0;code<30;code++)
        for(int flow=0;flow<3;flow++)
        {
            string control=KelpStudyLine(code,flow,0);
            if(!book.Tie(code,flow,7) || !book.File(code,flow,control))throw new Exception("Ordinary line rejected");
            var lead=book.track;
            int clean=book.success;
            for(int law=1;law<=3;law++)
            {
                guest.Offing.SetLaw(law);
                string trace=KelpStudyLine(code,flow,law);
                int tag=flow+3*law,revision=book.revision;
                if(book.File(code,tag,trace,owner.Offing.ActiveLaw) || book.File(code,tag,control,law) ||
                    book.File(code,tag,trace+"1",law) || book.File(code,tag,trace.Substring(1),law) ||
                    book.File(code,flow,trace,law) || book.revision!=revision ||
                    !book.File(code,tag,trace,guest.Offing.ActiveLaw) || book.success!=clean ||
                    book.track!=lead || !book.HasStudy || book.lastLaw!=law || book.lawTrack!=trace)
                    throw new Exception($"Kelp field validation {code} / {flow} / {law}");
                trials++;
            }
        }
        Check(trials==270 && book.success==90 && book.fieldMarks==511 && owner.tackle==null &&
            owner.Offing.ActiveLaw==0,"all 30 lures, three currents and laws preserve the visitor's ordinary leader");
        guest.Offing.SetLaw(0);
        var saved=JsonUtility.FromJson<TackleBook>(JsonUtility.ToJson(book));
        var replay=new ThreadCast(saved.lastRig,saved.lastFlow,saved.lastLaw);
        foreach(char key in saved.lawTrack)if(!replay.Tick(key-'0'))throw new Exception("Changed kelp tape");
        Check(replay.landed && replay.school==7 && saved.HasStudy && guest.Offing.ActiveLaw==0 &&
            !saved.File(saved.lastRig,11,saved.lawTrack,0),"a replay uses its old law after reset but cannot file as ordinary");
        var bell=new ThreadCast(2,2,3);
        var shadow=new ThreadCast(2,2,2){x=ThreadCast.Gate(0),z=2.04f};
        var floats=new ThreadCast(28,0,1);
        float before=bell.Current;
        floats.Tick(13);
        for(int j=0;j<5;j++)floats.Tick(4);
        Check(bell.Tick(13) && before*bell.Current<0 && bell.Tick(13) && before*bell.Current>0 &&
            !shadow.InShade && shadow.Tick(13) && shadow.InShade && shadow.Current==0 &&
            floats.depth<.06f && floats.Tick(1) && floats.depth>.06f,
            "the bell reverses twice, shade shelters and slack lets the lifted lure dive");
        for(int law=1;law<=3;law++)for(int hull=1;hull<=5;hull++)book.Wake(hull,law);
        Check(book.wakeMarks==32767 && book.Landed(4)==3 && owner.tackle==null &&
            TackleBook.WakePull(1,0,.37f)>0 && TackleBook.WakePull(3,1,.37f)>0 &&
            TackleBook.WakePull(0,1,.37f)<0 && TackleBook.WakeDrift(2,.1f)==0 &&
            TackleBook.WakeDrift(3,.1f)==-.1f,"fifteen independent hull studies, no second wake catch");
    }

    void CheckPostcardReplay()
    {
        const int port=83614;
        var h=new HarborLog();
        bool Lap(int plate)
        {
            var book=h.Offing;
            var run=new SidePass(7,book.VoyageSeed(7,port,plate),0);
            var tape=new StringBuilder("0"+plate.ToString("D6",System.Globalization.CultureInfo.InvariantCulture));
            while(!run.home && !run.lost && run.ticks<360)
            {
                float error=run.Gate(run.leg)-run.x;
                int turn=Mathf.Abs(error)<.039f?1:error>0?2:0;
                if(!run.Move(turn))return false;
                tape.Append((char)('0'+turn));
            }
            return run.home && book.Save(h,7,port,tape.ToString());
        }
        Check(Lap(168243) && Lap(0),"a photograph bay and a plain skiff lap are both playable");
        h.offing=JsonUtility.FromJson<OffingBook>(JsonUtility.ToJson(h.Offing));
        var log=h.Offing;
        Check(log.wins==2 && log.Origin(h,4,out int plate) && plate==168243 &&
            log.LongOrder(h,port,4,log.revision,null,out _) && log.passage.dusk &&
            log.LongOrder(h,port,12,log.revision,null,out _) && Lap(319187) &&
            log.Origin(h,4,out plate) && plate==319187,
            "ordinary practice preserves the previous bay after reload, a new photograph replaces it");
    }

    void VerifyLongVoyageCrew()
    {
        BoundVolumeRoundTrip();
        VerifyTackleLaws();
        CheckPostcardReplay();
        var photo=new SidePass(5,170,0);
        photo.x=photo.Gate(0);
        Check(!photo.Ready && photo.ApproachCue.StartsWith("Steady "),"a centred skiff counts down to the shutter window");
        photo.travel=.9f;photo.speed=.24f;
        Check(!photo.Ready && photo.ApproachCue=="Slow","a fast photo approach never lights a false shutter cue");
        photo.speed=0;
        Check(photo.Ready && photo.ApproachCue=="Press F" && photo.Move(4) && photo.fired &&
            !photo.Ready && photo.ApproachCue=="Logged","the prompt and lamp agree before and after an exposure");
        var reading=new SidePass(3,111,1);
        reading.x=reading.Gate(0);
        Check(reading.DriftReadout=="Sheltered" && reading.Flow==0,"shade reports still water instead of a left-facing current");
        const int place=83614;
        var home=new HarborLog();
        var captain=new HarborLog();
        OffingBook book=home.Offing;
        bool Send(int cmd,string tape=null)=>book.LongOrder(home,place,cmd,book.revision,tape,out _);
        void Restore()
        {
            var data=JsonUtility.ToJson(book);
            home.offing=book=JsonUtility.FromJson<OffingBook>(data);
        }
        Check(!Send(-1) && !Send(13) && !Send(8) && !Send(9) && !Send(14) && !Send(1) &&
            !Send(2) && !Send(3) && !Send(4) && !Send(5) && !Send(6) && book.revision==0,
            "old save cannot invent a record, source, route or arrival");
        Check(book.SetLaw(2) && Send(0) && !Send(0) && !Send(8) && Send(11) && book.passage.hold,
            "chart one trip and set hold-to-move without replacing an unfinished route");
        int basis=book.passage.Basis;
        Check(Send(10) && basis!=book.passage.Basis && Send(10) && Send(10) &&
            basis==book.passage.Basis && Send(10),"three weather choices rotate and return to the original coast");
        Check(book.SetLaw(3) && book.passage.law==2 && !Send(13,"0000000xxx"),
            "the voyage snapshots its law, practice does not count as salvage");
        var proof=new string[4];
        int[] seeds=new int[4];
        for(int k=0;k<4;k++)
        {
            Restore();
            var run=book.passage;
            seeds[k]=run.Basis;
            string text=proof[k]=LongCrossing(run,2,17,7,true);
            string before=JsonUtility.ToJson(book);
            int ticket=book.revision;
            Check(!book.LongOrder(captain,place,13,ticket,text,out _) &&
                !Send(13,text+"0") && !Send(13,text.Substring(0,text.Length-1)) &&
                (k==0 || !Send(13,proof[k-1])) && before==JsonUtility.ToJson(book),
                "a borrowed card, late stroke, short tape or old crossing cannot write a checkpoint");
            Check(Send(13,text) && !book.LongOrder(home,place,13,ticket,text,out _) &&
                (k==3?book.passage==null:book.passage.stage==k+1),
                "the host commits exactly one arrival per revision");
        }
        Check(book.passages==1 && book.lastPassage.Valid && book.lastPassage.score==book.passageBest &&
            book.lastPassage.rig==2 && book.lastPassage.recipe==17 && book.lastPassage.terms==7 &&
            book.wins==0 && book.drafts==0 && book.ReefBest==0 && captain.offing==null &&
            Send(8),"a long voyage records its own result without changing practice, career or guest books");
        Restore();
        Check(book.ActivePassage==null && book.Pinned,"a completed trip reloads without a phantom active chart");
        int origin=book.keptPassage.source;
        book.keptPassage.source=1;
        Check(!book.Pinned,"identical weather and gates cannot hide a different originating chart");
        book.keptPassage.source=origin;
        // JsonUtility represents an absent nested class this way on some
        // platforms. Exercise the same state in plain .NET fixtures.
        book.passage??=new LongVoyage();
        Check(book.Pinned && !Send(8) && Send(9) && book.passage.hold && book.passage.law==2 &&
            book.passage.Plan(0)==2,"saved favorite restores controls, source and original law");
        for(int k=0;k<4;k++)
        {
            Restore();
            Check(book.passage.Basis==seeds[k] && (k!=1 || book.passage.Plan(0)==2 &&
                book.passage.Plan(1)==2 && book.passage.Plan(2)==1) &&
                (k!=2 || book.passage.Plan(0)==7) && Send(13,proof[k]),"an exact replay accepts its original steering");
        }
        Check(book.lastPassage.score==book.keptPassage.score && book.passages==2 &&
            Send(0) && book.passage.opening==book.lastPassage.NextOpening &&
            book.passage.law==3 && Send(12) && book.Pinned && !Send(12),"a new tide remembers how the last boat landed");
        Check(Send(7) && Send(13,LongCrossing(book.passage,0,0,0,false)) &&
            book.passage.Basis!=seeds[1] && book.keptPassage.rig==2 && Send(12),
            "replacing the salvage rig changes later water without changing the favorite");
        book.chart=503162;
        home.Atlas.bound=1;home.Atlas.cover=12301;
        home.Course.previous=11001234;
        book.Milestone(1,1,0,12,5,-1,0,1,4.21f,1,1);
        book.Retire(book.lastMilestone);
        book.Remember(1,1,2,18,8,place,new[]{Vector3.up,Vector3.right});
        book.best=new int[8];book.best[5]=ReefSequence.BaseScore;
        for(int source=1;source<=6;source++)
        {
            bool launched=Send(source);
            var run=book.ActivePassage;
            Check(launched && run.source==source && (source==4?run.dusk:run.bearings!=0) &&
                (source!=6 || run.Bearing(0)==-1 && run.Bearing(1)==0 && run.Bearing(2)==1) &&
                Send(13,LongCrossing(run,source%3,0,0,false)) && Send(12),
                "chart and sail from a prior field record "+source);
        }
        int count=0;
        for(int law=0;law<4;law++)
        for(int recipe=0;recipe<27;recipe++)
        for(int front=0;front<3;front++)
        {
            home=new HarborLog();
            book=home.Offing;
            if(law!=0)book.SetLaw(law);
            book.passageStarts=recipe+front*509;
            if(!Send(0))throw new Exception("no chart");
            for(int stage=0;stage<4;stage++)
            {
                var route=book.passage;
                for(int change=0;change<3 && route.Front!=front;change++)Send(10);
                if(!route.Valid || route.Front!=front ||
                    !Send(13,LongCrossing(route,recipe%3,recipe,recipe%8,recipe%2==1)))throw new Exception("proof rejected");
                count++;
            }
            if(book.lastPassage?.stage!=4 || book.passage!=null)throw new Exception("unbound route");
        }
        Check(count==1296,"all three fronts, four laws, 27 drafts and eight charter combinations have a basic solution");
    }
}
#endif

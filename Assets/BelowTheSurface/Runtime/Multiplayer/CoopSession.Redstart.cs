using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // Every lodge can run a board at once. Replacing one board must
        // never evict another lodge's party or rebind a recycled peer ID.
        readonly System.Runtime.CompilerServices.ConditionalWeakTable<SignalTable,Peer[]> tableGuests=new();
        Peer[] TableGuests(SignalTable game)=>tableGuests.GetValue(game,_=>new Peer[Capacity]);
        int tableSetup,tablePart;
        static string CodeWord(int code)=>""+(code%3+1)+(code/3%3+1)+(code/9%3+1);
        void RefreshTable(Berth home)
        {
            if(home.theatre is not SignalTable t)return;
            var stools=TableGuests(t);
            int before=t.version;
            t.Expire(FulmarLine.Clock);
            for(int i=0;i<6;i++)
            {
                if(!t.Sitting(i))continue;
                var peer=stools[i];
                if(peer!=null && peers.TryGetValue(peer.Harbor.card.id,out var other) && peer==other && peer.Harbor.arrived &&
                    peer.Seat==i && !peer.Diver.Health.IsDead && peer.Harbor.card.dock==home.id &&
                    AtHomePier(peer.Harbor.card,peer.Diver.Body.position))continue;
                t.Remove(i);stools[i]=null;
            }
            if(t.version!=before){home.revision++;nextHarbor=0;}
        }
        bool StageCommand(Peer p,Berth b,CoopInput input)
        {
            int game=input.aquarium,value=input.specimen,chair=p.Seat;
            if(game is <0 or >7 || chair is <0 or >=Capacity || !p.Harbor.arrived || p.Harbor.card!=b ||
                !peers.TryGetValue(b.id,out var actor) || p!=actor || !AtHomePier(b,p.Diver.Body.position) ||
                !peers.TryGetValue(b.dock,out var host) || !berths.TryGetValue(b.dock,out var home) ||
                host.Harbor.card!=home || home.dock!=home.id)return false;
            var t=home.theatre;
            bool stamped=!string.IsNullOrEmpty(input.identity);
            if(stamped && (t==null || t.Visit(chair)!=input.identity))return false;
            // Another player can act while an exit is in flight. Only an
            // authenticated exit for this exact seat visit may cross revisions.
            if((t?.version??0)!=input.revision && !(stamped && value==-2))return false;
            var book=home.book.Theatre;
            long now=FulmarLine.Clock;
            if(value is >=100 and <127)
            {
                if(host!=p || t!=null && !t.End && t.Count>1)return false;
                var play=new SignalTable();
                if(game==0)
                {
                    if(home.book.coves?.Find(c=>c!=null && c.Station && c.Landed && c.opened) is not DivePlot plot)
                    {Tell(b.id,"Open a wreck before copying it.");return false;}
                    book.FitBorrowed(plot);
                }
                if(!play.Begin(game,value-100,chair,home.routeSeed+input.revision*7,input.revision+1,now,book))return false;
                home.theatre=play;
                TableGuests(play)[chair]=p;
            }
            else
            {
                if(t==null || t.mode!=game)return false;
                var stools=TableGuests(t);
                if(value!=28 && stools[chair]!=p)return false;
                if(value==-2)
                {
                    if(!t.Remove(chair))return false;
                    stools[chair]=null;
                }
                else
                {
                    if(!t.Act(chair,value,now))return false;
                    if(value==28)stools[chair]=p;
                    if(t.won && !t.GuestChart && (t.mode!=6 || host==p))
                    {
                        book.File(t);
                        if(t.mode==6)home.book.Pilot.revision++;
                        host.Diver.Profile.SaveHarbor();
                    }
                }
            }
            home.revision++;nextHarbor=0;
            return true;
        }

        sealed partial class TableView
        {
            internal readonly int mode;
            internal int plan,planStep,compare,at=-1;
            internal long opened;
            internal int lodge,arrival;
            internal string visit;
            internal bool exit;
            internal bool Matches(SignalTable t,int dock,int seat)=>lodge==dock && mode==t.mode && opened==t.start &&
                t.Sitting(seat) && arrival==t.arrivals[seat];
            internal bool above=true;
            readonly Transform table,ship,back;
            readonly Transform[,] pieces=new Transform[5,3];
            readonly Transform[] signals=new Transform[3];
            Transform hatchWheel,hatchDoor,hatchDogs,hatchValve,hatchGauge,hatchLever,hatchWeight,hatchLamp;
            readonly Transform[] cells=new Transform[4],tiles=new Transform[3];
            Light prism;
            int lastSecond=-1;
            string hatchCaption;
            internal TableView(Transform space,Camera camera,int page)
            {
                mode=page;
                table=NewPart("Switchboard",space,Vector3.zero);
                if(page==7){BuildHatch(camera);return;}
                if(page==2){BuildHaunting(camera);return;}
                FoundryPart("RedstartBoard",table,Vector3.zero);
                for(int x=0;x<5;x++)
                for(int y=0;y<3;y++)
                    pieces[x,y]=FoundryPart("RedstartPin",table,Cell(x,y));
                for(int i=0;i<3;i++)
                    signals[i]=FoundryPart(i%2==0?"RedstartBlind":"RedstartGauge",table,Cell(i+1,1));
                back=NewPart("Model",table,new Vector3(0,.224f,.56f));
                if(page is 0 or 3)
                {
                    foreach(var piece in new[]{"PloverBelt","PloverUpper","PloverMain"})
                        FoundryPart(piece,back,Vector3.zero).localScale=Vector3.one*.085f;
                    back.localRotation=Quaternion.Euler(0,90,0);
                }
                else if(page==4)
                {
                    for(int i=0;i<3;i++)FoundryPart(i==0?"SwallowWheel":i==1?"RedstartGauge":"VesperPlumb",back,new Vector3((i-1)*.387f,0,0))
                        .localScale=Vector3.one*(i==0?.38f:i==1?1.32f:.56f);
                }
                else Haven("Clipper",back,Vector3.zero,.114f).localRotation=Quaternion.Euler(0,90,0);
                ship=FoundryPart("SwallowFloat",table,Vector3.zero);
                ship.localScale=Vector3.one*.314f;
                var lamp=NewPart("Task light",space,new Vector3(-1.823f,1.946f,-.913f)).gameObject.AddComponent<Light>();
                lamp.range=6;lamp.intensity=2.2f;
                camera.fieldOfView=36;
                camera.transform.localPosition=new Vector3(.116f,2.362f,-1.597f);
                camera.transform.LookAt(space.position+Vector3.up*.122f);
            }
            void BuildHatch(Camera cam)
            {
                Transform Part(string name,Transform parent,Vector3 p,float scale=1)
                {
                    var part=FoundryPart(name,parent,p);
                    part.localScale=Vector3.one*scale;
                    return part;
                }
                table.name="The tide lock";
                for(int i=0;i<2;i++)Part("VoluteFloor",table,new Vector3((i-.5f)*3.799f,-.93f,.135f));
                var hull=Part("RedstartBoard",table,new Vector3(0,.226f,.964f),2.174f);
                hull.localRotation=Quaternion.Euler(-90,0,0);
                var lockCase=NewPart("Dry chamber",table,new Vector3(0,-.927f,.284f));
                Part("VaultDrum",lockCase,Vector3.zero);
                hatchDoor=NewPart("Swing hinge",lockCase,new Vector3(-.688f,1.02f,-.06f));
                var panel=NewPart("Lock plate",hatchDoor,new Vector3(.688f,0,.06f));
                Part("VaultHatch",panel,Vector3.zero);
                hatchWheel=Part("VaultWheel",panel,Vector3.back*.258f);
                hatchDogs=Part("VaultLock",panel,Vector3.back*.017f);
                Part("VaultScroll",lockCase,new Vector3(0,.96f,.13f));

                // Inlet, a sliding gauge and three enamel tide marks.
                var feed=NewPart("Inlet",table,new Vector3(-1.966f,-.926f,0));
                Part("WindwatchBase",feed,Vector3.zero,.84f);
                Part("WindwatchPole",feed,Vector3.zero,.84f);
                hatchValve=Part("SoundingValve",feed,new Vector3(0,.836f,-.281f),1.763f);
                hatchGauge=Part("RedstartGauge",feed,new Vector3(-.477f,.392f,-.06f),1.23f);
                hatchGauge.localRotation=Quaternion.Euler(-90,0,0);
                for(int j=0;j<3;j++)
                    tiles[j]=Part("RedstartPin",feed,new Vector3(-.764f,.594f+j*.368f,0),.897f);
                // Pivot in front of the door. The weight rides with the beam.
                var cradle=NewPart("Counterweight",table,new Vector3(0,-.61f,-.798f));
                Part("WindwatchBase",cradle,Vector3.down*.317f,.68f);
                hatchLever=NewPart("Balance",cradle,Vector3.zero);
                var rail=Part("CalderaHawser",hatchLever,Vector3.left*.913f);
                rail.localScale=new Vector3(2.7f,1.826f,2.7f);
                rail.localRotation=Quaternion.Euler(0,0,-90);
                for(int i=0;i<4;i++)
                    Part("RedstartPin",hatchLever,new Vector3((i-1.5f)*.446f,-.031f,.068f),.424f);
                hatchWeight=Part("VesperPlumb",hatchLever,Vector3.zero,.793f);

                var receiver=NewPart("Prism shutters",table,new Vector3(1.921f,.028f,-.01f));
                Part("VesperPort",receiver,Vector3.down*.935f,.84f);
                hatchLamp=NewPart("Rack pointer",receiver,Vector3.back*.148f);
                Part("TrestleHand",hatchLamp,Vector3.zero,1.834f);
                prism=NewPart("Beam spot",hatchLamp,new Vector3(0,.483f,-.158f)).gameObject.AddComponent<Light>();
                prism.range=.712f;prism.color=new Color(.216f,.865f,1);
                for(int i=0;i<4;i++)
                {
                    var mount=NewPart("Cell "+(i+1),receiver,Vector3.zero);
                    mount.localRotation=Quaternion.Euler(0,0,-90*i);
                    Part("RedstartBlind",mount,Vector3.up*.453f,1.012f);
                    cells[i]=Part("RedstartPin",mount,new Vector3(0,.433f,-.092f),.713f);
                }
                var key=NewPart("Safety lamps",table,new Vector3(-1.28f,1.613f,-2.157f)).gameObject.AddComponent<Light>();
                key.range=8;key.color=new Color(1,.781f,.531f);key.intensity=13;
                var fill=NewPart("Reflected water",table,new Vector3(2.31f,.944f,-1.697f)).gameObject.AddComponent<Light>();
                fill.range=6;fill.color=new Color(.321f,.752f,1);fill.intensity=6;
                cam.fieldOfView=34;
                cam.transform.localPosition=new Vector3(.042f,.799f,-4.987f);
                cam.transform.LookAt(table.TransformPoint(new Vector3(0,.069f,0)));
            }
            internal static string HatchHelp(SignalTable t)
            {
                if(t.End)return t.won?"Set up this same room for another crew.   ·   X returns to the lodge.":
                    "Room released. No inventory or record changed.   ·   X returns to the lodge.";
                if(t.mark>=0)return (t.stage==6?"Builder’s trail":"Clue tile")+"   ·   "+(t.mark switch
                {
                    0=>"1   Turn the valve to move the gauge toward the lit tide mark.",
                    1=>"2   Roll the weight. The beam and shutter both move.",
                    2=>"3   Turn the lens. It jumps two cells on a slope, one on a level beam.",
                    _=>"Space   The lock dogs have released. Turn the hatch."
                });
                if(t.stage==5)return "Pump dry. The weight and lens need water pressure.";
                if(t.stage==4)return "Hatch still sealed. Check the tide, balance and illuminated cell.";
                if(t.HatchLit)return "All three catches released. Turn the hatch to finish.";
                if(t.until==0)return (t.proven?Best(t):"Solo proof")+"   ·   Match the tide mark. First action starts the clock.";
                if(!t.HatchPressure)return "Align the gauge with the lit tide mark. Water tilts the beam.";
                if(t.HatchTilt!=0)return "Balance the beam. A tilted rack moves the lens twice as far.";
                return "The shutter is clear. Match the beam to the lit cell.";
            }
            string ShowHatch(SignalTable t)
            {
                float dt=Time.unscaledDeltaTime;
                float rate=at<0?1:1-Mathf.Exp(-11*dt);
                if(at!=t.version)
                {
                    if(at>=0)DiveAudio.Play(t.won?"Bell":t.stage==4?"KeelKnock":t.stage==1?"Bubbles":"Click",.22f);
                    at=t.version;lastSecond=-1;
                    for(int i=0;i<3;i++)tiles[i].gameObject.SetActive(i+1==t.TideLine);
                    for(int i=0;i<4;i++)cells[i].gameObject.SetActive(i==t.TargetCell);
                }
                hatchGauge.localPosition=Vector3.Lerp(hatchGauge.localPosition,
                    new Vector3(-.477f,.311f+.368f*t.secret,-.06f),rate);
                hatchValve.localRotation=Quaternion.Slerp(hatchValve.localRotation,Quaternion.Euler(-90,0,-90*t.secret),rate);
                hatchLever.localRotation=Quaternion.Slerp(hatchLever.localRotation,Quaternion.Euler(0,0,Mathf.Clamp(-t.HatchTilt*4,-14,14)),rate);
                hatchWeight.localPosition=Vector3.Lerp(hatchWeight.localPosition,new Vector3((t.guess-1.5f)*.446f,.036f,0),rate);
                hatchLamp.localRotation=Quaternion.Slerp(hatchLamp.localRotation,Quaternion.Euler(0,0,-90*t.BeamCell),rate);
                prism.intensity=t.HatchLit?1.73f:t.secret==0?0:.485f;
                hatchDogs.localRotation=Quaternion.Slerp(hatchDogs.localRotation,Quaternion.Euler(0,0,t.HatchLit?31:0),rate);
                hatchWheel.localRotation=Quaternion.Slerp(hatchWheel.localRotation,Quaternion.Euler(0,0,t.won?146:t.HatchLit?36:0),rate);
                hatchDoor.localRotation=Quaternion.Slerp(hatchDoor.localRotation,Quaternion.Euler(0,t.won?104:0,0),1-Mathf.Exp(-4*dt));
                int left=t.until==0?60:Mathf.Clamp((int)((t.until-FulmarLine.Clock+999)/1000),0,60);
                if(lastSecond==left)return hatchCaption;
                lastSecond=left;
                if(t.End)return hatchCaption=t.won?"Open   ·   "+t.presses+" actions   ·   "+t.samples+" hints   ·   "+Best(t):"Attempt ended safely";
                string tide=t.HatchPressure?"Sealed":t.secret>t.TideLine?"High":"Low";
                string arm=t.HatchTilt>0?"Right down":t.HatchTilt<0?"Left down":"Level";
                return hatchCaption=tide+"   ·   "+arm+"   ·   "+(t.HatchLit?"Lit":"Beam "+(t.BeamCell+1)+" / "+(t.TargetCell+1))+
                    "   ·   "+t.presses+" moves   ·   "+left+" s";
            }
            static string Best(SignalTable t)=>t.fittings==0?"Solo proof":"Solo "+t.fittings+"   ·   Crew "+(t.number==0?"—":t.number.ToString());
            static Vector3 Cell(int i,int j)=>new Vector3((i-2)*.456f,.042f,(1-j)*.317f);
            internal string Update(SignalTable game,int seat,Camera cam)
            {
                if(mode==7)return ShowHatch(game);
                if(mode==2)return ShowHaunting(game,seat);
                float time=Time.unscaledTime;
                if(at!=game.version)
                {
                    if(at>=0)DiveAudio.Play("Click",.25f);
                    if(mode==1)above=game.Count==1?game.mark<0:(game.mark<0)==(game.turn==seat);
                    at=game.version;
                }
                if(mode==1)
                {
                    Vector3 pose=above?new Vector3(.006f,2.94f,-.167f):new Vector3(-1.817f,.35f,-.191f);
                    cam.transform.localPosition=Vector3.Lerp(cam.transform.localPosition,pose,Mathf.Clamp01(Time.unscaledDeltaTime*7));
                    cam.transform.LookAt(table.position+Vector3.up*.093f);
                }
                if(mode==0 && ShowWreck(game,seat,cam,out var caption))return caption;
                int step=Mathf.Min(game.step,4);
                for(int i=0;i<5;i++)
                for(int n=0;n<3;n++)
                {
                    bool on=mode switch
                    {
                        0 or 1=>game.Safe(i)==n && (mode==0 || above),
                        2=>i<3 && n==SignalTable.Digit(game.layout,i),
                        3=>game.Fault(i+game.step)==n,
                        4=>i<3 && n<=game.tokens[seat]/3,
                        5=>i<game.step && (game.End || i==game.step-1) && game.route[i]-'1'==n,
                        _=>i<3 && n==SignalTable.Digit(game.won?game.choice:
                            game.stage==1?(compare==6?game.Pilot:game.marks[compare]):plan,i)
                    };
                    pieces[i,n].gameObject.SetActive(on);
                }
                for(int i=0;i<3;i++)
                {
                    bool visible=mode==1 && !above && game.Signal(step)>=i || mode==2;
                    if(!visible && signals[i].gameObject.activeSelf)signals[i].gameObject.SetActive(false);
                    else if(visible)
                    {
                        signals[i].gameObject.SetActive(true);
                        int value=SignalTable.Digit(game.layout,i);
                        signals[i].localRotation=Quaternion.Euler(0,180+(i==game.step?Mathf.Sin(time*(2+value))*68:0),0);
                    }
                }
                var position=Cell(step,game.mark>=0?game.mark:1);
                if(mode==5)
                {
                    // The five lantern pins record the intermediate soundings.
                    // The sixth heading fixes the boat at the brass dock scale.
                    int lane=game.step==0?1:game.route[game.step-1]-'1';
                    position=Cell(Mathf.Clamp(game.step-1,0,4),lane);
                    if(game.won)position.x=1.231f;
                    else if(game.step==0)position.x=-1.231f;
                    else position.x+=.157f;
                }
                ship.localPosition=position+Vector3.up*(.127f+.022f*Mathf.Sin(time*2));
                table.localRotation=Quaternion.Euler(0,0,mode==3?-game.tilt*2.37f:0);
                if(game.won && mode==6)return "Route "+CodeWord(game.choice)+"   ·   Fuel "+game.score+
                    (game.GuestChart?"   ·   Practice only. Captain's chart unchanged.":"   ·   Shipwright → Courses");
                if(game.End)return game.won?"Solved   ·   "+(mode==5?"Chart "+game.route+"   ·   ":"Score ")+game.score+"   ·   "+game.presses+" actions":
                    mode==4 && game.stage==1 && game.Builder<0?"No parts left aboard   ·   Set up another auction":"Round ended safely";
                bool me=game.turn==seat;
                string clock=game.until==0?"":"   ·   "+Mathf.Max(0,(game.until-FulmarLine.Clock)/1000)+" s";
                bool waiting=(game.submitted&(1<<seat))!=0;
                return mode switch
                {
                    0=>"Frame "+(step+1)+"   ·   "+(me?"Follow the brass light":"Seat "+(game.turn+1))+"   ·   "+game.WreckSharing,
                    1=>"Gate "+(step+1)+"/4   ·   "+(game.mark<0?(above?"Mark the lit lane":"Tube ready   ·   Space to rise"):
                        "Mark "+(game.mark+1)+(above?"   ·   Space to dive":"   ·   Advance "+game.Signal(step)+" and wrap")),
                    2=>SignalTable.Symptoms[SignalTable.Digit(game.layout,step)]+"   ·   "+game.tilt+" wrong",
                    3=>"Leak "+(game.step+1)+" / 7   ·   "+SignalTable.Repairs[game.Fault(game.step)]+"   ·   List "+(game.tilt*2)+"°"+clock,
                    4=>game.stage==1?game.equipment[seat]==0?"Seat "+(game.Builder+1)+" has parts to connect":
                        "Parts "+HarborLog.Bits(game.equipment[seat])+"   ·   Drive "+(1+(game.equipment[seat]+game.seed)%3):
                        "Lot "+(game.step+1)+"   ·   "+game.tokens[seat]+" tokens   ·   "+HarborLog.Bits(game.submitted)+"/"+game.Count+
                        " sealed"+(game.Count>1?"   ·   Ties start at seat "+(game.TieSeat+1):""),
                    5=>(game.step==0?"Cast off":"From "+SignalTable.Lanes[game.route[game.step-1]-'1'])+
                        "   ·   Leg "+(game.step+1)+"   ·   Shelter "+SignalTable.Lanes[game.Safe(game.step)]+"   ·   Seat "+(game.turn+1),
                    6=>game.stage==0?waiting?"Plans sealed "+HarborLog.Bits(game.submitted)+"/"+game.Count:CodeWord(plan)+"   ·   Choose leg "+(planStep+1):
                        (compare==6?"Pilot":"Seat "+(compare+1))+"   ·   Fuel "+game.Rate(compare==6?game.Pilot:game.marks[compare]),
                    _=>"Back to the lodge"
                };
            }
        }
        TableView theatreView;
        VisualElement hatchBar;
        void OpenTable()
        {
            if(Race || !ledgerOpen || OwnBerth is not Berth b || !AtHomePier(b,local.Body.position) ||
                !berths.TryGetValue(b.dock,out var home) || home.theatre is not SignalTable t || !t.Sitting(b.seat))return;
            OpenStudy(18,"Signal room",t.mode==7?"X   Exit room":KeepPractice(t,b)?"Back   ·   X to leave":"X   Leave table",new Color(.018f,.058f,.077f));
            theatreView=new TableView(researchRoom,researchLens,t.mode){
                opened=t.start,lodge=b.dock,arrival=t.arrivals[b.seat],visit=t.Visit(b.seat)};
            theatreView.compare=t.starter;
            if(t.mode==7)
            {
                hatchBar=new VisualElement{name="crossing-stations"};
                var panel=ledger.Q("observatory");
                panel.Insert(panel.IndexOf(ledger.Q<Button>("leave-pool")),hatchBar);
                string[] captions={"1   Valve","2   Weight","3   Lens","Space   Open","H   Hint"};
                for(int i=0;i<captions.Length;i++)
                {
                    int key=i;
                    var button=new Button(()=>HatchSwitch(key)){name="hatch-"+i,text=captions[i],focusable=false};
                    button.AddToClassList("action");
                    hatchBar.Add(button);
                }
            }
            TableTick();
        }
        void HatchSwitch(int key)
        {
            if(hatchBar==null || !ledgerOpen || Race || theatreView?.mode!=7 ||
                OwnBerth is not Berth b || b.dock!=observedPlot || !AtHomePier(b,local.Body.position) ||
                !berths.TryGetValue(b.dock,out var home) || home.theatre is not SignalTable t ||
                !theatreView.Matches(t,b.dock,b.seat) || t.End)return;
            Order(119,key,7,t.version,theatreView.visit);
        }
        static bool KeepPractice(SignalTable t,Berth b)=>b.id==b.dock && t.Count==1 && t.mode is not (0 or 2 or 7);
        void LeaveTable()
        {
            var view=theatreView;
            theatreView=null;
            view?.ReleaseWater();
            hatchBar?.RemoveFromHierarchy();hatchBar=null;
            if(view==null || !school || !ledgerOpen || OwnBerth is not Berth b ||
                !berths.TryGetValue(b.dock,out var home) || home.theatre is not SignalTable t ||
                !view.Matches(t,b.dock,b.seat) || !view.exit && KeepPractice(t,b))return;
            Order(119,-2,t.mode,t.version,view.visit);
            if(school.Replica && isActiveAndEnabled)
                StartCoroutine(ReleaseChair(b.dock,b.seat,t.mode,view.visit));
        }
        // A teammate may have touched a control in transit. The local camera
        // closes immediately. Retry only for the same visit to this same seat.
        System.Collections.IEnumerator ReleaseChair(int dock,int seat,int mode,string stamp)
        {
            for(int i=0;i<4;i++)
            {
                yield return new WaitForSecondsRealtime(.34f);
                if(!school || theatreView!=null || OwnBerth is not Berth b || b.dock!=dock || b.seat!=seat ||
                    !berths.TryGetValue(dock,out var home) || home.theatre is not SignalTable t || t.mode!=mode ||
                    t.Visit(seat)!=stamp)yield break;
                Order(119,-2,mode,t.version,stamp);
            }
        }
        void TableTick()
        {
            var view=theatreView;
            if(!ledgerOpen || view==null || OwnBerth is not Berth b || Race || !AtHomePier(b,local.Body.position) ||
                b.dock!=observedPlot || !berths.TryGetValue(b.dock,out var home) || home.theatre is not SignalTable t ||
                !view.Matches(t,b.dock,b.seat)){CloseStudy();return;}
            int seat=b.seat;
            var kb=Application.isFocused?Keyboard.current:null;
            if(kb?.xKey.wasPressedThisFrame==true){view.exit=true;CloseStudy();return;}
            bool space=kb?.spaceKey.wasPressedThisFrame==true;
            int n=kb?.digit1Key.wasPressedThisFrame==true?0:kb?.digit2Key.wasPressedThisFrame==true?1:kb?.digit3Key.wasPressedThisFrame==true?2:-1;
            if(t.mode==0)n=view.WreckKey(t,seat,kb,n);
            if(t.mode==2)
            {
                if(space)n=3;
                if(kb?.nKey.wasPressedThisFrame==true)n=(t.hauntVotes&1<<seat)==0?4:6;
                if(kb?.eKey.wasPressedThisFrame==true)n=5;
            }
            if(t.mode==7)
            {
                if(space)n=3;
                else if(kb?.hKey.wasPressedThisFrame==true)n=4;
            }
            if(!t.End)
            {
                if(space && t.mode==1)view.above=!view.above;
                if(t.mode is 4 or 6 && t.stage==0 && t.Sealed(seat))
                    n=kb?.backspaceKey.wasPressedThisFrame==true?27:-1;
                else if(t.mode==6)
                {
                    if(view.compare<6 && !t.Sitting(view.compare))view.compare=6;
                    if(t.stage==0)
                    {
                        if(n>=0){view.plan=SignalTable.Add(view.plan,view.planStep,n);view.planStep=(view.planStep+1)%3;}
                        n=space?view.plan:-1;
                    }
                    else
                    {
                        if(space)do{view.compare=(view.compare+1)%7;}while(view.compare<6 && !t.Sitting(view.compare));
                        n=seat==t.starter && kb?.eKey.wasPressedThisFrame==true?view.compare:-1;
                    }
                }
                if(n>=0)Order(119,n,t.mode,t.version,view.visit);
            }
            ledger.Q<Label>("inhabitant").text=view.Update(t,seat,researchLens);
            bool waiting=t.mode is 0 or 1 or 2 or 5 && t.turn!=seat;
            if(t.mode==2)
            {
                benchHelp.text=TableView.HauntHelp(t,seat);
                return;
            }
            if(t.mode==7)
            {
                hatchBar.SetEnabled(!t.End);
                benchHelp.text=TableView.HatchHelp(t);
                return;
            }
            benchHelp.text=t.End?"Back to the lodge to set up again":waiting?"Waiting for seat "+(t.turn+1):
                t.mode is 4 or 6 && t.stage==0 && t.Sealed(seat)?"Backspace   Take back your entry before the last seal":t.mode switch
            {
                0=>"1 – 3   Port / mid / starboard   ·   Space before first frame   Share path",
                1=>"Space   Scope / tube   ·   1 – 3   Mark or steer",
                2=>"1   Mirror   ·   2   Shutter   ·   3   Bell",
                3=>"1   Hose   ·   2   Ballast   ·   3   Patch",
                4=>t.stage==0?"1   Pass   ·   2   One token   ·   3   Two tokens":
                    t.equipment[seat]==0?"Waiting for a builder":"1 – 3   Connect drive",
                5=>"1 – 3   Port / mid / starboard   ·   "+(t.Count==1?SignalTable.Mate(t.layout):"Pass the last sounding"),
                6=>PilotBook.Loads[t.Load]+"   ·   Shelter "+CodeWord(t.Pilot)+(t.stage==0?
                    "   ·   1 – 3 headings   ·   Space seals":"   ·   Space compares   ·   "+(seat==t.starter?"E selects":"Seat "+(t.starter+1)+" picks")),
                _=>"Back to the lodge"
            };
            if(t.mode==0)benchHelp.text=view.WreckHelp(t,seat);
        }
    }
}

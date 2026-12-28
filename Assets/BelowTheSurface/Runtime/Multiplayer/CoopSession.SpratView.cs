using System.Collections.Generic;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using static BelowTheSurface.Ocean.SpratCourse;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // The regular Play button keeps the original route. Build a variant
        // on the next page, then send one bounded choice to the pier.
        int sprintLine=2,sprintDepth;
        void CourseOptions(HarborLog home,bool poised,int ticket,System.Action<string,string,string,System.Action,bool> row)
        {
            var course=new SpratCourse{game=Relay,route=sprintLine+sprintDepth*Lines};
            int best=home.SprintTime(course.Course),finished=0;
            for(int n=0;n<Variants;n++)if(home.SprintTime(n)>0)finished++;
            string line=sprintLine<2?"Circle the outer buoy.":sprintLine<4?"Cut across your own wake.":"Turn sharply at the far pair.";
            row("Ring sprint   /   "+Routes[sprintLine],line+$"   ·   {course.Length:0.0} m from entry","Change line",
                ()=>{sprintLine=(sprintLine+1)%Lines;FillLedger();},true);
            string rise=sprintDepth==0?"Follow a gentle rise and fall.":sprintDepth==1?
                "Drop for gates 2 and 4.":"Dive to gate 3, then climb.";
            row(Depths[sprintDepth],rise+$"   ·   {course.Gauge*1.88f:0.00} m opening","Change depth",
                ()=>{sprintDepth=(sprintDepth+1)%Profiles;FillLedger();},true);
            row($"Finished   {finished} / {Variants}"+(best>0?"     ·     Best "+course.Unit(best):""),
                home.SprintTime(course.Course,0)>0?"Race the practice fish on your best splits.":"Set a time to give your practice fish a pace.",
                poised?"Start sprint":"At pier",()=>{TeamInput(13,course.Course==0?Relay:Custom+course.Course,ticket);CloseLedger();},poised);
        }
        sealed class SpratView
        {
            internal readonly Transform root;
            internal readonly Transform[] gates=new Transform[5];
            internal readonly Dictionary<int,Transform> fish=new();
            internal readonly Dictionary<int,int> heard=new();
            internal readonly int ticket;
            internal readonly CastSprat guide=new();
            readonly ParticleSystem spray,arc;
            readonly Material bubbles;
            Transform paceFish,channel;
            int ping;
            internal SpratView(Transform parent,SpratCourse round,Berth port)
            {
                ticket=round.ticket;
                root=NewPart("Sprat Club",parent,Vector3.zero);
                root.SetPositionAndRotation(port.coast,port.Rotation);
                FoundryPart("SpratMark",root,new Vector3(0,.122f,-15.46f));
                void Moor(Vector3 ring)
                {
                    var ground=new Vector3(ring.x,Seafloor.Height(port.World(ring))-port.coast.y-.051f,ring.z);
                    if(ring.y-ground.y<.29f)return;
                    FoundryPart("SpratPlummet",root,ground);
                    var anchor=ground+Vector3.up*.269f;
                    FoundryPart("SpratStay",root,anchor).localScale=new Vector3(1,ring.y-anchor.y,1);
                }
                if(round.game==Basket)
                {
                    FoundryPart("SpratTrap",root,Hoop);
                    bubbles=new Material(Resources.Load<Shader>("Haven/VaultFoam"));
                    ParticleSystem Drops(string title,bool still)
                    {
                        var drops=NewPart(title,root,Vector3.zero).gameObject.AddComponent<ParticleSystem>();
                        drops.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                        var main=drops.main;
                        main.simulationSpace=ParticleSystemSimulationSpace.World;
                        main.startLifetime=still?.12f:.66f;
                        main.gravityModifier=still?0:.97f;
                        main.startSpeed=0;main.maxParticles=150;
                        main.startSize=.062f;
                        var emission=drops.emission;emission.enabled=false;
                        var shape=drops.shape;shape.enabled=false;
                        drops.GetComponent<ParticleSystemRenderer>().sharedMaterial=bubbles;
                        return drops;
                    }
                    arc=Drops("Aim",true);spray=Drops("Spray",false);
                }
                if(round.game==Relay)
                {
                    for(int i=0;i<Gates.Length;i++)
                    {
                        var ring=gates[i]=NewPart("Gate "+(i+1),root,round.Gate(i));
                        ring.localRotation=Quaternion.LookRotation(round.Travel(i));
                        ring.localScale=Vector3.one*round.Gauge;
                        Moor(round.Gate(i)-ring.localRotation*Vector3.up*(1.43f*round.Gauge));
                        FoundryPart("SpratGate",ring,Vector3.zero);
                        // The count of small bells repeats the gate number.
                        for(int j=0;j<=i;j++)
                        {
                            float a=(j-.5f*i)*.216f;
                            var medal=FoundryPart("SpratBell",ring,
                                new Vector3(Mathf.Sin(a),Mathf.Cos(a),-.081f));
                            medal.localScale=Vector3.one*.37f;
                        }
                    }
                    // Paired brass bells run in from the correct side. The
                    // scoring aperture always matches the visible hoop.
                    channel=NewPart("Approach bells",root,Vector3.zero);
                    for(int side=-1;side<=1;side+=2)
                    {
                        var marker=FoundryPart("SpratBell",channel,Vector3.right*side*.965f);
                        marker.localScale=Vector3.one*.574f;
                    }
                    channel.gameObject.SetActive(false);
                }
                if(round.game==Medal)
                {
                    var ring=FoundryPart("SpratGate",root,Entry);
                    ring.localRotation=Quaternion.Euler(-90,0,0);
                    ring.localScale=Vector3.one*1.23f;
                    var charm=FoundryPart("SpratBell",root,Token);
                    charm.localScale=Vector3.one*1.72f;
                    Moor(Token-Vector3.up*.237f);
                }
                if(round.game==Hide)
                    for(int i=0;i<Kelp.Length;i++)
                    {
                        var plant=FoundryPart("SpratBlind",root,Kelp[i]);
                        plant.localRotation=Quaternion.Euler(0,i*137,0);
                        Moor(Kelp[i]-Vector3.up*.169f);
                    }
            }
            internal void Run(CoopSession session,SpratCourse game,Berth owner,Berth port,float now)
            {
                bool playing=Training(owner,game);
                if(game.game==Relay)
                {
                    if(owner.lap!=ping && playing)
                    {
                        ping=owner.lap;
                        DiveAudio.Play("Click",.47f);
                    }
                    bool aiming=playing && (uint)owner.lap<gates.Length;
                    if(channel.gameObject.activeSelf!=aiming)channel.gameObject.SetActive(aiming);
                    if(aiming)
                    {
                        var gate=gates[owner.lap];
                        float beat=Mathf.Repeat(now-game.go,1.25f)/1.25f;
                        channel.localPosition=gate.localPosition-game.Travel(owner.lap)*(1.27f*(1-beat)+.18f);
                        channel.localRotation=gate.localRotation;
                        channel.localScale=Vector3.one*(game.Gauge*(1+.21f*Mathf.Sin(beat*Mathf.PI)));
                    }
                    if(aiming && owner.book.PaceAt(game,now-game.go,out var target,out var tangent))
                    {
                        if(!paceFish)
                        {
                            paceFish=FoundryPart("SpratPractice",root,Vector3.zero);
                            paceFish.localScale=Vector3.one*.94f;
                        }
                        // Leave the centre of the ring and the player's view
                        // clear. Each player only sees their own pace guide.
                        var orientation=Quaternion.LookRotation(tangent);
                        paceFish.localPosition=target+orientation*new Vector3(.254f,-.197f+.041f*Mathf.Sin(now*5.2f),0);
                        paceFish.localRotation=orientation*Quaternion.Euler(0,9*Mathf.Sin(now*12),7*Mathf.Cos(now*5));
                        if(!paceFish.gameObject.activeSelf)paceFish.gameObject.SetActive(true);
                    }
                    else if(paceFish && paceFish.gameObject.activeSelf)paceFish.gameObject.SetActive(false);
                }
                if(game.game!=Basket)return;
                arc.Clear();
                if(playing && !session.ledgerOpen && !session.local.Motor.MenuOpen)
                {
                    var eye=session.local.Motor.View;
                    var fwd=Quaternion.Inverse(port.Rotation)*eye.forward;
                    if(fwd.x>.48f)
                    {
                        guide.Aim(port.Local(eye.position),fwd);
                        for(int i=2;i<=21;i++)
                        {
                            float t=guide.lands*i/21;
                            arc.Emit(new ParticleSystem.EmitParams{position=port.World(guide.Position(t)),
                                startSize=i==21?.145f:.043f},1);
                        }
                    }
                }
                foreach(var existing in fish)
                    if(!session.berths.TryGetValue(existing.Key,out var b) || !Entered(b,game))
                        existing.Value.gameObject.SetActive(false);
                foreach(var b in session.berths.Values)
                {
                    if(!Entered(b,game))continue;
                    var who=session.Source(b.id);
                    if(who==null || !who.Motor)continue;
                    var eye=who.Motor.View;
                    if(!fish.TryGetValue(b.id,out var obj))
                    {
                        fish[b.id]=obj=NewPart("Practice sprat",root,Vector3.zero);
                        FoundryPart("SpratPractice",obj,Vector3.zero);
                    }
                    obj.gameObject.SetActive(true);
                    var shot=b.shot;
                    if(who.Visuals)who.Visuals.PitchSprat(shot==null || shot.sequence==0 || now>shot.released+shot.lands+.36f?
                        -1:now-shot.released);
                    if(shot!=null && shot.sequence>0)
                    {
                        float elapsed=now-shot.released;
                        float t=Mathf.Clamp(elapsed,0,shot.lands);
                        bool caught=shot.netted && elapsed>shot.lands;
                        var point=shot.Position(t);
                        if(caught)point=Vector3.Lerp(point,Hoop+Vector3.down*.715f,Mathf.Clamp01((elapsed-t)*4));
                        if(elapsed>=shot.lands && heard.GetValueOrDefault(b.id)!=shot.sequence)
                        {
                            heard[b.id]=shot.sequence;
                            if(elapsed-shot.lands<.8f)
                            {
                                DiveAudio.Play(caught?"Click":"Splash",.48f,port.World(point));
                                for(int i=0;i<22;i++)
                                {
                                    var v=Quaternion.AngleAxis(i*137f,Vector3.up)*Vector3.forward*(.47f+(i%5)*.19f);
                                    spray.Emit(new ParticleSystem.EmitParams{position=port.World(point),
                                        velocity=v+Vector3.up*(1.42f+i%6*.38f),startSize=.052f+.017f*(i%3)},1);
                                }
                            }
                        }
                        if(elapsed<shot.lands+.36f)
                        {
                            obj.localPosition=point;
                            obj.localRotation=Quaternion.LookRotation(shot.velocity-Vector3.up*(9.81f*t))*Quaternion.Euler(0,0,115*t);
                            continue;
                        }
                    }
                    obj.SetPositionAndRotation(eye.TransformPoint(.213f,-.242f,.475f),eye.rotation*Quaternion.Euler(-8,-53,-7));
                }
            }
            internal void Release()
            {
                if(bubbles)Destroy(bubbles);
                RemoveWatchPart(root);
            }
        }
        SpratView pierGames;
        void CloseSprat()
        {
            if(local!=null)SwimPermit(local,false);
            pierGames?.Release();
            pierGames=null;
        }
        void ShowSprat(Berth b)
        {
            var c=AtMeet(b);
            if(c==null || !c.Running || Race)
            {
                if(pierGames!=null)CloseSprat();
                return;
            }
            if(pierGames!=null && pierGames.ticket!=c.ticket)CloseSprat();
            var port=berths[b.dock];
            pierGames??=new SpratView(transform,c,port);
            float clock=TideClock;
            if(school.Replica)SwimPermit(local,PoolOpenFor(b,c,clock) && Time.unscaledTime-lastWorldAt<.8f);
            pierGames.Run(this,c,b,port,clock);
        }
        string PlayCue(Berth b)
        {
            var c=AtMeet(b);
            if(!Training(b,c))return null;
            if(TideClock<c.go)return "Wait for the start";
            return c.game switch
            {
                Basket=>"Toss practice fish",
                Medal when b.lap==1=>"Touch the brass bell",
                Hide when c.seeker==b.id && TideClock>c.go+10=>"Tag nearby diver",
                _=>null
            };
        }
        string PoolNote(Berth b)
        {
            var c=AtMeet(b);
            if(c==null || !c.Running)return null;
            float now=TideClock;
            if(!Training(b,c))
            {
                if(now<c.go)return c.Title+"   ·   Join from M at the pier";
                int racing=0;
                foreach(var other in berths.Values)if(Training(other,c) && other.dock==b.dock)racing++;
                string result=Entered(b,c) && b.back?c.game==Hide?"Tagged":c.game==Relay?
                    $"Finished   ·   {b.split*.01f:0.00} s":"Finished   ·   "+b.swimScore+" points":"Spectating";
                return result+"   ·   "+racing+" still playing   ·   "+Mathf.Max(0,Mathf.CeilToInt(c.end-now))+" s";
            }
            if(now<c.go)return $"Stay on the pier   ·   {c.Title}   ·   {Mathf.CeilToInt(c.go-now)}";
            var port=berths[b.dock];
            string left=$"{Mathf.CeilToInt(c.end-now)} s   ·   ";
            string AimAt(Vector3 p)=>Bearing(local.Motor.View,port.World(p));
            if(c.game==Basket)return left+b.swimScore+" baskets   ·   "+AimAt(Hoop);
            if(c.game==Relay && (uint)b.lap<Gates.Length)
            {
                Vector3 at=port.Local(local.Motor.View.position);
                bool missed=c.NeedsTurn(at,b.lap);
                var target=missed?c.ReturnPoint(b.lap):c.Gate(b.lap);
                string aim=AimAt(target);
                float vertical=target.y-at.y;
                if(Mathf.Abs(vertical)>.51f && Mathf.Abs(vertical)<=2f)aim+=vertical>0?" / up":" / down";
                string split=b.lap>0?$"   ·   Split {b.split*.01f:0.00} s":"";
                int pace=b.book.SprintTime(c.Course,b.lap-1);
                if(pace>0)split+=b.split==pace?"   ·   Level":$"   ·   {Mathf.Abs(b.split-pace)*.01f:0.00} "+(b.split<pace?"ahead":"behind");
                return left+$"Gate {b.lap+1} / 5   ·   "+(missed?"Circle back   ·   ":"")+aim+split;
            }
            if(c.game==Medal)return left+(b.lap==0?"Jump into the ring   ·   "+AimAt(Entry):
                "Entry "+b.swimScore+"   ·   Bell   ·   "+AimAt(Token));
            if(c.game==Hide)
            {
                if(c.seeker==b.id)return now<c.go+10?$"Stay on pier   ·   Seek in {Mathf.CeilToInt(c.go+10-now)}":
                    left+"Seek between the kelp screens   ·   "+b.swimScore+" tagged";
                return left+"Hide in the kelp off the pier   ·   "+AimAt(Kelp[0]);
            }
            return null;
        }
    }
}

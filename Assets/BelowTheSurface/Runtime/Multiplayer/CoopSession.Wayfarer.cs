using System.Collections.Generic;
using System.Text;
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
        // Keep the checkpoint and up to 23 timed samples in the diver's existing transient buffer.
        // Only a close call reaches the private harbor log.
        sealed class AirTrace : List<Vector3>
        {
            readonly List<int> times=new(24);
            internal int oxygen,depth,supply,load,tide,ship,suit;
            float start;
            internal void Begin(Diver d,Berth card)
            {
                Clear();times.Clear();start=Time.time;
                oxygen=Mathf.RoundToInt(d.Vitals.OxygenNormalized*100);
                depth=Mathf.RoundToInt(d.Vitals.DepthMeters);
                supply=Mathf.Clamp(Mathf.RoundToInt(10*d.Vitals.Oxygen/Mathf.Max(.01f,d.Vitals.DrainRate)),1,360);
                load=d.Motor.HaulingRam?2:d.Motor.HasPanel?1:0;
                tide=card.front;ship=d.Profile.Boat?d.Profile.Boat.HullTier:0;suit=d.Profile.SuitIndex;
                Add(d.Motor.View.position);times.Add(0);
            }
            internal void Sample(Vector3 eye,bool alarm)
            {
                int elapsed=Mathf.RoundToInt(10*(Time.time-start));
                if(!alarm && ((eye-this[^1]).sqrMagnitude<.25f && elapsed-times[^1]<8 || elapsed<=times[^1]))return;
                if(Count==24)
                {
                    // Retain the starting point, turns and final approach when the recording fills.
                    int remove=1;
                    float cost=float.MaxValue;
                    for(int i=1;i<Count-1;i++)
                    {
                        float f=Mathf.InverseLerp(times[i-1],times[i+1],times[i]);
                        float error=(this[i]-Vector3.Lerp(this[i-1],this[i+1],f)).sqrMagnitude;
                        if(error<cost){cost=error;remove=i;}
                    }
                    RemoveAt(remove);times.RemoveAt(remove);
                }
                Add(eye);times.Add(Mathf.Max(times[^1]+1,elapsed));
            }
            internal int[] Times()=>times.ToArray();
        }

        // The host reviews each diver's own view. Guests can follow the same feeding
        // without sharing a score, consuming another portion or creating a photograph.
        readonly System.Runtime.CompilerServices.ConditionalWeakTable<Peer,ReefSequence> reefStudies=new();
        void SampleReef(Peer peer,Berth card)
        {
            var d=peer.Diver;
            if(!school || !school.ReefFeeding || !Diving(d) || d.Profile.AtHarbor ||
                d.Motor.Struggling || d.Vitals.OxygenNormalized<=.2f || d.Profile.OverLimit ||
                school.Zones.Count<2 || d.Vitals.DepthMeters>=school.Zones[1].startsAt)
            {
                if(reefStudies.TryGetValue(peer,out var paused) && paused.Tracking)paused.Break();
                return;
            }
            var study=reefStudies.GetValue(peer,_=>new ReefSequence());
            if(Time.time<study.next)return;
            study.next=Time.time+.38f;
            int before=study.Frames;
            school.FollowReef(d.Motor.View,d.Profile.SeaLevel,study);
            if(study.Frames==before)return;
            if(study.Frames==1)
                Tell(card.id,"Sunlit Reef   ·   1/3   Follow the "+school.SpeciesAt(study.Subject).DisplayName+" into the food. Hold still.");
            else if(study.Frames==2)
                Tell(card.id,"Sunlit Reef   ·   2/3   Bite! Keep the same fish centred as it turns.");
            else if(study.Frames==3)
            {
                var book=d.Profile.Harbor.Offing;
                if(!book.FileReef(study))return;
                d.Profile.SaveHarbor();
                Tell(card.id,"Sunlit Reef   ·   3/3   Clean turn   ·   "+study.Score+"   ·   Best "+book.ReefBest);
            }
            else if(before is 1 or 2)Tell(card.id,"Fish out of frame. Try the next feeding from 2–4 m away.");
        }

        void SampleApproach(Peer peer,Berth card)
        {
            SampleReef(peer,card);
            var d=peer.Diver;
            var m=peer.Harbor;
            if(!Diving(d) || d.Health.IsDead || d.Profile.AtHarbor)
            {
                m.safeLine?.Clear();m.reported=false;return;
            }
            var eye=d.Motor.View.position;
            float oxygen=d.Vitals.OxygenNormalized;
            if(oxygen>.32f){m.reported=false;m.safeLine?.Clear();return;}
            if(m.reported || d.Vitals.DepthMeters<2.2f)return;
            var path=m.safeLine as AirTrace;
            if(path==null)m.safeLine=path=new AirTrace();
            if(path.Count==0){path.Begin(d,card);return;}
            path.Sample(eye,oxygen<=.20f);
            if(path.Count<2 || oxygen>.20f)return;
            var profile=d.Profile;
            profile.Harbor.Offing.Remember(path.tide,path.ship,path.suit,Mathf.RoundToInt(oxygen*100),
                Mathf.RoundToInt(d.Vitals.DepthMeters),card.routeSeed,path.ToArray(),path.oxygen,path.depth,path.supply,path.load,path.Times());
            m.reported=true;
            profile.SaveHarbor();
        }

        sealed class DiveStudy
        {
            readonly OffingBook log;
            readonly OffingTrace old;
            readonly Transform reef,chart,diver,bag,bell,earlier,later,halo;
            readonly FirstPersonBodyVisuals.SuitSide port,starboard;
            readonly LineRenderer path,cable,air,prior,second;
            readonly Material gold,blue,water,stone;
            readonly Vector3[] practice=new Vector3[361];
            readonly Transform[] drift=new Transform[6];
            internal readonly StringBuilder tape=new(362);
            internal OffingDive run;
            bool playing,call,shed;
            int facing,split,cursor;
            float elapsed,scroll,scale;
            static readonly Vector3 Left=new(-3.43f,.53f,0),Right=new(3.43f,.53f,0);

            internal DiveStudy(CoopSession owner,Transform room,Camera lens,OffingBook snapshot)
            {
                log=snapshot;old=new OffingTrace(log);
                lens.transform.localPosition=new Vector3(0,.53f,-9.6f);
                water=StudioSky(lens,0);
                gold=ThreadColor(new Color(1,.584f,.163f,1.94f));
                blue=ThreadColor(new Color(.099f,.96f,1,1.97f));
                stone=ThreadColor(new Color(.321f,.664f,.819f,.952f));
                reef=NewPart("Escape drill",room,Vector3.zero);
                chart=NewPart("Recorded dive and drill",room,Vector3.zero);
                var light=NewPart("Training lamp",room,new Vector3(-.44f,2.11f,-2.64f)).gameObject.AddComponent<Light>();
                light.range=13;light.intensity=9;light.color=new Color(.72f,.924f,1);
                path=FineLine(reef,blue,.082f,1);
                cable=FineLine(reef,gold,.059f,2);
                air=FineLine(reef,blue,.152f,2);
                Reset(0);
                var a=run;
                float lip=a.lip*.01f,notch=-a.notch*.01f,lower=-a.sill*.01f,upper=-lower+.2f;
                // The illuminated edge follows the very same collision profile as the host.
                var edge=FineLine(reef,stone,.086f,8);
                edge.SetPositions(new[]{new Vector3(lower,2.9f,0),new Vector3(lower,.38f,0),
                    new Vector3(lip,.38f,0),new Vector3(lip,notch,0),new Vector3(lip+.93f,notch,0),
                    new Vector3(lip+.93f,.38f,0),new Vector3(upper,.38f,0),new Vector3(upper,2.9f,0)});
                void Cliff(float x,float y,float wide,float tall)
                {
                    var rock=FoundryPart("CinchWall",reef,new Vector3(x,y,.85f));
                    rock.localScale=new Vector3(wide,Mathf.Abs(tall),.44f);
                    if(tall<0)rock.localRotation=Quaternion.Euler(0,0,180);
                    TintStudy(rock,32);
                }
                Cliff(.18f,.65f,Mathf.Abs(lower)*.312f,-1.47f);
                Cliff(lip+.5f,notch+.11f,.157f,-.739f);
                for(int i=-1;i<=1;i++)Cliff(i*5,-1.59f,1.13f,1);
                for(int i=0;i<12;i++)
                {
                    float x=i*1.12f-6.04f+.18f*Mathf.Sin(3.78f*i);
                    var plant=FoundryPart(i%3==0?"NacreFan":"CormorantKelp",reef,
                        new Vector3(x,-1.57f,1.6f+.34f*Mathf.Sin(i)));
                    plant.localRotation=Quaternion.Euler(0,i*32.67f,9*Mathf.Sin(i));
                    float margin=Mathf.SmoothStep(.63f,1,Mathf.Abs(x)*.22f);
                    plant.localScale=Vector3.one*((.414f+.13f*Mathf.Sin(2.4f*i))*margin);
                    TintStudy(plant,i%3==0?33:37);
                }
                bell=FoundryPart("MatchbookBell",reef,Vector3.zero);
                bell.localScale=Vector3.one*13.41f;
                var vent=new Vector3(OffingDive.VentX*.01f,a.height*.01f-.13f,0);
                var arch=FoundryPart("VesperArch",reef,vent+new Vector3(0,-.858f,.42f));
                arch.localScale=Vector3.one*.458f;
                Transform Ring(Transform root,Vector3 pos,float size,int tint)
                {
                    var circle=FoundryPart("ChorusRipple",root,pos);
                    circle.localRotation=Quaternion.Euler(90,0,0);
                    circle.localScale=Vector3.one*size;
                    TintStudy(circle,tint);
                    return circle;
                }
                Ring(reef,vent,.439f,40);
                Ring(reef,new Vector3(OffingDive.BellX*.01f,1.08f,0),.431f,33);
                Ring(reef,Vector3.zero,.21f,40);
                for(int i=0;i<drift.Length;i++)drift[i]=Ring(reef,Vector3.zero,.049f+.014f*(i%3),40);
                // A moving key light and a broken halo separate the suit from
                // the floor without altering any of the recorded suit colors.
                Transform Marker(Transform parent,Material ink,float radius)
                {
                    var root=NewPart("Position fix",parent,Vector3.zero);
                    for(int side=0;side<2;side++)
                    {
                        var arc=FineLine(root,ink,.145f,17);
                        for(int k=0;k<=16;k++)
                        {
                            float angle=(side*180+31+118*k/16f)*Mathf.Deg2Rad;
                            arc.SetPosition(k,new Vector3(radius*Mathf.Cos(angle),radius*Mathf.Sin(angle),0));
                        }
                    }
                    return root;
                }
                halo=Marker(reef,gold,.523f);
                var fill=NewPart("Suit lamp",halo,new Vector3(0,.32f,-.57f)).gameObject.AddComponent<Light>();
                fill.range=1.22f;fill.intensity=2.64f;fill.color=new Color(.865f,.957f,1);
                diver=NewPart("Practice diver",reef,Vector3.zero);
                var body=owner.DisplaySuit(diver,log.suit,0);
                body.localPosition=Vector3.down*.466f;
                body.localScale=Vector3.one*.513f;
                body.localRotation=Quaternion.identity;
                port=new FirstPersonBodyVisuals.SuitSide(body,"Left");
                starboard=new FirstPersonBodyVisuals.SuitSide(body,"Right");
                bag=FoundryPart("PuffinCase",reef,Vector3.zero);
                bag.localScale=Vector3.one*(.44f+.075f*a.load);

                prior=FineLine(chart,gold,.107f,old.route.Length);
                second=FineLine(chart,blue,.107f,0);
                earlier=Marker(chart,gold,.237f);
                later=Marker(chart,blue,.237f);
                var rule=FineLine(chart,stone,.042f,2);
                rule.SetPosition(0,new Vector3(0,-2,0));rule.SetPosition(1,new Vector3(0,3,0));
                foreach(var origin in new[]{Left,Right})
                {
                    Ring(chart,origin,.122f,40);
                    var line=FineLine(chart,stone,.061f,2);
                    line.SetPosition(0,origin+Vector3.left*2.93f);line.SetPosition(1,origin+Vector3.right*2.93f);
                }
            }
            internal void Dispose(){Destroy(gold);Destroy(blue);Destroy(stone);Destroy(water);}
            internal void Reset(int kit)
            {
                run=new OffingDive(log,kit);
                tape.Clear();tape.Append('D').Append((char)('0'+kit));
                playing=call=shed=false;elapsed=scroll=0;facing=-1;split=-1;cursor=0;
                path.positionCount=1;path.SetPosition(0,Vector3.zero);
                chart.gameObject.SetActive(false);reef.gameObject.SetActive(true);
            }
            void Compare()
            {
                playing=false;
                chart.gameObject.SetActive(true);reef.gameObject.SetActive(false);
                cursor=split>=0?split:run.ticks;
                float width=0,height=0;
                void Fit(Vector3 point)
                {
                    width=Mathf.Max(width,Mathf.Abs(point.x));
                    height=Mathf.Max(height,Mathf.Abs(point.y));
                }
                foreach(var p in old.route)Fit(p);
                for(int i=0;i<=run.ticks;i++)Fit(practice[i]);
                scale=Mathf.Min(1.25f,Mathf.Min(2.79f/Mathf.Max(width,.01f),2.37f/Mathf.Max(height,.01f)));
                for(int i=0;i<old.route.Length;i++)prior.SetPosition(i,Left+old.route[i]*scale);
                second.positionCount=run.ticks+1;
                for(int i=0;i<=run.ticks;i++)second.SetPosition(i,Right+practice[i]*scale);
            }
            internal void Step(char key)
            {
                var a=run;
                if(!a.Move(key))return;
                tape.Append(key);
                var stroke=a.Position-practice[a.ticks-1];
                if(Mathf.Abs(stroke.x)>.042f)facing=stroke.x<0?-1:1;
                practice[a.ticks]=a.Position;
                path.positionCount=a.ticks+1;
                path.SetPosition(a.ticks,a.Position);
                if(split<0 && a.ticks<=old.End && (a.Position-old.At(a.ticks)).sqrMagnitude>=1)split=a.ticks;
                if(a.home || a.lost){Compare();DiveAudio.Play(a.lost?"HullStress":"Click",.24f);}
                else if(a.called==a.ticks-1)DiveAudio.Play("Bell",.21f);
                else if(a.dropped==a.ticks-1 || a.Air==20)DiveAudio.Play("EchoBlip",.17f);
            }
            static void Kick(FirstPersonBodyVisuals.SuitSide limb,float stroke,float side)
            {
                float kick=side*Mathf.Sin(stroke);
                limb.thigh.localRotation=Quaternion.Euler(-9+19*kick,0,side*4);
                limb.shin.localRotation=Quaternion.Euler(24+side*14*Mathf.Sin(stroke-.87f),0,0);
                limb.boot.localRotation=Quaternion.Euler(26,side*6,0);
                limb.sleeve.localRotation=Quaternion.Euler(-112+15*kick,0,side*17);
                limb.forearm.localRotation=Quaternion.Euler(-31-9*kick,0,0);
            }
            void Draw(Label title,Label help)
            {
                var a=run;
                if(chart.gameObject.activeSelf)
                {
                    earlier.localPosition=Left+old.At(cursor)*scale;
                    later.localPosition=Right+practice[Mathf.Min(a.ticks,cursor)]*scale;
                    float pulse=1+.12f*Mathf.Sin(Time.unscaledTime*3);
                    earlier.localScale=later.localScale=Vector3.one*pulse;
                    string changed=split>=0?$"1 m apart at {split*.1f:0.0} s":$"First dive {old.End*.1f:0.0} s";
                    int best=a.bell?log.bellBest:log.ventBest;
                    string result=a.home?(a.bell?"Bell":"Vent")+"  "+a.Score+"  ·  "+(a.Score>best?"New best":"Best "+best):
                        !a.lost?"Paused":a.x<0?(a.called<0?"Air out · call Q sooner":a.Wait>0?"Late bell · try 1":"Air out · swim up"):
                        a.Packed?"Air out · F to shed pack":"Air out · try 2";
                    title.text=$"{result}   ·   {(old.timed?"":"Est. ")}{changed}   ·   View {cursor*.1f:0.0} s";
                    help.text="Gold   Original   ·   Blue   Drill   ·   A / D   Scrub   ·   "+
                        (a.home?"E   Log   ·   ":a.lost?"":"Space   Resume   ·   ")+"R   Retry";
                    return;
                }
                float t=Time.unscaledTime;
                float progress=a.called<0?0:1-(float)a.Wait/a.delay;
                bell.localPosition=new Vector3(OffingDive.BellX*.01f,2.03f-progress*.98f,.199f);
                cable.SetPosition(0,bell.localPosition+Vector3.up*.94f);
                cable.SetPosition(1,bell.localPosition+Vector3.up*3.1f);
                air.sharedMaterial=a.Air<=20?gold:blue;
                air.SetPosition(0,new Vector3(-4.67f,-1.82f,-.54f));
                air.SetPosition(1,new Vector3(4.67f*(2f*a.Air/a.initial-1),-1.82f,-.54f));
                for(int i=0;i<drift.Length;i++)
                    drift[i].localPosition=new Vector3((Mathf.Repeat(i*1.84f+t*.44f*Mathf.Sign(a.Current),11)-5.5f),
                        -.974f+.46f*Mathf.Cos(i*1.41f+t),.17f);
                diver.localPosition=a.Position+Vector3.back*.27f;
                halo.localPosition=diver.localPosition+Vector3.back*.21f;
                float rise=a.ticks==0?0:(a.Position-practice[a.ticks-1]).y;
                diver.localRotation=Quaternion.Euler(77-149*rise,facing*90,0);
                Kick(port,t*7.8f,-1);Kick(starboard,t*7.8f,1);
                bag.gameObject.SetActive(a.Packed || a.kit!=2);
                bag.localPosition=a.Packed?diver.localPosition+new Vector3(-facing*.12f,.131f,0):
                    Vector3.Lerp(practice[a.dropped],new Vector3(practice[a.dropped].x,-1.45f,0),(a.ticks-a.dropped)*.09f);
                if(!playing && a.ticks==0)
                {
                    string cargo=a.kit==2?"Light":a.load>0?"Heavy":"Pack";
                    int depth=log.safeDepth>0?log.safeDepth:log.depth;
                    int oxygen=log.safeAir>0?log.safeAir:log.air;
                    title.text=$"{SidePass.Exits[a.kit]}   ·   {depth} m   ·   Suit {log.suit+1}   ·   {cargo}   ·   {oxygen}%   ·   {a.Air*.1f:0.0} s";
                    help.text="1  Early bell   2  Spare air   3  Light   ·   Space  Start   ·   Q + A W  Bell   ·   F + S D  Vent";
                    return;
                }
                string bellState=a.called<0?"Q bell":a.Wait==0?"Bell ready":$"Bell {a.Wait*.1f:0.0} s";
                string route=a.x<0?"A + W   Rise left":a.Packed?"F   Drop pack for vent":
                    a.x<=a.lip+93?"S + D   Duck under reef":"D + W   Rise through vent";
                title.text=$"Air {a.Air*.1f:0.0} s   ·   {bellState}   ·   {(a.Current>0?"Flow →":"Flow ←")}   ·   {route}";
                help.text="WASD   Swim   ·   Q   Call bell left   ·   F   Shed pack   ·   Space   Compare   ·   R   Retry";
            }
            internal void Pause()
            {
                if(playing)Compare();
                call=shed=false;
            }
            internal bool Update(VoyageInput input,Label title,Label help)
            {
                if(input.available)
                {
                    if(input.retry)Reset(run.kit);
                    if(!playing && run.ticks==0 && input.option>0)Reset(input.option-1);
                    if(input.start && !run.lost && !run.home)
                    {
                        if(playing)Compare();
                        else{playing=true;chart.gameObject.SetActive(false);reef.gameObject.SetActive(true);}
                    }
                    int dx=input.x;
                    if(playing)
                    {
                        if(dx!=0)facing=dx;
                        call|=input.pulse || input.ring;
                        shed|=input.pressed || input.action;
                        int dy=input.y;
                        elapsed+=Mathf.Min(.32f,Time.unscaledDeltaTime);
                        while(elapsed>=.1f && playing)
                        {
                            elapsed-=.1f;
                            Step(OffingDive.Control(dx,dy,call,shed));
                            call=shed=false;
                        }
                    }
                    else if(chart.gameObject.activeSelf)
                    {
                        scroll-=Time.unscaledDeltaTime;
                        if(dx!=0 && (scroll<=0 || input.moved))
                        {cursor=Mathf.Clamp(cursor+dx,0,Mathf.Max(run.ticks,old.End));scroll=.06f;}
                        if(run.home && input.save)return true;
                    }
                }
                Draw(title,help);
                return false;
            }
        }

        sealed class CastawayView
        {
            static readonly string[] Directions={"↑","→","↓","←"};
            static readonly string[] Finds={"OspreyMast","WayfarerSail","MatchbookLens","NightwatchWick","CalderaPulley","SwallowWheel","PuffinCase"};
            static readonly float[] Scale={.267f,.469f,5.26f,1.43f,.699f,.691f,.926f};
            readonly Transform camp,bench,walker,bar,actor,boat,marks;
            readonly Transform[] supplies=new Transform[7],targets=new Transform[7],dials=new Transform[3],locks=new Transform[3];
            readonly FirstPersonBodyVisuals.SuitSide left,right;
            readonly Camera camera;
            readonly int basis,prior,routes,finds;
            readonly LongVoyage voyage;
            internal readonly StringBuilder steps=new(CastawayRun.MaxMoves);
            internal CastawayRun run;
            internal bool ashore,launched;
            float repeat,blocked;
            static Vector3 Cell(int n)=>new((n%7-3)*1.078f,.163f,(n/7-2)*.847f);
            static Transform Ring(Transform root,Vector3 at,float size,int tint)
            {
                var circle=FoundryPart("ChorusRipple",root,at);
                circle.localScale=Vector3.one*size;
                TintStudy(circle,tint);
                return circle;
            }
            internal CastawayView(CoopSession owner,Transform room,Camera lens,int seed,OffingBook log,LongVoyage voyage=null)
            {
                this.voyage=voyage;
                basis=seed;prior=voyage?.opening??log.escape;routes=log.shoreRoutes;finds=log.shoreFinds;
                camera=lens;
                camp=NewPart("The wreck and the far bank",room,Vector3.zero);
                bench=NewPart("Salvage rig",room,Vector3.zero);
                var random=new System.Random(seed);
                for(int side=-1;side<=1;side+=2)
                {
                    var shore=FoundryPart("NacreBank",camp,new Vector3(0,.093f,side*1.273f));
                    shore.localScale=new Vector3(.732f,.418f,.39f);
                    TintStudy(shore,56);
                    for(int j=0;j<4;j++)
                    {
                        var outcrop=FoundryPart("WayfarerIsland",camp,new Vector3(side*(3.937f+.371f*(float)random.NextDouble()),
                            .038f,(j-1.5f)*1.176f));
                        float spread=Mathf.Sin(seed%97+j*9.42f+side*1.86f+j*.65f);
                        outcrop.localScale=new Vector3(.591f+.083f*spread,.622f-.12f*spread,.756f+.116f*spread);
                        outcrop.localRotation=Quaternion.Euler(0,random.Next(360),0);
                        if(side<0?j==0 || j==3:j==1)
                            Haven("SeaPalm",outcrop,Vector3.up*.167f,.288f+.058f*spread);
                        else
                        {
                            var driftwood=FoundryPart("TidepoolDebris",outcrop,new Vector3(-.123f,.202f,.081f));
                            driftwood.localScale=Vector3.one*(.219f+.068f*spread);
                            driftwood.localRotation=Quaternion.Euler(5,38*j,11*side);
                        }
                    }
                }
                for(int cell=0;cell<35;cell++)if(cell/7!=2)Ring(camp,Cell(cell),.137f,37);
                for(int i=1;i<=5;i+=2)Ring(camp,Cell(14+i)-Vector3.up*.134f,.29f,37);
                bar=FoundryPart("CinchWall",camp,Vector3.zero);
                bar.localScale=new Vector3(.158f,.213f,.239f);
                TintStudy(bar,36);
                Ring(bar,Vector3.up*.317f,1.52f,40);
                boat=FoundryPart("WayfarerSkiff",camp,Cell(CastawayRun.Wreck)+new Vector3(0,-.037f,-.324f));
                boat.localScale=Vector3.one*.958f;
                boat.localRotation=Quaternion.Euler(0,86,-24);
                var mast=FoundryPart("OspreyMast",boat,new Vector3(-.039f,.089f,0));
                mast.localScale=Vector3.one*.316f;mast.localRotation=Quaternion.Euler(74,0,0);
                for(int i=0;i<7;i++)
                {
                    supplies[i]=FoundryPart(Finds[i],camp,Vector3.zero);
                    supplies[i].localScale=Vector3.one*Scale[i];
                    targets[i]=Ring(camp,Vector3.zero,.354f,i==6?40:55);
                }
                walker=NewPart("Castaway",camp,Vector3.zero);
                actor=owner.DisplaySuit(walker,owner.local.Profile.SuitIndex,0);
                actor.localScale=Vector3.one*.439f;
                left=new FirstPersonBodyVisuals.SuitSide(actor,"Left");
                right=new FirstPersonBodyVisuals.SuitSide(actor,"Right");
                marks=Ring(walker,Vector3.up*.01f,.232f,40);
                FoundryPart("SwallowBasin",bench,Vector3.zero);
                for(int i=0;i<3;i++)
                {
                    var seat=new Vector3((i-1)*.88f,.104f,0);
                    var gear=dials[i]=NewPart("Rig "+(i+1),bench,seat);
                    FoundryPart("SwallowWheel",gear,Vector3.zero);
                    var pointer=FoundryPart("OspreyMast",gear,Vector3.up*.075f);
                    pointer.localRotation=Quaternion.Euler(90,0,0);
                    pointer.localScale=Vector3.one*.134f;
                    FoundryPart("NightwatchWick",gear,new Vector3(0,.071f,.284f)).localScale=Vector3.one*.326f;
                    locks[i]=Ring(bench,seat,.394f,40);
                    Ring(bench,seat+Vector3.forward*.466f,.058f,55);
                }
                Restart();
            }
            internal void Restart()
            {
                run=new CastawayRun(basis,prior);
                steps.Clear();ashore=true;launched=false;repeat=blocked=0;
                if(voyage is {suggested:>0} && voyage.Plan(0)!=0)
                {
                    var key=(char)('1'+voyage.Plan(0));
                    if(run.Act(key))steps.Append(key);
                }
                walker.localPosition=Cell(run.at);
                for(int i=0;i<supplies.Length;i++)
                {
                    var p=Cell(run.stations[i]);
                    supplies[i].localPosition=p+Vector3.up*(i==3 || i==4?.207f:.034f);
                    targets[i].localPosition=p;
                }
            }
            internal void Hide()
            {
                ashore=false;camp.gameObject.SetActive(false);bench.gameObject.SetActive(false);
            }
            internal bool Step(char command)
            {
                if(!run.Act(command)){blocked=.51f;return false;}
                blocked=0;steps.Append(command);
                if(command=='F' || run.Built)DiveAudio.Play(run.Built?"Bell":"EchoBlip",.197f);
                else if(run.bench || command=='Q')DiveAudio.Play("Click",.142f);
                return true;
            }
            internal bool Update(VoyageInput input,Label title,Label help)
            {
                if(input.available)
                {
                    if(input.retry)Restart();
                    else if(input.practice && !run.bench && voyage==null)return true;
                    else if(run.Built && input.start){launched=true;return true;}
                    else if(!run.Built)
                    {
                        repeat-=Time.unscaledDeltaTime;
                        if(input.option>0)Step((char)('0'+input.option));
                        else if(!run.bench)
                        {
                            if(input.pressed)Step('F');
                            else if(input.pulse)Step('Q');
                            else if(repeat<=0 || input.moved)
                            {
                                char move=VoyageInput.Walk(input.x,input.y);
                                if(move!=' '){Step(move);repeat=.228f;}
                            }
                        }
                    }
                }
                Draw(title,help);
                return false;
            }
            static void Stride(FirstPersonBodyVisuals.SuitSide limb,float phase)
            {
                limb.thigh.localRotation=Quaternion.Euler(phase*33,0,0);
                limb.shin.localRotation=Quaternion.Euler(Mathf.Max(0,-phase)*38,0,0);
                limb.sleeve.localRotation=Quaternion.Euler(-phase*22,0,0);
                limb.forearm.localRotation=Quaternion.Euler(-12,0,0);
            }
            void Draw(Label title,Label help)
            {
                float dt=Time.unscaledDeltaTime,t=Time.unscaledTime;
                var a=run;
                camp.gameObject.SetActive(!a.bench);bench.gameObject.SetActive(a.bench);
                camera.transform.localPosition=a.bench?new Vector3(0,2.33f,-.535f):new Vector3(0,6.29f,-5.37f);
                camera.transform.LookAt(camp.position+Vector3.up*.115f);
                string rig=CastawayRun.Rigs[a.kit];
                if(a.bench)
                {
                    for(int i=0;i<3;i++)
                    {
                        dials[i].localRotation=Quaternion.Slerp(dials[i].localRotation,Quaternion.Euler(0,a.dials[i]*90,0),1-Mathf.Exp(-dt*19));
                        locks[i].gameObject.SetActive(a.dials[i]==0);
                    }
                    title.text=a.Built?rig+" ready   ·   +"+a.Bonus+(a.Chart?"   ·   Chart opens wider gates":""):
                        rig+"   ·   "+CastawayRun.Gearing[a.kit]+"   ·   1 "+Directions[a.dials[0]]+"   2 "+Directions[a.dials[1]]+"   3 "+Directions[a.dials[2]];
                    help.text=a.Built?"Space   Launch   ·   A / D   Steer through three gates   ·   R   Restart":
                        "1 / 2 / 3   Turn linked wheels   ·   Point all three up   ·   R   Restart";
                }
                else
                {
                    var destination=Cell(a.at);
                    var travel=destination-walker.localPosition;
                    if(travel.sqrMagnitude>.002f)actor.localRotation=Quaternion.LookRotation(travel);
                    walker.localPosition=Vector3.MoveTowards(walker.localPosition,destination,dt*5.79f);
                    float stride=Mathf.Clamp01(travel.magnitude*6)*Mathf.Sin(t*19);
                    Stride(left,stride);Stride(right,-stride);
                    marks.localScale=Vector3.one*(.247f+.026f*Mathf.Sin(t*5));
                    int ford=a.at/7==2?a.at%7:a.Ford;
                    bar.localPosition=Cell(14+ford)-Vector3.up*.071f;
                    for(int i=0;i<supplies.Length;i++)
                    {
                        bool here=(a.held&1<<i)==0;
                        supplies[i].gameObject.SetActive(here);
                        targets[i].gameObject.SetActive(here && (i==6 || (a.Pair&1<<i)!=0));
                        targets[i].localScale=Vector3.one*(.337f+.041f*Mathf.Sin(t*3+i));
                    }
                    blocked-=dt;
                    int index=a.Here;
                    string spot=index>=0 && (a.held&1<<index)==0?"F   Take "+CastawayRun.Parts[index]:
                        a.at==CastawayRun.Wreck && a.Supplied?"F   Assemble":a.Supplied?"Return to skiff":
                        a.at/7==2?"Cross now":blocked>0?"Q   Wait for the bar":a.at/7 is 1 or 3?
                        "Bar  "+(a.Ford==1?"left":a.Ford==3?"middle":"right"):"Follow the gold rings";
                    int first=a.kit*2;
                    string Missing(int item)=>(a.held&1<<item)==0?CastawayRun.Parts[item]:"got it";
                    title.text=CastawayRun.Shores[a.opening]+"   ·   "+rig+"   "+Missing(first)+" + "+Missing(first+1)+"   ·   "+spot;
                    help.text="WASD   Walk   ·   1–3   Rig   ·   F   Use   ·   Q   Wait   ·   R   Reset   ·   P   Skiff only";
                    if(voyage!=null)
                    {
                        string mark=voyage.suggested>0 && ((voyage.suggested-1)/3%2)==1?"   ·   Find chart":"";
                        help.text="WASD   Walk   ·   1–3   Rig   ·   F   Use   ·   Q   Wait   ·   R   Reset"+mark;
                    }
                }
                if(!a.Built && a.moves>=CastawayRun.MaxMoves)help.text="Tide is in   ·   R   Retry this island";
                else if(!a.Built && a.moves>=CastawayRun.MaxMoves-15)title.text=(CastawayRun.MaxMoves-a.moves)+" turns   ·   "+title.text;
            }
            internal string Next
            {
                get
                {
                    int links=routes|(run.opening>0?1<<((run.opening-1)*3+run.kit):0);
                    int charts=finds|(run.Chart?1<<run.kit:0);
                    return CastawayRun.Shores[run.kit+1]+"   ·   Routes "+HarborLog.Bits(links)+"/9   ·   Charts "+HarborLog.Bits(charts)+"/3";
                }
            }
        }

        sealed partial class Offshore
        {
            internal readonly int revision,mode,photo;
            internal readonly StringBuilder tape=new(368);
            readonly int seed,law;
            internal SidePass run;
            internal bool playing,pulse;
            internal int nextLoan;
            readonly Transform[] tools;
            internal float delta;
            internal readonly DiveStudy exercise;
            internal readonly CastawayView beach;
            readonly Transform skiff,cloth,coast,star;
            readonly Transform rudder,guide;
            readonly Transform[] buoys=new Transform[6],meals=new Transform[3];
            readonly Material harbor,horizon;
            readonly float lightAtSea;
            readonly Camera camera;
            internal Offshore(CoopSession session,Transform room,Camera lens,OffingBook log,int course,int world,int stamp,LongVoyage voyage=null)
            {
                passage=voyage;
                mode=course;revision=log.revision;law=voyage?.law??log.ActiveLaw;
                photo=voyage?.Ticket??stamp;seed=voyage?.Basis??log.VoyageSeed(mode,world,stamp);
                camera=lens;
                if(mode==0){exercise=new DiveStudy(session,room,lens,log);return;}
                coast=NewPart("Lee shore",room,Vector3.zero);
                skiff=NewPart("Loan skiff",room,Vector3.zero);
                FoundryPart("WayfarerSkiff",skiff,Vector3.zero);
                cloth=FoundryPart("WayfarerSail",skiff,new Vector3(0,.131f,.078f));
                star=FoundryPart("SwallowFloat",skiff,new Vector3(0,.233f,-.246f));
                star.localScale=Vector3.one*.344f;
                skiff.localScale=Vector3.one*.652f;
                bool evening=voyage is {source:4,stage:0}?voyage.dusk: voyage!=null?voyage.Front==1:stamp>0 && stamp%10<4;
                horizon=StudioSky(camera,evening?1:2);
                var surface=GameObject.CreatePrimitive(PrimitiveType.Quad);
                surface.GetComponent<Collider>().enabled=false;
                surface.transform.SetParent(room,false);
                surface.transform.localPosition=Vector3.forward*3.5f;
                surface.transform.localRotation=Quaternion.Euler(90,0,0);
                surface.transform.localScale=Vector3.one*48;
                harbor=new Material(Resources.Load<Shader>("Haven/SlackWater"));
                surface.GetComponent<MeshRenderer>().sharedMaterial=harbor;
                var lamp=NewPart("East light",room,new Vector3(-1.521f,3.24f,-1.05f)).gameObject.AddComponent<Light>();
                lamp.range=13;lamp.intensity=5.32f;
                lamp.color=evening?new Color(1,.682f,.411f):new Color(.847f,.955f,1);
                var roll=new System.Random(seed);
                lightAtSea=evening?2:1;
                var islands=new Vector4[14];
                for(int i=0;i<14;i++)
                {
                    var shoal=FoundryPart("WayfarerIsland",coast,new Vector3((i%2==0?1:-1)*(2.636f+.612f*(float)roll.NextDouble()),-.046f,-.88f+1.053f*i));
                    float span=.723f+.654f*(float)roll.NextDouble();
                    int style=(i*7+(seed&7))%9;
                    float height=style switch {0 or 5=>.39f,3 or 6=>1.38f,_=>.69f+.22f*Mathf.Cos(i*2.93f)};
                    float breadth=span*(style==0?1.19f:.94f);
                    float reach=span*(1.08f+.269f*Mathf.Sin(i*2.17f));
                    shoal.localScale=new Vector3(breadth,span*height,reach);
                    float angle=roll.Next(360);
                    shoal.localRotation=Quaternion.Euler(0,angle,0);
                    float yaw=Mathf.Abs(Mathf.Cos(angle*Mathf.Deg2Rad));
                    var pos=shoal.localPosition;
                    pos.z+=.442f*Mathf.Cos(i*1.71f);
                    pos.y=-.036f*height-.022f*Mathf.Sin(i*.94f);
                    float x=Mathf.Lerp(reach*.663f,breadth*.815f,yaw);
                    float z=Mathf.Lerp(breadth*.815f,reach*.663f,yaw);
                    pos.x=Mathf.Sign(pos.x)*Mathf.Max(2.09f+x,Mathf.Abs(pos.x)+.36f*Mathf.Sin(i*2.19f));
                    shoal.localPosition=pos;
                    islands[i]=new Vector4(pos.x,pos.z,x,z);
                    if(style is 3 or 6)
                        FoundryPart("OspreyStack",shoal,new Vector3(.147f,.121f,.037f)).localScale=Vector3.one*.236f;
                    else if(style is 1 or 4 or 7)
                    {
                        // A palm sits on the mound, beside the ridge. Vary the
                        // clump rather than planting the same tuft on each islet.
                        Haven("SeaPalm",shoal,new Vector3(.124f,.203f,-.135f),.253f+.046f*(i%3))
                            .localRotation=Quaternion.Euler(0,angle*1.31f,0);
                        if(style==7)Haven("SeaPalm",shoal,new Vector3(-.192f,.139f,-.198f),.19f)
                            .localRotation=Quaternion.Euler(0,angle-75,0);
                    }
                }
                harbor.SetVectorArray("_Islets",islands);
                for(int i=0;i<6;i++)
                {
                    buoys[i]=FoundryPart("SwallowFloat",coast,Vector3.zero);
                    buoys[i].localScale=Vector3.one*.391f;
                    if(i>=3)continue;
                    var meal=meals[i]=PelagicBody.Create(52+i,coast).transform;
                    meal.localScale=Vector3.one*FishSchool.ModelScale(.37f);
                }
                if(mode==1)
                {
                    beach=new CastawayView(session,room,camera,seed,log,voyage);
                    rudder=FoundryPart("TernValve",skiff,new Vector3(0,.184f,-.439f));
                    rudder.localScale=Vector3.one*.736f;
                    guide=FoundryPart("ChorusRipple",coast,Vector3.zero);
                    TintStudy(guide,40);
                    coast.gameObject.SetActive(false);skiff.gameObject.SetActive(false);
                }
                else if(voyage!=null)
                {
                    guide=FoundryPart("ChorusRipple",coast,Vector3.zero);
                    TintStudy(guide,40);
                }
                if(mode==2)
                {
                    tools=new Transform[3];
                    // Each choice has a recognisable piece of borrowed hardware.
                    tools[0]=FoundryPart("DraftKeel",skiff,new Vector3(0,.233f,-.562f));
                    tools[1]=FoundryPart("DraftBrake",skiff,new Vector3(0,.192f,-.558f));
                    tools[2]=FoundryPart("DraftPaddle",skiff,new Vector3(0,.208f,-.219f));
                }
                Reset(mode==3 && law!=0?law-1:voyage?.Plan(0)??0);
            }
            internal void Reset(int kit)
            {
                var rig=beach?.launched==true?beach.run:null;
                run=new SidePass(mode,seed,kit,rig,law,passage);
                nextLoan=run.toolbox;
                tape.Clear();
                if(rig!=null)tape.Append('S').Append(beach.steps).Append('.');
                tape.Append((char)('0'+kit)).Append(photo.ToString("D6",System.Globalization.CultureInfo.InvariantCulture));
                playing=pulse=buffered=releaseSpace=false;delta=0;
            }
            internal void RecoverLeg()
            {
                if(!run.lost || mode is not (2 or 6))return;
                // A rehearsal can discard its failed leg, never the promises or
                // prior tools. Rebuild the prefix exactly as the host will.
                int completed=run.leg;
                var old=tape.ToString();
                Reset(run.kit);
                for(int i=7;i<old.Length && run.leg<completed;i++)Step(old[i]-'0');
            }
            internal bool VisitShore(VoyageInput input,Label title,Label help)
            {
                if(beach==null)return false;
                if(input.back && !beach.ashore)
                {
                    beach.Restart();Reset(0);
                    harbor.SetVector("_Inlet",Vector4.zero);
                    harbor.SetVector("_CurrentRule",Vector4.zero);
                    coast.gameObject.SetActive(false);skiff.gameObject.SetActive(false);
                }
                if(!beach.ashore)return false;
                if(run.ticks==0)
                {
                    if(!beach.Update(input,title,help))return true;
                    Reset(beach.run.kit);
                    playing=beach.launched && passage?.hold!=true;
                }
                beach.Hide();coast.gameObject.SetActive(true);skiff.gameObject.SetActive(true);
                Draw();
                title.text=run.Description()+"   ·   "+(beach.launched?"Cast off":"Skiff practice");
                help.text=beach.launched?"A / D   Steer   ·   B   Back to shore":"Space   Sail   ·   B   Back to shore";
                return true;
            }
            internal void Step(int key)
            {
                if(!run.Move(key))return;
                tape.Append((char)('0'+key));
                if(run.lost || run.home){playing=false;DiveAudio.Play(run.lost?"HullStress":"Click",.347f);}
                else if(run.choosing)
                {
                    nextLoan=passage is {suggested:>0}?passage.Plan(run.leg):run.toolbox;
                    playing=pulse=false;delta=0;releaseSpace=true;
                    DiveAudio.Play("Click",.28f);
                }
            }
            internal void Draw()
            {
                float t=Time.unscaledTime;
                var a=run;
                coast.localPosition=Vector3.back*a.travel*3.41f;
                harbor.SetVector("_Inlet",new Vector4(a.x,a.travel,lightAtSea,playing?1:0));
                skiff.localPosition=new Vector3(a.x,-.056f+.016f*Mathf.Sin(t*2),0);
                skiff.localRotation=Quaternion.Euler(Mathf.Sin(t*1.7f)*3,a.speed*28,-9*a.speed+Mathf.Cos(t*1.76f)*3);
                cloth.gameObject.SetActive(mode!=5 && (mode!=1 || a.Rule!=1));
                cloth.localRotation=Quaternion.Euler(0,189-88*a.Flow,0);
                star.gameObject.SetActive(mode==1 && a.Rule==1 || a.Ready);
                if(mode==2)
                {
                    for(int i=0;i<3;i++)tools[i].gameObject.SetActive(i==nextLoan);
                    tools[0].localRotation=Quaternion.Euler(0,180+a.speed*25,0);
                    tools[1].localRotation=Quaternion.Euler(3*Mathf.Sin(t*4),180+a.speed*17,0);
                    var pivot=tools[2];
                    pivot.localRotation=Quaternion.Euler(0,180,0);
                    pivot.localPosition=new Vector3(0,.208f,-.219f);
                    pivot.RotateAround(skiff.TransformPoint(.192f,.33f,-.219f),skiff.up,29*Mathf.Sin(t*3));
                    pivot.RotateAround(skiff.TransformPoint(.192f,.33f,-.219f),skiff.forward,9*Mathf.Cos(t*3));
                }
                if(a.HasLaw)
                {
                    cloth.localRotation=Quaternion.Euler(0,189-88*a.Flow+(a.LawIndex==1 && a.trim?62:0),0);
                    harbor.SetVector("_CurrentRule",new Vector4(a.LawIndex+1,a.Flow,a.HavenRadius,a.trim?1:0));
                    harbor.SetVector("_CurrentGates",new Vector4(a.Gate(0),a.Gate(1),a.Gate(2),a.travel));
                }
                if(mode==1)
                {
                    rudder.gameObject.SetActive(a.Rule==2);
                    rudder.localRotation=Quaternion.Euler(65,a.speed*94,0);
                    guide.gameObject.SetActive(a.charted && !a.home);
                    guide.localScale=Vector3.one*(.214f+.041f*Mathf.Sin(t*4));
                    guide.localPosition=new Vector3(a.Gate(a.leg),.033f,(a.leg+1)*3.41f);
                }
                else if(passage!=null)
                {
                    // A low ripple under the subject keeps the target legible
                    // against the sail. It contracts as the action window opens.
                    bool reading=!a.home && !a.fired && !a.lost;
                    guide.gameObject.SetActive(reading);
                    if(reading)
                    {
                        float approach=Mathf.Clamp01((a.Limit-a.travel-a.ApproachTime)*1.6f);
                        float offset=a.HasLaw?a.Drift:0;
                        guide.localPosition=new Vector3(a.Gate(a.leg)+offset,.026f,a.Limit*3.41f);
                        guide.localScale=Vector3.one*(.193f+.191f*approach);
                    }
                }
                for(int j=0;j<3;j++)
                {
                    float z=(j+1)*3.41f;
                    var mark=new Vector3(a.Gate(j),-.029f,z);
                    for(int side=0;side<2;side++)
                    {
                        var q=buoys[j*2+side];
                        q.localPosition=mark+Vector3.right*(side==0?-a.Width:a.Width)+Vector3.up*(.018f*Mathf.Sin(t*2+j)+
                            (a.LawIndex==0?(a.trim?.295f:.154f):0));
                        q.localRotation=Quaternion.Euler(0,14*t,4*Mathf.Sin(t*1.6f+j));
                    }
                    var fish=meals[j];
                    fish.gameObject.SetActive(a.HasLaw || mode is 5 or 6);
                    if(a.HasLaw)
                    {
                        float reach=a.LawIndex==1 && j!=a.leg?0:a.Drift;
                        float lift=a.LawIndex==1 && j!=a.leg?.081f:a.FishHeight;
                        fish.localPosition=mark+new Vector3(reach+.025f*Mathf.Sin(t*2+j),lift+.016f*Mathf.Sin(t*3+j),.039f);
                        fish.localRotation=Quaternion.Euler(0,(a.reversed?-90:90)+Mathf.Sin(t*3)*18,7*Mathf.Sin(t+j));
                    }
                    else
                    {
                        fish.localPosition=mark+new Vector3(.108f*Mathf.Sin(t*2+j),a.Window && j==a.leg?.126f:-.012f,.078f);
                        fish.localRotation=Quaternion.Euler(0,90+Mathf.Sin(t*3)*27,12*Mathf.Sin(t+j));
                    }
                }
                // Allow the full stern brake to clear the bottom of the frame.
                camera.transform.localPosition=new Vector3(a.x*.47f,1.492f,-3.396f);
                camera.transform.LookAt(skiff.parent.position+new Vector3(a.x*.57f,.127f,1.382f));
            }
            internal void Dispose()
            {
                exercise?.Dispose();
                if(harbor)Destroy(harbor);
                if(horizon)Destroy(horizon);
            }
        }

        Offshore sideView;
        void OpenSide(int mode,int stamp)
        {
            if(!ledgerOpen || Race || OwnBerth is not Berth b || !AtHomePier(b,local.Body.position) ||
                !b.book.Offing.Allows(b.book,mode,stamp) || stamp!=0 && (!FieldAlbum.AccountPlate(out int photo) || stamp!=photo))return;
            OpenStudy(19,"Offing","Return to shipwright",new Color(.098f,.316f,.393f),28);
            sideView=new Offshore(this,researchRoom,researchLens,b.book.Offing,mode,b.routeSeed,stamp);
            SideTick();
        }
        void SideTick()
        {
            var s=sideView;
            if(s==null || !ledgerOpen || Race || OwnBerth is not Berth b || !AtHomePier(b,local.Body.position) ||
                b.book.Offing.revision!=s.revision || b.dock!=observedPlot){CloseStudy();return;}
            var input=s.ReadControls();
            SailCrossing(s,b,input);
            if(input.pad && sideView==s && benchHelp!=null)s.PadLabels(ledger.Q<Label>("inhabitant"),benchHelp);
        }
        void SailCrossing(Offshore s,Berth b,VoyageInput input)
        {
            if(s.legend!=null){LegendTick(s,b,input);return;}
            if(s.exercise!=null)
            {
                if(s.exercise.Update(input,ledger.Q<Label>("inhabitant"),benchHelp))
                    Order(120,0,0,s.revision,s.exercise.tape.ToString());
                return;
            }
            if(s.beach!=null && s.VisitShore(input,ledger.Q<Label>("inhabitant"),benchHelp))return;
            var a=s.run;
            if(input.available)
            {
                if(input.retry){s.Reset(a.kit);a=s.run;}
                if(input.back && a.lost && s.mode is 2 or 6){s.RecoverLeg();a=s.run;}
                int option=input.option;
                if(a.choosing && !s.playing && option>0)s.nextLoan=option-1;
                if(option>0 && a.ticks==0 && !s.playing && s.beach?.launched!=true && a.mode is 1 or 2 or 3 or 6)
                    s.Reset(a.mode==6?a.kit^(1<<(option-1)):option-1);
                a=s.run;
                if(s.passage?.hold==true)
                {
                    if(!input.held)s.releaseSpace=false;
                    s.playing=input.held && !s.releaseSpace && !a.home && !a.lost;
                }
                else if(input.start && !a.home && !a.lost)s.playing=!s.playing;
                if(input.pulse && s.playing)s.pulse=true;
                if(s.playing)
                {
                    s.buffered|=input.pressed;
                    s.delta+=Mathf.Min(.32f,Time.unscaledDeltaTime);
                    while(s.delta>=.1f && s.playing)
                    {
                        s.delta-=.1f;
                        int drive=input.x;
                        int swap=a.mode==2 && a.choosing?(s.nextLoan-a.toolbox+3)%3:
                            a.mode==6 && input.motor?2:s.pulse && (a.mode!=2 || a.HasLaw)?1:0;
                        s.Step(drive+1+(input.action || s.buffered?3:0)+swap*6);
                        s.pulse=s.buffered=false;
                    }
                }
                else s.pulse=s.buffered=false;
                if(a.home && input.save)
                {
                    if(s.passage==null)Order(120,s.mode,0,s.revision,s.tape.ToString());
                    else Order(120,8,13,s.revision,s.tape.ToString());
                }
            }
            s.Draw();
            string status=a.home?"Home   ·   "+a.Score:a.lost?"Missed gate":$"{a.leg+1}/3   ·   {a.DriftReadout}   ·   {a.ApproachCue}   ·   {a.shots} frames";
            if(a.HasLaw && s.mode!=3)status+="   ·   "+(s.mode==6 && a.LawIndex==2 && (a.kit&1)!=0?
                "Keep bell quiet":SidePass.Questions[a.LawIndex]);
            ledger.Q<Label>("inhabitant").text=a.Description()+"   ·   "+status;
            if(s.passage!=null && (a.home || !a.lost && (s.mode==5 || !s.playing && a.ticks==0)))
            {
                s.RouteHelp(ledger.Q<Label>("inhabitant"),benchHelp);
                return;
            }
            string toggle=s.passage?.hold==true?"Hold Space  Sail":s.playing?"Space  Pause":"Space  Resume";
            if(s.mode is 2 or 6 && a.lost)
            {
                string reason=a.noisy?"Silence broken":a.startedMotor?"Motor used on the glide":
                    a.missedLive?"Missed a live return":s.mode==2 && !a.fired?"Tool unused":"Outside the gate";
                ledger.Q<Label>("inhabitant").text=reason+"   ·   Leg "+(a.leg+1);
                benchHelp.text="B  Rescue to start of leg   ·   R  New attempt   ·   Leave freely without logging";
                return;
            }
            if(s.mode==6 && !a.home)
            {
                string power=(a.kit&1)!=0?"Quiet · No motor or bell":a.NoMotor?"Glide · No motor":"Shift  Motor";
                benchHelp.text=a.ticks==0 && !s.playing?
                    "1  Quiet   ·   2  Return live at every gate   ·   3  Glide home   ·   Space  Sail":
                    "A / D  Steer   ·   "+power+"   ·   F  Return fish   ·   "+toggle+"   ·   R  Retry";
                return;
            }
            if(s.mode is 2 or 3 && !a.home && !a.lost)
            {
                bool loan=s.mode==2;
                string trial=loan && !s.playing?a.Setup(s.nextLoan):a.Description();
                if(loan && a.HasLaw)trial+="   ·   "+SidePass.Laws[a.LawIndex];
                ledger.Q<Label>("inhabitant").text=trial+"   ·   "+(a.leg+1)+"/3   ·   "+a.DriftReadout+"   ·   "+a.ApproachCue;
                benchHelp.text=loan && !s.playing && (a.choosing || a.ticks==0)?
                    "1  Keel   ·   2  Brake   ·   3  Paddle   ·   "+(s.passage?.hold==true?"Hold Space  ":"Space  ")+(s.nextLoan==a.previous?"Keep and sail":"Take and sail"):
                    !loan && !s.playing && a.ticks==0?"1  Float   ·   2  Shade   ·   3  Bell   ·   Space  Sail   ·   F  Study the fish":
                    "A / D  Steer   ·   "+(loan?"F  Use tool"+(a.HasLaw?"   ·   "+SidePass.Questions[a.LawIndex]:""):
                    SidePass.Questions[a.Rule]+"   ·   F  Study")+"   ·   "+toggle+"   ·   R  Retry";
                return;
            }
            if(s.mode==5)
            {
                int best=b.book.Offing.ReefBest;
                ledger.Q<Label>("inhabitant").text=(best>0?"Sunlit Reef   ·   Best "+best:"Reef practice")+"   ·   "+status;
                benchHelp.text=a.home?"E   Log   ·   R   Replay   ·   Dive at Sunlit Reef and follow one feeding fish to beat the skiff score.":
                    a.lost?"R   Retry   ·   Settle before each gate. Hold F as it crosses.":
                    "Space   Sail / pause   ·   A / D   Steer   ·   Hold F when steady at each gate   ·   R   Retry";
                return;
            }
            if(s.beach!=null)
            {
                benchHelp.text=a.home?"E   Log   ·   R   Sail   ·   B   Shore"+(s.beach.launched?"   ·   Next   "+s.beach.Next:""):
                    a.lost?"R   Retry crossing   ·   B   Shore":"A / D   Steer   ·   Hold F   Frame   ·   "+toggle+"   ·   R   Retry   ·   B   Shore";
                return;
            }
            benchHelp.text=a.home?"E   Log score   ·   R   Replay":a.lost?"R   Retry   ·   F at the gate for drafts, reef and live returns":
                a.ticks==0 && !s.playing?"1 – 3   Setup   ·   Space   Sail   ·   A / D   Steer":"A / D   Steer   ·   Hold F   Frame   ·   Q   Tool / bell   ·   Space   Pause   ·   R   Retry";
        }
    }
}

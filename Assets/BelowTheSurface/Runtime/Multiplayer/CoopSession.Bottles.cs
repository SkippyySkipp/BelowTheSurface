using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        int bottleStop,bottleVariant,bottleRemove;
        bool bottlePad;
        DivePlot FindBottle(out int ordinal,out int captain)
        {
            ordinal=captain=0;
            foreach(var key in seenPlots)
            {
                if(!berths.TryGetValue(key.Item1,out var b) || b.book?.Cove(key.Item2) is not {Station:true,Landed:true} site ||
                    FieldFocus(local,site)!=0)continue;
                ordinal=key.Item2;captain=key.Item1;
                return site;
            }
            return null;
        }
        DivePlot CourseSite(BottleRoute course)
        {
            foreach(var card in berths.Values)
            {
                if(card.book?.coves==null)continue;
                foreach(var c in card.book.coves)if(course.Plays(c))return c;
            }
            return null;
        }

        string BottleBearing(BottleRoute course,Transform eye)
        {
            var plot=CourseSite(course);
            if(plot is not {Landed:true,Station:true})return "Course unavailable   ·   Cancel in K / Bottles";
            if(course.Returning || (eye.position-plot.Pivot).sqrMagnitude>32*32)
                return "South post   ·   "+SignalBearing(eye,plot.Post);
            if(!course.Ready)return "Photograph 3 stamps   ·   "+course.count+" / 3   ·   Bow or stern";
            if(course.Handling)return course.CargoHint+"   ·   "+SignalBearing(eye,course.Goal(plot,FulmarLine.Clock));
            if(course.step==3)return (course.floating?"Lift bag":"Letter")+"   ·   "+BottleRoute.Marks[course.Target];
            return $"Trace {course.step+1} / 3   ·   K   /   Bottles   /   Photo";
        }

        static int BottleFocus(Diver d,DivePlot site,BottleRoute run)
        {
            if(!run.Plays(site) || !site.Station || !site.Landed || run.Returning)return -1;
            var eye=d.Motor.View;
            if(run.step==3)return Aimed(eye,run.Goal(site,FulmarLine.Clock),run.Handling?2.93f:2.48f,.944f)?6:-1;
            for(int i=0;i<6;i++)
            {
                if(!run.Ready && BottleRoute.Digit(run.route,3)==i)continue;
                Vector3 p=site.Point(BottleRoute.Mark(i));
                if(Vector3.Dot(eye.position-p,BottleRoute.Face(i))>.24f && Aimed(eye,p,2.74f,.94f))return i;
            }
            return -1;
        }

        void BottleOrder(int id,Peer p,DivePlot plot,CoopInput request)
        {
            var d=p.Diver;
            int op=request.slot,option=request.specimen;
            if(op==27){LawOrder(id,p,plot,request);return;}
            var run=d.Profile.Harbor.Course;
            if(!CanVisit(d) || run.revision!=request.quotePlayers || !plot.Station || !plot.Landed ||
                !peers.TryGetValue(request.rescueTarget,out var owner))return;
            string message;
            if(op is >=20 and <=23)
            {
                if(run.active || FieldFocus(d,plot)!=0 || op==22 && id!=request.rescueTarget)return;
                int recipe=op switch
                {
                    20=>BottleRoute.Code(plot,BottleRoute.Shuffle(unchecked(plot.seed+run.revision*673)),option==1),
                    21=>plot.course,
                    22=>0,
                    _=>option
                };
                if(recipe<=0 && op!=22 || !run.Begin(plot,recipe,option,Now))return;
                message=run.drafting?"Letter placed. Record three other stamps.":BottleRoute.TaskName(recipe)+"   ·   Check your prints in K / Bottles.";
            }
            else if(!run.Plays(plot))return;
            else if(op==26)
            {
                if(FieldFocus(d,plot)!=0 || run.drafting && id!=request.rescueTarget || !run.Finish(plot,Now))return;
                message=BottleRoute.TaskName(run.previous)+" delivered. Recipe "+run.previous+"   ·   Remixes in K / Bottles.";
            }
            else
            {
                int focus=BottleFocus(d,plot,run);
                if(focus<0 || option!=focus)return;
                var target=focus==6?run.Goal(plot,FulmarLine.Clock):plot.Point(BottleRoute.Mark(focus));
                if(school.Obstructed(d.Motor.View,(target-d.Motor.View.position)*.84f))return;
                if(op==24 && run.Photograph(focus,Now))
                {
                    message=run.Ready?"Prove your route. Start again at the first print.":"Print "+run.count+" / 3 taken.";
                }
                else if(op==25)
                {
                    if(run.Handling)
                    {
                        if(focus!=6 || !run.GuideCargo(plot,d.Motor.View.position,d.Motor.Velocity.magnitude,FulmarLine.Clock))return;
                    }
                    else if(!run.Visit(focus==6?run.Target:focus,FulmarLine.Clock))return;
                    message=run.Returning?"Return to the south post.":run.Handling?run.CargoHint:
                        run.step==3?"Find the letter   ·   "+BottleRoute.Marks[run.Target]:"Stamp recorded. Find print "+(run.step+1)+".";
                }
                else return;
                if(d==local)d.Interaction.PlayDiveAction(false);
            }
            d.Profile.SaveHarbor();nextHarbor=0;
            Tell(id,message);
        }

        string BottlePrompt((int owner,int index) key,DivePlot plot,bool pressed)
        {
            var run=OwnBerth?.book?.bottle;
            if(run==null || !run.Plays(plot) || !plot.Station || !plot.Landed)return LawPrompt(key,plot,pressed);
            string button=$"[{local.Interaction.InteractKey}] ";
            if(run.Returning && FieldFocus(local,plot)==0)
            {
                if(pressed)PlotCommand(key.index,plot,26,0,key.owner);
                return button+(run.drafting?"Seal your course":"Deliver the bottle");
            }
            int n=BottleFocus(local,plot,run);
            if(n<0)return null;
            if(n==6)
            {
                if(run.Handling)
                {
                    long ms=FulmarLine.Clock;
                    if(run.Transit(ms)<.98f)return run.Escort?"Let the school swim ahead":"Follow the case up";
                    if(!run.CanGuide(plot,local.Motor.View.position,local.Motor.Velocity.magnitude,ms))return run.Approach;
                }
                if(pressed)PlotCommand(key.index,plot,25,6,key.owner);
                return button+(run.Handling?run.CargoHint:"Recover letter");
            }
            if(run.Ready && n!=run.Target)return "Another shape   ·   Check your print";
            if(!run.Ready)
            {
                for(int j=0;j<run.count;j++)if(BottleRoute.Digit(run.route,j)==n)return "Already photographed";
                if(pressed)
                {
                    var photo=BottlePrint(plot,n);
                    if(!photo)return "Camera unavailable";
                    if(lastBottlePrint)Destroy(lastBottlePrint);
                    lastBottlePrint=photo;
                    lastBottleSeed=plot.seed;lastBottleMark=n;
                    DiveAudio.Play("Click",.49f);
                    PlotCommand(key.index,plot,24,n,key.owner);
                }
                return button+"Photograph   ·   "+BottleRoute.Marks[n];
            }
            if(pressed)PlotCommand(key.index,plot,25,n,key.owner);
            return button+"Register print "+(run.step+1);
        }

        // Only stamp IDs cross the wire. The same fixed lens reconstructs the game
        // objects locally for a visitor. No screenshots, names or imported files.
        Texture2D lastBottlePrint;
        int lastBottleSeed,lastBottleMark;
        Texture2D BottlePrint(DivePlot plot,int n)
        {
            if((uint)n>=6 || plot==null || (local.Body.position-plot.Pivot).sqrMagnitude>35*35)return null;
            var basis=NewPart("Contact lens",transform,Vector3.zero).gameObject.AddComponent<Camera>();
            basis.enabled=false;
            var target=plot.Point(BottleRoute.Mark(n));
            basis.transform.position=target+BottleRoute.Face(n)*1.674f+plot.Angle*new Vector3(.451f,.32f,0);
            basis.transform.LookAt(target);
            basis.fieldOfView=39;
            basis.nearClipPlane=.035f;basis.farClipPlane=27;
            basis.aspect=16f/9;
            bool previous=crop;
            crop=false;
            try{return Expose(basis);}
            finally{crop=previous;Destroy(basis.gameObject);}
        }
        void CluePhoto(BottleRoute run,int mark)
        {
            var plot=CourseSite(run);
            if(plot==null || !plot.Landed || !plot.Station)return;
            StopViewing();
            bool cached=run.drafting && lastBottlePrint && lastBottleSeed==plot.seed && lastBottleMark==mark;
            inspection=cached?Instantiate(lastBottlePrint):BottlePrint(plot,mark);
            if(!inspection){HarborNotice("Swim closer to the course.");return;}
            observing=9;
            ledger.Q("observatory").style.display=DisplayStyle.Flex;
            ledger.Q("house-shop").style.display=DisplayStyle.None;
            ledger.Q<Label>("inhabitant").text="Plover   /   Look for this stamp at either end";
            ledger.Q<Button>("leave-pool").text="Back to bottles";
            var pane=ledger.Q<Image>("basin");
            pane.scaleMode=ScaleMode.ScaleToFit;
            pane.image=inspection;
        }
        void BottleInput(DivePlot plot,int ordinal,int captain)
        {
            var line=new VisualElement();line.AddToClassList("line");
            var field=petName=new TextField{maxLength=8};
            field.style.flexGrow=1;field.style.height=38;field.style.fontSize=19;
            var inner=field.Q("unity-text-input");
            if(inner!=null)
            {
                inner.style.backgroundColor=new Color(.039f,.141f,.184f);
                inner.style.color=new Color(1,.916f,.79f);
            }
            line.Add(field);
            var read=new Button(()=>
            {
                field.Blur();
                if(field.value.Length!=8 || !int.TryParse(field.value,out int code) || !BottleRoute.Fits(plot,code))
                {Guide("Code does not match this hull. Check roll and openings.");return;}
                bottlePad=false;
                PlotCommand(ordinal,plot,23,code,captain);
            }){text="Start"};
            read.AddToClassList("action");read.AddToClassList("gold");line.Add(read);rows.Add(line);
        }

        sealed partial class CoveView
        {
            Transform cargoGroup,cargoBody,cargoBag,cargoRing,kelpLane;
            Transform[] cargoFish;
            int rescueSpecies,kelpBank;
            void ShowKelpLane(DivePlot plot,BottleRoute run)
            {
                if(kelpLane && kelpBank!=run.Bank)
                {
                    RemoveWatchPart(kelpLane);
                    kelpLane=null;
                }
                if(!kelpLane)
                {
                    kelpBank=run.Bank;
                    kelpLane=NewPart("Sheltered passage",root,Vector3.zero);
                    kelpLane.position=plot.bed;
                    for(int j=0;j<9;j++)
                    {
                        // Alternate clumps and windows. The centre and both
                        // approaches stay open even on a badly listing packet.
                        bool outside=j%3==2;
                        float x=outside?8.92f:6.04f;
                        float z=(j/3-1)*3.49f+(j%3==0?-.87f:j%3==1?.77f:1.16f);
                        var basePoint=plot.bed+new Vector3(kelpBank*x,0,z);
                        basePoint.y=Seafloor.Height(basePoint)-.039f;
                        var frond=FoundryPart("CormorantKelp",kelpLane,Vector3.zero);
                        frond.position=basePoint;
                        float height=(plot.bed.y-basePoint.y+2.45f+.7f*Mathf.Cos(13.7f*j))*.59f;
                        frond.localScale=new Vector3(.82f,height,.87f);
                        frond.localRotation=Quaternion.Euler(0,129*j,0);
                        TintStudy(frond,37);
                    }
                }
                kelpLane.gameObject.SetActive(true);
            }
            void ShowRecovery(DivePlot plot,BottleRoute run,float time)
            {
                int fishId=run.Species;
                if(run.Kelp)ShowKelpLane(plot,run);
                else if(kelpLane)kelpLane.gameObject.SetActive(false);
                if(cargoGroup && rescueSpecies!=fishId)
                {
                    RemoveWatchPart(cargoGroup);
                    cargoGroup=cargoBody=cargoBag=null;cargoFish=null;
                }
                if(!cargoGroup)
                {
                    cargoGroup=NewPart("Packet rescue",root,Vector3.zero);
                    cargoRing=FoundryPart("ChorusRipple",cargoGroup,Vector3.zero);
                    TintStudy(cargoRing,40);
                    rescueSpecies=fishId;
                    if(run.Escort)
                    {
                        cargoFish=new Transform[3];
                        for(int j=0;j<3;j++)
                        {
                            var fish=cargoFish[j]=PelagicBody.Create(fishId,cargoGroup).transform;
                            fish.localScale=Vector3.one*FishSchool.ModelScale(j==0?.53f:.32f);
                        }
                    }
                    else
                    {
                        cargoBody=FoundryPart("PuffinCase",cargoGroup,Vector3.down*.18f);
                        cargoBag=FoundryPart("FlaskLift",cargoGroup,Vector3.up*.72f);
                    }
                }
                long now=FulmarLine.Clock;
                cargoGroup.gameObject.SetActive(true);
                cargoGroup.SetPositionAndRotation(run.Goal(plot,now),run.Kelp?Quaternion.identity:plot.Angle);
                if(!run.Escort)
                {
                    cargoBag.gameObject.SetActive(run.stop>1);
                    cargoBag.localScale=Vector3.one*Mathf.Lerp(.36f,1,run.stop==2?run.Transit(now):1);
                    cargoBody.localRotation=Quaternion.Euler(0,180,4*Mathf.Sin(time)*run.Direction);
                }
                else for(int j=0;j<3;j++)
                {
                    var fish=cargoFish[j];
                    float side=j==1?-1:j==2?1:0;
                    fish.localPosition=new Vector3(.45f*side,.11f*Mathf.Sin(time*2.41f+j),-.24f*Mathf.Abs(side)*run.Direction);
                    float facing=run.Direction<0?180:0;
                    float pitch=0;
                    if(run.Kelp)
                    {
                        float turn=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.73f,1,run.Transit(now)));
                        if(run.SeaRule==3 && run.stop==2)facing+=180*turn;
                        if(run.SeaRule==3 && run.stop==3)facing+=180*(1-turn);
                        pitch=run.Guard.y*26*turn;
                    }
                    fish.localRotation=Quaternion.Euler(pitch,facing+Mathf.Sin(time*2.1f+j)*14,side*9);
                }
                // The ring indicates the side from which to engage the line or lead the fish.
                var approach=run.Kelp?run.Guard:run.Escort?Vector3.forward*run.Direction:run.stop==1?Vector3.up:
                    run.stop==2?Vector3.right*run.Direction:Vector3.down;
                cargoRing.localPosition=approach*((run.Kelp?1.16f:.72f)+.057f*Mathf.Sin(2*time));
                cargoRing.localRotation=Quaternion.FromToRotation(Vector3.up,approach);
                cargoRing.localScale=Vector3.one*(run.Escort?.51f:.34f);
            }
            Transform message,lift;
            Material bottleGlass;
            bool signs;
            internal void ShowBottle(DivePlot plot,BottleRoute run,float distance,float now)
            {
                bool present=plot.Landed && plot.Station && hull && distance<74*74;
                if(present && !signs)
                {
                    for(int k=0;k<6;k++)
                    {
                        var stamp=NewPart(BottleRoute.Marks[k],hull,BottleRoute.Mark(k));
                        if(k>=3)stamp.localRotation=Quaternion.Euler(0,180,0);
                        FoundryPart("FlaskMark"+k,stamp,Vector3.zero);
                    }
                    signs=true;
                }
                if(present && run is {Handling:true} && run.Plays(plot))
                {
                    if(message)message.gameObject.SetActive(false);
                    ShowRecovery(plot,run,now);return;
                }
                if(cargoGroup)cargoGroup.gameObject.SetActive(false);
                if(kelpLane)kelpLane.gameObject.SetActive(false);
                if(!present || run==null || !run.Plays(plot) || run.Returning || !run.drafting && run.step<3)
                {
                    if(message)message.gameObject.SetActive(false);
                    return;
                }
                if(!message)
                {
                    message=NewPart("Sealed course",root,Vector3.zero);
                    FoundryPart("FlaskLetter",message,Vector3.zero);
                    lift=FoundryPart("FlaskLift",message,Vector3.up*.765f);
                    var bottle=Haven("MarineFlaskBottle",message,Vector3.zero);
                    bottleGlass=new Material(Resources.Load<Shader>("Haven/Glazing"));
                    var finish=new MaterialPropertyBlock();
                    finish.SetFloat("_DryGlass",2);
                    foreach(var r in bottle.GetComponentsInChildren<MeshRenderer>())
                    {r.sharedMaterial=bottleGlass;r.SetPropertyBlock(finish);}
                }
                message.gameObject.SetActive(true);
                message.position=run.Goal(plot,FulmarLine.Clock)+Vector3.up*.043f*Mathf.Sin(now*1.7f);
                message.rotation=Quaternion.Euler(3,now*14,7*Mathf.Sin(now));
                lift.gameObject.SetActive(run.floating && run.step==3);
            }
        }
    }
}

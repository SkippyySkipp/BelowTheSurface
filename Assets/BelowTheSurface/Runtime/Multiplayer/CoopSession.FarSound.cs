using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;
using static BelowTheSurface.Ocean.FarSound;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        float chartCheck;
        QuayView quay;
        QuayHall hallAhead;
        Transform distantQuay,distantVisitor,distantRig;

        // Only the approach view is merged. The closest diver on authority
        // owns the transition so a guest always finds the real floors.
        static void ClearHorizon(ref Transform prop)
        {
            if(prop)RemoveWatchPart(prop);
            prop=null;
        }

        // Fade only the non-interactive merged approaches. Each camera uses
        // the streaming anchor, including the visitor moored beside the quay.
        internal static void Landfall(Transform prop,Vector3 anchor,float radius)
        {
            var block=new MaterialPropertyBlock();
            foreach(var piece in prop.GetComponentsInChildren<MeshRenderer>())
            {
                piece.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                piece.GetPropertyBlock(block);
                block.SetVector("_BTS_Landfall",new Vector4(anchor.x,anchor.y,anchor.z,radius));
                piece.SetPropertyBlock(block);
            }
        }
        void Horizon(ref Transform prop,string name,Vector3 at,bool visible)
        {
            if(!visible || server)
            {
                if(prop)ClearHorizon(ref prop);
                return;
            }
            if(prop && prop.position==at)return;
            if(!prop)prop=FoundryPart(name,transform,Vector3.zero);
            prop.position=at;
            Landfall(prop,name=="HorizonVisitor"?at-Fox:at,name=="HorizonRig"?229:223);
        }
        int priceSlip,quotedPart;
        void ChartSound(TideVault v)
        {
            bool host=!school.Replica;
            if(host && (v.sound==null || v.sound.revision==0) && Time.time>=chartCheck)
            {
                chartCheck=Time.time+62;
                bool Occupied(Vector3 point)
                {
                    foreach(var port in berths.Values)
                        if(port.planted && ((port.coast-point).sqrMagnitude<52*52 ||
                            port.approach.Near(point,QuayClearance)))return true;
                    foreach(var p in peers.Values)
                        if((p.Diver.Body.position-point).sqrMagnitude<28*28)return true;
                    return false;
                }
                v.sound=FarSound.Chart(v,OceanRenderer.Active,Occupied);
                if(v.sound!=null)SaveCut();
            }
            if(v.sound is not {revision:>0} station)return;
            ShipTeeth(v,station);
            ShowFlag(v);
            OuterBanks(v,station);
            FlightLine(v,station);
            TideCourts(v,station);
            SoundBelow(station);
            DrawGorge(v,station);
            if(host && station.Clock(Now))SaveCut();
            float distance=Offing(station.quay);
            float hallRange=server || local==null ? float.MaxValue :
                (local.Body.position-station.quay-Charter.Hall).sqrMagnitude;
            if(hallRange<116*116)SurveyDrawing.PreparePaper();
            // Warm the full buildings only on a real approach. A stationary
            // boat seeing the skyline from the starting shelf needs no interiors.
            if(!server && quay==null && local!=null && !local.Profile.AtHarbor)
            {
                float range=(local.Body.position-station.quay).sqrMagnitude;
                if(range>124*124){quayApproach=124;closingPort=false;}
                else if(range>74*74)
                {
                    float meters=Mathf.Sqrt(range);
                    quayApproach=Mathf.Max(quayApproach,meters);
                    if(meters<quayApproach-3)closingPort=true;
                    if(closingPort)quayKit.Read();
                }
            }
            bool full=distance<=(quay!=null && quay.at==station.quay?88*88:74*74);
            bool horizon=!full && distance<=(distantQuay?232*232:225*225);
            Horizon(ref distantQuay,"HorizonQuay",station.quay,horizon);
            Horizon(ref distantVisitor,"HorizonVisitor",station.quay+Fox,horizon && station.alongside);
            // Split the chart room from the outdoor shops. Preserve the skyline
            // and its lack of collision until the first diver crosses 74 m.
            if(hallAhead!=null && (distance>96*96 || hallAhead.at!=station.quay))
            {
                hallAhead.Remove();hallAhead=null;
            }
            if(!full)
            {
                if(quay!=null){quay.Remove();quay=null;}
                if(!server && distance<84*84 && closingPort && hallAhead==null)
                    hallAhead=new QuayHall(station.quay,transform,false,ExpeditionMode,true);
                return;
            }
            if(quay==null || quay.at!=station.quay)
            {
                quay?.Remove();
                var hall=hallAhead??new QuayHall(station.quay,transform,server,ExpeditionMode,false);
                hallAhead=null;
                quay=new QuayView(hall,server);
            }
            if(hallRange<26*26)
            {
                quay.archive.Show(OwnBerth?.book,TideClock);
                if(ExpeditionMode)quay.archive.Moment(journal,TideClock);
            }
            quay.Show(station,distance,server?null:local?.Motor.View,OwnBerth?.book?.wick??0,TideClock);
        }
        int QuayFocus(Diver d,FarSound site)
        {
            if(d==null || site==null || site.revision<=0 || Race || d.Health.IsDead || d.Profile.AtHarbor ||
                d.Profile.OverLimit || d.Motor.RaftSeat || d.Motor.Carried || d.Motor.Carrying || d.Motor.Struggling ||
                d.Motor.Climbing || d.Motor.InGuardianAttack || d.Motor.Pulling || !d.Motor.enabled)return -1;
            var eye=d.Motor.View;
            if(site.throat!=default && SeaRange(eye.position,site.throat)<12)
                return SoundingFocus(d,site);
            if(site.oriel!=default && (eye.position-site.oriel).sqrMagnitude<19*19 && Diving(d))
                return Instrument(eye,site.oriel,Inscription,18,2.85f);
            if(site.strip!=default && (eye.position-site.strip).sqrMagnitude<22*22 && Diving(d))
                return Instrument(eye,site.strip,Mail,14,2.774f);
            if(site.railway!=default && (eye.position-site.railway).sqrMagnitude<22*22 && Diving(d))
                return Instrument(eye,site.railway,SaltStops,10,2.84f);
            if(site.derrick!=default && (eye.position-site.derrick).sqrMagnitude<19*19)
            {
                int dial=Instrument(eye,site.derrick,PumpTargets,5,2.7f);
                if(dial is 5 or 6)return Diving(d)?dial:-1;
                return d.Vitals.HeadUnderwater?-1:dial;
            }
            var relative=eye.position-site.quay;
            var print=FieldAtlas.Board-relative;
            if(!d.Vitals.HeadUnderwater && print.sqrMagnitude<2.84f*2.84f && Vector3.Dot(eye.forward,print.normalized)>.906f &&
                !school.Obstructed(eye,print*.88f))return 34;
            var yacht=Charter.Hall+new Vector3(0,1.413f,3.557f)-relative;
            if(ExpeditionMode && !d.Vitals.HeadUnderwater && yacht.sqrMagnitude<7.29f &&
                Vector3.Dot(eye.forward,yacht.normalized)>.908f && !school.Obstructed(eye,yacht*.94f))return 33;
            var instrument=AtMeter-relative;
            if(!d.Vitals.HeadUnderwater && instrument.sqrMagnitude<2.561f*2.561f && Vector3.Dot(eye.forward,instrument.normalized)>.926f &&
                !school.Obstructed(eye,instrument*.94f))return 32;
            var chart=Charter.Table-relative;
            if(!d.Vitals.HeadUnderwater && chart.sqrMagnitude<3.14f*3.14f && Vector3.Dot(eye.forward,chart.normalized)>.856f &&
                !school.Obstructed(eye,chart*.93f))return 31;
            if(relative.sqrMagnitude>20*20)return -1;
            for(int i=0;i<Stops.Length;i++)
            {
                if(i==4 && !site.alongside || i==1 && !Diving(d) || i!=1 && d.Vitals.HeadUnderwater)continue;
                Vector3 delta=Stops[i]-relative;
                float max=i is 0 or 2?3.55f:2.55f;
                if(delta.sqrMagnitude>max*max || Vector3.Dot(eye.forward,delta.normalized)<.895f ||
                    school.Obstructed(eye,delta*.90f))continue;
                return i;
            }
            return -1;
        }
        void PortCommand(int action,int stop,int revision,int market=0)
        {
            var order=new CoopInput{type="port",slot=action,specimen=stop,revision=revision,aquarium=market};
            if(school.Replica)Send(order);
            else if(peers.TryGetValue(MyBerth,out var peer))PortOrder(MyBerth,peer,order);
        }
        void PortOrder(int id,Peer p,CoopInput input)
        {
            if(Race || school.Replica || !p.Harbor.arrived || !peers.ContainsKey(1) ||
                Wreck?.sound is not {revision:>0} site)return;
            var d=p.Diver;
            var h=d.Profile.Harbor;
            int n=input.specimen;
            if(input.slot==0)
            {
                if(n is >=0 and <=8 && h.quayRevision==input.revision)
                {
                    h.Pin(n);h.quayRevision++;d.Profile.SaveHarbor();nextHarbor=0;
                }
                return;
            }
            if(input.slot==10)
            {
                if(!ExpeditionMode || !steam.Hosting || id!=1 || local!=d || journal==null ||
                    n!=33 || chapterIndex>=0 || QuayFocus(d,site)!=33 || input.revision!=signalRevision || !journal.Wind())return;
                chapterIndex=journal.Next(screenplay);
                SaveSignal();
                Tell(id,journal.Hint);
                d.Interaction.PlayDiveAction(false);
                return;
            }
            if(input.slot>=27){LineOrder(id,p,input,site);return;}
            if(input.slot==26){OutingOrder(id,p,input);return;}
            if(input.slot>=24){PacketOrder(id,p,input,site);return;}
            if(input.slot>=20){SightOrder(id,p,input,site);return;}
            if(input.slot>=11){ChartOrder(id,p,input,site);return;}
            if(input.slot>=3)
            {
                var before=new PaidJobs(h);
                CharterOrder(id,p,input,site);
                if(!server && d==local && input.slot==7)before.Confirm(d.Profile,h);
                return;
            }
            if(n<0 || n>30 || QuayFocus(d,site)!=n || Time.unscaledTime<p.NextDiveAction)return;
            p.NextDiveAction=Time.unscaledTime+.43f;
            string response;
            if(input.slot==1)
            {
                if(input.revision!=h.quayRevision)return;
                if(n>=24)response=d.Profile.TakeSounding(n-24);
                else if(n>=18)
                {
                    int prior=site.scripts;
                    response=d.Profile.ReadOriel(site,n-18);
                    if(site.scripts!=prior)SaveCut();
                }
                else if(n>=14)response=d.Profile.CarryMail(n-14);
                else if(n>=10)
                {
                    bool wasOpen=site.lifted;
                    response=d.Profile.SaltLine(site,n-10);
                    if(!wasOpen && site.lifted)SaveCut();
                }
                else if(n>=5)response=d.Profile.ReadRecorder(n-5);
                else
                {
                    var before=new PaidJobs(h);
                    response=d.Profile.RebuildLight(n,Now);
                    if(!server && d==local && response!=null)before.Confirm(d.Profile,h);
                }
                if(response==null)return;
            }
            else if(input.slot==2 && n is 2 or 4)
            {
                if(n==4 && !peers.ContainsKey(1))return;
                bool success=d.Profile.QuaySupplies(site,n==4,Now,input.revision,input.aquarium,n==4?peers[1].Diver.Profile:null);
                response=success?"On your salvage rack   ·   "+h.haul[h.haul.Count-1].Name:
                    "Sale refused. Check your quote, money, supply and rack space.";
            }
            else return;
            nextHarbor=0;
            Tell(id,response,null);
            if(d==local)d.Interaction.PlayDiveAction(false);
        }
        string PortPrompt(bool pressed)
        {
            if(Race || OwnBerth?.book==null || Wreck?.sound is not {revision:>0} site)return null;
            if(GorgePrompt(site.gorge,pressed) is string canyon)return canyon;
            if(PlotPrompt(pressed) is string cove)return cove;
            if(TripPrompt(pressed) is string study)return study;
            if(PacketPrompt(site,pressed) is string fork)return fork;
            if(SightPrompt(site,pressed) is string sight)return sight;
            if(AtFlag(local,OwnBerth.book.atlas))
            {
                var page=OwnBerth.book.Atlas;
                if(pressed)PortCommand(12,page.readings,page.revision);
                return $"[{local.Interaction.InteractKey}] "+(page.AtSeam?"Trace the buried shore":"Drop sounding line   ·   "+page.Leg);
            }
            int n=QuayFocus(local,site);
            if(n<0)return null;
            var h=OwnBerth.book;
            if(n==34)
            {
                if(pressed){passagePrompt=false;OpenChapter(3);listingGroup=6;tearAt=-1;FirstListing();}
                return $"[{local.Interaction.InteractKey}] Read the wall atlas";
            }
            if(n==33)
            {
                if(journal==null)return null;
                if(!journal.Windable)return journal.Hint;
                if(!steam.Hosting)return "The skipper can wind the boats.";
                if(pressed)PortCommand(10,n,signalRevision);
                return $"[{local.Interaction.InteractKey}] "+(journal.Finished?"Wind again   ·   Replay":"Wind both boats   ·   Optional memory");
            }
            if(n==32)
            {
                if(pressed)
                {
                    if(!h.Office.starling)PortCommand(9,n,h.Office.revision);
                    else{passagePrompt=false;OpenChapter(3);listingGroup=3;FirstListing();InspectStarling();}
                }
                return $"[{local.Interaction.InteractKey}] Starling   ·   "+(h.Office.starling?"Inspect":h.Office.Ready(h)?"Fit detector":"Review requirements");
            }
            if(n==31)
            {
                if(pressed){passagePrompt=false;OpenChapter(3);listingGroup=3;signOp=0;FirstListing();}
                return $"[{local.Interaction.InteractKey}] Deep Current   ·   "+(h.Office.Underway?"Return to port":"Inspect chart");
            }
            if(h.Office.Underway && h.Office.Next==n)
            {
                if(pressed)PortCommand(6,n,h.Office.revision);
                return $"[{local.Interaction.InteractKey}] Record trace   ·   "+h.Office.Job;
            }
            if(n>=24)
            {
                if(n==30 && h.sounding==127)return "Sun glass recorded";
                if(pressed)PortCommand(1,n,h.quayRevision);
                return $"[{local.Interaction.InteractKey}] "+(n==30?"Recover sun glass":"Breathe   ·   Ledge "+(n-23));
            }
            if(n>=18)
            {
                if(h.litany>=3 && n>=21)return "Oriel   ·   Beacon lit";
                if(pressed)PortCommand(1,n,h.quayRevision);
                return $"[{local.Interaction.InteractKey}] "+(n<21?"Copy ":"Set ")+Relief[(n-18)%3];
            }
            if(n>=14)
            {
                if(h.mail!=n-14)return h.MailJob;
                if(pressed)PortCommand(1,n,h.quayRevision);
                return $"[{local.Interaction.InteractKey}] "+MailLabels[n-14];
            }
            if(n>=10)
            {
                if(n==10 && !site.lifted && h.railPass is 3 or 4)
                {
                    if(pressed)PortCommand(1,n,h.quayRevision);
                    return $"[{local.Interaction.InteractKey}] Clock   ·   Present punched ticket to reopen grille";
                }
                if(h.railPass==4)return "Brine End   ·   Route logged";
                if(pressed)PortCommand(1,n,h.quayRevision);
                return $"[{local.Interaction.InteractKey}] "+SaltLabels[n-10];
            }
            if(n>=5)
            {
                if(h.recorder==3)return "Kestrel   ·   Log recovered";
                if(pressed)PortCommand(1,n,h.quayRevision);
                return $"[{local.Interaction.InteractKey}] "+RigNames[n-5]+(h.plateRead>0?"   ·   "+h.Frequency:"");
            }
            int next=h.WickStep(Now);
            bool job=next==n && n<4;
            if(pressed)
            {
                if(job)PortCommand(1,n,h.quayRevision);
                else
                {
                    priceSlip=0;
                    passagePrompt=false;OpenChapter(3);
                    listingGroup=1;FirstListing();
                }
            }
            return $"[{local.Interaction.InteractKey}] {ShopNames[n]}   ·   "+
                (job?n is 0 or 2?"Speak":n==1?"Clear strainer":"Light the beacon":n is 2 or 4?"Inspect stock":"Review job");
        }
        string SoundNotes(TideVault v,HarborLog h,Transform eye)
        {
            if(v?.sound is not {revision:>0} site)return null;
            if(!h.Office.Underway && h.bottle is {active:true} bottleRun && BottleBearing(bottleRun,eye) is string clue)return clue;
            if(h.Office.Underway)
            {
                var run=h.Office;
                int target=h.passagePin==8?31:run.Next;
                return run.Clock(Now)+"   ·   "+(target==31?"Return to HQ":run.Job)+"   ·   "+Bearing(eye,Charter.Fix(site,target));
            }
            if(h.passagePin==0)return null;
            if(h.passagePin==15 && site.gorge is {revision:>0} line)
                return (line.Snag(FulmarLine.Clock)?"Fouled cable":line.Busy?"Freight":"Glass Mile")+"   ·   "+SignalBearing(eye,line.Guide(FulmarLine.Clock));
            if(h.passagePin==14 && h.matchbook is {underway:true} outing)
                return outing.Hint+"   ·   "+SignalBearing(eye,outing.Aim(v,local.Profile.SeaLevel,TideClock));
            if(h.passagePin==16 && site.teeth!=default)return FerryReading(eye,h.Sketch,site);
            if(h.passagePin is 12 or 13 && site.teeth!=default)return PacketReading(eye,h.Sketch,site,h.passagePin==12);
            if(h.passagePin==11 && site.teeth!=default)
            {
                var path=h.Sketch;
                int cut=path.heading-1;
                if(cut is 0 or 1)return PilotSketch.Passes[cut]+"   ·   "+SignalBearing(eye,site.Gap(cut)+site.Sightline*3);
                return "Sighting ring   ·   "+SignalBearing(eye,site.Eyepiece);
            }
            if(h.passagePin==10)
            {
                var pages=h.Atlas;
                if(pages.Started && pages.world!=v.seed)return "Different chart   ·   Remove draft in K / Atlas";
                if(pages.Active || pages.AtSeam)
                    return (pages.AtSeam?"Follow the seam":$"Sounding {1+pages.readings%5} / 5")+"   ·   "+SignalBearing(eye,pages.target);
                return "Stillwater wall map   ·   "+SignalBearing(eye,site.quay+FieldAtlas.Board);
            }
            if(h.passagePin==9 && h.Cove(h.coveIndex) is DivePlot cove)
                return DivePlot.Names[h.coveIndex]+"   ·   "+(cove.Moving?"Keep clear   ·   ":"")+SignalBearing(eye,cove.Post);
            if(h.passagePin==8)return "Stillwater north   ·   "+Bearing(eye,site.quay+Charter.Table);
            if(h.passagePin==6 && site.oriel!=default)
            {
                int marks=(h.rubbings|site.scripts)&7;
                int index=(marks&1)==0?0:(marks&2)==0?1:marks<7?2:4;
                return "Oriel   ·   "+(index==4?h.Inlay(marks):Relief[index])+"   ·   "+Bearing(eye,site.oriel+Inscription[index]);
            }
            if(h.passagePin==5 && site.strip!=default)
            {
                int index=Mathf.Clamp(h.mail,0,3);
                var point=MailApproach(eye.position-site.strip,index,out var label);
                return "Halcyon   ·   "+label+"   ·   "+SignalBearing(eye,site.strip+point);
            }
            if(h.passagePin==4 && site.railway!=default)
            {
                int stop=site.lifted?3:h.railPass is 1 or 2?h.railPass:0;
                string task=stop==3?"Through tunnel":stop>0?"Punch long, then short":h.railPass>=3?"Show ticket at clock":"Clock";
                return "Brine End   ·   "+task+"   ·   "+SignalBearing(eye,site.railway+SaltStops[stop]);
            }
            if(h.passagePin==3 && site.derrick!=default)
            {
                int side=eye.position.x<site.derrick.x?-1:1;
                bool onTop=eye.position.y>site.derrick.y;
                bool read=h.plateRead!=0;
                int nextDial=(h.recorder+(h.plateRead==1?2:1))%3;
                var point=!read?PumpTargets[side<0?0:1]:onTop?PumpTargets[2+nextDial]:Ladder(side);
                return "Kestrel   ·   "+(!read?"Pump":onTop?"Recorder   "+h.Frequency:"Face ladder, hold W")+"   ·   "+SignalBearing(eye,site.derrick+point);
            }
            if(h.passagePin==2)return site.alongside?"Foxglove   ·   "+Bearing(eye,site.quay+Stops[4]):
                $"Foxglove due in {Period-Now%Period} s";
            int next=h.WickStep(Now);
            bool approach=SeaRange(eye.position,site.quay)>18;
            var mark=approach?Gangway:Stops[next>3?0:next];
            return (approach?"Stillwater   ·   South ramp":next>3?"Tess   ·   Light restored":ShopNames[next])+"   ·   "+Bearing(eye,site.quay+mark);
        }

        sealed class QuayHall
        {
            internal readonly Vector3 at;
            internal readonly Transform root;
            internal readonly ArchiveView archive;
            internal QuayHall(Vector3 point,Transform anchor,bool server,bool story,bool waiting)
            {
                at=point;
                root=NewPart("Stillwater Quay",anchor,Vector3.zero);
                root.SetPositionAndRotation(at,Quaternion.identity);
                archive=new ArchiveView(root,server,story);
                if(waiting)root.gameObject.SetActive(false);
            }
            internal void Remove(){archive.sheets.Remove();RemoveWatchPart(root);}
        }

        sealed class QuayView
        {
            internal readonly Vector3 at;
            internal readonly ArchiveView archive;
            readonly Transform root,sub,cover,wheel,tower,west,east;
            readonly MeshRenderer[] fine;
            bool detailed=true;
            float open;
            internal QuayView(QuayHall hall,bool server)
            {
                at=hall.at;
                root=hall.root;
                archive=hall.archive;
                if(!root.gameObject.activeSelf)root.gameObject.SetActive(true);
                Transform Place(string id,Vector3 p,Quaternion rotation)
                {
                    var bay=NewPart(id,root,p);
                    bay.localRotation=rotation;
                    if(!server)FoundryPart("Stillwater"+id,bay,Vector3.zero);
                    return bay;
                }
                void Raft(Vector3 p)
                {
                    var raft=Place("Pontoon",p,Quaternion.identity);
                    Block(raft,Vector3.down*.215f,new Vector3(5.98f,.43f,5.98f));
                    for(int k=-1;k<=1;k+=2)
                    {
                        Block(raft,new Vector3(k*2.082f,-.747f,0),new Vector3(1.878f,.903f,5.43f));
                        for(int u=-1;u<=1;u+=2)
                            Block(raft,new Vector3(k*2.54f,.597f,u*2.54f),new Vector3(.31f,1.2f,.31f));
                    }
                }
                void Span(Vector3 p,Quaternion rot,bool ramp=false)
                {
                    var panel=Place("Span",p,rot);
                    Block(panel,Vector3.down*.068f,new Vector3(2.06f,.133f,3.015f));
                    if(!ramp)for(int i=-1;i<=1;i+=2)
                        Block(panel,new Vector3(i*.98f,.411f,0),new Vector3(.074f,.79f,3));
                }
                Raft(Vector3.zero);
                Raft(Vector3.forward*9);
                Span(Vector3.forward*13.5f,Quaternion.identity);
                Span(Vector3.forward*4.5f,Quaternion.identity);
                var slope=Quaternion.Euler(-26,0,0);
                for(int i=0;i<2;i++)Span(Vector3.back*3+slope*Vector3.back*(1.49f+3*i),slope,true);
                Transform Shop(int side)
                {
                    var p=Vector3.right*(side*9);
                    Raft(p);
                    Span(.5f*p,Quaternion.Euler(0,90,0));
                    var stall=Place("Sail",p+Vector3.forward*.26f,Quaternion.identity);
                    Block(stall,new Vector3(0,.462f,-.867f),new Vector3(3.56f,1,.467f));
                    Block(stall,new Vector3(0,.68f,.17f),new Vector3(.727f,1.55f,.68f));
                    Place("Keeper",p+Vector3.forward*.317f,Quaternion.identity);
                    var head=NewPart("Brass mask",stall,new Vector3(0,1.47f,.057f));
                    if(!server)
                    {
                        FoundryPart("StillwaterHelmet",head,Vector3.zero);
                        FoundryPart(side<0?"ServiceRose":"ServiceGrapnel",stall,new Vector3(-.79f,.518f,-1.013f));
                    }
                    return head;
                }
                west=Shop(-1);east=Shop(1);
                tower=Place("Tower",Vector3.forward*9,Quaternion.identity);
                Block(tower,Vector3.up*2.729f,new Vector3(2.02f,5.47f,2.02f));
                if(server)return;
                wheel=SoundingPart("Valve",root,Stops[3]);
                wheel.localRotation=Quaternion.Euler(-90,0,0);
                wheel.localScale=Vector3.one*2.29f;
                var strainer=FoundryPart("SpratTrap",root,Stops[1]+Vector3.up*.19f);
                strainer.localScale=Vector3.one*.67f;
                var trunk=FoundryPart("SpratStay",root,Stops[1]+Vector3.up*.12f);
                trunk.localScale=new Vector3(9,1.59f,9);
                sub=NewPart("Foxglove",root,Fox);
                FoundryPart("FoxgloveHull",sub,Vector3.zero);
                cover=NewPart("Hatch hinge",sub,new Vector3(.638f,1.452f,.356f));
                FoundryPart("FoxgloveHatch",cover,Vector3.zero);
                fine=System.Array.FindAll(root.GetComponentsInChildren<MeshRenderer>(),r=>r.name.EndsWith("Trim",System.StringComparison.Ordinal));
            }
            internal void Show(FarSound site,float range,Transform eye,int job,float t)
            {
                if(!eye || !sub)return;
                bool close=range<(detailed?89*89:76*76);
                if(close!=detailed)
                {
                    foreach(var piece in fine)piece.enabled=close;
                    detailed=close;
                }
                if(sub.gameObject.activeSelf!=site.alongside)sub.gameObject.SetActive(site.alongside);
                if(!close)return;
                float dt=Time.deltaTime;
                if(site.alongside)
                {
                    var sample=WaterHeightSampler.Sample(at+Fox);
                    var afloat=Fox;
                    afloat.y+=Mathf.Clamp(sample.height-at.y-Fox.y,-.37f,.37f);
                    sub.localPosition=afloat;
                    sub.localRotation=Quaternion.Euler(.96f*Mathf.Sin(t),0,Mathf.Cos(t*1.28f)*1.89f);
                    bool greet=(eye.position-at-Stops[4]).sqrMagnitude<34;
                    open=Mathf.MoveTowards(open,greet?1:0,dt*.773f);
                    cover.localRotation=Quaternion.Euler(0,0,-113*Mathf.SmoothStep(0,1,open));
                }
                void Turn(Transform mask)
                {
                    var dir=eye.position-mask.position;
                    float turn=dir.z<0 && dir.sqrMagnitude<24?Mathf.Clamp(Vector3.SignedAngle(Vector3.back,dir,Vector3.up),-42,42):0;
                    mask.localRotation=Quaternion.RotateTowards(mask.localRotation,Quaternion.Euler(4+2*Mathf.Sin(t*2),turn,0),dt*67);
                }
                Turn(west);Turn(east);
                wheel.localRotation=Quaternion.RotateTowards(wheel.localRotation,Quaternion.Euler(-90,job==4?134:0,0),dt*148);
            }
            internal void Remove(){archive.sheets.Remove();RemoveWatchPart(root);}
        }
    }
}

using System;
using System.Collections.Generic;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        readonly Dictionary<(int,int),CoveView> plotsAtSea=new();
        readonly HashSet<(int,int)> seenPlots=new();
        readonly List<(int,int)> retiredPlots=new();
        int yardRow;
        float nextPlot;
        bool KeepClear(Vector3 center)
        {
            foreach(var pair in peers)
            {
                var q=pair.Value.Diver.Body.position-center;
                // Every final roll fits inside a 5.7 m vertical half-span.
                // Include the diver's full height below it, but don't block
                // landing indefinitely for a swimmer at the surface.
                if(DivePlot.InHullZone(q))return false;
            }
            return true;
        }
        bool TryLand(DivePlot site,long now)
        {
            if(!site.Due(now) || !SafeWorks(site,true))return false;
            site.dropped=0;
            site.revision++;
            return true;
        }
        bool ChartCove(Berth b,FishingProfile p,TideVault v,Vector3 start)
        {
            var area=OceanRenderer.Active;
            var h=p.Harbor;
            int n=h.coves?.Count??0;
            if(!area || v?.sound is not {revision:>0} s || n>=h.Permits || n>=3)return false;
            bool Taken(Vector3 spot)
            {
                bool Near(Vector3 other,int gap=37)=>other!=default && SeaRange(spot,other)<gap;
                if(Near(v.origin,49) || Near(s.derrick) || Near(s.quay,51) || Near(s.railway,48) ||
                    Near(s.oriel) || Near(s.strip,46) || Near(s.throat,41) || Near(s.teeth,48) || s.gorge!=null && Near(s.gorge.at,43) ||
                    v.morrow!=null && Near(v.morrow.center,45) || v.gannet!=null && Near(v.gannet.crossing,45) ||
                    v.reef!=null && Near(v.reef.origin,39))return true;
                foreach(var card in berths.Values)
                {
                    if(card.planted && Near(card.coast,55) || card.active>0 && Near(card.goal,32))return true;
                    if(card.book?.coves==null)continue;
                    foreach(var saved in card.book.coves)if(saved!=null && Near(saved.bed,35))return true;
                }
                return false;
            }
            var rand=new System.Random(v.seed^b.routeSeed^(b.seat*743+n*73));
            // Retrying the same spiral every 12 seconds cannot find a bed if
            // every candidate hits a shoal, court or existing cove. Preserve
            // the original sequence first, then sweep both nursery flanks.
            const int spiral=154;
            for(int i=0;i<spiral+2*24*15;i++)
            {
                var home=i>=98 || start==default?v.origin:start;
                Vector3 spot;
                if(i<spiral)spot=home+LegendGrounds.Radial((float)rand.NextDouble()*.55f+i*2.399963f)*(39+1.33f*i);
                else
                {
                    int cell=(i-spiral)/2;
                    spot=v.origin+new Vector3((i%2==0?1:-1)*(45+16*(cell/15)),0,20+16*(cell%15));
                }
                if(Taken(spot) || !DivePlot.ClearWater(area,spot,out var floor))continue;
                h.coves??=new();
                h.coves.Add(new DivePlot{seed=rand.Next(1,int.MaxValue),revision=1,bed=floor});
                h.coveIndex=n;
                p.SaveHarbor();
                nextHarbor=0;
                return true;
            }
            return false;
        }

        void UpdatePlots(TideVault v)
        {
            bool host=!school.Replica;
            seenPlots.Clear();
            var ocean=OceanRenderer.Active;
            if(ocean){ocean.workBeds.Clear();ocean.studyBeds.Clear();}
            foreach(var pair in berths)
            {
                var b=pair.Value;
                var h=b.book;
                if(h==null || h.openings<1)continue;
                if(host && (h.coves?.Count??0)<h.Permits && Time.time>=nextPlot &&
                    peers.TryGetValue(pair.Key,out var signer) && signer.Harbor.arrived && !signer.Diver.Profile.AtHarbor)
                {
                    nextPlot=Time.time+12;
                    ChartCove(b,signer.Diver.Profile,v,h.fourthStop);
                }
                if(h.coves==null)continue;
                for(int i=0;i<h.coves.Count && i<3;i++)
                {
                    var patch=h.coves[i];
                    if(patch==null || patch.revision<=0)continue;
                    var key=(pair.Key,i);
                    float range=server || local==null?float.MaxValue:(local.Body.position-patch.Pivot).sqrMagnitude;
                    if(host)
                    {
                        if(patch.chapel?.page>0)AdvanceChapel(patch,pair.Key);
                        if(patch.kind==2)
                        {
                            AdvanceReserve(patch,pair.Key);
                            CheckSepia(patch,pair.Key);
                        }
                        if(patch.Moving && peers.TryGetValue(pair.Key,out var creator) && TryLand(patch,Now))
                        {
                            creator.Diver.Profile.SaveHarbor();nextHarbor=0;
                        }
                        TendPuzzle(patch,pair.Key);
                        if(patch.HasCup && !patch.tenant && peers.TryGetValue(pair.Key,out var keeper))
                        {
                            bool clear=true;
                            var den=patch.Den;
                            foreach(var swimmer in peers.Values)
                                if((swimmer.Diver.Body.position-den).sqrMagnitude<26*26){clear=false;break;}
                            if(patch.Colonise(Now,clear))
                            {
                                patch.revision++;
                                keeper.Diver.Profile.SaveHarbor();nextHarbor=0;
                            }
                        }
                        foreach(var diver in peers.Values)
                            range=Mathf.Min(range,(diver.Diver.Body.position-patch.Pivot).sqrMagnitude);
                    }
                    if(range>149*149)continue;
                    seenPlots.Add(key);
                    if(ocean && patch.kind==2 && patch.sepia?.open==true)ocean.studyBeds.Add(SepiaHunt.Bed(patch));
                    if(ocean && patch.Station && range<125*125)ocean.workBeds.Add(patch.bed);
                    if(!plotsAtSea.TryGetValue(key,out var view) || view.anchor!=patch.bed)
                    {
                        view?.Remove();
                        plotsAtSea[key]=view=new CoveView(patch,transform,server);
                    }
                    view.Show(patch,range,TideClock);
                    view.School(patch,this,range,TideClock,FulmarLine.Clock);
                    view.ShowSepia(patch,range,FulmarLine.Clock);
                    view.ShowWorks(patch,range,TideClock,this,key);
                    view.CrossedDecks(patch,range,TideClock);
                    if(!server)
                    {
                        view.ShowChapel(patch,range,TideClock,FulmarLine.Clock);
                        view.ShowGiants(patch,range,TideClock,FulmarLine.Clock,local?.Motor.View.position??patch.bed);
                        view.ShowBottle(patch,OwnBerth?.book?.bottle,range,TideClock);
                        view.ShowLaw(patch,OwnBerth?.book?.offing,OwnBerth?.book?.bottle?.active==true?float.MaxValue:range,TideClock);
                        if(local!=null)view.ShowDen(patch,local.Motor.View.position,TideClock);
                    }
                }
            }
            retiredPlots.Clear();
            foreach(var pair in plotsAtSea)
                if(!seenPlots.Contains(pair.Key))retiredPlots.Add(pair.Key);
            foreach(var id in retiredPlots){plotsAtSea[id].Remove();plotsAtSea.Remove(id);}
        }
        bool CanVisit(Diver d)=>d!=null && Diving(d) && !d.Motor.Carried && !d.Motor.Carrying &&
            !d.Motor.Struggling && !d.Motor.HaulingRam && !d.Profile.OverLimit && !d.Motor.InGuardianAttack &&
            !d.Motor.RaftSeat && !d.Profile.AtHarbor;
        int FieldFocus(Diver d,DivePlot site)
        {
            if(site==null || !CanVisit(d))return -1;
            var eye=d.Motor.View;
            bool See(Vector3 p,float range=2.68f)
            {
                if(!Aimed(eye,p,range,.912f))return false;
                var sight=p-eye.position;
                // The interaction origin is the axle. Stop the sight test at the rim.
                return !school.Obstructed(eye,sight.normalized*Mathf.Max(.01f,sight.magnitude-.48f));
            }
            if(See(site.Post,3.07f))return 0;
            if(!site.Landed || !site.Station)return -1;
            if(See(site.Console,3.02f))return 6;
            for(int i=0;i<3;i++)if(See(site.Point(DivePlot.Lights[i])))return i+1;
            if(See(site.Point(DivePlot.Panel)))return 4;
            if(site.HasCup && See(site.Den+Vector3.up*.304f,3.47f))return 5;
            return -1;
        }
        void PlotCommand(int index,DivePlot site,int op,int n=0,int owner=0,string key=null)
        {
            var request=new CoopInput{type="cove",identity=key,slot=op,specimen=n,revision=site.revision,
                quotePlayers=OwnBerth?.book?.Course.revision??0,aquarium=index,rescueTarget=owner==0?MyBerth:owner,cargoRevision=site.seed};
            if(school.Replica)Send(request);
            else if(peers.TryGetValue(MyBerth,out var peer))PlotOrder(MyBerth,peer,request);
        }
        void PlotOrder(int id,Peer p,CoopInput input)
        {
            if(Race || school.Replica || Wreck==null || !p.Harbor.arrived || !berths.TryGetValue(input.rescueTarget,out var owner) ||
                input.aquarium is <0 or >=3 || owner.book?.Cove(input.aquarium) is not DivePlot site ||
                site.revision!=input.revision || site.seed!=input.cargoRevision || Time.unscaledTime<p.NextDiveAction)return;
            var d=p.Diver;
            if(d.Health.IsDead || d.Motor.InGuardianAttack)return;
            int op=input.slot,n=input.specimen;
            p.NextDiveAction=Time.unscaledTime+.24f;
            if(op is >=100 and <=106){ChapelOrder(id,p,site,input);return;}
            if(op==0 && site.chapel?.page>0){Tell(id,"Close the casebook to change sites.");return;}
            if(op is >=90 and <=99){GiantOrder(id,p,site,input);return;}
            if(site.giants?.watch>0 && (op==0 || op==60 || op==70))return;
            if(op is >=80 and <=83){PuzzleOrder(id,p,site,input);return;}
            if(op is >=70 and <=79){SepiaOrder(id,p,site,input);return;}
            if(op is >=60 and <=68){ReserveOrder(id,p,site,input);return;}
            if(op>=40)
            {
                if(id!=input.rescueTarget || d.Profile.Harbor!=owner.book || !site.Station || site.Moving)return;
                int face=FieldFocus(d,site);
                if(face!=6 && !(face==0 && op is 51 or 52))return;
                if(op==51 && site.Landed && n==0)site.savedLayout=site.Workshop.Plan(site);
                else if(op==52 || op==47)
                {
                    if(!SafeWorks(site,op==52 && !site.Landed))
                    {Tell(id,"Clear the coral frames and channel first.");return;}
                    if(op==52)
                    {
                        if(!TideWorks.Apply(n,site,Now))return;
                    }
                    else if(n==2 && TideWorks.Drop(site)>2.65f || !site.Workshop.Adjust(op,n,Now))return;
                }
                else if(face!=6 || !site.Workshop.Adjust(op,n,Now))return;
                site.revision++;
                d.Profile.SaveHarbor();nextHarbor=0;
                if(d==local)d.Interaction.PlayDiveAction(false);
                Tell(id,op switch
                {
                    41=>site.Workshop.Calm?"Dye test passed. Check the opposite tide.":"Watch the nursery. It needs one to three streams.",
                    42=>site.Workshop.ebb?"Ebb. The wheel runs in reverse.":"Flood. The wheel runs forward.",
                    46=>"Isolating one input for eight seconds.",
                    47=>"Frames fitted. Keep the centre lane clear.",
                    50=>"Showing mature growth for sixteen seconds.",
                    51=>"Plan bottled   ·   "+site.savedLayout,
                    52=>site.Landed?"Workshop fitted. The hull stayed in place.":"Layout marked. Flood the "+DivePlot.Bays[site.planFirst-1].ToLowerInvariant()+" first.",
                    _=>"Workshop updated."
                });
                return;
            }
            if(op>=20){BottleOrder(id,p,site,input);return;}
            if(op==13)
            {
                if(FieldFocus(d,site)!=5 || !site.InPosition(d.Motor.View.position-site.Den) ||
                    !peers.TryGetValue(input.rescueTarget,out var curator) || !site.Wheel(13,n,Now))return;
                site.revision++;
                curator.Diver.Profile.SaveHarbor();
                nextHarbor=0;
                Tell(id,site.Caption+"   ·   Sighting "+site.reports+" filed. Check back in two minutes.");
                if(d==local)d.Interaction.PlayDiveAction(false);
                return;
            }
            if(id!=input.rescueTarget || d.Profile.Harbor!=owner.book)return;
            var h=owner.book;
            if(op==9)
            {
                h.Pin(h.passagePin==9 && h.coveIndex==input.aquarium?0:9);
                h.coveIndex=input.aquarium;h.quayRevision++;site.revision++;
            }
            else
            {
                int focus=FieldFocus(d,site);
                if(focus<0 || (op==4?focus!=n+1:op==8?focus!=4:op==11?focus!=5:focus!=0))return;
                if((op==0 || op==3 && HarborLog.Bits(site.flood)==2) && !SafeWorks(site,true))
                {
                    Tell(id,"Clear the hull, coral frames and mill channel first.");return;
                }
                if(op==11 && (d.Motor.View.position-site.Den).sqrMagnitude<1.36f*1.36f)return;
                if(!site.Wheel(op,n,Now))return;
                site.revision++;
                Tell(id,op switch
                {
                    0=>site.Station?"Survey station. Use the post to prepare the hull.":"Wild reserve. Your construction plans stay on file.",
                    1=>site.Landed?"Swim-through open. Watch for wrasse in the "+DivePlot.Bays[n]+".":"Swim-through cut. Both sides are open.",
                    2=>"Ballast locked.",
                    3=>site.Moving?"Scuttling. Keep clear until the hull settles.":"Compartment flooded.",
                    4=>$"Mirror {n+1}   ·   Setting {site.Mark(n)}   /   {site.Path} of 3 linked",
                    5=>"Glass   ·   "+DivePlot.Glass[site.tint],
                    6=>"Lens settings saved.",7=>"Lens settings restored.",
                    10=>DivePlot.Banks[n-1]+"   ·   Leave the cove for a minute.",
                    11=>"An octopus has moved in. Name the den at the survey post.",
                    12=>site.Caption+"   ·   New request at the cup.",
                    _=>"A mechanical iris opens in the bow gallery."
                });
                if(d==local)d.Interaction.PlayDiveAction(false);
            }
            d.Profile.SaveHarbor();nextHarbor=0;
        }
        string PlotPrompt(bool pressed)
        {
            if(Race || !CanVisit(local))return null;
            foreach(var key in seenPlots)
            {
                if(!berths.TryGetValue(key.Item1,out var b) || b.book?.Cove(key.Item2) is not DivePlot plot)continue;
                if(plot.Moving && plot.Clearance(local.Body.position,Now) is string warning &&
                    ((plot.Post-local.Motor.View.position).sqrMagnitude<12 || DivePlot.InHullZone(local.Body.position-plot.Pivot) ||
                     DivePlot.InWorkZone(local.Body.position-plot.bed)))return warning;
                if(ChapelHint(key,plot,pressed) is string mystery)return mystery;
                if(GiantHint(key,plot,pressed) is string guest)return guest;
                if(SepiaHint(key,plot,pressed) is string trail)return trail;
                if(SilverHint(key,plot,pressed) is string reserve)return reserve;
                if(BottlePrompt(key,plot,pressed) is string puzzle)return puzzle;
                int focus=FieldFocus(local,plot);
                if(focus<0)continue;
                string keyText=$"[{local.Interaction.InteractKey}] ";
                if(focus==5)
                {
                    var delta=local.Motor.View.position-plot.Den;
                    if(!plot.tenant)return plot.emptyWater?"An empty cup   ·   Try again later":"Leave the cup undisturbed. Swim 26 m away.";
                    if(delta.sqrMagnitude<1.36f*1.36f)return "It tucked in. Back away gently.";
                    if(plot.observed==0 && b.id==MyBerth)
                    {
                        if(pressed)PlotCommand(key.Item2,plot,11);
                        return keyText+"Study the new tenant";
                    }
                    if(!plot.Named)return "An octopus shelters here";
                    if(!plot.Watch(Now))return plot.Caption+"   ·   "+plot.reports+" sightings";
                    if(!plot.InPosition(delta))return plot.Caption+"   ·   "+plot.Request;
                    if(pressed)PlotCommand(key.Item2,plot,13,0,b.id);
                    return keyText+plot.Caption+"   ·   "+plot.Request;
                }
                if(focus==4 && plot.opened)return "Sun chamber   ·   Two firefish circle a pearl behind the iris.";
                if(b.id!=MyBerth)return b.name+"   ·   "+DivePlot.Names[key.Item2]+(plot.Lit?"   ·   Trace the light":"");
                if(focus==6)
                {
                    if(pressed)
                    {
                        yardRow=key.Item2;passagePrompt=false;OpenChapter(3);listingGroup=8;FirstListing();
                    }
                    var w=plot.Workshop;
                    return keyText+"Current workshop   ·   Mill "+w.Mill+"   /   Nursery "+(12-w.Mill);
                }
                if(focus==0)
                {
                    if(pressed)
                    {
                        yardRow=key.Item2;passagePrompt=false;OpenChapter(3);listingGroup=4;FirstListing();
                    }
                    return keyText+"Survey post   ·   "+DivePlot.Names[key.Item2];
                }
                if(focus==4)
                {
                    if(!plot.Lit)return "Arc settings   ·   "+plot.Prints;
                    if(pressed)PlotCommand(key.Item2,plot,8);
                    return keyText+"Release the iris";
                }
                if(pressed)PlotCommand(key.Item2,plot,4,focus-1);
                return keyText+$"Mirror {focus}   ·   {plot.Mark(focus-1)}/3   ·   "+plot.Prints;
            }
            return null;
        }
    }
}

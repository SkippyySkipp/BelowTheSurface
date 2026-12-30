using System.Collections.Generic;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // The ship's log holds the lock. A diver's own log holds their chart and knowledge.
        // No new broadcast loop. Changed berth cards also cover reconnects and late join.
        TideVault Wreck
        {
            get
            {
                if(Race || !OceanRenderer.Active)return null;
                var v=berths.GetValueOrDefault(1)?.book?.petrel;
                return v!=null && v.revision>0 && v.seed==OceanRenderer.Active.FloorSeed ? v : null;
            }
        }
        float nextSurvey, openingUntil;
        TideVaultView wreckArt;
        int scenicFrame=-1;
        // Offshore scenery can load before the wreck when a distant
        // diver rejoins. Track the site even if the wreck never spawned.
        Vector3? loadedPetrel;
        int loadedShelf;
        // Keep at most one small read outstanding. Main-thread installation
        // remains synchronous if a player loads directly inside a location.
        sealed class ApproachLoad
        {
            readonly string[] kits;
            ResourceRequest current;
            int index;
            internal ApproachLoad(params string[] names)=>kits=names;
            internal void Read()
            {
                if(current!=null && !current.isDone)return;
                current=null;
                if(index<kits.Length)current=Resources.LoadAsync<GameObject>("Haven/Marine"+kits[index++]);
            }
        }
        readonly ApproachLoad sailingKit=new("VaultGrotto","VaultRibs","VaultDrum","VaultHatch",
            "VaultDial","VaultTally","VaultStud","VaultScroll","VaultWheel","VaultLock","SoundingSpring",
            "HorizonQuay","HorizonVisitor","HorizonRig","MorrowCamera",
            "GannetCrossing","GannetRubble","GannetGallery","GannetDaymark","GannetClaim","GannetCart",
            "HarpSpan","HarpSeal","HarpShelf","HarpFan","HarpStone","HarpFlutes","HarpSnag","HarpBasket","HarpFlask",
            "ParallaxNeedle","SoundingCylinder","SoundingValve","DavitSaddle");
        readonly ApproachLoad quayKit=new("ChartroomRotunda","ChartroomDeck","ChartroomTable","StarlingMeter",
            "StillwaterTower","StillwaterPontoon","StillwaterSail","StillwaterKeeper","StillwaterHelmet",
            "StillwaterSpan","ChartroomShelf","ChartroomSphere","RegattaCradle","Scope","VellumSeal","VellumFrame","StarlingIndex",
            "StarlingWing","ServiceRose","ServiceGrapnel","SpratTrap","SpratStay","FoxgloveHull","FoxgloveHatch");
        float quayApproach;
        bool closingPort;
        bool StartScenery(Vector3 center,float immediate)
        {
            // Remote crew also need real geometry before reaching a site.
            // Waiting is allowed only for new distant scenery. Simulations,
            // visible sets and hazards in reach keep their ordinary cadence.
            if(server)return true;
            if(scenicFrame==Time.frameCount)return Offing(center)<=immediate*immediate;
            scenicFrame=Time.frameCount;
            return true;
        }

        void SurveyPetrel(OceanRenderer sea)
        {
            if(Race || Wreck!=null || Time.time<nextSurvey || !peers.TryGetValue(1,out var host))return;
            var p=host.Diver.Profile;
            if(!host.Harbor.arrived || !p.Boat || p.AtHarbor)return;
            nextSurvey=Time.time+8;
            var site=TideVault.Survey(sea,p.Boat.transform.position);
            if(site==null)return;
            site.revision=1;
            p.Harbor.petrel=site;
            p.SaveHarbor();
            Tell(1,"The Petrel   ·   K  /  Exploration to follow the sparks.",null);
        }

        void ReleaseTideVault()
        {
            loadedPetrel=null;loadedShelf=0;scenicFrame=-1;
            quayApproach=0;closingPort=false;
            if(OceanRenderer.Active){OceanRenderer.Active.vault=null;OceanRenderer.Active.workBeds.Clear();}
            foreach(var item in plotsAtSea.Values)item.Remove();
            plotsAtSea.Clear();seenPlots.Clear();nextPlot=0;
            if(lastBottlePrint){Destroy(lastBottlePrint);lastBottlePrint=null;}
            chimes?.Remove();chimes=null;pitCheck=0;
            orielCourt?.Remove();orielCourt=null;orielCheck=0;
            airfield?.Remove();airfield=null;runwayCheck=0;
            brineView?.Remove();brineView=null;railCheck=0;
            derrickView?.Remove();derrickView=null;soundingAt=0;
            if(fieldBell)RemoveWatchPart(fieldBell);
            if(bellFlag)RemoveWatchPart(bellFlag);
            juvenile?.Remove();
            juvenile=null;fieldBell=bellFlag=null;
            ClearTeeth();archCheck=0;
            funicular?.Remove();funicular=null;gorgeCheck=0;
            if(plummet)RemoveWatchPart(plummet);
            plummet=null;
            ClearHorizon(ref distantQuay);
            ClearHorizon(ref distantRig);
            if(rigChannel)RemoveWatchPart(rigChannel.transform);
            rigChannel=null;
            ClearHorizon(ref distantVisitor);
            quay?.Remove();quay=null;chartCheck=0;
            hallAhead?.Remove();hallAhead=null;
            ClearMorrow();
            ClearMine();
            reefView?.Release();reefView=null;reefCheck=0;
            if(school && !school.Replica)
            {
                school.VisitHarp(null);
                foreach(var card in berths.Values)ReturnReefPiece(card,null);
            }
            wreckArt?.Release();
            wreckArt=null;
            foreach(var prop in relics)if(prop)Destroy(prop.gameObject);
            surveyView?.Release();
            surveyView=null;
            if(local?.Visuals)local.Visuals.Sweep(false,0);
            currentSignal=holding=-1;scanText=null;
        }

        void UpdateTideVault()
        {
            var v=Wreck;
            if(!server && !Race && school && local!=null && local.Profile.AtHarbor)sailingKit.Read();
            if(v==null || !school)
            {
                if(loadedPetrel.HasValue)ReleaseTideVault();
                return;
            }
            var sea=OceanRenderer.Active;
            if(loadedPetrel.HasValue && (loadedShelf!=v.seed || loadedPetrel.Value!=v.origin))ReleaseTideVault();
            loadedPetrel=v.origin;loadedShelf=v.seed;
            sea.vault=v;
            bool near=!server && local!=null && (local.Body.position-v.origin).sqrMagnitude<6400;
            if(!school.Replica)
            {
                foreach(var pair in peers)
                {
                    var d=pair.Value.Diver;
                    if((d.Body.position-v.origin).sqrMagnitude>6400)continue;
                    near=true;
                    if(!d.Motor.IsSwimming || d.Health.IsDead || d.Profile.AtHarbor || d.Profile.OverLimit)continue;
                    var h=d.Profile.Harbor;
                    var eye=d.Motor.View.position;
                    if(h.Charted(v) || v.Bell(eye)<.35f)continue;
                    h.petrelSeed=v.seed;
                    h.petrelChart=true;
                    d.Profile.SaveHarbor();
                    nextHarbor=0;
                    Tell(pair.Key,"Petrel air bell   ·   "+v.Read(true)+"   /   Copied to K and charted in J",null);
                }
            }
            // Assemble under an inactive root on approach. Arrival by
            // teleport or any nearby crew member still gets solids this tick.
            // Keep the original close-contact radius. A departure between the
            // wreck and the reef must not force both sites to finish at once.
            const float contact=19;
            float range=Offing(v.origin);
            bool prepare=near || !server && range<114*114;
            if(prepare && wreckArt==null && StartScenery(v.origin,contact))
                wreckArt=new TideVaultView(v,transform);
            bool ready=prepare && wreckArt!=null && wreckArt.Prepare(server || range<=contact*contact);
            UpdateSurvey(v,near);
            UpdateMine(v);
            UpdateReef(v);
            UpdateMorrow(v);
            // A new uncharted region has no active occupants or hazards.
            // Wait for the initial near sets before building the distant bank.
            if(v.sound is {revision:>0} || StartScenery(v.origin,0))ChartSound(v);
            UpdatePlots(v);
            CheckTrips(v);
            ShowFinds(v,near);
            if(near && ready)
                wreckArt.Refresh(v,OwnBerth?.book?.returnPlan==true,server?null:local?.Motor.View,OwnBerth?.book?.recoveredFilm??0);
            else if(wreckArt!=null)wreckArt.Sleep();
        }

        static readonly string[] dialLabels={"Port","Centre","Starboard"};
        int VaultTarget(Diver d,TideVault v)
        {
            if(v==null || !Diving(d) || d.Profile.AtHarbor || d.Motor.Carried || d.Motor.Carrying ||
                d.Motor.Struggling || d.Motor.InGuardianAttack || !d.Profile.CanReach(v.origin+TideVault.Wheel))return -1;
            var eye=d.Motor.View;
            Vector3 pos=eye.position-v.origin;
            if(pos.z>-.42f || pos.sqrMagnitude>17)return -1;
            int chosen=-1;
            float best=.978f;
            Vector3 delta=default;
            for(int i=v.open?4:0;i<=(v.open?4:3);i++)
            {
                var q=(i==4?TideVault.Scroll:i==3?TideVault.Wheel:TideVault.Dial(i))-pos;
                float dot=Vector3.Dot(eye.forward,q.normalized);
                if(q.sqrMagnitude>7.29f || dot<=best)continue;
                best=dot;chosen=i;delta=q;
            }
            return chosen>=0 && !school.Obstructed(eye,delta)?chosen:-1;
        }

        string VaultPrompt(bool pressed)
        {
            var v=Wreck;
            int action=VaultTarget(local,v);
            if(action<0 || OwnBerth?.book==null)return null;
            var h=OwnBerth.book;
            if(action==4 && h.returnPlan)return h.returnComputer?"Petrel   ·   Plan archived":"Return-air plan   ·   Fit at home in K";
            if(action==4 && wreckArt?.Exposed!=true)return "Bolts withdrawn   ·   Stand clear";
            string key="["+local.Interaction.InteractKey+"] ";
            string label=action switch
            {
                4=>key+"Copy plan   ·   Return-air computer",
                3=>key+"Turn wheel   ·   "+v.Read()+(h.Charted(v)?"   /   Log  "+v.Read(true):"   /   Look up for air"),
                _=>key+dialLabels[action]+"   ·   "+v.Digit(action)+" → "+(v.Digit(action)%5+1)+"   /   "+v.Read()
            };
            if(pressed)
            {
                var input=new CoopInput{type="tidevault",slot=action,revision=v.revision};
                if(school.Replica)Send(input);
                else if(peers.TryGetValue(1,out var peer))HandleVault(1,peer,input);
            }
            return label;
        }

        void HandleVault(int id,Peer peer,CoopInput input)
        {
            var v=Wreck;
            if(v==null || !peers.TryGetValue(1,out var host) || input.revision!=v.revision ||
                (uint)input.slot>4 || Time.unscaledTime<peer.NextDiveAction)return;
            var d=peer.Diver;
            if(input.slot!=VaultTarget(d,v))return;
            peer.NextDiveAction=Time.unscaledTime+.19f;
            var h=d.Profile.Harbor;
            if(input.slot==4)
            {
                if(!v.open || h.returnPlan || Time.time<openingUntil)return;
                h.returnPlan=true;
                ServiceCredit(d,0,"Recovered Petrel chart");
                Tell(id,"Return-air computer learned   ·   At home, fit it in K  /  Exploration.",null);
            }
            else
            {
                if(!v.Turn(input.slot,input.revision))
                {
                    Tell(id,"The pins won't move. Count the three columns above the water.",null);
                    return;
                }
                if(v.open)openingUntil=Time.time+1.55f;
                host.Diver.Profile.SaveHarbor();
            }
            if(d==local)d.Interaction.PlayDiveAction(false);
            nextHarbor=0;
        }

        readonly DiveReturn.Trail returnTrail=new();
        void RememberSwim(Berth card)
        {
            var m=local.Motor;
            if(!m || !m.View){returnTrail.Clear();return;}
            returnTrail.Record(m.View.position,!Race && card?.book is {returnComputer:true} &&
                !local.Profile.AtHarbor && !local.Health.IsDead && local.Vitals.HeadUnderwater &&
                !local.Profile.OverLimit && m.IsSwimming && !m.Carried && !m.Pulling && !m.Hooked &&
                !m.Soaring && !m.InGuardianAttack && !Boats.DivingBell.Sheltered(m.View.position),m.Current+m.LegendFlow);
        }

        string IceReading()
        {
            if(Race || local==null || OwnBerth?.book is not {returnComputer:true} h || local.Profile.AtHarbor)return null;
            var v=Wreck;
            var note=DiveReturn.Read(local.Motor,local.Vitals,local.Profile,school,h.Charted(v)?v:null);
            return note=="Air   ·   Route uncertain"?"Ice above   ·   Route uncertain":note;
        }

        // Only local danger and the control needed now share a warning.
        // Keep the full partner display when there's no urgent direction.
        internal static string WarningControls(string warning,Berth b,float mine,float other)
        {
            if(b.lifting)return warning+"   ·   [L] Vent";
            if(!Linked(b))return warning;
            var link=b.link;
            bool sender=link.from==b.id;
            if(!link.agreed)return warning+"   ·   "+(sender?"[Y] Cancel":link.Name+" [Y] Accept");
            if(link.kind==PairKind.Air && other>=0)
                return warning+$"   ·   Air {(sender?mine:other):0} → {(sender?other:mine):0}   [Y] Release";
            return warning+"   ·   [Y] Release";
        }
        string WithControls(string warning,Berth b)
        {
            var mate=b.link is {kind:PairKind.Air,agreed:true} air?Source(air.Other(b.id)):null;
            return WarningControls(warning,b,local.Vitals.Oxygen,mate?.Vitals?mate.Vitals.Oxygen:-1);
        }
        internal static bool PitWaypoint(TideVault v,Berth b,Vector3 eye,float air)
        {
            return b?.book?.passagePin==7 && !b.lifting && !Linked(b) && air>.35f &&
                v?.sound is {revision:>0} bank && bank.throat!=default && !InsidePit(bank,eye);
        }
        string VaultReading()
        {
            var b=OwnBerth;
            if(Race || local==null || b?.book==null || local.Profile.AtHarbor)return null;
            var v=Wreck;
            var h=b.book;
            var eye=local.Motor.View;
            if(v!=null && v.Bell(eye.position)>0)
                return WithControls(local.Profile.OverLimit?"Pressure limit exceeded   ·   Ascend":"Breathing   ·   Petrel   /   "+v.Read(true),b);
            int heat=ThermalBand(local,v?.survey);
            if(heat>=2)return WithControls(heat==3?"Scalding vent   ·   Swim out!":"Hot core ahead   ·   Keep clear",b);
            if(PressureCall(v,h,eye) is string pressureNote)return WithControls(pressureNote,b);
            float air=local.Vitals.OxygenNormalized;
            if(air<=.35f && local.Vitals.HeadUnderwater)
            {
                // An offer can last fourteen seconds. Never let that offer
                // hide both tunnel exits, even before a computer is fitted.
                if(MineReading(v,h) is string escape)return WithControls(escape,b);
                if(v?.morrow is {revision:>0} cave && cave.Within(eye.position) &&
                    MorrowReading(v,h) is string end)return WithControls(end,b);
                string refill=!b.lifting && !Linked(b) && CacheReading() is string nearby?"   ·   "+nearby:"";
                if(h.returnComputer && DiveReturn.Read(local.Motor,local.Vitals,local.Profile,school,h.Charted(v)?v:null,returnTrail) is string route)
                    return WithControls(route,b)+refill;
                if(!b.lifting && !Linked(b))return "Low air   ·   Return to safety"+refill;
            }
            if(Linked(b) && !b.lifting)return PartnerReadout(b);
            if(EquipmentReading() is string gear)return gear;
            if(PitWaypoint(v,b,eye.position,air))return "Bottomless Pit   ·   Rim   "+Bearing(eye,v.sound.throat);
            if(MasonLine(ActiveWatch) is string trail)return trail;
            if(MorrowReading(v,h) is string pulse)return pulse;
            if(ReefReading(v,h) is string reefNote)return reefNote;
            if(MineReading(v,h) is string note)return note;
            if(heat==1 && local.Vitals.OxygenNormalized>.35f)
            {
                int next=RestSeconds(h,FulmarLine.Clock);
                return next>0?"Warm spring   ·   Next rest in "+next+" s":"Warm spring   ·   Watch your air";
            }
            if(scanText!=null && local.Vitals.OxygenNormalized>.35f)return scanText;
            if(local.Vitals.OxygenNormalized>.35f && CacheReading() is string cache)return cache;
            if(local.Vitals.OxygenNormalized>.36f && h.bottle?.active!=true && DenReading(eye) is string den)return den;
            if(local.Vitals.OxygenNormalized>.36f && SoundNotes(v,h,eye) is string offshore)return offshore;
            if(h.returnComputer && local.Vitals.HeadUnderwater)
                return DiveReturn.Read(local.Motor,local.Vitals,local.Profile,school,h.Charted(v)?v:null,returnTrail);
            var run=Passage;
            if(run.id==MidnightShoal.Id && (h.trackPetrel || !h.sawMidnight))
                return "Lanterns   ·   "+Bearing(eye,MidnightShoal.Water(run,(TideClock-run.start)/MidnightShoal.Duration));
            if(!h.trackPetrel || v==null)
            {
                if(OwnBerth.runCount>1 && OwnBerth.runUntil>TideClock && local.Vitals.OxygenNormalized>.35f)
                    return $"Mixed catch   ×{OwnBerth.runCount}   ·   {Mathf.CeilToInt(OwnBerth.runUntil-TideClock)} s";
                return local.Vitals.OxygenNormalized>.35f && CanGlide(local,OwnBerth)?"[,]   Unfold wing":null;
            }
            return "Petrel   ·   "+Bearing(eye,v.origin+TideVault.Entry);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // One record per connected diver. Only changed cards cross the reliable
        // channel. The ordinary fish/pose snapshots have no island or trophy arrays.
        [Serializable] internal sealed class Berth
        {
            public int shoreSeed,dock,shipDock,tankRevision,id,seat,known,catalog,revision,trial=-1,trialTime,points,cup=-1,remaining,front=-1,progress,active,routeSeed,node;
            // Only the contributing player's own snapshot carries their removal handles.
            public int[] crewDisplays;
            public bool hasDiveSite;
            public Vector3 diveSite;
            // Temporary installations belong to the crew member's voyage.
            // They never set an unlock bit or debit the lodge owner's save.
            public int loanLayout,reefTurn;
            public int[] reefDivers;
            internal int Sponsor(int number)=>reefDivers!=null && number>0 && number<=reefDivers.Length?reefDivers[number-1]:0;
            internal int ReefStyle(int number)
            {
                int style=(loanLayout>>(4*(number-1)))&15;
                return style>0 && style<HarborLog.ReefNames.Length?style:book.ReefAt(number);
            }
            internal void SetLoan(int number,int style,int diver)
            {
                int shift=4*(number-1);
                reefDivers??=new int[5];
                reefDivers[number-1]=diver;
                loanLayout=(loanLayout&~(15<<shift))|(style<<shift);
                reefTurn++;revision++;
            }
            public string name;
            public int wingRevision;
            public bool flying;
            public bool staging,lifting,spinning,carryingPump,supportsPump,icebox;
            public int orderWindow,marketWindow,litter;
            public bool locker;
            public int nookInvites,nookSlot;
            public string loanChart;
            public SignalTable theatre;
            public PackRun pack;
            public StageRole stunt;
            [NonSerialized] internal PackVista.Airship airship;
            public int packSerial;
            public bool offshoreMarket;
            public Vector3 marketPoint;
            public float marketYaw,stepUntil;
            internal string Snapshot(bool own)
            {
                var view=(Berth)MemberwiseClone();
                view.book=book?.ForNetwork(own);
                if(!own)
                {
                    view.crewDisplays=null;
                    view.nookSlot=0;
                    view.theatre=theatre?.ForVisitor();
                }
                return JsonUtility.ToJson(view);
            }
            internal void NormalizeExpedition()
            {
                if(pack is {Sane:true} && (offshoreMarket ?
                    id==1 && dock==0 && pack.game==0 && float.IsFinite(marketPoint.sqrMagnitude+marketYaw+stepUntil) :
                    dock==id))return;
                pack=null;offshoreMarket=false;stepUntil=0;
                marketPoint=default;marketYaw=0;
            }
            // Presentation only. Never load a collection, wallet or entitlement from another player.
            public int keelDesign;
            public bool wayfinder;
            public int dressIndex,dressLens;
            public bool simmering,fed;
            public int jacketRevision;
            public float reserve,greetUntil;
            public Vector3 container;
            public int canRevision;
            public Pairing link;
            public SpratCourse meet;
            public CastSprat shot;
            public int swimId,lap,split,swimScore;
            public bool back;
            public int duty,runCount;
            public int vote,pollSerial,course,nominated,waiting,shipmates;
            public float closing,reopen;
            public bool readyToSail,portrait;
            public Vector3 routeFrom;
            public float runUntil;
            public NightWatch watch;
            public int heads;
            public HarborLog book;
            public Vector3 coast,origin,goal,contact;
            public long seals;
            public bool planted,eligible,entered,atSea,pilot;
            public float depth,pierWidth,pierDepth,heading;
            // The pier runs along local -Z. Keep the same bearing when the crew returns.
            internal Quaternion Rotation=>Quaternion.Euler(0,heading,0);
            [NonSerialized] internal DiveApproach approach;
            internal Vector3 World(Vector3 offset)=>coast+Rotation*offset;
            internal Vector3 Local(Vector3 world)=>Quaternion.Inverse(Rotation)*(world-coast);
        }
        sealed class Mooring
        {
            internal readonly Berth card=new();
            internal readonly Dictionary<int,string> sent=new();
            public List<Vector3> safeLine;
            public bool reported;
            internal ulong packOwner;
            internal int guess;
            internal float offerAfter,dutyAfter,airGiven;
            internal int dig=-1,surveyPass,restTicks;
            internal float started;
            internal long restVisit;
            internal float chargeTime,wakeAt,pullingTab=-1,ventAt;
            internal float orderAt,deadline,health,tagCheck;
            internal int weather=-1;
            internal bool damaged,arrived;
            internal long startMoney;
        }
        readonly Dictionary<int,Berth> berths=new();
        readonly Dictionary<int,int> trackedTags=new();

        static readonly string[] races={"Longest fish · cm","Best sale value · $","Deepest catch · m","Rare markings · points","Most fish","Guardian sprint · seconds left","Earnings · $"};
        static readonly string[] forecasts={"Blood Moon","The Great Migration","Leviathan Rising","The Lost Fleet","The Frozen Sea","Abyssal Eclipse","Siren's Call"};
        static readonly string[] tasks={"Land a lunar fish","Catch five fish above 15 m","Catch a fish at 30 m or deeper","Catch three fish at 12 m or deeper","Land a frozen fish","Catch two fish at 20 m or deeper","Land a corrupted fish"};
        static readonly int[] goals={1,5,1,3,1,2,1};
        static readonly string[] clues={
            "A cracked receiver repeats three knocks. The reply comes from below the wreck.",
            "A brass plate shows seven stars. The lowest one points at a drowned bell.",
            "Inside the bell, a note reads ‘We built the doors to keep the light in.’",
            "The survey book lists a missing ship. Its last heading points back at you.",
            "A recording of your boat plays from a century-old instrument.",
            "Under the salt is an inscription. ‘Speak the names of the lost.’",
            "Seven voices answer. A chamber under the old city has opened."};
        float nextHarbor,finishCup;
        int raceKind=-1,catalogSize,front=-1;
        int MyBerth=>myId>0?myId:1;
        Berth OwnBerth=>berths.GetValueOrDefault(MyBerth);

        // Compare the same completed jobs after a local turn-in or a guest's
        // reliable personal update. Offers, partial trips and failed jobs never
        // advance these saved counters. A guest's first card is only a baseline.
        readonly struct PaidJobs
        {
            readonly int repairs,requests,returns,openings,crests;
            internal PaidJobs(HarborLog h)
            {
                repairs=h.commissions;
                requests=h.marine?.contracts??0;
                returns=h.charter?.fullReturns??0;
                openings=h.openings;
                crests=h.crowns;
            }
            internal void Confirm(FishingProfile p,HarborLog h)
            {
                if(h.commissions==repairs+1)p.Keelmark("Stillwater light","light",h.commissions,5);
                if(h.marine?.contracts==requests+1)p.Keelmark("Marine research","research",h.marine.contracts,5);
                if(h.charter?.fullReturns==returns+1)p.Keelmark("Three-trace charter","charter",h.charter.fullReturns,18);
                if(h.openings==openings+1)p.Keelmark("Drowned city","city",h.openings,18);
                int won=h.crowns & ~crests;
                for(int i=0;won!=0 && i<LegendHunt.All.Length;i++)
                    if((won&(1<<i))!=0)p.Keelmark("Guardian crest","crest"+i,1,18);
            }
        }

        static long Now=>DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        static long Week=>(Now-345600)/604800;
        static int WeatherTask(OceanRenderer ocean)
        {
            if(OceanRenderer.BloodMoon)return 0;
            if(OceanRenderer.Snowing)return 4;
            if(OceanRenderer.Gale && ocean.Front==4)return 5;
            // Change the shared signal every eight minutes of active ocean time.
            return (Mathf.FloorToInt(ocean.WaveTime/480)&3) switch {0=>1,1=>3,2=>2,_=>6};
        }
        // Arrival belongs to the live connection. Never persist it over a voyage save.
        void ArriveAtHarbor(int id,Peer peer)
        {
            var m=peer.Harbor;
            if(m.arrived || !OceanRenderer.Active || !OceanRenderer.Active.HasFloor)return;
            var b=m.card;
            b.id=id;b.seat=peer.Seat;b.name=peer.Diver.Nickname;b.book=peer.Diver.Profile.Harbor;
            berths[id]=b;
            m.arrived=true;
            peer.Diver.Profile.AtShipyard=()=>CanRefit(b,peer.Diver);
            var crew=CrewFor(peer.Seat/Seats);
            if(!Race && crew.mooredAt==0 && HomePort(crew)!=null)
            {
                BoardVoyage(crew,peer);
            }
            else if(!DockAt(peer,peer))
                Tell(id,"No clear harbor nearby. Sail farther into open water.");
            nextHarbor=0;
        }
        // Both a late connection and a crew member who missed departure
        // join the actual ship in their own seat. Neither can recall it.
        void BoardVoyage(Crew crew,Peer peer)
        {
            var b=peer.Harbor.card;
            b.dock=b.shipDock=0;
            peer.Diver.Profile.AtHarbor=false;
            var at=CrewSpawn(crew.boat,peer.Seat%Seats);
            PlacePassenger(crew,peer,at.position,false);
            peer.Diver.Motor.RestoreLook(Quaternion.Euler(0,crew.hull.rotation.eulerAngles.y,0),7);
            nextHarbor=0;
        }
        // Keep individual character saves, but only plant one plot for a shared boat.
        // A dedicated host can have a vacant seat zero, so prefer the existing plot.
        Peer LodgeOwner(Peer member)
        {
            if(Race)return member;
            Peer first=member;
            foreach(var other in peers.Values)
            {
                if(!other.Harbor.arrived || other.Seat/Seats!=member.Seat/Seats)continue;
                if(other.Harbor.card.planted)return other;
                if(other.Seat<first.Seat)first=other;
            }
            return first;
        }
        bool TryLodge(Berth actor,out Berth lodge)
        {
            lodge=null;
            return actor?.book!=null && actor.id>0 && actor.dock>0 &&
                berths.TryGetValue(actor.dock,out lodge) && lodge.planted && lodge.book!=null &&
                (actor.id==lodge.id || !Race && actor.seat>=0 && lodge.seat>=0 && actor.seat/Seats==lodge.seat/Seats);
        }
        bool TryCrewLodge(Berth actor,out Berth lodge)=>TryLodge(actor,out lodge) && actor.id!=lodge.id;
        bool AtHomePier(Berth b,Vector3 position)=>TryLodge(b,out var plot) && OnShore(plot,position);
        bool CanStudy(Berth b,Vector3 pos)=>TryLodge(b,out var lodge) && InLodge(lodge,pos);
        // Shared-boat crews use the same rooms but each operation still runs on
        // the caller's own profile, unless explicitly contributing a display.
        bool PersonalDesk(Berth b,Vector3 position)=>!Race && b!=null && AtHomePier(b,position) &&
            (b.dock==b.id || CanStudy(b,position));
        bool CanRefit(Berth b,Diver d)=>b!=null && d.Profile.AtHarbor && !d.Health.IsDead && !d.Motor.IsSwimming &&
            TryLodge(b,out var plot) &&
            CrewFor(b.seat/Seats)?.mooredAt==plot.id && InLodge(plot,d.Body.position) && ClearToRefit(plot);
        bool DockAt(Peer peer,Peer host)
        {
            host=LodgeOwner(host);
            var shore=host.Harbor.card;
            if(!shore.planted)
            {
                if(!PlaceHome(shore,host.Diver))return false;
                shore.planted=true;
            }
            SizePier(shore,host.Diver.Profile.Boat);
            if(homesArt.TryGetValue(shore.id,out var home))home.root.gameObject.SetActive(true);
            BuildHome(shore);
            peer.Harbor.card.dock=shore.id;
            peer.Diver.Profile.AtHarbor=true;
            var landing=homesArt[shore.id].landing;
            MoveDiver(peer,landing,false);
            peer.Diver.Motor.RestoreLook(landing.rotation,7);
            MoorFishingBoat(peer);
            peer.Harbor.card.shipDock=CrewFor(peer.Seat/Seats).mooredAt;
            return true;
        }
        void SetSail(Peer peer)
        {
            peer.Harbor.card.dock=0;
            peer.Diver.Profile.AtHarbor=false;
            MoveDiver(peer,CrewSpawn(peer.Diver.Profile.Boat,peer.Seat%Seats),false);
        }
        void SimulateHarbor()
        {
            var sea=OceanRenderer.Active;
            if(!sea || !sea.HasFloor || !school || school.Replica)return;
            TickLaunches();
            SwimMeet(Time.time);
            for(int slot=0;slot<=LastBoat;slot++)
            {
                var crew=CrewFor(slot);
                if(crew.mooredAt!=0 && !peers.ContainsKey(crew.mooredAt))LeavePier(crew);
            }
            foreach(var pair in peers)
            {
                var visitor=pair.Value;
                if(!visitor.Harbor.arrived)ArriveAtHarbor(pair.Key,visitor);
                if(visitor.Harbor.card?.airship!=null)FlyTogether(visitor,visitor.Harbor.card);
                SecureCatch(visitor.Diver);
                if(Race)TrackVisit(visitor);
                else if(visitor.Diver.Profile.Harbor.charter is {ticket:>0} activeContract &&
                    (visitor.Diver.Health.IsDead || Now>=activeContract.deadline ||
                     Wreck?.sound is {revision:>0} site && site.seed!=activeContract.world))
                {
                    string note=visitor.Diver.Profile.ReviewCharter(Wreck?.sound,Now,visitor.Diver.Health.IsDead);
                    if(note!=null){Tell(pair.Key,note);nextHarbor=0;}
                }
                var dock=visitor.Harbor.card.dock;
                if(dock==0 || visitor.Diver.Health.IsDead)continue;
                // A visiting diver returns to their own lodge when the owner leaves.
                if(!peers.TryGetValue(dock,out var host))
                {
                    if(!DockAt(visitor,visitor))SetSail(visitor);
                    nextHarbor=0;
                }
                else if(WithinLane(visitor))continue;
                else if(visitor.Diver.Motor.IsSwimming)
                {
                    DockAt(visitor,host);
                    Tell(pair.Key,"Set Sail from the pier before diving.");
                }
            }
            if(Time.time<nextHarbor)return;
            nextHarbor=Time.time+.65f;
            front=WeatherTask(sea);
            SurveyPetrel(sea);
            RadioWatch(sea);
            if(catalogSize<=0)catalogSize=items.Values.Count(v=>v && v.IsFish);
            if(raceKind>=0 && Time.time>=finishCup)SettleCup();
            foreach(var pair in peers)
            {
                int id=pair.Key;
                var peer=pair.Value;
                var m=peer.Harbor;
                var b=m.card;
                var d=peer.Diver;
                var p=d.Profile;
                var h=p.Harbor;
                b.hasDiveSite=p.Boat.FirstDiveSite.HasValue;
                b.diveSite=p.Boat.FirstDiveSite.GetValueOrDefault();
                if(h.Lab.Settle(h,Now,Resolve))
                {
                    if(h.tank.Count>0 || h.Lab.sanctuary?.Count>0 || h.Lab.cooldown>0)p.SaveHarbor();
                }
                p.FixedMarket=Race;
                b.marketWindow=p.FixedMarket?0:Buyer.Rotation(Now);
                if(!Race)
                {
                    AdvanceGalley(d,b,h,Now);
                    if(b.dock!=0 && h.loft?.Mail(p.Expedition.voyages)==true)p.SaveHarbor();
                    RefreshNooks(b);
                    RefreshTable(b);
                    CheckPack(peer,b);
                    SampleApproach(peer,b);
                    b.dressIndex=p.SuitIndex;
                    b.dressLens=p.Optic;
                    if(b.locker && !CanUseLocker(b,d.Body.position))b.locker=false;
                }
                b.name=d.Nickname;b.book=h;b.catalog=catalogSize;b.known=p.Journal.Count;
                if(!server && d==local)b.keelDesign=FleetPaint.Equipped;
                // The shared vessel flies its skipper's pennant. This is a display
                // flag, never an ownership or currency update from a joining player.
                b.wayfinder = id == 1 && WayfinderOwned();
                if(b.planted)SizePier(b,p.Boat);
                b.eligible=p.StoryRewards || journal?.storyComplete==true || p.NextSuit==null || h.beyond;
                if(b.eligible && !h.beyond){h.beyond=true;p.SaveHarbor();}
                if(h.season!=Week){h.season=Week;h.score=h.weekWins=0;p.SaveHarbor();}
                if(m.weather!=front){m.weather=front;p.eventGoal=Race?-1:front;p.eventProgress=0;}
                if(!Race)RadioReward(peer);
                b.front=front;b.progress=Math.Min(goals[front],p.eventProgress);
                if(!Race && b.progress>=goals[front] && (h.events&(1<<front))==0)
                {
                    h.events|=1<<front;
                    p.PearlReward(500+250*p.Suit.tier);
                    Tell(id,forecasts[front]+" completed. A shell trophy is waiting at home.");
                }
                if(p.trial)
                {
                    m.damaged|=d.Health.CurrentHealth+.001f<m.health;
                    m.health=d.Health.CurrentHealth;
                    if(Time.time>=m.deadline || d.Health.IsDead)EndTrial(d,false);
                }
                b.trial=p.trial?(int)p.trialHunt.kind:-1;
                b.seals=p.trialBits;b.trialTime=p.trial?Mathf.CeilToInt(m.deadline-Time.time):0;
                if(p.cupMode==6)p.cupScore=(int)Math.Clamp(p.Earnings-m.startMoney,0,int.MaxValue);
                b.cup=raceKind;b.points=p.cupScore;b.entered=p.cupMode>=0;
                b.remaining=Mathf.Max(0,Mathf.CeilToInt(finishCup-Time.time));
                b.atSea=d.Motor.IsSwimming;
                if(id==1 && p.Boat)WatchRoster(p.Boat,peers,out b.heads);
                if(b.active>0)
                {
                    var before=new PaidJobs(h);
                    AdvanceSounding(peer);
                    if(!server && d==local)before.Confirm(p,h);
                }
                if(!Race)FollowTag(id,peer);
                berths[id]=b;
            }
            foreach(var id in berths.Keys.ToArray())
            {
                if(peers.ContainsKey(id))continue;
                if(trackedTags.Remove(id,out var lost))school.ForgetTag(lost);
                if(berths[id].planted)
                    foreach(var resident in peers.Values)
                        if(!resident.Diver.Profile.AtHarbor && OnShore(berths[id],resident.Diver.Body.position))
                            SetSail(resident);
                launches.Remove(id);
                foreach(var plot in berths.Values)
                    if(plot.loanLayout!=0)
                        for(int number=1;number<=5;number++)
                            if(plot.Sponsor(number)==id)plot.SetLoan(number,0,0);
                berths.Remove(id);
                foreach(var p in peers.Values)p.Harbor.sent.Remove(id);
                BroadcastCard(id,new Berth{id=id,name=null});
            }
            if(!Race)for(int slot=0;slot<=LastBoat;slot++)CountCourses(CrewFor(slot),Time.time);
            foreach(var card in berths.Values)
            {
                if(!Race && peers.TryGetValue(card.id,out var contributor))RefreshCrewDisplays(contributor);
                BroadcastCard(card.id,card);
            }
            if(server){HarborArt();WatchScenery(berths.Values.FirstOrDefault());}
        }

        void BroadcastCard(int id,Berth card)
        {
            if(!server && peers.Count<2)return;
            string self=null,shared=null,selfWire=null,sharedWire=null;
            foreach(var pair in peers)
            {
                if(!server && pair.Value.Diver==local)continue;
                bool own=pair.Key==id;
                ref string packet=ref (own?ref self:ref shared);
                packet??=card.Snapshot(own);
                var sent=pair.Value.Harbor.sent;
                if(sent.TryGetValue(id,out var previous) && packet==previous)continue;
                sent[id]=packet;
                ref string wire=ref (own?ref selfWire:ref sharedWire);
                wire??=packet.Length>4500?"!"+ExpeditionArchive.Pack(packet):packet;
                SendTo(pair.Key,new CoopState{type="harbor",feedback=wire});
            }
        }
        void ReadHarbor(string json)
        {
            if(json.StartsWith("!",StringComparison.Ordinal))json=ExpeditionArchive.Decode(json.Substring(1),256*1024);
            var b=JsonUtility.FromJson<Berth>(json);
            if(string.IsNullOrEmpty(b.name)){berths.Remove(b.id);launches.Remove(b.id);return;}
            // Inline serialization may give an empty class for a null reference.
            // A closed expedition must clear both the model and its control state.
            b.NormalizeExpedition();
            if(berths.TryGetValue(b.id,out var priorCard) && priorCard.airship is { } route &&
                route.Matches(b.pack) && priorCard.dock==b.dock)b.airship=route;
            b.book.Arrange();
            berths[b.id]=b;
            // A borrowed decoration changes the host's tank even when the
            // visitor's account and personal collection have not changed.
            if (ledgerOpen && chapter==1 && collectionPage==6 && b.id==OwnBerth?.dock &&
                (priorCard?.reefTurn!=b.reefTurn || priorCard?.book?.reefRevision!=b.book.reefRevision))
                FillLedger();
            var crew=CrewFor(b.seat/Seats);
            if(crew!=null)crew.mooredAt=b.shipDock;
            if(b.id==MyBerth)
            {
                var p=local.Profile;
                if(myId>0 && world!=null && priorCard?.book!=null && priorCard.book==p.marketReplica)
                    new PaidJobs(priorCard.book).Confirm(p,b.book);
                p.AtHarbor=b.dock!=0;
                p.Boat.FirstDiveSite=b.hasDiveSite ? b.diveSite : null;
                p.SyncLab(b.book.Lab);
                p.marketReplica=b.book;
                p.replicaWindow=b.marketWindow;
                p.AtShipyard=()=>CanRefit(OwnBerth,local);
                p.trial=(uint)b.trial<LegendHunt.All.Length;
                p.trialHunt=p.trial?LegendHunt.All[b.trial]:null;
                p.trialBits=b.seals;
            }
        }
        void Tell(int id,string text)
        {
            if(!server && peers.TryGetValue(id,out var p) && p.Diver==local)HarborNotice(text);
            else if(peers.ContainsKey(id))SendTo(id,new CoopState{type="harborNote",feedback=text});
        }

        // Called only after the host has consumed the unique salvage, specimen or survey key.
        bool RecordService(Diver d,int guild,string work)
        {
            if(Race || school.Replica || d.Profile.FixedMarket)return false;
            d.Profile.Harbor.Service.Record(guild,work,Wreck?.sound);
            return true;
        }
        string ServiceCredit(Diver d,int guild,string work)
        {
            if(!RecordService(d,guild,work))return "";
            var crew=Wreck?.sound;
            d.Profile.SaveHarbor();
            if(crew!=null && peers.TryGetValue(1,out var owner) && owner.Diver!=d)SaveCut();
            nextHarbor=0;
            return "   ·   "+FieldService.Clubs[guild]+" +1";
        }

        void HarborOrder(int id,Peer peer,CoopInput input)
        {
            var m=peer.Harbor;
            var b=m.card;
            // A reconnect can reuse the same seat and lab revision. Reject
            // work from an expired keeper before advancing the nursery clock.
            if(input.slot is 30 or 31 or 63 or 64 or 124 or >=CrewJournal and <=CrewReef &&
                (!m.arrived || b.id!=id || !peers.TryGetValue(id,out var keeperPeer) || keeperPeer!=peer ||
                    !berths.TryGetValue(id,out var keeperCard) || keeperCard!=b))return;
            // Stopping a live performance must work even if the actor just
            // pressed a cue, moved, or received an older copy of the card.
            if(input.slot==121 && input.aquarium==8 && input.specimen==StageRole.Stop)
            {
                WithdrawRole(id,b);
                return;
            }
            if(Training(b,AtMeet(b)) || peer.Diver.Motor.RaftSeat || input.slot==0 && (rescueBoat!=null || capsule!=null && capsule.Count>0))return;
            if(input.slot==15){DriveLaunch(id,b,input);return;}
            if(b.pilot && input.slot!=14)return;
            var d=peer.Diver;
            var p=d.Profile;
            var h=p.Harbor;
            int n=input.specimen;
            bool atHome=AtHomePier(b,d.Body.position);
            bool safe=atHome || d.Motor.Aboard && !d.Motor.VisitingDeck;
            // A room exit can immediately follow a cue or switch. StageCommand
            // still checks the peer, seat, room and revision on the host.
            bool hatchExit=input.slot==119 && input.aquarium is >=0 and <=7 && n==-2 && b.id==id && !Race;
            // An acknowledged loan can be put away immediately, even if the
            // round trip was faster than the normal shop throttle. Only the
            // active sponsor may close this exact revision, once. LendReef
            // revalidates ownership, location and both revisions below.
            bool returnLoan=input.slot==CrewReef && n==0 && !Race &&
                TryCrewLodge(b,out var destination) && input.rescueTarget==destination.id &&
                destination.Sponsor(input.aquarium)==id && destination.reefTurn==input.cargoRevision &&
                input.revision==h.reefRevision;
            if(!hatchExit && !returnLoan && Time.unscaledTime<m.orderAt || b.book!=h || d.Health.IsDead || d.Motor.Carried ||
                d.Motor.Carrying || d.Motor.Struggling || d.Motor.InGuardianAttack)return;
            if(!hatchExit)m.orderAt=Time.unscaledTime+.18f;
            string result="Return to your deck or island first.";
            if(input.slot is 2 or 3 or 16 or 17 or 18 or 19 or 20 || input.slot is >=21 and <=34)
                h.Lab.Settle(h,Now,Resolve,true);
            if(ReservedForMason(ActiveWatch,id) && input.slot is 43 or 44 or 45 or 50 or 51 or 63)
            {Tell(id,"The rack line is still out.");return;}
            switch(input.slot)
            {
                case >=CrewJournal and <=CrewRemove when !Race && atHome:
                    result=CrewAquariumOrder(peer,input);
                    break;
                case CrewReef when !Race && CanStudy(b,d.Body.position):
                    result=LendReef(peer,input);
                    break;
                case 124 when !Race && safe && b.id==id:
                {
                    int number=input.aquarium;
                    if(input.revision!=h.reefRevision || number<1 || number>h.Plan.tanks.Length)break;
                    if(n==0 && b.Sponsor(number)!=0 && input.cargoRevision==b.reefTurn)
                    {
                        b.SetLoan(number,0,0);
                        result="Crew decoration put away.";
                        break;
                    }
                    int ticket=h.reefRevision;
                    result=p.DressReef(number,n,ticket);
                    if(ticket!=h.reefRevision)
                    {
                        if(b.Sponsor(number)!=0)b.SetLoan(number,0,0);
                        else b.reefTurn++;
                    }
                    break;
                }
                case 123 when !Race && atHome && b.id==id && input.revision==h.loft?.revision:
                    if(!QuaysideOrder(peer,b,input,out result))return;
                    break;
                case 122 when !Race && atHome && b.id==id && input.aquarium==b.dock && n is >=0 and <3:
                    if(WashFocus(b,d)!=n || !h.Cabinet.Beachcomb(n,berths[b.dock].book.poolStage,input.revision))return;
                    p.SaveHarbor();
                    result=PetrelCabinet.Names[n+3]+" found. Inspect the glass in Exploration.";
                    break;
                case 121 when !Race && (atHome || b.dock==0 && AtChartDesk(d)) && b.id==id:
                    if(!StartPack(peer,b,input))return;
                    result="Expedition deck updated.";break;
                case 120 when !Race && atHome && b.id==id && input.revision==h.Offing.revision:
                    if(n==8){if(!LongVoyageOrder(peer,b,input,out result))return;break;}
                    if(n==4 && input.aquarium!=0){if(!LegendOrder(peer,b,input,out result))return;break;}
                    if(n==3 && input.aquarium!=0)
                    {
                        if(!h.Offing.SetLaw(input.aquarium-1))return;
                        p.SaveHarbor();
                        result="Side ocean   ·   "+h.Offing.SeaName;break;
                    }
                    if(!h.Offing.Save(h,n,b.routeSeed,input.identity))return;
                    p.SaveHarbor();
                    result="Side voyage logged. Personal best   ·   "+h.Offing.Best(n);break;
                case 119 when !Race && b.id==id:
                    if(!StageCommand(peer,b,input))return;
                    result="Signal room   ·   "+(n==-2?"Left the table.":"Board changed.");
                    break;
                case 117 when !Race && b.id==id && atHome && input.aquarium is >=0 and <9 && n is >=0 and <162:
                    if(input.aquarium==7)
                    {
                        if(!ArrangeNook(peer,b,n/27,n%27,input.revision,false))return;
                        result="Nook arranged. The welcome lights are ready.";
                    }
                    else
                    {
                        if(h.Loft.revision!=input.revision)return;
                        // The chandlery uses all 30 saved rig IDs. The other stations pack
                        // a three-dial recipe and a separate guest, photo or hull choice.
                        result=input.aquarium==1?h.Loft.Dispatch(h,p.Expedition.voyages,1,n,0):
                            h.Loft.Dispatch(h,p.Expedition.voyages,input.aquarium,n%27,n/27);
                        if(result==null){Tell(id,"Check your supplies and notes in the loft.");return;}
                        p.SaveHarbor();
                    }
                    break;
                case 118 when !Race && b.id==id && atHome && n is >=0 and <6:
                    if(input.aquarium==0)
                    {
                        if(!InviteNook(b,n,input.revision))return;
                        result=(b.nookInvites&(1<<n))!=0?"Nook opened to this guest.":"Invitation withdrawn.";
                    }
                    else if(input.aquarium==1 && ArrangeNook(peer,b,n,0,input.revision,true))result="Design archived.";
                    else return;
                    break;
                case 116 when !Race && b.id==id && n is 0 or 1 && h.Crane.revision==input.revision:
                    if((n==0?!safe:!AtBellControls(d)) || !h.Crane.File(n==1,input.identity,n==0?0:p.Boat.Bell.Depth))return;
                    p.SaveHarbor();result=n==0?"Trial recorded. Lower the bell for a loaded run.":"Instrument basket secured.";break;
                case >=110 and <=114 when !Race && b.id==id && atHome && h.Pilot.revision==input.revision:
                    if(!h.Pilot.Alter(h,input.slot,n))return;
                    p.SaveHarbor();result="Course plan saved.";break;
                case 115 when !Race && b.id==id && atHome && h.Pilot.revision==input.revision && !d.Motor.IsSwimming:
                    if(!ChannelStart(b,n)){Tell(id,"Check the fleet and channel clearance.");return;}
                    result=PilotBook.Titles[n]+"   ·   Radio connected.";
                    break;
                case >=98 and <=102 when !Race && b.id==id && b.seat==0 && safe && p.Boat && input.aquarium==p.Boat.HullTier &&
                    h.Rails.revision==input.revision && (atHome || p.Boat.AtRest):
                    if(!h.Rails.Fit(p.Boat.HullTier,input.slot,n))return;
                    p.SaveHarbor();
                    result=input.slot==100?"Favorite layout recorded.":"Rail fittings changed.";
                    break;
                case >=103 and <=109 when !Race && b.id==id && h.Rails.revision==input.revision:
                    if(!SurveyTask(d,h.Rails,input.slot,n))
                    {
                        if(input.slot==103)Tell(id,n==1?"Stop with a clear port side in at least 3.5 m of water.":
                            "The probes need 18 m of open water. Try a shore fix in the shallows.");
                        return;
                    }
                    p.SaveHarbor();
                    result=input.slot switch
                    {
                        103=>n==1?"Shore fix   ·   "+h.Rails.Survey.Instructions():"Three probes deployed off the port side.",
                        104=>$"Fix recorded   ·   {h.Rails.Survey.error:0.0} m off target.",
                        105=>"Probe read. The chart now shows its drift.",
                        106=>"Instrument recovered. Take it to the start buoy.",
                        107=>h.Rails.Survey.Rule==0?"Capsule released.":
                            h.Rails.Survey.Tool+" after "+CurrentStudy.TripTime(h.Rails.Survey.trigger)+" seconds.",
                        108=>n==1?"Recovered. Try another release at the buoy.":
                            h.Rails.Survey.Rule==0?"Instrument returned. Your chart is ready.":h.Rails.Survey.LawResult,
                        _=>"Survey ended."
                    };
                    break;
                case >=92 and <=97 when !Race && b.id==id && atHome && CanStudy(b,d.Body.position):
                    var stock=h.Lab.sanctuary;
                    if(stock==null || (uint)input.aquarium>=stock.Count ||
                        !h.Lab.Rehearsal.Conduct(stock[input.aquarium],input.identity,input.slot-92,n,input.revision,FulmarLine.Clock))return;
                    h.Lab.revision++;
                    p.SaveHarbor();
                    result=input.slot==96?"Site chosen. Use Release in Predators when ready.":"Rehearsal updated.";
                    break;
                case 90 or 91 when !Race && safe && b.id==id && h.Tackle.revision==input.revision:
                    if(input.slot==90?!h.Tackle.Tie(n,input.aquarium,h.loft?.fiber??0):!h.Tackle.File(n,input.aquarium,input.identity,h.offing?.ActiveLaw??0))return;
                    p.SaveHarbor();
                    result=input.slot==90?"Rig stored and tied to your launch.":"Kelp run recorded.";
                    break;
                case 89 when !Race && b.id==id && h.Nacre.revision==input.revision:
                    if(!h.Nacre.Apply(p,Resolve,n,input.aquarium,input.identity))return;
                    p.SaveHarbor();
                    result=n==3?"Shelter saved.":n==4?"Gallery lining updated.":"Five catches framed.";
                    break;
                case 88 when !Race && b.id==id && h.Passenger.revision==input.revision:
                    if(!h.Passenger.Accept(n,input.aquarium))return;
                    p.SaveHarbor();
                    result=input.aquarium==0?"Shell study recorded.":"Back among the anemones.";
                    break;
                case >=82 and <=87 when !Race && atHome && b.id==id && input.aquarium is 0 or 1 && h.Yard.revision==input.revision:
                    if(!h.Yard.At(input.aquarium).Act(input.aquarium,input.slot-82,n,FulmarLine.Clock))return;
                    h.Yard.revision++;
                    p.SaveHarbor();
                    result=input.slot==84?"Cradle layout saved.":input.slot==86?"Fitting sealed.":"Dry dock updated.";
                    break;
                case >=79 and <=81 when !Race:
                    result=ChangeTrip(b,d,input);
                    if(result==null)return;
                    break;
                case 77 or 78 when !Race && h.Course.revision==input.revision:
                    if(input.slot==77 && h.Course.Leave())result="Course left. The sealed bottle is safe.";
                    else if(input.slot==78 && n==0 && h.Course.Keep())result="Favorite stored.";
                    else if(input.slot==78 && n is >0 and <=BottleRoute.Limit && h.Course.Forget(n-1,input.aquarium))
                        result="Removed from favorites. The recipe still works.";
                    else return;
                    p.SaveHarbor();
                    break;
                case 76 when !Race && b.id==id && (PersonalDesk(b,d.Body.position) ||
                    (Wreck?.sound!=null && QuayFocus(d,Wreck.sound) is 31 or 32)):
                    result=p.FitMeter(input.revision,false)??"Check the instrument rack.";
                    break;
                case 73 or 74 or 75 when b.id==id && PersonalDesk(b,d.Body.position):
                    result=p.InstituteOrder(Wreck?.sound,input.slot,n,input.revision)??"The board changed. Review your service record.";
                    break;
                case 72 when !Race:
                    result=LeavePart(id,d,input.revision);
                    break;
                case 40 when !Race:
                    h.Pin(0);h.trackPetrel=!h.trackPetrel;
                    if(h.trackPetrel)h.trackMorrow=h.trackReef=h.trackMine=false;
                    result=h.trackPetrel?"Follow the Petrel bearing on your dive display.":"Petrel bearing hidden.";
                    p.SaveHarbor();
                    break;
                // Tracing and fitting change only the caller's own gear. A shared crew has one lodge.
                case 41 when !Race && atHome && CanStudy(b,d.Body.position):
                    if(h.returnComputer)result="Return-air computer already fitted.";
                    else if(n==1)
                    {
                        var opened=Wreck;
                        if(!h.HasTracing(opened) || input.revision!=opened.revision || Time.time<openingUntil)return;
                        h.returnPlan=true;
                        p.SaveHarbor();
                        result="Chart traced. Fit your return-air computer here for free.";
                    }
                    else if(n!=0)return;
                    else if(!h.returnPlan)result="Recover the plan from the Petrel.";
                    else
                    {
                        h.returnComputer=true;
                        p.SaveHarbor();
                        result="Fitted. Air estimates include a reserve. Check the route yourself.";
                    }
                    break;
                case 42 when !Race && h.returnComputer:
                    h.coil=!h.coil;
                    p.SaveHarbor();
                    result=h.coil?"Detector on. Dive near the Petrel with an empty hand.":"Detector stowed.";
                    break;
                case 68 when b.id==id && n is 0 or 1 && CanUseLocker(b,d.Body.position):
                    b.locker=n==1;
                    if(b.locker)b.icebox=false;
                    b.dressIndex=p.SuitIndex;
                    b.dressLens=p.Optic;
                    result=b.locker?"Locker open. Only one optic fits at a time.":"Locker shut.";
                    break;
                case 69 when b.id==id && b.locker && CanUseLocker(b,d.Body.position):
                    result=input.revision==p.Optic && p.FitOwnedOptic(n)?(n==0?"Mount cleared.":OpticLabel(n)+" fitted."):"Check the current mount and your owned gear.";
                    b.dressLens=p.Optic;
                    break;
                case 65 or 66 or 67 when !Race && atHome && CanStudy(b,d.Body.position):
                    result=DrifterOrder(b,p,input);
                    break;
                case 63 when !Race && atHome && CanStudy(b,d.Body.position) && n is 1 or 2:
                    result=p.RestoreHarbor(n,input.aquarium,input.revision);
                    break;
                case 64 when !Race && atHome && input.revision==b.tankRevision:
                    result=p.MoveToGarden(n,input.identity,input.aquarium,Resolve);
                    break;
                case 62 when b.id==id && n is 0 or 1 && CanUseGalley(b,d.Body.position):
                    b.icebox=n!=0;
                    result=b.icebox?"Icebox open. Four chilled slots.":"Icebox closed.";
                    break;
                case >=56 and <=60 when b.id==id && CanUseGalley(b,d.Body.position):
                    result=p.GalleyAction(input.slot,n,input.aquarium,input.identity,input.revision,Now,Resolve);
                    if(input.slot is 56 or 57 or 58 or 60)b.icebox=true;
                    AdvanceGalley(d,b,h,Now);
                    break;
                case 62 or >=56 and <=60 when !Race && b.id==id:
                    result=KitchenHelp(b);
                    break;
                case 54 or 55 when !Race && atHome:
                    result=ArrangeMuseum(id,d,b,input);
                    break;
                case 71 when !Race && Wreck?.morrow is {revision:>0}:
                    h.Pin(0);h.trackMorrow=!h.trackMorrow;
                    if(h.trackMorrow)h.trackPetrel=h.trackMine=h.trackReef=false;
                    p.SaveHarbor();
                    result=h.trackMorrow?"Morrow Cut   ·   Keep to the middle. Both ends are open.":"Morrow bearing hidden.";
                    break;
                case 70 when !Race && Wreck?.reef is {revision:>0}:
                    h.Pin(0);h.trackReef=!h.trackReef;
                    if(h.trackReef)h.trackMorrow=h.trackPetrel=h.trackMine=false;
                    p.SaveHarbor();
                    result=h.trackReef?"Look for a blue lamp at Harp Reef.":"Reef bearing hidden.";
                    break;
                case 53 when !Race && Wreck?.gannet is {revision:>0}:
                    h.Pin(0);h.trackMine=!h.trackMine;
                    if(h.trackMine)h.trackMorrow=h.trackReef=h.trackPetrel=false;
                    p.SaveHarbor();
                    result=h.trackMine?"Gannet Cut   ·   Enter at the twin lights.":"Mine bearing hidden.";
                    break;
                case 52 when !Race && atHome && CanStudy(b,d.Body.position) && p.Expedition.scooter:
                    h.battery=HarborLog.FullBattery;
                    m.chargeTime=0;
                    p.SaveHarbor();
                    result="Dock charger   /   90 seconds of thrust.";
                    break;
                case 50 or 51 when !Race && atHome && CanStudy(b,d.Body.position) && !b.lifting:
                case >=43 and <=45 when !Race && atHome && CanStudy(b,d.Body.position):
                    result=p.UsePart(input.slot,input.revision);
                    break;
                case 46 when !Race && atHome && id==1 && Wreck?.survey is PetrelSurvey area:
                    if(courier!=0){result="Bring the cylinder outside before charting a new pass.";break;}
                    if(area.depleted!=PetrelSurvey.Full || input.revision!=area.pass)result="Finish the current survey first.";
                    else if(PetrelSurvey.Plot(Wreck,area.pass+1) is PetrelSurvey plots)
                    {
                        // Plot retains an existing spring. A pass from an older save can also find its first one.
                        Wreck.survey=plots;
                        if(Wreck.gannet is {revision:>0} mine)
                        {
                            mine.pass=plots.pass;
                            mine.stage=0;
                            mine.revision++;
                        }
                        p.SaveHarbor();
                        result="Six fresh returns mapped around the wreck.";
                    }
                    else result="No clear ground in this pass.";
                    break;
                case 47 when !Race && atHome && CanStudy(b,d.Body.position):
                    result="Only pieces in your collection fit this mount.";
                    if(h.Cabinet.Mount(n,input.revision))
                    {
                        result=h.Cabinet.installed==7?"Lantern pike complete. Open your case to inspect it.":"Seated "+PetrelCabinet.Names[n]+" in the cradle.";
                        p.SaveHarbor();
                    }
                    break;
                case 48 when !Race && atHome && CanStudy(b,d.Body.position):
                    result="Check the glass and review the arrangement again.";
                    if(h.Cabinet.Arrange(n,input.revision))
                    {
                        result=n==0?"Glass returned to your collection.":"Set "+PetrelCabinet.Patterns[n-1]+" on display.";
                        p.SaveHarbor();
                    }
                    break;
                case 49 when !Race && h.returnComputer && b.reserve<=0 && input.revision==b.canRevision:
                    b.staging=!b.staging;
                    b.canRevision++;
                    result=b.staging?"Aim at clear sand with 70 air. Placing a cache shares 40 units.":"Cache stowed.";
                    break;
                case 0:
                    // Obsolete return-home requests must never move a player or the vessel.
                    result="Use the helm to sail to your pier.";
                    break;
                case 1 when b.dock!=0 && !d.Motor.IsSwimming && !d.Motor.Climbing:
                    result=BoardAtPier(peer);
                    break;
                case 25:result=ClipPredator(d,id,n);break;
                case 24:result=RecoverRescue(d,n);break;
                case 26 when safe && (n!=2 || CanStudy(b,d.Body.position)):
                case >=28 and <=34 when atHome && CanStudy(b,d.Body.position):
                case 27 when atHome && CanStudy(b,d.Body.position):
                case >=21 and <=23 when atHome && CanStudy(b,d.Body.position):
                    if(input.revision!=h.Lab.revision){result="The lab changed. Check the latest figures.";break;}
                    if(input.slot is 30 or 31)
                    {
                        result=p.NurseryOrder(input.slot,n,input.aquarium,Resolve,out bool savedBrood);
                        if(savedBrood)b.tankRevision++;
                        break;
                    }
                    int studiesBefore=h.Lab.studies,releasedBefore=h.Lab.conservation;
                    var beforeRequest=new PaidJobs(h);
                    result=p.ResearchOrder(input.slot,n,Resolve,input.aquarium);
                    if(!Race && h.Lab.studies>studiesBefore)
                    {
                        if(h.Service.Specialty(b.duty)==3){h.Lab.Earn(1);result+="   ·   Naturalist +1 RP";}
                        result+=ServiceCredit(d,2,"Recorded live specimen");
                    }
                    else if(!Race && h.Lab.conservation>releasedBefore)
                        result+=ServiceCredit(d,2,"Released giant");
                    h.Lab.revision++;
                    p.SaveHarbor();
                    if(!server && d==local && input.slot==33)beforeRequest.Confirm(p,h);
                    break;
                case 16 when atHome && b.planted:
                    result=UpgradeHouse(b,peer,n);
                    break;
                case 2 when safe:
                {
                    var chosen=d.Inventory.SelectedSlot;
                    if(input.revision!=b.tankRevision || chosen==null || !chosen.Item || chosen.Catches.Count==0 ||
                        input.identity!=SpecimenKey(chosen))
                    {result="The selected catch changed. Choose it again.";break;}
                    int tank=h.Fitting(input.aquarium,chosen.HeldLength);
                    if(tank==0){result=h.TankHint(input.aquarium,chosen.HeldLength);break;}
                    result=p.ExhibitCatch(n,tank)?"Moved to "+h.Plan.tanks[tank-1].name+".":"Unable to display this fish.";
                    break;
                }
                case 3 when safe:
                {
                    int index=h.tank.FindIndex(e=>e.fish.exhibitId==n);
                    if(index<0 || input.revision!=b.tankRevision){result="That exhibit has changed.";break;}
                    if(h.Lab.Nursing(n)){result="Finish the nursery cycle before retrieval.";break;}
                    bool replica=h.tank[index].replica;
                    bool crewCopy=h.tank[index].CrewDisplay;
                    var species=Resolve(h.tank[index].species);
                    result=!species?"Species unavailable. Your catch is still saved.":
                        p.Retrieve(index,species)?(crewCopy?"Crew display removed.":replica?"Removed from the tank. You can add it again.":"Returned to your pack."):"Make space in your pack.";
                    break;
                }
                case 17 or 18 or 19 when safe:
                {
                    if(input.revision!=b.tankRevision){result="The collection changed. Try again.";break;}
                    if(input.aquarium<0 || h.Available(input.aquarium)==0)
                    {result="Tank full. Remove a fish or choose another tank.";break;}
                    float size=input.slot switch
                    {
                        17=>h.kept.Find(e=>e.fish.exhibitId==n)?.fish.length??0,
                        18=>p.Journal.Where(e=>e.speciesId==input.identity).Select(e=>e.longest).FirstOrDefault(),
                        _=>0
                    };
                    if(size>0 && h.Fitting(input.aquarium,size)==0){result=h.TankHint(input.aquarium,size);break;}
                    int count=p.DisplayCollection(input.aquarium,Resolve,input.slot==17?n:0,
                        input.slot==18?input.identity:null,input.slot==19);
                    result=count==0?"No new fish fit. Check size and free space, or keep another catch.":
                        count==1?"Added 1 fish to your aquarium.":$"Added {count} fish to your aquariums.";
                    if(count>0 && h.Available(input.aquarium)==0)result+=" All available slots are full.";
                    break;
                }
                case 20 when safe:
                {
                    var entry=h.kept.Find(x=>x.fish.exhibitId==n);
                    if(input.revision!=b.tankRevision || entry==null){result="That fish has moved.";break;}
                    var species=Resolve(entry.species);
                    result=!species?"Species unavailable. Your catch is safe.":
                        p.TakeKept(n,species)?"Returned to your pack.":"Make space in your pack.";
                    break;
                }
                case 4 when safe && (!Race || (uint)n<5):
                    result=p.BuyHarbor(n)?"Shipwright order delivered.":"Check your balance or ownership.";
                    break;
                case 5 when !Race && safe && (uint)n<=5 && (n==0 || h.Owns(n+5)):
                    h.vessel=n;result="Mooring updated.";break;
                case 6 when !Race && safe && (uint)n<5:
                    h.paint=n;result="Livery applied.";break;
                case 7 when (uint)n<HarborLog.titles.Length:
                    if(h.Progress(n,b.known,b.catalog)<h.Need(n,b.catalog) && (Race || !h.AdminTitle(n))){result="Title locked.";break;}
                    h.title=n;result="Now wearing "+HarborLog.titles[n];break;
                case 8 when !Race:
                    result=TagCatch(id,peer,n);break;
                case 9 when !Race && (uint)n<LegendHunt.All.Length:
                    result=Trial(peer,n);break;
                case 10 when !Race && id==1 && raceKind<0 && (uint)n<races.Length:
                    raceKind=n;finishCup=Time.time+(n==6?1800:600);
                    foreach(var entry in peers.Values)
                    {
                        entry.Diver.Profile.cupMode=n;
                        entry.Diver.Profile.cupScore=0;
                        entry.Harbor.startMoney=entry.Diver.Profile.Earnings;
                    }
                    result="Cup started · "+races[n];break;
                case 11 when !Race && b.eligible && safe:
                    if(b.active>0){result="Finish the current chart first.";break;}
                    result=BeginSounding(peer);break;
                case 12 when !Race && b.active>0:
                    b.active=0;result="Chart put away.";break;
                case 14 when !Race && (b.pilot || atHome && h.vessel>0 && !d.Motor.IsSwimming):
                    ToggleLaunch(b,!b.pilot);
                    result=b.pilot?"Radio helm connected.":"Moored at your pier.";break;
                case 13 when p.trial:
                    EndTrial(d,false);result="Trial ended.";break;
                default:
                    if(Race)result=input.slot switch
                    {
                        0=>"Use the pier bridge to visit another house.",
                        16=>"Go inside your own house to upgrade.",
                        2 or 3 or 17 or 18 or 19 or 20 or 4=>"Return to your house or boat first.",
                        _=>"Unavailable during Competitive."
                    };
                    else if(input.slot==11 && !b.eligible)result="Finish the story or earn the final suit.";
                    break;
            }
            if(input.slot is 4 or 5 or 6 or 7)p.SaveHarbor();
            b.revision++;
            // A lease on a selected inventory slot expires after any exhibit command.
            if(input.slot is 2 or 3 or 17 or 18 or 19 or 20 or 64)b.tankRevision++;
            nextHarbor=0;
            if(result!=null)Tell(id,result);
        }
        bool OnIsland(Vector3 pos)=>berths.Values.Any(b=>OnShore(b,pos));
        bool PlaceHome(Berth b,Diver d)
        {
            var sea=OceanRenderer.Active;
            if(Race)return PlaceCompetitiveHome(b,d);
            var boatAt=d.Profile.Boat.transform.position;
            for(int k=0;k<128;k++)
            {
                var q=boatAt+LegendGrounds.Radial((b.seat+k)*2.4f)*(54+2*k);
                q.y=d.Profile.SeaLevel+1.32f;
                if(Mathf.Abs(q.x-primary.boat.transform.position.x)<27)continue;
                // Leave an inland reserve for the estate even when the initial save owns a lodge.
                var inland=q-boatAt;
                inland.y=0;
                var rotation=Quaternion.LookRotation(inland);
                if(!ClearPlot(sea,q,rotation))continue;
                var approach=new DiveApproach(sea.FloorSeed,q,rotation);
                if(Wreck?.sound is {revision:>0} sites && approach.Blocked(sites))
                {
                    // Keep the market and its sighting puzzles at the saved
                    // coordinates. Turn the lodge and pier before building them.
                    bool clear=false;
                    for(int turn=5;turn<=60 && !clear;turn+=5)
                    for(int side=1;side>=-1;side-=2)
                    {
                        var facing=Quaternion.Euler(0,turn*side,0)*rotation;
                        if((facing*Vector3.back).z<=.35f)continue;
                        var lane=new DiveApproach(sea.FloorSeed,q,facing);
                        if(lane.Blocked(sites) || !ClearPlot(sea,q,facing))continue;
                        rotation=facing;
                        approach=lane;
                        clear=true;
                        break;
                    }
                    if(!clear)continue;
                }
                b.approach=approach;
                b.coast=q;b.heading=rotation.eulerAngles.y;
                return true;
            }
            return false;
        }

        bool ClearPlot(OceanRenderer sea,Vector3 q,Quaternion rotation)
        {
            if(Seafloor.Height(q)>q.y-5 || sea.ReefAt(q,14,out _))return false;
            if(sea.ReefAt(q+rotation*Vector3.forward*9,29,out _))return false;
            if(Wreck?.sound is {revision:>0} region && SeaRange(q,region.quay)<54)return false;
            if(berths.Values.Any(x=>x.planted && Vector3.Distance(x.coast,q)<74) ||
                peers.Values.Any(x=>Vector3.Distance(x.Diver.Profile.Boat.transform.position,q)<28))return false;
            bool bad=false;
            for(int j=0;j<12;j++)
            {
                var point=q+rotation*new Vector3((j%4-1.5f)*14,0,(j/4)*15-6);
                if(Seafloor.Height(point)>q.y-5 || sea.ReefAt(point,3,out _)){bad=true;break;}
            }
            // Reserve open water across the end of the pier for the full work deck.
            for(int j=-1;!bad && j<=1;j++)
            for(int row=0;row<2;row++)
            {
                var point=q+rotation*new Vector3(j*16,0,-23-row*12);
                if(Seafloor.Height(point)>q.y-6 || sea.ReefAt(point,10,out _))bad=true;
            }
            return !bad;
        }

        string Trial(Peer peer,int index)
        {
            var p=peer.Diver.Profile;
            var hunt=LegendHunt.All[index];
            if(p.trial || hunt.Count(p.Relics)<hunt.required || !InitGrounds())return "Finish this guardian’s relic hunt first.";
            if(Vector3.Distance(peer.Diver.Body.position,grounds[index].center)>55)return "Get within 55 m of "+hunt.Territory+".";
            p.trial=true;p.trialBits=0;p.trialHunt=hunt;
            peer.Harbor.deadline=Time.time+180;
            peer.Harbor.health=peer.Diver.Health.CurrentHealth;
            peer.Harbor.damaged=false;
            return "Find all five seals in three minutes. Stay close to collect, even if spotted.";
        }
        bool TakeSeal(Diver d,LegendHunt hunt,int slot)
        {
            var p=d.Profile;
            if(!p.trial || hunt!=p.trialHunt || (uint)slot>=5 || (p.trialBits&hunt.Bit(slot))!=0)return false;
            p.trialBits|=hunt.Bit(slot);
            if(hunt.Count(p.trialBits)==5)EndTrial(d,true);
            return true;
        }
        void EndTrial(Diver d,bool won)
        {
            var pair=peers.First(e=>e.Value.Diver==d);
            var m=pair.Value.Harbor;
            var p=d.Profile;
            if(won && Time.time<=m.deadline && !d.Health.IsDead)
            {
                var before=new PaidJobs(p.Harbor);
                int bit=1<<(int)p.trialHunt.kind;
                p.Harbor.crowns|=bit;
                if(!m.damaged && d.Health.CurrentHealth>=m.health)p.Harbor.perfect|=bit;
                if(p.cupMode==5)p.cupScore=Math.Max(p.cupScore,Mathf.CeilToInt(m.deadline-Time.time));
                p.SaveHarbor();
                if(!server && d==local)before.Confirm(p,p.Harbor);
                Tell(pair.Key,"Guardian crest won · "+p.trialHunt.name);
            }
            else Tell(pair.Key,"Trial over · your original relics are safe.");
            p.trial=false;p.trialBits=0;p.trialHunt=null;
        }
        void SettleCup()
        {
            int high=peers.Values.Where(x=>x.Diver.Profile.cupMode==raceKind).Select(x=>x.Diver.Profile.cupScore).DefaultIfEmpty().Max();
            foreach(var pair in peers)
            {
                var p=pair.Value.Diver.Profile;
                if(p.cupMode!=raceKind)continue;
                bool won=high>0 && high==p.cupScore;
                if(won){p.Harbor.cups++;p.Harbor.weekWins++;p.SaveHarbor();}
                Tell(pair.Key,won?"Cup won · "+races[raceKind]:"Cup finished · "+high+" to beat");
                p.cupMode=-1;
            }
            raceKind=-1;
        }
    }
}

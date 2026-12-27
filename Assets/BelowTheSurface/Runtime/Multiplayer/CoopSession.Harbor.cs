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
            public string name;
            public HarborLog book;
            public Vector3 coast,origin,goal,contact;
            public long seals;
            public bool planted,eligible,entered,atSea,pilot;
            public float depth,pierWidth,pierDepth,heading;
            // The pier runs along local -Z. Keep the same bearing when the crew returns.
            internal Quaternion Rotation=>Quaternion.Euler(0,heading,0);
            internal Vector3 World(Vector3 offset)=>coast+Rotation*offset;
            internal Vector3 Local(Vector3 world)=>Quaternion.Inverse(Rotation)*(world-coast);
        }
        sealed class Mooring
        {
            internal readonly Berth card=new();
            internal readonly Dictionary<int,string> sent=new();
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
            if(!DockAt(peer,peer))
                Tell(id,"No clear harbor nearby. Try returning from your deck in open water.");
            nextHarbor=0;
        }
        bool DockAt(Peer peer,Peer host)
        {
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
            for(int slot=0;slot<=LastBoat;slot++)
            {
                var crew=CrewFor(slot);
                if(crew.mooredAt!=0 && !peers.ContainsKey(crew.mooredAt))LeavePier(crew);
            }
            foreach(var pair in peers)
            {
                var visitor=pair.Value;
                if(!visitor.Harbor.arrived)ArriveAtHarbor(pair.Key,visitor);
                if(Race)TrackVisit(visitor);
                var dock=visitor.Harbor.card.dock;
                if(dock==0 || visitor.Diver.Health.IsDead)continue;
                // A visiting diver returns to their own lodge when the owner leaves.
                if(!peers.TryGetValue(dock,out var host))
                {
                    if(!DockAt(visitor,visitor))SetSail(visitor);
                    nextHarbor=0;
                }
                else if(visitor.Diver.Motor.IsSwimming || visitor.Diver.Motor.Aboard)
                {
                    DockAt(visitor,host);
                    Tell(pair.Key,"Set Sail from the pier before diving.");
                }
                else if(CrewFor(visitor.Seat/Seats).mooredAt==0 && visitor.Diver.Profile.Boat.Uncrewed)
                    MoorFishingBoat(visitor);
            }
            if(Time.time<nextHarbor)return;
            nextHarbor=Time.time+.65f;
            front=WeatherTask(sea);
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
                b.name=d.Nickname;b.book=h;b.catalog=catalogSize;b.known=p.Journal.Count;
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
                if(b.active>0)AdvanceSounding(peer);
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
                berths.Remove(id);
                foreach(var p in peers.Values)p.Harbor.sent.Remove(id);
                BroadcastCard(id,new Berth{id=id,name=null});
            }
            foreach(var card in berths.Values)BroadcastCard(card.id,card);
            if(server){HarborArt();WatchScenery(berths.Values.FirstOrDefault());}
        }

        void BroadcastCard(int id,Berth card)
        {
            if(!server && peers.Count<2)return;
            string packet=JsonUtility.ToJson(card);
            string wire=null;
            foreach(var pair in peers)
            {
                if(!server && pair.Value.Diver==local)continue;
                var sent=pair.Value.Harbor.sent;
                if(sent.TryGetValue(id,out var previous) && packet==previous)continue;
                sent[id]=packet;
                wire??=packet.Length>4500?"!"+ExpeditionArchive.Pack(packet):packet;
                SendTo(pair.Key,new CoopState{type="harbor",feedback=wire});
            }
        }
        void ReadHarbor(string json)
        {
            if(json.StartsWith("!",StringComparison.Ordinal))json=ExpeditionArchive.Decode(json.Substring(1),256*1024);
            var b=JsonUtility.FromJson<Berth>(json);
            if(string.IsNullOrEmpty(b.name)){berths.Remove(b.id);launches.Remove(b.id);return;}
            b.book.Arrange();
            berths[b.id]=b;
            var crew=CrewFor(b.seat/Seats);
            if(crew!=null)crew.mooredAt=b.shipDock;
            if(b.id==MyBerth)
            {
                var p=local.Profile;
                p.AtHarbor=b.dock!=0;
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

        void HarborOrder(int id,Peer peer,CoopInput input)
        {
            var m=peer.Harbor;
            var b=m.card;
            if(input.slot==15){DriveLaunch(id,b,input);return;}
            if(b.pilot && input.slot!=14)return;
            var d=peer.Diver;
            var p=d.Profile;
            var h=p.Harbor;
            int n=input.specimen;
            bool atHome=b.dock==id && OnShore(b,d.Body.position);
            bool safe=atHome || d.Motor.Aboard && !d.Motor.VisitingDeck;
            if(Time.unscaledTime<m.orderAt || b.book!=h || d.Health.IsDead || d.Motor.Carried ||
                d.Motor.Carrying || d.Motor.Struggling || d.Motor.InGuardianAttack)return;
            m.orderAt=Time.unscaledTime+.18f;
            string result="Return to your deck or island first.";
            switch(input.slot)
            {
                case 0 when !Race || n==id:
                    if(!peers.TryGetValue(n,out var host) || !host.Harbor.arrived)break;
                    if(d.Motor.IsSwimming || d.Motor.Climbing || (!safe && b.dock==0))
                    {result="Board your boat before returning to harbor.";break;}
                    if(b.dock==0 && p.Boat.Bell.Out && !p.Boat.Bell.Wreck)
                    {result="Raise the diving bell before returning to harbor.";break;}
                    if(!DockAt(peer,host)){result="Sail farther into open water first.";break;}
                    result=n==id?"Welcome back to Saltglass Harbor.":"Visiting "+host.Diver.Nickname+"’s lodge.";
                    break;
                case 1 when b.dock!=0 && !d.Motor.IsSwimming && !d.Motor.Climbing:
                    result=BoardAtPier(peer);
                    break;
                case 16 when atHome:
                    result=UpgradeHouse(b,peer,n);
                    break;
                case 2 when safe:
                {
                    var chosen=d.Inventory.SelectedSlot;
                    if(input.revision!=b.tankRevision || chosen==null || !chosen.Item || chosen.Catches.Count==0 ||
                        input.identity!=SpecimenKey(chosen))
                    {result="The selected catch changed. Choose it again.";break;}
                    int tank=h.Available(input.aquarium);
                    if(tank==0){result="Tank full. Choose another aquarium or retrieve a fish.";break;}
                    result=p.ExhibitCatch(n,tank)?"Moved to "+h.Plan.tanks[tank-1].name+".":"Unable to display this fish.";
                    break;
                }
                case 3 when safe:
                {
                    int index=h.tank.FindIndex(e=>e.fish.exhibitId==n);
                    if(index<0 || input.revision!=b.tankRevision){result="That exhibit has changed.";break;}
                    bool replica=h.tank[index].replica;
                    var species=Resolve(h.tank[index].species);
                    result=!species?"Species unavailable. Your catch is still saved.":
                        p.Retrieve(index,species)?(replica?"Removed from the tank. You can add it again.":"Returned to your pack."):"Make space in your pack.";
                    break;
                }
                case 17 or 18 or 19 when safe:
                {
                    if(input.revision!=b.tankRevision){result="The collection changed. Try again.";break;}
                    if(input.aquarium<0 || h.Available(input.aquarium)==0 || h.tank.Count>=h.capacity)
                    {result="Tank full. Remove a fish or choose another tank.";break;}
                    int count=p.DisplayCollection(input.aquarium,Resolve,input.slot==17?n:0,
                        input.slot==18?input.identity:null,input.slot==19);
                    result=count==0?"No new fish to add. Choose Keep at the market or catch a new species.":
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
                    if(h.Progress(n,b.known,b.catalog)<h.Need(n,b.catalog)){result="Title locked.";break;}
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
            if(input.slot is 2 or 3 or 17 or 18 or 19 or 20)b.tankRevision++;
            nextHarbor=0;
            Tell(id,result);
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
                b.coast=q;b.heading=rotation.eulerAngles.y;
                return true;
            }
            return false;
        }

        bool ClearPlot(OceanRenderer sea,Vector3 q,Quaternion rotation)
        {
            if(Seafloor.Height(q)>q.y-5 || sea.ReefAt(q,14,out _))return false;
            if(sea.ReefAt(q+rotation*Vector3.forward*9,29,out _))return false;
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
            return "Recover all five seals in three minutes. Stay out of sight.";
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
                int bit=1<<(int)p.trialHunt.kind;
                p.Harbor.crowns|=bit;
                if(!m.damaged && d.Health.CurrentHealth>=m.health)p.Harbor.perfect|=bit;
                if(p.cupMode==5)p.cupScore=Math.Max(p.cupScore,Mathf.CeilToInt(m.deadline-Time.time));
                p.SaveHarbor();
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

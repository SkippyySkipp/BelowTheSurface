using UnityEngine;

namespace BelowTheSurface.Inventory
{
    public sealed partial class FishingProfile
    {
        // The order stays open until the diver returns. Revalidate catch
        // eligibility from the restored pack before showing any credit.
        internal enum ReefRun { None, Open, One, Pair, Broad, PaidPair, PaidBroad }
        internal const int PairBonus = 25;
        internal int Contract => Expedition.regularDeck is { Length: 8 } deck && (uint)Expedition.regularIndex < 8
            ? deck[Expedition.regularIndex] : 0;
        internal int HarnessPrice => Expedition.harness < 3 ? 6 * (Expedition.harness + 1) : 0;
        internal int RunCount { get; private set; }
        internal int MarksEarned;
        bool receivedQuestLedger;
        internal int RunGoal => Contract switch
        {
            1 => 12 + RunBand * 4, 2 => 2 + RunBand / 2, 3 => 5 + RunBand,
            4 => 2 + RunBand / 3, 5 => 2 + RunBand / 3,
            6 => Mathf.Min(5, 4 + RunBand / 2), 7 => 6 + RunBand, _ => 2
        };
        internal string RunTitle => Contract switch {
            1 => "Long swim", 2 => "Deep fishing", 3 => "Stay down",
            4 => "Big fish", 5 => RunBand == 0 ? "Dive practice" : "Sonar hunt",
            6 => "Fill your net", 7 => "Stay still", _ => "Catch fish"
        };
        internal string RunUnit => Contract switch { 1 => " m", 3 or 7 => " sec", _ => "" };
        internal string RunProgress => $"{RunCount}/{RunGoal}{RunUnit}";
        internal string RunTask => Contract switch {
            1 when !NextStep => $"Dive to {TargetDepth} m or deeper",
            1 => $"Swim straight ahead for {RunGoal} m",
            2 or 6 => $"Catch {RunGoal} fish{CatchDepthHint}",
            3 => $"Stay {TargetDepth} to {TargetDepth+2} m deep for {RunGoal} seconds",
            4 => $"Catch {RunGoal} fish marked BIG{CatchDepthHint}",
            5 when RunBand == 0 => NextStep ? "Swim back up to the surface" : $"Dive to {TargetDepth} m or deeper",
            5 when NextStep => "Swim 8 m from where you pressed [Z]",
            5 => $"Press [Z] at {TargetDepth} m or deeper",
            7 => $"Stay still for {RunGoal} seconds at {TargetDepth} m or deeper",
            _ => "Catch two fish" + CatchDepthHint
        };
        internal string OrderStep => !RunReady ? RunTask : NextStep ? "Dive again before returning to your boat" : "Go back to your boat";
        internal string ReefOffer => $"{RunTitle}  |  {RunProgress}  |  {OrderStep}";
        internal bool TrackingHunt => HuntHints && NeedsRelics;
        internal bool ShowOrders => !Learning && ReefOpen && !TrackingHunt && (!DeckDisplay || Destination == 0);
        // Keep an ordinary dive available while the saved side order waits for its weather.
        internal bool WeatherUnlocked => !Learning && Expedition.voyages > 0;
        internal string WeatherOrder => Expedition.weatherOrder switch
        {
            1 => (Ocean.OceanRenderer.BloodMoon ? "Blood Moon! Sell" : "Wait for a Blood Moon. Then sell") +
                $" {4-Expedition.moonSales} fish (+5 tokens)",
            2 => (Ocean.OceanRenderer.Snowing ? "Snow! Catch" : "Wait for snow. Then catch") +
                $" {3-Expedition.iceFish} ice fish (+3 tokens)",
            _ => (Ocean.OceanRenderer.Gale ? "Storm! Sell" : "Wait for a storm. Then sell") +
                $" {5-Expedition.stormSales} fish (+4 tokens)"
        };
        internal string OrderNote => WeatherUnlocked ? WeatherOrder : ReefOffer;
        internal bool DeckDisplay => motor && motor.Aboard && !motor.VisitingDeck;

        bool FitHarness(int expected)
        {
            int cost = HarnessPrice;
            if (OnlineCargo != null || OnlineGearPurchase != null || health.IsDead || !Near(Station.Gear) ||
                expected != Expedition.harness || cost == 0 || Expedition.marks < cost) return false;
            data.expedition.marks -= cost;
            data.expedition.harness++;
            SetPackLevel(PackLevel);
            WeighPack();
            Save();
            Sold?.Invoke();
            return true;
        }

        void GrantMarks(int amount)
        {
            if (amount <= 0) return;
            data.expedition.marks += amount;
            MarksEarned += amount;
        }

        // Ordinary catch rewards continue independently of the assigned order.
        void Tally(ref int counter, int amount, int goal, int prize)
        {
            counter += amount;
            GrantMarks(counter / goal * prize);
            counter %= goal;
        }
        void AdvanceWeather(ref int progress, int amount, int target, int reward)
        {
            progress += amount;
            if (progress < target) return;
            progress = 0;
            GrantMarks(reward);
            NextOrder(true);
        }
        void CountCatch(bool iced)
        {
            Tally(ref data.expedition.ordinaryFish,1,30,1);
            if (WeatherUnlocked && Expedition.weatherOrder == 2 && iced)
                AdvanceWeather(ref data.expedition.iceFish,1,3,3);
        }
        void CountSales(int count, bool storm, bool moon)
        {
            if (count <= 0 || !WeatherUnlocked) return;
            if (Expedition.weatherOrder == 0 && storm)
                AdvanceWeather(ref data.expedition.stormSales,count,5,4);
            else if (Expedition.weatherOrder == 1 && moon)
                AdvanceWeather(ref data.expedition.moonSales,count,4,5);
        }

        internal ReefRun Run { get; private set; }
        internal int ReefPayout;
        internal int AscentPenalty => Mathf.RoundToInt(100 * CatchDrag);
        internal bool ReefOpen => Run is ReefRun.Open or ReefRun.One or ReefRun.Pair or ReefRun.Broad;
        static int nextTag;
        int reefTag;
        internal int ReefTag => !Learning && ReefOpen && OnlineCargo == null && motor && motor.IsSwimming &&
            !motor.RemoteAvatar && !health.IsDead ? reefTag : 0;

        [System.Serializable]
        struct DiveOrder
        {
            public int contract, voyages, band, count;
            public bool ping;
            public Vector3 origin;
            public System.Collections.Generic.List<string> specimens;
        }
        readonly System.Collections.Generic.HashSet<string> pendingCatches=new();
        bool resumeDive,orderDirty;
        float nextOrderSave;
        int priorSwim;

        DiveOrder Progress() => new DiveOrder{contract=Contract,voyages=Expedition.voyages,
            band=RunBand,count=RunCount,ping=Contract==5 && RunBand>0 && haveOrigin,origin=fieldOrigin};

        void ResumeOrder(DiveOrder order)
        {
            if(saveKey==null || Learning || data.reefRun!=ReefRun.Open || order.voyages!=Expedition.voyages ||
                order.contract!=Contract || order.count<=0 || (uint)order.band>6)return;
            RunBand=order.band;
            if(order.count>RunGoal){RunBand=0;return;}
            if(!FieldOrder)
            {
                if(order.specimens!=null)pendingCatches.UnionWith(order.specimens);
                return;
            }
            data.dive=order;
            RunCount=order.count;
            Run=RunCount==RunGoal?ReefRun.Pair:ReefRun.One;
            resumeDive=true;
            // The new spawn point is not part of a swim. Keep the completed
            // metres, then measure the remaining distance from the next dive.
            if(Contract==1)priorSwim=RunCount;
            if(Contract is 3 or 7)heldSeconds=RunCount;
            if(Contract==5 && order.ping){fieldOrigin=order.origin;haveOrigin=true;}
        }

        internal void ResumeReefPack(Multiplayer.CoopSlot[] slots)
        {
            if(pendingCatches.Count==0)return;
            foreach(var slot in slots)
                if(slot.catches!=null)
                    for(int i=0;i<slot.catches.Length;i++)
                    {
                        ref var fish=ref slot.catches[i];
                        // Each specimen must still be in this diver's pack.
                        if(!string.IsNullOrEmpty(fish.specimenId) && pendingCatches.Remove(fish.specimenId))
                            fish.reefTag=reefTag;
                    }
            pendingCatches.Clear();
            resumeDive=true;
        }

        internal void FlushOrder()
        {
            if(!orderDirty)return;
            Save();
            nextOrderSave=Time.unscaledTime+1;
            orderDirty=false;
        }

        void LoseReefPack()
        {
            bool hadProgress=data.dive.count>0;
            ResetReefPack();
            if(hadProgress)Save();
        }

        void ResetReefPack()
        {
            data.dive=default;
            pendingCatches.Clear();
            resumeDive=orderDirty=false;
            nextOrderSave=priorSwim=0;
            reefTag = ++nextTag;
            ResetFieldWork();
            RunCount = 0;
            Run = data.reefRun;
        }

        internal void ReceiveReef(ReefRun state, int count, int band, bool nextStep)
        {
            remoteStep = nextStep;
            RunBand = Mathf.Clamp(band,0,6);
            Run = state;
            RunCount = count;
        }

        void UpdateReefPack()
        {
            if (OnlineCargo != null || data.reefRun != ReefRun.Open || FieldOrder) return;
            int count = 0, minimumDepth = MinimumCatchDepth;
            var eligible=data.dive.specimens;
            eligible?.Clear();
            foreach (var slot in inventory.Slots)
            {
                if (slot.IsEmpty || !slot.Item.IsFish) continue;
                foreach (var fish in slot.Catches)
                {
                    if (fish.reefTag != reefTag || fish.depth < minimumDepth) continue;
                    if (Contract==4 && !CountsAsBig(fish.length,fish.depth))continue;
                    count++;
                    if(saveKey!=null && !string.IsNullOrEmpty(fish.specimenId))
                        (eligible??=new()).Add(fish.specimenId);
                }
            }
            RunCount = Mathf.Min(count,RunGoal);
            Run = count >= RunGoal ? ReefRun.Pair : count > 0 ? ReefRun.One : ReefRun.Open;
            data.dive=count>0?Progress():default;
            data.dive.specimens=eligible;
            if(count==0)resumeDive=false;
        }

        void TrackReefRun()
        {
            if (study != null && !studyStarted && motor.enabled)
            {
                studyStarted = true;
                StudyEvent("start");
            }
            if (study != null && motor.IsSwimming != studyWet)
            {
                studyWet = motor.IsSwimming;
                StudyEvent(studyWet ? "water" : "out");
            }
            if (Learning || data.reefRun != ReefRun.Open || health.IsDead) return;
            // A reconnect places the avatar on deck. It must not cash in an
            // underwater order or break a timed hold while returning to depth.
            if(resumeDive)
            {
                if(!FieldDiver)return;
                if(!RunReady && Contract is 3 or 7 && !HoldingDepth(vitals.DepthMeters))return;
                resumeDive=false;
            }
            TrackFieldWork(Time.deltaTime);
            if (!RunReady || !OnDeck || motor.Carried) return;
            UpdateReefPack();
            if (!RunReady) return;
            int bonus = RunCash;
            GrantMarks(RunMarks);
            data.expedition.lastAward = ReefPayout = bonus;
            data.expedition.voyages++;
            NextOrder(false);
            ResetReefPack();
            ChooseShelf();
            Credit(bonus);
            Save();
            Sold?.Invoke();
            QuestKeelmark();
            StudyEvent("landed");
        }

        // Only the diver at this keyboard owns the local paint locker. The
        // server simulates other divers too, including guests on a hosted boat.
        internal void Keelmark(string source,string job,int number,int chance)
        {
            if(number<=0 || !motor || motor.ServerControlled || motor.RemoteAvatar || GodMode)return;
            var sea=Ocean.OceanRenderer.Active;
            if(!sea || !sea.HasFloor)return;
            // Direct solo and hosted Save 1 can share terrain but have separate ledgers.
            string world=saveKey!=null && saveKey.EndsWith(".profile.solo",System.StringComparison.Ordinal)
                ? "solo."+Player.DiveDisplay.SaveSlot.ToString("x8") : "sea."+sea.FloorSeed.ToString("x8");
            global::FleetPaint.Earn(source,$"{world}.{job}.{number:x8}",chance,1);
        }

        internal void QuestKeelmark()
        {
            // NextOrder has already drawn another card. Use the actual payout
            // carried in the owner's expedition ledger, including the field bonus.
            for(int band=0;band<=6;band++)
            {
                int cash=PairBonus+band*(20+5*band);
                if(Expedition.lastAward!=cash && Expedition.lastAward!=cash+10)continue;
                Keelmark("Dive quest","quest",Expedition.voyages,band>=2?12:5);
                return;
            }
        }

        // Optional supervised playtests only. Local host log, no account, voice or location data.
        static readonly bool studyEnabled = System.Array.IndexOf(
            System.Environment.GetCommandLineArgs(), "-diveStudy") >= 0;
        string study;
        float studyStart;
        bool studyWet, studyStarted;
        void BeginDiveStudy()
        {
            if (!studyEnabled) return;
            study = System.Guid.NewGuid().ToString("N").Substring(0,8);
            studyStart = Time.realtimeSinceStartup;
            studyWet = studyStarted = false;
        }
        void StudyEvent(string action)
        {
            if (study == null || OnlineCargo != null || motor.RemoteAvatar) return;
            Debug.Log($"[DiveStudy] {study} {Time.realtimeSinceStartup-studyStart:0.0}s {action} sales={Sales} run={Run}");
        }

        // Ten independent milestones, preferences, one-time tips and twelve quarter-metre ticks.
        // One integer travels only to the owning peer, outside inventory revisions.
        internal enum Lesson { Walk, Anchor, Rope, Swim, Depth, Fish, Board, Sell, Gear, Journal,
            Skip, Restart, TipsOff, TipsOn, Storm, Predator, Pressure, Vacuum, Ship, Habitat, Ranks=28, HuntOn=30, HuntOff=31 }
        private const int Complete = 1023, SkipFlag = 1024, TipsDisabled = 2048, WalkTick = 1 << 20;
        // Bit 29 used to acknowledge the automatic briefing. Existing saves
        // must opt in at the outfitter just like a new diver.
        private const int HuntFlag = 1 << (int)Lesson.HuntOn;
        internal bool HuntHints => (Guide & HuntFlag) != 0 && RelicHunt != null;
        internal int Guide => data.guide;
        internal bool ShowRanks => (Guide & SkipFlag)==0 && TipsEnabled && Unseen(Lesson.Ranks);
        internal bool Learning => (Guide & SkipFlag) == 0 && (Guide & Complete) != Complete;
        // Old saves could tick both opening bits while tied to the pier. Keep
        // genuine dive progress and remember a completed stop across rejoining.
        private const int SiteReached=1<<12;
        internal bool NeedsDiveSite => GuideReady && Learning && (Guide&SiteReached)==0 &&
            (Unseen(Lesson.Anchor) || Unseen(Lesson.Rope) && Unseen(Lesson.Swim) && Unseen(Lesson.Fish)) &&
            Boat && Boat.Manual && Boat.FirstDiveSite.HasValue && !AtHarbor;
        internal bool TipsEnabled => (Guide & TipsDisabled) == 0;
        internal int QuarterMetres => (Guide >> 20) & 15;
        // Bits 24–27 persist the next passage independently of skip and walk progress.
        private const int PassageMask = 15 << 24;
        internal static int PassageFor(int tier) => tier<=1 ? 0 : tier==2 ? 1 : tier==3 ? 3 : tier+1;
        // A saved automatic passage is not an order for the helmsman.
        // Leave its bits untouched for crews that resume automatic travel.
        internal int Destination => Boat && Boat.Manual ? 0 :
            (Guide & PassageMask)==PassageMask ? Mathf.Max(15,PassageFor(Suit.tier)) : (Guide >> 24) & 15;
        internal bool OnDeck => motor && motor.OnDeck && !motor.VisitingDeck;
        // A four-second drop at the 11 m/s cap carries the hull another 8.8 m.
        // Leave room for the player to react before starting the winch.
        internal const int DropLead = 16;
        internal bool TryPassage(out Vector3 site, out int distance)
        {
            site = default;
            distance = 0;
            var ocean = Ocean.OceanRenderer.Active;
            if (!ocean || !ocean.HasFloor || !Boat || Destination == 0) return false;
            var p = Boat.transform.position;
            float z = Ocean.Seafloor.ShelfCenter(ocean.FloorSeed, Destination, p.x);
            site = new Vector3(p.x, ocean.Settings.waterLevel, z);
            distance = Mathf.Max(0, Mathf.CeilToInt(z - p.z));
            return true;
        }

        internal int DistanceToShelf => TryPassage(out _, out int distance) ? distance : 0;

        private void ChartPassage(int tier)
        {
            // Eclipse covers both the gardens and the graveyard. Later suits
            // each open the next biome, and Breakwater invites a deeper pass.
            int shelf = Mathf.Min(15,PassageFor(tier));
            ReceiveGuide((Guide & ~(PassageMask | HuntFlag)) | (shelf << 24));
        }
        internal bool AtHarbor;
        internal bool GuideReady, CelebrateDive, PredatorNearby;
        private float walked;

        internal Lesson NextLesson
        {
            get
            {
                for (int i = 0; i < 10; i++) if ((Guide & (1 << i)) == 0) return (Lesson)i;
                return Lesson.Skip;
            }
        }

        internal void ReceiveGuide(int value)
        {
            bool active = GuideReady && Learning;
            data.guide = value;
            GuideReady = true;
            if (active && (value & Complete) == Complete) CelebrateDive = true;
            if (Learning || (value & SkipFlag) != 0) CelebrateDive = false;
        }

        private void ChangeGuide(int value)
        {
            if (value == Guide) return;
            ReceiveGuide(value);
            if (!Learning && data.reefRun == ReefRun.None)
            {
                data.reefRun = ReefRun.Open;
                ResetReefPack();
            }
            Save();
        }

        internal void LessonDone(Lesson lesson)
        {
            if (NeedsDiveSite && (int)lesson <= (int)Lesson.Journal) return;
            if (OnlineCargo == null && !motor.RemoteAvatar && Learning)
                ChangeGuide(Guide | (1 << (int)lesson));
        }

        internal void WalkDeck(float metres)
        {
            if (OnlineCargo != null || !Learning || (Guide & 1) != 0 || motor.RemoteAvatar || NeedsDiveSite) return;
            walked += Mathf.Max(0,metres);
            int ticks = Mathf.Min(12-QuarterMetres, Mathf.FloorToInt(walked*4));
            if (ticks <= 0) return;
            walked -= ticks*.25f;
            ChangeGuide((Guide + ticks*WalkTick) | (QuarterMetres+ticks == 12 ? 1 : 0));
        }

        // Sample the accepted deck state too. A jump or a dropped climb frame
        // can put the diver on deck without delivering the end of a rail climb.
        internal void CheckBoarding()
        {
            if (Learning && Unseen(Lesson.Board) && !Unseen(Lesson.Swim) &&
                motor.OnDeck && !motor.Carried && (!health || !health.IsDead))
                LessonDone(Lesson.Board);
        }

        private void TrackDive()
        {
            if (AtHarbor || OnlineCargo != null || motor.RemoteAvatar || !Boat) return;
            TrackReefRun();
            if (Boat.AtRest && TryPassage(out _, out int distance) && distance <= DropLead)
                ChangeGuide(Guide & ~PassageMask);
            if (!Learning) return;
            if (NeedsDiveSite)
            {
                if (Boat.Berthing || !Boat.InDiveZone || !OnDeck || health && health.IsDead) return;
                // Reuse the two original lesson bits so existing saves keep
                // their rope, catch and journal progress across this change.
                bool stopped=Boat.FirstDiveMoored && Boat.AtRest && Boat.WinchDirection==0;
                ChangeGuide(Guide | (1<<(int)Lesson.Walk) | (stopped ? SiteReached | (1<<(int)Lesson.Anchor) : 0));
                if (!stopped) return;
            }
            if (Boat.AtRest) LessonDone(Lesson.Anchor);
            if (Near(Station.Anchor) || !Unseen(Lesson.Anchor)) LessonDone(Lesson.Walk);
            if (health && health.IsDead) return;
            CheckBoarding();
            if (motor.Hooked && !motor.ChamberLine) LessonDone(Lesson.Rope);
            if (motor.IsSwimming)
            {
                // Jumping straight in demonstrates movement too. Never send a swimmer back to walk.
                LessonDone(Lesson.Walk);
                LessonDone(Lesson.Swim);
            }
            if (vitals.HeadUnderwater && (vitals.DepthMeters >= 5 || !Unseen(Lesson.Fish))) LessonDone(Lesson.Depth);
        }

        internal bool Unseen(Lesson tip) => (Guide & (1 << (int)tip)) == 0;

        // Guests only report menu actions. Physical objectives come from host simulation.
        internal void GuideRequest(Lesson action)
        {
            if (OnlineCargo != null) { OnlineCargo("guide",(int)action); return; }
            switch (action)
            {
                case Lesson.HuntOn:
                    if (NeedsRelics) ChangeGuide(Guide | HuntFlag);
                    break;
                case Lesson.HuntOff:
                    ChangeGuide(Guide & ~HuntFlag);
                    break;
                case Lesson.Ranks:
                    if (ShowRanks && Near(Station.Gear)) ChangeGuide(Guide | (1 << (int)action));
                    break;
                case Lesson.Gear: if (Near(Station.Gear)) LessonDone(action); break;
                case Lesson.Journal: LessonDone(action); break;
                case Lesson.Skip: ChangeGuide(Guide | SkipFlag); break;
                case Lesson.Restart: walked = 0; ChangeGuide(Guide & (TipsDisabled | PassageMask | HuntFlag)); break;
                case Lesson.TipsOn: ChangeGuide(Guide & ~TipsDisabled); break;
                case Lesson.TipsOff: ChangeGuide(Guide | TipsDisabled); break;
                default:
                    if (!Learning && TipsEnabled && (int)action >= 14 && (int)action <= 19)
                        ChangeGuide(Guide | (1 << (int)action));
                    break;
            }
        }
    }
}

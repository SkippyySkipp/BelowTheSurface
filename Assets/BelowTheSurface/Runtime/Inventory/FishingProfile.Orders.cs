using UnityEngine;

namespace BelowTheSurface.Inventory
{
    public sealed partial class FishingProfile
    {
        // Only the owner simulation draws. The expedition snapshot carries both
        // permutations and cursors, so reconnects never roll a different assignment.
        readonly System.Random orderRandom = new(System.Guid.NewGuid().GetHashCode());

        internal static int[] ShuffleOrders(System.Random rng, int count, int[] previous, int keep = -1)
        {
            int[] deck = new int[count];
            for (int i = 0; i < count; i++) deck[i] = i;
            // Regular IDs alternate fishing (even) and fieldwork (odd).
            // Choose a first card that also changes the opening of the last round.
            int stride = count == 8 ? 2 : 1;
            int last = previous == null ? -1 : previous[count-1];
            int first = keep;
            if (first < 0)
            {
                int options = 0;
                foreach (int id in deck)
                {
                    if (previous != null && (id == previous[0] || id % stride == last % stride && stride > 1 || id == last)) continue;
                    if (rng.Next(++options) == 0) first = id;
                }
            }
            if (stride == 2 && first % 2 == 1)
                for (int i = 0; i < count; i++) deck[i] ^= 1;
            int pos = System.Array.IndexOf(deck, first);
            (deck[0], deck[pos]) = (deck[pos], deck[0]);
            for (int i = 1; i < count; i++)
            {
                int j = i + stride * rng.Next(1 + (count - 1 - i) / stride);
                (deck[i], deck[j]) = (deck[j], deck[i]);
            }
            return deck;
        }

        static bool ValidDeck(int[] deck, int index, int size)
        {
            if (deck == null || deck.Length != size || (uint)index >= size) return false;
            int seen = 0;
            foreach (int id in deck)
            {
                if ((uint)id >= size || (seen & (1 << id)) != 0) return false;
                seen |= 1 << id;
            }
            return true;
        }

        void PrepareOrders(bool existing)
        {
            ref var e = ref data.expedition;
            if (!ValidDeck(e.regularDeck,e.regularIndex,8))
            {
                int keep = existing && !Learning ? Mathf.Max(0,e.voyages) % 8 : -1;
                e.regularDeck = ShuffleOrders(orderRandom,8,null,keep);
                e.regularIndex = 0;
            }
            if (!ValidDeck(e.weatherDeck,e.weatherIndex,3))
            {
                int keep = existing && e.voyages > 0 ? Mathf.Clamp(e.weatherOrder,0,2) : -1;
                e.weatherDeck = ShuffleOrders(orderRandom,3,null,keep);
                e.weatherIndex = 0;
            }
            e.weatherOrder = e.weatherDeck[e.weatherIndex];
        }

        void NextOrder(bool weather)
        {
            ref var e = ref data.expedition;
            ref int index = ref (weather ? ref e.weatherIndex : ref e.regularIndex);
            ref int[] deck = ref (weather ? ref e.weatherDeck : ref e.regularDeck);
            if (++index >= deck.Length)
            {
                deck = ShuffleOrders(orderRandom,deck.Length,deck);
                index = 0;
            }
            if (weather) e.weatherOrder = deck[index];
        }

        internal int RunBand { get; private set; }
        internal bool RunReady => Run is ReefRun.Pair or ReefRun.Broad;
        internal bool FieldOrder => (Contract & 1) != 0;
        internal int TargetDepth => RunBand switch { 1=>12, 2=>25, 3=>50, 4=>95, 5=>160, 6=>240, _=>3 };
        int MinimumCatchDepth => Contract == 2 ? Mathf.Max(5,TargetDepth) : RunBand == 0 ? 0 : TargetDepth;
        string CatchDepthHint => MinimumCatchDepth == 0 ? "" : $" at {MinimumCatchDepth} m or deeper";
        internal bool LookingForBigFish => ShowOrders && Contract == 4 && !RunReady;
        internal bool CountsAsBig(float length, float depth) =>
            Mathf.RoundToInt(length * 100f) >= 45 + RunBand * 3 && (RunBand == 0 || depth >= TargetDepth);
        internal int RunCash => PairBonus
            + (FieldOrder ? 10 : 0) + RunBand * (20 + 5 * RunBand);
        internal int RunMarks => 2 + RunBand;
        float checkShelfAt, heldSeconds, depthMissSeconds;
        Vector3 fieldOrigin;
        bool haveOrigin, mustSurface, remoteStep;

        // The guest sees the same step the host is validating, including when
        // swimming far enough for another ping changes no progress counter.
        internal bool NextStep => OnlineCargo != null ? remoteStep : RunReady ? resumeDive : Contract switch
        {
            1 => haveOrigin,
            5 when RunBand == 0 => mustSurface,
            5 => haveOrigin && (transform.position-fieldOrigin).sqrMagnitude < 64,
            _ => false
        };

        // Sample only on the home deck. Neither a new depth reading nor a
        // teammate moving the boat changes the price of a dive in progress.
        internal static int BandFor(float bottom, float suit)
        {
            float reach = Mathf.Min(bottom - 3, suit - 2);
            return reach >= 240 ? 6 : reach >= 160 ? 5 : reach >= 95 ? 4 :
                reach >= 50 ? 3 : reach >= 25 ? 2 : reach >= 12 ? 1 : 0;
        }

        void ResetFieldWork()
        {
            haveOrigin = mustSurface = false;
            heldSeconds = checkShelfAt = depthMissSeconds = 0;
            RunBand = 0;
        }

        void ChooseShelf()
        {
            if (!OnDeck || !Boat || !Catalog || RunCount != 0 || Time.time < checkShelfAt) return;
            checkShelfAt = Time.time + .75f;
            float floor = Ocean.Seafloor.Height(Boat.transform.position);
            if (!float.IsFinite(floor)) return;
            int band = BandFor(SeaLevel - floor, Mathf.Min(Suit.safeDepth,DepthLimit));
            if (RunBand == band) return;
            RunBand = band;
            haveOrigin = mustSurface = false;
            heldSeconds = depthMissSeconds = 0;
            UpdateReefPack();
        }

        bool FieldDiver => OnlineCargo == null && !Learning && data.reefRun == ReefRun.Open &&
            motor && motor.IsSwimming && !motor.RemoteAvatar && !motor.Carried && !motor.Pulling &&
            !motor.Struggling && !health.IsDead && vitals.HeadUnderwater && !InCabin && !OverLimit;

        void FieldProgress(int progress)
        {
            int previous=RunCount;
            RunCount = Mathf.Clamp(progress,0,RunGoal);
            Run = RunCount == RunGoal ? ReefRun.Pair : RunCount > 0 ? ReefRun.One : ReefRun.Open;
            if(saveKey==null || RunCount==previous)return;
            data.dive=RunCount>0?Progress():default;
            orderDirty=true;
            if(RunReady || RunCount==0 || Time.unscaledTime>=nextOrderSave)FlushOrder();
        }

        // The instruments show rounded pressure depth, not head depth, which
        // differs by the breathing-point offset and wave height.
        internal static bool DisplayedDepthInRange(float depth,int target) =>
            float.IsFinite(depth) && Mathf.RoundToInt(depth)>=target && Mathf.RoundToInt(depth)<=target+2;
        bool HoldingDepth(float depth)=>Contract==3 ? DisplayedDepthInRange(PressureDepth,TargetDepth) :
            depth>=TargetDepth && motor.MovementAmount<.08f && motor.Velocity.sqrMagnitude<.32f;

        // Called only by the successful harvest / survey paths, never by a prompt.
        void FieldFind(int order, float depth)
        {
            if (Contract == order && !RunReady && FieldDiver && depth >= TargetDepth)
                FieldProgress(RunGoal);
        }

        internal void FieldPing()
        {
            if (Contract != 5 || RunBand == 0 || RunReady || !FieldDiver || vitals.DepthMeters < TargetDepth) return;
            if (NextStep) return;
            fieldOrigin = transform.position;
            haveOrigin = true;
            FieldProgress(RunCount+1);
        }

        void TrackFieldWork(float seconds)
        {
            if (RunReady) return;
            ChooseShelf();
            if (!FieldOrder) return;
            bool diving = FieldDiver;
            float depth = vitals.DepthMeters;
            bool deep = diving && depth >= TargetDepth;
            switch (Contract)
            {
                case 1:
                    if (!deep) { haveOrigin = false; return; }
                    if (!haveOrigin) { fieldOrigin = transform.position; haveOrigin = true; }
                    Vector3 delta = transform.position - fieldOrigin;
                    delta.y = 0;
                    FieldProgress(Mathf.Max(RunCount,priorSwim+Mathf.FloorToInt(delta.magnitude)));
                    break;
                case 3:
                case 7:
                    bool valid = diving && HoldingDepth(depth);
                    float elapsed = Mathf.Min(.25f,seconds);
                    if(valid)
                    {
                        depthMissSeconds = 0;
                        heldSeconds += elapsed;
                    }
                    // A short excursion just outside the displayed band pauses
                    // rather than erases a hold. No credit accrues outside it.
                    else if(Contract==3 && diving && PressureDepth>=TargetDepth-1 && PressureDepth<=TargetDepth+3 &&
                        (depthMissSeconds+=elapsed)<=.35f) { }
                    else heldSeconds = depthMissSeconds = 0;
                    FieldProgress(Mathf.FloorToInt(heldSeconds));
                    break;
                case 5:
                    if (RunBand != 0) return;
                    if (!vitals.HeadUnderwater && !InCabin && !motor.Carried) mustSurface = false;
                    if (!deep || mustSurface) return;
                    mustSurface = true;
                    FieldProgress(RunCount+1);
                    break;
            }
        }
    }
}

using UnityEngine;

namespace BelowTheSurface.Inventory
{
    public sealed partial class FishingProfile
    {
        // Ten independent milestones, preferences, one-time tips and twelve quarter-metre ticks.
        // One integer travels only to the owning peer, outside inventory revisions.
        internal enum Lesson { Walk, Anchor, Rope, Swim, Depth, Fish, Board, Sell, Gear, Journal,
            Skip, Restart, TipsOff, TipsOn, Storm, Predator, Pressure, Vacuum, Ship, Habitat, Ranks=28 }
        private const int Complete = 1023, SkipFlag = 1024, TipsDisabled = 2048, WalkTick = 1 << 20;
        internal int Guide => data.guide;
        internal bool ShowRanks => (Guide & SkipFlag)==0 && TipsEnabled && Unseen(Lesson.Ranks);
        internal bool Learning => (Guide & SkipFlag) == 0 && (Guide & Complete) != Complete;
        internal bool TipsEnabled => (Guide & TipsDisabled) == 0;
        internal int QuarterMetres => (Guide >> 20) & 15;
        // Bits 24–27 persist the next passage independently of skip and walk progress.
        private const int PassageMask = 15 << 24;
        internal static int PassageFor(int tier) => tier<=1 ? 0 : tier==2 ? 1 : tier==3 ? 3 : tier+1;
        internal int Destination => (Guide & PassageMask)==PassageMask ? Mathf.Max(15,PassageFor(Suit.tier)) : (Guide >> 24) & 15;
        internal bool OnDeck => motor && motor.OnDeck;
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
            ReceiveGuide((Guide & ~PassageMask) | (shelf << 24));
        }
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
            Save();
        }

        internal void LessonDone(Lesson lesson)
        {
            if (OnlineCargo == null && !motor.RemoteAvatar && Learning)
                ChangeGuide(Guide | (1 << (int)lesson));
        }

        internal void WalkDeck(float metres)
        {
            if (OnlineCargo != null || !Learning || (Guide & 1) != 0 || motor.RemoteAvatar) return;
            walked += Mathf.Max(0,metres);
            int ticks = Mathf.Min(12-QuarterMetres, Mathf.FloorToInt(walked*4));
            if (ticks <= 0) return;
            walked -= ticks*.25f;
            ChangeGuide((Guide + ticks*WalkTick) | (QuarterMetres+ticks == 12 ? 1 : 0));
        }

        private void TrackDive()
        {
            if (OnlineCargo != null || motor.RemoteAvatar || !Boat) return;
            if (Boat.AnchorDown >= 1 && TryPassage(out _, out int distance) && distance <= DropLead)
                ChangeGuide(Guide & ~PassageMask);
            if (!Learning) return;
            if (Boat.AnchorDown >= 1) LessonDone(Lesson.Anchor);
            if (health && health.IsDead) return;
            if (motor.Hooked && !motor.ChamberLine) LessonDone(Lesson.Rope);
            if (motor.IsSwimming) LessonDone(Lesson.Swim);
            if (vitals.HeadUnderwater && vitals.DepthMeters >= 5) LessonDone(Lesson.Depth);
        }

        internal bool Unseen(Lesson tip) => (Guide & (1 << (int)tip)) == 0;

        // Guests only report menu actions. Physical objectives come from host simulation.
        internal void GuideRequest(Lesson action)
        {
            if (OnlineCargo != null) { OnlineCargo("guide",(int)action); return; }
            switch (action)
            {
                case Lesson.Ranks:
                    if (ShowRanks && Near(Station.Gear)) ChangeGuide(Guide | (1 << (int)action));
                    break;
                case Lesson.Gear: if (Near(Station.Gear)) LessonDone(action); break;
                case Lesson.Journal: LessonDone(action); break;
                case Lesson.Skip: ChangeGuide(Guide | SkipFlag); break;
                case Lesson.Restart: walked = 0; ChangeGuide(Guide & (TipsDisabled | PassageMask)); break;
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

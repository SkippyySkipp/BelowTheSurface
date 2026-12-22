using UnityEngine;

namespace BelowTheSurface.Inventory
{
    public sealed partial class FishingProfile
    {
        // Ten independent milestones, preferences, one-time tips and twelve quarter-metre ticks.
        // One integer travels only to the owning peer, outside inventory revisions.
        internal enum Lesson { Walk, Anchor, Rope, Swim, Depth, Fish, Board, Sell, Gear, Journal,
            Skip, Restart, TipsOff, TipsOn, Storm, Predator, Pressure, Vacuum, Ship, Habitat }
        private const int Complete = 1023, SkipFlag = 1024, TipsDisabled = 2048, WalkTick = 1 << 20;
        internal int Guide => data.guide;
        internal bool Learning => (Guide & SkipFlag) == 0 && (Guide & Complete) != Complete;
        internal bool TipsEnabled => (Guide & TipsDisabled) == 0;
        internal int QuarterMetres => Guide >> 20;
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
            if (OnlineCargo != null || motor.RemoteAvatar || !Learning || !Boat) return;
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
                case Lesson.Gear: if (Near(Station.Gear)) LessonDone(action); break;
                case Lesson.Journal: LessonDone(action); break;
                case Lesson.Skip: ChangeGuide(Guide | SkipFlag); break;
                case Lesson.Restart: walked = 0; ChangeGuide(Guide & TipsDisabled); break;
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

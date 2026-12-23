using UnityEngine;

namespace BelowTheSurface.Inventory
{
    public sealed partial class FishingProfile
    {
        [Header("Deep water")]
        [SerializeField,Range(0,.55f)] float maximumCatchDrag=.38f;
        [SerializeField,Min(1)] float panicSeconds=36;
        internal float AmbientLight=1;
        internal float Panic { get; private set; }
        internal float CatchDrag { get; private set; }
        internal int Tainted { get; private set; }
        internal float empUntil, nextPing;
        internal bool Jammed => Time.time<empUntil;
        internal float PingRange => Expedition.sonar==0 ? 13 : Mathf.Clamp(16+Stat(Gear.Sonar)*.3f,17,32);
        internal bool CanSound => vitals && vitals.HeadUnderwater && vitals.DepthMeters>=12 && GuideReady && !Learning;
        internal float BeamPower => !OverLimit || PlayerPrefs.GetInt("BTS.Steady")!=0 ? 1 : Mathf.Lerp(.12f,1,
            Mathf.SmoothStep(0,1,Mathf.PerlinNoise(Time.time*19,7)*2- .56f));
        internal void Disrupt(float seconds)
        {
            empUntil=Time.time+seconds;
            UpdateLightDetection();
        }

        // Only the diver's actual pack counts. Moving a stack to a hold, dropping
        // one specimen, recovery and network corrections all take this path.
        void WeighPack()
        {
            float mass=0;
            Tainted=0;
            foreach(var slot in inventory.Slots)
            {
                if(slot.IsEmpty || !slot.Item.IsFish) continue;
                for(int i=0;i<slot.Catches.Count;i++)
                {
                    var specimen=slot.Catches[i];
                    if(specimen.corrupted) Tainted++;
                    if(specimen.Heavy(slot.Item))
                        mass+=Mathf.Clamp(specimen.length*.09f,.045f,.13f)+(specimen.corrupted?.095f:.04f);
                }
            }
            CatchDrag=Mathf.Min(maximumCatchDrag,mass);
        }

        internal void Nerves(bool wet,bool dark,bool hunting,float dt)
        {
            if(!wet || GodMode || health.IsDead) { Panic=0; return; }
            float depth=vitals.DepthMeters;
            bool light=depth<13;
            float stress=(dark ? 1 : 0)+Mathf.Min(Tainted,2)*.73f+(hunting ? .75f : 0)+(OverLimit?2:0);
            float rate=light ? -.23f : stress>0 ? stress/panicSeconds : -.055f;
            if(motor.Velocity.y>.5f && !OverLimit) rate=Mathf.Min(-.042f,rate);
            Panic=Mathf.Clamp01(Panic+rate*dt);
        }
    }
}

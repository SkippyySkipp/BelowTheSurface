using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    internal readonly struct PelagicClimate
    {
        internal readonly float winter, autumn, spring, mist, moon;
        internal readonly int season;
        internal bool Red => moon>.28f;
        internal Vector4 Atmosphere=>new(winter,autumn,mist,moon);
        static float Ease(float x)=>SmoothStep(0,1,x);
        internal static uint Hash(int seed,int index)
        {
            uint n=unchecked((uint)(seed^index*73856093));
            n=unchecked((n^(n>>16))*0x7feb352du);
            n=unchecked((n^(n>>15))*0x846ca68bu);
            return n^(n>>16);
        }
        static float Weight(int s,int current,float phase)
        {
            float blend=Ease(phase*9);
            return current==s?blend:current==((s+1)&3)?1-blend:0;
        }
        internal PelagicClimate(int seed,float seconds,float days,float duration,byte overrides=0)
        {
            // Start within summer, after spring's fade. Vary the date by seed
            // while leaving at least half a summer and a full autumn before snow.
            float firstSummer=1.125f+(Hash(seed,173)&255)*(.375f/255f);
            float cycle=firstSummer+Max(0,seconds)/Max(60,duration);
            season=FloorToInt(cycle)&3;
            float u=Repeat(cycle,1);
            spring=Weight(0,season,u);
            autumn=Weight(2,season,u);
            winter=Weight(3,season,u);
            // Half-day offset keeps the same moon through midnight. Every block
            // of three nights contains one lunar event at a seed-dependent offset.
            int night=FloorToInt(days-.5f);
            int block=FloorToInt(night/3f);
            uint roll=Hash(seed^8197,block);
            float dark=Ease(InverseLerp(.25f,.14f,Abs(Repeat(days+.5f,1)-.5f)));
            moon=night-3*block==roll%3?dark:0;
            // Manual season, fog and moon are independent. Zero restores each natural cycle.
            int selected=overrides&7;
            if(selected>0)
            {
                season=selected-1;
                spring=season==0?1:0;
                autumn=season==2?1:0;
                winter=season==3?1:0;
            }
            if((overrides&96)!=0)moon=(overrides&32)!=0?1:0;
            int window=FloorToInt(seconds/156);
            uint bank=Hash(seed+479,window);
            float t=Repeat(seconds,156);
            float ordinary=bank%100<37?Ease(t/22)*Ease((92+(bank>>8)%56-t)/28):0;
            // Use voyage time so a late joiner sees the host's existing weather.
            // Leave the opening five minutes clear, then ease in any active bank.
            mist=Ease(InverseLerp(300,322,seconds))*Lerp(ordinary,(roll&128)==0?0:1,moon);
            if((overrides&24)!=0)mist=(overrides&8)!=0?1:0;
        }
    }

    public sealed partial class OceanRenderer
    {
        [Header("Season length (solar seconds)")]
        // Drift against the solar day so each season gets both daylight and darkness.
        [SerializeField, Min(60)] float seasonLength=810;
        internal float solarPeriod=1200, solarStart=9;
        internal byte ClimateOverrides;
        internal PelagicClimate Climate=>HasFloor?new PelagicClimate(FloorSeed,SolarSeconds,
            solarStart/24+SolarSeconds/solarPeriod,seasonLength,ClimateOverrides):default;
        internal static bool Snowing => Active && Active.Climate.winter > .01f;
        internal static bool BloodMoon=>Active && Active.Climate.Red;
        static readonly int SkyWeather=Shader.PropertyToID("_PelagicWeather");
        static readonly int Spring=Shader.PropertyToID("_SpringFlush");
        [SerializeField, Range(5,45)] float iceRefreezeSeconds=32;
        IceWake iceWake;
        void PublishClimate()
        {
            var weather=Climate;
            Shader.SetGlobalVector(SkyWeather,weather.Atmosphere);
            Shader.SetGlobalFloat(Spring,weather.spring);
            if(weather.winter<=0)
            {
                iceWake?.Dispose();
                iceWake=null;
                return;
            }
            iceWake??=new IceWake();
            float now=WaveTime;
            void Track(int i,Boats.BoatPrefab b)
            {
                if(!b || !b.isActiveAndEnabled)
                {
                    iceWake.Track(i,null,Vector4.zero,now);
                    return;
                }
                var p=b.transform.position;
                var scale=b.transform.lossyScale;
                float beam=(b.HasWorkDeck?b.HalfBeam:1.26f)*scale.x;
                float stern=(b.HasWorkDeck?b.SternLength:2.62f)*scale.z;
                float bow=(b.HasWorkDeck?b.BowLength:3.1f)*scale.z;
                iceWake.Track(i,b,new Vector4(p.x,beam,p.z-stern,p.z+bow),now);
            }
            Track(0,Vessel);Track(1,OtherVessel);Track(2,ThirdVessel);
            Track(3,FourthVessel);Track(4,FifthVessel);Track(5,SixthVessel);
        }
    }
}

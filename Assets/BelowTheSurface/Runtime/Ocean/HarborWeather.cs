using UnityEngine;

namespace BelowTheSurface.Ocean
{
    public sealed partial class OceanRenderer
    {
        internal readonly struct WeatherReport
        {
            internal readonly float untilFront,untilClear,pressure;
            internal readonly bool incoming,underWay;
            internal readonly string title;
            internal static string Clock(float duration)
            {
                int s=Mathf.Max(0,Mathf.CeilToInt(duration));
                return $"{s/60}:{s%60:00}";
            }
            internal WeatherReport(float remaining,float duration,string current)
            {
                underWay=remaining<=0;
                incoming=remaining is >0 and <=30;
                untilFront=Mathf.Max(0,remaining);
                untilClear=Mathf.Max(0,remaining+duration);
                title=underWay?current:"Calm";
                // Relative indication. The dial falls ahead of the first waves and
                // recovers during the final ramp instead of jumping at the boundary.
                pressure=underWay?1-Mathf.SmoothStep(0,1,untilClear/Mathf.Min(15,duration*.3f)):
                    Mathf.SmoothStep(0,1,remaining/120);
            }
            internal string Next=>underWay?"Clearing in "+Clock(untilClear):"Front due in "+Clock(untilFront);
        }
        internal WeatherReport Report=>new(GaleCountdown,galeSeconds,StormTitle);
        internal string MidnightOutlook()
        {
            if(SolarFrozen)return "Solar clock paused. No new time estimate.";
            float day=MidnightShoal.Day(this);
            if(MidnightShoal.Window(day))return "Midnight window open. Watch the wake in calm water.";
            float seconds=(Mathf.Ceil(day)-day)*solarPeriod;
            float at=Mathf.Repeat(WaveTime+seconds-WeatherStart,calmSeconds+galeSeconds);
            return "Midnight in "+WeatherReport.Clock(seconds)+(at>=calmSeconds?
                "   ·   Rough water may hide the school.":"   ·   A calm crossing may draw lantern fish.");
        }
    }
}

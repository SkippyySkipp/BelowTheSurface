using UnityEngine;
using BelowTheSurface.Inventory;

namespace BelowTheSurface.Ocean
{
    // Special passages share the regional event slot, deterministic clock and fish reserve.
    internal static class Passages
    {
        internal const string Bloom="rust",Spiral="eddy",Eclipse="corona";
        internal const float Notice=9;
        internal static bool Warned(string id)=>id is Bloom or Spiral or Eclipse;
        internal static bool Swimming(OceanEvent e,float now)=>e.Active(now) && (!Warned(e.id) || now-e.start>=Notice);
        internal static float Strength(OceanEvent e,float now)
        {
            if(!Swimming(e,now))return 0;
            float life=now-e.start;
            return Mathf.SmoothStep(0,1,(life-Notice)/5)*Mathf.SmoothStep(0,1,(e.seconds-life)/7);
        }

        internal static Vector3 Swirl(Vector3 center,Vector3 point,float radius,float strength)
        {
            if(strength<=0 || radius<=0)return default;
            Vector3 inward=center-point;
            float y=Mathf.Abs(inward.y);
            inward.y=0;
            float r=inward.magnitude;
            if(r<.04f || r>=radius || y>8)return default;
            float skin=Mathf.SmoothStep(0,1,(radius-r)*.28f)*Mathf.SmoothStep(0,1,r*.59f);
            float depth=1-Mathf.SmoothStep(0,1,(y-2)/6);
            var normal=inward/r;
            return (Vector3.Cross(Vector3.up,normal)*1.14f+normal*.39f)*(skin*depth*Mathf.Clamp01(strength));
        }
        internal static Vector3 Stream(OceanEvent e,OceanEvents.Definition def,float time,Vector3 point)
        {
            if(def==null || !e.Active(time))return default;
            return e.id==Spiral?Swirl(e.center,point,def.radius,Strength(e,time)):e.DiverCurrent(point,def);
        }
        internal static string Turn(Vector3 towards,Vector3 forward)
        {
            float bearing=Vector3.SignedAngle(Vector3.ProjectOnPlane(forward,Vector3.up),
                -Vector3.ProjectOnPlane(towards,Vector3.up),Vector3.up);
            return Mathf.Abs(bearing)<27?"swim straight":Mathf.Abs(bearing)>148?"turn around":bearing<0?"swim left":"swim right";
        }
        internal static bool Stamp(ref FishCatch catchData,OceanEvent e,OceanEvents.Definition def,float time,Vector3 where,int shoal)
        {
            if(def==null || def.id!=e.id || !Swimming(e,time) || shoal<=0 || shoal>def.fish ||
                catchData.passage!=0 || e.id==Spiral)return false;
            if(Warned(e.id) && (where-e.center).sqrMagnitude>def.radius*def.radius)return false;
            if(e.id==Eclipse && !catchData.bloodMoon)return false;
            catchData.passage=(byte)(e.id==Bloom?2:e.id==Eclipse && shoal==1?3:1);
            catchData.fishingSeason=(byte)(1+Mathf.Clamp(e.season,0,3));
            catchData.price=(int)System.Math.Min(int.MaxValue,System.Math.Round((double)catchData.price*def.reward));
            return true;
        }

        internal static string Name(int season)=>season switch {0=>"Spring",1=>"Summer",2=>"Autumn",_=>"Winter"};
        internal static string Route(int season)=>season switch
        {
            0=>"Petal fan   ·   Schools split into two streams.",
            1=>"Sunburst   ·   Look for a wide feeding circle.",
            2=>"Copper leaf   ·   Follow the slanting shoals.",
            _=>"Frost star   ·   Fish bunch in the lee."
        };
        internal static Vector3 Trail(int season,float t,float a,float width)
        {
            float x=Mathf.Cos(t)*width*.53f+Mathf.Cos(a)*2.5f;
            float z=Mathf.Sin(t)*width+Mathf.Sin(a)*2;
            float y=Mathf.Sin(a+t*2)*1.12f+Mathf.Sin(t*.75f);
            return season switch
            {
                0=>new Vector3(x*.57f+(Mathf.Sin(a)>0?2.39f:-2.39f),y,z*.74f),
                1=>new Vector3(x*1.19f,y,z),
                2=>new Vector3(.48f*x+.37f*z,y-.078f*z,.8f*z),
                _=>new Vector3(.56f*x,.63f*y,.61f*z)
            };
        }
    }

    public sealed partial class OceanRenderer
    {
        internal OceanEvent eddy;
        internal float eddySize;
        internal float HullFactor(Vector3 p,Vector3 bow,float now)
        {
            if(eddy.id!=Passages.Spiral || !eddy.Active(now))return 1;
            // Work boats have fixed travel lanes. Project onto the lane, never push a hull sideways.
            float opposition=Vector3.Dot(Passages.Swirl(eddy.center,p,eddySize,Passages.Strength(eddy,now)),bow);
            return 1+Mathf.Clamp(opposition*.21f,-.24f,0);
        }
        internal string NextSeason()
        {
            var sky=Climate;
            if(SolarFrozen || (ClimateOverrides&7)!=0)return "Season clock held";
            return Passages.Name((sky.season+1)%4)+" in "+WeatherReport.Clock(sky.remaining);
        }
        internal string MoonWatch()
        {
            if(Climate.moon>.28f)return "Blood Moon   ·   Look for a pale crown in calm water.";
            if(SolarFrozen)return "Moon watch paused.";
            float day=MidnightShoal.Day(this);
            float at=Mathf.Max(0,Mathf.Ceil(day)-day)*solarPeriod;
            var sky=new PelagicClimate(FloorSeed,SolarSeconds+at,Mathf.Ceil(day),seasonLength,ClimateOverrides);
            return sky.Red?"Red light possible near midnight. Watch the surface.":"No red light expected at midnight.";
        }
    }
}

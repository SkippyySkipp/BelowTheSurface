using BelowTheSurface.Ocean;
using BelowTheSurface.Boats;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        float nextPlate;
        // Use the same buffered clock as remote boats before the first weather
        // update. A new connection may be hours into a winter voyage already.
        internal static void ApplyVoyageClock(OceanRenderer sea,CoopState state,float buffered,bool first)
        {
            if(!sea || state==null)return;
            if(first && float.IsFinite(buffered))sea.NetworkTimeOffset=buffered-Time.time;
            sea.Front=state.front;
            sea.ClimateOverrides=state.climate;
            sea.packIce=WinterLead.Valid(state.packIce)?state.packIce:default;
            sea.Breaches=state.breaches;
            if(float.IsFinite(state.weatherStart))sea.WeatherStart=state.weatherStart;
            sea.SolarFrozen=state.solarFrozen;
            if(float.IsFinite(state.solarOffset))sea.SolarOffset=state.solarOffset;
            sea.StormStrength=state.stormStrength>0 && float.IsFinite(state.stormStrength)?state.stormStrength:1;
            sea.FloorSeed=state.floorSeed;
            if(first)sea.CatchUpDeck();
        }
        static bool HullNear(BoatPrefab boat,Vector3 center)
        {
            if(!boat || !boat.isActiveAndEnabled)return false;
            float margin=WinterLead.Radius+9+(boat.HasWorkDeck?Mathf.Max(boat.BowLength,boat.SternLength):3.1f)*boat.transform.lossyScale.z;
            return Vector3.ProjectOnPlane(boat.transform.position-center,Vector3.up).sqrMagnitude<margin*margin;
        }
        bool CanFreeze(OceanRenderer sea,Vector3 center,bool initial)
        {
            if(HullNear(sea.Vessel,center) || HullNear(sea.OtherVessel,center) || HullNear(sea.ThirdVessel,center) ||
                HullNear(sea.FourthVessel,center) || HullNear(sea.FifthVessel,center) || HullNear(sea.SixthVessel,center) ||
                DivingBell.Intersects(center,27))return false;
            if(Wreck is { } site && ((site.origin-center).sqrMagnitude<42*42 ||
                site.gannet is {revision:>0} mine && mine.UnderTrack(center,21) ||
                site.morrow is {revision:>0} cutaway && cutaway.Within(center,21) ||
                site.reef is {revision:>0} r && r.UnderReef(center,21)))return false;
            if(tide.serial!=0 && (center-tide.center).sqrMagnitude<48*48 ||
                !string.IsNullOrEmpty(migration.id) && (center-migration.center).sqrMagnitude<62*62)return false;
            foreach(var craft in launches.Values)
                if(Vector3.ProjectOnPlane(craft.point-center,Vector3.up).sqrMagnitude<30*30)return false;
            foreach(var who in peers.Values)
            {
                var b=who.Harbor.card;
                var d=who.Diver;
                var m=d.Motor;
                if(b.planted && (center-b.coast).sqrMagnitude<75*75)return false;
                if(Vector3.ProjectOnPlane(m.View.position-center,Vector3.up).sqrMagnitude>22*22)continue;
                if(initial || d.Health.IsDead || d.Profile.Learning || m.Pulling || m.Hooked || m.InGuardianAttack ||
                    m.Struggling || m.Carried || m.Carrying || m.LifeVest || d.Vitals.OxygenNormalized<.25f)return false;
                // A reconnect or deck correction can put a head directly
                // inside the surface sheet. A normal ascent stops 26 cm below.
                var eye=m.View.position;
                if(WinterLead.Edge(sea.packIce,eye)<0 && WaterHeightSampler.TrySample(eye,out var surface) &&
                    eye.y>=surface.height-.08f)return false;
            }
            if(!initial)return true;
            for(int i=0;i<=16;i++)
            {
                var q=center+Quaternion.Euler(0,137.51f*i,0)*Vector3.forward*(i<16?14-i%3*4.5f:0);
                float floor=Seafloor.Height(q);
                if(!float.IsFinite(floor) || floor>center.y-9 || sea.ReefAt(q-Vector3.up*3,3,out _))return false;
            }
            return !Physics.CheckSphere(center,14,Player.BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore);
        }
        void SimulatePackIce()
        {
            var sea=OceanRenderer.Active;
            if(!sea)return;
            if(Race || !sea.HasFloor || sea.Climate.winter<.81f || sea.GaleCountdown<=8 || sea.Climate.moon>.22f)
            {
                sea.packIce=default;
                return;
            }
            float height=sea.Settings.waterLevel;
            if(sea.packIce.y>0)
            {
                if(CanFreeze(sea,new Vector3(sea.packIce.x,height,sea.packIce.z),false))return;
                sea.packIce=default;
                nextPlate=Time.time+42;
            }
            if(Time.time<nextPlate || tide.serial!=0 || !string.IsNullOrEmpty(migration.id))return;
            nextPlate=Time.time+8;
            foreach(var pair in peers)
            {
                var d=pair.Value.Diver;
                if(d.Profile.Learning || d.Profile.AtHarbor || d.Health.IsDead || d.Motor.Pulling || d.Motor.Struggling ||
                    !d.Motor.Aboard && !Diving(d))continue;
                for(int i=0;i<10;i++)
                {
                    Vector3 at=d.Motor.View.position;
                    at.y=height;
                    float yaw=d.Motor.View.eulerAngles.y+(i%2==0?1:-1)*(28+i*14);
                    at+=Quaternion.Euler(0,yaw,0)*Vector3.forward*(i<4?35:49);
                    if(at.z<53 || !CanFreeze(sea,at,true))continue;
                    sea.packIce=new Vector3(at.x,WinterLead.Radius,at.z);
                    Tell(pair.Key,"Winter lead   ·   Thick blue ice ahead. Three openings stay clear.",null);
                    return;
                }
            }
        }
    }
}

using BelowTheSurface.Ocean;
using BelowTheSurface.Boats;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        bool NaturalPassage(OceanEvents.Definition d,Diver lead)
        {
            if(!Passages.Warned(d.id))return true;
            if(Race || lead.Profile.Learning || lead.Profile.AtHarbor || lead.Health.IsDead ||
                lead.Motor.Hooked || lead.Motor.Pulling || lead.Motor.InGuardianAttack || lead.alarm!=0 ||
                lead.Motor.Struggling || OceanRenderer.Gale || OceanRenderer.Pocket(lead.Motor.View.position)>0)return false;
            var sea=OceanRenderer.Active;
            if(sea.Settings.waterLevel-lead.Motor.View.position.y>15 || sea.GaleCountdown<Passages.Notice+8)return false;
            // Leave enough calm red light for the warning and the entire
            // passage. A later admin change can still end an active visit.
            if(d.id==Passages.Eclipse)return sea.Climate.moon>.72f && sea.GaleCountdown>d.duration &&
                (sea.SolarFrozen || sea.ClimateAt(sea.SolarSeconds+d.duration).Red);
            return !OceanRenderer.BloodMoon && (d.id!=Passages.Spiral || sea.Climate.winter<.24f);
        }

        bool OpenPatch(ref OceanEvent e,OceanEvents.Definition d,float surface)
        {
            e.center+=e.Course*(d.radius*.83f);
            e.center.y=e.id==Passages.Spiral?surface-.52f:Mathf.Max(e.center.y,surface-7.9f);
            e.center.y=Mathf.Min(e.center.y,surface-(e.id==Passages.Spiral?.52f:3.61f));
            float safety=d.radius+10;
            foreach(var b in berths.Values)
                if(b.planted && (b.coast-e.center).sqrMagnitude<(safety+44)*(safety+44))return false;
            if(Wreck is { } site && ((site.origin-e.center).sqrMagnitude<safety*safety ||
                site.morrow is {revision:>0} cutaway && cutaway.Within(e.center,safety) ||
                site.reef is {revision:>0} reef && reef.UnderReef(e.center,safety) ||
                site.gannet is {revision:>0} mine && mine.UnderTrack(e.center,safety)))return false;
            if(DivingBell.Intersects(e.center,safety))return false;
            foreach(var peer in peers.Values)
            {
                var boat=peer.Diver.Profile.Boat;
                if(boat && Vector3.ProjectOnPlane(boat.transform.position-e.center,Vector3.up).sqrMagnitude<safety*safety)return false;
            }
            // The rust shoal feeds well inside the surface stain. Sample the
            // inner track too, and lift the patch over a sloping shelf if safe.
            bool rust=e.id==Passages.Bloom;
            for(int k=0;k<(rust?25:13);k++)
            {
                float a=(k>12?k+.5f:k)*(Mathf.PI/6);
                var p=e.center+new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*(k==12?0:d.radius*(k>12?.44f:.86f));
                float floor=Seafloor.Height(p);
                if(!float.IsFinite(floor) || OceanRenderer.Active.ReefAt(p,2.3f,out _))return false;
                if(rust)
                {
                    e.center.y=Mathf.Max(e.center.y,floor+4.01f);
                    if(e.center.y>surface-3.61f || OceanRenderer.Pocket(p)>0)return false;
                }
                else if(floor>e.center.y-4)return false;
            }
            return !Physics.CheckSphere(e.center,3.5f,Player.BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore);
        }
        static Vector3 TidePush(OceanEvent e,OceanEvents.Definition d,float now,Diver diver)
        {
            var m=diver.Motor;
            if(e.id==Passages.Spiral && (!m.IsSwimming || m.Climbing || m.ChamberLine || m.ChamberEmergency ||
                m.Seating || m.RaftSeat || m.Hooked || m.Pulling || m.Struggling || m.Carried || m.Carrying ||
                m.InGuardianAttack || diver.Health.IsDead || m.Aboard || DivingBell.Sheltered(m.View.position) ||
                OceanRenderer.Pocket(m.View.position)>0))return Vector3.zero;
            return Passages.Stream(e,d,now,diver.Body.position);
        }
        static string HullAdvice(OceanEvent e,OceanEvents.Definition d,float clock,Vector3 delta,BoatPrefab boat)
        {
            float lead=Passages.Notice-(clock-e.start);
            if(lead>0)return $"Whirlpool in {Mathf.CeilToInt(lead)} s   ·   Watch for the foam ring";
            if(boat.Bell.Out || boat.AnchorDown>=1)return "Whirlpool   ·   Hull secured   ·   Keep clear of the foam";
            float distance=Vector3.ProjectOnPlane(delta,Vector3.up).magnitude;
            return distance>d.radius?$"Whirlpool   ·   Foam edge {distance-d.radius:0} m":
                "Whirlpool   ·   Hold course through the foam   ·   Speed recovers beyond the ring";
        }
        static bool ShouldEnd(OceanEvent e,OceanRenderer sea)
        {
            if(!Passages.Warned(e.id))return false;
            return sea.GaleCountdown<=0 || (e.id==Passages.Eclipse?!OceanRenderer.BloodMoon:OceanRenderer.BloodMoon) ||
                e.id==Passages.Spiral && sea.Climate.winter>.31f;
        }
        string RustReading(OceanEvent e,OceanEvents.Definition d)
        {
            var eye=local.Motor.View;
            int target=school.FindTarget(eye,7,.974f,local.Profile);
            if(target>=0)return school.RustTarget(target,e,d)
                ?school.SpeciesAt(target).DisplayName+"   ·   +40% on catch":"Local fish   ·   No tide bonus";
            return school.RustNearest(eye,e,d,out var point)
                ?"Rust shoal +40%   ·   "+Bearing(eye,point):"Rust shoal dispersed";
        }

        string PassageAdvice(OceanEvent e,OceanEvents.Definition d,float clock,Vector3 delta,Vector3 facing)
        {
            if(e.id==Passages.Spiral)delta.y=0;
            float lead=Passages.Notice-(clock-e.start);
            if(lead>0)return $"{d.title} in {Mathf.CeilToInt(lead)} s   ·   {Passages.Turn(delta,facing)} to avoid";
            if(delta.magnitude>d.radius)return $"{d.title}   ·   Edge {delta.magnitude-d.radius:0} m   ·   {Passages.Turn(delta,facing)} to bypass";
            return e.id switch
            {
                Passages.Spiral=>"Whirlpool   ·   "+Passages.Turn(delta,facing)+" across the foam",
                Passages.Bloom=>RustReading(e,d)+"   ·   "+Passages.Turn(delta,facing)+" to leave",
                _=>"Pale crown   ·   Find the first silver swimmer before the light fades"
            };
        }
    }
}
